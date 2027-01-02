using System.Collections.Generic;
using CursorHunter.Combat;
using CursorHunter.Data;
using CursorHunter.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CursorHunter.App
{
    public sealed partial class PrototypeRunHud
    {
        private const float SlotSpacing = 60f;
        private const float TooltipWidth = 398f;
        private const float TooltipTextWidth = TooltipWidth - 36f;
        private const float DescriptionTop = 46f;
        private static readonly Color ActiveColor = new Color32(120, 248, 194, 255);
        private static readonly Color WaitingColor = new Color32(255, 219, 120, 255);
        private static readonly Color MutedColor = new Color32(182, 195, 215, 255);
        private static readonly Color SurfaceColor = new Color32(23, 36, 59, 246);
        private static readonly Color InsetColor = new Color32(10, 19, 36, 248);

        // Timer text pulses near expiry. Keep the icon row on its stationary background.
        private Transform EffectAnchor => timerText != null ? timerText.transform.parent : _timerText.transform;
        private readonly List<TraitHudState> _traitStates = new List<TraitHudState>(8);
        private readonly List<TraitSlot> _traitSlots = new List<TraitSlot>(8);
        private RectTransform _effectRow;
        private RectTransform _effectTooltip;
        private TextMeshProUGUI _effectTitle, _effectDescription;
        private EffectSlot _hoveredEffect;

        private class EffectSlot
        {
            public Image Frame, Icon, Badge;
            public TextMeshProUGUI Counter;
        }

        private sealed class TraitSlot : EffectSlot
        {
            public TraitCardDefinition Card;
            public Image Check;
            public TraitHudState State;
        }

        private void RefreshRunEffects(CombatRunController combat, bool newRun)
        {
            if (progressionController == null) return;
            combat.GetTraitHudStates(_traitStates);
            // The combat loadout and its order are fixed for this RunId.
            if (newRun)
            {
                if (_traitStates.Count > 0 && _effectRow == null) CreateEffectRow();
                for (int i = 0; i < _traitStates.Count; i++)
                {
                    if (i == _traitSlots.Count) _traitSlots.Add(CreateTraitSlot(i));
                    var slot = _traitSlots[i];
                    slot.Card = progressionController.GetTraitCard(_traitStates[i].CardId);
                    if (slot.Card == null) continue;
                    slot.Frame.name = slot.Card.stableId;
                    slot.Icon.sprite = slot.Card.presentation.icon;
                    slot.Frame.gameObject.SetActive(true);
                }
                BindRelicEffects(combat);
                if (_effectRow != null) _effectRow.gameObject.SetActive(_traitStates.Count > 0 || HasRelicSlots);
            }
            if (_bagSlot != null && _bagSlot.Frame.gameObject.activeSelf)
            {
                RefreshBagPoints(combat);
            }

            for (int i = 0; i < _traitStates.Count; i++)
            {
                var slot = _traitSlots[i];
                if (slot.Card != null) RefreshTraitSlot(slot, _traitStates[i], newRun);
            }
        }

        private void HideRunEffects(bool keepFinalHit = false)
        {
            UnsubscribeRelicFeedback();
            if (!keepFinalHit) _relicFeedback?.Clear();
            _bagSlot?.Frame.gameObject.SetActive(false);
            _diceSlot?.Frame.gameObject.SetActive(false);
            HideEffectTooltip();
            _traitStates.Clear();
            if (_effectRow == null) return;
            _effectRow.gameObject.SetActive(false);
            foreach (var slot in _traitSlots) slot.Frame.gameObject.SetActive(false);
        }

        private static void RefreshTraitSlot(TraitSlot slot, TraitHudState state, bool force)
        {
            bool phaseChanged = force || state.Phase != slot.State.Phase;
            if (!phaseChanged && state.CurrentCount == slot.State.CurrentCount) return;
            slot.State = state;
            if (phaseChanged)
            {
                bool active = state.Phase == TraitHudPhase.Active;
                bool done = state.Phase == TraitHudPhase.Completed;
                bool dormant = done || state.Phase == TraitHudPhase.Inactive || state.Phase == TraitHudPhase.NoMoreTriggers;
                slot.Frame.color = active ? ActiveColor : new Color32(76, 100, 133, 245);
                slot.Icon.color = active ? Color.white : dormant
                    ? new Color32(146, 156, 174, 188) : new Color32(222, 229, 241, 255);
                slot.Counter.color = state.TargetCount > 0 ? WaitingColor : MutedColor;
                slot.Check.gameObject.SetActive(done);
                bool hasBadge = !done && (state.TargetCount > 0 || dormant);
                slot.Badge.gameObject.SetActive(hasBadge);
                slot.Frame.raycastPadding = hasBadge ? new Vector4(0f, -16f, 0f, 0f) : Vector4.zero;
                if (state.TargetCount == 0) slot.Counter.text = hasBadge ? "–" : string.Empty;
            }
            if (state.TargetCount > 0) slot.Counter.SetText("{0}", state.TargetCount - state.CurrentCount);
        }

        private void ShowEffectTooltip(EffectSlot slot)
        {
            if (!_showingRun || !slot.Frame.gameObject.activeInHierarchy) return;
            if (_hoveredEffect != slot)
            {
                HideEffectTooltip();
                _hoveredEffect = slot;
                slot.Frame.rectTransform.localScale = Vector3.one * 1.08f;
                _effectTooltip.gameObject.SetActive(true);
            }
            if (slot is TraitSlot trait) SetTraitTooltip(trait.Card);
            else SetRelicTooltip(slot == _bagSlot);
            float height = Mathf.Ceil(_effectDescription.GetPreferredValues(
                _effectDescription.text, TooltipTextWidth, Mathf.Infinity).y);
            _effectDescription.rectTransform.sizeDelta = new Vector2(TooltipTextWidth, height + 4f);
            _effectTooltip.sizeDelta = new Vector2(TooltipWidth, DescriptionTop + height + 14f);
            float x = Mathf.Clamp(slot.Frame.rectTransform.anchoredPosition.x - TooltipWidth / 2f,
                0f, Mathf.Max(0f, _effectRow.rect.width - TooltipWidth));
            _effectTooltip.anchoredPosition = new Vector2(x, -82f);
        }

        private void SetTraitTooltip(TraitCardDefinition card)
        {
            string key = card.presentation.textKey;
            _effectTitle.color = card.rank switch
            {
                TraitCardRank.Diamond => new Color32(123, 239, 249, 255),
                TraitCardRank.Gold => new Color32(255, 214, 90, 255),
                _ => Color.white
            };
            _effectTitle.text = LocalizationCatalog.Get(key + ".title", card.name);
            // Combat tooltips describe the effect without the timing details on the acquisition card.
            string descriptionKey = card.gameplay.effectKind switch
            {
                TraitCardEffectKind.PeriodicCursorRangeBoost => "ui.combat.trait.eagle",
                TraitCardEffectKind.FinalSecondsRewardBonus => "ui.combat.trait.fever",
                TraitCardEffectKind.PeriodicMonsterBombMark => "ui.combat.trait.bomb",
                _ => key + ".description"
            };
            _effectDescription.text = TraitCardTextFormatter.Format(
                LocalizationCatalog.Get(descriptionKey, string.Empty), card.gameplay);
        }

        private void HideEffectTooltip()
        {
            if (_hoveredEffect != null && _hoveredEffect.Frame != null)
                _hoveredEffect.Frame.rectTransform.localScale = Vector3.one;
            _hoveredEffect = null;
            if (_effectTooltip != null) _effectTooltip.gameObject.SetActive(false);
        }

        private void CreateEffectRow()
        {
            _effectRow = new GameObject("RunEffects", typeof(RectTransform)).GetComponent<RectTransform>();
            _effectRow.SetParent(EffectAnchor, false);
            _effectRow.anchorMin = Vector2.zero;
            _effectRow.anchorMax = Vector2.right;
            _effectRow.pivot = Vector2.up;
            _effectRow.anchoredPosition = new Vector2(0f, -14f);
            _effectRow.sizeDelta = new Vector2(0f, 72f);
            _effectRow.gameObject.SetActive(false);
            _effectTooltip = EffectPanel("EffectTooltip", _effectRow, Vector2.zero,
                new Vector2(TooltipWidth, 0f), SurfaceColor).rectTransform;
            _effectTooltip.pivot = Vector2.up;
            _effectTitle = EffectLabel("Title", _effectTooltip, new Vector2(18, -9),
                new Vector2(TooltipTextWidth, 32), 25, TextAnchor.MiddleLeft);
            _effectDescription = EffectLabel("Description", _effectTooltip, new Vector2(18, -DescriptionTop),
                new Vector2(TooltipTextWidth, 60), 20, TextAnchor.UpperLeft);
            _effectDescription.enableAutoSizing = false;
            _effectDescription.color = new Color32(227, 236, 248, 255);
            LocalizedTypography.ApplyLineBreaks(_effectDescription);
            _effectTooltip.gameObject.SetActive(false);
        }

        private void CreateEffectSlot(EffectSlot slot, string name, float left)
        {
            slot.Frame = EffectPanel(name, _effectRow, new Vector2(left + 27f, -27f),
                new Vector2(54, 54), Color.white);
            var root = slot.Frame.rectTransform;
            root.gameObject.AddComponent<CursorAttackPassthrough>();
            slot.Frame.raycastTarget = true;
            var events = root.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            enter.callback.AddListener(_ => ShowEffectTooltip(slot));
            exit.callback.AddListener(_ => { if (_hoveredEffect == slot) HideEffectTooltip(); });
            events.triggers.Add(enter);
            events.triggers.Add(exit);
            EffectPanel("Surface", root, new Vector2(27, -27), new Vector2(50, 50), SurfaceColor);
            slot.Icon = EffectPanel("Icon", root, new Vector2(27, -26), new Vector2(43, 43), Color.white);
            slot.Icon.type = Image.Type.Simple;
            slot.Icon.preserveAspect = true;
        }

        private void CreateCounter(EffectSlot slot)
        {
            slot.Badge = EffectPanel("Badge", slot.Frame.rectTransform, new Vector2(27, -58), new Vector2(50, 24), InsetColor);
            slot.Counter = EffectLabel("Counter", slot.Badge.rectTransform, Vector2.zero,
                new Vector2(50, 24), 19, TextAnchor.MiddleCenter);
        }

        private TraitSlot CreateTraitSlot(int index)
        {
            var slot = new TraitSlot();
            CreateEffectSlot(slot, "Trait", index * SlotSpacing);
            CreateCounter(slot);
            slot.Check = EffectPanel("Completed", slot.Frame.rectTransform, new Vector2(42, -45), new Vector2(24, 24), ActiveColor);
            slot.Check.type = Image.Type.Simple;
            slot.Check.sprite = completedEffectSprite;
            slot.Check.preserveAspect = true;
            return slot;
        }

        private Image EffectPanel(string name, Transform parent, Vector2 center, Vector2 size, Color color)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = panel.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.sizeDelta = size;
            rect.anchoredPosition = center;
            panel.sprite = effectPanelSprite;
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 3f;
            panel.color = color;
            panel.raycastTarget = false;
            return panel;
        }

        private TextMeshProUGUI EffectLabel(string name, Transform parent, Vector2 position, Vector2 size,
            int fontSize, TextAnchor alignment)
        {
            var label = CreateText(name, parent, Vector2.up, Vector2.up, Vector2.up, position, size, fontSize, alignment);
            LocalizedUiFont.Bind(label);
            label.enableAutoSizing = true;
            label.fontSizeMin = 14;
            label.fontSizeMax = fontSize;
            return label;
        }
    }
}
