using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Perfil visual ENCANTADO (Ori/Trine): limites de pós, luz e névoa.</summary>
    public class EnchantedLookRulesTests
    {
        [Test]
        public void Bloom_OnlyEmissiveHdrPassesThreshold_AndIntensityIsCapped()
        {
            Assert.GreaterOrEqual(EnchantedLookRules.BloomThreshold(0.80f), 1.10f);
            Assert.AreEqual(1.48f, EnchantedLookRules.BloomThreshold(1.48f), 1e-5f);
            Assert.LessOrEqual(EnchantedLookRules.BloomIntensity(0.72f), 0.30f);
            Assert.LessOrEqual(EnchantedLookRules.BloomScatter(0.9f), 0.60f);
            Assert.GreaterOrEqual(EnchantedLookRules.CaveBloomThreshold, EnchantedLookRules.BloomThresholdMin);
            Assert.GreaterOrEqual(EnchantedLookRules.OpenBloomThreshold, EnchantedLookRules.BloomThresholdMin);
        }

        [Test]
        public void Grading_IsModerate_NotForced()
        {
            Assert.AreEqual(8f, EnchantedLookRules.Saturation(15f), 1e-5f);
            Assert.AreEqual(-6f, EnchantedLookRules.Saturation(-28f), 1e-5f);
            Assert.AreEqual(8f, EnchantedLookRules.Contrast(24f), 1e-5f);
            Assert.AreEqual(0.20f, EnchantedLookRules.Vignette(0.54f), 1e-5f);
            Assert.AreEqual(-0.10f, EnchantedLookRules.PostExposure(-0.30f), 1e-5f);
            Assert.LessOrEqual(EnchantedLookRules.ChromaticAberration(0.12f), 0.04f);
        }

        [Test]
        public void SplitToning_IsSoftenedTowardNeutral()
        {
            var c = EnchantedLookRules.SplitTone(new Color(1f, 0.86f, 0.66f, 1f));
            Assert.Less(Mathf.Abs(c.r - 0.5f), 0.2f);
            Assert.AreEqual(EnchantedLookRules.SplitNeutral, EnchantedLookRules.SplitTone(EnchantedLookRules.SplitNeutral));
        }

        [Test]
        public void CaveAmbient_IsNeverBlack_AndKeepsMagicHue()
        {
            var lifted = EnchantedLookRules.AmbientFloor(new Color(0.012f, 0.015f, 0.022f), EnchantedLookRules.CaveAmbientSky, 0.10f);
            Assert.GreaterOrEqual(EnchantedLookRules.Luminance(lifted), 0.099f);
            Assert.Greater(lifted.b, lifted.r); // violeta/ciano, não cinza
            Assert.GreaterOrEqual(EnchantedLookRules.Luminance(EnchantedLookRules.CaveAmbientSky), 0.10f);
            var bright = new Color(0.5f, 0.5f, 0.5f);
            Assert.AreEqual(bright, EnchantedLookRules.AmbientFloor(bright, Color.blue, 0.10f));
        }

        [Test]
        public void TameZoneKey_ClampsForcedValues_AndSoftShadows()
        {
            var k = new KharDunAtmosphereKey
            {
                SunColor = new Color(0.8f, 0.8f, 1f), SunShadowStrength = 0.92f,
                AmbientSky = new Color(0.04f, 0.05f, 0.08f), AmbientEquator = new Color(0.03f, 0.03f, 0.05f), AmbientGround = new Color(0.01f, 0.01f, 0.02f),
                FogDensity = 0.022f, PostExposure = -0.3f, Saturation = -28f, Contrast = 24f, ColorFilter = new Color(0.84f, 0.88f, 0.96f), Vignette = 0.54f,
                GradeEnabled = true, SplitShadows = new Color(0.24f, 0.22f, 0.44f), SplitHighlights = new Color(0.88f, 0.98f, 0.84f),
                SplitBalance = -15f, Lift = new Vector4(0.9f, 1f, 1.1f, -0.1f), Gamma = Vector4.one, Gain = Vector4.one
            };
            var t = EnchantedLookRules.Tame(k);
            Assert.LessOrEqual(t.SunShadowStrength, 0.75f);
            Assert.LessOrEqual(t.FogDensity, EnchantedLookRules.FogDensityMax);
            Assert.LessOrEqual(t.Contrast, 8f);
            Assert.GreaterOrEqual(t.Saturation, -6f);
            Assert.LessOrEqual(t.Vignette, 0.20f);
            Assert.GreaterOrEqual(EnchantedLookRules.Luminance(t.AmbientSky), 0.099f);
            Assert.AreEqual(-10f, t.SplitBalance, 1e-5f);
            Assert.AreEqual(-0.05f, t.Lift.w, 1e-5f);
        }

        [Test]
        public void TamePostKey_RaisesCaveThreshold_AndCapsBloom()
        {
            var pk = new KharDunLightingProfile.PostKey { BloomThreshold = 0.92f, BloomIntensity = 0.42f, BloomScatter = 0.64f, BloomTint = Color.white };
            var t = EnchantedLookRules.Tame(pk);
            Assert.GreaterOrEqual(t.BloomThreshold, 1.10f);
            Assert.LessOrEqual(t.BloomIntensity, 0.30f);
            Assert.LessOrEqual(t.BloomScatter, 0.60f);
        }

        [Test]
        public void WarmKey_KeepsEnergy_AndAccentLightsAreCalmer()
        {
            var c = new Color(0.8f, 0.85f, 1f);
            var w = EnchantedLookRules.WarmKey(c);
            Assert.AreEqual(EnchantedLookRules.Luminance(c), EnchantedLookRules.Luminance(w), 0.01f);
            Assert.Less(w.b, c.b);
            Assert.Less(EnchantedLookRules.AccentLight(72f, 1.1f), 72f * 1.1f * 0.6f);
            Assert.AreEqual(72f * EnchantedLookRules.EnvironmentAccentLightScale, EnchantedLookRules.AccentLight(72f, 1f), 1e-4f);
        }
            [Test]
        public void MagicEmission_LiftsDimMagicAboveBloomThreshold_KeepsHueAndDarkUntouched()
        {
            var dim = new Color(0.28f, 0.86f, 1.0f, 1f) * 0.6f;
            var up = EnchantedLookRules.MagicEmission(dim);
            Assert.GreaterOrEqual(EnchantedLookRules.Luminance(up), EnchantedLookRules.MagicLuminanceMin);
            Assert.AreEqual(dim.g / dim.b, up.g / up.b, 1e-4f);
            var hot = new Color(3f, 2f, 1f, 1f);
            Assert.AreEqual(hot, EnchantedLookRules.MagicEmission(hot));
            Assert.AreEqual(Color.black, EnchantedLookRules.MagicEmission(Color.black));
        }

        [Test]
        public void MagicEmissionPower_RaisesVfxPowerOnlyWhenNeeded_AndRespectsShaderRange()
        {
            var cyan = new Color(0.28f, 0.85f, 1.0f, 1f);
            float p = EnchantedLookRules.MagicEmissionPower(cyan, 1.2f);
            Assert.GreaterOrEqual(EnchantedLookRules.Luminance(cyan) * EnchantedLookRules.VfxPatternAverage * p, EnchantedLookRules.MagicLuminanceMin);
            Assert.AreEqual(4f, EnchantedLookRules.MagicEmissionPower(cyan, 4f), 1e-5f);
            Assert.AreEqual(0f, EnchantedLookRules.MagicEmissionPower(cyan, 0f), 1e-5f);
            Assert.LessOrEqual(EnchantedLookRules.MagicEmissionPower(new Color(0.06f, 0.06f, 0.06f), 1f), EnchantedLookRules.VfxEmissionPowerMax);
        }

        [Test]
        public void MagicAdditive_LootBeamCoreBlooms_AlphaUnchanged()
        {
            var c = EnchantedLookRules.MagicAdditive(new Color(0.30f, 0.80f, 1.00f, 0.11f), 0.11f);
            Assert.AreEqual(0.11f, c.a, 1e-5f);
            Assert.GreaterOrEqual(EnchantedLookRules.Luminance(c) * 0.11f, EnchantedLookRules.AdditiveBeamAddedLuminance - 1e-3f);
            Assert.AreEqual(0.6f, EnchantedLookRules.EnvironmentLightScale, 1e-5f);
        }
    }
}
