// 배치: 상황 층 · 누르는 방식(연타 · 눌러 두기) · 엔진이 쓰는 묶음(Plan) · 배치 파일(.gripon) 내보내기 · 가져오기
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NowKit;

namespace ControlNow
{
    public static class Lay
    {
        public const int Layers = 3;
        /// <summary>설정이 바뀜: 엔진이 다음 번에 바로 다시 읽음 (그 밖에는 0.25초마다)</summary>
        public static volatile bool Dirty = true;
        static string P(string prof) => string.IsNullOrEmpty(prof) ? "" : "p." + prof + ".";
        static void Set(string k, object v) { if (v == null && Kit.GetRaw(k) == null) return; Kit.Set(k, v); Dirty = true; }

        // ── 누르는 방식 ──
        public static readonly string[] Ways = { "", "turbo", "latch" };
        public static string Way(string prof, Pad p) { var g = Kit.Get("way." + p, ""); var w = string.IsNullOrEmpty(prof) ? g : Kit.Get(P(prof) + "way." + p, g); return Ways.Contains(w) ? w : ""; }
        /// <summary>프로필에서 보통으로 = "-" 로 적어 기본 배치를 따르지 않게</summary>
        public static void SetWay(string prof, Pad p, string w) => Set(P(prof) + "way." + p, string.IsNullOrEmpty(w) ? string.IsNullOrEmpty(prof) || Kit.Get("way." + p, "") == "" ? null : "-" : w);
        /// <summary>1초에 몇 번</summary>
        public static double TurboRate { get => Engine.Num("turbo.rate", 8, 2, 20); set => Set("turbo.rate", value); }
        /// <summary>연타해도 되는 동작 (프로그램 실행 · 매크로 · 잠금 같은 것은 연타하지 않음)</summary>
        public static bool CanTurbo(string act) { Actions.Split(act, out var t, out _); return t == "mouse" || t == "key" || t == "media"; }

        // ── 상황 층 ──
        /// <summary>층을 켤 수 있는 버튼 (Back · Start · 가이드는 켜기 · 끄기에 쓰여 뺌)</summary>
        public static readonly Pad[] Triggers = { Pad.LB, Pad.RB, Pad.LT, Pad.RT, Pad.LS, Pad.RS, Pad.A, Pad.B, Pad.X, Pad.Y, Pad.Up, Pad.Down, Pad.Left, Pad.Right };
        public static string[] Whens => new[] { "" }.Concat(Triggers.Select(p => "hold:" + p)).Concat(new[] { "typing", "full" }).ToArray();
        public static bool OwnLayers(string prof) => !string.IsNullOrEmpty(prof) && Kit.GetBool(P(prof) + "layers.own", false);
        static string LP(string prof, int n) => (OwnLayers(prof) ? P(prof) : "") + "layer." + n + ".";
        /// <summary>프로필이 자기 층을 따로 갖기 시작: 지금 기본 배치의 층을 복사</summary>
        public static void SetOwnLayers(string prof, bool own)
        {
            if (string.IsNullOrEmpty(prof) || own == OwnLayers(prof)) return;
            for (int n = 1; n <= Layers; n++) foreach (var k in LayerKeys(n)) Set(P(prof) + k, own ? Kit.GetRaw(k) : null);
            Set(P(prof) + "layers.own", own ? (object)true : null);
        }
        static IEnumerable<string> LayerKeys(int n) => new[] { "when", "name", "left", "right" }.Concat(Engine.Buttons.Select(b => "bind." + b)).Select(k => "layer." + n + "." + k);
        public static string LayerWhen(string prof, int n) { var w = Kit.Get(LP(prof, n) + "when", ""); return Whens.Contains(w) ? w : ""; }
        public static void SetLayerWhen(string prof, int n, string w) => Set(LP(prof, n) + "when", string.IsNullOrEmpty(w) ? null : w);
        public static string LayerName(string prof, int n) { var s = Kit.Get(LP(prof, n) + "name", "").Trim(); return s.Length > 0 ? s : I18n.F("층 {0}", n); }
        public static string LayerRawName(string prof, int n) => Kit.Get(LP(prof, n) + "name", "");
        public static void SetLayerName(string prof, int n, string s) => Set(LP(prof, n) + "name", string.IsNullOrWhiteSpace(s) ? null : s.Trim());
        /// <summary>층의 버튼 동작 ("" = 아래 배치 그대로)</summary>
        public static string LayerBinding(string prof, int n, Pad p) => Kit.Get(LP(prof, n) + "bind." + p, "");
        public static void SetLayerBinding(string prof, int n, Pad p, string a) => Set(LP(prof, n) + "bind." + p, string.IsNullOrEmpty(a) ? null : a);
        public static string LayerStick(string prof, int n, bool left) { var r = Kit.Get(LP(prof, n) + (left ? "left" : "right"), ""); return Engine.Roles.Contains(r) ? r : ""; }
        public static void SetLayerStick(string prof, int n, bool left, string r) => Set(LP(prof, n) + (left ? "left" : "right"), string.IsNullOrEmpty(r) ? null : r);

