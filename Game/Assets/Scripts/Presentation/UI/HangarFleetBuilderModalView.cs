using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal Full-Screen AAA de **ESTALEIRO & FROTA DE BATALHA DO HANGAR**:
    /// - Artes `bg_hangar_fleet_builder` + `frame_hangar_fleet_card`, ícones `res_*`, facções, classes, retratos inimigos.
    /// - Painel integrado de **Reparo da Nave-Mãe & Frota** (com custo Metais + SOB e feedback real).
    /// - Zero `[BLOQ.]` texto puro (usa ícone PNG de cadeado), zero glifos críticos sem PNG, localização nos 7 idiomas.
    /// </summary>
    public sealed class HangarFleetBuilderModalView : MonoBehaviour
    {
        private enum FilterTab { All = 0, AnuArmada = 1, ArchonArmada = 2, Classics = 3 }

        private const string BgFleetBuilderPath = "Textures/UI/Hangar/bg_hangar_fleet_builder";
        private const string FrameFleetCardPath = "Textures/UI/Hangar/frame_hangar_fleet_card";
        private const string FrameStoryModalFallbackPath = "Textures/UI/CosmicStory/frame_cosmic_story_modal";
        private const string IconResMetalsPath = "Textures/UI/Items/res_metals";
        private const string IconResMineralsPath = "Textures/UI/Items/res_minerals";
        private const string IconFactionAnuPath = "Textures/UI/SpaceCombat/Icons/icon_faction_anu";
        private const string IconFactionArchonPath = "Textures/UI/SpaceCombat/Icons/icon_faction_archon";
        private const string IconFactionConfedPath = "Textures/UI/SpaceCombat/Icons/icon_faction_confederated";
        private const string IconSpaceRepairPath = "Textures/UI/SpaceCombat/Icons/icon_space_repair";
        private const string IconPcRepairFallbackPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_repair";
        private const string IconCheckPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_check";
        private const string IconClosePath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_close";
        private const string IconLockPath = "Textures/UI/Login/icon_login_lock";
        private const string IconStoryPath = "Textures/UI/SpaceCombat/Icons/icon_space_mission_bounty";
        private const string IconLaunchPath = "Textures/UI/Icons/icon_ui_launch_ship";
        private const string IconUpgradePath = "Textures/UI/SpaceCombat/Tutorial/icon_space_tut_settings_gear";
        private const string IconShipSwapPath = "Textures/UI/SpaceCombat/Icons/icon_space_ship_swap";

        private static readonly Dictionary<string, Texture2D> PortraitCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private UIThemeAndPanelManager _uiTheme;
        private GameObject _standaloneDocGo;
        private UIDocument _standaloneDoc;
        private PanelSettings _standalonePs;

        private GameSession _session;
        private Action _onClose;
        private Action _onLaunchSpaceFlight;
        private Action _onOpenShipSelect;
        private Action _onOpenCosmicStory;
        private Action _onFleetMutated;

        private VisualElement _backdrop;
        private Label _kickerLbl;
        private Label _titleLbl;
        private Label _leftTitleLbl;
        private Label _hintLbl;
        private Button _btn3d;
        private Button _btnStory;
        private Button _footerStoryBtn;
        private Label _resSobLbl;
        private Label _resMetLbl;
        private Label _resMinLbl;
        private Label _fleetCapLbl;
        private Label _fleetPowerLbl;
        private VisualElement _repairStrip;
        private Label _repairSummaryLbl;
        private Button _repairFlagshipBtn;
        private Button _repairFleetBtn;
        private Label _feedbackLbl;
        private Button _launchBtn;
        private Button _closeBtn;

        private readonly Dictionary<FilterTab, Button> _filterBtns = new Dictionary<FilterTab, Button>();
        private FilterTab _activeTab = FilterTab.All;
        private ScrollView _blueprintScroll;
        private ScrollView _assembledScroll;
        private bool _built;
        private bool _settingsSubscribed;
        private const string ModalOwnerKey = "HangarFleetBuilderModalView";

        public bool IsOpen => _built && _backdrop != null && _backdrop.style.display == DisplayStyle.Flex;

        private static GameLanguage ActiveLang => GameSettingsManager.CurrentLanguage;
        private static string T(string pt, string en) => LocalizationCatalog.T(pt, en, ActiveLang);
        private static string TrCore(string text) => LocalizationCatalog.TranslateText(text ?? "", ActiveLang);

        private static Texture2D LoadTex(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (PortraitCache.TryGetValue(path, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(path);
            PortraitCache[path] = tex;
            return tex;
        }

        private static string ResolveRepairIcon() => LoadTex(IconSpaceRepairPath) != null ? IconSpaceRepairPath : IconPcRepairFallbackPath;

        private static string ResolveShipClassIconPath(PlayableShipClass cls)
        {
            switch (cls)
            {
                case PlayableShipClass.LightFighter:
                case PlayableShipClass.Interceptor:
                    return "Textures/UI/SpaceCombat/Icons/icon_ship_class_interceptor";
                case PlayableShipClass.SupportFrigate:
                    return "Textures/UI/SpaceCombat/Icons/icon_ship_class_frigate";
                case PlayableShipClass.HeavyBomber:
                case PlayableShipClass.RailArtillery:
                    return "Textures/UI/SpaceCombat/Icons/icon_ship_class_destroyer";
                case PlayableShipClass.MissileCruiser:
                    return "Textures/UI/SpaceCombat/Icons/icon_ship_class_cruiser";
                case PlayableShipClass.Battlecruiser:
                    return "Textures/UI/SpaceCombat/Icons/icon_ship_class_battlecruiser";
                case PlayableShipClass.SiegeDreadnought:
                case PlayableShipClass.PlanetaryCapital:
                case PlayableShipClass.CosmicFlagship:
                    return "Textures/UI/SpaceCombat/Icons/icon_ship_class_capital";
                default:
                    return "Textures/UI/SpaceCombat/Icons/icon_ship_class_interceptor";
            }
        }

        private static string ResolveFactionIconPath(ShipFaction faction)
        {
            switch (faction)
            {
                case ShipFaction.ArchonArmada: return IconFactionArchonPath;
                case ShipFaction.AnuAlliance: return IconFactionAnuPath;
                default: return IconFactionConfedPath;
            }
        }

        public void Initialize(
            UIThemeAndPanelManager uiTheme,
            Action onClose,
            Action onLaunchSpaceFlight,
            Action onOpenShipSelect = null,
            Action onOpenCosmicStory = null,
            Action onFleetMutated = null)
        {
            _uiTheme = uiTheme != null ? uiTheme : (GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>());
            _onClose = onClose;
            _onLaunchSpaceFlight = onLaunchSpaceFlight;
            _onOpenShipSelect = onOpenShipSelect;
            _onOpenCosmicStory = onOpenCosmicStory;
            _onFleetMutated = onFleetMutated;
            EnsureBuilt();
            Hide();
        }

        public void Open(GameSession session)
        {
            _session = session;
            EnsureBuilt();
            if (_backdrop == null) return;

            if (_session?.Hangar != null)
                HangarBattleFleetRules.EnsureInitialized(_session.Hangar);

            SubscribeSettings();
            RefreshAll();
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            UIInputBlocker.RegisterPickArea(_backdrop);
            UIInputBlocker.SetModalOpen(ModalOwnerKey, true);
            PlanetDiscover.Presentation.Audio.SfxBus.RaisePanel("hangar_fleet_builder", true);
        }

        public void Hide()
        {
            UnsubscribeSettings();
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
            if (_backdrop != null)
            {
                UIInputBlocker.UnregisterPickArea(_backdrop);
                _backdrop.style.display = DisplayStyle.None;
            }
        }

        private void OnEnable()
        {
            if (IsOpen) SubscribeSettings();
        }

        private void OnDisable()
        {
            UnsubscribeSettings();
        }

        private void SubscribeSettings()
        {
            if (_settingsSubscribed) return;
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            GameSettingsManager.OnSettingsChanged += HandleSettingsChanged;
            _settingsSubscribed = true;
        }

        private void UnsubscribeSettings()
        {
            if (!_settingsSubscribed) return;
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            _settingsSubscribed = false;
        }

        private void HandleSettingsChanged()
        {
            if (IsOpen) RefreshAll();
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (!GameInputBindings.IsTextInputFocused() && DesktopInputRouter.WasCloseModalPressed())
                _onClose?.Invoke();
        }

        private void OnDestroy()
        {
            UnsubscribeSettings();
            Hide();
            if (_standaloneDoc != null && _standaloneDoc.rootVisualElement != null)
                UIInputBlocker.UnregisterPanelRoot(_standaloneDoc.rootVisualElement);
            if (_backdrop != null) _backdrop.RemoveFromHierarchy();
            if (_standaloneDocGo != null) Destroy(_standaloneDocGo);
            if (_standalonePs != null) Destroy(_standalonePs);
        }

        private VisualElement ResolveHostRoot()
        {
            if (_uiTheme != null)
            {
                _uiTheme.EnsureInitialized();
                if (_uiTheme.Root != null) return _uiTheme.Root;
            }

            if (_standaloneDocGo == null)
            {
                _standaloneDocGo = new GameObject("HangarFleetBuilder_StandaloneUIDoc");
                _standaloneDocGo.transform.SetParent(transform, false);
                _standaloneDoc = _standaloneDocGo.AddComponent<UIDocument>();
                var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
                _standalonePs = sharedPs != null ? Instantiate(sharedPs) : ScriptableObject.CreateInstance<PanelSettings>();
                if (_standalonePs.themeStyleSheet == null)
                {
                    var defTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                    if (defTheme != null) _standalonePs.themeStyleSheet = defTheme;
                }
                _standalonePs.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                _standalonePs.referenceResolution = new Vector2Int(1920, 1080);
                _standalonePs.sortingOrder = 520;
                _standaloneDoc.panelSettings = _standalonePs;
            }
            var root = _standaloneDoc != null ? _standaloneDoc.rootVisualElement : null;
            if (root != null)
                UIInputBlocker.RegisterPanelRoot(root);
            return root;
        }

        private void EnsureBuilt()
        {
            if (_built && _backdrop != null && _backdrop.parent != null) return;
            var host = ResolveHostRoot();
            if (host == null) return;

            _backdrop = new VisualElement { name = "HangarFleetBuilderBackdrop", pickingMode = PickingMode.Position };
            _backdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            _backdrop.AddToClassList(SolidTextBackdrop.SkipClass);
            _backdrop.AddToClassList("fleet-backdrop");
            var sheet = Resources.Load<StyleSheet>("UI/HangarFleetBuilder");
            if (sheet != null) _backdrop.styleSheets.Add(sheet);

            var bgTex = LoadTex(BgFleetBuilderPath);
            if (bgTex != null)
            {
                var bgEl = new VisualElement { pickingMode = PickingMode.Ignore };
                bgEl.AddToClassList("fleet-bg-art");
                bgEl.style.backgroundImage = new StyleBackground(bgTex);
                _backdrop.Add(bgEl);
            }

            BuildTopBar();
            BuildBody();
            BuildFooter();

            var frameTex = LoadTex(FrameStoryModalFallbackPath);
            if (frameTex != null)
            {
                var frameEl = new VisualElement { pickingMode = PickingMode.Ignore };
                frameEl.AddToClassList("fleet-frame-overlay");
                frameEl.style.backgroundImage = new StyleBackground(frameTex);
                frameEl.style.unitySliceScale = 0.24f;
                _backdrop.Add(frameEl);
            }

            host.Add(_backdrop);
            _built = true;
        }

        private void BuildTopBar()
        {
            var bar = new VisualElement();
            bar.AddToClassList("fleet-topbar");

            var brand = new VisualElement();
            brand.AddToClassList("fleet-brand-col");
            _kickerLbl = new Label(T("ESTALEIRO DO HANGAR 360° · FROTA DE BATALHA", "HANGAR 360° SHIPYARD · BATTLE FLEET"));
            _kickerLbl.AddToClassList("fleet-kicker");
            _titleLbl = new Label(T("CONSTRUTOR DE ARMADA ESPACIAL", "COSMIC ARMADA BUILDER"));
            _titleLbl.AddToClassList("fleet-title");
            brand.Add(_kickerLbl);
            brand.Add(_titleLbl);
            bar.Add(brand);

            var res = new VisualElement();
            res.AddToClassList("fleet-res-strip");
            _resSobLbl = MakeResPill(res, CosmicTheme.IconSovereignCoin3D, "SOB: 0", true);
            _resMetLbl = MakeResPill(res, IconResMetalsPath, "MET: 0", false);
            _resMinLbl = MakeResPill(res, IconResMineralsPath, "MIN: 0", false);
            bar.Add(res);

            var nav = new VisualElement();
            nav.AddToClassList("fleet-nav-row");

            if (_onOpenShipSelect != null)
            {
                _btn3d = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    Hide();
                    _onOpenShipSelect?.Invoke();
                });
                _btn3d.AddToClassList("fleet-nav-btn");
                CosmicUi.SetButtonIconAndText(_btn3d, LoadTex(IconShipSwapPath) != null ? IconShipSwapPath : "Textures/UI/SpaceCombat/Tutorial/icon_space_tut_flight6dof",
                    T("SELECIONAR NAVE 3D", "3D AIRCRAFT SELECT"), 14f, 5f);
                nav.Add(_btn3d);
            }

            if (_onOpenCosmicStory != null)
            {
                _btnStory = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    Hide();
                    _onOpenCosmicStory?.Invoke();
                });
                _btnStory.AddToClassList("fleet-nav-btn");
                _btnStory.AddToClassList("fleet-nav-btn--story");
                CosmicUi.SetButtonIconAndText(_btnStory, IconStoryPath,
                    T("MODO HISTÓRIA CÓSMICO", "COSMIC STORY MODE"), 14f, 5f);
                nav.Add(_btnStory);
            }

            _closeBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                _onClose?.Invoke();
            });
            _closeBtn.AddToClassList("fleet-nav-btn");
            _closeBtn.AddToClassList("fleet-nav-btn--close");
            CosmicUi.SetButtonIconAndText(_closeBtn, IconClosePath, T("FECHAR [ESC]", "CLOSE [ESC]"), 14f, 5f);
            nav.Add(_closeBtn);

            bar.Add(nav);
            _backdrop.Add(bar);
        }

        private static Label MakeResPill(VisualElement parent, string iconPath, string txt, bool gold)
        {
            var wrap = new VisualElement();
            wrap.AddToClassList("fleet-res-pill-wrap");
            if (gold) wrap.AddToClassList("fleet-res-pill-wrap--gold");
            var icTex = LoadTex(iconPath);
            if (icTex != null)
            {
                var ic = new VisualElement { pickingMode = PickingMode.Ignore };
                ic.AddToClassList("fleet-res-icon");
                ic.style.backgroundImage = new StyleBackground(icTex);
                wrap.Add(ic);
            }
            var l = new Label(txt);
            l.AddToClassList("fleet-res-pill");
            if (gold) l.AddToClassList("fleet-res-pill--gold");
            wrap.Add(l);
            parent.Add(wrap);
            return l;
        }

        private static void ComputeFilterCounts(out int totalCatalog, out int anuCount, out int archonCount, out int classicCount)
        {
            var allCatalog = PlayableShipCatalog.GetAll();
            totalCatalog = allCatalog.Count;
            anuCount = 0;
            archonCount = 0;
            classicCount = 0;
            for (int i = 0; i < allCatalog.Count; i++)
            {
                var d = allCatalog[i];
                if (d == null) continue;
                bool classic = string.Equals(d.ShipId, PlayableShipCatalog.SovereignShipId, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(d.ShipId, PlayableShipCatalog.FalconShipId, StringComparison.OrdinalIgnoreCase);
                if (classic) classicCount++;
                if (d.Faction == ShipFaction.ArchonArmada) archonCount++;
                else if (d.Faction == ShipFaction.AnuAlliance) anuCount++;
            }
        }

        private void BuildBody()
        {
            var body = new VisualElement();
            body.AddToClassList("fleet-body");

            ComputeFilterCounts(out int totalCatalog, out int anuCount, out int archonCount, out int classicCount);

            var left = new VisualElement();
            left.AddToClassList("fleet-col-left");

            var lHdr = new VisualElement();
            lHdr.AddToClassList("fleet-sec-hdr");
            _leftTitleLbl = new Label(T($"PROJETOS DO ESTALEIRO ({totalCatalog} NAVES · 2–6 SKILLS)", $"SHIPYARD BLUEPRINTS ({totalCatalog} SHIPS · 2–6 SKILLS)"));
            _leftTitleLbl.AddToClassList("fleet-sec-title");
            lHdr.Add(_leftTitleLbl);
            left.Add(lHdr);

            var fRow = new VisualElement();
            fRow.AddToClassList("fleet-filter-row");
            AddFilterBtn(fRow, FilterTab.All, T($"TODAS ({totalCatalog})", $"ALL ({totalCatalog})"));
            AddFilterBtn(fRow, FilterTab.AnuArmada, T($"ALIANÇA ANU ({anuCount})", $"ANU ALLIANCE ({anuCount})"));
            AddFilterBtn(fRow, FilterTab.ArchonArmada, T($"ARMADA ARCONTE ({archonCount})", $"ARCHON ARMADA ({archonCount})"));
            AddFilterBtn(fRow, FilterTab.Classics, T($"CLÁSSICAS ({classicCount})", $"CLASSICS ({classicCount})"));
            left.Add(fRow);

            _blueprintScroll = new ScrollView(ScrollViewMode.Vertical);
            _blueprintScroll.AddToClassList("fleet-scroll");
            left.Add(_blueprintScroll);
            body.Add(left);

            var right = new VisualElement();
            right.AddToClassList("fleet-col-right");

            var rHdr = new VisualElement();
            rHdr.AddToClassList("fleet-sec-hdr");
            _fleetCapLbl = new Label(T("FROTA ATIVA: 0 / 6", "ACTIVE FLEET: 0 / 6"));
            _fleetCapLbl.AddToClassList("fleet-sec-title");
            _fleetPowerLbl = new Label(T("PODER TOTAL: 0", "TOTAL POWER: 0"));
            _fleetPowerLbl.AddToClassList("fleet-sec-sub");
            rHdr.Add(_fleetCapLbl);
            rHdr.Add(_fleetPowerLbl);
            right.Add(rHdr);

            // Faixa de Reparo da Nave-Mãe & Frota (P0)
            _repairStrip = new VisualElement();
            _repairStrip.AddToClassList("fleet-repair-strip");
            _repairStrip.style.display = DisplayStyle.None;
            _repairSummaryLbl = new Label("");
            _repairSummaryLbl.AddToClassList("fleet-repair-lbl");
            _repairStrip.Add(_repairSummaryLbl);

            var repBtnRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            _repairFlagshipBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                if (_session == null) return;
                var res = _session.RepairFlagshipStructuralDamage();
                if (_feedbackLbl != null) _feedbackLbl.text = TrCore(res.Message);
                if (res.Ok) _onFleetMutated?.Invoke();
                RefreshAll();
            });
            _repairFlagshipBtn.AddToClassList("fleet-repair-btn");
            repBtnRow.Add(_repairFlagshipBtn);

            _repairFleetBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                if (_session == null) return;
                var res = _session.RepairEntireFleetInHangar();
                if (_feedbackLbl != null) _feedbackLbl.text = TrCore(res.Message);
                if (res.Ok) _onFleetMutated?.Invoke();
                RefreshAll();
            });
            _repairFleetBtn.AddToClassList("fleet-repair-btn");
            _repairFleetBtn.AddToClassList("fleet-repair-btn--fleet");
            repBtnRow.Add(_repairFleetBtn);
            _repairStrip.Add(repBtnRow);
            right.Add(_repairStrip);

            _hintLbl = new Label(T(
                "Todas as naves embarcadas decolam automaticamente com você no Espaço 3D e nas Batalhas de Times do Modo História Cósmico!",
                "Every deployed ship launches automatically alongside you in 3D Space and Cosmic Story Team Battles!"));
            _hintLbl.AddToClassList("fleet-hint-box");
            right.Add(_hintLbl);

            _assembledScroll = new ScrollView(ScrollViewMode.Vertical);
            _assembledScroll.AddToClassList("fleet-scroll");
            right.Add(_assembledScroll);
            body.Add(right);

            _backdrop.Add(body);
        }

        private void AddFilterBtn(VisualElement parent, FilterTab tab, string text)
        {
            var btn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                _activeTab = tab;
                RefreshAll();
            }) { text = text };
            btn.AddToClassList("fleet-filter-btn");
            parent.Add(btn);
            _filterBtns[tab] = btn;
        }

        private void BuildFooter()
        {
            var footer = new VisualElement();
            footer.AddToClassList("fleet-footer");

            _feedbackLbl = new Label(T(
                "Construa novas naves ANU e Arconte, defina as Alas e decole com sua frota completa!",
                "Construct ANU & Archon vessels, assign Wings, and launch with your full battle fleet!"));
            _feedbackLbl.AddToClassList("fleet-feedback");
            footer.Add(_feedbackLbl);

            if (_onOpenCosmicStory != null)
            {
                _footerStoryBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    Hide();
                    _onOpenCosmicStory?.Invoke();
                });
                _footerStoryBtn.AddToClassList("fleet-launch-btn");
                _footerStoryBtn.AddToClassList("fleet-launch-btn--story");
                CosmicUi.SetButtonIconAndText(_footerStoryBtn, IconStoryPath, T("MODO HISTÓRIA CÓSMICO", "COSMIC STORY MODE"), 16f, 6f);
                footer.Add(_footerStoryBtn);
            }

            _launchBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                _onLaunchSpaceFlight?.Invoke();
            });
            _launchBtn.AddToClassList("fleet-launch-btn");
            CosmicUi.SetButtonIconAndText(_launchBtn, IconLaunchPath, T("DECOLAR COM A FROTA", "LAUNCH WITH FLEET"), 16f, 6f);
            footer.Add(_launchBtn);

            _backdrop.Add(footer);
        }

        public void RefreshAll()
        {
            if (_session == null || _session.Hangar == null) return;
            bool en = LocalizationCatalog.IsEnglishLike(ActiveLang);
            HangarBattleFleetRules.EnsureInitialized(_session.Hangar);

            ComputeFilterCounts(out int totalCatalog, out int anuCount, out int archonCount, out int classicCount);
            if (_kickerLbl != null)
                _kickerLbl.text = T("ESTALEIRO DO HANGAR 360° · FROTA DE BATALHA", "HANGAR 360° SHIPYARD · BATTLE FLEET");
            if (_titleLbl != null)
                _titleLbl.text = T("CONSTRUTOR DE ARMADA ESPACIAL", "COSMIC ARMADA BUILDER");
            if (_leftTitleLbl != null)
                _leftTitleLbl.text = T($"PROJETOS DO ESTALEIRO ({totalCatalog} NAVES · 2–6 SKILLS)", $"SHIPYARD BLUEPRINTS ({totalCatalog} SHIPS · 2–6 SKILLS)");
            if (_hintLbl != null)
                _hintLbl.text = T(
                    "Todas as naves embarcadas decolam automaticamente com você no Espaço 3D e nas Batalhas de Times do Modo História Cósmico!",
                    "Every deployed ship launches automatically alongside you in 3D Space and Cosmic Story Team Battles!");
            if (_btn3d != null)
                CosmicUi.SetButtonIconAndText(_btn3d, LoadTex(IconShipSwapPath) != null ? IconShipSwapPath : "Textures/UI/SpaceCombat/Tutorial/icon_space_tut_flight6dof",
                    T("SELECIONAR NAVE 3D", "3D AIRCRAFT SELECT"), 14f, 5f);
            if (_btnStory != null)
                CosmicUi.SetButtonIconAndText(_btnStory, IconStoryPath,
                    T("MODO HISTÓRIA CÓSMICO", "COSMIC STORY MODE"), 14f, 5f);
            if (_footerStoryBtn != null)
                CosmicUi.SetButtonIconAndText(_footerStoryBtn, IconStoryPath,
                    T("MODO HISTÓRIA CÓSMICO", "COSMIC STORY MODE"), 16f, 6f);
            if (_closeBtn != null)
                CosmicUi.SetButtonIconAndText(_closeBtn, IconClosePath, T("FECHAR [ESC]", "CLOSE [ESC]"), 14f, 5f);

            int metals = Math.Max(_session.ResourceMine?.Metals ?? 0, _session.Inventory?.GetCount("res_metals") ?? 0);
            int minerals = Math.Max(_session.ResourceMine?.Minerals ?? 0, _session.Inventory?.GetCount("res_minerals") ?? 0);

            _resSobLbl.text = $"SOB: {_session.Inventory?.Gold ?? 0:N0}";
            _resMetLbl.text = $"MET: {metals:N0}";
            _resMinLbl.text = $"MIN: {minerals:N0}";

            foreach (var kv in _filterBtns)
            {
                switch (kv.Key)
                {
                    case FilterTab.All: kv.Value.text = T($"TODAS ({totalCatalog})", $"ALL ({totalCatalog})"); break;
                    case FilterTab.AnuArmada: kv.Value.text = T($"ALIANÇA ANU ({anuCount})", $"ANU ALLIANCE ({anuCount})"); break;
                    case FilterTab.ArchonArmada: kv.Value.text = T($"ARMADA ARCONTE ({archonCount})", $"ARCHON ARMADA ({archonCount})"); break;
                    case FilterTab.Classics: kv.Value.text = T($"CLÁSSICAS ({classicCount})", $"CLASSICS ({classicCount})"); break;
                }
                kv.Value.EnableInClassList("fleet-filter-btn--active", kv.Key == _activeTab);
            }

            int deployed = HangarBattleFleetRules.CountDeployed(_session.Hangar);
            int maxDeploy = HangarBattleFleetRules.GetMaxDeployedFleetCapacity(_session.Hangar.HangarLevel);
            int totalOwned = _session.Hangar.BattleFleet.Count;
            int maxOwned = HangarBattleFleetRules.GetMaxTotalOwnedFleetCapacity(_session.Hangar.HangarLevel);
            int power = HangarBattleFleetRules.ComputeDeployedFleetCombatPower(_session.Hangar);

            _fleetCapLbl.text = T(
                $"FROTA ATIVA: {deployed}/{maxDeploy} (NO HANGAR {totalOwned}/{maxOwned})",
                $"ACTIVE FLEET: {deployed}/{maxDeploy} (OWNED {totalOwned}/{maxOwned})");
            _fleetPowerLbl.text = T($"PODER DA FROTA: {power:N0}", $"FLEET POWER: {power:N0}");
            CosmicUi.SetButtonIconAndText(_launchBtn, IconLaunchPath,
                T($"DECOLAR COM A FROTA ({deployed} NAVES)", $"LAUNCH WITH FLEET ({deployed} SHIPS)"), 16f, 6f);

            RefreshRepairStrip();
            RebuildBlueprintsList(en);
            RebuildAssembledFleetList(en);
        }

        private void RefreshRepairStrip()
        {
            if (_repairStrip == null || _session?.Hangar == null) return;
            int flagshipDmg = Mathf.Clamp(_session.Hangar.FlagshipStructuralDamagePercent, 0, 100);
            var (allMet, allSov, damagedCount, includesFlagship) = _session.Hangar.GetFullFleetRepairSummary();
            bool needsAny = flagshipDmg > 0 || damagedCount > 0;
            _repairStrip.style.display = needsAny ? DisplayStyle.Flex : DisplayStyle.None;
            if (!needsAny) return;

            string repairIcon = ResolveRepairIcon();
            _repairSummaryLbl.text = T(
                $"Casco Nave-Mãe: {100 - flagshipDmg}% · Naves danificadas: {damagedCount}",
                $"MotherShip Hull: {100 - flagshipDmg}% · Damaged ships: {damagedCount}");

            if (flagshipDmg > 0)
            {
                var (fMet, fSov) = _session.Hangar.GetFlagshipRepairCost();
                _repairFlagshipBtn.style.display = DisplayStyle.Flex;
                CosmicUi.SetButtonIconAndText(_repairFlagshipBtn, repairIcon,
                    T($"REPARAR NAVE-MÃE ({fMet}M+{fSov:N0})", $"REPAIR MS ({fMet}M+{fSov:N0})"), 13f, 4f);
            }
            else
            {
                _repairFlagshipBtn.style.display = DisplayStyle.None;
            }

            if (includesFlagship || damagedCount > 0)
            {
                _repairFleetBtn.style.display = DisplayStyle.Flex;
                CosmicUi.SetButtonIconAndText(_repairFleetBtn, repairIcon,
                    T($"REPARAR FROTA ({allMet}M+{allSov:N0} SOB)", $"REPAIR FLEET ({allMet}M+{allSov:N0} SOB)"), 13f, 4f);
            }
            else
            {
                _repairFleetBtn.style.display = DisplayStyle.None;
            }
        }

        private static void AttachCardFrame(VisualElement card)
        {
            var frameTex = LoadTex(FrameFleetCardPath);
            if (frameTex == null) return;
            var frameEl = new VisualElement { pickingMode = PickingMode.Ignore };
            frameEl.AddToClassList("fleet-card-frame");
            frameEl.style.backgroundImage = new StyleBackground(frameTex);
            frameEl.style.unitySliceScale = 0.30f;
            card.Add(frameEl);
        }

        private void RebuildBlueprintsList(bool en)
        {
            if (_session == null) return;
            _blueprintScroll.Clear();
            var all = PlayableShipCatalog.GetAll();
            for (int i = 0; i < all.Count; i++)
            {
                var def = all[i];
                if (def == null) continue;
                bool isClassic = string.Equals(def.ShipId, PlayableShipCatalog.SovereignShipId, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(def.ShipId, PlayableShipCatalog.FalconShipId, StringComparison.OrdinalIgnoreCase);
                bool isArchon = def.Faction == ShipFaction.ArchonArmada;
                bool isAnu = def.Faction == ShipFaction.AnuAlliance;

                if (_activeTab == FilterTab.AnuArmada && !isAnu) continue;
                if (_activeTab == FilterTab.ArchonArmada && !isArchon) continue;
                if (_activeTab == FilterTab.Classics && !isClassic) continue;

                var skills = ShipUniqueSkillCatalog.GetSkillsForShip(def.ShipId);
                var cost = HangarBattleFleetRules.ComputeBuildCost(def);
                bool storyLocked = !string.IsNullOrEmpty(def.RequiredCosmicStoryActId)
                    && (_session.CosmicStory == null || !_session.CosmicStory.IsActCompleted(def.RequiredCosmicStoryActId))
                    && !PlayableShipCatalog.IsUnlocked(_session.Hangar, def.ShipId);

                var card = new VisualElement();
                card.AddToClassList("fleet-bp-card");
                if (isArchon) card.AddToClassList("fleet-bp-card--archon");
                if (storyLocked) card.AddToClassList("fleet-bp-card--locked");
                card.style.overflow = Overflow.Hidden;
                AttachCardFrame(card);

                var portrait = new Image { image = LoadPortrait(def) };
                portrait.AddToClassList("fleet-bp-portrait");
                card.Add(portrait);

                var info = new VisualElement();
                info.AddToClassList("fleet-bp-info");

                var nameRow = new VisualElement();
                nameRow.AddToClassList("fleet-bp-name-row");
                var facTex = LoadTex(ResolveFactionIconPath(def.Faction));
                if (facTex != null)
                {
                    var fi = new VisualElement { pickingMode = PickingMode.Ignore };
                    fi.AddToClassList("fleet-meta-icon");
                    fi.style.backgroundImage = new StyleBackground(facTex);
                    nameRow.Add(fi);
                }
                var clsTex = LoadTex(ResolveShipClassIconPath(def.ShipClass));
                if (clsTex != null)
                {
                    var ci = new VisualElement { pickingMode = PickingMode.Ignore };
                    ci.AddToClassList("fleet-meta-icon");
                    ci.style.backgroundImage = new StyleBackground(clsTex);
                    nameRow.Add(ci);
                }
                var nLbl = new Label($"{def.Callsign} · {T(def.NamePt, def.NameEn)}");
                nLbl.AddToClassList("fleet-bp-name");
                var tLbl = new Label($"T{def.Tier} · {skills.Count} SKILLS");
                tLbl.AddToClassList("fleet-bp-tier");
                nameRow.Add(nLbl);
                nameRow.Add(tLbl);
                info.Add(nameRow);

                var roleLbl = new Label(T(def.RoleTagPt, def.RoleTagEn));
                roleLbl.AddToClassList("fleet-bp-role");
                info.Add(roleLbl);

                string skillNames = "";
                for (int s = 0; s < skills.Count; s++)
                    skillNames += (s > 0 ? " · " : "") + $"[SHIFT+{skills[s].KeySlot}] {skills[s].GetName(en)}";
                var skLbl = new Label(skillNames);
                skLbl.AddToClassList("fleet-bp-skills");
                info.Add(skLbl);

                if (storyLocked)
                {
                    var lockRow = new VisualElement();
                    lockRow.AddToClassList("fleet-lock-row");
                    var lockTex = LoadTex(IconLockPath);
                    if (lockTex != null)
                    {
                        var li = new VisualElement { pickingMode = PickingMode.Ignore };
                        li.AddToClassList("fleet-meta-icon");
                        li.style.backgroundImage = new StyleBackground(lockTex);
                        lockRow.Add(li);
                    }
                    var costLbl = new Label(T(
                        $"Complete {def.RequiredCosmicStoryActLabelPt}",
                        $"Complete {def.RequiredCosmicStoryActLabelEn}"));
                    costLbl.AddToClassList("fleet-bp-cost");
                    costLbl.style.marginTop = 0;
                    lockRow.Add(costLbl);
                    info.Add(lockRow);
                }
                else
                {
                    var costRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexWrap = Wrap.Wrap, marginTop = 4 } };
                    AddMiniCostChip(costRow, CosmicTheme.IconSovereignCoin3D, $"{cost.Sovereigns:N0}");
                    AddMiniCostChip(costRow, IconResMetalsPath, $"{cost.Metals}");
                    AddMiniCostChip(costRow, IconResMineralsPath, $"{cost.Minerals}");
                    info.Add(costRow);
                }

                card.Add(info);

                var acts = new VisualElement();
                acts.AddToClassList("fleet-bp-actions");

                string shipId = def.ShipId;
                var buildBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    if (_session == null) return;
                    var res = _session.BuildHangarBattleFleetShip(shipId, deployImmediately: true);
                    if (_feedbackLbl != null) _feedbackLbl.text = TrCore(res.Message);
                    if (res.Ok) _onFleetMutated?.Invoke();
                    RefreshAll();
                });
                CosmicUi.SetButtonIconAndText(
                    buildBtn,
                    storyLocked ? IconLockPath : IconUpgradePath,
                    storyLocked ? T("MODO HISTÓRIA", "STORY LOCKED") : T("CONSTRUIR P/ FROTA", "BUILD FOR FLEET"),
                    iconSizePx: 14f,
                    gapPx: 5f);
                buildBtn.AddToClassList("fleet-build-btn");
                acts.Add(buildBtn);

                if (PlayableShipCatalog.IsUnlocked(_session.Hangar, shipId))
                {
                    bool isActivePilot = string.Equals(_session.GetActivePilotShip()?.ShipId, shipId, StringComparison.OrdinalIgnoreCase);
                    var pilotBtn = new Button(() =>
                    {
                        UIInputBlocker.SwallowPointer();
                        if (_session == null) return;
                        var res = _session.SelectPilotShip(shipId);
                        if (_feedbackLbl != null) _feedbackLbl.text = TrCore(res.Message);
                        if (res.Ok) _onFleetMutated?.Invoke();
                        RefreshAll();
                    });
                    CosmicUi.SetButtonIconAndText(
                        pilotBtn,
                        isActivePilot ? IconCheckPath : "Textures/UI/SpaceCombat/Tutorial/icon_space_tut_flight6dof",
                        isActivePilot ? T("PILOTANDO", "PILOTING NOW") : T("PILOTAR ESTA", "SET FLAGSHIP"),
                        iconSizePx: 13f,
                        gapPx: 4f);
                    pilotBtn.AddToClassList("fleet-pilot-btn");
                    acts.Add(pilotBtn);
                }

                card.Add(acts);
                _blueprintScroll.Add(card);
            }
        }

        private static void AddMiniCostChip(VisualElement parent, string iconPath, string txt)
        {
            var wrap = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginRight = 8 } };
            var tex = LoadTex(iconPath);
            if (tex != null)
            {
                var ic = new VisualElement { pickingMode = PickingMode.Ignore };
                ic.style.width = 13; ic.style.height = 13; ic.style.marginRight = 3;
                ic.style.backgroundImage = new StyleBackground(tex);
                ic.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                wrap.Add(ic);
            }
            var lbl = new Label(txt);
            lbl.AddToClassList("fleet-bp-cost");
            lbl.style.marginTop = 0;
            wrap.Add(lbl);
            parent.Add(wrap);
        }

        private void RebuildAssembledFleetList(bool en)
        {
            if (_session == null || _session.Hangar == null) return;
            _assembledScroll.Clear();

            // Naves do esquadrão do Marechal danificadas podem ser reparadas individualmente aqui também
            string repairIcon = ResolveRepairIcon();
            foreach (var cs in _session.Hangar.CombatShips)
            {
                if (cs == null || cs.IsDestroyed || cs.EffectiveCurrentHp >= cs.MaxHp) continue;
                var (rMet, rSov) = HangarFleetManager.GetCombatShipRepairCost(cs);
                string csid = cs.ShipId;
                var dmgRow = new VisualElement();
                dmgRow.AddToClassList("fleet-repair-strip");
                var dmgLbl = new Label(T(
                    $"{cs.Name} · HP {cs.EffectiveCurrentHp}/{cs.MaxHp} (Reparo: {rMet}M + {rSov:N0} SOB)",
                    $"{cs.Name} · HP {cs.EffectiveCurrentHp}/{cs.MaxHp} (Repair: {rMet}M + {rSov:N0} SOB)"));
                dmgLbl.AddToClassList("fleet-repair-lbl");
                dmgRow.Add(dmgLbl);
                var repOneBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    if (_session == null) return;
                    var res = _session.RepairHangarCombatShip(csid);
                    if (_feedbackLbl != null) _feedbackLbl.text = TrCore(res.Message);
                    if (res.Ok) _onFleetMutated?.Invoke();
                    RefreshAll();
                });
                repOneBtn.AddToClassList("fleet-repair-btn");
                CosmicUi.SetButtonIconAndText(repOneBtn, repairIcon, T("REPARAR", "REPAIR"), 12f, 4f);
                dmgRow.Add(repOneBtn);
                _assembledScroll.Add(dmgRow);
            }

            var fleet = _session.GetAllBattleFleetShips();
            for (int i = 0; i < fleet.Count; i++)
            {
                var unit = fleet[i];
                if (unit == null) continue;
                var def = PlayableShipCatalog.Get(unit.ShipCatalogId);
                int cp = HangarBattleFleetRules.ComputeShipCombatPower(unit);

                var card = new VisualElement();
                card.AddToClassList("fleet-unit-card");
                if (!unit.DeployedInSpaceFleet) card.AddToClassList("fleet-unit-card--standby");
                card.style.overflow = Overflow.Hidden;
                AttachCardFrame(card);

                var top = new VisualElement();
                top.AddToClassList("fleet-unit-top");

                var img = new Image { image = LoadPortrait(def) };
                img.AddToClassList("fleet-unit-portrait");
                top.Add(img);

                var meta = new VisualElement();
                meta.AddToClassList("fleet-unit-meta");
                string shipTitle = def != null ? T(def.NamePt, def.NameEn) : unit.ShipCatalogId;
                var titleLbl = new Label($"{unit.CustomCallsign} · {shipTitle} [Mk.{unit.UpgradeLevel}]");
                titleLbl.AddToClassList("fleet-unit-title");
                var statLbl = new Label(T(
                    $"Poder {cp:N0} · Ala: {HangarBattleFleetRules.GetWingLabelPt(unit.WingRole)} · Batalhas: {unit.BattlesSurvived}",
                    $"CP {cp:N0} · Wing: {HangarBattleFleetRules.GetWingLabelEn(unit.WingRole)} · Battles: {unit.BattlesSurvived}"));
                statLbl.AddToClassList("fleet-unit-stats");
                meta.Add(titleLbl);
                meta.Add(statLbl);
                top.Add(meta);
                card.Add(top);

                var ctrls = new VisualElement();
                ctrls.AddToClassList("fleet-unit-controls");
                string instId = unit.InstanceId;

                var depBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    if (_session == null) return;
                    var res = _session.ToggleHangarBattleFleetDeploy(instId);
                    if (_feedbackLbl != null) _feedbackLbl.text = TrCore(res.Message);
                    if (res.Ok) _onFleetMutated?.Invoke();
                    RefreshAll();
                });
                if (unit.DeployedInSpaceFleet)
                    CosmicUi.SetButtonIconAndText(depBtn, IconCheckPath, T("EM FROTA", "IN FLEET"), 12f, 4f);
                else
                    depBtn.text = T("RESERVA (EMBARCAR)", "STANDBY (DEPLOY)");
                depBtn.AddToClassList("fleet-ctrl-btn");
                if (unit.DeployedInSpaceFleet) depBtn.AddToClassList("fleet-ctrl-btn--deployed");
                ctrls.Add(depBtn);

                var wingBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    if (_session == null) return;
                    var res = _session.CycleHangarBattleFleetWing(instId);
                    if (_feedbackLbl != null) _feedbackLbl.text = TrCore(res.Message);
                    if (res.Ok) _onFleetMutated?.Invoke();
                    RefreshAll();
                })
                {
                    text = $"{T("ALA", "WING")}: {T(HangarBattleFleetRules.GetWingLabelPt(unit.WingRole), HangarBattleFleetRules.GetWingLabelEn(unit.WingRole))}"
                };
                wingBtn.AddToClassList("fleet-ctrl-btn");
                ctrls.Add(wingBtn);

                if (unit.UpgradeLevel < HangarBattleFleetRules.MaxUpgradeLevel && def != null)
                {
                    var upgCost = HangarBattleFleetRules.ComputeUpgradeCost(def, unit.UpgradeLevel);
                    var upgBtn = new Button(() =>
                    {
                        UIInputBlocker.SwallowPointer();
                        if (_session == null) return;
                        var res = _session.UpgradeHangarBattleFleetShip(instId);
                        if (_feedbackLbl != null) _feedbackLbl.text = TrCore(res.Message);
                        if (res.Ok) _onFleetMutated?.Invoke();
                        RefreshAll();
                    });
                    CosmicUi.SetButtonIconAndText(upgBtn, IconUpgradePath,
                        $"Mk.{unit.UpgradeLevel + 1} ({upgCost.Sovereigns:N0} SOB · {upgCost.Metals} {T("Met", "Met")} · {upgCost.Minerals} {T("Min", "Min")})", 12f, 4f);
                    upgBtn.AddToClassList("fleet-ctrl-btn");
                    upgBtn.AddToClassList("fleet-ctrl-btn--upgrade");
                    ctrls.Add(upgBtn);
                }

                var scrapBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    if (_session == null) return;
                    var res = _session.ScrapHangarBattleFleetShip(instId);
                    if (_feedbackLbl != null) _feedbackLbl.text = TrCore(res.Message);
                    if (res.Ok) _onFleetMutated?.Invoke();
                    RefreshAll();
                });
                CosmicUi.SetButtonIconAndText(scrapBtn, IconClosePath, T("DESMONTAR", "SCRAP"), 12f, 4f);
                scrapBtn.AddToClassList("fleet-ctrl-btn");
                scrapBtn.AddToClassList("fleet-ctrl-btn--scrap");
                ctrls.Add(scrapBtn);

                card.Add(ctrls);
                _assembledScroll.Add(card);
            }
        }

        private static Texture2D LoadPortrait(PlayableShipDefinition def)
        {
            if (def == null) return null;
            string path = !string.IsNullOrEmpty(def.PortraitResourcePath)
                ? def.PortraitResourcePath
                : "Textures/UI/SpaceCombat/Skills/skill_armada_solar_interceptor";
            var tex = LoadTex(path);
            if (tex != null) return tex;
            if (def.Faction == ShipFaction.ArchonArmada)
                return LoadTex("Textures/UI/Ships/Enemies/enemy_archon_cruiser")
                    ?? LoadTex("Textures/UI/Ships/Enemies/enemy_void_interceptor");
            return null;
        }
    }
}
