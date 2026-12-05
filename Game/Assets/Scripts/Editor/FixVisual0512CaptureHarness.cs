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
    /// Capturas offscreen da Nave-Mãe (câmera fixa de cada deck + vista de cima) com a planta caminhável desenhada por cima
    /// (vermelho = limite do NAV, amarelo = obstáculos, ciano = pontos de teste do herói/pet).
    /// Batch: -executeMethod PlanetDiscover.Editor.FixVisual0512CaptureHarness.ShipBatch   Env: PD_FIX_OUT, PD_FIX_TAG.
    /// </summary>
    public static class FixVisual0512CaptureHarness
    {
        private static string Out()
        {
            string o = Environment.GetEnvironmentVariable("PD_FIX_OUT");
            if (string.IsNullOrEmpty(o)) o = "/var/tmp/fix_0512_caps";
            Directory.CreateDirectory(o);
            return o;
        }

        private static string Tag()
        {
            string t = Environment.GetEnvironmentVariable("PD_FIX_TAG");
            return string.IsNullOrEmpty(t) ? "cap" : t;
        }

        public static void ShipBatch()
        {
            var log = new StringBuilder();
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/Scene_MotherShip_Base.unity", OpenSceneMode.Single);
                var go = new GameObject("FixCaptureCtrl");
                var ctrl = go.AddComponent<MotherShipInteriorRuntimeController>();
                var m = typeof(MotherShipInteriorRuntimeController).GetMethod("EnsureRoomsAndPropsBootstrapped", BindingFlags.NonPublic | BindingFlags.Instance);
                m.Invoke(ctrl, null);
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.45f, 0.48f, 0.55f);

                var decks = new[]
                {
                    (MotherShipDeckLevel.Level1_Cockpit, "deck1", ctrl.Deck1CameraPos, ctrl.Deck1CameraTarget, ctrl.Deck1Fov, "mothership_deck1_cockpit_Room3D"),
                    (MotherShipDeckLevel.Level2_EngineRoom, "deck2", ctrl.Deck2CameraPos, ctrl.Deck2CameraTarget, ctrl.Deck2Fov, "mothership_deck2_engineroom_Room3D"),
                    (MotherShipDeckLevel.Level3_CrewQuarters, "deck3", ctrl.Deck3CameraPos, ctrl.Deck3CameraTarget, ctrl.Deck3Fov, "mothership_deck3_quarters_Room3D"),
                };
                var rooms = new Dictionary<MotherShipDeckLevel, GameObject>();
                foreach (var dd in decks) rooms[dd.Item1] = GameObject.Find(dd.Item6);
                foreach (var d in decks)
                {
                    var nav = MotherShipInteriorGridData.GetNavBounds(d.Item1);
                    foreach (var kv in rooms)
                        if (kv.Value != null) kv.Value.SetActive(kv.Key == d.Item1);
                    var overlay = BuildNavOverlay(nav);
                    Physics.SyncTransforms();
                    if (d.Item3 != null && d.Item4 != null)
                    {
                        float fov = d.Item5 > 10f ? d.Item5 : MotherShipInteriorGridData.GetDefaultVerticalFov(d.Item1);
                        Render(d.Item3.position, d.Item4.position, fov, false, 0f, Path.Combine(Out(), $"ship_{d.Item2}_gamecam_{Tag()}.png"), 1920, 1080);
                        log.AppendLine($"{d.Item2} cam pos={d.Item3.position} tgt={d.Item4.position} fov={fov}");
                    }
                    else log.AppendLine($"{d.Item2} sem anchors de câmera");
                    // vista de cima (corta o teto com o near plane)
                    float cx = nav.OffsetX + 0.5f * (nav.MinLocalX + nav.MaxLocalX);
                    float cz = 0.5f * (nav.MinLocalZ + nav.MaxLocalZ);
                    float half = 0.5f * Mathf.Max(nav.MaxLocalX - nav.MinLocalX, nav.MaxLocalZ - nav.MinLocalZ) + 2.5f;
                    Render(new Vector3(cx, 2.6f, cz), new Vector3(cx, 0f, cz), 0f, true, half, Path.Combine(Out(), $"ship_{d.Item2}_topdown_{Tag()}.png"), 1400, 1400);
                    UnityEngine.Object.DestroyImmediate(overlay);
                }
            }
            catch (Exception ex)
            {
                log.AppendLine("FAIL " + ex);
            }
            File.WriteAllText(Path.Combine(Out(), $"ship_capture_{Tag()}.log.txt"), log.ToString());
            EditorApplication.Exit(0);
        }

        private static GameObject BuildNavOverlay(MotherShipDeckNavBounds nav)
        {
            var root = new GameObject("NavOverlay");
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material Mat(Color c) { var mt = new Material(shader); mt.color = c; if (mt.HasProperty("_BaseColor")) mt.SetColor("_BaseColor", c); return mt; }
            var red = Mat(new Color(1f, 0.1f, 0.1f, 1f));
            var yellow = Mat(new Color(1f, 0.9f, 0.1f, 1f));
            void Rect(float minX, float maxX, float minZ, float maxZ, float y, Material mt, float th)
            {
                void Bar(Vector3 c, Vector3 s)
                {
                    var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    UnityEngine.Object.DestroyImmediate(cube.GetComponent<Collider>());
                    cube.transform.SetParent(root.transform, false);
                    cube.transform.position = c; cube.transform.localScale = s;
                    cube.GetComponent<Renderer>().sharedMaterial = mt;
                }
                float w = maxX - minX, d = maxZ - minZ;
                float x = nav.OffsetX + minX;
                Bar(new Vector3(x + w * 0.5f, y, minZ), new Vector3(w, th, th));
                Bar(new Vector3(x + w * 0.5f, y, maxZ), new Vector3(w, th, th));
                Bar(new Vector3(x, y, minZ + d * 0.5f), new Vector3(th, th, d));
                Bar(new Vector3(x + w, y, minZ + d * 0.5f), new Vector3(th, th, d));
            }
            // máscara assada (verde translúcido = onde o centro do herói/pet pode estar)
            var mask = MotherShipWalkMasks.Get(nav.Deck);
            if (mask != null && nav.UseWalkMask)
            {
                var tex = new Texture2D(mask.Nx, mask.Nz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                var px = new Color32[mask.Nx * mask.Nz];
                for (int iz = 0; iz < mask.Nz; iz++)
                    for (int ix = 0; ix < mask.Nx; ix++)
                        px[iz * mask.Nx + ix] = mask.GetCell(ix, iz) ? new Color32(40, 255, 120, 110) : new Color32(0, 0, 0, 0);
                tex.SetPixels32(px); tex.Apply();
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());
                quad.transform.SetParent(root.transform, false);
                quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                quad.transform.localScale = new Vector3(mask.Nx * mask.Cell, mask.Nz * mask.Cell, 1f);
                quad.transform.position = new Vector3(nav.OffsetX + mask.OriginX + (mask.Nx - 1) * mask.Cell * 0.5f, nav.DefaultFloorY + 0.9f, mask.OriginZ + (mask.Nz - 1) * mask.Cell * 0.5f);
                var tmat = new Material(Shader.Find("Sprites/Default"));
                tmat.mainTexture = tex;
                quad.GetComponent<Renderer>().sharedMaterial = tmat;
            }
            // limite efetivo do centro do agente (borda do NAV menos o raio) em vermelho
            float r = MotherShipNavigationRules.DefaultAgentRadius;
            Rect(nav.MinLocalX + r, nav.MaxLocalX - r, nav.MinLocalZ + r, nav.MaxLocalZ - r, nav.DefaultFloorY + 0.9f, red, 0.06f);
            foreach (var o in nav.Obstacles)
                Rect(o.MinX - r, o.MaxX + r, o.MinZ - r, o.MaxZ + r, nav.DefaultFloorY + 0.9f, yellow, 0.05f);
            return root;
        }

        private static void Render(Vector3 pos, Vector3 target, float fov, bool ortho, float orthoSize, string path, int w, int h)
        {
            var camGo = new GameObject("FixCaptureCam");
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<UniversalAdditionalCameraData>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.06f, 0.09f, 1f);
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
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(camGo);
        }
    }
}
