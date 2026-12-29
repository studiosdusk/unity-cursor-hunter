using System;

namespace CursorHunter.Progression
{
    // Persisted flags. Keep these values independent of the visual order of the buttons.
    [Flags]
    public enum ProgressionTab
    {
        Research = 1,
        Relics = 2,
        Traits = 4,
        Pets = 8,
        World = 16
    }

    public sealed partial class TraitScreenController
    {
        private const long PetTabGarnetThreshold = 150;
        private ProgressionTab _unlockedTabs = ProgressionTab.Research;
        private ProgressionTab _seenTabGuides;

        public bool IsTabUnlocked(ProgressionTab tab)
        {
            EnsureProgressionState();
            return (_unlockedTabs & tab) != 0;
        }

        public bool NeedsTabGuide(ProgressionTab tab) =>
            tab != ProgressionTab.Research && IsTabUnlocked(tab) && (_seenTabGuides & tab) == 0;

        public void MarkTabGuideShown(ProgressionTab tab)
        {
            if (!NeedsTabGuide(tab)) return;
            _seenTabGuides |= tab;
            if (!SaveProgressionState()) _seenTabGuides &= ~tab;
        }

        // Also reconstruct unlocks for profiles saved before the tab flags existed.
        // Never revoke access after a purchase or after reading a new relic.
        private ProgressionTab ResolveUnlockedTabs(TraitCardProgressData cards)
        {
            var tabs = _unlockedTabs | ProgressionTab.Research;
            if (relicEntries.Exists(entry => entry != null && entry.IsObtained))
                tabs |= ProgressionTab.Relics;
            if (ProgressionLevelCurve.GetLevel(_experiencePoints) >= 2 || cards.ownedIds.Count > 0 || cards.revealed)
                tabs |= ProgressionTab.Traits;
            if (_garnetBalance >= PetTabGarnetThreshold || ownedPets.Count > 0)
                tabs |= ProgressionTab.Pets;
            // First-clear history survives spending and raid-only resets. Affordability controls the bulb.
            if (_highestBossRewarded > 0 || cards.purchasedStageIds.Count > 0)
                tabs |= ProgressionTab.World;
            return tabs;
        }

        public bool CanUnlockAnyStage()
        {
            foreach (var stage in WorldStages)
                if (CanUnlockStage(stage)) return true;
            return false;
        }
    }
}
