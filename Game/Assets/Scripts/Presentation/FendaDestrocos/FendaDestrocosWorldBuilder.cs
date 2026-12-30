using System;
using System.Collections.Generic;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.Environment;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.FendaDestrocos
{
    public sealed class FendaDestrocosInteractableStation : MonoBehaviour, IWorldInteractable
    {
        public string SlotId = "";
        public FendaDestrocosInteractKind InteractKind;
        public string InteractRefId = "";
        public float SearchRadiusMeters = 4.8f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    public sealed class FendaDestrocosBuiltWorld
    {
        public GameObject WorldRoot;
        public GameObject LoreShrinesRoot;
        public FendaDestrocosAssetLoadReport AssetReport;
        public EndlessHorizonVistaController HorizonVista;
        public OpenWorldTerrainBuildResult TerrainResult;
        public ProceduralFoliageCarpetController FoliageCarpet;
        public Light KeyDirectionalLight;
        public readonly List<FendaDestrocosInteractableStation> Interactables = new List<FendaDestrocosInteractableStation>();
        public readonly Dictionary<FendaDestrocosInteractKind, Renderer> RealityBeaconIndicators = new Dictionary<FendaDestrocosInteractKind, Renderer>();
        public readonly Dictionary<string, GameObject> ChestRoots = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, CheckpointMonolithVisual> Checkpoints = new Dictionary<string, CheckpointMonolithVisual>(StringComparer.OrdinalIgnoreCase);
        public GameObject CruiserAirlockRoot;
        public GameObject CruiserAirlockShieldWall;
        public GameObject EclipseMapConsoleRoot;
        public GameObject KieranNpcRoot;
        public GameObject VexNpcRoot;
        public Renderer PlaneShifterRingRenderer;
        public readonly List<(Transform Body, Vector3 BasePos, float Phase, float BobAmp, float RotSpeed)> FloatingDebris =
            new List<(Transform, Vector3, float, float, float)>();
        public readonly List<Material> PulsingRiftMaterials = new List<Material>();
        public readonly List<(Material Mat, int ColorPropId, Color BaseColor)> PulsingRiftColors =
            new List<(Material, int, Color)>();
    }

    /// <summary>
    /// Construtor 3D AAA da <b>7a Fase — Capitulo VII: Fenda dos Destrocos (2000m x 2000m)</b>.
    /// Topologia: <see cref="OpenWorldTopologyKind.CurvedZeroGDerelictGraveyard"/> com terreno esculpido
    /// 10x10 (48x48 quads/chunk, SplatResolution 1024, 6 camadas PBR + fissuras ciano-eletricas), dressing DriveKit idempotente,
    /// 7 habitats em curva S, Anel Externo da Frota Abandonada (R=700..850m) + 4 passarelas cardeais ate +/-980m,
    /// santuarios de lore e dispersao de detritos metalicos/cinza.
    /// </summary>
    public sealed class FendaDestrocosWorldBuilder
    {
        private readonly FendaDestrocosAssetSlotLoader _loader = new FendaDestrocosAssetSlotLoader();

        public FendaDestrocosBuiltWorld Build(Transform hostParent)
        {
            var result = new FendaDestrocosBuiltWorld();
            var root = new GameObject("FendaDestrocos_World3D_AAA");
            if (hostParent != null) root.transform.SetParent(hostParent, false);
            result.WorldRoot = root;

            var shrinesRoot = new GameObject("FendaDestrocos_LoreShrines");
            shrinesRoot.transform.SetParent(root.transform, false);
            result.LoreShrinesRoot = shrinesRoot;

            result.KeyDirectionalLight = ConfigureAtmosphereAndLighting(root.transform);
            result.HorizonVista = EndlessHorizonVistaController.Attach(
                root.transform,
                EndlessHorizonBiome.Phase7_FendaDestrocosRiftHorizon,
                Vector3.zero,
                applySkybox: true,
                addSkyFillLight: true);

            result.TerrainResult = BuildRiftGraveyardChunkedTerrain(root.transform);

            BuildHullDecksAndCatwalks(root.transform);
            BuildRiftChasmsAndAnomalyDiscs(root.transform, result);
            BuildRiftHorizonRingsAndDriftingShards(root.transform, result);
            BuildLocalHabitatRiftVfx(root.transform);
            BuildVacuumDebrisScatter(root.transform);

            var slotsHost = new GameObject("FendaDestrocos_DropInAssets_3D");
            slotsHost.transform.SetParent(root.transform, false);
            result.AssetReport = _loader.PopulateSlots(slotsHost.transform, FendaDestrocosWorldData.GetWorldAssetSlots(), addColliders: true);

            WireInteractablesAndLandmarks(result);
            FendaDestrocosRealisticDresser.EnsureDressed(result);
            return result;
        }

        private static OpenWorldTerrainBuildResult BuildRiftGraveyardChunkedTerrain(Transform root)
        {
            var terrainCfg = new BiomeTerrainMaterialConfig
            {
                MaterialName = "Mat_FendaDestrocos_RiftGraveyard_AAA",
                LayerAlbedoPaths = new[]
                {
                    "Textures/PBR/mat_slate_armor",
                    "Textures/PBR/mat_basalt_ore",
                    "Textures/PBR/ground_asphalt",
                    "Textures/PBR/ground_rock",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock",
                    "Textures/PBR/ground_mud"
                },
                LayerNormalPaths = new[]
                {
                    "Textures/PBR/mat_slate_armor_normal",
                    "Textures/PBR/mat_basalt_ore_normal",
                    "Textures/PBR/ground_asphalt_normal",
                    "Textures/PBR/ground_rock_normal",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock_normal",
                    "Textures/PBR/ground_mud_normal"
                },
                LayerTints = new[]
                {
                    new Color(0.50f, 0.58f, 0.74f, 1f),
                    new Color(0.46f, 0.48f, 0.62f, 1f),
                    new Color(0.52f, 0.56f, 0.66f, 1f),
                    new Color(0.48f, 0.50f, 0.60f, 1f),
                    new Color(0.58f, 0.82f, 0.98f, 1f),
                    new Color(0.48f, 0.42f, 0.52f, 1f)
                },
                LayerScales = new[] { 10.0f, 11.0f, 9.0f, 12.0f, 10.0f, 9.5f },
                LayerSmoothness = new[] { 0.52f, 0.32f, 0.40f, 0.26f, 0.66f, 0.20f },
                EmissiveColor = new Color(0.16f, 0.88f, 1.00f, 1f),
                EmissiveIntensity = 1.65f,
                EmissivePulseSpeed = 1.85f,
                WetSmoothness = 0.74f,
                WetDarken = 0.32f,
                MacroStrength = 0.34f,
                MacroNoiseScale = 0.017f,
                HeightBlendContrast = 1.78f,
                TriplanarStartSlope = 0.26f,
                TriplanarSharpness = 4.8f,
                NormalStrength = 1.25f,
                SplatResolution = 1024,
                WorldSizeMeters = FendaDestrocosWorldData.HalfExtentMeters * 2f
            };

            return PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                root,
                "FendaDestrocos_RiftGraveyard",
                FendaDestrocosWorldData.HalfExtentMeters * 2f,
                FendaDestrocosTerrainSculptRules.SampleTerrainSculptedY,
                FendaDestrocosTerrainSculptRules.ComputeSoilWeights,
                terrainCfg,
                chunksPerSide: 10,
                quadsPerChunk: 48,
                addMeshColliders: false);
        }

        private Light ConfigureAtmosphereAndLighting(Transform root)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.05f, 0.08f, 0.15f, 1f);
            RenderSettings.fogDensity = 0.00085f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.16f, 0.26f, 0.44f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.11f, 0.17f, 0.28f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.04f, 0.06f, 0.10f, 1f);

            var starLightGo = new GameObject("FendaDestrocos_RiftKeyLight");
            starLightGo.transform.SetParent(root, false);
            starLightGo.transform.rotation = Quaternion.Euler(42f, -38f, 0f);
            var key = starLightGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(0.76f, 0.90f, 1.00f, 1f);
            key.intensity = 1.62f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.86f;

            var bounceGo = new GameObject("FendaDestrocos_VoidBounceLight");
            bounceGo.transform.SetParent(root, false);
            bounceGo.transform.rotation = Quaternion.Euler(-22f, 145f, 0f);
            var bounce = bounceGo.AddComponent<Light>();
            bounce.type = LightType.Directional;
            bounce.color = new Color(0.56f, 0.30f, 0.88f, 1f);
            bounce.intensity = 0.36f;
            bounce.shadows = LightShadows.None;

            // Tight 28-48m crimson/amber/cyan/violet chiaroscuro pools (replacing 110-135m washed sky lamps)
            AddPointLight(root, "Light_01_TugDocks", new Vector3(-380f, 8.5f, -360f), new Color(0.24f, 0.88f, 1.00f), 4.6f, 38f);
            AddPointLight(root, "Light_02_FrigateGraveyard", new Vector3(-60f, 9.5f, -340f), new Color(0.38f, 0.78f, 1.00f), 4.2f, 42f);
            AddPointLight(root, "Light_03_CargoField", new Vector3(310f, 10.0f, -240f), new Color(1.00f, 0.72f, 0.32f), 4.4f, 40f);
            AddPointLight(root, "Light_04_BattleshipSpine", new Vector3(0f, 10.5f, 0f), new Color(0.22f, 0.86f, 1.00f), 4.6f, 44f);
            AddPointLight(root, "Light_05_VexCatwalk", new Vector3(-335f, 10.0f, 30f), new Color(1.00f, 0.58f, 0.22f), 5.0f, 36f);
            AddPointLight(root, "Light_06_RealityAnchors", new Vector3(-110f, 11.0f, 290f), new Color(0.68f, 0.36f, 1.00f), 5.2f, 46f);
            AddPointLight(root, "Light_07_CruiserBridge", new Vector3(FendaDestrocosWorldData.ArenaCenterX, 13.5f, FendaDestrocosWorldData.ArenaCenterZ), new Color(1.00f, 0.24f, 0.36f), 6.2f, 48f);
            AddPointLight(root, "Light_08_AirlockEmergency", new Vector3(FendaDestrocosWorldData.AirlockGateX, 10.5f, FendaDestrocosWorldData.AirlockGateZ), new Color(1.00f, 0.28f, 0.34f), 4.8f, 28f);
            // Outer Derelict Fleet Ring cardinal causeway junction beacons
            float ringMid = (FendaDestrocosWorldData.OuterFleetRingInnerRadius + FendaDestrocosWorldData.OuterFleetRingOuterRadius) * 0.5f;
            float ringLightY = FendaDestrocosWorldData.OuterFleetRingY + 11.0f;
            AddPointLight(root, "Light_09_OuterRing_N", new Vector3(FendaDestrocosWorldData.NorthCausewayX, ringLightY, ringMid), new Color(0.66f, 0.38f, 1.00f), 4.6f, 42f);
            AddPointLight(root, "Light_10_OuterRing_S", new Vector3(FendaDestrocosWorldData.SouthCausewayX, ringLightY, -ringMid), new Color(0.28f, 0.84f, 1.00f), 4.4f, 42f);
            AddPointLight(root, "Light_11_OuterRing_W", new Vector3(-ringMid, ringLightY, FendaDestrocosWorldData.WestCausewayZ), new Color(1.00f, 0.62f, 0.26f), 4.6f, 42f);
            AddPointLight(root, "Light_12_OuterRing_E", new Vector3(ringMid, ringLightY, FendaDestrocosWorldData.EastCausewayZ), new Color(0.32f, 0.86f, 1.00f), 4.4f, 42f);

            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "FendaDestrocos_BiomePostVolume", BiomePostPreset.FendaDestrocos);
            return key;
        }

        private void BuildHullDecksAndCatwalks(Transform root)
        {
            var decks = new GameObject("FendaDestrocos_HullDecksAndCatwalks");
            decks.transform.SetParent(root, false);

            var hullMat = _loader.GetOrCreateRiftMaterial(
                "TitaniumHullDeck", new Color(0.20f, 0.24f, 0.32f, 1f), 0.62f, 0.44f, null,
                "Textures/PBR/mat_titanium_hull");
            var railMat = _loader.GetOrCreateRiftMaterial(
                "GunmetalRail", new Color(0.14f, 0.16f, 0.22f, 1f), 0.72f, 0.42f, null,
                "Textures/PBR/mat_gunmetal_steel");
            var skirtMat = _loader.GetOrCreateRiftMaterial(
                "DarkSteelSkirt", new Color(0.08f, 0.10f, 0.14f, 1f), 0.78f, 0.30f, null,
                "Textures/PBR/mat_gunmetal_steel");
            var cyanTrimMat = _loader.GetOrCreateRiftMaterial(
                "RiftCyanTrim", new Color(0.22f, 0.88f, 1.00f, 1f), 0.25f, 0.88f,
                new Color(0.18f, 0.86f, 1.00f) * 1.45f);
            var echoDeckMat = _loader.GetOrCreateRiftMaterial(
                "EchoPlaneDeck", new Color(0.20f, 0.18f, 0.36f, 1f), 0.48f, 0.65f,
                new Color(0.32f, 0.18f, 0.64f) * 0.40f,
                "Textures/PBR/ground_pbr_05_collector_grav_road");
            var rustDeckMat = _loader.GetOrCreateRiftMaterial(
                "CargoAlloyDeck", new Color(0.26f, 0.25f, 0.30f, 1f), 0.56f, 0.38f, null,
                "Textures/PBR/mat_gunmetal_steel");

            // 1. Docas dos Rebocadores Civis (SO)
            CreateEllipseDeck(decks.transform, "Deck_01_TugDocks", new Vector3(-380f, -0.55f, -360f), 96f, 84f, 1.1f, hullMat, cyanTrimMat, skirtMat);
            CreateCylinderDeck(decks.transform, "Deck_01_ExtractPad", new Vector3(FendaDestrocosWorldData.ExtractionX, -0.55f, FendaDestrocosWorldData.ExtractionZ), 26f, 1.1f, hullMat, cyanTrimMat, skirtMat);
            CreateCatwalk(decks.transform, "Bridge_SW_to_S", new Vector3(-312f, 0.0f, -352f), new Vector3(-155f, 1.0f, -342f), 42f, hullMat, railMat, skirtMat);

            // 2. Cemiterio de Fragatas (Sul)
            CreateEllipseDeck(decks.transform, "Deck_02_FrigateGraveyard", new Vector3(-60f, 0.45f, -340f), 138f, 84f, 1.1f, rustDeckMat, cyanTrimMat, skirtMat);
            CreateCatwalk(decks.transform, "Bridge_S_to_SE", new Vector3(45f, 1.0f, -328f), new Vector3(240f, 2.0f, -262f), 46f, hullMat, railMat, skirtMat);
            CreateCatwalk(decks.transform, "Bridge_S_to_SpineShortcut", new Vector3(-46f, 1.0f, -278f), new Vector3(-18f, 3.0f, -72f), 34f, hullMat, railMat, skirtMat);

            // 3. Campo de Conteineres a Deriva (SE)
            CreateEllipseDeck(decks.transform, "Deck_03_CargoField", new Vector3(310f, 1.45f, -240f), 118f, 108f, 1.1f, rustDeckMat, cyanTrimMat, skirtMat);
            CreateCatwalk(decks.transform, "Bridge_SE_to_Spine", new Vector3(252f, 2.0f, -172f), new Vector3(68f, 3.0f, -46f), 48f, hullMat, railMat, skirtMat);

            // 4. Espinha Dorsal do Encouracado Partido (Centro)
            CreateEllipseDeck(decks.transform, "Deck_04_BattleshipSpine", new Vector3(0f, 2.45f, 0f), 118f, 108f, 1.1f, hullMat, cyanTrimMat, skirtMat);
            CreateCatwalk(decks.transform, "Bridge_Spine_to_Vex", new Vector3(-92f, 3.0f, 6f), new Vector3(-256f, 4.0f, 24f), 44f, hullMat, railMat, skirtMat);
            CreateCatwalk(decks.transform, "Bridge_Spine_to_Belt", new Vector3(-34f, 3.0f, 80f), new Vector3(-88f, 4.8f, 212f), 42f, echoDeckMat, railMat, skirtMat);
            CreateCatwalk(decks.transform, "Bridge_Spine_to_Cruiser", new Vector3(66f, 3.0f, 60f), new Vector3(182f, 5.6f, 256f), 38f, hullMat, railMat, skirtMat);

            // 5. Passarela do Abismo da Piloto Vex (Oeste)
            CreateEllipseDeck(decks.transform, "Deck_05_VexCatwalk", new Vector3(-335f, 3.45f, 30f), 112f, 106f, 1.1f, rustDeckMat, cyanTrimMat, skirtMat);
            CreateCatwalk(decks.transform, "Bridge_Vex_to_Belt", new Vector3(-300f, 4.0f, 110f), new Vector3(-182f, 4.8f, 236f), 42f, echoDeckMat, railMat, skirtMat);

            // 6. Cinturao das 3 Ancoras de Realidade (NO/N)
            CreateEllipseDeck(decks.transform, "Deck_06_RealityAnchors", new Vector3(-110f, 4.25f, 290f), 140f, 102f, 1.1f, echoDeckMat, cyanTrimMat, skirtMat);
            CreateCatwalk(decks.transform, "Bridge_Belt_to_Airlock", new Vector3(4f, 4.8f, 294f), new Vector3(184f, 5.6f, 290f), 46f, echoDeckMat, railMat, skirtMat);

            // 7. Antecamara da Eclusa & Ponte de Comando do Cruzador Negro (NE)
            CreateCylinderDeck(decks.transform, "Deck_07_AirlockAntechamber", new Vector3(210f, 5.05f, 290f), 56f, 1.1f, hullMat, cyanTrimMat, skirtMat);
            CreateCatwalk(decks.transform, "Bridge_Airlock_to_Arena", new Vector3(246f, 5.6f, 304f), new Vector3(296f, 6.0f, 324f), 40f, hullMat, railMat, skirtMat);
            CreateCylinderDeck(decks.transform, "Deck_07_DarkCruiserArena", new Vector3(FendaDestrocosWorldData.ArenaCenterX, 5.45f, FendaDestrocosWorldData.ArenaCenterZ), FendaDestrocosWorldData.ArenaRadius, 1.1f, hullMat, cyanTrimMat, skirtMat);

            // 8. Anel Externo da Frota Abandonada (R = 700..850m, Y = 1.0m) + 4 passarelas/estruturas cardeais (N/S/L/O) ate +/-980m
            CreateRingDeck(
                decks.transform,
                "Deck_08_OuterDerelictFleetRing",
                FendaDestrocosWorldData.OuterFleetRingInnerRadius,
                FendaDestrocosWorldData.OuterFleetRingOuterRadius,
                FendaDestrocosWorldData.OuterFleetRingY,
                thickness: 1.4f,
                segments: 72,
                rustDeckMat,
                cyanTrimMat,
                skirtMat);

            float cw = FendaDestrocosWorldData.OuterCausewayHalfWidth * 2f;
            float ry = FendaDestrocosWorldData.OuterFleetRingY;
            float spurEnd = FendaDestrocosWorldData.OuterCausewayEndAbs - FendaDestrocosWorldData.OuterCausewayHalfWidth;
            CreateCatwalk(decks.transform, "Causeway_N_Inner", new Vector3(FendaDestrocosWorldData.NorthCausewayX, 4.8f, 380f), new Vector3(FendaDestrocosWorldData.NorthCausewayX, ry, 706f), cw, echoDeckMat, railMat, skirtMat);
            CreateCatwalk(decks.transform, "Causeway_N_Outer", new Vector3(FendaDestrocosWorldData.NorthCausewayX, ry, 832f), new Vector3(FendaDestrocosWorldData.NorthCausewayX, ry, spurEnd), cw, hullMat, railMat, skirtMat);
            CreateCatwalk(decks.transform, "Causeway_S_Inner", new Vector3(FendaDestrocosWorldData.SouthCausewayX, 1.0f, -408f), new Vector3(FendaDestrocosWorldData.SouthCausewayX, ry, -706f), cw, rustDeckMat, railMat, skirtMat);
            CreateCatwalk(decks.transform, "Causeway_S_Outer", new Vector3(FendaDestrocosWorldData.SouthCausewayX, ry, -832f), new Vector3(FendaDestrocosWorldData.SouthCausewayX, ry, -spurEnd), cw, hullMat, railMat, skirtMat);
            CreateCatwalk(decks.transform, "Causeway_W_Inner", new Vector3(-435f, 4.0f, FendaDestrocosWorldData.WestCausewayZ), new Vector3(-706f, ry, FendaDestrocosWorldData.WestCausewayZ), cw, rustDeckMat, railMat, skirtMat);
            CreateCatwalk(decks.transform, "Causeway_W_Outer", new Vector3(-832f, ry, FendaDestrocosWorldData.WestCausewayZ), new Vector3(-spurEnd, ry, FendaDestrocosWorldData.WestCausewayZ), cw, hullMat, railMat, skirtMat);
            CreateCatwalk(decks.transform, "Causeway_E_Inner", new Vector3(108f, 3.0f, FendaDestrocosWorldData.EastCausewayZ), new Vector3(706f, ry, FendaDestrocosWorldData.EastCausewayZ), cw, hullMat, railMat, skirtMat);
            CreateCatwalk(decks.transform, "Causeway_E_Outer", new Vector3(832f, ry, FendaDestrocosWorldData.EastCausewayZ), new Vector3(spurEnd, ry, FendaDestrocosWorldData.EastCausewayZ), cw, hullMat, railMat, skirtMat);
        }

        private void BuildRiftChasmsAndAnomalyDiscs(Transform root, FendaDestrocosBuiltWorld built)
        {
            var host = new GameObject("FendaDestrocos_RiftAnomalies");
            host.transform.SetParent(root, false);

            Material chasmMat = CreateScrollingRiftMaterial(
                "DimensionalChasm",
                new Color(0.14f, 0.46f, 0.96f, 0.88f),
                new Color(0.24f, 0.92f, 1.00f, 1f) * 1.9f,
                out int chasmPropId,
                out Color chasmBaseCol);
            built.PulsingRiftMaterials.Add(chasmMat);
            built.PulsingRiftColors.Add((chasmMat, chasmPropId, chasmBaseCol));

            Material anomalyMat = CreateScrollingRiftMaterial(
                "VacuumAnomalyDisc",
                new Color(0.62f, 0.22f, 0.96f, 0.82f),
                new Color(0.76f, 0.28f, 1.00f, 1f) * 2.1f,
                out int anomPropId,
                out Color anomBaseCol);
            built.PulsingRiftMaterials.Add(anomalyMat);
            built.PulsingRiftColors.Add((anomalyMat, anomPropId, anomBaseCol));

            CreateGlowSlab(host.transform, "RiftChasm_South", new Vector3(-140f, -11.5f, -215f), new Vector3(560f, 0.5f, 58f), chasmMat);
            CreateGlowSlab(host.transform, "RiftChasm_North", new Vector3(-65f, -11.5f, 150f), new Vector3(310f, 0.5f, 56f), chasmMat);

            // Circular annulus strictly inside chasm moat (Arena R=58m, Airlock inner edge at R=83.28m)
            CreateRiftMoatRing(
                host.transform,
                "RiftMoat_Cruiser",
                new Vector3(FendaDestrocosWorldData.ArenaCenterX, -10.4f, FendaDestrocosWorldData.ArenaCenterZ),
                innerRadius: FendaDestrocosWorldData.ArenaRadius + 1.5f,
                outerRadius: 80.5f,
                segments: 64,
                chasmMat);

            CreateDisc(host.transform, "Anomaly_Frigate_W", new Vector3(-96f, 1.06f, -330f), 8.2f, anomalyMat);
            CreateDisc(host.transform, "Anomaly_Cargo_SE", new Vector3(286f, 2.06f, -198f), 8.5f, anomalyMat);
            CreateDisc(host.transform, "Anomaly_Spine_W", new Vector3(-44f, 3.06f, -34f), 7.8f, anomalyMat);
            CreateDisc(host.transform, "Anomaly_Spine_E", new Vector3(46f, 3.06f, 36f), 7.8f, anomalyMat);
            CreateDisc(host.transform, "Anomaly_Vex_N", new Vector3(-304f, 4.06f, 52f), 7.6f, anomalyMat);
        }

        private void BuildRiftHorizonRingsAndDriftingShards(Transform root, FendaDestrocosBuiltWorld built)
        {
            var skyHost = new GameObject("FendaDestrocos_SkyRiftAndShards");
            skyHost.transform.SetParent(root, false);

            var shardMat = _loader.GetOrCreateRiftMaterial(
                "DriftingHullShard", new Color(0.22f, 0.26f, 0.36f, 1f), 0.72f, 0.55f,
                new Color(0.10f, 0.26f, 0.44f));

            var orbMat = _loader.GetOrCreateRiftMaterial(
                "RiftSingularityCore", new Color(0.26f, 0.16f, 0.56f, 1f), 0.20f, 0.90f,
                new Color(0.44f, 0.22f, 0.96f) * 1.4f);
            CreateSkyOrb(skyHost.transform, "RiftHorizon_Singularity", new Vector3(-360f, 310f, 1340f), 96f, orbMat);
            CreateSkyOrb(skyHost.transform, "RiftHorizon_FracturedMoon", new Vector3(480f, 340f, 1420f), 58f, shardMat);

            var shardPrefab = Resources.Load<GameObject>("Models/EnvironmentKit/Phase7/fd_rock_floating_shard");
            const int shardCount = 44;
            for (int i = 0; i < shardCount; i++)
            {
                float ang = (i / (float)shardCount) * Mathf.PI * 2f;
                float rad = 220f + (i % 6) * 145f;
                float h = 32f + (i % 5) * 18f;
                Vector3 bp = new Vector3(Mathf.Cos(ang) * rad, h, Mathf.Sin(ang) * rad);

                GameObject shard;
                if (shardPrefab != null)
                {
                    shard = UnityEngine.Object.Instantiate(shardPrefab, skyHost.transform, false);
                    shard.name = $"DriftingHullShard_{i + 1:00}";
                    PlanetaryDriveKitDresserBase.StripColliders(shard);
                    PlanetaryDriveKitDresserBase.EnsureEnvironmentKitMaterialsHaveTextures(
                        shard, "Models/EnvironmentKit/Phase7/fd_rock_floating_shard");
                    shard.transform.position = bp;
                    shard.transform.rotation = Quaternion.Euler((i * 19f) % 28f - 14f, (i * 53f) % 360f, (i * 29f) % 30f - 15f);
                    float s = 0.95f + (i % 4) * 0.45f;
                    shard.transform.localScale = new Vector3(s * (1.0f + (i % 2) * 0.25f), s * 0.82f, s * (1.0f + (i % 3) * 0.18f));
                    foreach (var mr in shard.GetComponentsInChildren<MeshRenderer>(true))
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                }
                else
                {
                    shard = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                    shard.name = $"DriftingHullShard_{i + 1:00}";
                    DestroySafe(shard.GetComponent<Collider>());
                    shard.transform.SetParent(skyHost.transform, false);
                    shard.transform.position = bp;
                    shard.transform.localScale = new Vector3(6.5f + (i % 3) * 3.0f, 1.8f, 9.2f + (i % 2) * 4.2f);
                    shard.GetComponent<MeshRenderer>().sharedMaterial = shardMat;
                    shard.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }

                built.FloatingDebris.Add((shard.transform, bp, i * 0.63f, 2.2f + (i % 3) * 0.8f, 7f + (i % 4) * 3.5f));
            }
        }

        private static void BuildLocalHabitatRiftVfx(Transform root)
        {
            var vfxHost = new GameObject("Vfx_FendaDestrocos_LocalHabitats");
            vfxHost.transform.SetParent(root, false);

            // 1. TugDocks: crisp industrial welding spark showers + subtle dock dust
            SpawnLocalVfxEmitter(vfxHost.transform, "Vfx_Docks_WeldingW", new Vector3(-406f, 2.6f, -338f), new Vector3(7f, 2.4f, 7f),
                new Color(1.00f, 0.72f, 0.26f, 0.95f), new Color(0.28f, 0.88f, 1.00f, 0.85f),
                maxParticles: 95, rate: 26f, lifeMin: 0.7f, lifeMax: 1.6f, speedMin: 1.8f, speedMax: 4.8f, sizeMin: 0.14f, sizeMax: 0.30f, additive: true);
            SpawnLocalVfxEmitter(vfxHost.transform, "Vfx_Docks_WeldingE", new Vector3(-352f, 2.4f, -390f), new Vector3(7f, 2.4f, 7f),
                new Color(1.00f, 0.68f, 0.22f, 0.95f), new Color(1.00f, 0.92f, 0.62f, 0.88f),
                maxParticles: 85, rate: 22f, lifeMin: 0.6f, lifeMax: 1.4f, speedMin: 1.6f, speedMax: 4.2f, sizeMin: 0.14f, sizeMax: 0.28f, additive: true);

            // 2. FrigateGraveyard: cool drifting ash & occasional hot salvage embers
            SpawnLocalVfxEmitter(vfxHost.transform, "Vfx_Frigates_Ash", new Vector3(-60f, 4.5f, -340f), new Vector3(68f, 12f, 52f),
                new Color(0.56f, 0.64f, 0.78f, 0.42f), new Color(0.32f, 0.40f, 0.56f, 0.28f),
                maxParticles: 150, rate: 28f, lifeMin: 4.0f, lifeMax: 7.5f, speedMin: 0.4f, speedMax: 1.3f, sizeMin: 0.28f, sizeMax: 0.62f, additive: false);

            // 3. CargoField: warm amber mag-sparks
            SpawnLocalVfxEmitter(vfxHost.transform, "Vfx_Cargo_MagSparks", new Vector3(310f, 4.2f, -240f), new Vector3(54f, 10f, 54f),
                new Color(1.00f, 0.76f, 0.28f, 0.92f), new Color(0.36f, 0.86f, 1.00f, 0.82f),
                maxParticles: 140, rate: 30f, lifeMin: 1.6f, lifeMax: 3.4f, speedMin: 1.0f, speedMax: 2.8f, sizeMin: 0.16f, sizeMax: 0.34f, additive: true);

            // 4. BattleshipSpine: electric cyan rift arcs
            SpawnLocalVfxEmitter(vfxHost.transform, "Vfx_Spine_RiftArcs", new Vector3(0f, 5.4f, 0f), new Vector3(64f, 12f, 64f),
                new Color(0.20f, 0.90f, 1.00f, 0.92f), new Color(0.62f, 0.34f, 1.00f, 0.84f),
                maxParticles: 160, rate: 34f, lifeMin: 1.8f, lifeMax: 3.8f, speedMin: 0.8f, speedMax: 2.6f, sizeMin: 0.18f, sizeMax: 0.38f, additive: true);

            // 5. VexCatwalk: warm orange distress flare embers
            SpawnLocalVfxEmitter(vfxHost.transform, "Vfx_Vex_DistressEmbers", new Vector3(-348f, 5.8f, 38f), new Vector3(44f, 11f, 44f),
                new Color(1.00f, 0.56f, 0.18f, 0.95f), new Color(1.00f, 0.82f, 0.34f, 0.88f),
                maxParticles: 145, rate: 32f, lifeMin: 2.0f, lifeMax: 4.5f, speedMin: 0.9f, speedMax: 2.4f, sizeMin: 0.16f, sizeMax: 0.38f, additive: true);

            // 6. RealityAnchors: harmonic violet/cyan phase motes
            SpawnLocalVfxEmitter(vfxHost.transform, "Vfx_Anchors_PhaseMotes", new Vector3(-110f, 7.2f, 290f), new Vector3(68f, 12f, 54f),
                new Color(0.72f, 0.34f, 1.00f, 0.90f), new Color(0.22f, 0.90f, 1.00f, 0.88f),
                maxParticles: 160, rate: 32f, lifeMin: 2.4f, lifeMax: 4.8f, speedMin: 0.6f, speedMax: 1.8f, sizeMin: 0.18f, sizeMax: 0.40f, additive: true);

            // 7. CruiserBridge NE Arena & Airlock: thick dark smoke/ash + crimson combat embers
            SpawnLocalVfxEmitter(vfxHost.transform, "Vfx_Cruiser_HullSmoke", new Vector3(FendaDestrocosWorldData.ArenaCenterX, 9.5f, FendaDestrocosWorldData.ArenaCenterZ), new Vector3(58f, 10f, 58f),
                new Color(0.18f, 0.14f, 0.20f, 0.42f), new Color(0.32f, 0.14f, 0.22f, 0.28f),
                maxParticles: 120, rate: 20f, lifeMin: 4.8f, lifeMax: 8.5f, speedMin: 0.4f, speedMax: 1.1f, sizeMin: 2.4f, sizeMax: 5.2f, additive: false);
            SpawnLocalVfxEmitter(vfxHost.transform, "Vfx_Cruiser_CrimsonEmbers", new Vector3(FendaDestrocosWorldData.ArenaCenterX, 8.2f, FendaDestrocosWorldData.ArenaCenterZ), new Vector3(56f, 12f, 56f),
                new Color(1.00f, 0.22f, 0.34f, 0.95f), new Color(1.00f, 0.56f, 0.18f, 0.88f),
                maxParticles: 180, rate: 42f, lifeMin: 1.8f, lifeMax: 3.8f, speedMin: 1.0f, speedMax: 2.8f, sizeMin: 0.18f, sizeMax: 0.42f, additive: true);

            // Chasm abyssal cyan updraft vapor ribbons beneath bridges
            SpawnLocalVfxEmitter(vfxHost.transform, "Vfx_Chasm_SouthUpdraft", new Vector3(-140f, -8.5f, -215f), new Vector3(180f, 4f, 34f),
                new Color(0.18f, 0.68f, 1.00f, 0.46f), new Color(0.46f, 0.30f, 0.96f, 0.32f),
                maxParticles: 110, rate: 22f, lifeMin: 3.5f, lifeMax: 6.5f, speedMin: 1.0f, speedMax: 2.2f, sizeMin: 1.2f, sizeMax: 2.8f, additive: true, velocityY: 1.8f);
            SpawnLocalVfxEmitter(vfxHost.transform, "Vfx_Chasm_NorthUpdraft", new Vector3(-65f, -8.5f, 150f), new Vector3(140f, 4f, 32f),
                new Color(0.24f, 0.78f, 1.00f, 0.46f), new Color(0.56f, 0.28f, 1.00f, 0.34f),
                maxParticles: 95, rate: 18f, lifeMin: 3.5f, lifeMax: 6.5f, speedMin: 1.0f, speedMax: 2.2f, sizeMin: 1.2f, sizeMax: 2.6f, additive: true, velocityY: 1.8f);

            // 8. Outer Derelict Fleet Ring cardinal causeway rift beacons
            float ringMid = (FendaDestrocosWorldData.OuterFleetRingInnerRadius + FendaDestrocosWorldData.OuterFleetRingOuterRadius) * 0.5f;
            float ringVfxY = FendaDestrocosWorldData.OuterFleetRingY + 4.5f;
            SpawnLocalVfxEmitter(vfxHost.transform, "Vfx_OuterRing_N", new Vector3(FendaDestrocosWorldData.NorthCausewayX, ringVfxY, ringMid), new Vector3(56f, 12f, 56f),
                new Color(0.68f, 0.38f, 1.00f, 0.85f), new Color(0.24f, 0.88f, 1.00f, 0.78f),
                maxParticles: 120, rate: 24f, lifeMin: 2.4f, lifeMax: 4.8f, speedMin: 0.7f, speedMax: 2.0f, sizeMin: 0.22f, sizeMax: 0.48f, additive: true);
            SpawnLocalVfxEmitter(vfxHost.transform, "Vfx_OuterRing_S", new Vector3(FendaDestrocosWorldData.SouthCausewayX, ringVfxY, -ringMid), new Vector3(56f, 12f, 56f),
                new Color(0.28f, 0.84f, 1.00f, 0.85f), new Color(0.56f, 0.64f, 0.82f, 0.55f),
                maxParticles: 120, rate: 24f, lifeMin: 2.4f, lifeMax: 4.8f, speedMin: 0.7f, speedMax: 2.0f, sizeMin: 0.22f, sizeMax: 0.48f, additive: true);
            SpawnLocalVfxEmitter(vfxHost.transform, "Vfx_OuterRing_W", new Vector3(-ringMid, ringVfxY, FendaDestrocosWorldData.WestCausewayZ), new Vector3(56f, 12f, 56f),
                new Color(1.00f, 0.60f, 0.22f, 0.88f), new Color(1.00f, 0.84f, 0.36f, 0.78f),
                maxParticles: 120, rate: 24f, lifeMin: 2.4f, lifeMax: 4.8f, speedMin: 0.7f, speedMax: 2.0f, sizeMin: 0.22f, sizeMax: 0.48f, additive: true);
            SpawnLocalVfxEmitter(vfxHost.transform, "Vfx_OuterRing_E", new Vector3(ringMid, ringVfxY, FendaDestrocosWorldData.EastCausewayZ), new Vector3(56f, 12f, 56f),
                new Color(0.24f, 0.90f, 1.00f, 0.88f), new Color(0.62f, 0.36f, 1.00f, 0.78f),
                maxParticles: 120, rate: 24f, lifeMin: 2.4f, lifeMax: 4.8f, speedMin: 0.7f, speedMax: 2.0f, sizeMin: 0.22f, sizeMax: 0.48f, additive: true);
        }

        private void BuildVacuumDebrisScatter(Transform root)
        {
            var host = new GameObject("FendaDestrocos_MetallicSlagDebrisScatter");
            host.transform.SetParent(root, false);

            var slagMat = _loader.GetOrCreateRiftMaterial(
                "SlagAshDebris",
                new Color(0.20f, 0.23f, 0.29f, 1f),
                metallic: 0.48f,
                smoothness: 0.28f,
                emission: null,
                albedoTexPath: Resources.Load<Texture2D>("Textures/Environment/HorizonAAA/tex_aaa_volcanic_slag_ash") != null
                    ? "Textures/Environment/HorizonAAA/tex_aaa_volcanic_slag_ash"
                    : "Textures/PBR/mat_basalt_ore");
            var hullScrapMat = _loader.GetOrCreateRiftMaterial(
                "HullScrapPlate",
                new Color(0.24f, 0.27f, 0.34f, 1f),
                metallic: 0.72f,
                smoothness: 0.42f,
                emission: null,
                albedoTexPath: "Textures/PBR/mat_gunmetal_steel");

            Mesh slagMesh = BuildFacetedRockScrapMesh(isPlate: false);
            Mesh plateMesh = BuildFacetedRockScrapMesh(isPlate: true);
            var slagChunks = new Dictionary<int, List<CombineInstance>>();
            var plateChunks = new Dictionary<int, List<CombineInstance>>();

            var rng = new System.Random(70709);
            const int sampleAttempts = 5400;
            const int maxDebrisPlaced = 3200;
            int totalPlaced = 0;

            for (int i = 0; i < sampleAttempts && totalPlaced < maxDebrisPlaced; i++)
            {
                float x = (float)(rng.NextDouble() * 1920.0 - 960.0);
                float z = (float)(rng.NextDouble() * 1920.0 - 960.0);

                FendaDestrocosWorldData.SampleWalkableFloorY(x, z, out bool walkable);
                if (walkable || FendaDestrocosWorldData.IsAbyssalRiftChasm(x, z))
                    continue;

                float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
                if (edge > 950f && rng.NextDouble() > 0.35)
                    continue;

                float y = FendaDestrocosTerrainSculptRules.SampleTerrainSculptedY(x, z);
                bool isPlate = rng.NextDouble() < 0.38;
                float sBase = isPlate
                    ? (1.0f + (float)rng.NextDouble() * 2.4f)
                    : (0.8f + (float)rng.NextDouble() * 2.6f);
                Vector3 scale = isPlate
                    ? new Vector3(sBase * 1.45f, sBase * 0.24f, sBase * 1.05f)
                    : new Vector3(sBase * (0.85f + (float)rng.NextDouble() * 0.45f), sBase * (0.48f + (float)rng.NextDouble() * 0.42f), sBase * (0.80f + (float)rng.NextDouble() * 0.45f));
                Quaternion rot = Quaternion.Euler(
                    (float)(rng.NextDouble() * 26.0 - 13.0),
                    (float)(rng.NextDouble() * 360.0),
                    (float)(rng.NextDouble() * 26.0 - 13.0));
                Vector3 pos = new Vector3(x, y - scale.y * 0.22f, z);

                int cx = Mathf.Clamp(Mathf.FloorToInt((x + 1000f) / 200f), 0, 9);
                int cz = Mathf.Clamp(Mathf.FloorToInt((z + 1000f) / 200f), 0, 9);
                int chunkKey = cz * 10 + cx;

                var targetDict = isPlate ? plateChunks : slagChunks;
                if (!targetDict.TryGetValue(chunkKey, out var list))
                {
                    list = new List<CombineInstance>(48);
                    targetDict[chunkKey] = list;
                }
                list.Add(new CombineInstance
                {
                    mesh = isPlate ? plateMesh : slagMesh,
                    transform = Matrix4x4.TRS(pos, rot, scale)
                });
                totalPlaced++;
            }

            CreateCombinedDebrisChunks(host.transform, "SlagChunk", slagChunks, slagMat);
            CreateCombinedDebrisChunks(host.transform, "ScrapPlateChunk", plateChunks, hullScrapMat);
            DestroySafe(slagMesh);
            DestroySafe(plateMesh);
        }

        private void WireInteractablesAndLandmarks(FendaDestrocosBuiltWorld built)
        {
            if (built?.AssetReport == null) return;

            for (int i = 0; i < built.AssetReport.Slots.Count; i++)
            {
                var pop = built.AssetReport.Slots[i];
                var spec = pop.Spec;
                if (spec == null || pop.RootObject == null) continue;

                if (spec.IsInteractable)
                {
                    var st = pop.RootObject.AddComponent<FendaDestrocosInteractableStation>();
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
                    case FendaDestrocosInteractKind.Checkpoint:
                        var cpVis = pop.RootObject.GetComponentInChildren<CheckpointMonolithVisual>(true);
                        if (cpVis != null && !string.IsNullOrEmpty(spec.InteractRefId))
                            built.Checkpoints[spec.InteractRefId] = cpVis;
                        break;

                    case FendaDestrocosInteractKind.RealityBeaconAlpha:
                    case FendaDestrocosInteractKind.RealityBeaconBeta:
                    case FendaDestrocosInteractKind.RealityBeaconGamma:
                    {
                        var orb = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
                        orb.name = "RealityBeaconIndicator";
                        DestroySafe(orb.GetComponent<Collider>());
                        orb.transform.SetParent(pop.RootObject.transform, false);
                        orb.transform.localPosition = new Vector3(0f, 5.2f, 0f);
                        orb.transform.localScale = Vector3.one * 0.90f;
                        var mr = orb.GetComponent<MeshRenderer>();
                        Color col = spec.InteractKind == FendaDestrocosInteractKind.RealityBeaconBeta
                            ? new Color(0.68f, 0.28f, 1.00f, 1f)
                            : new Color(0.24f, 0.88f, 1.00f, 1f);
                        mr.sharedMaterial = new Material(_loader.GetOrCreateRiftMaterial(
                            "BeaconInd_" + spec.SlotId, col, 0.1f, 0.9f, col * 2.5f));
                        built.RealityBeaconIndicators[spec.InteractKind] = mr;
                        EtherealAssetMistAuraController.Attach(pop.RootObject, EtherealMistTheme.CosmicPortal, 0.96f, 0.82f);
                        break;
                    }

                    case FendaDestrocosInteractKind.PlaneRiftShifter:
                    {
                        var ring = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
                        ring.name = "PlaneShifterPhaseRing";
                        DestroySafe(ring.GetComponent<Collider>());
                        ring.transform.SetParent(pop.RootObject.transform, false);
                        ring.transform.localPosition = new Vector3(0f, 0.22f, 0f);
                        ring.transform.localScale = new Vector3(5.6f, 0.08f, 5.6f);
                        var rmr = ring.GetComponent<MeshRenderer>();
                        rmr.sharedMaterial = new Material(_loader.GetOrCreateRiftMaterial(
                            "PlaneRing_A", new Color(0.24f, 0.88f, 1.00f, 1f), 0.2f, 0.9f, new Color(0.24f, 0.88f, 1.00f) * 2.2f));
                        built.PlaneShifterRingRenderer = rmr;
                        break;
                    }

                    case FendaDestrocosInteractKind.CruiserAirlockGate:
                    {
                        built.CruiserAirlockRoot = pop.RootObject;
                        var frameMat = _loader.GetOrCreateRiftMaterial(
                            "AirlockFrameDark", new Color(0.11f, 0.12f, 0.17f, 1f), 0.78f, 0.36f, null,
                            "Textures/PBR/mat_gunmetal_steel");
                        var warnMat = _loader.GetOrCreateRiftMaterial(
                            "AirlockCrimsonWarn", new Color(1.00f, 0.22f, 0.32f, 1f), 0.20f, 0.86f,
                            new Color(1.00f, 0.18f, 0.28f) * 2.2f);

                        var wall = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                        wall.name = "CruiserAirlock_EnergySeal";
                        wall.transform.SetParent(pop.RootObject.transform, false);
                        wall.transform.localPosition = new Vector3(0f, 4.6f, 0f);
                        wall.transform.localScale = new Vector3(38f, 9.4f, 1.4f);
                        wall.GetComponent<MeshRenderer>().sharedMaterial = BiomeVisualPolishUtility.CreateTranslucentEnergyBarrierMaterial(
                            "MAT_Fenda_AirlockSeal",
                            new Color(0.86f, 0.18f, 0.36f, 0.26f),
                            new Color(1.00f, 0.26f, 0.42f) * 1.15f);
                        built.CruiserAirlockShieldWall = wall;

                        for (int side = -1; side <= 1; side += 2)
                        {
                            var pylon = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                            pylon.name = $"CruiserAirlock_Pylon{(side < 0 ? "L" : "R")}";
                            DestroySafe(pylon.GetComponent<Collider>());
                            pylon.transform.SetParent(pop.RootObject.transform, false);
                            pylon.transform.localPosition = new Vector3(side * 19.6f, 5.2f, 0f);
                            pylon.transform.localScale = new Vector3(2.8f, 10.8f, 3.6f);
                            pylon.GetComponent<MeshRenderer>().sharedMaterial = frameMat;

                            var strip = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                            strip.name = $"CruiserAirlock_WarnStrip{(side < 0 ? "L" : "R")}";
                            DestroySafe(strip.GetComponent<Collider>());
                            strip.transform.SetParent(pylon.transform, false);
                            strip.transform.localPosition = new Vector3(-side * 0.42f, 0.0f, 0.46f);
                            strip.transform.localScale = new Vector3(0.18f, 0.84f, 0.16f);
                            strip.GetComponent<MeshRenderer>().sharedMaterial = warnMat;
                        }

                        var lintel = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                        lintel.name = "CruiserAirlock_HeaderLintel";
                        DestroySafe(lintel.GetComponent<Collider>());
                        lintel.transform.SetParent(pop.RootObject.transform, false);
                        lintel.transform.localPosition = new Vector3(0f, 10.2f, 0f);
                        lintel.transform.localScale = new Vector3(42.4f, 1.8f, 3.8f);
                        lintel.GetComponent<MeshRenderer>().sharedMaterial = frameMat;
                        break;
                    }

                    case FendaDestrocosInteractKind.TreasureChest:
                    case FendaDestrocosInteractKind.SuperChest:
                        if (!string.IsNullOrEmpty(spec.InteractRefId))
                            built.ChestRoots[spec.InteractRefId] = pop.RootObject;
                        break;

                    case FendaDestrocosInteractKind.EclipseMapConsole:
                        built.EclipseMapConsoleRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "EclipseMapGlow", new Vector3(0f, 2.4f, 0f), new Color(1.00f, 0.84f, 0.34f), 3.6f, 24f);
                        EtherealAssetMistAuraController.Attach(pop.RootObject, EtherealMistTheme.SolarGoldRelic, 1.12f, 0.94f);
                        break;

                    case FendaDestrocosInteractKind.KieranCompanion:
                        built.KieranNpcRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "KieranRiftAura", new Vector3(0f, 2.0f, 0f), new Color(0.32f, 0.86f, 1.00f), 2.4f, 14f);
                        break;

                    case FendaDestrocosInteractKind.VexDilemma:
                        built.VexNpcRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "VexDistressFlare", new Vector3(0f, 2.0f, 0f), new Color(1.00f, 0.62f, 0.24f), 2.8f, 18f);
                        break;
                }
            }
        }

        private static void CreateEllipseDeck(Transform parent, string name, Vector3 center, float radiusX, float radiusZ, float height, Material deckMat, Material rimMat, Material skirtMat)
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

            // Deep dark-steel underside hull skirt anchoring floating decks visually into the rift floor
            const float skirtDepth = 12.0f;
            var skirt = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            skirt.name = name + "_UndersideSkirt";
            DestroySafe(skirt.GetComponent<Collider>());
            skirt.transform.SetParent(parent, false);
            skirt.transform.position = center - new Vector3(0f, height * 0.5f + skirtDepth * 0.5f - 0.1f, 0f);
            skirt.transform.localScale = new Vector3(radiusX * 1.88f, skirtDepth * 0.5f, radiusZ * 1.88f);
            skirt.GetComponent<MeshRenderer>().sharedMaterial = skirtMat;

            // Structural underside keel ribs crossing beneath the hull slab
            for (int k = 0; k < 2; k++)
            {
                var rib = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                rib.name = $"{name}_KeelRib{k + 1}";
                DestroySafe(rib.GetComponent<Collider>());
                rib.transform.SetParent(parent, false);
                rib.transform.position = center - new Vector3(0f, height * 0.5f + 1.6f, 0f);
                rib.transform.rotation = Quaternion.Euler(0f, k * 90f, 0f);
                rib.transform.localScale = new Vector3(radiusX * 1.94f, 2.2f, 5.2f);
                rib.GetComponent<MeshRenderer>().sharedMaterial = skirtMat;
            }
        }

        private static void CreateCylinderDeck(Transform parent, string name, Vector3 center, float radius, float height, Material deckMat, Material rimMat, Material skirtMat)
        {
            CreateEllipseDeck(parent, name, center, radius, radius, height, deckMat, rimMat, skirtMat);
        }

        private static void CreateCatwalk(Transform parent, string name, Vector3 start, Vector3 end, float width, Material deckMat, Material railMat, Material skirtMat)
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
            deck.transform.localScale = new Vector3(width, 1.0f, len + 8.0f);
            deck.GetComponent<MeshRenderer>().sharedMaterial = deckMat;

            // Underside steel box-girder spine
            var spine = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            spine.name = name + "_UndersideTruss";
            DestroySafe(spine.GetComponent<Collider>());
            spine.transform.SetParent(deck.transform, false);
            spine.transform.localPosition = new Vector3(0f, -2.1f, 0f);
            spine.transform.localScale = new Vector3(0.56f, 3.6f, 0.96f);
            spine.GetComponent<MeshRenderer>().sharedMaterial = skirtMat;

            // Transverse steel support ribs along bridge underside
            int ribCount = Mathf.Clamp(Mathf.RoundToInt(len / 26f), 2, 10);
            for (int r = 0; r < ribCount; r++)
            {
                float t = ribCount == 1 ? 0f : (-0.42f + 0.84f * (r / (float)(ribCount - 1)));
                var rib = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                rib.name = $"{name}_TrussRib{r + 1:00}";
                DestroySafe(rib.GetComponent<Collider>());
                rib.transform.SetParent(deck.transform, false);
                rib.transform.localPosition = new Vector3(0f, -1.6f, t);
                rib.transform.localScale = new Vector3(0.94f, 2.4f, 0.032f);
                rib.GetComponent<MeshRenderer>().sharedMaterial = skirtMat;
            }

            for (int side = -1; side <= 1; side += 2)
            {
                var rail = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                rail.name = $"{name}_Rail{(side < 0 ? "L" : "R")}";
                DestroySafe(rail.GetComponent<Collider>());
                rail.transform.SetParent(deck.transform, false);
                rail.transform.localPosition = new Vector3(side * 0.485f, 0.92f, 0f);
                rail.transform.localScale = new Vector3(0.016f, 1.05f, 1.0f);
                rail.GetComponent<MeshRenderer>().sharedMaterial = railMat;
            }
        }

        private static void CreateRingDeck(Transform parent, string name, float innerR, float outerR, float topY, float thickness, int segments, Material deckMat, Material rimMat, Material skirtMat)
        {
            var ringRoot = new GameObject(name);
            ringRoot.transform.SetParent(parent, false);
            float midR = (innerR + outerR) * 0.5f;
            float width = outerR - innerR;
            float segArc = Mathf.Max((2f * Mathf.PI * midR / segments) * 1.14f, (2f * Mathf.PI * outerR / segments) * 1.04f);
            float rimWidthNorm = Mathf.Clamp(2.2f / Mathf.Max(1f, width), 0.008f, 0.024f);

            for (int i = 0; i < segments; i++)
            {
                bool isOdd = (i & 1) == 1;
                float yOff = isOdd ? -0.020f : 0f;
                float wInset = isOdd ? -0.018f : 0f;
                float tInset = isOdd ? -0.008f : 0f;
                float ang = (i / (float)segments) * Mathf.PI * 2f;
                Vector3 pos = new Vector3(Mathf.Cos(ang) * midR, topY - thickness * 0.5f + yOff, Mathf.Sin(ang) * midR);
                Quaternion rot = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f);

                var seg = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                seg.name = $"Seg_{i:00}";
                seg.transform.SetParent(ringRoot.transform, false);
                seg.transform.SetPositionAndRotation(pos, rot);
                seg.transform.localScale = new Vector3(width + wInset, thickness + tInset, segArc);
                var mr = seg.GetComponent<MeshRenderer>();
                mr.sharedMaterial = deckMat;
                mr.receiveShadows = true;

                // Underside hull skirt anchoring each ring deck segment visually into the rift floor
                var skirt = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                skirt.name = $"Skirt_{i:00}";
                DestroySafe(skirt.GetComponent<Collider>());
                skirt.transform.SetParent(seg.transform, false);
                skirt.transform.localPosition = new Vector3(0f, -4.4f, 0f);
                skirt.transform.localScale = new Vector3(0.86f, 7.8f, 0.94f);
                skirt.GetComponent<MeshRenderer>().sharedMaterial = skirtMat;

                for (int side = -1; side <= 1; side += 2)
                {
                    var rim = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                    rim.name = $"Rim_{(side < 0 ? "In" : "Out")}_{i:00}";
                    DestroySafe(rim.GetComponent<Collider>());
                    rim.transform.SetParent(seg.transform, false);
                    float rimX = side * (isOdd ? 0.487f : 0.491f);
                    float rimY = isOdd ? 0.556f : 0.540f;
                    rim.transform.localPosition = new Vector3(rimX, rimY, 0f);
                    rim.transform.localScale = new Vector3(rimWidthNorm, isOdd ? 0.112f : 0.120f, 1.0f);
                    var rmr = rim.GetComponent<MeshRenderer>();
                    rmr.sharedMaterial = rimMat;
                    rmr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        private Material CreateScrollingRiftMaterial(string key, Color baseColor, Color rimColor, out int pulsePropId, out Color pulseBaseColor)
        {
            Shader sh = Resources.Load<Shader>("Shaders/VFX/VFX_EnergyFresnel")
                ?? Shader.Find("PlanetDiscover/VFX/EnergyFresnel");
            if (sh != null)
            {
                var mat = new Material(sh) { name = "MAT_Fenda_" + key };
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
                if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", rimColor);
                if (mat.HasProperty("_FresnelPower")) mat.SetFloat("_FresnelPower", 1.85f);
                if (mat.HasProperty("_EmissionPower")) mat.SetFloat("_EmissionPower", 2.1f);
                if (mat.HasProperty("_ScrollSpeed")) mat.SetVector("_ScrollSpeed", new Vector4(0.14f, 0.22f, -0.11f, 0.19f));
                if (mat.HasProperty("_Tiling")) mat.SetVector("_Tiling", new Vector4(4.5f, 4.5f, 0f, 0f));
                if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", baseColor.a);
                var noise = Resources.Load<Texture2D>("Textures/PBR/ground_pbr_03_crystal_vein_bedrock");
                if (noise != null && mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", noise);
                pulsePropId = Shader.PropertyToID("_RimColor");
                pulseBaseColor = rimColor;
                return mat;
            }

            var fallback = _loader.GetOrCreateRiftMaterial(key, baseColor, 0.15f, 0.92f, rimColor);
            pulsePropId = Shader.PropertyToID("_EmissionColor");
            pulseBaseColor = rimColor;
            return fallback;
        }

        private static void CreateRiftMoatRing(Transform parent, string name, Vector3 center, float innerRadius, float outerRadius, int segments, Material mat)
        {
            int segs = Mathf.Max(16, segments);
            var verts = new Vector3[(segs + 1) * 2];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];
            var tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float ca = Mathf.Cos(a);
                float sa = Mathf.Sin(a);
                int vi = i * 2;
                verts[vi] = new Vector3(ca * innerRadius, 0f, sa * innerRadius);
                verts[vi + 1] = new Vector3(ca * outerRadius, 0f, sa * outerRadius);
                norms[vi] = Vector3.up;
                norms[vi + 1] = Vector3.up;
                uvs[vi] = new Vector2(u * 4f, 0f);
                uvs[vi + 1] = new Vector2(u * 4f, 1f);
                cols[vi] = Color.white;
                cols[vi + 1] = Color.white;

                if (i < segs)
                {
                    int ti = i * 6;
                    tris[ti] = vi;
                    tris[ti + 1] = vi + 1;
                    tris[ti + 2] = vi + 2;
                    tris[ti + 3] = vi + 2;
                    tris[ti + 4] = vi + 1;
                    tris[ti + 5] = vi + 3;
                }
            }

            var mesh = new Mesh { name = name + "_Mesh" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void SpawnLocalVfxEmitter(
            Transform parent,
            string name,
            Vector3 pos,
            Vector3 boxScale,
            Color colorA,
            Color colorB,
            int maxParticles,
            float rate,
            float lifeMin,
            float lifeMax,
            float speedMin,
            float speedMax,
            float sizeMin,
            float sizeMax,
            bool additive,
            float velocityY = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.maxParticles = maxParticles;
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxScale;

            if (Mathf.Abs(velocityY) > 0.01f)
            {
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.y = new ParticleSystem.MinMaxCurve(velocityY * 0.6f, velocityY * 1.4f);
            }

            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (ren != null)
            {
                var m = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_" + name, colorA, additive: additive);
                if (m != null) ren.sharedMaterial = m;
            }
        }

        private static Mesh BuildFacetedRockScrapMesh(bool isPlate)
        {
            var src = GameObject.CreatePrimitive(isPlate ? PrimitiveType.Cube : PrimitiveType.Sphere);
            Mesh baseMesh = src.GetComponent<MeshFilter>().sharedMesh;
            var mesh = UnityEngine.Object.Instantiate(baseMesh);
            mesh.name = isPlate ? "FendaScrapPlateUnit" : "FendaSlagRockUnit";
            Vector3[] v = mesh.vertices;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = v[i];
                float n = Mathf.Sin(p.x * 5.7f + p.z * 3.1f) * Mathf.Cos(p.y * 4.3f - p.x * 2.9f);
                if (isPlate)
                    v[i] = new Vector3(p.x * (1f + 0.14f * n), p.y, p.z * (1f - 0.12f * n));
                else
                    v[i] = p * (0.88f + 0.24f * n);
            }
            mesh.vertices = v;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            DestroySafe(src);
            return mesh;
        }

        private static void CreateCombinedDebrisChunks(Transform parent, string prefix, Dictionary<int, List<CombineInstance>> chunks, Material mat)
        {
            foreach (var kv in chunks)
            {
                if (kv.Value == null || kv.Value.Count == 0) continue;
                var mesh = new Mesh { name = $"{prefix}_{kv.Key:00}_Mesh" };
                mesh.indexFormat = IndexFormat.UInt32;
                mesh.CombineMeshes(kv.Value.ToArray(), mergeSubMeshes: true, useMatrices: true, hasLightmapData: false);
                mesh.RecalculateBounds();

                var go = new GameObject($"{prefix}_{kv.Key:00}");
                go.transform.SetParent(parent, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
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
