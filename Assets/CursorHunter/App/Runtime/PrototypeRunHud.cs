using CursorHunter.Contracts;
using CursorHunter.Combat;
using CursorHunter.Progression;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using CursorHunter.Data;

namespace CursorHunter.App
{
    /// <summary>
    /// Lightweight runtime HUD for the prototype timer and result state.
    /// It intentionally avoids editing the existing art/UI prefabs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PrototypeRunHud : MonoBehaviour
    {
        [SerializeField] private Canvas canvas;
        [SerializeField] private TraitScreenController progressionController;
        [SerializeField] private Font uiFont;
        [SerializeField] private CombatGemstoneList gemstoneList;
        [SerializeField] private BattleResultPresentation battleResult;
        [SerializeField] private PlayerExperiencePresenter experiencePresenter;
        [Tooltip("씬에 배치된 남은 시간 텍스트. 초:1/100초로 표시합니다. 예: 15:00")]
        [SerializeField] private TextMeshProUGUI timerText;
        [Tooltip("피버타임 특성이 적용되는 동안의 텍스트 색상. 3초 이하의 경고 색상이 우선합니다.")]
        [SerializeField] private Color timerFeverColor = new Color32(255, 225, 50, 255);
        [Tooltip("남은 시간이 3초 이하일 때의 텍스트 색상")]
        [SerializeField] private Color timerApproachingColor = new Color32(255, 190, 85, 255);
        [Tooltip("남은 시간이 1초 이하일 때의 텍스트 색상")]
        [SerializeField] private Color timerWarningColor = new Color32(255, 102, 77, 255);

        private TextMeshProUGUI _timerText;
        private int _displayedTimerCentiseconds = -1;
        private Color _timerNormalColor;
        private Vector3 _timerNormalScale;
        private bool _hasTimerNormalColor;
        private bool _showingRun;
        private Button _progressionInfoButton;
        private GameObject _resultPanel;
        private TextMeshProUGUI _resultText;
        private TMP_FontAsset _runtimeFont;
        private bool _traitConnectionEnabled;
        private bool _waitingForCollection;
        private RunResult _pendingResult;
        private RunId _activeRunId;
        private bool _acceptResult;
        private CombatRunController _observedCombat;
        private RectTransform _relicEffects;
        private Image _bagEffectIcon;
        private Image _diceEffectIcon;
        private TextMeshProUGUI _relicEffectTooltip;
        private int _bagEffectPoints;
        private int _shownBagLevel;
        private bool _hoveringBag;
#if UNITY_EDITOR
        private AppUiRootController _editorUi;
        private TextMeshProUGUI _editorPlaytimeText;
        private double _editorPlaytimeElapsed;
        private double _editorStageElapsed;
        private int _editorObservedBossTier = -1;
        private LocalizedTmpLabel _editorClockLabel;
        private long _editorPlaytimeLastSecond = -1;
        private bool _editorApplicationPaused;
#endif

        private void OnEnable() => LocalizationCatalog.Changed += RefreshHudLanguage;
        private void OnDisable() => LocalizationCatalog.Changed -= RefreshHudLanguage;

        private void RefreshHudLanguage()
        {
            if (timerText == null && _timerText != null && _showingRun && _observedCombat != null)
                RefreshPrototypeTimer(_observedCombat);
            if (_relicEffectTooltip != null && _relicEffectTooltip.gameObject.activeInHierarchy)
                ShowRelicEffectTooltip(_hoveringBag);
            if (_resultPanel != null && _resultPanel.activeInHierarchy && _pendingResult.RunId.IsValid)
                DisplayResult(_pendingResult);
        }

        private void Start()
        {
#if UNITY_EDITOR
            _editorUi = GetComponent<AppUiRootController>();
            _editorPlaytimeElapsed = 0d;
            _editorStageElapsed = 0d;
            _editorObservedBossTier = progressionController != null
                ? progressionController.HighestBossStageCleared
                : 0;
#endif
        }

#if UNITY_EDITOR
        private void OnApplicationPause(bool paused) => _editorApplicationPaused = paused;

        private static bool IsEditorPlaytimePaused(
            bool applicationPaused, bool applicationFocused, float timeScale, bool combatPaused) =>
            applicationPaused || !applicationFocused || timeScale <= 0.001f || combatPaused;
#endif

        private void Update()
        {
#if UNITY_EDITOR
            UpdateEditorPlaytimeClock();
#endif
            if (_hoveringBag && _observedCombat != null) RefreshBagTooltip();
            if (!_waitingForCollection || gemstoneList != null && gemstoneList.IsFinishingCollection) return;
            _waitingForCollection = false;
            DisplayResult(_pendingResult);
        }

#if UNITY_EDITOR
        private void UpdateEditorPlaytimeClock()
        {
            // Start measuring play only once the player has left the title, including its settings overlay.
            if (_editorUi != null && _editorUi.IsVisible(UiScreenId.Title))
            {
                if (_editorPlaytimeText != null) _editorPlaytimeText.transform.parent.gameObject.SetActive(false);
                return;
            }

            if (_editorPlaytimeText == null)
            {
                if (canvas == null)
                {
                    canvas = GameObject.Find("UICanvas")?.GetComponent<Canvas>();
                }
                if (canvas == null)
                {
                    canvas = FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);
                }
                if (canvas == null)
                {
                    return;
                }

                if (_runtimeFont == null)
                {
                    _runtimeFont = LocalizedTypography.GetDefaultUiFont() ?? LocalizedTypography.GetFont(uiFont);
                }

                GameObject clockObject = new GameObject(
                    "EditorPlaytimeClock",
                    typeof(RectTransform),
                    typeof(Image));
                clockObject.transform.SetParent(canvas.transform, false);
                RectTransform clockRect = clockObject.GetComponent<RectTransform>();
                // Keep this editor-only timer in the gutter above the menu, including on 4:3.
                clockRect.anchorMin = new Vector2(.02f, .97f);
                clockRect.anchorMax = new Vector2(.32f, 1f);
                clockRect.offsetMin = clockRect.offsetMax = Vector2.zero;

                Image clockBackground = clockObject.GetComponent<Image>();
                clockBackground.color = new Color(0.025f, 0.06f, 0.11f, 0.82f);
                clockBackground.raycastTarget = false;

                Canvas foreground = clockObject.AddComponent<Canvas>();
                foreground.overrideSorting = true;
                foreground.sortingLayerID = canvas.sortingLayerID;
                foreground.sortingOrder = canvas.sortingOrder + 30;

                _editorPlaytimeText = CreateText(
                    "Label",
                    clockObject.transform,
                    Vector2.zero,
                    Vector2.one,
                    new Vector2(0.5f, 0.5f),
                    Vector2.zero,
                    new Vector2(-16f, -8f),
                    14,
                    TextAnchor.MiddleCenter);
                _editorPlaytimeText.color = new Color(0.84f, 0.91f, 1f, 1f);
                _editorPlaytimeText.fontStyle = FontStyles.Bold;
                _editorPlaytimeText.enableAutoSizing = true;
                _editorPlaytimeText.fontSizeMin = 9f;
                _editorPlaytimeText.fontSizeMax = 16f;
                _editorPlaytimeText.textWrappingMode = TextWrappingModes.NoWrap;
                // Change font and caption in one callback, even if another screen forces a canvas rebuild.
                LocalizedTypography.ApplyKoreanTheme(_editorPlaytimeText);
                _editorClockLabel = _editorPlaytimeText.gameObject.AddComponent<LocalizedTmpLabel>();
                _editorPlaytimeLastSecond = -1;
            }
            else if (!_editorPlaytimeText.transform.parent.gameObject.activeSelf)
                _editorPlaytimeText.transform.parent.gameObject.SetActive(true);

            if (progressionController == null)
            {
                progressionController = FindFirstObjectByType<TraitScreenController>(
                    FindObjectsInactive.Include);
            }

            int bossTier = progressionController != null
                ? progressionController.HighestBossStageCleared
                : 0;
            if (_editorObservedBossTier < 0)
            {
                _editorObservedBossTier = bossTier;
            }
            else if (bossTier != _editorObservedBossTier)
            {
                _editorObservedBossTier = bossTier;
                _editorPlaytimeLastSecond = -1;
                _editorStageElapsed = 0d;
            }

            bool paused = IsEditorPlaytimePaused(
                _editorApplicationPaused,
                Application.isFocused,
                Time.timeScale,
                _observedCombat != null && _observedCombat.IsPaused);
            if (!paused)
            {
                double delta = Math.Max(0d, Time.unscaledDeltaTime);
                _editorPlaytimeElapsed += delta;
                _editorStageElapsed += delta;
            }

            long elapsedSeconds = Math.Max(0L, (long)_editorPlaytimeElapsed);
            if (elapsedSeconds == _editorPlaytimeLastSecond)
            {
                return;
            }

            _editorPlaytimeLastSecond = elapsedSeconds;
            long hours = elapsedSeconds / 3600;
            int minutes = (int)(elapsedSeconds / 60 % 60);
            int seconds = (int)(elapsedSeconds % 60);
            long stageSeconds = Math.Max(0L, (long)_editorStageElapsed);
            int stageMinutes = (int)(stageSeconds / 60 % 60);
            int stageRemainder = (int)(stageSeconds % 60);
            int displayedBoss = Mathf.Clamp(bossTier + 1, 1, 20);
            long stageHours = stageSeconds / 3600;
            _editorClockLabel.BindFormat(
                "ui.timer.total.and.stage",
                "전체 {0}   보스 {1}단계 {2}",
                $"{hours:00}:{minutes:00}:{seconds:00}",
                displayedBoss,
                $"{stageHours:00}:{stageMinutes:00}:{stageRemainder:00}");
        }
#endif

