using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace GlucoPC.Tests
{
    /// <summary>v2.10.15: QA-08 (GlucoWin's alarm windows stay above its own overlay) and QA-09 (names shortened on the
    /// overlay that end up looking the same get their IDs).</summary>
    static partial class Runner
    {
        /// <summary>A window order in memory: top first; PutAfter moves one window as SetWindowPos does.</summary>
        sealed class Qa08Z : OverlayForm.IWindowOrder
        {
            public List<IntPtr> Z;
            public List<IntPtr> Moved = new List<IntPtr>();
            public IList<IntPtr> TopDown(IList<IntPtr> among) { return Z.Where(among.Contains).ToList(); }
            public void PutAfter(IntPtr w, IntPtr after)
            {
                Moved.Add(w);
                Z.Remove(w);
                if (after == OverlayForm.TopMostSlot) Z.Insert(0, w); else Z.Insert(Z.IndexOf(after) + 1, w);
            }
        }

        /// <summary>QA-08. Would fail if the overlay's topmost refresh (every 10 s, and after it is shown again) put it above an
        /// open alarm window, changed the order of two alarm windows, moved any other window, or failed to return the overlay
        /// to the top once the last alarm closed.</summary>
        static void Test_QA15Overlap_AlarmPriority()
        {
            IntPtr ov = new IntPtr(1), popup = new IntPtr(2), stand = new IntPtr(3), other = new IntPtr(9);
            var cases = new[] {
                new { Name = "alarm window just shown", Z = new[] { popup, ov, other }, Alarms = new[] { popup } },
                new { Name = "stand-in window (the person's line is not on the overlay)", Z = new[] { stand, ov, other }, Alarms = new[] { stand } },
                new { Name = "both, alarm window on top", Z = new[] { popup, stand, ov, other }, Alarms = new[] { popup, stand } },
                new { Name = "both, stand-in on top", Z = new[] { stand, popup, ov, other }, Alarms = new[] { popup, stand } },
                new { Name = "overlay shown again above both", Z = new[] { ov, stand, popup, other }, Alarms = new[] { popup, stand } } };
            foreach (var c in cases)
            {
                var z = new Qa08Z { Z = c.Z.ToList() };
                var alarmOrder = z.Z.Where(c.Alarms.Contains).ToList();
                for (int tick = 0; tick < 3; tick++) // the periodic refresh, several times
                {
                    OverlayForm.Order(z, ov, c.Alarms);
                    int iov = z.Z.IndexOf(ov);
                    Ok(c.Alarms.All(a => z.Z.IndexOf(a) < iov), "QA08 " + c.Name + ", refresh " + (tick + 1) + ": every alarm window stays above the overlay (" + string.Join(",", z.Z) + ")");
                    Ok(z.Z.Where(c.Alarms.Contains).SequenceEqual(alarmOrder), "QA08 " + c.Name + ": the alarm windows keep their order");
                    Ok(iov == c.Alarms.Length, "QA08 " + c.Name + ": the overlay stays right under them, above everything else");
                }
                Ok(z.Moved.All(w => w == ov), "QA08 " + c.Name + ": only the overlay is moved, never an alarm or another window");
            }
            // the last alarm closed: the overlay is the top window again
            var after = new Qa08Z { Z = new List<IntPtr> { other, ov } };
            OverlayForm.Order(after, ov, new IntPtr[0]);
            Ok(after.Z[0] == ov, "QA08: with no alarm open, the overlay goes back to the top");
            OverlayForm.Order(after, ov, new[] { IntPtr.Zero });
            Ok(after.Z[0] == ov, "QA08: a closed window's empty handle counts as no alarm");

            // the app does it this way: the refresh asks Windows, without activating anything, and every alarm window counts
            string ovs = File.ReadAllText(@"src\Overlay.cs");
            int k = ovs.IndexOf("public void KeepOnTop()", StringComparison.Ordinal);
            string keep = k < 0 ? "" : ovs.Substring(k, Math.Min(900, ovs.Length - k));
            Ok(keep.Contains("Order(WindowOrder.Real, Handle, AlarmHandles())") && !keep.Contains("new IntPtr(-1), 0, 0, 0, 0"), "QA08: the topmost refresh goes through Order");
            Ok(ovs.Contains("OfType<AlarmForm>()") && ovs.Contains("f.IsHandleCreated && f.Visible"), "QA08: every shown alarm window counts (no handle created for one not shown)");
            Ok(ovs.Contains("SWP_NOACTIVATE"), "QA08: the overlay is placed without activating anything");
            string mf = File.ReadAllText(@"src\MainForm.cs");
            Ok(mf.Contains("if (!overlay.Visible) { overlay.Show(); overlay.KeepOnTop(); }") && mf.Contains("if (S.OvEnabled) { overlay.Show(); overlay.KeepOnTop(); overlay.Render(); }"),
                "QA08: shown again, the overlay is ordered under any open alarm at once");
        }

        /// <summary>QA-09. Would fail if two readable, different names shortened on the overlay could end up looking the same,
        /// if the IDs added then were cut, not each person's own, changed with the row order, or made a third, clear name
        /// change; if an existing ID changed; or if a person's own "#.." text could pass for another's ID.</summary>
        static void Test_QA15Overlap_FittedNames()
        {
            const string prefix = "Alexandra Catherine Wellington-Smythe of the Northern Clinic ";
            var s = new AppSettings { SaveHook = () => { } }; s.EnsureDefaults();
            s.MultiEnabled = true; s.MainName = "Main";
            s.People = new List<PersonConfig> {
                new PersonConfig { Id = "qa09-a", Name = prefix + "Morning", Source = "demo", Enabled = true },
                new PersonConfig { Id = "qa09-b", Name = prefix + "Evening", Source = "demo", Enabled = true },
                new PersonConfig { Id = "qa09-c", Name = "Ben", Source = "demo", Enabled = true },
                new PersonConfig { Id = "qa09-d", Name = "Dana", Source = "demo", Enabled = true } };
            var al = PeopleNames.Aliases(s);
            var fam = new FontFamily("Segoe UI");
            Func<string, string> look = t => LabelLooks.PathLook(t, fam, (int)FontStyle.Bold, 15f);
            Func<string, int> measure = t => (int)Math.Ceiling(OverlayForm.NameWidth(t, "Segoe UI", true, 15f));
            var ids = new List<string> { "", "qa09-a", "qa09-b", "qa09-c", "qa09-d" };
            var parts = PeopleNames.ShownParts(s, ids, look);
            Ok(parts["qa09-a"].Tag == null && parts["qa09-b"].Tag == null, "QA09: the two full names differ, so neither has an ID to begin with");

            int room = measure(prefix) / 2;
            string ia = OverlayForm.FitRowName(parts["qa09-a"], measure, room), ib = OverlayForm.FitRowName(parts["qa09-b"], measure, room);
            Ok(ia == ib && ia.EndsWith("\u2026"), "QA09: shortened one by one, the two names come out the same (" + ia + ")");

            Func<IEnumerable<string>, Dictionary<string, string>> fit = order =>
            {
                var slots = order.Select(id => new OverlayForm.NameSlot { Id = id, Label = parts[id], Room = id == "qa09-a" || id == "qa09-b" ? room : 5000 }).ToList();
                OverlayForm.FitGroup(slots, measure, look, id => al[id]);
                return slots.ToDictionary(x => x.Id, x => x.Shown);
            };
            var r1 = fit(ids);
            string fa = r1["qa09-a"], fb = r1["qa09-b"];
            Ok(fa.EndsWith(" #" + al["qa09-a"]) && fb.EndsWith(" #" + al["qa09-b"]), "QA09: each gets its own whole ID (" + fa + " | " + fb + ")");
            Ok(look(fa) != look(fb), "QA09: the two rows now look different");
            Ok(measure(fa) <= room && measure(fb) <= room, "QA09: both still fit their room (" + measure(fa) + ", " + measure(fb) + " of " + room + " px)");
            Ok(r1["qa09-c"] == "Ben" && r1["qa09-d"] == "Dana" && r1[""] == parts[""].Full, "QA09: the clear names stay as they were");
            var r2 = fit(new[] { "qa09-d", "qa09-b", "", "qa09-c", "qa09-a" });
            Ok(ids.All(id => r1[id] == r2[id]), "QA09: the same labels whatever the row order (each ID follows its person)");

            // a person whose own name reads exactly like another's fitted label: told apart again, never taken as that ID
            s.People[3].Name = fa;
            parts = PeopleNames.ShownParts(s, ids, look);
            var r3 = fit(ids);
            Ok(parts["qa09-d"].Tag == null || parts["qa09-d"].Tag == "#" + al["qa09-d"], "QA09: a person's own '#..' text is never read as an ID");
            Ok(r3["qa09-d"] != r3["qa09-a"] && look(r3["qa09-d"]) != look(r3["qa09-a"]) && r3["qa09-d"].EndsWith("#" + al["qa09-d"]),
                "QA09: a name that reads like another's label gets its own ID too (" + r3["qa09-d"] + " | " + r3["qa09-a"] + ")");
            s.People[3].Name = "Dana";

            // an ID already shown is kept as it is
            var tagged = new OverlayForm.NameSlot { Id = "qa09-a", Label = new ShownLabel(prefix + "Morning", "#" + al["qa09-a"]), Room = room };
            var plain = new OverlayForm.NameSlot { Id = "qa09-b", Label = new ShownLabel(prefix + "Evening", null), Room = room };
            OverlayForm.FitGroup(new List<OverlayForm.NameSlot> { tagged, plain }, measure, look, id => al[id]);
            Ok(tagged.Label.Tag == "#" + al["qa09-a"] && tagged.Shown.EndsWith(" #" + al["qa09-a"]) && look(tagged.Shown) != look(plain.Shown),
                "QA09: an existing ID stays as it is and the two rows differ (" + tagged.Shown + " | " + plain.Shown + ")");

            // so narrow that only the IDs fit
            int narrow = measure("#WW") + 2;
            var na = new OverlayForm.NameSlot { Id = "qa09-a", Label = parts["qa09-a"], Room = narrow };
            var nb = new OverlayForm.NameSlot { Id = "qa09-b", Label = parts["qa09-b"], Room = narrow };
            OverlayForm.FitGroup(new List<OverlayForm.NameSlot> { na, nb }, measure, look, id => al[id]);
            Ok(na.Shown == "#" + al["qa09-a"] && nb.Shown == "#" + al["qa09-b"], "QA09: with room for an ID only, each row shows its own whole ID (" + na.Shown + " | " + nb.Shown + ")");

            string ovs = File.ReadAllText(@"src\Overlay.cs");
            Ok(ovs.Contains("FitGroup(slots,") && !ovs.Contains("FitNameEl(row1, mn,") && !ovs.Contains("FitNameEl(row, nameEl,"), "QA09: the overlay fits all its rows' names together");
        }
    }
}
