using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Fase 1 AAA: horizonte aberto (borda baixa no lugar do paredão), camadas de profundidade e clima limpo.</summary>
    public class KharDunPhase1SkylineTests
    {
        [Test]
        public void LoweredRim_KeepsSeamBand_AndNeverRaises()
        {
            float w = KharDunPhase1SkylineRules.MapWidth, h = KharDunPhase1SkylineRules.MapHeight;
            Assert.AreEqual(3.3f, KharDunPhase1SkylineRules.LoweredOuterHeight(w + 0.5f, h * 0.5f, 3.3f), 1e-5f);
            Assert.AreEqual(9.0f, KharDunPhase1SkylineRules.LoweredOuterHeight(w * 0.5f, h * 0.5f, 9.0f), 1e-5f, "dentro do grid não muda");
            Assert.LessOrEqual(KharDunPhase1SkylineRules.LoweredOuterHeight(w * 0.5f, h + 6f, 12f), 5f, "o paredão da margem (6–16 m) desce");
            for (float s = 0f; s <= 90f; s += 3f)
            {
                float y = KharDunPhase1SkylineRules.LoweredOuterHeight(w * 0.5f, h + s, 40f);
                Assert.LessOrEqual(y, 40f);
                float low = KharDunPhase1SkylineRules.LoweredOuterHeight(-s, h * 0.3f, 0.5f);
                Assert.LessOrEqual(low, 0.5f + 1e-5f);
            }
        }

        [Test]
        public void LoweredRim_IsNoLongerAWall()
        {
            float w = KharDunPhase1SkylineRules.MapWidth, h = KharDunPhase1SkylineRules.MapHeight;
            for (float x = -80f; x <= w + 80f; x += 7f)
            {
                Assert.LessOrEqual(KharDunPhase1SkylineRules.LoweredOuterHeight(x, h + 30f, 46f), KharDunPhase1SkylineRules.RimMaxHeight + 1e-4f);
                Assert.LessOrEqual(KharDunPhase1SkylineRules.LoweredOuterHeight(x, h + 88f, 46f), 1.5f);
            }
        }

        [Test]
        public void Layers_RecedeWithMoreHazeAndParallax()
        {
            var L = KharDunPhase1SkylineRules.Layers;
            Assert.GreaterOrEqual(L.Length, 4);
            float corner = Mathf.Sqrt(Mathf.Pow(KharDunPhase1SkylineRules.MapWidth * 0.5f + 90f, 2f) + Mathf.Pow(KharDunPhase1SkylineRules.MapHeight * 0.5f + 90f, 2f));
            Assert.Greater(L[0].Radius, corner, "a 1ª camada fica além da planície");
            for (int i = 1; i < L.Length; i++)
            {
                Assert.Greater(L[i].Radius, L[i - 1].Radius);
                Assert.Greater(L[i].Haze, L[i - 1].Haze);
                Assert.Greater(L[i].Parallax, L[i - 1].Parallax);
                Assert.Greater(L[i].MaxHeight, L[i - 1].MaxHeight);
            }
            Assert.Less(L[L.Length - 1].Radius + 200f, KharDunPhase1SkylineRules.MinFarClip, "a última camada cabe no plano de corte");
        }

        [Test]
        public void LayerProfile_IsSeamless_AndVolcanoGlows()
        {
            foreach (var spec in KharDunPhase1SkylineRules.Layers)
            {
                float a = KharDunPhase1SkylineRules.LayerProfile01(spec, 0f, out _);
                float b = KharDunPhase1SkylineRules.LayerProfile01(spec, Mathf.PI * 2f, out _);
                Assert.AreEqual(a, b, 2e-3f, spec.Name);
                for (float t = 0f; t < 6.28f; t += 0.37f)
                {
                    float p = KharDunPhase1SkylineRules.LayerProfile01(spec, t, out _);
                    Assert.That(p, Is.InRange(0f, 1f));
                }
            }
            var far = KharDunPhase1SkylineRules.Layers[KharDunPhase1SkylineRules.Layers.Length - 1];
            float v = KharDunPhase1SkylineRules.LayerProfile01(far, KharDunPhase1SkylineRules.VolcanoAngle, out float ember);
            Assert.Greater(ember, 0.5f);
            Assert.Greater(v, 0.85f);
        }

        [Test]
        public void AtmosphereKeys_AreCleanNotDirty()
        {
            var k = KharDunPhase1SkylineRules.BuildAtmosphereKeys();
            Assert.AreEqual(5, k.Length);
            for (int i = 0; i < k.Length; i++)
            {
                if (i > 0) Assert.Greater(k[i].AxisValue, k[i - 1].AxisValue);
                Assert.GreaterOrEqual(k[i].Saturation, 0f, "sem dessaturar (cinza = sujo)");
                Assert.LessOrEqual(k[i].Contrast, 12f);
                Assert.LessOrEqual(k[i].Vignette, 0.2f);
                Assert.LessOrEqual(k[i].FogDensity, 0.003f);
                Assert.GreaterOrEqual(k[i].Lift.w, 0f, "sombras levantadas, não esmagadas");
                Assert.AreEqual(Color.white, k[i].ColorFilter);
                Assert.Greater(k[i].FogColor.grayscale, 0.55f, "névoa clara, não marrom-cinza escura");
                Assert.That(k[i].SunEuler.x, Is.InRange(30f, 50f));
            }
        }
    }
}
