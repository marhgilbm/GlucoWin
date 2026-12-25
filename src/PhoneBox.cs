using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;

namespace GlucoPC
{
    /// <summary>Sends readings and alarms to a local PhoneBox agent (https://github.com/ersinkoc/phonebox),
    /// which shows them on an Android phone. Best effort: if PhoneBox is not running nothing happens.
    ///
    /// GW-22: every message goes through one path. The caller gives a check that says whether the reading still belongs to
    /// the connection and history it came from (the engine's IsLive); it is run again by the worker just before sending,
    /// together with "PhoneBox is still on" and "the reading is still current", and the message itself (its age, its time
    /// to live) is built then, not when it was queued. There is no way to send without that check. At most a few messages
    /// wait at once (no backlog after a pause). A message already sent cannot be taken back, by GlucoWin or anyone.</summary>
    static class PhoneBox
    {
        const string BaseUrl = "http://127.0.0.1:8765";
        /// <summary>Messages waiting or being sent at most (GW-22): more are dropped, never queued without limit.</summary>
        internal const int MaxQueued = 4;
        static int queued;

        /// <summary>Pushes the value for a "Pushed value" widget with the key "glucosa" (the main person) or a person's own key
        /// (PhoneKeys.KeyOf). stillLive: the
        /// reading still belongs to its connection and history (checked again just before sending).</summary>
        public static void PushReading(AppSettings s, Reading r, string key, string person, Func<bool> stillLive)
        {
            if (s == null || r == null || stillLive == null || !s.PhoneBoxEnabled) return;
            Post("/api/push/" + Uri.EscapeDataString(key ?? ""), () => ReadingJson(s, r, person), s, r, stillLive);
        }

        /// <summary>The pushed value, built when it is sent (GW-22): null when it is no longer current or too old.</summary>
        static string ReadingJson(AppSettings s, Reading r, string person)
        {
            long now = Gl.Now();
            if (!ReadingRules.Live(r, now)) return null; // never a value ahead of the clock (GW-14)
            // the value disappears from the phone when it is too old to be trusted
            long ttl = Math.Max(5, s.ObsoleteMin) * 60L - (now - r.Time) / 1000;
            if (ttl <= 0) return null;
            bool mmol = s.UseMmol;
            string level;
            if (r.Mgdl <= s.Alarm(AlarmTypes.VeryLow).Threshold || r.Mgdl >= s.Alarm(AlarmTypes.VeryHigh).Threshold) level = "error";
            else if (r.Mgdl < s.TargetMin || r.Mgdl > s.TargetMax) level = "warn";
            else level = "ok";

            var sub = new StringBuilder();
            sub.Append(Gl.ArrowChar(r.Rate));
            if (!float.IsNaN(r.Delta)) sub.Append("  ").Append(Gl.FmtDelta(r.Delta, mmol));
            sub.Append("  · ").Append(Gl.T(r.Time));

            var data = new Dictionary<string, object>
            {
                { "value", Gl.Fmt(r.Mgdl, mmol) },
                { "unit", Gl.Unit(mmol) },
                { "title", string.IsNullOrEmpty(person) ? I18n.T("Glucosa") : person },
                { "sub", sub.ToString() },
                { "level", level },
                { "ttl", ttl }
            };
            return Json.Ser(data);
        }

        /// <summary>Shows an alarm on the phone (toast, vibration, lights up the night screen). stillLive: the reading that
        /// raised it still belongs to its connection and history (checked again just before sending, GW-22).</summary>
        public static void Notify(AppSettings s, string type, Reading r, string person, Func<bool> stillLive)
        {
            if (s == null || r == null || stillLive == null || !s.PhoneBoxEnabled) return;
            Post("/api/notify", () =>
            {
                if (!ReadingRules.Live(r, Gl.Now())) return null;
                bool mmol = s.UseMmol;
                string text = Gl.Fmt(r.Mgdl, mmol) + " " + Gl.Unit(mmol) + " " + Gl.ArrowChar(r.Rate);
                string title = AlarmTypes.Name(type) + (string.IsNullOrEmpty(person) ? "" : " · " + person);
                bool danger = type == AlarmTypes.VeryLow || type == AlarmTypes.VeryHigh || type == AlarmTypes.Low;
                var data = new Dictionary<string, object>
                {
                    { "title", "GlucoWin: " + title },
                    { "text", text },
                    { "level", danger ? "error" : "warn" },
                    { "vibrate", true },
                    { "wake", true },
                    { "seconds", 30 }
                };
                return Json.Ser(data);
            }, s, r, stillLive);
        }

        /// <summary>The only PhoneBox API methods GlucoWin calls: /api/notify and /api/push/<escaped key>.</summary>
        internal static bool PathAllowed(string path)
        {
            if (path == "/api/notify") return true;
            const string push = "/api/push/";
            if (path == null || !path.StartsWith(push, StringComparison.Ordinal) || path.Length == push.Length || path.Length > push.Length + 200) return false;
            foreach (char c in path.Substring(push.Length))
                if (!(char.IsLetterOrDigit(c) && c < 128) && c != '%' && c != '-' && c != '_' && c != '.' && c != '~') return false;
            return path.IndexOf("..", StringComparison.Ordinal) < 0;
        }

