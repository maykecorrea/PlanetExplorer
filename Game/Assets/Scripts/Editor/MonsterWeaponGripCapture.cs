using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Capturas da arma embutida presa na mão (MonsterEmbeddedWeaponGrips) em todos os clipes do modelo + Idle_Authored:
    /// 4 instantes por clipe, vista de frente e de lado. Batch: -executeMethod PlanetDiscover.Editor.MonsterWeaponGripCapture.Run
    /// (MWC_OUT = pasta). Reimporta os dois modelos antes (ForceUpdate) para o OnPostprocessModel valer num Library já existente.
    /// </summary>
    public static class MonsterWeaponGripCapture
    {
        public static void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("MWC_OUT") ?? "/var/tmp/monster_idles/weapon_caps";
            Directory.CreateDirectory(outDir);
            int code = 0;
            try
            {
                foreach (var g in MonsterEmbeddedWeaponGrips.All)
                    AssetDatabase.ImportAsset("Assets/Resources/Models/Monsters/" + g.ModelId + ".fbx", ImportAssetOptions.ForceUpdate);
                if (Environment.GetEnvironmentVariable("MWC_ARMED") == "1") { CaptureArmed(outDir); }
                else foreach (var g in MonsterEmbeddedWeaponGrips.All) Capture(g, outDir);
            }
            catch (Exception e) { Debug.LogError("[MWC] " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        /// <summary>MWC_ARMED=1: como na arena (wrapper + MonsterWeaponRig.AttachIfArmed da espécie), 1 quadro do Idle, frente e lado.</summary>
        static void CaptureArmed(string outDir)
        {
            foreach (var (model, species) in new[] { ("monster_iron_general", "ferrum_iron_general"), ("monster_rift_reaper", "rift_dimensional_reaper") })
            {
                var wrapper = new GameObject("Mob_" + species);
                var inst = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Models/Monsters/" + model), wrapper.transform);
                var rig = MonsterWeaponRig.AttachIfArmed(wrapper, species, 30, 0);
                int catalog = 0; foreach (var t in wrapper.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("MonsterWeapon_")) catalog++;
                Debug.Log($"[MWC] armado {model}/{species}: rig={(rig != null)} armas do catálogo={catalog}");
                var camGo = new GameObject("MWC_Cam"); var cam = camGo.AddComponent<Camera>();
                var lightGo = new GameObject("MWC_Light"); var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.3f;
                lightGo.transform.rotation = Quaternion.Euler(40f, 150f, 0f);
                var rt = new RenderTexture(640, 640, 24); var read = new Texture2D(640, 640, TextureFormat.RGB24, false);
                cam.orthographic = true; cam.orthographicSize = 2.3f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.6f, 0.66f);
                cam.targetTexture = rt;
                var anim = inst.GetComponentInChildren<Animation>(true); anim["Idle"].clip.SampleAnimation(anim.gameObject, 0f);
                Vector3 c = new Vector3(-0.9f, 1.8f, 0f);
                foreach (var view in new[] { "front", "side" })
                {
                    cam.transform.position = c + (view == "front" ? new Vector3(0, 0, -8f) : new Vector3(-8f, 0, 0)); cam.transform.LookAt(c); cam.Render();
                    var prev = RenderTexture.active; RenderTexture.active = rt; read.ReadPixels(new Rect(0, 0, 640, 640), 0, 0); read.Apply(); RenderTexture.active = prev;
                    File.WriteAllBytes(Path.Combine(outDir, $"armed_{model}_{view}.png"), read.EncodeToPNG());
                }
                UnityEngine.Object.DestroyImmediate(wrapper); UnityEngine.Object.DestroyImmediate(camGo); UnityEngine.Object.DestroyImmediate(lightGo);
                rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(read);
            }
        }

        static void Capture(MonsterEmbeddedWeaponGrips.Grip g, string outDir)
        {
            var inst = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Models/Monsters/" + g.ModelId));
            var camGo = new GameObject("MWC_Cam"); var cam = camGo.AddComponent<Camera>();
            var lightGo = new GameObject("MWC_Light"); var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.3f;
            lightGo.transform.rotation = Quaternion.Euler(40f, 150f, 0f);
            var rt = new RenderTexture(640, 640, 24); var read = new Texture2D(640, 640, TextureFormat.RGB24, false);
            try
            {
                var anim = inst.GetComponentInChildren<Animation>(true);
                var weapon = MonsterEmbeddedWeaponGrips.FindDeep(inst.transform, g.Weapon);
                var hand = MonsterEmbeddedWeaponGrips.FindDeep(inst.transform, g.HandBone);
                Debug.Log($"[MWC] {g.ModelId}: arma pai={(weapon ? weapon.parent.name : "null")}");
                var ctrl = inst.AddComponent<MonsterAnimationController>(); ctrl.Initialize(g.ModelId);
                var clips = new List<AnimationClip>();
                foreach (AnimationState s in anim) if (s.clip != null && !clips.Contains(s.clip)) clips.Add(s.clip);
                cam.orthographic = true; cam.orthographicSize = 2.3f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.6f, 0.66f);
                cam.targetTexture = rt; cam.nearClipPlane = 0.05f; cam.farClipPlane = 50f;
                Vector3 c = new Vector3(-0.9f, 1.8f, 0f);
                Vector3 gripLocal = weapon.InverseTransformPoint(weapon.position); // só para log
                foreach (var clip in clips)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        float t = clip.length * k / 3f;
                        clip.SampleAnimation(anim.gameObject, t);
                        foreach (var view in new[] { "front", "side" })
                        {
                            cam.transform.position = c + (view == "front" ? new Vector3(0, 0, -8f) : new Vector3(-8f, 0, 0));
                            cam.transform.LookAt(c);
                            cam.Render();
                            var prev = RenderTexture.active; RenderTexture.active = rt; read.ReadPixels(new Rect(0, 0, 640, 640), 0, 0); read.Apply(); RenderTexture.active = prev;
                            File.WriteAllBytes(Path.Combine(outDir, $"{g.ModelId}_{clip.name}_{k}_{view}.png"), read.EncodeToPNG());
                        }
                        Debug.Log($"[MWC] {g.ModelId} {clip.name} t={t:F2} arma={weapon.position:F3} mao={hand.position:F3}");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inst); UnityEngine.Object.DestroyImmediate(camGo); UnityEngine.Object.DestroyImmediate(lightGo);
                rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(read);
            }
        }
    }
}