        public void SetTraitConnectionEnabled(bool enabled)
        {
            _traitConnectionEnabled = enabled;
            experiencePresenter?.SetProgressionConnectionEnabled(enabled);
            if (_progressionInfoButton != null)
            {
                bool showingResult = battleResult == null && _resultPanel != null && _resultPanel.activeSelf;
                _progressionInfoButton.gameObject.SetActive(enabled && (_showingRun || showingResult));
            }
        }

        public void Initialize()
        {
            if (!_traitConnectionEnabled && _progressionInfoButton != null)
                _progressionInfoButton.gameObject.SetActive(false);
            if (canvas == null)
            {
                GameObject canvasObject = GameObject.Find("UICanvas");
                if (canvasObject != null)
                {
                    canvas = canvasObject.GetComponent<Canvas>();
                }
            }

            if (canvas == null)
            {
                canvas = FindFirstObjectByType<Canvas>();
            }

            if (canvas == null)
            {
                Debug.LogWarning("PrototypeRunHud could not find a Canvas.", this);
                return;
            }

            if (_traitConnectionEnabled && progressionController == null)
            {
                progressionController = FindFirstObjectByType<TraitScreenController>(
                    FindObjectsInactive.Include);
            }

            if (_runtimeFont == null)
            {
                _runtimeFont = LocalizedTypography.GetDefaultUiFont() ?? LocalizedTypography.GetFont(uiFont);
            }

            if (gemstoneList == null)
                gemstoneList = canvas.GetComponentInChildren<CombatGemstoneList>(true);

            if (_timerText == null)
            {
                _timerText = timerText != null ? timerText : CreateText(
                    "PrototypeTimerText",
                    canvas.transform,
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0f, -28f),
                    new Vector2(260f, 90f),
                    26,
                    TextAnchor.UpperCenter);
                if (timerText == null) LocalizedUiFont.Bind(_timerText);
                _displayedTimerCentiseconds = -1;
            }

