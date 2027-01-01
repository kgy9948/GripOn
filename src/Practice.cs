// 조합 연습 (내 배치를 문제로 내고 맞히기) · 🧪 스틱 재기 (떨림 · 쏠림 · 끝까지 가는지). 화면 없이도 시험할 수 있게 계산만 여기에
using System;
using System.Collections.Generic;
using System.Linq;
using NowKit;

namespace ControlNow
{
    /// <summary>연습: 동작 이름을 보고 그 동작이 걸린 버튼을 누름. 틀리거나 오래 걸린 것이 더 자주 나옴</summary>
    public sealed class Practice
    {
        public sealed class Item { public Pad Button, Hold; public bool Long; public string Act, Layer, Key; public int Asked, Missed; public double Ms; }
        public const int Round = 12;
        public readonly List<Item> Items;
        public Item Now { get; private set; }
        public int Done { get; private set; }
        public int Right { get; private set; }
        public int Missed { get; private set; }
        public bool Over => Done >= Round || Items.Count == 0;
        /// <summary>방금 결과: 0 = 아직 · 1 = 맞음 · 2 = 다른 버튼 · 3 = 너무 짧게 · 4 = 너무 길게</summary>
        public int Last { get; private set; }
        public Pad LastPad { get; private set; }
        public double Took { get; private set; }
        /// <summary>틀렸거나 5초가 지나 답을 보여 줌</summary>
        public bool Hint => _miss > 0 || _t >= 5;
        /// <summary>아무것도 누르지 않은 지 (초)</summary>
        public double Idle { get; private set; }
        readonly double _long; readonly Random _r; readonly List<double> _times = new List<double>();
        public double Average => _times.Count == 0 ? 0 : _times.Average();
        Pad _prev; double _t, _down; int _miss; Pad _at; bool _fresh = true;

        public Practice(Plan p, int? seed = null)
        {
            _long = p.LongTime; _r = seed is int s ? new Random(s) : new Random();
            Items = Make(p); Load(); Next();
        }
        static List<Item> Make(Plan p)
        {
            var l = new List<Item>();
            void Add(Pad b, string act, bool lng, Plan.Layer y)
            {
                if (act == "none" || b == Pad.Guide || l.Count(x => x.Act == act) >= 2) return;
                l.Add(new Item { Button = b, Hold = y?.Hold ?? Pad.None, Long = lng, Act = act, Layer = y?.Name ?? "", Key = (y != null ? y.Hold + "+" : "") + b + (lng ? "*" : "") + "=" + act });
            }
            foreach (var b in Engine.Buttons) { Add(b, p.Act[b], false, null); if (p.Long.TryGetValue(b, out var lg) && p.TriggerOf(b) == null) Add(b, lg, true, null); }
            foreach (var y in p.Layers.Where(y => y.Hold != Pad.None)) foreach (var x in y.Bind) Add(x.Key, x.Value, false, y);
            return l;
        }
        /// <summary>같은 동작이 두 곳에 걸려 있으면 어느 쪽을 눌러도 맞음</summary>
        bool Same(Pad b, bool lng, Pad hold) => Items.Any(x => x.Act == Now.Act && x.Button == b && x.Long == lng && x.Hold == hold);

        void Next()
        {
            _t = 0; _miss = 0; _at = Pad.None; if (Over) { Now = null; return; }
            var old = Now; var pool = Items.Count > 1 ? Items.Where(x => x != old).ToList() : Items;
            double W(Item x) => x.Asked == 0 ? 2.5 : 1 + 4.0 * x.Missed / x.Asked + Math.Min(2, x.Ms / 1500);
            double r = _r.NextDouble() * pool.Sum(W); foreach (var x in pool) { Now = x; r -= W(x); if (r <= 0) break; }
        }
        /// <summary>컨트롤러 상태를 넣음. 무엇인가 바뀌었으면 true</summary>
        public bool Feed(PadState s, double dt)
        {
            var cur = s.Connected ? s.Buttons : Pad.None; var was = _prev; _prev = cur;
            if (_fresh) { _fresh = cur != Pad.None; return false; }   // 시작할 때 누르고 있던 버튼은 뗄 때까지 무시
            if (Now == null) return false;
            bool hint = Hint; _t += dt; Idle = cur == was ? Idle + dt : 0;
            var down = cur & ~was; var up = was & ~cur;
            if (_at != Pad.None && (cur & _at) != 0)
            {
                _down += dt;
                if (Items.Any(x => x.Button == _at && x.Long) && _down >= _long) { var b = _at; _at = Pad.None; return Judge(b, true, Pad.None); }
            }
            if (down != 0)
            {
                foreach (var b in Engine.Buttons)
                {
                    if ((down & b) == 0) continue;
                    var hold = Items.Select(x => x.Hold).FirstOrDefault(h => h != Pad.None && h != b && (cur & h) != 0 && Items.Any(x => x.Hold == h && x.Button == b));
                    if (hold != Pad.None) { _at = Pad.None; return Judge(b, false, hold); }
                    bool late = Items.Any(x => x.Button == b && x.Long) || Items.Any(x => x.Hold == b);   // 뗄 때 정해지는 버튼
                    if (late) { _at = b; _down = 0; } else return Judge(b, false, Pad.None);
                }
            }
            else if (_at != Pad.None && (up & _at) != 0)
            {
                var b = _at; _at = Pad.None;
                if (_down > Math.Max(0.35, _long) && Items.Any(x => x.Hold == b)) return true;   // 층 버튼만 눌렀다 뗌: 세지 않음
                return Judge(b, false, Pad.None);
            }
            return hint != Hint;
        }
        bool Judge(Pad b, bool lng, Pad hold)
        {
            LastPad = b;
            if (Same(b, lng, hold))
            {
                Took = _t; _times.Add(_t); Last = 1; Done++; if (_miss == 0) Right++;
                Now.Ms = Now.Asked == 0 ? _t * 1000 : Now.Ms * 0.6 + _t * 400; Now.Asked++; if (_miss > 0) Now.Missed++;
                Next(); return true;
            }
            Last = Same(b, !lng, hold) ? (lng ? 4 : 3) : 2; _miss++; Missed++;
            return true;
        }
        public static string Name(Item x) => (x.Hold != Pad.None ? x.Hold + " + " : "") + x.Button + (x.Long ? " (" + I18n.T("꾹") + ")" : "");
        /// <summary>가장 자주 틀리거나 느린 것</summary>
        public List<Item> Weak(int n = 3) => Items.Where(x => x.Asked > 0 && (x.Missed > 0 || x.Ms > 1500)).OrderByDescending(x => (double)x.Missed / x.Asked * 3 + x.Ms / 3000).Take(n).ToList();

