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
    /// Mede a passada REAL dos clips de andar/correr de monstros (Legacy/Generic) e pets, como o calib dos humanoides:
    /// amostra o ciclo (60 amostras/s), acha os "pés" (pontas da hierarquia que tocam o chão) e mede a velocidade
    /// horizontal deles em relação ao osso raiz do esqueleto enquanto estão no chão (mediana). Resultado normalizado
    /// pela altura do bicho (bounds) → MonsterStrideTable (velocidade nativa = norm × altura em jogo).
    /// Saída: $PD_LOCO_OUT/monster_strides.csv
    /// </summary>
    public static class MonsterStrideMeasure
    {
        private static readonly string[] Models =
        {
            "Models/Monsters/monster_abyssal_eye", "Models/Monsters/monster_abyssal_paladin", "Models/Monsters/monster_anu_titan",
            "Models/Monsters/monster_carnivore_plant", "Models/Monsters/monster_crystal_wyvern", "Models/Monsters/monster_eclipse_hollow_knight",
            "Models/Monsters/monster_iron_general", "Models/Monsters/monster_mecha_bee", "Models/Monsters/monster_mecha_flamingo",
            "Models/Monsters/monster_mecha_frog", "Models/Monsters/monster_mecha_raccoon", "Models/Monsters/monster_mechanical_dragon",
            "Models/Monsters/monster_obsidian_hound", "Models/Monsters/monster_photon_scorpion", "Models/Monsters/monster_rift_reaper",
            "Models/Monsters/monster_shadow_inquisitor", "Models/Monsters/monster_shroom_warden", "Models/Monsters/monster_slag_hound",
            "Models/Monsters/monster_venom_stalker", "Models/Monsters/monster_void_beetle",
            "Models/KharDun/boss_colosso_caranguejo_cosmico", "Models/KharDun/boss_colosso_subterraneo",
            "Models/Pets/pet_partoralemao", "Models/Pets/pet_pug",
        };

        public static void Run()
        {
            var sb = new StringBuilder("model,rig_sig,clip,len_s,height_m,feet,stride_speed_mps,norm_per_height,direction_ok,notes,b_feet,b_speed_mps,b_norm,b_cv,b_reliable,c_feet,c_speed_mps,c_norm,c_cv,c_reliable,c_bones,d_legs,d_speed_mps,d_norm,d_cv,d_reliable,pelvis_drift_mps,pelvis_name\n");
            foreach (var path in Models)
            {
                try { MeasureModel(path, sb); }
                catch (Exception ex) { sb.AppendLine($"{path},,ERROR,,,,,,,\"{ex.Message.Replace('"', '\'')}\""); }
            }
            string root = Environment.GetEnvironmentVariable("PD_LOCO_OUT") ?? "/var/tmp/locomotion_caps";
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "monster_strides.csv"), sb.ToString());
            Debug.Log("[MonsterStride]\n" + sb);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void MeasureModel(string resPath, StringBuilder sb)
        {
            var prefab = Resources.Load<GameObject>(resPath);
            if (prefab == null) { sb.AppendLine($"{resPath},,MISSING,,,,,,,"); return; }
            string assetPath = AssetDatabase.GetAssetPath(prefab);
            var clips = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList();
            var go = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                if (clips.Count == 0) { sb.AppendLine($"{resPath},,NO_CLIPS,,,,,,,static mesh / no rig"); return; }
                foreach (var clip in clips)
                {
                    string n = clip.name.ToLowerInvariant();
                    bool loco = n.Contains("walk") || n.Contains("run") || n.Contains("move") || n.Contains("lizard_000002") || n.Contains("lizard_000000") || n.Contains("trot");
                    if (!loco) continue;
                    clip.SampleAnimation(go, 0f);
                    float h = Mathf.Max(0.05f, BakedHeight(go));
                    MeasureClip(resPath, go, clip, h, sb);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        /// <summary>Altura real da malha deformada na pose atual, no MESMO espaço (mundo, raiz na origem) dos ossos.
        /// Bounds de SkinnedMeshRenderer em batch ficam velhos/em unidades do FBX — por isso BakeMesh.</summary>
        private static float BakedHeight(GameObject go)
        {
            float mn = float.MaxValue, mx = float.MinValue;
            var tmp = new Mesh();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                Vector3[] verts; Matrix4x4 m;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    smr.BakeMesh(tmp, true); verts = tmp.vertices; m = smr.transform.localToWorldMatrix;
                }
                else if (r is MeshRenderer && r.GetComponent<MeshFilter>() is MeshFilter mf && mf.sharedMesh != null)
                {
                    verts = mf.sharedMesh.vertices; m = r.transform.localToWorldMatrix;
                }
                else continue;
                for (int i = 0; i < verts.Length; i += 3) { float y = m.MultiplyPoint3x4(verts[i]).y; if (y < mn) mn = y; if (y > mx) mx = y; }
            }
            UnityEngine.Object.DestroyImmediate(tmp);
            return mx > mn ? mx - mn : 0f;
        }

        private static Transform SkeletonRoot(Transform model)
        {
            Transform best = null; int bestCount = 0;
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t == model || t.GetComponent<Renderer>() != null) continue;
                int c = t.GetComponentsInChildren<Transform>(true).Length;
                if (t.parent != null && t.parent != model && t.parent.GetComponent<Renderer>() == null && t.parent.GetComponentsInChildren<Transform>(true).Length >= c && t.parent != model) continue;
                if (c > bestCount) { bestCount = c; best = t; }
            }
            // desce até o primeiro osso que se move (Armature → Hips/Root)
            return best;
        }

        private static void MeasureClip(string resPath, GameObject go, AnimationClip clip, float h, StringBuilder sb)
        {
            var bones = go.GetComponentsInChildren<Transform>(true).Where(t => t != go.transform && t.GetComponent<Renderer>() == null).ToArray();
            var skel = SkeletonRoot(go.transform);
            int n = Mathf.Max(16, Mathf.RoundToInt(clip.length * 60f));
            var pos = new Vector3[bones.Length, n + 1];
            var refPos = new Vector3[n + 1];
            // osso de referência = o mais alto que se move (quadril/pelvis): o filho do skel com mais descendentes
            Transform pelvis = skel;
            if (skel != null)
            {
                int best = -1;
                foreach (Transform c in skel) { int k = c.GetComponentsInChildren<Transform>(true).Length; if (k > best) { best = k; pelvis = c; } }
            }
            bool wasLegacy = clip.legacy;
            for (int i = 0; i <= n; i++)
            {
                clip.SampleAnimation(go, clip.length * i / n);
                for (int k = 0; k < bones.Length; k++) pos[k, i] = bones[k].position;
                refPos[i] = pelvis != null ? pelvis.position : Vector3.zero;
            }
            // pés = folhas (sem filhos-osso) cujo ponto mais baixo fica a ≤ 4% da altura do chão da pose
            float globalMin = float.MaxValue;
            for (int k = 0; k < bones.Length; k++) for (int i = 0; i <= n; i++) globalMin = Mathf.Min(globalMin, pos[k, i].y);
            var feet = new List<int>();
            for (int k = 0; k < bones.Length; k++)
            {
                bool leaf = bones[k].Cast<Transform>().All(c => c.GetComponent<Renderer>() != null) || bones[k].childCount == 0;
                if (!leaf) continue;
                float mn = float.MaxValue; for (int i = 0; i <= n; i++) mn = Mathf.Min(mn, pos[k, i].y);
                if (mn <= globalMin + 0.04f * h) feet.Add(k);
            }
            if (feet.Count == 0)
                for (int k = 0; k < bones.Length; k++) { float mn = float.MaxValue; for (int i = 0; i <= n; i++) mn = Mathf.Min(mn, pos[k, i].y); if (mn <= globalMin + 0.04f * h) feet.Add(k); }
            float dt = clip.length / n;
            var speeds = new List<float>(); int backward = 0, forward = 0, sideways = 0;
            foreach (int k in feet)
            {
                float mn = float.MaxValue; for (int i = 0; i <= n; i++) mn = Mathf.Min(mn, pos[k, i].y);
                float thr = mn + 0.03f * h;
                for (int i = 1; i <= n; i++)
                {
                    if (pos[k, i].y > thr || pos[k, i - 1].y > thr) continue;
                    Vector3 a = pos[k, i] - refPos[i], b = pos[k, i - 1] - refPos[i - 1];
                    Vector3 d = a - b; d.y = 0f;
                    float v = d.magnitude / dt;
                    if (v < 1e-4f) continue;
                    speeds.Add(v);
                    if (Mathf.Abs(d.z) >= Mathf.Abs(d.x)) { if (d.z < 0f) backward++; else forward++; } else sideways++;
                }
            }
            Vector3 pd = refPos[n] - refPos[0]; pd.y = 0f; // clip com deslocamento na pelve (root motion "solto" no legacy)
            string bcols = MethodB(go, bones, pos, n, dt, h) + "," + MethodC(go, bones, pos, n, dt, h) + "," + MethodD(go, clip, bones, pos, n, dt, h)
                + string.Format(CultureInfo.InvariantCulture, ",{0:F3},{1}", pd.magnitude / clip.length, pelvis != null ? pelvis.name.Replace(',', ' ') : "");
            if (speeds.Count == 0) { sb.AppendLine($"{resPath},{MonsterStrideTable.RigSignature(go.transform)},{clip.name},{clip.length:F3},{h:F3},{feet.Count},,,,no ground contact found (flyer/hover?),{bcols}"); return; }
            speeds.Sort();
            float med = speeds[speeds.Count / 2];
            bool dirOk = backward >= forward && backward + forward >= sideways; // pé apoiado vai para trás em relação ao corpo
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0},{9},{1},{2:F3},{3:F3},{4},{5:F3},{6:F4},{7},{8},{10}",
                resPath, clip.name, clip.length, h, feet.Count, med, med / h, dirOk, wasLegacy ? "legacy" : "generic", MonsterStrideTable.RigSignature(go.transform), bcols));
        }

        /// <summary>
        /// Método D (round 4): pela MALHA. Amostra o clip, BakeMesh a cada quadro; pernas = grupos de vértices (pelo osso
        /// dominante do skin, ou o pai do pedaço rígido) que descem até perto do chão, unidos por cadeia pai/filho. Contato =
        /// quadros em que o vértice mais baixo DAQUELA perna está perto do mínimo dela; velocidade = deslocamento horizontal
        /// (menos a deriva da raiz) do vértice que tocou primeiro, do toque até a saída, ÷ duração. Mesmo critério de
        /// confiança do B.
        /// </summary>
        private static string MethodD(GameObject go, AnimationClip clip, Transform[] bones, Vector3[,] pos, int n, float dt, float h)
        {
            var skel = SkeletonRoot(go.transform);
            int si = skel != null ? Array.IndexOf(bones, skel) : -1;
            Vector3 drift = si >= 0 ? (pos[si, n] - pos[si, 0]) / n : Vector3.zero; drift.y = 0f;
            // vértice -> osso "dono"
            var owners = new List<Transform>(); var srcs = new List<(Renderer r, int count)>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is SkinnedMeshRenderer sk && sk.sharedMesh != null && sk.bones != null && sk.bones.Length > 0)
                {
                    var bw = sk.sharedMesh.boneWeights;
                    if (bw.Length != sk.sharedMesh.vertexCount) continue;
                    foreach (var w in bw) owners.Add(sk.bones[Mathf.Clamp(w.boneIndex0, 0, sk.bones.Length - 1)]);
                    srcs.Add((r, sk.sharedMesh.vertexCount));
                }
                else if (r is MeshRenderer && r.GetComponent<MeshFilter>() is MeshFilter mf && mf.sharedMesh != null)
                {
                    int c = mf.sharedMesh.vertexCount; var o = r.transform.parent != null ? r.transform.parent : r.transform;
                    for (int i = 0; i < c; i++) owners.Add(o);
                    srcs.Add((r, c));
                }
            }
            int V = owners.Count;
            if (V == 0) return "0,,,,False";
            int stride = Mathf.Max(1, V / 6000); // até ~6k vértices por quadro
            var vidx = new List<int>(); for (int v = 0; v < V; v += stride) vidx.Add(v);
            int M = vidx.Count;
            var P = new Vector3[n + 1, M];
            var tmp = new Mesh(); var all = new Vector3[V];
            for (int i = 0; i <= n; i++)
            {
                clip.SampleAnimation(go, clip.length * i / n);
                int off = 0;
                foreach (var (r, count) in srcs)
                {
                    Vector3[] vs; Matrix4x4 m = r.transform.localToWorldMatrix;
                    if (r is SkinnedMeshRenderer sk) { sk.BakeMesh(tmp, true); vs = tmp.vertices; }
                    else vs = r.GetComponent<MeshFilter>().sharedMesh.vertices;
                    for (int v = 0; v < count && v < vs.Length; v++) all[off + v] = m.MultiplyPoint3x4(vs[v]);
                    off += count;
                }
                for (int j = 0; j < M; j++) P[i, j] = all[vidx[j]];
            }
            UnityEngine.Object.DestroyImmediate(tmp);
            float gMin = float.MaxValue; var vMin = new float[M];
            for (int j = 0; j < M; j++) { float mn = float.MaxValue; for (int i = 0; i <= n; i++) mn = Mathf.Min(mn, P[i, j].y); vMin[j] = mn; gMin = Mathf.Min(gMin, mn); }
            // grupos por osso dono, só vértices que chegam a ≤ 6% da altura do chão
            var byBone = new Dictionary<Transform, List<int>>();
            for (int j = 0; j < M; j++)
            {
                if (vMin[j] > gMin + 0.06f * h) continue;
                var o = owners[vidx[j]]; if (!byBone.TryGetValue(o, out var l)) byBone[o] = l = new List<int>(); l.Add(j);
            }
            // une ossos da mesma cadeia (um é ancestral do outro a ≤ 3 níveis)
            var keys = byBone.Keys.ToList(); var root = keys.ToDictionary(k => k, k => k);
            Transform Find(Transform t) { while (root[t] != t) t = root[t]; return t; }
            for (int a = 0; a < keys.Count; a++) for (int b = 0; b < keys.Count; b++)
            {
                if (a == b) continue; Transform p = keys[b].parent; int d = 0;
                while (p != null && d < 3) { if (p == keys[a]) { root[Find(keys[b])] = Find(keys[a]); break; } p = p.parent; d++; }
            }
            var legs = keys.GroupBy(Find).Select(g => g.SelectMany(k => byBone[k]).ToList()).Where(l => l.Count >= 3).ToList();
            var perLeg = new List<float>();
            foreach (var leg in legs)
            {
                var low = new float[n + 1]; var lowIdx = new int[n + 1];
                for (int i = 0; i <= n; i++) { float mn = float.MaxValue; int bi = -1; foreach (int j in leg) if (P[i, j].y < mn) { mn = P[i, j].y; bi = j; } low[i] = mn; lowIdx[i] = bi; }
                float lmn = low.Min(), lmx = low.Max();
                if (lmx - lmn < 0.015f * h) continue; // perna que nunca sobe: corpo/rabo arrastando
                float thr = lmn + Mathf.Max(0.02f * h, 0.2f * (lmx - lmn));
                var seg = new List<float>(); int start = -1;
                for (int i = 0; i <= n + 1; i++)
                {
                    bool st = i <= n && low[i] <= thr;
                    if (st) { if (start < 0) start = i; }
                    else if (start >= 0)
                    {
                        int end = i - 1;
                        if (end - start >= 3)
                        {
                            int j = lowIdx[start];
                            Vector3 d = (P[end, j] - drift * end) - (P[start, j] - drift * start); d.y = 0f;
                            seg.Add(d.magnitude / ((end - start) * dt));
                        }
                        start = -1;
                    }
                }
                if (seg.Count == 0) continue;
                seg.Sort(); perLeg.Add(seg[seg.Count / 2]);
            }
            if (perLeg.Count == 0) return $"{legs.Count},,,,False";
            var sorted = perLeg.OrderBy(v => v).ToList(); float med = sorted[sorted.Count / 2];
            var near = perLeg.Where(v => Mathf.Abs(v - med) <= 0.35f * med).ToList();
            float avg = near.Count > 0 ? near.Average() : 0f;
            float cv = near.Count >= 2 ? Mathf.Sqrt(near.Select(v => (v - avg) * (v - avg)).Average()) / Mathf.Max(1e-4f, avg) : 9f;
            float norm = med / h;
            bool reliable = near.Count >= 2 && near.Count >= 0.5f * perLeg.Count && cv <= 0.35f && norm >= 0.08f && norm <= 5f;
            return string.Format(CultureInfo.InvariantCulture, "{0},{1:F3},{2:F4},{3:F2},{4}", perLeg.Count, med, norm, cv, reliable);
        }

        private static readonly System.Text.RegularExpressions.Regex FootName =
            new System.Text.RegularExpressions.Regex("(foot|toe|paw|claw|ankle|heel|tars|phalan|hoof|leg|calf|shin|knee)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>
        /// Método C (round 3): pernas pelo NOME dos ossos (foot/toe/paw/claw/leg…, o mais fundo de cada cadeia), apoio = o
        /// quarto mais baixo da faixa de altura de CADA osso, velocidade = deslocamento do segmento de apoio ÷ duração
        /// (mesma referência do B). Serve para rigs onde a ponta geométrica é unha/rabo e o pé de verdade tem nome.
        /// </summary>
        private static string MethodC(GameObject go, Transform[] bones, Vector3[,] pos, int n, float dt, float h)
        {
            var skel = SkeletonRoot(go.transform);
            int si = skel != null ? Array.IndexOf(bones, skel) : -1;
            Vector3 drift = si >= 0 ? (pos[si, n] - pos[si, 0]) / n : Vector3.zero; drift.y = 0f;
            var named = new List<int>();
            for (int k = 0; k < bones.Length; k++) if (FootName.IsMatch(bones[k].name)) named.Add(k);
            var tips = named.Where(k => !named.Any(j => j != k && bones[j].IsChildOf(bones[k]))).ToList();
            var perFoot = new List<float>(); var used = new List<string>();
            foreach (int k in tips)
            {
                float mn = float.MaxValue, mx = float.MinValue;
                for (int i = 0; i <= n; i++) { mn = Mathf.Min(mn, pos[k, i].y); mx = Mathf.Max(mx, pos[k, i].y); }
                if (mx - mn < 0.01f * h) continue;
                float thr = mn + 0.25f * (mx - mn);
                var seg = new List<float>(); int start = -1;
                for (int i = 0; i <= n + 1; i++)
                {
                    bool st = i <= n && pos[k, i].y <= thr;
                    if (st) { if (start < 0) start = i; }
                    else if (start >= 0)
                    {
                        int end = i - 1;
                        if (end - start >= 3)
                        {
                            Vector3 a = pos[k, start] - drift * start, b = pos[k, end] - drift * end; Vector3 d = b - a; d.y = 0f;
                            seg.Add(d.magnitude / ((end - start) * dt));
                        }
                        start = -1;
                    }
                }
                if (seg.Count == 0) continue;
                seg.Sort(); perFoot.Add(seg[seg.Count / 2]); used.Add(bones[k].name.Replace(',', ' '));
            }
            string names = string.Join(" ", used.Take(8));
            if (perFoot.Count == 0) return $"{tips.Count},,,,False,{names}";
            var sorted = perFoot.OrderBy(v => v).ToList();
            float med = sorted[sorted.Count / 2];
            var near = perFoot.Where(v => Mathf.Abs(v - med) <= 0.35f * med).ToList();
            float avg = near.Count > 0 ? near.Average() : 0f;
            float cv = near.Count >= 2 ? Mathf.Sqrt(near.Select(v => (v - avg) * (v - avg)).Average()) / Mathf.Max(1e-4f, avg) : 9f;
            float norm = med / h;
            bool reliable = near.Count >= 2 && near.Count >= 0.5f * perFoot.Count && cv <= 0.35f && norm >= 0.08f && norm <= 5f;
            return string.Format(CultureInfo.InvariantCulture, "{0},{1:F3},{2:F4},{3:F2},{4},{5}", perFoot.Count, med, norm, cv, reliable, names);
        }

        /// <summary>
        /// Método B (round 3): cada perna pelo próprio mínimo. Candidatos = ossos-ponta no quarto inferior do corpo que
        /// sobem/descem e vão e voltam na horizontal; apoio = amostras perto do mínimo DAQUELE osso; velocidade = deslocamento
        /// do segmento de apoio ÷ duração, em relação à raiz do modelo (clip no lugar; deriva linear do esqueleto removida).
        /// Confiável: ≥ 2 pernas concordando (CV ≤ 0,35) e passada plausível.
        /// </summary>
        private static string MethodB(GameObject go, Transform[] bones, Vector3[,] pos, int n, float dt, float h)
        {
            var skel = SkeletonRoot(go.transform);
            int si = skel != null ? Array.IndexOf(bones, skel) : -1;
            Vector3 drift = si >= 0 ? (pos[si, n] - pos[si, 0]) / n : Vector3.zero; drift.y = 0f;
            float globalMin = float.MaxValue;
            for (int k = 0; k < bones.Length; k++) for (int i = 0; i <= n; i++) globalMin = Mathf.Min(globalMin, pos[k, i].y);
            var cand = new List<int>(); var mins = new Dictionary<int, float>(); var ranges = new Dictionary<int, float>();
            for (int k = 0; k < bones.Length; k++)
            {
                float mn = float.MaxValue, mx = float.MinValue; Vector3 mean = Vector3.zero;
                for (int i = 0; i <= n; i++) { float y = pos[k, i].y; mn = Mathf.Min(mn, y); mx = Mathf.Max(mx, y); mean += pos[k, i] - drift * i; }
                mean /= (n + 1);
                float hr = 0f;
                for (int i = 0; i <= n; i++) { Vector3 d = pos[k, i] - drift * i - mean; d.y = 0f; hr = Mathf.Max(hr, d.magnitude); }
                if (mn > globalMin + 0.25f * h || mx - mn < 0.015f * h || hr < 0.04f * h) continue;
                cand.Add(k); mins[k] = mn; ranges[k] = mx - mn;
            }
            // só pontas: descarta candidato que tem descendente candidato
            var tips = cand.Where(k => !cand.Any(j => j != k && bones[j].IsChildOf(bones[k]))).ToList();
            var perFoot = new List<float>();
            foreach (int k in tips)
            {
                float thr = mins[k] + Mathf.Max(0.02f * h, 0.2f * ranges[k]);
                var segSpeeds = new List<float>();
                int start = -1; int stanceSamples = 0;
                for (int i = 0; i <= n + 1; i++)
                {
                    bool st = i <= n && pos[k, i].y <= thr;
                    if (st) { stanceSamples++; if (start < 0) start = i; }
                    else if (start >= 0)
                    {
                        int end = i - 1;
                        if (end - start >= 3)
                        {
                            Vector3 a = pos[k, start] - drift * start, b = pos[k, end] - drift * end; Vector3 d = b - a; d.y = 0f;
                            segSpeeds.Add(d.magnitude / ((end - start) * dt));
                        }
                        start = -1;
                    }
                }
                if (segSpeeds.Count == 0 || stanceSamples < 0.1f * n) continue;
                segSpeeds.Sort(); perFoot.Add(segSpeeds[segSpeeds.Count / 2]);
            }
            if (perFoot.Count == 0) return $"{tips.Count},,,,False";
            perFoot.Sort();
            float med = perFoot[perFoot.Count / 2];
            float mean2 = perFoot.Average();
            float sd = Mathf.Sqrt(perFoot.Select(v => (v - mean2) * (v - mean2)).Average());
            float cv = mean2 > 1e-4f ? sd / mean2 : 9f;
            // robusto: usa só as pernas perto da mediana para o CV final (descarta rabo/asa/arma)
            var near = perFoot.Where(v => Mathf.Abs(v - med) <= 0.35f * med).ToList();
            float cvNear = near.Count >= 2 ? Mathf.Sqrt(near.Select(v => (v - near.Average()) * (v - near.Average())).Average()) / Mathf.Max(1e-4f, near.Average()) : 9f;
            float norm = med / h;
            bool reliable = near.Count >= 2 && near.Count >= 0.5f * perFoot.Count && cvNear <= 0.35f && norm >= 0.08f && norm <= 5f;
            return string.Format(CultureInfo.InvariantCulture, "{0},{1:F3},{2:F4},{3:F2},{4}", perFoot.Count, med, norm, Mathf.Min(cv, cvNear), reliable);
        }
    }
}
