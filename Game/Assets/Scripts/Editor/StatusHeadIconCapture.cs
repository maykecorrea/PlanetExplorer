using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Captura offscreen (batchmode, sem player) da fileira de ícones de status sobre a cabeça.
    /// Batch: -executeMethod PlanetDiscover.Editor.StatusHeadIconCapture.CaptureBatch
    /// Destino: STATUS_ICON_CAPTURE_DIR ou /var/tmp/debuff_caps/shots
    /// </summary>
    public static class StatusHeadIconCapture
    {
        private const int W = 1600, H = 900;

        private sealed class Case
        {
            public string Name;
            public StatusEffectType[] Types;
            public int[] Stacks;
            public Vector3 CamOffset;   // relativo ao herói
            public float Fov = 32f;
            public float LookY = 1.5f;
        }

        public static void CaptureBatch()
        {
            string dest = Environment.GetEnvironmentVariable("STATUS_ICON_CAPTURE_DIR");
            if (string.IsNullOrEmpty(dest)) dest = "/var/tmp/debuff_caps/shots";
            Directory.CreateDirectory(dest);
            int code = 0;
            try { RunAll(dest); Debug.Log("[StatusHeadIconCapture] OK → " + dest); }
            catch (Exception ex) { Debug.LogError("[StatusHeadIconCapture] FALHA: " + ex); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        private static void RunAll(string dest)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun"); var l = sun.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.2f;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(5, 1, 5);
            var gr = ground.GetComponent<Renderer>(); if (gr != null) gr.sharedMaterial.color = new Color(0.22f, 0.24f, 0.22f);

            var camGo = new GameObject("Cam"); camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.10f, 0.12f, 0.16f);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32); rt.Create();
            cam.targetTexture = rt;

            var prefab = Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");
            GameObject MakeUnit(Vector3 pos)
            {
                GameObject go;
                if (prefab != null) go = UnityEngine.Object.Instantiate(prefab);
                else { go = GameObject.CreatePrimitive(PrimitiveType.Capsule); go.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f); }
                go.name = "UnitCap"; go.transform.position = pos;
                if (prefab == null) go.transform.position += Vector3.up * 0.9f;
                return go;
            }

            var cases = new List<Case>
            {
                new Case { Name = "a_five_debuffs", Types = new[] { StatusEffectType.Burn, StatusEffectType.Poison, StatusEffectType.Slow, StatusEffectType.Silence, StatusEffectType.Stun }, CamOffset = new Vector3(0, 3.2f, -9f) },
                new Case { Name = "b_three_mixed_stack", Types = new[] { StatusEffectType.Burn, StatusEffectType.Stop, StatusEffectType.Haste }, Stacks = new[] { 3, 1, 1 }, CamOffset = new Vector3(0, 3.2f, -9f) },
                new Case { Name = "c_four_close", Types = new[] { StatusEffectType.Blind, StatusEffectType.Sleep, StatusEffectType.Petrify, StatusEffectType.Doom }, CamOffset = new Vector3(0, 2.2f, -4.5f), Fov = 30f, LookY = 1.9f },
                new Case { Name = "d_far", Types = new[] { StatusEffectType.Burn, StatusEffectType.Poison, StatusEffectType.Slow }, CamOffset = new Vector3(0, 9f, -22f) },
                new Case { Name = "e_from_behind", Types = new[] { StatusEffectType.Burn, StatusEffectType.Poison, StatusEffectType.Haste }, CamOffset = new Vector3(0, 3f, 8.5f) },
                new Case { Name = "f_stop_vs_haste", Types = new[] { StatusEffectType.Stop, StatusEffectType.Haste, StatusEffectType.Reflect, StatusEffectType.Stun }, CamOffset = new Vector3(0, 2.2f, -4.5f), Fov = 30f, LookY = 1.9f },
            };

            foreach (var c in cases)
            {
                var go = MakeUnit(Vector3.zero);
                var unit = new CombatUnitState { UnitId = "cap", Name = "Cap", BaseMaxHp = 200, CurrentHp = 200 };
                for (int i = 0; i < c.Types.Length; i++)
                {
                    int n = c.Stacks != null ? c.Stacks[i] : 1;
                    for (int k = 0; k < n; k++)
                        unit.Statuses.Add(new ActiveStatusEffect { Type = c.Types[i], RemainingSeconds = 12f - i * 2.5f });
                }
                var ctrl = go.AddComponent<AetherStatusVfx3DController>();
                ctrl.BindUnit(unit);
                var row = ctrl.HeadIconRow;
                if (row == null) throw new Exception("HeadIconRow nulo em " + c.Name);

                camGo.transform.position = c.CamOffset;
                cam.fieldOfView = c.Fov;
                camGo.transform.LookAt(new Vector3(0f, c.LookY, 0f));
                for (int i = 0; i < 40; i++) row.Tick(0.05f);   // 2 s: pop-in terminado, altura da cabeça medida

                cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(dest, c.Name + ".png"), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                Debug.Log($"[StatusHeadIconCapture] {c.Name}: ativos={row.ActiveCount} debuffs={row.ActiveDebuffCount}");
                row.Bind(null);   // OnDestroy não roda em edit mode: limpa os ícones antes
                UnityEngine.Object.DestroyImmediate(go);
            }
            cam.targetTexture = null; rt.Release();
        }
    }
}
