using System;
using System.IO;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Quests;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Captura editor do HUD de Khar-Dûn (1920×1080) com dados de exemplo reais do GameSession.
    /// Batch: -executeMethod PlanetDiscover.Editor.HudCaptureHarness.CaptureBatch
    /// Pasta: variável HUD_CAPTURE_DIR ou /var/tmp/cc_logintext/captures/hud
    /// </summary>
    public static class HudCaptureHarness
    {
        public const int Width = 1920;
        public const int Height = 1080;

        public static void CaptureBatch()
        {
            string dest = Environment.GetEnvironmentVariable("HUD_CAPTURE_DIR");
            if (string.IsNullOrEmpty(dest))
                dest = "/var/tmp/cc_logintext/captures/hud";
            Directory.CreateDirectory(dest);
            try
            {
                CaptureTo(dest);
                Debug.Log("[HudCaptureHarness] OK → " + dest);
            }
            catch (Exception ex)
            {
                Debug.LogError("[HudCaptureHarness] FALHA: " + ex);
                EditorApplication.Exit(1);
                return;
            }
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        [MenuItem("Planet Discover/Captura/HUD Khar-Dûn (1920x1080)")]
        public static void CaptureFromMenu()
        {
            string dest = "/var/tmp/cc_logintext/captures/hud";
            Directory.CreateDirectory(dest);
            CaptureTo(dest);
            EditorUtility.RevealInFinder(dest);
        }

        public static void CaptureTo(string destDir)
        {
            HudSafeArea.ResetForTests();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("HudCaptureCam", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = Height / 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.11f, 1f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 50f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.enabled = true;

            var canvasGo = new GameObject("HudCaptureCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            canvas.pixelPerfect = false;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Width, Height);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            scaler.referencePixelsPerUnit = 100f;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var session = BuildSampleSession();

            var compactHost = new GameObject("CompactHudHost");
            var compact = compactHost.AddComponent<CompactSceneVitalsAndClassBarHud>();
            compact.Initialize(canvasGo.transform, session, font, showSkillSlots: true);

            var quest = HudQuestTrackerCard.Build(canvasGo.transform, font);
            quest.SetExpanded(true);
            quest.Refresh(session);

            var pots = HudConsumableQuickBar.Build(canvasGo.transform, font);
            pots.Bind(session, () => session.PlayerSquad[0]);
            pots.ApplyRightInset(false);

            BuildMinimapPlaceholder(canvasGo.transform, font, "Khar-Dûn");

            Canvas.ForceUpdateCanvases();

            var tex = RenderCanvas(cam, Width, Height);
            File.WriteAllBytes(Path.Combine(destDir, "hud_full.png"), tex.EncodeToPNG());

            // UI y: topo da tela = Height. Texture2D y=0 é a base.
            SaveCrop(tex, Path.Combine(destDir, "hud_identity.png"), 8, Height - 16 - 120, 456, 128);
            int questW = Mathf.RoundToInt(HudQuestTrackerCard.DefaultWidth) + 16;
            int questH = Mathf.Max(170, Mathf.RoundToInt(quest.Rect.sizeDelta.y) + 16);
            int questX = Width - 12 - questW;
            int questTop = Mathf.RoundToInt(HudQuestTrackerCard.TopOffset) - 8;
            SaveCrop(tex, Path.Combine(destDir, "hud_quest.png"), questX, Height - questTop - questH, questW, questH);

            int dockW = 780, dockH = 188;
            int dockX = (Width - dockW) / 2;
            int dockY = 4;
            SaveCrop(tex, Path.Combine(destDir, "hud_dock.png"), dockX, dockY, dockW, dockH);

            int colW = Mathf.RoundToInt(HudConsumableQuickBar.ColumnWidth) + 24;
            int colH = Mathf.RoundToInt(HudConsumableQuickBar.ColumnHeight) + 24;
            int colX = Width - 16 - colW + 4;
            SaveCrop(tex, Path.Combine(destDir, "hud_consumables.png"), colX, 8, colW, colH);

            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[HudCaptureHarness] capturas em " + destDir);
        }

        private static GameSession BuildSampleSession()
        {
            var session = new GameSession(7742);
            if (session.PlayerSquad != null && session.PlayerSquad.Count > 0)
            {
                var hero = session.PlayerSquad[0];
                hero.Name = "Kael";
                // Nível 4 se o campo existir e for gravável — não inventa atributos além do ajuste visual.
                try { hero.Level = Math.Max(hero.Level, 4); } catch { /* ignore */ }
            }
            SideQuestCatalog.AcceptQuest(session.SideQuests, "sq_world_botanical_supply", 99, out _);
            SideQuestCatalog.AcceptQuest(session.SideQuests, "sq_world_monster_bounty", 99, out _);
            var bounty = session.SideQuests.AcceptedQuests.Find(q => q.QuestId == "sq_world_monster_bounty");
            if (bounty != null) bounty.Progress = 3;
            var harvest = session.SideQuests.AcceptedQuests.Find(q => q.QuestId == "sq_world_botanical_supply");
            if (harvest != null) harvest.Progress = 2;
            return session;
        }

        private static void BuildMinimapPlaceholder(Transform root, Font font, string zone)
        {
            var go = HudUiKit.CreateFramedRect(root, "MinimapPlaceholder",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-12f, -48f), new Vector2(220f, 284f), HudUiKit.TexCardSlot);
            var inner = HudUiKit.CreateInsetHost(go.transform, "Inner", HudUiKit.InsetCardSlot);
            var bg = inner.gameObject.AddComponent<Image>();
            bg.color = new Color(0.10f, 0.14f, 0.16f, 1f);
            bg.raycastTarget = false;
            var labelGo = new GameObject("Zone", typeof(RectTransform), typeof(Text), typeof(Shadow));
            labelGo.transform.SetParent(go.transform, false);
            var lrt = (RectTransform)labelGo.transform;
            lrt.anchorMin = new Vector2(0f, 1f);
            lrt.anchorMax = new Vector2(1f, 1f);
            lrt.pivot = new Vector2(0.5f, 1f);
            lrt.anchoredPosition = new Vector2(0f, -6f);
            lrt.sizeDelta = new Vector2(0f, 24f);
            var t = labelGo.GetComponent<Text>();
            t.font = font;
            t.text = zone;
            t.fontSize = 13;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = new Color(1f, 0.88f, 0.50f);
            t.raycastTarget = false;
        }

        private static Texture2D RenderCanvas(Camera cam, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                antiAliasing = 4
            };
            rt.Create();
            cam.targetTexture = rt;
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            return tex;
        }

        private static void SaveCrop(Texture2D full, string path, int x, int yFromBottom, int w, int h)
        {
            x = Mathf.Clamp(x, 0, full.width - 1);
            yFromBottom = Mathf.Clamp(yFromBottom, 0, full.height - 1);
            w = Mathf.Clamp(w, 1, full.width - x);
            h = Mathf.Clamp(h, 1, full.height - yFromBottom);
            var crop = new Texture2D(w, h, TextureFormat.RGB24, false, false);
            crop.SetPixels(full.GetPixels(x, yFromBottom, w, h));
            crop.Apply();
            File.WriteAllBytes(path, crop.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(crop);
        }
    }
}
