using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Árvore Ancestral (GUARDIANS_DESIGN §1): um teste por mecânica. Sem postura/stagger.</summary>
    public class AncestralTreeFightTests
    {
        private const float Dt = 1f / 60f;
        private readonly List<TreeEvent> _ev = new List<TreeEvent>();

        private List<TreeEvent> Run(AncestralTreeFight f, float seconds, System.Func<float, (float x, float z)> hero, bool inv = false, bool elevated = false, float hp = 1f)
        {
            var all = new List<TreeEvent>(); float t = 0f;
            for (int i = 0; i < Mathf(seconds / Dt); i++) { _ev.Clear(); var h = hero(t); f.Tick(Dt, h.x, h.z, inv, elevated, hp, _ev); all.AddRange(_ev); t += Dt; }
            return all;
        }
        private static int Mathf(float v) => (int)System.Math.Round(v);

        [Test]
        public void Erupcao_ThreeSpikesTrackHero_LateralDodgeBreaksTracking()
        {
            var f = new AncestralTreeFight(); f.Force(TreeSkill.ErupcaoRaizes, 0f, 10f, _ev);
            var ev = Run(f, 2.5f, t => (0f, 10f));
            var spikes = ev.Where(e => e.Kind == TreeEventKind.RootSpike).ToList();
            Assert.AreEqual(3, spikes.Count, "3 pontos");
            Assert.AreEqual(3, ev.Count(e => e.Kind == TreeEventKind.HeroHit), "parado = os 3 acertam");
            Assert.IsFalse(f.Trails[0].Broken);
            Assert.GreaterOrEqual(spikes[0].Value, 0f);

            var g = new AncestralTreeFight(); _ev.Clear(); g.Force(TreeSkill.ErupcaoRaizes, 0f, 10f, _ev);
            // esquiva lateral logo depois do 1º espinho (t = 1,0 s)
            var ev2 = Run(g, 2.5f, t => t < 1.1f ? (0f, 10f) : (5f, 10f));
            Assert.IsTrue(g.Trails[0].Broken, "esquiva lateral quebra o rastreamento");
            Assert.IsTrue(ev2.Any(e => e.Kind == TreeEventKind.TrackingBroken));
            var s2 = ev2.Where(e => e.Kind == TreeEventKind.RootSpike).ToList();
            Assert.AreEqual(3, s2.Count);
            Assert.Greater(s2[2].Z, s2[1].Z, "segue reto para fora, não persegue");
            Assert.AreEqual(1, ev2.Count(e => e.Kind == TreeEventKind.HeroHit), "só o 1º acertou");
        }

        [Test]
        public void Folhas_ShardFieldsLastFiveSeconds()
        {
            var f = new AncestralTreeFight(); f.Force(TreeSkill.ChuvaFolhas, 0f, 9f, _ev);
            Assert.AreEqual(5, _ev.Count(e => e.Kind == TreeEventKind.LeafCircle));
            Assert.IsTrue(_ev.Where(e => e.Kind == TreeEventKind.LeafCircle).All(e => System.Math.Abs(e.Value - AncestralTreeFight.OverheadWarnSeconds) < 1e-4f), "aviso de 1,2 s");
            Run(f, AncestralTreeFight.OverheadWarnSeconds + 0.05f, t => (0f, 9f), inv: true);
            Assert.AreEqual(5, f.ShardFields.Count);
            Assert.IsTrue(f.InShardField(0f, 9f));
            Run(f, 4.8f, t => (12f, -12f));
            Assert.IsTrue(f.InShardField(0f, 9f), "ainda ativo antes de 5 s");
            var end = Run(f, 0.3f, t => (12f, -12f));
            Assert.AreEqual(0, f.ShardFields.Count, "some aos 5 s");
            Assert.AreEqual(5, end.Count(e => e.Kind == TreeEventKind.ShardFieldEnd));
            var g = new AncestralTreeFight(); _ev.Clear(); g.Force(TreeSkill.ChuvaFolhas, 0f, 9f, _ev);
            var hits = Run(g, 3f, t => t < 1.3f ? (12f, -12f) : (0f, 9f));
            Assert.Greater(hits.Count(e => e.Kind == TreeEventKind.HeroHit), 0, "pisar nos estilhaços corta");
        }

        [Test]
        public void Chamado_SoldiersAliveGiveMinus25PercentDamage()
        {
            var f = new AncestralTreeFight();
            int bark = f.ModifyDamage(1000);
            f.Force(TreeSkill.ChamadoClareira, 0f, 10f, _ev);
            var sp = _ev.Where(e => e.Kind == TreeEventKind.SoldierSpawn).ToList();
            Assert.That(sp.Count, Is.InRange(2, 3));
            Assert.IsTrue(f.Soldiers.Any(s => s.Archer) && f.Soldiers.Any(s => !s.Archer), "lanceiro + arqueiro");
            Assert.IsTrue(f.SoldierDefenseActive);
            Assert.AreEqual(System.Math.Round(bark * 0.75), f.ModifyDamage(1000), 1.0);
            foreach (var s in f.Soldiers.ToList()) f.DamageSoldier(s, 99999, _ev);
            Assert.IsFalse(f.SoldierDefenseActive);
            Assert.AreEqual(bark, f.ModifyDamage(1000));
        }

        [Test]
        public void Mare_TwoWavesAlternateDirection_PlateauOrJumpAvoids()
        {
            var f = new AncestralTreeFight(); f.Force(TreeSkill.MareRio, 0f, 0f, _ev);
            Assert.AreEqual(2, f.Waves.Count);
            Assert.AreEqual(-f.Waves[0].Dir, f.Waves[1].Dir, "direções alternadas");
            var ev = Run(f, 6f, t => (3f, 3f));
            Assert.AreEqual(2, ev.Count(e => e.Kind == TreeEventKind.WaveStart));
            Assert.AreEqual(2, ev.Count(e => e.Kind == TreeEventKind.HeroHit), "no chão: as 2 ondas acertam");
            Assert.AreEqual(TreeSkill.Nenhuma, f.Current);
            var g = new AncestralTreeFight(); _ev.Clear(); g.Force(TreeSkill.MareRio, 0f, 0f, _ev);
            Assert.AreEqual(0, Run(g, 6f, t => (3f, 3f), elevated: true).Count(e => e.Kind == TreeEventKind.HeroHit), "platô de raiz");
        }

        [Test]
        public void Acoite_TwoArcs_ThenBranchStuckThreeSecondsExposesTrunk()
        {
            var f = new AncestralTreeFight(); f.Force(TreeSkill.AcoiteGalhos, 0f, 8f, _ev);
            var ev = Run(f, 1.8f, t => (0f, 8f));
            Assert.AreEqual(2, ev.Count(e => e.Kind == TreeEventKind.BranchSweep), "baixo → diagonal");
            Assert.AreEqual(2, ev.Count(e => e.Kind == TreeEventKind.HeroHit));
            Assert.IsTrue(f.BranchStuck);
            Assert.AreEqual(AncestralTreeFight.ExposedMultiplier, f.DamageMultiplier(), 1e-4, "base exposta");
            Run(f, 2.85f, t => (0f, 8f), inv: true);
            Assert.IsTrue(f.BranchStuck, "ainda preso antes de 3 s");
            var free = Run(f, 0.2f, t => (0f, 8f), inv: true);
            Assert.IsFalse(f.BranchStuck);
            Assert.IsTrue(free.Any(e => e.Kind == TreeEventKind.BranchFree));
            Assert.AreEqual(AncestralTreeFight.BarkMultiplier, f.DamageMultiplier(), 1e-4, "fora da janela: casca");
        }

        [Test]
        public void Especial_At60And25_ThreePulses_CoreOpenFiveSeconds()
        {
            var f = new AncestralTreeFight();
            Assert.AreEqual(0, Run(f, 0.5f, t => (30f, 30f), inv: true, hp: 0.61f).Count(e => e.Kind == TreeEventKind.SpecialStart));
            var ev = Run(f, 20f, t => (30f, 30f), inv: true, hp: 0.60f);
            Assert.AreEqual(1, ev.Count(e => e.Kind == TreeEventKind.SpecialStart));
            Assert.AreEqual(3, ev.Count(e => e.Kind == TreeEventKind.Pulse), "3 pulsos");
            Assert.Greater(ev.Count(e => e.Kind == TreeEventKind.SpearImpact), 0, "lanças de vidro");
            Assert.IsTrue(ev.Any(e => e.Kind == TreeEventKind.WallClose));
            var open = ev.First(e => e.Kind == TreeEventKind.CoreOpen);
            Assert.AreEqual(5f, open.Value, 1e-4);
            Assert.AreEqual(1, f.SpecialsDone);

            var g = new AncestralTreeFight(); _ev.Clear();
            Run(g, 20f, t => (30f, 30f), inv: true, hp: 0.6f);
            Assert.IsTrue(g.CoreOpen || g.SpecialsDone == 1);
            var h = new AncestralTreeFight(); _ev.Clear();
            int k = 0; float coreT = 0f; bool sawOpen = false;
            for (; k < 60 * 30; k++)
            {
                _ev.Clear(); h.Tick(Dt, 30f, 30f, true, false, 0.6f, _ev);
                if (_ev.Any(e => e.Kind == TreeEventKind.CoreOpen)) sawOpen = true;
                if (sawOpen && h.CoreOpen) { coreT += Dt; Assert.AreEqual(AncestralTreeFight.CoreCritMultiplier, h.DamageMultiplier(), 1e-4, "crítico no cerne"); }
                if (sawOpen && !h.CoreOpen) break;
            }
            Assert.AreEqual(5f, coreT, 0.05f, "cerne aberto 5 s");
            Assert.AreEqual(0, Run(h, 10f, t => (30f, 30f), inv: true, hp: 0.4f).Count(e => e.Kind == TreeEventKind.SpecialStart), "entre 60 e 25 não repete");
            Assert.AreEqual(1, Run(h, 30f, t => (30f, 30f), inv: true, hp: 0.25f).Count(e => e.Kind == TreeEventKind.SpecialStart), "segundo Especial em 25%");
            Assert.AreEqual(2, h.SpecialsDone);
        }

        [Test]
        public void Revanche_BiggerTwoTrailsShieldedSoldiersNineSecondShardsFiveFasterPulses()
        {
            var n = new AncestralTreeFight(false); var r = new AncestralTreeFight(true);
            Assert.Greater(r.Scale, n.Scale, "visivelmente maior");
            _ev.Clear(); r.Force(TreeSkill.ErupcaoRaizes, 0f, 10f, _ev);
            Assert.AreEqual(2, _ev.Count(e => e.Kind == TreeEventKind.RootLine), "2 trilhas");
            _ev.Clear(); r.Force(TreeSkill.ChamadoClareira, 0f, 10f, _ev);
            Assert.IsTrue(r.Soldiers.All(s => s.Shielded && s.Scale > 1f), "soldados maiores com escudo");
            var s0 = r.Soldiers[0]; int hp0 = s0.Hp; r.DamageSoldier(s0, 100, _ev); Assert.AreEqual(hp0 - 50, s0.Hp, "escudo de vidro");
            Assert.AreEqual(9f, r.ShardLife); Assert.AreEqual(5f, n.ShardLife);
            Assert.AreEqual(5, r.PulseCount); Assert.AreEqual(3, n.PulseCount);
            Assert.Less(r.PulseEvery, n.PulseEvery, "pulsos mais rápidos");
            var r2 = new AncestralTreeFight(true);
            var ev = Run(r2, 25f, t => (30f, 30f), inv: true, hp: 0.6f);
            Assert.AreEqual(5, ev.Count(e => e.Kind == TreeEventKind.Pulse));
        }
    }
}
