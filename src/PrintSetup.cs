using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC
{
    /// <summary>GlucoWin's own Print window, in the theme's colours, used instead of Windows' print dialog: the printer, which
    /// pages (all, the page shown, or a range) and copies. Reports always print in landscape on the report's paper, so there
    /// is no orientation choice (Windows' dialog offers one that the report ignores); the printer's other settings are its
    /// defaults.</summary>
    sealed class PrintSetup : Form
    {
        public const int AllPages = 0, CurrentPage = 1, SomePages = 2;

        readonly int count, current;
        internal readonly DarkCombo PrinterList = new DarkCombo();
        internal RadioButton AllRadio, CurrentRadio, SomeRadio;
        internal NumericUpDown FromBox, ToBox, CopiesBox;
        internal Label ErrorLabel;
        readonly Button ok, cancel;

        /// <summary>After TryAccept: the printer, the first and last page (0-based) and the copies.</summary>
        public string Printer { get; private set; }
        public int First { get; private set; }
        public int Last { get; private set; }
        public int CopyCount { get; private set; }

        public PrintSetup(string[] printers, string defaultPrinter, int count, int current, bool letter)
        {
            this.count = Math.Max(1, count); this.current = Math.Max(0, Math.Min(this.count - 1, current));
            Text = I18n.T("Imprimir");
            AccessibleName = Text;
            Font = Theme.Base; BackColor = Theme.Bg; ForeColor = Theme.Fg;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(Theme.S(20), Theme.S(8), Theme.S(20), Theme.S(16));

            var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Theme.Bg, Dock = DockStyle.Fill };
            Controls.Add(flow);

            flow.Controls.Add(Head(I18n.T("Impresora")));
            PrinterList.Anchor = AnchorStyles.Left;
            PrinterList.AccessibleName = I18n.T("Impresora");
            foreach (var p in printers) PrinterList.Items.Add(p);
            int di = Array.IndexOf(printers, defaultPrinter ?? "");
            if (printers.Length > 0) PrinterList.SelectedIndex = di >= 0 ? di : 0;
            PrinterList.Width = Math.Max(Theme.S(320), printers.Select(p => TextRenderer.MeasureText(p, PrinterList.Font).Width).DefaultIfEmpty(0).Max() + Theme.S(48));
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

            var bar = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, BackColor = Theme.Bg, Margin = new Padding(0, Theme.S(16), 0, 0), Anchor = AnchorStyles.Right };
            ok = TermsDialog.Btn(I18n.T("Imprimir"), true);
            cancel = TermsDialog.Btn(I18n.T("Cancelar"), false);
            ok.Click += delegate { if (TryAccept()) { DialogResult = DialogResult.OK; Close(); } };
            cancel.DialogResult = DialogResult.Cancel;
            ok.Enabled = printers.Length > 0;
            bar.Controls.Add(ok); bar.Controls.Add(cancel);
            flow.Controls.Add(bar);
            AcceptButton = ok; CancelButton = cancel;
            Load += delegate { Theme.DarkTitle(this); };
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

        /// <summary>Checks the choices; on success sets Printer, First, Last and CopyCount, otherwise shows why.</summary>
        internal bool TryAccept()
        {
            int mode = SomeRadio.Checked ? SomePages : CurrentRadio.Checked ? CurrentPage : AllPages;
            int f, l; string err;
            if (PrinterList.SelectedIndex < 0) err = I18n.T("Elige una impresora.");
            else if (Range(mode, (int)FromBox.Value, (int)ToBox.Value, count, current, out f, out l, out err))
            {
                Printer = PrinterList.SelectedItem as string; First = f; Last = l; CopyCount = Copies((int)CopiesBox.Value);
                ErrorLabel.Visible = false;
                return true;
            }
            ErrorLabel.Text = err ?? ""; ErrorLabel.Visible = true;
            return false;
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
    }
}
