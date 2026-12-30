using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GlucoPC
{
    /// <summary>v2.10.10: the print preview shared by the History, Statistics and Reports cards and the Doctor Visit Report.
    /// Options at the left, the white page at the right, the page position, Cancel, Print and Save PDF at the bottom. Every
    /// change of options makes a new revision from a new snapshot; Print and Save PDF output exactly the revision shown,
    /// after checking that the Dashboard still shows the same person, history and selection (before and after Windows'
    /// own dialogs). Nothing here is saved: a name typed for one report is gone when the window closes.</summary>
    sealed class ExportDialog : Form
    {
        internal const string StaleTextKey = "The person, the history or the Dashboard selection changed. Close this window and open it again to export the current data.";
        internal static string StaleText { get { return I18n.T(StaleTextKey); } }

        readonly ExportTarget target;
        readonly Func<ExportOptions, ExportDoc> build;
        readonly Func<ExportTarget> current;
        readonly ExportOptions opt = new ExportOptions();
        ExportDoc doc;
        int page;
        Bitmap shown; int shownPage = -1; ExportDoc shownDoc;
        readonly System.Windows.Forms.Timer rebuild = new System.Windows.Forms.Timer(), watch = new System.Windows.Forms.Timer();
        CancellationTokenSource job;
        bool stale, closing;
        // VR-02: every change of options is a new revision at once; output only for the revision on screen
        int revision;
        bool pending = true;
        string builtName;

        /// <summary>VR-02/05: Windows' own dialogs and the printer, behind a narrow boundary (tests replace them).</summary>
        internal Func<ExportDoc, string, string> AskSaveFile;
        internal Action<string, bool> Say;
        internal IPrintHost Printer = new WinPrintHost();

        // controls
        readonly Panel side = new Panel(), bar = new Panel();
        readonly FlowLayoutPanel flow = new FlowLayoutPanel();
        readonly PreviewBox preview = new PreviewBox();
        ComboBox period, paper;
        DateField startPick, endPick;
        Label periodDates, periodError, pagesLabel, status, pageLabel, personLabel, warnLabel;
        TextBox nameBox;
        CheckBox hideName, cStats, cCompare, cHistory, cAgp, cRaw, cGloss;
        Button prev, next, cancel, print, save;
        Panel customRow;

        public ExportDialog(ExportTarget target, Func<ExportOptions, ExportDoc> build, Func<ExportTarget> current)
        {
            this.target = target; this.build = build; this.current = current;
            AskSaveFile = DefaultAskSaveFile;
            Say = (text, warn) => MessageBox.Show(this, text, "GlucoWin", MessageBoxButtons.OK, warn ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            opt.Letter = ReportPdf.Letter(System.Globalization.CultureInfo.CurrentCulture);
            opt.CustomEnd = DateTime.Today; opt.CustomStart = DateTime.Today.AddDays(-13);
            Text = Title(target.Kind);
            AccessibleName = Text;
            Font = Theme.Base;
            BackColor = Theme.Bg; ForeColor = Theme.Fg;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            KeyPreview = true;
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(Theme.S(1180), wa.Width - Theme.S(40)), Math.Min(Theme.S(760), wa.Height - Theme.S(40)));
            MinimumSize = new Size(Math.Min(Theme.S(520), wa.Width), Math.Min(Theme.S(440), wa.Height));
            BuildOptions();
            BuildBar();
            preview.AccessibleName = I18n.T("Print preview");
            preview.AccessibleRole = AccessibleRole.Graphic;
            preview.TabStop = true;
            preview.MouseWheel += (s, e) => Go(page + (e.Delta < 0 ? 1 : -1));
            preview.Paint += PaintPreview;
            Controls.Add(preview); Controls.Add(side); Controls.Add(bar);
            CancelButton = cancel;
            rebuild.Interval = 150;
            rebuild.Tick += delegate { FlushPending(); };
            watch.Interval = 1000;
            watch.Tick += delegate { CheckStale(); };
            Load += delegate { Theme.DarkTitle(this); Rebuild(); watch.Start(); };
            Resize += delegate { Arrange(); };
            FormClosing += OnClosingDialog;
        }

        static string Title(ExportKind k)
        {
            switch (k)
            {
                case ExportKind.History: return I18n.T("History") + " \u2013 " + I18n.T("Print preview");
                case ExportKind.Statistics: return I18n.T("Statistics") + " \u2013 " + I18n.T("Print preview");
                case ExportKind.Report: return I18n.T("Reports") + " \u2013 " + I18n.T("Print preview");
                default: return I18n.T("Doctor Visit Report");
            }
        }

        // ------------------------------------------------------------------ options

        Label Head(string text)
        {
            return new Label { Text = text, AutoSize = true, Font = Theme.Section, ForeColor = Theme.Fg, Margin = new Padding(0, Theme.S(14), 0, Theme.S(4)) };
        }

        Label Note(string text)
        {
            return new Label { Text = text, AutoSize = true, Font = Theme.Small, ForeColor = Theme.Dim, Margin = new Padding(0, Theme.S(2), 0, 0) };
        }

        CheckBox Check(string text, bool on, Action<bool> set)
        {
            var c = new ReadableCheckBox { Text = text, Checked = on, AutoSize = true, ForeColor = Theme.Fg, BackColor = Theme.Bg, Font = Theme.Base, Margin = new Padding(0, Theme.S(4), 0, 0), AccessibleName = text };
            c.CheckedChanged += delegate { set(c.Checked); Changed(); };
            return c;
        }

        ComboBox Combo(string name)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Theme.Input, ForeColor = Theme.Fg, Font = Theme.Base, AccessibleName = name, Margin = new Padding(0, Theme.S(2), 0, 0) };
            return c;
        }

        void BuildOptions()
        {
            side.AutoScroll = true;
            side.BackColor = Theme.Bg;
            flow.FlowDirection = FlowDirection.TopDown;
            flow.WrapContents = false;
            flow.AutoSize = true;
            flow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            // EP-08: the options column is docked to the panel's visible width (after a vertical scroll bar), so it is never
            // wider than what shows and the panel never scrolls sideways; its contents are fitted to that width whenever it
            // changes (FitOptions). Before, the first layout ran before the notes were wrapped and left a stale sideways range.
            flow.Dock = DockStyle.Top;
            flow.Padding = new Padding(Theme.S(18), Theme.S(6), Theme.S(18), Theme.S(6));
            flow.BackColor = Theme.Bg;
            flow.SizeChanged += delegate { FitOptions(); };
            side.Controls.Add(flow);

            if (target.Multi)
            {
                personLabel = new Label { Text = I18n.T("Person:") + " " + target.PersonName, AutoSize = true, Font = Theme.Bold, ForeColor = Theme.Fg, Margin = new Padding(0, Theme.S(12), 0, 0) };
                personLabel.AccessibleName = personLabel.Text;
                flow.Controls.Add(personLabel);
            }
            // VR-03: the selected history's warning, as the report shows it
            warnLabel = new Label { AutoSize = true, Font = Theme.Bold, ForeColor = Color.FromArgb(229, 57, 53), Visible = false, Margin = new Padding(0, Theme.S(12), 0, 0) };
            flow.Controls.Add(warnLabel);

            flow.Controls.Add(Head(I18n.T("Report period")));
            // the cards' previews start with the card's own selection; a period chosen here changes only this export
            DateTime today = target.Today == DateTime.MinValue ? DateTime.Today : target.Today.Date;
            if (target.Kind == ExportKind.History || target.Kind == ExportKind.Statistics)
            {
                opt.SpanHours = target.Kind == ExportKind.History ? target.HistoryHours : target.StatsHours;
                opt.SpanCustom = false;
                // EP-01: the card's ranges plus custom dates (last), which start as the calendar dates the card's range covers
                var ranges = target.Ranges ?? new int[0];
                if (target.RangeNames == null || target.RangeNames.Length != ranges.Length) ranges = new int[0];
                long nowMs = Gl.Now();
                var cardFrom = ExportPeriods.SpanFrom(target.Kind, opt.SpanHours, nowMs, target.Store != null ? target.Store.FirstTime : 0);
                opt.CustomStart = Gl.Local(cardFrom).Date; opt.CustomEnd = today;
                period = Combo(I18n.T("Report period"));
                foreach (var n in ranges.Length > 0 ? target.RangeNames : new string[0]) period.Items.Add(n);
                period.Items.Add(I18n.T("Custom dates"));
                period.SelectedIndex = ranges.Length > 0 ? Array.IndexOf(ranges, opt.SpanHours) : -1;
                period.SelectedIndexChanged += delegate
                {
                    if (period.SelectedIndex < 0) return;
                    opt.SpanCustom = period.SelectedIndex >= ranges.Length;
                    if (!opt.SpanCustom) opt.SpanHours = ranges[period.SelectedIndex];
                    customRow.Visible = opt.SpanCustom;
                    Changed();
                };
                flow.Controls.Add(period);
                AddCustomRow(false);
            }
            else if (target.Kind == ExportKind.Report && target.ReportView == 0)
            {
                // Readings by day: one day
                ExportPeriods.ReportDefaults(opt, target, today);
                startPick = Picker(I18n.T("Date"), opt.CustomEnd, v => { opt.CustomStart = v; opt.CustomEnd = v; });
                flow.Controls.Add(startPick);
            }
            else
            {
                if (target.Kind == ExportKind.Report) ExportPeriods.ReportDefaults(opt, target, today);
                period = Combo(I18n.T("Report period"));
                foreach (int d in ExportOptions.Presets) period.Items.Add(I18n.T("{0} days", d));
                period.Items.Add(I18n.T("Custom dates"));
                period.SelectedIndex = opt.PeriodDays > 0 ? Array.IndexOf(ExportOptions.Presets, opt.PeriodDays) : period.Items.Count - 1;
                period.SelectedIndexChanged += delegate
                {
                    opt.PeriodDays = period.SelectedIndex < ExportOptions.Presets.Length ? ExportOptions.Presets[period.SelectedIndex] : 0;
                    customRow.Visible = opt.PeriodDays == 0;
                    Changed();
                };
                flow.Controls.Add(period);
                AddCustomRow(opt.PeriodDays == 0);
            }
            periodDates = new Label { AutoSize = true, ForeColor = Theme.Fg, Margin = new Padding(0, Theme.S(6), 0, 0) };
            flow.Controls.Add(periodDates);
            if (target.Kind != ExportKind.Visit) flow.Controls.Add(Note(I18n.T("Starts with what the Dashboard card shows. Changing it here doesn't change the card.")));
            periodError = new Label { AutoSize = true, ForeColor = Color.FromArgb(229, 57, 53), Visible = false, Margin = new Padding(0, Theme.S(4), 0, 0) };
            flow.Controls.Add(periodError);

            if (!target.Multi)
            {
                flow.Controls.Add(Head(I18n.T("Name on report (optional)")));
                nameBox = new TextBox { BackColor = Theme.Input, ForeColor = Theme.Fg, BorderStyle = BorderStyle.FixedSingle, Font = Theme.Base, AccessibleName = I18n.T("Name on report (optional)") };
                nameBox.TextChanged += delegate { opt.Name = nameBox.Text; Changed(); };
                flow.Controls.Add(nameBox);
                flow.Controls.Add(Note(I18n.T("Only for this report. Leave blank to omit.")));
            }

            if (target.Kind == ExportKind.Visit)
            {
                flow.Controls.Add(Head(I18n.T("Report sections")));
                cStats = Check(I18n.T("Statistics summary"), opt.Stats, v => { opt.Stats = v; cCompare.Enabled = v; });
                cCompare = Check(I18n.T("Compare previous period"), opt.Compare, v => opt.Compare = v);
                cCompare.Margin = new Padding(Theme.S(20), Theme.S(4), 0, 0);
                cHistory = Check(I18n.T("History graph"), opt.History, v => opt.History = v);
                CheckBox agpData = null;
                cAgp = Check(I18n.T("Daily patterns (AGP)"), opt.Agp, v => { opt.Agp = v; agpData.Enabled = v; });
                // AGP-01: its own Include data, like the charts below: unticked at first, only with AGP ticked
                agpData = Check(I18n.T("Include data"), opt.AgpData, on => opt.AgpData = on);
                agpData.Margin = new Padding(Theme.S(20), Theme.S(4), 0, 0);
                agpData.AccessibleName = cAgp.Text + ": " + agpData.Text;
                agpData.Enabled = cAgp.Checked;
                flow.Controls.AddRange(new Control[] { cStats, cCompare, cHistory, cAgp, agpData });
                // the Reports card's other charts, each on its own page, none ticked at first
                foreach (int view in ExportOptions.VisitViews)
                {
                    int v0 = view;
                    string name = MainForm.DayViewName(v0);
                    CheckBox data = null;
                    var chart = Check(name, opt.HasView(v0), on => { opt.SetView(v0, on); data.Enabled = on; });
                    // Include data: the chart's table after it, unticked at first, only with its chart ticked
                    data = Check(I18n.T("Include data"), (opt.DataViews & (1 << v0)) != 0, on => opt.SetData(v0, on));
                    data.Margin = new Padding(Theme.S(20), Theme.S(4), 0, 0);
                    data.AccessibleName = name + ": " + data.Text;
                    data.Enabled = chart.Checked;
                    flow.Controls.Add(chart);
                    flow.Controls.Add(data);
                }
            }

            if (target.Multi)
            {
                flow.Controls.Add(Head(I18n.T("Privacy")));
                hideName = Check(I18n.T("Hide person’s name"), false, v => opt.HideName = v);
                flow.Controls.Add(hideName);
            }

            flow.Controls.Add(Head(I18n.T("Optional pages")));
            cRaw = Check(I18n.T("Raw readings"), false, v => opt.Raw = v);
            cGloss = Check(I18n.T("Glossary of terms"), false, v => opt.Glossary = v);
            flow.Controls.Add(cRaw); flow.Controls.Add(cGloss);

            flow.Controls.Add(Head(I18n.T("Paper")));
            paper = Combo(I18n.T("Paper"));
            paper.Items.Add(I18n.T("Letter")); paper.Items.Add("A4");
            paper.SelectedIndex = opt.Letter ? 0 : 1;
            paper.SelectedIndexChanged += delegate { opt.Letter = paper.SelectedIndex == 0; Changed(); };
            flow.Controls.Add(paper);

            pagesLabel = new Label { AutoSize = true, ForeColor = Theme.Dim, Margin = new Padding(0, Theme.S(16), 0, Theme.S(12)) };
            flow.Controls.Add(pagesLabel);
        }

        /// <summary>The custom Start and End dates (themed calendar, days with readings marked, the chosen range shaded),
        /// shown when Custom dates is chosen; the dates stay when another period is chosen and come back with Custom dates.</summary>
        void AddCustomRow(bool visible)
        {
            customRow = new Panel { AutoSize = true, Visible = visible, Margin = new Padding(0, Theme.S(6), 0, 0), BackColor = Theme.Bg };
            var cf = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, BackColor = Theme.Bg };
            startPick = Picker(I18n.T("Start date"), opt.CustomStart, v => opt.CustomStart = v);
            endPick = Picker(I18n.T("End date"), opt.CustomEnd, v => opt.CustomEnd = v);
            opt.CustomStart = startPick.Value; opt.CustomEnd = endPick.Value;
            cf.Controls.Add(Note(I18n.T("Start date"))); cf.Controls.Add(startPick);
            cf.Controls.Add(Note(I18n.T("End date"))); cf.Controls.Add(endPick);
            customRow.Controls.Add(cf);
            flow.Controls.Add(customRow);
        }

        /// <summary>Custom dates are the chosen period (History and Statistics: the Custom dates item; the others: no preset).</summary>
        bool CustomOn { get { return target.Kind == ExportKind.History || target.Kind == ExportKind.Statistics ? opt.SpanCustom : opt.PeriodDays == 0; } }

        /// <summary>A date in the theme's colours, like the Reports card's (Windows' own date picker ignores the theme); the
        /// calendar marks the days with readings and shades the custom dates.</summary>
        DateField Picker(string name, DateTime value, Action<DateTime> set)
        {
            var p = new DateField(name, value) { MaxDate = DateTime.Today, MinDate = new DateTime(2000, 1, 1) };
            p.Marked = () => target.Store != null ? target.Store.Range(0, long.MaxValue).Select(v => Gl.Local(v.Time).Date).Distinct().ToList() : new List<DateTime>();
            p.Range = () => endPick != null && CustomOn ? Tuple.Create(opt.CustomStart, opt.CustomEnd) : null;
            p.ValueChanged += delegate { set(p.Value); Changed(); };
            return p;
        }

        void BuildBar()
        {
            bar.BackColor = Theme.Side;
            prev = TermsDialog.Btn("\u2039", false); prev.AccessibleName = I18n.T("Previous page");
            next = TermsDialog.Btn("\u203a", false); next.AccessibleName = I18n.T("Next page");
            prev.Click += delegate { Go(page - 1); };
            next.Click += delegate { Go(page + 1); };
            pageLabel = new Label { AutoSize = true, ForeColor = Theme.Fg, BackColor = Theme.Side };
            status = new Label { AutoSize = true, ForeColor = Theme.Dim, BackColor = Theme.Side };
            cancel = TermsDialog.Btn(I18n.T("Cancel"), false);
            print = TermsDialog.Btn(I18n.T("Print…"), false);
            save = TermsDialog.Btn(I18n.T("Save PDF…"), true);
            cancel.Click += delegate { if (job != null) job.Cancel(); else Close(); };
            print.Click += delegate { RequestPrint(); };
            save.Click += delegate { RequestSave(); };
            foreach (var tip in new[] { Tuple.Create((Control)prev, I18n.T("Previous page")), Tuple.Create((Control)next, I18n.T("Next page")) })
                new ToolTip().SetToolTip(tip.Item1, tip.Item2);
            bar.Controls.AddRange(new Control[] { prev, pageLabel, next, status, cancel, print, save });
        }

        /// <summary>Wide: options at the left, the page at the right. Narrow or short: options above, the page below. The bar's
        /// buttons are always visible (a second row when needed).</summary>
        void Arrange()
        {
            if (bar == null || save == null) return;
            int w = ClientSize.Width, h = ClientSize.Height, pad = Theme.S(12);
            // the bar: paging at the left, the actions at the right; on two rows when they don't fit on one
            int bh = Math.Max(save.Height, prev.Height) + 2 * pad;
            int actionsW = cancel.Width + print.Width + save.Width + Theme.S(16) + pad;
            int pagingW = prev.Width + next.Width + pageLabel.Width + Theme.S(24) + pad;
            bool twoRows = actionsW + pagingW + status.Width > w;
            int barH = twoRows ? 2 * bh - pad : bh;
            bar.SetBounds(0, h - barH, w, barH);
            int y1 = pad, y2 = twoRows ? bh - pad / 2 : pad;
            prev.Location = new Point(pad, y1);
            pageLabel.Location = new Point(prev.Right + Theme.S(8), y1 + (prev.Height - pageLabel.Height) / 2);
            next.Location = new Point(pageLabel.Right + Theme.S(8), y1);
            status.Location = new Point(next.Right + Theme.S(16), y1 + (prev.Height - status.Height) / 2);
            save.Location = new Point(w - pad - save.Width, y2);
            print.Location = new Point(save.Left - Theme.S(8) - print.Width, y2);
            cancel.Location = new Point(print.Left - Theme.S(8) - cancel.Width, y2);
            if (twoRows) status.Location = new Point(pad, y2 + (save.Height - status.Height) / 2);
            if (twoRows && cancel.Left < status.Right) status.Visible = false; else status.Visible = true;
            int avail = h - barH;
            int sideW = Theme.S(310);
            bool stacked = w < Theme.S(760);
            if (!stacked)
            {
                side.SetBounds(0, 0, sideW, avail);
                preview.SetBounds(sideW, 0, w - sideW, avail);
            }
            else
            {
                int sh = Math.Max(Theme.S(120), avail * 45 / 100);
                side.SetBounds(0, 0, w, sh);
                preview.SetBounds(0, sh, w, avail - sh);
            }
            FitOptions();
            preview.Invalidate();
        }

        int fittedTo = -1;
        bool fitting;

        /// <summary>EP-08: fits the options to the column's usable width (the visible width less its padding): the fields are at
        /// most S(260) wide and never wider than the column, and every label and check box wraps within it, nested ones
        /// included. Runs when the column's width changes (window size, a vertical scroll bar coming or going) and after text
        /// changes; a pass that changes nothing does not lay out again.</summary>
        internal void FitOptions()
        {
            if (fitting) return;
            int inner = Math.Max(Theme.S(40), flow.ClientSize.Width - flow.Padding.Horizontal);
            fitting = true;
            try
            {
                if (inner != fittedTo)
                {
                    fittedTo = inner;
                    int field = Math.Min(inner, Theme.S(260));
                    foreach (var c in new Control[] { nameBox, period, paper })
                        if (c != null) c.Width = Math.Max(Theme.S(40), field - c.Margin.Horizontal);
                }
                FitText(flow, inner);
            }
            finally { fitting = false; }
        }

        static void FitText(Control parent, int inner)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is Label || c is CheckBox)
                {
                    var max = new Size(Math.Max(Theme.S(20), inner - c.Margin.Horizontal), 0);
                    if (c.MaximumSize != max) c.MaximumSize = max;
                }
                else if (c.HasChildren) FitText(c, inner - c.Margin.Horizontal - c.Padding.Horizontal);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.PageDown || (e.KeyCode == Keys.Right && preview.Focused)) { Go(page + 1); e.Handled = true; }
            else if (e.KeyCode == Keys.PageUp || (e.KeyCode == Keys.Left && preview.Focused)) { Go(page - 1); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.P) { RequestPrint(); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.S) { RequestSave(); e.Handled = true; }
            base.OnKeyDown(e);
        }

        // ------------------------------------------------------------------ revisions

        /// <summary>VR-02: a change makes the shown revision old at once: Print and Save PDF are refused (buttons and keys)
        /// until the new revision is built. A change that removes the name from the report (hidden, or the field emptied)
        /// is built at once, so the old name does not stay on screen.</summary>
        void Changed()
        {
            if (job != null || closing) return;
            revision++;
            pending = true;
            rebuild.Stop();
            if (builtName != "" && ShownName() == "") { FlushPending(); return; }
            rebuild.Start();
            Refresh2();
        }

        /// <summary>The name the next revision prints ("" = none).</summary>
        string ShownName() { return target.Multi ? (opt.HideName ? "" : target.PersonName ?? "") : (opt.Name ?? "").Trim(); }

        /// <summary>Builds the revision for the current options now (the timer's own work).</summary>
        internal void FlushPending()
        {
            rebuild.Stop();
            Rebuild();
        }

        /// <summary>A change is waiting to be built (output is refused).</summary>
        internal bool Pending { get { return pending; } }

        /// <summary>VR-02: the one rule for Print and Save PDF, by button or key: the revision on screen is the current one, it
        /// was built without error, has pages, and the Dashboard still shows what it is for.</summary>
        internal bool CanOutput()
        {
            return !pending && !closing && job == null && !stale && doc != null && doc.Revision == revision && doc.Error == null && doc.Count > 0;
        }

        internal void RequestPrint() { if (CanOutput()) Print(); }
        internal void RequestSave() { if (CanOutput()) SavePdf(); }

        /// <summary>A new revision from a new snapshot; the page stays where it was when it still exists.</summary>
        void Rebuild()
        {
            if (closing || job != null) return;
            if (cCompare != null) cCompare.Enabled = opt.Stats;
            int rev = revision;
            string name = ShownName();
            ExportDoc d;
            var old = Cursor.Current; Cursor.Current = Cursors.WaitCursor;
            try { d = build(opt.Clone()); }
            catch (Exception ex)
            {
                Log.E("Preview: " + ex.GetType().Name);
                d = null;
            }
            finally { Cursor.Current = old; }
            if (d != null) d.Revision = rev;
            if (doc != null && doc != d) doc.Dispose();
            doc = d;
            pending = false;
            builtName = name;
            if (d != null && d.Stale != null) MarkStale(d.Stale);
            if (doc == null || doc.Count == 0) page = 0; else page = Math.Max(0, Math.Min(page, doc.Count - 1));
            DropShown();
            Refresh2();
        }

        void Refresh2()
        {
            bool ok = CanOutput();
            if (periodDates != null) periodDates.Text = doc != null && doc.Period != null ? doc.PeriodText : "";
            string err = doc == null ? (pending ? null : I18n.T("The preview could not be prepared.")) : stale ? StaleText : doc.Error;
            periodError.Text = err ?? ""; periodError.Visible = err != null;
            var w = doc != null && doc.Data != null ? doc.Data.Warning : null;
            warnLabel.Text = w != null && w.Kind != ExportWarningKind.None ? w.Text : "";
            warnLabel.Visible = warnLabel.Text != "";
            int n = doc != null && doc.Error == null ? doc.Count : 0;
            pagesLabel.Text = I18n.T("{0} preview pages · Print or PDF", n);
            pageLabel.Text = n == 0 ? I18n.T("Page {0} of {1}", 0, 0) : I18n.T("Page {0} of {1}", page + 1, n);
            preview.AccessibleName = I18n.T("Print preview") + ", " + pageLabel.Text;
            bool view = doc != null && doc.Error == null && !stale;
            prev.Enabled = view && page > 0;
            next.Enabled = view && page < n - 1;
            print.Enabled = save.Enabled = ok;
            Arrange();
        }

        void Go(int p)
        {
            if (doc == null || doc.Error != null || doc.Count == 0) return;
            p = Math.Max(0, Math.Min(doc.Count - 1, p));
            if (p == page) return;
            page = p;
            Refresh2();
        }

        void DropShown()
        {
            if (shown != null) { shown.Dispose(); shown = null; }
            shownPage = -1; shownDoc = null;
        }

        void PaintPreview(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Mix(Theme.Bg, Color.Gray, 0.25f));
            var r = preview.ClientRectangle;
            r.Inflate(-Theme.S(18), -Theme.S(18));
            if (r.Width < 20 || r.Height < 20) return;
            if (doc == null || doc.Error != null || doc.Count == 0)
            {
                string msg = stale ? StaleText : doc == null ? I18n.T("The preview could not be prepared.") : doc.Error ?? "";
                using (var b = new SolidBrush(Theme.Fg)) g.DrawString(msg, Theme.Base, b, r);
                return;
            }
            if (shown == null || shownPage != page || shownDoc != doc)
            {
                DropShown();
                List<PdfLink> links;
                try { lock (doc) shown = doc.Render(page, out links); }
                catch (Exception ex) { Log.E("Preview, page: " + ex.GetType().Name); return; }
                shownPage = page; shownDoc = doc;
            }
            float s = Math.Min((float)r.Width / shown.Width, (float)r.Height / shown.Height);
            var dst = new RectangleF(r.Left + (r.Width - shown.Width * s) / 2, r.Top + (r.Height - shown.Height * s) / 2, shown.Width * s, shown.Height * s);
            using (var sh = new SolidBrush(Color.FromArgb(60, 0, 0, 0))) g.FillRectangle(sh, dst.X + 3, dst.Y + 3, dst.Width, dst.Height);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(shown, dst);
            if (preview.Focused) ControlPaint.DrawFocusRectangle(g, Rectangle.Round(dst));
        }

        // ------------------------------------------------------------------ same person, same history

        /// <summary>The Dashboard changed person, source, history or selection: the preview is out of date. Print and Save are
        /// disabled until the window is opened again (never redirected to another person).</summary>
        void CheckStale()
        {
            if (stale || closing) return;
            string why;
            try { why = ExportTarget.Changed(target, current()); } catch (Exception) { why = "error"; }
            if (why != null) MarkStale(why);
        }

        void MarkStale(string why)
        {
            if (stale) return;
            stale = true;
            Log.I("Print preview out of date (" + why + ")");
            if (job != null) job.Cancel();
            Refresh2();
            preview.Invalidate();
        }

        /// <summary>True (and the preview is marked out of date) when the Dashboard no longer shows what this preview is for.</summary>
        bool Revalidate()
        {
            CheckStale();
            if (!stale && doc != null && doc.Data != null && doc.Data.Target != null)
            {
                string why = ExportTarget.Changed(doc.Data.Target, current());
                if (why != null) MarkStale(why);
            }
            if (stale) Say(StaleText, true);
            return stale;
        }

        // ------------------------------------------------------------------ Save PDF

        string DefaultAskSaveFile(ExportDoc d, string suggested)
        {
            using (var dlg = new SaveFileDialog { Filter = "PDF (*.pdf)|*.pdf", Title = I18n.T("Save an UNENCRYPTED copy of the report"), FileName = suggested, OverwritePrompt = true })
                return dlg.ShowDialog(this) == DialogResult.OK ? dlg.FileName : null;
        }

        async void SavePdf()
        {
            if (!CanOutput()) return;
            if (Revalidate()) return;
            var d = doc;
            string file = AskSaveFile(d, d.FileName());
            if (file == null) return;
            if (Revalidate() || d != doc || !CanOutput()) return;
            job = new CancellationTokenSource();
            var token = job.Token;
            side.Enabled = false;
            Refresh2();
            cancel.Enabled = true;
            byte[] pdf = null;
            try
            {
                var ui = SynchronizationContext.Current;
                int total = d.Count;
                pdf = await Task.Run(() => d.Pdf(token, i => ui.Post(_ => { if (!IsDisposed) status.Text = I18n.T("Preparing page {0} of {1}…", i + 1, total); }, null)), token);
                if (token.IsCancellationRequested || closing) { pdf = null; }
                else if (Revalidate()) pdf = null;
                if (pdf != null)
                {
                    SafeExport.Write(file, pdf);
                    Log.I("Preview exported to PDF: " + d.Kind + ", " + total + " pages");
                    status.Text = "";
                    Say(I18n.T("Report exported to:\n{0}", file), false);
                }
                else status.Text = I18n.T("Cancelled. Nothing was saved.");
            }
            catch (OperationCanceledException) { if (!IsDisposed) status.Text = I18n.T("Cancelled. Nothing was saved."); }
            catch (ExportRefusedException ex) { Say(ex.UserMessage, true); }
            catch (Exception ex)
            {
                Log.E("Export preview PDF: " + ex.GetType().Name);
                if (!IsDisposed) Say(I18n.T("Could not export: ") + ex.Message, true);
            }
            finally
            {
                job.Dispose(); job = null;
                if (!IsDisposed) { side.Enabled = true; Refresh2(); if (closing) Close(); }
            }
        }

        // ------------------------------------------------------------------ Print

        internal const string PrintFailKey = "The printer could not be used and nothing was printed. You can use Save PDF to save the report and print it later.";
        internal const string PrintPartialKey = "Printing failed while the report was being sent to the printer. Some pages may already have printed: check the printer before trying again. You can also use Save PDF.";
        internal const string NoPrinterKey = "No printer is installed. Use Save PDF to save the report.";

        /// <summary>VR-05: every step with the printer (finding one, its settings and paper, Windows' dialog, a printer changed
        /// there, drawing and sending the pages) is guarded: a failure gives a translated message with Save PDF as the way
        /// out, never a crash or a success message, and never a second job. Everything is disposed on every path.</summary>
        void Print()
        {
            if (!CanOutput()) return;
            if (Revalidate()) return;
            var d = doc;
            IPrintJob pj = null;
            string stage = "discovery";
            bool sending = false;
            try
            {
                if (!Printer.AnyPrinter()) { Say(I18n.T(NoPrinterKey), false); return; }
                stage = "setup";
                pj = Printer.Prepare(d.Geo.Letter, d.JobName());
                stage = "dialog";
                int first, last;
                if (!pj.Ask(this, d.Count, page, out first, out last)) return;
                if (Revalidate() || d != doc || !CanOutput()) return;
                first = Math.Max(0, first); last = Math.Min(d.Count - 1, last);
                if (first > last) return;
                // VR-03: the warning on the first data page that is printed (a range may skip the report's first page)
                int warnAt = -1;
                for (int i = first; i <= last; i++) if (d.Pages[i].Kind != "glossary") { warnAt = i; break; }
                stage = "submit";
                sending = true;
                pj.Submit(first, last, i => { List<PdfLink> links; lock (d) return d.Render(i, out links, i == warnAt); }, () => stale);
                Log.I("Preview sent to the printer: " + d.Kind + ", " + (last - first + 1) + " pages");
            }
            catch (Exception ex)
            {
                Log.E("Print preview (" + stage + "): " + ex.GetType().Name);
                if (!IsDisposed) Say(I18n.T(sending ? PrintPartialKey : PrintFailKey), true);
            }
            finally
            {
                if (pj != null) try { pj.Dispose(); } catch (Exception ex) { Log.E("Print preview (dispose): " + ex.GetType().Name); }
                if (!IsDisposed) Refresh2();
            }
        }

        // ------------------------------------------------------------------ closing

        void OnClosingDialog(object sender, FormClosingEventArgs e)
        {
            if (job != null) { closing = true; job.Cancel(); e.Cancel = true; return; }
            closing = true;
            rebuild.Stop(); watch.Stop();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                rebuild.Dispose(); watch.Dispose();
                DropShown();
                if (doc != null) { doc.Dispose(); doc = null; }
                opt.Name = ""; // what was typed is gone with the window
            }
            base.Dispose(disposing);
        }

        /// <summary>The page area: double-buffered, focusable (arrow keys turn pages).</summary>
        sealed class PreviewBox : Panel
        {
            public PreviewBox()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            }
            protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); }
            protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
            protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        }
    }

    /// <summary>VR-05: the printer as the print preview uses it (tests replace it).</summary>
    interface IPrintHost
    {
        /// <summary>Any printer installed.</summary>
        bool AnyPrinter();
        /// <summary>A print job for the default printer: landscape, the report's paper, the job's queue title.</summary>
        IPrintJob Prepare(bool letter, string jobName);
    }

    interface IPrintJob : IDisposable
    {
        /// <summary>The Print window (EP-05: with the chosen printer's paper checked); false when cancelled. first..last are 0-based pages.</summary>
        bool Ask(IWin32Window owner, int count, int current, out int first, out int last);
        /// <summary>Draws and sends pages first..last (render gives each page's picture; the caller disposes nothing).</summary>
        void Submit(int first, int last, Func<int, Bitmap> render, Func<bool> cancelled);
    }

    /// <summary>A tick box whose label stays readable when it is switched off: Windows draws a disabled label in its own
    /// grey, nearly black on a dark theme, so this one draws the label itself, in the theme's secondary text colour made
    /// dark or light enough to stand out from the background by 4.5:1, in the same place as when it is on.</summary>
    sealed class ReadableCheckBox : CheckBox
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Enabled || Width <= 0 || Height <= 0) { base.OnPaint(e); return; }
            // Windows draws it as usual (same layout, any scaling) on a picture; only the label's ink is then recoloured
            using (var bmp = new Bitmap(Width, Height))
            {
                using (var g = Graphics.FromImage(bmp)) base.OnPaint(new PaintEventArgs(g, ClientRectangle));
                Recolor(bmp, BackColor, OffColor(BackColor));
                e.Graphics.DrawImageUnscaled(bmp, 0, 0);
            }
        }

        /// <summary>Past the tick box (the first column of plain background after its ink), every pixel moves from the
        /// background towards the readable colour by as much ink as it had, so the label keeps its shape and smoothing.</summary>
        internal static void Recolor(Bitmap bmp, Color bg, Color to)
        {
            Func<Color, int> diff = c => Math.Max(Math.Abs(c.R - bg.R), Math.Max(Math.Abs(c.G - bg.G), Math.Abs(c.B - bg.B)));
            int w = bmp.Width, h = bmp.Height, x0 = -1;
            bool inked = false;
            for (int x = 0; x < w && x0 < 0; x++)
            {
                bool ink = false;
                for (int y = 0; y < h && !ink; y++) ink = diff(bmp.GetPixel(x, y)) > 8;
                if (ink) inked = true; else if (inked) x0 = x;
            }
            if (x0 < 0) return;
            int max = 0;
            for (int x = x0; x < w; x++) for (int y = 0; y < h; y++) max = Math.Max(max, diff(bmp.GetPixel(x, y)));
            if (max <= 8) return;
            for (int x = x0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    int d = diff(bmp.GetPixel(x, y));
                    if (d > 0) bmp.SetPixel(x, y, Theme.Mix(bg, to, Math.Min(1f, d / (float)max)));
                }
        }

        internal static Color OffColor(Color bg)
        {
            var c = Theme.Dim;
            for (float t = 0.1f; Contrast(c, bg) < 4.5 && t <= 1.01f; t += 0.1f) c = Theme.Mix(Theme.Dim, Theme.Fg, t);
            return c;
        }

        static double Lum(Color c)
        {
            Func<int, double> ch = v => { double x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); };
            return 0.2126 * ch(c.R) + 0.7152 * ch(c.G) + 0.0722 * ch(c.B);
        }

        static double Contrast(Color a, Color b) { double x = Lum(a), y = Lum(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }
    }

    sealed class WinPrintHost : IPrintHost
    {
        readonly IPrinterSystem sys = new WinPrinterSystem();
        public bool AnyPrinter() { return sys.Installed().Length > 0; }
        public IPrintJob Prepare(bool letter, string jobName) { return new PrintJob(sys, letter, jobName); }
    }

    /// <summary>EP-05: what is printed where: the printer (exactly as installed), the paper, landscape, the pages and copies,
    /// and the job's queue title (no name or date in it).</summary>
    sealed class PrintOrder
    {
        public string Printer, JobName;
        public System.Drawing.Printing.PaperKind Paper;
        public bool Landscape = true;
        public int First, Last, Copies = 1;
    }

    /// <summary>EP-05: the printers as the Print window and the print job see them (tests give their own; nothing here
    /// changes a printer's saved preferences).</summary>
    interface IPrinterSystem
    {
        string[] Installed();
        string DefaultPrinter();
        /// <summary>The paper sizes the printer offers; throws when they cannot be read.</summary>
        System.Drawing.Printing.PaperKind[] Papers(string printer);
        /// <summary>Prints pages order.First..order.Last on order.Paper in landscape on every page (render gives each page's
        /// picture; cancelled stops before the next page).</summary>
        void Send(PrintOrder order, Func<int, Bitmap> render, Func<bool> cancelled);
    }

    /// <summary>The print preview's job: GlucoWin's own Print window (printer, pages, copies; no orientation), the chosen
    /// printer's paper checked before anything is sent (EP-05: never another size in silence), then landscape on every page on
    /// the report's paper, whatever the driver's saved orientation.</summary>
    sealed class PrintJob : IPrintJob
    {
        readonly IPrinterSystem sys;
        readonly bool letter;
        readonly string jobName;
        PrintSetup dlg;
        PrintOrder order;
        /// <summary>Shows the Print window (tests answer it themselves).</summary>
        internal Func<PrintSetup, IWin32Window, DialogResult> ShowWindow = (d, owner) => d.ShowDialog(owner);

        public PrintJob(IPrinterSystem sys, bool letter, string jobName)
        {
            this.sys = sys; this.letter = letter; this.jobName = jobName;
        }

        PaperKind Want { get { return letter ? PaperKind.Letter : PaperKind.A4; } }

        /// <summary>Null when the printer offers the report's paper; otherwise what to do, in the user's language.</summary>
        internal string PaperProblem(string printer)
        {
            PaperKind[] papers;
            try { papers = sys.Papers(printer); }
            catch (Exception ex)
            {
                Log.E("Print preview (paper): " + ex.GetType().Name);
                return I18n.T("Couldn't check which paper this printer takes. Choose another printer, or cancel and save a PDF.");
            }
            if (papers != null && papers.Contains(Want)) return null;
            return I18n.T("This printer has no {0} paper. Choose another printer, or cancel to change the paper in the preview or save a PDF.",
                letter ? I18n.T("Letter") : "A4");
        }

        public bool Ask(IWin32Window owner, int count, int current, out int first, out int last)
        {
            first = 0; last = count - 1;
            dlg = new PrintSetup(sys.Installed(), sys.DefaultPrinter(), count, current, letter);
            dlg.Check = PaperProblem;
            while (true)
            {
                if (ShowWindow(dlg, owner) != DialogResult.OK) return false;
                // checked again as it closes: the printer may have changed or gone meanwhile
                string why = PaperProblem(dlg.Printer);
                if (why == null) break;
                dlg.ShowError(why);
            }
            order = new PrintOrder { Printer = dlg.Printer, JobName = jobName, Paper = Want, Landscape = true, Copies = dlg.CopyCount };
            first = dlg.First; last = dlg.Last;
            return true;
        }

        public void Submit(int first, int last, Func<int, Bitmap> render, Func<bool> cancelled)
        {
            if (order == null) throw new InvalidOperationException("no printer chosen");
            order.First = first; order.Last = last;
            sys.Send(order, render, cancelled);
        }

        public void Dispose()
        {
            if (dlg != null) { dlg.Dispose(); dlg = null; }
        }
    }

    /// <summary>Windows' printers through System.Drawing.Printing.</summary>
    sealed class WinPrinterSystem : IPrinterSystem
    {
        public string[] Installed() { return PrinterSettings.InstalledPrinters.Cast<string>().ToArray(); }
        public string DefaultPrinter() { return new PrinterSettings().PrinterName; }

        public PaperKind[] Papers(string printer)
        {
            var ps = new PrinterSettings { PrinterName = printer };
            if (!ps.IsValid) throw new InvalidPrinterException(ps);
            return ps.PaperSizes.Cast<PaperSize>().Select(p => p.Kind).ToArray();
        }

        /// <summary>One page's settings for the order: landscape on its paper, whatever the driver's own default says.</summary>
        internal static void ForcePage(PageSettings ps, PaperSize paper)
        {
            ps.Landscape = true;
            if (paper != null) ps.PaperSize = paper;
        }

        public void Send(PrintOrder order, Func<int, Bitmap> render, Func<bool> cancelled)
        {
            using (var pd = new PrintDocument())
            {
                pd.DocumentName = order.JobName;
                pd.PrinterSettings.PrinterName = order.Printer;
                if (!pd.PrinterSettings.IsValid) throw new InvalidPrinterException(pd.PrinterSettings);
                PaperSize size = null;
                foreach (PaperSize p in pd.PrinterSettings.PaperSizes) if (p.Kind == order.Paper) { size = p; break; }
                // never another size in silence (the Print window already checked; the printer may have changed since)
                if (size == null) throw new InvalidPrinterException(pd.PrinterSettings);
                pd.PrinterSettings.Copies = (short)Math.Max(1, order.Copies);
                pd.PrinterSettings.Collate = true;
                ForcePage(pd.DefaultPageSettings, size);
                int at = order.First;
                pd.BeginPrint += (s, e) => { at = order.First; if (cancelled()) e.Cancel = true; };
                // every page in landscape on the report's paper, whatever the printer's saved preferences say
                pd.QueryPageSettings += (s, e) => ForcePage(e.PageSettings, size);
                pd.PrintPage += (s, e) =>
                {
                    if (cancelled()) { e.Cancel = true; return; }
                    using (var bmp = render(at))
                    {
                        var g = e.Graphics;
                        // the page picture already has its half-inch margins: fit it on the whole sheet, centred
                        var pb = e.PageBounds;
                        float hx = e.PageSettings.HardMarginX, hy = e.PageSettings.HardMarginY;
                        float sw = pb.Width, sh = pb.Height;
                        float sc = Math.Min(sw / (bmp.Width * 100f / PageGeo.Dpi), sh / (bmp.Height * 100f / PageGeo.Dpi));
                        float dw = bmp.Width * 100f / PageGeo.Dpi * sc, dh = bmp.Height * 100f / PageGeo.Dpi * sc;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(bmp, new RectangleF((sw - dw) / 2 - hx, (sh - dh) / 2 - hy, dw, dh));
                    }
                    at++;
                    e.HasMorePages = at <= order.Last;
                };
                pd.Print();
            }
        }
    }
}
