using System;
using System.Collections.Generic;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.World;
using UnityEngine;
using PlanetDiscover.Presentation.Environment;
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
        public NoZeroAssetLoadReport AssetReport;
        public EndlessHorizonVistaController HorizonVista;
        public ProceduralFoliageCarpetController FoliageCarpet;
        public readonly List<NoZeroInteractableStation> Interactables = new List<NoZeroInteractableStation>();
        public readonly Dictionary<NoZeroInteractKind, Renderer> FrequencyBeacons = new Dictionary<NoZeroInteractKind, Renderer>();
        public readonly Dictionary<string, GameObject> ChestRoots = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, CheckpointMonolithVisual> Checkpoints = new Dictionary<string, CheckpointMonolithVisual>(StringComparer.OrdinalIgnoreCase);
        public GameObject PhaseGateVisualRoot;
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
    }

    /// <summary>
    /// Construtor 3D AAA da <b>4ª Fase — Nó-Zero ("Megaestrutura dos Loops")</b> fiel à arte <c>loading_no_zero.jpg</c>:
    /// megaestrutura cyberpunk-cósmica de obsidiana espelhada, vidro prismático, violeta elétrico e ciano quântico;
    /// anéis giroscópicos concêntricos colossais no céu noturno, fendas temporais luminosas, passarelas de fibra óptica,
    /// cúpula de reflexos da Avenida Oeste, servidores quânticos a Leste e a Arena do Pêndulo Temporal ao Norte.
    /// </summary>
    public sealed class NoZeroWorldBuilder
    {
        private readonly NoZeroAssetSlotLoader _loader = new NoZeroAssetSlotLoader();

        public NoZeroBuiltWorld Build(Transform hostParent)
        {
            var result = new NoZeroBuiltWorld();
            var root = new GameObject("NoZero_World3D_AAA");
            if (hostParent != null) root.transform.SetParent(hostParent, false);
            result.WorldRoot = root;

            ConfigureAtmosphereAndLighting(root.transform);
            result.HorizonVista = EndlessHorizonVistaController.Attach(
                root.transform,
                EndlessHorizonBiome.Phase4_NoZeroChronoHorizon,
                Vector3.zero,
                applySkybox: true,
                addSkyFillLight: true);
            BuildObsidianAbyssSubstructure(root.transform);
            BuildWalkableObsidianDecksAndFiberBridges(root.transform);
            BuildTemporalRiftStreamsAndMirrorCanopy(root.transform, result);
            BuildConcentricGyroRingsAndPatrolShips(root.transform, result);
            BuildTemporalLoopPrismParticles(root.transform);
            result.FoliageCarpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                root.transform,
                GroundCarpetBiome.NoZeroQuantumMoss,
                new Bounds(Vector3.zero, new Vector3(380f, 28f, 380f)),
                (x, z) => NoZeroWorldData.SampleTerrainVisualY(x, z),
                isExcluded: (x, z) =>
                {
                    if (NoZeroWorldData.IsTemporalRiftVoid(x, z) || NoZeroWorldData.IsOpticFiberTrench(x, z)) return true;
                    NoZeroWorldData.SampleWalkableFloorY(x, z, out bool walkable);
                    return walkable;
                },
                maxTotalInstances: 8500);

            // Popula todos os 78 slots 3D reais / plug-and-play
            var slotsHost = new GameObject("NoZero_DropInAssets_3D");
            slotsHost.transform.SetParent(root.transform, false);
            result.AssetReport = _loader.PopulateSlots(slotsHost.transform, NoZeroWorldData.GetWorldAssetSlots(), addColliders: true);

            WireInteractablesAndLandmarks(result);
            return result;
        }

        private void ConfigureAtmosphereAndLighting(Transform root)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.05f, 0.04f, 0.13f, 1f);
            RenderSettings.fogDensity = 0.0022f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.28f, 0.22f, 0.50f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.14f, 0.30f, 0.48f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.07f, 0.05f, 0.15f, 1f);

            // Luz estelar cósmica ciano-prata iluminando o vidro de obsidiana
            var starGo = new GameObject("NoZero_StarlightDirectional");
            starGo.transform.SetParent(root, false);
            starGo.transform.rotation = Quaternion.Euler(38f, -32f, 0f);
            var star = starGo.AddComponent<Light>();
            star.type = LightType.Directional;
            star.color = new Color(0.78f, 0.86f, 1.00f, 1f);
            star.intensity = 1.55f;
            star.shadows = LightShadows.Soft;

            // Contraluz neon violeta-magenta emergindo das fendas temporais
            var neonGo = new GameObject("NoZero_VioletRiftBounceLight");
            neonGo.transform.SetParent(root, false);
            neonGo.transform.rotation = Quaternion.Euler(-24f, 148f, 0f);
            var neon = neonGo.AddComponent<Light>();
            neon.type = LightType.Directional;
            neon.color = new Color(0.76f, 0.32f, 1.00f, 1f);
            neon.intensity = 0.72f;
            neon.shadows = LightShadows.None;

            // Pontos de luz marcando a identidade de cada uma das 4 zonas
            AddPointLight(root, "Light_04a_Plaza11Min", new Vector3(0f, 10f, -138f), new Color(0.42f, 0.76f, 1.00f), 3.2f, 55f);
            AddPointLight(root, "Light_04b_MirrorAvenue", new Vector3(-134f, 14f, 0f), new Color(0.84f, 0.38f, 1.00f), 3.6f, 64f);
            AddPointLight(root, "Light_CentralNexus_CyanCore", new Vector3(0f, 11f, 8f), new Color(0.28f, 0.86f, 1.00f), 3.2f, 52f);
            AddPointLight(root, "Light_CentralNexus_VioletRim", new Vector3(-20f, 9f, -12f), new Color(0.68f, 0.38f, 1.00f), 2.4f, 38f);
            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "NoZero_BiomePostVolume", BiomePostPreset.NoZero);
            BiomeVisualPolishUtility.PlaceDecorativeProps(root, "NoZero_CentralTemporalProps", new[]
            {
                new BiomeVisualPolishUtility.PropPlacement("Models/NoZero/Architecture/obelisk_nozero_chrono_pylon", new Vector3(-18f, 1.0f, 18f), 20f, 7.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/NoZero/Architecture/obelisk_nozero_chrono_pylon", new Vector3(18f, 1.0f, 18f), 160f, 7.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/NoZero/Props/prop_nozero_neon_lantern", new Vector3(-14f, 1.0f, 6f), 0f, 4.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/NoZero/Props/prop_nozero_neon_lantern", new Vector3(14f, 1.0f, 6f), 180f, 4.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/NoZero/Props/prop_nozero_neon_lantern", new Vector3(-14f, 1.0f, -12f), 0f, 4.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/NoZero/Props/prop_nozero_neon_lantern", new Vector3(14f, 1.0f, -12f), 180f, 4.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/NoZero/Props/prop_nozero_floating_shard_obelisk", new Vector3(-24f, 1.0f, -2f), 45f, 6.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/NoZero/Props/prop_nozero_floating_shard_obelisk", new Vector3(24f, 1.0f, -2f), 225f, 6.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/NoZero/Props/prop_nozero_glass_sculpture_a", new Vector3(-18f, 1.0f, -22f), 30f, 4.6f),
                new BiomeVisualPolishUtility.PropPlacement("Models/NoZero/Props/prop_nozero_glass_sculpture_b", new Vector3(18f, 1.0f, -22f), 150f, 4.6f),
                new BiomeVisualPolishUtility.PropPlacement("Models/NoZero/Props/prop_nozero_quantum_node", new Vector3(-15f, 1.0f, 28f), 10f, 3.8f),
                new BiomeVisualPolishUtility.PropPlacement("Models/NoZero/Props/prop_nozero_quantum_node", new Vector3(15f, 1.0f, 28f), 170f, 3.8f),
            }, "NoZero");
            AddPointLight(root, "Light_04c_ServerBastion", new Vector3(134f, 14f, 4f), new Color(0.18f, 0.94f, 1.00f), 3.4f, 64f);
            AddPointLight(root, "Light_04d_PendulumArena", new Vector3(0f, 20f, 150f), new Color(0.74f, 0.44f, 1.00f), 4.4f, 78f);
        }

        private void BuildObsidianAbyssSubstructure(Transform root)
        {
            const int res = 96;
            const float size = NoZeroWorldData.HalfExtentMeters * 2.2f; // 440m
            const float half = size * 0.5f;
            float step = size / res;

            var verts = new Vector3[(res + 1) * (res + 1)];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];
            var tris = new int[res * res * 6];

            for (int iz = 0; iz <= res; iz++)
            {
                float wz = -half + iz * step;
                for (int ix = 0; ix <= res; ix++)
                {
                    float wx = -half + ix * step;
                    int idx = iz * (res + 1) + ix;
                    float y = NoZeroWorldData.SampleTerrainVisualY(wx, wz);
                    verts[idx] = new Vector3(wx, y, wz);
                    uvs[idx] = new Vector2(ix * 0.45f, iz * 0.45f);
                    cols[idx] = NoZeroWorldData.IsTemporalRiftVoid(wx, wz)
                        ? new Color(0.45f, 0.14f, 0.85f, 1f)
                        : new Color(0.08f, 0.08f, 0.16f, 1f);
                }
            }

            int ti = 0;
            for (int iz = 0; iz < res; iz++)
            {
                for (int ix = 0; ix < res; ix++)
                {
                    int a = iz * (res + 1) + ix;
                    int b = a + 1;
                    int c = a + (res + 1);
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            var mesh = new Mesh { name = "NoZero_ObsidianAbyssMesh" };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("NoZero_ObsidianAbyssTerrain");
            go.transform.SetParent(root, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var terrainMat = _loader.GetOrCreateCyberMaterial(
                "ObsidianBedrock",
                new Color(0.11f, 0.10f, 0.22f, 1f),
                0.55f, 0.62f,
                new Color(0.16f, 0.08f, 0.34f) * 0.4f,
                "Textures/PBR/ground_pbr_03_crystal_vein_bedrock");
            if (terrainMat.HasProperty("_BaseMap"))
                terrainMat.SetTextureScale("_BaseMap", new Vector2(24f, 24f));
            mr.sharedMaterial = terrainMat;
            mr.receiveShadows = true;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void BuildWalkableObsidianDecksAndFiberBridges(Transform root)
        {
            var decksHost = new GameObject("NoZero_ObsidianDecksAndFiberBridges");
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

            // 04a Praça dos 11 Minutos (Y = 0.0m)
            CreateDeckPlate(decksHost.transform, "Deck_04a_Plaza11Min", new Vector3(0f, -0.5f, -132.5f), new Vector3(96f, 1.0f, 105f), obsidianDeckMat, violetTrimMat);

            // 3 Passarelas de Fibra Óptica sobre a Fenda Temporal Sul (Y = 0.0 -> 1.0m)
            CreateRampDeck(decksHost.transform, "Bridge_SouthRift_Center", new Vector3(0f, 0f, -82f), new Vector3(0f, 1.0f, -50f), 32f, obsidianDeckMat, cyanRailMat);
            CreateRampDeck(decksHost.transform, "Bridge_SouthRift_West", new Vector3(-35f, 0f, -82f), new Vector3(-35f, 1.0f, -50f), 14f, obsidianDeckMat, violetTrimMat);
            CreateRampDeck(decksHost.transform, "Bridge_SouthRift_East", new Vector3(35f, 0f, -82f), new Vector3(35f, 1.0f, -50f), 14f, obsidianDeckMat, violetTrimMat);

            // Anel Nexus Central dos Loops (Y = 1.0m)
            CreateDeckPlate(decksHost.transform, "Deck_CentralNexusLoop", new Vector3(0f, 0.5f, -2f), new Vector3(104f, 1.0f, 100f), obsidianDeckMat, cyanRailMat);

            // 04b Passarela Oeste + Avenida dos Reflexos + Rotunda Espelhada (Y = 1.6m)
            CreateRampDeck(decksHost.transform, "Bridge_04b_MirrorWalkway", new Vector3(-48f, 1.0f, 0f), new Vector3(-98f, 1.6f, 0f), 44f, obsidianDeckMat, violetTrimMat);
            CreateDeckPlate(decksHost.transform, "Deck_04b_MirrorAvenue", new Vector3(-135.5f, 1.1f, 0f), new Vector3(79f, 1.0f, 116f), obsidianDeckMat, violetTrimMat);
            CreateCylinderDeck(decksHost.transform, "Deck_04b_ReflectionRotunda", new Vector3(-134f, 1.05f, 0f), 44f, 1.1f, obsidianDeckMat, violetTrimMat);

            // 04c Passarela Quântica Leste + Retorno NE + Bastilha dos Servidores (Y = 2.4m)
            CreateRampDeck(decksHost.transform, "Bridge_04c_ServerConduit", new Vector3(48f, 1.0f, 0f), new Vector3(98f, 2.4f, 0f), 48f, obsidianDeckMat, cyanRailMat);
            CreateRampDeck(decksHost.transform, "Bridge_04c_NorthFiberLoop", new Vector3(48f, 1.0f, 39f), new Vector3(98f, 2.4f, 39f), 14f, obsidianDeckMat, cyanRailMat);
            CreateDeckPlate(decksHost.transform, "Deck_04c_ServerBastion", new Vector3(134.5f, 1.9f, 2f), new Vector3(81f, 1.0f, 120f), obsidianDeckMat, cyanRailMat);

            // 04d Viaduto do Cronômetro + Antecâmara + Rampa do Pêndulo + Arena do Pêndulo Temporal (Y = 3.2 -> 4.2m)
            CreateRampDeck(decksHost.transform, "Bridge_04d_ChronosViaduct", new Vector3(0f, 1.0f, 46f), new Vector3(0f, 3.2f, 78f), 36f, obsidianDeckMat, violetTrimMat);
            CreateDeckPlate(decksHost.transform, "Deck_04d_MetronomeAntechamber", new Vector3(0f, 2.7f, 89f), new Vector3(100f, 1.0f, 38f), obsidianDeckMat, violetTrimMat);
            CreateRampDeck(decksHost.transform, "Bridge_04d_PendulumRamp", new Vector3(0f, 3.2f, 106f), new Vector3(0f, 4.2f, 118f), 40f, obsidianDeckMat, cyanRailMat);
            CreateCylinderDeck(decksHost.transform, "Deck_04d_TemporalPendulumArena",
                new Vector3(NoZeroWorldData.ArenaCenterX, 3.6f, NoZeroWorldData.ArenaCenterZ),
                NoZeroWorldData.ArenaRadius, 1.2f, obsidianDeckMat, violetTrimMat);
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

            // Rios de energia temporal nas Fendas Sul, Norte e ao redor da Arena do Pêndulo
            CreateEnergyPlane(riftHost.transform, "TemporalRift_01_South", new Vector3(0f, -6.2f, -66f), new Vector3(360f, 0.35f, 34f), violetStreamMat);
            CreateEnergyPlane(riftHost.transform, "TemporalRift_02_North", new Vector3(0f, -6.0f, 59f), new Vector3(320f, 0.35f, 28f), cyanStreamMat);
            CreateEnergyPlane(riftHost.transform, "TemporalRift_03_PendulumVoid", new Vector3(0f, -5.8f, 152f), new Vector3(240f, 0.35f, 136f), violetStreamMat);

            // Canais de Fibra Óptica Luminosa flanqueando 04b (Oeste) e 04c (Leste)
            CreateEnergyPlane(riftHost.transform, "FiberChannel_WestS", new Vector3(-115f, -3.2f, -68f), new Vector3(122f, 0.3f, 16f), violetStreamMat);
            CreateEnergyPlane(riftHost.transform, "FiberChannel_WestN", new Vector3(-115f, -3.2f, 68f), new Vector3(122f, 0.3f, 16f), cyanStreamMat);
            CreateEnergyPlane(riftHost.transform, "FiberChannel_EastS", new Vector3(115f, -3.2f, -68f), new Vector3(122f, 0.3f, 16f), cyanStreamMat);
            CreateEnergyPlane(riftHost.transform, "FiberChannel_EastN", new Vector3(115f, -3.2f, 72f), new Vector3(122f, 0.3f, 16f), violetStreamMat);

            // Feixes horizontais de fibra óptica cruzando a megaestrutura (fiel à loading_no_zero.jpg!)
            CreateEnergyBeam(riftHost.transform, "OpticRibbon_WestToCenter", new Vector3(-92f, 18f, 0f), new Vector3(180f, 0.65f, 0.65f), 0f, violetStreamMat);
            CreateEnergyBeam(riftHost.transform, "OpticRibbon_EastToCenter", new Vector3(92f, 20f, 4f), new Vector3(180f, 0.65f, 0.65f), 0f, cyanStreamMat);
            CreateEnergyBeam(riftHost.transform, "OpticRibbon_SouthToNorth", new Vector3(0f, 24f, 10f), new Vector3(0.75f, 0.75f, 340f), 0f, violetStreamMat);

            // Cúpula prismática translúcida coroando a Rotunda da Avenida dos Reflexos (Solenne)
            var domeGo = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
            domeGo.name = "Vfx_MirrorAvenuePrismCanopy";
            DestroySafe(domeGo.GetComponent<Collider>());
            domeGo.transform.SetParent(riftHost.transform, false);
            domeGo.transform.position = new Vector3(-134f, 1.6f, 0f);
            domeGo.transform.localScale = new Vector3(84f, 48f, 84f);
            var mr = domeGo.GetComponent<MeshRenderer>();
            var sh = Resources.Load<Shader>("Shaders/Environment/PD_PlanetAtmosphere")
                  ?? Shader.Find("Universal Render Pipeline/Unlit");
            var smat = new Material(sh) { name = "MAT_NoZero_MirrorCanopy" };
            if (smat.HasProperty("_AtmosphereColor")) smat.SetColor("_AtmosphereColor", new Color(0.74f, 0.36f, 1.00f, 0.42f));
            if (smat.HasProperty("_FresnelPower")) smat.SetFloat("_FresnelPower", 2.9f);
            if (smat.HasProperty("_Intensity")) smat.SetFloat("_Intensity", 0.82f);
            if (smat.HasProperty("_BaseColor")) smat.SetColor("_BaseColor", new Color(0.68f, 0.30f, 1.00f, 0.14f));
            smat.renderQueue = (int)RenderQueue.Transparent + 4;
            mr.sharedMaterial = smat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void BuildConcentricGyroRingsAndPatrolShips(Transform root, NoZeroBuiltWorld built)
        {
            // Anéis Giroscópicos Concêntricos Colossais em violeta-elétrico & obsidiana (assinatura de loading_no_zero.jpg!)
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

            // 3 Anéis Horizontais Concêntricos acima da megaestrutura + 1 Grande Anel Vertical Metrônomo ao Norte
            var ringA = CreateGyroRing(skyHost.transform, "GyroRing_Inner", new Vector3(0f, 128f, 40f), 148f, 10f, 6f, Quaternion.Euler(14f, 0f, -11f), cyanRingMat);
            var ringB = CreateGyroRing(skyHost.transform, "GyroRing_Middle", new Vector3(0f, 146f, 52f), 205f, 13f, 8f, Quaternion.Euler(-16f, 18f, 13f), obsidianRingMat);
            var ringC = CreateGyroRing(skyHost.transform, "GyroRing_Outer", new Vector3(0f, 168f, 68f), 268f, 16f, 9f, Quaternion.Euler(11f, -14f, -8f), obsidianRingMat);
            var ringVertical = CreateGyroRing(skyHost.transform, "GyroRing_MetronomeVertical", new Vector3(0f, 118f, 185f), 112f, 11f, 7f, Quaternion.Euler(86f, 0f, 0f), obsidianRingMat);
            built.ConcentricGyroRings.Add(ringA);
            built.ConcentricGyroRings.Add(ringB);
            built.ConcentricGyroRings.Add(ringC);
            built.ConcentricGyroRings.Add(ringVertical);

            // Fragmentos prismáticos flutuantes suspensos ao redor dos anéis (efeito gravidade zero)
            var shardMat = _loader.GetOrCreateCyberMaterial(
                "FloatingGlassShard",
                new Color(0.55f, 0.82f, 1.00f, 1f),
                0.35f, 0.95f,
                new Color(0.32f, 0.74f, 1.00f) * 0.85f,
                "Textures/PBR/mat_crystal_energy");
            for (int i = 0; i < 16; i++)
            {
                float ang = (i / 16f) * Mathf.PI * 2f;
                float rad = 110f + (i % 4) * 28f;
                float h = 24f + (i % 5) * 14f;
                var shard = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                shard.name = $"FloatingGlassShard_{i + 1:00}";
                DestroySafe(shard.GetComponent<Collider>());
                shard.transform.SetParent(skyHost.transform, false);
                Vector3 basePos = new Vector3(Mathf.Cos(ang) * rad, h, 10f + Mathf.Sin(ang) * rad);
                shard.transform.position = basePos;
                shard.transform.rotation = Quaternion.Euler(18f * (i % 3), ang * Mathf.Rad2Deg, 22f * ((i + 1) % 3));
                shard.transform.localScale = new Vector3(2.4f + (i % 3), 12f + (i % 4) * 4.5f, 1.8f + (i % 2));
                var mr = shard.GetComponent<MeshRenderer>();
                mr.sharedMaterial = shardMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                built.FloatingCrystalShards.Add((shard.transform, basePos, i * 0.65f, 2.2f + (i % 3) * 0.9f));
            }

            // Fragatas & patrulheiros cruzando os anéis giroscópicos no céu noturno
            var shipPrefab = Resources.Load<GameObject>("Models/AureaNexo/Ships/ship_imperial_merchant_frigate")
                          ?? Resources.Load<GameObject>("Models/AureaNexo/Ships/ship_imperial_cargo_freighter");
            if (shipPrefab != null)
            {
                for (int i = 0; i < 6; i++)
                {
                    var ship = UnityEngine.Object.Instantiate(shipPrefab, skyHost.transform);
                    ship.name = $"NoZero_SkyPatrol_{i + 1:00}";
                    foreach (var c in ship.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                    ship.transform.localScale = Vector3.one * (i % 2 == 0 ? 1.5f : 1.05f);
                    float ang = (i / 6f) * Mathf.PI * 2f;
                    float rad = 108f + (i % 3) * 34f;
                    float h = 52f + (i % 3) * 16f;
                    float spd = (i % 2 == 0 ? 1f : -1f) * (0.09f + (i % 3) * 0.025f);
                    ship.transform.position = new Vector3(Mathf.Cos(ang) * rad, h, 20f + Mathf.Sin(ang) * rad);
                    built.SkyPatrolShips.Add((ship.transform, ang, rad, h, spd));
                }
            }
        }

        private static void BuildTemporalLoopPrismParticles(Transform root)
        {
            var go = new GameObject("Vfx_NoZero_TemporalLoopPrisms");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0f, 3f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 9.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.44f);
            main.maxParticles = 340;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.24f, 0.94f, 1.00f, 0.92f),
                new Color(0.82f, 0.34f, 1.00f, 0.88f));
            var emission = ps.emission;
            emission.rateOverTime = 44f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(360f, 26f, 360f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(1.0f, 2.4f);

            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (ren != null)
            {
                var m = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_NoZero_TemporalPrisms", new Color(0.56f, 0.82f, 1.0f, 0.88f), additive: true);
                if (m != null) ren.sharedMaterial = m;
            }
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
                        // Cortina de Fase violeta bloqueando a passagem até abrir a Barreira do Metrônomo
                        var barrier = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                        barrier.name = "MetronomePhaseGate_EnergyCurtain";
                        barrier.transform.SetParent(pop.RootObject.transform, false);
                        barrier.transform.localPosition = new Vector3(0f, 4.6f, 0f);
                        barrier.transform.localScale = new Vector3(32f, 9.2f, 1.1f);
                        var bmr = barrier.GetComponent<MeshRenderer>();
                        bmr.sharedMaterial = BiomeVisualPolishUtility.CreateTranslucentEnergyBarrierMaterial(
                            "MAT_NoZero_PhaseGateLock",
                            new Color(0.46f, 0.24f, 0.92f, 0.24f),
                            new Color(0.44f, 0.68f, 1.00f) * 1.05f);
                        built.PhaseGateEnergyBarrier = barrier;
                        break;
                    }

                    case NoZeroInteractKind.TreasureChest:
                    case NoZeroInteractKind.SuperChest:
                        if (!string.IsNullOrEmpty(spec.InteractRefId))
                            built.ChestRoots[spec.InteractRefId] = pop.RootObject;
                        break;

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

        private static void CreateDeckPlate(Transform parent, string name, Vector3 center, Vector3 size, Material deckMat, Material neonTrimMat)
        {
            var plate = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            plate.name = name;
            plate.transform.SetParent(parent, false);
            plate.transform.position = center;
            plate.transform.localScale = size;
            plate.GetComponent<MeshRenderer>().sharedMaterial = deckMat;
            plate.GetComponent<MeshRenderer>().receiveShadows = true;

            var trim = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            trim.name = name + "_NeonTrim";
            DestroySafe(trim.GetComponent<Collider>());
            trim.transform.SetParent(parent, false);
            trim.transform.position = center + new Vector3(0f, size.y * 0.5f + 0.04f, size.z * 0.5f - 0.35f);
            trim.transform.localScale = new Vector3(size.x, 0.08f, 0.65f);
            trim.GetComponent<MeshRenderer>().sharedMaterial = neonTrimMat;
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
            deck.transform.localScale = new Vector3(width, 1.0f, len + 1.5f);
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

        private static void CreateEnergyPlane(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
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
