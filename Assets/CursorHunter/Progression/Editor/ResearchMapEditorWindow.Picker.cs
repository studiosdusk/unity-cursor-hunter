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
        private static readonly string[] CategoryNames = { "기본 스탯", "몬스터", "스킬" };
        private static readonly string[] MonsterOptions = { "해금", "스폰 시간 단축", "가치 증가" };
        private static readonly string[] StartingMonsterOptions = { "스폰 시간 단축", "가치 증가" };
        private static readonly string[] SkillOptions = { "해금", "피해량 증가", "개수 증가" };

        private sealed class ResearchSubject
        {
            public readonly string Label;
            public readonly ResearchStat Stat;
            public readonly string TargetId;
            public readonly ResearchEffectKind[] Effects;

            private ResearchSubject(string label, ResearchStat stat, string id, params ResearchEffectKind[] effects)
            {
                Label = label;
                Stat = stat;
                TargetId = id;
                Effects = effects;
            }

            public static ResearchSubject Cursor(ResearchStat stat, string label) =>
                new ResearchSubject(label, stat, "", ResearchEffectKind.CursorStat);

            public static ResearchSubject FieldDuration() =>
                new ResearchSubject("일반 전투 시간 증가", default, "", ResearchEffectKind.FieldDuration);

            public static ResearchSubject Monster(string id, string label) =>
                id == ResearchGameplay.StartingMonsterId
                    ? new ResearchSubject(label, default, id, ResearchEffectKind.MonsterSpawnIntervalReduction, ResearchEffectKind.MonsterValue)
                    : new ResearchSubject(label, default, id, ResearchEffectKind.MonsterUnlock, ResearchEffectKind.MonsterSpawnIntervalReduction, ResearchEffectKind.MonsterValue);

            public static ResearchSubject Skill(string id, string label) =>
                new ResearchSubject(label, default, id, ResearchEffectKind.SkillUnlock, ResearchEffectKind.SkillStat);

            public string[] Options
            {
                get
                {
                    switch (Effects[0])
                    {
                        case ResearchEffectKind.MonsterUnlock: return MonsterOptions;
                        case ResearchEffectKind.MonsterSpawnIntervalReduction: return StartingMonsterOptions;
                        case ResearchEffectKind.SkillUnlock: return SkillOptions;
                        default: return Array.Empty<string>();
                    }
                }
            }

            public int OptionOf(ResearchDefinition definition)
            {
                if (definition.gameplay.kind == ResearchEffectKind.SkillStat)
                    return definition.gameplay.statId == "count" ? 2 : 1;
                return Array.IndexOf(Effects, definition.gameplay.kind);
            }

            public bool Matches(ResearchDefinition definition)
            {
                var game = definition.gameplay;
                return game != null && Array.IndexOf(Effects, game.kind) >= 0 &&
                    (game.kind != ResearchEffectKind.SkillStat || game.IsPrimarySkillUpgrade) &&
                    (game.kind == ResearchEffectKind.CursorStat ? game.target == Stat : game.kind == ResearchEffectKind.FieldDuration || game.targetId == TargetId);
            }
        }

        private static readonly ResearchSubject[] CursorSubjects =
        {
            ResearchSubject.Cursor(ResearchStat.Attack, "공격력 증가"),
            ResearchSubject.Cursor(ResearchStat.Radius, "커서 범위 증가"),
            ResearchSubject.Cursor(ResearchStat.Interval, "공격 간격 단축"),
            ResearchSubject.Cursor(ResearchStat.CriticalChance, "치명타 확률 증가"),
            ResearchSubject.Cursor(ResearchStat.CriticalDamage, "치명타 피해 증가"),
            ResearchSubject.Cursor(ResearchStat.BossDamage, "보스 피해 증가"),
            ResearchSubject.FieldDuration()
        };

        private static readonly ResearchSubject[] MonsterSubjects =
        {
            ResearchSubject.Monster(ResearchGameplay.StartingMonsterId, "그루터기"),
            ResearchSubject.Monster("monster.02", "여왕벌"),
            ResearchSubject.Monster("monster.03", "독버섯"),
            ResearchSubject.Monster("monster.04", "가면유령"),
            ResearchSubject.Monster("monster.05", "갑옷병사"),
            ResearchSubject.Monster("monster.06", "눈요정"),
            ResearchSubject.Monster("monster.07", "벌집"),
            ResearchSubject.Monster("monster.08", "골렘"),
            ResearchSubject.Monster("monster.09", "봉오리"),
            ResearchSubject.Monster("monster.10", "판도라")
        };

        private static readonly ResearchSubject[] SkillSubjects =
        {
            ResearchSubject.Skill("skill.tornado", "토네이도"),
            ResearchSubject.Skill("skill.magic_ball", "마력구체"),
            ResearchSubject.Skill("skill.headshot", "헤드샷"),
            ResearchSubject.Skill("skill.thunder", "벼락"),
            ResearchSubject.Skill("skill.flame_exhaust", "화염 베기"),
            ResearchSubject.Skill("skill.laser", "레이저")
        };

        private const string LegacyPetId = "skill.pet_baby_dragon";
        private static readonly string[] SkillNames = SkillSubjects.Select(subject => subject.Label).ToArray();
        private static readonly string[] SkillNamesWithPet = SkillNames.Concat(new[] { "베이비 드래곤" }).ToArray();
        private static readonly ResearchSubject[][] SubjectsByCategory = { CursorSubjects, MonsterSubjects, SkillSubjects };
        private Dictionary<ResearchSubject, ResearchDefinition[]> definitionsBySubject;

        private void IndexResearchSubjects()
        {
            // Earlier shipped definitions remain addressable by existing maps and saves.
            var available = definitions.Where(definition =>
            {
                if (definition.gameplay.IsDedicatedMonsterUnlock)
                    return definition.stableId == definition.gameplay.targetId + ".unlock";
                string folder = System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(definition))?.Replace('\\', '/');
                return definition.gameplay.templateTier > 0 || (definition.stableId?.StartsWith("custom.", StringComparison.Ordinal) ?? false) ||
                    (folder != DefinitionFolder && folder != DefinitionFolder + "/Live");
            }).ToArray();
            definitionsBySubject = SubjectsByCategory.SelectMany(category => category).ToDictionary(subject => subject,
                subject => available.Where(subject.Matches).OrderBy(subject.OptionOf)
                    .ThenBy(item => item.gameplay.templateTier == 0 ? int.MaxValue : item.gameplay.templateTier).ToArray());
        }

        private Sprite SubjectIcon(ResearchSubject subject)
        {
            var representative = definitionsBySubject[subject].FirstOrDefault(definition => definition.icon != null);
            return IsMonster(subject.Effects[0]) ? MonsterSprite(subject.TargetId) ?? representative?.icon : representative?.icon;
        }

        private sealed class DefinitionPicker : PopupWindowContent
        {
            private readonly ResearchMapEditorWindow owner;
            private readonly Action<ResearchSubject, ResearchDefinition> onSelect;
            private readonly Dictionary<ResearchDefinition, int> placements = new Dictionary<ResearchDefinition, int>();
            private GUIStyle rowStyle;
            private GUIStyle placementStyle;
            private int category;
            private ResearchSubject subject;
            private int option = -1;
            private string query = "";
            private Vector2 scroll;

            public DefinitionPicker(ResearchMapEditorWindow owner, Action<ResearchSubject, ResearchDefinition> onSelect)
            {
                this.owner = owner;
                this.onSelect = onSelect;
            }

            public override Vector2 GetWindowSize() => new Vector2(410f, 436f);

            private void RefreshPlacements()
            {
                placements.Clear();
                if (owner.map == null || owner.map.nodes == null) return;
                foreach (var node in owner.map.nodes)
                {
                    var definition = node?.definition;
                    if (definition == null || definition.gameplay == null) continue;
                    placements.TryGetValue(definition, out int count);
                    placements[definition] = count + 1;
                }
            }

            private IEnumerable<ResearchDefinition> DefinitionsFor(ResearchSubject group)
            {
                var offered = owner.definitionsBySubject[group];
                foreach (var definition in offered) yield return definition;
                foreach (var definition in placements.Keys)
                    if (!definition.gameplay.IsDedicatedMonsterUnlock && group.Matches(definition) && !offered.Contains(definition))
                        yield return definition;
            }

            private int PlacementCount(ResearchSubject group, int effect = -1, ResearchDefinition definition = null)
            {
                // A saved customization can have its own ID while still occupying the same template tier.
                if (definition != null && (definition.gameplay.templateTier == 0 ||
                    definition.stableId?.StartsWith("template.", StringComparison.Ordinal) != true))
                    return placements.TryGetValue(definition, out int exact) ? exact : 0;

                int count = 0;
                foreach (var entry in placements)
                {
                    var placed = entry.Key;
                    if (group.Matches(placed) && (effect < 0 || group.OptionOf(placed) == effect) &&
                        (definition == null || placed.gameplay.templateTier == definition.gameplay.templateTier))
                        count += entry.Value;
                }
                return count;
            }

            public override void OnGUI(Rect rect)
            {
                if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
                {
                    Event.current.Use();
                    editorWindow.Close();
                    return;
                }
                if (owner == null) { editorWindow.Close(); return; }
                if (Event.current.type == EventType.Layout || owner.definitionsBySubject == null)
                {
                    owner.EnsureCache();
                    RefreshPlacements();
                }
                rowStyle ??= new GUIStyle(EditorStyles.miniButton) { fixedHeight = 0f };
                placementStyle ??= new GUIStyle(EditorStyles.miniBoldLabel)
                {
                    alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white }
                };
                EditorGUILayout.LabelField("추가할 연구 선택", EditorStyles.boldLabel);
                int nextCategory = GUILayout.Toolbar(category, CategoryNames);
                bool back = false;
                if (subject != null)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        back = GUILayout.Button("‹ 목록", EditorStyles.miniButton, GUILayout.Width(56f));
                        EditorGUILayout.LabelField(option < 0 ? subject.Label : subject.Label + " · " + subject.Options[option], EditorStyles.boldLabel);
                    }
                }
                query = EditorGUILayout.TextField("검색", query);
                string term = query.Trim();
                ResearchSubject nextSubject = subject;
                int nextOption = option;
                ResearchDefinition picked = null;
                bool found = false;
                scroll = EditorGUILayout.BeginScrollView(scroll);
                if (subject == null)
                {
                    foreach (var candidate in SubjectsByCategory[category])
                    {
                        if (!Contains(candidate.Label, term) && !candidate.Options.Any(label => Contains(label, term)) &&
                            !DefinitionsFor(candidate).Any(item => Matches(item, term))) continue;
                        found = true;
                        if (DrawRow(candidate.Label, owner.SubjectIcon(candidate), null, candidate.TargetId, PlacementCount(candidate))) nextSubject = candidate;
                    }
                }
                else if (option < 0 && subject.Options.Length > 0)
                {
                    var variants = DefinitionsFor(subject).ToArray();
                    for (int i = 0; i < subject.Options.Length; i++)
                    {
                        string label = subject.Options[i];
                        var choices = variants.Where(item => subject.OptionOf(item) == i).ToArray();
                        if (choices.Length == 0 || (!Contains(subject.Label, term) && !Contains(label, term) &&
                            !choices.Any(item => Matches(item, term)))) continue;
                        found = true;
                        if (!DrawRow(label, owner.IconOf(choices[0]), null, subject.Label + " · " + label, PlacementCount(subject, i))) continue;
                        if (choices.Length == 1 && owner.definitionsBySubject[subject].Contains(choices[0])) picked = choices[0];
                        else nextOption = i;
                    }
                }
                else
                {
                    foreach (var definition in DefinitionsFor(subject))
                    {
                        if (option >= 0 && subject.OptionOf(definition) != option) continue;
                        if (!Contains(subject.Label, term) && !Matches(definition, term)) continue;
                        found = true;
                        bool selectable = owner.definitionsBySubject[subject].Contains(definition);
                        string detail = !selectable ? "이 맵에 배치된 기존 연구" : definition.gameplay.templateTier > 0 ? TierSummary(definition) :
                            KindName(definition) + " · " + definition.stableId;
                        int count = PlacementCount(subject, subject.OptionOf(definition), definition);
                        if (DrawRow(owner.NameOf(definition), owner.IconOf(definition), detail, definition.stableId, count, selectable)) picked = definition;
                    }
                }
                if (!found) EditorGUILayout.LabelField("조건에 맞는 연구가 없습니다.", EditorStyles.miniLabel);
                EditorGUILayout.EndScrollView();
                bool create = subject != null && option < 0 && GUILayout.Button("+ 새 연구 정의 만들기", GUILayout.Height(26f));
                if (picked != null || create)
                {
                    onSelect(subject, picked);
                    editorWindow.Close();
                }
                else if (nextCategory != category || back || nextSubject != subject || nextOption != option)
                {
                    subject = nextCategory != category || (back && option < 0) ? null : nextSubject;
                    option = nextCategory != category || back ? -1 : nextOption;
                    category = nextCategory;
                    query = "";
                    scroll = Vector2.zero;
                    GUI.FocusControl(null);
                    editorWindow.Repaint();
                }
            }

            private bool Matches(ResearchDefinition definition, string term) =>
                Contains(owner.NameOf(definition), term) || Contains(definition.stableId, term);

            private static bool Contains(string value, string term) =>
                value != null && value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;

            private bool DrawRow(string title, Sprite icon, string detail, string tooltip, int count, bool selectable = true)
            {
                Rect row = EditorGUILayout.GetControlRect(false, detail == null ? 30f : 36f);
                var content = new GUIContent("", tooltip);
                bool clicked = selectable && GUI.Button(row, content, rowStyle);
                if (!selectable) GUI.Box(row, content, EditorStyles.helpBox);
                DrawSprite(new Rect(row.x + 6f, row.center.y - 12f, 24f, 24f), icon, Color.white);
                var label = new Rect(row.x + 38f, row.y, row.width - 60f, detail == null ? row.height : 18f);
                if (count > 0)
                {
                    var badge = new GUIContent(detail != null && count == 1 ? "배치됨" : $"{count}개 배치");
                    float width = Mathf.Ceil(placementStyle.CalcSize(badge).x) + 12f;
                    float right = row.xMax - (detail == null ? 22f : 6f);
                    var badgeRect = new Rect(right - width, Mathf.Round(label.center.y - 7f), width, 15f);
                    EditorGUI.DrawRect(badgeRect, new Color(0.14f, 0.34f, 0.25f));
                    GUI.Label(badgeRect, badge, placementStyle);
                    label.xMax = badgeRect.x - 4f;
                }
                GUI.Label(label, title);
                if (detail == null)
                    GUI.Label(new Rect(row.xMax - 17f, row.y, 15f, row.height), "›");
                else
                    GUI.Label(new Rect(label.x, row.y + 17f, row.xMax - label.x - 6f, 18f), detail, EditorStyles.miniLabel);
                return clicked;
            }
        }
    }
}
