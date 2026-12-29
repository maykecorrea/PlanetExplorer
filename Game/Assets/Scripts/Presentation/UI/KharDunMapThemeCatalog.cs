using System;
using System.Text;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    public enum KharDunMapBiomeId
    {
        Default = 0,
        KharDunCratera = 1,
        KharDunCaverna = 2,
        VaelMora = 3,
        FerrumIX = 4,
        NoZero = 5,
        MiragemDeVidro = 6,
        SelvaVyr = 7,
        FendaDestrocos = 8,
        EclipsePerpetuo = 9,
        MarDeNevoa = 10,
        CoracaoAnu = 11,
        AureaNexo = 12,
        ArchonBase = 13,
        DreamWorld = 14,
        Hangar = 15
    }

    public struct KharDunMapPalette
    {
        public KharDunMapBiomeId BiomeId;
        public Color VoidDeep;
        public Color VoidMid;
        public Color VoidContour;
        public Color FloorLow;
        public Color FloorMid;
        public Color FloorHigh;
        public Color WallRim;
        public Color WallRimInner;
        public Color ContourMinor;
        public Color ContourMajor;
        public Color GridInk;
        public Color ReliefTop;
        public Color ReliefSide;
        public Color ReliefShadow;
        public Color FogUnexplored;
        public Color FogDot;
        public Color FogFrontier;
        public Color GoldAccent;
        public Color GoldBright;
        public Color TealAccent;
        public Color WaterDeep;
        public Color WaterShallow;
        public Color PanelInk;
        public Color SubLabelColor;
        public bool IsCave;
    }

    /// <summary>
    /// Cartographic biome palette catalog for the Khar-Dun and planetary minimap/atlas.
    /// Every palette pairs obsidian/midnight voids with warm earthy hypsometric ramps,
    /// engraved mineral-ice rims (preserving HudRightRailTests edge/void invariants),
    /// and antique-gold framing accents.
    /// </summary>
    public static class KharDunMapThemeCatalog
    {
        private static readonly Color SharedFogUnexplored = new Color(7f / 255f, 13f / 255f, 27f / 255f, 1f);

        public static KharDunMapPalette Resolve(string zoneTitle, bool isCave)
        {
            KharDunMapBiomeId id = isCave ? KharDunMapBiomeId.KharDunCaverna : KharDunMapBiomeId.KharDunCratera;

            if (!string.IsNullOrEmpty(zoneTitle))
            {
                string key = NormalizeKey(zoneTitle);

                // Match specific planetary hubs and zones before generic words.
                if (ContainsAny(key, "hangar"))
                    id = KharDunMapBiomeId.Hangar;
                else if (ContainsAny(key, "sonho", "dream", "pesadelo", "nightmare"))
                    id = KharDunMapBiomeId.DreamWorld;
                else if (ContainsAny(key, "archon", "arconde"))
                    id = KharDunMapBiomeId.ArchonBase;
                else if (ContainsAny(key, "aurea", "nexo", "soberano", "conclave", "cidadela", "liceu", "docas imperiais", "camara dos contratos", "cofre quantico", "botica", "termas imperiais", "estaleiro aether"))
                    id = KharDunMapBiomeId.AureaNexo;
                else if (ContainsAny(key, "coracao", "porto livre", "anu_core"))
                    id = KharDunMapBiomeId.CoracaoAnu;
                else if (ContainsAny(key, "nevoa", "mar de nevoa"))
                    id = KharDunMapBiomeId.MarDeNevoa;
                else if (ContainsAny(key, "eclipse"))
                    id = KharDunMapBiomeId.EclipsePerpetuo;
                else if (ContainsAny(key, "vael", "oceania", "pendulo", "bosque de vidro", "ruinas afundadas", "abismo submerso", "serpente", "atol dos cristais", "fiorde nebuloso", "delta bioluminescente", "margem dos destrocos"))
                    id = KharDunMapBiomeId.VaelMora;
                else if (ContainsAny(key, "fenda", "destroco", "destrocos"))
                    id = KharDunMapBiomeId.FendaDestrocos;
                else if (ContainsAny(key, "selva", "vyr", "copa-mae", "copa mae"))
                    id = KharDunMapBiomeId.SelvaVyr;
                else if (ContainsAny(key, "miragem", "kharak", "duna"))
                    id = KharDunMapBiomeId.MiragemDeVidro;
                else if (ContainsAny(key, "no-zero", "nozero", "no zero", "zero"))
                    id = KharDunMapBiomeId.NoZero;
                else if (ContainsAny(key, "ferrum", "fornalha"))
                    id = KharDunMapBiomeId.FerrumIX;
                else if (ContainsAny(key, "caverna", "koor", "colosso", "pilares", "subterraneo"))
                    id = KharDunMapBiomeId.KharDunCaverna;
                else if (ContainsAny(key, "cratera", "khardun", "khar-dun", "khar dun", "nave acidentada"))
                    id = KharDunMapBiomeId.KharDunCratera;
            }

            KharDunMapPalette palette = Get(id);
            if (isCave)
                palette.IsCave = true;
            return palette;
        }

        public static KharDunMapPalette Get(KharDunMapBiomeId id)
        {
            switch (id)
            {
                case KharDunMapBiomeId.KharDunCratera:
                    return BuildPalette(
                        id: KharDunMapBiomeId.KharDunCratera,
                        isCave: false,
                        voidDeep: new Color(0.024f, 0.020f, 0.028f, 1f),
                        voidMid: new Color(0.047f, 0.039f, 0.047f, 1f),
                        voidContour: new Color(0.118f, 0.098f, 0.090f, 0.34f),
                        floorLow: new Color(0.255f, 0.212f, 0.173f, 1f),
                        floorMid: new Color(0.365f, 0.294f, 0.220f, 1f),
                        floorHigh: new Color(0.490f, 0.396f, 0.286f, 1f),
                        wallRim: new Color(0.659f, 0.824f, 0.886f, 1f),
                        wallRimInner: new Color(0.847f, 0.722f, 0.459f, 0.48f),
                        contourMinor: new Color(0.196f, 0.153f, 0.118f, 0.46f),
                        contourMajor: new Color(0.686f, 0.541f, 0.294f, 0.56f),
                        gridInk: new Color(0.640f, 0.540f, 0.360f, 0.10f),
                        reliefTop: new Color(0.510f, 0.408f, 0.302f, 0.96f),
                        reliefSide: new Color(0.173f, 0.125f, 0.098f, 0.97f),
                        reliefShadow: new Color(0.020f, 0.016f, 0.024f, 0.64f),
                        fogDot: new Color(0.650f, 0.560f, 0.380f, 0.16f),
                        fogFrontier: new Color(0.560f, 0.760f, 0.800f, 0.30f),
                        goldAccent: new Color(0.808f, 0.635f, 0.318f, 1f),
                        goldBright: new Color(0.953f, 0.835f, 0.533f, 1f),
                        tealAccent: new Color(0.361f, 0.663f, 0.686f, 1f),
                        waterDeep: new Color(0.059f, 0.235f, 0.278f, 1f),
                        waterShallow: new Color(0.161f, 0.482f, 0.502f, 1f),
                        panelInk: new Color(0.043f, 0.039f, 0.047f, 0.95f),
                        subLabelColor: new Color(0.796f, 0.745f, 0.639f, 0.92f));

                case KharDunMapBiomeId.KharDunCaverna:
                    return BuildPalette(
                        id: KharDunMapBiomeId.KharDunCaverna,
                        isCave: true,
                        voidDeep: new Color(0.016f, 0.024f, 0.036f, 1f),
                        voidMid: new Color(0.031f, 0.047f, 0.063f, 1f),
                        voidContour: new Color(0.086f, 0.125f, 0.157f, 0.34f),
                        floorLow: new Color(0.145f, 0.220f, 0.243f, 1f),
                        floorMid: new Color(0.208f, 0.302f, 0.314f, 1f),
                        floorHigh: new Color(0.298f, 0.396f, 0.388f, 1f),
                        wallRim: new Color(0.580f, 0.847f, 0.902f, 1f),
                        wallRimInner: new Color(0.360f, 0.660f, 0.710f, 0.48f),
                        contourMinor: new Color(0.106f, 0.165f, 0.188f, 0.48f),
                        contourMajor: new Color(0.588f, 0.529f, 0.349f, 0.54f),
                        gridInk: new Color(0.390f, 0.620f, 0.670f, 0.10f),
                        reliefTop: new Color(0.294f, 0.373f, 0.408f, 0.96f),
                        reliefSide: new Color(0.075f, 0.114f, 0.149f, 0.97f),
                        reliefShadow: new Color(0.012f, 0.020f, 0.035f, 0.66f),
                        fogDot: new Color(0.420f, 0.640f, 0.700f, 0.18f),
                        fogFrontier: new Color(0.460f, 0.780f, 0.830f, 0.32f),
                        goldAccent: new Color(0.769f, 0.596f, 0.325f, 1f),
                        goldBright: new Color(0.933f, 0.796f, 0.506f, 1f),
                        tealAccent: new Color(0.345f, 0.690f, 0.725f, 1f),
                        waterDeep: new Color(0.039f, 0.169f, 0.231f, 1f),
                        waterShallow: new Color(0.125f, 0.365f, 0.443f, 1f),
                        panelInk: new Color(0.031f, 0.043f, 0.063f, 0.95f),
                        subLabelColor: new Color(0.725f, 0.788f, 0.808f, 0.92f));

                case KharDunMapBiomeId.VaelMora:
                    return BuildPalette(
                        id: KharDunMapBiomeId.VaelMora,
                        isCave: false,
                        voidDeep: new Color(0.012f, 0.020f, 0.040f, 1f),
                        voidMid: new Color(0.024f, 0.043f, 0.075f, 1f),
                        voidContour: new Color(0.067f, 0.137f, 0.188f, 0.38f),
                        floorLow: new Color(0.165f, 0.247f, 0.282f, 1f),
                        floorMid: new Color(0.239f, 0.345f, 0.365f, 1f),
                        floorHigh: new Color(0.349f, 0.447f, 0.427f, 1f),
                        wallRim: new Color(0.569f, 0.855f, 0.914f, 1f),
                        wallRimInner: new Color(0.380f, 0.720f, 0.760f, 0.48f),
                        contourMinor: new Color(0.098f, 0.188f, 0.220f, 0.46f),
                        contourMajor: new Color(0.659f, 0.588f, 0.369f, 0.52f),
                        gridInk: new Color(0.360f, 0.650f, 0.710f, 0.10f),
                        reliefTop: new Color(0.329f, 0.427f, 0.435f, 0.96f),
                        reliefSide: new Color(0.071f, 0.129f, 0.173f, 0.97f),
                        reliefShadow: new Color(0.010f, 0.020f, 0.042f, 0.65f),
                        fogDot: new Color(0.380f, 0.650f, 0.740f, 0.18f),
                        fogFrontier: new Color(0.450f, 0.790f, 0.840f, 0.34f),
                        goldAccent: new Color(0.757f, 0.643f, 0.373f, 1f),
                        goldBright: new Color(0.925f, 0.824f, 0.545f, 1f),
                        tealAccent: new Color(0.310f, 0.690f, 0.725f, 1f),
                        waterDeep: new Color(0.039f, 0.165f, 0.290f, 1f),
                        waterShallow: new Color(0.141f, 0.424f, 0.522f, 1f),
                        panelInk: new Color(0.027f, 0.047f, 0.071f, 0.95f),
                        subLabelColor: new Color(0.722f, 0.820f, 0.835f, 0.92f));

                case KharDunMapBiomeId.FerrumIX:
                    return BuildPalette(
                        id: KharDunMapBiomeId.FerrumIX,
                        isCave: false,
                        voidDeep: new Color(0.028f, 0.018f, 0.018f, 1f),
                        voidMid: new Color(0.055f, 0.035f, 0.031f, 1f),
                        voidContour: new Color(0.157f, 0.086f, 0.067f, 0.36f),
                        floorLow: new Color(0.255f, 0.196f, 0.173f, 1f),
                        floorMid: new Color(0.349f, 0.259f, 0.212f, 1f),
                        floorHigh: new Color(0.467f, 0.337f, 0.255f, 1f),
                        wallRim: new Color(0.788f, 0.808f, 0.867f, 1f),
                        wallRimInner: new Color(0.840f, 0.560f, 0.300f, 0.52f),
                        contourMinor: new Color(0.188f, 0.125f, 0.102f, 0.50f),
                        contourMajor: new Color(0.765f, 0.490f, 0.247f, 0.58f),
                        gridInk: new Color(0.680f, 0.520f, 0.380f, 0.10f),
                        reliefTop: new Color(0.427f, 0.325f, 0.271f, 0.96f),
                        reliefSide: new Color(0.157f, 0.102f, 0.086f, 0.97f),
                        reliefShadow: new Color(0.024f, 0.012f, 0.012f, 0.68f),
                        fogDot: new Color(0.660f, 0.480f, 0.340f, 0.16f),
                        fogFrontier: new Color(0.760f, 0.620f, 0.480f, 0.30f),
                        goldAccent: new Color(0.847f, 0.584f, 0.294f, 1f),
                        goldBright: new Color(0.965f, 0.780f, 0.478f, 1f),
                        tealAccent: new Color(0.443f, 0.608f, 0.588f, 1f),
                        waterDeep: new Color(0.220f, 0.078f, 0.047f, 1f),
                        waterShallow: new Color(0.522f, 0.227f, 0.098f, 1f),
                        panelInk: new Color(0.047f, 0.035f, 0.035f, 0.95f),
                        subLabelColor: new Color(0.824f, 0.733f, 0.659f, 0.92f));

                case KharDunMapBiomeId.NoZero:
                    return BuildPalette(
                        id: KharDunMapBiomeId.NoZero,
                        isCave: false,
                        voidDeep: new Color(0.018f, 0.020f, 0.032f, 1f),
                        voidMid: new Color(0.035f, 0.042f, 0.062f, 1f),
                        voidContour: new Color(0.102f, 0.125f, 0.173f, 0.36f),
                        floorLow: new Color(0.184f, 0.208f, 0.259f, 1f),
                        floorMid: new Color(0.263f, 0.290f, 0.349f, 1f),
                        floorHigh: new Color(0.376f, 0.400f, 0.459f, 1f),
                        wallRim: new Color(0.643f, 0.824f, 0.925f, 1f),
                        wallRimInner: new Color(0.460f, 0.640f, 0.760f, 0.48f),
                        contourMinor: new Color(0.125f, 0.145f, 0.196f, 0.48f),
                        contourMajor: new Color(0.588f, 0.620f, 0.690f, 0.54f),
                        gridInk: new Color(0.480f, 0.620f, 0.760f, 0.11f),
                        reliefTop: new Color(0.365f, 0.396f, 0.459f, 0.96f),
                        reliefSide: new Color(0.094f, 0.110f, 0.153f, 0.97f),
                        reliefShadow: new Color(0.012f, 0.016f, 0.028f, 0.66f),
                        fogDot: new Color(0.460f, 0.580f, 0.740f, 0.17f),
                        fogFrontier: new Color(0.540f, 0.740f, 0.860f, 0.30f),
                        goldAccent: new Color(0.745f, 0.667f, 0.455f, 1f),
                        goldBright: new Color(0.925f, 0.855f, 0.659f, 1f),
                        tealAccent: new Color(0.388f, 0.635f, 0.745f, 1f),
                        waterDeep: new Color(0.051f, 0.141f, 0.243f, 1f),
                        waterShallow: new Color(0.180f, 0.349f, 0.490f, 1f),
                        panelInk: new Color(0.031f, 0.035f, 0.055f, 0.95f),
                        subLabelColor: new Color(0.733f, 0.769f, 0.824f, 0.92f));

                case KharDunMapBiomeId.MiragemDeVidro:
                    return BuildPalette(
                        id: KharDunMapBiomeId.MiragemDeVidro,
                        isCave: false,
                        voidDeep: new Color(0.024f, 0.020f, 0.030f, 1f),
                        voidMid: new Color(0.047f, 0.039f, 0.055f, 1f),
                        voidContour: new Color(0.149f, 0.125f, 0.133f, 0.34f),
                        floorLow: new Color(0.275f, 0.247f, 0.227f, 1f),
                        floorMid: new Color(0.376f, 0.337f, 0.298f, 1f),
                        floorHigh: new Color(0.498f, 0.439f, 0.376f, 1f),
                        wallRim: new Color(0.769f, 0.859f, 0.902f, 1f),
                        wallRimInner: new Color(0.886f, 0.776f, 0.549f, 0.50f),
                        contourMinor: new Color(0.212f, 0.176f, 0.153f, 0.44f),
                        contourMajor: new Color(0.745f, 0.620f, 0.376f, 0.55f),
                        gridInk: new Color(0.680f, 0.620f, 0.490f, 0.10f),
                        reliefTop: new Color(0.514f, 0.459f, 0.396f, 0.96f),
                        reliefSide: new Color(0.184f, 0.149f, 0.129f, 0.97f),
                        reliefShadow: new Color(0.020f, 0.016f, 0.028f, 0.62f),
                        fogDot: new Color(0.680f, 0.620f, 0.500f, 0.16f),
                        fogFrontier: new Color(0.680f, 0.800f, 0.840f, 0.30f),
                        goldAccent: new Color(0.847f, 0.706f, 0.416f, 1f),
                        goldBright: new Color(0.969f, 0.882f, 0.627f, 1f),
                        tealAccent: new Color(0.424f, 0.686f, 0.706f, 1f),
                        waterDeep: new Color(0.090f, 0.243f, 0.302f, 1f),
                        waterShallow: new Color(0.263f, 0.490f, 0.541f, 1f),
                        panelInk: new Color(0.043f, 0.039f, 0.051f, 0.95f),
                        subLabelColor: new Color(0.835f, 0.796f, 0.729f, 0.92f));

                case KharDunMapBiomeId.SelvaVyr:
                    return BuildPalette(
                        id: KharDunMapBiomeId.SelvaVyr,
                        isCave: false,
                        voidDeep: new Color(0.014f, 0.024f, 0.020f, 1f),
                        voidMid: new Color(0.028f, 0.047f, 0.039f, 1f),
                        voidContour: new Color(0.082f, 0.141f, 0.106f, 0.36f),
                        floorLow: new Color(0.165f, 0.247f, 0.188f, 1f),
                        floorMid: new Color(0.239f, 0.345f, 0.247f, 1f),
                        floorHigh: new Color(0.345f, 0.443f, 0.302f, 1f),
                        wallRim: new Color(0.608f, 0.871f, 0.855f, 1f),
                        wallRimInner: new Color(0.560f, 0.740f, 0.420f, 0.46f),
                        contourMinor: new Color(0.110f, 0.173f, 0.122f, 0.48f),
                        contourMajor: new Color(0.635f, 0.584f, 0.306f, 0.54f),
                        gridInk: new Color(0.450f, 0.640f, 0.460f, 0.10f),
                        reliefTop: new Color(0.302f, 0.396f, 0.267f, 0.96f),
                        reliefSide: new Color(0.075f, 0.125f, 0.082f, 0.97f),
                        reliefShadow: new Color(0.010f, 0.020f, 0.016f, 0.66f),
                        fogDot: new Color(0.440f, 0.640f, 0.480f, 0.16f),
                        fogFrontier: new Color(0.480f, 0.780f, 0.640f, 0.30f),
                        goldAccent: new Color(0.769f, 0.667f, 0.345f, 1f),
                        goldBright: new Color(0.933f, 0.847f, 0.541f, 1f),
                        tealAccent: new Color(0.325f, 0.686f, 0.588f, 1f),
                        waterDeep: new Color(0.059f, 0.200f, 0.161f, 1f),
                        waterShallow: new Color(0.180f, 0.424f, 0.325f, 1f),
                        panelInk: new Color(0.027f, 0.043f, 0.035f, 0.95f),
                        subLabelColor: new Color(0.745f, 0.816f, 0.725f, 0.92f));

                case KharDunMapBiomeId.FendaDestrocos:
                    return BuildPalette(
                        id: KharDunMapBiomeId.FendaDestrocos,
                        isCave: false,
                        voidDeep: new Color(0.020f, 0.020f, 0.026f, 1f),
                        voidMid: new Color(0.042f, 0.040f, 0.050f, 1f),
                        voidContour: new Color(0.118f, 0.110f, 0.125f, 0.36f),
                        floorLow: new Color(0.216f, 0.204f, 0.204f, 1f),
                        floorMid: new Color(0.306f, 0.282f, 0.263f, 1f),
                        floorHigh: new Color(0.416f, 0.376f, 0.337f, 1f),
                        wallRim: new Color(0.698f, 0.816f, 0.878f, 1f),
                        wallRimInner: new Color(0.720f, 0.560f, 0.360f, 0.46f),
                        contourMinor: new Color(0.149f, 0.137f, 0.133f, 0.50f),
                        contourMajor: new Color(0.678f, 0.525f, 0.318f, 0.54f),
                        gridInk: new Color(0.550f, 0.540f, 0.520f, 0.10f),
                        reliefTop: new Color(0.388f, 0.353f, 0.325f, 0.96f),
                        reliefSide: new Color(0.118f, 0.106f, 0.106f, 0.97f),
                        reliefShadow: new Color(0.016f, 0.016f, 0.024f, 0.68f),
                        fogDot: new Color(0.540f, 0.530f, 0.520f, 0.16f),
                        fogFrontier: new Color(0.600f, 0.720f, 0.760f, 0.28f),
                        goldAccent: new Color(0.769f, 0.588f, 0.337f, 1f),
                        goldBright: new Color(0.925f, 0.788f, 0.514f, 1f),
                        tealAccent: new Color(0.388f, 0.588f, 0.627f, 1f),
                        waterDeep: new Color(0.071f, 0.141f, 0.200f, 1f),
                        waterShallow: new Color(0.200f, 0.310f, 0.380f, 1f),
                        panelInk: new Color(0.039f, 0.039f, 0.047f, 0.95f),
                        subLabelColor: new Color(0.776f, 0.753f, 0.718f, 0.92f));

                case KharDunMapBiomeId.EclipsePerpetuo:
                    return BuildPalette(
                        id: KharDunMapBiomeId.EclipsePerpetuo,
                        isCave: false,
                        voidDeep: new Color(0.020f, 0.016f, 0.032f, 1f),
                        voidMid: new Color(0.040f, 0.033f, 0.062f, 1f),
                        voidContour: new Color(0.118f, 0.098f, 0.165f, 0.36f),
                        floorLow: new Color(0.196f, 0.192f, 0.255f, 1f),
                        floorMid: new Color(0.278f, 0.267f, 0.345f, 1f),
                        floorHigh: new Color(0.396f, 0.369f, 0.435f, 1f),
                        wallRim: new Color(0.769f, 0.816f, 0.925f, 1f),
                        wallRimInner: new Color(0.860f, 0.740f, 0.460f, 0.52f),
                        contourMinor: new Color(0.137f, 0.129f, 0.184f, 0.48f),
                        contourMajor: new Color(0.784f, 0.667f, 0.408f, 0.58f),
                        gridInk: new Color(0.560f, 0.540f, 0.680f, 0.10f),
                        reliefTop: new Color(0.365f, 0.345f, 0.416f, 0.96f),
                        reliefSide: new Color(0.102f, 0.090f, 0.141f, 0.97f),
                        reliefShadow: new Color(0.014f, 0.012f, 0.028f, 0.68f),
                        fogDot: new Color(0.580f, 0.560f, 0.700f, 0.17f),
                        fogFrontier: new Color(0.720f, 0.700f, 0.820f, 0.30f),
                        goldAccent: new Color(0.847f, 0.725f, 0.443f, 1f),
                        goldBright: new Color(0.969f, 0.890f, 0.643f, 1f),
                        tealAccent: new Color(0.467f, 0.608f, 0.725f, 1f),
                        waterDeep: new Color(0.090f, 0.102f, 0.220f, 1f),
                        waterShallow: new Color(0.220f, 0.243f, 0.400f, 1f),
                        panelInk: new Color(0.035f, 0.031f, 0.055f, 0.95f),
                        subLabelColor: new Color(0.788f, 0.773f, 0.835f, 0.92f));

                case KharDunMapBiomeId.MarDeNevoa:
                    return BuildPalette(
                        id: KharDunMapBiomeId.MarDeNevoa,
                        isCave: false,
                        voidDeep: new Color(0.016f, 0.022f, 0.032f, 1f),
                        voidMid: new Color(0.034f, 0.045f, 0.062f, 1f),
                        voidContour: new Color(0.102f, 0.133f, 0.165f, 0.34f),
                        floorLow: new Color(0.196f, 0.235f, 0.267f, 1f),
                        floorMid: new Color(0.278f, 0.325f, 0.357f, 1f),
                        floorHigh: new Color(0.388f, 0.435f, 0.455f, 1f),
                        wallRim: new Color(0.714f, 0.847f, 0.902f, 1f),
                        wallRimInner: new Color(0.560f, 0.680f, 0.720f, 0.46f),
                        contourMinor: new Color(0.133f, 0.165f, 0.196f, 0.44f),
                        contourMajor: new Color(0.659f, 0.596f, 0.427f, 0.50f),
                        gridInk: new Color(0.500f, 0.620f, 0.660f, 0.09f),
                        reliefTop: new Color(0.369f, 0.416f, 0.443f, 0.96f),
                        reliefSide: new Color(0.098f, 0.125f, 0.149f, 0.97f),
                        reliefShadow: new Color(0.014f, 0.020f, 0.031f, 0.62f),
                        fogDot: new Color(0.540f, 0.640f, 0.680f, 0.17f),
                        fogFrontier: new Color(0.660f, 0.780f, 0.820f, 0.32f),
                        goldAccent: new Color(0.745f, 0.655f, 0.443f, 1f),
                        goldBright: new Color(0.918f, 0.843f, 0.643f, 1f),
                        tealAccent: new Color(0.408f, 0.647f, 0.686f, 1f),
                        waterDeep: new Color(0.059f, 0.149f, 0.212f, 1f),
                        waterShallow: new Color(0.200f, 0.353f, 0.416f, 1f),
                        panelInk: new Color(0.031f, 0.039f, 0.051f, 0.95f),
                        subLabelColor: new Color(0.761f, 0.808f, 0.824f, 0.92f));

                case KharDunMapBiomeId.CoracaoAnu:
                    return BuildPalette(
                        id: KharDunMapBiomeId.CoracaoAnu,
                        isCave: false,
                        voidDeep: new Color(0.022f, 0.020f, 0.038f, 1f),
                        voidMid: new Color(0.042f, 0.040f, 0.068f, 1f),
                        voidContour: new Color(0.141f, 0.118f, 0.157f, 0.38f),
                        floorLow: new Color(0.227f, 0.208f, 0.235f, 1f),
                        floorMid: new Color(0.325f, 0.286f, 0.294f, 1f),
                        floorHigh: new Color(0.455f, 0.396f, 0.349f, 1f),
                        wallRim: new Color(0.788f, 0.839f, 0.894f, 1f),
                        wallRimInner: new Color(0.880f, 0.720f, 0.380f, 0.56f),
                        contourMinor: new Color(0.165f, 0.145f, 0.165f, 0.46f),
                        contourMajor: new Color(0.808f, 0.643f, 0.337f, 0.60f),
                        gridInk: new Color(0.660f, 0.560f, 0.380f, 0.11f),
                        reliefTop: new Color(0.427f, 0.376f, 0.345f, 0.96f),
                        reliefSide: new Color(0.125f, 0.102f, 0.125f, 0.97f),
                        reliefShadow: new Color(0.016f, 0.014f, 0.031f, 0.66f),
                        fogDot: new Color(0.660f, 0.560f, 0.380f, 0.17f),
                        fogFrontier: new Color(0.720f, 0.760f, 0.800f, 0.32f),
                        goldAccent: new Color(0.867f, 0.698f, 0.345f, 1f),
                        goldBright: new Color(0.980f, 0.886f, 0.588f, 1f),
                        tealAccent: new Color(0.369f, 0.667f, 0.725f, 1f),
                        waterDeep: new Color(0.059f, 0.149f, 0.271f, 1f),
                        waterShallow: new Color(0.192f, 0.396f, 0.502f, 1f),
                        panelInk: new Color(0.035f, 0.035f, 0.059f, 0.96f),
                        subLabelColor: new Color(0.831f, 0.780f, 0.698f, 0.92f));

                case KharDunMapBiomeId.AureaNexo:
                    return BuildPalette(
                        id: KharDunMapBiomeId.AureaNexo,
                        isCave: false,
                        voidDeep: new Color(0.024f, 0.022f, 0.036f, 1f),
                        voidMid: new Color(0.045f, 0.042f, 0.064f, 1f),
                        voidContour: new Color(0.165f, 0.141f, 0.125f, 0.38f),
                        floorLow: new Color(0.267f, 0.247f, 0.235f, 1f),
                        floorMid: new Color(0.376f, 0.345f, 0.306f, 1f),
                        floorHigh: new Color(0.506f, 0.455f, 0.376f, 1f),
                        wallRim: new Color(0.824f, 0.859f, 0.902f, 1f),
                        wallRimInner: new Color(0.910f, 0.760f, 0.410f, 0.58f),
                        contourMinor: new Color(0.200f, 0.176f, 0.149f, 0.44f),
                        contourMajor: new Color(0.835f, 0.686f, 0.353f, 0.62f),
                        gridInk: new Color(0.720f, 0.620f, 0.400f, 0.11f),
                        reliefTop: new Color(0.486f, 0.439f, 0.369f, 0.96f),
                        reliefSide: new Color(0.149f, 0.125f, 0.114f, 0.97f),
                        reliefShadow: new Color(0.020f, 0.016f, 0.028f, 0.64f),
                        fogDot: new Color(0.720f, 0.620f, 0.400f, 0.17f),
                        fogFrontier: new Color(0.760f, 0.800f, 0.840f, 0.32f),
                        goldAccent: new Color(0.886f, 0.725f, 0.369f, 1f),
                        goldBright: new Color(0.984f, 0.906f, 0.627f, 1f),
                        tealAccent: new Color(0.388f, 0.675f, 0.725f, 1f),
                        waterDeep: new Color(0.078f, 0.200f, 0.302f, 1f),
                        waterShallow: new Color(0.220f, 0.467f, 0.541f, 1f),
                        panelInk: new Color(0.039f, 0.035f, 0.055f, 0.96f),
                        subLabelColor: new Color(0.855f, 0.808f, 0.710f, 0.92f));

                case KharDunMapBiomeId.ArchonBase:
                    return BuildPalette(
                        id: KharDunMapBiomeId.ArchonBase,
                        isCave: false,
                        voidDeep: new Color(0.020f, 0.018f, 0.028f, 1f),
                        voidMid: new Color(0.040f, 0.036f, 0.052f, 1f),
                        voidContour: new Color(0.118f, 0.106f, 0.125f, 0.36f),
                        floorLow: new Color(0.196f, 0.196f, 0.216f, 1f),
                        floorMid: new Color(0.278f, 0.267f, 0.286f, 1f),
                        floorHigh: new Color(0.376f, 0.357f, 0.357f, 1f),
                        wallRim: new Color(0.714f, 0.808f, 0.894f, 1f),
                        wallRimInner: new Color(0.800f, 0.580f, 0.340f, 0.50f),
                        contourMinor: new Color(0.141f, 0.133f, 0.145f, 0.50f),
                        contourMajor: new Color(0.733f, 0.553f, 0.325f, 0.56f),
                        gridInk: new Color(0.560f, 0.550f, 0.600f, 0.11f),
                        reliefTop: new Color(0.365f, 0.345f, 0.357f, 0.96f),
                        reliefSide: new Color(0.106f, 0.098f, 0.114f, 0.97f),
                        reliefShadow: new Color(0.016f, 0.014f, 0.024f, 0.68f),
                        fogDot: new Color(0.560f, 0.540f, 0.580f, 0.16f),
                        fogFrontier: new Color(0.640f, 0.720f, 0.780f, 0.30f),
                        goldAccent: new Color(0.808f, 0.608f, 0.345f, 1f),
                        goldBright: new Color(0.945f, 0.800f, 0.525f, 1f),
                        tealAccent: new Color(0.408f, 0.596f, 0.667f, 1f),
                        waterDeep: new Color(0.098f, 0.122f, 0.192f, 1f),
                        waterShallow: new Color(0.239f, 0.271f, 0.365f, 1f),
                        panelInk: new Color(0.035f, 0.031f, 0.047f, 0.96f),
                        subLabelColor: new Color(0.776f, 0.761f, 0.753f, 0.92f));

                case KharDunMapBiomeId.DreamWorld:
                    return BuildPalette(
                        id: KharDunMapBiomeId.DreamWorld,
                        isCave: false,
                        voidDeep: new Color(0.020f, 0.016f, 0.036f, 1f),
                        voidMid: new Color(0.039f, 0.032f, 0.068f, 1f),
                        voidContour: new Color(0.133f, 0.106f, 0.196f, 0.38f),
                        floorLow: new Color(0.208f, 0.196f, 0.275f, 1f),
                        floorMid: new Color(0.298f, 0.267f, 0.365f, 1f),
                        floorHigh: new Color(0.416f, 0.376f, 0.467f, 1f),
                        wallRim: new Color(0.769f, 0.816f, 0.933f, 1f),
                        wallRimInner: new Color(0.840f, 0.740f, 0.520f, 0.48f),
                        contourMinor: new Color(0.153f, 0.133f, 0.212f, 0.44f),
                        contourMajor: new Color(0.745f, 0.667f, 0.467f, 0.54f),
                        gridInk: new Color(0.600f, 0.560f, 0.740f, 0.10f),
                        reliefTop: new Color(0.396f, 0.357f, 0.455f, 0.96f),
                        reliefSide: new Color(0.114f, 0.094f, 0.165f, 0.97f),
                        reliefShadow: new Color(0.014f, 0.012f, 0.031f, 0.64f),
                        fogDot: new Color(0.620f, 0.580f, 0.760f, 0.18f),
                        fogFrontier: new Color(0.720f, 0.720f, 0.860f, 0.32f),
                        goldAccent: new Color(0.847f, 0.745f, 0.506f, 1f),
                        goldBright: new Color(0.969f, 0.902f, 0.698f, 1f),
                        tealAccent: new Color(0.467f, 0.647f, 0.765f, 1f),
                        waterDeep: new Color(0.098f, 0.122f, 0.282f, 1f),
                        waterShallow: new Color(0.282f, 0.314f, 0.490f, 1f),
                        panelInk: new Color(0.035f, 0.027f, 0.059f, 0.95f),
                        subLabelColor: new Color(0.808f, 0.784f, 0.867f, 0.92f));

                case KharDunMapBiomeId.Hangar:
                    return BuildPalette(
                        id: KharDunMapBiomeId.Hangar,
                        isCave: false,
                        voidDeep: new Color(0.014f, 0.020f, 0.030f, 1f),
                        voidMid: new Color(0.028f, 0.042f, 0.058f, 1f),
                        voidContour: new Color(0.086f, 0.125f, 0.165f, 0.36f),
                        floorLow: new Color(0.176f, 0.208f, 0.247f, 1f),
                        floorMid: new Color(0.255f, 0.298f, 0.337f, 1f),
                        floorHigh: new Color(0.357f, 0.396f, 0.435f, 1f),
                        wallRim: new Color(0.627f, 0.835f, 0.906f, 1f),
                        wallRimInner: new Color(0.820f, 0.660f, 0.360f, 0.48f),
                        contourMinor: new Color(0.114f, 0.145f, 0.176f, 0.48f),
                        contourMajor: new Color(0.714f, 0.588f, 0.337f, 0.54f),
                        gridInk: new Color(0.420f, 0.640f, 0.720f, 0.12f),
                        reliefTop: new Color(0.345f, 0.388f, 0.427f, 0.96f),
                        reliefSide: new Color(0.086f, 0.110f, 0.141f, 0.97f),
                        reliefShadow: new Color(0.010f, 0.016f, 0.027f, 0.66f),
                        fogDot: new Color(0.440f, 0.620f, 0.700f, 0.18f),
                        fogFrontier: new Color(0.500f, 0.760f, 0.820f, 0.32f),
                        goldAccent: new Color(0.824f, 0.667f, 0.345f, 1f),
                        goldBright: new Color(0.957f, 0.851f, 0.561f, 1f),
                        tealAccent: new Color(0.345f, 0.667f, 0.745f, 1f),
                        waterDeep: new Color(0.051f, 0.141f, 0.220f, 1f),
                        waterShallow: new Color(0.153f, 0.345f, 0.443f, 1f),
                        panelInk: new Color(0.027f, 0.039f, 0.055f, 0.95f),
                        subLabelColor: new Color(0.741f, 0.804f, 0.835f, 0.92f));

                case KharDunMapBiomeId.Default:
                default:
                    return BuildPalette(
                        id: KharDunMapBiomeId.Default,
                        isCave: false,
                        voidDeep: new Color(0.020f, 0.024f, 0.038f, 1f),
                        voidMid: new Color(0.039f, 0.047f, 0.067f, 1f),
                        voidContour: new Color(0.110f, 0.118f, 0.149f, 0.34f),
                        floorLow: new Color(0.208f, 0.216f, 0.227f, 1f),
                        floorMid: new Color(0.290f, 0.286f, 0.271f, 1f),
                        floorHigh: new Color(0.396f, 0.376f, 0.329f, 1f),
                        wallRim: new Color(0.643f, 0.831f, 0.894f, 1f),
                        wallRimInner: new Color(0.780f, 0.650f, 0.380f, 0.46f),
                        contourMinor: new Color(0.141f, 0.145f, 0.149f, 0.46f),
                        contourMajor: new Color(0.690f, 0.569f, 0.329f, 0.54f),
                        gridInk: new Color(0.560f, 0.580f, 0.540f, 0.10f),
                        reliefTop: new Color(0.380f, 0.365f, 0.341f, 0.96f),
                        reliefSide: new Color(0.106f, 0.110f, 0.125f, 0.97f),
                        reliefShadow: new Color(0.016f, 0.018f, 0.031f, 0.65f),
                        fogDot: new Color(0.540f, 0.580f, 0.600f, 0.16f),
                        fogFrontier: new Color(0.560f, 0.740f, 0.790f, 0.30f),
                        goldAccent: new Color(0.788f, 0.635f, 0.345f, 1f),
                        goldBright: new Color(0.953f, 0.843f, 0.565f, 1f),
                        tealAccent: new Color(0.369f, 0.647f, 0.686f, 1f),
                        waterDeep: new Color(0.055f, 0.165f, 0.255f, 1f),
                        waterShallow: new Color(0.165f, 0.396f, 0.478f, 1f),
                        panelInk: new Color(0.035f, 0.039f, 0.055f, 0.95f),
                        subLabelColor: new Color(0.788f, 0.773f, 0.725f, 0.92f));
            }
        }

        public static Color LandmarkTint(KharDunLandmarkKind kind, KharDunMapPalette palette)
        {
            Color c;
            switch (kind)
            {
                case KharDunLandmarkKind.Crystal:
                    c = Color.Lerp(Color.white, palette.TealAccent, 0.18f);
                    c.a = 0.98f;
                    return c;
                case KharDunLandmarkKind.Pillar:
                    c = Color.Lerp(Color.white, palette.FloorHigh, 0.14f);
                    c.a = 0.96f;
                    return c;
                case KharDunLandmarkKind.Gate:
                    c = Color.Lerp(Color.white, palette.GoldBright, 0.20f);
                    c.a = 0.98f;
                    return c;
                case KharDunLandmarkKind.Statue:
                    c = Color.Lerp(Color.white, palette.GoldAccent, 0.12f);
                    c.a = 0.98f;
                    return c;
                case KharDunLandmarkKind.Tree:
                    c = Color.Lerp(new Color(0.93f, 0.98f, 0.91f, 1f), palette.FloorHigh, 0.10f);
                    c.a = 0.96f;
                    return c;
                case KharDunLandmarkKind.Building:
                    c = Color.Lerp(Color.white, palette.GoldBright, 0.12f);
                    c.a = 0.98f;
                    return c;
                default:
                    return Color.white;
            }
        }

        public static Color BiomeBorderAccent(KharDunMapPalette palette)
        {
            Color c = Color.Lerp(palette.GoldAccent, palette.FloorHigh, 0.08f);
            c.a = 1f;
            return c;
        }

        private static KharDunMapPalette BuildPalette(
            KharDunMapBiomeId id,
            bool isCave,
            Color voidDeep,
            Color voidMid,
            Color voidContour,
            Color floorLow,
            Color floorMid,
            Color floorHigh,
            Color wallRim,
            Color wallRimInner,
            Color contourMinor,
            Color contourMajor,
            Color gridInk,
            Color reliefTop,
            Color reliefSide,
            Color reliefShadow,
            Color fogDot,
            Color fogFrontier,
            Color goldAccent,
            Color goldBright,
            Color tealAccent,
            Color waterDeep,
            Color waterShallow,
            Color panelInk,
            Color subLabelColor)
        {
            KharDunMapPalette p;
            p.BiomeId = id;
            p.VoidDeep = voidDeep;
            p.VoidMid = voidMid;
            p.VoidContour = voidContour;
            p.FloorLow = floorLow;
            p.FloorMid = floorMid;
            p.FloorHigh = floorHigh;
            p.WallRim = wallRim;
            p.WallRimInner = wallRimInner;
            p.ContourMinor = contourMinor;
            p.ContourMajor = contourMajor;
            p.GridInk = gridInk;
            p.ReliefTop = reliefTop;
            p.ReliefSide = reliefSide;
            p.ReliefShadow = reliefShadow;
            p.FogUnexplored = SharedFogUnexplored;
            p.FogDot = fogDot;
            p.FogFrontier = fogFrontier;
            p.GoldAccent = goldAccent;
            p.GoldBright = goldBright;
            p.TealAccent = tealAccent;
            p.WaterDeep = waterDeep;
            p.WaterShallow = waterShallow;
            p.PanelInk = panelInk;
            p.SubLabelColor = subLabelColor;
            p.IsCave = isCave;
            return p;
        }

        private static string NormalizeKey(string input)
        {
            StringBuilder sb = new StringBuilder(input.Length);
            for (int i = 0; i < input.Length; i++)
            {
                char ch = char.ToLowerInvariant(input[i]);
                switch (ch)
                {
                    case '\u00e0':
                    case '\u00e1':
                    case '\u00e2':
                    case '\u00e3':
                    case '\u00e4':
                    case '\u00e5':
                        sb.Append('a');
                        break;
                    case '\u00e7':
                        sb.Append('c');
                        break;
                    case '\u00e8':
                    case '\u00e9':
                    case '\u00ea':
                    case '\u00eb':
                        sb.Append('e');
                        break;
                    case '\u00ec':
                    case '\u00ed':
                    case '\u00ee':
                    case '\u00ef':
                        sb.Append('i');
                        break;
                    case '\u00f1':
                        sb.Append('n');
                        break;
                    case '\u00f2':
                    case '\u00f3':
                    case '\u00f4':
                    case '\u00f5':
                    case '\u00f6':
                        sb.Append('o');
                        break;
                    case '\u00f9':
                    case '\u00fa':
                    case '\u00fb':
                    case '\u00fc':
                        sb.Append('u');
                        break;
                    default:
                        sb.Append(ch);
                        break;
                }
            }
            return sb.ToString();
        }

        private static bool ContainsAny(string haystack, params string[] needles)
        {
            for (int i = 0; i < needles.Length; i++)
            {
                if (haystack.IndexOf(needles[i], StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }
    }
}
