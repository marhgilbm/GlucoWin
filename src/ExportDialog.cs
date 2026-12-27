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
        internal const string StaleTextKey = "La persona, el historial o la selección del panel cambiaron. Cierra esta ventana y vuelve a abrirla para exportar los datos actuales.";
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

        // controls
        readonly Panel side = new Panel(), bar = new Panel();
        readonly FlowLayoutPanel flow = new FlowLayoutPanel();
        readonly PreviewBox preview = new PreviewBox();
        ComboBox period, paper;
        DateTimePicker startPick, endPick;
        Label periodDates, periodError, pagesLabel, status, pageLabel, personLabel;
        TextBox nameBox;
        CheckBox hideName, cStats, cCompare, cHistory, cAgp, cRaw, cGloss;
        Button prev, next, cancel, print, save;
        Panel customRow;

        public ExportDialog(ExportTarget target, Func<ExportOptions, ExportDoc> build, Func<ExportTarget> current)
        {
            this.target = target; this.build = build; this.current = current;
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
            preview.AccessibleName = I18n.T("Vista previa de impresión");
            preview.AccessibleRole = AccessibleRole.Graphic;
            preview.TabStop = true;
            preview.MouseWheel += (s, e) => Go(page + (e.Delta < 0 ? 1 : -1));
            preview.Paint += PaintPreview;
            Controls.Add(preview); Controls.Add(side); Controls.Add(bar);
            CancelButton = cancel;
            rebuild.Interval = 150;
            rebuild.Tick += delegate { rebuild.Stop(); Rebuild(); };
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
                case ExportKind.History: return I18n.T("Historial") + " \u2013 " + I18n.T("Vista previa de impresión");
                case ExportKind.Statistics: return I18n.T("Estadísticas") + " \u2013 " + I18n.T("Vista previa de impresión");
                case ExportKind.Report: return I18n.T("Informes") + " \u2013 " + I18n.T("Vista previa de impresión");
                default: return I18n.T("Informe para la consulta médica");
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
            var c = new CheckBox { Text = text, Checked = on, AutoSize = true, ForeColor = Theme.Fg, BackColor = Theme.Bg, Font = Theme.Base, Margin = new Padding(0, Theme.S(4), 0, 0), AccessibleName = text };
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
            flow.Location = new Point(Theme.S(18), Theme.S(6));
            flow.BackColor = Theme.Bg;
            side.Controls.Add(flow);

            if (target.Multi)
            {
                personLabel = new Label { Text = I18n.T("Persona:") + " " + target.PersonName, AutoSize = true, Font = Theme.Bold, ForeColor = Theme.Fg, Margin = new Padding(0, Theme.S(12), 0, 0) };
                personLabel.AccessibleName = personLabel.Text;
                flow.Controls.Add(personLabel);
            }

            flow.Controls.Add(Head(I18n.T("Periodo del informe")));
            if (target.Kind == ExportKind.Visit)
            {
                period = Combo(I18n.T("Periodo del informe"));
                foreach (int d in ExportOptions.Presets) period.Items.Add(I18n.T("{0} días", d));
                period.Items.Add(I18n.T("Fechas personalizadas"));
                period.SelectedIndex = Array.IndexOf(ExportOptions.Presets, 14);
                period.SelectedIndexChanged += delegate
                {
                    opt.PeriodDays = period.SelectedIndex < ExportOptions.Presets.Length ? ExportOptions.Presets[period.SelectedIndex] : 0;
                    customRow.Visible = opt.PeriodDays == 0;
                    Changed();
                };
                flow.Controls.Add(period);
                customRow = new Panel { AutoSize = true, Visible = false, Margin = new Padding(0, Theme.S(6), 0, 0), BackColor = Theme.Bg };
                var cf = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, BackColor = Theme.Bg };
                startPick = Picker(I18n.T("Fecha de inicio"), opt.CustomStart, v => opt.CustomStart = v);
                endPick = Picker(I18n.T("Fecha de fin"), opt.CustomEnd, v => opt.CustomEnd = v);
                cf.Controls.Add(Note(I18n.T("Fecha de inicio"))); cf.Controls.Add(startPick);
                cf.Controls.Add(Note(I18n.T("Fecha de fin"))); cf.Controls.Add(endPick);
                customRow.Controls.Add(cf);
                flow.Controls.Add(customRow);
            }
            periodDates = new Label { AutoSize = true, ForeColor = Theme.Fg, Margin = new Padding(0, Theme.S(6), 0, 0) };
            flow.Controls.Add(periodDates);
            if (target.Kind != ExportKind.Visit) flow.Controls.Add(Note(I18n.T("El rango elegido en la tarjeta del panel.")));
            periodError = new Label { AutoSize = true, ForeColor = Color.FromArgb(229, 57, 53), Visible = false, Margin = new Padding(0, Theme.S(4), 0, 0) };
            flow.Controls.Add(periodError);

            if (!target.Multi)
            {
                flow.Controls.Add(Head(I18n.T("Nombre en el informe (opcional)")));
                nameBox = new TextBox { BackColor = Theme.Input, ForeColor = Theme.Fg, BorderStyle = BorderStyle.FixedSingle, Font = Theme.Base, AccessibleName = I18n.T("Nombre en el informe (opcional)") };
                nameBox.TextChanged += delegate { opt.Name = nameBox.Text; Changed(); };
                flow.Controls.Add(nameBox);
                flow.Controls.Add(Note(I18n.T("Solo para este informe. Déjalo vacío para no incluirlo.")));
            }

            if (target.Kind == ExportKind.Visit)
            {
                flow.Controls.Add(Head(I18n.T("Secciones del informe")));
                cStats = Check(I18n.T("Resumen de estadísticas"), true, v => { opt.Stats = v; cCompare.Enabled = v; });
                cCompare = Check(I18n.T("Comparar con el periodo anterior"), true, v => opt.Compare = v);
                cCompare.Margin = new Padding(Theme.S(20), Theme.S(4), 0, 0);
                cHistory = Check(I18n.T("Gráfico del historial"), true, v => opt.History = v);
                cAgp = Check(I18n.T("Patrones diarios (AGP)"), false, v => opt.Agp = v);
                flow.Controls.AddRange(new Control[] { cStats, cCompare, cHistory, cAgp });
            }

            if (target.Multi)
            {
                flow.Controls.Add(Head(I18n.T("Privacidad")));
                hideName = Check(I18n.T("Ocultar el nombre de la persona"), false, v => opt.HideName = v);
                flow.Controls.Add(hideName);
            }

            flow.Controls.Add(Head(I18n.T("Páginas opcionales")));
            cRaw = Check(I18n.T("Lecturas registradas"), false, v => opt.Raw = v);
            cGloss = Check(I18n.T("Glosario de términos"), false, v => opt.Glossary = v);
            flow.Controls.Add(cRaw); flow.Controls.Add(cGloss);

            flow.Controls.Add(Head(I18n.T("Papel")));
            paper = Combo(I18n.T("Papel"));
            paper.Items.Add(I18n.T("Carta (Letter)")); paper.Items.Add("A4");
            paper.SelectedIndex = opt.Letter ? 0 : 1;
            paper.SelectedIndexChanged += delegate { opt.Letter = paper.SelectedIndex == 0; Changed(); };
            flow.Controls.Add(paper);

            pagesLabel = new Label { AutoSize = true, ForeColor = Theme.Dim, Margin = new Padding(0, Theme.S(16), 0, Theme.S(12)) };
            flow.Controls.Add(pagesLabel);
        }

        DateTimePicker Picker(string name, DateTime value, Action<DateTime> set)
        {
            var p = new DateTimePicker { Format = DateTimePickerFormat.Short, Value = value, MaxDate = DateTime.Today, MinDate = new DateTime(2000, 1, 1), AccessibleName = name, Font = Theme.Base, CalendarForeColor = Theme.Fg };
            p.ValueChanged += delegate { set(p.Value.Date); Changed(); };
            return p;
        }

        void BuildBar()
        {
            bar.BackColor = Theme.Side;
            prev = TermsDialog.Btn("\u2039", false); prev.AccessibleName = I18n.T("Página anterior");
            next = TermsDialog.Btn("\u203a", false); next.AccessibleName = I18n.T("Página siguiente");
            prev.Click += delegate { Go(page - 1); };
            next.Click += delegate { Go(page + 1); };
            pageLabel = new Label { AutoSize = true, ForeColor = Theme.Fg, BackColor = Theme.Side };
            status = new Label { AutoSize = true, ForeColor = Theme.Dim, BackColor = Theme.Side };
            cancel = TermsDialog.Btn(I18n.T("Cancelar"), false);
            print = TermsDialog.Btn(I18n.T("Imprimir…"), false);
            save = TermsDialog.Btn(I18n.T("Guardar PDF…"), true);
            cancel.Click += delegate { if (job != null) job.Cancel(); else Close(); };
            print.Click += delegate { Print(); };
            save.Click += delegate { SavePdf(); };
            foreach (var tip in new[] { Tuple.Create((Control)prev, I18n.T("Página anterior")), Tuple.Create((Control)next, I18n.T("Página siguiente")) })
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
            int inner = side.ClientSize.Width - Theme.S(36) - SystemInformation.VerticalScrollBarWidth;
            if (nameBox != null) nameBox.Width = Math.Max(Theme.S(160), Math.Min(Theme.S(260), inner));
            if (period != null) period.Width = Math.Max(Theme.S(160), Math.Min(Theme.S(260), inner));
            if (paper != null) paper.Width = Math.Max(Theme.S(160), Math.Min(Theme.S(260), inner));
            foreach (Control c in flow.Controls)
                if (c is Label) c.MaximumSize = new Size(Math.Max(Theme.S(160), inner), 0);
            foreach (var c in new[] { cStats, cCompare, cHistory, cAgp, cRaw, cGloss, hideName })
                if (c != null) c.MaximumSize = new Size(Math.Max(Theme.S(160), inner), 0);
            preview.Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.PageDown || (e.KeyCode == Keys.Right && preview.Focused)) { Go(page + 1); e.Handled = true; }
            else if (e.KeyCode == Keys.PageUp || (e.KeyCode == Keys.Left && preview.Focused)) { Go(page - 1); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.P) { Print(); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.S) { SavePdf(); e.Handled = true; }
            base.OnKeyDown(e);
        }

        // ------------------------------------------------------------------ revisions

        void Changed()
        {
            if (job != null || closing) return;
            rebuild.Stop(); rebuild.Start();
        }

        /// <summary>A new revision from a new snapshot; the page stays where it was when it still exists.</summary>
        void Rebuild()
        {
            if (closing || job != null) return;
            if (cCompare != null) cCompare.Enabled = opt.Stats;
            ExportDoc d;
            var old = Cursor.Current; Cursor.Current = Cursors.WaitCursor;
            try { d = build(opt.Clone()); }
            catch (Exception ex)
            {
                Log.E("Vista previa: " + ex.GetType().Name);
                d = null;
            }
            finally { Cursor.Current = old; }
            if (doc != null && doc != d) doc.Dispose();
            doc = d;
            if (d != null && d.Stale != null) MarkStale(d.Stale);
            if (doc == null || doc.Count == 0) page = 0; else page = Math.Max(0, Math.Min(page, doc.Count - 1));
            DropShown();
            Refresh2();
        }

        void Refresh2()
        {
            bool ok = doc != null && doc.Error == null && doc.Count > 0 && !stale;
            if (periodDates != null) periodDates.Text = doc != null && doc.Period != null ? doc.PeriodText : "";
            string err = doc == null ? I18n.T("No se pudo preparar la vista previa.") : stale ? StaleText : doc.Error;
            periodError.Text = err ?? ""; periodError.Visible = err != null;
            int n = doc != null && doc.Error == null ? doc.Count : 0;
            pagesLabel.Text = I18n.T("{0} páginas de vista previa · Imprimir o PDF", n);
            pageLabel.Text = n == 0 ? I18n.T("Página {0} de {1}", 0, 0) : I18n.T("Página {0} de {1}", page + 1, n);
            preview.AccessibleName = I18n.T("Vista previa de impresión") + ", " + pageLabel.Text;
            prev.Enabled = ok && page > 0;
            next.Enabled = ok && page < n - 1;
            print.Enabled = save.Enabled = ok && job == null;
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
                string msg = stale ? StaleText : doc == null ? I18n.T("No se pudo preparar la vista previa.") : doc.Error ?? "";
                using (var b = new SolidBrush(Theme.Fg)) g.DrawString(msg, Theme.Base, b, r);
                return;
            }
            if (shown == null || shownPage != page || shownDoc != doc)
            {
                DropShown();
                List<PdfLink> links;
                try { lock (doc) shown = doc.Render(page, out links); }
                catch (Exception ex) { Log.E("Vista previa, página: " + ex.GetType().Name); return; }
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
            Log.I("Vista previa de impresión desactualizada (" + why + ")");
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
            if (stale) MessageBox.Show(this, StaleText, "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return stale;
        }

        // ------------------------------------------------------------------ Save PDF

        async void SavePdf()
        {
            if (job != null || doc == null || doc.Error != null || doc.Count == 0 || stale) return;
            if (Revalidate()) return;
            var d = doc;
            string file;
            using (var dlg = new SaveFileDialog { Filter = "PDF (*.pdf)|*.pdf", Title = I18n.T("Guardar una copia SIN CIFRAR del informe"), FileName = d.FileName(), OverwritePrompt = true })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                file = dlg.FileName;
            }
            if (Revalidate() || d != doc) return;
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
                pdf = await Task.Run(() => d.Pdf(token, i => ui.Post(_ => { if (!IsDisposed) status.Text = I18n.T("Preparando la página {0} de {1}…", i + 1, total); }, null)), token);
                if (token.IsCancellationRequested || closing) { pdf = null; }
                else if (Revalidate()) pdf = null;
                if (pdf != null)
                {
                    SafeExport.Write(file, pdf);
                    Log.I("Vista previa exportada a PDF: " + d.Kind + ", " + total + " páginas");
                    status.Text = "";
                    MessageBox.Show(this, I18n.T("Informe exportado a:\n{0}", file), "GlucoWin");
                }
                else status.Text = I18n.T("Cancelado. No se guardó nada.");
            }
            catch (OperationCanceledException) { if (!IsDisposed) status.Text = I18n.T("Cancelado. No se guardó nada."); }
            catch (ExportRefusedException ex) { MessageBox.Show(this, ex.UserMessage, "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            catch (Exception ex)
            {
                Log.E("Export preview PDF: " + ex.GetType().Name);
                if (!IsDisposed) MessageBox.Show(this, I18n.T("No se pudo exportar: ") + ex.Message, "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                job.Dispose(); job = null;
                if (!IsDisposed) { side.Enabled = true; Refresh2(); if (closing) Close(); }
            }
        }

        // ------------------------------------------------------------------ Print

        void Print()
        {
            if (job != null || doc == null || doc.Error != null || doc.Count == 0 || stale) return;
            if (PrinterSettings.InstalledPrinters.Count == 0)
            {
                MessageBox.Show(this, I18n.T("No hay ninguna impresora instalada. Usa Guardar PDF para guardar el informe."), "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (Revalidate()) return;
            var d = doc;
            using (var pd = new PrintDocument())
            using (var dlg = new PrintDialog { Document = pd, UseEXDialog = true, AllowSomePages = true, AllowSelection = false, AllowCurrentPage = true })
            {
                pd.DocumentName = d.FileName();
                pd.DefaultPageSettings.Landscape = true;
                foreach (PaperSize ps in pd.PrinterSettings.PaperSizes)
                    if (ps.Kind == (d.Geo.Letter ? PaperKind.Letter : PaperKind.A4)) { pd.DefaultPageSettings.PaperSize = ps; break; }
                pd.PrinterSettings.MinimumPage = 1; pd.PrinterSettings.MaximumPage = d.Count;
                pd.PrinterSettings.FromPage = 1; pd.PrinterSettings.ToPage = d.Count;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (Revalidate() || d != doc) return;
                int first = 0, last = d.Count - 1;
                if (pd.PrinterSettings.PrintRange == PrintRange.SomePages) { first = Math.Max(0, pd.PrinterSettings.FromPage - 1); last = Math.Min(d.Count - 1, pd.PrinterSettings.ToPage - 1); }
                else if (pd.PrinterSettings.PrintRange == PrintRange.CurrentPage) first = last = page;
                if (first > last) return;
                int at = first;
                pd.BeginPrint += (s, e) => { at = first; if (stale) e.Cancel = true; };
                pd.PrintPage += (s, e) =>
                {
                    if (stale) { e.Cancel = true; return; }
                    List<PdfLink> links;
                    using (var bmp = Locked(d, at, out links))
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
                    e.HasMorePages = at <= last;
                };
                try
                {
                    pd.Print();
                    Log.I("Vista previa enviada a imprimir: " + d.Kind + ", " + (last - first + 1) + " páginas");
                }
                catch (Exception ex)
                {
                    Log.E("Print preview: " + ex.GetType().Name);
                    MessageBox.Show(this, I18n.T("No se pudo imprimir: ") + ex.Message, "GlucoWin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        static Bitmap Locked(ExportDoc d, int i, out List<PdfLink> links) { lock (d) return d.Render(i, out links); }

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
}
