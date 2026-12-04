using System;
using System.Collections.Generic;
using System.Linq;
using CursorHunter.Progression.ResearchPrototype;
using UnityEditor;
using UnityEngine;

namespace CursorHunter.Progression.Editor
{
    public sealed partial class ResearchMapEditorWindow
    {
        private const float NodeSize = 100f;
        private const float MinimumZoom = .2f;
        private static readonly Color CanvasColor = new Color(.095f, .115f, .153f);
        private static readonly Color LinkColor = new Color(.26f, .76f, .91f);
        private static readonly Color ValidDropColor = new Color(.30f, .88f, .69f, .9f);
        private static readonly Color InvalidDropColor = new Color(.95f, .35f, .38f, .9f);
        private static readonly Vector2Int[] Directions =
            { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
        [SerializeField] private float zoom = 1f;
        [SerializeField] private Vector2 pan;
        private bool fitOnDraw;
        private bool panning;
        private ResearchMapPlacement draggedNode;
        private Vector2 dragOffset;
        private bool dragMoved;

        private Vector2 ToScreen(Vector2 point) => canvas.center + pan + new Vector2(point.x, -point.y) * zoom;

        private Vector2 ToMap(Vector2 point)
        {
            Vector2 p = (point - canvas.center - pan) / zoom;
            return new Vector2(p.x, -p.y);
        }

        private Rect NodeRect(Vector2 mapPosition)
        {
            Vector2 size = Vector2.one * (NodeSize * zoom);
            return new Rect(ToScreen(mapPosition) - size * .5f, size);
        }

        private void FitMap()
        {
            var positions = map.nodes.Where(x => x != null).Select(x => x.position).ToArray();
            if (positions.Length == 0)
            {
                zoom = 1f;
                pan = Vector2.zero;
                return;
            }
            Vector2 min = positions.Aggregate(Vector2.Min);
            Vector2 max = positions.Aggregate(Vector2.Max);
            Vector2 span = max - min + Vector2.one * (NodeSize + 90f);
            zoom = Mathf.Clamp(Mathf.Min(canvas.width / span.x, canvas.height / span.y), MinimumZoom, 1.3f);
            Vector2 center = (min + max) * .5f;
            pan = -new Vector2(center.x, -center.y) * zoom;
        }

        private void DrawCanvas()
        {
            int control = GUIUtility.GetControlID(FocusType.Passive, canvas);
            if (fitOnDraw) { FitMap(); fitOnDraw = false; }
            HandleCanvasEvents(control);
            if (Event.current.type != EventType.Repaint) return;

            GUI.BeginClip(canvas);
            var area = new Rect(0f, 0f, canvas.width, canvas.height);
            EditorGUI.DrawRect(area, CanvasColor);
            DrawGrid(area);
            DrawLinks(area);
            foreach (var node in map.nodes)
            {
                if (node == null) continue;
                Rect rect = NodeRect(node.position);
                rect.position -= canvas.position;
                if (!area.Overlaps(rect)) continue;
                var definition = node.id == selectedId && draft != null ? draft : node.definition;
                DrawNodePreview(rect, definition, node.id == selectedId && draft != null ? draftPrices : node, node.id == selectedId);
                if (rect.width >= 54f)
                {
                    string title = definition == draft && draft != null ? draft.presentation.authoredTitle : NameOf(definition);
                    var label = new Rect(rect.x + 3f, rect.yMax - 16f, rect.width - 6f, 14f);
                    EditorGUI.DrawRect(label, new Color(.03f, .05f, .075f, .9f));
                    GUI.Label(label, title, EditorStyles.whiteMiniLabel);
                }
            }
            Vector2 mouse = Event.current.mousePosition + canvas.position;
            if (draggedNode != null && dragMoved)
                DrawDragPreview(mouse);
            else if (!string.IsNullOrEmpty(connectingId))
            {
                var source = map.nodes.Find(node => node != null && node.id == connectingId);
                var target = canvas.Contains(mouse) ? NodeAt(mouse) : null;
                if (source != null && target != null && target != source) DrawConnectionPreview(source, target);
            }
            else if (area.Contains(Event.current.mousePosition))
            {
                Vector2 target = ResearchMapDefinition.CellPosition(ResearchMapDefinition.CellAt(ToMap(mouse)));
                if (CanPlace(null, target, out _))
                {
                    Rect preview = NodeRect(target);
                    preview.position -= canvas.position;
                    DrawOutline(preview, new Color(.37f, .68f, .81f, .5f));
                }
            }
            GUI.Label(new Rect(8f, area.height - 22f, area.width - 16f, 18f), map.useGridLayout
                ? $"격자 150  ·  노드 {map.nodes.Count}개  ·  {zoom:P0}"
                : "이전 배치  ·  ‘격자 정렬’로 기존 노드를 격자에 맞출 수 있습니다.", EditorStyles.whiteMiniLabel);
            GUI.EndClip();
        }

        private void DrawGrid(Rect area)
        {
            float spacing = ResearchMapDefinition.GridSpacing * zoom;
            Vector2 origin = ToScreen(Vector2.zero) - canvas.position;
            var lineColor = new Color(.35f, .52f, .70f, .24f);
            for (float x = Mathf.Repeat(origin.x, spacing); x < area.width; x += spacing)
                EditorGUI.DrawRect(new Rect(x, 0, 1f, area.height), lineColor);
            for (float y = Mathf.Repeat(origin.y, spacing); y < area.height; y += spacing)
                EditorGUI.DrawRect(new Rect(0, y, area.width, 1f), lineColor);
            var axis = new Color(.39f, .71f, .92f, .45f);
            if (origin.x >= 0f && origin.x < area.width) EditorGUI.DrawRect(new Rect(origin.x, 0, 1f, area.height), axis);
            if (origin.y >= 0f && origin.y < area.height) EditorGUI.DrawRect(new Rect(0, origin.y, area.width, 1f), axis);
        }

        private void DrawLinks(Rect area)
        {
            var byId = map.nodes.Where(x => x != null && !string.IsNullOrWhiteSpace(x.id))
                .GroupBy(x => x.id).ToDictionary(group => group.Key, group => group.First());
            Handles.BeginGUI();
            Color previous = Handles.color;
            foreach (var node in byId.Values)
            {
                if (node.prerequisites == null) continue;
                foreach (string id in node.prerequisites)
                {
                    if (id == null || !byId.TryGetValue(id, out var parent)) continue;
                    Vector2 a = ToScreen(parent.position) - canvas.position;
                    Vector2 b = ToScreen(node.position) - canvas.position;
                    float margin = ResearchLinkLayout.LaneOffset * zoom;
                    if (Mathf.Max(a.x, b.x) < -margin || Mathf.Min(a.x, b.x) > area.width + margin ||
                        Mathf.Max(a.y, b.y) < -margin || Mathf.Min(a.y, b.y) > area.height + margin) continue;
                    DrawLink(parent.position, node.position, LinkColor);
                }
            }
            Handles.color = previous;
            Handles.EndGUI();
        }

        private void DrawLink(Vector2 source, Vector2 target, Color color)
        {
            if (source == target) return;
            var path = ResearchLinkLayout.GetPath(source, target);
            var points = new Vector3[path.Length];
            for (int i = 0; i < path.Length; i++) points[i] = ToScreen(path[i]) - canvas.position;

            var first = points[1] - points[0];
            var last = points[^1] - points[^2];
            float inset = NodeSize * zoom * .5f;
            points[0] += first.normalized * Mathf.Min(inset, first.magnitude * .45f);
            points[^1] -= last.normalized * Mathf.Min(inset, last.magnitude * .45f);
            Handles.color = color;
            Handles.DrawAAPolyLine(3f, points);
            Vector2 end = points[^1];
            Vector2 direction = last.normalized;
            Vector2 side = new Vector2(-direction.y, direction.x) * Mathf.Max(3f, 5f * zoom);
            Vector2 arrowBase = end - direction * Mathf.Max(6f, 9f * zoom);
            Handles.DrawAAConvexPolygon(end, arrowBase + side, arrowBase - side);
        }

        private ResearchMapPlacement NodeAt(Vector2 mouse) =>
            map.nodes.LastOrDefault(node => node != null && NodeRect(node.position).Contains(mouse));

        private Vector2 DragDestination(Vector2 mouse) =>
            ResearchMapDefinition.CellPosition(ResearchMapDefinition.CellAt(ToMap(mouse) - dragOffset));

        private void DrawDragPreview(Vector2 mouse)
        {
            if (!canvas.Contains(mouse)) return;
            var target = NodeAt(mouse);
            if (target == draggedNode) return;
            if (target != null)
            {
                DrawConnectionPreview(draggedNode, target);
                return;
            }

            Vector2 point = DragDestination(mouse);
            Rect ghost = NodeRect(point);
            ghost.position -= canvas.position;
            Color tint = CanPlace(draggedNode, point, out _) ? ValidDropColor : InvalidDropColor;
            EditorGUI.DrawRect(ghost, new Color(tint.r, tint.g, tint.b, .23f));
            DrawOutline(ghost, tint);
        }

        private void DrawConnectionPreview(ResearchMapPlacement source, ResearchMapPlacement target)
        {
            Color color = CanConnect(source, target, out _) ? ValidDropColor : InvalidDropColor;
            Handles.BeginGUI();
            Color previous = Handles.color;
            DrawLink(source.position, target.position, color);
            Handles.color = previous;
            Handles.EndGUI();
            Rect outline = NodeRect(target.position);
            outline.position -= canvas.position;
            DrawOutline(outline, color, 2f);
        }

        private void HandleCanvasEvents(int control)
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                if (GUIUtility.hotControl != control && string.IsNullOrEmpty(connectingId)) return;
                if (GUIUtility.hotControl == control) GUIUtility.hotControl = 0;
                CancelDrag();
                connectingId = null;
                status = "이동 또는 연결을 취소했습니다.";
                e.Use();
                Repaint();
                return;
            }
            if (GUIUtility.hotControl == control)
            {
                if (e.type == EventType.MouseDrag)
                {
                    if (panning) pan += e.delta;
                    dragMoved = true;
                    e.Use();
                    Repaint();
                }
                else if (e.type == EventType.MouseUp)
                {
                    if (panning && e.button == 0 && !dragMoved && !string.IsNullOrEmpty(connectingId))
                    {
                        connectingId = null;
                        status = "연결을 취소했습니다.";
                    }
                    FinishNodeDrag(e.mousePosition);
                    GUIUtility.hotControl = 0;
                    CancelDrag();
                    e.Use();
                    Repaint();
                }
                return;
            }
            if (!canvas.Contains(e.mousePosition)) return;
            if (e.type == EventType.MouseMove)
            {
                Repaint();
                return;
            }
            if (e.type == EventType.ScrollWheel)
            {
                Vector2 point = ToMap(e.mousePosition);
                zoom = Mathf.Clamp(zoom * (e.delta.y < 0f ? 1.12f : 1f / 1.12f), MinimumZoom, 2f);
                pan += e.mousePosition - ToScreen(point);
                e.Use();
                Repaint();
                return;
            }
            if (e.type != EventType.MouseDown) return;