        public static string WhenText(string w) => string.IsNullOrEmpty(w) ? I18n.T("쓰지 않음") : w == "typing" ? I18n.T("글자를 입력하는 중") : w == "full" ? I18n.T("전체 화면 창이 앞에 있을 때") : I18n.F("{0} 을(를) 누르는 동안", w.Substring(5));

        /// <summary>프로필의 모든 설정 이름 (지울 때)</summary>
        public static IEnumerable<string> KeysOf(string prof) =>
            new[] { "apps", "layers.own" }.Concat(Engine.Buttons.SelectMany(b => new[] { "bind." + b, "long." + b, "way." + b })).Concat(Enumerable.Range(1, Layers).SelectMany(LayerKeys)).Select(k => "p." + prof + "." + k);
    }

    /// <summary>엔진이 한 번에 읽는 지금 배치. 설정을 매번 찾지 않게 묶어 둠</summary>
    public sealed class Plan
    {
        public sealed class Layer { public int No; public string When, Name, Left, Right; public Pad Hold; public readonly Dictionary<Pad, string> Bind = new Dictionary<Pad, string>(); }
        public string Prof, Left, Right;
        public readonly Dictionary<Pad, string> Act = new Dictionary<Pad, string>(), Long = new Dictionary<Pad, string>(), Way = new Dictionary<Pad, string>();
        public readonly List<Layer> Layers = new List<Layer>();
        /// <summary>처리하는 차례: 층을 켜는 버튼이 먼저 (같은 순간에 눌러도 층이 켜지게)</summary>
        public Pad[] Order = Engine.Buttons;
        public double Speed, Curve, Dead, Scroll, Trigger, LongTime, Precise, Turbo; public bool Invert, Typing;

