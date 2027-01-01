// 엔진: 컨트롤러를 125번/초 읽어 버튼 → 동작, 스틱 → 마우스 · 스크롤 · 방향키로 바꾼다
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using NowKit;

namespace ControlNow
{
    public sealed class Engine
    {
        public static Engine Instance;

        // ── 설정 (settings.json) ──
        public static readonly Pad[] Buttons = { Pad.A, Pad.B, Pad.X, Pad.Y, Pad.LB, Pad.RB, Pad.LT, Pad.RT, Pad.Up, Pad.Down, Pad.Left, Pad.Right, Pad.Back, Pad.Start, Pad.LS, Pad.RS, Pad.Guide };
        public static readonly Dictionary<Pad, string> Defaults = new Dictionary<Pad, string>
        {
            [Pad.A] = "mouse:left", [Pad.B] = "mouse:right", [Pad.X] = "key:backspace", [Pad.Y] = "system:osk",
            [Pad.LB] = "mouse:back", [Pad.RB] = "mouse:forward", [Pad.LT] = "media:voldown", [Pad.RT] = "media:volup",
            [Pad.Up] = "key:up", [Pad.Down] = "key:down", [Pad.Left] = "key:left", [Pad.Right] = "key:right",
            [Pad.Back] = "system:taskview", [Pad.Start] = "key:win", [Pad.LS] = "mouse:middle", [Pad.RS] = "key:enter", [Pad.Guide] = "control:toggle",
        };
        public static string Binding(Pad p) => Binding(ActiveProfile, p);
        public static void SetBinding(Pad p, string a) => SetBinding("", p, a);
        static string GlobalBinding(Pad p) => Kit.Get("bind." + p, Defaults.TryGetValue(p, out var d) ? d : "none");
        /// <summary>프로필(""=기본 배치)의 버튼 동작. 프로필에 없는 버튼은 기본 배치를 따름</summary>
        public static string Binding(string profile, Pad p) => string.IsNullOrEmpty(profile) ? GlobalBinding(p) : Kit.Get("p." + profile + ".bind." + p, GlobalBinding(p));
        public static void SetBinding(string profile, Pad p, string a) { Kit.Set(string.IsNullOrEmpty(profile) ? "bind." + p : "p." + profile + ".bind." + p, a); Lay.Dirty = true; }
        /// <summary>꾹 누르기 동작 ("" · none = 없음). 걸려 있으면 원래 동작은 뗄 때 실행</summary>
        internal static Dictionary<Pad, string> TestLong { get => _testLong; set { _testLong = value; Lay.Dirty = true; } } static Dictionary<Pad, string> _testLong;   // selftest 전용 (설정을 건드리지 않고 꾹 누르기 시험)
        public static string LongBinding(string profile, Pad p)
        {
            if (TestLong != null) return TestLong.TryGetValue(p, out var t) ? t : "";
            var g = Kit.Get("long." + p, "");
            return string.IsNullOrEmpty(profile) ? g : Kit.Get("p." + profile + ".long." + p, g);
        }
        /// <summary>프로필에서 '없음' 은 "-" 로 적음: 비워 두면 기본 배치의 꾹 누르기를 따르므로</summary>
        public static void SetLongBinding(string profile, Pad p, string a)
        {
            bool none = !HasLong(a), prof = !string.IsNullOrEmpty(profile); string k = (prof ? "p." + profile + "." : "") + "long." + p;
            object v = !none ? a : prof && HasLong(Kit.Get("long." + p, "")) ? "-" : null;
            if (v != null || Kit.GetRaw(k) != null) Kit.Set(k, v); Lay.Dirty = true;
        }
        public static bool HasLong(string a) => !string.IsNullOrEmpty(a) && a != "none" && a != "-";
        /// <summary>숫자 설정: 설정 파일에 무엇이 적혀 있어도 쓸 수 있는 범위 안으로 (예: 트리거 기준 0 = 늘 눌림이 되지 않게)</summary>
        internal static double Num(string k, double def, double min, double max) { double v = Kit.GetNum(k, def); return double.IsNaN(v) ? def : Math.Max(min, Math.Min(max, v)); }
        static void SetNum(string k, double v) { Kit.Set(k, v); Lay.Dirty = true; }
        public static double LongTime { get => Num("long.time", 0.5, 0.15, 3); set => SetNum("long.time", value); }
        public static double PrecisionFactor { get => Num("mouse.precision", 0.3, 0.05, 1); set => SetNum("mouse.precision", value); }
        public static bool BatteryAlert { get => Kit.GetBool("battery.alert", true); set => Kit.Set("battery.alert", value); }

