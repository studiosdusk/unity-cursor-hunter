using System;
using System.Collections.Generic;
using System.Linq;
using CursorHunter.Progression.ResearchPrototype;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace CursorHunter.Progression.Editor
{
    public sealed partial class ResearchMapEditorWindow : EditorWindow
    {
        private const string MapsFolder = "Assets/CursorHunter/Progression/ResearchPrototype/Maps";
        private const float InspectorWidth = 380f;
        [SerializeField] private ResearchMapDefinition map;
        [SerializeField] private string selectedId;
        private string status;
        private string connectingId;
        private Vector2 inspectorScroll;
        private Rect canvas;
        private bool clearNodeInputFocus;
        private bool cacheInvalid = true;
        private ResearchMapDefinition[] versions;
        private ResearchDefinition[] definitions;
        private string[] versionLabels;
        private StringTable koreanTable;
        private ResearchTestNode previewPrefab;
        private PopupWindowContent pendingPicker;
        private Rect pendingPickerRect;

        [MenuItem("Tools/Cursor Hunter/연구 맵 에디터")]
        public static void Open()
        {
            var window = GetWindow<ResearchMapEditorWindow>();
            window.titleContent = new GUIContent("연구 맵 에디터");
            window.minSize = new Vector2(890f, 500f);
            window.Show();
        }

        private void OnEnable()
        {
            wantsMouseMove = true;
            EditorApplication.projectChanged += InvalidateCache;
            Undo.undoRedoPerformed += OnUndo;
            cacheInvalid = true;
            if (map == null)
                SwitchMap(ResearchMapEditorService.FindMap()?.appliedVersion ??
                    AssetDatabase.LoadAssetAtPath<ResearchMapDefinition>(MapsFolder + "/ResearchMap_v1.asset"));
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= InvalidateCache;
            Undo.undoRedoPerformed -= OnUndo;
            DiscardDraft();
        }

        private void OnUndo()
        {
            CancelDrag();
            connectingId = null;
            DiscardDraft();
            InvalidateCache();
        }

        private void InvalidateCache()
        {
            cacheInvalid = true;
            Repaint();
        }

        internal static void InvalidateOpenWindows()
        {
            foreach (var window in Resources.FindObjectsOfTypeAll<ResearchMapEditorWindow>())
                window.InvalidateCache();
        }

        private void EnsureCache()
        {
            if (!cacheInvalid) return;
            cacheInvalid = false;
            versions = AssetsOfType<ResearchMapDefinition>().OrderBy(x => x.versionId, StringComparer.Ordinal).ToArray();
            RefreshVersionLabels();
            koreanTable = LocalizationEditorSettings.GetStringTableCollection("Research")?.GetTable("ko") as StringTable;
            definitions = AssetsOfType<ResearchDefinition>().Where(x => x.gameplay != null)
                .OrderBy(NameOf).ThenBy(x => x.stableId, StringComparer.Ordinal).ToArray();
            IndexResearchSubjects();
            previewPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ResearchMapEditorService.PrefabPath)?.GetComponent<ResearchTestNode>();
            LoadMonsters();
        }

        private static IEnumerable<T> AssetsOfType<T>() where T : UnityEngine.Object =>
            AssetDatabase.FindAssets("t:" + typeof(T).Name).Select(AssetDatabase.GUIDToAssetPath)
                .Select(path => AssetDatabase.LoadAssetAtPath<T>(path)).Where(asset => asset != null);

        private void RefreshVersionLabels()
        {
            versionLabels = new[] { "맵 버전 선택" }.Concat(versions.Select(x => x.versionId + "  (" + x.name + ")")).ToArray();
        }

        private string NameOf(ResearchDefinition definition)
        {
            if (definition == null) return "연구 미지정";
            var presentation = definition.presentation;
            if (presentation == null) return definition.name;
            if (presentation.HasAuthoredText) return presentation.authoredTitle;
            return koreanTable?.GetEntry(presentation.textKey + ".title")?.Value ?? definition.name;
        }

        private string DescriptionOf(ResearchDefinition definition)
        {
            var presentation = definition?.presentation;
            if (presentation == null) return "";
            if (presentation.HasAuthoredText) return presentation.authoredDescription;
            return koreanTable?.GetEntry(presentation.textKey + ".description")?.Value ?? "";
        }

        private void OnGUI()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("플레이를 종료한 뒤 연구 맵을 편집할 수 있습니다.", MessageType.Info);
                return;
            }

            if (Event.current.type == EventType.Layout || definitions == null) EnsureCache();
            const float header = 44f;
            canvas = new Rect(0, header, Mathf.Max(100f, position.width - InspectorWidth), Mathf.Max(1f, position.height - header));
            GUILayout.BeginArea(new Rect(0, 0, position.width, header));
            DrawToolbar();
            GUILayout.EndArea();
            if (map == null)
            {
                EditorGUI.HelpBox(new Rect(8, header + 10, position.width - 16, 58),
                    "맵 버전을 선택하거나, Main 씬의 배치를 가져오세요. 새 버전으로 빈 연구 맵을 만들 수도 있습니다.", MessageType.Info);
                return;
            }

            DrawCanvas();
            if (clearNodeInputFocus)
            {
                GUI.FocusControl(null);
                GUIUtility.keyboardControl = 0;
                EditorGUIUtility.editingTextField = false;
                clearNodeInputFocus = false;
            }
            DrawInspector(new Rect(canvas.xMax + 1f, header, InspectorWidth - 1f, canvas.height));
            if (pendingPicker != null && Event.current.type == EventType.Repaint)
            {
                var picker = pendingPicker;
                pendingPicker = null;
                PopupWindow.Show(GUIUtility.ScreenToGUIRect(pendingPickerRect), picker);
            }
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                int current = Array.IndexOf(versions, map);
                int next = EditorGUILayout.Popup(current + 1, versionLabels, EditorStyles.toolbarPopup, GUILayout.Width(205)) - 1;
                if (next != current) SwitchMap(next >= 0 ? versions[next] : null);
                if (GUILayout.Button("현재 씬 버전", EditorStyles.toolbarButton))
                {
                    var applied = ResearchMapEditorService.FindMap()?.appliedVersion;
                    if (applied != null) SwitchMap(applied);
                    else status = "Main 씬을 열거나 ‘씬에서 가져오기’를 사용하세요.";
                }
                if (GUILayout.Button("씬에서 가져오기", EditorStyles.toolbarButton)) CaptureScene();
                if (GUILayout.Button("새 버전", EditorStyles.toolbarButton)) NewVersion(false);
                using (new EditorGUI.DisabledScope(map == null))
                {
                    if (GUILayout.Button("버전 복제", EditorStyles.toolbarButton)) NewVersion(true);
                    if (GUILayout.Button("저장 및 Main 적용", EditorStyles.toolbarButton)) SaveAndApply();
                    if (GUILayout.Button("검증", EditorStyles.toolbarButton)) ValidateMap();
                    if (GUILayout.Button("씬과 비교", EditorStyles.toolbarButton)) CompareScene();
                }
                GUILayout.FlexibleSpace();
            }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                using (new EditorGUI.DisabledScope(map == null))
                {
                    Rect addRect = GUILayoutUtility.GetRect(new GUIContent("+ 노드 추가"), EditorStyles.toolbarButton, GUILayout.Width(80));
                    if (GUI.Button(addRect, "+ 노드 추가", EditorStyles.toolbarButton))
                        RequestNewNode(GUIUtility.GUIToScreenRect(addRect), FindFreeCell(ResearchMapDefinition.CellAt(ToMap(canvas.center))), null);
                    if (GUILayout.Button("맵 맞춤", EditorStyles.toolbarButton, GUILayout.Width(62))) FitMap();
                    if (GUILayout.Button("격자 정렬", EditorStyles.toolbarButton, GUILayout.Width(65))) SnapWholeMap();
                    if (GUILayout.Button("맵 설정", EditorStyles.toolbarButton, GUILayout.Width(60))) SelectNode(null);
                }
                GUILayout.Label(status ?? "다른 노드 위에 놓아 연결  ·  빈 칸으로 이동  ·  휠로 확대/축소", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
            }
        }

        private void SwitchMap(ResearchMapDefinition next)
        {
            if (map == next) return;
            map = next;
            connectingId = null;
            CancelDrag();
            SelectNode(null);
            fitOnDraw = true;
            status = null;
        }

        private ResearchMapPlacement Selected() => map?.nodes?.Find(node => node != null && node.id == selectedId);

        private void SelectNode(string id)
        {
            if (selectedId == id) return;
            DiscardDraft();
            selectedId = id;
            shownRank = 1;
            inspectorScroll = Vector2.zero;
            clearNodeInputFocus = true;
            Repaint();
        }

        private void CaptureScene()
        {
            try
            {
                var sceneMap = ResearchMapEditorService.FindMap();
                if (sceneMap == null) throw new InvalidOperationException("Main 씬을 먼저 열어 주세요.");
                var captured = ResearchMapEditorService.Capture(sceneMap, NextVersion());
                SaveNew(captured);
                Undo.RecordObject(sceneMap, "씬 연구 맵 변경사항 보관");
                sceneMap.appliedVersion = captured;
                sceneMap.appliedSceneFingerprint = ResearchMapEditorService.Fingerprint(sceneMap);
                EditorSceneManager.MarkSceneDirty(sceneMap.gameObject.scene);
                status = "Main의 현재 배치를 새 버전으로 가져왔습니다.";
            }
            catch (Exception ex) { ResearchMapErrorsWindow.Open(new[] { ex.Message }); }
        }

        private string NextVersion()
        {
            var existing = AssetsOfType<ResearchMapDefinition>().Select(x => x.versionId).ToHashSet();
            int number = 1;
            while (existing.Contains("v" + number)) number++;
            return "v" + number;
        }

        private void NewVersion(bool copy)
        {
            var created = copy ? Instantiate(map) : CreateInstance<ResearchMapDefinition>();
            created.versionId = NextVersion();
            if (!copy) created.useGridLayout = true;
            SaveNew(created);
            status = copy ? "맵을 복제했습니다. 기존 배치 ID와 정의를 유지합니다." : "빈 격자 맵을 만들었습니다. 노드를 추가하세요.";
        }

        private void SaveNew(ResearchMapDefinition created)
        {
            string path = AssetDatabase.GenerateUniqueAssetPath(MapsFolder + "/ResearchMap_" + created.versionId + ".asset");
            AssetDatabase.CreateAsset(created, path);
            AssetDatabase.SaveAssetIfDirty(created);
            SwitchMap(created);
            InvalidateCache();
        }

        private void ValidateMap()
        {
            var target = ResearchMapEditorService.FindMap();
            var errors = target != null ? ResearchMapEditorService.GetApplyErrors(map, target) : ResearchMapEditorService.Validate(map);
            if (errors.Count == 0)
                EditorUtility.DisplayDialog("검증 완료", "현재 맵에 오류가 없습니다.", "확인");
            else ResearchMapErrorsWindow.Open(errors);
        }

        private void CompareScene()
        {
            var sceneMap = ResearchMapEditorService.FindMap();
            if (sceneMap == null)
            {
                EditorUtility.DisplayDialog("씬을 찾을 수 없습니다", "Main 씬을 먼저 열어 주세요.", "확인");
                return;
            }
            ResearchMapDefinition snapshot = null;
            try
            {
                snapshot = ResearchMapEditorService.Capture(sceneMap, "scene");
                var before = snapshot.nodes.ToDictionary(x => x.id);
                var after = map.nodes.Where(x => x != null && !string.IsNullOrEmpty(x.id)).ToDictionary(x => x.id);
                var lines = new List<string>();
                foreach (var id in before.Keys.Except(after.Keys)) lines.Add("삭제 · " + NameOf(before[id].definition));
                foreach (var id in after.Keys.Except(before.Keys)) lines.Add("추가 · " + NameOf(after[id].definition));
                foreach (var id in before.Keys.Intersect(after.Keys))
                {
                    var a = before[id];
                    var b = after[id];
                    var changes = new List<string>();
                    if (a.definition != b.definition) changes.Add("연구 정의");
                    if (a.position != b.position) changes.Add("위치");
                    if (a.requiredPrerequisites != b.requiredPrerequisites || !a.prerequisites.SequenceEqual(b.prerequisites)) changes.Add("선행 조건");
                    if (a.costs.Length != (b.costs?.Length ?? 0) ||
                        Enumerable.Range(0, a.costs.Length).Any(i => !a.GetPrice(i).Matches(b.GetPrice(i)))) changes.Add("비용");
                    if (changes.Count > 0) lines.Add(NameOf(b.definition) + " · " + string.Join(", ", changes));
                }
                EditorUtility.DisplayDialog("씬과 버전 비교", lines.Count == 0 ? "차이가 없습니다." : string.Join("\n", lines), "확인");
            }
            catch (Exception ex) { ResearchMapErrorsWindow.Open(new[] { ex.Message }); }
            finally { if (snapshot != null) DestroyImmediate(snapshot); }
        }

        private void SaveAndApply()
        {
            if (draft != null)
            {
                status = "오른쪽의 ‘이 노드의 정의로 저장’ 또는 ‘편집 닫기’를 먼저 눌러 주세요.";
                return;
            }
            try
            {
                var errors = ResearchMapEditorService.Validate(map);
                if (errors.Count == 0) errors = ResearchMapEditorService.SaveToScene(map, ResearchMapEditorService.MainScene);
                if (errors.Count > 0)
                {
                    status = "저장하지 못했습니다. 오류 목록을 확인해 주세요.";
                    ResearchMapErrorsWindow.Open(errors);
                    return;
                }
                status = map.versionId + " 맵과 Main 씬을 저장했습니다.";
            }
            catch (Exception ex) { ResearchMapErrorsWindow.Open(new[] { "저장 실패 · " + ex.Message }); }
        }
    }
}
