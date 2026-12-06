using PlanetDiscover.Core.Dream;
using UnityEngine;

namespace PlanetDiscover.Presentation.Dream
{
    /// <summary>
    /// Direção de cor por fase (passe de arte 2): faixa de valor real (pretos profundos, meios-tons, poucos highlights)
    /// e UMA cor complementar de acento.
    ///  · Errante  — violeta/azul com acento dourado.
    ///  · Lúcido   — ciano/turquesa com prata.
    ///  · Pesadelo — carmesim escuro e preto com acentos verde-doentio/âmbar (sem lavar a tela de vermelho).
    /// Tudo do sonho lê daqui: materiais, céu, névoa, luzes (lua, regiões, rim/fill do herói) e pós-processo.
    /// </summary>
    public sealed class DreamPalette
    {
        public string Name;
        // superfícies (albedo base, topo, veia HDR)
        public Color Stone, StoneTop, StoneVein, Warm, WarmTop, WarmVein, Sea, SeaTop, SeaVein, Coc, CocTop, CocVein;
        public Color Metal, MetalTop, Edge, Porcelain, Wall, WallTop, Door, Book1, Book2, Book3, Pages, Pearl, Shadow, ShadowVein, Bridge;
        public float VeinAmount = 0.3f, Irid = 0.25f;
        // véus e partículas (HDR)
        public Color VeilAccent, VeilCool, VeilSoft, VeilPortal, VeilWater, VeilFissure, VeilWhale, VeilJelly, MoteAccent, MoteCool, MoteSoft, MoteWater, MoteAsh;
        // céu
        public Color SkyTop, SkyHorizon, SkyBottom, NebA, NebB, MoonDisc, Iris, Ring, Aurora, SkyFissure;
        public float NebulaAmount = 1f;
        // luz e atmosfera
        public Color MoonLight, AmbSky, AmbEquator, AmbGround, Fog, FogLow, FogMid, FogHigh, Shaft, Rim, Fill, RegionTint;
        public float MoonIntensity = 1.2f, FogDensity = 0.0026f, RimIntensity = 2.2f, FillIntensity = 0.9f, RimRange = 7.5f, FillRange = 9f, CompanionRimIntensity = 0f, CompanionFillIntensity = 0f, RegionTintK = 0.3f, RegionIntensityK = 1f, ShaftIntensity = 0.3f;
        // pós
        public float Exposure, Contrast = 22f, Saturation, BloomIntensity = 0.65f, Vignette = 0.32f, Chroma = 0.08f;
        public Color ColorFilter = Color.white, SplitShadows, SplitHighlights, BloomTint = Color.white, VignetteColor = Color.black;

        public static DreamPalette For(DreamTier tier) => tier == DreamTier.Pesadelo ? Pesadelo() : tier == DreamTier.Lucido ? Lucido() : Errante();

        private static Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);