        public static Plan Read(string prof)
        {
            var p = new Plan { Prof = prof, Left = Engine.LeftRole, Right = Engine.RightRole, Speed = Engine.Speed, Curve = Engine.Curve, Dead = Engine.Deadzone, Scroll = Engine.ScrollSpeed, Invert = Engine.ScrollInvert,
                Trigger = Engine.TriggerAt, LongTime = Engine.LongTime, Precise = Engine.PrecisionFactor, Turbo = Lay.TurboRate };
            if (p.Right == "gesture" && !Labs.On(Labs.Gesture)) p.Right = "scroll";   // 실험실을 끄면 기본(스크롤)으로
            foreach (var b in Engine.Buttons)
            {
                string a = Engine.Binding(prof, b), l = Engine.LongBinding(prof, b), w = Lay.Way(prof, b);
                p.Act[b] = a; if (Engine.HasLong(l)) p.Long[b] = l;
                if (w == "turbo" && Lay.CanTurbo(a) || w == "latch" && Actions.IsHold(a)) p.Way[b] = w;
            }
            for (int n = 1; n <= Lay.Layers; n++)
            {
                string w = Lay.LayerWhen(prof, n); if (w.Length == 0) continue;
                var y = new Layer { No = n, When = w, Name = Lay.LayerName(prof, n), Left = Lay.LayerStick(prof, n, true), Right = Lay.LayerStick(prof, n, false) };
                if (w.StartsWith("hold:")) { Enum.TryParse(w.Substring(5), out y.Hold); if (p.Layers.Any(x => x.Hold == y.Hold)) continue; }   // 같은 버튼이면 앞의 층이 이김
                p.Typing |= w == "typing";
                foreach (var b in Engine.Buttons) { var a = Lay.LayerBinding(prof, n, b); if (a.Length > 0 && b != y.Hold) y.Bind[b] = a; }
                p.Layers.Add(y);
            }
            if (p.Layers.Any(y => y.Hold != Pad.None)) p.Order = Engine.Buttons.OrderBy(b => p.TriggerOf(b) != null ? 0 : 1).ToArray();
            return p;
        }
        public Layer TriggerOf(Pad b) => Layers.FirstOrDefault(y => y.Hold == b && y.Hold != Pad.None);
    }

    /// <summary>배치 파일 (.gripon): 버튼 · 꾹 누르기 · 방식 · 층 · (원하면) 매크로와 글자. 남이 준 파일이라고 보고 읽는다:
    /// 프로그램 실행 · TapDeck 버튼은 절대 가져오지 않고, 매크로 · 글자 입력은 내용을 보고 허락할 때만, 모르는 것은 버림</summary>
    public sealed class LayoutFile
    {
        public const int MaxBytes = 256 * 1024, MaxName = 40, MaxText = 500, MaxMacro = 8000, MaxMacros = 50;
        public string Name = "", Apps = "";
        public readonly Dictionary<Pad, string> Bind = new Dictionary<Pad, string>(), Long = new Dictionary<Pad, string>(), Way = new Dictionary<Pad, string>();
        public readonly List<Plan.Layer> Layers = new List<Plan.Layer>();
        public readonly Dictionary<string, string> Macros = new Dictionary<string, string>();
        /// <summary>버린 것 · 글자를 치는 것 (사람에게 보여 줄 글)</summary>
        public readonly List<string> Dropped = new List<string>(), Typed = new List<string>();

        public static string CleanName(string s)
        {
            s = new string((s ?? "").Where(c => !char.IsControl(c) && c != '.').ToArray()).Trim();
            return s.Length > MaxName ? s.Substring(0, MaxName).Trim() : s;
        }
        static bool Types(string act) { Actions.Split(act, out var t, out _); return t == "text" || t == "macro"; }

        // ── 내보내기 ──
        public static string Export(string prof, bool withTyping)
        {
            string Out(string a) { Actions.Split(a, out var t, out _); return t == "app" || t == "deck" || Types(a) && !withTyping ? null : a; }   // 프로그램 위치에는 사용자 이름이 들어 있을 수 있음
            var used = new HashSet<string>();
            Dictionary<string, object> Map(IEnumerable<KeyValuePair<Pad, string>> xs)
            {
                var d = new Dictionary<string, object>();
                foreach (var x in xs) { var a = Out(x.Value); if (a == null) continue; d[x.Key.ToString()] = a; Actions.Split(a, out var t, out var v); if (t == "macro") used.Add(v); }
                return d;
            }
            var p = Plan.Read(prof);
            var o = MiniJson.O("app", "GripOn", "kind", "layout", "version", 1.0, "name", prof.Length > 0 ? prof : I18n.T("내 배치"));
            if (prof.Length > 0) o["apps"] = Engine.ProfileApps(prof);
            o["buttons"] = Map(p.Act); o["long"] = Map(p.Long); o["way"] = p.Way.ToDictionary(k => k.Key.ToString(), k => (object)k.Value);
            o["layers"] = p.Layers.Select(y => (object)MiniJson.O("when", y.When, "name", y.Name, "left", y.Left, "right", y.Right, "buttons", Map(y.Bind))).ToList();
            if (used.Count > 0) { var all = ControlNow.Macros.All; o["macros"] = used.Where(all.ContainsKey).ToDictionary(k => k, k => (object)all[k]); }
            return MiniJson.Write(o);
        }

