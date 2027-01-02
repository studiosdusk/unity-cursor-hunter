using System;
using System.Globalization;
using CursorHunter.Combat;
using CursorHunter.Contracts;
using CursorHunter.Data;
using CursorHunter.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CursorHunter.App
{
    /// <summary>Shows saved XP plus this run's committed kills; never grants or saves rewards.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerExperiencePresenter : MonoBehaviour
    {
        [SerializeField] private TraitScreenController progression;
        [SerializeField] private Slider experienceSlider;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private TMP_Text experienceText;
        [SerializeField] private TraitPointPopup traitPointPopup;

        private CombatRunController combat;
        private CombatRunController subscribedCombat;
        private RunId runId;
        private long runStartExperience;
        private int lastFeatherLevel;
        private long displayedExperience = -1;
        private long? resultExperience;
        private bool useProgression = true;
        public long DisplayedExperience => displayedExperience;
        public int DisplayedLevel { get; private set; } = 1;

        private void Awake()
        {
            if (experienceSlider != null)
            {
                experienceSlider.minValue = 0;
                experienceSlider.maxValue = 1;
                experienceSlider.wholeNumbers = false;
                experienceSlider.transition = Selectable.Transition.None;
                experienceSlider.interactable = false;
                experienceSlider.navigation = new Navigation { mode = Navigation.Mode.None };
                foreach (var graphic in experienceSlider.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
            }
        }

        private void OnEnable()
        {
            if (progression != null) progression.ExperienceChanged += Refresh;
            Subscribe();
            displayedExperience = -1;
            Refresh();
        }

        private void OnDisable()
        {
            if (traitPointPopup != null) traitPointPopup.Hide();
            if (progression != null) progression.ExperienceChanged -= Refresh;
            Unsubscribe();
        }

        public void SetProgressionConnectionEnabled(bool value)
        {
            if (useProgression == value) return;
            useProgression = value;
            if (!runId.IsValid) Refresh();
        }

        public void ShowRunning(CombatRunController source)
        {
            if (source == null || !source.IsRunActive) return;
            if (runId != source.CurrentRunId)
            {
                if (traitPointPopup != null) traitPointPopup.Hide();
                Unsubscribe();
                runId = source.CurrentRunId;
                runStartExperience = SavedExperience;
                lastFeatherLevel = GetLastFeatherLevel(source);
                displayedExperience = -1;
                resultExperience = null;
            }
            combat = source;
            Subscribe();
            Refresh();
        }

        public void ShowResult(RunResult result)
        {
            if (!runId.IsValid || result.RunId != runId) return;
            Unsubscribe();
            combat = null;
            // A boss kill can finish the run in the same frame as its level-up.
            if (result.SettlementPolicy == RunSettlementPolicy.Discard && traitPointPopup != null)
                traitPointPopup.Hide();
            // Settlement may have already succeeded. Never add the run to the new saved total.
            // Retain the earned preview while an eligible settlement is waiting for a save retry.
            resultExperience = result.SettlementPolicy == RunSettlementPolicy.Eligible
                ? Math.Max(SavedExperience, AddSaturating(runStartExperience, result.ExperienceEarned))
                : SavedExperience;
            Refresh();
        }

        public void ResetDisplay()
        {
            if (traitPointPopup != null) traitPointPopup.Hide();
            Unsubscribe();
            combat = null;
            runId = default;
            resultExperience = null;
            Refresh();
        }

        /// <summary>Rebase a live preview after a test cheat changes saved XP.</summary>
        public void RefreshAfterTestExperienceChange()
        {
            if (combat != null && combat.IsRunActive && combat.CurrentRunId == runId)
            {
                runStartExperience = SavedExperience;
                lastFeatherLevel = GetLastFeatherLevel(combat);
            }
            else resultExperience = null;
            Refresh();
        }

        private long SavedExperience => useProgression && progression != null ? progression.ExperiencePoints : 0;

        private int GetLastFeatherLevel(CombatRunController source)
        {
            // Match settlement's cap using only the ownership and stacks captured at run start.
            foreach (var relic in source.RelicSnapshots)
            {
                if (!relic.Owned || relic.RelicId != RelicInformation.RainbowFeatherId || relic.EffectValue <= 0f)
                    continue;
                int level = ProgressionLevelCurve.GetLevel(runStartExperience);
                int stacks = Math.Max(1, relic.AcquiredLevelCount);
                while (level < ProgressionLevelCurve.MaximumLevel && stacks < int.MaxValue &&
                    RelicInformation.RainbowFeatherBonus(relic.EffectValue, relic.EffectValue2, stacks) < relic.EffectValue2)
                {
                    level++;
                    stacks++;
                }
                return level;
            }
            return 0;
        }

        private void Subscribe()
        {
            if (!isActiveAndEnabled || combat == null || subscribedCombat == combat) return;
            Unsubscribe();
            subscribedCombat = combat;
            subscribedCombat.RewardResolved += OnReward;
        }

        private void Unsubscribe()
        {
            if (subscribedCombat != null) subscribedCombat.RewardResolved -= OnReward;
            subscribedCombat = null;
        }

        private void OnReward(CombatRewardResolved reward)
        {
            if (reward.RunId != runId || reward.Experience <= 0) return;
            // Read the authoritative cumulative amount instead of summing repeatable notifications.
            if (combat != null && combat.CurrentRunId == runId) Refresh();
        }

        private void Refresh()
        {
            bool live = combat != null && combat.IsRunActive && combat.CurrentRunId == runId;
            long total = live ? AddSaturating(runStartExperience, combat.ExperienceEarned) : resultExperience ?? SavedExperience;
            total = Math.Max(0, total);
            if (displayedExperience == total) return;
            int level = ProgressionLevelCurve.GetLevel(total);
            // Opening the HUD or switching runs establishes a baseline, even mid-level.
            if (live && displayedExperience >= 0 && level > DisplayedLevel && traitPointPopup != null && isActiveAndEnabled)
            {
                int featherLevels = Math.Max(0, Math.Min(level, lastFeatherLevel) - DisplayedLevel);
                Sprite feather = null;
                if (featherLevels > 0 && progression != null)
                    progression.TryGetRelicIcon(RelicInformation.RainbowFeatherId, out feather);
                traitPointPopup.Play(level - DisplayedLevel, combat, feather, featherLevels);
            }
            displayedExperience = total;
            bool wasMaximum = DisplayedLevel >= ProgressionLevelCurve.MaximumLevel;
            DisplayedLevel = level;
            bool maximum = level >= ProgressionLevelCurve.MaximumLevel;
            long required = ProgressionLevelCurve.ExperienceForNextLevel(level);
            long current = maximum ? 0 : total - ProgressionLevelCurve.TotalExperienceForLevel(level);
            if (levelText != null) levelText.text = level.ToString(CultureInfo.InvariantCulture);
            if (experienceText != null)
            {
                if (maximum != wasMaximum)
                {
                    if (maximum) LocalizedTmpLabel.Attach(experienceText, "ui.combat.max", "MAX");
                    else if (experienceText.TryGetComponent<LocalizedTmpLabel>(out var label)) label.Unbind();
                }
                if (!maximum)
                    experienceText.text = CompactAmount.Format(current) + " / " + CompactAmount.Format(required);
            }
            if (experienceSlider != null)
                experienceSlider.SetValueWithoutNotify(maximum ? 1 : (float)((double)current / required));
        }

        private static long AddSaturating(long left, long right) => right > long.MaxValue - left ? long.MaxValue : left + right;
    }
}