        const string Key = "practice";
        void Load()
        {
            var o = MiniJson.Obj(Kit.GetRaw(Key)); if (o == null) return;
            foreach (var x in Items) if (o.TryGetValue(x.Key, out var v) && v is string s && s.Split(' ') is string[] a && a.Length == 3 && int.TryParse(a[0], out int q) && int.TryParse(a[1], out int m) && int.TryParse(a[2], out int ms) && q > 0) { x.Asked = Math.Min(q, 999); x.Missed = Math.Max(0, Math.Min(m, x.Asked)); x.Ms = Math.Max(0, Math.Min(60000, ms)); }
        }
        public void Save()
        {
            var o = new Dictionary<string, object>(MiniJson.Obj(Kit.GetRaw(Key)) ?? new Dictionary<string, object>());
            foreach (var x in Items.Where(x => x.Asked > 0)) { o.Remove(x.Key); o[x.Key] = x.Asked + " " + x.Missed + " " + (int)x.Ms; }
            while (o.Count > 200) o.Remove(o.Keys.First());
            Kit.Set(Key, o);
        }
        public static void Forget() => Kit.Set(Key, null);
    }

    /// <summary>🧪 스틱 재기: 손을 떼고 4초 (쏠림 · 떨림) → 끝까지 밀어 돌리기 6초 (덜 가는 방향). 두 스틱을 함께</summary>
    public sealed class StickMeter
    {
        public const double RestTime = 4, TurnTime = 6;
        public sealed class Stick
        {
            internal double Sx, Sy; internal int N; internal readonly double[] Far = new double[16];
            public double RestMax, Center, Low = 1, Round;   // 손을 뗐을 때 가장 먼 값 · 평균 쏠림 · 가장 덜 가는 방향 · 돌린 정도(0~1)
            public int LowDir = -1;
        }
        public readonly Stick L = new Stick(), R = new Stick();
        /// <summary>0 = 손 떼기 · 1 = 돌리기 · 2 = 끝 · 3 = 재는 동안 스틱이 움직임</summary>
        public int Step { get; private set; }
        public double Left { get; private set; } = RestTime;
        double _t;
        public void Feed(PadState s, double dt)
        {
            if (Step > 1 || !s.Connected) return;
            _t += dt; Left = Math.Max(0, (Step == 0 ? RestTime : TurnTime) - _t);
            if (Step == 0)
            {
                if (_t > 0.5) { Rest(L, s.LX, s.LY); Rest(R, s.RX, s.RY); }
                if (L.RestMax > 0.45 || R.RestMax > 0.45) { Step = 3; return; }
                if (_t >= RestTime) { Step = 1; _t = 0; Left = TurnTime; foreach (var k in new[] { L, R }) k.Center = Math.Sqrt(Math.Pow(k.Sx / Math.Max(1, k.N), 2) + Math.Pow(k.Sy / Math.Max(1, k.N), 2)); }
            }
            else
            {
                Turn(L, s.LX, s.LY); Turn(R, s.RX, s.RY);
                if (_t >= TurnTime) { Step = 2; foreach (var k in new[] { L, R }) End(k); }
            }
        }
        static void Rest(Stick k, double x, double y) { k.Sx += x; k.Sy += y; k.N++; k.RestMax = Math.Max(k.RestMax, Math.Sqrt(x * x + y * y)); }
        static void Turn(Stick k, double x, double y) { double m = Math.Sqrt(x * x + y * y); if (m < 0.4) return; int d = (int)Math.Round((Math.Atan2(y, x) / (2 * Math.PI) + 1) * 16) % 16; k.Far[d] = Math.Max(k.Far[d], m); }
        static void End(Stick k)
        {
            k.Round = k.Far.Count(x => x > 0) / 16.0; k.Low = 1;
            for (int i = 0; i < 16; i++) if (k.Far[i] > 0 && k.Far[i] < k.Low) { k.Low = k.Far[i]; k.LowDir = i; }
        }
        /// <summary>권하는 데드존: 손을 뗐을 때 가장 먼 값 + 여유 0.03, 0.05~0.40</summary>
        public double Suggest => Math.Max(0.05, Math.Min(0.40, Math.Ceiling((Math.Max(L.RestMax, R.RestMax) + 0.03) * 100 - 1e-9) / 100));
    }
}
