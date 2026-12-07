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
    /// Round 5: medida de foot sliding dos monstros do pack 2 com IK de pernas (MonsterLegRigCatalog).
    /// Sola de cada perna = vértices mais baixos com peso dominante na cadeia da perna; deslize = velocidade horizontal do
    /// centróide da sola nos quadros em que o rig diz que o pé está apoiado (antes: sem rig, apoiado = sola no chão).
    /// Saída: r5/metrics.csv, r5/frames.csv, r5/skin.txt, r5/sheet/*.png. Modelos: env PD_R5_MODELS (vírgulas) ou todos.
    /// </summary>
    public static class MonsterLegCapture
    {
        private const float Dt = 1f / 60f;
        private const int Frames = 240, Warm = 60, StripFrames = 8;
        private static string Out => "/var/tmp/locomotion_caps/r5";
        private static Camera _cam; private static RenderTexture _rt;

        public static readonly string[] AllModels =
        {
            "monster_rift_reaper", "monster_shadow_inquisitor", "monster_shroom_warden",
            "monster_slag_hound", "monster_venom_stalker", "monster_photon_scorpion", "monster_mecha_frog",
        };

        private struct Sc { public string Name; public Vector3 LocalVel; public float Yaw; public Sc(string n, Vector3 v, float y) { Name = n; LocalVel = v; Yaw = y; } }
        private static readonly Sc[] Scenarios =
        {
            new Sc("chase", new Vector3(0, 0, 4.5f), 0f), new Sc("backstep", new Vector3(0, 0, -2.35f), 0f),
            new Sc("strafe", new Vector3(1.8f, 0, 0), 0f), new Sc("turn", Vector3.zero, 150f),
            new Sc("chase_max", new Vector3(0, 0, 5.4f), 0f),
        };

        private static readonly StringBuilder Csv = new StringBuilder("actor,scenario,variant,median_mps,mean_mps,p90_mps,samples,steps,ik_err_max_m,note\n");
        private static readonly StringBuilder FramesCsv = new StringBuilder("actor,scenario,frame,leg,planted,slip_mps,ik_err_m,twist_deg,hip,knee,ankle,target,root\n");
        private static readonly StringBuilder Skin = new StringBuilder();

        public static void Run()
        {
            int fails = 0;
            try
            {
                Directory.CreateDirectory(Path.Combine(Out, "sheet"));
                MonsterLegRigCatalogEditorHook.IncludeDisabled = true;
                SetupStage();
                string env = Environment.GetEnvironmentVariable("PD_R5_MODELS");
                var models = string.IsNullOrEmpty(env) ? AllModels : env.Split(',');
                foreach (var m in models)
                {
                    foreach (var variant in new[] { "before", "after" })
                        foreach (var sc in Scenarios)
                        {
                            string only = Environment.GetEnvironmentVariable("PD_R5_SCEN");
                            if (!string.IsNullOrEmpty(only) && !only.Split(',').Contains(sc.Name)) continue;
                            try { One(m.Trim(), sc, variant); }
                            catch (Exception ex) { fails++; Debug.LogError($"[R5Cap] {m} {sc.Name} {variant}: {ex}"); Csv.AppendLine($"{m},{sc.Name},{variant},ERROR,,,,,,\"{ex.Message.Replace('"', '\'')}\""); }
                        }
                }
            }
            finally
            {
                MonsterLegRigCatalogEditorHook.IncludeDisabled = false;
                string tag = Environment.GetEnvironmentVariable("PD_R5_TAG") ?? "all";
                File.WriteAllText(Path.Combine(Out, $"metrics_{tag}.csv"), Csv.ToString());
                File.WriteAllText(Path.Combine(Out, $"frames_{tag}.csv"), FramesCsv.ToString());
                File.WriteAllText(Path.Combine(Out, $"skin_{tag}.txt"), Skin.ToString());
            }
            if (Application.isBatchMode) EditorApplication.Exit(fails == 0 ? 0 : 3);
        }

        private static void SetupStage()
        {
            var l = new GameObject("Sun").AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.3f;
            l.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>(); fill.type = LightType.Directional; fill.intensity = 0.5f;
            fill.transform.rotation = Quaternion.Euler(20f, 150f, 0f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground"; ground.transform.localScale = Vector3.one * 40f;
            var gm = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(0.32f, 0.30f, 0.30f) };
            ground.GetComponent<Renderer>().sharedMaterial = gm;
            var mm = new Material(gm) { color = new Color(0.75f, 0.75f, 0.68f) };
            for (int i = -40; i <= 40; i++)
                foreach (bool alongX in new[] { true, false })
                {
                    var m = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    UnityEngine.Object.DestroyImmediate(m.GetComponent<Collider>());
                    m.transform.position = alongX ? new Vector3(0f, 0.002f, i * 0.5f) : new Vector3(i * 0.5f, 0.002f, 0f);
                    m.transform.localScale = alongX ? new Vector3(80f, 0.004f, 0.015f) : new Vector3(0.015f, 0.004f, 80f);
                    m.GetComponent<Renderer>().sharedMaterial = mm;
                }
            _cam = new GameObject("CaptureCam").AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.08f, 0.08f, 0.1f);
            _cam.fieldOfView = 35f;
            _rt = new RenderTexture(320, 320, 24);
            _cam.targetTexture = _rt;
        }

        private static void Frame(Vector3 focus, float size, string name)
        {
            Vector3 c = focus + Vector3.up * size * 0.35f;
            _cam.transform.position = c + new Vector3(size * 2.6f, size * 0.9f, size * 0.9f);
            _cam.transform.LookAt(c);
            _cam.Render();
            RenderTexture.active = _rt;
            var tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(Out, "sheet", name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static string V(Vector3 v) => $"{F(v.x)} {F(v.y)} {F(v.z)}";
        private static string F(float v) => v.ToString("F3", CultureInfo.InvariantCulture);

        private static void One(string model, Sc sc, string variant)
        {
            var prefab = Resources.Load<GameObject>(model.Contains("/") ? "Models/" + model : "Models/Monsters/" + model); // round 7: "KharDun/x" fora de Monsters
            if (prefab == null) throw new Exception("prefab não encontrado");
            var go = UnityEngine.Object.Instantiate(prefab);
            go.name = "Blender_" + model;
            try
            {
                var root = go.transform;
                root.position = Vector3.zero; root.rotation = Quaternion.identity;
                var smr = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderByDescending(r => r.sharedMesh != null ? r.sharedMesh.vertexCount : 0).First();
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                var bv0 = baked.vertices;
                float minY = float.MaxValue, maxY = float.MinValue;
                foreach (var v in bv0) { float y = smr.transform.TransformPoint(v).y; minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
                root.position = new Vector3(0f, -minY, 0f); // sola no chão (y = 0)
                float h = maxY - minY;

                var spec = MonsterLegRigCatalog.Find(root);
                if (variant == "after" && sc.Name == "chase") Debug.Log($"[R5Sig] {model} {MonsterStrideTable.RigSignature(root)}");
                if (variant == "after" && spec != null && spec.Upper != null) { EnsureTips(spec, root, smr, model); EnsureAnkles(spec, root, smr, model); }
                var walk = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(prefab)).OfType<AnimationClip>()
                    .FirstOrDefault(c => !c.name.StartsWith("__preview") && c.name.ToLower().Contains("walk"));

                MonsterLegRigSpec saved = null;
                if (variant == "before" && spec != null) { saved = spec; MonsterLegRigCatalogEditorHook.Disabled = true; }
                var mob = go.AddComponent<MonsterAnimationController>();
                try { mob.Initialize(); } finally { MonsterLegRigCatalogEditorHook.Disabled = false; }
                var rig = mob.LegRig;
                // sapo: saltos plantados (ProceduralRiglessGait) — "antes" = sem a marcha (corpo desliza com o clip)
                ProceduralRiglessGait hopper = null;
                if (variant == "after" && ProceduralRiglessGait.WantsGait(go, false)) hopper = ProceduralRiglessGait.Attach(go, ProceduralRiglessGait.Mode.Hop);
                bool frog = Find(root, ProceduralRiglessGait.FrogKey) != null;
                bool after = rig != null && rig.Active;
                if (variant == "after" && !after && spec != null) throw new Exception("rig não montou");

                // solas: por perna (rig) = vértices com peso dominante na cadeia; sem rig = mais baixos por quadrante
                var bw = smr.sharedMesh.boneWeights; var bones = smr.bones;
                int nLegs = after ? rig.Legs : (spec != null && spec.Upper != null ? spec.Upper.Length : frog ? 2 : 4);
                var legOfBone = new Dictionary<Transform, int>();
                if (after)
                {
                    for (int c = 0; c < nLegs; c++)
                    {
                        legOfBone[rig.LegBone(c)] = c;
                        foreach (var t in rig.LowerBone(c).GetComponentsInChildren<Transform>(true)) legOfBone[t] = c;
                        foreach (var fb in rig.FollowBones(c)) foreach (var t in fb.GetComponentsInChildren<Transform>(true)) legOfBone[t] = c;
                    }
                    bw = smr.sharedMesh.boneWeights; bones = smr.bones;
                }
                else if (spec != null && spec.Upper != null)
                    for (int c = 0; c < spec.Upper.Length; c++)
                    {
                        Transform up = Find(root, spec.Upper[c]);
                        if (up == null) continue;
                        Transform lo = Find(root, spec.Lower[c]);
                        legOfBone[up] = c;
                        if (lo != null) foreach (var t in lo.GetComponentsInChildren<Transform>(true)) legOfBone[t] = c;
                        foreach (var fl in FollowOf(spec, root, c)) foreach (var t in fl.GetComponentsInChildren<Transform>(true)) legOfBone[t] = c;
                    }
                var legVerts = new List<int>[nLegs]; for (int c = 0; c < nLegs; c++) legVerts[c] = new List<int>();
                for (int i = 0; i < bw.Length; i++)
                {
                    int bi = bw[i].boneIndex0;
                    if (bi < 0 || bi >= bones.Length || bones[bi] == null) continue;
                    if (legOfBone.TryGetValue(bones[bi], out int lg) && lg < nLegs) legVerts[lg].Add(i);
                }
                if (frog)
                {
                    for (int i = 0; i < bw.Length; i++)
                    {
                        int bi = bw[i].boneIndex0; if (bi < 0 || bi >= bones.Length || bones[bi] == null) continue;
                        if (bones[bi].name == "Foot.L") legVerts[0].Add(i); else if (bones[bi].name == "Foot.R") legVerts[1].Add(i);
                    }
                }
                else if (spec == null || spec.Upper == null)
                {
                    // sem cadeia: quadrantes (esq/dir × frente/trás) dos vértices
                    for (int i = 0; i < bv0.Length; i++) { var w = smr.transform.TransformPoint(bv0[i]); legVerts[(w.x > 0 ? 1 : 0) + (w.z > 0 ? 0 : 2)].Add(i); }
                }
                var soles = new List<int>[nLegs];
                for (int c = 0; c < nLegs; c++)
                {
                    float lowY = float.MaxValue;
                    foreach (int i in legVerts[c]) lowY = Mathf.Min(lowY, smr.transform.TransformPoint(bv0[i]).y);
                    soles[c] = legVerts[c].Where(i => smr.transform.TransformPoint(bv0[i]).y < lowY + 0.025f * h).ToList();
                }
                if (variant == "after" && sc.Name == "chase" || spec == null && variant == "before" && sc.Name == "chase") SkinReport(model, smr, soles, bw, bones);

                float clipT = 0f; Vector3 vel = Vector3.zero;
                var prev = new Vector3[nLegs]; var prevPl = new bool[nLegs];
                var slips = new List<float>(); int steps = 0; float ikMax = 0f;
                int stripEvery = (Frames - Warm) / StripFrames;
                for (int f = 0; f < Frames; f++)
                {
                    Vector3 target = root.rotation * sc.LocalVel;
                    vel = Vector3.MoveTowards(vel, target, 20f * Dt);
                    root.position += vel * Dt;
                    root.rotation = Quaternion.Euler(0f, sc.Yaw * Dt, 0f) * root.rotation;
                    mob.SetLocomotion(sc.Yaw != 0f ? root.forward * 0.6f : vel, root.forward);
                    float pb = mob.CurrentLoopSpeed;
                    if (walk != null) { clipT = Mathf.Repeat(clipT + pb * Dt, walk.length); walk.SampleAnimation(go, clipT); }
                    mob.TickLegs(Dt);
                    if (Environment.GetEnvironmentVariable("PD_R5_DIAGBONE") is string db && db.Length > 0 && f % 20 == 0)
                    {
                        var dbt = Find(root, db);
                        if (dbt != null) Debug.Log($"[R5Diag] {model} {sc.Name} {variant} f{f} {db} local {V(dbt.localPosition)} world {V(dbt.position)} parent {(dbt.parent != null ? dbt.parent.name + " " + V(dbt.parent.position) + " s" + V(dbt.parent.lossyScale) : "-")} child0 {V(root.GetChild(0).localPosition)}");
                    }
                    if (hopper != null) hopper.Tick(Dt);
                    smr.BakeMesh(baked, true);
                    var bv = baked.vertices;
                    for (int c = 0; c < nLegs; c++)
                    {
                        if (soles[c].Count == 0) continue;
                        Vector3 cc = Vector3.zero; float low = float.MaxValue;
                        foreach (int i in soles[c]) { var w = smr.transform.TransformPoint(bv[i]); cc += w; low = Mathf.Min(low, w.y); }
                        cc /= soles[c].Count;
                        bool planted = after ? rig.IsFootPlanted(c) : hopper != null ? !hopper.Planner.IsHopping : low <= 0.03f;
                        Vector3 fv = (cc - prev[c]) / Dt; fv.y = 0f;
                        if (f >= Warm && planted && prevPl[c]) slips.Add(fv.magnitude);
                        if (f >= Warm && !planted && prevPl[c]) steps++;
                        if (f >= Warm && after) ikMax = Mathf.Max(ikMax, rig.LastIkError[c]);
                        if (f >= Warm && after)
                            FramesCsv.AppendLine($"{model},{sc.Name},{f},{c},{(planted && prevPl[c] ? 1 : 0)},{F(fv.magnitude)},{F(rig.LastIkError[c])},{rig.LastTwist[c].ToString("F1", CultureInfo.InvariantCulture)},{V(rig.LegBone(c).position)},{V(rig.LowerBone(c).position)},{V(rig.FootBone(c).position)},{V(rig.FootWorld(c))},{V(root.position)}");
                        prev[c] = cc; prevPl[c] = planted;
                    }
                    if (f >= Warm && (f - Warm) % stripEvery == 0 && (f - Warm) / stripEvery < StripFrames && sc.Name != "chase_max")
                    {
                        Vector3 bc = smr.bounds.center; bc.y = 0f;
                        Frame(bc, h, $"{model.Replace('/', '_')}_{variant}_{sc.Name}_f{(f - Warm) / stripEvery:00}");
                    }
                }
                UnityEngine.Object.DestroyImmediate(baked);
                string note = after ? $"IK {rig.Legs} pernas, perna {F(rig.LegLengthWorld)} m" : hopper != null ? $"saltos plantados ({hopper.Planner.Hops} saltos)" : "sem IK (clip, playback casado)";
                Csv.AppendLine($"{model},{sc.Name},{variant},{Stats(slips)},{slips.Count},{steps},{F(ikMax)},{note}");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        /// <summary>Ponta da canela (vértice mais baixo com peso dominante nela) para pernas sem osso de pé; loga para o catálogo.</summary>
        private static void EnsureTips(MonsterLegRigSpec spec, Transform root, SkinnedMeshRenderer smr, string model)
        {
            if (spec.Foot == null || spec.Foot.All(x => !string.IsNullOrEmpty(x))) return;
            if (spec.TipLocal != null && spec.TipLocal.Length == spec.Upper.Length) return;
            var baked = new Mesh(); smr.BakeMesh(baked, true); var bv = baked.vertices; UnityEngine.Object.DestroyImmediate(baked);
            var bw = smr.sharedMesh.boneWeights; var bones = smr.bones;
            var tips = new Vector3[spec.Upper.Length];
            var sb = new StringBuilder($"TipLocal {model}: new[] {{ ");
            for (int c = 0; c < spec.Upper.Length; c++)
            {
                var lo = Find(root, spec.Lower[c]);
                float best = float.MaxValue; Vector3 bp = lo.position;
                for (int i = 0; i < bw.Length; i++)
                {
                    int bi = bw[i].boneIndex0;
                    if (bi < 0 || bi >= bones.Length || bones[bi] != lo) continue;
                    var w = smr.transform.TransformPoint(bv[i]);
                    if (w.y < best) { best = w.y; bp = w; }
                }
                tips[c] = lo.InverseTransformPoint(bp);
                sb.Append($"new Vector3({tips[c].x.ToString("F6", CultureInfo.InvariantCulture)}f, {tips[c].y.ToString("F6", CultureInfo.InvariantCulture)}f, {tips[c].z.ToString("F6", CultureInfo.InvariantCulture)}f), ");
            }
            spec.TipLocal = tips;
            Skin.AppendLine(sb.Append("}").ToString());
        }

        private static IEnumerable<Transform> FollowOf(MonsterLegRigSpec spec, Transform root, int c)
        {
            if (spec.FootFollow == null || c >= spec.FootFollow.Length || string.IsNullOrEmpty(spec.FootFollow[c])) yield break;
            foreach (var n in spec.FootFollow[c].Split(',')) { var t = Find(root, n.Trim()); if (t != null) yield return t; }
        }

        /// <summary>Tornozelo acima da sola por perna (unidades do modelo): vértice mais baixo da canela e abaixo.</summary>
        private static void EnsureAnkles(MonsterLegRigSpec spec, Transform root, SkinnedMeshRenderer smr, string model)
        {
            if (spec.AnkleH != null && spec.AnkleH.Length == spec.Upper.Length) return;
            var baked = new Mesh(); smr.BakeMesh(baked, true); var bv = baked.vertices; UnityEngine.Object.DestroyImmediate(baked);
            var bw = smr.sharedMesh.boneWeights; var bones = smr.bones;
            var ank = new float[spec.Upper.Length];
            var sb = new StringBuilder($"AnkleH {model}: new[] {{ ");
            for (int c = 0; c < spec.Upper.Length; c++)
            {
                var lo = Find(root, spec.Lower[c]);
                var chain = new HashSet<Transform>(lo.GetComponentsInChildren<Transform>(true));
                foreach (var fl in FollowOf(spec, root, c)) chain.UnionWith(fl.GetComponentsInChildren<Transform>(true));
                float low = float.MaxValue;
                for (int i = 0; i < bw.Length; i++)
                {
                    int bi = bw[i].boneIndex0;
                    if (bi < 0 || bi >= bones.Length || !chain.Contains(bones[bi])) continue;
                    low = Mathf.Min(low, smr.transform.TransformPoint(bv[i]).y);
                }
                string fn = spec.Foot != null && c < spec.Foot.Length ? spec.Foot[c] : null;
                Vector3 fp = !string.IsNullOrEmpty(fn) ? Find(root, fn).position : lo.TransformPoint(spec.TipLocal != null ? spec.TipLocal[c] : Vector3.zero);
                ank[c] = Mathf.Max(0f, fp.y - low) / Mathf.Abs(root.lossyScale.y);
                sb.Append($"{ank[c].ToString("F4", CultureInfo.InvariantCulture)}f, ");
            }
            spec.AnkleH = ank;
            Skin.AppendLine(sb.Append("}").ToString());
        }

        private static void SkinReport(string model, SkinnedMeshRenderer smr, List<int>[] soles, BoneWeight[] bw, Transform[] bones)
        {
            Skin.AppendLine($"== {model}: peso por osso nos vértices da sola (soma)");
            for (int c = 0; c < soles.Length; c++)
            {
                var acc = new Dictionary<string, float>();
                void Add(int bi, float w) { if (w <= 0f || bi < 0 || bi >= bones.Length || bones[bi] == null) return; string n = bones[bi].name; acc[n] = (acc.TryGetValue(n, out float o) ? o : 0f) + w; }
                foreach (int i in soles[c]) { var b = bw[i]; Add(b.boneIndex0, b.weight0); Add(b.boneIndex1, b.weight1); Add(b.boneIndex2, b.weight2); Add(b.boneIndex3, b.weight3); }
                float tot = acc.Values.Sum();
                Skin.AppendLine($"  perna {c} ({soles[c].Count} vért): " + string.Join(", ", acc.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {100f * k.Value / Mathf.Max(1e-6f, tot):F0}%")));
            }
        }

        private static string Stats(List<float> v)
        {
            if (v.Count == 0) return "-,-,-";
            v.Sort(); float sum = 0f; foreach (var x in v) sum += x;
            return $"{F(v[v.Count / 2])},{F(sum / v.Count)},{F(v[Mathf.Min(v.Count - 1, (int)(v.Count * 0.9f))])}";
        }
    }
}
