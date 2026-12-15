using CursorHunter.Data;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace CursorHunter.Progression.ResearchPrototype
{
    // The capstone follows the active board. It has its own saved state so adding it
    // never changes the layout fingerprint or discards an existing player's ranks.
    public sealed class DragonEggResearchNode : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private const float FrameScale = 3f;
        private const float Gap = 50f;
        private const float LinkThickness = 10f;
        private Button button;
        private Image frame, border, icon;
        private GameObject upgradeIndicator;
        private ResearchTestMap map;

        internal static DragonEggResearchNode Create(ResearchTestMap map)
        {
            ResearchTestNode anchor = null;
            foreach (var node in map.nodes)
            {
                var effect = node.definition.gameplay;
                if (effect.kind != ResearchEffectKind.CursorStat || effect.target != ResearchStat.Attack) continue;
                if (anchor == null || node.transform.localPosition.x > anchor.transform.localPosition.x)
                    anchor = node;
            }
            // Custom maps can omit attack research altogether.
            if (anchor == null)
            {
                anchor = map.nodes[0];
                foreach (var node in map.nodes)
                    if (node.transform.localPosition.x > anchor.transform.localPosition.x) anchor = node;
            }
            var template = (RectTransform)anchor.transform;
            var root = new GameObject("Dragon Egg Research", typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = (RectTransform)root.transform;
            rect.SetParent(template.parent, false);
            rect.anchorMin = template.anchorMin;
            rect.anchorMax = template.anchorMax;
            rect.pivot = template.pivot;
            rect.sizeDelta = template.rect.size * FrameScale;
            rect.localScale = map.GetBaseScale(anchor);
            float distance = (rect.rect.width + template.rect.width) * .5f * rect.localScale.x + Gap;
            rect.anchoredPosition = template.anchoredPosition + Vector2.right * distance;

            // Keep the link behind the attack node on hover and hide it with the egg.
            rect.SetSiblingIndex(template.GetSiblingIndex());
            var link = new GameObject("Attack link", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            link.rectTransform.SetParent(rect, false);
            link.rectTransform.anchorMin = link.rectTransform.anchorMax = new Vector2(0f, .5f);
            link.rectTransform.pivot = new Vector2(1f, .5f);
            link.rectTransform.anchoredPosition = Vector2.zero;
            link.rectTransform.sizeDelta = new Vector2(Gap / rect.localScale.x, LinkThickness / rect.localScale.y);
            link.color = new Color(.13f, .65f, .95f);
            link.raycastTarget = false;

            var view = root.AddComponent<DragonEggResearchNode>();
            view.map = map;
            // Slice the original frame twice so the outline stays crisp at triple size.
            view.border = root.GetComponent<Image>();
            view.border.sprite = anchor.frame.sprite;
            view.border.type = anchor.frame.type;
            view.frame = new GameObject("Frame", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            view.frame.transform.SetParent(rect, false);
            view.frame.rectTransform.anchorMin = Vector2.zero;
            view.frame.rectTransform.anchorMax = Vector2.one;
            view.frame.rectTransform.offsetMin = Vector2.one * 6f;
            view.frame.rectTransform.offsetMax = Vector2.one * -6f;
            view.frame.sprite = anchor.frame.sprite;
            view.frame.type = anchor.frame.type;
            view.frame.raycastTarget = false;
            view.icon = Instantiate(anchor.icon, rect, false);
            view.icon.name = "Egg";
            view.icon.rectTransform.sizeDelta = rect.rect.size * .68f;
            view.icon.sprite = PetDefinition.Find(PetDefinition.DragonId).eggIcon;
            view.icon.preserveAspect = true;
            view.icon.raycastTarget = false;
            if (anchor.upgradeIndicator != null)
                view.upgradeIndicator = Instantiate(anchor.upgradeIndicator, rect, false);
            view.button = root.GetComponent<Button>();
            UiButtonAudioFeedback.Attach(view.button);
            view.button.targetGraphic = view.border;
            view.button.transition = Selectable.Transition.None;
            view.button.onClick.AddListener(view.Research);
            return view;
        }

        public void OnPointerEnter(PointerEventData data) => map.ShowEggPrice();
        public void OnPointerExit(PointerEventData data) => map.HideEggPrice();

        private void OnDisable()
        {
            if (map != null) map.HideEggPrice();
        }

        private void Research()
        {
            if (map.progression.TryResearchDragonEgg())
            {
                TraitAudioFeedback.PlayUpgrade();
                map.HideEggPrice();
            }
            else map.ShowEggPrice();
        }

        internal void Refresh()
        {
            var progression = map.progression;
            bool revealed = progression.OwnsPet(PetDefinition.DragonId) || progression.AllShopPetsOwned;
            bool done = revealed && progression.EggResearched;
            frame.color = done ? map.completedColor : map.unpurchasedColor;
            border.color = done ? new Color(.48f, .27f, .07f) : new Color(.12f, .18f, .27f);
            icon.color = revealed ? Color.white : Color.black;
            button.interactable = revealed && !done;
            if (upgradeIndicator != null)
                upgradeIndicator.SetActive(button.interactable && progression.TryGetEggPrice(out var price) &&
                    progression.CanResearchDragonEgg(price));
        }
    }
}
