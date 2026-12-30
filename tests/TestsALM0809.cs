// ALM-08 and ALM-09 (2.10.14): the Adjust mode buttons show their pencil again (open and folded sidebar), and the Public
// Beta notice sits in the page column above the alarm limits notice, so neither takes height from the sidebar. Uses the
// main window's own layout (MainLayout) and banners with real WinForms controls in windows placed off screen. Synthetic
// settings only.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        static Bitmap Alm0809Draw(Control c) { var bmp = new Bitmap(c.Width, c.Height); c.DrawToBitmap(bmp, new Rectangle(0, 0, c.Width, c.Height)); return bmp; }

        static int Alm0809Diff(Color p, Color q) { return Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B); }

        /// <summary>Pixels in r where the button's own drawing differs clearly from the same button drawn without the pencil
        /// (same size, colours, rounded corners and label): the pencil's ink.</summary>
        static List<Point> Alm0809Ink(Control c, Control blank, Rectangle r)
        {
            var ink = new List<Point>();
            using (Bitmap a = Alm0809Draw(c), b = Alm0809Draw(blank))
                for (int y = Math.Max(0, r.Top); y < Math.Min(c.Height, r.Bottom); y++)
                    for (int x = Math.Max(0, r.Left); x < Math.Min(c.Width, r.Right); x++)
                        if (Alm0809Diff(a.GetPixel(x, y), b.GetPixel(x, y)) > 120) ink.Add(new Point(x, y));
            return ink;
        }

        /// <summary>Pixels in r that differ clearly from the button colour bg (r kept inside the rounded corners).</summary>
        static int Alm0809Marks(Control c, Rectangle r, Color bg)
        {
            int n = 0;
            using (var a = Alm0809Draw(c))
                for (int y = Math.Max(0, r.Top); y < Math.Min(c.Height, r.Bottom); y++)
                    for (int x = Math.Max(0, r.Left); x < Math.Min(c.Width, r.Right); x++)
                        if (Alm0809Diff(a.GetPixel(x, y), bg) > 120) n++;
            return n;
        }

        static string Alm0809Icon(FlatBtn b) { return (string)typeof(FlatBtn).GetField("icon", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(b); }

        /// <summary>ALM-08. Would fail if either Adjust mode button lost its pencil again (an empty icon string draws a plain
        /// blue button), if the folded pencil were clipped or off centre, or if the folded button had no name.</summary>
        static void Test_ALM0809_08_AdjustIcons()
        {
            var snap = I18nTestState.Capture();
            float keepDpi = OverlayForm.Dpi;
            try
            {
                Eq("\uE70F", MainLayout.PencilGlyph, "ALM08: the pencil is Segoe MDL2 Assets U+E70F");
                foreach (float dpi in new[] { keepDpi, 1.25f })
                    foreach (var lang in new[] { "en", "de" })
                        foreach (int preset in new[] { 0, 7 }) // Oscuro (dark, the default) and Claro (light)
                        {
                            OverlayForm.Dpi = dpi;
                            I18n.Init(lang);
                            var ts = new AppSettings(); Theme.LoadPreset(ts, preset); Theme.Apply(ts);
                            string name = I18n.T("Adjust mode");
                            Color bg = Theme.Accent; // the primary button colour the pencil is drawn on
                            foreach (bool folded in new[] { false, true })
                            {
                                string k = "ALM08 " + lang + " " + Theme.PresetNames[preset] + " " + (dpi == keepDpi ? "actual " + dpi : "simulated " + dpi) + (folded ? " folded: " : " open: ");
                                int quick = 0;
                                using (var f = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ClientSize = MainLayout.DesignedClient })
                                {
                                    var L = new MainLayout(f, folded, Alm07Nav(), i => { }, () => { }, () => quick++);
                                    L.Place();
                                    f.Show(); Application.DoEvents();
                                    FlatBtn b = folded ? L.AdjMini : L.Adj, other = folded ? L.Adj : L.AdjMini;
                                    Ok(b.Visible && !other.Visible, k + "the button for this sidebar width is shown");
                                    Eq(MainLayout.PencilGlyph, Alm0809Icon(b), k + "the button draws the pencil");
                                    if (folded) { Ok(b.IconOnly, k + "only the pencil is drawn"); Eq(name, b.Text, k + "its window text (UI Automation's name) is the label"); Eq(name, b.AccessibilityObject.Name, k + "accessible name"); }
                                    else { Eq(name, b.Text, k + "the label"); Eq(name, b.AccessibilityObject.Name, k + "accessible name"); }

                                    // the pencil's place: left of the label when open, the whole button when folded
                                    var region = folded ? new Rectangle(0, 0, b.Width, b.Height) : new Rectangle(Theme.S(12), 0, Theme.S(20), b.Height);
                                    // the same button without a pencil (a space keeps the label where it is)
                                    List<Point> ink; int blank;
                                    using (var r = new FlatBtn(b.Text, true, " ", null) { Size = b.Size, IconOnly = b.IconOnly })
                                    {
                                        b.Parent.Controls.Add(r); r.Location = b.Location; r.SendToBack(); // same background behind its rounded corners
                                        ink = Alm0809Ink(b, r, region);
                                        // inside the rounded corners, that blank button is plain button colour where the pencil goes
                                        blank = Alm0809Marks(r, Rectangle.Inflate(region, folded ? -Theme.S(8) : 0, -Theme.S(7)), bg);
                                        b.Parent.Controls.Remove(r);
                                    }
                                    Ok(ink.Count >= 12, k + "the pencil is drawn: " + ink.Count + " ink pixels in " + region);
                                    Eq(0, blank, k + "without the pencil there is nothing there");
                                    if (ink.Count > 0)
                                    {
                                        int x0 = ink.Min(p => p.X), x1 = ink.Max(p => p.X), y0 = ink.Min(p => p.Y), y1 = ink.Max(p => p.Y);
                                        Ok(x0 > 0 && y0 > 0 && x1 < b.Width - 1 && y1 < b.Height - 1, k + "the pencil is not clipped (" + x0 + ".." + x1 + ", " + y0 + ".." + y1 + " in " + b.Size + ")");
                                        Ok(Math.Abs((x0 + x1) / 2.0 - region.Left - region.Width / 2.0) <= Theme.S(4) && Math.Abs((y0 + y1) / 2.0 - b.Height / 2.0) <= Theme.S(4), k + "the pencil is centred in its place");
                                    }
                                    if (folded)
                                        using (var plainPencil = new FlatBtn("", true, MainLayout.PencilGlyph, null) { Size = b.Size })
                                        {
                                            b.Parent.Controls.Add(plainPencil); plainPencil.Location = b.Location; plainPencil.SendToBack();
                                            int extra = Alm0809Ink(b, plainPencil, new Rectangle(0, 0, b.Width, b.Height)).Count;
                                            b.Parent.Controls.Remove(plainPencil);
                                            Eq(0, extra, k + "it looks exactly like a button with only the pencil (the label is not drawn)");
                                        }
                                    if (!folded) Ok(Alm0809Marks(b, new Rectangle(Theme.S(36), Theme.S(7), b.Width - Theme.S(44), b.Height - Theme.S(14)), bg) > 0, k + "the label is still drawn right of the pencil");

                                    // pointer activation reaches the existing callback once
                                    AlmClick(b);
                                    Eq(1, quick, k + "one click opens Adjust mode once");
                                }
                            }
                        }
            }
            finally { OverlayForm.Dpi = keepDpi; I18nTestState.Restore(snap); Theme.Apply(new AppSettings()); }
        }

        sealed class Alm0809Win : IDisposable
        {
            public Form F; public MainLayout L; public Panel Beta, Alarm;
            public int Learn, BetaGot, AlarmGot, AlarmReview;
            public void Dispose() { F.Dispose(); }
        }

        /// <summary>A window built like MainForm's, with the real banners added in the window's order (AddBetaBanner, then
        /// AddAlarmNotice); each Got it removes its own banner, as the window does.</summary>
        static Alm0809Win Alm0809Make(Rectangle bounds, Size min, bool collapsed, bool beta, AppSettings alarm)
        {
            var w = new Alm0809Win();
            // QA-04: the client a DPI-aware window of this size has at the simulated scale (TestsQA15Layout.cs)
            w.F = new Alm07Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, BackColor = Theme.Bg };
            Alm07Size(w.F, bounds.Size, min, OverlayForm.Dpi);
            w.L = new MainLayout(w.F, collapsed, Alm07Nav(), i => { }, () => { }, () => { });
            var L = w.L;
            L.Side.Resize += delegate { L.FitNav(); };
            L.Content.Controls.Add(new Panel { Dock = DockStyle.Fill });
            if (beta)
            {
                w.Beta = MainForm.BetaBanner(() => w.Learn++, () => { w.BetaGot++; L.RemoveNotice(w.Beta); w.Beta = null; });
                L.ShowNotice(w.Beta, MainLayout.BetaNoticeOrder);
            }
            if (alarm != null)
            {
                w.Alarm = MainForm.AlarmNoticeBanner(alarm, () => w.AlarmReview++, () => { w.AlarmGot++; L.RemoveNotice(w.Alarm); w.Alarm = null; });
                L.ShowNotice(w.Alarm, MainLayout.AlarmNoticeOrder);
            }
            L.Place(); L.FitNav();
            w.F.Show(); Application.DoEvents();
            L.FitNav(); w.F.PerformLayout(); Application.DoEvents();
            return w;
        }

        /// <summary>The sidebar is whole, the notices are stacked (Public Beta, alarm limits) right of it, the page follows.</summary>
        static void Alm0809Check(Alm0809Win w, int sideH, Rectangle sideRef, string k)
        {
            var f = w.F; var L = w.L;
            Alm07Side(new Alm07Win { F = f, L = L }, sideH, k);
            Eq(sideRef, Alm07In(L.Side, f), k + "the sidebar is where it is without notices");
            Rectangle col = Alm07In(L.Column, f), side = Alm07In(L.Side, f), content = Alm07In(L.Content, f);
            int top = col.Top;
            foreach (var n in new[] { w.Beta, w.Alarm })
            {
                if (n == null) continue;
                Rectangle r = Alm07In(n, f);
                string nk = k + n.Name + ": ";
                Ok(n.Parent == L.Column && r.Left >= side.Right && r.Right <= col.Right, nk + "right of the sidebar, inside the page column " + r);
                Eq(top, r.Top, nk + "stacked in order without a gap (Public Beta, then the alarm notice)");
                foreach (Control c in n.Controls.Find("text", true).Concat(n.Controls.Find("title", true)).Concat(n.Controls.Find("gotIt", true))
                    .Concat(n.Controls.Find("learnMore", true)).Concat(n.Controls.Find("review", true)))
                {
                    Rectangle cr = Alm07In(c, f);
                    Ok(c.Visible && r.Contains(cr) && cr.Right <= col.Right, nk + c.Name + " is whole inside its strip " + cr + " in " + r);
                    if (c is Label && !(c is LinkLabel)) Ok(c.Height >= c.GetPreferredSize(new Size(c.Width, 0)).Height, nk + c.Name + " shows all its lines");
                }
                top = r.Bottom;
            }
            Eq(top, content.Top, k + "the page starts right below the last notice");
            Eq(col.Bottom, content.Bottom, k + "the page keeps the rest of the column");
        }

        /// <summary>ALM-09. Would fail if the Public Beta notice took height from the sidebar again (as a strip across the
        /// window it left the menu over the value card on a short window), if the two notices were out of order or overlapped,
        /// if a page change or one Got it removed the other notice, or if a gap stayed after Got it.</summary>
        static void Test_ALM0809_09_BetaColumn()
        {
            var snap = I18nTestState.Capture();
            float keepDpi = OverlayForm.Dpi;
            try
            {
                bool save;
                foreach (float dpi in new[] { keepDpi, 1.25f })
                    foreach (var lang in new[] { "en", "de" })
                    {
                        OverlayForm.Dpi = dpi;
                        I18n.Init(lang);
                        Theme.Apply(new AppSettings());
                        var s = AppSettings.FromText(lang == "en" ? AlmLegacy(250, 300, true, true, false, null) : AlmLegacy(220, 300, true, true, false, ",\"UseMmol\":true,\"UiLanguage\":\"de\""), out save);
                        Ok(AlarmMigration.NoticeText(s) != null, "ALM09 fixture " + lang + ": an alarm notice is pending");
                        Size min;
                        Rectangle fit;
                        fit = MainForm.FitStart(Alm07Designed(dpi), MainLayout.MinWindow, new Rectangle(0, 0, 1518, 754), out min); // QA-04: frame at the scale, never capped
                        foreach (var size in new[] { fit, new Rectangle(0, 0, min.Width, min.Height) })
                            foreach (bool collapsed in new[] { false, true })
                            {
                                string k0 = "ALM09 " + lang + " " + (dpi == keepDpi ? "actual " + dpi : "simulated " + dpi) + " " + size.Size + (collapsed ? " folded" : " open") + ": ";
                                int sideH; Rectangle sideRef;
                                using (var plain = Alm0809Make(size, min, collapsed, false, null))
                                {
                                    sideH = plain.L.Side.Height; sideRef = Alm07In(plain.L.Side, plain.F);
                                    Alm0809Check(plain, sideH, sideRef, k0 + "no notices: ");
                                }
                                using (var w = Alm0809Make(size, min, collapsed, true, null))
                                {
                                    Alm0809Check(w, sideH, sideRef, k0 + "Public Beta alone: ");
                                    AlmClick(w.Beta.Controls.Find("gotIt", true)[0]);
                                    Ok(w.Beta == null && w.BetaGot == 1, k0 + "Public Beta alone: Got it removes it");
                                    Alm0809Check(w, sideH, sideRef, k0 + "after Public Beta Got it: ");
                                }
                                // both orders of acknowledging
                                foreach (bool betaFirst in new[] { true, false })
                                    using (var w = Alm0809Make(size, min, collapsed, true, s))
                                    {
                                        string k = k0 + "both, " + (betaFirst ? "Public Beta first" : "alarm notice first") + ": ";
                                        Alm0809Check(w, sideH, sideRef, k);
                                        var link = (LinkLabel)w.Beta.Controls.Find("learnMore", true)[0];
                                        Ok(link.Visible && w.Beta.Controls.Find("gotIt", true)[0].Visible && w.Alarm.Controls.Find("review", true)[0].Visible && w.Alarm.Controls.Find("gotIt", true)[0].Visible, k + "all four actions are there");
                                        typeof(LinkLabel).GetMethod("OnLinkClicked", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(link, new object[] { new LinkLabelLinkClickedEventArgs(link.Links[0]) });
                                        Ok(w.Learn == 1 && w.Beta != null && w.Alarm != null && w.BetaGot == 0, k + "Learn more opens About and leaves both notices pending");

                                        if (betaFirst && !collapsed)
                                        {
                                            // fold and open with both shown, without resizing the window
                                            foreach (bool fold in new[] { true, false })
                                            {
                                                w.L.Side.Width = fold ? MainLayout.SideNarrow : MainLayout.SideWide; w.L.Place(); Application.DoEvents();
                                                Alm07Side(new Alm07Win { F = w.F, L = w.L }, sideH, k + (fold ? "folded in place: " : "opened again: "));
                                                if (!fold) Alm0809Check(w, sideH, sideRef, k + "opened again: ");
                                                else
                                                {
                                                    Rectangle sd = Alm07In(w.L.Side, w.F), b = Alm07In(w.Beta, w.F), a = Alm07In(w.Alarm, w.F);
                                                    Ok(b.Left >= sd.Right && a.Left >= sd.Right && b.Bottom == a.Top && Alm07In(w.L.Content, w.F).Top == a.Bottom, k + "folded in place: both notices follow the column");
                                                }
                                            }
                                            // a page change keeps both
                                            w.L.Content.Controls.Clear(); w.L.Content.Controls.Add(new Panel { Dock = DockStyle.Fill }); Application.DoEvents();
                                            Ok(w.Beta != null && !w.Beta.IsDisposed && w.Alarm != null && !w.Alarm.IsDisposed && w.Beta.Parent == w.L.Column && w.Alarm.Parent == w.L.Column, k + "a page change keeps both notices");
                                            Alm0809Check(w, sideH, sideRef, k + "after a page change: ");
                                        }

                                        Panel first = betaFirst ? w.Beta : w.Alarm, second = betaFirst ? w.Alarm : w.Beta;
                                        AlmClick(first.Controls.Find("gotIt", true)[0]);
                                        Ok(first.IsDisposed && !w.L.Column.Controls.Contains(first) && !second.IsDisposed && second.Parent == w.L.Column, k + "one Got it removes only its own notice");
                                        Eq(betaFirst ? 1 : 0, w.BetaGot, k + "Public Beta acknowledged only by its own Got it");
                                        Eq(betaFirst ? 0 : 1, w.AlarmGot, k + "alarm notice acknowledged only by its own Got it");
                                        Alm0809Check(w, sideH, sideRef, k + "one left: ");
                                        AlmClick(second.Controls.Find("gotIt", true)[0]);
                                        Ok(w.Beta == null && w.Alarm == null && second.IsDisposed && w.AlarmReview == 0, k + "the second Got it removes the other one");
                                        Eq(Alm07In(w.L.Column, w.F), Alm07In(w.L.Content, w.F), k + "none left: the page fills the column, no gap");
                                        Alm0809Check(w, sideH, sideRef, k + "none left: ");
                                    }
                            }
                    }
            }
            finally { OverlayForm.Dpi = keepDpi; I18nTestState.Restore(snap); Theme.Apply(new AppSettings()); }
        }
    }
}
