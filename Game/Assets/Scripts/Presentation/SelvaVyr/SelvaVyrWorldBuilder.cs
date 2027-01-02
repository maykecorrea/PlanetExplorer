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
    /// Construtor 3D AAA da <b>6a Fase - Selva Venenosa de Vyr (2000m x 2000m)</b>,
    /// topologia <see cref="OpenWorldTopologyKind.TwoTierWetlandDeltaAndCanopy"/>:
    /// terreno chunkado 10x10 (SplatResolution 1024) via <see cref="OpenWorldTerrainMeshBuilder"/>, 6 ilhas de pantano organico (Nivel 1, Y=0..4m),
    /// Rodovia Elevada de Raizes da Copa-Mae (Nivel 2, Y=+18m) sobre a lagoa acida bioluminescente,
    /// 6 rampas suaves de raiz, anel externo da selva (R=460..920m) com 4 pontes/trilhas largas (N/S/E/W) ate +-980m,
    /// aguas-vivas luminosas, cascatas turquesa e <see cref="PlanetaryHabitatRuntimeDirector"/>.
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
            // O cais do delta e o deck aberto de spawn com acesso lateral a CP_01_Spores e Companion_NyraAstria;
            // manter aberto sem corrimaos laterais para nao bloquear o spawn nem deixar corrimaos sem colisao.
            WeatheredTimberWalkwayBuilder.BuildBoardwalk(
                timberRoot.transform,
                "SV_Boardwalk_SwampDock",
                new Vector3(SelvaVyrWorldData.DeltaCenterX, 0f, SelvaVyrWorldData.DeltaCenterZ - 14f),
                new Vector3(SelvaVyrWorldData.DeltaCenterX, 0f, SelvaVyrWorldData.DeltaCenterZ + 8f),
                widthMeters: 4.2f,
                GroundCarpetBiome.SelvaVyrRainforest,
                (x, z) => 0f,
                addLowRailings: false,
                addEndAprons: true,
                addSideAprons: true,
                addWalkableCollider: false,
                deckElevationAboveGround: 0.04f,
                addRailingColliders: false);

            result.FoliageCarpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                root.transform,
                GroundCarpetBiome.SelvaVyrRainforest,
                new Bounds(Vector3.zero, new Vector3(SelvaVyrWorldData.HalfExtentMeters * 2f, 64f, SelvaVyrWorldData.HalfExtentMeters * 2f)),
                (x, z) => SelvaVyrTerrainSculptRules.SampleTerrainSculptedY(x, z),
                isExcluded: (x, z) =>
                {
                    if (SelvaVyrWorldData.IsVenomLagoonOrGorge(x, z)) return true;
                    SelvaVyrWorldData.SampleWalkableFloorY(x, z, out bool walkable);
                    return walkable;
                },
                maxTotalInstances: 48000);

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
            RenderSettings.fogDensity = 0.0012f;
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

            // Iluminacao dedicada em pocas focais (38-62m) para contraste em Forward URP
            AddPointLight(root, "Light_DeltaSW", new Vector3(SelvaVyrWorldData.DeltaCenterX, 14f, SelvaVyrWorldData.DeltaCenterZ), new Color(0.22f, 0.96f, 0.72f), 3.4f, 48f);
            AddPointLight(root, "Light_MangroveSE", new Vector3(SelvaVyrWorldData.MangroveCenterX, 14f, SelvaVyrWorldData.MangroveCenterZ), new Color(0.56f, 0.76f, 0.98f), 3.2f, 46f);
            AddPointLight(root, "Light_MushroomsWest", new Vector3(SelvaVyrWorldData.MushroomCenterX, 16f, SelvaVyrWorldData.MushroomCenterZ), new Color(0.96f, 0.84f, 0.34f), 3.6f, 50f);
            AddPointLight(root, "Light_CanopySkyway", new Vector3(0f, SelvaVyrWorldData.CanopyElevationY + 12f, 0f), new Color(0.32f, 0.98f, 0.76f), 4.0f, 62f);
            AddPointLight(root, "Light_DraconicNurseryEast", new Vector3(SelvaVyrWorldData.NurseryCenterX, 16f, SelvaVyrWorldData.NurseryCenterZ), new Color(0.46f, 0.94f, 1.00f), 3.6f, 48f);
            AddPointLight(root, "Light_NectarSpringNW", new Vector3(SelvaVyrWorldData.SpringCenterX, 16f, SelvaVyrWorldData.SpringCenterZ), new Color(0.58f, 1.00f, 0.78f), 3.4f, 46f);
            AddPointLight(root, "Light_DredgeArenaNorth", new Vector3(SelvaVyrWorldData.ArenaCenterX, 22f, SelvaVyrWorldData.ArenaCenterZ), new Color(0.76f, 0.34f, 1.00f), 4.4f, 58f);
            AddPointLight(root, "Light_DredgeFireGlow", new Vector3(SelvaVyrWorldData.ArenaCenterX, 14f, SelvaVyrWorldData.ArenaCenterZ + 20f), new Color(1.00f, 0.54f, 0.16f), 3.4f, 38f);
            AddPointLight(root, "Light_OuterOverlook_N", new Vector3(SelvaVyrWorldData.TrailNorthBx, 12f, SelvaVyrWorldData.TrailNorthBz - 10f), new Color(0.36f, 0.96f, 0.80f), 3.2f, 54f);
            AddPointLight(root, "Light_OuterOverlook_S", new Vector3(SelvaVyrWorldData.TrailSouthBx, 12f, SelvaVyrWorldData.TrailSouthBz + 10f), new Color(0.32f, 0.98f, 0.72f), 3.2f, 54f);
            AddPointLight(root, "Light_OuterOverlook_E", new Vector3(SelvaVyrWorldData.TrailEastBx - 10f, 12f, SelvaVyrWorldData.TrailEastBz), new Color(0.48f, 0.94f, 1.00f), 3.2f, 54f);
            AddPointLight(root, "Light_OuterOverlook_W", new Vector3(SelvaVyrWorldData.TrailWestBx + 10f, 12f, SelvaVyrWorldData.TrailWestBz), new Color(0.96f, 0.86f, 0.36f), 3.2f, 54f);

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
                SplatResolution = 1024,
                WorldSizeMeters = SelvaVyrWorldData.HalfExtentMeters * 2f
            };

            return PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                parent: root,
                namePrefix: "SelvaVyr",
                sizeMeters: SelvaVyrWorldData.HalfExtentMeters * 2f,
                sampleVisualY: SelvaVyrTerrainSculptRules.SampleTerrainSculptedY,
                sampleSoil: SelvaVyrTerrainSculptRules.ComputeSoilWeights,
                cfg: terrainCfg,
                chunksPerSide: 10,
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

            // === ANEL EXTERNO 2000m: 4 AMPLAS PONTES/TRILHAS DE RAIZES (N/S/E/W ate +-980m) + CONECTOR NORTE ===
            float outerY = SelvaVyrWorldData.OuterRingBaseFloorY;
            float outerW = SelvaVyrWorldData.OuterTrailHalfWidth * 2f;
            CreateRootWalkway(decksHost.transform, "OuterTrail_SpringNorthConnector",
                new Vector3(SelvaVyrWorldData.TrailNorthConnectorAx, SelvaVyrWorldData.TrailNorthConnectorStartY, SelvaVyrWorldData.TrailNorthConnectorAz),
                new Vector3(SelvaVyrWorldData.TrailNorthConnectorBx, outerY, SelvaVyrWorldData.TrailNorthConnectorBz),
                SelvaVyrWorldData.TrailNorthConnectorHalfWidth * 2f, mossDeckMat, barkRailMat);
            CreateRootWalkway(decksHost.transform, "OuterTrail_NorthHighway",
                new Vector3(SelvaVyrWorldData.TrailNorthAx, outerY, SelvaVyrWorldData.TrailNorthAz),
                new Vector3(SelvaVyrWorldData.TrailNorthBx, outerY, SelvaVyrWorldData.TrailNorthBz),
                outerW, mossDeckMat, barkRailMat);
            CreateRootWalkway(decksHost.transform, "OuterTrail_SouthHighway",
                new Vector3(SelvaVyrWorldData.TrailSouthAx, SelvaVyrWorldData.TrailSouthStartY, SelvaVyrWorldData.TrailSouthAz),
                new Vector3(SelvaVyrWorldData.TrailSouthBx, outerY, SelvaVyrWorldData.TrailSouthBz),
                outerW, mossDeckMat, barkRailMat);
            CreateRootWalkway(decksHost.transform, "OuterTrail_EastHighway",
                new Vector3(SelvaVyrWorldData.TrailEastAx, SelvaVyrWorldData.TrailEastStartY, SelvaVyrWorldData.TrailEastAz),
                new Vector3(SelvaVyrWorldData.TrailEastBx, outerY, SelvaVyrWorldData.TrailEastBz),
                outerW, mossDeckMat, barkRailMat);
            CreateRootWalkway(decksHost.transform, "OuterTrail_WestHighway",
                new Vector3(SelvaVyrWorldData.TrailWestAx, SelvaVyrWorldData.TrailWestStartY, SelvaVyrWorldData.TrailWestAz),
                new Vector3(SelvaVyrWorldData.TrailWestBx, outerY, SelvaVyrWorldData.TrailWestBz),
                outerW, mossDeckMat, barkRailMat);

            // Mirantes de borda em +-980m (N/S/E/W)
            float overlookR = SelvaVyrWorldData.OuterTrailHalfWidth;
            CreateEllipseDeck(decksHost.transform, "OuterOverlook_North", new Vector3(SelvaVyrWorldData.TrailNorthBx, outerY - 0.55f, SelvaVyrWorldData.TrailNorthBz), overlookR, overlookR, 1.1f, mossDeckMat, bioVeinMat);
            CreateEllipseDeck(decksHost.transform, "OuterOverlook_South", new Vector3(SelvaVyrWorldData.TrailSouthBx, outerY - 0.55f, SelvaVyrWorldData.TrailSouthBz), overlookR, overlookR, 1.1f, mossDeckMat, bioVeinMat);
            CreateEllipseDeck(decksHost.transform, "OuterOverlook_East", new Vector3(SelvaVyrWorldData.TrailEastBx, outerY - 0.55f, SelvaVyrWorldData.TrailEastBz), overlookR, overlookR, 1.1f, mossDeckMat, bioVeinMat);
            CreateEllipseDeck(decksHost.transform, "OuterOverlook_West", new Vector3(SelvaVyrWorldData.TrailWestBx, outerY - 0.55f, SelvaVyrWorldData.TrailWestBz), overlookR, overlookR, 1.1f, mossDeckMat, bioVeinMat);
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
            BindNormalMap(lagoonMat, "Textures/PBR/ground_pbr_06_liquid_aether_shallows_normal", 1.15f);
            if (lagoonMat.HasProperty("_BaseMap"))
                lagoonMat.SetTextureScale("_BaseMap", new Vector2(32f, 32f));
            if (lagoonMat.HasProperty("_MainTex"))
                lagoonMat.SetTextureScale("_MainTex", new Vector2(32f, 32f));
            built.PulsingVenomMaterials.Add(lagoonMat);

            var acidPoolMat = _loader.GetOrCreateOrganicMaterial(
                "VioletToxicAcidPool",
                new Color(0.62f, 0.24f, 0.96f, 1f),
                0.08f, 0.94f,
                new Color(0.68f, 0.22f, 1.00f) * 2.0f,
                "Textures/PBR/ground_pbr_06_liquid_aether_shallows");
            BindNormalMap(acidPoolMat, "Textures/PBR/ground_pbr_06_liquid_aether_shallows_normal", 1.55f);
            if (acidPoolMat.HasProperty("_BaseMap"))
                acidPoolMat.SetTextureScale("_BaseMap", new Vector2(3.2f, 3.2f));
            if (acidPoolMat.HasProperty("_MainTex"))
                acidPoolMat.SetTextureScale("_MainTex", new Vector2(3.2f, 3.2f));
            built.PulsingVenomMaterials.Add(acidPoolMat);

            var poolRimMat = _loader.GetOrCreateOrganicMaterial(
                "ToxicPoolMossRim",
                new Color(0.16f, 0.22f, 0.18f, 1f),
                0.06f, 0.34f,
                new Color(0.14f, 0.42f, 0.26f) * 0.28f,
                "Textures/PBR/ground_mud");

            // Grande Lagoa Bioluminescente Central sob a Copa-Mae + rios acidos
            CreateAcidPoolDisc(venomHost.transform, "VenomLagoon_CentralDelta", new Vector3(0f, -3.6f, 0f), 240f, lagoonMat);
            CreateGlowSlab(venomHost.transform, "VenomRiver_South", new Vector3(-10f, -3.8f, -335f), new Vector3(88f, 0.4f, 320f), lagoonMat);
            CreateGlowSlab(venomHost.transform, "VenomRiver_East", new Vector3(332f, -3.8f, -122f), new Vector3(280f, 0.4f, 60f), lagoonMat);
            CreateGlowSlab(venomHost.transform, "VenomRiver_West", new Vector3(-332f, -3.8f, 178f), new Vector3(280f, 0.4f, 56f), lagoonMat);
            CreateAcidPoolDisc(venomHost.transform, "VenomBasin_DredgeMoat", new Vector3(SelvaVyrWorldData.ArenaCenterX, -3.4f, SelvaVyrWorldData.ArenaCenterZ), SelvaVyrWorldData.ArenaRadius + 38f, lagoonMat);

            // 4 Cascatas Turquesa: oculta blocos Cube estaticos quando o FBX real vy_venom_waterfall_a esta presente (posicionado no dresser com penhasco!)
            bool hasWaterfallFbx = Resources.Load<GameObject>("Models/EnvironmentKit/Phase6/vy_venom_waterfall_a") != null;
            if (!hasWaterfallFbx)
            {
                CreateWaterfallCurtain(venomHost.transform, "BioWaterfall_SW", new Vector3(-90.3f, 12f, -202.8f), new Vector3(14f, 32f, 3.0f), 24f, lagoonMat);
                CreateWaterfallCurtain(venomHost.transform, "BioWaterfall_SE", new Vector3(90.3f, 12f, -202.8f), new Vector3(14f, 32f, 3.0f), -24f, lagoonMat);
                CreateWaterfallCurtain(venomHost.transform, "BioWaterfall_NW", new Vector3(-90.3f, 12f, 202.8f), new Vector3(14f, 32f, 3.0f), 156f, lagoonMat);
                CreateWaterfallCurtain(venomHost.transform, "BioWaterfall_NE", new Vector3(181.2f, 12f, 131.7f), new Vector3(14f, 32f, 3.0f), -126f, lagoonMat);
            }

            // 6 Pocas superficiais de veneno acido alinhadas 1:1 com IsSurfaceAcidVenomPool (todas dentro de norm <= 0.82)
            CreateBubblingAcidPool(venomHost.transform, "AcidPool_Mangrove_1", new Vector3(260f, 1.26f, -252f), 12.0f, acidPoolMat, poolRimMat);
            CreateBubblingAcidPool(venomHost.transform, "AcidPool_Mangrove_2", new Vector3(322f, 1.26f, -318f), 11.5f, acidPoolMat, poolRimMat);
            CreateBubblingAcidPool(venomHost.transform, "AcidPool_Delta_Outer", new Vector3(-318f, 0.06f, -302f), 9.5f, acidPoolMat, poolRimMat);
            CreateBubblingAcidPool(venomHost.transform, "AcidPool_Mushrooms_Outer", new Vector3(-398f, 2.06f, 22f), 11.0f, acidPoolMat, poolRimMat);
            CreateBubblingAcidPool(venomHost.transform, "AcidPool_Dredge_Entry", new Vector3(60f, 4.06f, 242f), 7.5f, acidPoolMat, poolRimMat);
            CreateBubblingAcidPool(venomHost.transform, "AcidPool_Nursery_Edge", new Vector3(304f, 2.66f, 122f), 9.5f, acidPoolMat, poolRimMat);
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
            CreateSkyOrb(skyHost.transform, "SkyMoon_Primary", new Vector3(-480f, 520f, 1280f), 84f, moonMat);
            CreateSkyOrb(skyHost.transform, "SkyMoon_Secondary", new Vector3(-220f, 580f, 1360f), 44f, moonMat);

            // 28 Aguas-Vivas Bioluminescentes flutuando entre as 6 ilhas, a Copa-Mae e o anel externo (R=115..780m)
            var jellyBellMat = _loader.GetOrCreateOrganicMaterial(
                "BioJellyfishBell", new Color(0.88f, 0.96f, 0.78f, 1f), 0.1f, 0.92f, new Color(0.88f, 0.95f, 0.62f) * 2.1f);

            const int jellyfishCount = 28;
            for (int i = 0; i < jellyfishCount; i++)
            {
                float ang = (i / (float)jellyfishCount) * Mathf.PI * 2f;
                float rad = i < 18 ? (115f + (i % 4) * 78f) : (480f + (i % 4) * 95f);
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
            var vfxHost = new GameObject("Vfx_SelvaVyr_AtmosphereAndHabitats");
            vfxHost.transform.SetParent(root, false);

            var pollenMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_SelvaVyr_GoldenPollen", new Color(0.96f, 0.92f, 0.48f, 0.88f), additive: true);
            var sporeMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_SelvaVyr_AcidSpores", new Color(0.46f, 0.94f, 0.72f, 0.78f), additive: true);
            var emberMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_SelvaVyr_DredgeEmbers", new Color(1.00f, 0.56f, 0.16f, 0.92f), additive: true);
            var mistMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_SelvaVyr_VenomMist", new Color(0.30f, 0.84f, 0.62f, 0.28f), additive: false);
            var violetMistMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_SelvaVyr_VioletMist", new Color(0.56f, 0.24f, 0.92f, 0.26f), additive: false);

            // Emissores densos locais por habitat (elimina caixa esparsa de 840-880m!)
            // 1. Delta dos Esporos SW
            CreateHabitatParticleEmitter(vfxHost.transform, "Vfx_Delta_Pollen", new Vector3(SelvaVyrWorldData.DeltaCenterX, 6.0f, SelvaVyrWorldData.DeltaCenterZ),
                new Vector3(110f, 12f, 110f), 160, 24f, new Vector2(0.22f, 0.55f), new Vector2(0.4f, 1.4f), new Vector2(0.5f, 1.5f),
                new Color(0.98f, 0.90f, 0.36f, 0.90f), new Color(0.22f, 0.96f, 0.72f, 0.86f), pollenMat);
            CreateHabitatParticleEmitter(vfxHost.transform, "Vfx_Delta_Mist", new Vector3(SelvaVyrWorldData.DeltaCenterX, 1.4f, SelvaVyrWorldData.DeltaCenterZ),
                new Vector3(120f, 3.2f, 120f), 90, 14f, new Vector2(2.4f, 4.8f), new Vector2(0.2f, 0.7f), new Vector2(0.05f, 0.2f),
                new Color(0.16f, 0.82f, 0.58f, 0.26f), new Color(0.10f, 0.58f, 0.52f, 0.20f), mistMat);

            // 2. Manguezal Acido SE
            CreateHabitatParticleEmitter(vfxHost.transform, "Vfx_Mangrove_AcidSpores", new Vector3(SelvaVyrWorldData.MangroveCenterX, 6.5f, SelvaVyrWorldData.MangroveCenterZ),
                new Vector3(115f, 12f, 115f), 150, 22f, new Vector2(0.22f, 0.52f), new Vector2(0.4f, 1.3f), new Vector2(0.3f, 1.2f),
                new Color(0.66f, 0.28f, 0.98f, 0.88f), new Color(0.26f, 0.88f, 0.76f, 0.82f), sporeMat);
            CreateHabitatParticleEmitter(vfxHost.transform, "Vfx_Mangrove_ToxicMist", new Vector3(SelvaVyrWorldData.MangroveCenterX, 2.2f, SelvaVyrWorldData.MangroveCenterZ),
                new Vector3(125f, 3.5f, 125f), 110, 18f, new Vector2(2.6f, 5.2f), new Vector2(0.2f, 0.6f), new Vector2(0.05f, 0.18f),
                new Color(0.50f, 0.22f, 0.88f, 0.30f), new Color(0.16f, 0.72f, 0.58f, 0.22f), violetMistMat);

            // 3. Floresta de Cogumelos W
            CreateHabitatParticleEmitter(vfxHost.transform, "Vfx_Mushrooms_GoldenSpores", new Vector3(SelvaVyrWorldData.MushroomCenterX, 7.5f, SelvaVyrWorldData.MushroomCenterZ),
                new Vector3(110f, 14f, 125f), 170, 26f, new Vector2(0.24f, 0.58f), new Vector2(0.4f, 1.4f), new Vector2(0.5f, 1.5f),
                new Color(1.00f, 0.88f, 0.30f, 0.94f), new Color(0.58f, 0.98f, 0.52f, 0.86f), pollenMat);
            CreateHabitatParticleEmitter(vfxHost.transform, "Vfx_Mushrooms_Mist", new Vector3(SelvaVyrWorldData.MushroomCenterX, 2.8f, SelvaVyrWorldData.MushroomCenterZ),
                new Vector3(110f, 3.4f, 120f), 90, 14f, new Vector2(2.4f, 4.6f), new Vector2(0.2f, 0.65f), new Vector2(0.05f, 0.22f),
                new Color(0.26f, 0.86f, 0.54f, 0.26f), new Color(0.52f, 0.84f, 0.30f, 0.18f), mistMat);

            // 4. Passarelas Altas da Copa-Mae (Y = +18m)
            CreateHabitatParticleEmitter(vfxHost.transform, "Vfx_Canopy_FireflyPollen", new Vector3(0f, SelvaVyrWorldData.CanopyElevationY + 6.5f, 0f),
                new Vector3(155f, 16f, 155f), 180, 28f, new Vector2(0.26f, 0.62f), new Vector2(0.5f, 1.6f), new Vector2(0.4f, 1.3f),
                new Color(1.00f, 0.92f, 0.42f, 0.94f), new Color(0.28f, 1.00f, 0.80f, 0.90f), pollenMat);
            CreateHabitatParticleEmitter(vfxHost.transform, "Vfx_Canopy_LagoonMist", new Vector3(0f, -1.2f, 0f),
                new Vector3(180f, 4.0f, 180f), 110, 16f, new Vector2(4.2f, 7.6f), new Vector2(0.25f, 0.8f), new Vector2(0.08f, 0.28f),
                new Color(0.14f, 0.88f, 0.72f, 0.24f), new Color(0.18f, 0.66f, 0.74f, 0.18f), mistMat);

            // 5. Bercario Draconico E
            CreateHabitatParticleEmitter(vfxHost.transform, "Vfx_Nursery_PrismMotes", new Vector3(SelvaVyrWorldData.NurseryCenterX, 7.5f, SelvaVyrWorldData.NurseryCenterZ),
                new Vector3(105f, 14f, 120f), 160, 24f, new Vector2(0.22f, 0.54f), new Vector2(0.4f, 1.3f), new Vector2(0.4f, 1.2f),
                new Color(0.52f, 0.96f, 1.00f, 0.92f), new Color(0.92f, 1.00f, 0.88f, 0.86f), sporeMat);

            // 6. Fonte Ancestral de Nectar NW
            CreateHabitatParticleEmitter(vfxHost.transform, "Vfx_Spring_NectarMotes", new Vector3(SelvaVyrWorldData.SpringCenterX, 7.2f, SelvaVyrWorldData.SpringCenterZ),
                new Vector3(105f, 13f, 105f), 160, 24f, new Vector2(0.22f, 0.56f), new Vector2(0.35f, 1.2f), new Vector2(0.45f, 1.4f),
                new Color(0.54f, 1.00f, 0.78f, 0.92f), new Color(0.98f, 0.90f, 0.42f, 0.84f), pollenMat);

            // 7. Antecamara & Arena da Draga Incendiaria (brasas laranja-ambar vs nevoa alquimica violeta)
            CreateHabitatParticleEmitter(vfxHost.transform, "Vfx_Dredge_IncendiaryEmbers", new Vector3(SelvaVyrWorldData.ArenaCenterX, 8.5f, 344f),
                new Vector3(115f, 10f, 135f), 180, 30f, new Vector2(0.18f, 0.46f), new Vector2(0.8f, 2.4f), new Vector2(2.2f, 4.8f),
                new Color(1.00f, 0.62f, 0.16f, 0.96f), new Color(0.98f, 0.28f, 0.10f, 0.88f), emberMat);
            CreateHabitatParticleEmitter(vfxHost.transform, "Vfx_Dredge_AlchemicalMist", new Vector3(SelvaVyrWorldData.ArenaCenterX, 4.8f, 355f),
                new Vector3(135f, 4.0f, 150f), 120, 18f, new Vector2(2.8f, 5.8f), new Vector2(0.2f, 0.8f), new Vector2(0.1f, 0.35f),
                new Color(0.58f, 0.20f, 0.92f, 0.30f), new Color(0.84f, 0.38f, 0.18f, 0.20f), violetMistMat);

            // Cartoes volumetricos diagonais de raios de copa (PD_CavernVolumetricGodRay)
            BuildVolumetricCanopyShaftsAndMistBlankets(vfxHost.transform);
        }

        private static void BuildVolumetricCanopyShaftsAndMistBlankets(Transform parent)
        {
            Shader godRayShader = Resources.Load<Shader>("Shaders/Environment/PD_CavernVolumetricGodRay")
                               ?? Shader.Find("PlanetDiscover/Environment/CavernVolumetricGodRay");
            if (godRayShader != null)
            {
                var baseRayMat = new Material(godRayShader) { name = "MAT_SelvaVyr_CanopyGodRay" };
                Mesh vertQuad = GetVerticalQuadMesh();
                var mpb = new MaterialPropertyBlock();

                var shafts = new (string Name, Vector3 Pos, float Width, float Height, Color ColA, Color ColB, float Intensity, float Seed)[]
                {
                    ("Shaft_Delta_01",    new Vector3(-316f, 18f, -356f), 26f, 42f, new Color(0.32f, 0.96f, 0.78f, 1f), new Color(1.00f, 0.94f, 0.68f, 1f), 0.44f, 1.1f),
                    ("Shaft_Delta_02",    new Vector3(-284f, 17f, -326f), 22f, 38f, new Color(0.42f, 0.98f, 0.80f, 1f), new Color(0.96f, 0.96f, 0.74f, 1f), 0.38f, 2.3f),
                    ("Shaft_Mangrove_01", new Vector3(276f,  19f, -292f), 24f, 42f, new Color(0.46f, 0.78f, 1.00f, 1f), new Color(0.76f, 0.56f, 1.00f, 1f), 0.40f, 3.7f),
                    ("Shaft_Mushroom_01", new Vector3(-348f, 20f,   36f), 28f, 44f, new Color(0.96f, 0.88f, 0.42f, 1f), new Color(0.42f, 0.98f, 0.68f, 1f), 0.46f, 4.9f),
                    ("Shaft_Mushroom_02", new Vector3(-368f, 19f,   88f), 22f, 40f, new Color(0.88f, 0.92f, 0.46f, 1f), new Color(0.36f, 0.94f, 0.70f, 1f), 0.38f, 6.2f),
                    ("Shaft_Canopy_01",   new Vector3( -12f, 36f,   12f), 34f, 48f, new Color(0.38f, 1.00f, 0.82f, 1f), new Color(1.00f, 0.94f, 0.64f, 1f), 0.50f, 7.5f),
                    ("Shaft_Canopy_02",   new Vector3(  24f, 35f,  -18f), 28f, 44f, new Color(0.30f, 0.96f, 0.78f, 1f), new Color(0.96f, 0.92f, 0.70f, 1f), 0.42f, 8.8f),
                    ("Shaft_Nursery_01",  new Vector3( 342f, 20f,   76f), 26f, 42f, new Color(0.48f, 0.96f, 1.00f, 1f), new Color(0.94f, 1.00f, 0.90f, 1f), 0.48f, 10.1f),
                    ("Shaft_Nursery_02",  new Vector3( 318f, 19f,   38f), 22f, 38f, new Color(0.42f, 0.92f, 1.00f, 1f), new Color(0.80f, 1.00f, 0.96f, 1f), 0.38f, 11.4f),
                    ("Shaft_Spring_01",   new Vector3(-284f, 20f,  316f), 26f, 42f, new Color(0.56f, 1.00f, 0.78f, 1f), new Color(1.00f, 0.94f, 0.66f, 1f), 0.46f, 12.7f),
                    ("Shaft_Spring_02",   new Vector3(-254f, 19f,  286f), 20f, 38f, new Color(0.48f, 0.98f, 0.76f, 1f), new Color(0.92f, 0.98f, 0.74f, 1f), 0.38f, 13.9f),
                    ("Shaft_Dredge_01",   new Vector3(  60f, 24f,  368f), 32f, 48f, new Color(0.82f, 0.38f, 1.00f, 1f), new Color(1.00f, 0.62f, 0.24f, 1f), 0.44f, 15.2f),
                };

                var shaftsHost = new GameObject("Volumetric_CanopyGodRays");
                shaftsHost.transform.SetParent(parent, false);
                for (int i = 0; i < shafts.Length; i++)
                {
                    var sh = shafts[i];
                    var cluster = new GameObject(sh.Name);
                    cluster.transform.SetParent(shaftsHost.transform, false);
                    cluster.transform.position = sh.Pos;
                    cluster.transform.rotation = Quaternion.Euler(22f, -32f, 12f);

                    mpb.Clear();
                    mpb.SetColor("_Color", sh.ColA);
                    mpb.SetColor("_SecondaryColor", sh.ColB);
                    mpb.SetFloat("_Intensity", sh.Intensity);
                    mpb.SetFloat("_StreakCount", 3.6f);
                    mpb.SetFloat("_PhaseOffset", sh.Seed);
                    mpb.SetFloat("_FarFade", 280f);

                    for (int p = 0; p < 3; p++)
                    {
                        var card = new GameObject($"RayPlane_{p}");
                        card.transform.SetParent(cluster.transform, false);
                        card.transform.localRotation = Quaternion.Euler(0f, p * 60f, 0f);
                        card.transform.localScale = new Vector3(sh.Width, sh.Height, 1f);
                        var mf = card.AddComponent<MeshFilter>();
                        mf.sharedMesh = vertQuad;
                        var mr = card.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = baseRayMat;
                        mr.SetPropertyBlock(mpb);
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                    }
                }
            }

            Shader mistShader = Resources.Load<Shader>("Shaders/Environment/PD_CavernVolumetricMist")
                             ?? Shader.Find("PlanetDiscover/Environment/CavernVolumetricMist");
            if (mistShader != null)
            {
                var baseMistMat = new Material(mistShader) { name = "MAT_SelvaVyr_VolumetricMistBlanket" };
                Mesh horizQuad = GetHorizontalQuadMesh();
                var mpb = new MaterialPropertyBlock();

                var blankets = new (string Name, Vector3 Pos, float Diameter, Color Core, Color Edge, float Density, float Seed)[]
                {
                    // Lagoon waterfall plunge mist blankets
                    ("Mist_Waterfall_SW", new Vector3(-86f,  -2.2f, -196f), 44f, new Color(0.26f, 0.96f, 0.84f, 0.42f), new Color(0.10f, 0.56f, 0.52f, 0.16f), 0.78f, 1.3f),
                    ("Mist_Waterfall_SE", new Vector3( 86f,  -2.2f, -196f), 44f, new Color(0.26f, 0.96f, 0.84f, 0.42f), new Color(0.10f, 0.56f, 0.52f, 0.16f), 0.78f, 2.7f),
                    ("Mist_Waterfall_NW", new Vector3(-86f,  -2.2f,  196f), 46f, new Color(0.28f, 0.96f, 0.84f, 0.42f), new Color(0.12f, 0.54f, 0.52f, 0.16f), 0.78f, 4.1f),
                    ("Mist_Waterfall_NE", new Vector3(174f,  -2.2f,  126f), 46f, new Color(0.28f, 0.96f, 0.84f, 0.42f), new Color(0.12f, 0.54f, 0.52f, 0.16f), 0.78f, 5.5f),
                    // Toxic blankets hovering over all 6 acid pools
                    ("Mist_Pool_Mangrove1", new Vector3(260f, 1.85f, -252f), 28f, new Color(0.66f, 0.24f, 0.98f, 0.40f), new Color(0.18f, 0.78f, 0.56f, 0.14f), 0.70f, 6.2f),
                    ("Mist_Pool_Mangrove2", new Vector3(322f, 1.85f, -318f), 27f, new Color(0.66f, 0.24f, 0.98f, 0.40f), new Color(0.18f, 0.78f, 0.56f, 0.14f), 0.70f, 7.4f),
                    ("Mist_Pool_Delta",     new Vector3(-318f, 0.65f, -302f), 23f, new Color(0.62f, 0.24f, 0.96f, 0.38f), new Color(0.16f, 0.80f, 0.60f, 0.14f), 0.68f, 8.6f),
                    ("Mist_Pool_Mushrooms", new Vector3(-398f, 2.65f,   22f), 26f, new Color(0.66f, 0.26f, 0.98f, 0.40f), new Color(0.44f, 0.86f, 0.38f, 0.14f), 0.70f, 9.8f),
                    ("Mist_Pool_Dredge",    new Vector3(  60f, 4.65f,  242f), 20f, new Color(0.72f, 0.26f, 0.98f, 0.42f), new Color(0.92f, 0.42f, 0.18f, 0.14f), 0.72f, 11.0f),
                    ("Mist_Pool_Nursery",   new Vector3( 304f, 3.25f,  122f), 23f, new Color(0.56f, 0.28f, 0.98f, 0.38f), new Color(0.26f, 0.88f, 0.92f, 0.14f), 0.68f, 12.2f),
                    // Dredge moat toxic & ash haze
                    ("Mist_DredgeMoat_W",   new Vector3( -12f, -1.5f, 370f), 68f, new Color(0.56f, 0.20f, 0.88f, 0.36f), new Color(0.76f, 0.34f, 0.14f, 0.14f), 0.66f, 13.5f),
                    ("Mist_DredgeMoat_E",   new Vector3( 132f, -1.5f, 370f), 68f, new Color(0.56f, 0.20f, 0.88f, 0.36f), new Color(0.76f, 0.34f, 0.14f, 0.14f), 0.66f, 14.9f),
                };

                var mistHost = new GameObject("Volumetric_MistBlankets");
                mistHost.transform.SetParent(parent, false);
                for (int i = 0; i < blankets.Length; i++)
                {
                    var b = blankets[i];
                    var go = new GameObject(b.Name);
                    go.transform.SetParent(mistHost.transform, false);
                    go.transform.position = b.Pos;
                    go.transform.localScale = new Vector3(b.Diameter, 1f, b.Diameter);
                    var mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = horizQuad;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = baseMistMat;
                    mpb.Clear();
                    mpb.SetColor("_CoreColor", b.Core);
                    mpb.SetColor("_EdgeColor", b.Edge);
                    mpb.SetFloat("_Density", b.Density);
                    mpb.SetFloat("_NoiseScale", 2.6f);
                    mpb.SetFloat("_PhaseOffset", b.Seed);
                    mpb.SetFloat("_FarFade", 280f);
                    mr.SetPropertyBlock(mpb);
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }
        }

        private static void CreateHabitatParticleEmitter(
            Transform parent,
            string name,
            Vector3 pos,
            Vector3 boxScale,
            int maxParticles,
            float rate,
            Vector2 sizeRange,
            Vector2 speedRange,
            Vector2 riseRange,
            Color colorA,
            Color colorB,
            Material particleMat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 8.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedRange.x, speedRange.y);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeRange.x, sizeRange.y);
            main.maxParticles = maxParticles;
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxScale;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(riseRange.x, riseRange.y);
            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (ren != null && particleMat != null)
            {
                ren.sharedMaterial = particleMat;
                ren.shadowCastingMode = ShadowCastingMode.Off;
                ren.receiveShadows = false;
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
                        var barrier = new GameObject("DredgeSporeBarrier_ToxicLock");
                        barrier.transform.SetParent(pop.RootObject.transform, false);
                        barrier.transform.localPosition = Vector3.zero;

                        var gateCollider = barrier.AddComponent<BoxCollider>();
                        gateCollider.center = new Vector3(0f, 4.6f, 0f);
                        gateCollider.size = new Vector3(38f, 9.5f, 1.6f);

                        // Camada 1: Veu energetico translucido com textura liquida toxica
                        var innerVeil = new GameObject("EnergyVeil_Inner");
                        innerVeil.transform.SetParent(barrier.transform, false);
                        innerVeil.transform.localPosition = new Vector3(0f, 4.6f, 0f);
                        innerVeil.transform.localScale = new Vector3(37.6f, 9.2f, 1f);
                        var innerMf = innerVeil.AddComponent<MeshFilter>();
                        innerMf.sharedMesh = GetVerticalQuadMesh();
                        var innerMr = innerVeil.AddComponent<MeshRenderer>();
                        var innerMat = BiomeVisualPolishUtility.CreateTranslucentEnergyBarrierMaterial(
                            "MAT_SelvaVyr_SporeBarrierLock",
                            new Color(0.46f, 0.16f, 0.84f, 0.28f),
                            new Color(0.38f, 0.88f, 0.62f) * 1.15f);
                        if (innerMat != null)
                        {
                            var veilTex = Resources.Load<Texture2D>("Textures/PBR/ground_pbr_06_liquid_aether_shallows");
                            if (veilTex != null && innerMat.HasProperty("_BaseMap"))
                            {
                                innerMat.SetTexture("_BaseMap", veilTex);
                                innerMat.SetTextureScale("_BaseMap", new Vector2(5f, 2f));
                            }
                            innerMr.sharedMaterial = innerMat;
                        }
                        innerMr.shadowCastingMode = ShadowCastingMode.Off;
                        innerMr.receiveShadows = false;

                        // Camada 2: Cortina volumetrica de esporos/nevoa toxica (PD_CavernVolumetricMist)
                        Shader mistSh = Resources.Load<Shader>("Shaders/Environment/PD_CavernVolumetricMist")
                                     ?? Shader.Find("PlanetDiscover/Environment/CavernVolumetricMist");
                        if (mistSh != null)
                        {
                            var outerMist = new GameObject("SporeMistCurtain_Outer");
                            outerMist.transform.SetParent(barrier.transform, false);
                            outerMist.transform.localPosition = new Vector3(0f, 4.8f, 0.35f);
                            outerMist.transform.localScale = new Vector3(40f, 10.6f, 1f);
                            var mMf = outerMist.AddComponent<MeshFilter>();
                            mMf.sharedMesh = GetVerticalQuadMesh();
                            var mMr = outerMist.AddComponent<MeshRenderer>();
                            var mMat = new Material(mistSh) { name = "MAT_SelvaVyr_BarrierMistCurtain" };
                            mMat.SetColor("_CoreColor", new Color(0.56f, 0.20f, 0.96f, 0.48f));
                            mMat.SetColor("_EdgeColor", new Color(0.24f, 0.90f, 0.62f, 0.16f));
                            mMat.SetFloat("_Density", 0.95f);
                            mMat.SetFloat("_NoiseScale", 3.2f);
                            mMat.SetFloat("_FarFade", 240f);
                            mMr.sharedMaterial = mMat;
                            mMr.shadowCastingMode = ShadowCastingMode.Off;
                            mMr.receiveShadows = false;
                        }

                        // Camada 3: Pilares de raiz carbonizada + nervuras energeticas entrelaçadas
                        var vineFrameMat = _loader.GetOrCreateOrganicMaterial(
                            "BarrierScorchedVine", new Color(0.18f, 0.15f, 0.13f, 1f), 0.16f, 0.30f,
                            new Color(0.20f, 0.56f, 0.38f) * 0.22f, "Textures/PBR/mat_tree_bark");
                        var ribGlowMat = _loader.GetOrCreateOrganicMaterial(
                            "BarrierEnergyRib", new Color(0.32f, 0.96f, 0.70f, 1f), 0.12f, 0.88f,
                            new Color(0.44f, 0.96f, 0.72f) * 1.9f);
                        var emberRibMat = _loader.GetOrCreateOrganicMaterial(
                            "BarrierEmberAccent", new Color(1.00f, 0.48f, 0.14f, 1f), 0.12f, 0.86f,
                            new Color(1.00f, 0.48f, 0.12f) * 1.8f);

                        float[] pillarXs = { -18.5f, -9.5f, 9.5f, 18.5f };
                        for (int p = 0; p < pillarXs.Length; p++)
                        {
                            var col = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
                            col.name = $"BarrierVinePillar_{p:00}";
                            DestroySafe(col.GetComponent<Collider>());
                            col.transform.SetParent(barrier.transform, false);
                            bool outer = p == 0 || p == 3;
                            col.transform.localPosition = new Vector3(pillarXs[p], outer ? 5.2f : 4.6f, 0f);
                            col.transform.localRotation = Quaternion.Euler(0f, 0f, outer ? (p == 0 ? -5f : 5f) : (p == 1 ? 8f : -8f));
                            col.transform.localScale = new Vector3(outer ? 1.55f : 0.85f, outer ? 5.4f : 4.8f, outer ? 1.55f : 0.85f);
                            col.GetComponent<MeshRenderer>().sharedMaterial = vineFrameMat;
                        }

                        var lintel = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
                        lintel.name = "BarrierVineLintel";
                        DestroySafe(lintel.GetComponent<Collider>());
                        lintel.transform.SetParent(barrier.transform, false);
                        lintel.transform.localPosition = new Vector3(0f, 9.5f, 0f);
                        lintel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                        lintel.transform.localScale = new Vector3(1.1f, 19.6f, 1.3f);
                        lintel.GetComponent<MeshRenderer>().sharedMaterial = vineFrameMat;

                        for (int r = 0; r < 3; r++)
                        {
                            var rib = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                            rib.name = $"BarrierEnergyRib_{r:00}";
                            DestroySafe(rib.GetComponent<Collider>());
                            rib.transform.SetParent(barrier.transform, false);
                            rib.transform.localPosition = new Vector3(0f, 2.2f + r * 2.5f, r == 1 ? -0.22f : 0.22f);
                            rib.transform.localScale = new Vector3(37.2f, 0.26f, 0.18f);
                            var rmr = rib.GetComponent<MeshRenderer>();
                            rmr.sharedMaterial = r == 1 ? emberRibMat : ribGlowMat;
                            rmr.shadowCastingMode = ShadowCastingMode.Off;
                        }

                        // Camada 4: Emissores laterais de brasas da Draga vs esporos toxicos centrais
                        var bEmberMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_SelvaVyr_BarrierEmber", new Color(1.00f, 0.56f, 0.16f, 0.92f), additive: true);
                        var bSporeMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_SelvaVyr_BarrierSpore", new Color(0.46f, 0.96f, 0.72f, 0.85f), additive: true);
                        CreateHabitatParticleEmitter(barrier.transform, "BarrierVfx_Embers_L", new Vector3(-13.5f, 1.2f, 0f),
                            new Vector3(8f, 2.2f, 1.8f), 60, 14f, new Vector2(0.16f, 0.36f), new Vector2(0.6f, 1.8f), new Vector2(1.8f, 3.8f),
                            new Color(1.00f, 0.58f, 0.16f, 0.95f), new Color(0.98f, 0.24f, 0.10f, 0.85f), bEmberMat);
                        CreateHabitatParticleEmitter(barrier.transform, "BarrierVfx_Embers_R", new Vector3(13.5f, 1.2f, 0f),
                            new Vector3(8f, 2.2f, 1.8f), 60, 14f, new Vector2(0.16f, 0.36f), new Vector2(0.6f, 1.8f), new Vector2(1.8f, 3.8f),
                            new Color(1.00f, 0.58f, 0.16f, 0.95f), new Color(0.98f, 0.24f, 0.10f, 0.85f), bEmberMat);
                        CreateHabitatParticleEmitter(barrier.transform, "BarrierVfx_ToxicSpores_Center", new Vector3(0f, 3.8f, 0f),
                            new Vector3(24f, 6.2f, 2.0f), 85, 18f, new Vector2(0.24f, 0.58f), new Vector2(0.3f, 0.9f), new Vector2(0.5f, 1.6f),
                            new Color(0.66f, 0.24f, 0.98f, 0.88f), new Color(0.26f, 0.96f, 0.68f, 0.84f), bSporeMat);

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

        private static Mesh s_verticalQuadMesh;
        private static Mesh s_horizontalQuadMesh;

        private static void BindNormalMap(Material mat, string normalResourcePath, float bumpScale)
        {
            if (mat == null || string.IsNullOrEmpty(normalResourcePath)) return;
            var nrm = Resources.Load<Texture2D>(normalResourcePath);
            if (nrm == null) return;
            if (mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", nrm);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_BumpScale"))
                mat.SetFloat("_BumpScale", bumpScale);
        }

        private static void CreateBubblingAcidPool(Transform parent, string name, Vector3 pos, float radius, Material poolMat, Material rimMat)
        {
            var pool = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            pool.name = name;
            DestroySafe(pool.GetComponent<Collider>());
            pool.transform.SetParent(parent, false);
            pool.transform.position = pos;
            pool.transform.localScale = new Vector3(radius * 2f, 0.05f, radius * 2f);
            var mr = pool.GetComponent<MeshRenderer>();
            mr.sharedMaterial = poolMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            if (rimMat != null)
            {
                var rim = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
                rim.name = name + "_RimCollar";
                DestroySafe(rim.GetComponent<Collider>());
                rim.transform.SetParent(pool.transform, false);
                rim.transform.localPosition = new Vector3(0f, -0.35f, 0f);
                rim.transform.localScale = new Vector3(1.10f, 0.72f, 1.10f);
                var rmr = rim.GetComponent<MeshRenderer>();
                rmr.sharedMaterial = rimMat;
                rmr.receiveShadows = true;
            }

            var bubbleGo = new GameObject(name + "_BubblesVfx");
            bubbleGo.transform.SetParent(parent, false);
            bubbleGo.transform.position = pos + Vector3.up * 0.14f;
            var ps = bubbleGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.72f);
            main.maxParticles = 45;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.76f, 0.30f, 1.00f, 0.90f),
                new Color(0.42f, 0.98f, 0.56f, 0.80f));
            var em = ps.emission;
            em.rateOverTime = 9f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = Mathf.Max(1.0f, radius * 0.82f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(0.45f, 1.35f);
            var pRen = bubbleGo.GetComponent<ParticleSystemRenderer>();
            if (pRen != null)
            {
                var bMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_SelvaVyr_AcidBubbles", new Color(0.76f, 0.34f, 1.00f, 0.88f), additive: true);
                if (bMat != null) pRen.sharedMaterial = bMat;
                pRen.shadowCastingMode = ShadowCastingMode.Off;
                pRen.receiveShadows = false;
            }
        }

        private static Mesh GetVerticalQuadMesh()
        {
            if (s_verticalQuadMesh != null) return s_verticalQuadMesh;
            var mesh = new Mesh { name = "SelvaVyr_VerticalVolumetricQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
            };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            s_verticalQuadMesh = mesh;
            return mesh;
        }

        private static Mesh GetHorizontalQuadMesh()
        {
            if (s_horizontalQuadMesh != null) return s_horizontalQuadMesh;
            var mesh = new Mesh { name = "SelvaVyr_HorizontalVolumetricQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3(-0.5f, 0f,  0.5f),
            };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            s_horizontalQuadMesh = mesh;
            return mesh;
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