        /// <summary>Tests only: receives what would be sent (path, json) instead of the network. Never set by GlucoWin.</summary>
        internal static Action<string, string> SendHook;
        /// <summary>Tests only (GW-22): runs on the worker just before the checks, to change things "while queued". Never set by GlucoWin.</summary>
        internal static Action BeforeDispatch;

        /// <summary>The one way out (GW-22). On the worker, just before sending: PhoneBox is still on, the caller's check
        /// still holds, and the message can still be built (the reading is current and not expired); otherwise nothing is
        /// sent. A check that fails for any reason counts as "no", and the worker never crashes.</summary>
        static void Post(string path, Func<string> build, AppSettings s, Reading r, Func<bool> stillLive)
        {
            if (Interlocked.Increment(ref queued) > MaxQueued)
            {
                Interlocked.Decrement(ref queued);
                Log.I("PhoneBox: demasiados mensajes pendientes; este no se envía");
                return;
            }
            bool started = false;
            try
            {
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        var b = BeforeDispatch;
                        if (b != null) b();
                        if (!s.PhoneBoxEnabled || !stillLive()) return;
                        string json = build();
                        if (json == null) return;
                        var h = SendHook;
                        if (h != null) h(path, json); else Send(BaseUrl, path, json);
                    }
                    catch { }
                    finally { Interlocked.Decrement(ref queued); }
                });
                started = true;
            }
            finally { if (!started) Interlocked.Decrement(ref queued); }
        }

        /// <summary>Messages queued or being sent now (tests).</summary>
        internal static int Queued { get { return Volatile.Read(ref queued); } }

        /// <summary>Best effort: true only for a 2xx answer from the agent itself. Redirects are never followed (the
        /// glucose data must not go anywhere but the local agent), and nothing about the answer is logged.</summary>
        internal static bool Send(string baseUrl, string path, string json)
        {
            if (!PathAllowed(path)) { Log.E("PhoneBox: unexpected API path refused"); return false; }
            Net.Count();
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(baseUrl + path);
                req.Method = "POST";
                req.ContentType = "application/json; charset=utf-8";
                req.Timeout = 3000;
                req.ReadWriteTimeout = 3000;
                req.AllowAutoRedirect = false;
                req.Proxy = null;
                byte[] body = Encoding.UTF8.GetBytes(json);
                req.ContentLength = body.Length;
                using (var st = req.GetRequestStream()) st.Write(body, 0, body.Length);
                using (var r = (HttpWebResponse)req.GetResponse())
                {
                    int code = (int)r.StatusCode;
                    if (code >= 200 && code < 300) return true;
                    Log.I("PhoneBox: answer " + code + " not accepted (redirects are not followed)");
                    return false;
                }
            }
            catch (WebException ex)
            {
                var r = ex.Response as HttpWebResponse;
                Log.I("PhoneBox: " + (r != null ? "answer " + (int)r.StatusCode : ex.Status.ToString()));
                if (r != null) r.Close();
                return false;
            }
            catch (Exception ex) { Log.I("PhoneBox: " + ex.GetType().Name); return false; }
        }
    }

    /// <summary>MP-06: each followed person's own PhoneBox widget key, kept whatever happens to the others. The main person
    /// is always "glucosa".</summary>
    static class PhoneKeys
    {
        public static string KeyOf(PersonConfig p) { return "glucosa-" + p.PhoneKey; }

        /// <summary>Gives every person a key of their own. The first time (settings from before 2.10.9), the people sending
        /// then keep the key their position gave them ("glucosa-2", "-3"...) and the others follow; from then on a new person
        /// gets a number never used before, and a repeated or invalid key (a copied or damaged file) a fresh one. The first
        /// holder of a repeated key keeps it. True if anything changed (to be saved).</summary>
        public static bool Assign(AppSettings s)
        {
            if (s == null || s.People == null) return false;
            bool changed = false;
            if (!s.PhoneKeysAssigned)
            {
                int n = 2;
                Func<PersonConfig, bool> sending = x => x.Enabled && !string.IsNullOrEmpty(x.Source);
                foreach (var p in s.People.Where(sending)) p.PhoneKey = n++;
                foreach (var p in s.People.Where(x => !sending(x))) p.PhoneKey = n++;
                s.PhoneKeyNext = n;
                s.PhoneKeysAssigned = true;
                changed = true;
            }
            var used = new HashSet<int>();
            int max = 1;
            foreach (var p in s.People)
            {
                if (p.PhoneKey >= 2 && used.Add(p.PhoneKey)) max = Math.Max(max, p.PhoneKey);
                else p.PhoneKey = 0;
            }
            if (s.PhoneKeyNext <= max) { s.PhoneKeyNext = max + 1; changed = true; }
            foreach (var p in s.People)
                if (p.PhoneKey == 0) { p.PhoneKey = s.PhoneKeyNext++; changed = true; }
            return changed;
        }
    }
}
