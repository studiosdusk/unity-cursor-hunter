using System;
using System.Collections.Generic;
using System.Linq;
using CursorHunter.Contracts;
using CursorHunter.Data;
using CursorHunter.Progression.ResearchPrototype;
using UnityEditor;
using UnityEngine;

namespace CursorHunter.Progression.Editor
{
    public sealed partial class ResearchMapEditorWindow
    {
        private const string DefinitionFolder = "Assets/CursorHunter/Progression/ResearchPrototype";
        private static readonly string[] GemIds = { "gem.garnet", "gem.topaz", "gem.amethyst", "gem.sapphire", "gem.diamond", "gem.dragon" };
        private static readonly string[] GemNames = { "가넷", "토파즈", "자수정", "사파이어", "다이아몬드", "드래곤 스톤" };
        private static readonly string[] GemChoices = new[] { "젬스톤 선택" }.Concat(GemNames).ToArray();
        private static readonly string[] KindNames = { "커서 스탯", "스킬 해금", "스킬 강화", "몬스터 해금", "몬스터 생산량", "일반 필드 시간", "몬스터 스폰 시간 단축", "몬스터 가치 증가" };
        private static readonly string[] StatNames = { "공격력", "공격 범위", "공격 간격", "치명타 확률", "치명타 피해", "보스 피해" };
        private static readonly string[] DisplayNames = { "숫자", "퍼센트 포인트 (5 → 5%)", "비율 (0.05 → 5%)", "기본 범위 배율", "기본 범위 대비 %", "시간 (초)" };
        private static readonly (string Id, string Label)[] SkillStats =
        {
            ("damage", "피해량"), ("radius", "범위"), ("count", "개수"), ("simultaneousHits", "동시 타격 수"),
            ("cooldownSeconds", "재사용 대기 시간"), ("durationSeconds", "지속 시간"), ("damageMultiplier", "피해 배율"),
            ("firstCastDelaySeconds", "첫 발동 대기 시간"), ("hitIntervalSeconds", "타격 간격"),
            ("moveSpeedWorldUnitsPerSecond", "이동 속도"), ("directionChangeSeconds", "자유 이동 방향 전환 주기"),
            ("targetSearchIntervalSeconds", "표적 탐색 주기"), ("turnSpeedDegreesPerSecond", "초당 최대 회전 각도"),
            ("shrinkOutSeconds", "퇴장 시간"), ("explosionDelaySeconds", "폭발 대기 시간"),
            ("effectDurationSeconds", "연출 시간"), ("splashDamageMultiplier", "범위 피해 배율"),
            ("bossDamageMultiplier", "보스 피해 배율"), ("impactDelaySeconds", "명중 대기 시간"),
            ("sizeMultiplier", "크기 배율"), ("attackIntervalSeconds", "공격 간격"),
            ("detectionRadiusWorldUnits", "탐지 범위"), ("attackRangeWorldUnits", "공격 거리")
        };
        private static readonly string[] DirectionLabels = { "위", "오른쪽", "아래", "왼쪽" };

        private ResearchDefinition draft;
        private ResearchSubject draftSubject;
        private ResearchMapPlacement draftPrices;
        private ResearchCost[] copiedPrice;
        private MonsterDefinition[] monsters = Array.Empty<MonsterDefinition>();
        private readonly Dictionary<string, Sprite> monsterSprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private int shownRank = 1;

        private void LoadMonsters()
        {
            monsters = Resources.LoadAll<MonsterDefinition>("MonsterDefinitions")
                .Where(monster => ResearchDefinition.IsSupportedMonster(monster.MonsterId))
                .OrderBy(monster => monster.MonsterId, StringComparer.Ordinal).ToArray();
            monsterSprites.Clear();
            foreach (var monster in monsters)
            {
                if (monster.VisualPrefab == null) continue;
                // Combat prefabs also contain separate sprites for limbs, shadows and hit effects.
                var renderers = monster.VisualPrefab.GetComponentsInChildren<SpriteRenderer>(true);
                var body = renderers.FirstOrDefault(renderer => renderer.name == "Body" && renderer.sprite != null)
                    ?? renderers.FirstOrDefault(renderer => renderer.name == "Body_Fire" && renderer.sprite != null);
                if (body != null) monsterSprites[monster.MonsterId] = body.sprite;
            }
        }

        private static bool IsMonster(ResearchEffectKind kind) =>
            kind == ResearchEffectKind.MonsterUnlock || kind == ResearchEffectKind.MonsterProduction ||
            kind == ResearchEffectKind.MonsterSpawnIntervalReduction || kind == ResearchEffectKind.MonsterValue;

        private static bool IsSkill(ResearchEffectKind kind) =>
            kind == ResearchEffectKind.SkillUnlock || kind == ResearchEffectKind.SkillStat;

        private static bool IsUnlock(ResearchEffectKind kind) =>
            kind == ResearchEffectKind.SkillUnlock || kind == ResearchEffectKind.MonsterUnlock;

        private static string KindName(ResearchDefinition definition) =>
            definition?.gameplay == null ? "연구 미지정" : LabelAt(KindNames, (int)definition.gameplay.kind);

        private static string LabelAt(string[] labels, int index) =>
            index >= 0 && index < labels.Length ? labels[index] : "미지정";

        private Sprite MonsterSprite(string id) =>
            !string.IsNullOrWhiteSpace(id) && monsterSprites.TryGetValue(id, out Sprite sprite) ? sprite : null;

        private Sprite IconOf(ResearchDefinition definition)
        {
            var game = definition?.gameplay;
            if (game != null && IsMonster(game.kind))
                return MonsterSprite(game.targetId) ?? definition.icon;
            return definition?.icon;
        }

