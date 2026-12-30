using System;
using System.Collections.Generic;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.AureaNexo;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.MiragemDeVidro
{
    /// <summary>Estacao interativa [F] oficial de Miragem de Vidro (compativel com <see cref="InteractableVisualGuard"/>).</summary>
    public sealed class MiragemInteractableStation : MonoBehaviour, IWorldInteractable
    {
        public string SlotId = "";
        public MiragemInteractKind InteractKind;
        public string InteractRefId = "";
        public float SearchRadiusMeters = 4.6f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    public sealed class MiragemBuiltWorld
    {
        public GameObject WorldRoot;
        public MiragemAssetLoadReport AssetReport;
        public EndlessHorizonVistaController HorizonVista;
        public ProceduralFoliageCarpetController FoliageCarpet;
        public OpenWorldTerrainBuildResult ChunkedTerrain;
        public PlanetaryHabitatRuntimeDirector HabitatDirector;
        public readonly List<MiragemInteractableStation> Interactables = new List<MiragemInteractableStation>();
        public readonly Dictionary<MiragemInteractKind, Renderer> ChessBeacons = new Dictionary<MiragemInteractKind, Renderer>();
        public readonly Dictionary<string, GameObject> ChestRoots = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, CheckpointMonolithVisual> Checkpoints = new Dictionary<string, CheckpointMonolithVisual>(StringComparer.OrdinalIgnoreCase);
        public GameObject BlindSpotSealVisualRoot;
        public GameObject BlindSpotSealEnergyBarrier;
        public GameObject FutureCrystalAltarRoot;
        public GameObject LucienNpcRoot;
        public GameObject ElienNpcRoot;
        public Transform GiantGlassPrism;
        public readonly List<Transform> SkyArmillaryRings = new List<Transform>();
        public readonly List<(Transform Creature, float Angle, float Radius, float Height, float Speed)> SkyFauna =
            new List<(Transform, float, float, float, float)>();
        public readonly List<Material> AnimatedMirrorMaterials = new List<Material>();
        public readonly List<ReflectionProbe> ReflectionProbes = new List<ReflectionProbe>();
    }

    /// <summary>
    /// Construtor 3D AAA da <b>5a Fase - Miragem de Vidro (2000m x 2000m Desktop)</b>,
    /// topologia <see cref="OpenWorldTopologyKind.MirroredGlassKaleidoscopeOasis"/>:
    /// terreno chunkado 10x10 (SplatResolution 1024) via <see cref="PlanetaryRealisticTerrainHelper"/>,
    /// grande Mar de Vidro diagonal NO-SE, 4 amplas calcadas deserticas cardinais (N/S/L/O) ate +/-980m,
    /// Terracos Gemeos Espelhados (Mosteiros Dourados SO vs Quartzo Turquesa NE), ilha Oasis central (0, 0),
    /// Tabuleiro Monumental 8x8 em (-60, 340), correntes douradas suspensas, armilares celestiais e
    /// <see cref="PlanetaryHabitatRuntimeDirector"/> integrado.
    /// </summary>
    public sealed class MiragemWorldBuilder
    {
        private readonly MiragemAssetSlotLoader _loader = new MiragemAssetSlotLoader();

        public MiragemBuiltWorld Build(Transform hostParent)
        {
            var result = new MiragemBuiltWorld();
            var root = new GameObject("MiragemDeVidro_World3D_AAA");
            if (hostParent != null) root.transform.SetParent(hostParent, false);
            result.WorldRoot = root;

            ConfigureAtmosphereAndLighting(root.transform);
            // EndlessHorizonVistaRules.VisualSkirtInnerRadiusMeters (992m) and Phase5 Layers[0] (1560m)
            // align directly to the expanded +/-1000m (2000m x 2000m) desktop world centered at Vector3.zero.
            result.HorizonVista = EndlessHorizonVistaController.Attach(
                root.transform,
                EndlessHorizonBiome.Phase5_MiragemMirrorHorizon,
                Vector3.zero,
                applySkybox: true,
                addSkyFillLight: true);

            result.ChunkedTerrain = BuildVitrifiedDesertChunkedTerrain(root.transform);
            BuildMarbleDecksChessboardAndBridges(root.transform);
            BuildColossalGoldenChains(root.transform);
            BuildMirrorSeaAndPsychicRifts(root.transform, result);
            BuildCelestialArmillarySkyAndPrism(root.transform, result);
            BuildLuminousSandAndMirageParticles(root.transform);

            result.FoliageCarpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                root.transform,
                GroundCarpetBiome.MiragemCrystalSteppe,
                new Bounds(Vector3.zero, new Vector3(MiragemWorldData.HalfExtentMeters * 2f, 36f, MiragemWorldData.HalfExtentMeters * 2f)),
                (x, z) => MiragemTerrainSculptRules.SampleTerrainSculptedY(x, z),
                isExcluded: (x, z) =>
                {
                    if (MiragemWorldData.IsMirrorAbyssChannel(x, z) || MiragemWorldData.IsPsychicMirageRift(x, z)) return true;
                    MiragemWorldData.SampleWalkableFloorY(x, z, out bool walkable);
                    return walkable;
                },
                maxTotalInstances: 48000);

            var slotsHost = new GameObject("MiragemDeVidro_DropInAssets_3D");
            slotsHost.transform.SetParent(root.transform, false);
            result.AssetReport = _loader.PopulateSlots(slotsHost.transform, MiragemWorldData.GetWorldAssetSlots(), addColliders: true);

            result.HabitatDirector = root.AddComponent<PlanetaryHabitatRuntimeDirector>();

            WireInteractablesAndLandmarks(result);
            MiragemRealisticDresser.EnsureDressed(result);
            BuildReflectionProbes(root.transform, result);
            return result;
        }

        private void ConfigureAtmosphereAndLighting(Transform root)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.10f, 0.24f, 0.30f, 1f);
            RenderSettings.fogDensity = 0.00065f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.56f, 0.64f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.56f, 0.46f, 0.54f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.26f, 0.32f, 1f);

            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "Miragem_BiomePostVolume", BiomePostPreset.MiragemDeVidro);
            BiomeVisualPolishUtility.PlaceDecorativeProps(root, "Miragem_CentralOasisProps", new[]
            {
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_tree_glass_palm", new Vector3(-36f, 2.0f, 28f), 25f, 9.5f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_tree_glass_palm", new Vector3(36f, 2.0f, 28f), 155f, 9.5f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_crystal_turquoise_geode", new Vector3(-38f, 2.0f, -22f), 20f, 4.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_crystal_turquoise_geode", new Vector3(38f, 2.0f, 22f), 200f, 4.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_custom_whispering_quartz_cluster", new Vector3(-32f, 2.0f, -8f), 40f, 5.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_custom_whispering_quartz_cluster", new Vector3(32f, 2.0f, -8f), 215f, 5.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_iridescent_crystal", new Vector3(-42f, 2.0f, -26f), 30f, 6.8f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_iridescent_crystal", new Vector3(42f, 2.0f, -26f), 150f, 6.8f),
            }, "MiragemDeVidro");

            var sunGo = new GameObject("Miragem_SolarGoldLight");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = Quaternion.Euler(34f, -42f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.00f, 0.92f, 0.78f, 1f);
            sun.intensity = 1.55f;
            sun.shadows = LightShadows.Soft;

            var bounceGo = new GameObject("Miragem_MirrorTurquoiseBounce");
            bounceGo.transform.SetParent(root, false);
            bounceGo.transform.rotation = Quaternion.Euler(-24f, 138f, 0f);
            var bounce = bounceGo.AddComponent<Light>();
            bounce.type = LightType.Directional;
            bounce.color = new Color(0.28f, 0.88f, 0.92f, 1f);
            bounce.intensity = 0.62f * 0.45f;
            bounce.shadows = LightShadows.None;

            // Iluminacao pratica local nos 7 habitats (pools 44-58m preservando contraste solar)
            AddPointLight(root, "Light_PierSW", new Vector3(MiragemWorldData.PierCenterX, 11f, MiragemWorldData.PierCenterZ), new Color(1.00f, 0.84f, 0.48f), 2.6f, 44f);
            AddPointLight(root, "Light_DunesSouth", new Vector3(MiragemWorldData.DunesCenterX, 12f, MiragemWorldData.DunesCenterZ), new Color(0.98f, 0.88f, 0.64f), 2.4f, 52f);
            AddPointLight(root, "Light_OasisCenter", new Vector3(MiragemWorldData.OasisCenterX, 13f, MiragemWorldData.OasisCenterZ), new Color(0.32f, 0.96f, 0.94f), 2.8f, 48f);
            AddPointLight(root, "Light_CloisterWest", new Vector3(MiragemWorldData.CloisterCenterX, 13f, MiragemWorldData.CloisterCenterZ), new Color(0.92f, 0.94f, 1.00f), 2.6f, 50f);
            AddPointLight(root, "Light_ChessboardNorth", new Vector3(MiragemWorldData.ChessboardCenterX, 14f, MiragemWorldData.ChessboardCenterZ), new Color(0.36f, 0.94f, 0.92f), 2.9f, 56f);
            AddPointLight(root, "Light_QuartzNeedlesEast", new Vector3(MiragemWorldData.QuartzNeedlesCenterX, 14f, MiragemWorldData.QuartzNeedlesCenterZ), new Color(0.56f, 0.98f, 0.96f), 2.8f, 54f);
            AddPointLight(root, "Light_OracleArenaNE", new Vector3(MiragemWorldData.ArenaCenterX, 18f, MiragemWorldData.ArenaCenterZ), new Color(0.72f, 0.36f, 1.00f), 3.4f, 58f);
        }

        private static OpenWorldTerrainBuildResult BuildVitrifiedDesertChunkedTerrain(Transform root)
        {
            var terrainCfg = new BiomeTerrainMaterialConfig
            {
                MaterialName = "Mat_MiragemDeVidro_AAA",
                LayerAlbedoPaths = new[]
                {
                    "Textures/PBR/ground_pbr_04_quartz_singing_sand",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock",
                    "Textures/PBR/ground_pbr_01_sovereign_plaza",
                    "Textures/PBR/ground_terracotta",
                    "Textures/PBR/ground_ice",
                    "Textures/PBR/ground_irrigated"
                },
                LayerNormalPaths = new[]
                {
                    "Textures/PBR/ground_pbr_04_quartz_singing_sand_normal",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock_normal",
                    "Textures/PBR/ground_pbr_01_sovereign_plaza_normal",
                    "Textures/PBR/ground_terracotta_normal",
                    "Textures/PBR/ground_ice_normal",
                    "Textures/PBR/ground_irrigated_normal"
                },
                LayerTints = new[]
                {
                    new Color(0.98f, 0.88f, 0.68f, 1f), // L0: golden mirror-sand
                    new Color(0.54f, 0.90f, 0.92f, 1f), // L1: turquoise quartz crystal vein bedrock
                    new Color(0.94f, 0.93f, 0.96f, 1f), // L2: sovereign plaza medallion marble
                    new Color(0.90f, 0.66f, 0.48f, 1f), // L3: warm sandstone/terracotta cliff (triplanar)
                    new Color(0.92f, 0.97f, 1.00f, 1f), // L4: white salt flat / vitrified ice
                    new Color(0.46f, 0.72f, 0.68f, 1f)  // L5: wet oasis soil
                },
                LayerScales = new[] { 12.0f, 10.0f, 26.0f, 14.0f, 11.0f, 9.0f },
                LayerSmoothness = new[] { 0.56f, 0.68f, 0.72f, 0.28f, 0.84f, 0.78f },
                EmissiveColor = new Color(0.28f, 0.90f, 0.82f, 1f),
                EmissiveIntensity = 1.20f,
                EmissivePulseSpeed = 1.35f,
                WetSmoothness = 0.93f,
                WetDarken = 0.22f,
                MacroStrength = 0.24f,
                HeightBlendContrast = 1.70f,
                TriplanarStartSlope = 0.34f,
                TriplanarSharpness = 4.2f,
                NormalStrength = 1.10f,
                SplatResolution = 1024,
                WorldSizeMeters = MiragemWorldData.HalfExtentMeters * 2f
            };

            return PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                parent: root,
                namePrefix: "MiragemDeVidro",
                sizeMeters: MiragemWorldData.HalfExtentMeters * 2f,
                sampleVisualY: MiragemTerrainSculptRules.SampleTerrainSculptedY,
                sampleSoil: MiragemTerrainSculptRules.ComputeSoilWeights,
                cfg: terrainCfg,
                chunksPerSide: 10,
                quadsPerChunk: 48,
                addMeshColliders: false,
                originOffsetX: 0f,
                originOffsetZ: 0f);
        }

        private void BuildMarbleDecksChessboardAndBridges(Transform root)
        {
            var decksHost = new GameObject("Miragem_MarbleDecksAndBridges");
            decksHost.transform.SetParent(root, false);

            var whiteMarbleMat = _loader.GetOrCreateMirageMaterial(
                "WhiteMarbleDeck", new Color(0.92f, 0.94f, 0.97f, 1f), 0.18f, 0.78f, null,
                "Textures/PBR/ground_pbr_01_sovereign_plaza",
                textureScale: new Vector2(2.75f, 2.75f));
            var goldTrimMat = _loader.GetOrCreateMirageMaterial(
                "GildedOracleTrim", new Color(0.95f, 0.78f, 0.34f, 1f), 0.86f, 0.76f,
                new Color(0.55f, 0.42f, 0.14f) * 0.35f);
            var blackGlassMat = _loader.GetOrCreateMirageMaterial(
                "BlackGlassSquare", new Color(0.08f, 0.10f, 0.16f, 1f), 0.68f, 0.92f,
                new Color(0.18f, 0.08f, 0.32f) * 0.25f);
            var foundationStoneMat = _loader.GetOrCreateMirageMaterial(
                "DeckFoundationStone", new Color(0.76f, 0.74f, 0.70f, 1f), 0.12f, 0.42f, null,
                "Textures/PBR/ground_pbr_01_sovereign_plaza",
                textureScale: new Vector2(24f, 3.0f),
                bumpScale: 1.15f);

            const string marbleTex = "Textures/PBR/ground_pbr_01_sovereign_plaza";
            const string crystalTex = "Textures/PBR/ground_crystal";
            Color whiteTint = new Color(0.92f, 0.94f, 0.97f, 1f);
            Color goldTint = new Color(0.94f, 0.87f, 0.74f, 1f);
            Color crystalTint = new Color(0.70f, 0.92f, 0.95f, 1f);
            Color crystalEm = new Color(0.14f, 0.56f, 0.64f) * 0.32f;

            // 1. Terracos & Ilhas dos 7 Habitats (alinhados 1:1 com SampleWalkableFloorY, tiling 1 tile/4m + saias/pilares)
            CreateEllipseDeck(decksHost.transform, "Deck_01_PierSW", new Vector3(MiragemWorldData.PierCenterX, -0.55f, MiragemWorldData.PierCenterZ), 94f, 94f, 1.1f, GetTiledDeckMaterial("GoldDeck", goldTint, 0.24f, 0.72f, null, marbleTex, 188f, 188f), goldTrimMat, foundationStoneMat);
            CreateEllipseDeck(decksHost.transform, "Deck_02_DunesSouth", new Vector3(MiragemWorldData.DunesCenterX, 0.65f, MiragemWorldData.DunesCenterZ), 130f, 92f, 1.1f, GetTiledDeckMaterial("GoldDeck", goldTint, 0.24f, 0.72f, null, marbleTex, 260f, 184f), goldTrimMat, foundationStoneMat);
            CreateEllipseDeck(decksHost.transform, "Deck_03_OasisCenter", new Vector3(MiragemWorldData.OasisCenterX, 1.45f, MiragemWorldData.OasisCenterZ), 88f, 88f, 1.1f, GetTiledDeckMaterial("CrystalDeck", crystalTint, 0.34f, 0.88f, crystalEm, crystalTex, 176f, 176f), goldTrimMat, foundationStoneMat);
            CreateEllipseDeck(decksHost.transform, "Deck_04_CloisterWest", new Vector3(MiragemWorldData.CloisterCenterX, 1.25f, MiragemWorldData.CloisterCenterZ), 102f, 102f, 1.1f, GetTiledDeckMaterial("WhiteDeck", whiteTint, 0.18f, 0.78f, null, marbleTex, 204f, 204f), goldTrimMat, foundationStoneMat);
            CreateEllipseDeck(decksHost.transform, "Deck_05_ChessboardNorth", new Vector3(MiragemWorldData.ChessboardCenterX, 2.05f, MiragemWorldData.ChessboardCenterZ), 122f, 98f, 1.1f, GetTiledDeckMaterial("WhiteDeck", whiteTint, 0.18f, 0.78f, null, marbleTex, 244f, 196f), goldTrimMat, foundationStoneMat);
            CreateEllipseDeck(decksHost.transform, "Deck_06_QuartzNeedlesEast", new Vector3(MiragemWorldData.QuartzNeedlesCenterX, 2.25f, MiragemWorldData.QuartzNeedlesCenterZ), 102f, 118f, 1.1f, GetTiledDeckMaterial("CrystalDeck", crystalTint, 0.34f, 0.88f, crystalEm, crystalTex, 204f, 236f), goldTrimMat, foundationStoneMat);
            CreateEllipseDeck(decksHost.transform, "Deck_07a_AntechamberNE", new Vector3(MiragemWorldData.AntechamberCenterX, 3.45f, MiragemWorldData.AntechamberCenterZ), 50f, 50f, 1.1f, GetTiledDeckMaterial("WhiteDeck", whiteTint, 0.18f, 0.78f, null, marbleTex, 100f, 100f), goldTrimMat, foundationStoneMat);
            CreateEllipseDeck(decksHost.transform, "Deck_07b_OracleArenaNE", new Vector3(MiragemWorldData.ArenaCenterX, 3.40f, MiragemWorldData.ArenaCenterZ), MiragemWorldData.ArenaRadius, MiragemWorldData.ArenaRadius, 1.2f, GetTiledDeckMaterial("CrystalDeck", crystalTint, 0.34f, 0.88f, crystalEm, crystalTex, MiragemWorldData.ArenaRadius * 2f, MiragemWorldData.ArenaRadius * 2f), goldTrimMat, foundationStoneMat);

            // Tabuleiro Monumental 8x8 de vidro preto e ouro no Habitat 5 (Norte)
            BuildGrandBlackAndGoldChessboard(decksHost.transform, new Vector3(MiragemWorldData.ChessboardCenterX, 2.62f, MiragemWorldData.ChessboardCenterZ), blackGlassMat, whiteMarbleMat, goldTrimMat);

            // 2. Pontes Suspensas de Correntes & Bancos de Areia Cristalina (13 segmentos ciclicos, tiling 1 tile/4m + pilares)
            CreateBridgeRamp(decksHost.transform, "Bridge_SW_Dunes", new Vector3(-264f, 0.0f, -340f), new Vector3(-52f, 1.2f, -340f), 50f, goldTint, 0.24f, 0.72f, null, marbleTex, goldTrimMat, foundationStoneMat);
            CreateBridgeRamp(decksHost.transform, "Bridge_SW_Cloister", new Vector3(-340f, 0.0f, -260f), new Vector3(-330f, 1.8f, -10f), 46f, whiteTint, 0.18f, 0.78f, null, marbleTex, goldTrimMat, foundationStoneMat);
            CreateBridgeRamp(decksHost.transform, "ChainBridge_SW_Oasis", new Vector3(-276f, 0.0f, -276f), new Vector3(-56f, 2.0f, -56f), 34f, whiteTint, 0.18f, 0.78f, null, marbleTex, goldTrimMat, foundationStoneMat);
            CreateBridgeRamp(decksHost.transform, "Bridge_Dunes_Oasis", new Vector3(42f, 1.2f, -262f), new Vector3(16f, 2.0f, -72f), 32f, crystalTint, 0.34f, 0.88f, crystalEm, crystalTex, goldTrimMat, foundationStoneMat);
            CreateBridgeRamp(decksHost.transform, "ChainBridge_Dunes_Quartz", new Vector3(148f, 1.2f, -290f), new Vector3(294f, 2.8f, -146f), 32f, crystalTint, 0.34f, 0.88f, crystalEm, crystalTex, goldTrimMat, foundationStoneMat);
            CreateBridgeRamp(decksHost.transform, "ChainBridge_Cloister_Oasis", new Vector3(-238f, 1.8f, 56f), new Vector3(-72f, 2.0f, 18f), 32f, whiteTint, 0.18f, 0.78f, null, marbleTex, goldTrimMat, foundationStoneMat);
            CreateBridgeRamp(decksHost.transform, "Bridge_Cloister_Chessboard", new Vector3(-278f, 1.8f, 152f), new Vector3(-146f, 2.6f, 290f), 36f, whiteTint, 0.18f, 0.78f, null, marbleTex, goldTrimMat, foundationStoneMat);
            CreateBridgeRamp(decksHost.transform, "ChainBridge_Oasis_Chessboard", new Vector3(-16f, 2.0f, 74f), new Vector3(-48f, 2.6f, 252f), 32f, crystalTint, 0.34f, 0.88f, crystalEm, crystalTex, goldTrimMat, foundationStoneMat);
            CreateBridgeRamp(decksHost.transform, "ChainBridge_Oasis_Quartz", new Vector3(76f, 2.0f, -14f), new Vector3(248f, 2.8f, -44f), 32f, crystalTint, 0.34f, 0.88f, crystalEm, crystalTex, goldTrimMat, foundationStoneMat);
            CreateBridgeRamp(decksHost.transform, "ChainBridge_Oasis_Antechamber", new Vector3(52f, 2.0f, 52f), new Vector3(196f, 4.0f, 196f), 38f, crystalTint, 0.34f, 0.88f, crystalEm, crystalTex, goldTrimMat, foundationStoneMat);
            CreateBridgeRamp(decksHost.transform, "Bridge_Chessboard_Antechamber", new Vector3(44f, 2.6f, 326f), new Vector3(186f, 4.0f, 240f), 32f, crystalTint, 0.34f, 0.88f, crystalEm, crystalTex, goldTrimMat, foundationStoneMat);
            CreateBridgeRamp(decksHost.transform, "Bridge_Quartz_Antechamber", new Vector3(316f, 2.8f, 46f), new Vector3(240f, 4.0f, 186f), 32f, crystalTint, 0.34f, 0.88f, crystalEm, crystalTex, goldTrimMat, foundationStoneMat);
            CreateBridgeRamp(decksHost.transform, "Bridge_Seal_ArenaNE", new Vector3(252f, 4.0f, 252f), new Vector3(290f, 4.0f, 290f), 36f, crystalTint, 0.34f, 0.88f, crystalEm, crystalTex, goldTrimMat, foundationStoneMat);

            // 3. Quatro amplas calcadas deserticas cardinais (N/S/L/O, 48m de largura ate +/-980m, alinhadas 1:1 com SampleWalkableFloorY)
            float cwEnd = MiragemWorldData.OuterCausewayEndMeters - 2f;
            float cwWidth = MiragemWorldData.OuterCausewayHalfWidthMeters * 2f;
            CreateBridgeRamp(decksHost.transform, "Causeway_Outer_South", new Vector3(0f, 1.2f, -410f), new Vector3(0f, 0.4f, -cwEnd), cwWidth, goldTint, 0.24f, 0.72f, null, marbleTex, goldTrimMat, foundationStoneMat);
            CreateBridgeRamp(decksHost.transform, "Causeway_Outer_North", new Vector3(0f, 2.6f, 415f), new Vector3(0f, 0.8f, cwEnd), cwWidth, whiteTint, 0.18f, 0.78f, null, marbleTex, goldTrimMat, foundationStoneMat);
            CreateBridgeRamp(decksHost.transform, "Causeway_Outer_West", new Vector3(-385f, 1.8f, 0f), new Vector3(-cwEnd, 0.6f, 0f), cwWidth, whiteTint, 0.18f, 0.78f, null, marbleTex, goldTrimMat, foundationStoneMat);
            CreateBridgeRamp(decksHost.transform, "Causeway_Outer_East", new Vector3(412f, 2.8f, 0f), new Vector3(cwEnd, 1.0f, 0f), cwWidth, crystalTint, 0.34f, 0.88f, crystalEm, crystalTex, goldTrimMat, foundationStoneMat);
        }

        private Material GetTiledDeckMaterial(string prefix, Color color, float metallic, float smoothness, Color? emission, string texPath, float sizeX, float sizeZ)
        {
            const float metersPerTile = 4.0f;
            float tileX = Mathf.Max(1f, Mathf.Round(sizeX / metersPerTile));
            float tileZ = Mathf.Max(1f, Mathf.Round(sizeZ / metersPerTile));
            return _loader.GetOrCreateMirageMaterial(
                $"{prefix}_{Mathf.RoundToInt(tileX)}x{Mathf.RoundToInt(tileZ)}",
                color, metallic, smoothness, emission, texPath,
                textureScale: new Vector2(tileX, tileZ),
                bumpScale: 1.0f);
        }

        private static void BuildGrandBlackAndGoldChessboard(Transform parent, Vector3 center, Material blackMat, Material whiteMat, Material goldMat)
        {
            var boardHost = new GameObject("Miragem_GrandChessboard_8x8");
            boardHost.transform.SetParent(parent, false);
            boardHost.transform.position = center;

            var frame = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            frame.name = "Chessboard_GoldBorder";
            DestroySafe(frame.GetComponent<Collider>());
            frame.transform.SetParent(boardHost.transform, false);
            frame.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            frame.transform.localScale = new Vector3(92f, 0.08f, 92f);
            frame.GetComponent<MeshRenderer>().sharedMaterial = goldMat;

            const int n = 8;
            const float tileSize = 11.0f;
            float startOffset = -((n - 1) * tileSize) * 0.5f;
            for (int r = 0; r < n; r++)
            {
                for (int c = 0; c < n; c++)
                {
                    bool isBlack = (r + c) % 2 == 0;
                    var tile = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                    tile.name = $"ChessTile_{r}_{c}";
                    DestroySafe(tile.GetComponent<Collider>());
                    tile.transform.SetParent(boardHost.transform, false);
                    tile.transform.localPosition = new Vector3(startOffset + c * tileSize, 0.03f, startOffset + r * tileSize);
                    tile.transform.localScale = new Vector3(tileSize - 0.24f, 0.06f, tileSize - 0.24f);
                    var mr = tile.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = isBlack ? blackMat : whiteMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = true;
                }
            }
        }

        private void BuildColossalGoldenChains(Transform root)
        {
            var chainsHost = new GameObject("Miragem_ColossalSuspendedChains");
            chainsHost.transform.SetParent(root, false);

            var chainGoldMat = _loader.GetOrCreateMirageMaterial(
                "ColossalChainGold",
                new Color(0.84f, 0.68f, 0.30f, 1f),
                0.88f, 0.62f,
                new Color(0.32f, 0.24f, 0.08f) * 0.25f,
                "Textures/PBR/mat_titanium_hull",
                textureScale: new Vector2(1f, 2f),
                bumpScale: 1.0f);

            Vector3[,] anchors =
            {
                { new Vector3(-280f, 2f, -264f), new Vector3(-230f, 64f, -200f) },
                { new Vector3(-118f, 3f, -118f), new Vector3(-120f, 62f, -120f) },
                { new Vector3(-68f, 4f, -68f),   new Vector3(-120f, 62f, -120f) },
                { new Vector3(68f, 4f, 68f),     new Vector3(160f, 68f, 120f) },
                { new Vector3(196f, 6f, 196f),   new Vector3(160f, 68f, 120f) },
                { new Vector3(160f, 2f, -280f),  new Vector3(120f, 64f, -160f) },
                { new Vector3(280f, 4f, -158f),  new Vector3(210f, 66f, -240f) },
                { new Vector3(-140f, 4f, 260f),  new Vector3(-150f, 68f, 180f) }
            };

            for (int c = 0; c < anchors.GetLength(0); c++)
            {
                Vector3 a = anchors[c, 0];
                Vector3 b = anchors[c, 1];
                int links = 16;
                for (int i = 0; i < links; i++)
                {
                    float t = (i + 0.5f) / links;
                    Vector3 p = Vector3.Lerp(a, b, t);
                    p.y -= Mathf.Sin(t * Mathf.PI) * 5.2f;
                    Vector3 nextP = Vector3.Lerp(a, b, Mathf.Min(1f, t + 0.05f));
                    nextP.y -= Mathf.Sin(Mathf.Min(1f, t + 0.05f) * Mathf.PI) * 5.2f;
                    Vector3 dir = (nextP - p).normalized;

                    var link = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                    link.name = $"Chain_{c + 1:00}_Link_{i:00}";
                    DestroySafe(link.GetComponent<Collider>());
                    link.transform.SetParent(chainsHost.transform, false);
                    link.transform.position = p;
                    if (dir.sqrMagnitude > 0.001f)
                        link.transform.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, (i % 2 == 0) ? 0f : 90f);
                    link.transform.localScale = new Vector3(1.4f, 0.6f, 4.8f);
                    var mr = link.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = chainGoldMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        private void BuildMirrorSeaAndPsychicRifts(Transform root, MiragemBuiltWorld built)
        {
            var mirrorHost = new GameObject("Miragem_VitrifiedMirrorSea");
            mirrorHost.transform.SetParent(root, false);

            bool hasUnifiedWater = RealisticWaterSurfaceLibrary.LoadUnifiedShader() != null;
            Material mirrorMat;
            Material psychicMat;

            if (hasUnifiedWater)
            {
                mirrorMat = RealisticWaterSurfaceLibrary.CreateWaterMaterial(
                    RealisticWaterPreset.OasisTeal,
                    "MAT_Miragem_MirrorSea_Water",
                    useUvEdgeFallback: false);
                psychicMat = RealisticWaterSurfaceLibrary.CreateWaterMaterial(
                    RealisticWaterPreset.DreamAstralBlue,
                    "MAT_Miragem_PsychicRift_Water",
                    useUvEdgeFallback: false);
                if (psychicMat.HasProperty("_ShallowColor")) psychicMat.SetColor("_ShallowColor", new Color(0.56f, 0.22f, 0.90f, 0.54f));
                if (psychicMat.HasProperty("_DeepColor")) psychicMat.SetColor("_DeepColor", new Color(0.14f, 0.04f, 0.28f, 0.88f));
                if (psychicMat.HasProperty("_FoamColor")) psychicMat.SetColor("_FoamColor", new Color(0.84f, 0.66f, 1.00f, 0.82f));
                if (psychicMat.HasProperty("_FresnelColor")) psychicMat.SetColor("_FresnelColor", new Color(0.74f, 0.44f, 1.00f, 1.00f));
                if (psychicMat.HasProperty("_CausticColor")) psychicMat.SetColor("_CausticColor", new Color(0.86f, 0.48f, 1.25f, 1.00f));
                if (psychicMat.HasProperty("_ScatterColor")) psychicMat.SetColor("_ScatterColor", new Color(0.62f, 0.26f, 0.98f, 1.00f));
            }
            else
            {
                mirrorMat = CreateFresnelFallbackWaterMaterial(
                    "MirrorGlassSea_Fresnel",
                    new Color(0.16f, 0.66f, 0.72f, 0.78f),
                    0.35f, 0.96f,
                    new Color(0.14f, 0.58f, 0.66f) * 0.42f,
                    "Textures/PBR/ground_pbr_06_liquid_aether_shallows",
                    new Vector2(36f, 36f));
                psychicMat = CreateFresnelFallbackWaterMaterial(
                    "PsychicAmethystRift_Fresnel",
                    new Color(0.54f, 0.22f, 0.90f, 0.76f),
                    0.28f, 0.92f,
                    new Color(0.64f, 0.28f, 1.00f) * 0.95f,
                    "Textures/PBR/mat_crystal_energy",
                    new Vector2(16f, 16f));
            }

            built.AnimatedMirrorMaterials.Add(mirrorMat);
            built.AnimatedMirrorMaterials.Add(psychicMat);

            if (Application.isPlaying && Camera.main != null)
                RealisticWaterSurfaceLibrary.EnsureCameraWaterFeatures(Camera.main);

            // 1. Grande Mar de Vidro diagonal (NO <-> SE) filtrado estritamente pelo canal (zero spill em solo seco)
            const float worldSize = MiragemWorldData.HalfExtentMeters * 2f;
            const float halfSize = MiragemWorldData.HalfExtentMeters;
            var diagMesh = RealisticWaterSurfaceLibrary.CreateFilteredWaterGridMesh(
                "Miragem_MirrorSea_Diag_Mesh",
                worldSize,
                worldSize,
                cellSize: 10f,
                includeCell: (cx, cz) =>
                {
                    float wx = cx - halfSize;
                    float wz = cz - halfSize;
                    float diagDist = Mathf.Abs(wx + wz) * 0.70710678f;
                    float distCenter = Mathf.Sqrt(wx * wx + wz * wz);
                    if (diagDist >= 94.5f || distCenter <= 91.0f) return false;
                    float da = Mathf.Sqrt(
                        (wx - MiragemWorldData.ArenaCenterX) * (wx - MiragemWorldData.ArenaCenterX) +
                        (wz - MiragemWorldData.ArenaCenterZ) * (wz - MiragemWorldData.ArenaCenterZ));
                    // Fosso circular da Arena e renderizado com sua propria malha anelar dedicada
                    return !(da > MiragemWorldData.ArenaRadius + 1f && da < MiragemWorldData.ArenaRadius + 36.5f);
                });
            CreateWaterMeshObject(mirrorHost.transform, "MirrorSea_Diagonal_NW_SE", new Vector3(-halfSize, -4.40f, -halfSize), diagMesh, mirrorMat);

            // 2. Fosso circular espelhado ao redor da Arena NE (anel 54.5m..92.0m exato, zero cubo seco)
            var moatMesh = CreateWaterAnnulusMesh(
                "Miragem_ArenaNE_Moat_Mesh",
                innerRadius: MiragemWorldData.ArenaRadius - 1.5f,
                outerRadius: MiragemWorldData.ArenaRadius + 36.0f,
                rings: 8,
                sectors: 64);
            CreateWaterMeshObject(
                mirrorHost.transform,
                "MirrorSea_ArenaNE_Moat",
                new Vector3(MiragemWorldData.ArenaCenterX, -4.15f, MiragemWorldData.ArenaCenterZ),
                moatMesh,
                mirrorMat);

            // 3. Fendas psiquicas ametista filtradas exatamente pela geometria de IsPsychicMirageRift
            var riftMesh = RealisticWaterSurfaceLibrary.CreateFilteredWaterGridMesh(
                "Miragem_PsychicRifts_Mesh",
                worldSize,
                worldSize,
                cellSize: 8f,
                includeCell: (cx, cz) => MiragemWorldData.IsPsychicMirageRift(cx - halfSize, cz - halfSize));
            CreateWaterMeshObject(mirrorHost.transform, "PsychicRifts_FilteredWater", new Vector3(-halfSize, -3.55f, -halfSize), riftMesh, psychicMat);
        }

        private void BuildCelestialArmillarySkyAndPrism(Transform root, MiragemBuiltWorld built)
        {
            var skyHost = new GameObject("Miragem_CelestialArmillarySky");
            skyHost.transform.SetParent(root, false);

            var goldRingMat = _loader.GetOrCreateMirageMaterial(
                "ArmillaryGoldCyan",
                new Color(0.84f, 0.94f, 1.00f, 1f),
                0.78f, 0.90f,
                new Color(0.32f, 0.88f, 0.96f) * 1.45f);

            var prismCrystalMat = _loader.GetOrCreateMirageMaterial(
                "GiantTurquoisePrism",
                new Color(0.34f, 0.92f, 0.90f, 0.92f),
                0.52f, 0.96f,
                new Color(0.24f, 0.86f, 0.88f) * 1.15f,
                "Textures/PBR/mat_crystal_energy",
                textureScale: new Vector2(6f, 10f));

            // Prisma Monumental Flutuante atras da Catedral NE
            var prismRoot = new GameObject("Miragem_GiantGlassPrism");
            prismRoot.transform.SetParent(skyHost.transform, false);
            prismRoot.transform.position = new Vector3(398f, 92f, 424f);
            var upper = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            upper.name = "PrismCore";
            DestroySafe(upper.GetComponent<Collider>());
            upper.transform.SetParent(prismRoot.transform, false);
            upper.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
            upper.transform.localScale = new Vector3(54f, 96f, 54f);
            var pmr = upper.GetComponent<MeshRenderer>();
            pmr.sharedMaterial = prismCrystalMat;
            pmr.shadowCastingMode = ShadowCastingMode.Off;
            built.GiantGlassPrism = prismRoot.transform;

            // 4 Esferas Armilares Celestiais escaladas para o mundo 1000m
            Vector4[] armillaryOrbs =
            {
                new Vector4(-320f, 148f, 220f, 32f),
                new Vector4(-120f, 188f, 340f, 26f),
                new Vector4(260f, 166f, 240f, 36f),
                new Vector4(360f, 118f, -140f, 24f)
            };
            for (int i = 0; i < armillaryOrbs.Length; i++)
            {
                Vector3 center = new Vector3(armillaryOrbs[i].x, armillaryOrbs[i].y, armillaryOrbs[i].z);
                float rad = armillaryOrbs[i].w;
                var orbHost = new GameObject($"CelestialArmillaryOrb_{i + 1:00}");
                orbHost.transform.SetParent(skyHost.transform, false);
                orbHost.transform.position = center;

                var core = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
                core.name = "StarCore";
                DestroySafe(core.GetComponent<Collider>());
                core.transform.SetParent(orbHost.transform, false);
                core.transform.localScale = Vector3.one * (rad * 0.45f);
                var cmr = core.GetComponent<MeshRenderer>();
                var sh = Resources.Load<Shader>("Shaders/Environment/PD_PlanetAtmosphere")
                      ?? Shader.Find("Universal Render Pipeline/Unlit");
                var cmat = new Material(sh) { name = $"MAT_Miragem_OrbCore_{i}" };
                if (cmat.HasProperty("_AtmosphereColor")) cmat.SetColor("_AtmosphereColor", new Color(0.42f, 0.94f, 1.00f, 0.85f));
                if (cmat.HasProperty("_FresnelPower")) cmat.SetFloat("_FresnelPower", 2.0f);
                if (cmat.HasProperty("_Intensity")) cmat.SetFloat("_Intensity", 1.25f);
                if (cmat.HasProperty("_BaseColor")) cmat.SetColor("_BaseColor", new Color(0.65f, 0.96f, 1.00f, 0.72f));
                cmr.sharedMaterial = cmat;
                cmr.shadowCastingMode = ShadowCastingMode.Off;

                built.SkyArmillaryRings.Add(CreateSkyArmillaryRing(orbHost.transform, "RingA", rad, 1.2f, Quaternion.Euler(22f, 15f, 0f), goldRingMat));
                built.SkyArmillaryRings.Add(CreateSkyArmillaryRing(orbHost.transform, "RingB", rad * 0.82f, 0.9f, Quaternion.Euler(-48f, 60f, 25f), goldRingMat));
                built.SkyArmillaryRings.Add(CreateSkyArmillaryRing(orbHost.transform, "RingC", rad * 0.64f, 0.8f, Quaternion.Euler(70f, -30f, 55f), goldRingMat));
            }

            // Faixas de Aurora sobre o horizonte norte (reposicionadas para a borda externa de 2000m)
            var auroraMat = _loader.GetOrCreateMirageMaterial(
                "AuroraCurtain",
                new Color(0.18f, 0.92f, 0.78f, 0.75f),
                0.05f, 0.90f,
                new Color(0.18f, 0.96f, 0.80f) * 1.35f);
            for (int a = 0; a < 5; a++)
            {
                var band = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                band.name = $"AuroraRibbon_{a + 1:00}";
                DestroySafe(band.GetComponent<Collider>());
                band.transform.SetParent(skyHost.transform, false);
                band.transform.position = new Vector3(-680f + a * 340f, 240f + (a % 2) * 28f, 880f - Mathf.Abs(a - 2) * 72f);
                band.transform.rotation = Quaternion.Euler(8f, -18f + a * 9f, 12f - a * 6f);
                band.transform.localScale = new Vector3(320f, 64f, 1.4f);
                var amr = band.GetComponent<MeshRenderer>();
                amr.sharedMaterial = auroraMat;
                amr.shadowCastingMode = ShadowCastingMode.Off;
                amr.receiveShadows = false;
            }

            // Mantas etereas planando sobre o Mar de Vidro
            string faunaAssetKey = "fauna_ether_manta_ray";
            var faunaPrefab = Resources.Load<GameObject>("Models/AureaNexo/Fauna/fauna_ether_manta_ray");
            if (faunaPrefab == null)
            {
                faunaAssetKey = "fauna_prism_imperial_owl";
                faunaPrefab = Resources.Load<GameObject>("Models/AureaNexo/Fauna/fauna_prism_imperial_owl");
            }
            if (faunaPrefab != null)
            {
                var aureaLoader = new AureaNexoAssetSlotLoader();
                for (int i = 0; i < 8; i++)
                {
                    var creature = UnityEngine.Object.Instantiate(faunaPrefab, skyHost.transform);
                    creature.name = $"SkyEtherFauna_{i + 1:00}";
                    foreach (var c in creature.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                    if (!aureaLoader.ApplyAssetMaterials(creature, faunaAssetKey))
                        AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(creature, faunaAssetKey);
                    creature.transform.localScale = Vector3.one * (i % 2 == 0 ? 2.4f : 1.75f);
                    float ang = (i / 8f) * Mathf.PI * 2f;
                    float rad = 160f + (i % 4) * 58f;
                    float h = 58f + (i % 3) * 18f;
                    float spd = (i % 2 == 0 ? 1f : -1f) * (0.06f + (i % 3) * 0.018f);
                    creature.transform.position = new Vector3(Mathf.Cos(ang) * rad, h, Mathf.Sin(ang) * rad);
                    built.SkyFauna.Add((creature.transform, ang, rad, h, spd));
                }
            }
        }

        private static void BuildLuminousSandAndMirageParticles(Transform root)
        {
            var vfxHost = new GameObject("Vfx_Miragem_LocalizedDesertAndMirage");
            vfxHost.transform.SetParent(root, false);

            var shimmerMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial(
                "MAT_Miragem_ShimmerMotes", new Color(0.42f, 0.96f, 0.94f, 0.85f), additive: true);
            var sandMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial(
                "MAT_Miragem_WindSandVeil", new Color(0.96f, 0.84f, 0.60f, 0.34f), additive: false);
            var mistMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial(
                "MAT_Miragem_CascadeMist", new Color(0.74f, 0.96f, 0.98f, 0.32f), additive: false);
            var riftMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial(
                "MAT_Miragem_RiftVapor", new Color(0.68f, 0.34f, 1.00f, 0.38f), additive: true);

            // Oasis: motes espelhados turquesa + nevoa fresca das cascatas
            CreateLocalParticleEmitter(vfxHost.transform, "Vfx_Oasis_ShimmerMotes",
                new Vector3(MiragemWorldData.OasisCenterX, 4.2f, MiragemWorldData.OasisCenterZ),
                new Vector3(112f, 14f, 112f), 26f, 220,
                new Vector2(4.5f, 8.5f), new Vector2(0.5f, 1.5f), new Vector2(0.24f, 0.56f),
                new Color(0.32f, 0.96f, 0.90f, 0.86f), new Color(0.84f, 0.98f, 1.00f, 0.72f),
                new Vector3(0.4f, 0.7f, 0.3f), new Vector3(1.2f, 1.6f, 1.0f), shimmerMat);
            CreateLocalParticleEmitter(vfxHost.transform, "Vfx_Oasis_CascadeMist_NW",
                new Vector3(-63f, 0.4f, 61f), new Vector3(26f, 8f, 26f), 14f, 110,
                new Vector2(3.5f, 6.2f), new Vector2(0.4f, 1.2f), new Vector2(1.4f, 3.2f),
                new Color(0.74f, 0.96f, 0.98f, 0.30f), new Color(0.46f, 0.88f, 0.92f, 0.22f),
                new Vector3(-0.6f, 0.6f, -0.4f), new Vector3(0.6f, 1.4f, 0.6f), mistMat);
            CreateLocalParticleEmitter(vfxHost.transform, "Vfx_Oasis_CascadeMist_SE",
                new Vector3(63f, 0.4f, -61f), new Vector3(26f, 8f, 26f), 14f, 110,
                new Vector2(3.5f, 6.2f), new Vector2(0.4f, 1.2f), new Vector2(1.4f, 3.2f),
                new Color(0.74f, 0.96f, 0.98f, 0.30f), new Color(0.46f, 0.88f, 0.92f, 0.22f),
                new Vector3(0.6f, 0.6f, 0.4f), new Vector3(1.2f, 1.4f, 1.0f), mistMat);

            // Claustro & corredor Pier/Dunas: veu de areia dourada levada pelo vento do deserto
            CreateLocalParticleEmitter(vfxHost.transform, "Vfx_Cloister_WindSand",
                new Vector3(MiragemWorldData.CloisterCenterX, 3.6f, MiragemWorldData.CloisterCenterZ),
                new Vector3(135f, 10f, 135f), 28f, 220,
                new Vector2(4.2f, 7.6f), new Vector2(2.4f, 5.2f), new Vector2(0.75f, 2.2f),
                new Color(0.98f, 0.86f, 0.60f, 0.34f), new Color(0.90f, 0.78f, 0.54f, 0.22f),
                new Vector3(3.8f, 0.1f, 1.2f), new Vector3(6.8f, 0.5f, 2.6f), sandMat);
            CreateLocalParticleEmitter(vfxHost.transform, "Vfx_PierDunes_WindSand",
                new Vector3(-140f, 2.4f, -340f),
                new Vector3(260f, 10f, 110f), 32f, 240,
                new Vector2(4.0f, 7.5f), new Vector2(2.8f, 5.8f), new Vector2(0.90f, 2.6f),
                new Color(0.98f, 0.86f, 0.58f, 0.32f), new Color(0.88f, 0.76f, 0.52f, 0.20f),
                new Vector3(4.6f, 0.1f, 1.0f), new Vector3(7.8f, 0.4f, 2.4f), sandMat);

            // Arena NE: particulas iridescentes ciano/ametista do Oraculo Silencioso
            CreateLocalParticleEmitter(vfxHost.transform, "Vfx_Arena_OracleShimmerMotes",
                new Vector3(MiragemWorldData.ArenaCenterX, 6.2f, MiragemWorldData.ArenaCenterZ),
                new Vector3(130f, 18f, 130f), 28f, 240,
                new Vector2(4.5f, 8.8f), new Vector2(0.6f, 1.8f), new Vector2(0.24f, 0.58f),
                new Color(0.46f, 0.94f, 0.98f, 0.82f), new Color(0.76f, 0.44f, 1.00f, 0.80f),
                new Vector3(0.4f, 0.8f, 0.4f), new Vector3(1.4f, 1.9f, 1.4f), shimmerMat);

            // Fendas psiquicas ametista: plumas leves de vapor
            CreateLocalParticleEmitter(vfxHost.transform, "Vfx_RiftVapor_SW",
                new Vector3(-190f, -2.2f, -165f), new Vector3(110f, 6f, 26f), 10f, 80,
                new Vector2(3.5f, 6.0f), new Vector2(0.4f, 1.0f), new Vector2(1.2f, 2.8f),
                new Color(0.66f, 0.32f, 1.00f, 0.36f), new Color(0.42f, 0.20f, 0.78f, 0.22f),
                new Vector3(-0.4f, 0.9f, -0.3f), new Vector3(0.4f, 1.8f, 0.3f), riftMat);
            CreateLocalParticleEmitter(vfxHost.transform, "Vfx_RiftVapor_NE",
                new Vector3(160f, -2.2f, 150f), new Vector3(110f, 6f, 26f), 10f, 80,
                new Vector2(3.5f, 6.0f), new Vector2(0.4f, 1.0f), new Vector2(1.2f, 2.8f),
                new Color(0.66f, 0.32f, 1.00f, 0.36f), new Color(0.42f, 0.20f, 0.78f, 0.22f),
                new Vector3(-0.4f, 0.9f, 0.3f), new Vector3(0.4f, 1.8f, 0.3f), riftMat);
            CreateLocalParticleEmitter(vfxHost.transform, "Vfx_RiftVapor_North",
                new Vector3(-55f, -2.2f, 462f), new Vector3(220f, 6f, 24f), 14f, 100,
                new Vector2(3.5f, 6.0f), new Vector2(0.4f, 1.0f), new Vector2(1.4f, 3.0f),
                new Color(0.66f, 0.32f, 1.00f, 0.36f), new Color(0.42f, 0.20f, 0.78f, 0.22f),
                new Vector3(0.3f, 0.9f, -0.3f), new Vector3(0.9f, 1.8f, 0.3f), riftMat);
        }

        private static void CreateLocalParticleEmitter(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 boxScale,
            float rateOverTime,
            int maxParticles,
            Vector2 lifetimeRange,
            Vector2 speedRange,
            Vector2 sizeRange,
            Color colorA,
            Color colorB,
            Vector3 velMin,
            Vector3 velMax,
            Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetimeRange.x, lifetimeRange.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedRange.x, speedRange.y);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeRange.x, sizeRange.y);
            main.maxParticles = maxParticles;
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);

            var emission = ps.emission;
            emission.rateOverTime = rateOverTime;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxScale;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(velMin.x, velMax.x);
            vel.y = new ParticleSystem.MinMaxCurve(velMin.y, velMax.y);
            vel.z = new ParticleSystem.MinMaxCurve(velMin.z, velMax.z);

            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (ren != null && mat != null)
            {
                ren.sharedMaterial = mat;
                ren.shadowCastingMode = ShadowCastingMode.Off;
                ren.receiveShadows = false;
            }
        }

        private void WireInteractablesAndLandmarks(MiragemBuiltWorld built)
        {
            if (built?.AssetReport == null) return;

            for (int i = 0; i < built.AssetReport.Slots.Count; i++)
            {
                var pop = built.AssetReport.Slots[i];
                var spec = pop.Spec;
                if (spec == null || pop.RootObject == null) continue;

                if (spec.IsInteractable)
                {
                    var st = pop.RootObject.AddComponent<MiragemInteractableStation>();
                    st.SlotId = spec.SlotId;
                    st.InteractKind = spec.InteractKind;
                    st.InteractRefId = spec.InteractRefId;
                    st.SearchRadiusMeters = spec.InteractRadiusMeters;
                    st.DisplayNamePt = spec.DisplayNamePt;
                    st.DisplayNameEn = spec.DisplayNameEn;
                    built.Interactables.Add(st);
                }

                switch (spec.InteractKind)
                {
                    case MiragemInteractKind.Checkpoint:
                        var cpVis = pop.RootObject.GetComponentInChildren<CheckpointMonolithVisual>(true);
                        if (cpVis != null && !string.IsNullOrEmpty(spec.InteractRefId))
                            built.Checkpoints[spec.InteractRefId] = cpVis;
                        break;

                    case MiragemInteractKind.ChessRook:
                    case MiragemInteractKind.ChessBishop:
                    case MiragemInteractKind.ChessKing:
                    {
                        var beacon = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
                        beacon.name = "PropheticChessBeacon";
                        DestroySafe(beacon.GetComponent<Collider>());
                        beacon.transform.SetParent(pop.RootObject.transform, false);
                        beacon.transform.localPosition = new Vector3(0f, 4.35f, 0f);
                        beacon.transform.localScale = Vector3.one * 0.78f;
                        var mr = beacon.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = new Material(_loader.GetOrCreateMirageMaterial(
                            "ChessBeacon_" + spec.SlotId,
                            new Color(0.76f, 0.24f, 1.00f, 1f), 0.15f, 0.92f,
                            new Color(0.72f, 0.22f, 1.00f) * 2.8f));
                        built.ChessBeacons[spec.InteractKind] = mr;
                        PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                            pop.RootObject, PlanetDiscover.Core.World.EtherealMistTheme.CosmicPortal, 0.90f, 0.75f);
                        break;
                    }

                    case MiragemInteractKind.LabyrinthSeal:
                    {
                        built.BlindSpotSealVisualRoot = pop.RootObject;
                        var barrier = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                        barrier.name = "BlindSpotSeal_PsychicBarrier";
                        barrier.transform.SetParent(pop.RootObject.transform, false);
                        barrier.transform.localPosition = new Vector3(0f, 4.8f, 0f);
                        barrier.transform.localScale = new Vector3(36f, 9.5f, 1.2f);
                        var bmr = barrier.GetComponent<MeshRenderer>();
                        bmr.sharedMaterial = BiomeVisualPolishUtility.CreateTranslucentEnergyBarrierMaterial(
                            "MAT_Miragem_BlindSpotSealBarrier",
                            new Color(0.32f, 0.62f, 0.96f, 0.24f),
                            new Color(0.40f, 0.84f, 0.98f) * 1.00f);
                        built.BlindSpotSealEnergyBarrier = barrier;
                        break;
                    }

                    case MiragemInteractKind.TreasureChest:
                    case MiragemInteractKind.SuperChest:
                        if (!string.IsNullOrEmpty(spec.InteractRefId))
                            built.ChestRoots[spec.InteractRefId] = pop.RootObject;
                        break;

                    case MiragemInteractKind.FutureCrystalAltar:
                        built.FutureCrystalAltarRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "FutureCrystalGlow", new Vector3(0f, 2.5f, 0f), new Color(0.68f, 0.30f, 1.00f), 3.8f, 28f);
                        PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                            pop.RootObject, PlanetDiscover.Core.World.EtherealMistTheme.TemporalAmethyst, 1.18f, 0.96f);
                        break;

                    case MiragemInteractKind.LucienCompanion:
                        built.LucienNpcRoot = pop.RootObject;
                        break;

                    case MiragemInteractKind.ElienDilemma:
                        built.ElienNpcRoot = pop.RootObject;
                        break;
                }
            }
        }

        private static void CreateEllipseDeck(
            Transform parent,
            string name,
            Vector3 center,
            float radiusX,
            float radiusZ,
            float height,
            Material deckMat,
            Material trimMat,
            Material foundationStoneMat)
        {
            var cyl = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            cyl.name = name;
            cyl.transform.SetParent(parent, false);
            cyl.transform.position = center;
            cyl.transform.localScale = new Vector3(radiusX * 2f, height * 0.5f, radiusZ * 2f);
            var mr = cyl.GetComponent<MeshRenderer>();
            mr.sharedMaterial = deckMat;
            mr.receiveShadows = true;

            var rim = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            rim.name = name + "_GoldRim";
            DestroySafe(rim.GetComponent<Collider>());
            rim.transform.SetParent(parent, false);
            rim.transform.position = center - new Vector3(0f, 0.05f, 0f);
            rim.transform.localScale = new Vector3(radiusX * 2.03f, height * 0.48f, radiusZ * 2.03f);
            rim.GetComponent<MeshRenderer>().sharedMaterial = trimMat;

            // Saia/fundacao conica de pedra ancorando todos os 8 decks flutuantes ate o leito (-10.5m)
            float deckBottomY = center.y - height * 0.5f;
            const float foundationBottomY = -10.5f;
            float skirtHeight = Mathf.Max(2.5f, deckBottomY - foundationBottomY);
            if (foundationStoneMat != null)
            {
                var skirtGo = new GameObject(name + "_StoneSkirt");
                skirtGo.transform.SetParent(parent, false);
                skirtGo.transform.position = new Vector3(center.x, 0f, center.z);
                skirtGo.AddComponent<MeshFilter>().sharedMesh = CreateTaperedSkirtMesh(
                    name + "_SkirtMesh",
                    radiusX * 0.97f, radiusZ * 0.97f,
                    radiusX * 0.85f, radiusZ * 0.85f,
                    deckBottomY, foundationBottomY,
                    segments: 40);
                var smr = skirtGo.AddComponent<MeshRenderer>();
                smr.sharedMaterial = foundationStoneMat;
                smr.receiveShadows = true;
                smr.shadowCastingMode = ShadowCastingMode.On;

                // 8 contrafortes/pilares conicos de pedra ao redor do perimetro
                const int pierCount = 8;
                float pierRadius = Mathf.Clamp(Mathf.Min(radiusX, radiusZ) * 0.075f, 3.2f, 6.2f);
                float midY = (deckBottomY + foundationBottomY) * 0.5f;
                for (int i = 0; i < pierCount; i++)
                {
                    float ang = (i / (float)pierCount) * Mathf.PI * 2f + Mathf.PI * 0.125f;
                    float px = center.x + Mathf.Cos(ang) * radiusX * 0.93f;
                    float pz = center.z + Mathf.Sin(ang) * radiusZ * 0.93f;
                    CreateDeckPier(parent, $"{name}_StonePier_{i + 1:00}", px, pz, midY, skirtHeight, pierRadius, foundationStoneMat, trimMat);
                }
            }
        }

        private static Mesh CreateTaperedSkirtMesh(
            string meshName,
            float topRx,
            float topRz,
            float botRx,
            float botRz,
            float topY,
            float botY,
            int segments)
        {
            segments = Mathf.Clamp(segments, 12, 64);
            int ringVerts = segments + 1;
            var verts = new Vector3[ringVerts * 2];
            var normals = new Vector3[ringVerts * 2];
            var uvs = new Vector2[ringVerts * 2];
            var tris = new int[segments * 6];

            float dy = Mathf.Max(0.1f, topY - botY);
            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float ang = u * Mathf.PI * 2f;
                float cs = Mathf.Cos(ang);
                float sn = Mathf.Sin(ang);

                int topIdx = i;
                int botIdx = ringVerts + i;
                verts[topIdx] = new Vector3(cs * topRx, topY, sn * topRz);
                verts[botIdx] = new Vector3(cs * botRx, botY, sn * botRz);

                float avgR = Mathf.Max(1f, 0.5f * (topRx + topRz));
                float slopeOut = Mathf.Max(0.05f, (topRx - botRx) / dy);
                Vector3 n = new Vector3(cs / Mathf.Max(0.1f, topRx / avgR), -slopeOut * 0.35f, sn / Mathf.Max(0.1f, topRz / avgR)).normalized;
                normals[topIdx] = n;
                normals[botIdx] = n;

                uvs[topIdx] = new Vector2(u, 1f);
                uvs[botIdx] = new Vector2(u, 0f);
            }

            int ti = 0;
            for (int i = 0; i < segments; i++)
            {
                int p0 = i;
                int p1 = i + 1;
                int p2 = ringVerts + i;
                int p3 = ringVerts + i + 1;
                tris[ti++] = p0;
                tris[ti++] = p1;
                tris[ti++] = p2;
                tris[ti++] = p1;
                tris[ti++] = p3;
                tris[ti++] = p2;
            }

            var mesh = new Mesh
            {
                name = meshName,
                indexFormat = IndexFormat.UInt16
            };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void CreateDeckPier(
            Transform parent,
            string name,
            float x,
            float z,
            float midY,
            float height,
            float radius,
            Material stoneMat,
            Material trimMat)
        {
            var shaft = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateColumn(
                name, parent, new Vector3(x, midY, z),
                new Vector3(radius * 2f, height * 0.5f, radius * 2f),
                stoneMat, addCollider: false);
            var smr = shaft.GetComponent<MeshRenderer>();
            if (smr != null) smr.receiveShadows = true;

            float topY = midY + height * 0.5f;
            float botY = midY - height * 0.5f;
            if (trimMat != null)
            {
                PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateColumn(
                    name + "_GoldCollar", parent, new Vector3(x, topY - 0.35f, z),
                    new Vector3(radius * 2.28f, 0.35f, radius * 2.28f),
                    trimMat, addCollider: false);
            }
            PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateColumn(
                name + "_Foot", parent, new Vector3(x, botY + 1.1f, z),
                new Vector3(radius * 2.45f, 1.1f, radius * 2.45f),
                stoneMat, addCollider: false);
        }

        private void CreateBridgeRamp(
            Transform parent,
            string name,
            Vector3 start,
            Vector3 end,
            float width,
            Color tint,
            float metallic,
            float smoothness,
            Color? emission,
            string texPath,
            Material railMat,
            Material foundationStoneMat)
        {
            Vector3 delta = end - start;
            float len = delta.magnitude;
            if (len < 0.1f) return;
            Vector3 mid = (start + end) * 0.5f - new Vector3(0f, 0.5f, 0f);
            Quaternion rot = Quaternion.LookRotation(delta.normalized, Vector3.up);

            Material deckMat = GetTiledDeckMaterial(
                emission.HasValue ? "CrystalBridge" : "MarbleBridge",
                tint, metallic, smoothness, emission, texPath, width, len + 4.0f);

            var deck = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            deck.name = name;
            deck.transform.SetParent(parent, false);
            deck.transform.SetPositionAndRotation(mid, rot);
            deck.transform.localScale = new Vector3(width, 1.0f, len + 4.0f);
            var mr = deck.GetComponent<MeshRenderer>();
            mr.sharedMaterial = deckMat;
            mr.receiveShadows = true;

            for (int side = -1; side <= 1; side += 2)
            {
                var rail = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                rail.name = $"{name}_GoldRail{(side < 0 ? "L" : "R")}";
                DestroySafe(rail.GetComponent<Collider>());
                rail.transform.SetParent(deck.transform, false);
                rail.transform.localPosition = new Vector3(side * 0.48f, 1.05f, 0f);
                rail.transform.localScale = new Vector3(0.025f, 1.15f, 1.0f);
                rail.GetComponent<MeshRenderer>().sharedMaterial = railMat;
            }

            if (foundationStoneMat != null && len >= 32f)
            {
                float[] fractions = len >= 320f
                    ? new[] { 0.125f, 0.25f, 0.375f, 0.5f, 0.625f, 0.75f, 0.875f }
                    : (len >= 95f ? new[] { 0.25f, 0.5f, 0.75f } : new[] { 0.5f });
                float pierRadius = Mathf.Clamp(width * 0.12f, 2.8f, 4.6f);
                const float foundationBottomY = -10.5f;
                for (int i = 0; i < fractions.Length; i++)
                {
                    Vector3 p = Vector3.Lerp(start, end, fractions[i]);
                    float topY = p.y - 0.95f;
                    float h = Mathf.Max(2.0f, topY - foundationBottomY);
                    CreateDeckPier(parent, $"{name}_Pier_{i + 1:00}", p.x, p.z, (topY + foundationBottomY) * 0.5f, h, pierRadius, foundationStoneMat, railMat);
                }
            }
        }

        private static void CreateWaterMeshObject(Transform parent, string name, Vector3 pos, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static Mesh CreateWaterAnnulusMesh(string meshName, float innerRadius, float outerRadius, int rings, int sectors)
        {
            rings = Mathf.Clamp(rings, 2, 32);
            sectors = Mathf.Clamp(sectors, 16, 128);
            innerRadius = Mathf.Max(1.0f, innerRadius);
            outerRadius = Mathf.Max(innerRadius + 1.0f, outerRadius);

            int ringVerts = rings + 1;
            int vertCount = ringVerts * sectors;
            var verts = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[rings * sectors * 6];

            for (int r = 0; r <= rings; r++)
            {
                float frac = r / (float)rings;
                float rad = Mathf.Lerp(innerRadius, outerRadius, frac);
                int startIdx = r * sectors;
                for (int s = 0; s < sectors; s++)
                {
                    float ang = (s / (float)sectors) * Mathf.PI * 2f;
                    float cs = Mathf.Cos(ang);
                    float sn = Mathf.Sin(ang);
                    int idx = startIdx + s;
                    verts[idx] = new Vector3(cs * rad, 0f, sn * rad);
                    normals[idx] = Vector3.up;
                    float uvScale = rad / outerRadius;
                    uvs[idx] = new Vector2(0.5f + cs * 0.5f * uvScale, 0.5f + sn * 0.5f * uvScale);
                }
            }

            int ti = 0;
            for (int r = 0; r < rings; r++)
            {
                int innerStart = r * sectors;
                int outerStart = (r + 1) * sectors;
                for (int s = 0; s < sectors; s++)
                {
                    int next = (s + 1) % sectors;
                    int i0 = innerStart + s;
                    int i1 = innerStart + next;
                    int o0 = outerStart + s;
                    int o1 = outerStart + next;
                    tris[ti++] = i0;
                    tris[ti++] = i1;
                    tris[ti++] = o1;
                    tris[ti++] = i0;
                    tris[ti++] = o1;
                    tris[ti++] = o0;
                }
            }

            var mesh = new Mesh
            {
                name = meshName,
                indexFormat = vertCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            var bnd = mesh.bounds;
            bnd.Expand(new Vector3(0.5f, 1.0f, 0.5f));
            mesh.bounds = bnd;
            return mesh;
        }

        private Material CreateFresnelFallbackWaterMaterial(
            string key,
            Color baseColor,
            float metallic,
            float smoothness,
            Color emission,
            string albedoTexPath,
            Vector2 tiling)
        {
            var mat = _loader.GetOrCreateMirageMaterial(
                key, baseColor, metallic, smoothness, emission, albedoTexPath, textureScale: tiling, bumpScale: 0.65f);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent - 10;
            return mat;
        }

        private static void BuildReflectionProbes(Transform root, MiragemBuiltWorld built)
        {
            var probeHost = new GameObject("Miragem_ReflectionProbes");
            probeHost.transform.SetParent(root, false);

            var oasisProbe = CreateRuntimeReflectionProbe(
                probeHost.transform,
                "Miragem_Oasis_ReflectionProbe",
                new Vector3(MiragemWorldData.OasisCenterX, 6.5f, MiragemWorldData.OasisCenterZ),
                new Vector3(260f, 64f, 260f),
                resolution: 256,
                intensity: 1.15f);
            built.ReflectionProbes.Add(oasisProbe);

            var arenaProbe = CreateRuntimeReflectionProbe(
                probeHost.transform,
                "Miragem_Arena_ReflectionProbe",
                new Vector3(MiragemWorldData.ArenaCenterX, 8.5f, MiragemWorldData.ArenaCenterZ),
                new Vector3(240f, 92f, 240f),
                resolution: 256,
                intensity: 1.15f);
            built.ReflectionProbes.Add(arenaProbe);
        }

        private static ReflectionProbe CreateRuntimeReflectionProbe(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 boxSize,
            int resolution,
            float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.boxProjection = true;
            probe.size = boxSize;
            probe.resolution = resolution;
            probe.intensity = intensity;
            probe.nearClipPlane = 0.5f;
            probe.farClipPlane = 1200f;
            if (Application.isPlaying)
                probe.RenderProbe();
            return probe;
        }

        private static Transform CreateSkyArmillaryRing(Transform parent, string name, float radius, float thickness, Quaternion tilt, Material mat)
        {
            var ringRoot = new GameObject(name);
            ringRoot.transform.SetParent(parent, false);
            ringRoot.transform.localPosition = Vector3.zero;
            ringRoot.transform.localRotation = tilt;

            const int segments = 24;
            float segLen = (2f * Mathf.PI * radius / segments) * 1.12f;
            for (int i = 0; i < segments; i++)
            {
                float ang = (i / (float)segments) * Mathf.PI * 2f;
                var seg = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                seg.name = $"Seg_{i:00}";
                DestroySafe(seg.GetComponent<Collider>());
                seg.transform.SetParent(ringRoot.transform, false);
                seg.transform.localPosition = new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);
                seg.transform.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f);
                seg.transform.localScale = new Vector3(thickness, thickness, segLen);
                var mr = seg.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return ringRoot.transform;
        }

        private static void AddPointLight(Transform parent, string name, Vector3 pos, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
