using CursorHunter.Combat;
using CursorHunter.Contracts;
using CursorHunter.Data;
using UnityEngine;

namespace CursorHunter.App
{
    public sealed partial class HuntManager
    {
        [SerializeField] private PetSkillController companionPrefab;
        private PetSkillController runCompanion;
        private RunId pendingHatch, replaceCompanionFor;
        private float nextHatchRetry;
        private Vector3 hatchPosition;

        private void StartPets(RunRequest request)
        {
            SetCompanion(progressionController.EquippedPet, request.RunId, request.Seed);
            if (request.Mode == RunMode.NormalField && progressionController.HasFieldEgg)
                combatRunController.PlaceDragonEgg(request.RunId, PetDefinition.Find(PetDefinition.DragonId).eggIcon);
        }

        private void SetCompanion(PetDefinition pet, RunId run, ulong seed, Vector3? position = null)
        {
            ClearCompanion();
            if (pet == null || companionPrefab == null) return;
            // Keep the equipped pet outside the six research skill controllers.
            runCompanion = Instantiate(companionPrefab);
            runCompanion.name = pet.stableId;
            if (!runCompanion.StartCompanion(combatRunController, run, seed, pet.skeleton, pet.damage, pet.attackInterval, position))
                ClearCompanion();
        }

        private void ClearCompanion()
        {
            if (runCompanion == null) return;
            runCompanion.gameObject.SetActive(false);
            Destroy(runCompanion.gameObject);
            runCompanion = null;
        }

        private void OnDragonEggBroken(RunId run, Vector3 position)
        {
            if (run != combatRunController.CurrentRunId || !_runUsesTraitScreen) return;
            pendingHatch = run;
            hatchPosition = position;
            TrySaveHatch();
        }

        private bool TrySaveHatch()
        {
            if (!pendingHatch.IsValid) return true;
            nextHatchRetry = Time.unscaledTime + 1f;
            if (progressionController == null || !progressionController.TryHatchDragonEgg()) return false;
            replaceCompanionFor = pendingHatch;
            pendingHatch = default;
            return true;
        }

        private void UpdateHatch()
        {
            if (pendingHatch.IsValid && Time.unscaledTime >= nextHatchRetry) TrySaveHatch();
            if (!replaceCompanionFor.IsValid) return;
            if (combatRunController != null && combatRunController.CurrentRunId == replaceCompanionFor)
                SetCompanion(progressionController.EquippedPet, replaceCompanionFor, _runCoordinator.Session.Request.Seed, hatchPosition);
            replaceCompanionFor = default;
        }
    }
}
