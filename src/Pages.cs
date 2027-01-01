// 1.8.0 에서 생긴 화면: 상황 층 · 되감기 · 연습 · 누르는 방식 · 배치 파일 · 배치 보기 · 🧪 스틱 재기
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace ControlNow
{
    public sealed partial class MainForm
    {
        /// <summary>설명이 긴 카드: 좁은 창 · 영어에서도 잘리지 않게 본문 글로</summary>
        static TCard Told(string title, string desc) { var c = new TCard(title); Full(c, L.Text(desc, true, 900)); return c; }

        // ── 상황 층 ──
        void BuildLayers(FlowLayoutPanel f)
        {
            Header(f, "상황 층", "버튼 하나를 누르고 있는 동안, 또는 글자를 입력하거나 전체 화면일 때 다른 배치를 씁니다. 층에서 정하지 않은 버튼은 아래 배치 그대로입니다.");
            var deck = DeckCache(); var macros = Macros.All.Keys.ToList();
            var profiles = Engine.Profiles; if (_editProfile.Length > 0 && !profiles.Contains(_editProfile)) _editProfile = "";
            string prof = _editProfile;
            if (profiles.Count > 0)
            {
                var pc = new TCard("고칠 배치");
                var names = new List<string> { "" }; names.AddRange(profiles);
                var pick = new TCombo(240, names.Select(n => (object)(n.Length == 0 ? I18n.T("기본 배치") : n)).ToArray()) { SelectedIndex = Math.Max(0, names.IndexOf(prof)) };
                pick.SelectedIndexChanged += (s, e) => { _editProfile = names[Math.Max(0, pick.SelectedIndex)]; RefreshPage(); };
                Row(pc, "앱별 프로필", pick);
                if (prof.Length > 0)
                {
                    var own = new TCheck("이 프로필만 층을 따로 씀") { Checked = Lay.OwnLayers(prof) };
                    own.CheckedChanged += (s, e) =>
                    {
                        if (_demo) return;
                        if (!own.Checked && !Dialogs.Confirm(this, I18n.F("'{0}' 프로필의 층을 지우고 기본 배치의 층을 쓸까요?", prof), "지우기", "취소", true)) { RefreshPage(); return; }
                        Lay.SetOwnLayers(prof, own.Checked); RefreshPage();
                    };
                    Row(pc, "층", L.Stack(own, L.Text("끄면 기본 배치의 층을 같이 씁니다.", true)));
                }
                f.Controls.Add(pc);
                if (prof.Length > 0 && !Lay.OwnLayers(prof)) return;
            }
            var whens = Lay.Whens; var roles = new[] { "" }.Concat(Engine.Roles).ToArray();
            object[] roleNames = { I18n.T("그대로"), I18n.T("마우스"), I18n.T("스크롤"), I18n.T("방향키"), I18n.T("없음") };
            for (int i = 1; i <= Lay.Layers; i++)
            {
                int n = i; string when = _demo ? DemoLayer(n) : Lay.LayerWhen(prof, n);
                var c = new TCard(_demo && n == 1 ? I18n.T("편집") : _demo && n == 2 ? I18n.T("영상") : Lay.LayerName(prof, n));
                var w = new TCombo(300, whens.Select(x => (object)Lay.WhenText(x)).ToArray()) { SelectedIndex = Math.Max(0, Array.IndexOf(whens, when)) };
                w.SelectedIndexChanged += (s, e) => { if (_demo) return; Lay.SetLayerWhen(prof, n, whens[Math.Max(0, w.SelectedIndex)]); RefreshPage(); };
                string note = when.StartsWith("hold:") ? I18n.T("짧게 눌렀다 떼면 그 버튼의 원래 동작을 합니다.") : when == "typing" ? I18n.T("글자 커서를 스스로 그리는 앱(크롬 등)에서는 알아채지 못합니다.") : when == "full" ? I18n.T("게임 중 자동 멈춤이 먼저입니다. 영상 · 브라우저 전체 화면에 쓰세요.") : "";
                Row(c, "켜질 때", note.Length > 0 ? L.Stack(w, L.Text(note, true)) : (Control)w);
                if (when.Length > 0)
                {
                    var nm = new TInput(200) { Text = _demo ? c.Title : Lay.LayerRawName(prof, n) }; nm.Box.MaxLength = LayoutFile.MaxName;
                    nm.Box.TextChanged += (s, e) => { if (!_demo) Lay.SetLayerName(prof, n, nm.Text); };
                    Row(c, "이름", nm);
                    TCombo Stick(bool left)
                    {
                        var k = new TCombo(150, roleNames) { SelectedIndex = Math.Max(0, Array.IndexOf(roles, _demo && left && n == 1 ? "arrows" : Lay.LayerStick(prof, n, left))) };
                        k.SelectedIndexChanged += (s, e) => { if (!_demo) Lay.SetLayerStick(prof, n, left, roles[Math.Max(0, k.SelectedIndex)]); };
                        return k;
                    }
                    Row(c, "왼쪽 스틱", Stick(true)); Row(c, "오른쪽 스틱", Stick(false));
                    var hold = when.StartsWith("hold:") ? when.Substring(5) : "";
                    var free = new List<Pad>();
                    foreach (var p in Engine.Buttons)
                    {
                        if (p.ToString() == hold) continue;
                        var pad = p; string a = _demo ? DemoBind(n, p) : Lay.LayerBinding(prof, n, p);
                        if (a.Length == 0) { free.Add(p); continue; }
                        var del = new TButton("빼기", BtnKind.Normal, ""); del.Click += (s, e) => { if (_demo) return; Lay.SetLayerBinding(prof, n, pad, null); RefreshPage(); };
                        Row(c, PadName(p), L.Row(ActionPicker(a, x => Lay.SetLayerBinding(prof, n, pad, x), deck, macros, false), del));
                    }
                    var which = new TCombo(220, free.Select(p => (object)PadName(p)).ToArray());
                    var add = new TButton("버튼 넣기", BtnKind.Normal, "");
                    add.Click += (s, e) => { if (_demo || which.SelectedIndex < 0) return; Lay.SetLayerBinding(prof, n, free[which.SelectedIndex], "none"); RefreshPage(); };
                    if (free.Count > 0) Row(c, "버튼 더하기", L.Row(which, add));
                }
                f.Controls.Add(c);
            }
        }
        static string DemoLayer(int n) => n == 1 ? "hold:LB" : n == 2 ? "full" : "";
        static string DemoBind(int n, Pad p) => n == 1 ? p == Pad.A ? "key:ctrl+c" : p == Pad.B ? "key:ctrl+v" : p == Pad.X ? "key:ctrl+z" : "" : n == 2 && p == Pad.A ? "media:playpause" : "";

        // ── 누르는 방식 (버튼 탭) ──
        TCard WayCard(string prof)
        {
            var c = Told("연타 · 눌러 두기", "연타: 누르는 동안 빠르게 되풀이합니다 (클릭 · 키 · 볼륨). 눌러 두기: 한 번 누르면 눌린 채로, 한 번 더 누르면 뗍니다 (클릭 · 키 · 정밀 모드).");
            string Of(Pad p) => _demo ? p == Pad.RB ? "turbo" : p == Pad.LS ? "latch" : "" : Lay.Way(prof, p);
            var names = new object[] { I18n.T("연타"), I18n.T("눌러 두기") };
            var free = new List<Pad>();
            foreach (var p in Engine.Buttons)
            {
                if (p == Pad.Back || p == Pad.Start || p == Pad.Guide) continue;
                var pad = p; var w = Of(p); if (w.Length == 0) { free.Add(p); continue; }
                var k = new TCombo(150, names) { SelectedIndex = w == "turbo" ? 0 : 1 }; k.SelectedIndexChanged += (s, e) => { if (_demo) return; Lay.SetWay(prof, pad, Lay.Ways[k.SelectedIndex + 1]); RefreshPage(); };
                var del = new TButton("보통으로", BtnKind.Normal, ""); del.Click += (s, e) => { if (_demo) return; Lay.SetWay(prof, pad, ""); RefreshPage(); };
                string act = _demo ? p == Pad.RB ? "mouse:left" : "mouse:middle" : Engine.Binding(prof, p);
                bool ok = !Engine.HasLong(_demo ? "" : Engine.LongBinding(prof, p)) && (w == "turbo" ? Lay.CanTurbo(act) : ControlNow.Actions.IsHold(act));
                var note = L.Text(ok ? ControlNow.Actions.Short(act) : I18n.T("이 버튼의 동작에는 쓸 수 없어 보통으로 누릅니다"), true, 320); if (!ok) note.ForeColor = T.Cur.Warn;
                Row(c, PadName(p), L.Row(k, del, note));
            }
            var which = new TCombo(220, free.Select(p => (object)PadName(p)).ToArray()); var way = new TCombo(150, names);
            var add = new TButton("넣기", BtnKind.Normal, ""); add.Click += (s, e) => { if (_demo || which.SelectedIndex < 0) return; Lay.SetWay(prof, free[which.SelectedIndex], Lay.Ways[way.SelectedIndex + 1]); RefreshPage(); };
            if (free.Count > 0) Row(c, "버튼 더하기", L.Row(which, way, add));
            var rate = new TSlider(2, 20, 320) { Value = (int)Math.Round(Lay.TurboRate), Format = v => I18n.F("{0}번", v) }; rate.ValueChanged += (s, e) => { if (!_demo) Lay.TurboRate = rate.Value; };
            Row(c, "연타 빠르기 (1초에)", rate);
            return c;
        }

        // ── 배치 파일 (버튼 탭) ──
        TCard FileCard(string prof)
        {
            var c = Told("배치 파일", "버튼 · 층을 파일(.gripon) 하나로 저장해 다른 PC 로 옮기거나 나눕니다. 가져온 것은 새 프로필이 되고, 지금 배치는 바뀌지 않습니다.");
            var ex = new TButton("파일로 저장", BtnKind.Normal, ""); ex.Click += (s, e) => { if (!_demo) ExportLayout(prof); };
            var im = new TButton("파일 가져오기", BtnKind.Normal, ""); im.Click += (s, e) => { if (!_demo) ImportLayout(); };
            Full(c, L.Row(ex, im));
            return c;
        }
        void ExportLayout(string prof)
        {
            bool typing = false;
            if (LayoutFile.Parse(LayoutFile.Export(prof, true)).Typed.Count > 0)
            {
                TCheck ck = null;
                int r = Dialogs.Custom(this, I18n.T("배치를 파일로"), I18n.T("프로그램 실행과 TapDeck 버튼은 넣지 않습니다.") + "\n\n" + I18n.T("이 배치에는 글자를 치는 동작이나 매크로가 있습니다. 비밀번호나 주소가 들어 있다면 넣지 마세요."), new[] { I18n.T("저장"), I18n.T("취소") }, b => { ck = new TCheck("매크로 · 글자 입력도 넣기"); b.Body.Controls.Add(ck); });
                if (r != 0) return; typing = ck.Checked;
            }
            using (var d = new SaveFileDialog { Filter = "GripOn|*.gripon", FileName = (prof.Length > 0 ? string.Concat(prof.Split(Path.GetInvalidFileNameChars())) : I18n.T("기본 배치")) + ".gripon" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { File.WriteAllText(d.FileName, LayoutFile.Export(prof, typing), new UTF8Encoding(false)); Dialogs.Info(this, I18n.F("배치를 저장했습니다: {0}", Path.GetFileName(d.FileName))); }
                catch (Exception ex) { Dialogs.Error(this, ex.Message); }
            }
        }
        void ImportLayout()
        {
            using (var d = new OpenFileDialog { Filter = "GripOn|*.gripon" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                LayoutFile lf; try { lf = LayoutFile.Load(d.FileName); } catch (Exception ex) { Dialogs.Error(this, ex.Message); return; }
                if (AskImport(lf, out bool typing) != 0) return;
                _editProfile = lf.Apply(typing); ShowPage("buttons");
                Dialogs.Info(this, I18n.F("'{0}' 프로필로 가져왔습니다.", _editProfile));
            }
        }
        /// <summary>가져오기 전에 무엇이 들어 있는지 보여 줌. 글자를 치는 것은 내용을 보고 켜야만 가져옴</summary>
        int AskImport(LayoutFile lf, out bool typing)
        {
            string Cut(List<string> x, int n) => string.Join("\n", x.Take(n)) + (x.Count > n ? "\n… +" + (x.Count - n) : "");
            var sb = new StringBuilder(I18n.F("'{0}' 배치 · 버튼 {1}개 · 층 {2}개", lf.Name, lf.Bind.Count(b => b.Value != "none"), lf.Layers.Count));
            if (lf.Apps.Length > 0) sb.Append("\n").Append(I18n.F("이 프로그램이 앞에 있을 때 쓰입니다: {0}", lf.Apps));
            if (lf.Dropped.Count > 0) sb.Append("\n\n").Append(I18n.T("안전을 위해 가져오지 않는 것 (프로그램 실행 · TapDeck 버튼 · 알 수 없는 동작)")).Append("\n").Append(Cut(lf.Dropped, 6));
            TCheck ck = null;
            int r = Dialogs.Custom(this, I18n.T("배치 가져오기"), sb.ToString(), new[] { I18n.T("가져오기"), I18n.T("취소") }, b =>
            {
                if (lf.Typed.Count == 0) return;
                var w = L.Text("이 파일에는 키보드로 글자를 치는 동작이 있습니다. 내용을 읽어 보고, 믿을 수 있을 때만 켜세요.", false, 520); w.ForeColor = T.Cur.Warn; b.Body.Controls.Add(w);
                var box = new TInput(520) { Text = string.Join("\r\n\r\n", lf.Typed).Replace("\r\n", "\n").Replace("\n", "\r\n") }; box.Box.Multiline = true; box.Box.ReadOnly = true; box.Box.ScrollBars = ScrollBars.Vertical; box.Height = T.Fh(22) * 6 + T.Dpi(10); box.Box.Height = box.Height - T.Dpi(10); T.DarkScroll(box.Box);
                b.Body.Controls.Add(box); ck = new TCheck("글자 입력 · 매크로도 가져오기"); b.Body.Controls.Add(ck);
            }, 600);
            typing = ck != null && ck.Checked; return r;
        }

        // ── 되감기 ──
        static int _rwSecs = 10; static bool _rwMoves, _rwReal = true;
        void BuildRewind(FlowLayoutPanel f)
        {
            Header(f, "입력 되감기", "방금 컨트롤러로 한 조작을 거꾸로 불러와 매크로로 만듭니다. 미리 녹화를 켜 둘 필요가 없습니다.");
            var c = new TCard("방금 한 조작");
            var on = new TCheck("최근 60초 기억하기") { Checked = _demo || Rewind.On }; on.CheckedChanged += (s, e) => { if (_demo) return; Rewind.On = on.Checked; RefreshPage(); };
            Full(c, on);
            Full(c, L.Text("GripOn 이 보낸 입력만, 메모리에만 적습니다. 파일로 남기지 않고, 실제 키보드 · 마우스는 보지 않으며, 이 창이 앞에 있는 동안은 적지 않습니다.", true, 900));
            var all = _demo ? DemoEvents() : Rewind.Snapshot(); double now = _demo ? 30 : Rewind.Now;
            if (_demo || Rewind.On)
            {
                var marks = all.Where(e => e.K == Rewind.What.Mark).Reverse().Take(10).ToList();
                if (marks.Count == 0) Full(c, L.Text("아직 기억한 것이 없습니다. 컨트롤러로 조작한 뒤 이 창을 다시 여세요.", true));
                foreach (var m in marks) { var p = m.S.Split('\n'); Row(c, I18n.F("{0}초 전", (now - m.T).ToString("0.0")), L.Text(((Pad)m.A) + (p[1].Length > 0 ? " (" + p[1] + ")" : "") + "  =  " + ControlNow.Actions.Short(p[0]))); }
                var again = new TButton("새로 고침", BtnKind.Normal, ""); again.Click += (s, e) => RefreshPage();
                var clear = new TButton("기억 지우기", BtnKind.Normal, ""); clear.Click += (s, e) => { if (_demo) return; Rewind.Clear(); RefreshPage(); };
                Full(c, L.Row(again, clear));
            }
            f.Controls.Add(c);
            if (!_demo && !Rewind.On) return;

            var m2 = new TCard("매크로로 만들기");
            var secs = new[] { 5, 10, 20, 30, 60 };
            var seg = new TSegment(secs.Select(x => I18n.F("{0}초", x)).ToArray()) { SelectedIndex = Math.Max(0, Array.IndexOf(secs, _rwSecs)) };
            var body = new TInput(560); body.Box.Multiline = true; body.Box.AcceptsReturn = true; body.Box.ScrollBars = ScrollBars.Vertical; body.Height = T.Fh(22) * 9 + T.Dpi(10); body.Box.Height = body.Height - T.Dpi(10); T.DarkScroll(body.Box);
            var status = L.Text("", true, 700);
            void Make() { var t = Rewind.ToMacro(all, _rwSecs, _rwMoves, _rwReal); body.Text = t.Replace("\n", "\r\n"); status.Text = t.Length == 0 ? I18n.T("이 동안에는 보낸 입력이 없습니다.") : I18n.F("{0}줄", t.Split('\n').Length); status.ForeColor = T.Cur.SubText; }
            seg.SelectedIndexChanged += (s, e) => { _rwSecs = secs[Math.Max(0, seg.SelectedIndex)]; Make(); };
            Row(m2, "최근", seg);
            var real = new TCheck("기다린 시간도 그대로") { Checked = _rwReal }; real.CheckedChanged += (s, e) => { _rwReal = real.Checked; Make(); };
            var mv = new TCheck("커서 움직임도 넣기") { Checked = _rwMoves }; mv.CheckedChanged += (s, e) => { _rwMoves = mv.Checked; Make(); };
            Row(m2, "넣을 것", L.Stack(real, mv, L.Text("커서는 있던 곳에서 움직인 만큼만 되풀이해, 처음 자리가 다르면 다른 곳에 닿습니다.", true)));
            Full(m2, body);
            var save = new TButton("매크로로 저장", BtnKind.Primary, "");
            save.Click += (s, e) =>
            {
                var text = body.Text.Replace("\r\n", "\n").Trim(); if (text.Length == 0 || _demo) return;
                var bad = Macros.Check(text); if (bad.Count > 0) { status.Text = I18n.F("알 수 없는 줄: {0}", string.Join(", ", bad)); status.ForeColor = T.Cur.Warn; return; }
                var n = LayoutFile.CleanName(Dialogs.Input(this, "매크로 이름", "", "새 매크로")); if (n.Length == 0) return;
                var a = Macros.All; if (a.ContainsKey(n)) { Dialogs.Info(this, "같은 이름이 있습니다."); return; }
                a[n] = text; Macros.All = a; status.Text = I18n.F("'{0}' 매크로를 만들었습니다. '버튼' 탭에서 '매크로'로 고르면 됩니다.", n);
            };
            Full(m2, L.Row(save, status));
            Make(); f.Controls.Add(m2);

            var t2 = Told("버튼으로 다시 하기", "버튼에 'GripOn › 방금 한 조작 다시 하기'를 걸면, 2초 넘게 쉬기 전까지 이어서 한 키 · 클릭 · 스크롤을 한 번 더 합니다 (최대 20초). 하는 중에 또 누르면 멈춥니다.");
            var go = new TButton("버튼 바꾸기", BtnKind.Normal, ""); go.Click += (s, e) => ShowPage("buttons"); Full(t2, L.Row(go)); f.Controls.Add(t2);
        }
        static List<Rewind.Ev> DemoEvents()
        {
            var l = new List<Rewind.Ev>(); void M(double t, Pad p, string a) => l.Add(new Rewind.Ev { T = t, K = Rewind.What.Mark, A = (int)p, S = a + "\n" + (a.StartsWith("key:ctrl") ? I18n.T("편집") : "") });
            void K(double t, params int[] v) { foreach (var x in v) l.Add(new Rewind.Ev { T = t, K = Rewind.What.Down, A = x }); foreach (var x in v.Reverse()) l.Add(new Rewind.Ev { T = t + 0.08, K = Rewind.What.Up, A = x }); }
            M(21.5, Pad.A, "mouse:left"); K(21.5, Ledger.Mouse); M(23, Pad.A, "key:ctrl+c"); K(23, 0xA2, 'C'); M(24.1, Pad.Right, "key:right"); K(24.1, 0x27); M(25.4, Pad.B, "key:ctrl+v"); K(25.4, 0xA2, 'V'); M(26.2, Pad.RS, "key:enter"); K(26.2, 0x0D);
            Rewind.Clock = () => 30; return l;
        }

        // ── 연습 ──
        Practice _pr; readonly Timer _prTick = new Timer { Interval = 15 }; readonly System.Diagnostics.Stopwatch _prClock = new System.Diagnostics.Stopwatch(); Action _prShow;
        void StopPractice(bool redraw)
        {
            if (_pr == null && _meter == null) return;
            if (_pr != null && !_demo) _pr.Save();
            _prTick.Stop(); _meter = null; if (Engine.Instance != null) Engine.Instance.Captured = false;
            if (redraw && !IsDisposed) { RefreshPage(); _pr = null; } else _pr = null;
        }
        /// <summary>연습 · 재기를 이어 가며 이 페이지만 다시 그림</summary>
        void Redraw() { _staying = true; try { RefreshPage(); } finally { _staying = false; } }
        void StartCapture()
        {
            _prClock.Restart(); if (!_prWired) { _prWired = true; _prTick.Tick += (s, e) => PadTick(); Deactivate += (s, e) => { if (!DevShot.On) StopPractice(true); }; FormClosed += (s, e) => { StopPractice(false); _prTick.Dispose(); }; }
            if (Engine.Instance != null) Engine.Instance.Captured = true; _prTick.Start();
        }
        bool _prWired, _staying;
        void PadTick()
        {
            double dt = Math.Min(0.1, _prClock.Elapsed.TotalSeconds); _prClock.Restart(); var eng = Engine.Instance; if (eng == null) return;
            var s = eng.Last; if (eng.Connected == 0) s = new PadState();
            if (_meter != null) { _meter.Feed(s, dt); _meterShow?.Invoke(); return; }
            if (_pr == null) return;
            if ((s.Buttons & (Pad.Back | Pad.Start)) == (Pad.Back | Pad.Start)) { StopPractice(true); return; }
            if (_pr.Feed(s, dt)) { _prShow?.Invoke(); if (_pr.Over) { _prTick.Stop(); eng.Captured = false; _pr.Save(); Redraw(); return; } }
            if (_pr.Idle > 60 || eng.Connected == 0) StopPractice(true);
        }

        void BuildPractice(FlowLayoutPanel f)
        {
            Header(f, "배치 연습", "지금 배치를 문제로 냅니다. 동작 이름이 나오면 그 동작이 걸린 버튼을 누르세요. 연습하는 동안은 PC 가 조작되지 않습니다.");
            var c = new TCard("연습");
            var pr = _pr ?? (_demo ? new Practice(Plan.Read(""), 3) : null);
            if (pr != null && !pr.Over && pr.Now != null)
            {
                var big = new Label { AutoSize = true, Font = T.Cur.Header, ForeColor = T.Cur.Text, BackColor = Color.Transparent, UseMnemonic = false, MaximumSize = new Size(T.Dpi(760), 0) };
                var hint = L.Text("", true, 760); var res = L.Text("", false, 760); var cnt = L.Text("", true); var bar = new TProgress(420);
                void Show()
                {
                    var n = pr.Now; if (n == null || big.IsDisposed) return;
                    big.Text = ControlNow.Actions.Short(n.Act);
                    hint.Text = pr.Hint ? I18n.F("답: {0}", Practice.Name(n)) : I18n.T("어느 버튼일까요?");
                    res.Text = pr.Last == 1 ? I18n.F("맞았습니다 · {0}초", pr.Took.ToString("0.0")) : pr.Last == 2 ? I18n.F("{0} 은(는) 아닙니다", pr.LastPad) : pr.Last == 3 ? I18n.T("버튼은 맞습니다. 조금 더 길게 누르세요") : pr.Last == 4 ? I18n.T("버튼은 맞습니다. 짧게 누르세요") : " ";
                    res.ForeColor = pr.Last > 1 ? T.Cur.Warn : T.Cur.Text; cnt.Text = pr.Done + " / " + Practice.Round; bar.Value = pr.Done / (double)Practice.Round;
                }
                _prShow = Show; Show();
                Full(c, big); Full(c, hint); Full(c, res); Full(c, L.Row(bar, cnt));
                var stop = new TButton("그만하기", BtnKind.Normal, ""); stop.Click += (s, e) => StopPractice(true);
                Full(c, L.Row(stop, L.Text("컨트롤러로는 Back + Start 를 함께 누르면 끝납니다.", true)));
                f.Controls.Add(c);
            }
            if (pr == null || pr.Over || _demo)
            {
                if (_demo) c = new TCard("지난 결과");
                if (pr != null && pr.Done > 0) Full(c, L.Text(I18n.F("끝! {0}개 중 {1}개를 한 번에 맞혔고, 평균 {2}초 걸렸습니다.", pr.Done, pr.Right, pr.Average.ToString("0.0")), false, 760));
                bool ready = Engine.Instance != null && Engine.Instance.Connected > 0;
                var go = new TButton(pr != null ? "한 번 더" : "연습 시작", BtnKind.Primary, "") { Enabled = ready || _demo };
                go.Click += (s, e) => { if (_demo) return; var p = new Practice(Plan.Read(Engine.ActiveProfile)); if (p.Items.Count < 2) { Dialogs.Info(this, "연습할 동작이 두 개 이상 있어야 합니다."); return; } _pr = p; StartCapture(); Redraw(); };
                var forget = new TButton("기록 지우기", BtnKind.Normal, ""); forget.Click += (s, e) => { if (_demo) return; Practice.Forget(); _pr = null; RefreshPage(); };
                Full(c, L.Row(go, forget, L.Text(ready || _demo ? I18n.F("{0}문제 · 1분이면 됩니다", Practice.Round) : I18n.T("컨트롤러를 연결하면 시작할 수 있습니다."), true)));
                f.Controls.Add(c);
                var weak = (pr ?? new Practice(Plan.Read(Engine.ActiveProfile))).Weak(5);
                if (_demo) weak = new List<Practice.Item> { new Practice.Item { Act = "system:taskview", Button = Pad.Back, Asked = 4, Missed = 2, Ms = 2900 }, new Practice.Item { Act = "mouse:forward", Button = Pad.RB, Asked = 5, Missed = 1, Ms = 1800 } };
                if (weak.Count > 0)
                {
                    var w = Told("더 연습할 것", "틀리거나 오래 걸린 동작은 다음 연습에서 더 자주 나옵니다.");
                    foreach (var x in weak) Row(w, Practice.Name(x), L.Text(ControlNow.Actions.Short(x.Act) + "   ·   " + I18n.F("{0}번 중 {1}번 틀림 · {2}초", x.Asked, x.Missed, (x.Ms / 1000).ToString("0.0")), true));
                    f.Controls.Add(w);
                }
            }
            if (!_demo && _pr != null && _pr.Over) _pr = null;
        }

        // ── 🧪 스틱 재기 (스틱 탭) ──
        StickMeter _meter; Action _meterShow; static StickMeter _measured;
        TCard MeterCard()
        {
            var c = Told("🧪 " + I18n.T("스틱 재기"), "손을 뗀 스틱이 얼마나 쏠리고 떨리는지, 끝까지 밀리는지 10초 동안 재서 데드존을 권합니다. 재는 동안 커서는 움직이지 않습니다.");
            var big = L.Text(" ", false, 760); var st = L.Text("", true, 760); var bar = new TProgress(420);
            string Say(string name, StickMeter.Stick k) => I18n.F("{0}: 쏠림 {1}% · 손 뗀 채 가장 멀리 {2}%", I18n.T(name), (k.Center * 100).ToString("0.0"), (k.RestMax * 100).ToString("0.0"))
                + (k.Round >= 0.8 ? " · " + (k.Low >= 0.97 ? I18n.T("모든 방향 끝까지 감") : I18n.F("가장 덜 가는 방향 {0}%", (k.Low * 100).ToString("0"))) : "");
            void Result(StickMeter m)
            {
                Full(c, L.Text(Say("왼쪽 스틱", m.L), false, 760)); Full(c, L.Text(Say("오른쪽 스틱", m.R), false, 760));
                int sug = (int)Math.Round(m.Suggest * 100);
                var use = new TButton(I18n.F("데드존을 {0}% 로", sug), BtnKind.Primary, ""); use.Click += (s, e) => { if (_demo) return; Engine.Deadzone = sug / 100.0; RefreshPage(); };
                Full(c, L.Row(use, L.Text(I18n.F("지금 {0}%", (int)Math.Round(Engine.Deadzone * 100)), true)));
            }
            if (_meter != null)
            {
                _meterShow = () =>
                {
                    var m = _meter; if (m == null || big.IsDisposed) return;
                    big.Text = m.Step == 0 ? I18n.T("스틱에서 손을 떼고 기다리세요") : I18n.T("두 스틱을 끝까지 민 채 천천히 두 바퀴 돌리세요");
                    st.Text = I18n.F("{0}초 남음", Math.Ceiling(m.Left)); bar.Value = 1 - m.Left / (m.Step == 0 ? StickMeter.RestTime : StickMeter.TurnTime);
                    if (m.Step >= 2) { _measured = m; StopPractice(true); }
                    else if (Engine.Instance.Connected == 0) StopPractice(true);
                };
                _meterShow(); Full(c, big); Full(c, L.Row(bar, st)); return c;
            }
            if (_demo) { var m = new StickMeter(); m.L.Center = 0.031; m.L.RestMax = 0.072; m.L.Round = 1; m.L.Low = 0.99; m.R.Center = 0.012; m.R.RestMax = 0.038; m.R.Round = 1; m.R.Low = 0.94; Result(m); }
            else if (_measured?.Step == 3) Full(c, L.Text("재는 동안 스틱이 움직였습니다. 손을 떼고 다시 해 주세요.", false, 760));
            else if (_measured != null) Result(_measured);
            bool ready = _demo || Engine.Instance != null && Engine.Instance.Connected > 0;
            var go = new TButton("재기 시작", BtnKind.Normal, "") { Enabled = ready }; go.Click += (s, e) => { if (_demo) return; _meter = new StickMeter(); StartCapture(); Redraw(); };
            Full(c, L.Row(go, L.Text(ready ? "" : I18n.T("컨트롤러를 연결하면 시작할 수 있습니다."), true)));
            return c;
        }

        // ── (개발 · 검수용) --shot --bottom · --dlg ──
        internal static void ScrollDown(Control f) { foreach (Control c in f.Controls) { if (c is Panel p && p.AutoScroll && p.VerticalScroll.Visible) p.AutoScrollPosition = new Point(0, 100000); ScrollDown(c); } }
        public override IEnumerable<KeyValuePair<string, Action>> DevDialogs(string page)
        {
            foreach (var d in base.DevDialogs(page)) yield return d;
            if (page == "buttons") yield return new KeyValuePair<string, Action>("import", () => AskImport(LayoutFile.Parse("{\"app\":\"GripOn\",\"kind\":\"layout\",\"version\":1,\"name\":\"Video\",\"apps\":\"vlc\",\"buttons\":{\"A\":\"media:playpause\",\"B\":\"app:tool.exe\",\"X\":\"macro:note\"},\"macros\":{\"note\":\"key win+r\\ntext notepad\\nkey enter\"}}"), out _));
            if (page == "home") yield return new KeyValuePair<string, Action>("overlay", () => { var p = Plan.Read(""); var y = new Plan.Layer { No = 1, When = "hold:LB", Hold = Pad.LB, Name = I18n.T("편집"), Left = "arrows", Right = "" }; y.Bind[Pad.A] = "key:ctrl+c"; y.Bind[Pad.B] = "key:ctrl+v"; p.Layers.Add(y); p.Long[Pad.X] = "media:mute"; using (var h = new HelpForm(p, y.Name)) h.ShowDialog(this); });
        }

        // ── 배치 보기 (화면 위) ──
        static HelpForm _help; static Timer _helpOff;
        /// <summary>엔진이 알려 줌 (뒤 스레드): 버튼을 누르는 동안 보이기</summary>
        void OnHelp() { try { BeginInvoke(new Action(() => { if (Engine.Instance.Help) ShowHelp(0); else CloseHelp(); })); } catch (InvalidOperationException) { } }
        internal static void ShowHelp(int ms)
        {
            CloseHelp(); _help = new HelpForm(Plan.Read(Engine.ActiveProfile)); _help.ShowQuietly();
            if (ms > 0) { _helpOff = new Timer { Interval = ms }; _helpOff.Tick += (s, e) => CloseHelp(); _helpOff.Start(); }
        }
        internal static void CloseHelp() { _helpOff?.Dispose(); _helpOff = null; var h = _help; _help = null; if (h != null && !h.IsDisposed) { h.Close(); h.Dispose(); } }
    }

    /// <summary>지금 배치를 화면 아래에 띄움. 포커스를 가져오지 않고 클릭도 지나감</summary>
    public sealed class HelpForm : Form
    {
        readonly Plan _plan; readonly Timer _t = new Timer { Interval = 100 }; string _layer = null;
        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80 | 0x20 | 0x80000 | 0x8; return p; } }   // NOACTIVATE · TOOLWINDOW · TRANSPARENT · LAYERED · TOPMOST
        readonly string _fixed;   // 검수용: 이 층이 켜진 모습
        public HelpForm(Plan p, string layer = null)
        {
            _plan = p; _fixed = layer; Load += (s, e) => { _layer = Now; Fit(); }; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = T.Cur.Surface; Opacity = 0.96; DoubleBuffered = true; Font = T.Cur.Font; Text = "GripOn";
            _t.Tick += (s, e) => { var n = Now; if (n != _layer) { _layer = n; Fit(); Invalidate(); } }; _t.Start();
        }
        string Now => _fixed ?? Engine.Instance?.LayerNow ?? "";
        Plan.Layer Layer => _plan.Layers.FirstOrDefault(y => y.Name == _layer && _layer.Length > 0);
        int ColW => T.Dpi(400); int RowH => T.Fh(26); int Pad_ => T.Dpi(18);
        static readonly Pad[] Order = { Pad.A, Pad.B, Pad.X, Pad.Y, Pad.LB, Pad.RB, Pad.LT, Pad.RT, Pad.LS, Pad.RS, Pad.Up, Pad.Down, Pad.Left, Pad.Right, Pad.Back, Pad.Start };
        void Fit()
        {
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea; int w = Math.Min(wa.Width - 20, ColW * 2 + Pad_ * 2), h = Math.Min(wa.Height - 20, Pad_ * 2 + RowH * (Order.Length / 2 + 2) + T.Dpi(10));
            Bounds = new Rectangle(wa.Left + (wa.Width - w) / 2, wa.Bottom - h - T.Dpi(24), w, h);
        }
        public void ShowQuietly() { _layer = Now; Fit(); Show(); }
        protected override void Dispose(bool d) { if (d) _t.Dispose(); base.Dispose(d); }
        static string Role(string r) => I18n.T(r == "mouse" ? "마우스" : r == "scroll" ? "스크롤" : r == "arrows" ? "방향키" : r == "gesture" ? "튕기기 제스처" : "없음");
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; var y = Layer; const TextFormatFlags F = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            using (var pen = new Pen(t.Border)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            string head = (_plan.Prof.Length > 0 ? _plan.Prof : I18n.T("기본 배치")) + (y != null ? "  ·  " + y.Name : "");
            TextRenderer.DrawText(g, head, t.Bold, new Rectangle(Pad_, Pad_, Width - Pad_ * 2, RowH), y != null ? t.Accent : t.Text, F);
            int cw = (Width - Pad_ * 2) / 2, kw = T.Dpi(64), half = Order.Length / 2;
            for (int i = 0; i < Order.Length; i++)
            {
                var b = Order[i]; int x = Pad_ + i / half * cw, top = Pad_ + RowH * (i % half + 1) + T.Dpi(4); string a = null; bool own = y != null && y.Bind.TryGetValue(b, out a);
                if (!own) a = _plan.Act[b];
                string s = y != null && y.Hold == b ? I18n.T("(누르는 중)") : Actions.Short(a); if (!own && _plan.Long.TryGetValue(b, out var l)) s += "  /  " + I18n.T("꾹") + ": " + Actions.Short(l);
                var hold = y == null ? _plan.TriggerOf(b) : null; if (hold != null) s += "  /  " + I18n.T("꾹") + ": " + hold.Name;
                TextRenderer.DrawText(g, b.ToString(), t.Bold, new Rectangle(x, top, kw, RowH), t.SubText, F);
                TextRenderer.DrawText(g, s, own ? t.Bold : t.Font, new Rectangle(x + kw, top, cw - kw - T.Dpi(12), RowH), own ? t.Accent : t.Text, F);
            }
            string sl = y != null && y.Left.Length > 0 ? y.Left : _plan.Left, sr = y != null && y.Right.Length > 0 ? y.Right : _plan.Right;
            TextRenderer.DrawText(g, I18n.T("왼쪽 스틱") + ": " + Role(sl) + "     " + I18n.T("오른쪽 스틱") + ": " + Role(sr), t.Small, new Rectangle(Pad_, Pad_ + RowH * (half + 1) + T.Dpi(8), Width - Pad_ * 2, RowH), t.SubText, F);
        }
    }
}
