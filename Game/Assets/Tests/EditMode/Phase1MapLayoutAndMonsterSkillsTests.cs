using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class Phase1MapLayoutAndMonsterSkillsTests
    {
        [Test]
        public void Phase1Map_HasOasis_Quarry_AllBiomes_AndGeneralDragonLv7_Reachable()
        {
            var grid = KharDunCenarioAGridData.Build();
            var reached = grid.ComputeReachableFromSpawn(maxStepDelta: 1);

            int oasisTiles = 0, waterTiles = 0, quarryTiles = 0, spiresTiles = 0, ruinsTiles = 0, sporeTiles = 0;
            for (int x = 0; x < KharDunCenarioAGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioAGridData.Height; y++)
            {
                if (grid.WaterTiles[x, y]) waterTiles++;
                switch (grid.Biomes[x, y])
                {
                    case KharDunBiomeZone.Oasis: oasisTiles++; break;
                    case KharDunBiomeZone.Quarry: quarryTiles++; break;
                    case KharDunBiomeZone.CrystalSpires: spiresTiles++; break;
                    case KharDunBiomeZone.CosmicRuins: ruinsTiles++; break;
                    case KharDunBiomeZone.SporeGrove: sporeTiles++; break;
                }
            }

            Assert.Greater(oasisTiles, 50, "Oásis precisa ter bacia ampla");
            Assert.Greater(waterTiles, 10, "Oásis precisa ter espelho d'água");
            Assert.Greater(quarryTiles, 50, "Pedreira precisa ter área ampla");
            Assert.Greater(spiresTiles, 40, "Pináculos de Cristal precisam existir");
            Assert.Greater(ruinsTiles, 40, "Praça do Obelisco precisa existir");
            Assert.Greater(sporeTiles, 40, "Clareira de Esporos precisa existir");

            var dragon = grid.Sockets.Find(s => s.Name == MonsterSkillCatalog.GeneralDragonSocketName);
            Assert.IsNotNull(dragon, "Socket do General Dragão de 3 Cabeças ausente na Pedreira");
            Assert.AreEqual(7, dragon.SuggestedEnemyLevel, "General da Pedreira deve ser nível 7");
            Assert.AreEqual("monster_dragao_tres_cabecas", dragon.SuggestedEnemyAssetId);
            Assert.IsTrue(grid.Walkable[dragon.GridX, dragon.GridY]);
            Assert.IsTrue(reached[dragon.GridX, dragon.GridY], "General Dragão de 3 Cabeças precisa ser alcançável a pé");
            Assert.AreEqual(KharDunBiomeZone.Quarry, grid.Biomes[dragon.GridX, dragon.GridY]);
        }

        [Test]
        public void LevelCurves_MatchPhase1External1To7_Cavern8To13_Boss15_AndPhase2Table17To25()
        {
            Assert.AreEqual(1, MapDepthLevelRules.CenarioAMinLevel);
            Assert.AreEqual(7, MapDepthLevelRules.CenarioAMaxLevel);
            Assert.AreEqual(7, MapDepthLevelRules.CenarioAGeneralDragonLevel);

            Assert.AreEqual(8, MapDepthLevelRules.CenarioBMinLevel);
            Assert.AreEqual(13, MapDepthLevelRules.CenarioBMaxLevel);
            Assert.AreEqual(8, MapDepthLevelRules.CenarioCMinLevel);
            Assert.AreEqual(13, MapDepthLevelRules.CenarioCMaxNormalLevel);
            Assert.AreEqual(15, MapDepthLevelRules.CenarioCBossLevel);
            Assert.AreEqual(15, MapDepthLevelRules.ComputeKharDunCenarioCLevel(11, 35, isBoss: true));

            Assert.AreEqual(17, MapDepthLevelRules.Phase2MinLevel);
            Assert.AreEqual(20, MapDepthLevelRules.Phase2ForestLevel);
            Assert.AreEqual(22, MapDepthLevelRules.Phase2SerpentLevel);
            Assert.AreEqual(25, MapDepthLevelRules.Phase2GlobCavernLevel);
        }

        [Test]
        public void All17Monsters_HaveValidProfiles_Skills_CatalogEntries_AndAssetsOnDisk()
        {
            Assert.AreEqual(17, MonsterSkillCatalog.AllProfiles.Count);
            Assert.AreEqual(19, MonsterSkillCatalog.TotalSkillCount());

            var grid = KharDunCenarioAGridData.Build();
            var phase1AssetsInMap = grid.Sockets.Select(s => s.SuggestedEnemyAssetId).ToHashSet();

            foreach (var p in MonsterSkillCatalog.AllProfiles)
            {
                Assert.IsTrue(MonsterCatalog.Species.ContainsKey(p.SpeciesId), $"Espécie ausente no MonsterCatalog: {p.SpeciesId}");
                Assert.IsNotNull(p.PrimarySkill, $"Skill 1 ausente em {p.AssetId}");
                Assert.Greater(p.PrimarySkill.DamageMultiplier, 1.0f);
                Assert.Greater(p.PrimarySkill.CooldownSeconds, 2.0f);
                Assert.Greater(p.PrimarySkill.TelegraphSeconds, 0.3f);

                if (p.IsGeneral)
                    Assert.IsNotNull(p.SecondarySkill, $"General {p.AssetId} precisa ter 2 skills");
                else
                    Assert.IsNull(p.SecondarySkill, $"Monstro comum {p.AssetId} deve ter exatamente 1 skill");

                if (p.IsPhase1)
                    Assert.IsTrue(phase1AssetsInMap.Contains(p.AssetId), $"Monstro da Fase 1 {p.AssetId} não foi colocado no mapa!");
                else
                    Assert.IsFalse(phase1AssetsInMap.Contains(p.AssetId), $"Monstro da Fase 2 {p.AssetId} NÃO deve entrar no mapa da 1ª fase!");

                string fbx = Path.Combine(Application.dataPath, "Resources", p.ModelResourcePath + ".fbx");
                Assert.IsTrue(File.Exists(fbx), $"FBX rigado ausente: {fbx}");

                string icon1 = Path.Combine(Application.dataPath, "Resources", p.PrimarySkill.IconResourcePath + ".png");
                string sheet1 = Path.Combine(Application.dataPath, "Resources", p.PrimarySkill.SheetResourcePath + ".png");
                Assert.IsTrue(File.Exists(icon1), $"Ícone de skill ausente: {icon1}");
                Assert.IsTrue(File.Exists(sheet1), $"Spritesheet 4x2 ausente: {sheet1}");
            }
        }
    }
}
