using System.Linq;
using CursorHunter.Data;
using CursorHunter.Progression;
using CursorHunter.Progression.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

namespace CursorHunter.App.Tests
{
    public sealed class TraitCardDefinitionTests
    {
        private const string IconFolder = "Assets/DownLoadAssets/IconPack/2D Minimal-IconPack/Icons/512/";

        [Test]
        public void AuthoredDefinitionsExposeValidEffectsAndIcons()
        {
            Assert.That(TraitCardDefinitionResources.TryLoad(out var cards, out string error), Is.True, error);
            Assert.That(cards.Length, Is.EqualTo(14));
            Assert.That(cards.Select(x => x.stableId), Is.EqualTo(new[] {
                "trait_card.lucky_settlement", "trait_card.treasure_chest",
                "trait_card.expanding_focus", "trait_card.hunting_wisdom", "trait_card.chain_explosion",
                "trait_card.bomb_mark", "trait_card.triple_critical", "trait_card.fever_time",
                "trait_card.flame_zone", "trait_card.boom", "trait_card.triple_seven", "trait_card.boss_slayer", "trait_card.piggy_bank",
                "trait_card.farsight" }));
            foreach (var card in cards)
            {
                Assert.That(card.TryValidate(out error), Is.True, error);
                if (card.stableId == "trait_card.triple_seven")
                    Assert.That(AssetDatabase.GetAssetPath(card.presentation.icon), Is.EqualTo("Assets/CursorHunter/Progression/Art/TraitCards/Icon_777.png"));
                else
                    Assert.That(AssetDatabase.GetAssetPath(card.presentation.icon), Does.StartWith(IconFolder));
                Assert.That(card.presentation.textKey, Is.EqualTo(card.stableId));
            }
            Assert.That(cards[0].gameplay.effectKind, Is.EqualTo(TraitCardEffectKind.BattleRewardMultiplier));
            Assert.That(cards[0].gameplay.rewardMultiplier.diceSides, Is.EqualTo(6));
            Assert.That(cards[0].gameplay.rewardMultiplier.winningFace, Is.EqualTo(6));
            Assert.That(cards[0].gameplay.rewardMultiplier.rewardMultiplier, Is.GreaterThan(0f));
            Assert.That(cards[1].gameplay.effectKind, Is.EqualTo(TraitCardEffectKind.TreasureChestAtBattleStart));
            Assert.That(cards[1].gameplay.treasureChest.chancePercent, Is.InRange(0f, 100f));
            Assert.That(cards[1].gameplay.treasureChest.spawnCount,
                Is.InRange(1, CursorHunter.Contracts.TreasureChestTraitSnapshot.MaximumChestCount));
            Assert.That(cards[2].gameplay.effectKind, Is.EqualTo(TraitCardEffectKind.PeriodicCursorRangeBoost));
            Assert.That(cards[2].gameplay.cursorRange.intervalSeconds, Is.GreaterThan(0f));
            Assert.That(cards[2].gameplay.cursorRange.chancePercent, Is.InRange(0f, 100f));
            Assert.That(cards[2].gameplay.cursorRange.durationSeconds, Is.GreaterThan(0f));
            Assert.That(cards[2].gameplay.cursorRange.rangeIncreasePercent, Is.GreaterThanOrEqualTo(0f));
            Assert.That(cards[3].gameplay.effectKind, Is.EqualTo(TraitCardEffectKind.NormalMonsterExperienceBonus));
            Assert.That(cards[3].gameplay.normalMonsterExperience.bonusPercent, Is.GreaterThanOrEqualTo(0f));
            Assert.That(cards[13].gameplay.effectKind, Is.EqualTo(TraitCardEffectKind.PermanentCursorRangeBonus));
            Assert.That(cards[13].gameplay.permanentCursorRange.rangeIncreasePercent, Is.EqualTo(100f));
            Assert.That(AssetDatabase.GetAssetPath(cards[13].presentation.icon), Is.EqualTo(IconFolder + "Item_Eye_01.png"));
            Assert.That(cards[4].gameplay.effectKind, Is.EqualTo(TraitCardEffectKind.NormalMonsterKillExplosion));
            var explosion = cards[4].gameplay.killExplosion;
            var effect = explosion.effectPrefab.GetComponent<CursorHunter.Combat.KillExplosionEffect>();
            Assert.That(effect, Is.Not.Null);
            Assert.That(effect.VariantCount, Is.EqualTo(3));
            foreach (Transform variant in explosion.effectPrefab.transform)
                Assert.That(variant.GetComponentsInChildren<ParticleSystem>(true), Is.Not.Empty, variant.name);
            var hitbox = explosion.effectPrefab.GetComponent<BoxCollider2D>();
            Assert.That(hitbox.isTrigger, Is.True);
            var broken = Object.Instantiate(cards[4]);
            try
            {
                broken.gameplay.killExplosion.effectPrefab = null;
                Assert.That(broken.TryValidate(out error), Is.False);
                broken.gameplay.killExplosion.effectPrefab = explosion.effectPrefab;
                broken.gameplay.killExplosion.areaSize = new Vector2(0f, 4f);
                Assert.That(broken.TryValidate(out error), Is.False);
            }
            finally { Object.DestroyImmediate(broken); }

            Assert.That(cards[5].gameplay.effectKind, Is.EqualTo(TraitCardEffectKind.PeriodicMonsterBombMark));
            var bomb = cards[5].gameplay.bombMark;
            Assert.That(bomb.effectPrefab.GetComponent<CursorHunter.Combat.KillExplosionEffect>(), Is.Not.Null);
            Assert.That(bomb.markSprite, Is.Not.Null);
            var brokenBomb = Object.Instantiate(cards[5]);
            try
            {
                brokenBomb.gameplay.bombMark.markSprite = null;
                Assert.That(brokenBomb.TryValidate(out error), Is.False);
                brokenBomb.gameplay.bombMark.markSprite = bomb.markSprite;
                brokenBomb.gameplay.bombMark.intervalSeconds = 0f;
                Assert.That(brokenBomb.TryValidate(out error), Is.False);
            }
            finally { Object.DestroyImmediate(brokenBomb); }

            Assert.That(cards[6].gameplay.effectKind, Is.EqualTo(TraitCardEffectKind.CriticalHitDamageBurst));
            Assert.That(cards[6].gameplay.criticalBurst.damageMultiplier, Is.EqualTo(2f));
            Assert.That(cards[6].gameplay.criticalBurst.chancePercent, Is.EqualTo(33f));
            var brokenBurst = Object.Instantiate(cards[6]);
            try
            {
                brokenBurst.gameplay.criticalBurst.damageMultiplier = .5f;
                Assert.That(brokenBurst.TryValidate(out error), Is.False);
            }
            finally { Object.DestroyImmediate(brokenBurst); }

            Assert.That(cards[7].gameplay.effectKind, Is.EqualTo(TraitCardEffectKind.FinalSecondsRewardBonus));
            var brokenFever = Object.Instantiate(cards[7]);
            try
            {
                brokenFever.gameplay.feverTime.durationSeconds = 0f;
                Assert.That(brokenFever.TryValidate(out error), Is.False);
            }
            finally { Object.DestroyImmediate(brokenFever); }

            Assert.That(cards[8].gameplay.effectKind, Is.EqualTo(TraitCardEffectKind.BattleStartFlameZone));
            var flame = cards[8].gameplay.flameZone;
            Assert.That(flame.effectPrefab.GetComponentsInChildren<ParticleSystem>(true), Is.Not.Empty);
            var brokenFlame = Object.Instantiate(cards[8]);
            try
            {
                brokenFlame.gameplay.flameZone.radius = 0f;
                Assert.That(brokenFlame.TryValidate(out error), Is.False);
                brokenFlame.gameplay.flameZone.radius = flame.radius;
                brokenFlame.gameplay.flameZone.effectPrefab = null;
                Assert.That(brokenFlame.TryValidate(out error), Is.False);
            }
            finally { Object.DestroyImmediate(brokenFlame); }

            Assert.That(cards[9].gameplay.effectKind, Is.EqualTo(TraitCardEffectKind.BattleStartBombField));
            var field = cards[9].gameplay.bombField;
            Assert.That(field.areaSize, Is.EqualTo(new Vector2(16.2f, 16.2f)));
            Assert.That(field.effectScale, Is.EqualTo(1.8f));
            Assert.That(field.monsterDefinition.MonsterId, Is.EqualTo("monster.trait_bomb"));
            Assert.That(field.monsterDefinition.VisualPrefab
                .GetComponentInChildren<CursorHunter.Combat.TraitBombFeedback>(true), Is.Not.Null);
            var bombExplosion = field.effectPrefab.GetComponent<CursorHunter.Combat.KillExplosionEffect>();
            Assert.That(bombExplosion, Is.Not.Null);
            Assert.That(bombExplosion.VariantCount, Is.EqualTo(1));
            Assert.That(field.effectPrefab.GetComponentsInChildren<ParticleSystem>(true), Is.Not.Empty);
            var brokenField = Object.Instantiate(cards[9]);
            try
            {
                brokenField.gameplay.bombField.maxSpawnCount = field.minSpawnCount - 1;
                Assert.That(brokenField.TryValidate(out error), Is.False);
                brokenField.gameplay.bombField.maxSpawnCount = field.maxSpawnCount;
                brokenField.gameplay.bombField.monsterDefinition = null;
                Assert.That(brokenField.TryValidate(out error), Is.False);
                brokenField.gameplay.bombField.monsterDefinition = field.monsterDefinition;
                brokenField.gameplay.bombField.effectPrefab = null;
                Assert.That(brokenField.TryValidate(out error), Is.False);
            }
            finally { Object.DestroyImmediate(brokenField); }

            Assert.That(cards[10].stableId, Is.EqualTo("trait_card.triple_seven"));
            Assert.That(cards[10].gameplay.effectKind, Is.EqualTo(TraitCardEffectKind.BattleCriticalGuarantee));
            Assert.That(cards[10].gameplay.criticalGuarantee.chancePercent, Is.EqualTo(7.77f));
            Assert.That(cards[10].gameplay.criticalGuarantee.criticalChancePercent, Is.EqualTo(100f));
            var brokenGuarantee = Object.Instantiate(cards[10]);
            try
            {
                brokenGuarantee.gameplay.criticalGuarantee.chancePercent = 101f;
                Assert.That(brokenGuarantee.TryValidate(out error), Is.False);
                brokenGuarantee.gameplay.criticalGuarantee.chancePercent = 7.77f;
                brokenGuarantee.gameplay.criticalGuarantee.criticalChancePercent = -1f;
                Assert.That(brokenGuarantee.TryValidate(out error), Is.False);
            }
            finally { Object.DestroyImmediate(brokenGuarantee); }

            Assert.That(cards[11].stableId, Is.EqualTo("trait_card.boss_slayer"));
            Assert.That(cards[11].gameplay.effectKind, Is.EqualTo(TraitCardEffectKind.BossCriticalMultiplierBonus));
            Assert.That(cards[11].gameplay.bossCriticalBonus.criticalMultiplierBonus, Is.EqualTo(.5f));
            var brokenBossBonus = Object.Instantiate(cards[11]);
            try
            {
                brokenBossBonus.gameplay.bossCriticalBonus.criticalMultiplierBonus = 0f;
                Assert.That(brokenBossBonus.TryValidate(out error), Is.False);
            }
            finally { Object.DestroyImmediate(brokenBossBonus); }

            var piggy = Object.Instantiate(cards[12]);
            try
            {
                Assert.That(piggy.gameplay.piggyBank.killThreshold, Is.EqualTo(100));
                Assert.That(piggy.gameplay.piggyBank.bonusPercent, Is.EqualTo(50));
                piggy.gameplay.piggyBank.killThreshold = 0;
                Assert.That(piggy.TryValidate(out error), Is.False);
                piggy.gameplay.piggyBank.killThreshold = 50;
                piggy.gameplay.piggyBank.bonusPercent = 0;
                Assert.That(piggy.TryValidate(out error), Is.False);
                piggy.gameplay.piggyBank.bonusPercent = 40;
                Assert.That(piggy.TryValidate(out error), Is.True, error);
            }
            finally { Object.DestroyImmediate(piggy); }
        }

