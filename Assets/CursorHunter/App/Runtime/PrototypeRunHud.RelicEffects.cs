using CursorHunter.Combat;
using CursorHunter.Contracts;
using CursorHunter.Data;
using CursorHunter.Progression;
using UnityEngine;
using UnityEngine.UI;

namespace CursorHunter.App
{
    public sealed partial class PrototypeRunHud
    {
        private static readonly Color RelicBorder = new Color32(190, 146, 74, 255);
        private static readonly Color RelicFlash = new Color32(255, 234, 130, 255);
        private const float DiceRollDuration = .48f;
        private const float BagBurstDuration = .56f;

        private EffectSlot _bagSlot, _diceSlot;
        private Image _diceArrow;
        private Image[] _bagSparks;
        private float _diceRoll, _bagBurst;
        private int _bagStartLevel, _bagPointsPerMilestone, _bagPoints;
        private RelicProcFeedback _relicFeedback;
        private Sprite _cloverIcon, _krakenIcon;
        private bool HasRelicSlots => _bagSlot?.Frame.gameObject.activeSelf == true ||
                                       _diceSlot?.Frame.gameObject.activeSelf == true;

        private void BindRelicEffects(CombatRunController combat)
        {
            _cloverIcon = _krakenIcon = null;
            _bagPointsPerMilestone = 0;
            foreach (var relic in combat.RelicSnapshots)
            {
                if (!relic.Owned) continue;
                switch (relic.RelicId)
                {
                    case "relic.four_leaf_clover":
                        progressionController.TryGetRelicIcon(relic.RelicId, out _cloverIcon);
                        break;
                    case "relic.kraken_eye":
                        progressionController.TryGetRelicIcon(relic.RelicId, out _krakenIcon);
                        break;
                    case RelicInformation.AdventurersBagId:
                        _bagPointsPerMilestone = Mathf.FloorToInt(relic.EffectValue);
                        break;
                }
            }
            SubscribeRelicFeedback();
            if (combat.IsBossRun || combat.DragonEgg != null) return;

            // Six trait slots, one wider gap and two relics fit the timer's 483-unit width.
            float left = _traitStates.Count == 0 ? 0f : _traitStates.Count * SlotSpacing + 8f;
            if (combat.RolledLuckyDiceEffect != LuckyDiceEffect.None &&
                progressionController.TryGetRelicIcon(RelicInformation.LuckyDiceId, out var dice))
            {
                if (_diceSlot == null)
                {
                    _diceSlot = CreateRelicSlot("LuckyDice");
                    _diceSlot.Badge = RelicImage("Badge", _diceSlot.Frame.transform, new Vector2(43, -44), 26);
                    _diceArrow = RelicImage("Down", _diceSlot.Badge.transform, new Vector2(20, -17), 21);
                    _diceArrow.sprite = diceDownSprite;
                }
                ShowRelicSlot(_diceSlot, dice, left);
                bool health = combat.RolledLuckyDiceEffect == LuckyDiceEffect.MonsterHealth;
                _diceSlot.Badge.sprite = health ? diceHealthSprite : diceExperienceSprite;
                _diceArrow.gameObject.SetActive(health);
                _diceRoll = 0f;
                left += SlotSpacing;
            }

            if (_bagPointsPerMilestone <= 0 ||
                !progressionController.TryGetRelicIcon(RelicInformation.AdventurersBagId, out var bag)) return;
            if (_bagSlot == null)
            {
                _bagSlot = CreateRelicSlot("AdventurersBag");
                progressionController.GetRelicDiscoveryEffectSprites(out _, out var sparkle, out _);
                _bagSparks = new Image[sparkle != null ? 6 : 0];
                for (int i = 0; i < _bagSparks.Length; i++)
                {
                    _bagSparks[i] = RelicImage("Sparkle", _bagSlot.Frame.transform, Vector2.zero, i % 2 == 0 ? 15 : 10);
                    _bagSparks[i].sprite = sparkle;
                }
                CreateCounter(_bagSlot);
                _bagSlot.Counter.color = WaitingColor;
            }
            ShowRelicSlot(_bagSlot, bag, left);
            foreach (var spark in _bagSparks) spark.enabled = false;
            _bagBurst = 1f;
            _bagStartLevel = progressionController.PlayerLevel;
            _bagPoints = 0;
        }

        private EffectSlot CreateRelicSlot(string name)
        {
            if (_effectRow == null) CreateEffectRow();
            var slot = new EffectSlot();
            CreateEffectSlot(slot, name, 0f);
            return slot;
        }

        private static void ShowRelicSlot(EffectSlot slot, Sprite icon, float left)
        {
            slot.Frame.rectTransform.anchoredPosition = new Vector2(left + 27f, -27f);
            slot.Frame.color = RelicBorder;
            slot.Frame.raycastPadding = Vector4.zero;
            slot.Icon.sprite = icon;
            slot.Icon.rectTransform.localScale = Vector3.one;
            slot.Icon.rectTransform.localRotation = Quaternion.identity;
            slot.Badge.gameObject.SetActive(false);
            slot.Frame.gameObject.SetActive(true);
        }

        private Image RelicImage(string name, Transform parent, Vector2 center, float size)
        {
            var image = EffectPanel(name, parent, center, Vector2.one * size, Color.white);
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            return image;
        }

