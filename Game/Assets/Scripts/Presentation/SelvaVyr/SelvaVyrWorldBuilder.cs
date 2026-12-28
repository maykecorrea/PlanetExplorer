using System;
using System.Collections.Generic;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.SelvaVyr
{
    /// <summary>Estacao interativa [F] oficial de Selva Venenosa de Vyr (compativel com <see cref="InteractableVisualGuard"/>).</summary>
    public sealed class SelvaVyrInteractableStation : MonoBehaviour, IWorldInteractable
    {
        public string SlotId = "";
        public SelvaVyrInteractKind InteractKind;
        public string InteractRefId = "";
        public float SearchRadiusMeters = 4.8f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    public sealed class SelvaVyrBuiltWorld
    {
        public GameObject WorldRoot;
        public SelvaVyrAssetLoadReport AssetReport;
        public EndlessHorizonVistaController HorizonVista;
        public ProceduralFoliageCarpetController FoliageCarpet;
        public OpenWorldTerrainBuildResult ChunkedTerrain;
        public PlanetaryHabitatRuntimeDirector HabitatDirector;
        public readonly List<SelvaVyrInteractableStation> Interactables = new List<SelvaVyrInteractableStation>();
        public readonly Dictionary<SelvaVyrInteractKind, Renderer> MotherFlowerBeacons = new Dictionary<SelvaVyrInteractKind, Renderer>();
        public readonly Dictionary<string, GameObject> ChestRoots = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, CheckpointMonolithVisual> Checkpoints = new Dictionary<string, CheckpointMonolithVisual>(StringComparer.OrdinalIgnoreCase);
        public GameObject DredgeBarrierVisualRoot;
        public Vector3 DredgeBarrierClosedPosition;
        public GameObject DredgeBarrierSporeWall;
        public GameObject LifeCrystalAltarRoot;
        public GameObject NyraNpcRoot;
        public GameObject CriaAlbinaNpcRoot;
        public readonly List<(Transform Body, Vector3 BasePos, float Phase, float BobAmp, float DriftRadius, float Speed)> FloatingJellyfish =
            new List<(Transform, Vector3, float, float, float, float)>();
        public readonly List<Material> PulsingVenomMaterials = new List<Material>();
    }

    /// <summary>
    /// Construtor 3D AAA da <b>6a Fase - Selva Venenosa de Vyr (1000m x 1000m)</b>,
    /// topologia <see cref="OpenWorldTopologyKind.TwoTierWetlandDeltaAndCanopy"/>:
    /// terreno chunkado 4x4 via <see cref="OpenWorldTerrainMeshBuilder"/>, 6 ilhas de pantano organico (Nivel 1, Y=0..4m),
    /// Rodovia Elevada de Raizes da Copa-Mae (Nivel 2, Y=+18m) sobre a lagoa acida bioluminescente,
    /// 6 rampas suaves de raiz, aguas-vivas luminosas, cascatas turquesa e <see cref="PlanetaryHabitatRuntimeDirector"/>.
    /// </summary>
    public sealed class SelvaVyrWorldBuilder
    {
        private readonly SelvaVyrAssetSlotLoader _loader = new SelvaVyrAssetSlotLoader();

        public SelvaVyrBuiltWorld Build(Transform hostParent)
        {
            var result = new SelvaVyrBuiltWorld();
            var root = new GameObject("SelvaVyr_World3D_AAA");
            if (hostParent != null) root.transform.SetParent(hostParent, false);
            result.WorldRoot = root;

            ConfigureAtmosphereAndLighting(root.transform);
            result.HorizonVista = EndlessHorizonVistaController.Attach(
                root.transform,
                EndlessHorizonBiome.Phase6_SelvaVyrCanopyHorizon,
                Vector3.zero,
                applySkybox: true,
                addSkyFillLight: true);

            result.ChunkedTerrain = BuildJungleRavineChunkedTerrain(root.transform);
            BuildLivingRootDecksAndTwoTierCanopy(root.transform);
            BuildVenomLagoonsWaterfallsAndAcidPools(root.transform, result);
            BuildColossalCanopySkyAndJellyfish(root.transform, result);
            BuildGoldenPollenAndToxicMistParticles(root.transform);

            var timberRoot = new GameObject("SelvaVyr_TimberWalkways_AAA");
            timberRoot.transform.SetParent(root.transform, false);
            WeatheredTimberWalkwayBuilder.BuildBoardwalk(
                timberRoot.transform,
                "SV_Boardwalk_SwampDock",
                new Vector3(SelvaVyrWorldData.DeltaCenterX, 0f, SelvaVyrWorldData.DeltaCenterZ - 14f),
                new Vector3(SelvaVyrWorldData.DeltaCenterX, 0f, SelvaVyrWorldData.DeltaCenterZ + 8f),
                widthMeters: 4.2f,
                GroundCarpetBiome.SelvaVyrRainforest,
                (x, z) => 0f,
                addLowRailings: true,
                addEndAprons: true,
                addSideAprons: true,
                addWalkableCollider: false,
                deckElevationAboveGround: 0.04f);

            result.FoliageCarpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                root.transform,
                GroundCarpetBiome.SelvaVyrRainforest,
                new Bounds(Vector3.zero, new Vector3(SelvaVyrWorldData.HalfExtentMeters * 2f, 44f, SelvaVyrWorldData.HalfExtentMeters * 2f)),
                (x, z) => SelvaVyrTerrainSculptRules.SampleTerrainSculptedY(x, z),
                isExcluded: (x, z) =>
                {
                    if (SelvaVyrWorldData.IsVenomLagoonOrGorge(x, z)) return true;
                    SelvaVyrWorldData.SampleWalkableFloorY(x, z, out bool walkable);
                    return walkable;
                },
                maxTotalInstances: 24000);

            var slotsHost = new GameObject("SelvaVyr_DropInAssets_3D");
            slotsHost.transform.SetParent(root.transform, false);
            result.AssetReport = _loader.PopulateSlots(slotsHost.transform, SelvaVyrWorldData.GetWorldAssetSlots(), addColliders: true);

            result.HabitatDirector = root.AddComponent<PlanetaryHabitatRuntimeDirector>();

            WireInteractablesAndLandmarks(result);
            SelvaVyrRealisticDresser.EnsureDressed(result);
            return result;
        }

        private void ConfigureAtmosphereAndLighting(Transform root)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.06f, 0.21f, 0.19f, 1f);
            RenderSettings.fogDensity = 0.0014f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.18f, 0.36f, 0.44f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.16f, 0.48f, 0.38f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.11f, 0.18f, 0.16f, 1f);

            var moonGo = new GameObject("SelvaVyr_CanopyMoonLight");
            moonGo.transform.SetParent(root, false);
            moonGo.transform.rotation = Quaternion.Euler(40f, -32f, 0f);
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.68f, 0.96f, 0.88f, 1f);
            moon.intensity = 1.50f;
            moon.shadows = LightShadows.Soft;

            var pollenBounceGo = new GameObject("SelvaVyr_GoldenPollenUnderlight");
            pollenBounceGo.transform.SetParent(root, false);
            pollenBounceGo.transform.rotation = Quaternion.Euler(-24f, 148f, 0f);
            var bounce = pollenBounceGo.AddComponent<Light>();
            bounce.type = LightType.Directional;
            bounce.color = new Color(0.95f, 0.80f, 0.34f, 1f);
            bounce.intensity = 0.58f;
            bounce.shadows = LightShadows.None;

            // Iluminacao dedicada nos 7 habitats
            AddPointLight(root, "Light_DeltaSW", new Vector3(SelvaVyrWorldData.DeltaCenterX, 16f, SelvaVyrWorldData.DeltaCenterZ), new Color(0.22f, 0.96f, 0.72f), 3.2f, 105f);
            AddPointLight(root, "Light_MangroveSE", new Vector3(SelvaVyrWorldData.MangroveCenterX, 16f, SelvaVyrWorldData.MangroveCenterZ), new Color(0.56f, 0.76f, 0.98f), 3.0f, 110f);
            AddPointLight(root, "Light_MushroomsWest", new Vector3(SelvaVyrWorldData.MushroomCenterX, 18f, SelvaVyrWorldData.MushroomCenterZ), new Color(0.96f, 0.84f, 0.34f), 3.4f, 115f);
            AddPointLight(root, "Light_CanopySkyway", new Vector3(0f, SelvaVyrWorldData.CanopyElevationY + 14f, 0f), new Color(0.32f, 0.98f, 0.76f), 3.8f, 140f);
            AddPointLight(root, "Light_DraconicNurseryEast", new Vector3(SelvaVyrWorldData.NurseryCenterX, 18f, SelvaVyrWorldData.NurseryCenterZ), new Color(0.46f, 0.94f, 1.00f), 3.4f, 115f);
            AddPointLight(root, "Light_NectarSpringNW", new Vector3(SelvaVyrWorldData.SpringCenterX, 18f, SelvaVyrWorldData.SpringCenterZ), new Color(0.58f, 1.00f, 0.78f), 3.2f, 110f);
            AddPointLight(root, "Light_DredgeArenaNorth", new Vector3(SelvaVyrWorldData.ArenaCenterX, 26f, SelvaVyrWorldData.ArenaCenterZ), new Color(0.76f, 0.34f, 1.00f), 4.2f, 125f);
            AddPointLight(root, "Light_DredgeFireGlow", new Vector3(SelvaVyrWorldData.ArenaCenterX, 16f, SelvaVyrWorldData.ArenaCenterZ + 22f), new Color(1.00f, 0.54f, 0.16f), 3.0f, 65f);

            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "SelvaVyr_BiomePostVolume", BiomePostPreset.SelvaVyr);
            BiomeVisualPolishUtility.PlaceDecorativeProps(root, "SelvaVyr_CanopyRingFoliage", new[]
            {
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase6/vy_aetheris_feathertree", new Vector3(-26f, SelvaVyrWorldData.CanopyElevationY, 22f), 25f, 12.5f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase6/vy_tropical_plants_pack", new Vector3(26f, SelvaVyrWorldData.CanopyElevationY, 24f), 140f, 13.0f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase6/vy_mushroom_shelf_cluster", new Vector3(-24f, SelvaVyrWorldData.CanopyElevationY, -18f), 15f, 4.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase6/vy_flower_spore_lantern", new Vector3(24f, SelvaVyrWorldData.CanopyElevationY, -16f), 115f, 4.6f),
            }, "SelvaVyr");
        }

        private static OpenWorldTerrainBuildResult BuildJungleRavineChunkedTerrain(Transform root)
        {
            var terrainCfg = new BiomeTerrainMaterialConfig
            {
                MaterialName = "Mat_SelvaVyr_BioluminescentWetland_AAA",
                LayerAlbedoPaths = new[]
                {
                    "Textures/PBR/ground_mud",
                    "Textures/PBR/ground_grass",
                    "Textures/PBR/ground_soil",
                    "Textures/PBR/ground_rock",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock",
                    "Textures/PBR/ground_sand"
                },
                LayerNormalPaths = new[]
                {
                    "Textures/PBR/ground_mud_normal",
                    "Textures/PBR/ground_grass_normal",
                    "Textures/PBR/ground_soil_normal",
                    "Textures/PBR/ground_rock_normal",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock_normal",
                    "Textures/PBR/ground_sand_normal"
                },
                LayerTints = new[]
                {
                    new Color(0.46f, 0.52f, 0.42f, 1f), // L0: Rich jungle mud
                    new Color(0.42f, 0.72f, 0.50f, 1f), // L1: Mossy forest floor
                    new Color(0.50f, 0.44f, 0.34f, 1f), // L2: Root-soil
                    new Color(0.48f, 0.54f, 0.50f, 1f), // L3: Steep mossy cliff (triplanar)
                    new Color(0.52f, 0.90f, 0.74f, 1f), // L4: Bioluminescent spore-vein stone
                    new Color(0.68f, 0.72f, 0.56f, 1f)  // L5: Sandy delta bank
                },
                LayerScales = new[] { 9.0f, 8.0f, 9.5f, 11.0f, 10.0f, 8.5f },
                LayerSmoothness = new[] { 0.44f, 0.24f, 0.22f, 0.32f, 0.68f, 0.30f },
                EmissiveColor = new Color(0.32f, 0.96f, 0.56f, 1f),
                EmissiveIntensity = 1.40f,
                EmissivePulseSpeed = 1.35f,
                WetSmoothness = 0.88f,
                WetDarken = 0.34f,
                MacroStrength = 0.26f,
                HeightBlendContrast = 1.70f,
                TriplanarStartSlope = 0.32f,
                TriplanarSharpness = 4.4f,
                NormalStrength = 1.15f,
                SplatResolution = 512,
                WorldSizeMeters = SelvaVyrWorldData.HalfExtentMeters * 2f
            };

            return PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                parent: root,
                namePrefix: "SelvaVyr",
                sizeMeters: SelvaVyrWorldData.HalfExtentMeters * 2f,
                sampleVisualY: SelvaVyrTerrainSculptRules.SampleTerrainSculptedY,
                sampleSoil: SelvaVyrTerrainSculptRules.ComputeSoilWeights,
                cfg: terrainCfg,
                chunksPerSide: 6,
                quadsPerChunk: 48,
                addMeshColliders: false,
                originOffsetX: 0f,
                originOffsetZ: 0f);
        }

        private void BuildLivingRootDecksAndTwoTierCanopy(Transform root)
        {
            var decksHost = new GameObject("SelvaVyr_LivingRootDecksAndCanopy");
            decksHost.transform.SetParent(root, false);

            var mossDeckMat = _loader.GetOrCreateOrganicMaterial(
                "MossyRootDeck", new Color(0.18f, 0.34f, 0.24f, 1f), 0.12f, 0.28f, null,
                "Textures/PBR/ground_wood_path");
            var barkRailMat = _loader.GetOrCreateOrganicMaterial(
                "LivingRootBark", new Color(0.22f, 0.18f, 0.14f, 1f), 0.18f, 0.30f, null,
                "Textures/PBR/mat_tree_bark");
            var bioVeinMat = _loader.GetOrCreateOrganicMaterial(
                "BioVeinEmerald", new Color(0.20f, 0.94f, 0.68f, 1f), 0.15f, 0.85f,
                new Color(0.16f, 0.92f, 0.66f) * 1.45f);
            var nurseryGlassMat = _loader.GetOrCreateOrganicMaterial(
                "NurseryStainedFloor", new Color(0.22f, 0.42f, 0.40f, 1f), 0.25f, 0.62f,
                new Color(0.12f, 0.46f, 0.42f) * 0.45f,
                "Textures/PBR/ground_crystal");
            var canopyDeckMat = _loader.GetOrCreateOrganicMaterial(
                "CanopySkywayDeck", new Color(0.24f, 0.42f, 0.32f, 1f), 0.18f, 0.45f,
                new Color(0.12f, 0.48f, 0.34f) * 0.28f,
                "Textures/PBR/ground_wood_path");

            // === NIVEL 1: 6 ILHAS DE PANTANO ORGANICO (Y = 0..4m) ===
            CreateEllipseDeck(decksHost.transform, "Island_01_SporeDeltaSW", new Vector3(SelvaVyrWorldData.DeltaCenterX, -0.55f, SelvaVyrWorldData.DeltaCenterZ), 94f, 94f, 1.1f, mossDeckMat, bioVeinMat);
            CreateEllipseDeck(decksHost.transform, "Island_02_MangroveSE", new Vector3(SelvaVyrWorldData.MangroveCenterX, 0.65f, SelvaVyrWorldData.MangroveCenterZ), 96f, 96f, 1.1f, mossDeckMat, bioVeinMat);
            CreateEllipseDeck(decksHost.transform, "Island_03_MushroomsW", new Vector3(SelvaVyrWorldData.MushroomCenterX, 1.45f, SelvaVyrWorldData.MushroomCenterZ), 92f, 108f, 1.1f, mossDeckMat, bioVeinMat);
            CreateEllipseDeck(decksHost.transform, "Island_04_DraconicNurseryE", new Vector3(SelvaVyrWorldData.NurseryCenterX, 2.05f, SelvaVyrWorldData.NurseryCenterZ), 92f, 108f, 1.1f, nurseryGlassMat, bioVeinMat);
            CreateEllipseDeck(decksHost.transform, "Island_05_NectarSpringNW", new Vector3(SelvaVyrWorldData.SpringCenterX, 2.65f, SelvaVyrWorldData.SpringCenterZ), 90f, 90f, 1.1f, nurseryGlassMat, bioVeinMat);
            CreateEllipseDeck(decksHost.transform, "Island_06a_DredgeAntechamber", new Vector3(SelvaVyrWorldData.AntechamberCenterX, 3.45f, SelvaVyrWorldData.AntechamberCenterZ), 48f, 48f, 1.1f, mossDeckMat, bioVeinMat);
            CreateEllipseDeck(decksHost.transform, "Island_06b_DredgeArena", new Vector3(SelvaVyrWorldData.ArenaCenterX, 3.45f, SelvaVyrWorldData.ArenaCenterZ), SelvaVyrWorldData.ArenaRadius, SelvaVyrWorldData.ArenaRadius, 1.1f, mossDeckMat, bioVeinMat);

            // Pontes perimetrais de raizes (Nivel 1)
            CreateRootWalkway(decksHost.transform, "Bridge_Delta_Mangrove", new Vector3(-238f, 0.0f, -342f), new Vector3(196f, 1.2f, -300f), 32f, mossDeckMat, barkRailMat);
            CreateRootWalkway(decksHost.transform, "Bridge_Delta_Mushrooms", new Vector3(-330f, 0.0f, -276f), new Vector3(-348f, 2.0f, -54f), 32f, mossDeckMat, barkRailMat);
            CreateRootWalkway(decksHost.transform, "Bridge_Mangrove_Nursery", new Vector3(298f, 1.2f, -204f), new Vector3(336f, 2.6f, -18f), 32f, mossDeckMat, barkRailMat);
            CreateRootWalkway(decksHost.transform, "Bridge_Mushrooms_Spring", new Vector3(-342f, 2.0f, 134f), new Vector3(-296f, 3.2f, 228f), 32f, mossDeckMat, barkRailMat);
            CreateRootWalkway(decksHost.transform, "Bridge_Spring_Antechamber", new Vector3(-198f, 3.2f, 298f), new Vector3(22f, 4.0f, 264f), 32f, mossDeckMat, barkRailMat);
            CreateRootWalkway(decksHost.transform, "Bridge_Nursery_Antechamber", new Vector3(266f, 2.6f, 138f), new Vector3(96f, 4.0f, 238f), 32f, mossDeckMat, barkRailMat);
            CreateRootWalkway(decksHost.transform, "Bridge_Barrier_Arena", new Vector3(60f, 4.0f, 296f), new Vector3(60f, 4.0f, 326f), 36f, mossDeckMat, barkRailMat);

            // === NIVEL 2: RODOVIA ELEVADA DA COPA-MAE (Y = +18m!) ===
            float cy = SelvaVyrWorldData.CanopyElevationY;
            CreateEllipseDeck(decksHost.transform, "Canopy_CentralSkySanctum", new Vector3(0f, cy - 0.55f, 0f), 44f, 44f, 1.1f, canopyDeckMat, bioVeinMat);

            // Anel circular elevado (R = 82..114m) em 24 segmentos + pilares de raiz descendo ate a lagoa
            const int ringSegments = 24;
            float midR = (SelvaVyrWorldData.CanopyInnerRadius + SelvaVyrWorldData.CanopyOuterRadius) * 0.5f;
            float ringWidth = SelvaVyrWorldData.CanopyOuterRadius - SelvaVyrWorldData.CanopyInnerRadius + 2f;
            float segLen = (2f * Mathf.PI * midR / ringSegments) * 1.18f;
            for (int i = 0; i < ringSegments; i++)
            {
                float a = (i / (float)ringSegments) * Mathf.PI * 2f;
                Vector3 pos = new Vector3(Mathf.Cos(a) * midR, cy - 0.6f, Mathf.Sin(a) * midR);
                var seg = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                seg.name = $"CanopyHighwayRing_{i:00}";
                seg.transform.SetParent(decksHost.transform, false);
                seg.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f));
                seg.transform.localScale = new Vector3(ringWidth, 1.2f, segLen);
                seg.GetComponent<MeshRenderer>().sharedMaterial = canopyDeckMat;

                if (i % 3 == 0)
                {
                    var pillar = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
                    pillar.name = $"CanopyRootPillar_{i:00}";
                    DestroySafe(pillar.GetComponent<Collider>());
                    pillar.transform.SetParent(decksHost.transform, false);
                    pillar.transform.position = new Vector3(pos.x, (cy - 6f) * 0.5f, pos.z);
                    pillar.transform.localScale = new Vector3(7.5f, (cy + 6f) * 0.5f, 7.5f);
                    pillar.GetComponent<MeshRenderer>().sharedMaterial = barkRailMat;
                }
            }

            // 4 Passarelas radiais ligando o anel elevado ao santuario central da Copa-Mae
            CreateRootWalkway(decksHost.transform, "CanopySpoke_N", new Vector3(0f, cy, 38f), new Vector3(0f, cy, 88f), 26f, canopyDeckMat, bioVeinMat);
            CreateRootWalkway(decksHost.transform, "CanopySpoke_S", new Vector3(0f, cy, -38f), new Vector3(0f, cy, -88f), 26f, canopyDeckMat, bioVeinMat);
            CreateRootWalkway(decksHost.transform, "CanopySpoke_E", new Vector3(38f, cy, 0f), new Vector3(88f, cy, 0f), 26f, canopyDeckMat, bioVeinMat);
            CreateRootWalkway(decksHost.transform, "CanopySpoke_W", new Vector3(-38f, cy, 0f), new Vector3(-88f, cy, 0f), 26f, canopyDeckMat, bioVeinMat);

            // 6 Rampas suaves de raiz conectando todas as 6 ilhas ao Nivel 2 (+18m)
            CreateRootWalkway(decksHost.transform, "SkyRamp_Delta_Canopy", new Vector3(-246f, 0.0f, -298f), new Vector3(-72f, cy, -68f), 30f, canopyDeckMat, barkRailMat);
            CreateRootWalkway(decksHost.transform, "SkyRamp_Mangrove_Canopy", new Vector3(206f, 1.2f, -220f), new Vector3(72f, cy, -68f), 28f, canopyDeckMat, barkRailMat);
            CreateRootWalkway(decksHost.transform, "SkyRamp_Mushrooms_Canopy", new Vector3(-266f, 2.0f, 26f), new Vector3(-98f, cy, 10f), 28f, canopyDeckMat, barkRailMat);
            CreateRootWalkway(decksHost.transform, "SkyRamp_Nursery_Canopy", new Vector3(258f, 2.6f, 60f), new Vector3(98f, cy, 22f), 28f, canopyDeckMat, barkRailMat);
            CreateRootWalkway(decksHost.transform, "SkyRamp_Spring_Canopy", new Vector3(-212f, 3.2f, 244f), new Vector3(-66f, cy, 76f), 28f, canopyDeckMat, barkRailMat);
            CreateRootWalkway(decksHost.transform, "SkyRamp_Antechamber_Canopy", new Vector3(44f, 4.0f, 218f), new Vector3(22f, cy, 96f), 30f, canopyDeckMat, barkRailMat);
        }

        private void BuildVenomLagoonsWaterfallsAndAcidPools(Transform root, SelvaVyrBuiltWorld built)
        {
            var venomHost = new GameObject("SelvaVyr_VenomLagoonsAndAcidPools");
            venomHost.transform.SetParent(root, false);

            var lagoonMat = _loader.GetOrCreateOrganicMaterial(
                "TurquoiseVenomLagoon",
                new Color(0.14f, 0.86f, 0.72f, 1f),
                0.10f, 0.92f,
                new Color(0.12f, 0.82f, 0.68f) * 1.65f,
                "Textures/PBR/ground_pbr_06_liquid_aether_shallows");
            if (lagoonMat.HasProperty("_BaseMap"))
                lagoonMat.SetTextureScale("_BaseMap", new Vector2(32f, 32f));
            built.PulsingVenomMaterials.Add(lagoonMat);

            var acidPoolMat = _loader.GetOrCreateOrganicMaterial(
                "VioletToxicAcidPool",
                new Color(0.58f, 0.22f, 0.92f, 1f),
                0.08f, 0.94f,
                new Color(0.64f, 0.20f, 0.98f) * 2.0f);
            built.PulsingVenomMaterials.Add(acidPoolMat);

            // Grande Lagoa Bioluminescente Central sob a Copa-Mae + rios acidos
            CreateAcidPoolDisc(venomHost.transform, "VenomLagoon_CentralDelta", new Vector3(0f, -3.6f, 0f), 240f, lagoonMat);
            CreateGlowSlab(venomHost.transform, "VenomRiver_South", new Vector3(-10f, -3.8f, -335f), new Vector3(88f, 0.4f, 320f), lagoonMat);
            CreateGlowSlab(venomHost.transform, "VenomRiver_East", new Vector3(332f, -3.8f, -122f), new Vector3(280f, 0.4f, 60f), lagoonMat);
            CreateGlowSlab(venomHost.transform, "VenomRiver_West", new Vector3(-332f, -3.8f, 178f), new Vector3(280f, 0.4f, 56f), lagoonMat);
            CreateAcidPoolDisc(venomHost.transform, "VenomBasin_DredgeMoat", new Vector3(SelvaVyrWorldData.ArenaCenterX, -3.4f, SelvaVyrWorldData.ArenaCenterZ), SelvaVyrWorldData.ArenaRadius + 38f, lagoonMat);

            // 4 Cascatas Turquesa Bioluminescentes
            CreateWaterfallCurtain(venomHost.transform, "BioWaterfall_SW", new Vector3(-165f, 16f, -185f), new Vector3(14f, 44f, 3.0f), 38f, lagoonMat);
            CreateWaterfallCurtain(venomHost.transform, "BioWaterfall_SE", new Vector3(165f, 16f, -180f), new Vector3(14f, 44f, 3.0f), -35f, lagoonMat);
            CreateWaterfallCurtain(venomHost.transform, "BioWaterfall_NW", new Vector3(-175f, 18f, 185f), new Vector3(16f, 48f, 3.2f), 25f, lagoonMat);
            CreateWaterfallCurtain(venomHost.transform, "BioWaterfall_NE", new Vector3(185f, 18f, 165f), new Vector3(16f, 48f, 3.2f), -32f, lagoonMat);

            // 6 Pocas superficiais de veneno acido alinhadas 1:1 com IsSurfaceAcidVenomPool
            CreateAcidPoolDisc(venomHost.transform, "AcidPool_Mangrove_1", new Vector3(260f, 1.26f, -252f), 12.0f, acidPoolMat);
            CreateAcidPoolDisc(venomHost.transform, "AcidPool_Mangrove_2", new Vector3(322f, 1.26f, -318f), 11.5f, acidPoolMat);
            CreateAcidPoolDisc(venomHost.transform, "AcidPool_Delta_Outer", new Vector3(-384f, 0.06f, -296f), 10.5f, acidPoolMat);
            CreateAcidPoolDisc(venomHost.transform, "AcidPool_Mushrooms_Outer", new Vector3(-398f, 2.06f, 22f), 11.0f, acidPoolMat);
            CreateAcidPoolDisc(venomHost.transform, "AcidPool_Dredge_Entry", new Vector3(26f, 4.06f, 286f), 9.5f, acidPoolMat);
            CreateAcidPoolDisc(venomHost.transform, "AcidPool_Nursery_Edge", new Vector3(304f, 2.66f, 122f), 9.5f, acidPoolMat);
        }

        private void BuildColossalCanopySkyAndJellyfish(Transform root, SelvaVyrBuiltWorld built)
        {
            var skyHost = new GameObject("SelvaVyr_CanopySkyAndBioluminescentLife");
            skyHost.transform.SetParent(root, false);

            var crownMat = _loader.GetOrCreateOrganicMaterial(
                "MotherCanopyFoliage",
                new Color(0.24f, 0.88f, 0.82f, 1f),
                0.15f, 0.72f,
                new Color(0.18f, 0.82f, 0.72f) * 1.1f);
            var goldenVeinMat = _loader.GetOrCreateOrganicMaterial(
                "MotherCanopyGoldVein",
                new Color(0.98f, 0.84f, 0.34f, 1f),
                0.2f, 0.85f,
                new Color(1.00f, 0.82f, 0.30f) * 1.9f);

            // Grande Copa-Mae pairando sobre a Arena Norte
            var canopyCrown = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
            canopyCrown.name = "ColossalMotherCanopy_LuminousCrown";
            DestroySafe(canopyCrown.GetComponent<Collider>());
            canopyCrown.transform.SetParent(skyHost.transform, false);
            canopyCrown.transform.position = new Vector3(SelvaVyrWorldData.ArenaCenterX, 152f, 452f);
            canopyCrown.transform.localScale = new Vector3(320f, 62f, 240f);
            var cmr = canopyCrown.GetComponent<MeshRenderer>();
            cmr.sharedMaterial = crownMat;
            cmr.shadowCastingMode = ShadowCastingMode.Off;
            cmr.receiveShadows = false;

            var moonMat = _loader.GetOrCreateOrganicMaterial(
                "VyrSkyMoon", new Color(0.32f, 0.44f, 0.54f, 1f), 0.1f, 0.35f, new Color(0.14f, 0.28f, 0.36f));
            CreateSkyOrb(skyHost.transform, "SkyMoon_Primary", new Vector3(-240f, 260f, 520f), 42f, moonMat);
            CreateSkyOrb(skyHost.transform, "SkyMoon_Secondary", new Vector3(-110f, 290f, 560f), 22f, moonMat);

            // 18 Aguas-Vivas Bioluminescentes flutuando entre as 6 ilhas e a Copa-Mae
            var jellyBellMat = _loader.GetOrCreateOrganicMaterial(
                "BioJellyfishBell", new Color(0.88f, 0.96f, 0.78f, 1f), 0.1f, 0.92f, new Color(0.88f, 0.95f, 0.62f) * 2.1f);

            for (int i = 0; i < 18; i++)
            {
                float ang = (i / 18f) * Mathf.PI * 2f;
                float rad = 115f + (i % 4) * 78f;
                float h = 28f + (i % 5) * 14f;
                Vector3 basePos = new Vector3(Mathf.Cos(ang) * rad, h, Mathf.Sin(ang) * rad);

                var jelly = new GameObject($"BioJellyfish_{i + 1:00}");
                jelly.transform.SetParent(skyHost.transform, false);
                jelly.transform.position = basePos;

                var bell = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
                bell.name = "Bell";
                DestroySafe(bell.GetComponent<Collider>());
                bell.transform.SetParent(jelly.transform, false);
                bell.transform.localScale = new Vector3(4.6f, 2.8f, 4.6f);
                var bmr = bell.GetComponent<MeshRenderer>();
                bmr.sharedMaterial = jellyBellMat;
                bmr.shadowCastingMode = ShadowCastingMode.Off;

                var tail = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
                tail.name = "Tendrils";
                DestroySafe(tail.GetComponent<Collider>());
                tail.transform.SetParent(jelly.transform, false);
                tail.transform.localPosition = new Vector3(0f, -3.4f, 0f);
                tail.transform.localScale = new Vector3(0.95f, 3.4f, 0.95f);
                var tmr = tail.GetComponent<MeshRenderer>();
                tmr.sharedMaterial = goldenVeinMat;
                tmr.shadowCastingMode = ShadowCastingMode.Off;

                built.FloatingJellyfish.Add((jelly.transform, basePos, i * 0.72f, 2.8f + (i % 3) * 1.1f, 8f + (i % 3) * 3.5f, 0.24f + (i % 4) * 0.06f));
            }
        }

        private static void BuildGoldenPollenAndToxicMistParticles(Transform root)
        {
            var pollenGo = new GameObject("Vfx_SelvaVyr_GoldenPollenSpores");
            pollenGo.transform.SetParent(root, false);
            pollenGo.transform.position = new Vector3(0f, 8f, 0f);
            var ps = pollenGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.0f, 11.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.65f);
            main.maxParticles = 420;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.88f, 0.36f, 0.92f),
                new Color(0.22f, 0.98f, 0.74f, 0.88f));
            var emission = ps.emission;
            emission.rateOverTime = 52f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(880f, 38f, 880f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);

            var ren = pollenGo.GetComponent<ParticleSystemRenderer>();
            if (ren != null)
            {
                var m = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_SelvaVyr_GoldenPollen", new Color(0.95f, 0.92f, 0.45f, 0.85f), additive: true);
                if (m != null) ren.sharedMaterial = m;
            }

            var mistGo = new GameObject("Vfx_SelvaVyr_LowVenomMist");
            mistGo.transform.SetParent(root, false);
            mistGo.transform.position = new Vector3(0f, 1.2f, 0f);
            var mps = mistGo.AddComponent<ParticleSystem>();
            var mMain = mps.main;
            mMain.loop = true;
            mMain.playOnAwake = true;
            mMain.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            mMain.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
            mMain.startSize = new ParticleSystem.MinMaxCurve(1.8f, 3.8f);
            mMain.maxParticles = 220;
            mMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.48f, 0.22f, 0.86f, 0.30f),
                new Color(0.14f, 0.82f, 0.56f, 0.26f));
            var mEm = mps.emission;
            mEm.rateOverTime = 24f;
            var mShape = mps.shape;
            mShape.shapeType = ParticleSystemShapeType.Box;
            mShape.scale = new Vector3(840f, 4.5f, 840f);

            var mRen = mistGo.GetComponent<ParticleSystemRenderer>();
            if (mRen != null)
            {
                var mm = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_SelvaVyr_VenomMist", new Color(0.32f, 0.86f, 0.62f, 0.24f), additive: false);
                if (mm != null) mRen.sharedMaterial = mm;
            }
        }

        private void WireInteractablesAndLandmarks(SelvaVyrBuiltWorld built)
        {
            if (built?.AssetReport == null) return;

            for (int i = 0; i < built.AssetReport.Slots.Count; i++)
            {
                var pop = built.AssetReport.Slots[i];
                var spec = pop.Spec;
                if (spec == null || pop.RootObject == null) continue;

                if (spec.IsInteractable)
                {
                    var st = pop.RootObject.AddComponent<SelvaVyrInteractableStation>();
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
                    case SelvaVyrInteractKind.Checkpoint:
                        var cpVis = pop.RootObject.GetComponentInChildren<CheckpointMonolithVisual>(true);
                        if (cpVis != null && !string.IsNullOrEmpty(spec.InteractRefId))
                            built.Checkpoints[spec.InteractRefId] = cpVis;
                        break;

                    case SelvaVyrInteractKind.MotherFlowerAlpha:
                    case SelvaVyrInteractKind.MotherFlowerBeta:
                    case SelvaVyrInteractKind.MotherFlowerGamma:
                    {
                        var beacon = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
                        beacon.name = "MotherFlowerPollenBeacon";
                        DestroySafe(beacon.GetComponent<Collider>());
                        beacon.transform.SetParent(pop.RootObject.transform, false);
                        beacon.transform.localPosition = new Vector3(0f, 4.1f, 0f);
                        beacon.transform.localScale = Vector3.one * 0.78f;
                        var mr = beacon.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = new Material(_loader.GetOrCreateOrganicMaterial(
                            "MotherFlowerDormant_" + spec.SlotId,
                            new Color(0.68f, 0.24f, 0.96f, 1f), 0.1f, 0.9f,
                            new Color(0.68f, 0.22f, 0.98f) * 2.6f));
                        built.MotherFlowerBeacons[spec.InteractKind] = mr;
                        PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                            pop.RootObject, PlanetDiscover.Core.World.EtherealMistTheme.EmeraldGrove, 0.92f, 0.80f);
                        break;
                    }

                    case SelvaVyrInteractKind.DredgeSporeBarrier:
                    {
                        built.DredgeBarrierVisualRoot = pop.RootObject;
                        built.DredgeBarrierClosedPosition = pop.RootObject.transform.position;
                        var barrier = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                        barrier.name = "DredgeSporeBarrier_ToxicLock";
                        barrier.transform.SetParent(pop.RootObject.transform, false);
                        barrier.transform.localPosition = new Vector3(0f, 4.6f, 0f);
                        barrier.transform.localScale = new Vector3(38f, 9.5f, 1.4f);
                        var bmr = barrier.GetComponent<MeshRenderer>();
                        bmr.sharedMaterial = BiomeVisualPolishUtility.CreateTranslucentEnergyBarrierMaterial(
                            "MAT_SelvaVyr_SporeBarrierLock",
                            new Color(0.44f, 0.18f, 0.78f, 0.24f),
                            new Color(0.38f, 0.82f, 0.58f) * 0.95f);
                        built.DredgeBarrierSporeWall = barrier;
                        break;
                    }

                    case SelvaVyrInteractKind.TreasureChest:
                    case SelvaVyrInteractKind.SuperChest:
                        if (!string.IsNullOrEmpty(spec.InteractRefId))
                            built.ChestRoots[spec.InteractRefId] = pop.RootObject;
                        break;

                    case SelvaVyrInteractKind.LifeCrystalAltar:
                        built.LifeCrystalAltarRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "LifeCrystalEmeraldGlow", new Vector3(0f, 2.6f, 0f), new Color(0.20f, 0.96f, 0.48f), 4.0f, 28f);
                        PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                            pop.RootObject, PlanetDiscover.Core.World.EtherealMistTheme.EmeraldGrove, 1.22f, 0.98f);
                        break;

                    case SelvaVyrInteractKind.NyraCompanion:
                        built.NyraNpcRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "NyraCanopyAura", new Vector3(0f, 2.0f, 0f), new Color(0.32f, 0.96f, 0.68f), 2.2f, 14f);
                        break;

                    case SelvaVyrInteractKind.CriaAlbinaDilemma:
                        built.CriaAlbinaNpcRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "CriaAlbinaHalo", new Vector3(0f, 1.8f, 0f), new Color(0.88f, 1.00f, 0.92f), 2.8f, 18f);
                        break;
                }
            }
        }

        private static void CreateEllipseDeck(Transform parent, string name, Vector3 center, float radiusX, float radiusZ, float height, Material deckMat, Material veinMat)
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
            rim.name = name + "_BioRim";
            DestroySafe(rim.GetComponent<Collider>());
            rim.transform.SetParent(parent, false);
            rim.transform.position = center - new Vector3(0f, 0.05f, 0f);
            rim.transform.localScale = new Vector3(radiusX * 2.03f, height * 0.48f, radiusZ * 2.03f);
            rim.GetComponent<MeshRenderer>().sharedMaterial = veinMat;
        }

        private static void CreateRootWalkway(Transform parent, string name, Vector3 start, Vector3 end, float width, Material deckMat, Material railMat)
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
                rail.name = $"{name}_RootRail{(side < 0 ? "L" : "R")}";
                DestroySafe(rail.GetComponent<Collider>());
                rail.transform.SetParent(deck.transform, false);
                rail.transform.localPosition = new Vector3(side * 0.48f, 0.95f, 0f);
                rail.transform.localScale = new Vector3(0.025f, 1.15f, 1.0f);
                rail.GetComponent<MeshRenderer>().sharedMaterial = railMat;
            }
        }

        private static void CreateGlowSlab(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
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

        private static void CreateWaterfallCurtain(Transform parent, string name, Vector3 pos, Vector3 scale, float yaw, Material mat)
        {
            var go = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            go.name = name;
            DestroySafe(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void CreateAcidPoolDisc(Transform parent, string name, Vector3 pos, float radius, Material mat)
        {
            var go = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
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
            var go = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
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
