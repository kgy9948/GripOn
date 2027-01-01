// 입력 되감기: GripOn 이 보낸 입력을 최근 60초만 메모리에 적어 두었다가, 나중에 매크로로 만들거나 다시 한다.
// 파일에 쓰지 않고 · 실제 키보드와 마우스는 보지 않으며 · GripOn 창이 앞에 있는 동안은 적지 않는다. 설정 'rewind' 로 끌 수 있다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using NowKit;

namespace ControlNow
{
    public static class Rewind
    {
        public const int Seconds = 60, Most = 6000, MostLines = 400;
        public enum What : byte { Down, Up, Again, Wheel, Move, Text, Mark }
        public struct Ev { public double T; public What K; public int A, B; public string S; }

        static readonly Queue<Ev> _q = new Queue<Ev>();
        static readonly object L = new object();
        static readonly Stopwatch _sw = Stopwatch.StartNew();
        /// <summary>시험용 시계</summary>
        internal static Func<double> Clock;
        public static double Now => Clock?.Invoke() ?? _sw.Elapsed.TotalSeconds;
        static volatile bool _on = true;
        static Ev _last; static bool _hasLast;
        /// <summary>GripOn 창이 앞에 있음: 적지 않음</summary>
        public static volatile bool Own;
        /// <summary>다시 하는 중인 입력은 적지 않음 (이 스레드만)</summary>
        [ThreadStatic] internal static bool Mute;

        public static bool On { get => Kit.GetBool("rewind", true); set { Kit.Set("rewind", value); Refresh(); } }
        /// <summary>설정을 다시 읽음 (엔진이 가끔 부름). 껐으면 적어 둔 것도 지움</summary>
        public static void Refresh() { bool on = On; if (_on && !on) Clear(); _on = on; }
        public static void Clear() { lock (L) { _q.Clear(); _hasLast = false; } }

        static void Add(What k, int a = 0, int b = 0, string s = null)
        {
            if (!_on || Own || Mute) return;
            lock (L)
            {
                double t = Now;
                if (_hasLast)
                {
                    // 커서 움직임은 50 ms 씩 묶음
                    if (k == What.Move && _last.K == What.Move && t - _last.T < 0.05) { _last.A += a; _last.B += b; return; }
                    Push(_last);
                }
                _last = new Ev { T = t, K = k, A = a, B = b, S = s }; _hasLast = true;
            }
        }
        static void Push(Ev e) { _q.Enqueue(e); while (_q.Count > Most || _q.Count > 0 && _q.Peek().T < e.T - Seconds) _q.Dequeue(); }
        public static void Press(int code, bool down) => Add(down ? What.Down : What.Up, code);
        public static void Again(int code) => Add(What.Again, code);
        public static void Wheel(int dy, int dx) => Add(What.Wheel, dy, dx);
        public static void Move(int dx, int dy) { if (dx != 0 || dy != 0) Add(What.Move, dx, dy); }
        public static void Text(string s) { if (!string.IsNullOrEmpty(s)) Add(What.Text, 0, 0, s); }
        /// <summary>어느 버튼이 무슨 동작을 했는지 (목록에 보여 줄 것)</summary>
        public static void Mark(Pad p, string act, string layer) => Add(What.Mark, (int)p, 0, act + "\n" + layer);

        public static List<Ev> Snapshot()
        {
            lock (L) { var l = _q.ToList(); if (_hasLast) l.Add(_last); double from = Now - Seconds; return l.Where(e => e.T >= from).ToList(); }
        }
        /// <summary>GripOn 창이 앞으로 옴: 이 창을 연 마지막 클릭(0.6초 안)은 빼고, 창이 앞에 있는 동안 적지 않음</summary>
        public static void OwnWindow(bool front)
        {
            if (front && !Own)
                lock (L)
                {
                    var l = Snapshot(); double cut = Now - 0.6;
                    int i = l.FindIndex(e => e.T >= cut && e.K == What.Mark); if (i < 0) i = l.FindIndex(e => e.T >= cut && e.K == What.Down);
                    if (i >= 0) { _q.Clear(); _hasLast = false; foreach (var e in l.Take(i)) _q.Enqueue(e); }
                }
            Own = front;
        }

        /// <summary>최근 secs 초를 매크로 글로. moves = 커서 · 휠 움직임도, real = 기다린 시간도 그대로 (아니면 짧게)</summary>
        public static string ToMacro(List<Ev> all, double secs, bool moves, bool real, double capWait = 5)
        {
            if (all.Count == 0) return "";
            double end = all[all.Count - 1].T, from = Math.Max(0, Now - secs);
            return Write(all.Where(e => e.T >= from && e.K != What.Mark).ToList(), moves, real, capWait);
        }

