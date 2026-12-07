using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Captura do protagonista no palco 3D da Ficha (Hero3DInspectionStage) de frente, 3/4, lado e costas + medidas da mão/espada
    /// (espaço local do herói, comparável ao Blender). Env: HPC_TAG (BEFORE usa o idle procedural de antes; AFTER = pose autorada),
    /// HPC_OUT (pasta), HPC_ID (padrão hero_prince_anu) ou HPC_IDS=a,b,c (lote: uma subpasta por perfil). Batch: -executeMethod PlanetDiscover.Editor.HeroPoseStageCapture.Run
    /// </summary>
    public static class HeroPoseStageCapture
    {
        static string F(float v) => v.ToString("0.0000", CultureInfo.InvariantCulture);
        static string V(Vector3 v) => $"[{F(v.x)},{F(v.y)},{F(v.z)}]";

        public static void Run()
        {
            int code = 0;
            string tag = Environment.GetEnvironmentVariable("HPC_TAG") ?? "AFTER";
            string outDir = Environment.GetEnvironmentVariable("HPC_OUT") ?? "/var/tmp/hero_pose_caps/unity_" + tag;
            string ids = Environment.GetEnvironmentVariable("HPC_IDS");
            string single = Environment.GetEnvironmentVariable("HPC_ID") ?? "hero_prince_anu";
            Directory.CreateDirectory(outDir);
            var all = new StringBuilder();
            try
            {
                if (string.IsNullOrEmpty(ids)) code |= CaptureOne(single, tag, outDir, all);
                else foreach (var id in ids.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string d = Path.Combine(outDir, id.Trim()); Directory.CreateDirectory(d);
                        code |= CaptureOne(id.Trim(), tag, d, all);
                    }
            }
            finally
            {
                File.WriteAllText(Path.Combine(outDir, "metrics_all.txt"), all.ToString());
                Debug.Log("[HeroPoseStageCapture] done code=" + code + "\n" + all);
                EditorApplication.Exit(code);
            }
        }

        /// <summary>Captura um perfil (4 vistas x 3 instantes) e grava metrics.txt na pasta; devolve 0/1.</summary>
        static int CaptureOne(string id, string tag, string outDir, StringBuilder all)
        {
            int code = 0;
            var report = new StringBuilder();
            GameObject host = null;
            try
            {
                if (tag == "BEFORE")
                {
                    var map = (Dictionary<string, IdlePersonality>)typeof(CharacterIdlePersonalityCatalog)
                        .GetField("_map", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                    var _ = CharacterIdlePersonalityCatalog.All; // Init
                    if (map[id].Fallback != null) map[id] = map[id].Fallback;
                }
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                host = new GameObject("HeroPoseCaptureHost");
                var stage = host.AddComponent<Hero3DInspectionStage>();
                stage.EnsureBuilt();
                var yawField = typeof(Hero3DInspectionStage).GetField("_yawDegrees", BindingFlags.NonPublic | BindingFlags.Instance);
                var p = CharacterActionProfileCatalog.GetProfile(id);
                stage.SpawnOrRefreshHeroModelForProfile(p.ModelResourcePath, p.ProfileId);
                var hero = stage.HeroInstance;
                var anim = hero.GetComponent<HeroAnimationController>();
                var animator = hero.GetComponentInChildren<Animator>();
                var read = new Texture2D(Hero3DInspectionStage.StageTextureWidth, Hero3DInspectionStage.StageTextureHeight, TextureFormat.RGBA32, false);
                report.AppendLine($"tag={tag} id={id} clip={anim.ActiveClipResourceName} isHuman={animator.isHuman} rootScale={hero.transform.lossyScale.y:F3}");
                float t = 0.25f;
                var views = new[] { ("front", 0f), ("34", -40f), ("side", -90f), ("back", 180f) };
                for (int f = 0; f < 3; f++)
                {
                    float target = 0.25f + 6.76f * f / 3f;
                    float dt = target - t;
                    while (dt > 0.0001f) { float s = Mathf.Min(0.1f, dt); anim.EvaluateGraphStepForBatch(s); dt -= s; }
                    t = target;
                    foreach (var v in views)
                    {
                        float cur = (float)yawField.GetValue(stage);
                        stage.RotateCharacter(v.Item2 - cur);
                        anim.EvaluateGraphStepForBatch(0f);
                        stage.RenderSingleFrame();
                        var rt = stage.StageTexture; var prev = RenderTexture.active; RenderTexture.active = rt;
                        read.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); read.Apply(); RenderTexture.active = prev;
                        var px = read.GetPixels32();
                        for (int i = 0; i < px.Length; i++)
                        {
                            float a = px[i].a / 255f;
                            px[i] = new Color32((byte)(px[i].r * a + 28 * (1 - a)), (byte)(px[i].g * a + 30 * (1 - a)), (byte)(px[i].b * a + 36 * (1 - a)), 255);
                        }
                        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                        tex.SetPixels32(px); tex.Apply();
                        File.WriteAllBytes(Path.Combine(outDir, $"{tag}_{v.Item1}_f{f}.png"), tex.EncodeToPNG());
                        UnityEngine.Object.DestroyImmediate(tex);
                    }
                    stage.RotateCharacter(0f - (float)yawField.GetValue(stage));
                    anim.EvaluateGraphStepForBatch(0f);
                    report.AppendLine($"frame {f} t={t:F2} " + Measure(animator, hero));
                }
                UnityEngine.Object.DestroyImmediate(read);
            }
            catch (Exception ex) { report.AppendLine("FAIL " + ex); code = 1; }
            finally
            {
                try { if (host != null) UnityEngine.Object.DestroyImmediate(host); } catch { }
                File.WriteAllText(Path.Combine(outDir, "metrics.txt"), report.ToString());
                all.Append(report);
            }
            return code;
        }

        static string Measure(Animator a, GameObject hero)
        {
            var root = hero.transform;
            Vector3 L(Vector3 w) => root.InverseTransformPoint(w);
            Vector3 D(Vector3 w) => root.InverseTransformDirection(w);
            var rh = a.GetBoneTransform(HumanBodyBones.RightHand);
            var sb = new StringBuilder();
            sb.Append($"hips={V(L(a.GetBoneTransform(HumanBodyBones.Hips).position))} head={V(L(a.GetBoneTransform(HumanBodyBones.Head).position))} ");
            sb.Append($"lfoot={V(L(a.GetBoneTransform(HumanBodyBones.LeftFoot).position))} rfoot={V(L(a.GetBoneTransform(HumanBodyBones.RightFoot).position))} ");
            var drv = hero.GetComponentInChildren<PlanetDiscover.Presentation.CharacterIdlePersonalityDriver>();
            if (drv != null) sb.Append($"gshift={drv.LastGroundShiftMeters:F4} restFoot={drv.RestFootHeightMeters:F4} ");
            sb.Append($"humanScale={a.humanScale:F4} footBottomL={a.leftFeetBottomHeight:F4} footBottomR={a.rightFeetBottomHeight:F4} applyRM={a.applyRootMotion} animLocal={V(a.transform.localPosition)} animLossy={a.transform.lossyScale.y:F4} ");
            foreach (var smr in hero.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { sb.Append($"smr={smr.name}:{smr.transform.lossyScale.x:F4}:{smr.bounds.size.y:F3} "); break; }
            sb.Append($"rhand={V(L(rh.position))} rhandRight={V(D(rh.right))} rhandUp={V(D(rh.up))} rhandFwd={V(D(rh.forward))} lhand={V(L(a.GetBoneTransform(HumanBodyBones.LeftHand).position))} ");
            var w = rh.Find("EquippedWeapon_R");
            if (w != null)
            {
                float maxY = float.NegativeInfinity; Vector3 tip = w.position;
                foreach (var mf in w.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    foreach (var vtx in mf.sharedMesh.vertices)
                    {
                        var wp = mf.transform.TransformPoint(vtx); float y = w.InverseTransformPoint(wp).y;
                        if (y > maxY) { maxY = y; tip = wp; }
                    }
                }
                sb.Append($"grip={V(L(w.position))} tip={V(L(tip))} ");
            }
            foreach (var n in new[] { "Index", "Middle", "Ring", "Pinky" })
                for (int k = 1; k <= 3; k++)
                {
                    var tr = FindDeep(rh, $"mixamorig:RightHand{n}{k}");
                    if (tr != null) sb.Append($"R{n}{k}={tr.localRotation.eulerAngles.x:F0}/{tr.localRotation.eulerAngles.y:F0}/{tr.localRotation.eulerAngles.z:F0} ");
                }
            return sb.ToString();
        }

        static Transform FindDeep(Transform r, string n) { if (r.name == n) return r; foreach (Transform c in r) { var x = FindDeep(c, n); if (x) return x; } return null; }
    }
}