            var hit = NodeAt(e.mousePosition);
            if (e.button == 1)
            {
                ShowCanvasMenu(hit, e.mousePosition);
                e.Use();
                return;
            }
            if (e.button != 0 && e.button != 2) return;

            if (e.button == 0 && hit != null && !string.IsNullOrEmpty(connectingId))
            {
                var source = map.nodes.Find(node => node != null && node.id == connectingId);
                connectingId = null;
                Connect(source, hit);
                SelectNode(hit.id);
                e.Use();
                return;
            }
            GUIUtility.hotControl = control;
            if (e.button == 2 || hit == null) panning = true;
            else
            {
                SelectNode(hit.id);
                draggedNode = hit;
                dragOffset = ToMap(e.mousePosition) - hit.position;
            }
            e.Use();
            Repaint();
        }

        private void FinishNodeDrag(Vector2 mouse)
        {
            var source = draggedNode;
            if (source == null || !dragMoved || !canvas.Contains(mouse)) return;
            var target = NodeAt(mouse);
            if (target == source) return;
            if (target == null) MoveNode(source, DragDestination(mouse));
            else if (Connect(source, target)) SelectNode(target.id);
        }

        private void CancelDrag()
        {
            draggedNode = null;
            dragMoved = false;
            panning = false;
        }

