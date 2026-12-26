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
    }

    /// <summary>
    /// Construtor 3D AAA da <b>8a Fase — Capitulo VIII: Santuario do Eclipse Perpetuo (1000m x 1000m)</b>.
    /// Topologia: <see cref="OpenWorldTopologyKind.YinYangEclipseHemispheres"/> com terreno chunked 4x4,
    /// Acropole Solar a Oeste, Catacumbas de Obsidiana a Leste, Crista da Penumbra em S, santuarios e folhagem 1000m.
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
                new Bounds(Vector3.zero, new Vector3(EclipsePerpetuoWorldData.HalfExtentMeters * 2f, 80f, EclipsePerpetuoWorldData.HalfExtentMeters * 2f)),
                (x, z) => EclipsePerpetuoTerrainSculptRules.SampleTerrainSculptedY(x, z),
                isExcluded: (x, z) =>
                {
                    EclipsePerpetuoWorldData.SampleWalkableFloorY(x, z, out bool walkable);
                    return walkable || EclipsePerpetuoWorldData.IsEclipseAbyssOrChasm(x, z);
                },
                localDensityBoost: (x, z) =>
                {
                    float ridgeX = EclipsePerpetuoWorldData.SamplePenumbraRidgeCenterX(z);
                    float distRidge = Mathf.Abs(x - ridgeX);
                    return distRidge < 160f ? 0.90f : 0.58f;
                },
                maxTotalInstances: 22000);

            var slotsHost = new GameObject("EclipsePerpetuo_DropInAssets_3D");
            slotsHost.transform.SetParent(root.transform, false);
            result.AssetReport = _loader.PopulateSlots(slotsHost.transform, EclipsePerpetuoWorldData.GetWorldAssetSlots(), addColliders: true);

            WireInteractablesAndLandmarks(result);
            EclipsePerpetuoRealisticDresser.EnsureDressed(result);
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
                SplatResolution = 512,
                WorldSizeMeters = EclipsePerpetuoWorldData.HalfExtentMeters * 2f
            };

            return PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                parent: root,
                namePrefix: "EclipsePerpetuo",
                sizeMeters: EclipsePerpetuoWorldData.HalfExtentMeters * 2f,
                sampleVisualY: EclipsePerpetuoTerrainSculptRules.SampleTerrainSculptedY,
                sampleSoil: EclipsePerpetuoTerrainSculptRules.ComputeSoilWeights,
                cfg: terrainCfg,
                chunksPerSide: 6,
                quadsPerChunk: 48,
                addMeshColliders: false,
                originOffsetX: 0f,
                originOffsetZ: 0f);
        }

        private void ConfigureAtmosphereAndLighting(Transform root, EclipsePerpetuoBuiltWorld built)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.14f, 0.10f, 0.18f, 1f);
            RenderSettings.fogDensity = 0.0011f;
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
            umbralFillGo.transform.rotation = Quaternion.Euler(-18f, 128f, 0f);
            var fill = umbralFillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.56f, 0.36f, 0.96f, 1f);
            fill.intensity = 0.62f;
            fill.shadows = LightShadows.None;
            built.UmbralFillDirectionalLight = fill;

            AddPointLight(root, "Light_00_SouthGate", new Vector3(0f, 16f, -390f), new Color(0.98f, 0.84f, 0.64f), 3.4f, 110f);
            AddPointLight(root, "Light_01_SolarCourtyard", new Vector3(-240f, 18f, -260f), new Color(1.00f, 0.84f, 0.38f), 3.8f, 128f);
            AddPointLight(root, "Light_02_SolarColonnades", new Vector3(-335f, 20f, 10f), new Color(1.00f, 0.80f, 0.28f), 4.0f, 140f);
            AddPointLight(root, "Light_03_OrlaGardens", new Vector3(-225f, 18f, 250f), new Color(1.00f, 0.88f, 0.56f), 3.6f, 125f);
            AddPointLight(root, "Light_04_PenumbraRidge", new Vector3(0f, 20f, 10f), new Color(0.96f, 0.82f, 0.72f), 3.4f, 128f);
            AddPointLight(root, "Light_05_NightGroves", new Vector3(240f, 18f, -250f), new Color(0.54f, 0.36f, 0.96f), 3.6f, 128f);
            AddPointLight(root, "Light_06_ObsidianCatacombs", new Vector3(335f, 20f, 25f), new Color(0.60f, 0.26f, 1.00f), 4.2f, 140f);
            AddPointLight(root, "Light_07_RingCathedral", new Vector3(EclipsePerpetuoWorldData.ArenaCenterX, 26f, EclipsePerpetuoWorldData.ArenaCenterZ), new Color(0.94f, 0.68f, 0.94f), 4.4f, 140f);

            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "EclipsePerpetuo_BiomePostVolume", BiomePostPreset.AureaNexo);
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

            // Grande Sol Eclipsado no horizonte Norte + Sol Dourado Oeste / Lua Umbral Leste
            CreateSkyOrb(skyHost.transform, "EclipseSunCorona", new Vector3(0f, 238f, 680f), 112f, coronaMat);
            CreateSkyOrb(skyHost.transform, "EclipseUmbralMoon", new Vector3(0f, 238f, 658f), 94f, darkDiscMat);

            for (int i = 0; i < 20; i++)
            {
                float ang = (i / 20f) * Mathf.PI * 2f;
                float rad = 165f + (i % 3) * 95f;
                float h = 28f + (i % 4) * 14f;
                Vector3 bp = new Vector3(Mathf.Cos(ang) * rad, h, Mathf.Sin(ang) * rad);

                var monolith = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                monolith.name = $"OrbitingPolarityMonolith_{i + 1:00}";
                DestroySafe(monolith.GetComponent<Collider>());
                monolith.transform.SetParent(skyHost.transform, false);
                monolith.transform.position = bp;
                monolith.transform.localScale = new Vector3(2.4f, 8.6f + (i % 3) * 2.6f, 2.4f);
                monolith.GetComponent<MeshRenderer>().sharedMaterial = (Mathf.Cos(ang) < 0f) ? coronaMat : darkDiscMat;
                monolith.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

                built.OrbitingShards.Add((monolith.transform, bp, i * 0.68f, 2.0f + (i % 3) * 0.9f, 10f + (i % 3) * 4.5f));
            }
        }

        private static void BuildTwilightMotesParticles(Transform root)
        {
            var go = new GameObject("Vfx_EclipsePerpetuo_TwilightMotes");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0f, 8f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 9.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.58f);
            main.maxParticles = 380;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.86f, 0.42f, 0.90f),
                new Color(0.66f, 0.34f, 1.00f, 0.86f));
            var emission = ps.emission;
            emission.rateOverTime = 44f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(920f, 36f, 920f);

            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (ren != null)
            {
                var m = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_Eclipse_TwilightMotes", new Color(0.95f, 0.84f, 0.68f, 0.82f), additive: true);
                if (m != null) ren.sharedMaterial = m;
            }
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
            Vector3 mid = (start + end) * 0.5f - new Vector3(0f, 0.5f, 0f);
            Quaternion rot = Quaternion.LookRotation(delta.normalized, Vector3.up);

            var deck = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            deck.name = name;
            deck.transform.SetParent(parent, false);
            deck.transform.SetPositionAndRotation(mid, rot);
            deck.transform.localScale = new Vector3(width, 1.0f, len + 10.0f);
            deck.GetComponent<MeshRenderer>().sharedMaterial = deckMat;

            for (int side = -1; side <= 1; side += 2)
            {
                var rail = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                rail.name = $"{name}_Rail{(side < 0 ? "L" : "R")}";
                DestroySafe(rail.GetComponent<Collider>());
                rail.transform.SetParent(deck.transform, false);
                rail.transform.localPosition = new Vector3(side * 0.48f, 0.95f, 0f);
                rail.transform.localScale = new Vector3(0.030f, 1.15f, 1.0f);
                rail.GetComponent<MeshRenderer>().sharedMaterial = railMat;
            }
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