        [Test]
        public void DiamondAndGoldCardsHaveTheirOwnValidatedWeights()
        {
            Assert.That(TraitCardDefinitionResources.TryLoad(out var cards, out string error), Is.True, error);
            foreach (var card in cards)
                Assert.That(card.rank, Is.EqualTo(card.stableId == "trait_card.farsight" ? TraitCardRank.Diamond :
                    card.stableId == "trait_card.expanding_focus" || card.stableId == "trait_card.boom" ||
                    card.stableId == "trait_card.triple_critical" || card.stableId == "trait_card.triple_seven" || card.stableId == "trait_card.piggy_bank"
                        ? TraitCardRank.Gold : TraitCardRank.Normal), card.stableId);

            var weights = cards.ToDictionary(card => card.stableId, card => card.DrawWeight);
            int firstRollTotal = 0;
            var draft = new TraitCardProgress(cards.Select(card => card.stableId), new TraitCardProgressData(),
                total => { if (firstRollTotal == 0) firstRollTotal = total; return total - 1; }, _ => true,
                id => weights[id]);
            Assert.That(draft.Prepare(), Is.True);
            Assert.That(firstRollTotal, Is.EqualTo(149));
            Assert.That(draft.CandidateIds[0], Is.EqualTo("trait_card.farsight"));

            var modified = Object.Instantiate(cards[0]);
            try
            {
                modified.rank = TraitCardRank.Gold;
                Assert.That(modified.TryValidate(out error), Is.True, error);
                Assert.That(modified.DrawWeight, Is.EqualTo(TraitCardDefinition.GoldDrawWeight));
                modified.rank = TraitCardRank.Normal;
                Assert.That(modified.DrawWeight, Is.EqualTo(TraitCardDefinition.NormalDrawWeight));
                modified.rank = TraitCardRank.Diamond;
                Assert.That(modified.TryValidate(out error), Is.True, error);
                Assert.That(modified.DrawWeight, Is.EqualTo(TraitCardDefinition.DiamondDrawWeight));
                Assert.That(TraitCardDefinition.NormalDrawWeight, Is.EqualTo(TraitCardDefinition.GoldDrawWeight * 4));
                Assert.That(TraitCardDefinition.GoldDrawWeight, Is.EqualTo(TraitCardDefinition.DiamondDrawWeight * 4));
                modified.rank = (TraitCardRank)(-1);
                Assert.That(modified.TryValidate(out error), Is.False);
            }
            finally { Object.DestroyImmediate(modified); }
        }

