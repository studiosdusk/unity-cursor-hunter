using CursorHunter.Combat;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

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
            UpdateCursorAttack();
            if (combatRunController != null)
                combatRunController.UpdateTraitCircleBallCursor(hitBox, _circleBallsWanted);
        }

        private void UpdateCursorAttack()
        {
            ResolveReferences();
            SyncCursorAttackRange();

            if (cursorController == null || !cursorController.IsCustomCursorActive)
            {
                ResetAttackPath();
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null || !Application.isFocused)
            {
                cursorController.SetWindowCursorVisible(false);
                ResetAttackPath();
                return;
            }

            Vector2 screenPosition = mouse.position.ReadValue();
            if (screenPosition.x < 0f || screenPosition.y < 0f ||
                screenPosition.x > Screen.width || screenPosition.y > Screen.height)
            {
                cursorController.SetWindowCursorVisible(false);
                ResetAttackPath();
                return;
            }

            cursorController.SetWindowCursorVisible(true);
            if (!CanAttack())
            {
                ResetAttackPath();
                return;
            }
            TryPerformAttack(false);
        }

        private void OnDisable()
        {
            ResetAttackPath();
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

        private bool CanAttack()
        {
            return cursorController != null &&
                   combatRunController != null &&
                   combatRunController.PlayerCombatStatsRuntime != null &&
                   hitBox != null &&
                   cursorController.IsCustomCursorActive &&
                   combatRunController.IsRunning;
        }

        private void TryPerformAttack(bool allowUiPointer)
        {
            ResolveReferences();

            if (!CanAttack())
            {
                ResetAttackPath();
                return;
            }

            // Normal mouse attacks must not pass through UI controls. The test
            // button explicitly opts out of this guard above.
            if (!allowUiPointer &&
                EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject())
            {
                ResetAttackPath();
                return;
            }

            if (!cursorController.RefreshCursorPosition())
            {
                ResetAttackPath();
                return;
            }

            _circleBallsWanted = true;

            BattlefieldArea field = combatRunController.Battlefield;
            if (field != null && !field.Contains(cursorController.CursorWorldPosition))
            {
                ResetAttackPath();
                return;
            }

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
