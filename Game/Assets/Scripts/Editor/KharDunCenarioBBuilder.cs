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
    /// Construtor Oficial da Cena Scene_KharDun_CenarioB ("A Caverna dos 4 Pilares", Grade 48×32):
    /// - Entrada a Leste (Escada de entrada + Spawn com o 1º parceiro + Checkpoint de entrada).
    /// - Placa no chão ("SÍMBOLOS DOS PILARES") -> 4 Pilares do Enigma no anel externo oval (NE, SE, NW, SW).
    /// - Precipício oval profundo cercando a Ilha Central (atravessável apenas pela Ponte de Cristal).
    /// - Cristal flutuando no pedestal da Ilha Central -> ao coletar, ativa o Portal Oculto a Oeste com EFEITO DE LUZ BEM FORTE -> Cenário C!
    /// - Faixa oficial de inimigos: Lv. 3 a 5.
    /// </summary>
    public static class KharDunCenarioBBuilder
    {
        public const string ScenePath = "Assets/Scenes/Scene_KharDun_CenarioB.unity";
        public const string TopDownPrintPath = "D:/Planet Discover/BlenderSource/Renders/khardun_cenarioB_blockout_topdown.png";

        [MenuItem("Planet Discover/Khar-Dûn/1-2. Gerar Scene_KharDun_CenarioB (Blockout 48x32 + Print de Cima)")]
        public static void BuildCenarioBBlockoutSceneMenu()
        {
            BuildCenarioBBlockoutSceneInternal();
        }

        public static void BuildCenarioBBlockoutSceneBatch()
        {
            BuildCenarioBBlockoutSceneInternal();
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        public static void BuildCenarioBBlockoutSceneInternal()
        {
            var grid = KharDunCenarioBGridData.Build();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var rootEnv = new GameObject("00_Lighting_And_Cameras");
            var rootFloor = new GameObject("01_Cavern_Walkable_48x32");
            var rootWalls = new GameObject("02_CavernWalls_And_Abyss");
            var rootPuzzle = new GameObject("03_Puzzle_Bridge_Crystal_Portal");
            var rootMarkers = new GameObject("04_Legend_Markers_Blockout");
            var rootSockets = new GameObject("05_Sockets_And_Triggers");

            // Clima subterrâneo noturno com névoa fria e brilho de cristais (sem fogo!)
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.14f, 0.17f, 0.24f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.05f, 0.08f, 0.14f);
            RenderSettings.fogDensity = 0.0055f;

            var dirGo = new GameObject("DirectionalLight_CavernRim");
            dirGo.transform.SetParent(rootEnv.transform);
            dirGo.transform.rotation = Quaternion.Euler(56f, -40f, 0f);
            var dirLight = dirGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(0.68f, 0.80f, 1.0f);
            dirLight.intensity = 1.05f;
            dirLight.shadows = LightShadows.Soft;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(rootEnv.transform);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.04f, 0.08f, 1f);
            cam.fieldOfView = 42f;
            Vector3 spawnW = new Vector3(
                KharDunCenarioBGridData.GridToWorldX(40),
                grid.GetWorldYAt(40, 15),
                KharDunCenarioBGridData.GridToWorldZ(15));
            camGo.transform.position = spawnW + new Vector3(12f, 14f, -12f);
            camGo.transform.LookAt(spawnW);

            var matCache = new Dictionary<string, Material>();
            Material GetMat(string key, Color col, float emissive = 0f)
            {
                if (matCache.TryGetValue(key, out var m)) return m;
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                m = new Material(sh) { name = "Mat_CavB_" + key };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
                if (m.HasProperty("_Color")) m.SetColor("_Color", col);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.30f);
                if (emissive > 0.01f && m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", col * emissive);
                }
                matCache[key] = m;
                return m;
            }

            // Agrupa tiles por (Kind, Elev)
            var batches = new Dictionary<(KharDunCenarioBTileKind kind, int elev), List<(int x, int y)>>();
            for (int x = 0; x < KharDunCenarioBGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioBGridData.Height; y++)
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
                float em = kind == KharDunCenarioBTileKind.CrystalBridge ? 0.55f : 0f;
                Transform targetParent = (kind == KharDunCenarioBTileKind.CavernWall || kind == KharDunCenarioBTileKind.AbyssPrecipice)
                    ? rootWalls.transform
                    : (kind == KharDunCenarioBTileKind.CrystalBridge ? rootPuzzle.transform : rootFloor.transform);

                BuildMergedBlockMesh(
                    $"CavB_{kind}_Lv{elev}",
                    targetParent,
                    kv.Value,
                    elev,
                    kind == KharDunCenarioBTileKind.CavernWall || kind == KharDunCenarioBTileKind.AbyssPrecipice,
                    GetMat($"{kind}_{elev}", col, em));
            }

            // Sockets + marcadores visuais + luz forte pronta no Portal Oculto (desligada até pegar o Cristal!)
            foreach (var s in grid.Sockets)
            {
                Vector3 pos = new Vector3(
                    KharDunCenarioBGridData.GridToWorldX(s.GridX),
                    grid.GetWorldYAt(s.GridX, s.GridY),
                    KharDunCenarioBGridData.GridToWorldZ(s.GridY));

                var sockGo = new GameObject(s.Name);
                sockGo.transform.SetParent(rootSockets.transform);
                sockGo.transform.position = pos;
                sockGo.transform.rotation = Quaternion.Euler(0f, s.YawDegrees, 0f);

                if (s.Category == KharDunCenarioBSocketCategory.PortalTrigger)
                {
                    var box = sockGo.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    box.size = new Vector3(4.5f, 5.0f, 7.0f);
                    box.center = new Vector3(0f, 2.5f, 0f);
                }
                else if (s.Category == KharDunCenarioBSocketCategory.HiddenPortal)
                {
                    // Luz bem forte preparada para o momento em que o jogador coleta o Cristal!
                    var lightGo = new GameObject("PortalActivationStrongLight");
                    lightGo.transform.SetParent(sockGo.transform, false);
                    lightGo.transform.localPosition = new Vector3(1.2f, 3.0f, 0f);
                    var pl = lightGo.AddComponent<Light>();
                    pl.type = LightType.Point;
                    pl.color = new Color(0.72f, 0.42f, 1.0f);
                    pl.range = 24f;
                    pl.intensity = 18f;
                    lightGo.SetActive(false); // Começa OCULTO até coletar o Cristal!
                }

                CreateMarker(s, pos, rootPuzzle.transform, rootMarkers.transform, GetMat);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Application.dataPath, "..", ScenePath)));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();

            CaptureTopDownPrint(TopDownPrintPath);
            Debug.Log($"[KharDunCenarioBBuilder] Cena salva em {ScenePath} | Sockets: {grid.Sockets.Count} | Print: {TopDownPrintPath}");
        }

        private static Color ResolveTileColor(KharDunCenarioBTileKind kind, int elev)
        {
            float lift = Mathf.Max(0, elev) * 0.055f;
            switch (kind)
            {
                case KharDunCenarioBTileKind.CavernWall:     return new Color(0.11f, 0.12f, 0.17f);
                case KharDunCenarioBTileKind.AbyssPrecipice: return new Color(0.02f, 0.03f, 0.07f);
                case KharDunCenarioBTileKind.EntryStairs:    return new Color(0.54f + lift, 0.28f + lift, 0.24f + lift);
                case KharDunCenarioBTileKind.TabletPlaza:    return new Color(0.36f + lift, 0.44f + lift, 0.56f + lift);
                case KharDunCenarioBTileKind.OuterRing:      return new Color(0.24f + lift, 0.36f + lift, 0.52f + lift);
                case KharDunCenarioBTileKind.PillarPad:      return new Color(0.68f + lift, 0.60f + lift, 0.22f + lift);
                case KharDunCenarioBTileKind.CrystalBridge:  return new Color(0.18f, 0.86f, 0.52f);
                case KharDunCenarioBTileKind.CentralIsland:  return new Color(0.26f + lift, 0.50f + lift, 0.58f + lift);
                case KharDunCenarioBTileKind.PortalAlcove:   return new Color(0.46f + lift, 0.22f + lift, 0.62f + lift);
                default:                                     return Color.gray;
            }
        }

        private static void BuildMergedBlockMesh(string name, Transform parent, List<(int x, int y)> tiles, int elev, bool flush, Material mat)
        {
            if (tiles == null || tiles.Count == 0) return;
            float ts = KharDunCenarioBGridData.TileSizeMeters;
            float topY = KharDunCenarioBGridData.StepToWorldY(elev);
            float botY = -4.2f;
            float half = flush ? ts * 0.5f : ts * 0.486f;

            var verts = new List<Vector3>(tiles.Count * 24);
            var norms = new List<Vector3>(tiles.Count * 24);
            var uvs = new List<Vector2>(tiles.Count * 24);
            var tris = new List<int>(tiles.Count * 36);

            for (int i = 0; i < tiles.Count; i++)
            {
                float cx = KharDunCenarioBGridData.GridToWorldX(tiles[i].x);
                float cz = KharDunCenarioBGridData.GridToWorldZ(tiles[i].y);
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

        private static void CreateMarker(KharDunCenarioBSocketDef s, Vector3 pos, Transform puzzleParent, Transform markerParent,
            Func<string, Color, float, Material> getMat)
        {
            PrimitiveType prim = PrimitiveType.Cube;
            Vector3 scale = Vector3.one;
            Color col = Color.white;
            float em = 0.6f;
            Transform parent = markerParent;

            switch (s.Category)
            {
                case KharDunCenarioBSocketCategory.EntryStairs:
                    prim = PrimitiveType.Cube; scale = new Vector3(2.2f, 3.2f, 6.0f); col = new Color(0.95f, 0.25f, 0.22f); em = 0.8f;
                    break;
                case KharDunCenarioBSocketCategory.PlayerSpawn:
                    prim = PrimitiveType.Cylinder; scale = new Vector3(2.0f, 0.25f, 2.0f); col = new Color(0.20f, 0.95f, 0.45f); em = 0.85f;
                    break;
                case KharDunCenarioBSocketCategory.Checkpoint:
                    prim = PrimitiveType.Cylinder; scale = new Vector3(1.5f, 2.2f, 1.5f); col = new Color(0.20f, 0.92f, 1.0f); em = 0.9f;
                    break;
                case KharDunCenarioBSocketCategory.InscriptionTablet:
                    prim = PrimitiveType.Cube; scale = new Vector3(3.0f, 0.45f, 5.2f); col = new Color(0.84f, 0.88f, 0.96f); em = 0.7f; parent = puzzleParent;
                    break;
                case KharDunCenarioBSocketCategory.PuzzlePillar:
                    prim = PrimitiveType.Cylinder; scale = new Vector3(2.4f, 4.2f, 2.4f); col = new Color(1.0f, 0.92f, 0.34f); em = 0.95f; parent = puzzleParent;
                    break;
                case KharDunCenarioBSocketCategory.CrystalPedestal:
                    prim = PrimitiveType.Capsule; scale = new Vector3(2.0f, 3.4f, 2.0f); col = new Color(0.25f, 1.0f, 0.82f); em = 1.15f; parent = puzzleParent;
                    break;
                case KharDunCenarioBSocketCategory.HiddenPortal:
                    prim = PrimitiveType.Cube; scale = new Vector3(1.6f, 5.0f, 8.2f); col = new Color(0.75f, 0.22f, 1.0f); em = 1.15f; parent = puzzleParent;
                    break;
                case KharDunCenarioBSocketCategory.CavernEncounterEnemy:
                    prim = PrimitiveType.Capsule; scale = new Vector3(1.2f, 1.2f, 1.2f); col = new Color(0.95f, 0.42f, 0.20f); em = 0.7f;
                    break;
                case KharDunCenarioBSocketCategory.AmbushStoneMonster:
                    prim = PrimitiveType.Sphere; scale = new Vector3(1.6f, 1.6f, 1.6f); col = new Color(0.95f, 0.20f, 0.42f); em = 0.75f;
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
            go.GetComponent<MeshRenderer>().sharedMaterial = getMat("MkB_" + s.Category, col, em);
        }

        private static void CaptureTopDownPrint(string outPngPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(outPngPath));
            float mapW = KharDunCenarioBGridData.Width * KharDunCenarioBGridData.TileSizeMeters;
            float mapH = KharDunCenarioBGridData.Height * KharDunCenarioBGridData.TileSizeMeters;

            var camGo = new GameObject("_TempTopDownCamB");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = mapH * 0.56f;
            cam.aspect = 16f / 10f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.03f, 0.06f, 1f);
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 200f;
            camGo.transform.position = new Vector3(mapW * 0.5f, 55f, mapH * 0.5f);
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
