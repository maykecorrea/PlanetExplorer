using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Combate em tempo real no mapa (Opção A, 27/11/2026): navegação só de dados (1 = anda, 0 = bloqueado),
    /// sem pulo de penhasco, rampas de 1 degrau, regras FFT de altura e curva de balanceamento documentada.
    /// </summary>
    public class WorldNavigationAndTerrainRulesTests
    {
        // Grid 5×3: coluna x=2 é um "penhasco" (degrau 3) exceto a linha y=2, que é uma rampa 0→1→2.
        private static WalkGridNavGraph BuildCliffAndRamp()
        {
            int[,] elev =
            {
                // [x, y]
                { 0, 0, 0 },
                { 0, 0, 0 },
                { 3, 3, 1 },
                { 3, 3, 2 },
                { 3, 3, 2 },
            };
            return new WalkGridNavGraph(5, 3, 1.6f, 0.45f, (x, y) => true, (x, y) => elev[x, y]);
        }

        [Test]
        public void NavGraph_BlocksCliffDrop_AllowsRampOfOneStep()
        {
            var g = BuildCliffAndRamp();
            Assert.IsFalse(g.CanStep(1, 0, 2, 0), "Degrau de 3 = penhasco: não pode subir nem descer direto.");
            Assert.IsFalse(g.CanStep(2, 0, 1, 0), "Ninguém pula do penhasco (sem dano de queda inventado).");
            Assert.IsTrue(g.CanStep(1, 2, 2, 2), "Rampa de 1 degrau é andável.");
            Assert.IsTrue(g.CanStep(2, 2, 3, 2));

            var path = new List<NavPoint>();
            Assert.IsTrue(g.FindPath(0, 0, 4, 0, path), "A IA deve achar o caminho subindo pela rampa.");
            bool usedRamp = false;
            for (int i = 0; i < path.Count; i++) if (path[i].GridY == 2) usedRamp = true;
            Assert.IsTrue(usedRamp, "O caminho tem que passar pela rampa (linha y=2).");
            for (int i = 1; i < path.Count; i++)
                Assert.IsTrue(g.HasClearSegment(path[i - 1].GridX, path[i - 1].GridY, path[i].GridX, path[i].GridY));
        }

        [Test]
        public void NavGraph_ZeroCellsBlock_AndDiagonalsDoNotCutCorners()
        {
            // 3×3 com o centro e (1,0) bloqueados
            bool[,] walk = { { true, true, true }, { false, false, true }, { true, true, true } };
            var g = new WalkGridNavGraph(3, 3, 1.6f, 0.45f, (x, y) => walk[x, y], (x, y) => 0);
            Assert.IsFalse(g.CanStep(0, 0, 1, 1), "Célula 0 nunca é andável.");
            Assert.IsFalse(g.CanStep(0, 1, 1, 0), "Diagonal não corta quina de célula bloqueada.");
            var path = new List<NavPoint>();
            Assert.IsTrue(g.FindPath(0, 0, 2, 0, path));
            foreach (var p in path) Assert.IsTrue(walk[p.GridX, p.GridY]);
        }

        [Test]
        public void NavGraph_CenarioC_SpawnReachesBossChamber_WithoutCliffJumps()
        {
            var c = KharDunCenarioCGridData.Build();
            var g = new WalkGridNavGraph(KharDunCenarioCGridData.Width, KharDunCenarioCGridData.Height,
                KharDunCenarioCGridData.TileSizeMeters, KharDunCenarioCGridData.HeightStepMeters,
                (x, y) => c.Walkable[x, y], (x, y) => c.ElevationSteps[x, y],
                KharDunCenarioCGridData.WorldOriginX, KharDunCenarioCGridData.WorldOriginZ);
            var spawn = c.Sockets.Find(s => s.Name == "Socket_PlayerSpawn_CenarioC");
            var boss = c.Sockets.Find(s => s.Name == "Socket_Boss_ColossoSubterraneo");
            Assert.IsNotNull(spawn);
            Assert.IsNotNull(boss);
            Assert.IsTrue(g.FindNearestWalkable(spawn.GridX, spawn.GridY, 3, out int sx, out int sy));
            Assert.IsTrue(g.FindNearestWalkable(boss.GridX, boss.GridY, 3, out int bx, out int by));
            var path = new List<NavPoint>();
            Assert.IsTrue(g.FindPath(sx, sy, bx, by, path, 20000), "Do spawn até a câmara do Colosso deve existir rota andável.");
        }

        [Test]
        public void HeightAdvantage_SameNumbersAsTheOldArena()
        {
            Assert.AreEqual(1.0f, TacticalTerrainRules.ComputeHeightAdvantageMultiplier(0.2f, 0f), 1e-4);
            Assert.AreEqual(1.30f, TacticalTerrainRules.ComputeHeightAdvantageMultiplier(1.8f, 0f), 1e-4);
            Assert.AreEqual(0.80f, TacticalTerrainRules.ComputeHeightAdvantageMultiplier(0f, 1.8f), 1e-4);
        }

        [Test]
        public void BalanceCurve_Level1Hero_Has32Hp_AndHits2To3OnLevel1Enemy()
        {
            var hero = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(1);
            var enemy = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(1);
            Assert.AreEqual(32, hero.BaseMaxHp);
            int dmg = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(1, 1, hero.BaseAtk, enemy.BaseDef);
            Assert.That(dmg, Is.InRange(2, 3));
        }

        [Test]
        public void CrabBoss_OnMap_RespectsInjectedWalkableAndElevation()
        {
            var brain = new CrabBossCombatBrain(bossLevel: 6, startX: 10f, startZ: 10f)
            {
                ElevationSampler = (x, z) => 0.9f,
                CanMoveCheck = (fx, fz, tx, tz) => tx <= 12f, // parede andável termina em x = 12
                BoundsHalfExtent = 20f
            };
            Assert.AreEqual(0.9f, brain.SampleElevation(brain.PosX, brain.PosZ), 1e-4);
            for (int i = 0; i < 60; i++)
                brain.Tick(0.1f, targetX: 30f, targetZ: 10f, targetY: 0.9f, targetDef: 10, targetLevel: 5, out _);
            Assert.LessOrEqual(brain.PosX, 12.0001f, "O Boss nunca sai da área andável do mapa.");
        }

        [Test]
        public void CosmicCrabBoss_AllMoves_PincerStun_HitReact_Death_AndTwoSecondLightOrbSpecial_OnMap()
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