        [Test]
        public void CardPrefabsHaveGoldAssetsAssigned()
        {
            var list = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CursorHunter/App/Prefabs/List.prefab");
            var slot = new SerializedObject(list.GetComponent<TraitCardSlot>());
            foreach (string path in new[] { "flip", "revealGlow", "cardFrame", "gold.frame", "gold.revealBurst", "gold.decoration", "diamond.frame", "diamond.revealBurst" })
                Assert.That(slot.FindProperty(path).objectReferenceValue, Is.Not.Null, path);
            var sparkles = list.GetComponentInChildren<TraitCardSparkles>(true);
            Assert.That(sparkles, Is.Not.Null);
            Assert.That(sparkles.gameObject.activeSelf, Is.False, "Normal cards keep the decoration off.");
            var authored = new SerializedObject(sparkles).FindProperty("sparkles");
            Assert.That(authored.arraySize, Is.GreaterThan(0));
            for (int i = 0; i < authored.arraySize; i++)
                Assert.That(authored.GetArrayElementAtIndex(i).objectReferenceValue, Is.Not.Null);

            var icon = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CursorHunter/App/Prefabs/TraitIcon.prefab");
            var owned = new SerializedObject(icon.GetComponent<TraitCardOwnedIcon>());
            Assert.That(owned.FindProperty("goldFrame").objectReferenceValue, Is.Not.Null);
            Assert.That(owned.FindProperty("diamondFrame").objectReferenceValue, Is.Not.Null);
            var frames = owned.FindProperty("frames");
            Assert.That(frames.arraySize, Is.EqualTo(2));
            for (int i = 0; i < frames.arraySize; i++)
                Assert.That(frames.GetArrayElementAtIndex(i).objectReferenceValue, Is.Not.Null);
        }

