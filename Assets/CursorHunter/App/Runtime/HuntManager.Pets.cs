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

        private void SetCompanion(PetDefinition pet, RunId run, ulong seed)
        {
            ClearCompanion();
            if (pet == null || companionPrefab == null) return;
            // Keep the equipped pet outside the six research skill controllers.
            runCompanion = Instantiate(companionPrefab);
            runCompanion.name = pet.stableId;
            if (!runCompanion.StartCompanion(combatRunController, run, seed, pet.skeleton, pet.damage,
                    pet.attackInterval, pet.targetCount, pet.moveSpeed, pet.IsDragon))
                ClearCompanion();
        }

        private void ClearCompanion()
        {
            if (runCompanion == null) return;
            runCompanion.gameObject.SetActive(false);
            Destroy(runCompanion.gameObject);
            runCompanion = null;
        }
    }
}
