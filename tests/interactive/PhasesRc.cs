using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    /// <summary>Release-candidate scenarios (v2.10.9): screen-capture privacy as shipped, adding, removing and adding again
    /// a person through the People page, the first start on data written by v2.10.8, and closing to the tray, restoring
    /// and exiting. Real pointer and keyboard input; anything the harness does itself is labelled where it happens.</summary>
    static class PhasesRc
    {
        [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr h, out uint a);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        internal static bool Run(string ph)
        {
            switch (ph)
            {
                case "privacy": Privacy(); return true;
                case "addperson": AddPerson(); return true;
                case "upgrade": Upgrade(); return true;
                case "tray": Tray(); return true;
                case "export": Export(); return true;
                case "bindrace": BindRace(); return true;
                case "bindcheck": BindCheck(); return true;
                case "lostbind": LostBind(); return true;
                default: return false;
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        static bool TooltipShown() { foreach (var cls in new[] { "tooltips_class32", "MicrosoftWindowsTooltip" }) { IntPtr h = IntPtr.Zero; while ((h = FindWindowEx(IntPtr.Zero, h, cls, null)) != IntPtr.Zero) if (IsWindowVisible(h)) return true; } return false; }
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct TITLEBARINFOEX
        {
            public int cbSize; public RECT rcTitleBar;
            public int s0, s1, s2, s3, s4, s5;
            public RECT r0, r1, r2, r3, r4, r5;
        }
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, ref TITLEBARINFOEX l);
        /// <summary>The centre of a title-bar button as Windows reports it (WM_GETTITLEBARINFOEX): 2 minimise, 3 maximise, 5 close.</summary>
        static Point CaptionButton(int which)
        {
            var t = new TITLEBARINFOEX(); t.cbSize = Marshal.SizeOf(typeof(TITLEBARINFOEX));
            SendMessage(Ui.hwnd, 0x033F, IntPtr.Zero, ref t);
            RECT r = which == 2 ? t.r2 : which == 3 ? t.r3 : t.r5;
            Ui.Note("title-bar button " + which + ": " + r.L + "," + r.T + " - " + r.R + "," + r.B);
            return r.R > r.L ? new Point((r.L + r.R) / 2, (r.T + r.B) / 2) : Point.Empty;
        }
        static Control PeoplePage { get { return Ui.UI(() => ((Control[])Ui.Get(Ui.form, "pages"))[7]); } }
        static IList People { get { return Ui.People; } }
        static object Person(string name) { return Ui.UI(() => People.Cast<object>().LastOrDefault(p => (string)Ui.Get(p, "Name") == name)); }
        static int Version { get { return Ui.UI(() => (int)Ui.Get(Ui.S, "sourceVersion")); } }
        static void GoPeople() { if (Ui.Current != 7) Ui.Ok(Ui.NavClick(7, "to-people").Delivered, "the click on People reached the sidebar entry"); }
        static List<string> Sends() { lock (Ui.sink) return Ui.sink.Where(s => s.Contains(" phonebox ")).ToList(); }

        /// <summary>The control in the same row as the last label with this text on the page (a person's own row).</summary>
        static Control RowControl(Control page, string label)
        {
            return Ui.UI(() =>
            {
                var l = Ui.Walk(page).OfType<Label>().LastOrDefault(x => x.Visible && x.Text == label);
                if (l == null) return null;
                Control left = l.Parent; var card = left == null ? null : left.Parent as TableLayoutPanel;
                if (card == null) return null;
                int row = card.GetPositionFromControl(left).Row;
                return card.GetControlFromPosition(1, row);
            });
        }
        static Control Button(Control page, string text) { return Ui.UI(() => Ui.Walk(page).LastOrDefault(c => c.GetType().Name == "FlatBtn" && c.Visible && c.Text == text)); }
        static bool ClickButton(Control page, string text, string what)
        {
            var b = Button(page, text);
            if (b == null) { Ui.Ok(false, what + ": the '" + text + "' button exists"); return false; }
            Ui.WheelTo(page, b);
            var ck = Ui.PointerClick(b, what); Ui.Finish(ck, b, null, 8000);
            Ui.Ok(ck.Down >= 0 && ck.Clicked >= 0, what + ": the real pointer click reached '" + text + "'");
            Thread.Sleep(400); Ui.UI(() => { });
            return ck.Clicked >= 0;
        }
        static bool Save(string what)
        {
            int v0 = Version;
            if (!ClickButton(PeoplePage, "Save and connect", what)) return false;
            double end = Ui.Ms() + 8000; while (Ui.Ms() < end && (Version == v0 || Ui.PeopleDirty)) Thread.Sleep(50);
            Ui.Ok(Version == v0 + 1 && !Ui.PeopleDirty, what + ": exactly one commit, nothing left unsaved (" + (Version - v0) + ")");
            Thread.Sleep(500);
            return Version == v0 + 1;
        }
        /// <summary>Adds a person with the real People page: Add person, type the name, choose Nightscout in the Source list
        /// with the keyboard, type the fake server's address. Returns the person's id once saved.</summary>
        static string AddWithUi(string name, string url)
        {
            GoPeople();
            int n0 = Ui.UI(() => People.Count);
            if (!ClickButton(PeoplePage, "Add person", "E add " + name)) return null;
            double end = Ui.Ms() + 5000; while (Ui.Ms() < end && Ui.NameBox(PeoplePage, "Person " + (n0 + 1)) == null) Thread.Sleep(50);
            Thread.Sleep(1200); Ui.UI(() => { }); // the page is rebuilt after Add person: find the box once it has settled
            var box = Ui.NameBox(PeoplePage, "Person " + (n0 + 1));
            Ui.Ok(box != null, "E add " + name + ": a new person card appeared ('Person " + (n0 + 1) + "')");
            if (box == null) return null;
            Ui.Ok(Ui.ReplaceText(PeoplePage, box, name, false), "E add " + name + ": the name typed with real keys");
            var src = RowControl(PeoplePage, "Source");
            Ui.Ok(src is ComboBox, "E add " + name + ": the new person's Source list found");
            if (!(src is ComboBox)) return null;
            Ui.WheelTo(PeoplePage, src);
            var ck = Ui.PointerClick(src, "Source list"); Ui.Finish(ck, src, null, 4000);
            Ui.Press(0x4E); Thread.Sleep(150); Ui.Press(0x0D); Thread.Sleep(500); Ui.UI(() => { }); // N(ightscout), Enter
            Ui.Ok(Ui.UI(() => src.IsDisposed ? "" : src.Text) == "Nightscout" || RowControl(PeoplePage, "URL") != null, "E add " + name + ": Nightscout chosen with the keyboard");
            Thread.Sleep(300);
            var urlRow = RowControl(PeoplePage, "URL");
            var urlBox = urlRow == null ? null : Ui.UI(() => Ui.Walk(urlRow).OfType<TextBox>().FirstOrDefault());
            Ui.Ok(urlBox != null && Ui.UI(() => urlBox.Text) == "", "E add " + name + ": the new person's empty URL box found");
            if (urlBox == null) return null;
            Ui.Ok(Ui.ReplaceText(PeoplePage, urlBox, url, false), "E add " + name + ": the address typed with real keys");
            if (!Save("E add " + name + " save")) return null;
            var p = Person(name);
            Ui.Ok(p != null && Ui.UI(() => (string)Ui.Get(p, "Source")) == "nightscout" && Ui.UI(() => (string)Ui.Get(p, "NsUrl")) == url && Ui.UI(() => (bool)Ui.Get(p, "Enabled")),
                "E add " + name + ": saved as entered (Nightscout, the typed address, turned on)");
            return p == null ? null : Ui.UI(() => (string)Ui.Get(p, "Id"));
        }
        static int KeyOf(string id) { return Ui.UI(() => { var p = People.Cast<object>().FirstOrDefault(x => (string)Ui.Get(x, "Id") == id); return p == null ? -1 : (int)Ui.Get(p, "PhoneKey"); }); }
        static string FirstSend(int from, string path) { var s = Sends(); return s.Skip(from).FirstOrDefault(x => x.Contains(path)); }

        // ------------------------------------------------------------ adding, removing and adding again (PhoneBox keys)
        static void AddPerson()
        {
            Ui.Front();
            var cleo = new FakeNs(17583, 150, Ui.Ms);
            try
            {
                int k0 = Ui.UI(() => (int)Ui.Get(Ui.S, "PhoneKeyNext"));
                Ui.Note("PhoneBox keys before: " + string.Join(", ", Ui.UI(() => People.Cast<object>().Select(p => Ui.Get(p, "Name") + "=" + Ui.Get(p, "PhoneKey")).ToList())) + "; next " + k0);
                int s0 = Sends().Count;
                string id = AddWithUi("Cleo", cleo.Url);
                if (id == null) return;
                int key = KeyOf(id);
                Ui.Ok(key == k0 && key >= 2, "E: Cleo was given the next unused PhoneBox key right away (" + key + ")");
                // her first reading: the app's own first poll after the save, or a harness-triggered one
                double end = Ui.Ms() + 15000; string first = null;
                while (Ui.Ms() < end && (first = FirstSend(s0, "/glucosa-" + key)) == null) { Thread.Sleep(200); if (Ui.Ms() > end - 10000) try { Ui.Poll(id); } catch { } }
                Ui.Note("first PhoneBox request after the save for Cleo: " + (first ?? "none"));
                Ui.Ok(first != null && first.Contains("/api/push/glucosa-" + key + " "), "E: Cleo's first PhoneBox request goes to her own widget glucosa-" + key);
                var after = Sends().Skip(s0).ToList();
                Ui.Ok(!after.Any(s => s.Contains("/glucosa-0")), "E: no request ever goes to glucosa-0");
                Ui.Ok(!after.Any(s => s.Contains("/api/push/glucosa-" + key + " ") && !s.Contains("Cleo")), "E: Cleo's widget gets only Cleo's readings (title Cleo)");
                // new readings for everyone (PhoneBox sends only new readings), then a harness-triggered poll of each
                long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                Ui.nsMain.ValueTime = nowMs; Ui.nsMain.Mgdl = 113; Ui.nsAnna.ValueTime = nowMs; Ui.nsAnna.Mgdl = 277; Ui.nsBen.ValueTime = nowMs; Ui.nsBen.Mgdl = 63;
                int sNew = Sends().Count;
                foreach (var who in new[] { "", "anna", "ben" }) try { Ui.Poll(who); } catch { }
                end = Ui.Ms() + 8000; while (Ui.Ms() < end && !Sends().Skip(sNew).Any(s => s.Contains("/api/push/glucosa "))) Thread.Sleep(100);
                Thread.Sleep(1000);
                var others = Sends().Skip(sNew).ToList();
                Ui.Note("PhoneBox requests after new readings: " + string.Join(" | ", others.Select(x => x.Substring(0, Math.Min(80, x.Length)))));
                Ui.Ok(others.Any(s => s.Contains("/api/push/glucosa ")) || Ui.UI(() => !(bool)Ui.Get(Ui.S, "PhoneBoxEnabled")), "E: the main person still sends to glucosa");
                Ui.Ok(!others.Any(s => s.Contains("/api/push/glucosa-" + key + " ") && (s.Contains("\"Anna\"") || s.Contains("\"Ben\""))), "E: no one else is sent to Cleo's widget");
                Ui.Checkpoint("E-add/people", "Cleo added with the People page", "People \u00B7 open", () => Ui.UI(() => Ui.PageName(Ui.Current) + " \u00B7 " + ((bool)Ui.Get(Ui.S, "SideCollapsed") ? "folded" : "open")), 7, true, false);

                // remove her with the real Remove person button: a saved person is removed at once (question, then the
                // "History deleted." notice), with no Save and connect needed
                Ui.Expect("Remove Cleo", "Yes"); Ui.Expect("deleted", "OK");
                int v1 = Version, s1 = Sends().Count;
                if (!ClickButton(PeoplePage, "Remove person", "E remove Cleo")) return;
                end = Ui.Ms() + 8000; while (Ui.Ms() < end && Version == v1) Thread.Sleep(50);
                Thread.Sleep(800);
                Ui.Ok(Version == v1 + 1, "E remove: removing a saved person is applied at once, in one commit (" + (Version - v1) + ")");
                Ui.Ok(Ui.dialogs.Any(x => x.Contains("History deleted")), "E remove: GlucoWin said her history was deleted");
                Ui.Ok(!File.Exists(Path.Combine(Ui.dataDir, "history_" + id + ".dat")) && !File.Exists(Path.Combine(Ui.dataDir, "history_" + id + ".csv")), "E remove: her history file is gone");
                Ui.Ok(Person("Cleo") == null && Ui.UI(() => !((IList)Ui.Get(Ui.form, "people")).Cast<object>().Any(r => (string)Ui.Get(Ui.Get(r, "P"), "Id") == id)), "E remove: Cleo is no longer followed (no person, no connection)");
                cleo.ValueTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); cleo.Mgdl = 151;
                foreach (var who in new[] { "", "anna", "ben" }) try { Ui.Poll(who); } catch { }
                Thread.Sleep(3000);
                Ui.Ok(!Sends().Skip(s1).Any(s => s.Contains("/glucosa-" + key + " ")), "E remove: nothing more is sent to Cleo's old widget glucosa-" + key);

                // add her again: a new person, a new key (the old one is never given out again)
                int s2 = Sends().Count;
                string id2 = AddWithUi("Cleo", cleo.Url);
                if (id2 == null) return;
                int key2 = KeyOf(id2);
                Ui.Ok(key2 > key, "E re-add: the new Cleo gets a new key (" + key2 + "), not her old " + key);
                end = Ui.Ms() + 15000; first = null;
                while (Ui.Ms() < end && (first = FirstSend(s2, "/glucosa-" + key2)) == null) { Thread.Sleep(200); if (Ui.Ms() > end - 10000) try { Ui.Poll(id2); } catch { } }
                Ui.Ok(first != null, "E re-add: her first PhoneBox request goes to glucosa-" + key2);
                Ui.Ok(!Sends().Skip(s2).Any(s => s.Contains("/glucosa-" + key + " ") || s.Contains("/glucosa-0")), "E re-add: nothing goes to the retired key or to glucosa-0");
                var disk = File.ReadAllText(Path.Combine(Ui.dataDir, "settings.json"));
                Ui.Ok(disk.Contains("\"PhoneKey\":" + key2) && disk.Contains("\"PhoneKeyNext\":" + (key2 + 1)), "E: the keys are saved on disk (Cleo " + key2 + ", next " + (key2 + 1) + ")");
            }
            finally { cleo.Stop(); }
        }

        // ------------------------------------------------------------ screen-capture privacy as shipped
        static void Privacy()
        {
            Ui.Front();
            bool hide = Ui.UI(() => (bool)Ui.Get(Ui.S, "HideFromCapture"));
            Ui.Ok(hide, "P: 'Hide when sharing the screen' is on, as GlucoWin ships it (the screenshot-validation runs turn it off)");
            uint a; bool got = GetWindowDisplayAffinity(Ui.hwnd, out a);
            Ui.Note("main window display affinity: " + (got ? "0x" + a.ToString("X") : "unknown"));
            Ui.Ok(got && a == 0x11, "P: the main window is excluded from screen capture (WDA_EXCLUDEFROMCAPTURE)");
            var ov = Ui.UI(() => Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.GetType().Name == "OverlayForm" && f.Visible));
            if (ov != null) { uint b; bool g2 = GetWindowDisplayAffinity(Ui.UI(() => ov.Handle), out b); Ui.Ok(g2 && b == 0x11, "P: the overlay is excluded from screen capture too (0x" + b.ToString("X") + ")"); }
            else Ui.Blocked("P overlay", "the overlay is not shown in this run");
            // what a screen-sharing app would see: a desktop capture of the window's place, against the app's own rendering
            var r = Ui.UI(() => Ui.form.Bounds);
            using (var screen = new Bitmap(r.Width, r.Height))
            {
                using (var g = Graphics.FromImage(screen)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                screen.Save(Path.Combine(Ui.outDir, "privacy-desktop-capture.png"));
                var own = Ui.UI(() => { var b = new Bitmap(Ui.form.Width, Ui.form.Height); Ui.form.DrawToBitmap(b, new Rectangle(Point.Empty, Ui.form.Size)); return b; });
                own.Save(Path.Combine(Ui.outDir, "privacy-app-rendering.png"));
                double same = Similar(screen, own); own.Dispose();
                Ui.Note("desktop capture vs the app's own rendering: " + (same * 100).ToString("0.0") + "% of sampled pixels match (privacy-desktop-capture.png, privacy-app-rendering.png)");
                Ui.Ok(same < 0.6, "P: a desktop capture does not show GlucoWin's window (" + (same * 100).ToString("0") + "% match)");
            }
        }
        static double Similar(Bitmap a, Bitmap b)
        {
            int n = 0, ok = 0;
            for (int y = 40; y < Math.Min(a.Height, b.Height) - 10; y += 17)
                for (int x = 10; x < Math.Min(a.Width, b.Width) - 10; x += 17)
                {
                    var p = a.GetPixel(x, y); var q = b.GetPixel(x, y); n++;
                    if (Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B) < 30) ok++;
                }
            return n == 0 ? 0 : (double)ok / n;
        }

        // ------------------------------------------------------------ first start on v2.10.8 data
        static void Upgrade()
        {
            Ui.Front();
            var expect = Ui.opts.ContainsKey("upgrade-expect") ? File.ReadAllLines(Ui.opts["upgrade-expect"]) : new string[0];
            Ui.Ok(expect.Length > 0, "U: the v2.10.8 fixture's record was found (" + expect.Length + " lines)");
            Ui.Ok(expect.Any(x => x.StartsWith("H[main]=") && !x.StartsWith("H[main]=0 ")) && expect.Any(x => x == "S.UiLanguage=en"), "U: v2.10.8 really wrote its settings and history (the seeding worked)");
            var names = Ui.UI(() => People.Cast<object>().Select(p => (string)Ui.Get(p, "Id") + "=" + Ui.Get(p, "Name") + "/" + Ui.Get(p, "Enabled") + "/" + Ui.Get(p, "PhoneKey")).ToList());
            Ui.Note("people after the first v2.10.9 start: " + string.Join(", ", names));
            Ui.Ok(names.Contains("anna=Anna/True/2") && names.Contains("ben=Ben/True/3") && names.Contains("cara=Cara/False/4"),
                "U: the same people, turned on or off as before; the two who were sending keep v2.10.8's widgets (Anna glucosa-2, Ben glucosa-3)");
            foreach (var l in expect.Where(x => x.StartsWith("H[")))
            {
                string id = l.Substring(2, l.IndexOf(']') - 2), want = l.Substring(l.IndexOf('=') + 1);
                int count = int.Parse(want.Split(' ')[0]);
                int have = Ui.UI(() =>
                {
                    object st = id == "main" ? Ui.Get(Ui.Get(Ui.form, "Engine"), "Store") : null;
                    if (st == null) { var r = ((IList)Ui.Get(Ui.form, "people")).Cast<object>().FirstOrDefault(x => (string)Ui.Get(Ui.Get(x, "P"), "Id") == id); if (r != null) st = Ui.Get(Ui.Get(r, "Engine"), "Store"); }
                    if (st == null) return -1;
                    var vals = (IList)Ui.Get(st, "vals"); return vals.Count;
                });
                if (have >= 0) Ui.Ok(have >= count, "U: " + id + "'s history from v2.10.8 is there (" + count + " readings written by v2.10.8, " + have + " now, new readings included)");
                else Ui.Note("U: " + id + " is not followed now (turned off); its history file is checked by the upgrade matrix");
            }
            string file = File.ReadAllText(Path.Combine(Ui.dataDir, "settings.json"));
            Ui.Ok(file.Contains("\"PhoneKeysAssigned\":true"), "U: the keys were written once, on the first start");
            Ui.Ok(!System.Text.RegularExpressions.Regex.IsMatch(file, "synthetic@example\\.invalid|secret-\\w+-synthetic"), "U: no account name or secret in plain text in settings.json");
            Ui.Ok(Ui.UI(() => (string)Ui.Get(Ui.S, "UiLanguage")) == "en", "U: preferences kept");
            int s0 = Sends().Count;
            foreach (var who in new[] { "", "anna", "ben" }) try { Ui.Poll(who); } catch { }
            Thread.Sleep(3000);
            var s = Sends().Skip(s0).ToList();
            Ui.Note("PhoneBox requests after the upgrade: " + string.Join(" | ", s.Select(x => x.Substring(0, Math.Min(90, x.Length)))));
            Ui.Ok(!s.Any(x => x.Contains("/glucosa-0")), "U: nothing goes to glucosa-0");
            Ui.Checkpoint("U/dashboard", "first start after upgrading from v2.10.8", Ui.Expect0(0, "main", false), Ui.Observe, 0, false, false);
            if (Ui.Current != 7) Ui.NavClick(7, "upgrade-people");
            Ui.Checkpoint("U/people", "People after upgrading", "People \u00B7 open", () => Ui.UI(() => Ui.PageName(Ui.Current) + " \u00B7 " + ((bool)Ui.Get(Ui.S, "SideCollapsed") ? "folded" : "open")), 7, true, false);
        }

        // ------------------------------------------------------------ CSV and PDF through the real buttons and Save dialog
        static string ExportOne(string field, string ext, string who)
        {
            if (Ui.Current != 0) Ui.NavClick(0, "to-dashboard");
            var page = Ui.UI(() => ((Control[])Ui.Get(Ui.form, "pages"))[0]);
            var btn = Ui.UI(() => (Control)Ui.Get(Ui.form, field));
            Ui.Ok(btn != null && Ui.WheelTo(page, btn), "X " + ext + ": the report's " + ext.ToUpper() + " button is in view");
            int d0 = Ui.Dialogs;
            Ui.Expect("GlucoWin-" + who, "Save");          // the Windows Save dialog, with the suggested name
            Ui.Expect("Report exported to", "OK");
            var ck = Ui.PointerClick(btn, "report " + ext); Ui.Finish(ck, btn, null, 5000);
            Ui.Ok(ck.Clicked >= 0, "X " + ext + ": the real pointer click reached the button");
            double end = Ui.Ms() + 30000; while (Ui.Ms() < end && Ui.Dialogs < d0 + 2) Thread.Sleep(100);
            string rec; lock (Ui.dialogs) rec = Ui.dialogBodies.Count >= d0 + 2 ? Ui.dialogBodies[d0 + 1] : "";
            var m = System.Text.RegularExpressions.Regex.Match(rec, @"([A-Za-z]:\\[^']*?\." + ext + ")");
            Ui.Ok(m.Success, "X " + ext + ": saved through the Save dialog, and GlucoWin said where (" + Ui.Short(rec) + ")");
            if (!m.Success) return null;
            string path = m.Groups[1].Value;
            Ui.Ok(File.Exists(path) && Path.GetFileName(path).StartsWith("GlucoWin-" + who + "-"), "X " + ext + ": the file exists and its name carries the person (" + Path.GetFileName(path) + ")");
            try { File.Copy(path, Path.Combine(Ui.outDir, "export-" + Path.GetFileName(path)), true); } catch { }
            return path;
        }
        static void Export()
        {
            Ui.Front();
            string who = Ui.opts.ContainsKey("dash") ? Ui.opts["dash"] : "Anna";
            Ui.Ok(Ui.UI(() => (string)Ui.Get(Ui.form, "ViewName")) == who, "X: the Dashboard shows " + who);
            var csv = ExportOne("dayCsv", "csv", who);
            if (csv != null)
            {
                var lines = File.ReadAllLines(csv);
                int want = who == "Anna" ? Ui.nsAnna.Mgdl : who == "Ben" ? Ui.nsBen.Mgdl : Ui.nsMain.Mgdl;
                Ui.Note("CSV: " + lines.Length + " lines; first: " + (lines.Length > 0 ? lines[0] : "") + " | " + (lines.Length > 1 ? lines[1] : ""));
                Ui.Ok(lines.Length >= 2 && lines.Skip(1).Any(l => l.Contains(want.ToString())), "X csv: the rows hold " + who + "'s readings (" + want + " mg/dL)");
                int other = who == "Anna" ? Ui.nsBen.Mgdl : Ui.nsAnna.Mgdl;
                Ui.Ok(!lines.Skip(1).Any(l => System.Text.RegularExpressions.Regex.IsMatch(l, "(^|[^0-9])" + other + "([^0-9]|$)")), "X csv: no one else's readings (" + other + ")");
            }
            var pdf = ExportOne("dayPdf", "pdf", who);
            if (pdf != null)
            {
                var b = File.ReadAllBytes(pdf); string head = System.Text.Encoding.ASCII.GetString(b, 0, Math.Min(8, b.Length)); string tail = System.Text.Encoding.ASCII.GetString(b, Math.Max(0, b.Length - 16), Math.Min(16, b.Length));
                Ui.Ok(head.StartsWith("%PDF-") && tail.Contains("%%EOF") && b.Length > 20000, "X pdf: a complete PDF file (" + b.Length + " bytes)");
            }
        }

        // ------------------------------------------------------------ close to the tray, restore, exit
        static void Tray()
        {
            Ui.Front();
            // the real close button: found with the window's own hit test (HTCLOSE) on the title bar
            Point close = CaptionButton(5);
            Ui.Ok(close != Point.Empty, "T: the window's close button located (" + close + ")");
            if (close == Point.Empty) return;
            Ui.MoveTo(close); Thread.Sleep(100);
            var d = new Ui.INPUT { type = 0 }; d.u.mi.dwFlags = 2; var u = new Ui.INPUT { type = 0 }; u.u.mi.dwFlags = 4;
            Ui.Send(d); Thread.Sleep(60); Ui.Send(u);
            double end = Ui.Ms() + 5000; while (Ui.Ms() < end && Ui.UI(() => Ui.form.Visible)) Thread.Sleep(50);
            Ui.Ok(!Ui.UI(() => Ui.form.Visible), "T: the real click on X hides the window to the tray (GlucoWin keeps running)");
            Ui.Ok(Ui.UI(() => { var t = (NotifyIcon)Ui.Get(Ui.form, "tray"); return t != null && t.Visible; }), "T: the tray icon is shown");
            int s0; lock (Ui.sink) s0 = Ui.sink.Count;
            try { Ui.Poll(""); } catch { }
            Thread.Sleep(1500);
            Ui.Ok(Ui.CurMg("") > 0, "T: readings still arrive while the window is hidden (" + Ui.CurMg("") + ")");
            // restore: the tray icon's double-click handler, invoked by the harness (the icon sits in the notification area,
            // outside reliable pointer reach): labelled harness-invoked
            Ui.Note("harness-invoked: the tray icon's double-click (ShowMain)");
            Ui.UI(() => Ui.Call(Ui.form, "ShowMain"));
            Thread.Sleep(800);
            Ui.Ok(Ui.UI(() => Ui.form.Visible && Ui.form.WindowState == FormWindowState.Normal), "T: the window is back, not minimised");
            Ui.MoveTo(Ui.Center(Ui.UI(() => ((Control[])Ui.Get(Ui.form, "pages"))[Ui.Current]))); // off the X (its highlight and tooltip)
            Ui.Front(); // the title bar click moves the pointer off the X; its tooltip fades on its own (it would cover the picture)
            end = Ui.Ms() + 8000; while (Ui.Ms() < end && TooltipShown()) Thread.Sleep(100);
            Thread.Sleep(300);
            Ui.Checkpoint("T/restored", "restored from the tray", Ui.Expect0(Ui.Current, "main", false), Ui.Observe, Ui.Current, false, false);
            // minimise with the real minimise button
            Point min = CaptionButton(2);
            if (min != Point.Empty)
            {
                Ui.MoveTo(min); Thread.Sleep(150);
                Ui.Note("minimise button at " + min + ": hit test " + (int)SendMessage(Ui.hwnd, 0x0084, IntPtr.Zero, (IntPtr)((min.Y << 16) | (min.X & 0xFFFF))) + ", foreground is GlucoWin " + (GetForegroundWindow() == Ui.hwnd));
                Ui.Send(d); Thread.Sleep(150); Ui.Send(u);
                bool was = IsIconic(Ui.hwnd); Ui.Note("after the click: iconic " + was);
                end = Ui.Ms() + 4000; while (Ui.Ms() < end) { bool now = IsIconic(Ui.hwnd); if (now != was) { Ui.Note("iconic changed to " + now); was = now; } if (now && Ui.UI(() => Ui.form.WindowState) == FormWindowState.Minimized) break; Thread.Sleep(30); }
                Ui.Note("window state " + Ui.UI(() => Ui.form.WindowState) + ", iconic " + IsIconic(Ui.hwnd) + ", foreground GlucoWin " + (GetForegroundWindow() == Ui.hwnd));
                Ui.Ok(Ui.UI(() => Ui.form.WindowState) == FormWindowState.Minimized, "T: the real click on the minimise button minimises the window");
                Ui.Note("harness-invoked: the tray icon's double-click (ShowMain)");
                Ui.UI(() => Ui.Call(Ui.form, "ShowMain")); Thread.Sleep(800);
                Ui.Ok(Ui.UI(() => Ui.form.Visible && Ui.form.WindowState == FormWindowState.Normal), "T: restored from minimised");
            }
            else Ui.Ok(false, "T: the minimise button found by hit test");
            // exit: the tray menu's Exit runs ExitApp; invoked by the harness, then checked after the window's loop ends
            Ui.Note("harness-invoked: the tray menu's Exit (ExitApp)");
            var settings = Path.Combine(Ui.dataDir, "settings.json"); var before = File.GetLastWriteTimeUtc(settings);
            var trayIcon = (NotifyIcon)Ui.UI(() => Ui.Get(Ui.form, "tray"));
            Ui.ExitExpected = true;
            Ui.form.BeginInvoke((Action)(() => Ui.Call(Ui.form, "ExitApp")));
            end = Ui.Ms() + 10000; while (Ui.Ms() < end && !Ui.Exited) Thread.Sleep(50);
            Ui.Ok(Ui.Exited, "T: Exit ends GlucoWin's window loop");
            Ui.Ok(!trayIcon.Visible, "T: the tray icon is removed on exit");
            Ui.Ok(File.GetLastWriteTimeUtc(settings) >= before && File.Exists(settings), "T: the settings file is still there after exit");
            Ui.Ok(!Application.OpenForms.Cast<Form>().Any(f => f.Visible), "T: no GlucoWin window is left open");
        }

        // ------------------------------------------------------------ RC3: a patient bound while a People save is being made
        static string Plain(string enc)
        {
            if (string.IsNullOrEmpty(enc)) return "";
            string p = (string)Ui.Call(Ui.T("Crypto"), "Unprotect", enc) ?? "";
            return p == "" ? "<unreadable>" : p;
        }
        /// <summary>A person as settings.json holds it on disk now, read with GlucoWin's own reader (not the running settings).</summary>
        static object OnDisk(string id)
        {
            string file = (string)Ui.Call(Ui.T("Paths"), "Get", "settings.json");
            var de = Ui.T("Json").GetMethod("De", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).MakeGenericMethod(Ui.T("AppSettings"));
            var s = de.Invoke(null, new object[] { File.ReadAllText(file, Encoding.UTF8) });
            var ppl = (IList)Ui.Get(s, "People");
            return ppl == null ? null : ppl.Cast<object>().FirstOrDefault(p => (string)Ui.Get(p, "Id") == id);
        }
        static string DiskBound(string id) { var p = OnDisk(id); return p == null ? "<no person>" : Plain((string)Ui.Get(p, "LibreBoundEnc")); }
        static string LastDialogBody() { lock (Ui.dialogs) return Ui.dialogBodies.Count == 0 ? "" : Ui.dialogBodies[Ui.dialogBodies.Count - 1]; }
        static string State() { return Ui.UI(() => Ui.PageName(Ui.Current) + " \u00B7 " + ((bool)Ui.Get(Ui.S, "SideCollapsed") ? "folded" : "open")); }

        /// <summary>RC3, the RC2 release blocker through the window: the People page is open and a rename is typed for Lia (a
        /// LibreLinkUp person, first in the list, no patient bound yet) and Ben's server address is changed; Save and connect is
        /// clicked with the real pointer; while GlucoWin asks what to do with Ben's history, Lia's connection binds the account's
        /// only patient, the step a poll takes (harness-invoked: networking is off and there is no pretend LibreLinkUp server,
        /// so the patient list is supplied). The binding must stay on disk after the bind,
        /// after the save, and after a restart (bindcheck). RC2 lost it at the save.</summary>
        static void BindRace()
        {
            Ui.Front();
            GoPeople();
            Thread.Sleep(800); Ui.UI(() => { });
            Ui.Ok(Ui.Runner("lia") != null, "R: Lia's connection runs");
            Ui.Ok(DiskBound("lia") == "", "R: no patient bound for Lia before the test (" + DiskBound("lia") + ")");
            var box = Ui.NameBox(PeoplePage, "Lia");
            Ui.Ok(box != null, "R: Lia's name box found on the People page");
            if (box == null) return;
            Ui.Ok(Ui.ReplaceText(PeoplePage, box, "Lia renamed", false), "R: the new name typed with real keys");
            Ui.Ok(Ui.PeopleDirty, "R: the People page holds the unsaved rename");
            // Ben, after Lia in the list, gets a new server: the save asks what to do with his history, and Lia's connection
            // binds while that question is on screen (after the save has built Lia's saved copy, before it is written)
            var nsNew = new FakeNs(17584, 90, Ui.Ms);
            string benUrl = Ui.UI(() => { var b = People.Cast<object>().First(x => (string)Ui.Get(x, "Id") == "ben"); return (string)Ui.Get(b, "NsUrl"); });
            var ub = Ui.NameBox(PeoplePage, benUrl);
            Ui.Ok(ub != null && Ui.ReplaceText(PeoplePage, ub, nsNew.Url, false), "R: Ben's server address typed with real keys");
            Exception err = null; bool adopted = false; string atAnswer = null;
            Ui.BeforeAnswer = () =>
            {
                Ui.Note("harness-invoked, while GlucoWin asks about Ben's history: Lia's connection binds the account's only patient 'pat-A', as a poll does after LibreLinkUp lists one patient (PollCopy, the provider's bind and Save on its copy, AdoptSession), on this background thread");
                try
                {
                    var ps = Ui.Get(Ui.Runner("lia"), "Ps");
                    var c = Ui.Call(ps, "PollCopy");
                    Ui.Set(c, "LibreBoundEnc", Ui.Call(Ui.T("Crypto"), "Protect", "pat-A"));
                    ((Action)Ui.Get(c, "SaveHook"))();
                    var m = ps.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).First(x => x.Name == "AdoptSession" && x.GetParameters().Length == 1);
                    adopted = (bool)m.Invoke(ps, new[] { c });
                }
                catch (Exception ex) { err = ex; }
                atAnswer = DiskBound("lia");
            };
            Ui.Expect("can't check whether the new connection belongs to the same person", "Apply");
            int d0 = Ui.Dialogs;
            if (!Save("R save")) { Ui.BeforeAnswer = null; return; }
            Ui.Ok(Ui.Dialogs == d0 + 1 && LastDialogBody().Contains("can't check whether"), "R: the save asked about Ben's history (and was answered Apply: a new history)");
            Ui.Ok(err == null && adopted, "R: Lia's connection took the binding while the question was open" + (err == null ? "" : " (" + err.GetType().Name + ": " + err.Message + ")"));
            Ui.Ok(atAnswer == "pat-A", "R: while the question was open, pat-A was on disk for Lia (" + atAnswer + ")");
            Thread.Sleep(1000);
            var disk = OnDisk("lia");
            Ui.Ok(disk != null && (string)Ui.Get(disk, "Name") == "Lia renamed", "R: the rename is on disk");
            Ui.Ok(DiskBound("lia") == "pat-A", "R: after the real Save and connect, Lia is still bound to pat-A on disk (" + DiskBound("lia") + ")");
            var cur = Person("Lia renamed");
            Ui.Ok(cur != null && Plain(Ui.UI(() => (string)Ui.Get(cur, "LibreBoundEnc"))) == "pat-A", "R: and in the running settings");
            Ui.Ok(Ui.CurMg("lia") < 0, "R: no reading for Lia (none was fetched)");
            Ui.Checkpoint("R/bindrace", "Lia renamed and bound", "People \u00B7 open", State, 7, true, false);
        }

        /// <summary>RC4, L8, with --libre --lost: Lia (LibreLinkUp, no patient chosen) has 40 readings and no saved binding, as
        /// after an older build lost it. The step a poll takes (the production Source.ResolvePatient with Lia's live history as
        /// the engine gives it; harness-invoked, networking is off) must take no patient although the account lists only one;
        /// the same step with an empty history still takes it. Then the explicit recovery through the window: Lia's patient is
        /// chosen on the People page (set in the page's draft, as choosing it after Search does), the real Save and connect
        /// click, GlucoWin asks what to do with her 40 readings and the default answer (a new history) is applied; the old
        /// history stays on disk unchanged.</summary>
        static void LostBind()
        {
            Ui.Front();
            var run = Ui.Runner("lia");
            Ui.Ok(run != null, "L8: Lia's connection runs");
            if (run == null) return;
            var store = Ui.Store("lia");
            string oldFile = Ui.UI(() => (string)Ui.Get(Person("Lia"), "HistoryFile"));
            int n0 = Ui.UI(() => (int)Ui.Call(store, "CountBefore", long.MaxValue));
            Ui.Ok(n0 == 40, "L8: Lia's history holds the 40 seeded readings (" + n0 + ")");
            Ui.Ok(DiskBound("lia") == "", "L8: no patient saved for Lia (" + DiskBound("lia") + ")");
            Ui.Ok(!Ui.UI(() => (bool)Ui.Call(store, "ProvablyEmpty")), "L8: her live history is not empty for GlucoWin");
            var src = Ui.Call(Ui.T("Source"), "Create", "libre");
            var m = src.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).First(x => x.Name == "ResolvePatient");
            Ui.Note("harness-invoked: LibreLinkUp's patient choice (Source.ResolvePatient) as Lia's poll makes it, with her live history's emptiness check (DataStore.ProvablyEmpty), the account listing only pat-B");
            foreach (bool liveHistory in new[] { true, false })
            {
                var list = new Dictionary<string, string> { { "pat-B", "pat-B" } };
                bool setCalled = false; Action<string> set = b => { setCalled = true; };
                Func<bool> empty = liveHistory ? (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), store, "ProvablyEmpty") : () => true;
                Ui.Set(src, "HistoryEmpty", empty);
                Ui.Set(src, "BoundNow", false);
                var args = new object[m.GetParameters().Length]; args[0] = ""; args[1] = ""; args[2] = list; args[3] = set; for (int i = 4; i < args.Length; i++) args[i] = false;
                string pick = Ui.UI(() => (string)m.Invoke(src, args));
                if (liveHistory)
                    Ui.Ok(pick == null && !setCalled && (bool)Ui.Get(src, "OwnerUnknown"), "L8: with her 40 readings, the only patient pat-B is not taken (" + (pick ?? "none") + "), reported as unknown");
                else
                    // GW-20: the only patient is bound (saved first) and read from the next poll on: no patient for this call
                    Ui.Ok(pick == null && setCalled && (bool)Ui.Get(src, "BoundNow") && !(bool)Ui.Get(src, "OwnerUnknown"), "L8 control: with an empty history the only patient is still taken: bound and saved first, read from the next poll (" + (setCalled ? "saved" : "not saved") + ")");
            }
            Ui.Poll("lia"); Thread.Sleep(1500);
            Ui.Ok(Ui.UI(() => (int)Ui.Call(store, "CountBefore", long.MaxValue)) == 40 && DiskBound("lia") == "", "L8: after a real poll (offline), still 40 readings and no patient saved");
            // the explicit choice
            GoPeople();
            Thread.Sleep(800); Ui.UI(() => { });
            Ui.UI(() => { var pg = Ui.Get(Ui.form, "pg"); var pd = (IList)Ui.Get(pg, "PD"); var d = pd.Cast<object>().First(x => (string)Ui.Get(x, "Id") == "lia"); Ui.Set(d, "LibrePatientId", "pat-B"); Ui.Set(pg, "peopleDirty", true); });
            Ui.Note("harness-set: Lia's patient pat-B chosen in the People page's draft (what choosing it after Search does; Search needs the network)");
            Ui.Expect("can't check whether the new connection belongs to the same person", "Apply");
            int d0 = Ui.Dialogs;
            if (!Save("L8 save")) return;
            Ui.Ok(Ui.Dialogs == d0 + 1 && LastDialogBody().Contains("40"), "L8: the save asked what to do with Lia's 40 readings (answered with the default: a new history)");
            var lia = Person("Lia");
            string newId = lia == null ? null : Ui.UI(() => (string)Ui.Get(lia, "Id"));
            Ui.Ok(newId != null && newId != "lia", "L8: Lia now uses a new history (" + newId + ")");
            var disk = newId == null ? null : OnDisk(newId);
            Ui.Ok(disk != null && (string)Ui.Get(disk, "LibrePatientId") == "pat-B", "L8: pat-B is saved as her chosen patient on disk");
            var old = Activator.CreateInstance(Ui.T("DataStore"));
            Ui.Set(old, "FileName", oldFile); Ui.Set(old, "ReadOnly", true); Ui.Call(old, "Load");
            int oldRows = (int)Ui.Call(old, "CountBefore", long.MaxValue);
            Ui.Ok(oldRows == 40, "L8: her old history is still on disk with its 40 readings (" + oldRows + ")");
            Ui.Ok(newId != null && Ui.UI(() => (int)Ui.Call(Ui.Store(newId), "CountBefore", long.MaxValue)) == 0, "L8: the new history starts empty");
            Ui.Checkpoint("R/lostbind", "Lia's patient chosen, new history", "People \u00B7 open", State, 7, true, false);
        }

        /// <summary>RC3: after a restart on bindrace's data: Lia keeps her name and pat-A. Then what LibreLinkUp's patient choice
        /// (the production Source.ResolvePatient, harness-invoked) does with her restarted settings when the account lists only
        /// another patient, and when it lists both.</summary>
        static void BindCheck()
        {
            Ui.Front();
            var p = Person("Lia renamed");
            Ui.Ok(p != null, "R restart: Lia is loaded with her new name");
            string enc = p == null ? "" : Ui.UI(() => (string)Ui.Get(p, "LibreBoundEnc"));
            Ui.Ok(Plain(enc) == "pat-A", "R restart: still bound to pat-A (" + Plain(enc) + ")");
            Ui.Ok(DiskBound("lia") == "pat-A", "R restart: pat-A on disk");
            var src = Ui.Call(Ui.T("Source"), "Create", "libre");
            var m = src.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).First(x => x.Name == "ResolvePatient");
            Ui.Note("harness-invoked: LibreLinkUp's patient choice (Source.ResolvePatient) with Lia's restarted settings");
            foreach (var ids in new[] { new[] { "pat-B" }, new[] { "pat-A", "pat-B" } })
            {
                var list = new Dictionary<string, string>(); foreach (var i in ids) list[i] = i;
                bool setCalled = false; Action<string> set = b => { setCalled = true; };
                var args = new object[m.GetParameters().Length]; args[0] = ""; args[1] = enc; args[2] = list; args[3] = set; for (int i = 4; i < args.Length; i++) args[i] = false;
                Ui.Set(src, "BoundNow", false);
                var pick = (string)m.Invoke(src, args);
                string what = "R restart, the account lists " + string.Join(" + ", ids);
                if (ids.Length == 1) Ui.Ok(pick == null && !setCalled && !(bool)Ui.Get(src, "BoundNow"), what + ": nothing is read and pat-B is never bound (" + (pick ?? "none") + ")");
                else Ui.Ok(pick == "pat-A" && !setCalled, what + ": pat-A is read (" + (pick ?? "none") + ")");
            }
            Ui.Ok(Ui.CurMg("lia") < 0, "R restart: no reading for Lia");
            GoPeople();
            Ui.Ok(Ui.NameBox(PeoplePage, "Lia renamed") != null, "R restart: the People page shows Lia's new name");
            Ui.Checkpoint("R/bindcheck", "restart after the binding race", "People \u00B7 open", State, 7, true, false);
        }
    }
}
