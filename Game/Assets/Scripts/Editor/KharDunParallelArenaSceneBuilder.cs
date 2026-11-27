using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Construtor Oficial das 3 Arenas Paralelas Limpas de Combate da 1ª Fase (Khar-Dûn):
    /// 1) Scene_Arena_KharDun_CenarioA.unity (38×38m · Mapa Inicial — Cratera da Nave)
    /// 2) Scene_Arena_KharDun_CenarioC.unity (42×42m · Mapa do Boss / General Colosso de Pedra)
    /// 3) Scene_Arena_KharDun_Boss.unity     (60×60m · Arena GIGANTE do BOSS Caranguejo Cósmico!)
    ///
    /// - Terreno limpo esculpido no Blender com textura 2K PBR seamless (basalto vulcânico com veios cristalinos + normal map) e MeshCollider real.
    /// - Saia de horizonte cósmico-obsidiana (320×320m) eliminando 100% bordas flutuantes ou buracos de vazio.
    /// - Iluminação AAA URP Trilight + Key/Rim + ACES PostFX harmonizados com a atmosfera de Khar-Dûn (dramática e super legível).
    /// - Configura automaticamente `boss_colosso_caranguejo_cosmico.fbx` em Legacy Animation (10 clipes), aterramento exato via Bounds.min.y,
    ///   `updateWhenOffscreen = true` e `AlwaysAnimate`!
    /// - Registra todas as 3 arenas no EditorBuildSettings!
    /// </summary>
    public static class KharDunParallelArenaSceneBuilder
    {
        public const string ArenasModelsRoot = "Assets/Resources/Models/KharDun/Arenas";
        public const string BossFbxPath = "Assets/Resources/Models/KharDun/boss_colosso_caranguejo_cosmico.fbx";
        public const string TexturesRoot = "Assets/Resources/Textures/KharDun";
        public const string PbrTexturesRoot = "Assets/Resources/Textures/PBR";
        public const string MaterialsRoot = "Assets/Resources/Materials/KharDun";
        public const string MeshesRoot = "Assets/Resources/Meshes/KharDun";

        private static readonly StaticEditorFlags StaticArenaFlags =
            StaticEditorFlags.ContributeGI |
            StaticEditorFlags.ReflectionProbeStatic;

        [MenuItem("Planet Discover/Khar-Dûn/12. Gerar as 3 Arenas Paralelas Limpas de Combate (A, C e BOSS)")]
        public static void BuildAllThreeParallelArenasMenu()
        {
            BuildAllThreeParallelArenasInternal();
        }

        public static void BuildAllThreeParallelArenasBatch()
        {
            BuildAllThreeParallelArenasInternal();
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        public static void BuildAllThreeParallelArenasInternal()
        {
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Resources", "Materials", "KharDun"));
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Resources", "Meshes", "KharDun"));
            ConfigureCrabBossFbxImporterForAllTenClips();

            // 1) Arena Cenário A (38×38m · Cratera vulcânica noturna de alto contraste)
            BuildCleanArenaScene(
                ParallelCombatArenaKind.KharDun_CenarioA,
                "arena_khardun_cenarioA.fbx",
                floorTint: new Color(0.84f, 0.80f, 0.78f),
                horizonTint: new Color(0.24f, 0.26f, 0.32f),
                ambientSky: new Color(0.30f, 0.36f, 0.46f),
                ambientEquator: new Color(0.24f, 0.21f, 0.24f),
                ambientGround: new Color(0.11f, 0.10f, 0.14f),
                fogColor: new Color(0.065f, 0.088f, 0.145f),
                keyLightColor: new Color(0.98f, 0.88f, 0.78f),
                keyIntensity: 1.30f,
                rimLightColor: new Color(0.46f, 0.72f, 0.98f),
                rimIntensity: 0.54f,
                accentColorA: new Color(0.30f, 0.90f, 1.0f),
                accentColorB: new Color(1.0f, 0.72f, 0.36f),
                spawnBossPreview: false);

            // 2) Arena Cenário C (42×42m · Raízes de Koor — obsidiana índigo-violeta + rim ciano/âmbar)
            BuildCleanArenaScene(
                ParallelCombatArenaKind.KharDun_CenarioC,
                "arena_khardun_cenarioC.fbx",
                floorTint: new Color(0.76f, 0.78f, 0.88f),
                horizonTint: new Color(0.16f, 0.15f, 0.24f),
                ambientSky: new Color(0.26f, 0.26f, 0.38f),
                ambientEquator: new Color(0.19f, 0.17f, 0.26f),
                ambientGround: new Color(0.09f, 0.08f, 0.14f),
                fogColor: new Color(0.048f, 0.042f, 0.085f),
                keyLightColor: new Color(0.90f, 0.82f, 0.96f),
                keyIntensity: 1.24f,
                rimLightColor: new Color(0.38f, 0.76f, 1.0f),
                rimIntensity: 0.56f,
                accentColorA: new Color(0.32f, 0.88f, 1.0f),
                accentColorB: new Color(0.86f, 0.44f, 1.0f),
                spawnBossPreview: false);

            // 3) Arena BOSS (60×60m · Covil do Caranguejo Cósmico — obsidiana cósmica + violeta/ciano/magma rim!)
            BuildCleanArenaScene(
                ParallelCombatArenaKind.KharDun_Boss,
                "arena_khardun_boss.fbx",
                floorTint: new Color(0.74f, 0.72f, 0.86f),
                horizonTint: new Color(0.14f, 0.10f, 0.22f),
                ambientSky: new Color(0.28f, 0.22f, 0.40f),
                ambientEquator: new Color(0.20f, 0.15f, 0.28f),
                ambientGround: new Color(0.10f, 0.07f, 0.14f),
                fogColor: new Color(0.046f, 0.028f, 0.080f),
                keyLightColor: new Color(0.94f, 0.82f, 1.0f),
                keyIntensity: 1.28f,
                rimLightColor: new Color(0.36f, 0.84f, 1.0f),
                rimIntensity: 0.60f,
                accentColorA: new Color(0.74f, 0.36f, 1.0f),
                accentColorB: new Color(0.28f, 0.94f, 1.0f),
                spawnBossPreview: true);

            EnsureAllParallelArenasInBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[KharDunParallelArenaSceneBuilder] As 3 Arenas Paralelas Limpas (A, C e BOSS 60x60m) foram geradas com PBR 2K, Horizonte Cósmico, ACES e BuildSettings!");
        }

        private static void ConfigureCrabBossFbxImporterForAllTenClips()
        {
            var importer = AssetImporter.GetAtPath(BossFbxPath) as ModelImporter;
            if (importer == null) return;

            bool changed = false;
            if (importer.animationType != ModelImporterAnimationType.Legacy)
            {
                importer.animationType = ModelImporterAnimationType.Legacy;
                changed = true;
            }
            if (!importer.importAnimation)
            {
                importer.importAnimation = true;
                changed = true;
            }
            if (changed)
            {
                importer.SaveAndReimport();
                Debug.Log("[KharDunParallelArenaSceneBuilder] Boss FBX configurado em Legacy Animation com todos os 10 clipes!");
            }
        }

        private static void BuildCleanArenaScene(
            ParallelCombatArenaKind kind,
            string fbxFileName,
            Color floorTint,
            Color horizonTint,
            Color ambientSky,
            Color ambientEquator,
            Color ambientGround,
            Color fogColor,
            Color keyLightColor,
            float keyIntensity,
            Color rimLightColor,
            float rimIntensity,
            Color accentColorA,
            Color accentColorB,
            bool spawnBossPreview)
        {
            var desc = ParallelCombatDimensionSystem.GetDescriptor(kind);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var rootEnv = new GameObject("00_Arena_Lighting_Camera");
            var rootTerrain = new GameObject("01_Clean_Sculpted_Arena_Floor");
            var rootSpawns = new GameObject("02_Party5_And_Enemy_Spawns");

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = kind == ParallelCombatArenaKind.KharDun_Boss ? 0.0024f : 0.0030f;

            // Luz direcional principal + contra-luz fria AAA (zero fogo, leitura tática 100% nítida!)
            var keyLightGo = new GameObject("DirectionalLight_ArenaKey");
            keyLightGo.transform.SetParent(rootEnv.transform, false);
            keyLightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            var keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = keyLightColor;
            keyLight.intensity = keyIntensity;
            keyLight.shadows = LightShadows.Soft;
            keyLight.shadowStrength = 0.68f;

            var fillLightGo = new GameObject("DirectionalLight_ArenaRim");
            fillLightGo.transform.SetParent(rootEnv.transform, false);
            fillLightGo.transform.rotation = Quaternion.Euler(54f, 145f, 0f);
            var fillLight = fillLightGo.AddComponent<Light>();
            fillLight.type = LightType.Directional;
            fillLight.color = rimLightColor;
            fillLight.intensity = rimIntensity;
            fillLight.shadows = LightShadows.None;

            // Post-process AAA URP (ACES + Bloom calibrado + Vinheta suave + contraste nítido)
            var volGo = new GameObject("ArenaPostProcessVolume");
            volGo.transform.SetParent(rootEnv.transform, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.26f);
            bloom.threshold.Override(1.32f);
            bloom.scatter.Override(0.45f);
            bloom.highQualityFiltering.Override(true);

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.18f);
            vig.smoothness.Override(0.48f);
            vig.color.Override(new Color(0.01f, 0.015f, 0.03f));

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.02f);
            colorAdj.saturation.Override(6f);
            colorAdj.contrast.Override(10f);
            colorAdj.colorFilter.Override(Color.white);

            vol.sharedProfile = profile;

            // Câmera tática
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(rootEnv.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = fogColor;
            cam.fieldOfView = 40f;
            var urpData = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpData.renderPostProcessing = true;
            float camDist = kind == ParallelCombatArenaKind.KharDun_Boss ? 32f : 26f;
            Quaternion camRot = Quaternion.Euler(40f, -35f, 0f);
            camGo.transform.position = -(camRot * Vector3.forward) * camDist;
            camGo.transform.LookAt(Vector3.up * 1.4f);

            // Runtime Controller da Arena Paralela
            var ctrl = rootEnv.AddComponent<ParallelCombatArenaController>();
            ctrl.ArenaKind = kind;
            ctrl.ArenaCamera = cam;
            ctrl.CameraDistance = camDist;

            // 0. Saia de horizonte cósmico-obsidiana (320×320m abaixo da arena -> ZERO bordas flutuantes!)
            Material horizonMat = LoadOrCreateArenaFloorMaterial($"Mat_ParallelArena_{kind}_Horizon", horizonTint, smoothness: 0.14f);
            CreateArenaHorizonSkirt(rootTerrain.transform, $"ArenaHorizonSkirt_{kind}", 320f, -1.8f, horizonMat);

            // 1. Terreno limpo esculpido no Blender (2K PBR basalto com veios cristalinos + normal map + MeshCollider!)
            Material floorMat = LoadOrCreateArenaFloorMaterial($"Mat_ParallelArena_{kind}", floorTint, smoothness: 0.28f);
            string fbxPath = $"{ArenasModelsRoot}/{fbxFileName}";
            var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxPrefab != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
                inst.name = Path.GetFileNameWithoutExtension(fbxFileName);
                inst.transform.SetParent(rootTerrain.transform, false);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.identity;

                foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    mr.sharedMaterial = floorMat;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                }
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh != null && mf.gameObject.GetComponent<MeshCollider>() == null)
                        mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                }
                foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticArenaFlags);
            }
            else
            {
                var fallback = GameObject.CreatePrimitive(PrimitiveType.Plane);
                fallback.name = "FallbackCleanFloor";
                fallback.transform.SetParent(rootTerrain.transform, false);
                float s = desc.SizeMeters / 10f;
                fallback.transform.localScale = new Vector3(s, 1f, s);
                fallback.GetComponent<MeshRenderer>().sharedMaterial = floorMat;
                if (fallback.GetComponent<MeshCollider>() == null)
                    fallback.AddComponent<MeshCollider>();
            }

            // 2. Luzes pontuais sutis nas quinas/platôs do perímetro (zero obstáculos no centro, leitura tática AAA!)
            float perimeterR = desc.PlayableHalfExtent + 1.5f;
            Vector3[] accentOffsets =
            {
                new Vector3(-perimeterR, 4.2f,  perimeterR * 0.72f),
                new Vector3( perimeterR, 4.2f,  perimeterR * 0.72f),
                new Vector3(-perimeterR, 4.2f, -perimeterR * 0.72f),
                new Vector3( perimeterR, 4.2f, -perimeterR * 0.72f),
            };
            for (int i = 0; i < accentOffsets.Length; i++)
            {
                var lg = new GameObject($"Light_ArenaPerimeter_{i:00}");
                lg.transform.SetParent(rootEnv.transform, false);
                lg.transform.position = accentOffsets[i];
                var pl = lg.AddComponent<Light>();
                pl.type = LightType.Point;
                pl.color = (i % 2 == 0) ? accentColorA : accentColorB;
                pl.range = kind == ParallelCombatArenaKind.KharDun_Boss ? 34f : 24f;
                pl.intensity = kind == ParallelCombatArenaKind.KharDun_Boss ? 11.5f : 8.0f;
                pl.shadows = LightShadows.None;
            }

            Physics.SyncTransforms();

            // 3. Marcadores oficiais dos 5 slots de Heróis (Party 5!) e Inimigos/Boss
            var partySpawns = ParallelCombatDimensionSystem.GetPartySpawnPositions(kind, 5);
            for (int i = 0; i < partySpawns.Count; i++)
            {
                var sp = new GameObject($"Spawn_PartyHero_{i + 1}");
                sp.transform.SetParent(rootSpawns.transform, false);
                sp.transform.position = new Vector3(partySpawns[i].X, partySpawns[i].Y, partySpawns[i].Z);
            }

            var enemySpawns = ParallelCombatDimensionSystem.GetEnemySpawnPositions(kind, spawnBossPreview ? 1 : 4, spawnBossPreview);
            for (int i = 0; i < enemySpawns.Count; i++)
            {
                var sp = new GameObject(spawnBossPreview ? "Spawn_Boss_ColossoCaranguejo" : $"Spawn_Enemy_{i + 1}");
                sp.transform.SetParent(rootSpawns.transform, false);
                sp.transform.position = new Vector3(enemySpawns[i].X, enemySpawns[i].Y, enemySpawns[i].Z);
                sp.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            }

            // 4. Na Arena do BOSS, instancia o modelo 3D animado real do Caranguejo Cósmico aterrado via Bounds.min.y!
            if (spawnBossPreview)
            {
                var bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossFbxPath);
                if (bossPrefab != null)
                {
                    var bossInst = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab);
                    bossInst.name = "Boss_Colosso_Caranguejo_Cosmico";
                    bossInst.transform.SetParent(rootSpawns.transform, false);
                    var bsp = enemySpawns[0];
                    bossInst.transform.position = new Vector3(bsp.X, bsp.Y, bsp.Z);
                    bossInst.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

                    // Garante SkinnedMeshRenderer sempre visível (updateWhenOffscreen) e Animator AlwaysAnimate!
                    foreach (var smr in bossInst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        smr.updateWhenOffscreen = true;
                    foreach (var anim in bossInst.GetComponentsInChildren<Animator>(true))
                    {
                        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                        anim.applyRootMotion = false;
                    }

                    Physics.SyncTransforms();
                    var renderers = bossInst.GetComponentsInChildren<Renderer>(true);
                    if (renderers.Length > 0)
                    {
                        Bounds b = renderers[0].bounds;
                        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                        if (b.size.y > 0.01f) bossInst.transform.localScale *= (5.8f / b.size.y);

                        // Aterramento exato via Bounds.min.y APÓS escala e rotação (elimina flutuação de +1.10m do pivô do FBX!)
                        Physics.SyncTransforms();
                        b = renderers[0].bounds;
                        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                        float groundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(
                            new Vector3(bsp.X, bsp.Y, bsp.Z), bsp.Y, bossInst.transform, null);
                        bossInst.transform.position += new Vector3(0f, groundY - b.min.y, 0f);
                    }

                    Material bossMat = LoadOrCreateCosmicCrabBossMaterial();
                    foreach (var r in renderers)
                    {
                        r.sharedMaterial = bossMat;
                        r.shadowCastingMode = ShadowCastingMode.On;
                        r.receiveShadows = true;
                    }
                    bossInst.AddComponent<KharDunCrabBossController>();

                    // Luzes dramáticas dedicadas destacando o Boss Caranguejo Cósmico no centro-norte da arena 60×60m
                    var bossKeyGo = new GameObject("Light_BossArena_Spotlight");
                    bossKeyGo.transform.SetParent(rootEnv.transform, false);
                    bossKeyGo.transform.position = new Vector3(bsp.X + 4.0f, bsp.Y + 7.5f, bsp.Z - 4.5f);
                    var bpl = bossKeyGo.AddComponent<Light>();
                    bpl.type = LightType.Point;
                    bpl.color = new Color(0.55f, 0.88f, 1.0f);
                    bpl.range = 38f;
                    bpl.intensity = 15f;
                    bpl.shadows = LightShadows.None;
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Application.dataPath, "..", desc.SceneAssetPath)));
            EditorSceneManager.SaveScene(scene, desc.SceneAssetPath);
            Debug.Log($"[KharDunParallelArenaSceneBuilder] Cena limpa salva: {desc.SceneAssetPath} ({desc.SizeMeters}x{desc.SizeMeters}m)");
        }

        private static void CreateArenaHorizonSkirt(Transform parent, string name, float sizeMeters, float yPos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, yPos, 0f);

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
            GameObjectUtility.SetStaticEditorFlags(go, StaticArenaFlags);
        }

        private static Material LoadOrCreateArenaFloorMaterial(string matName, Color tint, float smoothness = 0.28f)
        {
            string matPath = $"{MaterialsRoot}/{matName}.mat";
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            // Textura 2K PBR 100% seamless (basalto obsidiana-ciano com veios cristalinos; nunca o atlas UV antigo!)
            var floorAlb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PbrTexturesRoot}/ground_pbr_03_crystal_vein_bedrock.jpg")
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{PbrTexturesRoot}/ground_rock.jpg")
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesRoot}/khardun_stone_floor_albedo.png");
            var floorNrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PbrTexturesRoot}/ground_pbr_03_crystal_vein_bedrock_normal.png")
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{PbrTexturesRoot}/ground_rock_normal.png")
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesRoot}/khardun_stone_floor_normal.png");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            bool isNew = mat == null;
            if (isNew) mat = new Material(urpLit) { name = matName };
            mat.shader = urpLit;
            mat.enableInstancing = true;
            if (floorAlb != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", floorAlb);
                mat.SetTextureScale("_BaseMap", Vector2.one);
                mat.SetTextureOffset("_BaseMap", Vector2.zero);
            }
            if (floorNrm != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", floorNrm);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.05f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.10f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            if (isNew) AssetDatabase.CreateAsset(mat, matPath);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material LoadOrCreateCosmicCrabBossMaterial()
        {
            string matPath = $"{MaterialsRoot}/Mat_Boss_CosmicCrab_ObsidianCrystal.mat";
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var albTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PbrTexturesRoot}/ground_pbr_03_crystal_vein_bedrock.jpg")
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesRoot}/boss_colosso_subterraneo_albedo.png");
            var bumpTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PbrTexturesRoot}/ground_pbr_03_crystal_vein_bedrock_normal.png")
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{PbrTexturesRoot}/ground_rock_normal.png");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            bool isNew = mat == null;
            if (isNew) mat = new Material(urpLit) { name = "Mat_Boss_CosmicCrab_ObsidianCrystal" };
            mat.shader = urpLit;
            mat.enableInstancing = true;
            if (albTex != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", albTex);
                mat.SetTextureScale("_BaseMap", new Vector2(2f, 2f));
                mat.SetTextureOffset("_BaseMap", Vector2.zero);
            }
            if (bumpTex != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", bumpTex);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.95f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.46f, 0.36f, 0.64f));
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.46f, 0.36f, 0.64f));
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.54f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.66f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                if (albTex != null && mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", albTex);
                mat.SetColor("_EmissionColor", new Color(0.48f, 0.24f, 0.92f) * 0.34f);
            }

            if (isNew) AssetDatabase.CreateAsset(mat, matPath);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        public static void EnsureParallelArenasInBuildSettings()
        {
            EnsureAllParallelArenasInBuildSettings();
        }

        public static void EnsureAllParallelArenasInBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool changed = false;
            foreach (var arena in ParallelCombatDimensionSystem.Phase1Arenas)
            {
                int idx = list.FindIndex(s => string.Equals(s.path, arena.SceneAssetPath, StringComparison.OrdinalIgnoreCase));
                if (idx < 0)
                {
                    list.Add(new EditorBuildSettingsScene(arena.SceneAssetPath, true));
                    changed = true;
                }
                else if (!list[idx].enabled)
                {
                    list[idx].enabled = true;
                    changed = true;
                }
            }
            if (changed) EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