        private static Sprite GemSprite(string id) => GemstoneIconCatalog.LoadDefault()?.GetIcon(id);

        private static ResearchCost FreeCost() => new ResearchCost { currencyId = GemIds[0] };

        private void RequestNewNode(Rect anchor, Vector2Int cell, ResearchMapPlacement parent)
        {
            var target = map;
            ShowPicker(anchor, (subject, definition) =>
            {
                if (map != target || (parent != null && !target.nodes.Contains(parent))) return;
                AddPlacement(cell, parent, subject, definition);
            });
        }

        private void RequestDefinitionPicker(Rect anchor, ResearchMapPlacement node)
        {
            var target = map;
            ShowPicker(anchor, (subject, definition) =>
            {
                if (map != target || !target.nodes.Contains(node)) return;
                SelectNode(node.id);
                if (definition == null) StartDraft(node, subject);
                else AssignDefinition(node, definition);
            });
        }

        private void ShowPicker(Rect screenAnchor, Action<ResearchSubject, ResearchDefinition> onSelect)
        {
            pendingPickerRect = screenAnchor;
            pendingPicker = new DefinitionPicker(this, onSelect);
            Repaint();
        }

        private void AddPlacement(Vector2Int cell, ResearchMapPlacement parent, ResearchSubject subject, ResearchDefinition definition)
        {
            Vector2 point = ResearchMapDefinition.CellPosition(cell);
            if (!CanPlace(null, point, out string error)) { status = error; return; }
            Undo.RecordObject(map, "연구 노드 추가");
            var node = new ResearchMapPlacement { id = "node." + Guid.NewGuid().ToString("N"), position = point, definition = definition };
            ResizePrices(node, definition != null ? definition.MaxRank : 1);
            // The original unlock assets retain their legacy costs. New placements start with an editable price.
            if (definition != null && !definition.gameplay.IsDedicatedMonsterUnlock)
                for (int i = 0; i < node.costs.Length; i++)
                    if (new ResearchPrice(definition.ranks[i].cost).IsValid) node.costs[i] = definition.ranks[i].cost;
            if (parent != null)
            {
                node.prerequisites.Add(parent.id);
                node.requiredPrerequisites = 1;
            }
            map.nodes.Add(node);
            EditorUtility.SetDirty(map);
            SelectNode(node.id);
            if (definition == null) StartDraft(node, subject);
            status = definition == null ? "오른쪽에서 새 연구의 종류와 효과를 설정하세요." : NameOf(definition) + " 노드를 추가했습니다.";
            Repaint();
        }

        private void Duplicate(ResearchMapPlacement node)
        {
            Vector2Int cell = FindFreeCell(ResearchMapDefinition.CellAt(node.position));
            Undo.RecordObject(map, "연구 노드 복제");
            var copy = new ResearchMapPlacement
            {
                id = "node." + Guid.NewGuid().ToString("N"),
                definition = node.definition,
                position = ResearchMapDefinition.CellPosition(cell),
                costs = node.costs == null ? Array.Empty<ResearchCost>() : (ResearchCost[])node.costs.Clone(),
                extraCosts = ResearchRankExtraCosts.Copy(node.extraCosts)
            };
            map.nodes.Add(copy);
            EditorUtility.SetDirty(map);
            SelectNode(copy.id);
            status = "새 배치 ID로 비용과 연구 정의를 복제했습니다.";
        }

        private void Delete(ResearchMapPlacement node)
        {
            if (!EditorUtility.DisplayDialog("노드 삭제", "이 맵에서 노드와 연결을 삭제합니다. Main에 적용하면 기존 연구 구매 기록이 초기화됩니다.", "삭제", "취소")) return;
            Undo.RecordObject(map, "연구 노드 삭제");
            map.nodes.Remove(node);
            foreach (var candidate in map.nodes)
            {
                if (candidate?.prerequisites == null) continue;
                if (candidate.prerequisites.RemoveAll(id => id == node.id) > 0)
                    candidate.requiredPrerequisites = Mathf.Min(candidate.requiredPrerequisites, candidate.prerequisites.Count);
            }
            EditorUtility.SetDirty(map);
            SelectNode(null);
        }

        private void AssignDefinition(ResearchMapPlacement node, ResearchDefinition definition)
        {
            if (node.definition == definition) return;
            int count = definition.MaxRank;
            if ((node.costs?.Length ?? 0) > count &&
                !EditorUtility.DisplayDialog("최대 레벨 변경", "새 최대 레벨을 넘는 단계의 비용이 삭제됩니다.", "변경", "취소")) return;
            Undo.RecordObject(map, "연구 정의 교체");
            DiscardDraft();
            node.definition = definition;
            ResizePrices(node, count);
            EditorUtility.SetDirty(map);
            status = NameOf(definition) + "으로 교체했습니다. 비용을 확인해 주세요.";
            Repaint();
        }

        private static void ResizePrices(ResearchMapPlacement node, int count)
        {
            int previous = node.costs?.Length ?? 0;
            Array.Resize(ref node.costs, count);
            for (int i = previous; i < count; i++) node.costs[i] = FreeCost();
            if (node.extraCosts != null && node.extraCosts.Length > 0) Array.Resize(ref node.extraCosts, count);
        }

