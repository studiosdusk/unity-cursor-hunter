using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using CursorHunter.Data;
using CursorHunter.Progression.Editor;
using CursorHunter.Progression.ResearchPrototype;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CursorHunter.App.Tests
{
    public class ResearchMapEditorTests
    {
        [Test]
        public void ChangingSelectionReleasesPreviousInputWithoutChangingNodeData()
        {
            var window = ScriptableObject.CreateInstance<ResearchMapEditorWindow>();
            var map = ScriptableObject.CreateInstance<ResearchMapDefinition>();
            var type = typeof(ResearchMapEditorWindow);
            var select = type.GetMethod("SelectNode", BindingFlags.NonPublic | BindingFlags.Instance);
            var selected = type.GetField("selectedId", BindingFlags.NonPublic | BindingFlags.Instance);
            var clearFocus = type.GetField("clearNodeInputFocus", BindingFlags.NonPublic | BindingFlags.Instance);
            try
            {
                map.nodes.Add(new ResearchMapPlacement { id = "a", position = new Vector2(10, 20), costs = new[] { new ResearchCost { currencyId = "gem.garnet", amount = 100 } } });
                map.nodes.Add(new ResearchMapPlacement { id = "b", position = new Vector2(30, 40), costs = new[] { new ResearchCost { currencyId = "gem.topaz", amount = 250 } } });
                type.GetField("map", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(window, map);
                select.Invoke(window, new object[] { "a" });
                clearFocus.SetValue(window, false);
                map.nodes[0].costs[0].amount = 500;
                select.Invoke(window, new object[] { "b" });
                Assert.That(selected.GetValue(window), Is.EqualTo("b"));
                Assert.That(clearFocus.GetValue(window), Is.True);
                Assert.That(map.nodes[0].costs[0].amount, Is.EqualTo(500));
                Assert.That(map.nodes[1].costs[0].amount, Is.EqualTo(250));
                Assert.That(map.nodes[1].position, Is.EqualTo(new Vector2(30, 40)));
                clearFocus.SetValue(window, false);
                select.Invoke(window, new object[] { "b" });
                Assert.That(clearFocus.GetValue(window), Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(window); UnityEngine.Object.DestroyImmediate(map); }
        }
        [Test]
        public void SaveValidatesAllErrorsBeforeApplyingAndPersistsSceneWhenValid()
        {
            string folderName = "ResearchMapSaveTest_" + Guid.NewGuid().ToString("N");
            string folder = "Assets/" + folderName;
            string scenePath = folder + "/TestMain.unity";
            string assetPath = folder + "/TestMap.asset";
            AssetDatabase.CreateFolder("Assets", folderName);
            UnityEngine.SceneManagement.Scene scene = default;
            try
            {
                Assert.That(AssetDatabase.CopyAsset(ResearchMapEditorService.MainScene, scenePath), Is.True);
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                var sceneMap = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<ResearchTestMap>(true)).Single();
                var data = ResearchMapEditorService.Capture(sceneMap, folderName);
                var first = data.nodes[0];
                float remoteX = data.nodes.Max(node => node.position.x) + 3f * ResearchMapDefinition.GridSpacing;
                var added = new ResearchMapPlacement { id = "save.test", definition = first.definition,
                    position = new Vector2(remoteX, first.position.y), costs = (ResearchCost[])first.costs.Clone(), requiredPrerequisites = 1 };
                added.prerequisites.Add(first.id);
                added.costs[0] = new ResearchCost { currencyId = "", amount = -5 };
                data.nodes.Add(added);
                AssetDatabase.CreateAsset(data, assetPath);
                AssetDatabase.SaveAssetIfDirty(data);
                byte[] originalScene = File.ReadAllBytes(scenePath);
                var errors = ResearchMapEditorService.SaveAndApply(data, sceneMap);
                Assert.That(errors.Any(x => x.Contains("save.test") && x.Contains("1레벨") && x.Contains("재화")), Is.True);
                Assert.That(errors.Any(x => x.Contains("save.test") && x.Contains("1레벨") && x.Contains("-5")), Is.True);
                Assert.That(sceneMap.nodes.Any(x => x.placementId == "save.test"), Is.False);
                Assert.That(File.ReadAllBytes(scenePath), Is.EqualTo(originalScene));

                added.costs[0] = new ResearchCost { currencyId = "gem.topaz", amount = 7 };
                EditorUtility.SetDirty(data);
                EditorSceneManager.CloseScene(scene, true);
                scene = default;
                errors = ResearchMapEditorService.SaveToScene(data, scenePath);
                Assert.That(errors, Is.Empty, string.Join("\n", errors));
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                var reloaded = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<ResearchTestMap>(true)).Single();
                var savedNode = reloaded.nodes.Single(x => x.placementId == "save.test");
                Assert.That(savedNode.placementCosts[0].currencyId, Is.EqualTo("gem.topaz"));
                Assert.That(savedNode.placementCosts[0].amount, Is.EqualTo(7));
                Assert.That(savedNode.prerequisites.Single().placementId, Is.EqualTo(first.id));
                Assert.That(savedNode.incomingLines.Single().transform.childCount, Is.EqualTo(3));
                Assert.That(reloaded.appliedVersion, Is.EqualTo(data));
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.DeleteAsset(folder);
            }
        }
        [Test]
        public void DragUndoRestoresPositionAfterMultipleChanges()
        {
            var map = ScriptableObject.CreateInstance<ResearchMapDefinition>();
            try
            {
                map.nodes.Add(new ResearchMapPlacement { id = "drag", position = new Vector2(10, 20) });
                Undo.IncrementCurrentGroup();
                Undo.RegisterCompleteObjectUndo(map, "연구 노드 이동");
                map.nodes[0].position = new Vector2(30, 40);
                map.nodes[0].position = new Vector2(50, 60);
                Undo.PerformUndo();
                Assert.That(map.nodes[0].position, Is.EqualTo(new Vector2(10, 20)));
            }
            finally { UnityEngine.Object.DestroyImmediate(map); }
        }
        [TestCase(150f, 0f)]
        [TestCase(-150f, 0f)]
        [TestCase(0f, 150f)]
        [TestCase(0f, -150f)]
        [TestCase(900f, 0f)]
        [TestCase(-600f, 450f)]
        public void DroppingOnAnotherNodeConnectsFromTheDraggedNodeAndSupportsUndo(float x, float y)
        {
            var window = ScriptableObject.CreateInstance<ResearchMapEditorWindow>();
            var map = ScriptableObject.CreateInstance<ResearchMapDefinition>();
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(ResearchMapEditorWindow);
            try
            {
                var start = new ResearchMapPlacement { id = "source", position = Vector2.zero };
                var end = new ResearchMapPlacement { id = "target", position = new Vector2(x, y) };
                map.nodes.Add(start);
                map.nodes.Add(end);
                type.GetField("map", instance).SetValue(window, map);
                type.GetField("canvas", instance).SetValue(window, new Rect(0f, 44f, 600f, 450f));
                float zoom = Mathf.Min(.8f, 180f / Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)));
                type.GetField("zoom", instance).SetValue(window, zoom);
                type.GetField("pan", instance).SetValue(window, new Vector2(-20f, 12f));
                type.GetField("draggedNode", instance).SetValue(window, start);
                type.GetField("dragMoved", instance).SetValue(window, true);
                var mouse = (Vector2)type.GetMethod("ToScreen", instance).Invoke(window, new object[] { end.position });
                mouse += new Vector2(15f, -15f) * zoom;

                Undo.IncrementCurrentGroup();
                type.GetMethod("FinishNodeDrag", instance).Invoke(window, new object[] { mouse });
                Assert.That(end.prerequisites, Is.EqualTo(new[] { start.id }));
                Assert.That(end.requiredPrerequisites, Is.EqualTo(1));
                Assert.That(start.position, Is.EqualTo(Vector2.zero));
                Assert.That(end.position, Is.EqualTo(new Vector2(x, y)));
                Assert.That(type.GetField("selectedId", instance).GetValue(window), Is.EqualTo(end.id));

                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(map.nodes[1].prerequisites, Is.Empty);
                Assert.That(map.nodes[1].requiredPrerequisites, Is.Zero);
                Assert.That(map.nodes[1].position, Is.EqualTo(new Vector2(x, y)));
            }
            finally
            {
                Undo.ClearUndo(map);
                UnityEngine.Object.DestroyImmediate(window);
                UnityEngine.Object.DestroyImmediate(map);
            }
        }

        [Test]
        public void NodeDragRejectsInvalidTargetsAndStillMovesToAnEmptyCell()
        {
            var window = ScriptableObject.CreateInstance<ResearchMapEditorWindow>();
            var map = ScriptableObject.CreateInstance<ResearchMapDefinition>();
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(ResearchMapEditorWindow);
            try
            {
                var source = new ResearchMapPlacement { id = "source", position = Vector2.zero };
                var duplicate = new ResearchMapPlacement { id = "duplicate", position = new Vector2(300f, -150f) };
                var ancestor = new ResearchMapPlacement { id = "ancestor", position = Vector2.left * 150f };
                duplicate.prerequisites.Add(source.id);
                source.prerequisites.Add(ancestor.id);
                map.nodes.AddRange(new[] { source, duplicate, ancestor });
                type.GetField("map", instance).SetValue(window, map);
                type.GetField("canvas", instance).SetValue(window, new Rect(0f, 44f, 900f, 650f));
                type.GetField("zoom", instance).SetValue(window, 1f);
                type.GetField("draggedNode", instance).SetValue(window, source);
                type.GetField("dragMoved", instance).SetValue(window, true);
                var screen = type.GetMethod("ToScreen", instance);
                var drop = type.GetMethod("FinishNodeDrag", instance);
                void Drop(Vector2 point) => drop.Invoke(window, new[] { screen.Invoke(window, new object[] { point }) });

                foreach (var target in map.nodes)
                    Drop(target.position);
                drop.Invoke(window, new object[] { new Vector2(-1f, -1f) });
                Assert.That(source.position, Is.EqualTo(Vector2.zero));
                Assert.That(source.prerequisites, Is.EqualTo(new[] { ancestor.id }));
                Assert.That(duplicate.prerequisites, Is.EqualTo(new[] { source.id }));
                Assert.That(ancestor.prerequisites, Is.Empty);
                Drop(new Vector2(312f, 158f));
                Assert.That(source.position, Is.EqualTo(new Vector2(300f, 150f)));
                Assert.That(source.prerequisites, Is.EqualTo(new[] { ancestor.id }));
                Assert.That(duplicate.prerequisites, Is.EqualTo(new[] { source.id }));
            }
            finally
            {
                Undo.ClearUndo(map);
                UnityEngine.Object.DestroyImmediate(window);
                UnityEngine.Object.DestroyImmediate(map);
            }
        }

        [Test]
        public void EditorCachesLookupsUntilAssetsAreInvalidated()
        {
            var window = ScriptableObject.CreateInstance<ResearchMapEditorWindow>();
            var type = typeof(ResearchMapEditorWindow);
            var ensure = type.GetMethod("EnsureCache", BindingFlags.NonPublic | BindingFlags.Instance);
            var invalidate = type.GetMethod("InvalidateCache", BindingFlags.NonPublic | BindingFlags.Instance);
            var versions = type.GetField("versions", BindingFlags.NonPublic | BindingFlags.Instance);
            var definitions = type.GetField("definitions", BindingFlags.NonPublic | BindingFlags.Instance);
            try
            {
                ensure.Invoke(window, null);
                var firstVersions = versions.GetValue(window);
                var firstDefinitions = definitions.GetValue(window);
                Assert.That(((ResearchDefinition[])firstDefinitions).Length, Is.GreaterThanOrEqualTo(6));
                ensure.Invoke(window, null);
                Assert.That(versions.GetValue(window), Is.SameAs(firstVersions));
                Assert.That(definitions.GetValue(window), Is.SameAs(firstDefinitions));
                invalidate.Invoke(window, null);
                ensure.Invoke(window, null);
                Assert.That(versions.GetValue(window), Is.Not.SameAs(firstVersions));
                Assert.That(definitions.GetValue(window), Is.Not.SameAs(firstDefinitions));
            }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        }

        [Test]
        public void NodePickerGroupsEveryOfferedDefinitionByTargetInOrder()
        {
            var window = ScriptableObject.CreateInstance<ResearchMapEditorWindow>();
            var type = typeof(ResearchMapEditorWindow);
            const BindingFlags instance = BindingFlags.NonPublic | BindingFlags.Instance;
            const BindingFlags shared = BindingFlags.NonPublic | BindingFlags.Static;
            try
            {
                type.GetMethod("EnsureCache", instance).Invoke(window, null);
                var groups = (object[][])type.GetField("SubjectsByCategory", shared).GetValue(null);
                var bySubject = (IDictionary)type.GetField("definitionsBySubject", instance).GetValue(window);
                Assert.That(type.GetField("CategoryNames", shared).GetValue(null), Is.EqualTo(new[] { "기본 스탯", "몬스터", "스킬" }));
                var labels = groups.Select(group => group.Select(subject => (string)subject.GetType().GetField("Label").GetValue(subject)).ToArray()).ToArray();
                CollectionAssert.AreEqual(new[] { "공격력 증가", "커서 범위 증가", "공격 간격 단축", "치명타 확률 증가", "치명타 피해 증가", "보스 피해 증가", "일반 전투 시간 증가" }, labels[0]);
                CollectionAssert.AreEqual(new[] { "그루터기", "여왕벌", "독버섯", "가면유령", "갑옷병사", "눈요정", "벌집", "골렘", "봉오리", "판도라" }, labels[1]);
                CollectionAssert.AreEqual(new[] { "토네이도", "마력구체", "헤드샷", "벼락", "화염 베기", "레이저" }, labels[2]);

                const string templatePrefix = "template.";
                var offered = groups.SelectMany(group => group).SelectMany(subject => (ResearchDefinition[])bySubject[subject])
                    .Where(item => item.stableId.StartsWith(templatePrefix, StringComparison.Ordinal)).ToArray();
                Assert.That(offered.Select(item => item.stableId).Distinct().Count(), Is.EqualTo(137));
                Assert.That(offered.All(item => item.usage == ResearchNodeUsage.Live && item.TryValidate(out _)), Is.True);
                var attack = ((ResearchDefinition[])bySubject[groups.First().First()]).Where(offered.Contains).ToArray();
                Assert.That(attack.All(item => item.gameplay.target == ResearchStat.Attack && item.MaxRank == 5), Is.True);
                CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, attack.Select(item => item.gameplay.templateTier));
                var species = Resources.LoadAll<MonsterDefinition>("MonsterDefinitions");
                var icon = type.GetMethod("SubjectIcon", instance);
                for (int i = 0; i < groups[1].Length; i++)
                {
                    string id = $"monster.{i + 1:00}";
                    var subject = groups[1][i];
                    var variants = (ResearchDefinition[])bySubject[subject];
                    bool isStartingMonster = id == ResearchGameplay.StartingMonsterId;
                    var options = (string[])subject.GetType().GetProperty("Options").GetValue(subject);
                    Assert.That(options, Is.EqualTo(isStartingMonster
                        ? new[] { "스폰 시간 단축", "가치 증가" }
                        : new[] { "해금", "스폰 시간 단축", "가치 증가" }));
                    var unlocks = variants.Where(item => item.gameplay.IsDedicatedMonsterUnlock).ToArray();
                    Assert.That(unlocks, Has.Length.EqualTo(isStartingMonster ? 0 : 1), id);
                    if (!isStartingMonster)
                    {
                        Assert.That(variants[0], Is.SameAs(unlocks[0]));
                        Assert.That(unlocks[0].MaxRank, Is.EqualTo(1));
                        Assert.That(unlocks[0].TryValidate(out _), Is.True);
                    }
                    var upgrades = variants.Where(offered.Contains).ToArray();
                    Assert.That(upgrades, Has.Length.EqualTo(6));
                    CollectionAssert.AreEqual(new[] { ResearchEffectKind.MonsterSpawnIntervalReduction, ResearchEffectKind.MonsterValue },
                        upgrades.Select(item => item.gameplay.kind).Distinct());
                    Assert.That(variants.All(item => item.gameplay.targetId == id), Is.True);
                    var bodies = species.Single(item => item.MonsterId == id).VisualPrefab.GetComponentsInChildren<SpriteRenderer>(true)
                        .Where(renderer => renderer.name == "Body" || renderer.name == "Body_Fire").Select(renderer => renderer.sprite);
                    CollectionAssert.Contains(bodies, icon.Invoke(window, new[] { groups[1][i] }));
                }
                string[] skillIds = { "skill.tornado", "skill.magic_ball", "skill.headshot", "skill.thunder", "skill.flame_exhaust", "skill.laser" };
                for (int i = 0; i < skillIds.Length; i++)
                {
                    var variants = ((ResearchDefinition[])bySubject[groups[2][i]]).Where(offered.Contains).ToArray();
                    Assert.That(variants.Length, Is.EqualTo(7));
                    Assert.That(variants[0].IsLiveSkillUnlock, Is.True);
                    CollectionAssert.AreEqual(new[] { "damage", "count" }, variants.Skip(1).Select(item => item.gameplay.statId).Distinct());
                    Assert.That(variants.All(item => item.MaxRank == 1), Is.True);
                    Assert.That(variants.All(item => item.gameplay.targetId == skillIds[i]), Is.True);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        }

        [Test]
        public void NodePickerTracksPlacedResearchByMapEffectAndTier()
        {
            const string folder = "Assets/CursorHunter/Progression/ResearchPrototype/";
            ResearchDefinition Load(string name) => AssetDatabase.LoadAssetAtPath<ResearchDefinition>(folder + name + ".asset");
            var attack1 = Load("Templates/template.cursor.attack.01");
            var attack2 = Load("Templates/template.cursor.attack.02");
            var legacy = Load("Live/cursor.attack.increase");
            var damage = Load("Templates/template.skill.tornado.damage.01");
            var count = Load("Templates/template.skill.tornado.count.01");
            var edited = UnityEngine.Object.Instantiate(attack1);
            var map = ScriptableObject.CreateInstance<ResearchMapDefinition>();
            var empty = ScriptableObject.CreateInstance<ResearchMapDefinition>();
            var window = ScriptableObject.CreateInstance<ResearchMapEditorWindow>();
            try
            {
                const BindingFlags instance = BindingFlags.NonPublic | BindingFlags.Instance;
                var editor = typeof(ResearchMapEditorWindow);
                var mapField = editor.GetField("map", instance);
                mapField.SetValue(window, map);
                editor.GetMethod("EnsureCache", instance).Invoke(window, null);
                var groups = (object[][])editor.GetField("SubjectsByCategory", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                var attack = groups[0][0];
                var tornado = groups[2][0];
                editor.GetMethod("RequestNewNode", instance).Invoke(window, new object[] { Rect.zero, Vector2Int.zero, null });
                var picker = editor.GetField("pendingPicker", instance).GetValue(window);
                var popup = picker.GetType();
                void Refresh() => popup.GetMethod("RefreshPlacements", instance).Invoke(picker, null);
                int Placed(object group, int effect = -1, ResearchDefinition definition = null) =>
                    (int)popup.GetMethod("PlacementCount", instance).Invoke(picker, new object[] { group, effect, definition });
                IEnumerable<ResearchDefinition> Choices(object group) =>
                    (IEnumerable<ResearchDefinition>)popup.GetMethod("DefinitionsFor", instance).Invoke(picker, new[] { group });

                edited.stableId = "custom.test";
                foreach (var definition in new[] { attack1, attack1, edited, legacy, damage, null })
                    map.nodes.Add(new ResearchMapPlacement { definition = definition });
                Refresh();
                Assert.That(Placed(attack), Is.EqualTo(4));
                Assert.That(Placed(attack, 0, attack1), Is.EqualTo(3));
                Assert.That(Placed(attack, 0, attack2), Is.Zero);
                Assert.That(Placed(attack, 0, edited), Is.EqualTo(1));
                CollectionAssert.Contains(Choices(attack), legacy);
                Assert.That(Placed(attack, 0, legacy), Is.EqualTo(1));
                Assert.That(Placed(tornado, 1, damage), Is.EqualTo(1));
                Assert.That(Placed(tornado, 2, count), Is.Zero);

                map.nodes.RemoveAt(0);
                map.nodes[0].definition = attack2;
                Refresh();
                Assert.That(Placed(attack, 0, attack1), Is.EqualTo(1));
                Assert.That(Placed(attack, 0, attack2), Is.EqualTo(1));
                mapField.SetValue(window, empty);
                Refresh();
                Assert.That(Placed(attack), Is.Zero);
                CollectionAssert.DoesNotContain(Choices(attack), legacy);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(window);
                UnityEngine.Object.DestroyImmediate(map);
                UnityEngine.Object.DestroyImmediate(empty);
                UnityEngine.Object.DestroyImmediate(edited);
            }
        }

        [Test]
        public void EditorBorderUsesTheHighestPositiveCurrencyAcrossPurchasedRanksAndExtras()
        {
            var picker = typeof(ResearchMapEditorWindow).GetMethod("HighestCostTier", BindingFlags.NonPublic | BindingFlags.Static);
            ResearchCost Price(string id, int amount) => new ResearchCost { currencyId = "gem." + id, amount = amount };
            var node = new ResearchMapPlacement
            {
                costs = new[] { Price("garnet", 12), Price("diamond", 1) },
                extraCosts = new[] {
                    new ResearchRankExtraCosts { items = new[] { Price("topaz", 2), Price("dragon", 0) } },
                    new ResearchRankExtraCosts { items = new[] { Price("sapphire", 5) } }
                }
            };
            int Highest(int ranks) => (int)picker.Invoke(null, new object[] { node, ranks });
            Assert.That(Highest(1), Is.EqualTo(1));
            Assert.That(Highest(2), Is.EqualTo(4));
            node.extraCosts[0].items[1].amount = 1;
            Assert.That(Highest(2), Is.EqualTo(5));
            node.extraCosts = null;
            node.costs[0].amount = 0;
            Assert.That(Highest(1), Is.EqualTo(-1));
        }

        [Test]
        public void NodePickerAddsSelectedVariantsAndSeedsNewResearchWithoutChangingLegacyAssets()
        {
            var window = ScriptableObject.CreateInstance<ResearchMapEditorWindow>();
            var map = ScriptableObject.CreateInstance<ResearchMapDefinition>();
            var type = typeof(ResearchMapEditorWindow);
            const BindingFlags instance = BindingFlags.NonPublic | BindingFlags.Instance;
            const string folder = "Assets/CursorHunter/Progression/ResearchPrototype/";
            try
            {
                type.GetField("map", instance).SetValue(window, map);
                type.GetMethod("EnsureCache", instance).Invoke(window, null);
                var groups = (object[][])type.GetField("SubjectsByCategory", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                var add = type.GetMethod("AddPlacement", instance);
                var draft = type.GetField("draft", instance);
                add.Invoke(window, new object[] { Vector2Int.zero, null, groups[1][0], null });
                var stump = (ResearchDefinition)draft.GetValue(window);
                Assert.That(stump.gameplay.kind, Is.EqualTo(ResearchEffectKind.MonsterSpawnIntervalReduction));
                Assert.That(stump.gameplay.targetId, Is.EqualTo("monster.01"));
                Assert.That(stump.GetEffectValue(1), Is.EqualTo(.5f));
                Assert.That(stump.presentation.valueDisplay, Is.EqualTo(ResearchValueDisplay.Seconds));
                Assert.That(stump.MaxRank, Is.EqualTo(1));
                Assert.That(stump.icon, Is.Not.Null);
                var spell = AssetDatabase.LoadAssetAtPath<ResearchDefinition>(folder + "Templates/template.skill.magic_ball.count.03.asset");
                add.Invoke(window, new object[] { Vector2Int.right, map.nodes[0], groups[2][1], spell });
                Assert.That(map.nodes[1].definition, Is.SameAs(spell));
                Assert.That(map.nodes[1].prerequisites, Does.Contain(map.nodes[0].id));
                Assert.That(map.nodes[1].costs, Is.EqualTo(spell.ranks.Select(rank => rank.cost).ToArray()));

                var pandora = AssetDatabase.LoadAssetAtPath<ResearchDefinition>(folder + "monster.10.unlock.asset");
                add.Invoke(window, new object[] { Vector2Int.up, map.nodes[0], groups[1][9], pandora });
                Assert.That(map.nodes[2].definition, Is.SameAs(pandora));
                Assert.That(map.nodes[2].GetPrice(0)[0].amount, Is.Zero);
                Assert.That(pandora.ranks[0].cost.currencyId, Is.EqualTo("gem.dragon"));
                Assert.That(pandora.ranks[0].cost.amount, Is.GreaterThan(0));

                var startDraft = type.GetMethod("StartDraft", instance);
                startDraft.Invoke(window, new[] { map.nodes[1], groups[2][4] });
                var flame = (ResearchDefinition)draft.GetValue(window);
                Assert.That(flame.gameplay.targetId, Is.EqualTo("skill.flame_exhaust"));
                Assert.That(flame.presentation.authoredTitle, Is.EqualTo("화염 베기"));
                Assert.That(flame.IsLiveSkillUnlock, Is.True);
                Assert.That(flame.ranks[0].levelDelta, Is.EqualTo(1f));
                startDraft.Invoke(window, new[] { map.nodes[1], groups[0][2] });
                var interval = (ResearchDefinition)draft.GetValue(window);
                Assert.That(interval.gameplay.target, Is.EqualTo(ResearchStat.Interval));
                Assert.That(interval.MaxRank, Is.EqualTo(1));
                Assert.That(interval.ranks.All(rank => rank.levelDelta < 0f), Is.True);

                var legacyMap = AssetDatabase.LoadAssetAtPath<ResearchMapDefinition>(folder + "Maps/ResearchMap_AllNodes_Test.asset");
                foreach (string id in new[] { "skill.pet_baby_dragon.unlock", "field.duration" })
                {
                    var legacy = legacyMap.nodes.First(node => node.definition.stableId == id);
                    startDraft.Invoke(window, new object[] { legacy, null });
                    var editable = (ResearchDefinition)draft.GetValue(window);
                    Assert.That(editable, Is.Not.SameAs(legacy.definition));
                    Assert.That(editable.stableId, Is.EqualTo(id));
                    Assert.That(editable.gameplay.targetId, Is.EqualTo(legacy.definition.gameplay.targetId));
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(window); UnityEngine.Object.DestroyImmediate(map); }
        }

        [Test]
        public void PlacementCostsAreIndependentAndMissingCostsAreRejected()
        {
            var definition = AssetDatabase.LoadAssetAtPath<ResearchDefinition>("Assets/CursorHunter/Progression/ResearchPrototype/cursor.attack.asset");
            var a = new GameObject("a").AddComponent<ResearchTestNode>();
            var b = new GameObject("b").AddComponent<ResearchTestNode>();
            try
            {
                a.definition = b.definition = definition;
                a.usePlacementCosts = b.usePlacementCosts = true;
                a.placementCosts = definition.ranks.Select(r => r.cost).ToArray();
                b.placementCosts = definition.ranks.Select(r => r.cost).ToArray();
                a.placementCosts[0] = new ResearchCost { currencyId = "gem.topaz", amount = 7 };
                b.placementCosts[0] = new ResearchCost { currencyId = "gem.dragon", amount = 99 };
                Assert.That(a.TryGetCost(0, out var costA), Is.True);
                Assert.That(b.TryGetCost(0, out var costB), Is.True);
                Assert.That(costA.currencyId, Is.EqualTo("gem.topaz"));
                Assert.That(costB.amount, Is.EqualTo(99));
                b.placementCosts[0] = default;
                Assert.That(b.TryGetCost(0, out _), Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(a.gameObject); UnityEngine.Object.DestroyImmediate(b.gameObject); }
        }

        [Test]
        public void MapValidationRejectsCyclesAndMissingCurrency()
        {
            var definition = AssetDatabase.LoadAssetAtPath<ResearchDefinition>("Assets/CursorHunter/Progression/ResearchPrototype/cursor.attack.asset");
            var map = ScriptableObject.CreateInstance<ResearchMapDefinition>();
            try
            {
                map.versionId = "v1";
                var a = new ResearchMapPlacement { id = "a", definition = definition, costs = definition.ranks.Select(r => r.cost).ToArray() };
                map.useGridLayout = true;
                var b = new ResearchMapPlacement { id = "b", definition = definition, position = new Vector2(900f, 450f), costs = definition.ranks.Select(r => r.cost).ToArray() };
                map.nodes.Add(a); map.nodes.Add(b);
                b.prerequisites.Add("a"); b.requiredPrerequisites = 1;
                Assert.That(map.Validate(), Is.Empty);
                a.prerequisites.Add("b"); a.requiredPrerequisites = 1;
                Assert.That(map.Validate().Any(x => x.Contains("순환")), Is.True);
                a.prerequisites.Clear(); a.requiredPrerequisites = 0;
                b.costs[0] = default;
                Assert.That(map.Validate().Any(x => x.Contains("재화")), Is.True);
            }
            finally { UnityEngine.Object.DestroyImmediate(map); }
        }

        [Test]
        public void SceneCaptureAndApplyPreserveExistingNodesAndAddBranch()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ResearchMapEditorService.MainScene);
            var map = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            var data = ResearchMapEditorService.Capture(map, "v1");
            try
            {
                int originalCount = map.nodes.Length;
                var existingLineNode = map.nodes.First(x => x.incomingLine != null || (x.incomingLines != null && x.incomingLines.Length == 1));
                var existingLine = existingLineNode.incomingLine != null ? existingLineNode.incomingLine : existingLineNode.incomingLines[0];
                var originalColor = existingLine.GetComponent<UnityEngine.UI.Image>().color;
                float originalWidth = ((RectTransform)existingLine.transform).sizeDelta.x;
                var first = data.nodes[0];
                float remoteX = data.nodes.Max(node => node.position.x) + 3f * ResearchMapDefinition.GridSpacing;
                var added = new ResearchMapPlacement { id = "test.added", definition = first.definition,
                    position = new Vector2(remoteX, first.position.y - 3f * ResearchMapDefinition.GridSpacing),
                    costs = (ResearchCost[])first.costs.Clone(), requiredPrerequisites = 1 };
                added.costs[0] = new ResearchCost { currencyId = "gem.topaz", amount = 7 };
                added.prerequisites.Add(first.id); data.nodes.Add(added);
                Assert.That(ResearchMapEditorService.CheckApply(data, map), Is.Null);
                ResearchMapEditorService.Apply(data, map);
                Assert.That(map.nodes.Length, Is.EqualTo(originalCount + 1));
                var created = map.nodes.Single(x => x.placementId == "test.added");
                Assert.That(created.TryGetCost(0, out var cost), Is.True);
                Assert.That(cost.currencyId, Is.EqualTo("gem.topaz"));
                Assert.That(created.prerequisites.Single().placementId, Is.EqualTo(first.id));
                var link = created.incomingLines.Single();
                Assert.That(link.GetComponent<UnityEngine.UI.Image>().enabled, Is.False);
                Assert.That(link.transform.childCount, Is.EqualTo(4));
                foreach (Transform segment in link.transform)
                {
                    float angle = segment.localEulerAngles.z;
                    Assert.That(Mathf.Abs(Mathf.DeltaAngle(Mathf.Round(angle / 90f) * 90f, angle)), Is.LessThan(.01f));
                    Assert.That(segment.GetComponent<UnityEngine.UI.Image>().raycastTarget, Is.False);
                }
                Assert.That(existingLineNode.incomingLines.Single(), Is.SameAs(existingLine));
                Assert.That(existingLine.GetComponent<UnityEngine.UI.Image>().color, Is.EqualTo(originalColor));
                Assert.That(((RectTransform)existingLine.transform).sizeDelta.x, Is.EqualTo(originalWidth));
                Assert.That(ResearchMapEditorService.Fingerprint(map), Is.EqualTo(ResearchMapEditorService.FingerprintDefinition(data)));
                Assert.That(ResearchMapEditorService.CheckApply(data, map), Is.Null);

                added.position = new Vector2(remoteX, first.position.y);
                ResearchMapEditorService.Apply(data, map);
                Assert.That(created.incomingLines.Single(), Is.SameAs(link));
                Assert.That(link.transform.childCount, Is.EqualTo(3));
                Assert.That(link.GetComponent<UnityEngine.UI.Image>().enabled, Is.False);

                ((RectTransform)created.transform).anchoredPosition += Vector2.one;
                Assert.That(ResearchMapEditorService.CheckApply(data, map), Does.Contain("씬에서 연구 맵이 변경"));
            }
            finally { UnityEngine.Object.DestroyImmediate(data); EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void LayoutFingerprintTracksPlacementsAndLinksButNotOrderOrCosts()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ResearchMapEditorService.MainScene);
            var map = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            try
            {
                Assert.That(map.TryGetLayoutFingerprint(out string original), Is.True);
                var nodes = map.nodes;
                map.nodes = nodes.Reverse().ToArray();
                Assert.That(map.TryGetLayoutFingerprint(out string reordered), Is.True);
                Assert.That(reordered, Is.EqualTo(original));
                map.nodes = nodes;

                var node = nodes.First(x => x.usePlacementCosts && x.placementCosts.Length > 0);
                var cost = node.placementCosts[0];
                node.placementCosts[0].amount++;
                Assert.That(map.TryGetLayoutFingerprint(out string changedCost), Is.True);
                Assert.That(changedCost, Is.EqualTo(original));
                node.placementCosts[0] = cost;

                var rect = (RectTransform)node.transform;
                rect.anchoredPosition += Vector2.right;
                Assert.That(map.TryGetLayoutFingerprint(out string moved), Is.True);
                Assert.That(moved, Is.Not.EqualTo(original));
                rect.anchoredPosition -= Vector2.right;

                var child = nodes.First(x => x.prerequisites != null && x.prerequisites.Length > 0);
                child.prerequisites = Array.Empty<ResearchTestNode>();
                child.requiredPrerequisites = 0;
                Assert.That(map.TryGetLayoutFingerprint(out string disconnected), Is.True);
                Assert.That(disconnected, Is.Not.EqualTo(original));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void ReplacingExistingPlacementsKeepsLegacyLayoutForOldSaves()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ResearchMapEditorService.MainScene);
            var map = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            var replacement = ResearchMapEditorService.Capture(map, "replacement-layout-test");
            try
            {
                Assert.That(map.nodes.Length, Is.GreaterThan(1));
                Assert.That(map.TryGetLayoutFingerprint(out string previous), Is.True);
                map.legacyResearchLayoutFingerprint = null;
                var root = replacement.nodes.First(x => x.prerequisites.Count == 0);
                replacement.nodes.Clear();
                replacement.nodes.Add(root);
                Assert.That(ResearchMapEditorService.CheckApply(replacement, map), Is.Null);
                ResearchMapEditorService.Apply(replacement, map);
                Assert.That(map.nodes.Length, Is.EqualTo(1));
                Assert.That(map.legacyResearchLayoutFingerprint, Is.EqualTo(previous));
                Assert.That(map.TryGetLayoutFingerprint(out string current), Is.True);
                Assert.That(current, Is.Not.EqualTo(previous));
            }
            finally { UnityEngine.Object.DestroyImmediate(replacement); EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
