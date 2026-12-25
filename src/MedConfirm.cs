using System;
using System.Collections.Generic;

namespace GlucoPC
{
    /// <summary>MP-04 follow-up: Medtrum unit checks while connections are edited. One check at a time, bound to the draft it
    /// was started for, the account and patient that draft followed then, and the edit revision. While a check runs, no save
    /// goes ahead (from any button or page change); an edit, a discard, a removal, a copy or a newer choice by hand makes its
    /// result void and releases the guard, so nothing old overwrites something newer and nothing is left waiting.
    /// Three states per draft: checking (in progress), asked (the check ended without a unit: declined or failed, so it is
    /// saved as not confirmed without asking again for the same account and patient) and confirmed (a unit chosen or
    /// checked for exactly that account and patient).</summary>
    class MedConfirm
    {
        sealed class Req { public PersonConfig Draft; public string Key; public long Rev; }
        Req cur;
        long rev;

        /// <summary>A unit chosen or checked by hand, with the account and patient it was chosen for.</summary>
        public readonly Dictionary<PersonConfig, string> ChosenFor = new Dictionary<PersonConfig, string>();
        /// <summary>A check that ended without a unit (declined, failed, timed out), for this account and patient.</summary>
        public readonly Dictionary<PersonConfig, string> AskedFor = new Dictionary<PersonConfig, string>();

        /// <summary>A check is in progress: saving waits for it.</summary>
        public bool Busy { get { return cur != null; } }

        /// <summary>Something a check may depend on changed: its result is not used, and saving may go on.</summary>
        public void Edited() { rev++; cur = null; }

        /// <summary>The user chose a unit by hand for d (newer than any check in progress).</summary>
        public void Chose(PersonConfig d, string unit)
        {
            Edited();
            d.MedUnit = unit;
            ChosenFor[d] = SourceIdentity.Key(d);
        }

        /// <summary>All drafts were discarded or committed: nothing pending applies any more.</summary>
        public void Reset() { Edited(); ChosenFor.Clear(); AskedFor.Clear(); }

        /// <summary>Starts a check for d unless one is running. The callback gets the result only if it is still valid: the
        /// same request, nothing edited since, and d still follows the same account and patient. null = not started.</summary>
        public object Begin(PersonConfig d)
        {
            if (cur != null || d == null) return null;
            cur = new Req { Draft = d, Key = SourceIdentity.Key(d), Rev = rev };
            return cur;
        }

        /// <summary>The check req ended: true = its result may be used now. Always releases the guard if req is the one running.</summary>
        public bool Finish(object req)
        {
            var r = req as Req;
            if (r == null || !ReferenceEquals(r, cur)) return false;
            cur = null;
            return r.Rev == rev && SourceIdentity.Key(r.Draft) == r.Key;
        }

        /// <summary>Records a valid result u (null = declined or failed) for d.</summary>
        public void Apply(PersonConfig d, string u)
        {
            string key = SourceIdentity.Key(d);
            if (u != null) { d.MedUnit = u; ChosenFor[d] = key; AskedFor.Remove(d); }
            else { d.MedUnit = MedtrumSource.Pending; AskedFor[d] = key; }
        }

        /// <summary>Before saving drafts: true = every Medtrum connection among them is settled (confirmed, or explicitly not
        /// confirmed), saving may go on. false = a check is running or was just started; resume runs once, after a valid
        /// result, to try saving again. newOrSwitched(d): d is a new connection or follows another account or patient.
        /// still(d): d is still a draft of the page that asked.</summary>
        public bool Settle(IEnumerable<PersonConfig> drafts, Func<PersonConfig, bool> newOrSwitched, Func<PersonConfig, bool> still,
            Action<PersonConfig, Action<string>> check, Action resume)
        {
            if (Busy) return false;
            foreach (var d in drafts)
            {
                if ((d.Source ?? "") != "medtrum") continue;
                string key = SourceIdentity.Key(d);
                string chosen;
                ChosenFor.TryGetValue(d, out chosen);
                if (!MedtrumSource.NeedsConfirm(newOrSwitched(d), chosen, key, d.MedUnit)) continue;
                string asked;
                // a check that ended without a unit for this account and patient, or a connection turned off: saved as not
                // confirmed (it accepts no readings until confirmed)
                if ((AskedFor.TryGetValue(d, out asked) && asked == key) || !d.Enabled) { d.MedUnit = MedtrumSource.Pending; continue; }
                var req = Begin(d);
                if (req == null) return false;
                var dd = d;
                check(d, u =>
                {
                    if (!Finish(req) || !still(dd)) return;
                    Apply(dd, u);
                    resume();
                });
                return false;
            }
            return true;
        }

        /// <summary>A check by hand ("Check with my app"): apply gets a valid unit only (a failed check changes nothing, so a
        /// valid confirmation is never undone). false = a check is already running.</summary>
        public bool CheckByHand(PersonConfig d, Action<PersonConfig, Action<string>> check, Action<string> apply, Action ended)
        {
            var req = Begin(d);
            if (req == null) return false;
            check(d, u =>
            {
                bool ok = Finish(req);
                if (ok && u != null) { Chose(d, u); apply(u); }
                if (ended != null) ended();
            });
            return true;
        }

        /// <summary>The main person's connection is still the one a confirmation was started for: the same source, account,
        /// patient and committed version.</summary>
        internal static bool SameMain(AppSettings s, string key, int version)
        {
            return s.Source == "medtrum" && s.MainVersion == version && SourceIdentity.Key(SourceIdentity.MainOf(s)) == key;
        }
    }
}
