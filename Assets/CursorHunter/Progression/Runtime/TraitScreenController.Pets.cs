using System;
using System.Collections.Generic;
using CursorHunter.Data;

namespace CursorHunter.Progression
{
    public sealed partial class TraitScreenController
    {
        private readonly HashSet<string> ownedPets = new HashSet<string>(StringComparer.Ordinal);
        private string equippedPetId;
        private bool eggResearched;

        public event Action PetStateChanged;
        public PetDefinition EquippedPet { get { EnsureProgressionState(); return PetDefinition.Find(equippedPetId); } }
        public bool OwnsPet(string id) { EnsureProgressionState(); return ownedPets.Contains(id); }
        public bool EggResearched { get { EnsureProgressionState(); return eggResearched; } }
        public bool HasFieldEgg => EggResearched && !OwnsPet(PetDefinition.DragonId) && AllShopPetsOwned;

        public bool AllShopPetsOwned
        {
            get
            {
                EnsureProgressionState();
                foreach (var pet in PetDefinition.Catalog)
                    if (!pet.IsDragon && !ownedPets.Contains(pet.stableId)) return false;
                return true;
            }
        }

        public bool AllResearchMastered
        {
            get
            {
                EnsureProgressionState();
                if (!useNewResearchSystem || researchMap?.nodes == null || researchMap.nodes.Length == 0) return false;
                foreach (var node in researchMap.nodes)
                    if (node == null || node.definition == null || node.definition.MaxRank <= 0 ||
                        GetResearchRank(node.placementId) < node.definition.MaxRank) return false;
                return true;
            }
        }

        public bool CanPurchasePet(PetDefinition pet)
        {
            EnsureProgressionState();
            if (pet == null || pet.IsDragon || PetDefinition.Find(pet.stableId) != pet || ownedPets.Contains(pet.stableId) ||
                pet.order < 1 || pet.order > PetDefinition.Currencies.Count || pet.price == null ||
                pet.price.Length != pet.order || !CanPersistProfile()) return false;
            if (pet.order > 1 && !ownedPets.Contains(PetDefinition.Catalog[pet.order - 2].stableId)) return false;
            for (int i = 0; i < pet.price.Length; i++)
                if (pet.price[i] <= 0 || GetResearchGemstoneBalance(i) < pet.price[i]) return false;
            return true;
        }

        public bool TryPurchasePet(PetDefinition pet)
        {
            if (!CanPurchasePet(pet)) return false;
            EnsureGemstoneBalanceCapacity();
            string previous = equippedPetId;
            for (int i = 0; i < pet.price.Length; i++) _gemstoneBalances[i] -= pet.price[i];
            _garnetBalance = _gemstoneBalances[0];
            ownedPets.Add(pet.stableId);
            equippedPetId = pet.stableId;
            if (!SaveProgressionState())
            {
                for (int i = 0; i < pet.price.Length; i++) _gemstoneBalances[i] += pet.price[i];
                _garnetBalance = _gemstoneBalances[0];
                ownedPets.Remove(pet.stableId);
                equippedPetId = previous;
                return false;
            }
            researchMap?.RefreshAfterWalletChange();
            PetStateChanged?.Invoke();
            return true;
        }

        public bool TryEquipPet(PetDefinition pet)
        {
            if (pet == null || !OwnsPet(pet.stableId) || !CanPersistProfile()) return false;
            if (equippedPetId == pet.stableId) return true;
            string previous = equippedPetId;
            equippedPetId = pet.stableId;
            if (!SaveProgressionState()) { equippedPetId = previous; return false; }
            PetStateChanged?.Invoke();
            return true;
        }

        public bool TryResearchDragonEgg()
        {
            if (EggResearched || !AllShopPetsOwned || !AllResearchMastered || !CanPersistProfile()) return false;
            eggResearched = true;
            if (!SaveProgressionState()) { eggResearched = false; return false; }
            PetStateChanged?.Invoke();
            return true;
        }

        public bool TryHatchDragonEgg()
        {
            if (OwnsPet(PetDefinition.DragonId)) return true;
            if (!HasFieldEgg || !CanPersistProfile()) return false;
            string previous = equippedPetId;
            ownedPets.Add(PetDefinition.DragonId);
            equippedPetId = PetDefinition.DragonId;
            if (!SaveProgressionState())
            {
                ownedPets.Remove(PetDefinition.DragonId);
                equippedPetId = previous;
                return false;
            }
            PetStateChanged?.Invoke();
            return true;
        }
    }
}
