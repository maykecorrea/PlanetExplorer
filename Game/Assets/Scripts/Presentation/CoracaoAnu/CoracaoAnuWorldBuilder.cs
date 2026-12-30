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
    /// Construtor 3D do <b>Capitulo X - Coracao Estilhacado de ANU</b> (2000m x 2000m desktop):
    /// Nucleo Monumental da Borboleta Cosmica de 3 Asas (+/-480m) sobre chunks PBR 10x10 do abismo fraturado,
    /// cercado pelo Anel do Terraco Astral Externo (R = 460..920m), 4 calcadas astrais (N/S/L/O ate +/-980m)
    /// e borda luminosa perimetral (R = 940..1000m):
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

            float worldSpan = CoracaoAnuWorldData.HalfExtentMeters * 2f;
            result.FoliageCarpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                root.transform,
                GroundCarpetBiome.NoZeroQuantumMoss,
                new Bounds(Vector3.zero, new Vector3(worldSpan, 60f, worldSpan)),
                (x, z) => CoracaoAnuWorldData.SampleWalkableFloorY(x, z, out _),
                isExcluded: (x, z) =>
                {
                    CoracaoAnuWorldData.SampleWalkableFloorY(x, z, out bool ok);
                    if (!ok) return true;
                    // Mantem as 4 calcadas astrais (N/S/L/O) livres de musgo
                    if (Mathf.Abs(x) < CoracaoAnuWorldData.OuterCausewayHalfWidth + 6f && Mathf.Abs(z) > 432f) return true;
                    if (Mathf.Abs(z - 40f) < CoracaoAnuWorldData.OuterCausewayHalfWidth + 6f && Mathf.Abs(x) > 432f) return true;
                    // Mantem a arena final de Malakor e apse do trono limpos
                    float dx = x - CoracaoAnuWorldData.ArenaCenterX;
                    float dz = z - CoracaoAnuWorldData.ArenaCenterZ;
                    if (dx * dx + dz * dz < (CoracaoAnuWorldData.ArenaRadius + 16f) * (CoracaoAnuWorldData.ArenaRadius + 16f)) return true;
                    if (z >= 300f && Mathf.Abs(x) < 120f) return true;
                    // Exclui decks de marmore dourado (Salao, Espinha, Presente, Limiar), Asa Dourada do Passado e Bastiao SO
                    if (Mathf.Abs(x) < 118f && z >= -455f && z <= -240f) return true;
                    if (Mathf.Abs(x) < 92f && z >= -252f && z <= 316f) return true;
                    if (x < -90f) return true;
                    // Mantem musgo quantico roxo/ciano nas bordas externas compativeis (Canion SE, Asa Cristalina do Futuro e Anel Astral Leste)
                    float cdx = x - 300f;
                    float cdz = z + 240f;
                    float cDistSq = cdx * cdx + cdz * cdz;
                    bool onCanyonRim = cDistSq >= 44f * 44f && cDistSq <= 95f * 95f;
                    float fex = (x - 330f) / 118f;
                    float fez = (z - 40f) / 138f;
                    float fEll = fex * fex + fez * fez;
                    bool onFutureWingRim = fEll >= 0.42f && fEll <= 0.98f;
                    float ldx = x - 336f;
                    float ldz = z - 218f;
                    float lDistSq = ldx * ldx + ldz * ldz;
                    bool onFutureLobeRim = lDistSq >= 44f * 44f && lDistSq <= 81f * 81f;
                    float originDistSq = x * x + z * z;
                    bool onOuterEastAstralRing = x > 85f && originDistSq >= 478f * 478f && originDistSq <= 905f * 905f;
                    return !(onCanyonRim || onFutureWingRim || onFutureLobeRim || onOuterEastAstralRing);
                },
                maxTotalInstances: 48000);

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
                SplatResolution = 1024,
                WorldSizeMeters = CoracaoAnuWorldData.HalfExtentMeters * 2f
            };

            return PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                root,
                "CoracaoAnu_FracturedAbyss",
                sizeMeters: CoracaoAnuWorldData.HalfExtentMeters * 2f,
                sampleVisualY: CoracaoAnuTerrainSculptRules.SampleTerrainSculptedY,
                sampleSoil: CoracaoAnuTerrainSculptRules.ComputeSoilWeights,
                cfg: terrainCfg,
                chunksPerSide: 10,
                quadsPerChunk: 48,
                addMeshColliders: false);
        }

        private void ConfigureAtmosphereAndLighting(Transform root)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.14f, 0.12f, 0.22f, 1f);
            RenderSettings.fogDensity = 0.00065f;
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
            AddPointLight(root, "Light_OuterSouth", new Vector3(0f, 32f, -720f), new Color(1.00f, 0.84f, 0.44f), 2.8f, 220f);
            AddPointLight(root, "Light_OuterNorth", new Vector3(0f, 32f, 720f), new Color(0.92f, 0.76f, 1.00f), 2.8f, 220f);
            AddPointLight(root, "Light_OuterWest", new Vector3(-720f, 32f, 40f), new Color(1.00f, 0.80f, 0.34f), 3.0f, 230f);
            AddPointLight(root, "Light_OuterEast", new Vector3(720f, 32f, 40f), new Color(0.30f, 0.94f, 0.96f), 3.0f, 230f);

            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "CoracaoAnu_PostVolume", BiomePostPreset.CoracaoAnu);
        }

        private void BuildButterflyWingsAndArchitecture(Transform root)
        {
            var host = new GameObject("CoracaoAnu_ButterflyArchitecture");
            host.transform.SetParent(root, false);

            var plazaMat = _loader.GetOrCreateMaterial(
                "AnuGoldenPlaza", new Color(0.84f, 0.78f, 0.66f, 1f), 0.32f, 0.56f, null, "Textures/PBR/ground_pbr_01_sovereign_plaza", "Textures/PBR/ground_pbr_01_sovereign_plaza_normal", bumpScale: 1.05f);
            var pastWingMat = _loader.GetOrCreateMaterial(
                "AnuPastGoldWing", new Color(0.92f, 0.76f, 0.42f, 1f), 0.42f, 0.60f, new Color(0.68f, 0.48f, 0.14f) * 0.22f, "Textures/PBR/ground_pbr_04_quartz_singing_sand", "Textures/PBR/ground_pbr_04_quartz_singing_sand_normal", bumpScale: 1.0f);
            var futureWingMat = _loader.GetOrCreateMaterial(
                "AnuFutureCyanWing", new Color(0.38f, 0.78f, 0.94f, 1f), 0.30f, 0.78f, new Color(0.18f, 0.62f, 0.84f) * 0.38f, "Textures/PBR/ground_crystal", "Textures/PBR/ground_crystal_normal", bumpScale: 1.08f);
            var umbralMat = _loader.GetOrCreateMaterial(
                "AnuUmbralCanyon", new Color(0.28f, 0.30f, 0.48f, 1f), 0.38f, 0.58f, new Color(0.28f, 0.20f, 0.56f) * 0.25f, "Textures/PBR/ground_pbr_03_crystal_vein_bedrock", "Textures/PBR/ground_pbr_03_crystal_vein_bedrock_normal", bumpScale: 1.12f);
            var goldTrimMat = _loader.GetOrCreateMaterial(
                "AnuGoldTrim", new Color(1.00f, 0.82f, 0.30f, 1f), 0.78f, 0.82f, new Color(1.00f, 0.80f, 0.26f) * 1.25f);
            var cyanTrimMat = _loader.GetOrCreateMaterial(
                "AnuCyanTrim", new Color(0.30f, 0.94f, 1.00f, 1f), 0.45f, 0.86f, new Color(0.26f, 0.90f, 1.00f) * 1.25f);
            var pierMat = _loader.GetOrCreateMaterial(
                "AnuAbyssButtressPier", new Color(0.26f, 0.24f, 0.32f, 1f), 0.22f, 0.36f, null, "Textures/PBR/ground_rock", "Textures/PBR/ground_rock_normal", new Vector2(2f, 6f), 1.15f);

            // 1) Sul - Salao Fraturado dos Dez
            CreatePlate(host.transform, "Deck_10a_FracturedHall", new Vector3(0f, -0.5f, -345f), new Vector3(224f, 1.0f, 200f), plazaMat, goldTrimMat, pierMat);

            // 2) SO Bastiao da Guarnicao Orbital
            CreateBridge(host.transform, "Bridge_HallToGarrison", new Vector3(-102f, 0f, -290f), new Vector3(-245f, 1.6f, -240f), 52f, pastWingMat, goldTrimMat, pierMat);
            CreateCylinderDeck(host.transform, "Deck_SO_OrbitalBastion", new Vector3(-300f, 0.6f, -240f), 96f, 2.0f, pastWingMat, goldTrimMat, pierMat);

            // 3) SE Canion da Noite Eterna
            CreateBridge(host.transform, "Bridge_HallToCanyon", new Vector3(102f, 0f, -290f), new Vector3(245f, 1.6f, -240f), 52f, umbralMat, cyanTrimMat, pierMat);
            CreateCylinderDeck(host.transform, "Deck_SE_EternalNightCanyon", new Vector3(300f, 0.6f, -240f), 96f, 2.0f, umbralMat, cyanTrimMat, pierMat);

            // 4) Centro - Espinha do Presente Vivo
            CreateBridge(host.transform, "Spine_HallToPresent", new Vector3(0f, 0f, -245f), new Vector3(0f, 2.4f, -78f), 72f, plazaMat, goldTrimMat, pierMat);
            CreatePlate(host.transform, "Deck_10b_PresentChamber", new Vector3(0f, 1.4f, 0f), new Vector3(176f, 2.0f, 160f), plazaMat, goldTrimMat, pierMat);
            CreateBridge(host.transform, "Spine_PresentToThreshold", new Vector3(0f, 2.4f, 80f), new Vector3(0f, 4.4f, 164f), 72f, plazaMat, goldTrimMat, pierMat);
            CreatePlate(host.transform, "Deck_10c_FreeWillThreshold", new Vector3(0f, 3.4f, 208f), new Vector3(168f, 2.0f, 88f), plazaMat, goldTrimMat, pierMat);
            CreateBridge(host.transform, "Spine_ThresholdToThrone", new Vector3(0f, 4.4f, 252f), new Vector3(0f, 5.6f, 308f), 76f, plazaMat, goldTrimMat, pierMat);

            // 5) Oeste/NO - Asa Esquerda Dourada do Passado
            CreateBridge(host.transform, "Bridge_BastionToPastWing", new Vector3(-305f, 1.6f, -155f), new Vector3(-325f, 3.2f, -75f), 60f, pastWingMat, goldTrimMat, pierMat);
            CreateEllipseDeck(host.transform, "Wing_Left_GoldenPast", new Vector3(-330f, 2.2f, 40f), 118f, 138f, 2.0f, pastWingMat, goldTrimMat, pierMat);
            CreateBridge(host.transform, "Bridge_PresentToPast", new Vector3(-84f, 2.4f, 18f), new Vector3(-225f, 3.2f, 28f), 52f, pastWingMat, goldTrimMat, pierMat);
            CreateBridge(host.transform, "Bridge_PastToUpperLobe", new Vector3(-332f, 3.2f, 150f), new Vector3(-336f, 4.0f, 210f), 72f, pastWingMat, goldTrimMat, pierMat);
            CreateCylinderDeck(host.transform, "Wing_Left_UpperLobe", new Vector3(-336f, 3.0f, 218f), 82f, 2.0f, pastWingMat, goldTrimMat, pierMat);
            CreateBridge(host.transform, "Arc_PastToThrone", new Vector3(-280f, 4.0f, 265f), new Vector3(-54f, 5.6f, 345f), 52f, pastWingMat, goldTrimMat, pierMat);

            // 6) Leste/NE - Asa Direita Cristalina-Ciana do Futuro
            CreateBridge(host.transform, "Bridge_CanyonToFutureWing", new Vector3(305f, 1.6f, -155f), new Vector3(325f, 3.2f, -75f), 60f, futureWingMat, cyanTrimMat, pierMat);
            CreateEllipseDeck(host.transform, "Wing_Right_CrystalFuture", new Vector3(330f, 2.2f, 40f), 118f, 138f, 2.0f, futureWingMat, cyanTrimMat, pierMat);
            CreateBridge(host.transform, "Bridge_PresentToFuture", new Vector3(84f, 2.4f, 18f), new Vector3(225f, 3.2f, 28f), 52f, futureWingMat, cyanTrimMat, pierMat);
            CreateBridge(host.transform, "Bridge_FutureToUpperLobe", new Vector3(332f, 3.2f, 150f), new Vector3(336f, 4.0f, 210f), 72f, futureWingMat, cyanTrimMat, pierMat);
            CreateCylinderDeck(host.transform, "Wing_Right_UpperLobe", new Vector3(336f, 3.0f, 218f), 82f, 2.0f, futureWingMat, cyanTrimMat, pierMat);
            CreateBridge(host.transform, "Arc_FutureToThrone", new Vector3(280f, 4.0f, 265f), new Vector3(54f, 5.6f, 345f), 52f, futureWingMat, cyanTrimMat, pierMat);

            // 7) Norte - Arena Circular do Trono da Convergencia + Terraco dos Monumentos (R=76m) + Apse Norte cobrindo (0,436)
            CreateCylinderDeck(host.transform, "Deck_10d_ConvergenceThrone", new Vector3(CoracaoAnuWorldData.ArenaCenterX, 4.6f, CoracaoAnuWorldData.ArenaCenterZ), CoracaoAnuWorldData.ArenaRadius, 2.0f, plazaMat, goldTrimMat, pierMat);
            CreateCylinderDeck(host.transform, "Deck_10d_ThroneOuterTerrace", new Vector3(CoracaoAnuWorldData.ArenaCenterX, 4.55f, CoracaoAnuWorldData.ArenaCenterZ), 76f, 2.0f, pastWingMat, goldTrimMat, pierMat, addCollider: false);
            CreateEllipseDeck(host.transform, "Deck_10d_ThroneApse", new Vector3(CoracaoAnuWorldData.ArenaCenterX, 4.58f, CoracaoAnuWorldData.ArenaCenterZ + 52f), 58f, 40f, 2.0f, plazaMat, goldTrimMat, pierMat);

            // 8) 4 Calcadas Astrais Largas (N/S/L/O ate +/-980m) + Borda Luminosa Perimetral (R = 940..1000m)
            BuildOuterAstralCausewaysAndPerimeterRim(host.transform, plazaMat, pastWingMat, futureWingMat, goldTrimMat, cyanTrimMat, pierMat);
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
            // Espinha central + calcadas N/S: poeira dourada/ametista da Borboleta Cosmica
            SpawnAmbientMotes(
                root,
                "Vfx_CoracaoAnu_GoldenButterflyPollen",
                new Vector3(0f, 14f, 0f),
                new Vector3(560f, 44f, 1840f),
                new Color(1.00f, 0.88f, 0.36f, 0.85f),
                new Color(0.84f, 0.62f, 1.00f, 0.78f),
                new Color(1.00f, 0.88f, 0.42f, 0.78f),
                maxParticles: 420, rateOverTime: 48f,
                minSize: 0.24f, maxSize: 0.56f, minSpeed: 0.5f, maxSpeed: 1.5f);

            // Asa Dourada do Passado + Terraco Astral Oeste: poeira solar dourada quente e serena
            SpawnAmbientMotes(
                root,
                "Vfx_CoracaoAnu_PastGoldDust",
                new Vector3(-560f, 14f, 40f),
                new Vector3(760f, 40f, 1180f),
                new Color(1.00f, 0.82f, 0.28f, 0.92f),
                new Color(0.98f, 0.62f, 0.18f, 0.80f),
                new Color(1.00f, 0.80f, 0.32f, 0.86f),
                maxParticles: 540, rateOverTime: 64f,
                minSize: 0.26f, maxSize: 0.68f, minSpeed: 0.4f, maxSpeed: 1.4f);

            // Asa Cristalina do Futuro + Terraco Astral Leste: faiscas prismaticas frias ciano/indigo
            SpawnAmbientMotes(
                root,
                "Vfx_CoracaoAnu_FuturePrismSparks",
                new Vector3(560f, 14f, 40f),
                new Vector3(760f, 40f, 1180f),
                new Color(0.24f, 0.96f, 1.00f, 0.92f),
                new Color(0.62f, 0.70f, 1.00f, 0.86f),
                new Color(0.32f, 0.96f, 1.00f, 0.90f),
                maxParticles: 540, rateOverTime: 64f,
                minSize: 0.18f, maxSize: 0.48f, minSpeed: 1.0f, maxSpeed: 2.6f);
        }

        private static void SpawnAmbientMotes(
            Transform root, string name, Vector3 pos, Vector3 boxScale,
            Color colA, Color colB, Color matTint,
            int maxParticles, float rateOverTime,
            float minSize, float maxSize, float minSpeed, float maxSpeed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 10.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.maxParticles = maxParticles;
            main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
            var em = ps.emission;
            em.rateOverTime = rateOverTime;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxScale;
            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (ren != null)
            {
                var m = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_" + name, matTint, additive: true);
                if (m != null) ren.sharedMaterial = m;
                ren.shadowCastingMode = ShadowCastingMode.Off;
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

        private const float DeckMetersPerTile = 4.0f;

        private static Material CreateWorldTiledDeckMaterial(Material baseMat, string deckName, float widthMeters, float lengthMeters)
        {
            if (baseMat == null) return null;
            var mat = new Material(baseMat)
            {
                name = $"{baseMat.name}_{deckName}_Tiled"
            };
            Vector2 tileScale = new Vector2(
                Mathf.Max(1f, widthMeters / DeckMetersPerTile),
                Mathf.Max(1f, lengthMeters / DeckMetersPerTile));
            if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", tileScale);
            if (mat.HasProperty("_MainTex")) mat.SetTextureScale("_MainTex", tileScale);
            if (mat.HasProperty("_BumpMap")) mat.SetTextureScale("_BumpMap", tileScale);
            return mat;
        }

        private static void SpawnTaperedButtressPier(Transform parent, string name, float x, float z, float topY, float topRadius, Material pierMat, Material trimMat)
        {
            float baseY = CoracaoAnuWorldData.SampleAbyssFloorY(x, z) - 4.0f;
            float height = Mathf.Max(3.0f, topY - baseY);

            // Tapered 2-tier column: wider capital collar at deck underside + deep rock shaft + flared foot
            var shaft = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            shaft.name = name;
            DestroySafe(shaft.GetComponent<Collider>());
            shaft.transform.SetParent(parent, false);
            shaft.transform.position = new Vector3(x, baseY + height * 0.5f, z);
            shaft.transform.localScale = new Vector3(topRadius * 1.35f, height * 0.5f, topRadius * 1.35f);
            shaft.GetComponent<MeshRenderer>().sharedMaterial = pierMat;

            var capital = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            capital.name = name + "_Capital";
            DestroySafe(capital.GetComponent<Collider>());
            capital.transform.SetParent(parent, false);
            capital.transform.position = new Vector3(x, topY - 1.1f, z);
            capital.transform.localScale = new Vector3(topRadius * 2.1f, 1.1f, topRadius * 2.1f);
            capital.GetComponent<MeshRenderer>().sharedMaterial = pierMat;

            var collar = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            collar.name = name + "_Trim";
            DestroySafe(collar.GetComponent<Collider>());
            collar.transform.SetParent(parent, false);
            collar.transform.position = new Vector3(x, topY - 2.35f, z);
            collar.transform.localScale = new Vector3(topRadius * 1.65f, 0.22f, topRadius * 1.65f);
            collar.GetComponent<MeshRenderer>().sharedMaterial = trimMat;
        }

        private static void CreatePlate(Transform parent, string name, Vector3 center, Vector3 size, Material deckMat, Material trimMat, Material pierMat)
        {
            var tiledMat = CreateWorldTiledDeckMaterial(deckMat, name, size.x, size.z);
            var plate = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            plate.name = name;
            plate.transform.SetParent(parent, false);
            plate.transform.position = center;
            plate.transform.localScale = size;
            var pmr = plate.GetComponent<MeshRenderer>();
            pmr.sharedMaterial = tiledMat;
            pmr.receiveShadows = true;

            float topY = center.y + size.y * 0.5f;
            float bottomY = center.y - size.y * 0.5f;
            float trimH = 0.12f;
            float trimW = 0.90f;

            // 4-edge perimeter cornice trims (+Z, -Z, +X, -X)
            Vector3[] trimOffsets =
            {
                new Vector3(0f, topY - center.y + trimH * 0.5f, size.z * 0.5f - trimW * 0.45f),
                new Vector3(0f, topY - center.y + trimH * 0.5f, -size.z * 0.5f + trimW * 0.45f),
                new Vector3(size.x * 0.5f - trimW * 0.45f, topY - center.y + trimH * 0.5f, 0f),
                new Vector3(-size.x * 0.5f + trimW * 0.45f, topY - center.y + trimH * 0.5f, 0f)
            };
            Vector3[] trimScales =
            {
                new Vector3(size.x + 0.4f, trimH, trimW),
                new Vector3(size.x + 0.4f, trimH, trimW),
                new Vector3(trimW, trimH, size.z + 0.4f),
                new Vector3(trimW, trimH, size.z + 0.4f)
            };
            string[] trimLabels = { "N", "S", "E", "W" };
            for (int i = 0; i < 4; i++)
            {
                var trim = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                trim.name = $"{name}_Trim_{trimLabels[i]}";
                DestroySafe(trim.GetComponent<Collider>());
                trim.transform.SetParent(parent, false);
                trim.transform.position = center + trimOffsets[i];
                trim.transform.localScale = trimScales[i];
                trim.GetComponent<MeshRenderer>().sharedMaterial = trimMat;
            }

            // Underside stepped structural skirt anchoring plate silhouette
            var skirt = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            skirt.name = name + "_UnderSkirt";
            DestroySafe(skirt.GetComponent<Collider>());
            skirt.transform.SetParent(parent, false);
            skirt.transform.position = new Vector3(center.x, bottomY - 1.35f, center.z);
            skirt.transform.localScale = new Vector3(size.x * 0.96f, 2.7f, size.z * 0.96f);
            skirt.GetComponent<MeshRenderer>().sharedMaterial = pierMat;

            // Corner & center tapered buttress piers anchored into the abyss terrain
            float ox = size.x * 0.36f;
            float oz = size.z * 0.36f;
            float pierR = Mathf.Clamp(Mathf.Min(size.x, size.z) * 0.045f, 3.8f, 7.5f);
            SpawnTaperedButtressPier(parent, name + "_PierNW", center.x - ox, center.z + oz, bottomY, pierR, pierMat, trimMat);
            SpawnTaperedButtressPier(parent, name + "_PierNE", center.x + ox, center.z + oz, bottomY, pierR, pierMat, trimMat);
            SpawnTaperedButtressPier(parent, name + "_PierSW", center.x - ox, center.z - oz, bottomY, pierR, pierMat, trimMat);
            SpawnTaperedButtressPier(parent, name + "_PierSE", center.x + ox, center.z - oz, bottomY, pierR, pierMat, trimMat);
            SpawnTaperedButtressPier(parent, name + "_PierCore", center.x, center.z, bottomY, pierR * 1.45f, pierMat, trimMat);
        }

        private static void CreateCylinderDeck(Transform parent, string name, Vector3 center, float radius, float height, Material deckMat, Material rimMat, Material pierMat, bool addCollider = true)
        {
            CreateEllipseDeck(parent, name, center, radius, radius, height, deckMat, rimMat, pierMat, addCollider);
        }

        private static void CreateEllipseDeck(Transform parent, string name, Vector3 center, float radiusX, float radiusZ, float height, Material deckMat, Material rimMat, Material pierMat, bool addCollider = true)
        {
            var tiledMat = CreateWorldTiledDeckMaterial(deckMat, name, radiusX * 2f, radiusZ * 2f);
            var cyl = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            cyl.name = name;
            if (!addCollider) DestroySafe(cyl.GetComponent<Collider>());
            cyl.transform.SetParent(parent, false);
            cyl.transform.position = center;
            cyl.transform.localScale = new Vector3(radiusX * 2f, height * 0.5f, radiusZ * 2f);
            var cmr = cyl.GetComponent<MeshRenderer>();
            cmr.sharedMaterial = tiledMat;
            cmr.receiveShadows = true;

            var rim = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            rim.name = name + "_Rim";
            DestroySafe(rim.GetComponent<Collider>());
            rim.transform.SetParent(parent, false);
            rim.transform.position = center - new Vector3(0f, 0.05f, 0f);
            rim.transform.localScale = new Vector3(radiusX * 2.03f, height * 0.48f, radiusZ * 2.03f);
            rim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;

            float bottomY = center.y - height * 0.5f;

            // Tapered under-deck drum skirt
            var skirt = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            skirt.name = name + "_UnderSkirt";
            DestroySafe(skirt.GetComponent<Collider>());
            skirt.transform.SetParent(parent, false);
            skirt.transform.position = new Vector3(center.x, bottomY - 1.55f, center.z);
            skirt.transform.localScale = new Vector3(radiusX * 1.88f, 1.55f, radiusZ * 1.88f);
            skirt.GetComponent<MeshRenderer>().sharedMaterial = pierMat;

            // Central keel + radial tapered buttress piers anchored to abyss floor
            float minR = Mathf.Min(radiusX, radiusZ);
            float pierR = Mathf.Clamp(minR * 0.068f, 3.6f, 7.2f);
            SpawnTaperedButtressPier(parent, name + "_PierCore", center.x, center.z, bottomY, pierR * 1.65f, pierMat, rimMat);

            int ringPiers = minR >= 85f ? 8 : 6;
            for (int i = 0; i < ringPiers; i++)
            {
                float ang = (i / (float)ringPiers) * Mathf.PI * 2f;
                float px = center.x + Mathf.Cos(ang) * radiusX * 0.72f;
                float pz = center.z + Mathf.Sin(ang) * radiusZ * 0.72f;
                SpawnTaperedButtressPier(parent, $"{name}_Pier_{i:00}", px, pz, bottomY, pierR, pierMat, rimMat);
            }
        }

        private static void CreateBridge(Transform parent, string name, Vector3 start, Vector3 end, float width, Material deckMat, Material trimMat, Material pierMat)
        {
            Vector3 delta = end - start;
            float len = delta.magnitude;
            if (len < 0.1f) return;
            float bridgeLen = len + 2.4f;
            var tiledMat = CreateWorldTiledDeckMaterial(deckMat, name, width, bridgeLen);

            Vector3 mid = (start + end) * 0.5f - new Vector3(0f, 0.5f, 0f);
            Quaternion rot = Quaternion.LookRotation(delta.normalized, Vector3.up);
            var deck = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            deck.name = name;
            deck.transform.SetParent(parent, false);
            deck.transform.SetPositionAndRotation(mid, rot);
            deck.transform.localScale = new Vector3(width, 1.0f, bridgeLen);
            var dmr = deck.GetComponent<MeshRenderer>();
            dmr.sharedMaterial = tiledMat;
            dmr.receiveShadows = true;

            for (int side = -1; side <= 1; side += 2)
            {
                var rail = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                rail.name = $"{name}_Rail{(side < 0 ? "L" : "R")}";
                DestroySafe(rail.GetComponent<Collider>());
                rail.transform.SetParent(deck.transform, false);
                rail.transform.localPosition = new Vector3(side * 0.485f, 0.68f, 0f);
                rail.transform.localScale = new Vector3(0.018f, 0.62f, 1.0f);
                rail.GetComponent<MeshRenderer>().sharedMaterial = trimMat;
            }

            // Underside structural girder beam + intermediate tapered abyss piers
            var girder = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            girder.name = name + "_UnderGirder";
            DestroySafe(girder.GetComponent<Collider>());
            girder.transform.SetParent(deck.transform, false);
            girder.transform.localPosition = new Vector3(0f, -1.15f, 0f);
            girder.transform.localScale = new Vector3(0.76f, 1.35f, 0.98f);
            girder.GetComponent<MeshRenderer>().sharedMaterial = pierMat;

            int spanPiers = Mathf.Clamp(Mathf.RoundToInt(len / 52f), 1, 4);
            float pierR = Mathf.Clamp(width * 0.085f, 3.0f, 5.2f);
            for (int i = 0; i < spanPiers; i++)
            {
                float t = (i + 1f) / (spanPiers + 1f);
                Vector3 wp = Vector3.Lerp(start, end, t);
                SpawnTaperedButtressPier(parent, $"{name}_Pier_{i:00}", wp.x, wp.z, wp.y - 1.0f, pierR, pierMat, trimMat);
            }
        }

        private static void BuildOuterAstralCausewaysAndPerimeterRim(
            Transform parent,
            Material plazaMat,
            Material pastWingMat,
            Material futureWingMat,
            Material goldTrimMat,
            Material cyanTrimMat,
            Material pierMat)
        {
            var outerHost = new GameObject("OuterAstral_CausewaysAndRim");
            outerHost.transform.SetParent(parent, false);

            float causewayWidth = CoracaoAnuWorldData.OuterCausewayHalfWidth * 2f;
            float endExt = CoracaoAnuWorldData.OuterCausewayEndExtent;

            // 4 Calcadas Astrais Largas (N/S/L/O, 68m de largura) estendendo o nucleo +/-480m ate +/-980m
            CreateBridge(outerHost.transform, "Causeway_South_Promenade", new Vector3(0f, 0.02f, -440f), new Vector3(0f, 0.02f, -endExt), causewayWidth, plazaMat, goldTrimMat, pierMat);
            CreateBridge(outerHost.transform, "Causeway_North_Ramp", new Vector3(0f, 5.60f, 442f), new Vector3(0f, 0.02f, 560f), causewayWidth, plazaMat, goldTrimMat, pierMat);
            CreateBridge(outerHost.transform, "Causeway_North_Promenade", new Vector3(0f, 0.02f, 558f), new Vector3(0f, 0.02f, endExt), causewayWidth, plazaMat, cyanTrimMat, pierMat);
            CreateBridge(outerHost.transform, "Causeway_West_Ramp", new Vector3(-440f, 3.20f, 40f), new Vector3(-540f, 0.02f, 40f), causewayWidth, pastWingMat, goldTrimMat, pierMat);
            CreateBridge(outerHost.transform, "Causeway_West_Promenade", new Vector3(-538f, 0.02f, 40f), new Vector3(-endExt, 0.02f, 40f), causewayWidth, pastWingMat, goldTrimMat, pierMat);
            CreateBridge(outerHost.transform, "Causeway_East_Ramp", new Vector3(440f, 3.20f, 40f), new Vector3(540f, 0.02f, 40f), causewayWidth, futureWingMat, cyanTrimMat, pierMat);
            CreateBridge(outerHost.transform, "Causeway_East_Promenade", new Vector3(538f, 0.02f, 40f), new Vector3(endExt, 0.02f, 40f), causewayWidth, futureWingMat, cyanTrimMat, pierMat);

            // Costura luminosa interna (R = 458..463m) e borda perimetral luminosa dupla (R = 942..952m e R = 986..996m)
            CreateHalfArcRibbon(outerHost.transform, "Seam_InnerAstral_West", 458f, 463f, -0.82f, 0.48f, 90f, 270f, 48, goldTrimMat);
            CreateHalfArcRibbon(outerHost.transform, "Seam_InnerAstral_East", 458f, 463f, -0.82f, 0.48f, -90f, 90f, 48, cyanTrimMat);
            CreateHalfArcRibbon(outerHost.transform, "Rim_OuterAstralInner_West", CoracaoAnuWorldData.OuterPerimeterRimInnerRadius + 2f, CoracaoAnuWorldData.OuterPerimeterRimInnerRadius + 12f, -0.35f, 1.35f, 90f, 270f, 64, goldTrimMat);
            CreateHalfArcRibbon(outerHost.transform, "Rim_OuterAstralInner_East", CoracaoAnuWorldData.OuterPerimeterRimInnerRadius + 2f, CoracaoAnuWorldData.OuterPerimeterRimInnerRadius + 12f, -0.35f, 1.35f, -90f, 90f, 64, cyanTrimMat);
            CreateHalfArcRibbon(outerHost.transform, "Rim_OuterAstralOuter_West", CoracaoAnuWorldData.OuterPerimeterRimOuterRadius - 14f, CoracaoAnuWorldData.OuterPerimeterRimOuterRadius - 4f, -0.45f, 1.85f, 90f, 270f, 64, goldTrimMat);
            CreateHalfArcRibbon(outerHost.transform, "Rim_OuterAstralOuter_East", CoracaoAnuWorldData.OuterPerimeterRimOuterRadius - 14f, CoracaoAnuWorldData.OuterPerimeterRimOuterRadius - 4f, -0.45f, 1.85f, -90f, 90f, 64, cyanTrimMat);
        }

        private static void CreateHalfArcRibbon(
            Transform parent,
            string name,
            float innerRadius,
            float outerRadius,
            float topY,
            float thickness,
            float startDeg,
            float endDeg,
            int segments,
            Material mat)
        {
            if (parent == null || mat == null || segments < 4) return;
            int vertsPerRing = (segments + 1) * 2;
            float botY = topY - Mathf.Max(0.1f, thickness);

            // Top face + outer vertical skirt + inner vertical skirt for crisp visibility from all angles
            var verts = new Vector3[vertsPerRing * 3];
            var norms = new Vector3[vertsPerRing * 3];
            var uvs = new Vector2[vertsPerRing * 3];
            var tris = new int[segments * 18];

            int offOuter = vertsPerRing;
            int offInner = vertsPerRing * 2;

            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float ang = Mathf.Lerp(startDeg, endDeg, t) * Mathf.Deg2Rad;
                float ca = Mathf.Cos(ang);
                float sa = Mathf.Sin(ang);

                int idx = i * 2;
                verts[idx] = new Vector3(ca * innerRadius, topY, sa * innerRadius);
                verts[idx + 1] = new Vector3(ca * outerRadius, topY, sa * outerRadius);
                norms[idx] = Vector3.up;
                norms[idx + 1] = Vector3.up;
                uvs[idx] = new Vector2(0f, t * 24f);
                uvs[idx + 1] = new Vector2(1f, t * 24f);

                Vector3 outN = new Vector3(ca, 0f, sa);
                verts[offOuter + idx] = new Vector3(ca * outerRadius, topY, sa * outerRadius);
                verts[offOuter + idx + 1] = new Vector3(ca * outerRadius, botY, sa * outerRadius);
                norms[offOuter + idx] = outN;
                norms[offOuter + idx + 1] = outN;
                uvs[offOuter + idx] = new Vector2(0f, t * 24f);
                uvs[offOuter + idx + 1] = new Vector2(1f, t * 24f);

                Vector3 inN = -outN;
                verts[offInner + idx] = new Vector3(ca * innerRadius, botY, sa * innerRadius);
                verts[offInner + idx + 1] = new Vector3(ca * innerRadius, topY, sa * innerRadius);
                norms[offInner + idx] = inN;
                norms[offInner + idx + 1] = inN;
                uvs[offInner + idx] = new Vector2(0f, t * 24f);
                uvs[offInner + idx + 1] = new Vector2(1f, t * 24f);
            }

            int ti = 0;
            for (int i = 0; i < segments; i++)
            {
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;

                // Top face (+Y)
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;

                // Outer wall (+radial)
                int oa = offOuter + a; int ob = offOuter + b; int oc = offOuter + c; int od = offOuter + d;
                tris[ti++] = oa; tris[ti++] = oc; tris[ti++] = ob;
                tris[ti++] = ob; tris[ti++] = oc; tris[ti++] = od;

                // Inner wall (-radial)
                int ia = offInner + a; int ib = offInner + b; int ic = offInner + c; int id = offInner + d;
                tris[ti++] = ia; tris[ti++] = ic; tris[ti++] = ib;
                tris[ti++] = ib; tris[ti++] = ic; tris[ti++] = id;
            }

            var mesh = new Mesh { name = name + "_Mesh" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();

            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.receiveShadows = false;
            mr.shadowCastingMode = ShadowCastingMode.Off;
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
