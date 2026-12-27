using System;
using System.Collections.Generic;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI.PlanetaryConquest
{
    public enum ConquestCommandModalTab
    {
        BaseUpgrades = 0,
        GroundClasses = 1,
        MonstersAndShips = 2,
        ArchonIntel = 3,
        TechTreeAndBases = 4
    }

    /// <summary>
    /// Modal AAA Interativo em Partida da Conquista Planetaria (UI Toolkit, sortingOrder 430):
    /// - 5 Abas: BaseUpgrades (Nv.1->5 com pips e deltas), GroundClasses (35 unidades + filtros + busca + +1/+5),
    ///   MonstersAndShips (9 Monstros + 9 Naves + 3 Coletores), TechTreeAndBases (grafo Tier 1->5, Wave Presets,
    ///   economia/min e Construir Agora via Ghost Placement 3D), ArchonIntel (6 Generais + Desafiar Base Arconde).
    /// - Strip de Fila Global de Producao ao vivo no rodape interno (clique cancela com reembolso 100%).
    /// - Zero glifos Unicode de icone: 100% icones PNG transparentes reais em PlanetaryConquest/Icons/.
    /// </summary>
    public sealed class PlanetaryConquestBaseUpgradeModalView : MonoBehaviour
    {
        public const string StylesheetPath = "UI/PlanetaryConquestModals";
        public const string IconsBasePath = "Textures/UI/PlanetaryConquest/Icons/";

        public const string IconCrystal = IconsBasePath + "icon_pc_crystal";
        public const string IconMetal = IconsBasePath + "icon_pc_metal";
        public const string IconSupply = IconsBasePath + "icon_pc_supply";
        public const string IconWave = IconsBasePath + "icon_pc_wave";
        public const string IconUpgrade = IconsBasePath + "icon_pc_upgrade";
        public const string IconCheck = IconsBasePath + "icon_pc_check";
        public const string IconClose = IconsBasePath + "icon_pc_close";
        public const string IconStar = IconsBasePath + "icon_pc_star";
        public const string IconBuild = IconsBasePath + "icon_pc_build";
        public const string IconCancel = IconsBasePath + "icon_pc_cancel";
        public const string IconArmy = IconsBasePath + "icon_pc_army";
        public const string IconWorker = IconsBasePath + "icon_pc_worker";
        public const string IconTechTree = IconsBasePath + "icon_pc_tech_tree";
        public const string IconWarning = IconsBasePath + "icon_pc_warning";
        public const string IconArchonGate = IconsBasePath + "icon_pc_archon_gate";
        public const string IconAirUnit = IconsBasePath + "icon_pc_air_unit";

        public Action<string> OnRequestBuildStructure;
        public Action OnRequestVisitArchonBase;

        private UIDocument _document;
        private VisualElement _root;
        private SquadBattleSim _sim;
        private SquadFaction _human = SquadFaction.Expedition;
        private ConquestCommandModalTab _activeTab = ConquestCommandModalTab.BaseUpgrades;
        private string _classFilter = "ALL"; // ALL, ORDEM, EQUILIBRIO, CAOS, UNICOS, UNLOCKED
        private string _searchQuery = "";
        private bool _searchFocused;
        private string _feedbackBanner = "";
        private bool _feedbackIsWarning;
        private bool _isOpen;
        private float _refreshTimer;

        // Referencias ao vivo para evitar perda de foco ao digitar no campo de busca
        private Label _liveCrystalLbl, _liveMetalLbl, _liveSupplyLbl, _liveWaveLbl;
        private VisualElement _liveQueueList;
        private VisualElement _liveGridContainer;
        private ScrollView _mainScroll;

        public bool IsOpen => _isOpen;

        public static PlanetaryConquestBaseUpgradeModalView Create(Transform parent)
        {
            var go = new GameObject("PlanetaryConquestBaseUpgradeModalView");
            go.transform.SetParent(parent, false);
            return go.AddComponent<PlanetaryConquestBaseUpgradeModalView>();
        }

        public void Open(SquadBattleSim sim, SquadFaction human, ConquestCommandModalTab tab = ConquestCommandModalTab.BaseUpgrades)
        {
            _sim = sim;
            _human = human;
            _activeTab = tab;
            _isOpen = true;
            _searchFocused = false;
            _feedbackBanner = "";
            _feedbackIsWarning = false;
            EnsureDocument();
            RebuildUi();
            _root.style.display = DisplayStyle.Flex;
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            _searchFocused = false;
            if (_root != null)
                _root.style.display = DisplayStyle.None;
        }

        private void Update()
        {
            if (!_isOpen || _sim == null) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }
            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer <= 0f)
            {
                _refreshTimer = 0.75f;
                if (_searchFocused)
                    RefreshLiveChromeOnly();
                else
                    RebuildUi();
            }
        }

        private void EnsureDocument()
        {
            if (_document != null && _root != null) return;
            _document = gameObject.GetComponent<UIDocument>() ?? gameObject.AddComponent<UIDocument>();
            var ps = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            if (ps == null)
            {
                ps = ScriptableObject.CreateInstance<PanelSettings>();
                ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                ps.referenceResolution = new Vector2Int(1920, 1080);
                ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                ps.match = 0.5f;
            }
            _document.panelSettings = ps;
            _document.sortingOrder = 430;
            _root = _document.rootVisualElement;
            _root.AddToClassList("pd-cosmic-skip");
            var ss = Resources.Load<StyleSheet>(StylesheetPath);
            if (ss != null && !_root.styleSheets.Contains(ss))
                _root.styleSheets.Add(ss);
        }

        private void RefreshLiveChromeOnly()
        {
            if (_sim == null) return;
            var p = _sim.Player(_human);
            if (_liveCrystalLbl != null) _liveCrystalLbl.text = $"Cristais: {p.Minerals}";
            if (_liveMetalLbl != null) _liveMetalLbl.text = $"Metal: {p.Metals}";
            if (_liveSupplyLbl != null) _liveSupplyLbl.text = $"Suprimento: {p.SupplyUsed}/{p.SupplyCap}";
            if (_liveWaveLbl != null)
                _liveWaveLbl.text = $"Onda #{p.WaveConfig.WavesDispatched + 1} em {Mathf.CeilToInt(Mathf.Max(0f, p.WaveConfig.WaveTimer))}s";
            if (_liveQueueList != null)
                PopulateGlobalQueueChips(_liveQueueList);
        }

        private void RebuildUi()
        {
            if (_root == null || _sim == null) return;
            float savedScrollY = _mainScroll != null ? _mainScroll.scrollOffset.y : 0f;
            _root.Clear();
            SquadConquestCatalog.EnsureInitialized();

            var p = _sim.Player(_human);

            var overlay = new VisualElement();
            overlay.AddToClassList("pc-overlay-root");
            _root.Add(overlay);

            var backdrop = new VisualElement();
            backdrop.AddToClassList("pc-war-room-backdrop");
            backdrop.pickingMode = PickingMode.Ignore;
            overlay.Add(backdrop);

            var shell = new VisualElement();
            shell.AddToClassList("pc-modal-shell");
            overlay.Add(shell);

            var frame = new VisualElement();
            frame.AddToClassList(_activeTab == ConquestCommandModalTab.ArchonIntel ? "pc-modal-frame-archon" : "pc-modal-frame-anu");
            frame.pickingMode = PickingMode.Ignore;
            shell.Add(frame);

            // Header + Resources (100% PNG icons)
            var header = new VisualElement();
            header.AddToClassList("pc-header-bar");
            shell.Add(header);

            var hLeft = new VisualElement();
            hLeft.AddToClassList("pc-header-left");
            header.Add(hLeft);

            var kickerRow = new VisualElement();
            kickerRow.AddToClassList("pc-kicker-row");
            AddPngIcon(kickerRow, IconStar, 14f);
            var kicker = new Label("CENTRAL TÁTICA DA BASE ANU | STARCRAFT + LOL + WARCRAFT");
            kicker.AddToClassList("pc-kicker-text");
            kickerRow.Add(kicker);
            AddPngIcon(kickerRow, IconStar, 14f);
            hLeft.Add(kickerRow);

            string planetTitle = string.IsNullOrEmpty(_sim.TargetPlanetName)
                ? "CONQUISTA PLANETÁRIA"
                : $"CONQUISTA DE {_sim.TargetPlanetName.ToUpperInvariant()}";
            var title = new Label(planetTitle);
            title.AddToClassList("pc-title");
            hLeft.Add(title);

            var resStrip = new VisualElement();
            resStrip.AddToClassList("pc-resources-strip");
            header.Add(resStrip);

            _liveCrystalLbl = AddResPillWithIcon(resStrip, IconCrystal, $"Cristais: {p.Minerals}", "pc-res-pill-row--crystal", "pc-res-pill-text--crystal");
            _liveMetalLbl = AddResPillWithIcon(resStrip, IconMetal, $"Metal: {p.Metals}", "pc-res-pill-row--metal", "pc-res-pill-text--metal");
            _liveSupplyLbl = AddResPillWithIcon(resStrip, IconSupply, $"Suprimento: {p.SupplyUsed}/{p.SupplyCap}", "pc-res-pill-row--supply", "pc-res-pill-text--supply");
            _liveWaveLbl = AddResPillWithIcon(resStrip, IconWave, $"Onda #{p.WaveConfig.WavesDispatched + 1} em {Mathf.CeilToInt(Mathf.Max(0f, p.WaveConfig.WaveTimer))}s", "pc-res-pill-row--wave", null);

            var closeBtn = new Button(Close);
            closeBtn.AddToClassList("pc-close-btn");
            var closeIcon = CosmicUi.CreateInlineImageIcon(IconClose, 22f, "pc_close_icon");
            if (closeIcon != null) closeBtn.Add(closeIcon);
            else closeBtn.text = "X";
            resStrip.Add(closeBtn);

            // 5 Navigation Tabs + Lane Focus Bar
            var tabsRow = new VisualElement();
            tabsRow.AddToClassList("pc-tabs-row");
            shell.Add(tabsRow);

            var tabsGroup = new VisualElement();
            tabsGroup.AddToClassList("pc-tabs-group");
            tabsRow.Add(tabsGroup);

            AddTabBtn(tabsGroup, IconUpgrade, "UPGRADES (Nv.1->5)", ConquestCommandModalTab.BaseUpgrades);
            int totalGround = SquadConquestCatalog.AnuGroundClasses.Count + SquadConquestCatalog.AnuUniqueClasses.Count;
            AddTabBtn(tabsGroup, IconArmy, $"CLASSES ({totalGround})", ConquestCommandModalTab.GroundClasses);
            int totalMonShip = SquadConquestCatalog.AnuMonsters.Count + SquadConquestCatalog.AnuShips.Count + 3;
            AddTabBtn(tabsGroup, IconAirUnit, $"MONSTROS & NAVES ({totalMonShip})", ConquestCommandModalTab.MonstersAndShips);
            AddTabBtn(tabsGroup, IconTechTree, "ÁRVORE TECH & BASES", ConquestCommandModalTab.TechTreeAndBases, techStyle: true);
            AddTabBtn(tabsGroup, IconArchonGate, "ARCONDE & GENERAIS", ConquestCommandModalTab.ArchonIntel, archonStyle: true);

            var laneGroup = new VisualElement();
            laneGroup.AddToClassList("pc-tabs-group");
            tabsRow.Add(laneGroup);

            AddLaneBtn(laneGroup, "3 ROTAS", SquadLaneId.All);
            AddLaneBtn(laneGroup, "TOPO", SquadLaneId.Top);
            AddLaneBtn(laneGroup, "MEIO", SquadLaneId.Mid);
            AddLaneBtn(laneGroup, "BAIXO", SquadLaneId.Bot);

            if (!string.IsNullOrEmpty(_feedbackBanner))
            {
                var fb = new VisualElement();
                fb.AddToClassList("pc-status-banner");
                AddPngIcon(fb, _feedbackIsWarning ? IconWarning : IconCheck, 16f);
                var fbLbl = new Label(_feedbackBanner);
                fbLbl.style.marginLeft = 8;
                fbLbl.style.color = _feedbackIsWarning ? new Color(1f, 0.84f, 0.56f) : new Color(0.84f, 0.96f, 1f);
                fb.Add(fbLbl);
                shell.Add(fb);
            }

            _mainScroll = new ScrollView(ScrollViewMode.Vertical);
            _mainScroll.AddToClassList("pc-scroll");
            shell.Add(_mainScroll);

            switch (_activeTab)
            {
                case ConquestCommandModalTab.BaseUpgrades:
                    BuildBaseUpgradesTab(_mainScroll, p);
                    break;
                case ConquestCommandModalTab.GroundClasses:
                    BuildGroundClassesTab(_mainScroll, p);
                    break;
                case ConquestCommandModalTab.MonstersAndShips:
                    BuildMonstersAndShipsTab(_mainScroll, p);
                    break;
                case ConquestCommandModalTab.TechTreeAndBases:
                    BuildTechTreeAndBasesTab(_mainScroll, p);
                    break;
                case ConquestCommandModalTab.ArchonIntel:
                    BuildArchonIntelTab(_mainScroll);
                    break;
            }

            if (savedScrollY > 0.1f)
            {
                var scrollRef = _mainScroll;
                scrollRef.schedule.Execute(() => { scrollRef.scrollOffset = new Vector2(0f, savedScrollY); });
            }

            // Strip de Fila Global de Producao ao vivo no rodape interno (clique cancela com reembolso 100%)
            BuildGlobalQueueStrip(shell);
        }

        // ── ABA 1: UPGRADES DA BASE Nv.1 -> Nv.5 ────────────────────────────

        private void BuildBaseUpgradesTab(VisualElement parent, SquadPlayerState p)
        {
            var grid = new VisualElement();
            grid.AddToClassList("pc-grid-2");
            parent.Add(grid);

            var branches = new (SquadStructureBranch br, string buildingId, string title, string thumb, string summary)[]
            {
                (SquadStructureBranch.Citadel, SquadCatalog.MainOf(_human), "CIDADELA ANU (Bastião Central)",
                    "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_citadel",
                    "Eleva HP e Armadura da Cidadela e desbloqueia níveis mais altos para todas as outras estruturas."),
                (SquadStructureBranch.Tower, SquadCatalog.TowerOf(_human), "TORRES DE DEFESA (3 Rotas)",
                    "Textures/UI/PlanetaryConquest/Modules/icon_mod_tower_upgrade",
                    "Aumenta Dano, Alcance, Cadência de Tiro e ativa Dano em Área (Splash) a partir do Nv.3."),
                (SquadStructureBranch.GroundBarracks, SquadCatalog.BarracksOf(_human), "QUARTEL DAS 22 CLASSES + ÚNICOS",
                    "Textures/UI/PlanetaryConquest/Modules/icon_mod_barracks_classes",
                    "Desbloqueia Classes Arcanas de tiers mais altos + Heróis Únicos e fortalece as ondas terrenas."),
                (SquadStructureBranch.MonsterDen, _human == SquadFaction.Void ? SquadConquestCatalog.VoidMonsterPit : SquadConquestCatalog.ExpMonsterDen,
                    "SANTUÁRIO DE MONSTROS ANU",
                    "Textures/UI/PlanetaryConquest/Modules/icon_mod_monster_den",
                    "Desbloqueia criaturas poderosas para treino direto e escalação nas ondas automáticas."),
                (SquadStructureBranch.ShipHangar, _human == SquadFaction.Void ? SquadConquestCatalog.VoidShipyard : SquadConquestCatalog.ExpShipHangar,
                    "HANGAR ESTELAR (NAVES AÉREAS)",
                    "Textures/UI/PlanetaryConquest/Modules/icon_mod_ship_hangar",
                    "Desbloqueia Caças, Fragatas, Cruzadores e a Arca Planetária ANU para bombardeio aéreo."),
                (SquadStructureBranch.MineRefinery, _human == SquadFaction.Void ? SquadConquestCatalog.VoidMineExtractor : SquadConquestCatalog.ExpMineRefinery,
                    "REFINARIA & COLETORES WARCRAFT",
                    "Textures/UI/PlanetaryConquest/Modules/icon_mod_harvester_mine",
                    "Aumenta carga e velocidade dos Rovers Aranha, Hover Drones e Golens Coletores.")
            };

            foreach (var item in branches)
            {
                int lv = p.GetStructureLevel(item.br);
                bool max = lv >= SquadStructureUpgradeRules.MaxLevel;
                var upSpec = SquadStructureUpgradeRules.GetUpgradeSpec(p, item.br);
                var canRes = _sim.CanUpgradeStructure(_human, item.br);
                bool hasBuilding = SquadStructureUpgradeRules.HasBuildingOfBranch(_sim, _human, item.br);

                var card = new VisualElement();
                card.AddToClassList("pc-card");
                card.AddToClassList("pc-card--upgrade");
                grid.Add(card);

                var tw = new VisualElement();
                tw.AddToClassList("pc-card-thumb-wrap");
                var img = new VisualElement();
                img.AddToClassList("pc-card-thumb");
                var tex = Resources.Load<Texture2D>(item.thumb);
                if (tex != null) img.style.backgroundImage = new StyleBackground(tex);
                tw.Add(img);
                card.Add(tw);

                var body = new VisualElement();
                body.AddToClassList("pc-card-body");
                card.Add(body);

                var lbl = new Label($"{item.title}  [Nv.{lv}/{SquadStructureUpgradeRules.MaxLevel}]");
                lbl.AddToClassList("pc-card-title");
                body.Add(lbl);

                var pips = new VisualElement();
                pips.AddToClassList("pc-pips-row");
                for (int i = 1; i <= SquadStructureUpgradeRules.MaxLevel; i++)
                {
                    var pip = new VisualElement();
                    pip.AddToClassList("pc-pip");
                    if (i <= lv) pip.AddToClassList("pc-pip--filled");
                    pips.Add(pip);
                }
                body.Add(pips);

                var desc = new Label(item.summary);
                desc.AddToClassList("pc-card-desc");
                body.Add(desc);

                // Delta antes -> depois
                var deltaBox = new VisualElement();
                deltaBox.AddToClassList("pc-delta-box");
                var curLbl = new Label("Atual: " + FormatBranchStats(item.br, lv));
                curLbl.AddToClassList("pc-delta-label");
                deltaBox.Add(curLbl);
                if (!max)
                {
                    var nextLbl = new Label($"Nv.{lv + 1}: {FormatBranchStats(item.br, lv + 1)}  |  {upSpec.UnlockSummaryPt}");
                    nextLbl.AddToClassList("pc-delta-label");
                    nextLbl.AddToClassList("pc-delta-label--next");
                    deltaBox.Add(nextLbl);
                }
                body.Add(deltaBox);

                // Custos com PNGs reais
                if (!max)
                {
                    var costRow = new VisualElement();
                    costRow.AddToClassList("pc-cost-row");
                    AddCostBadge(costRow, IconCrystal, $"{upSpec.CostMinerals}");
                    if (upSpec.CostMetals > 0) AddCostBadge(costRow, IconMetal, $"{upSpec.CostMetals}");
                    if (item.br != SquadStructureBranch.Citadel)
                        AddCostBadge(costRow, IconUpgrade, $"Cidadela Nv.{upSpec.RequiredCitadelLevel}+");
                    body.Add(costRow);
                }

                var actions = new VisualElement();
                actions.AddToClassList("pc-actions-row");
                actions.AddToClassList("pc-actions-row--wrap");
                body.Add(actions);

                var branchLocal = item.br;
                string btnIcon = max ? IconStar : IconUpgrade;
                string btnText = max ? "NÍVEL MÁXIMO ATINGIDO" : $"EVOLUIR Nv.{lv} -> Nv.{lv + 1}";
                var btn = new Button(() =>
                {
                    var res = _sim.TryUpgradeStructure(_human, branchLocal);
                    SetFeedback(res == SquadCommandResult.Ok
                        ? $"{item.title} evoluído para Nível {_sim.Player(_human).GetStructureLevel(branchLocal)}!"
                        : SquadCommandResultText.Pt(res), res != SquadCommandResult.Ok);
                    RebuildUi();
                });
                btn.AddToClassList("pc-btn");
                btn.AddToClassList(canRes == SquadCommandResult.Ok ? "pc-btn--gold" : "pc-btn--disabled");
                CosmicUi.SetButtonIconAndText(btn, btnIcon, btnText, 14f, 5f);
                btn.SetEnabled(canRes == SquadCommandResult.Ok);
                actions.Add(btn);

                // Botao "CONSTRUIR" quando aplicavel (sem estrutura construida ou sempre disponivel para Torres/Quartel/Silos)
                bool allowBuildBtn = !hasBuilding || item.br == SquadStructureBranch.Tower || item.br == SquadStructureBranch.GroundBarracks;
                if (allowBuildBtn && !string.IsNullOrEmpty(item.buildingId))
                {
                    string capturedBid = item.buildingId;
                    var buildBtn = new Button(() => RequestBuildStructure(capturedBid));
                    buildBtn.AddToClassList("pc-btn");
                    buildBtn.AddToClassList("pc-btn--cyan");
                    CosmicUi.SetButtonIconAndText(buildBtn, IconBuild, hasBuilding ? "CONSTRUIR +" : "CONSTRUIR", 14f, 5f);
                    actions.Add(buildBtn);
                }
            }
        }

        private static string FormatBranchStats(SquadStructureBranch br, int lv)
        {
            switch (br)
            {
                case SquadStructureBranch.Tower:
                    return $"Dano x{SquadStructureUpgradeRules.TowerDamageMultiplier(lv):0.00} | +{SquadStructureUpgradeRules.TowerRangeBonus(lv):0.#}m alc | Splash {SquadStructureUpgradeRules.TowerSplashRadius(lv):0.#}m";
                case SquadStructureBranch.MineRefinery:
                    return $"+{SquadStructureUpgradeRules.HarvesterCarryBonus(lv)} carga/viagem | Vel x{SquadStructureUpgradeRules.HarvesterSpeedMultiplier(lv):0.00}";
                case SquadStructureBranch.Citadel:
                    return $"HP x{SquadStructureUpgradeRules.BuildingHpMultiplier(lv):0.00} | +{SquadStructureUpgradeRules.BuildingArmorBonus(lv):0} Armadura | +{SquadStructureUpgradeRules.CitadelSupplyBonus(lv)} Supr.";
                default:
                    return $"Tropas +{(SquadStructureUpgradeRules.TroopWaveStatScale(lv) - 1f) * 100f:0}% HP/Dano | Tier {lv}";
            }
        }

        // ── ABA 2: 22 CLASSES ARCANAS + 13 HEROIS UNICOS ────────────────────

        private void BuildGroundClassesTab(VisualElement parent, SquadPlayerState p)
        {
            var toolbar = new VisualElement();
            toolbar.AddToClassList("pc-filter-toolbar");
            parent.Add(toolbar);

            var filterRow = new VisualElement();
            filterRow.AddToClassList("pc-filter-row");
            filterRow.style.marginBottom = 0;
            toolbar.Add(filterRow);

            AddFilterBtn(filterRow, "TODAS (35)", "ALL");
            AddFilterBtn(filterRow, "ORDEM", "ORDEM");
            AddFilterBtn(filterRow, "EQUILÍBRIO", "EQUILIBRIO");
            AddFilterBtn(filterRow, "CAOS", "CAOS");
            AddFilterBtn(filterRow, "ÚNICOS (13)", "UNICOS");
            AddFilterBtn(filterRow, "DESBLOQUEADAS", "UNLOCKED");

            // TextField busca por nome (nao perde foco durante digitacao!)
            var searchWrap = new VisualElement();
            searchWrap.AddToClassList("pc-search-wrap");
            var searchLbl = new Label("BUSCAR:");
            searchLbl.AddToClassList("pc-search-label");
            searchWrap.Add(searchLbl);
            var searchField = new TextField { value = _searchQuery };
            searchField.AddToClassList("pc-search-field");
            searchField.RegisterCallback<FocusInEvent>(_ => _searchFocused = true);
            searchField.RegisterCallback<FocusOutEvent>(_ => _searchFocused = false);
            searchField.RegisterValueChangedCallback(evt =>
            {
                _searchQuery = evt.newValue ?? "";
                if (_liveGridContainer != null)
                    PopulateGroundClassesGrid(_liveGridContainer, _sim.Player(_human));
            });
            searchWrap.Add(searchField);
            toolbar.Add(searchWrap);

            _liveGridContainer = new VisualElement();
            _liveGridContainer.AddToClassList("pc-grid-3");
            parent.Add(_liveGridContainer);
            PopulateGroundClassesGrid(_liveGridContainer, p);
        }

        private void PopulateGroundClassesGrid(VisualElement grid, SquadPlayerState p)
        {
            grid.Clear();
            int barracksLv = p.GetStructureLevel(SquadStructureBranch.GroundBarracks);
            var barracks = FindPlayerBuilding(SquadStructureBranch.GroundBarracks);
            string q = (_searchQuery ?? "").Trim().ToUpperInvariant();

            var list = new List<SquadUnitDef>();
            if (_classFilter != "UNICOS")
            {
                foreach (var u in SquadConquestCatalog.AnuGroundClasses)
                {
                    if (_classFilter == "ALL" || _classFilter == "UNLOCKED" || MatchesAlignment(u, _classFilter))
                        list.Add(u);
                }
            }
            if (_classFilter == "ALL" || _classFilter == "UNICOS" || _classFilter == "UNLOCKED")
            {
                list.AddRange(SquadConquestCatalog.AnuUniqueClasses);
            }

            int shown = 0;
            foreach (var u in list)
            {
                if (_classFilter == "UNLOCKED" && barracksLv < u.RequiredStructureLevel) continue;
                if (!string.IsNullOrEmpty(q) && !(u.NamePt ?? "").ToUpperInvariant().Contains(q) && !(u.DescriptionPt ?? "").ToUpperInvariant().Contains(q))
                    continue;
                BuildTroopCard(grid, u, barracks, SquadStructureBranch.GroundBarracks, barracksLv, p.WaveConfig.GroundLineup);
                shown++;
            }

            if (shown == 0)
            {
                var empty = new Label("Nenhuma classe encontrada para o filtro/busca atual.");
                empty.AddToClassList("pc-card-desc");
                grid.Add(empty);
            }
        }

        private static bool MatchesAlignment(SquadUnitDef u, string filter)
        {
            string d = (u.DescriptionPt ?? "").ToUpperInvariant();
            if (filter == "ORDEM") return d.Contains("ORDEM");
            if (filter == "EQUILIBRIO") return d.Contains("EQUILÍBRIO") || d.Contains("EQUILIBRIO");
            if (filter == "CAOS") return d.Contains("CAOS");
            return true;
        }

        // ── ABA 3: MONSTROS, NAVES AEREAS & COLETORES WARCRAFT ──────────────

        private void BuildMonstersAndShipsTab(VisualElement parent, SquadPlayerState p)
        {
            var monHead = new Label($"SANTUÁRIO DE MONSTROS ANU ({SquadConquestCatalog.AnuMonsters.Count} CRIATURAS COM SKILLS REAIS)");
            monHead.AddToClassList("pc-section-heading");
            parent.Add(monHead);

            int monLv = p.GetStructureLevel(SquadStructureBranch.MonsterDen);
            var monDen = FindPlayerBuilding(SquadStructureBranch.MonsterDen);
            var monGrid = new VisualElement();
            monGrid.AddToClassList("pc-grid-3");
            parent.Add(monGrid);
            foreach (var m in SquadConquestCatalog.AnuMonsters)
                BuildTroopCard(monGrid, m, monDen, SquadStructureBranch.MonsterDen, monLv, p.WaveConfig.MonsterLineup);

            var shipHead = new Label($"HANGAR ESTELAR ANU ({SquadConquestCatalog.AnuShips.Count} NAVES AÉREAS | SOBREVOAM OBSTÁCULOS)");
            shipHead.AddToClassList("pc-section-heading");
            parent.Add(shipHead);

            int shipLv = p.GetStructureLevel(SquadStructureBranch.ShipHangar);
            var hangar = FindPlayerBuilding(SquadStructureBranch.ShipHangar);
            var shipGrid = new VisualElement();
            shipGrid.AddToClassList("pc-grid-3");
            parent.Add(shipGrid);
            foreach (var s in SquadConquestCatalog.AnuShips)
                BuildTroopCard(shipGrid, s, hangar, SquadStructureBranch.ShipHangar, shipLv, p.WaveConfig.ShipLineup);

            var workHead = new Label("COLETORES WARCRAFT (ROVER ARANHA | HOVER DRONE | GOLEM INDÍGENA)");
            workHead.AddToClassList("pc-section-heading");
            parent.Add(workHead);

            var main = FindPlayerBuilding(SquadStructureBranch.Citadel);
            int refLv = p.GetStructureLevel(SquadStructureBranch.MineRefinery);
            var wGrid = new VisualElement();
            wGrid.AddToClassList("pc-grid-3");
            parent.Add(wGrid);
            var workerIds = new[] { SquadCatalog.ExpWorker, SquadConquestCatalog.ExpWorkerDrone, SquadConquestCatalog.ExpWorkerGolem };
            foreach (var wid in workerIds)
            {
                var wd = SquadCatalog.Unit(wid);
                if (wd != null) BuildTroopCard(wGrid, wd, main, SquadStructureBranch.Citadel, refLv, null);
            }
        }

        private void BuildTroopCard(
            VisualElement parent,
            SquadUnitDef u,
            SquadEntity spawner,
            SquadStructureBranch spawnerBranch,
            int structureLv,
            List<string> waveLineup)
        {
            var card = new VisualElement();
            card.AddToClassList("pc-card");
            card.AddToClassList("pc-card--troop");
            parent.Add(card);

            var top = new VisualElement();
            top.style.flexDirection = FlexDirection.Row;
            card.Add(top);

            var tw = new VisualElement();
            tw.AddToClassList("pc-card-thumb-wrap");
            tw.AddToClassList("pc-card-thumb-wrap--sm");
            var img = new VisualElement();
            img.AddToClassList("pc-card-thumb");
            var tex = !string.IsNullOrEmpty(u.PortraitPath) ? Resources.Load<Texture2D>(u.PortraitPath) : null;
            if (tex != null) img.style.backgroundImage = new StyleBackground(tex);
            tw.Add(img);
            top.Add(tw);

            var info = new VisualElement();
            info.AddToClassList("pc-card-body");
            top.Add(info);

            var titleRow = new VisualElement();
            titleRow.AddToClassList("pc-card-title-row");
            var nameLbl = new Label(u.NamePt);
            nameLbl.AddToClassList("pc-card-title");
            titleRow.Add(nameLbl);
            if (u.IsFlying)
            {
                var airTag = new VisualElement();
                airTag.AddToClassList("pc-tag-air");
                AddPngIcon(airTag, IconAirUnit, 12f);
                var airTxt = new Label("AÉREA");
                airTxt.AddToClassList("pc-tag-air-text");
                airTag.Add(airTxt);
                titleRow.Add(airTag);
            }
            info.Add(titleRow);

            var meta = new Label($"HP {u.MaxHp:0} | DMG {u.Damage} | Alc {u.AttackRange:0.#}m | Nv.{u.RequiredStructureLevel}+");
            meta.AddToClassList("pc-card-meta");
            info.Add(meta);

            var costRow = new VisualElement();
            costRow.AddToClassList("pc-cost-row");
            AddCostBadge(costRow, IconCrystal, $"{u.CostMinerals}");
            if (u.CostMetals > 0) AddCostBadge(costRow, IconMetal, $"{u.CostMetals}");
            AddCostBadge(costRow, IconSupply, $"{u.Supply}");
            info.Add(costRow);

            // Contra-ataque / Armadura via SquadTechTreeAndCounterRules
            var counter = new Label(
                $"{SquadTechTreeAndCounterRules.AttackCounterSummaryPt(u.AttackType)} | {SquadTechTreeAndCounterRules.ArmorStrengthSummaryPt(u.ArmorType)}");
            counter.AddToClassList("pc-counter-line");
            card.Add(counter);

            var desc = new Label(u.DescriptionPt);
            desc.AddToClassList("pc-card-desc");
            card.Add(desc);

            if (u.UnitAbilities != null && u.UnitAbilities.Length > 0)
            {
                var skRow = new VisualElement();
                skRow.AddToClassList("pc-skills-row");
                foreach (var ab in u.UnitAbilities)
                {
                    var chip = new VisualElement();
                    chip.AddToClassList("pc-skill-chip-row");
                    AddPngIcon(chip, IconStar, 11f);
                    var chipTxt = new Label(ab.NamePt);
                    chipTxt.AddToClassList("pc-skill-chip-text");
                    chip.Add(chipTxt);
                    skRow.Add(chip);
                }
                card.Add(skRow);
            }

            bool unlocked = structureLv >= u.RequiredStructureLevel;
            var actRow = new VisualElement();
            actRow.AddToClassList("pc-actions-row");
            actRow.AddToClassList("pc-actions-row--wrap");
            card.Add(actRow);

            var uidLocal = u.Id;
            var canTrain = spawner != null ? _sim.CanTrain(spawner, uidLocal) : SquadCommandResult.MissingRequirement;

            var train1Btn = new Button(() => TrainBatch(spawner, spawnerBranch, uidLocal, u.NamePt, 1));
            train1Btn.AddToClassList("pc-btn");
            train1Btn.AddToClassList("pc-btn--batch");
            train1Btn.AddToClassList(canTrain == SquadCommandResult.Ok ? "pc-btn--cyan" : "pc-btn--disabled");
            train1Btn.text = !unlocked ? $"Nv.{u.RequiredStructureLevel}+" : "+1";
            train1Btn.SetEnabled(canTrain == SquadCommandResult.Ok);
            actRow.Add(train1Btn);

            var train5Btn = new Button(() => TrainBatch(spawner, spawnerBranch, uidLocal, u.NamePt, 5));
            train5Btn.AddToClassList("pc-btn");
            train5Btn.AddToClassList("pc-btn--batch");
            train5Btn.AddToClassList(canTrain == SquadCommandResult.Ok ? "pc-btn--gold" : "pc-btn--disabled");
            train5Btn.text = "+5";
            train5Btn.SetEnabled(canTrain == SquadCommandResult.Ok);
            actRow.Add(train5Btn);

            if (waveLineup != null)
            {
                bool inWave = waveLineup.Contains(uidLocal);
                var waveBtn = new Button(() =>
                {
                    if (waveLineup.Contains(uidLocal))
                    {
                        if (waveLineup.Count > 1) waveLineup.Remove(uidLocal);
                        SetFeedback($"{u.NamePt} removido da escalação automática de ondas.", false);
                    }
                    else
                    {
                        waveLineup.Add(uidLocal);
                        SetFeedback($"{u.NamePt} ativado nas ondas automáticas das 3 rotas!", false);
                    }
                    RebuildUi();
                });
                waveBtn.AddToClassList("pc-btn");
                waveBtn.AddToClassList(!unlocked ? "pc-btn--disabled" : (inWave ? "pc-btn--emerald" : "pc-btn--gold"));
                CosmicUi.SetButtonIconAndText(waveBtn, inWave ? IconCheck : IconWave, inWave ? "AUTO" : "+ AUTO", 12f, 4f);
                waveBtn.SetEnabled(unlocked);
                actRow.Add(waveBtn);
            }
        }

        private void TrainBatch(SquadEntity fallbackSpawner, SquadStructureBranch branch, string unitId, string unitName, int count)
        {
            int queued = 0;
            SquadCommandResult lastErr = SquadCommandResult.Ok;
            for (int i = 0; i < count; i++)
            {
                var spawner = FindBestProductionBuilding(branch) ?? fallbackSpawner;
                if (spawner == null)
                {
                    lastErr = SquadCommandResult.MissingRequirement;
                    break;
                }
                var res = _sim.TryTrain(spawner, unitId);
                if (res == SquadCommandResult.Ok) queued++;
                else
                {
                    lastErr = res;
                    break;
                }
            }
            if (queued > 0)
                SetFeedback($"{queued}x {unitName} adicionado à fila global de produção!", false);
            else
                SetFeedback(SquadCommandResultText.Pt(lastErr), true);
            RebuildUi();
        }

        // ── ABA 4: TECH TREE TIER 1->5, BASES, PRESETS & ECONOMIA/MIN ────────

        private void BuildTechTreeAndBasesTab(VisualElement parent, SquadPlayerState p)
        {
            // 1) Painel de Economia/min via ComputeEconomy
            var econHead = new Label("ECONOMIA & TELEMETRIA EM TEMPO REAL");
            econHead.AddToClassList("pc-section-heading");
            parent.Add(econHead);

            var econ = SquadTechTreeAndCounterRules.ComputeEconomy(_sim, _human);
            var econGrid = new VisualElement();
            econGrid.AddToClassList("pc-econ-grid");
            parent.Add(econGrid);

            AddEconCard(econGrid, IconCrystal, $"{econ.MineralsPerMin}/min", "CRISTAIS ESTIM.", false);
            AddEconCard(econGrid, IconMetal, $"{econ.MetalsPerMin}/min", "METAL ESTIM.", false);
            AddEconCard(econGrid, IconWorker, $"{econ.ActiveMiners}", "COLETORES ATIVOS", false);
            AddEconCard(econGrid, econ.IdleWorkers > 0 ? IconWarning : IconWorker, $"{econ.IdleWorkers}", "OCIOSOS [.]", econ.IdleWorkers > 0);
            AddEconCard(econGrid, IconArmy, $"{econ.TotalArmyUnits}", "UNIDADES COMBATE", false);
            AddEconCard(econGrid, IconStar, $"{econ.HeroCount}", "CAMPEÕES ATIVOS", false);

            // 2) Selecao dos 5 Wave Presets
            var presetHead = new Label("PRESETS DE COMPOSIÇÃO DE ONDA (ESTILO LOL/SC2)");
            presetHead.AddToClassList("pc-section-heading");
            parent.Add(presetHead);

            var presetRow = new VisualElement();
            presetRow.AddToClassList("pc-preset-row");
            parent.Add(presetRow);

            var presets = new[]
            {
                SquadWavePreset.Balanced,
                SquadWavePreset.Rush,
                SquadWavePreset.Siege,
                SquadWavePreset.AirSuperiority,
                SquadWavePreset.HeroEscort
            };
            foreach (var preset in presets)
            {
                var captured = preset;
                bool active = p.WaveConfig.Preset == preset;
                var b = new Button(() =>
                {
                    SquadTechTreeAndCounterRules.ApplyWavePreset(_sim, _human, captured);
                    SetFeedback($"Preset de onda alterado para: {SquadTechTreeAndCounterRules.WavePresetLabelPt(captured)}.", false);
                    RebuildUi();
                });
                b.AddToClassList("pc-preset-btn");
                if (active) b.AddToClassList("pc-preset-btn--active");
                string pIcon = preset == SquadWavePreset.AirSuperiority ? IconAirUnit
                    : preset == SquadWavePreset.HeroEscort ? IconStar
                    : preset == SquadWavePreset.Siege ? IconUpgrade
                    : preset == SquadWavePreset.Rush ? IconWave
                    : IconArmy;
                CosmicUi.SetButtonIconAndText(b, pIcon, SquadTechTreeAndCounterRules.WavePresetLabelPt(preset), 14f, 6f);
                presetRow.Add(b);
            }

            // 3) Grafo visual Tier 1 -> 5 via SquadTechTreeAndCounterRules.BuildTechTree
            var techHead = new Label("ÁRVORE TECNOLÓGICA ANU (TIER 1 -> TIER 5)");
            techHead.AddToClassList("pc-section-heading");
            parent.Add(techHead);

            var nodes = SquadTechTreeAndCounterRules.BuildTechTree(_sim, _human);
            var board = new VisualElement();
            board.AddToClassList("pc-tech-board");
            parent.Add(board);

            for (int tier = 1; tier <= 5; tier++)
            {
                var col = new VisualElement();
                col.AddToClassList("pc-tech-col");
                var ch = new Label($"TIER {tier}");
                ch.AddToClassList("pc-tech-col-header");
                col.Add(ch);

                int countInTier = 0;
                if (nodes != null)
                {
                    foreach (var node in nodes)
                    {
                        if (node == null || node.Tier != tier) continue;
                        countInTier++;
                        var card = new VisualElement();
                        card.AddToClassList("pc-tech-node");
                        string stateClass = node.IsCompleted ? "pc-tech-node--completed"
                            : node.IsBuilding ? "pc-tech-node--building"
                            : node.IsUnlocked ? "pc-tech-node--unlocked"
                            : "pc-tech-node--locked";
                        card.AddToClassList(stateClass);

                        var top = new VisualElement();
                        top.AddToClassList("pc-tech-node-top");
                        var nm = new Label(node.NamePt);
                        nm.AddToClassList("pc-tech-node-name");
                        top.Add(nm);
                        string stIcon = node.IsCompleted ? IconCheck : node.IsBuilding ? IconBuild : node.IsUnlocked ? IconUpgrade : IconWarning;
                        AddPngIcon(top, stIcon, 14f);
                        card.Add(top);

                        var meta = new Label($"{node.BranchNamePt} | Nv.{node.Level}/{node.MaxLevel}");
                        meta.AddToClassList("pc-tech-node-meta");
                        card.Add(meta);

                        if (!string.IsNullOrEmpty(node.RequiresTextPt) && !node.IsCompleted)
                        {
                            var req = new Label($"Req: {node.RequiresTextPt}");
                            req.AddToClassList("pc-tech-node-req");
                            card.Add(req);
                        }
                        col.Add(card);
                    }
                }
                if (countInTier == 0)
                {
                    var empty = new Label("Sem nós neste Tier");
                    empty.AddToClassList("pc-tech-node-meta");
                    col.Add(empty);
                }
                board.Add(col);
            }

            // 4) Cards de Construcao Rapida ("CONSTRUIR AGORA" -> fecha modal e inicia Ghost Placement 3D!)
            var buildHead = new Label("CONSTRUÇÃO RÁPIDA DE ESTRUTURAS (ENTRA NO MODO GHOST PLACEMENT 3D)");
            buildHead.AddToClassList("pc-section-heading");
            parent.Add(buildHead);

            var buildGrid = new VisualElement();
            buildGrid.AddToClassList("pc-build-grid");
            parent.Add(buildGrid);

            foreach (var bid in SquadCatalog.BuildMenuOf(_human))
            {
                var def = SquadCatalog.Building(bid);
                if (def == null) continue;
                bool hasReq = string.IsNullOrEmpty(def.RequiresBuilding) || _sim.HasCompleted(_human, def.RequiresBuilding);
                bool canAfford = p.Minerals >= def.CostMinerals && p.Metals >= def.CostMetals;

                var card = new VisualElement();
                card.AddToClassList("pc-build-card");

                var nm = new Label(def.NamePt);
                nm.AddToClassList("pc-card-title");
                card.Add(nm);

                var desc = new Label(def.DescriptionPt);
                desc.AddToClassList("pc-card-desc");
                card.Add(desc);

                var costRow = new VisualElement();
                costRow.AddToClassList("pc-cost-row");
                AddCostBadge(costRow, IconCrystal, $"{def.CostMinerals}");
                if (def.CostMetals > 0) AddCostBadge(costRow, IconMetal, $"{def.CostMetals}");
                if (def.SupplyProvided > 0) AddCostBadge(costRow, IconSupply, $"+{def.SupplyProvided}");
                AddCostBadge(costRow, IconBuild, $"{def.FootprintTiles}x{def.FootprintTiles}");
                card.Add(costRow);

                if (!hasReq)
                {
                    var reqDef = SquadCatalog.Building(def.RequiresBuilding);
                    var reqLbl = new Label($"Requer: {reqDef?.NamePt ?? def.RequiresBuilding}");
                    reqLbl.AddToClassList("pc-tech-node-req");
                    card.Add(reqLbl);
                }

                string capturedBid = def.Id;
                var bNow = new Button(() => RequestBuildStructure(capturedBid));
                bNow.AddToClassList("pc-btn");
                bNow.style.marginTop = 8;
                bNow.AddToClassList(hasReq && canAfford ? "pc-btn--emerald" : "pc-btn--disabled");
                CosmicUi.SetButtonIconAndText(bNow, IconBuild, "CONSTRUIR AGORA", 14f, 6f);
                bNow.SetEnabled(hasReq);
                card.Add(bNow);

                buildGrid.Add(card);
            }
        }

        private void RequestBuildStructure(string buildingId)
        {
            if (string.IsNullOrEmpty(buildingId)) return;
            Close();
            OnRequestBuildStructure?.Invoke(buildingId);
        }

        // ── ABA 5: BASE ARCONDE & 6 GENERAIS ESPECIAIS ──────────────────────

        private void BuildArchonIntelTab(VisualElement parent)
        {
            var enemy = _human == SquadFaction.Expedition ? SquadFaction.Void : SquadFaction.Expedition;
            var ep = _sim.Player(enemy);

            SquadEntity citadel = null;
            int enemyTowers = 0;
            foreach (var e in _sim.Entities)
            {
                if (!e.Alive || e.Faction != enemy || !e.IsBuilding) continue;
                if (e.Building.IsMain) citadel = e;
                if (e.Building.StructureBranch == SquadStructureBranch.Tower) enemyTowers++;
            }

            var headerRow = new VisualElement();
            headerRow.AddToClassList("pc-archon-header-row");
            parent.Add(headerRow);

            string citStatus = citadel != null
                ? $"CIDADELA CATEDRAL ARCONDE: {Mathf.CeilToInt(citadel.Hp)}/{Mathf.CeilToInt(citadel.MaxHp)} HP (Nv.{ep.GetStructureLevel(SquadStructureBranch.Citadel)})  |  Torres Espinho: {enemyTowers} (Nv.{ep.GetStructureLevel(SquadStructureBranch.Tower)})  |  Ondas Arconde: #{ep.WaveConfig.WavesDispatched}"
                : "CIDADELA ARCONDE DESTRUÍDA!";
            var banner = new VisualElement();
            banner.AddToClassList("pc-status-banner");
            banner.AddToClassList("pc-archon-banner-flex");
            AddPngIcon(banner, IconArchonGate, 20f);
            var bannerLbl = new Label(citStatus);
            bannerLbl.style.marginLeft = 8;
            bannerLbl.style.color = new Color(1f, 0.80f, 0.88f);
            bannerLbl.style.whiteSpace = WhiteSpace.Normal;
            banner.Add(bannerLbl);
            headerRow.Add(banner);

            var visitBtn = new Button(HandleVisitArchonBase);
            visitBtn.AddToClassList("pc-btn");
            visitBtn.AddToClassList("pc-btn--archon-cta");
            CosmicUi.SetButtonIconAndText(visitBtn, IconArchonGate, "DESAFIAR BASE ARCONDE", 18f, 7f);
            headerRow.Add(visitBtn);

            var genHead = new Label($"GENERAIS ESPECIAIS DO IMPÉRIO ARCONDE ({SquadConquestCatalog.ArchonGenerals.Count} COMANDANTES)");
            genHead.AddToClassList("pc-section-heading");
            parent.Add(genHead);

            var grid = new VisualElement();
            grid.AddToClassList("pc-grid-2");
            parent.Add(grid);

            foreach (var gen in SquadConquestCatalog.ArchonGenerals)
            {
                SquadEntity live = null;
                foreach (var e in _sim.Entities)
                {
                    if (e.IsHero && e.Faction == enemy && e.Hero != null && e.Hero.HeroId == gen.GeneralId)
                    {
                        live = e;
                        break;
                    }
                }

                var card = new VisualElement();
                card.AddToClassList("pc-card");
                card.AddToClassList("pc-card--archon");
                grid.Add(card);

                var tw = new VisualElement();
                tw.AddToClassList("pc-card-thumb-wrap");
                tw.AddToClassList("pc-card-thumb-wrap--archon");
                var img = new VisualElement();
                img.AddToClassList("pc-card-thumb");
                var tex = Resources.Load<Texture2D>(gen.PortraitPath);
                if (tex != null) img.style.backgroundImage = new StyleBackground(tex);
                tw.Add(img);
                card.Add(tw);

                var body = new VisualElement();
                body.AddToClassList("pc-card-body");
                card.Add(body);

                var title = new Label($"{gen.NamePt} - {gen.TitlePt}");
                title.AddToClassList("pc-card-title");
                title.AddToClassList("pc-card-title--archon");
                body.Add(title);

                string liveTag = live == null
                    ? "RESERVA IMPERIAL (Outro Planeta)"
                    : live.HeroDead
                        ? $"ABATIDO | Renasce no Altar em {Mathf.CeilToInt(live.ReviveTimer)}s"
                        : $"EM CAMPO (Nv.{live.Level}) | HP {Mathf.CeilToInt(live.Hp)}/{Mathf.CeilToInt(live.MaxHp)}";
                var meta = new Label($"{gen.RolePt}  |  {liveTag}");
                meta.AddToClassList("pc-card-meta");
                body.Add(meta);

                var lore = new Label(gen.LorePt);
                lore.AddToClassList("pc-card-desc");
                body.Add(lore);

                var skRow = new VisualElement();
                skRow.AddToClassList("pc-skills-row");
                foreach (var ab in gen.HeroDef.Abilities)
                {
                    var chip = new VisualElement();
                    chip.AddToClassList("pc-skill-chip-row");
                    chip.AddToClassList("pc-skill-chip-row--archon");
                    AddPngIcon(chip, IconStar, 11f);
                    var chipTxt = new Label(ab.NamePt);
                    chipTxt.AddToClassList("pc-skill-chip-text");
                    chipTxt.AddToClassList("pc-skill-chip-text--archon");
                    chip.Add(chipTxt);
                    skRow.Add(chip);
                }
                body.Add(skRow);
            }
        }

        private void HandleVisitArchonBase()
        {
            if (OnRequestVisitArchonBase != null)
            {
                Close();
                OnRequestVisitArchonBase.Invoke();
                return;
            }
            if (Application.CanStreamedLevelBeLoaded("Scene_ArchonBase"))
            {
                Close();
                SceneManager.LoadScene("Scene_ArchonBase");
            }
            else
            {
                SetFeedback("Cena Scene_ArchonBase ainda nao registrada no BuildSettings.", true);
                RebuildUi();
            }
        }

        // ── Strip de Fila Global de Producao ao Vivo (rodape interno) ───────

        private void BuildGlobalQueueStrip(VisualElement shell)
        {
            var strip = new VisualElement();
            strip.AddToClassList("pc-global-queue-strip");
            shell.Add(strip);

            var head = new VisualElement();
            head.AddToClassList("pc-global-queue-head");
            AddPngIcon(head, IconWave, 16f);
            var hLbl = new Label("FILA GLOBAL\n(CLIQUE CANCELA 100%)");
            hLbl.AddToClassList("pc-global-queue-title");
            head.Add(hLbl);
            strip.Add(head);

            _liveQueueList = new VisualElement();
            _liveQueueList.AddToClassList("pc-global-queue-list");
            strip.Add(_liveQueueList);
            PopulateGlobalQueueChips(_liveQueueList);
        }

        private void PopulateGlobalQueueChips(VisualElement container)
        {
            container.Clear();
            var items = SquadTechTreeAndCounterRules.BuildGlobalProductionQueue(_sim, _human);
            if (items == null || items.Count == 0)
            {
                var empty = new Label("Nenhum item em produção nas estruturas ANU.");
                empty.AddToClassList("pc-global-queue-empty");
                container.Add(empty);
                return;
            }

            int maxShown = Mathf.Min(items.Count, 10);
            for (int i = 0; i < maxShown; i++)
            {
                var item = items[i];
                int bid = item.BuildingId;
                int qIdx = item.QueueIndex;
                var chip = new Button(() =>
                {
                    var b = _sim.GetAlive(bid);
                    if (b != null && b.IsBuilding && b.Faction == _human)
                    {
                        _sim.CancelProduction(b, qIdx);
                        SetFeedback($"Cancelado: {item.ItemNamePt} (reembolso 100%).", false);
                        RebuildUi();
                    }
                });
                chip.AddToClassList("pc-queue-chip");
                var lbl = new Label($"{item.ItemNamePt} ({Mathf.RoundToInt(item.Progress01 * 100f)}%)");
                lbl.AddToClassList("pc-queue-chip-text");
                lbl.pickingMode = PickingMode.Ignore;
                chip.Add(lbl);

                var bar = new VisualElement { pickingMode = PickingMode.Ignore };
                bar.AddToClassList("pc-queue-chip-bar");
                var fill = new VisualElement { pickingMode = PickingMode.Ignore };
                fill.AddToClassList("pc-queue-chip-fill");
                fill.style.width = Length.Percent(Mathf.Clamp01(item.Progress01) * 100f);
                bar.Add(fill);
                chip.Add(bar);

                container.Add(chip);
            }
            if (items.Count > maxShown)
            {
                var more = new Label($"+{items.Count - maxShown}...");
                more.AddToClassList("pc-global-queue-empty");
                container.Add(more);
            }
        }

        // ── Helpers ─────────────────────────────────────────────────────────

        private void SetFeedback(string msg, bool isWarning)
        {
            _feedbackBanner = msg ?? "";
            _feedbackIsWarning = isWarning;
        }

        private SquadEntity FindPlayerBuilding(SquadStructureBranch branch)
        {
            foreach (var e in _sim.Entities)
                if (e.IsCompleteBuilding && e.Faction == _human && e.Building.StructureBranch == branch)
                    return e;
            return null;
        }

        private SquadEntity FindBestProductionBuilding(SquadStructureBranch branch)
        {
            SquadEntity best = null;
            foreach (var e in _sim.Entities)
            {
                if (!e.IsCompleteBuilding || e.Faction != _human || e.Building.StructureBranch != branch) continue;
                if (best == null || e.Production.Count < best.Production.Count) best = e;
            }
            return best;
        }

        private static void AddPngIcon(VisualElement parent, string resourcePath, float sizePx)
        {
            var icon = CosmicUi.CreateInlineImageIcon(resourcePath, sizePx, "pc_inline_icon");
            if (icon != null) parent.Add(icon);
        }

        private static Label AddResPillWithIcon(VisualElement parent, string iconPath, string text, string rowMod, string txtMod)
        {
            var row = new VisualElement();
            row.AddToClassList("pc-res-pill-row");
            if (!string.IsNullOrEmpty(rowMod)) row.AddToClassList(rowMod);
            AddPngIcon(row, iconPath, 18f);
            var lbl = new Label(text);
            lbl.AddToClassList("pc-res-pill-text");
            if (!string.IsNullOrEmpty(txtMod)) lbl.AddToClassList(txtMod);
            row.Add(lbl);
            parent.Add(row);
            return lbl;
        }

        private static void AddCostBadge(VisualElement parent, string iconPath, string text)
        {
            var badge = new VisualElement();
            badge.AddToClassList("pc-cost-badge");
            AddPngIcon(badge, iconPath, 12f);
            var lbl = new Label(text);
            lbl.AddToClassList("pc-cost-badge-text");
            badge.Add(lbl);
            parent.Add(badge);
        }

        private static void AddEconCard(VisualElement parent, string iconPath, string value, string label, bool warn)
        {
            var card = new VisualElement();
            card.AddToClassList("pc-econ-card");
            if (warn) card.AddToClassList("pc-econ-card--warn");
            AddPngIcon(card, iconPath, 24f);
            var col = new VisualElement();
            col.AddToClassList("pc-econ-text-col");
            var valLbl = new Label(value);
            valLbl.AddToClassList("pc-econ-value");
            var subLbl = new Label(label);
            subLbl.AddToClassList("pc-econ-label");
            col.Add(valLbl);
            col.Add(subLbl);
            card.Add(col);
            parent.Add(card);
        }

        private void AddTabBtn(VisualElement parent, string iconPath, string label, ConquestCommandModalTab tab, bool archonStyle = false, bool techStyle = false)
        {
            var b = new Button(() => { _activeTab = tab; _searchFocused = false; RebuildUi(); });
            b.AddToClassList("pc-tab-btn");
            if (_activeTab == tab)
                b.AddToClassList(archonStyle ? "pc-tab-btn--archon-active" : techStyle ? "pc-tab-btn--tech-active" : "pc-tab-btn--active");
            CosmicUi.SetButtonIconAndText(b, iconPath, label, 15f, 5f);
            parent.Add(b);
        }

        private void AddFilterBtn(VisualElement parent, string label, string filter)
        {
            var b = new Button(() => { _classFilter = filter; RebuildUi(); }) { text = label };
            b.AddToClassList("pc-filter-pill");
            if (_classFilter == filter) b.AddToClassList("pc-filter-pill--active");
            parent.Add(b);
        }

        private void AddLaneBtn(VisualElement parent, string label, SquadLaneId lane)
        {
            var cfg = _sim.Player(_human).WaveConfig;
            var b = new Button(() =>
            {
                cfg.FocusLane = lane;
                SetFeedback(lane == SquadLaneId.All
                    ? "Ondas automáticas divididas nas 3 rotas (Topo, Meio e Baixo)."
                    : $"Foco total de ondas concentrado na rota: {label}!", false);
                RebuildUi();
            })
            { text = label };
            b.AddToClassList("pc-filter-pill");
            if (cfg.FocusLane == lane) b.AddToClassList("pc-filter-pill--active");
            parent.Add(b);
        }
    }
}
