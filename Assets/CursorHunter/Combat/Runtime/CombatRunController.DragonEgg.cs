using System;
using CursorHunter.Contracts;
using UnityEngine;

namespace CursorHunter.Combat
{
    public sealed partial class CombatRunController
    {
        private MonsterCombatTarget fieldEgg;
        private RunId eggRun;
        public event Action<RunId, Vector3> DragonEggBroken;

        public void PlaceDragonEgg(RunId run, Sprite sprite)
        {
            if (!IsRunActive || CurrentRunId != run || _runRequest.Mode != RunMode.NormalField ||
                sprite == null || eggRun == run) return;
            eggRun = run;
            var egg = new GameObject("Dragon Egg", typeof(SpriteRenderer));
            egg.transform.SetParent(transform, false);
            Vector2 center = Battlefield != null ? Battlefield.Sample(.5f, .5f) : Vector2.zero;
            egg.transform.position = center;
            var image = egg.GetComponent<SpriteRenderer>();
            image.sprite = sprite;
            var camera = Camera.main;
            if (camera != null) image.sortingOrder = ViewportVisualSorting.OrderAt(camera, center);
            float height = 2.3f * (Battlefield != null ? Battlefield.SkillScale : 1f);
            egg.transform.localScale = Vector3.one * (height / sprite.bounds.size.y);
            fieldEgg = egg.AddComponent<MonsterCombatTarget>();
            fieldEgg.EnsureCombatCollider();
            fieldEgg.Initialize(new SpawnSnapshot("pet.dragon_egg", "dragon_egg", 1, 1, 1, 1, 0), run);
            PresentationReset += ClearFieldEgg;
        }

        private void ClearFieldEgg()
        {
            PresentationReset -= ClearFieldEgg;
            if (fieldEgg == null) return;
            fieldEgg.Unregister();
            fieldEgg.gameObject.SetActive(false);
            Destroy(fieldEgg.gameObject);
            fieldEgg = null;
        }
    }
}
