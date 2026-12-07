using System;
using System.IO;
using System.Text;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Capturas do Colosso de Pedra da Crosta (t535u): corpo (sem malha esticada) em T-pose/idle/andar/golpe com os clipes reais
    /// do jogo + brilho (emissivo + luz do peito + Bloom do jogo). Compara com o FBX antigo (cópia só no overlay: Models/KharDunBefore).
    /// Unity -batchmode -executeMethod PlanetDiscover.EditorTools.CrustColossusCapture.Run   (CRUST_CAP_DIR = destino)
    /// </summary>
    public static class CrustColossusCapture
    {
        private const int W = 1280, H = 720;
        /// <summary>Espécie capturada (env CRUST_CAP_SPECIES; padrão: Colosso). O Monstro da Caverna usa a mesma ferramenta.</summary>
        private static readonly string Species = string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CRUST_CAP_SPECIES"))
            ? "monster_colosso_pedra_general" : Environment.GetEnvironmentVariable("CRUST_CAP_SPECIES");
        private static readonly StringBuilder Log = new StringBuilder();
        private static PlayableGraph _graph;
        private static AnimationClipPlayable _play;

        [MenuItem("Planet Discover/Capturas/Colosso da Crosta")]
        public static void Run()
        {
            string dest = Environment.GetEnvironmentVariable("CRUST_CAP_DIR");
            if (string.IsNullOrEmpty(dest)) dest = "/var/tmp/crust_colossus_caps/out";
            Directory.CreateDirectory(dest);
            try
            {
                var cam = BuildStage();
                foreach (string variant in new[] { "after", "before" })
                {
                    string path = variant == "after" ? "Models/KharDun/" + Species : "Models/KharDunBefore/crust_before";
                    var prefab = Resources.Load<GameObject>(path);
                    if (prefab == null) { Log.AppendLine("[FALTA] " + path); continue; }
                    CaptureVariant(variant, prefab, variant == "after", cam, dest);
                }
            }
            catch (Exception ex) { Log.AppendLine("[FALHA] " + ex); Debug.LogException(ex); }
            try
            {
                // referência do retarget: um herói Mixamo no mesmo clipe
                var hp = Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");
                if (hp != null)
                {
                    var hg = UnityEngine.Object.Instantiate(hp); var ha = hg.GetComponentInChildren<Animator>(true);
                    Log.AppendLine("== referência: Hero_Male_Base");
                    LogArms(ha, "bind");
                    var idleClip = HeroAnimationController.LoadClipByResourceName("MONSTROPARADO2");
                    Pose(ha, idleClip, 0.9f, null, 0f);
                    UnityEngine.Object.DestroyImmediate(hg);
                }
            }
            catch (Exception ex) { Log.AppendLine("[FALHA ref] " + ex.Message); }
            finally
            {
                if (_play.IsValid()) _play.Destroy();
                if (_graph.IsValid()) _graph.Destroy();
            }
            File.WriteAllText(Path.Combine(dest, "resumo.txt"), Log.ToString());
            Debug.Log("[CrustColossusCapture]\n" + Log);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        /// <summary>Instante do brilho: tempos do Colosso (0,05 = pico do batimento, 0,62 = repouso); na respiração da Caverna: pico = meio do ciclo, repouso = 0.</summary>
        private static float GT(float colossusTime)
        {
            var pr = MonsterEmberGlow.ProfileFor(Species);
            if (pr == null || !pr.Breath) return colossusTime;
            if (colossusTime <= 0.06f) return 0.5f * pr.PeriodSeconds;
            if (colossusTime >= 0.6f && colossusTime < 0.7f) return 0f;
            return 0.4f * pr.PeriodSeconds;
        }

        private static Vector3 HeartLocal() { var pr = MonsterEmberGlow.ProfileFor(Species); return pr != null ? pr.LightMeshLocal : MonsterEmberGlow.HeartMeshLocal; }

        private static Camera BuildStage()
        {
            // Cenário: caverna escura (chave C_CidadeKoor do jogo) — o brilho precisa se sustentar sem sol.
            var sun = new GameObject("CapSun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(0.78f, 0.82f, 1f); sun.intensity = 0.55f;
            sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(52f, 35f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.20f, 0.22f, 0.32f);
            RenderSettings.ambientEquatorColor = new Color(0.12f, 0.11f, 0.13f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.045f, 0.05f);
            RenderSettings.fog = false;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "CapFloor"; floor.transform.localScale = new Vector3(6f, 1f, 6f);
            var fm = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var alb = Resources.Load<Texture2D>("Textures/KharDun/khardun_stone_floor_albedo");
            var nrm = Resources.Load<Texture2D>("Textures/KharDun/khardun_stone_floor_normal");
            if (alb != null) { fm.SetTexture("_BaseMap", alb); fm.SetTextureScale("_BaseMap", new Vector2(8, 8)); }
            if (nrm != null) { fm.SetTexture("_BumpMap", nrm); fm.EnableKeyword("_NORMALMAP"); fm.SetTextureScale("_BumpMap", new Vector2(8, 8)); }
            fm.SetColor("_BaseColor", new Color(0.55f, 0.55f, 0.6f)); fm.SetFloat("_Smoothness", 0.25f);
            floor.GetComponent<Renderer>().sharedMaterial = fm;

            // Bloom/ACES iguais aos da chave C_CidadeKoor (limiar 1,08; intensidade 0,34 × escala 0,55 das Configurações).
            var volGo = new GameObject("CapVolume");
            var vol = volGo.AddComponent<Volume>(); vol.isGlobal = true;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = prof.Add<Bloom>(true);
            bloom.threshold.Override(1.08f); bloom.intensity.Override(0.34f * 0.55f); bloom.scatter.Override(0.56f);
            bloom.tint.Override(new Color(1f, 0.94f, 0.88f)); bloom.highQualityFiltering.Override(true);
            var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
            vol.sharedProfile = prof;

            var camGo = new GameObject("CapCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.05f, 0.08f);
            cam.fieldOfView = 36f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 60f; cam.allowHDR = true; cam.allowMSAA = true;
            var ad = camGo.AddComponent<UniversalAdditionalCameraData>();
            ad.renderPostProcessing = true; ad.antialiasing = AntialiasingMode.None;
            return cam;
        }

        private static void CaptureVariant(string variant, GameObject prefab, bool withGlow, Camera cam, string dest)
        {
            var go = UnityEngine.Object.Instantiate(prefab);
            go.name = Species;
            HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
            KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(go, "Models/KharDun/" + Species);
            if (variant == "before")
            {
                // FBX antigo + MESMO material do jogo, mas sem emissivo (como estava no build do Mayke).
                var m = new Material(Resources.Load<Material>("Materials/KharDun/Prop_" + Species));
                m.SetColor("_EmissionColor", Color.black); m.DisableKeyword("_EMISSION");
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = m;
            }
            var anim = go.GetComponentInChildren<Animator>(true);
            if (anim != null) { anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
            go.transform.rotation = Quaternion.identity; // frente = +Z
            if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(go.transform, out Bounds b0) && b0.size.y > 0.01f)
                go.transform.localScale *= 2.05f / b0.size.y;
            Place(go);

            Log.AppendLine($"== {variant}: animator={(anim != null)} human={(anim != null && anim.isHuman)} avatarValid={(anim != null && anim.avatar != null && anim.avatar.isValid)}");
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null && smr.sharedMesh != null)
            {
                var mesh = smr.sharedMesh;
                Log.AppendLine($"mesh verts={mesh.vertexCount} bones={smr.bones.Length} bounds={mesh.bounds.size.ToString("F3")} center={mesh.bounds.center.ToString("F3")}");
                {
                    var vs = mesh.vertices; var bw = mesh.boneWeights; var sbn = new StringBuilder();
                    foreach (float tx in new[] { 0.3f, 0.6f, 0.9f, 1.2f, 1.5f })
                    {
                        int bi = -1; float bd = 1e9f;
                        for (int i = 0; i < vs.Length; i++) { float d = Mathf.Abs(vs[i].x - tx) + Mathf.Abs(vs[i].z - 1.45f); if (d < bd) { bd = d; bi = i; } }
                        if (bi < 0 || bw.Length != vs.Length) continue;
                        var w = bw[bi]; var bn = smr.bones;
                        sbn.AppendLine($"    v(x={vs[bi].x:F2},z={vs[bi].z:F2}): {bn[w.boneIndex0].name}={w.weight0:F2} {bn[w.boneIndex1].name}={w.weight1:F2} {bn[w.boneIndex2].name}={w.weight2:F2} {bn[w.boneIndex3].name}={w.weight3:F2}");
                    }
                    Log.Append(sbn.ToString());
                    Log.AppendLine($"    bones[]: LeftArm idx={System.Array.FindIndex(smr.bones, b => b != null && b.name == "mixamorig:LeftArm")} rootBone={(smr.rootBone != null ? smr.rootBone.name : "null")} quality={smr.quality}");
                }
                if (withGlow)
                {
                    var verts = mesh.vertices; float best = 1e9f; Vector3 bp = Vector3.zero;
                    for (int i = 0; i < verts.Length; i++) { float d = (verts[i] - HeartLocal()).magnitude; if (d < best) { best = d; bp = verts[i]; } }
                    Log.AppendLine($"coração (malha) {HeartLocal().ToString("F3")} -> vértice mais próximo {bp.ToString("F3")} dist={best:F4}");
                }
            }

            MonsterEmberGlow glow = withGlow ? MonsterEmberGlow.AttachIfSupported(go.transform, Species) : null;
            if (withGlow)
            {
                Log.AppendLine("glow=" + (glow != null) + " luz=" + (glow != null && glow.HeartLight != null)
                    + (glow != null && glow.HeartLight != null ? " pos=" + glow.HeartLight.transform.position.ToString("F3") + " range=" + glow.HeartLight.range.ToString("F2") : ""));
            }

            var ctrl = go.GetComponent<HeroAnimationController>() ?? go.AddComponent<HeroAnimationController>();
            ctrl.LoadAllClipsFromResources();
            var idle = HeroAnimationController.LoadClipByResourceName("MONSTROPARADO2");
            var walk = HeroAnimationController.LoadClipByResourceName("Mutant Walking");
            var atk = HeroAnimationController.LoadClipByResourceName("Standing Melee Attack Downward");
            var atk2 = HeroAnimationController.LoadClipByResourceName("Pro_Melee_Axe_Pack_standing melee attack 360 high");
            var guard = HeroAnimationController.LoadClipByResourceName("Pro_Melee_Axe_Pack_standing block idle");
            Log.AppendLine($"clips idle={(idle != null ? idle.length.ToString("F2") : "-")} walk={(walk != null ? walk.length.ToString("F2") : "-")} atk={(atk != null ? atk.length.ToString("F2") : "-")} atk2={(atk2 != null ? atk2.length.ToString("F2") : "-")} guard={(guard != null ? guard.length.ToString("F2") : "-")}");

            // T-pose = bind pose (nenhum clipe amostrado ainda)
            LogArms(anim, "bind"); Shot(cam, go, glow, dest, $"{variant}_00_tpose.png", 1.0f, 1.0f, 0.0f, 0.0f, false);
            Pose(anim, idle, 0.9f, glow, GT(0.9f));   Shot(cam, go, glow, dest, $"{variant}_01_idle.png", 0.95f, 1.6f, 0.0f, 0.0f, false);
            Pose(anim, idle, 0.9f, glow, GT(0.9f));   Shot(cam, go, glow, dest, $"{variant}_01_idle_front.png", 0.95f, 1.5f, 0.0f, 0.0f, true);
            Pose(anim, walk, walk != null ? walk.length * 0.3f : 0f, glow, GT(0.2f)); Shot(cam, go, glow, dest, $"{variant}_02_walk.png", 0.95f, 1.6f, 0.0f, 0.0f, false);
            Pose(anim, walk, walk != null ? walk.length * 0.8f : 0f, glow, GT(0.2f)); Shot(cam, go, glow, dest, $"{variant}_02_walk_b.png", 0.95f, 1.6f, 0.0f, 0.0f, false);
            Pose(anim, atk, atk != null ? atk.length * 0.40f : 0f, glow, GT(0.07f)); Shot(cam, go, glow, dest, $"{variant}_03_attack.png", 0.95f, 1.7f, 0.0f, 0.0f, false);
            Pose(anim, atk2, atk2 != null ? atk2.length * 0.45f : 0f, glow, GT(0.07f)); Shot(cam, go, glow, dest, $"{variant}_03_attack2.png", 0.95f, 1.8f, 0.0f, 0.0f, false);
            Pose(anim, guard, guard != null ? guard.length * 0.5f : 0f, glow, GT(0.07f)); Shot(cam, go, glow, dest, $"{variant}_04_guard.png", 0.95f, 1.6f, 0.0f, 0.0f, true);
            // closes do peito (coração) — no pico do batimento e em repouso
            Pose(anim, idle, 0.9f, glow, GT(0.05f)); Shot(cam, go, glow, dest, $"{variant}_05_heart_peak.png", 0.62f, 0.9f, 0.0f, 0.0f, true, chest: true);
            Pose(anim, idle, 0.9f, glow, GT(0.62f)); Shot(cam, go, glow, dest, $"{variant}_05_heart_rest.png", 0.62f, 0.9f, 0.0f, 0.0f, true, chest: true);
            if (withGlow && glow != null)
            {
                // sem a point light (só emissivo+bloom) p/ medir o quanto a luz acrescenta
                glow.HeartLight.enabled = false;
                Pose(anim, idle, 0.9f, null, 0f); glow.EvaluateAt(GT(0.05f)); glow.HeartLight.enabled = false;
                Shot(cam, go, null, dest, $"{variant}_06_sem_luz_de_peito.png", 0.95f, 1.6f, 0.0f, 0.0f, true);
            }
            UnityEngine.Object.DestroyImmediate(go);
        }

        private static void Place(GameObject go)
        {
            go.transform.position = Vector3.zero;
            float off = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(go.transform);
            go.transform.position = new Vector3(0f, off, 0f);
        }

        private static void Pose(Animator animator, AnimationClip clip, float t, MonsterEmberGlow glow, float glowTime)
        {
            if (animator == null || clip == null) return;
            if (!_graph.IsValid())
            {
                _graph = PlayableGraph.Create("CrustCap");
                _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            }
            if (_play.IsValid()) _play.Destroy();
            // recria a saída a cada pose (troca de ator entre variantes)
            for (int i = _graph.GetOutputCount() - 1; i >= 0; i--) _graph.DestroyOutput(_graph.GetOutput(i));
            var o = AnimationPlayableOutput.Create(_graph, "out", animator);
            _play = AnimationClipPlayable.Create(_graph, clip);
            _play.SetApplyFootIK(true);
            o.SetSourcePlayable(_play);
            _play.SetTime(Mathf.Clamp(t, 0f, clip.length)); _play.SetTime(Mathf.Clamp(t, 0f, clip.length));
            _graph.Evaluate(0f);
            if (glow != null) glow.EvaluateAt(glowTime);
            LogArms(animator, clip.name + "@" + t.ToString("F2"));
        }

        /// <summary>Diagnóstico do retarget: ângulo do braço esquerdo (abaixo da horizontal) e músculo Arm Down-Up na pose avaliada.</summary>
        private static void LogArms(Animator a, string label)
        {
            try
            {
                var ua = a.GetBoneTransform(HumanBodyBones.LeftUpperArm); var la = a.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                var ha = a.GetBoneTransform(HumanBodyBones.LeftHand);
                if (ua == null || la == null) { Log.AppendLine("  arm[" + label + "] sem osso mapeado"); return; }
                Vector3 v = la.position - ua.position;
                float deg = Mathf.Atan2(-v.y, new Vector2(v.x, v.z).magnitude) * Mathf.Rad2Deg;
                Vector3 w = ha != null ? ha.position - la.position : Vector3.zero;
                float deg2 = Mathf.Atan2(-w.y, new Vector2(w.x, w.z).magnitude) * Mathf.Rad2Deg;
                var h = new HumanPoseHandler(a.avatar, a.transform); var hp = new HumanPose(); h.GetHumanPose(ref hp);
                int mi = System.Array.IndexOf(HumanTrait.MuscleName, "Left Arm Down-Up");
                Log.AppendLine($"  arm[{label}] {ua.name}->{la.name} abaixo-da-horizontal={deg:F0}° antebraço={deg2:F0}° musculo(Arm Down-Up)={(mi >= 0 ? hp.muscles[mi].ToString("F2") : "?")}");
                h.Dispose();
                var sk = a.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (sk != null)
                {
                    var baked = new Mesh(); sk.BakeMesh(baked, true);
                    Log.AppendLine($"    malha assada (mundo, useScale): tamanho={baked.bounds.size.ToString("F2")} (esperado: braços caídos => X menor que o T-pose)");
                    {
                        var bv = baked.vertices; var mv = sk.sharedMesh.vertices; int mi2 = 0; float mx = -1e9f;
                        for (int i = 0; i < mv.Length; i++) if (mv[i].x > mx) { mx = mv[i].x; mi2 = i; }
                        Vector3 wp = sk.transform.TransformPoint(bv[mi2]);
                        var rh = a.GetBoneTransform(HumanBodyBones.RightHand); var lh = a.GetBoneTransform(HumanBodyBones.LeftHand);
                        Log.AppendLine($"    vértice-da-ponta-da-mão (idx {mi2}, x_malha={mx:F2}) em mundo={wp.ToString("F2")} | mãos(osso) L={(lh != null ? lh.position.ToString("F2") : "-")} R={(rh != null ? rh.position.ToString("F2") : "-")} | Hips={a.GetBoneTransform(HumanBodyBones.Hips).position.ToString("F2")}");
                    }
                    {
                        var bv = baked.vertices; var bwt = sk.sharedMesh.boneWeights; var names = sk.bones;
                        float minx = 1e9f, maxx = -1e9f; var hist = new System.Collections.Generic.Dictionary<string, int>(); int far = 0;
                        for (int i = 0; i < bv.Length; i++)
                        {
                            float x = sk.transform.TransformPoint(bv[i]).x; minx = Mathf.Min(minx, x); maxx = Mathf.Max(maxx, x);
                            if (Mathf.Abs(x) > 1.0f)
                            {
                                far++; string n = names[bwt[i].boneIndex0].name; hist[n] = hist.TryGetValue(n, out int c) ? c + 1 : 1;
                            }
                        }
                        var hs = new StringBuilder(); foreach (var kv in hist) hs.Append(kv.Key + "=" + kv.Value + " ");
                        Log.AppendLine($"    x mundo dos vértices assados: [{minx:F2}, {maxx:F2}] longe(|x|>1)={far} por osso dominante: {hs}");
                    }
                    UnityEngine.Object.DestroyImmediate(baked);
                    if (label == "bind")
                    {
                        var bs = sk.bones; var bp = sk.sharedMesh.bindposes; var sb = new StringBuilder();
                        for (int i = 0; i < bs.Length; i++)
                        {
                            if (bs[i] == null) { sb.Append(i + ":null "); continue; }
                            Matrix4x4 m = sk.transform.worldToLocalMatrix * bs[i].localToWorldMatrix * bp[i]; // bone->mesh * (mesh->bone)
                            // identidade esperada se o bind bate com a pose dos nós
                            float dev = (m.GetColumn(3) - new Vector4(0, 0, 0, 1)).magnitude + Mathf.Abs(m.lossyScale.x - 1f) + Quaternion.Angle(m.rotation, Quaternion.identity) / 90f;
                            if (dev > 0.02f) sb.Append(bs[i].name + "=" + dev.ToString("F2") + " ");
                        }
                        Log.AppendLine("    bind x pose dos nós (desvio>0.02): " + (sb.Length > 0 ? sb.ToString() : "nenhum"));
                    }
                }
            }
            catch (Exception ex) { Log.AppendLine("  arm[" + label + "] erro " + ex.Message); }
        }

        private static void Shot(Camera cam, GameObject go, MonsterEmberGlow glow, string dest, string file,
            float heightFrac, float distMul, float yawDeg, float unused, bool front, bool chest = false)
        {
            Place(go);
            HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(go.transform, out Bounds b);
            float h = Mathf.Max(1.4f, b.size.y);
            Vector3 center = new Vector3(b.center.x, b.min.y + h * 0.5f, b.center.z);
            Vector3 fwd = go.transform.forward, right = go.transform.right;
            Vector3 camPos, look;
            if (chest)
            {
                look = new Vector3(b.center.x, b.min.y + h * 0.68f, b.center.z);
                camPos = look + fwd * (h * 0.75f) + right * (h * 0.12f) + Vector3.up * (h * 0.02f);
                cam.fieldOfView = 34f;
            }
            else
            {
                look = center + Vector3.up * (h * 0.04f);
                Vector3 dir = front ? (fwd * 1.0f + right * 0.30f).normalized : (fwd * 0.85f + right * 0.62f).normalized;
                camPos = look + dir * (h * distMul * 1.9f) + Vector3.up * (h * 0.14f);
                cam.fieldOfView = 36f;
            }
            cam.transform.position = camPos;
            cam.transform.rotation = Quaternion.LookRotation((look - camPos).normalized, Vector3.up);
            // Em batch sem quadros o skinning de GPU do SkinnedMeshRenderer fica preso na 1ª pose; renderizamos a malha ASSADA
            // (BakeMesh = a pose exata dos ossos, a mesma que o jogo mostra) num proxy estático com o mesmo material/MPB.
            var sk = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
            GameObject proxy = null; Mesh baked = null;
            if (sk != null)
            {
                baked = new Mesh(); sk.BakeMesh(baked, true);
                proxy = new GameObject("CapProxy");
                proxy.transform.SetPositionAndRotation(sk.transform.position, sk.transform.rotation);
                proxy.AddComponent<MeshFilter>().sharedMesh = baked;
                var pr = proxy.AddComponent<MeshRenderer>(); pr.sharedMaterials = sk.sharedMaterials;
                var pb = new MaterialPropertyBlock(); sk.GetPropertyBlock(pb); pr.SetPropertyBlock(pb);
                sk.enabled = false;
            }
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            rt.Create(); cam.targetTexture = rt; cam.Render();
            if (sk != null) sk.enabled = true;
            if (proxy != null) UnityEngine.Object.DestroyImmediate(proxy);
            if (baked != null) UnityEngine.Object.DestroyImmediate(baked);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev; cam.targetTexture = null; rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            File.WriteAllBytes(Path.Combine(dest, file), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[CrustColossusCapture] " + file);
        }
    }
}
