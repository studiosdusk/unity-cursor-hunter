using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CursorHunter.Contracts;
using CursorHunter.Progression;
using CursorHunter.Progression.ResearchPrototype;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CursorHunter.App.Tests
{
    // Editor-only tests for later execution. Original local values are restored.
    public sealed class TraitProgressionStoreTests
    {
        private const string Key = "cursor_hunter.progression.v1";
        private const string BackupKey = Key + ".before-v6";
        private const string BuildResetKey = "cursor_hunter.first_build_reset.0.0.5";
        private bool _hadSave;
        private bool _hadBackup;
        private bool _hadBuildReset;
        private int _buildReset;
        private string _save;
        private string _backup;

        [SetUp]
        public void CaptureOriginalKeys()
        {
            _hadSave = PlayerPrefs.HasKey(Key);
            _hadBackup = PlayerPrefs.HasKey(BackupKey);
            _hadBuildReset = PlayerPrefs.HasKey(BuildResetKey);
            _buildReset = PlayerPrefs.GetInt(BuildResetKey);
            _save = PlayerPrefs.GetString(Key, "");
            _backup = PlayerPrefs.GetString(BackupKey, "");
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.DeleteKey(BackupKey);
            PlayerPrefs.DeleteKey(BuildResetKey);
        }

        [TearDown]
        public void RestoreOriginalKeys()
        {
            if (_hadSave) PlayerPrefs.SetString(Key, _save); else PlayerPrefs.DeleteKey(Key);
            if (_hadBackup) PlayerPrefs.SetString(BackupKey, _backup); else PlayerPrefs.DeleteKey(BackupKey);
            if (_hadBuildReset) PlayerPrefs.SetInt(BuildResetKey, _buildReset); else PlayerPrefs.DeleteKey(BuildResetKey);
            PlayerPrefs.Save();
        }

        [Test]
        public void LateRaidFieldRequirementPreservesOpenRaidsAndIgnoresStaleFlags()
        {
            PlayerPrefs.SetString(Key, "{\"version\":20,\"highestBossStageCleared\":17}");
            Assert.That(TraitProgressionStore.TryLoad(out var old), Is.True);
            Assert.That(old.requiresFieldBeforeBoss, Is.False);
            PlayerPrefs.SetString(Key, "{\"version\":20,\"highestBossStageCleared\":17,\"requiresFieldBeforeBoss\":true}");
            Assert.That(TraitProgressionStore.TryLoad(out var otherStage), Is.True);
            Assert.That(otherStage.requiresFieldBeforeBoss, Is.False);
        }

        [Test]
        public void ExistingReceiptsCountOnlyFieldsUntilAnExplicitCounterIsStored()
        {
            // The egg was researched, but no hatching run has been settled yet.
            PlayerPrefs.SetString(Key, "{\"version\":17,\"highestBossStageCleared\":1,\"eggResearched\":true," +
                "\"settledBossRunIds\":[\"field1\",\"boss1\",\"field2\"]}");
            Assert.That(TraitProgressionStore.TryLoad(out var old), Is.True);
            Assert.That(old.completedIntroFields, Is.EqualTo(2));
            PlayerPrefs.SetString(Key, "{\"version\":17,\"completedIntroFields\":3,\"settledBossRunIds\":[]}");
            Assert.That(TraitProgressionStore.TryLoad(out var current), Is.True);
            Assert.That(current.completedIntroFields, Is.EqualTo(3));
        }

        [Test]
        public void BossPointMigrationSubtractsOwnedWorldsOnceAndPreservesOldEggAndTraits()
        {
            PlayerPrefs.SetString(Key, "{\"version\":16,\"highestBossStageCleared\":9,\"eggResearched\":true," +
                "\"hasNewTraitCardProgress\":true,\"newTraitCards\":{\"points\":8,\"selectedStageId\":\"winter\"," +
                "\"purchasedStageIds\":[\"desert\",\"winter\"]}}");
            Assert.That(TraitProgressionStore.TryLoad(out var old), Is.True);
            Assert.That(old.bossPoints, Is.EqualTo(4));
            Assert.That(TraitProgressionStore.Save(0, null, null, null, null, highestBossStageCleared: 9,
                newTraitCards: old.newTraitCards, bossPoints: 6), Is.True);
            for (int i = 0; i < 2; i++)
            {
                Assert.That(TraitProgressionStore.TryLoad(out var data), Is.True);
                Assert.That(data.newTraitCards.selectedStageId, Is.EqualTo("winter"));
                Assert.That(data.newTraitCards.points, Is.EqualTo(8));
                Assert.That(data.eggResearched, Is.True);
                Assert.That(data.bossPoints, Is.EqualTo(6));
                Assert.That(data.highestBossRewarded, Is.EqualTo(9));
            }
        }

        [TestCase(999L, "999")]
        [TestCase(1000L, "1k")]
        [TestCase(1250L, "1.25k")]
        [TestCase(999999L, "1M")]
        [TestCase(1000000L, "1M")]
        [TestCase(1000000000L, "1B")]
        [TestCase(1000000000000L, "1T")]
        [TestCase(long.MaxValue, "9.22Qi")]
        [TestCase(long.MinValue, "-9.22Qi")]
        public void CompactAmountsPromoteRoundedUnitsAndKeepUnaffordablePricesDistinct(long value, string expected)
        {
            Assert.That(CompactAmount.Format(value), Is.EqualTo(expected));
            Assert.That(CompactAmount.Price(1000000L, 999999L), Is.EqualTo("1,000,000"));
            Assert.That(CompactAmount.Price(1000000L, 1000000L), Is.EqualTo("1M"));
        }

        [TestCase(26)]
        [TestCase(55)]
        [TestCase(105)]
        [TestCase(106)]
        public void PreviousCurvePreservesLevelAndPartialProgress(int level)
        {
            long old = 0;
            for (int i = 1; i < level; ++i)
                old += 250 + 70 * (i - 1) + 2 * System.Math.Max(0, i - 24) * System.Math.Max(0, i - 24);
            if (level < 106)
                old += (250 + 70 * (level - 1) + 2 * (level - 24) * (level - 24)) / 2;
            PlayerPrefs.SetString(Key, "{\"version\":18,\"experiencePoints\":" + old +
                ",\"hasNewTraitCardProgress\":true,\"newTraitCards\":{\"points\":3}}");
            long expected = ProgressionLevelCurve.TotalExperienceForLevel(level) +
                ProgressionLevelCurve.ExperienceForNextLevel(level) / 2;
            for (int i = 0; i < 2; ++i)
            {
                Assert.That(TraitProgressionStore.TryLoad(out var data), Is.True);
                Assert.That(data.experiencePoints, Is.EqualTo(expected));
                Assert.That(ProgressionLevelCurve.GetLevel(data.experiencePoints), Is.EqualTo(level));
                Assert.That(data.newTraitCards.points, Is.EqualTo(3));
                Assert.That(TraitProgressionStore.Save(0, null, null, null, null, experiencePoints: data.experiencePoints,
                    newTraitCards: data.newTraitCards), Is.True);
            }
        }

        [Test]
        public void Version17ExcessExperienceAwardsMissingLevelsExactlyOnce()
        {
            long experience = ProgressionLevelCurve.TotalExperienceForLevel(106) + 200;
            PlayerPrefs.SetString(Key, "{\"version\":17,\"experiencePoints\":" + experience +
                ",\"hasNewTraitCardProgress\":true,\"newTraitCards\":{\"points\":24}," +
                "\"piggyBank\":{\"kills\":62},\"ownedPets\":[\"pet.baby_dragon\"],\"eggResearched\":true}");
            for (int i = 0; i < 3; ++i)
            {
                Assert.That(TraitProgressionStore.TryLoad(out var snapshot), Is.True);
                Assert.That(snapshot.newTraitCards.points, Is.EqualTo(105));
                Assert.That(snapshot.newTraitCards.remainingRerolls, Is.Zero);
                Assert.That(snapshot.experiencePoints, Is.EqualTo(experience));
                Assert.That(snapshot.eggBroken && !snapshot.dragonCreditsPending, Is.True);
                Assert.That(snapshot.piggyBank.paidCount, Is.Zero);
                Assert.That(TraitProgressionStore.Save(0, null, null, null, null, experiencePoints: experience,
                    newTraitCards: snapshot.newTraitCards), Is.True);
            }
        }

        [TestCase(14)]
        [TestCase(15)]
        public void MergedProfilePreservesFeatherAndResetsLegacySavings(int version)
        {
            PlayerPrefs.SetString(Key, "{\"version\":" + version +
                ",\"ownedRelicIds\":[\"" + RelicInformation.RainbowFeatherId +
                "\"],\"rainbowFeatherLevelCount\":7,\"piggyBank\":{\"kills\":42," +
                "\"savings\":[{\"currencyId\":\"gem.garnet\",\"amount\":123}]}}");
            Assert.That(TraitProgressionStore.Load(out var before), Is.EqualTo(ProgressionLoadStatus.Loaded));
            Assert.That(before.rainbowFeatherLevelCount, Is.EqualTo(7));
            Assert.That(before.piggyBank.kills, Is.Zero);
            Assert.That(TraitProgressionStore.Save(8, new long[] { 8 }, null, null, null,
                ownedRelicIds: new[] { RelicInformation.RainbowFeatherId }), Is.True);
            Assert.That(TraitProgressionStore.Load(out var after), Is.EqualTo(ProgressionLoadStatus.Loaded));
            Assert.That(after.version, Is.EqualTo(20));
            Assert.That(after.rainbowFeatherLevelCount, Is.EqualTo(7));
            Assert.That(after.piggyBank.kills, Is.Zero);
            Assert.That(after.piggyBank.savings, Is.Empty);
        }

        [Test]
        public void LegacyPiggyKillsAreResetOnUpgrade()
        {
            PlayerPrefs.SetString(Key, "{\"version\":14,\"piggyBank\":{\"kills\":149,\"savings\":[{\"currencyId\":\"gem.garnet\",\"amount\":123}]}}");
            Assert.That(TraitProgressionStore.Load(out var data), Is.EqualTo(ProgressionLoadStatus.Loaded));
            Assert.That(data.piggyBank.kills, Is.Zero);
            Assert.That(TraitProgressionStore.Save(8, new long[] { 8 }, new string[0], null, null), Is.True);
            Assert.That(TraitProgressionStore.Load(out var after), Is.EqualTo(ProgressionLoadStatus.Loaded));
            Assert.That(after.piggyBank.kills, Is.Zero);
        }

        [Test]
        public void OlderSavesNoLongerGrantRerollCreditsAndPreserveExistingBalance()
        {
            long experience = ProgressionLevelCurve.TotalExperienceForLevel(5);
            PlayerPrefs.SetString(Key, "{\"version\":14,\"experiencePoints\":" + experience +
                ",\"hasNewTraitCardProgress\":true,\"newTraitCards\":{\"points\":3}}");
            Assert.That(TraitProgressionStore.Load(out var old), Is.EqualTo(ProgressionLoadStatus.Loaded));
            Assert.That(old.newTraitCards.remainingRerolls, Is.Zero);
            PlayerPrefs.SetString(Key, "{\"version\":19,\"hasNewTraitCardProgress\":true,\"newTraitCards\":" +
                "{\"remainingRerolls\":2,\"revealed\":true,\"candidateIds\":[\"trait_card.farsight\",\"trait_card.hunting_wisdom\",\"trait_card.expanding_focus\"]}}");
            Assert.That(TraitProgressionStore.Load(out old), Is.EqualTo(ProgressionLoadStatus.Loaded));
            Assert.That(old.newTraitCards.rerolledSlots, Is.Zero);
            Assert.That(old.newTraitCards.revealed, Is.True);
            old.newTraitCards.rerolledSlots = 2;
            Assert.That(TraitProgressionStore.Save(0, null, null, null, null,
                experiencePoints: experience, newTraitCards: old.newTraitCards), Is.True);
            Assert.That(TraitProgressionStore.Load(out var saved), Is.EqualTo(ProgressionLoadStatus.Loaded));
            Assert.That(saved.version, Is.EqualTo(20));
            Assert.That(saved.newTraitCards.remainingRerolls, Is.EqualTo(2));
            Assert.That(saved.newTraitCards.rerolledSlots, Is.EqualTo(2));
            Assert.That(saved.newTraitCards.candidateIds, Is.EqualTo(old.newTraitCards.candidateIds));
        }

        [Test]
        public void LegacyPiggySavingsAreDiscardedOnMigration()
        {
            PlayerPrefs.SetString(Key, "{\"version\":13,\"garnetBalance\":7,\"piggyBank\":{\"kills\":99,\"savings\":[{\"currencyId\":\"gem.garnet\",\"amount\":123},{\"currencyId\":\"gem.topaz\",\"amount\":9}]}}");
            Assert.That(TraitProgressionStore.Load(out var before), Is.EqualTo(ProgressionLoadStatus.Loaded));
            Assert.That(before.piggyBank.kills, Is.Zero);
            Assert.That(TraitProgressionStore.Save(8, new long[] { 8 }, new string[0], null, null), Is.True);
            Assert.That(TraitProgressionStore.Load(out var after), Is.EqualTo(ProgressionLoadStatus.Loaded));
            Assert.That(after.version, Is.EqualTo(20));
            Assert.That(after.piggyBank.kills, Is.Zero);
            Assert.That(after.piggyBank.savings, Is.Empty);
        }

        [Test]
        public void CurrentBuildResetsProgressOnceAndPreservesSettings()
        {
            const string settingsKey = "TraitProgressionStoreTests.user_setting";
            bool hadSetting = PlayerPrefs.HasKey(settingsKey);
            string previousSetting = PlayerPrefs.GetString(settingsKey);
            try
            {
                PlayerPrefs.SetString(Key, "{\"version\":13,\"garnetBalance\":717}");
                PlayerPrefs.SetString(BackupKey, "previous migration backup");
                PlayerPrefs.SetString(settingsKey, "english");
                Assert.That(ApplyBuildReset("0.0.5", false), Is.True);
                Assert.That(PlayerPrefs.HasKey(Key), Is.False);
                Assert.That(PlayerPrefs.HasKey(BackupKey), Is.False);
                Assert.That(PlayerPrefs.GetInt(BuildResetKey), Is.EqualTo(1));
                Assert.That(PlayerPrefs.GetString(settingsKey), Is.EqualTo("english"));

                var cards = new TraitCardProgressData
                {
                    points = 5,
                    selectedStageId = "desert",
                    purchasedStageIds = new List<string> { "desert" }
                };
                Assert.That(TraitProgressionStore.Save(42, new long[] { 42 }, new string[0], null, null,
                    experiencePoints: 1000, highestBossStageCleared: 2, newTraitCards: cards), Is.True);
                string newProgress = PlayerPrefs.GetString(Key);
                Assert.That(ApplyBuildReset("0.0.5", false), Is.True);
                Assert.That(PlayerPrefs.GetString(Key), Is.EqualTo(newProgress));
                Assert.That(TraitProgressionStore.Load(out var loaded), Is.EqualTo(ProgressionLoadStatus.Loaded));
                Assert.That(loaded.garnetBalance, Is.EqualTo(42));
                Assert.That(loaded.newTraitCards.selectedStageId, Is.EqualTo("desert"));
                Assert.That(loaded.highestBossStageCleared, Is.EqualTo(2));

                var clear = typeof(TraitProgressionStore).GetMethod("TryClearEntireProfile",
                    BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That((bool)clear.Invoke(null, new object[] { null }), Is.True);
                Assert.That(PlayerPrefs.GetInt(BuildResetKey), Is.EqualTo(1));
                Assert.That(TraitProgressionStore.Save(12, new long[] { 12 }, new string[0], null, null), Is.True);
                string afterManualReset = PlayerPrefs.GetString(Key);
                Assert.That(ApplyBuildReset("0.0.5", false), Is.True);
                Assert.That(PlayerPrefs.GetString(Key), Is.EqualTo(afterManualReset));
            }
            finally
            {
                if (hadSetting) PlayerPrefs.SetString(settingsKey, previousSetting); else PlayerPrefs.DeleteKey(settingsKey);
            }
        }

        [TestCase("0.0.4", false)]
        [TestCase("0.0.6", false)]
        [TestCase("0.0.5", true)]
        public void OtherVersionsAndEditorPreserveProgress(string version, bool isEditor)
        {
            const string original = "{\"version\":13,\"garnetBalance\":717}";
            PlayerPrefs.SetString(Key, original);
            PlayerPrefs.SetString(BackupKey, "backup");
            Assert.That(ApplyBuildReset(version, isEditor), Is.True);
            Assert.That(PlayerPrefs.GetString(Key), Is.EqualTo(original));
            Assert.That(PlayerPrefs.GetString(BackupKey), Is.EqualTo("backup"));
            Assert.That(PlayerPrefs.HasKey(BuildResetKey), Is.False);
        }

        [Test]
        public void FreshBuildLaunchMarksResetBeforeAnyProgressIsCreated()
        {
            Assert.That(ApplyBuildReset("0.0.5", false), Is.True);
            Assert.That(PlayerPrefs.GetInt(BuildResetKey), Is.EqualTo(1));
            Assert.That(TraitProgressionStore.Save(12, new long[] { 12 }, new string[0], null, null), Is.True);
            string progress = PlayerPrefs.GetString(Key);
            Assert.That(ApplyBuildReset("0.0.5", false), Is.True);
            Assert.That(PlayerPrefs.GetString(Key), Is.EqualTo(progress));
        }

        [Test]
        public void FirstBuildResetClearsUnreadableOldProgress()
        {
            PlayerPrefs.SetString(Key, "unreadable older save");
            PlayerPrefs.SetString(BackupKey, "old backup");
            Assert.That(ApplyBuildReset("0.0.5", false), Is.True);
            Assert.That(PlayerPrefs.HasKey(Key), Is.False);
            Assert.That(PlayerPrefs.HasKey(BackupKey), Is.False);
            Assert.That(PlayerPrefs.GetInt(BuildResetKey), Is.EqualTo(1));
        }

        private static bool ApplyBuildReset(string version, bool isEditor) =>
            (bool)typeof(TraitProgressionStore).GetMethod("TryResetForFirstBuildLaunch",
                BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { version, isEditor });

        [Test]
        public void FirstCurrentSavePreservesExactLegacyDataAndBackupIsNotOverwritten()
        {
            const string old = "{\"version\":2,\"garnetBalance\":42,\"purchasedNodeIds\":[\"relic.monster.01.level.01\"],\"fragmentCurrencyIds\":[\"fragment.relic.monster.01\"],\"fragmentBalances\":[77]}";
            PlayerPrefs.SetString(Key, old);
            Assert.That(TraitProgressionStore.Save(42, new long[] { 42 },
                new[] { "stat.attack.01" }, null, null, 0,
                new[] { "relic.red_potion" }), Is.True);
            Assert.That(PlayerPrefs.GetString(BackupKey), Is.EqualTo(old));
            Assert.That(TraitProgressionStore.TryLoad(out var current), Is.True);
            Assert.That(current.version, Is.GreaterThanOrEqualTo(6));
            Assert.That(current.ownedRelicIds, Is.EqualTo(new[] { "relic.red_potion" }));
            Assert.That(PlayerPrefs.GetString(Key), Does.Not.Contain("fragment"));
            Assert.That(TraitProgressionStore.Save(43, new long[] { 43 }, new[] { "stat.attack.01" }, null, null), Is.True);
            Assert.That(PlayerPrefs.GetString(BackupKey), Is.EqualTo(old));
        }

        [TestCase(0, 3, 3)]
        [TestCase(7, 0, 5)]
        public void LegacyBossAndResearchProgressRestoreWithoutLosingWallet(
            int highestStage, int unlockTier, int expectedTier)
        {
            string legacy = "{\"version\":5,\"garnetBalance\":99," +
                "\"highestBossStageCleared\":" + highestStage +
                ",\"unlockedBossTier\":" + unlockTier + "}";
            PlayerPrefs.SetString(Key, legacy);
            Assert.That(TraitProgressionStore.TryLoad(out var loaded), Is.True);
            Assert.That(loaded.highestBossStageCleared, Is.EqualTo(highestStage));
            Assert.That(loaded.unlockedBossTier, Is.EqualTo(expectedTier));
            Assert.That(loaded.garnetBalance, Is.EqualTo(99));
            Assert.That(loaded.ownedRelicIds, Is.Empty);
            Assert.That(loaded.settledBossRunIds, Is.Empty);
            Assert.That(PlayerPrefs.GetString(Key), Is.EqualTo(legacy));
        }

        [Test]
        public void NewDraftSurvivesAnOlderCallerSavingUnrelatedProgress()
        {
            var state = new TraitCardProgressData
            {
                points = 4, revealed = true, selectedStageId = "desert",
                purchasedStageIds = new System.Collections.Generic.List<string> { "desert" },
                ownedIds = new System.Collections.Generic.List<string> { "trait_card.lucky_settlement" },
                candidateIds = new System.Collections.Generic.List<string> { "trait_card.hunting_wisdom" }
            };
            Assert.That(TraitProgressionStore.Save(9, new long[] { 9 }, new string[0], null, null,
                experiencePoints: 1000, availableTraitCards: 7,
                ownedTraitCardIds: new[] { "talent.might", "talent.might" }, newTraitCards: state), Is.True);
            Assert.That(TraitProgressionStore.Save(10, new long[] { 10 }, new string[0], null, null,
                experiencePoints: 1000, availableTraitCards: 7,
                ownedTraitCardIds: new[] { "talent.might", "talent.might" }), Is.True);
            Assert.That(TraitProgressionStore.TryLoad(out var loaded), Is.True);
            Assert.That(loaded.newTraitCards.points, Is.EqualTo(4));
            Assert.That(loaded.newTraitCards.selectedStageId, Is.EqualTo("desert"));
            Assert.That(loaded.newTraitCards.purchasedStageIds, Is.EqualTo(new[] { "desert" }));
            Assert.That(loaded.newTraitCards.revealed, Is.True);
            Assert.That(loaded.newTraitCards.candidateIds, Is.EqualTo(state.candidateIds));
            Assert.That(loaded.newTraitCards.ownedIds, Is.EqualTo(state.ownedIds));
            Assert.That(loaded.availableTraitCards, Is.EqualTo(7));
            Assert.That(loaded.ownedTraitCardIds, Is.EqualTo(new[] { "talent.might", "talent.might" }));
        }

        [Test]
        public void SaveWithoutConnectedResearchMapPreservesTheExistingLayoutMarker()
        {
            var ranks = new System.Collections.Generic.Dictionary<string, int> { ["research.node"] = 1 };
            Assert.That(TraitProgressionStore.Save(9, new long[] { 9 }, new string[0], null, null,
                researchRanks: ranks, researchLayoutFingerprint: "saved-layout"), Is.True);
            Assert.That(TraitProgressionStore.Save(10, new long[] { 10 }, new string[0], null, null,
                researchRanks: ranks), Is.True);
            Assert.That(TraitProgressionStore.TryLoad(out var loaded), Is.True);
            Assert.That(loaded.researchLayoutFingerprint, Is.EqualTo("saved-layout"));
            Assert.That(loaded.researchRanks[0].rank, Is.EqualTo(1));
        }

        [Test]
        public void UnsupportedFutureSaveIsNotOverwritten()
        {
            const string future = "{\"version\":999,\"garnetBalance\":99}";
            PlayerPrefs.SetString(Key, future);
            Assert.That(TraitProgressionStore.Save(1, new long[] { 1 }, new string[0], null, null), Is.False);
            Assert.That(PlayerPrefs.GetString(Key), Is.EqualTo(future));
            Assert.That(PlayerPrefs.HasKey(BackupKey), Is.False);
        }

        [Test]
        public void MissingVersionIsNotOverwritten()
        {
            const string incomplete = "{}";
            PlayerPrefs.SetString(Key, incomplete);
            Assert.That(TraitProgressionStore.TryLoad(out _), Is.False);
            Assert.That(TraitProgressionStore.Save(1, new long[] { 1 }, new string[0], null, null), Is.False);
            Assert.That(PlayerPrefs.GetString(Key), Is.EqualTo(incomplete));
        }

        [TestCase(null, ProgressionLoadStatus.Missing)]
        [TestCase("", ProgressionLoadStatus.Corrupt)]
        [TestCase("{", ProgressionLoadStatus.Corrupt)]
        [TestCase("{}", ProgressionLoadStatus.Corrupt)]
        [TestCase("{\"version\":13,\"hasNewTraitCardProgress\":true}", ProgressionLoadStatus.Corrupt)]
        [TestCase("{\"version\":13,\"hasNewTraitCardProgress\":true,\"newTraitCards\":null}", ProgressionLoadStatus.Corrupt)]
        [TestCase("{\"version\":13,\"hasNewTraitCardProgress\":true,\"newTraitCards\":[]}", ProgressionLoadStatus.Corrupt)]
        [TestCase("{\"version\":13,\"hasNewTraitCardProgress\":true,\"other\":{\"newTraitCards\":{}},\"note\":\"\\\"newTraitCards\\\":{}\"}", ProgressionLoadStatus.Corrupt)]
        [TestCase("{\"version\":999}", ProgressionLoadStatus.Unsupported)]
        [TestCase("{\"gemstoneBalances\":{\"garnet\":17},\"version\":999}", ProgressionLoadStatus.Unsupported)]
        [TestCase("{\"version\":12,\"garnetBalance\":17}", ProgressionLoadStatus.Loaded)]
        [TestCase("{\"version\":13,\"garnetBalance\":17}", ProgressionLoadStatus.Loaded)]
        public void ReadingClassifiesTheSourceWithoutRewritingIt(string source, ProgressionLoadStatus expected)
        {
            if (source != null) PlayerPrefs.SetString(Key, source);
            PlayerPrefs.SetString(BackupKey, "previous migration");
            Assert.That(TraitProgressionStore.Load(out var data), Is.EqualTo(expected));
            if (expected == ProgressionLoadStatus.Loaded)
                Assert.That(data.garnetBalance, Is.EqualTo(17));
            else
                Assert.That(data, Is.Null);
            Assert.That(PlayerPrefs.HasKey(Key), Is.EqualTo(source != null));
            if (source != null) Assert.That(PlayerPrefs.GetString(Key), Is.EqualTo(source));
            Assert.That(PlayerPrefs.GetString(BackupKey), Is.EqualTo("previous migration"));
        }

        [Test]
        public void InvalidIncomingCardDraftLeavesTheEntireHealthyProfileUntouched()
        {
            Assert.That(TraitProgressionStore.Save(71, new long[] { 71 }, null, null, null), Is.True);
            string original = PlayerPrefs.GetString(Key);
            var invalid = new TraitCardProgressData { revealed = true };
            Assert.That(TraitProgressionStore.Save(0, new long[] { 0 }, null, null, null,
                newTraitCards: invalid), Is.False);
            Assert.That(PlayerPrefs.GetString(Key), Is.EqualTo(original));
            Assert.That(TraitProgressionStore.Load(out var restored), Is.EqualTo(ProgressionLoadStatus.Loaded));
            Assert.That(restored.garnetBalance, Is.EqualTo(71));
        }

        [Test]
        public void BagAndFeatherAdvanceOncePerSettlementAndSurviveReload()
        {
            long levelFour = ProgressionLevelCurve.TotalExperienceForLevel(4);
            long levelTen = ProgressionLevelCurve.TotalExperienceForLevel(10);
            Assert.That(TraitProgressionStore.Save(0, null, null, null, null, experiencePoints: levelFour,
                newTraitCards: new TraitCardProgressData { points = 3 }), Is.True);
            var root = new GameObject("Relic level profile");
            root.SetActive(false);
            try
            {
                TraitScreenController Create()
                {
                    var value = root.AddComponent<TraitScreenController>();
                    typeof(TraitScreenController).GetField("useNewTraitCardSystem", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(value, true);
                    return value;
                }
                var progression = Create();
                Assert.That(progression.GrantRunRewards(null,
                    new[] { RelicInformation.RainbowFeatherId, RelicInformation.AdventurersBagId }), Is.True);
                Assert.That(progression.RainbowFeatherCriticalBonus, Is.EqualTo(1f));
                Assert.That(progression.TraitCards.Points, Is.EqualTo(3L));

                var request = new RunRequest("relic-level-milestones", 15f);
                var result = new RunResult(request, RunEndReason.TimeExpired, RunSettlementPolicy.Eligible,
                    15f, 1, 0, 0, rewards: null, relicAwards: null, experienceEarned: levelTen - levelFour);
                Assert.That(progression.GrantSettledRun(result), Is.True);
                Assert.That(progression.GrantSettledRun(result), Is.True);
                Assert.That(progression.TraitCards.Points, Is.EqualTo(11L)); // Six levels plus two bag milestones.
                Assert.That(progression.RainbowFeatherCriticalBonus, Is.EqualTo(7f));
                Assert.That(TraitProgressionStore.TryLoad(out var saved), Is.True);
                Assert.That(saved.rainbowFeatherLevelCount, Is.EqualTo(7));

                Object.DestroyImmediate(progression);
                var reloaded = Create();
                Assert.That(reloaded.RainbowFeatherCriticalBonus, Is.EqualTo(7f));
                Assert.That(reloaded.TraitCards.Points, Is.EqualTo(11L));
                Assert.That(RelicCombatModifiers.From(reloaded.CreateCombatSnapshot().Relics).CriticalChanceBonus,
                    Is.EqualTo(7f));
                long remainingXp = ProgressionLevelCurve.TotalExperienceForLevel(25) - levelTen;
                string healthy = PlayerPrefs.GetString(Key);
                PlayerPrefs.SetString(Key, "{\"version\":999}");
                LogAssert.Expect(LogType.Warning, "Trait progression changed in memory but could not be saved.");
                Assert.That(reloaded.GrantRunRewards(null, null, remainingXp), Is.False);
                Assert.That(reloaded.RainbowFeatherCriticalBonus, Is.EqualTo(7f));
                Assert.That(reloaded.TraitCards.Points, Is.EqualTo(11L));
                PlayerPrefs.SetString(Key, healthy);
                Assert.That(reloaded.GrantRunRewards(null, null, remainingXp), Is.True);
                Assert.That(reloaded.RainbowFeatherCriticalBonus, Is.EqualTo(20f));
                Assert.That(reloaded.TraitCards.Points, Is.EqualTo(29L));
                Assert.That(reloaded.TryResetRelicsForTesting(), Is.True);
                Assert.That(reloaded.RainbowFeatherCriticalBonus, Is.Zero);
                Assert.That(TraitProgressionStore.TryLoad(out saved), Is.True);
                Assert.That(saved.rainbowFeatherLevelCount, Is.Zero);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void AncientBookChargesDiscountedAmountsForEachResearchCurrency()
        {
            Assert.That(TraitProgressionStore.Save(93L, new[] { 93L, 190L }, null, null, null,
                ownedRelicIds: new[] { RelicInformation.AncientBookId }), Is.True);
            var root = new GameObject("Relic discount profile");
            root.SetActive(false);
            try
            {
                var progression = root.AddComponent<TraitScreenController>();
                var baseCost = new ResearchCost { currencyId = "gem.garnet", amount = 100L };
                var extra = new ResearchCost { currencyId = "gem.topaz", amount = 200L };
                var price = new ResearchPrice(baseCost, new[] { extra });
                var purchase = typeof(TraitScreenController).GetMethod("TryPurchaseResearchRank",
                    BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new[] { typeof(string), typeof(int), typeof(ResearchPrice) }, null);
                Assert.That(purchase.Invoke(progression, new object[] { "research.book", 0, price }), Is.True);
                Assert.That(progression.GetResearchGemstoneBalance("gem.garnet"), Is.Zero);
                Assert.That(progression.GetResearchGemstoneBalance("gem.topaz"), Is.EqualTo(4L));
                Assert.That(progression.GetResearchRank("research.book"), Is.EqualTo(1));
                Assert.That(price[0].amount, Is.EqualTo(100L));
                Assert.That(TraitProgressionStore.TryLoad(out var saved), Is.True);
                Assert.That(saved.gemstoneBalances[1], Is.EqualTo(4L));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ExistingFeatherOwnerBeginsAtOnePercentWithoutRetroactiveLevels()
        {
            PlayerPrefs.SetString(Key,
                "{\"version\":13,\"experiencePoints\":19000,\"ownedRelicIds\":[\"relic.rainbow_feather\"]}");
            Assert.That(TraitProgressionStore.TryLoad(out var saved), Is.True);
            Assert.That(saved.rainbowFeatherLevelCount, Is.EqualTo(1));
        }

        [Test]
        public void ManySettlementReceiptsKeepFirstOccurrenceOrderAndLegacyTalentStacksRepeat()
        {
            string[] unique = Enumerable.Range(0, 1000).Select(i => $"run-{i}").ToArray();
            var receipts = new List<string> { null, "", unique[0] };
            receipts.AddRange(unique);
            receipts.AddRange(unique.Reverse());
            string[] stackedTalents = { "talent.might", "talent.might" };
            Assert.That(TraitProgressionStore.Save(42, new long[] { 42 }, null, null, null,
                settledBossRunIds: receipts, ownedTraitCardIds: stackedTalents), Is.True);
            Assert.That(TraitProgressionStore.Load(out var data), Is.EqualTo(ProgressionLoadStatus.Loaded));
            Assert.That(data.version, Is.EqualTo(20));
            Assert.That(data.settledBossRunIds, Is.EqualTo(unique));
            Assert.That(data.ownedTraitCardIds, Is.EqualTo(stackedTalents));
        }
    }
}
