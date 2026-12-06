using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Sonda + capturas offscreen da "Nave Viva" (reator, holomapa, checkpoint, tripulação).
    /// Batch: -executeMethod PlanetDiscover.Editor.ShipAliveFxCaptureHarness.ProbeBatch | CaptureBatch
    /// Env: PD_FX_OUT (default /var/tmp/fx_alive_caps), PD_FX_TAG (before/after), PD_FX_FRAMES (default 1).
    /// </summary>
    public static class ShipAliveFxCaptureHarness
    {
        private static string Out()
        {
            string o = Environment.GetEnvironmentVariable("PD_FX_OUT");
            if (string.IsNullOrEmpty(o)) o = "/var/tmp/fx_alive_caps";
            Directory.CreateDirectory(o);
            return o;
        }

        private static string Tag()
        {
            string t = Environment.GetEnvironmentVariable("PD_FX_TAG");
            return string.IsNullOrEmpty(t) ? "cap" : t;
        }

        private static MotherShipInteriorRuntimeController Boot()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Scene_MotherShip_Base.unity", OpenSceneMode.Single);
            var ctrl = UnityEngine.Object.FindFirstObjectByType<MotherShipInteriorRuntimeController>();
            if (ctrl == null) ctrl = new GameObject("FxCaptureCtrl").AddComponent<MotherShipInteriorRuntimeController>();
            var m = typeof(MotherShipInteriorRuntimeController).GetMethod("EnsureRoomsAndPropsBootstrapped", BindingFlags.NonPublic | BindingFlags.Instance);
            m.Invoke(ctrl, null);
            return ctrl;
        }

        public static void ProbeBatch()
        {
            var log = new StringBuilder();
            try
            {
                var ctrl = Boot();
                foreach (var anchorName in new[] { "Anchor_ReactorCore", "Anchor_ShipCheckpoint", "Anchor_StarMapHolo", "Anchor_HelmConsole", "Anchor_FixedCamera", "Anchor_FixedCameraTarget", "Anchor_HeroSpawn", "Anchor_Elevator", "Anchor_Cabins", "Anchor_KitchenCounter", "Anchor_DiningTable" })
                    foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (t.name == anchorName) log.AppendLine($"ANCHOR {t.name} root={t.root.name} pos={t.position:F2} rot={t.eulerAngles:F1}");

                foreach (var cp in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (!cp.name.Contains("Checkpoint")) continue;
                    var b = Bounds(cp.gameObject);
                    log.AppendLine($"CP {Path(cp)} pos={cp.position:F3} rot={cp.eulerAngles:F1} lrot={cp.localEulerAngles:F1} scale={cp.localScale:F3} bounds c={b.center:F2} s={b.size:F2} comps={Comps(cp.gameObject)}");
                }

                foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var b = r.bounds;
                    string mats = "";
                    foreach (var mm in r.sharedMaterials) mats += (mm != null ? mm.name + (mm.IsKeywordEnabled("_EMISSION") ? "*E" : "") + (mm.renderQueue >= 3000 ? "*T" : "") : "null") + ",";
                    log.AppendLine($"R {Path(r.transform)} c={b.center:F2} s={b.size:F2} mats={mats}");
                }
                log.AppendLine($"cams d1={ctrl.Deck1CameraPos?.position} t={ctrl.Deck1CameraTarget?.position} fov={ctrl.Deck1Fov}");
                log.AppendLine($"cams d2={ctrl.Deck2CameraPos?.position} t={ctrl.Deck2CameraTarget?.position} fov={ctrl.Deck2Fov}");
                log.AppendLine($"cams d3={ctrl.Deck3CameraPos?.position} t={ctrl.Deck3CameraTarget?.position} fov={ctrl.Deck3Fov}");
                foreach (var v in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
                    log.AppendLine($"VOLUME {v.name} global={v.isGlobal} profile={(v.sharedProfile != null ? v.sharedProfile.name : "null")}");
                log.AppendLine("QUALITY " + QualitySettings.names.Length + " cur=" + QualitySettings.GetQualityLevel() + " " + string.Join("|", QualitySettings.names));
            }
            catch (Exception ex) { log.AppendLine("FAIL " + ex); }
            File.WriteAllText(System.IO.Path.Combine(Out(), "probe.txt"), log.ToString());
            EditorApplication.Exit(0);
        }

        private static string Comps(GameObject go)
        {
            var s = "";
            foreach (var c in go.GetComponentsInChildren<Component>(true)) if (!(c is Transform)) s += c.GetType().Name + ";";
            return s;
        }

        private static string Path(Transform t)
        {
            string p = t.name;
            int depth = 0;
            while (t.parent != null && depth++ < 3) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }

        private struct View { public string Name; public Vector3 Pos; public Vector3 Tgt; public float Fov; public bool Ortho; public float Size; public bool Seq; }

        public static void CaptureBatch()
        {
            var log = new StringBuilder();
            try
            {
                var ctrl = Boot();
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.26f, 0.28f, 0.34f);
                HD2DEnvironmentController.HarmonizeActiveSceneVolumes(false);
                int frames = 1;
                int.TryParse(Environment.GetEnvironmentVariable("PD_FX_FRAMES") ?? "1", out frames);
                frames = Mathf.Clamp(frames, 1, 24);
                string only = Environment.GetEnvironmentVariable("PD_FX_ONLY") ?? "";
                var passes = Tag() == "both" ? new[] { "before", "after" } : new[] { Tag() };
                foreach (var pass in passes)
                {
                    bool fx = pass != "before";
                    if (fx)
                    {
                        var res = PlanetDiscover.Presentation.ShipAlive.MotherShipAliveFx.InstallForCapture(ctrl);
                        log.AppendLine("FX installed:\n" + res);
                    }
                    LogCheckpoint(log, pass);
                    foreach (var v in BuildViews(ctrl))
                    {
                        if (only.Length > 0 && !only.Contains(v.Name.Split('_')[0])) continue;
                        int n = (v.Seq && fx) ? frames : 1;
                        for (int i = 0; i < n; i++)
                        {
                            float t = 1.0f + i * 0.1f;
                            if (fx) PlanetDiscover.Presentation.ShipAlive.MotherShipAliveFx.SetCaptureTime(t);
                            string suffix = n > 1 ? $"_f{i:D2}" : "";
                            string path = System.IO.Path.Combine(Out(), $"{v.Name}_{pass}{suffix}.png");
                            string hist = Render(v.Pos, v.Tgt, v.Fov, path, v.Ortho ? 1200 : 1600, v.Ortho ? 1200 : 900, v.Ortho, v.Size);
                            if (fx && (v.Name == "holo_close" || v.Name == "deck1_gamecam" || v.Name == "reactor_close") && (n == 1 || i == 2))
                                log.AppendLine($"HIST {v.Name}_{pass}{suffix} {hist}");
                        }
                    }
                }
            }
            catch (Exception ex) { log.AppendLine("FAIL " + ex); }
            File.WriteAllText(System.IO.Path.Combine(Out(), $"capture_{Tag()}.log.txt"), log.ToString());
            EditorApplication.Exit(0);
        }

        private static void LogCheckpoint(StringBuilder log, string pass)
        {
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name.EndsWith("ShipCheckpoint_Model3D"))
                {
                    var b = Bounds(t.gameObject);
                    log.AppendLine($"CHECKPOINT[{pass}] rot={t.eulerAngles:F1} c={b.center:F3} s={b.size:F3} minY={b.min.y:F3}");
                }
        }

        private static List<View> BuildViews(MotherShipInteriorRuntimeController ctrl)
        {
            var views = new List<View>
            {
                new View { Name = "deck2_gamecam", Pos = ctrl.Deck2CameraPos.position, Tgt = ctrl.Deck2CameraTarget.position, Fov = ctrl.Deck2Fov, Seq = true },
                new View { Name = "reactor_close", Pos = new Vector3(1.9f, 2.0f, 7.6f), Tgt = new Vector3(0.22f, 2.6f, 1.37f), Fov = 48f, Seq = true },
                new View { Name = "checkpoint_close", Pos = new Vector3(1.6f, 1.5f, 15.2f), Tgt = new Vector3(0f, 0.6f, 12.5f), Fov = 40f },
                new View { Name = "deck1_gamecam", Pos = ctrl.Deck1CameraPos.position, Tgt = ctrl.Deck1CameraTarget.position, Fov = ctrl.Deck1Fov, Seq = true },
                new View { Name = "holo_close", Pos = new Vector3(-31.25f, 2.45f, 5.35f), Tgt = new Vector3(-32.82f, 2.10f, 1.08f), Fov = 40f, Seq = true },
                new View { Name = "helm_close", Pos = new Vector3(-31.4f, 2.0f, 1.6f), Tgt = new Vector3(-29.3f, 1.4f, -1.6f), Fov = 50f },
                new View { Name = "deck3_gamecam", Pos = ctrl.Deck3CameraPos.position, Tgt = ctrl.Deck3CameraTarget.position, Fov = ctrl.Deck3Fov },
                new View { Name = "deck1_top", Pos = new Vector3(-32f, 2.6f, 0f), Tgt = new Vector3(-32f, 0f, 0f), Ortho = true, Size = 9f },
                new View { Name = "deck2_top", Pos = new Vector3(0.2f, 2.6f, 7.2f), Tgt = new Vector3(0.2f, 0f, 7.2f), Ortho = true, Size = 9f },
                new View { Name = "deck3_top", Pos = new Vector3(32f, 2.6f, -1f), Tgt = new Vector3(32f, 0f, -1f), Ortho = true, Size = 12f },
            };
            foreach (var s in PlanetDiscover.Presentation.ShipAlive.MotherShipCrewStationCatalog.All())
            {
                var go = GameObject.Find("Crew_" + s.MemberId);
                if (go == null) continue;
                var p = go.transform.position;
                views.Add(new View { Name = "crew_" + s.MemberId, Pos = CrewCameraPos(s.Deck, go.transform), Tgt = p + Vector3.up * 0.95f, Fov = 50f });
            }
            return views;
        }

        /// <summary>Câmera de retrato do tripulante: procura um ponto DENTRO do deck (máscara de caminhada) mais perto da frente do ator.</summary>
        private static Vector3 CrewCameraPos(PlanetDiscover.Core.World.MotherShipDeckLevel deck, Transform actor)
        {
            var nav = PlanetDiscover.Core.World.MotherShipInteriorGridData.GetNavBounds(deck);
            Vector3 p = actor.position;
            float[] angles = { 20f, -20f, 45f, -45f, 70f, -70f, 100f, -100f, 135f, -135f, 180f };
            float[] dists = { 2.4f, 1.9f, 1.5f };
            foreach (float d in dists)
                foreach (float a in angles)
                {
                    Vector3 dir = Quaternion.Euler(0f, a, 0f) * actor.forward;
                    Vector3 c = p + dir * d;
                    // o ponto da câmera e o meio do caminho até o ator precisam estar dentro do deck
                    Vector3 mid = p + dir * (d * 0.5f);
                    if (deck == PlanetDiscover.Core.World.MotherShipDeckLevel.Level2_EngineRoom && new Vector2(c.x - 0.22f, c.z - 1.37f).magnitude < 1.55f) continue; // não atrás do vidro do reator
                    if (nav != null && nav.IsWorldPointWalkable(c.x, c.z, out _, 0.15f) && nav.IsWorldPointWalkable(mid.x, mid.z, out _, 0.05f))
                        return c + Vector3.up * 1.45f;
                }
            // 2ª passada: ignora o meio do caminho (apenas fora do vidro do reator e dentro do deck)
            foreach (float d in new[] { 2.6f, 2.0f, 1.6f })
                foreach (float a in angles)
                {
                    Vector3 c = p + Quaternion.Euler(0f, a, 0f) * actor.forward * d;
                    if (deck == PlanetDiscover.Core.World.MotherShipDeckLevel.Level2_EngineRoom && new Vector2(c.x - 0.22f, c.z - 1.37f).magnitude < 1.6f) continue;
                    if (nav != null && nav.IsWorldPointWalkable(c.x, c.z, out _, 0.05f)) return c + Vector3.up * 1.6f;
                }
            return p + actor.forward * 2.0f + Vector3.up * 1.5f;
        }

        public static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        public static string Render(Vector3 pos, Vector3 target, float fov, string path, int w, int h, bool ortho = false, float orthoSize = 5f)
        {
            var camGo = new GameObject("FxCaptureCam");
            var cam = camGo.AddComponent<Camera>();
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            cam.allowHDR = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.04f, 0.08f, 1f);
            cam.transform.position = pos;
            cam.transform.LookAt(target, ortho ? Vector3.forward : Vector3.up);
            cam.orthographic = ortho;
            if (ortho) { cam.orthographicSize = orthoSize; cam.nearClipPlane = 0.05f; cam.farClipPlane = 6f; }
            else { cam.fieldOfView = fov; cam.nearClipPlane = 0.1f; cam.farClipPlane = 120f; }
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            var px = tex.GetPixels32();
            int clip = 0, core = 0, coreN = 0; int p99bucket = 0;
            int[] hist = new int[256];
            for (int i = 0; i < px.Length; i++)
            {
                int m = px[i].r; if (px[i].g > m) m = px[i].g; if (px[i].b > m) m = px[i].b;
                hist[m]++;
                if (m >= 250) clip++;
                int x = i % w, y = i / w;
                if (x > w * 35 / 100 && x < w * 65 / 100 && y > h * 35 / 100 && y < h * 65 / 100)
                {
                    coreN++;
                    if (m >= 250) core++;
                }
            }
            int acc = 0, p99 = 0;
            for (int k = 255; k >= 0; k--) { acc += hist[k]; if (p99 == 0 && acc >= px.Length / 100) p99 = k; }
            string report = $"clip250={(100.0 * clip / px.Length):F2}% core250={(coreN > 0 ? 100.0 * core / coreN : 0):F1}% p99={p99}";
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(camGo);
            return report;
        }
    }
}
