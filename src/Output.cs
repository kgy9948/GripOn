// 내보낸 입력의 장부: 무엇이 눌려 있는지 한곳에서 세고, 어떤 일이 있어도 (끄기 · 연결 끊김 · 잠금 화면 · 오류 · 강제로 끝남) 다시 뗀다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using NowKit;

namespace ControlNow
{
    /// <summary>모든 입력이 지나가는 곳. 같은 키를 두 곳에서 누르면 마지막 것이 뗄 때 떼고, 떼지 못한 것(잠금 화면 · 관리자 창이 앞)은 될 때까지 다시 뗀다</summary>
    public sealed class Ledger : ISink
    {
        /// <summary>마우스 버튼은 0x10000 + 차례, 키는 가상 키 번호</summary>
        public const int Mouse = 0x10000;
        public static readonly string[] MouseNames = { "left", "right", "middle", "back", "forward" };
        readonly ISink _to;
        readonly object _l = new object();
        readonly Dictionary<int, int> _held = new Dictionary<int, int>();
        readonly HashSet<int> _owed = new HashSet<int>();
        int _since;
        /// <summary>눌린 것이 바뀔 때 (지킴이에게 알림)</summary>
        public Action<int[]> Changed;
        public Ledger(ISink to) { _to = to; }
        /// <summary>실제로 누르는 것인가 (시험용 기록이 아니라)</summary>
        public bool Real => _to is SendInputSink;

        static int Code(string b) { int i = Array.IndexOf(MouseNames, b); return i < 0 ? -1 : Mouse + i; }
        bool Send(int code, bool down) => code >= Mouse ? _to.MouseButton(MouseNames[code - Mouse], down) : _to.Key((ushort)code, down);

        bool Put(int code, bool down)
        {
            if (code <= 0) return true;
            lock (_l)
            {
                _held.TryGetValue(code, out int n);
                if (down)
                {
                    if (_held.Count == 0) _since = Environment.TickCount;
                    _held[code] = n + 1; _owed.Remove(code);
                    if (n == 0) Changed?.Invoke(All());      // 누르기 전에 적어 둠: 바로 뒤에 꺼져도 뗄 수 있게
                    return Send(code, true);
                }
                if (n > 1) { _held[code] = n - 1; return true; }
                bool ok = Send(code, false);
                if (!ok && n > 0) _owed.Add(code);
                if (n > 0) { _held.Remove(code); Changed?.Invoke(All()); }
                return ok;
            }
        }
        int[] All() => _held.Keys.Concat(_owed).Distinct().ToArray();

        public void MouseMove(int dx, int dy) { Rewind.Move(dx, dy); _to.MouseMove(dx, dy); }
        public bool MouseButton(string b, bool down) { int c = Code(b); if (c < 0) return true; Rewind.Press(c, down); return Put(c, down); }
        public void Wheel(int dy, int dx) { Rewind.Wheel(dy, dx); _to.Wheel(dy, dx); }
        public bool Key(ushort vk, bool down) { Rewind.Press(vk, down); return Put(vk, down); }
        public void Text(string s) { Rewind.Text(s); _to.Text(s); }
        /// <summary>눌린 채 한 번 더 (키 반복). 눌려 있지 않으면 아무것도 안 함</summary>
        public void Again(ushort vk) { lock (_l) if (_held.ContainsKey(vk)) { Rewind.Again(vk); _to.Key(vk, true); } }
        /// <summary>아직 눌려 있을 때만 뗌 (이미 모두 뗀 뒤라면 아무것도 안 함)</summary>
        public void Drop(int code) { lock (_l) if (_held.ContainsKey(code)) { Rewind.Press(code, false); Put(code, false); } }

