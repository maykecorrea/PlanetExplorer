using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public struct Item3DViewportOptions
    {
        public string OwnerKey;
        public Color AccentColor;
        public Item3DLightingPreset LightingPreset;
        public bool Interactive;
        public bool ShowCompactToolbar;
        public bool ShowBadge;
        public bool ShowStudioBackdrop;
        public bool FillViewportCrop;
        public bool CircularClip;
        public string ImageElementName;
        public string PassiveHintText;
        public Action OnExpandRequested;
        /// <summary>Multiplicador inicial de distância (&lt; 1 aproxima o modelo 3D para ocupar mais espaço na vitrine; 1 = padrão).</summary>
        public float InitialZoomMultiplier;

        public static Item3DViewportOptions CreateDefault(string ownerKey, Color accentColor)
        {
            return new Item3DViewportOptions
            {
                OwnerKey = string.IsNullOrEmpty(ownerKey) ? "Item3DViewport" : ownerKey,
                AccentColor = accentColor,
                LightingPreset = Item3DLightingPreset.StudioNeutral,
                Interactive = true,
                ShowCompactToolbar = true,
                ShowBadge = true,
                ShowStudioBackdrop = true,
                FillViewportCrop = false,
                CircularClip = false,
                ImageElementName = "item_3d_viewport_image",
                PassiveHintText = "[ALT] Girar 3D · [V] Ver Base · [F] Tela Cheia",
                OnExpandRequested = null,
                InitialZoomMultiplier = 1f
            };
        }
    }

    /// <summary>
    /// Fábrica universal de viewport 3D interativo para UI Toolkit (substitui automaticamente imagens 2D
    /// quando o item possui modelo 3D no projeto, preservando a imagem 2D caso ainda não exista modelo).
    ///
    /// Suporta:
    /// - Arraste direto 360° (Yaw) e inclinação vertical completa de -88° (ver por baixo) até +88° (por cima);
    /// - Zoom suave com scroll do mouse;
    /// - Barra compacta de estúdio (▼ BASE · ↻ · ✦ · R · FULL) + duplo-clique para abrir o estúdio completo;
    /// - Modo "Hover Passivo → Fixado com ALT" para tooltips de inventário/equipamento;
    /// - Modo vitrine limpa sem texto/moldura (usado no Altar da Forja para exibir o item 3D em destaque).
    /// </summary>
    public static class Item3DViewportFactory
    {
        private sealed class ViewportControllerState
        {
            public ItemDefinition ItemDef;
            public string OwnerKey;
            public int ClaimToken;
            public Color AccentColor;
            public bool Interactive;
            public bool ShowCompactToolbar;
            public bool IsDragging;
            public int ActivePointerId = -1;
            public Vector2 LastPointerPos;
            public float LastClickRealtime;
            public VisualElement Root;
            public Image RenderImage;
            public VisualElement ToolbarRow;
            public VisualElement PassiveHintBar;
            public Button UndersideBtn;
            public Button SpinBtn;
            public Button LightBtn;
            public Action OnExpand;
        }

        private static readonly Dictionary<string, int> LatestOwnerTokens =
            new Dictionary<string, int>(StringComparer.Ordinal);

        private static int _globalTokenCounter;
        private static StyleSheet _cachedShowcaseStyleSheet;
        private static bool _styleSheetLookupDone;

        internal static StyleSheet GetShowcaseStyleSheet()
        {
            if (!_styleSheetLookupDone)
            {
                _styleSheetLookupDone = true;
                _cachedShowcaseStyleSheet = Resources.Load<StyleSheet>("UI/ItemTooltip3DShowcase");
            }
            return _cachedShowcaseStyleSheet;
        }

        public static VisualElement TryCreateInteractive3DViewport(string itemId, Item3DViewportOptions options)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return null;
            var def = ItemCatalog.Get(itemId);
            if (def != null) return TryCreateInteractive3DViewport(def, options);
            if (!Item3DModelResolver.IsEligibleForUi3DPreview(itemId)) return null;

            var stage = Item3DInspectionStage.Instance;
            string ownerKey = string.IsNullOrEmpty(options.OwnerKey) ? "Item3DViewport" : options.OwnerKey;
            if (!stage.TryShowItem(itemId, ownerKey)) return null;
            stage.ApplyLightingPreset(options.LightingPreset);
            if (options.InitialZoomMultiplier > 0.01f && !Mathf.Approximately(options.InitialZoomMultiplier, 1f))
                stage.SetZoomMultiplier(options.InitialZoomMultiplier);
            return BuildViewportElement(null, itemId, options, ownerKey);
        }

        public static VisualElement TryCreateInteractive3DViewport(ItemDefinition def, Item3DViewportOptions options)
        {
            if (def == null || !Item3DModelResolver.IsEligibleForUi3DPreview(def)) return null;
            var stage = Item3DInspectionStage.Instance;
            string ownerKey = string.IsNullOrEmpty(options.OwnerKey) ? "Item3DViewport" : options.OwnerKey;
            if (!stage.TryShowItem(def, ownerKey)) return null;
            stage.ApplyLightingPreset(options.LightingPreset);
            if (options.InitialZoomMultiplier > 0.01f && !Mathf.Approximately(options.InitialZoomMultiplier, 1f))
                stage.SetZoomMultiplier(options.InitialZoomMultiplier);
            return BuildViewportElement(def, def.Id, options, ownerKey);
        }

        /// <summary>
        /// Alterna um viewport criado em modo passivo (ex.: Hover Tooltip) para modo interativo fixado (ALT),
        /// desbloqueando arraste 360°/por baixo com o mouse e exibindo os botões compactos de estúdio.
        /// </summary>
        public static void SetViewportInteractive(VisualElement viewport, bool interactive)
        {
            if (viewport == null || !(viewport.userData is ViewportControllerState st)) return;
            if (st.Interactive == interactive) return;

            st.Interactive = interactive;
            viewport.pickingMode = interactive ? PickingMode.Position : PickingMode.Ignore;
            if (st.RenderImage != null)
                st.RenderImage.pickingMode = interactive ? PickingMode.Position : PickingMode.Ignore;
            if (st.ToolbarRow != null)
                st.ToolbarRow.style.display = (interactive && st.ShowCompactToolbar) ? DisplayStyle.Flex : DisplayStyle.None;
            if (st.PassiveHintBar != null)
                st.PassiveHintBar.style.display = interactive ? DisplayStyle.None : DisplayStyle.Flex;

            if (!interactive && st.IsDragging && st.ActivePointerId >= 0)
            {
                if (viewport.HasPointerCapture(st.ActivePointerId))
                    viewport.ReleasePointer(st.ActivePointerId);
                st.IsDragging = false;
                st.ActivePointerId = -1;
            }
            SyncToolbarVisuals(st);
        }

        private static VisualElement BuildViewportElement(
            ItemDefinition def,
            string fallbackId,
            Item3DViewportOptions options,
            string ownerKey)
        {
            var stage = Item3DInspectionStage.Instance;
            int claimToken = ++_globalTokenCounter;
            LatestOwnerTokens[ownerKey] = claimToken;

            Color accent = options.AccentColor.a > 0.01f
                ? options.AccentColor
                : new Color(0.26f, 0.90f, 1.00f, 1f);

            var root = new VisualElement
            {
                name = "item_3d_viewport_root",
                pickingMode = options.Interactive ? PickingMode.Position : PickingMode.Ignore
            };
            root.AddToClassList("pd-3d-viewport-root");
            var ss = GetShowcaseStyleSheet();
            if (ss != null && !root.styleSheets.Contains(ss))
                root.styleSheets.Add(ss);

            root.style.flexGrow = 1;
            root.style.flexShrink = 1;
            root.style.minWidth = 0;
            root.style.minHeight = 0;
            root.style.width = Length.Percent(100);
            root.style.height = Length.Percent(100);
            root.style.position = Position.Relative;
            root.style.overflow = Overflow.Hidden;
            root.style.justifyContent = Justify.Center;
            root.style.alignItems = Align.Stretch;
            if (!options.ShowStudioBackdrop)
                root.style.backgroundColor = Color.clear;

            // Grade do chão logo abaixo do item (atualizada pelo enquadramento automático)
            float floorFraction = Item3DFraming.FloorFallbackFraction;

            // Fundo de estúdio AAA holográfico (omitido em vitrines transparentes como o Altar da Forja)
            if (options.ShowStudioBackdrop)
            {
                Color capturedAccent = accent;
                bool capturedCircular = options.CircularClip;
                root.generateVisualContent += ctx => PaintStudioBackdrop(ctx.painter2D, root.contentRect, capturedAccent, capturedCircular, floorFraction);
            }

            // Camada absoluta para o RenderTexture: impede que a resolução nativa (1024x720) do RT infle a altura do Tooltip no Yoga!
            bool fullBleed = options.FillViewportCrop || (!options.ShowCompactToolbar && options.Interactive);
            var stageFill = new VisualElement
            {
                name = "item_3d_stage_fill",
                pickingMode = options.Interactive ? PickingMode.Position : PickingMode.Ignore
            };
            stageFill.style.position = Position.Absolute;
            stageFill.style.left = 0;
            stageFill.style.right = 0;
            stageFill.style.top = fullBleed ? 0 : (options.CircularClip ? 4 : 0);
            stageFill.style.bottom = fullBleed ? 0 : (options.CircularClip ? 16 : 14);
            stageFill.style.justifyContent = Justify.Center;
            stageFill.style.alignItems = Align.Stretch;

            // RenderTexture 3D ao vivo (ScaleAndCrop no modo FillViewportCrop amplia o item verticalmente sem letterbox)
            string imgName = string.IsNullOrEmpty(options.ImageElementName) ? "item_3d_viewport_image" : options.ImageElementName;
            var rtImg = new Image
            {
                name = imgName,
                image = stage.StageTexture,
                scaleMode = options.FillViewportCrop ? ScaleMode.ScaleAndCrop : ScaleMode.ScaleToFit,
                pickingMode = options.Interactive ? PickingMode.Position : PickingMode.Ignore
            };
            rtImg.style.flexGrow = 1;
            rtImg.style.flexShrink = 1;
            rtImg.style.minWidth = 0;
            rtImg.style.minHeight = 0;
            stageFill.Add(rtImg);
            root.Add(stageFill);

            // Enquadramento automático: informa ao palco o formato real do viewport (aspect/corte) e reposiciona o chão.
            bool cropMode = options.FillViewportCrop;
            Action syncFraming = () =>
            {
                if (stage == null) return;
                if (!(LatestOwnerTokens.TryGetValue(ownerKey, out int curToken) && curToken == claimToken)) return;
                if (!string.Equals(stage.ActiveOwnerKey, ownerKey, StringComparison.Ordinal)) return;
                Rect lay = rtImg.layout;
                if (!(lay.width > 4f && lay.height > 4f) || root.layout.height < 4f) return;
                float dispAspect = lay.width / lay.height;
                stage.SetDisplayInfo(dispAspect, cropMode);
                float inTex = stage.FloorFractionInTexture;
                float inElem = Item3DFraming.MapTextureYToElement(inTex, stage.TextureAspect, dispAspect, cropMode);
                float yRoot = (stageFill.layout.y + rtImg.layout.y + inElem * lay.height) / root.layout.height;
                yRoot = Mathf.Clamp(yRoot, 0.5f, 0.92f);
                if (Mathf.Abs(yRoot - floorFraction) > 0.003f)
                {
                    floorFraction = yRoot;
                    root.MarkDirtyRepaint();
                }
            };
            rtImg.RegisterCallback<GeometryChangedEvent>(_ => syncFraming());
            root.RegisterCallback<GeometryChangedEvent>(_ => syncFraming());

            // Badge futurista "3D · LIVE" (ou "3D · PRÉVIA" para modelos procedurais) no topo esquerdo (omitido quando ShowBadge == false)
            if (options.ShowBadge)
            {
                bool isMockModel = stage != null && stage.IsCurrentModelMock;
                var badge3d = new VisualElement { name = "item_3d_badge", pickingMode = PickingMode.Ignore };
                badge3d.AddToClassList("pd-3d-badge");
                badge3d.style.position = Position.Absolute;
                badge3d.style.top = options.CircularClip ? 16 : 6;
                badge3d.style.left = options.CircularClip ? 46 : 7;
                badge3d.style.flexDirection = FlexDirection.Row;
                badge3d.style.alignItems = Align.Center;
                badge3d.style.paddingLeft = 6;
                badge3d.style.paddingRight = 8;
                badge3d.style.paddingTop = 2;
                badge3d.style.paddingBottom = 2;
                badge3d.style.backgroundColor = new Color(0.057f, 0.057f, 0.057f, 0.86f);
                Color badgeBorder = isMockModel
                    ? new Color(1.00f, 0.78f, 0.34f, 0.72f)
                    : new Color(accent.r, accent.g, accent.b, 0.72f);
                SetBorder(badge3d, 1f, badgeBorder, 5f);

                var badgeDot = new VisualElement { pickingMode = PickingMode.Ignore };
                badgeDot.AddToClassList("pd-3d-badge-dot");
                badgeDot.style.width = 5;
                badgeDot.style.height = 5;
                badgeDot.style.marginRight = 5;
                badgeDot.style.backgroundColor = isMockModel
                    ? new Color(1.00f, 0.80f, 0.32f, 1f)
                    : new Color(0.28f, 0.98f, 1.00f, 1f);
                SetRadius(badgeDot, 3f);
                badge3d.Add(badgeDot);

                string badgeText = isMockModel
                    ? PlanetDiscover.Core.LocalizationCatalog.T("3D · PRÉVIA", "3D · PREVIEW")
                    : "3D · LIVE";
                var badgeLbl = new Label(badgeText) { pickingMode = PickingMode.Ignore };
                badgeLbl.AddToClassList("pd-3d-badge-label");
                badgeLbl.style.fontSize = 9f;
                badgeLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                badgeLbl.style.color = isMockModel
                    ? new Color(1.00f, 0.92f, 0.74f, 0.98f)
                    : new Color(0.90f, 0.97f, 1.00f, 0.98f);
                badge3d.Add(badgeLbl);
                root.Add(badge3d);

                if (!options.CircularClip)
                {
                    var studioTag = new Label("360° STUDIO") { name = "item_3d_studio_tag", pickingMode = PickingMode.Ignore };
                    studioTag.AddToClassList("pd-3d-studio-tag");
                    studioTag.style.position = Position.Absolute;
                    studioTag.style.top = 7;
                    studioTag.style.right = 10;
                    studioTag.style.fontSize = 8.5f;
                    studioTag.style.unityFontStyleAndWeight = FontStyle.Bold;
                    studioTag.style.color = new Color(accent.r * 0.55f + 0.35f, accent.g * 0.55f + 0.38f, accent.b * 0.55f + 0.42f, 0.68f);
                    root.Add(studioTag);
                }
            }

            Action expandAction = options.OnExpandRequested ?? (() =>
            {
                if (def != null) Item3DFullInspectorModal.OpenItem(def, accent);
                else Item3DFullInspectorModal.OpenItem(fallbackId, accent);
            });

            var state = new ViewportControllerState
            {
                ItemDef = def,
                OwnerKey = ownerKey,
                ClaimToken = claimToken,
                AccentColor = accent,
                Interactive = options.Interactive,
                ShowCompactToolbar = options.ShowCompactToolbar,
                Root = root,
                RenderImage = rtImg,
                OnExpand = expandAction
            };

            // Barra de ferramentas compacta de estúdio (criada somente quando ShowCompactToolbar == true)
            if (options.ShowCompactToolbar)
            {
                var toolbar = new VisualElement
                {
                    name = "item_3d_studio_toolbar",
                    pickingMode = PickingMode.Position
                };
                toolbar.AddToClassList("pd-3d-toolbar");
                toolbar.style.position = Position.Absolute;
                toolbar.style.left = options.CircularClip ? 26 : 6;
                toolbar.style.right = options.CircularClip ? 26 : 6;
                toolbar.style.bottom = options.CircularClip ? 14 : 5;
                toolbar.style.flexDirection = FlexDirection.Row;
                toolbar.style.alignItems = Align.Center;
                toolbar.style.justifyContent = Justify.Center;
                toolbar.style.display = options.Interactive ? DisplayStyle.Flex : DisplayStyle.None;

                state.ToolbarRow = toolbar;
                state.UndersideBtn = MakeStudioChipButton("▼ BASE", "Ver por baixo do item (-68°)", () =>
                {
                    stage.ToggleUndersideView();
                    SyncToolbarVisuals(state);
                });
                state.SpinBtn = MakeStudioChipButton("360°", "Ligar/pausar rotação automática", () =>
                {
                    stage.ToggleAutoSpin();
                    SyncToolbarVisuals(state);
                });
                state.LightBtn = MakeStudioChipButton("✦", "Alternar iluminação de estúdio (Estúdio / Cósmica / Forja)", () =>
                {
                    stage.CycleLightingPreset();
                    SyncToolbarVisuals(state);
                });
                var resetBtn = MakeStudioChipButton("R", "Resetar ângulo e zoom", () =>
                {
                    stage.ResetOrbit();
                    SyncToolbarVisuals(state);
                });
                var expandBtn = MakeStudioChipButton("FULL", "Abrir Visualizador 3D em Tela Cheia", () =>
                {
                    state.OnExpand?.Invoke();
                });

                toolbar.Add(state.UndersideBtn);
                toolbar.Add(state.SpinBtn);
                toolbar.Add(state.LightBtn);
                toolbar.Add(resetBtn);
                toolbar.Add(expandBtn);
                root.Add(toolbar);
            }

            // Faixa passiva de atalhos quando está no hover tooltip sem ALT fixado (omitida quando modo interativo sem barra)
            if (!options.Interactive || options.ShowCompactToolbar)
            {
                var passiveBar = new VisualElement { name = "item_3d_passive_hint_bar", pickingMode = PickingMode.Ignore };
                passiveBar.AddToClassList("pd-3d-passive-bar");
                passiveBar.style.position = Position.Absolute;
                passiveBar.style.left = 6;
                passiveBar.style.right = 6;
                passiveBar.style.bottom = 5;
                passiveBar.style.paddingLeft = 8;
                passiveBar.style.paddingRight = 8;
                passiveBar.style.paddingTop = 3;
                passiveBar.style.paddingBottom = 3;
                passiveBar.style.backgroundColor = new Color(0.048f, 0.048f, 0.048f, 0.88f);
                SetBorder(passiveBar, 1f, new Color(accent.r, accent.g, accent.b, 0.36f), 5f);
                passiveBar.style.display = !options.Interactive ? DisplayStyle.Flex : DisplayStyle.None;

                string hintTxt = string.IsNullOrEmpty(options.PassiveHintText)
                    ? "[ALT] Girar 3D · [V] Base · [F] Ampliar"
                    : options.PassiveHintText;
                var hintLbl = new Label(hintTxt) { pickingMode = PickingMode.Ignore };
                hintLbl.AddToClassList("pd-3d-passive-label");
                hintLbl.style.fontSize = 9.5f;
                hintLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                hintLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                hintLbl.style.color = new Color(0.78f, 0.93f, 1.00f, 0.96f);
                hintLbl.style.whiteSpace = WhiteSpace.NoWrap;
                passiveBar.Add(hintLbl);
                root.Add(passiveBar);
                state.PassiveHintBar = passiveBar;
            }

            root.userData = state;
            SyncToolbarVisuals(state);

            // Eventos de órbita 360° + inclinação por baixo (-88°..+88°) + zoom + duplo clique
            root.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (!state.Interactive) return;
                if (evt.button != 0 && evt.button != 1) return;
                // Evita capturar clique quando o jogador clicou num botão da barra inferior
                if (evt.target is Button) return;

                evt.StopPropagation();
                if (evt.button == 0)
                {
                    float now = Time.realtimeSinceStartup;
                    if (now - state.LastClickRealtime < 0.32f)
                    {
                        state.LastClickRealtime = 0f;
                        state.OnExpand?.Invoke();
                        return;
                    }
                    state.LastClickRealtime = now;
                }

                state.IsDragging = true;
                state.ActivePointerId = evt.pointerId;
                state.LastPointerPos = evt.position;
                root.CapturePointer(evt.pointerId);
            });

            root.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!state.Interactive || !state.IsDragging || evt.pointerId != state.ActivePointerId) return;
                evt.StopPropagation();
                Vector2 delta = (Vector2)evt.position - state.LastPointerPos;
                state.LastPointerPos = evt.position;
                stage.AddOrbitDelta(delta.x, delta.y);
                SyncToolbarVisuals(state);
            });

            root.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!state.IsDragging || evt.pointerId != state.ActivePointerId) return;
                evt.StopPropagation();
                state.IsDragging = false;
                state.ActivePointerId = -1;
                if (root.HasPointerCapture(evt.pointerId))
                    root.ReleasePointer(evt.pointerId);
            });

            root.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                state.IsDragging = false;
                state.ActivePointerId = -1;
            });

            root.RegisterCallback<WheelEvent>(evt =>
            {
                if (!state.Interactive) return;
                evt.StopPropagation();
                stage.AddZoomDelta(evt.delta.y);
            });

            // Repaint contínuo do RenderTexture no UI Toolkit (60 FPS mesmo com mouse parado)
            if (Application.isPlaying)
            {
                rtImg.schedule.Execute(() =>
                {
                    if (rtImg.panel != null && stage != null && stage.IsStageVisible)
                    {
                        if (rtImg.image != stage.StageTexture)
                            rtImg.image = stage.StageTexture;
                        syncFraming();
                        rtImg.MarkDirtyRepaint();
                    }
                }).Every(16);
            }

            // Liberação segura caso o painel pai seja fechado/removido
            root.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                if (LatestOwnerTokens.TryGetValue(state.OwnerKey, out int current) && current == state.ClaimToken)
                    Item3DInspectionStage.ReleaseOwnerIfExists(state.OwnerKey);
            });

            return root;
        }

        private static void SyncToolbarVisuals(ViewportControllerState st)
        {
            var stage = Item3DInspectionStage.Instance;
            if (st == null || stage == null) return;

            bool under = stage.PitchDegrees < -35f;
            if (st.UndersideBtn != null)
            {
                st.UndersideBtn.EnableInClassList("pd-3d-chip-btn--active", under);
                st.UndersideBtn.style.backgroundColor = under
                    ? new Color(0.262f, 0.262f, 0.262f, 0.95f)
                    : new Color(0.076f, 0.076f, 0.076f, 0.88f);
                SetBorder(st.UndersideBtn, 1f, under
                    ? new Color(0.32f, 0.96f, 1.00f, 0.98f)
                    : new Color(0.36f, 0.68f, 0.88f, 0.48f), 5f);
            }
            if (st.SpinBtn != null)
            {
                st.SpinBtn.EnableInClassList("pd-3d-chip-btn--active", stage.AutoSpinEnabled);
                st.SpinBtn.style.color = stage.AutoSpinEnabled
                    ? new Color(0.36f, 0.96f, 1.00f, 1f)
                    : new Color(0.68f, 0.74f, 0.82f, 0.90f);
            }
        }

        private static Button MakeStudioChipButton(string label, string tooltipText, Action onClick)
        {
            var btn = new Button(onClick)
            {
                text = label,
                tooltip = tooltipText,
                pickingMode = PickingMode.Position
            };
            btn.AddToClassList("pd-3d-chip-btn");
            btn.style.height = 21;
            btn.style.minWidth = 24;
            btn.style.paddingLeft = 6;
            btn.style.paddingRight = 6;
            btn.style.paddingTop = 0;
            btn.style.paddingBottom = 0;
            btn.style.marginLeft = 2;
            btn.style.marginRight = 2;
            btn.style.fontSize = 9.5f;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.color = new Color(0.90f, 0.96f, 1.00f, 0.96f);
            btn.style.backgroundColor = new Color(0.076f, 0.076f, 0.076f, 0.88f);
            SetBorder(btn, 1f, new Color(0.36f, 0.68f, 0.88f, 0.48f), 5f);
            btn.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            return btn;
        }

        /// <summary>
        /// Pinta o fundo de estúdio AAA sci-fi holográfico (sem círculos/discos decorativos):
        /// ciclorama suave de 14 faixas, brilho atmosférico na cor de raridade, piso holográfico em
        /// grade perspectiva abaixo do horizonte, micro-telemetria lateral e cantoneiras de câmera.
        /// </summary>
        internal static void PaintStudioBackdrop(Painter2D p, Rect r, Color accent, bool circularClip, float floorFraction = Item3DFraming.FloorFallbackFraction)
        {
            if (r.width < 12f || r.height < 12f) return;
            float w = r.width;
            float h = r.height;

            // 1. Base obsidiana espacial profunda
            p.fillColor = new Color(0.045f, 0.045f, 0.045f, 1f);
            FillRect(p, 0f, 0f, w, h);

            // 2. Ciclorama suave em 14 faixas horizontais + reflexo sutil da raridade atrás da peça (sem disco circular)
            const int bands = 14;
            float bandH = h / bands;
            for (int i = 0; i < bands; i++)
            {
                float t = (i + 0.5f) / bands;
                float distCenter = Mathf.Abs(t - 0.44f) * 2.0f;
                float lift = Mathf.Clamp01(1f - distCenter * distCenter);
                float studioLuma = lift * 0.068f;
                float tintStrength = lift * 0.055f;
                p.fillColor = new Color(
                    0.047f + studioLuma * 1.075f + accent.r * tintStrength,
                    0.047f + studioLuma * 1.075f + accent.g * tintStrength,
                    0.047f + studioLuma * 1.075f + accent.b * tintStrength,
                    1f);
                FillRect(p, 0f, i * bandH, w, bandH + 1f);
            }

            // 3. Piso holográfico em grade perspectiva abaixo do horizonte (profundidade 3D sci-fi AAA)
            float horizonY = h * Mathf.Clamp(floorFraction, 0.5f, 0.92f);
            float floorBotY = h - 2f;

            // Faixa de reflexo sutil do piso
            p.fillColor = new Color(0.027f, 0.027f, 0.027f, 0.62f);
            FillRect(p, 0f, horizonY, w, h - horizonY);

            // Linhas horizontais de profundidade na grade do piso
            float[] depthTs = { 0.14f, 0.38f, 0.68f };
            for (int d = 0; d < depthTs.Length; d++)
            {
                float gy = Mathf.Lerp(horizonY, floorBotY, depthTs[d]);
                float alpha = Mathf.Lerp(0.14f, 0.06f, depthTs[d]);
                p.strokeColor = new Color(accent.r, accent.g, accent.b, alpha);
                p.lineWidth = 1f;
                p.BeginPath();
                p.MoveTo(new Vector2(w * 0.04f, gy));
                p.LineTo(new Vector2(w * 0.96f, gy));
                p.Stroke();
            }

            // Linhas radiais convergentes para o centro do horizonte (grade perspectiva)
            if (!circularClip)
            {
                float cx = w * 0.5f;
                const int rays = 7;
                p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.11f);
                p.lineWidth = 1f;
                p.BeginPath();
                for (int i = 0; i < rays; i++)
                {
                    float u = (i / (float)(rays - 1)) * 2f - 1f; // -1..+1
                    float topX = cx + u * (w * 0.24f);
                    float botX = cx + u * (w * 0.62f);
                    p.MoveTo(new Vector2(topX, horizonY));
                    p.LineTo(new Vector2(botX, floorBotY));
                }
                p.Stroke();
            }

            // 4. Linha luminosa do horizonte de estúdio + destaque central
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.24f);
            p.lineWidth = 1.1f;
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.06f, horizonY));
            p.LineTo(new Vector2(w * 0.94f, horizonY));
            p.Stroke();

            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.52f);
            p.lineWidth = 1.5f;
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.28f, horizonY));
            p.LineTo(new Vector2(w * 0.72f, horizonY));
            p.Stroke();

            // 5. Vinheta superior sutil + filete especular no topo
            p.fillColor = new Color(0.019f, 0.019f, 0.019f, 0.30f);
            FillRect(p, 0f, 0f, w, h * 0.11f);

            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.34f);
            p.lineWidth = 1.2f;
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.22f, 1.5f));
            p.LineTo(new Vector2(w * 0.78f, 1.5f));
            p.Stroke();

            if (!circularClip)
            {
                // 6. Cantoneiras técnicas discretas de câmera HUD nos 4 cantos
                float m = 7f;
                float leg = Mathf.Min(13f, Mathf.Min(w, h) * 0.075f);
                p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.44f);
                p.lineWidth = 1.25f;
                p.BeginPath();
                // Top-left
                p.MoveTo(new Vector2(m, m + leg)); p.LineTo(new Vector2(m, m)); p.LineTo(new Vector2(m + leg, m));
                // Top-right
                p.MoveTo(new Vector2(w - m - leg, m)); p.LineTo(new Vector2(w - m, m)); p.LineTo(new Vector2(w - m, m + leg));
                // Bottom-left
                p.MoveTo(new Vector2(m, h - m - leg)); p.LineTo(new Vector2(m, h - m)); p.LineTo(new Vector2(m + leg, h - m));
                // Bottom-right
                p.MoveTo(new Vector2(w - m - leg, h - m)); p.LineTo(new Vector2(w - m, h - m)); p.LineTo(new Vector2(w - m, h - m - leg));
                p.Stroke();

                // 7. Micro-régua lateral de telemetria à direita
                p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.24f);
                p.lineWidth = 1f;
                p.BeginPath();
                float tickTop = h * 0.26f;
                float tickBot = h * 0.66f;
                int ticks = 7;
                for (int t = 0; t < ticks; t++)
                {
                    float ty = Mathf.Lerp(tickTop, tickBot, t / (float)(ticks - 1));
                    float tLen = (t == ticks / 2) ? 7f : 4f;
                    p.MoveTo(new Vector2(w - 4f - tLen, ty));
                    p.LineTo(new Vector2(w - 4f, ty));
                }
                p.Stroke();
            }
        }

        private static void FillRect(Painter2D p, float x, float y, float w, float h)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(x, y));
            p.LineTo(new Vector2(x + w, y));
            p.LineTo(new Vector2(x + w, y + h));
            p.LineTo(new Vector2(x, y + h));
            p.ClosePath();
            p.Fill();
        }

        internal static void SetBorder(VisualElement el, float width, Color color, float radius)
        {
            var s = el.style;
            s.borderTopWidth = width; s.borderBottomWidth = width;
            s.borderLeftWidth = width; s.borderRightWidth = width;
            s.borderTopColor = color; s.borderBottomColor = color;
            s.borderLeftColor = color; s.borderRightColor = color;
            SetRadius(el, radius);
        }

        internal static void SetRadius(VisualElement el, float radius)
        {
            var s = el.style;
            s.borderTopLeftRadius = radius; s.borderTopRightRadius = radius;
            s.borderBottomLeftRadius = radius; s.borderBottomRightRadius = radius;
        }
    }

    /// <summary>
    /// Modal de Estúdio 3D em Tela Ampla (estilo turntable profissional) para inspecionar qualquer item 3D
    /// em alta definição: girar 360°, olhar completamente por baixo (-88°) ou por cima (+88°), dar zoom e
    /// alternar iluminação de estúdio (Estúdio / Cósmica / Forja).
    /// </summary>
    public sealed class Item3DFullInspectorModal : MonoBehaviour
    {
        public const int ModalSortingOrder = 9965;
        private const string InputBlockerOwner = "Item3DFullInspectorModal";
        private const string StageOwnerKey = "Item3DFullInspectorModal";

        private static Item3DFullInspectorModal _instance;
        public static Item3DFullInspectorModal Instance => _instance;
        public static bool IsAnyOpen => _instance != null && _instance._isOpen;
        public static bool IsOpenOrClosedThisFrame =>
            IsAnyOpen || (_instance != null && _instance._closedFrame == Time.frameCount);

        private GameObject _docGo;
        private UIDocument _document;
        private PanelSettings _panelSettings;
        private VisualElement _scrim;
        private VisualElement _window;
        private VisualElement _stageHost;
        private Image _stageImage;
        private Label _titleLbl;
        private Label _metaLbl;
        private Label _telemetryLbl;
        private Label _descLbl;
        private Button _underBtn;
        private Button _spinBtn;
        private Button _lightBtn;

        private ItemDefinition _currentDef;
        private Color _currentAccent = new Color(0.28f, 0.90f, 1.00f, 1f);
        private float _floorFraction = Item3DFraming.FloorFallbackFraction;
        private bool _built;
        private bool _isOpen;
        private int _openedFrame = -1;
        private int _closedFrame = -1;
        private bool _isDragging;
        private int _dragPointerId = -1;
        private Vector2 _lastPointerPos;

        public static Item3DFullInspectorModal EnsureInstance()
        {
            if (_instance != null) return _instance;
            var host = new GameObject("Item3DFullInspectorModal_Host");
            if (Application.isPlaying) DontDestroyOnLoad(host);
            _instance = host.AddComponent<Item3DFullInspectorModal>();
            return _instance;
        }

        public static bool OpenItem(string itemId, Color? accentOverride = null)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return false;
            var def = ItemCatalog.Get(itemId);
            if (def != null) return OpenItem(def, accentOverride);
            if (!Item3DModelResolver.HasUi3DPreview(itemId)) return false;
            return EnsureInstance().OpenInternal(null, itemId, accentOverride);
        }

        public static bool OpenItem(ItemDefinition def, Color? accentOverride = null, int enhanceLevel = 0)
        {
            if (def == null || !Item3DModelResolver.HasUi3DPreview(def)) return false;
            return EnsureInstance().OpenInternal(def, def.Id, accentOverride, enhanceLevel);
        }

        private bool OpenInternal(ItemDefinition def, string fallbackId, Color? accentOverride, int enhanceLevel = 0)
        {
            var stage = Item3DInspectionStage.Instance;
            bool shown = def != null
                ? stage.TryShowItem(def, StageOwnerKey, resetPoseIfChanged: false)
                : stage.TryShowItem(fallbackId, StageOwnerKey, resetPoseIfChanged: false);
            if (!shown) return false;

            EnsureUi();
            _currentDef = def;
            _currentAccent = accentOverride ?? ResolveRarityAccent(def);
            _isOpen = true;
            _openedFrame = Time.frameCount;

            _titleLbl.text = def != null ? BlacksmithEnchantAndDismantleSystem.FormatWeaponNameWithEnhance(def.Name, enhanceLevel) : fallbackId;
            _titleLbl.style.color = _currentAccent;
            var holder = Item3DInspectionStage.UiHolderContext;
            int holderLevel = holder != null ? holder.Level : UniqueWeaponScalingSystem.MaxCharacterLevel;
            _metaLbl.text = BuildMetaLine(def, holderLevel);
            _descLbl.text = BuildFooterSummary(def);
            _stageImage.image = stage.StageTexture;
            // Tela cheia: reenquadra o item inteiro (zoom 1×, mantém yaw/pitch) para o formato real do palco.
            SyncStageFraming(stage, forceReframe: true);
            _stageHost.MarkDirtyRepaint();

            _scrim.style.display = DisplayStyle.Flex;
            UIInputBlocker.SetModalOpen(InputBlockerOwner, true);
            SyncButtonsAndTelemetry();
            return true;
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            _closedFrame = Time.frameCount;
            _isDragging = false;
            _dragPointerId = -1;
            if (_scrim != null) _scrim.style.display = DisplayStyle.None;
            UIInputBlocker.SetModalOpen(InputBlockerOwner, false);
            Item3DInspectionStage.ReleaseOwnerIfExists(StageOwnerKey);
        }

        private void OnDestroy()
        {
            UIInputBlocker.SetModalOpen(InputBlockerOwner, false);
            Item3DInspectionStage.ReleaseOwnerIfExists(StageOwnerKey);
            if (_document != null && _document.rootVisualElement != null)
                UIInputBlocker.UnregisterPanelRoot(_document.rootVisualElement);
            if (_docGo != null)
            {
                if (Application.isPlaying) Destroy(_docGo);
                else DestroyImmediate(_docGo);
            }
            if (_panelSettings != null)
            {
                if (Application.isPlaying) Destroy(_panelSettings);
                else DestroyImmediate(_panelSettings);
            }
            if (_instance == this) _instance = null;
        }

        private void Update()
        {
            if (!_isOpen) return;
            var stage = Item3DInspectionStage.Instance;
            if (_stageImage != null && stage != null)
            {
                if (_stageImage.image != stage.StageTexture) _stageImage.image = stage.StageTexture;
                _stageImage.MarkDirtyRepaint();
            }

            if (stage != null) SyncStageFraming(stage, forceReframe: false);

            if (Time.frameCount <= _openedFrame) return;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    Close();
                    return;
                }

                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float ox = 0f, oy = 0f;
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) ox -= 240f * dt;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) ox += 240f * dt;
                if (kb.upArrowKey.isPressed || kb.wKey.isPressed) oy += 210f * dt;
                if (kb.downArrowKey.isPressed || kb.sKey.isPressed) oy -= 210f * dt;
                if (Mathf.Abs(ox) > 0.01f || Mathf.Abs(oy) > 0.01f)
                    stage?.AddOrbitDelta(ox, oy);

                if (kb.vKey.wasPressedThisFrame) stage?.ToggleUndersideView();
                if (kb.tKey.wasPressedThisFrame) stage?.SnapToTopView();
                if (kb.rKey.wasPressedThisFrame) stage?.ResetOrbit();
                if (kb.lKey.wasPressedThisFrame) stage?.CycleLightingPreset();
                if (kb.spaceKey.wasPressedThisFrame) stage?.ToggleAutoSpin();
            }

            SyncButtonsAndTelemetry();
        }

        private void EnsureUi()
        {
            if (_built && _scrim != null && _docGo != null) return;

            UguiEventSystemBootstrap.Ensure();
            _docGo = new GameObject("Item3DFullInspectorModal_UIDoc");
            if (Application.isPlaying) DontDestroyOnLoad(_docGo);
            else if (gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(_docGo, gameObject.scene);

            _docGo.SetActive(false);
            _document = _docGo.AddComponent<UIDocument>();

            var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            _panelSettings = sharedPs != null ? Instantiate(sharedPs) : ScriptableObject.CreateInstance<PanelSettings>();
            if (_panelSettings.themeStyleSheet == null)
            {
                var defTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (defTheme != null) _panelSettings.themeStyleSheet = defTheme;
            }
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
            _panelSettings.sortingOrder = ModalSortingOrder;
            _document.panelSettings = _panelSettings;
            _docGo.SetActive(true);

            var root = _document.rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            UIInputBlocker.RegisterPanelRoot(root);

            _scrim = new VisualElement { name = "item_3d_full_modal_scrim", pickingMode = PickingMode.Position };
            _scrim.style.position = Position.Absolute;
            _scrim.style.left = 0; _scrim.style.right = 0; _scrim.style.top = 0; _scrim.style.bottom = 0;
            _scrim.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.88f);
            _scrim.style.alignItems = Align.Center;
            _scrim.style.justifyContent = Justify.Center;
            _scrim.style.display = DisplayStyle.None;
            _scrim.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == _scrim) Close();
            });

            _window = new VisualElement { name = "item_3d_full_modal_window", pickingMode = PickingMode.Position };
            _window.style.width = 980;
            _window.style.height = 820;
            _window.style.flexDirection = FlexDirection.Column;
            _window.style.backgroundColor = new Color(0.065f, 0.065f, 0.065f, 0.99f);
            _window.style.paddingLeft = 22; _window.style.paddingRight = 22;
            _window.style.paddingTop = 18; _window.style.paddingBottom = 18;
            Item3DViewportFactory.SetBorder(_window, 1.8f, new Color(0.28f, 0.84f, 0.98f, 0.62f), 14f);

            // Header
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.marginBottom = 12;

            var titleStack = new VisualElement();
            titleStack.style.flexDirection = FlexDirection.Column;
            titleStack.style.flexGrow = 1;

            var kicker = new Label("✦ VISUALIZADOR 3D DE ESTÚDIO · INSPEÇÃO 360° & BASE");
            kicker.style.fontSize = 11f;
            kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            kicker.style.color = new Color(0.42f, 0.90f, 1.00f, 0.90f);
            titleStack.Add(kicker);

            _titleLbl = new Label("ITEM 3D");
            _titleLbl.style.fontSize = 24f;
            _titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _titleLbl.style.marginTop = 2;
            titleStack.Add(_titleLbl);

            _metaLbl = new Label("");
            _metaLbl.style.fontSize = 12.5f;
            _metaLbl.style.color = new Color(0.72f, 0.80f, 0.90f, 0.95f);
            _metaLbl.style.marginTop = 2;
            titleStack.Add(_metaLbl);

            var closeBtn = new Button(Close) { text = "FECHAR (ESC)" };
            closeBtn.style.height = 36;
            closeBtn.style.paddingLeft = 16; closeBtn.style.paddingRight = 16;
            closeBtn.style.fontSize = 12.5f;
            closeBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            closeBtn.style.color = new Color(0.95f, 0.97f, 1.00f);
            closeBtn.style.backgroundColor = new Color(0.169f, 0.169f, 0.169f, 0.95f);
            Item3DViewportFactory.SetBorder(closeBtn, 1.2f, new Color(0.46f, 0.72f, 0.88f, 0.65f), 7f);

            header.Add(titleStack);
            header.Add(closeBtn);
            _window.Add(header);

            // Palco 3D Principal (estilo estúdio escuro grafite com interação direta 360° e visão por baixo)
            _stageHost = new VisualElement { name = "item_3d_full_stage_host", pickingMode = PickingMode.Position };
            _stageHost.style.flexGrow = 1;
            _stageHost.style.minHeight = 520;
            _stageHost.style.position = Position.Relative;
            _stageHost.style.overflow = Overflow.Hidden;
            _stageHost.style.marginBottom = 14;
            Item3DViewportFactory.SetBorder(_stageHost, 1.4f, new Color(0.32f, 0.78f, 0.96f, 0.42f), 10f);
            _stageHost.generateVisualContent += ctx =>
                Item3DViewportFactory.PaintStudioBackdrop(ctx.painter2D, _stageHost.contentRect, _currentAccent, false, _floorFraction);

            _stageImage = new Image
            {
                name = "item_3d_full_stage_image",
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Position
            };
            _stageImage.style.flexGrow = 1;
            _stageImage.style.flexShrink = 1;
            _stageImage.style.minHeight = 0;
            _stageHost.Add(_stageImage);

            _telemetryLbl = new Label("YAW 0° · PITCH +12° · ZOOM 1.0×") { pickingMode = PickingMode.Ignore };
            _telemetryLbl.style.position = Position.Absolute;
            _telemetryLbl.style.top = 12;
            _telemetryLbl.style.right = 14;
            _telemetryLbl.style.paddingLeft = 10; _telemetryLbl.style.paddingRight = 10;
            _telemetryLbl.style.paddingTop = 4; _telemetryLbl.style.paddingBottom = 4;
            _telemetryLbl.style.fontSize = 11f;
            _telemetryLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _telemetryLbl.style.color = new Color(0.76f, 0.92f, 1.00f, 0.95f);
            _telemetryLbl.style.backgroundColor = new Color(0.059f, 0.059f, 0.059f, 0.78f);
            Item3DViewportFactory.SetBorder(_telemetryLbl, 1f, new Color(0.30f, 0.80f, 0.96f, 0.36f), 5f);
            _stageHost.Add(_telemetryLbl);

            _stageHost.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0 && evt.button != 1) return;
                evt.StopPropagation();
                _isDragging = true;
                _dragPointerId = evt.pointerId;
                _lastPointerPos = evt.position;
                _stageHost.CapturePointer(evt.pointerId);
            });
            _stageHost.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!_isDragging || evt.pointerId != _dragPointerId) return;
                evt.StopPropagation();
                Vector2 delta = (Vector2)evt.position - _lastPointerPos;
                _lastPointerPos = evt.position;
                Item3DInspectionStage.Instance?.AddOrbitDelta(delta.x * 1.1f, delta.y * 1.1f);
            });
            _stageHost.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!_isDragging || evt.pointerId != _dragPointerId) return;
                evt.StopPropagation();
                _isDragging = false;
                _dragPointerId = -1;
                if (_stageHost.HasPointerCapture(evt.pointerId))
                    _stageHost.ReleasePointer(evt.pointerId);
            });
            _stageHost.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                _isDragging = false;
                _dragPointerId = -1;
            });
            _stageHost.RegisterCallback<WheelEvent>(evt =>
            {
                evt.StopPropagation();
                Item3DInspectionStage.Instance?.AddZoomDelta(evt.delta.y);
            });

            _window.Add(_stageHost);

            // Barra de presets de câmera e iluminação de estúdio
            var controlsBar = new VisualElement { name = "item_3d_full_controls_bar" };
            controlsBar.style.flexDirection = FlexDirection.Row;
            controlsBar.style.alignItems = Align.Center;
            controlsBar.style.justifyContent = Justify.Center;
            controlsBar.style.marginBottom = 12;

            controlsBar.Add(MakeStudioActionButton("FRENTE", () => Item3DInspectionStage.Instance?.ResetOrbit()));
            _underBtn = MakeStudioActionButton("▼ POR BAIXO [V]", () => Item3DInspectionStage.Instance?.ToggleUndersideView());
            controlsBar.Add(_underBtn);
            controlsBar.Add(MakeStudioActionButton("▲ POR CIMA [T]", () => Item3DInspectionStage.Instance?.SnapToTopView()));
            _spinBtn = MakeStudioActionButton("AUTO-GIRAR", () => Item3DInspectionStage.Instance?.ToggleAutoSpin());
            controlsBar.Add(_spinBtn);
            _lightBtn = MakeStudioActionButton("✦ LUZ: ESTÚDIO", () => Item3DInspectionStage.Instance?.CycleLightingPreset());
            controlsBar.Add(_lightBtn);
            controlsBar.Add(MakeStudioActionButton("RESETAR [R]", () => Item3DInspectionStage.Instance?.ResetOrbit()));
            _window.Add(controlsBar);

            // Rodapé informativo + legenda de controle
            var footer = new VisualElement();
            footer.style.paddingTop = 10;
            footer.style.borderTopWidth = 1f;
            footer.style.borderTopColor = new Color(0.32f, 0.78f, 0.96f, 0.22f);
            footer.style.flexDirection = FlexDirection.Column;

            _descLbl = new Label("");
            _descLbl.style.fontSize = 12.5f;
            _descLbl.style.color = new Color(0.84f, 0.89f, 0.95f, 0.95f);
            _descLbl.style.whiteSpace = WhiteSpace.Normal;
            _descLbl.style.marginBottom = 6;
            footer.Add(_descLbl);

            var controlsLegend = new Label("Arraste Esq./Dir.: Girar 360° e Ver Por Baixo  ·  Scroll: Zoom  ·  Setas/WASD: Órbita  ·  [V] Por Baixo  ·  [T] Topo  ·  [L] Luz  ·  [ESC] Fechar");
            controlsLegend.style.fontSize = 11f;
            controlsLegend.style.unityFontStyleAndWeight = FontStyle.Bold;
            controlsLegend.style.color = new Color(0.50f, 0.84f, 0.96f, 0.90f);
            footer.Add(controlsLegend);

            _window.Add(footer);
            _scrim.Add(_window);
            root.Add(_scrim);
            _built = true;
        }

        /// <summary>Informa ao palco o formato real da imagem (ScaleToFit) e posiciona a grade do chão logo abaixo do item.</summary>
        private void SyncStageFraming(Item3DInspectionStage stage, bool forceReframe)
        {
            if (_stageImage == null || _stageHost == null) return;
            Rect lay = _stageImage.layout;
            if (!(lay.width > 4f && lay.height > 4f) || _stageHost.layout.height < 4f)
            {
                if (forceReframe) stage.ReframeToFit();
                return;
            }
            float dispAspect = lay.width / lay.height;
            stage.SetDisplayInfo(dispAspect, false);
            if (forceReframe) stage.ReframeToFit();
            float inElem = Item3DFraming.MapTextureYToElement(stage.FloorFractionInTexture, stage.TextureAspect, dispAspect, false);
            float y = Mathf.Clamp((lay.y + inElem * lay.height) / _stageHost.layout.height, 0.5f, 0.92f);
            if (Mathf.Abs(y - _floorFraction) > 0.003f)
            {
                _floorFraction = y;
                _stageHost.MarkDirtyRepaint();
            }
        }

        private void SyncButtonsAndTelemetry()
        {
            var stage = Item3DInspectionStage.Instance;
            if (stage == null) return;

            int yaw = Mathf.RoundToInt(Mathf.Repeat(stage.YawDegrees, 360f));
            int pitch = Mathf.RoundToInt(stage.PitchDegrees);
            float zoomFactor = stage.FitDistance / Mathf.Max(0.25f, stage.CameraDistance);
            string angleTag = pitch <= -35 ? " (POR BAIXO)" : (pitch >= 40 ? " (TOPO)" : "");
            if (_telemetryLbl != null)
                _telemetryLbl.text = $"YAW {yaw}°  ·  PITCH {pitch:+#;-#;0}°{angleTag}  ·  ZOOM {zoomFactor:F1}×";

            if (_underBtn != null)
            {
                bool under = stage.PitchDegrees < -35f;
                _underBtn.style.backgroundColor = under
                    ? new Color(0.313f, 0.313f, 0.313f, 0.96f)
                    : new Color(0.128f, 0.128f, 0.128f, 0.95f);
                Item3DViewportFactory.SetBorder(_underBtn, 1.2f, under
                    ? new Color(0.32f, 0.96f, 1.00f, 0.96f)
                    : new Color(0.38f, 0.50f, 0.64f, 0.56f), 6f);
            }
            if (_spinBtn != null)
            {
                _spinBtn.text = stage.AutoSpinEnabled ? "GIRANDO: ON" : "GIRANDO: OFF";
            }
            if (_lightBtn != null)
            {
                string lightName = stage.LightingPreset switch
                {
                    Item3DLightingPreset.CosmicCyan => "CÓSMICA",
                    Item3DLightingPreset.ForgeWarm => "FORJA",
                    _ => "ESTÚDIO"
                };
                _lightBtn.text = "✦ LUZ: " + lightName;
            }
        }

        private static Button MakeStudioActionButton(string text, Action onClick)
        {
            var btn = new Button(onClick) { text = text };
            btn.style.height = 34;
            btn.style.paddingLeft = 12; btn.style.paddingRight = 12;
            btn.style.marginLeft = 4; btn.style.marginRight = 4;
            btn.style.fontSize = 11.5f;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.color = new Color(0.92f, 0.96f, 1.00f, 0.98f);
            btn.style.backgroundColor = new Color(0.128f, 0.128f, 0.128f, 0.95f);
            Item3DViewportFactory.SetBorder(btn, 1.2f, new Color(0.38f, 0.50f, 0.64f, 0.56f), 6f);
            return btn;
        }

        private static Color ResolveRarityAccent(ItemDefinition def)
        {
            if (def == null) return new Color(0.34f, 0.90f, 1.00f, 1f);
            if (def.IsHistorical)
                return new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            return def.RarityTier switch
            {
                EquipmentRarityTier.BossUnique => new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 1f),
                EquipmentRarityTier.Unique => CosmicTheme.RarityColor(EquipmentRarityTier.Unique),
                EquipmentRarityTier.UltraLegendary => new Color(1.00f, 0.72f, 0.24f, 1f),
                EquipmentRarityTier.Legendary => new Color(1.00f, 0.80f, 0.34f, 1f),
                EquipmentRarityTier.Epic => new Color(0.76f, 0.48f, 1.00f, 1f),
                EquipmentRarityTier.Rare => new Color(0.32f, 0.76f, 1.00f, 1f),
                _ => new Color(0.84f, 0.92f, 0.98f, 1f)
            };
        }

        private static string BuildMetaLine(ItemDefinition def)
            => BuildMetaLine(def, UniqueWeaponScalingSystem.MaxCharacterLevel);

        private static string BuildMetaLine(ItemDefinition def, int holderLevel)
        {
            if (def == null) return "Modelo 3D";
            string tierPart = def.IsHistorical
                ? HistoricalItemRules.TierLabel(true)
                : (def.RarityTier == EquipmentRarityTier.BossUnique ? BossUniqueItemRules.TierLabel(true) : def.RarityTier.ToString());
            string weightPart = def.IsHistorical
                ? "0,0 kg · 0 espaços"
                : $"{def.Weight:F1} kg";
            var parts = new List<string>(6) { tierPart, weightPart };
            int bonusAtk = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusAtk, holderLevel);
            int bonusMag = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMag, holderLevel);
            int bonusDef = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusDef, holderLevel);
            int bonusMDef = UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMDef, holderLevel);
            if (bonusAtk > 0) parts.Add($"ATQ +{bonusAtk}");
            if (bonusMag > 0) parts.Add($"MAG +{bonusMag}");
            if (bonusDef > 0) parts.Add($"DEF +{bonusDef}");
            if (bonusMDef > 0) parts.Add($"DEF.M +{bonusMDef}");
            return string.Join("  ·  ", parts);
        }

        private static string BuildFooterSummary(ItemDefinition def)
        {
            if (def == null) return "Inspecione cada detalhe em 360° e por baixo no estúdio 3D.";
            return string.IsNullOrWhiteSpace(def.Description)
                ? $"Modelo 3D ativo ({def.Id}). Arraste para girar 360° ou incline para inspecionar a parte inferior."
                : def.Description;
        }
    }
}
