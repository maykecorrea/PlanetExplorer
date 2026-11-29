using System;
using System.IO;
using System.Text;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// fix/monster-attack-speed: quadros do golpe do Batedor Fraco em TEMPO DE JOGO (a cada 0,1 s), com o tempo
    /// antigo (impacto 0,45 s, playback mín. 0,7x, ciclo 2,1 + 0,45 s) e o novo (MonsterAttackRules).
    /// Saída: $PD_MONATK_OUT/{antes,depois}/f_XX.png + timing.csv (o impacto é marcado no CSV).
    /// </summary>
    public static class MonsterAttackTimingCapture
    {
        private const string Clip = "Standing Melee Attack Downward";
        private const string Idle = "MONSTROPARADO";
        private const float Step = 0.1f;
        private const float Span = 2.6f;
        private const int Size = 360;

        public static void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("PD_MONATK_OUT");
            if (string.IsNullOrEmpty(outDir)) outDir = Path.Combine(Application.dataPath, "..", "VerifyOut", "monstros_ataque");
            int code = 0;
            GameObject go = null, cam = null, light = null;
            RenderTexture rt = null;
            try
            {
                var prefab = Resources.Load<GameObject>("Models/KharDun/khardun_scout_weak");
                var atk = HeroAnimationController.LoadClipByResourceName(Clip);
                var idle = HeroAnimationController.LoadClipByResourceName(Idle);
                if (prefab == null || atk == null) throw new Exception($"faltou asset: prefab={prefab != null} atk={atk != null}");
                go = UnityEngine.Object.Instantiate(prefab);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
                KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(go, "Models/KharDun/khardun_scout_weak");
                HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(go.transform, out Bounds b);
                float h = Mathf.Max(1.2f, b.size.y);

                var c = new GameObject("MonAtkCam").AddComponent<Camera>();
                cam = c.gameObject;
                c.fieldOfView = 30f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.55f, 0.47f, 0.36f);
                rt = new RenderTexture(Size, Size, 24); c.targetTexture = rt;
                var l = new GameObject("MonAtkLight").AddComponent<Light>(); light = l.gameObject;
                l.type = LightType.Directional; l.intensity = 1.3f; l.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
                Vector3 center = new Vector3(0f, h * 0.55f, 0f);
                c.transform.position = center + new Vector3(h * 1.9f, h * 0.5f, h * 1.2f);
                c.transform.LookAt(center);

                var oldInfo = HeroAnimationController.ComputeTimedAction(Clip, atk, MonsterAttackRules.LegacyImpactSeconds, 0.7f, 2.0f, 1.0f);
                var newInfo = HeroAnimationController.ComputeTimedAction(Clip, atk, MonsterAttackRules.RegularImpactSeconds,
                    MonsterAttackRules.MinAttackPlayback, MonsterAttackRules.MaxAttackPlayback, MonsterAttackRules.MaxAttackActionSeconds);
                Render(go, c, rt, atk, idle, oldInfo, MonsterAttackRules.LegacyCycleSeconds, Path.Combine(outDir, "antes"));
                Render(go, c, rt, atk, idle, newInfo, MonsterAttackRules.RegularAttackIntervalSeconds, Path.Combine(outDir, "depois"));
                File.WriteAllText(Path.Combine(outDir, "resumo.txt"),
                    $"antes: playback={oldInfo.Playback:F3} impacto={oldInfo.ImpactSeconds:F3}s acao={oldInfo.DurationSeconds:F3}s ciclo={MonsterAttackRules.LegacyCycleSeconds:F2}s\n" +
                    $"depois: playback={newInfo.Playback:F3} impacto={newInfo.ImpactSeconds:F3}s acao={newInfo.DurationSeconds:F3}s ciclo={MonsterAttackRules.RegularAttackIntervalSeconds:F2}s\n");
                Debug.Log("[MonAtk] OK " + outDir);
            }
            catch (Exception ex) { Debug.LogException(ex); code = 1; }
            finally
            {
                if (go) UnityEngine.Object.DestroyImmediate(go);
                if (cam) UnityEngine.Object.DestroyImmediate(cam);
                if (light) UnityEngine.Object.DestroyImmediate(light);
                if (rt) rt.Release();
            }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        private static void Render(GameObject go, Camera cam, RenderTexture rt, AnimationClip atk, AnimationClip idle,
            HeroAnimationController.TimedActionInfo info, float cycle, string dir)
        {
            Directory.CreateDirectory(dir);
            var csv = new StringBuilder("frame,t_jogo,estado,t_clip,impacto\n");
            int n = Mathf.RoundToInt(Span / Step);
            float start = info.StartNormalized * atk.length;
            for (int i = 0; i <= n; i++)
            {
                float t = i * Step;
                float phase = t % cycle;
                bool attacking = phase < info.DurationSeconds;
                bool impact = attacking && Mathf.Abs(phase - info.ImpactSeconds) < Step * 0.5f;
                float clipT;
                if (attacking) { clipT = start + phase * info.Playback; atk.SampleAnimation(go, clipT); }
                else { clipT = idle != null ? t % idle.length : 0f; if (idle != null) idle.SampleAnimation(go, clipT); else atk.SampleAnimation(go, 0f); }
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(Size, Size, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(dir, $"f_{i:00}.png"), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                RenderTexture.active = null;
                csv.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1:F2},{2},{3:F3},{4}",
                    i, t, attacking ? "golpe" : "parado", clipT, impact ? 1 : 0));
            }
            File.WriteAllText(Path.Combine(dir, "timing.csv"), csv.ToString());
        }
    }
}
