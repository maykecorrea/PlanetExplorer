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

        private static string _uitkDest;
        private static RenderTexture _uitkRt;
        private static Texture2D _uitkRead;
        private static GameObject _uitkHost;
        private static UIDocument _uitkDoc;
        private static double _uitkReadyAt;
        private static int _uitkTries;

        public static void CaptureBatch()
        {
            string dest = Environment.GetEnvironmentVariable("PORTRAIT_CAPTURE_DIR");
            if (string.IsNullOrEmpty(dest))
                dest = "/var/tmp/pe_portraits_captures";
            Directory.CreateDirectory(dest);
            try
            {
                CaptureTo(dest);
                Debug.Log("[CharacterPortraitCaptureHarness] HUD OK → " + dest);
            }
            catch (Exception ex)
            {
                Debug.LogError("[CharacterPortraitCaptureHarness] FALHA HUD: " + ex);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                return;
            }

            try
            {
                BeginUitkPickerCapture(dest);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CharacterPortraitCaptureHarness] UITK falhou (" + ex.Message + "), usando preview uGUI ornamentado.");
                FinishWithOrnateUguiPicker(dest);
            }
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

            Canvas.ForceUpdateCanvases();
            partyFrame.Refresh(new System.Collections.Generic.List<PlanetDiscover.Presentation.Party.PartyMemberView>
            {
                new PlanetDiscover.Presentation.Party.PartyMemberView { MemberId = "valerius_korr", Name = "Valerius Korr", Hp = 612, MaxHp = 640, Mp = 90, MaxMp = 120, RoleIcon = "tank" },
                new PlanetDiscover.Presentation.Party.PartyMemberView { MemberId = "koor_dwarf", Name = "Koor", Hp = 388, MaxHp = 520, Mp = 40, MaxMp = 80, RoleIcon = "dps" },
                new PlanetDiscover.Presentation.Party.PartyMemberView { MemberId = "aria", Name = "Aria", Hp = 96, MaxHp = 410, Mp = 210, MaxMp = 260, RoleIcon = "healer" },
                new PlanetDiscover.Presentation.Party.PartyMemberView { MemberId = "nyra_astria", Name = "Nyra Astria", Hp = 455, MaxHp = 455, Mp = 300, MaxMp = 300, RoleIcon = "mage" }
            }, PlanetDiscover.Core.Story.PartnerAiMode.Defensive);

            SaveCameraPng(cam, Path.Combine(destDir, "hud_full.png"));
            SaveCrop(cam, Path.Combine(destDir, "hud_identity.png"), 0, Height - 280, 520, 250);
            SaveCrop(cam, Path.Combine(destDir, "hud_identity_hero.png"), 0, Height - 280, 520, 250);
            SaveCrop(cam, Path.Combine(destDir, "hud_party.png"), 0, Height - 420, 480, 420);

            CaptureAiPanel(cam, destDir, session, "ai_panel_hero.png");

            // Cartão da protagonista (Aelira) com o retrato oficial feminino.
            session.ConfigureNewGameHero("Aelira", true, CharacterPortraitCatalog.DefaultFemalePortraitId);
            compact.Refresh(session);
            Canvas.ForceUpdateCanvases();
            partyFrame.Refresh(new System.Collections.Generic.List<PlanetDiscover.Presentation.Party.PartyMemberView>
            {
                new PlanetDiscover.Presentation.Party.PartyMemberView { MemberId = "valerius_korr", Name = "Valerius Korr", Hp = 612, MaxHp = 640, Mp = 90, MaxMp = 120, RoleIcon = "tank" },
                new PlanetDiscover.Presentation.Party.PartyMemberView { MemberId = "koor_dwarf", Name = "Koor", Hp = 388, MaxHp = 520, Mp = 40, MaxMp = 80, RoleIcon = "dps" },
                new PlanetDiscover.Presentation.Party.PartyMemberView { MemberId = "aria", Name = "Aria", Hp = 96, MaxHp = 410, Mp = 210, MaxMp = 260, RoleIcon = "healer" },
                new PlanetDiscover.Presentation.Party.PartyMemberView { MemberId = "nyra_astria", Name = "Nyra Astria", Hp = 455, MaxHp = 455, Mp = 300, MaxMp = 300, RoleIcon = "mage" }
            }, PlanetDiscover.Core.Story.PartnerAiMode.Defensive);
            SaveCameraPng(cam, Path.Combine(destDir, "hud_full_heroine.png"));
            SaveCrop(cam, Path.Combine(destDir, "hud_identity_heroine.png"), 0, Height - 280, 520, 250);

            if (HudShortcutsMenu.Instance != null)
            {
                HudShortcutsMenu.Instance.SetOpen(true);
                Canvas.ForceUpdateCanvases();
                SaveCameraPng(cam, Path.Combine(destDir, "atalhos_menu_open.png"));
                SaveCrop(cam, Path.Combine(destDir, "atalhos_button.png"), Width - 220, Height - 90, 220, 90);
                HudShortcutsMenu.Instance.SetOpen(false);
            }

            CaptureAiPanel(cam, destDir, session, "ai_panel_heroine.png");
            // Compat: o arquivo histórico do painel passa a ser a captura da heroína (jornada atual).
            var heroineShot = Path.Combine(destDir, "ai_panel_heroine.png");
            var compat = Path.Combine(destDir, "ai_panel.png");
            if (File.Exists(heroineShot))
                File.Copy(heroineShot, compat, true);

            // O seletor in-game é UITK (capturado em CaptureBatch via PanelSettings).
            // CaptureTo só entrega o HUD; o preview uGUI ornamentado fica como fallback.

            Debug.Log("[CharacterPortraitCaptureHarness] HUD em " + destDir);
        }


        private static void CaptureAiPanel(Camera cam, string destDir, GameSession session, string fileName)
        {
            try
            {
                var aiHost = new GameObject("AiPanelCaptureHost");
                var ai = aiHost.AddComponent<PlanetDiscover.Presentation.Party.PartnerAiControlPanel>();
                ai.Build(aiHost.transform);
                if (ai.Canvas != null)
                {
                    ai.Canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    ai.Canvas.worldCamera = cam;
                    ai.Canvas.planeDistance = 0.8f;
                }
                var leader = PlanetDiscover.Presentation.Party.PartyCompanionDirector.BuildLeaderMemberView(session);
                if (session.PlayerSquad != null && session.PlayerSquad.Count > 0)
                {
                    leader.Hp = session.PlayerSquad[0].CurrentHp;
                    leader.MaxHp = session.PlayerSquad[0].MaxHp;
                }
                var members = new System.Collections.Generic.List<PlanetDiscover.Presentation.Party.PartyMemberView>
                {
                    leader,
                    new PlanetDiscover.Presentation.Party.PartyMemberView
                    {
                        MemberId = "valerius_korr",
                        Name = "Valerius",
                        Role = "Companheiro",
                        Hp = 82,
                        MaxHp = 90,
                        Mp = 40,
                        MaxMp = 80,
                        RoleIcon = "tank",
                        PortraitKey = "valerius_korr"
                    }
                };
                ai.Open(new PlanetDiscover.Core.Story.PartnerAiSettings(), members);
                ai.ApplyAnim(1f);
                Canvas.ForceUpdateCanvases();
                SaveCameraPng(cam, Path.Combine(destDir, fileName));
                ai.Close();
                UnityEngine.Object.DestroyImmediate(aiHost);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CharacterPortraitCaptureHarness] painel IA (" + fileName + "): " + ex.Message);
            }
        }

        private static void FinishWithOrnateUguiPicker(string destDir)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("PickerCaptureCam", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = Height / 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.11f, 1f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 50f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.enabled = true;

            var canvasGo = new GameObject("PickerCaptureCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Width, Height);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;

            BuildOrnateUguiPicker(canvasGo.transform, CharacterPortraitCatalog.DefaultFemalePortraitId, hoveredId: null);
            Canvas.ForceUpdateCanvases();
            SaveCameraPng(cam, Path.Combine(destDir, "picker_full.png"));
            Debug.Log("[CharacterPortraitCaptureHarness] picker uGUI ornamentado → " + destDir);
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        private static void BuildOrnateUguiPicker(Transform canvas, string selectedId, string hoveredId)
        {
            float cell = CharacterPortraitPicker.CellSize;
            float gap = CharacterPortraitPicker.CellGap;
            int cols = CharacterPortraitPicker.Columns;
            var ids = CharacterPortraitCatalog.AllPortraitIds;
            CharacterPortraitPicker.GetGridMetrics(ids.Length, out int rows, out float gridW, out float gridH);
            float padX = CharacterPortraitPicker.FramePadX;
            float padTop = CharacterPortraitPicker.FramePadTop;
            float padBot = CharacterPortraitPicker.FramePadBottom;
            float cardW = gridW + padX * 2f;
            float cardH = CharacterPortraitPicker.CardHeightForRows(rows);

            var dim = new GameObject("Dim", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            dim.transform.SetParent(canvas, false);
            var dimRt = (RectTransform)dim.transform;
            dimRt.anchorMin = Vector2.zero;
            dimRt.anchorMax = Vector2.one;
            dimRt.offsetMin = dimRt.offsetMax = Vector2.zero;
            dim.GetComponent<UnityEngine.UI.Image>().color = new Color(0.02f, 0.03f, 0.06f, 0.72f);
            dim.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;

            var card = HudUiKit.CreateFramedRect(canvas, "PortraitPickerCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(cardW, cardH), HudUiKit.TexPanelMain);
            var fillGo = new GameObject("PanelFill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            fillGo.transform.SetParent(card.transform, false);
            fillGo.transform.SetAsFirstSibling();
            var fillRt = (RectTransform)fillGo.transform;
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(28f, 28f);
            fillRt.offsetMax = new Vector2(-28f, -28f);
            var fill = fillGo.GetComponent<UnityEngine.UI.Image>();
            fill.sprite = HudUiKit.WhiteSprite;
            fill.color = new Color(0.05f, 0.045f, 0.03f, 0.72f);
            fill.raycastTarget = false;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var titleGo = new GameObject("PickerTitle", typeof(RectTransform), typeof(Text));
            titleGo.transform.SetParent(card.transform, false);
            var trt = (RectTransform)titleGo.transform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -padTop);
            trt.sizeDelta = new Vector2(-padX * 2f, 36f);
            var title = titleGo.GetComponent<Text>();
            title.font = font;
            title.fontSize = 22;
            title.fontStyle = FontStyle.Bold;
            title.alignment = TextAnchor.MiddleCenter;
            title.color = CharacterPortraitPicker.TitleGold;
            title.text = CharacterPortraitPicker.TitleLabel;
            title.raycastTarget = false;

            var closeGo = HudUiKit.CreateFramedRect(card.transform, "PickerClose",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-padX + 8f, -padTop + 4f), new Vector2(32f, 32f), HudUiKit.TexDeityGold);
            var closeTxtGo = new GameObject("X", typeof(RectTransform), typeof(Text));
            closeTxtGo.transform.SetParent(closeGo.transform, false);
            var cx = (RectTransform)closeTxtGo.transform;
            cx.anchorMin = Vector2.zero;
            cx.anchorMax = Vector2.one;
            cx.offsetMin = cx.offsetMax = Vector2.zero;
            var closeTxt = closeTxtGo.GetComponent<Text>();
            closeTxt.font = font;
            closeTxt.fontSize = 18;
            closeTxt.fontStyle = FontStyle.Bold;
            closeTxt.alignment = TextAnchor.MiddleCenter;
            closeTxt.color = CharacterPortraitPicker.TitleGold;
            closeTxt.text = "X";
            closeTxt.raycastTarget = false;

            float gridY = -(padTop + CharacterPortraitPicker.TitleRowHeight + CharacterPortraitPicker.TitleRowMarginBottom + gridH * 0.5f);
            for (int i = 0; i < ids.Length; i++)
            {
                int r = i / cols;
                int c = i % cols;
                float x = (c - (cols - 1) * 0.5f) * (cell + gap);
                float y = gridY + ((rows - 1) * 0.5f - r) * (cell + gap);
                var tex = CharacterPortraitView.LoadPreferredPlayer(ids[i], false);
                var cellGo = CharacterPortraitView.CreateFramedUgui(
                    card.transform, "PickerCell_" + ids[i],
                    Vector2.zero, new Vector2(cell - 6f, cell - 6f), tex);
                var crt = (RectTransform)cellGo.transform;
                crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
                crt.anchoredPosition = new Vector2(x, y);
                crt.sizeDelta = new Vector2(cell - 6f, cell - 6f);

                bool selected = ids[i] == selectedId;
                bool hovered = ids[i] == hoveredId && !selected;
                if (selected || hovered)
                {
                    var glow = new GameObject("Glow", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                    glow.transform.SetParent(cellGo.transform, false);
                    glow.transform.SetAsFirstSibling();
                    var grt = (RectTransform)glow.transform;
                    grt.anchorMin = Vector2.zero;
                    grt.anchorMax = Vector2.one;
                    grt.offsetMin = new Vector2(-8f, -8f);
                    grt.offsetMax = new Vector2(8f, 8f);
                    var gImg = glow.GetComponent<UnityEngine.UI.Image>();
                    gImg.sprite = HudUiKit.WhiteSprite;
                    gImg.color = selected
                        ? new Color(0.98f, 0.88f, 0.50f, 0.16f)
                        : new Color(1f, 1f, 1f, 0.08f);
                    gImg.raycastTarget = false;
                    var ol = glow.AddComponent<UnityEngine.UI.Outline>();
                    ol.effectColor = selected
                        ? new Color(0.98f, 0.85f, 0.40f, 0.55f)
                        : new Color(1f, 1f, 1f, 0.28f);
                    ol.effectDistance = new Vector2(1.2f, -1.2f);
                }
            }

            string nameUnder = CharacterPortraitCatalog.DisplayNameForPortraitId(
                !string.IsNullOrEmpty(hoveredId) ? hoveredId : selectedId);
            var nameGo = new GameObject("PickerHoverName", typeof(RectTransform), typeof(Text));
            nameGo.transform.SetParent(card.transform, false);
            var nrt = (RectTransform)nameGo.transform;
            nrt.anchorMin = new Vector2(0f, 0f);
            nrt.anchorMax = new Vector2(1f, 0f);
            nrt.pivot = new Vector2(0.5f, 0f);
            nrt.anchoredPosition = new Vector2(0f, padBot + CharacterPortraitPicker.ConfirmHeight + CharacterPortraitPicker.ConfirmMarginTop);
            nrt.sizeDelta = new Vector2(-padX * 2f, 26f);
            var nameTxt = nameGo.GetComponent<Text>();
            nameTxt.font = font;
            nameTxt.fontSize = 16;
            nameTxt.fontStyle = FontStyle.Bold;
            nameTxt.alignment = TextAnchor.MiddleCenter;
            nameTxt.color = CharacterPortraitPicker.TitleGold;
            nameTxt.text = nameUnder;
            nameTxt.raycastTarget = false;

            var confirm = HudUiKit.CreateFramedRect(card.transform, "PickerConfirm",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, padBot), new Vector2(280f, CharacterPortraitPicker.ConfirmHeight), HudUiKit.TexPrimary9Slice);
            var confTxtGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            confTxtGo.transform.SetParent(confirm.transform, false);
            var crt2 = (RectTransform)confTxtGo.transform;
            crt2.anchorMin = Vector2.zero;
            crt2.anchorMax = Vector2.one;
            crt2.offsetMin = crt2.offsetMax = Vector2.zero;
            var confTxt = confTxtGo.GetComponent<Text>();
            confTxt.font = font;
            confTxt.fontSize = 16;
            confTxt.fontStyle = FontStyle.Bold;
            confTxt.alignment = TextAnchor.MiddleCenter;
            confTxt.color = new Color(0.03f, 0.05f, 0.09f, 1f);
            confTxt.text = CharacterPortraitPicker.ConfirmLabel;
            confTxt.raycastTarget = false;
        }

        private static void BeginUitkPickerCapture(string destDir)
        {
            _uitkDest = destDir;
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.035f, 0.05f, 0.09f, 1f);
            }
            _uitkHost = new GameObject("PortraitPickerUitkHost");
            var ui = _uitkHost.AddComponent<UIThemeAndPanelManager>();
            ui.EnsureInitialized();
            _uitkDoc = _uitkHost.GetComponent<UIDocument>();
            if (_uitkDoc == null || _uitkDoc.panelSettings == null)
                throw new InvalidOperationException("UIDocument/PanelSettings ausente");
            _uitkDoc.panelSettings.referenceResolution = new Vector2Int(Width, Height);
            _uitkDoc.panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
            _uitkDoc.panelSettings.scale = 1f;
            _uitkRt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32)
                { name = "PortraitPickerRT", antiAliasing = 1 };
            _uitkRt.Create();
            _uitkDoc.panelSettings.targetTexture = _uitkRt;
            _uitkDoc.panelSettings.clearColor = true;
            _uitkDoc.panelSettings.colorClearValue = new Color(0.035f, 0.05f, 0.09f, 1f);
            _uitkRead = new Texture2D(Width, Height, TextureFormat.RGB24, false);

            if (ui.Root == null) throw new InvalidOperationException("Root UITK nulo");
            // Um só destaque dourado: Aelira selecionada. Sem hover num segundo retrato.
            CharacterPortraitPicker.Show(
                ui.Root, CharacterPortraitCatalog.DefaultFemalePortraitId, _ => { }, isFemaleDefault: true);
            _uitkReadyAt = EditorApplication.timeSinceStartup + 1.6;
            _uitkTries = 0;
            EditorApplication.update += TickUitkPickerCapture;
        }

        private static void TickUitkPickerCapture()
        {
            if (EditorApplication.timeSinceStartup < _uitkReadyAt) return;
            _uitkTries++;
            try
            {
                _uitkDoc?.rootVisualElement?.MarkDirtyRepaint();
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
                var prev = RenderTexture.active;
                RenderTexture.active = _uitkRt;
                _uitkRead.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                _uitkRead.Apply();
                RenderTexture.active = prev;
                byte[] png = _uitkRead.EncodeToPNG();
                int samples = 0, dark = 0;
                var pix = _uitkRead.GetPixels32();
                for (int i = 0; i < pix.Length; i += 173)
                {
                    samples++;
                    var c = pix[i];
                    if (c.r + c.g + c.b < 30) dark++;
                }
                float darkPct = samples > 0 ? 100f * dark / samples : 100f;
                if (png.Length < 8000 || darkPct > 96f)
                {
                    if (_uitkTries < 4)
                    {
                        _uitkReadyAt = EditorApplication.timeSinceStartup + 0.6;
                        return;
                    }
                    throw new InvalidOperationException("picker UITK parece vazio (dark=" + darkPct.ToString("0.0") + "%)");
                }
                string path = Path.Combine(_uitkDest, "picker_full.png");
                File.WriteAllBytes(path, png);
                Debug.Log("[CharacterPortraitCaptureHarness] picker UITK → " + path + " bytes=" + png.Length);
                EndUitkPickerCapture(0);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CharacterPortraitCaptureHarness] UITK capture falhou: " + ex.Message);
                EndUitkPickerCapture(-1);
                try { FinishWithOrnateUguiPicker(_uitkDest); }
                catch (Exception ex2)
                {
                    Debug.LogError("[CharacterPortraitCaptureHarness] fallback uGUI também falhou: " + ex2);
                    if (Application.isBatchMode) EditorApplication.Exit(1);
                }
            }
        }

        private static void EndUitkPickerCapture(int _)
        {
            EditorApplication.update -= TickUitkPickerCapture;
            if (_uitkDoc != null && _uitkDoc.panelSettings != null)
                _uitkDoc.panelSettings.targetTexture = null;
            if (_uitkRt != null) { _uitkRt.Release(); UnityEngine.Object.DestroyImmediate(_uitkRt); _uitkRt = null; }
            if (_uitkRead != null) { UnityEngine.Object.DestroyImmediate(_uitkRead); _uitkRead = null; }
            if (_uitkHost != null) { UnityEngine.Object.DestroyImmediate(_uitkHost); _uitkHost = null; }
            if (_ == 0 && Application.isBatchMode)
                EditorApplication.Exit(0);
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
