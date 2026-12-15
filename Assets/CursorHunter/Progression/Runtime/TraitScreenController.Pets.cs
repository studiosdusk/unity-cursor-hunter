using System;
using System.Collections.Generic;
using CursorHunter.Data;
using CursorHunter.Progression.ResearchPrototype;

namespace CursorHunter.Progression
{
    public sealed partial class TraitScreenController
    {
        private readonly HashSet<string> ownedPets = new HashSet<string>(StringComparer.Ordinal);
        private string equippedPetId;
        private bool eggResearched;
        private bool eggBroken;
        private bool dragonCreditsPending;
        public bool EggBroken { get { EnsureProgressionState(); return eggBroken; } }
        public bool DragonCreditsPending { get { EnsureProgressionState(); return dragonCreditsPending; } }

        public event Action PetStateChanged;
        public PetDefinition EquippedPet { get { EnsureProgressionState(); return PetDefinition.Find(equippedPetId); } }
        public bool OwnsPet(string id) { EnsureProgressionState(); return ownedPets.Contains(id); }
        public bool EggResearched { get { EnsureProgressionState(); return eggResearched; } }
        public bool HasFieldEgg => EggResearched && !EggBroken && AllShopPetsOwned;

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
            if (pet == null || PetDefinition.Find(pet.stableId) != pet || ownedPets.Contains(pet.stableId)) return false;
            if (pet.IsDragon) return EggBroken && AllShopPetsOwned && CanPersistProfile();
            if (pet.order < 1 || pet.order > PetDefinition.Currencies.Count || pet.price == null ||
                pet.price.Length != pet.order || !CanPersistProfile()) return false;
            if (pet.order > 1 && !ownedPets.Contains(PetDefinition.Catalog[pet.order - 2].stableId)) return false;
            for (int i = 0; i < pet.price.Length; i++)
                if (pet.price[i] <= 0 || GetResearchGemstoneBalance(i) < pet.price[i]) return false;
            return true;
        }

        public bool TryPurchasePet(PetDefinition pet)
        {
            if (!CanPurchasePet(pet)) return false;
            if (pet.IsDragon) dragonCreditsPending = true;
            EnsureGemstoneBalanceCapacity();
            string previous = equippedPetId;
            for (int i = 0; !pet.IsDragon && i < pet.price.Length; i++) _gemstoneBalances[i] -= pet.price[i];
            _garnetBalance = _gemstoneBalances[0];
            ownedPets.Add(pet.stableId);
            equippedPetId = pet.stableId;
            if (!SaveProgressionState())
            {
                for (int i = 0; !pet.IsDragon && i < pet.price.Length; i++) _gemstoneBalances[i] += pet.price[i];
                _garnetBalance = _gemstoneBalances[0];
                if (pet.IsDragon) dragonCreditsPending = false;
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

        // Keep the capstone outside the board fingerprint. Prices are pre-discount, like any rank.
        internal bool TryGetEggPrice(out ResearchPrice price)
        {
            price = default;
            EnsureProgressionState();
            if (researchMap?.nodes == null) return false;
            var costs = new ResearchCost[PetDefinition.Currencies.Count];
            foreach (var node in researchMap.nodes)
            {
                if (node == null || node.definition == null) return false;
                for (int rank = 0; rank < node.definition.MaxRank; rank++)
                {
                    if (!node.TryGetPrice(rank, out var row)) return false;
                    for (int i = 0; i < row.Count; i++)
                    {
                        int index = GetGemstoneIndexById(row[i].currencyId);
                        if (index < 0 || index >= costs.Length) return false;
                        if (row[i].amount > costs[index].amount) costs[index] = row[i];
                    }
                }
            }
            for (int i = 0; i < costs.Length; i++)
            {
                decimal amount = decimal.Ceiling(costs[i].amount * 1.30m);
                if (amount < 1 || amount > long.MaxValue) return false;
                costs[i].amount = (long)amount;
            }
            price = new ResearchPrice(costs[0], costs[1..]);
            return price.IsValid;
        }

        internal bool CanResearchDragonEgg(ResearchPrice price)
        {
            if (EggResearched || OwnsPet(PetDefinition.DragonId) || !AllShopPetsOwned ||
                !AllResearchMastered || !CanPersistProfile() || !price.IsValid) return false;
            float discount = ResearchDiscountPercent;
            for (int i = 0; i < price.Count; i++)
                if (GetResearchGemstoneBalance(i) < ApplyResearchDiscount(price[i].amount, discount)) return false;
            return true;
        }

        public bool TryResearchDragonEgg()
        {
            if (!TryGetEggPrice(out var price) || !CanResearchDragonEgg(price)) return false;
            if (!TryPayResearchPrice(price, () => eggResearched = true, () => eggResearched = false)) return false;
            researchMap.RefreshAfterWalletChange();
            PetStateChanged?.Invoke();
            return true;
        }

        internal bool TryCompleteDragonCredits()
        {
            if (!DragonCreditsPending) return true;
            dragonCreditsPending = false;
            if (SaveProgressionState()) return true;
            dragonCreditsPending = true;
            return false;
        }

        private bool TryHatchDragonEgg()
        {
            if (EggBroken) return true;
            if (!HasFieldEgg || !CanPersistProfile()) return false;
            eggBroken = true;
            if (!SaveProgressionState()) { eggBroken = false; return false; }
            researchMap?.RefreshAfterWalletChange();
            PetStateChanged?.Invoke();
            return true;
        }
    }
}
