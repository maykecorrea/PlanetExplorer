using System;
using System.Collections.Generic;
using PlanetDiscover.Core.EclipsePerpetuo;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.Environment;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.EclipsePerpetuo
{
    public sealed class EclipsePerpetuoInteractableStation : MonoBehaviour, IWorldInteractable
    {
        public string SlotId = "";
        public EclipsePerpetuoInteractKind InteractKind;
        public string InteractRefId = "";
        public float SearchRadiusMeters = 4.8f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    public sealed class EclipsePerpetuoBuiltWorld
    {
        public GameObject WorldRoot;
        public GameObject LoreShrinesRoot;
        public EclipsePerpetuoAssetLoadReport AssetReport;
        public EndlessHorizonVistaController HorizonVista;
        public OpenWorldTerrainBuildResult TerrainResult;
        public ProceduralFoliageCarpetController FoliageCarpet;
        public Light SolarKeyDirectionalLight;
        public Light UmbralFillDirectionalLight;
        public readonly List<EclipsePerpetuoInteractableStation> Interactables = new List<EclipsePerpetuoInteractableStation>();
        public readonly Dictionary<string, GameObject> ChestRoots = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, CheckpointMonolithVisual> Checkpoints = new Dictionary<string, CheckpointMonolithVisual>(StringComparer.OrdinalIgnoreCase);
        public GameObject ObsidianGateRoot;
        public GameObject ObsidianGateBarrierWall;
        public GameObject PolarityCrystalAltarRoot;
        public GameObject SeleneNpcRoot;
        public GameObject NoxianNpcStaticRoot;
        public GameObject IrmaOrlaNpcRoot;
        public Renderer SolarIndicatorRenderer;
        public Renderer ShadowIndicatorRenderer;
        public Renderer PenumbraAltarRenderer;
        public readonly List<(Transform Body, Vector3 BasePos, float Phase, float BobAmp, float RotSpeed)> OrbitingShards =
            new List<(Transform, Vector3, float, float, float)>();
        public readonly List<Material> PulsingPolarityMaterials = new List<Material>();
        public readonly List<(Light Light, float BaseIntensity, float Phase, float Speed)> FlickerLights =
            new List<(Light, float, float, float)>();
    }

    /// <summary>
    /// Construtor 3D AAA da <b>8a Fase — Capitulo VIII: Santuario do Eclipse Perpetuo (2000m x 2000m Full Desktop)</b>.
    /// Topologia: <see cref="OpenWorldTopologyKind.YinYangEclipseHemispheres"/> com terreno chunked 10x10,
    /// Acropole Solar a Oeste, Catacumbas de Obsidiana a Leste, Crista da Penumbra em S, Anel do Horizonte Yin-Yang e folhagem 2000m.
    /// </summary>
    public sealed class EclipsePerpetuoWorldBuilder
    {
        private readonly EclipsePerpetuoAssetSlotLoader _loader = new EclipsePerpetuoAssetSlotLoader();

        public EclipsePerpetuoBuiltWorld Build(Transform hostParent)
        {
            var result = new EclipsePerpetuoBuiltWorld();
            var root = new GameObject("EclipsePerpetuo_World3D_AAA");
            if (hostParent != null) root.transform.SetParent(hostParent, false);
            result.WorldRoot = root;

            var shrinesRoot = new GameObject("EclipsePerpetuo_LoreShrines");
            shrinesRoot.transform.SetParent(root.transform, false);
            result.LoreShrinesRoot = shrinesRoot;

            ConfigureAtmosphereAndLighting(root.transform, result);
            result.HorizonVista = EndlessHorizonVistaController.Attach(
                root.transform,
                EndlessHorizonBiome.Phase8_EclipsePerpetuoTwinSunHorizon,
                Vector3.zero,
                applySkybox: true,
                addSkyFillLight: true);

            result.TerrainResult = BuildEclipseYinYangChunkedTerrain(root.transform);

            BuildMarbleAndObsidianDecks(root.transform);
            BuildPolarityChasmsAndHazards(root.transform, result);
            BuildEclipsedSkyAndOrbitingMonoliths(root.transform, result);
            BuildTwilightMotesParticles(root.transform);

            result.FoliageCarpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                root.transform,
                GroundCarpetBiome.MiragemCrystalSteppe,
                new Bounds(Vector3.zero, new Vector3(EclipsePerpetuoWorldData.HalfExtentMeters * 2f, 120f, EclipsePerpetuoWorldData.HalfExtentMeters * 2f)),
                (x, z) => EclipsePerpetuoTerrainSculptRules.SampleTerrainSculptedY(x, z),
                isExcluded: (x, z) =>
                {
                    EclipsePerpetuoWorldData.SampleWalkableFloorY(x, z, out bool walkable);
                    bool onInnerOrCauseway = walkable && !EclipsePerpetuoWorldData.IsOuterHorizonRing(x, z);
                    bool inCitadel = PlanetaryHabitatSystem.InEllipse(x, z, 0f, 452f, 68f, 68f);
                    return onInnerOrCauseway
                        || EclipsePerpetuoWorldData.IsOuterCauseway(x, z)
                        || EclipsePerpetuoWorldData.IsEclipseAbyssOrChasm(x, z)
                        || EclipsePerpetuoWorldData.IsSurfacePolarityHazard(x, z)
                        || inCitadel;
                },
                localDensityBoost: (x, z) =>
                {
                    float ridgeX = EclipsePerpetuoWorldData.SamplePenumbraRidgeCenterX(z);
                    float distRidge = Mathf.Abs(x - ridgeX);
                    if (distRidge < 160f) return 0.90f;
                    float r = Mathf.Sqrt(x * x + z * z);
                    return r >= EclipsePerpetuoWorldData.OuterRingInnerRadiusMeters
                        && r <= EclipsePerpetuoWorldData.OuterRingOuterRadiusMeters + 20f ? 0.72f : 0.58f;
                },
                maxTotalInstances: 44000);

            var slotsHost = new GameObject("EclipsePerpetuo_DropInAssets_3D");
            slotsHost.transform.SetParent(root.transform, false);
            result.AssetReport = _loader.PopulateSlots(slotsHost.transform, EclipsePerpetuoWorldData.GetWorldAssetSlots(), addColliders: true);

            WireInteractablesAndLandmarks(result);
            EclipsePerpetuoRealisticDresser.EnsureDressed(result);
            AttachDressedLivingFlamesAndVfx(result);
            return result;
        }

        private static OpenWorldTerrainBuildResult BuildEclipseYinYangChunkedTerrain(Transform root)
        {
            var terrainCfg = new BiomeTerrainMaterialConfig
            {
                MaterialName = "Mat_EclipsePerpetuo_AAA",
                LayerAlbedoPaths = new[]
                {
                    "Textures/PBR/ground_plaza",
                    "Textures/PBR/ground_terracotta",
                    "Textures/PBR/mat_basalt_ore",
                    "Textures/PBR/ground_rock",
                    "Textures/PBR/ground_ice",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock"
                },
                LayerNormalPaths = new[]
                {
                    "Textures/PBR/ground_plaza_normal",
                    "Textures/PBR/ground_terracotta_normal",
                    "Textures/PBR/mat_basalt_ore_normal",
                    "Textures/PBR/ground_rock_normal",
                    "Textures/PBR/ground_ice_normal",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock_normal"
                },
                LayerTints = new[]
                {
                    new Color(0.96f, 0.89f, 0.72f, 1f), // L0: Solar ivory plaza marble
                    new Color(0.92f, 0.72f, 0.50f, 1f), // L1: Warm terracotta marble trim
                    new Color(0.24f, 0.20f, 0.36f, 1f), // L2: Frozen obsidian basalt
                    new Color(0.50f, 0.46f, 0.54f, 1f), // L3: Steep cliff rock (triplanar)
                    new Color(0.66f, 0.78f, 1.00f, 1f), // L4: Glacial frost ice
                    new Color(0.86f, 0.70f, 0.96f, 1f)  // L5: Crystal vein Penumbra seam
                },
                LayerScales = new[] { 16.0f, 12.0f, 11.0f, 13.0f, 12.0f, 10.0f },
                LayerSmoothness = new[] { 0.68f, 0.42f, 0.62f, 0.30f, 0.86f, 0.74f },
                EmissiveColor = new Color(0.86f, 0.54f, 0.88f, 1f),
                EmissiveIntensity = 1.28f,
                EmissivePulseSpeed = 1.25f,
                WetSmoothness = 0.92f,
                WetDarken = 0.24f,
                MacroStrength = 0.26f,
                HeightBlendContrast = 1.72f,
                TriplanarStartSlope = 0.34f,
                TriplanarSharpness = 4.2f,
                NormalStrength = 1.12f,
                SplatResolution = 1024,
                WorldSizeMeters = EclipsePerpetuoWorldData.HalfExtentMeters * 2f
            };

            return PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                parent: root,
                namePrefix: "EclipsePerpetuo",
                sizeMeters: EclipsePerpetuoWorldData.HalfExtentMeters * 2f,
                sampleVisualY: EclipsePerpetuoTerrainSculptRules.SampleTerrainSculptedY,
                sampleSoil: EclipsePerpetuoTerrainSculptRules.ComputeSoilWeights,
                cfg: terrainCfg,
                chunksPerSide: 10,
                quadsPerChunk: 56,
                addMeshColliders: false,
                originOffsetX: 0f,
                originOffsetZ: 0f);
        }

        private void ConfigureAtmosphereAndLighting(Transform root, EclipsePerpetuoBuiltWorld built)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.14f, 0.10f, 0.18f, 1f);
            RenderSettings.fogDensity = 0.00065f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.24f, 0.42f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.38f, 0.28f, 0.22f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.10f, 0.16f, 1f);

            var solarKeyGo = new GameObject("EclipsePerpetuo_SolarKeyLight");
            solarKeyGo.transform.SetParent(root, false);
            solarKeyGo.transform.rotation = Quaternion.Euler(36f, -52f, 0f);
            var key = solarKeyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1.00f, 0.86f, 0.60f, 1f);
            key.intensity = 1.42f;
            key.shadows = LightShadows.Soft;
            built.SolarKeyDirectionalLight = key;

            var umbralFillGo = new GameObject("EclipsePerpetuo_UmbralFillLight");
            umbralFillGo.transform.SetParent(root, false);
            umbralFillGo.transform.rotation = Quaternion.Euler(28f, 128f, 0f);
            var fill = umbralFillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.56f, 0.36f, 0.96f, 1f);
            fill.intensity = 0.62f;
            fill.shadows = LightShadows.None;
            built.UmbralFillDirectionalLight = fill;

            AddPointLight(root, "Light_00_SouthGate", new Vector3(0f, 11f, -390f), new Color(0.98f, 0.80f, 0.52f), 2.8f, 42f);
            AddPointLight(root, "Light_01_SolarCourtyard", new Vector3(-240f, 12f, -260f), new Color(1.00f, 0.82f, 0.34f), 3.4f, 48f);
            AddPointLight(root, "Light_02_SolarColonnades", new Vector3(-335f, 13f, 10f), new Color(1.00f, 0.76f, 0.24f), 3.6f, 52f);
            AddPointLight(root, "Light_03_OrlaGardens", new Vector3(-225f, 12f, 250f), new Color(1.00f, 0.86f, 0.50f), 3.2f, 46f);
            AddPointLight(root, "Light_04_PenumbraRidge", new Vector3(0f, 12f, 10f), new Color(0.94f, 0.74f, 0.78f), 2.6f, 38f);
            AddPointLight(root, "Light_05_NightGroves", new Vector3(240f, 12f, -250f), new Color(0.48f, 0.34f, 0.98f), 3.4f, 48f);
            AddPointLight(root, "Light_06_ObsidianCatacombs", new Vector3(335f, 13f, 25f), new Color(0.58f, 0.24f, 1.00f), 3.8f, 52f);
            AddPointLight(root, "Light_07_RingCathedral", new Vector3(EclipsePerpetuoWorldData.ArenaCenterX, 16f, EclipsePerpetuoWorldData.ArenaCenterZ), new Color(0.94f, 0.64f, 0.90f), 4.0f, 54f);
            AddPointLight(root, "Light_08_OuterSW_SolarSanctum", new Vector3(-510f, 14f, -490f), new Color(1.00f, 0.82f, 0.38f), 3.2f, 72f);
            AddPointLight(root, "Light_09_OuterNW_DawnOverlook", new Vector3(-520f, 14f, 500f), new Color(1.00f, 0.86f, 0.52f), 3.2f, 72f);
            AddPointLight(root, "Light_10_OuterSE_FrostNecropolis", new Vector3(520f, 14f, -490f), new Color(0.52f, 0.36f, 1.00f), 3.4f, 72f);
            AddPointLight(root, "Light_11_OuterNE_ObsidianCitadel", new Vector3(520f, 15f, 510f), new Color(0.62f, 0.28f, 1.00f), 3.6f, 76f);

            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "EclipsePerpetuo_BiomePostVolume", BiomePostPreset.EclipsePerpetuo);
        }

        private void BuildMarbleAndObsidianDecks(Transform root)
        {
            var decks = new GameObject("EclipsePerpetuo_MarbleObsidianDecks");
            decks.transform.SetParent(root, false);

            var marbleMat = _loader.GetOrCreateEclipseMaterial(
                "SovereignMarble", new Color(0.76f, 0.72f, 0.68f, 1f), 0.22f, 0.56f, null,
                "Textures/PBR/ground_pbr_01_sovereign_plaza");
            var obsidianMat = _loader.GetOrCreateEclipseMaterial(
                "AbyssalObsidian", new Color(0.14f, 0.12f, 0.22f, 1f), 0.52f, 0.78f,
                new Color(0.28f, 0.14f, 0.48f) * 0.38f,
                "Textures/PBR/ground_pbr_03_crystal_vein_bedrock");
            var solarDeckMat = _loader.GetOrCreateEclipseMaterial(
                "SolarWingMarble", new Color(0.88f, 0.78f, 0.58f, 1f), 0.30f, 0.64f,
                new Color(0.68f, 0.48f, 0.16f) * 0.32f,
                "Textures/PBR/ground_plaza");
            var goldTrimMat = _loader.GetOrCreateEclipseMaterial(
                "SolarGoldTrim", new Color(1.00f, 0.82f, 0.36f, 1f), 0.68f, 0.88f,
                new Color(1.00f, 0.78f, 0.26f) * 1.35f);
            var violetTrimMat = _loader.GetOrCreateEclipseMaterial(
                "UmbralVioletTrim", new Color(0.62f, 0.30f, 1.00f, 1f), 0.45f, 0.88f,
                new Color(0.62f, 0.28f, 1.00f) * 1.45f);

            // 1. Portao Sul da Penumbra
            CreateEllipseDeck(decks.transform, "Deck_SouthPenumbraGate", new Vector3(0f, -0.55f, -390f), 92f, 64f, 1.1f, marbleMat, goldTrimMat);

            // 2. Crista da Penumbra em S (segmentos continuos acompanhando SamplePenumbraRidgeCenterX)
            const int spineSegments = 12;
            for (int i = 0; i < spineSegments; i++)
            {
                float z0 = Mathf.Lerp(-355f, 238f, (float)i / spineSegments);
                float z1 = Mathf.Lerp(-355f, 238f, (float)(i + 1) / spineSegments);
                float x0 = EclipsePerpetuoWorldData.SamplePenumbraRidgeCenterX(z0);
                float x1 = EclipsePerpetuoWorldData.SamplePenumbraRidgeCenterX(z1);
                float y0 = Mathf.Lerp(0.0f, 4.4f, (float)i / spineSegments);
                float y1 = Mathf.Lerp(0.0f, 4.4f, (float)(i + 1) / spineSegments);
                float w = (Mathf.Abs((z0 + z1) * 0.5f) < 120f) ? 104f : 74f;
                CreateBridge(decks.transform, $"Spine_PenumbraRidge_{i + 1:00}", new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), w, marbleMat, goldTrimMat);
            }
            CreateEllipseDeck(decks.transform, "Deck_CentralPenumbraPlaza", new Vector3(0f, 1.85f, 0f), 108f, 96f, 1.1f, marbleMat, goldTrimMat);

            // 3. Hemisferio Oeste — Acropole de Marmore Solar
            CreateBridge(decks.transform, "Bridge_South_to_Solar", new Vector3(-34f, 0.0f, -365f), new Vector3(-182f, 1.0f, -290f), 46f, solarDeckMat, goldTrimMat);
            CreateEllipseDeck(decks.transform, "Deck_01_SolarCourtyard", new Vector3(-240f, 0.45f, -260f), 128f, 102f, 1.1f, solarDeckMat, goldTrimMat);
            CreateBridge(decks.transform, "Bridge_SolarSW_to_West", new Vector3(-265f, 1.0f, -178f), new Vector3(-322f, 2.0f, -86f), 50f, solarDeckMat, goldTrimMat);
            CreateEllipseDeck(decks.transform, "Deck_02_SolarColonnades", new Vector3(-335f, 1.45f, 10f), 114f, 140f, 1.1f, solarDeckMat, goldTrimMat);
            CreateBridge(decks.transform, "Bridge_SolarWest_to_Ridge", new Vector3(-252f, 2.0f, 6f), new Vector3(-54f, 2.4f, 4f), 46f, solarDeckMat, goldTrimMat);
            CreateBridge(decks.transform, "Bridge_SolarWest_to_Orla", new Vector3(-306f, 2.0f, 112f), new Vector3(-248f, 3.4f, 198f), 46f, solarDeckMat, goldTrimMat);
            CreateEllipseDeck(decks.transform, "Deck_03_OrlaGardens", new Vector3(-225f, 2.85f, 250f), 124f, 98f, 1.1f, solarDeckMat, goldTrimMat);
            CreateBridge(decks.transform, "Bridge_Orla_to_North", new Vector3(-145f, 3.4f, 258f), new Vector3(-44f, 4.4f, 250f), 42f, solarDeckMat, goldTrimMat);

            // 4. Hemisferio Leste — Catacumbas de Obsidiana Congelada
            CreateBridge(decks.transform, "Bridge_South_to_NightGrove", new Vector3(34f, 0.0f, -365f), new Vector3(182f, 1.4f, -280f), 46f, obsidianMat, violetTrimMat);
            CreateEllipseDeck(decks.transform, "Deck_05_NightGrove", new Vector3(240f, 0.85f, -250f), 128f, 102f, 1.1f, obsidianMat, violetTrimMat);
            CreateBridge(decks.transform, "Bridge_NightGrove_to_Catacombs", new Vector3(268f, 1.4f, -168f), new Vector3(322f, 2.6f, -72f), 50f, obsidianMat, violetTrimMat);
            CreateEllipseDeck(decks.transform, "Deck_06_ObsidianCatacombs", new Vector3(335f, 2.05f, 25f), 114f, 140f, 1.1f, obsidianMat, violetTrimMat);
            CreateBridge(decks.transform, "Bridge_Catacombs_to_Ridge", new Vector3(252f, 2.6f, 12f), new Vector3(54f, 2.4f, 6f), 46f, obsidianMat, violetTrimMat);
            CreateBridge(decks.transform, "Bridge_Catacombs_to_NE", new Vector3(292f, 2.6f, 124f), new Vector3(168f, 3.8f, 232f), 46f, obsidianMat, violetTrimMat);
            CreateBridge(decks.transform, "Bridge_NE_to_North", new Vector3(168f, 3.8f, 232f), new Vector3(46f, 4.4f, 250f), 42f, obsidianMat, violetTrimMat);

            // 5. Antecamara & Catedral do Anel do Eclipse (Norte)
            CreateEllipseDeck(decks.transform, "Deck_NorthAntechamber", new Vector3(0f, 3.85f, 245f), 84f, 40f, 1.1f, obsidianMat, violetTrimMat);
            CreateBridge(decks.transform, "Bridge_ObsidianGate_Viaduct", new Vector3(0f, 4.4f, 262f), new Vector3(0f, 5.0f, 304f), 42f, marbleMat, goldTrimMat);
            CreateEllipseDeck(decks.transform, "Deck_07_RingCathedralArena", new Vector3(EclipsePerpetuoWorldData.ArenaCenterX, 4.45f, EclipsePerpetuoWorldData.ArenaCenterZ), EclipsePerpetuoWorldData.ArenaRadius, EclipsePerpetuoWorldData.ArenaRadius, 1.1f, obsidianMat, goldTrimMat);

            // 6. Pedestais monumentais para ancorar Prop_PendulumCore_North (0,418,Y=10m) e Landmark_EclipseCitadel (0,452,Y=-2m)
            CreateSteppedStonePedestal(decks.transform, "Pedestal_PendulumCore_North", 0f, 418f, topY: 10.2f, bottomY: -18f, topRadius: 11.5f, obsidianMat, goldTrimMat);
            CreateSteppedStonePedestal(decks.transform, "Pedestal_EclipseCitadel_North", 0f, 452f, topY: -1.8f, bottomY: -18f, topRadius: 44f, obsidianMat, violetTrimMat);

            // 7. 4 Grandes Calcadas Exteriores (2000x2000m, N/S/L/O ate ±980m, 72m de largura)
            float causewayW = EclipsePerpetuoWorldData.CausewayHalfWidthMeters * 2f;
            float outerEnd = EclipsePerpetuoWorldData.CausewayOuterExtentMeters;
            CreateCausewayDeck(decks.transform, "Causeway_South_Outer", new Vector3(0f, 0.0f, -438f), new Vector3(0f, 0.0f, -outerEnd), causewayW, marbleMat, violetTrimMat, goldTrimMat);
            CreateCausewayDeck(decks.transform, "Causeway_West_SolarOuter", new Vector3(-430f, 2.0f, 10f), new Vector3(-outerEnd, 2.0f, 10f), causewayW, solarDeckMat, goldTrimMat, goldTrimMat);
            CreateCausewayDeck(decks.transform, "Causeway_East_ObsidianOuter", new Vector3(430f, 2.6f, 25f), new Vector3(outerEnd, 2.6f, 25f), causewayW, obsidianMat, violetTrimMat, violetTrimMat);
            CreateCausewayDeck(decks.transform, "Causeway_North_EclipseOuter", new Vector3(0f, 1.8f, EclipsePerpetuoWorldData.OuterRingInnerRadiusMeters), new Vector3(0f, 1.8f, outerEnd), causewayW, marbleMat, goldTrimMat, violetTrimMat);
        }

        private void BuildPolarityChasmsAndHazards(Transform root, EclipsePerpetuoBuiltWorld built)
        {
            var host = new GameObject("EclipsePerpetuo_PolarityChasms");
            host.transform.SetParent(root, false);

            var abyssMat = _loader.GetOrCreateEclipseMaterial(
                "TwilightAbyss", new Color(0.28f, 0.16f, 0.56f, 1f), 0.16f, 0.92f,
                new Color(0.38f, 0.20f, 0.72f) * 1.45f);
            built.PulsingPolarityMaterials.Add(abyssMat);

            var hazardMat = _loader.GetOrCreateEclipseMaterial(
                "PolarityFlareDisc", new Color(1.00f, 0.64f, 0.22f, 1f), 0.10f, 0.94f,
                new Color(1.00f, 0.58f, 0.18f) * 1.95f);
            built.PulsingPolarityMaterials.Add(hazardMat);

            CreateGlowSlab(host.transform, "Abyss_WestValley", new Vector3(-168f, -10.5f, -40f), new Vector3(68f, 0.5f, 360f), hazardMat);
            CreateGlowSlab(host.transform, "Abyss_EastValley", new Vector3(168f, -10.5f, -40f), new Vector3(68f, 0.5f, 360f), abyssMat);
            CreateGlowSlab(host.transform, "Abyss_CathedralMoat", new Vector3(EclipsePerpetuoWorldData.ArenaCenterX, -9.2f, EclipsePerpetuoWorldData.ArenaCenterZ), new Vector3(230f, 0.5f, 230f), abyssMat);

            CreateDisc(host.transform, "PolarityPool_SW", new Vector3(-280f, 1.06f, -120f), 8.2f, hazardMat);
            CreateDisc(host.transform, "PolarityPool_SE", new Vector3(280f, 1.46f, -120f), 8.2f, abyssMat);
            CreateDisc(host.transform, "PolarityPool_MidW", new Vector3(-126f, 2.26f, 20f), 7.6f, hazardMat);
            CreateDisc(host.transform, "PolarityPool_MidE", new Vector3(126f, 2.46f, 20f), 7.6f, abyssMat);
            CreateDisc(host.transform, "PolarityPool_NW", new Vector3(-308f, 2.06f, 88f), 7.8f, hazardMat);
            CreateDisc(host.transform, "PolarityPool_NE", new Vector3(308f, 2.66f, 88f), 7.8f, abyssMat);
        }

        private void BuildEclipsedSkyAndOrbitingMonoliths(Transform root, EclipsePerpetuoBuiltWorld built)
        {
            var skyHost = new GameObject("EclipsePerpetuo_SkyEclipse");
            skyHost.transform.SetParent(root, false);

            var coronaMat = _loader.GetOrCreateEclipseMaterial(
                "EclipseCorona", new Color(1.00f, 0.86f, 0.44f, 1f), 0.2f, 0.9f,
                new Color(1.00f, 0.78f, 0.30f) * 2.4f);
            var darkDiscMat = _loader.GetOrCreateEclipseMaterial(
                "EclipseDarkMoon", new Color(0.05f, 0.04f, 0.08f, 1f), 0.3f, 0.5f,
                new Color(0.18f, 0.08f, 0.30f) * 0.6f);

            // Grande Sol Eclipsado alem da borda Norte (+1000m) preservando o enquadramento epico desde o spawn
            CreateSkyOrb(skyHost.transform, "EclipseSunCorona", new Vector3(0f, 208f, 1360f), 206f, coronaMat);
            CreateSkyOrb(skyHost.transform, "EclipseUmbralMoon", new Vector3(0f, 208f, 1324f), 170f, darkDiscMat);

            EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("eg_crystal_anu_prism", out PlanetaryDriveAssetSpec solarPrismSpec);
            EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("sec_obs_shard_cluster_hero", out PlanetaryDriveAssetSpec umbralShardSpec);
            EclipsePerpetuoPhase8DriveAssetCatalog.TryGet("ice_crystal_spire_cluster", out PlanetaryDriveAssetSpec frostSpireSpec);

            GameObject solarPrismPrefab = !string.IsNullOrEmpty(solarPrismSpec.ResourcePath)
                ? Resources.Load<GameObject>(solarPrismSpec.ResourcePath) : null;
            GameObject umbralShardPrefab = !string.IsNullOrEmpty(umbralShardSpec.ResourcePath)
                ? Resources.Load<GameObject>(umbralShardSpec.ResourcePath) : null;
            GameObject frostSpirePrefab = !string.IsNullOrEmpty(frostSpireSpec.ResourcePath)
                ? Resources.Load<GameObject>(frostSpireSpec.ResourcePath) : null;

            for (int i = 0; i < 36; i++)
            {
                bool isOuter = i >= 20;
                int idx = isOuter ? i - 20 : i;
                int ringTotal = isOuter ? 16 : 20;
                float ang = (idx / (float)ringTotal) * Mathf.PI * 2f + (isOuter ? 0.19f : 0f);
                float rad = isOuter ? (560f + (idx % 3) * 140f) : (165f + (idx % 3) * 95f);
                float h = isOuter ? (46f + (idx % 4) * 18f) : (28f + (idx % 4) * 14f);
                Vector3 bp = new Vector3(Mathf.Cos(ang) * rad, h, Mathf.Sin(ang) * rad);
                bool solarWest = Mathf.Cos(ang) < 0f;
                float targetH = isOuter ? (14.0f + (idx % 3) * 4.0f) : (8.6f + (idx % 3) * 2.6f);

                GameObject selectedPrefab = solarWest
                    ? solarPrismPrefab
                    : ((i % 2 == 0) ? umbralShardPrefab : frostSpirePrefab);
                string selectedPath = solarWest
                    ? solarPrismSpec.ResourcePath
                    : ((i % 2 == 0) ? umbralShardSpec.ResourcePath : frostSpireSpec.ResourcePath);

                GameObject monolith;
                if (selectedPrefab != null)
                {
                    monolith = UnityEngine.Object.Instantiate(selectedPrefab, skyHost.transform, false);
                    monolith.name = $"OrbitingPolarityMonolith_{i + 1:00}";
                    foreach (var c in monolith.GetComponentsInChildren<Collider>(true))
                        DestroySafe(c);
                    PlanetaryDriveKitDresserBase.EnsureEnvironmentKitMaterialsHaveTextures(monolith, selectedPath);
                    monolith.transform.localScale = Vector3.one;
                    monolith.transform.position = Vector3.zero;
                    monolith.transform.rotation = Quaternion.Euler((i % 3 - 1) * 8f, i * 37f, (i % 2 == 0 ? 6f : -6f));
                    if (TryComputeRendererBounds(monolith, out Bounds b) && b.size.y > 0.05f)
                    {
                        float s = Mathf.Clamp(targetH / b.size.y, 0.08f, 20f);
                        monolith.transform.localScale = Vector3.one * s;
                    }
                    monolith.transform.position = bp;
                    var rends = monolith.GetComponentsInChildren<Renderer>(true);
                    for (int r = 0; r < rends.Length; r++)
                        if (rends[r] != null) rends[r].shadowCastingMode = ShadowCastingMode.Off;
                }
                else
                {
                    monolith = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                    monolith.name = $"OrbitingPolarityMonolith_{i + 1:00}";
                    DestroySafe(monolith.GetComponent<Collider>());
                    monolith.transform.SetParent(skyHost.transform, false);
                    monolith.transform.position = bp;
                    monolith.transform.localScale = new Vector3(isOuter ? 3.8f : 2.4f, targetH, isOuter ? 3.8f : 2.4f);
                    monolith.GetComponent<MeshRenderer>().sharedMaterial = solarWest ? coronaMat : darkDiscMat;
                    monolith.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }

                built.OrbitingShards.Add((monolith.transform, bp, i * 0.68f, (isOuter ? 2.8f : 2.0f) + (i % 3) * 0.9f, 10f + (i % 3) * 4.5f));
            }
        }

        private static void BuildTwilightMotesParticles(Transform root)
        {
            var vfxHost = new GameObject("EclipsePerpetuo_NarrativeVfx");
            vfxHost.transform.SetParent(root, false);

            // Subtle central twilight motes bridging the sanctuary
            CreateBoxParticleEmitter(
                vfxHost.transform,
                "Vfx_EclipsePerpetuo_TwilightMotes",
                new Vector3(0f, 8f, 0f),
                new Vector3(360f, 24f, 680f),
                new Color(1.00f, 0.86f, 0.42f, 0.72f),
                new Color(0.66f, 0.34f, 1.00f, 0.68f),
                rate: 28f, maxParticles: 240, minSize: 0.20f, maxSize: 0.48f,
                minLife: 4.5f, maxLife: 8.5f, minSpeed: 0.4f, maxSpeed: 1.4f,
                gravity: -0.02f, additive: true);

            // Solar West golden drifting petals (Orla Gardens, Courtyard, Colonnades)
            CreateBoxParticleEmitter(
                vfxHost.transform,
                "Vfx_Eclipse_SolarGardenPetals",
                new Vector3(-225f, 10.5f, 250f),
                new Vector3(175f, 14f, 150f),
                new Color(1.00f, 0.88f, 0.46f, 0.92f),
                new Color(1.00f, 0.72f, 0.38f, 0.84f),
                rate: 26f, maxParticles: 220, minSize: 0.22f, maxSize: 0.44f,
                minLife: 5.5f, maxLife: 9.5f, minSpeed: 0.5f, maxSpeed: 1.6f,
                gravity: 0.06f, additive: false);
            CreateBoxParticleEmitter(
                vfxHost.transform,
                "Vfx_Eclipse_SolarCourtyardPetals",
                new Vector3(-240f, 8.0f, -260f),
                new Vector3(170f, 12f, 140f),
                new Color(1.00f, 0.86f, 0.40f, 0.86f),
                new Color(1.00f, 0.78f, 0.48f, 0.76f),
                rate: 16f, maxParticles: 140, minSize: 0.20f, maxSize: 0.38f,
                minLife: 5.0f, maxLife: 8.5f, minSpeed: 0.4f, maxSpeed: 1.3f,
                gravity: 0.05f, additive: false);
            CreateBoxParticleEmitter(
                vfxHost.transform,
                "Vfx_Eclipse_SolarColonnadesMotes",
                new Vector3(-335f, 9.5f, 10f),
                new Vector3(155f, 14f, 195f),
                new Color(1.00f, 0.84f, 0.34f, 0.88f),
                new Color(1.00f, 0.68f, 0.24f, 0.78f),
                rate: 20f, maxParticles: 160, minSize: 0.18f, maxSize: 0.42f,
                minLife: 4.5f, maxLife: 8.0f, minSpeed: 0.5f, maxSpeed: 1.7f,
                gravity: -0.04f, additive: true);

            // Umbral East violet frost-ash (Night Grove) & rising ash/embers (Obsidian Catacombs)
            CreateBoxParticleEmitter(
                vfxHost.transform,
                "Vfx_Eclipse_NightGroveFrostAsh",
                new Vector3(240f, 9.5f, -250f),
                new Vector3(180f, 14f, 150f),
                new Color(0.72f, 0.62f, 1.00f, 0.86f),
                new Color(0.56f, 0.76f, 1.00f, 0.74f),
                rate: 24f, maxParticles: 200, minSize: 0.18f, maxSize: 0.42f,
                minLife: 5.5f, maxLife: 9.5f, minSpeed: 0.4f, maxSpeed: 1.5f,
                gravity: 0.05f, additive: true);
            CreateBoxParticleEmitter(
                vfxHost.transform,
                "Vfx_Eclipse_CatacombsUmbralAsh",
                new Vector3(335f, 8.5f, 25f),
                new Vector3(165f, 14f, 200f),
                new Color(0.68f, 0.32f, 1.00f, 0.90f),
                new Color(0.40f, 0.24f, 0.82f, 0.76f),
                rate: 26f, maxParticles: 220, minSize: 0.20f, maxSize: 0.46f,
                minLife: 4.5f, maxLife: 8.5f, minSpeed: 0.6f, maxSpeed: 1.9f,
                gravity: -0.08f, additive: true);

            // S-curve Penumbra seam starlight motes marking the twilight boundary
            float[] seamZ = { -240f, -120f, 0f, 120f, 210f };
            for (int i = 0; i < seamZ.Length; i++)
            {
                float z = seamZ[i];
                float rx = EclipsePerpetuoWorldData.SamplePenumbraRidgeCenterX(z);
                float ry = Mathf.Lerp(2.2f, 6.2f, Mathf.InverseLerp(-355f, 238f, z));
                CreateBoxParticleEmitter(
                    vfxHost.transform,
                    $"Vfx_Eclipse_PenumbraSeamStarlight_{i + 1:00}",
                    new Vector3(rx, ry + 3.0f, z),
                    new Vector3(44f, 9f, 64f),
                    new Color(1.00f, 0.92f, 0.68f, 0.92f),
                    new Color(0.76f, 0.56f, 1.00f, 0.88f),
                    rate: 12f, maxParticles: 110, minSize: 0.16f, maxSize: 0.36f,
                    minLife: 3.8f, maxLife: 7.2f, minSpeed: 0.3f, maxSpeed: 1.2f,
                    gravity: -0.04f, additive: true);
            }

            // North Cathedral Arena eclipse vortex motes
            CreateBoxParticleEmitter(
                vfxHost.transform,
                "Vfx_Eclipse_CathedralRingMotes",
                new Vector3(EclipsePerpetuoWorldData.ArenaCenterX, 10.5f, EclipsePerpetuoWorldData.ArenaCenterZ),
                new Vector3(135f, 16f, 135f),
                new Color(1.00f, 0.82f, 0.36f, 0.92f),
                new Color(0.68f, 0.30f, 1.00f, 0.92f),
                rate: 28f, maxParticles: 240, minSize: 0.22f, maxSize: 0.52f,
                minLife: 4.0f, maxLife: 7.8f, minSpeed: 0.5f, maxSpeed: 1.8f,
                gravity: -0.05f, additive: true);

            // Outer 2000m Yin-Yang Horizon Ring ambient polarity motes
            CreateBoxParticleEmitter(
                vfxHost.transform,
                "Vfx_Eclipse_OuterSolarMotes_W",
                new Vector3(-680f, 12f, 0f),
                new Vector3(320f, 22f, 920f),
                new Color(1.00f, 0.86f, 0.42f, 0.72f),
                new Color(1.00f, 0.68f, 0.28f, 0.62f),
                rate: 22f, maxParticles: 220, minSize: 0.24f, maxSize: 0.54f,
                minLife: 5.0f, maxLife: 9.0f, minSpeed: 0.4f, maxSpeed: 1.5f,
                gravity: -0.03f, additive: true);
            CreateBoxParticleEmitter(
                vfxHost.transform,
                "Vfx_Eclipse_OuterUmbralMotes_E",
                new Vector3(680f, 12f, 0f),
                new Vector3(320f, 22f, 920f),
                new Color(0.64f, 0.34f, 1.00f, 0.74f),
                new Color(0.42f, 0.56f, 1.00f, 0.64f),
                rate: 22f, maxParticles: 220, minSize: 0.24f, maxSize: 0.54f,
                minLife: 5.0f, maxLife: 9.0f, minSpeed: 0.4f, maxSpeed: 1.5f,
                gravity: -0.03f, additive: true);
            CreateBoxParticleEmitter(
                vfxHost.transform,
                "Vfx_Eclipse_OuterPenumbraMotes_S",
                new Vector3(0f, 11f, -720f),
                new Vector3(680f, 20f, 260f),
                new Color(1.00f, 0.88f, 0.56f, 0.68f),
                new Color(0.70f, 0.44f, 1.00f, 0.68f),
                rate: 18f, maxParticles: 180, minSize: 0.22f, maxSize: 0.50f,
                minLife: 4.8f, maxLife: 8.8f, minSpeed: 0.4f, maxSpeed: 1.4f,
                gravity: -0.02f, additive: true);
            CreateBoxParticleEmitter(
                vfxHost.transform,
                "Vfx_Eclipse_OuterPenumbraMotes_N",
                new Vector3(0f, 12f, 740f),
                new Vector3(680f, 22f, 260f),
                new Color(1.00f, 0.82f, 0.44f, 0.72f),
                new Color(0.68f, 0.36f, 1.00f, 0.72f),
                rate: 18f, maxParticles: 180, minSize: 0.22f, maxSize: 0.50f,
                minLife: 4.8f, maxLife: 8.8f, minSpeed: 0.4f, maxSpeed: 1.4f,
                gravity: -0.02f, additive: true);
        }

        private void WireInteractablesAndLandmarks(EclipsePerpetuoBuiltWorld built)
        {
            if (built?.AssetReport == null) return;

            for (int i = 0; i < built.AssetReport.Slots.Count; i++)
            {
                var pop = built.AssetReport.Slots[i];
                var spec = pop.Spec;
                if (spec == null || pop.RootObject == null) continue;

                if (spec.IsInteractable)
                {
                    var st = pop.RootObject.AddComponent<EclipsePerpetuoInteractableStation>();
                    st.SlotId = spec.SlotId;
                    st.InteractKind = spec.InteractKind;
                    st.InteractRefId = spec.InteractRefId;
                    st.SearchRadiusMeters = spec.InteractRadiusMeters;
                    st.DisplayNamePt = spec.DisplayNamePt;
                    st.DisplayNameEn = spec.DisplayNameEn;
                    built.Interactables.Add(st);
                }

                if (spec.SlotId == "NPC_NoxianVaelor_Static")
                {
                    built.NoxianNpcStaticRoot = pop.RootObject;
                    AddPointLight(pop.RootObject.transform, "TwinsHalo", new Vector3(0f, 2.0f, 0f), new Color(0.62f, 0.36f, 1.00f), 2.4f, 14f);
                    continue;
                }

                switch (spec.InteractKind)
                {
                    case EclipsePerpetuoInteractKind.Checkpoint:
                        var cpVis = pop.RootObject.GetComponentInChildren<CheckpointMonolithVisual>(true);
                        if (cpVis != null && !string.IsNullOrEmpty(spec.InteractRefId))
                            built.Checkpoints[spec.InteractRefId] = cpVis;
                        break;

                    case EclipsePerpetuoInteractKind.SolarReflector:
                    {
                        var orb = CreateIndicatorOrb(pop.RootObject.transform, "SolarIndicator", new Vector3(0f, 5.4f, 0f), new Color(1.00f, 0.84f, 0.30f));
                        built.SolarIndicatorRenderer = orb;
                        EtherealAssetMistAuraController.Attach(pop.RootObject, EtherealMistTheme.SolarGoldRelic, 1.0f, 0.85f);
                        break;
                    }

                    case EclipsePerpetuoInteractKind.ShadowAnchor:
                    {
                        var orb = CreateIndicatorOrb(pop.RootObject.transform, "ShadowIndicator", new Vector3(0f, 5.2f, 0f), new Color(0.64f, 0.28f, 1.00f));
                        built.ShadowIndicatorRenderer = orb;
                        EtherealAssetMistAuraController.Attach(pop.RootObject, EtherealMistTheme.TemporalAmethyst, 1.0f, 0.85f);
                        break;
                    }

                    case EclipsePerpetuoInteractKind.PenumbraAltar:
                    {
                        var orb = CreateIndicatorOrb(pop.RootObject.transform, "PenumbraCoreOrb", new Vector3(0f, 5.2f, 0f), new Color(0.92f, 0.78f, 0.96f));
                        built.PenumbraAltarRenderer = orb;
                        EtherealAssetMistAuraController.Attach(pop.RootObject, EtherealMistTheme.CrystalDestiny, 1.15f, 0.92f);
                        break;
                    }

                    case EclipsePerpetuoInteractKind.ObsidianSanctumGate:
                    {
                        built.ObsidianGateRoot = pop.RootObject;
                        var wall = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                        wall.name = "ObsidianSanctumGate_Seal";
                        wall.transform.SetParent(pop.RootObject.transform, false);
                        wall.transform.localPosition = new Vector3(0f, 4.8f, 0f);
                        wall.transform.localScale = new Vector3(40f, 9.6f, 1.4f);
                        wall.GetComponent<MeshRenderer>().sharedMaterial = BiomeVisualPolishUtility.CreateTranslucentEnergyBarrierMaterial(
                            "MAT_Eclipse_ObsidianGateSeal",
                            new Color(0.32f, 0.14f, 0.56f, 0.28f),
                            new Color(1.00f, 0.78f, 0.30f) * 0.95f);
                        built.ObsidianGateBarrierWall = wall;
                        break;
                    }

                    case EclipsePerpetuoInteractKind.SuperChest:
                        if (!string.IsNullOrEmpty(spec.InteractRefId))
                            built.ChestRoots[spec.InteractRefId] = pop.RootObject;
                        break;

                    case EclipsePerpetuoInteractKind.PolarityCrystalAltar:
                        built.PolarityCrystalAltarRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "PolarityCrystalGlow", new Vector3(0f, 2.6f, 0f), new Color(1.00f, 0.86f, 0.58f), 4.2f, 30f);
                        EtherealAssetMistAuraController.Attach(pop.RootObject, EtherealMistTheme.CrystalDestiny, 1.28f, 1.0f);
                        break;

                    case EclipsePerpetuoInteractKind.TwinsCompanion:
                        built.SeleneNpcRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "TwinsHalo", new Vector3(0f, 2.0f, 0f), new Color(1.00f, 0.84f, 0.56f), 2.4f, 14f);
                        break;

                    case EclipsePerpetuoInteractKind.IrmaOrlaDilemma:
                        built.IrmaOrlaNpcRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "IrmaOrlaAura", new Vector3(0f, 2.0f, 0f), new Color(0.92f, 0.86f, 1.00f), 2.8f, 18f);
                        break;
                }
            }
        }

        private Renderer CreateIndicatorOrb(Transform parent, string name, Vector3 localPos, Color col)
        {
            var orb = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
            orb.name = name;
            DestroySafe(orb.GetComponent<Collider>());
            orb.transform.SetParent(parent, false);
            orb.transform.localPosition = localPos;
            orb.transform.localScale = Vector3.one * 0.96f;
            var mr = orb.GetComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(_loader.GetOrCreateEclipseMaterial(name, col, 0.15f, 0.9f, col * 2.2f));
            return mr;
        }

        private static void CreateEllipseDeck(Transform parent, string name, Vector3 center, float radiusX, float radiusZ, float height, Material deckMat, Material rimMat)
        {
            var cyl = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            cyl.name = name;
            cyl.transform.SetParent(parent, false);
            cyl.transform.position = center;
            cyl.transform.localScale = new Vector3(radiusX * 2f, height * 0.5f, radiusZ * 2f);
            cyl.GetComponent<MeshRenderer>().sharedMaterial = deckMat;
            cyl.GetComponent<MeshRenderer>().receiveShadows = true;

            var rim = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            rim.name = name + "_Rim";
            DestroySafe(rim.GetComponent<Collider>());
            rim.transform.SetParent(parent, false);
            rim.transform.position = center - new Vector3(0f, 0.05f, 0f);
            rim.transform.localScale = new Vector3(radiusX * 2.02f, height * 0.48f, radiusZ * 2.02f);
            rim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;
        }

        private static void CreateBridge(Transform parent, string name, Vector3 start, Vector3 end, float width, Material deckMat, Material railMat)
        {
            Vector3 delta = end - start;
            float len = delta.magnitude;
            if (len < 0.1f) return;
            float deckLen = len + 10.0f;
            Vector3 mid = (start + end) * 0.5f - new Vector3(0f, 0.5f, 0f);
            Quaternion rot = Quaternion.LookRotation(delta.normalized, Vector3.up);

            var deck = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            deck.name = name;
            deck.transform.SetParent(parent, false);
            deck.transform.SetPositionAndRotation(mid, rot);
            deck.transform.localScale = new Vector3(width, 1.0f, deckLen);
            deck.GetComponent<MeshRenderer>().sharedMaterial = deckMat;

            float safeW = Mathf.Max(1f, width);
            float safeL = Mathf.Max(1f, deckLen);
            float curbScaleX = Mathf.Min(0.0085f, 0.62f / safeW);
            float railScaleX = Mathf.Min(0.0055f, 0.40f / safeW);
            float postScaleX = Mathf.Min(0.0065f, 0.44f / safeW);
            float postScaleZ = 0.44f / safeL;
            int postCount = Mathf.Clamp(Mathf.RoundToInt(deckLen / 10f), 3, 12);

            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "L" : "R";

                var curb = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                curb.name = $"{name}_Curb{tag}";
                DestroySafe(curb.GetComponent<Collider>());
                curb.transform.SetParent(deck.transform, false);
                curb.transform.localPosition = new Vector3(side * (0.5f - curbScaleX * 0.5f - 0.002f), 0.67f, 0f);
                curb.transform.localScale = new Vector3(curbScaleX, 0.34f, 1.0f);
                curb.GetComponent<MeshRenderer>().sharedMaterial = deckMat;

                var rail = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                rail.name = $"{name}_Rail{tag}";
                DestroySafe(rail.GetComponent<Collider>());
                rail.transform.SetParent(deck.transform, false);
                rail.transform.localPosition = new Vector3(side * (0.5f - curbScaleX * 0.5f - 0.002f), 1.38f, 0f);
                rail.transform.localScale = new Vector3(railScaleX, 0.16f, 1.0f);
                rail.GetComponent<MeshRenderer>().sharedMaterial = railMat;

                for (int p = 0; p < postCount; p++)
                {
                    float tz = postCount == 1 ? 0f : Mathf.Lerp(-0.46f, 0.46f, (float)p / (postCount - 1));
                    var post = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                    post.name = $"{name}_Post{tag}_{p + 1:00}";
                    DestroySafe(post.GetComponent<Collider>());
                    post.transform.SetParent(deck.transform, false);
                    post.transform.localPosition = new Vector3(side * (0.5f - curbScaleX * 0.5f - 0.002f), 1.08f, tz);
                    post.transform.localScale = new Vector3(postScaleX, 0.66f, postScaleZ);
                    post.GetComponent<MeshRenderer>().sharedMaterial = railMat;
                }
            }
        }

        private static void CreateCausewayDeck(
            Transform parent,
            string name,
            Vector3 start,
            Vector3 end,
            float width,
            Material deckMat,
            Material leftTrimMat,
            Material rightTrimMat)
        {
            Vector3 delta = end - start;
            float len = delta.magnitude;
            if (len < 0.1f) return;

            const float thickness = 4.0f;
            Vector3 mid = (start + end) * 0.5f - new Vector3(0f, thickness * 0.5f, 0f);
            Quaternion rot = Quaternion.LookRotation(delta.normalized, Vector3.up);

            var deck = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            deck.name = name;
            deck.transform.SetParent(parent, false);
            deck.transform.SetPositionAndRotation(mid, rot);
            deck.transform.localScale = new Vector3(width, thickness, len);
            var deckMr = deck.GetComponent<MeshRenderer>();
            deckMr.sharedMaterial = deckMat;
            deckMr.receiveShadows = true;

            float safeW = Mathf.Max(2f, width);
            float curbScaleX = Mathf.Min(0.024f, 1.4f / safeW);
            for (int side = -1; side <= 1; side += 2)
            {
                var curb = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                curb.name = $"{name}_Trim{(side < 0 ? "L" : "R")}";
                DestroySafe(curb.GetComponent<Collider>());
                curb.transform.SetParent(deck.transform, false);
                curb.transform.localPosition = new Vector3(side * (0.5f - curbScaleX * 0.5f), 0.515f, 0f);
                curb.transform.localScale = new Vector3(curbScaleX, 0.045f, 1.0f);
                curb.GetComponent<MeshRenderer>().sharedMaterial = side < 0 ? leftTrimMat : rightTrimMat;
            }
        }

        private static void CreateSteppedStonePedestal(
            Transform parent,
            string name,
            float x,
            float z,
            float topY,
            float bottomY,
            float topRadius,
            Material bodyMat,
            Material trimMat)
        {
            if (parent == null || topY <= bottomY + 0.5f) return;

            var host = new GameObject(name);
            host.transform.SetParent(parent, false);
            host.transform.position = new Vector3(x, 0f, z);

            float totalH = topY - bottomY;
            float baseH = Mathf.Max(2.0f, totalH - 3.6f);
            float baseMidY = bottomY + baseH * 0.5f;

            var baseTier = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            baseTier.name = name + "_BaseTier";
            DestroySafe(baseTier.GetComponent<Collider>());
            baseTier.transform.SetParent(host.transform, false);
            baseTier.transform.position = new Vector3(x, baseMidY, z);
            baseTier.transform.localScale = new Vector3(topRadius * 2.90f, baseH * 0.5f, topRadius * 2.90f);
            baseTier.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            var midTier = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            midTier.name = name + "_MidTier";
            DestroySafe(midTier.GetComponent<Collider>());
            midTier.transform.SetParent(host.transform, false);
            midTier.transform.position = new Vector3(x, topY - 2.4f, z);
            midTier.transform.localScale = new Vector3(topRadius * 2.42f, 1.4f, topRadius * 2.42f);
            midTier.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            var crownTier = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            crownTier.name = name + "_Crown";
            DestroySafe(crownTier.GetComponent<Collider>());
            crownTier.transform.SetParent(host.transform, false);
            crownTier.transform.position = new Vector3(x, topY - 0.65f, z);
            crownTier.transform.localScale = new Vector3(topRadius * 2.0f, 0.65f, topRadius * 2.0f);
            crownTier.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            var collar = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            collar.name = name + "_TrimCollar";
            DestroySafe(collar.GetComponent<Collider>());
            collar.transform.SetParent(host.transform, false);
            collar.transform.position = new Vector3(x, topY - 0.20f, z);
            collar.transform.localScale = new Vector3(topRadius * 2.12f, 0.22f, topRadius * 2.12f);
            collar.GetComponent<MeshRenderer>().sharedMaterial = trimMat;
        }

        private static void AttachDressedLivingFlamesAndVfx(EclipsePerpetuoBuiltWorld built)
        {
            if (built?.WorldRoot == null) return;
            Transform dressedRoot = built.WorldRoot.transform.Find(EclipsePerpetuoRealisticDresser.DressedRootName);
            if (dressedRoot == null) return;

            Material warmFlameMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial(
                "MAT_Eclipse_BrazierFlameWarm", new Color(1.00f, 0.72f, 0.28f, 0.90f), additive: true);
            Material demonFlameMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial(
                "MAT_Eclipse_AltarFlameDemon", new Color(0.86f, 0.34f, 0.96f, 0.88f), additive: true);
            Material penumbraFlameMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial(
                "MAT_Eclipse_AltarFlamePenumbra", new Color(1.00f, 0.84f, 0.56f, 0.90f), additive: true);
            Material mistMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial(
                "MAT_Eclipse_WaterfallMist", new Color(0.76f, 0.86f, 1.00f, 0.42f), additive: false);
            Material lotusSparkMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial(
                "MAT_Eclipse_LotusStarlight", new Color(1.00f, 0.92f, 0.66f, 0.88f), additive: true);

            var vfxHostGo = new GameObject("EclipsePerpetuo_LivingFlameVfx");
            vfxHostGo.transform.SetParent(built.WorldRoot.transform, false);
            Transform vfxHost = vfxHostGo.transform;

            var boostedMats = new Dictionary<Material, Material>();
            int lotusVfxCount = 0;
            const int maxLotusVfx = 14;
            int flameIdx = 0;

            for (int g = 0; g < dressedRoot.childCount; g++)
            {
                Transform group = dressedRoot.GetChild(g);
                if (group == null) continue;

                for (int i = 0; i < group.childCount; i++)
                {
                    Transform prop = group.GetChild(i);
                    if (prop == null) continue;
                    string n = prop.name;

                    if (n == "DK_f8_sanctuary_stone_braziers")
                    {
                        if (!TryComputeRendererBounds(prop.gameObject, out Bounds b)) continue;
                        Vector3 flamePos = new Vector3(b.center.x, b.max.y - 0.32f, b.center.z);
                        BoostNamedFlameMaterials(prop.gameObject, new Color(1.00f, 0.62f, 0.18f) * 2.8f, boostedMats);
                        CreateFlameAndEmberEmitter(
                            vfxHost, $"Vfx_BrazierFlame_{flameIdx + 1:00}", flamePos,
                            new Color(1.00f, 0.82f, 0.32f, 0.95f),
                            new Color(1.00f, 0.38f, 0.08f, 0.85f),
                            warmFlameMat, rate: 16f, radius: 0.42f, minSize: 0.32f, maxSize: 0.68f, speed: 1.55f);
                        var l = AddPointLight(vfxHost, $"BrazierFlameLight_{flameIdx + 1:00}", flamePos + Vector3.up * 0.65f,
                            new Color(1.00f, 0.68f, 0.28f), 2.2f, 14f);
                        built.FlickerLights.Add((l, 2.2f, flameIdx * 1.13f, 5.2f + (flameIdx % 4) * 0.75f));
                        flameIdx++;
                    }
                    else if (n == "DK_f8_eclipse_ritual_altar")
                    {
                        if (!TryComputeRendererBounds(prop.gameObject, out Bounds b)) continue;
                        Vector3 flamePos = new Vector3(b.center.x, b.min.y + b.size.y * 0.72f, b.center.z);
                        BoostNamedFlameMaterials(prop.gameObject, new Color(1.00f, 0.72f, 0.26f) * 3.0f, boostedMats);
                        CreateFlameAndEmberEmitter(
                            vfxHost, $"Vfx_RitualAltarCandles_{flameIdx + 1:00}", flamePos,
                            new Color(1.00f, 0.88f, 0.44f, 0.95f),
                            new Color(1.00f, 0.50f, 0.14f, 0.84f),
                            warmFlameMat, rate: 18f, radius: 0.75f, minSize: 0.24f, maxSize: 0.54f, speed: 1.35f);
                        var l = AddPointLight(vfxHost, $"RitualAltarGlow_{flameIdx + 1:00}", flamePos + Vector3.up * 0.8f,
                            new Color(1.00f, 0.76f, 0.36f), 2.4f, 16f);
                        built.FlickerLights.Add((l, 2.4f, flameIdx * 1.37f, 4.4f + (flameIdx % 3) * 0.6f));
                        flameIdx++;
                    }
                    else if (n == "DK_f8_eclipse_demon_altar")
                    {
                        if (!TryComputeRendererBounds(prop.gameObject, out Bounds b)) continue;
                        Vector3 flamePos = new Vector3(b.center.x, b.min.y + b.size.y * 0.76f, b.center.z);
                        BoostNamedFlameMaterials(prop.gameObject, new Color(0.78f, 0.28f, 1.00f) * 2.6f, boostedMats);
                        CreateFlameAndEmberEmitter(
                            vfxHost, $"Vfx_DemonAltarFlames_{flameIdx + 1:00}", flamePos,
                            new Color(0.92f, 0.38f, 0.98f, 0.92f),
                            new Color(0.56f, 0.16f, 0.96f, 0.84f),
                            demonFlameMat, rate: 18f, radius: 0.70f, minSize: 0.26f, maxSize: 0.58f, speed: 1.55f);
                        var l = AddPointLight(vfxHost, $"DemonAltarGlow_{flameIdx + 1:00}", flamePos + Vector3.up * 0.8f,
                            new Color(0.78f, 0.32f, 1.00f), 2.4f, 16f);
                        built.FlickerLights.Add((l, 2.4f, flameIdx * 1.29f, 4.8f + (flameIdx % 3) * 0.7f));
                        flameIdx++;
                    }
                    else if (n == "DK_f8_penumbra_engine_altar")
                    {
                        if (!TryComputeRendererBounds(prop.gameObject, out Bounds b)) continue;
                        Vector3 flamePos = new Vector3(b.center.x, b.min.y + b.size.y * 0.78f, b.center.z);
                        BoostNamedFlameMaterials(prop.gameObject, new Color(1.00f, 0.78f, 0.52f) * 2.6f, boostedMats);
                        CreateFlameAndEmberEmitter(
                            vfxHost, $"Vfx_PenumbraAltarEmbers_{flameIdx + 1:00}", flamePos,
                            new Color(1.00f, 0.86f, 0.42f, 0.95f),
                            new Color(0.72f, 0.38f, 1.00f, 0.90f),
                            penumbraFlameMat, rate: 20f, radius: 0.85f, minSize: 0.24f, maxSize: 0.54f, speed: 1.6f);
                        var l = AddPointLight(vfxHost, $"PenumbraAltarGlow_{flameIdx + 1:00}", flamePos + Vector3.up * 0.85f,
                            new Color(0.96f, 0.74f, 0.86f), 2.5f, 16f);
                        built.FlickerLights.Add((l, 2.5f, flameIdx * 1.51f, 4.2f + (flameIdx % 3) * 0.5f));
                        flameIdx++;
                    }
                    else if (n == "DK_eg_nebula_waterfall_a")
                    {
                        if (!TryComputeRendererBounds(prop.gameObject, out Bounds b)) continue;
                        Vector3 mistPos = new Vector3(b.center.x, b.min.y + 1.8f, b.center.z);
                        CreateMistPlumeEmitter(vfxHost, "Vfx_WaterfallMist", mistPos, mistMat,
                            new Color(0.84f, 0.90f, 1.00f, 0.46f),
                            new Color(0.66f, 0.56f, 0.98f, 0.34f));
                    }
                    else if (n == "DK_eg_flower_starlight_lotus" && lotusVfxCount < maxLotusVfx)
                    {
                        if ((i % 4) != 0) continue;
                        if (!TryComputeRendererBounds(prop.gameObject, out Bounds b)) continue;
                        Vector3 sparkPos = new Vector3(b.center.x, b.max.y + 0.15f, b.center.z);
                        CreateFlameAndEmberEmitter(
                            vfxHost, $"Vfx_LotusStarlight_{lotusVfxCount + 1:00}", sparkPos,
                            new Color(1.00f, 0.94f, 0.68f, 0.92f),
                            new Color(0.76f, 0.56f, 1.00f, 0.86f),
                            lotusSparkMat, rate: 4.5f, radius: 0.65f, minSize: 0.14f, maxSize: 0.28f, speed: 0.65f);
                        lotusVfxCount++;
                    }
                }
            }
        }

        private static void BoostNamedFlameMaterials(GameObject go, Color emissionColor, Dictionary<Material, Material> cache)
        {
            if (go == null) return;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var ren = renderers[r];
                if (ren == null) continue;
                var mats = ren.sharedMaterials;
                bool dirty = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    if (src == null) continue;
                    string mn = src.name;
                    if (mn.IndexOf("candle_flame", StringComparison.OrdinalIgnoreCase) < 0
                        && mn.IndexOf("blazier", StringComparison.OrdinalIgnoreCase) < 0
                        && mn.IndexOf("brazier", StringComparison.OrdinalIgnoreCase) < 0
                        && mn.IndexOf("flame", StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    if (!cache.TryGetValue(src, out Material inst) || inst == null)
                    {
                        inst = new Material(src)
                        {
                            name = src.name + "_EclipseLit",
                            hideFlags = HideFlags.DontSave
                        };
                        if (inst.HasProperty("_EmissionColor"))
                        {
                            inst.EnableKeyword("_EMISSION");
                            inst.SetColor("_EmissionColor", emissionColor);
                        }
                        cache[src] = inst;
                    }
                    mats[m] = inst;
                    dirty = true;
                }
                if (dirty) ren.sharedMaterials = mats;
            }
        }

        private static void CreateBoxParticleEmitter(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 boxScale,
            Color colorA,
            Color colorB,
            float rate,
            int maxParticles,
            float minSize,
            float maxSize,
            float minLife,
            float maxLife,
            float minSpeed,
            float maxSpeed,
            float gravity,
            bool additive)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.maxParticles = maxParticles;
            main.gravityModifier = new ParticleSystem.MinMaxCurve(gravity);
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxScale;

            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (ren != null)
            {
                var m = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_" + name, colorA, additive);
                if (m != null) ren.sharedMaterial = m;
            }
        }

        private static void CreateFlameAndEmberEmitter(
            Transform parent,
            string name,
            Vector3 worldPos,
            Color colorA,
            Color colorB,
            Material mat,
            float rate,
            float radius,
            float minSize,
            float maxSize,
            float speed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.65f, speed * 1.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.maxParticles = Mathf.Max(16, Mathf.CeilToInt(rate * 1.6f));
            main.gravityModifier = new ParticleSystem.MinMaxCurve(-0.18f);
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = radius;

            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (ren != null && mat != null)
                ren.sharedMaterial = mat;
        }

        private static void CreateMistPlumeEmitter(
            Transform parent,
            string name,
            Vector3 worldPos,
            Material mat,
            Color colorA,
            Color colorB)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 2.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.4f, 4.6f);
            main.maxParticles = 42;
            main.gravityModifier = new ParticleSystem.MinMaxCurve(0.02f);
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            var emission = ps.emission;
            emission.rateOverTime = 12f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 2.6f;

            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (ren != null && mat != null)
                ren.sharedMaterial = mat;
        }

        private static bool TryComputeRendererBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            if (go == null) return false;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            bool has = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled) continue;
                if (!has) { bounds = r.bounds; has = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return has;
        }

        private static void CreateGlowSlab(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            go.name = name;
            DestroySafe(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void CreateDisc(Transform parent, string name, Vector3 pos, float radius, Material mat)
        {
            var go = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            go.name = name;
            DestroySafe(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(radius * 2f, 0.05f, radius * 2f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void CreateSkyOrb(Transform parent, string name, Vector3 pos, float diameter, Material mat)
        {
            var go = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
            go.name = name;
            DestroySafe(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * diameter;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static Light AddPointLight(Transform parent, string name, Vector3 pos, Color col, float intensity, float range)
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
            return l;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
