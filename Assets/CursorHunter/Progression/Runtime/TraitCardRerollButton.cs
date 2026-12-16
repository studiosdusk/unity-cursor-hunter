using UnityEngine;
using UnityEngine.UI;

namespace CursorHunter.Progression
{
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    public sealed class TraitCardRerollButton : MonoBehaviour
    {
        [SerializeField] private Image shadow;
        [SerializeField] private Image face;
        [SerializeField] private Image icon;
        [SerializeField] private Behaviour hoverScale;

        public Button Button => GetComponent<Button>();

        internal void Display(bool available, bool busy)
        {
            // Keep the graphic raycastable even when spent, so input cannot pass through.
            bool interactive = available && !busy;
            Button.interactable = interactive;
            hoverScale.enabled = interactive;
            shadow.color = available ? new Color32(51, 128, 170, 255) : new Color32(52, 64, 80, 255);
            face.color = available ? new Color32(128, 220, 255, 255) : new Color32(72, 84, 97, 255);
            icon.color = available ? new Color32(19, 46, 81, 255) : new Color32(151, 163, 177, 255);
        }
    }
}
