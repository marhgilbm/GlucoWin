using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

// QA-01: screenshot evidence that can be trusted. Shared by the unit tests (tests\TestsQA01.cs) and the interactive
// Windows harness (tests\interactive\GlucoWinUi.cs). Test tooling only: not part of GlucoWin.exe.
namespace GlucoPC.Tests
{
    /// <summary>A region of the window (window coordinates) whose pixels must look a certain way in the screen capture,
    /// e.g. the accent bar of the sidebar entry of the page that should be open.</summary>
    class CaptureAnchor
    {
        public string Name;
        public Rectangle Rect;
        public Color Want;
        public int Tolerance = 40;
        /// <summary>Share of the region's pixels that must be close to Want (at least), or at most when Absent.</summary>
        public double MinShare = 0.25;
        public bool Absent;
    }

    class CaptureVerdict
    {
        public bool Ok = true;
        public readonly List<string> Problems = new List<string>();
        public double Spread, Match = -1, ChangeFromPrevious = -1;
        public string Hash;
        public void Fail(string why) { Ok = false; Problems.Add(why); }
        public override string ToString() { return Ok ? "valid" : string.Join("; ", Problems); }
    }

    static class CaptureCheck
    {
        public const double MinSpread = 6;        // luminance standard deviation: below this the picture is one flat colour
        public const double MinMatch = 0.90;      // share of pixels that must equal the app's own rendering of its window
        public const double MinChange = 0.004;    // share of pixels that must change when the app's state changes
        const int Step = 3, PixTol = 24;

        static double Lum(Color c) { return 0.299 * c.R + 0.587 * c.G + 0.114 * c.B; }
        static bool Near(Color a, Color b, int tol) { return Math.Abs(a.R - b.R) <= tol && Math.Abs(a.G - b.G) <= tol && Math.Abs(a.B - b.B) <= tol; }

        /// <summary>Standard deviation of luminance over a region (sampled).</summary>
        public static double Spread(Bitmap b, Rectangle r)
        {
            r.Intersect(new Rectangle(0, 0, b.Width, b.Height));
            double s = 0, s2 = 0; int n = 0;
            for (int y = r.Top; y < r.Bottom; y += Step) for (int x = r.Left; x < r.Right; x += Step) { double l = Lum(b.GetPixel(x, y)); s += l; s2 += l * l; n++; }
            if (n == 0) return 0;
            double m = s / n; return Math.Sqrt(Math.Max(0, s2 / n - m * m));
        }

        /// <summary>Share of sampled pixels of region a (in image A) that equal the same pixels of image B at offset bo.</summary>
        public static double Same(Bitmap a, Rectangle ra, Bitmap b, Point bo)
        {
            int same = 0, n = 0;
            for (int y = 0; y < ra.Height; y += Step) for (int x = 0; x < ra.Width; x += Step)
            {
                int ax = ra.X + x, ay = ra.Y + y, bx = bo.X + x, by = bo.Y + y;
                if (ax < 0 || ay < 0 || ax >= a.Width || ay >= a.Height || bx < 0 || by < 0 || bx >= b.Width || by >= b.Height) { n++; continue; }
                n++; if (Near(a.GetPixel(ax, ay), b.GetPixel(bx, by), PixTol)) same++;
            }
            return n == 0 ? 0 : (double)same / n;
        }

