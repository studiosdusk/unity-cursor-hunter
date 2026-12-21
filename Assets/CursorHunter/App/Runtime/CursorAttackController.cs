using CursorHunter.Combat;
using UnityEngine;
using UnityEngine.EventSystems;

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

            // Normal mouse attacks must not pass through UI controls. The test
            // button explicitly opts out of this guard above.
            if (!allowUiPointer &&
                EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject())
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
