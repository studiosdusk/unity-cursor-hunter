using System.Collections.Generic;
using CursorHunter.Contracts;
using UnityEngine;

namespace CursorHunter.Combat
{
    public sealed partial class CombatRunController
    {
        public const long DragonEggHealth = 18000;
        public MonsterCombatTarget DragonEgg { get; private set; }
        private PolygonCollider2D eggShell;
        private SpriteRenderer eggRenderer;
        private Rect eggField;
        private Bounds shellBounds;
        private RunId eggRun;

        public bool PlaceDragonEgg(RunId run, Sprite sprite)
        {
            if (!IsRunActive || CurrentRunId != run || !_runRequest.IsDragonEggRun ||
                sprite == null || eggRun == run) return false;
            eggRun = run;
            var egg = new GameObject("Dragon Egg", typeof(SpriteRenderer));
            egg.transform.SetParent(transform, false);
            eggRenderer = egg.GetComponent<SpriteRenderer>();
            eggRenderer.sprite = sprite;
            eggShell = egg.AddComponent<PolygonCollider2D>();
            eggShell.isTrigger = true;
            SetShell(sprite);
            // Fit the visible outline. The texture has transparent margins on all sides.
            shellBounds = new Bounds(eggShell.points[0], Vector3.zero);
            for (int i = 0; i < eggShell.pathCount; i++)
                foreach (Vector2 point in eggShell.GetPath(i)) shellBounds.Encapsulate(point);
            FitEgg();
            DragonEgg = egg.AddComponent<MonsterCombatTarget>();
            DragonEgg.EnsureCombatCollider();
            DragonEgg.Initialize(new SpawnSnapshot("pet.dragon_egg", "dragon_egg", DragonEggHealth, 1, 1, 1, 0), run);
            PresentationReset += ClearFieldEgg;
            return true;
        }

        private void SetShell(Sprite sprite)
        {
            int shapes = sprite.GetPhysicsShapeCount();
            var points = new List<Vector2>();
            if (shapes > 1 || shapes == 1 && sprite.GetPhysicsShapePointCount(0) > 4)
            {
                eggShell.pathCount = shapes;
                for (int i = 0; i < shapes; i++)
                {
                    points.Clear();
                    sprite.GetPhysicsShape(i, points);
                    eggShell.SetPath(i, points);
                }
                return;
            }
            // Sprites without an imported outline still reject transparent corners.
            var bounds = sprite.bounds;
            for (int i = 0; i < 40; i++)
            {
                float angle = i * Mathf.PI / 20f;
                float y = Mathf.Sin(angle);
                points.Add(new Vector2(bounds.center.x + Mathf.Cos(angle) * (1f - .14f * y) * bounds.extents.x,
                    bounds.center.y + y * bounds.extents.y));
            }
            eggShell.pathCount = 1;
            eggShell.SetPath(0, points);
        }

        private void FitEgg()
        {
            var camera = Camera.main;
            Rect field = Battlefield != null ? Battlefield.WorldBounds : new Rect(-8, -5, 16, 10);
            if (camera != null && camera.orthographic)
            {
                float depth = Mathf.Abs(camera.transform.position.z);
                var min = camera.ViewportToWorldPoint(new Vector3(.04f, .06f, depth));
                var max = camera.ViewportToWorldPoint(new Vector3(.96f, .86f, depth));
                field = Rect.MinMaxRect(Mathf.Max(field.xMin, min.x), Mathf.Max(field.yMin, min.y),
                    Mathf.Min(field.xMax, max.x), Mathf.Min(field.yMax, max.y));
            }
            if (field == eggField) return;
            eggField = field;
            float scale = .75f * Mathf.Min(field.height / shellBounds.size.y, field.width / shellBounds.size.x);
            var tr = eggRenderer.transform;
            tr.localScale = Vector3.one * Mathf.Max(.01f, scale);
            tr.position = (Vector3)field.center - tr.TransformVector(shellBounds.center);
            if (camera != null) eggRenderer.sortingOrder = ViewportVisualSorting.OrderAt(camera, field.center);
        }

        private void ClearFieldEgg()
        {
            PresentationReset -= ClearFieldEgg;
            if (DragonEgg != null)
            {
                DragonEgg.Unregister();
                DragonEgg.gameObject.SetActive(false);
                Destroy(DragonEgg.gameObject);
            }
            DragonEgg = null;
            eggRenderer = null;
            eggShell = null;
            eggField = default;
        }
    }
}
