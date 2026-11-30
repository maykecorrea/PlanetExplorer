using System;
using System.IO;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Captura idle / meio do golpe / telegraph da skill de cada monstro armado.
    /// Unity -batchmode -nographics -executeMethod PlanetDiscover.EditorTools.MonsterWeaponCaptureRunner.CaptureBatch
    /// </summary>
    public static class MonsterWeaponCaptureRunner
    {
        public const int W = 1280;
        public const int H = 720;
        public const string DefaultOut = "/var/tmp/armas_monstros_work/capturas";

        [MenuItem("Planet Discover/Capturas/Armas dos monstros")]
        public static void CaptureBatch()
        {
            string dest = Environment.GetEnvironmentVariable("MONSTER_WEAPON_CAPTURE_DIR");
            if (string.IsNullOrEmpty(dest)) dest = DefaultOut;
            Directory.CreateDirectory(dest);
            SkillWorldVfx.AllowEditModeForTests = true;

            var lightGo = new GameObject("CapLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.35f;
            light.color = new Color(1f, 0.96f, 0.9f);
            lightGo.transform.rotation = Quaternion.Euler(40f, 140f, 0f);
            var fillGo = new GameObject("CapFill");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.45f;
            fill.color = new Color(0.55f, 0.7f, 1f);
            fillGo.transform.rotation = Quaternion.Euler(20f, -40f, 0f);

            var camGo = new GameObject("CapCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.075f, 0.09f, 1f);
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 40f;
            cam.allowHDR = true;

            int shots = 0, failed = 0;
            foreach (var kv in MonsterWeaponCatalog.SpeciesPrimaryWeapon)
            {
                string species = kv.Key;
                if (!MonsterWeaponCatalog.TryGetLoadout(species, 6, out var lo) || lo.Weapon == null) continue;
                string modelPath = ResolveModel(species);
                var prefab = Resources.Load<GameObject>(modelPath);
                if (prefab == null)
                {
                    Debug.LogWarning("[MonsterWeaponCapture] sem modelo para " + species + " em " + modelPath + " — uso o batedor pesado como corpo.");
                    prefab = Resources.Load<GameObject>("Models/KharDun/khardun_scout_strong");
                }
                if (prefab == null) { failed++; continue; }

                var go = UnityEngine.Object.Instantiate(prefab);
                go.name = species;
                HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
                var rig = MonsterWeaponRig.AttachIfArmed(go, species, 6);
                if (rig == null) { UnityEngine.Object.DestroyImmediate(go); failed++; continue; }

                HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(go.transform, out Bounds b);
                Vector3 center = b.center;
                float h = Mathf.Max(1.4f, b.size.y);
                Vector3 camPos = center + new Vector3(0f, h * 0.15f, 0f) + go.transform.forward * (-h * 1.55f) + go.transform.right * (h * 0.85f);
                Vector3 look = center + Vector3.up * (h * 0.15f);

                Shot(cam, camPos, look, dest, species + "_idle.png", null);
                shots++;

                // Meio do golpe: gira o osso da mão direita ~-70° no eixo do ombro (aproximação estável em EditMode).
                var hand = rig.FindHandBone(false);
                Quaternion saved = hand != null ? hand.localRotation : Quaternion.identity;
                if (hand != null) hand.localRotation = saved * Quaternion.Euler(0f, 0f, -70f);
                MonsterWeaponSkillVfx.PlayImpact(rig, new MonsterArmedAction(
                    MonsterArmedActionKind.Combo, 1, false, null, HeroMotionState.MeleeDownwardAttack,
                    0.4f, 1.1f, rig.GetComponent<MonsterWeaponCombat>() != null
                        ? MonsterWeaponCombat.Bind(go, rig).DefaultTint()
                        : new Color(0.6f, 0.9f, 1f),
                    lo.Weapon.Hold == MonsterWeaponHold.DualWield), look, go.transform);
                Shot(cam, camPos, look, dest, species + "_golpe.png", null);
                shots++;
                if (hand != null) hand.localRotation = saved;

                if (lo.Weapon.Skills != null && lo.Weapon.Skills.Length > 0)
                {
                    var sk = lo.Weapon.Skills[0];
                    Vector3 tgt = go.transform.position + go.transform.forward * 2.2f;
                    MonsterWeaponSkillVfx.PlayTelegraph(rig, sk, tgt, go.transform);
                    Shot(cam, camPos, look, dest, species + "_skill.png", null);
                    shots++;
                }

                UnityEngine.Object.DestroyImmediate(go);
            }

            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(lightGo);
            UnityEngine.Object.DestroyImmediate(fillGo);
            Debug.Log($"[MonsterWeaponCapture] {shots} capturas, {failed} falhas → {dest}");
            if (Application.isBatchMode) EditorApplication.Exit(failed > 0 && shots == 0 ? 1 : 0);
        }

        private static string ResolveModel(string species)
        {
            switch (species)
            {
                case "khardun_scout_weak": return "Models/KharDun/khardun_scout_weak";
                case "khardun_scout_strong":
                case "ferrum_rail_trooper":
                case "shroom_warden_alpha":
                case "tide_weaver":
                case "rift_corsair_raider":
                    return "Models/KharDun/khardun_scout_strong";
                case "cavern_stone_monster":
                case "rift_chrono_golem":
                    return "Models/KharDun/cavern_stone_monster";
                case "monster_colosso_pedra_general":
                case "anu_fractured_titan":
                case "eclipse_hollow_knight":
                    return "Models/KharDun/monster_colosso_pedra_general";
                case "monster_abyssal_paladin":
                case "eclipse_umbral_warden":
                case "anu_twilight_herald":
                case "rift_dimensional_reaper":
                    return "Models/Monsters/monster_abyssal_paladin";
                case "ferrum_iron_general":
                case "eclipse_shadow_inquisitor":
                    return "Models/KharDun/monster_colosso_pedra_general";
                default:
                    return "Models/KharDun/khardun_scout_strong";
            }
        }

        private static void Shot(Camera cam, Vector3 pos, Vector3 look, string dest, string file, Action before)
        {
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation((look - pos).normalized, Vector3.up);
            before?.Invoke();
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            rt.Create();
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            File.WriteAllBytes(Path.Combine(dest, file), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[MonsterWeaponCapture] " + file);
        }
    }
}