        // ── 읽기 ──
        public static LayoutFile Load(string path)
        {
            var fi = new FileInfo(path);
            if (!fi.Exists) throw new IOException(I18n.T("파일을 찾지 못했습니다."));
            if (fi.Length > MaxBytes) throw new IOException(I18n.T("배치 파일이라기에는 너무 큽니다."));
            return Parse(File.ReadAllText(path, Encoding.UTF8));
        }
        public static LayoutFile Parse(string text)
        {
            object o = null; try { if (text.Length <= MaxBytes) o = MiniJson.Parse(text); } catch { }
            if (MiniJson.Obj(o) == null || MiniJson.Str(o, "app") != "GripOn" || MiniJson.Str(o, "kind") != "layout") throw new FormatException(I18n.T("GripOn 배치 파일이 아닙니다."));
            if (MiniJson.Num(o, 0, "version") > 1) throw new FormatException(I18n.T("더 새로운 GripOn 에서 만든 파일입니다. GripOn 을 업데이트한 뒤 다시 해 주세요."));
            var f = new LayoutFile { Name = CleanName(MiniJson.Str(o, "name")) };
            f.Apps = string.Join(", ", (MiniJson.Str(o, "apps") ?? "").Split(',', ';', '\n').Select(x => x.Trim()).Where(x => x.Length > 0 && x.Length <= 60 && x.IndexOfAny(Path.GetInvalidFileNameChars()) < 0).Take(30));
            foreach (var m in MiniJson.Obj(MiniJson.Get(o, "macros")) ?? new Dictionary<string, object>())
            {
                string n = CleanName(m.Key), b = ((m.Value as string) ?? "").Replace("\r", "").Trim();
                if (n.Length == 0 || b.Length == 0 || f.Macros.Count >= MaxMacros || b.Length > MaxMacro || ControlNow.Macros.Check(b).Count > 0) { f.Dropped.Add(I18n.F("매크로 '{0}'", n)); continue; }
                f.Macros[n] = b;
            }
            f.Take(MiniJson.Get(o, "buttons"), f.Bind, ""); f.Take(MiniJson.Get(o, "long"), f.Long, I18n.T("꾹 누르기") + " ");
            foreach (var w in MiniJson.Obj(MiniJson.Get(o, "way")) ?? new Dictionary<string, object>()) if (Button(w.Key, out var p) && w.Value is string s && s.Length > 0 && Lay.Ways.Contains(s)) f.Way[p] = s;
            foreach (var y in (MiniJson.Arr(MiniJson.Get(o, "layers")) ?? new List<object>()).Take(Lay.Layers))
            {
                string when = MiniJson.Str(y, "when") ?? ""; if (when.Length == 0 || !Lay.Whens.Contains(when)) continue;
                string R(string k) { var r = MiniJson.Str(y, k) ?? ""; return Engine.Roles.Contains(r) ? r : ""; }
                var l = new Plan.Layer { No = f.Layers.Count + 1, When = when, Name = CleanName(MiniJson.Str(y, "name")), Left = R("left"), Right = R("right") };
                f.Take(MiniJson.Get(y, "buttons"), l.Bind, (l.Name.Length > 0 ? l.Name : I18n.F("층 {0}", l.No)) + " "); f.Layers.Add(l);
            }
            foreach (var m in f.Macros) f.Typed.Add(I18n.F("매크로 '{0}'", m.Key) + ":\n" + m.Value);
            return f;
        }
        static bool Button(string s, out Pad p) => Enum.TryParse(s, false, out p) && Engine.Buttons.Contains(p);
        void Take(object from, Dictionary<Pad, string> to, string where)
        {
            foreach (var x in MiniJson.Obj(from) ?? new Dictionary<string, object>())
            {
                if (!Button(x.Key, out var p)) continue;
                var a = Safe(x.Value as string);
                if (a == null) { Dropped.Add(where + p + ": " + Short(x.Value as string)); continue; }
                to[p] = a; Actions.Split(a, out var t, out var v); if (t == "text") Typed.Add(where + p + ": " + v);
            }
        }
        static string Short(string s) { s = new string((s ?? "?").Where(c => !char.IsControl(c)).ToArray()); return s.Length > 80 ? s.Substring(0, 80) + "…" : s; }
        /// <summary>가져와도 되는 동작이면 다듬어서, 아니면 null</summary>
        string Safe(string a)
        {
            if (a == null || a.Length > MaxText + 20) return null;
            Actions.Split(a, out var t, out var v);
            switch (t)
            {
                case "app": case "deck": return null;
                case "text": v = new string(v.Where(c => !char.IsControl(c)).ToArray()); return v.Length == 0 ? null : "text:" + v;
                case "macro": v = CleanName(v); return Macros.ContainsKey(v) ? "macro:" + v : null;
            }
            return Actions.Valid(a) ? a : null;
        }

