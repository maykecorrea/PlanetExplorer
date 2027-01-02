using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Validação dos novos monstros da 1ª fase (Escorpião de Cristal na área externa + Besouro de Cristal na caverna)
    /// e da lógica completa do Monstro Jackpot ("Coletor Dourado", modelo 4.zip).
    /// </summary>
    public class NewMonstersAndJackpotGoblinTests
    {
        [Test]
        public void Phase1_ExternalArea_HasCrystalScorpion_Walkable_AndRegistered()
        {
            var gridA = KharDunCenarioAGridData.Build();
            var reach = gridA.ComputeReachableFromSpawn();
            var scorpions = gridA.Sockets
                .Where(s => s.Category == KharDunSocketCategory.EncounterEnemy &&
                            KharDunCrabRules.IsCrystalScorpionName(s.SuggestedEnemyAssetId))
                .ToList();

            Assert.GreaterOrEqual(scorpions.Count, 5, "Área externa da 1ª fase deve conter vários Escorpiões de Cristal das Dunas.");
            foreach (var s in scorpions)
            {
                Assert.IsTrue(gridA.Walkable[s.GridX, s.GridY], $"{s.Name} deve estar em tile andável.");
                Assert.IsTrue(reach[s.GridX, s.GridY], $"{s.Name} deve ser alcançável a partir do spawn.");
                Assert.AreEqual(KharDunCrabRules.CrystalScorpionSpeciesId,
                    KharDunCrabRules.ResolveEncounterSpecies(s.SuggestedEnemyAssetId, "khardun_scout_weak"));
            }

            Assert.IsTrue(MonsterCatalog.Species.ContainsKey(KharDunCrabRules.CrystalScorpionSpeciesId));
            Assert.IsNotNull(MonsterBestiaryCodex.GetMonster(KharDunCrabRules.CrystalScorpionSpeciesId));
        }

        [Test]
        public void Phase1_Cavern_HasCrystalBeetle_EncountersAndMiniBossAlpha()
        {
            var gridC = KharDunCenarioCGridData.Build();
            var beetles = gridC.Sockets
                .Where(s => KharDunCrabRules.IsCrystalBeetleName(s.SuggestedAssetId))
                .ToList();
            Assert.GreaterOrEqual(beetles.Count, 10, "Caverna da 1ª fase deve ter os 9 Besouros de Cristal comuns + Mini-Chefe Alfa.");
        }

        [Test]
        public void JackpotGoblin_SceneEligibility_BlocksSquadBattleTerraNovaAndShipModes()
        {
            // Proibidos: nave, hangar, menu/espaço, hub orbital, modo esquadrão e Terra Nova
            Assert.IsFalse(JackpotGoblinRules.IsSceneAllowed("Scene_MotherShip_Base", false, false, false));
            Assert.IsFalse(JackpotGoblinRules.IsSceneAllowed("Scene_Hangar_360", false, false, false));
            Assert.IsFalse(JackpotGoblinRules.IsSceneAllowed("PlanetDiscover", false, false, false));
            Assert.IsFalse(JackpotGoblinRules.IsSceneAllowed("Scene_AureaNexo", false, false, false));
            Assert.IsFalse(JackpotGoblinRules.IsSceneAllowed("Scene_KharDun_CenarioA", true, false, false), "Bloqueado em Batalha de Esquadrões");
            Assert.IsFalse(JackpotGoblinRules.IsSceneAllowed("Scene_KharDun_CenarioA", false, true, false), "Bloqueado em Terra Nova");
            Assert.IsFalse(JackpotGoblinRules.IsSceneAllowed("Scene_KharDun_CenarioA", false, false, true), "Bloqueado em Voo Espacial/Nave");

            // Permitidos: mapas jogáveis de exploração/combate
            Assert.IsTrue(JackpotGoblinRules.IsSceneAllowed("Scene_KharDun_CenarioA", false, false, false));
            Assert.IsTrue(JackpotGoblinRules.IsSceneAllowed("Scene_KharDun_CenarioB", false, false, false));
            Assert.IsTrue(JackpotGoblinRules.IsSceneAllowed("Scene_KharDun_CenarioC", false, false, false));
            Assert.IsTrue(JackpotGoblinRules.IsSceneAllowed("Scene_VaelMora", false, false, false));
            Assert.IsTrue(JackpotGoblinRules.IsSceneAllowed("Scene_SelvaVyr", false, false, false));
            Assert.IsTrue(JackpotGoblinRules.IsSceneAllowed("Scene_FerrumIX", false, false, false));
            Assert.IsTrue(JackpotGoblinRules.IsSceneAllowed("Scene_NoZero", false, false, false));
            Assert.IsTrue(JackpotGoblinRules.IsSceneAllowed("Scene_MiragemDeVidro", false, false, false));
        }

        [Test]
        public void JackpotGoblin_CooldownChanceTimerAndProportionalLoot_WorkCorrectly()
        {
            Assert.IsFalse(JackpotGoblinRules.CanAttemptRandomSpawn(60f, false, false));
            Assert.IsTrue(JackpotGoblinRules.CanAttemptRandomSpawn(JackpotGoblinRules.MinSpawnCooldownSeconds, false, false));
            Assert.IsFalse(JackpotGoblinRules.CanAttemptRandomSpawn(300f, true, false));
            Assert.IsFalse(JackpotGoblinRules.CanAttemptRandomSpawn(300f, false, true));
            Assert.GreaterOrEqual(JackpotGoblinRules.MinSpawnCooldownSeconds, 3600f);
            Assert.AreEqual(3600.0f, JackpotGoblinRules.MinSpawnCooldownSeconds, 0.0001f);
            Assert.GreaterOrEqual(JackpotGoblinRules.InitialGraceAfterSceneLoadSeconds, 180f);
            Assert.GreaterOrEqual(JackpotGoblinRules.SpawnCheckIntervalSeconds, 60f);
            Assert.Greater(JackpotGoblinRules.SpawnChancePerCheck, 0f);
            Assert.LessOrEqual(JackpotGoblinRules.SpawnChancePerCheck, 0.005f);
            Assert.AreEqual(0.002f, JackpotGoblinRules.SpawnChancePerCheck, 0.00001f);

            Assert.IsTrue(JackpotGoblinRules.RollSpawnChance(JackpotGoblinRules.SpawnChancePerCheck * 0.5));
            Assert.IsTrue(JackpotGoblinRules.RollSpawnChance(0.0019));
            Assert.IsFalse(JackpotGoblinRules.RollSpawnChance(0.0020));
            Assert.IsFalse(JackpotGoblinRules.RollSpawnChance(0.0039));
            Assert.IsFalse(JackpotGoblinRules.RollSpawnChance(0.01));
            Assert.IsFalse(JackpotGoblinRules.RollSpawnChance(0.50));
            Assert.AreEqual("01:00", JackpotGoblinRules.FormatCountdown(60f));
            Assert.AreEqual("00:10", JackpotGoblinRules.FormatCountdown(9.4f));

            // Dano de 35% do HP deve cruzar 3 marcos parciais (10%, 20%, 30%)
            int crossed = JackpotGoblinRules.CountCrossedHitLootMilestones(1000f, 1000f, 650f);
            Assert.AreEqual(3, crossed);

            var partial = JackpotGoblinRules.ComputeIncrementalHitLoot(5, 1, 12345);
            Assert.Greater(partial.SobAmount, 0);
            Assert.GreaterOrEqual(partial.Items.Count, 1);

            var kill = JackpotGoblinRules.ComputeJackpotKillLoot(5, 12345);
            Assert.Greater(kill.SobAmount, partial.SobAmount * 5, "Morte dentro do minuto deve dar Jackpot massivo de SOB.");
            Assert.GreaterOrEqual(kill.Items.Count, 6, "Morte deve dropar vários minerais, poções e equipamentos.");
            Assert.IsTrue(kill.Items.Any(i => i.ItemId.StartsWith("ore_")));
            Assert.IsTrue(kill.Items.Any(i => i.ItemId.StartsWith("pot_")));
        }

        [Test]
        public void JackpotGoblin_SmartFlee_AvoidsWallDirectlyBehindIt()
        {
            // Herói em (-5, 0), Jackpot em (0, 0) -> fuga reta seria +X, mas há parede em x > 0.8
            var dir = JackpotGoblinRules.ChooseBestFleeDirection(
                0f, 0f,
                -5f, 0f,
                1f, 0f,
                (x, z) => x <= 0.8f);

            Assert.Less(dir.dx, 0.5f, "Deve desviar da parede em +X em vez de bater nela.");
            Assert.Greater(System.Math.Abs(dir.dz), 0.5f, "Deve contornar lateralmente pelo eixo Z.");
        }
    
        [Test]
        public void JackpotGoblin_LootItemIds_AllExistInItemCatalog()
        {
            var ids = new System.Collections.Generic.HashSet<string>();
            for (int lv = 1; lv <= 30; lv++)
            for (int seed = 1; seed <= 40; seed++)
            {
                for (int m = 1; m <= 9; m++)
                    foreach (var it in JackpotGoblinRules.ComputeIncrementalHitLoot(lv, m, seed).Items) ids.Add(it.ItemId);
                foreach (var it in JackpotGoblinRules.ComputeJackpotKillLoot(lv, seed).Items) ids.Add(it.ItemId);
            }
            Assert.Greater(ids.Count, 5);
            foreach (var id in ids)
                Assert.IsNotNull(ItemCatalog.Get(id), $"Item do Jackpot inexistente no catálogo: {id}");
        }

        [Test]
        public void JackpotGoblin_HitLootMilestones_TenPercentSteps_NeverIncludeDeath()
        {
            Assert.AreEqual(1, JackpotGoblinRules.CountCrossedHitLootMilestones(1000f, 1000f, 899f));
            Assert.AreEqual(0, JackpotGoblinRules.CountCrossedHitLootMilestones(1000f, 899f, 850f));
            Assert.AreEqual(9, JackpotGoblinRules.CountCrossedHitLootMilestones(1000f, 1000f, 0f), "A morte não conta como marco parcial (o 10º é o Jackpot final).");
            Assert.AreEqual(60f, JackpotGoblinRules.DurationSeconds);
        }

        [Test]
        public void JackpotGoblin_DreamWorldAllowed_AureaNexoBlocked()
        {
            Assert.IsTrue(JackpotGoblinRules.IsSceneAllowed("Scene_DreamWorld", false, false, false));
            Assert.IsFalse(JackpotGoblinRules.IsSceneAllowed("Scene_AureaNexo", false, false, false), "Áurea-Nexo é capital/hub sem combate de mapa.");
        }

        [Test]
        public void JackpotGoblin_OnlyFleesAndStartsTimerAfterBeingHit_AndAvoidsThinObstacles()
        {
            Assert.AreEqual(0f, JackpotGoblinRules.AlertProximityRadiusMeters, 0.0001f);
            Assert.IsFalse(JackpotGoblinRules.ShouldStartFleeOnProximity(0.5f));
            Assert.IsFalse(JackpotGoblinRules.ShouldStartFleeOnProximity(5.0f));
            Assert.IsFalse(JackpotGoblinRules.ShouldStartFleeOnProximity(12.0f));

            Assert.IsFalse(JackpotGoblinRules.ShouldTickEscapeCountdown(JackpotGoblinPhase.Emerging));
            Assert.IsFalse(JackpotGoblinRules.ShouldTickEscapeCountdown(JackpotGoblinPhase.IdleWaiting));
            Assert.IsTrue(JackpotGoblinRules.ShouldTickEscapeCountdown(JackpotGoblinPhase.Fleeing));
            Assert.IsFalse(JackpotGoblinRules.ShouldTickEscapeCountdown(JackpotGoblinPhase.Escaping));
            Assert.IsFalse(JackpotGoblinRules.ShouldTickEscapeCountdown(JackpotGoblinPhase.Dead));

            // Pedra fina diretamente em +X entre 0.7m e 1.0m: precisa desviar sem atravessar
            var dir = JackpotGoblinRules.ChooseBestFleeDirection(
                0f, 0f,
                -4f, 0f,
                1f, 0f,
                (x, z) => !(x > 0.7f && x < 1.0f && System.Math.Abs(z) < 0.3f));
            Assert.Greater(System.Math.Abs(dir.dz), 0.35f, "Deve contornar obstáculo fino a 0.85 m.");
        }

        [Test]
        public void JackpotGoblin_TimerDisplay_ShowsActiveIdleWaitCountdown_ThenFleeing_ThenEscaping()
        {
            Assert.AreEqual(180f, JackpotGoblinRules.ComputeIdleWaitRemainingSeconds(0f), 0.001f);
            Assert.AreEqual(180f, JackpotGoblinRules.ComputeIdleWaitRemainingSeconds(-5f), 0.001f);
            Assert.AreEqual(135f, JackpotGoblinRules.ComputeIdleWaitRemainingSeconds(45f), 0.001f);
            Assert.AreEqual(0f, JackpotGoblinRules.ComputeIdleWaitRemainingSeconds(180f), 0.001f);
            Assert.AreEqual(0f, JackpotGoblinRules.ComputeIdleWaitRemainingSeconds(240f), 0.001f);

            // Emerging / IdleWaiting: nunca exibe 01:00 congelado; mostra contagem real de espera (180s -> 0s)
            Assert.AreEqual(JackpotTimerDisplayMode.Waiting, JackpotGoblinRules.ResolveTimerDisplayMode(JackpotGoblinPhase.Emerging, 60f));
            Assert.AreEqual(JackpotTimerDisplayMode.Waiting, JackpotGoblinRules.ResolveTimerDisplayMode(JackpotGoblinPhase.IdleWaiting, 60f));
            Assert.AreEqual(180f, JackpotGoblinRules.ResolveActiveClockSeconds(JackpotGoblinPhase.IdleWaiting, 60f, 180f), 0.001f);
            Assert.AreEqual(135f, JackpotGoblinRules.ResolveActiveClockSeconds(JackpotGoblinPhase.IdleWaiting, 60f, 135f), 0.001f);
            Assert.AreEqual("ESPERA 03:00", JackpotGoblinRules.FormatTimerPillText(JackpotGoblinPhase.IdleWaiting, 60f, 180f, false));
            Assert.AreEqual("ESPERA 02:15", JackpotGoblinRules.FormatTimerPillText(JackpotGoblinPhase.IdleWaiting, 60f, 135f, false));
            Assert.AreEqual("WAIT 00:08", JackpotGoblinRules.FormatTimerPillText(JackpotGoblinPhase.IdleWaiting, 60f, 8f, true));
            StringAssert.DoesNotContain("01:00", JackpotGoblinRules.FormatTimerPillText(JackpotGoblinPhase.IdleWaiting, 60f, 180f, false));
            StringAssert.DoesNotContain("01:00", JackpotGoblinRules.FormatStatusText(JackpotGoblinPhase.IdleWaiting, 60f, 180f, false));
            StringAssert.Contains("Vai sumir", JackpotGoblinRules.FormatStatusText(JackpotGoblinPhase.IdleWaiting, 60f, 8f, false));
            StringAssert.Contains("Vanishing soon", JackpotGoblinRules.FormatStatusText(JackpotGoblinPhase.IdleWaiting, 60f, 8f, true));

            // Fleeing após 1º golpe: troca para cronômetro de caçada (60s -> 0s) e urgente <= 10s
            Assert.AreEqual(JackpotTimerDisplayMode.Countdown, JackpotGoblinRules.ResolveTimerDisplayMode(JackpotGoblinPhase.Fleeing, 60f));
            Assert.AreEqual(JackpotTimerDisplayMode.Countdown, JackpotGoblinRules.ResolveTimerDisplayMode(JackpotGoblinPhase.Fleeing, 11f));
            Assert.AreEqual(JackpotTimerDisplayMode.Urgent, JackpotGoblinRules.ResolveTimerDisplayMode(JackpotGoblinPhase.Fleeing, 10f));
            Assert.AreEqual(JackpotTimerDisplayMode.Urgent, JackpotGoblinRules.ResolveTimerDisplayMode(JackpotGoblinPhase.Fleeing, 0.2f));
            Assert.AreEqual(59.2f, JackpotGoblinRules.ResolveActiveClockSeconds(JackpotGoblinPhase.Fleeing, 59.2f, 135f), 0.001f);
            Assert.AreEqual("01:00", JackpotGoblinRules.FormatTimerPillText(JackpotGoblinPhase.Fleeing, 60f, 135f, false));
            Assert.AreEqual("00:59", JackpotGoblinRules.FormatTimerPillText(JackpotGoblinPhase.Fleeing, 58.6f, 135f, false));
            Assert.AreEqual("00:10", JackpotGoblinRules.FormatTimerPillText(JackpotGoblinPhase.Fleeing, 9.4f, 135f, false));
            StringAssert.Contains("Em fuga", JackpotGoblinRules.FormatStatusText(JackpotGoblinPhase.Fleeing, 45f, 135f, false));
            StringAssert.Contains("Abrindo portal", JackpotGoblinRules.FormatStatusText(JackpotGoblinPhase.Fleeing, 9f, 135f, false));

            // Escaping: nunca volta para "Aguardando" nem mostra 01:00 (tanto por timeout de 180s quanto por 00:00)
            Assert.AreEqual(JackpotTimerDisplayMode.Escaping, JackpotGoblinRules.ResolveTimerDisplayMode(JackpotGoblinPhase.Escaping, 60f));
            Assert.AreEqual(JackpotTimerDisplayMode.Escaping, JackpotGoblinRules.ResolveTimerDisplayMode(JackpotGoblinPhase.Escaping, 0f));
            Assert.AreEqual(0f, JackpotGoblinRules.ResolveActiveClockSeconds(JackpotGoblinPhase.Escaping, 60f, 0f), 0.001f);
            Assert.AreEqual("PORTAL", JackpotGoblinRules.FormatTimerPillText(JackpotGoblinPhase.Escaping, 60f, 0f, false));
            Assert.AreEqual("PORTAL", JackpotGoblinRules.FormatTimerPillText(JackpotGoblinPhase.Escaping, 0f, 0f, true));
            StringAssert.Contains("Fugindo pelo portal", JackpotGoblinRules.FormatStatusText(JackpotGoblinPhase.Escaping, 60f, 0f, false));
            StringAssert.Contains("Escaping through the golden portal", JackpotGoblinRules.FormatStatusText(JackpotGoblinPhase.Escaping, 0f, 0f, true));
            StringAssert.DoesNotContain("Aguardando", JackpotGoblinRules.FormatStatusText(JackpotGoblinPhase.Escaping, 60f, 0f, false));

            // Ended (Dead / Escaped)
            Assert.AreEqual(JackpotTimerDisplayMode.Ended, JackpotGoblinRules.ResolveTimerDisplayMode(JackpotGoblinPhase.Dead, 15f));
            Assert.AreEqual(JackpotTimerDisplayMode.Ended, JackpotGoblinRules.ResolveTimerDisplayMode(JackpotGoblinPhase.Escaped, 0f));
            Assert.AreEqual(0f, JackpotGoblinRules.ResolveActiveClockSeconds(JackpotGoblinPhase.Dead, 15f, 120f), 0.001f);
            Assert.AreEqual(string.Empty, JackpotGoblinRules.FormatStatusText(JackpotGoblinPhase.Escaped, 0f, 0f, false));
        }

        [Test]
        public void JackpotGoblin_SectorLevelBonusAndDefenseScaling_WorkCorrectly()
        {
            Assert.AreEqual(3, JackpotGoblinRules.SectorLevelBonus);

            int[] sampleSectorLevels = { -5, 0, 1, 4, 5, 10, 16, 28, 37, 56, 71, 79, 85, 89, 97 };
            foreach (int lv in sampleSectorLevels)
            {
                Assert.AreEqual(
                    System.Math.Max(1, lv) + 3,
                    JackpotGoblinRules.ComputeGoblinLevelForSector(lv),
                    $"ComputeGoblinLevelForSector({lv}) deve retornar Max(1, lv) + 3.");
            }

            int prevDef = JackpotGoblinRules.ComputeDefenseForLevel(1);
            Assert.Greater(prevDef, 0);
            for (int lv = 2; lv <= 100; lv++)
            {
                int def = JackpotGoblinRules.ComputeDefenseForLevel(lv);
                Assert.Greater(def, 4, $"Defesa no nivel {lv} deve exceder o valor fixo antigo (4).");
                Assert.Greater(def, prevDef, $"Defesa deve escalar monotonicamente entre niveis {lv - 1} e {lv}.");
                prevDef = def;
            }

            Assert.AreEqual(666, JackpotGoblinRules.ComputeMaxHpForLevel(1));
            Assert.AreEqual(1422, JackpotGoblinRules.ComputeMaxHpForLevel(7));
            int prevHp = JackpotGoblinRules.ComputeMaxHpForLevel(1);
            for (int lv = 2; lv <= 100; lv++)
            {
                int bonus = lv > 15 ? (lv - 15) * 45 : 0;
                int expectedHp = (int)System.Math.Round(System.Math.Max(220, 180 + lv * 42 + bonus) * 3.0f);
                int hp = JackpotGoblinRules.ComputeMaxHpForLevel(lv);
                Assert.AreEqual(expectedHp, hp, $"HP no nivel {lv} deve refletir escala 3.0x.");
                Assert.Greater(hp, prevHp, $"HP deve escalar monotonicamente entre niveis {lv - 1} e {lv}.");
                prevHp = hp;
            }
        }

        [Test]
        public void JackpotGoblin_ResolveSectorMonsterLevel_UsesMedian_SceneDefaults_AndDreamWorldFallback()
        {
            // Mediana impar resistente a 1 chefe outlier muito acima
            Assert.AreEqual(
                5,
                JackpotGoblinRules.ResolveSectorMonsterLevel(
                    "Scene_KharDun_CenarioB",
                    new[] { 4, 25, 5, 4, 5 },
                    fallbackHeroLevel: 40));

            // Mediana par arredondada para cima/media e resistente a outlier
            Assert.AreEqual(
                11,
                JackpotGoblinRules.ResolveSectorMonsterLevel(
                    "Scene_KharDun_CenarioC",
                    new[] { 10, 12 },
                    fallbackHeroLevel: 40));
            Assert.AreEqual(
                11,
                JackpotGoblinRules.ResolveSectorMonsterLevel(
                    "Scene_KharDun_CenarioC",
                    new[] { 10, 10, 12, 99 },
                    fallbackHeroLevel: 40));

            // Ignora entradas invalidas (<= 0)
            Assert.AreEqual(
                21,
                JackpotGoblinRules.ResolveSectorMonsterLevel(
                    "Scene_VaelMora",
                    new[] { 0, -3, 19, 21, 99 },
                    fallbackHeroLevel: 50));

            // Lista apenas com valores invalidos cai para o padrao da cena
            Assert.AreEqual(
                28,
                JackpotGoblinRules.ResolveSectorMonsterLevel(
                    "Scene_FerrumIX",
                    new[] { 0, -1 },
                    fallbackHeroLevel: 99));

            // Todas as 12 cenas de combate usam seu nivel padrao exato quando lista esta vazia
            var expectedDefaults = new (string Scene, int Level)[]
            {
                ("Scene_KharDun_CenarioA", 4),
                ("Scene_KharDun_CenarioB", 11),
                ("Scene_KharDun_CenarioC", 11),
                ("Scene_VaelMora", 21),
                ("Scene_FerrumIX", 28),
                ("Scene_NoZero", 37),
                ("Scene_MiragemDeVidro", 56),
                ("Scene_SelvaVyr", 71),
                ("Scene_FendaDestrocos", 79),
                ("Scene_EclipsePerpetuo", 85),
                ("Scene_MarDeNevoa", 89),
                ("Scene_CoracaoAnu", 97),
            };
            Assert.AreEqual(12, expectedDefaults.Length);
            foreach (var entry in expectedDefaults)
            {
                Assert.AreEqual(
                    entry.Level,
                    JackpotGoblinRules.GetDefaultSectorMonsterLevel(entry.Scene),
                    $"Nivel padrao incorreto para {entry.Scene}.");
                Assert.AreEqual(
                    entry.Level,
                    JackpotGoblinRules.ResolveSectorMonsterLevel(entry.Scene, System.Array.Empty<int>(), fallbackHeroLevel: 1),
                    $"ResolveSectorMonsterLevel com lista vazia falhou para {entry.Scene}.");
                Assert.AreEqual(
                    entry.Level,
                    JackpotGoblinRules.ResolveSectorMonsterLevel(entry.Scene, null, fallbackHeroLevel: 99),
                    $"ResolveSectorMonsterLevel com lista nula falhou para {entry.Scene}.");
            }

            // Scene_DreamWorld usa fallbackHeroLevel (com piso >= 1)
            Assert.AreEqual(
                23,
                JackpotGoblinRules.ResolveSectorMonsterLevel("Scene_DreamWorld", System.Array.Empty<int>(), fallbackHeroLevel: 23));
            Assert.AreEqual(
                17,
                JackpotGoblinRules.ResolveSectorMonsterLevel("Scene_DreamWorld", null, fallbackHeroLevel: 17));
            Assert.AreEqual(
                1,
                JackpotGoblinRules.ResolveSectorMonsterLevel("Scene_DreamWorld", System.Array.Empty<int>(), fallbackHeroLevel: 0));
        }
    }
}
