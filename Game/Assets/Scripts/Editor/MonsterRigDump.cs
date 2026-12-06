using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>Round 5: hierarquia dos rigs (bind + faixa no clip de andar) para montar as cadeias de perna.</summary>
    public static class MonsterRigDump
    {
        private static readonly string[] Models =
        {
            "Models/Monsters/monster_rift_reaper", "Models/Monsters/monster_shadow_inquisitor", "Models/Monsters/monster_shroom_warden",
            "Models/Monsters/monster_slag_hound", "Models/Monsters/monster_venom_stalker", "Models/Monsters/monster_photon_scorpion",
            "Models/Monsters/monster_mecha_frog",
        };
        /// <summary>Round 6: pose de bind, Idle e Walk (4 fases), vista lateral e 3/4 — referência da pose natural do rig.</summary>
        private static void Shots(GameObject go, System.Collections.Generic.List<AnimationClip> clips, string model, float h)
        {
            string dir = "/var/tmp/locomotion_caps/r6/poses"; Directory.CreateDirectory(dir);
            var light = new GameObject("ShotLight").AddComponent<Light>(); light.type = LightType.Directional; light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var cam = new GameObject("ShotCam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.25f, 0.27f, 0.3f); cam.fieldOfView = 35f;
            var rt = new RenderTexture(320, 320, 24); cam.targetTexture = rt;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.transform.localScale = Vector3.one * 2f;
            var bindPose = go.GetComponentsInChildren<Transform>(true).Select(t => (t, t.localPosition, t.localRotation, t.localScale)).ToList();
            void Snap(string pose)
            {
                foreach (var side in new[] { "side", "q34" })
                {
                    Vector3 c = Vector3.up * h * 0.45f;
                    cam.transform.position = c + (side == "side" ? new Vector3(h * 3.2f, h * 0.2f, 0f) : new Vector3(h * 2.3f, h * 0.9f, h * 2.0f));
                    cam.transform.LookAt(c); cam.Render();
                    RenderTexture.active = rt; var tex = new Texture2D(320, 320, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 320, 320), 0, 0); tex.Apply(); RenderTexture.active = null;
                    File.WriteAllBytes($"{dir}/{model}_{pose}_{side}.png", tex.EncodeToPNG()); Object.DestroyImmediate(tex);
                }
            }
            foreach (var b in bindPose) { b.t.localPosition = b.localPosition; b.t.localRotation = b.localRotation; b.t.localScale = b.localScale; }
            Snap("bind");
            var idle = clips.FirstOrDefault(c => c.name.ToLower().Contains("idle"));
            if (idle != null) { idle.SampleAnimation(go, 0f); Snap("idle"); }
            var walk = clips.FirstOrDefault(c => c.name.ToLower().Contains("walk"));
            if (walk != null) for (int i = 0; i < 4; i++) { walk.SampleAnimation(go, walk.length * i / 4f); Snap("walk" + i); }
            Object.DestroyImmediate(ground); Object.DestroyImmediate(cam.gameObject); Object.DestroyImmediate(light.gameObject); rt.Release();
        }

        public static void Run()
        {
            var env = System.Environment.GetEnvironmentVariable("PD_RIGDUMP_MODELS");
            var list = string.IsNullOrEmpty(env) ? Models : env.Split(',').Select(m => "Models/Monsters/" + m.Trim()).ToArray();
            foreach (var p in list)
            {
                var sb = new StringBuilder();
                var prefab = Resources.Load<GameObject>(p);
                var go = Object.Instantiate(prefab);
                var clips = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(prefab)).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList();
                var walk = clips.FirstOrDefault(c => c.name.ToLower().Contains("walk"));
                sb.AppendLine("clips: " + string.Join(", ", clips.Select(c => $"{c.name}({c.length:F2}s)")));
                var smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var skinBones = smrs.SelectMany(s => s.bones).Where(b => b != null).Distinct().ToList();
                var ts = go.GetComponentsInChildren<Transform>(true);
                var bind = ts.ToDictionary(t => t, t => t.position);
                float minY = bind.Values.Min(v => v.y), maxY = bind.Values.Max(v => v.y);
                var mn = ts.ToDictionary(t => t, t => float.MaxValue); var mx = ts.ToDictionary(t => t, t => float.MinValue);
                var hmin = ts.ToDictionary(t => t, t => new Vector3(1e9f, 0, 1e9f)); var hmax = ts.ToDictionary(t => t, t => new Vector3(-1e9f, 0, -1e9f));
                if (walk != null)
                    for (int i = 0; i <= 24; i++)
                    {
                        walk.SampleAnimation(go, walk.length * i / 24f);
                        foreach (var t in ts) { var q = t.position; mn[t] = Mathf.Min(mn[t], q.y); mx[t] = Mathf.Max(mx[t], q.y); hmin[t] = Vector3.Min(hmin[t], q); hmax[t] = Vector3.Max(hmax[t], q); }
                    }
                // malha: altura
                float mh = 0f; var tmp = new Mesh(); float my0 = 1e9f, my1 = -1e9f;
                foreach (var s in smrs) { s.BakeMesh(tmp, true); foreach (var v in tmp.vertices) { var w = s.transform.localToWorldMatrix.MultiplyPoint3x4(v); my0 = Mathf.Min(my0, w.y); my1 = Mathf.Max(my1, w.y); } }
                mh = my1 - my0;
                sb.AppendLine($"mesh y {my0:F3}..{my1:F3} h={mh:F3}; root scale {go.transform.lossyScale}");
                void Rec(Transform t, int d)
                {
                    bool sk = skinBones.Contains(t);
                    Vector3 r = hmax[t] - hmin[t];
                    sb.AppendLine($"{new string(' ', d * 2)}{t.name}{(sk ? "*" : "")} bind=({bind[t].x:F3},{bind[t].y:F3},{bind[t].z:F3}) walkY={mn[t]:F3}..{mx[t]:F3} hRange=({r.x:F3},{r.z:F3}) ls={t.localScale.x:F2}");
                    foreach (Transform c in t) Rec(c, d + 1);
                }
                Rec(go.transform, 0);
                File.WriteAllText($"/var/tmp/locomotion_caps/r5/rig_{Path.GetFileName(p)}.txt", sb.ToString());
                if (System.Environment.GetEnvironmentVariable("PD_RIGDUMP_SHOTS") == "1") Shots(go, clips, Path.GetFileName(p), my1 - my0);
                Object.DestroyImmediate(go);
            }
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
    }
}