        // ── 앱별 프로필: 맨 앞 프로그램이 프로필의 앱 목록에 있으면 그 배치를 씀 ──
        public static List<string> Profiles
        {
            get => Kit.Get("profiles", "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().ToList();
            set => Kit.Set("profiles", string.Join("\n", value));
        }
        public static string ProfileApps(string name) => Kit.Get("p." + name + ".apps", "");
        public static void SetProfileApps(string name, string apps) => Kit.Set("p." + name + ".apps", apps);
        static List<string> SplitApps(string s) => s.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Select(x => x.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? x.Substring(0, x.Length - 4) : x).Where(x => x.Length > 0).ToList();
        /// <summary>프로세스 이름에 맞는 프로필 (없으면 "")</summary>
        public static string ProfileFor(string process)
        {
            if (string.IsNullOrEmpty(process)) return "";
            foreach (var n in Profiles)
                if (SplitApps(ProfileApps(n)).Any(x => string.Equals(x, process, StringComparison.OrdinalIgnoreCase))) return n;
            return "";
        }
        /// <summary>새 프로필: 지금 기본 배치를 그대로 복사해 시작</summary>
        public static void CreateProfile(string name, string apps)
        {
            var list = Profiles; if (list.Contains(name)) return;
            foreach (var p in Buttons) { Kit.Set("p." + name + ".bind." + p, GlobalBinding(p)); var l = Kit.Get("long." + p, ""); if (HasLong(l)) Kit.Set("p." + name + ".long." + p, l); }
            SetProfileApps(name, apps);
            list.Add(name); Profiles = list;
        }
        public static void DeleteProfile(string name)
        {
            foreach (var k in Lay.KeysOf(name)) if (Kit.GetRaw(k) != null) Kit.Set(k, null);
            var list = Profiles; list.Remove(name); Profiles = list;
            if (ActiveProfile == name) ActiveProfile = "";
        }
        public static volatile string ActiveProfile = "";
        public static readonly string[] Roles = { "mouse", "scroll", "arrows", "none" };
        static string Role(string k, string def) { var r = Kit.Get(k, def); return Roles.Contains(r) || r == "gesture" ? r : def; }
        public static string LeftRole { get => Role("stick.left", "mouse"); set { Kit.Set("stick.left", value); Lay.Dirty = true; } }
        public static string RightRole { get => Role("stick.right", "scroll"); set { Kit.Set("stick.right", value); Lay.Dirty = true; } }
        public static double Speed { get => Num("mouse.speed", 1400, 50, 20000); set => SetNum("mouse.speed", value); }     // 끝까지 밀 때 초당 px
        public static double Curve { get => Num("mouse.curve", 2.0, 0.5, 6); set => SetNum("mouse.curve", value); }       // 1 = 그대로 · 클수록 살살 밀 때 정밀
        public static double Deadzone { get => Num("deadzone", 0.15, 0.02, 0.8); set => SetNum("deadzone", value); }
        public static double ScrollSpeed { get => Num("scroll.speed", 12, 0.5, 200); set => SetNum("scroll.speed", value); } // 끝까지 밀 때 초당 휠 칸
        public static bool ScrollInvert { get => Kit.GetBool("scroll.invert", false); set { Kit.Set("scroll.invert", value); Lay.Dirty = true; } }
        public static double TriggerAt { get => Num("trigger.at", 0.5, 0.05, 1); set => SetNum("trigger.at", value); }
        public static bool AutoPause { get => Kit.GetBool("autopause", true); set => Kit.Set("autopause", value); }
        public static string GameList { get => Kit.Get("games", ""); set => Kit.Set("games", value); }
        public static bool RumbleOn { get => Kit.GetBool("rumble", true); set => Kit.Set("rumble", value); }

        // ── 상태 (화면이 읽음) ──
        public volatile bool Enabled = true;
        public volatile string PausedBy = "";     // 게임 중이면 그 프로그램 이름
        public PadState Last;
        public volatile bool Precision;           // 정밀 모드 버튼을 누르고 있는 중
        /// <summary>처음 설정 마법사가 앞에 있어 컨트롤러를 마법사가 받는 중 — 마우스 · 키를 보내지 않음</summary>
        public volatile bool Captured;
        bool _captured;
        public int Connected;
        /// <summary>잠금 화면 · 관리자 확인 창이 떠 있어 아무것도 보낼 수 없음</summary>
        public volatile bool Blocked;
        /// <summary>지금 켜진 층 이름 ("" = 없음)</summary>
        public volatile string LayerNow = "";
        /// <summary>배치 보기 버튼을 누르고 있는 중</summary>
        public volatile bool Help;
        /// <summary>눌러 둔 버튼들 (화면에 보여 줄 것)</summary>
        public volatile string LatchedText = "";
        public event Action<string> Notice;       // 켜짐 · 꺼짐 · 연결 등 알림 (뒤 스레드에서 불림)
        public event Action HelpChanged;
        void Tell(string msg) { var n = Notice; if (n != null) ThreadPool.QueueUserWorkItem(_ => { try { n(msg); } catch (Exception ex) { Kit.Log("알림 실패: " + ex.Message); } }); }

        readonly Ledger _sink;
        /// <summary>눌린 것을 세는 장부 (매크로도 이것을 거침)</summary>
        public Ledger Sink => _sink;
        /// <summary>한 번에 하나만: 화면 · 명령줄이 끄는 동안 읽는 스레드가 누르지 않게</summary>
        readonly object _gate = new object();
        sealed class Btn { public string Act, Long; public bool Wait, Down, Used, Turbo; public Plan.Layer Layer; public double For, Next; }
        readonly Dictionary<Pad, Btn> _btn = new Dictionary<Pad, Btn>();
        readonly Dictionary<Pad, string> _latched = new Dictionary<Pad, string>();
        Pad _prev;
        Plan _plan; double _planAge; Plan.Layer _layer;
        bool _wasActive = true, _wasConn, _rest;
        volatile bool _typing, _full;
        double _mx, _my, _sy, _sx, _comboFor, _pauseMouseUntil, _now;
        bool _comboFired;
        Thread _t;
        volatile bool _stop;

        public Engine(ISink sink) { _sink = sink as Ledger ?? new Ledger(sink); }

        public void Start()
        {
            _t = new Thread(Loop) { IsBackground = true, Name = "pad", Priority = ThreadPriority.AboveNormal };
            _t.Start();
        }
        /// <summary>읽기를 멈추고, 누르고 있던 것을 모두 뗀 뒤 돌아옴</summary>
        public void Stop() { _stop = true; try { if (_t != null && _t != Thread.CurrentThread) _t.Join(1500); } catch { } ReleaseAll(); XInput.StopRumble(); }

        /// <summary>프로그램이 갑자기 끝나는 중: 기다리지 않고 바로 뗌</summary>
        public void Abandon() { _stop = true; Macros.Cancel(); for (int i = 0; i < 2; i++) { _sink.ReleaseAll(); if (i == 0 && _sink.Count + _sink.Owed == 0 && (_t == null || !_t.IsAlive)) return; Thread.Sleep(20); } }

        void Loop()
        {
            var sw = Stopwatch.StartNew(); double last = 0, nextFg = 0, nextSettle = 0; int checkBattery = 59, lastConnected = -1, bad = 0;
            bool fast = Labs.On(Labs.FastPoll);
            while (!_stop)
            {
                int n = 0;
                try
                {
                    double now = sw.Elapsed.TotalSeconds, dt = Math.Min(0.05, now - last); last = now;
                    var merged = ReadPads(now, out n);
                    if (n != lastConnected) { if (lastConnected >= 0) { Kit.Log("컨트롤러 " + lastConnected + " → " + n); Tell(n > lastConnected ? I18n.T("컨트롤러 연결됨") : I18n.T("컨트롤러 연결 끊김")); } lastConnected = n; }
                    Connected = n;
                    if (now >= nextFg)
                    {
                        nextFg = now + 0.25;
                        fast = Labs.On(Labs.FastPoll); Rewind.Refresh();
                        bool blocked = Desk.Blocked();
                        if (blocked != Blocked) { Blocked = blocked; Kit.Log(blocked ? "잠금 · 확인 화면: 쉼" : "잠금 · 확인 화면 끝"); }
                        var fg = ForegroundProcess(out var full);
                        var prof = ProfileFor(fg);
                        if (prof != ActiveProfile) { DropLatched(); ActiveProfile = prof; Lay.Dirty = true; Kit.Log("프로필: " + (prof.Length > 0 ? prof : "기본")); Signals.Play(Signals.Profile); }
                        _full = full && fg.Length > 0; _typing = _plan != null && _plan.Typing && Desk.Typing();
                        // 프로필이 있는 앱은 컨트롤러로 조작하려고 등록한 것이므로 멈추지 않음
                        PausedBy = AutoPause && prof.Length == 0 ? GameFor(fg, full) : "";
                        if (++checkBattery >= 120) { checkBattery = 0; CheckBattery(); }
                    }
                    Process(merged, dt);
                    if (now >= nextSettle) { nextSettle = now + 0.25; _sink.Settle(); if (_sink.Changed != null && _sink.HeldMs > 1000) Guard.Ensure(); }
                    bad = 0;
                }
                catch (Exception ex)
                {
                    // 여기서 죽으면 누르던 것이 눌린 채 남음: 모두 떼고 잠깐 쉰 뒤 이어서
                    if (bad++ < 5) Kit.Log("컨트롤러 처리 오류: " + ex);
                    try { ReleaseAll(); } catch { }
                    Thread.Sleep(Math.Min(5000, 200 * bad));
                }
                if (n == 0) Thread.Sleep(500);   // 컨트롤러가 없으면 거의 쉰다
                else if (!Active && !Captured) { FastNap.Release(); Thread.Sleep(15); }   // 게임 중 · 꺼짐: 켜는 버튼만 보면 됨
                else FastNap.Sleep(fast ? 4 : 8);   // 125 Hz (🧪 빠른 입력 읽기: 250 Hz). Thread.Sleep 은 15.6 ms 씩이라 누른 것을 늦게 알았음
            }
            ReleaseAll();
            FastNap.Release();
        }

        readonly bool[] _has = new bool[4]; double _nextScan;
        /// <summary>연결된 컨트롤러를 하나로 합침. 빈 자리는 2초에 한 번만 찾아봄 (빈 자리를 읽는 것이 가장 느림)</summary>
        PadState ReadPads(double now, out int n)
        {
            var m = new PadState { Connected = false }; n = 0;
            bool scan = now >= _nextScan; if (scan) _nextScan = now + (_has.Any(x => x) ? 2 : 0);
            for (int i = 0; i < 4; i++)
            {
                if (!scan && !_has[i]) continue;
                var s = XInput.Read(i); _has[i] = s.Connected;
                if (!s.Connected) continue;
                if (s.Buttons != 0 || n == 0) XInput.Slot = i;
                n++;
                m.Connected = true; m.Buttons |= s.Buttons;
                if (Math.Abs(s.LX) > Math.Abs(m.LX)) m.LX = s.LX; if (Math.Abs(s.LY) > Math.Abs(m.LY)) m.LY = s.LY;
                if (Math.Abs(s.RX) > Math.Abs(m.RX)) m.RX = s.RX; if (Math.Abs(s.RY) > Math.Abs(m.RY)) m.RY = s.RY;
                m.LT = Math.Max(m.LT, s.LT); m.RT = Math.Max(m.RT, s.RT);
                if (scan || _batt[i] == -9) _batt[i] = XInput.Battery(i);
                if (m.Battery < 0) m.Battery = _batt[i];
            }
            return m;
        }
        readonly int[] _batt = { -9, -9, -9, -9 };

        // ── 배터리 부족 알림: 무선 컨트롤러가 '낮음' 이하로 떨어지면 한 번 (다시 오르면 다시 알릴 수 있음) ──
        readonly int[] _battWarned = new int[4];
        void CheckBattery()
        {
            for (int i = 0; i < 4; i++)
            {
                if (!XInput.Read(i).Connected) { _battWarned[i] = 0; continue; }
                int b = XInput.Battery(i);
                if (b < 0) continue;
                if (b >= 2) { _battWarned[i] = 0; continue; }
                if (_battWarned[i] == 0 && BatteryAlert)
                {
                    _battWarned[i] = 1;
                    Kit.Log($"컨트롤러 {i + 1} 배터리 부족 ({b})");
                    Tell(I18n.F(b == 0 ? "컨트롤러 {0} 배터리가 거의 다 됐습니다 — 충전하세요" : "컨트롤러 {0} 배터리가 부족합니다", i + 1));
                }
            }
        }

        public bool Active => Enabled && !Blocked && PausedBy.Length == 0;

        /// <summary>한 번 처리 (시간 dt 초). 시험(selftest)도 이 함수를 직접 부른다</summary>
        public void Process(PadState s, double dt) { lock (_gate) Step(s, dt); if (Help != _helpTold) { _helpTold = Help; HelpChanged?.Invoke(); } }
        bool _helpTold;

        void Step(PadState s, double dt)
        {
            _now += dt; _planAge += dt;
            if (_plan == null || Lay.Dirty || _planAge >= 0.25) { Lay.Dirty = false; _planAge = 0; _plan = Plan.Read(ActiveProfile); }
            var plan = _plan;
            if (!s.Connected)
            {
                // 연결이 끊김: 누르고 있던 것을 모두 떼고, 뗄 때 하는 동작도 하지 않음
                if (_wasConn) ReleaseAll();
                _wasConn = false; _prev = Pad.None; _comboFor = 0; _comboFired = false; Last = s; return;
            }
            _wasConn = true;
            if (s.LT >= plan.Trigger) s.Buttons |= Pad.LT;
            if (s.RT >= plan.Trigger) s.Buttons |= Pad.RT;
            Last = s;
            var cur = s.Buttons;
            if (Captured)
            {
                if (!_captured) { _captured = true; ReleaseAll(); }
                _comboFor = 0; _comboFired = false; _prev = cur; return;   // 뗄 때까지 아무것도 (마법사를 닫을 때 누르고 있던 버튼은 무시)
            }
            if (_captured) _rest = true;
            _captured = false;

            bool active = Active;
            if (!active && _wasActive) ReleaseAll();   // 게임이 앞에 옴 · 잠금 화면: 누르던 것을 남기지 않음
            _wasActive = active;

            // Back + Start 1초 = 켜기 · 끄기 (가이드 버튼이 없는 컨트롤러용)
            if ((cur & (Pad.Back | Pad.Start)) == (Pad.Back | Pad.Start))
            {
                _btn.Remove(Pad.Back); _btn.Remove(Pad.Start);   // 둘을 같이 누르면 각자의 동작은 하지 않음
                _comboFor += dt;
                if (_comboFor >= 1.0 && !_comboFired) { _comboFired = true; ReleaseAll(); Toggle(); }
                _prev = cur; return;
            }
            if (_comboFired && (cur & (Pad.Back | Pad.Start)) != 0) { _prev = cur; return; }   // 손을 뗄 때까지 아무것도
            _comboFor = 0; _comboFired = false;

            var layer = PickLayer(plan);
            if (layer?.No != _layer?.No || layer?.Name != _layer?.Name) { LayerNow = layer?.Name ?? ""; if (layer != null && active) Signals.Play(Signals.Layer); }
            _layer = layer;
            foreach (var p in plan.Order)
            {
                bool now = (cur & p) != 0, was = (_prev & p) != 0;
                if (now && !was) Down(p, plan, layer, active);
                else if (now) { if (_btn.TryGetValue(p, out var b)) Hold(b, p, plan, active, dt); }
                else if (was && _btn.TryGetValue(p, out var b2)) { _btn.Remove(p); Up(b2, p, plan); }
                if (now && !was && plan.TriggerOf(p) != null) layer = PickLayer(plan);   // 같은 순간에 누른 다음 버튼부터 층을 따름
            }
            _prev = cur;
            if (_rest && Math.Max(Math.Max(Math.Abs(s.LX), Math.Abs(s.LY)), Math.Max(Math.Abs(s.RX), Math.Abs(s.RY))) < 0.35) _rest = false;
            if (!Active || _rest) return;   // 연습 · 재기가 끝날 때 밀고 있던 스틱은 놓을 때까지 무시

            // ── 스틱 ──
            layer = PickLayer(plan);
            Stick(layer != null && layer.Left.Length > 0 ? layer.Left : plan.Left, s.LX, s.LY, dt, true);
            Stick(layer != null && layer.Right.Length > 0 ? layer.Right : plan.Right, s.RX, s.RY, dt, false);
        }

        /// <summary>지금 켜질 층: 버튼을 누르는 층이 먼저, 다음은 글자 입력 · 전체 화면 차례로</summary>
        Plan.Layer PickLayer(Plan plan)
        {
            if (plan.Layers.Count == 0) return null;
            foreach (var y in plan.Layers) if (y.Hold != Pad.None && _btn.TryGetValue(y.Hold, out var b) && b.Layer != null) return b.Layer;
            foreach (var y in plan.Layers) if (y.When == "typing" && _typing || y.When == "full" && _full) return y;
            return null;
        }

        void Down(Pad p, Plan plan, Plan.Layer layer, bool active)
        {
            var b = new Btn { Act = plan.Act[p], Layer = plan.TriggerOf(p) };
            bool over = layer != null && layer.Hold != p && layer.Bind.ContainsKey(p);
            if (over) { b.Act = layer.Bind[p]; b.Layer = null; }   // 층에서 정한 것은 누르면 바로 (꾹 누르기 · 방식은 아래 배치의 것)
            else if (b.Layer == null) plan.Long.TryGetValue(p, out b.Long);
            bool always = b.Act == "control:toggle" && !Blocked;   // 꺼져 있어도 켜기는 돼야 함
            if (!active && !always && b.Long != "control:toggle") return;
            if (b.Layer == null) foreach (var t in _btn.Values) if (t.Layer != null) t.Used = true;   // 층을 쓴 것이므로 그 버튼의 원래 동작은 하지 않음
            _btn[p] = b;
            // Back · Start 는 뗄 때 동작 (둘을 같이 누르는 켜기 · 끄기와 헷갈리지 않게). 꾹 누르기 동작이 걸린 버튼 · 층을 켜는 버튼도 뗄 때
            b.Wait = p == Pad.Back || p == Pad.Start || b.Long != null || b.Layer != null;
            if (b.Wait) return;
            string way = ""; if (!over) plan.Way.TryGetValue(p, out way);
            if (way == "latch")
            {
                Mark(p, b.Act, layer); Feedback();
                if (_latched.TryGetValue(p, out var held)) { Actions.Release(held, _sink, this); _latched.Remove(p); } else { Actions.Press(b.Act, _sink, this); _latched[p] = b.Act; }
                ShowLatched(); return;
            }
            Mark(p, b.Act, layer); Feedback();
            Actions.Press(b.Act, _sink, this);
            if (!_btn.ContainsKey(p)) return;   // 그 동작이 GripOn 을 껐음: 이미 모두 뗌
            b.Down = Actions.IsHold(b.Act); b.Turbo = way == "turbo"; b.Next = b.Turbo ? 0.5 / plan.Turbo : 0.40;
        }

        void Hold(Btn b, Pad p, Plan plan, bool active, double dt)
        {
            b.For += dt;
            if (b.Wait)
            {
                if (b.Long == null || b.For < plan.LongTime) return;
                _btn.Remove(p);   // 꾹 누르기를 했으니 뗄 때는 아무것도
                if (active || b.Long == "control:toggle" && !Blocked) { Mark(p, b.Long, _layer); Feedback(); Actions.Press(b.Long, _sink, this); Actions.Release(b.Long, _sink, this); }
                return;
            }
            if (!active || b.For < b.Next) return;
            if (b.Turbo)
            {
                b.Next += 0.5 / plan.Turbo;
                if (!Actions.IsHold(b.Act)) { if (!(b.Down = !b.Down)) return; Actions.Press(b.Act, _sink, this); }
                else if (b.Down) { Actions.Release(b.Act, _sink, this); b.Down = false; } else { Actions.Press(b.Act, _sink, this); b.Down = true; }
            }
            else if (Actions.Repeats(b.Act))
            {
                b.Next += 0.06;
                Actions.Split(b.Act, out var t, out _);
                if (t == "key") { var vks = Keys.Combo(b.Act.Substring(4)); if (vks != null) _sink.Again(vks[0]); }   // 키 반복 = 누른 채 down 을 더 보냄
                else Actions.Press(b.Act, _sink, this);
            }
        }

        void Up(Btn b, Pad p, Plan plan)
        {
            if (b.Wait)
            {
                if (b.Layer != null && (b.Used || b.For >= Math.Max(0.35, plan.LongTime))) return;   // 층으로 씀
                if (!Active && (b.Act != "control:toggle" || Blocked)) return;
                Mark(p, b.Act, null); Feedback(); Actions.Press(b.Act, _sink, this); Actions.Release(b.Act, _sink, this);
            }
            else if (b.Down && Actions.IsHold(b.Act)) Actions.Release(b.Act, _sink, this);
        }
        static void Mark(Pad p, string act, Plan.Layer y) { if (act != "none" && !act.StartsWith("control:")) Rewind.Mark(p, act, y?.Name ?? ""); }
        void ShowLatched() => LatchedText = string.Join(" · ", _latched.Keys);
        void DropLatched() { lock (_gate) { foreach (var h in _latched.Values) Actions.Release(h, _sink, this); _latched.Clear(); ShowLatched(); } }

        readonly double[] _smx = new double[2], _smy = new double[2];
        bool _gestureArmed = true;

        /// <summary>🧪 진동 피드백 (실험실이 켜져 있을 때만)</summary>
        void Feedback() { if (Labs.On(Labs.ClickRumble) && _sink.Real) XInput.Rumble(25, 14000); }

        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        /// <summary>🧪 화면 끝 넘기기: 커서가 전체 화면의 끝에 붙은 채 더 밀면 반대쪽 끝으로. 넘겼으면 true</summary>
        static bool WrapCursor(int dx, int dy)
        {
            try
            {
                if (!GetCursorPos(out var c)) return false;
                var vs = System.Windows.Forms.SystemInformation.VirtualScreen;
                int x = c.X, y = c.Y; bool w = false;
                if (dx < 0 && c.X <= vs.Left) { x = vs.Right - 2; w = true; }
                else if (dx > 0 && c.X >= vs.Right - 1) { x = vs.Left + 1; w = true; }
                if (dy < 0 && c.Y <= vs.Top) { y = vs.Bottom - 2; w = true; }
                else if (dy > 0 && c.Y >= vs.Bottom - 1) { y = vs.Top + 1; w = true; }
                if (w) SetCursorPos(x, y);
                return w;
            }
            catch { return false; }
        }

        readonly Dictionary<string, ushort> _arrowHeld = new Dictionary<string, ushort>();
        void Stick(string role, float x, float y, double dt, bool left)
        {
            if (role != "arrows") { string sd = left ? "L" : "R"; Arrow(sd + "x", 0); Arrow(sd + "y", 0); }   // 역할이 바뀌면 (층) 누르던 방향키를 뗌
            double dz = _plan.Dead;
            double mag = Math.Sqrt(x * x + y * y);
            double k = mag <= dz ? 0 : (mag - dz) / (1 - dz) / mag;   // 데드존 밖을 0..1 로 다시 맞춤
            double ax = x * k, ay = y * k;
            if (role == "mouse" && Labs.On(Labs.Smooth))
            {
                // 🧪 커서 부드럽게: 스틱 값을 짧게(약 70ms) 평균 내어 손떨림 · 급한 꺾임을 줄임
                double a = 1 - Math.Exp(-dt / 0.07);
                int i = left ? 0 : 1;
                _smx[i] += (ax - _smx[i]) * a; _smy[i] += (ay - _smy[i]) * a;
                if (Math.Abs(_smx[i]) < 0.002 && Math.Abs(_smy[i]) < 0.002 && ax == 0 && ay == 0) { _smx[i] = 0; _smy[i] = 0; }
                ax = _smx[i]; ay = _smy[i];
            }
            switch (role)
            {
                case "mouse":
                {
                    if (_now < _pauseMouseUntil) return;
                    double m = Math.Sqrt(ax * ax + ay * ay); if (m <= 0) return;
                    double sp = Math.Pow(Math.Min(1, m), _plan.Curve) * _plan.Speed * dt / m;
                    if (Precision) sp *= _plan.Precise;
                    _mx += ax * sp; _my -= ay * sp;
                    int ix = (int)_mx, iy = (int)_my; _mx -= ix; _my -= iy;
                    if ((ix != 0 || iy != 0) && Labs.On(Labs.Wrap) && _sink.Real && WrapCursor(ix, iy)) break;
                    _sink.MouseMove(ix, iy);
                    break;
                }
                case "gesture":
                {
                    // 🧪 스틱 튕기기: 가운데에서 끝까지 튕기면 그 방향 동작 한 번, 가운데로 돌아오면 다시
                    double m = Math.Sqrt(x * x + y * y);
                    if (m < 0.3) { _gestureArmed = true; break; }
                    if (!_gestureArmed || m < 0.8) break;
                    _gestureArmed = false;
                    string dir = Math.Abs(x) > Math.Abs(y) ? (x > 0 ? "right" : "left") : (y > 0 ? "up" : "down");
                    var act = Labs.GestureAction(dir);
                    if (HasLong(act)) { Mark(Pad.RS, act, null); Feedback(); Actions.Press(act, _sink, this); Actions.Release(act, _sink, this); }
                    break;
                }
                case "scroll":
                {
                    double inv = _plan.Invert ? -1 : 1;
                    _sy += Math.Sign(ay) * Math.Pow(Math.Abs(ay), 1.5) * _plan.Scroll * 120 * dt * inv;
                    _sx += Math.Sign(ax) * Math.Pow(Math.Abs(ax), 1.5) * _plan.Scroll * 120 * dt * inv;
                    // 휠 한 칸(120) 단위: 그보다 작은 값은 많은 앱이 무시한다
                    int ny = (int)(_sy / 120) * 120, nx = (int)(_sx / 120) * 120;
                    if (ny != 0 || nx != 0) { _sink.Wheel(ny, nx); _sy -= ny; _sx -= nx; }
                    break;
                }
                case "arrows":
                {
                    string side = left ? "L" : "R";
                    Arrow(side + "x", ax > 0.5 ? (ushort)0x27 : ax < -0.5 ? (ushort)0x25 : (ushort)0);
                    Arrow(side + "y", ay > 0.5 ? (ushort)0x26 : ay < -0.5 ? (ushort)0x28 : (ushort)0);
                    break;
                }
            }
        }
        readonly Dictionary<string, double> _arrowNext = new Dictionary<string, double>();
        /// <summary>스틱으로 방향키: 기울이면 누르고, 계속 기울이면 0.4초 뒤부터 반복 (보낸 키는 Windows 가 스스로 반복하지 않음)</summary>
        void Arrow(string slot, ushort vk)
        {
            _arrowHeld.TryGetValue(slot, out var cur);
            if (cur == vk)
            {
                if (vk != 0 && _now >= (_arrowNext.TryGetValue(slot, out var nx) ? nx : double.MaxValue)) { _sink.Again(vk); _arrowNext[slot] = _now + 0.06; }
                return;
            }
            if (cur != 0) _sink.Key(cur, false);
            if (vk != 0) { _sink.Key(vk, true); _arrowNext[slot] = _now + 0.40; }
            _arrowHeld[slot] = vk;
        }

        /// <summary>누르고 있던 것 · 눌러 둔 것 · 하던 매크로를 모두 멈추고 뗌. 어느 스레드에서 불러도 됨</summary>
        public void ReleaseAll()
        {
            lock (_gate)
            {
                Macros.Cancel();
                _btn.Clear(); _latched.Clear(); ShowLatched(); _arrowHeld.Clear();
                Precision = false; Help = false; LayerNow = ""; _layer = null;
                _mx = _my = _sx = _sy = 0; _smx[0] = _smx[1] = _smy[0] = _smy[1] = 0;
                _sink.ReleaseAll();
            }
        }

        public void Toggle()
        {
            lock (_gate) { Enabled = !Enabled; if (!Enabled) ReleaseAll(); _wasActive = Active; }
            if (RumbleOn && _sink.Real) XInput.Rumble(Enabled ? 120 : 60, Enabled ? (ushort)30000 : (ushort)18000);
            Kit.Log("GripOn " + (Enabled ? "켬" : "끔"));
            Tell(Enabled ? I18n.T("GripOn 켜짐 — 컨트롤러로 PC 를 조작합니다") : I18n.T("GripOn 꺼짐 — 컨트롤러가 게임 · 앱에 그대로 갑니다"));
        }

        public void PauseMouse() => _pauseMouseUntil = _now + 3;

        // ── 게임 중 자동 멈춤: 맨 앞 창이 전체 화면이거나 목록에 있는 프로그램이면 ──
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }

