using System;
using System.Collections.Generic;
using PlanetDiscover.Core.MarDeNevoa;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.MarDeNevoa
{
    public sealed class MarDeNevoaInteractableStation : MonoBehaviour, IWorldInteractable
    {
        public string SlotId = "";
        public MarDeNevoaInteractKind InteractKind;
        public string InteractRefId = "";
        public float SearchRadiusMeters = 4.8f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    public sealed class IonicStormRingVisual
    {
        public IonicStormHazardZone Zone;
        public MeshRenderer RingRenderer;
        public Material RingMaterial;
        public Material BoltMaterial;
        public bool UsesEnergyFresnel;
        public Light StrikeLight;
        public GameObject BoltColumn;
    }

    public sealed class MarDeNevoaBuiltWorld
    {
        public GameObject WorldRoot;
        public OpenWorldTerrainBuildResult TerrainResult;
        public MarDeNevoaAssetLoadReport AssetReport;
        public EndlessHorizonVistaController HorizonVista;
        public PlanetaryHabitatRuntimeDirector HabitatDirector;
        public ProceduralFoliageCarpetController FoliageCarpet;
        public Transform ShrinesHost;
        public Transform StormFollowVfxRig;
        public Light StormKeyLight;
        public float BaseStormKeyIntensity = 1.50f;
        public readonly List<MarDeNevoaInteractableStation> Interactables = new List<MarDeNevoaInteractableStation>();
        public readonly Dictionary<MarDeNevoaInteractKind, Renderer> SextantBeacons = new Dictionary<MarDeNevoaInteractKind, Renderer>();
        public readonly Dictionary<string, GameObject> ChestRoots = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, CheckpointMonolithVisual> Checkpoints = new Dictionary<string, CheckpointMonolithVisual>(StringComparer.OrdinalIgnoreCase);
        public readonly List<IonicStormRingVisual> StormZones = new List<IonicStormRingVisual>();
        public GameObject LivingSextantAltarRoot;
        public GameObject DarianNpcRoot;
        public GameObject ConvoyNpcRoot;
        public GameObject EclipseShieldDome;
    }

    /// <summary>
    /// Construtor 3D do <b>Capitulo IX - Mar de Nevoa Omega</b> (2000m x 2000m Desktop):
    /// Grande Teatro Aeronaval com 10x10 chunks PBR de mar de nuvens, Proa da Mare-Sem-Mapa,
    /// 3 conveses paralelos de Cargueiros Civis com pontes aereas, Recifes Flutuantes de Sal Ionico,
    /// Farol do Sextante no Olho da Tempestade, Ilhas-Turbina Partidas, Flanco dos Corsarios,
    /// Casco Colossal do Encouracado Imperial, Anel Externo dos Recifes do Comboio (R = 600..920m)
    /// e 4 pieres cardeais (N/S/L/O) ate +-980m.
    /// </summary>
    public sealed class MarDeNevoaWorldBuilder
    {
        private readonly MarDeNevoaAssetSlotLoader _loader = new MarDeNevoaAssetSlotLoader();

        public MarDeNevoaBuiltWorld Build(Transform hostParent)
        {
            var result = new MarDeNevoaBuiltWorld();
            var root = new GameObject("MarDeNevoa_World3D");
            if (hostParent != null) root.transform.SetParent(hostParent, false);
            result.WorldRoot = root;

            ConfigureAtmosphereAndLighting(root.transform, result);
            result.HorizonVista = EndlessHorizonVistaController.Attach(
                root.transform,
                EndlessHorizonBiome.Phase9_MarDeNevoaIonicHorizon,
                Vector3.zero,
                applySkybox: true,
                addSkyFillLight: true);

            result.TerrainResult = BuildIonicStormCloudSeaTerrain(root.transform);

            BuildShipDecksAndWalkways(root.transform);
            BuildInteriorSeaOfMistSheets(root.transform);
            BuildIonicStormHazardRings(root.transform, result);
            BuildStormRainAndMistParticles(root.transform, result);
            BuildDeckDeadZoneCargo(root.transform);

            float worldSpan = MarDeNevoaWorldData.HalfExtentMeters * 2f;
            result.FoliageCarpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                root.transform,
                GroundCarpetBiome.MiragemCrystalSteppe,
                new Bounds(Vector3.zero, new Vector3(worldSpan, 40f, worldSpan)),
                (x, z) => MarDeNevoaWorldData.SampleWalkableFloorY(x, z, out _),
                isExcluded: (x, z) =>
                {
                    MarDeNevoaWorldData.SampleWalkableFloorY(x, z, out bool ok);
                    if (!ok) return true;
                    // Tapete cristalino nos 3 recifes internos de sal ionico e na faixa do Anel Externo (exclui pieres e pontes de aco)
                    bool inReefW = InCircle2D(x, z, -110f, -315f, 77f);
                    bool inReefE = InCircle2D(x, z, 145f, -315f, 79f);
                    bool inReefSE = InCircle2D(x, z, 330f, -180f, 67f);
                    bool onBridge = (x >= -14f && x <= 54f && z >= -262f && z <= -53f)
                                 || (x >= 288f && x <= 357f && z >= -130f && z <= -78f)
                                 || (x <= -173f && z >= -347f && z <= -283f)
                                 || (x >= -47f && x <= 82f && z >= -340f && z <= -290f)
                                 || (x >= 203f && x <= 302f && z >= -297f && z <= -213f);
                    bool onSaltReef = (inReefW || inReefE || inReefSE) && !onBridge;

                    float distSq = x * x + z * z;
                    float outerMin = MarDeNevoaWorldData.OuterReefRingWalkableInnerRadius + 10f;
                    float outerMax = MarDeNevoaWorldData.OuterReefRingOuterRadius - 10f;
                    bool onOuterReef = distSq >= outerMin * outerMin
                                    && distSq <= outerMax * outerMax
                                    && !MarDeNevoaWorldData.IsOnOuterCauseway(x, z);
                    return !(onSaltReef || onOuterReef);
                },
                maxTotalInstances: 32000);

            var slotsHost = new GameObject("MarDeNevoa_DropInAssets_3D");
            slotsHost.transform.SetParent(root.transform, false);
            result.AssetReport = _loader.PopulateSlots(slotsHost.transform, MarDeNevoaWorldData.GetWorldAssetSlots(), addColliders: true);

            var shrinesHost = new GameObject("MarDeNevoa_LoreShrines");
            shrinesHost.transform.SetParent(root.transform, false);
            result.ShrinesHost = shrinesHost.transform;

            result.HabitatDirector = root.AddComponent<PlanetaryHabitatRuntimeDirector>();

            WireInteractablesAndLandmarks(result);
            MarDeNevoaRealisticDresser.EnsureDressed(result);
            return result;
        }

        private static OpenWorldTerrainBuildResult BuildIonicStormCloudSeaTerrain(Transform root)
        {
            var terrainCfg = new BiomeTerrainMaterialConfig
            {
                MaterialName = "Mat_MarDeNevoa_IonicSea_AAA",
                LayerAlbedoPaths = new[]
                {
                    "Textures/PBR/mat_slate_armor",
                    "Textures/PBR/ground_ice",
                    "Textures/PBR/ground_mud",
                    "Textures/PBR/mat_basalt_ore",
                    "Textures/PBR/ground_asphalt",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock"
                },
                LayerNormalPaths = new[]
                {
                    "Textures/PBR/mat_slate_armor_normal",
                    "Textures/PBR/ground_ice_normal",
                    "Textures/PBR/ground_mud_normal",
                    "Textures/PBR/mat_basalt_ore_normal",
                    "Textures/PBR/ground_asphalt_normal",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock_normal"
                },
                LayerTints = new[]
                {
                    new Color(0.42f, 0.56f, 0.72f, 1f), // L0: storm slate hull
                    new Color(0.68f, 0.88f, 0.98f, 1f), // L1: salt-crusted ice/foam
                    new Color(0.34f, 0.44f, 0.54f, 1f), // L2: wet mud shoal
                    new Color(0.38f, 0.44f, 0.54f, 1f), // L3: dark basalt rock cliff (triplanar)
                    new Color(0.50f, 0.58f, 0.68f, 1f), // L4: asphalt deck apron
                    new Color(0.52f, 0.86f, 1.00f, 1f)  // L5: ionic crystal vein bedrock
                },
                LayerScales = new[] { 10.5f, 12.0f, 10.0f, 11.5f, 9.5f, 10.5f },
                LayerSmoothness = new[] { 0.58f, 0.74f, 0.42f, 0.30f, 0.48f, 0.72f },
                EmissiveColor = new Color(0.18f, 0.78f, 1.00f, 1f),
                EmissiveIntensity = 1.72f,
                EmissivePulseSpeed = 1.95f,
                WetSmoothness = 0.92f,
                WetDarken = 0.30f,
                MacroStrength = 0.28f,
                MacroNoiseScale = 0.016f,
                HeightBlendContrast = 1.75f,
                TriplanarStartSlope = 0.30f,
                TriplanarSharpness = 4.6f,
                NormalStrength = 1.18f,
                SplatResolution = 1024,
                WorldSizeMeters = MarDeNevoaWorldData.HalfExtentMeters * 2f
            };

            return PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                root,
                "MarDeNevoa_CloudSea",
                sizeMeters: MarDeNevoaWorldData.HalfExtentMeters * 2f,
                sampleVisualY: MarDeNevoaTerrainSculptRules.SampleTerrainSculptedY,
                sampleSoil: MarDeNevoaTerrainSculptRules.ComputeSoilWeights,
                cfg: terrainCfg,
                chunksPerSide: 10,
                quadsPerChunk: 48,
                addMeshColliders: false);
        }

        private void ConfigureAtmosphereAndLighting(Transform root, MarDeNevoaBuiltWorld built)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.08f, 0.16f, 0.25f, 1f);
            RenderSettings.fogDensity = 0.0010f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.42f, 0.60f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.18f, 0.32f, 0.45f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.13f, 0.20f, 1f);

            var stormSunGo = new GameObject("MarDeNevoa_StormKeyLight");
            stormSunGo.transform.SetParent(root, false);
            stormSunGo.transform.rotation = Quaternion.Euler(34f, -38f, 0f);
            var sun = stormSunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.72f, 0.88f, 1.00f, 1f);
            sun.intensity = 1.55f;
            sun.shadows = LightShadows.Soft;
            if (built != null)
            {
                built.StormKeyLight = sun;
                built.BaseStormKeyIntensity = sun.intensity;
            }

            // Luzes de ancoragem mais baixas e focalizadas por habitat (contraste ciano tempestade vs ambar farol vs brasa encouracado)
            AddPointLight(root, "Light_Proa", new Vector3(-350f, 12f, -310f), new Color(0.32f, 0.82f, 1.00f), 4.2f, 76f);
            AddPointLight(root, "Light_Freighters", new Vector3(-248f, 13f, 12f), new Color(0.54f, 0.84f, 1.00f), 3.8f, 84f);
            AddPointLight(root, "Light_SaltReefs", new Vector3(40f, 11f, -310f), new Color(0.46f, 0.96f, 1.00f), 3.8f, 86f);
            AddPointLight(root, "Light_Lighthouse", new Vector3(20f, 15f, 20f), new Color(1.00f, 0.78f, 0.34f), 5.2f, 92f);
            AddPointLight(root, "Light_Turbines", new Vector3(310f, 13f, 10f), new Color(0.38f, 0.86f, 1.00f), 4.0f, 82f);
            AddPointLight(root, "Light_Corsairs", new Vector3(-245f, 13f, 290f), new Color(0.52f, 0.76f, 1.00f), 3.8f, 82f);
            AddPointLight(root, "Light_Dreadnought", new Vector3(MarDeNevoaWorldData.ArenaCenterX, 17f, MarDeNevoaWorldData.ArenaCenterZ), new Color(1.00f, 0.38f, 0.26f), 5.4f, 92f);

            // Balizadores luminosos nos 4 entroncamentos e pontas de pier do Anel Externo (2000x2000m)
            AddPointLight(root, "Light_OuterPier_N", new Vector3(MarDeNevoaWorldData.NorthCausewayCenterX, 14f, 760f), new Color(0.42f, 0.88f, 1.00f), 3.6f, 110f);
            AddPointLight(root, "Light_OuterPier_S", new Vector3(MarDeNevoaWorldData.SouthCausewayCenterX, 14f, -760f), new Color(0.42f, 0.92f, 1.00f), 3.6f, 110f);
            AddPointLight(root, "Light_OuterPier_W", new Vector3(-760f, 14f, MarDeNevoaWorldData.WestCausewayCenterZ), new Color(0.48f, 0.82f, 1.00f), 3.6f, 110f);
            AddPointLight(root, "Light_OuterPier_E", new Vector3(760f, 14f, MarDeNevoaWorldData.EastCausewayCenterZ), new Color(0.36f, 0.86f, 1.00f), 3.6f, 110f);

            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "MarDeNevoa_PostVolume", BiomePostPreset.MarDeNevoa);
        }

        private const float HullBottomY = -20.0f;

        private void BuildShipDecksAndWalkways(Transform root)
        {
            var host = new GameObject("MarDeNevoa_ShipDecks");
            host.transform.SetParent(root, false);

            var railMat = _loader.GetOrCreateMaterial(
                "DeckRail", new Color(0.32f, 0.40f, 0.50f, 1f), 0.75f, 0.52f, null, "Textures/PBR/mat_titanium_hull", tiling: new Vector2(4f, 1f), bumpScale: 0.9f);
            var trimCyanMat = _loader.GetOrCreateMaterial(
                "DeckTrimCyan", new Color(0.26f, 0.88f, 1.00f), 0.2f, 0.88f, new Color(0.22f, 0.84f, 1.00f) * 1.45f);
            var trimGoldMat = _loader.GetOrCreateMaterial(
                "DeckTrimGold", new Color(1.00f, 0.78f, 0.30f), 0.55f, 0.80f, new Color(1.00f, 0.76f, 0.26f) * 1.15f);
            var pylonMat = _loader.GetOrCreateMaterial(
                "HullPylon", new Color(0.13f, 0.17f, 0.23f, 1f), 0.70f, 0.42f, null, "Textures/PBR/mat_gunmetal_steel", tiling: new Vector2(2f, 4f), bumpScale: 1.05f);
            var bollardMat = _loader.GetOrCreateMaterial(
                "DeckBollard", new Color(0.16f, 0.20f, 0.26f, 1f), 0.76f, 0.48f, null, "Textures/PBR/mat_gunmetal_steel", tiling: new Vector2(1f, 1f));

            // 1) SO - Nau capitania Mare-Sem-Mapa
            CreateDeckPlate(host.transform, "Deck_09a_UnmappedTideBow", new Vector3(-350f, -0.5f, -310f), new Vector3(160f, 1.0f, 180f), "ShipSteel", new Color(0.24f, 0.30f, 0.38f, 1f), 0.62f, 0.46f, "Textures/PBR/mat_slate_armor", trimCyanMat, bollardMat, pylonMat);
            CreateWalkway(host.transform, "Gangway_BowToFreighters", new Vector3(-335f, 0f, -220f), new Vector3(-335f, 2f, -140f), 50f, "ShipSteel", new Color(0.24f, 0.30f, 0.38f, 1f), 0.62f, 0.46f, "Textures/PBR/mat_slate_armor", railMat, pylonMat);

            // 2) Oeste/Centro-Oeste - 3 Conveses Paralelos de Cargueiros Civis + 3 Pontes Aereas
            CreateDeckPlate(host.transform, "Deck_Freighter_1_West", new Vector3(-340f, 1.5f, 5f), new Vector3(70f, 1.0f, 290f), "ShipSteel", new Color(0.24f, 0.30f, 0.38f, 1f), 0.62f, 0.46f, "Textures/PBR/mat_slate_armor", trimCyanMat, bollardMat, pylonMat);
            CreateDeckPlate(host.transform, "Deck_Freighter_2_Mid", new Vector3(-245f, 1.5f, 7.5f), new Vector3(60f, 1.0f, 275f), "ShipSteel", new Color(0.24f, 0.30f, 0.38f, 1f), 0.62f, 0.46f, "Textures/PBR/mat_slate_armor", trimCyanMat, bollardMat, pylonMat);
            CreateDeckPlate(host.transform, "Deck_Freighter_3_East", new Vector3(-155f, 1.5f, 12.5f), new Vector3(60f, 1.0f, 255f), "ShipSteel", new Color(0.24f, 0.30f, 0.38f, 1f), 0.62f, 0.46f, "Textures/PBR/mat_slate_armor", trimCyanMat, bollardMat, pylonMat);
            CreateDeckPlate(host.transform, "SkyBridge_Freighter_South", new Vector3(-235f, 1.5f, -78f), new Vector3(220f, 1.0f, 28f), "ImperialSteel", new Color(0.18f, 0.21f, 0.27f, 1f), 0.72f, 0.50f, "Textures/PBR/mat_gunmetal_steel", trimGoldMat, bollardMat, pylonMat, isSkyBridge: true);
            CreateDeckPlate(host.transform, "SkyBridge_Freighter_Mid", new Vector3(-235f, 1.5f, 22f), new Vector3(220f, 1.0f, 32f), "ImperialSteel", new Color(0.18f, 0.21f, 0.27f, 1f), 0.72f, 0.50f, "Textures/PBR/mat_gunmetal_steel", trimGoldMat, bollardMat, pylonMat, isSkyBridge: true);
            CreateDeckPlate(host.transform, "SkyBridge_Freighter_North", new Vector3(-235f, 1.5f, 117f), new Vector3(220f, 1.0f, 30f), "ImperialSteel", new Color(0.18f, 0.21f, 0.27f, 1f), 0.72f, 0.50f, "Textures/PBR/mat_gunmetal_steel", trimGoldMat, bollardMat, pylonMat, isSkyBridge: true);
            CreateWalkway(host.transform, "Bridge_FreightersToLighthouse", new Vector3(-125f, 2f, 20f), new Vector3(-55f, 4f, 20f), 36f, "ShipSteel", new Color(0.24f, 0.30f, 0.38f, 1f), 0.62f, 0.46f, "Textures/PBR/mat_slate_armor", railMat, pylonMat);

            // 3) Sul - Recifes Flutuantes de Sal Ionico
            CreateWalkway(host.transform, "Bridge_BowToReefW", new Vector3(-270f, 0f, -315f), new Vector3(-180f, 1.2f, -315f), 60f, "ShipSteel", new Color(0.24f, 0.30f, 0.38f, 1f), 0.62f, 0.46f, "Textures/PBR/mat_slate_armor", railMat, pylonMat);
            CreateCylinderDeck(host.transform, "Reef_Ionic_West", new Vector3(-110f, 0.2f, -315f), 80f, 2.0f, "IonicSaltReef", new Color(0.46f, 0.68f, 0.80f, 1f), 0.18f, 0.66f, "Textures/PBR/ground_crystal", trimCyanMat, bollardMat, isSaltReef: true, emission: new Color(0.16f, 0.42f, 0.56f) * 0.28f);
            CreateWalkway(host.transform, "Bridge_ReefWToReefE", new Vector3(-40f, 1.2f, -315f), new Vector3(75f, 1.5f, -315f), 46f, "IonicSaltReef", new Color(0.46f, 0.68f, 0.80f, 1f), 0.18f, 0.66f, "Textures/PBR/ground_crystal", railMat, pylonMat, emission: new Color(0.16f, 0.42f, 0.56f) * 0.28f);
            CreateCylinderDeck(host.transform, "Reef_Ionic_East", new Vector3(145f, 0.5f, -315f), 82f, 2.0f, "IonicSaltReef", new Color(0.46f, 0.68f, 0.80f, 1f), 0.18f, 0.66f, "Textures/PBR/ground_crystal", trimCyanMat, bollardMat, isSaltReef: true, emission: new Color(0.16f, 0.42f, 0.56f) * 0.28f);
            CreateWalkway(host.transform, "Bridge_ReefEToSE", new Vector3(210f, 1.5f, -290f), new Vector3(295f, 2.0f, -220f), 50f, "IonicSaltReef", new Color(0.46f, 0.68f, 0.80f, 1f), 0.18f, 0.66f, "Textures/PBR/ground_crystal", railMat, pylonMat, emission: new Color(0.16f, 0.42f, 0.56f) * 0.28f);
            CreateCylinderDeck(host.transform, "Reef_Ionic_SE", new Vector3(330f, 1.0f, -180f), 70f, 2.0f, "IonicSaltReef", new Color(0.46f, 0.68f, 0.80f, 1f), 0.18f, 0.66f, "Textures/PBR/ground_crystal", trimCyanMat, bollardMat, isSaltReef: true, emission: new Color(0.16f, 0.42f, 0.56f) * 0.28f);
            CreateWalkway(host.transform, "Causeway_ReefsToLighthouse", new Vector3(20f, 1.4f, -255f), new Vector3(20f, 4.0f, -60f), 64f, "ShipSteel", new Color(0.24f, 0.30f, 0.38f, 1f), 0.62f, 0.46f, "Textures/PBR/mat_slate_armor", railMat, pylonMat);

            // 4) Centro - Farol do Sextante no Olho da Tempestade
            CreateCylinderDeck(host.transform, "Deck_Lighthouse_Eye", new Vector3(MarDeNevoaWorldData.LighthouseCenterX, 3.0f, MarDeNevoaWorldData.LighthouseCenterZ), MarDeNevoaWorldData.LighthouseRadius, 2.0f, "ShipSteel", new Color(0.24f, 0.30f, 0.38f, 1f), 0.62f, 0.46f, "Textures/PBR/mat_slate_armor", trimGoldMat, bollardMat, isSaltReef: false);

            // 5) Leste - Cemiterio de Turbinas / Ilhas-Turbina Partidas
            CreateWalkway(host.transform, "Bridge_LighthouseToTurbines", new Vector3(100f, 4.0f, 20f), new Vector3(215f, 3.0f, 20f), 48f, "ImperialSteel", new Color(0.18f, 0.21f, 0.27f, 1f), 0.72f, 0.50f, "Textures/PBR/mat_gunmetal_steel", railMat, pylonMat);
            CreateCylinderDeck(host.transform, "Isle_Turbine_Graveyard", new Vector3(310f, 2.0f, 10f), 105f, 2.0f, "ImperialSteel", new Color(0.18f, 0.21f, 0.27f, 1f), 0.72f, 0.50f, "Textures/PBR/mat_gunmetal_steel", trimCyanMat, bollardMat, isSaltReef: false);
            CreateWalkway(host.transform, "Bridge_ReefSEToTurbines", new Vector3(322f, 2.0f, -124f), new Vector3(322f, 3.0f, -84f), 65f, "ImperialSteel", new Color(0.18f, 0.21f, 0.27f, 1f), 0.72f, 0.50f, "Textures/PBR/mat_gunmetal_steel", railMat, pylonMat);
            CreateWalkway(host.transform, "Spine_TurbinesNorth", new Vector3(272f, 3.0f, 100f), new Vector3(272f, 5.0f, 260f), 75f, "ImperialSteel", new Color(0.18f, 0.21f, 0.27f, 1f), 0.72f, 0.50f, "Textures/PBR/mat_gunmetal_steel", railMat, pylonMat);
            CreateDeckPlate(host.transform, "Deck_TurbineDreadnoughtLink", new Vector3(242f, 4.5f, 270f), new Vector3(85f, 1.0f, 80f), "ImperialSteel", new Color(0.18f, 0.21f, 0.27f, 1f), 0.72f, 0.50f, "Textures/PBR/mat_gunmetal_steel", trimGoldMat, bollardMat, pylonMat);

            // 6) NO - Flanco dos Corsarios da Nevoa
            CreateDeckPlate(host.transform, "Deck_Corsair_Flank", new Vector3(-245f, 2.7f, 292.5f), new Vector3(290f, 1.0f, 165f), "ShipSteel", new Color(0.24f, 0.30f, 0.38f, 1f), 0.62f, 0.46f, "Textures/PBR/mat_slate_armor", trimCyanMat, bollardMat, pylonMat);
            CreateWalkway(host.transform, "Bridge_Freighter1ToCorsairs", new Vector3(-322f, 2.0f, 144f), new Vector3(-322f, 3.2f, 212f), 55f, "ShipSteel", new Color(0.24f, 0.30f, 0.38f, 1f), 0.62f, 0.46f, "Textures/PBR/mat_slate_armor", railMat, pylonMat);
            CreateWalkway(host.transform, "Bridge_Freighter3ToCorsairs", new Vector3(-162f, 2.0f, 138f), new Vector3(-162f, 3.2f, 210f), 55f, "ShipSteel", new Color(0.24f, 0.30f, 0.38f, 1f), 0.62f, 0.46f, "Textures/PBR/mat_slate_armor", railMat, pylonMat);
            CreateWalkway(host.transform, "Bridge_CorsairsToDreadnought", new Vector3(-100f, 3.2f, 297f), new Vector3(10f, 5.0f, 297f), 55f, "ImperialSteel", new Color(0.18f, 0.21f, 0.27f, 1f), 0.72f, 0.50f, "Textures/PBR/mat_gunmetal_steel", railMat, pylonMat);

            // 7) Norte - Encouracado Imperial & Arena Final
            CreateWalkway(host.transform, "Bridge_LighthouseToDreadnought", new Vector3(20f, 4.0f, 100f), new Vector3(20f, 5.0f, 230f), 72f, "ImperialSteel", new Color(0.18f, 0.21f, 0.27f, 1f), 0.72f, 0.50f, "Textures/PBR/mat_gunmetal_steel", railMat, pylonMat);
            CreateDeckPlate(host.transform, "Deck_09d_ImperialBroadside", new Vector3(125f, 4.5f, 307.5f), new Vector3(270f, 1.0f, 165f), "ImperialSteel", new Color(0.18f, 0.21f, 0.27f, 1f), 0.72f, 0.50f, "Textures/PBR/mat_gunmetal_steel", trimGoldMat, bollardMat, pylonMat);
            CreateCylinderDeck(host.transform, "Deck_09d_Arena", new Vector3(MarDeNevoaWorldData.ArenaCenterX, 4.0f, MarDeNevoaWorldData.ArenaCenterZ), MarDeNevoaWorldData.ArenaRadius, 2.0f, "ImperialSteel", new Color(0.18f, 0.21f, 0.27f, 1f), 0.72f, 0.50f, "Textures/PBR/mat_gunmetal_steel", trimGoldMat, bollardMat, isSaltReef: false);

            // 8) Anel Externo dos Recifes do Comboio (R = 600..920m, Y = 1.6m) + 4 pieres/passarelas cardeais (N/S/L/O) ate +-980m
            float outerY = MarDeNevoaWorldData.OuterReefRingBaseY;
            float cw = MarDeNevoaWorldData.OuterCausewayHalfWidth * 2f;
            float rIn = MarDeNevoaWorldData.OuterReefRingWalkableInnerRadius;
            float rOut = MarDeNevoaWorldData.OuterReefRingOuterRadius;
            float pierEnd = MarDeNevoaWorldData.OuterCausewayOuterExtent;
            CreateAnnularReefRingDeck(
                host.transform,
                "Ring_OuterConvoyReefs",
                rIn,
                rOut,
                outerY,
                "IonicSaltReefOuter",
                new Color(0.40f, 0.62f, 0.74f, 1f),
                0.18f,
                0.62f,
                "Textures/PBR/ground_crystal",
                trimCyanMat,
                new Color(0.14f, 0.38f, 0.52f) * 0.24f);

            // Norte (+Z, eixo X = 20)
            float nx = MarDeNevoaWorldData.NorthCausewayCenterX;
            CreateWalkway(host.transform, "Causeway_Outer_N_Ramp", new Vector3(nx, 5.0f, 384f), new Vector3(nx, outerY, 520f), cw, "ShipSteel", new Color(0.24f, 0.30f, 0.38f, 1f), 0.62f, 0.46f, "Textures/PBR/mat_slate_armor", railMat, pylonMat);
            CreateWalkway(host.transform, "Causeway_Outer_N_Approach", new Vector3(nx, outerY - 0.02f, 518f), new Vector3(nx, outerY - 0.02f, rIn + 4f), cw, "IonicSaltReef", new Color(0.46f, 0.68f, 0.80f, 1f), 0.18f, 0.66f, "Textures/PBR/ground_crystal", railMat, pylonMat, emission: new Color(0.16f, 0.42f, 0.56f) * 0.24f);
            CreateWalkway(host.transform, "Pier_Outer_N_Jetty", new Vector3(nx, outerY - 0.02f, rOut - 4f), new Vector3(nx, outerY, pierEnd), cw, "ImperialSteel", new Color(0.20f, 0.25f, 0.32f, 1f), 0.70f, 0.50f, "Textures/PBR/mat_gunmetal_steel", railMat, pylonMat);

            // Sul (-Z, eixo X = 0)
            float sx = MarDeNevoaWorldData.SouthCausewayCenterX;
            CreateWalkway(host.transform, "Causeway_Outer_S_Ramp", new Vector3(sx, 1.3f, -330f), new Vector3(sx, outerY, -460f), cw, "IonicSaltReef", new Color(0.46f, 0.68f, 0.80f, 1f), 0.18f, 0.66f, "Textures/PBR/ground_crystal", railMat, pylonMat, emission: new Color(0.16f, 0.42f, 0.56f) * 0.24f);
            CreateWalkway(host.transform, "Causeway_Outer_S_Approach", new Vector3(sx, outerY - 0.02f, -458f), new Vector3(sx, outerY - 0.02f, -(rIn + 4f)), cw, "IonicSaltReef", new Color(0.46f, 0.68f, 0.80f, 1f), 0.18f, 0.66f, "Textures/PBR/ground_crystal", railMat, pylonMat, emission: new Color(0.16f, 0.42f, 0.56f) * 0.24f);
            CreateWalkway(host.transform, "Pier_Outer_S_Jetty", new Vector3(sx, outerY - 0.02f, -(rOut - 4f)), new Vector3(sx, outerY, -pierEnd), cw, "ImperialSteel", new Color(0.20f, 0.25f, 0.32f, 1f), 0.70f, 0.50f, "Textures/PBR/mat_gunmetal_steel", railMat, pylonMat);

            // Oeste (-X, eixo Z = 0)
            float wz = MarDeNevoaWorldData.WestCausewayCenterZ;
            CreateWalkway(host.transform, "Causeway_Outer_W_Ramp", new Vector3(-370f, 2.0f, wz), new Vector3(-460f, outerY, wz), cw, "ShipSteel", new Color(0.24f, 0.30f, 0.38f, 1f), 0.62f, 0.46f, "Textures/PBR/mat_slate_armor", railMat, pylonMat);
            CreateWalkway(host.transform, "Causeway_Outer_W_Approach", new Vector3(-458f, outerY - 0.02f, wz), new Vector3(-(rIn + 4f), outerY - 0.02f, wz), cw, "IonicSaltReef", new Color(0.46f, 0.68f, 0.80f, 1f), 0.18f, 0.66f, "Textures/PBR/ground_crystal", railMat, pylonMat, emission: new Color(0.16f, 0.42f, 0.56f) * 0.24f);
            CreateWalkway(host.transform, "Pier_Outer_W_Jetty", new Vector3(-(rOut - 4f), outerY - 0.02f, wz), new Vector3(-pierEnd, outerY, wz), cw, "ImperialSteel", new Color(0.20f, 0.25f, 0.32f, 1f), 0.70f, 0.50f, "Textures/PBR/mat_gunmetal_steel", railMat, pylonMat);

            // Leste (+X, eixo Z = 0)
            float ez = MarDeNevoaWorldData.EastCausewayCenterZ;
            CreateWalkway(host.transform, "Causeway_Outer_E_Ramp", new Vector3(400f, 3.0f, ez), new Vector3(520f, outerY, ez), cw, "ImperialSteel", new Color(0.18f, 0.21f, 0.27f, 1f), 0.72f, 0.50f, "Textures/PBR/mat_gunmetal_steel", railMat, pylonMat);
            CreateWalkway(host.transform, "Causeway_Outer_E_Approach", new Vector3(518f, outerY - 0.02f, ez), new Vector3(rIn + 4f, outerY - 0.02f, ez), cw, "IonicSaltReef", new Color(0.46f, 0.68f, 0.80f, 1f), 0.18f, 0.66f, "Textures/PBR/ground_crystal", railMat, pylonMat, emission: new Color(0.16f, 0.42f, 0.56f) * 0.24f);
            CreateWalkway(host.transform, "Pier_Outer_E_Jetty", new Vector3(rOut - 4f, outerY - 0.02f, ez), new Vector3(pierEnd, outerY, ez), cw, "ImperialSteel", new Color(0.20f, 0.25f, 0.32f, 1f), 0.70f, 0.50f, "Textures/PBR/mat_gunmetal_steel", railMat, pylonMat);
        }

        private void BuildInteriorSeaOfMistSheets(Transform root)
        {
            var host = new GameObject("MarDeNevoa_InteriorSeaOfMist");
            host.transform.SetParent(root, false);

            var mistShader = Shader.Find("PlanetDiscover/Environment/CavernVolumetricMist");
            var softGroundShader = mistShader == null ? Shader.Find("PlanetDiscover/Environment/SoftGroundTransition") : null;
            var sheetMesh = CreateHorizontalMistGridMesh(24, 24);

            // Escalonadas >= 2200m para cobrir todo o teatro 2000x2000m e fundir suavemente com a saia/nevoa de horizonte (R >= 980m)
            var layers = new[]
            {
                (name: "MistSheet_Upper_Y-3", y: -3.0f, size: 2200f, core: new Color(0.24f, 0.44f, 0.62f, 0.40f), edge: new Color(0.10f, 0.22f, 0.34f, 0.14f), density: 0.56f, scale: 1.65f, drift: new Vector4(0.055f, 0.022f, -0.028f, 0.036f), phase: 1.7f, queue: 3012),
                (name: "MistSheet_Mid_Y-7",   y: -7.0f, size: 2360f, core: new Color(0.16f, 0.34f, 0.52f, 0.66f), edge: new Color(0.07f, 0.17f, 0.28f, 0.30f), density: 0.84f, scale: 2.15f, drift: new Vector4(-0.042f, 0.030f, 0.026f, -0.024f), phase: 5.3f, queue: 3010),
                (name: "MistSheet_Deep_Y-11", y: -11.0f, size: 2520f, core: new Color(0.09f, 0.20f, 0.34f, 0.86f), edge: new Color(0.04f, 0.10f, 0.18f, 0.56f), density: 1.08f, scale: 2.75f, drift: new Vector4(0.024f, -0.034f, -0.030f, -0.018f), phase: 9.1f, queue: 3008)
            };

            for (int i = 0; i < layers.Length; i++)
            {
                var l = layers[i];
                var go = new GameObject(l.name);
                go.transform.SetParent(host.transform, false);
                go.transform.position = new Vector3(0f, l.y, 0f);
                go.transform.localScale = new Vector3(l.size, 1f, l.size);
                go.AddComponent<MeshFilter>().sharedMesh = sheetMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

                Material mat;
                if (mistShader != null)
                {
                    mat = new Material(mistShader) { name = "MAT_MarDeNevoa_" + l.name };
                    mat.SetColor("_CoreColor", l.core);
                    mat.SetColor("_EdgeColor", l.edge);
                    mat.SetFloat("_NoiseScale", l.scale);
                    mat.SetVector("_DriftSpeed", l.drift);
                    mat.SetFloat("_WarpStrength", 0.28f);
                    mat.SetFloat("_Density", l.density);
                    mat.SetFloat("_RadialPower", 0.85f);
                    mat.SetFloat("_SoftDepth", 2.8f);
                    mat.SetFloat("_NearFade", 2.0f);
                    mat.SetFloat("_FarFade", 1200f);
                    mat.SetFloat("_PhaseOffset", l.phase);
                    mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    mat.renderQueue = l.queue;
                }
                else if (softGroundShader != null)
                {
                    mat = new Material(softGroundShader) { name = "MAT_MarDeNevoa_" + l.name };
                    mat.SetColor("_BaseColor", l.core);
                    mat.SetColor("_WarmColor", l.edge);
                    mat.SetFloat("_Mode", 1f);
                    mat.SetFloat("_MistSpeed", 0.022f + i * 0.006f);
                    mat.SetFloat("_Opacity", l.core.a);
                    mat.renderQueue = l.queue;
                }
                else
                {
                    mat = BiomeVisualPolishUtility.CreateTranslucentEnergyBarrierMaterial("MAT_MarDeNevoa_" + l.name, l.core, l.edge * 0.35f);
                }
                mr.sharedMaterial = mat;
            }
        }

        private void BuildIonicStormHazardRings(Transform root, MarDeNevoaBuiltWorld built)
        {
            var host = new GameObject("MarDeNevoa_IonicStormHazards");
            host.transform.SetParent(root, false);
            var fresnelShader = Shader.Find("PlanetDiscover/VFX/EnergyFresnel");
            var noiseTex = Resources.Load<Texture2D>("Textures/VFX/vfx_02_voronoi_energy");
            var ringMesh = CreateEmpAnnulusRingMesh(48);
            var boltMesh = CreateCrossedLightningRibbonMesh(10f, 220f);
            var boltMat = CreateLightningBoltMaterial();

            var zones = MarDeNevoaWorldData.GetIonicStormZones();
            for (int i = 0; i < zones.Count; i++)
            {
                var z = zones[i];
                float y = MarDeNevoaWorldData.SampleWalkableFloorY(z.CenterX, z.CenterZ, out _) + 0.14f;

                bool usesFresnel = fresnelShader != null;
                Material ringMat;
                if (usesFresnel)
                {
                    ringMat = new Material(fresnelShader) { name = "MAT_MarDeNevoa_IonicRing_" + z.ZoneId };
                    if (noiseTex != null && ringMat.HasProperty("_NoiseTex"))
                        ringMat.SetTexture("_NoiseTex", noiseTex);
                    ringMat.SetColor("_Color", new Color(0.22f, 0.78f, 1.00f, 0.32f));
                    ringMat.SetColor("_RimColor", new Color(0.68f, 0.94f, 1.00f, 0.90f));
                    ringMat.SetFloat("_FresnelPower", 0.65f);
                    ringMat.SetFloat("_EmissionPower", 1.25f);
                    ringMat.SetVector("_ScrollSpeed", new Vector4(0.18f, 0.24f, -0.15f, 0.19f));
                    ringMat.SetVector("_Tiling", new Vector4(4.0f, 4.0f, 0f, 0f));
                    ringMat.SetFloat("_Alpha", 0.42f);
                    ringMat.renderQueue = (int)RenderQueue.Transparent + 18;
                }
                else
                {
                    ringMat = BiomeVisualPolishUtility.CreateTranslucentEnergyBarrierMaterial(
                        "MAT_MarDeNevoa_IonicRing_" + z.ZoneId,
                        new Color(0.28f, 0.82f, 1.00f, 0.24f),
                        new Color(0.28f, 0.82f, 1.00f) * 1.4f);
                }

                var ringGo = new GameObject("StormZone_" + z.ZoneId);
                ringGo.transform.SetParent(host.transform, false);
                ringGo.transform.position = new Vector3(z.CenterX, y, z.CenterZ);
                ringGo.transform.localScale = new Vector3(z.Radius, 1f, z.Radius);
                ringGo.AddComponent<MeshFilter>().sharedMesh = ringMesh;
                var mr = ringGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = ringMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

                var bolt = new GameObject("StormBolt_" + z.ZoneId);
                bolt.transform.SetParent(host.transform, false);
                bolt.transform.position = new Vector3(z.CenterX, y, z.CenterZ);
                bolt.AddComponent<MeshFilter>().sharedMesh = boltMesh;
                var bmr = bolt.AddComponent<MeshRenderer>();
                bmr.sharedMaterial = boltMat;
                bmr.shadowCastingMode = ShadowCastingMode.Off;
                bmr.receiveShadows = false;
                bmr.lightProbeUsage = LightProbeUsage.Off;
                bmr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                bolt.SetActive(false);

                var lGo = new GameObject("StrikeLight_" + z.ZoneId);
                lGo.transform.SetParent(host.transform, false);
                lGo.transform.position = new Vector3(z.CenterX, y + 18f, z.CenterZ);
                var l = lGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.56f, 0.94f, 1.00f);
                l.intensity = 0f;
                l.range = z.Radius * 3.0f;
                l.shadows = LightShadows.None;

                built.StormZones.Add(new IonicStormRingVisual
                {
                    Zone = z,
                    RingRenderer = mr,
                    RingMaterial = ringMat,
                    BoltMaterial = boltMat,
                    UsesEnergyFresnel = usesFresnel,
                    StrikeLight = l,
                    BoltColumn = bolt
                });
            }
        }

        private static void BuildStormRainAndMistParticles(Transform root, MarDeNevoaBuiltWorld built)
        {
            var rigGo = new GameObject("Vfx_MarDeNevoa_IonicMist");
            rigGo.transform.SetParent(root, false);
            float spawnY = MarDeNevoaWorldData.SampleWalkableFloorY(MarDeNevoaWorldData.DefaultSpawnX, MarDeNevoaWorldData.DefaultSpawnZ, out _);
            rigGo.transform.position = new Vector3(MarDeNevoaWorldData.DefaultSpawnX, spawnY, MarDeNevoaWorldData.DefaultSpawnZ);
            if (built != null) built.StormFollowVfxRig = rigGo.transform;

            // 1) Chuva ionica inclinada de alta densidade (1800 riscos esticados acompanhando jogador/camera)
            var rainGo = new GameObject("Vfx_MarDeNevoa_StormRain");
            rainGo.transform.SetParent(rigGo.transform, false);
            rainGo.transform.localPosition = new Vector3(0f, 26f, 0f);
            var rainPs = rainGo.AddComponent<ParticleSystem>();
            var rMain = rainPs.main;
            rMain.loop = true;
            rMain.playOnAwake = true;
            rMain.simulationSpace = ParticleSystemSimulationSpace.World;
            rMain.startLifetime = new ParticleSystem.MinMaxCurve(0.72f, 1.05f);
            rMain.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0f);
            rMain.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
            rMain.maxParticles = 1800;
            rMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.64f, 0.86f, 1.00f, 0.34f),
                new Color(0.84f, 0.94f, 1.00f, 0.56f));
            var rEm = rainPs.emission;
            rEm.rateOverTime = 1400f;
            var rShape = rainPs.shape;
            rShape.shapeType = ParticleSystemShapeType.Box;
            rShape.scale = new Vector3(68f, 1.2f, 68f);
            var rVel = rainPs.velocityOverLifetime;
            rVel.enabled = true;
            rVel.space = ParticleSystemSimulationSpace.World;
            rVel.x = new ParticleSystem.MinMaxCurve(8.0f, 11.5f);
            rVel.y = new ParticleSystem.MinMaxCurve(-34.0f, -27.0f);
            rVel.z = new ParticleSystem.MinMaxCurve(-4.5f, -1.8f);
            var rRen = rainGo.GetComponent<ParticleSystemRenderer>();
            if (rRen != null)
            {
                rRen.renderMode = ParticleSystemRenderMode.Stretch;
                rRen.lengthScale = 5.4f;
                rRen.velocityScale = 0.055f;
                var rainMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_Nevoa_Rain", new Color(0.72f, 0.90f, 1.00f, 0.46f), additive: false);
                if (rainMat != null) rRen.sharedMaterial = rainMat;
            }

            // 2) Garoa / spray de nevoa rasante varrendo os conveses
            var sprayGo = new GameObject("Vfx_MarDeNevoa_DeckMistSpray");
            sprayGo.transform.SetParent(rigGo.transform, false);
            sprayGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            var sprayPs = sprayGo.AddComponent<ParticleSystem>();
            var sMain = sprayPs.main;
            sMain.loop = true;
            sMain.playOnAwake = true;
            sMain.simulationSpace = ParticleSystemSimulationSpace.World;
            sMain.startLifetime = new ParticleSystem.MinMaxCurve(3.4f, 5.4f);
            sMain.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0f);
            sMain.startSize = new ParticleSystem.MinMaxCurve(2.6f, 5.4f);
            sMain.maxParticles = 240;
            sMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.42f, 0.72f, 0.90f, 0.10f),
                new Color(0.62f, 0.86f, 1.00f, 0.16f));
            var sEm = sprayPs.emission;
            sEm.rateOverTime = 58f;
            var sShape = sprayPs.shape;
            sShape.shapeType = ParticleSystemShapeType.Box;
            sShape.scale = new Vector3(54f, 4.2f, 54f);
            var sVel = sprayPs.velocityOverLifetime;
            sVel.enabled = true;
            sVel.space = ParticleSystemSimulationSpace.World;
            sVel.x = new ParticleSystem.MinMaxCurve(4.5f, 7.2f);
            sVel.y = new ParticleSystem.MinMaxCurve(-0.15f, 0.35f);
            sVel.z = new ParticleSystem.MinMaxCurve(-2.2f, -0.4f);
            var sRen = sprayGo.GetComponent<ParticleSystemRenderer>();
            if (sRen != null)
            {
                var sprayMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_Nevoa_MistSpray", new Color(0.56f, 0.82f, 0.98f, 0.16f), additive: false);
                if (sprayMat != null) sRen.sharedMaterial = sprayMat;
            }

            // 3) Faiscas ionicas ascendentes ao redor do jogador
            var sparkGo = new GameObject("Vfx_MarDeNevoa_IonicArcSparks");
            sparkGo.transform.SetParent(rigGo.transform, false);
            sparkGo.transform.localPosition = new Vector3(0f, 4f, 0f);
            var sparkPs = sparkGo.AddComponent<ParticleSystem>();
            var kMain = sparkPs.main;
            kMain.loop = true;
            kMain.playOnAwake = true;
            kMain.simulationSpace = ParticleSystemSimulationSpace.World;
            kMain.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.0f);
            kMain.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.6f);
            kMain.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
            kMain.maxParticles = 200;
            kMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.32f, 0.88f, 1.00f, 0.78f),
                new Color(0.86f, 0.96f, 1.00f, 0.62f));
            var kEm = sparkPs.emission;
            kEm.rateOverTime = 44f;
            var kShape = sparkPs.shape;
            kShape.shapeType = ParticleSystemShapeType.Box;
            kShape.scale = new Vector3(76f, 14f, 76f);
            var kVel = sparkPs.velocityOverLifetime;
            kVel.enabled = true;
            kVel.space = ParticleSystemSimulationSpace.World;
            kVel.x = new ParticleSystem.MinMaxCurve(1.5f, 3.2f);
            kVel.y = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
            kVel.z = new ParticleSystem.MinMaxCurve(-1.2f, 0.4f);
            var kRen = sparkGo.GetComponent<ParticleSystemRenderer>();
            if (kRen != null)
            {
                var sparkMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_Nevoa_Mist", new Color(0.55f, 0.90f, 1.00f, 0.65f), additive: true);
                if (sparkMat != null) kRen.sharedMaterial = sparkMat;
            }
        }

        private void BuildDeckDeadZoneCargo(Transform root)
        {
            var host = new GameObject("MarDeNevoa_DeckCargoClusters");
            host.transform.SetParent(root, false);

            var crateMat = _loader.GetOrCreateMaterial("CargoCrateSteel", new Color(0.26f, 0.33f, 0.42f, 1f), 0.55f, 0.38f, null, "Textures/PBR/mat_slate_armor", tiling: new Vector2(1.5f, 1f));
            var crateAmberMat = _loader.GetOrCreateMaterial("CargoCrateAmber", new Color(0.52f, 0.38f, 0.22f, 1f), 0.45f, 0.36f, null, "Textures/PBR/mat_titanium_hull", tiling: new Vector2(1.5f, 1f));
            var beaconMat = _loader.GetOrCreateMaterial("CargoStormBeacon", new Color(0.24f, 0.88f, 1.00f), 0.2f, 0.88f, new Color(0.20f, 0.82f, 1.00f) * 1.9f);
            var bollardMat = _loader.GetOrCreateMaterial("CargoBollard", new Color(0.15f, 0.19f, 0.24f, 1f), 0.72f, 0.45f, null, "Textures/PBR/mat_gunmetal_steel");

            // Caixas de suprimentos, cabecos de amarracao e balizadores nos bolsões livres dos Cargueiros e Flanco Corsario
            (float x, float z, float yaw, bool beacon)[] pockets =
            {
                (-330f, -66f, 12f, true),
                (-360f,  38f, -8f, false),
                (-318f, -18f, 22f, true),
                (-356f,  74f, -15f, false),
                (-242f, -44f, 6f, true),
                (-242f,  66f, -12f, false),
                (-166f, -24f, 18f, true),
                (-166f,  52f, -20f, false),
                (-310f, 270f, 28f, true),
                (-282f, 326f, -14f, false),
                (-192f, 336f, 10f, true),
                (-136f, 314f, -22f, false)
            };

            for (int i = 0; i < pockets.Length; i++)
            {
                var p = pockets[i];
                float y = MarDeNevoaWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                if (!ok) continue;

                var cluster = new GameObject($"CargoCluster_{i + 1:00}");
                cluster.transform.SetParent(host.transform, false);
                cluster.transform.SetPositionAndRotation(new Vector3(p.x, y, p.z), Quaternion.Euler(0f, p.yaw, 0f));

                AddVisualBox(cluster.transform, "CrateA", new Vector3(-1.4f, 0.85f, 0f), new Vector3(2.8f, 1.7f, 1.8f), crateMat);
                AddVisualBox(cluster.transform, "CrateB", new Vector3(1.5f, 0.70f, 0.3f), new Vector3(2.2f, 1.4f, 1.6f), crateAmberMat);
                AddVisualBox(cluster.transform, "CrateTop", new Vector3(-1.3f, 2.25f, 0.05f), new Vector3(1.8f, 1.1f, 1.3f), crateAmberMat);
                AddVisualCylinder(cluster.transform, "Bollard", new Vector3(2.9f, 0.55f, -0.9f), new Vector3(0.68f, 0.55f, 0.68f), bollardMat);
                if (p.beacon)
                {
                    AddVisualCylinder(cluster.transform, "BeaconPole", new Vector3(2.9f, 1.85f, -0.9f), new Vector3(0.20f, 1.30f, 0.20f), bollardMat);
                    AddVisualCylinder(cluster.transform, "BeaconLamp", new Vector3(2.9f, 3.25f, -0.9f), new Vector3(0.42f, 0.24f, 0.42f), beaconMat);
                }
            }
        }

        private void WireInteractablesAndLandmarks(MarDeNevoaBuiltWorld built)
        {
            if (built?.AssetReport == null) return;
            for (int i = 0; i < built.AssetReport.Slots.Count; i++)
            {
                var pop = built.AssetReport.Slots[i];
                var spec = pop.Spec;
                if (spec == null || pop.RootObject == null) continue;

                if (spec.IsInteractable)
                {
                    var st = pop.RootObject.AddComponent<MarDeNevoaInteractableStation>();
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
                    case MarDeNevoaInteractKind.Checkpoint:
                        var cpVis = pop.RootObject.GetComponentInChildren<CheckpointMonolithVisual>(true);
                        if (cpVis != null && !string.IsNullOrEmpty(spec.InteractRefId))
                            built.Checkpoints[spec.InteractRefId] = cpVis;
                        break;

                    case MarDeNevoaInteractKind.SextantCurrentAlpha:
                    case MarDeNevoaInteractKind.SextantCurrentBeta:
                    case MarDeNevoaInteractKind.SextantCurrentGamma:
                    case MarDeNevoaInteractKind.EclipseMaskConsole:
                    {
                        var beacon = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
                        beacon.name = "SextantBeacon";
                        DestroySafe(beacon.GetComponent<Collider>());
                        beacon.transform.SetParent(pop.RootObject.transform, false);
                        beacon.transform.localPosition = new Vector3(0f, 4.9f, 0f);
                        beacon.transform.localScale = Vector3.one * 0.72f;
                        var mr = beacon.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = new Material(_loader.GetOrCreateMaterial(
                            "SextantDormant_" + spec.SlotId,
                            new Color(0.28f, 0.76f, 1.00f), 0.1f, 0.9f,
                            new Color(0.26f, 0.72f, 1.00f) * 2.4f));
                        built.SextantBeacons[spec.InteractKind] = mr;
                        PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                            pop.RootObject, EtherealMistTheme.CosmicPortal, 0.90f, 0.78f);
                        break;
                    }

                    case MarDeNevoaInteractKind.TreasureChest:
                    case MarDeNevoaInteractKind.SuperChest:
                        if (!string.IsNullOrEmpty(spec.InteractRefId))
                            built.ChestRoots[spec.InteractRefId] = pop.RootObject;
                        break;

                    case MarDeNevoaInteractKind.LivingSextantAltar:
                        built.LivingSextantAltarRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "SextantAltarGlow", new Vector3(0f, 2.8f, 0f), new Color(1.00f, 0.86f, 0.34f), 4.0f, 28f);
                        PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                            pop.RootObject, EtherealMistTheme.SolarGoldRelic, 1.15f, 0.95f);
                        break;

                    case MarDeNevoaInteractKind.DarianCompanion:
                        built.DarianNpcRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "DarianHalo", new Vector3(0f, 2.2f, 0f), new Color(0.36f, 0.86f, 1.00f), 2.4f, 14f);
                        break;

                    case MarDeNevoaInteractKind.ConvoyDilemma:
                        built.ConvoyNpcRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "ConvoyHalo", new Vector3(0f, 2.2f, 0f), new Color(1.00f, 0.84f, 0.42f), 2.6f, 18f);
                        break;
                }
            }

            // Cupula visual do Manto de Eclipse sobre o Farol do Sextante quando resolvido
            var dome = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
            dome.name = "EclipseCloakDome";
            DestroySafe(dome.GetComponent<Collider>());
            dome.transform.SetParent(built.WorldRoot.transform, false);
            dome.transform.position = new Vector3(MarDeNevoaWorldData.LighthouseCenterX, 14f, MarDeNevoaWorldData.LighthouseCenterZ);
            dome.transform.localScale = new Vector3(178f, 52f, 178f);
            dome.GetComponent<MeshRenderer>().sharedMaterial = BiomeVisualPolishUtility.CreateTranslucentEnergyBarrierMaterial(
                "MAT_Nevoa_EclipseDome",
                new Color(0.18f, 0.48f, 0.88f, 0.14f),
                new Color(0.32f, 0.86f, 1.00f) * 0.65f);
            dome.SetActive(false);
            built.EclipseShieldDome = dome;
        }

        private Material GetTiledMaterial(
            string keyPrefix,
            Color color,
            float metallic,
            float smoothness,
            string albedoTexPath,
            float widthMeters,
            float lengthMeters,
            float metersPerTile = 4.0f,
            float bumpScale = 1.0f,
            Color? emission = null)
        {
            float tileU = Mathf.Max(0.5f, Mathf.Round((widthMeters / metersPerTile) * 2f) * 0.5f);
            float tileV = Mathf.Max(0.5f, Mathf.Round((lengthMeters / metersPerTile) * 2f) * 0.5f);
            string key = $"{keyPrefix}_{tileU:0.#}x{tileV:0.#}";
            return _loader.GetOrCreateMaterial(
                key, color, metallic, smoothness, emission, albedoTexPath,
                normalTexPath: null, tiling: new Vector2(tileU, tileV), bumpScale: bumpScale);
        }

        private void CreateDeckPlate(
            Transform parent,
            string name,
            Vector3 center,
            Vector3 size,
            string matKey,
            Color tint,
            float metallic,
            float smoothness,
            string albedoTexPath,
            Material trimMat,
            Material bollardMat,
            Material pylonMat,
            bool isSkyBridge = false)
        {
            var deckMat = GetTiledMaterial(matKey, tint, metallic, smoothness, albedoTexPath, size.x, size.z, 4.0f, 1.05f);
            var plate = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            plate.name = name;
            plate.transform.SetParent(parent, false);
            plate.transform.position = center;
            plate.transform.localScale = size;
            var plateRen = plate.GetComponent<MeshRenderer>();
            plateRen.sharedMaterial = deckMat;
            plateRen.receiveShadows = true;

            float deckTopY = center.y + size.y * 0.5f;
            float deckBottomY = center.y - size.y * 0.5f;
            float halfX = size.x * 0.5f;
            float halfZ = size.z * 0.5f;

            // 4-edge glowing deck trims + low armored gunwale curbs
            float trimThick = 0.68f;
            float trimH = 0.06f;
            float curbH = 0.36f;
            float curbThick = 0.72f;
            var curbMat = GetTiledMaterial("GunwaleCurb", new Color(0.16f, 0.21f, 0.28f, 1f), 0.74f, 0.46f, "Textures/PBR/mat_titanium_hull", Mathf.Max(size.x, size.z), 1.5f, 4.0f);

            // North (+Z) & South (-Z) edges
            for (int sz = -1; sz <= 1; sz += 2)
            {
                float zOff = sz * (halfZ - trimThick * 0.5f);
                AddVisualBox(parent, $"{name}_Trim{(sz > 0 ? "N" : "S")}",
                    new Vector3(center.x, deckTopY + trimH * 0.5f, center.z + zOff),
                    new Vector3(size.x, trimH, trimThick), trimMat);
                AddVisualBox(parent, $"{name}_Gunwale{(sz > 0 ? "N" : "S")}",
                    new Vector3(center.x, deckTopY + curbH * 0.5f, center.z + sz * (halfZ + curbThick * 0.4f)),
                    new Vector3(size.x + curbThick * 1.6f, curbH, curbThick), curbMat);
            }
            // East (+X) & West (-X) edges
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float xOff = sx * (halfX - trimThick * 0.5f);
                AddVisualBox(parent, $"{name}_Trim{(sx > 0 ? "E" : "W")}",
                    new Vector3(center.x + xOff, deckTopY + trimH * 0.5f, center.z),
                    new Vector3(trimThick, trimH, size.z), trimMat);
                if (!isSkyBridge)
                {
                    AddVisualBox(parent, $"{name}_Gunwale{(sx > 0 ? "E" : "W")}",
                        new Vector3(center.x + sx * (halfX + curbThick * 0.4f), deckTopY + curbH * 0.5f, center.z),
                        new Vector3(curbThick, curbH, size.z + curbThick * 1.6f), curbMat);
                }
            }

            // Corner mooring bollards
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    if (isSkyBridge && sx == 0) continue;
                    Vector3 bp = new Vector3(center.x + sx * (halfX - 2.0f), deckTopY + 0.58f, center.z + sz * (halfZ - 2.0f));
                    AddVisualCylinder(parent, $"{name}_Bollard_{(sx > 0 ? "E" : "W")}{(sz > 0 ? "N" : "S")}", bp, new Vector3(0.88f, 0.58f, 0.88f), bollardMat);
                    AddVisualCylinder(parent, $"{name}_BollardCap_{(sx > 0 ? "E" : "W")}{(sz > 0 ? "N" : "S")}", bp + Vector3.up * 0.62f, new Vector3(0.96f, 0.08f, 0.96f), trimMat);
                }
            }

            // Substructure bridging floating decks (10-16m) down to sea terrain (Y = -20m)
            float fullSpanH = Mathf.Max(2.0f, deckBottomY - HullBottomY);
            if (isSkyBridge)
            {
                var girderMat = GetTiledMaterial("BridgeGirder", new Color(0.14f, 0.18f, 0.24f, 1f), 0.72f, 0.42f, "Textures/PBR/mat_gunmetal_steel", size.x, 2.0f, 4.0f);
                AddVisualBox(parent, name + "_Girder", new Vector3(center.x, deckBottomY - 0.95f, center.z), new Vector3(size.x * 0.98f, 1.9f, size.z * 0.82f), girderMat);
                int pairs = 4;
                for (int i = 0; i < pairs; i++)
                {
                    float tx = (i + 0.5f) / pairs - 0.5f;
                    float px = center.x + tx * size.x * 0.82f;
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        float pz = center.z + sz * (halfZ * 0.62f);
                        AddVisualCylinder(parent, $"{name}_Pylon_{i}_{(sz > 0 ? "N" : "S")}",
                            new Vector3(px, (deckBottomY + HullBottomY) * 0.5f, pz),
                            new Vector3(3.6f, fullSpanH * 0.5f, 3.6f), pylonMat);
                    }
                }
            }
            else
            {
                float upperH = Mathf.Min(3.8f, fullSpanH * 0.42f);
                var upperMat = GetTiledMaterial("HullSkirtUpper", new Color(0.15f, 0.19f, 0.26f, 1f), 0.70f, 0.44f, "Textures/PBR/mat_gunmetal_steel", Mathf.Max(size.x, size.z), upperH, 4.0f, 1.15f);
                AddVisualBox(parent, name + "_HullSkirt",
                    new Vector3(center.x, deckBottomY - upperH * 0.5f, center.z),
                    new Vector3(size.x * 0.985f, upperH, size.z * 0.985f), upperMat);

                float lowerH = Mathf.Max(1.0f, fullSpanH - upperH);
                var lowerMat = GetTiledMaterial("HullKeelLower", new Color(0.09f, 0.13f, 0.19f, 1f), 0.66f, 0.36f, "Textures/PBR/mat_slate_armor", Mathf.Max(size.x, size.z), lowerH, 5.0f, 1.2f);
                AddVisualBox(parent, name + "_HullKeel",
                    new Vector3(center.x, deckBottomY - upperH - lowerH * 0.5f, center.z),
                    new Vector3(size.x * 0.90f, lowerH, size.z * 0.90f), lowerMat);
            }
        }

        private void CreateCylinderDeck(
            Transform parent,
            string name,
            Vector3 center,
            float radius,
            float height,
            string matKey,
            Color tint,
            float metallic,
            float smoothness,
            string albedoTexPath,
            Material rimMat,
            Material bollardMat,
            bool isSaltReef,
            Color? emission = null)
        {
            float diam = radius * 2f;
            var deckMat = GetTiledMaterial(matKey, tint, metallic, smoothness, albedoTexPath, diam, diam, 4.0f, 1.05f, emission);
            var cyl = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            cyl.name = name;
            cyl.transform.SetParent(parent, false);
            cyl.transform.position = center;
            cyl.transform.localScale = new Vector3(diam, height * 0.5f, diam);
            var cylRen = cyl.GetComponent<MeshRenderer>();
            cylRen.sharedMaterial = deckMat;
            cylRen.receiveShadows = true;

            float deckTopY = center.y + height * 0.5f;
            float deckBottomY = center.y - height * 0.5f;

            // Razor-sharp outer coping band + glowing top rim ring (instead of engulfing the side walls)
            var copingMat = GetTiledMaterial("DeckCoping", new Color(0.18f, 0.23f, 0.30f, 1f), 0.74f, 0.46f, "Textures/PBR/mat_titanium_hull", radius * Mathf.PI * 2f, height, 4.0f);
            AddVisualCylinder(parent, name + "_Coping", center - new Vector3(0f, 0.04f, 0f), new Vector3(radius * 2.025f, height * 0.48f, radius * 2.025f), copingMat);

            var rimRing = new GameObject(name + "_Rim");
            rimRing.transform.SetParent(parent, false);
            rimRing.transform.position = new Vector3(center.x, deckTopY + 0.04f, center.z);
            rimRing.transform.localScale = new Vector3(radius, 1f, radius);
            rimRing.AddComponent<MeshFilter>().sharedMesh = CreateHollowRingMesh(0.975f, 1.015f, 48);
            var rr = rimRing.AddComponent<MeshRenderer>();
            rr.sharedMaterial = rimMat;
            rr.shadowCastingMode = ShadowCastingMode.Off;

            // Substructure bridging floating reefs/platforms down to sea terrain (Y = -20m)
            float fullSpanH = Mathf.Max(2.0f, deckBottomY - HullBottomY);
            float circum = radius * Mathf.PI * 2f;
            if (isSaltReef)
            {
                float t1 = Mathf.Min(3.8f, fullSpanH * 0.30f);
                float t2 = Mathf.Min(5.2f, fullSpanH * 0.34f);
                float t3 = Mathf.Max(1.0f, fullSpanH - t1 - t2);
                var saltCrustMat = GetTiledMaterial("ReefSaltCrust", new Color(0.36f, 0.56f, 0.68f, 1f), 0.12f, 0.50f, "Textures/PBR/ground_crystal", circum, t1, 6.0f, 1.25f);
                var basaltMidMat = GetTiledMaterial("ReefBasaltMid", new Color(0.24f, 0.28f, 0.34f, 1f), 0.08f, 0.34f, "Textures/PBR/mat_basalt_ore", circum, t2, 6.0f, 1.35f);
                var basaltBaseMat = GetTiledMaterial("ReefBasaltBase", new Color(0.14f, 0.18f, 0.24f, 1f), 0.06f, 0.30f, "Textures/PBR/mat_basalt_ore", circum, t3, 7.0f, 1.35f);

                AddVisualCylinder(parent, name + "_ReefTier1", new Vector3(center.x, deckBottomY - t1 * 0.5f, center.z), new Vector3(diam * 0.98f, t1 * 0.5f, diam * 0.98f), saltCrustMat);
                AddVisualCylinder(parent, name + "_ReefTier2", new Vector3(center.x, deckBottomY - t1 - t2 * 0.5f, center.z), new Vector3(diam * 0.91f, t2 * 0.5f, diam * 0.91f), basaltMidMat);
                AddVisualCylinder(parent, name + "_ReefTier3", new Vector3(center.x, deckBottomY - t1 - t2 - t3 * 0.5f, center.z), new Vector3(diam * 0.82f, t3 * 0.5f, diam * 0.82f), basaltBaseMat);
            }
            else
            {
                float collarH = Mathf.Min(4.0f, fullSpanH * 0.38f);
                float caissonH = Mathf.Max(1.0f, fullSpanH - collarH);
                var collarMat = GetTiledMaterial("PlatformCollar", new Color(0.15f, 0.19f, 0.26f, 1f), 0.72f, 0.44f, "Textures/PBR/mat_gunmetal_steel", circum, collarH, 5.0f, 1.15f);
                var caissonMat = GetTiledMaterial("PlatformCaisson", new Color(0.09f, 0.13f, 0.19f, 1f), 0.66f, 0.36f, "Textures/PBR/mat_slate_armor", circum, caissonH, 6.0f, 1.2f);

                AddVisualCylinder(parent, name + "_HullCollar", new Vector3(center.x, deckBottomY - collarH * 0.5f, center.z), new Vector3(diam * 0.97f, collarH * 0.5f, diam * 0.97f), collarMat);
                AddVisualCylinder(parent, name + "_HullCaisson", new Vector3(center.x, deckBottomY - collarH - caissonH * 0.5f, center.z), new Vector3(diam * 0.89f, caissonH * 0.5f, diam * 0.89f), caissonMat);

                int ribs = 8;
                for (int r = 0; r < ribs; r++)
                {
                    float ang = (r / (float)ribs) * Mathf.PI * 2f;
                    Vector3 rPos = new Vector3(center.x + Mathf.Cos(ang) * (radius * 0.94f), (deckBottomY + HullBottomY) * 0.5f, center.z + Mathf.Sin(ang) * (radius * 0.94f));
                    AddVisualCylinder(parent, $"{name}_Buttress_{r}", rPos, new Vector3(6.5f, fullSpanH * 0.5f, 6.5f), bollardMat);
                }
            }
        }

        private void CreateWalkway(
            Transform parent,
            string name,
            Vector3 start,
            Vector3 end,
            float width,
            string matKey,
            Color tint,
            float metallic,
            float smoothness,
            string albedoTexPath,
            Material railMat,
            Material pylonMat,
            Color? emission = null)
        {
            Vector3 delta = end - start;
            float len = delta.magnitude;
            if (len < 0.1f) return;
            Vector3 dir = delta / len;
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 mid = (start + end) * 0.5f - new Vector3(0f, 0.5f, 0f);
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);

            var deckMat = GetTiledMaterial(matKey, tint, metallic, smoothness, albedoTexPath, width, len + 2.0f, 4.0f, 1.05f, emission);
            var deck = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            deck.name = name;
            deck.transform.SetParent(parent, false);
            deck.transform.SetPositionAndRotation(mid, rot);
            deck.transform.localScale = new Vector3(width, 1.0f, len + 2.0f);
            var dRen = deck.GetComponent<MeshRenderer>();
            dRen.sharedMaterial = deckMat;
            dRen.receiveShadows = true;

            float railLocalW = Mathf.Clamp(0.42f / Mathf.Max(1f, width), 0.006f, 0.024f);
            for (int side = -1; side <= 1; side += 2)
            {
                var rail = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                rail.name = $"{name}_Rail{(side < 0 ? "L" : "R")}";
                DestroySafe(rail.GetComponent<Collider>());
                rail.transform.SetParent(deck.transform, false);
                rail.transform.localPosition = new Vector3(side * 0.485f, 0.96f, 0f);
                rail.transform.localScale = new Vector3(railLocalW, 0.92f, 1.0f);
                rail.GetComponent<MeshRenderer>().sharedMaterial = railMat;
            }

            // Under-deck girder truss + paired support pylons descending to sea terrain (Y = -20m)
            var trussMat = GetTiledMaterial("WalkwayTruss", new Color(0.14f, 0.18f, 0.24f, 1f), 0.72f, 0.42f, "Textures/PBR/mat_gunmetal_steel", width * 0.86f, len, 4.0f);
            var truss = AddVisualBox(parent, name + "_Truss", mid - new Vector3(0f, 1.25f, 0f), new Vector3(width * 0.86f, 1.55f, len + 0.5f), trussMat);
            truss.transform.rotation = rot;

            int spanPairs = Mathf.Clamp(Mathf.RoundToInt(len / 42f), 2, 4);
            for (int i = 0; i < spanPairs; i++)
            {
                float t = (i + 0.5f) / spanPairs;
                Vector3 pt = Vector3.Lerp(start, end, t);
                float topY = pt.y - 1.0f;
                float spanH = Mathf.Max(2.0f, topY - HullBottomY);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 pPos = pt + right * (side * width * 0.34f);
                    AddVisualCylinder(parent, $"{name}_Pylon_{i}_{(side < 0 ? "L" : "R")}",
                        new Vector3(pPos.x, (topY + HullBottomY) * 0.5f, pPos.z),
                        new Vector3(3.4f, spanH * 0.5f, 3.4f), pylonMat);
                }
            }
        }

        private void CreateAnnularReefRingDeck(
            Transform parent,
            string name,
            float innerRadius,
            float outerRadius,
            float topY,
            string matKey,
            Color tint,
            float metallic,
            float smoothness,
            string albedoTexPath,
            Material rimMat,
            Color? emission = null,
            int segments = 96)
        {
            float span = outerRadius * 2f;
            var deckMat = GetTiledMaterial(matKey, tint, metallic, smoothness, albedoTexPath, span, span, 14.0f, 1.15f, emission);
            var wallMat = GetTiledMaterial("OuterReefBasaltWall", new Color(0.18f, 0.24f, 0.30f, 1f), 0.10f, 0.36f, "Textures/PBR/mat_basalt_ore", outerRadius * Mathf.PI * 2f, Mathf.Abs(topY - HullBottomY), 10.0f, 1.3f);

            var topGo = new GameObject(name);
            topGo.transform.SetParent(parent, false);
            var topMesh = CreateAnnularRingTopMesh(innerRadius, outerRadius, topY, segments);
            topGo.AddComponent<MeshFilter>().sharedMesh = topMesh;
            var topRen = topGo.AddComponent<MeshRenderer>();
            topRen.sharedMaterial = deckMat;
            topRen.receiveShadows = true;
            var mc = topGo.AddComponent<MeshCollider>();
            mc.sharedMesh = topMesh;

            var skirtGo = new GameObject(name + "_Substructure");
            skirtGo.transform.SetParent(parent, false);
            skirtGo.AddComponent<MeshFilter>().sharedMesh = CreateAnnularRingWallsMesh(innerRadius, outerRadius, topY, HullBottomY, segments);
            var skirtRen = skirtGo.AddComponent<MeshRenderer>();
            skirtRen.sharedMaterial = wallMat;
            skirtRen.shadowCastingMode = ShadowCastingMode.Off;

            // Glowing cyan inner & outer perimeter coping rings matching inner salt reefs
            float[] rimRadii = { innerRadius, outerRadius };
            string[] rimNames = { "_InnerRim", "_OuterRim" };
            for (int i = 0; i < rimRadii.Length; i++)
            {
                var rimGo = new GameObject(name + rimNames[i]);
                rimGo.transform.SetParent(parent, false);
                rimGo.transform.position = new Vector3(0f, topY + 0.05f, 0f);
                rimGo.AddComponent<MeshFilter>().sharedMesh = CreateHollowRingMesh(rimRadii[i] - 1.2f, rimRadii[i] + 1.2f, segments);
                var rr = rimGo.AddComponent<MeshRenderer>();
                rr.sharedMaterial = rimMat;
                rr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static Mesh CreateAnnularRingTopMesh(float innerRadius, float outerRadius, float topY, int segments)
        {
            var m = new Mesh { name = "MarDeNevoa_OuterReefRingTop" };
            int stride = segments + 1;
            var verts = new Vector3[2 * stride];
            var norms = new Vector3[2 * stride];
            var uvs = new Vector2[2 * stride];
            var tris = new int[segments * 6];
            float invSpan = 1f / Mathf.Max(1f, outerRadius * 2f);

            for (int s = 0; s <= segments; s++)
            {
                float ang = (s / (float)segments) * Mathf.PI * 2f;
                float c = Mathf.Cos(ang);
                float sn = Mathf.Sin(ang);
                float ix = c * innerRadius, iz = sn * innerRadius;
                float ox = c * outerRadius, oz = sn * outerRadius;
                verts[s] = new Vector3(ix, topY, iz);
                verts[stride + s] = new Vector3(ox, topY, oz);
                norms[s] = Vector3.up;
                norms[stride + s] = Vector3.up;
                uvs[s] = new Vector2((ix + outerRadius) * invSpan, (iz + outerRadius) * invSpan);
                uvs[stride + s] = new Vector2((ox + outerRadius) * invSpan, (oz + outerRadius) * invSpan);
            }

            int ti = 0;
            for (int s = 0; s < segments; s++)
            {
                int i0 = s;
                int i1 = s + 1;
                int i2 = stride + s;
                int i3 = stride + s + 1;
                tris[ti++] = i0; tris[ti++] = i3; tris[ti++] = i2;
                tris[ti++] = i0; tris[ti++] = i1; tris[ti++] = i3;
            }
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateAnnularRingWallsMesh(float innerRadius, float outerRadius, float topY, float bottomY, int segments)
        {
            var m = new Mesh { name = "MarDeNevoa_OuterReefRingWalls" };
            int stride = segments + 1;
            var verts = new Vector3[4 * stride];
            var norms = new Vector3[4 * stride];
            var uvs = new Vector2[4 * stride];
            var tris = new int[segments * 12];

            for (int s = 0; s <= segments; s++)
            {
                float u = s / (float)segments;
                float ang = u * Mathf.PI * 2f;
                float c = Mathf.Cos(ang);
                float sn = Mathf.Sin(ang);
                Vector3 outN = new Vector3(c, 0f, sn);

                // Outer wall top & bottom (normal outward)
                int oT = s;
                int oB = stride + s;
                verts[oT] = new Vector3(c * outerRadius, topY, sn * outerRadius);
                verts[oB] = new Vector3(c * outerRadius, bottomY, sn * outerRadius);
                norms[oT] = outN;
                norms[oB] = outN;
                uvs[oT] = new Vector2(u, 1f);
                uvs[oB] = new Vector2(u, 0f);

                // Inner wall top & bottom (normal inward toward origin)
                int iT = 2 * stride + s;
                int iB = 3 * stride + s;
                verts[iT] = new Vector3(c * innerRadius, topY, sn * innerRadius);
                verts[iB] = new Vector3(c * innerRadius, bottomY, sn * innerRadius);
                norms[iT] = -outN;
                norms[iB] = -outN;
                uvs[iT] = new Vector2(u, 1f);
                uvs[iB] = new Vector2(u, 0f);
            }

            int ti = 0;
            for (int s = 0; s < segments; s++)
            {
                int oT0 = s, oT1 = s + 1, oB0 = stride + s, oB1 = stride + s + 1;
                tris[ti++] = oT0; tris[ti++] = oT1; tris[ti++] = oB1;
                tris[ti++] = oT0; tris[ti++] = oB1; tris[ti++] = oB0;

                int iT0 = 2 * stride + s, iT1 = 2 * stride + s + 1, iB0 = 3 * stride + s, iB1 = 3 * stride + s + 1;
                tris[ti++] = iT0; tris[ti++] = iB1; tris[ti++] = iT1;
                tris[ti++] = iT0; tris[ti++] = iB0; tris[ti++] = iB1;
            }
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private static GameObject AddVisualBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            go.name = name;
            DestroySafe(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            if (r != null) r.sharedMaterial = mat;
            return go;
        }

        private static GameObject AddVisualCylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            go.name = name;
            DestroySafe(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            if (r != null) r.sharedMaterial = mat;
            return go;
        }

        private static Mesh CreateHorizontalMistGridMesh(int segX, int segZ)
        {
            var m = new Mesh { name = "MarDeNevoa_MistSheetGrid" };
            int vx = segX + 1;
            int vz = segZ + 1;
            var verts = new Vector3[vx * vz];
            var uvs = new Vector2[vx * vz];
            var cols = new Color[vx * vz];
            var tris = new int[segX * segZ * 6];
            for (int z = 0; z < vz; z++)
            {
                float v = z / (float)segZ;
                for (int x = 0; x < vx; x++)
                {
                    float u = x / (float)segX;
                    int idx = z * vx + x;
                    verts[idx] = new Vector3(u - 0.5f, 0f, v - 0.5f);
                    uvs[idx] = new Vector2(u, v);
                    cols[idx] = Color.white;
                }
            }
            int ti = 0;
            for (int z = 0; z < segZ; z++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int i0 = z * vx + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + vx;
                    int i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i3;
                    tris[ti++] = i0; tris[ti++] = i3; tris[ti++] = i1;
                }
            }
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cols;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateEmpAnnulusRingMesh(int segments)
        {
            // Radial band from center (soft translucent core) -> bright outer pulsing storm ring -> feathered outer tip
            var m = new Mesh { name = "MarDeNevoa_EmpAnnulusRing" };
            float[] radii = { 0.0f, 0.56f, 0.80f, 0.96f, 1.04f };
            float[] alphas = { 0.14f, 0.24f, 0.96f, 1.00f, 0.0f };
            int ringCount = radii.Length;
            int stride = segments + 1;
            var verts = new Vector3[ringCount * stride];
            var norms = new Vector3[ringCount * stride];
            var uvs = new Vector2[ringCount * stride];
            var cols = new Color[ringCount * stride];
            var tris = new int[(ringCount - 1) * segments * 6];

            for (int r = 0; r < ringCount; r++)
            {
                float rad = radii[r];
                float a = alphas[r];
                float vCoord = r / (float)(ringCount - 1);
                for (int s = 0; s <= segments; s++)
                {
                    float u = s / (float)segments;
                    float ang = u * Mathf.PI * 2f;
                    int idx = r * stride + s;
                    verts[idx] = new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                    norms[idx] = Vector3.up;
                    uvs[idx] = new Vector2(u * 2f, vCoord);
                    cols[idx] = new Color(1f, 1f, 1f, a);
                }
            }

            int ti = 0;
            for (int r = 0; r < ringCount - 1; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int i0 = r * stride + s;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i3; tris[ti++] = i2;
                    tris[ti++] = i0; tris[ti++] = i1; tris[ti++] = i3;
                }
            }
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.colors = cols;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateHollowRingMesh(float innerRadius, float outerRadius, int segments)
        {
            var m = new Mesh { name = "MarDeNevoa_DeckRimRing" };
            int stride = segments + 1;
            var verts = new Vector3[2 * stride];
            var norms = new Vector3[2 * stride];
            var uvs = new Vector2[2 * stride];
            var tris = new int[segments * 6];
            for (int s = 0; s <= segments; s++)
            {
                float u = s / (float)segments;
                float ang = u * Mathf.PI * 2f;
                float c = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                verts[s] = new Vector3(c * innerRadius, 0f, sn * innerRadius);
                verts[stride + s] = new Vector3(c * outerRadius, 0f, sn * outerRadius);
                norms[s] = Vector3.up;
                norms[stride + s] = Vector3.up;
                uvs[s] = new Vector2(u, 0f);
                uvs[stride + s] = new Vector2(u, 1f);
            }
            int ti = 0;
            for (int s = 0; s < segments; s++)
            {
                int i0 = s;
                int i1 = s + 1;
                int i2 = stride + s;
                int i3 = stride + s + 1;
                tris[ti++] = i0; tris[ti++] = i3; tris[ti++] = i2;
                tris[ti++] = i0; tris[ti++] = i1; tris[ti++] = i3;
            }
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateCrossedLightningRibbonMesh(float width, float height)
        {
            float hw = width * 0.5f;
            var m = new Mesh { name = "MarDeNevoa_CrossedLightningBolt" };
            var verts = new Vector3[]
            {
                new Vector3(-hw, 0f, 0f), new Vector3(hw, 0f, 0f), new Vector3(hw, height, 0f), new Vector3(-hw, height, 0f),
                new Vector3(0f, 0f, -hw), new Vector3(0f, 0f, hw), new Vector3(0f, height, hw), new Vector3(0f, height, -hw)
            };
            var uvs = new Vector2[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
            };
            var tris = new int[] { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6 };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Material CreateLightningBoltMaterial()
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                  ?? Shader.Find("Particles/Standard Unlit")
                  ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null)
                return BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_Nevoa_LightningBolt", new Color(0.66f, 0.94f, 1.00f, 0.95f), additive: true);

            var mat = new Material(sh) { name = "MAT_Nevoa_LightningBolt" };
            var tex = Resources.Load<Texture2D>("Textures/VFX/vfx_04b_lightning_heavy");
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            var tint = new Color(0.76f, 0.95f, 1.00f, 0.95f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent + 25;
            return mat;
        }

        private static bool InCircle2D(float x, float z, float cx, float cz, float r)
        {
            float dx = x - cx;
            float dz = z - cz;
            return dx * dx + dz * dz <= r * r;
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
