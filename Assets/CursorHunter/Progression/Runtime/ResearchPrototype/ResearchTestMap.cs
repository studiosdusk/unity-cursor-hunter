using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using CursorHunter.Data;
using CursorHunter.Contracts;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace CursorHunter.Progression.ResearchPrototype
{
    // An unbound map remains an isolated preview; Main binds the player progression.
    public sealed class ResearchTestMap : MonoBehaviour
    {
        public ResearchTestNode[] nodes;
        [HideInInspector] public string appliedSceneFingerprint;
        [HideInInspector] public ResearchMapDefinition appliedVersion;
        // Baseline for saves created before research layouts were recorded.
        [HideInInspector] public string legacyResearchLayoutFingerprint;
        public TextMeshProUGUI title, effectDescription, beforeValue, afterValue, costLabel, costValue, rankInfo, wallet;
        private Vector2 normalBeforePosition, normalCostPosition, normalDescriptionPosition;
        private float normalTooltipWidth, normalTooltipHeight, normalCostLabelFontSize, normalCostFontSize;
        private readonly List<(Image Icon, TextMeshProUGUI Value)> extraCostViews = new List<(Image, TextMeshProUGUI)>();
        private int shownPriceCount;
        private RectTransform effectBand;
        private float normalBandWidth, normalDescriptionWidth, normalTitleWidth;
        private float normalBandY, normalRankY;
        private const float PriceRowHeight = 44f;
        private const float PriceIconSize = 30f;
        private const float PriceIconGap = 6f;
        private float normalDescriptionHeight;
        private float normalCostLabelHeight, normalCostValueHeight;
        private TextWrappingModes normalDescriptionWrapping;
        private TextOverflowModes normalDescriptionOverflow;
        private bool normalDescriptionAutoSizing;
        private float normalBeforeWidth, normalBeforeFontSize;
        public GameObject arrow, gemIcon, tooltipRoot;
        public RectTransform tooltipPanel;
        public ResearchMapNavigation navigation;
        private ResearchTestNode hoveredNode;
        private bool hoveringEgg;
        private LocalizedString localizedTitle, localizedDescription, localizedCostLabel, localizedFree, localizedMax, localizedUnlocked;
        private string freeText = "", maxText = "", unlockedText = "", descriptionText = "";
        private string boundTextKey;
        private Tween tooltipTween;
        private Quaternion tooltipBaseRotation = Quaternion.identity;
        private readonly Dictionary<ResearchTestNode, Tween> animations = new Dictionary<ResearchTestNode, Tween>();
        private readonly HashSet<ResearchTestNode> hoveredNodes = new HashSet<ResearchTestNode>();
        [SerializeField, Min(1f)] private float hoverScale = 1.1f;
        [SerializeField, Min(0.01f)] private float hoverDuration = 0.14f;
        private readonly Dictionary<ResearchTestNode, Vector3> baseScales = new Dictionary<ResearchTestNode, Vector3>();
        public long testGarnet = 50000;
        [Tooltip("Preview balances for topaz, amethyst, sapphire, diamond and dragon stone.")]
        public long[] testOtherGemstones = { 10000, 10000, 10000, 10000, 10000 };
        private Sprite garnetCostSprite;
        private GameInformation baseInformation;
        private readonly long[] lastBalances = new long[6];
        public TraitScreenController progression;
        public TextMeshProUGUI[] gemstoneValues;
        private long lastGarnet = -1;
        private long Garnet => progression != null ? progression.GetResearchGemstoneBalance(0) : testGarnet;
        public Color unpurchasedColor = new Color(.47f, .78f, .95f);
        public Color completedColor = new Color(1f, .76f, .32f);
        private static readonly string[] CurrencyIds = { "gem.garnet", "gem.topaz", "gem.amethyst", "gem.sapphire", "gem.diamond", "gem.dragon" };
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>Identifies the placed nodes, their positions and connections, independent of list order or costs.</summary>
        public bool TryGetLayoutFingerprint(out string fingerprint)
        {
            fingerprint = null;
            if (nodes == null || nodes.Length == 0) return false;
            try { ResearchEffectCalculator.ValidateMap(nodes); }
            catch (InvalidOperationException) { return false; }

            var text = new StringBuilder();
            void Add(string value) { value ??= ""; text.Append(value.Length.ToString(Invariant)).Append(':').Append(value); }
            Add("research-layout-v1");
            foreach (var node in nodes.OrderBy(x => x.placementId, StringComparer.Ordinal))
            {
                if (!(node.transform is RectTransform rect)) return false;
                Vector2 position = rect.anchoredPosition;
                if (float.IsNaN(position.x) || float.IsInfinity(position.x) ||
                    float.IsNaN(position.y) || float.IsInfinity(position.y)) return false;
                Add(node.placementId);
                Add(node.definition.stableId);
                Add(position.x.ToString("R", Invariant));
                Add(position.y.ToString("R", Invariant));
                Add(node.requiredPrerequisites.ToString(Invariant));
                var prerequisites = (node.prerequisites ?? Array.Empty<ResearchTestNode>())
                    .Select(x => x.placementId).OrderBy(x => x, StringComparer.Ordinal).ToArray();
                Add(prerequisites.Length.ToString(Invariant));
                foreach (string prerequisite in prerequisites) Add(prerequisite);
            }
            fingerprint = Hash128.Compute(text.ToString()).ToString();
            return true;
        }

        private void Start()
        {
            // The standalone prototype has a different base face from Main.
            if (tooltipRoot != null)
            {
                LocalizedUiFont.Bind(title);
                LocalizedUiFont.Bind(effectDescription);
                LocalizedUiFont.Bind(beforeValue);
                LocalizedUiFont.Bind(costLabel);
                LocalizedUiFont.Bind(costValue);
                LocalizedUiFont.Bind(rankInfo);
            }
            LocalizedUiFont.Bind(wallet);
            if (gemstoneValues != null)
                foreach (var amount in gemstoneValues) LocalizedUiFont.Bind(amount);
            if (tooltipPanel != null) tooltipBaseRotation = tooltipPanel.localRotation;
            if (gemIcon != null && gemIcon.TryGetComponent<Image>(out var costImage))
            {
                var catalog = GemstoneIconCatalog.LoadDefault();
                garnetCostSprite = catalog != null ? catalog.GetIcon("gem.garnet") : null;
                if (garnetCostSprite != null) costImage.sprite = garnetCostSprite;
                else garnetCostSprite = costImage.sprite;
            }
            normalBeforePosition = beforeValue.rectTransform.anchoredPosition;
            normalBeforeWidth = beforeValue.rectTransform.sizeDelta.x;
            normalBeforeFontSize = beforeValue.fontSize;
            normalCostPosition = costValue.rectTransform.anchoredPosition;
            normalCostLabelHeight = costLabel.rectTransform.sizeDelta.y;
            normalCostValueHeight = costValue.rectTransform.sizeDelta.y;
            normalTooltipWidth = tooltipPanel.sizeDelta.x;
            normalTooltipHeight = tooltipPanel.sizeDelta.y;
            normalCostLabelFontSize = costLabel.fontSize;
            normalCostFontSize = costValue.fontSize;
            effectBand = tooltipPanel.Find("EffectBand") as RectTransform;
            normalRankY = rankInfo.rectTransform.anchoredPosition.y;
            if (effectBand != null)
            {
                normalBandWidth = effectBand.sizeDelta.x;
                normalBandY = effectBand.anchoredPosition.y;
            }
            normalDescriptionWidth = effectDescription.rectTransform.sizeDelta.x;
            normalDescriptionHeight = effectDescription.rectTransform.sizeDelta.y;
            normalDescriptionPosition = effectDescription.rectTransform.anchoredPosition;
            normalDescriptionWrapping = effectDescription.textWrappingMode;
            normalDescriptionOverflow = effectDescription.overflowMode;
            normalDescriptionAutoSizing = effectDescription.enableAutoSizing;
            normalTitleWidth = title.rectTransform.sizeDelta.x;
            foreach (var node in nodes) if (node != null) baseScales[node] = node.transform.localScale;
            if (progression != null)
                foreach (var node in nodes)
                    if (node != null && node.definition != null && node.definition.ranks != null)
                        node.rank = Mathf.Clamp(progression.GetResearchRank(node.placementId), 0, node.definition.MaxRank);
            RefreshNodes();
            RefreshWallet();
            if (tooltipRoot != null) tooltipRoot.SetActive(false);
            if (wallet != null) wallet.text = CompactAmount.Format(Garnet);
        }
        private void Update()
        {
            bool changed = false;
            for (int i = 0; i < lastBalances.Length; i++)
                if (lastBalances[i] != GetCostBalance(CurrencyIds[i])) { changed = true; break; }
            if (changed)
            {
                RefreshWallet();
                RefreshNodes();
                if (hoveredNode != null) Select(hoveredNode);
            }
        }
        private void RefreshWallet()
        {
            lastGarnet = Garnet;
            if (wallet != null) wallet.text = CompactAmount.Format(lastGarnet);
            for (int i = 0; i < lastBalances.Length; i++)
            {
                long balance = GetCostBalance(CurrencyIds[i]);
                lastBalances[i] = balance;
                if (progression == null) continue;
                if (gemstoneValues == null || i >= gemstoneValues.Length || gemstoneValues[i] == null) continue;
                SetWalletRow(gemstoneValues[i], i, balance);
            }
        }
        public TextMeshProUGUI[] CopyWallet(Transform parent)
        {
            var source = gemstoneValues[0].transform.parent.parent;
            var copy = Instantiate(source, parent, false);
            var values = new TextMeshProUGUI[gemstoneValues.Length];
            for (int i = 0; i < values.Length; i++)
                values[i] = copy.GetChild(gemstoneValues[i].transform.parent.GetSiblingIndex()).GetComponentInChildren<TextMeshProUGUI>(true);
            return values;
        }

        public void RefreshWalletCopy(TextMeshProUGUI[] values)
        {
            for (int i = 0; i < values.Length; i++)
                SetWalletRow(values[i], i, progression.GetResearchGemstoneBalance(i));
        }

        private void SetWalletRow(TextMeshProUGUI label, int index, long balance)
        {
            if (!label.TryGetComponent<WalletAmount>(out var value))
                value = label.gameObject.AddComponent<WalletAmount>();
            value.Set(label, balance);
            label.transform.parent.gameObject.SetActive(balance > 0 || progression.IsGemstoneAvailable(index));
        }

        private long GetCostBalance(string currencyId)
        {
            if (progression != null) return progression.GetResearchGemstoneBalance(currencyId);
            if (currencyId == "gem.garnet") return testGarnet;
            string[] ids = { "gem.topaz", "gem.amethyst", "gem.sapphire", "gem.diamond", "gem.dragon" };
            for (int i = 0; i < ids.Length; i++)
                if (ids[i] == currencyId && testOtherGemstones != null && i < testOtherGemstones.Length)
                    return System.Math.Max(0L, testOtherGemstones[i]);
            return 0L;
        }
        private void SpendPreview(ResearchCost cost)
        {
            if (cost.currencyId == "gem.garnet") { testGarnet -= cost.amount; return; }
            string[] ids = { "gem.topaz", "gem.amethyst", "gem.sapphire", "gem.diamond", "gem.dragon" };
            for (int i = 0; i < ids.Length; i++)
                if (ids[i] == cost.currencyId && testOtherGemstones != null && i < testOtherGemstones.Length)
                { testOtherGemstones[i] -= cost.amount; return; }
        }
        private DragonEggResearchNode dragonEggNode;
        internal Rect VisibleNodeCenters { get; private set; }

        private void RefreshDragonEgg()
        {
            if (progression == null) return;
            bool visible = progression.EggResearched || progression.AllResearchMastered;
            if (visible && dragonEggNode == null) dragonEggNode = DragonEggResearchNode.Create(this);
            if (dragonEggNode == null) return;
            dragonEggNode.gameObject.SetActive(visible);
            if (visible) dragonEggNode.Refresh();
        }

        public void FocusDragonEgg()
        {
            RefreshDragonEgg();
            if (dragonEggNode != null && dragonEggNode.gameObject.activeSelf)
                navigation.Focus((RectTransform)dragonEggNode.transform);
        }

        public void RefreshNodes()
        {
            if (nodes == null) return;
            Vector2 min = Vector2.zero, max = Vector2.zero;
            void Include(Transform item)
            {
                if (!item.gameObject.activeSelf) return;
                min = Vector2.Min(min, item.localPosition);
                max = Vector2.Max(max, item.localPosition);
            }
            foreach (var node in nodes)
            {
                if (node == null) continue;
                node.Refresh();
                Include(node.transform);
            }
            RefreshDragonEgg();
            if (dragonEggNode != null) Include(dragonEggNode.transform);
            VisibleNodeCenters = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>Button callback: reset the currently displayed map's research ranks.</summary>
        public void ResetResearchProgress()
        {
            if (!TryResetResearchProgress())
                Debug.LogWarning("연구 진행 상황을 초기화하지 못했습니다. 저장 설정과 연구 맵 연결을 확인해 주세요.", this);
        }

        public bool TryResetResearchProgress()
        {
            if (nodes == null || (progression != null && !progression.TryResetResearchProgress(this))) return false;
            if (hoveredNode != null) HideTooltip(hoveredNode);
            foreach (var node in nodes) if (node != null) node.rank = 0;
            RefreshNodes();
            RefreshWallet();
            return true;
        }

        public void RefreshAfterWalletChange()
        {
            RefreshWallet();
            RefreshNodes();
            if (hoveredNode != null) Select(hoveredNode);
        }
        // Tiered range research is shown as a level. Combat still sums the authored world-unit deltas.
        internal int CursorRangeLevel
        {
            get
            {
                int level = 1;
                foreach (var node in nodes)
                {
                    if (node == null || node.definition == null || !node.definition.gameplay.IsRangeTier) continue;
                    int rank = progression != null ? progression.GetResearchRank(node.placementId) : node.rank;
                    level += Mathf.Clamp(rank, 0, node.definition.MaxRank);
                }
                return level;
            }
        }

        private (float current, float next) PreviewValues(ResearchTestNode node)
        {
            if (node.definition.gameplay.IsRangeTier)
            {
                int level = CursorRangeLevel;
                return (level, node.rank >= node.definition.MaxRank ? level : level + 1);
            }
            return progression != null ? progression.PreviewResearch(nodes, node) :
                ResearchEffectCalculator.Preview(nodes, node, baseInformation ??= GameDataDocument.Load().information);
        }

        public void Select(ResearchTestNode node)
        {
            if (node == null || !node.IsUnlocked || node.definition == null || !node.definition.TryValidate(out _)) return;
            bool opening = tooltipRoot != null && (!tooltipRoot.activeSelf || hoveredNode != node);
            hoveringEgg = false;
            hoveredNode = node;
            if (tooltipRoot != null) tooltipRoot.SetActive(true);
            var d = node.definition;
            bool descriptionOnly = d.UsesUnlockPresentation;
            ConfigureDescriptionLayout(descriptionOnly);
            BindText(d.presentation.textKey);
            UpdateDescriptionText();
            bool max = node.rank >= d.MaxRank;
            beforeValue.text = string.Empty;
            if (!descriptionOnly)
            {
                var values = PreviewValues(node);
                string current = Format(d.presentation.valueDisplay, values.current);
                beforeValue.text = max ? current :
                    $"{current} <color=#21A6F2>→</color> <color=#A6E8BF>{Format(d.presentation.valueDisplay, values.next)}</color>";
            }
            beforeValue.color = max ? new Color(.65f, .91f, .75f) : Color.white;
            if (afterValue != null) afterValue.gameObject.SetActive(false);
            if (arrow != null) arrow.SetActive(false);
            UpdateCostDisplay(node, max);
            ResizeCostLayout(max);
            PositionTooltip(node);
            rankInfo.text = node.rank + " / " + d.MaxRank;
            if (wallet != null) wallet.text = CompactAmount.Format(Garnet);
            if (opening) AnimateTooltip();
        }
        internal void ShowEggPrice()
        {
            if (dragonEggNode == null || !progression.AllShopPetsOwned || progression.EggResearched ||
                !progression.TryGetEggPrice(out var price)) return;
            if (hoveredNode != null) HideTooltip(hoveredNode);
            hoveringEgg = true;
            tooltipRoot.SetActive(true);
            ConfigureDescriptionLayout(true);
            if (afterValue != null) afterValue.gameObject.SetActive(false);
            if (arrow != null) arrow.SetActive(false);
            DisplayPrice(null, false, price, true);
            RefreshEggText();
            AnimateTooltip();
        }

        private void RefreshEggText()
        {
            title.text = LocalizationCatalog.Get("ui.pets.egg_node", "용의 알 연구");
            effectDescription.text = LocalizationCatalog.Get("ui.pets.egg_description", "다음 일반 전투에 용의 알이 등장합니다!");
            costLabel.text = LocalizationCatalog.Get("ui.pets.egg_price", "가격");
            ResizeCostLayout(false);
            PositionTooltip(dragonEggNode);
        }

        internal void HideEggPrice()
        {
            if (!hoveringEgg) return;
            hoveringEgg = false;
            StopTooltipAnimation();
            tooltipRoot.SetActive(false);
        }

        private Sprite CostIcon(string currencyId)
        {
            var catalog = GemstoneIconCatalog.LoadDefault();
            return catalog != null ? catalog.GetIcon(currencyId) : currencyId == "gem.garnet" ? garnetCostSprite : null;
        }

        private void UpdateCostDisplay(ResearchTestNode node, bool max)
        {
            bool valid = node.TryGetPrice(node.rank, out var price);
            DisplayPrice(node, max, price, valid);
        }

        private void DisplayPrice(ResearchTestNode node, bool max, ResearchPrice price, bool valid)
        {
            shownPriceCount = 0;
            ResearchCost first = default;
            float discount = progression != null ? progression.ResearchDiscountPercent : 0f;
            if (!max && valid)
            {
                for (int i = 0; i < price.Count; i++)
                {
                    if (price[i].amount == 0) continue;
                    if (shownPriceCount == 0)
                    {
                        first = price[i];
                        first.amount = TraitScreenController.ApplyResearchDiscount(first.amount, discount);
                    }
                    shownPriceCount++;
                }
            }
            bool multiple = shownPriceCount > 1 && tooltipPanel != null;
            for (int i = 0; i < extraCostViews.Count; i++)
            {
                extraCostViews[i].Icon.gameObject.SetActive(false);
                extraCostViews[i].Value.gameObject.SetActive(false);
            }
            costLabel.gameObject.SetActive(!max);
            costValue.gameObject.SetActive(!multiple);
            if (gemIcon != null)
            {
                gemIcon.SetActive(shownPriceCount == 1);
                if (shownPriceCount == 1 && gemIcon.TryGetComponent<Image>(out var image)) image.sprite = CostIcon(first.currencyId);
            }
            costValue.alignment = TextAlignmentOptions.Center;
            costValue.text = max ? (node == null || node.definition.UsesUnlockPresentation ? unlockedText : maxText) :
                !valid ? "—" : first.amount == 0 ? freeText : CompactAmount.Price(first.amount, GetCostBalance(first.currencyId));
            costValue.color = max ? new Color(.94f, .82f, .51f) : first.amount == 0 ? Color.white :
                CanPurchase(node) ? new Color(.65f, .91f, .75f) : new Color(1f, .48f, .48f);
            if (!multiple) return;
            int slot = 0;
            for (int i = 0; i < price.Count; i++)
            {
                ResearchCost cost = price[i];
                if (cost.amount == 0) continue;
                cost.amount = TraitScreenController.ApplyResearchDiscount(cost.amount, discount);
                if (slot == extraCostViews.Count)
                {
                    var icon = new GameObject("CostGem", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
                    icon.transform.SetParent(tooltipPanel, false);
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                    var text = Instantiate(costValue, tooltipPanel);
                    text.name = "CostAmount";
                    text.raycastTarget = false;
                    extraCostViews.Add((icon, text));
                }
                var view = extraCostViews[slot++];
                view.Icon.sprite = CostIcon(cost.currencyId);
                view.Icon.gameObject.SetActive(view.Icon.sprite != null);
                view.Value.text = CompactAmount.Price(cost.amount, GetCostBalance(cost.currencyId));
                view.Value.color = GetCostBalance(cost.currencyId) >= cost.amount
                    ? new Color(.65f, .91f, .75f) : new Color(1f, .48f, .48f);
                view.Value.gameObject.SetActive(true);
            }
        }

        private int PriceColumns(float width)
        {
            if (shownPriceCount <= 1) return 1;
            int columns = shownPriceCount == 4 ? 2 : Math.Min(3, shownPriceCount);
            float widest = 0f;
            for (int i = 0; i < shownPriceCount; i++)
            {
                var amount = extraCostViews[i].Value;
                amount.enableAutoSizing = false;
                amount.fontSize = Mathf.Min(normalCostFontSize, 26f);
                amount.textWrappingMode = TextWrappingModes.NoWrap;
                float textWidth = amount.GetPreferredValues(amount.text, 0f, 0f).x + 6f;
                widest = Mathf.Max(widest, PriceIconSize + PriceIconGap + textWidth);
            }
            return columns == 3 && 3 * widest + 32f > width - 48f ? 2 : columns;
        }

        private void ArrangeMultipleCosts(float panelWidth, int columns, float labelY)
        {
            var label = costLabel.rectTransform;
            label.sizeDelta = new Vector2(panelWidth - 48f, normalCostLabelHeight);
            label.anchoredPosition = new Vector2(0f, labelY);
            float cellWidth = (panelWidth - 48f) / columns;
            for (int i = 0; i < shownPriceCount; i++)
            {
                var (icon, amount) = extraCostViews[i];
                int row = i / columns;
                int inRow = Math.Min(columns, shownPriceCount - row * columns);
                float center = (i % columns - (inRow - 1) * .5f) * cellWidth;
                float y = labelY - (row + 1) * PriceRowHeight;
                float textWidth = Mathf.Min(cellWidth - PriceIconSize - PriceIconGap - 10f,
                    amount.GetPreferredValues(amount.text, 0f, 0f).x + 6f);
                icon.rectTransform.sizeDelta = Vector2.one * PriceIconSize;
                icon.rectTransform.anchoredPosition = new Vector2(center - (textWidth + PriceIconGap) * .5f, y);
                amount.alignment = TextAlignmentOptions.MidlineLeft;
                amount.overflowMode = TextOverflowModes.Overflow;
                amount.fontSizeMin = 8f;
                amount.fontSizeMax = amount.fontSize;
                amount.enableAutoSizing = true;
                amount.rectTransform.sizeDelta = new Vector2(textWidth, PriceRowHeight - 6f);
                amount.rectTransform.anchoredPosition = new Vector2(center + (PriceIconSize + PriceIconGap) * .5f, y);
            }
        }

        private void ConfigureDescriptionLayout(bool descriptionOnly)
        {
            beforeValue.gameObject.SetActive(!descriptionOnly);
            rankInfo.gameObject.SetActive(!descriptionOnly);
            var labelRect = costLabel.rectTransform;
            labelRect.sizeDelta = new Vector2(labelRect.sizeDelta.x,
                descriptionOnly ? Mathf.Max(normalCostLabelHeight, 60f) : normalCostLabelHeight);
            var costRect = costValue.rectTransform;
            costRect.sizeDelta = new Vector2(costRect.sizeDelta.x,
                descriptionOnly ? Mathf.Max(normalCostValueHeight, 60f) : normalCostValueHeight);
            var description = effectDescription.rectTransform;
            float height = descriptionOnly
                ? normalDescriptionHeight + Mathf.Abs(normalDescriptionPosition.y - normalBeforePosition.y)
                : normalDescriptionHeight;
            description.sizeDelta = new Vector2(description.sizeDelta.x, height);
            effectDescription.textWrappingMode = descriptionOnly ? TextWrappingModes.Normal : normalDescriptionWrapping;
            effectDescription.overflowMode = descriptionOnly ? TextOverflowModes.Ellipsis : normalDescriptionOverflow;
            effectDescription.enableAutoSizing = descriptionOnly || normalDescriptionAutoSizing;
        }
        private void ResizeCostLayout(bool max)
        {
            if (tooltipPanel == null || gemIcon == null) return;
            var icon = gemIcon.transform as RectTransform;
            if (icon == null) return;
            bool multiple = shownPriceCount > 1;
            var label = costLabel.rectTransform;
            var value = costValue.rectTransform;
            costLabel.enableAutoSizing = false;
            costLabel.textWrappingMode = TextWrappingModes.NoWrap;
            costLabel.overflowMode = TextOverflowModes.Ellipsis;
            costLabel.fontSize = normalCostLabelFontSize;
            costValue.enableAutoSizing = false;
            costValue.textWrappingMode = TextWrappingModes.NoWrap;
            costValue.overflowMode = TextOverflowModes.Ellipsis;
            costValue.fontSize = normalCostFontSize;

            float width = normalTooltipWidth;
            float maxPanelWidth = GetMaximumTooltipWidth();
            float valueWidth = Mathf.Max(1f, costValue.GetPreferredValues(costValue.text, 0f, 0f).x + 8f);
            float labelWidth = 0f;
            bool showIcon = !max && gemIcon.activeSelf;
            const float labelValueGap = 8f;
            const float valueIconGap = 8f;
            if (multiple)
                width = Mathf.Min(maxPanelWidth, Mathf.Max(width, 540f));
            else if (max)
            {
                costLabel.gameObject.SetActive(false);
                valueWidth = Mathf.Max(1f, costValue.GetPreferredValues(costValue.text, 0f, 0f).x + 12f);
                width = Mathf.Min(maxPanelWidth, Mathf.Max(width, valueWidth + 48f));
                value.sizeDelta = new Vector2(valueWidth, value.sizeDelta.y);
                value.anchoredPosition = new Vector2(0f, normalCostPosition.y);
            }
            else
            {
                label.gameObject.SetActive(true);
                labelWidth = Mathf.Max(1f, costLabel.GetPreferredValues(costLabel.text, 0f, 0f).x + 4f);
                float iconWidth = showIcon ? icon.rect.width : 0f;
                float groupWidth = labelWidth + labelValueGap + valueWidth + (showIcon ? valueIconGap + iconWidth : 0f);
                float maximumGroupWidth = Mathf.Max(1f, maxPanelWidth - 48f);
                if (groupWidth > maximumGroupWidth)
                {
                    float fixedWidth = labelValueGap + (showIcon ? valueIconGap + iconWidth : 0f);
                    float textWidth = Mathf.Max(1f, groupWidth - fixedWidth);
                    float fontScale = Mathf.Min(1f, Mathf.Max(1f, maximumGroupWidth - fixedWidth) / textWidth);
                    costLabel.fontSize = Mathf.Max(5f, normalCostLabelFontSize * fontScale);
                    costValue.fontSize = Mathf.Max(5f, normalCostFontSize * fontScale);
                    labelWidth = Mathf.Max(1f, costLabel.GetPreferredValues(costLabel.text, 0f, 0f).x + 4f);
                    valueWidth = Mathf.Max(1f, costValue.GetPreferredValues(costValue.text, 0f, 0f).x + 8f);
                    groupWidth = labelWidth + labelValueGap + valueWidth + (showIcon ? valueIconGap + iconWidth : 0f);
                }
                if (groupWidth > maximumGroupWidth)
                {
                    float excess = groupWidth - maximumGroupWidth;
                    float valueReduction = Mathf.Min(excess, Mathf.Max(0f, valueWidth - 1f));
                    valueWidth -= valueReduction;
                    labelWidth = Mathf.Max(1f, labelWidth - (excess - valueReduction));
                    groupWidth = labelWidth + labelValueGap + valueWidth + (showIcon ? valueIconGap + iconWidth : 0f);
                }
                width = Mathf.Min(maxPanelWidth, Mathf.Max(width, groupWidth + 48f));

                // Keep the label, amount and optional currency icon centered as one row.
                float cursor = -groupWidth * .5f;
                label.sizeDelta = new Vector2(labelWidth, label.sizeDelta.y);
                label.anchoredPosition = new Vector2(cursor + labelWidth * .5f, normalCostPosition.y);
                cursor += labelWidth + labelValueGap;
                value.sizeDelta = new Vector2(valueWidth, value.sizeDelta.y);
                value.anchoredPosition = new Vector2(cursor + valueWidth * .5f, normalCostPosition.y);
                cursor += valueWidth;
                if (showIcon)
                {
                    cursor += valueIconGap;
                    icon.anchoredPosition = new Vector2(cursor + iconWidth * .5f, normalCostPosition.y);
                }
            }
            // Some faces have a taller line box than the authored price row. Fit the single
            // line after measuring its width, while retaining the row's original position.
            if (!multiple)
            {
                FitPriceHeight(costValue);
                if (!max) FitPriceHeight(costLabel);
            }
            // Keep the before → after comparison together and centered as one text line.
            beforeValue.enableAutoSizing = false;
            beforeValue.fontSize = normalBeforeFontSize;
            beforeValue.fontSizeMin = 5f;
            beforeValue.fontSizeMax = normalBeforeFontSize;
            beforeValue.textWrappingMode = TextWrappingModes.NoWrap;
            beforeValue.overflowMode = TextOverflowModes.Ellipsis;
            float beforeWidth = Mathf.Max(normalBeforeWidth, beforeValue.GetPreferredValues(beforeValue.text, 0f, 0f).x + 16f);
            float effectWidth = beforeWidth + 48f;
            width = Mathf.Min(maxPanelWidth, Mathf.Max(width, effectWidth));
            // The header is top-anchored. Keep the effect and price label at the same
            // distance from it, and reserve a separate footer below the final price row.
            int columns = PriceColumns(width);
            int rows = multiple ? (shownPriceCount + columns - 1) / columns : 0;
            float extraHeight = rows * PriceRowHeight;
            float shift = extraHeight * .5f;
            if (multiple) ArrangeMultipleCosts(width, columns, normalCostPosition.y + shift);
            rankInfo.rectTransform.anchoredPosition = new Vector2(0f, normalRankY - shift);
            float maximumValueWidth = width - 48f;
            beforeValue.enableAutoSizing = beforeWidth > maximumValueWidth;
            beforeWidth = Mathf.Min(beforeWidth, maximumValueWidth);
            beforeValue.rectTransform.sizeDelta = new Vector2(beforeWidth, beforeValue.rectTransform.sizeDelta.y);
            beforeValue.rectTransform.anchoredPosition = new Vector2(0f, normalBeforePosition.y + shift);
            float expansion = width - normalTooltipWidth;
            tooltipPanel.sizeDelta = new Vector2(width, normalTooltipHeight + extraHeight);
            if (effectBand != null)
            {
                effectBand.sizeDelta = new Vector2(normalBandWidth + expansion, effectBand.sizeDelta.y);
                effectBand.anchoredPosition = new Vector2(0f, normalBandY + shift);
            }
            var description = effectDescription.rectTransform;
            float descriptionY = beforeValue.gameObject.activeSelf ? normalDescriptionPosition.y :
                (normalDescriptionPosition.y + normalBeforePosition.y) * .5f;
            description.anchoredPosition = new Vector2(normalDescriptionPosition.x, descriptionY + shift);
            description.sizeDelta = new Vector2(normalDescriptionWidth + expansion, description.sizeDelta.y);
            title.rectTransform.sizeDelta = new Vector2(normalTitleWidth + expansion, title.rectTransform.sizeDelta.y);
        }
        private static void FitPriceHeight(TMP_Text text)
        {
            if (text.preferredHeight <= text.rectTransform.rect.height) return;
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = text.fontSize * .5f;
            text.enableAutoSizing = true;
        }

        private float GetMaximumTooltipWidth()
        {
            if (!(transform is RectTransform viewport) || tooltipPanel == null) return float.MaxValue;
            float scaleX = viewport.InverseTransformVector(tooltipPanel.TransformVector(Vector3.right)).magnitude;
            float scaleY = viewport.InverseTransformVector(tooltipPanel.TransformVector(Vector3.up)).magnitude;
            float swayAllowance = tooltipPanel.rect.height * scaleY * Mathf.Sin(3f * Mathf.Deg2Rad);
            return Mathf.Max(normalTooltipWidth, (viewport.rect.width - 36f - swayAllowance) / Mathf.Max(.01f, scaleX));
        }
        public bool CanPurchase(ResearchTestNode node)
        {
            if (node == null || !node.IsUnlocked || node.definition == null || node.definition.ranks == null ||
                node.rank < 0 || node.rank >= node.definition.MaxRank) return false;
            if (!node.definition.TryValidate(out _)) return false;
            if (!ResearchEffectCalculator.RequiredTargetUnlocked(nodes, node.definition,
                    id => { foreach (var candidate in nodes) if (candidate != null && candidate.placementId == id) return candidate.rank; return 0; })) return false;
            if (!node.TryGetPrice(node.rank, out ResearchPrice price)) return false;
            float discount = progression != null ? progression.ResearchDiscountPercent : 0f;
            for (int i = 0; i < price.Count; i++)
                if (GetCostBalance(price[i].currencyId) < TraitScreenController.ApplyResearchDiscount(price[i].amount, discount)) return false;
            return true;
        }
        public void Purchase(ResearchTestNode node)
        {
            if (node == null || !node.IsUnlocked || node.definition == null || node.definition.ranks == null) return;
            Select(node);
            if (!CanPurchase(node)) return;
            if (!node.TryGetPrice(node.rank, out ResearchPrice price)) return;
            var previouslyVisible = new HashSet<ResearchTestNode>();
            foreach (var item in nodes) if (item != null && item.gameObject.activeSelf) previouslyVisible.Add(item);
            if (progression != null)
            {
                if (!progression.TryPurchaseResearchRank(node.placementId, node.rank, price)) return;
            }
            else for (int i = 0; i < price.Count; i++) SpendPreview(price[i]);
            node.rank++;
            TraitAudioFeedback.PlayUpgrade();
            RefreshWallet();
            RefreshNodes();
            if (Application.isPlaying)
            {
                AnimateNode(node, false);
                foreach (var item in nodes)
                    if (item != null && item.gameObject.activeSelf && !previouslyVisible.Contains(item)) AnimateNode(item, true);
            }
            Select(node);
            AnimateTooltip();
        }
        public void DismissTooltipForNavigation()
        {
            HideEggPrice();
            if (hoveredNode == null) return;
            ResearchTestNode node = hoveredNode;
            SetNodeHover(node, false);
            HideTooltip(node);
        }
        public void RefreshTooltipAfterNavigation()
        {
            if (hoveringEgg && dragonEggNode != null) PositionTooltip(dragonEggNode);
            if (hoveredNode != null && tooltipRoot != null && tooltipRoot.activeSelf)
                PositionTooltip(hoveredNode);
        }
        public void HideTooltip(ResearchTestNode node)
        {
            if (hoveredNode != node) return;
            hoveredNode = null;
            UnbindText();
            StopTooltipAnimation();
            if (tooltipRoot != null) tooltipRoot.SetActive(false);
        }
        private void AnimateTooltip()
        {
            if (!Application.isPlaying || tooltipPanel == null) return;
            StopTooltipAnimation();
            tooltipTween = TooltipSway.Play(tooltipPanel, tooltipBaseRotation);
        }
        private void StopTooltipAnimation()
        {
            tooltipTween?.Kill();
            tooltipTween = null;
            if (tooltipPanel != null) tooltipPanel.localRotation = tooltipBaseRotation;
        }
        private void PositionTooltip(Component node)
        {
            if (tooltipPanel == null || !(transform is RectTransform viewport) ||
                !(node.transform is RectTransform nodeRect) || tooltipPanel.parent == null) return;

            // Measure the node in the viewport, including board zoom and hover scale.
            var corners = new Vector3[4];
            nodeRect.GetWorldCorners(corners);
            Vector2 nodeMin = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 nodeMax = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (Vector3 corner in corners)
            {
                Vector3 point = viewport.InverseTransformPoint(corner);
                nodeMin = Vector2.Min(nodeMin, point);
                nodeMax = Vector2.Max(nodeMax, point);
            }

            // Calculate the real bounds at the authored scale and at both extremes
            // of the tooltip's existing sway animation, relative to its pivot.
            var panelToViewport = viewport.worldToLocalMatrix * tooltipPanel.parent.localToWorldMatrix;
            Rect panelRect = tooltipPanel.rect;
            Vector2 minOffset = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 maxOffset = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (float angle in new[] { -3f, 0f, 3f })
            {
                var matrix = panelToViewport * Matrix4x4.TRS(Vector3.zero,
                    tooltipBaseRotation * Quaternion.Euler(0f, 0f, angle), tooltipPanel.localScale);
                foreach (Vector2 point in new[] { panelRect.min, new Vector2(panelRect.xMin, panelRect.yMax),
                             panelRect.max, new Vector2(panelRect.xMax, panelRect.yMin) })
                {
                    Vector3 offset = matrix.MultiplyVector(point);
                    minOffset = Vector2.Min(minOffset, offset);
                    maxOffset = Vector2.Max(maxOffset, offset);
                }
            }

            const float margin = 18f;
            const float gap = 18f;
            Rect bounds = viewport.rect;
            float minX = bounds.xMin + margin - minOffset.x;
            float maxX = bounds.xMax - margin - maxOffset.x;
            float minY = bounds.yMin + margin - minOffset.y;
            float maxY = bounds.yMax - margin - maxOffset.y;
            float Clamp(float value, float min, float max) => min <= max ? Mathf.Clamp(value, min, max) : (min + max) * .5f;
            float centerX = (nodeMin.x + nodeMax.x - minOffset.x - maxOffset.x) * .5f;
            float centerY = (nodeMin.y + nodeMax.y - minOffset.y - maxOffset.y) * .5f;
            float right = nodeMax.x + gap - minOffset.x;
            float left = nodeMin.x - gap - maxOffset.x;
            float above = nodeMax.y + gap - minOffset.y;
            float below = nodeMin.y - gap - maxOffset.y;
            Vector2 pivot;
            if (right <= maxX && right >= minX)
                pivot = new Vector2(right, Clamp(centerY, minY, maxY));
            else if (left >= minX && left <= maxX)
                pivot = new Vector2(left, Clamp(centerY, minY, maxY));
            else if (above <= maxY && above >= minY)
                pivot = new Vector2(Clamp(centerX, minX, maxX), above);
            else if (below >= minY && below <= maxY)
                pivot = new Vector2(Clamp(centerX, minX, maxX), below);
            else
            {
                // If no side can fit, keep as much of the tooltip on screen as possible.
                float side = bounds.xMax - nodeMax.x >= nodeMin.x - bounds.xMin ? right : left;
                pivot = new Vector2(Clamp(side, minX, maxX), Clamp(centerY, minY, maxY));
            }
            Vector3 local = tooltipPanel.parent.InverseTransformPoint(viewport.TransformPoint(pivot));
            tooltipPanel.localPosition = new Vector3(local.x, local.y, tooltipPanel.localPosition.z);
        }
        public void SetNodeHover(ResearchTestNode node, bool hovered)
        {
            if (node == null || !Application.isPlaying) return;
            if (hovered) hoveredNodes.Add(node); else hoveredNodes.Remove(node);
            KillAnimation(node);
            Vector3 basis = GetBaseScale(node);
            animations[node] = node.transform.DOScale(basis * (hovered ? hoverScale : 1f), hoverDuration)
                .SetEase(Ease.OutCubic).SetUpdate(true).SetRecyclable(false);
        }
        internal Vector3 GetBaseScale(ResearchTestNode node)
        {
            if (!baseScales.TryGetValue(node, out Vector3 basis))
            {
                basis = node.transform.localScale;
                baseScales[node] = basis;
            }
            return basis;
        }
        private void KillAnimation(ResearchTestNode node)
        {
            if (animations.TryGetValue(node, out Tween tween))
            {
                tween?.Kill();
                animations.Remove(node);
            }
        }
        public void ResetNodeVisual(ResearchTestNode node)
        {
            if (node == null) return;
            KillAnimation(node);
            hoveredNodes.Remove(node);
            if (baseScales.TryGetValue(node, out Vector3 basis)) node.transform.localScale = basis;
            HideTooltip(node);
        }
        private void AnimateNode(ResearchTestNode node, bool reveal)
        {
            KillAnimation(node);
            Vector3 basis = GetBaseScale(node);
            if (reveal) node.transform.localScale = basis * .65f;
            float peak = reveal ? 1.1f : 1.18f;
            float duration = reveal ? .3f : .25f;
            float destination = hoveredNodes.Contains(node) ? hoverScale : 1f;
            var sequence = DOTween.Sequence().SetUpdate(true).SetRecyclable(false);
            if (!reveal) sequence.Append(node.transform.DOScale(basis * .82f, .09f).SetEase(Ease.InCubic));
            sequence.Append(node.transform.DOScale(basis * peak, duration * .5f).SetEase(Ease.OutCubic))
                .Append(node.transform.DOScale(basis * destination, duration * .5f).SetEase(Ease.OutCubic));
            animations[node] = sequence;
        }
        private void OnEnable() => LocalizationCatalog.Changed += RefreshTooltipLanguage;

        private void RefreshTooltipLanguage()
        {
            if (hoveringEgg && dragonEggNode != null) RefreshEggText();
            if (hoveredNode == null || hoveredNode.definition == null) return;
            if (hoveredNode.definition.presentation.valueDisplay == ResearchValueDisplay.Seconds)
                Select(hoveredNode);
            else
            {
                UpdateDescriptionText();
                RefreshTextLayout();
            }
        }

        private void OnDisable()
        {
            LocalizationCatalog.Changed -= RefreshTooltipLanguage;
            UnbindText();
            foreach (var entry in animations)
            {
                entry.Value?.Kill();
                if (entry.Key != null && baseScales.TryGetValue(entry.Key, out Vector3 basis))
                    entry.Key.transform.localScale = basis;
            }
            animations.Clear();
            hoveredNodes.Clear();
            hoveringEgg = false;
            StopTooltipAnimation();
            hoveredNode = null;
            if (tooltipRoot != null) tooltipRoot.SetActive(false);
        }
        private static string Format(ResearchValueDisplay format, float delta)
        {
            switch (format)
            {
                case ResearchValueDisplay.Number: return delta >= 1000f ? CompactAmount.Format((long)delta) : delta.ToString("0.##", Invariant);
                case ResearchValueDisplay.Seconds:
                    string unit = LocalizationCatalog.Get("ui.unit.seconds.suffix", "초");
                    return delta.ToString("0.##", Invariant) + unit;
                case ResearchValueDisplay.PercentPoints: return delta.ToString("0.00", Invariant) + "%";
                case ResearchValueDisplay.FractionPercent: return (delta * 100f).ToString("0.00", Invariant) + "%";
                case ResearchValueDisplay.RadiusRatio: return (delta / GameInformation.BaseAttackRadiusWorldUnits).ToString("0.##", Invariant);
                case ResearchValueDisplay.RadiusPercent: return ResearchDefinition.FormatRadiusPercent(delta);
                default: return "—";
            }
        }
        private void BindText(string key)
        {
            if (boundTextKey == key) return;
            UnbindText();
            boundTextKey = key;
            title.text = "";
            effectDescription.text = "";
            localizedTitle = new LocalizedString("Research", key + ".title") { FallbackState = FallbackBehavior.UseFallback };
            localizedDescription = new LocalizedString("Research", key + ".description") { FallbackState = FallbackBehavior.UseFallback };
            localizedCostLabel = NewTooltipString("cost");
            localizedFree = NewTooltipString("free");
            localizedMax = NewTooltipString("max");
            localizedUnlocked = NewTooltipString("unlocked");
            localizedTitle.StringChanged += SetLocalizedTitle;
            localizedDescription.StringChanged += SetLocalizedDescription;
            localizedCostLabel.StringChanged += SetLocalizedCostLabel;
            localizedFree.StringChanged += SetLocalizedFree;
            localizedMax.StringChanged += SetLocalizedMax;
            localizedUnlocked.StringChanged += SetLocalizedUnlocked;
        }
        private static LocalizedString NewTooltipString(string key) =>
            new LocalizedString("Research", "research.tooltip." + key) { FallbackState = FallbackBehavior.UseFallback };
        private void SetLocalizedTitle(string value)
        {
            string name = (value ?? string.Empty).Trim();
            // The full-width Roman numeral already supplies its own side bearings.
            if (name.Length > 1 && name[^1] >= 'Ⅰ' && name[^1] <= 'Ⅻ')
                name = name[..^1].TrimEnd() + name[^1];
            title.text = name;
            RefreshTextLayout();
        }
        private void SetLocalizedDescription(string value)
        {
            descriptionText = (value ?? string.Empty).Trim().TrimEnd('.', '。', ':', '：').TrimEnd();
            UpdateDescriptionText();
            RefreshTextLayout();
        }
        private void UpdateDescriptionText()
        {
            bool descriptionOnly = hoveredNode?.definition != null && hoveredNode.definition.UsesUnlockPresentation;
            string language = LocalizationCatalog.Language;
            string separator = language == "ja" || language.StartsWith("zh-", StringComparison.Ordinal) ? "：" : " :";
            effectDescription.text = descriptionOnly || descriptionText.Length == 0 ? descriptionText : descriptionText + separator;
        }
        private void SetLocalizedCostLabel(string value)
        {
            string label = (value ?? string.Empty).Trim();
            costLabel.text = label;
            RefreshTextLayout();
        }
        private void SetLocalizedFree(string value) { freeText = value; RefreshCostText(); }
        private void SetLocalizedMax(string value) { maxText = value; RefreshCostText(); }
        private void SetLocalizedUnlocked(string value) { unlockedText = value; RefreshCostText(); }
        private void RefreshCostText()
        {
            if (hoveredNode == null || hoveredNode.definition == null) return;
            var d = hoveredNode.definition;
            bool max = hoveredNode.rank >= d.MaxRank;
            UpdateCostDisplay(hoveredNode, max);
            RefreshTextLayout();
        }
        private void RefreshTextLayout()
        {
            if (hoveredNode == null || tooltipPanel == null) return;
            ResizeCostLayout(hoveredNode.rank >= hoveredNode.definition.MaxRank);
            PositionTooltip(hoveredNode);
        }
        private void UnbindText()
        {
            if (localizedTitle != null) { localizedTitle.StringChanged -= SetLocalizedTitle; ((System.IDisposable)localizedTitle).Dispose(); }
            if (localizedDescription != null) { localizedDescription.StringChanged -= SetLocalizedDescription; ((System.IDisposable)localizedDescription).Dispose(); }
            if (localizedCostLabel != null) { localizedCostLabel.StringChanged -= SetLocalizedCostLabel; ((System.IDisposable)localizedCostLabel).Dispose(); }
            if (localizedFree != null) { localizedFree.StringChanged -= SetLocalizedFree; ((System.IDisposable)localizedFree).Dispose(); }
            if (localizedMax != null) { localizedMax.StringChanged -= SetLocalizedMax; ((System.IDisposable)localizedMax).Dispose(); }
            if (localizedUnlocked != null) { localizedUnlocked.StringChanged -= SetLocalizedUnlocked; ((System.IDisposable)localizedUnlocked).Dispose(); }
            localizedTitle = localizedDescription = null;
            localizedCostLabel = localizedFree = localizedMax = localizedUnlocked = null;
            freeText = maxText = unlockedText = descriptionText = "";
            boundTextKey = null;
        }
    }
}
