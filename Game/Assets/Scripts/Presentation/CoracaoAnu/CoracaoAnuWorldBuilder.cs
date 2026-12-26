using System;
using System.Collections.Generic;
using PlanetDiscover.Core.CoracaoAnu;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.CoracaoAnu
{
    public sealed class CoracaoAnuInteractableStation : MonoBehaviour, IWorldInteractable
    {
        public string SlotId = "";
        public CoracaoAnuInteractKind InteractKind;
        public string InteractRefId = "";
        public float SearchRadiusMeters = 5.0f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    public sealed class CoracaoAnuBuiltWorld
    {
        public GameObject WorldRoot;
        public OpenWorldTerrainBuildResult TerrainResult;
        public CoracaoAnuAssetLoadReport AssetReport;
        public EndlessHorizonVistaController HorizonVista;
        public PlanetaryHabitatRuntimeDirector HabitatDirector;
        public ProceduralFoliageCarpetController FoliageCarpet;
        public Transform ShrinesHost;
        public readonly List<CoracaoAnuInteractableStation> Interactables = new List<CoracaoAnuInteractableStation>();
        public readonly Dictionary<CoracaoAnuInteractKind, Renderer> VisionBeacons = new Dictionary<CoracaoAnuInteractKind, Renderer>();
        public readonly Dictionary<string, GameObject> ChestRoots = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, CheckpointMonolithVisual> Checkpoints = new Dictionary<string, CheckpointMonolithVisual>(StringComparer.OrdinalIgnoreCase);
        public readonly List<GameObject> TenHeroVisuals = new List<GameObject>();
        public GameObject ButterflyAltarRoot;
        public GameObject FreeWillNpcRoot;
    }

    /// <summary>
    /// Construtor 3D do <b>Capitulo X - Coracao Estilhacado de ANU</b> (1000m x 1000m):
    /// Nucleo Monumental da Borboleta Cosmica de 3 Asas sobre chunks PBR do abismo fraturado:
    /// Salao Fraturado dos 10 Herois (Sul), Bastiao da Guarnicao Orbital (SO), Canion da Noite Eterna (SE),
    /// Asa Dourada do Passado (Oeste/NO), Espinha do Presente Vivo (Centro), Asa Cristalina do Futuro (Leste/NE)
    /// e Trono da Convergencia de Malakor (Norte).
    /// </summary>
    public sealed class CoracaoAnuWorldBuilder
    {
        private readonly CoracaoAnuAssetSlotLoader _loader = new CoracaoAnuAssetSlotLoader();

        public CoracaoAnuBuiltWorld Build(Transform hostParent)
        {
            var result = new CoracaoAnuBuiltWorld();
            var root = new GameObject("CoracaoAnu_World3D");
            if (hostParent != null) root.transform.SetParent(hostParent, false);
            result.WorldRoot = root;

            ConfigureAtmosphereAndLighting(root.transform);
            result.HorizonVista = EndlessHorizonVistaController.Attach(
                root.transform,
                EndlessHorizonBiome.Phase10_CoracaoAnuFracturedHorizon,
                Vector3.zero,
                applySkybox: true,
                addSkyFillLight: true);

            result.TerrainResult = BuildCoracaoAnuSculptedTerrain(root.transform);

            BuildButterflyWingsAndArchitecture(root.transform);
            BuildGoldenPollenParticles(root.transform);

            result.FoliageCarpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                root.transform,
                GroundCarpetBiome.NoZeroQuantumMoss,
                new Bounds(Vector3.zero, new Vector3(1000f, 40f, 1000f)),
                (x, z) => CoracaoAnuWorldData.SampleWalkableFloorY(x, z, out _),
                isExcluded: (x, z) =>
                {
                    CoracaoAnuWorldData.SampleWalkableFloorY(x, z, out bool ok);
                    if (!ok) return true;
                    // Mantem a arena final de Malakor limpa para leitura de combate
                    float dx = x - CoracaoAnuWorldData.ArenaCenterX;
                    float dz = z - CoracaoAnuWorldData.ArenaCenterZ;
                    return dx * dx + dz * dz < (CoracaoAnuWorldData.ArenaRadius - 6f) * (CoracaoAnuWorldData.ArenaRadius - 6f);
                },
                maxTotalInstances: 22000);

            var slotsHost = new GameObject("CoracaoAnu_DropInAssets_3D");
            slotsHost.transform.SetParent(root.transform, false);
            result.AssetReport = _loader.PopulateSlots(slotsHost.transform, CoracaoAnuWorldData.GetWorldAssetSlots(), addColliders: true);

            var shrinesHost = new GameObject("CoracaoAnu_LoreShrines");
            shrinesHost.transform.SetParent(root.transform, false);
            result.ShrinesHost = shrinesHost.transform;

            result.HabitatDirector = root.AddComponent<PlanetaryHabitatRuntimeDirector>();

            SpawnTenHeroesInFracturedHall(root.transform, result);
            WireInteractablesAndLandmarks(result);
            CoracaoAnuRealisticDresser.EnsureDressed(result);
            return result;
        }

        private static OpenWorldTerrainBuildResult BuildCoracaoAnuSculptedTerrain(Transform root)
        {
            var terrainCfg = new BiomeTerrainMaterialConfig
            {
                MaterialName = "Mat_CoracaoAnu_AAA",
                LayerAlbedoPaths = new[]
                {
                    "Textures/PBR/ground_plaza",
                    "Textures/PBR/ground_terracotta",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock",
                    "Textures/PBR/ground_rock",
                    "Textures/PBR/ground_ice",
                    "Textures/PBR/mat_slate_armor"
                },
                LayerNormalPaths = new[]
                {
                    "Textures/PBR/ground_plaza_normal",
                    "Textures/PBR/ground_terracotta_normal",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock_normal",
                    "Textures/PBR/ground_rock_normal",
                    "Textures/PBR/ground_ice_normal",
                    "Textures/PBR/mat_slate_armor_normal"
                },
                LayerTints = new[]
                {
                    new Color(0.92f, 0.86f, 0.72f, 1f), // L0: Cosmic sovereign plaza
                    new Color(0.96f, 0.74f, 0.42f, 1f), // L1: Golden Past terracotta terraces
                    new Color(0.42f, 0.88f, 1.00f, 1f), // L2: Cyan Future crystal vein bedrock
                    new Color(0.48f, 0.46f, 0.56f, 1f), // L3: Steep cliff rock (triplanar)
                    new Color(0.76f, 0.90f, 1.00f, 1f), // L4: Mirror frost ice sheen
                    new Color(0.26f, 0.28f, 0.42f, 1f)  // L5: SE Eternal Canyon fractured slate
                },
                LayerScales = new[] { 16.0f, 13.0f, 11.0f, 14.0f, 12.0f, 12.0f },
                LayerSmoothness = new[] { 0.66f, 0.48f, 0.78f, 0.30f, 0.90f, 0.58f },
                EmissiveColor = new Color(0.84f, 0.82f, 0.58f, 1f),
                EmissiveIntensity = 1.32f,
                EmissivePulseSpeed = 1.35f,
                WetSmoothness = 0.94f,
                WetDarken = 0.22f,
                MacroStrength = 0.26f,
                HeightBlendContrast = 1.75f,
                TriplanarStartSlope = 0.34f,
                TriplanarSharpness = 4.2f,
                NormalStrength = 1.12f,
                SplatResolution = 512,
                WorldSizeMeters = CoracaoAnuWorldData.HalfExtentMeters * 2f
            };

            return PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                root,
                "CoracaoAnu_FracturedAbyss",
                sizeMeters: CoracaoAnuWorldData.HalfExtentMeters * 2f,
                sampleVisualY: CoracaoAnuTerrainSculptRules.SampleTerrainSculptedY,
                sampleSoil: CoracaoAnuTerrainSculptRules.ComputeSoilWeights,
                cfg: terrainCfg,
                chunksPerSide: 6,
                quadsPerChunk: 48,
                addMeshColliders: false);
        }

        private void ConfigureAtmosphereAndLighting(Transform root)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.14f, 0.12f, 0.22f, 1f);
            RenderSettings.fogDensity = 0.0012f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.36f, 0.56f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.38f, 0.26f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.14f, 0.22f, 1f);

            var sunGo = new GameObject("CoracaoAnu_GoldenLight");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = Quaternion.Euler(36f, -28f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.00f, 0.90f, 0.68f, 1f);
            sun.intensity = 1.65f;
            sun.shadows = LightShadows.Soft;

            AddPointLight(root, "Light_Hall", new Vector3(0f, 20f, -350f), new Color(1.00f, 0.86f, 0.42f), 4.2f, 125f);
            AddPointLight(root, "Light_Garrison", new Vector3(-300f, 22f, -240f), new Color(1.00f, 0.78f, 0.34f), 4.0f, 115f);
            AddPointLight(root, "Light_Canyon", new Vector3(300f, 22f, -240f), new Color(0.62f, 0.48f, 1.00f), 4.0f, 115f);
            AddPointLight(root, "Light_PastWing", new Vector3(-330f, 24f, 40f), new Color(1.00f, 0.82f, 0.32f), 4.4f, 135f);
            AddPointLight(root, "Light_PresentSpine", new Vector3(0f, 22f, 0f), new Color(0.86f, 0.50f, 1.00f), 4.2f, 125f);
            AddPointLight(root, "Light_FutureWing", new Vector3(330f, 24f, 40f), new Color(0.32f, 0.96f, 0.82f), 4.4f, 135f);
            AddPointLight(root, "Light_Throne", new Vector3(CoracaoAnuWorldData.ArenaCenterX, 28f, CoracaoAnuWorldData.ArenaCenterZ), new Color(1.00f, 0.74f, 0.34f), 5.0f, 145f);

            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "CoracaoAnu_PostVolume", BiomePostPreset.AureaNexo);
        }

        private void BuildButterflyWingsAndArchitecture(Transform root)
        {
            var host = new GameObject("CoracaoAnu_ButterflyArchitecture");
            host.transform.SetParent(root, false);

            var plazaMat = _loader.GetOrCreateMaterial(
                "AnuGoldenPlaza", new Color(0.84f, 0.78f, 0.66f, 1f), 0.35f, 0.60f, null, "Textures/PBR/ground_pbr_01_sovereign_plaza");
            var pastWingMat = _loader.GetOrCreateMaterial(
                "AnuPastGoldWing", new Color(0.92f, 0.76f, 0.42f, 1f), 0.48f, 0.68f, new Color(0.68f, 0.48f, 0.14f) * 0.25f, "Textures/PBR/ground_pbr_04_quartz_singing_sand");
            var futureWingMat = _loader.GetOrCreateMaterial(
                "AnuFutureCyanWing", new Color(0.38f, 0.78f, 0.94f, 1f), 0.32f, 0.82f, new Color(0.18f, 0.62f, 0.84f) * 0.42f, "Textures/PBR/ground_crystal");
            var umbralMat = _loader.GetOrCreateMaterial(
                "AnuUmbralCanyon", new Color(0.28f, 0.30f, 0.48f, 1f), 0.42f, 0.64f, new Color(0.28f, 0.20f, 0.56f) * 0.28f, "Textures/PBR/ground_pbr_03_crystal_vein_bedrock");
            var goldTrimMat = _loader.GetOrCreateMaterial(
                "AnuGoldTrim", new Color(1.00f, 0.82f, 0.30f, 1f), 0.75f, 0.82f, new Color(1.00f, 0.80f, 0.26f) * 1.4f);
            var cyanTrimMat = _loader.GetOrCreateMaterial(
                "AnuCyanTrim", new Color(0.30f, 0.94f, 1.00f, 1f), 0.45f, 0.88f, new Color(0.26f, 0.90f, 1.00f) * 1.4f);

            // 1) Sul - Salao Fraturado dos Dez
            CreatePlate(host.transform, "Deck_10a_FracturedHall", new Vector3(0f, -0.5f, -345f), new Vector3(224f, 1.0f, 200f), plazaMat, goldTrimMat);

            // 2) SO Bastiao da Guarnicao Orbital
            CreateBridge(host.transform, "Bridge_HallToGarrison", new Vector3(-102f, 0f, -290f), new Vector3(-245f, 1.6f, -240f), 52f, pastWingMat, goldTrimMat);
            CreateCylinderDeck(host.transform, "Deck_SO_OrbitalBastion", new Vector3(-300f, 0.6f, -240f), 96f, 2.0f, pastWingMat, goldTrimMat);

            // 3) SE Canion da Noite Eterna
            CreateBridge(host.transform, "Bridge_HallToCanyon", new Vector3(102f, 0f, -290f), new Vector3(245f, 1.6f, -240f), 52f, umbralMat, cyanTrimMat);
            CreateCylinderDeck(host.transform, "Deck_SE_EternalNightCanyon", new Vector3(300f, 0.6f, -240f), 96f, 2.0f, umbralMat, cyanTrimMat);

            // 4) Centro - Espinha do Presente Vivo
            CreateBridge(host.transform, "Spine_HallToPresent", new Vector3(0f, 0f, -245f), new Vector3(0f, 2.4f, -78f), 72f, plazaMat, goldTrimMat);
            CreatePlate(host.transform, "Deck_10b_PresentChamber", new Vector3(0f, 1.4f, 0f), new Vector3(176f, 2.0f, 160f), plazaMat, goldTrimMat);
            CreateBridge(host.transform, "Spine_PresentToThreshold", new Vector3(0f, 2.4f, 80f), new Vector3(0f, 4.4f, 164f), 72f, plazaMat, goldTrimMat);
            CreatePlate(host.transform, "Deck_10c_FreeWillThreshold", new Vector3(0f, 3.4f, 208f), new Vector3(168f, 2.0f, 88f), plazaMat, goldTrimMat);
            CreateBridge(host.transform, "Spine_ThresholdToThrone", new Vector3(0f, 4.4f, 252f), new Vector3(0f, 5.6f, 308f), 76f, plazaMat, goldTrimMat);

            // 5) Oeste/NO - Asa Esquerda Dourada do Passado
            CreateBridge(host.transform, "Bridge_BastionToPastWing", new Vector3(-305f, 1.6f, -155f), new Vector3(-325f, 3.2f, -75f), 60f, pastWingMat, goldTrimMat);
            CreateEllipseDeck(host.transform, "Wing_Left_GoldenPast", new Vector3(-330f, 2.2f, 40f), 118f, 138f, 2.0f, pastWingMat, goldTrimMat);
            CreateBridge(host.transform, "Bridge_PresentToPast", new Vector3(-84f, 2.4f, 18f), new Vector3(-225f, 3.2f, 28f), 52f, pastWingMat, goldTrimMat);
            CreateBridge(host.transform, "Bridge_PastToUpperLobe", new Vector3(-332f, 3.2f, 150f), new Vector3(-336f, 4.0f, 210f), 72f, pastWingMat, goldTrimMat);
            CreateCylinderDeck(host.transform, "Wing_Left_UpperLobe", new Vector3(-336f, 3.0f, 218f), 82f, 2.0f, pastWingMat, goldTrimMat);
            CreateBridge(host.transform, "Arc_PastToThrone", new Vector3(-280f, 4.0f, 265f), new Vector3(-54f, 5.6f, 345f), 52f, pastWingMat, goldTrimMat);

            // 6) Leste/NE - Asa Direita Cristalina-Ciana do Futuro
            CreateBridge(host.transform, "Bridge_CanyonToFutureWing", new Vector3(305f, 1.6f, -155f), new Vector3(325f, 3.2f, -75f), 60f, futureWingMat, cyanTrimMat);
            CreateEllipseDeck(host.transform, "Wing_Right_CrystalFuture", new Vector3(330f, 2.2f, 40f), 118f, 138f, 2.0f, futureWingMat, cyanTrimMat);
            CreateBridge(host.transform, "Bridge_PresentToFuture", new Vector3(84f, 2.4f, 18f), new Vector3(225f, 3.2f, 28f), 52f, futureWingMat, cyanTrimMat);
            CreateBridge(host.transform, "Bridge_FutureToUpperLobe", new Vector3(332f, 3.2f, 150f), new Vector3(336f, 4.0f, 210f), 72f, futureWingMat, cyanTrimMat);
            CreateCylinderDeck(host.transform, "Wing_Right_UpperLobe", new Vector3(336f, 3.0f, 218f), 82f, 2.0f, futureWingMat, cyanTrimMat);
            CreateBridge(host.transform, "Arc_FutureToThrone", new Vector3(280f, 4.0f, 265f), new Vector3(54f, 5.6f, 345f), 52f, futureWingMat, cyanTrimMat);

            // 7) Norte - Arena Circular do Trono da Convergencia
            CreateCylinderDeck(host.transform, "Deck_10d_ConvergenceThrone", new Vector3(CoracaoAnuWorldData.ArenaCenterX, 4.6f, CoracaoAnuWorldData.ArenaCenterZ), CoracaoAnuWorldData.ArenaRadius, 2.0f, plazaMat, goldTrimMat);
        }

        private void SpawnTenHeroesInFracturedHall(Transform root, CoracaoAnuBuiltWorld built)
        {
            var host = new GameObject("CoracaoAnu_TenUnitedHeroes");
            host.transform.SetParent(root, false);
            var heroes = CoracaoAnuWorldData.GetTenHeroesAssemblyPositions();
            for (int i = 0; i < heroes.Count; i++)
            {
                var h = heroes[i];
                float y = CoracaoAnuWorldData.SampleWalkableFloorY(h.X, h.Z, out _);
                var go = _loader.SpawnStandaloneModel(
                    host.transform, "HeroAssembly_" + h.HeroId, h.ModelPath, new Vector3(h.X, y, h.Z), h.Yaw, 1.85f);
                built.TenHeroVisuals.Add(go);
            }
        }

        private static void BuildGoldenPollenParticles(Transform root)
        {
            var go = new GameObject("Vfx_CoracaoAnu_GoldenButterflyPollen");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0f, 12f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.72f);
            main.maxParticles = 420;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.88f, 0.36f, 0.92f),
                new Color(0.84f, 0.62f, 1.00f, 0.85f));
            var em = ps.emission;
            em.rateOverTime = 54f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(920f, 36f, 920f);
            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (ren != null)
            {
                var m = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_Anu_Pollen", new Color(1.00f, 0.88f, 0.42f, 0.85f), additive: true);
                if (m != null) ren.sharedMaterial = m;
            }
        }

        private void WireInteractablesAndLandmarks(CoracaoAnuBuiltWorld built)
        {
            if (built?.AssetReport == null) return;
            for (int i = 0; i < built.AssetReport.Slots.Count; i++)
            {
                var pop = built.AssetReport.Slots[i];
                var spec = pop.Spec;
                if (spec == null || pop.RootObject == null) continue;

                if (spec.IsInteractable)
                {
                    var st = pop.RootObject.AddComponent<CoracaoAnuInteractableStation>();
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
                    case CoracaoAnuInteractKind.Checkpoint:
                        var cp = pop.RootObject.GetComponentInChildren<CheckpointMonolithVisual>(true);
                        if (cp != null && !string.IsNullOrEmpty(spec.InteractRefId))
                            built.Checkpoints[spec.InteractRefId] = cp;
                        break;

                    case CoracaoAnuInteractKind.VisionPastChamber:
                    case CoracaoAnuInteractKind.VisionPresentChamber:
                    case CoracaoAnuInteractKind.VisionFutureChamber:
                    {
                        var orb = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
                        orb.name = "VisionBeacon";
                        DestroySafe(orb.GetComponent<Collider>());
                        orb.transform.SetParent(pop.RootObject.transform, false);
                        orb.transform.localPosition = new Vector3(0f, 5.8f, 0f);
                        orb.transform.localScale = Vector3.one * 0.95f;
                        var mr = orb.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = new Material(_loader.GetOrCreateMaterial(
                            "VisionDormant_" + spec.SlotId,
                            new Color(0.72f, 0.36f, 1.00f), 0.1f, 0.9f, new Color(0.68f, 0.28f, 1.00f) * 2.4f));
                        built.VisionBeacons[spec.InteractKind] = mr;
                        PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                            pop.RootObject, EtherealMistTheme.TemporalAmethyst, 1.15f, 0.92f);
                        break;
                    }

                    case CoracaoAnuInteractKind.TreasureChest:
                    case CoracaoAnuInteractKind.SuperChest:
                        if (!string.IsNullOrEmpty(spec.InteractRefId))
                            built.ChestRoots[spec.InteractRefId] = pop.RootObject;
                        break;

                    case CoracaoAnuInteractKind.FreeWillDilemma:
                        built.FreeWillNpcRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "FreeWillGlow", new Vector3(0f, 3.0f, 0f), new Color(1.00f, 0.88f, 0.44f), 3.6f, 22f);
                        break;

                    case CoracaoAnuInteractKind.ButterflyMonumentAltar:
                        built.ButterflyAltarRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "ButterflyGlow", new Vector3(0f, 3.0f, 0f), new Color(1.00f, 0.90f, 0.46f), 4.8f, 32f);
                        PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                            pop.RootObject, EtherealMistTheme.SolarGoldRelic, 1.35f, 1.0f);
                        break;
                }
            }
        }

        private static void CreatePlate(Transform parent, string name, Vector3 center, Vector3 size, Material deckMat, Material trimMat)
        {
            var plate = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            plate.name = name;
            plate.transform.SetParent(parent, false);
            plate.transform.position = center;
            plate.transform.localScale = size;
            plate.GetComponent<MeshRenderer>().sharedMaterial = deckMat;
            plate.GetComponent<MeshRenderer>().receiveShadows = true;

            var trim = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            trim.name = name + "_GoldTrim";
            DestroySafe(trim.GetComponent<Collider>());
            trim.transform.SetParent(parent, false);
            trim.transform.position = center + new Vector3(0f, size.y * 0.5f + 0.04f, size.z * 0.5f - 0.4f);
            trim.transform.localScale = new Vector3(size.x, 0.08f, 0.85f);
            trim.GetComponent<MeshRenderer>().sharedMaterial = trimMat;
        }

        private static void CreateCylinderDeck(Transform parent, string name, Vector3 center, float radius, float height, Material deckMat, Material rimMat)
        {
            CreateEllipseDeck(parent, name, center, radius, radius, height, deckMat, rimMat);
        }

        private static void CreateEllipseDeck(Transform parent, string name, Vector3 center, float radiusX, float radiusZ, float height, Material deckMat, Material rimMat)
        {
            var cyl = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            cyl.name = name;
            cyl.transform.SetParent(parent, false);
            cyl.transform.position = center;
            cyl.transform.localScale = new Vector3(radiusX * 2f, height * 0.5f, radiusZ * 2f);
            cyl.GetComponent<MeshRenderer>().sharedMaterial = deckMat;
            cyl.GetComponent<MeshRenderer>().receiveShadows = true;

            var rim = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            rim.name = name + "_Rim";
            DestroySafe(rim.GetComponent<Collider>());
            rim.transform.SetParent(parent, false);
            rim.transform.position = center - new Vector3(0f, 0.05f, 0f);
            rim.transform.localScale = new Vector3(radiusX * 2.03f, height * 0.48f, radiusZ * 2.03f);
            rim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;
        }

        private static void CreateBridge(Transform parent, string name, Vector3 start, Vector3 end, float width, Material deckMat, Material trimMat)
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
            deck.transform.localScale = new Vector3(width, 1.0f, len + 2.4f);
            deck.GetComponent<MeshRenderer>().sharedMaterial = deckMat;

            for (int side = -1; side <= 1; side += 2)
            {
                var rail = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                rail.name = $"{name}_Rail{(side < 0 ? "L" : "R")}";
                DestroySafe(rail.GetComponent<Collider>());
                rail.transform.SetParent(deck.transform, false);
                rail.transform.localPosition = new Vector3(side * 0.48f, 0.72f, 0f);
                rail.transform.localScale = new Vector3(0.025f, 0.75f, 1.0f);
                rail.GetComponent<MeshRenderer>().sharedMaterial = trimMat;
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
