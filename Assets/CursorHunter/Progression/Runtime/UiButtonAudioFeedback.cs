using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CursorHunter.Progression
{
    /// <summary>Shared audio for enabled UI buttons, including dynamically created buttons.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public class UiButtonAudioFeedback : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler
    {
        private Button button;
        private bool hoverEnabled = true;

        protected virtual void Awake() => button = GetComponent<Button>();

        public static UiButtonAudioFeedback Attach(Button button)
        {
            if (button == null) return null;
            var feedback = button.GetComponent<UiButtonAudioFeedback>();
            return feedback != null ? feedback : button.gameObject.AddComponent<UiButtonAudioFeedback>();
        }

        public static void Install(GameObject root)
        {
            if (root == null) return;
            foreach (Button button in root.GetComponentsInChildren<Button>(true)) Attach(button);
        }

        public void SetHoverEnabled(bool enabled) => hoverEnabled = enabled;

        private bool CanPlay => isActiveAndEnabled && button != null && button.IsActive() && button.IsInteractable();

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (hoverEnabled && CanPlay) TraitAudioFeedback.PlayHover(eventData);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (CanPlay && eventData != null && eventData.button == PointerEventData.InputButton.Left)
                TraitAudioFeedback.PlayClick();
        }
    }
}
