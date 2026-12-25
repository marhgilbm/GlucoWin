using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;

namespace GlucoPC.Tests
{
    // QA-01: the interactive harness's screenshot validator and run manifest (tests\interactive\CaptureCheck.cs) reject
    // evidence that does not show the app in the expected state. Synthetic pictures only.
    static partial class Runner
    {
        static readonly Color QaSide = Color.FromArgb(30, 32, 40), QaBg = Color.FromArgb(20, 22, 28), QaSel = Color.FromArgb(52, 54, 68), QaAccent = Color.FromArgb(90, 170, 255);
        const int QaW = 640, QaH = 420, QaNavY = 60, QaNavH = 44;

        /// <summary>A pretend GlucoWin window: sidebar with the selected entry's accent bar, a page title and page cards.</summary>
        static Bitmap QaApp(int nav, string title)
        {
            var b = new Bitmap(QaW, QaH);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(QaBg);
                using (var s = new SolidBrush(QaSide)) g.FillRectangle(s, 0, 0, 160, QaH);
                for (int i = 0; i < 7; i++)
                {
                    var r = new Rectangle(10, QaNavY + i * QaNavH + 3, 140, QaNavH - 6);
                    if (i == nav) { using (var s = new SolidBrush(QaSel)) g.FillRectangle(s, r); using (var a = new SolidBrush(QaAccent)) g.FillRectangle(a, r.X, r.Y + 8, 4, r.Height - 16); }
                    using (var f = new Font("Arial", 10)) g.DrawString("Page " + i, f, i == nav ? Brushes.White : Brushes.Gray, r.X + 30, r.Y + 10);
                }
                using (var f = new Font("Arial", 18, FontStyle.Bold)) g.DrawString(title, f, Brushes.White, 190, 18);
                int cards = 2 + title.Length % 3;
                for (int c = 0; c < cards; c++)
                {
                    var r = new Rectangle(190, 70 + c * 110, 420, 96);
                    using (var s = new SolidBrush(Color.FromArgb(36, 40, 52))) g.FillRectangle(s, r);
                    using (var f = new Font("Arial", 9)) for (int l = 0; l < 4; l++) g.DrawString(title + " row " + (c * 4 + l), f, Brushes.LightGray, r.X + 12, r.Y + 8 + l * 20);
                }
            }
            return b;
        }
        static readonly Rectangle QaWin = new Rectangle(120, 70, QaW, QaH);
        /// <summary>A desktop with the given window picture drawn where the app window is.</summary>
        static Bitmap QaScreen(Bitmap window, Action<Graphics> over)
        {
            var b = new Bitmap(900, 600);
            using (var g = Graphics.FromImage(b))
            {
                using (var br = new LinearGradientBrush(new Rectangle(0, 0, 900, 600), Color.FromArgb(70, 110, 160), Color.FromArgb(200, 150, 120), 45f)) g.FillRectangle(br, 0, 0, 900, 600);
                if (window != null) g.DrawImage(window, QaWin.Location);
                if (over != null) over(g);
            }
            return b;
        }
        static void QaCursor(Graphics g, int x, int y) { g.FillPolygon(Brushes.White, new[] { new Point(x, y), new Point(x, y + 18), new Point(x + 5, y + 14), new Point(x + 12, y + 14) }); }
        static List<CaptureAnchor> QaAnchors(int nav)
        {
            var l = new List<CaptureAnchor>();
            for (int i = 0; i < 7; i++)
                l.Add(new CaptureAnchor { Name = (i == nav ? "selected " : "not selected ") + i, Rect = new Rectangle(10, QaNavY + i * QaNavH + 3 + 8, 4, QaNavH - 6 - 16), Want = QaAccent, Tolerance = 30, MinShare = i == nav ? 0.6 : 0.2, Absent = i != nav });
            return l;
        }