        private void StartDraft(ResearchMapPlacement node, ResearchSubject subject = null)
        {
            DiscardDraft();
            var source = subject == null ? node.definition : null;
            draftSubject = subject ?? (source == null ? null : SubjectsByCategory.SelectMany(group => group).FirstOrDefault(item => item.Matches(source)));
            draft = source != null ? Instantiate(source) : CreateInstance<ResearchDefinition>();
            draft.hideFlags = HideFlags.HideAndDontSave;
            draft.presentation ??= new ResearchPresentation();
            draft.gameplay ??= new ResearchGameplay();
            draft.presentation.authoredTitle = source != null ? NameOf(source) : subject?.Label ?? "";
            draft.presentation.authoredDescription = source != null ? DescriptionOf(source) : "";
            if (subject != null)
            {
                draft.usage = ResearchNodeUsage.Live;
                draft.gameplay.kind = subject.Effects[0];
                draft.gameplay.target = subject.Stat;
                draft.gameplay.targetId = subject.TargetId;
                if (draft.gameplay.kind == ResearchEffectKind.SkillStat) draft.gameplay.statId = "damage";
                draft.presentation.icon = SubjectIcon(subject);
            }
            draftPrices = new ResearchMapPlacement
            {
                costs = node.costs == null ? Array.Empty<ResearchCost>() : (ResearchCost[])node.costs.Clone(),
                extraCosts = ResearchRankExtraCosts.Copy(node.extraCosts)
            };
            if (subject != null)
            {
                var sample = definitionsBySubject[subject].FirstOrDefault();
                if (sample != null)
                {
                    draft.gameplay = JsonUtility.FromJson<ResearchGameplay>(JsonUtility.ToJson(sample.gameplay));
                    draft.presentation.valueDisplay = sample.presentation.valueDisplay;
                    draft.presentation.authoredDescription = DescriptionOf(sample);
                }
            }
            ResizeDraft(Mathf.Max(1, draft.MaxRank));
            Repaint();
        }

        private void DiscardDraft()
        {
            if (draft != null) DestroyImmediate(draft);
            draft = null;
            draftSubject = null;
            draftPrices = null;
        }

        private void ResizeDraft(int count)
        {
            count = Mathf.Clamp(count, 1, draft.gameplay.RankLimit);
            var ranks = draft.ranks;
            int previous = ranks.Length;
            Array.Resize(ref ranks, count);
            for (int i = previous; i < count; i++) ranks[i] = new ResearchRank { cost = FreeCost() };
            draft.ranks = ranks;
            ResizePrices(draftPrices, count);
            shownRank = Mathf.Clamp(shownRank, 1, Mathf.Max(1, count));
        }

        private void SaveDraft(ResearchMapPlacement node)
        {
            var presentation = draft.presentation;
            if (!presentation.HasAuthoredText || presentation.icon == null)
            {
                EditorUtility.DisplayDialog("연구 정의 확인", "제목, 설명, 아이콘을 입력해 주세요.", "확인");
                return;
            }
            string newId = "custom." + Guid.NewGuid().ToString("N");
            draft.stableId = newId;
            presentation.textKey = "research." + newId;
            if (!draft.TryValidate(out string error))
            {
                EditorUtility.DisplayDialog("효과 설정 확인", error, "확인");
                return;
            }
            for (int i = 0; i < draft.ranks.Length; i++)
                if (!draftPrices.GetPrice(i).IsValid)
                {
                    EditorUtility.DisplayDialog("비용 확인", $"{i + 1}레벨의 재화와 수량을 확인해 주세요.", "확인");
                    return;
                }

            var game = draft.gameplay;
            string uniqueKey = game.UniquePlacementKey;
            if (uniqueKey != null && map.nodes.Any(other => other != null && other != node &&
                other.definition?.gameplay?.UniquePlacementKey == uniqueKey))
            {
                EditorUtility.DisplayDialog("연구 중복", "같은 해금, 생산량 또는 같은 차수의 전투 시간 연구가 이미 있습니다.", "확인");
                return;
            }
            try
            {
                const string customFolder = DefinitionFolder + "/Custom";
                if (!AssetDatabase.IsValidFolder(customFolder)) AssetDatabase.CreateFolder(DefinitionFolder, "Custom");
                string path = AssetDatabase.GenerateUniqueAssetPath(customFolder + "/" + newId + ".asset");
                draft.hideFlags = HideFlags.None;
                AssetDatabase.CreateAsset(draft, path);
                Undo.RecordObject(map, "노드의 연구 정의 저장");
                node.definition = draft;
                node.costs = draftPrices.costs;
                node.extraCosts = draftPrices.extraCosts;
                AssetDatabase.SaveAssetIfDirty(draft);
                draft = null;
                draftSubject = null;
                draftPrices = null;
                EditorUtility.SetDirty(map);
                status = $"ResearchText.xlsx에 research.{newId}.title 및 .description의 공개 언어 번역을 입력한 뒤 Main에 적용하세요.";
                InvalidateCache();
            }
            catch (Exception ex)
            {
                if (draft != null && !AssetDatabase.Contains(draft)) draft.hideFlags = HideFlags.HideAndDontSave;
                ResearchMapErrorsWindow.Open(new[] { "연구 정의 저장 실패 · " + ex.Message });
            }
        }

