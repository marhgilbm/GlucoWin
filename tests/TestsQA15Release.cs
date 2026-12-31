using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    /// <summary>v2.10.15 release: the "Also:" part of an alarm window with several long-named alarms, and the overlay's IDs
    /// when it goes back to one row.</summary>
    static partial class Runner
    {
        static readonly string[] Qa10aWords = { "Morning", "Evening", "Night", "Dawn", "Noon", "Dusk" };

        /// <summary>Six people with the same long name start, each Low at once through the real alarm centre (visual alarms, no
        /// overlay row), so the stand-in window gets the centre's own "Also:" text.</summary>
        static Tuple<AppSettings, AlarmEntry, string> Qa10aAlarms()
        {
            var s = Qa10Settings();
            s.People = Qa10aWords.Select((w, i) => new PersonConfig { Id = "qa10a-" + i, Name = Qa10Prefix + w, Source = "demo", Enabled = true }).ToList();
            s.AlarmsEnabled = true; s.InactiveEnabled = false; s.AlarmSilent = true;
            foreach (var t in new[] { AlarmTypes.Low, AlarmTypes.High, AlarmTypes.VeryLow, AlarmTypes.VeryHigh }) { s.Alarm(t).Mode = "visual"; s.Alarm(t).Popup = true; }
            var labels = PeopleNames.Labels(s);
            AlarmEntry shown = null; string others = null;
            var c = new AlarmCenter(s)
            {
                RowShown = o => false, Current = e => true, SetOverlay = (f, x, o) => { },
                MakePopup = (e, o, snd) => new Form(),
                MakeWindow = (e, o) => { shown = e; others = o; return new Form(); },
                Show = f => { }, StartSilent = (f, done) => { }, PlaySound = x => { }, StopSound = () => { }, Balloon = e => { },
                UpdateOthers = (f, t) => { others = t; },
            };
            foreach (var p in s.People)
            {
                var m = new AlarmManager(s); string id = p.Id;
                m.Fired += (t, r) => c.Fire(id, labels[id], t, r, m, false);
                m.Check(MpR(60)); c.Reconcile(false);
            }
            return Tuple.Create(s, shown, others);
        }

        /// <summary>QA-10A. Would fail if several long-named alarms at once pushed the alarm window out of the work area or a
        /// button out of the window, if the "Also:" part took more than the space left (instead of scrolling), lost an alarm,
        /// a person's distinguishing end or a generated ID, or were not readable whole by a screen reader.</summary>
        static void Test_QA15Release_AlarmAdditionalOwnersFit()
        {
            FittedTags.Reset();
            var x = Qa10aAlarms();
            var s = x.Item1; var e = x.Item2; string others = x.Item3;
            Ok(e != null && others != null, "QA10A: the alarm centre opened one window for the first alarm with the others listed");
            if (e == null || others == null) return;
            var labels = PeopleNames.Labels(s);
            var rest = s.People.Where(p => p.Id != e.Owner).ToList();
            Ok(rest.All(p => others.Contains(labels[p.Id])), "QA10A: the centre's text names every other alarm in full");
            var al = PeopleNames.Aliases(s);
            var ids = new List<string> { "" }; ids.AddRange(s.People.Select(p => p.Id));
            var parts = PeopleNames.ShownParts(s, ids, Theme.Base);
            string note = I18n.T("This window appears because the overlay doesn't show this person and this alarm is only shown as an animation.");
            // a generated ID in another alarm's label stays whole in the compact line
            string tagged = others.Replace(labels[rest[0].Id], labels[rest[0].Id] + " #" + al[rest[0].Id]);
            foreach (var area in new[] { new Rectangle(0, 0, 1518, 754), new Rectangle(0, 0, 1518, 430) })
                using (var f = new AlarmForm(s, m => { }, e.Type, e.Reading, s.Alarm(e.Type), e.Name, note, tagged))
                {
                    string w = "QA10A " + area.Height + ": ";
                    f.AreaOverride = area;
                    f.SetOwner(parts[e.Owner], e.Owner, parts.ToList(), id => al[id]);
                    f.FitToArea();
                    Ok(area.Contains(f.Bounds), w + "the window " + f.Bounds + " is inside the work area");
                    var client = new Rectangle(Point.Empty, f.ClientSize);
                    var top = Qa10Parts(f).Where(p => !(p.Item1.Parent is Panel && p.Item1.Parent.Name == "othersBox")).ToList();
                    var box = f.Controls.Find("othersBox", true).FirstOrDefault() as Panel;
                    var lbl = f.Controls.Find("others", true).FirstOrDefault() as Label;
                    Ok(box != null && lbl != null && Qa10Shown(box), w + "the other alarms are shown in their own part");
                    if (box == null || lbl == null) continue;
                    var br = new Rectangle(box.Left + box.Parent.Left, box.Top + box.Parent.Top, box.Width, box.Height);
                    Ok(client.Contains(br), w + "the other-alarms part " + br + " is inside the window");
                    foreach (var p in top)
                    {
                        Ok(client.Contains(p.Item2), w + p.Item1.GetType().Name + " '" + p.Item1.Text.Replace("\n", " | ") + "' is inside the window");
                        Ok(!p.Item2.IntersectsWith(br) || p.Item1 == box, w + "'" + p.Item1.Text.Replace("\n", " | ") + "' is not covered by the other alarms");
                    }
                    foreach (var b in new[] { I18n.T("Stop"), I18n.T("Snooze 30 min"), "1 h", "2 h" })
                    {
                        var bt = top.FirstOrDefault(p => p.Item1 is FlatBtn && p.Item1.Text == b);
                        Ok(bt != null && client.Contains(bt.Item2) && bt.Item2.Width >= bt.Item1.GetPreferredSize(Size.Empty).Width, w + "the " + b + " button is whole in the window");
                    }
                    Ok(f.WhoLabel.Text.Replace("\n", " ").TrimEnd().EndsWith(Qa10aWords[s.People.FindIndex(p => p.Id == e.Owner)]), w + "the owner keeps their own ending ('" + f.WhoLabel.Text.Replace("\n", " | ") + "')");
                    var lines = lbl.Text.Split('\n');
                    foreach (var p in rest)
                    {
                        string word = Qa10aWords[s.People.IndexOf(p)];
                        Ok(lines.Count(l => l.Contains(word + " \u00B7 ") || l.Contains(word + " #")) == 1, w + "one compact line for " + word);
                    }
                    Ok(lines.Any(l => l.Contains(" #" + al[rest[0].Id] + " \u00B7 ")), w + "the generated ID stays whole in its line");
                    Ok(lines.All(l => TextRenderer.MeasureText(l, lbl.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width <= lbl.MaximumSize.Width), w + "each line fits the width");
                    Ok(lbl.AccessibilityObject.Name == tagged && box.AccessibleName == tagged, w + "a screen reader gets every other alarm in full");
                    Ok(string.IsNullOrEmpty(f.WhoTip.GetToolTip(lbl)) && string.IsNullOrEmpty(f.WhoTip.GetToolTip(box)), w + "no hover tip with every name (it would cover the window and its buttons)");
                    bool clipped = lbl.PreferredSize.Height > box.ClientSize.Height;
                    if (area.Height < 500) Ok(clipped && box.AutoScroll && box.VerticalScroll.Maximum >= lbl.PreferredSize.Height - 1, w + "the other alarms scroll inside the space left (" + box.ClientSize.Height + " of " + lbl.PreferredSize.Height + ")");
                    else Ok(!clipped, w + "with room, the other alarms are shown whole without scrolling");
                }
            // two others alike at both ends shorten to the same line: those keep their whole names, so they stay told apart
            string mid = Qa10Prefix + "Morning group, " + Qa10Prefix + "end", mid2 = Qa10Prefix + "Evening group, " + Qa10Prefix + "end";
            string alike = I18n.T("Also: {0}", mid + " \u00B7 Low \u00B7 60 mg/dL; " + mid2 + " \u00B7 Low \u00B7 60 mg/dL");
            Func<string, int> m2 = t => TextRenderer.MeasureText(t, Theme.Base, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
            var al2 = AlarmForm.CompactOthers(alike, m2, Theme.S(420)).Split('\n');
            Ok(al2.Length == 3 && al2[1] != al2[2] && al2[1].StartsWith(mid) && al2[2].StartsWith(mid2), "QA10A: two others alike at both ends keep their whole names (told apart)");
            string one = I18n.T("Also: {0}", mid2 + " \u00B7 Low \u00B7 60 mg/dL");
            var al3 = AlarmForm.CompactOthers(one, m2, Theme.S(420), new[] { mid }).Split('\n');
            Ok(al3.Length == 2 && al3[1].StartsWith(mid2), "QA10A: another alarm alike at both ends with the window's owner keeps its whole name");
            Ok(AlarmForm.CompactOthers(one, m2, Theme.S(420)).Split('\n')[1].Length < mid2.Length, "QA10A: on its own it is shortened");
            FittedTags.Reset();
        }

        /// <summary>QA-11A. Would fail if turning "Show everyone in the overlay" off (the overlay still shown, with one row)
        /// left the overlay's IDs on the People page, if that also took away an ID an open alarm window still shows, if the
        /// page were rebuilt or lost an edit or the focus, or if turning it back on didn't bring the same IDs back.</summary>
        static void Test_QA15Release_OverlayTagsClearedOnSingleRow()
        {
            FittedTags.Reset();
            var s = Qa10Settings();
            // alike at both ends: shortened, both the overlay and an alarm window need the IDs
            s.People[0].Name = Qa10Prefix + "Morning group, " + Qa10Prefix + "end";
            s.People[1].Name = Qa10Prefix + "Evening group, " + Qa10Prefix + "end";
            s.MultiOverlay = true;
            var al = PeopleNames.Aliases(s);
            Func<string, int> measure = t => (int)Math.Ceiling(OverlayForm.NameWidth(t, "Segoe UI", true, 15f));
            Func<string, string> look = t => LabelLooks.PathLook(t, LabelLooks.Family("Segoe UI"), (int)FontStyle.Bold, 15f);
            int room = (int)Math.Ceiling(OverlayForm.NameWidth(Qa10Prefix, "Segoe UI", true, 15f)) / 2;
            // the overlay's own steps for one frame: who has a row, then the names fitted and their IDs listed
            Action frame = () =>
            {
                var shownIds = OverlayForm.ShownPeople(s, s.People.Select(p => p.Id));
                var parts = PeopleNames.ShownParts(s, new[] { "" }.Concat(shownIds).ToList(), look);
                OverlayForm.FitPeopleNames(s, shownIds, parts, id => room, measure, look);
            };
            frame();
            string ta = "#" + al["qa10-a"], tb = "#" + al["qa10-b"];
            Ok(FittedTags.Of("qa10-a") == ta && FittedTags.Of("qa10-b") == tb, "QA11A: with everyone on the overlay, both IDs are listed");

            using (var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-32000, -32000), Size = new Size(900, 700) })
            using (var page = new Page("People", null))
            {
                page.Width = Theme.S(700);
                host.Controls.Add(page);
                var view = PeopleTagView.For(s);
                var boxes = new Dictionary<string, TextBox>();
                foreach (var pc in s.People)
                {
                    var c = view.Section(page, pc.Id, pc.Name);
                    var tbx = new TextBox { Text = pc.Name, Width = Theme.S(300) };
                    c.Row(I18n.T("Name"), null, tbx);
                    boxes[pc.Id] = tbx;
                }
                Func<string, string> head = id => view.LabelOf(id).Text;
                Ok(head("qa10-a").EndsWith("  " + ta) && head("qa10-b").EndsWith("  " + tb), "QA11A: People shows both overlay IDs");
                host.Show();
                var draft = boxes["qa10-b"]; draft.Text = "Unsaved edit"; host.ActiveControl = draft; draft.SelectionStart = 4;
                var cards = page.Controls.OfType<Card>().ToList();

                var parts = PeopleNames.ShownParts(s, new List<string> { "", "qa10-a", "qa10-b", "qa10-c" }, Theme.Base);
                using (var f = new AlarmForm(s, m => { }, AlarmTypes.Low, new Reading { Time = Gl.Now(), Mgdl = 60 }, s.Alarm(AlarmTypes.Low), parts["qa10-a"].Full, null))
                {
                    f.AreaOverride = new Rectangle(0, 0, 1518, 754);
                    f.SetOwner(parts["qa10-a"], "qa10-a", parts.ToList(), id => al[id]);
                    f.FitToArea();
                    Ok(f.WhoLabel.Text.EndsWith(" " + ta), "QA11A: the open alarm window shows Anna's ID");

                    // "Show everyone in the overlay" off: the overlay keeps one row
                    s.MultiOverlay = false;
                    frame();
                    Application.DoEvents();
                    Ok(OverlayForm.ShownPeople(s, s.People.Select(p => p.Id)).Count == 0, "QA11A: one row: nobody else is drawn");
                    Ok(FittedTags.Of("qa10-b") == null, "QA11A: the overlay's ID for Ben is gone");
                    Ok(FittedTags.Of("qa10-a") == ta, "QA11A: Anna's ID stays while her alarm window shows it");
                    Ok(!head("qa10-b").Contains("#") && head("qa10-a").EndsWith("  " + ta), "QA11A: People follows at once ('" + head("qa10-a").Substring(head("qa10-a").Length - 6) + "', Ben without ID)");
                    Ok(draft.Text == "Unsaved edit" && draft.SelectionStart == 4 && host.ActiveControl == draft && page.Controls.OfType<Card>().SequenceEqual(cards), "QA11A: no rebuild; the edit, caret and focus stay");
                }
                Application.DoEvents();
                Ok(FittedTags.Of("qa10-a") == null && !head("qa10-a").Contains("#"), "QA11A: the alarm window closed: Anna's ID goes too");

                // back on: the same IDs return
                s.MultiOverlay = true;
                frame();
                Application.DoEvents();
                Ok(FittedTags.Of("qa10-a") == ta && FittedTags.Of("qa10-b") == tb && head("qa10-a").EndsWith("  " + ta) && head("qa10-b").EndsWith("  " + tb), "QA11A: turned back on, both IDs return on People");
                Ok(FittedTags.Of("qa10-c") == null && !head("qa10-c").Contains("#"), "QA11A: Dana never gets one");
                host.Hide();
            }
            FittedTags.Reset();
            string ov = System.IO.File.ReadAllText(@"src\Overlay.cs");
            Ok(ov.Contains("ShownPeople(S, main.People.Select(") && ov.Contains("else LastNames = FitPeopleNames(S, new List<string>(),"), "QA11A: the overlay's frame uses these same steps, also for one row");
        }
    }
}
