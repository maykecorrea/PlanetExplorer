using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// Capturas do palco 3D (pedestal) de TODOS os perfis jogáveis/companheiros, de frente e 3/4, em 4 pontos do loop do idle,
    /// com medições numéricas de postura (abertura dos braços, distância mão-quadril, pés no chão, inclinação da arma).
    /// Env: PD_IDLECAP_DIR (padrão /var/tmp/idles_caps), PD_IDLECAP_TAG (BEFORE/AFTER), PD_IDLECAP_ONLY (ids separados por vírgula).
    /// Batch: -executeMethod PlanetDiscover.Editor.IdlePostureCaptureHarness.Run
    /// </summary>
    public static class IdlePostureCaptureHarness
    {
        private static readonly StringBuilder Report = new StringBuilder();

        public static void Run()
        {
            int code = 0;
            string root = Environment.GetEnvironmentVariable("PD_IDLECAP_DIR");
            if (string.IsNullOrEmpty(root)) root = "/var/tmp/idles_caps";
            string tag = Environment.GetEnvironmentVariable("PD_IDLECAP_TAG");
            if (string.IsNullOrEmpty(tag)) tag = "AFTER";
            string outDir = Path.Combine(root, tag);
            Directory.CreateDirectory(outDir);
            string only = Environment.GetEnvironmentVariable("PD_IDLECAP_ONLY");
            var onlySet = string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split(',').Select(s => s.Trim()), StringComparer.OrdinalIgnoreCase);
            GameObject host = null;
            if (Environment.GetEnvironmentVariable("PD_IDLECAP_WEAPONS") == "1")
            {
                var wsb = new StringBuilder("path\tminY\tmaxY\tspreadLow\tspreadHigh\n");
                foreach (var path in CharacterWeaponAttachmentController.All23CalibratedWeaponResourcePaths)
                {
                    var prefab = Resources.Load<GameObject>(path);
                    if (prefab == null) { wsb.AppendLine(path + "\tMISSING"); continue; }
                    var pts = new List<Vector3>();
                    foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
                        if (mf.sharedMesh != null) foreach (var v in mf.sharedMesh.vertices) pts.Add(prefab.transform.InverseTransformPoint(mf.transform.TransformPoint(v)));
                    foreach (var sm in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        if (sm.sharedMesh != null) foreach (var v in sm.sharedMesh.vertices) pts.Add(prefab.transform.InverseTransformPoint(sm.transform.TransformPoint(v)));
                    if (pts.Count == 0) { wsb.AppendLine(path + "\tNOVERTS"); continue; }
                    float mn = pts.Min(q => q.y), mx = pts.Max(q => q.y), L = mx - mn;
                    float Spread(Func<Vector3, bool> sel) { var s2 = pts.Where(sel).ToList(); if (s2.Count == 0) return 0f; float cx = s2.Average(q => q.x), cz = s2.Average(q => q.z); return s2.Max(q => Mathf.Sqrt((q.x - cx) * (q.x - cx) + (q.z - cz) * (q.z - cz))); }
                    wsb.AppendLine($"{path}\t{mn:F3}\t{mx:F3}\t{Spread(q => q.y < mn + 0.2f * L):F3}\t{Spread(q => q.y > mx - 0.2f * L):F3}");
                }
                File.WriteAllText(Path.Combine(root, "weapons.tsv"), wsb.ToString());
                EditorApplication.Exit(0);
                return;
            }
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                host = new GameObject("IdleCaptureHost");
                var stage = host.AddComponent<Hero3DInspectionStage>();
                stage.EnsureBuilt();
                var yawField = typeof(Hero3DInspectionStage).GetField("_yawDegrees", BindingFlags.NonPublic | BindingFlags.Instance);
                var read = new Texture2D(Hero3DInspectionStage.StageTextureWidth, Hero3DInspectionStage.StageTextureHeight, TextureFormat.RGBA32, false);
                Report.AppendLine("id\tview\tframe\tt\tclip\tlen\tarmOutL\tarmOutR\thandGapL\thandGapR\telbowGapL\telbowGapR\tfootMinY\tfootMaxY\thipY\tspinePitch\tneckPitch\tshoulderElev\tstanceW\tweaponUpDeg\tweaponTipY");

                // Modo varredura: PD_IDLECAP_SURVEY="perfil;clipA|clipB|..." toca cada clip no mesmo modelo.
                var jobs = new List<(CharacterMotionProfile p, string clip, string name)>();
                string survey = Environment.GetEnvironmentVariable("PD_IDLECAP_SURVEY");
                if (!string.IsNullOrEmpty(survey))
                {
                    var parts = survey.Split(';');
                    var sp = CharacterActionProfileCatalog.GetProfile(parts[0]);
                    int n = 0;
                    foreach (var c in parts[1].Split('|')) jobs.Add((sp, c, $"S{n++:00}_{parts[0]}"));
                }
                else
                    foreach (var kv in CharacterActionProfileCatalog.AllProfiles.OrderBy(k => k.Key, StringComparer.Ordinal)) jobs.Add((kv.Value, null, kv.Value.ProfileId));
                foreach (var job in jobs)
                {
                    var p = job.p;
                    if (onlySet != null && !onlySet.Contains(p.ProfileId)) continue;
                    if (string.IsNullOrEmpty(p.ModelResourcePath)) continue;
                    stage.SpawnOrRefreshHeroModelForProfile(p.ModelResourcePath, p.ProfileId);
                    var hero = stage.HeroInstance;
                    var anim = hero != null ? hero.GetComponent<HeroAnimationController>() : null;
                    var animator = hero != null ? hero.GetComponentInChildren<Animator>() : null;
                    if (anim == null || animator == null || !animator.isHuman) { Report.AppendLine(p.ProfileId + "\tNO_ANIMATOR"); continue; }
                    if (job.clip != null) anim.PlayMenuShowcaseIdle(job.clip, 0.25f);
                    string clipName = anim.ActiveClipResourceName;
                    var clip = HeroAnimationController.LoadClipByResourceName(clipName);
                    float len = clip != null ? Mathf.Max(0.5f, clip.length) : 4f;
                    float speed = Mathf.Max(0.05f, (float)anim.ActivePlayableSpeed);
                    float loopSec = len / speed;
                    const int frames = 4;
                    float t = 0.25f;
                    for (int f = 0; f < frames; f++)
                    {
                        float target = 0.25f + loopSec * f / frames;
                        float dt = target - t;
                        if (dt > 0f) StepInChunks(anim, dt);
                        t = target;
                        foreach (var view in new[] { ("front", 0f), ("34", -40f) })
                        {
                            float cur = (float)yawField.GetValue(stage);
                            stage.RotateCharacter(view.Item2 - cur);
                            anim.EvaluateGraphStepForBatch(0f);
                            stage.RenderSingleFrame();
                            var rt = stage.StageTexture;
                            var prev = RenderTexture.active;
                            RenderTexture.active = rt;
                            read.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                            read.Apply();
                            RenderTexture.active = prev;
                            var px = read.GetPixels32();
                            for (int i = 0; i < px.Length; i++)
                            {
                                float a = px[i].a / 255f;
                                px[i] = new Color32((byte)(px[i].r * a + 28 * (1 - a)), (byte)(px[i].g * a + 30 * (1 - a)), (byte)(px[i].b * a + 36 * (1 - a)), 255);
                            }
                            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                            tex.SetPixels32(px); tex.Apply();
                            File.WriteAllBytes(Path.Combine(outDir, $"{job.name}_{view.Item1}_f{f}.png"), tex.EncodeToPNG());
                            UnityEngine.Object.DestroyImmediate(tex);
                            Report.AppendLine($"{job.name}\t{view.Item1}\t{f}\t{t:F2}\t{clipName}\t{len:F2}\t" + Measure(animator, hero, stage));
                        }
                    }
                }
                UnityEngine.Object.DestroyImmediate(read);
            }
            catch (Exception ex) { Report.AppendLine("FAIL " + ex); code = 1; }
            finally
            {
                try { if (host != null) UnityEngine.Object.DestroyImmediate(host); } catch { }
                File.WriteAllText(Path.Combine(outDir, "metrics.tsv"), Report.ToString());
                Debug.Log("[IdlePostureCapture] done code=" + code + "\n" + Report);
                EditorApplication.Exit(code);
            }
        }

        private static void StepInChunks(HeroAnimationController anim, float dt)
        {
            while (dt > 0.0001f)
            {
                float s = Mathf.Min(0.1f, dt);
                anim.EvaluateGraphStepForBatch(s);
                dt -= s;
            }
        }

        private static string Measure(Animator a, GameObject hero, Hero3DInspectionStage stage)
        {
            Transform B(HumanBodyBones b) => a.GetBoneTransform(b);
            var hips = B(HumanBodyBones.Hips); var head = B(HumanBodyBones.Head);
            var lu = B(HumanBodyBones.LeftUpperArm); var ll = B(HumanBodyBones.LeftLowerArm); var lh = B(HumanBodyBones.LeftHand);
            var ru = B(HumanBodyBones.RightUpperArm); var rl = B(HumanBodyBones.RightLowerArm); var rh = B(HumanBodyBones.RightHand);
            var lf = B(HumanBodyBones.LeftFoot); var rf = B(HumanBodyBones.RightFoot);
            var lt = B(HumanBodyBones.LeftToes) ?? lf; var rt = B(HumanBodyBones.RightToes) ?? rf;
            float floorY = hero.transform.parent != null ? hero.transform.parent.position.y : 0f;
            Vector3 right = hero.transform.right, up = Vector3.up;
            float height = Mathf.Max(0.5f, head.position.y - Mathf.Min(lf.position.y, rf.position.y));
            float ArmOut(Transform u, Transform l, float side)
            {
                Vector3 v = l.position - u.position;
                float lat = Vector3.Dot(v, right) * side; float dn = -Vector3.Dot(v, up);
                return Mathf.Atan2(lat, Mathf.Max(0.0001f, dn)) * Mathf.Rad2Deg;
            }
            float Gap(Transform x, float side) => (Vector3.Dot(x.position - hips.position, right) * side) / height;
            float footMin = Mathf.Min(Mathf.Min(lf.position.y, rf.position.y), Mathf.Min(lt.position.y, rt.position.y)) - floorY;
            float footMax = Mathf.Max(lt.position.y, rt.position.y) - floorY;
            var neck = B(HumanBodyBones.Neck) ?? head;
            Vector3 midSh = (lu.position + ru.position) * 0.5f;
            // + = inclinado para frente (rot. em torno da direita do personagem)
            float spinePitch = Vector3.SignedAngle(up, midSh - hips.position, right);
            float neckPitch = Vector3.SignedAngle(up, head.position - neck.position, right);
            float shoulderElev = ((lu.position.y + ru.position.y) * 0.5f - neck.position.y) / height * 100f;
            float shoulderW = Mathf.Abs(Vector3.Dot(ru.position - lu.position, right));
            float stanceW = shoulderW > 1e-4f ? Mathf.Abs(Vector3.Dot(rf.position - lf.position, right)) / shoulderW : 0f;
            string weapon = "-\t-";
            var w = FindDeep(hero.transform, "EquippedWeapon_R");
            if (w != null)
            {
                Bounds b = new Bounds(); bool any = false;
                foreach (var r in w.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
                float ang = Vector3.Angle(w.up, Vector3.up);
                weapon = $"{ang:F0}\t{(any ? b.max.y - floorY : 0f):F2}";
            }
            return $"{ArmOut(lu, ll, -1f):F0}\t{ArmOut(ru, rl, 1f):F0}\t{Gap(lh, -1f):F3}\t{Gap(rh, 1f):F3}\t{Gap(ll, -1f):F3}\t{Gap(rl, 1f):F3}\t{footMin:F3}\t{footMax:F3}\t{hips.position.y - floorY:F3}\t{spinePitch:F1}\t{neckPitch:F1}\t{shoulderElev:F1}\t{stanceW:F2}\t{weapon}";
        }

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { var r = FindDeep(t.GetChild(i), name); if (r != null) return r; }
            return null;
        }
    }
}
