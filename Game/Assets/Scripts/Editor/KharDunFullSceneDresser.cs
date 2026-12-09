using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Montador AAA Completo (Etapas 3 a 11) da Trilogia de Khar-Dûn (1ª Fase · Desktop PC 60 FPS):
    /// - Scene_KharDun_CenarioA.unity (A Cratera da Nave · 72×44)
    /// - Scene_KharDun_CenarioB.unity (A Caverna dos 4 Pilares · 48×32)
    /// - Scene_KharDun_CenarioC.unity (Cidade do Koor & Covil do Colosso Subterrâneo · 60×44)
    ///
    /// Regras oficiais aplicadas 100%:
    /// - Chão andável em malhas mescladas estáticas por (Tipo, Elevação) com textura real de pedra do cave_floor_tile_flat_01 (UV planar em tiling + normal map + decals de rachadura/poeira de ferro).
    /// - Peças 3D detalhadas (sem _shaded, otimizadas para 1.000–3.000 tris nos props repetidos) nas bordas, penhascos, arenas, nave, arco, pilares, ponte, cristais, monstros e O Anão.
    /// - SEM FOGO em Khar-Dûn: toda luz vem de cristais (âmbar quente / ciano frio / violeta do portal) + núcleo partido da nave + fenda de magma no Cenário C.
    /// - Otimização Desktop 60 FPS: Static batching + Occluder/Occludee + GPU Instancing (enableInstancing = true) + LODGroup + sombras em tempo real na luz direcional.
    /// - Captura automática dos prints de cima e câmeras táticas 3/4 (38°) de todos os cenários!
    /// </summary>
    public static partial class KharDunFullSceneDresser
    {
        public const string ModelsRoot = "Assets/Resources/Models/KharDun";
        public const string TexturesRoot = "Assets/Resources/Textures/KharDun";
        public const string MaterialsRoot = "Assets/Resources/Materials/KharDun";
        public const string MeshesRoot = "Assets/Resources/Meshes/KharDun";
        public const string RendersOutDir = "D:/Planet Discover/BlenderSource/Renders/khardun_final_scenes";

        private static readonly StaticEditorFlags StaticEnvFlags =
            StaticEditorFlags.ContributeGI |
            StaticEditorFlags.ReflectionProbeStatic;

        [MenuItem("Planet Discover/Khar-Dûn/3-11. Montar TODOS os 3 Mapas 3D AAA (Cenários A, B e C) + Prints")]
        public static void DressAllThreeKharDunScenesMenu()
        {
            DressAllThreeKharDunScenesInternal();
        }

        public static void DressAllThreeKharDunScenesBatch()
        {
            DressAllThreeKharDunScenesInternal();
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        [MenuItem("Planet Discover/Khar-Dûn/3A. Reconstruir Apenas Scene_KharDun_CenarioA (AAA Fix) + Prints")]
        public static void DressCenarioAOnlyMenu()
        {
            DressCenarioAOnlyInternal();
        }

        public static void DressCenarioABatch()
        {
            DressCenarioAOnlyInternal();
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        public static void DressCenarioAOnlyInternal()
        {
            Directory.CreateDirectory(RendersOutDir);
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Resources", "Materials", "KharDun"));
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Resources", "Meshes", "KharDun"));
            ConfigureNormalMapImporters();

            var lib = new AssetLib();
            DressCenarioA(lib);
            EnsureScenesInBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[KharDunFullSceneDresser] Scene_KharDun_CenarioA AAA reconstruída e salva com prints!");
        }

        [MenuItem("Planet Discover/Khar-Dûn/3B. Reconstruir Apenas Cenários B e C (AAA Fix) + Prints")]
        public static void DressCenarioBAndCMenu()
        {
            DressCenarioBAndCInternal();
        }

        public static void DressCenarioBAndCBatch()
        {
            DressCenarioBAndCInternal();
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        public static void DressCenarioBAndCInternal()
        {
            Directory.CreateDirectory(RendersOutDir);
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Resources", "Materials", "KharDun"));
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Resources", "Meshes", "KharDun"));
            ConfigureNormalMapImporters();

            var lib = new AssetLib();
            DressCenarioB(lib);
            DressCenarioC(lib);
            EnsureScenesInBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[KharDunFullSceneDresser] Scene_KharDun_CenarioB e Scene_KharDun_CenarioC AAA reconstruídas e salvas com prints!");
        }

        public static void DressAllThreeKharDunScenesInternal()
        {
            Directory.CreateDirectory(RendersOutDir);
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Resources", "Materials", "KharDun"));
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Resources", "Meshes", "KharDun"));
            ConfigureNormalMapImporters();

            var lib = new AssetLib();
            DressCenarioA(lib);
            DressCenarioB(lib);
            DressCenarioC(lib);
            EnsureScenesInBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[KharDunFullSceneDresser] Todas as 3 cenas AAA (A, B e C) montadas com Base Plug & Play, BuildSettings e prints capturados!");
        }

        public static void EnsureScenesInBuildSettings()
        {
            string[] requiredPaths =
            {
                KharDunCenarioABuilder.ScenePath,
                KharDunCenarioBBuilder.ScenePath,
                KharDunCenarioCBuilder.ScenePath
            };

            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool changed = false;
            foreach (string path in requiredPaths)
            {
                int idx = list.FindIndex(s => string.Equals(s.path, path, StringComparison.OrdinalIgnoreCase));
                if (idx < 0)
                {
                    list.Add(new EditorBuildSettingsScene(path, true));
                    changed = true;
                }
                else if (!list[idx].enabled)
                {
                    list[idx].enabled = true;
                    changed = true;
                }
            }
            if (changed)
                EditorBuildSettings.scenes = list.ToArray();
        }

        private static void ConfigureNormalMapImporters()
        {
            if (!Directory.Exists(Path.Combine(Application.dataPath, "Resources", "Textures", "KharDun")))
                return;

            string[] files = Directory.GetFiles(Path.Combine(Application.dataPath, "Resources", "Textures", "KharDun"), "*_normal.png");
            foreach (string full in files)
            {
                string rel = "Assets" + full.Substring(Application.dataPath.Length).Replace('\\', '/');
                var imp = AssetImporter.GetAtPath(rel) as TextureImporter;
                if (imp != null && imp.textureType != TextureImporterType.NormalMap)
                {
                    imp.textureType = TextureImporterType.NormalMap;
                    imp.SaveAndReimport();
                }
            }
        }

        // =========================================================================
        // CENÁRIO A — A CRATERA DA NAVE (72×44 · 115,2m × 70,4m · Lv. 1–3)
        // =========================================================================
        private static void DressCenarioA(AssetLib lib)
        {
            var grid = KharDunCenarioAGridData.Build();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var rootEnv = new GameObject("00_Lighting_Camera_PostFX");
            var rootFloor = new GameObject("01_Terrain_TiledStone_72x44");
            var rootCliffs = new GameObject("02_Cliffs_Walls_And_Rocks");
            var rootWest = new GameObject("03_CrashedShip_Camp_Wreckage");
            var rootArenas = new GameObject("04_Arenas_Crystals_Lanterns_Cover");
            var rootEast = new GameObject("05_CaveEntrance_And_ValeriusKorr");
            var rootSockets = new GameObject("06_Gameplay_Sockets_And_Triggers");

            // Clima: noite estrelada vulcânica de alto contraste (leitura AAA do herói, nave e basalto — SEM FOGO!)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.28f, 0.34f, 0.44f);
            RenderSettings.ambientEquatorColor = new Color(0.24f, 0.21f, 0.22f);
            RenderSettings.ambientGroundColor = new Color(0.11f, 0.10f, 0.12f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.065f, 0.088f, 0.140f);
            RenderSettings.fogDensity = 0.0024f;

            // Luz direcional lunar/ferrugem equilibrada com sombras suaves em tempo real (Desktop)
            CreateDirectionalLight(rootEnv.transform, "DirectionalLight_RustNight",
                new Vector3(46f, -38f, 0f), new Color(0.96f, 0.86f, 0.76f), 1.25f, true);
            // Rim light frio (céu estrelado metálico) para silhueta nítida de personagem, nave e inimigos
            CreateDirectionalLight(rootEnv.transform, "DirectionalLight_NightFill",
                new Vector3(54f, 142f, 0f), new Color(0.46f, 0.66f, 0.92f), 0.48f, false);

            CreatePostProcessVolume(rootEnv.transform, bloomIntensity: 0.22f, bloomThreshold: 1.38f, vignetteIntensity: 0.18f);

            Vector3 spawnPos = WorldPosA(grid, 11, 21);
            var mainCam = CreateTacticalCamera(rootEnv.transform, spawnPos, 24f, 38f, new Color(0.075f, 0.105f, 0.175f, 1f));
            var runtimeCtrlA = rootEnv.AddComponent<KharDunSceneRuntimeController>();
            runtimeCtrlA.SceneKind = KharDunSceneKind.CenarioA_CrateraDaNave;
            runtimeCtrlA.MinEnemyLevel = KharDunCenarioAGridData.CenarioAMinEnemyLevel;
            runtimeCtrlA.MaxEnemyLevel = KharDunCenarioAGridData.CenarioAMaxEnemyLevel;
            runtimeCtrlA.HasFirstPartnerInParty = false;
            runtimeCtrlA.TacticalCamera = mainCam;
            runtimeCtrlA.CameraFocusPoint = spawnPos;

            // 0. Horizonte vulcânico contínuo abaixo do mapa (elimina 100% recortes pretos de vazio ao redor!)
            CreateVolcanicHorizonSkirt(
                rootFloor.transform,
                "KharDun_HorizonBedrock_Skirt",
                new Vector3(KharDunCenarioAGridData.Width * KharDunCenarioAGridData.TileSizeMeters * 0.5f, -3.2f,
                            KharDunCenarioAGridData.Height * KharDunCenarioAGridData.TileSizeMeters * 0.5f),
                420f,
                lib.GetTiledStoneFloorMaterial("CenA_HorizonBedrock", new Color(0.24f, 0.26f, 0.30f), 0.14f));

            // 1. Chão texturizado PBR contínuo (sem emendas e sem quads opacos flutuando!)
            var floorBatches = new Dictionary<(KharDunTileKind kind, int elev), List<(int x, int y)>>();
            for (int x = 0; x < KharDunCenarioAGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioAGridData.Height; y++)
            {
                var k = (grid.Kinds[x, y], grid.ElevationSteps[x, y]);
                if (!floorBatches.TryGetValue(k, out var list))
                    floorBatches[k] = list = new List<(int, int)>();
                list.Add((x, y));
            }

            foreach (var kv in floorBatches)
            {
                var kind = kv.Key.kind;
                int elev = kv.Key.elev;
                Color tint = ResolveCenarioAFloorTint(kind, elev);
                bool isCliff = kind == KharDunTileKind.CliffRock;
                Material mat = lib.GetTiledStoneFloorMaterial($"CenA_{kind}_{elev}", tint, isCliff ? 0.16f : 0.26f);
                Transform parent = isCliff ? rootCliffs.transform : rootFloor.transform;
                BuildPlanarTiledBlockMesh(
                    $"TerrainA_{kind}_Lv{elev}",
                    parent,
                    kv.Value,
                    KharDunCenarioAGridData.Width,
                    KharDunCenarioAGridData.Height,
                    KharDunCenarioAGridData.TileSizeMeters,
                    KharDunCenarioAGridData.HeightStepMeters,
                    elev,
                    -3.3f,
                    mat,
                    isCliff);
            }

            // 2. Bordas de penhascos e massas de rocha 3D (basalto, rochas, estalagmites — 1.000..3.000 tris, instanciados!)
            var rng = new System.Random(101);
            for (int x = 1; x < KharDunCenarioAGridData.Width - 1; x += 2)
            for (int y = 1; y < KharDunCenarioAGridData.Height - 1; y += 2)
            {
                if (grid.Kinds[x, y] != KharDunTileKind.CliffRock) continue;
                if (x >= KharDunCenarioAGridData.MeditationHillMinX && x <= KharDunCenarioAGridData.MeditationHillMaxX &&
                    y >= KharDunCenarioAGridData.MeditationHillMinY && y <= KharDunCenarioAGridData.MeditationHillMaxY)
                    continue; // Morro da Meditação: rochas próprias em runtime (ValeriusMeditationHill)
                bool touchesWalkable =
                    grid.Walkable[x - 1, y] || grid.Walkable[x + 1, y] ||
                    grid.Walkable[x, y - 1] || grid.Walkable[x, y + 1];
                if (!touchesWalkable) continue;
                if (rng.NextDouble() > 0.42) continue;

                Vector3 p = WorldPosA(grid, x, y);
                p.y -= 0.45f;
                int pick = rng.Next(0, 4);
                string asset = pick == 0 ? "prop_basalt_columns"
                    : pick == 1 ? "prop_rock_cluster"
                    : pick == 2 ? "prop_cliff_ledge_block"
                    : "prop_stalagmite_a";
                float h = (float)(2.4 + rng.NextDouble() * 2.2);
                lib.SpawnProp(asset, rootCliffs.transform, p, rng.Next(0, 4) * 90f, h, isStatic: true, addLod: true);
            }

            // (Decals opacos Decal_IronDust removidos — antes criavam 45 quadrados chapados opacos flutuando 3cm acima do chão!)

            // 4. Sockets oficiais da Seção 3 + Peças 3D reais + Luzes de Cristal (SEM FOGO!)
            foreach (var s in grid.Sockets)
            {
                Vector3 pos = WorldPosA(grid, s.GridX, s.GridY);
                var sockGo = new GameObject(s.Name);
                sockGo.transform.SetParent(rootSockets.transform, false);
                sockGo.transform.position = pos;
                sockGo.transform.rotation = Quaternion.Euler(0f, s.YawDegrees, 0f);

                switch (s.Category)
                {
                    case KharDunSocketCategory.CrashedShip:
                    {
                        // Aplica inclinação de queda ANTES do aterramento (evita enterrar metade da nave no solo!)
                        lib.SpawnProp(
                            "crashed_ship_anu",
                            rootWest.transform,
                            pos,
                            s.YawDegrees,
                            targetHeight: 7.4f,
                            isStatic: true,
                            addLod: true,
                            emission: null,
                            customRotation: Quaternion.Euler(9f, s.YawDegrees, -13f),
                            groundOffsetY: -0.35f);
                        // Núcleo de cristal partido brilhando (âmbar calibrado, SEM FOGO!)
                        CreateCrystalPointLight(rootWest.transform, "Light_ShipCrackedCore_Amber", pos + new Vector3(1.5f, 3.2f, -0.8f), new Color(1.0f, 0.70f, 0.34f), 16f, 5.2f);
                        lib.SpawnProp("prop_crystal_cluster", rootWest.transform, pos + new Vector3(3.2f, 0f, -2.5f), 25f, 2.2f, true, true, new Color(1.0f, 0.68f, 0.26f) * 1.1f);
                        break;
                    }
                    case KharDunSocketCategory.CampProp:
                    {
                        if (s.Name == "Socket_Camp_Hearth")
                        {
                            // Fogueira de CRISTAIS (sem fogo!)
                            lib.SpawnProp("prop_crystal_cluster", rootWest.transform, pos, 0f, 1.85f, true, true, new Color(1.0f, 0.68f, 0.24f) * 1.35f);
                            CreateCrystalPointLight(rootWest.transform, "Light_CampCrystalHearth", pos + Vector3.up * 2.1f, new Color(1.0f, 0.72f, 0.34f), 15f, 4.8f);
                        }
                        else if (s.Name == "Socket_Camp_Shelter")
                        {
                            lib.SpawnPlugAndPlaySlot("camp_shelter_khardun", rootWest.transform, pos, s.YawDegrees, 2.5f, new Vector3(4.2f, 2.5f, 3.2f), new Color(0.46f, 0.42f, 0.38f), true);
                            lib.SpawnProp("prop_crystal_lantern", rootWest.transform, pos + new Vector3(2.8f, 0f, 1.2f), 40f, 2.3f, true, true, new Color(1.0f, 0.74f, 0.34f) * 1.2f);
                        }
                        else
                        {
                            lib.SpawnPlugAndPlaySlot("camp_supplies_khardun", rootWest.transform, pos, s.YawDegrees, 1.25f, new Vector3(2.4f, 1.2f, 1.8f), new Color(0.44f, 0.48f, 0.50f), true);
                        }
                        break;
                    }
                    case KharDunSocketCategory.Wreckage:
                    {
                        // Destroços da nave ANU variados (alterna Mastro de Sensor, Caixas ANU, Escotilha e Basalto/Cristais — sem 8 discos iguais!)
                        string debrisKey = !string.IsNullOrEmpty(s.SuggestedEnemyAssetId) ? s.SuggestedEnemyAssetId : null;
                        if (string.IsNullOrEmpty(debrisKey) || AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/{debrisKey}.fbx") == null)
                        {
                            int idx = 0;
                            if (s.Name.Length >= 2) int.TryParse(s.Name.Substring(s.Name.Length - 2), out idx);
                            int slotMod = Math.Abs(idx) % 4;
                            debrisKey = slotMod == 1 ? "wreckage_debris_04"
                                : (slotMod == 2 ? "camp_supplies_khardun"
                                : (slotMod == 3 ? "wreckage_debris_03"
                                : "prop_basalt_columns"));
                        }
                        float h = debrisKey == "wreckage_debris_03" ? 0.52f
                            : (debrisKey == "wreckage_debris_04" ? 2.45f
                            : (debrisKey == "camp_supplies_khardun" ? 1.15f : 1.75f));
                        lib.SpawnPlugAndPlaySlot(debrisKey, rootWest.transform, pos, s.YawDegrees, h, new Vector3(2.5f, 1.35f, 1.9f), new Color(0.38f, 0.35f, 0.34f), true);
                        break;
                    }
                    case KharDunSocketCategory.EncounterEnemy:
                    {
                        string asset = !string.IsNullOrEmpty(s.SuggestedEnemyAssetId) ? s.SuggestedEnemyAssetId : "khardun_scout_weak";
                        float h = asset.Contains("monster") ? 1.65f : 1.95f;
                        lib.SpawnProp(asset, rootArenas.transform, pos, s.YawDegrees, h, isStatic: false, addLod: false);
                        break;
                    }
                    case KharDunSocketCategory.MiniBoss:
                    {
                        string asset = !string.IsNullOrEmpty(s.SuggestedEnemyAssetId) ? s.SuggestedEnemyAssetId : "khardun_scout_strong";
                        // Mini-chefe maior e com brilho de cristal (Seção 3.6)
                        lib.SpawnProp(asset, rootArenas.transform, pos, s.YawDegrees, 2.75f, isStatic: false, addLod: false, new Color(0.95f, 0.38f, 0.22f) * 0.55f);
                        CreateCrystalPointLight(rootArenas.transform, $"Light_{s.Name}", pos + Vector3.up * 3.4f, new Color(1.0f, 0.52f, 0.26f), 15f, 4.6f);
                        break;
                    }
                    case KharDunSocketCategory.Chest:
                    {
                        lib.SpawnPlugAndPlaySlot("treasure_chest_anu", rootArenas.transform, pos, s.YawDegrees, PlanetDiscover.Presentation.TreasureChestModelFit.CommonClosedHeightMeters, new Vector3(2.3f, 1.85f, 1.85f), new Color(0.82f, 0.66f, 0.22f), true);
                        lib.SpawnProp("prop_crystal_lantern", rootArenas.transform, pos + new Vector3(1.6f, 0f, 0.8f), 0f, 2.1f, true, true, new Color(1.0f, 0.78f, 0.34f) * 1.1f);
                        CreateCrystalPointLight(rootArenas.transform, $"Light_{s.Name}", pos + Vector3.up * 2.2f, new Color(1.0f, 0.80f, 0.36f), 12f, 3.6f);
                        break;
                    }
                    case KharDunSocketCategory.Checkpoint:
                    {
                        var monoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CheckpointMonolithBaker.PrefabPath);
                        if (monoPrefab != null)
                        {
                            var mono = (GameObject)PrefabUtility.InstantiatePrefab(monoPrefab, sockGo.transform);
                            mono.name = CheckpointMonolithVisual.InstanceName;
                            mono.transform.localPosition = new Vector3(0f, -0.04f, 0f);
                            mono.transform.localRotation = Quaternion.identity;
                        }
                        else
                        {
                            lib.SpawnProp("base_checkpoint_anu", rootArenas.transform, pos, s.YawDegrees, 0.9f, true, true, new Color(0.22f, 0.85f, 1.0f) * 0.9f);
                        }
                        CreateCrystalPointLight(rootArenas.transform, $"Light_{s.Name}", pos + Vector3.up * 2.8f, new Color(0.28f, 0.88f, 1.0f), 15f, 4.8f);
                        break;
                    }
                    case KharDunSocketCategory.CaveEntrance:
                    {
                        lib.SpawnProp("cave_entrance_arch_khardun", rootEast.transform, pos, s.YawDegrees, 9.2f, true, true);
                        lib.SpawnProp("prop_crystal_cluster", rootEast.transform, pos + new Vector3(-2.4f, 0f, 3.6f), 20f, 2.4f, true, true, new Color(0.68f, 0.14f, 1.0f) * 1.45f);
                        lib.SpawnProp("prop_crystal_cluster", rootEast.transform, pos + new Vector3(-2.4f, 0f, -3.6f), 140f, 2.4f, true, true, new Color(1.0f, 0.10f, 0.24f) * 1.45f);
                        CreateCrystalPointLight(rootEast.transform, "Light_CaveEntrance_NeonPurple", pos + new Vector3(-1.5f, 3.2f, 0.6f), new Color(0.68f, 0.10f, 1.0f), 26f, 28f);
                        CreateCrystalPointLight(rootEast.transform, "Light_CaveEntrance_NeonRed", pos + new Vector3(-1.2f, 2.1f, -0.7f), new Color(1.0f, 0.08f, 0.22f), 24f, 24f);
                        break;
                    }
                    case KharDunSocketCategory.CaveTrigger:
                    {
                        var box = sockGo.AddComponent<BoxCollider>();
                        box.isTrigger = true;
                        box.size = new Vector3(4.8f, 5.2f, 7.2f);
                        box.center = new Vector3(0f, 2.6f, 0f);
                        break;
                    }
                    case KharDunSocketCategory.PersonagemLeste:
                    {
                        // Valerius Korr (modelo 3D oficial + campo de espadas cravadas na rocha!)
                        lib.SpawnExactAsset("Assets/Resources/Models/Characters/Legendaries/Legendary_02_ValeriusKorr.fbx",
                            "NPC_ValeriusKorr_Leste", rootEast.transform, pos, s.YawDegrees, 2.05f);
                        lib.SpawnProp("prop_sword_rock_a", rootEast.transform, pos + new Vector3(-2.6f, 0f, 2.2f), 25f, 2.2f, true, true);
                        lib.SpawnProp("prop_sword_rock_b", rootEast.transform, pos + new Vector3(2.4f, 0f, -2.0f), -45f, 1.9f, true, true);
                        CreateCrystalPointLight(rootEast.transform, "Light_ValeriusKorr_Spot", pos + Vector3.up * 3.0f, new Color(1.0f, 0.78f, 0.44f), 14f, 4.4f);
                        break;
                    }
                    case KharDunSocketCategory.PlayerSpawn:
                    {
                        lib.SpawnExactAsset("Assets/Resources/Models/Characters/Hero_Male_Base.fbx",
                            "Preview_Hero_Spawn", rootWest.transform, pos, s.YawDegrees, 1.82f);
                        break;
                    }
                }
            }

            // 5. Iluminação tática & cobertura nas 7 arenas comuns (cristais ciano/âmbar calibrados — sem estouro laranja!)
            (int gx, int gy, bool warm)[] arenaLights =
            {
                (20, 7, false), (38, 5, true),   // Norte: C1, MiniBoss C
                (24, 20, true), (34, 20, false), (43, 20, true), (52, 20, true), // Meio: M1, M2, M3, MiniBoss M
                (18, 31, false), (29, 38, true), (39, 38, false), (53, 38, true), // Sul: B1, B2, B3, MiniBoss B
                (14, 21, true)  // Bifurcação (Junção já possui o Monólito de Checkpoint oficial!)
            };
            for (int i = 0; i < arenaLights.Length; i++)
            {
                var (gx, gy, warm) = arenaLights[i];
                Vector3 ap = WorldPosA(grid, gx, gy);
                Color c = warm ? new Color(1.0f, 0.72f, 0.36f) : new Color(0.32f, 0.88f, 1.0f);
                CreateCrystalPointLight(rootArenas.transform, $"Light_Arena_{i:00}", ap + Vector3.up * 3.6f, c, 14.5f, 3.8f);

                Vector3 crystalPos = ap + new Vector3(3.6f, 0f, -2.6f);
                Vector3 rockPos = ap + new Vector3(-3.8f, 0f, 2.4f);

                bool IsClearOfSockets(Vector3 candidate, float minDist)
                {
                    float minSq = minDist * minDist;
                    for (int si = 0; si < grid.Sockets.Count; si++)
                    {
                        Vector3 sp = WorldPosA(grid, grid.Sockets[si].GridX, grid.Sockets[si].GridY);
                        float dx = candidate.x - sp.x;
                        float dz = candidate.z - sp.z;
                        if (dx * dx + dz * dz < minSq) return false;
                    }
                    return true;
                }

                if (IsClearOfSockets(crystalPos, 3.0f))
                {
                    lib.SpawnProp(i % 2 == 0 ? "prop_crystal_lantern" : "prop_crystal_cluster",
                        rootArenas.transform, crystalPos, i * 47f, 2.1f, true, true, c * 1.15f);
                }
                if (IsClearOfSockets(rockPos, 3.6f))
                {
                    lib.SpawnProp("prop_rock_cluster", rootArenas.transform, rockPos, i * 63f, 1.35f, true, true);
                }
            }

            ApplyPhase1EnvironmentSafe(KharDunPhase1EnvironmentPass.Cenario.A);
            SaveSceneSafe(scene, KharDunCenarioABuilder.ScenePath);

            // Prints solicitados na Seção 8.11: vista de cima, acampamento/nave, arena central, entrada da caverna!
            CaptureTopDown(KharDunCenarioAGridData.Width * 1.6f, KharDunCenarioAGridData.Height * 1.6f, 1920, 1200,
                Path.Combine(RendersOutDir, "cenarioA_01_topdown.png"), new Color(0.05f, 0.03f, 0.04f, 1f));
            CaptureTacticalView(mainCam, WorldPosA(grid, 9, 21), 22f, 36f, -35f, Path.Combine(RendersOutDir, "cenarioA_02_ship_and_camp.png"));
            CaptureTacticalView(mainCam, WorldPosA(grid, 34, 20), 21f, 38f, -45f, Path.Combine(RendersOutDir, "cenarioA_03_arena_mid.png"));
            CaptureTacticalView(mainCam, WorldPosA(grid, 65, 18), 24f, 36f, -125f, Path.Combine(RendersOutDir, "cenarioA_04_cave_and_korr.png"));
            Debug.Log("[KharDunFullSceneDresser] Cenário A 3D AAA salvo + 4 prints capturados!");
        }

        // =========================================================================
        // CENÁRIO B — A CAVERNA DOS 4 PILARES (48×32 · 76,8m × 51,2m · Puro Puzzle)
        // =========================================================================
        private static void DressCenarioB(AssetLib lib)
        {
            var grid = KharDunCenarioBGridData.Build();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var rootEnv = new GameObject("00_Lighting_Camera_PostFX");
            var rootFloor = new GameObject("01_Cavern_TiledStone_48x32");
            var rootWalls = new GameObject("02_CavernWalls_Abyss_Rocks");
            var rootPuzzle = new GameObject("03_FourPillars_Bridge_Crystal_Portal");
            var rootActors = new GameObject("04_Enemies_And_Party");
            var rootSockets = new GameObject("05_Gameplay_Sockets_And_Triggers");

            // Energia Escura (Dark Eternal Abyss AAA): caverna índigo-obsidiana dramática com contraste ciano/dourado nítido (NUNCA breu ilegível!)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.22f, 0.28f, 0.42f);
            RenderSettings.ambientEquatorColor = new Color(0.15f, 0.19f, 0.30f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.10f, 0.16f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.038f, 0.055f, 0.105f);
            RenderSettings.fogDensity = 0.0036f;

            CreateDirectionalLight(rootEnv.transform, "DirectionalLight_CavernTop",
                new Vector3(52f, -36f, 0f), new Color(0.70f, 0.84f, 1.0f), 1.12f, true);
            CreateDirectionalLight(rootEnv.transform, "DirectionalLight_CavernGoldRim",
                new Vector3(50f, 145f, 0f), new Color(0.95f, 0.78f, 0.48f), 0.44f, false);
            CreatePostProcessVolume(rootEnv.transform, bloomIntensity: 0.30f, bloomThreshold: 1.28f, vignetteIntensity: 0.24f, darkCavernGrading: true);

            Vector3 spawnPos = WorldPosB(grid, 40, 15);
            var mainCam = CreateTacticalCamera(rootEnv.transform, WorldPosB(grid, 22, 15), 28f, 38f, new Color(0.030f, 0.045f, 0.090f, 1f));
            var runtimeCtrlB = rootEnv.AddComponent<KharDunSceneRuntimeController>();
            runtimeCtrlB.SceneKind = KharDunSceneKind.CenarioB_CavernaDos4Pilares;
            runtimeCtrlB.MinEnemyLevel = KharDunCenarioBGridData.MinEnemyLevel;
            runtimeCtrlB.MaxEnemyLevel = KharDunCenarioBGridData.MaxEnemyLevel;
            runtimeCtrlB.HasFirstPartnerInParty = true;
            runtimeCtrlB.TacticalCamera = mainCam;
            runtimeCtrlB.CameraFocusPoint = spawnPos;

            // 0. Saia profunda de basalto abissal abaixo do precipício e bordas (ZERO buracos pretos de vazio!)
            CreateVolcanicHorizonSkirt(
                rootFloor.transform,
                "KharDun_CenB_AbyssBedrock_Skirt",
                new Vector3(KharDunCenarioBGridData.Width * KharDunCenarioBGridData.TileSizeMeters * 0.5f, -4.6f,
                            KharDunCenarioBGridData.Height * KharDunCenarioBGridData.TileSizeMeters * 0.5f),
                420f,
                lib.GetTiledStoneFloorMaterial("CenB_AbyssBedrock", new Color(0.11f, 0.15f, 0.26f), 0.14f));

            // 1. Chão & Precipício & Paredes em malhas contínuas 2K PBR (basalto com veios cristalinos)
            var batches = new Dictionary<(KharDunCenarioBTileKind kind, int elev), List<(int x, int y)>>();
            for (int x = 0; x < KharDunCenarioBGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioBGridData.Height; y++)
            {
                var k = (grid.Kinds[x, y], grid.ElevationSteps[x, y]);
                if (!batches.TryGetValue(k, out var list))
                    batches[k] = list = new List<(int, int)>();
                list.Add((x, y));
            }

            foreach (var kv in batches)
            {
                var kind = kv.Key.kind;
                int elev = kv.Key.elev;
                if (kind == KharDunCenarioBTileKind.CrystalBridge)
                    continue; // A ponte usa o modelo 3D cavern_crystal_bridge.fbx alinhado rente ao piso andável!

                Color tint = ResolveCenarioBFloorTint(kind, elev);
                bool isWallOrAbyss = kind == KharDunCenarioBTileKind.CavernWall || kind == KharDunCenarioBTileKind.AbyssPrecipice;
                Material mat = lib.GetTiledStoneFloorMaterial($"CenB_{kind}_{elev}", tint, kind == KharDunCenarioBTileKind.AbyssPrecipice ? 0.10f : 0.28f);
                BuildPlanarTiledBlockMesh(
                    $"CavB_{kind}_Lv{elev}",
                    isWallOrAbyss ? rootWalls.transform : rootFloor.transform,
                    kv.Value,
                    KharDunCenarioBGridData.Width,
                    KharDunCenarioBGridData.Height,
                    KharDunCenarioBGridData.TileSizeMeters,
                    KharDunCenarioBGridData.HeightStepMeters,
                    elev,
                    -4.5f,
                    mat,
                    isWallOrAbyss);
            }

            // 2. Estalagmites, colunas de basalto e cogumelos bioluminescentes nas bordas da caverna
            var rng = new System.Random(202);
            for (int x = 1; x < KharDunCenarioBGridData.Width - 1; x += 2)
            for (int y = 1; y < KharDunCenarioBGridData.Height - 1; y += 2)
            {
                if (grid.Kinds[x, y] != KharDunCenarioBTileKind.CavernWall) continue;
                bool nearRing = grid.WalkableBase[x - 1, y] || grid.WalkableBase[x + 1, y] || grid.WalkableBase[x, y - 1] || grid.WalkableBase[x, y + 1];
                if (!nearRing || rng.NextDouble() > 0.48) continue;
                Vector3 wp = WorldPosB(grid, x, y);
                wp.y -= 0.4f;
                int pick = rng.Next(0, 4);
                string asset = pick == 0 ? "prop_stalagmite_a"
                    : pick == 1 ? "prop_stalagmite_b"
                    : pick == 2 ? "prop_basalt_columns"
                    : "prop_cave_mushrooms";
                float h = asset == "prop_cave_mushrooms" ? 1.5f : (float)(2.6 + rng.NextDouble() * 2.0);
                Color? em = asset == "prop_cave_mushrooms" ? new Color(0.28f, 0.86f, 1.0f) * 0.95f : (Color?)null;
                lib.SpawnProp(asset, rootWalls.transform, wp, rng.Next(0, 4) * 90f, h, true, true, em);
            }

            // 3. Sockets oficiais do Cenário B + Modelos 3D reais (4 Pilares, Placa, Ponte de Cristal rente ao abismo, Cristal Flutuante, Portal Oculto!)
            foreach (var s in grid.Sockets)
            {
                Vector3 pos = WorldPosB(grid, s.GridX, s.GridY);
                var sockGo = new GameObject(s.Name);
                sockGo.transform.SetParent(rootSockets.transform, false);
                sockGo.transform.position = pos;
                sockGo.transform.rotation = Quaternion.Euler(0f, s.YawDegrees, 0f);

                switch (s.Category)
                {
                    case KharDunCenarioBSocketCategory.EntryStairs:
                        lib.SpawnProp("prop_stone_stairs", rootPuzzle.transform, pos, s.YawDegrees, 2.2f, true, true);
                        lib.SpawnProp("prop_mine_support_arch", rootPuzzle.transform, WorldPosBAtWorldXZ(grid, pos.x - 2.5f, pos.z), 90f, 4.6f, true, true);
                        CreateCrystalPointLight(rootPuzzle.transform, "Light_EntryStairs", pos + Vector3.up * 3.6f, new Color(1.0f, 0.72f, 0.34f), 22f, 9.0f);
                        break;

                    case KharDunCenarioBSocketCategory.InscriptionTablet:
                        lib.SpawnProp("floor_inscription_tablet", rootPuzzle.transform, pos, s.YawDegrees, 0.38f, true, true, new Color(0.32f, 0.90f, 1.0f) * 0.65f);
                        CreateCrystalPointLight(rootPuzzle.transform, "Light_TabletRunes", pos + Vector3.up * 2.8f, new Color(0.35f, 0.92f, 1.0f), 18f, 7.8f);
                        break;

                    case KharDunCenarioBSocketCategory.PuzzlePillar:
                        lib.SpawnProp("cavern_light_pillar_4sides", rootPuzzle.transform, pos, s.YawDegrees, 4.6f, false, true, new Color(1.0f, 0.86f, 0.36f) * 0.80f);
                        if (KharDunSceneRuntimeController.TryResolveCenarioBCrystalCornerPosition(s.Name, out Vector3 cornerPos, out float cornerYaw))
                            lib.SpawnProp("prop_crystal_cluster", rootPuzzle.transform, WorldPosBAtWorldXZ(grid, cornerPos.x, cornerPos.z), cornerYaw, 1.25f, true, true, new Color(0.30f, 0.92f, 1.0f) * 0.95f);
                        CreateCrystalPointLight(rootPuzzle.transform, $"Light_{s.Name}", pos + Vector3.up * 3.8f, new Color(1.0f, 0.86f, 0.38f), 26f, 11.5f);
                        break;

                    case KharDunCenarioBSocketCategory.CrystalBridge:
                    {
                        // Alinha a ponte de cristal RENTE aos dois lados do precipício (x=28 Ilha Central <-> x=32 Praça da Placa, elev=1 = 0.45m!)
                        float deckWalkY = grid.GetWorldYAt(s.GridX, s.GridY);
                        Vector3 bridgeCenter = new Vector3(
                            KharDunCenarioBGridData.GridToWorldX(30.0f),
                            deckWalkY,
                            KharDunCenarioBGridData.GridToWorldZ(15.5f));
                        lib.SpawnCrystalBridgeFlush(
                            "cavern_crystal_bridge",
                            rootPuzzle.transform,
                            bridgeCenter,
                            s.YawDegrees,
                            deckWalkY,
                            new Vector3(1.22f, 0.72f, 1.08f),
                            new Color(0.24f, 0.96f, 0.78f) * 1.10f);
                        CreateCrystalPointLight(rootPuzzle.transform, "Light_CrystalBridge_Center", bridgeCenter + Vector3.up * 2.2f, new Color(0.24f, 1.0f, 0.80f), 22f, 10.5f);
                        CreateCrystalPointLight(rootPuzzle.transform, "Light_CrystalBridge_EastHead", bridgeCenter + new Vector3(4.0f, 1.8f, 0f), new Color(0.32f, 0.92f, 1.0f), 14f, 5.5f);
                        CreateCrystalPointLight(rootPuzzle.transform, "Light_CrystalBridge_WestHead", bridgeCenter + new Vector3(-4.0f, 1.8f, 0f), new Color(0.32f, 0.92f, 1.0f), 14f, 5.5f);
                        break;
                    }

                    case KharDunCenarioBSocketCategory.CrystalPedestal:
                        lib.SpawnProp("prop_crystal_pedestal", rootPuzzle.transform, pos, 0f, 1.85f, true, true, new Color(0.24f, 0.94f, 1.0f) * 0.65f);
                        // Cristal do Destino 01 flutuando com destaque heroico acima do pedestal!
                        lib.SpawnProp("cristal_destino_01", rootPuzzle.transform, pos + Vector3.up * 2.15f, 0f, 2.45f, false, true, new Color(0.28f, 1.0f, 0.88f) * 1.75f);
                        CreateCrystalPointLight(rootPuzzle.transform, "Light_FloatingCrystal_Main", pos + Vector3.up * 4.2f, new Color(0.28f, 1.0f, 0.88f), 34f, 18.0f);
                        CreateCrystalPointLight(rootPuzzle.transform, "Light_FloatingCrystal_WarmRim", pos + new Vector3(-3.2f, 2.8f, 2.4f), new Color(0.95f, 0.82f, 0.44f), 20f, 6.5f);
                        lib.SpawnProp("prop_cave_flora", rootPuzzle.transform, WorldPosBAtWorldXZ(grid, pos.x + 2.8f, pos.z + 2.4f), 30f, 1.45f, true, true, new Color(0.24f, 0.94f, 0.78f) * 0.85f);
                        lib.SpawnProp("prop_cave_flora", rootPuzzle.transform, WorldPosBAtWorldXZ(grid, pos.x - 2.6f, pos.z - 2.2f), 160f, 1.45f, true, true, new Color(0.24f, 0.94f, 0.78f) * 0.85f);
                        break;

                    case KharDunCenarioBSocketCategory.HiddenPortal:
                    {
                        lib.SpawnProp("cave_entrance_arch_khardun", rootPuzzle.transform, pos, s.YawDegrees, 6.8f, true, true, new Color(0.68f, 0.30f, 1.0f) * 0.75f);
                        lib.SpawnProp("prop_crystal_cluster", rootPuzzle.transform, WorldPosBAtWorldXZ(grid, pos.x + 1.8f, pos.z + 3.2f), 25f, 2.1f, true, true, new Color(0.68f, 0.34f, 1.0f) * 1.20f);
                        lib.SpawnProp("prop_crystal_cluster", rootPuzzle.transform, WorldPosBAtWorldXZ(grid, pos.x + 1.8f, pos.z - 3.2f), 155f, 2.1f, true, true, new Color(0.68f, 0.34f, 1.0f) * 1.20f);
                        var lightGo = new GameObject("PortalActivationStrongLight");
                        lightGo.transform.SetParent(sockGo.transform, false);
                        lightGo.transform.localPosition = new Vector3(1.5f, 3.2f, 0f);
                        var pl = lightGo.AddComponent<Light>();
                        pl.type = LightType.Point;
                        pl.color = new Color(0.76f, 0.42f, 1.0f);
                        pl.range = 28f;
                        pl.intensity = 22f;
                        lightGo.SetActive(false); // Oculto até coletar o Cristal!
                        runtimeCtrlB.HiddenPortalStrongLight = lightGo;
                        // Luz rim violeta suave deixando o arco na alcova oeste claramente legível antes mesmo da ativação
                        CreateCrystalPointLight(rootPuzzle.transform, "Light_WestWall_AmbientRim", pos + new Vector3(2.8f, 3.2f, 0f), new Color(0.64f, 0.36f, 1.0f), 22f, 9.5f);
                        break;
                    }
                    case KharDunCenarioBSocketCategory.PortalTrigger:
                    {
                        var box = sockGo.AddComponent<BoxCollider>();
                        box.isTrigger = true;
                        box.size = new Vector3(4.5f, 5.0f, 7.0f);
                        box.center = new Vector3(0f, 2.5f, 0f);
                        break;
                    }
                    case KharDunCenarioBSocketCategory.Checkpoint:
                    {
                        var monoPrefabB = AssetDatabase.LoadAssetAtPath<GameObject>(CheckpointMonolithBaker.PrefabPath);
                        if (monoPrefabB != null)
                        {
                            var mono = (GameObject)PrefabUtility.InstantiatePrefab(monoPrefabB, sockGo.transform);
                            mono.name = CheckpointMonolithVisual.InstanceName;
                            mono.transform.localPosition = new Vector3(0f, -0.04f, 0f);
                            mono.transform.localRotation = Quaternion.identity;
                        }
                        else
                        {
                            lib.SpawnProp("base_checkpoint_anu", rootPuzzle.transform, pos, 0f, 0.9f, true, true, new Color(0.24f, 0.90f, 1.0f) * 0.95f);
                        }
                        CreateCrystalPointLight(rootPuzzle.transform, "Light_CheckpointB", pos + Vector3.up * 2.6f, new Color(0.26f, 0.92f, 1.0f), 18f, 7.5f);
                        break;
                    }

                    case KharDunCenarioBSocketCategory.CavernEncounterEnemy:
                    case KharDunCenarioBSocketCategory.AmbushStoneMonster:
                        // Cenário B (Mapa das Torres) não possui monstros — puro puzzle dos 4 Pilares!
                        break;

                    case KharDunCenarioBSocketCategory.PlayerSpawn:
                        lib.SpawnExactAsset("Assets/Resources/Models/Characters/Hero_Male_Base.fbx", "Preview_Hero_B", rootActors.transform, pos, s.YawDegrees, 1.82f);
                        lib.SpawnExactAsset("Assets/Resources/Models/Characters/Legendaries/Legendary_02_ValeriusKorr.fbx", "Preview_Korr_Partner_B", rootActors.transform, WorldPosBAtWorldXZ(grid, pos.x, pos.z - 2.0f), s.YawDegrees, 2.04f);
                        break;
                }
            }

            // 4. Balizas luminosas de cristais ao longo do anel externo (garante leitura tática 360° da caverna sem zonas mortas!)
            (int gx, int gy, bool gold)[] ringAccents =
            {
                (20, 4, false), (20, 27, true), (8, 15, false), (34, 11, true), (34, 20, false)
            };
            for (int i = 0; i < ringAccents.Length; i++)
            {
                var (gx, gy, gold) = ringAccents[i];
                Vector3 rp = WorldPosB(grid, gx, gy);
                Color c = gold ? new Color(1.0f, 0.80f, 0.38f) : new Color(0.32f, 0.88f, 1.0f);
                CreateCrystalPointLight(rootPuzzle.transform, $"Light_CavernRing_{i:00}", rp + Vector3.up * 3.4f, c, 20f, 6.2f);
            }

            ApplyPhase1EnvironmentSafe(KharDunPhase1EnvironmentPass.Cenario.B);
            SaveSceneSafe(scene, KharDunCenarioBBuilder.ScenePath);

            CaptureTopDown(KharDunCenarioBGridData.Width * 1.6f, KharDunCenarioBGridData.Height * 1.6f, 1920, 1200,
                Path.Combine(RendersOutDir, "cenarioB_01_topdown.png"), new Color(0.030f, 0.045f, 0.090f, 1f));
            CaptureTacticalView(mainCam, WorldPosB(grid, 21, 15), 26f, 36f, -35f, Path.Combine(RendersOutDir, "cenarioB_02_pillars_island_crystal.png"));
            Debug.Log("[KharDunFullSceneDresser] Cenário B 3D AAA salvo + 2 prints capturados!");
        }

        // =========================================================================
        // CENÁRIO C — CIDADE DO KOOR & COVIL DO COLOSSO SUBTERRÂNEO (60×44 · Lv. 4–6)
        // =========================================================================
        private static void DressCenarioC(AssetLib lib)
        {
            var grid = KharDunCenarioCGridData.Build();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var rootEnv = new GameObject("00_Lighting_Camera_PostFX");
            var rootFloor = new GameObject("01_Cavern_TiledStone_60x44");
            var rootWalls = new GameObject("02_CavernWalls_Rocks_MagmaRift");
            var rootKoor = new GameObject("03_CidadeDoKoor_Dwarf_Shelter");
            var rootBoss = new GameObject("04_BossChamber_Colosso_And_Dilemma");
            var rootActors = new GameObject("05_Encounters_Chests_MiniBoss");
            var rootSockets = new GameObject("06_Gameplay_Sockets_And_Triggers");

            // Energia Escura Dramática & Legível (Caverna Profunda — Cidade do Koor & Covil do Colosso, SEM FOGO!)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.20f, 0.30f);
            RenderSettings.ambientEquatorColor = new Color(0.18f, 0.14f, 0.21f);
            RenderSettings.ambientGroundColor = new Color(0.09f, 0.07f, 0.11f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.050f, 0.036f, 0.072f);
            RenderSettings.fogDensity = 0.0034f;

            CreateDirectionalLight(rootEnv.transform, "DirectionalLight_DeepRoots",
                new Vector3(50f, -34f, 0f), new Color(0.88f, 0.78f, 0.90f), 1.15f, true);
            CreateDirectionalLight(rootEnv.transform, "DirectionalLight_DeepCyanRim",
                new Vector3(52f, 148f, 0f), new Color(0.46f, 0.72f, 0.98f), 0.48f, false);
            CreatePostProcessVolume(rootEnv.transform, bloomIntensity: 0.32f, bloomThreshold: 1.28f, vignetteIntensity: 0.24f, darkCavernGrading: true);

            var mainCam = CreateTacticalCamera(rootEnv.transform, WorldPosC(grid, 37, 32), 24f, 38f, new Color(0.045f, 0.032f, 0.068f, 1f));
            var runtimeCtrlC = rootEnv.AddComponent<KharDunSceneRuntimeController>();
            runtimeCtrlC.SceneKind = KharDunSceneKind.CenarioC_CidadeDoKoorEColosso;
            runtimeCtrlC.MinEnemyLevel = KharDunCenarioCGridData.MinEnemyLevel;
            runtimeCtrlC.MaxEnemyLevel = KharDunCenarioCGridData.BossEnemyLevel;
            runtimeCtrlC.HasFirstPartnerInParty = true;
            runtimeCtrlC.TacticalCamera = mainCam;
            runtimeCtrlC.CameraFocusPoint = WorldPosC(grid, 52, 17);
            runtimeCtrlC.CutsceneVideoOverlay = rootEnv.AddComponent<CutsceneVideoOverlayController>();
            runtimeCtrlC.SlowMoDilemmaOverlay = rootEnv.AddComponent<CenarioCSlowMoDilemmaOverlay>();

            // 0. Saia vulcânica profunda abaixo do mapa (ZERO bordas pretas de vazio!)
            CreateVolcanicHorizonSkirt(
                rootFloor.transform,
                "KharDun_CenC_DeepBedrock_Skirt",
                new Vector3(KharDunCenarioCGridData.Width * KharDunCenarioCGridData.TileSizeMeters * 0.5f, -3.7f,
                            KharDunCenarioCGridData.Height * KharDunCenarioCGridData.TileSizeMeters * 0.5f),
                420f,
                lib.GetTiledStoneFloorMaterial("CenC_DeepBedrock", new Color(0.14f, 0.11f, 0.18f), 0.14f));

            // 1. Chão texturizado 2K PBR contínuo & Fenda de Magma vulcânica texturizada (brilho de rocha fundida SEM FOGO!)
            var batches = new Dictionary<(KharDunCenarioCTileKind kind, int elev), List<(int x, int y)>>();
            for (int x = 0; x < KharDunCenarioCGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioCGridData.Height; y++)
            {
                var k = (grid.Kinds[x, y], grid.ElevationSteps[x, y]);
                if (!batches.TryGetValue(k, out var list))
                    batches[k] = list = new List<(int, int)>();
                list.Add((x, y));
            }

            foreach (var kv in batches)
            {
                var kind = kv.Key.kind;
                int elev = kv.Key.elev;
                Color tint = ResolveCenarioCFloorTint(kind, elev);
                bool isRockOrMagma = kind == KharDunCenarioCTileKind.CavernRock || kind == KharDunCenarioCTileKind.MagmaRift;
                Material mat = kind == KharDunCenarioCTileKind.MagmaRift
                    ? lib.GetVolcanicMagmaBedrockMaterial("MagmaRiftLava")
                    : lib.GetTiledStoneFloorMaterial($"CenC_{kind}_{elev}", tint, kind == KharDunCenarioCTileKind.CavernRock ? 0.16f : 0.26f);

                BuildPlanarTiledBlockMesh(
                    $"CavC_{kind}_Lv{elev}",
                    isRockOrMagma ? rootWalls.transform : rootFloor.transform,
                    kv.Value,
                    KharDunCenarioCGridData.Width,
                    KharDunCenarioCGridData.Height,
                    KharDunCenarioCGridData.TileSizeMeters,
                    KharDunCenarioCGridData.HeightStepMeters,
                    elev,
                    -3.6f,
                    mat,
                    isRockOrMagma);
            }

            // 2. Paredes rochosas, basalto e estalagmites contornando os loops e o pilar central
            var rng = new System.Random(303);
            for (int x = 1; x < KharDunCenarioCGridData.Width - 1; x += 2)
            for (int y = 1; y < KharDunCenarioCGridData.Height - 1; y += 2)
            {
                if (grid.Kinds[x, y] != KharDunCenarioCTileKind.CavernRock) continue;
                bool touchesWalkable = grid.Walkable[x - 1, y] || grid.Walkable[x + 1, y] || grid.Walkable[x, y - 1] || grid.Walkable[x, y + 1];
                if (!touchesWalkable || rng.NextDouble() > 0.44) continue;
                Vector3 wp = WorldPosC(grid, x, y);
                wp.y -= 0.45f;
                int pick = rng.Next(0, 4);
                string asset = pick == 0 ? "prop_basalt_columns"
                    : pick == 1 ? "prop_stalagmite_a"
                    : pick == 2 ? "prop_fissured_cliff_block"
                    : "prop_stalagmite_b";
                float h = (float)(2.6 + rng.NextDouble() * 2.2);
                lib.SpawnProp(asset, rootWalls.transform, wp, rng.Next(0, 4) * 90f, h, true, true);
            }

            // 3. Sockets oficiais do Cenário C + O Anão 3D + Cidade do Koor + Colosso + Fenda de Magma!
            foreach (var s in grid.Sockets)
            {
                Vector3 pos = WorldPosC(grid, s.GridX, s.GridY);
                var sockGo = new GameObject(s.Name);
                sockGo.transform.SetParent(rootSockets.transform, false);
                sockGo.transform.position = pos;
                sockGo.transform.rotation = Quaternion.Euler(0f, s.YawDegrees, 0f);

                switch (s.Category)
                {
                    case KharDunCenarioCSocketCategory.EntryPortal:
                        lib.SpawnProp("cave_entrance_arch_khardun", rootFloor.transform, pos, s.YawDegrees, 6.8f, true, true, new Color(0.68f, 0.30f, 1.0f) * 0.78f);
                        CreateCrystalPointLight(rootFloor.transform, "Light_EntryPortalC", pos + new Vector3(-2.0f, 3.6f, 0f), new Color(0.76f, 0.38f, 1.0f), 24f, 11.0f);
                        break;

                    case KharDunCenarioCSocketCategory.PlayerSpawn:
                        lib.SpawnExactAsset("Assets/Resources/Models/Characters/Hero_Male_Base.fbx", "Preview_Hero_C", rootActors.transform, pos, s.YawDegrees, 1.82f);
                        break;

                    case KharDunCenarioCSocketCategory.PartnerSpawn:
                        lib.SpawnExactAsset("Assets/Resources/Models/Characters/Legendaries/Legendary_02_ValeriusKorr.fbx", "Preview_Korr_C", rootActors.transform, pos, s.YawDegrees, 2.04f);
                        break;

                    case KharDunCenarioCSocketCategory.DwarfMerchantNpc:
                        // O ANÃO COMERCIANTE 3D REAL + Lanternas de cristal + Poço d'água + Moradores de Koor (cada um aterrado no seu tile exato!)
                        lib.SpawnProp("npc_koor_dwarf_merchant", rootKoor.transform, pos, s.YawDegrees, 1.48f, false, true);
                        lib.SpawnProp("prop_crystal_lantern", rootKoor.transform, WorldPosCAtWorldXZ(grid, pos.x - 2.2f, pos.z + 1.6f), 20f, 2.3f, true, true, new Color(1.0f, 0.76f, 0.30f) * 1.35f);
                        lib.SpawnProp("prop_crystal_lantern", rootKoor.transform, WorldPosCAtWorldXZ(grid, pos.x + 2.4f, pos.z - 1.6f), -20f, 2.3f, true, true, new Color(1.0f, 0.76f, 0.30f) * 1.35f);
                        lib.SpawnProp("prop_water_basin", rootKoor.transform, WorldPosCAtWorldXZ(grid, pos.x + 4.2f, pos.z + 2.2f), 0f, 1.1f, true, true);
                        lib.SpawnProp("npc_koor_miner_a", rootKoor.transform, WorldPosCAtWorldXZ(grid, pos.x - 4.0f, pos.z + 2.8f), 120f, 1.80f, false, true);
                        lib.SpawnProp("npc_koor_scavenger_b", rootKoor.transform, WorldPosCAtWorldXZ(grid, pos.x + 3.6f, pos.z - 3.4f), -45f, 1.82f, false, true);
                        lib.SpawnProp("camp_supplies_khardun", rootKoor.transform, WorldPosCAtWorldXZ(grid, pos.x - 2.8f, pos.z - 2.6f), 35f, 1.20f, true, true);
                        CreateCrystalPointLight(rootKoor.transform, "Light_CidadeDoKoor_Warm", pos + Vector3.up * 4.2f, new Color(1.0f, 0.74f, 0.34f), 32f, 14.5f);
                        CreateCrystalPointLight(rootKoor.transform, "Light_CidadeDoKoor_CyanRim", pos + new Vector3(4.5f, 3.0f, 2.5f), new Color(0.32f, 0.88f, 1.0f), 20f, 6.2f);
                        break;

                    case KharDunCenarioCSocketCategory.KorrShelter:
                    {
                        string shelterKey = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/korr_shelter_crias_feridos.fbx") != null
                            ? "korr_shelter_crias_feridos"
                            : "camp_shelter_khardun";
                        lib.SpawnPlugAndPlaySlot(shelterKey, rootKoor.transform, pos, s.YawDegrees, 3.2f, new Vector3(5.0f, 2.8f, 3.4f), new Color(0.55f, 0.34f, 0.28f), true);
                        lib.SpawnProp("camp_supplies_khardun", rootKoor.transform, WorldPosCAtWorldXZ(grid, pos.x + 3.2f, pos.z - 1.2f), 25f, 1.25f, true, true);
                        lib.SpawnProp("prop_mine_support_arch", rootKoor.transform, WorldPosCAtWorldXZ(grid, pos.x, pos.z + 2.6f), 0f, 3.8f, true, true);
                        CreateCrystalPointLight(rootKoor.transform, "Light_KorrShelter", pos + Vector3.up * 3.4f, new Color(1.0f, 0.68f, 0.30f), 22f, 9.2f);
                        break;
                    }

                    case KharDunCenarioCSocketCategory.Checkpoint:
                    {
                        var monoPrefabC = AssetDatabase.LoadAssetAtPath<GameObject>(CheckpointMonolithBaker.PrefabPath);
                        if (monoPrefabC != null)
                        {
                            var mono = (GameObject)PrefabUtility.InstantiatePrefab(monoPrefabC, sockGo.transform);
                            mono.name = CheckpointMonolithVisual.InstanceName;
                            mono.transform.localPosition = new Vector3(0f, -0.04f, 0f);
                            mono.transform.localRotation = Quaternion.identity;
                        }
                        else
                        {
                            lib.SpawnProp("base_checkpoint_anu", rootKoor.transform, pos, s.YawDegrees, 0.9f, true, true, new Color(0.24f, 0.90f, 1.0f) * 1.0f);
                        }
                        CreateCrystalPointLight(rootKoor.transform, $"Light_{s.Name}", pos + Vector3.up * 3.0f, new Color(0.26f, 0.92f, 1.0f), 20f, 8.5f);
                        break;
                    }

                    case KharDunCenarioCSocketCategory.EncounterEnemy:
                        lib.SpawnProp(s.SuggestedAssetId, rootActors.transform, pos, s.YawDegrees, 1.85f, false, true);
                        break;

                    case KharDunCenarioCSocketCategory.TreasureChest:
                        lib.SpawnPlugAndPlaySlot("treasure_chest_anu", rootActors.transform, pos, s.YawDegrees, PlanetDiscover.Presentation.TreasureChestModelFit.CommonClosedHeightMeters, new Vector3(2.3f, 1.85f, 1.85f), new Color(0.86f, 0.70f, 0.24f), true);
                        CreateCrystalPointLight(rootActors.transform, $"Light_{s.Name}", pos + Vector3.up * 2.4f, new Color(1.0f, 0.82f, 0.34f), 16f, 6.2f);
                        break;

                    case KharDunCenarioCSocketCategory.MiniBoss:
                    {
                        string generalAsset = string.IsNullOrEmpty(s.SuggestedAssetId) ? "monster_colosso_pedra_general" : s.SuggestedAssetId;
                        bool isScarab = generalAsset.IndexOf("escaravelho", System.StringComparison.OrdinalIgnoreCase) >= 0;
                        float generalHeight = isScarab ? 1.65f : 3.35f;
                        lib.SpawnProp(generalAsset, rootActors.transform, pos, s.YawDegrees, generalHeight, false, true);
                        CreateCrystalPointLight(rootActors.transform, $"Light_{s.Name}", pos + Vector3.up * 4.0f, new Color(0.95f, 0.34f, 0.48f), 24f, 10.5f);
                        break;
                    }

                    case KharDunCenarioCSocketCategory.FinalBoss:
                    {
                        // BOSS ÚNICO: Colosso Caranguejo Cósmico das Espadas. NÃO é mais assado na cena como prop (ficava parado,
                        // sem barra/IA e com material de piso quando o runtime não o adotava). O KharDunWorldCombatController
                        // instancia o FBX de Resources só aqui na arena, com controller, carapaça PBR e luta ao entrar.
                        var arenaMarker = new GameObject("BossArena_Colosso_Caranguejo_Cosmico");
                        arenaMarker.transform.SetParent(rootBoss.transform, false);
                        arenaMarker.transform.position = pos;
                        arenaMarker.transform.rotation = Quaternion.Euler(0f, s.YawDegrees, 0f);
                        CreateCrystalPointLight(rootBoss.transform, "Light_Boss_Colosso_Key", pos + new Vector3(3.8f, 6.2f, -2.2f), new Color(0.52f, 0.88f, 1.0f), 42f, 22.0f);
                        CreateCrystalPointLight(rootBoss.transform, "Light_Boss_Colosso_VioletRim", pos + new Vector3(-2.0f, 5.5f, 3.0f), new Color(0.76f, 0.48f, 1.0f), 36f, 16.0f);
                        CreateCrystalPointLight(rootBoss.transform, "Light_Boss_Colosso_MagmaRim", pos + new Vector3(-2.6f, 4.4f, -4.5f), new Color(1.0f, 0.44f, 0.14f), 38f, 20.0f);
                        break;
                    }

                    case KharDunCenarioCSocketCategory.MagmaRiftCrystal:
                        lib.SpawnProp("cristal_destino_02", rootBoss.transform, pos + Vector3.up * 2.4f, 0f, 2.3f, false, true, new Color(0.28f, 1.0f, 0.88f) * 1.65f);
                        lib.SpawnProp("prop_crystal_cluster", rootBoss.transform, WorldPosCAtWorldXZ(grid, pos.x + 2.4f, pos.z + 2.6f), 35f, 1.8f, true, true, new Color(1.0f, 0.42f, 0.12f) * 1.25f);
                        CreateCrystalPointLight(rootBoss.transform, "Light_MagmaRift_Glow", pos + new Vector3(1.8f, 3.6f, 0f), new Color(1.0f, 0.36f, 0.10f), 36f, 24.0f);
                        CreateCrystalPointLight(rootBoss.transform, "Light_MagmaRift_North", WorldPosC(grid, 2, 30) + Vector3.up * 2.6f, new Color(1.0f, 0.34f, 0.08f), 26f, 18.0f);
                        CreateCrystalPointLight(rootBoss.transform, "Light_MagmaRift_South", WorldPosC(grid, 2, 36) + Vector3.up * 2.6f, new Color(1.0f, 0.34f, 0.08f), 26f, 18.0f);
                        break;

                    case KharDunCenarioCSocketCategory.CollapsingGalleryTrigger:
                    {
                        var box = sockGo.AddComponent<BoxCollider>();
                        box.isTrigger = true;
                        box.size = new Vector3(6.0f, 4.5f, 6.0f);
                        box.center = new Vector3(0f, 2.2f, 0f);
                        lib.SpawnProp("prop_mine_support_arch", rootBoss.transform, pos, 90f, 4.2f, true, true);
                        break;
                    }
                }
            }

            // Iluminação tática dos 5 encontros dos loops (E1..E5) + caminho cristalino até a Cidade do Koor
            (int gx, int gy, bool warm)[] loopLights =
            {
                (39, 14, false), (33, 13, true), (26, 9, false), (28, 22, true), (21, 24, false),
                (45, 22, false), (41, 27, true) // Caminho da Entrada -> Cidade do Koor
            };
            for (int i = 0; i < loopLights.Length; i++)
            {
                var (gx, gy, warm) = loopLights[i];
                Vector3 lp = WorldPosC(grid, gx, gy);
                Color c = warm ? new Color(1.0f, 0.68f, 0.28f) : new Color(0.30f, 0.88f, 1.0f);
                CreateCrystalPointLight(rootActors.transform, $"Light_Loop_{i:00}", lp + Vector3.up * 3.6f, c, 22f, 7.8f);
                Vector3 cPos = WorldPosCAtWorldXZ(grid, lp.x + 2.8f, lp.z - 2.0f);
                lib.SpawnProp("prop_crystal_cluster", rootActors.transform, cPos, i * 55f, 1.85f, true, true, c * 1.20f);
            }

            BuildBossArenaLights(rootBoss.transform, grid);   // câmara ampliada: luzes de luta + pilares do portão (mesmo que o bake incremental)
            BuildBossGatePylons(lib, rootBoss.transform, grid);
            ApplyPhase1EnvironmentSafe(KharDunPhase1EnvironmentPass.Cenario.C);
            SaveSceneSafe(scene, KharDunCenarioCBuilder.ScenePath);

            CaptureTopDown(KharDunCenarioCGridData.Width * 1.6f, KharDunCenarioCGridData.Height * 1.6f, 1920, 1320,
                Path.Combine(RendersOutDir, "cenarioC_01_topdown.png"), new Color(0.045f, 0.032f, 0.068f, 1f));
            CaptureTacticalView(mainCam, WorldPosC(grid, 37, 32), 20f, 36f, -35f, Path.Combine(RendersOutDir, "cenarioC_02_cidade_do_koor.png"));
            CaptureTacticalView(mainCam, WorldPosC(grid, 7, 24), 24f, 36f, -52f, Path.Combine(RendersOutDir, "cenarioC_03_boss_and_magma.png"));
            Debug.Log("[KharDunFullSceneDresser] Cenário C 3D AAA salvo + 3 prints capturados!");
        }

        // =========================================================================
        // SHARED UTILITIES (CHÃO TILED, LUZES, CÂMERA TÁTICA, POSTFX, PRINTS)
        // =========================================================================
        private static Vector3 WorldPosA(KharDunCenarioAGridData g, int x, int y) =>
            new Vector3(KharDunCenarioAGridData.GridToWorldX(x), g.GetWorldYAt(x, y), KharDunCenarioAGridData.GridToWorldZ(y));

        private static Vector3 WorldPosB(KharDunCenarioBGridData g, int x, int y) =>
            new Vector3(KharDunCenarioBGridData.GridToWorldX(x), g.GetWorldYAt(x, y), KharDunCenarioBGridData.GridToWorldZ(y));

        private static Vector3 WorldPosBAtWorldXZ(KharDunCenarioBGridData g, float wx, float wz)
        {
            int gx = Mathf.Clamp(Mathf.FloorToInt(wx / KharDunCenarioBGridData.TileSizeMeters), 0, KharDunCenarioBGridData.Width - 1);
            int gy = Mathf.Clamp((KharDunCenarioBGridData.Height - 1) - Mathf.FloorToInt(wz / KharDunCenarioBGridData.TileSizeMeters), 0, KharDunCenarioBGridData.Height - 1);
            return new Vector3(wx, g.GetWorldYAt(gx, gy), wz);
        }

        private static Vector3 WorldPosC(KharDunCenarioCGridData g, int x, int y) =>
            new Vector3(KharDunCenarioCGridData.GridToWorldX(x), g.GetWorldYAt(x, y), KharDunCenarioCGridData.GridToWorldZ(y));

        private static Vector3 WorldPosCAtWorldXZ(KharDunCenarioCGridData g, float wx, float wz)
        {
            int gx = Mathf.Clamp(Mathf.FloorToInt(wx / KharDunCenarioCGridData.TileSizeMeters), 0, KharDunCenarioCGridData.Width - 1);
            int gy = Mathf.Clamp((KharDunCenarioCGridData.Height - 1) - Mathf.FloorToInt(wz / KharDunCenarioCGridData.TileSizeMeters), 0, KharDunCenarioCGridData.Height - 1);
            return new Vector3(wx, g.GetWorldYAt(gx, gy), wz);
        }

        private static Color ResolveCenarioAFloorTint(KharDunTileKind k, int elev)
        {
            float lift = Mathf.Max(0, elev) * 0.04f;
            // Paleta de basalto vulcânico escuro de alto contraste (sem banho laranja chapado e sem penhascos preto-puro!)
            switch (k)
            {
                case KharDunTileKind.CliffRock:      return new Color(0.42f + lift * 0.4f, 0.40f + lift * 0.4f, 0.44f + lift * 0.4f);
                case KharDunTileKind.WestCrater:     return new Color(0.76f + lift, 0.72f + lift, 0.70f + lift);
                case KharDunTileKind.WestCamp:       return new Color(0.80f + lift, 0.76f + lift, 0.72f + lift);
                case KharDunTileKind.Bifurcation:    return new Color(0.74f + lift, 0.72f + lift, 0.74f + lift);
                case KharDunTileKind.PathNorth:      return new Color(0.68f + lift, 0.72f + lift, 0.78f + lift);
                case KharDunTileKind.PathMid:        return new Color(0.76f + lift, 0.71f + lift, 0.68f + lift);
                case KharDunTileKind.PathSouth:      return new Color(0.72f + lift, 0.69f + lift, 0.73f + lift);
                case KharDunTileKind.ArenaEncounter: return new Color(0.84f + lift, 0.80f + lift, 0.78f + lift);
                case KharDunTileKind.ArenaMiniBoss:  return new Color(0.86f + lift, 0.72f + lift, 0.70f + lift);
                case KharDunTileKind.ChestPocket:    return new Color(0.84f + lift, 0.79f + lift, 0.68f + lift);
                case KharDunTileKind.EastJunction:   return new Color(0.72f + lift, 0.76f + lift, 0.82f + lift);
                case KharDunTileKind.EastCaveArea:   return new Color(0.64f + lift, 0.74f + lift, 0.84f + lift);
                case KharDunTileKind.EastPersonagem: return new Color(0.74f + lift, 0.70f + lift, 0.78f + lift);
                default:                             return new Color(0.72f, 0.72f, 0.74f);
            }
        }

        private static Color ResolveCenarioBFloorTint(KharDunCenarioBTileKind k, int elev)
        {
            float lift = Mathf.Max(0, elev) * 0.045f;
            switch (k)
            {
                case KharDunCenarioBTileKind.CavernWall:     return new Color(0.36f, 0.40f, 0.50f);
                case KharDunCenarioBTileKind.AbyssPrecipice: return new Color(0.14f, 0.20f, 0.34f);
                case KharDunCenarioBTileKind.EntryStairs:    return new Color(0.76f + lift, 0.68f + lift, 0.64f + lift);
                case KharDunCenarioBTileKind.TabletPlaza:    return new Color(0.68f + lift, 0.78f + lift, 0.88f + lift);
                case KharDunCenarioBTileKind.OuterRing:      return new Color(0.62f + lift, 0.70f + lift, 0.82f + lift);
                case KharDunCenarioBTileKind.PillarPad:      return new Color(0.84f + lift, 0.78f + lift, 0.58f + lift);
                case KharDunCenarioBTileKind.CentralIsland:  return new Color(0.64f + lift, 0.82f + lift, 0.86f + lift);
                case KharDunCenarioBTileKind.PortalAlcove:   return new Color(0.72f + lift, 0.58f + lift, 0.86f + lift);
                default:                                     return new Color(0.68f, 0.72f, 0.80f);
            }
        }

        private static Color ResolveCenarioCFloorTint(KharDunCenarioCTileKind k, int elev)
        {
            float lift = Mathf.Max(0, elev) * 0.045f;
            switch (k)
            {
                case KharDunCenarioCTileKind.CavernRock:        return new Color(0.48f, 0.44f, 0.56f);
                case KharDunCenarioCTileKind.EntryPortal:       return new Color(0.74f + lift, 0.60f + lift, 0.86f + lift);
                case KharDunCenarioCTileKind.CidadeDoKoor:      return new Color(0.84f + lift, 0.72f + lift, 0.64f + lift);
                case KharDunCenarioCTileKind.Corridor:          return new Color(0.64f + lift, 0.68f + lift, 0.76f + lift);
                case KharDunCenarioCTileKind.EncounterArena:    return new Color(0.72f + lift, 0.74f + lift, 0.82f + lift);
                case KharDunCenarioCTileKind.ChestPocket:       return new Color(0.86f + lift, 0.78f + lift, 0.58f + lift);
                case KharDunCenarioCTileKind.MiniBossArena:     return new Color(0.78f + lift, 0.60f + lift, 0.72f + lift);
                case KharDunCenarioCTileKind.BossArena:         return new Color(0.76f + lift, 0.66f + lift, 0.64f + lift);
                case KharDunCenarioCTileKind.CollapsingGallery: return new Color(0.76f + lift, 0.60f + lift, 0.52f + lift);
                default:                                        return new Color(0.70f, 0.68f, 0.74f);
            }
        }

        private static void CreateVolcanicHorizonSkirt(Transform parent, string name, Vector3 centerPos, float sizeMeters, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = centerPos;

            float h = sizeMeters * 0.5f;
            float uvSpan = sizeMeters / 6.4f;
            var mesh = new Mesh { name = name + "_Mesh" };
            mesh.SetVertices(new[]
            {
                new Vector3(-h, 0f, -h),
                new Vector3(-h, 0f,  h),
                new Vector3( h, 0f,  h),
                new Vector3( h, 0f, -h)
            });
            mesh.SetNormals(new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            mesh.SetUVs(0, new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, uvSpan),
                new Vector2(uvSpan, uvSpan),
                new Vector2(uvSpan, 0f)
            });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            string meshAssetPath = $"{MeshesRoot}/{name}_Mesh.asset";
            var persisted = AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath);
            if (persisted == null)
            {
                AssetDatabase.CreateAsset(mesh, meshAssetPath);
                persisted = mesh;
            }
            else
            {
                persisted.Clear();
                persisted.SetVertices(mesh.vertices);
                persisted.SetNormals(mesh.normals);
                persisted.SetUVs(0, mesh.uv);
                persisted.SetTriangles(mesh.triangles, 0);
                persisted.RecalculateTangents();
                persisted.RecalculateBounds();
                EditorUtility.SetDirty(persisted);
                UnityEngine.Object.DestroyImmediate(mesh);
            }

            go.AddComponent<MeshFilter>().sharedMesh = persisted;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEnvFlags);
        }

        private static void BuildPlanarTiledBlockMesh(
            string name,
            Transform parent,
            List<(int x, int y)> tiles,
            int gridW,
            int gridH,
            float ts,
            float stepH,
            int elev,
            float botY,
            Material mat,
            bool flush)
        {
            if (tiles == null || tiles.Count == 0) return;
            float topY = elev * stepH;
            // Sempre contínuo sem frestas entre tiles adjacentes (zero linhas pretas de corte!)
            float half = ts * 0.5005f;
            float uvScale = 1f / (ts * 2.0f); // 1 repetição PBR nítida a cada 3,2 metros

            var tileSet = new HashSet<(int x, int y)>(tiles);
            var verts = new List<Vector3>(tiles.Count * 12);
            var norms = new List<Vector3>(tiles.Count * 12);
            var uvs = new List<Vector2>(tiles.Count * 12);
            var tris = new List<int>(tiles.Count * 18);

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i0 = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
                tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
                tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 3);
            }

            for (int i = 0; i < tiles.Count; i++)
            {
                int gx = tiles[i].x;
                int gy = tiles[i].y;
                float cx = (gx + 0.5f) * ts;
                float cz = ((gridH - 1) - gy + 0.5f) * ts;
                float x0 = cx - half, x1 = cx + half;
                float z0 = cz - half, z1 = cz + half;

                // Top face: world-space planar UVs (zero stretching across merged blocks!)
                Quad(new Vector3(x0, topY, z0), new Vector3(x0, topY, z1), new Vector3(x1, topY, z1), new Vector3(x1, topY, z0),
                    Vector3.up,
                    new Vector2(x0 * uvScale, z0 * uvScale), new Vector2(x0 * uvScale, z1 * uvScale),
                    new Vector2(x1 * uvScale, z1 * uvScale), new Vector2(x1 * uvScale, z0 * uvScale));

                // Side skirts apenas nas bordas externas do lote (remove faces internas ocultas / z-fighting!)
                float v0 = botY * uvScale, v1 = topY * uvScale;
                if (!tileSet.Contains((gx, gy + 1))) // z0 (sul)
                    Quad(new Vector3(x0, botY, z0), new Vector3(x0, topY, z0), new Vector3(x1, topY, z0), new Vector3(x1, botY, z0),
                        Vector3.back, new Vector2(x0 * uvScale, v0), new Vector2(x0 * uvScale, v1), new Vector2(x1 * uvScale, v1), new Vector2(x1 * uvScale, v0));
                if (!tileSet.Contains((gx, gy - 1))) // z1 (norte)
                    Quad(new Vector3(x1, botY, z1), new Vector3(x1, topY, z1), new Vector3(x0, topY, z1), new Vector3(x0, botY, z1),
                        Vector3.forward, new Vector2(x1 * uvScale, v0), new Vector2(x1 * uvScale, v1), new Vector2(x0 * uvScale, v1), new Vector2(x0 * uvScale, v0));
                if (!tileSet.Contains((gx - 1, gy))) // x0 (oeste)
                    Quad(new Vector3(x0, botY, z1), new Vector3(x0, topY, z1), new Vector3(x0, topY, z0), new Vector3(x0, botY, z0),
                        Vector3.left, new Vector2(z1 * uvScale, v0), new Vector2(z1 * uvScale, v1), new Vector2(z0 * uvScale, v1), new Vector2(z0 * uvScale, v0));
                if (!tileSet.Contains((gx + 1, gy))) // x1 (leste)
                    Quad(new Vector3(x1, botY, z0), new Vector3(x1, topY, z0), new Vector3(x1, topY, z1), new Vector3(x1, botY, z1),
                        Vector3.right, new Vector2(z0 * uvScale, v0), new Vector2(z0 * uvScale, v1), new Vector2(z1 * uvScale, v1), new Vector2(z1 * uvScale, v0));
            }

            var mesh = new Mesh { name = name + "_Mesh" };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            // Persiste ou atualiza a malha gerada em Assets/Resources/Meshes/KharDun in-place (zero DeleteAsset/CreateAsset em lote!)
            string meshAssetPath = $"{MeshesRoot}/{name}_Mesh.asset";
            var persistedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath);
            if (persistedMesh == null)
            {
                AssetDatabase.CreateAsset(mesh, meshAssetPath);
                persistedMesh = mesh;
            }
            else
            {
                persistedMesh.Clear();
                persistedMesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                persistedMesh.SetVertices(verts);
                persistedMesh.SetNormals(norms);
                persistedMesh.SetUVs(0, uvs);
                persistedMesh.SetTriangles(tris, 0);
                persistedMesh.RecalculateTangents();
                persistedMesh.RecalculateBounds();
                EditorUtility.SetDirty(persistedMesh);
                UnityEngine.Object.DestroyImmediate(mesh);
            }
            mesh = persistedMesh;

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEnvFlags);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static void CreateDirectionalLight(Transform parent, string name, Vector3 euler, Color color, float intensity, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(euler);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.shadowStrength = 0.72f;
        }

        private static void CreateCrystalPointLight(Transform parent, string name, Vector3 pos, Color color, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }

        private static void CreatePostProcessVolume(Transform parent, float bloomIntensity, float bloomThreshold, float vignetteIntensity, bool darkCavernGrading = false)
        {
            var go = new GameObject("GlobalPostProcessVolume");
            go.transform.SetParent(parent, false);
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();

            var tm = profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(bloomIntensity);
            bloom.threshold.Override(bloomThreshold);
            bloom.scatter.Override(darkCavernGrading ? 0.48f : 0.44f);
            bloom.highQualityFiltering.Override(true);

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(vignetteIntensity);
            vig.smoothness.Override(0.48f);
            vig.color.Override(new Color(0.008f, 0.010f, 0.018f));

            if (darkCavernGrading)
            {
                var colorAdj = profile.Add<ColorAdjustments>(true);
                colorAdj.postExposure.Override(-0.06f);
                colorAdj.saturation.Override(-8f);
                colorAdj.contrast.Override(14f);
                colorAdj.colorFilter.Override(new Color(0.90f, 0.94f, 1.0f));
            }

            vol.sharedProfile = profile;
        }

        private static Camera CreateTacticalCamera(Transform parent, Vector3 focus, float dist, float pitchDeg, Color bg)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            go.transform.SetParent(parent, false);
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bg;
            cam.fieldOfView = 38f;
            go.AddComponent<AudioListener>();
            var urpData = go.AddComponent<UniversalAdditionalCameraData>();
            urpData.renderPostProcessing = true;

            Quaternion rot = Quaternion.Euler(pitchDeg, -35f, 0f);
            go.transform.position = focus - (rot * Vector3.forward) * dist;
            go.transform.LookAt(focus + Vector3.up * 1.2f);
            return cam;
        }

        /// <summary>Ambiente Fase 1 (bioma do chão, luzes, bordas, fogo, clima por zona) por cima da cena montada.</summary>
        private static void ApplyPhase1EnvironmentSafe(KharDunPhase1EnvironmentPass.Cenario cenario)
        {
            try
            {
                KharDunPhase1EnvironmentPass.ApplyToOpenScene(cenario);
            }
            catch (Exception e)
            {
                Debug.LogError($"[KharDunFullSceneDresser] Ambiente Fase 1 falhou no Cenário {cenario} (cena salva sem ele): {e}");
            }
        }

        private static void SaveSceneSafe(UnityEngine.SceneManagement.Scene scene, string scenePath)
        {
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Application.dataPath, "..", scenePath)));
            EditorSceneManager.SaveScene(scene, scenePath);
        }

        private static void CaptureTopDown(float mapW, float mapH, int resW, int resH, string outPngPath, Color bg)
        {
            var camGo = new GameObject("_TempTopCam");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = mapH * 0.56f;
            cam.aspect = (float)resW / resH;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bg;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 240f;
            camGo.transform.position = new Vector3(mapW * 0.5f, 68f, mapH * 0.5f);
            camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            RenderCameraToPng(cam, resW, resH, outPngPath);
            UnityEngine.Object.DestroyImmediate(camGo);
        }

        private static void CaptureTacticalView(Camera cam, Vector3 focus, float dist, float pitchDeg, float yawDeg, string outPngPath)
        {
            Vector3 oldPos = cam.transform.position;
            Quaternion oldRot = cam.transform.rotation;

            Quaternion rot = Quaternion.Euler(pitchDeg, yawDeg, 0f);
            cam.transform.position = focus - (rot * Vector3.forward) * dist;
            cam.transform.LookAt(focus + Vector3.up * 1.2f);
            RenderCameraToPng(cam, 1600, 900, outPngPath);

            cam.transform.position = oldPos;
            cam.transform.rotation = oldRot;
        }

        private static void RenderCameraToPng(Camera cam, int resW, int resH, string outPngPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(outPngPath));
            var rt = new RenderTexture(resW, resH, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(resW, resH, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, resW, resH), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            File.WriteAllBytes(outPngPath, tex.EncodeToPNG());
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
        }

        // =========================================================================
        // ASSET LIBRARY + MATERIAIS PERSISTIDOS EM DISCO (ZERO MAGENTA!) + GPU INSTANCING + LOD
        // =========================================================================
        private sealed class AssetLib
        {
            private readonly Shader _urpLit;
            private readonly Texture2D _floorAlbedo;
            private readonly Texture2D _floorNormal;
            private readonly Dictionary<string, GameObject> _prefabCache = new Dictionary<string, GameObject>();
            private readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>();

            public AssetLib()
            {
                _urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                // Usa textura PBR 2K 100% seamless (basalto vulcânico com micro-veios cristalinos) em vez do atlas UV
                // não-tileável `khardun_stone_floor_albedo.png` que gerava blocos/emendas artificiais!
                _floorAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Textures/PBR/ground_pbr_03_crystal_vein_bedrock.jpg")
                    ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Textures/PBR/ground_rock.jpg")
                    ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesRoot}/khardun_stone_floor_albedo.png");
                _floorNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Textures/PBR/ground_pbr_03_crystal_vein_bedrock_normal.png")
                    ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Textures/PBR/ground_rock_normal.png")
                    ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesRoot}/khardun_stone_floor_normal.png");
            }

            private Material LoadOrCreateSavedMaterial(string safeFileKey, Action<Material> configure)
            {
                if (_matCache.TryGetValue(safeFileKey, out var cached) && cached != null)
                    return cached;

                string cleanName = SanitizeAssetName(safeFileKey);
                string matPath = $"{MaterialsRoot}/{cleanName}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(_urpLit) { name = cleanName, enableInstancing = true };
                    configure(mat);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = _urpLit;
                    mat.enableInstancing = true;
                    configure(mat);
                    EditorUtility.SetDirty(mat);
                }

                _matCache[safeFileKey] = mat;
                return mat;
            }

            private static string SanitizeAssetName(string raw)
            {
                var chars = raw.ToCharArray();
                for (int i = 0; i < chars.Length; i++)
                {
                    char c = chars[i];
                    if (!char.IsLetterOrDigit(c) && c != '_' && c != '-')
                        chars[i] = '_';
                }
                return new string(chars);
            }

            public Material GetTiledStoneFloorMaterial(string key, Color tint, float smoothness)
            {
                return LoadOrCreateSavedMaterial("Mat_Floor_" + key, m =>
                {
                    if (_floorAlbedo != null && m.HasProperty("_BaseMap"))
                    {
                        m.SetTexture("_BaseMap", _floorAlbedo);
                        m.SetTextureScale("_BaseMap", Vector2.one);
                        m.SetTextureOffset("_BaseMap", Vector2.zero);
                    }
                    if (_floorNormal != null && m.HasProperty("_BumpMap"))
                    {
                        m.SetTexture("_BumpMap", _floorNormal);
                        if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.05f);
                        m.EnableKeyword("_NORMALMAP");
                    }
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.08f);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
                });
            }

            public Material GetDecalMaterial(string key, Color col)
            {
                return LoadOrCreateSavedMaterial("Mat_Flat_" + key, m =>
                {
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", col);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.14f);
                });
            }

            public Material GetEmissiveMaterial(string key, Color col, float emissive)
            {
                return LoadOrCreateSavedMaterial("Mat_Em_" + key, m =>
                {
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", col);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
                    if (m.HasProperty("_EmissionColor"))
                    {
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", col * Mathf.Min(emissive, 1.35f));
                    }
                });
            }

            public Material GetVolcanicMagmaBedrockMaterial(string key)
            {
                return LoadOrCreateSavedMaterial("Mat_Em_" + key, m =>
                {
                    if (_floorAlbedo != null && m.HasProperty("_BaseMap"))
                    {
                        m.SetTexture("_BaseMap", _floorAlbedo);
                        m.SetTextureScale("_BaseMap", Vector2.one);
                    }
                    if (_floorNormal != null && m.HasProperty("_BumpMap"))
                    {
                        m.SetTexture("_BumpMap", _floorNormal);
                        if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.30f);
                        m.EnableKeyword("_NORMALMAP");
                    }
                    Color moltenTint = new Color(1.0f, 0.42f, 0.10f);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", moltenTint);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", moltenTint);
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.08f);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.46f);
                    if (m.HasProperty("_EmissionColor"))
                    {
                        m.EnableKeyword("_EMISSION");
                        if (_floorAlbedo != null && m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", _floorAlbedo);
                        m.SetColor("_EmissionColor", new Color(1.0f, 0.36f, 0.05f) * 2.65f);
                    }
                });
            }

            public Material GetPropMaterial(string assetName, Color? emission = null)
            {
                string key = emission.HasValue ? $"Prop_{assetName}_em_{Math.Abs(emission.Value.GetHashCode() % 10000)}" : $"Prop_{assetName}";
                return LoadOrCreateSavedMaterial(key, m =>
                {
                    var alb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesRoot}/{assetName}_albedo.png");
                    var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesRoot}/{assetName}_normal.png");
                    var emTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesRoot}/{assetName}_emissive.png");

                    bool isCosmicBoss = string.Equals(assetName, "boss_colosso_caranguejo_cosmico", StringComparison.OrdinalIgnoreCase);
                    if (isCosmicBoss && alb == null)
                    {
                        alb = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/" + KharDunCrabMaterials.FallbackAlbedoResource + ".jpg");
                        nrm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/" + KharDunCrabMaterials.FallbackNormalResource + ".png");
                    }
                    bool isPureCrystal = assetName.StartsWith("cristal_destino", StringComparison.OrdinalIgnoreCase);

                    if (alb != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", alb);

                    if (nrm != null && m.HasProperty("_BumpMap"))
                    {
                        m.SetTexture("_BumpMap", nrm);
                        m.EnableKeyword("_NORMALMAP");
                    }

                    Color baseCol = isCosmicBoss
                        ? KharDunCrabMaterials.BossBaseColor
                        : (isPureCrystal ? new Color(0.92f, 1.0f, 0.98f) : Color.white);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", isCosmicBoss ? KharDunCrabMaterials.BossMetallic : (isPureCrystal ? 0.24f : 0.0f));
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", isCosmicBoss ? KharDunCrabMaterials.BossSmoothness : (isPureCrystal ? 0.82f : 0.34f));

                    if (isCosmicBoss && emTex != null && m.HasProperty("_EmissionColor"))
                    {
                        m.EnableKeyword("_EMISSION");
                        if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", emTex);
                        m.SetColor("_EmissionColor", KharDunCrabMaterials.BossEmissionColor);
                    }
                    else if (emission.HasValue && m.HasProperty("_EmissionColor"))
                    {
                        // Preserva nitidez do Albedo PBR (evita chapado brilhante escondendo detalhes da malha!)
                        float scale = isPureCrystal ? 1.45f : 0.26f;
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", emission.Value * scale);
                    }
                });
            }

            public GameObject SpawnCrystalBridgeFlush(string assetName, Transform parent, Vector3 centerPos, float yaw,
                float walkableDeckY, Vector3 scaleOverride, Color? emission = null)
            {
                string fbxPath = $"{ModelsRoot}/{assetName}.fbx";
                if (!_prefabCache.TryGetValue(fbxPath, out var prefab))
                {
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                    _prefabCache[fbxPath] = prefab;
                }
                if (prefab == null)
                    return SpawnNamedPlaceholder(assetName, parent, centerPos, yaw, new Vector3(4.5f, 0.4f, 8.4f), new Color(0.22f, 0.95f, 0.78f));

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                inst.name = assetName;
                inst.transform.SetParent(parent, false);
                inst.transform.position = centerPos;
                inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                inst.transform.localScale = scaleOverride;

                Physics.SyncTransforms();
                var renderers = inst.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length > 0)
                {
                    Bounds b = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                    // Alinha o tabuleiro andável superior da ponte rente ao piso (walkableDeckY = 0.45m), mantendo bordas laterais ~14cm acima
                    float deckSurfaceY = b.max.y - 0.14f;
                    inst.transform.position += new Vector3(0f, walkableDeckY - deckSurfaceY, 0f);
                }

                Material propMat = GetPropMaterial(assetName, emission);
                foreach (var r in renderers)
                {
                    r.sharedMaterial = propMat;
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;
                }

                // Collider plano exato na cota walkableDeckY para o herói atravessar o precipício com |delta| < 0.02m!
                var deckColGo = new GameObject("BridgeWalkableDeckCollider");
                deckColGo.transform.SetParent(inst.transform, false);
                deckColGo.transform.position = new Vector3(centerPos.x, walkableDeckY - 0.15f, centerPos.z);
                deckColGo.transform.rotation = Quaternion.identity;
                var box = deckColGo.AddComponent<BoxCollider>();
                box.size = new Vector3(8.6f, 0.30f, 5.2f);
                box.center = Vector3.zero;

                return inst;
            }

            public GameObject SpawnProp(string assetName, Transform parent, Vector3 pos, float yaw, float targetHeight,
                bool isStatic, bool addLod, Color? emission = null, Quaternion? customRotation = null, float groundOffsetY = 0f)
            {
                string fbxPath = $"{ModelsRoot}/{assetName}.fbx";
                if (!_prefabCache.TryGetValue(fbxPath, out var prefab))
                {
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                    _prefabCache[fbxPath] = prefab;
                }

                if (prefab == null)
                    return SpawnNamedPlaceholder(assetName, parent, pos, yaw, new Vector3(targetHeight * 0.7f, targetHeight, targetHeight * 0.7f), new Color(0.5f, 0.5f, 0.55f));

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                inst.name = assetName;
                inst.transform.SetParent(parent, false);
                inst.transform.position = pos;
                inst.transform.rotation = customRotation ?? Quaternion.Euler(0f, yaw, 0f);

                ScaleAndGroundToHeight(inst, pos.y + groundOffsetY, targetHeight);

                Material propMat = GetPropMaterial(assetName, emission);
                var renderers = inst.GetComponentsInChildren<Renderer>(true);
                foreach (var r in renderers)
                {
                    r.sharedMaterial = propMat;
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;
                }

                if (isStatic)
                {
                    foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
                        GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEnvFlags);
                }

                if (addLod && targetHeight >= 1.5f && renderers.Length > 0)
                {
                    var lod = inst.AddComponent<LODGroup>();
                    lod.SetLODs(new[] { new LOD(0.01f, renderers) });
                    lod.RecalculateBounds();
                }

                SolidWorldPropColliders.EnsureOnProp(inst);
                return inst;
            }

            public GameObject SpawnExactAsset(string assetPath, string instanceName, Transform parent, Vector3 pos, float yaw, float targetHeight)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (prefab == null)
                    return SpawnNamedPlaceholder(instanceName, parent, pos, yaw, new Vector3(1.1f, targetHeight, 1.1f), new Color(0.75f, 0.72f, 0.65f));

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                inst.name = instanceName;
                inst.transform.SetParent(parent, false);
                inst.transform.position = pos;
                inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                ScaleAndGroundToHeight(inst, pos.y, targetHeight);
                return inst;
            }

            public GameObject SpawnPlugAndPlaySlot(string assetKey, Transform parent, Vector3 pos, float yaw,
                float targetHeight, Vector3 placeholderScale, Color placeholderColor, bool isStatic)
            {
                // Se o .fbx real já existir em Resources/Models/KharDun/{assetKey}.fbx, monta o modelo 3D real direto!
                string fbxPath = $"{ModelsRoot}/{assetKey}.fbx";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath) != null)
                {
                    return SpawnProp(assetKey, parent, pos, yaw, targetHeight, isStatic, addLod: true);
                }

                // Caso ainda aguarde entrega do Mayke: cria slot Plug & Play pronto com KharDunPlugAndPlayAssetSlot!
                var slotRoot = new GameObject($"PlugAndPlay_{assetKey}");
                slotRoot.transform.SetParent(parent, false);
                slotRoot.transform.position = pos;
                slotRoot.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

                var ph = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ph.name = assetKey + "_placeholder";
                ph.transform.SetParent(slotRoot.transform, false);
                ph.transform.localPosition = Vector3.up * (placeholderScale.y * 0.5f);
                ph.transform.localScale = placeholderScale;
                ph.GetComponent<MeshRenderer>().sharedMaterial = GetDecalMaterial("Ph_" + assetKey, placeholderColor);
                if (isStatic)
                    GameObjectUtility.SetStaticEditorFlags(ph, StaticEnvFlags);

                var slot = slotRoot.AddComponent<KharDunPlugAndPlayAssetSlot>();
                slot.AssetKey = assetKey;
                slot.ResourcesModelPath = $"Models/KharDun/{assetKey}";
                slot.TargetHeightMeters = targetHeight;
                slot.YawOffsetDegrees = 0f;
                slot.IsStaticProp = isStatic;
                slot.PlaceholderVisual = ph;

                return slotRoot;
            }

            public GameObject SpawnNamedPlaceholder(string name, Transform parent, Vector3 pos, float yaw, Vector3 scale, Color color)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = name;
                go.transform.SetParent(parent, false);
                go.transform.position = pos + Vector3.up * (scale.y * 0.5f);
                go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                go.transform.localScale = scale;
                go.GetComponent<MeshRenderer>().sharedMaterial = GetDecalMaterial("Ph_" + name, color);
                GameObjectUtility.SetStaticEditorFlags(go, StaticEnvFlags);
                return go;
            }

            private static void ScaleAndGroundToHeight(GameObject go, float groundY, float targetHeight)
            {
                var skinned = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < skinned.Length; i++)
                    skinned[i].updateWhenOffscreen = true;

                var animators = go.GetComponentsInChildren<Animator>(true);
                for (int i = 0; i < animators.Length; i++)
                {
                    animators[i].cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animators[i].applyRootMotion = false;
                }

                var renderers = go.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) return;

                Physics.SyncTransforms();
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                if (b.size.y > 0.001f && targetHeight > 0.01f)
                {
                    float factor = targetHeight / b.size.y;
                    go.transform.localScale *= factor;
                }

                // Recompute grounded bottom AFTER final scale & rotation
                Physics.SyncTransforms();
                b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                float dy = groundY - b.min.y;
                go.transform.position += new Vector3(0f, dy, 0f);
            }
        }
    }
}
