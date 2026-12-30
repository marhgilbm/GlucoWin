namespace GlucoPC.Tests
{
    /// <summary>QA-02: what happened to one real pointer click on Save and connect, from what the harness recorded along the
    /// way: SendInput's answer, the low-level mouse hook (did Windows process the press, and where), the window under the
    /// pointer at the press and at the release, the button's bounds at both, the button's own MouseDown, MouseUp and Click,
    /// and afterwards the commits, settings writes and unsaved state. Undelivered input (lost before or inside Windows, or
    /// the target moved or covered) is told apart from an app result (the click arrived but the save didn't happen once).
    /// Only one delivered click that commits once, writes and leaves nothing unsaved is a pass. Shared by the interactive
    /// harness and the regression tests; it reads nothing itself.</summary>
    static class ClickCheck
    {
        internal const string Pass = "pass: delivered, committed once, written";
        internal const string Covered = "undelivered: another window was under the pointer at the press";
        internal const string Refused = "undelivered: SendInput refused the input";
        internal const string NotProcessed = "undelivered: Windows never processed the press (no low-level event)";
        internal const string OffTarget = "undelivered: Windows processed the press away from the button";
        internal const string NotReceived = "undelivered: Windows processed the press on the button, the button never received it";
        internal const string Unrecorded = "undelivered: the button never received the press (no low-level record to say where it was lost)";
        internal const string MovedOrCovered = "undelivered: the button moved or was covered between the press and the release";
        internal const string NoClick = "undelivered: the button was pressed but no Click followed";
        internal const string NotCommitted = "app: the click arrived but nothing was committed";
        internal const string CommittedTwice = "app: the click arrived but was committed more than once";
        internal const string NotWritten = "app: committed but the settings file was not written";
        internal const string StillUnsaved = "app: committed but unsaved changes remain";

        internal sealed class Facts
        {
            public bool SentDown, SentUp, CoveredAtPress, CoveredAtRelease, Moved, LowRecording, AppDown, AppUp, AppClick, StillDirty;
            public int LowDown, LowUp, LowDownOnTarget, Commits, Writes;
        }

        internal static string Classify(Facts f)
        {
            if (f.CoveredAtPress) return Covered;
            if (!f.SentDown || !f.SentUp) return Refused;
            if (!f.AppDown)
            {
                if (f.Moved || f.CoveredAtRelease) return MovedOrCovered;
                if (!f.LowRecording) return Unrecorded;
                if (f.LowDown == 0) return NotProcessed;
                if (f.LowDownOnTarget == 0) return OffTarget;
                return NotReceived;
            }
            if (!f.AppClick) return f.Moved || f.CoveredAtRelease ? MovedOrCovered : NoClick;
            if (f.Commits == 0) return NotCommitted;
            if (f.Commits > 1) return CommittedTwice;
            if (f.Writes < 1) return NotWritten;
            if (f.StillDirty) return StillUnsaved;
            return Pass;
        }

        internal static bool IsPass(Facts f) { return Classify(f) == Pass; }
        internal static bool IsUndelivered(Facts f) { return Classify(f).StartsWith("undelivered"); }
    }
}