            if (battleResult != null)
                battleResult.Hide();
            if (battleResult == null && _resultPanel == null)
            {
                _resultPanel = CreateResultPanel();
            }

            if (_traitConnectionEnabled && _progressionInfoButton == null)
            {
                _progressionInfoButton = CreateProgressionInfoButton();
            }

            if (_resultPanel != null) _resultPanel.SetActive(false);
        }

        public void ShowRunning(CombatRunController combat, MonsterSpawner spawner)
        {
            if (combat == null) return;
            experiencePresenter?.ShowRunning(combat);
            _observedCombat = combat;
            _activeRunId = combat.CurrentRunId;
            _acceptResult = combat.IsRunActive;
            _showingRun = true;
            _waitingForCollection = false;
            if (_timerText == null || _traitConnectionEnabled && _progressionInfoButton == null)
            {
                Initialize();
            }

            if (_timerText == null)
            {
                return;
            }

            gemstoneList?.ShowRunning(combat, spawner);
            if (timerText != null)
            {
                ShowRemainingTime(combat.RemainingSeconds, fever: combat.IsTraitFeverActive);
            }
            else RefreshPrototypeTimer(combat);
            _timerText.gameObject.SetActive(true);
            ShowRelicEffects(combat);

            if (_progressionInfoButton != null)
            {
                _progressionInfoButton.gameObject.SetActive(_traitConnectionEnabled);
            }

            if (_resultPanel != null)
            {
                _resultPanel.SetActive(false);
            }

        }

        private void RefreshPrototypeTimer(CombatRunController combat)
        {
            int displaySeconds = Mathf.CeilToInt(Mathf.Max(0f, combat.RemainingSeconds));
            _timerText.text = LocalizationCatalog.Format(
                "ui.combat.hud.time.kills",
                "남은 시간 {0}초\n처치 수 {1}",
                displaySeconds,
                combat.DefeatedCount);
            if (gemstoneList == null)
                _timerText.text += "\n" + LocalizationCatalog.Format(
                    "ui.combat.hud.garnet",
                    "가넷 +{0}",
                    CompactAmount.Format(combat.GarnetEarned));
        }

        public void ShowResult(RunResult result, IReadOnlyList<string> discoveries = null)
        {
            _observedCombat = null;
            if (battleResult != null && (!_acceptResult || result.RunId != _activeRunId)) return;
            experiencePresenter?.ShowResult(result);
            _acceptResult = false;
            _showingRun = false;
            HideRelicEffects();
            ShowRemainingTime(result.BossDefeated
                ? Mathf.Max(0f, HuntManager.BossFieldDurationSeconds - result.ElapsedSeconds) : 0f,
                result.EndReason == RunEndReason.TimeExpired);
            if ((battleResult == null && _resultPanel == null) || (_traitConnectionEnabled && _progressionInfoButton == null))
            {
                Initialize();
            }

            gemstoneList?.ShowResult(result);
            if (battleResult != null)
            {
                _waitingForCollection = false;
                if (_progressionInfoButton != null) _progressionInfoButton.gameObject.SetActive(false);
                battleResult.Show(result, discoveries);
                return;
            }
            _pendingResult = result;
            _waitingForCollection = gemstoneList != null && gemstoneList.IsFinishingCollection;
            if (_waitingForCollection) return;
            DisplayResult(result);
        }

        private void DisplayResult(RunResult result)
        {

            if (_timerText != null && timerText == null)
            {
                _timerText.gameObject.SetActive(false);
            }

            if (_resultPanel == null || _resultText == null)
            {
                return;
            }

            bool wasAborted = result.EndReason == RunEndReason.UserExit ||
                              result.EndReason == RunEndReason.StartFailed ||
                              result.EndReason == RunEndReason.NumericOverflow;
            string resultTitle = wasAborted
                ? LocalizationCatalog.Get("ui.result.aborted", "전투 중단")
                : LocalizationCatalog.Get("ui.result.complete", "전투 완료");

            StringBuilder rewardText = new StringBuilder();
            int displayedRewardCount = 0;
            if (result.Rewards != null)
            {
                for (int i = 0; i < result.Rewards.Count; i++)
                {
                    ResourceRewardSnapshot reward = result.Rewards[i];
                    if (reward.CurrencyId == "gem.garnet")
                    {
                        continue;
                    }

                    if (displayedRewardCount == 0)
                    {
                        rewardText.Append("\n").Append(
                            LocalizationCatalog.Get("ui.result.extra.rewards", "추가 보상 "));
                    }

                    if (displayedRewardCount > 0)
                    {
                        rewardText.Append(", ");
                    }

                    rewardText.Append(GetLocalizedCurrencyName(reward.CurrencyId))
                        .Append(" +")
                        .Append(reward.Amount);
                    displayedRewardCount++;
                }
            }

            _resultText.text =
                resultTitle + "\n\n" +
                LocalizationCatalog.Format(
                    "ui.result.duration",
                    "전투 시간 {0}초",
                    result.ElapsedSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)) + "\n" +
                LocalizationCatalog.Format(
                    "ui.result.defeated",
                    "처치 수 {0}",
                    CompactAmount.Format(result.DefeatedCount)) + "\n" +
                LocalizationCatalog.Format(
                    "ui.result.garnet",
                    "가넷 +{0}",
                    CompactAmount.Format(result.GarnetEarned)) + "\n" +
                LocalizationCatalog.Format(
                    "ui.result.damage",
                    "총 피해 {0}",
                    CompactAmount.Format(result.EffectiveDamage)) +
                rewardText;
            _resultPanel.SetActive(true);

            if (_progressionInfoButton != null)
            {
                _progressionInfoButton.gameObject.SetActive(_traitConnectionEnabled);
            }
        }

        private static string GetLocalizedCurrencyName(string currencyId)
        {
            return currencyId switch
            {
                "gem.garnet" => LocalizationCatalog.Get("ui.gem.garnet", "가넷"),
                "gem.topaz" => LocalizationCatalog.Get("ui.gem.topaz", "토파즈"),
                "gem.amethyst" => LocalizationCatalog.Get("ui.gem.amethyst", "자수정"),
                "gem.sapphire" => LocalizationCatalog.Get("ui.gem.sapphire", "사파이어"),
                "gem.diamond" => LocalizationCatalog.Get("ui.gem.diamond", "다이아몬드"),
                "gem.dragon" => LocalizationCatalog.Get("ui.gem.dragon", "드래곤 젬"),
                _ => LocalizationCatalog.Get("ui.gem.generic", "젬스톤")
            };
        }

        /// <summary>
        /// Opens the same key/value progression summary used by the trait
        /// screen. Keeping this entry point in the field HUD lets normal and
        /// boss combat inspect the applied build without leaving the run.
        /// </summary>
        public void ShowProgressionInfo()
        {
            if (!_traitConnectionEnabled) return;
            if (progressionController == null)
            {
                progressionController = FindFirstObjectByType<TraitScreenController>(
                    FindObjectsInactive.Include);
            }

            if (progressionController == null)
            {
                Debug.LogWarning(
                    "PrototypeRunHud could not find the progression controller.",
                    this);
                return;
            }

            progressionController.ShowSummaryPopup();
        }

        public void RefreshAfterTestExperienceChange() => experiencePresenter?.RefreshAfterTestExperienceChange();

        /// <summary>
        /// Clears both the running timer and the result panel for a new test.
        /// </summary>
        public void Reset()
        {
            experiencePresenter?.ResetDisplay();
            _showingRun = false;
            _acceptResult = false;
            _activeRunId = default;
            _waitingForCollection = false;
            HideRelicEffects();
            battleResult?.Hide();
            gemstoneList?.Clear();
            ShowRemainingTime(0f, false);
            if (_timerText != null && timerText == null)
            {
                _timerText.text = string.Empty;
                _timerText.gameObject.SetActive(false);
            }

            if (_resultPanel != null)
            {
                _resultPanel.SetActive(false);
            }

            if (_progressionInfoButton != null)
            {
                _progressionInfoButton.gameObject.SetActive(false);
            }
        }

        private void ShowRelicEffects(CombatRunController combat)
        {
            HideRelicEffects();
            if (combat.IsBossRun || progressionController == null) return;

            _bagEffectPoints = 0;
            foreach (RelicCombatSnapshot relic in combat.RelicSnapshots)
                if (relic.Owned && relic.RelicId == RelicInformation.AdventurersBagId)
                    _bagEffectPoints = Mathf.FloorToInt(relic.EffectValue);
            bool hasBag = _bagEffectPoints > 0 && progressionController.TryGetRelicIcon(
                RelicInformation.AdventurersBagId, out _);
            bool hasDice = combat.RolledLuckyDiceEffect != LuckyDiceEffect.None && progressionController.TryGetRelicIcon(
                RelicInformation.LuckyDiceId, out _);
            if (!hasBag && !hasDice) return;

            if (_relicEffects == null) CreateRelicEffects();
            SetRelicEffectIcon(_bagEffectIcon, RelicInformation.AdventurersBagId, hasBag, hasDice ? 24f : 0f);
            SetRelicEffectIcon(_diceEffectIcon, RelicInformation.LuckyDiceId, hasDice, hasBag ? -24f : 0f);
            _relicEffects.gameObject.SetActive(true);
        }

        private void CreateRelicEffects()
        {
            var row = new GameObject("RunRelicEffects", typeof(RectTransform));
            _relicEffects = row.GetComponent<RectTransform>();
            _relicEffects.SetParent(_timerText.rectTransform, false);
            _relicEffects.anchorMin = _relicEffects.anchorMax = new Vector2(0.5f, 0f);
            _relicEffects.pivot = new Vector2(0.5f, 1f);
            _relicEffects.anchoredPosition = new Vector2(0f, -8f);
            _relicEffects.sizeDelta = new Vector2(100f, 44f);

            _bagEffectIcon = CreateRelicEffectIcon("AdventurersBag", true);
            _diceEffectIcon = CreateRelicEffectIcon("LuckyDice", false);

            var panel = new GameObject("RelicEffectTooltip", typeof(RectTransform), typeof(Image));
            var rect = panel.GetComponent<RectTransform>();
            rect.SetParent(_relicEffects, false);
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(0f, -8f);
            rect.sizeDelta = new Vector2(344f, 62f);
            var background = panel.GetComponent<Image>();
            background.color = new Color(0.085f, 0.08f, 0.12f, 0.97f);
            background.raycastTarget = false;
            _relicEffectTooltip = CreateText("Effect", rect, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20f, -12f), 20, TextAnchor.MiddleCenter);
            LocalizedUiFont.Bind(_relicEffectTooltip);
            _relicEffectTooltip.enableAutoSizing = true;
            _relicEffectTooltip.fontSizeMin = 15f;
            _relicEffectTooltip.fontSizeMax = 20f;
            _relicEffectTooltip.overflowMode = TextOverflowModes.Truncate;
            panel.SetActive(false);
        }

        private Image CreateRelicEffectIcon(string name, bool isBag)
        {
            var icon = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(EventTrigger),
                typeof(CursorAttackPassthrough));
            var image = icon.GetComponent<Image>();
            image.rectTransform.SetParent(_relicEffects, false);
            image.rectTransform.sizeDelta = new Vector2(40f, 40f);
            image.preserveAspect = true;
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => ShowRelicEffectTooltip(isBag));
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => HideRelicEffectTooltip());
            icon.GetComponent<EventTrigger>().triggers.Add(enter);
            icon.GetComponent<EventTrigger>().triggers.Add(exit);
            return image;
        }

        private void SetRelicEffectIcon(Image image, string id, bool visible, float x)
        {
            image.gameObject.SetActive(visible);
            image.rectTransform.anchoredPosition = new Vector2(x, 0f);
            image.sprite = visible && progressionController.TryGetRelicIcon(id, out Sprite icon) ? icon : null;
        }

        private void ShowRelicEffectTooltip(bool isBag)
        {
            if (_observedCombat == null || _relicEffectTooltip == null) return;
            _hoveringBag = isBag;
            _shownBagLevel = 0;
            if (isBag) RefreshBagTooltip();
            else
            {
                var modifiers = _observedCombat.RelicModifiers;
                _relicEffectTooltip.text = _observedCombat.RolledLuckyDiceEffect switch
                {
                    LuckyDiceEffect.Experience => LocalizationCatalog.Format("ui.combat.relic.dice.experience",
                        "이번 전투 경험치 +{0}%", modifiers.DiceExperiencePercent),
                    LuckyDiceEffect.MonsterHealth => LocalizationCatalog.Format("ui.combat.relic.dice.health",
                        "이번 전투 몬스터 체력 −{0}%", modifiers.DiceMonsterHealthReductionPercent),
                    _ => string.Empty
                };
            }
            _relicEffectTooltip.transform.parent.gameObject.SetActive(true);
        }

        private void RefreshBagTooltip()
        {
            long before = progressionController.ExperiencePoints;
            long earned = _observedCombat.ExperienceEarned;
            int startLevel = ProgressionLevelCurve.GetLevel(before);
            int projected = ProgressionLevelCurve.GetLevel(earned > long.MaxValue - before ? long.MaxValue : before + earned);
            if (projected == _shownBagLevel) return;
            _shownBagLevel = projected;
            int points = (projected / 5 - startLevel / 5) * _bagEffectPoints;
            _relicEffectTooltip.text = points > 0
                ? LocalizationCatalog.Format("ui.combat.relic.bag.earned", "이번 전투 정산 시 특성 포인트 +{0}", points)
                : startLevel >= ProgressionLevelCurve.MaximumLevel
                    ? LocalizationCatalog.Get("ui.combat.relic.bag.max", "최고 레벨에 도달했습니다")
                    : LocalizationCatalog.Format("ui.combat.relic.bag.next", "레벨 {0} 달성 시 특성 포인트 +{1}",
                        (startLevel / 5 + 1) * 5, _bagEffectPoints);
        }

        private void HideRelicEffectTooltip()
        {
            _hoveringBag = false;
            if (_relicEffectTooltip != null) _relicEffectTooltip.transform.parent.gameObject.SetActive(false);
        }

        private void HideRelicEffects()
        {
            HideRelicEffectTooltip();
            if (_relicEffects != null) _relicEffects.gameObject.SetActive(false);
        }

        private void ShowRemainingTime(float seconds, bool showWarning = true, bool fever = false)
        {
            if (timerText == null) return;
            if (!_hasTimerNormalColor)
            {
                _timerNormalColor = timerText.color;
                _timerNormalScale = timerText.transform.localScale;
                _hasTimerNormalColor = true;
            }
            Color color = !showWarning || seconds > 3f ? (fever ? timerFeverColor : _timerNormalColor) :
                seconds > 1f ? timerApproachingColor : timerWarningColor;
            if (timerText.color != color) timerText.color = color;
            float pulse = 0f;
            if (showWarning && seconds > 0f && seconds <= 3f)
            {
                float sinceSecond = Mathf.Ceil(seconds) - seconds;
                pulse = Mathf.Sin(Mathf.Clamp01(sinceSecond / 0.2f) * Mathf.PI) * 0.1f;
            }
            Vector3 scale = _timerNormalScale * (1f + pulse);
            if (timerText.transform.localScale != scale) timerText.transform.localScale = scale;

            // Round up so the display reaches zero only when combat time expires.
            int centiseconds = Mathf.CeilToInt(Mathf.Max(0f, seconds) * 100f);
            if (_displayedTimerCentiseconds == centiseconds) return;
            _displayedTimerCentiseconds = centiseconds;
            timerText.SetText("{0:00}:{1:00}", centiseconds / 100, centiseconds % 100);
        }

        private Button CreateProgressionInfoButton()
        {
            GameObject buttonObject = new GameObject(
                "ProgressionInfoButton",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(canvas.transform, false);

            RectTransform rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-28f, -28f);
            rect.sizeDelta = new Vector2(190f, 52f);

            Image image = buttonObject.GetComponent<Image>();
            image.color = new Color(0.10f, 0.32f, 0.48f, 0.96f);
            image.raycastTarget = true;

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = image.color;
            colors.highlightedColor = new Color(0.18f, 0.46f, 0.64f, 0.98f);
            colors.pressedColor = new Color(0.07f, 0.23f, 0.36f, 0.98f);
            colors.disabledColor = new Color(0.10f, 0.16f, 0.26f, 0.68f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.onClick.AddListener(ShowProgressionInfo);

            var label = CreateText(
                "Label",
                buttonObject.transform,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-16f, -8f),
                18,
                TextAnchor.MiddleCenter);
            LocalizedUiFont.Bind(label);
            LocalizedTmpLabel.Attach(label, "ui.info.all", "전체 정보");
            return button;
        }

        private GameObject CreateResultPanel()
        {
            GameObject panelObject = new GameObject(
                "PrototypeResultPanel",
                typeof(RectTransform),
                typeof(Image));
            panelObject.transform.SetParent(canvas.transform, false);

            RectTransform panelRect = panelObject.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = new Vector2(560f, 320f);

            Image image = panelObject.GetComponent<Image>();
            image.color = new Color(0.06f, 0.08f, 0.12f, 0.94f);
            image.raycastTarget = true;

            Canvas foreground = panelObject.AddComponent<Canvas>();
            foreground.overrideSorting = true;
            foreground.sortingLayerID = canvas.sortingLayerID;
            foreground.sortingOrder = canvas.sortingOrder + 20;
            panelObject.AddComponent<GraphicRaycaster>();

            _resultText = CreateText(
                "ResultText",
                panelObject.transform,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-48f, -48f),
                28,
                TextAnchor.MiddleCenter);

            LocalizedUiFont.Bind(_resultText);
            return panelObject;
        }

        private TextMeshProUGUI CreateText(
            string objectName,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            int fontSize,
            TextAnchor alignment)
        {
            GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);

            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;

            TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
            text.font = _runtimeFont;
            text.fontSize = fontSize;
            text.color = Color.white;
            text.alignment = LocalizedTypography.Alignment(alignment);

            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }
}
