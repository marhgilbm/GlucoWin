using System;

namespace GlucoPC
{
    /// <summary>MP-01: the big number on the Dashboard's current reading card. It remembers whose value it is showing (the
    /// engine of the person chosen), so choosing another person shows that person's reading on the very first frame: never a
    /// count from the previous person's number. Only a new reading of the same person counts up from the old value.</summary>
    class HeroValue
    {
        /// <summary>Starts an animation (key, milliseconds, step 0..1); a test plays the steps itself.</summary>
        public Action<string, double, Action<double>> Run = (k, ms, step) => Anim.Run(k, ms, step, null);
        /// <summary>Stops a running animation by its key.</summary>
        public Action<string> Cancel = k => Anim.Cancel(k);

        const string Key = "value";
        object owner;          // whose value is shown (an Engine)
        int target = -1;       // the reading being shown or counted up to
        float shown = float.NaN;

        /// <param name="who">The person shown (their Engine).</param>
        /// <param name="r">Their current reading, or null.</param>
        /// <param name="fromLow">The Dashboard was just shown: the entry count-up from 55 %.</param>
        /// <param name="animate">Value animations are on.</param>
        /// <param name="invalidate">Repaints the card.</param>
        /// <param name="countUp">The entry count-up is allowed (one person only: with several people it is skipped, so a
        /// number on screen is always someone's real reading).</param>
        public void Update(object who, Reading r, bool fromLow, bool animate, Action invalidate, bool countUp = true)
        {
            if (owner == null) owner = who; // the first value shown: not a change of person
            else if (!ReferenceEquals(who, owner))
            {
                // another person: their own value at once, and any count-up still running for the earlier one is dropped
                Cancel(Key);
                owner = who;
                target = r == null ? -1 : r.Mgdl;
                shown = r == null ? float.NaN : r.Mgdl;
                invalidate();
                return;
            }
            if (r == null) { Cancel(Key); target = -1; shown = float.NaN; invalidate(); return; }
            if (r.Mgdl == target && !fromLow) return;
            bool fromZero = fromLow || float.IsNaN(shown); // the count-up from 55 % (Dashboard shown, or a first reading)
            float from = fromZero ? r.Mgdl * 0.55f : shown, to = r.Mgdl;
            target = r.Mgdl;
            if (!animate || (fromZero && !countUp))
            {
                Cancel(Key); shown = to; invalidate(); return;
            }
            object me = who; int goal = target;
            Run(Key, 800, p =>
            {
                if (!ReferenceEquals(owner, me) || target != goal) return; // a late frame for an earlier person or reading
                shown = from + (to - from) * (float)p;
                invalidate();
            });
        }

        /// <summary>The number to draw for person who's reading r: the counted-up value only while it belongs to that same
        /// person and reading; otherwise the reading itself. -1 = no reading (the card shows "---").</summary>
        public int Display(object who, Reading r)
        {
            if (r == null) return -1;
            if (!ReferenceEquals(who, owner) || target != r.Mgdl || float.IsNaN(shown)) return r.Mgdl;
            return Math.Max(Gl.Min, (int)Math.Round(shown));
        }
    }
}
