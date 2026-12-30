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
    /// Construtor 3D AAA da <b>3ª Fase — Ferrum-IX (2000m × 2000m · Caldeira Vulcânica em Espiral Descendente + Anel Externo)</b>:
    /// terreno particionado 10x10 via <see cref="PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain"/>,
    /// estradas espirais descendo do NO (Y=+24m) até a Arena SE do General Kargos (Y=0m), 4 rampas/viadutos cardeais para o Anel Externo,
    /// rios e cascatas de ferro líquido, trincheiras ácidas na Cúpula Sul, anéis orbitais colossais,
    /// tapete procedural GPU de 2000m, dressing AAA via <see cref="FerrumIXRealisticDresser"/> e todos os slots 3D plug-and-play de <see cref="FerrumIXWorldData"/>.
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
            if (result.HorizonVista != null)
            {
                var skyFillTr = result.HorizonVista.transform.Find("Vista_SkyFillLight");
                if (skyFillTr != null)
                {
                    var skyFillLight = skyFillTr.GetComponent<Light>();
                    if (skyFillLight != null) skyFillLight.intensity = 0.12f;
                }
            }
            BuildVolcanicCanyonTerrain(root.transform, result);
            BuildWalkableSteelDecksAndBridges(root.transform);
            BuildMoltenIronRiversAndWaterfalls(root.transform, result);
            BuildAcidTrenchesAndSouthDomeShield(root.transform, result);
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
                new Bounds(Vector3.zero, Vector3.one * 2000f),
                SampleY,
                isExcluded: (x, z) =>
                {
                    if (FerrumIXWorldData.IsMoltenLavaChannel(x, z) || FerrumIXWorldData.IsAcidTrench(x, z)) return true;
                    return FerrumIXWorldData.IsOnInnerDeckOrRoad(x, z) || FerrumIXWorldData.IsOnOuterCauseway(x, z, 2f);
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
            RenderSettings.fogColor = new Color(0.26f, 0.13f, 0.08f, 1f);
            RenderSettings.fogDensity = 0.0011f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.19f, 0.12f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.27f, 0.14f, 0.06f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.08f, 0.03f, 1f);

            var sunGo = new GameObject("FerrumIX_SunLight");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = Quaternion.Euler(36f, -38f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.00f, 0.72f, 0.44f, 1f);
            sun.intensity = 1.85f;
            sun.shadows = LightShadows.Soft;

            var bounceGo = new GameObject("FerrumIX_MoltenBounceLight");
            bounceGo.transform.SetParent(root, false);
            bounceGo.transform.rotation = Quaternion.Euler(-22f, 145f, 0f);
            var bounce = bounceGo.AddComponent<Light>();
            bounce.type = LightType.Directional;
            bounce.color = new Color(1.00f, 0.42f, 0.12f, 1f);
            bounce.intensity = 0.48f;
            bounce.shadows = LightShadows.None;

            // Luzes pontuais nos 7 habitats da espiral descendente (alcances mais enxutos para alto contraste chiaroscuro)
            AddPointLight(root, "Light_SmokePlatform_NW", new Vector3(-360f, 34f, 340f), new Color(1.00f, 0.68f, 0.34f), 3.2f, 78f);
            AddPointLight(root, "Light_AshDesert_N", new Vector3(20f, 32f, 380f), new Color(0.95f, 0.64f, 0.36f), 2.8f, 92f);
            AddPointLight(root, "Light_PressureGrid_NE", new Vector3(300f, 32f, 260f), new Color(1.00f, 0.56f, 0.22f), 3.5f, 92f);
            AddPointLight(root, "Light_IronAqueducts_WC", new Vector3(-160f, 26f, 40f), new Color(1.00f, 0.48f, 0.16f), 3.4f, 88f);
            AddPointLight(root, "Light_SouthDomeCivic_SW", new Vector3(-320f, 26f, -280f), new Color(0.32f, 0.88f, 1.00f), 4.0f, 96f);
            AddPointLight(root, "Light_ExcavationPits_S", new Vector3(60f, 18f, -360f), new Color(0.68f, 0.92f, 0.24f), 3.2f, 88f);
            AddPointLight(root, "Light_KargosCaldera_SE", new Vector3(FerrumIXWorldData.ArenaCenterX, 18f, FerrumIXWorldData.ArenaCenterZ), new Color(1.00f, 0.38f, 0.10f), 4.8f, 110f);

            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "FerrumIX_BiomePostVolume", BiomePostPreset.FerrumIX);

            Vector3 GroundAt(float x, float z) => new Vector3(x, FerrumIXTerrainSculptRules.SampleTerrainSculptedY(x, z) - 0.35f, z);
            BiomeVisualPolishUtility.PlaceDecorativeProps(root, "FerrumIX_CentralIndustrialProps", new[]
            {
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_rock_slag_cluster", GroundAt(-292f, 82f), 25f, 10.5f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_rock_slag_cluster", GroundAt(-38f, -4f), 160f, 10.5f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/sec_forge_plasma_crucible", GroundAt(-282f, 34f), 40f, 4.8f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/sec_forge_plasma_crucible", GroundAt(-42f, 34f), 210f, 4.8f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_industrial_tanks_kit", GroundAt(-394f, 422f), 15f, 4.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_industrial_tanks_kit", GroundAt(346f, 398f), 195f, 4.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_industrial_silo", GroundAt(-58f, 466f), 12f, 2.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_industrial_silo", GroundAt(108f, 462f), 102f, 2.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_custom_pressure_valve_manifold", GroundAt(258f, 398f), 70f, 5.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_custom_pressure_valve_manifold", GroundAt(388f, 186f), 250f, 5.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_factory_pipe_kit", GroundAt(-106f, -402f), 90f, 6.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase3/fx_factory_pipe_kit", GroundAt(166f, -422f), -90f, 6.2f),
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
                SplatResolution = 1024,
                WorldSizeMeters = FerrumIXWorldData.HalfExtentMeters * 2f
            };

            built.TerrainBuild = PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                root,
                "FerrumIX_VolcanicCanyon",
                FerrumIXWorldData.HalfExtentMeters * 2f,
                (wx, wz) => FerrumIXTerrainSculptRules.SampleTerrainSculptedY(wx, wz),
                (wx, wz, h, slope01) => FerrumIXTerrainSculptRules.ComputeSoilWeights(wx, wz, h, slope01),
                cfg,
                chunksPerSide: 10,
                quadsPerChunk: 48,
                addMeshColliders: false);
        }

        private void BuildWalkableSteelDecksAndBridges(Transform root)
        {
            var decksHost = new GameObject("FerrumIX_SteelDecksAndBridges");
            decksHost.transform.SetParent(root, false);

            var skirtMat = _loader.GetOrCreateWorldTiledIndustrialMaterial(
                "DeckRetainingSkirt", new Vector2(18f, 18f), 6f,
                new Color(0.24f, 0.22f, 0.22f, 1f), 0.72f, 0.58f, null,
                "Textures/Hangar/hangar_armored_wall_albedo",
                "Textures/Hangar/hangar_armored_wall_normal",
                "Textures/Hangar/hangar_armored_wall_metallic",
                bumpScale: 1.25f);
            var pierMat = _loader.GetOrCreateWorldTiledIndustrialMaterial(
                "ViaductPierSteel", new Vector2(8f, 16f), 4f,
                new Color(0.20f, 0.19f, 0.20f, 1f), 0.80f, 0.64f, null,
                "Textures/Hangar/hangar_steel_rib_albedo",
                "Textures/Hangar/hangar_steel_rib_normal",
                "Textures/Hangar/hangar_steel_rib_metallic",
                bumpScale: 1.25f);

            Material DeckMatFor(float w, float l) => _loader.GetOrCreateWorldTiledIndustrialMaterial(
                "DeckSteel", new Vector2(w, l), 4f,
                new Color(0.54f, 0.51f, 0.52f, 1f), 0.34f, 0.85f, null,
                "Textures/Hangar/hangar_deck_floor_albedo",
                "Textures/Hangar/hangar_deck_floor_normal",
                "Textures/Hangar/hangar_deck_floor_metallic",
                bumpScale: 1.25f);

            Material GirderMatFor(float len) => _loader.GetOrCreateWorldTiledIndustrialMaterial(
                "SteelGirder", new Vector2(len, 4f), 4f,
                new Color(0.24f, 0.22f, 0.23f, 1f), 0.80f, 0.80f, null,
                "Textures/Hangar/hangar_steel_rib_albedo",
                "Textures/Hangar/hangar_steel_rib_normal",
                "Textures/Hangar/hangar_steel_rib_metallic",
                bumpScale: 1.20f);

            Material HazardMatFor(float w, float l) => _loader.GetOrCreateWorldTiledIndustrialMaterial(
                "HazardOchre", new Vector2(w, l), 4f,
                new Color(0.92f, 0.64f, 0.16f, 1f), 0.45f, 0.78f, null,
                "Textures/Hangar/hangar_hazard_ochre_albedo",
                "Textures/Hangar/hangar_hazard_ochre_normal",
                "Textures/Hangar/hangar_hazard_ochre_metallic",
                bumpScale: 1.15f);

            // 7 Plateaus dos Habitats + Antecâmara SE (100% sincronizado com FerrumIXWorldData!)
            CreateEllipseDeck(decksHost.transform, "Deck_H1_SmokePlatform_NW", new Vector3(-360f, 23.4f, 340f), 74f, 74f, 1.2f, DeckMatFor(148f, 148f), HazardMatFor(152f, 152f), skirtMat, pierMat);
            CreateEllipseDeck(decksHost.transform, "Deck_H2_AshDesert_N", new Vector3(20f, 19.4f, 380f), 128f, 78f, 1.2f, DeckMatFor(256f, 156f), HazardMatFor(262f, 160f), skirtMat, pierMat);
            CreateEllipseDeck(decksHost.transform, "Deck_H3_PressureGrid_NE", new Vector3(300f, 17.4f, 260f), 94f, 94f, 1.2f, DeckMatFor(188f, 188f), HazardMatFor(192f, 192f), skirtMat, pierMat);
            CreateEllipseDeck(decksHost.transform, "Deck_H4_IronAqueducts_WC", new Vector3(-160f, 13.4f, 40f), 110f, 84f, 1.2f, DeckMatFor(220f, 168f), HazardMatFor(226f, 172f), skirtMat, pierMat);
            CreateEllipseDeck(decksHost.transform, "Deck_H5_SouthDome_SW", new Vector3(-320f, 11.4f, -280f), 92f, 92f, 1.2f, DeckMatFor(184f, 184f), HazardMatFor(188f, 188f), skirtMat, pierMat);
            CreateEllipseDeck(decksHost.transform, "Deck_H6_ExcavationPits_S", new Vector3(60f, 5.4f, -360f), 114f, 78f, 1.2f, DeckMatFor(228f, 156f), HazardMatFor(234f, 160f), skirtMat, pierMat);
            CreateEllipseDeck(decksHost.transform, "Deck_H6b_Antechamber_SE",
                new Vector3(FerrumIXWorldData.AntechamberCenterX, FerrumIXWorldData.AntechamberY - 0.6f, FerrumIXWorldData.AntechamberCenterZ),
                48f, 44f, 1.2f, DeckMatFor(96f, 88f), HazardMatFor(98f, 90f), skirtMat, pierMat);
            CreateEllipseDeck(decksHost.transform, "Deck_H7_KargosCaldera_SE",
                new Vector3(FerrumIXWorldData.ArenaCenterX, -0.6f, FerrumIXWorldData.ArenaCenterZ),
                FerrumIXWorldData.ArenaRadius, FerrumIXWorldData.ArenaRadius, 1.2f,
                DeckMatFor(FerrumIXWorldData.ArenaRadius * 2f, FerrumIXWorldData.ArenaRadius * 2f),
                HazardMatFor(FerrumIXWorldData.ArenaRadius * 2.05f, FerrumIXWorldData.ArenaRadius * 2.05f),
                skirtMat, pierMat);

            // Estradas espirais descendentes e viadutos contínuos sobre lava
            void Ramp(string name, Vector3 a, Vector3 b, float w, bool hazardRail = false)
            {
                float len = Vector3.Distance(a, b) + 2.5f;
                var dMat = DeckMatFor(w, len);
                var rMat = hazardRail ? HazardMatFor(len, 4f) : GirderMatFor(len);
                CreateRampDeck(decksHost.transform, name, a, b, w, dMat, rMat, pierMat);
            }

            Ramp("Road_1to2_A", new Vector3(-332f, 24f, 344f), new Vector3(-152f, 22f, 372f), 58f);
            Ramp("Road_1to2_B", new Vector3(-152f, 22f, 372f), new Vector3(20f, 20f, 380f), 58f);
            Ramp("Road_2to3_A", new Vector3(92f, 20f, 368f), new Vector3(206f, 19f, 326f), 58f);
            Ramp("Road_2to3_B", new Vector3(206f, 19f, 326f), new Vector3(300f, 18f, 260f), 58f);

            Ramp("Road_1to4_A", new Vector3(-346f, 24f, 294f), new Vector3(-254f, 19f, 166f), 54f);
            Ramp("Road_1to4_B", new Vector3(-254f, 19f, 166f), new Vector3(-160f, 14f, 40f), 54f);

            Ramp("Viaduct_3to4_A", new Vector3(226f, 18f, 224f), new Vector3(30f, 16f, 130f), 50f);
            Ramp("Viaduct_3to4_B", new Vector3(30f, 16f, 130f), new Vector3(-160f, 14f, 40f), 50f);

            Ramp("Road_4to5_A", new Vector3(-208f, 14f, -20f), new Vector3(-268f, 13f, -154f), 54f);
            Ramp("Road_4to5_B", new Vector3(-268f, 13f, -154f), new Vector3(-320f, 12f, -280f), 54f);

            Ramp("Road_5to6_A", new Vector3(-244f, 12f, -298f), new Vector3(-92f, 9f, -344f), 54f);
            Ramp("Road_5to6_B", new Vector3(-92f, 9f, -344f), new Vector3(60f, 6f, -360f), 54f);

            Ramp("Viaduct_4to6_A", new Vector3(-98f, 14f, -18f), new Vector3(-18f, 10f, -192f), 46f);
            Ramp("Viaduct_4to6_B", new Vector3(-18f, 10f, -192f), new Vector3(60f, 6f, -360f), 46f);

            Ramp("Road_3toAntechamber_A", new Vector3(302f, 18f, 174f), new Vector3(292f, 12f, 28f), 46f);
            Ramp("Road_3toAntechamber_B", new Vector3(292f, 12f, 28f), new Vector3(224f, 7f, -148f), 46f);
            Ramp("Road_3toAntechamber_C", new Vector3(224f, 7f, -148f), new Vector3(175f, 3f, -310f), 46f);

            Ramp("Road_6toAntechamber", new Vector3(112f, 6f, -340f), new Vector3(175f, 3f, -310f), 58f);
            Ramp("Bridge_RefineryGateToArena_A", new Vector3(175f, 3f, -310f), new Vector3(258f, 0f, -258f), 50f, hazardRail: true);
            Ramp("Bridge_RefineryGateToArena_B", new Vector3(258f, 0f, -258f), new Vector3(290f, 0f, -240f), 54f, hazardRail: true);

            // 4 rampas/viadutos cardeais ligando o núcleo interno ao Anel da Caldeira Externa (R = 455..920m)
            var causeways = FerrumIXWorldData.GetOuterCausewaySegments();
            string[] causewayNames =
            {
                "OuterCauseway_N",
                "OuterCauseway_E_A",
                "OuterCauseway_E_B",
                "OuterCauseway_S",
                "OuterCauseway_W_A",
                "OuterCauseway_W_B"
            };
            for (int i = 0; i < causeways.Length; i++)
            {
                var s = causeways[i];
                string cname = i < causewayNames.Length ? causewayNames[i] : $"OuterCauseway_{i + 1:00}";
                Ramp(cname, new Vector3(s[0], s[2], s[1]), new Vector3(s[3], s[5], s[4]), s[6] * 1.9f);
            }
        }

        private void BuildMoltenIronRiversAndWaterfalls(Transform root, FerrumIXBuiltWorld built)
        {
            var lavaHost = new GameObject("FerrumIX_MoltenIronRiversAndWaterfalls");
            lavaHost.transform.SetParent(root, false);

            var lavaShader = Resources.Load<Shader>("Shaders/VFX/VFX_HangarMoltenLava")
                          ?? Resources.Load<Shader>("Shaders/Environment/PD_KharDunMagma")
                          ?? Shader.Find("Universal Render Pipeline/Lit");
            var crust = Resources.Load<Texture2D>("Textures/Hangar/ForgeVfx/hangar_lava_crust_albedo");
            var norm = Resources.Load<Texture2D>("Textures/Hangar/ForgeVfx/hangar_lava_crust_normal");
            var flow = Resources.Load<Texture2D>("Textures/Hangar/ForgeVfx/hangar_lava_heat_flow");

            Material CreateMoltenMat(string matName, bool isWaterfall)
            {
                if (lavaShader != null && lavaShader.isSupported && lavaShader.name.Contains("MoltenLava"))
                {
                    var m = new Material(lavaShader) { name = matName };
                    // Bind real VFX_HangarMoltenLava properties + defensive legacy aliases if shader exposes them.
                    if (crust != null)
                    {
                        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", crust);
                        m.mainTexture = crust;
                        if (m.HasProperty("_CrustMap")) m.SetTexture("_CrustMap", crust);
                    }
                    if (norm != null)
                    {
                        if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", norm);
                        if (m.HasProperty("_NormalMap")) m.SetTexture("_NormalMap", norm);
                    }
                    if (flow != null && m.HasProperty("_HeatFlowMap"))
                        m.SetTexture("_HeatFlowMap", flow);

                    if (m.HasProperty("_UseWorldFlow")) m.SetFloat("_UseWorldFlow", 1f);
                    if (m.HasProperty("_WorldFlowDir")) m.SetVector("_WorldFlowDir", new Vector4(0.95f, -0.32f, 0f, 0f));
                    if (m.HasProperty("_WorldFlowScale")) m.SetFloat("_WorldFlowScale", isWaterfall ? 0.085f : 0.055f);
                    if (m.HasProperty("_WorldFlowSpeed")) m.SetFloat("_WorldFlowSpeed", isWaterfall ? 0.92f : 0.42f);
                    if (m.HasProperty("_ForgeCenterXZ")) m.SetVector("_ForgeCenterXZ", new Vector4(FerrumIXWorldData.ArenaCenterX, FerrumIXWorldData.ArenaCenterZ, 0f, 0f));
                    if (m.HasProperty("_PoolSurfaceY")) m.SetFloat("_PoolSurfaceY", -6.2f);
                    if (m.HasProperty("_PoolRadius")) m.SetFloat("_PoolRadius", 420f);
                    if (m.HasProperty("_SpoutTopY")) m.SetFloat("_SpoutTopY", 58f);
                    if (m.HasProperty("_CrustTiling")) m.SetFloat("_CrustTiling", 0.065f);
                    if (m.HasProperty("_CrustStrength")) m.SetFloat("_CrustStrength", isWaterfall ? 0.36f : 0.62f);
                    if (m.HasProperty("_BlisterStrength")) m.SetFloat("_BlisterStrength", isWaterfall ? 0.72f : 1.08f);
                    if (m.HasProperty("_EmissionBoost")) m.SetFloat("_EmissionBoost", isWaterfall ? 2.05f : 1.75f);
                    if (m.HasProperty("_PoolFlowSpeed")) m.SetFloat("_PoolFlowSpeed", 0.16f);
                    if (m.HasProperty("_StreamFlowSpeed")) m.SetFloat("_StreamFlowSpeed", 0.88f);
                    if (m.HasProperty("_StreamTiling")) m.SetVector("_StreamTiling", new Vector4(3.2f, 0.14f, 0f, 0f));
                    if (m.HasProperty("_PoolDisplacement")) m.SetFloat("_PoolDisplacement", isWaterfall ? 0f : 0.05f);
                    if (m.HasProperty("_StreamDisplacement")) m.SetFloat("_StreamDisplacement", isWaterfall ? 0.06f : 0f);
                    if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.45f);
                    return m;
                }

                if (lavaShader != null && lavaShader.isSupported && lavaShader.name.Contains("Magma"))
                {
                    var m = new Material(lavaShader) { name = matName };
                    if (crust != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", crust);
                    if (m.HasProperty("_NoiseScale")) m.SetFloat("_NoiseScale", 0.08f);
                    if (m.HasProperty("_MoltenAmount")) m.SetFloat("_MoltenAmount", isWaterfall ? 0.72f : 0.56f);
                    return m;
                }

                return _loader.GetOrCreateWorldTiledIndustrialMaterial(
                    matName, new Vector2(180f, 60f), 12f,
                    new Color(1.00f, 0.48f, 0.10f, 1f),
                    0.10f, 0.85f,
                    new Color(1.00f, 0.42f, 0.08f) * 2.6f,
                    "Textures/Hangar/hangar_forge_molten_albedo",
                    "Textures/Hangar/ForgeVfx/hangar_lava_crust_normal",
                    null,
                    "Textures/Hangar/hangar_forge_molten_emissive");
            }

            var lavaRiverMat = CreateMoltenMat("MAT_FerrumIX_MoltenIronRiver", isWaterfall: false);
            var lavaFallMat = CreateMoltenMat("MAT_FerrumIX_MoltenIronFall", isWaterfall: true);
            built.AnimatedLavaMaterials.Add(lavaRiverMat);
            built.AnimatedLavaMaterials.Add(lavaFallMat);

            // Grande rio de ferro líquido central + garganta sul + bacia de magma sob a Caldeira SE
            CreateLavaSegment(lavaHost.transform, "LavaRiver_Main_W", new Vector3(-260f, -6.5f, 215f), new Vector3(185f, -6.5f, 65f), 58f, lavaRiverMat);
            CreateLavaSegment(lavaHost.transform, "LavaRiver_Main_E", new Vector3(185f, -6.5f, 65f), new Vector3(390f, -6.5f, -60f), 54f, lavaRiverMat);
            CreateLavaSegment(lavaHost.transform, "LavaRiver_SouthGorge", new Vector3(-120f, -6.5f, -150f), new Vector3(210f, -6.5f, -195f), 64f, lavaRiverMat);
            CreateLavaPlane(lavaHost.transform, "LavaBasin_KargosCaldera", new Vector3(FerrumIXWorldData.ArenaCenterX, -6.2f, FerrumIXWorldData.ArenaCenterZ), new Vector3(230f, 0.45f, 230f), lavaRiverMat);

            // 4 Cascatas monumentais de lava saindo das torres de fundição
            CreateLavaWaterfall(lavaHost.transform, "LavaWaterfall_NW", new Vector3(-205f, 20f, 235f), new Vector3(12f, 54f, 3.6f), 35f, lavaFallMat);
            CreateLavaWaterfall(lavaHost.transform, "LavaWaterfall_N", new Vector3(120f, 24f, 182f), new Vector3(13f, 62f, 3.8f), -20f, lavaFallMat);
            CreateLavaWaterfall(lavaHost.transform, "LavaWaterfall_E", new Vector3(350f, 26f, 56f), new Vector3(14f, 64f, 3.8f), -45f, lavaFallMat);
            CreateLavaWaterfall(lavaHost.transform, "LavaWaterfall_SW", new Vector3(-126f, 22f, -172f), new Vector3(12f, 58f, 3.6f), 25f, lavaFallMat);
        }

        private void BuildAcidTrenchesAndSouthDomeShield(Transform root, FerrumIXBuiltWorld built)
        {
            var acidHost = new GameObject("FerrumIX_SouthDomeAcidAndShield");
            acidHost.transform.SetParent(root, false);

            var acidShader = Resources.Load<Shader>("Shaders/VaelMoraMap/VM_AcidRiver");
            Material acidMat;
            if (acidShader != null && acidShader.isSupported)
            {
                acidMat = new Material(acidShader) { name = "MAT_FerrumIX_AcidSludge_Toxic" };
                var acidNorm = Resources.Load<Texture2D>("Textures/EnvironmentKit/Phase2/vm_acid_waterfall_a_0_mat_vm_acidflow_normal")
                            ?? Resources.Load<Texture2D>("Textures/PBR/ground_water_normal");
                var acidTex = Resources.Load<Texture2D>("Textures/EnvironmentKit/Phase2/vm_acid_waterfall_a_0_mat_vm_acidflow_albedo")
                           ?? Resources.Load<Texture2D>("Textures/PBR/ground_crystal");
                if (acidNorm != null && acidMat.HasProperty("_NormalMap")) acidMat.SetTexture("_NormalMap", acidNorm);
                if (acidTex != null && acidMat.HasProperty("_CausticsTex")) acidMat.SetTexture("_CausticsTex", acidTex);
                if (acidMat.HasProperty("_ShallowColor")) acidMat.SetColor("_ShallowColor", new Color(0.38f, 0.94f, 0.16f, 0.84f));
                if (acidMat.HasProperty("_DeepColor")) acidMat.SetColor("_DeepColor", new Color(0.05f, 0.24f, 0.04f, 0.96f));
                if (acidMat.HasProperty("_FoamColor")) acidMat.SetColor("_FoamColor", new Color(0.76f, 1.00f, 0.34f, 0.90f));
                if (acidMat.HasProperty("_FresnelColor")) acidMat.SetColor("_FresnelColor", new Color(0.56f, 0.98f, 0.26f, 1.00f));
                if (acidMat.HasProperty("_CausticColor")) acidMat.SetColor("_CausticColor", new Color(0.68f, 1.95f, 0.26f, 1.00f));
                if (acidMat.HasProperty("_ScatterColor")) acidMat.SetColor("_ScatterColor", new Color(0.42f, 1.50f, 0.18f, 1.00f));
                if (acidMat.HasProperty("_WaveAmp")) acidMat.SetFloat("_WaveAmp", 0.30f);
                if (acidMat.HasProperty("_FoamDepth")) acidMat.SetFloat("_FoamDepth", 1.15f);
                if (acidMat.HasProperty("_NormalStrength")) acidMat.SetFloat("_NormalStrength", 1.15f);
                if (acidMat.HasProperty("_CausticScale")) acidMat.SetFloat("_CausticScale", 0.26f);
                if (acidMat.HasProperty("_Tiling")) acidMat.SetVector("_Tiling", new Vector4(0.14f, 0.14f, 0f, 0f));
                if (acidMat.HasProperty("_FlowDir")) acidMat.SetVector("_FlowDir", new Vector4(0.95f, 0.15f, 0.52f, 0f));
                if (acidMat.HasProperty("_WaveSpeed")) acidMat.SetVector("_WaveSpeed", new Vector4(0.055f, 0.036f, -0.042f, 0.062f));
                if (acidMat.HasProperty("_UseEdgeMask")) acidMat.SetFloat("_UseEdgeMask", 0f);
                acidMat.renderQueue = (int)RenderQueue.Transparent - 10;
            }
            else
            {
                acidMat = _loader.GetOrCreateWorldTiledIndustrialMaterial(
                    "AcidTrenchBubblingFallback", new Vector2(160f, 40f), 8f,
                    new Color(0.38f, 0.96f, 0.20f, 1f),
                    0.08f, 0.88f,
                    new Color(0.42f, 1.65f, 0.18f),
                    "Textures/EnvironmentKit/Phase2/vm_acid_waterfall_a_0_mat_vm_acidflow_albedo",
                    "Textures/EnvironmentKit/Phase2/vm_acid_waterfall_a_0_mat_vm_acidflow_normal",
                    null,
                    "Textures/EnvironmentKit/Phase2/vm_acid_waterfall_a_0_mat_vm_acidflow_emissive",
                    bumpScale: 1.35f);
                built.AnimatedLavaMaterials.Add(acidMat);
            }

            CreateSubdividedAcidSegment(acidHost.transform, "AcidTrench_North", new Vector3(-445f, -3.5f, -185f), new Vector3(-205f, -3.5f, -165f), 36f, acidMat);
            CreateSubdividedAcidSegment(acidHost.transform, "AcidTrench_South", new Vector3(-445f, -3.5f, -370f), new Vector3(-185f, -3.5f, -395f), 36f, acidMat);
            CreateSubdividedAcidEllipse(acidHost.transform, "AcidPit_South", new Vector3(-40f, -3.2f, -430f), 74f, 22f, acidMat);

            // Cúpula Holográfica Dupla-Face protegendo a Cúpula Sul (-320, 12, -280)
            var shieldGo = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
            shieldGo.name = "Vfx_SouthCivicDomeEnergyShield";
            DestroySafe(shieldGo.GetComponent<Collider>());
            shieldGo.transform.SetParent(acidHost.transform, false);
            shieldGo.transform.position = new Vector3(-320f, 12f, -280f);
            shieldGo.transform.localScale = new Vector3(156f, 88f, 156f);
            var mr = shieldGo.GetComponent<MeshRenderer>();
            var sh = Resources.Load<Shader>("Shaders/VFX/VFX_EnergyFresnel")
                  ?? Resources.Load<Shader>("Shaders/Environment/PD_PlanetAtmosphere")
                  ?? Shader.Find("Universal Render Pipeline/Unlit");
            var smat = new Material(sh) { name = "MAT_FerrumIX_SouthDomeShield" };
            if (sh != null && sh.name.Contains("EnergyFresnel"))
            {
                var noise = Resources.Load<Texture2D>("Textures/PBR/ground_crystal");
                if (noise != null && smat.HasProperty("_NoiseTex")) smat.SetTexture("_NoiseTex", noise);
                if (smat.HasProperty("_Color")) smat.SetColor("_Color", new Color(0.18f, 0.84f, 1.00f, 0.42f));
                if (smat.HasProperty("_RimColor")) smat.SetColor("_RimColor", new Color(0.56f, 1.85f, 2.35f, 1.00f));
                if (smat.HasProperty("_FresnelPower")) smat.SetFloat("_FresnelPower", 2.5f);
                if (smat.HasProperty("_EmissionPower")) smat.SetFloat("_EmissionPower", 1.25f);
                if (smat.HasProperty("_Alpha")) smat.SetFloat("_Alpha", 0.44f);
                if (smat.HasProperty("_Tiling")) smat.SetVector("_Tiling", new Vector4(3.2f, 2.2f, 0f, 0f));
                if (smat.HasProperty("_ScrollSpeed")) smat.SetVector("_ScrollSpeed", new Vector4(0.03f, 0.05f, -0.025f, 0.04f));
            }
            else
            {
                if (smat.HasProperty("_AtmosphereColor")) smat.SetColor("_AtmosphereColor", new Color(0.22f, 0.86f, 1.00f, 0.45f));
                if (smat.HasProperty("_FresnelPower")) smat.SetFloat("_FresnelPower", 2.8f);
                if (smat.HasProperty("_Intensity")) smat.SetFloat("_Intensity", 0.78f);
                if (smat.HasProperty("_BaseColor")) smat.SetColor("_BaseColor", new Color(0.22f, 0.86f, 1.00f, 0.14f));
                if (smat.HasProperty("_SunWorldPos")) smat.SetVector("_SunWorldPos", new Vector4(-1800f, 1200f, -1400f, 1f));
            }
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
                0.85f, 0.46f,
                new Color(0.45f, 0.26f, 0.10f) * 0.45f,
                "Textures/PBR/mat_gunmetal_steel",
                "Textures/PBR/mat_gunmetal_steel_normal");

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
            var vfxHost = new GameObject("Vfx_FerrumIX_HabitatLocalSuite");
            vfxHost.transform.SetParent(root, false);

            var emberMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial(
                "MAT_FerrumIX_Embers", new Color(1.00f, 0.56f, 0.14f, 0.94f), additive: true);
            var sparkMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial(
                "MAT_FerrumIX_WeldingSparks", new Color(1.00f, 0.78f, 0.30f, 0.96f), additive: true);
            var smogMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial(
                "MAT_FerrumIX_FoundrySmog", new Color(0.18f, 0.12f, 0.10f, 0.52f), additive: false);
            var steamMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial(
                "MAT_FerrumIX_SteamVent", new Color(0.84f, 0.80f, 0.76f, 0.36f), additive: false);
            var acidMistMat = BiomeVisualPolishUtility.CreateSoftParticleMaterial(
                "MAT_FerrumIX_AcidVapor", new Color(0.42f, 0.92f, 0.22f, 0.30f), additive: false);

            void AddBoxVfx(string name, Vector3 pos, Vector3 scale, float rate, int maxParts,
                Vector2 life, Vector2 speed, Vector2 size, Vector2 riseY,
                Color colA, Color colB, Material mat)
            {
                var go = new GameObject(name);
                go.transform.SetParent(vfxHost.transform, false);
                go.transform.position = pos;
                var ps = go.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.loop = true;
                main.playOnAwake = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
                main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
                main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
                main.maxParticles = maxParts;
                main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
                var em = ps.emission;
                em.rateOverTime = rate;
                var sh = ps.shape;
                sh.shapeType = ParticleSystemShapeType.Box;
                sh.scale = scale;
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.y = new ParticleSystem.MinMaxCurve(riseY.x, riseY.y);
                var ren = go.GetComponent<ParticleSystemRenderer>();
                if (ren != null && mat != null) ren.sharedMaterial = mat;
            }

            // 1. Brasas e cinzas locais de alta densidade nos habitats vulcânicos ativos (substitui caixa rasa de 960m)
            var brightEmber = new Color(1.00f, 0.72f, 0.24f, 0.94f);
            var deepEmber = new Color(1.00f, 0.30f, 0.06f, 0.86f);
            AddBoxVfx("Vfx_Embers_H1_SmokePlatform", new Vector3(-360f, 30f, 340f), new Vector3(130f, 22f, 130f), 26f, 140,
                new Vector2(3.5f, 6.2f), new Vector2(1.4f, 3.6f), new Vector2(0.20f, 0.44f), new Vector2(1.5f, 3.2f), brightEmber, deepEmber, emberMat);
            AddBoxVfx("Vfx_Embers_H2_AshDesert", new Vector3(20f, 26f, 380f), new Vector3(190f, 22f, 130f), 30f, 160,
                new Vector2(3.8f, 6.8f), new Vector2(2.2f, 5.2f), new Vector2(0.22f, 0.48f), new Vector2(1.2f, 2.8f), brightEmber, deepEmber, emberMat);
            AddBoxVfx("Vfx_Embers_H4_IronAqueducts", new Vector3(-160f, 18f, 40f), new Vector3(180f, 26f, 150f), 34f, 180,
                new Vector2(3.6f, 6.5f), new Vector2(1.8f, 4.2f), new Vector2(0.22f, 0.52f), new Vector2(1.8f, 4.0f), brightEmber, deepEmber, emberMat);
            AddBoxVfx("Vfx_Embers_H7_KargosCaldera", new Vector3(FerrumIXWorldData.ArenaCenterX, 8f, FerrumIXWorldData.ArenaCenterZ), new Vector3(150f, 28f, 150f), 44f, 220,
                new Vector2(3.2f, 6.0f), new Vector2(2.2f, 5.4f), new Vector2(0.24f, 0.56f), new Vector2(2.2f, 4.8f), brightEmber, deepEmber, emberMat);

            // 2. Plumas de fuligem/smog subindo das chaminés das 5 torres de fundição e cidadela
            Vector3[] chimneys =
            {
                new Vector3(-220f, 62f, 250f),
                new Vector3(120f, 68f, 200f),
                new Vector3(368f, 72f, 60f),
                new Vector3(-140f, 66f, -180f),
                new Vector3(391f, 96f, -179f),
            };
            for (int i = 0; i < chimneys.Length; i++)
            {
                AddBoxVfx($"Vfx_SmogPlume_Tower_{i + 1:00}", chimneys[i], new Vector3(10f, 4f, 10f), 14f, 110,
                    new Vector2(6.0f, 9.5f), new Vector2(1.6f, 3.2f), new Vector2(9.0f, 18.0f), new Vector2(5.0f, 9.5f),
                    new Color(0.22f, 0.14f, 0.11f, 0.55f), new Color(0.08f, 0.06f, 0.06f, 0.18f), smogMat);
            }

            // 3. Jatos de vapor industrial nas válvulas de pressão (H3 Malha de Pressão NE)
            Vector3[] steamVents =
            {
                new Vector3(204f, FerrumIXTerrainSculptRules.SampleTerrainSculptedY(204f, 366f) + 6.5f, 366f),
                new Vector3(288f, FerrumIXTerrainSculptRules.SampleTerrainSculptedY(288f, 368f) + 7.5f, 368f),
                new Vector3(386f, FerrumIXTerrainSculptRules.SampleTerrainSculptedY(386f, 328f) + 7.0f, 328f),
                new Vector3(404f, FerrumIXTerrainSculptRules.SampleTerrainSculptedY(404f, 232f) + 7.2f, 232f),
            };
            for (int i = 0; i < steamVents.Length; i++)
            {
                AddBoxVfx($"Vfx_SteamVent_H3_{i + 1:00}", steamVents[i], new Vector3(2.8f, 1.5f, 2.8f), 18f, 80,
                    new Vector2(2.6f, 4.4f), new Vector2(2.4f, 4.8f), new Vector2(3.2f, 6.8f), new Vector2(4.2f, 8.2f),
                    new Color(0.88f, 0.84f, 0.78f, 0.42f), new Color(0.56f, 0.52f, 0.50f, 0.10f), steamMat);
            }

            // 4. Faíscas de forja e solda próximas aos guindastes, cadinhos e recanto de forja
            Vector3[] sparkSources =
            {
                new Vector3(-314f, 30f, 344f),
                new Vector3(-204f, 20f, 74f),
                new Vector3(300f, 24f, 260f),
                new Vector3(-262f, 14f, -250f),
            };
            for (int i = 0; i < sparkSources.Length; i++)
            {
                AddBoxVfx($"Vfx_ForgeSparks_{i + 1:00}", sparkSources[i], new Vector3(5f, 2f, 5f), 20f, 70,
                    new Vector2(1.4f, 2.8f), new Vector2(2.6f, 6.8f), new Vector2(0.16f, 0.34f), new Vector2(-1.6f, 2.4f),
                    new Color(1.00f, 0.86f, 0.42f, 0.96f), new Color(1.00f, 0.42f, 0.10f, 0.82f), sparkMat);
            }

            // 5. Vapor tóxico borbulhando sobre as trincheiras ácidas e fossa sul
            AddBoxVfx("Vfx_AcidVapor_North", new Vector3(-325f, -1.6f, -175f), new Vector3(210f, 3.5f, 28f), 26f, 110,
                new Vector2(3.2f, 5.4f), new Vector2(0.8f, 1.8f), new Vector2(3.8f, 7.2f), new Vector2(1.2f, 2.8f),
                new Color(0.48f, 0.96f, 0.22f, 0.34f), new Color(0.22f, 0.68f, 0.12f, 0.10f), acidMistMat);
            AddBoxVfx("Vfx_AcidVapor_South", new Vector3(-315f, -1.6f, -382f), new Vector3(225f, 3.5f, 28f), 26f, 110,
                new Vector2(3.2f, 5.4f), new Vector2(0.8f, 1.8f), new Vector2(3.8f, 7.2f), new Vector2(1.2f, 2.8f),
                new Color(0.48f, 0.96f, 0.22f, 0.34f), new Color(0.22f, 0.68f, 0.12f, 0.10f), acidMistMat);
            AddBoxVfx("Vfx_AcidVapor_Pit", new Vector3(-40f, -1.2f, -430f), new Vector3(120f, 3.5f, 32f), 20f, 90,
                new Vector2(3.0f, 5.0f), new Vector2(0.7f, 1.8f), new Vector2(3.6f, 6.8f), new Vector2(1.4f, 3.0f),
                new Color(0.54f, 0.98f, 0.24f, 0.36f), new Color(0.22f, 0.68f, 0.12f, 0.10f), acidMistMat);

            // 6. Respingos incandescentes na base das 4 cascatas de ferro fundido
            Vector3[] splashBases =
            {
                new Vector3(-205f, -5.6f, 235f),
                new Vector3(120f, -5.6f, 182f),
                new Vector3(350f, -5.6f, 56f),
                new Vector3(-126f, -5.6f, -172f),
            };
            for (int i = 0; i < splashBases.Length; i++)
            {
                AddBoxVfx($"Vfx_LavaSplash_{i + 1:00}", splashBases[i], new Vector3(14f, 2.5f, 6f), 24f, 90,
                    new Vector2(1.2f, 2.6f), new Vector2(3.0f, 6.8f), new Vector2(0.55f, 1.35f), new Vector2(3.6f, 7.6f),
                    new Color(1.00f, 0.78f, 0.26f, 0.92f), new Color(1.00f, 0.32f, 0.06f, 0.74f), emberMat);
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
                        barrier.transform.localScale = new Vector3(14.2f, 9.2f, 1.4f);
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

        private static void CreateEllipseDeck(
            Transform parent,
            string name,
            Vector3 center,
            float rx,
            float rz,
            float height,
            Material deckMat,
            Material hazardMat,
            Material skirtMat,
            Material pierMat)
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

            // Saias de contenção escuras e pilares de sustentação até o terreno esculpido (zero placas flutuantes!)
            float deckBottomY = center.y - height * 0.5f;
            float minTerrainY = FerrumIXTerrainSculptRules.SampleTerrainSculptedY(center.x, center.z);
            const int sampleCount = 12;
            for (int i = 0; i < sampleCount; i++)
            {
                float ang = (i / (float)sampleCount) * Mathf.PI * 2f;
                float sx = center.x + Mathf.Cos(ang) * rx * 0.90f;
                float sz = center.z + Mathf.Sin(ang) * rz * 0.90f;
                float sy = FerrumIXTerrainSculptRules.SampleTerrainSculptedY(sx, sz);
                if (sy < minTerrainY) minTerrainY = sy;
            }
            float skirtBottomY = minTerrainY - 2.5f;
            float skirtHeight = deckBottomY - skirtBottomY;
            if (skirtHeight > 0.6f)
            {
                var skirt = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
                skirt.name = name + "_RetainingSkirt";
                DestroySafe(skirt.GetComponent<Collider>());
                skirt.transform.SetParent(parent, false);
                skirt.transform.position = new Vector3(center.x, (deckBottomY + skirtBottomY) * 0.5f, center.z);
                skirt.transform.localScale = new Vector3(rx * 1.92f, skirtHeight * 0.5f, rz * 1.92f);
                var smr = skirt.GetComponent<MeshRenderer>();
                smr.sharedMaterial = skirtMat;
                smr.receiveShadows = true;
            }

            const int pierCount = 8;
            for (int i = 0; i < pierCount; i++)
            {
                float ang = (i / (float)pierCount) * Mathf.PI * 2f + 0.25f;
                float px = center.x + Mathf.Cos(ang) * rx * 0.96f;
                float pz = center.z + Mathf.Sin(ang) * rz * 0.96f;
                float pBot = FerrumIXTerrainSculptRules.SampleTerrainSculptedY(px, pz) - 2.5f;
                float pTop = deckBottomY + 0.1f;
                float pH = pTop - pBot;
                if (pH <= 0.8f) continue;

                var pier = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                pier.name = $"{name}_Buttress_{i + 1:00}";
                DestroySafe(pier.GetComponent<Collider>());
                pier.transform.SetParent(parent, false);
                pier.transform.SetPositionAndRotation(
                    new Vector3(px, (pTop + pBot) * 0.5f, pz),
                    Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f));
                pier.transform.localScale = new Vector3(5.2f, pH, 3.8f);
                pier.GetComponent<MeshRenderer>().sharedMaterial = pierMat;
            }
        }

        private static void CreateRampDeck(
            Transform parent,
            string name,
            Vector3 start,
            Vector3 end,
            float width,
            Material deckMat,
            Material girderMat,
            Material pierMat)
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

            // Barriga estrutural escura sob a pista
            var belly = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            belly.name = name + "_UnderBelly";
            DestroySafe(belly.GetComponent<Collider>());
            belly.transform.SetParent(parent, false);
            belly.transform.SetPositionAndRotation(mid - new Vector3(0f, 1.05f, 0f), rot);
            belly.transform.localScale = new Vector3(width * 0.90f, 1.2f, len + 2.0f);
            belly.GetComponent<MeshRenderer>().sharedMaterial = pierMat;

            // Pares de pilares de sustentação e travessas nos vãos elevados sobre lava/terreno
            Vector3 right = Vector3.Cross(Vector3.up, delta.normalized).normalized;
            int pierRows = Mathf.Max(2, Mathf.FloorToInt(len / 52f));
            for (int r = 1; r < pierRows; r++)
            {
                float t = r / (float)pierRows;
                Vector3 rowCenter = Vector3.Lerp(start, end, t);
                bool anyTall = false;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 p = rowCenter + right * (side * width * 0.39f);
                    float pBot = FerrumIXTerrainSculptRules.SampleTerrainSculptedY(p.x, p.z) - 2.5f;
                    float pTop = rowCenter.y - 1.15f;
                    float pH = pTop - pBot;
                    if (pH <= 0.9f) continue;
                    anyTall = true;

                    var pier = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                    pier.name = $"{name}_Pier_{r}_{(side < 0 ? "L" : "R")}";
                    DestroySafe(pier.GetComponent<Collider>());
                    pier.transform.SetParent(parent, false);
                    pier.transform.SetPositionAndRotation(new Vector3(p.x, (pTop + pBot) * 0.5f, p.z), rot);
                    pier.transform.localScale = new Vector3(3.6f, pH, 3.6f);
                    pier.GetComponent<MeshRenderer>().sharedMaterial = pierMat;
                }
                if (anyTall)
                {
                    var beam = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                    beam.name = $"{name}_CrossBeam_{r}";
                    DestroySafe(beam.GetComponent<Collider>());
                    beam.transform.SetParent(parent, false);
                    beam.transform.SetPositionAndRotation(new Vector3(rowCenter.x, rowCenter.y - 1.95f, rowCenter.z), rot);
                    beam.transform.localScale = new Vector3(width * 0.84f, 1.5f, 2.8f);
                    beam.GetComponent<MeshRenderer>().sharedMaterial = pierMat;
                }
            }
        }

        private static void CreateSubdividedAcidSegment(Transform parent, string name, Vector3 start, Vector3 end, float width, Material mat)
        {
            Vector3 delta = end - start;
            float len = delta.magnitude;
            if (len < 0.1f) return;
            Vector3 mid = (start + end) * 0.5f;
            float extLen = len + width * 0.35f;

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(delta.normalized, Vector3.up));
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildSubdividedRectMesh(name + "_Mesh", width, extLen, segX: 8, segZ: 24, metersPerTile: 8f);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void CreateSubdividedAcidEllipse(Transform parent, string name, Vector3 center, float rx, float rz, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildSubdividedEllipseMesh(name + "_Mesh", rx, rz, rings: 8, segments: 28, metersPerTile: 8f);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static Mesh BuildSubdividedRectMesh(string meshName, float width, float length, int segX, int segZ, float metersPerTile)
        {
            int cols = segX + 1;
            int rows = segZ + 1;
            var verts = new Vector3[cols * rows];
            var norms = new Vector3[cols * rows];
            var uvs = new Vector2[cols * rows];
            var tris = new int[segX * segZ * 6];
            float invTile = 1f / Mathf.Max(0.5f, metersPerTile);

            for (int iz = 0; iz < rows; iz++)
            {
                float vz = iz / (float)segZ;
                float pz = (vz - 0.5f) * length;
                for (int ix = 0; ix < cols; ix++)
                {
                    float vx = ix / (float)segX;
                    float px = (vx - 0.5f) * width;
                    int idx = iz * cols + ix;
                    verts[idx] = new Vector3(px, 0f, pz);
                    norms[idx] = Vector3.up;
                    uvs[idx] = new Vector2(px * invTile, pz * invTile);
                }
            }
            int ti = 0;
            for (int iz = 0; iz < segZ; iz++)
            {
                for (int ix = 0; ix < segX; ix++)
                {
                    int i0 = iz * cols + ix;
                    int i1 = i0 + 1;
                    int i2 = i0 + cols;
                    int i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                    tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                }
            }
            var mesh = new Mesh { name = meshName };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildSubdividedEllipseMesh(string meshName, float rx, float rz, int rings, int segments, float metersPerTile)
        {
            int vertCount = 1 + rings * segments;
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[segments * 3 + (rings - 1) * segments * 6];
            float invTile = 1f / Mathf.Max(0.5f, metersPerTile);

            verts[0] = Vector3.zero;
            norms[0] = Vector3.up;
            uvs[0] = Vector2.zero;

            for (int r = 1; r <= rings; r++)
            {
                float frac = r / (float)rings;
                for (int s = 0; s < segments; s++)
                {
                    float ang = (s / (float)segments) * Mathf.PI * 2f;
                    float px = Mathf.Cos(ang) * rx * frac;
                    float pz = Mathf.Sin(ang) * rz * frac;
                    int idx = 1 + (r - 1) * segments + s;
                    verts[idx] = new Vector3(px, 0f, pz);
                    norms[idx] = Vector3.up;
                    uvs[idx] = new Vector2(px * invTile, pz * invTile);
                }
            }

            int ti = 0;
            for (int s = 0; s < segments; s++)
            {
                int next = (s + 1) % segments;
                tris[ti++] = 0;
                tris[ti++] = 1 + next;
                tris[ti++] = 1 + s;
            }
            for (int r = 1; r < rings; r++)
            {
                int curBase = 1 + (r - 1) * segments;
                int nxtBase = 1 + r * segments;
                for (int s = 0; s < segments; s++)
                {
                    int next = (s + 1) % segments;
                    int a = curBase + s;
                    int b = curBase + next;
                    int c = nxtBase + s;
                    int d = nxtBase + next;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                    tris[ti++] = b; tris[ti++] = d; tris[ti++] = c;
                }
            }
            var mesh = new Mesh { name = meshName };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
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
