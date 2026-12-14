using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Ferramentas de batchmode do protagonista com dedos Humanoid:
    ///  - Verify(): amostra um clip (FBX exportado do Blender) no Hero_Male_Base com a Espada do Destino no offset real do jogo e escreve
    ///    mão/empunhadura/ponta/dedos em JSON (para comparar com o Blender e medir a torção do punho do Humanoid).
    ///  - Audit(): varre TODOS os clips de Animations/Hero, mede a curvatura dos dedos (garra/hiperextensão) e rende recortes das mãos.
    /// Env: HAV_CLIP (asset path), HAV_AVATAR (keep|tpose|male), HAV_OUT (arquivo/pasta), HAV_RENDER (1), HAV_TIMES ("0,0.25,0.5,0.75").
    /// </summary>
    public static class HeroAuthoredClipVerifier
    {
        const string MaleFbx = "Assets/Resources/Models/Characters/Hero_Male_Base.fbx";
        const string TPoseFbx = "Assets/Resources/Animations/Hero/Hero_TPose_Avatar.fbx";
        const string SwordRes = "Models/Weapons/wpn_t4_espada_2m";
        static string Env(string k, string d = null) { var v = Environment.GetEnvironmentVariable(k); return string.IsNullOrEmpty(v) ? d : v; }
        static string F(float v) => v.ToString("0.0000", CultureInfo.InvariantCulture);
        static string V(Vector3 v) => $"[{F(v.x)},{F(v.y)},{F(v.z)}]";

        static AnimationClip FirstClip(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
        static Avatar AvatarOf(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();

        // ---------------------------------------------------------------- Verify
        public static void Verify()
        {
            try { VerifyImpl(); } catch (Exception e) { Debug.LogError("[HAV] " + e); }
            EditorApplication.Exit(0);
        }

        static void VerifyImpl()
        {
            string clipPath = Env("HAV_CLIP"), outPath = Env("HAV_OUT", "/tmp/hav.json"), mode = Env("HAV_AVATAR", "keep");
            if (mode != "keep")
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(clipPath);
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                mi.sourceAvatar = AvatarOf(mode == "male" ? MaleFbx : TPoseFbx);
                var cl = mi.defaultClipAnimations;
                foreach (var c in cl) { c.loopTime = true; c.lockRootRotation = true; c.lockRootHeightY = true; c.heightFromFeet = true; c.keepOriginalOrientation = true; c.keepOriginalPositionY = true; c.keepOriginalPositionXZ = true; }
                mi.clipAnimations = cl;
                mi.SaveAndReimport();
            }
            var clip = FirstClip(clipPath);
            var times = Env("HAV_TIMES", "0,0.25,0.5,0.75").Split(',').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            var go = SpawnHero(true);
            var anim = go.GetComponentInChildren<Animator>();
            var wc = go.GetComponent<CharacterWeaponAttachmentController>();
            var w = wc.RightHandWeapon.transform; var mf = w.GetComponentInChildren<MeshFilter>();
            float maxY = mf.sharedMesh.vertices.Max(v => v.y);
            var sb = new StringBuilder("{\"clip\":\"" + clip.name + "\",\"len\":" + F(clip.length) + ",\"avatarMode\":\"" + mode + "\",\"samples\":[\n");
            AnimationMode.StartAnimationMode();
            for (int i = 0; i < times.Length; i++)
            {
                float t = times[i] * clip.length;
                AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, clip, t); AnimationMode.EndSampling();
                var rh = anim.GetBoneTransform(HumanBodyBones.RightHand);
                Vector3 tip = mf.transform.TransformPoint(new Vector3(0, maxY, 0));
                sb.Append("{\"t\":" + F(times[i]) + ",\"frame\":" + F(1 + t * 30f) + ",\"handPos\":" + V(rh.position) + ",\"handRight\":" + V(rh.right) + ",\"handUp\":" + V(rh.up) + ",\"handFwd\":" + V(rh.forward)
                          + ",\"grip\":" + V(w.position) + ",\"tip\":" + V(tip) + ",\"head\":" + V(anim.GetBoneTransform(HumanBodyBones.Head).position) + ",\"fingers\":{");
                bool first = true;
                for (int b = (int)HumanBodyBones.LeftThumbProximal; b <= (int)HumanBodyBones.RightLittleDistal; b++)
                {
                    var tr = anim.GetBoneTransform((HumanBodyBones)b); if (tr == null) continue;
                    if (!first) sb.Append(','); first = false;
                    var q = tr.localRotation;
                    sb.Append("\"" + tr.name + "\":[" + F(q.x) + "," + F(q.y) + "," + F(q.z) + "," + F(q.w) + "]");
                }
                sb.Append("}}" + (i < times.Length - 1 ? "," : "") + "\n");
            }
            AnimationMode.StopAnimationMode();
            sb.Append("]}");
            File.WriteAllText(outPath, sb.ToString());
            Debug.Log("[HAV] wrote " + outPath);
            UnityEngine.Object.DestroyImmediate(go);
        }

        static GameObject SpawnHero(bool withSword)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MaleFbx);
            var go = UnityEngine.Object.Instantiate(prefab);
            var wc = go.GetComponent<CharacterWeaponAttachmentController>() ?? go.AddComponent<CharacterWeaponAttachmentController>();
            if (withSword) wc.AttachWeapons(SwordRes);
            return go;
        }

        // ---------------------------------------------------------------- Audit
        static readonly string[] FingerNames = { "Thumb", "Index", "Middle", "Ring", "Pinky" };

        struct HandStat { public float curlMean4, curlMax, hyperMin, thumbCurl, spread; }

        static Transform Find(Transform r, string n) { if (r.name == n) return r; foreach (Transform c in r) { var x = Find(c, n); if (x) return x; } return null; }

        static HandStat MeasureHand(Transform root, string side)
        {
            var hand = Find(root, $"mixamorig:{side}Hand");
            var s = new HandStat { hyperMin = 999f };
            // normal da palma = "para baixo" na T-pose (Mixamo): calibrada no bind e guardada no espaço da mão
            Vector3 palm = hand.TransformDirection(PalmLocal(root, side, hand));
            float sum = 0; int n = 0; Vector3 mid = Vector3.zero, idx = Vector3.zero;
            foreach (var f in FingerNames)
            {
                var p = new Transform[5]; p[0] = hand;
                for (int k = 1; k <= 4; k++) p[k] = Find(root, $"mixamorig:{side}Hand{f}{k}");
                if (p.Any(x => x == null)) continue;
                var tip = p[4];
                var v = new[] { p[1].position - p[0].position, p[2].position - p[1].position, p[3].position - p[2].position, tip.position - p[3].position };
                float total = 0;
                for (int j = 0; j < 3; j++)
                {
                    float a = Vector3.Angle(v[j], v[j + 1]);
                    float sign = Vector3.Dot(v[j + 1].normalized - v[j].normalized, palm) >= 0 ? 1f : -1f;
                    float signed = a * sign; total += signed;
                    if (f != "Thumb") s.hyperMin = Mathf.Min(s.hyperMin, signed);
                }
                if (f == "Thumb") s.thumbCurl = total; else { sum += total; n++; s.curlMax = Mathf.Max(s.curlMax, total); }
                if (f == "Middle") mid = v[0]; if (f == "Index") idx = v[0];
            }
            s.curlMean4 = n > 0 ? sum / n : 0;
            s.spread = Vector3.Angle(idx, mid);
            return s;
        }

        static Vector3 _palmLocalR = Vector3.zero, _palmLocalL = Vector3.zero;
        static Vector3 PalmLocal(Transform root, string side, Transform hand)
        {
            var cached = side == "Right" ? _palmLocalR : _palmLocalL;
            if (cached != Vector3.zero) return cached;
            var tmp = SpawnHero(false); // bind (T-pose, palmas para baixo)
            var h = Find(tmp.transform, $"mixamorig:{side}Hand");
            var local = h.InverseTransformDirection(Vector3.down);
            UnityEngine.Object.DestroyImmediate(tmp);
            if (side == "Right") _palmLocalR = local; else _palmLocalL = local;
            return local;
        }

        public static void Audit()
        {
            try { AuditImpl(); } catch (Exception e) { Debug.LogError("[HAV] " + e); }
            EditorApplication.Exit(0);
        }

        static void AuditImpl()
        {
            string outDir = Env("HAV_OUT", "/tmp/hav_audit"); Directory.CreateDirectory(outDir);
            bool render = Env("HAV_RENDER", "0") == "1";
            string only = Env("HAV_ONLY"); // lista separada por | de nomes de clip
            var files = Directory.GetFiles("Assets/Resources/Animations/Hero", "*.fbx").Select(f => f.Replace('\\', '/')).OrderBy(f => f).ToList();
            var sel = string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split('|'));
            var go = SpawnHero(render);
            var anim = go.GetComponentInChildren<Animator>();
            var csv = new StringBuilder("clip,len,Rcurl_mean,Rcurl_max,Rhyper_min,Rthumb,Lcurl_mean,Lcurl_max,Lhyper_min,Lthumb,Rcurl_range,Lcurl_range,fingerHumanCurves\n");
            var rendered = new List<string>();
            AnimationMode.StartAnimationMode();
            float[] ts = { 0f, 0.2f, 0.4f, 0.6f, 0.8f };
            foreach (var f in files)
            {
                string nm = Path.GetFileNameWithoutExtension(f);
                if (nm == "Hero_TPose_Avatar" || nm == "Mixamo_TPose_Avatar" || (sel != null && !sel.Contains(nm))) continue;
                var clip = FirstClip(f); if (clip == null || !clip.isHumanMotion) { csv.Append($"\"{nm}\",,,,,,,,,,,,noHuman\n"); continue; }
                var stR = new List<HandStat>(); var stL = new List<HandStat>();
                foreach (var t in ts)
                {
                    AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, clip, t * clip.length); AnimationMode.EndSampling();
                    stR.Add(MeasureHand(go.transform, "Right")); stL.Add(MeasureHand(go.transform, "Left"));
                    if (render && sel != null && t is 0.2f or 0.6f) rendered.Add(RenderHands(go, anim, nm, t, outDir));
                }
                int fc = AnimationUtility.GetCurveBindings(clip).Count(b => b.propertyName.Contains("Thumb") || b.propertyName.Contains("Index") || b.propertyName.Contains("Middle") || b.propertyName.Contains("Ring") || b.propertyName.Contains("Little"));
                csv.Append($"\"{nm}\",{F(clip.length)},{F(stR.Average(x => x.curlMean4))},{F(stR.Max(x => x.curlMax))},{F(stR.Min(x => x.hyperMin))},{F(stR.Average(x => x.thumbCurl))},"
                         + $"{F(stL.Average(x => x.curlMean4))},{F(stL.Max(x => x.curlMax))},{F(stL.Min(x => x.hyperMin))},{F(stL.Average(x => x.thumbCurl))},"
                         + $"{F(stR.Max(x => x.curlMean4) - stR.Min(x => x.curlMean4))},{F(stL.Max(x => x.curlMean4) - stL.Min(x => x.curlMean4))},{fc}\n");
            }
            AnimationMode.StopAnimationMode();
            File.WriteAllText(Path.Combine(outDir, "finger_audit.csv"), csv.ToString());
            Debug.Log("[HAV] audit rows=" + (csv.ToString().Split('\n').Length - 2) + " -> " + outDir);
            UnityEngine.Object.DestroyImmediate(go);
        }

        static Camera _cam; static RenderTexture _rt;
        static string RenderHands(GameObject go, Animator anim, string clipName, float t, string outDir)
        {
            if (_cam == null)
            {
                var lg = new GameObject("L"); var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.3f; lg.transform.rotation = Quaternion.Euler(35, 150, 0);
                var cg = new GameObject("C"); _cam = cg.AddComponent<Camera>(); _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.35f, 0.37f, 0.4f);
                _cam.nearClipPlane = 0.05f; _cam.fieldOfView = 34; _rt = new RenderTexture(256, 256, 24); _cam.targetTexture = _rt;
                RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
            }
            var tex = new Texture2D(512, 256, TextureFormat.RGB24, false);
            for (int side = 0; side < 2; side++)
            {
                var hand = anim.GetBoneTransform(side == 0 ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
                var mid = anim.GetBoneTransform(side == 0 ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
                Vector3 c = (hand.position + (mid != null ? mid.position : hand.position)) * 0.5f + Vector3.up * 0.0f;
                Vector3 dir = (go.transform.forward * 0.8f + go.transform.right * (side == 0 ? 0.75f : -0.75f) + Vector3.up * 0.35f).normalized;
                _cam.transform.position = c + dir * 0.55f; _cam.transform.LookAt(c);
                _cam.Render();
                RenderTexture.active = _rt; tex.ReadPixels(new Rect(0, 0, 256, 256), side * 256, 0); RenderTexture.active = null;
            }
            tex.Apply();
            string name = $"{Sanitize(clipName)}__t{(int)(t * 100):D2}.png";
            File.WriteAllBytes(Path.Combine(outDir, name), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return name;
        }
        static string Sanitize(string s) => new string(s.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
    }
}
