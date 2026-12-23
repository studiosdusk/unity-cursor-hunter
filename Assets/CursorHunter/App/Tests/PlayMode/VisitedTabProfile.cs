using System;
using CursorHunter.Progression;
using NUnit.Framework;
using UnityEngine;

namespace CursorHunter.App.Tests
{
    // Navigation, pointer and animation tests start after the introductory guides.
    // Keep their wallet, XP and card fixtures independent of the tab requirements.
    internal sealed class VisitedTabProfile : IDisposable
    {
        private const string Key = "cursor_hunter.progression.v1";
        private const ProgressionTab All = ProgressionTab.Relics | ProgressionTab.Traits |
            ProgressionTab.Pets | ProgressionTab.World;
        private readonly string previous = PlayerPrefs.HasKey(Key) ? PlayerPrefs.GetString(Key) : null;

        public VisitedTabProfile(ProgressionTab tabs = All)
        {
            PlayerPrefs.DeleteKey(Key);
            Seed(tabs);
        }

        // For tests that already isolate and restore their own profile before loading Main.
        public static void Seed(ProgressionTab tabs = All)
        {
            if (!PlayerPrefs.HasKey(Key))
                Assert.That(TraitProgressionStore.Save(0, null, null, null, null), Is.True);
            var profile = JsonUtility.FromJson<TraitProgressionStore.SaveData>(PlayerPrefs.GetString(Key));
            profile.unlockedTabs |= tabs;
            profile.seenTabGuides |= tabs;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(profile));
        }

        public void Dispose()
        {
            if (previous == null) PlayerPrefs.DeleteKey(Key);
            else PlayerPrefs.SetString(Key, previous);
            PlayerPrefs.Save();
        }
    }
}
