using UnityEngine;
using UnityEngine.UI;

namespace CursorHunter.App
{
    /// <summary>One graphic for ten slanted cells. The slider keeps its full continuous range.</summary>
    [RequireComponent(typeof(CanvasRenderer), typeof(Slider))]
    public sealed class SettingsVolumeBar : MaskableGraphic
    {
        private const int Cells = 10;
        private static readonly Color Ink = new Color32(10, 24, 41, 255);
        private static readonly Color Empty = new Color32(49, 71, 91, 255);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            float level = GetComponent<Slider>().normalizedValue * Cells;
            float height = Mathf.Min(rect.height, 44f);
            float skew = height * 0.14f;
            float step = (rect.width - skew) / Cells;
            float width = step - 2f;
            float bottom = rect.center.y - height * 0.5f;
            for (int i = 0; i < Cells; i++)
            {
                float x = rect.xMin + i * step;
                float fill = (width - 6f) * Mathf.Clamp01(level - i);
                Quad(x, bottom - 2f, width, height + 2f, Ink);
                Quad(x + 3f, bottom + 3f, width - 6f, height - 6f, Empty);
                if (fill <= 0f) continue;
                Quad(x + 3f, bottom + 3f, fill, height - 6f, color);
                Quad(x + 3f, bottom + height - 9f, fill, 6f, Color.Lerp(color, Color.white, 0.38f));
            }

            void Quad(float x, float y, float w, float h, Color tint)
            {
                int start = mesh.currentVertCount;
                x += (y - bottom) * 0.14f;
                float tilt = h * 0.14f;
                mesh.AddVert(new Vector3(x, y), tint, Vector2.zero);
                mesh.AddVert(new Vector3(x + tilt, y + h), tint, Vector2.zero);
                mesh.AddVert(new Vector3(x + tilt + w, y + h), tint, Vector2.zero);
                mesh.AddVert(new Vector3(x + w, y), tint, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}
