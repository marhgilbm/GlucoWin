using System;
using System.Globalization;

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

        /// <summary>An exception with its type and stack trace for the log, with GlucoWin's own message in English.</summary>
        public static string LogDetail(object exception)
        {
            var ex = exception as Exception;
            if (ex == null) return exception == null ? "" : exception.ToString();
            string full = ex.ToString();
            var en = ex.Data[DataKey] as string;
            if (en == null || string.IsNullOrEmpty(ex.Message)) return full;
            int at = full.IndexOf(ex.Message, StringComparison.Ordinal);
            return at < 0 ? full : full.Substring(0, at) + en + full.Substring(at + ex.Message.Length);
        }
    }
}
