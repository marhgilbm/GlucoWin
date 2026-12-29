// GW-15, GW-16: which history belongs to which connection.
//
// Each person's readings go to one history file, named by an ID kept in settings.json together with the connection
// (the main person: MainHistoryId; other people: PersonConfig.Id). Changing who is followed (another account, server,
// patient or service) never silently continues the old history: by default a new, empty history with a new ID starts and
// the old one stays on this PC, unused. The ID and the connection change in one atomic write of settings.json, so a crash
// leaves either the old pair or the new pair, never a new connection writing into the old history.
//
// Nothing here proves two accounts are the same person: a name, an email alone or a profile ID is not proof. A change of
// password on the same account and server is not a change of person; anything else is "unknown", and the user decides,
// with the separate history as the default. Nightscout is the exception: its address can be reused by another phone or
// person (a local xDrip or Juggluco address), so a new API secret or token there is "unknown" too (GW15-T04).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GlucoPC
{
    enum SourceChange
    {
        /// <summary>Nothing of the connection changed.</summary>
        None,
        /// <summary>Only options that do not say who is followed (IOB/COB, certificate option, terms option...).</summary>
        Options,
        /// <summary>Only the password of the same account on the same server (never a Nightscout secret or token: see Compare).</summary>
        Credentials,
        /// <summary>The service, account, server, address or selected patient changed: possibly another person.</summary>
        Identity,
    }

    /// <summary>What the user chose for the old history when the person followed may have changed.</summary>
    enum HistoryChoice
    {
        /// <summary>A new, empty history for the new connection; the old one is kept on this PC, unused (the default).</summary>
        Separate,
        /// <summary>The user confirmed it is the same person: the new connection continues this history.</summary>
        Continue,
        /// <summary>A new history, and the old one is deleted (asked and confirmed separately).</summary>
        SeparateAndDelete,
    }

    /// <summary>Compares two versions of a connection's settings to say what changed (SourceChange): only options, only
    /// the password, or who is followed. Works from the settings alone; it never contacts a server.</summary>
    static class SourceIdentity
    {
        static string U(string enc) { return (Crypto.Unprotect(enc) ?? "").Trim().ToLowerInvariant(); }
        static string P(string enc) { return Crypto.Unprotect(enc) ?? ""; }
        static string N(string s) { return (s ?? "").Trim(); }

        /// <summary>A Nightscout address compared without letter case of scheme and host, and without a final "/".</summary>
        internal static string NormUrl(string url)
        {
            string u = N(url);
            Uri x;
            if (Uri.TryCreate(u, UriKind.Absolute, out x))
                return (x.Scheme.ToLowerInvariant() + "://" + x.Host.ToLowerInvariant() + (x.IsDefaultPort ? "" : ":" + x.Port) + x.AbsolutePath.TrimEnd('/'));
            return u.TrimEnd('/');
        }

        /// <summary>Who this connection follows, as far as GlucoWin can tell from the settings alone.</summary>
        public static string Key(PersonConfig c)
        {
            if (c == null) return "";
            switch (c.Source ?? "")
            {
                case "libre": return "libre|" + N(c.LibreTld).ToLowerInvariant() + "|" + U(c.LibreUserEnc) + "|" + N(c.LibrePatientId);
                case "dexcom": return "dexcom|" + N(c.DexServer).ToLowerInvariant() + "|" + U(c.DexUserEnc);
                case "medtrum": return "medtrum|" + N(c.MedTld).ToLowerInvariant() + "|" + U(c.MedUserEnc) + "|" + N(c.MedPatientId);
                case "nightscout": return "nightscout|" + NormUrl(c.NsUrl);
                case "demo": return "demo";
                default: return "";
            }
        }

        /// <summary>MP-05 follow-up: the account and server of a connection, without the patient (what a copy is bound to).</summary>
        public static string Account(PersonConfig c)
        {
            if (c == null) return "";
            switch (c.Source ?? "")
            {
                case "libre": return "libre|" + N(c.LibreTld).ToLowerInvariant() + "|" + U(c.LibreUserEnc) + "|";
                case "medtrum": return "medtrum|" + N(c.MedTld).ToLowerInvariant() + "|" + U(c.MedUserEnc) + "|";
                default: return Key(c);
            }
        }

        /// <summary>MP-05 follow-up: "Use the main person's account": the main person's sign-in and server, no patient, the
        /// Medtrum unit not confirmed, and the requirement to choose a patient explicitly for this account.</summary>
        public static void CopyMainAccount(PersonConfig pc, AppSettings s)
        {
            pc.CopyFrom(s);
            pc.LibrePatientId = ""; pc.MedPatientId = "";
            if (s.Source == "medtrum") pc.MedUnit = MedtrumSource.Pending;
            pc.CopyWaits = true;
            pc.CopiedAccount = Account(pc);
            pc.ChoiceFor = null;
        }

        /// <summary>The account and server a copy was made for: the draft's own record, else (saved settings) the account the
        /// connection has.</summary>
        static string CopiedOf(PersonConfig pc) { return pc.CopiedAccount ?? Account(pc); }

        /// <summary>MP-05 follow-up: the user chose a patient in a person's patient list ("" = automatic, which is no choice).
        /// It is a draft change: only a saved choice (FinalizeChoice, on a successful commit) ends a copy's wait, so going
        /// back to Automatic, cancelling or a failed save leaves the requirement in place (four-fixes 3).</summary>
        public static void ChoosePatient(PersonConfig pc, bool medtrum, string pid)
        {
            if (medtrum) pc.MedPatientId = pid ?? ""; else pc.LibrePatientId = pid ?? "";
            pc.ChoiceFor = string.IsNullOrEmpty(pid) ? null : Account(pc);
        }

        /// <summary>MP-05 follow-up: in the settings about to be saved, a copy that no longer waits (its patient chosen for its
        /// account, or its account or server replaced by another setup) loses the requirement. Only ever called on the copy
        /// of the draft that is being committed: if the commit fails, the draft still waits.</summary>
        public static void FinalizeChoice(PersonConfig c)
        {
            if (c.CopyWaits && !NeedsPatient(c)) { c.CopyWaits = false; c.CopiedAccount = null; c.ChoiceFor = null; }
        }

        /// <summary>MP-05 follow-up: the connection still waits for its patient to be chosen: a copy whose account and server
        /// are still the ones it was made for, without an explicit patient chosen for that very account.</summary>
        public static bool NeedsPatient(PersonConfig pc)
        {
            if (pc == null || !pc.CopyWaits) return false;
            string acct = Account(pc);
            if (acct != CopiedOf(pc)) return false; // replaced by another setup
            string pid = ((pc.Source ?? "") == "medtrum" ? pc.MedPatientId : pc.LibrePatientId) ?? "";
            return pid.Trim() == "" || pc.ChoiceFor != acct;
        }

        /// <summary>The connection names an account or server (not blank after an import that left out sign-in details).</summary>
        public static bool Resolved(PersonConfig c)
        {
            if (c == null) return false;
            switch (c.Source ?? "")
            {
                case "libre": return U(c.LibreUserEnc) != "";
                case "dexcom": return U(c.DexUserEnc) != "";
                case "medtrum": return U(c.MedUserEnc) != "";
                case "nightscout": return N(c.NsUrl) != "";
                default: return true; // demo (test values) or none: no one's readings
            }
        }

        /// <summary>MP-05: the patient a LibreLinkUp or Medtrum connection fetches: the chosen one, else the one bound earlier.
        /// "" = none yet (the account's only patient would be bound automatically).</summary>
        public static string PatientOf(PersonConfig c)
        {
            switch (c.Source ?? "")
            {
                case "libre": return N(c.LibrePatientId) != "" ? N(c.LibrePatientId) : P(c.LibreBoundEnc).Trim();
                case "medtrum": return N(c.MedPatientId) != "" ? N(c.MedPatientId) : P(c.MedBoundEnc).Trim();
                default: return "";
            }
        }

        /// <summary>MP-05: a and b would show the same person's readings: the same service, server and account and, for an
        /// account that can follow several patients, the same patient, or no patient chosen yet on one of them (the account's
        /// only patient would be bound automatically). Nightscout: the same site with the same secret and token. Demo
        /// connections (test values) and connections without an account are never duplicates.</summary>
        public static bool SamePerson(PersonConfig a, PersonConfig b)
        {
            if (a == null || b == null) return false;
            string s = a.Source ?? "";
            if (s == "" || s == "demo" || s != (b.Source ?? "") || !Resolved(a) || !Resolved(b)) return false;
            switch (s)
            {
                case "libre":
                    if (N(a.LibreTld).ToLowerInvariant() != N(b.LibreTld).ToLowerInvariant() || U(a.LibreUserEnc) != U(b.LibreUserEnc)) return false;
                    break;
                case "medtrum":
                    if (N(a.MedTld).ToLowerInvariant() != N(b.MedTld).ToLowerInvariant() || U(a.MedUserEnc) != U(b.MedUserEnc)) return false;
                    break;
                case "dexcom": return Key(a) == Key(b);
                case "nightscout": return Key(a) == Key(b) && Secrets(a) == Secrets(b);
                default: return false;
            }
            string pa = PatientOf(a), pb = PatientOf(b);
            return pa == "" || pb == "" || pa == pb;
        }

        static string Secrets(PersonConfig c)
        {
            switch (c.Source ?? "")
            {
                case "libre": return P(c.LibrePassEnc);
                case "dexcom": return P(c.DexPassEnc);
                case "medtrum": return P(c.MedPassEnc);
                case "nightscout": return P(c.NsSecretEnc) + "\n" + P(c.NsTokenEnc);
                default: return "";
            }
        }

        /// <summary>How b differs from a (a = committed, b = draft).</summary>
        public static SourceChange Compare(PersonConfig a, PersonConfig b)
        {
            if (Key(a) != Key(b)) return SourceChange.Identity;
            // a Nightscout secret or token decides whose data the same address gives: a change may be another person
            if (Secrets(a) != Secrets(b)) return (b.Source ?? "") == "nightscout" ? SourceChange.Identity : SourceChange.Credentials;
            return a.LibreAcceptTerms != b.LibreAcceptTerms || a.NsIobCob != b.NsIobCob || a.NsTrustAll != b.NsTrustAll
                || N(a.LibreVersion) != N(b.LibreVersion) || N(a.MedUnit) != N(b.MedUnit) ? SourceChange.Options : SourceChange.None;
        }

        /// <summary>The same account as far as these settings can tell: the same resolved account and server. This is not proof
        /// of the same person (GW-20), only that nothing in the settings says otherwise.
        /// Nightscout (GW-20): an address says nothing about whose data it gives (a local xDrip or Juggluco address can be
        /// reused by another phone, a site can be handed over), so it counts only when b carries the same secret or token
        /// as a, and it is not blank: a cleaned export, which has none, or a site without one, is never "the same".</summary>
        public static bool Verified(PersonConfig a, PersonConfig b)
        {
            if (a == null || b == null) return false;
            if ((b.Source ?? "") == "nightscout" && (Secrets(b) == "\n" || Secrets(a) != Secrets(b))) return false;
            return Resolved(a) && Resolved(b) && Key(a) == Key(b) && Key(a) != "";
        }

        /// <summary>The main person's committed connection, as a PersonConfig (the session included).</summary>
        public static PersonConfig MainOf(AppSettings s)
        {
            var c = new PersonConfig();
            c.CopyFrom(s);
            c.LibreStateEnc = s.LibreStateEnc;
            c.Id = s.MainHistoryId ?? "";
            return c;
        }

        /// <summary>A deep copy (drafts are edited on copies, never on the committed settings).</summary>
        public static PersonConfig Clone(PersonConfig p)
        {
            if (p == null) return null;
            var x = Json.De<PersonConfig>(Json.Ser(p));
            // what a copy waits for is kept in memory with the draft (four-fixes 1), never in the text
            if (p.CopyWaits) { x.CopiedAccount = CopiedOf(p); x.ChoiceFor = p.ChoiceFor; }
            return x;
        }
    }

    /// <summary>History IDs: the names of the history files. A new connection that may follow another person gets an ID
    /// nothing on this PC has used, so its readings can never land in someone else's history.</summary>
    static class HistoryIds
    {
        /// <summary>A history ID no person, main history, history file, recovery copy or deletion record on this PC uses
        /// (GW-15, GW-16), nor any of reserved. An ID whose deletion record still exists is never reused.</summary>
        public static string NewUnused(AppSettings s, IEnumerable<string> reserved)
        {
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (reserved != null) foreach (var r in reserved) if (r != null) taken.Add(r);
            if (s != null)
            {
                if (!string.IsNullOrEmpty(s.MainHistoryId)) taken.Add(s.MainHistoryId);
                if (s.People != null) foreach (var p in s.People) if (p != null && p.Id != null) taken.Add(p.Id);
            }
            var disk = HistoryIntegrity.HistoryStems();
            foreach (var st in disk.Names) if (st.StartsWith("history_", StringComparison.Ordinal)) taken.Add(st.Substring(8));
            for (int i = 0; i < 200; i++)
            {
                string id = PersonConfig.NewId();
                if (taken.Contains(id)) continue;
                // the folder could not be listed: use only an ID whose own files are proven absent
                if (!disk.Complete && !ProvenFree(id)) continue;
                return id;
            }
            throw new IOException("no free history ID");
        }

        static bool ProvenFree(string id)
        {
            string stem = "history_" + id;
            foreach (var n in new[] { stem + ".csv", stem + ".dat", HistoryIntegrity.TombName(stem) })
                if (HistoryIntegrity.Exists(Paths.Get(n)) != HistoryIntegrity.Presence.Absent) return false;
            return true;
        }

        /// <summary>The file stem of a history ID ("" = the main person's original history.csv).</summary>
        public static string Stem(string id) { return string.IsNullOrEmpty(id) ? "history" : "history_" + id; }

        /// <summary>Histories kept on this PC that no connection uses (GW-15, GW-16, GW-17): an old connection's history,
        /// or one left after an import. Complete = false when the data folder could not be listed.</summary>
        public static HistoryIntegrity.Listing Inactive(AppSettings s)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Stem(s.MainHistoryId) };
            if (s.People != null) foreach (var p in s.People) if (p != null) used.Add(Stem(p.Id));
            var all = HistoryIntegrity.StemsWithFiles();
            var r = new HistoryIntegrity.Listing { Complete = all.Complete };
            foreach (var st in all.Names) if (!used.Contains(st)) r.Names.Add(st);
            return r;
        }
    }
}
