using System;
using System.Collections.Generic;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.World;
using UnityEngine;
using PlanetDiscover.Presentation.Environment;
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
        public FerrumIXAssetLoadReport AssetReport;
        public EndlessHorizonVistaController HorizonVista;
        public ProceduralFoliageCarpetController FoliageCarpet;
        public readonly List<FerrumIXInteractableStation> Interactables = new List<FerrumIXInteractableStation>();
        public readonly Dictionary<FerrumIXInteractKind, Renderer> ManometerBeacons = new Dictionary<FerrumIXInteractKind, Renderer>();
        public readonly Dictionary<string, GameObject> ChestRoots = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, CheckpointMonolithVisual> Checkpoints = new Dictionary<string, CheckpointMonolithVisual>(StringComparer.OrdinalIgnoreCase);
        public GameObject BlastGateVisualRoot;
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
    /// Construtor 3D AAA da <b>3ª Fase — Ferrum-IX ("Fornalha Industrial")</b> fiel à arte <c>loading_ferrum_ix.jpg</c>:
    /// cânion vulcânico de escória, plataformas de aço rebitado, 3 pontes sobre rios de ferro líquido,
    /// cascatas de lava saindo das torres de fundição, trincheiras ácidas na Cúpula Sul, anéis orbitais colossais no céu
    /// cobre-âmbar, tráfego de cargueiros e todos os slots 3D plug-and-play de <see cref="FerrumIXWorldData"/>.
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

            ConfigureAtmosphereAndLighting(root.transform);
            result.HorizonVista = EndlessHorizonVistaController.Attach(
                root.transform,
                EndlessHorizonBiome.Phase3_FerrumIXVolcanicHorizon,
                Vector3.zero,
                applySkybox: true,
                addSkyFillLight: true);
            BuildVolcanicCanyonTerrain(root.transform);
            BuildWalkableSteelDecksAndBridges(root.transform);
            BuildMoltenIronRiversAndWaterfalls(root.transform, result);
            BuildAcidTrenchesAndSouthDomeShield(root.transform);
            BuildColossalOrbitalSkyRingsAndFreighters(root.transform, result);
            BuildVolcanicEmbersAndAshParticles(root.transform);
            BuildVolcanicFoliageAndTimberAprons(root.transform, result);

            // Popula todos os slots 3D reais / plug-and-play
            var slotsHost = new GameObject("FerrumIX_DropInAssets_3D");
            slotsHost.transform.SetParent(root.transform, false);
            result.AssetReport = _loader.PopulateSlots(slotsHost.transform, FerrumIXWorldData.GetWorldAssetSlots(), addColliders: true);

            WireInteractablesAndLandmarks(result);
            return result;
        }

        private static void BuildVolcanicFoliageAndTimberAprons(Transform root, FerrumIXBuiltWorld result)
        {
            float SampleY(float x, float z) => FerrumIXWorldData.SampleTerrainVisualY(x, z);

            // Passarelas reforçadas de madeira chamuscada com transição suave cinza-madeira (Santuário Cúpula Sul + Cais da Plataforma 03a)
            var timberRoot = new GameObject("FerrumIX_TimberWalkways_AAA");
            timberRoot.transform.SetParent(root, false);

            WeatheredTimberWalkwayBuilder.BuildBoardwalk(
                timberRoot.transform,
                "FX_Boardwalk_SouthDomeSanctuary",
                new Vector3(-132f, 4.5f, -38f),
                new Vector3(-132f, 4.5f, -26f),
                widthMeters: 3.6f,
                GroundCarpetBiome.FerrumIXAshAndDome,
                (x, z) => 4.5f,
                addLowRailings: true,
                addEndAprons: true,
                addSideAprons: true,
                addWalkableCollider: false,
                deckElevationAboveGround: 0.04f);

            WeatheredTimberWalkwayBuilder.BuildBoardwalk(
                timberRoot.transform,
                "FX_Boardwalk_SpawnCargoApproach",
                new Vector3(-34f, 0f, -133f),
                new Vector3(-22f, 0f, -133f),
                widthMeters: 3.4f,
                GroundCarpetBiome.FerrumIXAshAndDome,
                (x, z) => 0f,
                addLowRailings: true,
                addEndAprons: true,
                addSideAprons: true,
                addWalkableCollider: false,
                deckElevationAboveGround: 0.04f);

            // Tapete GPU-instanciado: escoriais, pedregulhos vulcânicos e grama/samambaias resistentes no oásis da Cúpula Sul
            result.FoliageCarpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                root,
                GroundCarpetBiome.FerrumIXAshAndDome,
                new Bounds(Vector3.zero, new Vector3(380f, 28f, 380f)),
                SampleY,
                isExcluded: (x, z) =>
                {
                    if (FerrumIXWorldData.IsMoltenLavaChannel(x, z) || FerrumIXWorldData.IsAcidTrench(x, z)) return true;
                    FerrumIXWorldData.SampleWalkableFloorY(x, z, out bool walkable);
                    // Fora dos decks de aço rebitado (deixa rochas/grama nas encostas vulcânicas & bordas orgânicas)
                    return walkable;
                },
                localDensityBoost: (x, z) =>
                {
                    float dDome = Vector2.Distance(new Vector2(x, z), new Vector2(-132f, 4f));
                    return dDome < 76f ? 1.55f : 0.95f;
                },
                maxTotalInstances: 10500);
        }

        private void ConfigureAtmosphereAndLighting(Transform root)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.26f, 0.14f, 0.08f, 1f);
            RenderSettings.fogDensity = 0.0026f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.29f, 0.18f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.28f, 0.12f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.12f, 0.05f, 1f);

            // Luz direcional solar filtrada pela atmosfera industrial cobre-âmbar
            var sunGo = new GameObject("FerrumIX_SunLight");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = Quaternion.Euler(36f, -38f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.00f, 0.72f, 0.44f, 1f);
            sun.intensity = 1.65f;
            sun.shadows = LightShadows.Soft;

            // Luz de preenchimento vindo da lava dos cânions (underlighting quente laranja-fornalha)
            var bounceGo = new GameObject("FerrumIX_MoltenBounceLight");
            bounceGo.transform.SetParent(root, false);
            bounceGo.transform.rotation = Quaternion.Euler(-22f, 145f, 0f);
            var bounce = bounceGo.AddComponent<Light>();
            bounce.type = LightType.Directional;
            bounce.color = new Color(1.00f, 0.44f, 0.14f, 1f);
            bounce.intensity = 0.65f;
            bounce.shadows = LightShadows.None;

            // Pontos de luz de destaque nas 4 zonas
            AddPointLight(root, "Light_PlatformSpawn", new Vector3(0f, 8f, -152f), new Color(1.00f, 0.68f, 0.34f), 2.8f, 45f);
            AddPointLight(root, "Light_SouthDomeCivic", new Vector3(-132f, 16f, 4f), new Color(0.36f, 0.88f, 1.00f), 3.4f, 58f);
            AddPointLight(root, "Light_PressureGrid", new Vector3(132f, 15f, 4f), new Color(1.00f, 0.56f, 0.22f), 3.2f, 62f);
            AddPointLight(root, "Light_FurnaceArena", new Vector3(0f, 22f, 146f), new Color(1.00f, 0.48f, 0.14f), 4.2f, 75f);
            AddPointLight(root, "Light_CentralCrossroads_WarmForge", new Vector3(0f, 12f, 8f), new Color(1.00f, 0.64f, 0.28f), 3.0f, 52f);
            AddPointLight(root, "Light_CentralCrossroads_CoolSteel", new Vector3(-22f, 10f, -14f), new Color(0.44f, 0.72f, 0.92f), 2.2f, 40f);
            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "FerrumIX_BiomePostVolume", BiomePostPreset.FerrumIX);
            BiomeVisualPolishUtility.PlaceDecorativeProps(root, "FerrumIX_CentralIndustrialProps", new[]
            {
                new BiomeVisualPolishUtility.PropPlacement("Models/FerrumIX/Props/prop_ferrum_slag_cliff", new Vector3(-28f, 3.0f, 20f), 25f, 8.5f),
                new BiomeVisualPolishUtility.PropPlacement("Models/FerrumIX/Props/prop_ferrum_slag_cliff", new Vector3(28f, 3.0f, 18f), 160f, 9.0f),
                new BiomeVisualPolishUtility.PropPlacement("Models/FerrumIX/Machinery/mach_ferrum_slag_crucible", new Vector3(-16f, 3.0f, 10f), 40f, 4.6f),
                new BiomeVisualPolishUtility.PropPlacement("Models/FerrumIX/Machinery/mach_ferrum_slag_crucible", new Vector3(17f, 3.0f, 12f), 210f, 4.6f),
                new BiomeVisualPolishUtility.PropPlacement("Models/FerrumIX/Props/prop_ferrum_sulfur_tank", new Vector3(-18f, 3.0f, -10f), 15f, 4.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/FerrumIX/Props/prop_ferrum_sulfur_tank", new Vector3(18f, 3.0f, -12f), 195f, 4.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/FerrumIX/Props/prop_ferrum_ballistic_crate", new Vector3(-14f, 3.0f, 2f), 12f, 2.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/FerrumIX/Props/prop_ferrum_ballistic_crate", new Vector3(14f, 3.0f, -2f), 102f, 2.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/FerrumIX/Machinery/mach_ferrum_welding_arm", new Vector3(-15f, 3.0f, 26f), 70f, 5.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/FerrumIX/Machinery/mach_ferrum_welding_arm", new Vector3(15f, 3.0f, 26f), 250f, 5.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/FerrumIX/Architecture/arch_ferrum_acid_pipe_wall", new Vector3(-26f, 3.0f, -20f), 90f, 6.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/FerrumIX/Architecture/arch_ferrum_acid_pipe_wall", new Vector3(26f, 3.0f, -20f), -90f, 6.2f),
            }, "FerrumIX");
        }

        private void BuildVolcanicCanyonTerrain(Transform root)
        {
            const int res = 96;
            const float size = FerrumIXWorldData.HalfExtentMeters * 2.2f; // 440m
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
                    float y = FerrumIXWorldData.SampleTerrainVisualY(wx, wz);
                    verts[idx] = new Vector3(wx, y, wz);
                    uvs[idx] = new Vector2(ix * 0.45f, iz * 0.45f);
                    cols[idx] = FerrumIXWorldData.IsMoltenLavaChannel(wx, wz)
                        ? new Color(0.95f, 0.36f, 0.08f, 1f)
                        : new Color(0.18f, 0.14f, 0.13f, 1f);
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

            var mesh = new Mesh { name = "FerrumIX_VolcanicCanyonMesh" };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("FerrumIX_VolcanicTerrain");
            go.transform.SetParent(root, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var terrainMat = _loader.GetOrCreateIndustrialMaterial(
                "VolcanicAsh",
                new Color(0.28f, 0.22f, 0.19f, 1f),
                0.25f, 0.18f, null,
                "Textures/Environment/ZoneA/Terrain/terrain_dark_volcanic_ash");
            if (terrainMat.HasProperty("_BaseMap"))
                terrainMat.SetTextureScale("_BaseMap", new Vector2(22f, 22f));
            mr.sharedMaterial = terrainMat;
            mr.receiveShadows = true;
            mr.shadowCastingMode = ShadowCastingMode.Off;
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

            // 03a Plataforma Oxidada
            CreateDeckPlate(decksHost.transform, "Deck_03a_Platform", new Vector3(0f, -0.5f, -133f), new Vector3(92f, 1.0f, 90f), deckMat, hazardMat);
            // 3 Pontes Rebitadas sobre o Rio de Lava #1
            CreateRampDeck(decksHost.transform, "Bridge_River1_Center", new Vector3(0f, 0f, -90f), new Vector3(0f, 3.0f, -54f), 28f, deckMat, girderMat);
            CreateRampDeck(decksHost.transform, "Bridge_River1_West", new Vector3(-34f, 0f, -90f), new Vector3(-34f, 3.0f, -54f), 12f, deckMat, girderMat);
            CreateRampDeck(decksHost.transform, "Bridge_River1_East", new Vector3(34f, 0f, -90f), new Vector3(34f, 3.0f, -54f), 12f, deckMat, girderMat);

            // Encruzilhada Industrial Central
            CreateDeckPlate(decksHost.transform, "Deck_CentralCrossroads", new Vector3(0f, 2.5f, -3f), new Vector3(104f, 1.0f, 102f), deckMat, hazardMat);

            // 03b Passarela Oeste + Plataforma Circular Cúpula Sul
            CreateRampDeck(decksHost.transform, "Bridge_03b_WestCauseway", new Vector3(-50f, 3.0f, 2f), new Vector3(-102f, 4.5f, 2f), 40f, deckMat, girderMat);
            CreateCylinderDeck(decksHost.transform, "Deck_03b_SouthDomePlaza", new Vector3(-132f, 3.9f, 4f), 42f, 1.2f, deckMat, hazardMat);

            // 03c Acesso Leste + Plataforma Malha de Pressão + Passarela Elevada + Atalho NE
            CreateRampDeck(decksHost.transform, "Bridge_03c_EastCauseway", new Vector3(50f, 3.0f, 2f), new Vector3(94f, 5.0f, 2f), 48f, deckMat, girderMat);
            CreateDeckPlate(decksHost.transform, "Deck_03c_PressureGrid", new Vector3(130f, 4.5f, 4f), new Vector3(76f, 1.0f, 116f), deckMat, hazardMat);
            CreateRampDeck(decksHost.transform, "Bridge_03c_GammaUpper", new Vector3(144f, 5.0f, 22f), new Vector3(144f, 6.5f, 38f), 40f, deckMat, girderMat);
            CreateDeckPlate(decksHost.transform, "Deck_03c_GammaPad", new Vector3(144f, 6.0f, 48f), new Vector3(40f, 1.0f, 20f), deckMat, hazardMat);
            CreateRampDeck(decksHost.transform, "Bridge_03c_NorthBypass", new Vector3(124f, 5.0f, 53f), new Vector3(44f, 6.5f, 53f), 14f, deckMat, girderMat);

            // 03d Grande Viaduto da Cascata de Lava + Antecâmara + Rampa + Arena Circular da Caldeira de Kargos!
            CreateRampDeck(decksHost.transform, "Bridge_03d_GrandWaterfallViaduct", new Vector3(0f, 3.0f, 46f), new Vector3(0f, 6.5f, 80f), 32f, deckMat, girderMat);
            CreateDeckPlate(decksHost.transform, "Deck_03d_RefineryAntechamber", new Vector3(0f, 6.0f, 90f), new Vector3(96f, 1.0f, 32f), deckMat, hazardMat);
            CreateRampDeck(decksHost.transform, "Bridge_03d_FurnaceRamp", new Vector3(0f, 6.5f, 104f), new Vector3(0f, 8.5f, 116f), 36f, deckMat, girderMat);
            CreateCylinderDeck(decksHost.transform, "Deck_03d_KargosFurnaceArena", new Vector3(FerrumIXWorldData.ArenaCenterX, 7.9f, FerrumIXWorldData.ArenaCenterZ), FerrumIXWorldData.ArenaRadius, 1.2f, deckMat, hazardMat);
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

            // Rio de Ferro Líquido #1 (Sob as pontes da Plataforma Oxidada)
            CreateLavaPlane(lavaHost.transform, "LavaRiver_01_South", new Vector3(0f, -4.6f, -72f), new Vector3(360f, 0.4f, 40f), lavaMat);
            // Grande Garganta da Cascata de Lava (Sob o Viaduto da Refinaria)
            CreateLavaPlane(lavaHost.transform, "LavaRiver_02_GrandWaterfallGorge", new Vector3(0f, -4.4f, 61f), new Vector3(320f, 0.4f, 34f), lavaMat);
            // Mar de Magma ao redor da Caldeira de Kargos
            CreateLavaPlane(lavaHost.transform, "LavaBasin_03_FurnaceCore", new Vector3(0f, -4.2f, 152f), new Vector3(240f, 0.4f, 130f), lavaMat);

            // 4 Cascatas Monumentais de Ferro Líquido despejando das Torres de Fundição (assinatura visual de loading_ferrum_ix.jpg!)
            CreateLavaWaterfall(lavaHost.transform, "LavaWaterfall_TowerSW", new Vector3(-60f, 16f, -78f), new Vector3(9f, 44f, 3.2f), 25f, lavaMat);
            CreateLavaWaterfall(lavaHost.transform, "LavaWaterfall_TowerSE", new Vector3(62f, 18f, -74f), new Vector3(9f, 48f, 3.2f), -20f, lavaMat);
            CreateLavaWaterfall(lavaHost.transform, "LavaWaterfall_TowerNW", new Vector3(-62f, 22f, 62f), new Vector3(12f, 54f, 3.6f), 15f, lavaMat);
            CreateLavaWaterfall(lavaHost.transform, "LavaWaterfall_TowerNE", new Vector3(64f, 22f, 70f), new Vector3(12f, 54f, 3.6f), -35f, lavaMat);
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

            CreateLavaPlane(acidHost.transform, "AcidTrench_North", new Vector3(-115f, -1.8f, 35f), new Vector3(125f, 0.35f, 22f), acidMat);
            CreateLavaPlane(acidHost.transform, "AcidTrench_South", new Vector3(-115f, -1.8f, -32f), new Vector3(125f, 0.35f, 22f), acidMat);

            // Cúpula Holográfica Translúcida protegendo a Cúpula Sul (Dra. Neda & 400 Operários)
            var shieldGo = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
            shieldGo.name = "Vfx_SouthCivicDomeEnergyShield";
            DestroySafe(shieldGo.GetComponent<Collider>());
            shieldGo.transform.SetParent(acidHost.transform, false);
            shieldGo.transform.position = new Vector3(-132f, 4.5f, 4f);
            shieldGo.transform.localScale = new Vector3(82f, 52f, 82f);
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
            // Anéis Industriais Orbitais Colossais no céu cobre-âmbar (1:1 com loading_ferrum_ix.jpg!)
            var skyHost = new GameObject("FerrumIX_ColossalOrbitalSkyRings");
            skyHost.transform.SetParent(root, false);

            var ringMat = _loader.GetOrCreateIndustrialMaterial(
                "OrbitalRingSteel",
                new Color(0.30f, 0.25f, 0.22f, 1f),
                0.85f, 0.42f,
                new Color(0.45f, 0.26f, 0.10f) * 0.45f,
                "Textures/PBR/mat_gunmetal_steel");

            var ringA = CreateOrbitalRing(skyHost.transform, "OrbitalRing_Inner", new Vector3(0f, 148f, 65f), 195f, 12f, 8f, Quaternion.Euler(14f, 0f, -12f), ringMat);
            var ringB = CreateOrbitalRing(skyHost.transform, "OrbitalRing_Middle", new Vector3(0f, 172f, 90f), 255f, 15f, 10f, Quaternion.Euler(18f, 12f, -15f), ringMat);
            var ringC = CreateOrbitalRing(skyHost.transform, "OrbitalRing_Outer", new Vector3(-28f, 196f, 115f), 320f, 18f, 11f, Quaternion.Euler(11f, -10f, -9f), ringMat);
            built.OrbitalRings.Add(ringA);
            built.OrbitalRings.Add(ringB);
            built.OrbitalRings.Add(ringC);

            // Cargueiros e naves industriais patrulhando o espaço aéreo entre as torres
            var freighterPrefab = Resources.Load<GameObject>("Models/AureaNexo/Ships/ship_imperial_cargo_freighter")
                               ?? Resources.Load<GameObject>("Models/Hangar/Props/hangar_starfighter_light");
            if (freighterPrefab != null)
            {
                for (int i = 0; i < 6; i++)
                {
                    var ship = UnityEngine.Object.Instantiate(freighterPrefab, skyHost.transform);
                    ship.name = $"SkyFreighter_{i + 1:00}";
                    foreach (var c in ship.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                    ship.transform.localScale = Vector3.one * (i % 2 == 0 ? 1.8f : 1.2f);
                    float ang = (i / 6f) * Mathf.PI * 2f;
                    float rad = 115f + (i % 3) * 38f;
                    float h = 58f + (i % 3) * 18f;
                    float spd = (i % 2 == 0 ? 1f : -1f) * (0.08f + (i % 3) * 0.025f);
                    ship.transform.position = new Vector3(Mathf.Cos(ang) * rad, h, 20f + Mathf.Sin(ang) * rad);
                    built.SkyFreighters.Add((ship.transform, ang, rad, h, spd));
                }
            }
        }

        private static void BuildVolcanicEmbersAndAshParticles(Transform root)
        {
            var go = new GameObject("Vfx_FerrumIX_VolcanicEmbers");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0f, 2f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 8.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.46f);
            main.maxParticles = 320;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.68f, 0.24f, 0.92f),
                new Color(1.00f, 0.34f, 0.06f, 0.85f));
            var emission = ps.emission;
            emission.rateOverTime = 42f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(360f, 24f, 360f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);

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
                        // Barreira energética vermelha bloqueando a passagem até destravar o Portão
                        var barrier = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                        barrier.name = "RefineryBlastGate_EnergyLock";
                        barrier.transform.SetParent(pop.RootObject.transform, false);
                        barrier.transform.localPosition = new Vector3(0f, 4.5f, 0f);
                        barrier.transform.localScale = new Vector3(28f, 9.0f, 1.2f);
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

        private static void CreateDeckPlate(Transform parent, string name, Vector3 center, Vector3 size, Material deckMat, Material hazardMat)
        {
            var plate = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            plate.name = name;
            plate.transform.SetParent(parent, false);
            plate.transform.position = center;
            plate.transform.localScale = size;
            plate.GetComponent<MeshRenderer>().sharedMaterial = deckMat;
            plate.GetComponent<MeshRenderer>().receiveShadows = true;

            // Friso de segurança amarelo-industrial na borda
            var trim = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            trim.name = name + "_Trim";
            DestroySafe(trim.GetComponent<Collider>());
            trim.transform.SetParent(parent, false);
            trim.transform.position = center + new Vector3(0f, size.y * 0.5f + 0.04f, size.z * 0.5f - 0.35f);
            trim.transform.localScale = new Vector3(size.x, 0.08f, 0.70f);
            trim.GetComponent<MeshRenderer>().sharedMaterial = hazardMat;
        }

        private static void CreateCylinderDeck(Transform parent, string name, Vector3 center, float radius, float height, Material deckMat, Material hazardMat)
        {
            var cyl = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            cyl.name = name;
            cyl.transform.SetParent(parent, false);
            cyl.transform.position = center;
            cyl.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            cyl.GetComponent<MeshRenderer>().sharedMaterial = deckMat;
            cyl.GetComponent<MeshRenderer>().receiveShadows = true;

            var rim = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            rim.name = name + "_HazardRim";
            DestroySafe(rim.GetComponent<Collider>());
            rim.transform.SetParent(parent, false);
            rim.transform.position = center - new Vector3(0f, 0.06f, 0f);
            rim.transform.localScale = new Vector3(radius * 2.03f, height * 0.48f, radius * 2.03f);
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
            deck.transform.localScale = new Vector3(width, 1.0f, len + 1.5f);
            deck.GetComponent<MeshRenderer>().sharedMaterial = deckMat;

            // Duas vigas laterais de aço rebitado (guard-rails industriais)
            for (int side = -1; side <= 1; side += 2)
            {
                var rail = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                rail.name = $"{name}_Girder{(side < 0 ? "L" : "R")}";
                DestroySafe(rail.GetComponent<Collider>());
                rail.transform.SetParent(deck.transform, false);
                rail.transform.localPosition = new Vector3(side * 0.48f, 1.05f, 0f);
                rail.transform.localScale = new Vector3(0.035f, 1.25f, 1.0f);
                rail.GetComponent<MeshRenderer>().sharedMaterial = girderMat;
            }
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
