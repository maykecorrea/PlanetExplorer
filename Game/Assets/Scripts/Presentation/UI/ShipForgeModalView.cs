using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painel AAA completo da **Forja Espacial** do Hangar 360° (UI Toolkit + <c>UI/ShipForgeModal.uss</c> + <c>Painter2D</c>):
    /// - Fabrica todos os 13 módulos exclusivos da Nave-Mãe consumindo Metais, Minerais e Soberanos
    ///   (com moeda oficial <see cref="CosmicTheme.IconSovereignCoin3D"/> e ZERO texto de "compra").
    /// - Exibe faixa ativa dos 4 slots instalados na Nave-Mãe + Poder de Combate total + comparação numérica (delta) ao vivo.
    /// - Bloqueia os 9 módulos Raros/Épicos/Lendários por Blueprints (<c>bp_ship_*</c>) dropados por monstros, chefes e naves orbitais.
    /// - Recicla Blueprints duplicados (individual ou em lote) e funde módulos sobressalentes no cadinho (retorno de 45%).
    /// - Aciona surto visual na Forja 3D (<see cref="HangarForgeLavaVfxController.TriggerForgeCraftBurst"/>) ao forjar ou decodificar.
    /// - Inclui 6 sub-modais AAA emoldurados:
    ///   1) Confirmação de Forja (com ícones reais de recursos, delta de PC e opção "Equipar imediatamente na Nave");
    ///   2) Resultado Épico da Forja (com explosão radial + partículas Painter2D e botão rápido "Equipar na Nave");
    ///   3) Decodificação de Blueprint (com feixe scanner holográfico ciano e prévia de custos);
    ///   4) Guia Tático de Drops de Blueprints (3 cartões de taxas + tabela dos 9 projetos com atalho direto);
    ///   5) Confirmação de Fundição de Módulo Sobressalente (retorno 45% de Metais/Minerais/SOB);
    ///   6) Resultado da Decodificação de Blueprint (Sucesso ou Falha com brasão PNG real, aura volumétrica, diagnóstico e atalho direto).
    /// </summary>
    public sealed class ShipForgeModalView : MonoBehaviour
    {
        public const string StyleSheetResourcePath = "UI/ShipForgeModal";
        public const string BgSanctumResourcePath = "Textures/UI/ShipForge/bg_ship_forge_sanctum";
        public const string OuterFrameResourcePath = "Textures/UI/ShipForge/frame_ship_forge_modal";
        public const string SlimAnuOuterFrameResourcePath = "Textures/UI/ShipForge/frame_ship_forge_anu_slim";
        public const string SubModalFrameResourcePath = "Textures/UI/ShipForge/frame_ship_forge_blueprint_modal";
        public const string CardUnlockedFrameResourcePath = "Textures/UI/ShipForge/frame_ship_forge_card_unlocked";
        public const string CardLockedFrameResourcePath = "Textures/UI/ShipForge/frame_ship_forge_card_locked";
        public const string CraftBtnResourcePath = "Textures/UI/ShipForge/btn_ship_forge_craft";
        public const string UnlockBtnResourcePath = "Textures/UI/ShipForge/btn_ship_forge_unlock";
        public const string EmblemResourcePath = "Textures/UI/ShipForge/icon_ship_forge_emblem";
        public const string ResultBurstResourcePath = "Textures/UI/ShipForge/vfx_ship_forge_result_burst";
        public const string DwarfHammerResourcePath = "Textures/UI/ShipForge/hammer_dwarf_forge_strike";
        public const string DecodeTransitionVideoFileName = "ship_forge_blueprint_decode_transition.mp4";
        public const string DecodeSuccessCrestResourcePath = "Textures/UI/SaveSlots/icon_saveload_success_crest";
        public const string DecodeErrorCrestResourcePath = "Textures/UI/SaveSlots/icon_saveload_error_crest";
        public const string DecodeSuccessAuraResourcePath = "Textures/UI/SaveSlots/vfx_saveload_aura_success";
        public const string DecodeErrorAuraResourcePath = "Textures/UI/SaveSlots/vfx_saveload_aura_error";
        public const string BlueprintRareIconPath = ShipForgeBlueprintSystem.BlueprintIconRarePath;
        public const string BlueprintEpicIconPath = ShipForgeBlueprintSystem.BlueprintIconEpicPath;
        public const string BlueprintLegendaryIconPath = ShipForgeBlueprintSystem.BlueprintIconLegendaryPath;

        public const string MetalsIconPath = "Textures/UI/Items/res_metals";
        public const string MineralsIconPath = "Textures/UI/Items/res_minerals";
        public const string SovereignsIconPath = CosmicTheme.IconSovereignCoin3D;
        public const string StarOrnamentIconPath = "Textures/UI/Common/icon_ui_star_ornament";

        private static void ApplyStarButtonIcon(
            Button btn, string labelText, Color textColor, float fontSize, float letterSpacing,
            float iconSize = 13f, float gap = 5f, bool wrapText = false, bool strongShadow = false)
        {
            CosmicUi.SetButtonIconAndText(btn, StarOrnamentIconPath, labelText, iconSize, gap);
            var lbl = btn.Q<Label>("pd_btn_png_label");
            if (lbl == null) return;
            lbl.style.color = textColor;
            lbl.style.fontSize = fontSize;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.letterSpacing = letterSpacing;
            if (wrapText)
            {
                lbl.style.whiteSpace = WhiteSpace.Normal;
                lbl.style.flexShrink = 1;
            }
            if (strongShadow)
            {
                lbl.style.textShadow = new TextShadow { offset = new Vector2(0f, 2f), blurRadius = 5f, color = new Color(18f / 255f, 6f / 255f, 0f, 0.98f) };
            }
        }

        private static void AttachLeadingBadgeStar(Label lbl, float iconSize = 10f, float leftPx = 7f, float topPx = 4f)
        {
            var icon = CosmicUi.CreateInlineImageIcon(StarOrnamentIconPath, iconSize, "sf_badge_star_icon");
            if (icon == null) return;
            lbl.style.paddingLeft = leftPx + iconSize + 5f;
            icon.style.position = Position.Absolute;
            icon.style.left = leftPx;
            icon.style.top = topPx;
            lbl.Add(icon);
        }

        private static VisualElement WrapKickerWithStarOrnaments(Label kicker, float iconSize = 13f)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.Center;
            var lead = CosmicUi.CreateInlineImageIcon(StarOrnamentIconPath, iconSize, "sf_kicker_star_left");
            if (lead != null) { lead.style.marginRight = 6f; row.Add(lead); }
            row.Add(kicker);
            var trail = CosmicUi.CreateInlineImageIcon(StarOrnamentIconPath, iconSize, "sf_kicker_star_right");
            if (trail != null) { trail.style.marginLeft = 6f; row.Add(trail); }
            return row;
        }

        private enum ForgeTabFilter
        {
            All = 0,
            Weapons = 1,
            ForceField = 2,
            WarpDrive = 3,
            RegenAi = 4,
            Blueprints = 5
        }

        private enum SubModalKind
        {
            None = 0,
            ConfirmForge = 1,
            ForgeResult = 2,
            BlueprintUnlock = 3,
            DropGuide = 4,
            ConfirmSmelt = 5,
            BlueprintDecodeResult = 6
        }

        private enum CtaFxMode
        {
            None = 0,
            MoltenForge = 1,
            AnuCipher = 2
        }

        private struct BurstParticle
        {
            public Vector2 Pos;
            public Vector2 Vel;
            public float Age;
            public float Life;
            public float Size;
            public float Rot;
            public float RotSpeed;
            public float Gravity;
            public float Drag;
            public int Kind; // 0=streak spark, 1=molten ember, 2=gold shard, 3=smoke puff, 4=cyan photon
            public Color Color;
        }

        private struct AnuGlyph
        {
            public Vector2 Pos;
            public Vector2 Vel;
            public float Age;
            public float Life;
            public float Size;
            public float Rot;
            public float RotSpeed;
            public int Variant;
            public bool IsGold;
            public float MaxAlpha;
        }

        private static readonly Dictionary<string, Texture2D> TexCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private UIThemeAndPanelManager _uiTheme;
        private GameObject _standaloneDocGo;
        private UIDocument _standaloneDocument;
        private PanelSettings _standalonePanelSettings;
        private StyleSheet _sheet;

        private GameSession _session;
        private Action _onClose;
        private Action _onOpenShipEquipment;
        private Action _onStateMutated;

        private VisualElement _backdrop;
        private VisualElement _shell;
        private Label _metalsValLbl;
        private Label _mineralsValLbl;
        private Label _goldValLbl;
        private Label _bpProgressLbl;
        private Button _recycleAllBtn;
        private VisualElement _loadoutSlotsHost;
        private Label _shipPowerValLbl;
        private VisualElement _tabsHost;
        private VisualElement _recipeGridHost;

        private VisualElement _showcaseBox;
        private VisualElement _showcaseVfxCanvas;
        private Image _showcaseBurstImg;
        private Image _showcaseFrameImg;
        private Image _showcaseIconImg;
        private VisualElement _inspBadgesRow;
        private Label _inspNameLbl;
        private Label _inspDescLbl;
        private Label _inspStatsLbl;
        private Label _inspCompareLbl;
        private VisualElement _inspDeltaStrip;

        private VisualElement _bpStatusBox;
        private Image _bpStatusIconImg;
        private Label _bpStatusTitleLbl;
        private Label _bpStatusSubLbl;
        private Button _bpStatusActionBtn;

        private Label _matShortfallLbl;
        private VisualElement _matGridHost;
        private Label _feedbackLbl;
        private VisualElement _mainCtaBackCanvas;
        private Button _primaryCtaBtn;
        private Button _equipNowBtn;
        private Button _smeltSpareBtn;
        private CtaFxMode _mainCtaMode = CtaFxMode.MoltenForge;
        private bool _mainCtaHovered;
        private float _mainCtaHoverSmooth;
        private readonly List<AnuGlyph> _mainAnuGlyphs = new List<AnuGlyph>(32);
        private float _mainGlyphSpawnAccum;

        private VisualElement _subModalBackdrop;
        private VisualElement _subModalCard;
        private VisualElement _subModalBg;
        private VisualElement _subModalVfxCanvas;
        private VisualElement _subModalContent;
        private VisualElement _subModalBurstCanvas;
        private Image _hammerStrikeImg;

        private VisualElement _subCtaBackCanvas;
        private Button _subCtaBtn;
        private CtaFxMode _subCtaMode = CtaFxMode.None;
        private bool _subCtaHovered;
        private float _subCtaHoverSmooth;
        private float _subAnuBurstBoost;
        private readonly List<AnuGlyph> _subAnuGlyphs = new List<AnuGlyph>(48);
        private float _subGlyphSpawnAccum;

        private bool _hammerStrikeActive;
        private float _hammerStrikeTime;
        private bool _hammerImpactFired;
        private bool _hammerActionExecuted;
        private Vector2 _hammerImpactPos;
        private Button _hammerTargetBtn;
        private Action _hammerPendingAction;
        private float _shockwaveAge = -1f;
        private Vector2 _shockwaveOrigin;
        private float _cardShakeTime;
        private readonly List<BurstParticle> _burstParticles = new List<BurstParticle>(160);

        private VisualElement _decodeVideoOverlay;
        private Image _decodeVideoImg;
        private VideoPlayer _decodeVideoPlayer;
        private RenderTexture _decodeVideoRt;
        private bool _isDecodeVideoPlaying;
        private string _pendingDecodeItemId;
        private float _decodeVideoElapsed;

        private IVisualElementScheduledItem _vfxAnimSchedule;
        private float _vfxAnimTime;
        private bool _showcaseSelectedIsHolo;

        private ForgeTabFilter _activeTab = ForgeTabFilter.All;
        private SubModalKind _activeSubModal = SubModalKind.None;
        private bool _lastDecodeResultSuccess;
        private string _selectedItemId = "ship_wpn_twin_laser";
        private bool _autoEquipOnForge = true;
        private string _feedbackMsg = "";
        private bool _feedbackIsError;
        private bool _built;

        public bool IsReady => _built && _backdrop != null && _backdrop.parent != null;
        public bool IsOpen => IsReady && _backdrop.style.display == DisplayStyle.Flex;
        public bool IsAnySubModalOpen => _activeSubModal != SubModalKind.None;
        public bool IsDecodeResultModalOpen => _activeSubModal == SubModalKind.BlueprintDecodeResult;
        public bool LastDecodeResultSucceeded => _lastDecodeResultSuccess;
        public string SelectedRecipeItemId => _selectedItemId;

        public void Initialize(
            UIThemeAndPanelManager uiTheme,
            Action onClose,
            Action onOpenShipEquipment = null,
            Action onStateMutated = null)
        {
            _uiTheme = uiTheme != null
                ? uiTheme
                : (GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>());
            _onClose = onClose;
            _onOpenShipEquipment = onOpenShipEquipment;
            _onStateMutated = onStateMutated;
            EnsureBuilt();
            Hide();
        }

        public void Open(GameSession session, string preselectItemId = null)
        {
            _session = session;
            EnsureBuilt();
            if (_backdrop == null) return;

            if (!string.IsNullOrEmpty(preselectItemId) && ShipForgeBlueprintSystem.GetRecipeByItemId(preselectItemId) != null)
                _selectedItemId = preselectItemId;
            else if (ShipForgeBlueprintSystem.GetRecipeByItemId(_selectedItemId) == null)
                _selectedItemId = "ship_wpn_twin_laser";

            _activeTab = ForgeTabFilter.All;
            CloseSubModal();
            _feedbackMsg = LocalizationCatalog.T(
                "Forje todos os módulos exclusivos da Nave aqui usando Metais, Minerais e Soberanos.",
                "Forge all exclusive Ship modules here using Metals, Minerals & Sovereigns.");
            _feedbackIsError = false;

            RefreshAll();
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            UIInputBlocker.RegisterPickArea(_backdrop);
            SfxBus.RaisePanel("ship_forge", true);

            StartAmbientVfxLoop();

            if (_shell != null)
            {
                if (Application.isPlaying)
                {
                    _shell.AddToClassList("sf-shell--entering");
                    _shell.schedule.Execute(() => _shell?.RemoveFromClassList("sf-shell--entering")).ExecuteLater(16);
                }
                else
                {
                    _shell.RemoveFromClassList("sf-shell--entering");
                }
            }
        }

        public void Hide()
        {
            StopAmbientVfxLoop();
            StopAndHideDecodeVideo();
            CloseSubModal();
            if (_backdrop != null)
            {
                bool wasOpen = _backdrop.style.display == DisplayStyle.Flex;
                _backdrop.style.display = DisplayStyle.None;
                UIInputBlocker.UnregisterPickArea(_backdrop);
                if (wasOpen) SfxBus.RaisePanel("ship_forge", false);
            }
        }

        /// <summary>Fecha o sub-modal ativo primeiro; se não houver sub-modal aberto, fecha o painel da Forja.</summary>
        public void HandleEscape()
        {
            if (_hammerStrikeActive) return;
            if (_isDecodeVideoPlaying)
            {
                FinishDecodeTransitionVideo();
                return;
            }
            if (IsAnySubModalOpen)
            {
                CloseSubModal();
                return;
            }
            RequestClose();
        }

        public void RequestClose()
        {
            if (_hammerStrikeActive) return;
            Hide();
            _onClose?.Invoke();
        }

        private void OnDestroy()
        {
            StopAmbientVfxLoop();
            DisposeDecodeVideo();
            if (_backdrop != null)
            {
                UIInputBlocker.UnregisterPickArea(_backdrop);
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }
            if (_standaloneDocument != null && _standaloneDocument.rootVisualElement != null)
                UIInputBlocker.UnregisterPanelRoot(_standaloneDocument.rootVisualElement);
            if (_standaloneDocGo != null)
            {
                if (Application.isPlaying) Destroy(_standaloneDocGo);
                else DestroyImmediate(_standaloneDocGo);
                _standaloneDocGo = null;
                _standaloneDocument = null;
            }
            if (_standalonePanelSettings != null)
            {
                if (Application.isPlaying) Destroy(_standalonePanelSettings);
                else DestroyImmediate(_standalonePanelSettings);
                _standalonePanelSettings = null;
            }
            _built = false;
        }

        // =========================================================================
        // CONSTRUÇÃO DA HIERARQUIA UI TOOLKIT
        // =========================================================================
        private VisualElement ResolveHostRoot()
        {
            if (_uiTheme == null)
                _uiTheme = GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>();

            if (_uiTheme != null)
            {
                _uiTheme.EnsureInitialized();
                if (_uiTheme.Root != null)
                    return _uiTheme.Root;
            }

            if (_standaloneDocGo == null)
            {
                _standaloneDocGo = new GameObject("ShipForgeModal_UIDoc");
                if (gameObject.scene.IsValid())
                    SceneManager.MoveGameObjectToScene(_standaloneDocGo, gameObject.scene);
                _standaloneDocGo.SetActive(false);
                _standaloneDocument = _standaloneDocGo.AddComponent<UIDocument>();

                var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
                _standalonePanelSettings = sharedPs != null
                    ? Instantiate(sharedPs)
                    : ScriptableObject.CreateInstance<PanelSettings>();
                if (_standalonePanelSettings.themeStyleSheet == null)
                {
                    var defaultTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                    if (defaultTheme != null) _standalonePanelSettings.themeStyleSheet = defaultTheme;
                }
                _standalonePanelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                _standalonePanelSettings.referenceResolution = new Vector2Int(1920, 1080);
                _standalonePanelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                _standalonePanelSettings.match = 0.5f;
                _standalonePanelSettings.sortingOrder = 268;
                _standaloneDocument.panelSettings = _standalonePanelSettings;
                _standaloneDocGo.SetActive(true);
            }

            var root = _standaloneDocument != null ? _standaloneDocument.rootVisualElement : null;
            if (root != null)
            {
                root.pickingMode = PickingMode.Ignore;
                root.style.position = Position.Relative;
                root.style.flexGrow = 1;
                root.style.width = Length.Percent(100);
                root.style.height = Length.Percent(100);
                UIInputBlocker.RegisterPanelRoot(root);
            }
            return root;
        }

        private void EnsureBuilt()
        {
            if (_built && _backdrop != null && _backdrop.parent != null)
                return;

            var hostRoot = ResolveHostRoot();
            if (hostRoot == null) return;

            if (_sheet == null)
                _sheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
            if (_sheet != null && !hostRoot.styleSheets.Contains(_sheet))
                hostRoot.styleSheets.Add(_sheet);

            if (_backdrop != null)
            {
                UIInputBlocker.UnregisterPickArea(_backdrop);
                _backdrop.RemoveFromHierarchy();
                _backdrop = null;
            }

            _backdrop = new VisualElement { name = "ShipForgeModalBackdrop" };
            _backdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            _backdrop.AddToClassList(SolidTextBackdrop.SkipClass);
            _backdrop.pickingMode = PickingMode.Position;
            _backdrop.style.display = DisplayStyle.None;
            if (_sheet != null) _backdrop.styleSheets.Add(_sheet);

            _backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == _backdrop) HandleEscape();
            });

            _shell = new VisualElement { name = "ShipForgeShell" };
            _shell.AddToClassList("sf-shell");

            var bgTex = LoadTex(BgSanctumResourcePath);
            if (bgTex != null)
            {
                var bgEl = new VisualElement { name = "ShipForgeBgSanctum", pickingMode = PickingMode.Ignore };
                bgEl.AddToClassList("sf-bg-sanctum");
                bgEl.style.backgroundImage = new StyleBackground(bgTex);
                _shell.Add(bgEl);
            }
            var scrim = new VisualElement { pickingMode = PickingMode.Ignore };
            scrim.AddToClassList("sf-bg-scrim");
            _shell.Add(scrim);

            var window = new VisualElement { name = "ShipForgeWindow" };
            window.AddToClassList("sf-window");
            BuildHeader(window);
            BuildActiveLoadoutStrip(window);
            BuildToolbar(window);
            BuildBody(window);
            _shell.Add(window);

            // Moldura fina cósmica ANU em tela cheia sobreposta às bordas externas (100% click-through)
            var frameTex = LoadTex(SlimAnuOuterFrameResourcePath) ?? LoadTex(OuterFrameResourcePath);
            if (frameTex != null)
            {
                var frameImg = new Image
                {
                    name = "ShipForgeOuterFrame",
                    image = frameTex,
                    scaleMode = ScaleMode.StretchToFill,
                    pickingMode = PickingMode.Ignore
                };
                frameImg.AddToClassList("sf-outer-frame");
                _shell.Add(frameImg);
            }

            BuildSubModalHost(_shell);

            _backdrop.Add(_shell);
            hostRoot.Add(_backdrop);
            _built = true;
        }

        private void BuildHeader(VisualElement parent)
        {
            var header = new VisualElement();
            header.AddToClassList("sf-header");

            var left = new VisualElement();
            left.AddToClassList("sf-header-left");

            var emblemTex = LoadTex(EmblemResourcePath);
            if (emblemTex != null)
            {
                var emblem = new Image { image = emblemTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                emblem.AddToClassList("sf-emblem");
                left.Add(emblem);
            }

            var titleCol = new VisualElement();
            titleCol.AddToClassList("sf-title-col");
            var kicker = new Label(LocalizationCatalog.T("HANGAR ESPACIAL 360° · FUNDIÇÃO & BLUEPRINTS", "360° SPACE HANGAR · FOUNDRY & BLUEPRINTS"));
            kicker.AddToClassList("sf-kicker");
            var title = new Label(LocalizationCatalog.T("FORJA ESPACIAL", "SHIP FORGE"));
            title.AddToClassList("sf-title");
            titleCol.Add(kicker);
            titleCol.Add(title);
            left.Add(titleCol);

            var right = new VisualElement();
            right.AddToClassList("sf-header-right");

            var resBar = new VisualElement();
            resBar.AddToClassList("sf-resources-bar");
            resBar.Add(BuildResourcePill("sf-res-pill--metals", MetalsIconPath, LocalizationCatalog.T("METAIS", "METALS"), out _metalsValLbl));
            resBar.Add(BuildResourcePill("sf-res-pill--minerals", MineralsIconPath, LocalizationCatalog.T("MINERAIS", "MINERALS"), out _mineralsValLbl));
            resBar.Add(BuildResourcePill("sf-res-pill--gold", SovereignsIconPath, "SOB", out _goldValLbl));
            right.Add(resBar);

            var dropGuideBtn = new Button(OpenDropGuideModal)
            {
                name = "ShipForgeDropGuideBtn",
                text = LocalizationCatalog.T("GUIA DE BLUEPRINTS", "BLUEPRINT GUIDE")
            };
            dropGuideBtn.AddToClassList("sf-header-btn");
            right.Add(dropGuideBtn);

            if (_onOpenShipEquipment != null)
            {
                var equipModalBtn = new Button(() =>
                {
                    if (_hammerStrikeActive) return;
                    Hide();
                    _onOpenShipEquipment?.Invoke();
                })
                {
                    name = "ShipForgeOpenLoadoutBtn"
                };
                equipModalBtn.AddToClassList("sf-header-btn");
                equipModalBtn.AddToClassList("sf-header-btn--gold");
                CosmicUi.SetButtonIconAndText(
                    equipModalBtn,
                    "Textures/UI/SpaceCombat/Icons/icon_space_ship_swap",
                    LocalizationCatalog.T("EQUIPAR NAVE", "SHIP LOADOUT"),
                    14f, 5f);
                right.Add(equipModalBtn);
            }

            var closeBtn = new Button(RequestClose) { name = "ShipForgeCloseBtn", text = "" };
            closeBtn.AddToClassList("sf-close-btn");
            var closeIcon = CosmicUi.CreateInlineImageIcon("Textures/UI/PlanetaryConquest/Icons/icon_pc_close", 16f, "sf_close_png");
            if (closeIcon != null) closeBtn.Add(closeIcon);
            else closeBtn.text = "✕";
            right.Add(closeBtn);

            header.Add(left);
            header.Add(right);
            parent.Add(header);
        }

        private void BuildActiveLoadoutStrip(VisualElement parent)
        {
            var strip = new VisualElement { name = "ShipForgeActiveLoadoutStrip" };
            strip.AddToClassList("sf-loadout-strip");

            _loadoutSlotsHost = new VisualElement { name = "ShipForgeLoadoutSlotsRow" };
            _loadoutSlotsHost.AddToClassList("sf-loadout-slots-row");
            strip.Add(_loadoutSlotsHost);

            var powerBox = new VisualElement { pickingMode = PickingMode.Ignore };
            powerBox.AddToClassList("sf-power-badge");
            var pk = new Label(LocalizationCatalog.T("PODER DA NAVE", "SHIP POWER")) { pickingMode = PickingMode.Ignore };
            pk.AddToClassList("sf-power-kicker");
            _shipPowerValLbl = new Label("0 PC") { pickingMode = PickingMode.Ignore };
            _shipPowerValLbl.AddToClassList("sf-power-val");
            powerBox.Add(pk);
            powerBox.Add(_shipPowerValLbl);
            strip.Add(powerBox);

            parent.Add(strip);
        }

        private VisualElement BuildResourcePill(string modClass, string iconPath, string label, out Label valLbl)
        {
            var pill = new VisualElement { pickingMode = PickingMode.Ignore };
            pill.AddToClassList("sf-res-pill");
            pill.AddToClassList(modClass);

            var tex = LoadTex(iconPath);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.AddToClassList("sf-res-icon");
                pill.Add(img);
            }

            var txt = new VisualElement { pickingMode = PickingMode.Ignore };
            txt.AddToClassList("sf-res-text");
            var l = new Label(label) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("sf-res-lbl");
            valLbl = new Label("0") { pickingMode = PickingMode.Ignore };
            valLbl.AddToClassList("sf-res-val");
            txt.Add(l);
            txt.Add(valLbl);
            pill.Add(txt);
            return pill;
        }

        private void BuildToolbar(VisualElement parent)
        {
            var bar = new VisualElement();
            bar.AddToClassList("sf-toolbar");

            _tabsHost = new VisualElement { name = "ShipForgeTabsHost" };
            _tabsHost.AddToClassList("sf-tabs-row");
            bar.Add(_tabsHost);

            var rightRow = new VisualElement();
            rightRow.AddToClassList("sf-toolbar-right");

            _recycleAllBtn = new Button(OnRecycleAllDuplicateBlueprintsClicked)
            {
                name = "ShipForgeRecycleAllBtn",
                text = LocalizationCatalog.T("RECICLAR EXTRAS", "SALVAGE SPARES")
            };
            _recycleAllBtn.AddToClassList("sf-recycle-all-btn");
            _recycleAllBtn.style.display = DisplayStyle.None;
            rightRow.Add(_recycleAllBtn);

            var bpPill = new VisualElement { name = "ShipForgeBlueprintProgressPill" };
            bpPill.AddToClassList("sf-bp-progress-pill");
            _bpProgressLbl = new Label("PROJETOS: 0/9");
            _bpProgressLbl.AddToClassList("sf-bp-progress-lbl");
            bpPill.Add(_bpProgressLbl);
            rightRow.Add(bpPill);

            bar.Add(rightRow);
            parent.Add(bar);
        }

        private void BuildBody(VisualElement parent)
        {
            var body = new VisualElement();
            body.AddToClassList("sf-body");

            // Coluna Esquerda: Grade Rolável de Receitas / Blueprints
            var left = new VisualElement();
            left.AddToClassList("sf-left-col");
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "ShipForgeRecipesScroll" };
            scroll.AddToClassList("sf-scroll");
            _recipeGridHost = new VisualElement { name = "ShipForgeRecipeGrid" };
            _recipeGridHost.AddToClassList("sf-recipe-grid");
            scroll.Add(_recipeGridHost);
            left.Add(scroll);

            // Coluna Direita: Bancada da Forja & Inspetor de Materiais
            var right = new VisualElement { name = "ShipForgeInspector" };
            right.AddToClassList("sf-right-col");

            _showcaseBox = new VisualElement();
            _showcaseBox.AddToClassList("sf-showcase-box");

            _showcaseVfxCanvas = new VisualElement { name = "ShipForgeShowcaseVfx", pickingMode = PickingMode.Ignore };
            _showcaseVfxCanvas.AddToClassList("sf-showcase-vfx");
            _showcaseVfxCanvas.generateVisualContent += PaintShowcaseAmbientVfx;
            _showcaseBox.Add(_showcaseVfxCanvas);

            _showcaseFrameImg = new Image { scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
            _showcaseFrameImg.AddToClassList("sf-showcase-frame");
            _showcaseFrameImg.style.display = DisplayStyle.None;

            var showcaseInner = new VisualElement();
            showcaseInner.AddToClassList("sf-showcase-inner");

            var iconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            iconWrap.AddToClassList("sf-showcase-icon-wrap");
            var burstTex = LoadTex(ResultBurstResourcePath);
            if (burstTex != null)
            {
                _showcaseBurstImg = new Image { image = burstTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                _showcaseBurstImg.AddToClassList("sf-showcase-burst");
                _showcaseBurstImg.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
                iconWrap.Add(_showcaseBurstImg);
            }
            _showcaseIconImg = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            _showcaseIconImg.AddToClassList("sf-showcase-icon");
            _showcaseIconImg.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
            iconWrap.Add(_showcaseIconImg);

            var showcaseInfo = new VisualElement();
            showcaseInfo.AddToClassList("sf-showcase-info");
            _inspBadgesRow = new VisualElement();
            _inspBadgesRow.AddToClassList("sf-insp-badges-row");
            _inspNameLbl = new Label(); _inspNameLbl.AddToClassList("sf-insp-name");
            _inspDescLbl = new Label(); _inspDescLbl.AddToClassList("sf-insp-desc");
            _inspStatsLbl = new Label(); _inspStatsLbl.AddToClassList("sf-insp-stats");
            _inspCompareLbl = new Label(); _inspCompareLbl.AddToClassList("sf-insp-compare");
            _inspDeltaStrip = new VisualElement { name = "ShipForgeDeltaStrip" };
            _inspDeltaStrip.AddToClassList("sf-delta-strip");

            showcaseInfo.Add(_inspBadgesRow);
            showcaseInfo.Add(_inspNameLbl);
            showcaseInfo.Add(_inspDescLbl);
            showcaseInfo.Add(_inspStatsLbl);
            showcaseInfo.Add(_inspCompareLbl);
            showcaseInfo.Add(_inspDeltaStrip);

            showcaseInner.Add(iconWrap);
            showcaseInner.Add(showcaseInfo);
            _showcaseBox.Add(showcaseInner);
            _showcaseBox.Add(_showcaseFrameImg);
            right.Add(_showcaseBox);

            // Status do Blueprint
            _bpStatusBox = new VisualElement { name = "ShipForgeBlueprintStatusBox" };
            _bpStatusBox.AddToClassList("sf-bp-status-box");
            var bpLeft = new VisualElement();
            bpLeft.AddToClassList("sf-bp-status-left");
            _bpStatusIconImg = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            _bpStatusIconImg.AddToClassList("sf-bp-mini-icon");
            var bpTxt = new VisualElement();
            bpTxt.AddToClassList("sf-bp-status-text");
            _bpStatusTitleLbl = new Label(); _bpStatusTitleLbl.AddToClassList("sf-bp-status-title");
            _bpStatusSubLbl = new Label(); _bpStatusSubLbl.AddToClassList("sf-bp-status-sub");
            bpTxt.Add(_bpStatusTitleLbl);
            bpTxt.Add(_bpStatusSubLbl);
            bpLeft.Add(_bpStatusIconImg);
            bpLeft.Add(bpTxt);
            _bpStatusActionBtn = new Button { name = "ShipForgeBpStatusActionBtn" };
            _bpStatusActionBtn.AddToClassList("sf-mini-btn");
            _bpStatusBox.Add(bpLeft);
            _bpStatusBox.Add(_bpStatusActionBtn);
            right.Add(_bpStatusBox);

            // Cabeçalho + Grade de 3 Materiais Necessários
            var matHdrRow = new VisualElement();
            matHdrRow.AddToClassList("sf-mat-header-row");
            var matHdr = new Label(LocalizationCatalog.T("MATERIAIS NECESSÁRIOS PARA FORJA", "REQUIRED FORGE MATERIALS"));
            matHdr.AddToClassList("sf-section-hdr");
            _matShortfallLbl = new Label();
            matHdrRow.Add(matHdr);
            matHdrRow.Add(_matShortfallLbl);
            right.Add(matHdrRow);

            _matGridHost = new VisualElement { name = "ShipForgeMaterialsGrid" };
            _matGridHost.AddToClassList("sf-mat-grid");
            right.Add(_matGridHost);

            // Área de Ação (Feedback + Botão Molten CTA + Equipar + Fundir Extra)
            var actionArea = new VisualElement();
            actionArea.AddToClassList("sf-action-area");

            _feedbackLbl = new Label();
            _feedbackLbl.AddToClassList("sf-feedback");
            actionArea.Add(_feedbackLbl);

            var ctaRow = new VisualElement();
            ctaRow.AddToClassList("sf-cta-row");

            var mainCtaWrap = new VisualElement { name = "ShipForgeMainCtaWrap" };
            mainCtaWrap.AddToClassList("sf-cta-fx-wrap");
            mainCtaWrap.AddToClassList("sf-main-cta-wrap");

            _mainCtaBackCanvas = new VisualElement { name = "ShipForgeMainCtaBackFx", pickingMode = PickingMode.Ignore };
            _mainCtaBackCanvas.AddToClassList("sf-cta-back-fx");
            _mainCtaBackCanvas.generateVisualContent += PaintMainCtaBackFx;
            mainCtaWrap.Add(_mainCtaBackCanvas);

            _primaryCtaBtn = new Button(OnPrimaryCtaClicked) { name = "ShipForgePrimaryCtaBtn" };
            _primaryCtaBtn.AddToClassList("sf-primary-cta");
            _primaryCtaBtn.RegisterCallback<PointerEnterEvent>(_ => _mainCtaHovered = true);
            _primaryCtaBtn.RegisterCallback<PointerLeaveEvent>(_ => _mainCtaHovered = false);
            mainCtaWrap.Add(_primaryCtaBtn);
            ctaRow.Add(mainCtaWrap);

            _equipNowBtn = new Button(OnQuickEquipSelectedClicked)
            {
                name = "ShipForgeQuickEquipBtn",
                text = LocalizationCatalog.T("EQUIPAR", "EQUIP")
            };
            _equipNowBtn.AddToClassList("sf-secondary-cta");
            ctaRow.Add(_equipNowBtn);

            _smeltSpareBtn = new Button(() => OpenSmeltConfirmModal(_selectedItemId))
            {
                name = "ShipForgeSmeltSpareBtn"
            };
            CosmicUi.SetButtonIconAndText(_smeltSpareBtn, EmblemResourcePath, LocalizationCatalog.T("FUNDIR", "SMELT"), 14f, 5f);
            _smeltSpareBtn.AddToClassList("sf-secondary-cta");
            _smeltSpareBtn.AddToClassList("sf-smelt-cta");
            ctaRow.Add(_smeltSpareBtn);

            actionArea.Add(ctaRow);
            right.Add(actionArea);

            body.Add(left);
            body.Add(right);
            parent.Add(body);
        }

        private void BuildSubModalHost(VisualElement parent)
        {
            _subModalBackdrop = new VisualElement { name = "ShipForgeSubModalBackdrop" };
            _subModalBackdrop.AddToClassList("sf-submodal-backdrop");
            _subModalBackdrop.style.display = DisplayStyle.None;
            _subModalBackdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == _subModalBackdrop && !_hammerStrikeActive) CloseSubModal();
            });

            _subModalCard = new VisualElement { name = "ShipForgeSubModalCard" };
            _subModalCard.AddToClassList("sf-submodal-card");

            _subModalBg = new VisualElement { name = "ShipForgeSubModalBg", pickingMode = PickingMode.Ignore };
            _subModalBg.AddToClassList("sf-submodal-bg");
            _subModalCard.Add(_subModalBg);

            _subModalVfxCanvas = new VisualElement { name = "ShipForgeSubModalVfx", pickingMode = PickingMode.Ignore };
            _subModalVfxCanvas.AddToClassList("sf-submodal-vfx");
            _subModalVfxCanvas.generateVisualContent += PaintSubModalAmbientVfx;
            _subModalCard.Add(_subModalVfxCanvas);

            _subModalContent = new VisualElement { name = "ShipForgeSubModalContent" };
            _subModalContent.AddToClassList("sf-submodal-content");
            _subModalCard.Add(_subModalContent);

            _decodeVideoOverlay = new VisualElement { name = "ShipForgeDecodeVideoOverlay", pickingMode = PickingMode.Position };
            _decodeVideoOverlay.AddToClassList("sf-decode-video-overlay");
            _decodeVideoOverlay.style.display = DisplayStyle.None;
            _decodeVideoOverlay.RegisterCallback<PointerDownEvent>(_ => FinishDecodeTransitionVideo());
            _decodeVideoImg = new Image { name = "ShipForgeDecodeVideoImg", scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
            _decodeVideoImg.AddToClassList("sf-decode-video-img");
            _decodeVideoOverlay.Add(_decodeVideoImg);
            var skipLbl = new Label(LocalizationCatalog.T("CLIQUE OU [ESC] PARA PULAR", "CLICK OR [ESC] TO SKIP")) { pickingMode = PickingMode.Ignore };
            skipLbl.AddToClassList("sf-decode-video-skip");
            _decodeVideoOverlay.Add(skipLbl);
            _subModalCard.Add(_decodeVideoOverlay);

            var subFrameTex = LoadTex(SubModalFrameResourcePath);
            if (subFrameTex != null)
            {
                var frame = new Image
                {
                    image = subFrameTex,
                    scaleMode = ScaleMode.StretchToFill,
                    pickingMode = PickingMode.Ignore
                };
                frame.AddToClassList("sf-submodal-frame");
                _subModalCard.Add(frame);
            }

            // Camada superior (click-through) para o martelo do anão, ondas de choque e explosão de partículas voando para todo lado
            _subModalBurstCanvas = new VisualElement { name = "ShipForgeSubModalBurstOverlay", pickingMode = PickingMode.Ignore };
            _subModalBurstCanvas.AddToClassList("sf-submodal-burst-overlay");
            _subModalBurstCanvas.style.display = DisplayStyle.None;
            _subModalBurstCanvas.generateVisualContent += PaintSubModalBurstOverlay;
            _subModalCard.Add(_subModalBurstCanvas);

            var hammerTex = LoadTex(DwarfHammerResourcePath);
            _hammerStrikeImg = new Image
            {
                name = "ShipForgeDwarfHammerStrike",
                image = hammerTex,
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            _hammerStrikeImg.AddToClassList("sf-hammer-strike");
            _hammerStrikeImg.style.display = DisplayStyle.None;
            _hammerStrikeImg.style.transformOrigin = new TransformOrigin(Length.Percent(76f), Length.Percent(78f));
            _subModalBurstCanvas.Add(_hammerStrikeImg);

            _subModalBackdrop.Add(_subModalCard);
            parent.Add(_subModalBackdrop);
        }

        // =========================================================================
        // RENDERIZAÇÃO PAINTER2D ANIMADA (BRASAS DA FORJA & SCANNER HOLOGRÁFICO)
        // =========================================================================
        private void StartAmbientVfxLoop()
        {
            if (!Application.isPlaying || _shell == null) return;
            StopAmbientVfxLoop();
            _vfxAnimSchedule = _shell.schedule.Execute(() =>
            {
                if (!IsOpen) return;
                const float dt = 0.02f;
                _vfxAnimTime += dt;

                if (_isDecodeVideoPlaying)
                {
                    _decodeVideoElapsed += dt;
                    if (_decodeVideoElapsed > 5.0f)
                        FinishDecodeTransitionVideo();
                }

                // Interpolação suave de hover nos botões principais e de sub-modal
                _mainCtaHoverSmooth = Mathf.MoveTowards(_mainCtaHoverSmooth, _mainCtaHovered ? 1f : 0f, dt * (_mainCtaHovered ? 5.5f : 3.2f));
                _subCtaHoverSmooth = Mathf.MoveTowards(_subCtaHoverSmooth, _subCtaHovered ? 1f : 0f, dt * (_subCtaHovered ? 5.8f : 3.2f));
                if (_subAnuBurstBoost > 0f) _subAnuBurstBoost = Mathf.Max(0f, _subAnuBurstBoost - dt * 2.2f);

                StepAnuGlyphs(_mainAnuGlyphs, _mainCtaBackCanvas, _mainCtaMode, _mainCtaHoverSmooth, 0f, ref _mainGlyphSpawnAccum, dt);
                _mainCtaBackCanvas?.MarkDirtyRepaint();
                _showcaseVfxCanvas?.MarkDirtyRepaint();

                bool hasBurst = _hammerStrikeActive || _burstParticles.Count > 0 || _shockwaveAge >= 0f || _cardShakeTime > 0f;
                if (IsAnySubModalOpen || hasBurst)
                {
                    if (_subCtaBackCanvas != null && _subCtaMode != CtaFxMode.None)
                    {
                        StepAnuGlyphs(_subAnuGlyphs, _subCtaBackCanvas, _subCtaMode, _subCtaHoverSmooth, _subAnuBurstBoost, ref _subGlyphSpawnAccum, dt);
                        _subCtaBackCanvas.MarkDirtyRepaint();
                    }
                    StepHammerStrikeAndBurst(dt);
                    _subModalVfxCanvas?.MarkDirtyRepaint();
                    if (hasBurst) _subModalBurstCanvas?.MarkDirtyRepaint();
                }
            }).Every(20);
        }

        private void StopAmbientVfxLoop()
        {
            _vfxAnimSchedule?.Pause();
            _vfxAnimSchedule = null;
            ResetHammerAndBurstState();
        }

        private void ResetHammerAndBurstState()
        {
            if (_hammerTargetBtn != null) _hammerTargetBtn.style.scale = new Scale(Vector3.one);
            _hammerStrikeActive = false;
            _hammerStrikeTime = 0f;
            _hammerImpactFired = false;
            _hammerActionExecuted = false;
            _hammerPendingAction = null;
            _hammerTargetBtn = null;
            _shockwaveAge = -1f;
            _cardShakeTime = 0f;
            _burstParticles.Clear();
            if (_hammerStrikeImg != null) _hammerStrikeImg.style.display = DisplayStyle.None;
            if (_subModalBurstCanvas != null) _subModalBurstCanvas.style.display = DisplayStyle.None;
            if (_subModalCard != null) _subModalCard.style.translate = new Translate(0f, 0f, 0f);
            _subModalBurstCanvas?.MarkDirtyRepaint();
        }

        private VisualElement WrapCtaWithLiveFx(Button btn, CtaFxMode mode, bool isSubModal)
        {
            var wrap = new VisualElement { pickingMode = PickingMode.Ignore };
            wrap.AddToClassList("sf-cta-fx-wrap");

            var backFx = new VisualElement { pickingMode = PickingMode.Ignore };
            backFx.AddToClassList("sf-cta-back-fx");
            wrap.Add(backFx);

            if (isSubModal)
            {
                _subCtaBackCanvas = backFx;
                _subCtaBtn = btn;
                _subCtaMode = mode;
                _subCtaHovered = false;
                _subCtaHoverSmooth = 0f;
                _subAnuBurstBoost = 0f;
                _subAnuGlyphs.Clear();
                backFx.generateVisualContent += PaintSubCtaBackFx;
                btn.RegisterCallback<PointerEnterEvent>(_ => _subCtaHovered = true);
                btn.RegisterCallback<PointerLeaveEvent>(_ => _subCtaHovered = false);
                btn.RegisterCallback<DetachFromPanelEvent>(_ => { _subCtaHovered = false; _subCtaHoverSmooth = 0f; });
            }

            wrap.Add(btn);
            return wrap;
        }

        private void StepAnuGlyphs(List<AnuGlyph> list, VisualElement canvas, CtaFxMode mode, float hover, float burstBoost, ref float accum, float dt)
        {
            if (list.Count > 0) list.Clear();
            accum = 0f;
        }

        private void PaintMainCtaBackFx(MeshGenerationContext ctx)
            => PaintCtaBackFx(ctx, _mainCtaBackCanvas, _mainCtaMode, _mainCtaHoverSmooth, 0f, _mainAnuGlyphs);

        private void PaintSubCtaBackFx(MeshGenerationContext ctx)
            => PaintCtaBackFx(ctx, _subCtaBackCanvas, _subCtaMode, _subCtaHoverSmooth, _subAnuBurstBoost, _subAnuGlyphs);

        private void PaintCtaBackFx(MeshGenerationContext ctx, VisualElement canvas, CtaFxMode mode, float hover, float burstBoost, List<AnuGlyph> glyphs)
        {
            if (canvas == null || mode == CtaFxMode.None) return;
            var rect = canvas.contentRect;
            if (rect.width < 20f || rect.height < 20f) return;

            var p = ctx.painter2D;
            float t = _vfxAnimTime;
            float cx = rect.width * 0.5f;
            float cy = rect.height * 0.5f;
            float intensity = Mathf.Clamp01(hover + burstBoost);
            // Canvas .sf-cta-back-fx se estende -18px nas laterais e -12px no topo/base: restringe partículas ao contorno do botão.
            float btnW = Mathf.Max(80f, rect.width - 36f);
            float btnH = Mathf.Max(24f, rect.height - 24f);
            float maxY = Mathf.Max(4f, rect.height - 4f);
            float endY = Mathf.Clamp(cy - btnH * 0.5f + Mathf.Lerp(4f, -6f, intensity), 4f, maxY);

            if (mode == CtaFxMode.MoltenForge)
            {
                float startY = Mathf.Clamp(cy + btnH * 0.28f, 4f, maxY);
                int count = Mathf.RoundToInt(Mathf.Lerp(8f, 16f, intensity));
                for (int i = 0; i < count; i++)
                {
                    float speed = 0.28f + (i % 4) * 0.08f + intensity * 0.26f;
                    float phase = (t * speed + i * 0.193f) % 1f;
                    float x0 = cx - btnW * 0.46f + ((i * 53.7f) % (btnW * 0.92f));
                    float drift = Mathf.Sin(t * (2.2f + (i % 3) * 0.6f) + i * 1.7f) * (3.5f + intensity * 4.5f);
                    float y = Mathf.Lerp(startY, endY, phase);
                    float alpha = Mathf.Sin(phase * Mathf.PI) * Mathf.Lerp(0.24f, 0.56f, intensity);
                    float sz = (1.0f + (i % 2) * 0.55f) * (1f - phase * 0.30f);

                    Color col = (i % 3 == 0)
                        ? new Color(1.00f, 0.90f, 0.54f, alpha)
                        : new Color(1.00f, 0.60f, 0.18f, alpha);
                    p.fillColor = col;
                    p.BeginPath();
                    p.Arc(new Vector2(x0 + drift, y), sz, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Fill();
                }
                return;
            }

            // Modo Cifra Cósmica ANU: apenas micro-fótons sutis contornando o botão (sem losango/asas gigantes atrás!)
            float anuStartY = Mathf.Clamp(cy + btnH * 0.24f, 4f, maxY);
            int specks = Mathf.RoundToInt(Mathf.Lerp(8f, 16f, intensity));
            for (int i = 0; i < specks; i++)
            {
                float phase = (t * (0.26f + (i % 4) * 0.07f) + i * 0.211f) % 1f;
                float x = cx - btnW * 0.46f + ((i * 59.3f) % (btnW * 0.92f)) + Mathf.Sin(t * 1.6f + i * 2.1f) * 4f;
                float y = Mathf.Lerp(anuStartY, endY, phase);
                float a = Mathf.Sin(phase * Mathf.PI) * Mathf.Lerp(0.22f, 0.54f, intensity);
                p.fillColor = (i % 3 == 0)
                    ? new Color(1.00f, 0.86f, 0.48f, a)
                    : new Color(0.45f, 0.96f, 1.00f, a);
                p.BeginPath();
                p.Arc(new Vector2(x, y), 1.05f + (i % 2) * 0.5f, Angle.Degrees(0f), Angle.Degrees(360f));
                p.Fill();
            }
        }

        // 12 glifos cuneiformes/astrais originais inspirados na escrita sagrada ANU (100% vetorial — zero risco de □!)
        private static void DrawAnuVectorGlyph(Painter2D p, Vector2 c, float s, float rotRad, int variant, Color col)
        {
            float cs = Mathf.Cos(rotRad);
            float sn = Mathf.Sin(rotRad);
            Vector2 T(float lx, float ly) => new Vector2(c.x + (lx * cs - ly * sn) * s, c.y + (lx * sn + ly * cs) * s);

            p.lineWidth = Mathf.Clamp(s * 0.145f, 1.3f, 2.5f);
            p.strokeColor = col;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            switch (variant % 12)
            {
                case 0: // Estrela cuneiforme ANU (cruz + diagonal)
                    p.BeginPath(); p.MoveTo(T(0f, -0.58f)); p.LineTo(T(0f, 0.58f)); p.Stroke();
                    p.BeginPath(); p.MoveTo(T(-0.52f, 0f)); p.LineTo(T(0.52f, 0f)); p.Stroke();
                    p.BeginPath(); p.MoveTo(T(-0.32f, -0.32f)); p.LineTo(T(0.32f, 0.32f)); p.Stroke();
                    break;
                case 1: // Ampulheta rúnica
                    p.BeginPath(); p.MoveTo(T(-0.38f, -0.52f)); p.LineTo(T(0.38f, -0.52f)); p.LineTo(T(-0.38f, 0.52f)); p.LineTo(T(0.38f, 0.52f)); p.ClosePath(); p.Stroke();
                    break;
                case 2: // Cunha dupla ascendente
                    p.BeginPath(); p.MoveTo(T(-0.42f, 0.42f)); p.LineTo(T(0f, -0.10f)); p.LineTo(T(0.42f, 0.42f)); p.Stroke();
                    p.BeginPath(); p.MoveTo(T(-0.32f, -0.05f)); p.LineTo(T(0f, -0.52f)); p.LineTo(T(0.32f, -0.05f)); p.Stroke();
                    p.BeginPath(); p.MoveTo(T(0f, -0.52f)); p.LineTo(T(0f, 0.54f)); p.Stroke();
                    break;
                case 3: // Losango astral com núcleo
                    p.BeginPath(); p.MoveTo(T(0f, -0.56f)); p.LineTo(T(0.42f, 0f)); p.LineTo(T(0f, 0.56f)); p.LineTo(T(-0.42f, 0f)); p.ClosePath(); p.Stroke();
                    p.BeginPath(); p.MoveTo(T(-0.42f, 0f)); p.LineTo(T(0.42f, 0f)); p.Stroke();
                    break;
                case 4: // Tridente cósmico ANU
                    p.BeginPath(); p.MoveTo(T(0f, -0.58f)); p.LineTo(T(0f, 0.56f)); p.Stroke();
                    p.BeginPath(); p.MoveTo(T(-0.42f, -0.42f)); p.LineTo(T(-0.36f, 0.04f)); p.LineTo(T(0.36f, 0.04f)); p.LineTo(T(0.42f, -0.42f)); p.Stroke();
                    break;
                case 5: // Portal partido
                    p.BeginPath(); p.MoveTo(T(-0.38f, -0.50f)); p.LineTo(T(0.38f, -0.50f)); p.LineTo(T(0.38f, 0.14f)); p.Stroke();
                    p.BeginPath(); p.MoveTo(T(-0.38f, -0.50f)); p.LineTo(T(-0.38f, 0.52f)); p.LineTo(T(0.26f, 0.52f)); p.Stroke();
                    break;
                case 6: // Olho solar / vértice
                    p.BeginPath(); p.MoveTo(T(-0.54f, 0f)); p.LineTo(T(0f, -0.34f)); p.LineTo(T(0.54f, 0f)); p.LineTo(T(0f, 0.34f)); p.ClosePath(); p.Stroke();
                    p.fillColor = col; p.BeginPath(); p.Arc(c, Mathf.Max(1.4f, s * 0.12f), Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                    break;
                case 7: // Espinha estelar cuneiforme
                    p.BeginPath(); p.MoveTo(T(-0.18f, -0.56f)); p.LineTo(T(-0.18f, 0.56f)); p.Stroke();
                    p.BeginPath(); p.MoveTo(T(-0.18f, -0.26f)); p.LineTo(T(0.42f, -0.52f)); p.Stroke();
                    p.BeginPath(); p.MoveTo(T(-0.18f, 0.08f)); p.LineTo(T(0.44f, 0.08f)); p.Stroke();
                    p.BeginPath(); p.MoveTo(T(-0.18f, 0.40f)); p.LineTo(T(0.36f, 0.56f)); p.Stroke();
                    break;
                case 8: // Zigue-zague temporal
                    p.BeginPath(); p.MoveTo(T(-0.42f, -0.52f)); p.LineTo(T(0.40f, -0.22f)); p.LineTo(T(-0.38f, 0.16f)); p.LineTo(T(0.42f, 0.54f)); p.Stroke();
                    break;
                case 10: // Asa geométrica ANU
                    p.BeginPath(); p.MoveTo(T(-0.54f, -0.34f)); p.LineTo(T(-0.14f, 0.30f)); p.LineTo(T(0.14f, 0.30f)); p.LineTo(T(0.54f, -0.34f)); p.Stroke();
                    p.BeginPath(); p.MoveTo(T(-0.30f, -0.50f)); p.LineTo(T(0.30f, -0.50f)); p.Stroke();
                    break;
                default: // Triângulo selado com pilar
                    p.BeginPath(); p.MoveTo(T(0f, -0.56f)); p.LineTo(T(0.48f, 0.44f)); p.LineTo(T(-0.48f, 0.44f)); p.ClosePath(); p.Stroke();
                    p.BeginPath(); p.MoveTo(T(0f, -0.56f)); p.LineTo(T(0f, 0.44f)); p.Stroke();
                    break;
            }
        }

        private void TriggerHammerStrikeAndExecute(Button sourceBtn, Action onExecute)
        {
            if (_hammerStrikeActive) return;
            if (!Application.isPlaying || _subModalBurstCanvas == null || _hammerStrikeImg == null || sourceBtn == null)
            {
                onExecute?.Invoke();
                return;
            }

            Vector2 centerWorld = sourceBtn.worldBound.center;
            Vector2 localCenter = _subModalBurstCanvas.WorldToLocal(centerWorld);
            if (float.IsNaN(localCenter.x) || float.IsNaN(localCenter.y))
                localCenter = new Vector2(_subModalBurstCanvas.contentRect.width * 0.5f, _subModalBurstCanvas.contentRect.height * 0.72f);

            _hammerStrikeActive = true;
            _hammerStrikeTime = 0f;
            _hammerImpactFired = false;
            _hammerActionExecuted = false;
            _hammerImpactPos = localCenter;
            _hammerTargetBtn = sourceBtn;
            _hammerPendingAction = onExecute;
            _subModalBurstCanvas.style.display = DisplayStyle.Flex;
            _hammerStrikeImg.style.display = DisplayStyle.Flex;

            // Posiciona o pivô (cabo em 76%,78%) de modo que a face incandescente (rotação -45°) bata exatamente no centro do botão
            const float size = 236f;
            float pivotX = 0.76f * size;
            float pivotY = 0.78f * size;
            float faceOffX = -153f; // (-143 scaled 236/220)
            float faceOffY = 33f;   // (+31 scaled 236/220)
            _hammerStrikeImg.style.left = (localCenter.x - faceOffX) - pivotX;
            _hammerStrikeImg.style.top = (localCenter.y - faceOffY) - pivotY;
            _hammerStrikeImg.style.rotate = new Rotate(32f);
            _hammerStrikeImg.style.scale = new Scale(new Vector3(0.9f, 0.9f, 1f));
            _hammerStrikeImg.style.opacity = 1f;
            _subModalBurstCanvas.MarkDirtyRepaint();
        }

        private void StepHammerStrikeAndBurst(float dt)
        {
            if (_hammerStrikeActive && _hammerStrikeImg != null)
            {
                _hammerStrikeTime += dt;
                float t = _hammerStrikeTime;

                if (t < 0.14f)
                {
                    // Fase 1: Martelo levanta com peso e antecipação épica
                    float k = t / 0.14f;
                    float ease = 1f - (1f - k) * (1f - k);
                    _hammerStrikeImg.style.rotate = new Rotate(Mathf.Lerp(10f, 38f, ease));
                    float sc = Mathf.Lerp(0.86f, 1.18f, ease);
                    _hammerStrikeImg.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    _hammerStrikeImg.style.opacity = Mathf.Clamp01(k * 2.5f);
                }
                else if (t < 0.23f)
                {
                    // Fase 2: Descida violenta acelerada até o impacto na bigorna/botão!
                    float k = (t - 0.14f) / 0.09f;
                    float ease = k * k * k;
                    _hammerStrikeImg.style.rotate = new Rotate(Mathf.Lerp(38f, -45f, ease));
                    float sc = Mathf.Lerp(1.18f, 1.06f, ease);
                    _hammerStrikeImg.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    _hammerStrikeImg.style.opacity = 1f;
                    if (_hammerTargetBtn != null && k > 0.72f)
                    {
                        float sq = (k - 0.72f) / 0.28f;
                        _hammerTargetBtn.style.scale = new Scale(new Vector3(1f + sq * 0.10f, 1f - sq * 0.20f, 1f));
                    }
                }
                else
                {
                    if (!_hammerImpactFired)
                    {
                        _hammerImpactFired = true;
                        _shockwaveAge = 0f;
                        _shockwaveOrigin = _hammerImpactPos;
                        _cardShakeTime = 0.28f;
                        SpawnForgeExplosionParticles(_hammerImpactPos);
                        Notify3DForgeBurst(blueprintDecoded: false);
                    }

                    // Fase 3: Recuo elástico do martelo e fade suave enquanto as partículas voam por toda a tela
                    float post = t - 0.23f;
                    float recoil = Mathf.Clamp01(post / 0.28f);
                    float ang = Mathf.Lerp(-45f, -30f, Mathf.Sin(recoil * Mathf.PI * 0.7f));
                    _hammerStrikeImg.style.rotate = new Rotate(ang);
                    _hammerStrikeImg.style.scale = new Scale(new Vector3(1.06f - recoil * 0.12f, 1.06f - recoil * 0.12f, 1f));
                    _hammerStrikeImg.style.opacity = Mathf.Clamp01(1f - Mathf.Max(0f, post - 0.08f) / 0.22f);

                    if (_hammerTargetBtn != null)
                    {
                        float bounce = Mathf.Exp(-post * 11f) * Mathf.Cos(post * 28f);
                        _hammerTargetBtn.style.scale = new Scale(new Vector3(1f + bounce * 0.08f, 1f - bounce * 0.16f, 1f));
                    }

                    if (!_hammerActionExecuted && t >= 0.50f)
                    {
                        _hammerActionExecuted = true;
                        if (_hammerTargetBtn != null) _hammerTargetBtn.style.scale = new Scale(Vector3.one);
                        var act = _hammerPendingAction;
                        _hammerPendingAction = null;
                        _hammerStrikeImg.style.display = DisplayStyle.None;
                        _hammerStrikeActive = false;
                        act?.Invoke();
                    }
                }
            }

            if (_shockwaveAge >= 0f)
            {
                _shockwaveAge += dt;
                if (_shockwaveAge > 0.65f) _shockwaveAge = -1f;
            }

            if (_cardShakeTime > 0f && _subModalCard != null)
            {
                _cardShakeTime = Mathf.Max(0f, _cardShakeTime - dt);
                float amp = (_cardShakeTime / 0.28f) * 12f;
                float sx = Mathf.Sin(_vfxAnimTime * 95f) * amp;
                float sy = Mathf.Cos(_vfxAnimTime * 112f) * amp * 0.75f;
                _subModalCard.style.translate = new Translate(sx, sy, 0f);
                if (_cardShakeTime <= 0f) _subModalCard.style.translate = new Translate(0f, 0f, 0f);
            }

            for (int i = _burstParticles.Count - 1; i >= 0; i--)
            {
                var pt = _burstParticles[i];
                pt.Age += dt;
                if (pt.Age >= pt.Life)
                {
                    _burstParticles.RemoveAt(i);
                    continue;
                }
                pt.Vel.y += pt.Gravity * dt;
                pt.Vel *= Mathf.Pow(pt.Drag, dt * 60f);
                pt.Pos += pt.Vel * dt;
                pt.Rot += pt.RotSpeed * dt;
                _burstParticles[i] = pt;
            }

            if (!_hammerStrikeActive && _burstParticles.Count == 0 && _shockwaveAge < 0f && _cardShakeTime <= 0f
                && _subModalBurstCanvas != null && _subModalBurstCanvas.style.display != DisplayStyle.None)
            {
                _subModalBurstCanvas.style.display = DisplayStyle.None;
            }
        }

        private void SpawnForgeExplosionParticles(Vector2 origin)
        {
            _burstParticles.Clear();
            // 44 faíscas incandescentes de alta velocidade voando em 360°
            for (int i = 0; i < 44; i++)
            {
                float ang = (i / 44f) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.18f, 0.18f);
                float spd = UnityEngine.Random.Range(320f, 880f);
                bool hotWhite = i % 3 == 0;
                _burstParticles.Add(new BurstParticle
                {
                    Pos = origin + new Vector2(UnityEngine.Random.Range(-18f, 18f), UnityEngine.Random.Range(-8f, 8f)),
                    Vel = new Vector2(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd - 90f),
                    Age = 0f,
                    Life = UnityEngine.Random.Range(0.45f, 0.98f),
                    Size = UnityEngine.Random.Range(2.0f, 3.8f),
                    Gravity = 520f,
                    Drag = 0.962f,
                    Kind = 0,
                    Color = hotWhite ? new Color(1.00f, 0.96f, 0.78f, 1f) : new Color(1.00f, UnityEngine.Random.Range(0.48f, 0.80f), 0.12f, 1f)
                });
            }
            // 20 brasas vivas de magma quicando / caindo
            for (int i = 0; i < 20; i++)
            {
                float ang = UnityEngine.Random.Range(-Mathf.PI * 0.95f, -Mathf.PI * 0.05f);
                float spd = UnityEngine.Random.Range(140f, 440f);
                _burstParticles.Add(new BurstParticle
                {
                    Pos = origin + new Vector2(UnityEngine.Random.Range(-30f, 30f), UnityEngine.Random.Range(-6f, 6f)),
                    Vel = new Vector2(Mathf.Cos(ang) * spd * 1.25f, Mathf.Sin(ang) * spd),
                    Age = 0f,
                    Life = UnityEngine.Random.Range(0.75f, 1.35f),
                    Size = UnityEngine.Random.Range(3.2f, 6.2f),
                    Gravity = 310f,
                    Drag = 0.98f,
                    Kind = 1,
                    Color = (i % 2 == 0) ? new Color(1.00f, 0.42f, 0.08f, 1f) : new Color(1.00f, 0.78f, 0.24f, 1f)
                });
            }
            // 14 estilhaços dourados & obsidiana girando pelo modal
            for (int i = 0; i < 14; i++)
            {
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float spd = UnityEngine.Random.Range(220f, 640f);
                _burstParticles.Add(new BurstParticle
                {
                    Pos = origin,
                    Vel = new Vector2(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd - 120f),
                    Age = 0f,
                    Life = UnityEngine.Random.Range(0.55f, 1.05f),
                    Size = UnityEngine.Random.Range(4.5f, 9.5f),
                    Rot = UnityEngine.Random.Range(0f, Mathf.PI * 2f),
                    RotSpeed = UnityEngine.Random.Range(-14f, 14f),
                    Gravity = 680f,
                    Drag = 0.97f,
                    Kind = 2,
                    Color = (i % 3 == 0) ? new Color(0.28f, 0.92f, 1.00f, 1f) : new Color(1.00f, 0.84f, 0.36f, 1f)
                });
            }
            // 8 nuvens quentes de fumaça/vapor de forja
            for (int i = 0; i < 8; i++)
            {
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float spd = UnityEngine.Random.Range(70f, 210f);
                _burstParticles.Add(new BurstParticle
                {
                    Pos = origin + new Vector2(UnityEngine.Random.Range(-24f, 24f), UnityEngine.Random.Range(-10f, 10f)),
                    Vel = new Vector2(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd - 55f),
                    Age = 0f,
                    Life = UnityEngine.Random.Range(0.55f, 0.95f),
                    Size = UnityEngine.Random.Range(20f, 44f),
                    Gravity = -45f,
                    Drag = 0.93f,
                    Kind = 3,
                    Color = new Color(1.00f, 0.56f, 0.24f, 0.28f)
                });
            }
        }

        private void PaintSubModalBurstOverlay(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;

            // Rastro de arco incandescente enquanto o martelo desce em velocidade máxima
            if (_hammerStrikeActive && _hammerStrikeTime >= 0.14f && _hammerStrikeTime <= 0.28f)
            {
                float arcK = Mathf.Clamp01((_hammerStrikeTime - 0.14f) / 0.14f);
                float alpha = Mathf.Sin(arcK * Mathf.PI) * 0.72f;
                Vector2 pivot = new Vector2(_hammerImpactPos.x + 153f, _hammerImpactPos.y - 33f);
                p.lineWidth = 18f * (1f - arcK * 0.55f);
                p.lineCap = LineCap.Round;
                p.strokeColor = new Color(1.00f, 0.68f, 0.18f, alpha * 0.55f);
                p.BeginPath();
                p.Arc(pivot, 154f, Angle.Degrees(205f - arcK * 45f), Angle.Degrees(238f));
                p.Stroke();
                p.lineWidth = 6f * (1f - arcK * 0.4f);
                p.strokeColor = new Color(1.00f, 0.96f, 0.80f, alpha);
                p.BeginPath();
                p.Arc(pivot, 156f, Angle.Degrees(202f - arcK * 40f), Angle.Degrees(234f));
                p.Stroke();
            }

            // Flash branco-dourado e 3 ondas de choque expansivas no exato momento do impacto
            if (_shockwaveAge >= 0f)
            {
                float sw = _shockwaveAge;
                if (sw < 0.16f)
                {
                    float fk = 1f - (sw / 0.16f);
                    p.fillColor = new Color(1.00f, 0.94f, 0.72f, fk * 0.48f);
                    p.BeginPath();
                    p.Arc(_shockwaveOrigin, Mathf.Lerp(22f, 122f, 1f - fk), Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Fill();
                }

                for (int r = 0; r < 3; r++)
                {
                    float age = sw - r * 0.055f;
                    if (age <= 0f || age > 0.52f) continue;
                    float k = age / 0.52f;
                    float rad = Mathf.Lerp(18f, 340f - r * 45f, 1f - Mathf.Pow(1f - k, 2.4f));
                    float a = (1f - k) * (r == 0 ? 0.86f : (r == 1 ? 0.62f : 0.45f));
                    p.lineWidth = Mathf.Lerp(7f, 1.5f, k);
                    p.strokeColor = r == 1
                        ? new Color(0.32f, 0.92f, 1.00f, a)
                        : new Color(1.00f, 0.78f - r * 0.18f, 0.24f, a);
                    p.BeginPath();
                    p.Arc(_shockwaveOrigin, rad, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Stroke();
                }
            }

            // Renderiza todas as partículas de explosão voando para todo lado
            for (int i = 0; i < _burstParticles.Count; i++)
            {
                var pt = _burstParticles[i];
                float k = Mathf.Clamp01(pt.Age / pt.Life);
                float alpha = (1f - k * k) * pt.Color.a;
                if (alpha <= 0.01f) continue;

                if (pt.Kind == 0) // Faísca veloz com cauda
                {
                    Vector2 tail = pt.Pos - pt.Vel * 0.036f;
                    p.lineWidth = pt.Size * (1f - k * 0.45f);
                    p.lineCap = LineCap.Round;
                    p.strokeColor = new Color(pt.Color.r, pt.Color.g, pt.Color.b, alpha);
                    p.BeginPath(); p.MoveTo(tail); p.LineTo(pt.Pos); p.Stroke();
                    p.fillColor = new Color(1f, 0.98f, 0.88f, alpha);
                    p.BeginPath(); p.Arc(pt.Pos, pt.Size * 0.65f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                }
                else if (pt.Kind == 1) // Brasa viva
                {
                    p.fillColor = new Color(pt.Color.r, pt.Color.g, pt.Color.b, alpha * 0.32f);
                    p.BeginPath(); p.Arc(pt.Pos, pt.Size * 2.1f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                    p.fillColor = new Color(pt.Color.r, pt.Color.g, pt.Color.b, alpha);
                    p.BeginPath(); p.Arc(pt.Pos, pt.Size * (1f - k * 0.4f), Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                }
                else if (pt.Kind == 2) // Estilhaço angular girando
                {
                    float cs = Mathf.Cos(pt.Rot), sn = Mathf.Sin(pt.Rot);
                    float s = pt.Size * (1f - k * 0.3f);
                    p.fillColor = new Color(pt.Color.r, pt.Color.g, pt.Color.b, alpha);
                    p.BeginPath();
                    p.MoveTo(pt.Pos + new Vector2(-cs * s, -sn * s));
                    p.LineTo(pt.Pos + new Vector2(-sn * s * 0.45f, cs * s * 0.45f));
                    p.LineTo(pt.Pos + new Vector2(cs * s, sn * s));
                    p.LineTo(pt.Pos + new Vector2(sn * s * 0.45f, -cs * s * 0.45f));
                    p.ClosePath();
                    p.Fill();
                }
                else if (pt.Kind == 3) // Nuvem quente
                {
                    p.fillColor = new Color(pt.Color.r, pt.Color.g, pt.Color.b, alpha * (1f - k));
                    p.BeginPath(); p.Arc(pt.Pos, pt.Size * (0.7f + k * 1.15f), Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                }
            }
        }

        private void PaintShowcaseAmbientVfx(MeshGenerationContext ctx)
        {
            var rect = _showcaseVfxCanvas.contentRect;
            if (rect.width < 10f || rect.height < 10f) return;
            var p = ctx.painter2D;
            float t = _vfxAnimTime;

            // Anéis orbitais sutis e partículas estritamente FORA dos limites do ícone (136x136 em x=24..160, centro=92px)
            Vector2 center = new Vector2(92f, rect.height * 0.5f);
            float breath = 0.85f + 0.15f * Mathf.Sin(t * 2.1f);
            Color glowRgb = _showcaseSelectedIsHolo
                ? new Color(0.24f, 0.88f, 1.00f, 1f)
                : new Color(1.00f, 0.76f, 0.28f, 1f);
            float maxSafeOrbit = Mathf.Min(center.x - 4f, center.y - 4f);
            p.lineCap = LineCap.Round;
            for (int ring = 0; ring < 3; ring++)
            {
                float rad = 74f + ring * 6f;
                if (rad > maxSafeOrbit) continue;
                float a = (0.11f - ring * 0.025f) * breath;
                float startDeg = (t * (14f + ring * 7f) * (ring % 2 == 0 ? 1f : -1f) + ring * 55f) % 360f;
                p.lineWidth = ring == 0 ? 1.35f : 1.0f;
                p.strokeColor = new Color(glowRgb.r, glowRgb.g, glowRgb.b, a);
                p.BeginPath();
                p.Arc(center, rad, Angle.Degrees(startDeg), Angle.Degrees(startDeg + 110f));
                p.Stroke();
                p.BeginPath();
                p.Arc(center, rad, Angle.Degrees(startDeg + 180f), Angle.Degrees(startDeg + 290f));
                p.Stroke();
            }

            // Micro-partículas orbitando nos anéis externos (fora do canhão)
            for (int i = 0; i < 6; i++)
            {
                float orbitR = 74f + (i % 3) * 6f;
                if (orbitR > maxSafeOrbit) continue;
                float ang = t * (0.45f + (i % 3) * 0.14f) * (i % 2 == 0 ? 1f : -1f) + i * 1.047f;
                Vector2 opos = center + new Vector2(Mathf.Cos(ang) * orbitR, Mathf.Sin(ang) * orbitR);
                float oa = (0.20f + 0.12f * Mathf.Sin(t * 2.6f + i)) * breath;
                p.fillColor = _showcaseSelectedIsHolo
                    ? new Color(0.45f, 0.96f, 1.00f, oa)
                    : new Color(1.00f, 0.80f + (i % 2) * 0.12f, 0.36f, oa);
                p.BeginPath(); p.Arc(opos, 1.2f + (i % 2) * 0.45f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
            }

            // Partículas sutis flutuando no fundo longe da área do ícone (raio livre = 88px cobre cantos de 124x124)
            const float showcaseClearRadius = 88f;
            float showcaseClearSq = showcaseClearRadius * showcaseClearRadius;
            for (int i = 0; i < 10; i++)
            {
                float phase = (t * (0.18f + (i % 4) * 0.045f) + i * 0.157f) % 1f;
                float px = 22f + ((i * 73.7f) % Mathf.Max(40f, rect.width - 44f)) + Mathf.Sin(t * 1.4f + i * 1.7f) * 6f;
                float py = rect.height * (1.0f - phase);
                Vector2 pos = new Vector2(px, py);
                if ((pos - center).sqrMagnitude < showcaseClearSq) continue;

                float alpha = Mathf.Sin(phase * Mathf.PI) * 0.24f;
                float r = 1.1f + (i % 2) * 0.55f;
                p.fillColor = _showcaseSelectedIsHolo
                    ? new Color(0.45f, 0.96f, 1.00f, alpha)
                    : new Color(1.00f, 0.78f + (i % 2) * 0.14f, 0.34f, alpha);
                p.BeginPath(); p.Arc(pos, r, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
            }
        }

        private void PaintSubModalAmbientVfx(MeshGenerationContext ctx)
        {
            var rect = _subModalVfxCanvas.contentRect;
            if (rect.width < 20f || rect.height < 20f) return;
            var p = ctx.painter2D;
            float t = _vfxAnimTime;

            bool isDecodeResult = _activeSubModal == SubModalKind.BlueprintDecodeResult;
            bool isDecodeSuccess = isDecodeResult && _lastDecodeResultSuccess;
            bool isDecodeFail = isDecodeResult && !_lastDecodeResultSuccess;
            bool isConfirmForge = _activeSubModal == SubModalKind.ConfirmForge;
            bool isBlueprintUnlock = _activeSubModal == SubModalKind.BlueprintUnlock;
            bool isBlueprint = isBlueprintUnlock || _activeSubModal == SubModalKind.DropGuide;
            bool isResult = _activeSubModal == SubModalKind.ForgeResult;

            bool isSplit = isConfirmForge || isBlueprintUnlock || isDecodeResult;
            Vector2 iconCenter = isSplit
                ? new Vector2(rect.width * 0.222f, rect.height * 0.50f)
                : new Vector2(rect.width * 0.5f, rect.height * 0.43f);
            float clearRadius = isSplit ? 184f : 120f;

            // Poeira cósmica discreta flutuando longe do ícone (zero arcos meia-lua, zero scanline)
            int count = (isResult || isDecodeSuccess || isConfirmForge || isBlueprintUnlock) ? 14 : 10;
            for (int i = 0; i < count; i++)
            {
                float phase = (t * (0.16f + (i % 5) * 0.035f) + i * 0.137f) % 1f;
                float px = 44f + ((i * 113.7f) % Mathf.Max(60f, rect.width - 88f)) + Mathf.Sin(t * 1.4f + i) * 7f;
                float py = rect.height - 32f - phase * (rect.height - 96f);
                Vector2 pos = new Vector2(px, py);
                if ((pos - iconCenter).sqrMagnitude < clearRadius * clearRadius) continue;

                float a = Mathf.Sin(phase * Mathf.PI) * 0.24f;
                if (isDecodeFail)
                    p.fillColor = (i % 3 == 0) ? new Color(1.00f, 0.56f, 0.28f, a) : new Color(1.00f, 0.30f, 0.36f, a);
                else if (isDecodeSuccess)
                    p.fillColor = (i % 3 == 0) ? new Color(1.00f, 0.86f, 0.38f, a) : new Color(0.28f, 0.96f, 0.88f, a);
                else
                    p.fillColor = isBlueprint ? new Color(0.38f, 0.94f, 1.00f, a) : new Color(1.00f, 0.78f, 0.30f, a);
                p.BeginPath();
                p.Arc(pos, 1.25f + (i % 2) * 0.55f, Angle.Degrees(0f), Angle.Degrees(360f));
                p.Fill();
            }
        }

        // =========================================================================
        // RENDERIZAÇÃO & SINCRONIZAÇÃO DE ESTADO
        // =========================================================================
        public void RefreshAll()
        {
            if (!IsReady) return;
            RefreshHeaderBalances();
            RefreshActiveLoadoutStrip();
            RefreshTabs();
            RefreshRecipeGrid();
            RefreshInspector();
        }

        private void RefreshHeaderBalances()
        {
            var mat = ShipForgeBlueprintSystem.ReadMaterials(_session?.ResourceMine, _session?.Inventory);
            if (_metalsValLbl != null) _metalsValLbl.text = $"{mat.HaveMetals:N0}";
            if (_mineralsValLbl != null) _mineralsValLbl.text = $"{mat.HaveMinerals:N0}";
            if (_goldValLbl != null) _goldValLbl.text = $"{mat.HaveSovereigns:N0}";

            int unlocked = ShipForgeBlueprintSystem.GetUnlockedBlueprintCount(_session?.Hangar);
            int total = ShipForgeBlueprintSystem.GetTotalBlueprintCount();
            int pending = ShipForgeBlueprintSystem.CountUndecodedBlueprintsInInventory(_session?.Hangar, _session?.Inventory);
            int craftable = ShipForgeBlueprintSystem.CountCraftableRecipes(_session?.Hangar, _session?.ResourceMine, _session?.Inventory);
            int duplicates = ShipForgeBlueprintSystem.CountDuplicateBlueprintsInInventory(_session?.Hangar, _session?.Inventory);

            if (_recycleAllBtn != null)
            {
                _recycleAllBtn.style.display = duplicates > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                _recycleAllBtn.text = LocalizationCatalog.T(
                    $"RECICLAR EXTRAS (×{duplicates})",
                    $"SALVAGE SPARES (×{duplicates})");
            }

            if (_bpProgressLbl != null)
            {
                if (pending > 0)
                {
                    _bpProgressLbl.text = LocalizationCatalog.T(
                        $"PROJETOS: {unlocked}/{total}  ·  {pending} NOVO(S) NA BOLSA!",
                        $"BLUEPRINTS: {unlocked}/{total}  ·  {pending} NEW IN BAG!");
                }
                else
                {
                    _bpProgressLbl.text = LocalizationCatalog.T(
                        $"PROJETOS: {unlocked}/{total}  ·  {craftable} PRONTO(S)",
                        $"BLUEPRINTS: {unlocked}/{total}  ·  {craftable} READY");
                }
            }
        }

        private void RefreshActiveLoadoutStrip()
        {
            if (_loadoutSlotsHost == null) return;
            _loadoutSlotsHost.Clear();

            bool isEn = IsEnglish();
            var loadout = _session?.GetOrCreateMothershipLoadout();
            var stats = MothershipLoadoutSystem.ComputeStats(loadout);
            if (_shipPowerValLbl != null)
                _shipPowerValLbl.text = isEn ? $"{stats.CombatPower:N0} CP" : $"{stats.CombatPower:N0} PC";

            MothershipSlotType[] slots =
            {
                MothershipSlotType.Weapon,
                MothershipSlotType.ForceField,
                MothershipSlotType.WarpDrive,
                MothershipSlotType.RegenAi
            };

            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                string eqId = loadout != null ? loadout.GetEquippedId(slot) : "";
                var eqDef = !string.IsNullOrEmpty(eqId) ? ItemCatalog.Get(eqId) : null;
                ForgeTabFilter slotTab = MapSlotToTab(slot);

                var chip = new VisualElement { name = $"ShipForgeLoadoutSlot_{slot}" };
                chip.AddToClassList("sf-loadout-chip");
                if (_activeTab == slotTab) chip.AddToClassList("sf-loadout-chip--active");

                string iconPath = eqDef != null && !string.IsNullOrEmpty(eqDef.ThumbnailResourcePath)
                    ? eqDef.ThumbnailResourcePath
                    : MothershipLoadoutSystem.GetSlotDefaultIconPath(slot);
                var tex = LoadTex(iconPath) ?? LoadTex(MothershipLoadoutSystem.GetSlotDefaultIconPath(slot));
                if (tex != null)
                {
                    var ico = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    ico.AddToClassList("sf-loadout-chip-ico");
                    chip.Add(ico);
                }

                var txt = new VisualElement { pickingMode = PickingMode.Ignore };
                txt.AddToClassList("sf-loadout-chip-txt");
                var sl = new Label(GetShortSlotLabel(slot, isEn)) { pickingMode = PickingMode.Ignore };
                sl.AddToClassList("sf-loadout-chip-slot");
                var nm = new Label(eqDef != null
                    ? eqDef.Name.Replace(" [Nave]", "")
                    : LocalizationCatalog.T("Slot Vazio", "Empty Slot"))
                {
                    pickingMode = PickingMode.Ignore
                };
                nm.AddToClassList("sf-loadout-chip-name");
                txt.Add(sl);
                txt.Add(nm);
                chip.Add(txt);

                ForgeTabFilter capturedTab = slotTab;
                string capturedEq = eqId;
                chip.RegisterCallback<ClickEvent>(_ =>
                {
                    _activeTab = _activeTab == capturedTab ? ForgeTabFilter.All : capturedTab;
                    if (!string.IsNullOrEmpty(capturedEq) && ShipForgeBlueprintSystem.GetRecipeByItemId(capturedEq) != null)
                        SelectRecipe(capturedEq);
                    RefreshAll();
                });

                _loadoutSlotsHost.Add(chip);
            }
        }

        private void SelectRecipe(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            if (!string.Equals(_selectedItemId, itemId, StringComparison.OrdinalIgnoreCase))
            {
                _selectedItemId = itemId;
                _feedbackMsg = "";
                _feedbackIsError = false;
            }
        }

        private void RefreshTabs()
        {
            if (_tabsHost == null) return;
            _tabsHost.Clear();

            AddTab(ForgeTabFilter.All, LocalizationCatalog.T("TODOS (13)", "ALL (13)"), false, useStarIcon: true);
            AddTab(ForgeTabFilter.Weapons, LocalizationCatalog.T("ARMAS (4)", "WEAPONS (4)"), false, useStarIcon: true);
            AddTab(ForgeTabFilter.ForceField, LocalizationCatalog.T("◆ ESCUDOS (3)", "◆ SHIELDS (3)"), false);
            AddTab(ForgeTabFilter.WarpDrive, LocalizationCatalog.T("▸ DOBRA (3)", "▸ WARP (3)"), false);
            AddTab(ForgeTabFilter.RegenAi, LocalizationCatalog.T("+ IA REGEN (3)", "+ REGEN AI (3)"), false);

            int pending = ShipForgeBlueprintSystem.CountUndecodedBlueprintsInInventory(_session?.Hangar, _session?.Inventory);
            string bpTabLbl = pending > 0
                ? LocalizationCatalog.T($"BLUEPRINTS (9) · +{pending}", $"BLUEPRINTS (9) · +{pending}")
                : LocalizationCatalog.T("BLUEPRINTS (9)", "BLUEPRINTS (9)");
            AddTab(ForgeTabFilter.Blueprints, bpTabLbl, true);
        }

        private void AddTab(ForgeTabFilter tab, string text, bool isBlueprintTab, bool useStarIcon = false)
        {
            bool isActive = _activeTab == tab;
            var btn = new Button(() =>
            {
                _activeTab = tab;
                RefreshActiveLoadoutStrip();
                RefreshTabs();
                RefreshRecipeGrid();
            })
            {
                name = $"ShipForgeTab_{tab}",
                text = text
            };
            btn.AddToClassList("sf-tab-btn");
            if (isBlueprintTab) btn.AddToClassList("sf-tab-btn--bp");
            if (isActive) btn.AddToClassList("sf-tab-btn--active");
            if (useStarIcon)
            {
                Color tabCol = isActive ? new Color(1f, 246f / 255f, 210f / 255f) : new Color(168f / 255f, 190f / 255f, 218f / 255f);
                ApplyStarButtonIcon(btn, text, tabCol, 11.5f, 0.7f, iconSize: 12f, gap: 5f);
            }
            _tabsHost.Add(btn);
        }

        private void RefreshRecipeGrid()
        {
            if (_recipeGridHost == null) return;
            _recipeGridHost.Clear();

            List<ShipForgeRecipe> list;
            switch (_activeTab)
            {
                case ForgeTabFilter.Weapons:    list = ShipForgeBlueprintSystem.GetRecipes(MothershipSlotType.Weapon); break;
                case ForgeTabFilter.ForceField: list = ShipForgeBlueprintSystem.GetRecipes(MothershipSlotType.ForceField); break;
                case ForgeTabFilter.WarpDrive:  list = ShipForgeBlueprintSystem.GetRecipes(MothershipSlotType.WarpDrive); break;
                case ForgeTabFilter.RegenAi:    list = ShipForgeBlueprintSystem.GetRecipes(MothershipSlotType.RegenAi); break;
                case ForgeTabFilter.Blueprints: list = ShipForgeBlueprintSystem.GetRecipes(null, onlyBlueprintLocked: true); break;
                default:                        list = ShipForgeBlueprintSystem.GetRecipes(null); break;
            }

            bool isEn = IsEnglish();
            var loadout = _session?.GetOrCreateMothershipLoadout();
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                var def = ItemCatalog.Get(r.ItemId);
                if (def == null) continue;

                bool unlocked = ShipForgeBlueprintSystem.IsRecipeUnlocked(_session?.Hangar, r);
                int bpCount = ShipForgeBlueprintSystem.CountInventoryBlueprintsForRecipe(_session?.Inventory, r);
                bool canDecode = !unlocked && bpCount > 0;
                bool hasMats = ShipForgeBlueprintSystem.HasMaterials(r, _session?.ResourceMine, _session?.Inventory);
                int ownedQty = _session?.Inventory != null ? _session.Inventory.GetCount(r.ItemId) : 0;
                string eqId = loadout != null ? loadout.GetEquippedId(r.Slot) : "";
                bool isEquipped = !string.IsNullOrEmpty(eqId) && string.Equals(eqId, r.ItemId, StringComparison.OrdinalIgnoreCase);

                var card = new VisualElement { name = $"ShipForgeCard_{r.ItemId}" };
                card.AddToClassList("sf-recipe-card");
                card.AddToClassList(GetCardRarityBorderClass(r.Rarity));
                if (string.Equals(_selectedItemId, r.ItemId, StringComparison.OrdinalIgnoreCase))
                    card.AddToClassList("sf-recipe-card--selected");
                else if (canDecode)
                    card.AddToClassList("sf-recipe-card--ready-bp");
                else if (!unlocked)
                    card.AddToClassList("sf-recipe-card--locked");

                string capturedId = r.ItemId;
                card.RegisterCallback<ClickEvent>(_ =>
                {
                    SelectRecipe(capturedId);
                    RefreshRecipeGrid();
                    RefreshInspector();
                });

                var top = new VisualElement { pickingMode = PickingMode.Ignore };
                top.AddToClassList("sf-card-top");

                var iconBox = new VisualElement { pickingMode = PickingMode.Ignore };
                iconBox.AddToClassList("sf-card-icon-box");
                iconBox.AddToClassList(GetIconBoxRarityClass(r.Rarity));
                string iconPath = (_activeTab == ForgeTabFilter.Blueprints || !unlocked)
                    ? ShipForgeBlueprintSystem.ResolveBlueprintIconPath(r.Rarity)
                    : (!string.IsNullOrEmpty(def.ThumbnailResourcePath) ? def.ThumbnailResourcePath : MothershipLoadoutSystem.GetSlotDefaultIconPath(r.Slot));
                var tex = LoadTex(iconPath) ?? LoadTex(MothershipLoadoutSystem.GetSlotDefaultIconPath(r.Slot));
                if (tex != null)
                {
                    var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    img.AddToClassList("sf-card-icon");
                    img.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
                    iconBox.Add(img);
                }
                top.Add(iconBox);

                var titleCol = new VisualElement { pickingMode = PickingMode.Ignore };
                titleCol.AddToClassList("sf-card-title-col");

                var tags = new VisualElement { pickingMode = PickingMode.Ignore };
                tags.AddToClassList("sf-card-tags");
                var rarLbl = new Label(GetRarityLabel(r.Rarity, isEn)) { pickingMode = PickingMode.Ignore };
                rarLbl.AddToClassList("sf-rarity-tag");
                rarLbl.AddToClassList(GetRarityClass(r.Rarity));
                var tierLbl = new Label($"T{r.Tier}") { pickingMode = PickingMode.Ignore };
                tierLbl.AddToClassList("sf-tier-tag");
                var slotLbl = new Label(GetShortSlotLabel(r.Slot, isEn)) { pickingMode = PickingMode.Ignore };
                slotLbl.AddToClassList("sf-slot-tag");
                tags.Add(rarLbl);
                tags.Add(tierLbl);
                tags.Add(slotLbl);
                if (isEquipped)
                {
                    var eqTag = new Label(LocalizationCatalog.T("✓ EQUIPADO", "✓ EQUIPPED")) { pickingMode = PickingMode.Ignore };
                    eqTag.AddToClassList("sf-equipped-tag");
                    tags.Add(eqTag);
                }

                string displayName = def.Name.Replace(" [Nave]", "");
                var nameLbl = new Label(ownedQty > 0 ? $"{displayName} (×{ownedQty})" : displayName) { pickingMode = PickingMode.Ignore };
                nameLbl.AddToClassList("sf-card-name");
                titleCol.Add(tags);
                titleCol.Add(nameLbl);
                top.Add(titleCol);
                card.Add(top);

                var bottom = new VisualElement { pickingMode = PickingMode.Ignore };
                bottom.AddToClassList("sf-card-bottom");
                var costLine = new Label(
                    !unlocked
                        ? ResolveDropSource(r)
                        : $"{r.MetalsCost} Met · {r.MineralsCost} Min · {r.SovereignsCost:N0} SOB")
                {
                    pickingMode = PickingMode.Ignore
                };
                costLine.AddToClassList("sf-card-cost-line");

                Label statusLbl;
                if (canDecode)
                {
                    statusLbl = new Label(LocalizationCatalog.T($"DECODIFICAR ({bpCount})", $"DECODE ({bpCount})"));
                    statusLbl.AddToClassList("sf-status-decode");
                    AttachLeadingBadgeStar(statusLbl, 10f, 7f, 4f);
                }
                else if (!unlocked)
                {
                    statusLbl = new Label(LocalizationCatalog.T("◇ BLUEPRINT", "◇ BLUEPRINT"));
                    statusLbl.AddToClassList("sf-status-locked");
                }
                else if (hasMats)
                {
                    statusLbl = new Label(LocalizationCatalog.T("FORJAR", "READY"));
                    statusLbl.AddToClassList("sf-status-ok");
                    AttachLeadingBadgeStar(statusLbl, 10f, 7f, 4f);
                }
                else
                {
                    statusLbl = new Label(LocalizationCatalog.T("FALTAM MATS", "NEED MATS"));
                    statusLbl.AddToClassList("sf-status-short");
                }
                statusLbl.pickingMode = PickingMode.Ignore;
                statusLbl.AddToClassList("sf-status-badge");

                bottom.Add(costLine);
                bottom.Add(statusLbl);
                card.Add(bottom);

                _recipeGridHost.Add(card);
            }
        }

        private void RefreshInspector()
        {
            var recipe = ShipForgeBlueprintSystem.GetRecipeByItemId(_selectedItemId);
            if (recipe == null) return;
            var def = ItemCatalog.Get(recipe.ItemId);
            if (def == null) return;

            bool isEn = IsEnglish();
            bool unlocked = ShipForgeBlueprintSystem.IsRecipeUnlocked(_session?.Hangar, recipe);
            int bpCount = ShipForgeBlueprintSystem.CountInventoryBlueprintsForRecipe(_session?.Inventory, recipe);
            bool canDecode = !unlocked && bpCount > 0;
            bool hasMats = ShipForgeBlueprintSystem.HasMaterials(recipe, _session?.ResourceMine, _session?.Inventory);
            var shortfall = ShipForgeBlueprintSystem.ComputeMaterialShortfall(recipe, _session?.ResourceMine, _session?.Inventory);
            int ownedQty = _session?.Inventory != null ? _session.Inventory.GetCount(recipe.ItemId) : 0;

            _showcaseSelectedIsHolo = !unlocked;
            _showcaseVfxCanvas?.MarkDirtyRepaint();

            _showcaseBox?.EnableInClassList("sf-showcase-box--locked", !unlocked);
            if (_showcaseFrameImg != null)
            {
                _showcaseFrameImg.image = null;
                _showcaseFrameImg.style.display = DisplayStyle.None;
            }
            if (_showcaseBurstImg != null)
                _showcaseBurstImg.style.opacity = unlocked ? 0.16f : 0.10f;

            string iconPath = !string.IsNullOrEmpty(def.ThumbnailResourcePath)
                ? def.ThumbnailResourcePath
                : MothershipLoadoutSystem.GetSlotDefaultIconPath(recipe.Slot);
            if (_showcaseIconImg != null)
                _showcaseIconImg.image = LoadTex(iconPath) ?? LoadTex(MothershipLoadoutSystem.GetSlotDefaultIconPath(recipe.Slot));

            if (_inspBadgesRow != null)
            {
                _inspBadgesRow.Clear();
                var rLbl = new Label(GetRarityLabel(recipe.Rarity, isEn));
                rLbl.AddToClassList("sf-rarity-tag");
                rLbl.AddToClassList(GetRarityClass(recipe.Rarity));
                var tLbl = new Label($"TIER {recipe.Tier}");
                tLbl.AddToClassList("sf-tier-tag");
                var sLbl = new Label(MothershipLoadoutSystem.GetSlotName(recipe.Slot, isEn));
                sLbl.AddToClassList("sf-slot-tag");
                _inspBadgesRow.Add(rLbl);
                _inspBadgesRow.Add(tLbl);
                _inspBadgesRow.Add(sLbl);
            }

            if (_inspNameLbl != null) _inspNameLbl.text = def.Name.Replace(" [Nave]", "");
            if (_inspDescLbl != null) _inspDescLbl.text = def.Description;
            if (_inspStatsLbl != null) _inspStatsLbl.text = MothershipLoadoutSystem.FormatPartBonusSummary(def, isEn);

            // Comparação numérica (Delta ao vivo vs módulo atualmente equipado na Nave-Mãe)
            var loadout = _session?.GetOrCreateMothershipLoadout();
            var delta = ShipForgeBlueprintSystem.ComputeUpgradeDelta(loadout, def.Id);
            if (_inspCompareLbl != null)
            {
                if (!delta.Valid || delta.IsSlotEmpty)
                {
                    _inspCompareLbl.text = LocalizationCatalog.T(
                        $"Slot atual ({GetShortSlotLabel(recipe.Slot, false)}): Vazio — ganho direto ao instalar",
                        $"Current slot ({GetShortSlotLabel(recipe.Slot, true)}): Empty — direct upgrade on install");
                }
                else if (delta.IsSameAsEquipped)
                {
                    _inspCompareLbl.text = LocalizationCatalog.T(
                        "✓ Este módulo já está instalado na Nave-Mãe.",
                        "✓ This module is already installed on the Mothership.");
                }
                else
                {
                    var eqDef = ItemCatalog.Get(delta.EquippedItemId);
                    string eqName = eqDef != null ? eqDef.Name.Replace(" [Nave]", "") : delta.EquippedItemId;
                    _inspCompareLbl.text = LocalizationCatalog.T(
                        $"Comparado ao equipado ({eqName}):",
                        $"Compared to equipped ({eqName}):");
                }
            }

            if (_inspDeltaStrip != null)
            {
                _inspDeltaStrip.Clear();
                var chips = ShipForgeBlueprintSystem.FormatUpgradeDeltaChips(delta, isEn);
                for (int i = 0; i < chips.Count; i++)
                {
                    var cLbl = new Label(chips[i]);
                    cLbl.AddToClassList("sf-delta-chip");
                    if (chips[i].StartsWith("-", StringComparison.Ordinal))
                        cLbl.AddToClassList("sf-delta-chip--neg");
                    _inspDeltaStrip.Add(cLbl);
                }
            }

            // Caixa de status de Blueprint
            if (_bpStatusBox != null)
            {
                _bpStatusBox.EnableInClassList("sf-bp-status-box--unlocked", unlocked);
                if (_bpStatusIconImg != null)
                {
                    _bpStatusIconImg.image = recipe.RequiresBlueprint
                        ? LoadTex(ShipForgeBlueprintSystem.ResolveBlueprintIconPath(recipe.Rarity))
                        : LoadTex(EmblemResourcePath);
                }

                _bpStatusActionBtn.clicked -= OnBpStatusBtnClicked;
                _bpStatusActionBtn.clicked += OnBpStatusBtnClicked;

                if (!recipe.RequiresBlueprint)
                {
                    _bpStatusTitleLbl.text = LocalizationCatalog.T("✓ PROJETO PADRÃO DA FROTA (LIBERADO)", "✓ STANDARD FLEET SCHEMATIC (UNLOCKED)");
                    _bpStatusSubLbl.text = LocalizationCatalog.T("Forja imediata no Hangar sem necessidade de Blueprint.", "Ready to forge at the Hangar without requiring a Blueprint.");
                    _bpStatusActionBtn.style.display = DisplayStyle.None;
                }
                else if (unlocked && bpCount > 0)
                {
                    _bpStatusTitleLbl.text = LocalizationCatalog.T($"✓ PROJETO DESBLOQUEADO · {bpCount} CÓPIA(S) EXTRA", $"✓ SCHEMATIC UNLOCKED · {bpCount} SPARE COPY(IES)");
                    _bpStatusSubLbl.text = LocalizationCatalog.T(
                        $"Recicle a cópia extra por +{recipe.RecycleMetals} Met, +{recipe.RecycleMinerals} Min e +{recipe.RecycleSovereigns:N0} SOB.",
                        $"Salvage spare copy for +{recipe.RecycleMetals} Met, +{recipe.RecycleMinerals} Min & +{recipe.RecycleSovereigns:N0} SOB.");
                    _bpStatusActionBtn.text = LocalizationCatalog.T("RECICLAR", "SALVAGE");
                    _bpStatusActionBtn.style.display = DisplayStyle.Flex;
                }
                else if (unlocked)
                {
                    _bpStatusTitleLbl.text = LocalizationCatalog.T("✓ BLUEPRINT DECODIFICADO PERMANENTEMENTE", "✓ BLUEPRINT PERMANENTLY DECODED");
                    _bpStatusSubLbl.text = LocalizationCatalog.T("Você pode forjar este módulo quantas vezes quiser.", "You can forge this module as many times as needed.");
                    _bpStatusActionBtn.style.display = DisplayStyle.None;
                }
                else if (canDecode)
                {
                    var bpDef = ItemCatalog.Get(recipe.BlueprintItemId);
                    _bpStatusTitleLbl.text = LocalizationCatalog.T($"{bpDef?.Name ?? "BLUEPRINT"} NA BOLSA (×{bpCount})!", $"{bpDef?.Name ?? "BLUEPRINT"} IN BAG (×{bpCount})!");
                    _bpStatusSubLbl.text = LocalizationCatalog.T("Decodifique agora para liberar esta receita permanentemente.", "Decode now to permanently unlock this schematic.");
                    CosmicUi.SetButtonIconAndText(_bpStatusActionBtn, "Textures/UI/Icons/icon_ui_key_recover", LocalizationCatalog.T("DECODIFICAR", "DECODE"), 13f, 4f);
                    _bpStatusActionBtn.style.display = DisplayStyle.Flex;
                }
                else
                {
                    var bpDef = ItemCatalog.Get(recipe.BlueprintItemId);
                    _bpStatusTitleLbl.text = LocalizationCatalog.T($"REQUER: {bpDef?.Name ?? recipe.BlueprintItemId}", $"REQUIRES: {bpDef?.Name ?? recipe.BlueprintItemId}");
                    _bpStatusSubLbl.text = ResolveDropSource(recipe);
                    _bpStatusActionBtn.text = LocalizationCatalog.T("ONDE DROPA", "DROP TABLE");
                    _bpStatusActionBtn.style.display = DisplayStyle.Flex;
                }
            }

            // Resumo de faltas + Grade de 3 Materiais com barra de progresso
            if (_matShortfallLbl != null)
            {
                _matShortfallLbl.RemoveFromClassList("sf-mat-shortfall-hdr");
                _matShortfallLbl.RemoveFromClassList("sf-mat-ready-hdr");
                if (shortfall.HasAll)
                {
                    _matShortfallLbl.text = LocalizationCatalog.T("100% DOS MATERIAIS PRONTOS", "100% MATERIALS READY");
                    _matShortfallLbl.AddToClassList("sf-mat-ready-hdr");
                }
                else
                {
                    _matShortfallLbl.text = LocalizationCatalog.T(
                        $"Faltam: {shortfall.FormatMissingSummary(false)}",
                        $"Missing: {shortfall.FormatMissingSummary(true)}");
                    _matShortfallLbl.AddToClassList("sf-mat-shortfall-hdr");
                }
            }

            if (_matGridHost != null)
            {
                _matGridHost.Clear();
                var have = ShipForgeBlueprintSystem.ReadMaterials(_session?.ResourceMine, _session?.Inventory);
                AddMaterialTile(MetalsIconPath, LocalizationCatalog.T("Metais", "Metals"), have.HaveMetals, recipe.MetalsCost);
                AddMaterialTile(MineralsIconPath, LocalizationCatalog.T("Minerais", "Minerals"), have.HaveMinerals, recipe.MineralsCost);
                AddMaterialTile(SovereignsIconPath, LocalizationCatalog.T("Soberanos (SOB)", "Sovereigns (SOB)"), have.HaveSovereigns, recipe.SovereignsCost, isLast: true);
            }

            // Botão CTA Principal (Molten Gold para Forjar / Holographic Cyan com runas ANU para Desbloquear Blueprint)
            if (_primaryCtaBtn != null)
            {
                if (canDecode)
                {
                    CosmicUi.SetButtonIconAndText(_primaryCtaBtn, "Textures/UI/Icons/icon_ui_key_recover",
                        LocalizationCatalog.T("DECODIFICAR BLUEPRINT", "DECODE BLUEPRINT"), 16f, 6f);
                    _primaryCtaBtn.style.backgroundImage = new StyleBackground(LoadTex(UnlockBtnResourcePath));
                    _primaryCtaBtn.RemoveFromClassList("sf-primary-cta--disabled");
                    _primaryCtaBtn.AddToClassList("sf-primary-cta--cyan");
                    _mainCtaMode = CtaFxMode.AnuCipher;
                }
                else if (!unlocked)
                {
                    CosmicUi.SetButtonIconAndText(_primaryCtaBtn, "Textures/UI/Login/icon_login_lock",
                        LocalizationCatalog.T("PROJETO BLOQUEADO (VER DROPS)", "LOCKED (VIEW DROP TABLE)"), 15f, 6f);
                    _primaryCtaBtn.style.backgroundImage = new StyleBackground(LoadTex(UnlockBtnResourcePath));
                    _primaryCtaBtn.AddToClassList("sf-primary-cta--disabled");
                    _primaryCtaBtn.AddToClassList("sf-primary-cta--cyan");
                    _mainCtaMode = CtaFxMode.AnuCipher;
                }
                else if (hasMats)
                {
                    CosmicUi.SetButtonIconAndText(_primaryCtaBtn, EmblemResourcePath,
                        LocalizationCatalog.T("FORJAR MÓDULO ESPACIAL", "FORGE SHIP MODULE"), 16f, 6f);
                    _primaryCtaBtn.style.backgroundImage = new StyleBackground(LoadTex(CraftBtnResourcePath));
                    _primaryCtaBtn.RemoveFromClassList("sf-primary-cta--disabled");
                    _primaryCtaBtn.RemoveFromClassList("sf-primary-cta--cyan");
                    _mainCtaMode = CtaFxMode.MoltenForge;
                }
                else
                {
                    _primaryCtaBtn.text = LocalizationCatalog.T("MATERIAIS INSUFICIENTES", "INSUFFICIENT MATERIALS");
                    _primaryCtaBtn.style.backgroundImage = new StyleBackground(LoadTex(CraftBtnResourcePath));
                    _primaryCtaBtn.AddToClassList("sf-primary-cta--disabled");
                    _primaryCtaBtn.RemoveFromClassList("sf-primary-cta--cyan");
                    _mainCtaMode = CtaFxMode.None;
                }
            }

            if (_equipNowBtn != null)
            {
                _equipNowBtn.style.display = ownedQty > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                _equipNowBtn.text = LocalizationCatalog.T($"EQUIPAR (×{ownedQty})", $"EQUIP (×{ownedQty})");
            }

            if (_smeltSpareBtn != null)
            {
                _smeltSpareBtn.style.display = ownedQty > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                CosmicUi.SetButtonIconAndText(_smeltSpareBtn, EmblemResourcePath,
                    LocalizationCatalog.T("FUNDIR", "SMELT"), 14f, 5f);
            }

            if (_feedbackLbl != null)
            {
                _feedbackLbl.text = _feedbackMsg;
                _feedbackLbl.EnableInClassList("sf-feedback--error", _feedbackIsError);
            }
        }

        private void AddMaterialTile(string iconPath, string name, int have, int need, bool isLast = false)
        {
            bool missing = have < need;
            var tile = new VisualElement { pickingMode = PickingMode.Ignore };
            tile.AddToClassList("sf-mat-tile");
            if (missing) tile.AddToClassList("sf-mat-tile--missing");
            tile.style.width = StyleKeyword.Auto;
            tile.style.flexGrow = 1f;
            tile.style.flexBasis = 0f;
            tile.style.marginRight = isLast ? 0f : 10f;
            tile.style.paddingLeft = 11f;
            tile.style.paddingRight = 11f;

            var tex = LoadTex(iconPath);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.AddToClassList("sf-mat-icon");
                tile.Add(img);
            }

            var col = new VisualElement { pickingMode = PickingMode.Ignore };
            col.AddToClassList("sf-mat-text");

            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
            topRow.AddToClassList("sf-mat-top-row");
            var nLbl = new Label(name) { pickingMode = PickingMode.Ignore };
            nLbl.AddToClassList("sf-mat-name");
            topRow.Add(nLbl);
            if (missing)
            {
                var defLbl = new Label($"-{need - have:N0}") { pickingMode = PickingMode.Ignore };
                defLbl.AddToClassList("sf-mat-deficit");
                topRow.Add(defLbl);
            }

            var qLbl = new Label($"{have:N0} / {need:N0}") { pickingMode = PickingMode.Ignore };
            qLbl.AddToClassList("sf-mat-qty");
            if (missing) qLbl.AddToClassList("sf-mat-qty--missing");

            var barTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            barTrack.AddToClassList("sf-mat-bar-track");
            var barFill = new VisualElement { pickingMode = PickingMode.Ignore };
            barFill.AddToClassList("sf-mat-bar-fill");
            if (missing) barFill.AddToClassList("sf-mat-bar-fill--missing");
            float pct = need > 0 ? Mathf.Clamp01(have / (float)need) * 100f : 100f;
            barFill.style.width = Length.Percent(pct);
            barTrack.Add(barFill);

            col.Add(topRow);
            col.Add(qLbl);
            col.Add(barTrack);
            tile.Add(col);
            _matGridHost.Add(tile);
        }

        // =========================================================================
        // AÇÕES DO JOGADOR + OS 5 SUB-MODAIS AAA
        // =========================================================================
        private void OnRecycleAllDuplicateBlueprintsClicked()
        {
            if (_session == null) return;
            var res = ShipForgeBlueprintSystem.TryRecycleAllDuplicateBlueprints(_session.Hangar, _session.ResourceMine, _session.Inventory);
            _feedbackMsg = res.Message;
            _feedbackIsError = !res.Ok;
            if (res.Ok)
            {
                _session.Log(res.Message);
                SfxBus.RaiseToast(res.Message);
                Notify3DForgeBurst(blueprintDecoded: true);
                _onStateMutated?.Invoke();
            }
            RefreshAll();
        }

        private void OnBpStatusBtnClicked()
        {
            var recipe = ShipForgeBlueprintSystem.GetRecipeByItemId(_selectedItemId);
            if (recipe == null || !recipe.RequiresBlueprint) return;
            bool unlocked = ShipForgeBlueprintSystem.IsRecipeUnlocked(_session?.Hangar, recipe);
            int bpCount = ShipForgeBlueprintSystem.CountInventoryBlueprintsForRecipe(_session?.Inventory, recipe);

            if (!unlocked && bpCount > 0)
            {
                OpenBlueprintUnlockModal(recipe.ItemId);
            }
            else if (unlocked && bpCount > 0)
            {
                var res = _session != null
                    ? _session.RecycleDuplicateShipBlueprint(recipe.BlueprintItemId)
                    : default;
                _feedbackMsg = res.Message;
                _feedbackIsError = !res.Ok;
                if (res.Ok)
                {
                    SfxBus.RaiseToast(res.Message);
                    Notify3DForgeBurst(blueprintDecoded: true);
                    _onStateMutated?.Invoke();
                }
                RefreshAll();
            }
            else
            {
                OpenDropGuideModal();
            }
        }

        private void OnPrimaryCtaClicked()
        {
            var recipe = ShipForgeBlueprintSystem.GetRecipeByItemId(_selectedItemId);
            if (recipe == null) return;

            bool unlocked = ShipForgeBlueprintSystem.IsRecipeUnlocked(_session?.Hangar, recipe);
            int bpCount = ShipForgeBlueprintSystem.CountInventoryBlueprintsForRecipe(_session?.Inventory, recipe);

            if (!unlocked && bpCount > 0)
            {
                OpenBlueprintUnlockModal(recipe.ItemId);
                return;
            }
            if (!unlocked)
            {
                OpenDropGuideModal();
                return;
            }
            var shortfall = ShipForgeBlueprintSystem.ComputeMaterialShortfall(recipe, _session?.ResourceMine, _session?.Inventory);
            if (!shortfall.HasAll)
            {
                _feedbackMsg = LocalizationCatalog.T(
                    $"Faltam recursos para forjar: {shortfall.FormatMissingSummary(false)}.",
                    $"Missing forge materials: {shortfall.FormatMissingSummary(true)}.");
                _feedbackIsError = true;
                SfxBus.RaiseToast(_feedbackMsg);
                RefreshInspector();
                return;
            }

            OpenForgeConfirmModal(recipe.ItemId);
        }

        private void OnQuickEquipSelectedClicked()
        {
            if (_session == null) return;
            var res = _session.EquipMothershipPart(_selectedItemId);
            _feedbackMsg = res.Message;
            _feedbackIsError = !res.Ok;
            if (res.Ok)
            {
                SfxBus.RaiseToast(res.Message);
                _onStateMutated?.Invoke();
            }
            RefreshAll();
        }

        // ---- SUB-MODAL 1: CONFIRMAÇÃO DE FORJA (LAYOUT HORIZONTAL AAA + MARTELO DO ANÃO) ----
        public void OpenForgeConfirmModal(string itemId)
        {
            var recipe = ShipForgeBlueprintSystem.GetRecipeByItemId(itemId);
            var def = ItemCatalog.Get(itemId);
            if (recipe == null || def == null || _subModalContent == null) return;

            _activeSubModal = SubModalKind.ConfirmForge;
            _subModalCard.RemoveFromClassList("sf-submodal-card--wide");
            _subModalContent.Clear();

            bool isEn = IsEnglish();
            var kicker = new Label(LocalizationCatalog.T("CONFIRMAR FUNDIÇÃO ESTELAR", "CONFIRM STELLAR FORGING"));
            kicker.AddToClassList("sf-sub-kicker");
            kicker.AddToClassList("sf-sub-kicker--gold");
            var title = new Label(def.Name.Replace(" [Nave]", ""));
            title.AddToClassList("sf-sub-title");

            // Palco esquerdo em destaque gigante para o canhão/módulo
            var split = new VisualElement();
            split.AddToClassList("sf-sub-split");

            var stage = new VisualElement { pickingMode = PickingMode.Ignore };
            stage.AddToClassList("sf-sub-stage");
            ConfigureSplitStageLayout(stage);
            var burstTex = LoadTex(ResultBurstResourcePath);
            if (burstTex != null)
            {
                var burst = new Image { image = burstTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                burst.AddToClassList("sf-sub-stage-burst");
                burst.style.opacity = 0.16f;
                burst.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
                stage.Add(burst);
            }
            string iconPath = !string.IsNullOrEmpty(def.ThumbnailResourcePath) ? def.ThumbnailResourcePath : MothershipLoadoutSystem.GetSlotDefaultIconPath(recipe.Slot);
            var icon = new Image { image = LoadTex(iconPath), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("sf-sub-stage-icon");
            StyleSplitStageIcon(icon);
            stage.Add(icon);

            var stageBadge = new Label($"{GetRarityLabel(recipe.Rarity, isEn)} · T{recipe.Tier} · {GetShortSlotLabel(recipe.Slot, isEn)}");
            stageBadge.AddToClassList("sf-sub-stage-badge");
            StyleSplitStageBadge(stageBadge);
            stage.Add(stageBadge);

            // Coluna direita com infos, bônus, delta, grade de 3 custos e toggle
            var infoCol = new VisualElement();
            infoCol.AddToClassList("sf-sub-info-col");

            if (!string.IsNullOrWhiteSpace(def.Description))
            {
                var descLbl = new Label(def.Description);
                descLbl.AddToClassList("sf-sub-info-desc");
                infoCol.Add(descLbl);
            }

            var statsBox = new VisualElement();
            statsBox.AddToClassList("sf-sub-stats-box");
            var statsTxt = new Label(MothershipLoadoutSystem.FormatPartBonusSummary(def, isEn));
            statsTxt.AddToClassList("sf-sub-stats-txt");
            statsBox.Add(statsTxt);

            var delta = ShipForgeBlueprintSystem.ComputeUpgradeDelta(_session?.GetOrCreateMothershipLoadout(), def.Id);
            if (delta.Valid && !delta.IsSameAsEquipped && delta.CombatPowerDelta != 0)
            {
                var deltaLbl = new Label(LocalizationCatalog.T(
                    $"Impacto na Nave: {delta.CurrentCombatPower:N0} → {delta.ProjectedCombatPower:N0} PC ({(delta.CombatPowerDelta > 0 ? "+" : "")}{delta.CombatPowerDelta} PC)",
                    $"Ship Impact: {delta.CurrentCombatPower:N0} → {delta.ProjectedCombatPower:N0} CP ({(delta.CombatPowerDelta > 0 ? "+" : "")}{delta.CombatPowerDelta} CP)"));
                deltaLbl.AddToClassList("sf-sub-delta-txt");
                statsBox.Add(deltaLbl);
            }
            infoCol.Add(statsBox);

            var costKicker = new Label(LocalizationCatalog.T("CUSTO DA FUNDIÇÃO", "FORGING COST"));
            costKicker.AddToClassList("sf-sub-cost-kicker");
            infoCol.Add(costKicker);

            var costs = new VisualElement();
            costs.AddToClassList("sf-sub-cost-grid");
            costs.Add(StyleSubCostTileThird(MakeSubCostTile(MetalsIconPath, LocalizationCatalog.T($"-{recipe.MetalsCost} Metais", $"-{recipe.MetalsCost} Metals"), isHolo: false), isLast: false));
            costs.Add(StyleSubCostTileThird(MakeSubCostTile(MineralsIconPath, LocalizationCatalog.T($"-{recipe.MineralsCost} Minerais", $"-{recipe.MineralsCost} Minerals"), isHolo: false), isLast: false));
            costs.Add(StyleSubCostTileThird(MakeSubCostTile(SovereignsIconPath, $"-{recipe.SovereignsCost:N0} SOB", isHolo: false), isLast: true));
            infoCol.Add(costs);

            var autoEqToggle = new Toggle(LocalizationCatalog.T("Equipar imediatamente na Nave-Mãe após forjar", "Immediately install on Mothership after forging"))
            {
                name = "ShipForgeAutoEquipToggle",
                value = _autoEquipOnForge
            };
            autoEqToggle.AddToClassList("sf-autoequip-toggle");
            autoEqToggle.RegisterValueChangedCallback(evt => _autoEquipOnForge = evt.newValue);
            infoCol.Add(autoEqToggle);

            split.Add(stage);
            split.Add(infoCol);

            var btnRow = new VisualElement();
            btnRow.AddToClassList("sf-sub-btn-row");

            string capturedForgeId = recipe.ItemId;
            Button confirmBtn = null;
            confirmBtn = new Button(() => TriggerHammerStrikeAndExecute(confirmBtn, () => ExecuteConfirmedForge(capturedForgeId)))
            {
                name = "ShipForgeConfirmExecuteBtn",
                text = string.Empty
            };
            confirmBtn.AddToClassList("sf-primary-cta");
            ApplyStarButtonIcon(confirmBtn, LocalizationCatalog.T("CONFIRMAR FORJA", "CONFIRM FORGE"), new Color(1f, 250f / 255f, 236f / 255f), 13.5f, 0.7f, iconSize: 14f, gap: 6f, wrapText: true, strongShadow: true);
            confirmBtn.AddToClassList("sf-sub-primary-cta");
            confirmBtn.style.backgroundImage = new StyleBackground(LoadTex(CraftBtnResourcePath));

            var cancelBtn = new Button(CloseSubModal)
            {
                name = "ShipForgeConfirmCancelBtn",
                text = LocalizationCatalog.T("CANCELAR", "CANCEL")
            };
            cancelBtn.AddToClassList("sf-secondary-cta");

            btnRow.Add(WrapCtaWithLiveFx(confirmBtn, CtaFxMode.MoltenForge, isSubModal: true));
            btnRow.Add(cancelBtn);

            _subModalContent.Add(kicker);
            _subModalContent.Add(title);
            _subModalContent.Add(split);
            _subModalContent.Add(btnRow);

            ShowSubModal();
        }

        private void ExecuteConfirmedForge(string itemId)
        {
            if (_session == null) return;
            var res = _session.ForgeShipModule(itemId, autoEquip: _autoEquipOnForge);
            _feedbackMsg = res.Message;
            _feedbackIsError = !res.Ok;
            if (!res.Ok)
            {
                CloseSubModal();
                SfxBus.RaiseToast(res.Message);
                RefreshAll();
                return;
            }

            SfxBus.RaiseToast(res.Message);
            Notify3DForgeBurst(blueprintDecoded: false);
            _onStateMutated?.Invoke();
            RefreshAll();
            OpenForgeResultModal(itemId, res.AutoEquipped);
        }

        // ---- SUB-MODAL 2: RESULTADO ÉPICO DA FORJA ----
        public void OpenForgeResultModal(string itemId, bool wasAutoEquipped)
        {
            var recipe = ShipForgeBlueprintSystem.GetRecipeByItemId(itemId);
            var def = ItemCatalog.Get(itemId);
            if (recipe == null || def == null || _subModalContent == null) return;

            _activeSubModal = SubModalKind.ForgeResult;
            _subModalCard.RemoveFromClassList("sf-submodal-card--wide");
            _subModalContent.Clear();

            bool isEn = IsEnglish();
            string rarityTitle = GetRarityLabel(recipe.Rarity, isEn);
            var kicker = new Label(LocalizationCatalog.T(
                $"FUNDIÇÃO {rarityTitle} CONCLUÍDA",
                $"{rarityTitle} FORGING COMPLETE"));
            kicker.AddToClassList("sf-sub-kicker");
            kicker.AddToClassList("sf-sub-kicker--gold");

            var title = new Label(def.Name.Replace(" [Nave]", ""));
            title.AddToClassList("sf-sub-title");

            var heroRow = new VisualElement();
            heroRow.AddToClassList("sf-sub-hero-row");
            var burstTex = LoadTex(ResultBurstResourcePath);
            if (burstTex != null)
            {
                var burst = new Image { image = burstTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                burst.AddToClassList("sf-sub-burst-bg");
                burst.style.opacity = 0.16f;
                burst.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
                heroRow.Add(burst);
            }
            string iconPath = !string.IsNullOrEmpty(def.ThumbnailResourcePath) ? def.ThumbnailResourcePath : MothershipLoadoutSystem.GetSlotDefaultIconPath(recipe.Slot);
            var icon = new Image { image = LoadTex(iconPath), scaleMode = ScaleMode.ScaleToFit };
            icon.AddToClassList("sf-sub-icon");
            icon.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
            heroRow.Add(icon);

            var currentStats = MothershipLoadoutSystem.ComputeStats(_session?.GetOrCreateMothershipLoadout());
            string cpFooter = isEn ? $"\nTotal Ship Power: {currentStats.CombatPower:N0} CP" : $"\nPoder Total da Nave: {currentStats.CombatPower:N0} PC";
            var desc = new Label((wasAutoEquipped
                ? LocalizationCatalog.T(
                    $"Módulo forjado e instalado automaticamente na Nave-Mãe!\n{MothershipLoadoutSystem.FormatPartBonusSummary(def, false)}",
                    $"Module forged and automatically installed on the Mothership!\n{MothershipLoadoutSystem.FormatPartBonusSummary(def, true)}")
                : LocalizationCatalog.T(
                    $"Módulo forjado e guardado no estoque do Hangar!\n{MothershipLoadoutSystem.FormatPartBonusSummary(def, false)}",
                    $"Module forged and stored in Hangar inventory!\n{MothershipLoadoutSystem.FormatPartBonusSummary(def, true)}")) + cpFooter);
            desc.AddToClassList("sf-sub-body");

            var btnRow = new VisualElement();
            btnRow.AddToClassList("sf-sub-btn-row");

            if (!wasAutoEquipped)
            {
                var eqBtn = new Button(() =>
                {
                    if (_session != null)
                    {
                        var eqRes = _session.EquipMothershipPart(itemId);
                        _feedbackMsg = eqRes.Message;
                        _feedbackIsError = !eqRes.Ok;
                        if (eqRes.Ok) _onStateMutated?.Invoke();
                    }
                    CloseSubModal();
                    RefreshAll();
                })
                {
                    name = "ShipForgeResultEquipBtn",
                    text = LocalizationCatalog.T("EQUIPAR NA NAVE AGORA", "INSTALL ON SHIP NOW")
                };
                eqBtn.AddToClassList("sf-primary-cta");
                eqBtn.AddToClassList("sf-sub-primary-cta");
                eqBtn.style.backgroundImage = new StyleBackground(LoadTex(CraftBtnResourcePath));
                btnRow.Add(WrapCtaWithLiveFx(eqBtn, CtaFxMode.MoltenForge, isSubModal: true));
            }

            var okBtn = new Button(CloseSubModal)
            {
                name = "ShipForgeResultCloseBtn",
                text = LocalizationCatalog.T("CONTINUAR NA FORJA", "CONTINUE FORGING")
            };
            okBtn.AddToClassList(wasAutoEquipped ? "sf-primary-cta" : "sf-secondary-cta");
            if (wasAutoEquipped)
            {
                okBtn.AddToClassList("sf-sub-primary-cta");
                okBtn.style.backgroundImage = new StyleBackground(LoadTex(CraftBtnResourcePath));
                btnRow.Add(WrapCtaWithLiveFx(okBtn, CtaFxMode.MoltenForge, isSubModal: true));
            }
            else
            {
                btnRow.Add(okBtn);
            }

            var middle = new VisualElement();
            middle.AddToClassList("sf-sub-middle");
            middle.Add(heroRow);
            middle.Add(desc);

            _subModalContent.Add(WrapKickerWithStarOrnaments(kicker));
            _subModalContent.Add(title);
            _subModalContent.Add(middle);
            _subModalContent.Add(btnRow);

            ShowSubModal();
        }

        // ---- SUB-MODAL 3: DECODIFICAÇÃO DE BLUEPRINT (LAYOUT HORIZONTAL AAA + LETRAS ANU FLUINDO) ----
        public void OpenBlueprintUnlockModal(string itemId)
        {
            var recipe = ShipForgeBlueprintSystem.GetRecipeByItemId(itemId);
            var def = ItemCatalog.Get(itemId);
            if (recipe == null || def == null || !recipe.RequiresBlueprint || _subModalContent == null) return;
            var bpDef = ItemCatalog.Get(recipe.BlueprintItemId);

            bool isEn = IsEnglish();
            _activeSubModal = SubModalKind.BlueprintUnlock;
            _subModalCard.RemoveFromClassList("sf-submodal-card--wide");
            _subModalContent.Clear();

            var kicker = new Label(LocalizationCatalog.T("DECODIFICAÇÃO DE PROJETO HOLOGRÁFICO", "HOLOGRAPHIC BLUEPRINT DECRYPTION"));
            kicker.AddToClassList("sf-sub-kicker");
            var title = new Label((bpDef != null ? bpDef.Name : recipe.BlueprintItemId).Replace(" [Nave]", ""));
            title.AddToClassList("sf-sub-title");

            // Palco holográfico esquerdo: módulo em destaque limpo (sem inset/badge sobrepostos)
            var split = new VisualElement();
            split.AddToClassList("sf-sub-split");

            var stage = new VisualElement { pickingMode = PickingMode.Ignore };
            stage.AddToClassList("sf-sub-stage");
            stage.AddToClassList("sf-sub-stage--holo");
            ConfigureSplitStageLayout(stage);

            var burstTex = LoadTex(ResultBurstResourcePath);
            if (burstTex != null)
            {
                var burst = new Image { image = burstTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                burst.AddToClassList("sf-sub-stage-burst");
                burst.style.opacity = 0.16f;
                burst.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
                stage.Add(burst);
            }

            string modIconPath = !string.IsNullOrEmpty(def.ThumbnailResourcePath) ? def.ThumbnailResourcePath : MothershipLoadoutSystem.GetSlotDefaultIconPath(recipe.Slot);
            var modIcon = new Image { image = LoadTex(modIconPath), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            modIcon.AddToClassList("sf-sub-stage-icon");
            StyleSplitStageIcon(modIcon);
            stage.Add(modIcon);

            var stageBadge = new Label($"{GetRarityLabel(recipe.Rarity, isEn)} · T{recipe.Tier} · {GetShortSlotLabel(recipe.Slot, isEn)}");
            stageBadge.AddToClassList("sf-sub-stage-badge");
            stageBadge.AddToClassList("sf-sub-stage-badge--holo");
            StyleSplitStageBadge(stageBadge);
            stage.Add(stageBadge);

            // Coluna direita: selo compacto do Blueprint + explicação + bônus do módulo + prévia de 3 custos
            var infoCol = new VisualElement();
            infoCol.AddToClassList("sf-sub-info-col");

            var bpHeaderRow = new VisualElement();
            bpHeaderRow.style.flexDirection = FlexDirection.Row;
            bpHeaderRow.style.alignItems = Align.Center;
            bpHeaderRow.style.marginBottom = 8f;
            bpHeaderRow.style.flexShrink = 0f;

            var bpInset = new VisualElement { pickingMode = PickingMode.Ignore };
            bpInset.AddToClassList("sf-sub-bp-inset");
            StyleInlineInset(bpInset, size: 54f, pad: 4f);
            var bpIcon = new Image { image = LoadTex(ShipForgeBlueprintSystem.ResolveBlueprintIconPath(recipe.Rarity)), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            bpIcon.AddToClassList("sf-sub-bp-inset-img");
            bpIcon.style.width = 44f;
            bpIcon.style.height = 44f;
            bpIcon.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
            bpInset.Add(bpIcon);
            bpHeaderRow.Add(bpInset);

            string cleanBpName = (bpDef?.Name ?? "Blueprint").Replace(" [Nave]", "");
            string cleanModName = def.Name.Replace(" [Nave]", "");
            var desc = new Label(LocalizationCatalog.T(
                $"Consumir 1× {cleanBpName} para liberar permanentemente a forja de {cleanModName}.",
                $"Consume 1× {cleanBpName} to permanently unlock forging {cleanModName}."));
            desc.AddToClassList("sf-sub-info-desc");
            desc.style.marginBottom = 0f;
            desc.style.flexGrow = 1f;
            desc.style.flexShrink = 1f;
            bpHeaderRow.Add(desc);
            infoCol.Add(bpHeaderRow);

            var statsBox = new VisualElement();
            statsBox.AddToClassList("sf-sub-stats-box");
            statsBox.AddToClassList("sf-sub-stats-box--holo");
            var statsTxt = new Label(MothershipLoadoutSystem.FormatPartBonusSummary(def, isEn));
            statsTxt.AddToClassList("sf-sub-stats-txt");
            statsBox.Add(statsTxt);
            infoCol.Add(statsBox);

            var costKicker = new Label(LocalizationCatalog.T("CUSTO FUTURO DA FORJA", "FUTURE FORGE COST"));
            costKicker.AddToClassList("sf-sub-cost-kicker");
            costKicker.AddToClassList("sf-sub-cost-kicker--holo");
            infoCol.Add(costKicker);

            var costPreview = new VisualElement();
            costPreview.AddToClassList("sf-sub-cost-grid");
            costPreview.Add(StyleSubCostTileThird(MakeSubCostTile(MetalsIconPath, LocalizationCatalog.T($"{recipe.MetalsCost} Metais", $"{recipe.MetalsCost} Metals"), isHolo: true), isLast: false));
            costPreview.Add(StyleSubCostTileThird(MakeSubCostTile(MineralsIconPath, LocalizationCatalog.T($"{recipe.MineralsCost} Minerais", $"{recipe.MineralsCost} Minerals"), isHolo: true), isLast: false));
            costPreview.Add(StyleSubCostTileThird(MakeSubCostTile(SovereignsIconPath, $"{recipe.SovereignsCost:N0} SOB", isHolo: true), isLast: true));
            infoCol.Add(costPreview);

            split.Add(stage);
            split.Add(infoCol);

            var btnRow = new VisualElement();
            btnRow.AddToClassList("sf-sub-btn-row");

            string capturedDecodeId = recipe.ItemId;
            var decodeBtn = new Button(() =>
            {
                _subAnuBurstBoost = 1.0f;
                PlayDecodeTransitionThenExecute(capturedDecodeId);
            })
            {
                name = "ShipForgeDecodeConfirmBtn",
                text = string.Empty
            };
            decodeBtn.AddToClassList("sf-primary-cta");
            ApplyStarButtonIcon(decodeBtn, LocalizationCatalog.T("DECODIFICAR & DESBLOQUEAR", "DECODE & UNLOCK"), new Color(1f, 250f / 255f, 236f / 255f), 13.5f, 0.7f, iconSize: 14f, gap: 6f, wrapText: true, strongShadow: true);
            decodeBtn.AddToClassList("sf-sub-primary-cta");
            decodeBtn.AddToClassList("sf-primary-cta--cyan");
            decodeBtn.style.backgroundImage = new StyleBackground(LoadTex(UnlockBtnResourcePath));

            var cancelBtn = new Button(CloseSubModal)
            {
                name = "ShipForgeDecodeCancelBtn",
                text = LocalizationCatalog.T("CANCELAR", "CANCEL")
            };
            cancelBtn.AddToClassList("sf-secondary-cta");

            btnRow.Add(WrapCtaWithLiveFx(decodeBtn, CtaFxMode.AnuCipher, isSubModal: true));
            btnRow.Add(cancelBtn);

            _subModalContent.Add(kicker);
            _subModalContent.Add(title);
            _subModalContent.Add(split);
            _subModalContent.Add(btnRow);

            ShowSubModal();
        }

        private void PlayDecodeTransitionThenExecute(string itemId)
        {
            if (!Application.isPlaying || _decodeVideoOverlay == null || _decodeVideoImg == null)
            {
                ExecuteBlueprintDecode(itemId);
                return;
            }

            string fullPath = Path.Combine(Application.streamingAssetsPath, "Videos", DecodeTransitionVideoFileName);
            if (!File.Exists(fullPath))
            {
                ExecuteBlueprintDecode(itemId);
                return;
            }

            if (_isDecodeVideoPlaying) return;
            _pendingDecodeItemId = itemId;
            _isDecodeVideoPlaying = true;
            _decodeVideoElapsed = 0f;

            if (_decodeVideoRt == null)
            {
                _decodeVideoRt = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32)
                {
                    name = "ShipForgeDecodeVideoRT"
                };
                _decodeVideoRt.Create();
            }

            if (_decodeVideoPlayer == null)
            {
                _decodeVideoPlayer = gameObject.AddComponent<VideoPlayer>();
                _decodeVideoPlayer.playOnAwake = false;
                _decodeVideoPlayer.isLooping = false;
                _decodeVideoPlayer.renderMode = VideoRenderMode.RenderTexture;
                _decodeVideoPlayer.targetTexture = _decodeVideoRt;
                _decodeVideoPlayer.audioOutputMode = VideoAudioOutputMode.None;
                _decodeVideoPlayer.aspectRatio = VideoAspectRatio.FitOutside;
                _decodeVideoPlayer.skipOnDrop = true;
                _decodeVideoPlayer.prepareCompleted += OnDecodeVideoPrepared;
                _decodeVideoPlayer.loopPointReached += OnDecodeVideoEnded;
                _decodeVideoPlayer.errorReceived += OnDecodeVideoError;
            }

            _decodeVideoImg.image = _decodeVideoRt;
            _decodeVideoOverlay.style.display = DisplayStyle.Flex;
            _decodeVideoPlayer.Stop();
            _decodeVideoPlayer.source = VideoSource.Url;
            _decodeVideoPlayer.url = new Uri(fullPath).AbsoluteUri;
            _decodeVideoPlayer.Prepare();
        }

        private void OnDecodeVideoPrepared(VideoPlayer vp)
        {
            if (!_isDecodeVideoPlaying || vp == null) return;
            vp.Play();
        }

        private void OnDecodeVideoEnded(VideoPlayer vp)
        {
            FinishDecodeTransitionVideo();
        }

        private void OnDecodeVideoError(VideoPlayer vp, string message)
        {
            FinishDecodeTransitionVideo();
        }

        private void FinishDecodeTransitionVideo()
        {
            if (!_isDecodeVideoPlaying) return;
            string itemId = _pendingDecodeItemId;
            StopAndHideDecodeVideo();
            if (!string.IsNullOrEmpty(itemId))
                ExecuteBlueprintDecode(itemId);
        }

        private void StopAndHideDecodeVideo()
        {
            _isDecodeVideoPlaying = false;
            _pendingDecodeItemId = null;
            _decodeVideoElapsed = 0f;
            if (_decodeVideoPlayer != null && _decodeVideoPlayer.isPlaying)
                _decodeVideoPlayer.Stop();
            if (_decodeVideoOverlay != null)
                _decodeVideoOverlay.style.display = DisplayStyle.None;
        }

        private void DisposeDecodeVideo()
        {
            StopAndHideDecodeVideo();
            if (_decodeVideoPlayer != null)
            {
                _decodeVideoPlayer.prepareCompleted -= OnDecodeVideoPrepared;
                _decodeVideoPlayer.loopPointReached -= OnDecodeVideoEnded;
                _decodeVideoPlayer.errorReceived -= OnDecodeVideoError;
                _decodeVideoPlayer.targetTexture = null;
                if (Application.isPlaying) Destroy(_decodeVideoPlayer);
                else DestroyImmediate(_decodeVideoPlayer);
                _decodeVideoPlayer = null;
            }
            if (_decodeVideoRt != null)
            {
                _decodeVideoRt.Release();
                if (Application.isPlaying) Destroy(_decodeVideoRt);
                else DestroyImmediate(_decodeVideoRt);
                _decodeVideoRt = null;
            }
        }

        /// <summary>
        /// Executa a decodificação do Blueprint da receita informada e sempre apresenta o
        /// Sub-Modal AAA de Resultado (<see cref="OpenBlueprintDecodeResultModal"/>) — Sucesso ou Falha.
        /// </summary>
        public ShipForgeActionResult ExecuteBlueprintDecode(string itemId)
        {
            var recipe = ShipForgeBlueprintSystem.GetRecipeByItemId(itemId)
                ?? ShipForgeBlueprintSystem.GetRecipeByBlueprintId(itemId);
            string targetItemId = recipe != null ? recipe.ItemId : (itemId ?? "");

            if (_session == null)
            {
                var noSession = new ShipForgeActionResult
                {
                    Ok = false,
                    Message = LocalizationCatalog.T("Sessão indisponível para decodificar Blueprint.", "Session unavailable to decode Blueprint.")
                };
                _feedbackMsg = noSession.Message;
                _feedbackIsError = true;
                OpenBlueprintDecodeResultModal(targetItemId, success: false, resultMessage: noSession.Message);
                return noSession;
            }

            string lookupId = recipe != null && !string.IsNullOrEmpty(recipe.BlueprintItemId)
                ? recipe.BlueprintItemId
                : targetItemId;
            var res = _session.UnlockShipForgeBlueprint(lookupId);
            _feedbackMsg = res.Message;
            _feedbackIsError = !res.Ok;

            if (res.Ok)
            {
                if (Application.isPlaying)
                {
                    var played = MysticAudioRuntimeService.PlayGeneral("ui_decode_success", Vector3.zero, 0.92f, is2D: true, pitchJitter: 0f);
                    if (played == null && MysticAudioRuntimeService.Instance == null)
                        GameAudioManager.PlaySfxResourceGlobal("Audio/SFX/mystic_general/gen_ui_decode_success", 0.92f);
                }
                Notify3DForgeBurst(blueprintDecoded: true);
                _onStateMutated?.Invoke();
            }
            else
            {
                SfxBus.RaiseToast(res.Message);
            }

            RefreshAll();
            OpenBlueprintDecodeResultModal(targetItemId, success: res.Ok, resultMessage: res.Message);
            return res;
        }

        // ---- SUB-MODAL 6: RESULTADO DA DECODIFICAÇÃO DE BLUEPRINT (LAYOUT HORIZONTAL AAA) ----
        public void OpenBlueprintDecodeResultModal(string itemId, bool success, string resultMessage = null)
        {
            if (_subModalContent == null) return;
            var recipe = ShipForgeBlueprintSystem.GetRecipeByItemId(itemId)
                ?? ShipForgeBlueprintSystem.GetRecipeByBlueprintId(itemId);
            var def = recipe != null ? ItemCatalog.Get(recipe.ItemId) : ItemCatalog.Get(itemId);
            var bpDef = recipe != null && !string.IsNullOrEmpty(recipe.BlueprintItemId)
                ? ItemCatalog.Get(recipe.BlueprintItemId)
                : null;

            _activeSubModal = SubModalKind.BlueprintDecodeResult;
            _lastDecodeResultSuccess = success;
            ResetHammerAndBurstState();
            if (_subModalBurstCanvas != null) _subModalBurstCanvas.style.display = DisplayStyle.None;
            _subModalCard.RemoveFromClassList("sf-submodal-card--wide");
            _subModalContent.Clear();

            bool isEn = IsEnglish();
            string cleanModName = (def != null ? def.Name : (recipe != null ? recipe.ItemId : (itemId ?? "Blueprint"))).Replace(" [Nave]", "");
            string cleanBpName = (bpDef != null ? bpDef.Name : cleanModName).Replace(" [Nave]", "");

            var kicker = new Label(success
                ? LocalizationCatalog.T("DECODIFICAÇÃO CONCLUÍDA COM SUCESSO", "DECRYPTION COMPLETED SUCCESSFULLY")
                : LocalizationCatalog.T("FALHA NA DECODIFICAÇÃO DO BLUEPRINT", "BLUEPRINT DECRYPTION FAILED"));
            kicker.AddToClassList("sf-sub-kicker");
            kicker.AddToClassList(success ? "sf-sub-kicker--success" : "sf-sub-kicker--error");

            var title = new Label(success ? cleanModName : cleanBpName);
            title.AddToClassList("sf-sub-title");

            // Layout dividido horizontalmente: ícone limpo à esquerda + status/brasão e infos à direita (zero sobreposição)
            var split = new VisualElement();
            split.AddToClassList("sf-sub-split");

            var stage = new VisualElement { pickingMode = PickingMode.Ignore };
            stage.AddToClassList("sf-sub-stage");
            stage.AddToClassList(success ? "sf-sub-stage--success" : "sf-sub-stage--error");
            ConfigureSplitStageLayout(stage);

            var auraTex = LoadTex(success ? DecodeSuccessAuraResourcePath : DecodeErrorAuraResourcePath);
            if (auraTex != null)
            {
                var aura = new Image { image = auraTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                aura.AddToClassList("sf-sub-aura-bg");
                aura.style.opacity = 0.16f;
                aura.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
                stage.Add(aura);
            }

            if (def != null && recipe != null)
            {
                string mainIconPath = success
                    ? (!string.IsNullOrEmpty(def.ThumbnailResourcePath) ? def.ThumbnailResourcePath : MothershipLoadoutSystem.GetSlotDefaultIconPath(recipe.Slot))
                    : ShipForgeBlueprintSystem.ResolveBlueprintIconPath(recipe.Rarity);
                var mainIcon = new Image { image = LoadTex(mainIconPath), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                mainIcon.AddToClassList("sf-sub-stage-icon");
                StyleSplitStageIcon(mainIcon);
                stage.Add(mainIcon);

                var stageBadge = new Label($"{GetRarityLabel(recipe.Rarity, isEn)} · T{recipe.Tier} · {GetShortSlotLabel(recipe.Slot, isEn)}");
                stageBadge.AddToClassList("sf-sub-stage-badge");
                stageBadge.AddToClassList(success ? "sf-sub-stage-badge--success" : "sf-sub-stage-badge--error");
                StyleSplitStageBadge(stageBadge);
                stage.Add(stageBadge);
            }

            var infoCol = new VisualElement();
            infoCol.AddToClassList("sf-sub-info-col");

            var statusRow = new VisualElement();
            statusRow.AddToClassList("sf-sub-status-row");
            statusRow.style.flexDirection = FlexDirection.Row;
            statusRow.style.alignItems = Align.Center;
            statusRow.style.marginBottom = 8f;
            statusRow.style.flexShrink = 0f;

            var crestTex = LoadTex(success ? DecodeSuccessCrestResourcePath : DecodeErrorCrestResourcePath);
            if (crestTex != null)
            {
                var crestInset = new VisualElement { pickingMode = PickingMode.Ignore };
                crestInset.AddToClassList("sf-sub-crest-inset");
                if (!success) crestInset.AddToClassList("sf-sub-crest-inset--error");
                StyleInlineInset(crestInset, size: 46f, pad: 4f);
                var crestImg = new Image
                {
                    name = success ? "ShipForgeDecodeSuccessCrest" : "ShipForgeDecodeErrorCrest",
                    image = crestTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                crestImg.AddToClassList("sf-sub-crest-inset-img");
                crestImg.style.width = 36f;
                crestImg.style.height = 36f;
                crestImg.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
                crestInset.Add(crestImg);
                statusRow.Add(crestInset);
            }

            var statusPill = new Label(success
                ? LocalizationCatalog.T(
                    $"✓ PROJETO {(recipe != null ? GetRarityLabel(recipe.Rarity, false) : "ESPACIAL")} DESBLOQUEADO",
                    $"✓ {(recipe != null ? GetRarityLabel(recipe.Rarity, true) : "SHIP")} SCHEMATIC UNLOCKED")
                : LocalizationCatalog.T("DECODIFICAÇÃO INTERROMPIDA", "DECRYPTION ABORTED"));
            statusPill.AddToClassList("sf-decode-pill");
            statusPill.AddToClassList(success ? "sf-decode-pill--success" : "sf-decode-pill--error");
            statusPill.style.marginBottom = 0f;
            statusPill.style.alignSelf = Align.Center;
            statusPill.style.flexShrink = 1f;
            statusPill.style.whiteSpace = WhiteSpace.Normal;
            statusRow.Add(statusPill);
            infoCol.Add(statusRow);

            var btnRow = new VisualElement();
            btnRow.AddToClassList("sf-sub-btn-row");

            if (success)
            {
                var desc = new Label(LocalizationCatalog.T(
                    $"Projeto gravado na memória da Forja! Agora você pode forjar {cleanModName} quantas vezes quiser.",
                    $"Schematic stored in Ship Forge memory! You can now forge {cleanModName} anytime."));
                desc.AddToClassList("sf-sub-info-desc");
                infoCol.Add(desc);

                if (def != null)
                {
                    var statsBox = new VisualElement();
                    statsBox.AddToClassList("sf-sub-stats-box");
                    var statsTxt = new Label(MothershipLoadoutSystem.FormatPartBonusSummary(def, isEn));
                    statsTxt.AddToClassList("sf-sub-stats-txt");
                    statsBox.Add(statsTxt);
                    infoCol.Add(statsBox);
                }

                bool canForgeNow = recipe != null
                    && _session != null
                    && ShipForgeBlueprintSystem.HasMaterials(recipe, _session.ResourceMine, _session.Inventory);

                if (recipe != null)
                {
                    var costKicker = new Label(LocalizationCatalog.T("CUSTO PARA FORJAR ESTE MÓDULO", "MODULE FORGING COST"));
                    costKicker.AddToClassList("sf-sub-cost-kicker");
                    costKicker.AddToClassList("sf-sub-cost-kicker--holo");
                    infoCol.Add(costKicker);

                    var have = ShipForgeBlueprintSystem.ReadMaterials(_session?.ResourceMine, _session?.Inventory);
                    var costPreview = new VisualElement();
                    costPreview.AddToClassList("sf-sub-cost-grid");
                    costPreview.Add(StyleSubCostTileThird(MakeSubCostTile(MetalsIconPath,
                        LocalizationCatalog.T($"{recipe.MetalsCost} Metais", $"{recipe.MetalsCost} Metals"),
                        isHolo: true, isMissing: have.HaveMetals < recipe.MetalsCost), isLast: false));
                    costPreview.Add(StyleSubCostTileThird(MakeSubCostTile(MineralsIconPath,
                        LocalizationCatalog.T($"{recipe.MineralsCost} Minerais", $"{recipe.MineralsCost} Minerals"),
                        isHolo: true, isMissing: have.HaveMinerals < recipe.MineralsCost), isLast: false));
                    costPreview.Add(StyleSubCostTileThird(MakeSubCostTile(SovereignsIconPath,
                        $"{recipe.SovereignsCost:N0} SOB",
                        isHolo: true, isMissing: have.HaveSovereigns < recipe.SovereignsCost), isLast: true));
                    infoCol.Add(costPreview);
                }

                if (canForgeNow && recipe != null)
                {
                    string forgeId = recipe.ItemId;
                    var forgeNowBtn = new Button(() => OpenForgeConfirmModal(forgeId))
                    {
                        name = "ShipForgeDecodeResultForgeNowBtn",
                        text = string.Empty
                    };
                    forgeNowBtn.AddToClassList("sf-primary-cta");
                    ApplyStarButtonIcon(forgeNowBtn, LocalizationCatalog.T("FORJAR MÓDULO AGORA", "FORGE MODULE NOW"), new Color(1f, 250f / 255f, 236f / 255f), 13.5f, 0.7f, iconSize: 14f, gap: 6f, wrapText: true, strongShadow: true);
                    forgeNowBtn.AddToClassList("sf-sub-primary-cta");
                    forgeNowBtn.style.backgroundImage = new StyleBackground(LoadTex(CraftBtnResourcePath));
                    btnRow.Add(WrapCtaWithLiveFx(forgeNowBtn, CtaFxMode.MoltenForge, isSubModal: true));

                    var closeBtn = new Button(CloseSubModal)
                    {
                        name = "ShipForgeDecodeResultCloseBtn",
                        text = LocalizationCatalog.T("CONTINUAR NA FORJA", "CONTINUE FORGING")
                    };
                    closeBtn.AddToClassList("sf-secondary-cta");
                    btnRow.Add(closeBtn);
                }
                else
                {
                    var closeBtn = new Button(CloseSubModal)
                    {
                        name = "ShipForgeDecodeResultCloseBtn",
                        text = string.Empty
                    };
                    closeBtn.AddToClassList("sf-primary-cta");
                    ApplyStarButtonIcon(closeBtn, LocalizationCatalog.T("CONTINUAR NA FORJA", "CONTINUE FORGING"), new Color(1f, 250f / 255f, 236f / 255f), 13.5f, 0.7f, iconSize: 14f, gap: 6f, wrapText: true, strongShadow: true);
                    closeBtn.AddToClassList("sf-sub-primary-cta");
                    closeBtn.AddToClassList("sf-primary-cta--cyan");
                    closeBtn.style.backgroundImage = new StyleBackground(LoadTex(UnlockBtnResourcePath));
                    btnRow.Add(WrapCtaWithLiveFx(closeBtn, CtaFxMode.AnuCipher, isSubModal: true));
                }
            }
            else
            {
                string failReason = !string.IsNullOrWhiteSpace(resultMessage)
                    ? resultMessage
                    : LocalizationCatalog.T(
                        "Não foi possível decodificar este Blueprint. Verifique se você possui o projeto na bolsa e se ele ainda não foi desbloqueado.",
                        "Unable to decode this Blueprint. Verify you own the schematic in your bag and that it is not already unlocked.");

                var diagBox = new VisualElement();
                diagBox.AddToClassList("sf-decode-diag-box");
                diagBox.AddToClassList("sf-decode-diag-box--error");
                var diagLbl = new Label(failReason) { name = "ShipForgeDecodeFailureReasonLbl" };
                diagLbl.AddToClassList("sf-decode-diag-text");
                diagBox.Add(diagLbl);
                infoCol.Add(diagBox);

                bool stillLocked = recipe != null && !ShipForgeBlueprintSystem.IsRecipeUnlocked(_session?.Hangar, recipe);
                if (stillLocked)
                {
                    var guideBtn = new Button(OpenDropGuideModal)
                    {
                        name = "ShipForgeDecodeResultDropGuideBtn",
                        text = LocalizationCatalog.T("VER ONDE DROPA", "VIEW DROP TABLE")
                    };
                    guideBtn.AddToClassList("sf-primary-cta");
                    guideBtn.AddToClassList("sf-sub-primary-cta");
                    guideBtn.AddToClassList("sf-primary-cta--cyan");
                    guideBtn.style.backgroundImage = new StyleBackground(LoadTex(UnlockBtnResourcePath));
                    btnRow.Add(WrapCtaWithLiveFx(guideBtn, CtaFxMode.AnuCipher, isSubModal: true));
                }

                var closeBtn = new Button(CloseSubModal)
                {
                    name = "ShipForgeDecodeResultCloseBtn",
                    text = LocalizationCatalog.T("FECHAR [ESC]", "CLOSE [ESC]")
                };
                closeBtn.AddToClassList("sf-secondary-cta");
                if (!stillLocked) closeBtn.AddToClassList("sf-secondary-cta--solo");
                btnRow.Add(closeBtn);
            }

            split.Add(stage);
            split.Add(infoCol);

            _subModalContent.Add(success ? WrapKickerWithStarOrnaments(kicker) : (VisualElement)kicker);
            _subModalContent.Add(title);
            _subModalContent.Add(split);
            _subModalContent.Add(btnRow);

            ShowSubModal();
        }

        // ---- SUB-MODAL 4: GUIA TÁTICO DE DROP DE BLUEPRINTS ----
        public void OpenDropGuideModal()
        {
            if (_subModalContent == null) return;
            _activeSubModal = SubModalKind.DropGuide;
            _subModalCard.AddToClassList("sf-submodal-card--wide");
            _subModalContent.Clear();

            bool isEn = IsEnglish();
            var kicker = new Label(LocalizationCatalog.T("INTELIGÊNCIA DE SAQUE · BLUEPRINTS DA NAVE", "LOOT INTELLIGENCE · SHIP BLUEPRINTS"));
            kicker.AddToClassList("sf-sub-kicker");
            var title = new Label(LocalizationCatalog.T("ONDE DROPAR PROJETOS DE MÓDULOS ESPACIAIS", "WHERE TO DROP SHIP MODULE BLUEPRINTS"));
            title.AddToClassList("sf-sub-title");

            // 3 Cartões de Fontes de Drop (escaneáveis em 1 segundo e 100% simétricos!)
            var tiersRow = new VisualElement();
            tiersRow.AddToClassList("sf-guide-tiers-row");
            tiersRow.Add(BuildDropTierCard(
                LocalizationCatalog.T("SOLDADOS PLANETÁRIOS (NV.3+)", "PLANETARY SOLDIERS (LV.3+)"),
                LocalizationCatalog.T("1,1%–3,5% base · Raro (Nv.3–9), Raro/Épico (Nv.10–24), Épico/Lendário (Nv.25+)",
                    "1.1%–3.5% base · Rare (Lv.3–9), Rare/Epic (Lv.10–24), Epic/Legendary (Lv.25+)"),
                isBoss: false,
                isLast: false));
            tiersRow.Add(BuildDropTierCard(
                LocalizationCatalog.T("GENERAIS & CHEFES ÚNICOS", "GENERALS & UNIQUE BOSSES"),
                LocalizationCatalog.T("Generais: 9,0% base (até 22,6%) · Chefes Únicos: 21,3% base (até 37,7% c/ Sorte)",
                    "Generals: 9.0% base (up to 22.6%) · Unique Bosses: 21.3% base (up to 37.7% w/ Luck)"),
                isBoss: true,
                isLast: false));
            tiersRow.Add(BuildDropTierCard(
                LocalizationCatalog.T("NAVES EM ÓRBITA (ESPAÇO 3D)", "ORBITAL SHIPS (3D SPACE)"),
                LocalizationCatalog.T("Caças: 3,3% · Cruzadores c/ Escudo: 9,8% · Dreadnoughts Boss: 27,9%",
                    "Fighters: 3.3% · Shielded Cruisers: 9.8% · Boss Dreadnoughts: 27.9%"),
                isBoss: false,
                isLast: true));

            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "ShipForgeDropGuideScroll" };
            scroll.AddToClassList("sf-guide-scroll");

            var bpRecipes = ShipForgeBlueprintSystem.GetRecipes(null, onlyBlueprintLocked: true);
            for (int i = 0; i < bpRecipes.Count; i++)
            {
                var r = bpRecipes[i];
                var def = ItemCatalog.Get(r.ItemId);
                bool unlocked = ShipForgeBlueprintSystem.IsRecipeUnlocked(_session?.Hangar, r);
                int inBag = ShipForgeBlueprintSystem.CountInventoryBlueprintsForRecipe(_session?.Inventory, r);

                var row = new VisualElement();
                row.AddToClassList("sf-guide-row");

                var left = new VisualElement();
                left.AddToClassList("sf-guide-left");
                var ico = new Image { image = LoadTex(ShipForgeBlueprintSystem.ResolveBlueprintIconPath(r.Rarity)), scaleMode = ScaleMode.ScaleToFit };
                ico.AddToClassList("sf-guide-icon");
                var info = new VisualElement();
                info.AddToClassList("sf-guide-info");
                var nm = new Label($"[{GetRarityLabel(r.Rarity, isEn)}] {def?.Name?.Replace(" [Nave]", "") ?? r.ItemId}");
                nm.AddToClassList("sf-guide-name");
                var src = new Label(ResolveDropSource(r));
                src.AddToClassList("sf-guide-source");
                info.Add(nm);
                info.Add(src);
                left.Add(ico);
                left.Add(info);

                row.Add(left);

                if (!unlocked && inBag > 0)
                {
                    string capturedId = r.ItemId;
                    var decNowBtn = new Button(() =>
                    {
                        SelectRecipe(capturedId);
                        OpenBlueprintUnlockModal(capturedId);
                    })
                    {
                        text = string.Empty
                    };
                    decNowBtn.AddToClassList("sf-mini-btn");
                    ApplyStarButtonIcon(decNowBtn, LocalizationCatalog.T($"DECODIFICAR (×{inBag})", $"DECODE (×{inBag})"), new Color(224f / 255f, 252f / 255f, 1f), 11f, 0.5f, iconSize: 12f, gap: 5f);
                    row.Add(decNowBtn);
                }
                else
                {
                    Label badge = unlocked
                        ? new Label(LocalizationCatalog.T("✓ DESBLOQUEADO", "✓ UNLOCKED"))
                        : new Label(LocalizationCatalog.T("◇ PENDENTE", "◇ LOCKED"));
                    badge.AddToClassList(unlocked ? "sf-status-ok" : "sf-status-locked");
                    badge.AddToClassList("sf-status-badge");
                    row.Add(badge);
                }

                scroll.Add(row);
            }

            var btnRow = new VisualElement();
            btnRow.AddToClassList("sf-sub-btn-row");
            var closeBtn = new Button(CloseSubModal)
            {
                name = "ShipForgeDropGuideCloseBtn",
                text = LocalizationCatalog.T("FECHAR GUIA", "CLOSE GUIDE")
            };
            closeBtn.AddToClassList("sf-secondary-cta");
            closeBtn.AddToClassList("sf-secondary-cta--solo");
            btnRow.Add(closeBtn);

            _subModalContent.Add(kicker);
            _subModalContent.Add(title);
            _subModalContent.Add(tiersRow);
            _subModalContent.Add(scroll);
            _subModalContent.Add(btnRow);

            ShowSubModal();
        }

        // ---- SUB-MODAL 5: CONFIRMAR FUNDIÇÃO DE MÓDULO SOBRESSALENTE (45% RETORNO) ----
        public void OpenSmeltConfirmModal(string itemId)
        {
            var recipe = ShipForgeBlueprintSystem.GetRecipeByItemId(itemId);
            var def = ItemCatalog.Get(itemId);
            var yield = ShipForgeBlueprintSystem.GetModuleSmeltYield(itemId);
            if (recipe == null || def == null || !yield.Valid || _subModalContent == null) return;

            _activeSubModal = SubModalKind.ConfirmSmelt;
            _subModalCard.RemoveFromClassList("sf-submodal-card--wide");
            _subModalContent.Clear();

            var kicker = new Label(LocalizationCatalog.T("RECICLAGEM NO CADINHO · RETORNO DE 45%", "CRUCIBLE SMELTING · 45% MATERIAL RETURN"));
            kicker.AddToClassList("sf-sub-kicker");
            kicker.AddToClassList("sf-sub-kicker--gold");
            var title = new Label(def.Name.Replace(" [Nave]", ""));
            title.AddToClassList("sf-sub-title");

            var heroRow = new VisualElement();
            heroRow.AddToClassList("sf-sub-hero-row");
            string iconPath = !string.IsNullOrEmpty(def.ThumbnailResourcePath) ? def.ThumbnailResourcePath : MothershipLoadoutSystem.GetSlotDefaultIconPath(recipe.Slot);
            var icon = new Image { image = LoadTex(iconPath), scaleMode = ScaleMode.ScaleToFit };
            icon.AddToClassList("sf-sub-icon");
            icon.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
            heroRow.Add(icon);

            var body = new Label(LocalizationCatalog.T(
                "Fundir 1 cópia sobressalente deste módulo no cadinho da Forja Espacial? O módulo equipado na Nave-Mãe NÃO será afetado.",
                "Smelt 1 spare copy of this module in the Ship Forge crucible? The module currently installed on the Mothership will NOT be affected."));
            body.AddToClassList("sf-sub-body");

            var returns = new VisualElement();
            returns.AddToClassList("sf-sub-cost-strip");
            returns.Add(MakeSubCostChip(MetalsIconPath, LocalizationCatalog.T($"+{yield.Metals} Metais", $"+{yield.Metals} Metals")));
            returns.Add(MakeSubCostChip(MineralsIconPath, LocalizationCatalog.T($"+{yield.Minerals} Minerais", $"+{yield.Minerals} Minerals")));
            returns.Add(MakeSubCostChip(SovereignsIconPath, $"+{yield.Sovereigns:N0} SOB"));

            var btnRow = new VisualElement();
            btnRow.AddToClassList("sf-sub-btn-row");

            string capturedSmeltId = recipe.ItemId;
            Button smeltBtn = null;
            smeltBtn = new Button(() => TriggerHammerStrikeAndExecute(smeltBtn, () =>
            {
                if (_session == null) return;
                var res = ShipForgeBlueprintSystem.TrySmeltSpareShipModule(_session.ResourceMine, _session.Inventory, capturedSmeltId);
                _feedbackMsg = res.Message;
                _feedbackIsError = !res.Ok;
                if (res.Ok)
                {
                    _session.Log(res.Message);
                    SfxBus.RaiseToast(res.Message);
                    Notify3DForgeBurst(blueprintDecoded: false);
                    _onStateMutated?.Invoke();
                }
                CloseSubModal();
                RefreshAll();
            }))
            {
                name = "ShipForgeSmeltConfirmBtn",
                text = string.Empty
            };
            smeltBtn.AddToClassList("sf-primary-cta");
            ApplyStarButtonIcon(smeltBtn, LocalizationCatalog.T("CONFIRMAR FUNDIÇÃO", "CONFIRM SMELT"), new Color(1f, 250f / 255f, 236f / 255f), 13.5f, 0.7f, iconSize: 14f, gap: 6f, wrapText: true, strongShadow: true);
            smeltBtn.AddToClassList("sf-sub-primary-cta");
            smeltBtn.style.backgroundImage = new StyleBackground(LoadTex(CraftBtnResourcePath));

            var cancelBtn = new Button(CloseSubModal)
            {
                name = "ShipForgeSmeltCancelBtn",
                text = LocalizationCatalog.T("CANCELAR", "CANCEL")
            };
            cancelBtn.AddToClassList("sf-secondary-cta");

            btnRow.Add(WrapCtaWithLiveFx(smeltBtn, CtaFxMode.MoltenForge, isSubModal: true));
            btnRow.Add(cancelBtn);

            var middle = new VisualElement();
            middle.AddToClassList("sf-sub-middle");
            middle.Add(heroRow);
            middle.Add(body);
            middle.Add(returns);

            _subModalContent.Add(kicker);
            _subModalContent.Add(title);
            _subModalContent.Add(middle);
            _subModalContent.Add(btnRow);

            ShowSubModal();
        }

        private void ShowSubModal()
        {
            if (_subModalBackdrop == null) return;
            if (_subModalBg != null)
            {
                bool isDecodeRes = _activeSubModal == SubModalKind.BlueprintDecodeResult;
                _subModalBg.EnableInClassList("sf-submodal-bg--success", isDecodeRes && _lastDecodeResultSuccess);
                _subModalBg.EnableInClassList("sf-submodal-bg--error", isDecodeRes && !_lastDecodeResultSuccess);
            }
            if (_subModalBurstCanvas != null && (_activeSubModal == SubModalKind.BlueprintDecodeResult
                || (!_hammerStrikeActive && _burstParticles.Count == 0 && _shockwaveAge < 0f)))
            {
                _subModalBurstCanvas.style.display = DisplayStyle.None;
            }
            _subModalBackdrop.style.display = DisplayStyle.Flex;
            _subModalBackdrop.BringToFront();
            _subModalVfxCanvas?.MarkDirtyRepaint();
        }

        public void CloseSubModal()
        {
            _activeSubModal = SubModalKind.None;
            _subCtaBackCanvas = null;
            _subCtaBtn = null;
            _subCtaMode = CtaFxMode.None;
            _subCtaHovered = false;
            _subCtaHoverSmooth = 0f;
            _subAnuBurstBoost = 0f;
            _subAnuGlyphs.Clear();
            if (!Application.isPlaying) ResetHammerAndBurstState();
            if (_subModalBurstCanvas != null && !_hammerStrikeActive && _burstParticles.Count == 0 && _shockwaveAge < 0f)
                _subModalBurstCanvas.style.display = DisplayStyle.None;
            if (_subModalBg != null)
            {
                _subModalBg.RemoveFromClassList("sf-submodal-bg--success");
                _subModalBg.RemoveFromClassList("sf-submodal-bg--error");
            }
            if (_subModalBackdrop != null)
                _subModalBackdrop.style.display = DisplayStyle.None;
        }

        // =========================================================================
        // HELPERS
        // =========================================================================
        private static void ConfigureSplitStageLayout(VisualElement stage)
        {
            stage.style.overflow = Overflow.Hidden;
            stage.style.justifyContent = Justify.Center;
            stage.style.paddingTop = 16f;
            stage.style.paddingBottom = 12f;
            stage.style.paddingLeft = 14f;
            stage.style.paddingRight = 14f;
        }

        private static void StyleSplitStageIcon(Image icon)
        {
            icon.style.width = 256f;
            icon.style.height = 256f;
            icon.style.maxWidth = Length.Percent(100f);
            icon.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
            icon.style.flexShrink = 1f;
        }

        private static void StyleSplitStageBadge(Label badge)
        {
            badge.style.position = Position.Relative;
            badge.style.bottom = StyleKeyword.Auto;
            badge.style.marginTop = 10f;
            badge.style.flexShrink = 0f;
        }

        private static void StyleInlineInset(VisualElement inset, float size, float pad)
        {
            inset.style.width = size;
            inset.style.height = size;
            inset.style.paddingLeft = pad;
            inset.style.paddingRight = pad;
            inset.style.paddingTop = pad;
            inset.style.paddingBottom = pad;
            inset.style.marginRight = 10f;
            inset.style.alignItems = Align.Center;
            inset.style.justifyContent = Justify.Center;
            inset.style.flexShrink = 0f;
        }

        private static VisualElement StyleSubCostTileThird(VisualElement tile, bool isLast)
        {
            tile.style.width = StyleKeyword.Auto;
            tile.style.minWidth = 132f;
            tile.style.flexGrow = 1f;
            tile.style.flexShrink = 1f;
            tile.style.flexBasis = 0f;
            tile.style.marginRight = isLast ? 0f : 10f;
            tile.style.marginBottom = 4f;
            tile.style.paddingLeft = 10f;
            tile.style.paddingRight = 10f;
            return tile;
        }

        private static void Notify3DForgeBurst(bool blueprintDecoded)
        {
            var vfx = FindFirstObjectByType<HangarForgeLavaVfxController>();
            if (vfx != null && vfx.IsBuilt)
                vfx.TriggerForgeCraftBurst(blueprintDecoded);
        }

        private VisualElement BuildDropTierCard(string titleText, string descText, bool isBoss, bool isLast = false)
        {
            var card = new VisualElement();
            card.AddToClassList("sf-guide-tier-card");
            if (isBoss) card.AddToClassList("sf-guide-tier-card--boss");
            if (isLast) card.AddToClassList("sf-guide-tier-card--last");
            var t = new Label(titleText);
            t.AddToClassList("sf-guide-tier-title");
            if (isBoss) t.AddToClassList("sf-guide-tier-card--boss-title");
            var d = new Label(descText);
            d.AddToClassList("sf-guide-tier-desc");
            card.Add(t);
            card.Add(d);
            return card;
        }

        private VisualElement MakeSubCostTile(string iconPath, string txt, bool isHolo, bool isMissing = false)
        {
            var tile = new VisualElement { pickingMode = PickingMode.Ignore };
            tile.AddToClassList("sf-sub-cost-tile");
            if (isHolo) tile.AddToClassList("sf-sub-cost-tile--holo");
            if (isMissing) tile.AddToClassList("sf-sub-cost-tile--missing");
            var tex = LoadTex(iconPath);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.AddToClassList("sf-sub-chip-icon");
                tile.Add(img);
            }
            var l = new Label(txt) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("sf-sub-chip-lbl");
            if (isMissing) l.AddToClassList("sf-sub-chip-lbl--missing");
            tile.Add(l);
            return tile;
        }

        private VisualElement MakeSubCostChip(string iconPath, string txt, bool isMissing = false)
        {
            var chip = new VisualElement { pickingMode = PickingMode.Ignore };
            chip.AddToClassList("sf-sub-chip");
            if (isMissing) chip.AddToClassList("sf-sub-chip--missing");
            var tex = LoadTex(iconPath);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.AddToClassList("sf-sub-chip-icon");
                chip.Add(img);
            }
            var l = new Label(txt) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("sf-sub-chip-lbl");
            if (isMissing) l.AddToClassList("sf-sub-chip-lbl--missing");
            chip.Add(l);
            return chip;
        }

        private static ForgeTabFilter MapSlotToTab(MothershipSlotType slot)
        {
            switch (slot)
            {
                case MothershipSlotType.Weapon:     return ForgeTabFilter.Weapons;
                case MothershipSlotType.ForceField: return ForgeTabFilter.ForceField;
                case MothershipSlotType.WarpDrive:  return ForgeTabFilter.WarpDrive;
                case MothershipSlotType.RegenAi:    return ForgeTabFilter.RegenAi;
                default:                            return ForgeTabFilter.All;
            }
        }

        private static bool IsEnglish()
            => !LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);

        private static string ResolveDropSource(ShipForgeRecipe r)
        {
            if (r == null) return string.Empty;
            var lang = GameSettingsManager.CurrentLanguage;
            if (LocalizationCatalog.IsPortuguese(lang)) return r.DropSourcePt ?? r.DropSourceEn ?? string.Empty;
            if (lang == GameLanguage.EN) return r.DropSourceEn ?? r.DropSourcePt ?? string.Empty;

            string pt = r.DropSourcePt ?? string.Empty;
            if (pt.IndexOf("Projeto padrão", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                switch (lang)
                {
                    case GameLanguage.FR: return "Schéma standard de la flotte (débloqué).";
                    case GameLanguage.AL: return "Standard-Flottenbauplan (freigeschaltet).";
                    case GameLanguage.CH: return "舰队标准蓝图（已解锁）。";
                    case GameLanguage.AR: return "مخطط الأسطول القياسي (مفتوح).";
                }
            }
            if (pt.IndexOf("Nv.3+", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                switch (lang)
                {
                    case GameLanguage.FR: return "Butin de monstres Nv.3+, Généraux et chasseurs orbitaux.";
                    case GameLanguage.AL: return "Beute von Monstern St.3+, Generälen und Orbitaljägern.";
                    case GameLanguage.CH: return "由3级及以上怪物、将军与轨道战机掉落。";
                    case GameLanguage.AR: return "يسقط من الوحوش مستوى 3+ والجنرالات والمقاتلات المدارية.";
                }
            }
            if (pt.IndexOf("Nv.10+", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                switch (lang)
                {
                    case GameLanguage.FR: return "Butin de monstres Nv.10+, Généraux, Boss et croiseurs orbitaux.";
                    case GameLanguage.AL: return "Beute von Monstern St.10+, Generälen, Bossen und Orbitalkreuzern.";
                    case GameLanguage.CH: return "由10级及以上怪物、将军、首领与轨道巡洋舰掉落。";
                    case GameLanguage.AR: return "يسقط من الوحوش مستوى 10+ والجنرالات والزعماء والطرادات المدارية.";
                }
            }
            if (pt.IndexOf("Nv.25+", StringComparison.OrdinalIgnoreCase) >= 0 || pt.IndexOf("Chefes Únicos", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                switch (lang)
                {
                    case GameLanguage.FR: return "Butin de Boss Uniques, monstres Nv.25+ et Cuirassés orbitaux.";
                    case GameLanguage.AL: return "Beute von Einzigartigen Bossen, Monstern St.25+ und Orbital-Dreadnoughts.";
                    case GameLanguage.CH: return "由唯一首领、25级及以上怪物与轨道无畏舰掉落。";
                    case GameLanguage.AR: return "يسقط من الزعماء الفريدين والوحوش مستوى 25+ والمدمرات المدارية.";
                }
            }
            return LocalizationCatalog.T(pt, r.DropSourceEn ?? pt, lang);
        }

        private static string GetRarityLabel(EquipmentRarityTier tier, bool en)
        {
            var lang = GameSettingsManager.CurrentLanguage;
            if (!en || LocalizationCatalog.IsPortuguese(lang))
            {
                switch (tier)
                {
                    case EquipmentRarityTier.Legendary: return "LENDÁRIO";
                    case EquipmentRarityTier.Epic:      return "ÉPICO";
                    case EquipmentRarityTier.Rare:      return "RARO";
                    default:                            return "PADRÃO";
                }
            }
            switch (tier)
            {
                case EquipmentRarityTier.Legendary:
                    return lang == GameLanguage.FR ? "LÉGENDAIRE" : lang == GameLanguage.AL ? "LEGENDÄR" : lang == GameLanguage.CH ? "传说" : lang == GameLanguage.AR ? "أسطوري" : "LEGENDARY";
                case EquipmentRarityTier.Epic:
                    return lang == GameLanguage.FR ? "ÉPIQUE" : lang == GameLanguage.AL ? "EPISCH" : lang == GameLanguage.CH ? "史诗" : lang == GameLanguage.AR ? "ملحمي" : "EPIC";
                case EquipmentRarityTier.Rare:
                    return lang == GameLanguage.FR ? "RARE" : lang == GameLanguage.AL ? "SELTEN" : lang == GameLanguage.CH ? "稀有" : lang == GameLanguage.AR ? "نادر" : "RARE";
                default:
                    return lang == GameLanguage.FR ? "STANDARD" : lang == GameLanguage.AL ? "STANDARD" : lang == GameLanguage.CH ? "标准" : lang == GameLanguage.AR ? "قياسي" : "STANDARD";
            }
        }

        private static string GetRarityClass(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Legendary: return "sf-rarity-legendary";
                case EquipmentRarityTier.Epic:      return "sf-rarity-epic";
                case EquipmentRarityTier.Rare:      return "sf-rarity-rare";
                default:                            return "sf-rarity-normal";
            }
        }

        private static string GetCardRarityBorderClass(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Legendary: return "sf-card--rarity-legendary";
                case EquipmentRarityTier.Epic:      return "sf-card--rarity-epic";
                case EquipmentRarityTier.Rare:      return "sf-card--rarity-rare";
                default:                            return "sf-card--rarity-normal";
            }
        }

        private static string GetIconBoxRarityClass(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Legendary: return "sf-card-icon-box--legendary";
                case EquipmentRarityTier.Epic:      return "sf-card-icon-box--epic";
                case EquipmentRarityTier.Rare:      return "sf-card-icon-box--rare";
                default:                            return "";
            }
        }

        private static string GetShortSlotLabel(MothershipSlotType slot, bool en)
        {
            var lang = GameSettingsManager.CurrentLanguage;
            if (!en || LocalizationCatalog.IsPortuguese(lang))
            {
                switch (slot)
                {
                    case MothershipSlotType.Weapon:     return "ARMA";
                    case MothershipSlotType.ForceField: return "ESCUDO";
                    case MothershipSlotType.WarpDrive:  return "DOBRA";
                    case MothershipSlotType.RegenAi:    return "IA REGEN";
                    default:                            return "";
                }
            }
            switch (slot)
            {
                case MothershipSlotType.Weapon:
                    return lang == GameLanguage.FR ? "ARME" : lang == GameLanguage.AL ? "WAFFE" : lang == GameLanguage.CH ? "武器" : lang == GameLanguage.AR ? "سلاح" : "WEAPON";
                case MothershipSlotType.ForceField:
                    return lang == GameLanguage.FR ? "BOUCLIER" : lang == GameLanguage.AL ? "SCHILD" : lang == GameLanguage.CH ? "护盾" : lang == GameLanguage.AR ? "درع" : "SHIELD";
                case MothershipSlotType.WarpDrive:
                    return lang == GameLanguage.FR ? "DISTORS." : lang == GameLanguage.AL ? "WARP" : lang == GameLanguage.CH ? "跃迁" : lang == GameLanguage.AR ? "طيّ" : "WARP";
                case MothershipSlotType.RegenAi:
                    return lang == GameLanguage.FR ? "IA RÉGÉN." : lang == GameLanguage.AL ? "REGEN-KI" : lang == GameLanguage.CH ? "再生AI" : lang == GameLanguage.AR ? "ذكاء تجدد" : "REGEN AI";
                default:
                    return "";
            }
        }

        private static Texture2D LoadTex(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (TexCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var loaded = Resources.Load<Texture2D>(resourcePath);
            if (loaded != null) TexCache[resourcePath] = loaded;
            return loaded;
        }
    }
}
