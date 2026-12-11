using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Construtor Oficial da Cena Scene_KharDun_CenarioC ("Cidade do Koor & Covil do Colosso Subterrâneo", Grade 60×44):
    /// - Entrada a Leste (Portal vindo do Cenário B -> Spawn com 1º parceiro).
    /// - Sudeste: "Cidade do Koor" (zona segura vermelha no esboço) com o Abrigo das Crias e Feridos da Tribo de Korr,
    ///   Checkpoint e "O Anão" (1º NPC comerciante: compra/vende itens, 5× Vida + 5× Mana com +50% de preço!).
    /// - Centro: Loop Superior e Loop Inferior em torno do pilar rochoso central, com 5 encontros (E1..E5, Lv.4-5)
    ///   e 2 baús (Norte e Sul) + atalho diagonal ligando a Cidade do Koor ao cruzamento sul (E5).
    /// - Portão Oeste: Mini-Chefe (estrela, Lv.5).
    /// - Extremo Oeste (vertical): Câmara do BOSS Colosso Subterrâneo (Lv.6), Fenda de Magma (fragmento de cristal)
    ///   e Galeria Lateral Desabando rumo ao abrigo de Korr!
    /// </summary>
    public static class KharDunCenarioCBuilder
    {
        public const string ScenePath = "Assets/Scenes/Scene_KharDun_CenarioC.unity";
        public const string TopDownPrintPath = "D:/Planet Discover/BlenderSource/Renders/khardun_cenarioC_blockout_topdown.png";

        [MenuItem("Planet Discover/Khar-Dûn/1-2. Gerar Scene_KharDun_CenarioC (Blockout 60x44 + Print de Cima)")]
        public static void BuildCenarioCBlockoutSceneMenu()
        {
            BuildCenarioCBlockoutSceneInternal();
        }

        public static void BuildCenarioCBlockoutSceneBatch()
        {
            BuildCenarioCBlockoutSceneInternal();
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        public static void BuildCenarioCBlockoutSceneInternal()
        {
            var grid = KharDunCenarioCGridData.Build();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var rootEnv = new GameObject("00_Lighting_And_Cameras");
            var rootFloor = new GameObject("01_Cavern_Walkable_60x44");
            var rootWalls = new GameObject("02_CavernRock_And_MagmaRift");
            var rootStory = new GameObject("03_CidadeDoKoor_Boss_And_Setpieces");
            var rootMarkers = new GameObject("04_Legend_Markers_Blockout");
            var rootSockets = new GameObject("05_Sockets_And_Triggers");

            // Clima profundo de raiz planetária (luz de cristais na Cidade do Koor + brilho de magma na Fenda oeste, sem fogo artificial!)
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.18f, 0.14f, 0.19f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.08f, 0.05f, 0.09f);
            RenderSettings.fogDensity = 0.0045f;

            var dirGo = new GameObject("DirectionalLight_DeepCavern");
            dirGo.transform.SetParent(rootEnv.transform);
            dirGo.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            var dirLight = dirGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(0.92f, 0.78f, 0.72f);
            dirLight.intensity = 1.05f;
            dirLight.shadows = LightShadows.Soft;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(rootEnv.transform);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.03f, 0.06f, 1f);
            cam.fieldOfView = 42f;
            int spawnGx = KharDunCenarioCGridData.LegacyOffsetX + 52;
            int spawnGy = KharDunCenarioCGridData.LegacyOffsetY + 17;
            Vector3 spawnW = new Vector3(
                KharDunCenarioCGridData.GridToWorldX(spawnGx),
                grid.GetWorldYAt(spawnGx, spawnGy),
                KharDunCenarioCGridData.GridToWorldZ(spawnGy));
            camGo.transform.position = spawnW + new Vector3(12f, 15f, -12f);
            camGo.transform.LookAt(spawnW);

            var matCache = new Dictionary<string, Material>();
            Material GetMat(string key, Color col, float emissive = 0f)
            {
                if (matCache.TryGetValue(key, out var m)) return m;
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                m = new Material(sh) { name = "Mat_CavC_" + key };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
                if (m.HasProperty("_Color")) m.SetColor("_Color", col);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.28f);
                if (emissive > 0.01f && m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", col * emissive);
                }
                matCache[key] = m;
                return m;
            }

            // Agrupa tiles por (Kind, Elev)
            var batches = new Dictionary<(KharDunCenarioCTileKind kind, int elev), List<(int x, int y)>>();
            for (int x = 0; x < KharDunCenarioCGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioCGridData.Height; y++)
            {
                var key = (grid.Kinds[x, y], grid.ElevationSteps[x, y]);
                if (!batches.TryGetValue(key, out var list))
                    batches[key] = list = new List<(int, int)>();
                list.Add((x, y));
            }

            foreach (var kv in batches)
            {
                var kind = kv.Key.kind;
                int elev = kv.Key.elev;
                Color col = ResolveTileColor(kind, elev);
                float em = kind == KharDunCenarioCTileKind.MagmaRift ? 0.95f : 0f;
                Transform targetParent = (kind == KharDunCenarioCTileKind.CavernRock || kind == KharDunCenarioCTileKind.MagmaRift)
                    ? rootWalls.transform
                    : rootFloor.transform;

                BuildMergedBlockMesh(
                    $"CavC_{kind}_Lv{elev}",
                    targetParent,
                    kv.Value,
                    elev,
                    kind == KharDunCenarioCTileKind.CavernRock || kind == KharDunCenarioCTileKind.MagmaRift,
                    GetMat($"{kind}_{elev}", col, em));
            }

            // Sockets + marcadores visuais + triggers da história
            foreach (var s in grid.Sockets)
            {
                Vector3 pos = new Vector3(
                    KharDunCenarioCGridData.GridToWorldX(s.GridX),
                    grid.GetWorldYAt(s.GridX, s.GridY),
                    KharDunCenarioCGridData.GridToWorldZ(s.GridY));

                var sockGo = new GameObject(s.Name);
                sockGo.transform.SetParent(rootSockets.transform);
                sockGo.transform.position = pos;
                sockGo.transform.rotation = Quaternion.Euler(0f, s.YawDegrees, 0f);

                if (s.Category == KharDunCenarioCSocketCategory.CollapsingGalleryTrigger)
                {
                    var box = sockGo.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    box.size = new Vector3(6.0f, 4.5f, 6.0f);
                    box.center = new Vector3(0f, 2.2f, 0f);
                }

                CreateMarker(s, pos, rootStory.transform, rootMarkers.transform, GetMat);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Application.dataPath, "..", ScenePath)));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();

            CaptureTopDownPrint(TopDownPrintPath);
            Debug.Log($"[KharDunCenarioCBuilder] Cena salva em {ScenePath} | Sockets: {grid.Sockets.Count} | Print: {TopDownPrintPath}");
        }

        private static Color ResolveTileColor(KharDunCenarioCTileKind kind, int elev)
        {
            float lift = Mathf.Max(0, elev) * 0.055f;
            switch (kind)
            {
                case KharDunCenarioCTileKind.CavernRock:        return new Color(0.11f, 0.11f, 0.15f);
                case KharDunCenarioCTileKind.EntryPortal:       return new Color(0.46f + lift, 0.24f + lift, 0.62f + lift);
                case KharDunCenarioCTileKind.CidadeDoKoor:      return new Color(0.62f + lift, 0.26f + lift, 0.24f + lift);
                case KharDunCenarioCTileKind.Corridor:          return new Color(0.26f + lift, 0.42f + lift, 0.56f + lift);
                case KharDunCenarioCTileKind.EncounterArena:    return new Color(0.32f + lift, 0.48f + lift, 0.62f + lift);
                case KharDunCenarioCTileKind.ChestPocket:       return new Color(0.66f + lift, 0.56f + lift, 0.22f + lift);
                case KharDunCenarioCTileKind.MiniBossArena:     return new Color(0.54f + lift, 0.24f + lift, 0.48f + lift);
                case KharDunCenarioCTileKind.BossArena:         return new Color(0.56f + lift, 0.46f + lift, 0.20f + lift);
                case KharDunCenarioCTileKind.MagmaRift:         return new Color(0.96f, 0.26f, 0.06f);
                case KharDunCenarioCTileKind.CollapsingGallery: return new Color(0.52f + lift, 0.34f + lift, 0.22f + lift);
                default:                                        return Color.gray;
            }
        }

        private static void BuildMergedBlockMesh(string name, Transform parent, List<(int x, int y)> tiles, int elev, bool flush, Material mat)
        {
            if (tiles == null || tiles.Count == 0) return;
            float ts = KharDunCenarioCGridData.TileSizeMeters;
            float topY = KharDunCenarioCGridData.StepToWorldY(elev);
            float botY = -3.6f;
            float half = flush ? ts * 0.5f : ts * 0.486f;

            var verts = new List<Vector3>(tiles.Count * 24);
            var norms = new List<Vector3>(tiles.Count * 24);
            var uvs = new List<Vector2>(tiles.Count * 24);
            var tris = new List<int>(tiles.Count * 36);

            for (int i = 0; i < tiles.Count; i++)
            {
                float cx = KharDunCenarioCGridData.GridToWorldX(tiles[i].x);
                float cz = KharDunCenarioCGridData.GridToWorldZ(tiles[i].y);
                AddBox(verts, norms, uvs, tris, cx - half, cx + half, botY, topY, cz - half, cz + half);
            }

            var mesh = new Mesh { name = name + "_Mesh" };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static void AddBox(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t,
            float x0, float x1, float y0, float y1, float z0, float z1)
        {
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                int i0 = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                n.Add(normal); n.Add(normal); n.Add(normal); n.Add(normal);
                uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
                t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 2);
                t.Add(i0); t.Add(i0 + 2); t.Add(i0 + 3);
            }
            Quad(new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), Vector3.up);
            Quad(new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0), Vector3.back);
            Quad(new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1), Vector3.forward);
            Quad(new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0), Vector3.left);
            Quad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), Vector3.right);
        }

        private static void CreateMarker(KharDunCenarioCSocketDef s, Vector3 pos, Transform storyParent, Transform markerParent,
            Func<string, Color, float, Material> getMat)
        {
            PrimitiveType prim = PrimitiveType.Cube;
            Vector3 scale = Vector3.one;
            Color col = Color.white;
            float em = 0.65f;
            Transform parent = markerParent;

            switch (s.Category)
            {
                case KharDunCenarioCSocketCategory.EntryPortal:
                    prim = PrimitiveType.Cube; scale = new Vector3(1.8f, 4.6f, 7.0f); col = new Color(0.76f, 0.25f, 0.96f); em = 1.0f; parent = storyParent;
                    break;
                case KharDunCenarioCSocketCategory.PlayerSpawn:
                    prim = PrimitiveType.Cylinder; scale = new Vector3(2.0f, 0.25f, 2.0f); col = new Color(0.20f, 0.95f, 0.45f); em = 0.85f;
                    break;
                case KharDunCenarioCSocketCategory.PartnerSpawn:
                    prim = PrimitiveType.Cylinder; scale = new Vector3(1.6f, 0.25f, 1.6f); col = new Color(0.32f, 0.92f, 0.82f); em = 0.85f;
                    break;
                case KharDunCenarioCSocketCategory.DwarfMerchantNpc:
                    prim = PrimitiveType.Cube; scale = new Vector3(3.2f, 2.6f, 3.2f); col = new Color(1.0f, 0.80f, 0.18f); em = 1.0f; parent = storyParent;
                    break;
                case KharDunCenarioCSocketCategory.KorrShelter:
                    prim = PrimitiveType.Cube; scale = new Vector3(5.2f, 2.8f, 3.6f); col = new Color(0.95f, 0.42f, 0.34f); em = 0.75f; parent = storyParent;
                    break;
                case KharDunCenarioCSocketCategory.Checkpoint:
                    prim = PrimitiveType.Cylinder; scale = new Vector3(1.5f, 2.4f, 1.5f); col = new Color(0.20f, 0.92f, 1.0f); em = 0.9f;
                    break;
                case KharDunCenarioCSocketCategory.EncounterEnemy:
                    prim = PrimitiveType.Capsule; scale = new Vector3(1.25f, 1.25f, 1.25f); col = new Color(0.88f, 0.22f, 0.56f); em = 0.75f;
                    break;
                case KharDunCenarioCSocketCategory.TreasureChest:
                    prim = PrimitiveType.Cube; scale = new Vector3(2.0f, 1.5f, 1.6f); col = new Color(1.0f, 0.88f, 0.22f); em = 0.95f;
                    break;
                case KharDunCenarioCSocketCategory.MiniBoss:
                    prim = PrimitiveType.Sphere; scale = new Vector3(2.8f, 2.8f, 2.8f); col = new Color(0.95f, 0.16f, 0.62f); em = 1.0f; parent = storyParent;
                    break;
                case KharDunCenarioCSocketCategory.FinalBoss:
                    prim = PrimitiveType.Cube; scale = new Vector3(5.2f, 6.2f, 6.4f); col = new Color(1.0f, 0.94f, 0.25f); em = 1.15f; parent = storyParent;
                    break;
                case KharDunCenarioCSocketCategory.MagmaRiftCrystal:
                    prim = PrimitiveType.Capsule; scale = new Vector3(1.8f, 2.6f, 1.8f); col = new Color(0.22f, 1.0f, 0.88f); em = 1.2f; parent = storyParent;
                    break;
                case KharDunCenarioCSocketCategory.CollapsingGalleryTrigger:
                    prim = PrimitiveType.Cube; scale = new Vector3(3.6f, 1.2f, 3.6f); col = new Color(0.95f, 0.45f, 0.12f); em = 0.85f; parent = storyParent;
                    break;
                default:
                    return;
            }

            var go = GameObject.CreatePrimitive(prim);
            go.name = "Blockout_" + s.Name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos + Vector3.up * (scale.y * 0.5f);
            go.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = getMat("MkC_" + s.Category, col, em);
        }

        private static void CaptureTopDownPrint(string outPngPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(outPngPath));
            float mapW = KharDunCenarioCGridData.Width * KharDunCenarioCGridData.TileSizeMeters;
            float mapH = KharDunCenarioCGridData.Height * KharDunCenarioCGridData.TileSizeMeters;

            var camGo = new GameObject("_TempTopDownCamC");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = mapH * 0.56f;
            cam.aspect = 16f / 11f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.02f, 0.05f, 1f);
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 200f;
            camGo.transform.position = new Vector3(mapW * 0.5f, 62f, mapH * 0.5f);
            camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            const int resW = 1920;
            const int resH = 1320;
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
            UnityEngine.Object.DestroyImmediate(camGo);
        }
    }
}
