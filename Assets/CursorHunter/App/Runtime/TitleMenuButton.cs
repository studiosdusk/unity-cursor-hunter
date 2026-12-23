using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CursorHunter.App
{
    // The title keeps a selection for keyboard navigation, even when the mouse is outside the menu.
    public sealed class TitleMenuButton : Button, IPointerMoveHandler
    {
        private SelectionState focus = SelectionState.Normal;

        public override void OnPointerEnter(PointerEventData data)
        {
            FocusPointer(data);
            base.OnPointerEnter(data);
        }

        public void OnPointerMove(PointerEventData data)
        {
            // Arrow keys can move the selection while the cursor stays inside this button.
            if (focus != SelectionState.Highlighted && data.IsPointerMoving()) FocusPointer(data);
        }

        private void FocusPointer(PointerEventData data)
        {
            if (!IsInteractable() || WorldStageButton.IsTouch(data)) return;
            focus = SelectionState.Highlighted;
            Select();
        }

        public override void OnPointerExit(PointerEventData data)
        {
            focus = SelectionState.Normal;
            base.OnPointerExit(data);
        }

        public override void OnSelect(BaseEventData data)
        {
            // Restoring the default selection when a dialog closes is not a hover.
            if (data is AxisEventData) focus = SelectionState.Selected;
            base.OnSelect(data);
        }

        public override void OnDeselect(BaseEventData data)
        {
            focus = SelectionState.Normal;
            base.OnDeselect(data);
        }

        protected override void OnDisable()
        {
            focus = SelectionState.Normal;
            base.OnDisable();
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (state == SelectionState.Disabled) focus = SelectionState.Normal;
            if (state == SelectionState.Selected || state == SelectionState.Highlighted) state = focus;
            base.DoStateTransition(state, instant);
        }
    }
}
