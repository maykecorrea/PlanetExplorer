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
    /// - Permite fabricar qualquer uma das 13 naves AAA do catálogo (6 Aliança ANU + 5 Armada Arconte + 2 Clássicas),
    ///   inspecionar suas 2 a 6 habilidades únicas, montar a Frota de Batalha (toggle EM FROTA / RESERVA,
    ///   Ala VANGUARDA/ESCOLTA/ARTILHARIA/SUPORTE, Evolução Mk.1→5, Desmontar ou Pilotar)
    ///   e decolar direto para o Espaço 3D com TODA a frota voando junto!
    /// </summary>
    public sealed class HangarFleetBuilderModalView : MonoBehaviour
    {
        private enum FilterTab { All = 0, AnuArmada = 1, ArchonArmada = 2, Classics = 3 }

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
        private Label _resSobLbl;
        private Label _resMetLbl;
        private Label _resMinLbl;
        private Label _resOrgLbl;
        private Label _fleetCapLbl;
        private Label _fleetPowerLbl;
        private Label _feedbackLbl;
        private Button _launchBtn;

        private readonly Dictionary<FilterTab, Button> _filterBtns = new Dictionary<FilterTab, Button>();
        private FilterTab _activeTab = FilterTab.All;
        private ScrollView _blueprintScroll;
        private ScrollView _assembledScroll;
        private bool _built;

        public bool IsOpen => _built && _backdrop != null && _backdrop.style.display == DisplayStyle.Flex;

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

            RefreshAll();
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            UIInputBlocker.RegisterPickArea(_backdrop);
            PlanetDiscover.Presentation.Audio.SfxBus.RaisePanel("hangar_fleet_builder", true);
        }

        public void Hide()
        {
            if (_backdrop != null)
            {
                UIInputBlocker.UnregisterPickArea(_backdrop);
                _backdrop.style.display = DisplayStyle.None;
            }
        }

        private void Update()
        {
            if (!IsOpen) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
                _onClose?.Invoke();
        }

        private void OnDestroy()
        {
            Hide();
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
                _standalonePs = ScriptableObject.CreateInstance<PanelSettings>();
                _standalonePs.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                _standalonePs.referenceResolution = new Vector2Int(1920, 1080);
                _standalonePs.sortingOrder = 520;
                _standaloneDoc.panelSettings = _standalonePs;
            }
            return _standaloneDoc != null ? _standaloneDoc.rootVisualElement : null;
        }

        private void EnsureBuilt()
        {
            if (_built && _backdrop != null && _backdrop.parent != null) return;
            var host = ResolveHostRoot();
            if (host == null) return;

            _backdrop = new VisualElement { name = "HangarFleetBuilderBackdrop", pickingMode = PickingMode.Position };
            _backdrop.AddToClassList("fleet-backdrop");
            var sheet = Resources.Load<StyleSheet>("UI/HangarFleetBuilder");
            if (sheet != null) _backdrop.styleSheets.Add(sheet);

            BuildTopBar();
            BuildBody();
            BuildFooter();

            host.Add(_backdrop);
            _built = true;
        }

        private void BuildTopBar()
        {
            var bar = new VisualElement();
            bar.AddToClassList("fleet-topbar");

            var brand = new VisualElement();
            brand.AddToClassList("fleet-brand-col");
            var kicker = new Label(LocalizationCatalog.T("ESTALEIRO DO HANGAR 360° · FROTA DE BATALHA", "HANGAR 360° SHIPYARD · BATTLE FLEET"));
            kicker.AddToClassList("fleet-kicker");
            var title = new Label(LocalizationCatalog.T("CONSTRUTOR DE ARMADA ESPACIAL", "COSMIC ARMADA BUILDER"));
            title.AddToClassList("fleet-title");
            brand.Add(kicker);
            brand.Add(title);
            bar.Add(brand);

            var res = new VisualElement();
            res.AddToClassList("fleet-res-strip");
            _resSobLbl = MakeResPill(res, "SOB: 0", true);
            _resMetLbl = MakeResPill(res, "MET: 0", false);
            _resMinLbl = MakeResPill(res, "MIN: 0", false);
            _resOrgLbl = MakeResPill(res, "ORG: 0", false);
            bar.Add(res);

            var nav = new VisualElement();
            nav.AddToClassList("fleet-nav-row");

            if (_onOpenShipSelect != null)
            {
                var btn3d = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    Hide();
                    _onOpenShipSelect?.Invoke();
                }) { text = LocalizationCatalog.T("SELECIONAR NAVE 3D", "3D AIRCRAFT SELECT") };
                btn3d.AddToClassList("fleet-nav-btn");
                nav.Add(btn3d);
            }

            if (_onOpenCosmicStory != null)
            {
                var btnStory = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    Hide();
                    _onOpenCosmicStory?.Invoke();
                }) { text = LocalizationCatalog.T("✦ MODO HISTÓRIA CÓSMICO", "✦ COSMIC STORY MODE") };
                btnStory.AddToClassList("fleet-nav-btn");
                btnStory.AddToClassList("fleet-nav-btn--story");
                nav.Add(btnStory);
            }

            var closeBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                _onClose?.Invoke();
            }) { text = LocalizationCatalog.T("✕ FECHAR [ESC]", "✕ CLOSE [ESC]") };
            closeBtn.AddToClassList("fleet-nav-btn");
            closeBtn.AddToClassList("fleet-nav-btn--close");
            nav.Add(closeBtn);

            bar.Add(nav);
            _backdrop.Add(bar);
        }

        private static Label MakeResPill(VisualElement parent, string txt, bool gold)
        {
            var l = new Label(txt);
            l.AddToClassList("fleet-res-pill");
            if (gold) l.AddToClassList("fleet-res-pill--gold");
            parent.Add(l);
            return l;
        }

        private void BuildBody()
        {
            var body = new VisualElement();
            body.AddToClassList("fleet-body");

            var allCatalog = PlayableShipCatalog.GetAll();
            int totalCatalog = allCatalog.Count;
            int anuCount = 0, archonCount = 0, classicCount = 0;
            for (int i = 0; i < allCatalog.Count; i++)
            {
                var d = allCatalog[i];
                bool classic = string.Equals(d.ShipId, PlayableShipCatalog.SovereignShipId, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(d.ShipId, PlayableShipCatalog.FalconShipId, StringComparison.OrdinalIgnoreCase);
                if (classic) classicCount++;
                else if (d.Faction == ShipFaction.ArchonArmada) archonCount++;
                else anuCount++;
            }

            // Coluna Esquerda: Catálogo de Fabricação
            var left = new VisualElement();
            left.AddToClassList("fleet-col-left");

            var lHdr = new VisualElement();
            lHdr.AddToClassList("fleet-sec-hdr");
            var lTitle = new Label(LocalizationCatalog.T($"PROJETOS DO ESTALEIRO ({totalCatalog} NAVES · 2–6 SKILLS)", $"SHIPYARD BLUEPRINTS ({totalCatalog} SHIPS · 2–6 SKILLS)"));
            lTitle.AddToClassList("fleet-sec-title");
            lHdr.Add(lTitle);
            left.Add(lHdr);

            var fRow = new VisualElement();
            fRow.AddToClassList("fleet-filter-row");
            AddFilterBtn(fRow, FilterTab.All, LocalizationCatalog.T($"TODAS ({totalCatalog})", $"ALL ({totalCatalog})"));
            AddFilterBtn(fRow, FilterTab.AnuArmada, LocalizationCatalog.T($"ALIANÇA ANU ({anuCount})", $"ANU ALLIANCE ({anuCount})"));
            AddFilterBtn(fRow, FilterTab.ArchonArmada, LocalizationCatalog.T($"ARMADA ARCONTE ({archonCount})", $"ARCHON ARMADA ({archonCount})"));
            AddFilterBtn(fRow, FilterTab.Classics, LocalizationCatalog.T($"CLÁSSICAS ({classicCount})", $"CLASSICS ({classicCount})"));
            left.Add(fRow);

            _blueprintScroll = new ScrollView(ScrollViewMode.Vertical);
            _blueprintScroll.AddToClassList("fleet-scroll");
            left.Add(_blueprintScroll);
            body.Add(left);

            // Coluna Direita: Frota de Batalha Montada
            var right = new VisualElement();
            right.AddToClassList("fleet-col-right");

            var rHdr = new VisualElement();
            rHdr.AddToClassList("fleet-sec-hdr");
            _fleetCapLbl = new Label("FROTA ATIVA: 0 / 6");
            _fleetCapLbl.AddToClassList("fleet-sec-title");
            _fleetPowerLbl = new Label("PODER TOTAL: 0");
            _fleetPowerLbl.AddToClassList("fleet-sec-sub");
            rHdr.Add(_fleetCapLbl);
            rHdr.Add(_fleetPowerLbl);
            right.Add(rHdr);

            var hint = new Label(LocalizationCatalog.T(
                "✦ Todas as naves marcadas como [EM FROTA ✓] decolam automaticamente com você no Espaço 3D e nas Batalhas de Times do Modo História Cósmico!",
                "✦ Every ship toggled [IN FLEET ✓] launches automatically alongside you in 3D Space and Cosmic Story Team Battles!"));
            hint.AddToClassList("fleet-hint-box");
            right.Add(hint);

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

            _feedbackLbl = new Label(LocalizationCatalog.T(
                "Construa novas naves ANU e Arconte, defina as Alas e decole com sua frota completa!",
                "Construct ANU & Archon vessels, assign Wings, and launch with your full battle fleet!"));
            _feedbackLbl.AddToClassList("fleet-feedback");
            footer.Add(_feedbackLbl);

            if (_onOpenCosmicStory != null)
            {
                var storyBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    Hide();
                    _onOpenCosmicStory?.Invoke();
                }) { text = LocalizationCatalog.T("✦ MODO HISTÓRIA CÓSMICO", "✦ COSMIC STORY MODE") };
                storyBtn.AddToClassList("fleet-launch-btn");
                storyBtn.AddToClassList("fleet-launch-btn--story");
                footer.Add(storyBtn);
            }

            _launchBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                Hide();
                _onLaunchSpaceFlight?.Invoke();
            }) { text = LocalizationCatalog.T("DECOLAR COM A FROTA", "LAUNCH WITH FLEET") };
            _launchBtn.AddToClassList("fleet-launch-btn");
            footer.Add(_launchBtn);

            _backdrop.Add(footer);
        }

        public void RefreshAll()
        {
            if (_session == null) return;
            bool en = GameSettingsManager.CurrentLanguage == GameLanguage.EN;

            if (_session.Hangar == null) return;
            HangarBattleFleetRules.EnsureInitialized(_session.Hangar);

            int metals = Math.Max(_session.ResourceMine?.Metals ?? 0, _session.Inventory?.GetCount("res_metals") ?? 0);
            int minerals = Math.Max(_session.ResourceMine?.Minerals ?? 0, _session.Inventory?.GetCount("res_minerals") ?? 0);
            int organic = Math.Max(_session.ResourceMine?.OrganicMatter ?? 0, _session.Inventory?.GetCount("res_organic") ?? 0);

            _resSobLbl.text = $"SOB: {_session.Inventory?.Gold ?? 0:N0}";
            _resMetLbl.text = $"MET: {metals:N0}";
            _resMinLbl.text = $"MIN: {minerals:N0}";
            _resOrgLbl.text = $"ORG: {organic:N0}";

            foreach (var kv in _filterBtns)
                kv.Value.EnableInClassList("fleet-filter-btn--active", kv.Key == _activeTab);

            int deployed = HangarBattleFleetRules.CountDeployed(_session.Hangar);
            int maxDeploy = HangarBattleFleetRules.GetMaxDeployedFleetCapacity(_session.Hangar.HangarLevel);
            int totalOwned = _session.Hangar.BattleFleet.Count;
            int maxOwned = HangarBattleFleetRules.GetMaxTotalOwnedFleetCapacity(_session.Hangar.HangarLevel);
            int power = HangarBattleFleetRules.ComputeDeployedFleetCombatPower(_session.Hangar);

            _fleetCapLbl.text = en
                ? $"ACTIVE FLEET: {deployed}/{maxDeploy} (OWNED {totalOwned}/{maxOwned})"
                : $"FROTA ATIVA: {deployed}/{maxDeploy} (NO HANGAR {totalOwned}/{maxOwned})";
            _fleetPowerLbl.text = en ? $"FLEET POWER: {power:N0}" : $"PODER DA FROTA: {power:N0}";
            _launchBtn.text = en
                ? $"LAUNCH WITH FLEET ({deployed} SHIPS)"
                : $"DECOLAR COM A FROTA ({deployed} NAVES)";

            RebuildBlueprintsList(en);
            RebuildAssembledFleetList(en);
        }

        private void RebuildBlueprintsList(bool en)
        {
            _blueprintScroll.Clear();
            var all = PlayableShipCatalog.GetAll();
            for (int i = 0; i < all.Count; i++)
            {
                var def = all[i];
                bool isClassic = string.Equals(def.ShipId, PlayableShipCatalog.SovereignShipId, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(def.ShipId, PlayableShipCatalog.FalconShipId, StringComparison.OrdinalIgnoreCase);
                bool isArchon = def.Faction == ShipFaction.ArchonArmada;
                bool isNewAnu = def.Faction == ShipFaction.AnuAlliance && !isClassic;

                if (_activeTab == FilterTab.AnuArmada && !isNewAnu) continue;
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

                var portrait = new Image { image = LoadPortrait(def) };
                portrait.AddToClassList("fleet-bp-portrait");
                card.Add(portrait);

                var info = new VisualElement();
                info.AddToClassList("fleet-bp-info");

                var nameRow = new VisualElement();
                nameRow.AddToClassList("fleet-bp-name-row");
                var nLbl = new Label($"{def.Callsign} · {(en ? def.NameEn : def.NamePt)}");
                nLbl.AddToClassList("fleet-bp-name");
                var tLbl = new Label($"T{def.Tier} · {skills.Count} SKILLS");
                tLbl.AddToClassList("fleet-bp-tier");
                nameRow.Add(nLbl);
                nameRow.Add(tLbl);
                info.Add(nameRow);

                var roleLbl = new Label(en ? def.RoleTagEn : def.RoleTagPt);
                roleLbl.AddToClassList("fleet-bp-role");
                info.Add(roleLbl);

                string skillNames = "";
                for (int s = 0; s < skills.Count; s++)
                    skillNames += (s > 0 ? " · " : "") + $"[{skills[s].KeySlot}] {skills[s].GetName(en)}";
                var skLbl = new Label(skillNames);
                skLbl.AddToClassList("fleet-bp-skills");
                info.Add(skLbl);

                var costLbl = new Label(storyLocked
                    ? (en ? $"[LOCKED] Complete {def.RequiredCosmicStoryActLabelEn}" : $"[BLOQ.] Complete {def.RequiredCosmicStoryActLabelPt}")
                    : $"{cost.Sovereigns:N0} SOB · {cost.Metals} Met · {cost.Minerals} Min · {cost.Organic} Org");
                costLbl.AddToClassList("fleet-bp-cost");
                info.Add(costLbl);

                card.Add(info);

                var acts = new VisualElement();
                acts.AddToClassList("fleet-bp-actions");

                string shipId = def.ShipId;
                var buildBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    var res = _session.BuildHangarBattleFleetShip(shipId, deployImmediately: true);
                    _feedbackLbl.text = res.Message;
                    if (res.Ok) _onFleetMutated?.Invoke();
                    RefreshAll();
                });
                CosmicUi.SetButtonIconAndText(
                    buildBtn,
                    storyLocked ? "Textures/UI/Login/icon_login_lock" : "Textures/UI/SpaceCombat/Tutorial/icon_space_tut_settings_gear",
                    storyLocked ? (en ? "STORY LOCKED" : "MODO HISTÓRIA") : (en ? "BUILD FOR FLEET" : "CONSTRUIR P/ FROTA"),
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
                        var res = _session.SelectPilotShip(shipId);
                        _feedbackLbl.text = res.Message;
                        if (res.Ok) _onFleetMutated?.Invoke();
                        RefreshAll();
                    });
                    if (isActivePilot)
                    {
                        pilotBtn.text = en ? "★ PILOTING NOW" : "★ PILOTANDO";
                    }
                    else
                    {
                        CosmicUi.SetButtonIconAndText(
                            pilotBtn,
                            "Textures/UI/SpaceCombat/Tutorial/icon_space_tut_flight6dof",
                            en ? "SET FLAGSHIP" : "PILOTAR ESTA",
                            iconSizePx: 14f,
                            gapPx: 5f);
                    }
                    pilotBtn.AddToClassList("fleet-pilot-btn");
                    acts.Add(pilotBtn);
                }

                card.Add(acts);
                _blueprintScroll.Add(card);
            }
        }

        private void RebuildAssembledFleetList(bool en)
        {
            _assembledScroll.Clear();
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

                var top = new VisualElement();
                top.AddToClassList("fleet-unit-top");

                var img = new Image { image = LoadPortrait(def) };
                img.AddToClassList("fleet-unit-portrait");
                top.Add(img);

                var meta = new VisualElement();
                meta.AddToClassList("fleet-unit-meta");
                var titleLbl = new Label($"{unit.CustomCallsign} · {(en ? def.NameEn : def.NamePt)} [Mk.{unit.UpgradeLevel}]");
                titleLbl.AddToClassList("fleet-unit-title");
                var statLbl = new Label(en
                    ? $"CP {cp:N0} · Wing: {HangarBattleFleetRules.GetWingLabelEn(unit.WingRole)} · Battles: {unit.BattlesSurvived}"
                    : $"Poder {cp:N0} · Ala: {HangarBattleFleetRules.GetWingLabelPt(unit.WingRole)} · Batalhas: {unit.BattlesSurvived}");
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
                    var res = _session.ToggleHangarBattleFleetDeploy(instId);
                    _feedbackLbl.text = res.Message;
                    if (res.Ok) _onFleetMutated?.Invoke();
                    RefreshAll();
                })
                {
                    text = unit.DeployedInSpaceFleet
                        ? (en ? "IN FLEET ✓" : "EM FROTA ✓")
                        : (en ? "STANDBY (DEPLOY)" : "RESERVA (EMBARCAR)")
                };
                depBtn.AddToClassList("fleet-ctrl-btn");
                if (unit.DeployedInSpaceFleet) depBtn.AddToClassList("fleet-ctrl-btn--deployed");
                ctrls.Add(depBtn);

                var wingBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    var res = _session.CycleHangarBattleFleetWing(instId);
                    _feedbackLbl.text = res.Message;
                    if (res.Ok) _onFleetMutated?.Invoke();
                    RefreshAll();
                })
                {
                    text = $"ALA: {(en ? HangarBattleFleetRules.GetWingLabelEn(unit.WingRole) : HangarBattleFleetRules.GetWingLabelPt(unit.WingRole))}"
                };
                wingBtn.AddToClassList("fleet-ctrl-btn");
                ctrls.Add(wingBtn);

                if (unit.UpgradeLevel < HangarBattleFleetRules.MaxUpgradeLevel)
                {
                    var upgCost = HangarBattleFleetRules.ComputeUpgradeCost(def, unit.UpgradeLevel);
                    var upgBtn = new Button(() =>
                    {
                        UIInputBlocker.SwallowPointer();
                        var res = _session.UpgradeHangarBattleFleetShip(instId);
                        _feedbackLbl.text = res.Message;
                        if (res.Ok) _onFleetMutated?.Invoke();
                        RefreshAll();
                    })
                    {
                        text = $"↑ Mk.{unit.UpgradeLevel + 1} ({upgCost.Sovereigns} SOB)"
                    };
                    upgBtn.AddToClassList("fleet-ctrl-btn");
                    upgBtn.AddToClassList("fleet-ctrl-btn--upgrade");
                    ctrls.Add(upgBtn);
                }

                var scrapBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    var res = _session.ScrapHangarBattleFleetShip(instId);
                    _feedbackLbl.text = res.Message;
                    if (res.Ok) _onFleetMutated?.Invoke();
                    RefreshAll();
                }) { text = en ? "SCRAP" : "DESMONTAR" };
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
            if (PortraitCache.TryGetValue(path, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(path);
            PortraitCache[path] = tex;
            return tex;
        }
    }
}
