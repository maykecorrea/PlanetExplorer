using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Round 4: monstros sem passada confiável por A/B/C/D. Varre a velocidade do corpo e mede o deslize (mediana da
    /// velocidade horizontal de MUNDO do vértice mais baixo de cada perna nos quadros de contato), e grava contact sheets
    /// laterais (grade de 0,5 m) na velocidade atual do jogo e na de menor deslize, para conferência visual.
    /// </summary>
    public static class MonsterSlideSheet
    {
        private static readonly string[] Models =
        {
            "Models/Monsters/monster_mecha_frog", "Models/Monsters/monster_mecha_raccoon", "Models/Monsters/monster_photon_scorpion",
            "Models/Monsters/monster_rift_reaper", "Models/Monsters/monster_shadow_inquisitor", "Models/Monsters/monster_shroom_warden",
            "Models/Monsters/monster_slag_hound", "Models/Monsters/monster_venom_stalker", "Models/Monsters/monster_abyssal_eye",
        };
        private const int Fps = 60, Sheet = 8;
        private static readonly float[] SheetFactors = { 0f, 0.25f, 0.5f, 0.75f, 1f, 1.5f };
        private static string Root => Environment.GetEnvironmentVariable("PD_LOCO_OUT") ?? "/var/tmp/locomotion_caps";
        private static Camera _cam; private static RenderTexture _rt;

        public static void Run()
        {
            var sb = new StringBuilder("model,clip,height_m,len_s,legs,contact_frames,game_speed_mps,game_slip_mps,best_speed_mps,best_slip_mps,best_norm,best2d_speed_mps,best2d_heading_deg,best2d_slip_mps,curve\n");
            Setup();
            foreach (var p in Models)
            {
                try { One(p, sb); }
                catch (Exception ex) { sb.AppendLine($"{p},ERROR,\"{ex.Message.Replace('"', '\'')}\""); }
            }
            Directory.CreateDirectory(Root);
            File.WriteAllText(Path.Combine(Root, "slide_sweep.csv"), sb.ToString());
            Debug.Log("[SlideSweep]\n" + sb);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        /// <summary>Sonda do clip de andar: quantas curvas, quantas acham o osso, quanto cada osso mexe (graus/metros).</summary>
        public static void Probe()
        {
            var sb = new StringBuilder("model,clip,legacy,len_s,bindings,bound,unbound_example,moving_bones,max_rot_deg,max_pos_m,top_bones\n");
            foreach (var p in Models)
            {
                var prefab = Resources.Load<GameObject>(p); if (prefab == null) continue;
                foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(prefab)).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")))
                {
                    var go = UnityEngine.Object.Instantiate(prefab);
                    try
                    {
                        var bs = AnimationUtility.GetCurveBindings(clip);
                        int bound = 0; string ub = "";
                        foreach (var b in bs) { if (go.transform.Find(b.path) != null || b.path == "") bound++; else if (ub == "") ub = b.path.Replace(',', ' '); }
                        var ts = go.GetComponentsInChildren<Transform>(true);
                        clip.SampleAnimation(go, 0f);
                        var r0 = ts.Select(t => t.localRotation).ToArray(); var p0 = ts.Select(t => t.localPosition).ToArray();
                        var maxR = new float[ts.Length]; var maxP = new float[ts.Length];
                        for (int i = 1; i <= 24; i++)
                        {
                            clip.SampleAnimation(go, clip.length * i / 24f);
                            for (int k = 0; k < ts.Length; k++) { maxR[k] = Mathf.Max(maxR[k], Quaternion.Angle(r0[k], ts[k].localRotation)); maxP[k] = Mathf.Max(maxP[k], (ts[k].localPosition - p0[k]).magnitude * ts[k].lossyScale.x); }
                        }
                        int moving = Enumerable.Range(0, ts.Length).Count(k => maxR[k] > 1f || maxP[k] > 0.005f);
                        string top = string.Join(" ", Enumerable.Range(0, ts.Length).OrderByDescending(k => maxR[k]).Take(6).Select(k => $"{ts[k].name.Replace(',', ' ')}:{maxR[k]:F0}"));
                        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3:F3},{4},{5},{6},{7},{8:F1},{9:F3},{10}", p, clip.name, clip.legacy, clip.length, bs.Length, bound, ub, moving, maxR.Max(), maxP.Max(), top));
                    }
                    finally { UnityEngine.Object.DestroyImmediate(go); }
                }
            }
            File.WriteAllText(Path.Combine(Root, "clip_probe.csv"), sb.ToString());
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void Setup()
        {
            var light = new GameObject("L").AddComponent<Light>(); light.type = LightType.Directional; light.transform.rotation = Quaternion.Euler(50f, 30f, 0f);
            var gm = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(0.25f, 0.27f, 0.3f) };
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.transform.localScale = new Vector3(60f, 0.01f, 60f); g.transform.position = new Vector3(0f, -0.005f, 0f);
            g.GetComponent<Renderer>().sharedMaterial = gm;
            var lm = new Material(gm) { color = new Color(0.75f, 0.75f, 0.7f) };
            for (int i = -40; i <= 40; i++)
            {
                var m = GameObject.CreatePrimitive(PrimitiveType.Cube);
                m.transform.position = new Vector3(0f, 0.002f, i * 0.5f); m.transform.localScale = new Vector3(40f, 0.004f, 0.025f);
                m.GetComponent<Renderer>().sharedMaterial = lm;
            }
            _cam = new GameObject("Cam").AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.08f, 0.08f, 0.1f); _cam.fieldOfView = 35f;
            _rt = new RenderTexture(480, 360, 24); _cam.targetTexture = _rt;
        }

        private static void One(string resPath, StringBuilder sb)
        {
            var prefab = Resources.Load<GameObject>(resPath);
            if (prefab == null) { sb.AppendLine($"{resPath},MISSING"); return; }
            var clip = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(prefab)).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview") && c.name.ToLowerInvariant().Contains("walk"));
            if (clip == null) { sb.AppendLine($"{resPath},NO_WALK"); return; }
            var go = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                string name = Path.GetFileName(resPath);
                // vértices de mundo por quadro, 2 voltas, corpo parado
                var owners = new List<Transform>(); var srcs = new List<(Renderer r, int count)>();
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is SkinnedMeshRenderer sk && sk.sharedMesh != null && sk.bones != null && sk.bones.Length > 0 && sk.sharedMesh.boneWeights.Length == sk.sharedMesh.vertexCount)
                    { foreach (var w in sk.sharedMesh.boneWeights) owners.Add(sk.bones[Mathf.Clamp(w.boneIndex0, 0, sk.bones.Length - 1)]); srcs.Add((r, sk.sharedMesh.vertexCount)); }
                    else if (r is MeshRenderer && r.GetComponent<MeshFilter>() is MeshFilter mf && mf.sharedMesh != null)
                    { int c = mf.sharedMesh.vertexCount; var o = r.transform.parent ?? r.transform; for (int i = 0; i < c; i++) owners.Add(o); srcs.Add((r, c)); }
                }
                int V = owners.Count; int stride = Mathf.Max(1, V / 6000);
                var vidx = new List<int>(); for (int v = 0; v < V; v += stride) vidx.Add(v);
                int M = vidx.Count, n = Mathf.Max(16, Mathf.RoundToInt(clip.length * Fps)) * 2;
                float dt = clip.length / (n / 2);
                var P = new Vector3[n + 1, M]; var all = new Vector3[V]; var tmp = new Mesh();
                for (int i = 0; i <= n; i++)
                {
                    clip.SampleAnimation(go, (i * dt) % clip.length);
                    int off = 0;
                    foreach (var (r, count) in srcs)
                    {
                        Vector3[] vs; var m = r.transform.localToWorldMatrix;
                        if (r is SkinnedMeshRenderer sk) { sk.BakeMesh(tmp, true); vs = tmp.vertices; } else vs = r.GetComponent<MeshFilter>().sharedMesh.vertices;
                        for (int v = 0; v < count && v < vs.Length; v++) all[off + v] = m.MultiplyPoint3x4(vs[v]);
                        off += count;
                    }
                    for (int j = 0; j < M; j++) P[i, j] = all[vidx[j]];
                }
                UnityEngine.Object.DestroyImmediate(tmp);
                float gMin = float.MaxValue, gMax = float.MinValue; var vMin = new float[M];
                for (int j = 0; j < M; j++) { float mn = float.MaxValue; for (int i = 0; i <= n; i++) { mn = Mathf.Min(mn, P[i, j].y); gMax = Mathf.Max(gMax, P[i, j].y); } vMin[j] = mn; gMin = Mathf.Min(gMin, mn); }
                float h = gMax - gMin;
                var byBone = new Dictionary<Transform, List<int>>();
                for (int j = 0; j < M; j++) { if (vMin[j] > gMin + 0.06f * h) continue; var o = owners[vidx[j]]; if (!byBone.TryGetValue(o, out var l)) byBone[o] = l = new List<int>(); l.Add(j); }
                var keys = byBone.Keys.ToList(); var root = keys.ToDictionary(k => k, k => k);
                Transform Find(Transform t) { while (root[t] != t) t = root[t]; return t; }
                for (int a = 0; a < keys.Count; a++) for (int b = 0; b < keys.Count; b++)
                {
                    if (a == b) continue; Transform pp = keys[b].parent; int d = 0;
                    while (pp != null && d < 3) { if (pp == keys[a]) { root[Find(keys[b])] = Find(keys[a]); break; } pp = pp.parent; d++; }
                }
                var legs = keys.GroupBy(Find).Select(gr => gr.SelectMany(k => byBone[k]).ToList()).Where(l => l.Count >= 3).ToList();
                // velocidades de mundo (corpo parado) dos vértices em contato
                var vels = new List<Vector3>();
                foreach (var leg in legs)
                {
                    var low = new float[n + 1]; var li = new int[n + 1];
                    for (int i = 0; i <= n; i++) { float mn = float.MaxValue; foreach (int j in leg) if (P[i, j].y < mn) { mn = P[i, j].y; li[i] = j; } low[i] = mn; }
                    float lmn = low.Min(), lmx = low.Max(); float thr = lmn + Mathf.Max(0.02f * h, 0.2f * (lmx - lmn));
                    for (int i = 1; i <= n; i++)
                    {
                        if (low[i] > thr || low[i - 1] > thr || i * dt % clip.length < dt) continue; // pula o quadro da volta do loop
                        int j = li[i - 1]; Vector3 d = (P[i, j] - P[i - 1, j]) / dt; d.y = 0f; vels.Add(d);
                    }
                }
                Vector3 fwd = go.transform.forward; fwd.y = 0f; fwd.Normalize();
                float Slip(float v) { if (vels.Count == 0) return float.NaN; var s = vels.Select(x => (x + fwd * v).magnitude).OrderBy(x => x).ToList(); return s[s.Count / 2]; }
                float game = 0.8f * h / clip.length; // heurística atual do MonsterAnimationController para clip não medido
                float best = 0f, bestSlip = float.MaxValue; var curve = new StringBuilder();
                for (int k = 0; k <= 300; k++)
                {
                    float v = 0.02f * h * k; float s = Slip(v);
                    if (s < bestSlip) { bestSlip = s; best = v; }
                    if (k % 25 == 0) curve.Append(string.Format(CultureInfo.InvariantCulture, "{0:F2}:{1:F2} ", v, s));
                }
                // varredura 2D: a passada pode não estar no eixo para onde o modelo olha (asset girado)
                float b2v = 0f, b2a = 0f, b2s = float.MaxValue;
                for (int a = 0; a < 360; a += 5)
                {
                    Vector3 dir = Quaternion.Euler(0f, a, 0f) * fwd;
                    for (int k = 0; k <= 150; k++)
                    {
                        float v = 0.04f * h * k; if (vels.Count == 0) break;
                        var ss = vels.Select(x => (x + dir * v).magnitude).OrderBy(x => x).ToList(); float sl = ss[ss.Count / 2];
                        if (sl < b2s) { b2s = sl; b2v = v; b2a = a; }
                    }
                }
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:F3},{3:F3},{4},{5},{6:F3},{7:F3},{8:F3},{9:F3},{10:F4},{12:F3},{13:F0},{14:F3},{11}",
                    resPath, clip.name, h, clip.length, legs.Count, vels.Count, game, Slip(game), best, bestSlip, best / h, curve.ToString().Trim(), b2v, b2a > 180 ? b2a - 360 : b2a, b2s));
                // contact sheets (round 4): uma fileira por fator da velocidade atual do jogo; 8 quadros de UMA volta do clip
                // com a câmera parada no meio do trajeto — sobrepostos (onion skin) no script, pé plantado fica nítido e
                // pé deslizando borra
                // em batch o SkinnedMeshRenderer não reskina para o render a cada SampleAnimation (o quadro saía igual):
                // renderiza uma cópia assada (BakeMesh) por quadro num MeshRenderer
                var proxies = new List<(SkinnedMeshRenderer smr, Mesh mesh, bool withScale)>();
                foreach (var sk in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (sk.sharedMesh == null) continue;
                    // proxy na raiz da cena com vértices em MUNDO; qual matriz usar (com/sem a escala do SMR) é decidido pela
                    // altura que bate com a da malha medida para a varredura (h)
                    var probe = new Mesh(); sk.BakeMesh(probe, true); var pv = probe.vertices; UnityEngine.Object.DestroyImmediate(probe);
                    float HeightWith(Matrix4x4 m) { float a = float.MaxValue, b = float.MinValue; foreach (var v in pv) { float y = m.MultiplyPoint3x4(v).y; a = Mathf.Min(a, y); b = Mathf.Max(b, y); } return b - a; }
                    float hs = HeightWith(sk.transform.localToWorldMatrix), hn = HeightWith(Matrix4x4.TRS(sk.transform.position, sk.transform.rotation, Vector3.one));
                    bool withScale = Mathf.Abs(Mathf.Log(Mathf.Max(1e-4f, hs) / h)) <= Mathf.Abs(Mathf.Log(Mathf.Max(1e-4f, hn) / h));
                    var px = new GameObject(sk.name + "_bake");
                    var mesh = new Mesh(); px.AddComponent<MeshFilter>().sharedMesh = mesh;
                    px.AddComponent<MeshRenderer>().sharedMaterials = sk.sharedMaterials;
                    sk.enabled = false; proxies.Add((sk, mesh, withScale));
                }
                var bakeTmp = new Mesh();
                void BakeAll()
                {
                    foreach (var (sk, mesh, withScale) in proxies)
                    {
                        sk.BakeMesh(bakeTmp, true);
                        var m = withScale ? sk.transform.localToWorldMatrix : Matrix4x4.TRS(sk.transform.position, sk.transform.rotation, Vector3.one);
                        var vs = bakeTmp.vertices; for (int i = 0; i < vs.Length; i++) vs[i] = m.MultiplyPoint3x4(vs[i]);
                        mesh.Clear(); mesh.indexFormat = bakeTmp.indexFormat; mesh.vertices = vs; mesh.normals = bakeTmp.normals; mesh.uv = bakeTmp.uv;
                        mesh.subMeshCount = bakeTmp.subMeshCount; for (int sm = 0; sm < bakeTmp.subMeshCount; sm++) mesh.SetTriangles(bakeTmp.GetTriangles(sm), sm);
                        mesh.RecalculateBounds();
                    }
                }
                foreach (float fac in SheetFactors)
                {
                    float v = game * fac;
                    Vector3 mid = fwd * (v * clip.length * 0.5f);
                    for (int f = 0; f < Sheet; f++)
                    {
                        float t = clip.length * f / Sheet;
                        go.transform.position = fwd * (v * t);
                        clip.SampleAnimation(go, t);
                        BakeAll();
                        _cam.transform.position = mid + new Vector3(h * 2.4f, h * 0.55f, 0f);
                        _cam.transform.LookAt(mid + Vector3.up * h * 0.3f);
                        _cam.Render();
                        RenderTexture.active = _rt;
                        var tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
                        tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); tex.Apply(); RenderTexture.active = null;
                        string dir = Path.Combine(Root, "slide_sheets"); Directory.CreateDirectory(dir);
                        File.WriteAllBytes(Path.Combine(dir, string.Format(CultureInfo.InvariantCulture, "{0}_x{1:F2}_f{2:00}.png", name, fac, f)), tex.EncodeToPNG());
                        UnityEngine.Object.DestroyImmediate(tex);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                foreach (var g in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)) if (g != null && g.name.EndsWith("_bake")) UnityEngine.Object.DestroyImmediate(g.gameObject);
            }
        }
    }
}