        private void DrawInspector(Rect rect)
        {
            GUILayout.BeginArea(rect, EditorStyles.helpBox);
            inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll);
            float oldLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 105f;
            var node = Selected();
            if (node == null)
            {
                EditorGUILayout.LabelField("연구 맵 설정", EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                string version = EditorGUILayout.DelayedTextField("버전", map.versionId);
                string description = EditorGUILayout.DelayedTextField("설명", map.description);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(map, "맵 버전 정보 수정");
                    map.versionId = version;
                    map.description = description;
                    EditorUtility.SetDirty(map);
                    RefreshVersionLabels();
                }
                EditorGUILayout.HelpBox("격자에서 노드를 선택하세요. 빈 칸을 우클릭하거나 상단의 ‘노드 추가’를 누르면 종류를 선택할 수 있습니다.", MessageType.Info);
                if (!map.useGridLayout)
                    EditorGUILayout.HelpBox("기존 맵의 배치는 그대로 표시됩니다. 상단의 ‘격자 정렬’로 이 버전을 변환할 수 있습니다.", MessageType.None);
            }
            else DrawNodeInspector(node);
            GUILayout.Space(8f);
            EditorGUILayout.HelpBox("배치·연결·연구 정의가 바뀐 맵을 Main에 적용하면 다음 실행 때 기존 연구 구매 기록이 초기화됩니다. 비용만 수정한 경우 구매 기록은 유지됩니다.", MessageType.None);
            EditorGUIUtility.labelWidth = oldLabelWidth;
            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawNodeInspector(ResearchMapPlacement node)
        {
            var definition = draft != null ? draft : node.definition;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                Rect preview = GUILayoutUtility.GetRect(70f, 70f, GUILayout.Width(70f), GUILayout.Height(70f));
                DrawNodePreview(preview, definition, draft != null ? draftPrices : node, false);
                using (new EditorGUILayout.VerticalScope())
                {
                    EditorGUILayout.LabelField(KindName(definition), EditorStyles.miniLabel);
                    string title = draft != null ? draft.presentation.authoredTitle : NameOf(definition);
                    EditorGUILayout.LabelField(string.IsNullOrWhiteSpace(title) ? "새 연구" : title, EditorStyles.wordWrappedLabel);
                    EditorGUILayout.LabelField(node.id, EditorStyles.miniLabel);
                    string description = draft != null ? draft.presentation.authoredDescription : DescriptionOf(definition);
                    if (draft == null && !string.IsNullOrWhiteSpace(description))
                        EditorGUILayout.LabelField(description, EditorStyles.wordWrappedMiniLabel);
                }
            }
            if (definition?.gameplay != null && IsMonster(definition.gameplay.kind)) DrawMonster(definition.gameplay.targetId);
            if (draft == null)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    var content = new GUIContent("연구 종류 선택");
                    Rect pick = GUILayoutUtility.GetRect(content, EditorStyles.miniButton);
                    if (GUI.Button(pick, content, EditorStyles.miniButton)) RequestDefinitionPicker(GUIUtility.GUIToScreenRect(pick), node);
                    if (definition != null && GUILayout.Button("정의 편집", EditorStyles.miniButton))
                        StartDraft(node);
                }
            }
            if (draft != null)
            {
                EditorGUILayout.Space(6f);
                DrawDraftFields();
            }

            definition = draft != null ? draft : node.definition;
            if (definition != null && definition.ranks.Length > 0)
            {
                EditorGUILayout.Space(6f);
                DrawRank(node, definition);
            }

            if (draft != null)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("이 노드의 정의로 저장", GUILayout.Height(24f))) SaveDraft(node);
                    if (GUILayout.Button("편집 닫기", GUILayout.Height(24f))) DiscardDraft();
                }
            }
            EditorGUILayout.Space(9f);
            DrawGridPosition(node);
            EditorGUILayout.Space(7f);
            DrawPrerequisites(node);
        }

        private void DrawGridPosition(ResearchMapPlacement node)
        {
            EditorGUILayout.LabelField("배치", EditorStyles.boldLabel);
            Vector2Int current = ResearchMapDefinition.CellAt(node.position);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("격자 칸 (X, Y)");
                int x = EditorGUILayout.DelayedIntField(current.x);
                int y = EditorGUILayout.DelayedIntField(current.y);
                if (x != current.x || y != current.y)
                {
                    var cell = new Vector2Int(Mathf.Clamp(x, -1000, 1000), Mathf.Clamp(y, -1000, 1000));
                    MoveNode(node, ResearchMapDefinition.CellPosition(cell));
                }
            }
            if (node.position != ResearchMapDefinition.CellPosition(current))
            {
                if (GUILayout.Button("선택한 노드를 격자에 맞춤")) MoveNode(node, ResearchMapDefinition.CellPosition(current));
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("연결해 추가");
                for (int i = 0; i < Directions.Length; i++)
                {
                    Vector2Int target = current + Directions[i];
                    Vector2 point = ResearchMapDefinition.CellPosition(target);
                    Rect button = GUILayoutUtility.GetRect(new GUIContent(DirectionLabels[i]), EditorStyles.miniButton);
                    using (new EditorGUI.DisabledScope(!CanPlace(null, point, out _)))
                        if (GUI.Button(button, DirectionLabels[i], EditorStyles.miniButton))
                            RequestNewNode(GUIUtility.GUIToScreenRect(button), target, node);
                }
            }
        }

        private void DrawPrerequisites(ResearchMapPlacement node)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("선행 연구", EditorStyles.boldLabel);
                if (GUILayout.Button("이 노드에서 연결", EditorStyles.miniButton)) BeginConnecting(node);
            }
            var prerequisites = node.prerequisites;
            if (prerequisites == null || prerequisites.Count == 0)
            {
                EditorGUILayout.LabelField("연결 없음 · 처음부터 선택 가능", EditorStyles.miniLabel);
                return;
            }
            int needed = EditorGUILayout.IntSlider("필요한 선행 수", Mathf.Clamp(node.requiredPrerequisites, 1, prerequisites.Count), 1, prerequisites.Count);
            if (needed != node.requiredPrerequisites)
            {
                Undo.RecordObject(map, "연구 선행 수 설정");
                node.requiredPrerequisites = needed;
                EditorUtility.SetDirty(map);
            }

            int remove = -1;
            for (int i = 0; i < prerequisites.Count; i++)
            {
                var parent = map.nodes.Find(item => item != null && item.id == prerequisites[i]);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(parent != null ? NameOf(parent.definition) : prerequisites[i]);
                    if (GUILayout.Button("연결 삭제", EditorStyles.miniButton, GUILayout.Width(65f))) remove = i;
                }
            }
            if (remove < 0) return;
            Undo.RecordObject(map, "연구 연결 삭제");
            prerequisites.RemoveAt(remove);
            node.requiredPrerequisites = Mathf.Min(node.requiredPrerequisites, prerequisites.Count);
            EditorUtility.SetDirty(map);
        }

        private ResearchEffectKind DrawDraftKind(ResearchEffectKind current)
        {
            if (draftSubject == null)
                return (ResearchEffectKind)EditorGUILayout.Popup("효과 종류", (int)current, KindNames);

            var effects = draftSubject.Effects;
            if (effects.Length == 1)
            {
                EditorGUILayout.LabelField("효과 종류", KindNames[(int)effects[0]]);
                return effects[0];
            }
            var labels = effects.Select(effect => KindNames[(int)effect]).ToArray();
            return effects[EditorGUILayout.Popup("효과 종류", Array.IndexOf(effects, current), labels)];
        }

        private void DrawDraftFields()
        {
            var game = draft.gameplay;
            var presentation = draft.presentation;
            EditorGUILayout.LabelField("선택한 노드의 연구 정의", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("저장하면 이 노드에 적용할 별도 SO를 만듭니다.", EditorStyles.wordWrappedMiniLabel);
            if (draftSubject == null)
                draft.usage = (ResearchNodeUsage)EditorGUILayout.Popup("용도", (int)draft.usage, new[] { "테스트용", "실사용" });
            var kind = DrawDraftKind(game.kind);
            int previousTier = game.templateTier;
            bool kindChanged = kind != game.kind;
            if (kindChanged)
            {
                bool sameFamily = IsMonster(game.kind) && IsMonster(kind) ||
                    IsSkill(game.kind) && IsSkill(kind);
                if (!sameFamily) game.targetId = "";
                game.kind = kind;
                game.statId = kind == ResearchEffectKind.SkillStat ? "damage" : "";
                game.baselineValue = game.kind == ResearchEffectKind.FieldDuration ? 15f :
                    game.kind == ResearchEffectKind.MonsterProduction ? 1f : 0f;
                presentation.valueDisplay = kind == ResearchEffectKind.MonsterSpawnIntervalReduction ? ResearchValueDisplay.Seconds : ResearchValueDisplay.Number;
                ResizeDraft(draft.ranks.Length);
                for (int i = 0; i < draft.ranks.Length; i++)
                    draft.ranks[i].levelDelta = kind == ResearchEffectKind.MonsterSpawnIntervalReduction ? .1f :
                        kind == ResearchEffectKind.MonsterValue || kind == ResearchEffectKind.SkillStat ? 1f : 0f;
            }

            string previousTarget = game.targetId;
            string previousStat = game.statId;
            var previousCursorStat = game.target;
            if (draftSubject != null)
                EditorGUILayout.LabelField("연구 대상", draftSubject.Label);
            else if (game.kind == ResearchEffectKind.CursorStat)
                game.target = (ResearchStat)EditorGUILayout.Popup("커서 스탯", (int)game.target, StatNames);
            else if (IsMonster(game.kind))
            {
                var candidates = monsters.Where(x => game.kind != ResearchEffectKind.MonsterUnlock || x.MonsterId != ResearchGameplay.StartingMonsterId).ToArray();
                int index = Array.FindIndex(candidates, x => x.MonsterId == game.targetId);
                if (candidates.Length > 0)
                    game.targetId = candidates[Mathf.Max(0, EditorGUILayout.Popup("대상 몬스터", Mathf.Max(0, index), candidates.Select(x => x.DisplayName).ToArray()))].MonsterId;
                else EditorGUILayout.HelpBox("몬스터 정의를 찾을 수 없습니다.", MessageType.Warning);
            }
            else if (IsSkill(game.kind))
            {
                bool existingPet = game.targetId == LegacyPetId;
                int current = existingPet ? SkillSubjects.Length : Mathf.Max(0, Array.FindIndex(SkillSubjects, item => item.TargetId == game.targetId));
                int selected = EditorGUILayout.Popup("대상 스킬", current, existingPet ? SkillNamesWithPet : SkillNames);
                game.targetId = selected == SkillSubjects.Length ? LegacyPetId : SkillSubjects[selected].TargetId;
            }
            if (game.kind == ResearchEffectKind.SkillStat)
            {
                var stats = SkillStats.Where(x => SkillStatUpgrade.IsAllowed(game.targetId, x.Id) &&
                    (draftSubject == null || x.Id == "damage" || x.Id == "count")).ToArray();
                int index = Mathf.Max(0, Array.FindIndex(stats, x => x.Id == game.statId));
                game.statId = stats[EditorGUILayout.Popup("스킬 수치", index, stats.Select(x => x.Id == "count" ? "개수 증가" : x.Label).ToArray())].Id;
            }
            if (kindChanged || previousTarget != game.targetId || previousStat != game.statId || previousCursorStat != game.target)
            {
                var sample = definitions.Where(item => item.gameplay.templateTier > 0 && item.gameplay.kind == game.kind &&
                    item.gameplay.target == game.target && item.gameplay.targetId == game.targetId && item.gameplay.statId == game.statId)
                    .OrderBy(item => item.gameplay.templateTier == previousTier ? 0 : item.gameplay.templateTier).FirstOrDefault();
                if (sample != null)
                {
                    draft.gameplay = game = JsonUtility.FromJson<ResearchGameplay>(JsonUtility.ToJson(sample.gameplay));
                    ResizeDraft(sample.MaxRank);
                    presentation.valueDisplay = sample.presentation.valueDisplay;
                }
                else game.templateTier = 0;
            }
            Sprite monsterIcon = IsMonster(game.kind) ? MonsterSprite(game.targetId) : null;
            if (monsterIcon != null)
            {
                presentation.icon = monsterIcon;
            }
            else if (kindChanged || presentation.icon == null || previousTarget != game.targetId || previousStat != game.statId || previousCursorStat != game.target)
            {
                var sample = definitions.FirstOrDefault(x => x.gameplay.kind == game.kind && x.icon != null &&
                    (game.kind != ResearchEffectKind.CursorStat || x.gameplay.target == game.target) &&
                    (string.IsNullOrEmpty(game.targetId) || x.gameplay.targetId == game.targetId) &&
                    (string.IsNullOrEmpty(game.statId) || x.gameplay.statId == game.statId));
                var targetIcon = definitions.FirstOrDefault(x => x.gameplay.kind == ResearchEffectKind.SkillUnlock &&
                        x.gameplay.targetId == game.targetId && x.icon != null)?.icon;
                presentation.icon = sample?.icon ?? targetIcon ?? presentation.icon;
            }
            if (game.templateTier > 0 && !IsUnlock(game.kind))
                game.baselineValue = EditorGUILayout.FloatField("차수 시작 수치", game.baselineValue);
            else if (game.kind == ResearchEffectKind.FieldDuration || game.kind == ResearchEffectKind.MonsterProduction)
                game.baselineValue = EditorGUILayout.FloatField(game.kind == ResearchEffectKind.FieldDuration ? "기준 시간 (초)" : "기준 생산량", game.baselineValue);
            if (!IsUnlock(game.kind))
            {
                if (game.kind == ResearchEffectKind.MonsterSpawnIntervalReduction)
                    presentation.valueDisplay = ResearchValueDisplay.Seconds;
                else
                    presentation.valueDisplay = (ResearchValueDisplay)EditorGUILayout.Popup("수치 표시", (int)presentation.valueDisplay, DisplayNames);
                int count = game.RankLimit == 1 ? 1 : Mathf.Clamp(EditorGUILayout.DelayedIntField("최대 레벨", draft.ranks.Length), 1, game.RankLimit);
                if (game.RankLimit == 1) EditorGUILayout.LabelField("최대 레벨", "1회 강화");
                if (count != draft.ranks.Length)
                {
                    if (count >= draft.ranks.Length ||
                        EditorUtility.DisplayDialog("최대 레벨 줄이기", "제외되는 단계의 효과와 비용을 삭제합니다.", "변경", "취소"))
                        ResizeDraft(count);
                }
            }
            else
            {
                EditorGUILayout.LabelField("최대 레벨", "1회 해금");
                draft.ranks[0].levelDelta = 1f;
            }
            using (new EditorGUI.DisabledScope(monsterIcon != null))
                presentation.icon = (Sprite)EditorGUILayout.ObjectField("노드 아이콘", presentation.icon, typeof(Sprite), false);
            presentation.authoredTitle = EditorGUILayout.TextField("제목", presentation.authoredTitle);
            EditorGUILayout.LabelField("효과 설명");
            presentation.authoredDescription = EditorGUILayout.TextArea(presentation.authoredDescription, GUILayout.MinHeight(42f));
        }

        private void DrawRank(ResearchMapPlacement node, ResearchDefinition definition)
        {
            EditorGUILayout.LabelField("레벨별 효과와 비용", EditorStyles.boldLabel);
            int maxRank = definition.MaxRank;
            shownRank = maxRank == 1 ? 1 : EditorGUILayout.IntSlider("레벨 / " + maxRank, Mathf.Clamp(shownRank, 1, maxRank), 1, maxRank);
            int index = shownRank - 1;
            var game = definition.gameplay;
            if (!IsUnlock(game.kind))
            {
                if (game.templateTier > 0)
                {
                    float before = definition.TierTargetAtRank(index);
                    float after = definition.TierTargetAtRank(shownRank);
                    EditorGUILayout.LabelField("강화 전 수치", EffectValue(definition, before));
                    if (draft == null) EditorGUILayout.LabelField("강화 후 수치", EffectValue(definition, after));
                    else
                    {
                        EditorGUI.BeginChangeCheck();
                        float target = EditorGUILayout.DelayedFloatField("강화 후 수치", after);
                        if (EditorGUI.EndChangeCheck())
                        {
                            float newDelta = game.kind == ResearchEffectKind.MonsterSpawnIntervalReduction ? before - target : target - before;
                            // Editing one absolute target keeps the following authored targets in place.
                            if (index + 1 < maxRank)
                                draft.ranks[index + 1].levelDelta += draft.ranks[index].levelDelta - newDelta;
                            draft.ranks[index].levelDelta = newDelta;
                        }
                    }
                    EditorGUILayout.LabelField("이전 차수 완료 기준", TierSummary(definition), EditorStyles.wordWrappedMiniLabel);
                }
                else
                {
                    float baseline = game.kind == ResearchEffectKind.FieldDuration || game.kind == ResearchEffectKind.MonsterProduction
                        ? game.baselineValue : 0f;
                    float before = index == 0 ? baseline : definition.GetEffectValue(index);
                    if (draft != null)
                    {
                        string label = game.kind == ResearchEffectKind.MonsterSpawnIntervalReduction ? "단축 시간 (초)" :
                            game.kind == ResearchEffectKind.CursorStat && game.target == ResearchStat.Interval ? "변화량 (초, 음수)" : "이 레벨의 변화량";
                        draft.ranks[index].levelDelta = EditorGUILayout.FloatField(label, draft.ranks[index].levelDelta);
                    }
                    else EditorGUILayout.LabelField("이 레벨의 변화량", EffectValue(definition, definition.ranks[index].levelDelta));
                    float after = definition.GetEffectValue(shownRank);
                    if (game.kind == ResearchEffectKind.MonsterSpawnIntervalReduction)
                    {
                        var species = monsters.FirstOrDefault(item => item.MonsterId == game.targetId);
                        if (species != null)
                        {
                            before = species.BaseStats.SpawnIntervalSeconds;
                            after = ResearchEffectCalculator.ReducedSpawnInterval(before, after);
                        }
                    }
                    EditorGUILayout.LabelField("효과 미리 보기", EffectValue(definition, before) + "  →  " + EffectValue(definition, after));
                }
            }

            var prices = draft != null ? draftPrices : node;
            if (prices.costs == null || !definition.HasCostRows(prices.costs.Length) ||
                (prices.extraCosts != null && prices.extraCosts.Length != 0 && prices.extraCosts.Length != prices.costs.Length))
            {
                EditorGUILayout.HelpBox("레벨 수에 맞춰 비용 행을 조정해 주세요.", MessageType.Warning);
                if (GUILayout.Button("비용 행 정리"))
                {
                    if (draft == null) Undo.RecordObject(map, "연구 비용 행 정리");
                    ResizePrices(prices, maxRank);
                    if (draft == null) EditorUtility.SetDirty(map);
                }
                return;
            }
            DrawCosts(prices, index);
            if (maxRank > 1)
            {
                int currency = EditorGUILayout.Popup("첫 재화 일괄 변경", 0, GemChoices);
                if (currency > 0) SetPrimaryCurrencyForAllRanks(prices, GemIds[currency - 1]);
            }
        }

        private static string TierSummary(ResearchDefinition definition)
        {
            if (IsUnlock(definition.gameplay.kind)) return KindName(definition);
            var targets = Enumerable.Range(0, definition.MaxRank + 1)
                .Select(rank => EffectValue(definition, definition.TierTargetAtRank(rank)));
            return string.Join(" → ", targets);
        }

        private static string EffectValue(ResearchDefinition definition, float value)
        {
            if (definition.gameplay.templateTier > 0 && definition.gameplay.kind == ResearchEffectKind.CursorStat &&
                (definition.stat == ResearchStat.CriticalDamage || definition.stat == ResearchStat.BossDamage))
                return $"{value:0.##}배";
            switch (definition.presentation.valueDisplay)
            {
                case ResearchValueDisplay.Seconds: return $"{value:0.##}초";
                case ResearchValueDisplay.PercentPoints: return $"{value:0.##}%";
                case ResearchValueDisplay.FractionPercent: return $"{value * 100f:0.##}%";
                case ResearchValueDisplay.RadiusPercent: return ResearchDefinition.FormatRadiusPercent(value);
                case ResearchValueDisplay.RadiusRatio: return (value / GameInformation.BaseAttackRadiusWorldUnits).ToString("0.####");
                default: return value.ToString("0.####");
            }
        }

        private void DrawCosts(ResearchMapPlacement node, int rank)
        {
            var existing = node.GetPrice(rank);
            var costs = new List<ResearchCost>(existing.Count);
            for (int i = 0; i < existing.Count; i++) costs.Add(existing[i]);
            int remove = -1;
            bool changed = false;
            for (int i = 0; i < costs.Count; i++)
            {
                var cost = costs[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    Rect icon = GUILayoutUtility.GetRect(20f, 20f, GUILayout.Width(20f));
                    DrawSprite(icon, GemSprite(cost.currencyId), Color.white);
                    int currency = EditorGUILayout.Popup(Array.IndexOf(GemIds, cost.currencyId) + 1, GemChoices, GUILayout.MinWidth(100f));
                    long amount = EditorGUILayout.LongField(cost.amount, GUILayout.MinWidth(70f));
                    if (GUILayout.Button("삭제", EditorStyles.miniButton, GUILayout.Width(42f))) remove = i;
                    string id = currency <= 0 ? "" : GemIds[currency - 1];
                    if (id != (cost.currencyId ?? "") || amount != cost.amount)
                    {
                        if (id != cost.currencyId && costs.Where((_, index) => index != i).Any(x => x.currencyId == id && id != ""))
                        { status = "같은 단계에 같은 젬스톤을 두 번 사용할 수 없습니다."; }
                        else
                        {
                            costs[i] = new ResearchCost { currencyId = id, amount = Math.Max(0L, amount) };
                            changed = true;
                        }
                    }
                }
            }
            if (remove >= 0)
            {
                costs.RemoveAt(remove);
                if (costs.Count == 0) costs.Add(FreeCost());
                changed = true;
            }
            string next = GemIds.FirstOrDefault(id => costs.All(cost => cost.currencyId != id));
            using (new EditorGUI.DisabledScope(next == null || costs.Count >= GemIds.Length))
                if (GUILayout.Button("+ 필요한 젬스톤 추가", EditorStyles.miniButton))
                {
                    costs.Add(new ResearchCost { currencyId = next, amount = 1 });
                    changed = true;
                }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("비용 복사", EditorStyles.miniButton))
                {
                    copiedPrice = costs.ToArray();
                    status = "이 레벨의 젬스톤 비용을 복사했습니다.";
                }
                using (new EditorGUI.DisabledScope(copiedPrice == null))
                    if (GUILayout.Button("비용 붙여넣기", EditorStyles.miniButton))
                    {
                        costs.Clear();
                        costs.AddRange(copiedPrice);
                        changed = true;
                    }
            }
            if (!changed) return;
            if (draft == null) Undo.RecordObject(map, "레벨별 젬스톤 비용 수정");
            node.costs[rank] = costs[0];
            if (costs.Count > 1 || (node.extraCosts?.Length ?? 0) > 0)
            {
                if ((node.extraCosts?.Length ?? 0) != node.costs.Length) Array.Resize(ref node.extraCosts, node.costs.Length);
                node.extraCosts[rank].items = costs.Skip(1).ToArray();
            }
            if (draft == null) EditorUtility.SetDirty(map);
        }

        private void SetPrimaryCurrencyForAllRanks(ResearchMapPlacement prices, string currencyId)
        {
            if (prices.extraCosts != null && prices.extraCosts.Any(rank => rank.items != null &&
                rank.items.Any(cost => cost.currencyId == currencyId)))
            {
                status = "선택한 젬스톤을 추가 비용으로 쓰는 단계가 있습니다. 단계별로 변경해 주세요.";
                return;
            }
            if (draft == null) Undo.RecordObject(map, "모든 레벨의 첫 젬스톤 변경");
            for (int i = 0; i < prices.costs.Length; i++) prices.costs[i].currencyId = currencyId;
            if (draft == null) EditorUtility.SetDirty(map);
        }

        private void DrawMonster(string id)
        {
            var monster = monsters.FirstOrDefault(x => x.MonsterId == id);
            if (monster == null) return;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                var icon = GUILayoutUtility.GetRect(48f, 48f, GUILayout.Width(48f), GUILayout.Height(48f));
                DrawSprite(icon, MonsterSprite(id), Color.white);
                using (new EditorGUILayout.VerticalScope())
                {
                    EditorGUILayout.LabelField(monster.DisplayName, EditorStyles.boldLabel);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (monster.BaseStats.GarnetReward > 0)
                        {
                            var gem = GUILayoutUtility.GetRect(17f, 17f, GUILayout.Width(17f));
                            DrawSprite(gem, GemSprite("gem.garnet"), Color.white);
                            GUILayout.Label(monster.BaseStats.GarnetReward.ToString("N0"), EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
                        }
                        if (monster.BonusDropAmount > 0 && !string.IsNullOrEmpty(monster.BonusDropCurrencyId))
                        {
                            var gem = GUILayoutUtility.GetRect(17f, 17f, GUILayout.Width(17f));
                            DrawSprite(gem, GemSprite(monster.BonusDropCurrencyId), Color.white);
                            GUILayout.Label(monster.BonusDropAmount.ToString("N0"), EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
                        }
                        GUILayout.FlexibleSpace();
                    }
                }
            }
        }

        internal static int HighestCostTier(ResearchMapPlacement prices, int ranks)
        {
            int highest = -1;
            int count = Math.Min(ranks, prices?.costs?.Length ?? 0);
            for (int rank = 0; rank < count; rank++)
            {
                var price = prices.GetPrice(rank);
                for (int i = 0; i < price.Count; i++)
                    if (price[i].amount > 0)
                        highest = Math.Max(highest, Array.IndexOf(GemIds, price[i].currencyId));
            }
            return highest;
        }

        private void DrawNodePreview(Rect rect, ResearchDefinition definition, ResearchMapPlacement prices, bool selected)
        {
            var frame = previewPrefab?.frame?.sprite;
            if (frame == null) EditorGUI.DrawRect(rect, new Color(.17f, .23f, .31f));
            else DrawSprite(rect, frame, new Color(.47f, .78f, .95f));
            int tier = HighestCostTier(prices, definition?.MaxRank ?? 0);
            Color border = tier < 0 ? new Color(.54f, .61f, .67f) : TraitScreenController.GetGemstoneColor(tier);
            DrawSprite(rect, previewPrefab?.border?.sprite, border);
            DrawOutline(rect, border, Mathf.Clamp(rect.width * .045f, 2f, 5f));
            float iconSize = rect.width * .62f;
            var icon = IconOf(definition);
            DrawSprite(new Rect(rect.center - Vector2.one * iconSize * .5f, Vector2.one * iconSize), icon, Color.white);
            if (selected)
                DrawOutline(new Rect(rect.x - 3f, rect.y - 3f, rect.width + 6f, rect.height + 6f), Color.white);
        }

        private static void DrawSprite(Rect rect, Sprite sprite, Color tint)
        {
            if (sprite == null || Event.current.type != EventType.Repaint) return;
            var color = GUI.color;
            GUI.color = tint;
            try
            {
                var texture = sprite.texture;
                if (texture == null) return;
                Rect region = sprite.textureRect;
                float scale = Mathf.Min(rect.width / region.width, rect.height / region.height);
                Vector2 size = region.size * scale;
                GUI.DrawTextureWithTexCoords(new Rect(rect.center - size * .5f, size), texture,
                    new Rect(region.x / texture.width, region.y / texture.height, region.width / texture.width, region.height / texture.height));
            }
            catch (UnityException)
            {
                var preview = AssetPreview.GetAssetPreview(sprite) ?? AssetPreview.GetMiniThumbnail(sprite);
                if (preview != null) GUI.DrawTexture(rect, preview, ScaleMode.ScaleToFit);
            }
            finally { GUI.color = color; }
        }
    }
}
