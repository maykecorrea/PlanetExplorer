using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// fix/monster-attack-speed (Mayke, build 7944c20: "os bichos tão muito lentos, batendo em slow; dano 1, porém
    /// muito mais rápido"): dano dos comuns = 1, golpe seco estilo Diablo (intervalo 0,8–1,1 s, antecipação
    /// 0,25–0,35 s, clip nunca abaixo de 1,0x) e golpe recebido sem hit-stop global.
    /// </summary>
    public class MonsterAttackSpeedTests
    {
        private const string DownwardClip = "Standing Melee Attack Downward";

        private static AnimationClip MakeClip(float length)
        {
            var clip = new AnimationClip { name = DownwardClip };
            clip.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, length, 1f));
            return clip;
        }

        [Test]
        public void RegularMonsterHit_IsAlwaysExactlyOne()
        {
            foreach (int formula in new[] { 0, 1, 2, 3, 7, 16, 40, 999 })
                Assert.AreEqual(1, MonsterAttackRules.ResolveHitDamage(MonsterCombatRank.Soldier, formula), $"fórmula {formula}");
            Assert.AreEqual(1, MonsterAttackRules.RegularMonsterHitDamage);

            // Batedor Fraco Nv.2 contra herói Nv.1 (o caso do print): a fórmula daria mais que 1, o jogo aplica 1
            var hero = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(1);
            var scout = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(2, false, "Batedor Fraco da Horda");
            int formulaDmg = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(2, 1, scout.BaseAtk, hero.BaseDef, false, 1.25f);
            Assert.GreaterOrEqual(formulaDmg, 1);
            Assert.AreEqual(1, MonsterAttackRules.ResolveHitDamage(MonsterCombatRank.Soldier, formulaDmg));
        }

        [Test]
        public void General_KeepsOldDps_AndBossDamageIsUntouched()
        {
            float ratio = MonsterAttackRules.GeneralDamageCadenceSeconds / MonsterAttackRules.LegacyCycleSeconds;
            foreach (int formula in new[] { 1, 4, 10, 25 })
            {
                int g = MonsterAttackRules.ResolveHitDamage(MonsterCombatRank.General, formula);
                Assert.GreaterOrEqual(g, 1);
                Assert.LessOrEqual(g, formula, "General com cadência maior não pode bater mais forte por golpe");
                float oldDps = formula / MonsterAttackRules.LegacyCycleSeconds;
                float newDps = g / MonsterAttackRules.GeneralDamageCadenceSeconds; // dano por golpe na cadência pré-t679u (o +50% de speed soma DPS)
                if (formula >= 4) Assert.AreEqual(oldDps, newDps, oldDps * 0.25f, $"DPS do General preservado (fórmula {formula})");
                Assert.AreEqual(Mathf.Max(1, Mathf.RoundToInt(formula * ratio)), g);
            }
            Assert.AreEqual(37, MonsterAttackRules.ResolveHitDamage(MonsterCombatRank.UniqueBoss, 37), "Boss: dano da fórmula intacto");
        }

        [Test]
        public void AttackTiming_IsSnappyDiabloStyle()
        {
            foreach (var rank in new[] { MonsterCombatRank.Soldier, MonsterCombatRank.General })
            {
                float interval = MonsterAttackRules.AttackIntervalSeconds(rank);
                float impact = MonsterAttackRules.DesiredImpactSeconds(rank);
                // t679u: +50% attack speed → intervalo 0,63–0,73 s, antecipação 0,10–0,17 s
                Assert.That(interval, Is.InRange(0.55f, 0.75f), $"intervalo {rank}");
                Assert.That(impact, Is.InRange(0.10f, 0.17f), $"antecipação {rank}");
                Assert.Less(interval, MonsterAttackRules.LegacyCycleSeconds * 0.5f, "pelo menos 2x mais rápido que o ciclo antigo (2,55 s)");
            }
            Assert.GreaterOrEqual(MonsterAttackRules.MinAttackPlayback, 1f, "clip de ataque nunca mais lento que o autorado");
            Assert.LessOrEqual(MonsterAttackRules.MaxAttackActionSeconds, MonsterAttackRules.RegularAttackIntervalSeconds, "ação cabe no intervalo");
            Assert.That(MonsterAttackRules.FirstAttackDelaySeconds, Is.InRange(0.15f, 0.5f));
            Assert.That(MonsterAttackRules.CommonCrabImpactSeconds, Is.InRange(0.10f, 0.25f), "bote do caranguejo comum");
            Assert.Less(MonsterAttackRules.CommonCrabComboImpactSeconds, MonsterAttackRules.CommonCrabImpactSeconds);
        }

        [Test]
        public void DownwardClip_PlaysAtOrAboveRealTime_AndHitsOnImpactFrame()
        {
            Assert.IsTrue(ClipMotionTable.TryGet(DownwardClip, out var d), "clip medido na tabela");
            var clip = MakeClip(d.LengthSeconds);
            try
            {
                // Antes: impacto pedido 0,45 s com mínimo 0,7x → 0,89x (câmera lenta). Documenta a causa.
                var legacy = HeroAnimationController.ComputeTimedAction(DownwardClip, clip, MonsterAttackRules.LegacyImpactSeconds, 0.7f, 2.0f, 1.0f);
                Assert.Less(legacy.Playback, 1f, "o tempo antigo tocava o golpe abaixo de 1,0x");

                var now = HeroAnimationController.ComputeTimedAction(DownwardClip, clip, MonsterAttackRules.RegularImpactSeconds,
                    MonsterAttackRules.MinAttackPlayback, MonsterAttackRules.MaxAttackPlayback, MonsterAttackRules.MaxAttackActionSeconds);
                Assert.IsTrue(now.Valid);
                Assert.GreaterOrEqual(now.Playback, 1f);
                Assert.That(now.ImpactSeconds, Is.InRange(0.10f, 0.25f), "impacto dentro da antecipação");
                // o impacto devolvido é o quadro de impacto do clip no playback escolhido
                float start = now.StartNormalized;
                Assert.AreEqual((d.ImpactT - start) * d.LengthSeconds / now.Playback, now.ImpactSeconds, 1e-3f);
                Assert.Greater(now.DurationSeconds, now.ImpactSeconds);
                Assert.LessOrEqual(now.DurationSeconds, MonsterAttackRules.RegularAttackIntervalSeconds, "volta pro idle antes do próximo golpe");

                var gen = HeroAnimationController.ComputeTimedAction(DownwardClip, clip, MonsterAttackRules.GeneralImpactSeconds,
                    MonsterAttackRules.MinAttackPlayback, MonsterAttackRules.MaxAttackPlayback, MonsterAttackRules.MaxAttackActionSeconds);
                Assert.GreaterOrEqual(gen.Playback, 1f);
                Assert.That(gen.ImpactSeconds, Is.InRange(0.10f, 0.27f));
            }
            finally { Object.DestroyImmediate(clip); }
        }

        [Test]
        public void ChaseSpeed_IsResponsive_ButBelowZoneAHeroWalk()
        {
            float soldier = KharDunCrabRules.EnemyMoveSpeed(false, false);
            float general = KharDunCrabRules.EnemyMoveSpeed(false, true);
            Assert.That(soldier, Is.InRange(5.0f, 6.0f), "comum persegue firme (era 4,8)");
            Assert.Less(soldier, 6.5f, "herói andando na zona A (6,5 m/s) ainda escapa");
            Assert.That(general, Is.InRange(4.4f, soldier));
            Assert.AreEqual(KharDunCrabRules.CommonCrabMoveSpeed, KharDunCrabRules.EnemyMoveSpeed(true, false), 1e-5f, "caranguejo comum intacto (pé do clip)");
        }

        [Test]
        public void IncomingHitOnParty_DoesNotTriggerGlobalHitStop()
        {
            bool prevAllow = CombatCameraFeel.AllowEditModeForTests;
            float prevScale = Time.timeScale;
            CombatCameraFeel.AllowEditModeForTests = true;
            CombatCameraFeel.ResetAll();
            var inst = VisceralCombatImpactController.EnsureInstance();
            try
            {
                VisceralCombatImpactController.PlayStaggeredHitSequence(Vector3.zero, Vector3.forward, ElementType.Physical, false,
                    spawnBlood: false, intensity: 0.8f, allowHitStop: false);
                inst.StepSimulation(0.05f); // passa do estágio 2 (+0,032 s)
                Assert.IsFalse(CombatCameraFeel.HitStopActive, "golpe recebido não congela o tempo");
                Assert.AreEqual(prevScale, Time.timeScale, 1e-5f);
                inst.StepSimulation(0.2f);

                VisceralCombatImpactController.PlayStaggeredHitSequence(Vector3.zero, Vector3.forward, ElementType.Physical, false,
                    spawnBlood: false, intensity: 0.8f);
                inst.StepSimulation(0.05f);
                Assert.IsTrue(CombatCameraFeel.HitStopActive, "golpe do herói continua com hit-stop (padrão)");
                inst.StepSimulation(0.2f);
            }
            finally
            {
                CombatCameraFeel.ResetAll();
                CombatCameraFeel.AllowEditModeForTests = prevAllow;
                Time.timeScale = prevScale;
            }
        }
    }
}