        public static string Sha256(byte[] data) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(data)).Replace("-", "").ToLowerInvariant(); }
        public static string Sha256File(string path) { return Sha256(File.ReadAllBytes(path)); }
        public static string PixelHash(Bitmap b)
        {
            using (var ms = new MemoryStream()) { b.Save(ms, ImageFormat.Bmp); return Sha256(ms.ToArray()); }
        }

        /// <summary>Checks one screen capture. screen: the visible desktop region captured from the screen; win: where the
        /// app window should be in it; reference: the app's own rendering of that window (PrintWindow), taken at the same
        /// moment; previous: the capture of the previous checkpoint of the same sequence (or null); stateChanged: whether
        /// the app's state was expected to change since then; anchors: pixel checks of the expected page or person.</summary>
        public static CaptureVerdict Check(Bitmap screen, Rectangle win, Bitmap reference, Bitmap previous, bool stateChanged, IList<CaptureAnchor> anchors)
        {
            var v = new CaptureVerdict();
            if (screen == null) { v.Fail("no screen capture"); return v; }
            v.Hash = PixelHash(screen);
            if (win.Width < 50 || win.Height < 50 || !new Rectangle(0, 0, screen.Width, screen.Height).Contains(new Point(win.X + win.Width / 2, win.Y + win.Height / 2)))
            { v.Fail("the app window is not inside the captured screen area"); return v; }
            v.Spread = Spread(screen, win);
            if (v.Spread < MinSpread) v.Fail("blank capture (luminance spread " + v.Spread.ToString("0.0") + ")");
            if (reference == null) v.Fail("no reference rendering of the app window");
            else
            {
                double rs = Spread(reference, new Rectangle(0, 0, reference.Width, reference.Height));
                if (rs < MinSpread) v.Fail("the app's own rendering is blank (window hidden from capture, not painted or not the app)");
                var vis = Rectangle.Intersect(win, new Rectangle(0, 0, screen.Width, screen.Height));
                v.Match = Same(screen, vis, reference, new Point(vis.X - win.X, vis.Y - win.Y));
                if (v.Match < MinMatch) v.Fail("the screen does not show the app window as the app drew it (" + (v.Match * 100).ToString("0") + "% of pixels match; console, desktop, another window or a stale frame)");
            }
            if (anchors != null)
                foreach (var a in anchors)
                {
                    var r = new Rectangle(win.X + a.Rect.X, win.Y + a.Rect.Y, a.Rect.Width, a.Rect.Height);
                    r.Intersect(new Rectangle(0, 0, screen.Width, screen.Height));
                    int hit = 0, n = 0;
                    for (int y = r.Top; y < r.Bottom; y++) for (int x = r.Left; x < r.Right; x++) { n++; if (Near(screen.GetPixel(x, y), a.Want, a.Tolerance)) hit++; }
                    double share = n == 0 ? 0 : (double)hit / n;
                    if (!a.Absent && share < a.MinShare) v.Fail("anchor '" + a.Name + "' missing (" + (share * 100).ToString("0") + "% of its pixels)");
                    if (a.Absent && share > a.MinShare) v.Fail("anchor '" + a.Name + "' should not be there (" + (share * 100).ToString("0") + "% of its pixels)");
                }
            if (previous != null)
            {
                if (previous.Width == screen.Width && previous.Height == screen.Height)
                {
                    v.ChangeFromPrevious = 1 - Same(screen, win, previous, win.Location);
                    if (stateChanged && v.ChangeFromPrevious < MinChange)
                        v.Fail("stale: the picture did not change (" + (v.ChangeFromPrevious * 100).ToString("0.00") + "% of pixels) although the app's state did");
                }
                else if (stateChanged == false) v.Fail("the capture size changed although the state did not");
            }
            return v;
        }
    }

    /// <summary>One screenshot checkpoint of an interactive run.</summary>
    class ManifestEntry
    {
        public int Seq; public string RunId, Checkpoint, Action, Expected, Observed, Method, File, Sha256, Result, Note;
        public double TimeMs; public long Hwnd; public int Dpi; public bool ExpectChange;
        static string Esc(string s) { return (s ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " "); }
        public string Line()
        {
            return string.Join("\t", new[] { Seq.ToString(), Esc(RunId), Esc(Checkpoint), Esc(Action), TimeMs.ToString("0"), Esc(Expected), Esc(Observed), Hwnd.ToString("X"), Dpi.ToString(),
                Esc(Method), Esc(File), Esc(Sha256), ExpectChange ? "change" : "same", Esc(Result), Esc(Note) });
        }
        public static ManifestEntry Parse(string line)
        {
            var f = line.Split('\t'); if (f.Length < 15) return null;
            return new ManifestEntry { Seq = int.Parse(f[0]), RunId = f[1], Checkpoint = f[2], Action = f[3], TimeMs = double.Parse(f[4]), Expected = f[5], Observed = f[6],
                Hwnd = Convert.ToInt64(f[7], 16), Dpi = int.Parse(f[8]), Method = f[9], File = f[10], Sha256 = f[11], ExpectChange = f[12] == "change", Result = f[13], Note = f[14] };
        }
    }

    static class RunManifest
    {
        public const string Header = "seq\trun\tcheckpoint\taction\tms\texpected\tobserved\thwnd\tdpi\tmethod\tfile\tsha256\tstate\tresult\tnote";

        public static void Write(string path, IEnumerable<ManifestEntry> entries)
        {
            File.WriteAllLines(path, new[] { Header }.Concat(entries.Select(e => e.Line())), new UTF8Encoding(false));
        }
        public static List<ManifestEntry> Read(string path)
        {
            return File.ReadAllLines(path, Encoding.UTF8).Skip(1).Where(l => l.Trim() != "").Select(ManifestEntry.Parse).ToList();
        }

        /// <summary>Re-checks a finished run from its files. Every entry must belong to this run and this app window, its
        /// picture must exist with the recorded hash and its result must be a pass (or an expected failure of a deliberate
        /// negative check); a change of state must show as a visible change against the previous picture of the same
        /// sequence (the part of the checkpoint name before '/'); every required checkpoint must have passed, unless it is
        /// listed as blocked with a reason. Returns the failures; blocked items are added to blockedOut.</summary>
        public static List<string> Verify(string dir, string manifestFile, string runId, long targetHwnd, IEnumerable<string> required, IDictionary<string, string> blocked, List<string> blockedOut)
        {
            var fails = new List<string>();
            List<ManifestEntry> es;
            try { es = Read(Path.Combine(dir, manifestFile)); }
            catch (Exception ex) { fails.Add("manifest unreadable: " + ex.Message); return fails; }
            var lastOf = new Dictionary<string, ManifestEntry>();
            foreach (var e in es)
            {
                if (e == null) { fails.Add("malformed manifest line"); continue; }
                string id = "#" + e.Seq + " " + e.Checkpoint;
                if (e.RunId != runId) fails.Add(id + ": belongs to run " + e.RunId + ", not " + runId);
                if (e.Hwnd != targetHwnd) fails.Add(id + ": captured window " + e.Hwnd.ToString("X") + " is not the app window " + targetHwnd.ToString("X"));
                string f = Path.Combine(dir, e.File ?? "");
                if (string.IsNullOrEmpty(e.File) || !File.Exists(f)) { fails.Add(id + ": picture missing"); continue; }
                if (CaptureCheck.Sha256File(f) != e.Sha256) fails.Add(id + ": picture changed after it was recorded (hash)");
                if (e.Result != "pass" && e.Result != "expected-fail") fails.Add(id + ": " + e.Result + (string.IsNullOrEmpty(e.Note) ? "" : " (" + e.Note + ")"));
                if (e.Result == "pass")
                {
                    string seq = e.Checkpoint.Contains("/") ? e.Checkpoint.Substring(0, e.Checkpoint.IndexOf('/')) : e.Checkpoint;
                    ManifestEntry prev;
                    if (lastOf.TryGetValue(seq, out prev) && e.ExpectChange)
                    {
                        string pf = Path.Combine(dir, prev.File);
                        if (File.Exists(pf))
                            using (var a = new Bitmap(f)) using (var b = new Bitmap(pf))
                            {
                                bool sameSize = a.Width == b.Width && a.Height == b.Height;
                                double ch = sameSize ? 1 - CaptureCheck.Same(a, new Rectangle(0, 0, a.Width, a.Height), b, Point.Empty) : 1;
                                if (e.Sha256 == prev.Sha256 || ch < CaptureCheck.MinChange) fails.Add(id + ": identical to the previous picture of '" + seq + "' although the state changed");
                            }
                    }
                    lastOf[seq] = e;
                }
            }
            foreach (var r in required)
            {
                if (es.Any(e => e != null && e.Checkpoint == r && e.Result == "pass")) continue;
                string why;
                if (blocked != null && blocked.TryGetValue(r, out why) && !string.IsNullOrEmpty(why)) blockedOut.Add(r + ": " + why);
                else fails.Add("required checkpoint missing or not passed: " + r);
            }
            return fails;
        }

        /// <summary>The harness's exit code: 0 only when nothing failed and nothing was blocked.</summary>
        public static int ExitCode(int failures, int blocked) { return failures > 0 ? 1 : blocked > 0 ? 2 : 0; }

        /// <summary>An index page of the run: one row per checkpoint, with a thumbnail linking to the full picture.</summary>
        public static void Gallery(string dir, string manifestFile, string title)
        {
            var es = Read(Path.Combine(dir, manifestFile));
            var sb = new StringBuilder();
            sb.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>" + Html(title) + "</title><style>body{font-family:Segoe UI,sans-serif;margin:20px}table{border-collapse:collapse}td,th{border:1px solid #ccc;padding:6px;vertical-align:top;font-size:13px}img{width:300px}.pass{color:#060}.fail{color:#b00}.expected-fail{color:#a60}</style></head><body>");
            sb.Append("<h1>" + Html(title) + "</h1><p>" + es.Count + " checkpoints. Click a picture for the full-size original.</p><table><tr><th>#</th><th>Checkpoint / action</th><th>Expected</th><th>Observed</th><th>Result</th><th>Picture</th></tr>");
            foreach (var e in es)
                sb.Append("<tr><td>" + e.Seq + "<br>" + e.TimeMs.ToString("0") + " ms</td><td><b>" + Html(e.Checkpoint) + "</b><br>" + Html(e.Action) + "<br><small>" + Html(e.Method) + ", " + e.Dpi + " dpi, window " + e.Hwnd.ToString("X") + "</small></td><td>" + Html(e.Expected) + "</td><td>" + Html(e.Observed) + "</td><td class=\"" + Html(e.Result) + "\">" + Html(e.Result) + "<br><small>" + Html(e.Note) + "</small></td><td><a href=\"" + Html(e.File) + "\"><img src=\"" + Html(e.File) + "\"></a><br><small>" + Html(e.File) + "<br>" + Html((e.Sha256 ?? "").Length > 16 ? e.Sha256.Substring(0, 16) : e.Sha256) + "</small></td></tr>");
            sb.Append("</table></body></html>");
            File.WriteAllText(Path.Combine(dir, "index.html"), sb.ToString(), new UTF8Encoding(false));
        }
        static string Html(string s) { return System.Net.WebUtility.HtmlEncode(s ?? ""); }
    }
}
