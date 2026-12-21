using CursorHunter.Combat;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace CursorHunter.App
{
    /// <summary>
    /// Routes the cursor's automatic radius attack to the active combat run.
    /// The cursor range follows the live runtime stats during Play Mode.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CursorAttackController : MonoBehaviour
    {
        private const string CursorObjectName = "cursor_image";
        private const string LegacyCursorObjectName = "cursor_Image";

        [SerializeField] private MainCursorController cursorController;
        [SerializeField] private CombatRunController combatRunController;
        [SerializeField] private Collider2D hitBox;

        // Set while the cursor is able to attack this frame; circle balls follow it.
        private bool _circleBallsWanted;
        private bool _pressedOnUi;
        private Vector2Int _lastRenderSize;

        private void Awake()
        {
            ResolveReferences();
        }

        private void ResolveReferences()
        {
            if (cursorController == null)
            {
                cursorController = GetComponent<MainCursorController>();
            }

            if (cursorController == null)
            {
                cursorController = FindFirstObjectByType<MainCursorController>(
                    FindObjectsInactive.Include);
            }

            if (combatRunController == null)
            {
                combatRunController = GetComponent<CombatRunController>();
            }

            if (combatRunController == null)
            {
                combatRunController = FindFirstObjectByType<CombatRunController>(
                    FindObjectsInactive.Include);
            }

            if (hitBox == null)
            {
                Transform cursorTransform = transform.Find(CursorObjectName);
                if (cursorTransform == null)
                {
                    cursorTransform = transform.Find(LegacyCursorObjectName);
                }

                if (cursorTransform == null && cursorController != null)
                {
                    cursorTransform = cursorController.CursorTransform;
                }

                if (cursorTransform != null)
                {
                    hitBox = cursorTransform.GetComponent<Collider2D>();
                }
            }

            if (hitBox == null)
            {
                hitBox = GetComponentInChildren<Collider2D>(true);
            }
        }

        // Sample after monster movement in Update so the sweep sees current hit areas.
        private void LateUpdate()
        {
            _circleBallsWanted = false;
            TryPerformAttack(false);
            if (combatRunController != null)
                combatRunController.UpdateTraitCircleBallCursor(hitBox, _circleBallsWanted);
        }

        private void OnDisable()
        {
            _pressedOnUi = false;
            ResetAttackPath();
        }

        private bool IsUiBlockingAttack()
        {
            EventSystem events = EventSystem.current;
            Mouse mouse = Mouse.current;
            if (events == null || mouse == null ||
                events.currentInputModule is not InputSystemUIInputModule module)
            {
                _pressedOnUi = false;
                return events != null && events.IsPointerOverGameObject();
            }

            // LateUpdate can reuse the UI module's hit without a second raycast.
            GameObject hit = module.GetLastRaycastResult(mouse.deviceId).gameObject;
            return UpdateUiBlock(hit, mouse.leftButton.wasPressedThisFrame, mouse.leftButton.isPressed,
                mouse.scroll.ReadValue() != Vector2.zero);
        }

        private bool UpdateUiBlock(GameObject hit, bool pressed, bool held, bool scrolled)
        {
            if (pressed)
                _pressedOnUi = hit != null;
            else if (!held)
                _pressedOnUi = false;

            // A drag that began on the relic strip can continue outside its bounds.
            if (_pressedOnUi) return true;
            if (hit == null) return false;
            return scrolled || !hit.TryGetComponent<CursorAttackPassthrough>(out var passthrough) ||
                !passthrough.enabled;
        }

        private void ResetAttackPath()
        {
            if (combatRunController != null)
            {
                combatRunController.ResetAttackPath();
            }
        }

        private void SyncCursorAttackRange()
        {
            if (cursorController == null || combatRunController == null)
            {
                return;
            }

            PlayerCombatStatsRuntime stats = combatRunController.PlayerCombatStatsRuntime;
            cursorController.SetSpatialScale(combatRunController.Battlefield != null
                ? combatRunController.Battlefield.CursorScale : 1f);
            if (stats == null || !combatRunController.IsRunActive)
            {
                return;
            }

            float desiredMultiplier = stats.AttackRangeMultiplier;
            if (!Mathf.Approximately(cursorController.RangeMultiplier, desiredMultiplier))
            {
                cursorController.SetRangeMultiplier(desiredMultiplier);
            }
        }

        /// <summary>
        /// Performs a point-only attack from the current cursor position when
        /// invoked by the prototype test button. UI pointer blocking is bypassed
        /// because the button itself is intentionally the test input.
        /// </summary>
        public void TestAttack()
        {
            TryPerformAttack(true);
        }

        private void TryPerformAttack(bool allowUiPointer)
        {
            ResolveReferences();
            SyncCursorAttackRange();

            if (cursorController == null || !cursorController.IsCustomCursorActive)
            {
                ResetAttackPath();
                return;
            }

            // A display switch can move the pointer in game space without mouse movement.
            var renderSize = new Vector2Int(Screen.width, Screen.height);
            if (_lastRenderSize != renderSize)
            {
                _lastRenderSize = renderSize;
                ResetAttackPath();
            }

            bool inside = Application.isFocused && cursorController.RefreshCursorPosition();
            cursorController.SetWindowCursorVisible(inside);
            if (!inside || combatRunController == null || !combatRunController.IsRunning ||
                combatRunController.PlayerCombatStatsRuntime == null || hitBox == null)
            {
                ResetAttackPath();
                return;
            }

            if (!allowUiPointer && IsUiBlockingAttack())
            {
                ResetAttackPath();
                return;
            }

            _circleBallsWanted = true;

            // The cursor may reach across the field edge from anywhere in the rendered image.
            if (allowUiPointer ||
                combatRunController.PlayerCombatStatsRuntime.AutoAttackEnabled)
            {
                combatRunController.TryAttack(hitBox, !allowUiPointer);
            }
            else
            {
                ResetAttackPath();
            }
        }
    }
}
