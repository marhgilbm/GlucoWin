using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC
{
    /// <summary>QA-01/QA-11: the People page's ID next to each person's name (the main person's row title and each person's
    /// section heading): the ID shown where whole names look alike in the window font, or the one the overlay or an alarm window
    /// added after shortening (FittedTags). The editable names never get it. The headings follow later changes of those IDs in
    /// place: the page isn't rebuilt, so edits, the caret and the focus stay.</summary>
    sealed class PeopleTagView
    {
        readonly Dictionary<string, string> aliases;
        readonly HashSet<string> told;
        readonly Dictionary<string, Tuple<Label, string, bool>> shown = new Dictionary<string, Tuple<Label, string, bool>>(StringComparer.OrdinalIgnoreCase);
        Control owner;

        PeopleTagView(Dictionary<string, string> aliases, HashSet<string> told) { this.aliases = aliases; this.told = told; }

        /// <summary>The view for these settings (the main person and everyone set up).</summary>
        internal static PeopleTagView For(AppSettings s)
        {
            var all = new List<string> { "" };
            all.AddRange((s.People ?? new List<PersonConfig>()).Where(x => x != null).Select(x => x.Id ?? ""));
            var labels = PeopleNames.Labels(s);
            var t = PeopleNames.Shown(s, all, Theme.Base);
            var told = new HashSet<string>(all.Where(id => { string v; return t.TryGetValue(id, out v) && v != PeopleNames.Pick(labels, id); }), StringComparer.OrdinalIgnoreCase);
            return new PeopleTagView(PeopleNames.Aliases(s), told);
        }

        /// <summary>"  #ID" when this person's ID is on screen, otherwise "".</summary>
        internal string Tag(string id)
        {
            id = id ?? "";
            if (told.Contains(id) && aliases.ContainsKey(id)) return "  #" + aliases[id];
            string f = FittedTags.Of(id);
            return f != null ? "  " + f : "";
        }

        /// <summary>A person's section, its heading the name (as typed) and the ID.</summary>
        internal Card Section(Page p, string id, string title)
        {
            var c = p.Section(title + Tag(id), true);
            Track(id, p.LastTitle, title, true, p);
            return c;
        }

        /// <summary>The main person's row, its title followed by the ID.</summary>
        internal Label MainRow(Card g, string id, string title, string desc, Control input)
        {
            var l = g.Row(title + Tag(id), desc, input);
            Track(id, l, title, false, g);
            return l;
        }

        internal Label LabelOf(string id) { Tuple<Label, string, bool> t; return shown.TryGetValue(id ?? "", out t) ? t.Item1 : null; }

        void Track(string id, Label l, string title, bool section, Control where)
        {
            shown[id ?? ""] = Tuple.Create(l, title, section);
            if (owner != null || where == null) return;
            owner = where;
            FittedTags.Changed += Refresh;
            where.Disposed += delegate { FittedTags.Changed -= Refresh; };
        }

        /// <summary>Sets each title to its name and current ID, only where it changed (no rebuild, no focus change).</summary>
        void Refresh()
        {
            if (owner == null || owner.IsDisposed) return;
            if (owner.InvokeRequired) { owner.BeginInvoke((Action)Refresh); return; }
            foreach (var kv in shown)
            {
                var l = kv.Value.Item1;
                if (l == null || l.IsDisposed) continue;
                string t = kv.Value.Item2 + Tag(kv.Key);
                if (kv.Value.Item3) t = Page.TitleText(t);
                if (l.Text != t) l.Text = t;
            }
        }
    }
}
