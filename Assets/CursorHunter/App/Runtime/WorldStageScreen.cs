using CursorHunter.Contracts;
using System.Collections.Generic;
using System.Globalization;
using CursorHunter.Data;
using CursorHunter.Progression;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

namespace CursorHunter.App
{
    public sealed class WorldStageScreen : MonoBehaviour
    {
        [SerializeField] private WorldStageCard cardPrefab;
        [SerializeField] private WorldStageScroll scroll;
        [SerializeField] private Button back, home, help;
        [SerializeField] private TMP_Text selectedName, points, backLabel, homeLabel, helpLabel;
        [SerializeField] private RectTransform tooltip;
        [SerializeField] private TMP_Text tooltipTitle, tooltipBody;
        [SerializeField] private TMP_Text message;
        private readonly List<WorldStageCard> cards = new();
        private TraitScreenController progression;
        private ProgressionTopMenu menu;
        private WorldStageCard open;
        private StringTable local, korean;
        private readonly Vector3[] anchorCorners = new Vector3[4];
        private string messageKey;
        private Quaternion tooltipRotation;
        private float minimumTooltipHeight, tooltipVerticalPadding;
        private Tween tooltipSway;
        private const float HoverResumeDelay = .08f;
        private float resumeHoverAt, lastContentX;
        private bool restoreHover, centerOnOpen;
        internal bool DeferMouseHover()
        {
            // At a clamped end inertia may block pointer-enter without changing the content position.
            if (scroll.Moving) restoreHover = true;
            return restoreHover;
        }

        public void Connect(TraitScreenController state, ProgressionTopMenu navigation)
        {
            progression = state;
            menu = navigation;
            if (isActiveAndEnabled && cards.Count == 0) Open();
        }

        private void Awake()
        {
            back.onClick.AddListener(() => menu.LeaveWorld());
            home.onClick.AddListener(() => menu.ShowResearch());
            help.onClick.AddListener(() => menu.ShowContentsInfo());
            // Only the badge in the world wallet handles hover, not other CurrencyList instances.
            var badge = points.transform.parent.Find("Icon").GetComponent<Image>();
            badge.raycastTarget = true;
            var events = badge.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            enter.callback.AddListener(_ => ShowMessage("point_help"));
            exit.callback.AddListener(_ => { if (messageKey == "point_help") Dismiss(); });
            events.triggers.Add(enter);
            events.triggers.Add(exit);
            tooltipRotation = tooltip.localRotation;
            minimumTooltipHeight = tooltip.rect.height;
            tooltipVerticalPadding = minimumTooltipHeight - tooltipBody.rectTransform.rect.height;
            scroll.DragStarted += OnScroll;
            scroll.onValueChanged.AddListener(OnContentMoved);
        }

        private void OnEnable()
        {
            if (progression != null) Open();
        }

        private void Open()
        {
            if (cards.Count == 0)
            {
                var stages = progression.WorldStages;
                for (int i = 0; i < stages.Count; i++)
                {
                    var card = Instantiate(cardPrefab, scroll.content, false);
                    card.Bind(this, stages[i], i == stages.Count - 1);
                    card.HidePurchase();
                    cards.Add(card);
                }
                LocalizedUiFont.BindScreen(gameObject);
            }
            progression.TraitCardStateChanged += Refresh;
            progression.BossProgressChanged += Refresh;
            LocalizationCatalog.Changed += ChangeLanguage;
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            ChangeLanguage();
            // ScrollRect's position setter forces a canvas rebuild. Wait until every
            // child has applied the current locale's font in OnEnable.
            centerOnOpen = true;
        }

        private void CenterSelectedStage()
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            var current = cards.Find(c => c.Stage == progression.SelectedWorldStage);
            if (current != null && scroll.content.rect.width > scroll.viewport.rect.width)
            {
                float x = scroll.content.InverseTransformPoint(current.transform.position).x - scroll.content.rect.xMin;
                scroll.horizontalNormalizedPosition = Mathf.Clamp01((x - scroll.viewport.rect.width * .5f) /
                    (scroll.content.rect.width - scroll.viewport.rect.width));
            }
            lastContentX = scroll.content.anchoredPosition.x;
        }

