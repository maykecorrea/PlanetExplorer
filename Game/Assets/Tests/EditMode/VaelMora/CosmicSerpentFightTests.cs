using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Serpente Cósmica (GUARDIANS_DESIGN §2): um teste por mecânica. Sem postura/stagger.</summary>
    public class CosmicSerpentFightTests
    {
        private const float Dt = 1f / 60f;
        private readonly List<CosmicSerpentEvent> _ev = new List<CosmicSerpentEvent>();

        private List<CosmicSerpentEvent> Run(CosmicSerpentFight f, float seconds, System.Func<float, (float x, float z)> hero, bool inv = false, System.Func<float, bool> dodge = null, bool water = false)
        {
            var all = new List<CosmicSerpentEvent>(); float t = 0f; int n = (int)System.Math.Round(seconds / Dt);
            for (int i = 0; i < n; i++) { _ev.Clear(); var h = hero(t); f.Tick(Dt, h.x, h.z, inv, dodge != null && dodge(t), water, _ev); all.AddRange(_ev); t += Dt; }
            return all;
        }
        private static int Hits(List<CosmicSerpentEvent> e) => e.Count(x => x.Kind == CosmicSerpentEventKind.HeroHit);

        [Test]
        public void BoteSeco_FeintThenStrike_DodgingTheFeintLocksStamina()
        {
            var f = new CosmicSerpentFight(); f.Force(CosmicSerpentSkill.BoteSeco, 0f, 0f, _ev);
            Assert.IsTrue(_ev.Any(e => e.Kind == CosmicSerpentEventKind.FeintRecoil && System.Math.Abs(e.Value - 0.4f) < 1e-4f));
            var ev = Run(f, 1.5f, t => (0f, 0f), dodge: t => t > 0.15f && t < 0.17f);
            Assert.IsTrue(ev.Any(e => e.Kind == CosmicSerpentEventKind.DodgeLocked), "esquivar no recuo falso tira a stamina");
            Assert.AreEqual(1, ev.Count(e => e.Kind == CosmicSerpentEventKind.StrikeLine));
            Assert.AreEqual(1, Hits(ev), "o bote real pega");
            var g = new CosmicSerpentFight(); _ev.Clear(); g.Force(CosmicSerpentSkill.BoteSeco, 0f, 0f, _ev);
            var ev2 = Run(g, 1.5f, t => (0f, 0f), inv: false, dodge: t => t > 0.95f && t < 0.97f);
            Assert.IsFalse(ev2.Any(e => e.Kind == CosmicSerpentEventKind.DodgeLocked));
            var h = new CosmicSerpentFight(); _ev.Clear(); h.Force(CosmicSerpentSkill.BoteSeco, 0f, 0f, _ev);
            Assert.AreEqual(0, Hits(Run(h, 1.5f, t => t < 0.5f ? (0f, 0f) : (0f, 9f))), "sair da linha depois da mira escapa");
        }

        [Test]
        public void Martelo_SlamsCenter_ShardRing_MidHeadDown3Point5s()
        {
            var f = new CosmicSerpentFight(); f.Force(CosmicSerpentSkill.MarteloDePedra, 0f, 8f, _ev);
            var ev = Run(f, 1.3f, t => (0f, 8f));
            Assert.IsTrue(ev.Any(e => e.Kind == CosmicSerpentEventKind.SlamImpact && e.X == 0f && e.Z == 0f), "esmaga o centro");
            Assert.IsTrue(f.MidHeadDown);
            Assert.AreEqual(1f, f.DamageMultiplier(SerpentSide.Meio), 1e-4);
            Assert.AreEqual(CosmicSerpentFight.ScaleArmor, f.DamageMultiplier(SerpentSide.Direita), 1e-4);
            ev.AddRange(Run(f, 3.3f, t => (0f, 8f)));
            Assert.AreEqual(1, Hits(ev), "o anel de estilhaços pega fora do impacto");
            Assert.IsTrue(f.MidHeadDown, "ainda no chão antes de 3,5 s");
            Run(f, 0.25f, t => (0f, 8f));
            Assert.IsFalse(f.MidHeadDown);
            Assert.AreEqual(18f, f.ArenaRadius, "fora da revanche a borda não cai");
        }

        [Test]
        public void Gotejo_ThreeOrFourPools_TenSeconds_IgnoresWaterProtection()
        {
            var f = new CosmicSerpentFight(); f.Force(CosmicSerpentSkill.GotejoCorrosivo, 0f, 0f, _ev);
            int n0 = f.Pools.Count;
            Assert.That(n0, Is.InRange(3, 4));
            var ev = Run(f, 2f, t => (0f, 0f), water: true);
            Assert.Greater(Hits(ev), 2, "dano contínuo alto mesmo com a proteção aquática");
            Assert.AreEqual(0, Run(f, 7.8f, t => (15f, -15f), inv: true).Count(e => e.Kind == CosmicSerpentEventKind.PoolEnd), "ainda ativas antes de 10 s");
            Assert.AreEqual(n0, Run(f, 0.3f, t => (15f, -15f), inv: true).Count(e => e.Kind == CosmicSerpentEventKind.PoolEnd), "somem aos 10 s");
        }

        [Test]
        public void Sopro_ConePushesTowardEdge_SlowsDodgeRecharge()
        {
            var f = new CosmicSerpentFight(); f.Force(CosmicSerpentSkill.SoproDeOzonio, 0f, 0f, _ev);
            var ev = Run(f, 2.8f, t => (0f, 0f));
            var push = ev.Where(e => e.Kind == CosmicSerpentEventKind.Push).ToList();
            Assert.Greater(push.Count, 10);
            Assert.Less(push.Sum(p => p.Z), -1f, "empurra para longe da falésia, rumo à borda");
            Assert.Greater(f.DodgeCooldownScale, 1f, "recarga da esquiva mais lenta");
            Assert.AreEqual(1, Hits(ev));
            var g = new CosmicSerpentFight(); _ev.Clear(); g.Force(CosmicSerpentSkill.SoproDeOzonio, 0f, 0f, _ev);
            Assert.AreEqual(0, Run(g, 2.8f, t => t < 0.5f ? (0f, 0f) : (16f, 2f)).Count(e => e.Kind == CosmicSerpentEventKind.Push), "fora do cone");
        }

        [Test]
        public void Cerco_PincerSidesAndCenter_DiagonalGapIsSafe()
        {
            foreach (var (x, hit) in new[] { (0f, true), (4f, false), (-5f, false), (12f, true) })
            {
                var f = new CosmicSerpentFight(); _ev.Clear(); f.Force(CosmicSerpentSkill.CercoTresLinguas, x, 0f, _ev);
                Assert.AreEqual(hit ? 1 : 0, Hits(Run(f, 2f, t => (x, 0f))), "x=" + x);
            }
        }

        [Test]
        public void Juizo_At65And25_ThreeStagesInOrder_FloodHalf_MidCrashesCleanHalf_Down5s()
        {
            var f = new CosmicSerpentFight();
            f.Damage(SerpentSide.Meio, 0);
            Assert.AreEqual(0, Run(f, 0.5f, t => (30f, 30f), inv: true).Count(e => e.Kind == CosmicSerpentEventKind.HeadsHidden));
            while (f.Hp > f.MaxHp * 0.65f) f.Damage(SerpentSide.Direita, 1000);
            var ev = Run(f, 8f, t => (2f, 5f), inv: true);
            Assert.AreEqual(1, ev.Count(e => e.Kind == CosmicSerpentEventKind.HeadsHidden));
            var stages = ev.Where(e => e.Kind == CosmicSerpentEventKind.SpecialStage).Select(e => e.Index).ToList();
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, stages);
            Assert.AreEqual(3, ev.Count(e => e.Kind == CosmicSerpentEventKind.StrikeLine), "E1: 3 botes diagonais");
            var flood = ev.First(e => e.Kind == CosmicSerpentEventKind.FloodHalf);
            Assert.AreEqual(1, flood.Index, "inunda a metade onde o herói está (frente/trás)");
            var crash = ev.First(e => e.Kind == CosmicSerpentEventKind.SlamImpact);
            Assert.Less(crash.Z * flood.Index, 0f, "o Meio despenca na metade limpa");
            var down = ev.First(e => e.Kind == CosmicSerpentEventKind.MidHeadDown);
            Assert.AreEqual(5f, down.Value, 1e-4);
            Assert.AreEqual(1, f.SpecialsDone);
            Assert.AreEqual(2f, f.DamageMultiplier(SerpentSide.Meio), 1e-4, "janela pós-Especial: crítico");
            while (f.Hp > f.MaxHp * 0.25f) f.Damage(SerpentSide.Direita, 1000);
            Assert.AreEqual(1, Run(f, 20f, t => (2f, 5f), inv: true).Count(e => e.Kind == CosmicSerpentEventKind.HeadsHidden), "segundo Especial em 25%");
        }

        [Test]
        public void HeadIcon_LightsOneSecondBefore_WithTheRightHead()
        {
            var f = new CosmicSerpentFight();
            var ev = Run(f, 2f, t => (0f, 0f), inv: true);
            var warn = ev.First(e => e.Kind == CosmicSerpentEventKind.HeadWarn);
            var start = ev.First(e => e.Kind == CosmicSerpentEventKind.SkillStart);
            Assert.AreEqual(CosmicSerpentFight.HeadOf(start.Skill), warn.Head);
            Assert.AreEqual(SerpentSide.Direita, warn.Head, "abre com o Bote Seco (Direita)");
        }

        [Test]
        public void Revanche_SameSkills_TenTimesBiggerStronger_SlamCollapsesEdge()
        {
            var r = new CosmicSerpentFight(true); var n = new CosmicSerpentFight(false);
            Assert.AreEqual(10f, r.Scale); Assert.AreEqual(n.MaxHp * 10, r.MaxHp);
            Assert.Greater(r.HitDamage(100f), n.HitDamage(100f));
            _ev.Clear(); r.Force(CosmicSerpentSkill.MarteloDePedra, 0f, 8f, _ev);
            var ev = Run(r, 1.4f, t => (0f, 8f), inv: true);
            Assert.AreEqual(1, r.CollapsedSegments); Assert.Less(r.ArenaRadius, CosmicSerpentFight.ArenaRadiusStart);
            Assert.IsTrue(ev.Any(e => e.Kind == CosmicSerpentEventKind.EdgeCollapsed));
            Assert.AreEqual(6, System.Enum.GetValues(typeof(CosmicSerpentSkill)).Length - 1, "nenhuma skill exclusiva da 2ª forma");
        }
    }
}
