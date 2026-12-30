namespace GlucoPC.Tests
{
    /// <summary>QA-02: the interactive harness's verdict on one real Save and connect click. A press that never reached the
    /// button must be reported as undelivered, with where it was lost (refused by Windows, never processed, processed off
    /// the button, processed but not received, the button moved or was covered), never as a pass; a click that arrived but
    /// did not commit exactly once and write the settings is an app result, not an input one. Only one delivered click that
    /// commits once, writes and leaves nothing unsaved passes.</summary>
    static partial class Runner
    {
        static ClickCheck.Facts Qa15Delivered()
        {
            return new ClickCheck.Facts { SentDown = true, SentUp = true, LowRecording = true, LowDown = 1, LowUp = 1, LowDownOnTarget = 1,
                AppDown = true, AppUp = true, AppClick = true, Commits = 1, Writes = 1 };
        }

        /// <summary>Would fail if any undelivered or partial click were classed as a pass, or a single delivered click that
        /// commits once were not.</summary>
        static void Test_QA15_Click01_Classify()
        {
            var ok = Qa15Delivered();
            Eq(ClickCheck.Pass, ClickCheck.Classify(ok), "QA15 click: one delivered click that commits once and writes passes");
            Ok(ClickCheck.IsPass(ok), "QA15 click: IsPass agrees");

            var cases = new System.Collections.Generic.List<System.Tuple<string, System.Action<ClickCheck.Facts>, string>>
            {
                System.Tuple.Create("covered at the press", (System.Action<ClickCheck.Facts>)(f => f.CoveredAtPress = true), ClickCheck.Covered),
                System.Tuple.Create("SendInput refused the press", (System.Action<ClickCheck.Facts>)(f => { f.SentDown = false; f.LowDown = 0; f.LowDownOnTarget = 0; f.AppDown = f.AppUp = f.AppClick = false; f.Commits = f.Writes = 0; }), ClickCheck.Refused),
                System.Tuple.Create("never processed by Windows", (System.Action<ClickCheck.Facts>)(f => { f.LowDown = f.LowUp = f.LowDownOnTarget = 0; f.AppDown = f.AppUp = f.AppClick = false; f.Commits = f.Writes = 0; f.StillDirty = true; }), ClickCheck.NotProcessed),
                System.Tuple.Create("processed off the button", (System.Action<ClickCheck.Facts>)(f => { f.LowDownOnTarget = 0; f.AppDown = f.AppUp = f.AppClick = false; f.Commits = f.Writes = 0; f.StillDirty = true; }), ClickCheck.OffTarget),
                System.Tuple.Create("processed but not received", (System.Action<ClickCheck.Facts>)(f => { f.AppDown = f.AppUp = f.AppClick = false; f.Commits = f.Writes = 0; f.StillDirty = true; }), ClickCheck.NotReceived),
                System.Tuple.Create("no low-level record and not received", (System.Action<ClickCheck.Facts>)(f => { f.LowRecording = false; f.LowDown = f.LowUp = f.LowDownOnTarget = 0; f.AppDown = f.AppUp = f.AppClick = false; f.Commits = f.Writes = 0; f.StillDirty = true; }), ClickCheck.Unrecorded),
                System.Tuple.Create("button moved between press and release", (System.Action<ClickCheck.Facts>)(f => { f.Moved = true; f.AppClick = false; f.Commits = f.Writes = 0; f.StillDirty = true; }), ClickCheck.MovedOrCovered),
                System.Tuple.Create("pressed, no Click", (System.Action<ClickCheck.Facts>)(f => { f.AppClick = false; f.Commits = f.Writes = 0; f.StillDirty = true; }), ClickCheck.NoClick),
                System.Tuple.Create("delivered, nothing committed", (System.Action<ClickCheck.Facts>)(f => { f.Commits = f.Writes = 0; f.StillDirty = true; }), ClickCheck.NotCommitted),
                System.Tuple.Create("delivered, committed twice", (System.Action<ClickCheck.Facts>)(f => { f.Commits = 2; f.Writes = 2; }), ClickCheck.CommittedTwice),
                System.Tuple.Create("delivered, committed, not written", (System.Action<ClickCheck.Facts>)(f => f.Writes = 0), ClickCheck.NotWritten),
                System.Tuple.Create("delivered, committed, still unsaved", (System.Action<ClickCheck.Facts>)(f => f.StillDirty = true), ClickCheck.StillUnsaved),
            };
            foreach (var c in cases)
            {
                var f = Qa15Delivered(); c.Item2(f);
                string got = ClickCheck.Classify(f);
                Eq(c.Item3, got, "QA15 click: " + c.Item1 + " is classed as \"" + c.Item3 + "\"");
                Ok(!ClickCheck.IsPass(f), "QA15 click: " + c.Item1 + " is not a pass");
                Ok(ClickCheck.IsUndelivered(f) == (c.Item3 != ClickCheck.NotCommitted && c.Item3 != ClickCheck.CommittedTwice && c.Item3 != ClickCheck.NotWritten && c.Item3 != ClickCheck.StillUnsaved),
                    "QA15 click: " + c.Item1 + (ClickCheck.IsUndelivered(f) ? " is flagged as undelivered input" : " is an app result, not undelivered input"));
            }
        }
    }
}
