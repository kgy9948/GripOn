// 버튼에 걸 수 있는 동작: "종류:값" 문자열로 저장 (예: mouse:left, key:ctrl+c, macro:복사 붙여넣기, renow:save, deck:b1)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NowKit;

namespace ControlNow
{
    public static class Actions
    {
        /// <summary>(종류, 화면 이름, 값 설명 · 고를 값). 값 목록이 있으면 콤보로</summary>
        public static readonly (string type, string label, string hint, string[] values)[] Types =
        {
            ("none", "없음", "", null),
            ("mouse", "마우스 버튼", "", new[] { "left", "right", "middle", "back", "forward" }),
            ("key", "키 · 단축키", "예: enter · ctrl+c · alt+tab · win+d · f5 (꾹 누르면 반복)", null),
            ("text", "글자 입력", "누를 때 입력할 글자", null),
            ("macro", "매크로", "매크로 이름", null),
            ("media", "미디어 · 볼륨", "", new[] { "playpause", "next", "prev", "volup", "voldown", "mute" }),
            ("bright", "화면 밝기", "", new[] { "up", "down" }),
            ("system", "Windows", "", new[] { "osk", "taskview", "desktop", "alttab", "lock", "monoff", "explorer", "settings", "screenshot" }),
            ("app", "프로그램 실행", "실행할 파일 · 주소", null),
            ("renow", "Rewynd", "", new[] { "save", "save30", "toggle" }),
            ("deck", "TapDeck 버튼", "TapDeck 버튼 id (연동 탭에서 확인)", null),
            ("control", "GripOn", "", new[] { "toggle", "pause-mouse", "precision", "again", "help", "release" }),
        };

        public static string ValueLabel(string type, string v)
        {
            switch (type + ":" + v)
            {
                case "mouse:left": return I18n.T("왼쪽 클릭"); case "mouse:right": return I18n.T("오른쪽 클릭"); case "mouse:middle": return I18n.T("가운데 클릭");
                case "mouse:back": return I18n.T("뒤로 (마우스 4)"); case "mouse:forward": return I18n.T("앞으로 (마우스 5)");
                case "media:playpause": return I18n.T("재생 · 일시정지"); case "media:next": return I18n.T("다음 곡"); case "media:prev": return I18n.T("이전 곡");
                case "media:volup": return I18n.T("볼륨 올리기"); case "media:voldown": return I18n.T("볼륨 내리기"); case "media:mute": return I18n.T("음소거");
                case "bright:up": return I18n.T("밝게"); case "bright:down": return I18n.T("어둡게");
                case "system:osk": return I18n.T("화상 키보드"); case "system:taskview": return I18n.T("작업 보기 (Win+Tab)"); case "system:desktop": return I18n.T("바탕 화면 (Win+D)");
                case "system:alttab": return I18n.T("창 전환 (Alt+Tab)"); case "system:lock": return I18n.T("PC 잠금"); case "system:monoff": return I18n.T("모니터 끄기");
                case "system:explorer": return I18n.T("파일 탐색기"); case "system:settings": return I18n.T("Windows 설정"); case "system:screenshot": return I18n.T("화면 캡처 (Win+Shift+S)");
                case "renow:save": return I18n.T("리플레이 저장"); case "renow:save30": return I18n.T("최근 30초 저장"); case "renow:toggle": return I18n.T("버퍼 켜기 · 끄기");
                case "control:toggle": return I18n.T("GripOn 켜기 · 끄기"); case "control:pause-mouse": return I18n.T("스틱 마우스 잠깐 멈춤");
                case "control:precision": return I18n.T("정밀 모드 (누르는 동안 커서 느리게)");
                case "control:again": return I18n.T("방금 한 조작 다시 하기"); case "control:help": return I18n.T("배치 보기 (누르는 동안)"); case "control:release": return I18n.T("모두 떼고 매크로 멈춤");
            }
            return v;
        }