        /// <summary>새 프로필로 넣음 (지금 있는 배치 · 매크로는 바꾸지 않음). 만든 프로필 이름을 돌려줌</summary>
        public string Apply(bool withTyping)
        {
            string name = Name.Length > 0 ? Name : I18n.T("가져온 배치"), n0 = name; var have = Engine.Profiles;
            for (int i = 2; have.Contains(name); i++) name = n0 + " (" + i + ")";
            var ren = new Dictionary<string, string>();
            if (withTyping && Macros.Count > 0)
            {
                var all = ControlNow.Macros.All;
                foreach (var m in Macros) { string k = m.Key; for (int i = 2; all.TryGetValue(k, out var b) && b != m.Value; i++) k = m.Key + " (" + i + ")"; all[k] = m.Value; ren[m.Key] = k; }
                ControlNow.Macros.All = all;
            }
            string Use(string a) { if (!Types(a)) return a; if (!withTyping) return null; Actions.Split(a, out var t, out var v); return t == "macro" ? "macro:" + ren[v] : a; }
            Engine.CreateProfile(name, Apps);
            foreach (var p in Engine.Buttons)
            {
                // 가져오지 않은 버튼은 '없음': 다른 사람의 배치에 내 기본 배치가 섞이지 않게
                Engine.SetBinding(name, p, Bind.TryGetValue(p, out var a) && Use(a) is string u ? u : p == Pad.Guide ? "control:toggle" : "none");
                Engine.SetLongBinding(name, p, Long.TryGetValue(p, out var l) && Use(l) is string ul ? ul : Engine.HasLong(Engine.LongBinding("", p)) ? "-" : "none");
                Lay.SetWay(name, p, Way.TryGetValue(p, out var w) ? w : "");
            }
            Lay.SetOwnLayers(name, true);
            for (int n = 1; n <= Lay.Layers; n++)
            {
                var y = n <= Layers.Count ? Layers[n - 1] : null;
                Lay.SetLayerWhen(name, n, y?.When); Lay.SetLayerName(name, n, y?.Name); Lay.SetLayerStick(name, n, true, y?.Left); Lay.SetLayerStick(name, n, false, y?.Right);
                foreach (var p in Engine.Buttons) Lay.SetLayerBinding(name, n, p, y != null && y.Bind.TryGetValue(p, out var a) ? Use(a) : null);
            }
            return name;
        }
    }
}