        [Test]
        public void CardPrefabHidesTheFrontAndItsRankBehindTheFlipHierarchy()
        {
            var list = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CursorHunter/App/Prefabs/List.prefab");
            var visual = list.transform.Find("Visual");
            var back = list.transform.Find("Visual/LockedView");
            var front = list.transform.Find("Visual/RevealedView");
            var glow = list.transform.Find("RevealGlow");
            var flip = new SerializedObject(list.GetComponent<TraitCardFlipView>());
            Object Reference(string name) => flip.FindProperty(name).objectReferenceValue;
            Assert.That(Reference("visual"), Is.EqualTo(visual));
            Assert.That(Reference("lockedView"), Is.EqualTo(back.gameObject));
            Assert.That(Reference("lockedImage"), Is.EqualTo(back.Find("LockedImage")));
            Assert.That(Reference("revealedView"), Is.EqualTo(front.gameObject));
            Assert.That(Reference("revealGlow"), Is.EqualTo(glow.GetComponent<CanvasGroup>()));
            var burst = list.transform.Find("DiamondRevealBurst").GetComponent<TraitDiamondRevealBurst>();
            Assert.That(Reference("diamondBurst"), Is.EqualTo(burst));
            Assert.That(burst.enabled, Is.False);
            Assert.That(burst.raycastTarget, Is.False);
            Assert.That(burst.GetComponent<Canvas>().overrideSorting, Is.True);
            var flare = new SerializedObject(burst).FindProperty("flareSprite").objectReferenceValue;
            Assert.That(AssetDatabase.GetAssetPath(flare), Does.EndWith("light2_white.png"));
            Assert.That(front.gameObject.activeSelf, Is.False);
            Assert.That(glow.gameObject.activeSelf, Is.False);

            var slot = new SerializedObject(list.GetComponent<TraitCardSlot>());
            Assert.That(slot.FindProperty("cardFrame").objectReferenceValue,
                Is.EqualTo(front.GetComponent<UnityEngine.UI.Image>()), "The gold frame belongs to the front only.");
            Assert.That(list.GetComponentInChildren<TraitCardSparkles>(true).transform.parent, Is.EqualTo(front));
            var hitArea = list.GetComponent<UnityEngine.UI.Image>();
            Assert.That(hitArea.raycastTarget, Is.True, "The root keeps the click area while Visual turns.");
            Assert.That(hitArea.color.a, Is.Zero);
        }

