using System;
using System.Collections.Generic;

namespace HylandUnderworld
{
    // Each dose keeps its own onset and expiry. Adding one never rewinds an existing dose.
    internal sealed class DrugDoseTimeline
    {
        internal const float FadeIn = 6f, FadeOut = 20f;
        internal sealed class Dose
        {
            internal string Drug;
            internal float Start, End;
            internal float Weight(float now)
            {
                float fade = Math.Clamp((now - Start) / FadeIn, 0f, 1f) * Math.Clamp((End - now) / FadeOut, 0f, 1f);
                return fade * fade * (3f - 2f * fade);
            }
        }
        internal readonly List<Dose> Doses = new List<Dose>();
        internal void Add(string drug, float now, float seconds)
            => Doses.Add(new Dose { Drug = drug, Start = now, End = now + Math.Max(FadeIn + FadeOut + 5f, seconds) });
        internal void Prune(float now) => Doses.RemoveAll(d => d.End <= now);
        internal void Clear() => Doses.Clear();
    }
}
