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
    /// Construtor 3D do <b>Capitulo IX - Mar de Nevoa Omega</b> (1000m x 1000m):
    /// Grande Teatro Aeronaval com chunks PBR de mar de nuvens, Proa da Mare-Sem-Mapa,
    /// 3 conveses paralelos de Cargueiros Civis com pontes aereas, Recifes Flutuantes de Sal Ionico,
    /// Farol do Sextante no Olho da Tempestade, Ilhas-Turbina Partidas, Flanco dos Corsarios
    /// e Casco Colossal do Encouracado Imperial.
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

            ConfigureAtmosphereAndLighting(root.transform);
            result.HorizonVista = EndlessHorizonVistaController.Attach(
                root.transform,
                EndlessHorizonBiome.Phase9_MarDeNevoaIonicHorizon,
                Vector3.zero,
                applySkybox: true,
                addSkyFillLight: true);

            result.TerrainResult = BuildIonicStormCloudSeaTerrain(root.transform);

            BuildShipDecksAndWalkways(root.transform);
            BuildIonicStormHazardRings(root.transform, result);
            BuildStormRainAndMistParticles(root.transform);

            result.FoliageCarpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                root.transform,
                GroundCarpetBiome.MiragemCrystalSteppe,
                new Bounds(Vector3.zero, new Vector3(1000f, 40f, 1000f)),
                (x, z) => MarDeNevoaWorldData.SampleWalkableFloorY(x, z, out _),
                isExcluded: (x, z) =>
                {
                    MarDeNevoaWorldData.SampleWalkableFloorY(x, z, out bool ok);
                    if (!ok) return true;
                    // Mantem tapete cristalino apenas nos recifes de sal ionico e ilhas-turbina (fora dos conveses de aco)
                    bool onReef = (z <= -220f && x >= -190f && x <= 390f)
                               || (x >= 210f && z >= -240f && z <= 105f);
                    return !onReef;
                },
                maxTotalInstances: 22000);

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
                SplatResolution = 512,
                WorldSizeMeters = MarDeNevoaWorldData.HalfExtentMeters * 2f
            };

            return PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                root,
                "MarDeNevoa_CloudSea",
                sizeMeters: MarDeNevoaWorldData.HalfExtentMeters * 2f,
                sampleVisualY: MarDeNevoaTerrainSculptRules.SampleTerrainSculptedY,
                sampleSoil: MarDeNevoaTerrainSculptRules.ComputeSoilWeights,
                cfg: terrainCfg,
                chunksPerSide: 6,
                quadsPerChunk: 48,
                addMeshColliders: false);
        }

        private void ConfigureAtmosphereAndLighting(Transform root)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.09f, 0.18f, 0.28f, 1f);
            RenderSettings.fogDensity = 0.0014f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.26f, 0.44f, 0.62f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.20f, 0.36f, 0.48f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.15f, 0.22f, 1f);

            var stormSunGo = new GameObject("MarDeNevoa_StormKeyLight");
            stormSunGo.transform.SetParent(root, false);
            stormSunGo.transform.rotation = Quaternion.Euler(34f, -38f, 0f);
            var sun = stormSunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.74f, 0.89f, 1.00f, 1f);
            sun.intensity = 1.50f;
            sun.shadows = LightShadows.Soft;

            AddPointLight(root, "Light_Proa", new Vector3(-350f, 18f, -310f), new Color(0.36f, 0.82f, 1.00f), 4.0f, 110f);
            AddPointLight(root, "Light_Freighters", new Vector3(-250f, 20f, 10f), new Color(0.56f, 0.86f, 1.00f), 4.0f, 120f);
            AddPointLight(root, "Light_SaltReefs", new Vector3(40f, 18f, -310f), new Color(0.52f, 0.96f, 1.00f), 3.8f, 120f);
            AddPointLight(root, "Light_Lighthouse", new Vector3(20f, 22f, 20f), new Color(1.00f, 0.84f, 0.42f), 4.4f, 125f);
            AddPointLight(root, "Light_Turbines", new Vector3(310f, 20f, 10f), new Color(0.42f, 0.88f, 1.00f), 4.0f, 115f);
            AddPointLight(root, "Light_Corsairs", new Vector3(-245f, 20f, 290f), new Color(0.56f, 0.78f, 1.00f), 3.8f, 115f);
            AddPointLight(root, "Light_Dreadnought", new Vector3(MarDeNevoaWorldData.ArenaCenterX, 26f, MarDeNevoaWorldData.ArenaCenterZ), new Color(1.00f, 0.42f, 0.30f), 4.8f, 130f);

            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "MarDeNevoa_PostVolume", BiomePostPreset.NoZero);
        }

        private void BuildShipDecksAndWalkways(Transform root)
        {
            var host = new GameObject("MarDeNevoa_ShipDecks");
            host.transform.SetParent(root, false);

            var deckMat = _loader.GetOrCreateMaterial(
                "ShipSteelDeck", new Color(0.24f, 0.30f, 0.38f, 1f), 0.62f, 0.46f, null, "Textures/PBR/mat_slate_armor");
            var imperialMat = _loader.GetOrCreateMaterial(
                "ImperialDeck", new Color(0.18f, 0.20f, 0.26f, 1f), 0.72f, 0.52f, null, "Textures/PBR/mat_gunmetal_steel");
            var railMat = _loader.GetOrCreateMaterial(
                "DeckRail", new Color(0.32f, 0.40f, 0.50f, 1f), 0.75f, 0.55f, null, "Textures/PBR/mat_titanium_hull");
            var saltReefMat = _loader.GetOrCreateMaterial(
                "IonicSaltReef", new Color(0.46f, 0.68f, 0.80f, 1f), 0.20f, 0.72f, new Color(0.16f, 0.42f, 0.56f) * 0.35f, "Textures/PBR/ground_crystal");
            var trimCyanMat = _loader.GetOrCreateMaterial(
                "DeckTrimCyan", new Color(0.26f, 0.88f, 1.00f), 0.2f, 0.88f, new Color(0.22f, 0.84f, 1.00f) * 1.45f);
            var trimGoldMat = _loader.GetOrCreateMaterial(
                "DeckTrimGold", new Color(1.00f, 0.78f, 0.30f), 0.55f, 0.80f, new Color(1.00f, 0.76f, 0.26f) * 1.15f);

            // 1) SO - Nau capitania Mare-Sem-Mapa
            CreateDeckPlate(host.transform, "Deck_09a_UnmappedTideBow", new Vector3(-350f, -0.5f, -310f), new Vector3(160f, 1.0f, 180f), deckMat, trimCyanMat);
            CreateWalkway(host.transform, "Gangway_BowToFreighters", new Vector3(-335f, 0f, -220f), new Vector3(-335f, 2f, -140f), 50f, deckMat, railMat);

            // 2) Oeste/Centro-Oeste - 3 Conveses Paralelos de Cargueiros Civis + 3 Pontes Aereas
            CreateDeckPlate(host.transform, "Deck_Freighter_1_West", new Vector3(-340f, 1.5f, 5f), new Vector3(70f, 1.0f, 290f), deckMat, trimCyanMat);
            CreateDeckPlate(host.transform, "Deck_Freighter_2_Mid", new Vector3(-245f, 1.5f, 7.5f), new Vector3(60f, 1.0f, 275f), deckMat, trimCyanMat);
            CreateDeckPlate(host.transform, "Deck_Freighter_3_East", new Vector3(-155f, 1.5f, 12.5f), new Vector3(60f, 1.0f, 255f), deckMat, trimCyanMat);
            CreateDeckPlate(host.transform, "SkyBridge_Freighter_South", new Vector3(-235f, 1.5f, -78f), new Vector3(220f, 1.0f, 28f), imperialMat, trimGoldMat);
            CreateDeckPlate(host.transform, "SkyBridge_Freighter_Mid", new Vector3(-235f, 1.5f, 22f), new Vector3(220f, 1.0f, 32f), imperialMat, trimGoldMat);
            CreateDeckPlate(host.transform, "SkyBridge_Freighter_North", new Vector3(-235f, 1.5f, 117f), new Vector3(220f, 1.0f, 30f), imperialMat, trimGoldMat);
            CreateWalkway(host.transform, "Bridge_FreightersToLighthouse", new Vector3(-125f, 2f, 20f), new Vector3(-55f, 4f, 20f), 36f, deckMat, railMat);

            // 3) Sul - Recifes Flutuantes de Sal Ionico
            CreateWalkway(host.transform, "Bridge_BowToReefW", new Vector3(-270f, 0f, -315f), new Vector3(-180f, 1.2f, -315f), 60f, deckMat, railMat);
            CreateCylinderDeck(host.transform, "Reef_Ionic_West", new Vector3(-110f, 0.2f, -315f), 80f, 2.0f, saltReefMat, trimCyanMat);
            CreateWalkway(host.transform, "Bridge_ReefWToReefE", new Vector3(-40f, 1.2f, -315f), new Vector3(75f, 1.5f, -315f), 46f, saltReefMat, railMat);
            CreateCylinderDeck(host.transform, "Reef_Ionic_East", new Vector3(145f, 0.5f, -315f), 82f, 2.0f, saltReefMat, trimCyanMat);
            CreateWalkway(host.transform, "Bridge_ReefEToSE", new Vector3(210f, 1.5f, -290f), new Vector3(295f, 2.0f, -220f), 50f, saltReefMat, railMat);
            CreateCylinderDeck(host.transform, "Reef_Ionic_SE", new Vector3(330f, 1.0f, -180f), 70f, 2.0f, saltReefMat, trimCyanMat);
            CreateWalkway(host.transform, "Causeway_ReefsToLighthouse", new Vector3(20f, 1.4f, -255f), new Vector3(20f, 4.0f, -60f), 64f, deckMat, railMat);

            // 4) Centro - Farol do Sextante no Olho da Tempestade
            CreateCylinderDeck(host.transform, "Deck_Lighthouse_Eye", new Vector3(MarDeNevoaWorldData.LighthouseCenterX, 3.0f, MarDeNevoaWorldData.LighthouseCenterZ), MarDeNevoaWorldData.LighthouseRadius, 2.0f, deckMat, trimGoldMat);

            // 5) Leste - Cemiterio de Turbinas / Ilhas-Turbina Partidas
            CreateWalkway(host.transform, "Bridge_LighthouseToTurbines", new Vector3(100f, 4.0f, 20f), new Vector3(215f, 3.0f, 20f), 48f, imperialMat, railMat);
            CreateCylinderDeck(host.transform, "Isle_Turbine_Graveyard", new Vector3(310f, 2.0f, 10f), 105f, 2.0f, imperialMat, trimCyanMat);
            CreateWalkway(host.transform, "Bridge_ReefSEToTurbines", new Vector3(322f, 2.0f, -124f), new Vector3(322f, 3.0f, -84f), 65f, imperialMat, railMat);
            CreateWalkway(host.transform, "Spine_TurbinesNorth", new Vector3(272f, 3.0f, 100f), new Vector3(272f, 5.0f, 260f), 75f, imperialMat, railMat);
            CreateDeckPlate(host.transform, "Deck_TurbineDreadnoughtLink", new Vector3(242f, 4.5f, 270f), new Vector3(85f, 1.0f, 80f), imperialMat, trimGoldMat);

            // 6) NO - Flanco dos Corsarios da Nevoa
            CreateDeckPlate(host.transform, "Deck_Corsair_Flank", new Vector3(-245f, 2.7f, 292.5f), new Vector3(290f, 1.0f, 165f), deckMat, trimCyanMat);
            CreateWalkway(host.transform, "Bridge_Freighter1ToCorsairs", new Vector3(-322f, 2.0f, 144f), new Vector3(-322f, 3.2f, 212f), 55f, deckMat, railMat);
            CreateWalkway(host.transform, "Bridge_Freighter3ToCorsairs", new Vector3(-162f, 2.0f, 138f), new Vector3(-162f, 3.2f, 210f), 55f, deckMat, railMat);
            CreateWalkway(host.transform, "Bridge_CorsairsToDreadnought", new Vector3(-100f, 3.2f, 297f), new Vector3(10f, 5.0f, 297f), 55f, imperialMat, railMat);

            // 7) Norte - Encouracado Imperial & Arena Final
            CreateWalkway(host.transform, "Bridge_LighthouseToDreadnought", new Vector3(20f, 4.0f, 100f), new Vector3(20f, 5.0f, 230f), 72f, imperialMat, railMat);
            CreateDeckPlate(host.transform, "Deck_09d_ImperialBroadside", new Vector3(125f, 4.5f, 307.5f), new Vector3(270f, 1.0f, 165f), imperialMat, trimGoldMat);
            CreateCylinderDeck(host.transform, "Deck_09d_Arena", new Vector3(MarDeNevoaWorldData.ArenaCenterX, 4.0f, MarDeNevoaWorldData.ArenaCenterZ), MarDeNevoaWorldData.ArenaRadius, 2.0f, imperialMat, trimGoldMat);
        }

        private void BuildIonicStormHazardRings(Transform root, MarDeNevoaBuiltWorld built)
        {
            var host = new GameObject("MarDeNevoa_IonicStormHazards");
            host.transform.SetParent(root, false);
            var zones = MarDeNevoaWorldData.GetIonicStormZones();
            for (int i = 0; i < zones.Count; i++)
            {
                var z = zones[i];
                float y = MarDeNevoaWorldData.SampleWalkableFloorY(z.CenterX, z.CenterZ, out _) + 0.08f;

                var ringMat = new Material(_loader.GetOrCreateMaterial(
                    "IonicHazard_" + z.ZoneId,
                    new Color(0.28f, 0.82f, 1.00f, 1f), 0.1f, 0.9f,
                    new Color(0.28f, 0.82f, 1.00f) * 1.4f));

                var disc = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
                disc.name = "StormZone_" + z.ZoneId;
                DestroySafe(disc.GetComponent<Collider>());
                disc.transform.SetParent(host.transform, false);
                disc.transform.position = new Vector3(z.CenterX, y, z.CenterZ);
                disc.transform.localScale = new Vector3(z.Radius * 2f, 0.03f, z.Radius * 2f);
                var mr = disc.GetComponent<MeshRenderer>();
                mr.sharedMaterial = ringMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;

                var bolt = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
                bolt.name = "StormBolt_" + z.ZoneId;
                DestroySafe(bolt.GetComponent<Collider>());
                bolt.transform.SetParent(disc.transform, false);
                bolt.transform.localPosition = new Vector3(0f, 420f, 0f);
                bolt.transform.localScale = new Vector3(0.18f, 420f, 0.18f);
                bolt.GetComponent<MeshRenderer>().sharedMaterial = ringMat;
                bolt.SetActive(false);

                var lGo = new GameObject("StrikeLight_" + z.ZoneId);
                lGo.transform.SetParent(disc.transform, false);
                lGo.transform.localPosition = new Vector3(0f, 80f, 0f);
                var l = lGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.56f, 0.94f, 1.00f);
                l.intensity = 0f;
                l.range = z.Radius * 2.8f;

                built.StormZones.Add(new IonicStormRingVisual
                {
                    Zone = z,
                    RingRenderer = mr,
                    RingMaterial = ringMat,
                    StrikeLight = l,
                    BoltColumn = bolt
                });
            }
        }

        private static void BuildStormRainAndMistParticles(Transform root)
        {
            var rainGo = new GameObject("Vfx_MarDeNevoa_IonicMist");
            rainGo.transform.SetParent(root, false);
            rainGo.transform.position = new Vector3(0f, 22f, 0f);
            var ps = rainGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 4.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.95f);
            main.maxParticles = 360;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.42f, 0.88f, 1.00f, 0.72f),
                new Color(0.76f, 0.94f, 1.00f, 0.56f));
            var em = ps.emission;
            em.rateOverTime = 56f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(920f, 44f, 920f);
            var ren = rainGo.GetComponent<ParticleSystemRenderer>();
            if (ren != null)
            {
                var mat = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_Nevoa_Mist", new Color(0.55f, 0.90f, 1.00f, 0.55f), additive: true);
                if (mat != null) ren.sharedMaterial = mat;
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

        private static void CreateDeckPlate(Transform parent, string name, Vector3 center, Vector3 size, Material deckMat, Material trimMat)
        {
            var plate = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            plate.name = name;
            plate.transform.SetParent(parent, false);
            plate.transform.position = center;
            plate.transform.localScale = size;
            plate.GetComponent<MeshRenderer>().sharedMaterial = deckMat;
            plate.GetComponent<MeshRenderer>().receiveShadows = true;

            var trim = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            trim.name = name + "_Trim";
            DestroySafe(trim.GetComponent<Collider>());
            trim.transform.SetParent(parent, false);
            trim.transform.position = center + new Vector3(0f, size.y * 0.5f + 0.04f, size.z * 0.5f - 0.4f);
            trim.transform.localScale = new Vector3(size.x, 0.08f, 0.72f);
            trim.GetComponent<MeshRenderer>().sharedMaterial = trimMat;
        }

        private static void CreateCylinderDeck(Transform parent, string name, Vector3 center, float radius, float height, Material deckMat, Material rimMat)
        {
            var cyl = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            cyl.name = name;
            cyl.transform.SetParent(parent, false);
            cyl.transform.position = center;
            cyl.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            cyl.GetComponent<MeshRenderer>().sharedMaterial = deckMat;
            cyl.GetComponent<MeshRenderer>().receiveShadows = true;

            var rim = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            rim.name = name + "_Rim";
            DestroySafe(rim.GetComponent<Collider>());
            rim.transform.SetParent(parent, false);
            rim.transform.position = center - new Vector3(0f, 0.05f, 0f);
            rim.transform.localScale = new Vector3(radius * 2.02f, height * 0.48f, radius * 2.02f);
            rim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;
        }

        private static void CreateWalkway(Transform parent, string name, Vector3 start, Vector3 end, float width, Material deckMat, Material railMat)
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
            deck.transform.localScale = new Vector3(width, 1.0f, len + 2.0f);
            deck.GetComponent<MeshRenderer>().sharedMaterial = deckMat;

            for (int side = -1; side <= 1; side += 2)
            {
                var rail = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                rail.name = $"{name}_Rail{(side < 0 ? "L" : "R")}";
                DestroySafe(rail.GetComponent<Collider>());
                rail.transform.SetParent(deck.transform, false);
                rail.transform.localPosition = new Vector3(side * 0.48f, 0.95f, 0f);
                rail.transform.localScale = new Vector3(0.032f, 1.1f, 1.0f);
                rail.GetComponent<MeshRenderer>().sharedMaterial = railMat;
            }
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
