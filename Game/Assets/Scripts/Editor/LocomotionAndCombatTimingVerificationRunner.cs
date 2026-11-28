using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Verificação em lote (sem Play Mode) da locomoção e do tempo dos golpes do herói:
    /// - mede o foot sliding (velocidade do pé apoiado / velocidade do corpo) em várias velocidades;
    /// - mede o maior salto de pose por quadro numa sequência com interrupções (idle → corre → para → corre → golpe);
    /// - (com GPU/Xvfb) salva quadros da passada vistos de lado.
    /// Uso: Unity -batchmode -projectPath &lt;cópia&gt; -executeMethod PlanetDiscover.EditorTools.LocomotionAndCombatTimingVerificationRunner.RunBatch
    /// Saída: pasta da variável PD_VERIFY_OUT (ou &lt;projeto&gt;/VerifyOut/locomocao).
    /// </summary>
    public static class LocomotionAndCombatTimingVerificationRunner
    {
        private const float Dt = 1f / 60f;

        public static void RunBatch()
        {
            string outDir = Environment.GetEnvironmentVariable("PD_VERIFY_OUT");
            if (string.IsNullOrEmpty(outDir)) outDir = Path.Combine(Application.dataPath, "..", "VerifyOut", "locomocao");
            Directory.CreateDirectory(outDir);
            var sb = new StringBuilder();
            int fails = 0;
            string profile = Environment.GetEnvironmentVariable("PD_VERIFY_PROFILE");
            if (string.IsNullOrEmpty(profile)) profile = "hero_prince_anu";
            bool render = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            sb.AppendLine($"Perfil: {profile} | GPU: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType})");

            // Calibração: passada medida no próprio personagem (SampleAnimation) x previsão da tabela x averageSpeed*humanScale
            {
                var go = SpawnHero(profile, out var anim);
                try
                {
                    var an = go.GetComponentInChildren<Animator>();
                    sb.AppendLine($"humanScale={an.humanScale:F3} quadrilBind={anim.CharacterHipsHeightMeters:F3} escala={go.transform.lossyScale.y:F3}");
                    foreach (var name in new[] { "Sword_and_Shield_Pack_sword and shield run", "Sword_and_Shield_Pack_sword and shield walk", "Running", "ANDARDOHEROI1",
                                                 "Pro_Melee_Axe_Pack_standing run forward", "Longbow_Locomotion_Pack_standing run forward", "masculinocorreepara" })
                    {
                        var clip = HeroAnimationController.LoadClipByResourceName(name);
                        if (clip == null) { sb.AppendLine($"  {name}: não carregou"); continue; }
                        float sampled = SampleStrideOnCharacter(go, clip);
                        ClipMotionTable.TryGet(name, out var d);
                        sb.AppendLine($"  CAL {name}: amostrado={sampled:F2} m/s | tabela×quadril={d.StrideSpeedNorm * anim.CharacterHipsHeightMeters:F2} | averageSpeed×humanScale={new Vector2(clip.averageSpeed.x, clip.averageSpeed.z).magnitude * an.humanScale:F2} | len={clip.length:F2}");
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }

            // Antes (lógica antiga: velocidade 9,5 m/s, playback fixo pela fórmula antiga) x Depois (passada medida)
            var cases = new List<(string name, float speed, bool sprint, bool matched)>
            {
                ("ANTES corrida 9,5 m/s (formula antiga)", 9.5f, false, false),
                ("ANTES sprint 13,1 m/s (formula antiga)", 13.11f, true, false),
                ("DEPOIS andar 1,5 m/s", 1.5f, false, true),
                ("DEPOIS trote 3,0 m/s", 3.0f, false, true),
                ("DEPOIS corrida 7,0 m/s", 7.0f, false, true),
                ("DEPOIS sprint 9,66 m/s", 9.66f, true, true),
                ("DEPOIS inimigo 4,8 m/s", 4.8f, false, true),
            };
            foreach (var c in cases)
            {
                var go = SpawnHero(profile, out var anim);
                try
                {
                    var r = MeasureSliding(go, anim, c.speed, c.sprint, c.matched, 3.0f, render && (Mathf.Abs(c.speed - 7f) < 0.01f || Mathf.Abs(c.speed - 9.66f) < 0.01f || Mathf.Abs(c.speed - 9.5f) < 0.01f) ? Path.Combine(outDir, (c.matched ? "depois_" : "antes_") + c.speed.ToString("F2", System.Globalization.CultureInfo.InvariantCulture).Replace('.', '_') + "ms") : null);
                    var an = go.GetComponentInChildren<Animator>();
                    var hips = an.GetBoneTransform(HumanBodyBones.Hips);
                    sb.AppendLine($"  diag: deriva do transform no Evaluate={LastEvaluateDrift:F2} m/s, quadril local z={go.transform.InverseTransformPoint(hips.position).z * go.transform.lossyScale.z:F2}, applyRootMotion={an.applyRootMotion}, quadril-x-faixa={r.hipsRange:F2} m");
                    sb.AppendLine($"{c.name}: estado={anim.CurrentState} clip={anim.ActiveClipResourceName} playback={anim.CurrentPlaybackSpeed:F2}x " +
                                  $"quadril={anim.CharacterHipsHeightMeters:F2} m | pé apoiado: mediana {r.median:F2} m/s ({100f * r.median / c.speed:F0}%), média {r.mean:F2} m/s ({100f * r.mean / c.speed:F0}% da velocidade)");
                    sb.Append(Trace); Trace.Clear();
                    // piso da métrica ≈ 20% (varredura: nenhum playback deixa a corrida da classe abaixo disso)
                    if (c.matched && r.median / c.speed > 0.30f) { fails++; sb.AppendLine("  FALHA: escorregamento (mediana) acima de 30%"); }
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }

            // Varredura: playback forçado na corrida a 7 m/s → onde o escorregamento é mínimo (piso da métrica)
            if (Environment.GetEnvironmentVariable("PD_VERIFY_SWEEP") == "1")
            {
                foreach (float pb in new[] { 1.3f, 1.45f, 1.62f, 1.8f, 2.0f, 2.2f })
                {
                    var go = SpawnHero(profile, out var anim);
                    try
                    {
                        ForcedPlayback = pb;
                        var r = MeasureSliding(go, anim, 7f, false, true, 3f, null);
                        sb.AppendLine($"  VARREDURA 7 m/s playback {pb:F2}x: mediana {100f * r.median / 7f:F0}% média {100f * r.mean / 7f:F0}% (aplicado {anim.ActivePlayableSpeed:F2})");
                    }
                    finally { ForcedPlayback = -1f; UnityEngine.Object.DestroyImmediate(go); }
                }
            }

            // Sequência com interrupções: maior salto de pose por quadro (pop) nos ossos principais
            {
                var go = SpawnHero(profile, out var anim);
                try
                {
                    float maxJump = MeasureSequencePops(go, anim, out string worst);
                    sb.AppendLine($"Sequência idle→corre→para→corre→golpe→corre: maior salto de osso num quadro = {maxJump * 100f:F1} cm ({worst})");
                    foreach (var kv in PhaseMax) sb.AppendLine($"    fase '{kv.Key}': {kv.Value * 100f:F1} cm");
                    if (maxJump > 0.06f) { fails++; sb.AppendLine("  FALHA: salto do tronco/cabeça acima de 6 cm num quadro (pop)"); }
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }

            // Tabela de tempos de golpe usada pelos eventos (Windup / Impacto / Recuperação)
            sb.AppendLine($"ClipMotionTable: {ClipMotionTable.Count} clips medidos.");
            sb.AppendLine(fails == 0 ? "RESULTADO: OK" : $"RESULTADO: {fails} FALHA(S)");
            File.WriteAllText(Path.Combine(outDir, "relatorio_locomocao.txt"), sb.ToString());
            Debug.Log("[LocomotionVerify]\n" + sb);
            if (Application.isBatchMode) EditorApplication.Exit(fails == 0 ? 0 : 3);
        }

        private static GameObject SpawnHero(string profile, out HeroAnimationController anim)
        {
            var p = CharacterActionProfileCatalog.GetProfile(profile);
            string path = p != null && !string.IsNullOrEmpty(p.ModelResourcePath) ? p.ModelResourcePath : "Models/Characters/Hero_Male_Base";
            var prefab = Resources.Load<GameObject>(path) ?? Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");
            var go = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, HeroRuntimeSpawnAndLocomotion.DefaultMaleHeightMeters);
            anim = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
            anim.LoadAllClipsFromResources();
            anim.ApplyProfile(profile, false);
            anim.EvaluateGraphStepForBatch(0.05f);
            return go;
        }

        public static float LastEvaluateDrift;
        public static float ForcedPlayback = -1f;
        public static Dictionary<string, float> PhaseMax = new Dictionary<string, float>();
        public static StringBuilder Trace = new StringBuilder();
        private static void Step(GameObject go, HeroAnimationController anim, float speed, bool sprint, bool matched)
        {
            go.transform.position += go.transform.forward * (speed * Dt);
            Vector3 before = go.transform.position;
            if (matched) anim.SetExplorationLocomotion(Mathf.Clamp01(speed / 7f), sprint, 0f, Dt, speed);
            else anim.SetExplorationLocomotion(Mathf.Clamp01(speed / 9.5f), sprint, 0f, Dt);
            if (ForcedPlayback > 0f) anim.DebugForceActivePlaybackSpeed(ForcedPlayback);
            anim.EvaluateGraphStepForBatch(Dt);
            LastEvaluateDrift = (go.transform.position - before).magnitude / Dt;
        }

        private static (float median, float mean, float hipsRange) MeasureSliding(GameObject go, HeroAnimationController anim, float speed, bool sprint, bool matched, float seconds, string framesDir)
        {
            var animator = go.GetComponentInChildren<Animator>();
            var lt = animator.GetBoneTransform(HumanBodyBones.LeftToes) ?? animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rt = animator.GetBoneTransform(HumanBodyBones.RightToes) ?? animator.GetBoneTransform(HumanBodyBones.RightFoot);
            // aquece 1 s (troca de marcha e crossfade terminam)
            for (int i = 0; i < 60; i++)
            {
                Step(go, anim, speed, sprint, matched);
                if (i % 6 == 0) Trace.AppendLine($"    t{i}: {anim.CurrentState} {anim.ActiveClipResourceName} slot={anim.ActiveSlotIndex} time={anim.ActivePlayableTime:F3} spd={anim.ActivePlayableSpeed:F2} toeL-quadril={go.transform.InverseTransformVector(lt.position - animator.GetBoneTransform(HumanBodyBones.Hips).position)}");
            }
            int n = Mathf.RoundToInt(seconds / Dt);
            var ly = new List<float>(); var ry = new List<float>();
            var hipsT = animator.GetBoneTransform(HumanBodyBones.Hips);
            float hzMin = float.MaxValue, hzMax = float.MinValue;
            var lp = new List<Vector3>(); var rp = new List<Vector3>();
            Camera cam = null; RenderTexture rtx = null;
            if (framesDir != null)
            {
                Directory.CreateDirectory(framesDir);
                cam = new GameObject("VerifyCam").AddComponent<Camera>();
                cam.fieldOfView = 30f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.16f, 0.17f, 0.2f);
                rtx = new RenderTexture(640, 640, 24);
                cam.targetTexture = rtx;
                var l = new GameObject("VerifyLight").AddComponent<Light>(); l.type = LightType.Directional; l.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
            }
            for (int i = 0; i < n; i++)
            {
                Step(go, anim, speed, sprint, matched);
                ly.Add(lt.position.y); ry.Add(rt.position.y); lp.Add(lt.position); rp.Add(rt.position);
                float hz = Vector3.Dot(hipsT.position - go.transform.position, go.transform.forward);
                hzMin = Mathf.Min(hzMin, hz); hzMax = Mathf.Max(hzMax, hz);
                if (cam != null && i % 4 == 0 && i < 4 * 12)
                {
                    Vector3 c = go.transform.position + Vector3.up * 0.95f;
                    cam.transform.position = c + go.transform.right * 4.2f;
                    cam.transform.LookAt(c);
                    cam.Render();
                    RenderTexture.active = rtx;
                    var tex = new Texture2D(640, 640, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 640, 640), 0, 0); tex.Apply();
                    File.WriteAllBytes(Path.Combine(framesDir, $"q{i / 4:00}.png"), tex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(tex);
                    RenderTexture.active = null;
                }
            }
            if (cam != null) { UnityEngine.Object.DestroyImmediate(cam.gameObject); var lg = GameObject.Find("VerifyLight"); if (lg) UnityEngine.Object.DestroyImmediate(lg); rtx.Release(); }
            if (framesDir != null)
            {
                var csv = new StringBuilder("i,lx,ly,lz,rx,ry,rz\n");
                for (int i = 0; i < lp.Count; i++) csv.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1:F4},{2:F4},{3:F4},{4:F4},{5:F4},{6:F4}", i, lp[i].x, lp[i].y, lp[i].z, rp[i].x, rp[i].y, rp[i].z));
                File.WriteAllText(Path.Combine(framesDir, "pes.csv"), csv.ToString());
            }
            var planted = new List<float>();
            _bodySpeed = speed;
            Collect(ly, lp, planted); Collect(ry, rp, planted);
            if (planted.Count == 0) return (speed, speed, hzMax - hzMin);
            planted.Sort();
            float sum = 0f; foreach (var v in planted) sum += v;
            return (planted[planted.Count / 2], sum / planted.Count, hzMax - hzMin);
        }

        /// <summary>
        /// Mede no próprio herói (retarget Humanoid real da Unity) a passada e a fase do pé de todos os clips da
        /// ClipMotionTable e grava JSON (nome → passada/altura do quadril, contato do pé esquerdo) para regenerar a tabela.
        /// </summary>
        public static void MeasureAllClipsBatch()
        {
            string outDir = Environment.GetEnvironmentVariable("PD_VERIFY_OUT");
            if (string.IsNullOrEmpty(outDir)) outDir = Path.Combine(Application.dataPath, "..", "VerifyOut", "locomocao");
            Directory.CreateDirectory(outDir);
            var go = SpawnHero("hero_prince_anu", out var anim);
            var sb = new StringBuilder("{\n");
            try
            {
                float hipsH = anim.CharacterHipsHeightMeters;
                var names = new List<string>(ClipMotionTable.AllNames);
                for (int k = 0; k < names.Count; k++)
                {
                    var clip = HeroAnimationController.LoadClipByResourceName(names[k]);
                    if (clip == null) continue;
                    float stride = SampleStrideOnCharacter(go, clip, out float leftContact);
                    sb.Append($"  \"{names[k].Replace("\"", "\\\"")}\": {{\"stride_norm\": {(stride > 0 ? stride / hipsH : 0f).ToString("F3", System.Globalization.CultureInfo.InvariantCulture)}, \"left_contact_t\": {leftContact.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)}, \"len\": {clip.length.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)}}}{(k < names.Count - 1 ? "," : "")}\n");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
            sb.Append("}\n");
            File.WriteAllText(Path.Combine(outDir, "passada_unity.json"), sb.ToString());
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static float SampleStrideOnCharacter(GameObject go, AnimationClip clip) => SampleStrideOnCharacter(go, clip, out _);

        private static float SampleStrideOnCharacter(GameObject go, AnimationClip clip, out float leftContactT)
        {
            leftContactT = -1f;
            var animator = go.GetComponentInChildren<Animator>();
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var speeds = new List<float>();
            foreach (var bone in new[] { HumanBodyBones.LeftToes, HumanBodyBones.RightToes })
            {
                var ft = animator.GetBoneTransform(bone);
                if (ft == null) continue;
                int n = Mathf.Max(8, Mathf.RoundToInt(clip.length * 60f));
                var rel = new List<Vector3>(); var ys = new List<float>();
                for (int i = 0; i <= n; i++)
                {
                    clip.SampleAnimation(go, clip.length * i / n);
                    rel.Add(ft.position - hips.position); ys.Add(ft.position.y);
                }
                float min = float.MaxValue; foreach (var y in ys) min = Mathf.Min(min, y);
                float thr = min + 0.04f * Mathf.Max(0.3f, hips.position.y - min);
                float dt = clip.length / n;
                if (bone == HumanBodyBones.LeftToes)
                {
                    // fase = meio do apoio: pé esquerdo passa por baixo do quadril indo para trás, estando baixo
                    float maxY = float.MinValue; foreach (var y in ys) maxY = Mathf.Max(maxY, y);
                    float low = min + 0.5f * (maxY - min);
                    Vector3 fwd = go.transform.forward;
                    float fMin = float.MaxValue, fMax = float.MinValue;
                    foreach (var r in rel) { float f = Vector3.Dot(r, fwd); fMin = Mathf.Min(fMin, f); fMax = Mathf.Max(fMax, f); }
                    float mid = 0.5f * (fMin + fMax);
                    for (int i = 1; i <= n + 1; i++)
                    {
                        int a = i - 1, b = i <= n ? i : 1; // i = n+1: emenda do loop (último → segundo quadro)
                        if (Vector3.Dot(rel[a], fwd) >= mid && Vector3.Dot(rel[b], fwd) < mid && ys[b] < low) { leftContactT = (float)b / n; break; }
                    }
                }
                for (int i = 1; i <= n; i++)
                {
                    if (ys[i] > thr || ys[i - 1] > thr) continue;
                    Vector3 d = rel[i] - rel[i - 1]; d.y = 0f;
                    speeds.Add(d.magnitude / dt);
                }
            }
            if (speeds.Count == 0) return -1f;
            speeds.Sort();
            return speeds[speeds.Count / 2];
        }

        /// <summary>
        /// Pé apoiado = pé baixo (até 8 cm acima do mínimo) E indo para trás em relação ao corpo (fase de apoio).
        /// O escorregamento é a velocidade horizontal do pé no mundo nesses quadros (ideal = 0).
        /// </summary>
        private static float _bodySpeed;
        private static void Collect(List<float> ys, List<Vector3> ps, List<float> outSpeeds)
        {
            float min = float.MaxValue; foreach (var y in ys) min = Mathf.Min(min, y);
            float thr = min + 0.08f;
            for (int i = 1; i < ys.Count; i++)
            {
                if (ys[i] > thr || ys[i - 1] > thr) continue;
                Vector3 d = ps[i] - ps[i - 1]; d.y = 0f;
                Vector3 v = d / Dt;
                if (v.z - _bodySpeed >= 0f) continue; // pé em balanço (à frente do corpo) não conta
                outSpeeds.Add(v.magnitude);
            }
        }

        private static float MeasureSequencePops(GameObject go, HeroAnimationController anim, out string worst)
        {
            var animator = go.GetComponentInChildren<Animator>();
            // mãos e pés ficam fora: num golpe ou passada de corrida eles andam 15–30 cm por quadro de propósito (não é pop)
            var bones = new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head };
            var prev = new Vector3[bones.Length];
            float max = 0f; string worstLocal = "";
            void Sample(string phase, bool first)
            {
                for (int b = 0; b < bones.Length; b++)
                {
                    var t = animator.GetBoneTransform(bones[b]); if (t == null) continue;
                    Vector3 local = go.transform.InverseTransformPoint(t.position) * go.transform.lossyScale.y;
                    if (!first)
                    {
                        float j = (local - prev[b]).magnitude;
                        if (j > max) { max = j; worstLocal = $"{bones[b]} em '{phase}'"; }
                        if (!PhaseMax.TryGetValue(phase, out float pm) || j > pm) PhaseMax[phase] = j;
                    }
                    prev[b] = local;
                }
            }
            Sample("início", true);
            void Run(string phase, float seconds, float speed, Action atStart = null)
            {
                atStart?.Invoke();
                for (int i = 0; i < Mathf.RoundToInt(seconds / Dt); i++)
                {
                    if (speed > 0f) Step(go, anim, speed, false, true);
                    else { anim.SetExplorationLocomotion(0f, false, 0f, Dt, 0f); anim.EvaluateGraphStepForBatch(Dt); }
                    Sample(phase, false);
                }
            }
            Run("idle", 0.5f, 0f);
            Run("arranque", 0.6f, 7f);
            Run("parada curta", 0.12f, 0f);
            Run("retoma no meio da parada", 0.5f, 7f);
            Run("andar", 0.6f, 1.5f);
            Run("correr", 0.6f, 7f);
            Run("golpe", 0.6f, 0f, () => anim.TriggerWeaponComboAttack(go.transform.position + go.transform.forward * 2f));
            Run("golpe 2 (interrompe o 1)", 0.3f, 0f, () => anim.TriggerWeaponComboAttack(go.transform.position + go.transform.forward * 2f));
            Run("volta a correr", 0.8f, 7f);
            worst = worstLocal;
            return max;
        }
    }
}
