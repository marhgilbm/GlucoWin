using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace GlucoPC
{
    /// <summary>A message for the user together with its English twin for log.txt (LOG-01).
    ///
    /// Both are made at the same moment from the same English template and the same values, so the log never has to turn
    /// a translated sentence back into English. That matters for privacy: the old reverse translation rewrote words inside
    /// text from a server, so a configured secret such as "Datos-4417-Guardar" became "Data-4417-Guardar" before the log
    /// masked secrets, and the exact-value mask then missed it. Here text from outside GlucoWin is never changed: it is kept
    /// exactly as received (and masked later by Log.W), or, when it is too long to log safely, left out entirely.
    ///
    /// How to add a message: build it with Msg.T("English template {0}", value) where the user sees it, and log
    /// msg.English. Never pass a server's text as a template; wrap it with Msg.External.</summary>
    sealed class Msg
    {
        /// <summary>The longest text from outside GlucoWin (a server's error message, a Windows error) copied into the log.
        /// Longer text is left out whole, never shortened: a cut could keep part of a secret that the mask no longer
        /// recognises.</summary>
        internal const int MaxExternalInLog = 300;

        /// <summary>Key of the English twin of an exception's message in Exception.Data (see Tag).</summary>
        const string DataKey = "GlucoWin.EnglishMessage";

        public static readonly Msg None = new Msg("", "");

        /// <summary>The text in the chosen language, for the window and the tray.</summary>
        public readonly string Shown;
        /// <summary>The same message in English, for log.txt.</summary>
        public readonly string English;

        Msg(string shown, string english) { Shown = shown ?? ""; English = english ?? ""; }

        public bool IsEmpty { get { return Shown.Length == 0 && English.Length == 0; } }

        /// <summary>A translated message. Shown: the template in the chosen language; English: the same template in
        /// English. The values are put in as they are (they are never read as a template).</summary>
        public static Msg T(string template, params object[] args)
        {
            // the template is the English text (the code is written in English), so the log line needs no lookup at all
            if (args == null || args.Length == 0) return new Msg(I18n.T(template), template);
            string en;
            try { en = string.Format(CultureInfo.InvariantCulture, template, args); }
            catch (FormatException) { en = template; }
            return new Msg(I18n.T(template, args), en);
        }

        /// <summary>Text made by GlucoWin that is the same in every language: numbers, codes, punctuation, product names.</summary>
        public static Msg Plain(string text) { return new Msg(text, text); }

        /// <summary>Text from outside GlucoWin (a server's message, a Windows or .NET error). It is shown as it is. The log gets
        /// it unchanged, for Log.W to mask secrets in; only its length is checked, and text over MaxExternalInLog characters
        /// is replaced by a note saying how long it was.</summary>
        public static Msg External(string text)
        {
            text = text ?? "";
            return new Msg(text, text.Length <= MaxExternalInLog ? text : "[" + text.Length + " characters of external text not logged]");
        }

        public static Msg operator +(Msg a, Msg b)
        {
            a = a ?? None; b = b ?? None;
            return new Msg(a.Shown + b.Shown, a.English + b.English);
        }

        /// <summary>Puts the English twin of a message into an exception thrown with the translated text, so the log can
        /// still write it in English (ForLog). The exception's type stays the same, so the code that catches it does not
        /// change.</summary>
        public static TException Tag<TException>(TException ex, Msg m) where TException : Exception
        {
            if (ex != null && m != null) ex.Data[DataKey] = m.English;
            return ex;
        }

        /// <summary>The message of an exception as a Msg: the English twin when GlucoWin made it (Tag), otherwise the
        /// exception's own text as external text.</summary>
        public static Msg Of(Exception ex)
        {
            if (ex == null) return None;
            var en = ex.Data[DataKey] as string;
            return en != null ? new Msg(ex.Message, en) : External(ex.Message);
        }

        /// <summary>An exception's message for the log: English when GlucoWin made it, else the exception's own text.</summary>
        public static string LogMessage(Exception ex) { return ex == null ? "" : Of(ex).English; }

        // Limits for LogDetail (LOG-05). The 300-character rule above applies to each message on its own; these only bound
        // the whole entry, which can hold several messages and stack frames.
        /// <summary>The most exceptions written for one entry: the outer one plus its causes.</summary>
        internal const int MaxDetailExceptions = 8;
        /// <summary>How many levels of causes are followed below the outer exception.</summary>
        internal const int MaxDetailDepth = 6;
        /// <summary>The most stack frames written for each exception.</summary>
        internal const int MaxDetailFrames = 20;
        /// <summary>The longest entry. Parts are added whole, never cut: once the next part does not fit, the entry ends
        /// with DetailOmitted. (Log.W masks secrets after this, so no part is split before masking.)</summary>
        internal const int MaxDetailChars = 6000;
        internal const string DetailOmitted = "[further exception details not logged]";

        /// <summary>An exception for the log: for it and each of its causes, the type, the message (English when GlucoWin made
        /// it, otherwise the exception's own text under the same 300-character rule as other outside text) and the stack
        /// frames. Built from those parts only, never from ex.ToString(), which copies every message, nested ones too, in
        /// full and unchecked. A stack frame gives the method and its parameter types: never values, file names or paths.</summary>
        public static string LogDetail(object exception)
        {
            if (exception == null) return "";
            var ex = exception as Exception;
            if (ex == null)
            {
                // something thrown that is not an Exception: only its type, never its ToString()
                string tn;
                try { tn = exception.GetType().FullName; } catch { tn = "unknown"; }
                return "[non-exception object of type " + tn + "]";
            }
            var sb = new StringBuilder();
            bool full = false;
            Func<string, bool> add = part =>
            {
                if (full) return false;
                if (sb.Length + 1 + part.Length > MaxDetailChars - DetailOmitted.Length - 1) { full = true; return false; }
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(part);
                return true;
            };
            var seen = new HashSet<Exception>(ReferenceIdentity.Instance);
            // depth first, so each exception's causes follow it in order: (exception, depth, label)
            var todo = new List<Tuple<Exception, int, string>> { Tuple.Create(ex, 0, "") };
            int written = 0;
            bool more = false;
            while (todo.Count > 0 && !full)
            {
                var item = todo[0];
                todo.RemoveAt(0);
                Exception e = item.Item1;
                if (e == null || !seen.Add(e)) continue;        // a cause listed twice, or a loop: written once
                if (written >= MaxDetailExceptions || item.Item2 > MaxDetailDepth) { more = true; break; }
                written++;
                if (!add(item.Item3 + TypeName(e) + ": " + SafeMessage(e))) break;
                foreach (var frame in Frames(e)) if (!add("   at " + frame)) break;
                var next = new List<Tuple<Exception, int, string>>();
                var agg = e as AggregateException;
                if (agg != null)
                {
                    // its InnerException is only the first of these: each cause is followed once, from this list
                    IList<Exception> kids = null;
                    try { kids = agg.InnerExceptions; } catch { }
                    if (kids != null)
                        for (int i = 0; i < kids.Count; i++)
                        {
                            if (i >= MaxDetailExceptions) { more = true; break; }
                            next.Add(Tuple.Create(kids[i], item.Item2 + 1, "--- Inner exception " + (i + 1) + " of " + kids.Count + ": "));
                        }
                }
                else
                {
                    Exception inner = null;
                    try { inner = e.InnerException; } catch { }
                    if (inner != null) next.Add(Tuple.Create(inner, item.Item2 + 1, "--- Caused by: "));
                }
                todo.InsertRange(0, next);
            }
            if (full || more) { if (sb.Length > 0) sb.Append('\n'); sb.Append(DetailOmitted); }
            return sb.ToString();
        }

        static string TypeName(Exception e)
        {
            try { return e.GetType().FullName ?? "Exception"; } catch { return "Exception"; }
        }

        /// <summary>One exception's message for LogDetail, never throwing. An AggregateException's own message repeats its
        /// causes' messages, which are written one by one below it, so it gets GlucoWin's English or a fixed summary.</summary>
        static string SafeMessage(Exception e)
        {
            try
            {
                var agg = e as AggregateException;
                if (agg == null) return LogMessage(e);
                var en = e.Data[DataKey] as string;
                if (en != null) return en;
                int n = 0;
                try { n = agg.InnerExceptions.Count; } catch { }
                return "One or more errors occurred (" + n + " inner exception" + (n == 1 ? "" : "s") + ")";
            }
            catch { return "[message not available]"; }
        }

        /// <summary>Up to MaxDetailFrames frames of an exception's stack, each "Namespace.Type.Method(ParameterTypes)". Made
        /// from the method information only: no file names or line numbers (no local paths) and none of the exception's text.</summary>
        static List<string> Frames(Exception e)
        {
            var list = new List<string>();
            try
            {
                var st = new StackTrace(e, false);
                int n = st.FrameCount;
                for (int i = 0; i < n; i++)
                {
                    if (list.Count >= MaxDetailFrames) { list.Add("... " + (n - i) + " more frames"); break; }
                    string f;
                    try
                    {
                        var m = st.GetFrame(i).GetMethod();
                        if (m == null) continue;
                        var ps = m.GetParameters();
                        var names = new string[ps.Length];
                        for (int p = 0; p < ps.Length; p++) names[p] = ps[p].ParameterType.Name;
                        f = (m.DeclaringType != null ? m.DeclaringType.FullName + "." : "") + m.Name + "(" + string.Join(", ", names) + ")";
                    }
                    catch { f = "[frame not available]"; }
                    list.Add(f);
                }
            }
            catch { list.Add("[stack not available]"); }
            return list;
        }

        /// <summary>Compares exceptions by identity, so a cause listed twice, or a loop, is recognised.</summary>
        sealed class ReferenceIdentity : IEqualityComparer<Exception>
        {
            internal static readonly ReferenceIdentity Instance = new ReferenceIdentity();
            public bool Equals(Exception a, Exception b) { return ReferenceEquals(a, b); }
            public int GetHashCode(Exception e) { return RuntimeHelpers.GetHashCode(e); }
        }
    }
}
