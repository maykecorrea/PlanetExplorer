using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Rodada 3 das skills (decisões do 3d Specialist): acertos por nível, imunidades/meia duração de Boss e General,
    /// Burn, Blind, Silence, Petrify × Stop, Undead, Reraise, Reflect, Float, Invisible. Rodada 4: turno de 4 s (Doom 12 s),
    /// tetos de Poison/Burn no Boss/General, Berserk +50%, dano dobrado ao sair do Invisible, Stop do time_dilation, congelar pelo PlayableGraph.
    /// Rodada 5: duração padrão 2 turnos (8 s); Invisible dobra só o 1º acerto da resolução.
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
        [TestCase(StatusEffectType.Stun)]
        [TestCase(StatusEffectType.Immobilize)]
        [TestCase(StatusEffectType.Disable)]
        [TestCase(StatusEffectType.Berserk)]
        [TestCase(StatusEffectType.Undead)]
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
            Assert.AreEqual(1.5f, MapStatusRules.AttackMultiplier(b), 1e-4f); // CODEX: +50% PA
            Assert.AreEqual(0.75f, MapStatusRules.DefenseMultiplier(b), 1e-4f);
            Assert.AreEqual(1.2f, MapStatusRules.MagicPowerMultiplier(With(StatusEffectType.Faith)), 1e-4f);
        }

        // ===== StatusTickSeconds (1 turno = 4 s) =====
        [Test]
        public void StatusTick_IsFourSeconds_TicksCountedExactly()
        {
            Assert.AreEqual(4f, MapStatusRules.StatusTickSeconds);
            var l = With(StatusEffectType.Poison, 30f);
            Assert.AreEqual(0, MapStatusRules.Tick(l, MapStatusRules.StatusTickSeconds - 0.01f, 100).Damage); // ainda não fechou o tick
            l = With(StatusEffectType.Poison, 30f);
            int dmg = MapStatusRules.Tick(l, 3f * MapStatusRules.StatusTickSeconds, 160).Damage;           // 3 ticks
            Assert.AreEqual(3 * 20, dmg); // 12,5% de 160 = 20 por tick (comum = valor do doc)
            l = With(StatusEffectType.Regen, 30f);
            int heal = 0;
            for (int i = 0; i < 80; i++) heal += MapStatusRules.Tick(l, 0.1f, 100).Heal; // 8 s em frames
            Assert.AreEqual(2 * 10, heal);
        }

        [Test]
        public void Doom_ThreeTurnsOfFourSeconds_Is12Seconds()
        {
            Assert.AreEqual(12f, MapStatusRules.ResolveDurationFor("qualquer", StatusEffectType.Doom, StatusTargetRank.Common), 1e-4f);
            var l = With(StatusEffectType.Doom, 12f);
            Assert.IsFalse(MapStatusRules.Tick(l, 11.9f, 100).DoomKnockout);
            Assert.IsTrue(MapStatusRules.Tick(l, 0.2f, 100).DoomKnockout);
        }

        // ===== Teto de Poison/Burn por patamar =====
        [Test]
        public void DotCap_Common12_5_General3_Boss1_5_PercentPerTick()
        {
            foreach (var t in new[] { StatusEffectType.Poison, StatusEffectType.Burn })
            {
                Assert.AreEqual(0.125f, MapStatusRules.DotFractionPerTick(StatusTargetRank.Common, t), 1e-5f);
                Assert.AreEqual(0.03f, MapStatusRules.DotFractionPerTick(StatusTargetRank.General, t), 1e-5f);
                Assert.AreEqual(0.015f, MapStatusRules.DotFractionPerTick(StatusTargetRank.Boss, t), 1e-5f);
            }
            float tick = MapStatusRules.StatusTickSeconds;
            Assert.AreEqual(20, MapStatusRules.Tick(With(StatusEffectType.Poison, 30f), tick, 160, StatusTargetRank.Common).Damage);
            Assert.AreEqual(30, MapStatusRules.Tick(With(StatusEffectType.Poison, 30f), tick, 1000, StatusTargetRank.General).Damage);   // 3% de 1000
            Assert.AreEqual(150, MapStatusRules.Tick(With(StatusEffectType.Poison, 30f), tick, 10000, StatusTargetRank.Boss).Damage);    // 1,5% de 10000
            Assert.AreEqual(30, MapStatusRules.Tick(With(StatusEffectType.Burn, 30f), tick, 1000, StatusTargetRank.General).BurnDamage);
            Assert.AreEqual(150, MapStatusRules.Tick(With(StatusEffectType.Burn, 30f), tick, 10000, StatusTargetRank.Boss).BurnDamage);
            Assert.AreEqual(25, MapStatusRules.Tick(With(StatusEffectType.Burn, 30f), tick, 200).BurnDamage); // comum sem teto
        }

        // ===== Invisible: 1º ataque após sair dá dano dobrado =====
        [Test]
        public void Invisible_OpenerDoublesDamage_OnlyWhileInvisible_ThenBreaksOnAttack()
        {
            Assert.AreEqual(2f, MapStatusRules.InvisibleOpenerDamageMultiplier);
            var l = With(StatusEffectType.Invisible);
            Assert.AreEqual(2f, MapStatusRules.OpenerDamageMultiplier(l), 1e-5f);   // o ataque que sai agora vale o dobro
            Assert.IsTrue(MapStatusRules.BreakInvisibleOnAttack(l));                // e a invisibilidade acaba nele
            Assert.AreEqual(1f, MapStatusRules.OpenerDamageMultiplier(l), 1e-5f);   // o seguinte é normal
            Assert.AreEqual(1f, MapStatusRules.OpenerDamageMultiplier(new List<ActiveStatusEffect>()), 1e-5f);
            int single = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(10, 10, 45, 20, false, 1f, 1f);
            int doubled = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(10, 10, 45, 20, false, 1f, 1f * MapStatusRules.InvisibleOpenerDamageMultiplier);
            Assert.Greater(doubled, single);
        }

        [Test]
        public void Invisible_OpenerDoublesOnlyTheFirstHit_RestOfResolutionStaysNormal()
        {
            int[] parts = SkillHitRules.SplitTotal(100, 4); // ex.: 4 golpes / ticks do canal
            bool pending = true;
            int first = MapStatusRules.ApplyOpenerToHit(parts[0], ref pending);
            Assert.AreEqual(parts[0] * 2, first);
            Assert.IsFalse(pending, "o bônus se consome no 1º acerto");
            for (int i = 1; i < parts.Length; i++)
                Assert.AreEqual(parts[i], MapStatusRules.ApplyOpenerToHit(parts[i], ref pending), "partes seguintes, ricochete e ticks ficam normais");
            Assert.AreEqual(100 + parts[0], first + parts[1] + parts[2] + parts[3]); // soma = fórmula + o bônus só do 1º

            pending = true;
            Assert.AreEqual(0, MapStatusRules.ApplyOpenerToHit(0, ref pending), "acerto vazio não consome o bônus");
            Assert.IsTrue(pending);
            Assert.AreEqual(20, MapStatusRules.ApplyOpenerToHit(10, ref pending));
            Assert.IsFalse(pending);

            // ricochete: 1º alvo dobrado, os seguintes normais (mesma resolução)
            pending = true;
            Assert.AreEqual(40, MapStatusRules.ApplyOpenerToHit(20, ref pending));
            Assert.AreEqual(20, MapStatusRules.ApplyOpenerToHit(20, ref pending));
            Assert.AreEqual(20, MapStatusRules.ApplyOpenerToHit(20, ref pending));
        }

        [Test]
        public void DefaultStatusDuration_IsTwoTurnsWhenDocHasNoValue_CatalogValuesKept()
        {
            Assert.AreEqual(8f, MapStatusRules.DefaultStatusDurationSeconds);
            Assert.AreEqual(2 * MapStatusRules.StatusTickSeconds, MapStatusRules.DefaultStatusDurationSeconds, 1e-4f);
            Assert.AreEqual(8f, MapStatusRules.ResolveDurationSeconds("qualquer", StatusEffectType.Stop), 1e-4f);
            Assert.AreEqual(8f, MapStatusRules.ResolveDurationSeconds("", StatusEffectType.Poison), 1e-4f);
            // Colapso não tem StatusDuration no catálogo: ao aplicar Stop (sem já estar em Stop) usa 2 turnos
            Assert.AreEqual(8f, MapStatusRules.ResolveDurationSeconds("ora_temporal_collapse", StatusEffectType.Stop), 1e-4f);
            // valores do doc/catálogo permanecem
            Assert.AreEqual(14f, MapStatusRules.ResolveDurationSeconds("ora_chrono_dart", StatusEffectType.Slow), 1e-4f);
            Assert.AreEqual(20f, MapStatusRules.ResolveDurationSeconds("ora_stasis_prison", StatusEffectType.Stop), 1e-4f);
            Assert.AreEqual(6f, MapStatusRules.ResolveDurationSeconds("anu_passo_dimensional", StatusEffectType.Haste), 1e-4f);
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
        public void TimeDilation_EscalatesSlowToStop_DefaultTwoTurns8s_StopExtensionIsTwoTurns()
        {
            Assert.IsTrue(SkillStatusSpecials.TryEscalateSlowToStop("ora_time_dilation", out float sec));
            Assert.AreEqual(8f, sec, 1e-4f);                                         // o doc não dá segundos: 2 turnos × 4 s
            Assert.AreEqual(2 * MapStatusRules.StatusTickSeconds, sec, 1e-4f);
            Assert.AreEqual(2 * MapStatusRules.StatusTickSeconds, MapStatusRules.StopExtensionSeconds, 1e-4f); // "+2 turnos extras (+8s)"
            Assert.AreEqual(4f, sec * MapStatusRules.RankDurationScale(StatusTargetRank.General, StatusEffectType.Stop), 1e-4f); // General: metade
            Assert.AreEqual(0f, sec * MapStatusRules.RankDurationScale(StatusTargetRank.Boss, StatusEffectType.Stop));      // Boss imune
        }

        [Test]
        public void ChronoDart_EscalatesSlowToStop16s()
        {
            Assert.IsTrue(SkillStatusSpecials.TryEscalateSlowToStop("ora_chrono_dart", out float sec));
            Assert.AreEqual(16f, sec);
            Assert.IsFalse(SkillStatusSpecials.TryEscalateSlowToStop("leg_cld_cross", out _));
        }

        // ===== Congelar a animação (Stop/Petrify) pelo PlayableGraph da instância =====
        [Test]
        public void PlaybackFreeze_MixerSpeedZero_PoseHolds_ThenRestoresPreviousSpeed()
        {
            var prefab = UnityEngine.Resources.Load<UnityEngine.GameObject>("Models/Characters/Hero_Male_Base");
            Assert.IsNotNull(prefab, "Hero_Male_Base precisa existir em Resources/Models/Characters/");
            var go = UnityEngine.Object.Instantiate(prefab);
            try
            {
                var anim = go.AddComponent<HeroAnimationController>();
                anim.ApplyProfile("hero_prince_anu", combatStance: false);
                anim.EvaluateGraphStepForBatch(0.1f);
                Assert.AreEqual(1.0, anim.MixerSpeed, 1e-6);
                Assert.IsFalse(anim.PlaybackFrozen);

                anim.SetPlaybackFrozen(true);
                Assert.IsTrue(anim.PlaybackFrozen);
                Assert.AreEqual(0.0, anim.MixerSpeed, 1e-6);
                double held = anim.ActivePlayableTime;
                for (int i = 0; i < 5; i++) anim.EvaluateGraphStepForBatch(0.1f);
                Assert.AreEqual(held, anim.ActivePlayableTime, 1e-4, "pose parada enquanto congelado");

                anim.SetPlaybackFrozen(true); // idempotente: não sobrescreve a velocidade guardada com 0
                anim.SetPlaybackFrozen(false);
                Assert.IsFalse(anim.PlaybackFrozen);
                Assert.AreEqual(1.0, anim.MixerSpeed, 1e-6, "volta à velocidade de antes");
                anim.EvaluateGraphStepForBatch(0.1f);
                Assert.AreNotEqual(held, anim.ActivePlayableTime, "volta a andar");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
