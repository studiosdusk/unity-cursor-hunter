using System;
using System.Globalization;
using CursorHunter.Data;
using CursorHunter.Progression.ResearchPrototype;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CursorHunter.Progression
{
    public sealed class PetCollectionScreen : MonoBehaviour
    {
        [SerializeField] private TraitScreenController progression;
        [SerializeField] private ResearchTestMap research;
        [SerializeField] private GameObject backdrop;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Sprite panelFrame;
        [SerializeField] private Sprite actionFrame;
        [SerializeField] private Sprite shadowSprite;
        [SerializeField] private Material spineMaterial;

        private TextMeshProUGUI title, statsTitle, atk, speed, atkLabel, speedLabel, status, actionLabel;
        private TextMeshProUGUI[] wallet;
        private readonly RectTransform[] priceRows = new RectTransform[2];
        private readonly RectTransform[] costs = new RectTransform[PetDefinition.Currencies.Count];
        private readonly TextMeshProUGUI[] amounts = new TextMeshProUGUI[PetDefinition.Currencies.Count];
        private Button previous, next, action;
        private RectTransform stage;
        private SkeletonGraphic model;
        private Image shadow;
        private PetDefinition displayed;
        private int index;
        private Vector2 modelCenter;
        private Vector2 lastSize;
        public event Action EggResearchRequested;

        private static Color Navy => new Color(.08f, .16f, .25f, .96f);
        private static Color Muted => new Color(.74f, .83f, .91f);
        private static string L(string key, string ko) => LocalizationCatalog.Get("ui.pets." + key, ko);

        private void Awake()
        {
            Instantiate(backdrop, transform, false);
            wallet = research.CopyWallet(transform);
            var gallery = Area("Pet gallery", transform, .29f, .17f, .695f, .77f);
            shadow = Box("Ground shadow", gallery, .33f, .075f, .67f, .17f, shadowSprite, Color.black, false).GetComponent<Image>();
            shadow.preserveAspect = false;
            stage = Area("Preview", gallery, .12f, .12f, .88f, .85f);
            title = Text("Name", gallery, .07f, .84f, .93f, .98f, 46, Color.white);
            previous = MakeArrow("Previous pet", gallery, .01f, .14f, "◀");
            next = MakeArrow("Next pet", gallery, .86f, .99f, "▶");
            previous.onClick.AddListener(() => Browse(-1));
            next.onClick.AddListener(() => Browse(1));

            var panel = Box("Pet details", transform, .71f, .30f, .976f, .74f, panelFrame, Navy);
            statsTitle = Text("Stats heading", panel, .06f, .84f, .94f, .97f, 35, Color.white);
            atkLabel = Text("Attack label", panel, .07f, .73f, .53f, .83f, 29, Muted);
            speedLabel = Text("Speed label", panel, .07f, .62f, .53f, .72f, 29, Muted);
            atk = Text("Attack", panel, .54f, .73f, .94f, .83f, 35, Color.white);
            speed = Text("Attack speed", panel, .53f, .62f, .94f, .72f, 29, Color.white);
            status = Text("Status", panel, .06f, .50f, .94f, .60f, 29, Color.white);
            atkLabel.alignment = speedLabel.alignment = TextAlignmentOptions.MidlineLeft;
            atk.alignment = speed.alignment = TextAlignmentOptions.MidlineRight;
            BuildAction(panel);
        }

        private void BuildAction(Transform panel)
        {
            var actionRect = Box("Pet action", panel, .06f, .07f, .94f, .36f, actionFrame, Color.white);
            var face = actionRect.GetComponent<Image>();
            face.raycastTarget = true;
            face.pixelsPerUnitMultiplier = 1.6f;
            action = actionRect.gameObject.AddComponent<Button>();
            action.targetGraphic = face;
            var colors = action.colors;
            colors.normalColor = new Color(.24f, .88f, .69f);
            colors.highlightedColor = colors.selectedColor = new Color(.42f, .98f, .79f);
            colors.pressedColor = new Color(.14f, .71f, .57f);
            colors.disabledColor = new Color(.26f, .36f, .47f);
            colors.fadeDuration = .08f;
            action.colors = colors;
            action.onClick.AddListener(Activate);

            var stack = action.gameObject.AddComponent<VerticalLayoutGroup>();
            stack.padding = new RectOffset(12, 12, 0, 6);
            stack.childAlignment = TextAnchor.MiddleCenter;
            stack.childControlWidth = stack.childControlHeight = true;
            stack.childForceExpandHeight = false;
            stack.spacing = 5f;
            actionLabel = Text("Label", actionRect, 0, 0, 1, 1, 34, Navy);
            actionLabel.textWrappingMode = TextWrappingModes.NoWrap;
            for (int i = 0; i < priceRows.Length; i++)
                priceRows[i] = Row("Price line " + (i + 1), actionRect, 14f);

            var icons = GemstoneIconCatalog.LoadDefault();
            for (int i = 0; i < costs.Length; i++)
            {
                var cell = Row("Price " + PetDefinition.Currencies[i], priceRows[i / 3], 5f);
                costs[i] = cell;
                var icon = Box("Gem", cell, 0, 0, 1, 1, icons.GetIcon(PetDefinition.Currencies[i]), Color.white, false);
                var size = icon.gameObject.AddComponent<LayoutElement>();
                size.minWidth = 20f;
                size.preferredWidth = size.preferredHeight = 52f;
                amounts[i] = Text("Amount", cell, 0, 0, 1, 1, 32, Navy);
                amounts[i].fontStyle = FontStyles.Bold;
                amounts[i].textWrappingMode = TextWrappingModes.NoWrap;
            }
        }

        private void OnEnable()
        {
            var owned = progression.EquippedPet;
            index = owned != null ? owned.order - 1 : 0;
            progression.PetStateChanged += Refresh;
            progression.TraitCardStateChanged += Refresh;
            LocalizationCatalog.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            progression.PetStateChanged -= Refresh;
            progression.TraitCardStateChanged -= Refresh;
            LocalizationCatalog.Changed -= Refresh;
        }

        private void Browse(int step)
        {
            index = Mathf.Clamp(index + step, 0, PetDefinition.Catalog.Count - 1);
            var pet = PetDefinition.Catalog[index];
            if (progression.OwnsPet(pet.stableId)) progression.TryEquipPet(pet);
            Refresh();
        }

        private void Activate()
        {
            var pet = PetDefinition.Catalog[index];
            if (progression.OwnsPet(pet.stableId)) progression.TryEquipPet(pet);
            else if (pet.IsDragon) EggResearchRequested?.Invoke();
            else progression.TryPurchasePet(pet);
            Refresh();
        }

        private void Refresh()
        {
            var pet = PetDefinition.Catalog[index];
            bool owned = progression.OwnsPet(pet.stableId);
            bool equipped = progression.EquippedPet == pet;
            bool available = !owned && progression.CanPurchasePet(pet);
            title.text = pet.DisplayName;
            statsTitle.text = L("stats", "펫 능력치");
            atkLabel.text = L("attack", "공격력");
            speedLabel.text = L("speed", "공격 속도");
            atk.text = pet.damage.ToString();
            speed.text = string.Format(L("interval", "{0}초마다"), pet.attackInterval.ToString("0.##", CultureInfo.InvariantCulture));
            previous.interactable = index > 0;
            next.interactable = index + 1 < PetDefinition.Catalog.Count;
            if (owned)
            {
                status.text = L("owned", "보유 중");
                actionLabel.text = equipped ? L("equipped", "동행 중") : L("equip", "동행하기");
                action.interactable = !equipped;
            }
            else if (pet.IsDragon)
            {
                status.text = progression.HasFieldEgg ? L("egg_in_field", "일반 필드에서 알을 깨세요") :
                    L("egg_condition", "모든 연구를 마치면 알이 열립니다");
                actionLabel.text = L("egg_research", "알 연구 보기");
                action.interactable = !progression.HasFieldEgg && progression.AllResearchMastered;
            }
            else
            {
                bool needsPrevious = index > 0 && !progression.OwnsPet(PetDefinition.Catalog[index - 1].stableId);
                status.text = needsPrevious ? string.Format(L("previous", "{0} 먼저 영입"), PetDefinition.Catalog[index - 1].DisplayName) :
                    available ? string.Empty : L("short", "잼스톤 부족");
                action.interactable = available;
            }
            RefreshPrice(pet, owned);
            research.RefreshWalletCopy(wallet);
            if (displayed != pet) CreatePreview(pet);
            model.color = owned ? Color.white : Color.black;
        }

        private void CreatePreview(PetDefinition pet)
        {
            displayed = pet;
            if (model != null) { model.gameObject.SetActive(false); Destroy(model.gameObject); }
            var visual = SkeletonGraphic.NewSkeletonGraphicGameObject(pet.skeleton, stage, spineMaterial);
            model = visual.skeletonRenderer;
            model.raycastTarget = false;
            visual.skeletonAnimation.AnimationState.SetAnimation(0, "Idle", true);
            // The preview casts its shadow on the ground, independently of the floating rig.
            var shadowSlot = model.Skeleton.FindSlot("Shadow");
            if (shadowSlot != null) shadowSlot.Pose.Attachment = null;
            lastSize = Vector2.zero;
        }

        private void RefreshPrice(PetDefinition pet, bool owned)
        {
            int count = owned || pet.IsDragon ? 0 : pet.price.Length;
            int columns = count > 3 ? (count + 1) / 2 : 3;
            action.image.rectTransform.anchorMax = new Vector2(.94f, count > 3 ? .42f : .36f);
            actionLabel.gameObject.SetActive(count == 0);
            Color ink = action.interactable ? Navy : Color.white;
            actionLabel.color = ink;
            priceRows[0].gameObject.SetActive(count > 0);
            priceRows[1].gameObject.SetActive(count > 3);
            for (int i = 0; i < costs.Length; i++)
            {
                var cell = costs[i];
                cell.gameObject.SetActive(i < count);
                if (i >= count) continue;
                var row = priceRows[i / columns];
                if (cell.parent != row) cell.SetParent(row, false);
                cell.SetSiblingIndex(i % columns);
                amounts[i].text = pet.price[i].ToString("N0", CultureInfo.InvariantCulture);
                amounts[i].fontSizeMax = count <= 2 ? 48 : 32;
                amounts[i].color = progression.GetResearchGemstoneBalance(i) < pet.price[i]
                    ? new Color(1f, .71f, .64f) : ink;
            }
        }

        private void LateUpdate()
        {
            if (model == null) return;
            Vector2 size = stage.rect.size;
            if (size != lastSize && size.x > 0 && size.y > 0)
            {
                lastSize = size;
                var data = displayed.skeleton.GetSkeletonData(false);
                float fit = Mathf.Min(size.x / data.Width, size.y / data.Height) * .85f;
                float ppu = model.canvas.referencePixelsPerUnit;
                model.rectTransform.localScale = Vector3.one * (fit / (displayed.skeleton.scale * ppu));
                modelCenter = -new Vector2(data.X + data.Width * .5f, data.Y + data.Height * .5f) * fit;
            }
            const float period = 2.4f;
            float wave = Mathf.Sin(Time.unscaledTime * (2f * Mathf.PI / period));
            float lift = (wave + 1f) * .5f;
            model.rectTransform.anchoredPosition = modelCenter + Vector2.up * (wave * size.y * .065f);
            shadow.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, .72f, lift);
            shadow.color = new Color(0, 0, 0, Mathf.Lerp(.28f, .12f, lift));
        }

        private static RectTransform Area(string name, Transform parent, float x, float y, float right, float top)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(x, y);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static RectTransform Row(string name, Transform parent, float spacing)
        {
            var rect = Area(name, parent, 0, 0, 1, 1);
            var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            layout.spacing = spacing;
            return rect;
        }

        private RectTransform Box(string name, Transform parent, float x, float y, float right, float top,
            Sprite sprite, Color color, bool sliced = true)
        {
            var rect = Area(name, parent, x, y, right, top);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.preserveAspect = !sliced;
            return rect;
        }

        private TextMeshProUGUI Text(string name, Transform parent, float x, float y, float right, float top, float points, Color color)
        {
            var label = Area(name, parent, x, y, right, top).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.enableAutoSizing = true;
            label.fontSizeMin = 14;
            label.fontSizeMax = points;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }

        private Button MakeArrow(string name, Transform parent, float x, float right, string symbol)
        {
            var rect = Area(name, parent, x, .36f, right, .57f);
            var hitArea = rect.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;
            var label = Text("Label", rect, .04f, .06f, .96f, .94f, 46, Color.white);
            label.text = symbol;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = label;
            var colors = button.colors;
            colors.highlightedColor = colors.selectedColor = new Color(1f, .88f, .62f);
            colors.pressedColor = new Color(.69f, .84f, 1f);
            colors.disabledColor = new Color(.68f, .75f, .82f);
            button.colors = colors;
            return button;
        }
    }
}
