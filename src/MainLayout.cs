using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC
{
    /// <summary>ALM-07: the main window's frame. The sidebar (logo, menu, value card with Adjust mode) on the left at the
    /// window's full height, and to its right a column with the page area and, above it, a pending notice such as the
    /// alarm limits notice. A notice there never takes height from the sidebar (as a strip across the whole window it pushed
    /// the menu over the value card), and it stays when pages change: Navigate replaces only Content's controls. Used by the
    /// main window and by its layout test; the window adds the painting, tooltips and events.</summary>
    sealed class MainLayout
    {
        internal static int SideWide { get { return Theme.S(236); } }
        internal static int SideNarrow { get { return Theme.S(68); } }
        /// <summary>The window's designed inside size and its minimum outer size (lowered to fit a small work area, never raised).</summary>
        internal static Size DesignedClient { get { return new Size(Theme.S(1120), Theme.S(760)); } }
        internal static Size MinWindow { get { return new Size(Theme.S(860), Theme.S(560)); } }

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
            Adj = new FlatBtn(I18n.T("Adjust mode"), true, "", delegate { quick(); });
            Adj.Location = new Point(Theme.S(18), Theme.S(96));
            Adj.Width = Theme.S(200);
            Status.Controls.Add(Adj);
            AdjMini = new FlatBtn("", true, "", delegate { quick(); });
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

        /// <summary>Shows a notice strip above the page area. It wraps to the column's width, also when the sidebar folds or
        /// opens without the window changing size.</summary>
        internal void ShowNotice(Panel notice)
        {
            Column.SuspendLayout();
            Column.Controls.Add(notice); // added after Content, so docked first: at the top, and Content fills the rest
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
