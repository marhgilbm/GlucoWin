using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace GlucoPC
{
    public class AlarmConfig
    {
        public string Type { get; set; }
        public bool Enabled { get; set; }
        public int Threshold { get; set; }
        public int Border { get; set; }
        public int RepeatMin { get; set; }
        public string SoundFile { get; set; }
        public int SoundSec { get; set; }
        public bool Popup { get; set; }
        /// <summary>"both" = sound + animation, "sound" = sound only, "visual" = animation only.</summary>
        public string Mode { get; set; }
        /// <summary>True once the person has changed this alarm's limit themselves. A later change to the default limits
        /// (see AppSettings.AlarmDefaults) only moves limits nobody changed.</summary>
        public bool Customized { get; set; }
        public AlarmConfig() { Type = ""; SoundFile = ""; SoundSec = 30; Popup = true; RepeatMin = 15; Mode = "both"; }
    }

    /// <summary>Another person to follow: name plus their own data source and credentials.
    /// Source fields have the same names as in AppSettings, so they are copied by name.</summary>
    public class PersonConfig
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public bool Enabled { get; set; }
        /// <summary>Use the alarms for this person too.</summary>
        public bool UseAlarms { get; set; }
        /// <summary>MP-06: this person's PhoneBox widget number ("glucosa-" + PhoneKey), kept whatever happens to the others.</summary>
        public int PhoneKey { get; set; }

        public string Source { get; set; }
        public string LibreUserEnc { get; set; }
        [System.Web.Script.Serialization.ScriptIgnore]
        public string LibreUser { get { return Crypto.Unprotect(LibreUserEnc); } set { LibreUserEnc = Crypto.Protect(value); } }
        public string LibrePassEnc { get; set; }
        public string LibreTld { get; set; }
        public string LibrePatientId { get; set; }
        /// <summary>GW-20: the patient the provider bound when none was chosen (the account's only one then), protected. Readings
        /// are taken in only for this patient; if the account's only patient becomes another one, nothing is taken in until
        /// the user picks the patient again. "" = not bound yet.</summary>
        public string LibreBoundEnc { get; set; }
        // Opt-in: accepting LibreLinkUp's terms or privacy policy for the user needs their explicit choice. Renamed from
        // LibreAutoAcceptTou (on by default) so it starts off for everyone, existing installs included.
        public bool LibreAcceptTerms { get; set; }
        public string LibreVersion { get; set; }
        public string LibreStateEnc { get; set; }
        public string DexUserEnc { get; set; }
        [System.Web.Script.Serialization.ScriptIgnore]
        public string DexUser { get { return Crypto.Unprotect(DexUserEnc); } set { DexUserEnc = Crypto.Protect(value); } }
        public string DexPassEnc { get; set; }
        public string DexServer { get; set; }
        public string MedUserEnc { get; set; }
        [System.Web.Script.Serialization.ScriptIgnore]
        public string MedUser { get { return Crypto.Unprotect(MedUserEnc); } set { MedUserEnc = Crypto.Protect(value); } }
        public string MedPassEnc { get; set; }
        public string MedTld { get; set; }
        public string MedPatientId { get; set; }
        /// <summary>GW-20: as LibreBoundEnc, for Medtrum.</summary>
        public string MedBoundEnc { get; set; }
        /// <summary>The unit Medtrum sends this connection's values in, as the user confirmed against their Medtrum app:
        /// "mmol", "mgdl", "" (an existing connection never checked: read as mmol/L, as before) or "pending" (a new or switched
        /// connection not confirmed: no readings accepted). Medtrum documents none (GW-CALC-06).</summary>
        public string MedUnit { get; set; }
        public string NsUrl { get; set; }
        public string NsSecretEnc { get; set; }
        public string NsTokenEnc { get; set; }
        [System.Web.Script.Serialization.ScriptIgnore]
        public string NsToken { get { return Crypto.Unprotect(NsTokenEnc); } set { NsTokenEnc = Crypto.Protect(value); } }
        public bool NsIobCob { get; set; }
        public bool NsTrustAll { get; set; }

        public PersonConfig()
        {
            Id = NewId(); Name = ""; Enabled = true; UseAlarms = true; Source = "";
            LibreUserEnc = ""; LibrePassEnc = ""; LibreTld = "io"; LibrePatientId = ""; LibreBoundEnc = ""; LibreAcceptTerms = false; LibreVersion = "4.17.0"; LibreStateEnc = "";
            DexUserEnc = ""; DexPassEnc = ""; DexServer = "eu";
            MedUserEnc = ""; MedPassEnc = ""; MedTld = "eu"; MedPatientId = ""; MedBoundEnc = ""; MedUnit = "";
            NsUrl = ""; NsSecretEnc = ""; NsTokenEnc = ""; NsIobCob = true; NsTrustAll = false;
        }

        /// <summary>MP-05 follow-up: this connection's account was copied from the main person: until a patient is chosen
        /// explicitly for this very account and server and saved, it fetches, binds, stores and alarms nothing. Kept through
        /// saves, drafts and restarts. Only a yes/no is stored (four-fixes 1): the account it was copied for is the account
        /// the saved connection has, and in a draft it is kept in memory (CopiedAccount), never written anywhere.</summary>
        public bool CopyWaits { get; set; }

        /// <summary>In memory only (a field: never serialized): the account and server (SourceIdentity.Account) a draft's copy
        /// was made for; null = the account the connection has.</summary>
        internal string CopiedAccount;
        /// <summary>In memory only: the account and server the current explicit patient was chosen for (null: none chosen in
        /// this draft). A choice counts for a copy only when it was made for the account the copy is for.</summary>
        internal string ChoiceFor;

        public static string NewId() { return Guid.NewGuid().ToString("N").Substring(0, 10); }

        public string HistoryFile { get { return "history_" + Id + ".csv"; } }

        static System.Reflection.PropertyInfo[][] map;
        /// <summary>Pairs (PersonConfig property, AppSettings property) of the source fields.</summary>
        static System.Reflection.PropertyInfo[][] Map
        {
            get
            {
                if (map == null)
                {
                    var own = new[] { "Id", "Name", "Enabled", "UseAlarms" };
                    map = typeof(PersonConfig).GetProperties()
                        .Where(p => !own.Contains(p.Name))
                        .Select(p => new[] { p, typeof(AppSettings).GetProperty(p.Name) })
                        .Where(x => x[1] != null && x[1].PropertyType == x[0].PropertyType)
                        .ToArray();
                }
                return map;
            }
        }

        /// <summary>Names of the AppSettings properties that belong to the data source.</summary>
        public static HashSet<string> SourceFields { get { return new HashSet<string>(Map.Select(x => x[1].Name)); } }

        /// <summary>Writes this person's source into a settings object.</summary>
        public void ApplyTo(AppSettings s) { foreach (var x in Map) x[1].SetValue(s, x[0].GetValue(this, null), null); }

        /// <summary>Reads back what a source may change by itself (session, app version).</summary>
        public void ReadBack(AppSettings s)
        {
            LibreStateEnc = s.LibreStateEnc; LibreVersion = s.LibreVersion;
            if (string.IsNullOrEmpty(LibreBoundEnc)) LibreBoundEnc = s.LibreBoundEnc ?? ""; // GW-20, never replaced here
            if (string.IsNullOrEmpty(MedBoundEnc)) MedBoundEnc = s.MedBoundEnc ?? "";
        }

        /// <summary>Copies the source settings of the main person (same account, another patient).</summary>
        public void CopyFrom(AppSettings s) { foreach (var x in Map) x[0].SetValue(this, x[1].GetValue(s, null), null); LibreStateEnc = ""; LibreBoundEnc = ""; MedBoundEnc = ""; }
    }

    /// <summary>Alarm type codes. The codes are stable English words, saved in settings.json and written to log.txt;
    /// Name gives the name shown in the chosen language (asked with the "alarm" context: several languages use another
    /// word for an alarm than for a range, e.g. Spanish "Baja" and "Bajo").</summary>
    static class AlarmTypes
    {
        public const string VeryLow = "very_low", Low = "low", High = "high", VeryHigh = "very_high",
            Obsolete = "obsolete", Rising = "rising_fast", Falling = "falling_fast";
        public static readonly string[] All = { VeryLow, Low, High, VeryHigh, Obsolete, Falling, Rising };

        /// <summary>ALM-04: which alarm the overlay shows when several are on at once, most urgent first. Display only: it
        /// never changes which alarms fire or sound. Very low always comes before High and Very high.</summary>
        public static readonly string[] VisualOrder = { VeryLow, Low, VeryHigh, High, Falling, Rising, Obsolete };

        /// <summary>A type's place in VisualOrder (unknown types last).</summary>
        public static int VisualRank(string t) { int i = Array.IndexOf(VisualOrder, t); return i < 0 ? VisualOrder.Length : i; }

        /// <summary>ALM-01: the direction of an alarm type: -1 low (Very low, Low, Falling fast), 1 high (High, Very high,
        /// Rising fast), 0 neither (No data, unknown).</summary>
        public static int Direction(string t)
        {
            if (t == VeryLow || t == Low || t == Falling) return -1;
            if (t == High || t == VeryHigh || t == Rising) return 1;
            return 0;
        }

        public static string Name(string t)
        {
            switch (t)
            {
                case VeryLow: return I18n.Tc("alarm", "Very low");
                case Low: return I18n.Tc("alarm", "Low");
                case High: return I18n.Tc("alarm", "High");
                case VeryHigh: return I18n.Tc("alarm", "Very high");
                case Obsolete: return I18n.T("No data");
                case Rising: return I18n.T("Rising fast");
                case Falling: return I18n.T("Falling fast");
            }
            return t;
        }

        public static AlarmConfig Default(string t)
        {
            var a = new AlarmConfig { Type = t };
            switch (t)
            {
                case VeryLow: a.Enabled = true; a.Threshold = 54; a.RepeatMin = 5; break;
                case Low: a.Enabled = true; a.Threshold = 70; a.RepeatMin = 15; break;
                // High and Very high follow the default target range (70-180 mg/dL) and the reports' "very high" band
                // (over 250 mg/dL), the same way Low and Very low match 70 and 54 (alarm defaults 2; 1 was 250 and 300)
                case High: a.Enabled = true; a.Threshold = 180; a.RepeatMin = 30; break;
                case VeryHigh: a.Enabled = true; a.Threshold = 250; a.RepeatMin = 15; break;
                case Obsolete: a.Enabled = true; a.Threshold = 20; a.RepeatMin = 15; break;
                case Rising: a.Enabled = false; a.Threshold = 15; a.Border = 180; a.RepeatMin = 15; break;
                case Falling: a.Enabled = false; a.Threshold = 15; a.Border = 100; a.RepeatMin = 15; break;
            }
            return a;
        }
    }

    public class AppSettings
    {
        /// <summary>GW-CALC-18: a copy for building one report, so a setting changed meanwhile (targets, units, colours) can't
        /// reach half of it. Values are copied; lists are shared but a report only reads them.</summary>
        internal AppSettings CopyForReport() { return (AppSettings)MemberwiseClone(); }

        // ---- source ----
        public string Source { get; set; }
        public int IntervalMin { get; set; }
        public int DelaySec { get; set; }
        public string LibreUserEnc { get; set; }
        [System.Web.Script.Serialization.ScriptIgnore]
        public string LibreUser { get { return Crypto.Unprotect(LibreUserEnc); } set { LibreUserEnc = Crypto.Protect(value); } }
        public string LibrePassEnc { get; set; }
        public string LibreTld { get; set; }
        public string LibrePatientId { get; set; }
        /// <summary>GW-20: the patient the provider bound when none was chosen (the account's only one then), protected. Readings
        /// are taken in only for this patient; if the account's only patient becomes another one, nothing is taken in until
        /// the user picks the patient again. "" = not bound yet.</summary>
        public string LibreBoundEnc { get; set; }
        // Opt-in: accepting LibreLinkUp's terms or privacy policy for the user needs their explicit choice. Renamed from
        // LibreAutoAcceptTou (on by default) so it starts off for everyone, existing installs included.
        public bool LibreAcceptTerms { get; set; }
        public string LibreVersion { get; set; }
        public string LibreStateEnc { get; set; }
        public string DexUserEnc { get; set; }
        [System.Web.Script.Serialization.ScriptIgnore]
        public string DexUser { get { return Crypto.Unprotect(DexUserEnc); } set { DexUserEnc = Crypto.Protect(value); } }
        public string DexPassEnc { get; set; }
        public string DexServer { get; set; }
        public string MedUserEnc { get; set; }
        [System.Web.Script.Serialization.ScriptIgnore]
        public string MedUser { get { return Crypto.Unprotect(MedUserEnc); } set { MedUserEnc = Crypto.Protect(value); } }
        public string MedPassEnc { get; set; }
        public string MedTld { get; set; }
        public string MedPatientId { get; set; }
        /// <summary>GW-20: as LibreBoundEnc, for Medtrum.</summary>
        public string MedBoundEnc { get; set; }
        /// <summary>The unit Medtrum sends this connection's values in, as the user confirmed against their Medtrum app:
        /// "mmol", "mgdl", "" (set up before the check: read as mmol/L) or "pending" (not confirmed: no readings). Medtrum documents none (GW-CALC-06).</summary>
        public string MedUnit { get; set; }
        /// <summary>MP-05 follow-up: a person's copied account still needs a patient chosen (PersonConfig.CopyWaits). Always
        /// false for the main person.</summary>
        public bool CopyWaits { get; set; }
        /// <summary>The one-time question for Medtrum connections set up before the unit check (GW-CALC-06) has been asked.</summary>
        public bool MedLegacyAsked { get; set; }
        public string NsUrl { get; set; }
        public string NsSecretEnc { get; set; }
        public string NsTokenEnc { get; set; }
        [System.Web.Script.Serialization.ScriptIgnore]
        public string NsToken { get { return Crypto.Unprotect(NsTokenEnc); } set { NsTokenEnc = Crypto.Protect(value); } }
        public bool NsIobCob { get; set; }
        public bool NsTrustAll { get; set; }

        // ---- display ----
        public bool UseMmol { get; set; }
        public bool ShowOtherUnit { get; set; }
        public bool FiveMinDelta { get; set; }
        public bool RelativeTime { get; set; }
        public int TargetMin { get; set; }
        public int TargetMax { get; set; }
        public int ObsoleteMin { get; set; }
        public int ColorOk { get; set; }
        public int ColorOut { get; set; }
        public int ColorAlarm { get; set; }
        public int ColorObsolete { get; set; }
        /// <summary>History chart range in hours; -1 = everything stored.</summary>
        public int ChartHours { get; set; }
        /// <summary>Statistics range in hours; -1 = everything stored.</summary>
        public int StatsHours { get; set; }
        /// <summary>How long the glucose history is kept: HistoryKeep days, months or years (HistoryUnit "d", "m", "y"), or "all" = unlimited.</summary>
        public int HistoryKeep { get; set; }
        public string HistoryUnit { get; set; }
        /// <summary>Glucose history kept encrypted on this PC (history*.dat, key protected with the Windows account). On by default,
        /// also for settings saved before it existed (they get converted automatically at start-up).</summary>
        public bool EncryptHistory { get; set; }
        // Keeps GlucoWin's windows out of screen sharing and recordings (on by default, also for existing installs).
        public bool HideFromCapture { get; set; }
        /// <summary>The one-time notice after converting existing history to encrypted was shown.</summary>
        public bool HistoryEncryptNoticeShown { get; set; }

        // ---- PhoneBox (phone desk panel) ----
        public bool PhoneBoxEnabled { get; set; }

        // ---- overlay ----
        public bool OvEnabled { get; set; }
        public int OvX { get; set; }
        public int OvY { get; set; }
        public bool OvVertical { get; set; }
        public int OvScale { get; set; }          // percent
        public int OvOpacity { get; set; }        // percent, whole overlay
        public int OvBgOpacity { get; set; }      // percent, background only
        public int OvBgColor { get; set; }
        public int OvTextColor { get; set; }
        public bool OvColored { get; set; }
        public string OvFont { get; set; }
        public bool OvBold { get; set; }
        public string OvFontText { get; set; }
        public bool OvBoldText { get; set; }
        public string OvFontClock { get; set; }
        public bool OvBoldClock { get; set; }
        public bool OvOutline { get; set; }
        public int OvCorner { get; set; }
        public bool OvShowArrow { get; set; }
        public bool OvShowDelta { get; set; }
        public bool OvShowTime { get; set; }
        public bool OvShowOtherUnit { get; set; }
        public bool OvShowIobCob { get; set; }
        public bool OvShowUnit { get; set; }
        public bool OvShowClock { get; set; }
        public bool OvClock24 { get; set; }
        public bool OvClockSeconds { get; set; }
        public bool OvClockFirst { get; set; }
        public bool OvShowChart { get; set; }
        public int OvChartHours { get; set; }
        public bool OvFlash { get; set; }
        public bool OvLocked { get; set; }
        public bool OvClickThrough { get; set; }
        public bool OvFxLowEnabled { get; set; }
        public int OvFxLowLevel { get; set; }
        public string OvFxLow1 { get; set; }
        public string OvFxLow2 { get; set; }
        public int OvFxLowColor { get; set; }
        public bool OvFxHighEnabled { get; set; }
        public int OvFxHighLevel { get; set; }
        public string OvFxHigh1 { get; set; }
        public string OvFxHigh2 { get; set; }
        public int OvFxHighColor { get; set; }
        public int OvFxIntensity { get; set; }
        public int OvFxSpeed { get; set; }
        /// <summary>"number" = only the glucose number moves; "all" = the whole overlay.</summary>
        public string OvFxTarget { get; set; }
        /// <summary>Overlay animation while an alarm is active (see OverlayForm.AlarmStyles).</summary>
        public string OvAlarmStyle { get; set; }
        /// <summary>Overlay frame style: "" = rounded, "mecha" = cut corners with neon frame.</summary>
        public string OvStyle { get; set; }
        /// <summary>Extra look of the app: "" = normal, "mecha" = mecha style (shapes, background, animations).</summary>
        public string UiStyle { get; set; }
        /// <summary>Notification mode: alarms are only visual (no sound, no popup, no balloon).</summary>
        public bool AlarmSilent { get; set; }

        // ---- alarms ----
        public bool AlarmsEnabled { get; set; }
        public bool InactiveEnabled { get; set; }
        public string InactiveStart { get; set; }
        public string InactiveEnd { get; set; }
        public bool ForceVeryLow { get; set; }
        public List<AlarmConfig> Alarms { get; set; }
        /// <summary>Which set of default alarm limits this file has seen: 2 = High 180 and Very high 250 mg/dL. A file
        /// without it is from before that change (High 250, Very high 300); see UpdateAlarmDefaults.</summary>
        public int AlarmDefaults { get; set; }
        /// <summary>ALM-05: alarm limits that moved to new defaults and whose notice has not been acknowledged on this PC, as
        /// AlarmMigration.Encode writes it ("" = none). Never exported, and never taken from an imported file.</summary>
        public string AlarmNotice { get; set; }
        public const int CurrentAlarmDefaults = 2;
        public const int OldHighDefault = 250, OldVeryHighDefault = 300;

        public string UiLanguage { get; set; }

        // ---- appearance ----
        public string UiTheme { get; set; }
        public int UiBg { get; set; }
        public int UiSide { get; set; }
        public int UiCard { get; set; }
        public int UiBorder { get; set; }
        public int UiInput { get; set; }
        public int UiText { get; set; }
        public int UiDim { get; set; }
        public int UiAccent { get; set; }
        public int UiCardAlpha { get; set; }
        public string UiFont { get; set; }
        public int UiFontScale { get; set; }
        public string UiBgImage { get; set; }
        public int UiBgDim { get; set; }
        public string UiBgMode { get; set; }
        public bool UiAnimations { get; set; }
        public int UiAnimSpeed { get; set; }
        public bool UiValueAnim { get; set; }
        public string OvBgImage { get; set; }

        // ---- several people (off by default) ----
        /// <summary>Follow several people at the same time.</summary>
        public bool MultiEnabled { get; set; }
        /// <summary>The person the History graph, Statistics and Reports show: "" = the main person, or a followed person's Id.
        /// Anyone no longer followed falls back to the main person.</summary>
        public string DashPerson { get; set; }
        /// <summary>Whose mini chart the overlay shows: "" the main person, else a person's id (chosen by clicking a name).</summary>
        public string OvChartPerson { get; set; }
        /// <summary>MP-06: the next PhoneBox widget number to give a new person (numbers are never reused), and whether the
        /// people set up before 2.10.9 were given the numbers their position gave them.</summary>
        public int PhoneKeyNext { get; set; }
        public bool PhoneKeysAssigned { get; set; }
        /// <summary>The duplicate (two people following the same patient) the user was last told about at start.</summary>
        public string DuplicateWarned { get; set; }
        /// <summary>Name shown for the main person (the one in "Data source") when several people are followed.</summary>
        public string MainName { get; set; }
        /// <summary>Show the other people in the overlay.</summary>
        public bool MultiOverlay { get; set; }
        public List<PersonConfig> People { get; set; }

        // ---- general ----
        public bool StartWithWindows { get; set; }
        /// <summary>The "install on this PC?" question was already asked (asked only once).</summary>
        public bool InstallOffered { get; set; }
        /// <summary>Revision of the Public Beta notice the user has seen and dismissed (0 = none). Not consent to anything.</summary>
        public int PublicBetaNoticeSeen { get; set; }
        public bool StartMinimized { get; set; }
        /// <summary>Sidebar folded to icons only.</summary>
        public bool SideCollapsed { get; set; }
        /// <summary>Dashboard: the readings card shows a date range (true) instead of a single day.</summary>
        public bool DayRangeMode { get; set; }
        /// <summary>Dashboard: the readings card shows the 14-day GMI for each day of a date range (overrides DayRangeMode).</summary>
        public bool DayGmiMode { get; set; }
        /// <summary>Dashboard: the readings card shows the time in range of each day of a date range (overrides the two above).</summary>
        public bool DayTirMode { get; set; }
        /// <summary>Dashboard: the readings card shows the average of each hour of the day over a date range (overrides the others).</summary>
        public bool DayHourMode { get; set; }
        /// <summary>Dashboard: which report the readings card shows (index into its list of views); -1 = from the older switches above.</summary>
        public int DayReport { get; set; }
        /// <summary>Look for a new release on GitHub the first time GlucoWin starts each day.</summary>
        public bool AutoUpdateCheck { get; set; }
        /// <summary>Date (yyyy-MM-dd) of the last daily update check.</summary>
        public string LastUpdateCheck { get; set; }
        public bool TrayValueIcon { get; set; }
        public bool Hotkeys { get; set; }

        public AppSettings()
        {
            Source = ""; IntervalMin = 1; DelaySec = 10;
            LibreUserEnc = ""; LibrePassEnc = ""; LibreTld = "io"; LibrePatientId = ""; LibreBoundEnc = ""; LibreAcceptTerms = false; LibreVersion = "4.17.0"; LibreStateEnc = "";
            DexUserEnc = ""; DexPassEnc = ""; DexServer = "eu";
            MedUserEnc = ""; MedPassEnc = ""; MedTld = "eu"; MedPatientId = ""; MedBoundEnc = ""; MedUnit = "";
            NsUrl = ""; NsSecretEnc = ""; NsTokenEnc = ""; NsIobCob = true; NsTrustAll = false;

            UseMmol = false; ShowOtherUnit = false; FiveMinDelta = true; RelativeTime = true;
            TargetMin = 70; TargetMax = 180; ObsoleteMin = 10;
            ColorOk = unchecked((int)0xFF2ECC71); ColorOut = unchecked((int)0xFFF1C40F);
            ColorAlarm = unchecked((int)0xFFFF4D4D); ColorObsolete = unchecked((int)0xFF9E9E9E);
            ChartHours = 6; StatsHours = 24; DayReport = -1; HistoryKeep = 8; HistoryUnit = "all"; EncryptHistory = true; HideFromCapture = true; // new installs keep everything; 8 is the number shown if the user picks Days
            PhoneBoxEnabled = false;

            OvEnabled = true; OvX = 20; OvY = 20; OvVertical = false; OvScale = 100; OvOpacity = 100; OvBgOpacity = 35;
            OvBgColor = unchecked((int)0xFF000000); OvTextColor = unchecked((int)0xFFFFFFFF); OvColored = true;
            OvFont = "Segoe UI"; OvBold = true; OvFontText = "Segoe UI"; OvBoldText = true; OvFontClock = "Segoe UI"; OvBoldClock = true; OvOutline = true; OvCorner = 8;
            OvShowArrow = true; OvShowDelta = true; OvShowTime = true; OvShowOtherUnit = false; OvShowIobCob = false; OvShowUnit = false;
            OvShowClock = false; OvClock24 = true; OvClockSeconds = false; OvClockFirst = false;
            OvShowChart = false; OvChartHours = 2; OvFlash = true; OvLocked = false; OvClickThrough = false;

            AlarmsEnabled = true; InactiveEnabled = false; InactiveStart = "22:00"; InactiveEnd = "07:00"; ForceVeryLow = true;
            Alarms = new List<AlarmConfig>(); AlarmDefaults = CurrentAlarmDefaults; AlarmNotice = "";

            UiLanguage = "";
            OvFxLowEnabled = true; OvFxLowLevel = 70; OvFxLow1 = "pulse"; OvFxLow2 = "glow"; OvFxLowColor = unchecked((int)0xFFFF3B30);
            OvFxHighEnabled = true; OvFxHighLevel = 250; OvFxHigh1 = "heart"; OvFxHigh2 = "tint"; OvFxHighColor = unchecked((int)0xFFFF9500);
            OvFxIntensity = 60; OvFxSpeed = 100; OvFxTarget = "number"; OvAlarmStyle = "flash"; OvStyle = ""; UiStyle = "";
            Theme.LoadPreset(this, 0); UiCardAlpha = 100; UiFont = "Segoe UI"; UiFontScale = 100; UiBgImage = ""; UiBgDim = 55; UiBgMode = "cover";
            UiAnimations = true; UiAnimSpeed = 100; UiValueAnim = true; OvBgImage = "";
            StartWithWindows = true; StartMinimized = false; AutoUpdateCheck = true; LastUpdateCheck = ""; TrayValueIcon = true; Hotkeys = true;
            MultiEnabled = false; DashPerson = ""; OvChartPerson = ""; MainName = ""; MultiOverlay = true; People = new List<PersonConfig>();
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (Alarms == null) Alarms = new List<AlarmConfig>();
            if (People == null) People = new List<PersonConfig>();
            People.RemoveAll(p => p == null);
            // an ID becomes part of the person's history file name: anything unusual, or a duplicate, gets a fresh ID
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in People)
                if (!Safe.IsPersonId(p.Id) || !ids.Add(p.Id))
                {
                    if (!string.IsNullOrEmpty(p.Id)) Log.I("Settings: person ID replaced (invalid or duplicate)");
                    // a fresh ID no history on this PC uses (GW-15): never someone else's old history
                    p.Id = HistoryIds.NewUnused(this, ids);
                    ids.Add(p.Id);
                }
            // the main person's history (GW-15): "" = history.csv (as always). Anything unusual, or an ID a person already
            // uses, gets a new, empty history of its own: never another history attached by mistake
            if (MainHistoryId == null) MainHistoryId = "";
            if (MainHistoryId != "" && (!Safe.IsPersonId(MainHistoryId) || ids.Contains(MainHistoryId)))
            {
                Log.I("Settings: main history ID replaced (invalid or duplicate)");
                MainHistoryId = HistoryIds.NewUnused(this, ids);
            }
            if (MainName == null) MainName = "";
            if (DashPerson == null || DashPerson != "" && !Safe.IsPersonId(DashPerson)) DashPerson = "";
            if (OvChartPerson == null || OvChartPerson != "" && !Safe.IsPersonId(OvChartPerson)) OvChartPerson = "";
            // (PhoneBox keys are given in FromText and RebuildPeople, never here: the constructor runs this before a file is read)
            Alarms.RemoveAll(a => a == null || !AlarmTypes.All.Contains(a.Type));
            foreach (var t in AlarmTypes.All)
                if (!Alarms.Any(a => a.Type == t)) Alarms.Add(AlarmTypes.Default(t));
            if (IntervalMin < 1) IntervalMin = 1;
            if (OvScale < 30) OvScale = 100;
            if (OvOpacity < 5) OvOpacity = 100;
            if (string.IsNullOrEmpty(OvFont)) OvFont = "Segoe UI";
            if (string.IsNullOrEmpty(OvFontText)) OvFontText = OvFont;
            if (string.IsNullOrEmpty(OvFontClock)) OvFontClock = OvFont;
            if (string.IsNullOrEmpty(LibreVersion)) LibreVersion = "4.17.0";
            if (OvChartHours < 1) OvChartHours = 2;
            if (ChartHours < 1 && ChartHours != -1) ChartHours = 6;
            if (StatsHours < 1 && StatsHours != -1) StatsHours = 24;
            if (HistoryUnit != "d" && HistoryUnit != "m" && HistoryUnit != "y" && HistoryUnit != "all") { HistoryUnit = "d"; HistoryKeep = 8; }
            HistoryKeep = Math.Max(HistoryUnit == "d" ? 8 : 1, Math.Min(999, HistoryKeep));
            if (UiBg == 0 && UiText == 0) Theme.LoadPreset(this, 0);
            if (UiFontScale < 80) UiFontScale = 100;
            if (UiAnimSpeed < 25) UiAnimSpeed = 100;
        }

        public AlarmConfig Alarm(string type)
        {
            var a = Alarms.FirstOrDefault(x => x.Type == type);
            if (a == null) { a = AlarmTypes.Default(type); Alarms.Add(a); }
            return a;
        }

        public static string FilePath { get { return Paths.Get("settings.json"); } }

        /// <summary>Every secret value in these settings (decrypted usernames, passwords, tokens, the Libre session, the hashed
        /// Nightscout secret, patient IDs) and the people's names, for removing from log lines.</summary>
        public IEnumerable<string> SecretValues()
        {
            var list = new List<string>();
            AddSecrets(this, list);
            list.Add(MainName);
            if (People != null)
                foreach (var p in People)
                    if (p != null) { AddSecrets(p, list); list.Add(p.Name); }
            return list;
        }

        static void AddSecrets(object o, List<string> list)
        {
            foreach (var pr in o.GetType().GetProperties())
            {
                if (pr.PropertyType != typeof(string) || !pr.CanRead || pr.GetIndexParameters().Length > 0) continue;
                if (pr.Name.EndsWith("PatientId")) { list.Add((string)pr.GetValue(o, null)); continue; }
                if (!pr.Name.EndsWith("Enc")) continue;
                string v = Crypto.Unprotect((string)pr.GetValue(o, null));
                if (v == "") continue;
                if (pr.Name == "LibreStateEnc")
                {
                    try { var j = Json.Parse(v); list.Add(Json.Str(j, "t", "")); list.Add(Json.Str(j, "u", "")); } catch { }
                    continue;
                }
                list.Add(v);
                if (pr.Name == "NsSecretEnc") list.Add(Crypto.Sha1Hex(v));
            }
        }

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    string text = File.ReadAllText(Paths.Checked(FilePath)); // never through a link (R-07)
                    bool save;
                    var s = FromText(text, out save);
                    if (s != null)
                    {
                        if (save)
                        {
                            bool written = s.TrySave();
                            // ALM-03: alarm limits moved only if that is on file: otherwise the old limits stay for now and
                            // the change is tried again next time (never a notice for a change that was not saved)
                            if (s.alarmMigration != null)
                            {
                                if (written) Log.I(AlarmMigration.Describe(s.alarmMigration));
                                else { AlarmMigration.Revert(s, s.alarmMigration); Log.E("Alarm defaults: settings.json could not be written; the alarm limits stay as they were"); }
                                s.alarmMigration = null;
                            }
                            // four-fixes 1: reported as cleaned only once the file without the old marker is really written
                            if (s.copyMarkersMigrated)
                            {
                                if (written) Log.I("Copy marker migrated: settings.json no longer holds the copied account");
                                else Log.E("Copy marker: settings.json could not be rewritten; it stays as it was and the person still waits for their patient to be chosen");
                            }
                        }
                        return s;
                    }
                }
            }
            catch (Exception ex) { Log.E("Load settings: " + Msg.LogMessage(ex)); }
            return new AppSettings();
        }

        /// <summary>Settings read from a settings.json text: older plain fields encrypted, defaults filled in, and (MP-06) PhoneBox
        /// keys given (a file from before 2.10.9 keeps the keys people had then). save: the file should be written again.</summary>
        internal static AppSettings FromText(string text, out bool save)
        {
            save = false;
            var s = Json.De<AppSettings>(text);
            if (s == null) return null;
            bool migrated = MigratePlainFields(text, s);
            // release review L1: before EnsureDefaults drops empty entries, so the file's people and the loaded ones still pair up
            bool copy = MigrateCopyMarkers(text, s);
            s.EnsureDefaults();
            if (migrated) Log.I("Usernames and token encrypted in settings.json");
            bool keys = PhoneKeys.Assign(s);
            if (keys) Log.I("PhoneBox: a key of its own for each person");
            // owner decision 2026-12-25: a turned-off Medtrum connection never checked is not confirmed, so it is checked when it
            // is turned on (one that is running keeps working and is asked once, as before)
            bool med = false;
            foreach (var p in s.People)
                if (p != null && !p.Enabled && (p.Source ?? "") == "medtrum" && string.IsNullOrEmpty(p.MedUnit)) { p.MedUnit = MedtrumSource.Pending; med = true; }
            if (med) Log.I("Medtrum: turned-off connections never checked are now unconfirmed");
            s.copyMarkersMigrated = copy;
            bool alarms = UpdateAlarmDefaults(text, s);
            save = migrated || keys || med || copy || alarms;
            return s;
        }

        /// <summary>Moves the High and Very high alarms of a settings file from before this change to the new defaults (180 and
        /// 250 mg/dL), as AlarmMigration decides (only limits still at the old default that the person never changed). For a
        /// settings text that is not yet on file: nothing is logged and no notice is promised until the file is saved (see
        /// Load). Returns true if the file should be written again.</summary>
        internal static bool UpdateAlarmDefaults(string text, AppSettings s)
        {
            var plan = AlarmMigration.Decide(AlarmMigration.MarkerOf(text), s);
            if (plan == null) return false;
            AlarmMigration.Apply(s, plan);
            s.alarmMigration = plan;
            return true;
        }

        /// <summary>ALM-03: the alarm default change applied by FromText and not yet on file (null: none). Load keeps it
        /// only if the settings were saved, and otherwise puts the old limits back.</summary>
        internal AlarmMigration.Plan alarmMigration;

        /// <summary>Set by FromText when an earlier build's copy markers were found (Load reports the result of the rewrite).</summary>
        internal bool copyMarkersMigrated;

        /// <summary>Four-fixes 1: an earlier build stored a copied account's wait as "CopyNeedsPatient", holding the account
        /// (with its email) in plain text. Any such marker that is not empty becomes the yes/no wait (one that can't be read
        /// safely, too: the connection stays blocked until a patient is chosen); the old field is no longer read or written,
        /// so the next write leaves it out. The main person never waits. true = the file should be written again.</summary>
        internal static bool MigrateCopyMarkers(string text, AppSettings s)
        {
            bool any = false;
            try
            {
                var raw = Json.Parse(text) as Dictionary<string, object>;
                if (raw == null) return false;
                object v;
                if (raw.TryGetValue("CopyNeedsPatient", out v) && Marked(v)) any = true;
                if (s.CopyWaits) { s.CopyWaits = false; any = true; }
                var arr = Json.Arr(raw, "People");
                if (arr != null && s.People != null)
                    for (int i = 0; i < arr.Length && i < s.People.Count; i++)
                    {
                        var p = arr[i] as Dictionary<string, object>;
                        if (p == null || s.People[i] == null || !p.TryGetValue("CopyNeedsPatient", out v) || !Marked(v)) continue;
                        s.People[i].CopyWaits = true;
                        any = true;
                    }
            }
            catch (Exception ex) { Log.E("Migrate copy markers: " + ex.GetType().Name); }
            return any;
        }

        static bool Marked(object v) { return v != null && !(v is string && ((string)v).Trim() == ""); }

        /// <summary>Fields that older versions saved as plain text; now stored encrypted in "...Enc".</summary>
        static readonly string[] PlainFields = { "LibreUser", "DexUser", "MedUser", "NsToken" };

        /// <summary>Encrypts plain-text usernames/tokens from older settings files (main person and other people).
        /// Returns true if any were found, so the file is rewritten without them.</summary>
        static bool MigratePlainFields(string text, AppSettings s)
        {
            bool any = false;
            try
            {
                var raw = Json.Parse(text);
                any |= MigratePlain(raw, s);
                var arr = Json.Arr(raw, "People");
                if (arr != null && s.People != null)
                    for (int i = 0; i < arr.Length && i < s.People.Count; i++)
                        if (s.People[i] != null) any |= MigratePlain(arr[i], s.People[i]);
            }
            catch (Exception ex) { Log.E("Migrate settings: " + Msg.LogMessage(ex)); }
            return any;
        }

        static bool MigratePlain(object raw, object target)
        {
            bool any = false;
            var t = target.GetType();
            foreach (var name in PlainFields)
            {
                string v = Json.Str(raw, name, "");
                if (v == "") continue;
                any = true;
                var enc = t.GetProperty(name + "Enc");
                if (enc != null && string.IsNullOrEmpty((string)enc.GetValue(target, null)))
                    t.GetProperty(name).SetValue(target, v, null);
            }
            return any;
        }

        /// <summary>Settings copy of another person: Save() stores into the main settings instead of the file.</summary>
        [System.Web.Script.Serialization.ScriptIgnore]
        public Action SaveHook { get; set; }

        /// <summary>Oldest reading time to keep (unix ms) at "now", by calendar days, months or years; 0 = keep everything.</summary>
        public long HistoryCutoff(long now)
        {
            if (HistoryUnit == "all") return 0;
            var t = Gl.Local(now);
            return Gl.FromDate(HistoryUnit == "y" ? t.AddYears(-HistoryKeep) : HistoryUnit == "m" ? t.AddMonths(-HistoryKeep) : t.AddDays(-HistoryKeep));
        }

        /// <summary>About how many hours of history are kept (to choose the chart ranges); MaxValue = unlimited.</summary>
        public double HistoryHoursMax()
        {
            if (HistoryUnit == "all") return double.MaxValue;
            return HistoryKeep * (HistoryUnit == "y" ? 8766.0 : HistoryUnit == "m" ? 730.5 : 24.0);
        }

        // ---------- the main person's history and committed connection (GW-15) ----------

        /// <summary>Which history the main person's readings go to: "" = history.csv (every version before 2.10.3), otherwise
        /// history_&lt;id&gt;.csv. Changes only together with the connection, in the same atomic write of settings.json.</summary>
        public string MainHistoryId { get; set; }

        /// <summary>The main person's history file.</summary>
        [System.Web.Script.Serialization.ScriptIgnore]
        public string MainHistoryFile { get { return string.IsNullOrEmpty(MainHistoryId) ? "history.csv" : "history_" + MainHistoryId + ".csv"; } }

        /// <summary>Set before settings are replaced by an import and GlucoWin restarts: nothing in this process writes
        /// settings.json any more, so an old poll or the exit cannot overwrite the imported settings (GW-16).</summary>
        internal volatile bool Frozen;

        /// <summary>Tests: makes writing settings.json fail (a full disk or a locked file).</summary>
        internal static volatile bool ForceSaveFailure;

        // counts the commits of the connection settings (CommitSource): the interactive tests read it to count saves
        int sourceVersion;
        bool sessionChanged;
        // GW-18: changes only when the main person's connection or history is committed (not another person's). An engine
        // is bound to the version it was made for: a poll of an older version never fetches, stores or shows anything.
        int mainVersion;
        int copyOfMain = -1;

        /// <summary>The version of the main person's committed connection and history (GW-18).</summary>
        internal int MainVersion { get { lock (saveLock) return mainVersion; } }
        /// <summary>For a poll's copy: the main connection version it was made from (-1 = not a copy).</summary>
        internal int CopyOfMain { get { return copyOfMain; } }

        /// <summary>The main person's connection and history as text (GW-18): what an engine is bound to.</summary>
        string MainBinding()
        {
            // the stored values themselves (protected ones as stored, never re-protected), in a fixed order
            var sb = new System.Text.StringBuilder(MainHistoryId ?? "");
            foreach (var n in PersonConfig.SourceFields.OrderBy(x => x, StringComparer.Ordinal))
            {
                var pr = typeof(AppSettings).GetProperty(n);
                if (pr == null || pr.GetCustomAttributes(typeof(System.Web.Script.Serialization.ScriptIgnoreAttribute), true).Length > 0) continue;
                sb.Append('\n').Append(n).Append('=').Append(Convert.ToString(pr.GetValue(this, null), System.Globalization.CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>A copy of these settings for one poll (GW-15): the provider reads the committed connection from it and
        /// writes its session into it, never into these settings directly.</summary>
        internal AppSettings PollCopy()
        {
            AppSettings c;
            lock (saveLock) { c = Json.De<AppSettings>(Json.Ser(this)); c.copyOfMain = mainVersion; }
            c.People = new List<PersonConfig>(); // not needed to poll
            c.SaveHook = () => { c.sessionChanged = true; };
            return c;
        }

        /// <summary>Takes back the session a poll's copy changed, only if the connection is still the one it was copied
        /// from. Returns true when something was taken.</summary>
        internal bool AdoptSession(AppSettings c) { bool unsaved; return AdoptSession(c, out unsaved); }

        /// <summary>As AdoptSession(c). unsaved: a patient the provider bound was taken but is not on disk yet (the write
        /// failed); BindingUnsaved then stays set until a later save succeeds (RC3).</summary>
        internal bool AdoptSession(AppSettings c, out bool unsaved)
        {
            unsaved = false;
            if (c == null || !c.sessionChanged) return false;
            lock (saveLock)
            {
                // GW-15: a poll's copy made before the main person's connection or history was committed cannot bring its session
                // or binding back. RC3: only that connection counts (GW-18 version): a save of other people or settings does not
                // drop the patient this poll bound (it would be bound again, possibly to another only patient, on the next poll)
                if (c.copyOfMain != mainVersion) return false;
                LibreStateEnc = c.LibreStateEnc;
                LibreVersion = c.LibreVersion;
                // GW-20: the patient a provider bound (only ever set when none was bound: see Source.ResolvePatient)
                if (string.IsNullOrEmpty(LibreBoundEnc) && !string.IsNullOrEmpty(c.LibreBoundEnc)) { LibreBoundEnc = c.LibreBoundEnc; bindingUnsaved = true; }
                if (string.IsNullOrEmpty(MedBoundEnc) && !string.IsNullOrEmpty(c.MedBoundEnc)) { MedBoundEnc = c.MedBoundEnc; bindingUnsaved = true; }
            }
            TrySave();
            unsaved = bindingUnsaved;
            return true;
        }

        // RC3: a patient the provider bound is in these settings but not yet on disk. Nothing may be fetched with it (no
        // reading stored, shown, alarmed or sent) until a save succeeds; cleared only by a successful write.
        volatile bool bindingUnsaved;

        /// <summary>RC3: a bound patient is waiting to be written to disk (see Engine.Poll).</summary>
        internal bool BindingUnsaved { get { return bindingUnsaved; } }

        /// <summary>RC3: for a followed person's settings copy: writes what its connection changed by itself (session, bound
        /// patient) into the committed person and settings.json; true only if it is on disk. Set by PersonRunner.</summary>
        internal Func<bool> SaveChecked;

        /// <summary>Runs a under the settings lock (RC3: a runner is marked stopped there, so a write of its session or
        /// binding either finished before or never happens).</summary>
        internal void UnderSaveLock(Action a) { lock (saveLock) a(); }

        /// <summary>RC3: stores what a followed person's connection changed by itself (its session and the patient its
        /// provider bound) into that person's committed settings and writes settings.json, all under the settings lock. The
        /// person is found by ID when it is written (never through an object a People save may have replaced), and only for a
        /// runner still current (not stopped or replaced) whose person still follows the same account, server and patient
        /// (key) and does not wait for a patient to be chosen. A patient already bound is never replaced: the runner's copy
        /// takes the committed one. false = not written: not current, or the write failed (the committed person is then as
        /// it was, so a People save or a restart can never keep a binding that was not confirmed on disk).</summary>
        internal bool StorePersonSession(string id, string key, Func<bool> current, AppSettings ps)
        {
            lock (saveLock)
            {
                if (!current()) return false;
                var p = People == null ? null : People.FirstOrDefault(x => x != null && string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
                if (p == null || !p.Enabled || p.CopyWaits || SourceIdentity.Key(p) != key) return false;
                string st = p.LibreStateEnc, ver = p.LibreVersion, lb = p.LibreBoundEnc, mb = p.MedBoundEnc;
                p.LibreStateEnc = ps.LibreStateEnc; p.LibreVersion = ps.LibreVersion;
                if (string.IsNullOrEmpty(p.LibreBoundEnc)) p.LibreBoundEnc = ps.LibreBoundEnc ?? "";
                if (string.IsNullOrEmpty(p.MedBoundEnc)) p.MedBoundEnc = ps.MedBoundEnc ?? "";
                try
                {
                    var hook = SaveHook;
                    if (hook != null) hook(); // a settings copy (tests, drafts): nothing to write
                    else
                    {
                        if (Frozen) throw new IOException("settings are being replaced");
                        if (ForceSaveFailure) throw new IOException("settings write failure (test)");
                        Paths.WriteAtomic(FilePath, new System.Text.UTF8Encoding(false).GetBytes(Json.Ser(this)));
                    }
                }
                catch (Exception ex)
                {
                    Log.E("Saving a person's session failed (" + ex.GetType().Name + ")");
                    p.LibreStateEnc = st; p.LibreVersion = ver; p.LibreBoundEnc = lb; p.MedBoundEnc = mb;
                    return false;
                }
                ps.LibreBoundEnc = p.LibreBoundEnc; ps.MedBoundEnc = p.MedBoundEnc;
                return true;
            }
        }

        /// <summary>Changes the connection (and the history bound to it) and writes settings.json in one atomic step
        /// (GW-15): after a crash GlucoWin starts with all of the old settings or all of the new ones, never a mix. If the
        /// write fails, these settings are put back exactly as they were and false is returned.</summary>
        internal bool CommitSource(Action change)
        {
            if (SaveHook != null) throw new InvalidOperationException("not the main settings");
            lock (saveLock)
            {
                string before = Json.Ser(this);
                string mainBefore = MainBinding();
                var people = People; // the running people point at these objects
                string peopleBefore = Json.Ser(people); // compared with SameValues: key order can differ between two writes
                try
                {
                    change();
                    CarryPeopleSessions(people);
                    if (Frozen) throw new IOException("settings are being replaced");
                    if (ForceSaveFailure) throw new IOException("settings write failure (test)");
                    Paths.WriteAtomic(FilePath, new System.Text.UTF8Encoding(false).GetBytes(Json.Ser(this)));
                    sourceVersion++;
                    if (MainBinding() != mainBefore) mainVersion++;
                    bindingUnsaved = false;
                    return true;
                }
                catch (Exception ex)
                {
                    Log.E("Saving the connection failed (" + ex.GetType().Name + "); nothing has changed");
                    CopyFrom(Json.De<AppSettings>(before));
                    // the same person objects again, if their saved values are unchanged: the running people stay attached to
                    // the settings, and a session they read back is saved (not written into copies that nothing saves)
                    try { if (people != null && Json.SameValues(Json.Ser(people), peopleBefore)) People = people; } catch { }
                    return false;
                }
            }
        }

        /// <summary>Every saved value of o into these settings (to undo a failed commit).</summary>
        void CopyFrom(AppSettings o)
        {
            if (o == null) return;
            foreach (var pr in typeof(AppSettings).GetProperties())
            {
                if (!pr.CanWrite || !pr.CanRead || pr.GetIndexParameters().Length > 0 || pr.Name == "SaveHook") continue;
                if (pr.GetCustomAttributes(typeof(System.Web.Script.Serialization.ScriptIgnoreAttribute), true).Length > 0) continue;
                pr.SetValue(this, pr.GetValue(o, null), null);
            }
        }

        /// <summary>RC3: a People save is planned from copies of the committed people taken before it is written; what a
        /// running connection stored meanwhile into a committed person (StorePersonSession: the patient its provider bound,
        /// a renewed session) is carried into the saved person with the same ID, while that person still follows the same
        /// account, server and patient. A binding never goes to a person whose patient may have changed or who waits for a
        /// patient to be chosen, and a session only to the same sign-in details. Called under the settings lock.</summary>
        void CarryPeopleSessions(List<PersonConfig> before)
        {
            if (before == null || People == null || ReferenceEquals(before, People)) return;
            foreach (var n in People)
            {
                if (n == null) continue;
                var o = before.FirstOrDefault(x => x != null && !ReferenceEquals(x, n) && string.Equals(x.Id, n.Id, StringComparison.OrdinalIgnoreCase));
                if (o == null || n.CopyWaits) continue;
                var ch = SourceIdentity.Compare(o, n);
                if (ch == SourceChange.Identity) continue;
                if (string.IsNullOrEmpty(n.LibreBoundEnc)) n.LibreBoundEnc = o.LibreBoundEnc ?? "";
                if (string.IsNullOrEmpty(n.MedBoundEnc)) n.MedBoundEnc = o.MedBoundEnc ?? "";
                if (ch != SourceChange.Credentials) n.LibreStateEnc = o.LibreStateEnc;
            }
        }

        readonly object saveLock = new object();
        public void Save() { TrySave(); }

        /// <summary>Save, telling whether settings.json was really written (false: it is as it was).</summary>
        internal bool TrySave()
        {
            var chk = SaveChecked;
            if (chk != null) { bool ok = chk(); if (ok) bindingUnsaved = false; return ok; }
            var hook = SaveHook;
            if (hook != null) { hook(); bindingUnsaved = false; return true; }
            if (Frozen) return false; // settings are being replaced by an import (GW-16)
            try
            {
                lock (saveLock)
                {
                    if (ForceSaveFailure) throw new IOException("settings write failure (test)");
                    // all at once, never through a link: a crash leaves the old settings or the new ones (R-07)
                    Paths.WriteAtomic(FilePath, new System.Text.UTF8Encoding(false).GetBytes(Json.Ser(this)));
                    bindingUnsaved = false;
                }
                return true;
            }
            catch (Exception ex) { Log.E("Save settings: " + Msg.LogMessage(ex)); return false; }
        }
    }

    /// <summary>ALM-03: the one decision on moving old alarm defaults, shared by loading settings.json and importing a
    /// settings file. It reads the marker from the file's own text (a constructor default must never hide an older file),
    /// decides without changing anything, then applies. Releases before this change did not record whether a person chose
    /// exactly 250 or 300 mg/dL on purpose, so such a value moves like an untouched default; a limit changed since (marked
    /// Customized) never moves.</summary>
    static class AlarmMigration
    {
        public class Change
        {
            public string Type; public int From; public int To;
        }

        public class Plan
        {
            /// <summary>The file's marker before (0 = none).</summary>
            public int MarkerBefore;
            /// <summary>Limits that move (may be empty: only the marker is recorded).</summary>
            public readonly List<Change> Changes = new List<Change>();
        }

        /// <summary>The AlarmDefaults marker in a settings file's own text: 0 when it has none (from before the change) or
        /// cannot be read as a number.</summary>
        public static int MarkerOf(string text)
        {
            try
            {
                var raw = Json.Parse(text) as IDictionary<string, object>;
                object v;
                if (raw != null && raw.TryGetValue("AlarmDefaults", out v) && v is int) return Math.Max(0, (int)v);
            }
            catch (Exception ex) { Log.E("Alarm defaults: " + Msg.LogMessage(ex)); }
            return 0;
        }

        /// <summary>What moving to the current defaults would change for settings whose file had this marker, without
        /// changing them. Null: nothing to do (the file already has the current or a newer marker, never downgraded).
        /// Each limit is moved independently, only from exactly the old default and only if not Customized; one that would
        /// put High at or above Very high stays where it is.</summary>
        public static Plan Decide(int marker, AppSettings s)
        {
            if (marker >= AppSettings.CurrentAlarmDefaults) return null;
            var plan = new Plan { MarkerBefore = marker };
            var list = s.Alarms ?? new List<AlarmConfig>();
            var hi = list.FirstOrDefault(a => a != null && a.Type == AlarmTypes.High);
            var vh = list.FirstOrDefault(a => a != null && a.Type == AlarmTypes.VeryHigh);
            int newHi = AlarmTypes.Default(AlarmTypes.High).Threshold, newVh = AlarmTypes.Default(AlarmTypes.VeryHigh).Threshold;
            bool hiOld = hi != null && !hi.Customized && hi.Threshold == AppSettings.OldHighDefault;
            bool vhOld = vh != null && !vh.Customized && vh.Threshold == AppSettings.OldVeryHighDefault;
            if (hi != null && vh != null)
            {
                int hiAfter = hiOld ? newHi : hi.Threshold, vhAfter = vhOld ? newVh : vh.Threshold;
                if (hiAfter >= vhAfter)
                {
                    // a limit the person chose sits between: keep the order by leaving the old default where it is
                    if (vhOld && newVh <= hi.Threshold) vhOld = false;
                    if (hiOld && newHi >= (vhOld ? newVh : vh.Threshold)) hiOld = false;
                }
            }
            if (hiOld) plan.Changes.Add(new Change { Type = AlarmTypes.High, From = hi.Threshold, To = newHi });
            if (vhOld) plan.Changes.Add(new Change { Type = AlarmTypes.VeryHigh, From = vh.Threshold, To = newVh });
            return plan;
        }

        /// <summary>Moves the limits of the plan, records the current marker and, when a limit moved, the notice to show.</summary>
        public static void Apply(AppSettings s, Plan plan)
        {
            foreach (var c in plan.Changes) { var a = s.Alarms.FirstOrDefault(x => x != null && x.Type == c.Type); if (a != null) a.Threshold = c.To; }
            s.AlarmDefaults = AppSettings.CurrentAlarmDefaults;
            s.AlarmNotice = plan.Changes.Count > 0 ? Encode(plan.Changes) : (s.AlarmNotice ?? "");
        }

        /// <summary>Undoes Apply when the settings could not be saved: old limits, old marker, no notice.</summary>
        public static void Revert(AppSettings s, Plan plan)
        {
            foreach (var c in plan.Changes) { var a = s.Alarms.FirstOrDefault(x => x != null && x.Type == c.Type); if (a != null && a.Threshold == c.To) a.Threshold = c.From; }
            s.AlarmDefaults = plan.MarkerBefore;
            if (plan.Changes.Count > 0) s.AlarmNotice = "";
        }

        /// <summary>The English log line for a saved change.</summary>
        public static string Describe(Plan plan)
        {
            if (plan.Changes.Count == 0) return "Alarm defaults: marker recorded, no alarm limit moved";
            return "Alarm defaults: " + string.Join(", ", plan.Changes.Select(c => c.Type + " " + c.From + " -> " + c.To + " mg/dL"));
        }

        /// <summary>ALM-05: the notice's title.</summary>
        public static string NoticeTitle { get { return I18n.T("Alarm limits updated"); } }

        /// <summary>ALM-05: the notice's text for the pending changes, in the chosen language and unit (the app's own glucose
        /// formatting and rounding): one sentence per limit that moved, then what was kept and the request to review.
        /// Null when nothing is pending.</summary>
        public static string NoticeText(AppSettings s)
        {
            var changes = Decode(s.AlarmNotice);
            if (changes.Count == 0) return null;
            bool mmol = s.UseMmol;
            var lines = changes.Select(c => I18n.T("Your {0} alarm changed from {1} to {2}.", AlarmTypes.Name(c.Type), Gl.Fmt(c.From, mmol), Gl.Fmt(c.To, mmol) + " " + Gl.Unit(mmol))).ToList();
            lines.Add(I18n.T("GlucoWin's default High and Very high alarm limits now follow the target range. A limit that still had the old default value was moved, even if you had chosen that value yourself; limits you had set to other values were kept. Please review your alarm settings."));
            return string.Join("\n", lines);
        }

        /// <summary>"high:250:180;very_high:300:250".</summary>
        public static string Encode(IEnumerable<Change> changes)
        {
            return string.Join(";", changes.Select(c => c.Type + ":" + c.From.ToString(CultureInfo.InvariantCulture) + ":" + c.To.ToString(CultureInfo.InvariantCulture)));
        }

        /// <summary>The changes of a pending notice. Anything malformed, unknown or out of the glucose limits is left out.</summary>
        public static List<Change> Decode(string notice)
        {
            var list = new List<Change>();
            foreach (var part in (notice ?? "").Split(';'))
            {
                var f = part.Split(':');
                int from, to;
                if (f.Length != 3 || (f[0] != AlarmTypes.High && f[0] != AlarmTypes.VeryHigh)) continue;
                if (!int.TryParse(f[1], NumberStyles.None, CultureInfo.InvariantCulture, out from) || !int.TryParse(f[2], NumberStyles.None, CultureInfo.InvariantCulture, out to)) continue;
                if (from < 40 || from > 500 || to < 40 || to > 500 || list.Any(c => c.Type == f[0])) continue;
                list.Add(new Change { Type = f[0], From = from, To = to });
            }
            return list;
        }
    }
}
