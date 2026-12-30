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

        [Test]
        public void LavaWolfFireballVfx_BuildsVolumetricCoreCoronaTrailParticlesAndGroundTelegraph()
        {
            Assert.IsNotNull(Resources.Load<Shader>(LavaWolfFireSpitProjectile.FireballShaderResource),
                "Shader URP VFX_LavaWolfFireball deve existir em Resources/Shaders/VFX/ para entrar no build.");
            Assert.IsNotNull(Resources.Load<Shader>(LavaWolfFireSpitProjectile.ParticleShaderResource),
                "Shader URP VFX_FireballParticleAndRibbon deve existir em Resources/Shaders/VFX/ para entrar no build.");

            LavaWolfFireSpitProjectile proj = null;
            LavaWolfMuzzleChargeVfx charge = null;
            try
            {
                proj = LavaWolfFireSpitProjectile.Spawn(
                    new Vector3(0f, 1f, 0f),
                    new Vector3(0f, 1f, 8f),
                    null,
                    16.5f,
                    onImpact: () => { },
                    isMagmaBarrage: true);

                Assert.IsNotNull(proj);
                Assert.IsNotNull(proj.transform.Find("FireballCore"), "Deve criar núcleo volumétrico FireballCore.");
                Assert.IsNotNull(proj.transform.Find("FireballCorona"), "Deve criar coroa de chamas aditiva FireballCorona.");
                Assert.IsNotNull(proj.GetComponent<TrailRenderer>(), "Deve possuir rastro cometa TrailRenderer.");
                Assert.IsNotNull(proj.transform.Find("PS_FlameTrail"), "Deve possuir partículas de línguas de fogo.");
                Assert.IsNotNull(proj.transform.Find("PS_EmberSparks"), "Deve possuir partículas de fagulhas esticadas.");
                Assert.IsNotNull(proj.transform.Find("PS_VolcanicSmoke"), "Deve possuir partículas de fumaça vulcânica.");
                Assert.IsNotNull(proj.transform.Find("FireballDynamicLight"), "Deve possuir luz dinâmica quente.");

                var tele = Object.FindFirstObjectByType<LavaWolfGroundTelegraph>();
                Assert.IsNotNull(tele, "Disparo do Lobo de Magma deve gerar o anel UI-UX de alerta no solo (LavaWolfGroundTelegraph).");
                Object.DestroyImmediate(tele.gameObject);

                charge = LavaWolfFireSpitProjectile.SpawnMuzzleCharge(null, () => Vector3.up, 0.34f, true);
                Assert.IsNotNull(charge);
                Assert.IsNotNull(charge.transform.Find("PS_ChargeSparks"), "Carga na boca deve gerar fagulhas convergentes.");
            }
            finally
            {
                if (proj != null) Object.DestroyImmediate(proj.gameObject);
                if (charge != null) Object.DestroyImmediate(charge.gameObject);
            }
        }

        [Test]
        public void EnemyAggroPriority_ExtraAllyThreeTargetOverloads_AndTwoTargetBackCompat()
        {
            Assert.AreEqual(0, (int)EnemyPriorityTargetKind.None);
            Assert.AreEqual(1, (int)EnemyPriorityTargetKind.Hero);
            Assert.AreEqual(2, (int)EnemyPriorityTargetKind.Partner);
            Assert.AreEqual(3, (int)EnemyPriorityTargetKind.ExtraAlly);

            // Priority 1: ExtraAlly as recent alive attacker wins even when Hero/Partner are closer
            Assert.AreEqual(EnemyPriorityTargetKind.ExtraAlly, EnemyAggroPriorityRules.SelectCombatTarget(
                EnemyPriorityTargetKind.ExtraAlly, 4.5f,
                heroAlive: true, heroDistance: 1.5f,
                partnerAlive: true, partnerDistance: 2.0f,
                extraAllyAlive: true, extraAllyDistance: 12.0f));

            // Priority 1 symmetry: Hero or Partner as recent alive attacker still beats closer ExtraAlly
            Assert.AreEqual(EnemyPriorityTargetKind.Partner, EnemyAggroPriorityRules.SelectCombatTarget(
                EnemyPriorityTargetKind.Partner, 3.0f,
                heroAlive: true, heroDistance: 9.0f,
                partnerAlive: true, partnerDistance: 10.0f,
                extraAllyAlive: true, extraAllyDistance: 1.0f));
            Assert.AreEqual(EnemyPriorityTargetKind.Hero, EnemyAggroPriorityRules.SelectCombatTarget(
                EnemyPriorityTargetKind.Hero, 3.0f,
                heroAlive: true, heroDistance: 11.0f,
                partnerAlive: true, partnerDistance: 2.5f,
                extraAllyAlive: true, extraAllyDistance: 1.2f));

            // Priority 2: closest living ExtraAlly wins when no active recent attacker
            Assert.AreEqual(EnemyPriorityTargetKind.ExtraAlly, EnemyAggroPriorityRules.SelectCombatTarget(
                EnemyPriorityTargetKind.None, 0f,
                heroAlive: true, heroDistance: 8.0f,
                partnerAlive: true, partnerDistance: 5.0f,
                extraAllyAlive: true, extraAllyDistance: 2.0f));
            Assert.AreEqual(EnemyPriorityTargetKind.ExtraAlly, EnemyAggroPriorityRules.SelectCombatTarget(
                EnemyPriorityTargetKind.ExtraAlly, 0f,
                heroAlive: true, heroDistance: 8.0f,
                partnerAlive: true, partnerDistance: 5.0f,
                extraAllyAlive: true, extraAllyDistance: 2.0f));

            // Fallback when ExtraAlly is downed or distant: falls back cleanly to Hero or Partner
            Assert.AreEqual(EnemyPriorityTargetKind.Hero, EnemyAggroPriorityRules.SelectCombatTarget(
                EnemyPriorityTargetKind.ExtraAlly, 5.0f,
                heroAlive: true, heroDistance: 3.0f,
                partnerAlive: true, partnerDistance: 6.0f,
                extraAllyAlive: false, extraAllyDistance: 0.5f));
            Assert.AreEqual(EnemyPriorityTargetKind.Partner, EnemyAggroPriorityRules.SelectCombatTarget(
                EnemyPriorityTargetKind.None, 0f,
                heroAlive: true, heroDistance: 7.5f,
                partnerAlive: true, partnerDistance: 2.5f,
                extraAllyAlive: true, extraAllyDistance: 24.0f));
            Assert.AreEqual(EnemyPriorityTargetKind.ExtraAlly, EnemyAggroPriorityRules.SelectCombatTarget(
                EnemyPriorityTargetKind.None, 0f,
                heroAlive: false, heroDistance: 1.0f,
                partnerAlive: false, partnerDistance: 1.0f,
                extraAllyAlive: true, extraAllyDistance: 15.0f));
            Assert.AreEqual(EnemyPriorityTargetKind.None, EnemyAggroPriorityRules.SelectCombatTarget(
                EnemyPriorityTargetKind.ExtraAlly, 5.0f,
                heroAlive: false, heroDistance: 1.0f,
                partnerAlive: false, partnerDistance: 1.0f,
                extraAllyAlive: false, extraAllyDistance: 1.0f));

            // 3-target SelectClosestLivingTarget overloads
            Assert.AreEqual(EnemyPriorityTargetKind.ExtraAlly, EnemyAggroPriorityRules.SelectClosestLivingTarget(
                heroAlive: true, heroDistance: 6.0f,
                partnerAlive: true, partnerDistance: 4.0f,
                extraAllyAlive: true, extraAllyDistance: 1.8f));
            Assert.AreEqual(EnemyPriorityTargetKind.Partner, EnemyAggroPriorityRules.SelectClosestLivingTarget(
                heroAlive: true, heroDistance: 6.0f,
                partnerAlive: true, partnerDistance: 3.2f,
                extraAllyAlive: false, extraAllyDistance: 0.4f));
            Assert.AreEqual(EnemyPriorityTargetKind.Hero, EnemyAggroPriorityRules.SelectClosestLivingTarget(
                heroAlive: true, heroDistance: 2.2f,
                partnerAlive: true, partnerDistance: 5.0f,
                extraAllyAlive: true, extraAllyDistance: 22.0f));
            Assert.AreEqual(EnemyPriorityTargetKind.ExtraAlly, EnemyAggroPriorityRules.SelectClosestLivingTarget(
                heroAlive: false, heroDistance: 1.0f,
                partnerAlive: false, partnerDistance: 1.0f,
                extraAllyAlive: true, extraAllyDistance: 9.0f));
            Assert.AreEqual(EnemyPriorityTargetKind.None, EnemyAggroPriorityRules.SelectClosestLivingTarget(
                heroAlive: false, heroDistance: 1.0f,
                partnerAlive: false, partnerDistance: 1.0f,
                extraAllyAlive: false, extraAllyDistance: 1.0f));

            // Backwards-compatibility of legacy 2-target overloads
            Assert.AreEqual(EnemyPriorityTargetKind.Partner, EnemyAggroPriorityRules.SelectCombatTarget(
                EnemyPriorityTargetKind.Partner, 3.0f,
                heroAlive: true, heroDistance: 1.5f,
                partnerAlive: true, partnerDistance: 8.0f));
            Assert.AreEqual(EnemyPriorityTargetKind.Hero, EnemyAggroPriorityRules.SelectCombatTarget(
                EnemyPriorityTargetKind.Hero, 3.0f,
                heroAlive: true, heroDistance: 8.0f,
                partnerAlive: true, partnerDistance: 1.5f));
            Assert.AreEqual(EnemyPriorityTargetKind.Partner, EnemyAggroPriorityRules.SelectCombatTarget(
                EnemyPriorityTargetKind.ExtraAlly, 3.0f,
                heroAlive: true, heroDistance: 7.0f,
                partnerAlive: true, partnerDistance: 2.0f));
            Assert.AreEqual(EnemyPriorityTargetKind.Hero, EnemyAggroPriorityRules.SelectClosestLivingTarget(
                heroAlive: true, heroDistance: 3.0f,
                partnerAlive: true, partnerDistance: 8.0f));
            Assert.AreEqual(EnemyPriorityTargetKind.Partner, EnemyAggroPriorityRules.SelectClosestLivingTarget(
                heroAlive: true, heroDistance: 8.0f,
                partnerAlive: true, partnerDistance: 3.0f));
            Assert.AreEqual(EnemyPriorityTargetKind.None, EnemyAggroPriorityRules.SelectClosestLivingTarget(
                heroAlive: false, heroDistance: 1.0f,
                partnerAlive: false, partnerDistance: 1.0f));
        }

        [Test]
        public void EnemyRespawnRules_ClearanceForRadius_ScalesWithLargeBodyRadius()
        {
            float smallClearance = EnemyRespawnRules.ClearanceForRadius(0.45f);
            float generalClearance = EnemyRespawnRules.ClearanceForRadius(1.10f);
            float alphaClearance = EnemyRespawnRules.ClearanceForRadius(1.45f);

            Assert.Greater(alphaClearance, smallClearance);
            Assert.Greater(generalClearance, smallClearance);
            Assert.Greater(alphaClearance, generalClearance);

            Assert.AreEqual(EnemyRespawnRules.SpawnClearanceMeters, smallClearance, 1e-5f);
            Assert.AreEqual(1.45f, generalClearance, 1e-5f);
            Assert.AreEqual(1.80f, alphaClearance, 1e-5f);
            Assert.AreEqual(EnemyRespawnRules.SpawnClearanceMeters, EnemyRespawnRules.ClearanceForRadius(float.NaN), 1e-5f);
            Assert.AreEqual(EnemyRespawnRules.SpawnClearanceMeters, EnemyRespawnRules.ClearanceForRadius(-1.5f), 1e-5f);
        }
    }
}