        private void OnDisable()
        {
            restoreHover = false;
            if (progression != null)
            {
                progression.TraitCardStateChanged -= Refresh;
                progression.BossProgressChanged -= Refresh;
            }
            LocalizationCatalog.Changed -= ChangeLanguage;
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            Dismiss();
        }

        private void OnLocaleChanged(Locale locale) => ChangeLanguage();

        private void ChangeLanguage()
        {
            var db = LocalizationSettings.StringDatabase;
            var locales = LocalizationSettings.AvailableLocales;
            korean = db.GetTable("WorldStage", locales.GetLocale("ko"));
            Locale locale = null;
            foreach (string code in LocaleCode.Fallbacks(LocalizationCatalog.Language))
            {
                locale = locales.GetLocale(code);
                if (locale != null) break;
            }
            local = locale == null || locale.Identifier.Code == "ko" ? korean : db.GetTable("WorldStage", locale);
            Refresh();
        }

        private string Text(string key) => local?.GetEntry(key)?.Value ?? korean?.GetEntry(key)?.Value ?? string.Empty;
        private string Ui(string key) => key == "point_help"
            ? LocalizationCatalog.Get("ui.world.point_help", "보스 포인트 · 각 보스 첫 처치 시 1점")
            : Text("stage.ui." + key);
        private string Format(string key, object value) => string.Format(CultureInfo.InvariantCulture, Ui(key), value);

        private void Refresh()
        {
            var selected = progression.SelectedWorldStage;
            selectedName.text = Format("selected", Text(selected.textKey + ".name"));
            points.text = CompactAmount.Format(progression.BossPoints);
            backLabel.text = LocalizationCatalog.Get("ui.back", string.Empty);
            homeLabel.text = Ui("home");
            helpLabel.text = Ui("help");
            foreach (var card in cards)
            {
                bool unlocked = progression.IsStageUnlocked(card.Stage);
                card.Refresh(unlocked, selected == card.Stage, unlocked ? Text(card.Stage.textKey + ".name") : Ui("locked_title"));
            }
            if (open != null)
            {
                bool unlocked = progression.IsStageUnlocked(open.Stage);
                if (unlocked != tooltip.gameObject.activeSelf) Dismiss();
                else if (unlocked) RefreshInfo(open);
                else RefreshPurchase(open);
            }
            if (messageKey != null) message.text = Ui(messageKey);
        }

        public void Choose(WorldStageCard card)
        {
            if (scroll.Moving) return;
            if (!progression.IsStageUnlocked(card.Stage)) { ShowPurchase(card); return; }
            Dismiss();
            if (!progression.TryChooseStage(card.Stage, false)) ShowMessage("save_failed");
        }

        public void Purchase(WorldStageCard card)
        {
            if (scroll.Moving || open != card || tooltip.gameObject.activeSelf || !progression.CanUnlockStage(card.Stage)) return;
            if (progression.TryChooseStage(card.Stage, true)) Dismiss();
            else ShowMessage("save_failed");
        }

        public void ToggleInfo(WorldStageCard card)
        {
            if (open == card)
                Dismiss();
            else ShowInfo(card);
        }

        public void ShowPurchase(WorldStageCard card)
        {
            if (scroll.Moving || progression.IsStageUnlocked(card.Stage) || open == card) return;
            Dismiss();
            open = card;
            RefreshPurchase(card);
        }

        private void RefreshPurchase(WorldStageCard card)
        {
            var stage = card.Stage;
            string notice = progression.IsStageUnlocked(stage.prerequisite) && progression.BossPoints < stage.pointCost
                ? Ui("insufficient_points") : string.Empty;
            card.ShowPurchase(stage.pointCost, progression.CanUnlockStage(stage), notice);
        }

