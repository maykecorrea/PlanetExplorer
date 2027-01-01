using UnityEngine;

namespace PlanetDiscover.Presentation.ConstructionVfx
{
    /// <summary>
    /// Visual theme for the shared AAA Construction &amp; Upgrade VFX Rig across
    /// Planetary Conquest (ANU / Archon) and Terra Nova colony/module builds.
    /// </summary>
    public enum ConstructionVfxTheme
    {
        AnuGoldenCyan = 0,
        ArchonCrimsonViolet = 1,
        TerraNovaIndustrial = 2
    }

    /// <summary>
    /// Tuned URP ACES bloom-safe palette definitions for every layer of the
    /// Construction &amp; Upgrade VFX Rig. All HDR emissive channels are kept
    /// &gt; 1.2 on peak channels and capped &lt;= 3.8 to avoid bloom blowout.
    /// </summary>
    public readonly struct ConstructionVfxPalette
    {
        public readonly ConstructionVfxTheme Theme;

        // Layer 1: Volumetric smoke/dust plume (VFX_HangarForgeSmoke)
        public readonly Color SmokeShadowColor;
        public readonly Color SmokeLitColor;
        public readonly Color SmokeUnderGlowColor;

        // Layer 2: Electric welding lightning arcs (VFX_FractalLightningArc)
        public readonly Color LightningColor;
        public readonly Color LightningCoreColor;

        // Layer 3: Piercing volumetric god-ray fan crown
        public readonly Color GodRayTint;

        // Layer 4: Hot welding spark fountain &amp; rising embers
        public readonly Color SparkColor;
        public readonly Color SparkTipColor;

        // Layer 5: Modular scaffold cage (URP/Lit) &amp; energy dome ribs (VFX_EnergyFresnel)
        public readonly Color ScaffoldMetalColor;
        public readonly Color ScaffoldTrimEmission;
        public readonly Color DomeRibColor;
        public readonly Color DomeRibRimColor;

        // Layer 6: Spinning ground hazard/runic seal (VFX_GroundRuneDecal)
        public readonly Color GroundSealColor;
        public readonly Color GroundSealAccentColor;

        // Completion finale: expanding shockwave &amp; outward clearing dust
        public readonly Color ShockwaveColor;
        public readonly Color ShockwaveCoreColor;
        public readonly Color DustWaveColor;

        // Layer 7 &amp; finale dynamic lights (LDR normalized RGB for Unity Light.color)
        public readonly Color SustainedLightColor;
        public readonly Color FlashLightColor;

        public ConstructionVfxPalette(
            ConstructionVfxTheme theme,
            Color smokeShadowColor,
            Color smokeLitColor,
            Color smokeUnderGlowColor,
            Color lightningColor,
            Color lightningCoreColor,
            Color godRayTint,
            Color sparkColor,
            Color sparkTipColor,
            Color scaffoldMetalColor,
            Color scaffoldTrimEmission,
            Color domeRibColor,
            Color domeRibRimColor,
            Color groundSealColor,
            Color groundSealAccentColor,
            Color shockwaveColor,
            Color shockwaveCoreColor,
            Color dustWaveColor,
            Color sustainedLightColor,
            Color flashLightColor)
        {
            Theme = theme;
            SmokeShadowColor = smokeShadowColor;
            SmokeLitColor = smokeLitColor;
            SmokeUnderGlowColor = ClampHdr(smokeUnderGlowColor);
            LightningColor = ClampHdr(lightningColor);
            LightningCoreColor = ClampHdr(lightningCoreColor);
            GodRayTint = ClampHdr(godRayTint);
            SparkColor = ClampHdr(sparkColor);
            SparkTipColor = sparkTipColor;
            ScaffoldMetalColor = scaffoldMetalColor;
            ScaffoldTrimEmission = ClampHdr(scaffoldTrimEmission);
            DomeRibColor = ClampHdr(domeRibColor);
            DomeRibRimColor = ClampHdr(domeRibRimColor);
            GroundSealColor = ClampHdr(groundSealColor);
            GroundSealAccentColor = ClampHdr(groundSealAccentColor);
            ShockwaveColor = ClampHdr(shockwaveColor);
            ShockwaveCoreColor = ClampHdr(shockwaveCoreColor);
            DustWaveColor = dustWaveColor;
            SustainedLightColor = sustainedLightColor;
            FlashLightColor = flashLightColor;
        }

        public static readonly ConstructionVfxPalette AnuGoldenCyan = new ConstructionVfxPalette(
            theme: ConstructionVfxTheme.AnuGoldenCyan,
            smokeShadowColor: new Color(0.14f, 0.13f, 0.12f, 1.0f),
            smokeLitColor: new Color(0.49f, 0.46f, 0.40f, 1.0f),
            smokeUnderGlowColor: new Color(2.15f, 1.38f, 0.42f, 1.0f),
            lightningColor: new Color(0.45f, 1.52f, 2.85f, 1.0f),
            lightningCoreColor: new Color(2.95f, 3.55f, 3.75f, 1.0f),
            godRayTint: new Color(1.92f, 1.58f, 0.90f, 1.0f),
            sparkColor: new Color(3.40f, 2.28f, 0.78f, 1.0f),
            sparkTipColor: new Color(0.45f, 0.85f, 1.0f, 1.0f),
            scaffoldMetalColor: new Color(0.42f, 0.39f, 0.33f, 1.0f),
            scaffoldTrimEmission: new Color(0.42f, 1.68f, 2.35f, 1.0f),
            domeRibColor: new Color(0.30f, 1.24f, 2.15f, 1.0f),
            domeRibRimColor: new Color(1.95f, 3.05f, 3.60f, 1.0f),
            groundSealColor: new Color(1.98f, 1.46f, 0.44f, 1.0f),
            groundSealAccentColor: new Color(0.68f, 2.25f, 3.15f, 1.0f),
            shockwaveColor: new Color(1.85f, 1.48f, 0.56f, 1.0f),
            shockwaveCoreColor: new Color(2.85f, 3.45f, 3.72f, 1.0f),
            dustWaveColor: new Color(0.62f, 0.57f, 0.48f, 0.82f),
            sustainedLightColor: new Color(0.55f, 0.88f, 1.0f, 1.0f),
            flashLightColor: new Color(1.0f, 0.88f, 0.60f, 1.0f));

        public static readonly ConstructionVfxPalette ArchonCrimsonViolet = new ConstructionVfxPalette(
            theme: ConstructionVfxTheme.ArchonCrimsonViolet,
            smokeShadowColor: new Color(0.10f, 0.08f, 0.11f, 1.0f),
            smokeLitColor: new Color(0.36f, 0.28f, 0.35f, 1.0f),
            smokeUnderGlowColor: new Color(2.35f, 0.42f, 0.78f, 1.0f),
            lightningColor: new Color(1.78f, 0.42f, 2.68f, 1.0f),
            lightningCoreColor: new Color(3.55f, 2.18f, 3.70f, 1.0f),
            godRayTint: new Color(2.08f, 0.62f, 0.96f, 1.0f),
            sparkColor: new Color(3.60f, 1.12f, 1.48f, 1.0f),
            sparkTipColor: new Color(0.76f, 0.32f, 1.0f, 1.0f),
            scaffoldMetalColor: new Color(0.20f, 0.17f, 0.22f, 1.0f),
            scaffoldTrimEmission: new Color(2.18f, 0.36f, 0.72f, 1.0f),
            domeRibColor: new Color(1.58f, 0.30f, 1.92f, 1.0f),
            domeRibRimColor: new Color(3.45f, 1.38f, 2.65f, 1.0f),
            groundSealColor: new Color(2.25f, 0.38f, 0.62f, 1.0f),
            groundSealAccentColor: new Color(2.55f, 1.18f, 3.10f, 1.0f),
            shockwaveColor: new Color(2.20f, 0.44f, 0.95f, 1.0f),
            shockwaveCoreColor: new Color(3.55f, 1.95f, 3.25f, 1.0f),
            dustWaveColor: new Color(0.38f, 0.29f, 0.36f, 0.84f),
            sustainedLightColor: new Color(0.96f, 0.36f, 0.72f, 1.0f),
            flashLightColor: new Color(1.0f, 0.48f, 0.78f, 1.0f));

        public static readonly ConstructionVfxPalette TerraNovaIndustrial = new ConstructionVfxPalette(
            theme: ConstructionVfxTheme.TerraNovaIndustrial,
            smokeShadowColor: new Color(0.17f, 0.15f, 0.13f, 1.0f),
            smokeLitColor: new Color(0.56f, 0.51f, 0.44f, 1.0f),
            smokeUnderGlowColor: new Color(2.28f, 1.12f, 0.32f, 1.0f),
            lightningColor: new Color(0.58f, 1.65f, 2.75f, 1.0f),
            lightningCoreColor: new Color(3.42f, 3.58f, 3.76f, 1.0f),
            godRayTint: new Color(1.88f, 1.40f, 0.76f, 1.0f),
            sparkColor: new Color(3.65f, 1.82f, 0.50f, 1.0f),
            sparkTipColor: new Color(1.0f, 0.56f, 0.18f, 1.0f),
            scaffoldMetalColor: new Color(0.48f, 0.50f, 0.52f, 1.0f),
            scaffoldTrimEmission: new Color(2.35f, 1.32f, 0.26f, 1.0f),
            domeRibColor: new Color(0.34f, 1.32f, 1.98f, 1.0f),
            domeRibRimColor: new Color(2.85f, 2.28f, 1.18f, 1.0f),
            groundSealColor: new Color(2.15f, 1.38f, 0.32f, 1.0f),
            groundSealAccentColor: new Color(0.95f, 2.15f, 2.68f, 1.0f),
            shockwaveColor: new Color(2.12f, 1.42f, 0.42f, 1.0f),
            shockwaveCoreColor: new Color(3.38f, 3.22f, 2.68f, 1.0f),
            dustWaveColor: new Color(0.64f, 0.58f, 0.49f, 0.80f),
            sustainedLightColor: new Color(1.0f, 0.76f, 0.42f, 1.0f),
            flashLightColor: new Color(1.0f, 0.86f, 0.55f, 1.0f));

        public static ConstructionVfxPalette For(ConstructionVfxTheme theme)
        {
            switch (theme)
            {
                case ConstructionVfxTheme.ArchonCrimsonViolet:
                    return ArchonCrimsonViolet;
                case ConstructionVfxTheme.TerraNovaIndustrial:
                    return TerraNovaIndustrial;
                default:
                    return AnuGoldenCyan;
            }
        }

        private static Color ClampHdr(Color c)
        {
            return new Color(
                Mathf.Clamp(c.r, 0f, 3.8f),
                Mathf.Clamp(c.g, 0f, 3.8f),
                Mathf.Clamp(c.b, 0f, 3.8f),
                Mathf.Clamp01(c.a));
        }
    }
}
