using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class CombatSystemOverhaulTests
    {
        [SetUp]
        public void SetUp()
        {
            CombatLogicSettings.Active.ResetToDefaults();
        }

        [TearDown]
        public void TearDown()
        {
            CombatLogicSettings.Active.ResetToDefaults();
        }

        [Test]
        public void CombatLogicSettings_Defaults_EnableClickAutoAttackAndAutoNextTarget()
        {
            var cfg = CombatLogicSettings.Active;
            Assert.IsTrue(cfg.ClickEnemyAutoApproachAndAttack);
            Assert.IsTrue(cfg.AutoTargetNextEnemyOnKill);
            Assert.IsTrue(cfg.WasdCancelsAutoApproach);
            Assert.IsFalse(cfg.AllowMonsterInstantTeleport);
            Assert.IsTrue(cfg.ForceMonstersAlwaysVisible);
            Assert.LessOrEqual(cfg.MeleeAttackRangeLogical, 1.85f);
            Assert.GreaterOrEqual(cfg.CombatMaxMovePoints, 40f);
        }

        [Test]
        public void ClickEnemy_AutoApproachesWithinRealMeleeRange_AndExecutesNormalHitAutomatically()
        {
            var session = new GameSession(777);
            var start = session.StartFreeRoamArenaEncounter(3, isBossEncounter: false);
            Assert.IsTrue(start.Ok);

            var arena = session.ArenaCombat;
            var leader = arena.Get(session.ArenaLeaderUnitId);
            var target = arena.Get(session.ArenaSelectedTargetId);
            Assert.IsNotNull(leader);
            Assert.IsNotNull(target);

            // Coloca o alvo longe (9m lógicos) e simula clique no monstro!
            target.PositionX = leader.PositionX;
            target.PositionZ = leader.PositionZ + 9.0f;
            int initialHp = target.CurrentHp;

            var engRes = session.EngageArenaTarget(target.UnitId);
            Assert.IsTrue(engRes.Ok);
            Assert.IsTrue(leader.AutoApproachEngagedTarget);

            // Avança 3.2 segundos em passos de 0.05s: o herói deve correr sozinho até o monstro e acertar normal hit!
            for (int i = 0; i < 64; i++)
                session.Tick(0.05f);

            float finalDist = RealTimeTacticalCombatEngine.Distance2D(leader, target);
            Assert.LessOrEqual(finalDist, CombatLogicSettings.Active.MeleeAttackRangeLogical + 0.65f,
                $"Herói deveria ter corrido até o alcance melee real, mas parou a {finalDist:0.2}m.");
            Assert.Less(target.CurrentHp, initialHp, "Herói deveria ter desferido ataques normais automaticamente ao chegar no monstro!");
            Assert.Greater(leader.MovePoints, 10f, "Herói não pode travar por falta de MovePoints durante perseguição!");
        }

        [Test]
        public void KillingSelectedEnemy_AutomaticallyTargetsNextAliveEnemy_WhenEnabledInCombatLogic()
        {
            CombatLogicSettings.Active.AutoTargetNextEnemyOnKill = true;
            CombatLogicSettings.Active.ClickEnemyAutoApproachAndAttack = true;

            var session = new GameSession(888);
            session.StartFreeRoamArenaEncounter(3, isBossEncounter: false);
            var arena = session.ArenaCombat;
            var leader = arena.Get(session.ArenaLeaderUnitId);
            var enemies = arena.Combatants.FindAll(c => !c.IsPlayerTeam && c.IsAlive);
            Assert.GreaterOrEqual(enemies.Count, 2);

            var first = enemies[0];
            var second = enemies[1];
            first.PositionX = leader.PositionX;
            first.PositionZ = leader.PositionZ + 1.2f;
            first.CurrentHp = 1; // Morre no primeiro golpe!
            second.PositionX = leader.PositionX + 4.5f;
            second.PositionZ = leader.PositionZ + 1.2f;

            session.EngageArenaTarget(first.UnitId);
            float secondStartDist = RealTimeTacticalCombatEngine.Distance2D(leader, second);

            // Roda ticks suficientes para matar o 1º e já correr em direção ao 2º!
            for (int i = 0; i < 40; i++)
                session.Tick(0.05f);

            Assert.IsFalse(first.IsAlive, "Primeiro inimigo deveria estar morto.");
            Assert.AreEqual(second.UnitId, session.ArenaSelectedTargetId,
                "Com AutoTargetNextEnemyOnKill = true, o sistema deve travar automaticamente o próximo inimigo vivo!");
            Assert.IsTrue(leader.IsEngaged && leader.AutoApproachEngagedTarget);
            float secondEndDist = RealTimeTacticalCombatEngine.Distance2D(leader, second);
            Assert.Less(secondEndDist, secondStartDist, "Herói já deveria estar correndo em direção ao 2º monstro!");
        }

        [Test]
        public void ManualWasdInput_CancelsAutoApproach_WhenConfigured()
        {
            CombatLogicSettings.Active.WasdCancelsAutoApproach = true;
            var session = new GameSession(999);
            session.StartFreeRoamArenaEncounter(2, isBossEncounter: false);
            var leader = session.ArenaCombat.Get(session.ArenaLeaderUnitId);

            session.EngageArenaTarget(session.ArenaSelectedTargetId);
            Assert.IsTrue(leader.AutoApproachEngagedTarget);

            session.MoveArenaLeader(1f, 0f, 0.05f);
            Assert.IsFalse(leader.AutoApproachEngagedTarget, "WASD manual deve cancelar perseguição automática para permitir esquiva livre.");
        }

        [Test]
        public void MonsterBlinkSkill_UsesVisibleSmoothDash_InsteadOfInstantDisappearingTeleport()
        {
            CombatLogicSettings.Active.AllowMonsterInstantTeleport = false;
            var session = new GameSession(1010);
            session.StartFreeRoamArenaEncounter(3, isBossEncounter: false);
            var arena = session.ArenaCombat;
            var eye = arena.Combatants.Find(c => !c.IsPlayerTeam && c.MonsterProfileId == "monster_abyssal_eye");
            Assert.IsNotNull(eye);

            float startX = eye.PositionX;
            float startZ = eye.PositionZ;
            eye.Tp = 2000;
            bool castOk = arena.TryExecuteMonsterSkillNow(eye.UnitId, "ms_eye_void_blink");
            Assert.IsTrue(castOk);

            // Não deve teleportar instantaneamente no mesmo frame!
            float instantJump = (float)Math.Sqrt((eye.PositionX - startX) * (eye.PositionX - startX) + (eye.PositionZ - startZ) * (eye.PositionZ - startZ));
            Assert.Less(instantJump, 0.05f, "Monstro NÃO pode teleportar instantaneamente quando AllowMonsterInstantTeleport = false.");
            Assert.IsTrue(eye.IsVisibleDashing, "Monstro deve iniciar Dash/Glide visível.");

            // Avança 0.7s e confirma deslocamento suave e limitado (sem sumir da câmera)
            for (int i = 0; i < 14; i++)
                arena.Tick(0.05f);

            float totalMoved = (float)Math.Sqrt((eye.PositionX - startX) * (eye.PositionX - startX) + (eye.PositionZ - startZ) * (eye.PositionZ - startZ));
            Assert.Greater(totalMoved, 0.25f);
            Assert.LessOrEqual(totalMoved, 6.0f);
            Assert.IsFalse(eye.IsVisibleDashing);
        }

        [Test]
        public void ArenaVictory_PlaysVictoryBeat_AndDispatchesRewardsBeforeReturning()
        {
            CombatLogicSettings.Active.VictoryBeatSeconds = 0.5f;
            CombatLogicSettings.Active.ShowVictoryLootModal = true;

            var session = new GameSession(1111);
            session.StartFreeRoamArenaEncounter(2, isBossEncounter: false);

            BattleEndRewards receivedRewards = null;
            session.OnArenaVictoryReady += (r, _) => receivedRewards = r;

            // Derruba todos os inimigos
            foreach (var foe in session.ArenaCombat.Combatants)
            {
                if (!foe.IsPlayerTeam)
                {
                    foe.CurrentHp = 0;
                    foe.IsDowned = true;
                }
            }

            session.Tick(0.05f);
            Assert.IsTrue(session.IsArenaVictoryBeatActive, "Deve entrar no VictoryBeat antes de fechar a arena!");
            Assert.AreEqual(GameModeState.FreeRoamArenaCombat, session.CurrentMode, "Arena permanece aberta durante o VictoryBeat para tocar animação de morte!");

            // Conclui o VictoryBeat
            for (int i = 0; i < 15; i++)
                session.Tick(0.05f);

            Assert.IsNotNull(receivedRewards, "Evento OnArenaVictoryReady deve disparar com BattleEndRewards preenchido!");
            Assert.Greater(receivedRewards.GoldEarned, 0);
            Assert.Greater(receivedRewards.CrystalDustEarned, 0);

            session.ConfirmArenaVictoryAndReturn();
            Assert.AreEqual(GameModeState.FarmAndExplore, session.CurrentMode);
            Assert.IsNull(session.ArenaCombat);
        }

        [Test]
        public void MonsterAnimationController_EnforceAlwaysVisible_PreventsFrustumDisappearing()
        {
            var go = new GameObject("TestMonsterRoot");
            try
            {
                var smr = go.AddComponent<SkinnedMeshRenderer>();
                smr.updateWhenOffscreen = false;
                var anim = go.AddComponent<Animation>();
                anim.cullingType = AnimationCullingType.BasedOnRenderers;

                var ctrl = go.AddComponent<MonsterAnimationController>();
                ctrl.Initialize();

                Assert.IsTrue(smr.updateWhenOffscreen, "SkinnedMeshRenderer deve ter updateWhenOffscreen = true para nunca sumir!");
                Assert.AreEqual(AnimationCullingType.AlwaysAnimate, anim.cullingType, "Animation deve usar AlwaysAnimate!");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
