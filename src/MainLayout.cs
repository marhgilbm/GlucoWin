using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC
{
    /// <summary>ALM-07: the main window's frame. The sidebar (logo, menu, value card with Adjust mode) on the left at the
    /// window's full height, and to its right a column with the page area and, above it, the pending notices (ALM-09: the
    /// Public Beta notice, then the alarm limits notice). A notice there never takes height from the sidebar (as a strip
    /// across the whole window it pushed the menu over the value card), and it stays when pages change: Navigate replaces
    /// only Content's controls. Used by the main window and by its layout tests; the window adds the painting, tooltips and
    /// events.</summary>
    sealed class MainLayout
    {
        internal static int SideWide { get { return Theme.S(236); } }
        internal static int SideNarrow { get { return Theme.S(68); } }
        /// <summary>The window's designed inside size and its minimum outer size (lowered to fit a small work area, never raised).</summary>
        internal static Size DesignedClient { get { return new Size(Theme.S(1120), Theme.S(760)); } }
        internal static Size MinWindow { get { return new Size(Theme.S(860), Theme.S(560)); } }
        /// <summary>ALM-08: the Adjust mode pencil (Segoe MDL2 Assets "Edit"), written as an escape so it cannot be lost.</summary>
        internal const string PencilGlyph = "\uE70F";
        /// <summary>Notice order from the top (ALM-09).</summary>
        internal const int BetaNoticeOrder = 0, AlarmNoticeOrder = 1;

        internal readonly Panel Side, Column, Content;
        internal readonly DBPanel Logo, Status;
        internal readonly IconBtn Toggle;
        internal readonly FlatBtn Adj, AdjMini;
        internal readonly List<NavButton> Navs = new List<NavButton>();
        /// <summary>A menu row's own height (before FitNav shares a short window's room).</summary>
        internal int NavNatural;

        /// <param name="nav">icon, text, page index per menu row, top to bottom</param>
        internal MainLayout(Form form, bool collapsed, string[][] nav, Action<int> go, Action toggle, Action quick)
        {
            Side = new Panel { Dock = DockStyle.Left, Width = collapsed ? SideNarrow : SideWide, BackColor = Theme.Side };
            Logo = new DBPanel { Dock = DockStyle.Top, Height = Theme.S(78), BackColor = Theme.Side };
            Toggle = new IconBtn("\uE700", delegate { toggle(); });
            Logo.Controls.Add(Toggle);
            for (int i = nav.Length - 1; i >= 0; i--)
            {
                var b = new NavButton(nav[i][0], nav[i][1]);
                int idx = int.Parse(nav[i][2]);
                b.Tag = idx;
                b.Click += delegate { go(idx); };
                Navs.Insert(0, b);
                Side.Controls.Add(b);
            }
            Side.Controls.Add(Logo);
            Status = new DBPanel { Dock = DockStyle.Bottom, Height = Theme.S(150), BackColor = Theme.Side };
            Adj = new FlatBtn(I18n.T("Adjust mode"), true, PencilGlyph, delegate { quick(); });
            Adj.Location = new Point(Theme.S(18), Theme.S(96));
            Adj.Width = Theme.S(200);
            Status.Controls.Add(Adj);
            AdjMini = new FlatBtn("", true, PencilGlyph, delegate { quick(); });
            // only the pencil is drawn; the text is its name for screen readers (UI Automation reads the window text)
            AdjMini.IconOnly = true;
            AdjMini.Text = AdjMini.AccessibleName = I18n.T("Adjust mode");
            AdjMini.Size = new Size(Theme.S(44), Adj.Height);
            AdjMini.Location = new Point((SideNarrow - AdjMini.Width) / 2, Theme.S(96));
            Status.Controls.Add(AdjMini);
            Side.Controls.Add(Status);
            NavNatural = Navs[0].Height;

            Content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            Column = new Panel { Name = "pageColumn", Dock = DockStyle.Fill, BackColor = Theme.Bg };
            Column.Controls.Add(Content);
            form.Controls.Add(Column);
            form.Controls.Add(Side); // docked before the column: the column fills what the sidebar leaves
        }

        /// <summary>On a short window the menu rows share the room above the value card instead of covering it.</summary>
        internal void FitNav()
        {
            if (Navs.Count == 0 || NavNatural == 0) return;
            int h = SideCard.NavRowHeight(Side.ClientSize.Height - Logo.Height - Status.Height, Navs.Count, NavNatural, Theme.S(36));
            foreach (var b in Navs) if (b.Height != h) b.Height = h;
        }

        /// <summary>Places the menu button and shows the Adjust mode button for the sidebar's width; true when folded.</summary>
        internal bool Place()
        {
            bool narrow = Side.Width < Theme.S(150);
            Toggle.Location = narrow
                ? new Point((Side.Width - Toggle.Width) / 2, Theme.S(21))
                : new Point(Side.Width - Toggle.Width - Theme.S(12), Theme.Mecha ? Theme.S(6) : Theme.S(21));
            Adj.Visible = !narrow;
            AdjMini.Visible = narrow;
            AdjMini.Left = (Side.Width - AdjMini.Width) / 2;
            return narrow;
        }

        readonly List<KeyValuePair<int, Panel>> notices = new List<KeyValuePair<int, Panel>>();

        /// <summary>Shows a notice strip above the page area, at its place among the other notices (order: lower is higher
        /// up). It wraps to the column's width, also when the sidebar folds or opens without the window changing size.</summary>
        internal void ShowNotice(Panel notice, int order)
        {
            Column.SuspendLayout();
            Column.Controls.Add(notice);
            notices.Add(new KeyValuePair<int, Panel>(order, notice));
            // docking runs from the last child to the first: Content first in the list (it fills what is left), then the
            // notices from the lowest to the topmost, which is docked first
            Column.Controls.SetChildIndex(Content, 0);
            int i = 1;
            foreach (var n in notices.OrderByDescending(x => x.Key)) Column.Controls.SetChildIndex(n.Value, i++);
            Column.ResumeLayout(true);
            EventHandler wrap = delegate { WrapNotice(notice); };
            Column.Resize += wrap;
            notice.Disposed += delegate { Column.Resize -= wrap; };
            WrapNotice(notice);
        }

        /// <summary>Takes a notice away; the page gets its room back at once.</summary>
        internal void RemoveNotice(Panel notice)
        {
            if (notice == null) return;
            notices.RemoveAll(x => x.Value == notice);
            if (notice.Parent != null) notice.Parent.Controls.Remove(notice);
            notice.Dispose();
        }

        void WrapNotice(Panel notice)
        {
            if (notice.IsDisposed) return;
            int w = Math.Max(Theme.S(200), Math.Min(Theme.S(760), Column.ClientSize.Width - Theme.S(60)));
            foreach (var name in new[] { "title", "text", "actions" })
            {
                var c = notice.Controls.Find(name, true).FirstOrDefault();
                if (c != null) c.MaximumSize = new Size(w, 0);
            }
        }
    }
}