        static string Write(List<Ev> ev, bool moves, bool real, double capWait)
        {
            var o = new List<string>(); double at = -1;
            void Wait(double t)
            {
                if (at >= 0) { double gap = Math.Min(capWait, t - at); int ms = real ? (int)(Math.Round(gap * 100) * 10) : gap > 0.06 ? 60 : 0; if (ms >= 20) o.Add("wait " + ms); }
                at = t;
            }
            var open = new List<int>();   // 눌러 두고 아직 떼지 않은 것
            for (int i = 0; i < ev.Count && o.Count < MostLines; i++)
            {
                var e = ev[i];
                switch (e.K)
                {
                    case What.Down:
                    {
                        // 키 묶음: 차례로 누르고(같은 순간) 그 사이 다른 일 없이 모두 뗐으면 'key ctrl+c'
                        int j = i + 1; var set = new List<int> { e.A }; int again = 0;
                        while (j < ev.Count && ev[j].K == What.Down && ev[j].T - e.T < 0.25 && !set.Contains(ev[j].A) && set.Count < 5) set.Add(ev[j++].A);
                        int k = j; double last = ev[Math.Max(i, j - 1)].T; var up = new HashSet<int>();
                        while (k < ev.Count && up.Count < set.Count && (ev[k].K == What.Up && set.Contains(ev[k].A) || ev[k].K == What.Again && set.Count == 1 && ev[k].A == e.A || ev[k].K == What.Move && !moves && e.A < Ledger.Mouse))
                        { if (ev[k].K == What.Up) up.Add(ev[k].A); if (ev[k].K == What.Again) again++; if (ev[k].K != What.Move) last = ev[k].T; k++; }
                        bool mouse = set.Count == 1 && e.A >= Ledger.Mouse, keys = set.All(c => c < Ledger.Mouse);
                        if (up.Count == set.Count && (mouse || keys) && (last - e.T < 0.6 || again > 0))
                        {
                            Wait(e.T); at = last;
                            if (mouse) o.Add("click " + Ledger.MouseNames[e.A - Ledger.Mouse]);
                            else o.Add("key " + string.Join("+", set.Select(c => Keys.Name((ushort)c))) + (again > 0 ? " x" + (again + 1) : ""));
                            i = k - 1; break;
                        }
                        Wait(e.T); open.Add(e.A); o.Add(e.A >= Ledger.Mouse ? "press " + Ledger.MouseNames[e.A - Ledger.Mouse] : "down " + Keys.Name((ushort)e.A));
                        break;
                    }
                    case What.Up:
                        if (!open.Remove(e.A)) break;   // 잘린 앞부분에서 누른 것
                        Wait(e.T); o.Add(e.A >= Ledger.Mouse ? "release " + Ledger.MouseNames[e.A - Ledger.Mouse] : "up " + Keys.Name((ushort)e.A));
                        break;
                    case What.Again: if (open.Contains(e.A)) { Wait(e.T); o.Add("down " + Keys.Name((ushort)e.A)); } break;
                    case What.Move:
                        if (!moves && !open.Any(c => c >= Ledger.Mouse)) break;   // 끄는 중의 움직임은 언제나 넣음
                        Wait(e.T); o.Add("move " + e.A + " " + e.B); break;
                    case What.Wheel:
                    {
                        int y = e.A, x = e.B; Wait(e.T);
                        while (i + 1 < ev.Count && ev[i + 1].K == What.Wheel && ev[i + 1].T - ev[i].T < 0.3) { i++; y += ev[i].A; x += ev[i].B; }
                        at = ev[i].T; if (y != 0 || x != 0) o.Add("wheel " + y + (x != 0 ? " " + x : "")); break;
                    }
                    case What.Text:
                        Wait(e.T); foreach (var (part, n) in e.S.Replace("\r", "").Split('\n').Select((p, n) => (p, n))) { if (n > 0) o.Add("key enter"); if (part.Trim().Length > 0) o.Add("text " + part); }
                        break;
                }
            }
            for (int i = open.Count - 1; i >= 0; i--) o.Add(open[i] >= Ledger.Mouse ? "release " + Ledger.MouseNames[open[i] - Ledger.Mouse] : "up " + Keys.Name((ushort)open[i]));
            while (o.Count > 0 && o[o.Count - 1].StartsWith("wait ")) o.RemoveAt(o.Count - 1);
            return string.Join("\n", o.Take(MostLines + 20));
        }

        /// <summary>'방금 한 조작': 2초 넘게 쉬기 전까지 이어서 한 것 (최대 20초). 커서만 움직인 것은 세지 않음</summary>
        public static string LastBurst()
        {
            var all = Snapshot(); var acts = all.Where(e => e.K == What.Down || e.K == What.Up || e.K == What.Again || e.K == What.Text || e.K == What.Wheel).ToList();
            if (acts.Count == 0) return "";
            double end = acts[acts.Count - 1].T; int i = acts.Count - 1;
            while (i > 0 && acts[i].T - acts[i - 1].T < 2 && end - acts[i - 1].T < 20) i--;
            double from = acts[i].T; return Write(all.Where(e => e.T >= from && e.T <= end && e.K != What.Mark).ToList(), false, true, 1);
        }
    }
}
