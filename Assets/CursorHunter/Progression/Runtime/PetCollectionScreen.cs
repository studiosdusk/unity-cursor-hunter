using System;
using System.Collections.Generic;
using System.Globalization;
using CursorHunter.Audio;
using CursorHunter.Data;
using CursorHunter.Contracts;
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
        [SerializeField] private Sprite discoveryConfirmFrame;
        [SerializeField] private Sprite lockIcon;
        [SerializeField] private Sprite shadowSprite;
        [SerializeField] private Material spineMaterial;

        private TextMeshProUGUI targetsLabel, targets, movementLabel, movement;
        private TextMeshProUGUI title, statsTitle, atk, speed, atkLabel, speedLabel, status, actionLabel;
        private TextMeshProUGUI[] wallet;
        private readonly RectTransform[] priceRows = new RectTransform[2];
        private readonly RectTransform[] costs = new RectTransform[PetDefinition.Currencies.Count];
        private readonly TextMeshProUGUI[] amounts = new TextMeshProUGUI[PetDefinition.Currencies.Count];
        private readonly Dictionary<SkeletonDataAsset, Rect> idleBounds = new Dictionary<SkeletonDataAsset, Rect>();
        private Button previous, next, action;
        private RectTransform gallery, stage, details, stats, padlock;
        private DiscoveryCelebration purchase;
        private TMP_Text purchaseName;
        private SkeletonGraphic model;
        private Image shadow;
        private PetDefinition displayed;
        private int index = -1;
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
            gallery = Area("Pet gallery", transform, .29f, .17f, .695f, .77f);
            shadow = Box("Ground shadow", gallery, .5f, .145f, .5f, .145f, shadowSprite, Color.black, false).GetComponent<Image>();
            shadow.preserveAspect = false;
            // Reserve a separate name row above the full range of the idle animation.
            stage = Area("Preview", gallery, .12f, .12f, .88f, .835f);
            title = Text("Name", gallery, .07f, .91f, .93f, 1.03f, 46, Color.white);
            previous = MakeArrow("Previous pet", gallery, .01f, .14f, "◀");
            next = MakeArrow("Next pet", gallery, .86f, .99f, "▶");
            previous.onClick.AddListener(() => Browse(-1));
            next.onClick.AddListener(() => Browse(1));

            details = Box("Pet details", transform, .71f, .30f, .976f, .74f, panelFrame, Navy);
            padlock = Box("Icon_Lock", details, .30f, .30f, .70f, .70f, lockIcon, Color.white, false);
            stats = Area("Stats", details, 0f, .44f, 1f, 1f);
            statsTitle = Text("Stats heading", stats, .06f, .79f, .94f, .98f, 35, Color.white);
            void StatRow(string label, string name, float bottom, out TextMeshProUGUI caption, out TextMeshProUGUI value)
            {
                caption = Text(label, stats, .07f, bottom, .52f, bottom + .175f, 29, Muted);
                value = Text(name, stats, .52f, bottom, .94f, bottom + .175f, 29, Color.white);
                caption.alignment = TextAlignmentOptions.MidlineLeft;
                value.alignment = TextAlignmentOptions.MidlineRight;
            }
            StatRow("Attack label", "Attack", .59f, out atkLabel, out atk);
            StatRow("Speed label", "Attack speed", .40f, out speedLabel, out speed);
            StatRow("Targets label", "Targets", .21f, out targetsLabel, out targets);
            StatRow("Movement label", "Movement", .02f, out movementLabel, out movement);
            movement.rectTransform.pivot = new Vector2(1f, .5f);
            status = Text("Status", details, .04f, .36f, .96f, .44f, 27, Color.white);
            BuildAction(details);
            LocalizedUiFont.BindScreen(gameObject);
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
            // Reopening the shop must preserve a preview, including a not-yet-owned pet.
            if (index < 0) index = (progression.EquippedPet?.order ?? 1) - 1;
            progression.PetStateChanged += Refresh;
            progression.TraitCardStateChanged += Refresh;
            LocalizationCatalog.Changed += Refresh;
            Refresh();
            if (progression.DragonCreditsPending) ShowCredits();
        }

        private void OnDisable()
        {
            ClosePurchase();
            progression.PetStateChanged -= Refresh;
            progression.TraitCardStateChanged -= Refresh;
            LocalizationCatalog.Changed -= Refresh;
        }

        private void Browse(int step)
        {
            if (purchase != null) return;
            index = Mathf.Clamp(index + step, 0, PetDefinition.Catalog.Count - 1);
            var pet = PetDefinition.Catalog[index];
            if (progression.OwnsPet(pet.stableId)) progression.TryEquipPet(pet);
            Refresh();
        }

        private void Activate()
        {
            if (purchase != null || !action.isActiveAndEnabled || !action.interactable) return;
            var pet = PetDefinition.Catalog[index];
            if (pet.IsDragon && !progression.EggBroken) EggResearchRequested?.Invoke();
            else if (progression.TryPurchasePet(pet)) ShowPurchase(pet);
            Refresh();
        }

        private void ShowPurchase(PetDefinition pet)
        {
            // The tabs and battle buttons are siblings of the pet screen. Cover them as well.
            purchase = new DiscoveryCelebration((RectTransform)transform.parent, "PetDiscovery", progression, font,
                awardCenterY: -.065f);
            gallery.gameObject.SetActive(false);
            var panel = purchase.Panel;
            Vector2 size = panel.sizeDelta;
            Vector2 center = purchase.AwardCenter;
            float diameter = Mathf.Min(size.x * .68f, size.y * .54f);
            purchase.AddHalo("PetHalo", panel, center, diameter);
            var holder = DiscoveryCelebration.Place("PetAward", panel, center, Vector2.one * diameter);
            var awarded = CreateModel(pet, holder);
            awarded.color = Color.white;
            FitModel(awarded, pet, holder.sizeDelta);

            var heading = purchase.AddText("PetDiscoveryTitle", panel, string.Empty, Vector2.up * (size.y * .40f),
                new Vector2(size.x * .9f, size.y * .16f), 90f);
            heading.gameObject.AddComponent<LocalizedTmpLabel>().Bind("ui.pets.obtained", "펫 획득!");
            purchaseName = purchase.AddText("Name", panel, pet.DisplayName, Vector2.up * (size.y * .245f),
                new Vector2(size.x * .9f, size.y * .12f), 64f);
            var confirm = purchase.AddConfirm("PetDiscoveryConfirm", discoveryConfirmFrame, string.Empty, ConfirmPurchase);
            confirm.GetComponentInChildren<TMP_Text>().gameObject.AddComponent<LocalizedTmpLabel>().Bind("ui.result.confirm", "확인");
            confirm.navigation = new Navigation { mode = Navigation.Mode.None };
            confirm.Select();
            SoundEffects.Play(SoundCue.PetAcquired, 0.34f, owner: this);
        }

        private void ConfirmPurchase()
        {
            ClosePurchase();
            if (progression.DragonCreditsPending) ShowCredits();
        }

        private void ShowCredits()
        {
            if (purchase != null) return;
            gallery.gameObject.SetActive(false);
            purchase = new DiscoveryCelebration((RectTransform)transform.parent, "Ending", progression, font);
            var panel = purchase.Panel;
            var size = panel.sizeDelta;
            var roll = Area("Credits", panel, .04f, .21f, .96f, 1f);
            roll.gameObject.AddComponent<RectMask2D>();
            var content = Area("Scroll", roll, 0, 0, 1, 1);
            Text("Game", content, 0, .72f, 1, .94f, 76, Color.white).text = "Cursor Hunter";
            LocalizedTmpLabel.Attach(Text("By", content, 0, .51f, 1, .61f, 31, Muted), "ui.pets.created_by", "제작");
            Text("Studio", content, 0, .34f, 1, .51f, 52, Color.white).text = "Dusk Studios";
            LocalizedTmpLabel.Attach(Text("Thanks", content, 0, .08f, 1, .24f, 38, Color.white),
                "ui.pets.thanks", "함께 모험해 주셔서 감사합니다");
            var confirm = purchase.AddConfirm("EndingConfirm", discoveryConfirmFrame, string.Empty, () =>
            {
                if (progression.TryCompleteDragonCredits()) ClosePurchase();
            });
            confirm.GetComponentInChildren<TMP_Text>().gameObject.AddComponent<LocalizedTmpLabel>().Bind("ui.result.confirm", "확인");
            confirm.Select();
            StartCoroutine(ScrollCredits(purchase, content, size.y * .79f));
        }

        private System.Collections.IEnumerator ScrollCredits(DiscoveryCelebration ending, RectTransform content, float height)
        {
            for (float time = 0; time < 4.5f && purchase == ending; time += Time.unscaledDeltaTime)
            {
                content.anchoredPosition = Vector2.down * (height * (1f - Mathf.SmoothStep(0, 1, time / 4.5f)));
                yield return null;
            }
            if (purchase == ending) content.anchoredPosition = Vector2.zero;
        }

        private void ClosePurchase()
        {
            if (purchase == null) return;
            SoundEffects.StopOwner(this);
            purchase.Close();
            purchase = null;
            purchaseName = null;
            gallery.gameObject.SetActive(true);
        }

        private void Refresh()
        {
            var pet = PetDefinition.Catalog[index];
            bool owned = progression.OwnsPet(pet.stableId);
            // Browsing an earlier companion must not move the shop's unlock boundary.
            bool secret = pet.IsDragon && !progression.EggBroken;
            bool locked = !pet.IsDragon && !owned && index > 0 && !progression.OwnsPet(PetDefinition.Catalog[index - 1].stableId);
            title.text = locked || secret ? "XXX" : pet.DisplayName;
            if (purchaseName != null) purchaseName.text = pet.DisplayName;
            previous.interactable = index > 0;
            next.interactable = index + 1 < PetDefinition.Catalog.Count;
            research.RefreshWalletCopy(wallet);
            if (displayed != pet) CreatePreview(pet);
            model.color = owned ? Color.white : Color.black;

            bool shortcut = secret && progression.AllShopPetsOwned && progression.AllResearchMastered && !progression.EggResearched;
            bool offer = shortcut || (!locked && !secret && !owned);
            bool twoRows = offer && !pet.IsDragon && pet.price.Length > 3;
            bool shortOfGems = offer && !pet.IsDragon && !progression.CanPurchasePet(pet);
            // Reserve separate bands, including the two-row price and its insufficient funds hint.
            float buttonTop = twoRows ? .345f : .255f;
            float statsBottom = offer ? buttonTop + (shortOfGems ? .115f : .025f) : .06f;
            details.anchorMin = new Vector2(.71f, offer ? .235f : .35f);
            details.anchorMax = new Vector2(.976f, offer ? .805f : .69f);
            stats.anchorMin = new Vector2(0f, statsBottom);
            stats.anchorMax = new Vector2(1f, .96f);
            bool hideStats = locked || (pet.IsDragon && !owned);
            padlock.anchorMin = new Vector2(.30f, offer ? .40f : .30f);
            padlock.anchorMax = new Vector2(.70f, offer ? .80f : .70f);
            padlock.gameObject.SetActive(hideStats);
            stats.gameObject.SetActive(!hideStats);
            action.image.rectTransform.anchorMax = new Vector2(.94f, buttonTop);
            status.rectTransform.anchorMin = new Vector2(.04f, buttonTop + .008f);
            status.rectTransform.anchorMax = new Vector2(.96f, buttonTop + .106f);
            status.gameObject.SetActive(shortOfGems);
            action.gameObject.SetActive(offer);
            if (!offer)
                foreach (var row in priceRows) row.gameObject.SetActive(false);
            action.interactable = shortcut || (offer && progression.CanPurchasePet(pet));
            if (offer)
            {
                status.text = shortOfGems ? L("short", "잼스톤 부족") : string.Empty;
                if (pet.IsDragon) actionLabel.text = shortcut
                    ? L("egg_research", "알 연구 보기") : L("tame", "길들이기");
                RefreshPrice(pet);
            }
            if (hideStats) return;

            statsTitle.text = L("stats", "펫 능력치");
            atkLabel.text = L("attack", "공격력");
            speedLabel.text = L("speed", "공격 속도");
            atk.text = CompactAmount.Format(pet.damage);
            speed.text = string.Format(L("interval", "{0}초마다"), pet.attackInterval.ToString("0.##", CultureInfo.InvariantCulture));
            targetsLabel.text = L("targets", "공격 대상");
            targets.text = pet.targetCount.ToString();
            movementLabel.text = L("movement", "이동 속도");
            // The infinity glyph has a much smaller ink height than the digits in this font.
            movement.rectTransform.localScale = Vector3.one * (pet.teleports ? 2f : 1f);
            movement.text = pet.teleports ? "∞" : pet.moveSpeed.ToString("0.0", CultureInfo.InvariantCulture);
        }

        private void CreatePreview(PetDefinition pet)
        {
            displayed = pet;
            if (model != null) { model.gameObject.SetActive(false); Destroy(model.gameObject); }
            model = CreateModel(pet, stage);
            lastSize = Vector2.zero;
        }

        private SkeletonGraphic CreateModel(PetDefinition pet, RectTransform parent)
        {
            var visual = SkeletonGraphic.NewSkeletonGraphicGameObject(pet.skeleton, parent, spineMaterial);
            var graphic = visual.skeletonRenderer;
            graphic.raycastTarget = false;
            visual.skeletonAnimation.UnscaledTime = true;
            // Finish pose changes before Spine builds the UI mesh, even on a tab switch.
            visual.skeletonAnimation.UpdateTiming = UpdateTiming.InLateUpdate;
            visual.skeletonAnimation.AnimationState.SetAnimation(0, "Idle", true);
            graphic.UpdateComplete += HideRigShadow;
            HideRigShadow(graphic);
            return graphic;
        }

        // Spine can restore the setup pose after the tab is reopened or the rig is rebuilt.
        private static void HideRigShadow(ISkeletonRenderer renderer)
        {
            var slot = renderer.Skeleton.FindSlot("Shadow");
            if (slot != null) slot.AppliedPose.Attachment = null;
        }

        private void RefreshPrice(PetDefinition pet)
        {
            int count = pet.IsDragon ? 0 : pet.price.Length;
            int columns = count > 3 ? (count + 1) / 2 : 3;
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
                amounts[i].text = CompactAmount.Price(pet.price[i], progression.GetResearchGemstoneBalance(i));
                amounts[i].fontSizeMax = count <= 2 ? 48 : 32;
                amounts[i].color = progression.GetResearchGemstoneBalance(i) < pet.price[i]
                    ? new Color(1f, .71f, .64f) : ink;
            }
        }

        // Some idle poses (especially the opening spellbook) extend beyond the exported setup pose.
        // Measure once per pet so the animation keeps a stable scale throughout its loop.
        private Rect GetIdleBounds(SkeletonDataAsset asset)
        {
            if (idleBounds.TryGetValue(asset, out var bounds)) return bounds;
            var data = asset.GetSkeletonData(false);
            var pose = new Spine.Skeleton(data);
            var idle = data.FindAnimation("Idle");
            var min = new Vector2(data.X, data.Y) * asset.scale;
            var max = min + new Vector2(data.Width, data.Height) * asset.scale;
            var shadowSlot = pose.FindSlot("Shadow");
            float[] vertices = null;
            const int samples = 32;
            for (int i = 0; i < samples; ++i)
            {
                idle.Apply(pose, 0f, idle.Duration * i / samples, false, null, 1f, Spine.MixFrom.Setup, false, false, false);
                pose.UpdateWorldTransform(Spine.Physics.None);
                if (shadowSlot != null) shadowSlot.AppliedPose.Attachment = null;
                pose.GetBounds(out float x, out float y, out float width, out float height, ref vertices);
                min = Vector2.Min(min, new Vector2(x, y));
                max = Vector2.Max(max, new Vector2(x + width, y + height));
            }
            return idleBounds[asset] = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private float FitModel(SkeletonGraphic graphic, PetDefinition pet, Vector2 size)
        {
            Rect bounds = GetIdleBounds(pet.skeleton);
            float fit = Mathf.Min(size.x / bounds.width, size.y / bounds.height) * .85f;
            graphic.rectTransform.localScale = Vector3.one * (fit / graphic.canvas.referencePixelsPerUnit);
            graphic.rectTransform.anchoredPosition = -bounds.center * fit;
            return bounds.width * fit;
        }

        private void LateUpdate()
        {
            if (model == null || purchase != null || !stage.gameObject.activeSelf) return;
            Vector2 size = stage.rect.size;
            if (size != lastSize && size.x > 0 && size.y > 0)
            {
                lastSize = size;
                float width = FitModel(model, displayed, size);
                modelCenter = model.rectTransform.anchoredPosition;
                shadow.rectTransform.sizeDelta = new Vector2(1.06f, .17f) * width;
            }
            const float period = 2.4f;
            float wave = Mathf.Sin(Time.unscaledTime * (2f * Mathf.PI / period));
            model.rectTransform.anchoredPosition = modelCenter + Vector2.up * (wave * size.y * .055f);

            // Include the pet's own idle movement in its distance from the fixed ground plane.
            var mesh = model.GetCurrentMesh();
            if (mesh == null || mesh.vertexCount == 0) return;
            float bottom = model.rectTransform.localPosition.y + mesh.bounds.min.y * model.rectTransform.localScale.y;
            float gap = stage.localPosition.y + bottom - shadow.rectTransform.localPosition.y;
            float lift = Mathf.InverseLerp(size.y * .05f, size.y * .31f, gap);
            shadow.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, .79f, lift);
            shadow.color = new Color(.025f, .06f, .13f, Mathf.Lerp(.35f, .13f, lift));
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
            label.fontSizeMin = 10;
            label.textWrappingMode = TextWrappingModes.NoWrap;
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
