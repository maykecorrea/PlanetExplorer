using System;
using System.Collections.Generic;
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

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painel AAA completo da **Forja Espacial** do Hangar 360° (UI Toolkit + <c>UI/ShipForgeModal.uss</c> + <c>Painter2D</c>):
    /// - Fabrica todos os 13 módulos exclusivos da Nave-Mãe consumindo Metais, Minerais, Matéria Orgânica e Soberanos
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
    ///   5) Confirmação de Fundição de Módulo Sobressalente (retorno 45% de Metais/Minerais/Orgânica/SOB);
    ///   6) Resultado da Decodificação de Blueprint (Sucesso ou Falha com brasão PNG real, aura volumétrica, diagnóstico e atalho direto).
    /// </summary>
    public sealed class ShipForgeModalView : MonoBehaviour
    {
        public const string StyleSheetResourcePath = "UI/ShipForgeModal";
        public const string BgSanctumResourcePath = "Textures/UI/ShipForge/bg_ship_forge_sanctum";
        public const string OuterFrameResourcePath = "Textures/UI/ShipForge/frame_ship_forge_modal";
        public const string SubModalFrameResourcePath = "Textures/UI/ShipForge/frame_ship_forge_blueprint_modal";
        public const string CardUnlockedFrameResourcePath = "Textures/UI/ShipForge/frame_ship_forge_card_unlocked";
        public const string CardLockedFrameResourcePath = "Textures/UI/ShipForge/frame_ship_forge_card_locked";
        public const string CraftBtnResourcePath = "Textures/UI/ShipForge/btn_ship_forge_craft";
        public const string UnlockBtnResourcePath = "Textures/UI/ShipForge/btn_ship_forge_unlock";
        public const string EmblemResourcePath = "Textures/UI/ShipForge/icon_ship_forge_emblem";
        public const string ResultBurstResourcePath = "Textures/UI/ShipForge/vfx_ship_forge_result_burst";
        public const string DecodeSuccessCrestResourcePath = "Textures/UI/SaveSlots/icon_saveload_success_crest";
        public const string DecodeErrorCrestResourcePath = "Textures/UI/SaveSlots/icon_saveload_error_crest";
        public const string DecodeSuccessAuraResourcePath = "Textures/UI/SaveSlots/vfx_saveload_aura_success";
        public const string DecodeErrorAuraResourcePath = "Textures/UI/SaveSlots/vfx_saveload_aura_error";
        public const string BlueprintRareIconPath = ShipForgeBlueprintSystem.BlueprintIconRarePath;
        public const string BlueprintEpicIconPath = ShipForgeBlueprintSystem.BlueprintIconEpicPath;
        public const string BlueprintLegendaryIconPath = ShipForgeBlueprintSystem.BlueprintIconLegendaryPath;

        public const string MetalsIconPath = "Textures/UI/Items/res_metals";
        public const string MineralsIconPath = "Textures/UI/Items/res_minerals";
        public const string OrganicIconPath = "Textures/UI/Items/res_organic";
        public const string SovereignsIconPath = CosmicTheme.IconSovereignCoin3D;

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
        private Label _organicValLbl;
        private Label _goldValLbl;
        private Label _bpProgressLbl;
        private Button _recycleAllBtn;
        private VisualElement _loadoutSlotsHost;
        private Label _shipPowerValLbl;
        private VisualElement _tabsHost;
        private VisualElement _recipeGridHost;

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
        private Button _primaryCtaBtn;
        private Button _equipNowBtn;
        private Button _smeltSpareBtn;

        private VisualElement _subModalBackdrop;
        private VisualElement _subModalCard;
        private VisualElement _subModalBg;
        private VisualElement _subModalVfxCanvas;
        private VisualElement _subModalContent;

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
                "Forje todos os módulos exclusivos da Nave aqui usando Metais, Minerais, Matéria Orgânica e Soberanos.",
                "Forge all exclusive Ship modules here using Metals, Minerals, Organic Matter & Sovereigns.");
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
            if (IsAnySubModalOpen)
            {
                CloseSubModal();
                return;
            }
            RequestClose();
        }

        public void RequestClose()
        {
            Hide();
            _onClose?.Invoke();
        }

        private void OnDestroy()
        {
            StopAmbientVfxLoop();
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

            // Moldura PNG forjada AAA sobreposta às bordas externas (100% click-through)
            var frameTex = LoadTex(OuterFrameResourcePath);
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
            resBar.Add(BuildResourcePill("sf-res-pill--organic", OrganicIconPath, LocalizationCatalog.T("ORGÂNICA", "ORGANIC"), out _organicValLbl));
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
                    Hide();
                    _onOpenShipEquipment?.Invoke();
                })
                {
                    name = "ShipForgeOpenLoadoutBtn",
                    text = LocalizationCatalog.T("✦ EQUIPAR NAVE", "✦ SHIP LOADOUT")
                };
                equipModalBtn.AddToClassList("sf-header-btn");
                equipModalBtn.AddToClassList("sf-header-btn--gold");
                right.Add(equipModalBtn);
            }

            var closeBtn = new Button(RequestClose) { name = "ShipForgeCloseBtn", text = "✕" };
            closeBtn.AddToClassList("sf-close-btn");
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

            var showcase = new VisualElement();
            showcase.AddToClassList("sf-showcase-box");

            _showcaseVfxCanvas = new VisualElement { name = "ShipForgeShowcaseVfx", pickingMode = PickingMode.Ignore };
            _showcaseVfxCanvas.AddToClassList("sf-showcase-vfx");
            _showcaseVfxCanvas.generateVisualContent += PaintShowcaseAmbientVfx;
            showcase.Add(_showcaseVfxCanvas);

            _showcaseFrameImg = new Image { scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
            _showcaseFrameImg.AddToClassList("sf-showcase-frame");

            var showcaseInner = new VisualElement();
            showcaseInner.AddToClassList("sf-showcase-inner");

            var iconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            iconWrap.AddToClassList("sf-showcase-icon-wrap");
            var burstTex = LoadTex(ResultBurstResourcePath);
            if (burstTex != null)
            {
                _showcaseBurstImg = new Image { image = burstTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                _showcaseBurstImg.AddToClassList("sf-showcase-burst");
                iconWrap.Add(_showcaseBurstImg);
            }
            _showcaseIconImg = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            _showcaseIconImg.AddToClassList("sf-showcase-icon");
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
            showcase.Add(showcaseInner);
            showcase.Add(_showcaseFrameImg);
            right.Add(showcase);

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

            // Cabeçalho + Grade de 4 Materiais Necessários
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

            _primaryCtaBtn = new Button(OnPrimaryCtaClicked) { name = "ShipForgePrimaryCtaBtn" };
            _primaryCtaBtn.AddToClassList("sf-primary-cta");
            ctaRow.Add(_primaryCtaBtn);

            _equipNowBtn = new Button(OnQuickEquipSelectedClicked)
            {
                name = "ShipForgeQuickEquipBtn",
                text = LocalizationCatalog.T("EQUIPAR", "EQUIP")
            };
            _equipNowBtn.AddToClassList("sf-secondary-cta");
            ctaRow.Add(_equipNowBtn);

            _smeltSpareBtn = new Button(() => OpenSmeltConfirmModal(_selectedItemId))
            {
                name = "ShipForgeSmeltSpareBtn",
                text = LocalizationCatalog.T("✦ FUNDIR", "✦ SMELT")
            };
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
                if (evt.target == _subModalBackdrop) CloseSubModal();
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
                _vfxAnimTime += 0.033f;
                _showcaseVfxCanvas?.MarkDirtyRepaint();
                if (IsAnySubModalOpen)
                    _subModalVfxCanvas?.MarkDirtyRepaint();
            }).Every(33);
        }

        private void StopAmbientVfxLoop()
        {
            _vfxAnimSchedule?.Pause();
            _vfxAnimSchedule = null;
        }

        private void PaintShowcaseAmbientVfx(MeshGenerationContext ctx)
        {
            var rect = _showcaseVfxCanvas.contentRect;
            if (rect.width < 10f || rect.height < 10f) return;
            var p = ctx.painter2D;
            float t = _vfxAnimTime;

            Color primary = _showcaseSelectedIsHolo
                ? new Color(0.22f, 0.88f, 1.00f, 0.24f)
                : new Color(1.00f, 0.58f, 0.16f, 0.24f);
            Color secondary = _showcaseSelectedIsHolo
                ? new Color(0.55f, 0.96f, 1.00f, 0.18f)
                : new Color(1.00f, 0.84f, 0.42f, 0.20f);

            // Anéis astrolábio sutis centrados no pedestal do ícone
            Vector2 center = new Vector2(Mathf.Max(92f, rect.width * 0.145f + 44f), rect.height * 0.5f);
            float baseRad = 48f;
            float deg = (t * (_showcaseSelectedIsHolo ? 34f : 18f)) % 360f;

            p.lineWidth = 1.6f;
            p.strokeColor = primary;
            p.BeginPath();
            p.Arc(center, baseRad, Angle.Degrees(deg), Angle.Degrees(deg + 115f));
            p.Stroke();
            p.BeginPath();
            p.Arc(center, baseRad, Angle.Degrees(deg + 180f), Angle.Degrees(deg + 295f));
            p.Stroke();

            p.lineWidth = 1.1f;
            p.strokeColor = secondary;
            float invDeg = (360f - (t * 26f) % 360f);
            p.BeginPath();
            p.Arc(center, baseRad * 0.82f, Angle.Degrees(invDeg), Angle.Degrees(invDeg + 85f));
            p.Stroke();

            // 10 partículas sutis subindo (brasas douradas para módulo / fótons ciano para blueprint)
            for (int i = 0; i < 10; i++)
            {
                float phase = (t * (0.24f + (i % 4) * 0.06f) + i * 0.137f) % 1f;
                float px = 22f + ((i * 73.7f) % Mathf.Max(40f, rect.width - 44f)) + Mathf.Sin(t * 1.9f + i * 1.7f) * 8f;
                float py = rect.height * (1.0f - phase);
                float alpha = Mathf.Sin(phase * Mathf.PI) * 0.46f;
                float r = 1.4f + (i % 3) * 0.7f;
                p.fillColor = _showcaseSelectedIsHolo
                    ? new Color(0.45f, 0.96f, 1.00f, alpha)
                    : new Color(1.00f, 0.72f + (i % 2) * 0.20f, 0.24f, alpha);
                p.BeginPath();
                p.Arc(new Vector2(px, py), r, Angle.Degrees(0f), Angle.Degrees(360f));
                p.Fill();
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
            bool isBlueprint = _activeSubModal == SubModalKind.BlueprintUnlock || _activeSubModal == SubModalKind.DropGuide;
            bool isResult = _activeSubModal == SubModalKind.ForgeResult;

            Vector2 c = new Vector2(rect.width * 0.5f, rect.height * 0.43f);
            if (isResult || isDecodeSuccess)
            {
                // Anéis astrolábio contra-rotativos de celebração (Dourado Solar na Forja / Ciano-Esmeralda na Decodificação)
                float rot = t * (isDecodeSuccess ? 30f : 24f);
                p.lineWidth = 1.8f;
                p.strokeColor = isDecodeSuccess
                    ? new Color(0.24f, 0.96f, 0.88f, 0.28f)
                    : new Color(1.00f, 0.80f, 0.30f, 0.34f);
                p.BeginPath();
                p.Arc(c, isDecodeSuccess ? 64f : 74f, Angle.Degrees(rot), Angle.Degrees(rot + 132f));
                p.Stroke();
                p.BeginPath();
                p.Arc(c, isDecodeSuccess ? 64f : 74f, Angle.Degrees(rot + 180f), Angle.Degrees(rot + 312f));
                p.Stroke();

                p.lineWidth = 1.2f;
                p.strokeColor = isDecodeSuccess
                    ? new Color(1.00f, 0.84f, 0.36f, 0.24f)
                    : new Color(0.35f, 0.94f, 1.00f, 0.28f);
                float r2 = 360f - (t * 38f) % 360f;
                p.BeginPath();
                p.Arc(c, isDecodeSuccess ? 80f : 92f, Angle.Degrees(r2), Angle.Degrees(r2 + 95f));
                p.Stroke();
                p.BeginPath();
                p.Arc(c, isDecodeSuccess ? 80f : 92f, Angle.Degrees(r2 + 180f), Angle.Degrees(r2 + 275f));
                p.Stroke();
            }
            else if (isDecodeFail)
            {
                // Anel de contenção carmesim pulsante indicando falha na decodificação
                float pulse = 0.20f + 0.12f * Mathf.Sin(t * 4.2f);
                float rot = t * 18f;
                p.lineWidth = 1.8f;
                p.strokeColor = new Color(1.00f, 0.30f, 0.34f, pulse);
                p.BeginPath();
                p.Arc(c, 64f, Angle.Degrees(rot), Angle.Degrees(rot + 72f));
                p.Stroke();
                p.BeginPath();
                p.Arc(c, 64f, Angle.Degrees(rot + 120f), Angle.Degrees(rot + 192f));
                p.Stroke();
                p.BeginPath();
                p.Arc(c, 64f, Angle.Degrees(rot + 240f), Angle.Degrees(rot + 312f));
                p.Stroke();
            }
            else if (isBlueprint)
            {
                // Feixe scanner holográfico ciano horizontal sutil
                float scanY = 92f + ((t * 58f) % Mathf.Max(80f, rect.height - 170f));
                p.lineWidth = 1.4f;
                p.strokeColor = new Color(0.26f, 0.90f, 1.00f, 0.22f);
                p.BeginPath();
                p.MoveTo(new Vector2(42f, scanY));
                p.LineTo(new Vector2(rect.width - 42f, scanY));
                p.Stroke();
            }

            // Partículas sutis no fundo do sub-modal
            int count = (isResult || isDecodeSuccess) ? 20 : (isDecodeFail ? 14 : 10);
            for (int i = 0; i < count; i++)
            {
                float phase = (t * (0.22f + (i % 5) * 0.05f) + i * 0.119f) % 1f;
                float px = 48f + ((i * 97.3f) % Mathf.Max(60f, rect.width - 96f)) + Mathf.Sin(t * 2.1f + i) * 10f;
                float py = rect.height - 32f - phase * (rect.height - 96f);
                float a = Mathf.Sin(phase * Mathf.PI) * ((isResult || isDecodeSuccess) ? 0.58f : (isDecodeFail ? 0.44f : 0.34f));
                if (isDecodeFail)
                {
                    p.fillColor = (i % 3 == 0)
                        ? new Color(1.00f, 0.56f, 0.28f, a)
                        : new Color(1.00f, 0.26f, 0.34f, a);
                }
                else if (isDecodeSuccess)
                {
                    p.fillColor = (i % 3 == 0)
                        ? new Color(1.00f, 0.86f, 0.38f, a)
                        : new Color(0.28f, 0.98f, 0.88f, a);
                }
                else
                {
                    p.fillColor = isBlueprint
                        ? new Color(0.38f, 0.94f, 1.00f, a)
                        : new Color(1.00f, 0.78f, 0.28f, a);
                }
                p.BeginPath();
                p.Arc(new Vector2(px, py), (isResult || isDecodeSuccess) ? 2.2f : 1.6f, Angle.Degrees(0f), Angle.Degrees(360f));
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
            if (_organicValLbl != null) _organicValLbl.text = $"{mat.HaveOrganic:N0}";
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
                        $"PROJETOS: {unlocked}/{total}  ·  ✦ {pending} NOVO(S) NA BOLSA!",
                        $"BLUEPRINTS: {unlocked}/{total}  ·  ✦ {pending} NEW IN BAG!");
                }
                else
                {
                    _bpProgressLbl.text = LocalizationCatalog.T(
                        $"PROJETOS: {unlocked}/{total}  ·  ✦ {craftable} PRONTO(S)",
                        $"BLUEPRINTS: {unlocked}/{total}  ·  ✦ {craftable} READY");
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
                        _selectedItemId = capturedEq;
                    RefreshAll();
                });

                _loadoutSlotsHost.Add(chip);
            }
        }

        private void RefreshTabs()
        {
            if (_tabsHost == null) return;
            _tabsHost.Clear();

            AddTab(ForgeTabFilter.All, LocalizationCatalog.T("✦ TODOS (13)", "✦ ALL (13)"), false);
            AddTab(ForgeTabFilter.Weapons, LocalizationCatalog.T("✦ ARMAS (4)", "✦ WEAPONS (4)"), false);
            AddTab(ForgeTabFilter.ForceField, LocalizationCatalog.T("◆ ESCUDOS (3)", "◆ SHIELDS (3)"), false);
            AddTab(ForgeTabFilter.WarpDrive, LocalizationCatalog.T("▸ DOBRA (3)", "▸ WARP (3)"), false);
            AddTab(ForgeTabFilter.RegenAi, LocalizationCatalog.T("+ IA REGEN (3)", "+ REGEN AI (3)"), false);

            int pending = ShipForgeBlueprintSystem.CountUndecodedBlueprintsInInventory(_session?.Hangar, _session?.Inventory);
            string bpTabLbl = pending > 0
                ? LocalizationCatalog.T($"BLUEPRINTS (9) · +{pending}", $"BLUEPRINTS (9) · +{pending}")
                : LocalizationCatalog.T("BLUEPRINTS (9)", "BLUEPRINTS (9)");
            AddTab(ForgeTabFilter.Blueprints, bpTabLbl, true);
        }

        private void AddTab(ForgeTabFilter tab, string text, bool isBlueprintTab)
        {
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
            if (_activeTab == tab) btn.AddToClassList("sf-tab-btn--active");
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
                    _selectedItemId = capturedId;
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
                        ? (isEn ? r.DropSourceEn : r.DropSourcePt)
                        : $"{r.MetalsCost} Met · {r.MineralsCost} Min · {r.OrganicCost} Org · {r.SovereignsCost:N0} SOB")
                {
                    pickingMode = PickingMode.Ignore
                };
                costLine.AddToClassList("sf-card-cost-line");

                Label statusLbl;
                if (canDecode)
                {
                    statusLbl = new Label(LocalizationCatalog.T($"✦ DECODIFICAR ({bpCount})", $"✦ DECODE ({bpCount})"));
                    statusLbl.AddToClassList("sf-status-decode");
                }
                else if (!unlocked)
                {
                    statusLbl = new Label(LocalizationCatalog.T("◇ BLUEPRINT", "◇ BLUEPRINT"));
                    statusLbl.AddToClassList("sf-status-locked");
                }
                else if (hasMats)
                {
                    statusLbl = new Label(LocalizationCatalog.T("✦ FORJAR", "✦ READY"));
                    statusLbl.AddToClassList("sf-status-ok");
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

            if (_showcaseFrameImg != null)
                _showcaseFrameImg.image = LoadTex(unlocked ? CardUnlockedFrameResourcePath : CardLockedFrameResourcePath);
            if (_showcaseBurstImg != null)
                _showcaseBurstImg.style.opacity = unlocked ? 0.50f : 0.25f;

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
                        $"Recicle a cópia extra por +{recipe.RecycleMetals} Met, +{recipe.RecycleMinerals} Min, +{recipe.RecycleOrganic} Org e +{recipe.RecycleSovereigns:N0} SOB.",
                        $"Salvage spare copy for +{recipe.RecycleMetals} Met, +{recipe.RecycleMinerals} Min, +{recipe.RecycleOrganic} Org & +{recipe.RecycleSovereigns:N0} SOB.");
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
                    _bpStatusTitleLbl.text = LocalizationCatalog.T($"✦ {bpDef?.Name ?? "BLUEPRINT"} NA BOLSA (×{bpCount})!", $"✦ {bpDef?.Name ?? "BLUEPRINT"} IN BAG (×{bpCount})!");
                    _bpStatusSubLbl.text = LocalizationCatalog.T("Decodifique agora para liberar esta receita permanentemente.", "Decode now to permanently unlock this schematic.");
                    _bpStatusActionBtn.text = LocalizationCatalog.T("✦ DECODIFICAR", "✦ DECODE");
                    _bpStatusActionBtn.style.display = DisplayStyle.Flex;
                }
                else
                {
                    var bpDef = ItemCatalog.Get(recipe.BlueprintItemId);
                    _bpStatusTitleLbl.text = LocalizationCatalog.T($"◇ REQUER: {bpDef?.Name ?? recipe.BlueprintItemId}", $"◇ REQUIRES: {bpDef?.Name ?? recipe.BlueprintItemId}");
                    _bpStatusSubLbl.text = isEn ? recipe.DropSourceEn : recipe.DropSourcePt;
                    _bpStatusActionBtn.text = LocalizationCatalog.T("ONDE DROPA", "DROP TABLE");
                    _bpStatusActionBtn.style.display = DisplayStyle.Flex;
                }
            }

            // Resumo de faltas + Grade de 4 Materiais com barra de progresso
            if (_matShortfallLbl != null)
            {
                _matShortfallLbl.RemoveFromClassList("sf-mat-shortfall-hdr");
                _matShortfallLbl.RemoveFromClassList("sf-mat-ready-hdr");
                if (shortfall.HasAll)
                {
                    _matShortfallLbl.text = LocalizationCatalog.T("✓ 100% DOS MATERIAIS PRONTOS", "✓ 100% MATERIALS READY");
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
                AddMaterialTile(OrganicIconPath, LocalizationCatalog.T("Matéria Orgânica", "Organic Matter"), have.HaveOrganic, recipe.OrganicCost);
                AddMaterialTile(SovereignsIconPath, LocalizationCatalog.T("Soberanos (SOB)", "Sovereigns (SOB)"), have.HaveSovereigns, recipe.SovereignsCost);
            }

            // Botão CTA Principal (Molten Gold para Forjar / Holographic Cyan para Desbloquear Blueprint)
            if (_primaryCtaBtn != null)
            {
                if (canDecode)
                {
                    _primaryCtaBtn.text = LocalizationCatalog.T("✦ DECODIFICAR BLUEPRINT", "✦ DECODE BLUEPRINT");
                    _primaryCtaBtn.style.backgroundImage = new StyleBackground(LoadTex(UnlockBtnResourcePath));
                    _primaryCtaBtn.RemoveFromClassList("sf-primary-cta--disabled");
                }
                else if (!unlocked)
                {
                    _primaryCtaBtn.text = LocalizationCatalog.T("◇ PROJETO BLOQUEADO (VER DROPS)", "◇ LOCKED (VIEW DROP TABLE)");
                    _primaryCtaBtn.style.backgroundImage = new StyleBackground(LoadTex(UnlockBtnResourcePath));
                    _primaryCtaBtn.AddToClassList("sf-primary-cta--disabled");
                }
                else if (hasMats)
                {
                    _primaryCtaBtn.text = LocalizationCatalog.T("✦ FORJAR MÓDULO ESPACIAL", "✦ FORGE SHIP MODULE");
                    _primaryCtaBtn.style.backgroundImage = new StyleBackground(LoadTex(CraftBtnResourcePath));
                    _primaryCtaBtn.RemoveFromClassList("sf-primary-cta--disabled");
                }
                else
                {
                    _primaryCtaBtn.text = LocalizationCatalog.T("MATERIAIS INSUFICIENTES", "INSUFFICIENT MATERIALS");
                    _primaryCtaBtn.style.backgroundImage = new StyleBackground(LoadTex(CraftBtnResourcePath));
                    _primaryCtaBtn.AddToClassList("sf-primary-cta--disabled");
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
                _smeltSpareBtn.text = LocalizationCatalog.T("✦ FUNDIR", "✦ SMELT");
            }

            if (_feedbackLbl != null)
            {
                _feedbackLbl.text = _feedbackMsg;
                _feedbackLbl.EnableInClassList("sf-feedback--error", _feedbackIsError);
            }
        }

        private void AddMaterialTile(string iconPath, string name, int have, int need)
        {
            bool missing = have < need;
            var tile = new VisualElement { pickingMode = PickingMode.Ignore };
            tile.AddToClassList("sf-mat-tile");
            if (missing) tile.AddToClassList("sf-mat-tile--missing");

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

        // ---- SUB-MODAL 1: CONFIRMAÇÃO DE FORJA ----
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

            var heroRow = new VisualElement();
            heroRow.AddToClassList("sf-sub-hero-row");
            string iconPath = !string.IsNullOrEmpty(def.ThumbnailResourcePath) ? def.ThumbnailResourcePath : MothershipLoadoutSystem.GetSlotDefaultIconPath(recipe.Slot);
            var icon = new Image { image = LoadTex(iconPath), scaleMode = ScaleMode.ScaleToFit };
            icon.AddToClassList("sf-sub-icon");
            heroRow.Add(icon);

            var delta = ShipForgeBlueprintSystem.ComputeUpgradeDelta(_session?.GetOrCreateMothershipLoadout(), def.Id);
            string deltaLine = delta.Valid && !delta.IsSameAsEquipped && delta.CombatPowerDelta != 0
                ? LocalizationCatalog.T(
                    $"\nImpacto na Nave: {delta.CurrentCombatPower:N0} → {delta.ProjectedCombatPower:N0} PC ({(delta.CombatPowerDelta > 0 ? "+" : "")}{delta.CombatPowerDelta} PC)",
                    $"\nShip Impact: {delta.CurrentCombatPower:N0} → {delta.ProjectedCombatPower:N0} CP ({(delta.CombatPowerDelta > 0 ? "+" : "")}{delta.CombatPowerDelta} CP)")
                : "";

            var stats = new Label(MothershipLoadoutSystem.FormatPartBonusSummary(def, isEn) + deltaLine);
            stats.AddToClassList("sf-sub-body");

            var costs = new VisualElement();
            costs.AddToClassList("sf-sub-cost-strip");
            costs.Add(MakeSubCostChip(MetalsIconPath, LocalizationCatalog.T($"-{recipe.MetalsCost} Metais", $"-{recipe.MetalsCost} Metals")));
            costs.Add(MakeSubCostChip(MineralsIconPath, LocalizationCatalog.T($"-{recipe.MineralsCost} Minerais", $"-{recipe.MineralsCost} Minerals")));
            costs.Add(MakeSubCostChip(OrganicIconPath, LocalizationCatalog.T($"-{recipe.OrganicCost} Orgânica", $"-{recipe.OrganicCost} Organic")));
            costs.Add(MakeSubCostChip(SovereignsIconPath, $"-{recipe.SovereignsCost:N0} SOB"));

            var autoEqToggle = new Toggle(LocalizationCatalog.T("Equipar imediatamente na Nave-Mãe após forjar", "Immediately install on Mothership after forging"))
            {
                name = "ShipForgeAutoEquipToggle",
                value = _autoEquipOnForge
            };
            autoEqToggle.AddToClassList("sf-autoequip-toggle");
            autoEqToggle.RegisterValueChangedCallback(evt => _autoEquipOnForge = evt.newValue);

            var btnRow = new VisualElement();
            btnRow.AddToClassList("sf-sub-btn-row");

            var confirmBtn = new Button(() => ExecuteConfirmedForge(recipe.ItemId))
            {
                name = "ShipForgeConfirmExecuteBtn",
                text = LocalizationCatalog.T("✦ CONFIRMAR FORJA", "✦ CONFIRM FORGE")
            };
            confirmBtn.AddToClassList("sf-primary-cta");
            confirmBtn.AddToClassList("sf-sub-primary-cta");
            confirmBtn.style.backgroundImage = new StyleBackground(LoadTex(CraftBtnResourcePath));

            var cancelBtn = new Button(CloseSubModal)
            {
                name = "ShipForgeConfirmCancelBtn",
                text = LocalizationCatalog.T("CANCELAR", "CANCEL")
            };
            cancelBtn.AddToClassList("sf-secondary-cta");

            btnRow.Add(confirmBtn);
            btnRow.Add(cancelBtn);

            var middle = new VisualElement();
            middle.AddToClassList("sf-sub-middle");
            middle.Add(heroRow);
            middle.Add(stats);
            middle.Add(costs);
            middle.Add(autoEqToggle);

            _subModalContent.Add(kicker);
            _subModalContent.Add(title);
            _subModalContent.Add(middle);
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
                $"✦ FUNDIÇÃO {rarityTitle} CONCLUÍDA ✦",
                $"✦ {rarityTitle} FORGING COMPLETE ✦"));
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
                heroRow.Add(burst);
            }
            string iconPath = !string.IsNullOrEmpty(def.ThumbnailResourcePath) ? def.ThumbnailResourcePath : MothershipLoadoutSystem.GetSlotDefaultIconPath(recipe.Slot);
            var icon = new Image { image = LoadTex(iconPath), scaleMode = ScaleMode.ScaleToFit };
            icon.AddToClassList("sf-sub-icon");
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
                btnRow.Add(eqBtn);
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
            }
            btnRow.Add(okBtn);

            var middle = new VisualElement();
            middle.AddToClassList("sf-sub-middle");
            middle.Add(heroRow);
            middle.Add(desc);

            _subModalContent.Add(kicker);
            _subModalContent.Add(title);
            _subModalContent.Add(middle);
            _subModalContent.Add(btnRow);

            ShowSubModal();
        }

        // ---- SUB-MODAL 3: DECODIFICAÇÃO DE BLUEPRINT ----
        public void OpenBlueprintUnlockModal(string itemId)
        {
            var recipe = ShipForgeBlueprintSystem.GetRecipeByItemId(itemId);
            var def = ItemCatalog.Get(itemId);
            if (recipe == null || def == null || !recipe.RequiresBlueprint || _subModalContent == null) return;
            var bpDef = ItemCatalog.Get(recipe.BlueprintItemId);

            _activeSubModal = SubModalKind.BlueprintUnlock;
            _subModalCard.RemoveFromClassList("sf-submodal-card--wide");
            _subModalContent.Clear();

            var kicker = new Label(LocalizationCatalog.T("DECODIFICAÇÃO DE PROJETO HOLOGRÁFICO", "HOLOGRAPHIC BLUEPRINT DECRYPTION"));
            kicker.AddToClassList("sf-sub-kicker");
            var title = new Label((bpDef != null ? bpDef.Name : recipe.BlueprintItemId).Replace(" [Nave]", ""));
            title.AddToClassList("sf-sub-title");

            var heroRow = new VisualElement();
            heroRow.AddToClassList("sf-sub-hero-row");
            var bpIcon = new Image { image = LoadTex(ShipForgeBlueprintSystem.ResolveBlueprintIconPath(recipe.Rarity)), scaleMode = ScaleMode.ScaleToFit };
            bpIcon.AddToClassList("sf-sub-icon");
            var arrow = new Label("→");
            arrow.AddToClassList("sf-sub-arrow");
            string modIconPath = !string.IsNullOrEmpty(def.ThumbnailResourcePath) ? def.ThumbnailResourcePath : MothershipLoadoutSystem.GetSlotDefaultIconPath(recipe.Slot);
            var modIcon = new Image { image = LoadTex(modIconPath), scaleMode = ScaleMode.ScaleToFit };
            modIcon.AddToClassList("sf-sub-icon");
            heroRow.Add(bpIcon);
            heroRow.Add(arrow);
            heroRow.Add(modIcon);

            string cleanBpName = (bpDef?.Name ?? "Blueprint").Replace(" [Nave]", "");
            string cleanModName = def.Name.Replace(" [Nave]", "");
            var desc = new Label(LocalizationCatalog.T(
                $"Consumir 1× {cleanBpName} para liberar permanentemente a forja de {cleanModName}.\nBônus do módulo: {MothershipLoadoutSystem.FormatPartBonusSummary(def, false)}",
                $"Consume 1× {cleanBpName} to permanently unlock forging {cleanModName}.\nModule stats: {MothershipLoadoutSystem.FormatPartBonusSummary(def, true)}"));
            desc.AddToClassList("sf-sub-body");

            var costPreview = new VisualElement();
            costPreview.AddToClassList("sf-sub-cost-strip");
            costPreview.Add(MakeSubCostChip(MetalsIconPath, LocalizationCatalog.T($"Forja: {recipe.MetalsCost} Metais", $"Forge: {recipe.MetalsCost} Metals")));
            costPreview.Add(MakeSubCostChip(MineralsIconPath, LocalizationCatalog.T($"{recipe.MineralsCost} Minerais", $"{recipe.MineralsCost} Minerals")));
            costPreview.Add(MakeSubCostChip(OrganicIconPath, LocalizationCatalog.T($"{recipe.OrganicCost} Orgânica", $"{recipe.OrganicCost} Organic")));
            costPreview.Add(MakeSubCostChip(SovereignsIconPath, $"{recipe.SovereignsCost:N0} SOB"));

            var btnRow = new VisualElement();
            btnRow.AddToClassList("sf-sub-btn-row");

            var decodeBtn = new Button(() => ExecuteBlueprintDecode(recipe.ItemId))
            {
                name = "ShipForgeDecodeConfirmBtn",
                text = LocalizationCatalog.T("✦ DECODIFICAR & DESBLOQUEAR", "✦ DECODE & UNLOCK")
            };
            decodeBtn.AddToClassList("sf-primary-cta");
            decodeBtn.AddToClassList("sf-sub-primary-cta");
            decodeBtn.style.backgroundImage = new StyleBackground(LoadTex(UnlockBtnResourcePath));

            var cancelBtn = new Button(CloseSubModal)
            {
                name = "ShipForgeDecodeCancelBtn",
                text = LocalizationCatalog.T("CANCELAR", "CANCEL")
            };
            cancelBtn.AddToClassList("sf-secondary-cta");

            btnRow.Add(decodeBtn);
            btnRow.Add(cancelBtn);

            var middle = new VisualElement();
            middle.AddToClassList("sf-sub-middle");
            middle.Add(heroRow);
            middle.Add(desc);
            middle.Add(costPreview);

            _subModalContent.Add(kicker);
            _subModalContent.Add(title);
            _subModalContent.Add(middle);
            _subModalContent.Add(btnRow);

            ShowSubModal();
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
                SfxBus.RaiseToast(res.Message);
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

        // ---- SUB-MODAL 6: RESULTADO DA DECODIFICAÇÃO DE BLUEPRINT (SUCESSO OU FALHA) ----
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
            _subModalCard.RemoveFromClassList("sf-submodal-card--wide");
            _subModalContent.Clear();

            bool isEn = IsEnglish();
            string cleanModName = (def != null ? def.Name : (recipe != null ? recipe.ItemId : (itemId ?? "Blueprint"))).Replace(" [Nave]", "");
            string cleanBpName = (bpDef != null ? bpDef.Name : cleanModName).Replace(" [Nave]", "");

            var kicker = new Label(success
                ? LocalizationCatalog.T("✦ DECODIFICAÇÃO CONCLUÍDA COM SUCESSO ✦", "✦ DECRYPTION COMPLETED SUCCESSFULLY ✦")
                : LocalizationCatalog.T("FALHA NA DECODIFICAÇÃO DO BLUEPRINT", "BLUEPRINT DECRYPTION FAILED"));
            kicker.AddToClassList("sf-sub-kicker");
            kicker.AddToClassList(success ? "sf-sub-kicker--success" : "sf-sub-kicker--error");

            var title = new Label(success ? cleanModName : cleanBpName);
            title.AddToClassList("sf-sub-title");

            var statusPill = new Label(success
                ? LocalizationCatalog.T(
                    $"✓ PROJETO {(recipe != null ? GetRarityLabel(recipe.Rarity, false) : "ESPACIAL")} DESBLOQUEADO PERMANENTEMENTE",
                    $"✓ {(recipe != null ? GetRarityLabel(recipe.Rarity, true) : "SHIP")} SCHEMATIC PERMANENTLY UNLOCKED")
                : LocalizationCatalog.T("DECODIFICAÇÃO INTERROMPIDA · VERIFIQUE O DIAGNÓSTICO", "DECRYPTION ABORTED · CHECK DIAGNOSTIC"));
            statusPill.AddToClassList("sf-decode-pill");
            statusPill.AddToClassList(success ? "sf-decode-pill--success" : "sf-decode-pill--error");

            var heroRow = new VisualElement();
            heroRow.AddToClassList("sf-sub-hero-row");

            var auraTex = LoadTex(success ? DecodeSuccessAuraResourcePath : DecodeErrorAuraResourcePath);
            if (auraTex != null)
            {
                var aura = new Image { image = auraTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                aura.AddToClassList("sf-sub-aura-bg");
                heroRow.Add(aura);
            }
            if (success)
            {
                var burstTex = LoadTex(ResultBurstResourcePath);
                if (burstTex != null)
                {
                    var burst = new Image { image = burstTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    burst.AddToClassList("sf-sub-burst-bg");
                    heroRow.Add(burst);
                }
            }

            var crestTex = LoadTex(success ? DecodeSuccessCrestResourcePath : DecodeErrorCrestResourcePath);
            if (crestTex != null)
            {
                var crestImg = new Image
                {
                    name = success ? "ShipForgeDecodeSuccessCrest" : "ShipForgeDecodeErrorCrest",
                    image = crestTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                crestImg.AddToClassList("sf-sub-crest-icon");
                heroRow.Add(crestImg);
            }

            if (def != null && recipe != null)
            {
                if (success)
                {
                    var arrow = new Label("→");
                    arrow.AddToClassList("sf-sub-arrow");
                    heroRow.Add(arrow);
                }

                string rightIconPath = success
                    ? (!string.IsNullOrEmpty(def.ThumbnailResourcePath) ? def.ThumbnailResourcePath : MothershipLoadoutSystem.GetSlotDefaultIconPath(recipe.Slot))
                    : ShipForgeBlueprintSystem.ResolveBlueprintIconPath(recipe.Rarity);
                var rightIcon = new Image { image = LoadTex(rightIconPath), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                rightIcon.AddToClassList("sf-sub-icon");
                rightIcon.AddToClassList(success ? "sf-sub-icon--success" : "sf-sub-icon--error");
                if (!success) rightIcon.style.marginLeft = 16;
                heroRow.Add(rightIcon);
            }

            var middle = new VisualElement();
            middle.AddToClassList("sf-sub-middle");
            middle.Add(statusPill);
            middle.Add(heroRow);

            var btnRow = new VisualElement();
            btnRow.AddToClassList("sf-sub-btn-row");

            if (success)
            {
                string bonusLine = def != null
                    ? LocalizationCatalog.T(
                        $"Projeto gravado na memória da Forja Espacial! Agora você pode forjar {cleanModName} quantas vezes quiser.\nBônus do módulo: {MothershipLoadoutSystem.FormatPartBonusSummary(def, false)}",
                        $"Schematic stored in Ship Forge memory! You can now forge {cleanModName} as many times as needed.\nModule stats: {MothershipLoadoutSystem.FormatPartBonusSummary(def, true)}")
                    : (string.IsNullOrWhiteSpace(resultMessage)
                        ? LocalizationCatalog.T("Blueprint decodificado com sucesso!", "Blueprint decoded successfully!")
                        : resultMessage);

                var desc = new Label(bonusLine);
                desc.AddToClassList("sf-sub-body");
                middle.Add(desc);

                bool canForgeNow = recipe != null
                    && _session != null
                    && ShipForgeBlueprintSystem.HasMaterials(recipe, _session.ResourceMine, _session.Inventory);

                if (recipe != null)
                {
                    var have = ShipForgeBlueprintSystem.ReadMaterials(_session?.ResourceMine, _session?.Inventory);
                    var costPreview = new VisualElement();
                    costPreview.AddToClassList("sf-sub-cost-strip");
                    costPreview.Add(MakeSubCostChip(MetalsIconPath,
                        LocalizationCatalog.T($"Forja: {recipe.MetalsCost} Metais", $"Forge: {recipe.MetalsCost} Metals"),
                        have.HaveMetals < recipe.MetalsCost));
                    costPreview.Add(MakeSubCostChip(MineralsIconPath,
                        LocalizationCatalog.T($"{recipe.MineralsCost} Minerais", $"{recipe.MineralsCost} Minerals"),
                        have.HaveMinerals < recipe.MineralsCost));
                    costPreview.Add(MakeSubCostChip(OrganicIconPath,
                        LocalizationCatalog.T($"{recipe.OrganicCost} Orgânica", $"{recipe.OrganicCost} Organic"),
                        have.HaveOrganic < recipe.OrganicCost));
                    costPreview.Add(MakeSubCostChip(SovereignsIconPath,
                        $"{recipe.SovereignsCost:N0} SOB",
                        have.HaveSovereigns < recipe.SovereignsCost));
                    middle.Add(costPreview);
                }

                if (canForgeNow && recipe != null)
                {
                    string forgeId = recipe.ItemId;
                    var forgeNowBtn = new Button(() => OpenForgeConfirmModal(forgeId))
                    {
                        name = "ShipForgeDecodeResultForgeNowBtn",
                        text = LocalizationCatalog.T("✦ FORJAR MÓDULO AGORA", "✦ FORGE MODULE NOW")
                    };
                    forgeNowBtn.AddToClassList("sf-primary-cta");
                    forgeNowBtn.AddToClassList("sf-sub-primary-cta");
                    forgeNowBtn.style.backgroundImage = new StyleBackground(LoadTex(CraftBtnResourcePath));
                    btnRow.Add(forgeNowBtn);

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
                        text = LocalizationCatalog.T("✦ CONTINUAR NA FORJA", "✦ CONTINUE FORGING")
                    };
                    closeBtn.AddToClassList("sf-primary-cta");
                    closeBtn.AddToClassList("sf-sub-primary-cta");
                    closeBtn.style.backgroundImage = new StyleBackground(LoadTex(UnlockBtnResourcePath));
                    btnRow.Add(closeBtn);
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
                middle.Add(diagBox);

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
                    guideBtn.style.backgroundImage = new StyleBackground(LoadTex(UnlockBtnResourcePath));
                    btnRow.Add(guideBtn);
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

            _subModalContent.Add(kicker);
            _subModalContent.Add(title);
            _subModalContent.Add(middle);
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
                LocalizationCatalog.T("2,8%–8,5% base · Raro (Nv.3–9), Raro/Épico (Nv.10–24), Épico/Lendário (Nv.25+)",
                    "2.8%–8.5% base · Rare (Lv.3–9), Rare/Epic (Lv.10–24), Epic/Legendary (Lv.25+)"),
                isBoss: false,
                isLast: false));
            tiersRow.Add(BuildDropTierCard(
                LocalizationCatalog.T("GENERAIS & CHEFES ÚNICOS", "GENERALS & UNIQUE BOSSES"),
                LocalizationCatalog.T("Generais: 22% base (até 55%) · Chefes Únicos: 52% base (até 92% c/ Sorte)",
                    "Generals: 22% base (up to 55%) · Unique Bosses: 52% base (up to 92% w/ Luck)"),
                isBoss: true,
                isLast: false));
            tiersRow.Add(BuildDropTierCard(
                LocalizationCatalog.T("NAVES EM ÓRBITA (ESPAÇO 3D)", "ORBITAL SHIPS (3D SPACE)"),
                LocalizationCatalog.T("Caças: 8% · Cruzadores c/ Escudo: 24% · Dreadnoughts Boss: 68%",
                    "Fighters: 8% · Shielded Cruisers: 24% · Boss Dreadnoughts: 68%"),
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
                var nm = new Label($"[{GetRarityLabel(r.Rarity, isEn)}] {def?.Name.Replace(" [Nave]", "") ?? r.ItemId}");
                nm.AddToClassList("sf-guide-name");
                var src = new Label(isEn ? r.DropSourceEn : r.DropSourcePt);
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
                        _selectedItemId = capturedId;
                        OpenBlueprintUnlockModal(capturedId);
                    })
                    {
                        text = LocalizationCatalog.T($"✦ DECODIFICAR (×{inBag})", $"✦ DECODE (×{inBag})")
                    };
                    decNowBtn.AddToClassList("sf-mini-btn");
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
            heroRow.Add(icon);

            var body = new Label(LocalizationCatalog.T(
                "Fundir 1 cópia sobressalente deste módulo no cadinho da Forja Espacial? O módulo equipado na Nave-Mãe NÃO será afetado.",
                "Smelt 1 spare copy of this module in the Ship Forge crucible? The module currently installed on the Mothership will NOT be affected."));
            body.AddToClassList("sf-sub-body");

            var returns = new VisualElement();
            returns.AddToClassList("sf-sub-cost-strip");
            returns.Add(MakeSubCostChip(MetalsIconPath, LocalizationCatalog.T($"+{yield.Metals} Metais", $"+{yield.Metals} Metals")));
            returns.Add(MakeSubCostChip(MineralsIconPath, LocalizationCatalog.T($"+{yield.Minerals} Minerais", $"+{yield.Minerals} Minerals")));
            returns.Add(MakeSubCostChip(OrganicIconPath, LocalizationCatalog.T($"+{yield.Organic} Orgânica", $"+{yield.Organic} Organic")));
            returns.Add(MakeSubCostChip(SovereignsIconPath, $"+{yield.Sovereigns:N0} SOB"));

            var btnRow = new VisualElement();
            btnRow.AddToClassList("sf-sub-btn-row");

            var smeltBtn = new Button(() =>
            {
                if (_session == null) return;
                var res = ShipForgeBlueprintSystem.TrySmeltSpareShipModule(_session.ResourceMine, _session.Inventory, recipe.ItemId);
                _feedbackMsg = res.Message;
                _feedbackIsError = !res.Ok;
                if (res.Ok)
                {
                    SfxBus.RaiseToast(res.Message);
                    Notify3DForgeBurst(blueprintDecoded: false);
                    _onStateMutated?.Invoke();
                }
                CloseSubModal();
                RefreshAll();
            })
            {
                name = "ShipForgeSmeltConfirmBtn",
                text = LocalizationCatalog.T("✦ CONFIRMAR FUNDIÇÃO", "✦ CONFIRM SMELT")
            };
            smeltBtn.AddToClassList("sf-primary-cta");
            smeltBtn.AddToClassList("sf-sub-primary-cta");
            smeltBtn.style.backgroundImage = new StyleBackground(LoadTex(CraftBtnResourcePath));

            var cancelBtn = new Button(CloseSubModal)
            {
                name = "ShipForgeSmeltCancelBtn",
                text = LocalizationCatalog.T("CANCELAR", "CANCEL")
            };
            cancelBtn.AddToClassList("sf-secondary-cta");

            btnRow.Add(smeltBtn);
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
            _subModalBackdrop.style.display = DisplayStyle.Flex;
            _subModalBackdrop.BringToFront();
            _subModalVfxCanvas?.MarkDirtyRepaint();
        }

        public void CloseSubModal()
        {
            _activeSubModal = SubModalKind.None;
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

        private static string GetRarityLabel(EquipmentRarityTier tier, bool en)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Legendary: return en ? "LEGENDARY" : "LENDÁRIO";
                case EquipmentRarityTier.Epic:      return en ? "EPIC" : "ÉPICO";
                case EquipmentRarityTier.Rare:      return en ? "RARE" : "RARO";
                default:                            return en ? "STANDARD" : "PADRÃO";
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
            switch (slot)
            {
                case MothershipSlotType.Weapon:     return en ? "WEAPON" : "ARMA";
                case MothershipSlotType.ForceField: return en ? "SHIELD" : "ESCUDO";
                case MothershipSlotType.WarpDrive:  return en ? "WARP" : "DOBRA";
                case MothershipSlotType.RegenAi:    return en ? "REGEN AI" : "IA REGEN";
                default:                            return "";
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
