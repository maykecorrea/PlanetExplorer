using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Mayke pt499u — medição de foot sliding + tiras de quadros (antes/depois) por ator:
    /// Lobo de Magma (sem pernas × pernas procedurais), bípede Mixamo (monstro e herói: caminho antigo × direcional),
    /// monstro Legacy (Walk 1,0x × casado/ré) e caranguejo comum.
    /// Saída: /var/tmp/locomotion_caps/{before,after}/&lt;ator&gt;_&lt;cena&gt;_fNN.png e measure.csv.
    /// Uso: -executeMethod PlanetDiscover.EditorTools.LocomotionFootSlideCapture.Run
    /// </summary>
    public static class LocomotionFootSlideCapture
    {
        private const float Dt = 1f / 60f;
        private const int Frames = 180;         // 3 s por cena (60 fps; o 1º segundo é aquecimento e não entra na medida)
        private const int StripFrames = 8;
        private static string Root => Environment.GetEnvironmentVariable("PD_LOCO_OUT") ?? "/var/tmp/locomotion_caps";
        private static RenderTexture _rt;
        private static Camera _cam;
        private static readonly StringBuilder Csv = new StringBuilder();

        private struct Scenario
        {
            public string Name; public Vector3 LocalVel; public float YawRate;
            public Scenario(string n, Vector3 v, float w) { Name = n; LocalVel = v; YawRate = w; }
        }

        public static void Run()
        {
            int fails = 0;
            Csv.Clear(); WolfFrames.Length = 0; WolfFrames.Append("scenario,frame,leg,planted,slip_mps,ik_err_m,twist_deg,skid,bone_x,bone_z,plan_x,plan_z,bone_y\n");
            Csv.AppendLine("actor,scenario,variant,ground_speed_mps,planted_median_mps,planted_mean_mps,planted_p90_mps,steps,notes");
            try
            {
                HumanoidFootPlanting.InstantMoveLock = Environment.GetEnvironmentVariable("PD_LOCO_NOINSTANT") != "1";
                HumanoidFootPlanting.ToePivotFlatRef = Environment.GetEnvironmentVariable("PD_LOCO_NOFLATREF") != "1";
                HumanoidFootPlanting.LockYawEnabled = true;
                HumanoidFootPlanting.PivotMode = Environment.GetEnvironmentVariable("PD_LOCO_PIVOT") == "1" ? 1 : 0;
                HumanoidFootPlanting.ToeDownPivot = Environment.GetEnvironmentVariable("PD_LOCO_NOTOEDOWN") != "1";
                HumanoidFootPlanting.LockGateByContact = Environment.GetEnvironmentVariable("PD_LOCO_NOGATE") != "1";
                if (Environment.GetEnvironmentVariable("PD_LOCO_NOLOCKYAW") == "1") HumanoidFootPlanting.LockYawEnabled = false;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                SetupStage();
                fails += Guard("lava_wolf", () => CaptureWolf());
                fails += Guard("biped_monster", () => CaptureBiped("cavern_stone_monster", "Models/KharDun/cavern_stone_monster", 2.0f));
                fails += Guard("hero_male", () => CaptureBiped("hero_male", "Models/Characters/Hero_Male_Base", 1.8f));
                fails += Guard("stagger", () => { CaptureStagger("hero_male", "Models/Characters/Hero_Male_Base", 1.8f); CaptureStagger("cavern_stone_monster", "Models/KharDun/cavern_stone_monster", 2.0f); });
                fails += Guard("calib", () => { CalibrateBiped("cavern_stone_monster", "Models/KharDun/cavern_stone_monster", 2.0f); CalibrateBiped("hero_male", "Models/Characters/Hero_Male_Base", 1.8f); File.WriteAllText(Path.Combine(Root, "calib.csv"), Calib.ToString()); });
                fails += Guard("legacy_slag_hound", () => CaptureLegacy("slag_hound", "Models/Monsters/monster_slag_hound"));
                fails += Guard("common_crab", () => CaptureCrab());
            }
            catch (Exception ex) { Debug.LogError("[LocoCapture] " + ex); fails++; }
            Directory.CreateDirectory(Root);
            File.WriteAllText(Path.Combine(Root, "measure.csv"), Csv.ToString());
            File.WriteAllText(Path.Combine(Root, "stagger_frames.csv"), StaggerFrames.ToString());
            File.WriteAllText(Path.Combine(Root, "wolf_frames.csv"), WolfFrames.ToString());
            File.WriteAllText(Path.Combine(Root, "biped_frames.csv"), BipedFrames.ToString());
            Debug.Log("[LocoCapture] measure.csv\n" + Csv);
            SetBipedFeatures(true);
            if (Application.isBatchMode) EditorApplication.Exit(fails == 0 ? 0 : 3);
        }

        private static int Guard(string what, Action a)
        {
            string only = Environment.GetEnvironmentVariable("PD_LOCO_ONLY");
            if (!string.IsNullOrEmpty(only) && Array.IndexOf(only.Split(','), what) < 0) return 0;
            try { a(); return 0; }
            catch (Exception ex) { Debug.LogError($"[LocoCapture] {what}: {ex}"); Csv.AppendLine($"{what},ERROR,,,,,,,\"{ex.Message.Replace('"', '\'')}\""); return 1; }
        }

        private static void SetupStage()
        {
            var lightGo = new GameObject("Sun");
            var l = lightGo.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.3f;
            lightGo.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>(); fill.type = LightType.Directional; fill.intensity = 0.5f;
            fill.transform.rotation = Quaternion.Euler(20f, 150f, 0f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground"; ground.transform.localScale = Vector3.one * 20f;
            var gm = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            gm.color = new Color(0.32f, 0.30f, 0.30f);
            ground.GetComponent<Renderer>().sharedMaterial = gm;
            // marcas no chão (grade) para ver deslize
            for (int i = -10; i <= 10; i++)
            {
                var m = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.DestroyImmediate(m.GetComponent<Collider>());
                m.transform.position = new Vector3(0f, 0.002f, i * 0.5f);
                m.transform.localScale = new Vector3(40f, 0.004f, 0.02f);
                m.GetComponent<Renderer>().sharedMaterial = gm;
                var mm = new Material(gm) { color = new Color(0.7f, 0.7f, 0.65f) };
                m.GetComponent<Renderer>().sharedMaterial = mm;
            }
            _cam = new GameObject("CaptureCam").AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.08f, 0.08f, 0.1f);
            _cam.fieldOfView = 35f;
            _rt = new RenderTexture(384, 384, 24);
            _cam.targetTexture = _rt;
        }

        private static void Frame(Transform subject, float size, string variant, string actor, string scenario, int idx)
        {
            Vector3 c = subject.position + Vector3.up * size * 0.45f;
            // câmera lateral fixa ao mundo (eixo X) para o deslize aparecer contra a grade
            _cam.transform.position = c + new Vector3(size * 3.2f, size * 0.6f, 0f);
            _cam.transform.LookAt(c);
            _cam.Render();
            RenderTexture.active = _rt;
            var tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            string dir = Path.Combine(Root, variant);
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, $"{actor}_{scenario}_f{idx:00}.png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static readonly Scenario[] QuadScenarios =
        {
            new Scenario("chase", new Vector3(0, 0, 4.5f), 0f),
            new Scenario("backstep", new Vector3(0, 0, -2.35f), 0f),
            new Scenario("strafe", new Vector3(1.8f, 0, 0), 0f),
            new Scenario("turn", Vector3.zero, 150f),
        };

        // ---------------- Lobo ----------------
        /// <summary>Sola por cadeia: Leg_{FL,FR,BL,BR}_Upper e filhos; 3% mais baixos (altura no espaço da raiz) de cada perna.</summary>
        private static bool ChainSoles(SkinnedMeshRenderer smr, Transform root, Vector3[] v0, List<int> soles, out IList<int> legOf)
        {
            var lo = new List<int>(); legOf = lo;
            var bones = smr.bones; var bw = smr.sharedMesh.boneWeights;
            var chainOf = new Dictionary<Transform, int>();
            for (int c = 0; c < 4; c++)
            {
                Transform up = null;
                foreach (var t in smr.rootBone != null ? smr.rootBone.root.GetComponentsInChildren<Transform>(true) : root.GetComponentsInChildren<Transform>(true))
                    if (t.name == ProceduralQuadrupedRig.SkeletonLegPrefix[c] + "_Upper" || t.name.EndsWith(":" + ProceduralQuadrupedRig.SkeletonLegPrefix[c] + "_Upper")) { up = t; break; }
                if (up == null) return false;
                foreach (var t in up.GetComponentsInChildren<Transform>(true)) chainOf[t] = c;
            }
            var per = new List<int>[4]; for (int c = 0; c < 4; c++) per[c] = new List<int>();
            for (int i = 0; i < v0.Length && i < bw.Length; i++)
            {
                var b = bw[i]; int bi = b.boneIndex0; float w = b.weight0;
                if (b.weight1 > w) { bi = b.boneIndex1; w = b.weight1; }
                if (b.weight2 > w) { bi = b.boneIndex2; w = b.weight2; }
                if (b.weight3 > w) { bi = b.boneIndex3; }
                if (bi < bones.Length && bones[bi] != null && chainOf.TryGetValue(bones[bi], out int c)) per[c].Add(i);
            }
            for (int c = 0; c < 4; c++)
            {
                if (per[c].Count == 0) { soles.Clear(); lo.Clear(); return false; }
                per[c].Sort((a, b) => v0[a].y.CompareTo(v0[b].y));
                int n = Math.Max(3, (int)(per[c].Count * 0.03f));
                for (int k = 0; k < n; k++) { soles.Add(per[c][k]); lo.Add(c); }
            }
            return true;
        }

        private static void CaptureWolf()
        {
            foreach (bool legs in new[] { false, true })
            {
                string variant = legs ? "after" : "before";
                foreach (var sc in QuadScenarios)
                {
                    var prefab = Resources.Load<GameObject>("Models/KharDun/" + KharDunLavaWolfRules.WolfAssetId);
                    var visual = UnityEngine.Object.Instantiate(prefab).transform;
                    visual.position = Vector3.zero;
                    HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(visual, 1.25f);
                    KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(visual.gameObject, "Models/KharDun/" + KharDunLavaWolfRules.WolfAssetId); // material do jogo (FBX cru é branco)
                    KharDunLavaWolfAnimator.ProceduralLegsEnabled = legs;
                    var wolf = KharDunLavaWolfAnimator.Attach(visual);
                    KharDunLavaWolfAnimator.ProceduralLegsEnabled = true;
                    try
                    {
                        var root = wolf.transform;
                        // pés: vértices mais baixos da malha (antes/depois medidos do mesmo jeito)
                        var smr = root.GetComponentInChildren<SkinnedMeshRenderer>();
                        var mf = root.GetComponentInChildren<MeshFilter>();
                        Mesh srcMesh = smr != null ? smr.sharedMesh : mf.sharedMesh;
                        var v0 = srcMesh.vertices;
                        if (smr != null)
                        {
                            // sola pela altura de MUNDO (o nó da malha do rig do Blender vem girado: y local não é "para cima")
                            var bk = new Mesh(); smr.BakeMesh(bk, true); var bv0 = bk.vertices; UnityEngine.Object.DestroyImmediate(bk);
                            v0 = new Vector3[bv0.Length];
                            for (int i = 0; i < bv0.Length; i++) v0[i] = root.InverseTransformPoint(smr.transform.TransformPoint(bv0[i]));
                        }
                        float minY = float.MaxValue; foreach (var v in v0) minY = Mathf.Min(minY, v.y);
                        float maxY = float.MinValue; foreach (var v in v0) maxY = Mathf.Max(maxY, v.y);
                        var soles = new List<int>();
                        IList<int> legOf; bool chainMapped = false;
                        if (smr == null)
                        {
                            for (int i = 0; i < v0.Length; i++) if (v0[i].y < minY + 0.03f * (maxY - minY)) soles.Add(i);
                            legOf = ClusterSoles(v0, soles);
                        }
                        else if (ChainSoles(smr, root, v0, soles, out var chainLeg))
                        {
                            // R5: sola por CADEIA da perna (vértices com osso dominante sob Leg_XX_Upper, 3% mais baixos de cada perna),
                            // igual à captura em Play. Por quadrante, correndo, o centróide ficava 33 cm acima do chão (pegava canela).
                            legOf = chainLeg; chainMapped = true;
                        }
                        else
                        {
                            // rig do Blender: a pose de bind não tem as 4 patas na mesma altura (os 3% mais baixos caíam todos
                            // numa pata só). Sola = mais baixos de CADA quadrante (esq/dir × frente/trás)
                            float cx = 0f, cz = 0f; foreach (var v in v0) { cx += v.x; cz += v.z; } cx /= v0.Length; cz /= v0.Length;
                            int Quad(Vector3 v) => (v.x > cx ? 1 : 0) + (v.z > cz ? 2 : 0);
                            var qMin = new[] { float.MaxValue, float.MaxValue, float.MaxValue, float.MaxValue };
                            foreach (var v in v0) { int q = Quad(v); qMin[q] = Mathf.Min(qMin[q], v.y); }
                            var lo = new List<int>(); legOf = lo;
                            for (int i = 0; i < v0.Length; i++) { int q = Quad(v0[i]); if (v0[i].y < qMin[q] + 0.03f * (maxY - minY)) { soles.Add(i); lo.Add(q); } }
                        }
                        var baked = new Mesh();
                        var prev = new Vector3[4]; var prevLow = new bool[4];
                        var slips = new List<float>(); int steps = 0;
                        float groundY = float.MaxValue;
                        Vector3 vel = Vector3.zero;
                        int warm = 60, stripEvery = (Frames - warm) / StripFrames;
                        var rig = wolf.Legs;
                        int[] rigLeg = { -1, -1, -1, -1 };
                        for (int f = 0; f < Frames; f++)
                        {
                            Vector3 target = root.rotation * sc.LocalVel;
                            vel = Vector3.MoveTowards(vel, target, 20f * Dt);
                            root.position += vel * Dt;
                            root.rotation = Quaternion.Euler(0f, sc.YawRate * Dt, 0f) * root.rotation;
                            wolf.Step(Dt);
                            Vector3[] bv; Transform bt;
                            if (smr != null) { smr.BakeMesh(baked, true); bv = baked.vertices; bt = smr.transform; }
                            else { bv = v0; bt = mf.transform; }
                            var cent = new Vector3[4]; var cnt = new int[4]; float[] lowY = { 9e9f, 9e9f, 9e9f, 9e9f };
                            for (int k = 0; k < soles.Count; k++)
                            {
                                int lg = legOf[k]; Vector3 w = bt.TransformPoint(bv[soles[k]]);
                                cent[lg] += w; cnt[lg]++; lowY[lg] = Mathf.Min(lowY[lg], w.y);
                            }
                            if (f <= 3) for (int lg = 0; lg < 4; lg++) groundY = Mathf.Min(groundY, lowY[lg]);
                            for (int lg = 0; lg < 4; lg++)
                            {
                                if (cnt[lg] == 0) continue;
                                Vector3 cc = cent[lg] / cnt[lg];
                                // casa pata↔perna do rig durante o aquecimento (no 1º quadro o rig ainda não inicializou e
                                // todas as pernas apontavam para a 0: "plantado" de todas era o da perna 0)
                                if (chainMapped && rig != null && f == warm - 1 && lg == 0) { for (int z = 0; z < 4; z++) rigLeg[z] = z; } // cadeia c = perna c do rig (mesma ordem FL,FR,BL,BR)
                                else if (rig != null && f == warm - 1 && lg == 0)
                                {
                                    // atribuição 1:1 (permutação de menor distância HORIZONTAL somada) com o rig já inicializado
                                    var cs = new Vector3[4]; for (int z = 0; z < 4; z++) cs[z] = cnt[z] > 0 ? cent[z] / cnt[z] : Vector3.one * 1e4f;
                                    float bestSum = float.MaxValue; int[] bestP = null;
                                    foreach (var perm in Perms4())
                                    {
                                        float sum = 0f;
                                        for (int z = 0; z < 4; z++) { Vector3 d = rig.FootWorld(perm[z]) - cs[z]; d.y = 0f; sum += d.magnitude; }
                                        if (sum < bestSum) { bestSum = sum; bestP = perm; }
                                    }
                                    for (int z = 0; z < 4; z++) rigLeg[z] = bestP[z];
                                    if (f == warm - 1) Debug.Log($"[WolfMap] {sc.Name} sole{lg} c={cc:F3} -> leg{rigLeg[lg]} feet {rig.FootWorld(0):F3} {rig.FootWorld(1):F3} {rig.FootWorld(2):F3} {rig.FootWorld(3):F3}");
                                }
                                bool planted;
                                Vector3 fv = (cc - prev[lg]) / Dt;
                                if (rig != null && rigLeg[lg] >= 0) planted = rig.IsFootPlanted(rigLeg[lg]);
                                else planted = lowY[lg] <= groundY + 0.03f; // sem rig a pata nunca levanta: está no chão e arrasta junto com o corpo
                                if (f >= warm && planted && prevLow[lg]) { fv.y = 0f; slips.Add(fv.magnitude); }
                                if (f >= warm && legs && rig != null && rigLeg[lg] >= 0)
                                {
                                    int q = rigLeg[lg]; Vector3 fh = fv; fh.y = 0f;
                                    WolfFrames.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4:F3},{5:F3},{6:F1},{7},{8:F4},{9:F4},{10:F4},{11:F4},{12:F4}",
                                        sc.Name, f, q, planted && prevLow[lg], fh.magnitude, rig.LastIkError[q], rig.LastTwist[q], rig.Planner.SkidThisFrame,
                                        rig.FootBone(q).position.x, rig.FootBone(q).position.z, rig.FootWorld(q).x, rig.FootWorld(q).z, rig.FootBone(q).position.y));
                                }
                                if (f >= warm && !planted && prevLow[lg]) steps++;
                                prev[lg] = cc; prevLow[lg] = planted;
                            }
                            if (f >= warm && (f - warm) % stripEvery == 0 && (f - warm) / stripEvery < StripFrames) Frame(root, 1.25f, variant, "lava_wolf", sc.Name, (f - warm) / stripEvery);
                        }
                        UnityEngine.Object.DestroyImmediate(baked);
                        Csv.AppendLine($"lava_wolf,{sc.Name},{variant},{(sc.LocalVel.magnitude > 0 ? sc.LocalVel.magnitude : sc.YawRate * Mathf.Deg2Rad * 0.45f):F2},{Stats(slips)},{steps},{(legs ? (wolf.Legs != null ? (wolf.Legs.IsSkeletal ? "blender rig: clips + leg IK" : "procedural legs") : "RIG FAILED") : "rigless whole-body (planted = sole on ground)")}");
                    }
                    finally { UnityEngine.Object.DestroyImmediate(wolf.gameObject); }
                }
            }
        }

        /// <summary>Mediana / média / p90 das velocidades do pé apoiado (m/s).</summary>
        private static float Median(List<float> v) { var c = new List<float>(v); c.Sort(); return c[c.Count / 2]; }

        private static string Stats(List<float> v)
        {
            if (v.Count == 0) return "-,-,-";
            v.Sort(); float sum = 0f; foreach (var x in v) sum += x;
            return $"{v[v.Count / 2]:F3},{sum / v.Count:F3},{v[Mathf.Min(v.Count - 1, (int)(v.Count * 0.9f))]:F3}";
        }

        /// <summary>
        /// Pé conta como APOIADO quando está perto do chão e NÃO está avançando na direção do movimento
        /// (pé em balanço anda ~2× a velocidade do corpo para a frente) — mesmo critério do verificar_locomocao.
        /// </summary>
        private static bool IsStanceSample(Vector3 footVel, Vector3 bodyVel, float footY, float groundY, float tol)
        {
            if (footY > groundY + tol) return false;
            float bs = new Vector2(bodyVel.x, bodyVel.z).magnitude;
            if (bs < 0.15f) return new Vector2(footVel.x, footVel.z).magnitude < 1.2f; // girando parado: balanço é rápido
            Vector3 m = new Vector3(bodyVel.x, 0f, bodyVel.z) / bs;
            return Vector3.Dot(new Vector3(footVel.x, 0f, footVel.z), m) < 0.5f * bs;
        }

        private static IEnumerable<int[]> Perms4()
        {
            for (int a = 0; a < 4; a++) for (int b = 0; b < 4; b++) for (int c = 0; c < 4; c++) for (int d = 0; d < 4; d++)
                if (a != b && a != c && a != d && b != c && b != d && c != d) yield return new[] { a, b, c, d };
        }

        private static int[] ClusterSoles(Vector3[] v, List<int> soles)
        {
            // 4 quadrantes pelo centro das solas (frente/trás em Z local, esq/dir em X local)
            Vector3 c = Vector3.zero; foreach (int i in soles) c += v[i]; c /= Mathf.Max(1, soles.Count);
            var r = new int[soles.Count];
            for (int k = 0; k < soles.Count; k++) { var p = v[soles[k]]; r[k] = (p.z >= c.z ? 0 : 2) + (p.x >= c.x ? 1 : 0); }
            return r;
        }

        private static readonly Scenario[] BipedScenarios =
        {
            new Scenario("walk", new Vector3(0, 0, 1.2f), 0f),
            new Scenario("forward", new Vector3(0, 0, 2.0f), 0f),
            new Scenario("jog", new Vector3(0, 0, 2.7f), 0f),
            new Scenario("speedx1_3", new Vector3(0, 0, 1.2f * 1.3f), 0f),
            new Scenario("diagonal", new Vector3(0.78f, 0, 0.78f), 0f),
            new Scenario("backdiag", new Vector3(-0.7f, 0, -0.7f), 0f),
            new Scenario("backstep", new Vector3(0, 0, -1.3f), 0f),
            new Scenario("strafe", new Vector3(1.2f, 0, 0), 0f),
            new Scenario("turn", Vector3.zero, 140f),
            new Scenario("uneven", Vector3.zero, 0f),
        };

        /// <summary>antes = pipeline da rodada anterior (troca seca, sem trote, sem IK de pés); depois = tudo ligado.</summary>
        private static void SetBipedFeatures(bool on)
        {
            HeroAnimationController.DirectionalBlendEnabled = on;
            HeroAnimationController.JogGaitEnabled = on;
            HumanoidFootPlanting.GloballyEnabled = on;
        }

        // ---------------- Bípede (HeroAnimationController) ----------------
        private static void CaptureBiped(string actor, string path, float height)
        {
            foreach (bool directional in new[] { false, true })
            {
                string variant = directional ? "after" : "before";
                SetBipedFeatures(directional);
                foreach (var sc in BipedScenarios)
                {
                    GameObject step = null;
                    if (sc.Name == "uneven")
                    {
                        // degrau de 10 cm sob o pé esquerdo (lado -X com o rosto em +Z)
                        step = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        step.name = "Step10cm";
                        step.transform.position = new Vector3(-0.52f, 0.05f, 0f);
                        step.transform.localScale = new Vector3(1.0f, 0.10f, 1.2f);
                        Physics.SyncTransforms(); // edit mode: o collider novo só entra nas consultas após sincronizar
                    }
                    var prefab = Resources.Load<GameObject>(path);
                    if (prefab == null) throw new Exception("sem prefab " + path);
                    var go = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                    HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, height);
                    var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
                    anim.LoadAllClipsFromResources();
                    anim.EvaluateGraphStepForBatch(0.05f);
                    try
                    {
                        var animator = go.GetComponentInChildren<Animator>();
                        Transform lf = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.LeftToes) ?? animator.GetBoneTransform(HumanBodyBones.LeftFoot) : null;
                        Transform rf = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightToes) ?? animator.GetBoneTransform(HumanBodyBones.RightFoot) : null;
                        if (lf == null || rf == null) throw new Exception("sem ossos de pé humanoides");
                        Vector3 vel = Vector3.zero, pl = lf.position, pr = rf.position;
                        var slips = new List<float>(); int steps = 0; bool prevLeftLow = true;
                        bool prevSwingL = false, prevSwingR = false; var stepErr = new List<float>();
                        float minFootY = float.MaxValue;
                        int warm = 60, stripEvery = (Frames - warm) / StripFrames;
                        for (int f = 0; f < Frames; f++)
                        {
                            Vector3 target = go.transform.rotation * sc.LocalVel;
                            vel = Vector3.MoveTowards(vel, target, 20f * Dt);
                            go.transform.position += vel * Dt;
                            go.transform.rotation = Quaternion.Euler(0f, sc.YawRate * Dt, 0f) * go.transform.rotation;
                            anim.SetDirectionalLocomotion(vel, go.transform.forward, 0f, Dt, 6f);
                            anim.EvaluateGraphStepForBatch(Dt);
                            Vector3 nl = lf.position, nr = rf.position;
                            minFootY = Mathf.Min(minFootY, Mathf.Min(nl.y, nr.y));
                            if (f >= warm)
                            {
                                Vector3 vl = (nl - pl) / Dt, vr = (nr - pr) / Dt;
                                var fp = anim.FootPlanting;
                                bool pinMode = fp != null && fp.Planner != null && fp.Planner.Active && HumanoidFootPlanting.GloballyEnabled;
                                bool sl = pinMode ? !fp.Planner.IsSwinging(0) && !prevSwingL : IsStanceSample(vl, vel, nl.y, minFootY, 0.08f);
                                bool sr = pinMode ? !fp.Planner.IsSwinging(1) && !prevSwingR : IsStanceSample(vr, vel, nr.y, minFootY, 0.08f);
                                if (sl) { vl.y = 0f; slips.Add(vl.magnitude); }
                                if (sr) { vr.y = 0f; slips.Add(vr.magnitude); }
                                for (int ft = 0; ft < 2; ft++)
                                {
                                    Vector3 v = ft == 0 ? vl : vr; v.y = 0f;
                                    float th = (ft == 0 ? nl.y : nr.y) - minFootY;
                                    bool smp = ft == 0 ? sl : sr;
                                    float lw = fp != null ? fp.StanceLockWeight(ft) : 0f;
                                    BipedFrames.Append(actor).Append(',').Append(sc.Name).Append(',').Append(variant).Append(',').Append(f).Append(',').Append(ft).Append(',')
                                        .Append(smp ? 1 : 0).Append(',').Append(F(v.magnitude)).Append(',').Append(F(th)).Append(',').Append(F(lw)).Append(',')
                                        .Append(fp != null && fp.IsFootStanceLocked(ft) ? 1 : 0).Append(',').Append(F(fp != null ? fp.DiagDrift[ft] : 0f)).Append(',')
                                        .Append(F(fp != null ? fp.DiagVAnim[ft] : 0f)).Append(',').Append(fp != null && fp.DiagLow[ft] ? 1 : 0).Append(',')
                                        .Append(fp != null && fp.DiagStepping[ft] ? 1 : 0).Append(',').Append(F(new Vector2(vel.x, vel.z).magnitude)).Append(',').Append(anim.CurrentState).Append(',').Append(fp != null ? fp.DiagPivot[ft] : 0f).Append(',').Append(F(fp != null ? fp.DiagHeelLift[ft] : 0f)).Append(',').Append(F(fp != null ? fp.DiagOffY[ft] : 0f)).Append(',').Append(F(fp != null ? fp.DiagYaw[ft] : 0f)).Append('\n');
                                }
                                prevSwingL = pinMode && fp.Planner.IsSwinging(0); prevSwingR = pinMode && fp.Planner.IsSwinging(1);
                                if (sc.Name == "uneven") { stepErr.Add(Mathf.Abs((nl.y - nr.y) - 0.10f)); }
                                bool leftLow = nl.y <= nr.y;
                                if (leftLow != prevLeftLow) steps++;
                                prevLeftLow = leftLow;
                            }
                            pl = nl; pr = nr;
                            if (f >= warm && (f - warm) % stripEvery == 0 && (f - warm) / stripEvery < StripFrames) Frame(go.transform, height, variant, actor, sc.Name, (f - warm) / stripEvery);
                        }
                        float gs = sc.LocalVel.magnitude > 0 ? sc.LocalVel.magnitude : sc.YawRate * Mathf.Deg2Rad * 0.2f;
                        string extra = sc.Name == "uneven" ? $" step10cm_foot_height_error_median={(stepErr.Count > 0 ? Median(stepErr) : -1f):F3}m pelvis={(anim.FootPlanting != null ? anim.FootPlanting.PelvisOffset : 0f):F3}" : "";
                        string blend = anim.DirectionalBlendWeight > 0.01f ? $" blend2D w={anim.DirectionalBlendWeight:F2} F/B/L/R={anim.DirectionalBlendWeightOf(0):F2}/{anim.DirectionalBlendWeightOf(1):F2}/{anim.DirectionalBlendWeightOf(2):F2}/{anim.DirectionalBlendWeightOf(3):F2}" : "";
                        string pins = anim.FootPlanting != null && anim.FootPlanting.Planner != null ? $" pinSteps={anim.FootPlanting.Planner.StepsTaken} stanceLocks={anim.FootPlanting.StanceLocks}" : "";
                        Csv.AppendLine($"{actor},{sc.Name},{variant},{gs:F2},{Stats(slips)},{steps},state={anim.CurrentState} clip={anim.CurrentClipName} pb={anim.CurrentPlaybackSpeed:F2}{blend}{pins}{extra}");
                    }
                    finally { UnityEngine.Object.DestroyImmediate(go); if (step != null) UnityEngine.Object.DestroyImmediate(step); }
                }
            }
        }

        /// <summary>Golpe de frente com empurrão de 0,55 m: antes = 0,12 s linear (pés parados); depois = curva do clip.</summary>
        private static void CaptureStagger(string actor, string path, float height)
        {
            foreach (bool after in new[] { false, true })
            {
                SetBipedFeatures(after);
                var go = UnityEngine.Object.Instantiate(Resources.Load<GameObject>(path), Vector3.zero, Quaternion.identity);
                try
                {
                    HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, height);
                    var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
                    anim.LoadAllClipsFromResources();
                    for (int i = 0; i < 30; i++) { anim.SetDirectionalLocomotion(Vector3.zero, go.transform.forward, 0f, Dt, 6f); anim.EvaluateGraphStepForBatch(Dt); }
                    var animator = go.GetComponentInChildren<Animator>();
                    var lf = animator.GetBoneTransform(HumanBodyBones.LeftToes) ?? animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                    var rf = animator.GetBoneTransform(HumanBodyBones.RightToes) ?? animator.GetBoneTransform(HumanBodyBones.RightFoot);
                    anim.TriggerTimedHitReact(go.transform.position + go.transform.forward * 2f);
                    Vector3 knock = -go.transform.forward * 0.55f; float prog0 = 0f;
                    Vector3 pl = lf.position, pr = rf.position; float minY = Mathf.Min(pl.y, pr.y);
                    var slips = new List<float>(); float moved = 0f;
                    for (int f = 0; f < 36; f++)
                    {
                        Vector3 step = knock * Mathf.Clamp01(Dt / 0.12f * 1.6f);
                        if (after && anim.TryGetStaggerProgress(out float prog))
                        {
                            float frac = prog0 >= 0.999f ? 1f : Mathf.Clamp01((prog - prog0) / (1f - prog0));
                            prog0 = prog; step = knock * frac;
                        }
                        if (step.magnitude > knock.magnitude) step = knock;
                        knock -= step; go.transform.position += step; moved += step.magnitude;
                        anim.EvaluateGraphStepForBatch(Dt);
                        Vector3 nl = lf.position, nr = rf.position;
                        // pé apoiado = o mais baixo, perto do chão
                        bool leftLow = nl.y <= nr.y;
                        Vector3 a = leftLow ? nl : nr, b = leftLow ? pl : pr;
                        if (Mathf.Min(a.y, b.y) <= minY + 0.05f)
                        {
                            Vector3 d = a - b; d.y = 0f; slips.Add(d.magnitude / Dt);
                            var fpd = anim.FootPlanting;
                            StaggerFrames.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                                "{0},{1},{2},{3:F3},{4},{5:F3},{6:F3},{7},{8},{9:F2},{10:F2},{11}", actor, after ? "after" : "before", f, d.magnitude / Dt, leftLow ? "L" : "R",
                                a.y - minY, step.magnitude, fpd != null && fpd.IsFootStanceLocked(leftLow ? 0 : 1), fpd != null && fpd.IsRecoveryStepping(leftLow ? 0 : 1),
                                fpd != null ? fpd.StanceLockWeight(0) : 0f, fpd != null ? fpd.StanceLockWeight(1) : 0f, anim.CurrentState));
                        }
                        pl = nl; pr = nr;
                        if (f % 4 == 0 && f / 4 < StripFrames) Frame(go.transform, height, after ? "after" : "before", actor, "stagger", f / 4);
                    }
                    Csv.AppendLine($"{actor},stagger,{(after ? "after" : "before")},{0.55f / 0.42f:F2},{Stats(slips)},0,knock_moved={moved:F2}m state={anim.CurrentState} clip={anim.CurrentClipName} recoverySteps={(anim.FootPlanting != null ? anim.FootPlanting.RecoverySteps : 0)}");
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }
            SetBipedFeatures(true);
        }

        private static readonly StringBuilder WolfFrames = new StringBuilder("scenario,frame,leg,planted,slip_mps,ik_err_m,twist_deg,skid,bone_x,bone_z,plan_x,plan_z,bone_y\n");
        private static string F(float v) => v.ToString("F4", System.Globalization.CultureInfo.InvariantCulture);
        private static readonly StringBuilder BipedFrames = new StringBuilder("actor,scenario,variant,frame,foot,sampled,slip_mps,toe_h,lockW,locked,drift_m,vanim_mps,low,stepping,body_mps,state,pivot,heel_lift,off_y,yaw_d\n");
        private static readonly StringBuilder StaggerFrames = new StringBuilder("actor,variant,frame,slip_mps,low_foot,low_foot_h,push_m,locked,stepping,lockW_L,lockW_R,state\n");
        private static readonly StringBuilder Calib = new StringBuilder("actor,clip,sampled_mps,table_mps,ratio,hips_m,rig_sig,applied_factor\n");
        private static readonly string[] CalibClips =
        {
            "ANDARDOHEROI1", "Pro_Melee_Axe_Pack_unarmed walk back", "Pro_Melee_Axe_Pack_standing walk left", "Pro_Melee_Axe_Pack_standing walk right",
            "Pro_Melee_Axe_Pack_standing walk back", "Sword_and_Shield_Pack_sword and shield walk", "Pro_Melee_Axe_Pack_standing run forward", "Pro_Melee_Axe_Pack_unarmed run forward",
        };

        /// <summary>Mede no próprio personagem (SampleAnimation) a velocidade do pé apoiado de cada clipe e compara com a tabela×quadril.</summary>
        private static void CalibrateBiped(string actor, string path, float height)
        {
            var go = UnityEngine.Object.Instantiate(Resources.Load<GameObject>(path), Vector3.zero, Quaternion.identity);
            try
            {
                HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, height);
                var anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
                anim.LoadAllClipsFromResources();
                var animator = go.GetComponentInChildren<Animator>();
                var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                foreach (var name in CalibClips)
                {
                    var clip = HeroAnimationController.LoadClipByResourceName(name);
                    if (clip == null) { Calib.AppendLine($"{actor},{name},missing,,,"); continue; }
                    var speeds = new List<float>();
                    foreach (var bone in new[] { HumanBodyBones.LeftToes, HumanBodyBones.RightToes })
                    {
                        var ft = animator.GetBoneTransform(bone); if (ft == null) continue;
                        int n = Mathf.Max(8, Mathf.RoundToInt(clip.length * 60f));
                        var rel = new List<Vector3>(); var ys = new List<float>();
                        for (int i = 0; i <= n; i++) { clip.SampleAnimation(go, clip.length * i / n); rel.Add(ft.position - hips.position); ys.Add(ft.position.y); }
                        float min = float.MaxValue; foreach (var y in ys) min = Mathf.Min(min, y);
                        float thr = min + 0.04f * Mathf.Max(0.3f, hips.position.y - min);
                        float dt = clip.length / n;
                        for (int i = 1; i <= n; i++)
                        {
                            if (ys[i] > thr || ys[i - 1] > thr) continue;
                            Vector3 d = rel[i] - rel[i - 1]; d.y = 0f; speeds.Add(d.magnitude / dt);
                        }
                    }
                    speeds.Sort();
                    float sampled = speeds.Count > 0 ? speeds[speeds.Count / 2] : -1f;
                    float table = ClipMotionTable.TryGet(name, out var d0) ? d0.StrideSpeedNorm * anim.CharacterHipsHeightMeters : -1f;
                    Calib.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2:F3},{3:F3},{4:F3},{5:F3},{6},{7:F3}", actor, name, sampled, table, table > 0 ? sampled / table : 0f, anim.CharacterHipsHeightMeters, anim.RigSignature, anim.StrideCalib(clip)));
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        // ---------------- Legacy Animation (arena) ----------------
        private static void CaptureLegacy(string actor, string path)
        {
            foreach (bool matched in new[] { false, true })
            {
                string variant = matched ? "after" : "before";
                foreach (var sc in new[] { new Scenario("forward", new Vector3(0, 0, 2.0f), 0f), new Scenario("backstep", new Vector3(0, 0, -1.2f), 0f) })
                {
                    var prefab = Resources.Load<GameObject>(path);
                    if (prefab == null) throw new Exception("sem prefab " + path);
                    var go = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                    HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, 1.4f);
                    var mob = go.GetComponent<MonsterAnimationController>() ?? go.AddComponent<MonsterAnimationController>();
                    mob.Initialize();
                    var legacy = go.GetComponentInChildren<Animation>();
                    try
                    {
                        Vector3 vel = Vector3.zero;
                        int stripEvery = Frames / StripFrames;
                        for (int f = 0; f < Frames; f++)
                        {
                            Vector3 target = go.transform.rotation * sc.LocalVel;
                            vel = Vector3.MoveTowards(vel, target, 20f * Dt);
                            go.transform.position += vel * Dt;
                            if (matched) mob.SetLocomotion(vel, go.transform.forward); else mob.SetMoving(vel.magnitude > 0.1f);
                            if (legacy != null)
                            {
                                foreach (AnimationState st in legacy) if (legacy.IsPlaying(st.name)) st.time += Dt * st.speed;
                                legacy.Sample();
                            }
                            if (f % stripEvery == 0 && f / stripEvery < StripFrames) Frame(go.transform, 1.4f, variant, actor, sc.Name, f / stripEvery);
                        }
                        Csv.AppendLine($"{actor},{sc.Name},{variant},{sc.LocalVel.magnitude:F2},,,,,walk speed={mob.CurrentLoopSpeed:F2} native={mob.NativeWalkSpeed:F2} (estimated)");
                    }
                    finally { UnityEngine.Object.DestroyImmediate(go); }
                }
            }
        }

        // ---------------- Caranguejo comum ----------------
        private static void CaptureCrab()
        {
            foreach (var sc in new[] { new Scenario("forward", new Vector3(0, 0, 2.5f), 0f), new Scenario("backstep", new Vector3(0, 0, -1.5f), 0f) })
            {
                var prefab = Resources.Load<GameObject>("Models/KharDun/" + KharDunCrabRules.CommonCrabAssetId);
                var visual = UnityEngine.Object.Instantiate(prefab).transform;
                HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(visual, 1.0f);
                var crab = KharDunCrabCreatureAnimator.Attach(visual);
                try
                {
                    var root = crab.transform;
                    Vector3 vel = Vector3.zero;
                    int stripEvery = Frames / StripFrames;
                    for (int f = 0; f < Frames; f++)
                    {
                        Vector3 target = root.rotation * sc.LocalVel;
                        vel = Vector3.MoveTowards(vel, target, 20f * Dt);
                        root.position += vel * Dt;
                        crab.Step(Dt);
                        if (f % stripEvery == 0 && f / stripEvery < StripFrames) Frame(root, 1.0f, "after", "common_crab", sc.Name, f / stripEvery);
                    }
                    Csv.AppendLine($"common_crab,{sc.Name},after,{sc.LocalVel.magnitude:F2},,,,,clips={crab.UsingClips} sideYaw={crab.SideYawDeg:F0}");
                }
                finally { UnityEngine.Object.DestroyImmediate(crab.gameObject); }
            }
        }
    }
}
