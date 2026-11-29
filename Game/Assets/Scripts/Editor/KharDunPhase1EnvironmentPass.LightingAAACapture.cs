using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    // LUZ AAA · menus, entradas de batchmode e capturas ANTES | DEPOIS (fogueira da nave, tochas da caverna,
    // cristais do Valerius, boss/magma e visão geral de cada zona). Sem -nographics (precisa de GPU/xvfb).
    public static partial class KharDunPhase1EnvironmentPass
    {
        public const string LightingCaptureDirEnvVar = "PD_LIGHTING_CAPTURE_DIR";
        public const string LightingCaptureDefaultDir = "/workspace/games/PlanetExplorer_CONTEXTO/lighting_aaa";

        public static string LightingCaptureRoot
        {
            get
            {
                string env = Environment.GetEnvironmentVariable(LightingCaptureDirEnvVar);
                if (!string.IsNullOrWhiteSpace(env)) return env.Trim();
                return LightingCaptureDefaultDir;
            }
        }

        // ---------------------------------------------------------------------------------
        // MENUS
        // ---------------------------------------------------------------------------------
        [MenuItem("Planet Discover/Khar-Dûn/Luz AAA/Capturas ANTES + Aplicar + Capturas DEPOIS (A, B e C)")]
        public static void LightingCaptureApplyMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            LightingRun(new[] { Cenario.A, Cenario.B, Cenario.C }, true, true, true);
            ReopenFirstScene();
        }

        [MenuItem("Planet Discover/Khar-Dûn/Luz AAA/Só aplicar (A, B e C)")]
        public static void LightingApplyMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            LightingRun(new[] { Cenario.A, Cenario.B, Cenario.C }, false, true, false);
        }

        [MenuItem("Planet Discover/Khar-Dûn/Luz AAA/Só capturar (estado atual, pasta 'atual')")]
        public static void LightingCaptureOnlyMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            LightingCaptureOnly(new[] { Cenario.A, Cenario.B, Cenario.C });
            ReopenFirstScene();
        }

        [MenuItem("Planet Discover/Khar-Dûn/Luz AAA/Aplicar só na cena aberta (sem salvar)")]
        public static void LightingApplyOpenSceneMenu()
        {
            var scene = EditorSceneManager.GetActiveScene();
            Cenario? c = CenarioOfPath(scene.path);
            if (c == null) { Debug.LogWarning("[LuzAAA] a cena aberta não é Khar-Dûn A/B/C: " + scene.path); return; }
            ApplyLightingAAA(c.Value);
        }

        // ---------------------------------------------------------------------------------
        // BATCH (cada um sai com 0 = ok, 1 = erro). Por cena para caber em 900 s no xvfb.
        // ---------------------------------------------------------------------------------
        public static void LightingCaptureApplyBatch() => ExitBatch(LightingRun(new[] { Cenario.A, Cenario.B, Cenario.C }, true, true, true));
        public static void LightingCaptureApplyBatchA() => ExitBatch(LightingRun(new[] { Cenario.A }, true, true, true));
        public static void LightingCaptureApplyBatchB() => ExitBatch(LightingRun(new[] { Cenario.B }, true, true, true));
        public static void LightingCaptureApplyBatchC() => ExitBatch(LightingRun(new[] { Cenario.C }, true, true, true));
        public static void LightingApplyBatch() => ExitBatch(LightingRun(new[] { Cenario.A, Cenario.B, Cenario.C }, false, true, false));
        public static void LightingCaptureOnlyBatch() => ExitBatch(LightingCaptureOnly(new[] { Cenario.A, Cenario.B, Cenario.C }));

        private static Cenario? CenarioOfPath(string path)
        {
            if (path == KharDunCenarioABuilder.ScenePath) return Cenario.A;
            if (path == KharDunCenarioBBuilder.ScenePath) return Cenario.B;
            if (path == KharDunCenarioCBuilder.ScenePath) return Cenario.C;
            return null;
        }

        private static void ReopenFirstScene()
        {
            // As capturas mexem na cena aberta (pico do Valerius, orçamento de luz): reabre do disco para não salvar sujeira.
            if (Application.isBatchMode) return;
            EditorSceneManager.OpenScene(KharDunCenarioABuilder.ScenePath, OpenSceneMode.Single);
        }

        private static bool LightingRun(Cenario[] scenes, bool captureBefore, bool apply, bool captureAfter)
        {
            bool ok = true;
            foreach (var c in scenes)
            {
                string path = ScenePathOf(c);
                try
                {
                    List<LuzShot> shots = null;
                    if (captureBefore)
                    {
                        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                        PrepareForCapture(c);
                        shots = ResolveLuzShots(c);
                        CaptureLuzShots(c, shots, "antes");
                    }
                    if (apply)
                    {
                        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single); // fresco (descarta o que a captura mexeu)
                        ApplyLightingAAA(c);
                        EditorSceneManager.SaveScene(scene, path);
                        AssetDatabase.SaveAssets();
                        Debug.Log($"[LuzAAA] Cenário {c}: aplicado e salvo em {path}.");
                    }
                    if (captureAfter)
                    {
                        if (!apply) EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                        PrepareForCapture(c);
                        if (shots == null) shots = ResolveLuzShots(c);
                        CaptureLuzShots(c, shots, "depois");
                    }
                }
                catch (Exception e)
                {
                    ok = false;
                    Debug.LogError($"[LuzAAA] Falha no Cenário {c}: {e}");
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[LuzAAA] Fim (ok = {ok}). Capturas em: {LightingCaptureRoot}");
            return ok;
        }

        private static bool LightingCaptureOnly(Cenario[] scenes)
        {
            bool ok = true;
            foreach (var c in scenes)
            {
                try
                {
                    EditorSceneManager.OpenScene(ScenePathOf(c), OpenSceneMode.Single);
                    PrepareForCapture(c);
                    CaptureLuzShots(c, ResolveLuzShots(c), "atual");
                }
                catch (Exception e)
                {
                    ok = false;
                    Debug.LogError($"[LuzAAA] Falha capturando Cenário {c}: {e}");
                }
            }
            return ok;
        }

        /// <summary>A: o pico do Valerius é montado em runtime; monta na cena aberta só para a foto (não é salvo).</summary>
        private static void PrepareForCapture(Cenario c)
        {
            if (c == Cenario.A)
            {
                try { ValeriusMeditationHill.Ensure(); }
                catch (Exception e) { Debug.LogWarning("[LuzAAA] pico do Valerius não montou para a captura: " + e.Message); }
            }
            Physics.SyncTransforms();
        }

        // ---------------------------------------------------------------------------------
        // ENQUADRAMENTOS
        // ---------------------------------------------------------------------------------
        private sealed class LuzShot
        {
            public string Name;
            public Vector3 Focus;
            public float Yaw = -35f;
            public float Pitch = 38f;
            public float Dist = 24f;
            public bool NoFog;
        }

        private static Vector3? FindPos(params string[] names)
        {
            foreach (var n in names)
            {
                var go = GameObject.Find(n);
                if (go != null) return go.transform.position;
            }
            return null;
        }

        /// <summary>
        /// Chão no ponto: raio de cima para baixo (parede/teto ficam no layer Ignore Raycast e não contam).
        /// <paramref name="fromAbove"/> = quanto acima do ponto o raio começa (luz no ar: 1 m; ponto do grid: 6 m, dunas).
        /// </summary>
        private static Vector3 GroundUnder(Vector3 p, float fromAbove)
        {
            var hits = Physics.RaycastAll(new Vector3(p.x, p.y + fromAbove, p.z), Vector3.down, fromAbove + 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            foreach (var h in hits)
            {
                if (h.normal.y < 0.45f) continue;
                if (h.point.y > best) best = h.point.y;
            }
            if (best > float.MinValue) p.y = best;
            return p;
        }

        private static void AddShot(List<LuzShot> list, string name, Vector3? pos, Vector3 fallback, float dist, float pitch = 36f, float yaw = -35f, bool lowered = false)
        {
            Vector3 p = pos ?? fallback;
            if (pos == null) p = GroundUnder(p, 6f);
            else if (lowered) p = GroundUnder(p, 1f);
            list.Add(new LuzShot { Name = name, Focus = p, Dist = dist, Pitch = pitch, Yaw = yaw });
        }

        private static List<LuzShot> ResolveLuzShots(Cenario c)
        {
            var ctx = SceneCtx.Create(c);
            var s = new List<LuzShot>();
            switch (c)
            {
                case Cenario.A:
                {
                    Vector3 nave = ctx.WorldPos(11, 21);
                    AddShot(s, "A_1_fogueira_nave", FindPos("ZA_Fogo_Nave_0", "ZA_Fogo_Nave_1", "ZA_Nave_Queda"), nave, 13f, 34f);
                    AddShot(s, "A_2_fogueira_acampamento", FindPos("ZA_Fogueira_Acampamento", "EnvF1_Fogueira_Acampamento"), ctx.HearthSocketPos, 11f, 34f);
                    Vector3 vale = ctx.WorldPos(66, 27);
                    AddShot(s, "A_3_cristais_valerius", FindPos("ZA_Cristal_0", "ZA_Cristais_EntradaCaverna"), vale, 11f, 30f);
                    AddShot(s, "A_4_cristais_valerius_aberta", FindPos("ZA_Cristal_1", "NPC_ValeriusKorr_Leste"), vale, 26f, 36f);
                    AddShot(s, "A_5_visao_nave", null, ctx.WorldPos(11, 21), 40f, 38f);
                    AddShot(s, "A_6_visao_trilhas", null, ctx.WorldPos(36, 22), 40f, 38f);
                    AddShot(s, "A_7_visao_entrada_caverna", null, ctx.WorldPos(63, 13), 40f, 38f, 45f);
                    break;
                }
                case Cenario.B:
                {
                    Vector3 mid = ctx.WorldPos(30, 15);
                    AddShot(s, "B_1_tochas_anel", FindPos("Light_CavernRing_01", "Light_CavernRing_03"), mid, 13f, 36f, -35f, true);
                    AddShot(s, "B_2_tochas_escada", FindPos("Light_EntryStairs"), ctx.WorldPos(40, 15), 13f, 36f, -35f, true);
                    AddShot(s, "B_3_cristais", FindPos("Light_FloatingCrystal_Main"), mid, 18f, 38f, -35f, true);
                    AddShot(s, "B_4_visao_entrada", null, ctx.WorldPos(40, 15), 28f, 38f);
                    AddShot(s, "B_5_visao_geral", null, mid, 46f, 48f);
                    break;
                }
                default:
                {
                    AddShot(s, "C_1_tochas_loop", FindPos("Light_Loop_01", "Light_Loop_03"), ctx.WorldPos(33, 13), 13f, 36f, -35f, true);
                    AddShot(s, "C_2_tochas_loop", FindPos("Light_Loop_03", "Light_Loop_06"), ctx.WorldPos(28, 22), 13f, 36f, -35f, true);
                    AddShot(s, "C_3_boss_magma", null, ctx.WorldPos(8, 22), 26f, 38f, -52f);
                    AddShot(s, "C_4_boss_magma_perto", FindPos("Light_MagmaRift_Glow"), ctx.WorldPos(6, 22), 14f, 40f, -52f, true);
                    AddShot(s, "C_5_visao_cidade_koor", null, ctx.WorldPos(37, 32), 30f, 38f);
                    AddShot(s, "C_6_visao_geral", null, ctx.WorldPos(40, 20), 52f, 50f);
                    break;
                }
            }
            return s;
        }

        // ---------------------------------------------------------------------------------
        // CAPTURA
        // ---------------------------------------------------------------------------------
        private static void CaptureLuzShots(Cenario c, List<LuzShot> shots, string phase)
        {
            string dir = Path.Combine(LightingCaptureRoot, phase);
            Directory.CreateDirectory(dir);

            Camera cam = Camera.main;
            if (cam == null) cam = UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (cam == null) throw new InvalidOperationException("sem câmera na cena " + c);

            Vector3 oldPos = cam.transform.position;
            Quaternion oldRot = cam.transform.rotation;
            float oldFar = cam.farClipPlane;
            var atmo = UnityEngine.Object.FindFirstObjectByType<KharDunZoneAtmosphere>();
            var director = UnityEngine.Object.FindFirstObjectByType<KharDunLightingDirector>();

            // Partículas (fogo, faíscas, glow) não simulam no editor parado: avança alguns segundos.
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (ps.transform.parent != null && ps.transform.parent.GetComponent<ParticleSystem>() != null) continue;
                ps.Simulate(6f, true, true, false);
            }

            try
            {
                foreach (var shot in shots)
                {
                    Quaternion rot = Quaternion.Euler(shot.Pitch, shot.Yaw, 0f);
                    cam.transform.rotation = rot;
                    cam.transform.position = shot.Focus + Vector3.up * 1.0f - rot * Vector3.forward * shot.Dist;
                    cam.farClipPlane = Mathf.Max(oldFar, 600f);
                    if (atmo != null) atmo.ApplyAt(shot.Focus);
                    if (director != null) director.ApplyAt(shot.Focus);
                    bool fogWas = RenderSettings.fog;
                    if (shot.NoFog) RenderSettings.fog = false;
                    var budget = EmulateLightBudget(shot.Focus);
                    var hidden = EmulateOccluderFader(cam, shot.Focus);
                    foreach (var veg in UnityEngine.Object.FindObjectsByType<KharDunZoneAVegetation>(FindObjectsSortMode.None)) veg.Draw(cam);
                    try { RenderToPng(cam, Path.Combine(dir, shot.Name + ".png")); }
                    finally
                    {
                        RestoreOccluders(hidden);
                        RestoreLightBudget(budget);
                        RenderSettings.fog = fogWas;
                    }
                }
            }
            finally
            {
                cam.transform.SetPositionAndRotation(oldPos, oldRot);
                cam.farClipPlane = oldFar;
            }
            Debug.Log($"[LuzAAA] Cenário {c}: {shots.Count} capturas '{phase}' em {dir}");
        }

        /// <summary>Mesmo orçamento do jogo (KharDunEnvLight só roda em Play): liga as N mais perto do foco e dá sombra à fonte permitida mais perto.</summary>
        private static List<(Light l, bool enabled, LightShadows shadows)> EmulateLightBudget(Vector3 focus)
        {
            var saved = new List<(Light, bool, LightShadows)>();
            var envs = UnityEngine.Object.FindObjectsByType<KharDunEnvLight>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var inputs = new List<KharDunLightingProfile.BudgetInput>(envs.Length);
            foreach (var e in envs)
            {
                inputs.Add(new KharDunLightingProfile.BudgetInput
                {
                    Distance = (e.transform.position - focus).magnitude,
                    Priority = e.Priority,
                    CullDistance = e.CullDistance,
                    AllowShadows = e.AllowShadows,
                    ShadowDistance = e.ShadowDistance
                });
            }
            var active = new bool[envs.Length];
            var shadow = new bool[envs.Length];
            KharDunLightingProfile.SelectBudget(inputs, KharDunEnvLight.MaxActiveDesktop, KharDunLightingProfile.MaxShadowedDesktop, active, shadow);
            for (int i = 0; i < envs.Length; i++)
            {
                var l = envs[i].GetComponent<Light>();
                if (l == null) continue;
                saved.Add((l, l.enabled, l.shadows));
                l.enabled = active[i];
                if (envs[i].AllowShadows) l.shadows = active[i] && shadow[i] ? LightShadows.Soft : LightShadows.None;
            }
            return saved;
        }

        private static void RestoreLightBudget(List<(Light l, bool enabled, LightShadows shadows)> saved)
        {
            foreach (var s in saved)
            {
                if (s.l == null) continue;
                s.l.enabled = s.enabled;
                s.l.shadows = s.shadows;
            }
        }
    }
}
