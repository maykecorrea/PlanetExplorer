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
    /// Painel AAA completo da **Forja Espacial** do Hangar 360° (UI Toolkit + <c>UI/ShipForgeModal.uss</c>):
    /// - Fabrica todos os 13 módulos exclusivos da Nave-Mãe consumindo Metais, Minerais, Matéria Orgânica e Soberanos.
    /// - Bloqueia os 9 módulos Raros/Épicos/Lendários por Blueprints (<c>bp_ship_*</c>) dropados por monstros, chefes e naves orbitais.
    /// - Recicla Blueprints duplicados por recursos extras.
    /// - Inclui os 4 sub-modais AAA completos com molduras esculpidas exclusivas:
    ///   1) Modal de Confirmação de Forja (com opção "Equipar imediatamente na Nave");
    ///   2) Modal de Resultado Épico da Forja (com botão rápido "Equipar na Nave");
    ///   3) Modal de Decodificação de Blueprint (transforma o Blueprint da bolsa em projeto desbloqueado permanente);
    ///   4) Modal Guia de Drops de Blueprints (tabela completa de taxas/origens de monstros, chefes e naves orbitais).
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
        public const string BlueprintRareIconPath = ShipForgeBlueprintSystem.BlueprintIconRarePath;
        public const string BlueprintEpicIconPath = ShipForgeBlueprintSystem.BlueprintIconEpicPath;
        public const string BlueprintLegendaryIconPath = ShipForgeBlueprintSystem.BlueprintIconLegendaryPath;

        public const string MetalsIconPath = "Textures/UI/Items/res_metals";
        public const string MineralsIconPath = "Textures/UI/Items/res_minerals";
        public const string OrganicIconPath = "Textures/UI/Items/res_organic";
        public const string SovereignsIconPath = "Textures/UI/SpaceCombat/icon_space_sovereign_coin";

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
            DropGuide = 4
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
        private VisualElement _tabsHost;
        private VisualElement _recipeGridHost;

        private Image _showcaseFrameImg;
        private Image _showcaseIconImg;
        private Label _inspNameLbl;
        private Label _inspDescLbl;
        private Label _inspStatsLbl;
        private Label _inspCompareLbl;

        private VisualElement _bpStatusBox;
        private Image _bpStatusIconImg;
        private Label _bpStatusTitleLbl;
        private Label _bpStatusSubLbl;
        private Button _bpStatusActionBtn;

        private VisualElement _matGridHost;
        private Label _feedbackLbl;
        private Button _primaryCtaBtn;
        private Button _equipNowBtn;

        private VisualElement _subModalBackdrop;
        private VisualElement _subModalCard;
        private VisualElement _subModalContent;

        private ForgeTabFilter _activeTab = ForgeTabFilter.All;
        private SubModalKind _activeSubModal = SubModalKind.None;
        private string _selectedItemId = "ship_wpn_twin_laser";
        private bool _autoEquipOnForge = true;
        private string _feedbackMsg = "";
        private bool _feedbackIsError;
        private bool _built;

        public bool IsReady => _built && _backdrop != null && _backdrop.parent != null;
        public bool IsOpen => IsReady && _backdrop.style.display == DisplayStyle.Flex;
        public bool IsAnySubModalOpen => _activeSubModal != SubModalKind.None;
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
                "Selecione um módulo para forjar com Metais, Minerais, Matéria Orgânica e SOB. Módulos avançados exigem Blueprints.",
                "Select a module to forge using Metals, Minerals, Organic Matter & SOB. Advanced modules require Blueprints.");
            _feedbackIsError = false;

            RefreshAll();
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            UIInputBlocker.RegisterPickArea(_backdrop);
            SfxBus.RaisePanel("ship_forge", true);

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

            // Fundo abissal de fundição + scrim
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

            // Conteúdo interativo da janela
            var window = new VisualElement { name = "ShipForgeWindow" };
            window.AddToClassList("sf-window");
            BuildHeader(window);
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

            // Host dos 4 Sub-Modais (Confirmação, Resultado, Decodificação Blueprint, Guia de Drops)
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
                text = LocalizationCatalog.T("📘 DROPS DE BLUEPRINTS", "📘 BLUEPRINT DROPS")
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
                    text = LocalizationCatalog.T("⚙ EQUIPAR NAVE", "⚙ SHIP LOADOUT")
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

            var bpPill = new VisualElement { name = "ShipForgeBlueprintProgressPill" };
            bpPill.AddToClassList("sf-bp-progress-pill");
            _bpProgressLbl = new Label("PROJETOS: 0/9");
            _bpProgressLbl.AddToClassList("sf-bp-progress-lbl");
            bpPill.Add(_bpProgressLbl);
            bar.Add(bpPill);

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
            _showcaseFrameImg = new Image { scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
            _showcaseFrameImg.AddToClassList("sf-showcase-frame");

            var showcaseInner = new VisualElement();
            showcaseInner.AddToClassList("sf-showcase-inner");
            _showcaseIconImg = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            _showcaseIconImg.AddToClassList("sf-showcase-icon");

            var showcaseInfo = new VisualElement();
            showcaseInfo.AddToClassList("sf-showcase-info");
            _inspNameLbl = new Label(); _inspNameLbl.AddToClassList("sf-insp-name");
            _inspDescLbl = new Label(); _inspDescLbl.AddToClassList("sf-insp-desc");
            _inspStatsLbl = new Label(); _inspStatsLbl.AddToClassList("sf-insp-stats");
            _inspCompareLbl = new Label(); _inspCompareLbl.AddToClassList("sf-insp-compare");
            showcaseInfo.Add(_inspNameLbl);
            showcaseInfo.Add(_inspDescLbl);
            showcaseInfo.Add(_inspStatsLbl);
            showcaseInfo.Add(_inspCompareLbl);

            showcaseInner.Add(_showcaseIconImg);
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

            // Grade de Materiais Necessários
            var matHdr = new Label(LocalizationCatalog.T("MATERIAIS NECESSÁRIOS PARA FORJA", "REQUIRED FORGE MATERIALS"));
            matHdr.AddToClassList("sf-section-hdr");
            right.Add(matHdr);

            _matGridHost = new VisualElement { name = "ShipForgeMaterialsGrid" };
            _matGridHost.AddToClassList("sf-mat-grid");
            right.Add(_matGridHost);

            // Área de Ação (Feedback + Botão Molten CTA + Equipar)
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
                text = LocalizationCatalog.T("⚡ EQUIPAR", "⚡ EQUIP")
            };
            _equipNowBtn.AddToClassList("sf-secondary-cta");
            ctaRow.Add(_equipNowBtn);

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
        // RENDERIZAÇÃO & SINCRONIZAÇÃO DE ESTADO
        // =========================================================================
        public void RefreshAll()
        {
            if (!IsReady) return;
            RefreshHeaderBalances();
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
            if (_bpProgressLbl != null)
            {
                _bpProgressLbl.text = pending > 0
                    ? LocalizationCatalog.T(
                        $"📘 PROJETOS: {unlocked}/{total}  ·  ✨ {pending} NOVO(S) NA BOLSA!",
                        $"📘 BLUEPRINTS: {unlocked}/{total}  ·  ✨ {pending} NEW IN BAG!")
                    : LocalizationCatalog.T(
                        $"📘 PROJETOS DESBLOQUEADOS: {unlocked}/{total}",
                        $"📘 UNLOCKED BLUEPRINTS: {unlocked}/{total}");
            }
        }

        private void RefreshTabs()
        {
            if (_tabsHost == null) return;
            _tabsHost.Clear();

            AddTab(ForgeTabFilter.All, LocalizationCatalog.T("✦ TODOS (13)", "✦ ALL (13)"), false);
            AddTab(ForgeTabFilter.Weapons, LocalizationCatalog.T("⚔ ARMAS (4)", "⚔ WEAPONS (4)"), false);
            AddTab(ForgeTabFilter.ForceField, LocalizationCatalog.T("🛡 ESCUDOS (3)", "🛡 SHIELDS (3)"), false);
            AddTab(ForgeTabFilter.WarpDrive, LocalizationCatalog.T("⚡ DOBRA (3)", "⚡ WARP (3)"), false);
            AddTab(ForgeTabFilter.RegenAi, LocalizationCatalog.T("✚ IA REGEN (3)", "✚ REGEN AI (3)"), false);

            int pending = ShipForgeBlueprintSystem.CountUndecodedBlueprintsInInventory(_session?.Hangar, _session?.Inventory);
            string bpTabLbl = pending > 0
                ? LocalizationCatalog.T($"📘 BLUEPRINTS (9) · +{pending}", $"📘 BLUEPRINTS (9) · +{pending}")
                : LocalizationCatalog.T("📘 BLUEPRINTS (9)", "📘 BLUEPRINTS (9)");
            AddTab(ForgeTabFilter.Blueprints, bpTabLbl, true);
        }

        private void AddTab(ForgeTabFilter tab, string text, bool isBlueprintTab)
        {
            var btn = new Button(() =>
            {
                _activeTab = tab;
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

                var card = new VisualElement { name = $"ShipForgeCard_{r.ItemId}" };
                card.AddToClassList("sf-recipe-card");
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
                var slotLbl = new Label(GetShortSlotLabel(r.Slot, isEn)) { pickingMode = PickingMode.Ignore };
                slotLbl.AddToClassList("sf-slot-tag");
                tags.Add(rarLbl);
                tags.Add(slotLbl);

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
                    statusLbl = new Label(LocalizationCatalog.T($"✨ DECODIFICAR ({bpCount})", $"✨ DECODE ({bpCount})"));
                    statusLbl.AddToClassList("sf-status-decode");
                }
                else if (!unlocked)
                {
                    statusLbl = new Label(LocalizationCatalog.T("🔒 BLUEPRINT", "🔒 BLUEPRINT"));
                    statusLbl.AddToClassList("sf-status-locked");
                }
                else if (hasMats)
                {
                    statusLbl = new Label(LocalizationCatalog.T("🔥 PRONTO", "🔥 READY"));
                    statusLbl.AddToClassList("sf-status-ok");
                }
                else
                {
                    statusLbl = new Label(LocalizationCatalog.T("FALTAM ITENS", "NEED MATS"));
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
            int ownedQty = _session?.Inventory != null ? _session.Inventory.GetCount(recipe.ItemId) : 0;

            // Pedestal showcase + moldura
            if (_showcaseFrameImg != null)
                _showcaseFrameImg.image = LoadTex(unlocked ? CardUnlockedFrameResourcePath : CardLockedFrameResourcePath);

            string iconPath = !string.IsNullOrEmpty(def.ThumbnailResourcePath)
                ? def.ThumbnailResourcePath
                : MothershipLoadoutSystem.GetSlotDefaultIconPath(recipe.Slot);
            if (_showcaseIconImg != null)
                _showcaseIconImg.image = LoadTex(iconPath) ?? LoadTex(MothershipLoadoutSystem.GetSlotDefaultIconPath(recipe.Slot));

            if (_inspNameLbl != null) _inspNameLbl.text = def.Name.Replace(" [Nave]", "");
            if (_inspDescLbl != null) _inspDescLbl.text = def.Description;
            if (_inspStatsLbl != null) _inspStatsLbl.text = MothershipLoadoutSystem.FormatPartBonusSummary(def, isEn);

            // Comparação com módulo atualmente equipado nesse slot
            if (_inspCompareLbl != null)
            {
                var loadout = _session?.GetOrCreateMothershipLoadout();
                string eqId = loadout != null ? loadout.GetEquippedId(recipe.Slot) : "";
                var eqDef = !string.IsNullOrEmpty(eqId) ? ItemCatalog.Get(eqId) : null;
                if (eqDef == null)
                {
                    _inspCompareLbl.text = LocalizationCatalog.T(
                        $"Slot atual ({GetShortSlotLabel(recipe.Slot, false)}): Vazio",
                        $"Current slot ({GetShortSlotLabel(recipe.Slot, true)}): Empty");
                }
                else if (string.Equals(eqDef.Id, def.Id, StringComparison.OrdinalIgnoreCase))
                {
                    _inspCompareLbl.text = LocalizationCatalog.T(
                        "✓ Este módulo já está equipado na Nave-Mãe.",
                        "✓ This module is already equipped on the Mothership.");
                }
                else
                {
                    _inspCompareLbl.text = LocalizationCatalog.T(
                        $"Equipado hoje: {eqDef.Name.Replace(" [Nave]", "")} ({MothershipLoadoutSystem.FormatPartBonusSummary(eqDef, false)})",
                        $"Currently equipped: {eqDef.Name.Replace(" [Nave]", "")} ({MothershipLoadoutSystem.FormatPartBonusSummary(eqDef, true)})");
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
                    _bpStatusSubLbl.text = LocalizationCatalog.T("Disponível na Forja Espacial sem precisar de Blueprint.", "Available at the Ship Forge without requiring a Blueprint.");
                    _bpStatusActionBtn.style.display = DisplayStyle.None;
                }
                else if (unlocked && bpCount > 0)
                {
                    _bpStatusTitleLbl.text = LocalizationCatalog.T($"✓ PROJETO DESBLOQUEADO · {bpCount} CÓPIA(S) EXTRA", $"✓ SCHEMATIC UNLOCKED · {bpCount} SPARE COPY(IES)");
                    _bpStatusSubLbl.text = LocalizationCatalog.T(
                        $"Recicle a cópia extra por +{recipe.RecycleMetals} Met, +{recipe.RecycleMinerals} Min, +{recipe.RecycleOrganic} Org e +{recipe.RecycleSovereigns:N0} SOB.",
                        $"Salvage spare copy for +{recipe.RecycleMetals} Met, +{recipe.RecycleMinerals} Min, +{recipe.RecycleOrganic} Org & +{recipe.RecycleSovereigns:N0} SOB.");
                    _bpStatusActionBtn.text = LocalizationCatalog.T("♻ RECICLAR", "♻ SALVAGE");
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
                    _bpStatusTitleLbl.text = LocalizationCatalog.T($"✨ {bpDef?.Name ?? "BLUEPRINT"} NA BOLSA (×{bpCount})!", $"✨ {bpDef?.Name ?? "BLUEPRINT"} IN BAG (×{bpCount})!");
                    _bpStatusSubLbl.text = LocalizationCatalog.T("Decodifique agora para desbloquear esta receita permanentemente.", "Decode now to permanently unlock this recipe.");
                    _bpStatusActionBtn.text = LocalizationCatalog.T("🔓 DECODIFICAR", "🔓 DECODE");
                    _bpStatusActionBtn.style.display = DisplayStyle.Flex;
                }
                else
                {
                    var bpDef = ItemCatalog.Get(recipe.BlueprintItemId);
                    _bpStatusTitleLbl.text = LocalizationCatalog.T($"🔒 REQUER: {bpDef?.Name ?? recipe.BlueprintItemId}", $"🔒 REQUIRES: {bpDef?.Name ?? recipe.BlueprintItemId}");
                    _bpStatusSubLbl.text = isEn ? recipe.DropSourceEn : recipe.DropSourcePt;
                    _bpStatusActionBtn.text = LocalizationCatalog.T("📘 ONDE DROPA", "📘 DROP TABLE");
                    _bpStatusActionBtn.style.display = DisplayStyle.Flex;
                }
            }

            // Grade de 4 Materiais Necessários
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
                    _primaryCtaBtn.text = LocalizationCatalog.T("🔓 DECODIFICAR BLUEPRINT", "🔓 DECODE BLUEPRINT");
                    _primaryCtaBtn.style.backgroundImage = new StyleBackground(LoadTex(UnlockBtnResourcePath));
                    _primaryCtaBtn.RemoveFromClassList("sf-primary-cta--disabled");
                }
                else if (!unlocked)
                {
                    _primaryCtaBtn.text = LocalizationCatalog.T("🔒 PROJETO BLOQUEADO (VER DROPS)", "🔒 LOCKED (VIEW DROP TABLE)");
                    _primaryCtaBtn.style.backgroundImage = new StyleBackground(LoadTex(UnlockBtnResourcePath));
                    _primaryCtaBtn.AddToClassList("sf-primary-cta--disabled");
                }
                else if (hasMats)
                {
                    _primaryCtaBtn.text = LocalizationCatalog.T("🔥 FORJAR MÓDULO ESPACIAL", "🔥 FORGE SHIP MODULE");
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
                _equipNowBtn.text = LocalizationCatalog.T($"⚡ EQUIPAR (×{ownedQty})", $"⚡ EQUIP (×{ownedQty})");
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
            var nLbl = new Label(name) { pickingMode = PickingMode.Ignore };
            nLbl.AddToClassList("sf-mat-name");
            var qLbl = new Label($"{have:N0} / {need:N0}") { pickingMode = PickingMode.Ignore };
            qLbl.AddToClassList("sf-mat-qty");
            if (missing) qLbl.AddToClassList("sf-mat-qty--missing");
            col.Add(nLbl);
            col.Add(qLbl);
            tile.Add(col);
            _matGridHost.Add(tile);
        }

        // =========================================================================
        // AÇÕES DO JOGADOR + OS 4 SUB-MODAIS AAA
        // =========================================================================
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
            if (!ShipForgeBlueprintSystem.HasMaterials(recipe, _session?.ResourceMine, _session?.Inventory))
            {
                _feedbackMsg = LocalizationCatalog.T(
                    "Faltam Metais, Minerais, Matéria Orgânica ou Soberanos para forjar este módulo.",
                    "Missing Metals, Minerals, Organic Matter or Sovereigns to forge this module.");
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

            var kicker = new Label(LocalizationCatalog.T("CONFIRMAR FUNDIÇÃO ESTELAR", "CONFIRM STELLAR FORGING"));
            kicker.AddToClassList("sf-sub-kicker");
            var title = new Label(def.Name.Replace(" [Nave]", ""));
            title.AddToClassList("sf-sub-title");

            var heroRow = new VisualElement();
            heroRow.AddToClassList("sf-sub-hero-row");
            string iconPath = !string.IsNullOrEmpty(def.ThumbnailResourcePath) ? def.ThumbnailResourcePath : MothershipLoadoutSystem.GetSlotDefaultIconPath(recipe.Slot);
            var icon = new Image { image = LoadTex(iconPath), scaleMode = ScaleMode.ScaleToFit };
            icon.AddToClassList("sf-sub-icon");
            heroRow.Add(icon);

            var stats = new Label(MothershipLoadoutSystem.FormatPartBonusSummary(def, IsEnglish()));
            stats.AddToClassList("sf-sub-body");

            var costs = new VisualElement();
            costs.AddToClassList("sf-sub-cost-strip");
            costs.Add(MakeSubChip(LocalizationCatalog.T($"-{recipe.MetalsCost} Metais", $"-{recipe.MetalsCost} Metals")));
            costs.Add(MakeSubChip(LocalizationCatalog.T($"-{recipe.MineralsCost} Minerais", $"-{recipe.MineralsCost} Minerals")));
            costs.Add(MakeSubChip(LocalizationCatalog.T($"-{recipe.OrganicCost} Mat. Orgânica", $"-{recipe.OrganicCost} Organic")));
            costs.Add(MakeSubChip($"-{recipe.SovereignsCost:N0} SOB"));

            var autoEqToggle = new Toggle(LocalizationCatalog.T("Equipar imediatamente na Nave-Mãe após forjar", "Immediately equip on Mothership after forging"))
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
                text = LocalizationCatalog.T("🔥 CONFIRMAR FORJA", "🔥 CONFIRM FORGE")
            };
            confirmBtn.AddToClassList("sf-primary-cta");
            confirmBtn.style.backgroundImage = new StyleBackground(LoadTex(CraftBtnResourcePath));

            var cancelBtn = new Button(CloseSubModal)
            {
                name = "ShipForgeConfirmCancelBtn",
                text = LocalizationCatalog.T("CANCELAR", "CANCEL")
            };
            cancelBtn.AddToClassList("sf-secondary-cta");

            btnRow.Add(confirmBtn);
            btnRow.Add(cancelBtn);

            _subModalContent.Add(kicker);
            _subModalContent.Add(title);
            _subModalContent.Add(heroRow);
            _subModalContent.Add(stats);
            _subModalContent.Add(costs);
            _subModalContent.Add(autoEqToggle);
            _subModalContent.Add(btnRow);

            _subModalBackdrop.style.display = DisplayStyle.Flex;
            _subModalBackdrop.BringToFront();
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

            var kicker = new Label(LocalizationCatalog.T("✦ FUNDIÇÃO CONCLUÍDA COM SUCESSO ✦", "✦ STELLAR FORGING COMPLETE ✦"));
            kicker.AddToClassList("sf-sub-kicker");
            var title = new Label(def.Name.Replace(" [Nave]", ""));
            title.AddToClassList("sf-sub-title");

            var heroRow = new VisualElement();
            heroRow.AddToClassList("sf-sub-hero-row");
            string iconPath = !string.IsNullOrEmpty(def.ThumbnailResourcePath) ? def.ThumbnailResourcePath : MothershipLoadoutSystem.GetSlotDefaultIconPath(recipe.Slot);
            var icon = new Image { image = LoadTex(iconPath), scaleMode = ScaleMode.ScaleToFit };
            icon.AddToClassList("sf-sub-icon");
            heroRow.Add(icon);

            var desc = new Label(wasAutoEquipped
                ? LocalizationCatalog.T(
                    $"Módulo forjado e instalado automaticamente na Nave-Mãe!\n{MothershipLoadoutSystem.FormatPartBonusSummary(def, false)}",
                    $"Module forged and automatically installed on the Mothership!\n{MothershipLoadoutSystem.FormatPartBonusSummary(def, true)}")
                : LocalizationCatalog.T(
                    $"Módulo forjado e guardado no estoque do Hangar!\n{MothershipLoadoutSystem.FormatPartBonusSummary(def, false)}",
                    $"Module forged and stored in Hangar inventory!\n{MothershipLoadoutSystem.FormatPartBonusSummary(def, true)}"));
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
                    text = LocalizationCatalog.T("⚡ EQUIPAR NA NAVE AGORA", "⚡ EQUIP ON SHIP NOW")
                };
                eqBtn.AddToClassList("sf-primary-cta");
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
                okBtn.style.backgroundImage = new StyleBackground(LoadTex(CraftBtnResourcePath));
            btnRow.Add(okBtn);

            _subModalContent.Add(kicker);
            _subModalContent.Add(title);
            _subModalContent.Add(heroRow);
            _subModalContent.Add(desc);
            _subModalContent.Add(btnRow);

            _subModalBackdrop.style.display = DisplayStyle.Flex;
            _subModalBackdrop.BringToFront();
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
            var title = new Label(bpDef != null ? bpDef.Name : recipe.BlueprintItemId);
            title.AddToClassList("sf-sub-title");

            var heroRow = new VisualElement();
            heroRow.AddToClassList("sf-sub-hero-row");
            var bpIcon = new Image { image = LoadTex(ShipForgeBlueprintSystem.ResolveBlueprintIconPath(recipe.Rarity)), scaleMode = ScaleMode.ScaleToFit };
            bpIcon.AddToClassList("sf-sub-icon");
            var arrow = new Label("➜");
            arrow.AddToClassList("sf-sub-arrow");
            string modIconPath = !string.IsNullOrEmpty(def.ThumbnailResourcePath) ? def.ThumbnailResourcePath : MothershipLoadoutSystem.GetSlotDefaultIconPath(recipe.Slot);
            var modIcon = new Image { image = LoadTex(modIconPath), scaleMode = ScaleMode.ScaleToFit };
            modIcon.AddToClassList("sf-sub-icon");
            heroRow.Add(bpIcon);
            heroRow.Add(arrow);
            heroRow.Add(modIcon);

            var desc = new Label(LocalizationCatalog.T(
                $"Consumir 1× {bpDef?.Name ?? "Blueprint"} para liberar permanentemente a fabricação de {def.Name.Replace(" [Nave]", "")} na Forja Espacial.\nBônus do módulo: {MothershipLoadoutSystem.FormatPartBonusSummary(def, false)}",
                $"Consume 1× {bpDef?.Name ?? "Blueprint"} to permanently unlock forging {def.Name.Replace(" [Nave]", "")} in the Ship Forge.\nModule stats: {MothershipLoadoutSystem.FormatPartBonusSummary(def, true)}"));
            desc.AddToClassList("sf-sub-body");

            var btnRow = new VisualElement();
            btnRow.AddToClassList("sf-sub-btn-row");

            var decodeBtn = new Button(() =>
            {
                if (_session == null) return;
                var res = _session.UnlockShipForgeBlueprint(recipe.BlueprintItemId);
                _feedbackMsg = res.Message;
                _feedbackIsError = !res.Ok;
                if (res.Ok)
                {
                    SfxBus.RaiseToast(res.Message);
                    _onStateMutated?.Invoke();
                }
                CloseSubModal();
                RefreshAll();
            })
            {
                name = "ShipForgeDecodeConfirmBtn",
                text = LocalizationCatalog.T("🔓 DECODIFICAR & DESBLOQUEAR", "🔓 DECODE & UNLOCK")
            };
            decodeBtn.AddToClassList("sf-primary-cta");
            decodeBtn.style.backgroundImage = new StyleBackground(LoadTex(UnlockBtnResourcePath));

            var cancelBtn = new Button(CloseSubModal)
            {
                name = "ShipForgeDecodeCancelBtn",
                text = LocalizationCatalog.T("CANCELAR", "CANCEL")
            };
            cancelBtn.AddToClassList("sf-secondary-cta");

            btnRow.Add(decodeBtn);
            btnRow.Add(cancelBtn);

            _subModalContent.Add(kicker);
            _subModalContent.Add(title);
            _subModalContent.Add(heroRow);
            _subModalContent.Add(desc);
            _subModalContent.Add(btnRow);

            _subModalBackdrop.style.display = DisplayStyle.Flex;
            _subModalBackdrop.BringToFront();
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

            var summary = new Label(LocalizationCatalog.T(
                "• Monstros Soldados Nv.3+: 2,8%–8,5% (Raro Nv.3–9 · Raro/Épico Nv.10–24 · Épico/Lendário Nv.25+)\n• Monstros Generais (Elites): 22% base (até 55% com Sorte/Darma)  ·  Chefes Únicos (Bosses): 52% base (até 92%)\n• Naves Inimigas em Órbita (Espaço 3D): Caças 8% · Cruzadores c/ Escudo 24% · Dreadnoughts Boss 68%",
                "• Soldier Monsters Lv.3+: 2.8%–8.5% (Rare Lv.3–9 · Rare/Epic Lv.10–24 · Epic/Legendary Lv.25+)\n• General Monsters (Elites): 22% base (up to 55% w/ Luck)  ·  Unique Bosses: 52% base (up to 92%)\n• Orbital Enemy Ships (3D Space): Fighters 8% · Shielded Cruisers 24% · Boss Dreadnoughts 68%"));
            summary.AddToClassList("sf-sub-body");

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

                Label badge;
                if (unlocked)
                {
                    badge = new Label(LocalizationCatalog.T("✓ DESBLOQUEADO", "✓ UNLOCKED"));
                    badge.AddToClassList("sf-status-ok");
                }
                else if (inBag > 0)
                {
                    badge = new Label(LocalizationCatalog.T($"✨ NA BOLSA (×{inBag})", $"✨ IN BAG (×{inBag})"));
                    badge.AddToClassList("sf-status-decode");
                }
                else
                {
                    badge = new Label(LocalizationCatalog.T("🔒 PENDENTE", "🔒 LOCKED"));
                    badge.AddToClassList("sf-status-locked");
                }
                badge.AddToClassList("sf-status-badge");

                row.Add(left);
                row.Add(badge);
                scroll.Add(row);
            }

            var closeBtn = new Button(CloseSubModal)
            {
                name = "ShipForgeDropGuideCloseBtn",
                text = LocalizationCatalog.T("FECHAR GUIA", "CLOSE GUIDE")
            };
            closeBtn.AddToClassList("sf-secondary-cta");

            _subModalContent.Add(kicker);
            _subModalContent.Add(title);
            _subModalContent.Add(summary);
            _subModalContent.Add(scroll);
            _subModalContent.Add(closeBtn);

            _subModalBackdrop.style.display = DisplayStyle.Flex;
            _subModalBackdrop.BringToFront();
        }

        public void CloseSubModal()
        {
            _activeSubModal = SubModalKind.None;
            if (_subModalBackdrop != null)
                _subModalBackdrop.style.display = DisplayStyle.None;
        }

        // =========================================================================
        // HELPERS
        // =========================================================================
        private static Label MakeSubChip(string txt)
        {
            var l = new Label(txt);
            l.AddToClassList("sf-sub-chip");
            return l;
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
