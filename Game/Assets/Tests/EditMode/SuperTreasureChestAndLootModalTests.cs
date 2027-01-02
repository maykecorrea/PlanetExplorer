using System;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class SuperTreasureChestAndLootModalTests
    {
        [Test]
        public void SuperChest_HasExactTripleDropProbabilities_ComparedToCommonChest()
        {
            Assert.AreEqual(3.0, TreasureChestCatalog.SuperChestProbabilityMultiplier, 1e-6);

            // Baú Comum (1x): 0.1% Jackpot | 1% Epic | 5% Rare | 25% Normal | 68.9% CommonLoot
            Assert.AreEqual(TreasureChestRewardTier.LegendaryJackpot, TreasureChestCatalog.RollRewardBracket(0.0005, TreasureChestKind.Common));
            Assert.AreEqual(TreasureChestRewardTier.Epic,             TreasureChestCatalog.RollRewardBracket(0.0020, TreasureChestKind.Common));
            Assert.AreEqual(TreasureChestRewardTier.Rare,             TreasureChestCatalog.RollRewardBracket(0.0200, TreasureChestKind.Common));
            Assert.AreEqual(TreasureChestRewardTier.Normal,           TreasureChestCatalog.RollRewardBracket(0.1000, TreasureChestKind.Common));
            Assert.AreEqual(TreasureChestRewardTier.CommonLoot,       TreasureChestCatalog.RollRewardBracket(0.5000, TreasureChestKind.Common));

            // Super Baú (3x): 0.3% Jackpot | 3% Epic | 15% Rare | 75% Normal | 6.7% CommonLoot
            Assert.AreEqual(TreasureChestRewardTier.LegendaryJackpot, TreasureChestCatalog.RollRewardBracket(0.0025, TreasureChestKind.Super));
            Assert.AreEqual(TreasureChestRewardTier.Epic,             TreasureChestCatalog.RollRewardBracket(0.0320, TreasureChestKind.Super));
            Assert.AreEqual(TreasureChestRewardTier.Rare,             TreasureChestCatalog.RollRewardBracket(0.1800, TreasureChestKind.Super));
            Assert.AreEqual(TreasureChestRewardTier.Normal,           TreasureChestCatalog.RollRewardBracket(0.9300, TreasureChestKind.Super));
            Assert.AreEqual(TreasureChestRewardTier.CommonLoot,       TreasureChestCatalog.RollRewardBracket(0.9400, TreasureChestKind.Super));
        }

        [Test]
        public void SuperChestDropRules_100PercentOnBoss_1PercentOnGeneral_0PercentOnSoldier()
        {
            Assert.AreEqual(1.00, TreasureChestCatalog.GetSuperChestDropChance(MonsterCombatRank.UniqueBoss), 1e-6);
            Assert.AreEqual(0.01, TreasureChestCatalog.GetSuperChestDropChance(MonsterCombatRank.General), 1e-6);
            Assert.AreEqual(0.00, TreasureChestCatalog.GetSuperChestDropChance(MonsterCombatRank.Soldier), 1e-6);

            var rng = new System.Random(42);

            // Chefe (UniqueBoss): 100% mesmo com roll = 0.999
            bool bossDropped = TreasureChestCatalog.TryRollSuperChestDrop(
                MonsterCombatRank.UniqueBoss, "planet_khardun", "Colosso Caranguejo", 4f, 6f, rng, out var bossNode, deterministicRoll01: 0.999);
            Assert.IsTrue(bossDropped);
            Assert.IsNotNull(bossNode);
            Assert.AreEqual(TreasureChestKind.Super, bossNode.Kind);
            Assert.IsTrue(bossNode.IsDynamicDrop);

            // General: cai em 0.009 (< 1%), NÃO cai em 0.010 (>= 1%)
            bool genHit = TreasureChestCatalog.TryRollSuperChestDrop(
                MonsterCombatRank.General, "planet_khardun", "Colosso de Pedra", 2f, 3f, rng, out var genNode, deterministicRoll01: 0.009);
            Assert.IsTrue(genHit);
            Assert.IsNotNull(genNode);
            Assert.AreEqual(TreasureChestKind.Super, genNode.Kind);

            bool genMiss = TreasureChestCatalog.TryRollSuperChestDrop(
                MonsterCombatRank.General, "planet_khardun", "Colosso de Pedra", 2f, 3f, rng, out var missNode, deterministicRoll01: 0.010);
            Assert.IsFalse(genMiss);
            Assert.IsNull(missNode);

            // Soldado: 0%
            bool soldierDrop = TreasureChestCatalog.TryRollSuperChestDrop(
                MonsterCombatRank.Soldier, "planet_khardun", "Batedor", 1f, 1f, rng, out _, deterministicRoll01: 0.0);
            Assert.IsFalse(soldierDrop);
        }

        [Test]
        public void GameSession_SpawnsPersistsAndOpensSuperChest_CreditingSovereignsAndLoot()
        {
            var session = new GameSession(777);
            int beforeGold = session.Inventory.Gold;
            int beforeDust = session.CrystalDust;

            bool spawned = session.TryRollAndSpawnSuperChestFromKill(
                MonsterCombatRank.UniqueBoss, "Chefe Teste", 5.0f, -2.0f, out var node, "planet_khardun");
            Assert.IsTrue(spawned);
            Assert.IsNotNull(node);
            Assert.AreEqual(1, session.TreasureChests.TotalSuperChestsDropped);
            Assert.IsNotNull(session.TreasureChests.FindPendingDynamicChest(node.ChestId));

            var openRes = session.TryOpenTreasureChest(node.ChestId, out var loot);
            Assert.IsTrue(openRes.Ok);
            Assert.IsNotNull(loot);
            Assert.IsTrue(loot.IsSuperChest);
            Assert.AreEqual(3.0f, loot.DropProbabilityMultiplier, 1e-4f);
            Assert.AreEqual(3, loot.DroppedItems.Count);
            Assert.Greater(session.Inventory.Gold, beforeGold);
            Assert.Greater(session.CrystalDust, beforeDust);
            Assert.AreEqual(1, session.TreasureChests.TotalSuperChestsOpened);
            Assert.IsNull(session.TreasureChests.FindPendingDynamicChest(node.ChestId));
            Assert.IsTrue(loot.SummaryMessage.Contains("SOB"), "Mensagem do baú deve usar SOB (nunca G/Ouro).");
            Assert.IsFalse(loot.SummaryMessage.Contains("G!"), "Não pode conter moeda legada G!");
        }

        [Test]
        public void ChestShakeAndGlowCurves_RockBothDirectionsAndIntensifyGlowToClimax()
        {
            float minAngle = float.MaxValue;
            float maxAngle = float.MinValue;
            for (int i = 0; i <= 40; i++)
            {
                float t = i / 40f;
                float ang = TreasureChestInteractable3D.EvaluateRockAngleDegrees(t);
                if (ang < minAngle) minAngle = ang;
                if (ang > maxAngle) maxAngle = ang;
            }

            Assert.Less(minAngle, -8.0f, "Baú deve balançar claramente para um lado (ângulo negativo).");
            Assert.Greater(maxAngle, 8.0f, "Baú deve balançar claramente para o outro lado (ângulo positivo).");

            float commonStart = TreasureChestInteractable3D.EvaluateGlowIntensity(0f, TreasureChestKind.Common);
            float commonPeak = TreasureChestInteractable3D.EvaluateGlowIntensity(1f, TreasureChestKind.Common);
            float superStart = TreasureChestInteractable3D.EvaluateGlowIntensity(0f, TreasureChestKind.Super);
            float superPeak = TreasureChestInteractable3D.EvaluateGlowIntensity(1f, TreasureChestKind.Super);

            Assert.Greater(commonPeak, commonStart * 3f);
            Assert.Greater(superPeak, superStart * 3f);
            Assert.Greater(superPeak, commonPeak);
        }

        [Test]
        public void ChestAssets3D_CommonAndSuperFbxAndPbrTexturesExistOnDisk()
        {
            string resRoot = Path.Combine(Application.dataPath, "Resources");
            Assert.IsTrue(File.Exists(Path.Combine(resRoot, "Models", "Props", "treasure_chest_anu.fbx")),
                "Modelo 3D do Baú Comum (fechadinho) deve existir em Resources/Models/Props/.");
            Assert.IsTrue(File.Exists(Path.Combine(resRoot, "Models", "Props", "super_treasure_chest_anu.fbx")),
                "Modelo 3D do Super Baú do Tesouro deve existir em Resources/Models/Props/.");
            Assert.IsTrue(File.Exists(Path.Combine(resRoot, "Textures", "Props", "super_treasure_chest_albedo.png")),
                "Textura Albedo PBR do Super Baú deve existir.");
            Assert.IsTrue(File.Exists(Path.Combine(resRoot, "Textures", "Props", "super_treasure_chest_normal.png")),
                "Normal Map PBR do Super Baú deve existir.");
            Assert.IsTrue(File.Exists(Path.Combine(resRoot, "Textures", "Props", "super_treasure_chest_emissive.png")),
                "Emissive Map PBR do Super Baú deve existir.");
        }

        [Test]
        public void ChestLootModal_FormatsSuper3xBadgeCorrectly()
        {
            string superJackpot = TreasureChestLootModalPanel.FormatBracketBadge(TreasureChestRewardTier.LegendaryJackpot, isSuper: true);
            string commonJackpot = TreasureChestLootModalPanel.FormatBracketBadge(TreasureChestRewardTier.LegendaryJackpot, isSuper: false);
            string superCommon = TreasureChestLootModalPanel.FormatBracketBadge(TreasureChestRewardTier.CommonLoot, isSuper: true);
            Assert.IsTrue(superJackpot.Contains("0,3%") && superJackpot.Contains("3×"));
            Assert.IsTrue(commonJackpot.Contains("0,1%"));
            Assert.IsTrue(superCommon.Contains("6,7%"));
            Assert.IsFalse(superCommon.Contains("3×") || superCommon.Contains("3x"),
                $"Super CommonLoot badge must not display 3x multiplier: '{superCommon}'.");
        }
    }
}