        private void ShowCanvasMenu(ResearchMapPlacement node, Vector2 mouse)
        {
            var menu = new GenericMenu();
            var anchor = GUIUtility.GUIToScreenRect(new Rect(mouse, Vector2.zero));
            Vector2Int cell = ResearchMapDefinition.CellAt(ToMap(mouse));
            if (node == null)
            {
                if (CanPlace(null, ResearchMapDefinition.CellPosition(cell), out _))
                    menu.AddItem(new GUIContent("이 칸에 노드 추가"), false, () => RequestNewNode(anchor, cell, null));
                else menu.AddDisabledItem(new GUIContent("다른 노드와 너무 가깝습니다"));
            }
            else
            {
                SelectNode(node.id);
                menu.AddItem(new GUIContent("연구 종류 선택"), false, () => RequestDefinitionPicker(anchor, node));
                menu.AddItem(new GUIContent("후행 노드 연결"), false, () => BeginConnecting(node));
                menu.AddSeparator("");
                menu.AddItem(new GUIContent("노드 복제"), false, () => Duplicate(node));
                menu.AddItem(new GUIContent("노드 삭제"), false, () => Delete(node));
            }
            menu.ShowAsContext();
            Repaint();
        }

        private bool CanPlace(ResearchMapPlacement moving, Vector2 point, out string error)
        {
            foreach (var other in map.nodes)
            {
                if (other == null || other == moving) continue;
                Vector2 distance = point - other.position;
                if (Mathf.Abs(distance.x) < 120f && Mathf.Abs(distance.y) < 120f)
                {
                    error = "이 칸은 이미 사용 중이거나 다른 노드와 너무 가깝습니다.";
                    return false;
                }
            }
            error = null;
            return true;
        }

