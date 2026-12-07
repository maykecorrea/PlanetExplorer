using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Rei Glob (GUARDIANS_DESIGN §3): um teste por mecânica. Sem postura/stagger.</summary>
    public class GlobKingFightTests
    {
        private const float Dt = 1f / 60f;
        private readonly List<GlobEvent> _ev = new List<GlobEvent>();

        private List<GlobEvent> Run(GlobKingFight f, float seconds, System.Func<float, (float x, float y)> hero, bool inv = false, bool sheltered = false)
        {
            var all = new List<GlobEvent>(); float t = 0f; int n = (int)System.Math.Round(seconds / Dt);
            for (int i = 0; i < n; i++) { _ev.Clear(); var h = hero(t); f.Tick(Dt, h.x, h.y, inv, sheltered, _ev); all.AddRange(_ev); t += Dt; }
            return all;
        }
        private static int Hits(List<GlobEvent> e) => e.Count(x => x.Kind == GlobEventKind.HeroHit);
        private GlobKingFight Forced(GlobSkill s, float hx, float hy) { var f = new GlobKingFight(); _ev.Clear(); f.Force(s, hx, hy, _ev); return f; }

        [Test]
        public void ChuvaDeSucata_FourLanesWarned1Point1s_DropHitsOnlyInLane()
        {
            var f = Forced(GlobSkill.ChuvaSucata, 0f, -5f);
            var warns = _ev.Where(e => e.Kind == GlobEventKind.LaneWarn).ToList();
            Assert.AreEqual(4, warns.Count); Assert.IsTrue(warns.All(w => System.Math.Abs(w.Value - 1.1f) < 1e-4f));
            Assert.IsTrue(_ev.Any(e => e.Kind == GlobEventKind.WallSlam));
            var ev = Run(f, 1.3f, t => (0f, -5f));
            Assert.AreEqual(4, ev.Count(e => e.Kind == GlobEventKind.LaneDrop)); Assert.AreEqual(1, Hits(ev), "uma faixa sempre cai sobre o herói");
            var g = Forced(GlobSkill.ChuvaSucata, 0f, -5f);
            Assert.AreEqual(0, Hits(Run(g, 1.3f, t => t < 0.5f ? (0f, -5f) : (g.Lanes.OrderBy(l => System.Math.Abs(l)).Select(l => l + 3.5f).First(x => g.Lanes.All(l => System.Math.Abs(l - x) > 2f)), -5f))), "sair da faixa no aviso escapa");
        }

        [Test]
        public void ArrancadaGelatinosa_CompressThenDashAcross_SwimOverTheCrest()
        {
            var f = Forced(GlobSkill.Arrancada, 0f, GlobKingFight.FloorY + 1f);
            Assert.IsTrue(_ev.Any(e => e.Kind == GlobEventKind.Compress && System.Math.Abs(e.Value - 0.8f) < 1e-4f));
            var ev = Run(f, 2.7f, t => (0f, GlobKingFight.FloorY + 1f));
            Assert.AreEqual(1, Hits(ev)); Assert.IsTrue(ev.Any(e => e.Kind == GlobEventKind.DashStart)); Assert.IsTrue(ev.Any(e => e.Kind == GlobEventKind.DashEnd));
            var g = Forced(GlobSkill.Arrancada, 0f, 0f);
            Assert.AreEqual(0, Hits(Run(g, 2.7f, t => (0f, GlobKingFight.FloorY + GlobKingFight.CrestHeight + 1f))), "por cima da crista");
        }

        [Test]
        public void Arrancada12x_TitanOffscreen_FullLaneWarnedAtLeast1sBeforeEarliestImpact()
        {
            var f = new GlobKingFight { TransitionLength = 0.5f }; f.Damage(999999); Run(f, 1.5f, t => (0f, 0f)); Assert.AreEqual(2, f.Form);
            Run(f, 3f, t => (GlobKingFight.MinX + 1f, GlobKingFight.CeilY - 1f), inv: true);
            for (int i = 0; i < 2000 && f.Current != GlobSkill.Nenhuma; i++) Run(f, Dt, t => (GlobKingFight.MinX + 1f, GlobKingFight.CeilY - 1f), inv: true);
            _ev.Clear(); float hx = GlobKingFight.HomeX - 4f, hy = GlobKingFight.FloorY + 1f;   // pior caso: herói colado na toca do titã
            f.Force(GlobSkill.Arrancada, hx, hy, _ev);
            var c = _ev.Single(e => e.Kind == GlobEventKind.Compress);
            Assert.GreaterOrEqual(c.Value, 1f); Assert.AreEqual(GlobKingFight.MinX + 2f, c.X2, 1e-4, "aviso cobre a faixa inteira até o fim da investida");
            float t0 = -1f, tt = 0f; for (int i = 0; i < 200 && t0 < 0f; i++) { _ev.Clear(); f.Tick(Dt, hx, hy, false, false, _ev); tt += Dt; if (Hits(_ev) > 0) t0 = tt; }
            Assert.GreaterOrEqual(t0, 1f, "impacto mais cedo ≥ 1 s depois do aviso");
            Assert.AreEqual(0.8f, new GlobKingFight().CompressNow, 1e-4, "forma 1 inalterada");
        }

        [Test]
        public void VorticeDoComedor_Pulls4s_WithOrbs_ShelterBlocks()
        {
            var f = Forced(GlobSkill.Vortice, -10f, 0f);
            int orbs = _ev.Count(e => e.Kind == GlobEventKind.OrbSpawn); Assert.That(orbs, Is.InRange(3, 4));
            Assert.IsTrue(f.VortexActive);
            var ev = Run(f, 4.1f, t => (-15f, 8f));
            var pulls = ev.Where(e => e.Kind == GlobEventKind.Pull).ToList();
            Assert.Greater(pulls.Count, 200); Assert.IsTrue(pulls.All(p => p.X > 0f), "puxa para a boca (direita)");
            Assert.IsTrue(ev.Any(e => e.Kind == GlobEventKind.VortexEnd)); Assert.IsFalse(f.VortexActive);
            var g = Forced(GlobSkill.Vortice, -10f, 0f);
            Assert.AreEqual(0, Run(g, 4.1f, t => (-15f, 8f), sheltered: true).Count(e => e.Kind == GlobEventKind.Pull), "ancorado atrás do casco");
        }

        [Test]
        public void JatoDeBolhas_FiveBubblesRise_PopAfter4sIntoAcidClouds()
        {
            var f = Forced(GlobSkill.JatoBolhas, -15f, -10f);
            Assert.AreEqual(5, _ev.Count(e => e.Kind == GlobEventKind.BubbleSpawn));
            float y0 = f.Projectiles[0].Y;
            Run(f, 1f, t => (-20f, -12f)); Assert.Greater(f.Projectiles[0].Y, y0, "sobem devagar");
            var ev = Run(f, 3.2f, t => (-20f, -12f));
            Assert.AreEqual(5, ev.Count(e => e.Kind == GlobEventKind.BubblePop)); Assert.AreEqual(5, ev.Count(e => e.Kind == GlobEventKind.CloudSpawn));
            var c = f.Clouds[0];
            Assert.Greater(Hits(Run(f, 1.2f, t => (c.X, c.Y))), 1, "nuvem ácida causa dano contínuo");
        }

        [Test]
        public void EsmagamentoDoFundo_Silhouette1Point2sBefore_CrashAndTwoLowWaves()
        {
            var f = Forced(GlobSkill.Esmagamento, 0f, 5f);
            Assert.IsTrue(_ev.Any(e => e.Kind == GlobEventKind.SilhouetteWarn && System.Math.Abs(e.Value - 1.2f) < 1e-4f));
            Assert.IsTrue(_ev.Any(e => e.Kind == GlobEventKind.Rise)); Assert.Greater(f.BossY, 0f, "sobe à metade de cima");
            var ev = Run(f, 1.25f, t => (0f, 5f));
            Assert.AreEqual(1, ev.Count(e => e.Kind == GlobEventKind.CrashImpact)); Assert.AreEqual(2, ev.Count(e => e.Kind == GlobEventKind.WaveSpawn));
            Assert.AreEqual(0, Hits(ev), "acima da altura do impacto");
            var g = Forced(GlobSkill.Esmagamento, 0f, 5f);
            Assert.AreEqual(1, Hits(Run(g, 2.5f, t => t < 1.3f ? (0f, 5f) : (8f, GlobKingFight.FloorY + 1f))), "onda baixa pega no chão");
            var h = Forced(GlobSkill.Esmagamento, 0f, 5f);
            Assert.AreEqual(0, Hits(Run(h, 2.5f, t => t < 1.3f ? (0f, 5f) : (8f, GlobKingFight.FloorY + GlobKingFight.WaveHeight + 1f))), "pular a onda");
        }

        [Test]
        public void TudoQueAfunda_At50Percent_InflateBeamsRicochetSuckExpel_Core4sDouble()
        {
            var f = new GlobKingFight();
            Assert.AreEqual(GlobKingFight.ArmorMultiplier, f.DamageMultiplier);
            while (f.Hp > f.MaxHp * 0.5f) f.Damage(2000);
            var ev = Run(f, 9f, t => (GlobKingFight.MinX + 1f, GlobKingFight.CeilY - 1f), inv: true);
            Assert.IsTrue(ev.Any(e => e.Kind == GlobEventKind.Inflate));
            Assert.AreEqual(GlobKingFight.BeamAngles.Length, ev.Count(e => e.Kind == GlobEventKind.BeamWarn));
            Assert.AreEqual(GlobKingFight.BeamAngles.Length, ev.Count(e => e.Kind == GlobEventKind.BeamFire));
            Assert.AreEqual(3, ev.Count(e => e.Kind == GlobEventKind.RicochetSpawn));
            Assert.IsTrue(ev.Any(e => e.Kind == GlobEventKind.Pull)); Assert.IsTrue(ev.Any(e => e.Kind == GlobEventKind.Expel));
            var open = ev.First(e => e.Kind == GlobEventKind.CoreOpen); Assert.AreEqual(4f, open.Value, 1e-4);
            Assert.AreEqual(1, f.SpecialsDone);
            var g = new GlobKingFight(); while (g.Hp > g.MaxHp * 0.5f) g.Damage(2000);
            Run(g, 7.3f, t => (0f, 0f), inv: true);
            Assert.IsTrue(g.CoreExposed); int hp = g.Hp; Assert.AreEqual(200, g.Damage(100), "núcleo ×2");
            Run(g, 4f, t => (0f, 0f), inv: true); Assert.IsFalse(g.CoreExposed); Assert.AreEqual(40, g.Damage(100), "gelatina ×0,4");
        }

        [Test]
        public void Forma12x_VideoHookCrossfadeLast0Point4s_SameSkillsScaledStronger_Core5s()
        {
            var f = new GlobKingFight { TransitionLength = 10.03f };
            f.Damage(999999); var ev = Run(f, 0.1f, t => (0f, 0f));
            Assert.IsTrue(ev.Any(e => e.Kind == GlobEventKind.FormDefeated));
            Assert.AreEqual(10.03f, ev.First(e => e.Kind == GlobEventKind.VideoStart).Value, 1e-4);
            Assert.IsTrue(f.Transitioning); Assert.AreEqual(0, f.Damage(1000), "imune no vídeo");
            var mid = Run(f, 9.4f, t => (0f, 0f)); Assert.IsFalse(mid.Any(e => e.Kind == GlobEventKind.Form2Begin));
            var end = Run(f, 0.6f, t => (0f, 0f)); Assert.IsTrue(end.Any(e => e.Kind == GlobEventKind.Form2Begin));
            Assert.AreEqual(2, f.Form); Assert.AreEqual(12f, f.VisualScale); Assert.AreEqual(f.BaseHp * 2, f.MaxHp);
            Assert.Greater(f.HitDamage(100f), 100f); Assert.AreEqual(5f, f.CoreSeconds);
            var all = Run(f, 30f, t => (GlobKingFight.MinX + 1f, GlobKingFight.CeilY - 1f), inv: true);
            var skills = all.Where(e => e.Kind == GlobEventKind.SkillStart).Select(e => e.Skill).Distinct().ToList();
            CollectionAssert.IsSubsetOf(skills, GlobKingFight.Rotation.Concat(new[] { GlobSkill.TudoQueAfunda }).ToList(), "sem skills exclusivas na 12x");
            Assert.AreEqual(5, skills.Count);
            var lw = all.First(e => e.Kind == GlobEventKind.LaneWarn); Assert.AreEqual(GlobKingFight.LaneHalf * 1.5f, lw.X2, 1e-4);
            f.Damage(999999); var fin = Run(f, 0.1f, t => (0f, 0f));
            Assert.IsTrue(fin.Any(e => e.Kind == GlobEventKind.Defeated)); Assert.IsTrue(f.Defeated);
        }
    }
}
