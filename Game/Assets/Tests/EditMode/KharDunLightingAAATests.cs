using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Luz AAA da Fase 1: orçamento de luzes/sombras, flicker, pulso e pós por zona (contas puras).</summary>
    public class KharDunLightingAAATests
    {
        private static KharDunLightingProfile.BudgetInput L(float d, float prio = 1f, float cull = 40f, bool shadows = false, float shadowDist = 14f)
            => new KharDunLightingProfile.BudgetInput { Distance = d, Priority = prio, CullDistance = cull, AllowShadows = shadows, ShadowDistance = shadowDist };

        [Test]
        public void Budget_KeepsOnlyNearestWithinCap()
        {
            var lights = new List<KharDunLightingProfile.BudgetInput>();
            for (int i = 0; i < 20; i++) lights.Add(L(i + 1f));
            var a = new bool[20]; var s = new bool[20];
            int on = KharDunLightingProfile.SelectBudget(lights, 12, 1, a, s);
            Assert.AreEqual(12, on);
            for (int i = 0; i < 20; i++) Assert.AreEqual(i < 12, a[i], "luz " + i);
        }

        [Test]
        public void Budget_CullDistanceTurnsFarLightsOff()
        {
            var lights = new List<KharDunLightingProfile.BudgetInput> { L(5f), L(50f, 5f, 40f) };
            var a = new bool[2]; var s = new bool[2];
            KharDunLightingProfile.SelectBudget(lights, 12, 1, a, s);
            Assert.IsTrue(a[0]);
            Assert.IsFalse(a[1], "fora do alcance de corte nunca liga, mesmo com prioridade alta");
        }

        [Test]
        public void Budget_PriorityWinsOverSmallDistanceDifference()
        {
            // cristal decorativo a 6 m (prio 1) x fogueira a 10 m (prio 2,5): só cabe 1 -> a fogueira
            var lights = new List<KharDunLightingProfile.BudgetInput> { L(6f, 1f), L(10f, 2.5f) };
            var a = new bool[2]; var s = new bool[2];
            KharDunLightingProfile.SelectBudget(lights, 1, 1, a, s);
            Assert.IsFalse(a[0]);
            Assert.IsTrue(a[1]);
        }

        [Test]
        public void Budget_OnlyOneShadowedFire_AndOnlyWhenClose()
        {
            var lights = new List<KharDunLightingProfile.BudgetInput>
            {
                L(4f, 2.5f, 40f, true, 14f),   // fogueira perto -> sombra
                L(6f, 2.5f, 40f, true, 14f),   // 2ª fogueira perto -> sem sombra (orçamento = 1)
                L(20f, 2.5f, 40f, true, 14f),  // longe
                L(2f, 1f, 40f, false, 14f),    // cristal (sem sombra permitida)
            };
            var a = new bool[4]; var s = new bool[4];
            KharDunLightingProfile.SelectBudget(lights, 12, KharDunLightingProfile.MaxShadowedDesktop, a, s);
            Assert.IsTrue(s[0]);
            Assert.IsFalse(s[1]);
            Assert.IsFalse(s[2]);
            Assert.IsFalse(s[3]);
            int shadowed = 0;
            foreach (bool b in s) if (b) shadowed++;
            Assert.LessOrEqual(shadowed, KharDunLightingProfile.MaxShadowedDesktop);
        }

        [Test]
        public void Budget_NoShadowWhenNearestIsBeyondShadowDistance()
        {
            var lights = new List<KharDunLightingProfile.BudgetInput> { L(16f, 2.5f, 40f, true, 14f) };
            var a = new bool[1]; var s = new bool[1];
            KharDunLightingProfile.SelectBudget(lights, 12, 1, a, s);
            Assert.IsTrue(a[0]);
            Assert.IsFalse(s[0]);
        }

        [Test]
        public void FireFlicker_StaysSoft_NoStrobe()
        {
            float min = 9f, max = -9f, maxStep = 0f, prev = -1f;
            for (int i = 0; i < 6000; i++)
            {
                float t = i / 60f; // 100 s a 60 fps
                KharDunLightingProfile.FireFlicker(13.7f, t, false, out float im, out float rm, out float ember);
                min = Mathf.Min(min, im);
                max = Mathf.Max(max, im);
                if (prev >= 0f) maxStep = Mathf.Max(maxStep, Mathf.Abs(im - prev));
                prev = im;
                Assert.That(rm, Is.InRange(0.96f, 1.03f));
                Assert.That(ember, Is.InRange(0f, 1f));
            }
            Assert.GreaterOrEqual(min, 0.85f - 1e-4f);
            Assert.LessOrEqual(max, 1.15f + 1e-4f);
            Assert.Less(maxStep, 0.08f, "salto por quadro grande demais = pisca-pisca");
        }

        [Test]
        public void TorchFlicker_IsSmallerThanCampfire()
        {
            for (int i = 0; i < 3000; i++)
            {
                KharDunLightingProfile.FireFlicker(5.1f, i / 60f, true, out float im, out _, out _);
                Assert.That(im, Is.InRange(0.90f - 1e-4f, 1.06f + 1e-4f));
            }
        }

        [Test]
        public void CrystalPulse_FicaEntre0e1_ComoOShaderFacetado()
        {
            for (int i = 0; i < 2000; i++)
                Assert.That(KharDunLightingProfile.CrystalPulse(42f, i * 0.05f), Is.InRange(0f - 1e-4f, 1f + 1e-4f));
            // mesma fase que KharDunEnvLight / shader PD_KharDunCrystalFaceted
            var p = new Vector3(3f, 0f, 5f);
            float seed = KharDunLightingProfile.SeedFromPosition(p);
            Assert.AreEqual(KharDunEnvLight.CrystalPhase(p), seed, 1e-4f);
            Assert.AreEqual(KharDunEnvLight.CrystalPulse01(1.7f, p), KharDunLightingProfile.CrystalPulse(seed, 1.7f), 1e-4f);
        }

        [Test]
        public void SeedFromPosition_MatchesShaderFormula()
        {
            var p = new Vector3(12.3f, 5f, -44.1f);
            float expected = Mathf.Abs(p.x * 12.9898f + p.z * 78.233f) % 97f;
            Assert.AreEqual(expected, KharDunLightingProfile.SeedFromPosition(p), 1e-4f);
            Assert.That(KharDunLightingProfile.SeedFromPosition(p), Is.InRange(0f, 97f));
        }

        [Test]
        public void PostKeys_ZoneA_KeepsApprovedDayBloom()
        {
            var keys = KharDunLightingProfile.PostKeysFor(KharDunLightingProfile.Scene.A);
            var nave = KharDunLightingProfile.EvaluatePost(keys, 24f);
            Assert.AreEqual(1.48f, nave.BloomThreshold, 1e-4f);
            Assert.AreEqual(0.24f, nave.BloomIntensity, 1e-4f);
            Assert.AreEqual(0.44f, nave.BloomScatter, 1e-4f);
        }

        [Test]
        public void PostKeys_AreSortedAndCavesBloomLowerThreshold()
        {
            foreach (KharDunLightingProfile.Scene sc in System.Enum.GetValues(typeof(KharDunLightingProfile.Scene)))
            {
                var keys = KharDunLightingProfile.PostKeysFor(sc);
                Assert.IsNotEmpty(keys);
                for (int i = 1; i < keys.Length; i++) Assert.Greater(keys[i].AxisValue, keys[i - 1].AxisValue, sc.ToString());
                foreach (var k in keys)
                {
                    Assert.That(k.BloomThreshold, Is.InRange(0.95f, 1.5f), "limiar muito baixo estoura o chão");
                    Assert.That(k.BloomIntensity, Is.InRange(0.1f, 0.5f));
                    Assert.That(k.BloomScatter, Is.InRange(0f, 1f));
                }
            }
            var a = KharDunLightingProfile.PostKeysFor(KharDunLightingProfile.Scene.A)[0];
            var b = KharDunLightingProfile.PostKeysFor(KharDunLightingProfile.Scene.B)[0];
            var boss = KharDunLightingProfile.PostKeysFor(KharDunLightingProfile.Scene.C)[0];
            Assert.Less(b.BloomThreshold, a.BloomThreshold);
            Assert.LessOrEqual(boss.BloomThreshold, b.BloomThreshold);
        }

        [Test]
        public void EvaluatePost_IsContinuousBetweenKeys()
        {
            var keys = KharDunLightingProfile.PostKeysFor(KharDunLightingProfile.Scene.C);
            float prev = KharDunLightingProfile.EvaluatePost(keys, 0f).BloomThreshold;
            for (float x = 0.25f; x < 100f; x += 0.25f)
            {
                float v = KharDunLightingProfile.EvaluatePost(keys, x).BloomThreshold;
                Assert.Less(Mathf.Abs(v - prev), 0.02f, "degrau no pós em x = " + x);
                prev = v;
            }
        }

        [Test]
        public void LanternLitCave_PreservesApprovedAtmosphere()
        {
            var k = new KharDunAtmosphereKey
            {
                AmbientSky = new Color(0.3f, 0.3f, 0.4f), AmbientEquator = new Color(0.2f, 0.2f, 0.3f), AmbientGround = new Color(0.1f, 0.1f, 0.1f),
                SunIntensity = 0.6f, PostExposure = 0.4f
            };
            var d = KharDunLightingProfile.LanternLitCaveKey(k);
            Assert.AreEqual(k.AmbientSky, d.AmbientSky);
            Assert.AreEqual(k.AmbientEquator, d.AmbientEquator);
            Assert.AreEqual(k.AmbientGround, d.AmbientGround);
            Assert.AreEqual(k.SunIntensity, d.SunIntensity);
            Assert.AreEqual(k.PostExposure, d.PostExposure);
        }

        [Test]
        public void Presets_RespectLightPollutionRules()
        {
            Assert.IsFalse(KharDunLightingProfile.Crystal.AllowShadows, "cristal nunca faz sombra");
            Assert.IsFalse(KharDunLightingProfile.MagmaBounce.AllowShadows);
            Assert.That(KharDunLightingProfile.Crystal.Range, Is.InRange(8f, 14f), "06/12: luz de cristal alcança monstro a 6–10 m (antes ≤ 6 só lambia o chão)");
            Assert.That(KharDunLightingProfile.CaveLantern.Range, Is.InRange(7f, 11f), "06/12: a poça da lanterna chega no monstro ao lado (antes 3,5–5 m)");
            Assert.That(KharDunLightingProfile.CaveLantern.Intensity, Is.InRange(10.0f, 24.0f), "intensidade de poça visível a 2 m do chão, sem estourar");
            Assert.Greater(KharDunLightingProfile.CaveLantern.Color.r, KharDunLightingProfile.CaveLantern.Color.g);
            Assert.Greater(KharDunLightingProfile.CaveLantern.Color.g, KharDunLightingProfile.CaveLantern.Color.b + 0.15f, "cor ~2200K, quente");
            Assert.AreEqual(KharDunEnvLight.Mode.Torch, KharDunLightingProfile.CaveLantern.Mode);
            Assert.LessOrEqual(KharDunLightingProfile.MaxShadowedDesktop, 2);
            Assert.LessOrEqual(KharDunLightingProfile.MaxMagmaBounceLights, 4);
            Assert.GreaterOrEqual(KharDunLightingProfile.LanternSpacing, 8f);
        }

        [Test]
        public void Hex_ParsesColors()
        {
            var c = KharDunLightingProfile.Hex(0xFFA65C);
            Assert.AreEqual(1f, c.r, 1e-4f);
            Assert.AreEqual(0xA6 / 255f, c.g, 1e-4f);
            Assert.AreEqual(0x5C / 255f, c.b, 1e-4f);
        }
    }
}
