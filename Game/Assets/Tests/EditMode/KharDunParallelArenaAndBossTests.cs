using System;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class KharDunParallelArenaAndBossTests
    {
        [Test]
        public void ParallelCombatDimension_HasExactlyThreeArenas_CenarioBHasZeroMonsters_AndAllFbxExistOnDisk()
        {
            // Exatamente 3 arenas para a 1ª fase: Cenário A (Mapa Inicial), Cenário C (Mapa do Boss) e Arena do BOSS (60x60m)
            Assert.AreEqual(3, ParallelCombatDimensionSystem.Phase1Arenas.Length);

            var descA = ParallelCombatDimensionSystem.GetDescriptor(ParallelCombatArenaKind.KharDun_CenarioA);
            var descC = ParallelCombatDimensionSystem.GetDescriptor(ParallelCombatArenaKind.KharDun_CenarioC);
            var descBoss = ParallelCombatDimensionSystem.GetDescriptor(ParallelCombatArenaKind.KharDun_Boss);

            Assert.AreEqual(38.0f, descA.SizeMeters, 0.01f);
            Assert.AreEqual(42.0f, descC.SizeMeters, 0.01f);
            Assert.AreEqual(60.0f, descBoss.SizeMeters, 0.01f, "Arena do BOSS deve ser grande (60x60m) para correr do especial!");

            // Cenário B (Mapa das Torres) NÃO tem bixos e NÃO abre arena de combate!
            bool resolvedB = ParallelCombatDimensionSystem.TryResolveArenaKindForExplorationScene(
                "Scene_KharDun_CenarioB", isBossEncounter: false, out _);
            Assert.IsFalse(resolvedB, "Cenário B (Mapa das Torres) não tem monstros!");

            Assert.IsTrue(ParallelCombatDimensionSystem.TryResolveArenaKindForExplorationScene("Scene_KharDun_CenarioA", false, out var kindA));
            Assert.AreEqual(ParallelCombatArenaKind.KharDun_CenarioA, kindA);
            Assert.IsTrue(ParallelCombatDimensionSystem.TryResolveArenaKindForExplorationScene("Scene_KharDun_CenarioC", false, out var kindC));
            Assert.AreEqual(ParallelCombatArenaKind.KharDun_CenarioC, kindC);
            Assert.IsTrue(ParallelCombatDimensionSystem.TryResolveArenaKindForExplorationScene("Scene_KharDun_CenarioC", true, out var kindBoss));
            Assert.AreEqual(ParallelCombatArenaKind.KharDun_Boss, kindBoss);

            // Valida todos os 3 FBX de arenas + FBX animado do Caranguejo Cósmico no disco
            string modelsRoot = Path.Combine(Application.dataPath, "Resources", "Models", "KharDun");
            Assert.IsTrue(File.Exists(Path.Combine(modelsRoot, "Arenas", "arena_khardun_cenarioA.fbx")));
            Assert.IsTrue(File.Exists(Path.Combine(modelsRoot, "Arenas", "arena_khardun_cenarioC.fbx")));
            Assert.IsTrue(File.Exists(Path.Combine(modelsRoot, "Arenas", "arena_khardun_boss.fbx")));
            Assert.IsTrue(File.Exists(Path.Combine(modelsRoot, "boss_colosso_caranguejo_cosmico.fbx")));

            // Valida vídeo pós-boss sem som instalado em StreamingAssets/Videos/khardun_cenarioC_ending.mp4
            string videoPath = Path.Combine(Application.streamingAssetsPath, "Videos", "khardun_cenarioC_ending.mp4");
            Assert.IsTrue(File.Exists(videoPath), "Vídeo pós-boss sem som precisa existir em StreamingAssets/Videos/khardun_cenarioC_ending.mp4!");
            Assert.IsTrue(PlanetDiscover.Presentation.CutsceneVideoOverlayController.MuteVideoKeepGameBgm,
                "CutsceneVideoOverlayController deve manter áudio do vídeo mudo preservando o som de fundo do game!");
        }

        [Test]
        public void ParallelArenas_HeightAdvantageAndFiveHeroPartySpawns_WorkCleanly()
        {
            // Verifica relevos esculpidos no Blender gerando vantagem real de dano por altura!
            float flatCenterY = ParallelCombatDimensionSystem.SampleArenaElevationMeters(ParallelCombatArenaKind.KharDun_Boss, 0f, 0f);
            float highTerraceY = ParallelCombatDimensionSystem.SampleArenaElevationMeters(ParallelCombatArenaKind.KharDun_Boss, 18.5f, 14.0f);
            Assert.AreEqual(0f, flatCenterY, 0.01f, "Centro da Arena do Boss (60x60m) deve ser livre e plano para correr!");
            Assert.GreaterOrEqual(highTerraceY, 2.0f, "Terraço NE da Arena do Boss deve ter altura >= +2.0m!");

            float multFromHigh = ParallelCombatDimensionSystem.ComputeHeightAdvantageMultiplier(highTerraceY, flatCenterY);
            float multFromLow = ParallelCombatDimensionSystem.ComputeHeightAdvantageMultiplier(flatCenterY, highTerraceY);
            Assert.GreaterOrEqual(multFromHigh, 1.25f, "Atacar de cima (+2.0m) deve conceder bônus expressivo de dano!");
            Assert.LessOrEqual(multFromLow, 0.85f, "Atacar de baixo (-2.0m) deve aplicar penalidade tática!");

            // Verifica formação espaçada para PT de 5 Heróis em todas as 3 arenas (sem sobreposição)
            foreach (ParallelCombatArenaKind kind in Enum.GetValues(typeof(ParallelCombatArenaKind)))
            {
                var party5 = ParallelCombatDimensionSystem.GetPartySpawnPositions(kind, 5);
                Assert.AreEqual(5, party5.Count);
                for (int i = 0; i < party5.Count; i++)
                for (int j = i + 1; j < party5.Count; j++)
                {
                    float dx = party5[i].X - party5[j].X;
                    float dz = party5[i].Z - party5[j].Z;
                    float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                    Assert.GreaterOrEqual(dist, 2.5f, $"Heróis {i} e {j} na arena {kind} muito próximos ({dist:0.00}m)!");
                }
            }
        }

        [Test]
        public void ParallelCombatSession_PreservesExplorationPosition_AndFlagsPostBossDilemma()
        {
            var session = new GameSession();
            var desc = session.ParallelCombat.BeginParallelEncounter(new ParallelArenaReturnSnapshot
            {
                ReturnSceneName = "Scene_KharDun_CenarioC",
                ReturnHeroX = 14.2f,
                ReturnHeroY = 0.9f,
                ReturnHeroZ = 38.4f,
                ReturnHeroYawDegrees = 90f,
                EncounterSocketId = "Socket_Boss_ColossoSubterraneo",
                EnemySpeciesId = CrabBossCombatBrain.BossSpeciesId,
                EnemyDisplayName = CrabBossCombatBrain.BossDisplayName,
                EnemyLevel = 6,
                EnemyCount = 1,
                EnemyRank = MonsterCombatRank.UniqueBoss,
                ArenaKind = ParallelCombatArenaKind.KharDun_Boss,
                IsFinalPhase1Boss = true
            });

            Assert.AreEqual(ParallelCombatDimensionSystem.SceneArenaBoss, desc.SceneName);
            Assert.IsTrue(session.ParallelCombat.IsInParallelCombat);

            session.ParallelCombat.CompleteParallelBattle(playerWon: true);
            Assert.IsFalse(session.ParallelCombat.IsInParallelCombat);
            Assert.IsTrue(session.ParallelCombat.HasPendingExplorationReturn);

            var ret = session.ParallelCombat.ConsumePendingExplorationReturn();
            Assert.IsNotNull(ret);
            Assert.AreEqual("Scene_KharDun_CenarioC", ret.ReturnSceneName);
            Assert.AreEqual(14.2f, ret.ReturnHeroX, 0.01f);
            Assert.AreEqual(38.4f, ret.ReturnHeroZ, 0.01f);
            Assert.IsTrue(session.ParallelCombat.ConsumePendingPostBossDilemma(),
                "Vencer o Boss na Arena Paralela deve acionar o Dilema 7s ao retornar ao Cenário C!");
        }

        [Test]
        public void CosmicCrabBoss_AllMoves_PincerStun_HitReact_Death_AndTwoSecondLightOrbSpecial()
        {
            // 1) Todos os 10 clipes mapeados sem nomes vazios
            foreach (CrabBossMoveKind move in Enum.GetValues(typeof(CrabBossMoveKind)))
            {
                string clip = CrabBossCombatBrain.GetAnimationClipName(move);
                Assert.IsFalse(string.IsNullOrEmpty(clip), $"Movimento {move} sem clipe mapeado!");
            }

            var brain = new CrabBossCombatBrain(bossLevel: 6, startX: 0f, startZ: 10.5f);
            Assert.Greater(brain.MaxHp, 200);

            // 2) Ataque 2 aplica STUN garantido!
            var atk1 = brain.ResolveMeleeMoveImpact(CrabBossMoveKind.Attack1_ClawSmash, 3.0f, 0f, 0f, targetDef: 14, targetLevel: 5);
            var atk2Stun = brain.ResolveMeleeMoveImpact(CrabBossMoveKind.Attack2_PincerStun, 3.0f, 0f, 0f, targetDef: 14, targetLevel: 5);
            Assert.Greater(atk1.DamageDealt, 0);
            Assert.AreEqual(StatusEffectType.None, atk1.AppliedStatus);
            Assert.AreEqual(StatusEffectType.Stun, atk2Stun.AppliedStatus, "1 dos 3 ataques do Boss DEVE aplicar STUN!");
            Assert.GreaterOrEqual(atk2Stun.StunDurationSeconds, 2.0f);

            // 3) Especial BOLÃO DE LUZ (Swim Run): lança esfera, Boss some pra trás, espera 2.0s exatos, volta causando DANO MASSIVO!
            brain.TriggerSpecialLightOrb(targetX: 2.0f, targetZ: -6.0f);
            Assert.AreEqual(CrabBossMoveKind.Special_SwimRun_LightOrb, brain.CurrentMove);
            Assert.IsTrue(brain.IsVanishedInSpecial, "Boss deve sumir lá pra trás durante o Especial!");
            Assert.IsTrue(brain.ActiveLightOrb.IsActive);
            Assert.AreEqual(2.0f, brain.ActiveLightOrb.RemainingDelaySeconds, 0.001f);
            Assert.AreEqual(0, brain.TakeDamage(50), "Enquanto desaparecido no Especial, o Boss não pode receber dano!");

            // Com 1.9s ainda NÃO detonou — jogador tem tempo para correr!
            brain.Tick(1.9f, targetX: 2.0f, targetZ: -6.0f, targetY: 0f, targetDef: 14, targetLevel: 5, out var beforeTwoSec);
            Assert.IsNull(beforeTwoSec, "Antes dos 2,0s o Bolão de Luz ainda NÃO deve causar dano!");
            Assert.IsTrue(brain.ActiveLightOrb.IsActive);

            // Cenário A: Jogador FICA na área do balão aos 2.0s -> leva DANO MASSIVO!
            brain.Tick(0.15f, targetX: 2.0f, targetZ: -6.0f, targetY: 0f, targetDef: 14, targetLevel: 5, out var massiveHit);
            Assert.IsNotNull(massiveHit);
            Assert.IsTrue(massiveHit.IsMassiveSpecialHit);
            Assert.IsFalse(massiveHit.WasDodgedOutOfArea);
            Assert.IsFalse(brain.IsVanishedInSpecial, "Boss deve retornar à arena ao detonar!");
            Assert.GreaterOrEqual(massiveHit.DamageDealt, atk1.DamageDealt * 2,
                $"Especial do Bolão de Luz deve bater MUITO (foi {massiveHit.DamageDealt} vs atk1={atk1.DamageDealt})!");

            // Cenário B: Jogador CORRE para fora do raio (7.5m) antes dos 2.0s -> DANO ZERO (esquiva perfeita)!
            var brain2 = new CrabBossCombatBrain(bossLevel: 6, startX: 0f, startZ: 10.5f);
            brain2.TriggerSpecialLightOrb(targetX: 0f, targetZ: 0f);
            brain2.Tick(1.5f, targetX: 12.0f, targetZ: 0f, targetY: 0f, targetDef: 14, targetLevel: 5, out _);
            brain2.Tick(0.6f, targetX: 14.0f, targetZ: 0f, targetY: 0f, targetDef: 14, targetLevel: 5, out var dodged);
            Assert.IsNotNull(dodged);
            Assert.IsTrue(dodged.WasDodgedOutOfArea, "Correr para fora do raio de 7.5m antes de 2s deve evitar 100% do dano!");
            Assert.AreEqual(0, dodged.DamageDealt);

            // 4) HitReact ao tomar golpe forte & Death ao zerar HP!
            var brain3 = new CrabBossCombatBrain(bossLevel: 6);
            brain3.TakeDamage(brain3.MaxHp / 10);
            Assert.AreEqual(CrabBossMoveKind.HitReact, brain3.CurrentMove, "Golpe forte deve disparar animação HitReact!");
            brain3.TakeDamage(brain3.MaxHp * 2);
            Assert.IsTrue(brain3.IsDead);
            Assert.AreEqual(CrabBossMoveKind.Death, brain3.CurrentMove, "Ao zerar HP, Boss deve entrar em Death!");
        }
    }
}
