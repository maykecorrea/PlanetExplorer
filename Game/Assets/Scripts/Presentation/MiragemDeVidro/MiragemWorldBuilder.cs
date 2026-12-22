using System;
using System.Collections.Generic;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.World;
using UnityEngine;
using PlanetDiscover.Presentation.Environment;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.MiragemDeVidro
{
    /// <summary>Estação interativa [F] oficial de Miragem de Vidro (100% compatível com <see cref="InteractableVisualGuard"/>).</summary>
    public sealed class MiragemInteractableStation : MonoBehaviour, IWorldInteractable
    {
        public string SlotId = "";
        public MiragemInteractKind InteractKind;
        public string InteractRefId = "";
        public float SearchRadiusMeters = 4.6f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    public sealed class MiragemBuiltWorld
    {
        public GameObject WorldRoot;
        public MiragemAssetLoadReport AssetReport;
        public EndlessHorizonVistaController HorizonVista;
        public ProceduralFoliageCarpetController FoliageCarpet;
        public readonly List<MiragemInteractableStation> Interactables = new List<MiragemInteractableStation>();
        public readonly Dictionary<MiragemInteractKind, Renderer> ChessBeacons = new Dictionary<MiragemInteractKind, Renderer>();
        public readonly Dictionary<string, GameObject> ChestRoots = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, CheckpointMonolithVisual> Checkpoints = new Dictionary<string, CheckpointMonolithVisual>(StringComparer.OrdinalIgnoreCase);
        public GameObject BlindSpotSealVisualRoot;
        public GameObject BlindSpotSealEnergyBarrier;
        public GameObject FutureCrystalAltarRoot;
        public GameObject LucienNpcRoot;
        public GameObject ElienNpcRoot;
        public Transform GiantGlassPrism;
        public readonly List<Transform> SkyArmillaryRings = new List<Transform>();
        public readonly List<(Transform Creature, float Angle, float Radius, float Height, float Speed)> SkyFauna =
            new List<(Transform, float, float, float, float)>();
        public readonly List<Material> AnimatedMirrorMaterials = new List<Material>();
    }

    /// <summary>
    /// Construtor 3D AAA da <b>5ª Fase — Miragem de Vidro ("Oráculo Silencioso")</b> fiel à arte <c>loading_miragem_vidro.jpg</c>:
    /// deserto vitrificado solar-turquesa e mar de espelhos cintilantes, cais suspenso por correntes colossais douradas,
    /// grande tabuleiro 8×8 de xadrez de vidro preto e ouro no Pátio Oeste, mosteiro translúcido de mármore branco a Leste,
    /// prisma monumental de cristal turquesa, 4 esferas armilares celestiais girando sob auroras turquesa-ametista,
    /// mantas etéreas planando no céu e todos os 89 slots 3D plug-and-play de <see cref="MiragemWorldData"/>.
    /// </summary>
    public sealed class MiragemWorldBuilder
    {
        private readonly MiragemAssetSlotLoader _loader = new MiragemAssetSlotLoader();

        public MiragemBuiltWorld Build(Transform hostParent)
        {
            var result = new MiragemBuiltWorld();
            var root = new GameObject("MiragemDeVidro_World3D_AAA");
            if (hostParent != null) root.transform.SetParent(hostParent, false);
            result.WorldRoot = root;

            ConfigureAtmosphereAndLighting(root.transform);
            result.HorizonVista = EndlessHorizonVistaController.Attach(
                root.transform,
                EndlessHorizonBiome.Phase5_MiragemMirrorHorizon,
                Vector3.zero,
                applySkybox: true,
                addSkyFillLight: true);
            BuildVitrifiedDesertTerrain(root.transform);
            BuildMarbleDecksChessboardAndBridges(root.transform);
            BuildColossalGoldenChains(root.transform);
            BuildMirrorSeaAndPsychicRifts(root.transform, result);
            BuildCelestialArmillarySkyAndPrism(root.transform, result);
            BuildLuminousSandAndMirageParticles(root.transform);
            result.FoliageCarpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                root.transform,
                GroundCarpetBiome.MiragemCrystalSteppe,
                new Bounds(Vector3.zero, new Vector3(380f, 28f, 380f)),
                (x, z) => MiragemWorldData.SampleTerrainVisualY(x, z),
                isExcluded: (x, z) =>
                {
                    if (MiragemWorldData.IsMirrorAbyssChannel(x, z) || MiragemWorldData.IsPsychicMirageRift(x, z)) return true;
                    MiragemWorldData.SampleWalkableFloorY(x, z, out bool walkable);
                    return walkable;
                },
                maxTotalInstances: 9000);

            // Popula todos os 89 slots 3D reais / plug-and-play
            var slotsHost = new GameObject("MiragemDeVidro_DropInAssets_3D");
            slotsHost.transform.SetParent(root.transform, false);
            result.AssetReport = _loader.PopulateSlots(slotsHost.transform, MiragemWorldData.GetWorldAssetSlots(), addColliders: true);

            WireInteractablesAndLandmarks(result);
            return result;
        }

        private void ConfigureAtmosphereAndLighting(Transform root)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.08f, 0.21f, 0.28f, 1f);
            RenderSettings.fogDensity = 0.0020f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.56f, 0.64f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.56f, 0.45f, 0.54f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.26f, 0.32f, 1f);
            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "Miragem_BiomePostVolume", BiomePostPreset.MiragemDeVidro);
            BiomeVisualPolishUtility.PlaceDecorativeProps(root, "Miragem_CentralCloisterProps", new[]
            {
                new BiomeVisualPolishUtility.PropPlacement("Models/MiragemDeVidro/Props/prop_miragem_glass_tree", new Vector3(-22f, 1.8f, 18f), 25f, 9.5f),
                new BiomeVisualPolishUtility.PropPlacement("Models/MiragemDeVidro/Props/prop_miragem_glass_tree", new Vector3(22f, 1.8f, 18f), 155f, 9.5f),
                new BiomeVisualPolishUtility.PropPlacement("Models/MiragemDeVidro/Props/prop_miragem_prism_lamp", new Vector3(-14f, 1.8f, 8f), 0f, 4.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/MiragemDeVidro/Props/prop_miragem_prism_lamp", new Vector3(14f, 1.8f, 8f), 180f, 4.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/MiragemDeVidro/Props/prop_miragem_prism_lamp", new Vector3(-14f, 1.8f, -12f), 0f, 4.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/MiragemDeVidro/Props/prop_miragem_prism_lamp", new Vector3(14f, 1.8f, -12f), 180f, 4.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/MiragemDeVidro/Props/prop_miragem_vitrified_shard", new Vector3(-20f, 1.8f, -4f), 40f, 5.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/MiragemDeVidro/Props/prop_miragem_vitrified_shard", new Vector3(20f, 1.8f, -4f), 215f, 5.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/MiragemDeVidro/Architecture/arch_miragem_marble_pillar", new Vector3(-16f, 1.8f, 28f), 0f, 6.8f),
                new BiomeVisualPolishUtility.PropPlacement("Models/MiragemDeVidro/Architecture/arch_miragem_marble_pillar", new Vector3(16f, 1.8f, 28f), 180f, 6.8f),
                new BiomeVisualPolishUtility.PropPlacement("Models/MiragemDeVidro/Props/prop_miragem_marble_bench", new Vector3(-15f, 1.8f, -2f), 90f, 1.6f),
                new BiomeVisualPolishUtility.PropPlacement("Models/MiragemDeVidro/Props/prop_miragem_marble_bench", new Vector3(15f, 1.8f, -2f), -90f, 1.6f),
                new BiomeVisualPolishUtility.PropPlacement("Models/MiragemDeVidro/Props/prop_miragem_mirror_obelisk", new Vector3(-24f, 1.8f, -20f), 30f, 6.4f),
                new BiomeVisualPolishUtility.PropPlacement("Models/MiragemDeVidro/Props/prop_miragem_mirror_obelisk", new Vector3(24f, 1.8f, -20f), 150f, 6.4f),
            }, "MiragemDeVidro");

            // Luz solar dourada suave filtrada pelas auroras turquesa do deserto vitrificado
            var sunGo = new GameObject("Miragem_SolarGoldLight");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = Quaternion.Euler(34f, -42f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.00f, 0.92f, 0.78f, 1f);
            sun.intensity = 1.55f;
            sun.shadows = LightShadows.Soft;

            // Reflexo luminoso turquesa-ametista vindo do espelho de areia vitrificada abaixo
            var bounceGo = new GameObject("Miragem_MirrorTurquoiseBounce");
            bounceGo.transform.SetParent(root, false);
            bounceGo.transform.rotation = Quaternion.Euler(-24f, 138f, 0f);
            var bounce = bounceGo.AddComponent<Light>();
            bounce.type = LightType.Directional;
            bounce.color = new Color(0.28f, 0.88f, 0.92f, 1f);
            bounce.intensity = 0.62f;
            bounce.shadows = LightShadows.None;

            // Pontos de luz temáticos nas 4 zonas
            AddPointLight(root, "Light_ChainPierSpawn", new Vector3(0f, 10f, -152f), new Color(1.00f, 0.84f, 0.48f), 2.8f, 48f);
            AddPointLight(root, "Light_ChessboardCourtyard", new Vector3(-130f, 16f, 4f), new Color(0.32f, 0.94f, 0.88f), 3.4f, 65f);
            AddPointLight(root, "Light_WhiteCryptNave", new Vector3(136f, 18f, 6f), new Color(0.95f, 0.96f, 1.00f), 3.6f, 68f);
            AddPointLight(root, "Light_SilentOracleArena", new Vector3(0f, 24f, 150f), new Color(0.70f, 0.36f, 1.00f), 4.2f, 78f);
        }

        private void BuildVitrifiedDesertTerrain(Transform root)
        {
            const int res = 96;
            const float size = MiragemWorldData.HalfExtentMeters * 2.2f; // 440m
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
                    float y = MiragemWorldData.SampleTerrainVisualY(wx, wz);
                    verts[idx] = new Vector3(wx, y, wz);
                    uvs[idx] = new Vector2(ix * 0.45f, iz * 0.45f);
                    cols[idx] = MiragemWorldData.IsMirrorAbyssChannel(wx, wz)
                        ? new Color(0.22f, 0.78f, 0.84f, 1f)
                        : new Color(0.76f, 0.72f, 0.68f, 1f);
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

            var mesh = new Mesh { name = "Miragem_VitrifiedDunesMesh" };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("Miragem_VitrifiedDesertTerrain");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var duneMat = _loader.GetOrCreateMirageMaterial(
                "VitrifiedQuartzSand",
                new Color(0.74f, 0.78f, 0.80f, 1f),
                0.35f, 0.68f, null,
                "Textures/PBR/ground_pbr_04_quartz_singing_sand");
            if (duneMat.HasProperty("_BaseMap"))
                duneMat.SetTextureScale("_BaseMap", new Vector2(20f, 20f));
            mr.sharedMaterial = duneMat;
            mr.receiveShadows = true;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void BuildMarbleDecksChessboardAndBridges(Transform root)
        {
            var decksHost = new GameObject("Miragem_MarbleDecksAndBridges");
            decksHost.transform.SetParent(root, false);

            var whiteMarbleMat = _loader.GetOrCreateMirageMaterial(
                "WhiteMarbleDeck", new Color(0.92f, 0.94f, 0.97f, 1f), 0.18f, 0.78f, null,
                "Textures/PBR/ground_pbr_01_sovereign_plaza");
            var goldTrimMat = _loader.GetOrCreateMirageMaterial(
                "GildedOracleTrim", new Color(0.95f, 0.78f, 0.34f, 1f), 0.86f, 0.76f,
                new Color(0.55f, 0.42f, 0.14f) * 0.35f);
            var blackGlassMat = _loader.GetOrCreateMirageMaterial(
                "BlackGlassSquare", new Color(0.08f, 0.10f, 0.16f, 1f), 0.68f, 0.92f,
                new Color(0.18f, 0.08f, 0.32f) * 0.25f);
            var crystalDeckMat = _loader.GetOrCreateMirageMaterial(
                "CrystalOracleDeck", new Color(0.72f, 0.92f, 0.95f, 1f), 0.34f, 0.88f,
                new Color(0.14f, 0.56f, 0.64f) * 0.32f,
                "Textures/PBR/ground_crystal");

            // 05a Cais da Ponte de Correntes
            CreateMarbleDeckPlate(decksHost.transform, "Deck_05a_ChainPier", new Vector3(0f, -0.5f, -134f), new Vector3(96f, 1.0f, 96f), whiteMarbleMat, goldTrimMat);
            // 3 Pontes Suspensas por Correntes sobre o Abismo Espelhado #1
            CreateBridgeRamp(decksHost.transform, "Bridge_Chains_Center", new Vector3(0f, 0f, -88f), new Vector3(0f, 1.8f, -54f), 28f, whiteMarbleMat, goldTrimMat);
            CreateBridgeRamp(decksHost.transform, "Bridge_Chains_West", new Vector3(-34f, 0f, -88f), new Vector3(-34f, 1.8f, -54f), 12f, whiteMarbleMat, goldTrimMat);
            CreateBridgeRamp(decksHost.transform, "Bridge_Chains_East", new Vector3(34f, 0f, -88f), new Vector3(34f, 1.8f, -54f), 12f, whiteMarbleMat, goldTrimMat);

            // Claustro Central dos Espelhos
            CreateMarbleDeckPlate(decksHost.transform, "Deck_CentralMirrorCloister", new Vector3(0f, 1.3f, -3f), new Vector3(104f, 1.0f, 102f), whiteMarbleMat, goldTrimMat);

            // 05b Passarela Oeste + Grande Pátio do Tabuleiro de Xadrez de Vidro Preto e Ouro!
            CreateMarbleDeckPlate(decksHost.transform, "Bridge_05b_WestCauseway", new Vector3(-71f, 1.3f, 2f), new Vector3(46f, 1.0f, 48f), whiteMarbleMat, goldTrimMat);
            CreateMarbleDeckPlate(decksHost.transform, "Deck_05b_ChessboardBase", new Vector3(-130f, 1.3f, 2f), new Vector3(88f, 1.0f, 112f), whiteMarbleMat, goldTrimMat);
            BuildGrandBlackAndGoldChessboard(decksHost.transform, new Vector3(-130f, 1.82f, 4f), blackGlassMat, whiteMarbleMat, goldTrimMat);

            // 05c Colunata Leste + Nave da Cripta Branca + Galeria Espelhada Nordeste
            CreateBridgeRamp(decksHost.transform, "Bridge_05c_EastColonnade", new Vector3(50f, 1.8f, 2f), new Vector3(94f, 2.5f, 2f), 48f, whiteMarbleMat, goldTrimMat);
            CreateMarbleDeckPlate(decksHost.transform, "Deck_05c_WhiteCryptNave", new Vector3(132f, 2.0f, 3f), new Vector3(80f, 1.0f, 114f), crystalDeckMat, goldTrimMat);
            CreateBridgeRamp(decksHost.transform, "Bridge_05c_NorthGallery", new Vector3(122f, 2.5f, 53f), new Vector3(42f, 4.0f, 53f), 14f, crystalDeckMat, goldTrimMat);

            // 05d Viaduto de Prisma + Antecâmara + Passarela + Arena Circular do Oráculo Silencioso!
            CreateBridgeRamp(decksHost.transform, "Bridge_05d_GrandPrismViaduct", new Vector3(0f, 1.8f, 46f), new Vector3(0f, 4.0f, 80f), 32f, crystalDeckMat, goldTrimMat);
            CreateMarbleDeckPlate(decksHost.transform, "Deck_05d_LabyrinthAntechamber", new Vector3(0f, 3.5f, 92f), new Vector3(100f, 1.0f, 36f), whiteMarbleMat, goldTrimMat);
            CreateMarbleDeckPlate(decksHost.transform, "Bridge_05d_OracleArenaBridge", new Vector3(0f, 3.5f, 114f), new Vector3(36f, 1.0f, 16f), crystalDeckMat, goldTrimMat);
            CreateOracleCylinderDeck(decksHost.transform, "Deck_05d_SilentOracleArena", new Vector3(MiragemWorldData.ArenaCenterX, 3.4f, MiragemWorldData.ArenaCenterZ), MiragemWorldData.ArenaRadius, 1.2f, crystalDeckMat, goldTrimMat);
        }

        private static void BuildGrandBlackAndGoldChessboard(Transform parent, Vector3 center, Material blackMat, Material whiteMat, Material goldMat)
        {
            var boardHost = new GameObject("Miragem_GrandChessboard_8x8");
            boardHost.transform.SetParent(parent, false);
            boardHost.transform.position = center;

            // Moldura dourada 68m × 68m envolvendo o tabuleiro de vidro preto e ouro
            var frame = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            frame.name = "Chessboard_GoldBorder";
            DestroySafe(frame.GetComponent<Collider>());
            frame.transform.SetParent(boardHost.transform, false);
            frame.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            frame.transform.localScale = new Vector3(68f, 0.06f, 68f);
            frame.GetComponent<MeshRenderer>().sharedMaterial = goldMat;

            const int n = 8;
            const float tileSize = 8.0f;
            float startOffset = -((n - 1) * tileSize) * 0.5f;
            for (int r = 0; r < n; r++)
            {
                for (int c = 0; c < n; c++)
                {
                    bool isBlack = (r + c) % 2 == 0;
                    var tile = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                    tile.name = $"ChessTile_{r}_{c}";
                    DestroySafe(tile.GetComponent<Collider>());
                    tile.transform.SetParent(boardHost.transform, false);
                    tile.transform.localPosition = new Vector3(startOffset + c * tileSize, 0.02f, startOffset + r * tileSize);
                    tile.transform.localScale = new Vector3(tileSize - 0.18f, 0.05f, tileSize - 0.18f);
                    var mr = tile.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = isBlack ? blackMat : whiteMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = true;
                }
            }
        }

        private void BuildColossalGoldenChains(Transform root)
        {
            var chainsHost = new GameObject("Miragem_ColossalSuspendedChains");
            chainsHost.transform.SetParent(root, false);

            var chainGoldMat = _loader.GetOrCreateMirageMaterial(
                "ColossalChainGold",
                new Color(0.84f, 0.68f, 0.30f, 1f),
                0.88f, 0.62f,
                new Color(0.32f, 0.24f, 0.08f) * 0.25f,
                "Textures/PBR/mat_titanium_hull");

            Vector3[,] anchors =
            {
                { new Vector3(-46f, 0.5f, -172f), new Vector3(-86f, 56f, -158f) },
                { new Vector3(46f, 0.5f, -172f),  new Vector3(86f, 56f, -158f) },
                { new Vector3(-46f, 0.5f, -94f),  new Vector3(-76f, 54f, -84f) },
                { new Vector3(46f, 0.5f, -94f),   new Vector3(76f, 54f, -84f) },
                { new Vector3(-16f, 1.0f, -72f),  new Vector3(-68f, 52f, -78f) },
                { new Vector3(16f, 1.0f, -72f),   new Vector3(68f, 52f, -78f) },
                { new Vector3(-48f, 3.8f, 76f),   new Vector3(-78f, 60f, 68f) },
                { new Vector3(48f, 3.8f, 76f),    new Vector3(78f, 60f, 68f) }
            };

            for (int c = 0; c < anchors.GetLength(0); c++)
            {
                Vector3 a = anchors[c, 0];
                Vector3 b = anchors[c, 1];
                int links = 14;
                for (int i = 0; i < links; i++)
                {
                    float t = (i + 0.5f) / links;
                    Vector3 p = Vector3.Lerp(a, b, t);
                    p.y -= Mathf.Sin(t * Mathf.PI) * 4.2f; // curva catenária natural da corrente suspensa
                    Vector3 nextP = Vector3.Lerp(a, b, Mathf.Min(1f, t + 0.05f));
                    nextP.y -= Mathf.Sin(Mathf.Min(1f, t + 0.05f) * Mathf.PI) * 4.2f;
                    Vector3 dir = (nextP - p).normalized;

                    var link = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                    link.name = $"Chain_{c + 1:00}_Link_{i:00}";
                    DestroySafe(link.GetComponent<Collider>());
                    link.transform.SetParent(chainsHost.transform, false);
                    link.transform.position = p;
                    if (dir.sqrMagnitude > 0.001f)
                        link.transform.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, (i % 2 == 0) ? 0f : 90f);
                    link.transform.localScale = new Vector3(1.1f, 0.48f, 3.8f);
                    var mr = link.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = chainGoldMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        private void BuildMirrorSeaAndPsychicRifts(Transform root, MiragemBuiltWorld built)
        {
            var mirrorHost = new GameObject("Miragem_VitrifiedMirrorSea");
            mirrorHost.transform.SetParent(root, false);

            var mirrorMat = _loader.GetOrCreateMirageMaterial(
                "MirrorGlassSea",
                new Color(0.24f, 0.72f, 0.78f, 1f),
                0.86f, 0.96f,
                new Color(0.14f, 0.58f, 0.66f) * 0.75f,
                "Textures/PBR/ground_pbr_06_liquid_aether_shallows");
            if (mirrorMat.HasProperty("_BaseMap"))
                mirrorMat.SetTextureScale("_BaseMap", new Vector2(18f, 18f));
            built.AnimatedMirrorMaterials.Add(mirrorMat);

            var psychicMat = _loader.GetOrCreateMirageMaterial(
                "PsychicAmethystRift",
                new Color(0.58f, 0.24f, 0.92f, 1f),
                0.55f, 0.92f,
                new Color(0.64f, 0.28f, 1.00f) * 1.45f,
                "Textures/PBR/mat_crystal_energy");
            built.AnimatedMirrorMaterials.Add(psychicMat);

            // Espelho vitrificado sob a Ponte de Correntes
            CreateReflectivePlane(mirrorHost.transform, "MirrorSea_01_SouthChains", new Vector3(0f, -4.4f, -72f), new Vector3(380f, 0.35f, 44f), mirrorMat);
            // Espelho vitrificado sob o Viaduto de Prisma
            CreateReflectivePlane(mirrorHost.transform, "MirrorSea_02_NorthOracle", new Vector3(0f, -4.2f, 61f), new Vector3(340f, 0.35f, 38f), mirrorMat);
            // Lago Espelhado ao redor da Arena do Oráculo Silencioso (fiel ao reflexo de loading_miragem_vidro.jpg!)
            CreateReflectivePlane(mirrorHost.transform, "MirrorSea_03_OracleSanctum", new Vector3(0f, -4.0f, 152f), new Vector3(280f, 0.35f, 150f), mirrorMat);

            // Fendas de ilusão ametista flanqueando o Pátio do Tabuleiro e a Cripta Branca
            CreateReflectivePlane(mirrorHost.transform, "PsychicRift_WestSouth", new Vector3(-115f, -2.9f, -62f), new Vector3(122f, 0.3f, 18f), psychicMat);
            CreateReflectivePlane(mirrorHost.transform, "PsychicRift_WestNorth", new Vector3(-115f, -2.9f, 66f), new Vector3(122f, 0.3f, 18f), psychicMat);
            CreateReflectivePlane(mirrorHost.transform, "PsychicRift_EastSouth", new Vector3(115f, -2.9f, -62f), new Vector3(122f, 0.3f, 18f), psychicMat);
            CreateReflectivePlane(mirrorHost.transform, "PsychicRift_EastNorth", new Vector3(115f, -2.9f, 68f), new Vector3(122f, 0.3f, 18f), psychicMat);
        }

        private void BuildCelestialArmillarySkyAndPrism(Transform root, MiragemBuiltWorld built)
        {
            var skyHost = new GameObject("Miragem_CelestialArmillarySky");
            skyHost.transform.SetParent(root, false);

            var goldRingMat = _loader.GetOrCreateMirageMaterial(
                "ArmillaryGoldCyan",
                new Color(0.84f, 0.94f, 1.00f, 1f),
                0.78f, 0.90f,
                new Color(0.32f, 0.88f, 0.96f) * 1.45f);

            var prismCrystalMat = _loader.GetOrCreateMirageMaterial(
                "GiantTurquoisePrism",
                new Color(0.34f, 0.92f, 0.90f, 0.92f),
                0.52f, 0.96f,
                new Color(0.24f, 0.86f, 0.88f) * 1.15f,
                "Textures/PBR/mat_crystal_energy");

            // Prisma Monumental Flutuante de Cristal Turquesa atrás da Arena (assinatura 1:1 de loading_miragem_vidro.jpg!)
            var prismRoot = new GameObject("Miragem_GiantGlassPrism");
            prismRoot.transform.SetParent(skyHost.transform, false);
            prismRoot.transform.position = new Vector3(68f, 54f, 224f);
            var upper = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            upper.name = "PrismCore";
            DestroySafe(upper.GetComponent<Collider>());
            upper.transform.SetParent(prismRoot.transform, false);
            upper.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
            upper.transform.localScale = new Vector3(38f, 66f, 38f);
            var pmr = upper.GetComponent<MeshRenderer>();
            pmr.sharedMaterial = prismCrystalMat;
            pmr.shadowCastingMode = ShadowCastingMode.Off;
            built.GiantGlassPrism = prismRoot.transform;

            // 4 Esferas Armilares Celestiais flutuando no céu (1:1 com os 4 globos estelares de loading_miragem_vidro.jpg!)
            Vector4[] armillaryOrbs =
            {
                new Vector4(-148f, 96f, 88f, 22f),
                new Vector4(-64f, 134f, 152f, 16f),
                new Vector4(136f, 118f, 118f, 24f),
                new Vector4(178f, 76f, 46f, 14f)
            };
            for (int i = 0; i < armillaryOrbs.Length; i++)
            {
                Vector3 center = new Vector3(armillaryOrbs[i].x, armillaryOrbs[i].y, armillaryOrbs[i].z);
                float rad = armillaryOrbs[i].w;
                var orbHost = new GameObject($"CelestialArmillaryOrb_{i + 1:00}");
                orbHost.transform.SetParent(skyHost.transform, false);
                orbHost.transform.position = center;

                // Núcleo luminoso estrelado
                var core = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
                core.name = "StarCore";
                DestroySafe(core.GetComponent<Collider>());
                core.transform.SetParent(orbHost.transform, false);
                core.transform.localScale = Vector3.one * (rad * 0.45f);
                var cmr = core.GetComponent<MeshRenderer>();
                var sh = Resources.Load<Shader>("Shaders/Environment/PD_PlanetAtmosphere")
                      ?? Shader.Find("Universal Render Pipeline/Unlit");
                var cmat = new Material(sh) { name = $"MAT_Miragem_OrbCore_{i}" };
                if (cmat.HasProperty("_AtmosphereColor")) cmat.SetColor("_AtmosphereColor", new Color(0.42f, 0.94f, 1.00f, 0.85f));
                if (cmat.HasProperty("_FresnelPower")) cmat.SetFloat("_FresnelPower", 2.0f);
                if (cmat.HasProperty("_Intensity")) cmat.SetFloat("_Intensity", 1.25f);
                if (cmat.HasProperty("_BaseColor")) cmat.SetColor("_BaseColor", new Color(0.65f, 0.96f, 1.00f, 0.72f));
                cmr.sharedMaterial = cmat;
                cmr.shadowCastingMode = ShadowCastingMode.Off;

                // 3 Anéis armilares entrelaçados
                var r1 = CreateSkyArmillaryRing(orbHost.transform, "RingA", rad, 0.9f, Quaternion.Euler(22f, 15f, 0f), goldRingMat);
                var r2 = CreateSkyArmillaryRing(orbHost.transform, "RingB", rad * 0.82f, 0.7f, Quaternion.Euler(-48f, 60f, 25f), goldRingMat);
                var r3 = CreateSkyArmillaryRing(orbHost.transform, "RingC", rad * 0.64f, 0.6f, Quaternion.Euler(70f, -30f, 55f), goldRingMat);
                built.SkyArmillaryRings.Add(r1);
                built.SkyArmillaryRings.Add(r2);
                built.SkyArmillaryRings.Add(r3);
            }

            // Faixas de Aurora Turquesa & Ametista pairando no céu noturno
            var auroraMat = _loader.GetOrCreateMirageMaterial(
                "AuroraCurtain",
                new Color(0.18f, 0.92f, 0.78f, 0.75f),
                0.05f, 0.90f,
                new Color(0.18f, 0.96f, 0.80f) * 1.35f);
            for (int a = 0; a < 5; a++)
            {
                var band = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                band.name = $"AuroraRibbon_{a + 1:00}";
                DestroySafe(band.GetComponent<Collider>());
                band.transform.SetParent(skyHost.transform, false);
                band.transform.position = new Vector3(-160f + a * 80f, 148f + (a % 2) * 18f, 235f - Mathf.Abs(a - 2) * 28f);
                band.transform.rotation = Quaternion.Euler(8f, -18f + a * 9f, 12f - a * 6f);
                band.transform.localScale = new Vector3(110f, 28f, 0.8f);
                var amr = band.GetComponent<MeshRenderer>();
                amr.sharedMaterial = auroraMat;
                amr.shadowCastingMode = ShadowCastingMode.Off;
                amr.receiveShadows = false;
            }

            // Mantas etéreas / corujas prismáticas planando sobre o mosteiro
            var faunaPrefab = Resources.Load<GameObject>("Models/AureaNexo/Fauna/fauna_ether_manta_ray")
                           ?? Resources.Load<GameObject>("Models/AureaNexo/Fauna/fauna_prism_imperial_owl");
            if (faunaPrefab != null)
            {
                for (int i = 0; i < 6; i++)
                {
                    var creature = UnityEngine.Object.Instantiate(faunaPrefab, skyHost.transform);
                    creature.name = $"SkyEtherFauna_{i + 1:00}";
                    foreach (var c in creature.GetComponentsInChildren<Collider>(true)) DestroySafe(c);
                    creature.transform.localScale = Vector3.one * (i % 2 == 0 ? 1.8f : 1.35f);
                    float ang = (i / 6f) * Mathf.PI * 2f;
                    float rad = 95f + (i % 3) * 34f;
                    float h = 42f + (i % 3) * 14f;
                    float spd = (i % 2 == 0 ? 1f : -1f) * (0.09f + (i % 3) * 0.025f);
                    creature.transform.position = new Vector3(Mathf.Cos(ang) * rad, h, 18f + Mathf.Sin(ang) * rad);
                    built.SkyFauna.Add((creature.transform, ang, rad, h, spd));
                }
            }
        }

        private static void BuildLuminousSandAndMirageParticles(Transform root)
        {
            var go = new GameObject("Vfx_Miragem_LuminousSandAndMirrorMotes");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0f, 3f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 9.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.42f);
            main.maxParticles = 340;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.32f, 0.96f, 0.90f, 0.88f),
                new Color(0.76f, 0.48f, 1.00f, 0.82f));
            var emission = ps.emission;
            emission.rateOverTime = 44f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(360f, 26f, 360f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
            vel.y = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);

            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (ren != null)
            {
                var m = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_Miragem_LuminousMotes", new Color(0.42f, 0.96f, 0.94f, 0.85f), additive: true);
                if (m != null) ren.sharedMaterial = m;
            }
        }

        private void WireInteractablesAndLandmarks(MiragemBuiltWorld built)
        {
            if (built?.AssetReport == null) return;

            for (int i = 0; i < built.AssetReport.Slots.Count; i++)
            {
                var pop = built.AssetReport.Slots[i];
                var spec = pop.Spec;
                if (spec == null || pop.RootObject == null) continue;

                if (spec.IsInteractable)
                {
                    var st = pop.RootObject.AddComponent<MiragemInteractableStation>();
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
                    case MiragemInteractKind.Checkpoint:
                        var cpVis = pop.RootObject.GetComponentInChildren<CheckpointMonolithVisual>(true);
                        if (cpVis != null && !string.IsNullOrEmpty(spec.InteractRefId))
                            built.Checkpoints[spec.InteractRefId] = cpVis;
                        break;

                    case MiragemInteractKind.ChessRook:
                    case MiragemInteractKind.ChessBishop:
                    case MiragemInteractKind.ChessKing:
                    {
                        var beacon = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
                        beacon.name = "PropheticChessBeacon";
                        DestroySafe(beacon.GetComponent<Collider>());
                        beacon.transform.SetParent(pop.RootObject.transform, false);
                        beacon.transform.localPosition = new Vector3(0f, 4.35f, 0f);
                        beacon.transform.localScale = Vector3.one * 0.72f;
                        var mr = beacon.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = new Material(_loader.GetOrCreateMirageMaterial(
                            "ChessBeacon_" + spec.SlotId,
                            new Color(0.76f, 0.24f, 1.00f, 1f), 0.15f, 0.92f,
                            new Color(0.72f, 0.22f, 1.00f) * 2.8f));
                        built.ChessBeacons[spec.InteractKind] = mr;
                        PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                            pop.RootObject, PlanetDiscover.Core.World.EtherealMistTheme.CosmicPortal, 0.90f, 0.75f);
                        break;
                    }

                    case MiragemInteractKind.LabyrinthSeal:
                    {
                        built.BlindSpotSealVisualRoot = pop.RootObject;
                        // Barreira psíquica ametista bloqueando o Labirinto até abrir o Selo do Ponto Cego
                        var barrier = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                        barrier.name = "BlindSpotSeal_PsychicBarrier";
                        barrier.transform.SetParent(pop.RootObject.transform, false);
                        barrier.transform.localPosition = new Vector3(0f, 4.8f, 0f);
                        barrier.transform.localScale = new Vector3(22f, 9.2f, 1.1f);
                        var bmr = barrier.GetComponent<MeshRenderer>();
                        bmr.sharedMaterial = BiomeVisualPolishUtility.CreateTranslucentEnergyBarrierMaterial(
                            "MAT_Miragem_BlindSpotSealBarrier",
                            new Color(0.32f, 0.62f, 0.96f, 0.24f),
                            new Color(0.40f, 0.84f, 0.98f) * 1.00f);
                        built.BlindSpotSealEnergyBarrier = barrier;
                        break;
                    }

                    case MiragemInteractKind.TreasureChest:
                    case MiragemInteractKind.SuperChest:
                        if (!string.IsNullOrEmpty(spec.InteractRefId))
                            built.ChestRoots[spec.InteractRefId] = pop.RootObject;
                        break;

                    case MiragemInteractKind.FutureCrystalAltar:
                        built.FutureCrystalAltarRoot = pop.RootObject;
                        AddPointLight(pop.RootObject.transform, "FutureCrystalGlow", new Vector3(0f, 2.5f, 0f), new Color(0.68f, 0.30f, 1.00f), 3.8f, 26f);
                        PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                            pop.RootObject, PlanetDiscover.Core.World.EtherealMistTheme.TemporalAmethyst, 1.18f, 0.96f);
                        break;

                    case MiragemInteractKind.LucienCompanion:
                        built.LucienNpcRoot = pop.RootObject;
                        break;

                    case MiragemInteractKind.ElienDilemma:
                        built.ElienNpcRoot = pop.RootObject;
                        break;
                }
            }
        }

        private static void CreateMarbleDeckPlate(Transform parent, string name, Vector3 center, Vector3 size, Material deckMat, Material trimMat)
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
            trim.transform.position = center + new Vector3(0f, size.y * 0.5f + 0.03f, size.z * 0.5f - 0.35f);
            trim.transform.localScale = new Vector3(size.x, 0.07f, 0.65f);
            trim.GetComponent<MeshRenderer>().sharedMaterial = trimMat;
        }

        private static void CreateOracleCylinderDeck(Transform parent, string name, Vector3 center, float radius, float height, Material deckMat, Material trimMat)
        {
            var cyl = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            cyl.name = name;
            cyl.transform.SetParent(parent, false);
            cyl.transform.position = center;
            cyl.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            cyl.GetComponent<MeshRenderer>().sharedMaterial = deckMat;
            cyl.GetComponent<MeshRenderer>().receiveShadows = true;

            var rim = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            rim.name = name + "_GoldRim";
            DestroySafe(rim.GetComponent<Collider>());
            rim.transform.SetParent(parent, false);
            rim.transform.position = center - new Vector3(0f, 0.05f, 0f);
            rim.transform.localScale = new Vector3(radius * 2.04f, height * 0.48f, radius * 2.04f);
            rim.GetComponent<MeshRenderer>().sharedMaterial = trimMat;
        }

        private static void CreateBridgeRamp(Transform parent, string name, Vector3 start, Vector3 end, float width, Material deckMat, Material railMat)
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
                rail.name = $"{name}_GoldRail{(side < 0 ? "L" : "R")}";
                DestroySafe(rail.GetComponent<Collider>());
                rail.transform.SetParent(deck.transform, false);
                rail.transform.localPosition = new Vector3(side * 0.48f, 1.05f, 0f);
                rail.transform.localScale = new Vector3(0.032f, 1.15f, 1.0f);
                rail.GetComponent<MeshRenderer>().sharedMaterial = railMat;
            }
        }

        private static void CreateReflectivePlane(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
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

        private static Transform CreateSkyArmillaryRing(Transform parent, string name, float radius, float thickness, Quaternion tilt, Material mat)
        {
            var ringRoot = new GameObject(name);
            ringRoot.transform.SetParent(parent, false);
            ringRoot.transform.localPosition = Vector3.zero;
            ringRoot.transform.localRotation = tilt;

            const int segments = 24;
            float segLen = (2f * Mathf.PI * radius / segments) * 1.12f;
            for (int i = 0; i < segments; i++)
            {
                float ang = (i / (float)segments) * Mathf.PI * 2f;
                var seg = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                seg.name = $"Seg_{i:00}";
                DestroySafe(seg.GetComponent<Collider>());
                seg.transform.SetParent(ringRoot.transform, false);
                seg.transform.localPosition = new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);
                seg.transform.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f);
                seg.transform.localScale = new Vector3(thickness, thickness, segLen);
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