        [Test]
        public void WorkbookTextsMatchDefinitionsAndRenderCurrentGameplayValues()
        {
            Assert.That(TraitCardDefinitionResources.TryLoad(out var cards, out string error), Is.True, error);
            var rows = TraitCardTextWorkbook.ReadRows(TraitCardTextWorkbook.Path).ToDictionary(x => x.Key);
            var published = GameLanguages.ReadSupported();
            Assert.That(rows.Keys.Count(key => !key.StartsWith("trait_card.ui.")), Is.EqualTo(30));
            Assert.That(TraitCardTextFormatter.Format(rows["trait_card.farsight.description"].Values["ko"], cards[13].gameplay),
                Is.EqualTo("커서의 공격 범위가 100% 증가합니다."));
            Assert.That(TraitCardTextFormatter.Format(rows["trait_card.triple_seven.description"].Values["ko"], cards[10].gameplay),
                Is.EqualTo("일반 전투 시작 시 7.77% 확률로 해당 전투 동안 치명타 확률이 100%가 됩니다."));
            Assert.That(rows["trait_card.triple_critical.title"].Values["ko"], Is.EqualTo("크리티컬! 크리티컬!"));
            Assert.That(TraitCardTextFormatter.Format(rows["trait_card.triple_critical.description"].Values["ko"],
                cards[6].gameplay), Does.Contain("2배"));
            Assert.That(TraitCardTextFormatter.Format(rows["trait_card.triple_seven.description"].Values["en"], cards[10].gameplay),
                Does.Contain("7.77%"));
            var piggy = Object.Instantiate(cards[12]);
            try
            {
                piggy.gameplay.piggyBank.killThreshold = 120;
                piggy.gameplay.piggyBank.bonusPercent = 40;
                foreach (string language in published)
                {
                    string rendered = TraitCardTextFormatter.Format(rows["trait_card.piggy_bank.description"].Values[language], piggy.gameplay);
                    Assert.That(rendered, Does.Contain("120").And.Not.Contain("{limit}"), language);
                    Assert.That(rendered, Does.Match(@"40[ \u00A0\u202F]?%"), language);
                }
            }
            finally { Object.DestroyImmediate(piggy); }
            foreach (var card in cards)
            {
                Assert.That(rows.ContainsKey(card.stableId + ".title"), Is.True);
                var row = rows[card.stableId + ".description"];
                Assert.That(row.Values["ko"], Does.EndWith("니다."), card.stableId);
                foreach (string code in published)
                {
                    Assert.That(TraitCardTextFormatter.TryValidateTemplate(row.Values[code], card.gameplay.effectKind, out error), Is.True, error);
                    string rendered = TraitCardTextFormatter.Format(row.Values[code], card.gameplay);
                    Assert.That(rendered, Does.Not.Contain("{"));
                    Assert.That(rendered, Does.Not.Contain("}"));
                }
            }
            var modified = Object.Instantiate(cards[2]);
            try
            {
                modified.gameplay.cursorRange.chancePercent = 27.5f;
                modified.gameplay.cursorRange.rangeIncreasePercent = 50f;
                string output = TraitCardTextFormatter.Format(rows[modified.stableId + ".description"].Values["ko"], modified.gameplay);
                Assert.That(output, Does.Contain("27.50%"));
                Assert.That(output, Does.Contain("50.00%"));
                Assert.That(TraitCardTextFormatter.TryValidateTemplate("{chance} {bonu}", modified.gameplay.effectKind, out error), Is.False);
                modified.gameplay.cursorRange.chancePercent = 101f;
                Assert.That(modified.TryValidate(out error), Is.False);
            }
            finally { Object.DestroyImmediate(modified); }

            var chest = Object.Instantiate(cards[1]);
            try
            {
                chest.gameplay.treasureChest.chancePercent = 27.5f;
                chest.gameplay.treasureChest.spawnCount = 2;
                var description = rows[chest.stableId + ".description"];
                foreach (string code in published)
                {
                    string output = TraitCardTextFormatter.Format(description.Values[code], chest.gameplay);
                    Assert.That(output, Does.Match(@"27\.50[ \u00A0\u202F]?%"), code);
                    Assert.That(output, Does.Not.Contain("{chance}"), code);
                    Assert.That(output, Does.Not.Contain("{count}"), code);
                }
                Assert.That(TraitCardTextFormatter.Format(description.Values["ko"], chest.gameplay), Does.Contain("보물상자 2개"));
                Assert.That(TraitCardTextFormatter.TryValidateTemplate("{count}", chest.gameplay.effectKind, out error), Is.False);
                Assert.That(TraitCardTextFormatter.TryValidateTemplate("{chance} {count} {unknown}", chest.gameplay.effectKind, out error), Is.False);
                foreach (float valid in new[] { 0f, 100f })
                {
                    chest.gameplay.treasureChest.chancePercent = valid;
                    Assert.That(chest.TryValidate(out error), Is.True, error);
                }
                foreach (float invalid in new[] { -1f, 101f, float.NaN, float.PositiveInfinity })
                {
                    chest.gameplay.treasureChest.chancePercent = invalid;
                    Assert.That(chest.TryValidate(out error), Is.False);
                }
            }
            finally { Object.DestroyImmediate(chest); }
        }

