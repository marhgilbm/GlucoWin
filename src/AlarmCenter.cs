using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC
{
    /// <summary>MP-02: an alarm that fired and is still being shown. It belongs to a person by ID, never by name.</summary>
    class AlarmEntry
    {
        /// <summary>"" = the main person, else the followed person's ID.</summary>
        public string Owner;
        /// <summary>The name shown with the alarm, or null (the main person when no one else is followed).</summary>
        public string Name;
        public string Type;
        public Reading Reading;
        /// <summary>The alarm manager that raised it: a person's runner rebuilt has a new one, so an old alarm can't linger.</summary>
        public AlarmManager Mgr;
        /// <summary>"visual", "sound" or "both" (MainForm.AlarmMode).</summary>
        public string Mode;
        /// <summary>The Test button: shown like an alarm, kept only while the main person's condition says so.</summary>
        public bool Test;
        internal long Seq;
    }

    /// <summary>ALM-01/04: what the overlay shows of the alarms in progress, taken from the alarms themselves (never guessed
    /// from a current reading). Only alarms the overlay shows count: not sound-only ones, and not those of people whose line
    /// is hidden.</summary>
    class OverlayAlarms
    {
        /// <summary>The alarm the shared indication shows (flash, animation, background): the first in AlarmTypes.VisualOrder,
        /// then by owner ID. Null: none.</summary>
        public string Type;
        public string Owner;
        /// <summary>Each person's own alarm for their line's marker, chosen the same way ("" = the main person).</summary>
        public readonly Dictionary<string, string> ByOwner = new Dictionary<string, string>(StringComparer.Ordinal);

        public static readonly OverlayAlarms None = new OverlayAlarms();

        /// <summary>The overlay's view of these alarms (the ones it shows).</summary>
        public static OverlayAlarms From(IEnumerable<AlarmEntry> shown)
        {
            var o = new OverlayAlarms();
            foreach (var e in shown.OrderBy(x => AlarmTypes.VisualRank(x.Type)).ThenBy(x => x.Owner ?? "", StringComparer.Ordinal))
            {
                string owner = e.Owner ?? "";
                if (o.Type == null) { o.Type = e.Type; o.Owner = owner; }
                if (!o.ByOwner.ContainsKey(owner)) o.ByOwner[owner] = e.Type;
            }
            return o;
        }

        /// <summary>Changes with any type or owner (for redrawing only when something changed).</summary>
        public string Key { get { return (Type ?? "") + "@" + (Owner ?? "") + "|" + string.Join(",", ByOwner.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + "=" + k.Value)); } }
    }

    /// <summary>MP-02 and MP-03: every alarm in progress, for every person, until its condition clears, the user dismisses it,
    /// it is snoozed, its type or alarms are turned off, or its person is no longer followed. Only a newly fired alarm sounds
    /// (and is notified, by MainForm); when the alarm on screen goes away, the next one still in progress is shown at once,
    /// silently. The overlay marks the people whose line it shows; an alarm of someone not on the overlay gets a window naming
    /// them, so the main person's value is never the only sign of someone else's alarm.</summary>
    class AlarmCenter
    {
        readonly AppSettings S;
        readonly List<AlarmEntry> list = new List<AlarmEntry>();
        long seq;

        /// <summary>Whether the overlay is on screen and shows this person's line ("" = the main person).</summary>
        public Func<string, bool> RowShown = o => false;
        /// <summary>Whether the alarm's person is still followed with alarms on, and its manager is that person's live one.</summary>
        public Func<AlarmEntry, bool> Current = e => true;
        /// <summary>The overlay's alarm state: flash, animation, and whose lines to mark.</summary>
        public Action<bool, bool, IList<string>> SetOverlay = (f, x, o) => { };
        /// <summary>ALM-01/04: the alarms the overlay shows, by type, as of the last SetOverlay call.</summary>
        public OverlayAlarms OverlayState = OverlayAlarms.None;
        /// <summary>Makes (does not show) the alarm window for an alarm: (alarm, other alarms in progress, with sound).</summary>
        public Func<AlarmEntry, string, bool, Form> MakePopup;
        /// <summary>Makes the window standing in for the overlay's animation (a visual-only alarm not on the overlay).</summary>
        public Func<AlarmEntry, string, Form> MakeWindow;
        public Action<Form> Show = f => f.Show();
        /// <summary>A sound-only alarm (no window): calls done when its sound time is over.</summary>
        public Action<Form, Action> StartSilent = (f, done) => { var a = f as AlarmForm; if (a != null) a.StartSilent(done); };
        /// <summary>Updates the "also" line of an open window.</summary>
        public Action<Form, string> UpdateOthers = (f, t) => { var a = f as AlarmForm; if (a != null) a.SetOthers(t); };
        public Action<AlarmConfig> PlaySound = c => AlarmSound.Play(c);
        public Action StopSound = () => AlarmSound.Stop();
        /// <summary>MP-02/MP-07: a followed person's current label by ID (null = keep the name the alarm had): an alarm in
        /// progress follows renames and reorders.</summary>
        public Func<string, string> NameOf = o => null;
        /// <summary>MP-07 follow-up: the main person's label when others are followed (null = one person).</summary>
        public Func<string> MainLabel = () => null;
        /// <summary>The tray notification of a newly fired alarm.</summary>
        public Action<AlarmEntry> Balloon = e => { };

        Form popup;
        AlarmEntry popupEntry;
        bool popupSounding;
        readonly VisualAlarmFallback fallback;
        AlarmEntry windowEntry;

        public AlarmCenter(AppSettings s)
        {
            S = s;
            fallback = new VisualAlarmFallback(
                () => windowEntry == null || RowShown(windowEntry.Owner),
                (t, r, n) => MakeWindow(windowEntry, Others(windowEntry)),
                f => Show(f),
                () => { var e = windowEntry; windowEntry = null; if (e != null) Ack(e); });
        }

        /// <summary>The alarms in progress, newest first.</summary>
        public List<AlarmEntry> Pending { get { return list.OrderByDescending(e => e.Seq).ToList(); } }
        /// <summary>The alarm window open now, or null.</summary>
        public Form PopupForm { get { return popup; } }
        /// <summary>The stand-in window open now, or null.</summary>
        public Form WindowForm { get { return fallback.Window; } }

        /// <summary>An alarm fired for owner. A person has one alarm at a time: a newer one replaces their earlier one.</summary>
        public AlarmEntry Fire(string owner, string name, string type, Reading r, AlarmManager mgr, bool test)
        {
            owner = owner ?? "";
            var cfg = S.Alarm(type);
            var e = new AlarmEntry { Owner = owner, Name = name, Type = type, Reading = r, Mgr = mgr, Mode = MainForm.AlarmMode(S, cfg), Test = test, Seq = ++seq };
            // one entry per person and type (review R3): a newer alarm of another type never hides one still on, and the Test
            // button never replaces a real alarm
            list.RemoveAll(x => x.Owner == owner && x.Type == type && x.Test == test);
            list.Add(e);
            if (e.Mode != "visual")
            {
                OpenPopup(e, true);
                Balloon(e);
            }
            Present();
            return e;
        }

        /// <summary>MP-02: a person's runner was replaced for the same patient: their alarms in progress now belong to the new
        /// alarm manager (same entry, same window, no new sound).</summary>
        public void Retarget(AlarmManager from, AlarmManager to)
        {
            if (from == null || to == null) return;
            foreach (var e in list) if (ReferenceEquals(e.Mgr, from)) e.Mgr = to;
        }

        /// <summary>The user dismissed this alarm (its window closed, or its sound time ended): it is over, the rest stay.</summary>
        public void Ack(AlarmEntry e)
        {
            list.Remove(e);
            if (popupEntry == e) ClosePopup();
            if (windowEntry == e) { windowEntry = null; fallback.End(); }
            Present();
        }

        /// <summary>Ends the alarms whose condition is over (or snoozed, turned off, or whose person is gone) and shows the rest.
        /// all: also the alarm whose window is open (snoozing); otherwise that window stays until the user closes it.</summary>
        public void Reconcile(bool all)
        {
            long now = Gl.Now();
            foreach (var e in list.ToList())
            {
                bool current = Current(e);
                if (current && StillOn(e, now)) continue;
                if (e == popupEntry && current && !all) continue;
                list.Remove(e);
                if (e == popupEntry) ClosePopup();
            }
            Present();
        }

        bool StillOn(AlarmEntry e, long now)
        {
            if (e.Mgr == null || !e.Mgr.Active.Contains(e.Type)) return false;
            if (e.Test) return true;
            if (!S.AlarmsEnabled || !S.Alarm(e.Type).Enabled) return false;
            bool force = e.Type == AlarmTypes.VeryLow && S.ForceVeryLow;
            if (!force && now < e.Mgr.SnoozeUntil) return false;
            if (!force && e.Mgr.Inactive(DateTime.Now)) return false;
            return true;
        }

        /// <summary>Shows what is in progress: the overlay marks, the alarm window and the stand-in window. Call it again when the
        /// overlay or its settings change during an alarm.</summary>
        public void Present()
        {
            if (Closing) return; // the app is closing: nothing is shown again (review R4)
            foreach (var e in list)
                if (!string.IsNullOrEmpty(e.Owner)) { var n = NameOf(e.Owner); if (!string.IsNullOrEmpty(n) && n != e.Name) { e.Name = n; Renamed(e); } }
            if (popupEntry != null && !list.Contains(popupEntry)) ClosePopup();
            var pending = Pending;
            var fx = pending.Where(e => e.Mode != "sound" && RowShown(e.Owner)).ToList();
            bool flash = fx.Any(e => S.OvFlash || e.Mode == "visual");
            var owners = fx.Select(e => e.Owner).Distinct().OrderBy(o => o, StringComparer.Ordinal).ToList();
            var state = OverlayAlarms.From(fx);
            // with the types too (ALM-01): a person whose alarm changes type is redrawn in the new colour
            string ov = (flash ? "1" : "0") + (fx.Count > 0 ? "1" : "0") + "|" + string.Join("\n", owners) + "|" + state.Key;
            // only when it changes (review R4): a running overlay preview isn't cut short by every check
            if (ov != lastOverlay) { lastOverlay = ov; OverlayState = state; SetOverlay(flash, fx.Count > 0, owners); }

            if (popup == null)
            {
                // the newest alarm with a window that was replaced, not dismissed, comes back: without sound
                var next = pending.FirstOrDefault(e => e.Mode != "visual" && S.Alarm(e.Type).Popup);
                if (next != null) OpenPopup(next, false);
            }
            else UpdateOthers(popup, Others(popupEntry));

            var cand = pending.FirstOrDefault(e => e.Mode == "visual" && !RowShown(e.Owner));
            if (cand == null) { if (windowEntry != null) { windowEntry = null; fallback.End(); } }
            else if (cand != windowEntry || !fallback.WindowOpen) { windowEntry = cand; fallback.Start(cand.Type, cand.Reading, cand.Name); }
            else UpdateOthers(fallback.Window, Others(cand));

            if (pending.Count == 0) StopSound();
        }

        string lastOverlay = "00|";

        /// <summary>An alarm's person was renamed: its open window shows the new name.</summary>
        void Renamed(AlarmEntry e)
        {
            if (e == popupEntry && popup != null) RenameForm(popup, e);
            if (e == windowEntry && fallback.Window != null) RenameForm(fallback.Window, e);
        }
        /// <summary>Puts an alarm's (new) name on its open window.</summary>
        public Action<Form, AlarmEntry> RenameForm = (f, e) => { var a = f as AlarmForm; if (a != null) a.SetName(e.Name); };

        /// <summary>The app is closing (review R4): alarms closed now are not shown again.</summary>
        public bool Closing;

        void OpenPopup(AlarmEntry e, bool sound)
        {
            ClosePopup();
            var cfg = S.Alarm(e.Type);
            if (sound) PlaySound(cfg);
            var f = MakePopup(e, Others(e), sound);
            popup = f; popupEntry = e; popupSounding = sound;
            f.FormClosed += delegate
            {
                if (popup != f) return; // closed by code (replaced), or late
                popup = null; popupEntry = null; popupSounding = false;
                StopSound();
                Ack(e);
            };
            if (cfg.Popup) Show(f);
            else StartSilent(f, () =>
            {
                if (popup == f) { popup = null; popupEntry = null; popupSounding = false; }
                Ack(e); // only this alarm: a late end of an earlier one finds it already gone
            });
        }

        void ClosePopup()
        {
            var f = popup; var e = popupEntry;
            popup = null; popupEntry = null;
            if (f == null) return;
            if (popupSounding) StopSound();
            popupSounding = false;
            // a sound-only alarm (no window) that was replaced has had its sound: it is over
            if (e != null && !S.Alarm(e.Type).Popup) list.Remove(e);
            if (!f.IsDisposed) { f.Close(); if (!f.IsDisposed && !f.Visible) f.Dispose(); }
        }

        /// <summary>The other alarms in progress, for the "also" line of a window.</summary>
        string Others(AlarmEntry e)
        {
            if (e == null) return "";
            string main = MainLabel() ?? (!string.IsNullOrEmpty(S.MainName) ? S.MainName : I18n.T("Main person"));
            var o = Pending.Where(x => x != e).Select(x => (x.Name ?? main) + " · " + AlarmTypes.Name(x.Type)
                + (x.Type == AlarmTypes.Obsolete || x.Reading == null ? "" : " · " + Gl.Fmt(x.Reading.Mgdl, S.UseMmol) + " " + Gl.Unit(S.UseMmol))).ToList();
            return o.Count == 0 ? "" : I18n.T("Also: {0}", string.Join("; ", o));
        }
    }
}
