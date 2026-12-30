using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.SquadBattle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI.PlanetaryConquest
{
    public enum ConquestCommandModalTab
    {
        BaseUpgrades = 0,
        GroundClasses = 1,
        MonstersAndShips = 2,
        ArchonIntel = 3,
        TechTreeAndBases = 4,
        Bestiary = 5
    }

    /// <summary>
    /// Modal AAA Interativo em Partida da Conquista Planetaria (UI Toolkit, sortingOrder 430):
    /// - 6 Abas:
    ///   (0) BaseUpgrades (Nv.1->5 com pips, deltas e frame_conquest_card_slot),
    ///   (1) GroundClasses (22 Classes + 13 Unicos + taticas/orbitais terrestres ANU, busca e filtros dinamicos),
    ///   (2) MonstersAndShips (Monstros ANU + Taticas + Naves + Lote D Orbital + 3 Coletores),
    ///   (3) ArchonIntel (6 Generais + 13 Exclusivas Arconde + 4 Lote D Arconde + 11 Monstros + 5 Naves),
    ///   (4) TechTreeAndBases (economia/min incl. Upkeep, 5 Wave Presets, grafo Tier 1->5 e Ghost Build),
    ///   (5) Bestiary (todos os 60 creeps neutros/planetarios por tier Verde/Laranja/Vermelho/Boss!).
    /// - Badges reais PNG para camada (SOLO/AEREA/COSMICA), SquadUnitTags, Spell/Divine e Upkeep.
    /// - Localizacao PT/EN e zero emojis/glifos Unicode de icone.
    /// </summary>
    public sealed class PlanetaryConquestBaseUpgradeModalView : MonoBehaviour
    {
        public const string InputOwner = "planetary-conquest-base-upgrade";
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
        public const string IconLayerGround = IconsBasePath + "icon_pc_layer_ground";
        public const string IconLayerAir = IconsBasePath + "icon_pc_layer_air";
        public const string IconLayerCosmic = IconsBasePath + "icon_pc_layer_cosmic";
        public const string IconUpkeepNone = IconsBasePath + "icon_pc_upkeep_none";
        public const string IconUpkeepLow = IconsBasePath + "icon_pc_upkeep_low";
        public const string IconUpkeepHigh = IconsBasePath + "icon_pc_upkeep_high";
        public const string IconAtkSpell = IconsBasePath + "icon_pc_atk_spell";
        public const string IconArmDivine = IconsBasePath + "icon_pc_arm_divine";

        public Action<string> OnRequestBuildStructure;
        public Action OnRequestVisitArchonBase;

        private static GameLanguage ActiveLang => LocalizationCatalog.ActiveLanguage;

        private static string Loc(string key, string pt, string en)
        {
            var lang = ActiveLang;
            if (lang == GameLanguage.BR)
                return pt ?? en ?? string.Empty;
            if (!string.IsNullOrEmpty(key))
            {
                string fromCat = ConquestLocalization.Get(lang, key, null, null);
                if (!string.Equals(fromCat, key, StringComparison.Ordinal))
                    return fromCat;
            }
            return LocalizationCatalog.T(pt, en, lang);
        }

        private static string LocFmt(string key, string ptFmt, string enFmt, params object[] args)
        {
            var lang = ActiveLang;
            if (lang == GameLanguage.BR)
                return SafeFormat(ptFmt ?? enFmt ?? string.Empty, args);
            if (!string.IsNullOrEmpty(key))
            {
                string fromCat = ConquestLocalization.Get(lang, key, null, null);
                if (!string.Equals(fromCat, key, StringComparison.Ordinal))
                    return ConquestLocalization.FormatLang(lang, key, ptFmt, enFmt, args);
            }
            return SafeFormat(LocalizationCatalog.T(ptFmt, enFmt, lang), args);
        }

        private static string LocPt(string pt, string key = null)
        {
            if (string.IsNullOrEmpty(pt))
                return string.Empty;
            var lang = ActiveLang;
            if (lang == GameLanguage.BR)
                return pt;
            if (!string.IsNullOrEmpty(key))
            {
                string fromCat = ConquestLocalization.Get(lang, key, null, null);
                if (!string.Equals(fromCat, key, StringComparison.Ordinal))
                    return fromCat;
            }
            return LocalizationCatalog.TranslateText(pt, lang);
        }

        private static string SafeFormat(string pattern, params object[] args)
        {
            if (string.IsNullOrEmpty(pattern) || args == null || args.Length == 0)
                return pattern ?? string.Empty;
            try { return string.Format(pattern, args); }
            catch (FormatException) { return pattern; }
        }

        private UIDocument _document;
        private PanelSettings _fallbackPanelSettings;
        private VisualElement _root;
        private SquadBattleSim _sim;
        private SquadFaction _human = SquadFaction.Expedition;
        private ConquestCommandModalTab _activeTab = ConquestCommandModalTab.BaseUpgrades;
        private string _classFilter = "ALL"; // ALL, ORDEM, EQUILIBRIO, CAOS, UNICOS, TACTICAL, UNLOCKED
        private string _creepTierFilter = "ALL"; // ALL, GREEN, ORANGE, RED, BOSS
        private string _classSearchQuery = "";
        private string _bestiarySearchQuery = "";
        private bool _searchFocused;
        private string _feedbackBanner = "";
        private bool _feedbackIsWarning;
        private bool _isOpen;
        private float _refreshTimer;
        private string _lastStructQueueSignature = "";
        private string _lastStructuralOnlySignature = "";

        // Referencias ao vivo para evitar perda de foco/scroll/hover
        private Label _liveCrystalLbl, _liveMetalLbl, _liveSupplyLbl, _liveUpkeepLbl, _liveWaveLbl;
        private VisualElement _liveUpkeepRow, _liveUpkeepIcon;
        private VisualElement _liveQueueList;
        private VisualElement _liveGridContainer;
        private ScrollView _mainScroll;

        // Botoes rastreados para atualizar SetEnabled ao vivo quando recursos sobem (sem reconstruir a UI)
        private readonly List<(Button btn, SquadStructureBranch branch, bool isMax)> _liveUpgradeBtns =
            new List<(Button, SquadStructureBranch, bool)>();
        private readonly List<(Button btn, SquadStructureBranch branch, string unitId, string enabledClass)> _liveTrainBtns =
            new List<(Button, SquadStructureBranch, string, string)>();
        private readonly List<(Button btn, string buildingId)> _liveBuildBtns =
            new List<(Button, string)>();

        public bool IsOpen => _isOpen;

        public static PlanetaryConquestBaseUpgradeModalView Create(Transform parent)
        {
            var go = new GameObject("PlanetaryConquestBaseUpgradeModalView");
            go.transform.SetParent(parent, false);
            return go.AddComponent<PlanetaryConquestBaseUpgradeModalView>();
        }

        public void Open(SquadBattleSim sim, SquadFaction human, ConquestCommandModalTab tab = ConquestCommandModalTab.BaseUpgrades)
        {
            bool wasOpen = _isOpen;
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
            if (!wasOpen)
                UIInputBlocker.OpenModal(InputOwner);
            UIInputBlocker.RegisterPanelRoot(_root);
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            _searchFocused = false;
            if (_root != null)
            {
                _root.style.display = DisplayStyle.None;
                UIInputBlocker.UnregisterPanelRoot(_root);
            }
            UIInputBlocker.CloseModal(InputOwner);
        }

        private void OnDestroy()
        {
            if (_isOpen)
                UIInputBlocker.CloseModal(InputOwner);
            if (_root != null)
                UIInputBlocker.UnregisterPanelRoot(_root);
            if (_fallbackPanelSettings != null)
            {
                Destroy(_fallbackPanelSettings);
                _fallbackPanelSettings = null;
            }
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
                _refreshTimer = 0.5f;
                string structOnlySig = ComputeStructuralOnlySignature();
                string fullSig = ComputeStructureAndQueueSignature();
                bool structuralChanged = !string.Equals(structOnlySig, _lastStructuralOnlySignature, StringComparison.Ordinal);
                if (!_searchFocused && structuralChanged)
                {
                    RebuildUi();
                }
                else
                {
                    _lastStructQueueSignature = fullSig;
                    RefreshLiveChromeOnly();
                }
            }
        }

        private string ComputeStructuralOnlySignature()
        {
            if (_sim == null) return "";
            var p = _sim.Player(_human);
            int completeBuildings = 0;
            int totalBuildings = 0;
            int totalQueue = 0;
            foreach (var e in _sim.Entities)
            {
                if (!e.Alive || e.Faction != _human || !e.IsBuilding) continue;
                totalBuildings++;
                if (e.IsCompleteBuilding) completeBuildings++;
                totalQueue += e.Production.Count;
            }
            return $"{_activeTab}|{ActiveLang}|{p.GetStructureLevel(SquadStructureBranch.Citadel)}|{p.GetStructureLevel(SquadStructureBranch.Tower)}|{p.GetStructureLevel(SquadStructureBranch.GroundBarracks)}|{p.GetStructureLevel(SquadStructureBranch.MonsterDen)}|{p.GetStructureLevel(SquadStructureBranch.ShipHangar)}|{p.GetStructureLevel(SquadStructureBranch.MineRefinery)}|{completeBuildings}/{totalBuildings}|{totalQueue}|{(int)p.WaveConfig.FocusLane}|{(int)p.WaveConfig.Preset}";
        }

        private string ComputeStructureAndQueueSignature()
        {
            if (_sim == null) return "";
            var p = _sim.Player(_human);
            int affordMask = 0;
            if (_sim.CanUpgradeStructure(_human, SquadStructureBranch.Citadel) == SquadCommandResult.Ok) affordMask |= 1 << 0;
            if (_sim.CanUpgradeStructure(_human, SquadStructureBranch.Tower) == SquadCommandResult.Ok) affordMask |= 1 << 1;
            if (_sim.CanUpgradeStructure(_human, SquadStructureBranch.GroundBarracks) == SquadCommandResult.Ok) affordMask |= 1 << 2;
            if (_sim.CanUpgradeStructure(_human, SquadStructureBranch.MonsterDen) == SquadCommandResult.Ok) affordMask |= 1 << 3;
            if (_sim.CanUpgradeStructure(_human, SquadStructureBranch.ShipHangar) == SquadCommandResult.Ok) affordMask |= 1 << 4;
            if (_sim.CanUpgradeStructure(_human, SquadStructureBranch.MineRefinery) == SquadCommandResult.Ok) affordMask |= 1 << 5;
            int buildAffordHash = 17;
            foreach (var bid in SquadCatalog.BuildMenuOf(_human))
            {
                var def = SquadCatalog.Building(bid);
                if (def == null) continue;
                bool ok = (string.IsNullOrEmpty(def.RequiresBuilding) || _sim.HasCompleted(_human, def.RequiresBuilding))
                    && p.Minerals >= def.CostMinerals
                    && p.Metals >= def.CostMetals;
                buildAffordHash = buildAffordHash * 31 + (ok ? 1 : 0);
            }
            return $"{ComputeStructuralOnlySignature()}|M{p.Minerals}|Mt{p.Metals}|O{p.Organic}|S{p.SupplyUsed}/{p.SupplyCap}|A{affordMask}|B{buildAffordHash}";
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
                _fallbackPanelSettings = ps;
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
            if (_liveCrystalLbl != null)
                _liveCrystalLbl.text = $"{Loc("res.minerals", "Cristais", "Crystals")}: {p.Minerals}";
            if (_liveMetalLbl != null)
                _liveMetalLbl.text = $"{Loc("res.metals", "Metal", "Metal")}: {p.Metals}";
            if (_liveSupplyLbl != null)
                _liveSupplyLbl.text = $"{Loc("res.supply", "Sup.", "Supply")}: {p.SupplyUsed}/{p.SupplyCap}";
            if (_liveUpkeepLbl != null)
            {
                float mult = SquadCombatRules.UpkeepMultiplier(p.SupplyUsed, _sim.UpkeepEnabled);
                _liveUpkeepLbl.text = FormatUpkeepText(mult);
                UpdateUpkeepPillStyle(mult);
            }
            if (_liveWaveLbl != null)
                _liveWaveLbl.text = LocFmt("pc.wave_countdown",
                    "Onda #{0} em {1}s",
                    "Wave #{0} in {1}s",
                    p.WaveConfig.WavesDispatched + 1,
                    Mathf.CeilToInt(Mathf.Max(0f, p.WaveConfig.WaveTimer)));
            if (_liveQueueList != null)
                PopulateGlobalQueueChips(_liveQueueList);
            RefreshLiveActionButtons(p);
        }

        private void RefreshLiveActionButtons(SquadPlayerState p)
        {
            for (int i = 0; i < _liveUpgradeBtns.Count; i++)
            {
                var entry = _liveUpgradeBtns[i];
                if (entry.isMax || entry.btn == null || entry.btn.parent == null) continue;
                bool ok = _sim.CanUpgradeStructure(_human, entry.branch) == SquadCommandResult.Ok;
                entry.btn.SetEnabled(ok);
                entry.btn.EnableInClassList("pc-btn--gold", ok);
                entry.btn.EnableInClassList("pc-btn--disabled", !ok);
            }

            for (int i = 0; i < _liveTrainBtns.Count; i++)
            {
                var entry = _liveTrainBtns[i];
                if (entry.btn == null || entry.btn.parent == null) continue;
                var spawner = FindBestProductionBuilding(entry.branch) ?? FindPlayerBuilding(entry.branch);
                bool ok = spawner != null && _sim.CanTrain(spawner, entry.unitId) == SquadCommandResult.Ok;
                entry.btn.SetEnabled(ok);
                entry.btn.EnableInClassList(entry.enabledClass, ok);
                entry.btn.EnableInClassList("pc-btn--disabled", !ok);
            }

            for (int i = 0; i < _liveBuildBtns.Count; i++)
            {
                var entry = _liveBuildBtns[i];
                if (entry.btn == null || entry.btn.parent == null) continue;
                var def = SquadCatalog.Building(entry.buildingId);
                bool hasReq = def != null && (string.IsNullOrEmpty(def.RequiresBuilding) || _sim.HasCompleted(_human, def.RequiresBuilding));
                bool canAfford = def != null && p.Minerals >= def.CostMinerals && p.Metals >= def.CostMetals;
                bool ok = hasReq && canAfford;
                entry.btn.SetEnabled(ok);
                entry.btn.EnableInClassList("pc-btn--emerald", ok);
                entry.btn.EnableInClassList("pc-btn--disabled", !ok);
            }
        }

        private void UpdateUpkeepPillStyle(float mult)
        {
            if (_liveUpkeepRow != null)
            {
                _liveUpkeepRow.RemoveFromClassList("pc-res-pill-row--upkeep-none");
                _liveUpkeepRow.RemoveFromClassList("pc-res-pill-row--upkeep-low");
                _liveUpkeepRow.RemoveFromClassList("pc-res-pill-row--upkeep-high");
                _liveUpkeepRow.AddToClassList(mult >= 0.99f ? "pc-res-pill-row--upkeep-none" : mult >= 0.65f ? "pc-res-pill-row--upkeep-low" : "pc-res-pill-row--upkeep-high");
            }
            if (_liveUpkeepLbl != null)
            {
                _liveUpkeepLbl.RemoveFromClassList("pc-res-pill-text--upkeep-none");
                _liveUpkeepLbl.RemoveFromClassList("pc-res-pill-text--upkeep-low");
                _liveUpkeepLbl.RemoveFromClassList("pc-res-pill-text--upkeep-high");
                _liveUpkeepLbl.AddToClassList(mult >= 0.99f ? "pc-res-pill-text--upkeep-none" : mult >= 0.65f ? "pc-res-pill-text--upkeep-low" : "pc-res-pill-text--upkeep-high");
            }
            if (_liveUpkeepIcon != null)
            {
                string upIcon = mult >= 0.99f ? IconUpkeepNone : mult >= 0.65f ? IconUpkeepLow : IconUpkeepHigh;
                var tex = Resources.Load<Texture2D>(upIcon);
                if (tex != null) _liveUpkeepIcon.style.backgroundImage = new StyleBackground(tex);
            }
        }

        private void RebuildUi()
        {
            if (_root == null || _sim == null) return;
            _lastStructuralOnlySignature = ComputeStructuralOnlySignature();
            _lastStructQueueSignature = ComputeStructureAndQueueSignature();
            float savedScrollY = _mainScroll != null ? _mainScroll.scrollOffset.y : 0f;
            _liveUpgradeBtns.Clear();
            _liveTrainBtns.Clear();
            _liveBuildBtns.Clear();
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

            // Header + Resources (100% PNG icons incl. Upkeep)
            var header = new VisualElement();
            header.AddToClassList("pc-header-bar");
            shell.Add(header);

            var hLeft = new VisualElement();
            hLeft.AddToClassList("pc-header-left");
            header.Add(hLeft);

            var kickerRow = new VisualElement();
            kickerRow.AddToClassList("pc-kicker-row");
            AddPngIcon(kickerRow, IconStar, 14f);
            var kicker = new Label(Loc("pc.kicker",
                "CENTRAL TÁTICA DA BASE ANU | STARCRAFT + LOL + WARCRAFT",
                "ANU BASE TACTICAL COMMAND | STARCRAFT + LOL + WARCRAFT"));
            kicker.AddToClassList("pc-kicker-text");
            kickerRow.Add(kicker);
            AddPngIcon(kickerRow, IconStar, 14f);
            hLeft.Add(kickerRow);

            string planetTitle = string.IsNullOrEmpty(_sim.TargetPlanetName)
                ? Loc("conquest.status_title", "CONQUISTA PLANETÁRIA", "PLANETARY CONQUEST").ToUpperInvariant()
                : LocFmt("pc.title_planet",
                    "CONQUISTA DE {0}",
                    "CONQUEST OF {0}",
                    _sim.TargetPlanetName.ToUpperInvariant());
            var title = new Label(planetTitle);
            title.AddToClassList("pc-title");
            hLeft.Add(title);

            var resStrip = new VisualElement();
            resStrip.AddToClassList("pc-resources-strip");
            header.Add(resStrip);

            _liveCrystalLbl = AddResPillWithIcon(resStrip, IconCrystal,
                $"{Loc("res.minerals", "Cristais", "Crystals")}: {p.Minerals}",
                "pc-res-pill-row--crystal", "pc-res-pill-text--crystal");
            _liveMetalLbl = AddResPillWithIcon(resStrip, IconMetal,
                $"{Loc("res.metals", "Metal", "Metal")}: {p.Metals}",
                "pc-res-pill-row--metal", "pc-res-pill-text--metal");
            _liveSupplyLbl = AddResPillWithIcon(resStrip, IconSupply,
                $"{Loc("res.supply", "Sup.", "Supply")}: {p.SupplyUsed}/{p.SupplyCap}",
                "pc-res-pill-row--supply", "pc-res-pill-text--supply");

            float upkeepMult = SquadCombatRules.UpkeepMultiplier(p.SupplyUsed, _sim.UpkeepEnabled);
            string upIcon = upkeepMult >= 0.99f ? IconUpkeepNone : upkeepMult >= 0.65f ? IconUpkeepLow : IconUpkeepHigh;
            string upRowMod = upkeepMult >= 0.99f ? "pc-res-pill-row--upkeep-none" : upkeepMult >= 0.65f ? "pc-res-pill-row--upkeep-low" : "pc-res-pill-row--upkeep-high";
            string upTxtMod = upkeepMult >= 0.99f ? "pc-res-pill-text--upkeep-none" : upkeepMult >= 0.65f ? "pc-res-pill-text--upkeep-low" : "pc-res-pill-text--upkeep-high";
            _liveUpkeepLbl = AddResPillWithIcon(resStrip, upIcon, FormatUpkeepText(upkeepMult), upRowMod, upTxtMod, out _liveUpkeepRow, out _liveUpkeepIcon);

            _liveWaveLbl = AddResPillWithIcon(resStrip, IconWave,
                LocFmt("pc.wave_countdown",
                    "Onda #{0} em {1}s",
                    "Wave #{0} in {1}s",
                    p.WaveConfig.WavesDispatched + 1,
                    Mathf.CeilToInt(Mathf.Max(0f, p.WaveConfig.WaveTimer))),
                "pc-res-pill-row--wave", null);

            var closeBtn = new Button(Close);
            closeBtn.AddToClassList("pc-close-btn");
            var closeIcon = CosmicUi.CreateInlineImageIcon(IconClose, 22f, "pc_close_icon");
            if (closeIcon != null) closeBtn.Add(closeIcon);
            else closeBtn.text = "X";
            resStrip.Add(closeBtn);

            // 6 Navigation Tabs + Lane Focus Bar
            var tabsRow = new VisualElement();
            tabsRow.AddToClassList("pc-tabs-row");
            shell.Add(tabsRow);

            var tabsGroup = new VisualElement();
            tabsGroup.AddToClassList("pc-tabs-group");
            tabsRow.Add(tabsGroup);

            var groundList = BuildAnuGroundRoster();
            var monAnuList = BuildAnuMonsterRoster();
            var shipAnuList = BuildAnuShipRoster();
            var allCreeps = BuildAllCreepsRoster();

            AddTabBtn(tabsGroup, IconUpgrade,
                Loc("pc.tab_upgrades", "UPGRADES (Nv.1-5)", "UPGRADES (1-5)"),
                ConquestCommandModalTab.BaseUpgrades);
            AddTabBtn(tabsGroup, IconArmy,
                LocFmt("pc.tab_classes", "CLASSES ({0})", "CLASSES ({0})", groundList.Count),
                ConquestCommandModalTab.GroundClasses);
            AddTabBtn(tabsGroup, IconAirUnit,
                LocFmt("pc.tab_mon_ships", "MON./NAVES ({0})", "MON./SHIPS ({0})", monAnuList.Count + shipAnuList.Count + 3),
                ConquestCommandModalTab.MonstersAndShips);
            AddTabBtn(tabsGroup, IconTechTree,
                Loc("pc.tab_tech_bases", "TECH & BASES", "TECH & BASES"),
                ConquestCommandModalTab.TechTreeAndBases, techStyle: true);
            AddTabBtn(tabsGroup, IconArchonGate,
                Loc("pc.tab_archon", "ARCONDE", "ARCHON INTEL"),
                ConquestCommandModalTab.ArchonIntel, archonStyle: true);
            AddTabBtn(tabsGroup, IconWarning,
                LocFmt("pc.tab_bestiary", "BESTIÁRIO ({0})", "BESTIARY ({0})", allCreeps.Count),
                ConquestCommandModalTab.Bestiary);

            var laneGroup = new VisualElement();
            laneGroup.AddToClassList("pc-tabs-group");
            tabsRow.Add(laneGroup);

            AddLaneBtn(laneGroup, Loc("pc.lane_all", "3 ROTAS", "3 LANES"), SquadLaneId.All);
            AddLaneBtn(laneGroup, Loc("pc.lane_top", "TOPO", "TOP"), SquadLaneId.Top);
            AddLaneBtn(laneGroup, Loc("pc.lane_mid", "MEIO", "MID"), SquadLaneId.Mid);
            AddLaneBtn(laneGroup, Loc("pc.lane_bot", "BAIXO", "BOT"), SquadLaneId.Bot);

            if (!string.IsNullOrEmpty(_feedbackBanner))
            {
                var fb = new VisualElement();
                fb.AddToClassList("pc-status-banner");
                AddPngIcon(fb, _feedbackIsWarning ? IconWarning : IconCheck, 16f);
                var fbLbl = new Label(_feedbackBanner);
                fbLbl.AddToClassList(_feedbackIsWarning ? "pc-feedback-text--warn" : "pc-feedback-text");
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
                    BuildGroundClassesTab(_mainScroll, p, groundList);
                    break;
                case ConquestCommandModalTab.MonstersAndShips:
                    BuildMonstersAndShipsTab(_mainScroll, p, monAnuList, shipAnuList);
                    break;
                case ConquestCommandModalTab.TechTreeAndBases:
                    BuildTechTreeAndBasesTab(_mainScroll, p);
                    break;
                case ConquestCommandModalTab.ArchonIntel:
                    BuildArchonIntelTab(_mainScroll);
                    break;
                case ConquestCommandModalTab.Bestiary:
                    BuildBestiaryTab(_mainScroll, allCreeps);
                    break;
            }

            if (savedScrollY > 0.1f)
            {
                var scrollRef = _mainScroll;
                scrollRef.schedule.Execute(() => { scrollRef.scrollOffset = new Vector2(0f, savedScrollY); });
            }

            BuildGlobalQueueStrip(shell);
        }

        // ── Roster Collectors (incl. todas as 11 unidades ANU ausentes!) ──────

        private static List<SquadUnitDef> BuildAnuGroundRoster()
        {
            var list = new List<SquadUnitDef>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void AddUnique(SquadUnitDef u)
            {
                if (u != null && seen.Add(u.Id)) list.Add(u);
            }
            foreach (var u in SquadConquestCatalog.AnuGroundClasses) AddUnique(u);
            foreach (var u in SquadConquestCatalog.AnuUniqueClasses) AddUnique(u);
            // Unidades ANU taticas/Lote D treinadas no Quartel (anu_inf_stealth, anu_aa_orbital_flak)
            AddUnique(SquadCatalog.Unit("anu_inf_stealth"));
            AddUnique(SquadCatalog.Unit("anu_aa_orbital_flak"));
            return list;
        }

        private static List<SquadUnitDef> BuildAnuMonsterRoster()
        {
            var list = new List<SquadUnitDef>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void AddUnique(SquadUnitDef u)
            {
                if (u != null && seen.Add(u.Id)) list.Add(u);
            }
            foreach (var m in SquadConquestCatalog.AnuMonsters) AddUnique(m);
            // 4 unidades ANU ausentes do Santuario de Monstros
            AddUnique(SquadCatalog.Unit("anu_aa_harpy"));
            AddUnique(SquadCatalog.Unit("anu_sw_spark"));
            AddUnique(SquadCatalog.Unit("anu_mon_purge"));
            AddUnique(SquadCatalog.Unit("anu_mon_mb_basalto"));
            return list;
        }

        private static List<SquadUnitDef> BuildAnuShipRoster()
        {
            var list = new List<SquadUnitDef>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void AddUnique(SquadUnitDef u)
            {
                if (u != null && seen.Add(u.Id)) list.Add(u);
            }
            foreach (var s in SquadConquestCatalog.AnuShips) AddUnique(s);
            // 5 naves/unidades orbitais ANU ausentes do Hangar Estelar
            AddUnique(SquadCatalog.Unit("anu_det_probe"));
            AddUnique(SquadCatalog.Unit("anu_ship_carrier"));
            AddUnique(SquadCatalog.Unit("anu_air_kamikaze_dart"));
            AddUnique(SquadCatalog.Unit("anu_cosmic_seraph_fighter"));
            AddUnique(SquadCatalog.Unit("anu_cosmic_grav_corvette"));
            return list;
        }

        private static List<SquadUnitDef> BuildAllCreepsRoster()
        {
            var list = new List<SquadUnitDef>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void AddUnique(SquadUnitDef u)
            {
                if (u != null && seen.Add(u.Id)) list.Add(u);
            }
            foreach (var c in SquadExpandedRosterCatalog.CoreNeutralCreeps) AddUnique(c);
            foreach (var v in SquadExpandedRosterCatalog.TheaterCreepVariants) AddUnique(v);
            return list;
        }

        // ── ABA 1: UPGRADES DA BASE Nv.1 -> Nv.5 ────────────────────────────

        private void BuildBaseUpgradesTab(VisualElement parent, SquadPlayerState p)
        {
            var grid = new VisualElement();
            grid.AddToClassList("pc-grid-2");
            parent.Add(grid);

            var branches = new (SquadStructureBranch br, string buildingId, string title, string thumb, string summary)[]
            {
                (SquadStructureBranch.Citadel, SquadCatalog.MainOf(_human),
                    Loc("pc.br_citadel_title", "CIDADELA ANU (Bastião Central)", "ANU CITADEL (Central Bastion)"),
                    "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_citadel",
                    Loc("pc.br_citadel_desc",
                        "Eleva HP e Armadura da Cidadela e desbloqueia níveis mais altos para todas as outras estruturas.",
                        "Raises Citadel HP & Armor and unlocks higher tiers for every structure.")),
                (SquadStructureBranch.Tower, SquadCatalog.TowerOf(_human),
                    Loc("pc.br_tower_title", "TORRES DE DEFESA (3 Rotas)", "DEFENSE TOWERS (3 Lanes)"),
                    "Textures/UI/PlanetaryConquest/Modules/icon_mod_tower_upgrade",
                    Loc("pc.br_tower_desc",
                        "Aumenta Dano, Alcance, Cadência, Splash (Nv.3+) e alcance anti-Cósmico (Nv.4+).",
                        "Boosts Damage, Range, Fire Rate, Splash (Lv.3+) and anti-Cosmic flak (Lv.4+).")),
                (SquadStructureBranch.GroundBarracks, SquadCatalog.BarracksOf(_human),
                    Loc("pc.br_barracks_title", "QUARTEL (Classes + Únicos + Táticas)", "BARRACKS (Classes + Uniques + Tactical)"),
                    "Textures/UI/PlanetaryConquest/Modules/icon_mod_barracks_classes",
                    Loc("pc.br_barracks_desc",
                        "Desbloqueia Classes Arcanas, Heróis Únicos, Furtivos e Flak Orbital.",
                        "Unlocks higher-tier Arcana Classes, Unique Heroes, Stealth & Orbital Flak.")),
                (SquadStructureBranch.MonsterDen, _human == SquadFaction.Void ? SquadConquestCatalog.VoidMonsterPit : SquadConquestCatalog.ExpMonsterDen,
                    Loc("pc.br_monster_title", "SANTUÁRIO DE MONSTROS ANU", "ANU MONSTER SANCTUARY"),
                    "Textures/UI/PlanetaryConquest/Modules/icon_mod_monster_den",
                    Loc("pc.br_monster_desc",
                        "Desbloqueia criaturas aliadas, Garça, Vespa EMP, Purificador e Mini-Boss Basalto.",
                        "Unlocks allied monsters, Harpy, EMP Spark, Purifier and Basalt Mini-Boss.")),
                (SquadStructureBranch.ShipHangar, _human == SquadFaction.Void ? SquadConquestCatalog.VoidShipyard : SquadConquestCatalog.ExpShipHangar,
                    Loc("pc.br_hangar_title", "HANGAR ESTELAR (Aéreo & Cósmico)", "STAR HANGAR (Air & Cosmic)"),
                    "Textures/UI/PlanetaryConquest/Modules/icon_mod_ship_hangar",
                    Loc("pc.br_hangar_desc",
                        "Desbloqueia Sondas, Porta-Drones, Caças e naves Cósmicas (Nv.3+).",
                        "Unlocks Probes, Carriers, Fighters and Cosmic tier ships (Lv.3+).")),
                (SquadStructureBranch.MineRefinery, _human == SquadFaction.Void ? SquadConquestCatalog.VoidMineExtractor : SquadConquestCatalog.ExpMineRefinery,
                    Loc("pc.br_refinery_title", "REFINARIA & COLETORES WARCRAFT", "REFINERY & WARCRAFT HARVESTERS"),
                    "Textures/UI/PlanetaryConquest/Modules/icon_mod_harvester_mine",
                    Loc("pc.br_refinery_desc",
                        "Aumenta carga e velocidade dos Rovers, Drones e Golens em Cristais e Metais (Orgânica é exclusiva para tropas vivas).",
                        "Increases carry capacity and harvest speed for Crystals & Metals (Organic is for living troops only)."))
            };

            string lvShort = Loc("hud.level_fmt", "Nv.{0}", "Lv.{0}");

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
                AddCardSlotFrame(card, false);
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

                var lbl = new Label($"{item.title}  [{SafeFormat(lvShort, lv)}/{SquadStructureUpgradeRules.MaxLevel}]");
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

                var deltaBox = new VisualElement();
                deltaBox.AddToClassList("pc-delta-box");
                var curLbl = new Label(Loc("pc.now_prefix", "Atual: ", "Now: ") + FormatBranchStats(item.br, lv));
                curLbl.AddToClassList("pc-delta-label");
                deltaBox.Add(curLbl);
                if (!max)
                {
                    var nextLbl = new Label($"{SafeFormat(lvShort, lv + 1)}: {FormatBranchStats(item.br, lv + 1)}  |  {LocPt(upSpec.UnlockSummaryPt)}");
                    nextLbl.AddToClassList("pc-delta-label");
                    nextLbl.AddToClassList("pc-delta-label--next");
                    deltaBox.Add(nextLbl);
                }
                body.Add(deltaBox);

                if (!max)
                {
                    var costRow = new VisualElement();
                    costRow.AddToClassList("pc-cost-row");
                    AddCostBadge(costRow, IconCrystal, $"{upSpec.CostMinerals}");
                    if (upSpec.CostMetals > 0) AddCostBadge(costRow, IconMetal, $"{upSpec.CostMetals}");
                    if (item.br != SquadStructureBranch.Citadel)
                        AddCostBadge(costRow, IconUpgrade, LocFmt("pc.citadel_req", "Cidadela Nv.{0}+", "Citadel Lv.{0}+", upSpec.RequiredCitadelLevel));
                    body.Add(costRow);
                }

                var actions = new VisualElement();
                actions.AddToClassList("pc-actions-row");
                actions.AddToClassList("pc-actions-row--wrap");
                body.Add(actions);

                var branchLocal = item.br;
                string btnIcon = max ? IconStar : IconUpgrade;
                string btnText = max
                    ? Loc("err.max_level", "NÍVEL MÁXIMO ATINGIDO", "MAX LEVEL REACHED").ToUpperInvariant()
                    : LocFmt("pc.upgrade_btn_fmt", "EVOLUIR Nv.{0} -> Nv.{1}", "UPGRADE Lv.{0} to Lv.{1}", lv, lv + 1);
                var btn = new Button(() =>
                {
                    var res = _sim.TryUpgradeStructure(_human, branchLocal);
                    SetFeedback(res == SquadCommandResult.Ok
                        ? LocFmt("pc.upgraded_ok_fmt",
                            "{0} evoluído para Nível {1}!",
                            "{0} upgraded to Level {1}!",
                            item.title, _sim.Player(_human).GetStructureLevel(branchLocal))
                        : FormatCommandResult(res), res != SquadCommandResult.Ok);
                    RebuildUi();
                });
                btn.AddToClassList("pc-btn");
                btn.AddToClassList(canRes == SquadCommandResult.Ok ? "pc-btn--gold" : "pc-btn--disabled");
                CosmicUi.SetButtonIconAndText(btn, btnIcon, btnText, 14f, 5f);
                btn.SetEnabled(canRes == SquadCommandResult.Ok);
                _liveUpgradeBtns.Add((btn, branchLocal, max));
                actions.Add(btn);

                bool allowBuildBtn = !hasBuilding || item.br == SquadStructureBranch.Tower || item.br == SquadStructureBranch.GroundBarracks;
                if (allowBuildBtn && !string.IsNullOrEmpty(item.buildingId))
                {
                    string capturedBid = item.buildingId;
                    var buildBtn = new Button(() => RequestBuildStructure(capturedBid));
                    buildBtn.AddToClassList("pc-btn");
                    buildBtn.AddToClassList("pc-btn--cyan");
                    string bLabel = hasBuilding
                        ? $"{Loc("cmd.build", "CONSTRUIR", "BUILD").ToUpperInvariant()} +"
                        : Loc("cmd.build", "CONSTRUIR", "BUILD").ToUpperInvariant();
                    CosmicUi.SetButtonIconAndText(buildBtn, IconBuild, bLabel, 14f, 5f);
                    actions.Add(buildBtn);
                }
            }
        }

        private static string FormatBranchStats(SquadStructureBranch br, int lv)
        {
            switch (br)
            {
                case SquadStructureBranch.Tower:
                    string cosmicTag = lv >= 4 ? Loc("pc.stat_anti_cosmic", " | Anti-Cósmico", " | Anti-Cosmic") : "";
                    return LocFmt("pc.stat_tower",
                        "Dano x{0:0.00} | +{1:0.#}m alc | Splash {2:0.#}m{3}",
                        "DMG x{0:0.00} | +{1:0.#}m rng | Splash {2:0.#}m{3}",
                        SquadStructureUpgradeRules.TowerDamageMultiplier(lv),
                        SquadStructureUpgradeRules.TowerRangeBonus(lv),
                        SquadStructureUpgradeRules.TowerSplashRadius(lv),
                        cosmicTag);
                case SquadStructureBranch.MineRefinery:
                    return LocFmt("pc.stat_refinery",
                        "+{0} carga/viagem | Vel x{1:0.00}",
                        "+{0} carry | Speed x{1:0.00}",
                        SquadStructureUpgradeRules.HarvesterCarryBonus(lv),
                        SquadStructureUpgradeRules.HarvesterSpeedMultiplier(lv));
                case SquadStructureBranch.Citadel:
                    return LocFmt("pc.stat_citadel",
                        "HP x{0:0.00} | +{1:0} Armadura | +{2} Supr.",
                        "HP x{0:0.00} | +{1:0} Armor | +{2} Sup.",
                        SquadStructureUpgradeRules.BuildingHpMultiplier(lv),
                        SquadStructureUpgradeRules.BuildingArmorBonus(lv),
                        SquadStructureUpgradeRules.CitadelSupplyBonus(lv));
                default:
                    return LocFmt("pc.stat_default",
                        "Tropas +{0:0}% HP/Dano | Tier {1}",
                        "Troops +{0:0}% HP/DMG | Tier {1}",
                        (SquadStructureUpgradeRules.TroopWaveStatScale(lv) - 1f) * 100f,
                        lv);
            }
        }

        // ── ABA 2: CLASSES + UNICOS + TATICAS ANU ───────────────────────────

        private void BuildGroundClassesTab(VisualElement parent, SquadPlayerState p, List<SquadUnitDef> fullList)
        {
            var toolbar = new VisualElement();
            toolbar.AddToClassList("pc-filter-toolbar");
            parent.Add(toolbar);

            var filterRow = new VisualElement();
            filterRow.AddToClassList("pc-filter-row");
            filterRow.AddToClassList("pc-filter-row--compact");
            toolbar.Add(filterRow);

            AddFilterBtn(filterRow, LocFmt("pc.filter_all", "TODAS ({0})", "ALL ({0})", fullList.Count), "ALL");
            AddFilterBtn(filterRow, Loc("pc.filter_order", "ORDEM", "ORDER"), "ORDEM");
            AddFilterBtn(filterRow, Loc("pc.filter_balance", "EQUILÍBRIO", "BALANCE"), "EQUILIBRIO");
            AddFilterBtn(filterRow, Loc("pc.filter_chaos", "CAOS", "CHAOS"), "CAOS");
            AddFilterBtn(filterRow, LocFmt("pc.filter_uniques", "ÚNICOS ({0})", "UNIQUES ({0})", SquadConquestCatalog.AnuUniqueClasses.Count), "UNICOS");
            AddFilterBtn(filterRow, Loc("pc.filter_tactical", "TÁTICAS/AA", "TACTICAL/AA"), "TACTICAL");
            AddFilterBtn(filterRow, Loc("pc.filter_unlocked", "DESBLOQUEADAS", "UNLOCKED"), "UNLOCKED");

            var searchWrap = new VisualElement();
            searchWrap.AddToClassList("pc-search-wrap");
            var searchLbl = new Label(Loc("pc.search_label", "BUSCAR:", "SEARCH:"));
            searchLbl.AddToClassList("pc-search-label");
            searchWrap.Add(searchLbl);
            var searchField = new TextField { value = _classSearchQuery };
            searchField.AddToClassList("pc-search-field");
            searchField.RegisterCallback<FocusInEvent>(_ => _searchFocused = true);
            searchField.RegisterCallback<FocusOutEvent>(_ => _searchFocused = false);
            searchField.RegisterValueChangedCallback(evt =>
            {
                _classSearchQuery = evt.newValue ?? "";
                if (_liveGridContainer != null)
                    PopulateGroundClassesGrid(_liveGridContainer, _sim.Player(_human), fullList);
            });
            searchWrap.Add(searchField);
            toolbar.Add(searchWrap);

            _liveGridContainer = new VisualElement();
            _liveGridContainer.AddToClassList("pc-grid-3");
            parent.Add(_liveGridContainer);
            PopulateGroundClassesGrid(_liveGridContainer, p, fullList);
        }

        private void PopulateGroundClassesGrid(VisualElement grid, SquadPlayerState p, List<SquadUnitDef> fullList)
        {
            grid.Clear();
            _liveTrainBtns.Clear();
            int barracksLv = p.GetStructureLevel(SquadStructureBranch.GroundBarracks);
            var barracks = FindPlayerBuilding(SquadStructureBranch.GroundBarracks);
            string q = (_classSearchQuery ?? "").Trim().ToUpperInvariant();

            var uniqueIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var u in SquadConquestCatalog.AnuUniqueClasses) uniqueIds.Add(u.Id);

            int shown = 0;
            foreach (var u in fullList)
            {
                bool isUnique = uniqueIds.Contains(u.Id);
                bool isTactical = u.Id == "anu_inf_stealth" || u.Id == "anu_aa_orbital_flak";
                if (_classFilter == "UNICOS" && !isUnique) continue;
                if (_classFilter == "TACTICAL" && !isTactical) continue;
                if ((_classFilter == "ORDEM" || _classFilter == "EQUILIBRIO" || _classFilter == "CAOS") && (isUnique || isTactical || !MatchesAlignment(u, _classFilter))) continue;
                if (_classFilter == "UNLOCKED" && barracksLv < u.RequiredStructureLevel) continue;
                if (!MatchesUnitSearch(u, q)) continue;
                BuildTroopCard(grid, u, barracks, SquadStructureBranch.GroundBarracks, barracksLv, p.WaveConfig.GroundLineup, isArchon: false);
                shown++;
            }

            if (shown == 0)
            {
                var empty = new Label(Loc("pc.empty_classes",
                    "Nenhuma classe encontrada para o filtro/busca atual.",
                    "No class matches the current filter/search."));
                empty.AddToClassList("pc-card-desc");
                grid.Add(empty);
            }
        }

        private static bool MatchesUnitSearch(SquadUnitDef u, string upperQuery)
        {
            if (string.IsNullOrEmpty(upperQuery)) return true;
            if (u == null) return false;
            if ((u.NamePt ?? "").ToUpperInvariant().Contains(upperQuery)) return true;
            if (LocPt(u.NamePt).ToUpperInvariant().Contains(upperQuery)) return true;
            if ((u.DescriptionPt ?? "").ToUpperInvariant().Contains(upperQuery)) return true;
            if (LocPt(u.DescriptionPt).ToUpperInvariant().Contains(upperQuery)) return true;
            if ((u.Id ?? "").ToUpperInvariant().Contains(upperQuery)) return true;
            if ((u.Hotkey ?? "").ToUpperInvariant().Contains(upperQuery)) return true;
            if (u.Role.ToString().ToUpperInvariant().Contains(upperQuery)) return true;
            if (u.Branch.ToString().ToUpperInvariant().Contains(upperQuery)) return true;
            if (u.Tags != SquadUnitTags.None && u.Tags.ToString().ToUpperInvariant().Contains(upperQuery)) return true;
            if (u.ResolveAltitudeLayer().ToString().ToUpperInvariant().Contains(upperQuery)) return true;
            if (u.AttackType.ToString().ToUpperInvariant().Contains(upperQuery)) return true;
            if (u.ArmorType.ToString().ToUpperInvariant().Contains(upperQuery)) return true;
            return MatchesLocalizedTagKeywords(u, upperQuery);
        }

        private static bool MatchesLocalizedTagKeywords(SquadUnitDef u, string q)
        {
            var layer = u.ResolveAltitudeLayer();
            if (layer == SquadAltitudeLayer.Cosmic && ("CÓSMICA".Contains(q) || "COSMICA".Contains(q))) return true;
            if (layer == SquadAltitudeLayer.Air && ("AÉREA".Contains(q) || "AEREA".Contains(q))) return true;
            if (layer == SquadAltitudeLayer.Ground && "SOLO".Contains(q)) return true;

            var t = u.Tags;
            if ((t & SquadUnitTags.Cloaked) != 0 && "FURTIVO".Contains(q)) return true;
            if ((t & SquadUnitTags.Heroic) != 0 && ("HERÓICO".Contains(q) || "HEROICO".Contains(q))) return true;
            if ((t & SquadUnitTags.ArmoredTag) != 0 && "BLINDADO".Contains(q)) return true;
            if ((t & SquadUnitTags.Mechanical) != 0 && ("MECÂNICO".Contains(q) || "MECANICO".Contains(q))) return true;
            if ((t & SquadUnitTags.Biological) != 0 && ("BIOLÓGICO".Contains(q) || "BIOLOGICO".Contains(q))) return true;
            if ((t & SquadUnitTags.Psionic) != 0 && ("PSIÔNICO".Contains(q) || "PSIONICO".Contains(q))) return true;
            if ((t & SquadUnitTags.MagicImmune) != 0 && "IMUNE".Contains(q)) return true;
            if ((t & SquadUnitTags.Massive) != 0 && "MASSIVO".Contains(q)) return true;
            if ((t & SquadUnitTags.Suicide) != 0 && "SUICIDA".Contains(q)) return true;
            if ((t & SquadUnitTags.Summoned) != 0 && "INVOCADO".Contains(q)) return true;
            if ((t & SquadUnitTags.Hover) != 0 && "FLUTUA".Contains(q)) return true;
            if ((t & SquadUnitTags.AirTransport) != 0 && "TRANSPORTE".Contains(q)) return true;
            if ((t & SquadUnitTags.Detector) != 0 && "DETECTOR".Contains(q)) return true;
            return false;
        }

        private static bool MatchesAlignment(SquadUnitDef u, string filter)
        {
            string d = (u.DescriptionPt ?? "").ToUpperInvariant();
            if (filter == "ORDEM") return d.Contains("ORDEM");
            if (filter == "EQUILIBRIO") return d.Contains("EQUILÍBRIO") || d.Contains("EQUILIBRIO");
            if (filter == "CAOS") return d.Contains("CAOS");
            return true;
        }

        // ── ABA 3: MONSTROS, NAVES, LOTE D & COLETORES WARCRAFT ──────────────

        private void BuildMonstersAndShipsTab(VisualElement parent, SquadPlayerState p, List<SquadUnitDef> monList, List<SquadUnitDef> shipList)
        {
            var monHead = new Label(LocFmt("pc.head_monsters",
                "SANTUÁRIO DE MONSTROS ANU ({0} CRIATURAS & TÁTICAS)",
                "ANU MONSTER SANCTUARY ({0} CREATURES & TACTICALS)",
                monList.Count));
            monHead.AddToClassList("pc-section-heading");
            parent.Add(monHead);

            int monLv = p.GetStructureLevel(SquadStructureBranch.MonsterDen);
            var monDen = FindPlayerBuilding(SquadStructureBranch.MonsterDen);
            var monGrid = new VisualElement();
            monGrid.AddToClassList("pc-grid-3");
            parent.Add(monGrid);
            foreach (var m in monList)
                BuildTroopCard(monGrid, m, monDen, SquadStructureBranch.MonsterDen, monLv, p.WaveConfig.MonsterLineup, false);

            var shipHead = new Label(LocFmt("pc.head_ships",
                "HANGAR ESTELAR ANU ({0} NAVES AÉREAS & CÓSMICAS)",
                "ANU STAR HANGAR ({0} AIR & COSMIC SHIPS)",
                shipList.Count));
            shipHead.AddToClassList("pc-section-heading");
            parent.Add(shipHead);

            int shipLv = p.GetStructureLevel(SquadStructureBranch.ShipHangar);
            var hangar = FindPlayerBuilding(SquadStructureBranch.ShipHangar);
            var shipGrid = new VisualElement();
            shipGrid.AddToClassList("pc-grid-3");
            parent.Add(shipGrid);
            foreach (var s in shipList)
                BuildTroopCard(shipGrid, s, hangar, SquadStructureBranch.ShipHangar, shipLv, p.WaveConfig.ShipLineup, false);

            var workHead = new Label(Loc("pc.head_workers",
                "COLETORES WARCRAFT (ROVER ARANHA | HOVER DRONE | GOLEM INDÍGENA)",
                "WARCRAFT HARVESTERS (SPIDER ROVER | HOVER DRONE | GOLEM)"));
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
                if (wd != null) BuildTroopCard(wGrid, wd, main, SquadStructureBranch.Citadel, refLv, null, false, reqLevelBranch: SquadStructureBranch.MineRefinery);
            }
        }

        private void BuildTroopCard(
            VisualElement parent,
            SquadUnitDef u,
            SquadEntity spawner,
            SquadStructureBranch spawnerBranch,
            int structureLv,
            List<string> waveLineup,
            bool isArchon,
            bool readOnlyIntel = false,
            string creepTierClass = null,
            string creepTierBadgeText = null,
            string creepTierBadgeClass = null,
            SquadStructureBranch? reqLevelBranch = null)
        {
            var card = new VisualElement();
            card.AddToClassList("pc-card");
            card.AddToClassList("pc-card--troop");
            if (isArchon) card.AddToClassList("pc-card--troop-archon");
            if (!string.IsNullOrEmpty(creepTierClass)) card.AddToClassList(creepTierClass);
            AddCardSlotFrame(card, isArchon);
            parent.Add(card);

            var top = new VisualElement();
            top.AddToClassList("pc-row-top");
            card.Add(top);

            var tw = new VisualElement();
            tw.AddToClassList("pc-card-thumb-wrap");
            tw.AddToClassList("pc-card-thumb-wrap--sm");
            if (isArchon) tw.AddToClassList("pc-card-thumb-wrap--archon");
            var img = new VisualElement();
            img.AddToClassList("pc-card-thumb");
            var tex = !string.IsNullOrEmpty(u.PortraitPath) ? Resources.Load<Texture2D>(u.PortraitPath) : null;
            if (tex != null) img.style.backgroundImage = new StyleBackground(tex);
            tw.Add(img);
            top.Add(tw);

            var info = new VisualElement();
            info.AddToClassList("pc-card-body");
            top.Add(info);

            string unitDisplayName = LocPt(u.NamePt);
            var titleRow = new VisualElement();
            titleRow.AddToClassList("pc-card-title-row");
            var nameLbl = new Label(unitDisplayName);
            nameLbl.AddToClassList("pc-card-title");
            if (isArchon) nameLbl.AddToClassList("pc-card-title--archon");
            titleRow.Add(nameLbl);

            AddAltitudeLayerBadge(titleRow, u.ResolveAltitudeLayer());

            if (!string.IsNullOrEmpty(creepTierBadgeText))
            {
                var tierBadge = new Label(creepTierBadgeText);
                tierBadge.AddToClassList("pc-creep-tier-badge");
                if (!string.IsNullOrEmpty(creepTierBadgeClass)) tierBadge.AddToClassList(creepTierBadgeClass);
                titleRow.Add(tierBadge);
            }
            info.Add(titleRow);

            var effectiveBranch = reqLevelBranch ?? (u.Role == SquadUnitRole.Worker ? SquadStructureBranch.MineRefinery : spawnerBranch);
            string lvReqFmt = LocFmt("hud.level_fmt", "Nv.{0}", "Lv.{0}", u.RequiredStructureLevel);
            string reqLabel = u.Role == SquadUnitRole.Worker && u.RequiredStructureLevel > 1
                ? $"{FormatBranchShortLabel(effectiveBranch)} {lvReqFmt}+"
                : $"{lvReqFmt}+";
            var meta = new Label(LocFmt("pc.troop_meta",
                "HP {0:0} | DMG {1} | Alc {2:0.#}m | {3}",
                "HP {0:0} | DMG {1} | Rng {2:0.#}m | {3}",
                u.MaxHp, u.Damage, u.AttackRange, reqLabel));
            meta.AddToClassList("pc-card-meta");
            info.Add(meta);

            if (!readOnlyIntel)
            {
                var costRow = new VisualElement();
                costRow.AddToClassList("pc-cost-row");
                AddCostBadge(costRow, IconCrystal, $"{u.CostMinerals}");
                if (u.CostMetals > 0) AddCostBadge(costRow, IconMetal, $"{u.CostMetals}");
                AddCostBadge(costRow, IconSupply, $"{u.Supply}");
                info.Add(costRow);
            }
            else if (u.XpValue > 0 || u.BountyMinerals > 0)
            {
                var bRow = new VisualElement();
                bRow.AddToClassList("pc-cost-row");
                AddCostBadge(bRow, IconStar, $"{u.XpValue} XP");
                AddCostBadge(bRow, IconCrystal, $"+{u.BountyMinerals}");
                info.Add(bRow);
            }

            // Badges SC2 Tags + Spell / Divine
            AddUnitTagsAndCombatTypesRow(card, u.Tags, u.AttackType, u.ArmorType, isArchon);

            // Contra-ataque / Armadura
            var counter = new Label(
                $"{FormatAttackCounterSummary(u.AttackType)} | {FormatArmorStrengthSummary(u.ArmorType)}");
            counter.AddToClassList("pc-counter-line");
            card.Add(counter);

            var desc = new Label(LocPt(u.DescriptionPt));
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
                    if (isArchon) chip.AddToClassList("pc-skill-chip-row--archon");
                    AddPngIcon(chip, IconStar, 11f);
                    var chipTxt = new Label(LocPt(ab.NamePt));
                    chipTxt.AddToClassList("pc-skill-chip-text");
                    if (isArchon) chipTxt.AddToClassList("pc-skill-chip-text--archon");
                    chip.Add(chipTxt);
                    skRow.Add(chip);
                }
                card.Add(skRow);
            }

            if (readOnlyIntel) return;

            bool unlocked = structureLv >= u.RequiredStructureLevel;
            var actRow = new VisualElement();
            actRow.AddToClassList("pc-actions-row");
            actRow.AddToClassList("pc-actions-row--wrap");
            card.Add(actRow);

            var uidLocal = u.Id;
            var canTrain = spawner != null ? _sim.CanTrain(spawner, uidLocal) : SquadCommandResult.MissingRequirement;

            var train1Btn = new Button(() => TrainBatch(spawner, spawnerBranch, uidLocal, unitDisplayName, 1));
            train1Btn.AddToClassList("pc-btn");
            train1Btn.AddToClassList("pc-btn--batch");
            train1Btn.AddToClassList(canTrain == SquadCommandResult.Ok ? "pc-btn--cyan" : "pc-btn--disabled");
            train1Btn.text = !unlocked ? reqLabel : "+1";
            train1Btn.SetEnabled(canTrain == SquadCommandResult.Ok);
            _liveTrainBtns.Add((train1Btn, spawnerBranch, uidLocal, "pc-btn--cyan"));
            actRow.Add(train1Btn);

            var train5Btn = new Button(() => TrainBatch(spawner, spawnerBranch, uidLocal, unitDisplayName, 5));
            train5Btn.AddToClassList("pc-btn");
            train5Btn.AddToClassList("pc-btn--batch");
            train5Btn.AddToClassList(canTrain == SquadCommandResult.Ok ? "pc-btn--gold" : "pc-btn--disabled");
            train5Btn.text = "+5";
            train5Btn.SetEnabled(canTrain == SquadCommandResult.Ok);
            _liveTrainBtns.Add((train5Btn, spawnerBranch, uidLocal, "pc-btn--gold"));
            actRow.Add(train5Btn);

            if (waveLineup != null)
            {
                bool inWave = waveLineup.Contains(uidLocal);
                var waveBtn = new Button(() =>
                {
                    if (waveLineup.Contains(uidLocal))
                    {
                        if (waveLineup.Count > 1) waveLineup.Remove(uidLocal);
                        SetFeedback(LocFmt("pc.wave_removed",
                            "{0} removido da escalação automática de ondas.",
                            "{0} removed from auto wave roster.",
                            unitDisplayName), false);
                    }
                    else
                    {
                        waveLineup.Add(uidLocal);
                        SetFeedback(LocFmt("pc.wave_added",
                            "{0} ativado nas ondas automáticas das 3 rotas!",
                            "{0} added to auto waves across 3 lanes!",
                            unitDisplayName), false);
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
                SetFeedback(LocFmt("pc.queued_fmt",
                    "{0}x {1} adicionado à fila global de produção!",
                    "{0}x {1} queued in global production!",
                    queued, unitName), false);
            else
                SetFeedback(FormatCommandResult(lastErr), true);
            RebuildUi();
        }

        // ── ABA 4: TECH TREE TIER 1->5, BASES, PRESETS & ECONOMIA/MIN ────────

        private void BuildTechTreeAndBasesTab(VisualElement parent, SquadPlayerState p)
        {
            var econHead = new Label(Loc("pc.head_econ",
                "ECONOMIA & TELEMETRIA EM TEMPO REAL",
                "ECONOMY & REAL-TIME TELEMETRY"));
            econHead.AddToClassList("pc-section-heading");
            parent.Add(econHead);

            var econ = SquadTechTreeAndCounterRules.ComputeEconomy(_sim, _human);
            var econGrid = new VisualElement();
            econGrid.AddToClassList("pc-econ-grid");
            parent.Add(econGrid);

            float upMult = econ.UpkeepMultiplier;
            int upPct = Mathf.RoundToInt(upMult * 100f);
            string upIcon = upMult >= 0.99f ? IconUpkeepNone : upMult >= 0.65f ? IconUpkeepLow : IconUpkeepHigh;
            string upLabel = string.IsNullOrEmpty(econ.UpkeepBandLabel)
                ? Loc("pc.econ_upkeep_income", "RENDA UPKEEP", "UPKEEP INCOME")
                : LocFmt("pc.econ_upkeep_band", "UPKEEP ({0})", "UPKEEP ({0})", LocPt(econ.UpkeepBandLabel));

            AddEconCard(econGrid, IconCrystal, $"{econ.MineralsPerMin}/min", Loc("pc.econ_crystals", "CRISTAIS ESTIM.", "EST. CRYSTALS"), false);
            AddEconCard(econGrid, IconMetal, $"{econ.MetalsPerMin}/min", Loc("pc.econ_metal", "METAL ESTIM.", "EST. METAL"), false);
            AddEconCard(econGrid, upIcon, $"{upPct}%", upLabel, upMult < 0.99f);
            AddEconCard(econGrid, IconWorker, $"{econ.ActiveMiners}", Loc("pc.econ_miners", "COLETORES ATIVOS", "ACTIVE MINERS"), false);
            AddEconCard(econGrid, econ.IdleWorkers > 0 ? IconWarning : IconWorker, $"{econ.IdleWorkers}", Loc("pc.econ_idle", "OCIOSOS [.]", "IDLE [.]"), econ.IdleWorkers > 0);
            AddEconCard(econGrid, IconArmy, $"{econ.TotalArmyUnits}", Loc("pc.econ_army", "UNIDADES COMBATE", "COMBAT UNITS"), false);
            AddEconCard(econGrid, IconStar, $"{econ.HeroCount}", Loc("pc.econ_heroes", "CAMPEÕES ATIVOS", "ACTIVE HEROES"), false);

            var presetHead = new Label(Loc("pc.head_presets",
                "PRESETS DE COMPOSIÇÃO DE ONDA (ESTILO LOL/SC2)",
                "WAVE COMPOSITION PRESETS (LOL/SC2)"));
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
                    SetFeedback(LocFmt("pc.preset_changed",
                        "Preset de onda alterado para: {0}.",
                        "Wave preset switched to: {0}.",
                        FormatWavePresetLabel(captured)), false);
                    RebuildUi();
                });
                b.AddToClassList("pc-preset-btn");
                if (active) b.AddToClassList("pc-preset-btn--active");
                string pIcon = preset == SquadWavePreset.AirSuperiority ? IconAirUnit
                    : preset == SquadWavePreset.HeroEscort ? IconStar
                    : preset == SquadWavePreset.Siege ? IconUpgrade
                    : preset == SquadWavePreset.Rush ? IconWave
                    : IconArmy;
                CosmicUi.SetButtonIconAndText(b, pIcon, FormatWavePresetLabel(preset), 14f, 6f);
                presetRow.Add(b);
            }

            var techHead = new Label(Loc("pc.head_tech_tree",
                "ÁRVORE TECNOLÓGICA ANU (TIER 1 a TIER 5)",
                "ANU TECH TREE (TIER 1 to TIER 5)"));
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
                var ch = new Label(LocFmt("hud.tier_fmt", "TIER {0}", "TIER {0}", tier).ToUpperInvariant());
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
                        var nm = new Label(LocPt(node.NamePt));
                        nm.AddToClassList("pc-tech-node-name");
                        top.Add(nm);
                        string stIcon = node.IsCompleted ? IconCheck : node.IsBuilding ? IconBuild : node.IsUnlocked ? IconUpgrade : IconWarning;
                        AddPngIcon(top, stIcon, 14f);
                        card.Add(top);

                        var meta = new Label($"{LocPt(node.BranchNamePt)} | {LocFmt("hud.level_fmt", "Nv.{0}", "Lv.{0}", node.Level)}/{node.MaxLevel}");
                        meta.AddToClassList("pc-tech-node-meta");
                        card.Add(meta);

                        if (!string.IsNullOrEmpty(node.RequiresTextPt) && !node.IsCompleted)
                        {
                            var req = new Label($"Req: {LocPt(node.RequiresTextPt)}");
                            req.AddToClassList("pc-tech-node-req");
                            card.Add(req);
                        }
                        col.Add(card);
                    }
                }
                if (countInTier == 0)
                {
                    var empty = new Label(Loc("pc.tech_empty_tier", "Sem nós neste Tier", "No nodes in this Tier"));
                    empty.AddToClassList("pc-tech-node-meta");
                    col.Add(empty);
                }
                board.Add(col);
            }

            var buildHead = new Label(Loc("pc.head_quick_build",
                "CONSTRUÇÃO RÁPIDA DE ESTRUTURAS (MODO GHOST PLACEMENT 3D)",
                "QUICK CONSTRUCTION (ENTERS 3D GHOST PLACEMENT)"));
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
                AddCardSlotFrame(card, false);

                var nm = new Label(LocPt(def.NamePt));
                nm.AddToClassList("pc-card-title");
                card.Add(nm);

                var desc = new Label(LocPt(def.DescriptionPt));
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
                    string reqName = reqDef != null ? LocPt(reqDef.NamePt) : def.RequiresBuilding;
                    var reqLbl = new Label(LocFmt("pc.requires_fmt", "Requer: {0}", "Requires: {0}", reqName));
                    reqLbl.AddToClassList("pc-tech-node-req");
                    card.Add(reqLbl);
                }

                string capturedBid = def.Id;
                var bNow = new Button(() => RequestBuildStructure(capturedBid));
                bNow.AddToClassList("pc-btn");
                bNow.AddToClassList("pc-btn-build-now");
                bNow.AddToClassList(hasReq && canAfford ? "pc-btn--emerald" : "pc-btn--disabled");
                CosmicUi.SetButtonIconAndText(bNow, IconBuild,
                    Loc("pc.build_now", "CONSTRUIR AGORA", "BUILD NOW"), 14f, 6f);
                bNow.SetEnabled(hasReq && canAfford);
                _liveBuildBtns.Add((bNow, capturedBid));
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

        // ── ABA 5: BASE ARCONDE, 6 GENERAIS + 13 EXCL. + 4 LOTE D + 11 MON. + 5 NAVES ──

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
                ? LocFmt("pc.archon_citadel_status",
                    "CIDADELA CATEDRAL ARCONDE: {0}/{1} HP (Nv.{2})  |  Torres Espinho: {3} (Nv.{4})  |  Ondas Arconde: #{5}",
                    "ARCHON CATHEDRAL CITADEL: {0}/{1} HP (Lv.{2})  |  Spires: {3} (Lv.{4})  |  Waves: #{5}",
                    Mathf.CeilToInt(citadel.Hp),
                    Mathf.CeilToInt(citadel.MaxHp),
                    ep.GetStructureLevel(SquadStructureBranch.Citadel),
                    enemyTowers,
                    ep.GetStructureLevel(SquadStructureBranch.Tower),
                    ep.WaveConfig.WavesDispatched)
                : Loc("archon.citadel_destroyed", "CIDADELA ARCONDE DESTRUÍDA!", "ARCHON CITADEL DESTROYED!").ToUpperInvariant();
            var banner = new VisualElement();
            banner.AddToClassList("pc-status-banner");
            banner.AddToClassList("pc-archon-banner-flex");
            AddPngIcon(banner, IconArchonGate, 20f);
            var bannerLbl = new Label(citStatus);
            bannerLbl.AddToClassList("pc-archon-banner-text");
            banner.Add(bannerLbl);
            headerRow.Add(banner);

            var visitBtn = new Button(HandleVisitArchonBase);
            visitBtn.AddToClassList("pc-btn");
            visitBtn.AddToClassList("pc-btn--archon-cta");
            CosmicUi.SetButtonIconAndText(visitBtn, IconArchonGate,
                Loc("modal.visit_archon_base", "DESAFIAR BASE ARCONDE", "CHALLENGE ARCHON BASE").ToUpperInvariant(), 18f, 7f);
            headerRow.Add(visitBtn);

            // 1. 6 Generais Arcondes
            var genHead = new Label(LocFmt("pc.head_archon_generals",
                "GENERAIS ESPECIAIS DO IMPÉRIO ARCONDE ({0} COMANDANTES)",
                "ARCHON EMPIRE GENERALS ({0} COMMANDERS)",
                SquadConquestCatalog.ArchonGenerals.Count));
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
                AddCardSlotFrame(card, true);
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

                string genKeyPrefix = string.IsNullOrEmpty(gen.GeneralId) ? null : "general." + gen.GeneralId;
                var title = new Label($"{LocPt(gen.NamePt, genKeyPrefix != null ? genKeyPrefix + ".name" : null)} - {LocPt(gen.TitlePt, genKeyPrefix != null ? genKeyPrefix + ".title" : null)}");
                title.AddToClassList("pc-card-title");
                title.AddToClassList("pc-card-title--archon");
                body.Add(title);

                string liveTag = live == null
                    ? Loc("pc.gen_reserve", "RESERVA IMPERIAL (Outro Planeta)", "IMPERIAL RESERVE (Other Planet)")
                    : live.HeroDead
                        ? LocFmt("pc.gen_reviving", "ABATIDO | Renasce no Altar em {0}s", "DEFEATED | Revives in {0}s", Mathf.CeilToInt(live.ReviveTimer))
                        : LocFmt("pc.gen_live", "EM CAMPO (Nv.{0}) | HP {1}/{2}", "IN BATTLE (Lv.{0}) | HP {1}/{2}", live.Level, Mathf.CeilToInt(live.Hp), Mathf.CeilToInt(live.MaxHp));
                var meta = new Label($"{LocPt(gen.RolePt, genKeyPrefix != null ? genKeyPrefix + ".role" : null)}  |  {liveTag}");
                meta.AddToClassList("pc-card-meta");
                body.Add(meta);

                if (gen.HeroDef?.Body != null)
                    AddUnitTagsAndCombatTypesRow(body, gen.HeroDef.Body.Tags, gen.HeroDef.Body.AttackType, gen.HeroDef.Body.ArmorType, true);

                var lore = new Label(LocPt(gen.LorePt, genKeyPrefix != null ? genKeyPrefix + ".lore" : null));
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
                    string abKey = string.IsNullOrEmpty(ab.SkillId) ? null : "skill." + ab.SkillId + ".name";
                    var chipTxt = new Label(LocPt(ab.NamePt, abKey));
                    chipTxt.AddToClassList("pc-skill-chip-text");
                    chipTxt.AddToClassList("pc-skill-chip-text--archon");
                    chip.Add(chipTxt);
                    skRow.Add(chip);
                }
                body.Add(skRow);
            }

            // 2. 13 Exclusivas Arconde
            var exclHead = new Label(LocFmt("pc.head_archon_excl",
                "TROPAS EXCLUSIVAS DO IMPÉRIO ARCONDE ({0})",
                "ARCHON EXCLUSIVE TROOPS ({0})",
                SquadExpandedRosterCatalog.ArchonExclusiveUnits.Count));
            exclHead.AddToClassList("pc-section-heading");
            parent.Add(exclHead);
            var exclGrid = new VisualElement();
            exclGrid.AddToClassList("pc-grid-3");
            parent.Add(exclGrid);
            foreach (var u in SquadExpandedRosterCatalog.ArchonExclusiveUnits)
                BuildTroopCard(exclGrid, u, null, SquadStructureBranch.GroundBarracks, 5, null, true, readOnlyIntel: true);

            // 3. 4 Lote D Arconde (Combate Vertical Ground/Air/Cosmic)
            var lotDArchon = new List<SquadUnitDef>();
            foreach (var u in SquadExpandedRosterCatalog.LotDVerticalCombatUnits)
                if (u != null && u.Faction == SquadFaction.Void) lotDArchon.Add(u);
            var lotDHead = new Label(LocFmt("pc.head_archon_lotd",
                "ARCONDE — LOTE D COMBATE VERTICAL ({0})",
                "ARCHON LOT D VERTICAL UNITS ({0})",
                lotDArchon.Count));
            lotDHead.AddToClassList("pc-section-heading");
            parent.Add(lotDHead);
            var lotDGrid = new VisualElement();
            lotDGrid.AddToClassList("pc-grid-3");
            parent.Add(lotDGrid);
            foreach (var u in lotDArchon)
                BuildTroopCard(lotDGrid, u, null, SquadStructureBranch.ShipHangar, 5, null, true, readOnlyIntel: true);

            // 4. 11 Monstros Corrompidos Arconde
            var monHead = new Label(LocFmt("pc.head_archon_monsters",
                "MONSTROS CORROMPIDOS DA FOSSA ARCONDE ({0})",
                "ARCHON ABYSSAL MONSTERS ({0})",
                SquadConquestCatalog.ArchonMonsters.Count));
            monHead.AddToClassList("pc-section-heading");
            parent.Add(monHead);
            var monGrid = new VisualElement();
            monGrid.AddToClassList("pc-grid-3");
            parent.Add(monGrid);
            foreach (var u in SquadConquestCatalog.ArchonMonsters)
                BuildTroopCard(monGrid, u, null, SquadStructureBranch.MonsterDen, 5, null, true, readOnlyIntel: true);

            // 5. 5 Naves da Armada Arconde
            var shipHead = new Label(LocFmt("pc.head_archon_ships",
                "NAVES DA ARMADA ORBITAL ARCONDE ({0})",
                "ARCHON ARMADA SHIPS ({0})",
                SquadConquestCatalog.ArchonShips.Count));
            shipHead.AddToClassList("pc-section-heading");
            parent.Add(shipHead);
            var shipGrid = new VisualElement();
            shipGrid.AddToClassList("pc-grid-3");
            parent.Add(shipGrid);
            foreach (var u in SquadConquestCatalog.ArchonShips)
                BuildTroopCard(shipGrid, u, null, SquadStructureBranch.ShipHangar, 5, null, true, readOnlyIntel: true);
        }

        // ── ABA 6: BESTIARIO / 60 CREEPS (Verde / Laranja / Vermelho / Boss) ─

        private void BuildBestiaryTab(VisualElement parent, List<SquadUnitDef> allCreeps)
        {
            var toolbar = new VisualElement();
            toolbar.AddToClassList("pc-filter-toolbar");
            parent.Add(toolbar);

            var filterRow = new VisualElement();
            filterRow.AddToClassList("pc-filter-row");
            filterRow.AddToClassList("pc-filter-row--compact");
            toolbar.Add(filterRow);

            AddCreepFilterBtn(filterRow, LocFmt("pc.creep_all", "TODOS ({0})", "ALL ({0})", allCreeps.Count), "ALL");
            AddCreepFilterBtn(filterRow, Loc("pc.creep_green", "VERDE (Nv.1-2)", "GREEN (Lv.1-2)"), "GREEN");
            AddCreepFilterBtn(filterRow, Loc("pc.creep_orange", "LARANJA (Nv.3-5)", "ORANGE (Lv.3-5)"), "ORANGE");
            AddCreepFilterBtn(filterRow, Loc("pc.creep_red", "VERMELHO (Nv.6-7)", "RED (Lv.6-7)"), "RED");
            AddCreepFilterBtn(filterRow, Loc("pc.creep_boss", "BOSS (Nv.8+)", "BOSS (Lv.8+)"), "BOSS");

            var searchWrap = new VisualElement();
            searchWrap.AddToClassList("pc-search-wrap");
            var searchLbl = new Label(Loc("pc.search_label", "BUSCAR:", "SEARCH:"));
            searchLbl.AddToClassList("pc-search-label");
            searchWrap.Add(searchLbl);
            var searchField = new TextField { value = _bestiarySearchQuery };
            searchField.AddToClassList("pc-search-field");
            searchField.RegisterCallback<FocusInEvent>(_ => _searchFocused = true);
            searchField.RegisterCallback<FocusOutEvent>(_ => _searchFocused = false);
            searchField.RegisterValueChangedCallback(evt =>
            {
                _bestiarySearchQuery = evt.newValue ?? "";
                if (_liveGridContainer != null)
                    PopulateBestiaryGrid(_liveGridContainer, allCreeps);
            });
            searchWrap.Add(searchField);
            toolbar.Add(searchWrap);

            _liveGridContainer = new VisualElement();
            _liveGridContainer.AddToClassList("pc-grid-3");
            parent.Add(_liveGridContainer);
            PopulateBestiaryGrid(_liveGridContainer, allCreeps);
        }

        private void PopulateBestiaryGrid(VisualElement grid, List<SquadUnitDef> allCreeps)
        {
            grid.Clear();
            string q = (_bestiarySearchQuery ?? "").Trim().ToUpperInvariant();
            int shown = 0;

            foreach (var c in allCreeps)
            {
                string tierKey = ResolveCreepTierKey(c.Level);
                if (_creepTierFilter != "ALL" && tierKey != _creepTierFilter) continue;
                if (!MatchesUnitSearch(c, q)) continue;

                string cardCls = tierKey == "BOSS" ? "pc-card--creep-boss"
                    : tierKey == "RED" ? "pc-card--creep-red"
                    : tierKey == "ORANGE" ? "pc-card--creep-orange"
                    : "pc-card--creep-green";
                string badgeCls = tierKey == "BOSS" ? "pc-creep-tier-badge--boss"
                    : tierKey == "RED" ? "pc-creep-tier-badge--red"
                    : tierKey == "ORANGE" ? "pc-creep-tier-badge--orange"
                    : "pc-creep-tier-badge--green";
                string badgeTxt = tierKey == "BOSS" ? LocFmt("pc.badge_boss", "BOSS Nv.{0}", "BOSS Lv.{0}", c.Level)
                    : tierKey == "RED" ? LocFmt("pc.badge_red", "VERM. Nv.{0}", "RED Lv.{0}", c.Level)
                    : tierKey == "ORANGE" ? LocFmt("pc.badge_orange", "LAR. Nv.{0}", "ORANGE Lv.{0}", c.Level)
                    : LocFmt("pc.badge_green", "VERDE Nv.{0}", "GREEN Lv.{0}", c.Level);

                BuildTroopCard(grid, c, null, SquadStructureBranch.MonsterDen, 5, null,
                    isArchon: tierKey == "BOSS", readOnlyIntel: true,
                    creepTierClass: cardCls, creepTierBadgeText: badgeTxt, creepTierBadgeClass: badgeCls);
                shown++;
            }

            if (shown == 0)
            {
                var empty = new Label(Loc("pc.empty_creeps",
                    "Nenhuma criatura encontrada para o filtro atual.",
                    "No creeps found for current filter."));
                empty.AddToClassList("pc-card-desc");
                grid.Add(empty);
            }
        }

        private static string ResolveCreepTierKey(int level)
        {
            if (level >= 8) return "BOSS";
            if (level >= 6) return "RED";
            if (level >= 3) return "ORANGE";
            return "GREEN";
        }

        private void HandleVisitArchonBase()
        {
            if (OnRequestVisitArchonBase != null)
            {
                Close();
                OnRequestVisitArchonBase.Invoke();
                return;
            }
            if (SquadBattleLauncher.LaunchArchonBase())
            {
                Close();
                return;
            }
            SetFeedback(Loc("conquest.archon_scene_missing",
                "Cena Scene_ArchonBase ainda não registrada no BuildSettings.",
                "Scene_ArchonBase is not registered in BuildSettings."), true);
            RebuildUi();
        }

        // ── Strip de Fila Global de Producao ao Vivo ─────────────────────────

        private void BuildGlobalQueueStrip(VisualElement shell)
        {
            var strip = new VisualElement();
            strip.AddToClassList("pc-global-queue-strip");
            shell.Add(strip);

            var head = new VisualElement();
            head.AddToClassList("pc-global-queue-head");
            AddPngIcon(head, IconWave, 16f);
            var hLbl = new Label(Loc("pc.global_queue_head",
                "FILA GLOBAL\n(CLIQUE CANCELA 100%)",
                "GLOBAL QUEUE\n(CLICK CANCELS 100%)"));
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
                var empty = new Label(Loc("pc.global_queue_empty",
                    "Nenhum item em produção nas estruturas ANU.",
                    "No items in ANU production queues."));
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
                        string itemDisplayName = LocPt(item.ItemNamePt);
                        SetFeedback(LocFmt("pc.queue_cancelled",
                            "Cancelado: {0} (reembolso 100%).",
                            "Cancelled: {0} (100% refund).",
                            itemDisplayName), false);
                        RebuildUi();
                    }
                });
                chip.AddToClassList("pc-queue-chip");
                var lbl = new Label($"{LocPt(item.ItemNamePt)} ({Mathf.RoundToInt(item.Progress01 * 100f)}%)");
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

        // ── Helpers de Badges (Layer, UnitTags, Spell/Divine, CardSlotFrame) ─

        private static string FormatUpkeepText(float mult)
        {
            int pct = Mathf.RoundToInt(Mathf.Clamp01(mult) * 100f);
            string band = pct >= 99
                ? Loc("pc.upkeep_none", "LIVRE", "NONE")
                : pct >= 65
                    ? Loc("pc.upkeep_low", "BAIXO", "LOW")
                    : Loc("pc.upkeep_high", "ALTO", "HIGH");
            return $"Upkeep: {pct}% ({band})";
        }

        private static void AddCardSlotFrame(VisualElement card, bool isArchon)
        {
            var sf = new VisualElement { pickingMode = PickingMode.Ignore };
            sf.AddToClassList("pc-card-slot-frame");
            if (isArchon) sf.AddToClassList("pc-card-slot-frame--archon");
            card.Add(sf);
        }

        private static void AddAltitudeLayerBadge(VisualElement parent, SquadAltitudeLayer layer)
        {
            var badge = new VisualElement();
            badge.AddToClassList("pc-layer-badge");
            string icon, cls, txtCls, label;
            if (layer == SquadAltitudeLayer.Cosmic)
            {
                icon = IconLayerCosmic; cls = "pc-layer-badge--cosmic"; txtCls = "pc-layer-badge-text--cosmic";
                label = Loc("pc.layer_cosmic", "CÓSMICA", "COSMIC");
            }
            else if (layer == SquadAltitudeLayer.Air)
            {
                icon = IconLayerAir; cls = "pc-layer-badge--air"; txtCls = "pc-layer-badge-text--air";
                label = Loc("pc.layer_air", "AÉREA", "AIR");
            }
            else
            {
                icon = IconLayerGround; cls = "pc-layer-badge--ground"; txtCls = "pc-layer-badge-text--ground";
                label = Loc("pc.layer_ground", "SOLO", "GROUND");
            }
            badge.AddToClassList(cls);
            AddPngIcon(badge, icon, 11f);
            var lbl = new Label(label);
            lbl.AddToClassList("pc-layer-badge-text");
            lbl.AddToClassList(txtCls);
            badge.Add(lbl);
            parent.Add(badge);
        }

        private static void AddUnitTagsAndCombatTypesRow(VisualElement parent, SquadUnitTags tags, SquadAttackType atkType, SquadArmorType armType, bool isArchon)
        {
            bool hasSpecialType = atkType == SquadAttackType.Spell || armType == SquadArmorType.Divine;
            if (tags == SquadUnitTags.None && !hasSpecialType) return;

            var row = new VisualElement();
            row.AddToClassList("pc-tags-row");

            if (atkType == SquadAttackType.Spell)
            {
                var sb = new VisualElement();
                sb.AddToClassList("pc-combat-type-badge");
                sb.AddToClassList("pc-combat-type-badge--spell");
                AddPngIcon(sb, IconAtkSpell, 11f);
                var sl = new Label(Loc("pc.atk_spell", "MAGIA", "SPELL"));
                sl.AddToClassList("pc-unit-tag-text");
                sb.Add(sl);
                row.Add(sb);
            }
            if (armType == SquadArmorType.Divine)
            {
                var db = new VisualElement();
                db.AddToClassList("pc-combat-type-badge");
                db.AddToClassList("pc-combat-type-badge--divine");
                AddPngIcon(db, IconArmDivine, 11f);
                var dl = new Label(Loc("pc.arm_divine", "DIVINA", "DIVINE"));
                dl.AddToClassList("pc-unit-tag-text");
                db.Add(dl);
                row.Add(db);
            }

            int added = 0;
            void TryAdd(SquadUnitTags flag, string iconName, string key, string pt, string eng)
            {
                if (added >= 6 || (tags & flag) == 0) return;
                var chip = new VisualElement();
                chip.AddToClassList("pc-unit-tag-chip");
                if (isArchon) chip.AddToClassList("pc-unit-tag-chip--archon");
                AddPngIcon(chip, IconsBasePath + iconName, 10f);
                var lbl = new Label(Loc(key, pt, eng));
                lbl.AddToClassList("pc-unit-tag-text");
                chip.Add(lbl);
                row.Add(chip);
                added++;
            }

            TryAdd(SquadUnitTags.Detector, "icon_pc_tag_detector", "pc.tag_detector", "DETECTOR", "DETECTOR");
            TryAdd(SquadUnitTags.Cloaked, "icon_pc_tag_cloaked", "pc.tag_cloaked", "FURTIVO", "CLOAKED");
            TryAdd(SquadUnitTags.MagicImmune, "icon_pc_tag_magic_immune", "pc.tag_magic_immune", "IMUNE MAG.", "MAGIC IMM.");
            TryAdd(SquadUnitTags.Heroic, "icon_pc_tag_heroic", "pc.tag_heroic", "HERÓICO", "HEROIC");
            TryAdd(SquadUnitTags.Massive, "icon_pc_tag_massive", "pc.tag_massive", "MASSIVO", "MASSIVE");
            TryAdd(SquadUnitTags.Suicide, "icon_pc_tag_suicide", "pc.tag_suicide", "SUICIDA", "SUICIDE");
            TryAdd(SquadUnitTags.AirTransport, "icon_pc_tag_transport", "pc.tag_transport", "TRANSP.", "TRANSP.");
            TryAdd(SquadUnitTags.Psionic, "icon_pc_tag_psionic", "pc.tag_psionic", "PSIÔNICO", "PSIONIC");
            TryAdd(SquadUnitTags.Mechanical, "icon_pc_tag_mechanical", "pc.tag_mechanical", "MEC.", "MECH.");
            TryAdd(SquadUnitTags.Biological, "icon_pc_tag_biological", "pc.tag_biological", "BIO.", "BIO.");
            TryAdd(SquadUnitTags.ArmoredTag, "icon_pc_tag_armored", "pc.tag_armored", "BLIND.", "ARMOR.");
            TryAdd(SquadUnitTags.LightTag, "icon_pc_tag_light", "pc.tag_light", "LEVE", "LIGHT");
            TryAdd(SquadUnitTags.Structure, "icon_pc_tag_structure", "pc.tag_structure", "ESTRUT.", "STRUCT.");
            TryAdd(SquadUnitTags.Summoned, "icon_pc_tag_summoned", "pc.tag_summoned", "INVOC.", "SUMMON.");
            TryAdd(SquadUnitTags.Hover, "icon_pc_tag_hover", "pc.tag_hover", "FLUTUA", "HOVER");

            parent.Add(row);
        }

        // ── Helpers Gerais ───────────────────────────────────────────────────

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
            return AddResPillWithIcon(parent, iconPath, text, rowMod, txtMod, out _, out _);
        }

        private static Label AddResPillWithIcon(VisualElement parent, string iconPath, string text, string rowMod, string txtMod, out VisualElement row, out VisualElement icon)
        {
            row = new VisualElement();
            row.AddToClassList("pc-res-pill-row");
            if (!string.IsNullOrEmpty(rowMod)) row.AddToClassList(rowMod);
            icon = CosmicUi.CreateInlineImageIcon(iconPath, 16f, "pc_inline_icon");
            if (icon != null) row.Add(icon);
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
            b.AddToClassList("pc-tab-btn--compact");
            if (_activeTab == tab)
                b.AddToClassList(archonStyle ? "pc-tab-btn--archon-active" : techStyle ? "pc-tab-btn--tech-active" : "pc-tab-btn--active");
            CosmicUi.SetButtonIconAndText(b, iconPath, label, 14f, 4f);
            parent.Add(b);
        }

        private void AddFilterBtn(VisualElement parent, string label, string filter)
        {
            var b = new Button(() => { _classFilter = filter; RebuildUi(); }) { text = label };
            b.AddToClassList("pc-filter-pill");
            if (_classFilter == filter) b.AddToClassList("pc-filter-pill--active");
            parent.Add(b);
        }

        private void AddCreepFilterBtn(VisualElement parent, string label, string filter)
        {
            var b = new Button(() => { _creepTierFilter = filter; RebuildUi(); }) { text = label };
            b.AddToClassList("pc-filter-pill");
            if (_creepTierFilter == filter) b.AddToClassList("pc-filter-pill--active");
            parent.Add(b);
        }

        private void AddLaneBtn(VisualElement parent, string label, SquadLaneId lane)
        {
            var cfg = _sim.Player(_human).WaveConfig;
            var b = new Button(() =>
            {
                cfg.FocusLane = lane;
                SetFeedback(lane == SquadLaneId.All
                    ? Loc("pc.lane_feedback_all",
                        "Ondas automáticas divididas nas 3 rotas (Topo, Meio e Baixo).",
                        "Auto waves split across all 3 lanes (Top, Mid, Bot).")
                    : LocFmt("pc.lane_feedback_one",
                        "Foco total de ondas concentrado na rota: {0}!",
                        "All auto waves focused on lane: {0}!",
                        label), false);
                RebuildUi();
            })
            { text = label };
            b.AddToClassList("pc-filter-pill");
            if (cfg.FocusLane == lane) b.AddToClassList("pc-filter-pill--active");
            parent.Add(b);
        }

        private static string FormatCommandResult(SquadCommandResult r)
        {
            if (ActiveLang == GameLanguage.BR)
                return SquadCommandResultText.Pt(r);
            switch (r)
            {
                case SquadCommandResult.NotEnoughMinerals:
                    return Loc("err.insufficient_resources", "Cristais insuficientes.", "Insufficient crystals.");
                case SquadCommandResult.NotEnoughMetals:
                    return Loc("err.insufficient_metals", "Metal insuficiente.", "Insufficient metal.");
                case SquadCommandResult.SupplyBlocked:
                    return Loc("err.insufficient_supply", "Suprimento esgotado: construa mais silos.", "Supply capped: build more silos.");
                case SquadCommandResult.MissingRequirement:
                    return Loc("err.no_building", "Requisito de tecnologia ou nível de base não atingido.", "Technology or base level requirement not met.");
                case SquadCommandResult.QueueFull:
                    return Loc("hud.queue_full", "Fila de produção cheia.", "Production queue is full.");
                case SquadCommandResult.InvalidPlacement:
                    return Loc("err.blocked_tile", "Não é possível construir aqui.", "Cannot build here.");
                case SquadCommandResult.NotReady:
                    return Loc("pc.err_not_ready", "Ainda não está pronto.", "Not ready yet.");
                case SquadCommandResult.Invalid:
                    return Loc("err.invalid_target", "Comando inválido.", "Invalid command.");
                default:
                    return "";
            }
        }

        private static string FormatAttackCounterSummary(SquadAttackType atk)
        {
            if (ActiveLang == GameLanguage.BR)
                return SquadTechTreeAndCounterRules.AttackCounterSummaryPt(atk);
            switch (atk)
            {
                case SquadAttackType.Normal:
                    return Loc("pc.atk_sum_normal",
                        "Forte vs Médio (150%) | Fraco vs Fortificado (70%) e Divino (5%)",
                        "Strong vs Medium (150%) | Weak vs Fortified (70%) & Divine (5%)");
                case SquadAttackType.Pierce:
                    return Loc("pc.atk_sum_pierce",
                        "Forte vs Leve (200%) e Sem Armadura (150%) | Fraco vs Fortificado (35%) e Divino (5%)",
                        "Strong vs Light (200%) & Unarmored (150%) | Weak vs Fortified (35%) & Divine (5%)");
                case SquadAttackType.Siege:
                    return Loc("pc.atk_sum_siege",
                        "Forte vs Fortificado (150%) e Sem Armadura (150%) | Fraco vs Médio (50%) e Divino (5%)",
                        "Strong vs Fortified (150%) & Unarmored (150%) | Weak vs Medium (50%) & Divine (5%)");
                case SquadAttackType.Magic:
                    return Loc("pc.atk_sum_magic",
                        "Forte vs Pesado (200%) e Leve (125%) | Fraco vs Fortificado (35%), Divino (5%) e Imune à Magia (0%)",
                        "Strong vs Heavy (200%) & Light (125%) | Weak vs Fortified (35%), Divine (5%) & Magic Immune (0%)");
                case SquadAttackType.Chaos:
                    return Loc("pc.atk_sum_chaos",
                        "Dano total (100%) contra todos os tipos de armadura (incl. Divina e Fortificada)",
                        "Full damage (100%) vs all armor types (incl. Divine & Fortified)");
                case SquadAttackType.Hero:
                    return Loc("pc.atk_sum_hero",
                        "Dano total (100%) vs tropas | 50% vs Fortificado | 5% vs Divino",
                        "Full damage (100%) vs troops | 50% vs Fortified | 5% vs Divine");
                case SquadAttackType.Spell:
                    return Loc("pc.atk_sum_spell",
                        "Dano de habilidade (100% vs Leve/Médio/Pesado) | 70% vs Herói | 60% vs Fortificado | 5% vs Divino (reduzido por Resistência Mágica)",
                        "Skill damage (100% vs Light/Medium/Heavy) | 70% vs Hero | 60% vs Fortified | 5% vs Divine (reduced by Magic Resist)");
                default:
                    return Loc("pc.atk_sum_default", "Dano padrão (100%)", "Standard damage (100%)");
            }
        }

        private static string FormatArmorStrengthSummary(SquadArmorType arm)
        {
            if (ActiveLang == GameLanguage.BR)
                return SquadTechTreeAndCounterRules.ArmorStrengthSummaryPt(arm);
            switch (arm)
            {
                case SquadArmorType.Light:
                    return Loc("pc.arm_sum_light",
                        "Fraco vs Perfurante (200%) e Magia (125%)",
                        "Weak vs Pierce (200%) & Magic (125%)");
                case SquadArmorType.Medium:
                    return Loc("pc.arm_sum_medium",
                        "Resiste Cerco (50%), Perfurante (75%) e Magia (75%) | Fraco vs Normal (150%)",
                        "Resists Siege (50%), Pierce (75%) & Magic (75%) | Weak vs Normal (150%)");
                case SquadArmorType.Heavy:
                    return Loc("pc.arm_sum_heavy",
                        "Resiste Perfurante (90%) | Fraco vs Magia (200%)",
                        "Resists Pierce (90%) | Weak vs Magic (200%)");
                case SquadArmorType.Fortified:
                    return Loc("pc.arm_sum_fortified",
                        "Resiste Perfurante/Magia (35%), Habilidade (60%), Herói (50%) e Normal (70%) | Fraco vs Cerco (150%)",
                        "Resists Pierce/Magic (35%), Spell (60%), Hero (50%) & Normal (70%) | Weak vs Siege (150%)");
                case SquadArmorType.Hero:
                    return Loc("pc.arm_sum_hero",
                        "Resiste Perfurante, Cerco e Magia (50%) e Habilidade (70%)",
                        "Resists Pierce, Siege & Magic (50%) and Spell (70%)");
                case SquadArmorType.Unarmored:
                    return Loc("pc.arm_sum_unarmored",
                        "Fraco vs Perfurante (150%) e Cerco (150%)",
                        "Weak vs Pierce (150%) & Siege (150%)");
                case SquadArmorType.Divine:
                    return Loc("pc.arm_sum_divine",
                        "Armadura Divina: recebe apenas 5% de dano de todos os tipos exceto Caos (100%)",
                        "Divine Armor: takes only 5% damage from all types except Chaos (100%)");
                default:
                    return Loc("pc.arm_sum_default", "Proteção padrão", "Standard protection");
            }
        }

        private static string FormatWavePresetLabel(SquadWavePreset preset)
        {
            if (ActiveLang == GameLanguage.BR)
                return SquadTechTreeAndCounterRules.WavePresetLabelPt(preset);
            switch (preset)
            {
                case SquadWavePreset.Rush: return Loc("pc.preset_rush", "Rush Rápido", "Fast Rush");
                case SquadWavePreset.Siege: return Loc("pc.preset_siege", "Cerco Pesado", "Heavy Siege");
                case SquadWavePreset.AirSuperiority: return Loc("pc.preset_air", "Superioridade Aérea e Cósmica", "Air & Cosmic Superiority");
                case SquadWavePreset.HeroEscort: return Loc("pc.preset_hero", "Escolta de Heróis", "Hero Escort");
                default: return Loc("pc.preset_balanced", "Equilibrado", "Balanced");
            }
        }

        private static string FormatBranchShortLabel(SquadStructureBranch branch)
        {
            switch (branch)
            {
                case SquadStructureBranch.Citadel: return Loc("pc.br_short_citadel", "Cidadela", "Citadel");
                case SquadStructureBranch.Tower: return Loc("pc.br_short_tower", "Torre", "Tower");
                case SquadStructureBranch.GroundBarracks: return Loc("pc.br_short_barracks", "Quartel", "Barracks");
                case SquadStructureBranch.MonsterDen: return Loc("pc.br_short_monster", "Santuário", "Sanctuary");
                case SquadStructureBranch.ShipHangar: return Loc("pc.br_short_hangar", "Hangar", "Hangar");
                case SquadStructureBranch.MineRefinery: return Loc("pc.br_short_refinery", "Refinaria", "Refinery");
                default: return Loc("pc.br_short_base", "Base", "Base");
            }
        }
    }
}
