using CursorHunter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CursorHunter.Progression.ResearchPrototype
{
    // The capstone follows the active board. It has its own saved state so adding it
    // never changes the layout fingerprint or discards an existing player's ranks.
    public sealed class DragonEggResearchNode : MonoBehaviour
    {
        private Button button;
        private Image frame;
        private LocalizedTmpLabel caption;
        private TraitScreenController progression;

        internal static DragonEggResearchNode Create(ResearchTestMap map)
        {
            ResearchTestNode top = map.nodes[0];
            foreach (var node in map.nodes)
            {
                var a = ((RectTransform)node.transform).anchoredPosition;
                var b = ((RectTransform)top.transform).anchoredPosition;
                if (a.y > b.y || (a.y == b.y && Mathf.Abs(a.x) < Mathf.Abs(b.x))) top = node;
            }
            var template = (RectTransform)top.transform;
            var root = new GameObject("Dragon Egg Research", typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = (RectTransform)root.transform;
            rect.SetParent(template.parent, false);
            rect.anchorMin = template.anchorMin;
            rect.anchorMax = template.anchorMax;
            rect.pivot = template.pivot;
            rect.sizeDelta = template.rect.size * 2f;
            rect.localScale = map.GetBaseScale(top);
            rect.anchoredPosition = template.anchoredPosition + Vector2.up *
                (template.rect.height * rect.localScale.y * 1.5f + 55f);

            var view = root.AddComponent<DragonEggResearchNode>();
            view.progression = map.progression;
            view.frame = root.GetComponent<Image>();
            view.frame.sprite = PetDefinition.Find(PetDefinition.DragonId).eggIcon;
            view.frame.preserveAspect = true;
            view.button = root.GetComponent<Button>();
            view.button.targetGraphic = view.frame;
            view.button.onClick.AddListener(view.Research);
            var label = new GameObject("Name", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(rect, false);
            label.rectTransform.anchorMin = new Vector2(-.12f, -.15f);
            label.rectTransform.anchorMax = new Vector2(1.12f, .035f);
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.font = map.title.font;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12f;
            label.fontSizeMax = 30f;
            label.color = Color.white;
            label.raycastTarget = false;
            view.caption = label.gameObject.AddComponent<LocalizedTmpLabel>();
            return view;
        }

        private void Research()
        {
            if (progression.TryResearchDragonEgg()) Refresh();
        }

        internal void Refresh()
        {
            bool done = progression.EggResearched;
            frame.color = done ? new Color(1f, .9f, .7f) : Color.white;
            button.enabled = !done;
            if (done) caption.Bind("ui.pets.egg_done", "용의 알 · 연구 완료");
            else caption.Bind("ui.pets.egg_node", "용의 알 연구");
        }
    }
}