        [Test]
        public void WorkbookImportProducesMatchingTablesForEveryPublishedLanguage()
        {
            TraitCardTextWorkbook.Apply();
            var collection = LocalizationEditorSettings.GetStringTableCollection("TraitCard");
            Assert.That(collection, Is.Not.Null);
            var rows = TraitCardTextWorkbook.ReadRows(TraitCardTextWorkbook.Path);
            foreach (string code in GameLanguages.ReadSupported())
            {
                var table = collection.GetTable(new LocaleIdentifier(code)) as StringTable;
                Assert.That(table, Is.Not.Null, code);
                foreach (var row in rows)
                {
                    var entry = table.GetEntry(row.Key);
                    Assert.That(entry, Is.Not.Null, row.Key);
                    Assert.That(entry.Value, Is.EqualTo(row.Values[code]), row.Key);
                }
            }
        }

        [Test]
        public void HighlightNumbersColorsEveryNumberAndItsPercentSign()
        {
            Assert.That(TraitCardTextFormatter.HighlightNumbers("전투 시작 시 100.00% 확률로 보물상자 1개가 생성됩니다.", "8CE63C"),
                Is.EqualTo("전투 시작 시 <color=#8CE63C>100.00%</color> 확률로 보물상자 <color=#8CE63C>1</color>개가 생성됩니다."));
            Assert.That(TraitCardTextFormatter.HighlightNumbers("27.50 % de chances", "8CE63C"),
                Is.EqualTo("<color=#8CE63C>27.50 %</color> de chances"));
            Assert.That(TraitCardTextFormatter.HighlightNumbers("글자만 있는 문구", "8CE63C"), Is.EqualTo("글자만 있는 문구"));
            Assert.That(TraitCardTextFormatter.HighlightNumbers("7.00% chance, 100%", ""), Is.EqualTo("7.00% chance, 100%"));
        }
    }
}
