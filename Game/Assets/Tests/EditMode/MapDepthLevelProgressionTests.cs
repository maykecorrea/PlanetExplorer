using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.VaelMora;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Garante a regra de progressão por profundidade em todos os mapas de combate:
    /// quanto mais fundo o jogador avança no mapa, maior é o nível dos monstros.
    /// </summary>
    public class MapDepthLevelProgressionTests
    {
        [Test]
        public void KharDunCenarioA_MonsterLevels_ClimbStrictlyWithDepth_FromBaseToCaveMouth()
        {
            var grid = KharDunCenarioAGridData.Build();
            var soldiers = grid.Sockets
                .Where(s => s.Category == KharDunSocketCategory.EncounterEnemy)
                .ToList();

            Assert.GreaterOrEqual(soldiers.Count, 55);

            // Faixas novas por distância à base (Socket_PlayerSpawn em 11,21), regra do Mayke: fase 1 externa Lv. 1..7
            // - dist < 15.0: Lv. 1 | 15..23: Lv. 2 | 23..31.5: Lv. 3 | 31.5..40: Lv. 4 | 40..48: Lv. 5 | 48..55: Lv. 6 | >= 55: Lv. 7
            double BandAvg(float minD, float maxD) => soldiers
                .Where(s => { float d = MapDepthLevelRules.ComputeKharDunCenarioAGridDistance(s.GridX, s.GridY); return d >= minD && d < maxD; })
                .Average(s => s.SuggestedEnemyLevel);

            double nearAvg = BandAvg(0f, 15.0f);
            double lv2Avg = BandAvg(15.0f, 23.0f);
            double lv3Avg = BandAvg(23.0f, 31.5f);
            double lv4Avg = BandAvg(31.5f, 40.0f);
            double lv5Avg = BandAvg(40.0f, 48.0f);
            double lv6Avg = BandAvg(48.0f, 55.0f);
            double caveMouthAvg = BandAvg(55.0f, float.MaxValue);

            Assert.AreEqual(1.0, nearAvg, 0.01, "Saída imediata da base deve ser Lv. 1.");
            Assert.IsTrue(soldiers.Where(s => MapDepthLevelRules.ComputeKharDunCenarioAGridDistance(s.GridX, s.GridY) < 15.0f)
                                  .All(s => s.SuggestedEnemyLevel == 1), "Nenhum soldado acima de Lv. 1 colado na base.");
            Assert.Greater(lv2Avg, nearAvg, "Trecho inicial-médio deve subir acima da base.");
            Assert.Greater(lv3Avg, lv2Avg, "Meio do mapa deve subir acima do início.");
            Assert.Greater(lv4Avg, lv3Avg, "Pináculos/Obelisco devem subir acima do meio.");
            Assert.Greater(lv5Avg, lv4Avg, "Obelisco/Bastião devem subir acima dos Pináculos.");
            Assert.Greater(lv6Avg, lv5Avg, "Entorno da Pedreira/Entrada Leste deve subir acima do Bastião.");
            Assert.Greater(caveMouthAvg, lv6Avg, "Boca da caverna (K1/L6) deve ter o nível máximo de soldados.");
            Assert.AreEqual(7.0, caveMouthAvg, 0.01, "Boca da caverna deve atingir Lv. 7.");

            // Regressão direta do bug reportado: bando ZN2 (praça do Obelisco) não pode mais nascer Lv. 1!
            var zn2 = soldiers.Where(s => s.Name.StartsWith("Socket_Encounter_ZN2_")).ToList();
            Assert.AreEqual(5, zn2.Count);
            foreach (var s in zn2)
                Assert.AreEqual(4, s.SuggestedEnemyLevel, $"{s.Name} no fundo norte deve ser Lv. 4.");

            // Mini-Chefes sobem com a profundidade (C=5, M=6, B=6; base + 1) e superam soldados do seu corredor
            var mbC = grid.Sockets.First(s => s.Name == "Socket_MiniBoss_C");
            var mbM = grid.Sockets.First(s => s.Name == "Socket_MiniBoss_M");
            var mbB = grid.Sockets.First(s => s.Name == "Socket_MiniBoss_B");
            Assert.AreEqual(5, mbC.SuggestedEnemyLevel);
            Assert.AreEqual(6, mbM.SuggestedEnemyLevel);
            Assert.AreEqual(6, mbB.SuggestedEnemyLevel);

            // Round-trip de posição de mundo para o nível de profundidade
            foreach (var s in soldiers)
            {
                float wx = KharDunCenarioAGridData.GridToWorldX(s.GridX);
                float wz = KharDunCenarioAGridData.GridToWorldZ(s.GridY);
                Assert.AreEqual(s.SuggestedEnemyLevel, MapDepthLevelRules.ComputeKharDunCenarioALevelFromWorld(wx, wz, isMiniBoss: false), s.Name);
            }
        }

        [Test]
        public void KharDunCenarioC_5x_MonsterLevels_AndGenerals_ClimbFromEastToWestBoss()
        {
            var grid = KharDunCenarioCGridData.Build();
            var encounters = grid.Sockets.Where(s => s.Category == KharDunCenarioCSocketCategory.EncounterEnemy).ToList();

            double AvgGroup(params string[] tags) => encounters
                .Where(e => tags.Any(t => e.Name.StartsWith($"Socket_Encounter_{t}_")))
                .Average(e => e.SuggestedEnemyLevel);

            double eastStart = AvgGroup("E1", "E2", "E4");
            double eastDeep = AvgGroup("E3", "E5");
            double echoAndWatersEast = AvgGroup("E6", "E7", "E9", "E10");
            double watersWest = AvgGroup("E8", "E11");
            double crystalGallery = AvgGroup("E12", "E14", "E15");
            double abyssPreBoss = AvgGroup("E13");

            Assert.Greater(eastDeep, eastStart);
            Assert.Greater(echoAndWatersEast, eastDeep);
            Assert.Greater(watersWest, echoAndWatersEast);
            Assert.Greater(crystalGallery, watersWest);
            Assert.Greater(abyssPreBoss, crystalGallery);

            var genGate = grid.Sockets.First(s => s.Name == "Socket_MiniBoss_C_Gate");
            var genScarab = grid.Sockets.First(s => s.Name == "Socket_MiniBoss_C_Scarab");
            var genDeep = grid.Sockets.First(s => s.Name == "Socket_MiniBoss_C_DeepGolem");
            var genAbyss = grid.Sockets.First(s => s.Name == "Socket_MiniBoss_C_AbyssScarab");
            var boss = grid.Sockets.First(s => s.Category == KharDunCenarioCSocketCategory.FinalBoss);

            // Faixas novas da caverna da 1ª fase: Lv. 8..13, Generais 11..13, Boss 15
            Assert.AreEqual(11, genGate.SuggestedEnemyLevel);
            Assert.AreEqual(11, genScarab.SuggestedEnemyLevel);
            Assert.AreEqual(12, genDeep.SuggestedEnemyLevel);
            Assert.AreEqual(13, genAbyss.SuggestedEnemyLevel);
            Assert.AreEqual(15, boss.SuggestedEnemyLevel);
            Assert.That(eastStart, Is.InRange(8.0, 13.0), "Caverna começa em Lv. 8..13.");
            Assert.That(abyssPreBoss, Is.InRange(8.0, 13.0), "Pré-boss da caverna fica em Lv. 8..13.");
            Assert.Less(genAbyss.SuggestedEnemyLevel, boss.SuggestedEnemyLevel);

            // Round-trip de posição de mundo para o nível de profundidade dos Generais
            foreach (var g in new[] { genGate, genScarab, genDeep, genAbyss })
            {
                float wx = KharDunCenarioCGridData.GridToWorldX(g.GridX);
                float wz = KharDunCenarioCGridData.GridToWorldZ(g.GridY);
                Assert.AreEqual(g.SuggestedEnemyLevel, MapDepthLevelRules.ComputeKharDunCenarioCLevelFromWorld(wx, wz, isGeneral: true), g.Name);
            }
        }

        [Test]
        public void PillarWar_RingLevels_ClimbFromInnerToOuterRings()
        {
            int inner = MapDepthLevelRules.ComputePillarWarRingLevel(18.5f, 18.5f, 26.0f, KharDunPillarPuzzleData.WarMinLevel, KharDunPillarPuzzleData.WarMaxLevel);
            int mid = MapDepthLevelRules.ComputePillarWarRingLevel(22.25f, 18.5f, 26.0f, KharDunPillarPuzzleData.WarMinLevel, KharDunPillarPuzzleData.WarMaxLevel);
            int outer = MapDepthLevelRules.ComputePillarWarRingLevel(26.0f, 18.5f, 26.0f, KharDunPillarPuzzleData.WarMinLevel, KharDunPillarPuzzleData.WarMaxLevel);

            Assert.AreEqual(KharDunPillarPuzzleData.WarMinLevel, inner);
            Assert.GreaterOrEqual(mid, inner);
            Assert.GreaterOrEqual(outer, mid);
            Assert.AreEqual(KharDunPillarPuzzleData.WarMaxLevel, outer);
        }

        [Test]
        public void VaelMora_Surface_SerpentCavern_AndAbyss_ClimbStrictlyWithDepth()
        {
            // 1. Superfície 1000×1000 m: bônus cresce com a distância do pouso (500, 116)
            var swarm = VaelMoraMobPlacement.SwarmSurface;
            var nearSwarm = swarm.Where(p => VmVec2.Distance(p.Pos, VaelMoraLayout.PlayerSpawn) < 330f).ToList();
            var midSwarm = swarm.Where(p => { float d = VmVec2.Distance(p.Pos, VaelMoraLayout.PlayerSpawn); return d >= 330f && d < 510f; }).ToList();
            var deepSwarm = swarm.Where(p => { float d = VmVec2.Distance(p.Pos, VaelMoraLayout.PlayerSpawn); return d >= 510f && d < 690f; }).ToList();
            var farSwarm = swarm.Where(p => VmVec2.Distance(p.Pos, VaelMoraLayout.PlayerSpawn) >= 690f).ToList();

            Assert.IsNotEmpty(nearSwarm);
            Assert.IsNotEmpty(midSwarm);
            Assert.IsNotEmpty(deepSwarm);
            Assert.IsNotEmpty(farSwarm);
            Assert.IsTrue(nearSwarm.All(p => p.DepthLevelBonus == 0));
            Assert.IsTrue(midSwarm.All(p => p.DepthLevelBonus == 1));
            Assert.IsTrue(deepSwarm.All(p => p.DepthLevelBonus == 2));
            Assert.IsTrue(farSwarm.All(p => p.DepthLevelBonus == 3));

            // 2. Grande Caverna da Serpente: Ala 1 (+0) → Ala 2 (+1) → Ala 3 (+2) → Ala 4 (+3)
            var cavern = VaelMoraMobPlacement.SerpentCavern;
            Assert.AreEqual(36, cavern.Length);
            double ala1 = cavern.Take(9).Average(p => p.DepthLevelBonus);
            double ala2 = cavern.Skip(9).Take(9).Average(p => p.DepthLevelBonus);
            double ala3 = cavern.Skip(18).Take(8).Average(p => p.DepthLevelBonus);
            double ala4 = cavern.Skip(26).Average(p => p.DepthLevelBonus);
            Assert.AreEqual(0.0, ala1, 0.01);
            Assert.AreEqual(1.0, ala2, 0.01);
            Assert.AreEqual(2.0, ala3, 0.01);
            Assert.AreEqual(3.0, ala4, 0.01);

            // Round-trip de mundo → localZ da caverna
            foreach (var c in cavern)
            {
                int fromWorld = MapDepthLevelRules.ComputeVaelMoraSerpentCavernDepthBonusFromWorld(c.Pos.X, c.Pos.Z);
                Assert.AreEqual(c.DepthLevelBonus, fromWorld, c.Id);
            }

            // 3. Labirinto do Abismo 2.5D: entrada (+0) < meio (+1) < fossa (+2) < pré-boss/topo secreto (+3)
            int bEntrance = MapDepthLevelRules.ComputeVaelMoraAbyssDepthBonusFromCell(10, 4);
            int bMid = MapDepthLevelRules.ComputeVaelMoraAbyssDepthBonusFromCell(22, 9);
            int bTrench = MapDepthLevelRules.ComputeVaelMoraAbyssDepthBonusFromCell(33, 17);
            int bPreBoss = MapDepthLevelRules.ComputeVaelMoraAbyssDepthBonusFromCell(52, 12);
            Assert.AreEqual(0, bEntrance);
            Assert.Greater(bMid, bEntrance);
            Assert.Greater(bTrench, bMid);
            Assert.GreaterOrEqual(bPreBoss, bTrench);
            Assert.AreEqual(3, bPreBoss);
        }

        [Test]
        public void CenarioC_CrystalBeetles_AndGiantMiniBossAlpha_LevelSizeBestiaryAndChestDrop()
        {
            var grid = KharDunCenarioCGridData.Build();
            var spawn = grid.Sockets.First(s => s.Name == "Socket_PlayerSpawn_CenarioC");
            var alpha = grid.FindSocket(PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleAlphaSocketName);
            var boss = grid.Sockets.First(s => s.Category == KharDunCenarioCSocketCategory.FinalBoss);

            Assert.IsNotNull(alpha, "Mini-Chefe Besouro de Cristal Alfa deve existir no fundo da caverna antes do Boss.");
            Assert.IsTrue(grid.IsReachable(spawn.GridX, spawn.GridY, alpha.GridX, alpha.GridY));
            Assert.Greater(alpha.GridX, boss.GridX, "Mini-Chefe deve ficar antes da Cidadela do Boss.");
            Assert.AreEqual(KharDunCenarioCGridData.MaxNormalEnemyLevel + PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleMiniBossLevelBonus, alpha.SuggestedEnemyLevel,
                "Mini-Chefe Alfa deve ficar acima dos besouros do fundo da caverna usando CrystalBeetleMiniBossLevelBonus (13 + 1 = 14).");
            Assert.Less(alpha.SuggestedEnemyLevel, boss.SuggestedEnemyLevel,
                "Mini-Chefe Alfa (14) deve ter nível estritamente menor que o Boss final da caverna (15).");
            Assert.GreaterOrEqual(
                PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleAlphaHeightMeters,
                PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleCommonHeightMeters * 2.0f);

            var deepBeetles = grid.Sockets.Where(s =>
                s.Category == KharDunCenarioCSocketCategory.EncounterEnemy &&
                !PlanetDiscover.Core.Monsters.KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(s.Name) &&
                PlanetDiscover.Core.Monsters.KharDunCrabRules.IsCrystalBeetleName(s.SuggestedAssetId)).ToList();
            Assert.AreEqual(9, deepBeetles.Count, "E13, E14 e E15 no fundo da caverna devem abrigar 9 Besouros de Cristal comuns.");
            Assert.IsTrue(deepBeetles.All(b => b.SuggestedEnemyLevel <= KharDunCenarioCGridData.MaxNormalEnemyLevel));

            var broodBeetles = grid.Sockets.Where(s =>
                s.Category == KharDunCenarioCSocketCategory.EncounterEnemy &&
                PlanetDiscover.Core.Monsters.KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(s.Name)).ToList();
            Assert.AreEqual(PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleBroodCount, broodBeetles.Count,
                "Arena ampliada do Mini-Chefe deve abrigar exatamente 23 filhotes de Besouro de Cristal.");
            Assert.IsTrue(broodBeetles.All(b =>
                b.SuggestedEnemyLevel >= PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleBroodMinLevel &&
                b.SuggestedEnemyLevel <= PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleBroodMaxLevel));

            PlanetDiscover.Core.Monsters.MonsterBestiaryCodex.EnsureInitialized();
            var commonEntry = PlanetDiscover.Core.Monsters.MonsterBestiaryCodex.GetMonster(PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleSpeciesId);
            var broodEntry = PlanetDiscover.Core.Monsters.MonsterBestiaryCodex.GetMonster(PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleBroodSpeciesId);
            var alphaEntry = PlanetDiscover.Core.Monsters.MonsterBestiaryCodex.GetMonster(PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleAlphaSpeciesId);
            Assert.IsNotNull(commonEntry, "Besouro de Cristal deve constar no Bestiário.");
            Assert.IsNotNull(broodEntry, "Besouro de Cristal Filhote deve constar no Bestiário.");
            Assert.AreEqual(PlanetDiscover.Core.Monsters.MonsterCombatRank.Soldier, broodEntry.Rank);
            Assert.IsNotNull(alphaEntry, "Besouro de Cristal Alfa deve constar no Bestiário.");
            Assert.AreEqual(PlanetDiscover.Core.Monsters.MonsterCombatRank.General, alphaEntry.Rank);

            // Drop 100% garantido de Super Baú do Tesouro ao derrotar o Mini-Chefe Alfa (roll determinístico 0.0)
            bool dropped = PlanetDiscover.Core.Items.TreasureChestCatalog.TryRollSuperChestDrop(
                PlanetDiscover.Core.Monsters.MonsterCombatRank.General,
                "planet_khardun",
                PlanetDiscover.Core.Monsters.KharDunCrabRules.CrystalBeetleAlphaDisplayName,
                KharDunCenarioCGridData.GridToWorldX(alpha.GridX),
                KharDunCenarioCGridData.GridToWorldZ(alpha.GridY),
                new System.Random(42),
                out var chest,
                deterministicRoll01: 0.0);
            Assert.IsTrue(dropped, "Derrotar o Mini-Chefe Alfa deve garantir drop de Super Baú.");
            Assert.IsNotNull(chest);
            Assert.AreEqual(PlanetDiscover.Core.Items.TreasureChestKind.Super, chest.Kind);
        }

        [Test]
        public void StrategicMiniBossCatalog_CenarioA_LevelsClimbMonotonicallyByDistance()
        {
            var ordered = PlanetDiscover.Core.Monsters.StrategicMiniBossCatalog.AllCenarioAMiniBosses
                .OrderBy(p => MapDepthLevelRules.ComputeKharDunCenarioAGridDistance(p.GridX, p.GridY))
                .ToList();

            Assert.AreEqual(5, ordered.Count, "Cenário A deve ter 5 Mini-Bosses estratégicos (4 do Drive + Hidra 3C).");
            for (int i = 1; i < ordered.Count; i++)
            {
                Assert.GreaterOrEqual(ordered[i].Level, ordered[i - 1].Level,
                    $"Inversão por distância no Cenário A: {ordered[i - 1].SpeciesId} (Lv.{ordered[i - 1].Level}) > {ordered[i].SpeciesId} (Lv.{ordered[i].Level}).");
            }

            Assert.AreEqual(3, ordered[0].Level, ordered[0].SpeciesId);
            Assert.AreEqual(4, ordered[1].Level, ordered[1].SpeciesId);
            Assert.AreEqual(5, ordered[2].Level, ordered[2].SpeciesId);
            Assert.AreEqual(5, ordered[3].Level, ordered[3].SpeciesId);
            Assert.AreEqual(7, ordered[4].Level, ordered[4].SpeciesId);
            Assert.Less(ordered[0].Level, ordered[1].Level);
            Assert.LessOrEqual(ordered[1].Level, ordered[2].Level);
            Assert.LessOrEqual(ordered[2].Level, ordered[3].Level);
            Assert.Less(ordered[3].Level, ordered[4].Level);
            Assert.AreEqual(PlanetDiscover.Core.Monsters.StrategicMiniBossCatalog.IdHydraGeneral, ordered[4].SpeciesId);
        }
    }
}
