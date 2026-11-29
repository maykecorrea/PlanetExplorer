using System;
using System.IO;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Capturas do retrato no HUD, na lista da party e no seletor.
    /// Batch: -executeMethod PlanetDiscover.Editor.CharacterPortraitCaptureHarness.CaptureBatch
    /// Destino: PORTRAIT_CAPTURE_DIR ou /var/tmp/pe_portraits_captures
    /// </summary>
    public static class CharacterPortraitCaptureHarness
    {
        public const int Width = 1920;
        public const int Height = 1080;

        public static void CaptureBatch()
        {
            string dest = Environment.GetEnvironmentVariable("PORTRAIT_CAPTURE_DIR");
            if (string.IsNullOrEmpty(dest))
                dest = "/var/tmp/pe_portraits_captures";
            Directory.CreateDirectory(dest);
            try
            {
                CaptureTo(dest);
                Debug.Log("[CharacterPortraitCaptureHarness] OK → " + dest);
            }
            catch (Exception ex)
            {
                Debug.LogError("[CharacterPortraitCaptureHarness] FALHA: " + ex);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                return;
            }
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        public static void CaptureTo(string destDir)
        {
            Directory.CreateDirectory(destDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var session = new GameSession(7742);
            session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
            if (session.PlayerSquad.Count > 1)
            {
                session.PlayerSquad[1].UnitId = "hero_aria";
                session.PlayerSquad[1].Name = "Aria (Bio-Maga)";
            }
            var valerius = new CombatUnitState
            {
                UnitId = "party_valerius",
                Name = "Valerius Korr",
                IsPlayerTeam = true,
                ArcanaClassId = "grao_arquiteto_lamina",
                BaseMaxHp = 180,
                CurrentHp = 180,
                BaseMaxMp = 40,
                CurrentMp = 40
            };
            session.PlayerSquad.Add(valerius);

            var camGo = new GameObject("PortraitCaptureCam", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = Height / 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.11f, 1f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 50f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.enabled = true;

            var canvasGo = new GameObject("PortraitCaptureCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Width, Height);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;

            var hudHost = new GameObject("CompactHudHost");
            var compact = hudHost.AddComponent<CompactSceneVitalsAndClassBarHud>();
            compact.Initialize(canvasGo.transform, session, showSkillSlots: true);

            // Khar-Dûn usa só o HUD compacto + o quadro do 1º parceiro (HudPartyFrame) logo abaixo do cartão de
            // identidade — o overlay Aion é do mundo aberto e, empilhado aqui, cobria o retrato e duplicava as barras.
            GameObject aionHost = null;
            var partyFrame = PlanetDiscover.Presentation.Party.HudPartyFrame.Build(canvasGo.transform);
            partyFrame.Refresh(new System.Collections.Generic.List<PlanetDiscover.Presentation.Party.PartyMemberView>
            {
                new PlanetDiscover.Presentation.Party.PartyMemberView { MemberId = "valerius_korr", Name = "Valerius Korr", Hp = 612, MaxHp = 640, Mp = 90, MaxMp = 120, RoleIcon = "tank" },
                new PlanetDiscover.Presentation.Party.PartyMemberView { MemberId = "koor_dwarf", Name = "Koor", Hp = 388, MaxHp = 520, Mp = 40, MaxMp = 80, RoleIcon = "dps" },
                new PlanetDiscover.Presentation.Party.PartyMemberView { MemberId = "aria", Name = "Aria", Hp = 96, MaxHp = 410, Mp = 210, MaxMp = 260, RoleIcon = "healer" },
                new PlanetDiscover.Presentation.Party.PartyMemberView { MemberId = "nyra_astria", Name = "Nyra Astria", Hp = 455, MaxHp = 455, Mp = 300, MaxMp = 300, RoleIcon = "mage" }
            }, PlanetDiscover.Core.Story.PartnerAiMode.Defensive);
            aionHost = partyFrame.Root.gameObject;

            SaveCameraPng(cam, Path.Combine(destDir, "hud_full.png"));
            SaveCrop(cam, Path.Combine(destDir, "hud_identity.png"), 0, Height - 280, 520, 250);
            SaveCrop(cam, Path.Combine(destDir, "hud_identity_hero.png"), 0, Height - 280, 520, 250);
            SaveCrop(cam, Path.Combine(destDir, "hud_party.png"), 0, Height - 420, 480, 420);

            // Cartão da protagonista (Aelira) com o retrato oficial feminino.
            session.ConfigureNewGameHero("Aelira", true, CharacterPortraitCatalog.DefaultFemalePortraitId);
            compact.Refresh(session);
            Canvas.ForceUpdateCanvases();
            SaveCameraPng(cam, Path.Combine(destDir, "hud_full_heroine.png"));
            SaveCrop(cam, Path.Combine(destDir, "hud_identity_heroine.png"), 0, Height - 280, 520, 250);

            // Seletor: grade UGUI (o picker in-game é UITK; no batch o PanelSettings não pinta nesta câmera).
            if (hudHost != null) hudHost.SetActive(false);
            if (aionHost != null) aionHost.SetActive(false);
            BuildUguiPickerPreview(canvasGo.transform, CharacterPortraitCatalog.DefaultMalePortraitId);
            Canvas.ForceUpdateCanvases();
            SaveCameraPng(cam, Path.Combine(destDir, "picker_full.png"));

            Debug.Log("[CharacterPortraitCaptureHarness] arquivos em " + destDir);
        }

        private static void BuildUguiPickerPreview(Transform canvas, string selectedId)
        {
            var card = new GameObject("PortraitPickerCard", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            card.transform.SetParent(canvas, false);
            var rt = (RectTransform)card.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(980f, 720f);
            var img = card.GetComponent<UnityEngine.UI.Image>();
            img.color = new Color(0.05f, 0.06f, 0.10f, 0.97f);
            var outl = card.AddComponent<UnityEngine.UI.Outline>();
            outl.effectColor = new Color(0.98f, 0.85f, 0.40f, 0.85f);
            outl.effectDistance = new Vector2(2f, -2f);

            var titleGo = new GameObject("Title", typeof(RectTransform), typeof(Text));
            titleGo.transform.SetParent(card.transform, false);
            var trt = (RectTransform)titleGo.transform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -24f);
            trt.sizeDelta = new Vector2(-40f, 40f);
            var title = titleGo.GetComponent<Text>();
            title.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            title.fontSize = 28;
            title.fontStyle = FontStyle.Bold;
            title.alignment = TextAnchor.MiddleCenter;
            title.color = new Color(0.98f, 0.85f, 0.40f);
            title.text = "ESCOLHER RETRATO";

            var ids = CharacterPortraitCatalog.AllPortraitIds;
            const int cols = 8;
            const float cell = 92f;
            float gridW = cols * cell;
            float gridH = 4 * cell;
            for (int i = 0; i < ids.Length; i++)
            {
                int r = i / cols;
                int c = i % cols;
                float x = -gridW * 0.5f + c * cell + cell * 0.5f;
                float y = 110f - r * cell;
                var tex = CharacterPortraitView.LoadPlayerTexture(ids[i], false);
                var cellGo = CharacterPortraitView.CreateFramedUgui(
                    card.transform, "PickerCell_" + ids[i],
                    Vector2.zero, new Vector2(84f, 84f), tex);
                var crt = (RectTransform)cellGo.transform;
                crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
                crt.anchoredPosition = new Vector2(x, y);
                crt.sizeDelta = new Vector2(84f, 84f);
                if (ids[i] == selectedId)
                {
                    var hi = cellGo.AddComponent<UnityEngine.UI.Outline>();
                    hi.effectColor = new Color(0.98f, 0.85f, 0.40f, 1f);
                    hi.effectDistance = new Vector2(3f, -3f);
                }
            }
        }

        private static void SaveCameraPng(Camera cam, string path)
        {
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            var prevActive = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = prevActive;
            cam.targetTexture = prev;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        private static void SaveCrop(Camera cam, string path, int x, int y, int w, int h)
        {
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            var prevActive = RenderTexture.active;
            RenderTexture.active = rt;
            var full = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            full.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            full.Apply();
            x = Mathf.Clamp(x, 0, Width - 1);
            y = Mathf.Clamp(y, 0, Height - 1);
            w = Mathf.Clamp(w, 1, Width - x);
            h = Mathf.Clamp(h, 1, Height - y);
            var crop = new Texture2D(w, h, TextureFormat.RGB24, false);
            crop.SetPixels(full.GetPixels(x, y, w, h));
            crop.Apply();
            File.WriteAllBytes(path, crop.EncodeToPNG());
            RenderTexture.active = prevActive;
            cam.targetTexture = prev;
            UnityEngine.Object.DestroyImmediate(full);
            UnityEngine.Object.DestroyImmediate(crop);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}
