using System.Collections.Generic;
using System.Reflection;
using CursorHunter.Contracts;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CursorHunter.Combat.Tests
{
    public sealed class DamageTextTests
    {
        private const string PrefabPath = "Assets/CursorHunter/UI/Scripts/DamageText/DamageText_Root.prefab";
        private GameObject _root;
        private CombatRunController _combat;
        private DamageTextManager _manager;
        private static readonly MethodInfo HandleHit = typeof(DamageTextManager).GetMethod(
            "HandleDamageApplied", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo ApplyHit = typeof(CombatRunController).GetMethod(
            "ApplyBundle", BindingFlags.Instance | BindingFlags.NonPublic);

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("DamageTextTests");
            _combat = _root.AddComponent<CombatRunController>();
            StartRun("damage-test");
            _manager = _root.AddComponent<DamageTextManager>();
            var settings = new SerializedObject(_manager);
            settings.FindProperty("combatRunController").objectReferenceValue = _combat;
            settings.FindProperty("damageTextPrefab").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<DamageText_Root>();
            settings.FindProperty("initialPoolSize").intValue = 2;
            settings.FindProperty("maximumPoolSize").intValue = 4;
            settings.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(_manager.Initialize(), Is.True);
        }

        [TearDown]
        public void TearDown() { Object.DestroyImmediate(_root); }

        private void StartRun(string id, float criticalChance = 0f)
        {
            Assert.That(_combat.StartRun(new RunRequest(id, 30f),
                new CombatSnapshot(10L, 1f, 0.1f, 1, criticalChance, 1f, true, 0.1f)), Is.True);
        }

        private void Show(FakeTarget target, long damage = 10L, bool critical = false, RunId? run = null)
        {
            HandleHit.Invoke(_manager, new object[] { new CombatDamageApplied(
                run ?? _combat.CurrentRunId, target, damage, critical, target.DamageTextPosition, true) });
        }

        [Test]
        public void MergeIsLimitedToSameTargetAndSameHitKind()
        {
            var a = new FakeTarget();
            Show(a, 12); Show(a, 34);
            Assert.That(_manager.ActiveCount, Is.EqualTo(1));
            Assert.That(_manager.MergedCount, Is.EqualTo(1));
            Assert.That(ActiveText().GetParsedText(), Is.EqualTo("46"));
            Show(a, 10, true); Show(new FakeTarget());
            Assert.That(_manager.ActiveCount, Is.EqualTo(3));
        }

        [Test]
        public void ConcurrentCursorAndSkillHitsShowSeparateNumbersWithoutChangingTotalDamage()
        {
            _combat.TryAbortRun(RunEndReason.UserExit, default, out _);
            Assert.That(_combat.StartRun(new RunRequest("concurrent", 30f),
                new CombatSnapshot(40L, 1f, .1f, 1, 0f, 1f, true, .1f)), Is.True);
            var target = new FakeTarget { RunId = _combat.CurrentRunId, Health = 1000 };
            ApplyHit.Invoke(_combat, new object[] { target, 0L, CombatDamageSource.CursorAttack, false, true });
            Assert.That(_combat.TryApplySkillDamage(target.RunId, target, 270L), Is.True);
            Assert.That(_combat.EffectiveDamage, Is.EqualTo(310L));
            Assert.That(target.Health, Is.EqualTo(690L));
            var numbers = _root.GetComponentsInChildren<TMP_Text>();
            CollectionAssert.AreEquivalent(new[] { "40", "270" }, System.Array.ConvertAll(numbers, n => n.GetParsedText()));
            Assert.That(numbers[0].transform.position, Is.Not.EqualTo(numbers[1].transform.position));
            Assert.That(_combat.TryApplySkillDamage(target.RunId, target, 40L), Is.True);
            Assert.That(_manager.ActiveCount, Is.EqualTo(3));
            Assert.That(_manager.MergedCount, Is.Zero);
        }

        [Test]
        public void BombIsExcludedFromSkillTargetsAndImmuneToAreaDamageButChestIsNot()
        {
            var bomb = CreateTarget("monster.bomb", 100);
            var chest = CreateTarget("monster.chest", 100);
            bomb.MarkAsTraitBomb();
            chest.MarkAsTraitChest();
            var candidates = new List<MonsterCombatTarget>();
            MonsterCombatTarget.CollectActiveForRun(_combat.CurrentRunId, candidates);
            CollectionAssert.Contains(candidates, chest);
            CollectionAssert.DoesNotContain(candidates, bomb);
            Assert.That(_combat.TryApplySkillDamage(bomb.RunId, bomb, 100), Is.False);
            Assert.That(_combat.TryApplyPetDamage(bomb.RunId, bomb, 100), Is.False);
            Assert.That(_combat.TryApplyHeadshotPrimary(bomb.RunId, bomb, 135), Is.False);
            Assert.That(ApplyHit.Invoke(_combat, new object[] { bomb, 100L, CombatDamageSource.Skill, false, false }), Is.False);
            Assert.That(bomb.CurrentHealth, Is.EqualTo(100));
            Assert.That(_manager.ActiveCount, Is.Zero);
            Assert.That(_combat.TryApplySkillDamage(chest.RunId, chest, 10), Is.True);
            Assert.That(chest.CurrentHealth, Is.EqualTo(90));
            Assert.That(ApplyHit.Invoke(_combat, new object[] { bomb, 0L, CombatDamageSource.CursorAttack, false, true }), Is.True);
            Assert.That(bomb.CurrentHealth, Is.EqualTo(90));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ExecutionShowsRemainingHealthEvenWithCriticalAndWorldBonuses(bool kraken)
        {
            _combat.TryAbortRun(RunEndReason.UserExit, default, out _);
            var request = new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, null, 7, 30f,
                worldSkillDamageMultiplier: 4f);
            Assert.That(_combat.PrepareRun(request, new CombatSnapshot(40L, 1f, .1f, 1, 100f, 1f, true, .1f)), Is.True);
            if (kraken)
            {
                var relics = new RelicCombatSnapshot[20];
                relics[0] = new RelicCombatSnapshot("kraken", true, .01f, "lowHealthExecuteChancePercent", 100f, 30f);
                for (int i = 1; i < relics.Length; i++)
                    relics[i] = new RelicCombatSnapshot("other." + i, false, .01f, "cursorAttackDamagePercent", 0f, 0f);
                Assert.That(_combat.ConfigureRelics(relics, new RelicDropRulesCombatSnapshot(
                    1, "unownedOnly", "sumFixedChanceThenWeightedPick", true)), Is.True);
            }
            Assert.That(_combat.CommitStart(), Is.True);
            var target = CreateTarget("monster.01", 310);
            Assert.That(target.ApplyDamage(request.RunId, 240, out _, out _), Is.True);
            if (kraken)
                ApplyHit.Invoke(_combat, new object[] { target, 0L, CombatDamageSource.CursorAttack, false, true });
            else
                Assert.That(_combat.TryApplyHeadshotPrimary(request.RunId, target, 135), Is.True);
            Assert.That(target.IsDead, Is.True);
            Assert.That(_combat.EffectiveDamage, Is.EqualTo(70));
            Assert.That(ActiveText().GetParsedText(), Is.EqualTo("70"));
        }

        private MonsterCombatTarget CreateTarget(string id, long health)
        {
            var body = new GameObject(id);
            body.transform.SetParent(_root.transform);
            var target = body.AddComponent<MonsterCombatTarget>();
            target.Initialize(new SpawnSnapshot(id, "test", health, 1f, 1, 1, 0L), _combat.CurrentRunId);
            return target;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PooledDamageNumbersRenderAboveThePetAndItsBlink(bool critical)
        {
            var companion = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/CursorHunter/Combat/Prefabs/Skills/PetSkillController.prefab");
            var body = companion.transform.Find("PetRoot").GetComponent<SortingGroup>();
            var blink = companion.transform.Find("Blink").GetComponentInChildren<SpriteRenderer>(true);
            Show(new FakeTarget(), critical: critical);
            var number = ActiveText().GetComponent<Renderer>();

            Assert.That(number.sortingLayerName, Is.EqualTo("UI"));
            Assert.That(body.sortingLayerID, Is.EqualTo(number.sortingLayerID));
            Assert.That(blink.sortingLayerID, Is.EqualTo(number.sortingLayerID));
            Assert.That(blink.sortingOrder, Is.LessThan(body.sortingOrder));
            Assert.That(body.sortingOrder, Is.LessThan(number.sortingOrder));
            Assert.That(number.sortingOrder, Is.LessThan(999), "The cursor stays in front.");
        }

        [Test]
        public void MergeWindowDoesNotSlideOrExtendLifetime()
        {
            var target = new FakeTarget();
            Show(target);
            _manager.AdvancePresentation(0.08f);
            Show(target);
            _manager.AdvancePresentation(0.08f);
            Show(target);
            Assert.That(_manager.ActiveCount, Is.EqualTo(2));
            _manager.AdvancePresentation(0.65f);
            Assert.That(_manager.ActiveCount, Is.EqualTo(1));
            _manager.AdvancePresentation(0.16f);
            Assert.That(_manager.ActiveCount, Is.Zero);
        }

        [Test]
        public void ThousandsOfRequestsStayWithinCapacity()
        {
            var targets = new FakeTarget[8];
            for (int i = 0; i < targets.Length; i++) targets[i] = new FakeTarget();
            for (int i = 0; i < 10000; i++) Show(targets[i % targets.Length]);
            Assert.That(_manager.CreatedCount, Is.EqualTo(4));
            Assert.That(_manager.ActiveCount, Is.EqualTo(4));
            Assert.That(_manager.PeakActiveCount, Is.EqualTo(4));
            Assert.That(_manager.RecycledCount, Is.EqualTo(9996));
            _manager.AdvancePresentation(1f);
            Show(targets[0]);
            Assert.That(_manager.CreatedCount, Is.EqualTo(4));
        }

        [Test]
        public void CriticalNumbersDisplaceNormalsAndRejectNormalPressure()
        {
            for (int i = 0; i < 4; i++) Show(new FakeTarget());
            for (int i = 0; i < 4; i++) Show(new FakeTarget(), 20, true);
            Assert.That(_manager.RecycledCount, Is.EqualTo(4));
            Show(new FakeTarget());
            Assert.That(_manager.SuppressedCount, Is.EqualTo(1));
            Show(new FakeTarget(), 20, true);
            Assert.That(_manager.RecycledCount, Is.EqualTo(5));
            Assert.That(_manager.ActiveCount, Is.EqualTo(4));
        }

        [Test]
        public void LongFormattingAndMergeOverflowPreserveExactNumbers()
        {
            var target = new FakeTarget();
            Show(target, long.MaxValue);
            TMP_Text text = ActiveText();
            Assert.That(text.GetParsedText(), Is.EqualTo("9.22Qi"));
            Show(target, 1L);
            Assert.That(_manager.ActiveCount, Is.EqualTo(2));
            Assert.That(_manager.MergedCount, Is.Zero);
        }

        [Test]
        public void PauseFreezesPresentationAndStopClearsImmediately()
        {
            Show(new FakeTarget());
            Assert.That(_combat.PauseRun(), Is.True);
            _manager.AdvancePresentation(2f);
            Assert.That(_manager.ActiveCount, Is.EqualTo(1));
            Assert.That(_combat.TryAbortRun(RunEndReason.UserExit, default, out _), Is.True);
            Assert.That(_manager.ActiveCount, Is.Zero);
        }

        [Test]
        public void RestartRejectsOldRunAndDisableUnsubscribes()
        {
            RunId oldRun = _combat.CurrentRunId;
            Show(new FakeTarget());
            _combat.TryAbortRun(RunEndReason.UserExit, default, out _);
            StartRun("next-run");
            Show(new FakeTarget(), run: oldRun);
            Assert.That(_manager.ActiveCount, Is.Zero);
            _manager.enabled = false;
            _manager.enabled = true;
            Assert.That(_manager.Initialize(), Is.True);
            var target = new FakeTarget { RunId = _combat.CurrentRunId };
            ApplyHit.Invoke(_combat, new object[] { target, 0L, CombatDamageSource.CursorAttack, false, true });
            Assert.That(_manager.ActiveCount, Is.EqualTo(1));
            Assert.That(_manager.MergedCount, Is.Zero, "Duplicate subscriptions would merge the event twice.");
        }

        [Test]
        public void LethalHitDisplaysFullDamageWhileHealthAndTotalsStayClamped()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/CursorHunter/Combat/Prefabs/Monsters/MonsterRoot.prefab");
            var target = Object.Instantiate(prefab, _root.transform).GetComponent<MonsterCombatTarget>();
            target.Initialize(new SpawnSnapshot("monster.01", "test", 12L, 1f, 1, 80, 0L),
                _combat.CurrentRunId);
            Vector3 textPosition = target.DamageTextPosition;
            CombatDamageApplied captured = default;
            int count = 0;
            _combat.DamageApplied += hit => { captured = hit; count++; };
            ApplyHit.Invoke(_combat, new object[] { target, 0L, CombatDamageSource.CursorAttack, false, true });
            Assert.That(count, Is.EqualTo(1));
            Assert.That(target.CurrentHealth, Is.EqualTo(2L));
            Assert.That(captured.EffectiveDamage, Is.EqualTo(10L));
            Assert.That(captured.DisplayDamage, Is.EqualTo(10L));
            Assert.That(ActiveText().GetParsedText(), Is.EqualTo("10"));
            _manager.AdvancePresentation(1f);

            ApplyHit.Invoke(_combat, new object[] { target, 0L, CombatDamageSource.CursorAttack, false, true });
            Assert.That(count, Is.EqualTo(2));
            Assert.That(target.CurrentHealth, Is.Zero);
            Assert.That(target.IsDead, Is.True);
            Assert.That(captured.EffectiveDamage, Is.EqualTo(2L));
            Assert.That(captured.DisplayDamage, Is.EqualTo(10L));
            Assert.That(captured.WorldPosition, Is.EqualTo(textPosition));
            Assert.That(_manager.ActiveCount, Is.EqualTo(1));
            Assert.That(ActiveText().GetParsedText(), Is.EqualTo("10"));
            Assert.That(_combat.EffectiveDamage, Is.EqualTo(12L));
            Assert.That(_combat.DefeatedCount, Is.EqualTo(1));
            ApplyHit.Invoke(_combat, new object[] { target, 0L, CombatDamageSource.CursorAttack, false, true });
            Assert.That(count, Is.EqualTo(2), "Dead target must not emit another number.");
        }

        [Test]
        public void SkillDamageAndCriticalFlagUseTheSameEvent()
        {
            _combat.TryAbortRun(RunEndReason.UserExit, default, out _);
            StartRun("critical-run", 100f);
            var target = new FakeTarget { RunId = _combat.CurrentRunId, Health = 3L };
            CombatDamageApplied captured = default;
            _combat.DamageApplied += hit => captured = hit;
            Assert.That(_combat.TryApplySkillDamage(_combat.CurrentRunId, target, 25L), Is.True);
            Assert.That(captured.Source, Is.EqualTo(CombatDamageSource.Skill));
            Assert.That(captured.HasHitEffectPosition, Is.False);
            Assert.That(captured.IsCritical, Is.True);
            Assert.That(captured.EffectiveDamage, Is.EqualTo(3L));
            Assert.That(captured.DisplayDamage, Is.EqualTo(38L), "Base critical damage rounds 25 × 1.5 to 38.");
            Assert.That(ActiveText().name, Is.EqualTo("DamageText_Critical"));
            Assert.That(ActiveText().GetParsedText(), Is.EqualTo("38"));
        }

        [Test]
        public void CriticalBurstDoublesDamageAndKeepsItsLargerNumberSeparate()
        {
            _combat.TryAbortRun(RunEndReason.UserExit, default, out _);
            Assert.That(_combat.PrepareRun(new RunRequest("critical-burst", 30f),
                new CombatSnapshot(10L, 1f, 0.1f, 1, 100f, 1f, true, 0.1f, 2f)), Is.True);
            Assert.That(_combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                new CriticalBurstTraitSnapshot("trait.burst", 100f, 2f, 1.5f) }), Is.True);
            Assert.That(_combat.CommitStart(), Is.True);
            CombatDamageApplied captured = default;
            _combat.DamageApplied += hit => captured = hit;
            var target = new FakeTarget { RunId = _combat.CurrentRunId };

            ApplyHit.Invoke(_combat, new object[] { target, 0L, CombatDamageSource.CursorAttack, false, true });

            // Attack 10 x critical 2 x burst 2.
            Assert.That(captured.DisplayDamage, Is.EqualTo(40L));
            Assert.That(captured.DamageTextScale, Is.EqualTo(1.5f));
            Show(target, 20L, true);
            Assert.That(_manager.ActiveCount, Is.EqualTo(2), "An ordinary critical keeps its own number.");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CompactDamageUsesOriginalDigitStyleAndMatchingUnitInk(bool critical)
        {
            Show(new FakeTarget(), 1234L, critical);
            TMP_Text text = ActiveText();
            Assert.That(text.GetParsedText(), Is.EqualTo("1.23k"));
            foreach (char symbol in "0123456789.kMBTQaQi")
                Assert.That(text.font.HasCharacter(symbol), Is.True, symbol.ToString());
            Assert.That(text.font.faceInfo.familyName, Is.EqualTo("MuseoModerno"));
            Assert.That(text.font.faceInfo.pointSize, Is.EqualTo(critical ? 64 : 46));
            Assert.That(text.fontStyle, Is.EqualTo(critical ? FontStyles.Normal : FontStyles.Bold));
            Assert.That(text.fontSharedMaterial.mainTexture, Is.SameAs(text.font.atlasTexture));
            // These are bitmap faces. Tinting the vertices would also tint their outlines.
            Color32 color = Color.white;
            var pixels = text.font.atlasTexture.GetPixels32();
            var face = critical ? new Color32(252, 75, 90, 255) : color;
            var edge = critical ? color : new Color32(23, 38, 61, 255);
            foreach (char symbol in "08.kMBTQai")
            {
                var rect = text.font.characterLookupTable[symbol].glyph.glyphRect;
                bool hasFill = false, hasEdge = false;
                for (int y = rect.y - 5; y < rect.y + rect.height + 5; y++)
                for (int x = rect.x - 5; x < rect.x + rect.width + 5; x++)
                {
                    var pixel = pixels[y * text.font.atlasWidth + x];
                    hasFill |= pixel.Equals(face);
                    hasEdge |= pixel.Equals(edge);
                }
                Assert.That(hasFill && hasEdge, Is.True, symbol.ToString());
            }
            for (int i = 0; i < text.textInfo.characterCount; i++)
            {
                var glyph = text.textInfo.characterInfo[i];
                Assert.That(glyph.materialReferenceIndex, Is.Zero);
                Assert.That(text.textInfo.meshInfo[0].colors32[glyph.vertexIndex], Is.EqualTo(color));
            }
        }

        [Test]
        public void FadeAndReuseKeepFontsMaterialsAndRestoreOpacity()
        {
            Show(new FakeTarget(), 1234L);
            TMP_Text text = ActiveText();
            var font = text.font;
            var material = text.fontSharedMaterial;
            _manager.AdvancePresentation(0.7f);
            Assert.That(text.textInfo.meshInfo[0].colors32[0].a, Is.LessThan(255));
            _manager.AdvancePresentation(0.2f);
            Show(new FakeTarget(), 12L, true);
            _manager.AdvancePresentation(1f);
            Show(new FakeTarget(), 5L);
            TMP_Text reused = ActiveText();
            Assert.That(reused, Is.SameAs(text));
            Assert.That(reused.font, Is.SameAs(font));
            Assert.That(reused.fontSharedMaterial, Is.SameAs(material));
            Assert.That(reused.textInfo.meshInfo[0].colors32[0].a, Is.EqualTo(255));
            Assert.That(_root.GetComponentsInChildren<TMP_Text>().Length, Is.EqualTo(1));
        }

        private TMP_Text ActiveText() => _root.GetComponentInChildren<TMP_Text>();

        private sealed class FakeTarget : ICombatTarget, IDamageTextAnchor
        {
            public RunId RunId { get; set; }
            public long Health = 100L;
            public bool IsRegistered => Health > 0L;
            public bool IsActive => Health > 0L;
            public long GarnetReward => 0L;
            public string BonusDropCurrencyId => string.Empty;
            public long BonusDropAmount => 0L;
            public float BonusDropChancePercent => 0f;
            public Vector3 DamageTextPosition => Health > 0L ? new Vector3(1f, 2f, 0f) : Vector3.zero;
            public bool ApplyDamage(RunId runId, long damage, out long effectiveDamage, out bool killed)
            {
                effectiveDamage = 0L; killed = false;
                if (!IsActive || runId != RunId || damage <= 0L) return false;
                effectiveDamage = System.Math.Min(Health, damage);
                Health -= effectiveDamage;
                killed = Health == 0L;
                return true;
            }
        }
    }
}
