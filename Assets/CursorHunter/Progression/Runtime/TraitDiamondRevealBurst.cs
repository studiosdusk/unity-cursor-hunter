using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace CursorHunter.Progression
{
    /// <summary>Single UI mesh for the diamond reveal's expanding flare, rays and shards.</summary>
    [RequireComponent(typeof(CanvasRenderer), typeof(Canvas))]
    [DisallowMultipleComponent]
    public sealed class TraitDiamondRevealBurst : MaskableGraphic
    {
        [SerializeField] private Sprite flareSprite;
        [SerializeField, Range(8, 32)] private int rayCount = 16;
        [SerializeField, Min(.1f)] private float reach = 1.35f;
        [SerializeField, Range(0f, 1f)] private float intensity = .9f;

        private float progress;
        public float Progress => progress;
        public override Texture mainTexture => flareSprite != null ? flareSprite.texture : Texture2D.whiteTexture;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            // Draw beyond the card over its neighbours, without intercepting any UI input.
            Canvas overlay = GetComponent<Canvas>();
            Canvas parent = transform.parent != null ? transform.parent.GetComponentInParent<Canvas>() : null;
            if (overlay != null && parent != null)
            {
                overlay.overrideSorting = true;
                overlay.sortingLayerID = parent.sortingLayerID;
                overlay.sortingOrder = Mathf.Min(parent.sortingOrder + 1, short.MaxValue - 1);
            }
        }

        /// <summary>Driven by the card's reveal timeline. Zero and one both leave the graphic hidden.</summary>
        public void SetProgress(float value)
        {
            progress = Mathf.Clamp01(value);
            bool visible = progress > 0f && progress < 1f;
            if (enabled != visible) enabled = visible;
            if (visible) SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (progress <= 0f || progress >= 1f) return;
            Rect rect = GetPixelAdjustedRect();
            float unit = Mathf.Min(rect.width, rect.height);
            if (unit <= 0f) return;

            Vector2 center = rect.center;
            Vector4 uv = flareSprite != null ? DataUtility.GetOuterUV(flareSprite) : new Vector4(0f, 0f, 1f, 1f);
            Vector2 whiteUv = new Vector2((uv.x + uv.z) * .5f, (uv.y + uv.w) * .5f);
            float travel = 1f - (1f - progress) * (1f - progress);
            float fade = Mathf.Clamp01(progress / .07f) * (1f - Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(.55f, 1f, progress))) * intensity;

            if (flareSprite != null)
            {
                float flareFade = fade * (1f - Mathf.InverseLerp(.18f, .68f, progress));
                float halfSize = unit * (.12f + 1.7f * travel) * .5f;
                AddTexturedQuad(mesh, center, halfSize, uv, Tint(new Color32(192, 255, 255, 255), flareFade * .9f));
            }

            // The ring grows outward while the slim, tapered rays travel beyond the card edges.
            float ringRadius = unit * (.10f + 1.10f * travel);
            AddRing(mesh, center, ringRadius, unit * .012f * (1f - progress * .5f), whiteUv,
                Tint(new Color32(115, 244, 255, 255), fade * (1f - progress) * .7f));

            int count = Mathf.Clamp(rayCount, 8, 32);
            for (int i = 0; i < count; i++)
            {
                float angle = Mathf.PI * 2f * i / count + ((i % 3) - 1) * .025f;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float lengthFactor = i % 4 == 0 ? 1f : i % 2 == 0 ? .85f : .72f;
                float inner = unit * (.04f + .48f * travel);
                float outer = unit * (.20f + reach * travel) * lengthFactor;
                float width = unit * (i % 4 == 0 ? .042f : .025f) * (1f - progress * .45f);
                AddRay(mesh, center + direction * inner, center + direction * Mathf.Max(inner + 1f, outer),
                    width, whiteUv, Tint(new Color32(50, 226, 247, 255), fade * .8f));
                AddRay(mesh, center + direction * inner, center + direction * Mathf.Max(inner + 1f, outer),
                    width * .35f, whiteUv, Tint(new Color32(234, 255, 255, 255), fade));

                if (i % 2 == 0)
                {
                    float distance = unit * (.13f + (1.05f + (i % 4) * .08f) * travel);
                    float size = unit * (i % 4 == 0 ? .05f : .035f) * (1f - progress * .35f);
                    AddShard(mesh, center + direction * distance, direction, size * 1.5f, whiteUv,
                        Tint(new Color32(50, 226, 247, 255), fade * .45f));
                    AddShard(mesh, center + direction * distance, direction, size, whiteUv,
                        Tint(new Color32(222, 255, 255, 255), fade));
                }
            }
        }

        private Color32 Tint(Color32 source, float alpha)
        {
            Color result = source;
            result.r *= color.r;
            result.g *= color.g;
            result.b *= color.b;
            result.a *= color.a * Mathf.Clamp01(alpha);
            return result;
        }

        private static void AddTexturedQuad(VertexHelper mesh, Vector2 center, float half, Vector4 uv, Color32 tint)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(center + new Vector2(-half, -half), tint, new Vector2(uv.x, uv.y));
            mesh.AddVert(center + new Vector2(-half, half), tint, new Vector2(uv.x, uv.w));
            mesh.AddVert(center + new Vector2(half, half), tint, new Vector2(uv.z, uv.w));
            mesh.AddVert(center + new Vector2(half, -half), tint, new Vector2(uv.z, uv.y));
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start + 2, start + 3, start);
        }

        private static void AddRay(VertexHelper mesh, Vector2 tail, Vector2 tip, float width, Vector2 uv, Color32 tint)
        {
            Vector2 direction = (tip - tail).normalized;
            Vector2 side = new Vector2(-direction.y, direction.x) * width;
            Vector2 middle = Vector2.Lerp(tail, tip, .55f);
            Color32 clear = tint; clear.a = 0;
            AddQuad(mesh, tail, middle + side, tip, middle - side, uv, clear, tint, clear, tint);
        }

        private static void AddShard(VertexHelper mesh, Vector2 center, Vector2 direction, float size,
            Vector2 uv, Color32 tint)
        {
            Vector2 forward = direction * size;
            Vector2 side = new Vector2(-direction.y, direction.x) * size * .5f;
            Color32 edge = tint; edge.a = (byte)(edge.a * .25f);
            AddQuad(mesh, center - forward, center + side, center + forward, center - side,
                uv, edge, tint, edge, tint);
        }

        private static void AddRing(VertexHelper mesh, Vector2 center, float radius, float width, Vector2 uv, Color32 tint)
        {
            const int segments = 40;
            for (int i = 0; i < segments; i++)
            {
                float a = Mathf.PI * 2f * i / segments, b = Mathf.PI * 2f * (i + 1) / segments;
                Vector2 first = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 second = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                AddQuad(mesh, center + first * (radius - width), center + first * (radius + width),
                    center + second * (radius + width), center + second * (radius - width),
                    uv, tint, tint, tint, tint);
            }
        }

        private static void AddQuad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
            Vector2 uv, Color32 ca, Color32 cb, Color32 cc, Color32 cd)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(a, ca, uv); mesh.AddVert(b, cb, uv); mesh.AddVert(c, cc, uv); mesh.AddVert(d, cd, uv);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start + 2, start + 3, start);
        }
    }
}