        public static string Describe(string action)
        {
            Split(action, out var t, out var v);
            var ty = Types.FirstOrDefault(x => x.type == t);
            if (ty.type == null || t == "none") return I18n.T("없음");
            return I18n.T(ty.label) + (v.Length > 0 ? " · " + ValueLabel(t, v) : "");
        }

        /// <summary>짧은 이름: 종류를 빼고 하는 일만 (키는 키 이름, 글자 · 매크로 · 프로그램은 종류도)</summary>
        public static string Short(string action)
        {
            Split(action, out var t, out var v);
            switch (t)
            {
                case "key": return v == "up" ? "↑" : v == "down" ? "↓" : v == "left" ? "←" : v == "right" ? "→" : string.Join(" + ", v.Split('+').Select(k => k.Trim()).Where(k => k.Length > 0).Select(k => char.ToUpperInvariant(k[0]) + k.Substring(1)));
                case "mouse": case "media": case "bright": case "system": case "control": return ValueLabel(t, v);
            }
            return Describe(action);
        }

        public static void Split(string action, out string type, out string value)
        {
            action = action ?? "";
            int i = action.IndexOf(':');
            type = i < 0 ? action : action.Substring(0, i);
            value = i < 0 ? "" : action.Substring(i + 1);
            if (type.Length == 0) type = "none";
        }

        /// <summary>누를 때 · 뗄 때 이어서 하는 동작인가 (마우스 버튼 · 키는 누르는 동안 눌린 채)</summary>
        public static bool IsHold(string action) { Split(action, out var t, out var v); return t == "mouse" || t == "key" || t == "control" && (v == "precision" || v == "help"); }

        /// <summary>쓸 수 있는 동작인가 (명령줄 · 배치 파일에서 온 것을 확인)</summary>
        public static bool Valid(string action)
        {
            Split(action, out var t, out var v); if (t == "none") return true;
            var ty = Types.FirstOrDefault(x => x.type == t); if (ty.type == null) return false;
            if (ty.values != null) return ty.values.Contains(v);
            return t == "key" ? Keys.Combo(v) is ushort[] k && k.Length <= 6 : v.Length > 0;
        }

        // ── 실행 ──
        public static void Press(string action, ISink sink, Engine eng)
        {
            Split(action, out var t, out var v);
            switch (t)
            {
                case "mouse": sink.MouseButton(v, true); break;
                case "key": { var vks = Keys.Combo(v); if (vks != null) foreach (var k in vks) sink.Key(k, true); break; }
                case "text": if (v.Length > 0) sink.Text(v); break;
                case "macro": Macros.Run(v, sink); break;
                case "media": Tap(sink, Keys.Vk(v)); break;
                case "bright": Brightness(v == "up" ? 10 : -10); break;
                case "system": System(v, sink); break;
                case "app": if (v.Length > 0 && !Sim.On) Later(() => Launch(Environment.ExpandEnvironmentVariables(v))); break;
                case "renow": Integrations.ReNow(v); break;
                case "deck": Integrations.Deck(v); break;
                case "control": if (v == "toggle") eng?.Toggle(); else if (v == "pause-mouse") eng?.PauseMouse(); else if (v == "precision" && eng != null) eng.Precision = true;
                    else if (v == "help" && eng != null) eng.Help = true; else if (v == "release") eng?.ReleaseAll(); else if (v == "again") Macros.Again(sink); break;
            }
        }

        public static void Release(string action, ISink sink, Engine eng = null)
        {
            Split(action, out var t, out var v);
            if (t == "mouse") sink.MouseButton(v, false);
            else if (t == "control" && v == "precision" && eng != null) eng.Precision = false;
            else if (t == "control" && v == "help" && eng != null) eng.Help = false;
            else if (t == "key") { var vks = Keys.Combo(v); if (vks != null) foreach (var k in vks.Reverse()) sink.Key(k, false); }
        }

