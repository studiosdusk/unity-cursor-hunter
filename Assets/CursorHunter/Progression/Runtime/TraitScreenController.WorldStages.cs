using System.Linq;
using System.Collections.Generic;
using CursorHunter.Data;

namespace CursorHunter.Progression
{
    public sealed partial class TraitScreenController
    {
        private WorldStageDefinition[] _worldStages;
        public IReadOnlyList<WorldStageDefinition> WorldStages => _worldStages ??= WorldStageDefinition.LoadCatalog();

        // Returning to an earlier field must not reset the relic rate.
        public float RelicDropMultiplier
        {
            get
            {
                for (int i = WorldStages.Count - 1; i > 0; --i)
                    if (IsStageUnlocked(WorldStages[i]))
                        return i switch { 1 => .72f, 2 => .472f, 3 => .272f, 4 => .112f, _ => .052f };
                return .80f;
            }
        }

        public WorldStageDefinition SelectedWorldStage
        {
            get
            {
                var cards = TraitCards;
                foreach (var stage in WorldStages)
                    if (stage.stableId == cards.SelectedStageId && IsStageUnlocked(stage)) return stage;
                return WorldStages[0];
            }
        }

        public bool IsStageUnlocked(WorldStageDefinition stage) =>
            stage != null && (stage.initiallyUnlocked || TraitCards.OwnsStage(stage.stableId));

        public bool CanUnlockStage(WorldStageDefinition stage) =>
            stage != null && !IsStageUnlocked(stage) && IsStageUnlocked(stage.prerequisite) &&
            HighestBossStageCleared >= stage.requiredBossStage && stage.pointCost > 0 && BossPoints >= stage.pointCost;

        public bool TryChooseStage(WorldStageDefinition stage, bool purchase)
        {
            if (!WorldStages.Contains(stage)) return false;
            if (purchase ? !CanUnlockStage(stage) : !IsStageUnlocked(stage)) return false;
            if (!purchase && SelectedWorldStage == stage) return true;
            // CommitStage persists the selected world and this wallet in the same profile.
            long previous = _bossPoints;
            if (purchase) _bossPoints -= stage.pointCost;
            bool saved = false;
            try { saved = TraitCards.CommitStage(stage.stableId, purchase); }
            finally { if (!saved) _bossPoints = previous; }
            return NotifyTraitCardChange(saved);
        }
    }
}
