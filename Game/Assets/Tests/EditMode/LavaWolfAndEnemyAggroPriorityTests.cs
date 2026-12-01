using NUnit.Framework;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class LavaWolfAndEnemyAggroPriorityTests
    {
        [Test]
        public void LavaWolfRules_RecognizesWolfAssets_HasRangedFireSpitAndActiveMagmaBarrageSkill()
        {
            Assert.IsTrue(KharDunLavaWolfRules.IsLavaWolfName("monster_besta_crosta"));
            Assert.IsTrue(KharDunLavaWolfRules.IsLavaWolfName("monster_besta_crosta(Clone)"));
            Assert.IsTrue(KharDunLavaWolfRules.IsLavaWolfName("magma_stalker"));
            Assert.IsFalse(KharDunLavaWolfRules.IsLavaWolfName("monster_devorador_crosta"));
            Assert.IsFalse(KharDunLavaWolfRules.IsLavaWolfName("khardun_scout_weak"));

            Assert.GreaterOrEqual(KharDunLavaWolfRules.FireSpitAttackRangeMeters, 10f, "Lobo de magma deve atacar à distância cuspindo fogo.");
            Assert.IsTrue(KharDunLavaWolfRules.ShouldCastMagmaBarrage(0f, 9f), "Habilidade Rajada de Magma deve ativar quando fora de cooldown e dentro do alcance.");
            Assert.IsFalse(KharDunLavaWolfRules.ShouldCastMagmaBarrage(3.5f, 9f), "Em cooldown não deve disparar habilidade.");
            Assert.IsFalse(KharDunLavaWolfRules.ShouldCastMagmaBarrage(0f, 20f), "Fora do alcance não deve disparar habilidade.");
        }

        [Test]
        public void LavaWolfAnimator_UnfreezesStaticMesh_AnimatesGallopAndFireSpit()
        {
            var wolfMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wolfMesh.name = "monster_besta_crosta";
            wolfMesh.isStatic = true;
            try
            {
                var anim = KharDunLavaWolfAnimator.Attach(wolfMesh.transform);
                Assert.IsNotNull(anim);
                Assert.IsFalse(wolfMesh.isStatic, "Animador deve remover static batching para o lobo se mover.");

                // Movimento de corrida gera bob/pitch não-nulos
                anim.transform.position = Vector3.zero;
                anim.Step(0.05f);
                anim.transform.position = new Vector3(0f, 0f, 0.28f);
                var runPose = anim.Step(0.05f);
                Assert.Greater(anim.CurrentSpeed, 0.5f);
                Assert.AreNotEqual(0f, runPose.BobY + runPose.PitchDeg);

                // Cuspe de fogo produz inclinação de windup + avanço de focinho
                anim.PlayFireSpit(isSpecialBarrage: true);
                var windup = anim.Step(0.20f);
                Assert.Less(windup.PitchDeg, -3f, "Windup do cuspe deve empinar a cabeça/tronco para trás.");
                var release = anim.Step(0.24f);
                Assert.Greater(release.ForwardOffset, 0.05f, "Disparo do cuspe deve projetar o focinho para frente.");

                Object.DestroyImmediate(anim.gameObject);
            }
            finally
            {
                if (wolfMesh != null) Object.DestroyImmediate(wolfMesh);
            }
        }

        [Test]
        public void EnemyAggroPriority_Priority1_WhoIsHittingAlwaysWins_OverCloserBystander()
        {
            // Aliado bateu no monstro de 8m de distância, enquanto o Herói está colado a 2m sem bater -> vira no Aliado!
            var target = EnemyAggroPriorityRules.SelectCombatTarget(
                lastAttacker: EnemyPriorityTargetKind.Partner,
                lastAttackerRemainingSeconds: 5.0f,
                heroAlive: true,
                heroDistance: 2.0f,
                partnerAlive: true,
                partnerDistance: 8.0f);
            Assert.AreEqual(EnemyPriorityTargetKind.Partner, target);

            // Herói bateu de longe (10m) enquanto Aliado está colado (1.5m) -> vira no Herói!
            target = EnemyAggroPriorityRules.SelectCombatTarget(
                lastAttacker: EnemyPriorityTargetKind.Hero,
                lastAttackerRemainingSeconds: 4.0f,
                heroAlive: true,
                heroDistance: 10.0f,
                partnerAlive: true,
                partnerDistance: 1.5f);
            Assert.AreEqual(EnemyPriorityTargetKind.Hero, target);
        }

        [Test]
        public void EnemyAggroPriority_Priority2_WhenNobodyHitOrAttackerDown_PicksClosestLivingHeroOrAlly()
        {
            // Ninguém bateu -> Aliado mais perto (2.5m vs 7m) -> foca no Aliado!
            var closest1 = EnemyAggroPriorityRules.SelectCombatTarget(
                EnemyPriorityTargetKind.None, 0f,
                heroAlive: true, heroDistance: 7.0f,
                partnerAlive: true, partnerDistance: 2.5f);
            Assert.AreEqual(EnemyPriorityTargetKind.Partner, closest1);

            // Ninguém bateu -> Herói mais perto (3m vs 9m) -> foca no Herói!
            var closest2 = EnemyAggroPriorityRules.SelectCombatTarget(
                EnemyPriorityTargetKind.None, 0f,
                heroAlive: true, heroDistance: 3.0f,
                partnerAlive: true, partnerDistance: 9.0f);
            Assert.AreEqual(EnemyPriorityTargetKind.Hero, closest2);

            // Quem bateu (Aliado) caiu -> volta imediatamente para o Herói vivo!
            var fallback = EnemyAggroPriorityRules.SelectCombatTarget(
                EnemyPriorityTargetKind.Partner, 4.0f,
                heroAlive: true, heroDistance: 9.0f,
                partnerAlive: false, partnerDistance: 1.0f);
            Assert.AreEqual(EnemyPriorityTargetKind.Hero, fallback);
        }
    }
}