        /// <summary>눌린 것을 모두 뗌. 여러 번 불러도 됨</summary>
        public void ReleaseAll()
        {
            lock (_l)
            {
                if (_held.Count == 0) return;
                foreach (int c in _held.Keys.Reverse().ToList()) { Rewind.Press(c, false); if (!Send(c, false)) _owed.Add(c); }
                _held.Clear(); Changed?.Invoke(All());
            }
        }
        /// <summary>떼지 못하고 남은 것을 다시 떼 봄 (잠금 화면 · 권한이 더 높은 창이 앞에 있었을 때)</summary>
        public void Settle()
        {
            lock (_l)
            {
                if (_owed.Count == 0 || Real && Desk.FrontIsHigher()) return;   // 아직 막혀 있으면 기다림 (그사이 사용자가 키보드로 누르는 것을 떼지 않게)
                int n = _owed.RemoveWhere(c => _held.ContainsKey(c) || Send(c, false));
                if (n > 0) Changed?.Invoke(All());
            }
        }
        public int Count { get { lock (_l) return _held.Count; } }
        public int Owed { get { lock (_l) return _owed.Count; } }
        /// <summary>무엇인가 누르고 있은 지 (ms, 없으면 0)</summary>
        public int HeldMs { get { lock (_l) return _held.Count == 0 ? 0 : Math.Max(1, Environment.TickCount - _since); } }
    }

    /// <summary>매크로처럼 잠깐 쓰는 것: 자기가 누른 것만 기억했다가 끝날 때 모두 뗌</summary>
    public sealed class Scope : ISink
    {
        readonly ISink _to; readonly Dictionary<int, int> _mine = new Dictionary<int, int>();
        public Scope(ISink to) { _to = to; }
        void Note(int code, bool down) { _mine.TryGetValue(code, out int n); if (down) _mine[code] = n + 1; else if (n > 1) _mine[code] = n - 1; else _mine.Remove(code); }
        public void MouseMove(int dx, int dy) => _to.MouseMove(dx, dy);
        public bool MouseButton(string b, bool down) { int i = Array.IndexOf(Ledger.MouseNames, b); if (i < 0) return true; Note(Ledger.Mouse + i, down); return _to.MouseButton(b, down); }
        public void Wheel(int dy, int dx) => _to.Wheel(dy, dx);
        public bool Key(ushort vk, bool down) { Note(vk, down); return _to.Key(vk, down); }
        public void Text(string s) => _to.Text(s);
        public void Done()
        {
            foreach (var kv in _mine.Reverse().ToList())
                for (int i = 0; i < kv.Value; i++)
                    if (_to is Ledger l) l.Drop(kv.Key); else if (kv.Key >= Ledger.Mouse) _to.MouseButton(Ledger.MouseNames[kv.Key - Ledger.Mouse], false); else _to.Key((ushort)kv.Key, false);
            _mine.Clear();
        }
    }

    /// <summary>지킴이: 무엇인가 1초 넘게 누르고 있을 때만 켜지는 작은 같은 프로그램(--guard). GripOn 이 강제로 끝나거나 오류로 사라지면 눌린 채 남은 것을 떼고 끝남.
    /// 1분 동안 누른 것이 없으면 스스로 끝남. 보통 때는 켜지지 않음</summary>
    public static class Guard
    {
        const int Max = 64, IdleMs = 60000;
        static MemoryMappedFile _map; static MemoryMappedViewAccessor _v; static string _name;
        static Process _p; static int _tried; static readonly object L = new object();

