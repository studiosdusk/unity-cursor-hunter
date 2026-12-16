using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using CursorHunter.Data;
using CursorHunter.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CursorHunter.Progression
{
    [DisallowMultipleComponent]
    public sealed class TraitCardCanvas : MonoBehaviour
    {
        [SerializeField] private TraitScreenController progression;
        [SerializeField] private RectTransform cardLayout;
        [SerializeField] private RectTransform ownedLayout;
        [SerializeField] private GameObject traitIconPrefab;
        [SerializeField] private Image flyingIcon;
        [SerializeField] private TraitCardTooltip ownedTooltip;
        [Header("사용자가 배치한 UI를 연결 (미연결 상태 허용)")]
        [SerializeField] private Button revealButton;
        [SerializeField] private TMP_Text pointsText;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private TMP_Text revealCostText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text revealButtonText;
        [SerializeField] private GameObject revealButtonCostView;
        [SerializeField] private TMP_Text revealButtonCostHeading;
        [SerializeField] private TMP_Text revealButtonCostValue;
        [SerializeField] private Color revealAffordableColor = new Color32(184, 245, 138, 255);
        [SerializeField] private Color revealUnaffordableColor = new Color32(255, 120, 100, 255);
        [SerializeField] private string levelTextFormat = "{0}";
        [Header("연출 시간")]
        [SerializeField, Min(.1f)] private float collectionSeconds = .55f;

        private TraitCardSlot[] slots;
        private TraitCardRerollButton[] rerollButtons;
        private bool rerolling;
        private TraitCardFlipGroup flipGroup;
        private readonly Dictionary<string, Image> ownedIcons = new Dictionary<string, Image>();
        private CanvasGroup arrivingIcon;
        private TraitCardOwnedIcon hoveredOwnedIcon;
        private bool initialized, busy, available;
        public bool IsAnimating => busy;

        private void Awake() => Initialize();
        private void Initialize()
        {
            if (initialized) return;
            if (cardLayout == null || ownedLayout == null || traitIconPrefab == null || progression == null) return;
            LocalizedUiFont.BindScreen(gameObject);
            slots = cardLayout.GetComponentsInChildren<TraitCardSlot>(true);
            foreach (var slot in slots) slot.Bind(Select);
            rerollButtons = cardLayout.GetComponentsInChildren<TraitCardRerollButton>(true);
            for (int i = 0; i < rerollButtons.Length; i++)
            {
                int index = i;
                rerollButtons[i].Button.onClick.AddListener(() => Reroll(index));
            }
            flipGroup = cardLayout.GetComponent<TraitCardFlipGroup>();
            foreach (var label in new[] { pointsText, levelText, revealCostText, statusText, revealButtonText, revealButtonCostHeading, revealButtonCostValue })
                if (label != null) label.raycastTarget = false;
            // Authored examples remain available for editing but are not owned cards.
            foreach (Transform placeholder in ownedLayout) placeholder.gameObject.SetActive(false);
            if (flyingIcon != null) flyingIcon.gameObject.SetActive(false);
            initialized = true;
        }

        private void OnRectTransformDimensionsChange()
        {
            if (initialized && isActiveAndEnabled) FitDraft();
        }

        private void FitDraft()
        {
            // Reserve the header and raid controls. The authored row spans y = 296..860 at 1080p.
            const float top = 296f, bottom = 220f, rowHeight = 564f;
            var bounds = ((RectTransform)transform).rect;
            float scale = Mathf.Clamp(Mathf.Min((bounds.width - 520f) / 1400f,
                (bounds.height - top - bottom) / rowHeight), .45f, 1f);
            cardLayout.localScale = Vector3.one * scale;
            cardLayout.anchoredPosition = new Vector2(0, (scale - 1f) * (top - bottom) * .5f);

            if (revealButton != null)
            {
                // Allow the central reveal button to grow on hover without covering Raid.
                var rect = (RectTransform)revealButton.transform;
                float maxX = bounds.width * .5f - 610f - rect.rect.width * .54f;
                rect.anchoredPosition = new Vector2(Mathf.Min(18f, maxX), rect.anchoredPosition.y);
            }

            // On wide screens the last owned icons need to wrap to the next column earlier.
            if (ownedLayout.TryGetComponent<GridLayoutGroup>(out var grid))
            {
                float room = bounds.height - grid.padding.vertical;
                int rows = Mathf.FloorToInt(room / (grid.cellSize.y + grid.spacing.y));
                grid.constraintCount = Mathf.Clamp(rows, 1, 6);
            }
        }

        private void OnEnable()
        {
            Initialize();
            if (!initialized) return;
            FitDraft();
            LocalizationCatalog.Changed += RefreshLanguage;
            progression.TraitCardStateChanged += Refresh;
            progression.TraitCardProgressReset += HandleProgressReset;
            if (flipGroup != null) flipGroup.RevealFinished += FinishReveal;
            if (revealButton != null) revealButton.onClick.AddListener(RevealCards);
            try { available = progression.PrepareTraitCards(); }
            catch (Exception exception)
            {
                available = false;
                Debug.LogError("Trait card state could not be loaded: " + exception.Message, this);
            }
            Refresh();
        }

        private void OnDisable()
        {
            LocalizationCatalog.Changed -= RefreshLanguage;
            if (progression != null)
            {
                progression.TraitCardStateChanged -= Refresh;
                progression.TraitCardProgressReset -= HandleProgressReset;
            }
            if (revealButton != null) revealButton.onClick.RemoveListener(RevealCards);
            if (flipGroup != null) flipGroup.RevealFinished -= FinishReveal;
            StopPresentation();
        }

        private void HandleProgressReset()
        {
            StopPresentation();
            available = true;
        }

        private bool presentationPaused;

        public void SetPresentationPaused(bool paused)
        {
            presentationPaused = paused;
            if (flipGroup != null) flipGroup.SetPresentationPaused(paused);
        }

        private void StopPresentation()
        {
            presentationPaused = false;
            HideOwnedTooltip();
            SoundEffects.StopOwner(this);
            StopAllCoroutines();
            if (flipGroup != null) flipGroup.CancelReveal();
            busy = rerolling = false;
            if (flyingIcon != null) flyingIcon.gameObject.SetActive(false);
            if (arrivingIcon != null)
            {
                arrivingIcon.alpha = 1;
                arrivingIcon.blocksRaycasts = true;
            }
            arrivingIcon = null;
        }

        /// <summary>Also available for an authored Button's OnClick event.</summary>
        public void RevealCards()
        {
            if (!initialized || busy || presentationPaused || !isActiveAndEnabled) return;
            if (!available)
            {
                try { available = progression.PrepareTraitCards(); }
                catch (Exception) { ShowFailure(true); return; }
                if (available) Refresh();
            }
            if (!available) { Refresh(); return; }
            var state = progression.TraitCards;
            if (state.Revealed) return;
            if (!state.CanReveal) { Refresh(); return; }
            busy = true;
            if (!progression.RevealTraitCards())
            {
                busy = false; Refresh(); ShowFailure(true); return;
            }
            RefreshCounters();
            foreach (var slot in slots)
                if (slot.CardId != null) slot.BeginReveal();
            PlayReveal();
        }

        private void Reroll(int index)
        {
            if (busy || !available || presentationPaused || !isActiveAndEnabled ||
                index >= slots.Length || !progression.TraitCards.CanReroll(index)) return;
            busy = true;
            if (!progression.RerollTraitCard(index))
            {
                busy = false;
                ShowFailure(true);
                return;
            }

            rerolling = true;
            foreach (var slot in slots) slot.SetInputEnabled(false);
            var card = progression.GetTraitCard(progression.TraitCards.CandidateIds[index]);
            slots[index].BeginReveal(card);
            RefreshCounters();
            SoundEffects.Play(SoundCue.TraitCardReroll, 0.30f, owner: this);
            PlayReveal();
        }

        private void PlayReveal()
        {
            if (flipGroup != null && flipGroup.PlayReveal()) return;
            // Without an authored group the paid cards still open, just without the flip.
            foreach (var slot in slots) slot.CompleteReveal();
            FinishReveal();
        }

        private void FinishReveal()
        {
            busy = false;
            if (!rerolling) { Refresh(); return; }
            rerolling = false;
            foreach (var slot in slots) slot.SetInputEnabled(true);
            RefreshCounters();
        }

        private void Select(TraitCardSlot selected)
        {
            if (busy || presentationPaused || !available || !selected.IsSelectable) return;
            string id = selected.CardId;
            Vector3 source = transform.InverseTransformPoint(selected.Icon.rectTransform.position);
            Vector2 sourceSize = SizeInCanvas(selected.Icon.rectTransform);
            Sprite sprite = selected.Icon.sprite;
            busy = true;
            if (!progression.SelectTraitCard(id))
            {
                busy = false; Refresh(); ShowFailure(true); return;
            }
            RefreshCounters();
            RefreshOwned();
            SoundEffects.Play(SoundCue.TraitCardSelect, 0.42f, owner: this);
            StartCoroutine(CollectionAnimation(selected, ownedIcons[id], sprite, source, sourceSize));
        }

        private IEnumerator CollectionAnimation(TraitCardSlot selected, Image destination,
            Sprite sprite, Vector3 source, Vector2 sourceSize)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(ownedLayout);
            arrivingIcon = destination.transform.parent.GetComponent<CanvasGroup>();
            if (arrivingIcon == null) arrivingIcon = destination.transform.parent.gameObject.AddComponent<CanvasGroup>();
            if (flyingIcon != null)
            {
                arrivingIcon.alpha = 0;
                arrivingIcon.blocksRaycasts = false;
                flyingIcon.sprite = sprite;
                flyingIcon.preserveAspect = true;
                flyingIcon.gameObject.SetActive(true);
                flyingIcon.transform.SetAsLastSibling();
                flyingIcon.color = new Color(1, 1, 1, 0);
            }
            Vector2 targetSize = SizeInCanvas(destination.rectTransform);
            float elapsed = 0;
            while (elapsed < collectionSeconds)
            {
                if (presentationPaused) { yield return null; continue; }
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / collectionSeconds);
                // Let the selected card flash briefly before its icon leaves for the collection.
                float flight = Mathf.InverseLerp(.18f, 1, t);
                float eased = Mathf.SmoothStep(0, 1, flight);
                foreach (var slot in slots) slot.SelectionFrame(t, slot == selected);
                if (flyingIcon != null)
                {
                    selected.Icon.enabled = flight <= 0;
                    flyingIcon.color = new Color(1, 1, 1, flight > 0 ? 1 : 0);
                    flyingIcon.rectTransform.localPosition = Vector3.Lerp(source,
                        transform.InverseTransformPoint(destination.rectTransform.position), eased) +
                        Vector3.up * (Mathf.Sin(flight * Mathf.PI) * 50);
                    flyingIcon.rectTransform.sizeDelta = Vector2.Lerp(sourceSize, targetSize, eased);
                }
                yield return null;
            }
            if (flyingIcon != null) flyingIcon.gameObject.SetActive(false);
            arrivingIcon.alpha = 1;
            arrivingIcon.blocksRaycasts = true;
            arrivingIcon = null;
            busy = false;
            Refresh();
        }

        private Vector2 SizeInCanvas(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector3 size = transform.InverseTransformVector(corners[2] - corners[0]);
            return new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.y));
        }

        public void Refresh()
        {
            if (!initialized || !isActiveAndEnabled || busy) return;
            if (!available)
            {
                foreach (var slot in slots) slot.Display(null, false, false);
                foreach (var button in rerollButtons) button.gameObject.SetActive(false);
                if (revealButton != null)
                {
                    revealButton.gameObject.SetActive(true);
                    revealButton.interactable = true; // retry a failed initial save
                }
                ShowFailure();
                return;
            }
            var state = progression.TraitCards;
            var candidates = state.CandidateIds;
            for (int i = 0; i < slots.Length; i++)
                slots[i].Display(i < candidates.Count ? progression.GetTraitCard(candidates[i]) : null,
                    state.Revealed, state.Revealed);
            RefreshOwned();
            RefreshCounters();
        }

        private bool showingFailure;

        private void RefreshLanguage()
        {
            if (showingFailure || !available) ShowFailure();
            else RefreshCounters();
        }

        private void RefreshCounters()
        {
            showingFailure = false;
            var state = progression.TraitCards;
            if (pointsText != null) pointsText.text = CursorHunter.Contracts.CompactAmount.Format(state.Points);
            if (levelText != null) levelText.text = levelTextFormat == "{0}" ? state.Level.ToString(CultureInfo.InvariantCulture) :
                LocalizationCatalog.Format("trait_card.ui.level", levelTextFormat, state.Level);
            if (revealCostText != null) revealCostText.text = state.Complete ? "—" : state.RevealCost.ToString();
            bool showRerolls = state.Revealed && (!busy || rerolling);
            if (revealButton != null)
            {
                revealButton.gameObject.SetActive(!showRerolls);
                revealButton.interactable = !busy && state.CanReveal;
            }
            int count = showRerolls ? state.CandidateIds.Count : 0;
            for (int i = 0; i < rerollButtons.Length; i++)
            {
                rerollButtons[i].gameObject.SetActive(i < count);
                if (i < count) rerollButtons[i].Display(state.CanReroll(i), busy);
            }
            bool showCost = !state.Complete && !busy && !state.Revealed;
            bool hasCostView = revealButtonCostView != null && revealButtonCostHeading != null && revealButtonCostValue != null;
            if (hasCostView)
            {
                revealButtonCostHeading.text = LocalizationCatalog.Get("trait_card.ui.reveal", "특성 카드 공개");
                revealButtonCostValue.text = state.RevealCost.ToString(CultureInfo.InvariantCulture);
                Color costColor = state.CanReveal ? revealAffordableColor : revealUnaffordableColor;
                revealButtonCostHeading.color = costColor;
                revealButtonCostValue.color = costColor;
                revealButtonCostView.SetActive(showCost);
            }
            if (revealButtonText != null)
            {
                revealButtonText.gameObject.SetActive(!hasCostView || !showCost);
                revealButtonText.text = state.Complete ? LocalizationCatalog.Get("trait_card.ui.complete", "모든 특성 획득") :
                    busy ? (state.Revealed ? LocalizationCatalog.Get("trait_card.ui.revealing", "공개 중…") :
                        LocalizationCatalog.Get("trait_card.ui.taking", "획득 중…")) :
                    LocalizationCatalog.Format("trait_card.ui.reveal_cost", "특성 카드 공개\n{0}", state.RevealCost);
            }
            if (statusText != null)
                statusText.text = state.Complete ? LocalizationCatalog.Get("trait_card.ui.all_owned", "모든 특성을 획득했습니다.") :
                    state.Revealed ? LocalizationCatalog.Get("trait_card.ui.choose", "카드를 눌러 특성을 획득하세요.") :
                    state.Points < state.RevealCost ? LocalizationCatalog.Get("trait_card.ui.short", "특성 포인트가 부족합니다.") : "";
        }

        private void RefreshOwned()
        {
            var owned = progression.TraitCards.OwnedIds;
            foreach (var pair in ownedIcons)
                pair.Value.transform.parent.gameObject.SetActive(Contains(owned, pair.Key));
            foreach (string id in owned)
            {
                if (ownedIcons.TryGetValue(id, out var existing))
                {
                    existing.transform.parent.gameObject.SetActive(true);
                    existing.transform.parent.SetAsLastSibling();
                    continue;
                }
                var view = Instantiate(traitIconPrefab, ownedLayout, false);
                view.name = "Owned_" + id;
                foreach (string childName in new[] { "Count", "Notify_New", "Focus" })
                {
                    var child = view.transform.Find(childName);
                    if (child != null) child.gameObject.SetActive(false);
                }
                var definition = progression.GetTraitCard(id);
                var icon = view.transform.Find("ItemIcon").GetComponent<Image>();
                icon.sprite = definition.presentation.icon;
                icon.preserveAspect = true;
                foreach (var graphic in view.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
                var hitArea = view.GetComponent<Image>();
                if (hitArea != null) hitArea.raycastTarget = true;
                var ownedIcon = view.GetComponent<TraitCardOwnedIcon>();
                if (ownedIcon != null) ownedIcon.Bind(this, id, definition.rank);
                ownedIcons.Add(id, icon);
            }
        }

        internal void HoverOwnedIcon(TraitCardOwnedIcon icon, bool entered)
        {
            if (!entered)
            {
                if (hoveredOwnedIcon == icon) HideOwnedTooltip();
                else if (icon != null) icon.SetHovered(false);
                return;
            }
            if (!isActiveAndEnabled || !available || icon == null ||
                !Contains(progression.TraitCards.OwnedIds, icon.CardId) ||
                (arrivingIcon != null && arrivingIcon.gameObject == icon.gameObject && arrivingIcon.alpha < 1)) return;
            var definition = progression.GetTraitCard(icon.CardId);
            if (definition == null) return;
            if (hoveredOwnedIcon != null && hoveredOwnedIcon != icon) hoveredOwnedIcon.SetHovered(false);
            hoveredOwnedIcon = icon;
            icon.SetHovered(true);
            if (ownedTooltip != null) ownedTooltip.Show(definition, icon.transform as RectTransform, progression.PiggyBankProgress.Remaining);
        }

        private void HideOwnedTooltip()
        {
            if (hoveredOwnedIcon != null) hoveredOwnedIcon.SetHovered(false);
            hoveredOwnedIcon = null;
            if (ownedTooltip != null) ownedTooltip.Hide();
        }

        private static bool Contains(IReadOnlyList<string> ids, string target)
        {
            foreach (string id in ids) if (id == target) return true;
            return false;
        }

        private void ShowFailure(bool playSound = false)
        {
            if (playSound) SoundEffects.Play(SoundCue.TraitCardError, 0.28f, owner: this);
            showingFailure = true;
            if (statusText != null) statusText.text = LocalizationCatalog.Get("trait_card.ui.failed",
                "특성 정보를 저장하거나 불러오지 못했습니다. 다시 시도해주세요.");
        }
    }
}
