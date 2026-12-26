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
    }

    /// <summary>
    /// Construtor 3D AAA da <b>7a Fase — Capitulo VII: Fenda dos Destrocos (1000m x 1000m)</b>.
    /// Topologia: <see cref="OpenWorldTopologyKind.CurvedZeroGDerelictGraveyard"/> com terreno esculpido
    /// 6x6 (48x48 quads/chunk, 6 camadas PBR + fissuras ciano-eletricas), dressing DriveKit idempotente,
    /// 7 habitats em curva S, pontes magneticas, santuarios de lore e tapete procedural de 1000m.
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
            BuildRiftSparkParticles(root.transform);

            result.FoliageCarpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                root.transform,
                GroundCarpetBiome.NoZeroQuantumMoss,
                new Bounds(Vector3.zero, new Vector3(FendaDestrocosWorldData.HalfExtentMeters * 2f, 80f, FendaDestrocosWorldData.HalfExtentMeters * 2f)),
                (x, z) => FendaDestrocosTerrainSculptRules.SampleTerrainSculptedY(x, z),
                isExcluded: (x, z) =>
                {
                    FendaDestrocosWorldData.SampleWalkableFloorY(x, z, out bool walkable);
                    return walkable || FendaDestrocosWorldData.IsAbyssalRiftChasm(x, z);
                },
                localDensityBoost: (x, z) =>
                {
                    float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
                    return edge > 440f ? 0.25f : 0.72f;
                },
                maxTotalInstances: 22000);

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
                    new Color(0.58f, 0.66f, 0.82f, 1f),
                    new Color(0.54f, 0.56f, 0.70f, 1f),
                    new Color(0.60f, 0.64f, 0.74f, 1f),
                    new Color(0.56f, 0.58f, 0.68f, 1f),
                    new Color(0.66f, 0.86f, 1.00f, 1f),
                    new Color(0.58f, 0.52f, 0.62f, 1f)
                },
                LayerScales = new[] { 10.0f, 11.0f, 9.0f, 12.0f, 10.0f, 9.5f },
                LayerSmoothness = new[] { 0.56f, 0.34f, 0.44f, 0.28f, 0.68f, 0.24f },
                EmissiveColor = new Color(0.16f, 0.88f, 1.00f, 1f),
                EmissiveIntensity = 1.65f,
                EmissivePulseSpeed = 1.85f,
                WetSmoothness = 0.88f,
                WetDarken = 0.28f,
                MacroStrength = 0.26f,
                MacroNoiseScale = 0.017f,
                HeightBlendContrast = 1.70f,
                TriplanarStartSlope = 0.32f,
                TriplanarSharpness = 4.6f,
                NormalStrength = 1.15f,
                SplatResolution = 512,
                WorldSizeMeters = FendaDestrocosWorldData.HalfExtentMeters * 2f
            };

            return PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                root,
                "FendaDestrocos_RiftGraveyard",
                FendaDestrocosWorldData.HalfExtentMeters * 2f,
                FendaDestrocosTerrainSculptRules.SampleTerrainSculptedY,
                FendaDestrocosTerrainSculptRules.ComputeSoilWeights,
                terrainCfg,
                chunksPerSide: 6,
                quadsPerChunk: 48,
                addMeshColliders: false);
        }

        private Light ConfigureAtmosphereAndLighting(Transform root)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.06f, 0.10f, 0.18f, 1f);
            RenderSettings.fogDensity = 0.0011f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.18f, 0.30f, 0.48f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.16f, 0.24f, 0.38f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.10f, 0.16f, 1f);

            var starLightGo = new GameObject("FendaDestrocos_RiftKeyLight");
            starLightGo.transform.SetParent(root, false);
            starLightGo.transform.rotation = Quaternion.Euler(42f, -38f, 0f);
            var key = starLightGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(0.74f, 0.90f, 1.00f, 1f);
            key.intensity = 1.48f;
            key.shadows = LightShadows.Soft;

            var bounceGo = new GameObject("FendaDestrocos_VoidBounceLight");
            bounceGo.transform.SetParent(root, false);
            bounceGo.transform.rotation = Quaternion.Euler(-22f, 145f, 0f);
            var bounce = bounceGo.AddComponent<Light>();
            bounce.type = LightType.Directional;
            bounce.color = new Color(0.62f, 0.34f, 0.96f, 1f);
            bounce.intensity = 0.56f;
            bounce.shadows = LightShadows.None;

            AddPointLight(root, "Light_01_TugDocks", new Vector3(-380f, 16f, -360f), new Color(0.32f, 0.86f, 1.00f), 3.4f, 110f);
            AddPointLight(root, "Light_02_FrigateGraveyard", new Vector3(-60f, 18f, -340f), new Color(0.42f, 0.78f, 1.00f), 3.0f, 120f);
            AddPointLight(root, "Light_03_CargoField", new Vector3(310f, 18f, -240f), new Color(0.84f, 0.78f, 0.52f), 3.2f, 120f);
            AddPointLight(root, "Light_04_BattleshipSpine", new Vector3(0f, 20f, 0f), new Color(0.28f, 0.82f, 1.00f), 3.4f, 120f);
            AddPointLight(root, "Light_05_VexCatwalk", new Vector3(-335f, 18f, 30f), new Color(1.00f, 0.66f, 0.28f), 3.8f, 125f);
            AddPointLight(root, "Light_06_RealityAnchors", new Vector3(-110f, 20f, 290f), new Color(0.66f, 0.40f, 1.00f), 3.8f, 130f);
            AddPointLight(root, "Light_07_CruiserBridge", new Vector3(FendaDestrocosWorldData.ArenaCenterX, 26f, FendaDestrocosWorldData.ArenaCenterZ), new Color(0.94f, 0.30f, 0.44f), 4.2f, 135f);

            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "FendaDestrocos_BiomePostVolume", BiomePostPreset.NoZero);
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
            CreateEllipseDeck(decks.transform, "Deck_01_TugDocks", new Vector3(-380f, -0.55f, -360f), 96f, 84f, 1.1f, hullMat, cyanTrimMat);
            CreateCylinderDeck(decks.transform, "Deck_01_ExtractPad", new Vector3(FendaDestrocosWorldData.ExtractionX, -0.55f, FendaDestrocosWorldData.ExtractionZ), 26f, 1.1f, hullMat, cyanTrimMat);
            CreateCatwalk(decks.transform, "Bridge_SW_to_S", new Vector3(-312f, 0.0f, -352f), new Vector3(-155f, 1.0f, -342f), 42f, hullMat, railMat);

            // 2. Cemiterio de Fragatas (Sul)
            CreateEllipseDeck(decks.transform, "Deck_02_FrigateGraveyard", new Vector3(-60f, 0.45f, -340f), 138f, 84f, 1.1f, rustDeckMat, cyanTrimMat);
            CreateCatwalk(decks.transform, "Bridge_S_to_SE", new Vector3(45f, 1.0f, -328f), new Vector3(240f, 2.0f, -262f), 46f, hullMat, railMat);
            CreateCatwalk(decks.transform, "Bridge_S_to_SpineShortcut", new Vector3(-46f, 1.0f, -278f), new Vector3(-18f, 3.0f, -72f), 34f, hullMat, railMat);

            // 3. Campo de Conteineres a Deriva (SE)
            CreateEllipseDeck(decks.transform, "Deck_03_CargoField", new Vector3(310f, 1.45f, -240f), 118f, 108f, 1.1f, rustDeckMat, cyanTrimMat);
            CreateCatwalk(decks.transform, "Bridge_SE_to_Spine", new Vector3(252f, 2.0f, -172f), new Vector3(68f, 3.0f, -46f), 48f, hullMat, railMat);

            // 4. Espinha Dorsal do Encouracado Partido (Centro)
            CreateEllipseDeck(decks.transform, "Deck_04_BattleshipSpine", new Vector3(0f, 2.45f, 0f), 118f, 108f, 1.1f, hullMat, cyanTrimMat);
            CreateCatwalk(decks.transform, "Bridge_Spine_to_Vex", new Vector3(-92f, 3.0f, 6f), new Vector3(-256f, 4.0f, 24f), 44f, hullMat, railMat);
            CreateCatwalk(decks.transform, "Bridge_Spine_to_Belt", new Vector3(-34f, 3.0f, 80f), new Vector3(-88f, 4.8f, 212f), 42f, echoDeckMat, railMat);
            CreateCatwalk(decks.transform, "Bridge_Spine_to_Cruiser", new Vector3(66f, 3.0f, 60f), new Vector3(182f, 5.6f, 256f), 38f, hullMat, railMat);

            // 5. Passarela do Abismo da Piloto Vex (Oeste)
            CreateEllipseDeck(decks.transform, "Deck_05_VexCatwalk", new Vector3(-335f, 3.45f, 30f), 112f, 106f, 1.1f, rustDeckMat, cyanTrimMat);
            CreateCatwalk(decks.transform, "Bridge_Vex_to_Belt", new Vector3(-300f, 4.0f, 110f), new Vector3(-182f, 4.8f, 236f), 42f, echoDeckMat, railMat);

            // 6. Cinturao das 3 Ancoras de Realidade (NO/N)
            CreateEllipseDeck(decks.transform, "Deck_06_RealityAnchors", new Vector3(-110f, 4.25f, 290f), 140f, 102f, 1.1f, echoDeckMat, cyanTrimMat);
            CreateCatwalk(decks.transform, "Bridge_Belt_to_Airlock", new Vector3(4f, 4.8f, 294f), new Vector3(184f, 5.6f, 290f), 46f, echoDeckMat, railMat);

            // 7. Antecamara da Eclusa & Ponte de Comando do Cruzador Negro (NE)
            CreateCylinderDeck(decks.transform, "Deck_07_AirlockAntechamber", new Vector3(210f, 5.05f, 290f), 56f, 1.1f, hullMat, cyanTrimMat);
            CreateCatwalk(decks.transform, "Bridge_Airlock_to_Arena", new Vector3(246f, 5.6f, 304f), new Vector3(296f, 6.0f, 324f), 40f, hullMat, railMat);
            CreateCylinderDeck(decks.transform, "Deck_07_DarkCruiserArena", new Vector3(FendaDestrocosWorldData.ArenaCenterX, 5.45f, FendaDestrocosWorldData.ArenaCenterZ), FendaDestrocosWorldData.ArenaRadius, 1.1f, hullMat, cyanTrimMat);
        }

        private void BuildRiftChasmsAndAnomalyDiscs(Transform root, FendaDestrocosBuiltWorld built)
        {
            var host = new GameObject("FendaDestrocos_RiftAnomalies");
            host.transform.SetParent(root, false);

            var chasmMat = _loader.GetOrCreateRiftMaterial(
                "DimensionalChasm", new Color(0.16f, 0.42f, 0.92f, 1f), 0.15f, 0.92f,
                new Color(0.18f, 0.56f, 1.00f) * 1.45f);
            built.PulsingRiftMaterials.Add(chasmMat);

            var anomalyMat = _loader.GetOrCreateRiftMaterial(
                "VacuumAnomalyDisc", new Color(0.64f, 0.24f, 0.96f, 1f), 0.10f, 0.94f,
                new Color(0.68f, 0.22f, 1.00f) * 2.0f);
            built.PulsingRiftMaterials.Add(anomalyMat);

            CreateGlowSlab(host.transform, "RiftChasm_South", new Vector3(-140f, -11.5f, -215f), new Vector3(560f, 0.5f, 58f), chasmMat);
            CreateGlowSlab(host.transform, "RiftChasm_North", new Vector3(-65f, -11.5f, 150f), new Vector3(310f, 0.5f, 56f), chasmMat);
            CreateGlowSlab(host.transform, "RiftMoat_Cruiser", new Vector3(FendaDestrocosWorldData.ArenaCenterX, -9.8f, FendaDestrocosWorldData.ArenaCenterZ), new Vector3(240f, 0.5f, 240f), chasmMat);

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
            CreateSkyOrb(skyHost.transform, "RiftHorizon_Singularity", new Vector3(-180f, 210f, 620f), 54f, orbMat);
            CreateSkyOrb(skyHost.transform, "RiftHorizon_FracturedMoon", new Vector3(240f, 235f, 640f), 32f, shardMat);

            for (int i = 0; i < 24; i++)
            {
                float ang = (i / 24f) * Mathf.PI * 2f;
                float rad = 160f + (i % 4) * 95f;
                float h = 28f + (i % 5) * 14f;
                Vector3 bp = new Vector3(Mathf.Cos(ang) * rad, h, Mathf.Sin(ang) * rad);

                var shard = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                shard.name = $"DriftingHullShard_{i + 1:00}";
                DestroySafe(shard.GetComponent<Collider>());
                shard.transform.SetParent(skyHost.transform, false);
                shard.transform.position = bp;
                shard.transform.localScale = new Vector3(6.5f + (i % 3) * 3.0f, 1.8f, 9.2f + (i % 2) * 4.2f);
                shard.GetComponent<MeshRenderer>().sharedMaterial = shardMat;
                shard.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

                built.FloatingDebris.Add((shard.transform, bp, i * 0.63f, 2.2f + (i % 3) * 0.8f, 7f + (i % 4) * 3.5f));
            }
        }

        private static void BuildRiftSparkParticles(Transform root)
        {
            var go = new GameObject("Vfx_FendaDestrocos_RiftSparks");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0f, 8f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 9.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.56f);
            main.maxParticles = 360;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.26f, 0.88f, 1.00f, 0.90f),
                new Color(0.66f, 0.30f, 1.00f, 0.86f));
            var emission = ps.emission;
            emission.rateOverTime = 42f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(920f, 36f, 920f);

            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (ren != null)
            {
                var m = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_Fenda_RiftSparks", new Color(0.45f, 0.82f, 1.00f, 0.82f), additive: true);
                if (m != null) ren.sharedMaterial = m;
            }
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
                        var wall = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                        wall.name = "CruiserAirlock_EnergySeal";
                        wall.transform.SetParent(pop.RootObject.transform, false);
                        wall.transform.localPosition = new Vector3(0f, 4.6f, 0f);
                        wall.transform.localScale = new Vector3(38f, 9.4f, 1.4f);
                        wall.GetComponent<MeshRenderer>().sharedMaterial = BiomeVisualPolishUtility.CreateTranslucentEnergyBarrierMaterial(
                            "MAT_Fenda_AirlockSeal",
                            new Color(0.24f, 0.42f, 0.98f, 0.26f),
                            new Color(0.68f, 0.28f, 1.00f) * 0.95f);
                        built.CruiserAirlockShieldWall = wall;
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

        private static void CreateCylinderDeck(Transform parent, string name, Vector3 center, float radius, float height, Material deckMat, Material rimMat)
        {
            CreateEllipseDeck(parent, name, center, radius, radius, height, deckMat, rimMat);
        }

        private static void CreateCatwalk(Transform parent, string name, Vector3 start, Vector3 end, float width, Material deckMat, Material railMat)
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
