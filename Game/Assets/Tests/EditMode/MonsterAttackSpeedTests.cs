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
        public void RegularMonsterHit_IsOneOnlyAtLv1To2Parity_AndScalesForLv3PlusAndHigherLevel()
        {
            // M3a: dano fixo = 1 agora é restrito a Soldados Nv.1–2 em paridade/abaixo do herói;
            // Soldados Nv.3+ em paridade aplicam 0,45x da fórmula (DEF/Protect/Poções importam) e
            // Soldados acima do nível do herói aplicam o dano cheio da fórmula (levelGap letal real).
            Assert.AreEqual(1, MonsterAttackRules.RegularMonsterHitDamage);
            Assert.AreEqual(2, MonsterAttackRules.TutorialParityMaxLevel);
            Assert.AreEqual(0.45f, MonsterAttackRules.SoldierParityDamageScale, 0.0001f);

            Assert.IsTrue(MonsterAttackRules.UsesTutorialFixedHitDamage(MonsterCombatRank.Soldier, 1, 1));
            Assert.IsTrue(MonsterAttackRules.UsesTutorialFixedHitDamage(MonsterCombatRank.Soldier, 2, 2));
            Assert.IsTrue(MonsterAttackRules.UsesTutorialFixedHitDamage(MonsterCombatRank.Soldier, 1, 4));
            Assert.IsFalse(MonsterAttackRules.UsesTutorialFixedHitDamage(MonsterCombatRank.Soldier, 2, 1));
            Assert.IsFalse(MonsterAttackRules.UsesTutorialFixedHitDamage(MonsterCombatRank.Soldier, 3, 3));
            Assert.IsFalse(MonsterAttackRules.UsesTutorialFixedHitDamage(MonsterCombatRank.General, 1, 1));
            Assert.IsFalse(MonsterAttackRules.UsesTutorialFixedHitDamage(MonsterCombatRank.UniqueBoss, 1, 1));

            // 1) Paridade/abaixo no tutorial (mobLevel <= 2 && mobLevel <= heroLevel) + sobrecarga legada 2-args: sempre 1
            foreach (int formula in new[] { 0, 1, 2, 3, 7, 16, 40, 999 })
            {
                Assert.AreEqual(1, MonsterAttackRules.ResolveHitDamage(MonsterCombatRank.Soldier, formula), $"legado 2-args fórmula {formula}");
                Assert.AreEqual(1, MonsterAttackRules.ResolveHitDamage(MonsterCombatRank.Soldier, formula, mobLevel: 1, heroLevel: 1), $"Lv1v1 fórmula {formula}");
                Assert.AreEqual(1, MonsterAttackRules.ResolveHitDamage(MonsterCombatRank.Soldier, formula, mobLevel: 2, heroLevel: 2), $"Lv2v2 fórmula {formula}");
                Assert.AreEqual(1, MonsterAttackRules.ResolveHitDamage(MonsterCombatRank.Soldier, formula, mobLevel: 1, heroLevel: 4), $"Lv1v4 fórmula {formula}");
            }

            // 2) Soldado de nível SUPERIOR ao herói (mobLevel > heroLevel): aplica dano cheio da fórmula (levelGap real!)
            var heroLv1 = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(1);
            var scoutLv2 = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(2, false, "Batedor Fraco da Horda");
            int dmg2v1 = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(2, 1, scoutLv2.BaseAtk, heroLv1.BaseDef, false, 1.25f);
            Assert.Greater(dmg2v1, 1, "Batedor Nv.2 contra Herói Nv.1 deve bater acima de 1");
            Assert.AreEqual(dmg2v1, MonsterAttackRules.ResolveHitDamage(MonsterCombatRank.Soldier, dmg2v1, mobLevel: 2, heroLevel: 1));

            var scoutLv3 = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(3, false, "Batedor Nv.3");
            int dmg3v1 = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(3, 1, scoutLv3.BaseAtk, heroLv1.BaseDef);
            Assert.GreaterOrEqual(dmg3v1, 7, "Soldado Nv.3 contra Herói Nv.1 deve ser ameaça letal real");
            Assert.AreEqual(dmg3v1, MonsterAttackRules.ResolveHitDamage(MonsterCombatRank.Soldier, dmg3v1, mobLevel: 3, heroLevel: 1));

            // 3) Soldado Nv.3+ em paridade (mobLevel > 2 && mobLevel <= heroLevel): escala 0,45x da fórmula
            var heroLv10 = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(10);
            var mobLv10 = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(10);
            int dmg10 = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(10, 10, mobLv10.BaseAtk, heroLv10.BaseDef);
            int resolved10 = MonsterAttackRules.ResolveHitDamage(MonsterCombatRank.Soldier, dmg10, mobLevel: 10, heroLevel: 10);
            Assert.AreEqual(System.Math.Max(1, (int)System.Math.Round(dmg10 * (double)MonsterAttackRules.SoldierParityDamageScale)), resolved10);
            Assert.Greater(resolved10, 1, "Soldado Nv.10 em paridade deve causar dano real (> 1)");

            // 4) M3a FIX-5: níveis <= 0 são clampados com segurança para 1 (evita escalar herói não inicializado como levelGap) + precisão double
            Assert.IsTrue(MonsterAttackRules.UsesTutorialFixedHitDamage(MonsterCombatRank.Soldier, 1, 0));
            Assert.IsTrue(MonsterAttackRules.UsesTutorialFixedHitDamage(MonsterCombatRank.Soldier, 0, 1));
            Assert.IsTrue(MonsterAttackRules.UsesTutorialFixedHitDamage(MonsterCombatRank.Soldier, -5, -10));
            Assert.AreEqual(1, MonsterAttackRules.ResolveHitDamage(MonsterCombatRank.Soldier, 20, mobLevel: 1, heroLevel: 0));
            Assert.AreEqual(1, MonsterAttackRules.ResolveHitDamage(MonsterCombatRank.Soldier, 20, mobLevel: -5, heroLevel: -10));
            Assert.AreEqual(1, MonsterAttackRules.ResolveHitDamage(MonsterCombatRank.Soldier, 20, mobLevel: 0, heroLevel: 1));
            Assert.AreEqual(
                System.Math.Max(1, (int)System.Math.Round(int.MaxValue * (double)MonsterAttackRules.SoldierParityDamageScale)),
                MonsterAttackRules.ResolveHitDamage(MonsterCombatRank.Soldier, int.MaxValue, mobLevel: 10, heroLevel: 10));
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
