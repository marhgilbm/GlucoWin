// GlucoWin's own Print window: printer, pages and copies, always landscape (no orientation choice), in the theme's
// colours. Printer names are made up; nothing is printed.
using System;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        /// <summary>Would fail if the page choices gave the wrong pages (all, the page shown, a range), accepted a range
        /// outside the report or reversed, or if copies could leave 1..99.</summary>
        static void Test_PrintSetup_Range()
        {
            int f, l; string err;
            Ok(PrintSetup.Range(PrintSetup.AllPages, 1, 1, 12, 4, out f, out l, out err) && f == 0 && l == 11 && err == null, "PS: all pages");
            Ok(PrintSetup.Range(PrintSetup.CurrentPage, 1, 1, 12, 4, out f, out l, out err) && f == 4 && l == 4, "PS: the page shown");
            Ok(PrintSetup.Range(PrintSetup.SomePages, 2, 5, 12, 4, out f, out l, out err) && f == 1 && l == 4, "PS: pages 2 to 5");
            Ok(!PrintSetup.Range(PrintSetup.SomePages, 5, 2, 12, 4, out f, out l, out err) && !string.IsNullOrEmpty(err), "PS: a reversed range is refused");
            Ok(!PrintSetup.Range(PrintSetup.SomePages, 1, 13, 12, 4, out f, out l, out err) && err != null, "PS: past the last page is refused");
            Ok(!PrintSetup.Range(PrintSetup.SomePages, 0, 3, 12, 4, out f, out l, out err) && err != null, "PS: page 0 is refused");
            Eq(1, PrintSetup.Copies(0), "PS: at least one copy");
            Eq(99, PrintSetup.Copies(500), "PS: at most 99 copies");
            Eq(3, PrintSetup.Copies(3), "PS: 3 copies");
        }

        /// <summary>Would fail if the Print window offered any way to choose the orientation, did not say the report prints in
        /// landscape, did not start on the default printer, ignored the chosen printer, pages and copies, accepted an invalid
        /// range, or were not drawn in the theme's colours.</summary>
        static void Test_PrintSetup_Window()
        {
            Theme.Apply(new AppSettings());
            var printers = new[] { "Office Laser (made up)", "Microsoft Print to PDF", "Home Inkjet (made up)" };
            using (var w = new PrintSetup(printers, "Microsoft Print to PDF", 12, 3, true))
            {
                var all = DfAll(w).ToList();
                Ok(w.BackColor == Theme.Bg, "PS: the window uses the theme's background");
                Ok(all.OfType<RadioButton>().Count() == 3 && !all.OfType<CheckBox>().Any(), "PS: no orientation choice: only the three page choices");
                Ok(all.OfType<Label>().Any(x => x.Text.Contains(I18n.T("Horizontal"))), "PS: says it prints in landscape");
                Ok(all.OfType<ComboBox>().Count() == 1, "PS: only one list: the printer");
                Eq("Microsoft Print to PDF", w.PrinterList.SelectedItem as string, "PS: starts on the default printer");

                // defaults: all pages, one copy
                Ok(w.TryAccept() && w.First == 0 && w.Last == 11 && w.CopyCount == 1 && w.Printer == "Microsoft Print to PDF", "PS: defaults: all pages, 1 copy");
                // the page shown, another printer, 2 copies
                w.PrinterList.SelectedIndex = 2; w.CurrentRadio.Checked = true; w.CopiesBox.Value = 2;
                Ok(w.TryAccept() && w.First == 3 && w.Last == 3 && w.CopyCount == 2 && w.Printer == "Home Inkjet (made up)", "PS: current page, chosen printer and copies");
                // a range, then an invalid one
                w.SomeRadio.Checked = true; w.FromBox.Value = 2; w.ToBox.Value = 4;
                Ok(w.TryAccept() && w.First == 1 && w.Last == 3, "PS: pages 2 to 4");
                w.FromBox.Value = 6; w.ToBox.Value = 4;
                Ok(!w.TryAccept() && w.ErrorLabel.Text != "", "PS: a reversed range gives an error and is not accepted");
                Ok(w.FromBox.Maximum == 12 && w.ToBox.Maximum == 12, "PS: the page boxes stop at the last page");
            }
            // no default printer in the list: the first one
            using (var w = new PrintSetup(printers, "", 1, 0, false))
                Eq(printers[0], w.PrinterList.SelectedItem as string, "PS: no default printer: the first one");
        }
    }
}