        static void Test_QA01_WrongWindowAndStaleCaptureFail()
        {
            using (var app = QaApp(3, "People"))
            using (var general = QaApp(6, "General"))
            {
                // a valid frame: the app as it drew itself, plus the pointer over it
                using (var ok = QaScreen(app, g => QaCursor(g, 400, 300)))
                {
                    var v = CaptureCheck.Check(ok, QaWin, app, null, false, QaAnchors(3));
                    Ok(v.Ok, "a frame showing the app on the expected page is valid (" + v + ")");
                    Ok(v.Match > 0.97, "it matches the app's own rendering (" + v.Match.ToString("0.000") + ")");

                    // the same picture again after a state change: stale, even though the pointer moved
                    using (var again = QaScreen(app, g => QaCursor(g, 404, 303)))
                    {
                        var st = CaptureCheck.Check(again, QaWin, app, ok, true, QaAnchors(3));
                        Ok(!st.Ok && st.Problems.Any(p => p.StartsWith("stale")), "an unchanged picture after a state change is stale, a moved pointer does not count (" + st + ")");
                        var same = CaptureCheck.Check(again, QaWin, app, ok, false, QaAnchors(3));
                        Ok(same.Ok, "an unchanged picture is fine when the state did not change (" + same + ")");
                    }
                    // a real change of page is a visible change
                    using (var gen = QaScreen(general, null))
                    {
                        var ch = CaptureCheck.Check(gen, QaWin, general, ok, true, QaAnchors(6));
                        Ok(ch.Ok && ch.ChangeFromPrevious > CaptureCheck.MinChange, "a new page after a state change is valid (" + ch + ")");
                    }
                }
                // the harness console in front of the app (the previous run's pictures)
                using (var console = QaScreen(app, g =>
                {
                    g.FillRectangle(Brushes.White, 100, 100, 760, 30); g.DrawString("C:\\GlucoWinTest\\mp5kit\\MpPerf.exe", new Font("Segoe UI", 10), Brushes.Black, 130, 106);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(12, 12, 12)), 100, 130, 760, 470); g.FillRectangle(Brushes.Silver, 102, 136, 8, 3);
                }))
                {
                    var v = CaptureCheck.Check(console, QaWin, app, null, false, QaAnchors(3));
                    Ok(!v.Ok && v.Problems.Any(p => p.Contains("does not show the app")), "the harness console over the app is rejected (" + v + ")");
                }
                // a window hidden from capture: the desktop shows through and the app's own rendering is black
                using (var black = new Bitmap(QaW, QaH))
                using (var desk = QaScreen(null, g => QaCursor(g, 300, 200)))
                {
                    using (var g = Graphics.FromImage(black)) g.Clear(Color.Black);
                    var v = CaptureCheck.Check(desk, QaWin, black, null, false, QaAnchors(3));
                    Ok(!v.Ok && v.Problems.Any(p => p.Contains("rendering is blank")), "a desktop-only capture with a black window rendering is rejected (" + v + ")");
                    var v2 = CaptureCheck.Check(desk, QaWin, app, null, false, QaAnchors(3));
                    Ok(!v2.Ok, "a desktop-only capture is rejected even with a good reference (" + v2 + ")");
                }
                // a blank (white) window
                using (var white = new Bitmap(QaW, QaH))
                {
                    using (var g = Graphics.FromImage(white)) g.Clear(Color.White);
                    using (var s = QaScreen(white, null))
                    {
                        var v = CaptureCheck.Check(s, QaWin, white, null, false, null);
                        Ok(!v.Ok && v.Problems.Any(p => p.StartsWith("blank")), "a blank window is rejected even when it matches itself (" + v + ")");
                    }
                }
                // the wrong page: the window is real and current, but General is open instead of People
                using (var s = QaScreen(general, null))
                {
                    var v = CaptureCheck.Check(s, QaWin, general, null, false, QaAnchors(3));
                    Ok(!v.Ok && v.Problems.Any(p => p.Contains("selected 3")) && v.Problems.Any(p => p.Contains("not selected 6")), "the wrong page is rejected by its anchors (" + v + ")");
                }
                // another window covering part of the app
                using (var s = QaScreen(app, g => { g.FillRectangle(Brushes.Beige, 300, 150, 400, 300); g.DrawString("Decoy", new Font("Arial", 20), Brushes.Black, 320, 170); }))
                {
                    var v = CaptureCheck.Check(s, QaWin, app, null, false, QaAnchors(3));
                    Ok(!v.Ok && v.Problems.Any(p => p.Contains("does not show the app")), "an app window partly covered by another window is rejected (" + v + ")");
                }
                // the window outside the captured area, and no capture at all
                using (var s = QaScreen(app, null))
                {
                    Ok(!CaptureCheck.Check(s, new Rectangle(2000, 2000, QaW, QaH), app, null, false, null).Ok, "a window outside the captured area is rejected");
                    Ok(!CaptureCheck.Check(null, QaWin, app, null, false, null).Ok, "no capture is rejected");
                    Ok(!CaptureCheck.Check(s, QaWin, null, null, false, null).Ok, "a capture without the app's own rendering to compare with is rejected");
                }
            }
        }

        static void Test_QA01_ManifestRequiresExpectedStates()
        {
            string dir = Path.Combine(Path.GetTempPath(), "GlucoWin-qa01-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(dir);
            try
            {
                Func<Bitmap, string, string> save = (b, n) => { string f = Path.Combine(dir, n); b.Save(f); return CaptureCheck.Sha256File(f); };
                string dash, gen, gen2;
                using (var a = QaScreen(QaApp(0, "Dashboard"), null)) dash = save(a, "01.png");
                using (var a = QaScreen(QaApp(6, "General"), null)) gen = save(a, "02.png");
                using (var a = QaScreen(QaApp(6, "General"), null)) gen2 = save(a, "03.png");
                const long hw = 0x1A2B;
                var good = new List<ManifestEntry>
                {
                    new ManifestEntry { Seq = 1, RunId = "R1", Checkpoint = "nav/dashboard", Action = "start", Hwnd = hw, Dpi = 96, Method = "screen", File = "01.png", Sha256 = dash, Result = "pass", ExpectChange = false },
                    new ManifestEntry { Seq = 2, RunId = "R1", Checkpoint = "nav/general", Action = "click General", Hwnd = hw, Dpi = 96, Method = "screen", File = "02.png", Sha256 = gen, Result = "pass", ExpectChange = true },
                    new ManifestEntry { Seq = 3, RunId = "R1", Checkpoint = "nav/general-again", Action = "nothing", Hwnd = hw, Dpi = 96, Method = "screen", File = "03.png", Sha256 = gen2, Result = "pass", ExpectChange = false },
                };
                var req = new[] { "nav/dashboard", "nav/general" };
                Func<List<ManifestEntry>, IEnumerable<string>, IDictionary<string, string>, Tuple<List<string>, List<string>>> verify = (es, r, bl) =>
                {
                    RunManifest.Write(Path.Combine(dir, "m.tsv"), es); var blockedOut = new List<string>();
                    return Tuple.Create(RunManifest.Verify(dir, "m.tsv", "R1", hw, r, bl, blockedOut), blockedOut);
                };
                var res = verify(good, req, null);
                Ok(res.Item1.Count == 0 && res.Item2.Count == 0, "a complete run with a repeated unchanged state passes (" + string.Join("; ", res.Item1) + ")");
                Eq(0, RunManifest.ExitCode(res.Item1.Count, res.Item2.Count), "and the harness exits 0");
                var back = RunManifest.Read(Path.Combine(dir, "m.tsv"));
                Ok(back.Count == 3 && back[1].ExpectChange && back[1].Sha256 == gen && back[1].Hwnd == hw, "the manifest reads back what was written");

                Func<Func<ManifestEntry, ManifestEntry>, int, string, bool> broken = (change, idx, want) =>
                {
                    var es = RunManifest.Read(Path.Combine(dir, "m.tsv")); RunManifest.Write(Path.Combine(dir, "m.tsv"), good);
                    es = good.Select(e => ManifestEntry.Parse(e.Line())).ToList(); es[idx] = change(es[idx]);
                    var r = verify(es, req, null);
                    return r.Item1.Any(f => f.Contains(want)) && RunManifest.ExitCode(r.Item1.Count, r.Item2.Count) == 1;
                };
                Ok(broken(e => { e.File = "missing.png"; return e; }, 1, "picture missing"), "a missing picture fails the run");
                Ok(broken(e => { e.RunId = "R0"; return e; }, 0, "belongs to run R0"), "a picture from another run fails");
                Ok(broken(e => { e.Hwnd = 0x999; return e; }, 1, "is not the app window"), "a picture of another window fails");
                Ok(broken(e => { e.File = "01.png"; e.Sha256 = dash; return e; }, 1, "identical to the previous picture"), "a state change with an identical picture fails");
                Ok(broken(e => { e.Result = "fail"; e.Note = "anchor missing"; return e; }, 1, "anchor missing"), "a failed check fails the run");
                Ok(broken(e => { e.Sha256 = new string('0', 64); return e; }, 2, "hash"), "a picture changed after recording fails");
                Ok(broken(e => { e.Checkpoint = "nav/other"; return e; }, 1, "required checkpoint missing or not passed: nav/general"), "a missing required checkpoint fails");

                var blk = verify(good, new[] { "nav/dashboard", "nav/general", "scale/150" }, new Dictionary<string, string> { { "scale/150", "150% not available in Windows Sandbox" } });
                Ok(blk.Item1.Count == 0 && blk.Item2.Count == 1 && blk.Item2[0].Contains("Sandbox"), "a required checkpoint that cannot run is reported as blocked with its reason");
                Eq(2, RunManifest.ExitCode(blk.Item1.Count, blk.Item2.Count), "a blocked run does not exit 0");
                var nobl = verify(good, new[] { "scale/150" }, new Dictionary<string, string> { { "scale/150", "" } });
                Ok(nobl.Item1.Count == 1, "blocked without a reason is a failure");
                // a deliberate negative check is recorded as an expected failure and does not satisfy a required checkpoint
                var neg = good.Select(e => ManifestEntry.Parse(e.Line())).ToList();
                neg.Add(new ManifestEntry { Seq = 4, RunId = "R1", Checkpoint = "negative/console", Action = "decoy in front", Hwnd = hw, Dpi = 96, Method = "screen", File = "01.png", Sha256 = dash, Result = "expected-fail", Note = "rejected", ExpectChange = true });
                var rn = verify(neg, req.Concat(new[] { "negative/console" }), null);
                Ok(rn.Item1.Any(f => f.Contains("negative/console")), "an expected failure is not counted as a pass of a required checkpoint");
                Ok(verify(neg, req, null).Item1.Count == 0, "but it is allowed in the run");

                RunManifest.Gallery(dir, "m.tsv", "QA01 test");
                string html = File.ReadAllText(Path.Combine(dir, "index.html"));
                Ok(html.Contains("href=\"02.png\"") && html.Contains("nav/general") && html.Contains("<img"), "the gallery links every picture");
                File.WriteAllText(Path.Combine(dir, "bad.tsv"), "nonsense");
                Ok(RunManifest.Verify(dir, "nope.tsv", "R1", hw, req, null, new List<string>()).Count > 0, "an unreadable manifest fails");
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }
    }
}
