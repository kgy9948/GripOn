// selftest 의 1.8.0 부분: 장부 · 떼기 · 층 · 방식 · 되감기 · 배치 파일 · 연습 · 스틱 재기. 실제로 누르지 않음. 설정을 쓰는 시험은 포터블 사본에서만
using System;
using System.Collections.Generic;
using System.Linq;
using NowKit;

namespace ControlNow
{
    static class SelfTests
    {
        static PadState P(Pad b = Pad.None, float lx = 0, float ly = 0, float rx = 0, float ry = 0, float lt = 0, float rt = 0) => new PadState { Connected = true, Buttons = b, LX = lx, LY = ly, RX = rx, RY = ry, LT = lt, RT = rt };
        static readonly PadState Gone = new PadState { Connected = false };

        /// <summary>누른 것과 뗀 것이 모두 짝이 맞고, 끝에 눌린 것이 없는지</summary>
        static bool Even(List<string> log)
        {
            var held = new HashSet<string>();
            foreach (var x in log) if (x.EndsWith(" down")) held.Add(x.Substring(0, x.Length - 5)); else if (x.EndsWith(" up")) held.Remove(x.Substring(0, x.Length - 3));
            return held.Count == 0;
        }

        public static bool Run(Action<bool, string> check)
        {
            bool ok = true; void C(bool c, string w) { ok &= c; check(c, w); }
            double clock = 0; Rewind.Clock = () => clock;
            // ── 장부 ──
            var rec = new RecordSink(); var led = new Ledger(rec);
            led.Key(65, true); led.Key(65, true); led.Key(65, false); C(led.Count == 1 && rec.Log.Count(x => x == "key 65 up") == 0, "ledger: key held by two buttons stays down when one is let go");
            led.Key(65, false); C(led.Count == 0 && rec.Log.Count(x => x == "key 65 up") == 1, "ledger: released once when the last one is let go");
            led.Key(0xA2, true); led.MouseButton("left", true); rec.Blocked = true; led.ReleaseAll(); C(led.Count == 0 && led.Owed == 2, "ledger: releases that did not get through are remembered");
            led.Settle(); C(led.Owed == 2, "ledger: still blocked, still remembered"); rec.Blocked = false; led.Settle();
            C(led.Owed == 0 && Even(rec.Log), "ledger: released as soon as the screen is back");
            int[] seen = null; led.Changed = a => seen = a; led.Key(66, true); C(seen != null && seen.Length == 1 && seen[0] == 66, "ledger: the guard is told before the key goes down"); led.Key(66, false); C(seen.Length == 0, "ledger: and told when nothing is held");

            // ── 엔진 떼기 ──
            (Engine, RecordSink) New() { var r = new RecordSink(); Lay.Dirty = true; return (new Engine(r), r); }
            void Go(Engine e, PadState s, double secs) { for (double t = 0; t < secs - 1e-9; t += 0.008) { e.Process(s, 0.008); clock += 0.008; } }
            var (e1, r1) = New(); Go(e1, P(), 0.05); Go(e1, P(Pad.A), 0.1); Go(e1, Gone, 0.05);
            C(r1.Log.Contains("mouse left up") && Even(r1.Log), "controller lost while A is held: released");
            (e1, r1) = New(); Go(e1, P(), 0.05); Go(e1, P(Pad.Back), 0.1); Go(e1, Gone, 0.05); C(r1.Log.Count == 0, "controller lost while Back is held: its action does not run");
            (e1, r1) = New(); Go(e1, P(), 0.05); Go(e1, P(Pad.A | Pad.Up), 0.1); e1.PausedBy = "game"; Go(e1, P(Pad.A | Pad.Up), 0.05); C(r1.Log.Contains("mouse left up") && r1.Log.Contains("key 38 up") && Even(r1.Log), "a game comes to the front while buttons are held: released");
            int n0 = r1.Log.Count; e1.PausedBy = ""; Go(e1, P(Pad.A | Pad.Up), 0.3); C(r1.Log.Count == n0, "back from the game with the button still held: nothing is pressed again");
            (e1, r1) = New(); Go(e1, P(), 0.05); Go(e1, P(Pad.A), 0.1); e1.Blocked = true; Go(e1, P(Pad.A), 0.05); C(Even(r1.Log) && r1.Log.Count == 2, "lock screen while A is held: released");
            Go(e1, P(Pad.Guide), 0.1); C(e1.Enabled, "lock screen: the Guide button does nothing");
            (e1, r1) = New(); Go(e1, P(), 0.05); Go(e1, P(Pad.A), 0.1); e1.Stop(); C(Even(r1.Log) && r1.Log.Count == 2, "app ends while A is held: released");
            (e1, r1) = New(); Go(e1, P(Pad.A), 0.1); e1.Abandon(); C(Even(r1.Log), "crash handler releases");

            // 여러 스레드에서 켜고 끄기: 오류 없이, 끝에 눌린 것이 없어야
            (e1, r1) = New(); { var ex = (Exception)null; bool stop = false; var q = new RecordSink(); var e2 = new Engine(q);
                var th = new System.Threading.Thread(() => { try { while (!stop) { e2.Process(P(Pad.A | Pad.X | Pad.Up, 0.5f), 0.008); e2.Process(P(), 0.008); } } catch (Exception x) { ex = x; } }); th.Start();
                try { for (int i = 0; i < 3000; i++) e2.ReleaseAll(); } catch (Exception x) { ex = x; }
                stop = true; th.Join(); e2.ReleaseAll(); C(ex == null && Even(q.Log) && e2.Sink.Count == 0, "release from another thread 3000 times while buttons are pressed: no error, nothing left (" + q.Log.Count + " events)"); }

            // ── 매크로 ──
            var ms = new RecordSink(); var ml = new Ledger(ms); Macros.RunText("down shift\npress left\ntext a", ml, true, true); C(ml.Count == 0 && Even(ms.Log) && ms.Log.Contains("mouse left up"), "macro that never lets go: released at its end");
            ms = new RecordSink(); ml = new Ledger(ms); Macros.RunText("down ctrl\nwait 30000\ntext late", ml, false, true); System.Threading.Thread.Sleep(80); var w0 = System.Diagnostics.Stopwatch.StartNew(); Macros.Cancel(); while (Macros.Running && w0.ElapsedMilliseconds < 3000) System.Threading.Thread.Sleep(5);
            C(!Macros.Running && w0.ElapsedMilliseconds < 1000 && Even(ms.Log) && !ms.Log.Contains("text late"), $"macro stopped in the middle of a long wait ({w0.ElapsedMilliseconds} ms), its keys released");
            C(Macros.Check("key right x5\npress left\nrelease left\nwheel 120 -120").Count == 0 && Macros.Check("key right x0\npress nowhere\nkey right x900\nwheel a\nclick moon").Count == 5, "macro checker: new lines accepted, bad ones flagged");
            ms = new RecordSink(); Macros.Step("key right x3", ms, _ => false); C(ms.Log.Count == 6, "key right x3 = three presses");
            foreach (var vk in Enumerable.Range(1, 254)) if (Keys.Vk(Keys.Name((ushort)vk)) != vk) { C(false, "key name round trip " + vk + " " + Keys.Name((ushort)vk)); break; }
            C(Actions.Valid("key:ctrl+c") && Actions.Valid("mouse:left") && !Actions.Valid("key:foo") && !Actions.Valid("mouse:nose") && !Actions.Valid("shell:format") && !Actions.Valid("media:"), "unknown actions are refused");

            // ── 되감기 ──
            clock = 100; Rewind.Clear(); var rl = new Ledger(new RecordSink()); void At(double t) => clock = t;
            At(101); rl.Key(0xA2, true); rl.Key(0x43, true); At(101.08); rl.Key(0x43, false); rl.Key(0xA2, false); At(102); rl.MouseMove(5, 0); At(102.01); rl.MouseMove(5, 1); At(102.5); rl.MouseButton("left", true); At(102.55); rl.MouseButton("left", false);
            At(103); rl.Key(0x27, true); At(103.4); rl.Again(0x27); At(103.46); rl.Again(0x27); At(103.5); rl.Key(0x27, false); At(104); rl.Wheel(120, 0); At(104.1); rl.Wheel(120, 0); At(104.5); rl.Text("안녕");
            string all = Rewind.ToMacro(Rewind.Snapshot(), 30, true, true), quick = Rewind.ToMacro(Rewind.Snapshot(), 30, false, false);
            C(all == "key ctrl+c\nwait 920\nmove 10 1\nwait 500\nclick left\nwait 450\nkey right x3\nwait 500\nwheel 240\nwait 400\ntext 안녕", "rewind: last 30 s as a macro with real waits [" + all.Replace("\n", " | ") + "]");
            C(quick == "key ctrl+c\nwait 60\nclick left\nwait 60\nkey right x3\nwait 60\nwheel 240\nwait 60\ntext 안녕" && Macros.Check(all).Count == 0, "rewind: short waits, no cursor moves; the macro checker accepts it");
            var back = new RecordSink(); foreach (var line in quick.Split('\n')) Macros.Step(line, back, _ => false); C(string.Join("|", back.Log) == "key 162 down|key 67 down|key 67 up|key 162 up|mouse left down|mouse left up|key 39 down|key 39 up|key 39 down|key 39 up|key 39 down|key 39 up|wheel 240,0|text 안녕", "rewind: playing it back sends the same input");
            At(110); rl.MouseButton("left", true); At(110.3); rl.MouseMove(50, 0); At(110.6); rl.MouseButton("left", false); string drag = Rewind.LastBurst(); C(drag == "press left\nwait 300\nmove 50 0\nwait 300\nrelease left", "'again' takes only what came after the last 2 s pause, and keeps the move inside a drag [" + drag.Replace("\n", " | ") + "]");
            At(111); rl.Key(0x41, true); string open = Rewind.ToMacro(Rewind.Snapshot(), 0.5, false, true); C(open == "down a\nup a", "rewind: a key still held gets its release"); rl.Key(0x41, false);
            int before = Rewind.Snapshot().Count; Macros.RunText("key a", rl, true, true); C(Rewind.Snapshot().Count == before, "repeating is not itself remembered");
            Rewind.Own = true; rl.Key(0x42, true); rl.Key(0x42, false); C(Rewind.Snapshot().Count == before, "nothing is remembered while the GripOn window is in front"); Rewind.Own = false;
            At(200); C(Rewind.Snapshot().Count == 0, "rewind: older than 60 s is gone"); for (int i = 0; i < 20000; i++) { clock += 0.001; rl.Key(0x41, i % 2 == 0); } C(Rewind.Snapshot().Count <= Rewind.Most + 1, "rewind: memory is limited (" + Rewind.Snapshot().Count + " entries)"); Rewind.Clear();

            // ── 스틱 재기 ──
            var sm = new StickMeter(); var rnd = new Random(5); for (double t = 0; t < 4.1; t += 0.008) sm.Feed(P(lx: 0.06f + (float)rnd.NextDouble() * 0.02f, ly: 0.01f), 0.008);
            for (double t = 0; t < 6.1; t += 0.008) { double a = t / 6 * 4 * Math.PI, far = Math.Cos(a) < -0.9 ? 0.85 : 1; sm.Feed(P(lx: (float)(Math.Cos(a) * far), ly: (float)(Math.Sin(a) * far), rx: (float)Math.Cos(a), ry: (float)Math.Sin(a)), 0.008); }
            C(sm.Step == 2 && Math.Abs(sm.L.Center - 0.07) < 0.01 && sm.Suggest >= 0.11 && sm.Suggest <= 0.12 && Math.Abs(sm.L.Low - 0.85) < 0.01 && sm.R.Low > 0.99 && sm.L.Round == 1, $"stick check: drift {sm.L.Center:0.000}, suggests {sm.Suggest:0.00}, weakest direction {sm.L.Low:0.00}");
            sm = new StickMeter(); sm.Feed(P(), 0.6); sm.Feed(P(lx: 0.9f), 0.1); C(sm.Step == 3, "stick check: a moved stick stops the measurement");

            // ── 버그 리포트에 넣을 설정 ──
            string red = Program.HideTyped("{\"bind.A\":\"text:my-secret\",\"bind.B\":\"key:a\",\"macros\":{\"m\":\"text hunter2\"},\"practice\":{\"A=text:my-secret\":\"1 0 5\"}}"); C(!red.Contains("secret") && !red.Contains("hunter2") && red.Contains("key:a"), "bug report: typed text and macros are left out");

            // ── 업데이트: 이 앱을 낸 곳의 릴리스 파일만, 확인 값이 맞을 때만 ──
            bool O(string u) => Updater.Ours(u, Kit.Meta.Repo);
            C(O("https://github.com/kgy9948/GripOn/releases/download/v9.9.9/GripOn-9.9.9-Setup.exe") && !O("http://github.com/kgy9948/GripOn/releases/download/v9/a.exe") && !O("https://github.com/someone/GripOn/releases/download/v9/a.exe") && !O("https://github.com.evil.io/kgy9948/GripOn/releases/download/v9/a.exe") && !O("https://github.com/kgy9948/../x/releases/download/v9/a.exe") && !O("https://github.com/kgy9948/GripOn/raw/main/a.exe"), "update: only release files of this publisher are accepted");
            string no = null; try { Updater.FetchAsync(new ReleaseInfo { Ver = new Version(9, 9, 9), Tag = "v9.9.9", SetupUrl = "https://example.com/a.exe", PortableUrl = "https://example.com/a.zip", SetupSha = new string('a', 64), PortableSha = new string('a', 64) }, null, System.Threading.CancellationToken.None).GetAwaiter().GetResult(); } catch (Exception ex) { no = ex.Message; }
            C(no != null && Updater.PendingFile == null, "update: a file from another address is never fetched, even with a value");
            {
                // 이 PC 안의 가짜 서버: 내용이 확인 값과 다르면 지우고 쓰지 않음
                var srv = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); srv.Start(); int port = ((System.Net.IPEndPoint)srv.LocalEndpoint).Port; bool quit = false;
                var st = new System.Threading.Thread(() => { try { while (!quit) using (var c = srv.AcceptTcpClient()) { var q = c.GetStream(); var buf = new byte[4096]; q.Read(buf, 0, 4096); var b = System.Text.Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 5\r\nConnection: close\r\n\r\nhello"); q.Write(b, 0, b.Length); q.Flush(); } } catch { } }) { IsBackground = true }; st.Start();
                string to = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "gripon-selftest-" + Guid.NewGuid().ToString("N")), good = "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824", url = "http://127.0.0.1:" + port + "/a";
                string Get(string sha) { try { Updater.DownloadAsync(url, to, 5, null, default, sha).GetAwaiter().GetResult(); return "ok"; } catch (Exception) { return "no"; } }
                string r1a = Get(new string('0', 64)); bool left = System.IO.File.Exists(to); string r2a = Get(good); C(r1a == "no" && !left && r2a == "ok" && System.IO.File.Exists(to), "update: a download that differs from its SHA-256 is thrown away, the right one is kept");
                quit = true; srv.Stop(); try { System.IO.File.Delete(to); } catch { }
            }

            if (!Kit.Portable) { Cli.Out("SKIP: tests that write settings need a portable copy"); Rewind.Clock = null; return ok; }
            WithSettings(C, New, Go); Rewind.Clock = null; return ok;
        }

        static void WithSettings(Action<bool, string> C, Func<(Engine, RecordSink)> New, Action<Engine, PadState, double> Go)
        {
            var (e, r) = New();
            // 이상한 값이 적힌 설정 파일
            foreach (var x in new (string, double)[] { ("trigger.at", 0), ("deadzone", 1), ("mouse.speed", 1e300), ("long.time", -5), ("scroll.speed", 1e300), ("turbo.rate", 0), ("mouse.curve", -3) }) Kit.Set(x.Item1, x.Item2); Kit.Set("stick.left", "rocket"); Kit.Set("macros", "x"); Lay.Dirty = true;
            try { Go(e, P(), 0.1); Go(e, P(lx: 1, ry: 1), 0.1); C(!r.Log.Any(y => y.StartsWith("key")) && Even(r.Log) && r.Log.Count(y => y.StartsWith("move")) > 0 && Engine.LeftRole == "mouse" && Macros.All.Count > 0, "nonsense numbers in the settings file: no stuck trigger, no error"); } catch (Exception ex) { C(false, "nonsense settings: " + ex.Message); }
            foreach (var k in new[] { "trigger.at", "deadzone", "mouse.speed", "long.time", "scroll.speed", "turbo.rate", "mouse.curve", "stick.left", "macros" }) Kit.Set(k, null);

            // 연타 · 눌러 두기
            Lay.SetWay("", Pad.A, "turbo"); Lay.SetWay("", Pad.B, "latch"); Lay.TurboRate = 10; (e, r) = New(); Go(e, P(), 0.05); Go(e, P(Pad.A), 1.0); Go(e, P(), 0.05); int clicks = r.Log.Count(y => y == "mouse left down");
            C(clicks >= 9 && clicks <= 11 && Even(r.Log), $"rapid fire at 10 a second: {clicks} clicks in 1 s");
            r.Log.Clear(); Go(e, P(Pad.B), 0.05); Go(e, P(), 0.5); C(string.Join("|", r.Log) == "mouse right down" && e.LatchedText == "B", "press to hold: stays down after letting go"); Go(e, P(Pad.B), 0.05); Go(e, P(), 0.05); C(Even(r.Log) && r.Log.Count == 2 && e.LatchedText == "", "press to hold: the next press lets go");
            Go(e, P(Pad.B), 0.05); Go(e, P(), 0.05); Go(e, Gone, 0.05); C(Even(r.Log), "press to hold: released when the controller is lost"); Go(e, P(), 0.05); Go(e, P(Pad.B), 0.05); Go(e, P(), 0.05); e.Toggle(); C(Even(r.Log), "press to hold: released when GripOn is turned off");
            Engine.SetBinding(Pad.A, "system:lock"); C(!Plan.Read("").Way.ContainsKey(Pad.A), "rapid fire is not used for locking, apps or macros"); Kit.Set("bind.A", null); Lay.SetWay("", Pad.A, ""); Lay.SetWay("", Pad.B, ""); Kit.Set("turbo.rate", null);

            // 상황 층
            Lay.SetLayerWhen("", 1, "hold:LB"); Lay.SetLayerName("", 1, "Edit"); Lay.SetLayerBinding("", 1, Pad.A, "key:ctrl+c"); Lay.SetLayerStick("", 1, true, "arrows"); Lay.SetLayerWhen("", 2, "typing"); Lay.SetLayerBinding("", 2, Pad.X, "key:esc");
            (e, r) = New(); Go(e, P(), 0.05); Go(e, P(Pad.LB), 0.1); C(e.LayerNow == "Edit" && r.Log.Count == 0, "layer on while LB is held"); Go(e, P(Pad.LB | Pad.A), 0.1); Go(e, P(Pad.LB), 0.05); Go(e, P(), 0.05);
            C(string.Join("|", r.Log) == "key 162 down|key 67 down|key 67 up|key 162 up" && e.LayerNow == "", "LB + A = Ctrl+C, and LB's own action does not run");
            r.Log.Clear(); Go(e, P(Pad.LB), 0.1); Go(e, P(), 0.05); C(string.Join("|", r.Log) == "mouse back down|mouse back up", "a short LB tap still does LB's own action"); r.Log.Clear(); Go(e, P(Pad.LB), 0.8); Go(e, P(), 0.05); C(r.Log.Count == 0, "LB held for long and let go: nothing");
            Go(e, P(Pad.LB | Pad.A), 0.05); C(r.Log.Contains("key 67 down"), "both pressed in the same moment: the layer counts"); Go(e, P(Pad.A), 0.1); Go(e, P(), 0.05); C(Even(r.Log) && !r.Log.Contains("mouse left up"), "layer let go first: the same keys are released");
            r.Log.Clear(); Go(e, P(Pad.LB, lx: 1), 0.1); C(r.Log.Contains("key 39 down") && !r.Log.Any(y => y.StartsWith("move")), "the layer turns the left stick into arrow keys"); Go(e, P(lx: 1), 0.1); C(r.Log.Contains("key 39 up") && r.Log.Any(y => y.StartsWith("move")), "layer off: arrow released, the cursor moves again");
            r.Log.Clear(); Go(e, P(Pad.LB, lx: 1), 0.1); Go(e, Gone, 0.05); C(Even(r.Log), "controller lost while the stick holds an arrow key: released (stayed down before 1.8.0)");
            (e, r) = New(); Go(e, P(Pad.LB, lx: 1), 0.1); e.PausedBy = "g"; Go(e, P(Pad.LB, lx: 1), 0.05); C(Even(r.Log), "a game comes to the front while the stick holds an arrow key: released");

            // 배치 파일: 나갔다 들어오기
            Engine.SetBinding(Pad.X, "app:C:\\x.exe"); Engine.SetBinding(Pad.Y, "text:hello"); Engine.SetLongBinding("", Pad.B, "media:mute"); string file = LayoutFile.Export("", false), full = LayoutFile.Export("", true);
            C(!file.Contains("x.exe") && !file.Contains("hello") && full.Contains("hello") && !full.Contains("x.exe"), "layout file: no program paths, typed text only when asked"); var lf = LayoutFile.Parse(full); int pn = Engine.Profiles.Count; string made = lf.Apply(true); Lay.Dirty = true; var pl = Plan.Read(made);
            C(Engine.Profiles.Count == pn + 1 && pl.Act[Pad.A] == "mouse:left" && pl.Act[Pad.Y] == "text:hello" && pl.Act[Pad.X] == "none" && pl.Long[Pad.B] == "media:mute" && pl.Layers.Count == 2 && pl.Layers[0].Bind[Pad.A] == "key:ctrl+c" && pl.Layers[0].Left == "arrows" && Engine.Binding("", Pad.X) == "app:C:\\x.exe", "layout file: comes back as a new profile with its layers; the current layout is untouched");
            Engine.SetLongBinding(made, Pad.B, "none"); C(!Plan.Read(made).Long.ContainsKey(Pad.B), "a profile can switch off a long press the default layout has"); Engine.DeleteProfile(made); C(!System.IO.File.ReadAllText(System.IO.Path.Combine(Kit.DataDir, "settings.json")).Contains("\"p." + made), "deleting a profile leaves nothing behind");
            Kit.Set("bind.X", null); Kit.Set("bind.Y", null); Kit.Set("long.B", null);

            // 나쁜 배치 파일
            string bad = "{\"app\":\"GripOn\",\"kind\":\"layout\",\"version\":1,\"name\":\"e.vil\\n\",\"apps\":\"chrome, a/b\",\"buttons\":{\"A\":\"app:cmd.exe\",\"B\":\"text:x\\ny\",\"X\":\"macro:run\",\"Y\":\"shell:x\",\"LB\":\"deck:1\",\"RB\":\"macro:gone\",\"Nope\":\"key:a\",\"LT\":5},\"way\":{\"A\":\"turbo\",\"B\":\"boom\"},\"macros\":{\"run\":\"key win+r\\ntext cmd\\nkey enter\",\"odd\":\"format c\"},\"layers\":[{\"when\":\"hold:Guide\"},{\"when\":\"full\",\"left\":\"rocket\",\"buttons\":{\"A\":\"app:x\"}}]}";
            var b1 = LayoutFile.Parse(bad); C(b1.Name == "evil" && b1.Apps == "chrome" && b1.Bind.Count == 2 && b1.Bind[Pad.B] == "text:xy" && b1.Dropped.Count == 7 && b1.Typed.Count == 2 && b1.Typed.Any(y => y.Contains("win+r")) && b1.Layers.Count == 1 && b1.Layers[0].Left == "" && b1.Way.Count == 1, $"harmful layout file: programs, unknown actions and bad macros dropped ({b1.Dropped.Count}), typed text listed ({b1.Typed.Count})");
            int mc = Macros.All.Count; made = b1.Apply(false); pl = Plan.Read(made); C(pl.Act[Pad.A] == "none" && pl.Act[Pad.B] == "none" && pl.Act[Pad.X] == "none" && Macros.All.Count == mc && pl.Act[Pad.Guide] == "control:toggle", "harmful layout file: nothing that types is taken without permission"); Engine.DeleteProfile(made);
            int refused = 0; foreach (var t in new[] { "", "x", "[]", "{}", "{\"app\":\"GripOn\"}", new string('[', 100000), "{\"app\":\"GripOn\",\"kind\":\"layout\",\"version\":9}", new string(' ', LayoutFile.MaxBytes + 1) + bad }) try { LayoutFile.Parse(t); } catch (FormatException) { refused++; } C(refused == 8, "broken, too deep, too new and too large files are refused (" + refused + "/8)");

            // 연습
            var pr = new Practice(Plan.Read(""), 7); void F(PadState s, double secs) { for (double t = 0; t < secs; t += 0.015) pr.Feed(s, 0.015); } F(P(), 0.05); int rounds = 0; bool sawLayer = false, sawMiss = false;
            while (!pr.Over && rounds++ < 40)
            {
                var it = pr.Now; if (rounds == 2) { var wrong = Engine.Buttons.First(b => b != it.Button && b != Pad.LB && b != Pad.Guide && !pr.Items.Any(z => z.Button == b && z.Act == it.Act)); F(P(wrong), 0.03); F(P(), 0.03); sawMiss = pr.Last == 2 && pr.Hint && pr.Now == it; }
                sawLayer |= it.Hold != Pad.None; if (it.Hold != Pad.None) F(P(it.Hold), 0.1); F(P(it.Button | it.Hold), 0.1); F(P(), 0.05);
            }
            C(pr.Over && pr.Done == Practice.Round && pr.Right == Practice.Round - 1 && pr.Missed == 1 && sawMiss, $"practice: {pr.Right} of {pr.Done} right at once, the wrong press shows the answer (layer question seen: {sawLayer})"); pr.Save(); C(new Practice(Plan.Read(""), 1).Items.Sum(z => z.Asked) == Practice.Round, "practice: results are kept"); Practice.Forget();
            foreach (var k in new[] { "layer.1.when", "layer.1.name", "layer.1.bind.A", "layer.1.left", "layer.2.when", "layer.2.bind.X" }) Kit.Set(k, null); Lay.Dirty = true;
        }
    }
}
