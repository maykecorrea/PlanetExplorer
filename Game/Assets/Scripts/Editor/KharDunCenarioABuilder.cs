using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Construtor Oficial da Cena Scene_KharDun_CenarioA (Etapas 1 e 2: Grade 72×44 + Blockout de Aprovação + Sockets).
    /// Gera a cena Unity real + captura print ortográfico de cima para aprovação do Mayke ANTES do dressing 3D!
    /// </summary>
    public static class KharDunCenarioABuilder
    {
        public const string ScenePath = "Assets/Scenes/Scene_KharDun_CenarioA.unity";
        public const string TopDownPrintPath = "D:/Planet Discover/BlenderSource/Renders/khardun_cenarioA_blockout_topdown.png";

        [MenuItem("Planet Discover/Khar-Dûn/1-2. Gerar Scene_KharDun_CenarioA (Blockout 72x44 + Print de Cima)")]
        public static void BuildCenarioABlockoutSceneMenu()
        {
            BuildCenarioABlockoutSceneInternal();
        }

        public static void BuildCenarioABlockoutSceneBatch()
        {
            BuildCenarioABlockoutSceneInternal();
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        public static void BuildCenarioABlockoutSceneInternal()
        {
            var grid = KharDunCenarioAGridData.Build();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Raízes organizadas da cena
            var rootEnv = new GameObject("00_Lighting_And_Cameras");
            var rootFloor = new GameObject("01_Walkable_Blockout_72x44");
            var rootCliffs = new GameObject("02_RockCliffs_NonWalkable");
            var rootWest = new GameObject("03_West_CrashSite_Camp");
            var rootMarkers = new GameObject("04_Legend_Markers_Blockout");
            var rootSockets = new GameObject("05_Sockets_And_Triggers");

            // 1. Iluminação noturna de ferrugem + Câmera tática 3/4 (38°)
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.24f, 0.16f, 0.15f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.16f, 0.09f, 0.08f);
            RenderSettings.fogDensity = 0.0045f;

            var dirGo = new GameObject("DirectionalLight_KharDunNight");
            dirGo.transform.SetParent(rootEnv.transform);
            dirGo.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            var dirLight = dirGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(0.95f, 0.62f, 0.52f);
            dirLight.intensity = 1.15f;
            dirLight.shadows = LightShadows.Soft;

            // Câmera Tática 3/4 principal (38° de inclinação) apontando para o Spawn/Nave
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(rootEnv.transform);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.05f, 0.05f, 1f);
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 260f;
            Vector3 spawnWorld = new Vector3(
                KharDunCenarioAGridData.GridToWorldX(11),
                grid.GetWorldYAt(11, 21),
                KharDunCenarioAGridData.GridToWorldZ(21));
            camGo.transform.position = spawnWorld + new Vector3(-11f, 14f, -13f);
            camGo.transform.LookAt(spawnWorld);

            // Materiais de blockout por zona / altura (shader URP Lit com fallback seguro)
            var matCache = new Dictionary<string, Material>();
            Material GetMat(string key, Color col, float emissiveBoost = 0f)
            {
                if (matCache.TryGetValue(key, out var m)) return m;
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                m = new Material(sh) { name = "Mat_Blockout_" + key };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
                if (m.HasProperty("_Color")) m.SetColor("_Color", col);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
                if (emissiveBoost > 0.01f && m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", col * emissiveBoost);
                }
                matCache[key] = m;
                return m;
            }

            // 2. Gera malhas mescladas leves por (TileKind, Elevation) para a grade 72×44 (zero peso na cena!)
            var walkableBatches = new Dictionary<(KharDunTileKind kind, int elev), List<(int x, int y)>>();
            var cliffBatches = new Dictionary<int, List<(int x, int y)>>();

            for (int x = 0; x < KharDunCenarioAGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioAGridData.Height; y++)
            {
                int elev = grid.ElevationSteps[x, y];
                if (grid.Walkable[x, y])
                {
                    var key = (grid.Kinds[x, y], elev);
                    if (!walkableBatches.TryGetValue(key, out var list))
                        walkableBatches[key] = list = new List<(int, int)>();
                    list.Add((x, y));
                }
                else
                {
                    if (!cliffBatches.TryGetValue(elev, out var list))
                        cliffBatches[elev] = list = new List<(int, int)>();
                    list.Add((x, y));
                }
            }

            foreach (var kv in walkableBatches)
            {
                Color baseCol = ResolveWalkableBlockoutColor(kv.Key.kind, kv.Key.elev);
                var mat = GetMat($"W_{kv.Key.kind}_H{kv.Key.elev}", baseCol);
                BuildMergedTileBlockMesh(
                    $"Floor_{kv.Key.kind}_Lv{kv.Key.elev}",
                    rootFloor.transform,
                    kv.Value,
                    kv.Key.elev,
                    isCliff: false,
                    mat);
            }

            foreach (var kv in cliffBatches)
            {
                float shade = Mathf.Lerp(0.16f, 0.07f, (kv.Key - 3) / 3f);
                Color cliffCol = new Color(shade * 1.25f, shade * 0.92f, shade * 0.85f);
                var mat = GetMat($"Cliff_H{kv.Key}", cliffCol);
                BuildMergedTileBlockMesh(
                    $"RockCliff_Mass_Lv{kv.Key}",
                    rootCliffs.transform,
                    kv.Value,
                    kv.Key,
                    isCliff: true,
                    mat);
            }

            // 3. Volumes de blockout para Nave, Acampamento, Arco da Caverna e Legenda visual (Triângulos, Estrelas, Baús, Checkpoints)
            foreach (var s in grid.Sockets)
            {
                Vector3 pos = new Vector3(
                    KharDunCenarioAGridData.GridToWorldX(s.GridX),
                    grid.GetWorldYAt(s.GridX, s.GridY),
                    KharDunCenarioAGridData.GridToWorldZ(s.GridY));

                // Socket oficial com nome exato da Seção 3!
                var sockGo = new GameObject(s.Name);
                sockGo.transform.SetParent(rootSockets.transform);
                sockGo.transform.position = pos;
                sockGo.transform.rotation = Quaternion.Euler(0f, s.YawDegrees, 0f);

                if (s.Category == KharDunSocketCategory.CaveTrigger)
                {
                    var box = sockGo.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    box.size = new Vector3(6.0f, 5.0f, 5.0f);
                    box.center = new Vector3(0f, 2.5f, 0f);
                }

                // Marcador geométrico de blockout legível de cima
                CreateBlockoutMarker(s, pos, rootWest.transform, rootMarkers.transform, GetMat);
            }

            // Salva a cena oficial Scene_KharDun_CenarioA.unity
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Application.dataPath, "..", ScenePath)));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();

            // Captura print ortográfico de cima diretamente da cena Unity para aprovação do Mayke!
            CaptureTopDownBlockoutPrint(grid, TopDownPrintPath);

            Debug.Log($"[KharDunCenarioABuilder] Cena salva em {ScenePath} | Sockets: {grid.Sockets.Count} | Print de cima: {TopDownPrintPath}");
        }

        private static Color ResolveWalkableBlockoutColor(KharDunTileKind kind, int elev)
        {
            float lift = elev * 0.065f;
            switch (kind)
            {
                case KharDunTileKind.WestCrater:     return new Color(0.42f + lift, 0.30f + lift, 0.24f + lift);
                case KharDunTileKind.WestCamp:       return new Color(0.32f + lift, 0.44f + lift, 0.30f + lift);
                case KharDunTileKind.Bifurcation:    return new Color(0.50f + lift, 0.44f + lift, 0.34f + lift);
                case KharDunTileKind.PathNorth:      return new Color(0.30f + lift, 0.42f + lift, 0.56f + lift);
                case KharDunTileKind.PathMid:        return new Color(0.56f + lift, 0.34f + lift, 0.26f + lift);
                case KharDunTileKind.PathSouth:      return new Color(0.34f + lift, 0.48f + lift, 0.44f + lift);
                case KharDunTileKind.ArenaEncounter: return new Color(0.68f + lift, 0.42f + lift, 0.22f + lift);
                case KharDunTileKind.ArenaMiniBoss:  return new Color(0.62f + lift, 0.24f + lift, 0.48f + lift);
                case KharDunTileKind.ChestPocket:    return new Color(0.72f + lift, 0.62f + lift, 0.18f + lift);
                case KharDunTileKind.EastJunction:   return new Color(0.46f + lift, 0.48f + lift, 0.58f + lift);
                case KharDunTileKind.EastCaveArea:   return new Color(0.24f + lift, 0.52f + lift, 0.66f + lift);
                case KharDunTileKind.EastPersonagem: return new Color(0.46f + lift, 0.36f + lift, 0.60f + lift);
                default:                             return Color.gray;
            }
        }

        private static void BuildMergedTileBlockMesh(
            string objName,
            Transform parent,
            List<(int x, int y)> tiles,
            int elev,
            bool isCliff,
            Material mat)
        {
            if (tiles == null || tiles.Count == 0) return;
            float ts = KharDunCenarioAGridData.TileSizeMeters;
            float topY = KharDunCenarioAGridData.StepToWorldY(elev);
            float botY = -0.8f;

            var verts = new List<Vector3>(tiles.Count * 24);
            var norms = new List<Vector3>(tiles.Count * 24);
            var uvs = new List<Vector2>(tiles.Count * 24);
            var tris = new List<int>(tiles.Count * 36);

            // Gap mínimo (0.04m) nos tiles andáveis para a grade 72x44 ficar visível no blockout!
            float half = isCliff ? ts * 0.5f : ts * 0.488f;

            for (int i = 0; i < tiles.Count; i++)
            {
                float cx = KharDunCenarioAGridData.GridToWorldX(tiles[i].x);
                float cz = KharDunCenarioAGridData.GridToWorldZ(tiles[i].y);
                AddBox(verts, norms, uvs, tris, cx - half, cx + half, botY, topY, cz - half, cz + half);
            }

            var mesh = new Mesh { name = objName + "_Mesh" };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
        }

        private static void AddBox(
            List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t,
            float x0, float x1, float y0, float y1, float z0, float z1)
        {
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                int i0 = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                n.Add(normal); n.Add(normal); n.Add(normal); n.Add(normal);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 2);
                t.Add(i0); t.Add(i0 + 2); t.Add(i0 + 3);
            }

            // Top (+Y)
            Quad(new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), Vector3.up);
            // Front (-Z)
            Quad(new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0), Vector3.back);
            // Back (+Z)
            Quad(new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1), Vector3.forward);
            // Left (-X)
            Quad(new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0), Vector3.left);
            // Right (+X)
            Quad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), Vector3.right);
        }

        private static void CreateBlockoutMarker(
            KharDunSocketDef s,
            Vector3 pos,
            Transform westParent,
            Transform markerParent,
            Func<string, Color, float, Material> getMat)
        {
            PrimitiveType prim = PrimitiveType.Cube;
            Vector3 scale = Vector3.one;
            Color col = Color.white;
            float emissive = 0.45f;
            Transform parent = markerParent;
            Quaternion rot = Quaternion.Euler(0f, s.YawDegrees, 0f);

            switch (s.Category)
            {
                case KharDunSocketCategory.CrashedShip:
                    prim = PrimitiveType.Cube;
                    scale = new Vector3(11.5f, 3.6f, 6.2f);
                    col = new Color(0.24f, 0.78f, 0.96f);
                    rot = Quaternion.Euler(14f, s.YawDegrees, -12f);
                    parent = westParent;
                    break;
                case KharDunSocketCategory.PlayerSpawn:
                    prim = PrimitiveType.Cylinder;
                    scale = new Vector3(2.2f, 0.25f, 2.2f);
                    col = new Color(0.20f, 0.95f, 0.45f);
                    emissive = 0.8f;
                    break;
                case KharDunSocketCategory.CampProp:
                    prim = s.Name.Contains("Hearth") ? PrimitiveType.Cylinder : PrimitiveType.Cube;
                    scale = s.Name.Contains("Shelter") ? new Vector3(3.6f, 2.2f, 2.8f) : new Vector3(1.8f, 1.2f, 1.8f);
                    col = s.Name.Contains("Hearth") ? new Color(1.0f, 0.65f, 0.15f) : new Color(0.65f, 0.55f, 0.36f);
                    parent = westParent;
                    break;
                case KharDunSocketCategory.Wreckage:
                    prim = PrimitiveType.Cube;
                    scale = new Vector3(2.0f, 0.9f, 1.3f);
                    col = new Color(0.45f, 0.48f, 0.52f);
                    emissive = 0.1f;
                    parent = westParent;
                    break;
                case KharDunSocketCategory.EncounterEnemy:
                    prim = PrimitiveType.Capsule;
                    scale = new Vector3(1.2f, 1.2f, 1.2f);
                    col = new Color(0.95f, 0.28f, 0.22f);
                    emissive = 0.7f;
                    break;
                case KharDunSocketCategory.MiniBoss:
                    prim = PrimitiveType.Sphere;
                    scale = new Vector3(2.8f, 2.8f, 2.8f);
                    col = new Color(0.98f, 0.22f, 0.88f);
                    emissive = 0.9f;
                    break;
                case KharDunSocketCategory.Chest:
                    prim = PrimitiveType.Cube;
                    scale = new Vector3(2.2f, 1.5f, 1.6f);
                    col = new Color(1.0f, 0.84f, 0.14f);
                    emissive = 0.9f;
                    break;
                case KharDunSocketCategory.Checkpoint:
                    prim = PrimitiveType.Cylinder;
                    scale = new Vector3(1.8f, 2.4f, 1.8f);
                    col = s.Name.Contains("Juncao") ? new Color(0.12f, 0.14f, 0.20f) : new Color(0.18f, 0.92f, 1.0f);
                    emissive = s.Name.Contains("Juncao") ? 0.15f : 0.9f;
                    break;
                case KharDunSocketCategory.CaveEntrance:
                    prim = PrimitiveType.Cube;
                    scale = new Vector3(6.8f, 5.4f, 3.2f);
                    col = new Color(0.15f, 0.72f, 0.95f);
                    emissive = 0.6f;
                    break;
                case KharDunSocketCategory.CaveTrigger:
                    return;
                case KharDunSocketCategory.PersonagemLeste:
                    prim = PrimitiveType.Capsule;
                    scale = new Vector3(2.0f, 2.0f, 2.0f);
                    col = new Color(0.65f, 0.45f, 1.0f);
                    emissive = 0.85f;
                    break;
            }

            var m = GameObject.CreatePrimitive(prim);
            m.name = "Blockout_" + s.Name;
            m.transform.SetParent(parent, false);
            m.transform.position = pos + Vector3.up * (scale.y * 0.5f);
            m.transform.rotation = rot;
            m.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(m.GetComponent<Collider>());
            m.GetComponent<MeshRenderer>().sharedMaterial = getMat("Mk_" + s.Category + (s.Name.Contains("Juncao") ? "_J" : ""), col, emissive);
        }

        private static void CaptureTopDownBlockoutPrint(KharDunCenarioAGridData grid, string outPngPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(outPngPath));

            float mapW = KharDunCenarioAGridData.Width * KharDunCenarioAGridData.TileSizeMeters;
            float mapH = KharDunCenarioAGridData.Height * KharDunCenarioAGridData.TileSizeMeters;

            var camGo = new GameObject("_TempTopDownCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = mapH * 0.55f;
            cam.aspect = 16f / 10f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.04f, 0.05f, 1f);
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 200f;
            camGo.transform.position = new Vector3(mapW * 0.5f, 60f, mapH * 0.5f);
            camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            const int resW = 1920;
            const int resH = 1200;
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