        private void RefreshBagPoints(CombatRunController combat)
        {
            // Project the same five-level milestones as settlement, without granting anything here.
            int level;
            if (experiencePresenter != null) level = experiencePresenter.DisplayedLevel;
            else
            {
                long before = progressionController.ExperiencePoints;
                level = ProgressionLevelCurve.GetLevel(before + System.Math.Min(combat.ExperienceEarned, long.MaxValue - before));
            }
            int points = Mathf.Max(0, level / 5 - _bagStartLevel / 5) * _bagPointsPerMilestone;
            if (points == _bagPoints) return;
            if (points > _bagPoints) _bagBurst = 0f;
            _bagPoints = points;
            _bagSlot.Badge.gameObject.SetActive(points > 0);
            _bagSlot.Frame.raycastPadding = points > 0 ? new Vector4(0f, -16f, 0f, 0f) : Vector4.zero;
            _bagSlot.Counter.SetText("+{0}", points);
            if (_hoveredEffect == _bagSlot) ShowEffectTooltip(_bagSlot);
        }

        private void SetRelicTooltip(bool bag)
        {
            _effectTitle.color = WaitingColor;
            if (bag)
            {
                _effectTitle.text = LocalizationCatalog.Get(RelicInformation.AdventurersBagId + ".title", "모험가의 가방");
                int next = (_bagStartLevel / 5 + 1) * 5;
                if (_bagPoints > 0)
                    _effectDescription.text = LocalizationCatalog.Format("ui.combat.relic.bag.earned",
                        "이번 전투 정산 시 특성 포인트 +{0}", _bagPoints);
                else if (_bagStartLevel >= ProgressionLevelCurve.MaximumLevel)
                    _effectDescription.text = LocalizationCatalog.Get("ui.combat.relic.bag.max", "최고 레벨에 도달했습니다");
                else if (next > ProgressionLevelCurve.MaximumLevel)
                    _effectDescription.text = LocalizationCatalog.Get(RelicInformation.AdventurersBagId + ".description", string.Empty);
                else
                    _effectDescription.text = LocalizationCatalog.Format("ui.combat.relic.bag.next",
                        "레벨 {0} 달성 시 특성 포인트 +{1}", next, _bagPointsPerMilestone);
                return;
            }

            _effectTitle.text = LocalizationCatalog.Get(RelicInformation.LuckyDiceId + ".title", "행운의 주사위");
            var modifiers = _observedCombat.RelicModifiers;
            _effectDescription.text = _observedCombat.RolledLuckyDiceEffect == LuckyDiceEffect.Experience
                ? LocalizationCatalog.Format("ui.combat.relic.dice.experience",
                    "이번 전투 경험치 +{0}%", modifiers.DiceExperiencePercent)
                : LocalizationCatalog.Format("ui.combat.relic.dice.health",
                    "이번 전투 몬스터 체력 −{0}%", modifiers.DiceMonsterHealthReductionPercent);
        }

        private void TickRelicEffects(float dt)
        {
            _relicFeedback?.Tick(dt);
            if (!_showingRun || dt <= 0f) return;
            if (_diceRoll < 1f && _diceSlot != null && _diceSlot.Frame.gameObject.activeSelf)
            {
                float t = _diceRoll = Mathf.Min(1f, _diceRoll + dt / DiceRollDuration);
                float remaining = 1f - t;
                var icon = _diceSlot.Icon.rectTransform;
                icon.localRotation = Quaternion.Euler(0f, 0f, 360f * remaining * remaining);
                icon.localScale = Vector3.one * (1f + .22f * Mathf.Sin(Mathf.PI * t));
                _diceSlot.Frame.color = Color.Lerp(RelicFlash, RelicBorder, t);
                if (t >= 1f) _diceSlot.Badge.gameObject.SetActive(true);
            }

            if (_bagBurst >= 1f || _bagSlot == null || !_bagSlot.Frame.gameObject.activeSelf) return;
            float burst = _bagBurst = Mathf.Min(1f, _bagBurst + dt / BagBurstDuration);
            _bagSlot.Frame.color = Color.Lerp(RelicFlash, RelicBorder, burst);
            _bagSlot.Icon.rectTransform.localScale = Vector3.one *
                (1f + .3f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, burst * 1.65f)));
            for (int i = 0; i < _bagSparks.Length; i++)
            {
                var spark = _bagSparks[i];
                spark.enabled = burst < 1f;
                // Leave the bottom of the frame clear for the +N counter.
                float angle = (-30f + 48f * i) * Mathf.Deg2Rad;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                spark.rectTransform.anchoredPosition = new Vector2(27, -26) + direction * (16f + 26f * (2f - burst) * burst);
                spark.color = new Color(1f, .88f, .52f, 1f - burst * burst);
            }
        }

        private void SubscribeRelicFeedback()
        {
            if (_observedCombat == null || !isActiveAndEnabled || (_cloverIcon == null && _krakenIcon == null)) return;
            _relicFeedback ??= new RelicProcFeedback((RectTransform)canvas.transform, LocalizedTypography.GetNumericFont());
            if (_cloverIcon != null) _observedCombat.CloverTriggered += ShowClover;
            if (_krakenIcon != null) _observedCombat.KrakenEyeTriggered += ShowKraken;
        }

        private void UnsubscribeRelicFeedback()
        {
            if (_observedCombat == null) return;
            _observedCombat.CloverTriggered -= ShowClover;
            _observedCombat.KrakenEyeTriggered -= ShowKraken;
        }

        private void ShowClover(Vector3 position) => _relicFeedback.ShowClover(position, _cloverIcon);
        private void ShowKraken(Vector3 position) => _relicFeedback.ShowKraken(position, _krakenIcon);
    }
}