        static readonly int MyPid = System.Diagnostics.Process.GetCurrentProcess().Id;
        /// <summary>맨 앞 창의 프로그램 이름 ("" = 바탕 화면 · 작업 표시줄 · 자기 자신 · 모름). full = 그 창이 화면을 꽉 채움</summary>
        public static string ForegroundProcess(out bool full)
        {
            full = false;
            if (Sim.On) { full = Sim.Full; return Sim.Front; }
            try
            {
                var h = GetForegroundWindow();
                if (h == IntPtr.Zero || h == GetShellWindow() || h == GetDesktopWindow()) return "";
                var cls = new StringBuilder(64); GetClassName(h, cls, 64);
                if (cls.ToString() == "WorkerW" || cls.ToString() == "Progman") return "";
                GetWindowThreadProcessId(h, out int pid);
                if (pid == MyPid) return "";
                string name;
                try { using (var p = System.Diagnostics.Process.GetProcessById(pid)) name = p.ProcessName; } catch { return ""; }
                if (GetWindowRect(h, out var r))
                {
                    var scr = System.Windows.Forms.Screen.FromHandle(h).Bounds;
                    full = r.L <= scr.Left && r.T <= scr.Top && r.R >= scr.Right && r.B >= scr.Bottom;
                }
                return name;
            }
            catch { return ""; }
        }

        public static string FullscreenGame() { var n = ForegroundProcess(out var full); return GameFor(n, full); }

        /// <summary>게임 중 자동 멈춤: 목록에 있는 프로그램이거나, 브라우저 · 동영상이 아닌 전체 화면 창이면 그 이름</summary>
        static string GameFor(string name, bool full)
        {
            if (string.IsNullOrEmpty(name)) return "";
            if (SplitApps(GameList).Any(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase))) return name;
            // 전체 화면 브라우저 · 동영상은 게임이 아님 (조작이 필요)
            var notGames = new[] { "chrome", "msedge", "firefox", "whale", "vlc", "mpc-hc64", "PotPlayerMini64", "explorer", "ApplicationFrameHost" };
            if (full && !notGames.Any(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase))) return name;
            return "";
        }
    }
}