        public static DreamPalette Errante() => new DreamPalette
        {
            Name = "Errante",
            Stone = C(0.19f, 0.18f, 0.34f), StoneTop = C(0.34f, 0.36f, 0.60f), StoneVein = C(2.2f, 1.5f, 0.5f),
            Warm = C(0.30f, 0.23f, 0.36f), WarmTop = C(0.55f, 0.46f, 0.55f), WarmVein = C(2.4f, 1.6f, 0.5f),
            Sea = C(0.12f, 0.18f, 0.36f), SeaTop = C(0.28f, 0.40f, 0.64f), SeaVein = C(0.6f, 1.2f, 2.4f),
            Coc = C(0.22f, 0.17f, 0.40f), CocTop = C(0.42f, 0.34f, 0.64f), CocVein = C(2.2f, 1.5f, 0.6f),
            Metal = C(0.80f, 0.58f, 0.26f), MetalTop = C(1.0f, 0.80f, 0.48f), Edge = C(1.6f, 1.1f, 0.45f),
            Porcelain = C(0.70f, 0.70f, 0.84f), Wall = C(0.24f, 0.21f, 0.42f), WallTop = C(0.40f, 0.36f, 0.62f), Door = C(0.26f, 0.15f, 0.14f),
            Book1 = C(0.12f, 0.12f, 0.34f), Book2 = C(0.30f, 0.10f, 0.22f), Book3 = C(0.08f, 0.20f, 0.26f), Pages = C(0.80f, 0.75f, 0.66f),
            Pearl = C(0.66f, 0.66f, 0.84f), Shadow = C(0.07f, 0.05f, 0.11f), ShadowVein = C(1.6f, 0.9f, 2.2f), Bridge = C(0.86f, 0.74f, 0.52f),
            VeinAmount = 0.32f, Irid = 0.22f,
            VeilAccent = C(1.5f, 1.05f, 0.40f), VeilCool = C(0.45f, 0.65f, 1.6f), VeilSoft = C(0.8f, 0.5f, 1.5f), VeilPortal = C(0.9f, 0.6f, 1.8f),
            VeilWater = C(0.30f, 0.60f, 1.40f), VeilFissure = C(1.3f, 0.5f, 2.2f), VeilWhale = C(0.4f, 0.55f, 1.3f), VeilJelly = C(0.9f, 0.6f, 1.5f),
            MoteAccent = C(2.2f, 1.5f, 0.6f), MoteCool = C(0.6f, 0.9f, 2.4f), MoteSoft = C(1.4f, 0.8f, 2.2f), MoteWater = C(0.6f, 1.2f, 2.2f, 0.8f), MoteAsh = C(1.2f, 0.9f, 1.6f),
            SkyTop = C(0.006f, 0.006f, 0.03f), SkyHorizon = C(0.20f, 0.15f, 0.40f), SkyBottom = C(0.01f, 0.01f, 0.04f),
            NebA = C(0.22f, 0.32f, 0.95f), NebB = C(0.55f, 0.28f, 0.85f), MoonDisc = C(1.0f, 0.92f, 0.78f), Iris = C(0.95f, 0.68f, 0.28f),
            Ring = C(1.0f, 0.80f, 0.45f), Aurora = C(0.35f, 0.50f, 1.0f), SkyFissure = C(0.85f, 0.45f, 1.0f),
            MoonLight = C(0.72f, 0.74f, 1.0f), MoonIntensity = 1.25f,
            AmbSky = C(0.22f, 0.22f, 0.42f), AmbEquator = C(0.15f, 0.13f, 0.27f), AmbGround = C(0.04f, 0.03f, 0.07f),
            Fog = C(0.07f, 0.06f, 0.16f), FogDensity = 0.0024f, FogLow = C(0.10f, 0.08f, 0.22f), FogMid = C(0.22f, 0.19f, 0.40f), FogHigh = C(0.35f, 0.30f, 0.55f),
            Shaft = C(1.0f, 0.82f, 0.52f), ShaftIntensity = 0.28f, Rim = C(1.0f, 0.80f, 0.45f), RimIntensity = 11f, Fill = C(0.50f, 0.56f, 1.0f), FillIntensity = 6f,
            RegionTint = C(0.9f, 0.8f, 1.0f), RegionTintK = 0.25f, RegionIntensityK = 0.9f,
            Exposure = 0.05f, Contrast = 22f, Saturation = 0f, BloomIntensity = 0.6f, BloomTint = C(1f, 0.88f, 0.72f),
            SplitShadows = C(0.32f, 0.28f, 0.70f), SplitHighlights = C(1.0f, 0.82f, 0.50f), VignetteColor = C(0.02f, 0.01f, 0.06f), Vignette = 0.32f, Chroma = 0.08f,
        };

