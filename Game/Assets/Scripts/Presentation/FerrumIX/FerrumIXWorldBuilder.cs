using System;
using System.Collections.Generic;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.AureaNexo;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.FerrumIX
{
    /// <summary>Estação interativa [F] oficial de Ferrum-IX (100% compatível com <see cref="InteractableVisualGuard"/>).</summary>
    public sealed class FerrumIXInteractableStation : MonoBehaviour, IWorldInteractable
    {
        public string SlotId = "";
        public FerrumIXInteractKind InteractKind;
        public string InteractRefId = "";
        public float SearchRadiusMeters = 4.6f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    public sealed class FerrumIXBuiltWorld
    {
        public GameObject WorldRoot;
        public Transform LoreShrinesHost;
        public OpenWorldTerrainBuildResult TerrainBuild;
        public FerrumIXAssetLoadReport AssetReport;
        public EndlessHorizonVistaController HorizonVista;
        public ProceduralFoliageCarpetController FoliageCarpet;
        public readonly List<FerrumIXInteractableStation> Interactables = new List<FerrumIXInteractableStation>();
        public readonly Dictionary<FerrumIXInteractKind, Renderer> ManometerBeacons = new Dictionary<FerrumIXInteractKind, Renderer>();
        public readonly Dictionary<string, GameObject> ChestRoots = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, CheckpointMonolithVisual> Checkpoints = new Dictionary<string, CheckpointMonolithVisual>(StringComparer.OrdinalIgnoreCase);
        public GameObject BlastGateVisualRoot;
        public Vector3 BlastGateClosedPosition;
        public GameObject BlastGateEnergyBarrier;
        public GameObject KineticCrystalAltarRoot;
        public GameObject DanteNpcRoot;
        public GameObject NedaNpcRoot;
        public readonly List<Transform> OrbitalRings = new List<Transform>();
        public readonly List<(Transform Ship, float Angle, float Radius, float Height, float Speed)> SkyFreighters =
            new List<(Transform, float, float, float, float)>();
        public readonly List<Material> AnimatedLavaMaterials = new List<Material>();
    }

    /// <summary>
    /// Construtor 3D AAA da <b>3ª Fase — Ferrum-IX (1000m × 1000m · Caldeira Vulcânica em Espiral Descendente)</b>:
    /// terreno particionado 6x6 via <see cref="PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain"/>,
    /// estradas espirais descendo do NO (Y=+24m) até a Arena SE do General Kargos (Y=0m),
    /// rios e cascatas de ferro líquido, trincheiras ácidas na Cúpula Sul, anéis orbitais colossais,
    /// tapete procedural GPU de 1000m, dressing AAA via <see cref="FerrumIXRealisticDresser"/> e todos os slots 3D plug-and-play de <see cref="FerrumIXWorldData"/>.
    /// </summary>
    public sealed class FerrumIXWorldBuilder
    {
        private readonly FerrumIXAssetSlotLoader _loader = new FerrumIXAssetSlotLoader();

        public FerrumIXBuiltWorld Build(Transform hostParent)
        {
            var result = new FerrumIXBuiltWorld();
            var root = new GameObject("FerrumIX_World3D_AAA");
            if (hostParent != null) root.transform.SetParent(hostParent, false);
            result.WorldRoot = root;

            var shrinesHost = new GameObject("FerrumIX_LoreShrines_3D");
            shrinesHost.transform.SetParent(root.transform, false);
            result.LoreShrinesHost = shrinesHost.transform;

            ConfigureAtmosphereAndLighting(root.transform);
            result.HorizonVista = EndlessHorizonVistaController.Attach(
                root.transform,
                EndlessHorizonBiome.Phase3_FerrumIXVolcanicHorizon,
                Vector3.zero,
                applySkybox: true,
                addSkyFillLight: true);
            BuildVolcanicCanyonTerrain(root.transform, result);
            BuildWalkableSteelDecksAndBridges(root.transform);
            BuildMoltenIronRiversAndWaterfalls(root.transform, result);
            BuildAcidTrenchesAndSouthDomeShield(root.transform);
            BuildColossalOrbitalSkyRingsAndFreighters(root.transform, result);
            BuildVolcanicEmbersAndAshParticles(root.transform);
            BuildVolcanicFoliageAndTimberAprons(root.transform, result);

            var slotsHost = new GameObject("FerrumIX_DropInAssets_3D");
            slotsHost.transform.SetParent(root.transform, false);
            result.AssetReport = _loader.PopulateSlots(slotsHost.transform, FerrumIXWorldData.GetWorldAssetSlots(), addColliders: true);

            WireInteractablesAndLandmarks(result);
            FerrumIXRealisticDresser.EnsureDressed(result);
            return result;
        }

        private static void BuildVolcanicFoliageAndTimberAprons(Transform root, FerrumIXBuiltWorld result)
        {
            float SampleY(float x, float z) => FerrumIXTerrainSculptRules.SampleTerrainSculptedY(x, z);

            var timberRoot = new GameObject("FerrumIX_TimberWalkways_AAA");
            timberRoot.transform.SetParent(root, false);

            WeatheredTimberWalkwayBuilder.BuildBoardwalk(
                timberRoot.transform,
                "FX_Boardwalk_SouthDomeSanctuary",
                new Vector3(-320f, 12f, -322f),
                new Vector3(-320f, 12f, -304f),
                widthMeters: 3.6f,
                GroundCarpetBiome.FerrumIXAshAndDome,
                (x, z) => 12f,
                addLowRailings: true,
                addEndAprons: true,
                addSideAprons: true,
                addWalkableCollider: false,
                deckElevationAboveGround: 0.04f);

            WeatheredTimberWalkwayBuilder.BuildBoardwalk(
                timberRoot.transform,
                "FX_Boardwalk_SpawnCargoApproach",
                new Vector3(-384f, 24f, 344f),
                new Vector3(-370f, 24f, 344f),
                widthMeters: 3.4f,
                GroundCarpetBiome.FerrumIXAshAndDome,
                (x, z) => 24f,
                addLowRailings: true,
                addEndAprons: true,
                addSideAprons: true,
                addWalkableCollider: false,
                deckElevationAboveGround: 0.04f);

            result.FoliageCarpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                root,
                GroundCarpetBiome.FerrumIXAshAndDome,
                new Bounds(Vector3.zero, new Vector3(1000f, 64f, 1000f)),
                SampleY,
                isExcluded: (x, z) =>
                {
                    if (FerrumIXWorldData.IsMoltenLavaChannel(x, z) || FerrumIXWorldData.IsAcidTrench(x, z)) return true;
                    FerrumIXWorldData.SampleWalkableFloorY(x, z, out bool walkable);
                    return walkable;
                },
                localDensityBoost: (x, z) =>
                {
                    float dDome = Vector2.Distance(new Vector2(x, z), new Vector2(-320f, -280f));
                    return dDome < 120f ? 1.55f : 0.95f;
                },
                maxTotalInstances: 22000);
        }

        private void ConfigureAtmosphereAndLighting(Transform root)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.32f, 0.17f, 0.10f, 1f);
            RenderSettings.fogDensity = 0.00145f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.29f, 0.18f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.28f, 0.12f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.12f, 0.05f, 1f);

            var sunGo = new GameObject("FerrumIX_SunLight");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = Quaternion.Euler(36f, -38f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.00f, 0.72f, 0.44f, 1f);
            sun.intensity = 1.65f;
            sun.shadows = LightShadows.Soft;

            var bounceGo = new GameObject("FerrumIX_MoltenBounceLight");
            bounceGo.transform.SetParent(root, false);
            bounceGo.transform.rotation = Quaternion.Euler(-22f, 145f, 0f);
            var bounce = bounceGo.AddComponent<Light>();
            bounce.type = LightType.Directional;
            bounce.color = new Color(1.00f, 0.44f, 0.14f, 1f);
            bounce.intensity = 0.65f;
            bounce.shadows = LightShadows.None;

            // Luzes pontuais nos 7 habitats da espiral descendente
            AddPointLight(root, "Light_SmokePlatform_NW", new Vector3(-360f, 34f, 340f), new Color(1.00f, 0.68f, 0.34f), 3.0f, 90f);
            AddPointLight(root, "Light_AshDesert_N", new Vector3(20f, 32f, 380f), new Color(0.95f, 0.64f, 0.36f), 2.8f, 105f);
            AddPointLight(root, "Light_PressureGrid_NE", new Vector3(300f, 32f, 260f), new Color(1.00f, 0.56f, 0.22f), 3.4f, 105f);
            AddPointLight(root, "Light_IronAqueducts_WC", new Vector3(-160f, 26f, 40f), new Color(1.00f, 0.48f, 0.18f), 3.2f, 100f);
            AddPointLight(root, "Light_SouthDomeCivic_SW", new Vector3(-320f, 26f, -280f), new Color(0.36f, 0.88f, 1.00f), 3.8f, 110f);
            AddPointLight(root, "Light_ExcavationPits_S", new Vector3(60f, 18f, -360f), new Color(0.68f, 0.90f, 0.26f), 3.0f, 100f);
            AddPointLight(root, "Light_KargosCaldera_SE", new Vector3(FerrumIXWorldData.ArenaCenterX, 18f, FerrumIXWorldData.ArenaCenterZ), new Color(1.00f, 0.42f, 0.12f), 4.6f, 125f);

            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "FerrumIX_BiomePostVolume", BiomePostPreset.FerrumIX);
            BiomeVisualPolishUtility.PlaceDecorativeProps(root, "FerrumIX_CentralIndustrialProps", new[]
            {
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_rock_slag_cluster", new Vector3(-190f, 14f, 70f), 25f, 10.5f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_rock_slag_cluster", new Vector3(-120f, 14f, 10f), 160f, 10.5f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/sec_forge_plasma_crucible", new Vector3(-175f, 14f, 48f), 40f, 4.8f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/sec_forge_plasma_crucible", new Vector3(-140f, 14f, 30f), 210f, 4.8f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_industrial_tanks_kit", new Vector3(-348f, 24f, 326f), 15f, 4.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_industrial_tanks_kit", new Vector3(282f, 18f, 294f), 195f, 4.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_industrial_silo", new Vector3(4f, 20f, 396f), 12f, 2.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_industrial_silo", new Vector3(36f, 20f, 366f), 102f, 2.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_custom_pressure_valve_manifold", new Vector3(284f, 18f, 238f), 70f, 5.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_custom_pressure_valve_manifold", new Vector3(322f, 18f, 274f), 250f, 5.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_factory_pipe_kit", new Vector3(26f, 6f, -340f), 90f, 6.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_factory_pipe_kit", new Vector3(92f, 6f, -340f), -90f, 6.2f),
            }, "FerrumIX");
        }

        private void BuildVolcanicCanyonTerrain(Transform root, FerrumIXBuiltWorld built)
        {
            var cfg = new BiomeTerrainMaterialConfig
            {
                MaterialName = "Mat_FerrumIX_VolcanicCaldera_AAA",
                LayerAlbedoPaths = new[]
                {
                    "Textures/PBR/mat_basalt_ore",
                    "Textures/PBR/ground_soil",
                    "Textures/PBR/mat_slate_armor",
                    "Textures/PBR/ground_rock",
                    "Textures/PBR/ground_mud",
                    "Textures/PBR/ground_terracotta"
                },
                LayerNormalPaths = new[]
                {
                    "Textures/PBR/mat_basalt_ore_normal",
                    "Textures/PBR/ground_soil_normal",
                    "Textures/PBR/mat_slate_armor_normal",
                    "Textures/PBR/ground_rock_normal",
                    "Textures/PBR/ground_mud_normal",
                    "Textures/PBR/ground_terracotta_normal"
                },
                LayerTints = new[]
                {
                    new Color(0.54f, 0.48f, 0.46f, 1f), // L0: Dark Basalt Ore
                    new Color(0.62f, 0.50f, 0.42f, 1f), // L1: Volcanic Ash Soil
                    new Color(0.52f, 0.50f, 0.52f, 1f), // L2: Scorched Steel/Gravel Plaza
                    new Color(0.48f, 0.40f, 0.38f, 1f), // L3: Cliff Basalt Rock (triplanar)
                    new Color(0.48f, 0.56f, 0.26f, 1f), // L4: Sulfuric Wet Mud
                    new Color(0.84f, 0.44f, 0.24f, 1f)  // L5: Scorched Terracotta Slag Crust
                },
                LayerScales = new[] { 9.0f, 11.0f, 7.5f, 10.0f, 8.5f, 9.5f },
                LayerSmoothness = new[] { 0.26f, 0.14f, 0.38f, 0.22f, 0.52f, 0.30f },
                EmissiveColor = new Color(1.0f, 0.34f, 0.06f, 1f),
                EmissiveIntensity = 1.6f,
                EmissivePulseSpeed = 1.8f,
                WetSmoothness = 0.86f,
                WetDarken = 0.32f,
                MacroStrength = 0.26f,
                MacroNoiseScale = 0.016f,
                HeightBlendContrast = 1.75f,
                TriplanarStartSlope = 0.32f,
                TriplanarSharpness = 4.2f,
                NormalStrength = 1.15f,
                SplatResolution = 512,
                WorldSizeMeters = FerrumIXWorldData.HalfExtentMeters * 2f
            };

            built.TerrainBuild = PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                root,
                "FerrumIX_VolcanicCanyon",
                FerrumIXWorldData.HalfExtentMeters * 2f,
                (wx, wz) => FerrumIXTerrainSculptRules.SampleTerrainSculptedY(wx, wz),
                (wx, wz, h, slope01) => FerrumIXTerrainSculptRules.ComputeSoilWeights(wx, wz, h, slope01),
                cfg,
                chunksPerSide: 6,
                quadsPerChunk: 48,
                addMeshColliders: false);
        }

        private void BuildWalkableSteelDecksAndBridges(Transform root)
        {
            var decksHost = new GameObject("FerrumIX_SteelDecksAndBridges");
            decksHost.transform.SetParent(root, false);

            var deckMat = _loader.GetOrCreateIndustrialMaterial(
                "DeckSteel", new Color(0.56f, 0.53f, 0.54f, 1f), 0.34f, 0.44f, null,
                "Textures/Hangar/hangar_deck_floor_albedo");
            var girderMat = _loader.GetOrCreateIndustrialMaterial(
                "SteelGirder", new Color(0.22f, 0.21f, 0.23f, 1f), 0.80f, 0.34f, null,
                "Textures/Hangar/hangar_steel_rib_albedo");
            var hazardMat = _loader.GetOrCreateIndustrialMaterial(
                "HazardOchre", new Color(0.92f, 0.64f, 0.16f, 1f), 0.45f, 0.42f, null,
                "Textures/Hangar/hangar_hazard_ochre_albedo");

            // 7 Plateaus dos Habitats + Antecâmara SE (100% sincronizado com FerrumIXWorldData!)
            CreateEllipseDeck(decksHost.transform, "Deck_H1_SmokePlatform_NW", new Vector3(-360f, 23.4f, 340f), 74f, 74f, 1.2f, deckMat, hazardMat);
            CreateEllipseDeck(decksHost.transform, "Deck_H2_AshDesert_N", new Vector3(20f, 19.4f, 380f), 128f, 78f, 1.2f, deckMat, hazardMat);
            CreateEllipseDeck(decksHost.transform, "Deck_H3_PressureGrid_NE", new Vector3(300f, 17.4f, 260f), 94f, 94f, 1.2f, deckMat, hazardMat);
            CreateEllipseDeck(decksHost.transform, "Deck_H4_IronAqueducts_WC", new Vector3(-160f, 13.4f, 40f), 110f, 84f, 1.2f, deckMat, hazardMat);
            CreateEllipseDeck(decksHost.transform, "Deck_H5_SouthDome_SW", new Vector3(-320f, 11.4f, -280f), 92f, 92f, 1.2f, deckMat, hazardMat);
            CreateEllipseDeck(decksHost.transform, "Deck_H6_ExcavationPits_S", new Vector3(60f, 5.4f, -360f), 114f, 78f, 1.2f, deckMat, hazardMat);
            CreateEllipseDeck(decksHost.transform, "Deck_H6b_Antechamber_SE",
                new Vector3(FerrumIXWorldData.AntechamberCenterX, FerrumIXWorldData.AntechamberY - 0.6f, FerrumIXWorldData.AntechamberCenterZ),
                48f, 44f, 1.2f, deckMat, hazardMat);
            CreateEllipseDeck(decksHost.transform, "Deck_H7_KargosCaldera_SE",
                new Vector3(FerrumIXWorldData.ArenaCenterX, -0.6f, FerrumIXWorldData.ArenaCenterZ),
                FerrumIXWorldData.ArenaRadius, FerrumIXWorldData.ArenaRadius, 1.2f, deckMat, hazardMat);

            // Estradas espirais descendentes e viadutos contínuos sobre lava
            CreateRampDeck(decksHost.transform, "Road_1to2_A", new Vector3(-332f, 24f, 344f), new Vector3(-152f, 22f, 372f), 58f, deckMat, girderMat);
            CreateRampDeck(decksHost.transform, "Road_1to2_B", new Vector3(-152f, 22f, 372f), new Vector3(20f, 20f, 380f), 58f, deckMat, girderMat);
            CreateRampDeck(decksHost.transform, "Road_2to3_A", new Vector3(92f, 20f, 368f), new Vector3(206f, 19f, 326f), 58f, deckMat, girderMat);
            CreateRampDeck(decksHost.transform, "Road_2to3_B", new Vector3(206f, 19f, 326f), new Vector3(300f, 18f, 260f), 58f, deckMat, girderMat);

            CreateRampDeck(decksHost.transform, "Road_1to4_A", new Vector3(-346f, 24f, 294f), new Vector3(-254f, 19f, 166f), 54f, deckMat, girderMat);
            CreateRampDeck(decksHost.transform, "Road_1to4_B", new Vector3(-254f, 19f, 166f), new Vector3(-160f, 14f, 40f), 54f, deckMat, girderMat);

            CreateRampDeck(decksHost.transform, "Viaduct_3to4_A", new Vector3(226f, 18f, 224f), new Vector3(30f, 16f, 130f), 50f, deckMat, girderMat);
            CreateRampDeck(decksHost.transform, "Viaduct_3to4_B", new Vector3(30f, 16f, 130f), new Vector3(-160f, 14f, 40f), 50f, deckMat, girderMat);

            CreateRampDeck(decksHost.transform, "Road_4to5_A", new Vector3(-208f, 14f, -20f), new Vector3(-268f, 13f, -154f), 54f, deckMat, girderMat);
            CreateRampDeck(decksHost.transform, "Road_4to5_B", new Vector3(-268f, 13f, -154f), new Vector3(-320f, 12f, -280f), 54f, deckMat, girderMat);

            CreateRampDeck(decksHost.transform, "Road_5to6_A", new Vector3(-244f, 12f, -298f), new Vector3(-92f, 9f, -344f), 54f, deckMat, girderMat);
            CreateRampDeck(decksHost.transform, "Road_5to6_B", new Vector3(-92f, 9f, -344f), new Vector3(60f, 6f, -360f), 54f, deckMat, girderMat);

            CreateRampDeck(decksHost.transform, "Viaduct_4to6_A", new Vector3(-98f, 14f, -18f), new Vector3(-18f, 10f, -192f), 46f, deckMat, girderMat);
            CreateRampDeck(decksHost.transform, "Viaduct_4to6_B", new Vector3(-18f, 10f, -192f), new Vector3(60f, 6f, -360f), 46f, deckMat, girderMat);

            CreateRampDeck(decksHost.transform, "Road_3toAntechamber_A", new Vector3(302f, 18f, 174f), new Vector3(292f, 12f, 28f), 46f, deckMat, girderMat);
            CreateRampDeck(decksHost.transform, "Road_3toAntechamber_B", new Vector3(292f, 12f, 28f), new Vector3(224f, 7f, -148f), 46f, deckMat, girderMat);
            CreateRampDeck(decksHost.transform, "Road_3toAntechamber_C", new Vector3(224f, 7f, -148f), new Vector3(175f, 3f, -310f), 46f, deckMat, girderMat);

            CreateRampDeck(decksHost.transform, "Road_6toAntechamber", new Vector3(112f, 6f, -340f), new Vector3(175f, 3f, -310f), 58f, deckMat, girderMat);
            CreateRampDeck(decksHost.transform, "Bridge_RefineryGateToArena_A", new Vector3(175f, 3f, -310f), new Vector3(258f, 0f, -258f), 50f, deckMat, hazardMat);
            CreateRampDeck(decksHost.transform, "Bridge_RefineryGateToArena_B", new Vector3(258f, 0f, -258f), new Vector3(290f, 0f, -240f), 54f, deckMat, hazardMat);
        }

        private void BuildMoltenIronRiversAndWaterfalls(Transform root, FerrumIXBuiltWorld built)
        {
            var lavaHost = new GameObject("FerrumIX_MoltenIronRiversAndWaterfalls");
            lavaHost.transform.SetParent(root, false);

            var lavaShader = Resources.Load<Shader>("Shaders/VFX/VFX_HangarMoltenLava")
                          ?? Resources.Load<Shader>("Shaders/Environment/PD_KharDunMagma")
                          ?? Shader.Find("Universal Render Pipeline/Lit");
            Material lavaMat;
            if (lavaShader != null && lavaShader.isSupported && lavaShader.name.Contains("MoltenLava"))
            {
                lavaMat = new Material(lavaShader) { name = "MAT_FerrumIX_MoltenIron" };
                var crust = Resources.Load<Texture2D>("Textures/Hangar/ForgeVfx/hangar_lava_crust_albedo");
                var norm = Resources.Load<Texture2D>("Textures/Hangar/ForgeVfx/hangar_lava_crust_normal");
                var flow = Resources.Load<Texture2D>("Textures/Hangar/ForgeVfx/hangar_lava_heat_flow");
                if (crust != null) lavaMat.SetTexture("_CrustMap", crust);
                if (norm != null) lavaMat.SetTexture("_NormalMap", norm);
                if (flow != null) lavaMat.SetTexture("_HeatFlowMap", flow);
                built.AnimatedLavaMaterials.Add(lavaMat);
            }
            else
            {
                lavaMat = _loader.GetOrCreateIndustrialMaterial(
                    "MoltenIronFallback",
                    new Color(1.00f, 0.48f, 0.10f, 1f),
                    0.10f, 0.85f,
                    new Color(1.00f, 0.42f, 0.08f) * 2.8f,
                    "Textures/Hangar/hangar_forge_molten_albedo");
            }

            // Grande rio de ferro líquido central + garganta sul + bacia de magma sob a Caldeira SE
            CreateLavaSegment(lavaHost.transform, "LavaRiver_Main_W", new Vector3(-260f, -6.5f, 215f), new Vector3(185f, -6.5f, 65f), 58f, lavaMat);
            CreateLavaSegment(lavaHost.transform, "LavaRiver_Main_E", new Vector3(185f, -6.5f, 65f), new Vector3(390f, -6.5f, -60f), 54f, lavaMat);
            CreateLavaSegment(lavaHost.transform, "LavaRiver_SouthGorge", new Vector3(-120f, -6.5f, -150f), new Vector3(210f, -6.5f, -195f), 64f, lavaMat);
            CreateLavaPlane(lavaHost.transform, "LavaBasin_KargosCaldera", new Vector3(FerrumIXWorldData.ArenaCenterX, -6.2f, FerrumIXWorldData.ArenaCenterZ), new Vector3(230f, 0.45f, 230f), lavaMat);

            // 4 Cascatas monumentais de lava saindo das torres de fundição
            CreateLavaWaterfall(lavaHost.transform, "LavaWaterfall_NW", new Vector3(-205f, 20f, 235f), new Vector3(12f, 54f, 3.6f), 35f, lavaMat);
            CreateLavaWaterfall(lavaHost.transform, "LavaWaterfall_N", new Vector3(120f, 24f, 182f), new Vector3(13f, 62f, 3.8f), -20f, lavaMat);
            CreateLavaWaterfall(lavaHost.transform, "LavaWaterfall_E", new Vector3(350f, 26f, 56f), new Vector3(14f, 64f, 3.8f), -45f, lavaMat);
            CreateLavaWaterfall(lavaHost.transform, "LavaWaterfall_SW", new Vector3(-126f, 22f, -172f), new Vector3(12f, 58f, 3.6f), 25f, lavaMat);
        }

        private void BuildAcidTrenchesAndSouthDomeShield(Transform root)
        {
            var acidHost = new GameObject("FerrumIX_SouthDomeAcidAndShield");
            acidHost.transform.SetParent(root, false);

            var acidMat = _loader.GetOrCreateIndustrialMaterial(
                "AcidTrench",
                new Color(0.28f, 0.84f, 0.22f, 1f),
                0.08f, 0.90f,
                new Color(0.24f, 0.88f, 0.18f) * 1.9f);

            CreateLavaSegment(acidHost.transform, "AcidTrench_North", new Vector3(-445f, -3.5f, -185f), new Vector3(-205f, -3.5f, -165f), 36f, acidMat);
            CreateLavaSegment(acidHost.transform, "AcidTrench_South", new Vector3(-445f, -3.5f, -370f), new Vector3(-185f, -3.5f, -395f), 36f, acidMat);
            CreateLavaPlane(acidHost.transform, "AcidPit_South", new Vector3(-40f, -3.2f, -430f), new Vector3(148f, 0.4f, 44f), acidMat);

            // Cúpula Holográfica Translúcida protegendo a Cúpula Sul (-320, 12, -280)
            var shieldGo = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
            shieldGo.name = "Vfx_SouthCivicDomeEnergyShield";
            DestroySafe(shieldGo.GetComponent<Collider>());
            shieldGo.transform.SetParent(acidHost.transform, false);
            shieldGo.transform.position = new Vector3(-320f, 12f, -280f);
            shieldGo.transform.localScale = new Vector3(156f, 88f, 156f);
            var mr = shieldGo.GetComponent<MeshRenderer>();
            var sh = Resources.Load<Shader>("Shaders/Environment/PD_PlanetAtmosphere")
                  ?? Shader.Find("Universal Render Pipeline/Unlit");
            var smat = new Material(sh) { name = "MAT_FerrumIX_SouthDomeShield" };
            if (smat.HasProperty("_AtmosphereColor")) smat.SetColor("_AtmosphereColor", new Color(0.22f, 0.86f, 1.00f, 0.45f));
            if (smat.HasProperty("_FresnelPower")) smat.SetFloat("_FresnelPower", 2.8f);
            if (smat.HasProperty("_Intensity")) smat.SetFloat("_Intensity", 0.78f);
            if (smat.HasProperty("_BaseColor")) smat.SetColor("_BaseColor", new Color(0.22f, 0.86f, 1.00f, 0.14f));
            smat.renderQueue = (int)RenderQueue.Transparent + 4;
            mr.sharedMaterial = smat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void BuildColossalOrbitalSkyRingsAndFreighters(Transform root, FerrumIXBuiltWorld built)
        {
            var skyHost = new GameObject("FerrumIX_ColossalOrbitalSkyRings");
            skyHost.transform.SetParent(root, false);

            var ringMat = _loader.GetOrCreateIndustrialMaterial(
                "OrbitalRingSteel",
                new Color(0.30f, 0.25f, 0.22f, 1f),
                0.85f, 0.42f,
                new Color(0.45f, 0.26f, 0.10f) * 0.45f,
                "Textures/PBR/mat_gunmetal_steel");

            built.OrbitalRings.Add(CreateOrbitalRing(skyHost.transform, "OrbitalRing_Inner", new Vector3(0f, 240f, 0f), 430f, 18f, 12f, Quaternion.Euler(14f, 0f, -12f), ringMat));
            built.OrbitalRings.Add(CreateOrbitalRing(skyHost.transform, "OrbitalRing_Middle", new Vector3(0f, 285f, 0f), 545f, 22f, 14f, Quaternion.Euler(18f, 12f, -15f), ringMat));
            built.OrbitalRings.Add(CreateOrbitalRing(skyHost.transform, "OrbitalRing_Outer", new Vector3(-40f, 330f, 40f), 680f, 26f, 16f, Quaternion.Euler(11f, -10f, -9f), ringMat));

            bool isHangarStarfighterFallback = false;
            var freighterPrefab = Resources.Load<GameObject>("Models/AureaNexo/Ships/ship_imperial_cargo_freighter");
            if (freighterPrefab == null)
            {
                freighterPrefab = Resources.Load<GameObject>("Models/Hangar/Props/hangar_starfighter_light");
                isHangarStarfighterFallback = freighterPrefab != null;
            }
            if (freighterPrefab != null)
            {
                var aureaLoader = isHangarStarfighterFallback ? null : new AureaNexoAssetSlotLoader();
                Material hangarStarfighterMat = isHangarStarfighterFallback
                    ? BuildHangarStarfighterPbrMaterial()
                    : null;
                for (int i = 0; i < 8; i++)
                {
                    var ship = UnityEngine.Object.Instantiate(freighterPrefab, skyHost.transform);
                    ship.name = $"SkyFreighter_{i + 1:00}";
                    foreach (var c in ship.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                    if (isHangarStarfighterFallback)
                    {
                        if (hangarStarfighterMat != null)
                            ApplySharedMaterialToRenderers(ship, hangarStarfighterMat);
                        else
                            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(ship, "hangar_starfighter_light");
                    }
                    else if (!aureaLoader.ApplyAssetMaterials(ship, "ship_imperial_cargo_freighter"))
                    {
                        AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(ship, "ship_imperial_cargo_freighter");
                    }
                    ship.transform.localScale = Vector3.one * (i % 2 == 0 ? 2.1f : 1.4f);
                    float ang = (i / 8f) * Mathf.PI * 2f;
                    float rad = 220f + (i % 3) * 110f;
                    float h = 88f + (i % 3) * 26f;
                    float spd = (i % 2 == 0 ? 1f : -1f) * (0.055f + (i % 3) * 0.018f);
                    ship.transform.position = new Vector3(Mathf.Cos(ang) * rad, h, Mathf.Sin(ang) * rad);
                    built.SkyFreighters.Add((ship.transform, ang, rad, h, spd));
                }
            }
        }

        private static Material BuildHangarStarfighterPbrMaterial()
        {
            var albedo = Resources.Load<Texture2D>("Textures/Hangar/hangar_prop_starfighter_albedo");
            if (albedo == null) return null;

            var shader = Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                      ?? Shader.Find("Standard");
            if (shader == null) return null;

            var mat = new Material(shader) { name = "MAT_FerrumIX_HangarStarfighterPBR", enableInstancing = true };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
            mat.mainTexture = albedo;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);

            var normal = Resources.Load<Texture2D>("Textures/Hangar/hangar_prop_starfighter_normal");
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.15f);
            }

            var metallic = Resources.Load<Texture2D>("Textures/Hangar/hangar_prop_starfighter_metallic");
            if (metallic != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetTexture("_MetallicGlossMap", metallic);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1.0f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.85f);
            }
            else
            {
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.55f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.55f);
            }

            var emissive = Resources.Load<Texture2D>("Textures/Hangar/hangar_prop_starfighter_emissive");
            if (emissive != null && mat.HasProperty("_EmissionMap") && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", emissive);
                mat.SetColor("_EmissionColor", Color.white * 1.25f);
            }

            return mat;
        }

        private static void ApplySharedMaterialToRenderers(GameObject root, Material mat)
        {
            if (root == null || mat == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                int count = r.sharedMaterials != null && r.sharedMaterials.Length > 0 ? r.sharedMaterials.Length : 1;
                var mats = new Material[count];
                for (int m = 0; m < count; m++) mats[m] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }

        private static void BuildVolcanicEmbersAndAshParticles(Transform root)
        {
            var go = new GameObject("Vfx_FerrumIX_VolcanicEmbers");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0f, 12f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 8.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 5.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.56f);
            main.maxParticles = 420;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.68f, 0.24f, 0.92f),
                new Color(1.00f, 0.34f, 0.06f, 0.85f));
            var emission = ps.emission;
            emission.rateOverTime = 56f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(960f, 44f, 960f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(1.4f, 3.4f);

            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (ren != null)
            {
                var m = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_FerrumIX_Embers", new Color(1.0f, 0.58f, 0.16f, 0.92f), additive: true);
                if (m != null) ren.sharedMaterial = m;
            }
        }

        private void WireInteractablesAndLandmarks(FerrumIXBuiltWorld built)
        {
            if (built?.AssetReport == null) return;

            for (int i = 0; i < built.AssetReport.Slots.Count; i++)
            {
                var pop = built.AssetReport.Slots[i];
                var spec = pop.Spec;
                if (spec == null || pop.RootObject == null) continue;

                if (spec.IsInteractable)
                {
                    var st = pop.RootObject.AddComponent<FerrumIXInteractableStation>();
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
                    case FerrumIXInteractKind.Checkpoint:
                        var cpVis = pop.RootObject.GetComponentInChildren<CheckpointMonolithVisual>(true);
                        if (cpVis != null && !string.IsNullOrEmpty(spec.InteractRefId))
                            built.Checkpoints[spec.InteractRefId] = cpVis;
                        break;

                    case FerrumIXInteractKind.ManometerAlpha:
                    case FerrumIXInteractKind.ManometerBeta:
                    case FerrumIXInteractKind.ManometerGamma:
                    {
                        var beacon = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
                        beacon.name = "PressureGaugeBeacon";
                        DestroySafe(beacon.GetComponent<Collider>());
                        beacon.transform.SetParent(pop.RootObject.transform, false);
                        beacon.transform.localPosition = new Vector3(0f, 3.45f, 0f);
                        beacon.transform.localScale = Vector3.one * 0.68f;
                        var mr = beacon.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = new Material(_loader.GetOrCreateIndustrialMaterial(
                            "ManometerAlert_" + spec.SlotId,
                            new Color(1.0f, 0.22f, 0.14f, 1f), 0.1f, 0.9f,
                            new Color(1.0f, 0.20f, 0.10f) * 2.8f));
                        built.ManometerBeacons[spec.InteractKind] = mr;
                        PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                            pop.RootObject, PlanetDiscover.Core.World.EtherealMistTheme.CrimsonMonolith, 0.85f, 0.72f);
                        break;
                    }

                    case FerrumIXInteractKind.RefineryBlastGate:
                    {
                        built.BlastGateVisualRoot = pop.RootObject;
                        built.BlastGateClosedPosition = pop.RootObject.transform.position;
                        var barrier = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                        barrier.name = "RefineryBlastGate_EnergyLock";
                        barrier.transform.SetParent(pop.RootObject.transform, false);
                        barrier.transform.localPosition = new Vector3(0f, 4.5f, 0f);
                        barrier.transform.localScale = new Vector3(48f, 9.2f, 1.4f);
                        var bmr = barrier.GetComponent<MeshRenderer>();
                        bmr.sharedMaterial = BiomeVisualPolishUtility.CreateTranslucentEnergyBarrierMaterial(
                            "MAT_FerrumIX_BlastGateLock",
                            new Color(0.95f, 0.34f, 0.10f, 0.24f),
                            new Color(1.00f, 0.38f, 0.12f) * 1.05f);
                        built.BlastGateEnergyBarrier = barrier;
                        break;
                    }

                    case FerrumIXInteractKind.TreasureChest:
                    case FerrumIXInteractKind.SuperChest:
                        if (!string.IsNullOrEmpty(spec.InteractRefId))
                            built.ChestRoots[spec.InteractRefId] = pop.RootObject;
                        break;

                    case FerrumIXInteractKind.KineticCrystalAltar:
                        built.KineticCrystalAltarRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "KineticCrystalGlow", new Vector3(0f, 2.5f, 0f), new Color(0.18f, 0.90f, 0.98f), 3.6f, 24f);
                        PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                            pop.RootObject, PlanetDiscover.Core.World.EtherealMistTheme.SolarGoldRelic, 1.15f, 0.95f);
                        break;

                    case FerrumIXInteractKind.DanteCompanion:
                        built.DanteNpcRoot = pop.RootObject;
                        break;

                    case FerrumIXInteractKind.DoctorNedaDilemma:
                        built.NedaNpcRoot = pop.RootObject;
                        break;
                }
            }
        }

        private static void CreateEllipseDeck(Transform parent, string name, Vector3 center, float rx, float rz, float height, Material deckMat, Material hazardMat)
        {
            var cyl = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            cyl.name = name;
            cyl.transform.SetParent(parent, false);
            cyl.transform.position = center;
            cyl.transform.localScale = new Vector3(rx * 2f, height * 0.5f, rz * 2f);
            cyl.GetComponent<MeshRenderer>().sharedMaterial = deckMat;
            cyl.GetComponent<MeshRenderer>().receiveShadows = true;

            var rim = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            rim.name = name + "_HazardRim";
            DestroySafe(rim.GetComponent<Collider>());
            rim.transform.SetParent(parent, false);
            rim.transform.position = center - new Vector3(0f, 0.06f, 0f);
            rim.transform.localScale = new Vector3(rx * 2.025f, height * 0.48f, rz * 2.025f);
            rim.GetComponent<MeshRenderer>().sharedMaterial = hazardMat;
        }

        private static void CreateRampDeck(Transform parent, string name, Vector3 start, Vector3 end, float width, Material deckMat, Material girderMat)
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
            deck.transform.localScale = new Vector3(width, 1.0f, len + 2.5f);
            deck.GetComponent<MeshRenderer>().sharedMaterial = deckMat;

            for (int side = -1; side <= 1; side += 2)
            {
                var rail = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                rail.name = $"{name}_Girder{(side < 0 ? "L" : "R")}";
                DestroySafe(rail.GetComponent<Collider>());
                rail.transform.SetParent(deck.transform, false);
                rail.transform.localPosition = new Vector3(side * 0.485f, 1.05f, 0f);
                rail.transform.localScale = new Vector3(0.025f, 1.25f, 1.0f);
                rail.GetComponent<MeshRenderer>().sharedMaterial = girderMat;
            }
        }

        private static void CreateLavaSegment(Transform parent, string name, Vector3 start, Vector3 end, float width, Material mat)
        {
            Vector3 delta = end - start;
            float len = delta.magnitude;
            if (len < 0.1f) return;
            Vector3 mid = (start + end) * 0.5f;
            var go = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            go.name = name;
            DestroySafe(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(delta.normalized, Vector3.up));
            go.transform.localScale = new Vector3(width, 0.45f, len + width * 0.35f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void CreateLavaPlane(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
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

        private static void CreateLavaWaterfall(Transform parent, string name, Vector3 pos, Vector3 scale, float yaw, Material mat)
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

        private static Transform CreateOrbitalRing(Transform parent, string name, Vector3 center, float radius, float width, float thickness, Quaternion tilt, Material mat)
        {
            var ringRoot = new GameObject(name);
            ringRoot.transform.SetParent(parent, false);
            ringRoot.transform.position = center;
            ringRoot.transform.rotation = tilt;

            const int segments = 48;
            float segLen = (2f * Mathf.PI * radius / segments) * 1.08f;
            for (int i = 0; i < segments; i++)
            {
                float ang = (i / (float)segments) * Mathf.PI * 2f;
                var seg = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                seg.name = $"Seg_{i:00}";
                DestroySafe(seg.GetComponent<Collider>());
                seg.transform.SetParent(ringRoot.transform, false);
                seg.transform.localPosition = new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);
                seg.transform.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f);
                seg.transform.localScale = new Vector3(width, thickness, segLen);
                var mr = seg.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return ringRoot.transform;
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
