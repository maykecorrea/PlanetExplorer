using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.UIElements;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Capturas do HUD real das cenas de Khar-Dûn (câmera do jogo + canvases uGUI + painel UITK do loot)
    /// em 1920×1080 e 1366×768: Cratera (zona A), Caverna dos 4 Pilares e Cidade do Koor,
    /// com o dock de itens/loot abertos e recolhidos e o minimapa no modo mapa inteiro.
    /// Usa reflexão para as APIs novas, então roda igual no main (capturas "antes").
    /// Batch: -executeMethod PlanetDiscover.Editor.HudRailCaptureHarness.Run   (saída: PD_HUD_CAPTURE_DIR)
    /// </summary>
    public static class HudRailCaptureHarness
    {
        private struct Job
        {
            public string Scene;   // A/B/C
            public int W, H;
            public string Variant; // aberto / recolhido / mapa_grande
        }

        private static readonly List<Job> Jobs = new List<Job>();
        private static readonly StringBuilder Report = new StringBuilder();
        private static string _out;
        private static int _job;
        private static int _wait;
        private static string _openScene;
        private static KharDunSceneRuntimeController _ctrl;
        private static Camera _cam, _uiCam;
        private static RenderTexture _rt, _uiRt;
        private static UIDocument _lootDoc;
        private static double _deadline;

        public static void Run()
        {
            _out = Environment.GetEnvironmentVariable("PD_HUD_CAPTURE_DIR");
            if (string.IsNullOrEmpty(_out)) _out = "/var/tmp/hud_rail_captures";
            Directory.CreateDirectory(_out);
            Jobs.Clear();
            foreach (var res in new[] { new Vector2Int(1920, 1080), new Vector2Int(1366, 768) })
            {
                Jobs.Add(new Job { Scene = "A", W = res.x, H = res.y, Variant = "aberto" });
                Jobs.Add(new Job { Scene = "A", W = res.x, H = res.y, Variant = "recolhido" });
                if (res.x == 1920) Jobs.Add(new Job { Scene = "A", W = res.x, H = res.y, Variant = "mapa_grande" });
            }
            foreach (var res in new[] { new Vector2Int(1920, 1080), new Vector2Int(1366, 768) })
            {
                Jobs.Add(new Job { Scene = "B", W = res.x, H = res.y, Variant = "aberto" });
                Jobs.Add(new Job { Scene = "B", W = res.x, H = res.y, Variant = "recolhido" });
            }
            Jobs.Add(new Job { Scene = "C", W = 1920, H = 1080, Variant = "aberto" });
            string only = Environment.GetEnvironmentVariable("PD_HUD_CAPTURE_ONLY"); // ex.: "caverna_aberto_1366,koor"
            if (!string.IsNullOrEmpty(only))
            {
                var keys = only.Split(',');
                Jobs.RemoveAll(j =>
                {
                    string id = $"{SceneLabel(j.Scene)}_{j.Variant}_{j.W}";
                    foreach (var k in keys) if (id.StartsWith(k.Trim())) return false;
                    return true;
                });
            }
            _job = 0;
            _wait = -1;
            _deadline = EditorApplication.timeSinceStartup + 780.0;
            Log("start jobs=" + Jobs.Count);
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > _deadline) { Log("TIMEOUT"); Finish(2); return; }
                if (_job >= Jobs.Count) { Finish(0); return; }
                var j = Jobs[_job];
                if (_wait < 0)
                {
                    Setup(j);
                    _wait = 12; // frames do editor para o painel UITK desenhar no RT
                    return;
                }
                if (_wait > 0)
                {
                    _wait--;
                    _lootDoc?.rootVisualElement?.MarkDirtyRepaint();
                    UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
                    if (_wait % 4 == 0) TickMinimap(0.05f);
                    return;
                }
                Capture(j);
                _job++;
                _wait = -1;
            }
            catch (Exception ex)
            {
                Log("job " + _job + " FAIL " + ex);
                _job++;
                _wait = -1;
            }
        }

        private static string ScenePath(string k) =>
            k == "A" ? "Assets/Scenes/Scene_KharDun_CenarioA.unity" : k == "B" ? "Assets/Scenes/Scene_KharDun_CenarioB.unity" : "Assets/Scenes/Scene_KharDun_CenarioC.unity";

        private static string SceneLabel(string k) => k == "A" ? "zonaA" : k == "B" ? "caverna" : "koor";

        private static void Setup(Job j)
        {
            if (_openScene != j.Scene)
            {
                OpenScene(j.Scene);
                _openScene = j.Scene;
            }
            // Resolução
            if (_rt != null) { _cam.targetTexture = null; _rt.Release(); }
            _rt = new RenderTexture(j.W, j.H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            _rt.Create();
            _cam.targetTexture = _rt;
            if (_uiRt != null) _uiRt.Release();
            _uiRt = new RenderTexture(j.W, j.H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _uiRt.Create();
            if (_lootDoc != null && _lootDoc.panelSettings != null)
            {
                _lootDoc.panelSettings.targetTexture = _uiRt;
                _lootDoc.panelSettings.clearColor = true;
                _lootDoc.panelSettings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            }
            PrepareCanvases();

            bool collapsed = j.Variant == "recolhido";
            var dock = Prop(_ctrl, "RailItemsDock");
            Call(dock, "SetCollapsed", collapsed, true);
            var loot = UnityEngine.Object.FindFirstObjectByType<LootFeedOverlay>();
            Call(loot, "SetCollapsed", collapsed);
            if (collapsed)
            {
                // loot novo com o feed recolhido → badge +N na aba
                LootFeedOverlay.Present(new List<LootFeedEntry> { LootFeedFactory.Experience(24), LootFeedFactory.Sovereigns(12) });
            }
            var mm = Prop(_ctrl, "RailMinimap");
            if (mm != null)
            {
                var modeType = mm.GetType().Assembly.GetType("PlanetDiscover.Presentation.KharDunMinimapMode");
                Call(mm, "SetMode", Enum.ToObject(modeType, j.Variant == "mapa_grande" ? 1 : 0));
            }
            Canvas.ForceUpdateCanvases();
            TickMinimap(0f);
        }

        private static void OpenScene(string k)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath(k), OpenSceneMode.Single);
            if (!scene.IsValid()) throw new Exception("cena não abriu " + k);
            _ctrl = UnityEngine.Object.FindFirstObjectByType<KharDunSceneRuntimeController>();
            if (_ctrl == null) throw new Exception("sem KharDunSceneRuntimeController");
            GameSettingsManager.SetActiveCharacterProfileOverride(string.Empty);
            GameSettingsManager.SetHeroGender(HeroProtagonistGender.Male);
            var session = new GameSession();
            session.Journey.HeroCreated = true;
            session.Journey.HeroIsFemale = false;
            session.Journey.HeroName = "Kael";
            session.Inventory.AddItem("pot_heal", 5);
            session.Inventory.AddItem("pot_mana", 3);
            session.Inventory.AddItem("pot_fury_t1", 2);
            session.Inventory.AddItem("pot_haste_t1", 1);
            PlayerPrefs.DeleteKey("pd.hud.itemsDock.collapsed");
            PlayerPrefs.DeleteKey("pd.hud.lootFeed.collapsed");
            _ctrl.InitializeRuntime(session, createHudAndModals: true);
            Physics.SyncTransforms();

            // anda um pouco (revela a névoa do minimapa como no jogo)
            var hero = _ctrl.HeroTransform;
            if (hero != null)
            {
                Vector2 dir = k == "A" ? new Vector2(1f, 0.15f) : new Vector2(0.4f, 1f);
                for (int i = 0; i < 40; i++)
                {
                    _ctrl.SimulateMovementStep(dir, 0.08f, sprint: false);
                    Physics.SyncTransforms();
                    if (i % 4 == 0) TickMinimap(0.3f);
                }
                _ctrl.CameraFocusPoint = hero.position;
                var apply = typeof(KharDunSceneRuntimeController).GetMethod("ApplyCameraTransform", BindingFlags.Instance | BindingFlags.NonPublic);
                apply?.Invoke(_ctrl, new object[] { true });
                _ctrl.HeroAnimator?.EvaluateGraphStepForBatch(0.2f);
            }

            _cam = _ctrl.TacticalCamera != null ? _ctrl.TacticalCamera : Camera.main;
            var urp = _cam.GetComponent<UniversalAdditionalCameraData>() ?? _cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = true;
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            // HUD em câmera própria, sem pós-processo: no jogo os canvases são Overlay e não pegam
            // exposição/vinheta da caverna (antes a captura escurecia o HUD todo na zona B).
            var uiGo = new GameObject("HudCaptureUICam");
            _uiCam = uiGo.AddComponent<Camera>();
            _uiCam.clearFlags = CameraClearFlags.Nothing;
            _uiCam.cullingMask = 1 << 5;
            _uiCam.orthographic = true;
            _uiCam.nearClipPlane = 0.1f;
            _uiCam.farClipPlane = 50f;
            _uiCam.enabled = false;
            var uiUrp = uiGo.AddComponent<UniversalAdditionalCameraData>();
            uiUrp.renderPostProcessing = false;
            uiUrp.antialiasing = AntialiasingMode.None;

            // loot de um abate (raridades variadas + XP/Soberanos)
            var drops = new List<RolledDropResult>
            {
                new RolledDropResult { ItemId = "pot_heal", Quantity = 2, RarityTier = EquipmentRarityTier.Normal },
                new RolledDropResult { ItemId = "pot_fury_t1", Quantity = 1, RarityTier = EquipmentRarityTier.Rare },
                new RolledDropResult { ItemId = "eq_backpack_t2", Quantity = 1, RarityTier = EquipmentRarityTier.Epic },
            };
            LootFeedOverlay.PresentKill(drops, 80, 56);
            var loot = UnityEngine.Object.FindFirstObjectByType<LootFeedOverlay>();
            _lootDoc = loot != null ? loot.GetComponent<UIDocument>() : null;
            Log($"scene {k}: hero={(hero != null ? hero.position.ToString("F1") : "null")} lootDoc={(_lootDoc != null)} minimap={(Prop(_ctrl, "RailMinimap") != null)} dock={(Prop(_ctrl, "RailItemsDock") != null)}");
        }

        private static void TickMinimap(float dt)
        {
            var mm = Prop(_ctrl, "RailMinimap");
            Call(mm, "Tick", dt, true);
        }

        private static void Capture(Job j)
        {
            PrepareCanvases();
            TickMinimap(0f);
            Canvas.ForceUpdateCanvases();
            _cam.Render();
            var shot = ReadRt(_rt, j.W, j.H);
            var a = shot.GetPixels32();
            if (_uiCam != null)
            {
                // uGUI renderizado à parte (sem pós-processo) sobre preto e sobre branco: a diferença dá a
                // cobertura exata de cada pixel, independente de a URP preservar o canal alfa.
                var hudRt = new RenderTexture(j.W, j.H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
                hudRt.Create();
                _uiCam.targetTexture = hudRt;
                _uiCam.clearFlags = CameraClearFlags.SolidColor;
                _uiCam.backgroundColor = Color.black;
                _uiCam.Render();
                var onBlack = ReadRt(hudRt, j.W, j.H);
                _uiCam.backgroundColor = Color.white;
                _uiCam.Render();
                var onWhite = ReadRt(hudRt, j.W, j.H);
                var kb = onBlack.GetPixels32();
                var kw = onWhite.GetPixels32();
                int n = 0;
                for (int i = 0; i < a.Length; i++)
                {
                    float cov = 1f - ((kw[i].r - kb[i].r) + (kw[i].g - kb[i].g) + (kw[i].b - kb[i].b)) / (3f * 255f);
                    if (cov <= 0.002f) continue;
                    n++;
                    cov = Mathf.Clamp01(cov);
                    a[i] = new Color32(
                        (byte)Mathf.Clamp(kb[i].r + a[i].r * (1f - cov), 0, 255),
                        (byte)Mathf.Clamp(kb[i].g + a[i].g * (1f - cov), 0, 255),
                        (byte)Mathf.Clamp(kb[i].b + a[i].b * (1f - cov), 0, 255), 255);
                }
                UnityEngine.Object.DestroyImmediate(onBlack);
                UnityEngine.Object.DestroyImmediate(onWhite);
                _uiCam.targetTexture = null;
                hudRt.Release();
                UnityEngine.Object.DestroyImmediate(hudRt);
                Log($"  ugui pixels={n}");
            }
            if (_lootDoc != null && _uiRt != null)
            {
                var ui = ReadRt(_uiRt, j.W, j.H);
                int n = Over(a, ui.GetPixels32(), alphaIsSquared: false); // painel UITK sai pré-multiplicado
                UnityEngine.Object.DestroyImmediate(ui);
                Log($"  uitk pixels={n}");
            }
            shot.SetPixels32(a);
            shot.Apply();
            string file = $"{SceneLabel(j.Scene)}_{j.Variant}_{j.W}x{j.H}.png";
            File.WriteAllBytes(Path.Combine(_out, file), shot.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(shot);
            Log("shot " + file + Rects());
        }

        private static Texture2D ReadRt(RenderTexture rt, int w, int h)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            return t;
        }

        // Cor da RT já vem multiplicada pelo alfa; com Blend SrcAlpha OneMinusSrcAlpha o canal alfa
        // acumula a², então a cobertura real é sqrt(a) no caso do uGUI.
        private static int Over(Color32[] dst, Color32[] src, bool alphaIsSquared)
        {
            int n = 0;
            for (int i = 0; i < dst.Length; i++)
            {
                float al = src[i].a / 255f;
                if (al <= 0.001f) continue;
                if (alphaIsSquared) al = Mathf.Sqrt(al);
                n++;
                dst[i] = new Color32(
                    (byte)Mathf.Clamp(src[i].r + dst[i].r * (1f - al), 0, 255),
                    (byte)Mathf.Clamp(src[i].g + dst[i].g * (1f - al), 0, 255),
                    (byte)Mathf.Clamp(src[i].b + dst[i].b * (1f - al), 0, 255), 255);
            }
            return n;
        }

        private static string Rects()
        {
            var sb = new StringBuilder();
            foreach (var name in new[] { "PD_KharDunMinimap", "PD_SideItemsDock", "AAA_MinimapRoot", "HudConsumableQuickBar" })
            {
                var go = GameObject.Find(name);
                if (go == null) continue;
                var rt = go.transform as RectTransform;
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                var a = _cam.WorldToScreenPoint(c[0]);
                var b = _cam.WorldToScreenPoint(c[2]);
                sb.Append($" | {name} active={go.activeInHierarchy} px=({a.x:F0},{a.y:F0})-({b.x:F0},{b.y:F0})");
            }
            return sb.ToString();
        }

        private static void PrepareCanvases()
        {
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas) continue;
                var target = _uiCam != null ? _uiCam : _cam;
                if (c.renderMode == RenderMode.ScreenSpaceOverlay || c.worldCamera == _cam || c.worldCamera == target)
                {
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = target;
                    if (target == _uiCam)
                        foreach (var t in c.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5;
                    c.planeDistance = Mathf.Max(0.32f, 1f - c.sortingOrder * 0.0002f);
                }
                var sc = c.GetComponent<CanvasScaler>();
                if (sc != null) { sc.enabled = false; sc.enabled = true; }
            }
            Canvas.ForceUpdateCanvases();
        }

        private static object Prop(object o, string name)
        {
            if (o == null) return null;
            var p = o.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
            return p?.GetValue(o);
        }

        private static void Call(object o, string name, params object[] args)
        {
            if (o == null) return;
            foreach (var m in o.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public))
            {
                if (m.Name != name || m.GetParameters().Length != args.Length) continue;
                m.Invoke(o, args);
                return;
            }
        }

        private static void Log(string s)
        {
            s = $"[{EditorApplication.timeSinceStartup:0.0}s] " + s;
            Report.AppendLine(s);
            Debug.Log("[HudRailCapture] " + s);
        }

        private static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            try { File.WriteAllText(Path.Combine(_out, "report.txt"), Report.ToString()); } catch { }
            if (_cam != null) _cam.targetTexture = null;
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
