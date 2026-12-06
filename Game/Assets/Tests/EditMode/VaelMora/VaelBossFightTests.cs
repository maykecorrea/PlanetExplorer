using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Mecânicas do Vael (VAEL_DESIGN.md): eco 2,5 s, trava da Sentença, sequência dos anéis, Dilatação −40%, estase/ajoelhar, Especial 65%/25%.</summary>
    public sealed class VaelBossFightTests
    {
        const float Dt = 0.02f;
        static readonly VmVec2 C = new VmVec2(0f, 0f);

        static VaelBossFight New(out List<VaelEvent> ev)
        {
            ev = new List<VaelEvent>();
            var f = new VaelBossFight(VaelArenaGeometry.Default(C), 10000, seed: 3);
            f.Begin(ev); ev.Clear();
            return f;
        }

        static List<VaelEvent> Run(VaelBossFight f, float seconds, VmVec2 hero, System.Func<float, VmVec2> heroAt = null)
        {
            var all = new List<VaelEvent>(); var ev = new List<VaelEvent>();
            for (float t = 0f; t < seconds; t += Dt)
            {
                ev.Clear(); f.Tick(Dt, heroAt != null ? heroAt(t) : hero, C, 0f, ev);
                foreach (var e in ev) { var x = e; x.Value = e.Kind == VaelEventKind.HeroHit ? e.Value : e.Value; all.Add(x); }
            }
            return all;
        }

        [Test]
        public void Eco_Echo_Repeats_Same_Trajectory_2_5s_Later_While_Vael_Moves_On()
        {
            var f = New(out var ev);
            var hero = new VmVec2(0f, 10f);
            f.ForceSkill(VaelSkill.EcoDoPassado, ev);
            var evs = Run(f, 1.05f, hero);
            float angle = f.EchoTrailAngleDeg;
            Assert.IsTrue(evs.Any(e => e.Kind == VaelEventKind.EchoTrail));
            float strikeAt = f.EchoStrikeAt;
            Assert.IsTrue(f.EchoPending);
            var later = Run(f, 3f, new VmVec2(0f, -10f)); // herói já atravessou para o lado oposto
            int end = later.FindIndex(e => e.Kind == VaelEventKind.SkillEnd && e.Skill == VaelSkill.EcoDoPassado);
            int echoIdx = later.FindIndex(e => e.Kind == VaelEventKind.EchoStrike);
            Assert.GreaterOrEqual(end, 0); Assert.Greater(echoIdx, end, "o eco cai depois que o Vael já saiu do golpe (outro movimento)");
            var echo = later[echoIdx];
            Assert.AreEqual(angle, echo.Value, 1e-3f, "mesmo trajeto");
            Assert.AreEqual(strikeAt + VaelBossFight.EchoDelay, f.EchoStrikeAt + VaelBossFight.EchoDelay, 1e-4f);
            Assert.IsFalse(later.Any(e => e.Kind == VaelEventKind.HeroHit && e.LineId == "echo"), "do lado oposto o eco não pega");
        }

        [Test]
        public void Eco_Echo_Timing_Is_Exactly_2_5s()
        {
            var f = New(out var ev);
            f.ForceSkill(VaelSkill.EcoDoPassado, ev);
            float t = 0f, strike = -1f, echo = -1f;
            for (int i = 0; i < 400 && echo < 0f; i++)
            {
                ev.Clear(); f.Tick(Dt, new VmVec2(0f, 10f), C, 0f, ev); t += Dt;
                foreach (var e in ev) { if (e.Kind == VaelEventKind.EchoTrail) strike = t; if (e.Kind == VaelEventKind.EchoStrike) echo = t; }
            }
            Assert.AreEqual(VaelBossFight.EchoDelay, echo - strike, Dt + 1e-3f);
        }

        [Test]
        public void Sentenca_Early_Dash_Locks_Next_Circle_On_Dodge_Destination()
        {
            var f = New(out var ev);
            f.ForceSkill(VaelSkill.SentencaDoFuturo, ev);
            var hero = new VmVec2(5f, 5f);
            Run(f, 0.6f + 0.5f, hero); // círculo 0 a ~28% do fechamento
            Assert.AreEqual(0, f.SentenceIndex);
            Assert.Less(f.SentenceProgress, VaelBossFight.SentenceEarlyDashFraction);
            var dest = new VmVec2(-6f, 2f);
            ev.Clear(); f.NotifyDash(dest, ev);
            Assert.IsTrue(f.SentenceLockArmed, "dash precoce arma a trava");
            var evs = Run(f, 1.4f, new VmVec2(12f, 12f));
            var c1 = evs.First(e => e.Kind == VaelEventKind.SentenceCircle && e.Index == 1);
            Assert.AreEqual(dest.X, c1.Pos.X, 1e-3f); Assert.AreEqual(dest.Z, c1.Pos.Z, 1e-3f);
        }

        [Test]
        public void Sentenca_Dash_In_Last_30_Percent_Does_Not_Lock()
        {
            var f = New(out var ev);
            f.ForceSkill(VaelSkill.SentencaDoFuturo, ev);
            Run(f, 0.6f + 1.8f * 0.8f, new VmVec2(5f, 5f));
            Assert.GreaterOrEqual(f.SentenceProgress, VaelBossFight.SentenceEarlyDashFraction);
            ev.Clear(); f.NotifyDash(new VmVec2(-6f, 2f), ev);
            Assert.IsFalse(f.SentenceLockArmed);
            var hero2 = new VmVec2(9f, -3f);
            var evs = Run(f, 0.6f, hero2);
            var c1 = evs.First(e => e.Kind == VaelEventKind.SentenceCircle && e.Index == 1);
            Assert.AreEqual(hero2.X, c1.Pos.X, 1e-3f, "segue o herói, não o destino");
            Assert.AreEqual(3, VaelBossFight.SentenceCircles);
        }

        [Test]
        public void Pendulo_Rings_Light_And_Explode_In_Sequence()
        {
            var f = New(out var ev);
            f.ForceSkill(VaelSkill.PenduloDaMandala, ev);
            var evs = Run(f, 6f, new VmVec2(0f, 1f));
            var lit = evs.Where(e => e.Kind == VaelEventKind.RingLit).Select(e => e.Index).ToList();
            var boom = evs.Where(e => e.Kind == VaelEventKind.RingExplode).Select(e => e.Index).ToList();
            int n = f.Arena.Rings.Count;
            var expected = Enumerable.Range(0, n).Select(i => f.PendulumOutsideIn ? n - 1 - i : i).ToList();
            CollectionAssert.AreEqual(expected, lit);
            CollectionAssert.AreEqual(expected, boom);
            Assert.AreEqual(f.RingLitTime(1) - f.RingLitTime(0), VaelBossFight.RingStep, 1e-4f);
        }

        [Test]
        public void Pendulo_Standing_On_Just_Exploded_Ring_Is_Safe()
        {
            var f = New(out var ev);
            f.ForceSkill(VaelSkill.PenduloDaMandala, ev);
            var g = f.Arena;
            int seq0 = f.RingOrder[0], seq1 = f.RingOrder[1];
            float mid0 = (g.Rings[seq0].inner + g.Rings[seq0].outer) * 0.5f, mid1 = (g.Rings[seq1].inner + g.Rings[seq1].outer) * 0.5f;
            // fica no anel 1 até o anel 0 explodir, então pisa no anel 0 (que acabou de explodir)
            float boom0 = f.RingExplodeTime(0);
            var evs = Run(f, 6f, default, t => new VmVec2(0f, t < boom0 + 0.05f ? mid1 : mid0));
            Assert.IsFalse(evs.Any(e => e.Kind == VaelEventKind.HeroHit && e.LineId == "anel"));
        }

        [Test]
        public void Maos_Beam_Contact_Applies_Dilation_Minus40_For_4s()
        {
            var f = New(out var ev);
            f.ForceSkill(VaelSkill.MaosDosNichos, ev);
            var niche = f.Arena.Niches[0];
            var onBeam = niche * 0.5f; // meio do feixe nicho→Vael
            var evs = Run(f, VaelBossFight.NicheWindup + 0.1f, onBeam);
            Assert.IsTrue(evs.Any(e => e.Kind == VaelEventKind.BeamWarning), "aviso fora da câmera");
            Assert.IsTrue(evs.Any(e => e.Kind == VaelEventKind.DilationApplied));
            Assert.AreEqual(0.6f, f.HeroMoveMultiplier, 1e-4f, "−40% de movimento");
            Assert.AreEqual(4f, f.Dilation.Remaining, 0.1f);
            Run(f, 4.2f, new VmVec2(-20f, 3f)); // sai do feixe (corredor seguro)
            Assert.AreEqual(1f, f.HeroMoveMultiplier, 1e-4f, "acaba em 4 s");
        }

        [Test]
        public void Beam_Warning_Comes_1_2s_Before_Beam()
        {
            var f = New(out var ev);
            f.ForceSkill(VaelSkill.MaosDosNichos, ev);
            float t = 0f, warn = -1f, start = -1f;
            for (int i = 0; i < 200 && start < 0f; i++) { ev.Clear(); f.Tick(Dt, new VmVec2(-20f, 3f), C, 0f, ev); t += Dt; foreach (var e in ev) { if (e.Kind == VaelEventKind.BeamWarning && warn < 0f) warn = t; if (e.Kind == VaelEventKind.BeamStart) start = t; } }
            Assert.AreEqual(VaelBossFight.BeamWarningLead, start - warn, Dt + 1e-3f);
        }

        [Test]
        public void Estase_Slows_Inside_Sphere_And_Crystal_Hit_During_Charge_Makes_Vael_Kneel_4s()
        {
            var f = New(out var ev);
            f.ForceSkill(VaelSkill.EstaseDasCostelas, ev);
            var hero = new VmVec2(8f, 8f);
            Run(f, VaelBossFight.StasisWindup + 0.5f, hero);
            Assert.That(f.StasisSpheres.Count, Is.InRange(3, 4));
            Assert.AreEqual(VaelBossFight.StasisTimeScale, f.HeroTimeScaleAt(hero), 1e-4f, "câmera lenta extrema dentro");
            Assert.IsTrue(f.StasisCharging); Assert.IsTrue(f.CrystalVulnerable);
            ev.Clear(); f.ApplyHit(100, false, false, true, ev);
            Assert.IsTrue(ev.Any(e => e.Kind == VaelEventKind.StasisInterrupted));
            Assert.IsTrue(f.Kneeling); Assert.AreEqual(VaelBossFight.KneelSeconds, f.KneelRemaining, 1e-4f);
            Assert.AreEqual(1f, f.HeroTimeScaleAt(hero), "esferas somem");
            Run(f, 3.9f, hero); Assert.IsTrue(f.Kneeling);
            Run(f, 0.2f, hero); Assert.IsFalse(f.Kneeling, "janela de 4 s");
        }

        [Test]
        public void Estase_Uninterrupted_Shot_Hits_Hero_Stuck_In_Stasis()
        {
            var f = New(out var ev);
            f.ForceSkill(VaelSkill.EstaseDasCostelas, ev);
            var evs = Run(f, VaelBossFight.StasisWindup + VaelBossFight.StasisCharge + 0.2f, new VmVec2(8f, 8f));
            Assert.IsTrue(evs.Any(e => e.Kind == VaelEventKind.StasisShot));
            Assert.IsTrue(evs.Any(e => e.Kind == VaelEventKind.HeroHit && e.LineId == "estase"));
        }

        [Test]
        public void No_Posture_Or_Stagger_Feet_Hits_Never_Interrupt()
        {
            var f = New(out var ev);
            Assert.IsNull(typeof(VaelBossFight).GetProperty("Posture"), "sem barra de postura");
            Assert.IsFalse(System.Enum.GetNames(typeof(VaelEventKind)).Any(n => n.Contains("Posture") || n.Contains("Stagger")));
            f.ForceSkill(VaelSkill.PenduloDaMandala, ev);
            for (int i = 0; i < 60; i++) f.ApplyHit(10, true, true, false, ev);
            Assert.IsFalse(f.Kneeling); Assert.AreEqual(VaelSkill.PenduloDaMandala, f.Current, "golpes pesados não interrompem a skill");
            f.ForceSkill(VaelSkill.EstaseDasCostelas, ev); Run(f, VaelBossFight.StasisWindup + 0.5f, new VmVec2(8f, 8f));
            f.ApplyHit(10, true, true, false, ev);
            Assert.IsTrue(f.StasisCharging, "só o cristal interrompe a carga"); Assert.IsFalse(f.Kneeling);
        }

        [Test]
        public void Especial_Triggers_At_65_And_25_Percent_Once_Each()
        {
            var f = New(out var ev);
            Run(f, 0.1f, new VmVec2(0f, 10f));
            f.ApplyHit(3400, false, false, false, ev); // 66%
            Assert.IsFalse(f.Special65Done);
            f.ApplyHit(200, false, false, false, ev);  // 64%
            Assert.IsTrue(f.Special65Done);
            var evs = Run(f, 3f, new VmVec2(0f, 10f));
            Assert.IsTrue(evs.Any(e => e.Kind == VaelEventKind.SpecialStart), "65%");
            Run(f, 14f, new VmVec2(0f, 10f));
            f.ApplyHit(100, false, false, false, ev);
            Assert.IsFalse(f.Special25Done);
            f.ApplyHit(f.Hp - 2400, false, false, false, ev); // 24%
            Assert.IsTrue(f.Special25Done);
            int specials = 0; var ev2 = new List<VaelEvent>();
            for (float t = 0; t < 25f; t += Dt) { ev2.Clear(); f.Tick(Dt, new VmVec2(0f, 10f), C, 0f, ev2); specials += ev2.Count(e => e.Kind == VaelEventKind.SpecialStart); }
            Assert.AreEqual(1, specials, "25% dispara uma vez");
        }

        [Test]
        public void Especial_Tiers_Timing_And_Bow_Reward()
        {
            var f = New(out var ev);
            Run(f, 2f, new VmVec2(3f, 3f));
            f.ForceSkill(VaelSkill.Especial, ev);
            float t = 0f; var tiers = new Dictionary<int, float>(); float impact = -1f, bow = -1f;
            for (int i = 0; i < 800 && bow < 0f; i++)
            {
                ev.Clear(); f.Tick(Dt, new VmVec2(3f, 3f), C, 0f, ev); t += Dt;
                foreach (var e in ev)
                {
                    if (e.Kind == VaelEventKind.SpecialTier) tiers[e.Index] = t;
                    if (e.Kind == VaelEventKind.SpecialImpact) impact = t;
                    if (e.Kind == VaelEventKind.BowStart) bow = t;
                }
            }
            Assert.AreEqual(VaelBossFight.SpecialT2, tiers[1], Dt * 1.5f);
            Assert.AreEqual(VaelBossFight.SpecialT3, tiers[2], Dt * 1.5f);
            Assert.That(impact, Is.InRange(VaelBossFight.SpecialT3, VaelBossFight.SpecialSeconds));
            Assert.That(bow, Is.InRange(10f, 12f), "10–12 s");
            Assert.IsTrue(f.Bowing); Assert.IsTrue(f.CrystalVulnerable);
            int hp = f.Hp; ev.Clear(); f.ApplyHit(100, false, false, true, ev);
            Assert.AreEqual(300, hp - f.Hp, "crítico massivo no cristal");
        }

        [Test]
        public void Ghost_Bar_Holds_0_4s_Then_Drains()
        {
            var g = new VaelGhostBar();
            g.Set(0.7f);
            for (int i = 0; i < 19; i++) g.Tick(0.02f);
            Assert.AreEqual(1f, g.Value, 1e-4f, "segura 0,4 s");
            for (int i = 0; i < 40; i++) g.Tick(0.02f);
            Assert.Less(g.Value, 1f);
            for (int i = 0; i < 200; i++) g.Tick(0.02f);
            Assert.AreEqual(0.7f, g.Value, 1e-4f);
        }

        [Test]
        public void Melee_When_Close_Staff_When_Far()
        {
            var f = New(out var ev);
            var seen = new HashSet<VaelSkill>();
            var near = Run(f, 30f, new VmVec2(0f, 5f));
            foreach (var e in near) if (e.Kind == VaelEventKind.SkillStart) seen.Add(e.Skill);
            Assert.IsTrue(seen.Contains(VaelSkill.Porrada)); Assert.IsFalse(seen.Contains(VaelSkill.Cajado));
            var f2 = New(out var ev2); var seen2 = new HashSet<VaelSkill>();
            foreach (var e in Run(f2, 30f, new VmVec2(0f, 20f))) if (e.Kind == VaelEventKind.SkillStart) seen2.Add(e.Skill);
            Assert.IsTrue(seen2.Contains(VaelSkill.Cajado)); Assert.IsFalse(seen2.Contains(VaelSkill.Porrada));
        }
    }
}
