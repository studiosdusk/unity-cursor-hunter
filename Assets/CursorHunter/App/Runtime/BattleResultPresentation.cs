using CursorHunter.Audio;
using System;
using System.Collections.Generic;
using System.Globalization;
using CursorHunter.Contracts;
using CursorHunter.Data;
using CursorHunter.Progression;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CursorHunter.App
{
    /// <summary>Presentation only. RunResult is the authoritative reward snapshot; App owns saving it.</summary>
    [DisallowMultipleComponent]
    public sealed class BattleResultPresentation : MonoBehaviour
    {
        [Serializable]
        private sealed class RewardRow
        {
            public string currencyId;
            public CanvasGroup group;
            public RectTransform icon;
            public TMP_Text name;
            public TMP_Text amount;
            [NonSerialized] public long earned;
            [NonSerialized] public long displayed = -1;
        }

        [Header("Authored Main scene objects")]
        [SerializeField] private GameObject overlay;
        [SerializeField] private RectTransform layout;
        [SerializeField] private CanvasGroup backdrop;
        [SerializeField] private GameObject timeOutPanel;
        [SerializeField] private RectTransform timeOutPopup;
        [SerializeField] private CanvasGroup timeOutGroup;
        [SerializeField] private TMP_Text timeOutTitle;
        [SerializeField] private CanvasGroup resultUI;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_FontAsset relicDiscoveryFont;
        [SerializeField] private TMP_Text subtitle;
        [SerializeField] private TMP_Text rewardHeading;
        [SerializeField] private Sprite bossPointIcon;
        private const string BossPoint = "boss.point";
        [SerializeField] private TMP_Text hint;
        [SerializeField] private TMP_Text emptyRewards;
        [SerializeField] private RectTransform rewardRows;
        [SerializeField] private RewardRow[] rewards = Array.Empty<RewardRow>();
        [SerializeField] private RectTransform experienceIcon;
        [SerializeField] private TMP_Text experienceLabel;
        [SerializeField] private TMP_Text experienceAmount;
        [SerializeField] private CanvasGroup actions;
        [SerializeField] private Button upgradeButton;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button skipButton;
        [SerializeField] private Button resultSkipButton;
        [SerializeField] private HuntManager huntManager;
        [SerializeField] private AppUiRootController uiRoot;
        [SerializeField] private CombatGemstoneList collection;
        [SerializeField] private TraitScreenController progression;

        [Header("Timing (unscaled seconds)")]
        [SerializeField, Min(0.05f)] private float popupSeconds = 0.15f;
        [SerializeField, Min(0f)] private float holdSeconds = 0.65f;
        [SerializeField, Min(0.05f)] private float dismissSeconds = 0.05f;
        [SerializeField, Min(0.05f)] private float resultPopupSeconds = 0.24f;
        [SerializeField, Min(0.05f)] private float countSeconds = 0.3f;
        [SerializeField, Min(0.05f)] private float buttonPopupSeconds = 0.22f;
        [SerializeField] private bool reduceMotion;
        [SerializeField, Range(0f, 1f)] private float countTickVolume = 0.14f;

        public bool IsVisible => overlay != null && overlay.activeSelf;
        public bool IsReady => _phase == Phase.Ready;
        private bool IsBossPresentationRunning =>
            collection != null && collection.IsFinishingCollection || huntManager != null && huntManager.IsBossDeathPlaying;
        private enum Phase { Hidden, BossLoot, TimeOut, Dismiss, Rewards, RelicDiscovery, Buttons, Ready }
        private Phase _phase;
        private float _clock;
        private RunId _runId;
        private bool _navigating;
        private int _visibleRewardCount;
        private long _displayedExperience = -1;
        private Sequence _buttonSequence;
        private DiscoveryCelebration _relicDiscoveryOverlay;
        private int _countTickToken;
        private RunResult _currentResult;
        private IReadOnlyList<string> _discoveries;
        private bool _hasCurrentResult;
        private bool _navigationFailed;
        private GameObject _diceBadge;
        private TMP_Text _diceBadgeText;
        private Sequence _diceFeedbackSequence;
        private bool _diceFeedbackPlayed;

        private void Awake()
        {
            if (bossPointIcon != null && rewards.Length > 0)
            {
                // The medal follows the same layout, localization and counting animation as gems.
                var template = rewards[0];
                var group = Instantiate(template.group, rewardRows, false);
                group.name = "Reward_boss_point";
                var icon = (RectTransform)group.transform.GetChild(template.icon.GetSiblingIndex());
                icon.GetComponent<Image>().sprite = bossPointIcon;
                Array.Resize(ref rewards, rewards.Length + 1);
                rewards[rewards.Length - 1] = new RewardRow
                {
                    currencyId = BossPoint, group = group, icon = icon,
                    name = group.transform.GetChild(template.name.transform.GetSiblingIndex()).GetComponent<TMP_Text>(),
                    amount = group.transform.GetChild(template.amount.transform.GetSiblingIndex()).GetComponent<TMP_Text>()
                };
                rewards[rewards.Length - 1].amount.color = new Color32(255, 202, 74, 255);
            }
            upgradeButton.onClick.AddListener(OpenUpgrades);
            retryButton.onClick.AddListener(Retry);
            skipButton.onClick.AddListener(CompleteReveal);
            resultSkipButton.onClick.AddListener(CompleteReveal);
            // Full-panel skip targets are not visible buttons and should not sound on entry.
            UiButtonAudioFeedback.Attach(skipButton)?.SetHoverEnabled(false);
            UiButtonAudioFeedback.Attach(resultSkipButton)?.SetHoverEnabled(false);
            if (progression == null)
                progression = FindFirstObjectByType<TraitScreenController>(FindObjectsInactive.Include);
            Hide();
        }

        private void OnEnable()
        {
            if (uiRoot != null) uiRoot.ScreenChanged += OnScreenChanged;
            LocalizationCatalog.Changed += RefreshLocalizedPresentation;
        }

        private void OnDisable()
        {
            if (uiRoot != null) uiRoot.ScreenChanged -= OnScreenChanged;
            LocalizationCatalog.Changed -= RefreshLocalizedPresentation;
            Hide();
        }

        private void OnDestroy()
        {
            StopCountTickAudio();
            if (upgradeButton != null) upgradeButton.onClick.RemoveListener(OpenUpgrades);
            if (retryButton != null) retryButton.onClick.RemoveListener(Retry);
            if (skipButton != null) skipButton.onClick.RemoveListener(CompleteReveal);
            if (resultSkipButton != null) resultSkipButton.onClick.RemoveListener(CompleteReveal);
        }

        private void OnScreenChanged(UiScreenId previous, UiScreenId current)
        {
            if (current == UiScreenId.Settings)
            {
                _buttonSequence?.Pause();
                _diceFeedbackSequence?.Pause();
            }
            else if (current != UiScreenId.Combat) Hide();
            else if (previous == UiScreenId.Settings)
            {
                _buttonSequence?.Play();
                _diceFeedbackSequence?.Play();
            }
        }

        public void Show(RunResult result, IReadOnlyList<string> discoveries = null)
        {
            if (!result.RunId.IsValid || result.RunId == _runId) return;
            Hide();
            _runId = result.RunId;
            _currentResult = result;
            _discoveries = discoveries ?? result.RelicAwards;
            _hasCurrentResult = true;
            _phase = Phase.TimeOut;
            overlay.SetActive(true);
            timeOutPanel.SetActive(true);
            hint.gameObject.SetActive(true);
            ApplyLocalizedPresentation(result);
            _visibleRewardCount = 0;
            foreach (RewardRow row in rewards)
            {
                row.earned = GetEarned(result, row.currencyId);
                bool earned = row.earned > 0;
                row.group.gameObject.SetActive(earned);
                if (earned) _visibleRewardCount++;
                row.displayed = -1;
                row.group.alpha = 1f;
                row.group.transform.localScale = Vector3.one;
                row.icon.localScale = Vector3.one;
                SetAmount(row, 0L);
            }
            emptyRewards.gameObject.SetActive(_visibleRewardCount == 0);
            _displayedExperience = -1;
            SetExperienceAmount(0L);
            ResizeResult();
            FitLayout();
            RenderTimeOut(0f);
            if (result.BossDefeated && IsBossPresentationRunning)
            {
                _phase = Phase.BossLoot;
                overlay.SetActive(false); // Keep both the death animation and the loot burst visible.
            }
        }

        public void Hide()
        {
            StopCountTickAudio();
            SoundEffects.StopOwner(this);
            _diceFeedbackSequence?.Kill(false);
            _diceFeedbackSequence = null;
            _diceFeedbackPlayed = false;
            if (_diceBadge != null) _diceBadge.SetActive(false);
            if (experienceIcon != null) experienceIcon.localScale = Vector3.one;
            if (experienceAmount != null) experienceAmount.transform.localScale = Vector3.one;
            _phase = Phase.Hidden;
            _buttonSequence?.Kill(false);
            _buttonSequence = null;
            ClearRelicDiscovery();
            _clock = 0f;
            _runId = default;
            _hasCurrentResult = false;
            _discoveries = null;
            _navigating = false;
            _navigationFailed = false;
            if (overlay != null) overlay.SetActive(false);
            if (timeOutPanel != null) timeOutPanel.SetActive(false);
            if (resultUI != null)
            {
                resultUI.gameObject.SetActive(false);
                resultUI.alpha = 1f;
                resultUI.transform.localScale = Vector3.one;
            }
            if (timeOutPopup != null) timeOutPopup.localScale = Vector3.one;
            if (actions != null) { actions.alpha = 0f; actions.interactable = false; }
            if (upgradeButton != null) upgradeButton.transform.localScale = Vector3.zero;
            if (retryButton != null) retryButton.transform.localScale = Vector3.zero;
            if (backdrop != null) backdrop.alpha = 0f;
        }

        private void RefreshLocalizedPresentation()
        {
            if (!_hasCurrentResult || !IsVisible) return;
            ApplyLocalizedPresentation(_currentResult);
        }

        private void ApplyLocalizedPresentation(RunResult result)
        {
            bool boss = result.Mode == RunMode.Boss;
            bool retired = result.EndReason == RunEndReason.UserExit;
            SetLocalizedText(
                timeOutTitle,
                retired ? "ui.result.retired" : boss
                    ? result.BossDefeated ? "ui.result.boss.clear" : "ui.result.boss.failed"
                    : result.EndReason == RunEndReason.TimeExpired
                    ? "ui.result.timeout"
                    : "ui.result.hunt.over",
                retired ? "중도 포기" : boss
                    ? result.BossDefeated ? "BOSS CLEAR!" : "BOSS FAILED"
                    : result.EndReason == RunEndReason.TimeExpired ? "시간 종료" : "사냥 종료");
            if (retired && boss)
                SetLocalizedFormat(title, "ui.result.boss.retired.title", "보스 {0}단계 · 중도 포기", result.BossStage);
            else if (boss)
                SetLocalizedFormat(title,
                    result.BossDefeated ? "ui.result.boss.clear.title" : "ui.result.boss.failed.title",
                    result.BossDefeated ? "보스 {0}단계 · 토벌 성공" : "보스 {0}단계 · 토벌 실패",
                    result.BossStage);
            else
                SetLocalizedText(
                    title,
                    retired ? "ui.result.retired.title" : "ui.result.title",
                    retired ? "사냥 중도 포기" : "전투 종료");
            bool showSubtitle = _navigationFailed ||
                (result.SettlementPolicy == RunSettlementPolicy.Discard && !(boss && retired));
            subtitle.gameObject.SetActive(showSubtitle);
            if (!showSubtitle)
                subtitle.text = string.Empty;
            else if (_navigationFailed)
                SetLocalizedText(subtitle, "ui.result.action.retry.failed", "진행을 완료하지 못했습니다. 다시 눌러 재시도하세요.");
            else if (boss && !result.BossDefeated)
                SetLocalizedText(subtitle, "ui.result.boss.failed.subtitle", "시간 안에 토벌하지 못했습니다. 강화 후 다시 도전하세요.");
            else
                SetLocalizedText(subtitle, "ui.result.test.no.reward", "테스트 전투 · 보상 미지급");

            TMP_Text upgradeLabel = upgradeButton.GetComponentInChildren<TMP_Text>(true);
            if (upgradeLabel != null)
            {
                bool connected = huntManager != null && huntManager.IsTraitScreenConnectedToCombat;
                SetLocalizedText(
                    upgradeLabel,
                    connected ? "ui.result.action.upgrade" : "ui.result.action.lobby",
                    connected ? "강화하기" : "로비로");
            }
            TMP_Text retryLabel = retryButton.GetComponentInChildren<TMP_Text>(true);
            string retryFallback = boss && result.BossDefeated
                ? result.BossStage < 20 ? "다음 단계 도전" : "일반 전투"
                : retired && boss ? "같은 단계 재도전" : "다시 도전";
            SetLocalizedText(
                retryLabel,
                boss && result.BossDefeated
                    ? result.BossStage < 20 ? "ui.result.action.boss.next" : "ui.result.action.boss.field"
                    : retired && boss ? "ui.result.action.boss.retry" : "ui.result.action.retry",
                retryFallback);
            // The skip buttons cover the backdrop/result panel, not dedicated labels.
            // Binding their first child text would overwrite the result title.
            SetLocalizedText(rewardHeading, "ui.result.rewards.heading", "획득 보상");
            SetLocalizedText(experienceLabel, "ui.result.experience", "획득 경험치");
            foreach (RewardRow row in rewards)
            {
                if (row.name == null) continue;
                SetLocalizedText(row.name, "ui.result." + row.currencyId, GemFallback(row.currencyId));
            }
            SetLocalizedText(hint, "ui.result.hint", "클릭하면 보상을 바로 볼 수 있어요.");
            SetLocalizedText(emptyRewards, "ui.result.empty.gems", "획득한 젬스톤이 없습니다.");
        }

        private static void SetLocalizedText(TMP_Text label, string key, string fallback)
        {
            if (label == null) return;
            label.GetComponent<LocalizedTmpLabel>()?.Unbind();
            ResultUiLocalizedLabel localized = label.GetComponent<ResultUiLocalizedLabel>();
            if (localized == null) localized = label.gameObject.AddComponent<ResultUiLocalizedLabel>();
            localized.Bind(key, fallback);
        }

        private static void SetLocalizedFormat(
            TMP_Text label,
            string key,
            string fallbackFormat,
            params object[] arguments)
        {
            if (label == null) return;
            label.GetComponent<LocalizedTmpLabel>()?.Unbind();
            ResultUiLocalizedLabel localized = label.GetComponent<ResultUiLocalizedLabel>();
            if (localized == null) localized = label.gameObject.AddComponent<ResultUiLocalizedLabel>();
            localized.Bind(key, fallbackFormat, arguments);
        }

        private static string GemFallback(string currencyId) => currencyId switch
        {
            BossPoint => "보스 포인트",
            "gem.garnet" => "가넷",
            "gem.topaz" => "토파즈",
            "gem.amethyst" => "자수정",
            "gem.sapphire" => "사파이어",
            "gem.diamond" => "다이아몬드",
            "gem.dragon" => "드래곤 젬",
            _ => currencyId
        };

        private void Update()
        {
            if (_phase == Phase.Hidden || (uiRoot != null && uiRoot.CurrentScreen == UiScreenId.Settings)) return;
            FitLayout();
            if (_phase == Phase.Ready || _phase == Phase.Buttons || _phase == Phase.RelicDiscovery) return;
            _clock += Time.unscaledDeltaTime;
            switch (_phase)
            {
                case Phase.BossLoot:
                    if (!IsBossPresentationRunning)
                    {
                        overlay.SetActive(true);
                        Next(Phase.TimeOut);
                        RenderTimeOut(0f);
                    }
                    break;
                case Phase.TimeOut:
                    RenderTimeOut(_clock / Mathf.Max(0.05f, popupSeconds));
                    if (_clock >= popupSeconds + holdSeconds &&
                        (collection == null || !collection.IsFinishingCollection))
                        Next(Phase.Dismiss);
                    break;
                case Phase.Dismiss:
                    float exit = Mathf.Clamp01(_clock / Mathf.Max(0.05f, dismissSeconds));
                    timeOutGroup.alpha = 1f - exit;
                    timeOutPopup.localScale = Vector3.one;
                    if (exit >= 1f)
                    {
                        timeOutPanel.SetActive(false);
                        resultUI.gameObject.SetActive(true);
                        LayoutRebuilder.ForceRebuildLayoutImmediate(rewardRows);
                        Next(Phase.Rewards);
                        RenderRewards(0f);
                        if (HasRelicDiscovery()) BeginRelicDiscovery();
                    }
                    break;
                case Phase.Rewards:
                    RenderRewards(_clock);
                    if (_clock >= RevealDuration) CompleteReveal();
                    break;
            }
        }

        private bool HasCountableReward => _visibleRewardCount > 0 || _currentResult.ExperienceEarned > 0L;
        private float RevealDuration => reduceMotion ? 0f :
            Mathf.Max(Mathf.Max(0.05f, resultPopupSeconds), HasCountableReward ? countSeconds : 0f);
        private void Next(Phase phase) { _phase = phase; _clock = 0f; }

        private void RenderTimeOut(float progress)
        {
            float t = Mathf.Clamp01(progress);
            // Keep the full-screen skip target without darkening the battlefield.
            backdrop.alpha = 0f;
            timeOutGroup.alpha = 1f;
            // A single continuous expansion; the previous 82%/100% step looked like two pops.
            float scale = reduceMotion ? 1f : Mathf.Lerp(0.82f, 1f, 1f - Mathf.Pow(1f - t, 3f));
            timeOutPopup.localScale = Vector3.one * scale;
        }

        private void RenderRewards(float elapsed)
        {
            resultUI.alpha = 1f;
            float popupProgress = reduceMotion ? 1f : Mathf.Clamp01(elapsed / Mathf.Max(0.05f, resultPopupSeconds));
            float popupEase = 1f - Mathf.Pow(1f - popupProgress, 3f);
            resultUI.transform.localScale = Vector3.one * Mathf.Lerp(0.82f, 1f, popupEase);
            float progress = reduceMotion ? 1f : Mathf.Clamp01(elapsed / Mathf.Max(0.05f, countSeconds));
            float easedProgress = progress * progress * (3f - 2f * progress);
            if (HasCountableReward && progress < 1f && countTickVolume > 0f)
                StartCountTickAudio();
            else
                StopCountTickAudio();
            foreach (RewardRow row in rewards)
            {
                if (row.earned <= 0) continue;
                SetAmount(row, InterpolateAmount(row.earned, easedProgress));
            }
            SetExperienceAmount(InterpolateAmount(_currentResult.ExperienceEarned, easedProgress));
        }

        private void StartCountTickAudio()
        {
            if (!SoundEffects.IsPlaying(_countTickToken))
                _countTickToken = SoundEffects.Play(SoundCue.RewardCount, countTickVolume, owner: this, loop: true);
        }

        private void StopCountTickAudio()
        {
            SoundEffects.Stop(_countTickToken);
            _countTickToken = 0;
        }

        public void CompleteReveal()
        {
            // The timeout must remain a distinct beat; clicks never bypass it or navigate.
            if (_phase != Phase.Rewards) return;
            RenderRewards(RevealDuration);
            ShowLuckyDiceFeedback();
            if (_relicDiscoveryOverlay != null)
            {
                // The result continues revealing behind the modal, but its actions
                // must remain locked until the player confirms the discovery.
                _phase = Phase.RelicDiscovery;
                return;
            }
            RevealResultActions();
        }

        private bool HasRelicDiscovery() => _currentResult.SettlementPolicy == RunSettlementPolicy.Eligible &&
            _discoveries != null && _discoveries.Count > 0;

        private void BeginRelicDiscovery()
        {
            if (_phase != Phase.Rewards || !HasRelicDiscovery() || _relicDiscoveryOverlay != null) return;
            CreateRelicDiscoveryOverlay();
            if (_relicDiscoveryOverlay != null)
            {
                hint.gameObject.SetActive(false);
                SoundEffects.Play(SoundCue.RelicReveal, 0.34f, owner: this);
            }
        }

        private void DismissRelicDiscovery()
        {
            if (_relicDiscoveryOverlay == null ||
                (_phase != Phase.Rewards && _phase != Phase.RelicDiscovery)) return;
            ClearRelicDiscovery();
            if (_phase == Phase.Rewards) RenderRewards(RevealDuration);
            ShowLuckyDiceFeedback();
            RevealResultActions();
        }

        private void ShowLuckyDiceFeedback()
        {
            if (_diceFeedbackPlayed || !_currentResult.LuckyDiceSucceeded ||
                _currentResult.SettlementPolicy != RunSettlementPolicy.Eligible || experienceIcon == null || experienceAmount == null) return;
            _diceFeedbackPlayed = true;
            if (_diceBadge == null)
            {
                _diceBadge = new GameObject("LuckyDiceSuccess", typeof(RectTransform));
                var badgeRect = (RectTransform)_diceBadge.transform;
                badgeRect.SetParent(experienceIcon.parent, false);
                badgeRect.anchorMin = badgeRect.anchorMax = new Vector2(.5f, .5f);
                badgeRect.sizeDelta = new Vector2(210f, 64f);
                var iconObject = new GameObject("Dice", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var iconRect = (RectTransform)iconObject.transform;
                iconRect.SetParent(badgeRect, false);
                iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, .5f);
                iconRect.anchoredPosition = new Vector2(28f, 0f);
                iconRect.sizeDelta = Vector2.one * 48f;
                var icon = iconObject.GetComponent<Image>();
                var card = Resources.Load<TraitCardDefinition>("TraitCardDefinitions/trait_card.lucky_settlement");
                icon.sprite = card != null && card.presentation != null ? card.presentation.icon : null;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                var labelObject = new GameObject("DiceResult", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                var labelRect = (RectTransform)labelObject.transform;
                labelRect.SetParent(badgeRect, false);
                labelRect.anchorMin = Vector2.zero; labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = new Vector2(56f, 0f); labelRect.offsetMax = Vector2.zero;
                _diceBadgeText = labelObject.GetComponent<TMP_Text>();
                _diceBadgeText.font = experienceAmount.font;
                _diceBadgeText.fontSize = 38f;
                _diceBadgeText.alignment = TextAlignmentOptions.MidlineLeft;
                _diceBadgeText.color = new Color(1f, .83f, .3f);
                _diceBadgeText.raycastTarget = false;
            }
            _diceBadgeText.text = _currentResult.LuckyDiceRoll.ToString(CultureInfo.InvariantCulture) +
                "!  ×" + _currentResult.LuckyDiceMultiplier.ToString("0.##", CultureInfo.InvariantCulture);
            _diceBadge.SetActive(true);
            _diceBadge.transform.SetAsLastSibling();
            if (reduceMotion) { _diceBadge.transform.localScale = Vector3.one; return; }
            _diceBadge.transform.localScale = Vector3.zero;
            _diceFeedbackSequence = DOTween.Sequence().SetUpdate(true);
            _diceFeedbackSequence.Append(_diceBadge.transform.DOScale(1f, .3f).SetEase(Ease.OutBack));
            _diceFeedbackSequence.Join(experienceIcon.DOPunchScale(Vector3.one * .22f, .36f, 5, .6f));
            _diceFeedbackSequence.Join(experienceAmount.transform.DOPunchScale(Vector3.one * .18f, .36f, 5, .6f));
        }

        private void ClearRelicDiscovery()
        {
            _relicDiscoveryOverlay?.Close();
            _relicDiscoveryOverlay = null;
        }

        private void RevealResultActions()
        {
            Next(Phase.Buttons);
            actions.alpha = 1f;
            hint.gameObject.SetActive(false);
            if (reduceMotion)
            {
                upgradeButton.transform.localScale = Vector3.one;
                retryButton.transform.localScale = Vector3.one;
                FinishButtonReveal();
                return;
            }

            // Append keeps the retry button hidden until the upgrade popup has fully settled.
            float seconds = Mathf.Max(0.05f, buttonPopupSeconds);
            _buttonSequence = DOTween.Sequence().SetUpdate(true)
                .Append(upgradeButton.transform.DOScale(Vector3.one, seconds).SetEase(Ease.OutBack, 0.8f))
                .Append(retryButton.transform.DOScale(Vector3.one, seconds).SetEase(Ease.OutBack, 0.8f))
                .OnComplete(FinishButtonReveal);
        }

        private void CreateRelicDiscoveryOverlay()
        {
            if (overlay == null || _relicDiscoveryOverlay != null) return;
            RectTransform parent = overlay.transform as RectTransform;
            if (parent == null) return;

            var font = relicDiscoveryFont != null ? relicDiscoveryFont : title?.font;
            _relicDiscoveryOverlay = new DiscoveryCelebration(parent, "RelicDiscovery", progression, font, reduceMotion);
            var panel = _relicDiscoveryOverlay.Panel;
            float panelWidth = panel.sizeDelta.x;
            float panelHeight = panel.sizeDelta.y;
            float viewportHeight = panelHeight * .66f;
            RectTransform viewport = DiscoveryCelebration.Place("RelicAwardViewport", panel,
                Vector2.up * (panelHeight * .04f), new Vector2(0f, viewportHeight));
            viewport.anchorMin = new Vector2(.05f, .5f);
            viewport.anchorMax = new Vector2(.95f, .5f);
            Image viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0.01f);
            viewportImage.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();

            RectTransform content = DiscoveryCelebration.Place("RelicAwardContent", viewport, Vector2.zero, Vector2.zero);
            HorizontalLayoutGroup row = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 18f;
            row.padding = new RectOffset(12, 12, 8, 8);
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = false;
            row.childControlHeight = false;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            ContentSizeFitter contentSizer = content.gameObject.AddComponent<ContentSizeFitter>();
            contentSizer.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            contentSizer.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroller = viewport.gameObject.AddComponent<ScrollRect>();
            scroller.viewport = viewport;
            scroller.content = content;
            scroller.horizontal = true;
            scroller.vertical = false;
            scroller.movementType = ScrollRect.MovementType.Clamped;
            scroller.scrollSensitivity = 34f;

            IReadOnlyList<string> awards = _discoveries;
            int count = awards == null ? 0 : awards.Count;
            float visibleItems = count > 3 ? 3.35f : Mathf.Max(1, count);
            float itemWidth = Mathf.Clamp(panelWidth * 0.86f / visibleItems, 200f, 760f);
            for (int i = 0; i < count; i++)
                CreateRelicAwardCard(content, awards[i], itemWidth, viewportHeight, count);
            Canvas.ForceUpdateCanvases();
            scroller.horizontalNormalizedPosition = 0f;

            TMP_Text heading = _relicDiscoveryOverlay.AddText("RelicDiscoveryTitle", panel, "유물 발견!",
                Vector2.up * (panelHeight * .16f), new Vector2(panelWidth * .9f, panelHeight * .21f), 112f, 30f);
            SetLocalizedText(heading, "ui.result.relic.discovery", "유물 발견!");
            if (count > 3)
            {
                TMP_Text scrollHint = _relicDiscoveryOverlay.AddText("RelicScrollHint", panel, "↔",
                    Vector2.down * (panelHeight * .29f), new Vector2(100f, 42f), 34f);
                scrollHint.color = new Color(1f, 1f, 1f, .8f);
            }
            var confirm = _relicDiscoveryOverlay.AddConfirm("RelicDiscoveryConfirm", upgradeButton.image?.sprite,
                string.Empty, DismissRelicDiscovery);
            LocalizedTmpLabel.Attach(confirm.GetComponentInChildren<TMP_Text>(true), "ui.common.confirm", "확인");
        }

        private void CreateRelicAwardCard(
            RectTransform parent,
            string relicId,
            float itemWidth,
            float itemHeight,
            int awardCount)
        {
            GameObject itemObject = new GameObject(
                "RelicAward_" + relicId,
                typeof(RectTransform), typeof(LayoutElement));
            RectTransform item = itemObject.transform as RectTransform;
            item.SetParent(parent, false);
            LayoutElement element = itemObject.GetComponent<LayoutElement>();
            element.preferredWidth = itemWidth;
            element.preferredHeight = itemHeight;
            item.sizeDelta = new Vector2(itemWidth, itemHeight);

            string textKey = string.Empty;
            Sprite icon = null;
            if (progression != null)
                progression.TryGetRelicPresentation(relicId, out textKey, out icon);

            float iconSize = Mathf.Min(itemWidth * 0.78f, itemHeight * 0.82f, 360f);
            var center = Vector2.up * (itemHeight * .12f);
            _relicDiscoveryOverlay.AddHalo("RelicHalo", item, center, iconSize);
            if (icon != null) DiscoveryCelebration.AddImage("Icon", item, icon, center, iconSize);
            TMP_Text name = _relicDiscoveryOverlay.AddText("Name", item,
                string.IsNullOrWhiteSpace(textKey) ? relicId : string.Empty, Vector2.down * (itemHeight * .19f),
                new Vector2(itemWidth - 24f, itemHeight * .22f), awardCount == 1 ? 80f : 44f);
            if (!string.IsNullOrWhiteSpace(textKey))
            {
                RelicLocalizedLabel localized = name.gameObject.AddComponent<RelicLocalizedLabel>();
                localized.Bind(textKey + ".title");
            }
        }

        private void FinishButtonReveal()
        {
            _buttonSequence = null;
            if (_phase != Phase.Buttons) return;
            _phase = Phase.Ready;
            actions.interactable = true;
        }

        private void OpenUpgrades()
        {
            if (!IsReady || _navigating || huntManager == null) return;
            _navigating = true;
            actions.interactable = false;
            huntManager.ReturnToResearch();
            if (IsVisible) RestoreActionsAfterRejectedNavigation();
        }

        private void Retry()
        {
            if (!IsReady || _navigating || huntManager == null) return;
            _navigating = true;
            actions.interactable = false;
            huntManager.ContinueFromResult();
            // A rejected start keeps the result available instead of stranding the player.
            if (IsVisible) RestoreActionsAfterRejectedNavigation();
        }

        private void RestoreActionsAfterRejectedNavigation()
        {
            _navigating = false;
            _navigationFailed = true;
            actions.interactable = true;
            subtitle.gameObject.SetActive(true);
            SetLocalizedText(subtitle, "ui.result.action.retry.failed", "진행을 완료하지 못했습니다. 다시 눌러 재시도하세요.");
        }

        private void FitLayout()
        {
            if (layout == null || !(layout.parent is RectTransform parent)) return;
            float scale = Mathf.Min(1f, (parent.rect.width - 48f) / layout.sizeDelta.x,
                (parent.rect.height - 48f) / layout.sizeDelta.y);
            layout.localScale = Vector3.one * Mathf.Max(0.1f, scale);
        }

        private static void SetAmount(RewardRow row, long value)
        {
            if (row.displayed == value) return;
            row.displayed = value;
            row.amount.text = "+" + CompactAmount.Format(value);
        }

        private void SetExperienceAmount(long value)
        {
            if (experienceAmount == null || _displayedExperience == value) return;
            _displayedExperience = value;
            experienceAmount.text = "+" + CompactAmount.Format(value);
        }

        private void ResizeResult()
        {
            const float spacing = 6f;
            int count = Mathf.Max(1, _visibleRewardCount);
            float availableHeight = rewardRows.rect.height;
            float rowHeight = Mathf.Min(150f, (availableHeight - spacing * (count - 1)) / count);
            float textSize = Mathf.Lerp(64f, 30f, Mathf.Clamp01((_visibleRewardCount - 1) / 5f));
            float iconSize = Mathf.Min(rowHeight * 0.8f, 100f);
            foreach (RewardRow row in rewards)
            {
                if (row.group == null) continue;
                RectTransform rect = row.group.transform as RectTransform;
                if (rect != null) rect.sizeDelta = new Vector2(rewardRows.rect.width, rowHeight);
                if (row.icon != null) row.icon.sizeDelta = Vector2.one * iconSize;
                if (row.name != null)
                {
                    RectTransform nameRect = row.name.rectTransform;
                    nameRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowHeight);
                    nameRect.anchoredPosition = new Vector2(140f, nameRect.anchoredPosition.y);
                }
                if (row.amount != null) row.amount.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowHeight);
                SetAdaptiveTextSize(row.name, textSize);
                SetAdaptiveTextSize(row.amount, textSize);
            }
            if (experienceIcon != null)
                experienceIcon.sizeDelta = Vector2.one * Mathf.Min(56f, iconSize);
            float experienceSize = Mathf.Clamp(textSize * 0.78f, 30f, 48f);
            SetAdaptiveTextSize(experienceLabel, experienceSize);
            SetAdaptiveTextSize(experienceAmount, experienceSize);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rewardRows);
        }

        private static void SetAdaptiveTextSize(TMP_Text text, float maximum)
        {
            if (text == null) return;
            text.enableAutoSizing = true;
            text.fontSizeMin = 20f;
            text.fontSizeMax = maximum;
            text.fontSize = maximum;
        }

        public static long GetEarned(RunResult result, string currencyId)
        {
            if (currencyId == BossPoint)
                return result.GrantsBossPoint ? 1L : 0L;
            long amount = 0;
            bool found = false;
            if (result.Rewards != null)
                foreach (ResourceRewardSnapshot reward in result.Rewards)
                    if (reward.CurrencyId == currencyId)
                    {
                        found = true;
                        amount = reward.Amount > long.MaxValue - amount ? long.MaxValue : amount + reward.Amount;
                    }
            return !found && currencyId == "gem.garnet" ? result.GarnetEarned : amount;
        }

        public static long InterpolateAmount(long amount, float progress)
        {
            // Decimal avoids double rounding long.MaxValue to 2^63 during the final frame.
            if (progress >= 1f) return amount;
            if (progress <= 0f) return 0;
            return (long)(amount * (decimal)progress);
        }

    }
}