        private void MoveNode(ResearchMapPlacement node, Vector2 point)
        {
            if (node.position == point) return;
            if (!CanPlace(node, point, out string error)) { status = error; return; }
            Undo.RecordObject(map, "연구 노드 격자 이동");
            node.position = point;
            EditorUtility.SetDirty(map);
            status = NameOf(node.definition) + " 위치를 이동했습니다.";
        }

        private Vector2Int FindFreeCell(Vector2Int origin)
        {
            int limit = map.nodes.Count + 1;
            for (int distance = 0; distance <= limit; distance++)
            {
                for (int x = -distance; x <= distance; x++)
                {
                    int y = distance - Mathf.Abs(x);
                    var north = origin + new Vector2Int(x, y);
                    if (CanPlace(null, ResearchMapDefinition.CellPosition(north), out _)) return north;
                    if (y == 0) continue;
                    var south = origin + new Vector2Int(x, -y);
                    if (CanPlace(null, ResearchMapDefinition.CellPosition(south), out _)) return south;
                }
            }
            throw new InvalidOperationException("비어 있는 격자 칸을 찾지 못했습니다.");
        }

        private void SnapWholeMap()
        {
            var occupied = new HashSet<Vector2Int>();
            Undo.RecordObject(map, "연구 맵 격자 정렬");
            foreach (var node in map.nodes.Where(x => x != null).OrderBy(x => x.position.sqrMagnitude))
            {
                var origin = ResearchMapDefinition.CellAt(node.position);
                var cell = origin;
                for (int distance = 1; occupied.Contains(cell); distance++)
                {
                    // Look around the same node before sending it to an unrelated part of the board.
                    foreach (var candidate in EdgeCells(origin, distance))
                        if (!occupied.Contains(candidate)) { cell = candidate; break; }
                }
                occupied.Add(cell);
                node.position = ResearchMapDefinition.CellPosition(cell);
            }
            map.useGridLayout = true;
            EditorUtility.SetDirty(map);
            FitMap();
            status = "격자에 맞췄습니다.";
            Repaint();
        }

        private static IEnumerable<Vector2Int> EdgeCells(Vector2Int origin, int distance)
        {
            for (int x = -distance; x <= distance; x++)
            {
                int y = distance - Mathf.Abs(x);
                yield return origin + new Vector2Int(x, y);
                if (y != 0) yield return origin + new Vector2Int(x, -y);
            }
        }

        private void BeginConnecting(ResearchMapPlacement node)
        {
            connectingId = node.id;
            status = "후행 노드를 클릭하세요. 빈 공간을 드래그해 이동하고 Esc로 취소할 수 있습니다.";
            Repaint();
        }

        private bool CanConnect(ResearchMapPlacement source, ResearchMapPlacement target, out string error)
        {
            if (source == null || target == null || target == source || target.prerequisites?.Contains(source.id) == true)
            {
                error = "자기 자신 또는 이미 연결된 노드는 연결할 수 없습니다.";
                return false;
            }
            if (source.position == target.position)
            {
                error = "서로 다른 위치에 있는 노드를 연결해 주세요.";
                return false;
            }
            if (HasAncestor(source, target.id, new HashSet<string>()))
            {
                error = "순환 연결을 만들 수 없습니다.";
                return false;
            }
            error = null;
            return true;
        }

        private bool Connect(ResearchMapPlacement source, ResearchMapPlacement target)
        {
            if (!CanConnect(source, target, out string error))
            {
                status = error;
                return false;
            }
            Undo.RecordObject(map, "연구 선행 노드 연결");
            target.prerequisites ??= new List<string>();
            target.prerequisites.Add(source.id);
            target.requiredPrerequisites = Mathf.Max(1, target.requiredPrerequisites);
            EditorUtility.SetDirty(map);
            status = "선행 노드를 연결했습니다.";
            return true;
        }

        private bool HasAncestor(ResearchMapPlacement node, string targetId, HashSet<string> visited)
        {
            if (node.id == targetId) return true;
            if (!visited.Add(node.id) || node.prerequisites == null) return false;
            foreach (string id in node.prerequisites)
            {
                var parent = map.nodes.Find(candidate => candidate != null && candidate.id == id);
                if (parent != null && HasAncestor(parent, targetId, visited)) return true;
            }
            return false;
        }

        private static void DrawOutline(Rect rect, Color color, float width = 1f)
        {
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, width), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - width, rect.width, width), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, width, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - width, rect.y, width, rect.height), color);
        }
    }
}
