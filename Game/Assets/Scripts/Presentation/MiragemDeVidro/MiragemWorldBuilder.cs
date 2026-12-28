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
    }

    /// <summary>
    /// Construtor 3D AAA da <b>5a Fase - Miragem de Vidro (1000m x 1000m)</b>,
    /// topologia <see cref="OpenWorldTopologyKind.MirroredGlassKaleidoscopeOasis"/>:
    /// terreno chunkado 6x6 via <see cref="PlanetaryRealisticTerrainHelper"/>, grande Mar de Vidro diagonal NO-SE,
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
                maxTotalInstances: 24000);

            var slotsHost = new GameObject("MiragemDeVidro_DropInAssets_3D");
            slotsHost.transform.SetParent(root.transform, false);
            result.AssetReport = _loader.PopulateSlots(slotsHost.transform, MiragemWorldData.GetWorldAssetSlots(), addColliders: true);

            result.HabitatDirector = root.AddComponent<PlanetaryHabitatRuntimeDirector>();

            WireInteractablesAndLandmarks(result);
            MiragemRealisticDresser.EnsureDressed(result);
            return result;
        }

        private void ConfigureAtmosphereAndLighting(Transform root)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.10f, 0.24f, 0.30f, 1f);
            RenderSettings.fogDensity = 0.0012f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.56f, 0.64f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.56f, 0.46f, 0.54f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.26f, 0.32f, 1f);

            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "Miragem_BiomePostVolume", BiomePostPreset.MiragemDeVidro);
            BiomeVisualPolishUtility.PlaceDecorativeProps(root, "Miragem_CentralOasisProps", new[]
            {
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_tree_glass_palm", new Vector3(-36f, 2.0f, 28f), 25f, 9.5f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_tree_glass_palm", new Vector3(36f, 2.0f, 28f), 155f, 9.5f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_crystal_turquoise_geode", new Vector3(-20f, 2.0f, 14f), 0f, 4.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_crystal_turquoise_geode", new Vector3(20f, 2.0f, 14f), 180f, 4.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_crystal_turquoise_geode", new Vector3(-20f, 2.0f, -14f), 0f, 4.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_crystal_turquoise_geode", new Vector3(20f, 2.0f, -14f), 180f, 4.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_custom_whispering_quartz_cluster", new Vector3(-32f, 2.0f, -8f), 40f, 5.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_custom_whispering_quartz_cluster", new Vector3(32f, 2.0f, -8f), 215f, 5.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_cartographer_table", new Vector3(-16f, 2.0f, -4f), 90f, 1.6f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase5/mv_cartographer_table", new Vector3(16f, 2.0f, -4f), -90f, 1.6f),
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
            bounce.intensity = 0.62f;
            bounce.shadows = LightShadows.None;

            // Iluminacao dedicada nos 7 habitats
            AddPointLight(root, "Light_PierSW", new Vector3(MiragemWorldData.PierCenterX, 14f, MiragemWorldData.PierCenterZ), new Color(1.00f, 0.84f, 0.48f), 3.0f, 95f);
            AddPointLight(root, "Light_DunesSouth", new Vector3(MiragemWorldData.DunesCenterX, 16f, MiragemWorldData.DunesCenterZ), new Color(0.98f, 0.88f, 0.64f), 2.8f, 110f);
            AddPointLight(root, "Light_OasisCenter", new Vector3(MiragemWorldData.OasisCenterX, 18f, MiragemWorldData.OasisCenterZ), new Color(0.32f, 0.96f, 0.94f), 3.2f, 110f);
            AddPointLight(root, "Light_CloisterWest", new Vector3(MiragemWorldData.CloisterCenterX, 18f, MiragemWorldData.CloisterCenterZ), new Color(0.92f, 0.94f, 1.00f), 3.0f, 110f);
            AddPointLight(root, "Light_ChessboardNorth", new Vector3(MiragemWorldData.ChessboardCenterX, 20f, MiragemWorldData.ChessboardCenterZ), new Color(0.36f, 0.94f, 0.92f), 3.4f, 120f);
            AddPointLight(root, "Light_QuartzNeedlesEast", new Vector3(MiragemWorldData.QuartzNeedlesCenterX, 20f, MiragemWorldData.QuartzNeedlesCenterZ), new Color(0.56f, 0.98f, 0.96f), 3.4f, 120f);
            AddPointLight(root, "Light_OracleArenaNE", new Vector3(MiragemWorldData.ArenaCenterX, 28f, MiragemWorldData.ArenaCenterZ), new Color(0.72f, 0.36f, 1.00f), 4.2f, 125f);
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
                SplatResolution = 512,
                WorldSizeMeters = MiragemWorldData.HalfExtentMeters * 2f
            };

            return PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                parent: root,
                namePrefix: "MiragemDeVidro",
                sizeMeters: MiragemWorldData.HalfExtentMeters * 2f,
                sampleVisualY: MiragemTerrainSculptRules.SampleTerrainSculptedY,
                sampleSoil: MiragemTerrainSculptRules.ComputeSoilWeights,
                cfg: terrainCfg,
                chunksPerSide: 6,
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
                "Textures/PBR/ground_pbr_01_sovereign_plaza");
            var goldSandDeckMat = _loader.GetOrCreateMirageMaterial(
                "GoldenMonasteryDeck", new Color(0.94f, 0.87f, 0.74f, 1f), 0.24f, 0.72f, null,
                "Textures/PBR/ground_pbr_01_sovereign_plaza");
            var goldTrimMat = _loader.GetOrCreateMirageMaterial(
                "GildedOracleTrim", new Color(0.95f, 0.78f, 0.34f, 1f), 0.86f, 0.76f,
                new Color(0.55f, 0.42f, 0.14f) * 0.35f);
            var blackGlassMat = _loader.GetOrCreateMirageMaterial(
                "BlackGlassSquare", new Color(0.08f, 0.10f, 0.16f, 1f), 0.68f, 0.92f,
                new Color(0.18f, 0.08f, 0.32f) * 0.25f);
            var crystalDeckMat = _loader.GetOrCreateMirageMaterial(
                "CrystalOracleDeck", new Color(0.70f, 0.92f, 0.95f, 1f), 0.34f, 0.88f,
                new Color(0.14f, 0.56f, 0.64f) * 0.32f,
                "Textures/PBR/ground_crystal");

            // 1. Terracos & Ilhas dos 7 Habitats (alinhados 1:1 com SampleWalkableFloorY)
            CreateEllipseDeck(decksHost.transform, "Deck_01_PierSW", new Vector3(MiragemWorldData.PierCenterX, -0.55f, MiragemWorldData.PierCenterZ), 94f, 94f, 1.1f, goldSandDeckMat, goldTrimMat);
            CreateEllipseDeck(decksHost.transform, "Deck_02_DunesSouth", new Vector3(MiragemWorldData.DunesCenterX, 0.65f, MiragemWorldData.DunesCenterZ), 130f, 92f, 1.1f, goldSandDeckMat, goldTrimMat);
            CreateEllipseDeck(decksHost.transform, "Deck_03_OasisCenter", new Vector3(MiragemWorldData.OasisCenterX, 1.45f, MiragemWorldData.OasisCenterZ), 88f, 88f, 1.1f, crystalDeckMat, goldTrimMat);
            CreateEllipseDeck(decksHost.transform, "Deck_04_CloisterWest", new Vector3(MiragemWorldData.CloisterCenterX, 1.25f, MiragemWorldData.CloisterCenterZ), 102f, 102f, 1.1f, whiteMarbleMat, goldTrimMat);
            CreateEllipseDeck(decksHost.transform, "Deck_05_ChessboardNorth", new Vector3(MiragemWorldData.ChessboardCenterX, 2.05f, MiragemWorldData.ChessboardCenterZ), 122f, 98f, 1.1f, whiteMarbleMat, goldTrimMat);
            CreateEllipseDeck(decksHost.transform, "Deck_06_QuartzNeedlesEast", new Vector3(MiragemWorldData.QuartzNeedlesCenterX, 2.25f, MiragemWorldData.QuartzNeedlesCenterZ), 102f, 118f, 1.1f, crystalDeckMat, goldTrimMat);
            CreateEllipseDeck(decksHost.transform, "Deck_07a_AntechamberNE", new Vector3(MiragemWorldData.AntechamberCenterX, 3.45f, MiragemWorldData.AntechamberCenterZ), 50f, 50f, 1.1f, whiteMarbleMat, goldTrimMat);
            CreateEllipseDeck(decksHost.transform, "Deck_07b_OracleArenaNE", new Vector3(MiragemWorldData.ArenaCenterX, 3.40f, MiragemWorldData.ArenaCenterZ), MiragemWorldData.ArenaRadius, MiragemWorldData.ArenaRadius, 1.2f, crystalDeckMat, goldTrimMat);

            // Tabuleiro Monumental 8x8 de vidro preto e ouro no Habitat 5 (Norte)
            BuildGrandBlackAndGoldChessboard(decksHost.transform, new Vector3(MiragemWorldData.ChessboardCenterX, 2.62f, MiragemWorldData.ChessboardCenterZ), blackGlassMat, whiteMarbleMat, goldTrimMat);

            // 2. Pontes Suspensas de Correntes & Bancos de Areia Cristalina (13 segmentos ciclicos)
            CreateBridgeRamp(decksHost.transform, "Bridge_SW_Dunes", new Vector3(-264f, 0.0f, -340f), new Vector3(-52f, 1.2f, -340f), 50f, goldSandDeckMat, goldTrimMat);
            CreateBridgeRamp(decksHost.transform, "Bridge_SW_Cloister", new Vector3(-340f, 0.0f, -260f), new Vector3(-330f, 1.8f, -10f), 46f, whiteMarbleMat, goldTrimMat);
            CreateBridgeRamp(decksHost.transform, "ChainBridge_SW_Oasis", new Vector3(-276f, 0.0f, -276f), new Vector3(-56f, 2.0f, -56f), 34f, whiteMarbleMat, goldTrimMat);
            CreateBridgeRamp(decksHost.transform, "Bridge_Dunes_Oasis", new Vector3(42f, 1.2f, -262f), new Vector3(16f, 2.0f, -72f), 32f, crystalDeckMat, goldTrimMat);
            CreateBridgeRamp(decksHost.transform, "ChainBridge_Dunes_Quartz", new Vector3(148f, 1.2f, -290f), new Vector3(294f, 2.8f, -146f), 32f, crystalDeckMat, goldTrimMat);
            CreateBridgeRamp(decksHost.transform, "ChainBridge_Cloister_Oasis", new Vector3(-238f, 1.8f, 56f), new Vector3(-72f, 2.0f, 18f), 32f, whiteMarbleMat, goldTrimMat);
            CreateBridgeRamp(decksHost.transform, "Bridge_Cloister_Chessboard", new Vector3(-278f, 1.8f, 152f), new Vector3(-146f, 2.6f, 290f), 36f, whiteMarbleMat, goldTrimMat);
            CreateBridgeRamp(decksHost.transform, "ChainBridge_Oasis_Chessboard", new Vector3(-16f, 2.0f, 74f), new Vector3(-48f, 2.6f, 252f), 32f, crystalDeckMat, goldTrimMat);
            CreateBridgeRamp(decksHost.transform, "ChainBridge_Oasis_Quartz", new Vector3(76f, 2.0f, -14f), new Vector3(248f, 2.8f, -44f), 32f, crystalDeckMat, goldTrimMat);
            CreateBridgeRamp(decksHost.transform, "ChainBridge_Oasis_Antechamber", new Vector3(52f, 2.0f, 52f), new Vector3(196f, 4.0f, 196f), 38f, crystalDeckMat, goldTrimMat);
            CreateBridgeRamp(decksHost.transform, "Bridge_Chessboard_Antechamber", new Vector3(44f, 2.6f, 326f), new Vector3(186f, 4.0f, 240f), 32f, crystalDeckMat, goldTrimMat);
            CreateBridgeRamp(decksHost.transform, "Bridge_Quartz_Antechamber", new Vector3(316f, 2.8f, 46f), new Vector3(240f, 4.0f, 186f), 32f, crystalDeckMat, goldTrimMat);
            CreateBridgeRamp(decksHost.transform, "Bridge_Seal_ArenaNE", new Vector3(252f, 4.0f, 252f), new Vector3(290f, 4.0f, 290f), 36f, crystalDeckMat, goldTrimMat);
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
                "Textures/PBR/mat_titanium_hull");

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

            var mirrorMat = _loader.GetOrCreateMirageMaterial(
                "MirrorGlassSea",
                new Color(0.24f, 0.72f, 0.78f, 1f),
                0.86f, 0.96f,
                new Color(0.14f, 0.58f, 0.66f) * 0.75f,
                "Textures/PBR/ground_pbr_06_liquid_aether_shallows");
            if (mirrorMat.HasProperty("_BaseMap"))
                mirrorMat.SetTextureScale("_BaseMap", new Vector2(36f, 36f));
            built.AnimatedMirrorMaterials.Add(mirrorMat);

            var psychicMat = _loader.GetOrCreateMirageMaterial(
                "PsychicAmethystRift",
                new Color(0.58f, 0.24f, 0.92f, 1f),
                0.55f, 0.92f,
                new Color(0.64f, 0.28f, 1.00f) * 1.45f,
                "Textures/PBR/mat_crystal_energy");
            built.AnimatedMirrorMaterials.Add(psychicMat);

            // Grande Mar de Vidro Refletivo diagonal (NO <-> SE)
            CreateReflectivePlane(mirrorHost.transform, "MirrorSea_Diagonal_NW_SE", new Vector3(0f, -4.6f, 0f), new Vector3(1280f, 0.4f, 198f), mirrorMat, yawDegrees: 45f);
            // Lago Espelhado ao redor da Arena do Parasita NE
            CreateReflectivePlane(mirrorHost.transform, "MirrorSea_ArenaNE_Moat", new Vector3(MiragemWorldData.ArenaCenterX, -4.3f, MiragemWorldData.ArenaCenterZ), new Vector3(220f, 0.35f, 220f), mirrorMat, yawDegrees: 0f);

            // Fendas psiquicas ametista
            CreateReflectivePlane(mirrorHost.transform, "PsychicRift_SW", new Vector3(-190f, -3.4f, -165f), new Vector3(145f, 0.3f, 30f), psychicMat, yawDegrees: 39f);
            CreateReflectivePlane(mirrorHost.transform, "PsychicRift_NE", new Vector3(160f, -3.4f, 150f), new Vector3(145f, 0.3f, 30f), psychicMat, yawDegrees: 45f);
            CreateReflectivePlane(mirrorHost.transform, "PsychicRift_NorthBoard", new Vector3(-55f, -3.4f, 462f), new Vector3(310f, 0.3f, 28f), psychicMat, yawDegrees: 0f);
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
                "Textures/PBR/mat_crystal_energy");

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

            // Faixas de Aurora sobre o horizonte norte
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
                band.transform.position = new Vector3(-340f + a * 170f, 220f + (a % 2) * 24f, 480f - Mathf.Abs(a - 2) * 48f);
                band.transform.rotation = Quaternion.Euler(8f, -18f + a * 9f, 12f - a * 6f);
                band.transform.localScale = new Vector3(190f, 42f, 1.2f);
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
            var go = new GameObject("Vfx_Miragem_LuminousSandAndMirrorMotes");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0f, 4f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.0f, 11.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.52f);
            main.maxParticles = 420;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.32f, 0.96f, 0.90f, 0.88f),
                new Color(0.76f, 0.48f, 1.00f, 0.82f));
            var emission = ps.emission;
            emission.rateOverTime = 52f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(880f, 34f, 880f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
            vel.y = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);

            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (ren != null)
            {
                var m = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_Miragem_LuminousMotes", new Color(0.42f, 0.96f, 0.94f, 0.85f), additive: true);
                if (m != null) ren.sharedMaterial = m;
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

        private static void CreateEllipseDeck(Transform parent, string name, Vector3 center, float radiusX, float radiusZ, float height, Material deckMat, Material trimMat)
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
        }

        private static void CreateBridgeRamp(Transform parent, string name, Vector3 start, Vector3 end, float width, Material deckMat, Material railMat)
        {
            Vector3 delta = end - start;
            float len = delta.magnitude;
            if (len < 0.1f) return;
            Vector3 mid = (start + end) * 0.5f - new Vector3(0f, 0.5f, 0f);
            Quaternion rot = Quaternion.LookRotation(delta.normalized, Vector3.up);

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
        }

        private static void CreateReflectivePlane(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, float yawDegrees)
        {
            var go = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            go.name = name;
            DestroySafe(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawDegrees, 0f));
            go.transform.localScale = scale;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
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