        private void RefreshInfo(WorldStageCard card)
        {
            var stage = card.Stage;
            tooltipTitle.text = Text(stage.textKey + ".name");
            var effects = new List<string>(6);
            Add("monster_xp", stage.monsterExperienceMultiplier);
            Add("monster_production", stage.monsterProductionMultiplier);
            Add("gemstones", stage.gemstoneMultiplier);
            Add("monster_hp", stage.monsterHealthMultiplier);
            Add("pet_damage", stage.petDamageMultiplier);
            Add("skill_damage", stage.skillDamageMultiplier);
            tooltipBody.text = effects.Count == 0 ? Ui("no_effect") : string.Join("\n", effects);
            tooltipBody.transform.parent.gameObject.SetActive(true);
            float textHeight = tooltipBody.GetPreferredValues(tooltipBody.text, tooltipBody.rectTransform.rect.width,
                Mathf.Infinity).y;
            float height = tooltipVerticalPadding + Mathf.Ceil(textHeight);
            if (effects.Count > 0) height = Mathf.Max(minimumTooltipHeight, height);
            tooltip.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);

            void Add(string key, float multiplier)
            {
                if (multiplier != 1f)
                    effects.Add(Format(key, multiplier.ToString("F2", CultureInfo.InvariantCulture)));
            }
        }

        public void ShowInfo(WorldStageCard card)
        {
            if (scroll.Moving || !progression.IsStageUnlocked(card.Stage) || open == card) return;
            Dismiss();
            open = card;
            // LocalizedUiFont applies the selected font on enable, before we measure the text.
            tooltip.gameObject.SetActive(true);
            RefreshInfo(card);
            var parent = (RectTransform)tooltip.parent;
            card.InfoAnchor.GetWorldCorners(anchorCorners);
            Vector2 min = parent.InverseTransformPoint(anchorCorners[0]);
            Vector2 max = parent.InverseTransformPoint(anchorCorners[2]);
            Rect bounds = parent.rect, panel = tooltip.rect;
            const float gap = 24f;
            float x = max.x + gap - panel.xMin;
            if (x + panel.xMax > bounds.xMax - gap) x = min.x - gap - panel.xMax;
            tooltip.localPosition = new Vector3(Mathf.Clamp(x, bounds.xMin + gap - panel.xMin, bounds.xMax - gap - panel.xMax),
                Mathf.Clamp((min.y + max.y) * .5f, bounds.yMin + gap - panel.yMin, bounds.yMax - gap - panel.yMax), 0);
            tooltipSway = TooltipSway.Play(tooltip, tooltipRotation);
        }

        public void Leave(WorldStageCard card)
        {
            if (open == card) Dismiss();
        }

        private void Update()
        {
            if (open == null && messageKey == null) return;
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;
            Vector2 pos = pointer.position.ReadValue();
            var canvas = GetComponentInParent<Canvas>();
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (open != null)
            {
                var anchor = tooltip.gameObject.activeSelf ? open.InfoAnchor : (RectTransform)open.transform;
                if (RectTransformUtility.RectangleContainsScreenPoint(anchor, pos, cam)) return;
            }
            if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)help.transform, pos, cam)) return;
            Dismiss();
        }

        private void ShowMessage(string key)
        {
            Dismiss();
            messageKey = key;
            if (key == null) return;
            message.text = Ui(key);
            message.transform.parent.gameObject.SetActive(true);
        }

        private void LateUpdate()
        {
            if (centerOnOpen)
            {
                centerOnOpen = false;
                CenterSelectedStage();
            }
            if (!restoreHover || scroll.Moving || Time.unscaledTime < resumeHoverAt) return;
            restoreHover = false;
            // uGUI keeps pointer enter/exit state current while content moves beneath a stationary mouse.
            if (Pointer.current is Mouse || Pointer.current is Pen)
                foreach (var card in cards) card.RestoreMouseHover();
        }

        private void OnContentMoved(Vector2 _)
        {
            float x = scroll.content.anchoredPosition.x;
            if (Mathf.Approximately(x, lastContentX)) return;
            lastContentX = x;
            OnScroll();
        }

        private void OnScroll()
        {
            restoreHover = true;
            resumeHoverAt = Time.unscaledTime + HoverResumeDelay;
            Dismiss();
            foreach (var card in cards) card.ResetHoverScales();
        }

        private void Dismiss()
        {
            if (open != null) open.HidePurchase();
            tooltipSway?.Kill();
            tooltipSway = null;
            tooltip.localRotation = tooltipRotation;
            open = null;
            messageKey = null;
            tooltip.gameObject.SetActive(false);
            message.transform.parent.gameObject.SetActive(false);
        }
    }
}
