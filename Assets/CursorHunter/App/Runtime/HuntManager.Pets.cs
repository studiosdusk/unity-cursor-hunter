using CursorHunter.Combat;
using CursorHunter.Contracts;
using CursorHunter.Data;
using UnityEngine;

namespace CursorHunter.App
{
    public sealed partial class HuntManager
    {
        [SerializeField] private PetSkillController companion;

        private bool TryCaptureCompanion(PetDefinition definition, bool normalField, out PetCombatSnapshot pet, out GameObject visual)
        {
            pet = default;
            visual = null;
            if (definition == null) return true;

            pet = definition.CreateCombatSnapshot(normalField);
            visual = definition.combatVisualPrefab;
            if (companion != null && companion.CanStartCompanion(pet, visual)) return true;

            Debug.LogError($"Cannot prepare equipped pet '{definition.stableId}'. Check its combat settings and prefab.", definition);
            return false;
        }

        private void SetCompanion(PetCombatSnapshot pet, GameObject visual, RunRequest request)
        {
            ClearCompanion();
            if (visual == null) return;
            // Main keeps one inactive companion outside the six research skill controllers.
            companion.name = pet.PetId;
            companion.gameObject.SetActive(true);
            if (companion.StartCompanion(combatRunController, request.RunId, request.Seed, pet, visual)) return;

            Debug.LogError($"Could not start companion '{pet.PetId}' for run {request.RunId}.", this);
            ClearCompanion();
        }

        private void ClearCompanion()
        {
            if (companion != null && companion.gameObject.activeSelf)
                companion.gameObject.SetActive(false);
        }
    }
}