        public static DreamPalette Lucido() => new DreamPalette
        {
            Name = "Lucido",
            Stone = C(0.10f, 0.20f, 0.24f), StoneTop = C(0.22f, 0.42f, 0.44f), StoneVein = C(0.7f, 2.0f, 2.2f),
            Warm = C(0.15f, 0.23f, 0.25f), WarmTop = C(0.32f, 0.46f, 0.45f), WarmVein = C(1.6f, 1.8f, 1.9f),
            Sea = C(0.06f, 0.19f, 0.25f), SeaTop = C(0.18f, 0.44f, 0.50f), SeaVein = C(0.4f, 1.8f, 2.2f),
            Coc = C(0.11f, 0.19f, 0.25f), CocTop = C(0.28f, 0.44f, 0.50f), CocVein = C(1.5f, 1.9f, 2.0f),
            Metal = C(0.68f, 0.74f, 0.78f), MetalTop = C(0.90f, 0.95f, 1.0f), Edge = C(1.2f, 1.6f, 1.7f),
            Porcelain = C(0.70f, 0.80f, 0.82f), Wall = C(0.12f, 0.24f, 0.28f), WallTop = C(0.24f, 0.40f, 0.44f), Door = C(0.11f, 0.15f, 0.17f),
            Book1 = C(0.05f, 0.17f, 0.21f), Book2 = C(0.09f, 0.10f, 0.18f), Book3 = C(0.17f, 0.23f, 0.25f), Pages = C(0.78f, 0.82f, 0.80f),
            Pearl = C(0.68f, 0.82f, 0.84f), Shadow = C(0.035f, 0.07f, 0.09f), ShadowVein = C(0.5f, 1.6f, 1.9f), Bridge = C(0.70f, 0.82f, 0.84f),
            VeinAmount = 0.32f, Irid = 0.25f,
            VeilAccent = C(1.2f, 1.4f, 1.5f), VeilCool = C(0.30f, 1.2f, 1.4f), VeilSoft = C(0.40f, 1.0f, 1.2f), VeilPortal = C(0.5f, 1.3f, 1.5f),
            VeilWater = C(0.25f, 0.9f, 1.2f), VeilFissure = C(0.9f, 0.5f, 1.6f), VeilWhale = C(0.35f, 0.9f, 1.1f), VeilJelly = C(0.5f, 1.1f, 1.3f),
            MoteAccent = C(1.7f, 1.9f, 2.0f), MoteCool = C(0.5f, 1.9f, 2.2f), MoteSoft = C(0.8f, 1.6f, 1.9f), MoteWater = C(0.5f, 1.5f, 1.9f, 0.8f), MoteAsh = C(1.2f, 1.4f, 1.5f),
            SkyTop = C(0.003f, 0.012f, 0.02f), SkyHorizon = C(0.07f, 0.28f, 0.34f), SkyBottom = C(0.005f, 0.02f, 0.03f),
            NebA = C(0.12f, 0.65f, 0.75f), NebB = C(0.45f, 0.70f, 0.85f), MoonDisc = C(0.88f, 0.96f, 1.0f), Iris = C(0.40f, 0.95f, 1.0f),
            Ring = C(0.85f, 0.92f, 1.0f), Aurora = C(0.30f, 1.0f, 0.85f), SkyFissure = C(0.75f, 0.55f, 1.0f),
            MoonLight = C(0.70f, 0.92f, 1.0f), MoonIntensity = 1.3f,
            AmbSky = C(0.13f, 0.25f, 0.29f), AmbEquator = C(0.09f, 0.16f, 0.18f), AmbGround = C(0.02f, 0.04f, 0.05f),
            Fog = C(0.03f, 0.10f, 0.12f), FogDensity = 0.0022f, FogLow = C(0.05f, 0.15f, 0.18f), FogMid = C(0.15f, 0.33f, 0.37f), FogHigh = C(0.30f, 0.48f, 0.52f),
            Shaft = C(0.78f, 0.96f, 1.0f), ShaftIntensity = 0.3f, Rim = C(0.85f, 0.95f, 1.0f), RimIntensity = 10f, Fill = C(0.40f, 0.90f, 0.90f), FillIntensity = 5.5f,
            RegionTint = C(0.6f, 1.0f, 1.0f), RegionTintK = 0.5f, RegionIntensityK = 0.9f,
            Exposure = 0.05f, Contrast = 22f, Saturation = -2f, BloomIntensity = 0.6f, BloomTint = C(0.85f, 1f, 1f),
            SplitShadows = C(0.18f, 0.48f, 0.55f), SplitHighlights = C(0.90f, 0.95f, 1.0f), VignetteColor = C(0.0f, 0.03f, 0.04f), Vignette = 0.3f, Chroma = 0.06f,
        };

