using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Presentation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.EditorTools
{
    // Capturas de QA do passe de fontes de luz (fogo, cristal, lanterna, magma) + auditoria de "luz poluída".
    // A cena NÃO é salva aqui (o pico do Valerius é montado só para fotografar).
    public static partial class KharDunPhase1EnvironmentPass
    {
        public const string LightsCaptureDirEnvVar = "PD_LIGHTS_CAPTURE_DIR";

        private static string LightsCaptureRoot
        {
            get
            {
                string env = Environment.GetEnvironmentVariable(LightsCaptureDirEnvVar);
                if (!string.IsNullOrWhiteSpace(env)) return env.Trim();
                return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Captures_LightsPass"));
            }
        }

        /// <summary>Batch: captura os planos do passe de luzes (fase em PD_LIGHTS_PHASE, padrão "atual") e grava a auditoria.</summary>
        public static void LightSourcesCaptureBatch()
        {
            string phase = Environment.GetEnvironmentVariable("PD_LIGHTS_PHASE");
            if (string.IsNullOrWhiteSpace(phase)) phase = "atual";
            ExitBatch(LightSourcesCapture(phase.Trim()));
        }

        private struct LightShot
        {
            public string Name;
            public Vector3 Focus;
            public float Pitch, Yaw, Dist;
            public LightShot(string n, Vector3 f, float pitch, float yaw, float dist) { Name = n; Focus = f; Pitch = pitch; Yaw = yaw; Dist = dist; }
        }

        private static bool LightSourcesCapture(string phase)
        {
            bool ok = true;
            string dir = Path.Combine(LightsCaptureRoot, phase);
            Directory.CreateDirectory(dir);
            var audit = new StringBuilder();
            foreach (Cenario c in new[] { Cenario.A, Cenario.B, Cenario.C })
            {
                try
                {
                    EditorSceneManager.OpenScene(ScenePathOf(c), OpenSceneMode.Single);
                    if (c == Cenario.A) ValeriusMeditationHill.Ensure();
                    Physics.SyncTransforms();
                    var ctx = SceneCtx.Create(c);
                    AuditLights(c, audit);
                    CaptureLightShots(ctx, LightShotsFor(ctx), dir);
                }
                catch (Exception e)
                {
                    ok = false;
                    Debug.LogError($"[Luzes] Falha capturando Cenário {c}: {e}");
                    audit.AppendLine($"ERRO {c}: {e.Message}");
                }
            }
            File.WriteAllText(Path.Combine(dir, "auditoria_luzes.txt"), audit.ToString());
            Debug.Log($"[Luzes] capturas '{phase}' em {dir}");
            return ok;
        }

        private static Vector3 Centroid(string prefix, Vector3 fallback)
        {
            Vector3 sum = Vector3.zero; int n = 0;
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!t.name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                sum += t.position; n++;
            }
            return n > 0 ? sum / n : fallback;
        }

        private static Vector3 FirstPos(Vector3 fallback, params string[] names)
        {
            foreach (var nm in names)
            {
                var go = GameObject.Find(nm);
                if (go != null) return go.transform.position;
            }
            return fallback;
        }

        private static List<LightShot> LightShotsFor(SceneCtx ctx)
        {
            var list = new List<LightShot>();
            switch (ctx.Kind)
            {
                case Cenario.A:
                {
                    Vector3 fires = Centroid("ZA_Fogo_Nave_", ctx.DefaultFocus);
                    list.Add(new LightShot("A1_fogos_nave", fires, 38f, -35f, 20f));
                    Vector3 bonfire = FirstPos(fires, "ZA_Fogueira_Acampamento", "ZA_Fogo_Nave_0");
                    list.Add(new LightShot("A2_closeup_fogueira", bonfire + Vector3.up * 0.2f, 30f, -35f, 6.5f));
                    Vector3 crystals = Centroid("ZA_Cristal_", ctx.ArchPos);
                    Vector3 seat = ValeriusMeditationHill.CellCenter(66, 27, ValeriusMeditationHill.PlateauY);
                    Vector3 mid = Vector3.Lerp(crystals, new Vector3(seat.x, crystals.y, seat.z), 0.35f);
                    list.Add(new LightShot("A3_cristais_valerius", mid, 40f, -35f, 26f));
                    Vector3 c0 = FirstPos(crystals, "ZA_Cristal_0");
                    list.Add(new LightShot("A4_closeup_cristal", c0 + Vector3.up * 0.9f, 26f, -35f, 5.5f));
                    break;
                }
                case Cenario.B:
                {
                    Vector3 pillars = Centroid("Light_Socket_PuzzlePillar_", ctx.WorldPos(21, 15));
                    pillars.y = ctx.WorldPos(21, 15).y;
                    list.Add(new LightShot("B1_caverna_pilares", pillars, 40f, -35f, 28f));
                    list.Add(new LightShot("B2_caverna_entrada", ctx.WorldPos(40, 15), 38f, -35f, 24f));
                    Vector3 fc = FirstPos(pillars, "Light_FloatingCrystal_Main");
                    list.Add(new LightShot("B3_closeup_cristal_flutuante", fc + Vector3.down * 0.8f, 28f, -35f, 8f));
                    break;
                }
                default:
                {
                    list.Add(new LightShot("C1_5d_cidade_do_koor", ctx.WorldPos(37, 32), 38f, -35f, 22f));
                    list.Add(new LightShot("C2_5f_boss_magma", ctx.WorldPos(8, 22), 52f, -52f, 26f));
                    list.Add(new LightShot("C3_5e_corredor", ctx.WorldPos(28, 17), 38f, -35f, 24f));
                    Vector3 br = FirstPos(ctx.BrazierPos, "EnvF1_Braseiro_CidadeDoKoor");
                    list.Add(new LightShot("C4_closeup_braseiro_koor", br + Vector3.up * 0.3f, 30f, -35f, 6.5f));
                    break;
                }
            }
            return list;
        }

        private static void CaptureLightShots(SceneCtx ctx, List<LightShot> shots, string dir)
        {
            Camera cam = Camera.main;
            if (cam == null) cam = UnityEngine.Object.FindFirstObjectByType<Camera>();
            GameObject tempCamGo = null;
            if (cam == null)
            {
                tempCamGo = new GameObject("Luzes_TempCaptureCamera");
                cam = tempCamGo.AddComponent<Camera>();
                cam.fieldOfView = 40f;
                tempCamGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            }
            var atmo = UnityEngine.Object.FindFirstObjectByType<KharDunZoneAtmosphere>();
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (ps.transform.parent != null && ps.transform.parent.GetComponent<ParticleSystem>() != null) continue;
                ps.Simulate(6f, true, true, false);
            }
            float oldFar = cam.farClipPlane;
            try
            {
                foreach (var s in shots)
                {
                    Quaternion rot = Quaternion.Euler(s.Pitch, s.Yaw, 0f);
                    cam.transform.rotation = rot;
                    cam.transform.position = s.Focus + Vector3.up * 1.0f - rot * Vector3.forward * s.Dist;
                    cam.farClipPlane = Mathf.Max(oldFar, 420f);
                    if (atmo != null) atmo.ApplyAt(s.Focus);
                    foreach (var veg in UnityEngine.Object.FindObjectsByType<KharDunZoneAVegetation>(FindObjectsSortMode.None)) veg.Draw(cam);
                    var hidden = EmulateOccluderFader(cam, s.Focus);
                    try { RenderToPng(cam, Path.Combine(dir, s.Name + ".png")); }
                    finally { RestoreOccluders(hidden); }
                }
            }
            finally
            {
                cam.farClipPlane = oldFar;
                if (tempCamGo != null) UnityEngine.Object.DestroyImmediate(tempCamGo);
            }
        }

        /// <summary>Lista as luzes da cena, ambiente, bloom e materiais com emissão alta (procura de "luz poluída").</summary>
        private static void AuditLights(Cenario c, StringBuilder sb)
        {
            sb.AppendLine($"===== Cenário {c} =====");
            sb.AppendLine($"ambiente: mode={RenderSettings.ambientMode} sky={RenderSettings.ambientSkyColor} eq={RenderSettings.ambientEquatorColor} gnd={RenderSettings.ambientGroundColor} flat={RenderSettings.ambientLight} int={RenderSettings.ambientIntensity:F2}");
            sb.AppendLine($"neblina: {RenderSettings.fog} {RenderSettings.fogMode} dens={RenderSettings.fogDensity:F4} cor={RenderSettings.fogColor}");
            foreach (var v in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var prof = v.sharedProfile;
                if (prof == null) continue;
                string bl = prof.TryGet(out Bloom b) ? $"bloom on={b.active} thr={b.threshold.value:F2} int={b.intensity.value:F2} scat={b.scatter.value:F2}" : "sem bloom";
                string ca = prof.TryGet(out ColorAdjustments cadj) ? $" exposure={cadj.postExposure.value:F2}" : "";
                sb.AppendLine($"volume {v.name} global={v.isGlobal} w={v.weight:F2} perfil={prof.name}: {bl}{ca}");
            }
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int pts = 0, shadowed = 0; float sumI = 0f;
            foreach (var l in lights)
            {
                if (!l.enabled) continue;
                if (l.type != LightType.Directional) { pts++; sumI += l.intensity; if (l.shadows != LightShadows.None) shadowed++; }
                var el = l.GetComponent<KharDunEnvLight>();
                sb.AppendLine($"  {l.type,-11} {l.name,-40} I={l.intensity,5:F2} R={l.range,5:F1} sh={l.shadows} cor=({l.color.r:F2},{l.color.g:F2},{l.color.b:F2}) pos={l.transform.position} {(el != null ? el.LightMode.ToString() : "-")}");
            }
            sb.AppendLine($"pontuais/spots ativas: {pts} (com sombra {shadowed}), soma de intensidade {sumI:F1}");
            // sobreposição: pares de pontuais com esferas que se cruzam muito
            int overlaps = 0;
            for (int i = 0; i < lights.Length; i++)
            for (int j = i + 1; j < lights.Length; j++)
            {
                var a = lights[i]; var b2 = lights[j];
                if (a.type != LightType.Point || b2.type != LightType.Point || !a.enabled || !b2.enabled) continue;
                float d = Vector3.Distance(a.transform.position, b2.transform.position);
                if (d < 0.35f * (a.range + b2.range)) { overlaps++; sb.AppendLine($"  sobreposição forte: {a.name} x {b2.name} d={d:F1}"); }
            }
            sb.AppendLine($"sobreposições fortes: {overlaps}");
            var seen = new HashSet<Material>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            foreach (var m in r.sharedMaterials)
            {
                if (m == null || !seen.Add(m) || !m.HasProperty("_EmissionColor") || !m.IsKeywordEnabled("_EMISSION")) continue;
                Color e = m.GetColor("_EmissionColor");
                float mx = Mathf.Max(e.r, Mathf.Max(e.g, e.b));
                if (mx > 1.5f) sb.AppendLine($"  emissão alta: {m.name} max={mx:F2} ({r.name})");
            }
        }
    }
}
