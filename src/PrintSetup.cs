using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC
{
    /// <summary>GlucoWin's own Print window, in the theme's colours, used instead of Windows' print dialog: the printer, which
    /// pages (all, the page shown, or a range) and copies. Reports always print in landscape on the report's paper, so there
    /// is no orientation choice (Windows' dialog offers one that the report ignores); the printer's other settings are its
    /// defaults. EP-04: the window always fits the monitor's work area (long printer names are shortened in the middle and
    /// shown whole in a tooltip and to screen readers; the choices scroll on a short screen, Print and Cancel stay visible).
    /// EP-05: Print is refused, with the reason, when the chosen printer has no paper of the report's size.</summary>
    sealed class PrintSetup : Form
    {
        public const int AllPages = 0, CurrentPage = 1, SomePages = 2;

        readonly int count, current;
        internal readonly DarkCombo PrinterList = new DarkCombo { MiddleEllipsis = true };
        internal RadioButton AllRadio, CurrentRadio, SomeRadio;
        internal NumericUpDown FromBox, ToBox, CopiesBox;
        internal Label ErrorLabel;
        internal readonly Panel Body = new Panel { AutoScroll = true, Dock = DockStyle.Fill };
        internal readonly Panel Bar = new Panel { Dock = DockStyle.Bottom };
        internal readonly Button OkButton, CancelBtn;
        readonly FlowLayoutPanel flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true };
        readonly FlowLayoutPanel buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        readonly ToolTip tip = new ToolTip();
        readonly int widest;
        Rectangle work;

        /// <summary>EP-05: a problem with the chosen printer (its name exactly as installed), or null; checked when Print is
        /// pressed, so another printer can be chosen.</summary>
        internal Func<string, string> Check;

        /// <summary>After TryAccept: the printer (exactly as installed), the first and last page (0-based) and the copies.</summary>
        public string Printer { get; private set; }
        public int First { get; private set; }
        public int Last { get; private set; }
        public int CopyCount { get; private set; }

        public PrintSetup(string[] printers, string defaultPrinter, int count, int current, bool letter)
        {
            printers = printers ?? new string[0];
            this.count = Math.Max(1, count); this.current = Math.Max(0, Math.Min(this.count - 1, current));
            Text = I18n.T("Imprimir");
            AccessibleName = Text;
            Font = Theme.Base; BackColor = Theme.Bg; ForeColor = Theme.Fg;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.Manual; ShowInTaskbar = false;
            Body.BackColor = Bar.BackColor = flow.BackColor = buttons.BackColor = Theme.Bg;

            flow.Controls.Add(Head(I18n.T("Impresora")));
            PrinterList.Anchor = AnchorStyles.Left;
            PrinterList.AccessibleName = I18n.T("Impresora");
            foreach (var p in printers) PrinterList.Items.Add(p);
            widest = printers.Select(p => TextRenderer.MeasureText(p, PrinterList.Font).Width).DefaultIfEmpty(0).Max() + Theme.S(48);
            PrinterList.SelectedIndexChanged += delegate { ShowFullName(); };
            int di = Array.IndexOf(printers, defaultPrinter ?? "");
            if (printers.Length > 0) PrinterList.SelectedIndex = di >= 0 ? di : 0;
            flow.Controls.Add(PrinterList);

            flow.Controls.Add(Head(I18n.T("Páginas")));
            AllRadio = Radio(I18n.T("Todas las páginas ({0})", this.count), true);
            CurrentRadio = Radio(I18n.T("Página actual ({0})", this.current + 1), false);
            SomeRadio = Radio(I18n.T("Páginas"), false);
            FromBox = Num(1, this.count, 1, I18n.T("Desde")); ToBox = Num(1, this.count, this.count, I18n.T("Hasta"));
            var range = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Bg, Margin = new Padding(Theme.S(20), 0, 0, 0) };
            range.Controls.Add(Small(I18n.T("Desde"))); range.Controls.Add(FromBox);
            range.Controls.Add(Small(I18n.T("Hasta"))); range.Controls.Add(ToBox);
            EventHandler some = delegate { SomeRadio.Checked = true; };
            FromBox.ValueChanged += some; ToBox.ValueChanged += some;
            flow.Controls.Add(AllRadio); flow.Controls.Add(CurrentRadio); flow.Controls.Add(SomeRadio); flow.Controls.Add(range);

            flow.Controls.Add(Head(I18n.T("Copias")));
            CopiesBox = Num(1, 99, 1, I18n.T("Copias"));
            flow.Controls.Add(CopiesBox);

            // fixed: landscape on the report's paper
            flow.Controls.Add(Head(I18n.T("Papel")));
            var paper = new Label { AutoSize = true, ForeColor = Theme.Fg, Margin = new Padding(0, Theme.S(2), 0, 0),
                Text = (letter ? I18n.T("Carta (Letter)") : "A4") + " \u00b7 " + I18n.T("Horizontal") };
            paper.AccessibleName = I18n.T("Papel") + ": " + paper.Text;
            flow.Controls.Add(paper);
            flow.Controls.Add(Small(I18n.T("Los informes se imprimen siempre en horizontal.")));

            ErrorLabel = new Label { AutoSize = true, ForeColor = Color.FromArgb(229, 57, 53), Visible = false, Margin = new Padding(0, Theme.S(10), 0, 0), MaximumSize = new Size(Theme.S(360), 0) };
            flow.Controls.Add(ErrorLabel);

            OkButton = TermsDialog.Btn(I18n.T("Imprimir"), true);
            CancelBtn = TermsDialog.Btn(I18n.T("Cancelar"), false);
            OkButton.Click += delegate { if (TryAccept()) { DialogResult = DialogResult.OK; Close(); } };
            CancelBtn.DialogResult = DialogResult.Cancel;
            OkButton.Enabled = printers.Length > 0;
            buttons.Controls.Add(OkButton); buttons.Controls.Add(CancelBtn);
            Bar.Controls.Add(buttons);
            Body.Controls.Add(flow);
            Controls.Add(Body); Controls.Add(Bar);
            AcceptButton = OkButton; CancelButton = CancelBtn;
            FitTo(Screen.PrimaryScreen.WorkingArea);
            Load += delegate
            {
                Theme.DarkTitle(this);
                var o = Owner;
                FitTo(o != null ? Screen.FromControl(o).WorkingArea : Screen.FromPoint(Cursor.Position).WorkingArea);
                if (o != null) Location = new Point(o.Left + (o.Width - Width) / 2, o.Top + (o.Height - Height) / 2);
                Location = new Point(Math.Max(work.Left, Math.Min(work.Right - Width, Location.X)), Math.Max(work.Top, Math.Min(work.Bottom - Height, Location.Y)));
            };
        }

        /// <summary>EP-04: lays the window out for a monitor's work area (taskbar excluded) at the current scale: never wider or
        /// taller than it, the printer list no wider than the window, the choices scrolling when the screen is short, and Print
        /// and Cancel always in view at the bottom.</summary>
        internal void FitTo(Rectangle workArea)
        {
            work = workArea;
            int pad = Theme.S(20), top = Theme.S(8), bottom = Theme.S(16), scroll = SystemInformation.VerticalScrollBarWidth;
            var frame = SizeFromClientSize(new Size(100, 100)) - new Size(100, 100);
            int maxClientW = Math.Max(Theme.S(160), work.Width - frame.Width), maxClientH = Math.Max(Theme.S(160), work.Height - frame.Height);
            // the list: wide enough for the names, within the window and never too wide to read across
            int room = maxClientW - 2 * pad - scroll;
            PrinterList.Width = Math.Max(Math.Min(Theme.S(160), room), Math.Min(Math.Max(Theme.S(320), widest), Math.Min(Theme.S(560), room)));
            PrinterList.DropDownWidth = Math.Max(PrinterList.Width, Math.Min(widest, maxClientW - pad));
            ErrorLabel.MaximumSize = new Size(Math.Max(PrinterList.Width, Math.Min(Theme.S(360), room)), 0);
            flow.Location = new Point(pad, top);
            var pref = flow.GetPreferredSize(Size.Empty);
            buttons.Margin = Padding.Empty;
            var bp = buttons.GetPreferredSize(Size.Empty);
            Bar.Height = bp.Height + Theme.S(16) + bottom;
            int wantH = top + pref.Height + Theme.S(4) + Bar.Height;
            bool scrolls = wantH > maxClientH;
            int clientW = Math.Min(maxClientW, Math.Max(pref.Width, bp.Width) + 2 * pad + (scrolls ? scroll : 0));
            ClientSize = new Size(clientW, Math.Min(maxClientH, wantH));
            buttons.Location = new Point(Math.Max(0, Bar.ClientSize.Width - pad - bp.Width), Theme.S(16));
            Body.AutoScrollMinSize = new Size(0, top + pref.Height + Theme.S(4));
        }

        /// <summary>The whole name of the chosen printer, for a mouse (tooltip) and for screen readers.</summary>
        void ShowFullName()
        {
            string name = PrinterList.SelectedItem as string ?? "";
            tip.SetToolTip(PrinterList, name);
            PrinterList.AccessibleDescription = name;
        }

        Label Head(string text)
        {
            return new Label { Text = text, AutoSize = true, Font = Theme.Section, ForeColor = Theme.Fg, Margin = new Padding(0, Theme.S(12), 0, Theme.S(4)) };
        }

        Label Small(string text)
        {
            return new Label { Text = text, AutoSize = true, Font = Theme.Small, ForeColor = Theme.Dim, Margin = new Padding(0, Theme.S(6), Theme.S(6), 0) };
        }

        RadioButton Radio(string text, bool on)
        {
            return new RadioButton { Text = text, Checked = on, AutoSize = true, ForeColor = Theme.Fg, BackColor = Theme.Bg, Font = Theme.Base, Margin = new Padding(0, Theme.S(4), 0, 0), AccessibleName = text };
        }

        static NumericUpDown Num(int min, int max, int val, string name)
        {
            return new NumericUpDown { Minimum = min, Maximum = Math.Max(min, max), Value = Math.Max(min, Math.Min(max, val)), Width = Theme.S(72),
                BackColor = Theme.Input, ForeColor = Theme.Fg, BorderStyle = BorderStyle.FixedSingle, Font = Theme.Base, TextAlign = HorizontalAlignment.Center,
                AccessibleName = name, Margin = new Padding(0, Theme.S(2), Theme.S(10), 0) };
        }

        /// <summary>Checks the choices (and, EP-05, the chosen printer's paper); on success sets Printer, First, Last and
        /// CopyCount, otherwise shows why and keeps the window open.</summary>
        internal bool TryAccept()
        {
            int mode = SomeRadio.Checked ? SomePages : CurrentRadio.Checked ? CurrentPage : AllPages;
            int f, l; string err;
            string chosen = PrinterList.SelectedIndex >= 0 ? PrinterList.Items[PrinterList.SelectedIndex] as string : null;
            if (chosen == null) err = I18n.T("Elige una impresora.");
            else if (Range(mode, (int)FromBox.Value, (int)ToBox.Value, count, current, out f, out l, out err))
            {
                err = Check != null ? Check(chosen) : null;
                if (err == null)
                {
                    Printer = chosen; First = f; Last = l; CopyCount = Copies((int)CopiesBox.Value);
                    ErrorLabel.Visible = false;
                    return true;
                }
            }
            ShowError(err);
            return false;
        }

        /// <summary>Shows a problem under the choices and keeps it and the buttons in view.</summary>
        internal void ShowError(string err)
        {
            ErrorLabel.Text = err ?? ""; ErrorLabel.Visible = true;
            FitTo(work);
            Body.ScrollControlIntoView(ErrorLabel);
        }

        /// <summary>The pages to print (0-based, both included) for a choice; pages are numbered from 1 in from/to.</summary>
        public static bool Range(int mode, int from, int to, int count, int current, out int first, out int last, out string error)
        {
            first = 0; last = count - 1; error = null;
            if (mode == CurrentPage) { first = last = Math.Max(0, Math.Min(count - 1, current)); return true; }
            if (mode != SomePages) return true;
            if (from < 1 || to > count || from > to) { error = I18n.T("Elige páginas entre 1 y {0}, con la primera antes de la última.", count); return false; }
            first = from - 1; last = to - 1;
            return true;
        }

        public static int Copies(int n) { return Math.Max(1, Math.Min(99, n)); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) tip.Dispose();
            base.Dispose(disposing);
        }
    }
}
