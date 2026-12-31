using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    /// <summary>v2.10.15 QA-10 (alarm windows inside the screen with their owner told apart) and QA-11 (the IDs the overlay
    /// adds after shortening shown next to the right people on the People page).</summary>
    static partial class Runner
    {
        const string Qa10Prefix = "Alexandra Catherine Wellington-Smythe of the Northern Regional Diabetes Clinic, Paediatric Endocrinology Wing, Room 14, Continuous Glucose Monitoring Follow-up Group, Weekend and Holiday Cover, ";

        static AppSettings Qa10Settings()
        {
            Theme.Apply(new AppSettings());
            var s = new AppSettings { SaveHook = () => { } }; s.EnsureDefaults();
            s.MultiEnabled = true; s.OvEnabled = false; s.MainName = "Main";
            s.People = new List<PersonConfig> {
                new PersonConfig { Id = "qa10-a", Name = Qa10Prefix + "Morning", Source = "demo", Enabled = true },
                new PersonConfig { Id = "qa10-b", Name = Qa10Prefix + "Evening", Source = "demo", Enabled = true },
                new PersonConfig { Id = "qa10-c", Name = "Dana", Source = "demo", Enabled = true } };
            return s;
        }

        /// <summary>Whether a control is set to be shown (Visible reads false for every child of a window that is not open).</summary>
        static bool Qa10Shown(Control c)
        {
            return (bool)typeof(Control).GetMethod("GetState", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(c, new object[] { 2 });
        }

        /// <summary>Every visible child of the alarm window, with its rectangle in the window's client area.</summary>
        static List<Tuple<Control, Rectangle>> Qa10Parts(Form f)
        {
            var res = new List<Tuple<Control, Rectangle>>();
            Action<Control, Point> walk = null;
            walk = (c, at) =>
            {
                foreach (Control k in c.Controls)
                {
                    if (!Qa10Shown(k)) continue;
                    var r = new Rectangle(at.X + k.Left, at.Y + k.Top, k.Width, k.Height);
                    if (k is Panel) walk(k, r.Location); else res.Add(Tuple.Create(k, r));
                }
            };
            walk(f, Point.Empty);
            return res;
        }

        /// <summary>Checks one laid-out alarm window against a work area: the outer window inside it, every part inside the
        /// client area and apart from the others, each text at its own preferred size (nothing clipped).</summary>
        static void Qa10Check(AlarmForm f, Rectangle area, string w)
        {
            Ok(area.Contains(f.Bounds), w + "the window " + f.Bounds + " is inside the work area " + area);
            var parts = Qa10Parts(f);
            var client = new Rectangle(Point.Empty, f.ClientSize);
            foreach (var p in parts)
            {
                string n = p.Item1.GetType().Name + " '" + p.Item1.Text.Replace("\n", " | ") + "'";
                Ok(client.Contains(p.Item2), w + n + " " + p.Item2 + " is inside the client area " + client);
                var pref = p.Item1.GetPreferredSize(Size.Empty);
                if (p.Item1 is Label && ((Label)p.Item1).MaximumSize.Width > 0) pref = p.Item1.GetPreferredSize(new Size(((Label)p.Item1).MaximumSize.Width, 0));
                Ok(p.Item2.Width >= pref.Width && p.Item2.Height >= pref.Height, w + n + " has its whole size (" + p.Item2.Size + " >= " + pref + ")");
            }
            for (int i = 0; i < parts.Count; i++)
                for (int j = i + 1; j < parts.Count; j++)
                    if (parts[i].Item2.IntersectsWith(parts[j].Item2))
                        Ok(false, w + "'" + parts[i].Item1.Text + "' and '" + parts[j].Item1.Text + "' overlap");
            foreach (var b in new[] { "Stop", "Snooze 30 min", "1 h", "2 h" })
                Ok(parts.Any(p => p.Item1 is FlatBtn && p.Item1.Text == (b.EndsWith(" h") ? b : I18n.T(b))), w + "the " + b + " button is shown");
        }

        /// <summary>QA-10. Would fail if a long owner name made the alarm window wider than the work area, if the shown name lost
        /// its distinguishing end (Morning/Evening) or a generated ID, if two shortened names stayed alike without the
        /// owner's own ID, if the accessible name were not the whole name, if the reading or a button were clipped, hidden or
        /// overlapped, or if a narrow work area with the fallback note pushed a button out of the window.</summary>
        static void Test_QA15Identity_AlarmBounds()
        {
            FittedTags.Reset();
            var s = Qa10Settings();
            var r = new Reading { Time = Gl.Now(), Mgdl = 60, Delta = 0, Rate = 0 };
            var al = PeopleNames.Aliases(s);
            var parts = PeopleNames.ShownParts(s, new List<string> { "", "qa10-a", "qa10-b", "qa10-c" }, Theme.Base);
            Ok(parts["qa10-a"].Tag == null && parts["qa10-b"].Tag == null, "QA10: the two full names differ (no ID to start with)");
            var peers = parts.ToList();
            var area = new Rectangle(0, 0, 1518, 754);
            string note = I18n.T("This window appears because the overlay doesn't show this person and this alarm is only shown as an animation.");
            using (var f = new AlarmForm(s, m => { }, AlarmTypes.Low, r, s.Alarm(AlarmTypes.Low), parts["qa10-b"].Full, note))
            {
                f.AreaOverride = area;
                f.SetOwner(parts["qa10-b"], "qa10-b", peers, id => al[id]);
                f.FitToArea();
                var who = f.WhoLabel;
                string shown = who.Text.Replace("\n", " ");
                Ok(shown.TrimEnd().EndsWith("Evening"), "QA10 long: the shown name keeps its distinguishing end ('" + who.Text.Replace("\n", " | ") + "')");
                Ok(!shown.Contains("Morning") && !shown.Contains("#"), "QA10 long: no other person's ending and no ID that isn't needed");
                Ok(who.AccessibilityObject.Name == parts["qa10-b"].Full, "QA10 long: the accessible name is the whole name");
                Ok(f.WhoTip.GetToolTip(who) == (who.Text == parts["qa10-b"].Full ? "" : parts["qa10-b"].Full), "QA10 long: a shortened name shows the whole one on hover");
                Ok(who.Text.Split('\n').Length <= 2, "QA10 long: the name takes at most two lines");
                Qa10Check(f, area, "QA10 long: ");
                Ok(FittedTags.Of("qa10-b") == null, "QA10 long: no ID was added, so none is listed for People");

                // the same window: the name changes to a very long unbroken tagged one (no spaces, other scripts, a literal &)
                string unbroken = string.Concat(Enumerable.Repeat("\u674E\u5C0F\u9F8DW&\u00C9", 60));
                f.SetOwner(new ShownLabel(unbroken, "#" + al["qa10-b"]), "qa10-b", peers, id => al[id]);
                Ok(who.Text.EndsWith(" #" + al["qa10-b"]) && who.Text.Contains("\u2026"), "QA10 unbroken: shortened in the middle, the whole ID at the end ('" + who.Text.Replace("\n", " | ") + "')");
                Ok(who.AccessibilityObject.Name == unbroken + " #" + al["qa10-b"] && !who.UseMnemonic, "QA10 unbroken: the accessible name is the whole tagged name, & as typed");
                Qa10Check(f, area, "QA10 unbroken: ");
            }

            // names alike at both ends: the shortened ones would look the same, so the owner's own ID is added
            var s2 = Qa10Settings();
            s2.People[0].Name = Qa10Prefix + "Morning group, " + Qa10Prefix + "end";
            s2.People[1].Name = Qa10Prefix + "Evening group, " + Qa10Prefix + "end";
            var parts2 = PeopleNames.ShownParts(s2, new List<string> { "", "qa10-a", "qa10-b", "qa10-c" }, Theme.Base);
            var al2 = PeopleNames.Aliases(s2);
            using (var f = new AlarmForm(s2, m => { }, AlarmTypes.Low, r, s2.Alarm(AlarmTypes.Low), parts2["qa10-a"].Full, null))
            {
                f.AreaOverride = area;
                f.SetOwner(parts2["qa10-a"], "qa10-a", parts2.ToList(), id => al2[id]);
                f.FitToArea();
                Ok(f.WhoLabel.Text.EndsWith(" #" + al2["qa10-a"]), "QA10 alike: the owner's own ID is added ('" + f.WhoLabel.Text.Replace("\n", " | ") + "')");
                Ok(!f.WhoLabel.Text.Contains("#" + al2["qa10-b"]), "QA10 alike: never the other person's ID");
                Ok(FittedTags.Of("qa10-a") == "#" + al2["qa10-a"], "QA10 alike: the added ID is listed for the People page while the window is open");
                Qa10Check(f, area, "QA10 alike: ");
            }
            Ok(FittedTags.Of("qa10-a") == null, "QA10 alike: the ID is no longer listed once the window is gone");

            // a narrow work area with the fallback note: the buttons wrap, everything stays in the window and on screen
            var small = new Rectangle(100, 50, 420, 600);
            using (var f = new AlarmForm(s, m => { }, AlarmTypes.Low, r, s.Alarm(AlarmTypes.Low), parts["qa10-a"].Full, note, "Also: Dana · Low · 62 mg/dL; " + Qa10Prefix + "Evening · Low · 61 mg/dL"))
            {
                f.AreaOverride = small;
                f.SetOwner(parts["qa10-a"], "qa10-a", peers, id => al[id]);
                f.FitToArea();
                Ok(f.WhoLabel.Text.Replace("\n", " ").TrimEnd().EndsWith("Morning"), "QA10 narrow: the name still ends in Morning ('" + f.WhoLabel.Text.Replace("\n", " | ") + "')");
                Qa10Check(f, small, "QA10 narrow: ");
                Ok(Qa10Parts(f).Any(p => p.Item1.Name == "note"), "QA10 narrow: the fallback note is shown");
            }
            FittedTags.Reset();
        }

        /// <summary>QA-11. Would fail if the IDs the overlay adds after shortening were not shown next to the right person on the
        /// People page (once each), if a third person got one, if an editable name got the ID, or if a later change of those
        /// IDs (a reordered list, a rename) left a stale or swapped ID, lost a pending edit or moved the focus.</summary>
        static void Test_QA15Identity_OverlayToPeople()
        {
            FittedTags.Reset();
            var s = Qa10Settings();
            var al = PeopleNames.Aliases(s);
            var ids = new List<string> { "", "qa10-a", "qa10-b", "qa10-c" };
            Func<AppSettings, List<string>, int, List<OverlayForm.NameSlot>> fit = (st, order, room) =>
            {
                var parts = PeopleNames.ShownParts(st, order, Theme.Base);
                var slots = order.Select(id => new OverlayForm.NameSlot { Id = id, Label = parts[id], Room = room }).ToList();
                var a = PeopleNames.Aliases(st);
                Func<string, int> measure = x => (int)Math.Ceiling(OverlayForm.NameWidth(x, "Segoe UI", true, 15f));
                OverlayForm.FitGroup(slots, measure, x => LabelLooks.PathLook(x, LabelLooks.Family("Segoe UI"), (int)FontStyle.Bold, 15f), id => a[id]);
                OverlayForm.PublishFitted(slots, parts);
                return slots;
            };
            int roomPx = (int)Math.Ceiling(OverlayForm.NameWidth(Qa10Prefix, "Segoe UI", true, 15f)) / 2;
            var first = fit(s, ids, roomPx);
            Ok(first[1].Label.Tag == "#" + al["qa10-a"] && first[2].Label.Tag == "#" + al["qa10-b"], "QA11: the overlay added the two IDs after shortening");
            Ok(FittedTags.Of("qa10-a") == "#" + al["qa10-a"] && FittedTags.Of("qa10-b") == "#" + al["qa10-b"], "QA11: the overlay's IDs are listed by person");
            Ok(FittedTags.Of("qa10-c") == null && FittedTags.Of("") == null, "QA11: nobody else gets one");

            using (var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-32000, -32000), Size = new Size(900, 700) })
            using (var page = new Page("People", null))
            {
                page.Width = Theme.S(700);
                host.Controls.Add(page);
                var view = PeopleTagView.For(s);
                var g = page.Section("Several people");
                view.MainRow(g, "", I18n.T("Name of the main person"), null, new TextBox { Text = s.MainName });
                var boxes = new Dictionary<string, TextBox>();
                foreach (var pc in s.People)
                {
                    var c = view.Section(page, pc.Id, pc.Name);
                    var tb = new TextBox { Text = pc.Name, Width = Theme.S(300) };
                    c.Row(I18n.T("Name"), null, tb);
                    boxes[pc.Id] = tb;
                }
                Func<string, Label> title = id => view.LabelOf(id);
                Func<string, string> nameOf = id => id == "" ? I18n.T("Name of the main person") : s.People.First(p => p.Id == id).Name;
                Action<string> expect = w =>
                {
                    foreach (var id in ids)
                    {
                        string tag = FittedTags.Of(id);
                        string want = nameOf(id) + (tag != null ? "  " + tag : "");
                        Ok(title(id).Text == want, w + (id == "" ? "main" : id) + " shows '" + title(id).Text + "'");
                        foreach (var other in ids.Where(o => o != id))
                            Ok(!title(id).Text.Contains("#" + al[other]), w + (id == "" ? "main" : id) + " never shows " + (other == "" ? "main" : other) + "'s ID");
                        if (tag != null) Ok(title(id).Text.Split(new[] { tag }, StringSplitOptions.None).Length == 2, w + "the ID once");
                    }
                };
                expect("QA11 first: ");
                foreach (var pc in s.People) Ok(boxes[pc.Id].Text == pc.Name && !boxes[pc.Id].Text.Contains("#"), "QA11: the editable name of " + pc.Id + " has no ID");

                // a pending edit with the focus in it, then the overlay's IDs change: the list is reordered and Dana is renamed
                // like the other two, so all three now carry IDs
                host.Show();
                var draft = boxes["qa10-c"];
                draft.Text = "Dana (unsaved edit)";
                host.ActiveControl = draft; draft.SelectionStart = 3;
                var cards = page.Controls.OfType<Card>().ToList();
                s.People[2].Name = Qa10Prefix + "Evening!";
                s.People = new List<PersonConfig> { s.People[2], s.People[1], s.People[0] };
                fit(s, new List<string> { "", "qa10-c", "qa10-b", "qa10-a" }, roomPx);
                Ok(FittedTags.Of("qa10-c") == "#" + al["qa10-c"] && FittedTags.Of("qa10-a") == "#" + al["qa10-a"] && FittedTags.Of("qa10-b") == "#" + al["qa10-b"], "QA11 change: each person keeps their own ID after the reorder");
                Application.DoEvents();
                Ok(title("qa10-c").Text.EndsWith("  #" + al["qa10-c"]) && title("qa10-c").Text.StartsWith("Dana"), "QA11 change: Dana's heading gets her own ID at once, beside the name it was built with ('" + title("qa10-c").Text + "')");
                Ok(title("qa10-a").Text == Qa10Prefix + "Morning  #" + al["qa10-a"] && title("qa10-b").Text == Qa10Prefix + "Evening  #" + al["qa10-b"], "QA11 change: no swapped IDs after the reorder");
                Ok(draft.Text == "Dana (unsaved edit)" && draft.SelectionStart == 3 && host.ActiveControl == draft, "QA11 change: the pending edit, caret and focus stay");
                Ok(page.Controls.OfType<Card>().SequenceEqual(cards), "QA11 change: the page is updated in place, not rebuilt");

                // the overlay stops showing the others (one row): every overlay ID goes, nothing stale stays
                OverlayForm.PublishFitted(new List<OverlayForm.NameSlot>(), new Dictionary<string, ShownLabel>());
                Application.DoEvents();
                foreach (var id in new[] { "qa10-a", "qa10-b", "qa10-c" }) Ok(!title(id).Text.Contains("#"), "QA11 cleared: " + id + " has no stale ID ('" + title(id).Text + "')");
                host.Hide();
            }
            // a page that is gone stops listening
            FittedTags.Set("overlay", new Dictionary<string, string> { { "qa10-a", "#" + al["qa10-a"] } });
            Ok(FittedTags.Listeners == 0, "QA11: a closed page no longer listens for ID changes");
            FittedTags.Reset();
            string pages = System.IO.File.ReadAllText(@"src\Pages.cs");
            Ok(pages.Contains("PeopleTagView.For(S)") && pages.Contains("tags.Section(p, pc.Id,") && pages.Contains("tags.MainRow(g, \"\","), "QA11: the People page uses the same view");
        }
    }
}
