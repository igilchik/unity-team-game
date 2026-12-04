using System;
using System.Collections.Generic;

namespace IslandTycoon
{
    /// <summary>Expected requests of one need in a coming wave.</summary>
    [Serializable]
    public class NeedForecast
    {
        public int need;        // NeedType
        public int requests;    // how many guests will ask for it
        public float share;     // part of all requests of the wave 0..1
    }

    /// <summary>
    /// SCRUM-28: data model of the forecast of a wave: how many guests come and how many requests
    /// each need gets. Built from the same wave plan the game generates, so it matches the real wave.
    /// </summary>
    [Serializable]
    public class WaveForecast
    {
        public int wave;            // 1-based wave number
        public int guests;          // guests of the wave
        public int totalRequests;   // all requests of the wave
        public List<NeedForecast> needs = new List<NeedForecast>();   // only needs guests will ask for, most requested first

        /// <summary>Requests of one need (0 when guests will not ask for it).</summary>
        public int Requests(int need)
        {
            foreach (var n in needs) if (n.need == need) return n.requests;
            return 0;
        }

        /// <summary>The need with the most requests (-1 for an empty forecast).</summary>
        public int TopNeed => needs.Count > 0 ? needs[0].need : -1;

        /// <summary>Builds the forecast from the guest plans of a wave.</summary>
        public static WaveForecast FromPlans(int waveIndex, IList<GuestPlan> plans)
        {
            var f = new WaveForecast { wave = waveIndex + 1, guests = plans?.Count ?? 0 };
            var counts = new int[Needs.Count];
            if (plans != null)
                foreach (var p in plans)
                    foreach (var n in p.needs)
                        if (n >= 0 && n < counts.Length) { counts[n]++; f.totalRequests++; }
            for (int n = 0; n < counts.Length; n++)
                if (counts[n] > 0)
                    f.needs.Add(new NeedForecast { need = n, requests = counts[n], share = (float)counts[n] / Math.Max(1, f.totalRequests) });
            f.needs.Sort((a, b) => b.requests != a.requests ? b.requests.CompareTo(a.requests) : a.need.CompareTo(b.need));
            return f;
        }
    }
}
