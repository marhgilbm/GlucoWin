using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    // RC4, L10 and L11: the Terms screen on short screens, and what it tells screen readers.
    //
    // L10: on a short screen (1518x814 at 125 %, a 754-pixel free area) the Terms text was laid over the two required
    // boxes. The screens are simulated here in logical units: Windows Forms scales the fonts and the spacing together,
    // so a free area of H pixels at scale k is the same layout as H/k units at 100 %. The real 125 % rendering is checked
    // in Windows Sandbox (tests\interactive, RC4 phase C).
    //
    // L11: the RC3 evidence said the boxes and buttons were "Pane" with no check state. That came from the managed .NET
    // UI Automation client (Windows PowerShell 5.1), which does not bridge to MSAA. Windows' own UI Automation (what
    // Narrator uses) and MSAA report them as a check box with its state and as buttons with Enabled; these tests keep the
    // dialog's controls the standard Windows Forms controls whose accessibility objects say so.
    partial class Runner
    {
        /// <summary>A simulated screen: its free area in pixels and its scale, and the free area in units at 100 %.</summary>
        sealed class L10Screen
        {
            public string Name; public int W, H; public float K;
            public Rectangle Logical { get { return new Rectangle(0, 0, (int)(W / K), (int)(H / K)); } }
        }

        // free areas (screen less a 48-unit taskbar at that scale); the first is the screen L10 was seen on
        static readonly L10Screen[] L10Screens =
        {
            new L10Screen { Name = "1518x814 at 125 % (the L10 screen)", W = 1518, H = 754, K = 1.25f },
            new L10Screen { Name = "1366x768 at 100 %", W = 1366, H = 720, K = 1f },
            new L10Screen { Name = "1366x768 at 125 %", W = 1366, H = 708, K = 1.25f },
            new L10Screen { Name = "1280x720 at 100 %", W = 1280, H = 672, K = 1f },
            new L10Screen { Name = "1280x800 at 150 %", W = 1280, H = 728, K = 1.5f },
            new L10Screen { Name = "1920x1080 at 150 %", W = 1920, H = 1008, K = 1.5f },
            new L10Screen { Name = "1920x1080 at 200 %", W = 1920, H = 984, K = 2f },
            new L10Screen { Name = "2560x1440 at 200 %", W = 2560, H = 1344, K = 2f },
            new L10Screen { Name = "1024x768 at 100 %", W = 1024, H = 720, K = 1f },
        };

        static readonly TermsGate.Result[] L10Reasons = { TermsGate.Result.FirstAcceptance, TermsGate.Result.Reacceptance, TermsGate.Result.RecordUnreadable, TermsGate.Result.LegacyRecord };

        /// <summary>c's bounds in the dialog's client coordinates (the reading part at its current scroll position).</summary>
        static Rectangle L10Rect(Form dlg, Control c)
        {
            var r = c.Bounds;
            for (var p = c.Parent; p != null && p != dlg; p = p.Parent) r.Offset(p.Location);
            return r;
        }

        /// <summary>The part of the dialog that is really visible: its client area less its padding.</summary>
        static Rectangle L10Client(Form dlg)
        {
            return new Rectangle(dlg.Padding.Left, dlg.Padding.Top, dlg.ClientSize.Width - dlg.Padding.Horizontal, dlg.ClientSize.Height - dlg.Padding.Vertical);
        }

        /// <summary>The part of the reading area that can be seen (less its scroll bar).</summary>
        static Rectangle L10ReadingView(TermsDialog dlg)
        {
            var r = L10Rect(dlg, dlg.Scroller);
            return new Rectangle(r.X, r.Y, dlg.Scroller.ClientSize.Width, dlg.Scroller.ClientSize.Height);
        }

        /// <summary>The deepest control under point pt (dialog client coordinates), front-most first, as a click finds it.</summary>
        static Control L10Hit(Control root, Point pt)
        {
            foreach (Control c in root.Controls)
            {
                if (!c.Bounds.Contains(pt)) continue;
                var inner = L10Hit(c, new Point(pt.X - c.Left, pt.Y - c.Top));
                return inner ?? c;
            }
            return null;
        }

        static TermsDialog L10Open(LegalDoc d, TermsGate.Result why, AppSettings s, L10Screen sc)
        {
            return L10Place(new TermsDialog(d, d, why, s, false), sc);
        }

        /// <summary>Sizes an open dialog as it would open on screen sc (its minimum and start size for that free area).</summary>
        static TermsDialog L10Place(TermsDialog dlg, L10Screen sc)
        {
            // real (hidden) windows, so that scrolling moves the reading part as it does on screen
            var h = dlg.Scroller.Handle; h = dlg.Reading.Handle; h = dlg.Doc.Handle; h = dlg.Bottom.Handle;
            var wa = sc.Logical;
            wa = new Rectangle(0, 0, Theme.S(wa.Width), Theme.S(wa.Height));
            dlg.MinimumSize = TermsDialog.MinSize(wa);
            dlg.Size = TermsDialog.StartSize(wa);
            dlg.Fit(); dlg.PerformLayout(); dlg.Fit(); dlg.PerformLayout();
            return dlg;
        }

        /// <summary>Everything L10 asks of one layout. Returns false (with the reason) at the first problem.</summary>
        static bool L10Check(TermsDialog dlg, string w, bool needSafetyAtStart)
        {
            var client = L10Client(dlg);
            bool ok = true;
            Action<bool, string> chk = (c, m) => { if (!c) { ok = false; Fail(w + m); } };
            var bottom = L10Rect(dlg, dlg.Bottom);
            chk(client.Contains(bottom), ": the bottom part (boxes, buttons) is inside the window " + bottom + " in " + client);
            foreach (var c in new Control[] { dlg.AgreeBox, dlg.SafetyBox, dlg.AgreeButton, dlg.DeclineButton, dlg.ExportButton })
            {
                if (c == null) continue;
                var r = L10Rect(dlg, c);
                chk(r.Width > 0 && r.Height > 0 && client.Contains(r), ": \"" + c.Text + "\" can be seen without scrolling or maximizing " + r + " in " + client);
                var mid = new Point(r.X + Math.Min(r.Width / 2, Theme.S(40)), r.Y + r.Height / 2);
                var hit = L10Hit(dlg, mid);
                chk(hit == c, ": a click on \"" + c.Text + "\" reaches it (got " + (hit == null ? "nothing" : hit.GetType().Name + " " + hit.Text) + ")");
            }
            foreach (var c in new[] { dlg.AgreeBox, dlg.SafetyBox })
                chk(c.Height >= TermsDialog.CheckHeight(c, c.Width), ": all of \"" + c.Text + "\" is shown (" + c.Height + " < " + TermsDialog.CheckHeight(c, c.Width) + ")");
            var read = L10Rect(dlg, dlg.Scroller);
            chk(!read.IntersectsWith(bottom), ": the reading part and the bottom part do not overlap");
            chk(dlg.Doc.Height >= TermsDialog.MinDocHeight, ": the Terms text keeps at least its minimum height (" + dlg.Doc.Height + ")");
            var doc = L10Rect(dlg, dlg.Doc);
            // the reading part clips what is scrolled out of it: what can be seen of the Terms text never reaches the bottom part
            var docSeen = Rectangle.Intersect(doc, L10ReadingView(dlg));
            chk(docSeen.IsEmpty || !docSeen.IntersectsWith(bottom), ": the Terms text never covers the boxes or buttons " + docSeen + " / " + bottom);
            chk(L10ReadingView(dlg).Bottom <= bottom.Top, ": the reading part ends above the bottom part");
            var safety = L10Rect(dlg, dlg.SafetyNotice);
            chk(!safety.IntersectsWith(doc), ": the safety notice and the Terms text do not overlap");
            if (needSafetyAtStart)
                chk(dlg.Scroller.AutoScrollPosition == Point.Empty && L10ReadingView(dlg).Contains(safety), ": the safety notice is fully visible when the screen opens " + safety + " in " + L10ReadingView(dlg));
            // every label of the reading part is fully laid out (no text cut by a fixed height)
            foreach (var l in dlg.Reading.Controls.OfType<Label>())
                chk(l.Height >= l.GetPreferredSize(new Size(l.MaximumSize.Width, 0)).Height, ": the notice \"" + l.Text.Substring(0, Math.Min(30, l.Text.Length)) + "...\" is shown in full");
            return ok;
        }

        /// <summary>L10-T1. Every language, every reason the screen is shown, every simulated screen: the boxes, their full
        /// texts and the buttons are visible and reachable without maximizing; the Terms text keeps its own space and never
        /// covers them; the safety notice is visible; nothing overlaps. On the L10 screen nothing has to scroll at all.</summary>
        static void Test_L10_TermsShortScreenAndTranslations()
        {
            string lang0 = I18n.Lang;
            var cul = System.Threading.Thread.CurrentThread.CurrentUICulture;
            try
            {
                CleanLegal();
                var d = Legal.Terms;
                Ok(d != null && d.Valid && d.Text.Length > 5000, "L10-T1 setup: the real Terms text is used (" + (d == null ? 0 : d.Text.Length) + " characters)");
                int cases = 0, bad = 0;
                foreach (var lang in I18n.Languages.Select(x => x[0]))
                {
                    I18n.Init(lang);
                    // every reason in Spanish and English; elsewhere the first acceptance and the damaged record (the longest notice)
                    foreach (var why in (lang == "es" || lang == "en") ? L10Reasons : new[] { TermsGate.Result.FirstAcceptance, TermsGate.Result.RecordUnreadable })
                        foreach (int fontPct in new[] { 100, 140 })
                        {
                            var s = DialogSettings(); s.UiFontScale = fontPct; Theme.Apply(s);
                            using (var dlg0 = new TermsDialog(d, d, why, s, false))
                                foreach (var sc in L10Screens)
                                {
                                    var dlg = L10Place(dlg0, sc);
                                    cases++;
                                    string w = "L10-T1 " + lang + ", " + why + ", " + sc.Name + ", text " + fontPct + " %";
                                    // the safety notice fully visible at the start: on every screen but the very large text on the
                                    // smallest ones, where the reading part scrolls (checked separately below)
                                    if (!L10Check(dlg, w, fontPct == 100)) bad++;
                                    if (dlg.Scroller.AutoScrollMinSize != Size.Empty)
                                    {
                                        // the reading part scrolls: its scroll range covers all of the Terms text box, so scrolling reaches it
                                        // (real scrolling is checked in Windows Sandbox: hidden windows have no scroll range)
                                        var docIn = dlg.Doc.Bounds; docIn.Offset(dlg.Reading.Left, dlg.Reading.Top - dlg.Scroller.AutoScrollPosition.Y);
                                        Ok(docIn.Top >= 0 && docIn.Bottom <= dlg.Scroller.AutoScrollMinSize.Height && dlg.Reading.Height >= dlg.Scroller.AutoScrollMinSize.Height && docIn.Height >= TermsDialog.MinDocHeight,
                                            w + ": the whole Terms text box is within the reading part's scroll range " + docIn + " in 0.." + dlg.Scroller.AutoScrollMinSize.Height);
                                    }
                                }
                            }
                }
                Ok(cases == (2 * L10Reasons.Length + (I18n.Languages.Length - 2) * 2) * L10Screens.Length * 2 && cases > 500, "L10-T1: " + cases + " layouts checked");
                Eq(0, bad, "L10-T1: layouts with a problem");
                // the Spanish damaged-record screen with the extra notices (Public Beta, a history copy button, a preview
                // warning is not there with the approved Terms) on the L10 screen: the exact RC3 failure
                I18n.Init("es");
                var sx = DialogSettings(); Theme.Apply(sx);
                sx.MainHistoryId = "l10hist"; File.WriteAllText(Safe.HistoryPath(Path.GetFileNameWithoutExtension(sx.MainHistoryFile) + ".csv"), "x");
                try
                {
                    using (var dlg = L10Open(d, TermsGate.Result.RecordUnreadable, sx, L10Screens[0]))
                    {
                        Ok(dlg.ExportButton != null, "L10-T1 RC3 case: the history copy button is there too");
                        Ok(L10Check(dlg, "L10-T1 RC3 case (es, damaged record, 1518x814 at 125 %)", true), "L10-T1 RC3 case: laid out correctly");
                        Ok(dlg.WindowState == FormWindowState.Normal, "L10-T1 RC3 case: not maximized");
                    }
                }
                finally { File.Delete(Safe.HistoryPath(Path.GetFileNameWithoutExtension(sx.MainHistoryFile) + ".csv")); }
                // the window never opens bigger than the free area, and its minimum never exceeds it
                foreach (var sc in L10Screens)
                {
                    var wa = new Rectangle(0, 0, Theme.S(sc.Logical.Width), Theme.S(sc.Logical.Height));
                    var st = TermsDialog.StartSize(wa); var mn = TermsDialog.MinSize(wa);
                    Ok(st.Height <= wa.Height && st.Width <= wa.Width && mn.Height <= wa.Height && mn.Width <= wa.Width && st.Height >= mn.Height,
                        "L10-T1 " + sc.Name + ": the window opens within the free area " + st + " (minimum " + mn + ") in " + wa.Size);
                }
            }
            finally
            {
                I18n.Init(lang0); System.Threading.Thread.CurrentThread.CurrentUICulture = cul;
                Theme.Apply(DialogSettings()); CleanLegal();
            }
        }

        /// <summary>L10-T2. Resizing: shrinking to the minimum, growing, maximized-size and back, very narrow and very short
        /// windows; after every step the layout is still right and a click lands on each box and button.</summary>
        static void Test_L10_TermsHitTestingAndResize()
        {
            string lang0 = I18n.Lang;
            try
            {
                CleanLegal();
                var d = Legal.Terms;
                foreach (var lang in new[] { "es", "en", "de", "ru" })
                {
                    I18n.Init(lang);
                    var s = DialogSettings(); Theme.Apply(s);
                    using (var dlg = L10Open(d, TermsGate.Result.RecordUnreadable, s, L10Screens[0]))
                    {
                        var start = dlg.Size;
                        var steps = new[] { dlg.MinimumSize, new Size(Theme.S(1200), Theme.S(900)), start, new Size(dlg.MinimumSize.Width, start.Height),
                            new Size(start.Width, dlg.MinimumSize.Height), new Size(Theme.S(1500), Theme.S(600)), start };
                        int i = 0;
                        foreach (var sz in steps)
                        {
                            dlg.Size = sz; dlg.Fit(); dlg.PerformLayout();
                            string w = "L10-T2 " + lang + " step " + (i++) + " (" + dlg.Size.Width + "x" + dlg.Size.Height + ")";
                            Ok(L10Check(dlg, w, false), w + ": laid out correctly");
                        }
                        Ok(dlg.Size == start, "L10-T2 " + lang + ": back to the start size");
                        Ok(L10Check(dlg, "L10-T2 " + lang + " after resizing", true), "L10-T2 " + lang + ": after the resizing the safety notice is visible again at the top");
                        // a click lands on each box: it toggles it, and only it
                        dlg.AgreeBox.Checked = false; dlg.SafetyBox.Checked = false;
                        var r = L10Rect(dlg, dlg.SafetyBox);
                        var hit = L10Hit(dlg, new Point(r.X + Theme.S(8), r.Y + Theme.S(8))) as CheckBox;
                        Ok(hit == dlg.SafetyBox, "L10-T2 " + lang + ": the check mark of the second box is under the pointer");
                        r = L10Rect(dlg, dlg.AgreeBox);
                        hit = L10Hit(dlg, new Point(r.Right - Theme.S(20), r.Bottom - Theme.S(4))) as CheckBox;
                        Ok(hit == dlg.AgreeBox, "L10-T2 " + lang + ": the end of the first box's text is the first box");
                    }
                }
            }
            finally { I18n.Init(lang0); Theme.Apply(DialogSettings()); CleanLegal(); }
        }

        /// <summary>L10-T3. The new layout changes nothing about consent: both boxes start unchecked on every screen size,
        /// Agree stays off until both are checked, a resize never checks or accepts, Enter has no default button, Decline
        /// and Escape accept nothing, the approved Terms are the same bytes and hash, and nothing is recorded until Agree.</summary>
        static void Test_L10_ConsentStillRequired()
        {
            string lang0 = I18n.Lang;
            try
            {
                CleanLegal();
                var d = Legal.Terms;
                string hash = d.Sha256; int len = d.Bytes.Length;
                Ok(d.Approved && d.Valid, "L10-T3: the approved Terms verify");
                I18n.Init("es");
                foreach (var sc in L10Screens)
                {
                    var s = DialogSettings(); Theme.Apply(s);
                    using (var dlg = L10Open(d, TermsGate.Result.RecordUnreadable, s, sc))
                    {
                        string w = "L10-T3 " + sc.Name + ": ";
                        Ok(!dlg.AgreeBox.Checked && !dlg.SafetyBox.Checked && !dlg.AgreeButton.Enabled, w + "both boxes unchecked, Agree off");
                        dlg.Size = dlg.MinimumSize; dlg.Fit(); dlg.Size = new Size(Theme.S(1400), Theme.S(1000)); dlg.Fit();
                        Ok(!dlg.AgreeBox.Checked && !dlg.SafetyBox.Checked && !dlg.AgreeButton.Enabled, w + "after resizing: still unchecked, Agree off");
                        Ok(dlg.AcceptButton == null && dlg.CancelButton == dlg.DeclineButton, w + "no default button; Escape is Decline");
                        dlg.SafetyBox.Checked = true;
                        Ok(!dlg.AgreeButton.Enabled && !dlg.TryAccept(), w + "only the safety box: not accepted");
                        dlg.SafetyBox.Checked = false; dlg.AgreeBox.Checked = true;
                        Ok(!dlg.AgreeButton.Enabled && !dlg.TryAccept(), w + "only the Terms box: not accepted");
                        Ok(!dlg.Accepted && Events() == 0, w + "nothing recorded");
                    }
                }
                Eq(TermsGate.Result.FirstAcceptance, TermsGate.Evaluate(d), "L10-T3: without Agree, GlucoWin is still not allowed to start (no connection can start)");
                // and with both boxes on a short screen, Agree works and records once
                var s2 = DialogSettings(); Theme.Apply(s2);
                using (var dlg = L10Open(d, TermsGate.Result.FirstAcceptance, s2, L10Screens[0]))
                {
                    dlg.AgreeBox.Checked = true; dlg.SafetyBox.Checked = true;
                    Ok(dlg.AgreeButton.Enabled && dlg.TryAccept(), "L10-T3: both boxes on the L10 screen: accepted");
                }
                Eq(1, Events(), "L10-T3: recorded exactly once");
                Eq(TermsGate.Result.Accepted, TermsGate.Evaluate(d), "L10-T3: accepted");
                Legal.Reset();
                Ok(Legal.Terms.Sha256 == hash && Legal.Terms.Bytes.Length == len && Legal.Terms.Valid, "L10-T3: the approved Terms text and hash are unchanged");
            }
            finally { I18n.Init(lang0); Theme.Apply(DialogSettings()); CleanLegal(); }
        }

        /// <summary>L11-T1. What screen readers are given for the boxes: standard Windows Forms check boxes (not drawn by
        /// GlucoWin), whose accessibility object says check box, with the full translated text as the name, and reports
        /// Checked exactly when the box is checked; the safety notice and the Terms text have names and their full text.</summary>
        static void Test_L11_TermsRolesAndToggleState()
        {
            string lang0 = I18n.Lang;
            try
            {
                CleanLegal();
                var d = Legal.Terms;
                foreach (var lang in I18n.Languages.Select(x => x[0]))
                {
                    I18n.Init(lang);
                    var s = DialogSettings(); Theme.Apply(s);
                    using (var dlg = L10Open(d, TermsGate.Result.RecordUnreadable, s, L10Screens[0]))
                    {
                        string w = "L11-T1 " + lang + ": ";
                        var h = dlg.Handle;
                        foreach (var c in new[] { dlg.AgreeBox, dlg.SafetyBox })
                        {
                            Ok(c.GetType() == typeof(CheckBox), w + "a standard Windows Forms check box");
                            var a = c.AccessibilityObject;
                            Eq(AccessibleRole.CheckButton, a.Role, w + "role check box");
                            Ok(a.Name == c.Text && c.Text.Length > 20 && c.Text == I18n.T(c == dlg.AgreeBox ? "He leído y acepto los Términos y condiciones de GlucoWin." : "Entiendo que GlucoWin es solo complementario y que nunca debe ser mi único monitor ni mi única alarma de glucosa."),
                                w + "the name is the full translated text");
                            Ok((a.State & AccessibleStates.Checked) == 0, w + "unchecked at first: not reported as checked");
                            Ok((a.State & AccessibleStates.Focusable) != 0, w + "focusable");
                            Ok(!string.IsNullOrEmpty(a.DefaultAction), w + "has an action (check)");
                            c.Checked = true;
                            Ok((a.State & AccessibleStates.Checked) != 0, w + "checked: reported as checked");
                            c.Checked = false;
                            Ok((a.State & AccessibleStates.Checked) == 0, w + "unchecked again: reported as unchecked");
                            Ok(c.TabStop && c.Enabled, w + "reachable with Tab");
                        }
                        // the accessible action checks the box, as a click or Space does (it does not accept anything)
                        dlg.SafetyBox.AccessibilityObject.DoDefaultAction();
                        Ok(dlg.SafetyBox.Checked && !dlg.AgreeBox.Checked && !dlg.AgreeButton.Enabled && !dlg.Accepted, w + "the accessible action checks the box, and only it");
                        dlg.SafetyBox.Checked = false;
                        var sn = dlg.SafetyNotice;
                        Eq(I18n.T("Aviso importante de seguridad médica"), sn.AccessibleName, w + "the safety notice has its name");
                        string all = string.Join(" ", Descend(sn).OfType<Label>().Select(x => x.Text));
                        Ok(all.Contains(I18n.T("GlucoWin es solo una pantalla complementaria de glucosa. Las lecturas y las alertas pueden ser inexactas, llegar tarde, faltar o no estar disponibles. No dependas de GlucoWin para decisiones médicas, para vigilancia de emergencias ni como tu único monitor o alarma de glucosa. Usa siempre tu dispositivo de glucosa oficial y su app, y sigue las indicaciones de tu profesional de la salud.")),
                            w + "the safety notice's full text is in its labels");
                        Eq(I18n.T("Texto completo de los Términos y condiciones"), dlg.Doc.AccessibleName, w + "the Terms text has its name");
                        Ok(dlg.Doc.TabStop && dlg.Doc.ReadOnly, w + "the Terms text can be reached with Tab and read, not changed");
                        foreach (var line in d.Text.Replace("\r\n", "\n").Split('\n').Where(x => x.StartsWith("## ")).Select(x => x.Substring(3).Replace("**", "").Replace("`", "").Trim()))
                            if (!dlg.Doc.Text.Contains(line)) { Fail(w + "the Terms text has the heading \"" + line + "\""); break; }
                    }
                }
            }
            finally { I18n.Init(lang0); Theme.Apply(DialogSettings()); CleanLegal(); }
        }

        static IEnumerable<Control> Descend(Control c)
        {
            foreach (Control k in c.Controls) { yield return k; foreach (var x in Descend(k)) yield return x; }
        }

        /// <summary>L11-T2. The buttons: standard buttons with the button role and their names; Agree is reported unavailable
        /// until both boxes are checked, and its accessible action does nothing then; the Tab order reads the notices and the
        /// Terms text first, then the two boxes, then the buttons; nothing about the order lets a key or an accessible action
        /// accept without both boxes.</summary>
        static void Test_L11_ButtonsFocusAndAcceptance()
        {
            string lang0 = I18n.Lang;
            try
            {
                CleanLegal();
                var d = Legal.Terms;
                foreach (var lang in new[] { "es", "en", "ja", "ru" })
                {
                    I18n.Init(lang);
                    var s = DialogSettings(); Theme.Apply(s);
                    using (var dlg = L10Open(d, TermsGate.Result.FirstAcceptance, s, L10Screens[0]))
                    {
                        string w = "L11-T2 " + lang + ": ";
                        var h = dlg.Handle;
                        foreach (var b in new[] { dlg.AgreeButton, dlg.DeclineButton })
                        {
                            Ok(b.GetType() == typeof(Button), w + "a standard Windows Forms button");
                            Eq(AccessibleRole.PushButton, b.AccessibilityObject.Role, w + "role button");
                            Ok(b.AccessibilityObject.Name == b.Text.Replace("&&", "\u0001").Replace("&", "").Replace("\u0001", "&") && b.Text.Length > 3, w + "named with its translated text (" + b.Text + ")");
                        }
                        Eq(I18n.T("Aceptar y continuar"), dlg.AgreeButton.Text, w + "Agree's name");
                        Ok((dlg.AgreeButton.AccessibilityObject.State & AccessibleStates.Unavailable) != 0, w + "Agree is reported unavailable at first");
                        dlg.AgreeButton.AccessibilityObject.DoDefaultAction();
                        Ok(!dlg.Accepted && Events() == 0, w + "Agree's accessible action, unavailable: nothing accepted");
                        dlg.AgreeBox.Checked = true;
                        Ok((dlg.AgreeButton.AccessibilityObject.State & AccessibleStates.Unavailable) != 0, w + "one box: still unavailable");
                        dlg.SafetyBox.Checked = true;
                        Ok((dlg.AgreeButton.AccessibilityObject.State & AccessibleStates.Unavailable) == 0, w + "both boxes: Agree reported available");
                        dlg.AgreeBox.Checked = false;
                        Ok((dlg.AgreeButton.AccessibilityObject.State & AccessibleStates.Unavailable) != 0, w + "unchecking one: unavailable again");
                        dlg.SafetyBox.Checked = false;
                        // the Tab order
                        var order = new List<Control>();
                        Control c = null;
                        for (int i = 0; i < 200; i++)
                        {
                            c = dlg.GetNextControl(c, true);
                            if (c == null) break;
                            if (c.TabStop && !(c is Panel) && !(c is TableLayoutPanel) && !(c is FlowLayoutPanel) && !(c is Label && !(c is LinkLabel))) order.Add(c);
                        }
                        int iDoc = order.IndexOf(dlg.Doc), iA = order.IndexOf(dlg.AgreeBox), iS = order.IndexOf(dlg.SafetyBox), iOk = order.IndexOf(dlg.AgreeButton), iNo = order.IndexOf(dlg.DeclineButton);
                        Ok(iDoc >= 0 && iA > iDoc && iS > iA && iOk > iS && iNo > iS, w + "Tab order: Terms text, Terms box, safety box, then the buttons ("
                            + string.Join(", ", order.Select(x => x.GetType().Name)) + ")");
                        Ok(order.OfType<LinkLabel>().Count() >= 1 && order.IndexOf(order.OfType<LinkLabel>().First()) < iDoc, w + "the Privacy Policy link comes before the Terms text");
                        Ok(dlg.AcceptButton == null, w + "Enter never presses Agree by itself");
                    }
                }
                Ok(Events() == 0, "L11-T2: nothing was ever recorded");
            }
            finally { I18n.Init(lang0); Theme.Apply(DialogSettings()); CleanLegal(); }
        }
    }
}
