// ALM-07 (2.10.14): the alarm limits notice sits above the page area, right of the sidebar, so the sidebar keeps its full
// height: the menu never covers the value card or Adjust mode. Uses the main window's own layout (MainLayout) with real
// WinForms controls in a window placed off screen. Synthetic settings only.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        sealed class Alm07Win : IDisposable
        {
            public Form F; public MainLayout L; public Panel Notice, Beta, Page;
            public void Dispose() { F.Dispose(); }
        }

        static string[][] Alm07Nav()
        {
            return new[] {
                new[] { "\uE80F", I18n.T("Dashboard"), "0" }, new[] { "\uE753", I18n.T("Data source"), "1" }, new[] { "\uE716", I18n.T("People"), "7" },
                new[] { "\uE7F4", I18n.T("Display"), "2" }, new[] { "\uE81E", I18n.T("Overlay"), "3" }, new[] { "\uE790", I18n.T("Appearance"), "4" },
                new[] { "\uEA8F", I18n.T("Alarms"), "5" }, new[] { "\uE713", I18n.T("General"), "6" } };
        }

        /// <summary>A window built like MainForm's: MainLayout, a page in Content, optionally a strip across the top in the
        /// Public Beta banner's place (added to the form after the sidebar, as AddBetaBanner does), then the notice.</summary>
        static Alm07Win Alm07Make(Rectangle bounds, Size min, bool collapsed, AppSettings notice, bool beta)
        {
            var w = new Alm07Win();
            w.F = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, BackColor = Theme.Bg };
            w.F.MinimumSize = min;
            w.F.Bounds = new Rectangle(-4000, -4000, bounds.Width, bounds.Height);
            w.L = new MainLayout(w.F, collapsed, Alm07Nav(), i => { }, () => { }, () => { });
            var L = w.L;
            L.Side.Resize += delegate { L.FitNav(); };
            w.Page = new Panel { Dock = DockStyle.Fill };
            L.Content.Controls.Add(w.Page);
            if (beta)
            {
                w.Beta = new Panel { Dock = DockStyle.Top, Height = Theme.S(56), BackColor = Theme.Card };
                w.F.Controls.Add(w.Beta);
            }
            if (notice != null)
            {
                w.Notice = MainForm.AlarmNoticeBanner(notice, () => { }, () => { });
                L.ShowNotice(w.Notice);
            }
            L.Place(); L.FitNav();
            w.F.Show();
            Application.DoEvents();
            L.FitNav(); w.F.PerformLayout(); Application.DoEvents();
            return w;
        }

        static Rectangle Alm07In(Control c, Form f) { return f.RectangleToClient(c.RectangleToScreen(c.ClientRectangle)); }

        /// <summary>The sidebar: full height, the menu ends above the value card, which is whole with its Adjust control.</summary>
        static int Alm07NavBottom(Alm07Win w) { return w.L.Navs.Max(n => Alm07In(n, w.F).Bottom); }

        /// <param name="menuFits">false only with the Public Beta strip across the window: on the short simulated 125 % window
        /// that strip (not the alarm notice) leaves 1 px less than the menu's minimum rows; there the menu is compared with
        /// the same window without the alarm notice instead</param>
        static void Alm07Side(Alm07Win w, int sideH, string k, bool menuFits = true)
        {
            var L = w.L; var f = w.F;
            Eq(sideH, L.Side.Height, k + "the sidebar keeps its height");
            Rectangle side = Alm07In(L.Side, f), status = Alm07In(L.Status, f);
            int navBottom = Alm07NavBottom(w);
            if (menuFits) Ok(navBottom <= status.Top, k + "the menu ends above the value card (" + navBottom + " <= " + status.Top + ")");
            Ok(L.Navs.All(n => n.Visible && n.Height >= Theme.S(36)), k + "every menu entry is there, at least the minimum row height");
            Eq(side.Bottom, status.Bottom, k + "the value card reaches the bottom of the sidebar");
            Eq(Theme.S(150), status.Height, k + "the value card has its full height");
            Control adj = L.Side.Width < Theme.S(150) ? (Control)L.AdjMini : L.Adj;
            Rectangle a = Alm07In(adj, f);
            Ok(adj.Visible && status.Contains(a) && side.Contains(a) && f.ClientRectangle.Contains(a), k + "Adjust mode is whole inside the value card " + a + " in " + status);
            var hit = f.GetChildAtPoint(new Point(a.X + a.Width / 2, a.Y + a.Height / 2), GetChildAtPointSkip.Invisible);
            Ok(hit == L.Side, k + "nothing lies over the sidebar at Adjust mode (" + (hit == null ? "none" : hit.Name) + ")");
            Ok(L.Status.GetChildAtPoint(L.Status.PointToClient(adj.PointToScreen(new Point(adj.Width / 2, adj.Height / 2))), GetChildAtPointSkip.Invisible) == adj, k + "Adjust mode is the control under its centre");
        }

        /// <summary>The notice: in the right column, text and both buttons inside it, the page right below it.</summary>
        static void Alm07Notice(Alm07Win w, string k)
        {
            var L = w.L; var f = w.F;
            Rectangle n = Alm07In(w.Notice, f), side = Alm07In(L.Side, f), col = Alm07In(L.Column, f), content = Alm07In(L.Content, f);
            Ok(w.Notice.Parent == L.Column && n.Left >= side.Right && n.Right <= f.ClientSize.Width, k + "the notice is right of the sidebar " + n + ", sidebar " + side);
            Eq(col.Top, n.Top, k + "the notice is at the top of the page column");
            Eq(n.Bottom, content.Top, k + "the page starts right below the notice");
            Eq(col.Bottom, content.Bottom, k + "the page keeps the rest of the column");
            foreach (var name in new[] { "title", "text", "review", "gotIt" })
            {
                var c = w.Notice.Controls.Find(name, true)[0];
                Rectangle r = Alm07In(c, f);
                Ok(c.Visible && n.Contains(r), k + name + " is whole inside the notice " + r + " in " + n);
                if (c is Label) Ok(c.Height >= c.GetPreferredSize(new Size(c.Width, 0)).Height, k + name + " shows all its wrapped lines");
            }
            Ok(Alm07In(w.Notice.Controls.Find("text", true)[0], f).Right <= n.Right - Theme.S(14), k + "the text wraps to the column's width");
            if (w.Beta != null)
            {
                Rectangle b = Alm07In(w.Beta, f);
                Ok(!b.IntersectsWith(n) && b.Bottom <= n.Top && !b.IntersectsWith(content), k + "the beta strip and the notice do not overlap");
            }
        }

        /// <summary>ALM-07. Would fail if the alarm notice took height from the sidebar again (as a strip across the whole
        /// window it pushed the menu over the value card and Adjust mode), if it left the column when pages change or the
        /// sidebar folds, or if the page did not get the room back when it is acknowledged.</summary>
        static void Test_ALM07_NoticeSidebarLayout()
        {
            var snap = I18nTestState.Capture();
            float keepDpi = OverlayForm.Dpi;
            try
            {
                bool save;
                // the test machine's scale (actual), then 125 % (simulated: layout scale only; fonts stay at the machine's DPI)
                foreach (float dpi in new[] { keepDpi, 1.25f })
                    foreach (var lang in new[] { "en", "de" })
                    {
                        OverlayForm.Dpi = dpi;
                        I18n.Init(lang);
                        Theme.Apply(new AppSettings());
                        // English: High and Very high moved, mg/dL. German: only Very high moved, mmol/L
                        var s = AppSettings.FromText(lang == "en" ? AlmLegacy(250, 300, true, true, false, null) : AlmLegacy(220, 300, true, true, false, ",\"UseMmol\":true,\"UiLanguage\":\"de\""), out save);
                        string text = AlarmMigration.NoticeText(s);
                        Ok(text != null && (lang == "en" ? text.Contains("250") && text.Contains("300") : text.Contains("16,6") && !text.Contains("12,2")), "ALM07 fixture " + lang + ": " + text);

                        // the window sizes the app uses: designed size in a 1518 x 754 work area (as in the Sandbox at 125 %),
                        // and the minimum size
                        Size min;
                        Rectangle fit;
                        using (var probe = new Form { ClientSize = MainLayout.DesignedClient }) fit = MainForm.FitStart(probe.Size, MainLayout.MinWindow, new Rectangle(0, 0, 1518, 754), out min);
                        var sizes = new[] { fit, new Rectangle(0, 0, min.Width, min.Height) };
                        for (int si = 0; si < sizes.Length; si++)
                            foreach (bool collapsed in new[] { false, true })
                            {
                                bool beta = si == 0 && !collapsed && lang == "en"; // one case with the Public Beta strip as well
                                string k = "ALM07 " + lang + " " + (dpi == keepDpi ? "actual " + dpi : "simulated " + dpi) + " " + sizes[si].Size + (collapsed ? " folded" : " open") + (beta ? " +beta" : "") + ": ";
                                using (var plain = Alm07Make(sizes[si], min, collapsed, null, beta))
                                using (var w = Alm07Make(sizes[si], min, collapsed, s, beta))
                                {
                                    Eq(plain.F.ClientSize, w.F.ClientSize, k + "same window");
                                    int sideH = plain.L.Side.Height;
                                    bool fits = Alm07NavBottom(plain) <= Alm07In(plain.L.Status, plain.F).Top;
                                    Ok(fits || beta, k + "no notice: the menu ends above the value card");
                                    Alm07Side(plain, sideH, k + "no notice: ", fits);
                                    Alm07Side(w, sideH, k, fits);
                                    Eq(Alm07NavBottom(plain), Alm07NavBottom(w), k + "the menu ends where it ends without the notice");
                                    Eq(Alm07In(plain.L.Status, plain.F), Alm07In(w.L.Status, w.F), k + "the value card is where it is without the notice");
                                    if (!fits) Console.WriteLine("  note: " + k + "with the Public Beta strip the menu ends at " + Alm07NavBottom(plain) + ", the value card starts at " + Alm07In(plain.L.Status, plain.F).Top + " (same without the alarm notice)");
                                    Alm07Notice(w, k);
                                    if (si != 1 || collapsed) continue;

                                    // fold and open the sidebar without resizing the window (as SetSide ends)
                                    foreach (bool fold in new[] { true, false })
                                    {
                                        string kk = k + (fold ? "folded in place: " : "opened again: ");
                                        w.L.Side.Width = fold ? MainLayout.SideNarrow : MainLayout.SideWide; w.L.Place(); Application.DoEvents();
                                        Alm07Side(w, sideH, kk);
                                        Alm07Notice(w, kk);
                                    }

                                    // a page change (Navigate clears Content and adds the new page): the notice stays
                                    w.L.Content.Controls.Clear();
                                    var next = new Panel { Dock = DockStyle.Fill };
                                    w.L.Content.Controls.Add(next); Application.DoEvents();
                                    Ok(!w.Notice.IsDisposed && w.Notice.Parent == w.L.Column, k + "the notice stays when the page changes");
                                    Alm07Notice(w, k + "after a page change: ");
                                    Alm07Side(w, sideH, k + "after a page change: ");

                                    // acknowledged: the page gets the column back at once, the sidebar does not move
                                    var notice = w.Notice;
                                    var sideBefore = Alm07In(w.L.Side, w.F);
                                    w.L.RemoveNotice(notice); w.Notice = null;
                                    Ok(notice.IsDisposed && !w.L.Column.Controls.Contains(notice), k + "the notice is removed and disposed");
                                    Eq(Alm07In(w.L.Column, w.F), Alm07In(w.L.Content, w.F), k + "the page fills the column again, no blank strip");
                                    Eq(sideBefore, Alm07In(w.L.Side, w.F), k + "the sidebar does not move");
                                    Alm07Side(w, sideH, k + "after Got it: ");
                                    w.L.Side.Width = MainLayout.SideNarrow; w.L.Place(); Application.DoEvents();
                                    Alm07Side(w, sideH, k + "after Got it, folded: ");
                                    Eq(Alm07In(w.L.Column, w.F), Alm07In(w.L.Content, w.F), k + "after Got it, folded: the page fills the column");
                                }
                            }
                    }
            }
            finally { OverlayForm.Dpi = keepDpi; I18nTestState.Restore(snap); Theme.Apply(new AppSettings()); }
        }
    }
}