        /// <summary>꾹 누를 때 반복해도 되는 키 (방향키 · 지우기 · 볼륨처럼 한 키짜리)</summary>
        public static bool Repeats(string action)
        {
            Split(action, out var t, out var v);
            if (t == "media") return v == "volup" || v == "voldown";
            if (t == "bright") return true;
            if (t != "key") return false;
            var vks = Keys.Combo(v);
            return vks != null && vks.Length == 1 && vks[0] != 0x5B && vks[0] != 0xA2 && vks[0] != 0xA0 && vks[0] != 0xA4;
        }

        public static void Tap(ISink sink, ushort vk) { if (vk == 0) return; sink.Key(vk, true); sink.Key(vk, false); }
        static void Combo(ISink sink, string combo) { var vks = Keys.Combo(combo); if (vks == null) return; foreach (var k in vks) sink.Key(k, true); foreach (var k in vks.Reverse()) sink.Key(k, false); }

        /// <summary>오래 걸릴 수 있는 일은 뒤에서: 컨트롤러 읽기를 멈추지 않게</summary>
        static void Later(Action a) => Task.Run(() => { try { a(); } catch (Exception ex) { Kit.Log("동작 실패: " + ex.Message); } });
        /// <summary>프로그램 · 주소 열기. 관리자 권한으로 켜져 있어도 연 프로그램에는 관리자 권한을 주지 않음 (탐색기에게 맡김)</summary>
        static void Launch(string target)
        {
            if (!Kit.IsAdmin) { Kit.Open(target); return; }
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), Kit.Quote(target)) { UseShellExecute = false })?.Dispose();
        }

        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr r);
        [DllImport("user32.dll")] static extern bool LockWorkStation();

        static void System(string v, ISink sink)
        {
            switch (v)
            {
                case "osk": if (!Sim.On) Later(() => Kit.Open(Path.Combine(Environment.SystemDirectory, "osk.exe"))); break;
                case "taskview": Combo(sink, "win+tab"); break;
                case "desktop": Combo(sink, "win+d"); break;
                case "alttab": Combo(sink, "alt+tab"); break;
                case "lock": if (!Sim.On) LockWorkStation(); break;
                case "monoff": if (!Sim.On) Later(() => SendMessageTimeout((IntPtr)0xFFFF, 0x0112, (IntPtr)0xF170, (IntPtr)2, 2, 1000, out _)); break;   // SC_MONITORPOWER, 끄기
                case "explorer": Combo(sink, "win+e"); break;
                case "settings": Combo(sink, "win+i"); break;
                case "screenshot": Combo(sink, "win+shift+s"); break;
            }
        }

        /// <summary>노트북 · 일체형 내장 화면 밝기 (WMI). 외장 모니터는 대부분 바뀌지 않음</summary>
        static void Brightness(int delta)
        {
            if (Sim.On) return;
            Task.Run(() =>
            {
                try
                {
                    int cur = 50;
                    using (var s = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                        foreach (ManagementObject o in s.Get()) { cur = Convert.ToInt32(o["CurrentBrightness"]); break; }
                    int next = Math.Max(0, Math.Min(100, cur + delta));
                    using (var s = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                        foreach (ManagementObject o in s.Get()) o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)next });
                }
                catch (Exception ex) { Kit.Log("밝기 조절 실패 (외장 모니터는 지원하지 않을 수 있음): " + ex.Message); }
            });
        }
    }

    /// <summary>매크로: 한 줄에 하나씩 — key ctrl+c · key right x5 · down shift · up shift · text 안녕 · wait 200 · click left · press left · release left · move 100 0 · wheel -120
    /// 눌러 둔 채 끝나면 (down 만 있고 up 이 없어도) 매크로가 끝날 때 뗌</summary>
    public static class Macros
    {
        public static Dictionary<string, string> All
        {
            get
            {
                var o = MiniJson.Obj(Kit.GetRaw("macros"));
                if (o == null) return new Dictionary<string, string> { ["복사해서 붙여넣기"] = "key ctrl+c\nwait 100\nkey ctrl+v", ["인사"] = "text 안녕하세요!\nkey enter" };
                return o.ToDictionary(k => k.Key, k => Convert.ToString(k.Value));
            }
            set => Kit.Set("macros", value.ToDictionary(k => k.Key, k => (object)k.Value));
        }

        static int _running; static volatile int _stopAt;   // _stopAt: 이 번호까지의 매크로는 멈춤
        static int _no;
        static readonly ManualResetEvent Halt = new ManualResetEvent(false);
        public const int MaxLines = 2000, MaxMinutes = 10;
        public static bool Running => _running == 1;
        /// <summary>하고 있는 매크로를 멈춤 (누른 것은 매크로가 스스로 뗌)</summary>
        public static void Cancel() { _stopAt = _no; if (_running == 1) Halt.Set(); }

        public static void Run(string name, ISink sink, bool sync = false)
        {
            if (!All.TryGetValue(name ?? "", out var body)) { Kit.Log("매크로 없음: " + name); return; }
            RunText(body, sink, sync, false);
        }
        /// <summary>방금 한 조작 다시 하기. 하는 중에 또 누르면 멈춤</summary>
        public static void Again(ISink sink)
        {
            if (Running) { Cancel(); return; }
            string body = Rewind.LastBurst(); if (body.Length == 0) return;
            RunText(body, sink, false, true);
        }

        /// <summary>여러 줄을 차례로. quiet = 되감기에 적지 않음</summary>
        public static void RunText(string body, ISink sink, bool sync, bool quiet)
        {
            if (Interlocked.CompareExchange(ref _running, 1, 0) == 1) return;   // 하나씩
            int my = ++_no; Halt.Reset();
            void Go()
            {
                var mine = new Scope(sink); var until = DateTime.UtcNow.AddMinutes(MaxMinutes); int n = 0; Rewind.Mute = quiet;
                bool Stopped() => _stopAt >= my || DateTime.UtcNow > until;
                try
                {
                    foreach (var line in body.Split('\n'))
                    {
                        if (Stopped() || ++n > MaxLines) break;
                        Step(line.Trim(), mine, ms => Halt.WaitOne(ms));
                    }
                }
                catch (Exception ex) { Kit.Log("매크로 오류: " + ex.Message); }
                finally { mine.Done(); Rewind.Mute = false; _running = 0; }
                if (!Stopped() && !sync) Signals.Play(Signals.MacroDone);
            }
            if (sync) Go(); else new Thread(Go) { IsBackground = true, Name = "macro" }.Start();
        }

        /// <summary>한 줄 실행. 알 수 없는 줄이면 false. wait = 기다리기 (true 를 돌려주면 멈추라는 뜻)</summary>
        public static bool Step(string line, ISink sink, Func<int, bool> wait = null)
        {
            if (line.Length == 0 || line.StartsWith("#")) return true;
            wait = wait ?? (ms => { Thread.Sleep(ms); return false; });
            int sp = line.IndexOf(' ');
            string cmd = (sp < 0 ? line : line.Substring(0, sp)).ToLowerInvariant(), arg = sp < 0 ? "" : line.Substring(sp + 1).Trim();
            switch (cmd)
            {
                case "key":
                {
                    int times = 1, x = arg.LastIndexOf(" x", StringComparison.OrdinalIgnoreCase);
                    if (x > 0 && int.TryParse(arg.Substring(x + 2), out int t)) { if (t < 1 || t > 500) return false; times = t; arg = arg.Substring(0, x); }
                    var vks = Keys.Combo(arg); if (vks == null) return false;
                    for (int i = 0; i < times; i++) { foreach (var k in vks) sink.Key(k, true); foreach (var k in vks.Reverse()) sink.Key(k, false); if (wait(times > 1 ? 30 : 15)) break; }
                    return true;
                }
                case "down": { var k = Keys.Vk(arg); if (k == 0) return false; sink.Key(k, true); return true; }
                case "up": { var k = Keys.Vk(arg); if (k == 0) return false; sink.Key(k, false); return true; }
                case "text": sink.Text(arg); return true;
                case "wait": if (int.TryParse(arg, out int ms)) { wait(Math.Max(0, Math.Min(60000, ms))); return true; } return false;
                case "click": { var b = Button(arg); if (b == null) return false; sink.MouseButton(b, true); sink.MouseButton(b, false); return true; }
                case "press": case "release": { var b = Button(arg); if (b == null) return false; sink.MouseButton(b, cmd == "press"); return true; }
                case "move": { var p = arg.Split(' '); if (p.Length == 2 && int.TryParse(p[0], out int x) && int.TryParse(p[1], out int y)) { sink.MouseMove(x, y); return true; } return false; }
                case "wheel": { var p = arg.Split(' '); int h = 0; if (p.Length <= 2 && int.TryParse(p[0], out int w) && (p.Length == 1 || int.TryParse(p[1], out h))) { sink.Wheel(w, h); return true; } return false; }
            }
            return false;
        }
        static string Button(string s) { s = s.Length == 0 ? "left" : s.ToLowerInvariant(); return Ledger.MouseNames.Contains(s) ? s : null; }

        /// <summary>틀린 줄 번호들 (편집 창에서 확인)</summary>
        public static List<int> Check(string body)
        {
            var bad = new List<int>(); var sink = new RecordSink(); int n = 0;
            foreach (var raw in body.Split('\n'))
            {
                n++; var line = raw.Trim();
                if (!Step(line, sink, _ => true)) bad.Add(n);
            }
            return bad;
        }
    }

    /// <summary>ReNow (로컬 API · %APPDATA%\ReNow\api.json) · DeckNow (PIN 으로 페어링한 토큰)</summary>
    public static class Integrations
    {
        // 이 PC 안의 두 앱에게만 묻는다: 프록시를 거치거나 다른 곳으로 넘겨져 열쇠가 밖으로 나가지 않게, 답도 1 MB 까지만
        static readonly HttpClient Http = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(6), MaxResponseContentBufferSize = 1 << 20 };
        static int Port(double p, int def) => p >= 1 && p <= 65535 ? (int)p : def;

        // ── ReNow ──
        static (int port, string key)? ReNowApi()
        {
            try
            {
                // Rewynd 의 옛 이름은 ReNow: 새 폴더 먼저, 없으면 옛 폴더
                var f = new[] { "Rewynd", "ReNow" }.Select(n => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), n, "api.json")).FirstOrDefault(File.Exists);
                if (f == null) return null;
                var o = MiniJson.Parse(File.ReadAllText(f, Encoding.UTF8));
                return (Port(MiniJson.Num(o, 48200, "port"), 48200), MiniJson.Str(o, "key") ?? "");
            }
            catch { return null; }
        }
        public static bool ReNowAvailable => ReNowApi() != null;

        public static void ReNow(string what)
        {
            var api = ReNowApi();
            if (api == null) { Kit.Log("Rewynd 가 켜져 있지 않거나 API 가 꺼져 있음"); return; }
            string path = what == "toggle" ? "/api/buffer?action=toggle" : what == "save30" ? "/api/save?seconds=30&tag=GripOn" : "/api/save?tag=GripOn";
            Task.Run(async () =>
            {
                try
                {
                    using (var req = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{api.Value.port}{path}"))
                    {
                        req.Headers.Add("X-Api-Key", api.Value.key);
                        using (var res = await Http.SendAsync(req)) Kit.Log($"Rewynd {what}: HTTP {(int)res.StatusCode}");
                    }
                }
                catch (Exception ex) { Kit.Log("Rewynd 연동 실패: " + ex.Message); }
            });
        }

        // ── DeckNow ──
        public static string DeckToken { get => Kit.Get("deck.token", ""); set => Kit.Set("deck.token", value); }
        public static int DeckPort
        {
            get
            {
                try
                {
                    var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PCLink", "config.json");
                    if (File.Exists(f)) { var p = MiniJson.Num(MiniJson.Parse(File.ReadAllText(f, Encoding.UTF8)), 0, "port"); return Port(p, 48101); }
                }
                catch { }
                return 48101;
            }
        }
        static string DeckBase => "http://127.0.0.1:" + DeckPort;

        /// <summary>DeckNow 창에 보이는 PIN 으로 페어링 (폰과 같은 방식). 성공하면 null, 아니면 이유</summary>
        public static async Task<string> PairDeck(string pin)
        {
            try
            {
                var body = new StringContent(MiniJson.Write(MiniJson.O("pin", pin.Trim(), "device", "GripOn (" + Environment.MachineName + ")")), Encoding.UTF8, "application/json");
                using (var res = await Http.PostAsync(DeckBase + "/api/pair", body))
                {
                    var o = MiniJson.Parse(await res.Content.ReadAsStringAsync());
                    if (!res.IsSuccessStatusCode) return MiniJson.Str(o, "error") ?? ("HTTP " + (int)res.StatusCode);
                    DeckToken = MiniJson.Str(o, "token") ?? "";
                    return DeckToken.Length > 0 ? null : I18n.T("토큰을 받지 못했습니다");
                }
            }
            catch (Exception ex) { return I18n.T("TapDeck 에 연결하지 못했습니다 (켜져 있나요?): ") + ex.GetBaseException().Message; }
        }

        /// <summary>덱 버튼 목록 (id, 페이지 · 이름)</summary>
        public static async Task<List<(string id, string label)>> DeckButtons()
        {
            var list = new List<(string, string)>();
            using (var req = new HttpRequestMessage(HttpMethod.Get, DeckBase + "/api/deck?device=GripOn"))
            {
                req.Headers.Add("Authorization", "Bearer " + DeckToken);
                using (var res = await Http.SendAsync(req))
                {
                    if ((int)res.StatusCode == 401) throw new UnauthorizedAccessException(I18n.T("페어링이 풀렸습니다. 다시 연결하세요."));
                    res.EnsureSuccessStatusCode();
                    var o = MiniJson.Parse(await res.Content.ReadAsStringAsync());
                    foreach (var pg in MiniJson.Arr(MiniJson.Get(o, "pages")) ?? new List<object>())
                        foreach (var b in MiniJson.Arr(MiniJson.Get(pg, "buttons")) ?? new List<object>())
                        {
                            var id = MiniJson.Str(b, "id"); if (string.IsNullOrEmpty(id)) continue;
                            list.Add((id, (MiniJson.Str(pg, "name") ?? "") + " · " + (MiniJson.Str(b, "label") ?? id)));
                        }
                }
            }
            return list;
        }

        public static void Deck(string id)
        {
            if (string.IsNullOrEmpty(DeckToken) || string.IsNullOrEmpty(id)) { Kit.Log("TapDeck 연동이 안 되어 있음"); return; }
            Task.Run(async () =>
            {
                try
                {
                    using (var req = new HttpRequestMessage(HttpMethod.Post, DeckBase + "/api/deck/run/" + Uri.EscapeDataString(id)))
                    {
                        req.Headers.Add("Authorization", "Bearer " + DeckToken);
                        using (var res = await Http.SendAsync(req)) Kit.Log($"TapDeck 버튼 {id}: HTTP {(int)res.StatusCode}");
                    }
                }
                catch (Exception ex) { Kit.Log("TapDeck 연동 실패: " + ex.Message); }
            });
        }
    }
}