        /// <summary>눌린 것을 함께 쓰는 메모리에 적음 (이름에 무작위 값: 다른 프로그램이 먼저 만들어 두지 못하게)</summary>
        public static void Write(int[] codes)
        {
            lock (L)
            {
                try
                {
                    if (_map == null) { _name = @"Local\GripOn.held." + Guid.NewGuid().ToString("N"); _map = MemoryMappedFile.CreateNew(_name, 4 + Max * 4); _v = _map.CreateViewAccessor(); }
                    int n = Math.Min(Max, codes.Length);
                    _v.Write(0, 0); for (int i = 0; i < n; i++) _v.Write(4 + i * 4, codes[i]);
                    _v.Write(0, n);
                }
                catch (Exception ex) { if (_tried++ < 3) Kit.Log("지킴이 기록 실패: " + ex.Message); }
            }
        }
        /// <summary>지킴이가 없으면 켬</summary>
        public static void Ensure()
        {
            lock (L)
            {
                if (_map == null || _tried > 5) return;
                try
                {
                    if (_p != null && !_p.HasExited) return;
                    _p?.Dispose();
                    _p = Process.Start(new ProcessStartInfo(Kit.ExePath, "--guard " + Process.GetCurrentProcess().Id + " " + _name) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Kit.ExeDir });
                }
                catch (Exception ex) { _tried++; Kit.Log("지킴이를 켜지 못함: " + ex.Message); }
            }
        }
        /// <summary>지킴이 쪽 (Main 맨 앞에서)</summary>
        public static int Watch(string[] a)
        {
            if (a.Length < 3 || !int.TryParse(a[1], out int pid) || !a[2].StartsWith(@"Local\GripOn.held.", StringComparison.Ordinal)) return 2;
            try
            {
                using (var boss = Process.GetProcessById(pid))
                using (var map = MemoryMappedFile.OpenExisting(a[2], MemoryMappedFileRights.Read))
                using (var v = map.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read))
                {
                    int idle = 0;
                    while (!boss.WaitForExit(2000)) { idle = v.ReadInt32(0) == 0 ? idle + 2000 : 0; if (idle >= IdleMs) return 0; }
                    int n = Math.Max(0, Math.Min(Max, v.ReadInt32(0))); if (n == 0) return 0;
                    ISink sink = Sim.On ? (ISink)new SimSink() : new SendInputSink();
                    var left = Enumerable.Range(0, n).Select(i => v.ReadInt32(4 + i * 4)).Where(c => c > 0 && c < Ledger.Mouse + Ledger.MouseNames.Length && (c < 256 || c >= Ledger.Mouse)).Distinct().ToList();
                    for (int i = 0; i < 120 && left.Count > 0; i++)   // 잠금 화면이면 풀릴 때까지 잠깐 더 해 봄 (30초)
                    {
                        left.RemoveAll(c => c >= Ledger.Mouse ? sink.MouseButton(Ledger.MouseNames[c - Ledger.Mouse], false) : sink.Key((ushort)c, false));
                        if (left.Count > 0) Thread.Sleep(250);
                    }
                }
            }
            catch { }
            return 0;
        }
    }

    /// <summary>시험용 가짜 컨트롤러 · 가짜 출력: 환경 변수 GRIPON_SIM = 폴더 이고 포터블 사본일 때만. 컨트롤러를 읽지도, 실제로 누르지도 않음.
    /// pad.bin: 0 연결 · 4 버튼 · 8~28 LX LY RX RY LT RT · 32 잠금 · 36 전체 화면 · 40 글자 입력 중 · 64 앞 프로그램 이름(UTF-8 64바이트)</summary>
    public static class Sim
    {
        public static readonly string Dir = Environment.GetEnvironmentVariable("GRIPON_SIM");
        public static readonly bool On = !string.IsNullOrEmpty(Dir) && Directory.Exists(Dir) && Portable();
        static bool Portable() { string d = Path.GetDirectoryName(typeof(Sim).Assembly.Location); return File.Exists(Path.Combine(d, "portable.txt")) || File.Exists(Path.Combine(d, "portable")); }
        static MemoryMappedViewAccessor _v;
        static MemoryMappedViewAccessor V
        {
            get
            {
                if (_v != null) return _v;
                var fs = new FileStream(Path.Combine(Dir, "pad.bin"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite);
                if (fs.Length < 128) fs.SetLength(128);
                return _v = MemoryMappedFile.CreateFromFile(fs, null, 128, MemoryMappedFileAccess.ReadWrite, null, HandleInheritability.None, false).CreateViewAccessor();
            }
        }
        public static PadState Read(int slot)
        {
            if (slot != 0 || V.ReadInt32(0) == 0) return new PadState { Connected = false };
            return new PadState { Connected = true, Buttons = (Pad)V.ReadUInt32(4), LX = V.ReadSingle(8), LY = V.ReadSingle(12), RX = V.ReadSingle(16), RY = V.ReadSingle(20), LT = V.ReadSingle(24), RT = V.ReadSingle(28) };
        }
        public static bool Locked => V.ReadInt32(32) != 0;
        public static bool Full => V.ReadInt32(36) != 0;
        public static bool Typing => V.ReadInt32(40) != 0;
        public static string Front { get { var b = new byte[64]; V.ReadArray(64, b, 0, 64); int n = Array.IndexOf(b, (byte)0); return Encoding.UTF8.GetString(b, 0, n < 0 ? 64 : n); } }
        static readonly object L = new object();
        public static void Write(string s)
        {
            lock (L) for (int i = 0; i < 20; i++)
                try { using (var f = new FileStream(Path.Combine(Dir, "out.txt"), FileMode.Append, FileAccess.Write, FileShare.ReadWrite)) { var b = Encoding.UTF8.GetBytes(Stopwatch.GetTimestamp() + "\t" + s + "\n"); f.Write(b, 0, b.Length); } return; }
                catch (IOException) { Thread.Sleep(2); }
        }
    }
    sealed class SimSink : ISink
    {
        public void MouseMove(int dx, int dy) { if (dx != 0 || dy != 0) Sim.Write($"move {dx},{dy}"); }
        public bool MouseButton(string b, bool down) { if (Sim.Locked) return false; Sim.Write($"mouse {b} {(down ? "down" : "up")}"); return true; }
        public void Wheel(int dy, int dx) => Sim.Write($"wheel {dy},{dx}");
        public bool Key(ushort vk, bool down) { if (Sim.Locked) return false; Sim.Write($"key {vk} {(down ? "down" : "up")}"); return true; }
        public void Text(string s) => Sim.Write("text " + s);
    }

    /// <summary>입력을 받는 화면이 지금 쓸 수 있는 화면인가</summary>
    public static class Desk
    {
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
        [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr h, int index, StringBuilder s, int len, out int need);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref GUI g);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr p, uint access, out IntPtr t);
        [StructLayout(LayoutKind.Sequential)] struct GUI { public int cb, flags; public IntPtr active, focus, capture, menu, move, caret; public int l, t, r, b; }

        /// <summary>잠금 화면 · 로그인 화면 · 관리자 확인 창(어두워진 화면)이 떠 있음: 이때는 아무것도 보낼 수 없음</summary>
        public static bool Blocked()
        {
            if (Sim.On) return Sim.Locked;
            try
            {
                var h = OpenInputDesktop(0, false, 1);
                if (h == IntPtr.Zero) return true;
                try { var s = new StringBuilder(64); return GetUserObjectInformation(h, 2, s, 128, out _) && !s.ToString().Equals("Default", StringComparison.OrdinalIgnoreCase); } finally { CloseDesktop(h); }
            }
            catch { return false; }
        }
        static readonly bool Admin = Kit.IsAdmin;
        /// <summary>맨 앞 창의 프로그램이 나보다 권한이 높음: Windows 가 보낸 입력을 말없이 버림</summary>
        public static bool FrontIsHigher()
        {
            if (Admin) return false;
            try
            {
                GetWindowThreadProcessId(GetForegroundWindow(), out int pid); if (pid == 0) return false;
                var p = OpenProcess(0x1000, false, pid); if (p == IntPtr.Zero) return true;
                try { if (!OpenProcessToken(p, 8, out var t)) return true; CloseHandle(t); return false; } finally { CloseHandle(p); }
            }
            catch { return false; }
        }
        /// <summary>글자를 넣는 커서(캐럿)가 보이는지. Windows 에 알리지 않고 스스로 그리는 앱(크롬 등)은 알 수 없음</summary>
        public static bool Typing()
        {
            if (Sim.On) return Sim.Typing;
            try
            {
                uint th = GetWindowThreadProcessId(GetForegroundWindow(), out _); if (th == 0) return false;
                var g = new GUI(); g.cb = Marshal.SizeOf<GUI>();
                return GetGUIThreadInfo(th, ref g) && (g.caret != IntPtr.Zero || (g.flags & 1) != 0);
            }
            catch { return false; }
        }
    }
}
