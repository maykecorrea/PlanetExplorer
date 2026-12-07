using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    /// <summary>fx/colosso-power-aaa — VFX do Especial "Bolão de Luz" do Colosso: telegraph = área de dano, pool liberado, tempo.</summary>
    public sealed class ColossoPowerVfxTests
    {
        private ColossoPowerVfx _fx;

        [TearDown]
        public void TearDown() { if (_fx != null) Object.DestroyImmediate(_fx.gameObject); _fx = null; }

        private static int Detonate(CrabBossCombatBrain brain, ColossoPowerVfx fx, float hx, float hz, float dt = 1f / 30f)
        {
            int steps = 0;
            while (brain.ActiveLightOrb.IsActive && steps < 400)
            {
                brain.Tick(dt, hx, hz, 0f, 10, 6, out _);
                fx.Tick(brain.ActiveLightOrb, dt, new Vector3(hx, 0f, hz));
                steps++;
            }
            return steps;
        }

        [Test]
        public void Telegraph_Radius_Equals_Damage_Radius()
        {
            var brain = new CrabBossCombatBrain(6, 0f, 0f) { ElevationSampler = (x, z) => 0f };
            _fx = ColossoPowerVfx.Create(brain.SampleElevation);
            brain.TriggerSpecialLightOrb(2f, -6f);
            _fx.Tick(brain.ActiveLightOrb, 0.05f, Vector3.zero);
            Assert.AreEqual(ColossoPowerVfx.Phase.Charging, _fx.CurrentPhase);
            Assert.AreEqual(brain.ActiveLightOrb.RadiusMeters, _fx.TelegraphRadiusMeters, 1e-4f);
            Assert.AreEqual(CrabBossCombatBrain.SpecialOrbRadiusMeters, _fx.TelegraphRadiusMeters, 1e-4f);
            Assert.AreEqual(new Vector3(2f, 0f, -6f), _fx.Center);

            // borda exata: quem está a R-ε toma o dano, a R+ε esquiva (o que o jogador vê é o que vale)
            float R = _fx.TelegraphRadiusMeters;
            var inside = new CrabBossCombatBrain(6, 0f, 0f);
            inside.TriggerSpecialLightOrb(0f, 0f);
            CrabBossHitOutcome hitIn = null;
            for (int i = 0; i < 200 && hitIn == null; i++) inside.Tick(1f / 30f, R - 0.05f, 0f, 0f, 10, 6, out hitIn);
            Assert.IsNotNull(hitIn); Assert.Greater(hitIn.DamageDealt, 0);
            var outside = new CrabBossCombatBrain(6, 0f, 0f);
            outside.TriggerSpecialLightOrb(0f, 0f);
            CrabBossHitOutcome hitOut = null;
            for (int i = 0; i < 200 && hitOut == null; i++) outside.Tick(1f / 30f, R + 0.05f, 0f, 0f, 10, 6, out hitOut);
            Assert.IsNotNull(hitOut); Assert.AreEqual(0, hitOut.DamageDealt); Assert.IsTrue(hitOut.WasDodgedOutOfArea);

            // raio customizado também acompanha
            brain.ActiveLightOrb.IsActive = false;
            _fx.Tick(brain.ActiveLightOrb, 0.5f, Vector3.zero);
            _fx.Tick(brain.ActiveLightOrb, 0.5f, Vector3.zero);
            var zone = new CrabBossEnergyOrbZone { IsActive = true, RadiusMeters = 9.25f, TotalDelaySeconds = 2f, RemainingDelaySeconds = 2f };
            _fx.Tick(zone, 0.05f, Vector3.zero);
            Assert.AreEqual(9.25f, _fx.TelegraphRadiusMeters, 1e-4f);
            Assert.AreEqual(9.25f, ColossoPowerVfx.TelegraphRadiusFor(zone), 1e-4f);
        }

        [Test]
        public void Impact_Pool_Is_Released_And_Reused()
        {
            var brain = new CrabBossCombatBrain(6, 0f, 0f) { ElevationSampler = (x, z) => 0f };
            _fx = ColossoPowerVfx.Create(brain.SampleElevation);
            brain.TriggerSpecialLightOrb(0f, 3f);
            Detonate(brain, _fx, 0f, 3f);
            Assert.AreEqual(1, _fx.ImpactsActive, "impacto ativo após a detonação");
            Assert.AreEqual(1, _fx.ImpactsCreated);
            for (int i = 0; i < 60; i++) _fx.Tick(brain.ActiveLightOrb, 0.1f, Vector3.zero);
            Assert.AreEqual(0, _fx.ImpactsActive, "impacto devolvido ao pool");
            Assert.AreEqual(1, _fx.ImpactsPooled);

            brain.TriggerSpecialLightOrb(1f, 1f);
            Detonate(brain, _fx, 1f, 1f);
            Assert.AreEqual(1, _fx.ImpactsCreated, "segundo especial reaproveita o pool");
            Assert.AreEqual(1, _fx.ImpactsActive);
            Assert.AreEqual(0, _fx.ImpactsPooled);
            for (int i = 0; i < 60; i++) _fx.Tick(brain.ActiveLightOrb, 0.1f, Vector3.zero);
            Assert.AreEqual(0, _fx.ImpactsActive);
            Assert.AreEqual(1, _fx.ImpactsPooled);
            Assert.AreEqual(ColossoPowerVfx.Phase.Idle, _fx.CurrentPhase);
        }

        [Test]
        public void Shockwave_Outer_Radius_Equals_Damage_Radius()
        {
            Assert.AreEqual(1f, ColossoPowerVfx.ShockwaveOuterRadiusFactor, 1e-4f,
                "o anel de choque deve terminar exatamente no raio de dano (leitura honesta da área)");
            var brain = new CrabBossCombatBrain(6, 0f, 0f) { ElevationSampler = (x, z) => 0f };
            _fx = ColossoPowerVfx.Create(brain.SampleElevation);
            _fx.Burst(Vector3.zero, CrabBossCombatBrain.SpecialOrbRadiusMeters, Vector3.zero);
            var ring = _fx.transform.Find("Impact_0/ShockwaveRing");
            Assert.IsNotNull(ring, "anel de choque do impacto");
            // após Burst (Age=0) o raio externo ainda é o inicial (0.8); avança até o fim da expansão
            for (int i = 0; i < 20; i++) _fx.Tick(brain.ActiveLightOrb, 0.03f, Vector3.zero);
            float outer = Mathf.Max(ring.localScale.x, ring.localScale.z);
            Assert.LessOrEqual(outer, CrabBossCombatBrain.SpecialOrbRadiusMeters + 1e-3f,
                "raio externo do anel não pode passar do raio de dano");
        }

        [Test]
        public void Anticipation_Hold_Then_Single_Burst()
        {
            var brain = new CrabBossCombatBrain(6, 0f, 0f) { ElevationSampler = (x, z) => 0f };
            _fx = ColossoPowerVfx.Create(brain.SampleElevation);
            float antAt = -1f, burstAt = -1f; int bursts = 0, starts = 0;
            float elapsed = 0f;
            _fx.OnChargeStart += _ => starts++;
            _fx.OnAnticipation += _ => antAt = elapsed;
            _fx.OnBurst += _ => { bursts++; burstAt = elapsed; };
            brain.TriggerSpecialLightOrb(0f, 0f);
            const float dt = 1f / 60f;
            for (int i = 0; i < 400 && bursts == 0; i++)
            {
                brain.Tick(dt, 20f, 20f, 0f, 10, 6, out var outcome);
                elapsed += dt;
                _fx.Tick(brain.ActiveLightOrb, dt, new Vector3(20f, 0f, 20f));
                if (outcome != null && outcome.IsMassiveSpecialHit) _fx.NotifyGameplayImpact(_fx.Center, brain.ActiveLightOrb.RadiusMeters, Vector3.zero);
            }
            _fx.NotifyGameplayImpact(_fx.Center, 7.5f, Vector3.zero); // gancho do combate no mesmo instante: não duplica
            Assert.AreEqual(1, starts);
            Assert.AreEqual(1, bursts);
            Assert.Greater(antAt, 0f);
            float holdLen = burstAt - antAt;
            Assert.That(holdLen, Is.InRange(ColossoPowerVfx.AnticipationHoldSeconds - 0.04f, ColossoPowerVfx.AnticipationHoldSeconds + 0.04f));
            Assert.AreEqual(CrabBossCombatBrain.SpecialOrbDelaySeconds, burstAt, 0.04f, "estouro no instante exato da detonação do Brain");
        }

        [Test]
        public void Impact_Decal_And_Burst_Match_Damage_Radius()
        {
            float R = CrabBossCombatBrain.SpecialOrbRadiusMeters;
            var brain = new CrabBossCombatBrain(6, 0f, 0f) { ElevationSampler = (x, z) => 0f };
            _fx = ColossoPowerVfx.Create(brain.SampleElevation);
            _fx.Burst(Vector3.zero, R, Vector3.zero);
            var cracks = _fx.transform.Find("Impact_0/Decal_RadialCracks");
            Assert.IsNotNull(cracks, "decal de rachaduras");
            Assert.AreEqual(R * 2f, cracks.localScale.x, 1e-3f, "escala 2R: UV r=1 = raio de dano");
            Assert.AreEqual(R * 2f, cracks.localScale.z, 1e-3f);
            var burst = _fx.transform.Find("Impact_0/ImpactBurst");
            Assert.IsNotNull(burst, "quad do estouro");
            float peak = 0f;
            for (int i = 0; i < 20; i++)
            {
                _fx.Tick(brain.ActiveLightOrb, 0.03f, Vector3.zero);
                if (burst.gameObject.activeSelf) peak = Mathf.Max(peak, burst.localScale.x);
            }
            Assert.LessOrEqual(peak, R * 2f + 1e-3f, "o estouro não pode passar do diâmetro 2R (7,5 m de raio)");
            Assert.Greater(peak, R * 1.7f, "o estouro cresce até perto de 2R");
        }

        [Test]
        public void FlowArt_Slots_Are_Mapped_And_Sequence_Is_11b_Not_01()
        {
            Assert.AreEqual("colosso_impact_burst_prefull", ColossoPowerVfx.TexImpactBurstPrefull);
            Assert.AreEqual("colosso_impact_burst_small", ColossoPowerVfx.TexImpactBurstSmall);
            Assert.AreEqual("colosso_impact_burst_mid", ColossoPowerVfx.TexImpactBurstMid);
            Assert.AreEqual("colosso_impact_burst_full", ColossoPowerVfx.TexImpactBurstFull);
            Assert.AreEqual("colosso_telegraph_ring_outer", ColossoPowerVfx.TexTelegraphRingOuter);
            Assert.AreEqual("colosso_telegraph_ring_soft", ColossoPowerVfx.TexTelegraphRingSoft);
            Assert.AreEqual("colosso_telegraph_sigil_inner", ColossoPowerVfx.TexTelegraphSigilInner);
            Assert.AreEqual("colosso_telegraph_sigil_mid", ColossoPowerVfx.TexTelegraphSigilMid);
            Assert.AreEqual(0.55f, ColossoPowerVfx.BurstLifetimeSeconds, 1e-4f);
            // se os slots estiverem no Resources do projeto de teste, todos carregam
            int loaded = 0;
            foreach (var slot in ColossoPowerVfx.FlowArtSlots)
            {
                var tex = ColossoPowerVfx.LoadSlot(slot);
                if (tex != null) loaded++;
            }
            if (loaded > 0)
            {
                Assert.IsNotNull(ColossoPowerVfx.LoadSlot(ColossoPowerVfx.TexImpactBurstPrefull), "11b no slot prefull");
                Assert.IsNotNull(ColossoPowerVfx.LoadSlot(ColossoPowerVfx.TexImpactBurst), "alias impact_burst = 11b");
                Assert.IsNotNull(ColossoPowerVfx.LoadSlot(ColossoPowerVfx.TexImpactBurstSmall));
                Assert.IsNotNull(ColossoPowerVfx.LoadSlot(ColossoPowerVfx.TexImpactBurstMid));
                Assert.IsNotNull(ColossoPowerVfx.LoadSlot(ColossoPowerVfx.TexImpactBurstFull));
                Assert.IsNotNull(ColossoPowerVfx.LoadSlot(ColossoPowerVfx.TexTelegraphRingOuter), "1b ring bright");
                Assert.IsNotNull(ColossoPowerVfx.LoadSlot(ColossoPowerVfx.TexTelegraphRingSoft), "1b ring soft");
                Assert.IsNotNull(ColossoPowerVfx.LoadSlot(ColossoPowerVfx.TexTelegraphSigilInner), "1c sigil core");
                Assert.IsNotNull(ColossoPowerVfx.LoadSlot(ColossoPowerVfx.TexTelegraphSigilMid), "1c sigil detailed");
                Assert.GreaterOrEqual(loaded, 14, "sequência + 1b/1c + runas + rachaduras presentes");
            }
        }
    }
}
