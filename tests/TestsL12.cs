using System;
using System.IO;
using System.Linq;

namespace GlucoPC.Tests
{
    partial class Runner
    {
        /// <summary>L12 (found during RC4, present since 2.10.3): the history copy offered on the Terms screen (and before
        /// declining) must find the main person's current history when it has its own ID (history_&lt;id&gt;.csv, after the
        /// main connection was given a new history), not only the old history.csv.</summary>
        static void Test_L12_TermsHistoryCopyFindsMainHistoryById()
        {
            pbNow = H6Now;
            string dir = Paths.Dir;
            var s = new AppSettings(); s.EnsureDefaults(); s.MainHistoryId = "l12main"; s.MainName = "Main";
            string file = s.MainHistoryFile;
            Ok(file == "history_l12main.csv", "L12 setup: the main history file has its ID (" + file + ")");
            // only this test's own histories: other files (the shared history.key above all) belong to the other tests
            Action clean = () => { foreach (var st in new[] { "history", "history_l12main" }) foreach (var f in Directory.GetFiles(dir, st + ".*")) if (!f.EndsWith(".key")) File.Delete(f); };
            clean();
            try
            {
                Ok(!HistoryReader.Any(s), "L12: no history yet: nothing to copy");
                L8Seed(file, 7, 120);
                Ok(HistoryReader.Any(s), "L12: the main person's history with its own ID is found (the copy button is offered)");
                var r = HistoryReader.ReadAll(s);
                Eq(7, r.Count, "L12: the copy holds the main person's 7 readings");
                Ok(r.Complete, "L12: and is complete");
                // the main person's earlier history (history.csv, kept unused after the change) is not taken for the current one
                L8Seed("history.csv", 3, 99);
                r = HistoryReader.ReadAll(s);
                Eq(7, r.Count, "L12: an older, unused history.csv is not mixed into the main person's copy");
                // a main person without an ID still uses history.csv
                var s2 = new AppSettings(); s2.EnsureDefaults();
                Eq(3, HistoryReader.ReadAll(s2).Count, "L12: without an ID, the main history is history.csv as before");
            }
            finally { clean(); }
        }
    }
}
