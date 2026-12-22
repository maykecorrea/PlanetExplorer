using System;
using System.Collections.Generic;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Core.World;
using UnityEngine;
using PlanetDiscover.Presentation.Environment;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.SelvaVyr
{
    /// <summary>Estação interativa [F] oficial de Selva Venenosa de Vyr (100% compatível com <see cref="InteractableVisualGuard"/>).</summary>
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
        public readonly List<SelvaVyrInteractableStation> Interactables = new List<SelvaVyrInteractableStation>();
        public readonly Dictionary<SelvaVyrInteractKind, Renderer> MotherFlowerBeacons = new Dictionary<SelvaVyrInteractKind, Renderer>();
        public readonly Dictionary<string, GameObject> ChestRoots = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, CheckpointMonolithVisual> Checkpoints = new Dictionary<string, CheckpointMonolithVisual>(StringComparer.OrdinalIgnoreCase);
        public GameObject DredgeBarrierVisualRoot;
        public GameObject DredgeBarrierSporeWall;
        public GameObject LifeCrystalAltarRoot;
        public GameObject NyraNpcRoot;
        public GameObject CriaAlbinaNpcRoot;
        public readonly List<(Transform Body, Vector3 BasePos, float Phase, float BobAmp, float DriftRadius, float Speed)> FloatingJellyfish =
            new List<(Transform, Vector3, float, float, float, float)>();
        public readonly List<Material> PulsingVenomMaterials = new List<Material>();
    }

    /// <summary>
    /// Construtor 3D AAA da <b>6ª Fase — Selva Venenosa de Vyr ("A Flor Dentro do Veneno")</b>
    /// fiel à arte oficial <c>loading_selva_vyr.jpg</c>:
    /// selva bioluminescente esmeralda, turquesa e violeta-tóxico sob a colossal Copa-Mãe,
    /// passarelas elevadas de raízes vivas, lagoas e poças de veneno ácido com dano ambiental,
    /// cascatas turquesa bioluminescentes, águas-vivas luminosas flutuantes, pólen dourado e névoa venenosa rente ao solo.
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
            BuildJungleRavineTerrain(root.transform);
            BuildLivingRootDecksAndWalkways(root.transform);
            BuildVenomLagoonsWaterfallsAndAcidPools(root.transform, result);
            BuildColossalCanopySkyAndJellyfish(root.transform, result);
            BuildGoldenPollenAndToxicMistParticles(root.transform);

            var timberRoot = new GameObject("SelvaVyr_TimberWalkways_AAA");
            timberRoot.transform.SetParent(root.transform, false);
            WeatheredTimberWalkwayBuilder.BuildBoardwalk(
                timberRoot.transform,
                "SV_Boardwalk_SwampDock",
                new Vector3(0f, 0f, -158f),
                new Vector3(0f, 0f, -146f),
                widthMeters: 3.8f,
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
                new Bounds(Vector3.zero, new Vector3(380f, 28f, 380f)),
                (x, z) => SelvaVyrWorldData.SampleTerrainVisualY(x, z),
                isExcluded: (x, z) =>
                {
                    if (SelvaVyrWorldData.IsVenomLagoonOrGorge(x, z)) return true;
                    SelvaVyrWorldData.SampleWalkableFloorY(x, z, out bool walkable);
                    return walkable;
                },
                maxTotalInstances: 12000);

            // Popula todos os slots 3D reais / plug-and-play (90+ slots!)
            var slotsHost = new GameObject("SelvaVyr_DropInAssets_3D");
            slotsHost.transform.SetParent(root.transform, false);
            result.AssetReport = _loader.PopulateSlots(slotsHost.transform, SelvaVyrWorldData.GetWorldAssetSlots(), addColliders: true);

            WireInteractablesAndLandmarks(result);
            return result;
        }

        private void ConfigureAtmosphereAndLighting(Transform root)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.06f, 0.19f, 0.17f, 1f);
            RenderSettings.fogDensity = 0.0024f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.18f, 0.36f, 0.44f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.16f, 0.48f, 0.38f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.11f, 0.18f, 0.16f, 1f);

            // Luar estrelado filtrado pela folhagem cristalina da Copa-Mãe
            var moonGo = new GameObject("SelvaVyr_CanopyMoonLight");
            moonGo.transform.SetParent(root, false);
            moonGo.transform.rotation = Quaternion.Euler(40f, -32f, 0f);
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.68f, 0.96f, 0.88f, 1f);
            moon.intensity = 1.50f;
            moon.shadows = LightShadows.Soft;

            // Luz quente ascendente do pólen dourado e veios bioluminescentes da Copa-Mãe
            var pollenBounceGo = new GameObject("SelvaVyr_GoldenPollenUnderlight");
            pollenBounceGo.transform.SetParent(root, false);
            pollenBounceGo.transform.rotation = Quaternion.Euler(-24f, 148f, 0f);
            var bounce = pollenBounceGo.AddComponent<Light>();
            bounce.type = LightType.Directional;
            bounce.color = new Color(0.95f, 0.80f, 0.34f, 1f);
            bounce.intensity = 0.58f;
            bounce.shadows = LightShadows.None;

            // Pontos de luz temáticos nas 4 zonas (esmeralda/turquesa, dourado, vitral e violeta-tóxico)
            AddPointLight(root, "Light_06a_SporeSwamp", new Vector3(0f, 10f, -150f), new Color(0.22f, 0.96f, 0.72f), 3.0f, 52f);
            AddPointLight(root, "Light_06b_CanopyRoots", new Vector3(-134f, 16f, 4f), new Color(0.96f, 0.84f, 0.34f), 3.4f, 64f);
            AddPointLight(root, "Light_06c_DraconicNursery", new Vector3(134f, 16f, 6f), new Color(0.46f, 0.94f, 1.00f), 3.4f, 64f);
            AddPointLight(root, "Light_06d_DredgeArena", new Vector3(0f, 22f, 148f), new Color(0.76f, 0.34f, 1.00f), 4.0f, 76f);
            AddPointLight(root, "Light_06d_DredgeFireGlow", new Vector3(0f, 14f, 166f), new Color(1.00f, 0.54f, 0.16f), 2.8f, 44f);
            AddPointLight(root, "Light_CentralHub_EmeraldFill", new Vector3(0f, 11f, 8f), new Color(0.32f, 0.96f, 0.72f), 2.6f, 48f);
            AddPointLight(root, "Light_CentralHub_WarmPollen", new Vector3(-18f, 8f, -12f), new Color(1.00f, 0.84f, 0.42f), 2.2f, 34f);
            BiomeVisualPolishUtility.EnsureBiomePostVolume(root, "SelvaVyr_BiomePostVolume", BiomePostPreset.SelvaVyr);
            BiomeVisualPolishUtility.PlaceDecorativeProps(root, "SelvaVyr_CentralHubFoliage", new[]
            {
                new BiomeVisualPolishUtility.PropPlacement("Models/SelvaVyr/Flora/flora_vyr_canopy_tree_01", new Vector3(-24f, 1.4f, 18f), 25f, 12.5f),
                new BiomeVisualPolishUtility.PropPlacement("Models/SelvaVyr/Flora/flora_vyr_canopy_tree_02", new Vector3(24f, 1.4f, 20f), 140f, 13.0f),
                new BiomeVisualPolishUtility.PropPlacement("Models/SelvaVyr/Flora/flora_vyr_canopy_tree_01", new Vector3(-28f, 1.4f, -18f), 85f, 11.5f),
                new BiomeVisualPolishUtility.PropPlacement("Models/SelvaVyr/Flora/flora_vyr_canopy_tree_02", new Vector3(28f, 1.4f, -16f), 210f, 12.0f),
                new BiomeVisualPolishUtility.PropPlacement("Models/SelvaVyr/Flora/flora_vyr_giant_mushroom_01", new Vector3(-22f, 1.4f, 2f), 15f, 4.2f),
                new BiomeVisualPolishUtility.PropPlacement("Models/SelvaVyr/Flora/flora_vyr_giant_mushroom_02", new Vector3(22f, 1.4f, 2f), 115f, 4.4f),
            }, "SelvaVyr");
        }

        private void BuildJungleRavineTerrain(Transform root)
        {
            const int res = 96;
            const float size = SelvaVyrWorldData.HalfExtentMeters * 2.2f; // 440m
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
                    float y = SelvaVyrWorldData.SampleTerrainVisualY(wx, wz);
                    verts[idx] = new Vector3(wx, y, wz);
                    uvs[idx] = new Vector2(ix * 0.45f, iz * 0.45f);
                    cols[idx] = SelvaVyrWorldData.IsVenomLagoonOrGorge(wx, wz)
                        ? new Color(0.18f, 0.72f, 0.56f, 1f)
                        : new Color(0.10f, 0.22f, 0.17f, 1f);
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

            var mesh = new Mesh { name = "SelvaVyr_JungleRavineMesh" };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("SelvaVyr_JungleTerrain");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var terrainMat = _loader.GetOrCreateOrganicMaterial(
                "JungleMossFloor",
                new Color(0.14f, 0.28f, 0.20f, 1f),
                0.10f, 0.22f, null,
                "Textures/PBR/ground_grass");
            if (terrainMat.HasProperty("_BaseMap"))
                terrainMat.SetTextureScale("_BaseMap", new Vector2(24f, 24f));
            mr.sharedMaterial = terrainMat;
            mr.receiveShadows = true;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void BuildLivingRootDecksAndWalkways(Transform root)
        {
            var decksHost = new GameObject("SelvaVyr_LivingRootDecksAndWalkways");
            decksHost.transform.SetParent(root, false);

            var mossDeckMat = _loader.GetOrCreateOrganicMaterial(
                "MossyRootDeck", new Color(0.18f, 0.34f, 0.24f, 1f), 0.12f, 0.28f, null,
                "Textures/PBR/ground_wood_path");
            var barkRailMat = _loader.GetOrCreateOrganicMaterial(
                "LivingRootBark", new Color(0.20f, 0.18f, 0.14f, 1f), 0.18f, 0.30f, null,
                "Textures/PBR/mat_tree_bark");
            var bioVeinMat = _loader.GetOrCreateOrganicMaterial(
                "BioVeinEmerald", new Color(0.20f, 0.94f, 0.68f, 1f), 0.15f, 0.85f,
                new Color(0.16f, 0.92f, 0.66f) * 1.45f);
            var nurseryGlassMat = _loader.GetOrCreateOrganicMaterial(
                "NurseryStainedFloor", new Color(0.22f, 0.42f, 0.40f, 1f), 0.25f, 0.62f,
                new Color(0.12f, 0.46f, 0.42f) * 0.45f,
                "Textures/PBR/ground_crystal");

            // 06a — Pântano de Esporos & Cais de Raízes Vivas (Y = 0.0m)
            CreateDeckPlate(decksHost.transform, "Deck_06a_SporeSwamp", new Vector3(0f, -0.5f, -132.5f), new Vector3(104f, 1.0f, 105f), mossDeckMat, bioVeinMat);

            // 3 Pontes de Raízes sobre a Lagoa Sul de Veneno (0.0m -> 1.4m)
            CreateRootWalkway(decksHost.transform, "Bridge_SouthLagoon_Center", new Vector3(0f, 0.0f, -82f), new Vector3(0f, 1.4f, -50f), 32f, mossDeckMat, barkRailMat);
            CreateRootWalkway(decksHost.transform, "Bridge_SouthLagoon_West", new Vector3(-36f, 0.0f, -82f), new Vector3(-36f, 1.4f, -50f), 16f, mossDeckMat, barkRailMat);
            CreateRootWalkway(decksHost.transform, "Bridge_SouthLagoon_East", new Vector3(36f, 0.0f, -82f), new Vector3(36f, 1.4f, -50f), 16f, mossDeckMat, barkRailMat);

            // Clareira Bioluminescente Central (Y = 1.4m)
            CreateDeckPlate(decksHost.transform, "Deck_CentralCanopyHub", new Vector3(0f, 0.9f, 0f), new Vector3(100f, 1.0f, 100f), mossDeckMat, bioVeinMat);

            // 06b — Passarela Oeste + Terraço das Raízes da Copa-Mãe (Y = 2.0m) + Atalho NW
            CreateRootWalkway(decksHost.transform, "Bridge_06b_WestRoots", new Vector3(-48f, 1.4f, 1f), new Vector3(-100f, 2.0f, 1f), 42f, mossDeckMat, barkRailMat);
            CreateDeckPlate(decksHost.transform, "Deck_06b_MotherCanopyTerrace", new Vector3(-133.5f, 1.5f, 3f), new Vector3(83f, 1.0f, 122f), mossDeckMat, bioVeinMat);
            CreateCylinderDeck(decksHost.transform, "Deck_06b_CanopyCrown", new Vector3(-134f, 1.45f, 4f), 44f, 1.1f, mossDeckMat, bioVeinMat);
            CreateRootWalkway(decksHost.transform, "Bridge_06b_NorthShortcut", new Vector3(-120f, 2.0f, 54f), new Vector3(-40f, 4.0f, 54f), 16f, mossDeckMat, barkRailMat);

            // 06c — Passarela Leste + Berçário Dracônico de Vitral Orgânico (Y = 2.6m) + Atalho NE
            CreateRootWalkway(decksHost.transform, "Bridge_06c_EastRoots", new Vector3(48f, 1.4f, 1f), new Vector3(98f, 2.6f, 1f), 46f, mossDeckMat, barkRailMat);
            CreateDeckPlate(decksHost.transform, "Deck_06c_DraconicNursery", new Vector3(133.5f, 2.1f, 3f), new Vector3(83f, 1.0f, 118f), nurseryGlassMat, bioVeinMat);
            CreateCylinderDeck(decksHost.transform, "Deck_06c_NurseryNest", new Vector3(134f, 2.05f, 6f), 44f, 1.1f, nurseryGlassMat, bioVeinMat);
            CreateRootWalkway(decksHost.transform, "Bridge_06c_NorthShortcut", new Vector3(122f, 2.6f, 54f), new Vector3(40f, 4.0f, 54f), 16f, mossDeckMat, barkRailMat);

            // 06d — Grande Viaduto de Raízes + Antecâmara + Arena Circular da Draga Incendiária (Y = 4.0m)
            CreateRootWalkway(decksHost.transform, "Bridge_06d_GrandRootViaduct", new Vector3(0f, 1.4f, 48f), new Vector3(0f, 4.0f, 80f), 36f, mossDeckMat, barkRailMat);
            CreateDeckPlate(decksHost.transform, "Deck_06d_DredgeAntechamber", new Vector3(0f, 3.5f, 91f), new Vector3(100f, 1.0f, 42f), mossDeckMat, bioVeinMat);
            CreateDeckPlate(decksHost.transform, "Deck_06d_ArenaApproach", new Vector3(0f, 3.5f, 114f), new Vector3(40f, 1.0f, 16f), mossDeckMat, bioVeinMat);
            CreateCylinderDeck(decksHost.transform, "Deck_06d_DredgeArena", new Vector3(SelvaVyrWorldData.ArenaCenterX, 3.45f, SelvaVyrWorldData.ArenaCenterZ), SelvaVyrWorldData.ArenaRadius, 1.1f, mossDeckMat, bioVeinMat);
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
            built.PulsingVenomMaterials.Add(lagoonMat);

            var acidPoolMat = _loader.GetOrCreateOrganicMaterial(
                "VioletToxicAcidPool",
                new Color(0.58f, 0.22f, 0.92f, 1f),
                0.08f, 0.94f,
                new Color(0.64f, 0.20f, 0.98f) * 2.0f);
            built.PulsingVenomMaterials.Add(acidPoolMat);

            // Lagoas profundas de veneno bioluminescente sob as pontes de raízes
            CreateGlowSlab(venomHost.transform, "VenomLagoon_01_South", new Vector3(0f, -3.6f, -66f), new Vector3(360f, 0.4f, 36f), lagoonMat);
            CreateGlowSlab(venomHost.transform, "VenomLagoon_02_NorthGorge", new Vector3(0f, -3.4f, 60f), new Vector3(320f, 0.4f, 28f), lagoonMat);
            CreateGlowSlab(venomHost.transform, "VenomBasin_03_DredgeMoat", new Vector3(0f, -3.2f, 152f), new Vector3(240f, 0.4f, 130f), lagoonMat);

            // 4 Cascatas Turquesa Bioluminescentes (assinatura visual da arte loading_selva_vyr.jpg!)
            CreateWaterfallCurtain(venomHost.transform, "BioWaterfall_SW", new Vector3(-66f, 14f, -72f), new Vector3(10f, 38f, 2.4f), 25f, lagoonMat);
            CreateWaterfallCurtain(venomHost.transform, "BioWaterfall_SE", new Vector3(66f, 15f, -70f), new Vector3(10f, 40f, 2.4f), -22f, lagoonMat);
            CreateWaterfallCurtain(venomHost.transform, "BioWaterfall_NW", new Vector3(-64f, 18f, 60f), new Vector3(12f, 44f, 2.6f), 16f, lagoonMat);
            CreateWaterfallCurtain(venomHost.transform, "BioWaterfall_NE", new Vector3(64f, 18f, 62f), new Vector3(12f, 44f, 2.6f), -28f, lagoonMat);

            // 4 Poças Superficiais de Veneno Ácido (dano ambiental ao pisar dentro; seguro fora e nas passarelas!)
            CreateAcidPoolDisc(venomHost.transform, "AcidPool_06a_West", new Vector3(-28f, 0.06f, -134f), 8.2f, acidPoolMat);
            CreateAcidPoolDisc(venomHost.transform, "AcidPool_06a_East", new Vector3(30f, 0.06f, -138f), 8.2f, acidPoolMat);
            CreateAcidPoolDisc(venomHost.transform, "AcidPool_Hub_West", new Vector3(-32f, 1.46f, -24f), 7.2f, acidPoolMat);
            CreateAcidPoolDisc(venomHost.transform, "AcidPool_Hub_East", new Vector3(32f, 1.46f, -22f), 7.2f, acidPoolMat);
        }

        private void BuildColossalCanopySkyAndJellyfish(Transform root, SelvaVyrBuiltWorld built)
        {
            var skyHost = new GameObject("SelvaVyr_CanopySkyAndBioluminescentLife");
            skyHost.transform.SetParent(root, false);

            // Copa cristalina luminosa da Copa-Mãe pairando sobre o horizonte Norte (loading_selva_vyr.jpg!)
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

            var canopyCrown = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
            canopyCrown.name = "ColossalMotherCanopy_LuminousCrown";
            DestroySafe(canopyCrown.GetComponent<Collider>());
            canopyCrown.transform.SetParent(skyHost.transform, false);
            canopyCrown.transform.position = new Vector3(0f, 118f, 214f);
            canopyCrown.transform.localScale = new Vector3(210f, 44f, 165f);
            var cmr = canopyCrown.GetComponent<MeshRenderer>();
            cmr.sharedMaterial = crownMat;
            cmr.shadowCastingMode = ShadowCastingMode.Off;
            cmr.receiveShadows = false;

            // Luas distantes no céu estrelado sobre a Selva de Vyr
            var moonMat = _loader.GetOrCreateOrganicMaterial(
                "VyrSkyMoon", new Color(0.32f, 0.44f, 0.54f, 1f), 0.1f, 0.35f, new Color(0.14f, 0.28f, 0.36f));
            CreateSkyOrb(skyHost.transform, "SkyMoon_Primary", new Vector3(-92f, 182f, 250f), 26f, moonMat);
            CreateSkyOrb(skyHost.transform, "SkyMoon_Secondary", new Vector3(-42f, 198f, 275f), 13f, moonMat);

            // 14 Águas-Vivas Bioluminescentes flutuantes (ícone mágico de loading_selva_vyr.jpg!)
            var jellyBellMat = _loader.GetOrCreateOrganicMaterial(
                "BioJellyfishBell", new Color(0.88f, 0.96f, 0.78f, 1f), 0.1f, 0.92f, new Color(0.88f, 0.95f, 0.62f) * 2.1f);

            for (int i = 0; i < 14; i++)
            {
                float ang = (i / 14f) * Mathf.PI * 2f;
                float rad = 48f + (i % 4) * 34f;
                float h = 22f + (i % 5) * 9f;
                Vector3 basePos = new Vector3(Mathf.Cos(ang) * rad, h, -10f + Mathf.Sin(ang) * rad);

                var jelly = new GameObject($"BioJellyfish_{i + 1:00}");
                jelly.transform.SetParent(skyHost.transform, false);
                jelly.transform.position = basePos;

                var bell = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Sphere);
                bell.name = "Bell";
                DestroySafe(bell.GetComponent<Collider>());
                bell.transform.SetParent(jelly.transform, false);
                bell.transform.localScale = new Vector3(3.6f, 2.2f, 3.6f);
                var bmr = bell.GetComponent<MeshRenderer>();
                bmr.sharedMaterial = jellyBellMat;
                bmr.shadowCastingMode = ShadowCastingMode.Off;

                var tail = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
                tail.name = "Tendrils";
                DestroySafe(tail.GetComponent<Collider>());
                tail.transform.SetParent(jelly.transform, false);
                tail.transform.localPosition = new Vector3(0f, -2.8f, 0f);
                tail.transform.localScale = new Vector3(0.75f, 2.8f, 0.75f);
                var tmr = tail.GetComponent<MeshRenderer>();
                tmr.sharedMaterial = goldenVeinMat;
                tmr.shadowCastingMode = ShadowCastingMode.Off;

                built.FloatingJellyfish.Add((jelly.transform, basePos, i * 0.75f, 2.2f + (i % 3) * 0.8f, 6f + (i % 3) * 2.5f, 0.32f + (i % 4) * 0.08f));
            }
        }

        private static void BuildGoldenPollenAndToxicMistParticles(Transform root)
        {
            // 1. Pólen Dourado & Esporos Esmeralda ascendentes sob a Copa-Mãe
            var pollenGo = new GameObject("Vfx_SelvaVyr_GoldenPollenSpores");
            pollenGo.transform.SetParent(root, false);
            pollenGo.transform.position = new Vector3(0f, 4f, 0f);
            var ps = pollenGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 10.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.56f);
            main.maxParticles = 340;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.88f, 0.36f, 0.92f),
                new Color(0.22f, 0.98f, 0.74f, 0.88f));
            var emission = ps.emission;
            emission.rateOverTime = 44f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(360f, 28f, 360f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);

            var ren = pollenGo.GetComponent<ParticleSystemRenderer>();
            if (ren != null)
            {
                var m = BiomeVisualPolishUtility.CreateSoftParticleMaterial("MAT_SelvaVyr_GoldenPollen", new Color(0.95f, 0.92f, 0.45f, 0.85f), additive: true);
                if (m != null) ren.sharedMaterial = m;
            }

            // 2. Névoa Venenosa Violeta-Esmeralda rente ao solo do pântano
            var mistGo = new GameObject("Vfx_SelvaVyr_LowVenomMist");
            mistGo.transform.SetParent(root, false);
            mistGo.transform.position = new Vector3(0f, 0.8f, -40f);
            var mps = mistGo.AddComponent<ParticleSystem>();
            var mMain = mps.main;
            mMain.loop = true;
            mMain.playOnAwake = true;
            mMain.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            mMain.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
            mMain.startSize = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
            mMain.maxParticles = 160;
            mMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.48f, 0.22f, 0.86f, 0.32f),
                new Color(0.14f, 0.82f, 0.56f, 0.28f));
            var mEm = mps.emission;
            mEm.rateOverTime = 20f;
            var mShape = mps.shape;
            mShape.shapeType = ParticleSystemShapeType.Box;
            mShape.scale = new Vector3(320f, 3.5f, 300f);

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
                        // Cortina de esporos tóxicos violeta-ácido selando a entrada de 06d até abrir a comporta
                        var barrier = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                        barrier.name = "DredgeSporeBarrier_ToxicLock";
                        barrier.transform.SetParent(pop.RootObject.transform, false);
                        barrier.transform.localPosition = new Vector3(0f, 4.6f, 0f);
                        barrier.transform.localScale = new Vector3(30f, 9.2f, 1.4f);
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

        private static void CreateDeckPlate(Transform parent, string name, Vector3 center, Vector3 size, Material deckMat, Material veinMat)
        {
            var plate = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            plate.name = name;
            plate.transform.SetParent(parent, false);
            plate.transform.position = center;
            plate.transform.localScale = size;
            plate.GetComponent<MeshRenderer>().sharedMaterial = deckMat;
            plate.GetComponent<MeshRenderer>().receiveShadows = true;

            var trim = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
            trim.name = name + "_BioVeinTrim";
            DestroySafe(trim.GetComponent<Collider>());
            trim.transform.SetParent(parent, false);
            trim.transform.position = center + new Vector3(0f, size.y * 0.5f + 0.04f, size.z * 0.5f - 0.4f);
            trim.transform.localScale = new Vector3(size.x, 0.08f, 0.72f);
            trim.GetComponent<MeshRenderer>().sharedMaterial = veinMat;
        }

        private static void CreateCylinderDeck(Transform parent, string name, Vector3 center, float radius, float height, Material deckMat, Material veinMat)
        {
            var cyl = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            cyl.name = name;
            cyl.transform.SetParent(parent, false);
            cyl.transform.position = center;
            cyl.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            cyl.GetComponent<MeshRenderer>().sharedMaterial = deckMat;
            cyl.GetComponent<MeshRenderer>().receiveShadows = true;

            var rim = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            rim.name = name + "_BioRim";
            DestroySafe(rim.GetComponent<Collider>());
            rim.transform.SetParent(parent, false);
            rim.transform.position = center - new Vector3(0f, 0.05f, 0f);
            rim.transform.localScale = new Vector3(radius * 2.03f, height * 0.48f, radius * 2.03f);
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
            deck.transform.localScale = new Vector3(width, 1.0f, len + 1.6f);
            deck.GetComponent<MeshRenderer>().sharedMaterial = deckMat;

            for (int side = -1; side <= 1; side += 2)
            {
                var rail = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cube);
                rail.name = $"{name}_RootRail{(side < 0 ? "L" : "R")}";
                DestroySafe(rail.GetComponent<Collider>());
                rail.transform.SetParent(deck.transform, false);
                rail.transform.localPosition = new Vector3(side * 0.48f, 0.95f, 0f);
                rail.transform.localScale = new Vector3(0.036f, 1.15f, 1.0f);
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
