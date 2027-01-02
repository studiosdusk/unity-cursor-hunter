#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace CursorHunter.Audio
{
    public static partial class SoundEffects
    {
        // Only counters are maintained during playback. The monitor samples occupancy on demand.
        private sealed class CueCounters
        {
            public int requests, played, limitDrops, intervalDrops, poolDrops, displaced;
        }

        private static readonly Dictionary<SoundCue, CueCounters> Counters = new Dictionary<SoundCue, CueCounters>();
        public static int PeakVoices { get; private set; }

        public struct CueStatistics
        {
            public SoundCue cue;
            public string group;
            public int active, groupActive, limit, priority;
            public float minPlayInterval;
            public int requests, played, limitDrops, intervalDrops, poolDrops, displaced;
        }

        public static void ResetStatistics()
        {
            foreach (var counts in Counters.Values)
            {
                counts.requests = counts.played = counts.displaced = 0;
                counts.limitDrops = counts.intervalDrops = counts.poolDrops = 0;
            }
            PeakVoices = OccupiedVoices();
        }

        private static int OccupiedVoices()
        {
            int busy = 0;
            if (_root != null)
                foreach (var voice in _voices)
                    if (voice.IsBusy) busy++;
            return busy;
        }

        public static int GetStatistics(List<CueStatistics> results)
        {
            results.Clear();
            LoadCatalog();
            foreach (var pair in _cues)
            {
                var entry = pair.Value;
                var counts = Counters[pair.Key];
                if (entry.clip == null && counts.requests == 0) continue;
                var row = new CueStatistics
                {
                    cue = pair.Key,
                    group = entry.concurrencyGroup != null ? entry.concurrencyGroup.name : null,
                    limit = entry.Limit,
                    priority = entry.priority,
                    minPlayInterval = entry.Interval,
                    requests = counts.requests,
                    played = counts.played,
                    limitDrops = counts.limitDrops,
                    intervalDrops = counts.intervalDrops,
                    poolDrops = counts.poolDrops,
                    displaced = counts.displaced
                };
                if (_root != null)
                {
                    object key = entry.WindowKey;
                    foreach (var voice in _voices)
                    {
                        if (voice.entry == null || !ReferenceEquals(voice.entry.WindowKey, key) || !voice.IsBusy) continue;
                        row.groupActive++;
                        if (voice.entry == entry) row.active++;
                    }
                }
                results.Add(row);
            }
            return OccupiedVoices();
        }
    }
}
#endif
