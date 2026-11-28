using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Rodada 3 das skills (decisões do 3d Specialist): acertos por nível, imunidades/meia duração de Boss e General,
    /// Burn, Blind, Silence, Petrify × Stop, Undead, Reraise, Reflect, Float, Invisible, StatusTickSeconds e extensão de Stop.
    /// </summary>
    public class SkillStatusRound3Tests
    {
        private static List<ActiveStatusEffect> With(StatusEffectType t, float seconds = 10f)
        {
            var l = new List<ActiveStatusEffect>();
            MapStatusRules.ApplyOrRefresh(l, t, seconds);
            return l;
        }

        // ===== Acertos pelo nível da skill =====
        [TestCase(0, 3)]
        [TestCase(1, 3)]
        [TestCase(2, 5)]
        [TestCase(3, 6)]
        [TestCase(4, 8)]
        [TestCase(5, 9)]
        [TestCase(9, 9)]
        public void HitCount_Range3To9_LinearByRank(int rank, int expected)
        {
            Assert.AreEqual(expected, SkillHitRules.HitCountForRank("Combo frenético de múltiplos socos (3 a 9 impactos) com arremesso crítico.", rank));
        }

        [Test]
        public void HitCount_Range3To6_EndsAtMaxRank_AndExactTextIgnoresRank()
        {
            const string asura = "Rajada caótica de 3 a 6 impactos elementais dobrando bônus de Magic Burst.";
            Assert.AreEqual(3, SkillHitRules.HitCountForRank(asura, 1));
            Assert.AreEqual(6, SkillHitRules.HitCountForRank(asura, SkillHitRules.ActiveSkillMaxRank));
            Assert.AreEqual(3, SkillHitRules.HitCountForRank("Três cortes em ideograma luminoso", 5));
            Assert.AreEqual(1, SkillHitRules.HitCountForRank("Golpe simples.", 5));
        }

        [Test]
        public void HitCount_ByRank_SumStillEqualsOneHit()
        {
            int single = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(10, 10, 45, 20, true, 1.2f, 2.0f);
            for (int rank = 1; rank <= SkillHitRules.ActiveSkillMaxRank; rank++)
            {
                int n = SkillHitRules.HitCountForRank("(3 a 9 impactos)", rank);
                Assert.AreEqual(single, SkillHitRules.SplitTotal(single, n).Sum());
            }
        }

        // ===== Boss e General =====
        [TestCase(StatusEffectType.Doom)]
        [TestCase(StatusEffectType.Stop)]
        [TestCase(StatusEffectType.Sleep)]
        [TestCase(StatusEffectType.Petrify)]
        [TestCase(StatusEffectType.Charm)]
        [TestCase(StatusEffectType.Confuse)]
        [TestCase(StatusEffectType.Toad)]
        public void Boss_ImmuneTo(StatusEffectType t)
        {
            Assert.AreEqual(0f, MapStatusRules.RankDurationScale(StatusTargetRank.Boss, t));
            Assert.AreEqual(0f, MapStatusRules.ResolveDurationFor("qualquer", t, StatusTargetRank.Boss));
        }

        [TestCase(StatusEffectType.Poison)]
        [TestCase(StatusEffectType.Burn)]
        [TestCase(StatusEffectType.Slow)]
        [TestCase(StatusEffectType.Blind)]
        [TestCase(StatusEffectType.Silence)]
        public void Boss_HalfDuration(StatusEffectType t)
        {
            Assert.AreEqual(0.5f, MapStatusRules.RankDurationScale(StatusTargetRank.Boss, t));
        }

        [Test]
        public void Boss_And_General_DurationsUseDocValues()
        {
            Assert.AreEqual(7f, MapStatusRules.ResolveDurationFor("ora_chrono_dart", StatusEffectType.Slow, StatusTargetRank.Boss), 1e-4f);     // 14 s / 2
            Assert.AreEqual(10f, MapStatusRules.ResolveDurationFor("ora_stasis_prison", StatusEffectType.Stop, StatusTargetRank.General), 1e-4f); // 20 s / 2
            Assert.AreEqual(20f, MapStatusRules.ResolveDurationFor("ora_stasis_prison", StatusEffectType.Stop, StatusTargetRank.Common), 1e-4f);
        }

        [Test]
        public void General_ImmuneToDoomAndCharm_HardCcHalf_RestFull()
        {
            Assert.AreEqual(0f, MapStatusRules.RankDurationScale(StatusTargetRank.General, StatusEffectType.Doom));
            Assert.AreEqual(0f, MapStatusRules.RankDurationScale(StatusTargetRank.General, StatusEffectType.Charm));
            foreach (var t in new[] { StatusEffectType.Stop, StatusEffectType.Sleep, StatusEffectType.Stun, StatusEffectType.Petrify })
                Assert.AreEqual(0.5f, MapStatusRules.RankDurationScale(StatusTargetRank.General, t), t.ToString());
            foreach (var t in new[] { StatusEffectType.Poison, StatusEffectType.Slow, StatusEffectType.Confuse, StatusEffectType.Blind })
                Assert.AreEqual(1f, MapStatusRules.RankDurationScale(StatusTargetRank.General, t), t.ToString());
            Assert.AreEqual(1f, MapStatusRules.RankDurationScale(StatusTargetRank.Common, StatusEffectType.Doom));
        }

        // ===== Burn =====
        [Test]
        public void Burn_IsDotLikePoison_FireChannel()
        {
            var l = With(StatusEffectType.Burn, 9f);
            var r = MapStatusRules.Tick(l, MapStatusRules.StatusTickSeconds, 200);
            Assert.AreEqual(25, r.BurnDamage); // 12,5% de 200
            Assert.AreEqual(0, r.Damage);
            Assert.AreEqual(0, r.Heal);
        }

        // ===== Blind =====
        [Test]
        public void Blind_HalfPhysicalMiss_DeterministicWithSeededRng()
        {
            var l = With(StatusEffectType.Blind);
            Assert.IsTrue(MapStatusRules.StrikeMisses(l, true, 0.49));
            Assert.IsFalse(MapStatusRules.StrikeMisses(l, true, 0.5));
            Assert.IsFalse(MapStatusRules.StrikeMisses(l, false, 0.0));                     // magia não erra por Blind
            Assert.IsFalse(MapStatusRules.StrikeMisses(new List<ActiveStatusEffect>(), true, 0.0));

            var a = new System.Random(1234);
            var b = new System.Random(1234);
            for (int i = 0; i < 50; i++)
                Assert.AreEqual(MapStatusRules.StrikeMisses(l, true, a.NextDouble()), MapStatusRules.StrikeMisses(l, true, b.NextDouble()));
        }

        // ===== Silence =====
        [Test]
        public void Silence_BlocksSkills_KeepsBasicAttack()
        {
            var l = With(StatusEffectType.Silence);
            Assert.IsFalse(MapStatusRules.CanUseSkills(l));
            Assert.IsTrue(MapStatusRules.CanAct(l));
            Assert.IsTrue(MapStatusRules.CanMove(l));
        }

        // ===== Petrify × Stop =====
        [Test]
        public void Petrify_LikeStop_HitsDoNotBreak_NotExtendedByCollapse()
        {
            var pet = With(StatusEffectType.Petrify);
            var stop = With(StatusEffectType.Stop);
            foreach (var l in new[] { pet, stop })
            {
                Assert.IsFalse(MapStatusRules.CanMove(l));
                Assert.IsFalse(MapStatusRules.CanAct(l));
                MapStatusRules.BreakOnPhysicalHit(l);
                Assert.AreEqual(1, l.Count); // golpe não quebra
            }
            // a extensão do Colapso só vale para Stop: em Petrify ele aplica um Stop novo, não estende o Petrify
            Assert.IsFalse(MapStatusRules.ExtendOrApplyStop(pet, 6f, 8f));
            Assert.AreEqual(10f, pet.First(s => s.Type == StatusEffectType.Petrify).RemainingSeconds, 1e-4f);
            Assert.IsTrue(MapStatusRules.Has(pet, StatusEffectType.Stop));
        }

        [Test]
        public void Sleep_Confuse_Charm_BreakOnPhysicalHit()
        {
            foreach (var t in new[] { StatusEffectType.Sleep, StatusEffectType.Confuse, StatusEffectType.Charm })
            {
                var l = With(t);
                Assert.IsTrue(MapStatusRules.BreakOnPhysicalHit(l), t.ToString());
                Assert.IsFalse(MapStatusRules.Has(l, t));
            }
        }

        // ===== Undead / Reraise / Reflect / Float / Invisible =====
        [Test]
        public void Undead_HealingBecomesDamage()
        {
            Assert.AreEqual(-50, MapStatusRules.ResolveHealAmount(With(StatusEffectType.Undead), 50));
            Assert.AreEqual(50, MapStatusRules.ResolveHealAmount(new List<ActiveStatusEffect>(), 50));
        }

        [Test]
        public void Reraise_RevivesOnceAt25Percent()
        {
            var l = With(StatusEffectType.Reraise, 60f);
            int hp = 0;
            Assert.IsTrue(MapStatusRules.TryConsumeReraise(l, 200, ref hp));
            Assert.AreEqual(50, hp);
            Assert.IsFalse(MapStatusRules.Has(l, StatusEffectType.Reraise));
            hp = 0;
            Assert.IsFalse(MapStatusRules.TryConsumeReraise(l, 200, ref hp)); // só uma vez
            Assert.AreEqual(0, hp);
            int alive = 10;
            Assert.IsFalse(MapStatusRules.TryConsumeReraise(With(StatusEffectType.Reraise), 200, ref alive)); // vivo não consome
        }

        [Test]
        public void Reflect_BouncesNextSingleTargetMagicOnly()
        {
            var l = With(StatusEffectType.Reflect);
            Assert.IsFalse(MapStatusRules.TryReflect(l, false, true)); // físico
            Assert.IsFalse(MapStatusRules.TryReflect(l, true, false)); // magia em área
            Assert.IsTrue(MapStatusRules.TryReflect(l, true, true));
            Assert.IsFalse(MapStatusRules.TryReflect(l, true, true));  // consumido
        }

        [Test]
        public void Float_ImmuneToGroundAoeAndEarth()
        {
            var l = With(StatusEffectType.Float);
            Assert.IsTrue(MapStatusRules.IsImmuneToHit(l, true, ElementType.Physical));
            Assert.IsTrue(MapStatusRules.IsImmuneToHit(l, false, ElementType.Earth));
            Assert.IsFalse(MapStatusRules.IsImmuneToHit(l, false, ElementType.Fire));
            Assert.IsFalse(MapStatusRules.IsImmuneToHit(new List<ActiveStatusEffect>(), true, ElementType.Earth));
        }

        [Test]
        public void Invisible_NoSightAggro_EndsOnAttack()
        {
            var l = With(StatusEffectType.Invisible);
            Assert.IsTrue(MapStatusRules.BlocksSightAggro(l));
            Assert.IsTrue(MapStatusRules.BreakInvisibleOnAttack(l));
            Assert.IsFalse(MapStatusRules.BlocksSightAggro(l));
        }

        [Test]
        public void Berserk_And_Faith_Multipliers()
        {
            var b = With(StatusEffectType.Berserk);
            Assert.AreEqual(1.25f, MapStatusRules.AttackMultiplier(b), 1e-4f);
            Assert.AreEqual(0.75f, MapStatusRules.DefenseMultiplier(b), 1e-4f);
            Assert.AreEqual(1.2f, MapStatusRules.MagicPowerMultiplier(With(StatusEffectType.Faith)), 1e-4f);
        }

        // ===== StatusTickSeconds =====
        [Test]
        public void StatusTick_IsThreeSeconds_TicksCountedExactly()
        {
            Assert.AreEqual(3f, MapStatusRules.StatusTickSeconds);
            var l = With(StatusEffectType.Poison, 30f);
            Assert.AreEqual(0, MapStatusRules.Tick(l, MapStatusRules.StatusTickSeconds - 0.01f, 100).Damage); // ainda não fechou o tick
            l = With(StatusEffectType.Poison, 30f);
            int dmg = MapStatusRules.Tick(l, 3f * MapStatusRules.StatusTickSeconds, 100).Damage;           // 3 ticks
            Assert.AreEqual(3 * 13, dmg); // 12,5% de 100 = 12,5 → 13 por tick
            l = With(StatusEffectType.Regen, 30f);
            int heal = 0;
            for (int i = 0; i < 60; i++) heal += MapStatusRules.Tick(l, 0.1f, 100).Heal; // 6 s em frames
            Assert.AreEqual(2 * 10, heal);
        }

        // ===== Extensão de Stop (ora_temporal_collapse) =====
        [Test]
        public void StopExtension_AddsDocSeconds_OrAppliesBase()
        {
            Assert.IsTrue(SkillStatusSpecials.ExtendsStop("ora_temporal_collapse"));
            Assert.AreEqual(8f, MapStatusRules.StopExtensionSeconds); // CODEX "+2 turnos extras (+8s)"
            var inStop = With(StatusEffectType.Stop, 5f);
            Assert.IsTrue(MapStatusRules.ExtendOrApplyStop(inStop, 6f, MapStatusRules.StopExtensionSeconds));
            Assert.AreEqual(13f, inStop[0].RemainingSeconds, 1e-4f);
            var free = new List<ActiveStatusEffect>();
            Assert.IsFalse(MapStatusRules.ExtendOrApplyStop(free, 6f, MapStatusRules.StopExtensionSeconds));
            Assert.AreEqual(6f, free[0].RemainingSeconds, 1e-4f);
        }

        [Test]
        public void ChronoDart_EscalatesSlowToStop16s()
        {
            Assert.IsTrue(SkillStatusSpecials.TryEscalateSlowToStop("ora_chrono_dart", out float sec));
            Assert.AreEqual(16f, sec);
            Assert.IsFalse(SkillStatusSpecials.TryEscalateSlowToStop("leg_cld_cross", out _));
        }
    }
}
