using CursorHunter.Progression.ResearchPrototype;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CursorHunter.Progression.Editor
{
    internal static class ResearchLinkLayout
    {
        internal const float LaneOffset = ResearchMapDefinition.GridSpacing * .5f;
        private const float LineWidth = 10f;
        private const float NodeInset = 46f;
        private const string SegmentPrefix = "Connection segment ";
        private static readonly Vector2 Center = new Vector2(.5f, .5f);

        internal static Vector2[] GetPath(Vector2 from, Vector2 to)
        {
            Vector2 delta = to - from;
            bool vertical = Mathf.Abs(delta.x) < .01f;
            bool horizontal = Mathf.Abs(delta.y) < .01f;
            if ((vertical || horizontal) && delta.magnitude <= ResearchMapDefinition.GridSpacing + .01f)
                return new[] { from, to };

            // Use the gaps between grid cells for long links, leaving intermediate nodes clear.
            if (vertical)
            {
                float lane = from.x + LaneOffset;
                return new[] { from, new Vector2(lane, from.y), new Vector2(lane, to.y), to };
            }
            if (horizontal)
            {
                float lane = from.y + LaneOffset;
                return new[] { from, new Vector2(from.x, lane), new Vector2(to.x, lane), to };
            }

            float column = from.x + Mathf.Sign(delta.x) * Mathf.Min(LaneOffset, Mathf.Abs(delta.x) * .5f);
            float row = to.y - Mathf.Sign(delta.y) * Mathf.Min(LaneOffset, Mathf.Abs(delta.y) * .5f);
            return new[] { from, new Vector2(column, from.y), new Vector2(column, row), new Vector2(to.x, row), to };
        }

        internal static void Apply(GameObject link, Vector2 from, Vector2 to)
        {
            var path = GetPath(from, to);
            var root = (RectTransform)link.transform;
            var image = link.GetComponent<Image>();
            if (image == null)
            {
                image = Undo.AddComponent<Image>(link);
                image.color = new Color(.13f, .65f, .95f);
            }

            bool straight = path.Length == 2;
            Undo.RecordObject(image, "연구 연결 모양");
            image.enabled = straight;
            image.raycastTarget = false;
            if (straight)
                SetSegment(root, from, to, true, true);
            else
            {
                SetRect(root, Vector2.zero, new Vector2(LineWidth, 0f), Quaternion.identity);
                for (int i = 0; i < path.Length - 1; i++)
                {
                    string name = SegmentPrefix + i;
                    var segment = root.Find(name) as RectTransform;
                    if (segment == null)
                    {
                        var obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                        Undo.RegisterCreatedObjectUndo(obj, "연구 연결 구간 생성");
                        segment = (RectTransform)obj.transform;
                        segment.SetParent(root, false);
                    }

                    var segmentImage = segment.GetComponent<Image>();
                    Undo.RecordObject(segmentImage, "연구 연결 구간 색상");
                    segmentImage.color = image.color;
                    segmentImage.raycastTarget = false;
                    SetSegment(segment, path[i], path[i + 1], i == 0, i == path.Length - 2);
                }
            }

            for (int i = root.childCount - 1; i >= 0; i--)
            {
                var child = root.GetChild(i);
                if (child.name.StartsWith(SegmentPrefix, System.StringComparison.Ordinal) &&
                    int.TryParse(child.name.Substring(SegmentPrefix.Length), out int index) &&
                    (straight || index >= path.Length - 1))
                    Undo.DestroyObjectImmediate(child.gameObject);
            }
        }

        private static void SetSegment(RectTransform segment, Vector2 start, Vector2 end, bool first, bool last)
        {
            Vector2 delta = end - start;
            Vector2 direction = delta.normalized;
            float inset = Mathf.Min(NodeInset, delta.magnitude * .45f);
            // Let the rectangles overlap slightly at corners.
            start += direction * (first ? inset : -LineWidth * .5f);
            end -= direction * (last ? inset : -LineWidth * .5f);
            var rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-delta.x, delta.y) * Mathf.Rad2Deg);
            SetRect(segment, (start + end) * .5f, new Vector2(LineWidth, Mathf.Max(1f, (end - start).magnitude)), rotation);
        }

        private static void SetRect(RectTransform rect, Vector2 position, Vector2 size, Quaternion rotation)
        {
            Undo.RecordObject(rect, "연구 연결 위치");
            rect.anchorMin = rect.anchorMax = rect.pivot = Center;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localRotation = rotation;
        }
    }
}
