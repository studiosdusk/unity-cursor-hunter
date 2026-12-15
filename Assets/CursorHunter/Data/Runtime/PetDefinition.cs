using System;
using System.Collections.Generic;
using Spine.Unity;
using UnityEngine;

namespace CursorHunter.Data
{
    [CreateAssetMenu(menuName = "Cursor Hunter/Pet")]
    public sealed class PetDefinition : ScriptableObject
    {
        public const string DragonId = "pet.baby_dragon";
        public const string Folder = "Pets";
        public static readonly IReadOnlyList<string> Currencies = Array.AsReadOnly(new[]
            { "gem.garnet", "gem.topaz", "gem.amethyst", "gem.sapphire", "gem.diamond", "gem.dragon" });

        public string stableId;
        [Min(1)] public int order;
        public string koreanName, englishName;
        public Sprite portrait;
        public SkeletonDataAsset skeleton;
        [Min(1)] public int damage;
        [Min(.4f)] public float attackInterval;
        [Min(1)] public int targetCount = 1;
        [Min(.01f)] public float moveSpeed = 4f;
        [Tooltip("가넷, 토파즈, 자수정, 사파이어, 다이아몬드, 드래곤 스톤 순서")]
        public long[] price = Array.Empty<long>();
        public Sprite eggIcon;

        [NonSerialized] private string nameKey;
        public string DisplayName => LocalizationCatalog.Get(nameKey ??= stableId + ".name", koreanName);
        public bool IsDragon => stableId == DragonId;

        private static PetDefinition[] catalog;
        public static IReadOnlyList<PetDefinition> Catalog
        {
            get
            {
                if (catalog == null)
                {
                    catalog = Resources.LoadAll<PetDefinition>(Folder);
                    Array.Sort(catalog, (a, b) => a.order.CompareTo(b.order));
                }
                return catalog;
            }
        }

        public static PetDefinition Find(string id)
        {
            foreach (var pet in Catalog)
                if (pet.stableId == id) return pet;
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCatalog() => catalog = null;
    }
}
