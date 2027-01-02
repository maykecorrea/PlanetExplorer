using System;
using System.Collections.Generic;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.AureaNexo;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.NoZero
{
    /// <summary>Estação interativa [F] oficial de Nó-Zero (100% compatível com <see cref="InteractableVisualGuard"/>).</summary>
    public sealed class NoZeroInteractableStation : MonoBehaviour, IWorldInteractable
    {
        public string SlotId = "";
        public NoZeroInteractKind InteractKind;
        public string InteractRefId = "";
        public float SearchRadiusMeters = 4.6f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    public sealed class NoZeroBuiltWorld
    {
        public GameObject WorldRoot;
        public Transform LoreShrinesHost;
        public OpenWorldTerrainBuildResult TerrainBuild;
        public NoZeroAssetLoadReport AssetReport;
        public EndlessHorizonVistaController HorizonVista;
        public ProceduralFoliageCarpetController FoliageCarpet;
        public readonly List<NoZeroInteractableStation> Interactables = new List<NoZeroInteractableStation>();
        public readonly Dictionary<NoZeroInteractKind, Renderer> FrequencyBeacons = new Dictionary<NoZeroInteractKind, Renderer>();
        public readonly Dictionary<string, GameObject> ChestRoots = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, CheckpointMonolithVisual> Checkpoints = new Dictionary<string, CheckpointMonolithVisual>(StringComparer.OrdinalIgnoreCase);
        public GameObject PhaseGateVisualRoot;
        public Vector3 PhaseGateClosedPosition;
        public GameObject PhaseGateEnergyBarrier;
        public GameObject PastCrystalAltarRoot;
        public GameObject RheaNpcRoot;
        public GameObject SolenneNpcRoot;
        public readonly List<Transform> ConcentricGyroRings = new List<Transform>();
        public readonly List<(Transform Shard, Vector3 BasePos, float Phase, float Amp)> FloatingCrystalShards =
            new List<(Transform, Vector3, float, float)>();
        public readonly List<(Transform Ship, float Angle, float Radius, float Height, float Speed)> SkyPatrolShips =
            new List<(Transform, float, float, float, float)>();
        public readonly List<Material> PulsingEnergyMaterials = new List<Material>();
        public Transform LocalMoteCloud;
    }

    /// <summary>
    /// Construtor 3D AAA da <b>4ª Fase — Nó-Zero (2000m × 2000m · 4 Anéis Giroscópicos Concêntricos Flutuantes)</b>:
    /// terreno abissal 10×10 via <see cref="PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain"/>,
    /// 4º Anel de Patrulha Orbital (<c>R=620..820m, Y=-2m</c>), Anel Externo (<c>R=388..446m, Y=0m</c>), Anel Médio (<c>R=214..266m, Y=+10m</c>),
    /// Disco Central do Santuário (<c>R=0..72m, Y=+22m</c>), 4 Pontes Cardeais de Patrulha + 4 Rampas Crono + 4 Pontes Douradas de Dados,
    /// anéis giroscópicos celestes colossais, tapete GPU de 2000m e todos os slots plug-and-play de <see cref="NoZeroWorldData"/>.
    /// </summary>
    public sealed class NoZeroWorldBuilder
    {
        private const float OddRingSegmentYOffset = -0.020f;
        private const float OddRingSegmentWidthInset = -0.018f;
        private const float OddRingSegmentThicknessInset = -0.008f;

        private readonly struct RingDeckSpec
        {
            public readonly float InnerR;
            public readonly float OuterR;
            public readonly float TopY;
            public readonly float Thickness;
            public readonly int Segments;

            public RingDeckSpec(float innerR, float outerR, float topY, float thickness, int segments)
            {
                InnerR = innerR;
                OuterR = outerR;
                TopY = topY;
                Thickness = thickness;
                Segments = segments;
            }
        }

        private readonly NoZeroAssetSlotLoader _loader = new NoZeroAssetSlotLoader();
        private readonly List<RingDeckSpec> _ringDecks = new List<RingDeckSpec>(3);

        public NoZeroBuiltWorld Build(Transform hostParent)
        {
            var result = new NoZeroBuiltWorld();
            var root = new GameObject("NoZero_World3D_AAA");
            if (hostParent != null) root.transform.SetParent(hostParent, false);
            result.WorldRoot = root;

            var shrinesHost = new GameObject("NoZero_LoreShrines_3D");
            shrinesHost.transform.SetParent(root.transform, false);
            result.LoreShrinesHost = shrinesHost.transform;

            ConfigureAtmosphereAndLighting(root.transform);
            result.HorizonVista = EndlessHorizonVistaController.Attach(
                root.transform,
                EndlessHorizonBiome.Phase4_NoZeroChronoHorizon,
                Vector3.zero,
                applySkybox: true,
                addSkyFillLight: true);
            BuildObsidianAbyssSubstructure(root.transform, result);
            BuildConcentricRingDecksAndBridges(root.transform);
            BuildTemporalRiftStreamsAndMirrorCanopy(root.transform, result);
            BuildConcentricGyroRingsAndPatrolShips(root.transform, result);
            result.LocalMoteCloud = BuildTemporalLoopPrismParticles(root.transform);
            result.FoliageCarpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                root.transform,
                GroundCarpetBiome.NoZeroQuantumMoss,
                new Bounds(Vector3.zero, Vector3.one * (NoZeroWorldData.HalfExtentMeters * 2f)),
                (x, z) => NoZeroTerrainSculptRules.SampleTerrainSculptedY(x, z),
                isExcluded: (x, z) =>
                {
                    if (NoZeroWorldData.IsOpticFiberTrench(x, z)) return true;
                    NoZeroWorldData.SampleWalkableFloorY(x, z, out bool walkable);
                    return walkable;
                },
                maxTotalInstances: 22000);

            var slotsHost = new GameObject("NoZero_DropInAssets_3D");
            slotsHost.transform.SetParent(root.transform, false);
            result.AssetReport = _loader.PopulateSlots(slotsHost.transform, NoZeroWorldData.GetWorldAssetSlots(), addColliders: true);

            WireInteractablesAndLandmarks(result);
            NoZeroRealisticDresser.EnsureDressed(result);
            return result;
        }

        private void ConfigureAtmosphereAndLighting(Transform root)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.04f, 0.05f, 0.11f, 1f);
            RenderSettings.fogDensity = 0.00065f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.22f, 0.34f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.12f, 0.24f, 0.36f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.04f, 0.09f, 1f);

            // Warm amber-ivory key contrasting cool teal/indigo bounce and district pools
            var starGo = new GameObject("NoZero_StarlightDirectional");
            starGo.transform.SetParent(root, false);
            starGo.transform.rotation = Quaternion.Euler(38f, -32f, 0f);
            var star = starGo.AddComponent<Light>();
            star.type = LightType.Directional;
            star.color = new Color(1.00f, 0.86f, 0.66f, 1f);
            star.intensity = 1.70f;
            star.shadows = LightShadows.Soft;

            var neonGo = new GameObject("NoZero_VioletRiftBounceLight");
            neonGo.transform.SetParent(root, false);
            neonGo.transform.rotation = Quaternion.Euler(-24f, 148f, 0f);
            var neon = neonGo.AddComponent<Light>();
            neon.type = LightType.Directional;
            neon.color = new Color(0.26f, 0.56f, 0.92f, 1f);
            neon.intensity = 0.48f;
            neon.shadows = LightShadows.None;

            // Grounded 28-42m pools separating warm amber Sanctuary/Solenne from cool teal-cyan Archive & magenta Gardens
            AddPointLight(root, "Light_MemoryDock_Landing", new Vector3(-300f, 5.5f, -295f), new Color(0.24f, 0.76f, 1.00f), 3.8f, 36f);
            AddPointLight(root, "Light_MemoryDock_Rhea", new Vector3(-284f, 4.5f, -288f), new Color(1.00f, 0.78f, 0.46f), 2.8f, 28f);

            AddPointLight(root, "Light_Loop1100_Clock", new Vector3(-306f, 6.5f, 306f), new Color(0.76f, 0.30f, 1.00f), 4.0f, 36f);
            AddPointLight(root, "Light_Loop1100_Gate", new Vector3(-320f, 5.0f, 282f), new Color(0.52f, 0.58f, 1.00f), 3.0f, 28f);

            AddPointLight(root, "Light_HologramGardens_Center", new Vector3(300f, 5.5f, -295f), new Color(0.96f, 0.24f, 0.78f), 4.0f, 38f);
            AddPointLight(root, "Light_HologramGardens_Prism", new Vector3(282f, 5.0f, -310f), new Color(1.00f, 0.32f, 0.68f), 3.2f, 28f);

            AddPointLight(root, "Light_ServerArchive_Core", new Vector3(300f, 5.5f, 295f), new Color(0.10f, 0.94f, 0.96f), 4.2f, 38f);
            AddPointLight(root, "Light_ServerArchive_Tower", new Vector3(312f, 6.0f, 276f), new Color(0.14f, 0.86f, 1.00f), 3.4f, 30f);

            AddPointLight(root, "Light_MetronomeAve_Tower", new Vector3(-240f, 15.5f, 0f), new Color(0.26f, 0.74f, 1.00f), 3.8f, 36f);
            AddPointLight(root, "Light_MetronomeAve_Gyro", new Vector3(-240f, 14.5f, -34f), new Color(0.32f, 0.62f, 1.00f), 3.2f, 30f);

            AddPointLight(root, "Light_SolenneChamber_Stage", new Vector3(240f, 14.5f, 4f), new Color(1.00f, 0.66f, 0.46f), 4.2f, 36f);
            AddPointLight(root, "Light_SolenneChamber_Fountain", new Vector3(240f, 14.0f, -18f), new Color(1.00f, 0.78f, 0.44f), 3.4f, 28f);

            AddPointLight(root, "Light_CentralSanctuary_Core", new Vector3(0f, 28.0f, 0f), new Color(1.00f, 0.82f, 0.46f), 4.4f, 42f);
            AddPointLight(root, "Light_CentralSanctuary_Altar", new Vector3(0f, 27.5f, 36f), new Color(1.00f, 0.76f, 0.32f), 4.8f, 40f);
            AddPointLight(root, "Light_CentralSanctuary_GateS", new Vector3(0f, 26.5f, -74f), new Color(1.00f, 0.72f, 0.30f), 3.6f, 32f);

            // Outer Orbital Patrol Ring cardinal beacon pools (R = 720m, Y = -2m)
            AddPointLight(root, "Light_PatrolRing_N", new Vector3(0f, 4.5f, 720f), new Color(0.22f, 0.82f, 1.00f), 3.8f, 42f);
            AddPointLight(root, "Light_PatrolRing_S", new Vector3(0f, 4.5f, -720f), new Color(0.76f, 0.34f, 1.00f), 3.8f, 42f);
            AddPointLight(root, "Light_PatrolRing_E", new Vector3(720f, 4.5f, 0f), new Color(0.18f, 0.90f, 0.96f), 3.8f, 42f);
            AddPointLight(root, "Light_PatrolRing_W", new Vector3(-720f, 4.5f, 0f), new Color(0.96f, 0.34f, 0.80f), 3.8f, 42f);

            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "NoZero_BiomePostVolume", BiomePostPreset.NoZero);
            // Boss Sentinel Arena (R <= 56m) kept 100% clear; holoboards relocated to Server Archive & Metronome Avenue
            BiomeVisualPolishUtility.PlaceDecorativeProps(root, "NoZero_CentralTemporalProps", new[]
            {
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase4/nz_scifi_holoboard", new Vector3(342f, 0f, 276f), -135f, 4.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase4/nz_scifi_holoboard", new Vector3(268f, 0f, 336f), -45f, 4.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase4/nz_scifi_holoboard", new Vector3(-254f, 10f, 38f), 90f, 4.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase4/nz_scifi_holoboard", new Vector3(-254f, 10f, -38f), 90f, 4.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase4/nz_scifi_server_rack", new Vector3(-284f, 0f, -310f), 10f, 3.8f),
                new BiomeVisualPolishUtility.PropPlacement("Models/EnvironmentKit/Phase4/nz_scifi_server_rack", new Vector3(284f, 0f, 284f), 170f, 3.8f),
            }, "NoZero");
        }

        private void BuildObsidianAbyssSubstructure(Transform root, NoZeroBuiltWorld built)
        {
            var terrainCfg = new BiomeTerrainMaterialConfig
            {
                MaterialName = "Mat_NoZero_ObsidianAbyss_AAA",
                LayerAlbedoPaths = new[]
                {
                    "Textures/PBR/ground_asphalt",
                    "Textures/PBR/mat_slate_armor",
                    "Textures/PBR/ground_pbr_01_sovereign_plaza",
                    "Textures/PBR/mat_basalt_ore",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock",
                    "Textures/PBR/ground_ice"
                },
                LayerNormalPaths = new[]
                {
                    "Textures/PBR/ground_asphalt_normal",
                    "Textures/PBR/mat_slate_armor_normal",
                    "Textures/PBR/ground_pbr_01_sovereign_plaza_normal",
                    "Textures/PBR/mat_basalt_ore_normal",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock_normal",
                    "Textures/PBR/ground_ice_normal"
                },
                LayerTints = new[]
                {
                    new Color(0.28f, 0.28f, 0.32f, 1f), // L0: deep charcoal basalt
                    new Color(0.46f, 0.50f, 0.58f, 1f), // L1: wet cool slate (~0.48)
                    new Color(0.92f, 0.89f, 0.84f, 1f), // L2: pale warm marble (~0.92)
                    new Color(0.24f, 0.25f, 0.30f, 1f), // L3: stark triplanar cliff basalt
                    new Color(0.88f, 0.34f, 0.96f, 1f), // L4: magenta rift crystal
                    new Color(0.32f, 0.90f, 1.00f, 1f)  // L5: icy cyan glass
                },
                LayerScales = new[] { 9.0f, 11.0f, 10.0f, 12.0f, 10.0f, 8.0f },
                LayerSmoothness = new[] { 0.32f, 0.72f, 0.84f, 0.24f, 0.68f, 0.94f },
                EmissiveColor = new Color(0.14f, 0.86f, 1.0f, 1f),
                EmissiveIntensity = 1.65f,
                EmissivePulseSpeed = 1.65f,
                WetSmoothness = 0.94f,
                WetDarken = 0.38f,
                MacroStrength = 0.42f,
                HeightBlendContrast = 2.40f,
                TriplanarStartSlope = 0.14f,
                TriplanarSharpness = 6.0f,
                NormalStrength = 1.30f,
                SplatResolution = 1024,
                WorldSizeMeters = NoZeroWorldData.HalfExtentMeters * 2f
            };

            built.TerrainBuild = PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                root,
                "NoZero_ObsidianAbyss",
                NoZeroWorldData.HalfExtentMeters * 2f,
                NoZeroTerrainSculptRules.SampleTerrainSculptedY,
                NoZeroTerrainSculptRules.ComputeSoilWeights,
                terrainCfg,
                chunksPerSide: 10,
                quadsPerChunk: 48,
                addMeshColliders: false);
        }

        private void BuildConcentricRingDecksAndBridges(Transform root)
        {
            _ringDecks.Clear();
            var decksHost = new GameObject("NoZero_GyroscopeRingsAndBridges");
            decksHost.transform.SetParent(root, false);

            var obsidianDeckMat = _loader.GetOrCreateCyberMaterial(
                "DeckObsidianGlass",
                new Color(0.14f, 0.15f, 0.24f, 1f),
                0.80f, 0.78f,
                new Color(0.08f, 0.14f, 0.28f) * 0.35f,
                "Textures/PBR/ground_pbr_01_sovereign_plaza");
            var cyanRailMat = _loader.GetOrCreateCyberMaterial(
                "FiberCyanRail",
                new Color(0.20f, 0.92f, 1.00f, 1f),
                0.35f, 0.90f,
                new Color(0.18f, 0.88f, 1.00f) * 1.65f);
            var violetTrimMat = _loader.GetOrCreateCyberMaterial(
                "NeonVioletTrim",
                new Color(0.76f, 0.30f, 1.00f, 1f),
                0.40f, 0.90f,
                new Color(0.74f, 0.28f, 1.00f) * 1.75f);
            var goldBridgeMat = _loader.GetOrCreateCyberMaterial(
                "GoldenDataBridge",
                new Color(0.95f, 0.76f, 0.30f, 1f),
                0.78f, 0.82f,
                new Color(0.92f, 0.68f, 0.20f) * 0.85f,
                "Textures/PBR/ground_pbr_01_sovereign_plaza");

            // 1. Anel Externo 360° (R = 388..446m, Y = 0m)
            CreateRingDeck(decksHost.transform, "OuterRing_Deck",
                NoZeroWorldData.OuterRingInnerRadius, NoZeroWorldData.OuterRingOuterRadius,
                NoZeroWorldData.OuterRingY, 1.4f, 72, obsidianDeckMat, violetTrimMat);

            // 2. Anel Médio 360° (R = 214..266m, Y = +10m)
            CreateRingDeck(decksHost.transform, "MiddleRing_Deck",
                NoZeroWorldData.MiddleRingInnerRadius, NoZeroWorldData.MiddleRingOuterRadius,
                NoZeroWorldData.MiddleRingY, 1.4f, 64, obsidianDeckMat, cyanRailMat);

            // 3. Disco Central do Santuário (R = 0..72m, Y = +22m)
            CreateCylinderDeck(decksHost.transform, "CentralSanctuary_Disc",
                new Vector3(0f, NoZeroWorldData.CentralDiscY - 0.7f, 0f),
                NoZeroWorldData.CentralDiscRadius, 1.4f, obsidianDeckMat, goldBridgeMat);

            // 4. Quatro Rampas Crono (Anel Externo -> Médio, N/S/L/O, Y = 0m -> +10m)
            float rOut = NoZeroWorldData.OuterRingInnerRadius + 6f;
            float rMidOut = NoZeroWorldData.MiddleRingOuterRadius - 6f;
            float rampW = NoZeroWorldData.RampHalfWidth * 2f;
            CreateRampDeck(decksHost.transform, "ChronoRamp_N", new Vector3(0f, 0f, rOut), new Vector3(0f, 10f, rMidOut), rampW, obsidianDeckMat, cyanRailMat);
            CreateRampDeck(decksHost.transform, "ChronoRamp_S", new Vector3(0f, 0f, -rOut), new Vector3(0f, 10f, -rMidOut), rampW, obsidianDeckMat, cyanRailMat);
            CreateRampDeck(decksHost.transform, "ChronoRamp_E", new Vector3(rOut, 0f, 0f), new Vector3(rMidOut, 10f, 0f), rampW, obsidianDeckMat, cyanRailMat);
            CreateRampDeck(decksHost.transform, "ChronoRamp_W", new Vector3(-rOut, 0f, 0f), new Vector3(-rMidOut, 10f, 0f), rampW, obsidianDeckMat, cyanRailMat);

            // 5. Quatro Pontes Douradas de Dados (Anel Médio -> Disco Central, N/S/L/O, Y = +10m -> +22m)
            float rMidIn = NoZeroWorldData.MiddleRingInnerRadius + 6f;
            float rDisc = NoZeroWorldData.CentralDiscRadius - 4f;
            float bridgeW = NoZeroWorldData.BridgeHalfWidth * 2f;
            CreateRampDeck(decksHost.transform, "GoldenBridge_N", new Vector3(0f, 10f, rMidIn), new Vector3(0f, 22f, rDisc), bridgeW, goldBridgeMat, cyanRailMat);
            CreateRampDeck(decksHost.transform, "GoldenBridge_S", new Vector3(0f, 10f, -rMidIn), new Vector3(0f, 22f, -rDisc), bridgeW, goldBridgeMat, cyanRailMat);
            CreateRampDeck(decksHost.transform, "GoldenBridge_E", new Vector3(rMidIn, 10f, 0f), new Vector3(rDisc, 22f, 0f), bridgeW, goldBridgeMat, cyanRailMat);
            CreateRampDeck(decksHost.transform, "GoldenBridge_W", new Vector3(-rMidIn, 10f, 0f), new Vector3(-rDisc, 22f, 0f), bridgeW, goldBridgeMat, cyanRailMat);

            // 6. 4º Anel de Patrulha Orbital Externo 360° (R = 620..820m, Y = -2m)
            CreateRingDeck(decksHost.transform, "PatrolRing_Deck",
                NoZeroWorldData.PatrolRingInnerRadius, NoZeroWorldData.PatrolRingOuterRadius,
                NoZeroWorldData.PatrolRingY, 1.4f, 96, obsidianDeckMat, cyanRailMat);

            // 7. Quatro Pontes Cardeais de Patrulha (Anel Externo R=446m -> 4º Anel R=620m, N/S/L/O, Y = 0m -> -2m)
            float rPatrolIn = NoZeroWorldData.PatrolRingInnerRadius + 6f;
            float rOuterEdge = NoZeroWorldData.OuterRingOuterRadius - 6f;
            float patrolBridgeW = NoZeroWorldData.PatrolBridgeHalfWidth * 2f;
            CreateRampDeck(decksHost.transform, "PatrolBridge_N", new Vector3(0f, NoZeroWorldData.PatrolRingY, rPatrolIn), new Vector3(0f, NoZeroWorldData.OuterRingY, rOuterEdge), patrolBridgeW, goldBridgeMat, violetTrimMat);
            CreateRampDeck(decksHost.transform, "PatrolBridge_S", new Vector3(0f, NoZeroWorldData.PatrolRingY, -rPatrolIn), new Vector3(0f, NoZeroWorldData.OuterRingY, -rOuterEdge), patrolBridgeW, goldBridgeMat, violetTrimMat);
            CreateRampDeck(decksHost.transform, "PatrolBridge_E", new Vector3(rPatrolIn, NoZeroWorldData.PatrolRingY, 0f), new Vector3(rOuterEdge, NoZeroWorldData.OuterRingY, 0f), patrolBridgeW, goldBridgeMat, violetTrimMat);
            CreateRampDeck(decksHost.transform, "PatrolBridge_W", new Vector3(-rPatrolIn, NoZeroWorldData.PatrolRingY, 0f), new Vector3(-rOuterEdge, NoZeroWorldData.OuterRingY, 0f), patrolBridgeW, goldBridgeMat, violetTrimMat);
        }

        private void BuildTemporalRiftStreamsAndMirrorCanopy(Transform root, NoZeroBuiltWorld built)
        {
            var riftHost = new GameObject("NoZero_TemporalRiftsAndOpticStreams");
            riftHost.transform.SetParent(root, false);

            var violetStreamMat = _loader.GetOrCreateCyberMaterial(
                "TemporalRiftViolet",
                new Color(0.68f, 0.22f, 1.00f, 1f),
                0.15f, 0.95f,
                new Color(0.84f, 0.28f, 1.00f) * 2.5f,
                "Textures/PBR/mat_crystal_energy");
            var cyanStreamMat = _loader.GetOrCreateCyberMaterial(
                "QuantumStreamCyan",
                new Color(0.14f, 0.88f, 1.00f, 1f),
                0.15f, 0.95f,
                new Color(0.16f, 0.92f, 1.00f) * 2.3f,
                "Textures/PBR/mat_crystal_energy");
            built.PulsingEnergyMaterials.Add(violetStreamMat);
            built.PulsingEnergyMaterials.Add(cyanStreamMat);

            // Anéis luminosos flutuando acima dos terraços abissais mais íngremes
            CreateEnergyRing(riftHost.transform, "AbyssFiberRing_Inner", 142f, -5.2f, 10f, 48, cyanStreamMat);
            CreateEnergyRing(riftHost.transform, "AbyssFiberRing_Outer", 326f, -5.8f, 12f, 56, violetStreamMat);
            CreateEnergyRing(riftHost.transform, "AbyssFiberRing_PatrolGap", 533f, -6.0f, 12f, 72, cyanStreamMat);
            CreateEnergyRing(riftHost.transform, "AbyssFiberRing_Horizon", 830f, -7.2f, 14f, 84, violetStreamMat);

            // Feixes horizontais cruzando os 4 eixos cardeais acima das pontes (estendidos até o 4º anel)
            CreateEnergyBeam(riftHost.transform, "OpticRibbon_NorthSouth", new Vector3(0f, 42f, 0f), new Vector3(1.1f, 1.1f, 1640f), 0f, violetStreamMat);
            CreateEnergyBeam(riftHost.transform, "OpticRibbon_EastWest", new Vector3(0f, 42f, 0f), new Vector3(1640f, 1.1f, 1.1f), 0f, cyanStreamMat);

            // Overhead chrono rings framing the Boss Sentinel arena monumentally without blocking combat
            var chronoRingsPrefab = Resources.Load<GameObject>("Models/VFX/vfx_chrono_rings");
            if (chronoRingsPrefab != null)
            {
                var chronoRings = UnityEngine.Object.Instantiate(chronoRingsPrefab, riftHost.transform);
                chronoRings.name = "Vfx_BossSentinel_ChronoRings";
                foreach (var c in chronoRings.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                chronoRings.transform.position = new Vector3(0f, 54f, 14f);
                chronoRings.transform.rotation = Quaternion.Euler(10f, 0f, -6f);
                chronoRings.transform.localScale = Vector3.one * 8.5f;
                foreach (var r in chronoRings.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                built.ConcentricGyroRings.Add(chronoRings.transform);
            }

            // Cúpula prismática translúcida sobre a Câmara da Violinista Solenne (Anel Médio Leste)
            var domeGo = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
            domeGo.name = "Vfx_SolennePrismCanopy";
            DestroySafe(domeGo.GetComponent<Collider>());
            domeGo.transform.SetParent(riftHost.transform, false);
            domeGo.transform.position = new Vector3(240f, 10f, 0f);
            domeGo.transform.localScale = new Vector3(92f, 54f, 92f);
            var mr = domeGo.GetComponent<MeshRenderer>();
            var sh = Resources.Load<Shader>("Shaders/Environment/PD_PlanetAtmosphere")
                  ?? Shader.Find("Universal Render Pipeline/Unlit");
            var smat = new Material(sh) { name = "MAT_NoZero_SolenneCanopy" };
            if (smat.HasProperty("_AtmosphereColor")) smat.SetColor("_AtmosphereColor", new Color(0.96f, 0.56f, 0.34f, 0.38f));
            if (smat.HasProperty("_FresnelPower")) smat.SetFloat("_FresnelPower", 2.9f);
            if (smat.HasProperty("_Intensity")) smat.SetFloat("_Intensity", 0.78f);
            if (smat.HasProperty("_BaseColor")) smat.SetColor("_BaseColor", new Color(0.96f, 0.58f, 0.38f, 0.12f));
            smat.renderQueue = (int)RenderQueue.Transparent + 4;
            mr.sharedMaterial = smat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void BuildConcentricGyroRingsAndPatrolShips(Transform root, NoZeroBuiltWorld built)
        {
            var skyHost = new GameObject("NoZero_ConcentricGyroRingsAndShips");
            skyHost.transform.SetParent(root, false);

            var obsidianRingMat = _loader.GetOrCreateCyberMaterial(
                "GyroRingObsidianViolet",
                new Color(0.16f, 0.12f, 0.30f, 1f),
                0.86f, 0.74f,
                new Color(0.64f, 0.24f, 1.00f) * 0.95f,
                "Textures/PBR/mat_titanium_hull");
            var cyanRingMat = _loader.GetOrCreateCyberMaterial(
                "GyroRingQuantumCyan",
                new Color(0.12f, 0.24f, 0.36f, 1f),
                0.84f, 0.78f,
                new Color(0.18f, 0.86f, 1.00f) * 0.85f,
                "Textures/PBR/mat_titanium_hull");

            built.ConcentricGyroRings.Add(CreateGyroRing(skyHost.transform, "GyroRing_Inner", new Vector3(0f, 185f, 0f), 260f, 14f, 9f, Quaternion.Euler(14f, 0f, -11f), cyanRingMat));
            built.ConcentricGyroRings.Add(CreateGyroRing(skyHost.transform, "GyroRing_Middle", new Vector3(0f, 225f, 0f), 410f, 18f, 11f, Quaternion.Euler(-16f, 18f, 13f), obsidianRingMat));
            built.ConcentricGyroRings.Add(CreateGyroRing(skyHost.transform, "GyroRing_Outer", new Vector3(0f, 275f, 0f), 560f, 22f, 13f, Quaternion.Euler(11f, -14f, -8f), obsidianRingMat));
            built.ConcentricGyroRings.Add(CreateGyroRing(skyHost.transform, "GyroRing_PatrolHorizon", new Vector3(0f, 330f, 0f), 790f, 26f, 15f, Quaternion.Euler(-9f, 12f, 7f), cyanRingMat));
            // Lifted to Y=245m, Z=560m so vertical ring cleanly clears Citadel_MetronomeSpire_North (Z=470m, Y=-8..102m)
            built.ConcentricGyroRings.Add(CreateGyroRing(skyHost.transform, "GyroRing_MetronomeVertical", new Vector3(0f, 245f, 560f), 175f, 14f, 9f, Quaternion.Euler(86f, 0f, 0f), obsidianRingMat));

            const string shardResourcePath = "Models/EnvironmentKit/Phase4/nz_crystal_chrono_spire";
            var shardPrefab = Resources.Load<GameObject>(shardResourcePath);
            float shardBaseHeight = 1f;
            if (shardPrefab != null)
            {
                var probe = UnityEngine.Object.Instantiate(shardPrefab, skyHost.transform);
                if (TryComputeRendererHeight(probe, out float hNative) && hNative > 0.05f)
                    shardBaseHeight = hNative;
                DestroySafe(probe);
            }
            var shardFallbackMat = shardPrefab == null ? _loader.GetOrCreateCyberMaterial(
                "FloatingGlassShard",
                new Color(0.55f, 0.82f, 1.00f, 1f),
                0.35f, 0.95f,
                new Color(0.32f, 0.74f, 1.00f) * 0.85f,
                "Textures/PBR/mat_crystal_energy") : null;

            for (int i = 0; i < 20; i++)
            {
                float ang = (i / 20f) * Mathf.PI * 2f;
                float rad = 140f + (i % 4) * 95f;
                float h = 38f + (i % 5) * 18f;
                float targetH = 14f + (i % 4) * 5.0f;
                Vector3 basePos = new Vector3(Mathf.Cos(ang) * rad, h, Mathf.Sin(ang) * rad);
                GameObject shard;
                if (shardPrefab != null)
                {
                    shard = UnityEngine.Object.Instantiate(shardPrefab, skyHost.transform);
                    shard.name = $"FloatingGlassShard_{i + 1:00}";
                    foreach (var c in shard.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                    PlanetaryDriveKitDresserBase.EnsureEnvironmentKitMaterialsHaveTextures(shard, shardResourcePath);
                    float s = Mathf.Clamp(targetH / shardBaseHeight, 0.1f, 25f);
                    shard.transform.localScale = Vector3.one * s;
                    foreach (var smr in shard.GetComponentsInChildren<Renderer>(true))
                    {
                        if (smr != null) smr.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
                else
                {
                    shard = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                    shard.name = $"FloatingGlassShard_{i + 1:00}";
                    DestroySafe(shard.GetComponent<Collider>());
                    shard.transform.SetParent(skyHost.transform, false);
                    shard.transform.localScale = new Vector3(3.0f + (i % 3), targetH, 2.2f + (i % 2));
                    var smr = shard.GetComponent<MeshRenderer>();
                    smr.sharedMaterial = shardFallbackMat;
                    smr.shadowCastingMode = ShadowCastingMode.Off;
                }
                shard.transform.position = basePos;
                shard.transform.rotation = Quaternion.Euler(14f * (i % 3), ang * Mathf.Rad2Deg, 16f * ((i + 1) % 3));
                built.FloatingCrystalShards.Add((shard.transform, basePos, i * 0.65f, 2.2f + (i % 3) * 0.9f));
            }

            string shipAssetKey = "ship_imperial_merchant_frigate";
            var shipPrefab = Resources.Load<GameObject>("Models/AureaNexo/Ships/ship_imperial_merchant_frigate");
            if (shipPrefab == null)
            {
                shipAssetKey = "ship_imperial_cargo_freighter";
                shipPrefab = Resources.Load<GameObject>("Models/AureaNexo/Ships/ship_imperial_cargo_freighter");
            }
            if (shipPrefab != null)
            {
                var aureaLoader = new AureaNexoAssetSlotLoader();
                for (int i = 0; i < 8; i++)
                {
                    var ship = UnityEngine.Object.Instantiate(shipPrefab, skyHost.transform);
                    ship.name = $"NoZero_SkyPatrol_{i + 1:00}";
                    foreach (var c in ship.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                    if (!aureaLoader.ApplyAssetMaterials(ship, shipAssetKey))
                        AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(ship, shipAssetKey);
                    ship.transform.localScale = Vector3.one * (i % 2 == 0 ? 1.8f : 1.25f);
                    float ang = (i / 8f) * Mathf.PI * 2f;
                    float rad = 180f + (i % 3) * 115f;
                    float h = 76f + (i % 3) * 22f;
                    float spd = (i % 2 == 0 ? 1f : -1f) * (0.06f + (i % 3) * 0.02f);
                    ship.transform.position = new Vector3(Mathf.Cos(ang) * rad, h, Mathf.Sin(ang) * rad);
                    built.SkyPatrolShips.Add((ship.transform, ang, rad, h, spd));
                }
            }
        }

        private static Transform BuildTemporalLoopPrismParticles(Transform root)
        {
            // Dense camera/hero-following 60x18x60m glitch-dust & chrono-mote cloud
            var localGo = CreateMoteEmitter(
                root,
                "Vfx_NoZero_TemporalLoopPrisms",
                new Vector3(NoZeroWorldData.DefaultSpawnX, 6f, NoZeroWorldData.DefaultSpawnZ),
                new Vector3(60f, 18f, 60f),
                maxParticles: 620,
                rateOverTime: 78f,
                colA: new Color(0.28f, 0.92f, 1.00f, 0.92f),
                colB: new Color(0.96f, 0.72f, 0.36f, 0.84f),
                minSize: 0.16f,
                maxSize: 0.44f,
                worldSpace: true);

            // Per-district temperature-matched atmospheric mote plumes
            var districts = new (string Name, Vector3 Pos, Color A, Color B)[]
            {
                ("Vfx_DistrictMotes_MemoryDock", new Vector3(-300f, 5f, -295f), new Color(0.24f, 0.78f, 1.00f, 0.85f), new Color(0.68f, 0.92f, 1.00f, 0.75f)),
                ("Vfx_DistrictMotes_Loop1100", new Vector3(-300f, 5f, 295f), new Color(0.76f, 0.34f, 1.00f, 0.85f), new Color(0.46f, 0.62f, 1.00f, 0.75f)),
                ("Vfx_DistrictMotes_HologramGardens", new Vector3(300f, 5f, -295f), new Color(0.98f, 0.24f, 0.76f, 0.88f), new Color(1.00f, 0.56f, 0.84f, 0.78f)),
                ("Vfx_DistrictMotes_ServerArchive", new Vector3(300f, 5f, 295f), new Color(0.10f, 0.96f, 0.96f, 0.90f), new Color(0.24f, 0.72f, 1.00f, 0.78f)),
                ("Vfx_DistrictMotes_MetronomeAve", new Vector3(-240f, 15f, 0f), new Color(0.28f, 0.74f, 1.00f, 0.86f), new Color(0.56f, 0.46f, 1.00f, 0.76f)),
                ("Vfx_DistrictMotes_SolenneChamber", new Vector3(240f, 15f, 0f), new Color(1.00f, 0.68f, 0.40f, 0.88f), new Color(1.00f, 0.84f, 0.58f, 0.78f)),
                ("Vfx_DistrictMotes_CentralSanctuary", new Vector3(0f, 28f, 0f), new Color(1.00f, 0.78f, 0.32f, 0.92f), new Color(1.00f, 0.90f, 0.56f, 0.82f)),
            };
            var districtsHost = new GameObject("Vfx_NoZero_DistrictMotes");
            districtsHost.transform.SetParent(root, false);
            for (int i = 0; i < districts.Length; i++)
            {
                var d = districts[i];
                CreateMoteEmitter(
                    districtsHost.transform, d.Name, d.Pos, new Vector3(18f, 12f, 18f),
                    maxParticles: 64, rateOverTime: 9f, colA: d.A, colB: d.B,
                    minSize: 0.20f, maxSize: 0.48f, worldSpace: true);
            }

            return localGo != null ? localGo.transform : null;
        }

        private static GameObject CreateMoteEmitter(
            Transform parent,
            string name,
            Vector3 pos,
            Vector3 boxScale,
            int maxParticles,
            float rateOverTime,
            Color colA,
            Color colB,
            float minSize,
            float maxSize,
            bool worldSpace)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.2f, 7.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.maxParticles = maxParticles;
            main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
            var emission = ps.emission;
            emission.rateOverTime = rateOverTime;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxScale;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(0.7f, 1.9f);

            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (ren != null)
            {
                var m = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_" + name, colA, additive: true);
                if (m != null) ren.sharedMaterial = m;
            }
            return go;
        }

        private static bool TryComputeRendererHeight(GameObject root, out float height)
        {
            height = 0f;
            if (root == null) return false;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            bool has = false;
            Bounds bounds = default;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var b = r.bounds;
                if (b.size.sqrMagnitude < 1e-6f) continue;
                if (!has) { bounds = b; has = true; }
                else bounds.Encapsulate(b);
            }
            if (!has) return false;
            height = bounds.size.y;
            return height > 0.01f;
        }

        private void WireInteractablesAndLandmarks(NoZeroBuiltWorld built)
        {
            if (built?.AssetReport == null) return;

            for (int i = 0; i < built.AssetReport.Slots.Count; i++)
            {
                var pop = built.AssetReport.Slots[i];
                var spec = pop.Spec;
                if (spec == null || pop.RootObject == null) continue;

                if (spec.IsInteractable)
                {
                    var st = pop.RootObject.AddComponent<NoZeroInteractableStation>();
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
                    case NoZeroInteractKind.Checkpoint:
                        var cpVis = pop.RootObject.GetComponentInChildren<CheckpointMonolithVisual>(true);
                        if (cpVis != null && !string.IsNullOrEmpty(spec.InteractRefId))
                            built.Checkpoints[spec.InteractRefId] = cpVis;
                        break;

                    case NoZeroInteractKind.FrequencyTowerLow:
                    case NoZeroInteractKind.FrequencyTowerMid:
                    case NoZeroInteractKind.FrequencyTowerHigh:
                    {
                        var beacon = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
                        beacon.name = "FrequencyResonatorOrb";
                        DestroySafe(beacon.GetComponent<Collider>());
                        beacon.transform.SetParent(pop.RootObject.transform, false);
                        beacon.transform.localPosition = new Vector3(0f, 5.45f, 0f);
                        beacon.transform.localScale = Vector3.one * 0.78f;
                        var mr = beacon.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = new Material(_loader.GetOrCreateCyberMaterial(
                            "FreqUntuned_" + spec.SlotId,
                            new Color(1.00f, 0.24f, 0.62f, 1f), 0.1f, 0.92f,
                            new Color(1.00f, 0.20f, 0.58f) * 2.8f));
                        built.FrequencyBeacons[spec.InteractKind] = mr;
                        PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                            pop.RootObject, PlanetDiscover.Core.World.EtherealMistTheme.CosmicPortal, 0.90f, 0.75f);
                        break;
                    }

                    case NoZeroInteractKind.MetronomePhaseGate:
                    {
                        built.PhaseGateVisualRoot = pop.RootObject;
                        built.PhaseGateClosedPosition = pop.RootObject.transform.position;
                        // Cortina energética circular em torno de todo o Disco Central (R = 72.5m)
                        var barrierRoot = new GameObject("MetronomePhaseGate_EnergyRing");
                        barrierRoot.transform.SetParent(built.WorldRoot.transform, false);
                        barrierRoot.transform.position = new Vector3(0f, NoZeroWorldData.CentralDiscY + 4.8f, 0f);
                        var barrierMat = BiomeVisualPolishUtility.CreateTranslucentEnergyBarrierMaterial(
                            "MAT_NoZero_PhaseGateLock",
                            new Color(0.46f, 0.24f, 0.92f, 0.24f),
                            new Color(0.44f, 0.68f, 1.00f) * 1.05f);
                        const int segs = 32;
                        float r = NoZeroWorldData.CentralDiscRadius + 0.5f;
                        float segLen = (2f * Mathf.PI * r / segs) * 1.06f;
                        for (int s = 0; s < segs; s++)
                        {
                            float ang = (s / (float)segs) * Mathf.PI * 2f;
                            var p = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                            p.name = $"BarrierSeg_{s:00}";
                            DestroySafe(p.GetComponent<Collider>());
                            p.transform.SetParent(barrierRoot.transform, false);
                            p.transform.localPosition = new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                            p.transform.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f);
                            p.transform.localScale = new Vector3(0.8f, 9.6f, segLen);
                            var bmr = p.GetComponent<MeshRenderer>();
                            bmr.sharedMaterial = barrierMat;
                            bmr.shadowCastingMode = ShadowCastingMode.Off;
                        }
                        built.PhaseGateEnergyBarrier = barrierRoot;
                        break;
                    }

                    case NoZeroInteractKind.TreasureChest:
                    case NoZeroInteractKind.SuperChest:
                    {
                        Vector3 chestPos = pop.RootObject.transform.position;
                        chestPos.y = SampleRingDeckSurfaceY(chestPos.x, chestPos.z, chestPos.y);
                        pop.RootObject.transform.position = chestPos;
                        if (!string.IsNullOrEmpty(spec.InteractRefId))
                            built.ChestRoots[spec.InteractRefId] = pop.RootObject;
                        break;
                    }

                    case NoZeroInteractKind.PastCrystalAltar:
                        built.PastCrystalAltarRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "PastCrystalGlow", new Vector3(0f, 2.6f, 0f), new Color(0.74f, 0.44f, 1.00f), 3.8f, 26f);
                        PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                            pop.RootObject, PlanetDiscover.Core.World.EtherealMistTheme.TemporalAmethyst, 1.18f, 0.96f);
                        break;

                    case NoZeroInteractKind.RheaCompanion:
                        built.RheaNpcRoot = pop.RootObject;
                        break;

                    case NoZeroInteractKind.SolenneDilemma:
                        built.SolenneNpcRoot = pop.RootObject;
                        break;
                }
            }
        }

        private float SampleRingDeckSurfaceY(float x, float z, float fallbackY)
        {
            bool found = false;
            float bestY = fallbackY;
            for (int r = 0; r < _ringDecks.Count; r++)
            {
                var ring = _ringDecks[r];
                float midR = (ring.InnerR + ring.OuterR) * 0.5f;
                float width = ring.OuterR - ring.InnerR;
                float segArc = Mathf.Max(
                    (2f * Mathf.PI * midR / ring.Segments) * 1.14f,
                    (2f * Mathf.PI * ring.OuterR / ring.Segments) * 1.04f);
                float halfArc = segArc * 0.5f;

                for (int i = 0; i < ring.Segments; i++)
                {
                    bool isOdd = (i & 1) == 1;
                    float yOff = isOdd ? OddRingSegmentYOffset : 0f;
                    float wInset = isOdd ? OddRingSegmentWidthInset : 0f;
                    float tInset = isOdd ? OddRingSegmentThicknessInset : 0f;
                    float halfW = (width + wInset) * 0.5f;
                    float ang = (i / (float)ring.Segments) * Mathf.PI * 2f;
                    float cos = Mathf.Cos(ang);
                    float sin = Mathf.Sin(ang);
                    float dx = x - cos * midR;
                    float dz = z - sin * midR;
                    float localX = dx * cos + dz * sin;
                    float localZ = -dx * sin + dz * cos;
                    if (Mathf.Abs(localX) <= halfW && Mathf.Abs(localZ) <= halfArc)
                    {
                        float topSurfY = ring.TopY + yOff + tInset * 0.5f;
                        if (!found || topSurfY > bestY)
                        {
                            bestY = topSurfY;
                            found = true;
                        }
                    }
                }
            }
            return bestY;
        }

        private void CreateRingDeck(Transform parent, string name, float innerR, float outerR, float topY, float thickness, int segments, Material deckMat, Material trimMat)
        {
            _ringDecks.Add(new RingDeckSpec(innerR, outerR, topY, thickness, segments));
            var ringRoot = new GameObject(name);
            ringRoot.transform.SetParent(parent, false);
            float midR = (innerR + outerR) * 0.5f;
            float width = outerR - innerR;
            float segArc = Mathf.Max((2f * Mathf.PI * midR / segments) * 1.14f, (2f * Mathf.PI * outerR / segments) * 1.04f);
            float rimWidthNorm = Mathf.Clamp(2.2f / Mathf.Max(1f, width), 0.008f, 0.024f);

            for (int i = 0; i < segments; i++)
            {
                bool isOdd = (i & 1) == 1;
                float yOff = isOdd ? OddRingSegmentYOffset : 0f;
                float wInset = isOdd ? OddRingSegmentWidthInset : 0f;
                float tInset = isOdd ? OddRingSegmentThicknessInset : 0f;
                float ang = (i / (float)segments) * Mathf.PI * 2f;
                Vector3 pos = new Vector3(Mathf.Cos(ang) * midR, topY - thickness * 0.5f + yOff, Mathf.Sin(ang) * midR);
                Quaternion rot = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f);

                var seg = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                seg.name = $"Seg_{i:00}";
                seg.transform.SetParent(ringRoot.transform, false);
                seg.transform.SetPositionAndRotation(pos, rot);
                seg.transform.localScale = new Vector3(width + wInset, thickness + tInset, segArc);
                var mr = seg.GetComponent<MeshRenderer>();
                mr.sharedMaterial = deckMat;
                mr.receiveShadows = true;

                // Filetes neon nas bordas interna e externa com inset/offset alternado para eliminar Z-fighting
                for (int side = -1; side <= 1; side += 2)
                {
                    var rim = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                    rim.name = $"Rim_{(side < 0 ? "In" : "Out")}_{i:00}";
                    DestroySafe(rim.GetComponent<Collider>());
                    rim.transform.SetParent(seg.transform, false);
                    float rimX = side * (isOdd ? 0.487f : 0.491f);
                    float rimY = isOdd ? 0.556f : 0.540f;
                    rim.transform.localPosition = new Vector3(rimX, rimY, 0f);
                    rim.transform.localScale = new Vector3(rimWidthNorm, isOdd ? 0.112f : 0.120f, 1.0f);
                    var rmr = rim.GetComponent<MeshRenderer>();
                    rmr.sharedMaterial = trimMat;
                    rmr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        private static void CreateEnergyRing(Transform parent, string name, float radius, float y, float width, int segments, Material mat)
        {
            var ringRoot = new GameObject(name);
            ringRoot.transform.SetParent(parent, false);
            ringRoot.transform.position = new Vector3(0f, y, 0f);
            float segLen = (2f * Mathf.PI * radius / segments) * 1.08f;
            for (int i = 0; i < segments; i++)
            {
                bool isOdd = (i & 1) == 1;
                float ang = (i / (float)segments) * Mathf.PI * 2f;
                var seg = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                seg.name = $"Seg_{i:00}";
                DestroySafe(seg.GetComponent<Collider>());
                seg.transform.SetParent(ringRoot.transform, false);
                seg.transform.localPosition = new Vector3(Mathf.Cos(ang) * radius, isOdd ? -0.024f : 0f, Mathf.Sin(ang) * radius);
                seg.transform.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f);
                seg.transform.localScale = new Vector3(width + (isOdd ? -0.06f : 0f), 0.4f, segLen);
                var mr = seg.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private static void CreateCylinderDeck(Transform parent, string name, Vector3 center, float radius, float height, Material deckMat, Material neonRimMat)
        {
            var cyl = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            cyl.name = name;
            cyl.transform.SetParent(parent, false);
            cyl.transform.position = center;
            cyl.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            cyl.GetComponent<MeshRenderer>().sharedMaterial = deckMat;
            cyl.GetComponent<MeshRenderer>().receiveShadows = true;

            var rim = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            rim.name = name + "_NeonRim";
            DestroySafe(rim.GetComponent<Collider>());
            rim.transform.SetParent(parent, false);
            rim.transform.position = center - new Vector3(0f, 0.05f, 0f);
            rim.transform.localScale = new Vector3(radius * 2.03f, height * 0.48f, radius * 2.03f);
            rim.GetComponent<MeshRenderer>().sharedMaterial = neonRimMat;
        }

        private static void CreateRampDeck(Transform parent, string name, Vector3 start, Vector3 end, float width, Material deckMat, Material railMat)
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
                rail.name = $"{name}_FiberRail{(side < 0 ? "L" : "R")}";
                DestroySafe(rail.GetComponent<Collider>());
                rail.transform.SetParent(deck.transform, false);
                rail.transform.localPosition = new Vector3(side * 0.485f, 0.95f, 0f);
                rail.transform.localScale = new Vector3(0.025f, 0.95f, 1.0f);
                rail.GetComponent<MeshRenderer>().sharedMaterial = railMat;
            }
        }

        private static void CreateEnergyBeam(Transform parent, string name, Vector3 pos, Vector3 scale, float yaw, Material mat)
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

        private static Transform CreateGyroRing(Transform parent, string name, Vector3 center, float radius, float width, float thickness, Quaternion tilt, Material mat)
        {
            var ringRoot = new GameObject(name);
            ringRoot.transform.SetParent(parent, false);
            ringRoot.transform.position = center;
            ringRoot.transform.rotation = tilt;

            const int segments = 48;
            float segLen = (2f * Mathf.PI * radius / segments) * 1.08f;
            for (int i = 0; i < segments; i++)
            {
                bool isOdd = (i & 1) == 1;
                float ang = (i / (float)segments) * Mathf.PI * 2f;
                var seg = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                seg.name = $"Seg_{i:00}";
                DestroySafe(seg.GetComponent<Collider>());
                seg.transform.SetParent(ringRoot.transform, false);
                seg.transform.localPosition = new Vector3(Mathf.Cos(ang) * radius, isOdd ? -0.04f : 0f, Mathf.Sin(ang) * radius);
                seg.transform.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f);
                seg.transform.localScale = new Vector3(width + (isOdd ? -0.12f : 0f), thickness + (isOdd ? -0.04f : 0f), segLen);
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