        public static DreamPalette Pesadelo() => new DreamPalette
        {
            Name = "Pesadelo",
            Stone = C(0.11f, 0.06f, 0.065f), StoneTop = C(0.28f, 0.10f, 0.10f), StoneVein = C(0.9f, 2.2f, 0.3f),
            Warm = C(0.07f, 0.05f, 0.045f), WarmTop = C(0.15f, 0.10f, 0.085f), WarmVein = C(2.2f, 1.1f, 0.2f),
            Sea = C(0.08f, 0.06f, 0.065f), SeaTop = C(0.20f, 0.09f, 0.09f), SeaVein = C(0.9f, 2.2f, 0.3f),
            Coc = C(0.10f, 0.03f, 0.04f), CocTop = C(0.28f, 0.05f, 0.07f), CocVein = C(2.2f, 1.1f, 0.2f),
            Metal = C(0.32f, 0.22f, 0.12f), MetalTop = C(0.45f, 0.30f, 0.15f), Edge = C(1.8f, 0.9f, 0.2f),
            Porcelain = C(0.30f, 0.24f, 0.24f), Wall = C(0.15f, 0.07f, 0.075f), WallTop = C(0.27f, 0.11f, 0.11f), Door = C(0.13f, 0.06f, 0.05f),
            Book1 = C(0.20f, 0.03f, 0.04f), Book2 = C(0.08f, 0.08f, 0.09f), Book3 = C(0.08f, 0.12f, 0.04f), Pages = C(0.42f, 0.36f, 0.28f),
            Pearl = C(0.30f, 0.26f, 0.26f), Shadow = C(0.06f, 0.035f, 0.04f), ShadowVein = C(0.9f, 2.2f, 0.3f), Bridge = C(0.30f, 0.16f, 0.10f),
            VeinAmount = 0.38f, Irid = 0.12f,
            VeilAccent = C(1.6f, 0.8f, 0.15f), VeilCool = C(0.5f, 1.4f, 0.25f), VeilSoft = C(0.55f, 0.10f, 0.12f), VeilPortal = C(0.75f, 0.14f, 0.2f),
            VeilWater = C(0.28f, 0.08f, 0.09f), VeilFissure = C(0.45f, 1.2f, 0.22f), VeilWhale = C(0.35f, 0.12f, 0.15f), VeilJelly = C(0.9f, 0.4f, 0.12f),
            MoteAccent = C(2.2f, 1.1f, 0.25f), MoteCool = C(0.8f, 2.0f, 0.3f), MoteSoft = C(1.6f, 0.3f, 0.3f), MoteWater = C(0.8f, 0.3f, 0.2f, 0.8f), MoteAsh = C(0.9f, 0.7f, 0.5f),
            SkyTop = C(0.016f, 0.006f, 0.01f), SkyHorizon = C(0.15f, 0.05f, 0.05f), SkyBottom = C(0.035f, 0.014f, 0.016f),
            NebA = C(0.62f, 0.13f, 0.11f), NebB = C(0.22f, 0.32f, 0.05f), MoonDisc = C(1.0f, 0.55f, 0.25f), Iris = C(0.6f, 1.0f, 0.2f),
            Ring = C(0.9f, 0.45f, 0.1f), Aurora = C(0.35f, 0.8f, 0.12f), SkyFissure = C(0.65f, 1.3f, 0.25f), NebulaAmount = 1.0f,
            MoonLight = C(0.86f, 0.64f, 0.60f), MoonIntensity = 1.15f,
            AmbSky = C(0.15f, 0.10f, 0.11f), AmbEquator = C(0.11f, 0.065f, 0.06f), AmbGround = C(0.03f, 0.014f, 0.014f),
            Fog = C(0.075f, 0.032f, 0.034f), FogDensity = 0.0024f, FogLow = C(0.07f, 0.015f, 0.02f), FogMid = C(0.17f, 0.07f, 0.06f), FogHigh = C(0.24f, 0.13f, 0.08f),
            Shaft = C(1.0f, 0.62f, 0.32f), ShaftIntensity = 0.17f, Rim = C(1.0f, 0.62f, 0.26f), RimIntensity = 24f, RimRange = 10f, Fill = C(0.70f, 0.68f, 0.76f), FillIntensity = 18f, FillRange = 14f,
            CompanionRimIntensity = 22f, CompanionFillIntensity = 28f, // t562u: Koor e pet com rim/fill próprios só no Pesadelo
            RegionTint = C(0.80f, 0.40f, 0.36f), RegionTintK = 0.35f, RegionIntensityK = 0.5f,
            Exposure = 0.15f, Contrast = 18f, Saturation = -14f, BloomIntensity = 0.65f, BloomTint = C(1f, 0.7f, 0.45f), ColorFilter = C(0.97f, 0.96f, 0.97f),
            SplitShadows = C(0.30f, 0.17f, 0.19f), SplitHighlights = C(0.95f, 0.80f, 0.55f), VignetteColor = C(0.03f, 0.0f, 0.0f), Vignette = 0.36f, Chroma = 0.12f,
        };
    }
}
