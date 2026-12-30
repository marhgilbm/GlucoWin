using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace GlucoPC
{
    /// <summary>Settings pages shown inside the main window. Every change is saved immediately.</summary>
    class Pages
    {
        const string DonateEmail = "marhgilca@macuha.com"; // PayPal account that receives donations
        const string DonateUrl = "https://www.paypal.com/paypalme/marhgilca"; // its PayPal.Me page: the donor types the amount
        readonly MainForm m;
        AppSettings S { get { return m.S; } }
        public bool SourceDirty;
        public Label SourceStatus;

        public Pages(MainForm main) { m = main; }

        void Changed() { m.SettingsChanged(false); }

        // ---------- drafts (GW-15) ----------
        // The Data source and People pages edit copies. The committed settings, the running connections and the histories
        // do not change until the user applies ("Save and connect"); closing the window, leaving the page, an import or
        // a crash never applies a draft. Unrelated settings saved meanwhile write only the committed connection.

        PersonConfig srcDraft;
        /// <summary>The Data source page's draft of the main person's connection.</summary>
        PersonConfig D { get { if (srcDraft == null) srcDraft = SourceIdentity.MainOf(S); return srcDraft; } }
        /// <summary>The draft as settings, for "Search" (patients): its session changes are thrown away.</summary>
        AppSettings DraftSettings() { var t = new AppSettings(); D.ApplyTo(t); t.SaveHook = () => { }; return t; }

        void SrcChanged() { SourceDirty = true; med.Edited(); UpdateSourceStatus(); }

        /// <summary>Unapplied changes on the Data source or People pages.</summary>
        public bool HasDrafts { get { return SourceDirty || peopleDirty; } }

        /// <summary>Forgets every draft (on exit or before an import): the committed settings stay exactly as they are.</summary>
        public void DiscardDrafts()
        {
            srcDraft = null; SourceDirty = false;
            peopleDraft = null; peopleDirty = false;
            med.Reset();
        }

        /// <summary>Leaving the Data source page: apply, discard or keep editing. false = stay.</summary>
        public bool LeaveSource()
        {
            if (!SourceDirty) return true;
            if (med.Busy) return false; // MP-04: a Medtrum check is still running for this save
            var ans = MessageBox.Show(m, I18n.T("You have unapplied changes in Data source.\n\nYes: apply them now.\nNo: discard them (the current connection stays in use).\nCancel: keep editing."),
                "GlucoWin", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button3);
            if (ans == DialogResult.Cancel) return false;
            if (ans == DialogResult.Yes) return ApplySource();
            srcDraft = null; SourceDirty = false; med.Edited();
            m.RebuildPages();
            return true;
        }

        /// <summary>Leaving the People page: apply, discard or keep editing. false = stay.</summary>
        public bool LeavePeople()
        {
            if (!peopleDirty) return true;
            if (med.Busy) return false; // MP-04
            var ans = MessageBox.Show(m, I18n.T("You have unapplied changes in People.\n\nYes: apply them now.\nNo: discard them (the current connections stay in use).\nCancel: keep editing."),
                "GlucoWin", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button3);
            if (ans == DialogResult.Cancel) return false;
            if (ans == DialogResult.Yes) return ApplyPeople();
            peopleDraft = null; peopleDirty = false; med.Edited();
            m.RebuildPages();
            return true;
        }

        /// <summary>Closing the window with unapplied changes (GW-15). false = keep the window open.</summary>
        public bool LeaveDrafts() { return LeaveSource() && LeavePeople(); }

        /// <summary>Applies the Data source page's draft (GW-15). When the person followed may have changed (another
        /// service, account, server, address or patient) and readings are kept for the current connection, the user
        /// chooses what happens to them, with a separate history as the default. false = nothing was applied.</summary>
        public bool ApplySource()
        {
            if (!SourceDirty || srcDraft == null) { SourceDirty = false; return true; }
            if (med.Busy) return false; // MP-04: never saved around a Medtrum check still running (it resumes this save once)
            var change = SourceIdentity.Compare(SourceIdentity.MainOf(S), srcDraft);
            // "none" follows no one: nothing will be written, the history stays bound as it is
            if (change == SourceChange.Identity && (srcDraft.Source ?? "") == "") change = SourceChange.Options;
            if (change == SourceChange.None) { srcDraft = null; SourceDirty = false; UpdateSourceStatus(); return true; }
            // a new or switched Medtrum connection: compare Medtrum's current value with the user's app first (GW-CALC-06); if that
            // is declined or fails, the connection is saved as not confirmed and accepts no readings until the unit is confirmed
            // MP-05: a switched connection is never the same person as someone already followed (a password or option change
            // on an older setup is never blocked)
            if (change == SourceChange.Identity && S.MultiEnabled)
            {
                var dupMain = SourceIdentity.Clone(srcDraft);
                KeepBound(dupMain, SourceIdentity.MainOf(S), S.LibreBoundEnc, S.MedBoundEnc);
                string dup = DuplicateOf(MainLabel(), dupMain, S.People.Where(x => x.Enabled).Select(x => new KeyValuePair<string, PersonConfig>(PersonLabel(x), x)));
                if (dup != null) { MessageBox.Show(m, dup, "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
            }
            // MP-04: one check at a time, for this draft, account, patient and edit; its result resumes this save once
            bool switched = change == SourceChange.Identity;
            if (!med.Settle(new[] { srcDraft }, d => switched, d => ReferenceEquals(srcDraft, d),
                (d, done) => { SourceStatus.Text = I18n.T("Checking with Medtrum..."); m.CheckMedtrumUnit(DraftSettings(), false, done); },
                () => ApplySource()))
                return false;
            var choice = HistoryChoice.Separate;
            if (change == SourceChange.Identity)
            {
                int n = m.Engine.Store.CountBefore(long.MaxValue);
                if ((n > 0 || DataStore.HistoryExists(S.MainHistoryFile)) && !AskHistoryChoice(I18n.T("the main person"), n, out choice)) return false;
            }
            HistoryIntegrity.DeleteResult del;
            if (!m.CommitMainSource(srcDraft, change, choice, out del))
            {
                MessageBox.Show(m, I18n.T("The new connection couldn't be saved to disk, so nothing has changed. Check there's space on the disk and try again."),
                    "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            srcDraft = null; SourceDirty = false; med.Edited();
            UpdateSourceStatus();
            m.RebuildPages();
            if (del != null) m.ShowDeleteResult(del);
            return true;
        }

        /// <summary>The person followed may have changed (GW-15): what happens to the current history. Never a plain
        /// Yes/No: a separate history is preselected; continuing it or deleting it each need a second confirmation.
        /// false = cancelled (nothing is applied).</summary>
        bool AskHistoryChoice(string who, int readings, out HistoryChoice choice)
        {
            choice = HistoryChoice.Separate;
            using (var f = new Form { Text = "GlucoWin", FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
                StartPosition = FormStartPosition.CenterParent, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ShowInTaskbar = false, Font = SystemFonts.MessageBoxFont })
            {
                var outer = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Padding = new Padding(14), WrapContents = false };
                outer.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(460, 0), Margin = new Padding(0, 0, 0, 10),
                    Text = I18n.T("You changed the service, account, server or patient of {0}. GlucoWin can't check whether the new connection belongs to the same person.", who)
                        + "\n\n" + I18n.T("Current history: {0} readings.", readings) });
                var sep = new RadioButton { AutoSize = true, MaximumSize = new Size(460, 0), Checked = true, Margin = new Padding(0, 2, 0, 6),
                    Text = I18n.T("Start a new history for this connection. The current history is kept on this PC but isn't shown (recommended).") };
                var cont = new RadioButton { AutoSize = true, MaximumSize = new Size(460, 0), Margin = new Padding(0, 2, 0, 6),
                    Text = I18n.T("It's the same person: keep using the current history.") };
                var del = new RadioButton { AutoSize = true, MaximumSize = new Size(460, 0), Margin = new Padding(0, 2, 0, 6),
                    Text = I18n.T("Start a new history and delete the current one from this PC.") };
                outer.Controls.Add(sep); outer.Controls.Add(cont); outer.Controls.Add(del);
                var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 0) };
                var cancel = new Button { Text = I18n.T("Cancel"), AutoSize = true, DialogResult = DialogResult.Cancel };
                var ok = new Button { Text = I18n.T("Apply"), AutoSize = true, DialogResult = DialogResult.OK };
                buttons.Controls.Add(cancel); buttons.Controls.Add(ok);
                outer.Controls.Add(buttons);
                f.Controls.Add(outer);
                f.AcceptButton = ok; f.CancelButton = cancel;
                if (f.ShowDialog(m) != DialogResult.OK) return false;
                if (cont.Checked)
                {
                    if (MessageBox.Show(m, I18n.T("Choose this only if both connections belong to the same person. If they don't, two people's readings would be mixed in the same history, in the charts, the statistics and the reports.\n\nAre you sure it's the same person?"),
                            "GlucoWin", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return false;
                    choice = HistoryChoice.Continue;
                }
                else if (del.Checked)
                {
                    if (MessageBox.Show(m, I18n.T("Delete the current history ({0} readings) from this PC? This can't be undone. Its recovery copies are kept.", readings),
                            "GlucoWin", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return false;
                    choice = HistoryChoice.SeparateAndDelete;
                }
                return true;
            }
        }

        public void UpdateSourceStatus()
        {
            if (SourceStatus == null || SourceStatus.IsDisposed) return;
            var r = m.Engine.Store.Current;
            if (SourceDirty) { SourceStatus.Text = I18n.T("Unsaved changes: press \"Save and connect\"."); SourceStatus.ForeColor = Color.FromArgb(241, 196, 15); }
            else if (m.Engine.LastError != "") { SourceStatus.Text = m.Engine.LastError; SourceStatus.ForeColor = Theme.Danger; }
            else if (r != null) { SourceStatus.Text = I18n.T("Connected · {0} {1} ago ({2})", Gl.Fmt(r.Mgdl, S.UseMmol) + " " + Gl.Unit(S.UseMmol), Gl.Ago(r.Time, Gl.Now()), r.Source); SourceStatus.ForeColor = Theme.Ok; }
            else { SourceStatus.Text = I18n.T("No data yet"); SourceStatus.ForeColor = Theme.Dim; }
        }

        // ------------------------------------------------------------------ control helpers
        static Toggle T(bool v, Action<bool> set)
        {
            var t = new Toggle(v);
            t.CheckedChanged += delegate { set(t.Checked); };
            return t;
        }

        static Slider Sl(int min, int max, int val, string suffix, Action<int> set)
        {
            var s = new Slider(min, max, val, suffix);
            s.ValueChanged += delegate { set(s.Value); };
            return s;
        }

        static NumericUpDown Num(decimal min, decimal max, decimal val, int dec, Action<decimal> set)
        {
            var n = new NumericUpDown { Minimum = min, Maximum = max, DecimalPlaces = dec, Width = Theme.S(90), Increment = dec > 0 ? 0.1m : 1,
                BackColor = Theme.Input, ForeColor = Theme.Fg, BorderStyle = BorderStyle.FixedSingle, Font = Theme.Base, TextAlign = HorizontalAlignment.Center };
            n.Value = Math.Max(min, Math.Min(max, val));
            n.ValueChanged += delegate { set(n.Value); };
            return n;
        }

        static Control WithUnit(Control c, string unit)
        {
            var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty, BackColor = Color.Transparent, Anchor = AnchorStyles.Right };
            c.Margin = new Padding(0, Theme.S(2), 0, 0);
            p.Controls.Add(c);
            p.Controls.Add(new Label { Text = unit, AutoSize = true, ForeColor = Theme.Dim, Margin = new Padding(Theme.S(6), Theme.S(6), 0, 0), BackColor = Color.Transparent });
            return p;
        }

        Control GlucoseNum(int mg, int minMg, int maxMg, Action<int> set)
        {
            if (!S.UseMmol) return WithUnit(Num(minMg, maxMg, mg, 0, v => set((int)v)), "mg/dL");
            var n = Num(Math.Round((decimal)(minMg / Gl.Factor), 1), Math.Round((decimal)(maxMg / Gl.Factor), 1),
                Math.Round((decimal)(mg / Gl.Factor), 1), 1, v => set((int)Math.Round((double)v * Gl.Factor)));
            return WithUnit(n, "mmol/L");
        }

        static InputBox Inp(string val, bool password, Action<string> set)
        {
            var i = new InputBox(val, password);
            i.Box.TextChanged += delegate { set(i.Box.Text); };
            return i;
        }

        static DarkCombo Cmb(UiItem[] items, string key, Action<string> set)
        {
            var c = new DarkCombo();
            c.Items.AddRange(items);
            var sel = items.FirstOrDefault(i => i.Key == key);
            if (sel != null) c.SelectedItem = sel; else if (items.Length > 0) c.SelectedIndex = 0;
            c.SelectedIndexChanged += delegate { var it = c.SelectedItem as UiItem; if (it != null) set(it.Key); };
            return c;
        }

        static Swatch Sw(int argb, Action<int> set)
        {
            var s = new Swatch(argb);
            s.Picked += v => set(v);
            return s;
        }

        static FlowLayoutPanel Flow(params Control[] cs)
        {
            var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty, BackColor = Color.Transparent, Anchor = AnchorStyles.Right };
            foreach (var c in cs) p.Controls.Add(c);
            return p;
        }

        // ------------------------------------------------------------------ source
        public Page Source()
        {
            var p = new Page(I18n.T("Data source"), I18n.T("Where GlucoWin gets your glucose values from."));
            var groups = new Dictionary<string, Control[]>();

            var c = p.Section(I18n.T("Connection"));
            var srcItems = new[] {
                new UiItem("", I18n.T("None")),
                new UiItem("libre", I18n.T("LibreLinkUp (FreeStyle Libre)")),
                new UiItem("dexcom", I18n.T("Dexcom Share")),
                new UiItem("medtrum", I18n.T("Medtrum EasyFollow")),
                new UiItem("nightscout", I18n.T("Nightscout / Juggluco / xDrip+")),
                new UiItem("demo", I18n.T("Demo (test values)")) };
            Action show = () =>
            {
                foreach (var kv in groups) foreach (var ctl in kv.Value) ctl.Visible = kv.Key == (D.Source ?? "");
                p.Fit();
            };
            c.Row(I18n.T("Source"), I18n.T("The cloud service or server the data is read from."), Cmb(srcItems, D.Source, v => { D.Source = v; show(); SrcChanged(); }));
            c.Row(I18n.T("Polling interval"), I18n.T("How often new data is requested."), WithUnit(Num(1, 60, S.IntervalMin, 0, v => { S.IntervalMin = (int)v; S.Save(); }), "min"));
            c.Row(I18n.T("Delay after a new value"), I18n.T("Wait before requesting the next value (as in GlucoDataHandler)."), WithUnit(Num(0, 120, S.DelaySec, 0, v => { S.DelaySec = (int)v; S.Save(); }), "s"));
            c.Note(I18n.T("LibreLinkUp, Dexcom and Medtrum offer no official connection for PCs: GlucoWin uses the one their apps use, which they can change or block without notice. Don't use GlucoWin as your only alarm."));

            // LibreLinkUp
            int before = p.Controls.Count;
            var lg = p.Section(I18n.T("LibreLinkUp account"));
            lg.Row(I18n.T("Email"), null, Inp(D.LibreUser, false, v => { D.LibreUser = v.Trim(); SrcChanged(); }));
            lg.Row(I18n.T("Password"), I18n.T("Click the eye to see what you type."), Inp(Crypto.Unprotect(D.LibrePassEnc), true, v => { D.LibrePassEnc = Crypto.Protect(v); SrcChanged(); }));
            lg.Row(I18n.T("Server"), null, Cmb(new[] { new UiItem("io", I18n.T("Global (libreview.io)")), new UiItem("ru", I18n.T("Russia (libreview.ru)")) }, D.LibreTld, v => { D.LibreTld = v; SrcChanged(); }));
            lg.Row(I18n.T("Accept terms and privacy for me"), I18n.T("If LibreLinkUp asks you to accept new terms of use or its privacy policy, GlucoWin accepts them on your behalf. Off: accept them yourself in the LibreLinkUp app."), T(D.LibreAcceptTerms, v => { D.LibreAcceptTerms = v; SrcChanged(); }));
            lg.Row(I18n.T("Patient"), I18n.T("If you follow several people, choose who to show."), PatientPicker("libre", () => D.LibrePatientId, v => D.LibrePatientId = v, DraftSettings, SrcChanged));
            lg.Note(I18n.T("Use a LibreLinkUp (follower) account. If the sensor is yours, invite a LibreLinkUp account from the Libre app (Share / Connected apps)."));
            groups["libre"] = Take(p, before);

            // Dexcom
            before = p.Controls.Count;
            var dg = p.Section(I18n.T("Dexcom Share account"));
            dg.Row(I18n.T("Username"), I18n.T("If it is a phone number, include the country code."), Inp(D.DexUser, false, v => { D.DexUser = v.Trim(); SrcChanged(); }));
            dg.Row(I18n.T("Password"), I18n.T("Click the eye to see what you type."), Inp(Crypto.Unprotect(D.DexPassEnc), true, v => { D.DexPassEnc = Crypto.Protect(v); SrcChanged(); }));
            dg.Row(I18n.T("Server"), null, Cmb(new[] { new UiItem("eu", I18n.T("Outside the US")), new UiItem("us", I18n.T("US")), new UiItem("jp", I18n.T("Japan")) }, D.DexServer, v => { D.DexServer = v; SrcChanged(); }));
            dg.Note(I18n.T("The patient's Dexcom account with Share enabled and at least one follower. It does not work with a follower account."));
            dg.Note(I18n.T("Dexcom only allows signing in with the main account, so GlucoWin needs its password (stored encrypted on this PC). If you'd rather not give it, use Nightscout."));
            groups["dexcom"] = Take(p, before);

            // Medtrum
            before = p.Controls.Count;
            var mg = p.Section(I18n.T("Medtrum EasyFollow account"));
            mg.Row(I18n.T("Username"), null, Inp(D.MedUser, false, v => { D.MedUser = v.Trim(); SrcChanged(); }));
            mg.Row(I18n.T("Password"), I18n.T("Click the eye to see what you type."), Inp(Crypto.Unprotect(D.MedPassEnc), true, v => { D.MedPassEnc = Crypto.Protect(v); SrcChanged(); }));
            mg.Row(I18n.T("Server"), null, Cmb(new[] { new UiItem("eu", I18n.T("Europe (medtrum.eu)")), new UiItem("com", I18n.T("Global (medtrum.com)")) }, D.MedTld, v => { D.MedTld = v; SrcChanged(); }));
            mg.Row(I18n.T("Patient"), null, PatientPicker("medtrum", () => D.MedPatientId, v => D.MedPatientId = v, DraftSettings, SrcChanged));
            mg.Row(I18n.T("Unit of Medtrum values"), I18n.T("Compare the value with your Medtrum app to confirm the unit. A wrong unit never shows false values: it shows none."),
                MedUnitRow(() => D, DraftSettings, SrcChanged));
            groups["medtrum"] = Take(p, before);

            // Nightscout
            before = p.Controls.Count;
            var ng = p.Section(I18n.T("Nightscout server"));
            ng.Row("URL", I18n.T("E.g.: https://mysite.herokuapp.com or http://192.168.1.50:17580 (Juggluco / xDrip+)."), Inp(D.NsUrl, false, v => { D.NsUrl = v.Trim(); SrcChanged(); }));
            ng.Row(I18n.T("API secret"), I18n.T("Click the eye to see what you type."), Inp(Crypto.Unprotect(D.NsSecretEnc), true, v => { D.NsSecretEnc = Crypto.Protect(v); SrcChanged(); }));
            ng.Row(I18n.T("Access token"), I18n.T("Optional."), Inp(D.NsToken, true, v => { D.NsToken = v.Trim(); SrcChanged(); }));
            ng.Row(I18n.T("Read IOB and COB"), null, T(D.NsIobCob, v => { D.NsIobCob = v; SrcChanged(); }));
            ng.Row(I18n.T("Accept invalid certificates"), I18n.T("Only applies to servers on this PC or your local network (addresses like 192.168.1.50): there it turns off the certificate check. It never applies to servers on the internet."), T(D.NsTrustAll, v => { D.NsTrustAll = v; SrcChanged(); }));
            ng.Note(I18n.T("Warning: with an http:// address or with 'Accept invalid certificates' on, others on your network can see your API secret and token. Use https:// whenever you can."));
            groups["nightscout"] = Take(p, before);

            before = p.Controls.Count;
            var dm = p.Section(null);
            dm.Note(I18n.T("Generates test values to adjust the overlay and try the alarms without connecting an account."));
            groups["demo"] = Take(p, before);

            var st = p.Section(I18n.T("Status"));
            SourceStatus = new Label { AutoSize = true, MaximumSize = new Size(Theme.S(520), 0), Font = Theme.Base, BackColor = Color.Transparent, Anchor = AnchorStyles.Right };
            st.Row(I18n.T("Connection"), null, SourceStatus);
            st.Full(Flow(new FlatBtn(I18n.T("Save and connect"), true, "", delegate { if (SourceDirty) ApplySource(); else m.Engine.PollNow(true); }),
                         new FlatBtn(I18n.T("Refresh now"), false, delegate { m.Engine.PollNow(false); })));
            st.Note(I18n.T("Android-only sources (Juggluco, xDrip+, AAPS or reading notifications) don't exist on the PC: use the manufacturer's cloud, Nightscout, ")
                + I18n.T("or the Juggluco / xDrip+ web server on the same Wi-Fi network."));
            show();
            UpdateSourceStatus();
            return p;
        }

        static Control[] Take(Page p, int from)
        {
            var list = new List<Control>();
            for (int i = from; i < p.Controls.Count; i++) list.Add(p.Controls[i]);
            return list.ToArray();
        }

        Control PatientPicker(string key, Func<string> get, Action<string> set) { return PatientPicker(key, get, set, null, null); }

        /// <summary>settingsFor/changed: used for another person (their own credentials, nothing of the main source touched).</summary>
        Control PatientPicker(string key, Func<string> get, Action<string> set, Func<AppSettings> settingsFor, Action changed)
        {
            var c = new DarkCombo { Width = Theme.S(220) };
            c.Items.Add(new UiItem("", I18n.T("Automatic (the first one)")));
            if (!string.IsNullOrEmpty(get())) c.Items.Add(new UiItem(get(), I18n.T("Saved patient")));
            c.SelectedIndex = c.Items.Count - 1;
            c.SelectedIndexChanged += delegate
            {
                var it = c.SelectedItem as UiItem;
                if (it != null && it.Key != get()) { set(it.Key); if (changed != null) changed(); else SrcChanged(); }
            };
            FlatBtn b = null;
            b = new FlatBtn(I18n.T("Search"), false, "", delegate
            {
                b.Enabled = false; b.Invalidate();
                // MP-05 follow-up: results for an account or server changed while searching are not offered
                Func<string> acct = () => { var x = new PersonConfig(); x.CopyFrom(settingsFor != null ? settingsFor() : S); return SourceIdentity.Account(x); };
                string searched = acct();
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    var ss = settingsFor != null ? settingsFor() : S;
                    GlucoPC.Source src = settingsFor == null && S.Source == key ? m.Engine.GetSource() : GlucoPC.Source.Create(key);
                    Dictionary<string, string> res = null;
                    string err = "";
                    try { res = src.GetPatients(ss); err = src.LastError; } catch (Exception ex) { err = ex.Message; }
                    try
                    {
                        m.BeginInvoke(new Action(() =>
                        {
                            b.Enabled = true; b.Invalidate();
                            if (acct() != searched) return;
                            if (res == null || res.Count == 0) { MessageBox.Show(m, err == "" ? "No se encontraron pacientes." : err, "GlucoWin"); return; }
                            string cur = get();
                            c.Items.Clear();
                            c.Items.Add(new UiItem("", I18n.T("Automatic (the first one)")));
                            foreach (var kv in res) c.Items.Add(new UiItem(kv.Key, kv.Value));
                            var sel = c.Items.Cast<UiItem>().FirstOrDefault(i => i.Key == cur);
                            c.SelectedItem = sel ?? c.Items[0];
                            c.DroppedDown = true;
                        }));
                    }
                    catch { }
                });
            });
            b.Margin = new Padding(Theme.S(8), 0, 0, 0);
            c.Margin = new Padding(0, Theme.S(4), 0, 0);
            return Flow(c, b);
        }

        /// <summary>The unit Medtrum sends values in (owner decisions 2026-12-24, GW-CALC-06): mmol/L, mg/dL, or not set: "not checked
        /// (read as mmol/L)" only for an existing connection set up before the check, otherwise "not confirmed" (no readings).
        /// The button compares Medtrum's current value with the user's Medtrum app.</summary>
        Control MedUnitRow(Func<PersonConfig> draftOf, Func<AppSettings> settingsFor, Action changed)
        {
            var c = new DarkCombo { Width = Theme.S(220) };
            Func<string> get = () => draftOf().MedUnit;
            string cur = get() ?? "";
            var unset = cur == "" ? new UiItem("", I18n.T("Not checked (read as mmol/L)")) : new UiItem(MedtrumSource.Pending, I18n.T("Not confirmed (no readings shown)"));
            var items = new[] { unset, new UiItem("mmol", "mmol/L"), new UiItem("mgdl", "mg/dL") };
            foreach (var it in items) c.Items.Add(it);
            c.SelectedItem = items.FirstOrDefault(i => i.Key == cur) ?? items[0];
            c.SelectedIndexChanged += delegate
            {
                var it = c.SelectedItem as UiItem;
                if (it != null && it.Key != (get() ?? "")) { med.Chose(draftOf(), it.Key); changed(); }
            };
            FlatBtn b = null;
            b = new FlatBtn(I18n.T("Check with my app..."), false, "", delegate
            {
                // MP-04: one check at a time; only a result still valid for this draft, account, patient and edit is used
                // (it counts as chosen even if it matches the unit already set, R2), and a failed check changes nothing
                if (!med.CheckByHand(draftOf(), (d, done) => m.CheckMedtrumUnit(settingsFor(), true, done),
                    u => { if (!c.IsDisposed) c.SelectedItem = items.First(i => i.Key == u); changed(); },
                    () => { if (!b.IsDisposed) { b.Enabled = true; b.Invalidate(); } }))
                    return;
                b.Enabled = false; b.Invalidate();
            });
            b.Margin = new Padding(Theme.S(8), 0, 0, 0);
            c.Margin = new Padding(0, Theme.S(4), 0, 0);
            return Flow(c, b);
        }

        // ------------------------------------------------------------------ several people
        /// <summary>MP-04 follow-up: Medtrum unit checks of the drafts (one at a time, bound to draft, identity and edit).</summary>
        readonly MedConfirm med = new MedConfirm();
        bool peopleDirty;
        List<PersonConfig> peopleDraft;
        /// <summary>The People page's draft (GW-15): copies of the committed people, edited until applied.</summary>
        List<PersonConfig> PD { get { if (peopleDraft == null) peopleDraft = S.People.Select(SourceIdentity.Clone).ToList(); return peopleDraft; } }

        /// <summary>Applies the People page's draft (GW-15): for each person whose service, account, server or patient
        /// changed, the user chooses what happens to their history (a separate one by default). The running connections
        /// are stopped first (a poll still running is fenced off), the people are saved in one atomic write, and only then
        /// is a history the user chose to delete deleted. false = nothing was applied.</summary>
        /// <summary>MP-05: a connection keeps the patient bound earlier only while it still follows the same account and patient.</summary>
        static void KeepBound(PersonConfig draft, PersonConfig committed, string libreBound, string medBound)
        {
            bool same = SourceIdentity.Key(draft) == SourceIdentity.Key(committed);
            draft.LibreBoundEnc = same ? libreBound ?? "" : "";
            draft.MedBoundEnc = same ? medBound ?? "" : "";
        }

        string MainLabel() { return S.MainName != "" ? S.MainName : I18n.T("the main person"); }

        string PersonLabel(PersonConfig p)
        {
            var pl = peopleDraft ?? S.People;
            int n = pl.IndexOf(p);
            if (n < 0) n = S.People.IndexOf(p);
            return string.IsNullOrEmpty(p.Name) ? I18n.T("Person {0}", n + 1) : p.Name;
        }

        /// <summary>MP-05: why the connection of "who" can't be saved (it would show the same person as one of the others), or
        /// null. Accounts that follow several patients: the user is told to choose the patient, never given one automatically.</summary>
        internal static string DuplicateOf(string who, PersonConfig c, IEnumerable<KeyValuePair<string, PersonConfig>> others)
        {
            foreach (var o in others)
            {
                if (!SourceIdentity.SamePerson(c, o.Value)) continue;
                string svc = SourceLabel(c.Source);
                // the advice names the one who has no patient chosen (choosing theirs is what makes the two different)
                if (SourceIdentity.PatientOf(c) != "" && SourceIdentity.PatientOf(o.Value) == "")
                    return I18n.T("{0} and {1} follow the same patient (or none chosen) with the same {2} account. Click \"Search\" and choose {0}'s patient: each person needs their own.", o.Key, who, svc);
                return (c.Source == "libre" || c.Source == "medtrum")
                    ? I18n.T("{0} and {1} follow the same patient (or none chosen) with the same {2} account. Click \"Search\" and choose {0}'s patient: each person needs their own.", who, o.Key, svc)
                    : I18n.T("{0} and {1} use the same {2} connection, so they would show the same readings. Change or remove {0}'s connection.", who, o.Key, svc);
            }
            return null;
        }

        /// <summary>Owner decision 2026-12-25: two followed people (the main person included) who already follow the same patient,
        /// e.g. set up with an earlier version. sig: which two ("" = none). Only while following several people is on.</summary>
        internal static string FindDuplicate(AppSettings s, out string sig)
        {
            sig = "";
            if (!s.MultiEnabled || s.People == null) return null;
            var labels = PeopleNames.Labels(s);
            var main = SourceIdentity.MainOf(s); main.LibreBoundEnc = s.LibreBoundEnc ?? ""; main.MedBoundEnc = s.MedBoundEnc ?? "";
            var all = new List<KeyValuePair<string, PersonConfig>> { new KeyValuePair<string, PersonConfig>(PeopleNames.Pick(labels, ""), main) };
            var ids = new List<string> { "main" };
            foreach (var p in s.People.Where(x => x != null && x.Enabled && !string.IsNullOrEmpty(x.Source)))
            {
                all.Add(new KeyValuePair<string, PersonConfig>(PeopleNames.Pick(labels, p.Id), p));
                ids.Add(p.Id);
            }
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                    if (SourceIdentity.SamePerson(all[i].Value, all[j].Value))
                    {
                        sig = ids[i] + "|" + ids[j];
                        return DuplicateOf(all[j].Key, all[j].Value, new[] { all[i] });
                    }
            return null;
        }

        static string SourceLabel(string s)
        {
            switch (s ?? "") { case "libre": return "LibreLinkUp"; case "medtrum": return "Medtrum"; case "dexcom": return "Dexcom"; case "nightscout": return "Nightscout"; default: return s ?? ""; }
        }

        /// <summary>What a People save stores: the people and, in the same write, a PhoneBox key for each new person (MP-06:
        /// their connections start right after and take their key then; a failed write gives out no key).</summary>
        internal static Action PeopleChange(AppSettings s, List<PersonConfig> plan)
        {
            return () => { s.People = plan; PhoneKeys.Assign(s); };
        }

        bool ApplyPeople()
        {
            if (!peopleDirty || peopleDraft == null) { peopleDirty = false; return true; }
            if (med.Busy) return false; // MP-04: never saved around a Medtrum check still running (it resumes this save once)
            var committed = new Dictionary<string, PersonConfig>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in S.People) committed[p.Id] = p;
            // MP-05: no two people (the main person included) may follow the same patient
            // (only a new, turned-on or switched connection is checked: a password change on an older setup is never blocked)
            var mainNow = SourceIdentity.MainOf(S); mainNow.LibreBoundEnc = S.LibreBoundEnc ?? ""; mainNow.MedBoundEnc = S.MedBoundEnc ?? "";
            var everyone = new List<KeyValuePair<string, PersonConfig>> { new KeyValuePair<string, PersonConfig>(MainLabel(), mainNow) };
            var toCheck = new List<KeyValuePair<string, PersonConfig>>();
            foreach (var d in peopleDraft)
            {
                if (!d.Enabled) continue;
                PersonConfig old;
                committed.TryGetValue(d.Id, out old);
                var x = SourceIdentity.Clone(d);
                if (old != null) KeepBound(x, old, old.LibreBoundEnc, old.MedBoundEnc);
                else { x.LibreBoundEnc = ""; x.MedBoundEnc = ""; }
                var kv = new KeyValuePair<string, PersonConfig>(PersonLabel(d), x);
                everyone.Add(kv);
                bool changed = old == null || !old.Enabled || SourceIdentity.Key(old) != SourceIdentity.Key(d);
                if (changed) toCheck.Add(kv);
            }
            foreach (var kv in toCheck)
            {
                var me = kv;
                string dup = DuplicateOf(me.Key, me.Value, everyone.Where(o => !ReferenceEquals(o.Value, me.Value)));
                if (dup != null) { MessageBox.Show(m, dup, "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
            }
            // a new or switched Medtrum connection: compare with the user's app first, one at a time (GW-CALC-06). MP-04: a unit
            // counts as confirmed only if chosen for this very account and patient; one turned off is saved as not confirmed
            if (!med.Settle(peopleDraft, d => { PersonConfig was; return !committed.TryGetValue(d.Id, out was) || SourceIdentity.Compare(was, d) == SourceChange.Identity; },
                d => peopleDraft != null && peopleDraft.Contains(d),
                (d, done) => { var t = new AppSettings(); d.ApplyTo(t); t.SaveHook = () => { }; m.CheckMedtrumUnit(t, false, done); },
                () => ApplyPeople()))
                return false;
            var reserved = new HashSet<string>(peopleDraft.Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
            var plan = new List<PersonConfig>();
            var toDelete = new List<string>();
            foreach (var d in peopleDraft)
            {
                var c = SourceIdentity.Clone(d);
                PersonConfig old;
                if (committed.TryGetValue(d.Id, out old))
                {
                    c.PhoneKey = old.PhoneKey; // MP-06: the draft may be older than the key it was given
                    var change = SourceIdentity.Compare(old, d);
                    if (change == SourceChange.Identity && (d.Source ?? "") == "") change = SourceChange.Options;
                    if (change == SourceChange.Identity)
                    {
                        var run = m.People.FirstOrDefault(x => x.P.Id == old.Id);
                        int n = run != null ? run.Engine.Store.CountBefore(long.MaxValue) : -1;
                        var choice = HistoryChoice.Separate;
                        string who = string.IsNullOrEmpty(d.Name) ? I18n.T("Person") : d.Name;
                        if ((n != 0 || DataStore.HistoryExists(old.HistoryFile)) && !AskHistoryChoice(who, n, out choice)) return false;
                        if (choice != HistoryChoice.Continue)
                        {
                            try { c.Id = HistoryIds.NewUnused(S, reserved); }
                            catch (Exception ex) { Log.E("New history: " + ex.GetType().Name); return false; }
                            reserved.Add(c.Id);
                            if (choice == HistoryChoice.SeparateAndDelete) toDelete.Add(old.HistoryFile);
                        }
                        c.LibreStateEnc = "";
                    }
                    else if (change == SourceChange.Credentials) c.LibreStateEnc = "";
                    else c.LibreStateEnc = old.LibreStateEnc; // the committed session is the newest one
                    c.LibreVersion = old.LibreVersion;
                    // GW-20: the patient bound by the provider stays only while the person followed is not in question
                    c.LibreBoundEnc = change == SourceChange.Identity ? "" : old.LibreBoundEnc;
                    c.MedBoundEnc = change == SourceChange.Identity ? "" : old.MedBoundEnc;
                }
                // MP-05 follow-up: the copy's requirement ends only in what is saved (a choice made, or the setup replaced)
                SourceIdentity.FinalizeChoice(c);
                plan.Add(c);
            }
            // MP-02 follow-up: only the people this save changes, turns off or removes are stopped; the others keep running
            bool ok = m.CommitPeople(PeopleRoster.ChangedBy(plan, S.MultiEnabled), () => S.CommitSource(PeopleChange(S, plan)));
            if (!ok)
            {
                MessageBox.Show(m, I18n.T("The new connection couldn't be saved to disk, so nothing has changed. Check there's space on the disk and try again."),
                    "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            peopleDraft = null; peopleDirty = false; med.Edited();
            m.RebuildPages(true);
            if (toDelete.Count > 0)
            {
                var all = new HistoryIntegrity.DeleteResult();
                foreach (var f in toDelete) all.Add(DataStore.DeleteFiles(f, false));
                m.ShowDeleteResult(all);
            }
            return true;
        }

        /// <summary>"Remove person": applied at once (after confirmation). Their connection stops first, the people are saved
        /// without them in one atomic write, and only then are their files deleted durably (GW-17); if saving fails
        /// nothing is deleted.</summary>
        void RemovePerson(PersonConfig pc, bool archives)
        {
            PD.Remove(pc); med.Edited();
            if (!S.People.Any(p => p.Id == pc.Id)) { m.RebuildPages(); return; } // only in the draft: nothing to delete
            // MP-02 follow-up: only the removed person's connection stops (before anything is written or deleted)
            bool ok = m.CommitPeople(pr => pr.P.Id == pc.Id, () => S.CommitSource(() => { S.People = S.People.Where(p => p.Id != pc.Id).ToList(); }));
            m.RebuildPages(true);
            if (!ok)
            {
                MessageBox.Show(m, I18n.T("The new connection couldn't be saved to disk, so nothing has changed. Check there's space on the disk and try again."),
                    "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            m.ShowDeleteResult(DataStore.DeleteFiles(pc.HistoryFile, archives));
        }


        public Page People()
        {
            var p = new Page(I18n.T("People"), I18n.T("Follow the glucose of several people at once (family, children, partner...)."));
            var g = p.Section(I18n.T("Several people"));
            g.Row(I18n.T("Follow several people"), S.MultiEnabled ? null : I18n.T("Off: GlucoWin only shows the person in \"Data source\"."),
                T(S.MultiEnabled, v => { S.MultiEnabled = v; S.Save(); m.RebuildPeople(); m.RebuildPages(true); }));
            if (!S.MultiEnabled)
            {
                g.Note(I18n.T("Turn it on to add as many people as you want. Each one has their own account or server, history and alarms."));
                return p;
            }
            // QA-01: the IDs shown in the Person: list, the overlay and the alarms where names look alike, next to each profile
            var allIds = new List<string> { "" };
            allIds.AddRange(S.People.Select(x => x.Id ?? ""));
            var lookLabels = PeopleNames.Labels(S);
            var told = PeopleNames.Shown(S, allIds, Theme.Base);
            var ids = PeopleNames.Aliases(S);
            Func<string, string> tagOf = id => { string v; return told.TryGetValue(id ?? "", out v) && v != PeopleNames.Pick(lookLabels, id) && ids.ContainsKey(id ?? "") ? "  #" + ids[id ?? ""] : ""; };
            g.Row(I18n.T("Name of the main person") + tagOf(""), I18n.T("The one in \"Data source\". Optional."), Inp(S.MainName, false, v => { S.MainName = v.Trim(); S.Save(); m.SettingsChanged(false); }));
            g.Row(I18n.T("Show everyone in the overlay"), I18n.T("One line per person under the main value."), T(S.MultiOverlay, v => { S.MultiOverlay = v; Changed(); }));

            int n = 0;
            foreach (var person in PD.ToList())
            {
                var pc = person;
                n++;
                string title = (string.IsNullOrEmpty(pc.Name) ? I18n.T("Person {0}", n) : pc.Name) + tagOf(pc.Id);
                var c = p.Section(title, true); // QA-06: the name as typed, its ID whole (the title wraps)
                Action dirty = () => { peopleDirty = true; med.Edited(); };
                c.Row(I18n.T("Name"), null, Inp(pc.Name, false, v => { pc.Name = v.Trim(); dirty(); }));
                c.Row(I18n.T("Enabled"), null, T(pc.Enabled, v => { pc.Enabled = v; dirty(); }));
                c.Row(I18n.T("Alarms for this person"), I18n.T("Uses the same levels and alerts as the Alarms page."), T(pc.UseAlarms, v => { pc.UseAlarms = v; dirty(); }));

                var srcItems = new[] {
                    new UiItem("", I18n.T("None")),
                    new UiItem("libre", I18n.T("LibreLinkUp (FreeStyle Libre)")),
                    new UiItem("dexcom", I18n.T("Dexcom Share")),
                    new UiItem("medtrum", I18n.T("Medtrum EasyFollow")),
                    new UiItem("nightscout", I18n.T("Nightscout / Juggluco / xDrip+")),
                    new UiItem("demo", I18n.T("Demo (test values)")) };
                // rows of each source live in their own card so they can be shown/hidden together
                var fields = new Dictionary<string, Card>();
                Action show = () => { foreach (var kv in fields) kv.Value.Visible = kv.Key == (pc.Source ?? ""); p.Fit(); };
                c.Row(I18n.T("Source"), null, Cmb(srcItems, pc.Source, v => { pc.Source = v; pc.LibreStateEnc = ""; dirty(); show(); }));

                Func<AppSettings> temp = () => { var t = new AppSettings(); pc.ApplyTo(t); t.SaveHook = () => pc.ReadBack(t); return t; };

                var lg = p.Section(null);
                lg.Row(I18n.T("Email"), null, Inp(pc.LibreUser, false, v => { pc.LibreUser = v.Trim(); pc.LibreStateEnc = ""; dirty(); }));
                lg.Row(I18n.T("Password"), I18n.T("Click the eye to see what you type."), Inp(Crypto.Unprotect(pc.LibrePassEnc), true, v => { pc.LibrePassEnc = Crypto.Protect(v); pc.LibreStateEnc = ""; dirty(); }));
                lg.Row(I18n.T("Server"), null, Cmb(new[] { new UiItem("io", I18n.T("Global (libreview.io)")), new UiItem("ru", I18n.T("Russia (libreview.ru)")) }, pc.LibreTld, v => { pc.LibreTld = v; pc.LibreStateEnc = ""; dirty(); }));
                lg.Row(I18n.T("Patient"), I18n.T("If you follow several people, choose who to show."), PatientPicker("libre", () => pc.LibrePatientId, v => SourceIdentity.ChoosePatient(pc, false, v), temp, dirty));
                fields["libre"] = lg;

                var dg = p.Section(null);
                dg.Row(I18n.T("Username"), I18n.T("If it is a phone number, include the country code."), Inp(pc.DexUser, false, v => { pc.DexUser = v.Trim(); dirty(); }));
                dg.Row(I18n.T("Password"), I18n.T("Click the eye to see what you type."), Inp(Crypto.Unprotect(pc.DexPassEnc), true, v => { pc.DexPassEnc = Crypto.Protect(v); dirty(); }));
                dg.Row(I18n.T("Server"), null, Cmb(new[] { new UiItem("eu", I18n.T("Outside the US")), new UiItem("us", I18n.T("US")), new UiItem("jp", I18n.T("Japan")) }, pc.DexServer, v => { pc.DexServer = v; dirty(); }));
                fields["dexcom"] = dg;

                var mg = p.Section(null);
                mg.Row(I18n.T("Username"), null, Inp(pc.MedUser, false, v => { pc.MedUser = v.Trim(); dirty(); }));
                mg.Row(I18n.T("Password"), I18n.T("Click the eye to see what you type."), Inp(Crypto.Unprotect(pc.MedPassEnc), true, v => { pc.MedPassEnc = Crypto.Protect(v); dirty(); }));
                mg.Row(I18n.T("Server"), null, Cmb(new[] { new UiItem("eu", I18n.T("Europe (medtrum.eu)")), new UiItem("com", I18n.T("Global (medtrum.com)")) }, pc.MedTld, v => { pc.MedTld = v; dirty(); }));
                mg.Row(I18n.T("Patient"), null, PatientPicker("medtrum", () => pc.MedPatientId, v => SourceIdentity.ChoosePatient(pc, true, v), temp, dirty));
                mg.Row(I18n.T("Unit of Medtrum values"), I18n.T("Compare the value with your Medtrum app to confirm the unit. A wrong unit never shows false values: it shows none."),
                    MedUnitRow(() => pc, temp, dirty));
                fields["medtrum"] = mg;

                var ng = p.Section(null);
                ng.Row("URL", I18n.T("E.g.: https://mysite.herokuapp.com or http://192.168.1.50:17580 (Juggluco / xDrip+)."), Inp(pc.NsUrl, false, v => { pc.NsUrl = v.Trim(); dirty(); }));
                ng.Row(I18n.T("API secret"), I18n.T("Click the eye to see what you type."), Inp(Crypto.Unprotect(pc.NsSecretEnc), true, v => { pc.NsSecretEnc = Crypto.Protect(v); dirty(); }));
                ng.Row(I18n.T("Access token"), I18n.T("Optional."), Inp(pc.NsToken, true, v => { pc.NsToken = v.Trim(); dirty(); }));
                ng.Row(I18n.T("Read IOB and COB"), null, T(pc.NsIobCob, v => { pc.NsIobCob = v; dirty(); }));
                ng.Row(I18n.T("Accept invalid certificates"), I18n.T("Only applies to servers on this PC or your local network (addresses like 192.168.1.50): there it turns off the certificate check. It never applies to servers on the internet."), T(pc.NsTrustAll, v => { pc.NsTrustAll = v; dirty(); }));
                ng.Note(I18n.T("Warning: with an http:// address or with 'Accept invalid certificates' on, others on your network can see your API secret and token. Use https:// whenever you can."));
                fields["nightscout"] = ng;

                // status and actions
                var run = peopleDirty ? null : m.People.FirstOrDefault(x => x.P.Id == pc.Id);
                var stl = new Label { AutoSize = true, MaximumSize = new Size(Theme.S(520), 0), Font = Theme.Base, BackColor = Color.Transparent, Anchor = AnchorStyles.Right };
                var cur = run == null ? null : run.Engine.Store.Current;
                if (run == null) { stl.Text = pc.Enabled && !string.IsNullOrEmpty(pc.Source) ? I18n.T("Unsaved changes: press \"Save and connect\".") : I18n.T("Off"); stl.ForeColor = Theme.Dim; }
                else if (run.Engine.LastError != "" && cur == null) { stl.Text = run.Engine.LastError; stl.ForeColor = Theme.Danger; }
                else if (cur != null) { stl.Text = I18n.T("Connected · {0} {1} ago ({2})", Gl.Fmt(cur.Mgdl, S.UseMmol) + " " + Gl.Unit(S.UseMmol), Gl.Ago(cur.Time, Gl.Now()), cur.Source); stl.ForeColor = Theme.Ok; }
                else { stl.Text = I18n.T("Connecting..."); stl.ForeColor = Theme.Dim; }
                var act = p.Section(null);
                act.Row(I18n.T("Status"), null, stl);
                // MP-06: the key this person's PhoneBox widget uses (given when the person is saved)
                if (S.PhoneBoxEnabled)
                    act.Row(I18n.T("PhoneBox widget key"), null, new Label { AutoSize = true, Font = Theme.Base, ForeColor = Theme.Dim, BackColor = Color.Transparent,
                        Text = pc.PhoneKey >= 2 ? PhoneKeys.KeyOf(pc) : I18n.T("Given when saved") });
                // only a LibreLinkUp or Medtrum follower account can follow several patients: a Dexcom Share account, a Nightscout
                // site or the demo covers one person, so copying it would only make this person a copy of the main one
                bool shareable = S.Source == "libre" || S.Source == "medtrum";
                var btns = new List<Control>();
                if (shareable) btns.Add(new FlatBtn(I18n.T("Use the main person's account"), false, "", delegate
                {
                    SourceIdentity.CopyMainAccount(pc, S); med.ChosenFor.Remove(pc); med.AskedFor.Remove(pc); med.Edited(); peopleDirty = true;
                    string svc = S.Source == "libre" ? "LibreLinkUp" : "Medtrum";
                    m.RebuildPages();
                    MessageBox.Show(m, I18n.T("Your {0} account was copied to {1}. Click \"Search\", choose the patient, then \"Save and connect\".", svc, title),
                        "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }));
                btns.Add(new FlatBtn(I18n.T("Remove person"), false, "", delegate
                    {
                        int copies = HistoryIntegrity.Archives(System.IO.Path.GetFileNameWithoutExtension(pc.HistoryFile)).Count;
                        bool archives = true;
                        if (copies == 0)
                        {
                            if (MessageBox.Show(m, I18n.T("Remove {0}? Their settings and history on this PC will be deleted.", title), "GlucoWin", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                        }
                        else
                        {
                            var ans = MessageBox.Show(m, I18n.T("Remove {0}? Their settings and history on this PC will be deleted.", title) + "\n\n"
                                + I18n.T("There are also {0} recovery copies of damaged or unreadable history.\n\nYes: delete the history and the recovery copies.\nNo: delete the history and keep the copies.\nCancel: delete nothing.", copies),
                                "GlucoWin", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button3);
                            if (ans == DialogResult.Cancel) return;
                            archives = ans == DialogResult.Yes;
                        }
                        RemovePerson(pc, archives);
                    }));
                act.Full(Flow(btns.ToArray()));
                if (shareable) act.Note(I18n.T("\"Use the main person's account\" helps if you follow several people with the same account: then press \"Search\" and choose the patient."));
                show();
            }

            var add = p.Section(null);
            add.Full(Flow(
                new FlatBtn(I18n.T("Add person"), true, "", delegate
                {
                    PD.Add(new PersonConfig { Id = HistoryIds.NewUnused(S, PD.Select(x => x.Id)), Name = I18n.T("Person {0}", PD.Count + 1) }); med.Edited();
                    peopleDirty = true;
                    m.RebuildPages();
                }),
                new FlatBtn(I18n.T("Save and connect"), false, "", delegate { ApplyPeople(); })));
            add.Note(I18n.T("You can add as many people as you want. Passwords are stored encrypted with your Windows user."));
            return p;
        }

        // ------------------------------------------------------------------ display
        public Page Display()
        {
            var p = new Page(I18n.T("Display"), I18n.T("Units, target range and colours (window, overlay and tray icon)."));
            var c = p.Section(I18n.T("Values"));
            c.Row(I18n.T("Unit"), null, Cmb(new[] { new UiItem("mg", "mg/dL"), new UiItem("mmol", "mmol/L") }, S.UseMmol ? "mmol" : "mg", v => { S.UseMmol = v == "mmol"; Changed(); m.RebuildPages(); }));
            c.Row(I18n.T("Time format"), I18n.T("For the whole app, the overlay and the clock."), Cmb(new[] { new UiItem("24", I18n.T("24-hour (14:30)")), new UiItem("12", I18n.T("12-hour (2:30 p.m.)")) },
                S.OvClock24 ? "24" : "12", v => { S.OvClock24 = v == "24"; Gl.Use24 = S.OvClock24; Changed(); }));
            c.Row(I18n.T("Also show the other unit"), I18n.T("On the dashboard."), T(S.ShowOtherUnit, v => { S.ShowOtherUnit = v; Changed(); }));
            c.Row(I18n.T("5-minute delta"), I18n.T("If off, the delta per minute is shown."), T(S.FiveMinDelta, v => { S.FiveMinDelta = v; Changed(); }));
            c.Row(I18n.T("Relative time"), I18n.T("\"3 min\" instead of the time of the reading."), T(S.RelativeTime, v => { S.RelativeTime = v; Changed(); }));
            c.Row(I18n.T("Old value after"), I18n.T("After this time the value is shown grey and struck through."), WithUnit(Num(2, 60, S.ObsoleteMin, 0, v => { S.ObsoleteMin = (int)v; Changed(); }), "min"));

            var r = p.Section(I18n.T("Target range"));
            // GW-CALC-02: the minimum must stay below the maximum. A pair that isn't is not saved (the saved range stays as
            // it was) and a message says why; a saved pair that is already invalid is shown, never corrected silently.
            int pendMin = S.TargetMin, pendMax = S.TargetMax;
            Label rangeWarn = null;
            Action applyRange = () =>
            {
                bool ok = Stats.TargetsValid(pendMin, pendMax);
                if (ok && (S.TargetMin != pendMin || S.TargetMax != pendMax)) { S.TargetMin = pendMin; S.TargetMax = pendMax; Changed(); }
                if (rangeWarn != null)
                {
                    rangeWarn.Text = I18n.T("The minimum must be lower than the maximum. This change isn't saved until you correct it.");
                    rangeWarn.Visible = !ok;
                }
            };
            r.Row(I18n.T("Minimum"), null, GlucoseNum(S.TargetMin, 40, 200, v => { pendMin = v; applyRange(); }));
            r.Row(I18n.T("Maximum"), null, GlucoseNum(S.TargetMax, 100, 400, v => { pendMax = v; applyRange(); }));
            bool savedOk = Stats.TargetsValid(S.TargetMin, S.TargetMax);
            rangeWarn = r.LiveNote(savedOk ? "" : I18n.T("The saved target range isn't valid: the minimum isn't lower than the maximum. Correct it here; until then, no range percentages are shown."), Draw.C(S.ColorAlarm));
            rangeWarn.Visible = !savedOk;
            r.Note(I18n.T("The alarm colour is used when glucose is at or below the \"Low\" alarm threshold, or at or above the \"High\" one."));

            var k = p.Section(I18n.T("Colours"));
            k.Row(I18n.T("In range"), null, Sw(S.ColorOk, v => { S.ColorOk = v; Changed(); }));
            k.Row(I18n.T("Out of range"), null, Sw(S.ColorOut, v => { S.ColorOut = v; Changed(); }));
            k.Row(I18n.T("Alarm"), null, Sw(S.ColorAlarm, v => { S.ColorAlarm = v; Changed(); }));
            k.Row(I18n.T("Old value"), null, Sw(S.ColorObsolete, v => { S.ColorObsolete = v; Changed(); }));
            return p;
        }

        // ------------------------------------------------------------------ overlay
        static readonly string[] Preferred = {
            "Segoe UI", "Segoe UI Semibold", "Segoe UI Black", "Segoe UI Variable Display", "Bahnschrift", "Bahnschrift SemiBold", "Bahnschrift Condensed",
            "Arial", "Arial Black", "Arial Narrow", "Impact", "Verdana", "Tahoma", "Trebuchet MS", "Calibri", "Century Gothic", "Franklin Gothic Medium",
            "Gill Sans MT", "Rockwell", "Georgia", "Cambria", "Consolas", "Cascadia Code", "Cascadia Mono", "Courier New", "Lucida Console",
            "OCR A Extended", "Agency FB", "Comic Sans MS", "Segoe Print", "Segoe Script" };

        static UiItem[] fontItems;
        static UiItem[] FontItems()
        {
            if (fontItems != null) return fontItems;
            var installed = new InstalledFontCollection().Families.Select(f => f.Name).ToList();
            var list = new List<UiItem>();
            foreach (var n in Preferred) if (installed.Contains(n)) list.Add(new UiItem(n, n));
            foreach (var n in installed.OrderBy(x => x)) if (!Preferred.Contains(n) && !n.StartsWith("@")) list.Add(new UiItem(n, n));
            fontItems = list.ToArray();
            return fontItems;
        }

        DarkCombo FontCombo(string cur, Action<string> set)
        {
            var c = Cmb(FontItems(), cur, set);
            c.FontPreview = true;
            c.ItemHeight = Theme.S(28);
            c.MaxDropDownItems = 12;
            return c;
        }

        public Page Overlay()
        {
            var p = new Page(I18n.T("Overlay"), I18n.T("The floating indicator shown on top of everything, like an FPS counter."));
            var c = p.Section(I18n.T("Visibility and look"));
            c.Row(I18n.T("Show overlay"), I18n.T("Shortcut: Ctrl+Alt+G."), T(S.OvEnabled, v => { S.OvEnabled = v; Changed(); }));
            c.Row(I18n.T("Adjust mode"), I18n.T("Quick panel with live preview; the overlay can be dragged."), new FlatBtn(I18n.T("Open adjust mode"), true, "", delegate { m.ShowQuick(false); }) { Anchor = AnchorStyles.Right });
            c.Row(I18n.T("Layout"), null, Cmb(new[] { new UiItem("h", I18n.T("Horizontal (one line, FPS style)")), new UiItem("v", I18n.T("Vertical (several lines)")) }, S.OvVertical ? "v" : "h", v => { S.OvVertical = v == "v"; Changed(); }));
            c.Row(I18n.T("Size"), null, Sl(50, 400, S.OvScale, " %", v => { S.OvScale = v; Changed(); }));
            c.Row(I18n.T("Overall opacity"), I18n.T("Transparency of the whole overlay."), Sl(10, 100, S.OvOpacity, " %", v => { S.OvOpacity = v; Changed(); }));
            c.Row(I18n.T("Background opacity"), I18n.T("0 % = numbers only, no box."), Sl(0, 100, S.OvBgOpacity, " %", v => { S.OvBgOpacity = v; Changed(); }));
            c.Row(I18n.T("Rounded corners"), null, Sl(0, 30, S.OvCorner, I18n.T(" px"), v => { S.OvCorner = v; Changed(); }));
            c.Row(I18n.T("Background colour"), null, Sw(S.OvBgColor, v => { S.OvBgColor = v; Changed(); }));
            c.Row(I18n.T("Text colour"), null, Sw(S.OvTextColor, v => { S.OvTextColor = v; Changed(); }));
            c.Row(I18n.T("Colour the value by range"), I18n.T("Green, yellow or red depending on your limits."), T(S.OvColored, v => { S.OvColored = v; Changed(); }));
            c.Row(I18n.T("Dark outline"), I18n.T("Easier to read over games and videos."), T(S.OvOutline, v => { S.OvOutline = v; Changed(); }));

            var f = p.Section(I18n.T("Fonts"));
            f.Row(I18n.T("Numbers (glucose value)"), null, FontCombo(S.OvFont, v => { S.OvFont = v; Changed(); }));
            f.Row(I18n.T("Bold numbers"), null, T(S.OvBold, v => { S.OvBold = v; Changed(); }));
            f.Row(I18n.T("Letters and data (delta, time, IOB...)"), null, FontCombo(S.OvFontText, v => { S.OvFontText = v; Changed(); }));
            f.Row(I18n.T("Bold letters"), null, T(S.OvBoldText, v => { S.OvBoldText = v; Changed(); }));
            f.Row(I18n.T("Clock"), null, FontCombo(S.OvFontClock, v => { S.OvFontClock = v; Changed(); }));
            f.Row(I18n.T("Bold clock"), null, T(S.OvBoldClock, v => { S.OvBoldClock = v; Changed(); }));

            var e = p.Section(I18n.T("What to show"));
            e.Row(I18n.T("Trend arrow"), null, T(S.OvShowArrow, v => { S.OvShowArrow = v; Changed(); }));
            e.Row(I18n.T("Unit"), null, T(S.OvShowUnit, v => { S.OvShowUnit = v; Changed(); }));
            e.Row(I18n.T("Delta"), null, T(S.OvShowDelta, v => { S.OvShowDelta = v; Changed(); }));
            e.Row(I18n.T("Time since last value"), null, T(S.OvShowTime, v => { S.OvShowTime = v; Changed(); }));
            e.Row(I18n.T("Other unit"), null, T(S.OvShowOtherUnit, v => { S.OvShowOtherUnit = v; Changed(); }));
            e.Row(I18n.T("IOB / COB"), I18n.T("If the source provides it."), T(S.OvShowIobCob, v => { S.OvShowIobCob = v; Changed(); }));
            e.Row(I18n.T("Mini chart"), null, T(S.OvShowChart, v => { S.OvShowChart = v; Changed(); }));
            e.Row(I18n.T("Hours in the mini chart"), null, WithUnit(Num(1, 24, S.OvChartHours, 0, v => { S.OvChartHours = (int)v; Changed(); }), "h"));

            var k = p.Section(I18n.T("Clock"));
            k.Row(I18n.T("Show clock"), I18n.T("Shortcut: Ctrl+Alt+R."), T(S.OvShowClock, v => { S.OvShowClock = v; Changed(); }));
            k.Row(I18n.T("24-hour format"), null, T(S.OvClock24, v => { S.OvClock24 = v; Gl.Use24 = v; Changed(); }));
            k.Row(I18n.T("Show seconds"), null, T(S.OvClockSeconds, v => { S.OvClockSeconds = v; Changed(); }));
            k.Row(I18n.T("Clock before the value"), null, T(S.OvClockFirst, v => { S.OvClockFirst = v; Changed(); }));

            var fxItems = OverlayForm.FxKeys.Select(fk => new UiItem(fk, OverlayForm.FxName(fk))).ToArray();
            var fl = p.Section(I18n.T("Animations by glucose level"));
            fl.Note(I18n.T("The overlay animates when glucose crosses the levels you choose. You can combine two animations."));
            fl.Row(I18n.T("What animates"), null, Cmb(new[] { new UiItem("number", I18n.T("Only the glucose number")), new UiItem("all", I18n.T("The whole overlay")) },
                S.OvFxTarget, v => { S.OvFxTarget = v; Changed(); m.TestOverlayFx(S.OvFxHighEnabled ? "high" : "low"); }));
            fl.Row(I18n.T("Animate when glucose is low"), null, T(S.OvFxLowEnabled, v => { S.OvFxLowEnabled = v; Changed(); }));
            fl.Row(I18n.T("Low level: equal to or lower than"), null, GlucoseNum(S.OvFxLowLevel, 40, 180, v => { S.OvFxLowLevel = v; Changed(); }));
            fl.Row(I18n.T("Animation 1"), null, Cmb(fxItems, S.OvFxLow1, v => { S.OvFxLow1 = v; Changed(); m.TestOverlayFx("low"); }));
            fl.Row(I18n.T("Animation 2 (combined)"), null, Cmb(fxItems, S.OvFxLow2, v => { S.OvFxLow2 = v; Changed(); m.TestOverlayFx("low"); }));
            fl.Row(I18n.T("Animation colour"), I18n.T("For Glow and Pulsing colour."), Sw(S.OvFxLowColor, v => { S.OvFxLowColor = v; Changed(); m.TestOverlayFx("low"); }));
            fl.Row(I18n.T("Test"), null, new FlatBtn(I18n.T("Test low glucose animation"), false, "", delegate { m.TestOverlayFx("low"); }) { Anchor = AnchorStyles.Right });
            fl.Row(I18n.T("Animate when glucose is high"), null, T(S.OvFxHighEnabled, v => { S.OvFxHighEnabled = v; Changed(); }));
            fl.Row(I18n.T("High level: equal to or higher than"), null, GlucoseNum(S.OvFxHighLevel, 120, 450, v => { S.OvFxHighLevel = v; Changed(); }));
            fl.Row(I18n.T("Animation 1"), null, Cmb(fxItems, S.OvFxHigh1, v => { S.OvFxHigh1 = v; Changed(); m.TestOverlayFx("high"); }));
            fl.Row(I18n.T("Animation 2 (combined)"), null, Cmb(fxItems, S.OvFxHigh2, v => { S.OvFxHigh2 = v; Changed(); m.TestOverlayFx("high"); }));
            fl.Row(I18n.T("Animation colour"), I18n.T("For Glow and Pulsing colour."), Sw(S.OvFxHighColor, v => { S.OvFxHighColor = v; Changed(); m.TestOverlayFx("high"); }));
            fl.Row(I18n.T("Test"), null, new FlatBtn(I18n.T("Test high glucose animation"), false, "", delegate { m.TestOverlayFx("high"); }) { Anchor = AnchorStyles.Right });
            fl.Row(I18n.T("Intensity"), null, Sl(10, 100, S.OvFxIntensity, " %", v => { S.OvFxIntensity = v; S.Save(); }));
            fl.Row(I18n.T("Speed"), null, Sl(30, 250, S.OvFxSpeed, " %", v => { S.OvFxSpeed = v; S.Save(); }));

            var b = p.Section(I18n.T("Behaviour"));
            b.Row(I18n.T("Flash on alarm"), null, T(S.OvFlash, v => { S.OvFlash = v; Changed(); }));
            var alItems = OverlayForm.AlarmStyles.Select(ak => new UiItem(ak, OverlayForm.AlarmStyleName(ak))).ToArray();
            b.Row(I18n.T("Alarm animation"), I18n.T("How the overlay animates while an alarm sounds or is shown."),
                Cmb(alItems, string.IsNullOrEmpty(S.OvAlarmStyle) ? "flash" : S.OvAlarmStyle, v => { S.OvAlarmStyle = v; Changed(); m.TestOverlayAlarm(v); }));
            b.Row(I18n.T("Test"), null, new FlatBtn(I18n.T("Test alarm animation"), false, "", delegate { m.TestOverlayAlarm(S.OvAlarmStyle); }) { Anchor = AnchorStyles.Right });
            b.Row(I18n.T("Frame style"), null, Cmb(new[] { new UiItem("", I18n.T("Rounded")), new UiItem("mecha", I18n.T("Mecha (cut corners and neon)")) },
                S.OvStyle ?? "", v => { S.OvStyle = v; Changed(); }));
            b.Row(I18n.T("Lock position"), I18n.T("Shortcut: Ctrl+Alt+L."), T(S.OvLocked, v => { S.OvLocked = v; Changed(); }));
            b.Row(I18n.T("Click-through"), I18n.T("The mouse passes through the overlay. Shortcut: Ctrl+Alt+T."), T(S.OvClickThrough, v => { S.OvClickThrough = v; Changed(); }));
            b.Row(I18n.T("Position"), null, new FlatBtn(I18n.T("Back to the top-left corner"), false, delegate { S.OvEnabled = true; Changed(); m.ResetOverlayPosition(); }) { Anchor = AnchorStyles.Right });
            b.Note(I18n.T("Drag the overlay with the mouse. Over the overlay: wheel = opacity, Shift+wheel = background, Ctrl+wheel = size, right click = menu. ")
                + I18n.T("It shows on top of games in \"borderless window\" mode; in exclusive full screen Windows does not allow drawing on top."));
            return p;
        }

        // ------------------------------------------------------------------ appearance
        static readonly string[] BgModes = { "cover", "fit", "stretch", "center", "tile" };
        static readonly string[] BgModeNames = { I18n.T("Cover"), I18n.T("Fit"), I18n.T("Stretch"), I18n.T("Center"), I18n.T("Tile") };

        void Theme2(Action change) { change(); S.UiTheme = "Personalizado"; m.ApplyTheme(); }

        /// <summary>Copies the picked image into the app folder so it survives if the original moves.</summary>
        string ImportImage()
        {
            using (var dlg = new OpenFileDialog { Filter = I18n.T("Images (*.jpg;*.jpeg;*.png;*.bmp;*.gif)|*.jpg;*.jpeg;*.png;*.bmp;*.gif|All|*.*") })
            {
                if (dlg.ShowDialog(m) != DialogResult.OK) return null;
                // read once, checked, and exactly the checked bytes saved under a new name (GW-11)
                try { return Media.ImportImage(dlg.FileName); }
                catch (Exception ex) { MessageBox.Show(m, I18n.T("Could not open the image: ") + ex.Message, "GlucoWin"); return null; }
            }
        }

        /// <summary>Whose history a file stem is, in words.</summary>
        string HistoryOwner(string stem)
        {
            if (stem == HistoryIds.Stem(S.MainHistoryId)) return string.IsNullOrEmpty(S.MainName) ? I18n.T("Main person") : S.MainName;
            var p = S.People.FirstOrDefault(x => x != null && "history_" + x.Id == stem);
            return p != null ? (string.IsNullOrEmpty(p.Name) ? I18n.T("Another person") : p.Name) : I18n.T("Person no longer in the settings");
        }

        static string ProblemReason(string reason)
        {
            switch (reason)
            {
                case "damaged": return I18n.T("parts of the encrypted file were damaged");
                case "unreadable": return I18n.T("the file couldn't be read (different key or Windows account)");
                case "malformed": return I18n.T("invalid rows in the unencrypted file");
                case "key-reset": return I18n.T("set aside when starting with a new key");
                case "context": return I18n.T("the file belonged to another person");
                default: return "?";
            }
        }

        /// <summary>General > Data > Recovery copies (GW-08, GW-09): what is missing from each history and why. The user
        /// marks it as reviewed (the copies stay) or deletes the copies (the histories themselves are never touched).</summary>
        void RecoveryCopies()
        {
            // a history whose deletion record cannot be read is neither shown nor written until the user decides (GW-17)
            foreach (var h in m.HistoryStores().Where(x => x.Item3.DeletionRecordUnreadable).ToList())
            {
                var a = MessageBox.Show(m, I18n.T("The record of a deletion of {0}'s history can't be read. GlucoWin doesn't know whether that history was being deleted, so it doesn't show or change it.\n\nYes: keep the history and show it again.\nNo: delete that history.\nCancel: decide later.", HistoryOwner(h.Item3.StatusName)),
                    "GlucoWin", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button3);
                if (a == DialogResult.Cancel) continue;
                if (a == DialogResult.No && MessageBox.Show(m, I18n.T("Delete {0}'s history from this PC? This can't be undone.", HistoryOwner(h.Item3.StatusName)),
                        "GlucoWin", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) continue;
                var r = h.Item3.ResolveUnknownDeletion(a == DialogResult.Yes);
                if (r == null) MessageBox.Show(m, I18n.T("The deletion record couldn't be changed. Check there's space on the disk and try again."), "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                else if (a == DialogResult.No) m.ShowDeleteResult(r);
                m.RefreshHistoryStatus();
                m.UpdateAll();
            }
            var open = HistoryIntegrity.OpenProblems();
            var stems = new SortedSet<string>(HistoryIntegrity.StemsWithArchives().Concat(open.Keys), StringComparer.Ordinal);
            if (stems.Count == 0)
            {
                MessageBox.Show(m, I18n.T("No recovery copies: no damaged history has been found."), "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var sb = new System.Text.StringBuilder();
            foreach (var s in stems)
            {
                var all = HistoryIntegrity.All(s);
                int copies = HistoryIntegrity.Archives(s).Count, waiting = all.Count(x => !x.Acknowledged);
                sb.Append("• ").Append(HistoryOwner(s)).Append(": ")
                  .Append(I18n.T("{0} recovery copies", copies));
                if (waiting > 0) sb.Append(", ").Append(I18n.T("{0} not reviewed", waiting));
                var reasons = all.Select(x => ProblemReason(x.Reason)).Distinct().ToList();
                if (reasons.Count > 0) sb.Append(" (").Append(string.Join("; ", reasons)).Append(")");
                sb.Append('\n');
            }
            var ans = MessageBox.Show(m, I18n.T("Readings GlucoWin couldn't read. The recovery copies are in GlucoWin's data folder, exactly as they were; the readings that could be read are still in your history.") + "\n\n" + sb
                + "\n" + I18n.T("Yes: mark as reviewed (the copies are kept).\nNo: delete the recovery copies (your history is not touched).\nCancel: change nothing."),
                "GlucoWin", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Information, MessageBoxDefaultButton.Button3);
            if (ans == DialogResult.Cancel) return;
            int failed = 0;
            if (ans == DialogResult.No)
            {
                if (MessageBox.Show(m, I18n.T("Delete the recovery copies? The readings they contain that couldn't be read will be lost."), "GlucoWin",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                foreach (var s in stems) { var r = HistoryIntegrity.DeleteArchives(s); failed += r.Failed + r.Refused; }
            }
            foreach (var s in stems) if (!HistoryIntegrity.Acknowledge(s)) failed++;
            m.RefreshHistoryStatus();
            m.UpdateAll();
            if (failed > 0)
                MessageBox.Show(m, I18n.T("{0} history files couldn't be deleted and are still in GlucoWin's data folder. Close any programs that may be using them and try again.", failed), "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        /// <summary>The history key cannot be used here: the user chooses to start again with a new one (A03). Nothing is
        /// deleted: the old key and the encrypted files are set aside as recovery copies, then GlucoWin restarts.</summary>
        void NewHistoryKey()
        {
            if (MessageBox.Show(m, I18n.T("Start with a new encryption key?\n\nYour current encrypted history files are not deleted: they're set aside as recovery copies, in case you get back the Windows account or the PC where they were created. The history on this PC will start over (recent readings will be downloaded again). GlucoWin will restart."),
                    "GlucoWin", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            try { HistoryCrypto.ResetKey(); }
            catch (Exception ex)
            {
                Log.E("New key: " + Msg.LogMessage(ex));
                MessageBox.Show(m, I18n.T("Could not create the new key:") + " " + ex.Message, "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Program.Restart = true;
            Program.RestartArgs = "/pagina:6";
            m.BeginInvoke(new Action(m.ExitApp));
        }

        /// <summary>A picture GlucoWin saved earlier that neither background uses any more is deleted.</summary>
        void DropImage(string old)
        {
            if (!string.IsNullOrEmpty(old) && old != S.UiBgImage && old != S.OvBgImage) Media.DeleteOwned(old, Media.ImageFolder);
        }

        public Page Appearance()
        {
            var p = new Page(I18n.T("Appearance"), I18n.T("Themes, colours, fonts, backgrounds and animations of the app."));

            var t = p.Section(I18n.T("Theme"));
            var names = Theme.PresetNames.ToList();
            var items = names.Select(n => new UiItem(n, Theme.ShownName(n))).ToList();
            if (!names.Contains(S.UiTheme)) items.Add(new UiItem(S.UiTheme ?? "Personalizado", Theme.ShownName(S.UiTheme ?? "Personalizado")));
            t.Row(I18n.T("Theme"), I18n.T("Choose a theme, then change whatever you like."), Cmb(items.ToArray(), S.UiTheme, v =>
            {
                int i = names.IndexOf(v);
                if (i < 0) return;
                Theme.PickPreset(S, i);
                m.ApplyTheme();
            }));
            t.Full(ThemeStrip());

            var c = p.Section(I18n.T("Colours"));
            c.Row(I18n.T("Accent colour"), I18n.T("Buttons, switches and selection."), Sw(S.UiAccent, v => Theme2(() => S.UiAccent = v)));
            c.Row(I18n.T("Background"), null, Sw(S.UiBg, v => Theme2(() => S.UiBg = v)));
            c.Row(I18n.T("Sidebar"), null, Sw(S.UiSide, v => Theme2(() => S.UiSide = v)));
            c.Row(I18n.T("Cards"), null, Sw(S.UiCard, v => Theme2(() => S.UiCard = v)));
            c.Row(I18n.T("Borders"), null, Sw(S.UiBorder, v => Theme2(() => S.UiBorder = v)));
            c.Row(I18n.T("Fields and buttons"), null, Sw(S.UiInput, v => Theme2(() => S.UiInput = v)));
            c.Row(I18n.T("Text"), null, Sw(S.UiText, v => Theme2(() => S.UiText = v)));
            c.Row(I18n.T("Secondary text"), null, Sw(S.UiDim, v => Theme2(() => S.UiDim = v)));
            var ca = Sl(30, 100, S.UiCardAlpha, " %", v => { S.UiCardAlpha = v; Theme.CardAlpha = Math.Max(30, v * 255 / 100); m.RepaintContent(); });
            ca.Released += delegate { S.Save(); };
            c.Row(I18n.T("Card opacity"), I18n.T("Lower it to see your background image through the cards (glass effect)."), ca);

            var f = p.Section(I18n.T("App font"));
            var fc = FontCombo(S.UiFont, v => { S.UiFont = v; m.ApplyTheme(); });
            f.Row(I18n.T("Font"), I18n.T("For the whole app (overlay numbers are chosen in Overlay)."), fc);
            var fs = Sl(80, 130, S.UiFontScale, " %", v => S.UiFontScale = v);
            fs.Released += delegate { m.ApplyTheme(); };
            f.Row(I18n.T("Text size"), I18n.T("Release the control to apply."), fs);

            var b = p.Section(I18n.T("App background"));
            var bl = new Label { AutoSize = true, ForeColor = Theme.Dim, BackColor = Color.Transparent, Margin = new Padding(0, Theme.S(9), Theme.S(10), 0), MaximumSize = new Size(Theme.S(220), 0),
                Text = string.IsNullOrEmpty(S.UiBgImage) ? I18n.T("No image") : Path.GetFileName(S.UiBgImage) };
            b.Row(I18n.T("Background image"), I18n.T("JPG, PNG, BMP or GIF. It is copied to the GlucoWin folder."), Flow(bl,
                new FlatBtn(I18n.T("Import..."), true, "", delegate
                {
                    string path = ImportImage();
                    if (path == null) return;
                    string old = S.UiBgImage;
                    S.UiBgImage = path;
                    if (S.UiCardAlpha > 90) S.UiCardAlpha = 80;
                    m.ApplyTheme();
                    DropImage(old);
                }),
                new FlatBtn(I18n.T("Remove"), false, delegate { string old = S.UiBgImage; S.UiBgImage = ""; m.ApplyTheme(); DropImage(old); })));
            int mi = Array.IndexOf(BgModes, S.UiBgMode);
            b.Row(I18n.T("Image fit"), null, Cmb(BgModes.Select((k, i) => new UiItem(k, BgModeNames[i])).ToArray(), mi < 0 ? "cover" : S.UiBgMode, v => { S.UiBgMode = v; m.ApplyTheme(); }));
            var dim = Sl(0, 95, S.UiBgDim, " %", v => { S.UiBgDim = v; Theme.BgDim = v; m.RepaintContent(); });
            dim.Released += delegate { S.Save(); };
            b.Row(I18n.T("Darken the image"), I18n.T("So text stays readable on top."), dim);

            var o = p.Section(I18n.T("Overlay background"));
            var ol = new Label { AutoSize = true, ForeColor = Theme.Dim, BackColor = Color.Transparent, Margin = new Padding(0, Theme.S(9), Theme.S(10), 0), MaximumSize = new Size(Theme.S(220), 0),
                Text = string.IsNullOrEmpty(S.OvBgImage) ? I18n.T("No image") : Path.GetFileName(S.OvBgImage) };
            o.Row(I18n.T("Image inside the overlay"), I18n.T("Its transparency follows the overlay's \"Background opacity\"."), Flow(ol,
                new FlatBtn(I18n.T("Import..."), true, "", delegate
                {
                    string path = ImportImage();
                    if (path == null) return;
                    string old = S.OvBgImage;
                    S.OvBgImage = path;
                    if (S.OvBgOpacity < 40) S.OvBgOpacity = 70;
                    ol.Text = Path.GetFileName(path);
                    Changed();
                    DropImage(old);
                }),
                new FlatBtn(I18n.T("Remove"), false, delegate { string old = S.OvBgImage; S.OvBgImage = ""; ol.Text = I18n.T("No image"); Changed(); DropImage(old); })));

            var a = p.Section(I18n.T("Animations"));
            a.Row(I18n.T("Animations"), I18n.T("Transitions between sections, switches, buttons and charts."), T(S.UiAnimations, v => { S.UiAnimations = v; Theme.Apply(S); S.Save(); }));
            a.Row(I18n.T("Speed"), null, Cmb(new[] { new UiItem("60", I18n.T("Slow")), new UiItem("100", I18n.T("Normal")), new UiItem("170", I18n.T("Fast")) },
                S.UiAnimSpeed <= 70 ? "60" : S.UiAnimSpeed >= 150 ? "170" : "100", v => { S.UiAnimSpeed = int.Parse(v); Theme.Apply(S); S.Save(); }));
            a.Row(I18n.T("Animate the glucose value"), I18n.T("The number counts up or down to the new value."), T(S.UiValueAnim, v => { S.UiValueAnim = v; S.Save(); }));
            a.Row(I18n.T("Test"), null, new FlatBtn(I18n.T("See animation"), false, "", delegate { m.Navigate(0); }) { Anchor = AnchorStyles.Right });

            var r = p.Section(I18n.T("Reset"));
            r.Row(I18n.T("Original appearance"), I18n.T("Dark theme, Segoe UI font, no background image."), new FlatBtn(I18n.T("Reset"), false, "", delegate
            {
                Theme.PickPreset(S, 0);
                S.UiFont = "Segoe UI"; S.UiFontScale = 100; S.UiCardAlpha = 100; S.UiBgImage = ""; S.UiBgDim = 55; S.UiBgMode = "cover";
                S.UiAnimations = true; S.UiAnimSpeed = 100;
                m.ApplyTheme();
            }) { Anchor = AnchorStyles.Right });
            return p;
        }

        /// <summary>Row of clickable theme previews.</summary>
        Control ThemeStrip()
        {
            var flow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.TopDown, BackColor = Color.Transparent };
            FlowLayoutPanel row = null;
            for (int i = 0; i < Theme.PresetNames.Length; i++)
            {
                int idx = i;
                var tmp = new AppSettings();
                Theme.LoadPreset(tmp, i);
                var prev = new ThemePreview(tmp, Theme.PresetNames[i], Theme.PresetNames[i] == S.UiTheme);
                prev.Click += delegate { Theme.PickPreset(S, idx); m.ApplyTheme(); };
                if (i % 5 == 0) { row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = Padding.Empty }; flow.Controls.Add(row); }
                row.Controls.Add(prev);
            }
            return flow;
        }

        // ------------------------------------------------------------------ alarms
        public Page Alarms()
        {
            var p = new Page(I18n.T("Alarms"), I18n.T("Alerts with sound, pop-up window and overlay flashing."));
            var g = p.Section(I18n.T("General"));
            g.Note(I18n.T("GlucoWin's alarms are supplementary: they can be late or not sound at all (connection, sound, sleep or Windows settings). Keep your official app's or receiver's alarms on, at night too."));
            g.Row(I18n.T("Alarms enabled"), null, T(S.AlarmsEnabled, v => { S.AlarmsEnabled = v; S.Save(); }));
            g.Row(I18n.T("Notification mode (no sound)"), I18n.T("General setting: switches ALL alarms to animation only (the overlay flashes and the number moves). No sound or popups."), T(S.AlarmSilent, v => { S.AlarmSilent = v; S.Save(); m.RebuildPages(); }));
            g.Row(I18n.T("Quiet period"), I18n.T("No alarms during these hours."), T(S.InactiveEnabled, v => { S.InactiveEnabled = v; S.Save(); }));
            g.Row(I18n.T("From"), null, TimePick(S.InactiveStart, v => { S.InactiveStart = v; S.Save(); }));
            g.Row(I18n.T("To"), null, TimePick(S.InactiveEnd, v => { S.InactiveEnd = v; S.Save(); }));
            g.Row(I18n.T("The \"Very low\" alarm always sounds"), I18n.T("Ignores the quiet period and snooze."), T(S.ForceVeryLow, v => { S.ForceVeryLow = v; S.Save(); }));
            if (S.AlarmSilent) g.Note("⚠ " + I18n.T("General notification mode is on: all alarms are only visual, without sound. Each alarm's alert type is ignored until you turn it off."));
            var modes = new[] { new UiItem("both", I18n.T("Sound and animation")), new UiItem("sound", I18n.T("Sound only")), new UiItem("visual", I18n.T("Animation only (no sound)")) };

            foreach (var type in new[] { AlarmTypes.VeryLow, AlarmTypes.Low, AlarmTypes.High, AlarmTypes.VeryHigh, AlarmTypes.Obsolete, AlarmTypes.Falling, AlarmTypes.Rising })
            {
                var a = S.Alarm(type);
                var c = p.Section(AlarmTypes.Name(type));
                c.Row(I18n.T("Enabled"), null, T(a.Enabled, v => { a.Enabled = v; S.Save(); }));
                c.Row(I18n.T("Alert type"), S.AlarmSilent ? I18n.T("Now: animation only (general notification mode).") : null,
                    Cmb(modes, string.IsNullOrEmpty(a.Mode) ? "both" : a.Mode, v => { a.Mode = v; S.Save(); }));
                switch (type)
                {
                    case AlarmTypes.VeryLow:
                    case AlarmTypes.Low:
                        c.Row(I18n.T("When glucose is equal to or lower than"), null, GlucoseNum(a.Threshold, 40, 150, v => { a.Threshold = v; a.Customized = true; Changed(); })); break;
                    case AlarmTypes.High:
                    case AlarmTypes.VeryHigh:
                        c.Row(I18n.T("When glucose is equal to or higher than"), null, GlucoseNum(a.Threshold, 120, 500, v => { a.Threshold = v; a.Customized = true; Changed(); })); break;
                    case AlarmTypes.Obsolete:
                        c.Row(I18n.T("No new data for"), null, WithUnit(Num(5, 180, a.Threshold, 0, v => { a.Threshold = (int)v; S.Save(); }), "min")); break;
                    case AlarmTypes.Falling:
                        c.Row(I18n.T("Drops at least (in 5 min)"), null, GlucoseNum(a.Threshold, 5, 60, v => { a.Threshold = v; S.Save(); }));
                        c.Row(I18n.T("Only if glucose is lower than or equal to"), null, GlucoseNum(a.Border, 40, 400, v => { a.Border = v; S.Save(); })); break;
                    case AlarmTypes.Rising:
                        c.Row(I18n.T("Rises at least (in 5 min)"), null, GlucoseNum(a.Threshold, 5, 60, v => { a.Threshold = v; S.Save(); }));
                        c.Row(I18n.T("Only if glucose is higher than or equal to"), null, GlucoseNum(a.Border, 40, 400, v => { a.Border = v; S.Save(); })); break;
                }
                c.Row(I18n.T("Repeat every"), I18n.T("While the condition lasts."), WithUnit(Num(1, 240, a.RepeatMin, 0, v => { a.RepeatMin = (int)v; S.Save(); }), "min"));
                c.Row(I18n.T("Sound"), null, SoundPicker(a));
                c.Row(I18n.T("Sound duration"), null, WithUnit(Num(3, 600, a.SoundSec, 0, v => { a.SoundSec = (int)v; S.Save(); }), "s"));
                c.Row(I18n.T("Pop-up window"), null, T(a.Popup, v => { a.Popup = v; S.Save(); }));
                string tt = type;
                c.Row(I18n.T("Test"), null, new FlatBtn(I18n.T("Test alarm"), false, "", delegate { m.TestAlarm(tt); }) { Anchor = AnchorStyles.Right });
            }
            return p;
        }

        static Control TimePick(string val, Action<string> set)
        {
            TimeSpan ts;
            if (!TimeSpan.TryParse(val, out ts)) ts = TimeSpan.Zero;
            var p = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Width = Theme.S(90), Value = DateTime.Today.Add(ts),
                Font = Theme.Base, Anchor = AnchorStyles.Right };
            p.ValueChanged += delegate { set(p.Value.ToString("HH:mm")); };
            return p;
        }

        Control SoundPicker(AlarmConfig a)
        {
            var l = new Label { AutoSize = true, MaximumSize = new Size(Theme.S(200), 0), Margin = new Padding(0, Theme.S(9), Theme.S(10), 0), ForeColor = Theme.Dim, BackColor = Color.Transparent };
            Action upd = () => l.Text = string.IsNullOrEmpty(a.SoundFile) ? I18n.T("Default tone") : Path.GetFileName(a.SoundFile);
            upd();
            return Flow(l,
                new FlatBtn(I18n.T("Choose..."), false, delegate
                {
                    using (var dlg = new OpenFileDialog { Filter = I18n.T("Audio (*.wav;*.mp3;*.wma)|*.wav;*.mp3;*.wma|All|*.*") })
                    {
                        if (dlg.ShowDialog(m) != DialogResult.OK) return;
                        string path;
                        // checked and copied into GlucoWin's folder, so the alarm never depends on a file that can change (GW-11)
                        try { path = Media.ImportSound(dlg.FileName); }
                        catch (Exception ex) { MessageBox.Show(m, I18n.T("Could not use the sound:") + " " + ex.Message, "GlucoWin"); return; }
                        string old = a.SoundFile;
                        a.SoundFile = path; upd(); S.Save();
                        DropSound(old);
                    }
                }),
                new FlatBtn(I18n.T("Default"), false, delegate { string old = a.SoundFile; a.SoundFile = ""; upd(); S.Save(); DropSound(old); }));
        }

        /// <summary>A sound GlucoWin saved earlier that no alarm uses any more is deleted.</summary>
        void DropSound(string old)
        {
            if (!string.IsNullOrEmpty(old) && !S.Alarms.Any(x => x.SoundFile == old)) Media.DeleteOwned(old, Media.SoundFolder);
        }

        // ------------------------------------------------------------------ general
        public Page General()
        {
            var p = new Page(I18n.T("General"), I18n.T("Startup, system tray, shortcuts and data."));
            var lg = p.Section(I18n.T("Language"));
            var det = I18n.Languages.First(l => l[0] == I18n.Detect());
            var langs = new List<UiItem> { new UiItem("", I18n.T("Automatic: Windows language ({0})", det[1])) };
            foreach (var l in I18n.Languages.OrderBy(x => x[1], StringComparer.InvariantCultureIgnoreCase)) langs.Add(new UiItem(l[0], l[1]));
            lg.Row(I18n.T("App language"), I18n.T("GlucoWin will restart to apply the change."), Cmb(langs.ToArray(), S.UiLanguage ?? "", v =>
            {
                if (v == (S.UiLanguage ?? "")) return;
                S.UiLanguage = v;
                S.Save();
                Program.Restart = true;
                Program.RestartArgs = "/pagina:6"; // reopen the window on General, even if it normally starts as overlay only
                m.BeginInvoke(new Action(m.ExitApp));
            }));
            var s = p.Section(I18n.T("Startup"));
            s.Row(I18n.T("Start when the PC starts"), I18n.T("GlucoWin starts with Windows and shows the overlay."), T(S.StartWithWindows, v => { S.StartWithWindows = v; Autostart.Set(v); S.Save(); }));
            s.Row(I18n.T("Open only the overlay at startup"), I18n.T("When you open it yourself, without the main window (at PC startup it always starts minimized)."), T(S.StartMinimized, v => { S.StartMinimized = v; S.Save(); }));
            if (Installer.RunningInstalled)
                s.Note(I18n.T("GlucoWin is installed on this PC. To uninstall it: Windows Settings > Apps > Installed apps > GlucoWin."));
            else
                s.Row(I18n.T("Install on this PC"), I18n.T("Copies GlucoWin to your programs folder, creates shortcuts and adds it to Windows' installed apps."),
                    new FlatBtn(I18n.T("Install"), true, delegate
                    {
                        try { Program.RestartPath = Installer.Install(S); m.BeginInvoke(new Action(m.ExitApp)); }
                        catch (Exception ex) { Log.E("Install: " + Msg.LogDetail(ex)); MessageBox.Show(m, I18n.T("Could not install: ") + ex.Message, "GlucoWin"); }
                    }) { Anchor = AnchorStyles.Right });

            if (Installer.RunningInstalled)
            {
                var up = p.Section(I18n.T("Updates"));
                up.Row(I18n.T("Check for updates once a day"), I18n.T("The first time GlucoWin opens each day, it checks GitHub for a new version and asks you before installing it."), T(S.AutoUpdateCheck, v => { S.AutoUpdateCheck = v; S.Save(); }));
                up.Row(I18n.T("Check for updates now"), I18n.T("Current version: {0}", Program.Version),
                    new FlatBtn(I18n.T("Check"), false, delegate { Updater.Check(m, true); }) { Anchor = AnchorStyles.Right });
            }

            var pb = p.Section(I18n.T("Send to phone (PhoneBox)"));
            pb.Row(I18n.T("Send glucose and alarms to PhoneBox"),
                I18n.T("Shows your glucose on an Android phone connected to the PC. Needs PhoneBox running on this PC; if it isn't, nothing happens."),
                T(S.PhoneBoxEnabled, v =>
                {
                    S.PhoneBoxEnabled = v;
                    S.Save();
                    // GW-22: sent only if, when it goes out, this is still the main engine's current value and PhoneBox is still on
                    var e = m.Engine;
                    var cur = e.Store.Current;
                    if (v && cur != null) PhoneBox.PushReading(S, cur, "glucosa", m.MainSendLabel, () => ReferenceEquals(e, m.Engine) && e.IsLive(cur));
                }));

            var t = p.Section(I18n.T("Notification area"));
            t.Row(I18n.T("The icon shows the glucose value"), I18n.T("Click the icon: adjust mode. Right click: quick menu."), T(S.TrayValueIcon, v => { S.TrayValueIcon = v; Changed(); }));

            var h = p.Section(I18n.T("Global keyboard shortcuts"));
            h.Row(I18n.T("Enable shortcuts"), null, T(S.Hotkeys, v => { S.Hotkeys = v; S.Save(); m.ReRegisterHotkeys(); }));
            h.Note(I18n.T("Ctrl+Alt+G show or hide the overlay  ·  Ctrl+Alt+T click-through  ·  Ctrl+Alt+L lock position  ·  Ctrl+Alt+R clock"));

            var d = p.Section(I18n.T("Data"));
            d.Row(I18n.T("Settings backup"), I18n.T("Passwords are stored encrypted with your Windows user and won't work on another PC."),
                Flow(new FlatBtn(I18n.T("Export..."), false, delegate { Export(); }), new FlatBtn(I18n.T("Import..."), false, delegate { Import(); })));
            d.Row(I18n.T("Data and log folder"), I18n.T("The log (log.txt) helps solve problems. Older versions could save names or messages from the servers: you can delete it whenever you like."),
                Flow(new FlatBtn(I18n.T("Open folder"), false, "\uE838", delegate { Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + Paths.Dir.TrimEnd('\\') + "\"") /* full path (F10) */; }),
                    new FlatBtn(I18n.T("Delete logs"), false, "\uE74D", delegate
                    {
                        if (MessageBox.Show(m, I18n.T("Delete GlucoWin's log (log.txt and log.txt.old)? Your settings and history are not touched."), "GlucoWin", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                        try { Log.DeleteAll(); MessageBox.Show(m, I18n.T("Log deleted."), "GlucoWin"); }
                        catch (Exception ex) { MessageBox.Show(m, I18n.T("Could not delete the log: ") + ex.Message, "GlucoWin"); }
                    })));
            // How long to keep the history: number + days/months/years, or unlimited (minimum 8 days for the 7-day chart and statistics)
            var units = new[] { new UiItem("d", I18n.T("Days")), new UiItem("m", I18n.T("Months")), new UiItem("y", I18n.T("Years")), new UiItem("all", I18n.T("Unlimited")) };
            NumericUpDown keepN = null;
            DarkCombo keepU = null;
            bool keepBusy = false;
            Action keepApply = () =>
            {
                if (keepBusy) return;
                keepBusy = true;
                try
                {
                    string unit = ((UiItem)keepU.SelectedItem).Key;
                    keepN.Minimum = unit == "d" ? 8 : 1;
                    keepN.Visible = unit != "all";
                    if (!m.SetHistoryKeep((int)keepN.Value, unit))
                    {
                        // the user kept the current history: put the controls back
                        keepU.SelectedItem = units.First(u => u.Key == S.HistoryUnit);
                        keepN.Minimum = S.HistoryUnit == "d" ? 8 : 1;
                        keepN.Value = Math.Max(keepN.Minimum, S.HistoryKeep);
                        keepN.Visible = S.HistoryUnit != "all";
                    }
                }
                finally { keepBusy = false; }
            };
            keepN = Num(S.HistoryUnit == "d" ? 8 : 1, 999, Math.Max(S.HistoryUnit == "d" ? 8 : 1, S.HistoryKeep), 0, v => keepApply());
            keepN.Visible = S.HistoryUnit != "all";
            keepU = Cmb(units, S.HistoryUnit, k => keepApply());
            keepU.Width = Theme.S(140);
            d.Row(I18n.T("Keep history for"), I18n.T("Older readings are deleted from this PC. Minimum 8 days."), Flow(keepN, keepU));

            d.Row(I18n.T("Hide when sharing the screen"), I18n.T("Windows tries to keep GlucoWin out of Teams, Zoom, Discord, recordings and screenshots, so nobody sees your glucose by accident. Some capture programs may show it anyway. Turn it off if you want to show it, for example on a live stream.")
                + (ScreenCapture.Failed ? " " + I18n.T("Windows doesn't support this on this PC.") : ""),
                T(S.HideFromCapture, v => { S.HideFromCapture = v; S.Save(); ScreenCapture.Hide = v; ScreenCapture.ApplyAll(); }));

            d.Row(I18n.T("Encrypt history on this PC"), I18n.T("Your readings are saved encrypted with your Windows account and can only be read on this PC. To move them to another computer, use the history backup."),
                T(S.EncryptHistory, v =>
                {
                    S.EncryptHistory = v;
                    S.Save();
                    DataStore.Encrypt = v;
                    int failed = 0;
                    Cursor.Current = Cursors.WaitCursor;
                    foreach (var st in m.HistoryStores()) if (!st.Item3.Convert()) failed++;
                    // GW-21: also the histories no connection uses any more; a folder that could not be listed counts as not done
                    bool listed;
                    foreach (var f in m.InactiveHistoryFiles(out listed))
                    {
                        if (!DataStore.ConvertIdle(f, true)) failed++;
                    }
                    if (!listed) failed++;
                    Cursor.Current = Cursors.Default;
                    if (failed > 0)
                        MessageBox.Show(m, I18n.T("Could not change the history of {0} people. It will be tried again when GlucoWin opens; your readings are kept.", failed), "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    m.RefreshHistoryStatus();
                }));
            // what is really happening, not just what the switch asks for (R-01)
            var hs = new Label { AutoSize = true, MaximumSize = new Size(Theme.S(420), 0), Font = Theme.Small, BackColor = Color.Transparent };
            m.HistoryStatusLabel = hs;
            m.RefreshHistoryStatus();
            d.Row(I18n.T("History status"), null, hs);
            d.Row(I18n.T("Recovery copies"), I18n.T("When part of a history is damaged or can't be read, GlucoWin keeps a copy of the file as it was and doesn't delete it until you decide."),
                new FlatBtn(I18n.T("Review..."), false, delegate { RecoveryCopies(); }) { Anchor = AnchorStyles.Right });
            if (HistoryCrypto.Problem == "key")
                d.Row(I18n.T("Encryption key"), I18n.T("Your history key can't be used with this Windows account (for example, after resetting the Windows password or copying the folder from another PC)."),
                    new FlatBtn(I18n.T("Start with a new key..."), false, delegate { NewHistoryKey(); }) { Anchor = AnchorStyles.Right });
            d.Row(I18n.T("History backup"), I18n.T("Saves every reading of every person in one CSV file. Restore adds the readings that are missing; it never deletes or changes the ones already there."),
                Flow(new FlatBtn(I18n.T("Save backup..."), false, "\uE74E", delegate { BackupHistory(); }),
                    new FlatBtn(I18n.T("Restore..."), false, "\uE777", delegate { RestoreHistory(); })));

            d.Row(I18n.T("Glucose history"), null, new FlatBtn(I18n.T("Delete history"), false, delegate { m.DeleteAllHistory(); }) { Anchor = AnchorStyles.Right });

            if (Beta.PublicBeta)
            {
                // About > Public Beta: readable offline, by keyboard and screen reader (LEG-10)
                var b = p.Section(Beta.Label);
                b.Note(Beta.Notice + "\n\n" + "GlucoWin " + Beta.VersionLabel(Program.Version) + "\n"
                    + I18n.T("Known limitations: glucose services can change or block their connection without notice; readings depend on your connection, your PC and those services; alarms depend on Windows sound and settings. Reports are estimates, not laboratory results.") + "\n"
                    + I18n.T("Support is best effort, in the maintainer's spare time, with no response times and no emergency service.") + "\n"
                    + I18n.T("When reporting a problem, leave out passwords, personal details, glucose readings and screenshots with health information."));
                var bb = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Color.Transparent };
                bb.Controls.Add(new FlatBtn(I18n.T("Known issues"), false, "\uE946", delegate { Open(Beta.KnownIssuesUrl); }));
                bb.Controls.Add(new FlatBtn(I18n.T("Send feedback"), false, "\uED15", delegate { Open(Beta.FeedbackUrl); }));
                b.Full(bb);
                BetaAnchor = b;
            }

            // About > Terms and privacy (LEG-04, LEG-06): the built-in documents work offline
            var legal = p.Section(I18n.T("Terms and privacy"));
            var acc = TermsRecord.For(Legal.Terms);
            DateTime when;
            string accepted = acc != null && DateTime.TryParse(acc.AcceptedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out when)
                ? I18n.T("You accepted version {0} of the Terms ({1}) on {2}.", acc.AgreementVersion, Legal.Terms.LanguageName, when.ToLocalTime().ToString("f"))
                : I18n.T("No acceptance of these Terms is recorded on this PC.");
            legal.Note(accepted + "\n" + I18n.T("The record of your acceptance is kept only on this PC, in GlucoWin's data folder. It is not sent to anyone, is not part of backups or exported settings, and does not identify who accepted."));
            var lb = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Color.Transparent };
            lb.Controls.Add(new FlatBtn(I18n.T("View the Terms"), false, "\uE8A5", delegate { LegalViewer.Open(m, Legal.Terms); }));
            lb.Controls.Add(new FlatBtn(I18n.T("View the Privacy Policy"), false, "\uE72E", delegate { LegalViewer.Open(m, Legal.Privacy); }));
            if (acc != null)
                lb.Controls.Add(new FlatBtn(I18n.T("Save acceptance receipt..."), false, "\uE74E", delegate { SaveReceipt(); }));
            lb.Controls.Add(new FlatBtn(I18n.T("Report a security issue"), false, "\uE72E", delegate { Open("https://github.com/marhgilbm/GlucoWin/security/advisories/new"); }));
            legal.Full(lb);
            if (acc != null)
            {
                var del = new FlatBtn(I18n.T("Delete the acceptance record..."), false, "\uE74D", delegate { DeleteAcceptance(); });
                legal.Row(I18n.T("Acceptance record"), I18n.T("If you delete it, GlucoWin asks you to accept the Terms the next time it starts. Your history and settings don't change."), del);
            }

            // About: the last section of the page
            var a = p.Section(I18n.T("About"));
            a.Note(I18n.T("GlucoWin {0} — Windows version inspired by GlucoDataHandler (pachi81).", Program.Version) + "\n"
                + I18n.T("Forked version of {0}, maintained by {1}.", "Jaam196/GlucoPC", "Marhgil Macuha (" + DonateEmail + ")") + "\n"
                + I18n.T("Supplementary informational display only. Not for diagnosis, treatment decisions, primary monitoring or emergency alerts."));
            // Donations: the title with the button under it, opening the maintainer's PayPal.Me page (no amount filled in)
            var donate = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, BackColor = Color.Transparent };
            donate.Controls.Add(new Label { Text = I18n.T("Support GlucoWin"), AutoSize = true, ForeColor = Theme.Fg, Font = Theme.Base, Margin = new Padding(0, 0, 0, Theme.S(8)), BackColor = Color.Transparent });
            donate.Controls.Add(new FlatBtn(I18n.T("Donate with PayPal"), true, "\uEB51", delegate
            {
                try { Process.Start(DonateUrl); }
                catch (Exception ex) { Log.E("Open PayPal: " + Msg.LogMessage(ex)); }
            }) { Margin = new Padding(0) });
            a.Full(donate);
            AboutAnchor = a;
            return p;
        }

        /// <summary>Where About and Public Beta start on the General page (to scroll there from the badge and tray menu).</summary>
        internal Control AboutAnchor, BetaAnchor;

        static void Open(string url)
        {
            try { Process.Start(url); } catch (Exception ex) { Log.E("Open link: " + ex.GetType().Name); }
        }

        /// <summary>Saves the acceptance receipt where the user chooses: evidence fields only, no health data.</summary>
        void SaveReceipt()
        {
            var a = TermsRecord.For(Legal.Terms);
            if (a == null) return;
            using (var dlg = new SaveFileDialog { Filter = I18n.T("Text") + " (*.txt)|*.txt", FileName = "GlucoWin-terms-receipt.txt" })
            {
                if (dlg.ShowDialog(m) != DialogResult.OK) return;
                try { SafeExport.WriteText(dlg.FileName, TermsRecord.Receipt(a)); }
                catch (ExportRefusedException ex) { MessageBox.Show(m, ex.UserMessage, "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                catch (Exception ex) { MessageBox.Show(m, I18n.T("Could not save: ") + ex.Message, "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        void DeleteAcceptance()
        {
            if (MessageBox.Show(m, I18n.T("Delete the record of your acceptance of the Terms on this PC?\n\nGlucoWin keeps working now, and asks you to accept the Terms the next time it starts. Your history and settings don't change."),
                "GlucoWin", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            try { TermsRecord.Delete(); }
            catch (Exception ex) { MessageBox.Show(m, I18n.T("Could not delete: ") + ex.Message, "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        /// <summary>Saves every person's whole history in one CSV (exact times in UTC), for moving to another PC.</summary>
        void BackupHistory()
        {
            // people not followed right now are only read: a backup never converts, rewrites or moves a history file (GW-10)
            var stores = m.HistoryStores(true);
            // histories no connection uses any more are part of "every history" too (GW-15, GW-17); in the copy they carry an
            // ID no person has, so a restore never puts them back under someone without the user choosing
            var inactive = HistoryIds.Inactive(S);
            foreach (var st in inactive.Names)
            {
                var old = new DataStore { FileName = st + ".csv", ReadOnly = true, NoRetention = true }; // all of it (GW-21)
                old.Load();
                stores.Add(Tuple.Create("prev-" + (st == "history" ? "main" : st.Substring(8)), I18n.T("Earlier history, unused"), old));
            }
            // a store whose file could not be read, or had damaged blocks, does not hold all of the history: say so (GW-02),
            // also when that was found at an earlier start and not reviewed yet (GW-08). GW-21: so is a history whose
            // deletion is unfinished or whose deletion record cannot be read (its files are not read), and a data folder that
            // could not be listed completely (there may be histories that were not even seen)
            int unread = stores.Count(x => x.Item3.FilesUnread || x.Item3.DeletionBlocked) + (inactive.Complete ? 0 : 1), damaged = stores.Sum(x => x.Item3.DamagedAtLoad), malformed = stores.Sum(x => x.Item3.MalformedAtLoad);
            int gaps = stores.Sum(x => HistoryIntegrity.Open(x.Item3.StatusName).Count);
            if (stores.Sum(x => x.Item3.CountBefore(long.MaxValue)) == 0)
            {
                // an empty file is not a backup (GW-08)
                MessageBox.Show(m, I18n.T("There are no readings saved on this PC: no copy was created."), "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            bool partial = unread > 0 || damaged > 0 || malformed > 0 || gaps > 0;
            if (partial)
            {
                var r = new HistoryReader.Result { Unreadable = unread, DamagedLines = damaged, MalformedRows = malformed, KnownGaps = gaps };
                if (MessageBox.Show(m, I18n.T("Part of the history could not be read on this PC: {0}. The copy will be INCOMPLETE. The history files will not be changed.\n\nSave a partial copy anyway?", HistoryExport.Missing(r)),
                    "GlucoWin", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            }
            using (var dlg = new SaveFileDialog { Filter = I18n.T("History") + " (*.csv)|*.csv", Title = I18n.T("Save an UNENCRYPTED copy of the history"),
                FileName = "GlucoWin-backup-" + DateTime.Now.ToString("yyyy-MM-dd") + (partial ? "-partial" : "") + ".csv" })
            {
                if (dlg.ShowDialog(m) != DialogResult.OK) return;
                try
                {
                    var sets = stores.Select(x => Tuple.Create(x.Item1, x.Item2, x.Item3.Range(0, long.MaxValue))).ToList();
                    int n = sets.Sum(x => x.Item3.Count);
                    SafeExport.WriteText(dlg.FileName, HistoryBackup.Build(sets));
                    Log.I("History backup saved: " + n + " readings" + (partial ? ", partial" : ""));
                    MessageBox.Show(m, (partial ? I18n.T("PARTIAL copy saved: {0} readings. The parts of the history that could not be read are missing.", n)
                        : I18n.T("Backup saved: {0} readings.", n)) + "\n\n"
                        + I18n.T("The file is not encrypted: keep it somewhere safe."), "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (ExportRefusedException ex) { MessageBox.Show(m, ex.UserMessage, "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                catch (Exception ex) { MessageBox.Show(m, I18n.T("Could not save the backup: ") + ex.Message, "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        /// <summary>Adds the readings of a backup (or of a GlucoWin CSV export) to the history. Never changes or deletes readings.</summary>
        void RestoreHistory()
        {
            using (var dlg = new OpenFileDialog { Filter = I18n.T("History") + " (*.csv)|*.csv" })
            {
                if (dlg.ShowDialog(m) != DialogResult.OK) return;
                try
                {
                    if (new FileInfo(dlg.FileName).Length > HistoryBackup.MaxBytes) { var em = Msg.T("the file is too large"); throw Msg.Tag(new Exception(em.Shown), em); }
                    HistoryBackup.Parsed p;
                    try { using (var rd = new StreamReader(dlg.FileName, System.Text.Encoding.UTF8, true)) p = HistoryBackup.Parse(rd); }
                    catch (FormatException) { var em = Msg.T("it is not a GlucoWin backup or export"); throw Msg.Tag(new Exception(em.Shown), em); }
                    var stores = m.HistoryStores();
                    string mainLabel = I18n.T("Main person");
                    if (p.Rows.Count == 0) { var em = Msg.T("the file has no valid readings ({0} invalid rows)", p.Invalid); throw Msg.Tag(new Exception(em.Shown), em); }
                    // nothing is written until the user has seen and confirmed where every person's readings go (R-05)
                    var plan = HistoryBackup.Plan(p, stores.Select(x => Tuple.Create(x.Item1, x.Item2)).ToList(), mainLabel);
                    if (!PreviewRestore(m, plan, RestoreTargets(stores, mainLabel))) { Log.I("History restore cancelled"); return; }
                    int skipped, old, added = 0, notSaved = 0, mapped = 0;
                    var groups = HistoryBackup.Assign(p, plan, DataStore.Cutoff(Gl.Now()), out skipped, out old);
                    foreach (var g in groups)
                    {
                        var st = stores[g.Key].Item3;
                        int a = st.Merge(g.Value);
                        mapped += g.Value.Count;
                        // a pending deletion takes nothing in (GW19-T08): those readings are reported as not saved
                        if (a == 0 && st.DeletionBlocked) { notSaved += g.Value.Count; continue; }
                        // only readings that really reached the disk count as restored
                        if (st.Saved) added += a; else notSaved += a;
                    }
                    int already = mapped - added - notSaved;
                    Log.I("History restored: " + added + " new, " + already + " already there, " + notSaved + " not saved, "
                        + skipped + " not restored, " + (p.Invalid + old) + " skipped");
                    m.UpdateAll();
                    m.RefreshHistoryStatus();
                    string msg = I18n.T("Readings restored: {0}. Already there: {1}.", added, already);
                    if (notSaved > 0) msg += "\n" + I18n.T("Readings that couldn't be saved to disk: {0}. Check General > Data > History status and restore again once it's fixed.", notSaved);
                    if (skipped > 0) msg += "\n" + I18n.T("Readings of people you chose not to restore: {0}.", skipped);
                    if (p.Invalid > 0) msg += "\n" + I18n.T("Invalid rows skipped: {0}.", p.Invalid);
                    if (old > 0) msg += "\n" + I18n.T("Readings older than how long you keep history: {0}.", old);
                    MessageBox.Show(m, msg, "GlucoWin", MessageBoxButtons.OK, notSaved > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
                }
                catch (Exception ex) { MessageBox.Show(m, I18n.T("Could not restore: ") + ex.Message, "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        /// <summary>How this PC's histories are named in the restore preview (same order as HistoryStores); people with
        /// the same name are numbered so they can be told apart.</summary>
        internal static List<string> RestoreTargets(List<Tuple<string, string, DataStore>> stores, string mainLabel)
        {
            var l = new List<string>();
            var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < stores.Count; i++)
            {
                string n = (stores[i].Item2 ?? "").Trim();
                string label = i == 0 ? (n != "" ? n + " (" + mainLabel + ")" : mainLabel) : (n != "" ? n : I18n.T("(no name)"));
                int c;
                seen[label] = c = (seen.TryGetValue(label, out c) ? c : 0) + 1;
                l.Add(c > 1 ? label + " (" + c + ")" : label);
            }
            return l;
        }

        /// <summary>Before anything is written: each person in the file, how many readings, and which history they go to.
        /// People that could not be matched for certain must be chosen or left out; Cancel changes nothing.</summary>
        internal static bool PreviewRestore(IWin32Window owner, List<HistoryBackup.Source> plan, List<string> targets)
        {
            using (var f = new Form { Text = I18n.T("Restore history"), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent, AutoScaleMode = AutoScaleMode.Font, Font = SystemFonts.MessageBoxFont,
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(12) })
            {
                var outer = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill };
                outer.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(0, 0, 0, 10),
                    Text = I18n.T("Choose whose readings these are. Nothing changes until you click Restore.") });
                var grid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0) };
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 310));
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250));
                var combos = new List<ComboBox>();
                var ok = new Button { Text = I18n.T("Restore"), AutoSize = true, DialogResult = DialogResult.OK };
                Action check = () => ok.Enabled = combos.All(c => !(c.SelectedItem is ChooseItem));
                foreach (var s in plan)
                {
                    string who = s.Name == null ? I18n.T("All readings in the file") : (s.Name.Trim() != "" ? s.Name.Trim() : I18n.T("(no name)"));
                    string text = who + "\n" + I18n.T("{0} readings", s.Count);
                    if (s.NameDiffers) text += "\n" + I18n.T("Same person ID, but on this PC the name is \"{0}\".", targets[s.Dest]);
                    grid.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(296, 0), Text = text, Margin = new Padding(0, 4, 12, 10),
                        ForeColor = s.NameDiffers ? Color.FromArgb(0xB0, 0x5A, 0x00) : SystemColors.ControlText });
                    var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240, Margin = new Padding(0, 4, 0, 10), Tag = s };
                    if (s.Dest == HistoryBackup.Choose) cb.Items.Add(new ChooseItem());
                    cb.Items.Add(I18n.T("Don't restore"));
                    foreach (var t in targets) cb.Items.Add(t);
                    cb.SelectedIndex = s.Dest == HistoryBackup.Choose ? 0 : s.Dest + 1 + (cb.Items[0] is ChooseItem ? 1 : 0);
                    cb.SelectedIndexChanged += delegate { check(); };
                    combos.Add(cb);
                    grid.Controls.Add(cb);
                }
                // a long list scrolls instead of growing past the screen
                var scroll = new Panel { AutoScroll = true, Margin = new Padding(0) };
                scroll.Controls.Add(grid);
                Action fit = () =>
                {
                    var pref = grid.GetPreferredSize(Size.Empty);
                    scroll.Size = new Size(pref.Width + SystemInformation.VerticalScrollBarWidth + 4, Math.Min(pref.Height + 2, Theme.S(380)));
                };
                fit();
                f.Load += delegate { fit(); }; // again once fonts are scaled for the screen
                outer.Controls.Add(scroll);
                var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0) };
                var cancel = new Button { Text = I18n.T("Cancel"), AutoSize = true, DialogResult = DialogResult.Cancel };
                buttons.Controls.Add(cancel);
                buttons.Controls.Add(ok);
                outer.Controls.Add(buttons);
                f.Controls.Add(outer);
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                check();
                if (f.ShowDialog(owner) != DialogResult.OK) return false;
                foreach (var cb in combos)
                {
                    var s = (HistoryBackup.Source)cb.Tag;
                    int i = cb.SelectedIndex - (cb.Items[0] is ChooseItem ? 1 : 0); // 0 = not restored, 1.. = histories
                    s.Dest = i <= 0 ? HistoryBackup.Skip : i - 1;
                }
                return plan.All(s => s.Dest != HistoryBackup.Choose);
            }
        }

        /// <summary>The "choose" placeholder in the restore preview; Restore stays disabled while one is selected.</summary>
        sealed class ChooseItem { public override string ToString() { return I18n.T("— Choose —"); } }

        void Export()
        {
            using (var dlg = new SaveFileDialog { Filter = I18n.T("GlucoWin settings") + " (*.json)|*.json", FileName = "GlucoWin-config.json" })
                if (dlg.ShowDialog(m) == DialogResult.OK)
                {
                    try
                    {
                        S.Save();
                        // never sign-in details, sessions or patient IDs in a file meant to be kept or shared (E06)
                        SafeExport.Write(dlg.FileName, new System.Text.UTF8Encoding(false).GetBytes(SettingsTransfer.ForExport(S)));
                        MessageBox.Show(m, I18n.T("Settings saved. For security, the copy doesn't include user names, passwords, patients or sign-in details inside server addresses: you'll need to enter them again after importing it."), "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (ExportRefusedException ex) { MessageBox.Show(m, ex.UserMessage, "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                    catch (Exception ex) { MessageBox.Show(m, I18n.T("Could not save: ") + ex.Message, "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                }
        }

        /// <summary>The most an imported settings file may be: anything larger is refused without reading it all.</summary>
        internal const int MaxImportBytes = 5 * 1024 * 1024;

        /// <summary>Reads a settings file once, at most MaxImportBytes (GW-16): exactly the bytes checked are the ones used.</summary>
        internal static string ReadImport(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var buf = new byte[MaxImportBytes + 1];
                int n = 0, k;
                while (n < buf.Length && (k = fs.Read(buf, n, buf.Length - n)) > 0) n += k;
                if (n > MaxImportBytes) { var em = Msg.T("file too large"); throw Msg.Tag(new InvalidDataException(em.Shown), em); }
                return new System.Text.UTF8Encoding(false, true).GetString(buf, 0, n).TrimStart('\uFEFF');
            }
        }

        void Import()
        {
            // unapplied connection changes are never applied or carried over by an import (GW-16)
            if (HasDrafts && MessageBox.Show(m, I18n.T("There are unapplied connection changes. If you import settings, they're discarded.\n\nContinue?"),
                    "GlucoWin", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            using (var dlg = new OpenFileDialog { Filter = I18n.T("GlucoWin settings") + " (*.json)|*.json" })
            {
                if (dlg.ShowDialog(m) != DialogResult.OK) return;
                SettingsTransfer.Plan plan;
                try
                {
                    // an imported file is untrusted: read once, size-limited; every value that becomes a server or file name is checked
                    plan = SettingsTransfer.Prepare(ReadImport(dlg.FileName), S, f => DataStore.HistoryExists(f));
                }
                catch (Exception ex) { MessageBox.Show(m, I18n.T("Invalid file: ") + ex.Message, "GlucoWin"); return; }

                // the plan, always shown: which histories continue, which start empty, what is left out (GW-16)
                var lines = new List<string>();
                if (plan.NewMainHistory)
                    lines.Add(I18n.T("The main person starts a new history, because GlucoWin can't check that the imported connection is the same account. The current history is kept on this PC, unused."));
                if (plan.NewIds > 0)
                    lines.Add(I18n.T("{0} people start a new history, because GlucoWin can't check that they're the same account as now. Their current histories are kept on this PC.", plan.NewIds));
                if (plan.KeptBindings > 0)
                    lines.Add(I18n.T("{0} connections keep their current history: they're the same account and server as now.", plan.KeptBindings));
                if (plan.Unresolved > 0)
                    lines.Add(I18n.T("{0} connections have no user name: they don't connect until you enter it in Data source or People.", plan.Unresolved));
                string msg = lines.Count > 0 ? string.Join("\n\n", lines) + "\n\n" : "";
                if (plan.Sensitive.Count > 0)
                    msg += I18n.T("These settings make GlucoWin less private:") + "\n• " + string.Join("\n• ", plan.Sensitive) + "\n\n";
                if (plan.Dropped.Count > 0)
                    msg += I18n.T("For security, this isn't imported (you can choose it again afterwards):") + "\n• " + string.Join("\n• ", plan.Dropped.Distinct()) + "\n\n";
                if (MessageBox.Show(m, msg + I18n.T("Import the settings?"), "GlucoWin", MessageBoxButtons.YesNo,
                        plan.Sensitive.Count > 0 || plan.NewMainHistory || plan.NewIds > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    return;

                // no connection may write with the old settings while the new ones are saved, and nothing saves the old
                // settings over the imported ones afterwards (GW-16): drafts dropped, settings frozen, connections stopped
                DiscardDrafts();
                S.Frozen = true;
                try { m.Engine.Stop(); } catch { }
                m.StopPeople();
                try
                {
                    // exactly the checked and corrected settings are saved, not the file's own text (B15), in one atomic
                    // swap, never through a link; the current settings are kept as settings.json.bak. A failure leaves the
                    // current settings exactly as they were.
                    Paths.WriteAtomic(AppSettings.FilePath, new System.Text.UTF8Encoding(false).GetBytes(Json.Ser(plan.Settings)), AppSettings.FilePath + ".bak");
                    if (plan.AlarmChanges != null) Log.I("Settings import: " + AlarmMigration.Describe(plan.AlarmChanges)); // ALM-03: only once saved
                }
                catch (Exception ex)
                {
                    S.Frozen = false;
                    m.ReplaceMainEngine();
                    m.RebuildPeople();
                    MessageBox.Show(m, I18n.T("Could not save: ") + ex.Message, "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                MessageBox.Show(m, I18n.T("Settings imported. GlucoWin will restart."), "GlucoWin");
                Program.Restart = true;
                Program.RestartArgs = "/pagina:6"; // reopen the window on General, even if it normally starts as overlay only
                m.ExitApp();
            }
        }
    }
}
