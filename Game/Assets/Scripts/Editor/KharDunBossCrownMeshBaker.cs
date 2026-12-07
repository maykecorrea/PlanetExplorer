using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Remove a "coroa" (espadas/lâminas e pontas soltas sobre o casco) do Colosso Caranguejo Cósmico DE VERDADE:
    /// gera um Mesh asset limpo (sem os triângulos da coroa, sem vértices órfãos, com pesos de osso e bindposes do original)
    /// e uma Prefab Variant do FBX apontando para ele. O jogo carrega a prefab limpa; o FBX original fica intacto.
    ///
    /// O modelo é uma malha de ~2.300 cascas soltas (espadas cravadas no dorso são cascas separadas do casco), então a coroa sai
    /// inteira sem deixar buraco: ela é identificada por ilha de triângulos soldados por posição + PCA (alongada e alta) e não por
    /// um corte de altura que arrancaria placas do próprio casco.
    /// Batch: -executeMethod PlanetDiscover.EditorTools.KharDunBossCrownMeshBaker.RunBatch
    /// </summary>
    public static class KharDunBossCrownMeshBaker
    {
        public const string FbxPath = "Assets/Resources/Models/KharDun/boss_colosso_caranguejo_cosmico.fbx";
        public const string MeshPath = "Assets/Resources/Meshes/KharDun/boss_colosso_caranguejo_cosmico_NoCrown.asset";
        public const string PrefabPath = "Assets/Resources/Prefabs/KharDun/boss_colosso_caranguejo_cosmico_clean.prefab";

        /// <summary>Altura de referência do modelo original (m) em que os limiares foram calibrados no Blender.</summary>
        const float RefHeight = 1.49f;

        public static void RunBatch()
        {
            int code = 0;
            try { Run(); }
            catch (Exception e) { Debug.LogError("[BossCrownBake] falhou: " + e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        [MenuItem("Planet Discover/Khar-Dûn/Boss: gerar malha sem coroa (Colosso Caranguejo)")]
        public static void Run()
        {
            var imp = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (imp == null) throw new InvalidOperationException("FBX do boss não encontrado: " + FbxPath);

            Mesh src = LoadBodyMesh();
            bool toggled = false;
            if (!src.isReadable)
            {
                imp.isReadable = true; imp.SaveAndReimport(); toggled = true;
                src = LoadBodyMesh();
            }
            try
            {
                var clean = BuildCleanMesh(src, out int removedTris, out int islands, out int totalTris);
                Debug.Log($"[BossCrownBake] {src.name}: {totalTris} tris → removidos {removedTris} em {islands} ilhas da coroa; vértices {src.vertexCount} → {clean.vertexCount}.");
                SaveMeshAsset(clean);
            }
            finally
            {
                if (toggled) { imp.isReadable = false; imp.SaveAndReimport(); }
            }
            BuildPrefabVariant(src);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        static Mesh LoadBodyMesh()
        {
            Mesh best = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(FbxPath))
                if (o is Mesh m && (best == null || m.vertexCount > best.vertexCount)) best = m;
            if (best == null) throw new InvalidOperationException("Sem Mesh dentro do FBX do boss.");
            return best;
        }

        static void SaveMeshAsset(Mesh clean)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Application.dataPath, "..", MeshPath)));
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (existing == null) AssetDatabase.CreateAsset(clean, MeshPath);
            else { EditorUtility.CopySerialized(clean, existing); EditorUtility.SetDirty(existing); }
        }

        static void BuildPrefabVariant(Mesh srcMesh)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            var cleanMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (fbx == null || cleanMesh == null) throw new InvalidOperationException("FBX/mesh limpo ausente para montar a prefab.");
            string dir = Path.GetDirectoryName(PrefabPath).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder("Assets/Resources/Prefabs"))
                AssetDatabase.CreateFolder("Assets/Resources", "Prefabs");
            if (!AssetDatabase.IsValidFolder(dir))
                AssetDatabase.CreateFolder("Assets/Resources/Prefabs", "KharDun");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            try
            {
                int swapped = 0;
                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (smr.sharedMesh != null && smr.sharedMesh.name == srcMesh.name) { smr.sharedMesh = cleanMesh; swapped++; }
                if (swapped == 0) throw new InvalidOperationException("Nenhum SkinnedMeshRenderer com a malha do corpo na instância do FBX.");
                inst.name = "boss_colosso_caranguejo_cosmico_clean";
                PrefabUtility.SaveAsPrefabAsset(inst, PrefabPath);
                Debug.Log($"[BossCrownBake] prefab limpa salva em {PrefabPath} ({swapped} SMR trocado(s)).");
            }
            finally { UnityEngine.Object.DestroyImmediate(inst); }
        }

        // ---------------------------------------------------------------- geometria (pura, testável)

        /// <summary>Marca os triângulos da coroa. Mesma regra calibrada no Blender sobre o modelo original.</summary>
        public static bool[] FindCrownTriangles(Vector3[] v, int[] tris, out int crownIslands)
        {
            crownIslands = 0;
            int nTri = tris.Length / 3;
            var crown = new bool[nTri];
            if (v == null || v.Length == 0 || nTri == 0) return crown;

            // eixo "para cima" = o que começa em ~0 (pés) e tem altura própria; os outros são simétricos em torno de 0
            Vector3 mn = v[0], mx = v[0];
            for (int i = 1; i < v.Length; i++) { mn = Vector3.Min(mn, v[i]); mx = Vector3.Max(mx, v[i]); }
            Vector3 size = mx - mn;
            int up = 0; float bestRatio = float.MaxValue;
            for (int a = 0; a < 3; a++)
            {
                float ratio = Mathf.Abs(mn[a]) / Mathf.Max(size[a], 1e-6f);
                if (ratio < bestRatio) { bestRatio = ratio; up = a; }
            }
            float k = RefHeight / Mathf.Max(size[up], 1e-6f); // escala para as unidades em que os limiares foram calibrados

            // soldagem por posição (arredondada a 1 mm no espaço calibrado) + union-find
            var keyToId = new Dictionary<Vector3Int, int>(v.Length / 4);
            var vId = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var kk = new Vector3Int(Mathf.RoundToInt(v[i].x * k * 1000f), Mathf.RoundToInt(v[i].y * k * 1000f), Mathf.RoundToInt(v[i].z * k * 1000f));
                if (!keyToId.TryGetValue(kk, out int id)) { id = keyToId.Count; keyToId[kk] = id; }
                vId[i] = id;
            }
            var parent = new int[keyToId.Count];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
            for (int t = 0; t < nTri; t++)
            {
                int a = Find(vId[tris[t * 3]]), b = Find(vId[tris[t * 3 + 1]]), c = Find(vId[tris[t * 3 + 2]]);
                if (a != b) parent[a] = b;
                a = Find(a); c = Find(c);
                if (a != c) parent[a] = c;
            }

            // estatísticas por ilha: soma/contagem → covariância → PCA
            var triRoot = new int[nTri];
            var islandIndex = new Dictionary<int, int>();
            for (int t = 0; t < nTri; t++)
            {
                int r = Find(vId[tris[t * 3]]);
                if (!islandIndex.TryGetValue(r, out int ii)) { ii = islandIndex.Count; islandIndex[r] = ii; }
                triRoot[t] = ii;
            }
            int n = islandIndex.Count;
            var cnt = new int[n]; var triCnt = new int[n];
            var sum = new Vector3[n]; var minH = new float[n]; var maxH = new float[n];
            for (int i = 0; i < n; i++) { minH[i] = float.MaxValue; maxH[i] = float.MinValue; }
            for (int t = 0; t < nTri; t++)
            {
                int i = triRoot[t]; triCnt[i]++;
                for (int c = 0; c < 3; c++)
                {
                    var p = v[tris[t * 3 + c]] * k; sum[i] += p; cnt[i]++;
                    float h = (v[tris[t * 3 + c]][up] - mn[up]) * k;
                    if (h < minH[i]) minH[i] = h; if (h > maxH[i]) maxH[i] = h;
                }
            }
            var mean = new Vector3[n]; var cov = new double[n, 6]; // xx xy xz yy yz zz
            for (int i = 0; i < n; i++) mean[i] = sum[i] / Mathf.Max(1, cnt[i]);
            for (int t = 0; t < nTri; t++)
            {
                int i = triRoot[t];
                for (int c = 0; c < 3; c++)
                {
                    Vector3 d = v[tris[t * 3 + c]] * k - mean[i];
                    cov[i, 0] += d.x * d.x; cov[i, 1] += d.x * d.y; cov[i, 2] += d.x * d.z;
                    cov[i, 3] += d.y * d.y; cov[i, 4] += d.y * d.z; cov[i, 5] += d.z * d.z;
                }
            }
            var axes = new Vector3[n][];
            for (int i = 0; i < n; i++) axes[i] = PrincipalAxes(cov[i, 0], cov[i, 1], cov[i, 2], cov[i, 3], cov[i, 4], cov[i, 5]);
            var lo = new Vector3[n]; var hi = new Vector3[n];
            for (int i = 0; i < n; i++) { lo[i] = Vector3.one * float.MaxValue; hi[i] = Vector3.one * float.MinValue; }
            for (int t = 0; t < nTri; t++)
            {
                int i = triRoot[t];
                for (int c = 0; c < 3; c++)
                {
                    Vector3 d = v[tris[t * 3 + c]] * k - mean[i];
                    for (int a = 0; a < 3; a++)
                    {
                        float pr = Vector3.Dot(d, axes[i][a]);
                        if (pr < lo[i][a]) lo[i][a] = pr; if (pr > hi[i][a]) hi[i][a] = pr;
                    }
                }
            }
            var isCrown = new bool[n];
            for (int i = 0; i < n; i++)
            {
                float L = hi[i][0] - lo[i][0], W = hi[i][1] - lo[i][1];
                float el = L / Mathf.Max(W, 1e-4f);
                float cz = (mean[i][up] - mn[up] * k); // altura do centroide (mean já vem escalado)
                bool sword = cz >= 0.85f && L >= 0.16f && el >= 2.5f;
                bool tipAbove = minH[i] >= 1.0f && triCnt[i] <= 60;
                bool tallSpike = maxH[i] >= 1.2f && triCnt[i] <= 80;
                isCrown[i] = sword || tipAbove || tallSpike;
                if (isCrown[i]) crownIslands++;
            }
            for (int t = 0; t < nTri; t++) crown[t] = isCrown[triRoot[t]];
            return crown;
        }

        /// <summary>Eixos principais (maior→menor) de uma covariância 3×3 simétrica por Jacobi.</summary>
        static Vector3[] PrincipalAxes(double xx, double xy, double xz, double yy, double yz, double zz)
        {
            double[,] a = { { xx, xy, xz }, { xy, yy, yz }, { xz, yz, zz } };
            double[,] e = { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
            for (int sweep = 0; sweep < 24; sweep++)
            {
                double off = Math.Abs(a[0, 1]) + Math.Abs(a[0, 2]) + Math.Abs(a[1, 2]);
                if (off < 1e-14) break;
                for (int p = 0; p < 2; p++)
                for (int q = p + 1; q < 3; q++)
                {
                    if (Math.Abs(a[p, q]) < 1e-18) continue;
                    double theta = (a[q, q] - a[p, p]) / (2.0 * a[p, q]);
                    double t = Math.Sign(theta == 0 ? 1 : theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1.0));
                    double c = 1.0 / Math.Sqrt(t * t + 1.0), s = t * c;
                    for (int r = 0; r < 3; r++)
                    {
                        double arp = a[r, p], arq = a[r, q];
                        a[r, p] = c * arp - s * arq; a[r, q] = s * arp + c * arq;
                    }
                    for (int r = 0; r < 3; r++)
                    {
                        double apr = a[p, r], aqr = a[q, r];
                        a[p, r] = c * apr - s * aqr; a[q, r] = s * apr + c * aqr;
                    }
                    for (int r = 0; r < 3; r++)
                    {
                        double erp = e[r, p], erq = e[r, q];
                        e[r, p] = c * erp - s * erq; e[r, q] = s * erp + c * erq;
                    }
                }
            }
            var idx = new[] { 0, 1, 2 };
            Array.Sort(idx, (i, j) => a[j, j].CompareTo(a[i, i]));
            var res = new Vector3[3];
            for (int i = 0; i < 3; i++) res[i] = new Vector3((float)e[0, idx[i]], (float)e[1, idx[i]], (float)e[2, idx[i]]).normalized;
            return res;
        }

        /// <summary>Copia o mesh sem os triângulos da coroa, compactando vértices (mantém normais/tangentes/UV/pesos/bindposes).</summary>
        public static Mesh BuildCleanMesh(Mesh src, out int removedTris, out int crownIslands, out int totalTris)
        {
            if (src.subMeshCount != 1) throw new InvalidOperationException("Esperava 1 submesh no corpo do boss; tem " + src.subMeshCount);
            var verts = src.vertices;
            var tris = src.GetTriangles(0);
            totalTris = tris.Length / 3;
            var crown = FindCrownTriangles(verts, tris, out crownIslands);

            var map = new int[verts.Length];
            for (int i = 0; i < map.Length; i++) map[i] = -1;
            var keepTris = new List<int>(tris.Length);
            int next = 0; removedTris = 0;
            for (int t = 0; t < crown.Length; t++)
            {
                if (crown[t]) { removedTris++; continue; }
                for (int c = 0; c < 3; c++)
                {
                    int o = tris[t * 3 + c];
                    if (map[o] < 0) map[o] = next++;
                    keepTris.Add(map[o]);
                }
            }

            var dst = new Mesh { name = src.name + "_NoCrown" };
            if (next > 65535) dst.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            T[] Pick<T>(T[] a)
            {
                if (a == null || a.Length != verts.Length) return null;
                var r = new T[next];
                for (int i = 0; i < a.Length; i++) if (map[i] >= 0) r[map[i]] = a[i];
                return r;
            }
            dst.vertices = Pick(verts);
            var nrm = Pick(src.normals); if (nrm != null) dst.normals = nrm;
            var tan = Pick(src.tangents); if (tan != null) dst.tangents = tan;
            var uv0 = Pick(src.uv); if (uv0 != null) dst.uv = uv0;
            var uv1 = Pick(src.uv2); if (uv1 != null) dst.uv2 = uv1;
            var col = Pick(src.colors); if (col != null) dst.colors = col;
            var bw = Pick(src.boneWeights); if (bw != null) dst.boneWeights = bw;
            dst.bindposes = src.bindposes;
            dst.SetTriangles(keepTris, 0);
            dst.RecalculateBounds();
            return dst;
        }
    }
}
