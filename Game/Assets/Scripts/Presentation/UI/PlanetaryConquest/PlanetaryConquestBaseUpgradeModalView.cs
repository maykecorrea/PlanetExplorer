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
        public const string IconOrganic = IconsBasePath + "icon_pc_organic";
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
        private Label _liveCrystalLbl, _liveMetalLbl, _liveOrganicLbl, _liveSupplyLbl, _liveUpkeepLbl, _liveWaveLbl;
        private VisualElement _liveUpkeepRow, _liveUpkeepIcon;
        private ScrollView _liveQueueScroll;
        private VisualElement _liveQueueList;
        private VisualElement _liveGridContainer;
        private ScrollView _mainScroll;

        // Botoes rastreados para atualizar SetEnabled/tooltip ao vivo quando recursos sobem (sem reconstruir a UI)
        private readonly List<(Button btn, SquadStructureBranch branch, bool isMax)> _liveUpgradeBtns =
            new List<(Button, SquadStructureBranch, bool)>();
        private readonly List<(Button btn, SquadStructureBranch branch, string unitId, string enabledClass, int reqLevel, SquadStructureBranch reqLevelBranch)> _liveTrainBtns =
            new List<(Button, SquadStructureBranch, string, string, int, SquadStructureBranch)>();
        private readonly List<(Button btn, string buildingId, string enabledClass)> _liveBuildBtns =
            new List<(Button, string, string)>();

        private bool IsVoidPlayer => _human == SquadFaction.Void;
        private SquadFaction EnemyFaction => _human == SquadFaction.Void ? SquadFaction.Expedition : SquadFaction.Void;
        private bool EffectiveUpkeepEnabled => _sim != null && (_sim.UpkeepEnabled || (_sim.IsPlanetaryConquestMode && _sim.Time <= 0.0001f));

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
            return $"{_human}|{_activeTab}|{ActiveLang}|{p.GetStructureLevel(SquadStructureBranch.Citadel)}|{p.GetStructureLevel(SquadStructureBranch.Tower)}|{p.GetStructureLevel(SquadStructureBranch.GroundBarracks)}|{p.GetStructureLevel(SquadStructureBranch.MonsterDen)}|{p.GetStructureLevel(SquadStructureBranch.ShipHangar)}|{p.GetStructureLevel(SquadStructureBranch.MineRefinery)}|{p.GetStructureLevel(SquadStructureBranch.GeneralAltar)}|{p.GetStructureLevel(SquadStructureBranch.Forge)}|{p.GetStructureLevel(SquadStructureBranch.SupplyPylon)}|{p.GetStructureLevel(SquadStructureBranch.Sanctum)}|{completeBuildings}/{totalBuildings}|{totalQueue}|{(int)p.WaveConfig.FocusLane}|{(int)p.WaveConfig.Preset}";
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
            if (_sim.CanUpgradeStructure(_human, SquadStructureBranch.GeneralAltar) == SquadCommandResult.Ok) affordMask |= 1 << 6;
            if (_sim.CanUpgradeStructure(_human, SquadStructureBranch.Forge) == SquadCommandResult.Ok) affordMask |= 1 << 7;
            if (_sim.CanUpgradeStructure(_human, SquadStructureBranch.SupplyPylon) == SquadCommandResult.Ok) affordMask |= 1 << 8;
            if (_sim.CanUpgradeStructure(_human, SquadStructureBranch.Sanctum) == SquadCommandResult.Ok) affordMask |= 1 << 9;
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
                var defaultTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (defaultTheme != null)
                    ps.themeStyleSheet = defaultTheme;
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
            if (_liveOrganicLbl != null)
                _liveOrganicLbl.text = $"{Loc("res.organic", "Orgânico", "Organic")}: {p.Organic}";
            if (_liveSupplyLbl != null)
                _liveSupplyLbl.text = $"{Loc("res.supply", "Sup.", "Supply")}: {p.SupplyUsed}/{p.SupplyCap}";
            if (_liveUpkeepLbl != null)
            {
                float mult = SquadCombatRules.UpkeepMultiplier(p.SupplyUsed, EffectiveUpkeepEnabled);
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
                if (entry.btn == null || entry.btn.parent == null) continue;
                var upSpec = SquadStructureUpgradeRules.GetUpgradeSpec(p, entry.branch, _human);
                bool hasBuilding = SquadStructureUpgradeRules.HasBuildingOfBranch(_sim, _human, entry.branch);
                var canRes = _sim.CanUpgradeStructure(_human, entry.branch);
                bool ok = !entry.isMax && canRes == SquadCommandResult.Ok;
                entry.btn.SetEnabled(ok);
                entry.btn.EnableInClassList("pc-btn--gold", ok);
                entry.btn.EnableInClassList("pc-btn--disabled", !ok);
                entry.btn.tooltip = BuildUpgradeButtonTooltip(p, entry.branch, upSpec, canRes, hasBuilding, entry.isMax);
            }

            for (int i = 0; i < _liveTrainBtns.Count; i++)
            {
                var entry = _liveTrainBtns[i];
                if (entry.btn == null || entry.btn.parent == null) continue;
                var u = SquadCatalog.Unit(entry.unitId);
                var spawner = FindBestProductionBuilding(entry.branch, entry.unitId) ?? FindPlayerBuilding(entry.branch, entry.unitId);
                var canTrain = spawner != null ? _sim.CanTrain(spawner, entry.unitId) : SquadCommandResult.MissingRequirement;
                bool ok = canTrain == SquadCommandResult.Ok;
                entry.btn.SetEnabled(ok);
                entry.btn.EnableInClassList(entry.enabledClass, ok);
                entry.btn.EnableInClassList("pc-btn--disabled", !ok);
                entry.btn.tooltip = BuildTrainButtonTooltip(p, u, spawner, entry.branch, entry.reqLevelBranch, entry.reqLevel, canTrain);
            }

            for (int i = 0; i < _liveBuildBtns.Count; i++)
            {
                var entry = _liveBuildBtns[i];
                if (entry.btn == null || entry.btn.parent == null) continue;
                bool ok = EvaluateBuildAvailability(p, entry.buildingId, out _, out _, out string tooltip);
                entry.btn.SetEnabled(ok);
                entry.btn.EnableInClassList(entry.enabledClass, ok);
                entry.btn.EnableInClassList("pc-btn--disabled", !ok);
                entry.btn.tooltip = tooltip;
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
            bool viewingEnemyIntel = _activeTab == ConquestCommandModalTab.ArchonIntel;
            bool useArchonFrame = IsVoidPlayer ? !viewingEnemyIntel : viewingEnemyIntel;
            frame.AddToClassList(useArchonFrame ? "pc-modal-frame-archon" : "pc-modal-frame-anu");
            frame.pickingMode = PickingMode.Ignore;
            shell.Add(frame);

            // Header + Resources (100% PNG icons incl. Organic & Upkeep)
            var header = new VisualElement();
            header.AddToClassList("pc-header-bar");
            shell.Add(header);

            var hLeft = new VisualElement();
            hLeft.AddToClassList("pc-header-left");
            header.Add(hLeft);

            var kickerRow = new VisualElement();
            kickerRow.AddToClassList("pc-kicker-row");
            AddPngIcon(kickerRow, IconStar, 14f);
            var kicker = new Label(IsVoidPlayer
                ? Loc("pc.kicker_archon",
                    "CENTRAL TÁTICA DA BASE ARCONDE | STARCRAFT + LOL + WARCRAFT",
                    "ARCHON BASE TACTICAL COMMAND | STARCRAFT + LOL + WARCRAFT")
                : Loc("pc.kicker",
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
            _liveOrganicLbl = AddResPillWithIcon(resStrip, IconOrganic,
                $"{Loc("res.organic", "Orgânico", "Organic")}: {p.Organic}",
                "pc-res-pill-row--supply", "pc-res-pill-text--supply");
            _liveSupplyLbl = AddResPillWithIcon(resStrip, IconSupply,
                $"{Loc("res.supply", "Sup.", "Supply")}: {p.SupplyUsed}/{p.SupplyCap}",
                "pc-res-pill-row--supply", "pc-res-pill-text--supply");

            float upkeepMult = SquadCombatRules.UpkeepMultiplier(p.SupplyUsed, EffectiveUpkeepEnabled);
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

            var groundList = BuildFactionGroundRoster(_human);
            var monList = BuildFactionMonsterRoster(_human);
            var shipList = BuildFactionShipRoster(_human);
            var allCreeps = BuildAllCreepsRoster();
            int workerCount = IsVoidPlayer ? 1 : 3;

            AddTabBtn(tabsGroup, IconUpgrade,
                Loc("pc.tab_upgrades", "UPGRADES (Nv.1-5)", "UPGRADES (1-5)"),
                ConquestCommandModalTab.BaseUpgrades);
            AddTabBtn(tabsGroup, IconArmy,
                IsVoidPlayer
                    ? LocFmt("pc.tab_void_troops", "TROPAS ({0})", "TROOPS ({0})", groundList.Count)
                    : LocFmt("pc.tab_classes", "CLASSES ({0})", "CLASSES ({0})", groundList.Count),
                ConquestCommandModalTab.GroundClasses);
            AddTabBtn(tabsGroup, IconAirUnit,
                LocFmt("pc.tab_mon_ships", "MON./NAVES ({0})", "MON./SHIPS ({0})", monList.Count + shipList.Count + workerCount),
                ConquestCommandModalTab.MonstersAndShips);
            AddTabBtn(tabsGroup, IconTechTree,
                Loc("pc.tab_tech_bases", "TECH & BASES", "TECH & BASES"),
                ConquestCommandModalTab.TechTreeAndBases, techStyle: true);
            AddTabBtn(tabsGroup, IsVoidPlayer ? IconStar : IconArchonGate,
                IsVoidPlayer
                    ? Loc("pc.tab_anu_intel", "INTEL ANU", "ANU INTEL")
                    : Loc("pc.tab_archon", "ARCONDE", "ARCHON INTEL"),
                ConquestCommandModalTab.ArchonIntel, archonStyle: !IsVoidPlayer);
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
                    BuildMonstersAndShipsTab(_mainScroll, p, monList, shipList);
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

        // ── Roster Collectors (ANU & Arconde/Void completos) ─────────────────

        private static List<SquadUnitDef> BuildFactionGroundRoster(SquadFaction faction)
        {
            var list = new List<SquadUnitDef>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void AddUnique(SquadUnitDef u)
            {
                if (u != null && u.Faction == faction && seen.Add(u.Id)) list.Add(u);
            }
            if (faction == SquadFaction.Void)
            {
                AddUnique(SquadCatalog.Unit(SquadCatalog.VoidMelee));
                AddUnique(SquadCatalog.Unit(SquadCatalog.VoidRanged));
                AddUnique(SquadCatalog.Unit(SquadCatalog.VoidElite));
                AddUnique(SquadCatalog.Unit(SquadCatalog.VoidCaster));
                AddUnique(SquadCatalog.Unit(SquadCatalog.VoidSiege));
                AddUnique(SquadCatalog.Unit("arc_inf_acolyte"));
                AddUnique(SquadCatalog.Unit("arc_inf_marksman"));
                AddUnique(SquadCatalog.Unit("arc_inf_stalker"));
                AddUnique(SquadCatalog.Unit("arc_inf_templar"));
                AddUnique(SquadCatalog.Unit("archon_aa_orbital_flak"));
                AddUnique(SquadCatalog.Unit("arc_inf_warlock"));
                AddUnique(SquadCatalog.Unit("arc_inf_bombardier"));
                return list;
            }
            foreach (var u in SquadConquestCatalog.AnuGroundClasses) AddUnique(u);
            foreach (var u in SquadConquestCatalog.AnuUniqueClasses) AddUnique(u);
            // Unidades ANU taticas/Lote D treinadas no Quartel (anu_inf_stealth, anu_aa_orbital_flak)
            AddUnique(SquadCatalog.Unit("anu_inf_stealth"));
            AddUnique(SquadCatalog.Unit("anu_aa_orbital_flak"));
            return list;
        }

        private static List<SquadUnitDef> BuildFactionMonsterRoster(SquadFaction faction)
        {
            var list = new List<SquadUnitDef>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void AddUnique(SquadUnitDef u)
            {
                if (u != null && u.Faction == faction && seen.Add(u.Id)) list.Add(u);
            }
            if (faction == SquadFaction.Void)
            {
                foreach (var m in SquadConquestCatalog.ArchonMonsters) AddUnique(m);
                AddUnique(SquadCatalog.Unit("arc_sw_volatile"));
                AddUnique(SquadCatalog.Unit("arc_det_eye"));
                AddUnique(SquadCatalog.Unit("arc_aa_webber"));
                AddUnique(SquadCatalog.Unit("arc_sw_scourge"));
                AddUnique(SquadCatalog.Unit("arc_mon_mb_cerbero"));
                return list;
            }
            foreach (var m in SquadConquestCatalog.AnuMonsters) AddUnique(m);
            // 4 unidades ANU ausentes do Santuario de Monstros
            AddUnique(SquadCatalog.Unit("anu_aa_harpy"));
            AddUnique(SquadCatalog.Unit("anu_sw_spark"));
            AddUnique(SquadCatalog.Unit("anu_mon_purge"));
            AddUnique(SquadCatalog.Unit("anu_mon_mb_basalto"));
            return list;
        }

        private static List<SquadUnitDef> BuildFactionShipRoster(SquadFaction faction)
        {
            var list = new List<SquadUnitDef>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void AddUnique(SquadUnitDef u)
            {
                if (u != null && u.Faction == faction && seen.Add(u.Id)) list.Add(u);
            }
            if (faction == SquadFaction.Void)
            {
                foreach (var s in SquadConquestCatalog.ArchonShips) AddUnique(s);
                AddUnique(SquadCatalog.Unit("arc_ship_sniper"));
                AddUnique(SquadCatalog.Unit("arc_ship_carrier"));
                AddUnique(SquadCatalog.Unit("archon_air_siphon_frigate"));
                AddUnique(SquadCatalog.Unit("archon_cosmic_wraith_fighter"));
                AddUnique(SquadCatalog.Unit("archon_cosmic_harpoon_corvette"));
                return list;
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

            bool isVoid = IsVoidPlayer;
            var branches = new (SquadStructureBranch br, string buildingId, string summary)[]
            {
                (SquadStructureBranch.Citadel, SquadCatalog.MainOf(_human),
                    Loc("pc.br_citadel_desc",
                        "Eleva HP, Armadura e Suprimento da Cidadela e desbloqueia níveis mais altos para todas as outras estruturas.",
                        "Raises Citadel HP, Armor & Supply and unlocks higher tiers for every structure.")),
                (SquadStructureBranch.Tower, SquadCatalog.TowerOf(_human),
                    Loc("pc.br_tower_desc",
                        "Aumenta Dano, Alcance, Cadência, Splash (Nv.3+) e alcance anti-Cósmico (Nv.4+).",
                        "Boosts Damage, Range, Fire Rate, Splash (Lv.3+) and anti-Cosmic flak (Lv.4+).")),
                (SquadStructureBranch.GroundBarracks, SquadCatalog.BarracksOf(_human),
                    isVoid
                        ? Loc("pc.br_void_barracks_desc",
                            "Desbloqueia legiões abissais, Espectro de Fase, Ceifador, Vanguarda Astral e Flak Abissal.",
                            "Unlocks abyssal legions, Phase Wraith, Reaper, Astral Vanguard & Abyssal Flak.")
                        : Loc("pc.br_barracks_desc",
                            "Desbloqueia Classes Arcanas, Heróis Únicos, Furtivos e Flak Orbital.",
                            "Unlocks higher-tier Arcana Classes, Unique Heroes, Stealth & Orbital Flak.")),
                (SquadStructureBranch.MonsterDen, isVoid ? SquadConquestCatalog.VoidMonsterPit : SquadConquestCatalog.ExpMonsterDen,
                    isVoid
                        ? Loc("pc.br_void_monster_desc",
                            "Desbloqueia feras corrompidas, Olho Cósmico Detector, Aracno Anti-Ar e Cavaleiro Oco.",
                            "Unlocks corrupted beasts, Cosmic Eye Detector, Anti-Air Webber & Hollow Knight.")
                        : Loc("pc.br_monster_desc",
                            "Desbloqueia criaturas aliadas, Garça, Vespa EMP, Purificador e Mini-Boss Basalto.",
                            "Unlocks allied monsters, Harpy, EMP Spark, Purifier and Basalt Mini-Boss.")),
                (SquadStructureBranch.ShipHangar, isVoid ? SquadConquestCatalog.VoidShipyard : SquadConquestCatalog.ExpShipHangar,
                    isVoid
                        ? Loc("pc.br_void_hangar_desc",
                            "Desbloqueia Foices, Fragata Sifão, naves Cósmicas (Nv.3+) e Devorador de Mundos.",
                            "Unlocks Scythes, Siphon Frigate, Cosmic ships (Lv.3+) & World Eater.")
                        : Loc("pc.br_hangar_desc",
                            "Desbloqueia Sondas, Porta-Drones, Caças e naves Cósmicas (Nv.3+).",
                            "Unlocks Probes, Carriers, Fighters and Cosmic tier ships (Lv.3+).")),
                (SquadStructureBranch.MineRefinery, isVoid ? SquadConquestCatalog.VoidMineExtractor : SquadConquestCatalog.ExpMineRefinery,
                    isVoid
                        ? Loc("pc.br_void_refinery_desc",
                            "Aumenta carga e velocidade dos Drones Arconde em Cristais, Metais e Orgânico.",
                            "Increases carry capacity and harvest speed for Archon Drones across Crystals, Metals & Organic.")
                        : Loc("pc.br_refinery_desc",
                            "Aumenta carga e velocidade dos Rovers, Drones e Golens em Cristais, Metais e Orgânico.",
                            "Increases carry capacity and harvest speed for Rovers, Drones & Golems across Crystals, Metals & Organic.")),
                (isVoid ? SquadStructureBranch.GeneralAltar : SquadStructureBranch.Forge, SquadCatalog.ForgeOf(_human),
                    isVoid
                        ? Loc("pc.br_general_altar_desc",
                            "Acelera o revive dos Generais Arconde, eleva o HP bônus e reforça o Altar.",
                            "Speeds up Archon General revival, raises bonus HP and reinforces the Altar.")
                        : Loc("pc.br_forge_desc",
                            "Amplia visão, acelera pesquisas globais e reduz o custo de melhorias.",
                            "Expands sight, accelerates global research and lowers upgrade costs.")),
                (SquadStructureBranch.SupplyPylon, SquadCatalog.SupplyOf(_human),
                    isVoid
                        ? Loc("pc.br_void_pylon_desc",
                            "Expande a rede de suprimento Arconde com bônus extra por Pilar de Sifão (Nv.2-5).",
                            "Expands Archon supply network with extra supply per Siphon Pylon (Lv.2-5).")
                        : Loc("pc.br_supply_pylon_desc",
                            "Expande a rede de suprimento ANU com bônus extra por Obelisco de Éter (Nv.2-5).",
                            "Expands ANU supply network with extra supply per Aether Obelisk (Lv.2-5).")),
                (SquadStructureBranch.Sanctum, SquadCatalog.SanctumOf(_human),
                    isVoid
                        ? Loc("pc.br_void_sanctum_desc",
                            "Amplia visão, potência da aura/conjuradores e libera tropas místicas Arconde.",
                            "Expands sight, caster/healing aura potency and unlocks mystic Archon troops.")
                        : Loc("pc.br_sanctum_desc",
                            "Amplia visão, potência da aura/conjuradores e libera Núcleo Primordial e Únicos.",
                            "Expands sight, caster/healing aura potency and unlocks Primordial Core & Uniques."))
            };

            string lvShort = Loc("hud.level_fmt", "Nv.{0}", "Lv.{0}");

            foreach (var item in branches)
            {
                int lv = p.GetStructureLevel(item.br);
                bool max = lv >= SquadStructureUpgradeRules.MaxLevel;
                var upSpec = SquadStructureUpgradeRules.GetUpgradeSpec(p, item.br, _human);
                var canRes = _sim.CanUpgradeStructure(_human, item.br);
                bool hasBuilding = SquadStructureUpgradeRules.HasBuildingOfBranch(_sim, _human, item.br);
                string branchTitle = LocPt(upSpec.TitlePt);
                string thumbPath = !string.IsNullOrEmpty(upSpec.ThumbnailPath)
                    ? upSpec.ThumbnailPath
                    : SquadStructureUpgradeRules.ThumbnailFor(item.br, _human);

                var card = new VisualElement();
                card.AddToClassList("pc-card");
                card.AddToClassList("pc-card--upgrade");
                if (isVoid) card.AddToClassList("pc-card--troop-archon");
                AddCardSlotFrame(card, isVoid);
                grid.Add(card);

                var tw = new VisualElement();
                tw.AddToClassList("pc-card-thumb-wrap");
                if (isVoid) tw.AddToClassList("pc-card-thumb-wrap--archon");
                var img = new VisualElement();
                img.AddToClassList("pc-card-thumb");
                var tex = Resources.Load<Texture2D>(thumbPath);
                if (tex != null) img.style.backgroundImage = new StyleBackground(tex);
                tw.Add(img);
                card.Add(tw);

                var body = new VisualElement();
                body.AddToClassList("pc-card-body");
                card.Add(body);

                var lbl = new Label($"{branchTitle}  [{SafeFormat(lvShort, lv)}/{SquadStructureUpgradeRules.MaxLevel}]");
                lbl.AddToClassList("pc-card-title");
                if (isVoid) lbl.AddToClassList("pc-card-title--archon");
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
                var curLbl = new Label(Loc("pc.now_prefix", "Atual: ", "Now: ") + FormatBranchStats(item.br, lv, _human));
                curLbl.AddToClassList("pc-delta-label");
                deltaBox.Add(curLbl);
                if (!max)
                {
                    var nextLbl = new Label($"{SafeFormat(lvShort, lv + 1)}: {FormatBranchStats(item.br, lv + 1, _human)}  |  {LocPt(upSpec.UnlockSummaryPt)}");
                    nextLbl.AddToClassList("pc-delta-label");
                    nextLbl.AddToClassList("pc-delta-label--next");
                    deltaBox.Add(nextLbl);
                }
                else
                {
                    var maxLbl = new Label(LocPt(upSpec.UnlockSummaryPt));
                    maxLbl.AddToClassList("pc-delta-label");
                    maxLbl.AddToClassList("pc-delta-label--next");
                    deltaBox.Add(maxLbl);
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
                string titleLocal = branchTitle;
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
                            titleLocal, _sim.Player(_human).GetStructureLevel(branchLocal))
                        : FormatCommandResult(res, _human), res != SquadCommandResult.Ok);
                    RebuildUi();
                });
                btn.AddToClassList("pc-btn");
                btn.AddToClassList(!max && canRes == SquadCommandResult.Ok ? "pc-btn--gold" : "pc-btn--disabled");
                CosmicUi.SetButtonIconAndText(btn, btnIcon, btnText, 14f, 5f);
                btn.SetEnabled(!max && canRes == SquadCommandResult.Ok);
                btn.tooltip = BuildUpgradeButtonTooltip(p, branchLocal, upSpec, canRes, hasBuilding, max);
                _liveUpgradeBtns.Add((btn, branchLocal, max));
                actions.Add(btn);

                bool allowBuildBtn = !hasBuilding
                    || item.br == SquadStructureBranch.Tower
                    || item.br == SquadStructureBranch.GroundBarracks
                    || item.br == SquadStructureBranch.SupplyPylon
                    || item.br == SquadStructureBranch.MineRefinery;
                if (allowBuildBtn && !string.IsNullOrEmpty(item.buildingId))
                {
                    string capturedBid = item.buildingId;
                    bool canBuild = EvaluateBuildAvailability(p, capturedBid, out _, out _, out string buildTooltip);
                    var buildBtn = new Button(() => RequestBuildStructure(capturedBid));
                    buildBtn.AddToClassList("pc-btn");
                    buildBtn.AddToClassList(canBuild ? "pc-btn--cyan" : "pc-btn--disabled");
                    string bLabel = hasBuilding
                        ? $"{Loc("cmd.build", "CONSTRUIR", "BUILD").ToUpperInvariant()} +"
                        : Loc("cmd.build", "CONSTRUIR", "BUILD").ToUpperInvariant();
                    CosmicUi.SetButtonIconAndText(buildBtn, IconBuild, bLabel, 14f, 5f);
                    buildBtn.SetEnabled(canBuild);
                    buildBtn.tooltip = buildTooltip;
                    _liveBuildBtns.Add((buildBtn, capturedBid, "pc-btn--cyan"));
                    actions.Add(buildBtn);
                }
            }
        }

        private static string FormatBranchStats(SquadStructureBranch br, int lv, SquadFaction faction = SquadFaction.Expedition)
        {
            switch (br)
            {
                case SquadStructureBranch.Tower:
                {
                    string cosmicTag = lv >= SquadStructureUpgradeRules.TowerAntiCosmicLevel
                        ? Loc("pc.stat_anti_cosmic", " | Anti-Cósmico", " | Anti-Cosmic")
                        : "";
                    return LocFmt("pc.stat_tower_v2",
                        "Dano x{0:0.00} | +{1:0.#}m alc | CD x{2:0.00} | Splash {3:0.#}m{4}",
                        "DMG x{0:0.00} | +{1:0.#}m rng | CD x{2:0.00} | Splash {3:0.#}m{4}",
                        SquadStructureUpgradeRules.TowerDamageMultiplier(lv),
                        SquadStructureUpgradeRules.TowerRangeBonus(lv),
                        SquadStructureUpgradeRules.TowerCooldownMultiplier(lv),
                        SquadStructureUpgradeRules.TowerSplashRadius(lv),
                        cosmicTag);
                }
                case SquadStructureBranch.MineRefinery:
                {
                    int carry = SquadStructureUpgradeRules.HarvesterCarryBonus(lv);
                    return LocFmt("pc.stat_refinery_v2",
                        "+{0} carga (+{1} met.) | Vel x{2:0.00}",
                        "+{0} carry (+{1} met.) | Speed x{2:0.00}",
                        carry,
                        carry / 2,
                        SquadStructureUpgradeRules.HarvesterSpeedMultiplier(lv));
                }
                case SquadStructureBranch.Citadel:
                    return LocFmt("pc.stat_citadel_v2",
                        "HP x{0:0.00} | +{1:0} Arm. | +{2} Sup. | Dano x{3:0.00}",
                        "HP x{0:0.00} | +{1:0} Arm. | +{2} Sup. | DMG x{3:0.00}",
                        SquadStructureUpgradeRules.BuildingHpMultiplier(lv),
                        SquadStructureUpgradeRules.BuildingArmorBonus(lv),
                        SquadStructureUpgradeRules.CitadelSupplyBonus(lv),
                        SquadStructureUpgradeRules.TowerDamageMultiplier(lv));
                case SquadStructureBranch.GeneralAltar:
                {
                    int revivePct = Mathf.RoundToInt((SquadStructureUpgradeRules.GetGeneralAltarReviveSpeedMultiplier(lv) - 1f) * 100f);
                    int hpPct = Mathf.RoundToInt(SquadStructureUpgradeRules.GetGeneralAltarHpBonusPct(lv) * 100f);
                    return LocFmt("pc.stat_general_altar",
                        "HP x{0:0.00} | +{1} Arm. | +{2}% revive | +{3}% HP Gen.",
                        "HP x{0:0.00} | +{1} Arm. | +{2}% revive | +{3}% Gen. HP",
                        SquadStructureUpgradeRules.BuildingHpMultiplier(lv),
                        SquadStructureUpgradeRules.BuildingArmorBonus(lv),
                        revivePct,
                        hpPct);
                }
                case SquadStructureBranch.Forge:
                {
                    int spdPct = Mathf.RoundToInt((SquadStructureUpgradeRules.GetForgeSpeedMultiplier(lv) - 1f) * 100f);
                    int discPct = Mathf.RoundToInt(SquadStructureUpgradeRules.GetForgeCostDiscount(lv) * 100f);
                    return LocFmt("pc.stat_forge",
                        "HP x{0:0.00} | +{1:0.#}m Visão | +{2}% vel. | -{3}% custo",
                        "HP x{0:0.00} | +{1:0.#}m Sight | +{2}% spd | -{3}% cost",
                        SquadStructureUpgradeRules.BuildingHpMultiplier(lv),
                        SquadStructureUpgradeRules.BuildingSightBonus(lv),
                        spdPct,
                        discPct);
                }
                case SquadStructureBranch.SupplyPylon:
                    return LocFmt("pc.stat_supply_pylon",
                        "HP x{0:0.00} | +{1} Arm. | +{2} Sup./{3}",
                        "HP x{0:0.00} | +{1} Arm. | +{2} Sup./{3}",
                        SquadStructureUpgradeRules.BuildingHpMultiplier(lv),
                        SquadStructureUpgradeRules.BuildingArmorBonus(lv),
                        SquadStructureUpgradeRules.SupplyPylonSupplyBonus(lv),
                        faction == SquadFaction.Void
                            ? Loc("pc.unit_pylon_void", "Pilar", "Pylon")
                            : Loc("pc.unit_pylon_anu", "Obelisco", "Obelisk"));
                case SquadStructureBranch.Sanctum:
                {
                    int healPct = Mathf.RoundToInt((SquadStructureUpgradeRules.GetSanctumHealMultiplier(lv) - 1f) * 100f);
                    return LocFmt("pc.stat_sanctum",
                        "HP x{0:0.00} | +{1:0.#}m Visão | +{2}% cura/aura",
                        "HP x{0:0.00} | +{1:0.#}m Sight | +{2}% heal/aura",
                        SquadStructureUpgradeRules.BuildingHpMultiplier(lv),
                        SquadStructureUpgradeRules.BuildingSightBonus(lv),
                        healPct);
                }
                case SquadStructureBranch.ShipHangar:
                {
                    string cosmicReady = lv >= SquadStructureUpgradeRules.CosmicShipRequiredStructureLevel
                        ? Loc("pc.stat_cosmic_ready", " | Cósmica ATIVA", " | Cosmic ACTIVE")
                        : "";
                    return LocFmt("pc.stat_default_cosmic",
                        "Tropas +{0:0}% HP/Dano | Tier {1}{2}",
                        "Troops +{0:0}% HP/DMG | Tier {1}{2}",
                        (SquadStructureUpgradeRules.TroopWaveStatScale(lv) - 1f) * 100f,
                        lv,
                        cosmicReady);
                }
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

            bool isVoid = IsVoidPlayer;
            if (isVoid && _classFilter != "ALL" && _classFilter != "TACTICAL" && _classFilter != "UNLOCKED")
                _classFilter = "ALL";

            AddFilterBtn(filterRow, LocFmt("pc.filter_all", "TODAS ({0})", "ALL ({0})", fullList.Count), "ALL");
            if (!isVoid)
            {
                AddFilterBtn(filterRow, Loc("pc.filter_order", "ORDEM", "ORDER"), "ORDEM");
                AddFilterBtn(filterRow, Loc("pc.filter_balance", "EQUILÍBRIO", "BALANCE"), "EQUILIBRIO");
                AddFilterBtn(filterRow, Loc("pc.filter_chaos", "CAOS", "CHAOS"), "CAOS");
                AddFilterBtn(filterRow, LocFmt("pc.filter_uniques", "ÚNICOS ({0})", "UNIQUES ({0})", SquadConquestCatalog.AnuUniqueClasses.Count), "UNICOS");
            }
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
            bool isVoid = IsVoidPlayer;
            string q = (_classSearchQuery ?? "").Trim().ToUpperInvariant();

            var uniqueIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!isVoid)
            {
                foreach (var u in SquadConquestCatalog.AnuUniqueClasses) uniqueIds.Add(u.Id);
            }

            int shown = 0;
            foreach (var u in fullList)
            {
                bool isUnique = !isVoid && uniqueIds.Contains(u.Id);
                bool isTactical = u.Id == "anu_inf_stealth"
                    || u.Id == "anu_aa_orbital_flak"
                    || u.Id == "archon_aa_orbital_flak"
                    || (isVoid && (u.Tags & (SquadUnitTags.Cloaked | SquadUnitTags.Detector)) != 0);
                if (_classFilter == "UNICOS" && !isUnique) continue;
                if (_classFilter == "TACTICAL" && !isTactical) continue;
                if ((_classFilter == "ORDEM" || _classFilter == "EQUILIBRIO" || _classFilter == "CAOS") && (isUnique || isTactical || !MatchesAlignment(u, _classFilter))) continue;

                ResolveTrainingBuildingAndBranch(u, SquadStructureBranch.GroundBarracks, out var spawner, out var spawnerBranch);
                int branchLv = p.GetStructureLevel(spawnerBranch);
                if (_classFilter == "UNLOCKED" && branchLv < SquadStructureUpgradeRules.RequiredBuildingLevelForUnit(u)) continue;
                if (!MatchesUnitSearch(u, q)) continue;
                BuildTroopCard(grid, u, spawner, spawnerBranch, branchLv, p.WaveConfig.GroundLineup, isArchon: isVoid);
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

        // ── ABA 3: MONSTROS, NAVES, LOTE D & COLETORES ───────────────────────

        private void BuildMonstersAndShipsTab(VisualElement parent, SquadPlayerState p, List<SquadUnitDef> monList, List<SquadUnitDef> shipList)
        {
            bool isVoid = IsVoidPlayer;
            var monHead = new Label(isVoid
                ? LocFmt("pc.head_void_monsters",
                    "FOSSA ABISSAL DE MONSTROS ({0} CRIATURAS & TÁTICAS)",
                    "ABYSSAL MONSTER PIT ({0} CREATURES & TACTICALS)",
                    monList.Count)
                : LocFmt("pc.head_monsters",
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
                BuildTroopCard(monGrid, m, monDen, SquadStructureBranch.MonsterDen, monLv, p.WaveConfig.MonsterLineup, isVoid);

            var shipHead = new Label(isVoid
                ? LocFmt("pc.head_void_ships",
                    "DOCA ORBITAL ARCONDE ({0} NAVES AÉREAS & CÓSMICAS)",
                    "ARCHON ORBITAL DOCK ({0} AIR & COSMIC SHIPS)",
                    shipList.Count)
                : LocFmt("pc.head_ships",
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
                BuildTroopCard(shipGrid, s, hangar, SquadStructureBranch.ShipHangar, shipLv, p.WaveConfig.ShipLineup, isVoid);

            var workHead = new Label(isVoid
                ? Loc("pc.head_void_workers",
                    "COLETOR ARCONDE (DRONE DO VAZIO)",
                    "ARCHON HARVESTER (VOID DRONE)")
                : Loc("pc.head_workers",
                    "COLETORES WARCRAFT (ROVER ARANHA | HOVER DRONE | GOLEM INDÍGENA)",
                    "WARCRAFT HARVESTERS (SPIDER ROVER | HOVER DRONE | GOLEM)"));
            workHead.AddToClassList("pc-section-heading");
            parent.Add(workHead);

            int refLv = p.GetStructureLevel(SquadStructureBranch.MineRefinery);
            var wGrid = new VisualElement();
            wGrid.AddToClassList("pc-grid-3");
            parent.Add(wGrid);
            var workerIds = isVoid
                ? new[] { SquadCatalog.VoidWorker }
                : new[] { SquadCatalog.ExpWorker, SquadConquestCatalog.ExpWorkerDrone, SquadConquestCatalog.ExpWorkerGolem };
            foreach (var wid in workerIds)
            {
                var wd = SquadCatalog.Unit(wid);
                if (wd == null) continue;
                var wSpawner = FindBestProductionBuilding(SquadStructureBranch.Citadel, wid)
                    ?? FindBestProductionBuilding(SquadStructureBranch.MineRefinery, wid);
                var wBranch = wSpawner != null && wSpawner.Building != null
                    ? wSpawner.Building.StructureBranch
                    : SquadStructureBranch.Citadel;
                BuildTroopCard(wGrid, wd, wSpawner, wBranch, refLv, null, isVoid, reqLevelBranch: SquadStructureBranch.MineRefinery);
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
            int reqLv = SquadStructureUpgradeRules.RequiredBuildingLevelForUnit(u);
            string lvReqFmt = LocFmt("hud.level_fmt", "Nv.{0}", "Lv.{0}", reqLv);
            var labelFaction = readOnlyIntel ? u.Faction : _human;
            string reqLabel = (u.Role == SquadUnitRole.Worker || effectiveBranch == SquadStructureBranch.Sanctum) && reqLv > 1
                ? $"{FormatBranchShortLabel(effectiveBranch, labelFaction)} {lvReqFmt}+"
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
                if (u.CostOrganic > 0) AddCostBadge(costRow, IconOrganic, $"{u.CostOrganic}");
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

            bool unlocked = structureLv >= reqLv;
            var actRow = new VisualElement();
            actRow.AddToClassList("pc-actions-row");
            actRow.AddToClassList("pc-actions-row--wrap");
            card.Add(actRow);

            var uidLocal = u.Id;
            var pState = _sim.Player(_human);
            var canTrain = spawner != null ? _sim.CanTrain(spawner, uidLocal) : SquadCommandResult.MissingRequirement;
            string trainTip = BuildTrainButtonTooltip(pState, u, spawner, spawnerBranch, effectiveBranch, reqLv, canTrain);

            var train1Btn = new Button(() => TrainBatch(spawner, spawnerBranch, uidLocal, unitDisplayName, 1));
            train1Btn.AddToClassList("pc-btn");
            train1Btn.AddToClassList("pc-btn--batch");
            train1Btn.AddToClassList(canTrain == SquadCommandResult.Ok ? "pc-btn--cyan" : "pc-btn--disabled");
            train1Btn.text = !unlocked ? reqLabel : "+1";
            train1Btn.SetEnabled(canTrain == SquadCommandResult.Ok);
            train1Btn.tooltip = trainTip;
            _liveTrainBtns.Add((train1Btn, spawnerBranch, uidLocal, "pc-btn--cyan", reqLv, effectiveBranch));
            actRow.Add(train1Btn);

            var train5Btn = new Button(() => TrainBatch(spawner, spawnerBranch, uidLocal, unitDisplayName, 5));
            train5Btn.AddToClassList("pc-btn");
            train5Btn.AddToClassList("pc-btn--batch");
            train5Btn.AddToClassList(canTrain == SquadCommandResult.Ok ? "pc-btn--gold" : "pc-btn--disabled");
            train5Btn.text = "+5";
            train5Btn.SetEnabled(canTrain == SquadCommandResult.Ok);
            train5Btn.tooltip = trainTip;
            _liveTrainBtns.Add((train5Btn, spawnerBranch, uidLocal, "pc-btn--gold", reqLv, effectiveBranch));
            actRow.Add(train5Btn);

            if (waveLineup != null)
            {
                bool inWave = waveLineup.Contains(uidLocal);
                bool isSoleMember = inWave && waveLineup.Count <= 1;
                var waveBtn = new Button(() =>
                {
                    if (waveLineup.Contains(uidLocal))
                    {
                        if (waveLineup.Count <= 1)
                        {
                            SetFeedback(LocFmt("pc.wave_keep_one",
                                "Pelo menos 1 unidade deve permanecer na escalação automática ({0} mantido).",
                                "At least 1 unit must remain in the auto wave roster ({0} kept).",
                                unitDisplayName), true);
                        }
                        else
                        {
                            waveLineup.Remove(uidLocal);
                            SetFeedback(LocFmt("pc.wave_removed",
                                "{0} removido da escalação automática de ondas.",
                                "{0} removed from auto wave roster.",
                                unitDisplayName), false);
                        }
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
                if (!unlocked)
                    waveBtn.tooltip = trainTip;
                else if (isSoleMember)
                    waveBtn.tooltip = LocFmt("pc.wave_keep_one",
                        "Pelo menos 1 unidade deve permanecer na escalação automática ({0} mantido).",
                        "At least 1 unit must remain in the auto wave roster ({0} kept).",
                        unitDisplayName);
                actRow.Add(waveBtn);
            }
        }

        private void TrainBatch(SquadEntity fallbackSpawner, SquadStructureBranch branch, string unitId, string unitName, int count)
        {
            int queued = 0;
            SquadCommandResult lastErr = SquadCommandResult.Ok;
            for (int i = 0; i < count; i++)
            {
                var spawner = FindBestProductionBuilding(branch, unitId) ?? fallbackSpawner;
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
                SetFeedback(FormatCommandResult(lastErr, _human), true);
            RebuildUi();
        }

        // ── ABA 4: TECH TREE TIER 1->5, BASES, PRESETS & ECONOMIA/MIN ────────

        private void BuildTechTreeAndBasesTab(VisualElement parent, SquadPlayerState p)
        {
            bool isVoid = IsVoidPlayer;
            var econHead = new Label(Loc("pc.head_econ",
                "ECONOMIA & TELEMETRIA EM TEMPO REAL",
                "ECONOMY & REAL-TIME TELEMETRY"));
            econHead.AddToClassList("pc-section-heading");
            parent.Add(econHead);

            var econ = SquadTechTreeAndCounterRules.ComputeEconomy(_sim, _human);
            var econGrid = new VisualElement();
            econGrid.AddToClassList("pc-econ-grid");
            parent.Add(econGrid);

            bool upkeepOn = EffectiveUpkeepEnabled || econ.UpkeepEnabled;
            float upMult = upkeepOn && !econ.UpkeepEnabled
                ? SquadCombatRules.UpkeepMultiplier(econ.SupplyUsed, true)
                : econ.UpkeepMultiplier;
            float rateAdjust = (econ.UpkeepMultiplier > 0.01f && upkeepOn && !econ.UpkeepEnabled)
                ? (upMult / econ.UpkeepMultiplier)
                : 1f;
            int minPerMin = Mathf.RoundToInt(econ.MineralsPerMin * rateAdjust);
            int metPerMin = Mathf.RoundToInt(econ.MetalsPerMin * rateAdjust);
            int orgPerMin = Mathf.RoundToInt(econ.OrganicPerMin * rateAdjust);
            int upPct = Mathf.RoundToInt(upMult * 100f);
            string upIcon = upMult >= 0.99f ? IconUpkeepNone : upMult >= 0.65f ? IconUpkeepLow : IconUpkeepHigh;
            string upBand = !string.IsNullOrEmpty(econ.UpkeepBandLabel)
                ? econ.UpkeepBandLabel
                : SquadTechTreeAndCounterRules.UpkeepBandLabelFor(econ.SupplyUsed);
            string upLabel = !upkeepOn
                ? Loc("pc.econ_upkeep_off", "UPKEEP (DESAT.)", "UPKEEP (OFF)")
                : LocFmt("pc.econ_upkeep_band", "UPKEEP ({0})", "UPKEEP ({0})", LocPt(upBand));

            string orgTooltip = LocFmt("pc.econ_organic_tip",
                "Orgânico em estoque: {0}\nTaxa estimada: {1}/min ({2} coletor(es) ativos)\nTropas vivas: {3} ({4} org.) | Na fila: {5} org.",
                "Stored Organic: {0}\nEstimated rate: {1}/min ({2} active harvester(s))\nLiving troops: {3} ({4} org.) | Queued: {5} org.",
                econ.OrganicStored, orgPerMin, econ.ActiveOrganicMiners,
                econ.OrganicLivingTroopCount, econ.OrganicLivingTroopCost, econ.OrganicQueuedCost);
            bool orgWarn = econ.OrganicLivingTroopCount > 0 && econ.OrganicStored <= 0 && econ.ActiveOrganicMiners == 0;

            string armyLabel = (econ.OrganicLivingTroopCount > 0 || econ.OrganicQueuedCost > 0)
                ? LocFmt("pc.econ_army_org",
                    "COMBATE ({0} viv. | {1}+{2} org)",
                    "COMBAT ({0} liv. | {1}+{2} org)",
                    econ.OrganicLivingTroopCount, econ.OrganicLivingTroopCost, econ.OrganicQueuedCost)
                : Loc("pc.econ_army", "UNIDADES COMBATE", "COMBAT UNITS");

            AddEconCard(econGrid, IconCrystal, $"{minPerMin}/min", Loc("pc.econ_crystals", "CRISTAIS ESTIM.", "EST. CRYSTALS"), false);
            AddEconCard(econGrid, IconMetal, $"{metPerMin}/min", Loc("pc.econ_metal", "METAL ESTIM.", "EST. METAL"), false);
            AddEconCard(econGrid, IconOrganic, $"{orgPerMin}/min",
                LocFmt("pc.econ_organic_sub",
                    "ORGÂNICO ({0} col. | {1})",
                    "ORGANIC ({0} harv. | {1})",
                    econ.ActiveOrganicMiners, econ.OrganicStored),
                orgWarn, orgTooltip);
            AddEconCard(econGrid, upIcon, $"{upPct}%", upLabel, upkeepOn && upMult < 0.99f);
            AddEconCard(econGrid, IconWorker, $"{econ.ActiveMiners}",
                econ.ActiveOrganicMiners > 0
                    ? LocFmt("pc.econ_miners_org", "COLETORES ({0} org.)", "MINERS ({0} org.)", econ.ActiveOrganicMiners)
                    : Loc("pc.econ_miners", "COLETORES ATIVOS", "ACTIVE MINERS"),
                false);
            AddEconCard(econGrid, econ.IdleWorkers > 0 ? IconWarning : IconWorker, $"{econ.IdleWorkers}", Loc("pc.econ_idle", "OCIOSOS [.]", "IDLE [.]"), econ.IdleWorkers > 0);
            AddEconCard(econGrid, IconArmy, $"{econ.TotalArmyUnits}", armyLabel, false, orgTooltip);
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

            var techHead = new Label(isVoid
                ? Loc("pc.head_void_tech_tree",
                    "ÁRVORE TECNOLÓGICA ARCONDE (TIER 1 a TIER 5)",
                    "ARCHON TECH TREE (TIER 1 to TIER 5)")
                : Loc("pc.head_tech_tree",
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

                        string localizedSummary = !string.IsNullOrEmpty(node.SummaryPt) ? LocPt(node.SummaryPt) : "";
                        if (!string.IsNullOrEmpty(localizedSummary))
                        {
                            var sumLbl = new Label(localizedSummary);
                            sumLbl.AddToClassList("pc-tech-node-meta");
                            card.Add(sumLbl);
                        }

                        if (node.UnlockedUnitCount > 0)
                        {
                            var unlockRow = new VisualElement();
                            unlockRow.AddToClassList("pc-cost-row");
                            AddCostBadge(unlockRow, IconArmy,
                                LocFmt("pc.tech_unlocked_units",
                                    "{0} liberadas",
                                    "{0} unlocked",
                                    node.UnlockedUnitCount));
                            card.Add(unlockRow);
                        }

                        if (!string.IsNullOrEmpty(node.RequiresTextPt) && !node.IsCompleted)
                        {
                            var req = new Label($"Req: {LocPt(node.RequiresTextPt)}");
                            req.AddToClassList("pc-tech-node-req");
                            card.Add(req);
                        }

                        string tip = LocPt(node.NamePt);
                        if (!string.IsNullOrEmpty(localizedSummary)) tip += "\n" + localizedSummary;
                        if (node.UnlockedUnitCount > 0)
                            tip += "\n" + LocFmt("pc.tech_unlocked_units_tip",
                                "Unidades liberadas: {0}",
                                "Unlocked units: {0}",
                                node.UnlockedUnitCount);
                        card.tooltip = tip;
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
                bool okBuild = EvaluateBuildAvailability(p, def.Id, out bool hasReq, out bool canAfford, out string buildTooltip);

                var card = new VisualElement();
                card.AddToClassList("pc-build-card");
                if (isVoid) card.AddToClassList("pc-card--troop-archon");
                AddCardSlotFrame(card, isVoid);

                var nm = new Label(LocPt(def.NamePt));
                nm.AddToClassList("pc-card-title");
                if (isVoid) nm.AddToClassList("pc-card-title--archon");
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
                bNow.AddToClassList(okBuild ? "pc-btn--emerald" : "pc-btn--disabled");
                CosmicUi.SetButtonIconAndText(bNow, IconBuild,
                    Loc("pc.build_now", "CONSTRUIR AGORA", "BUILD NOW"), 14f, 6f);
                bNow.SetEnabled(okBuild);
                bNow.tooltip = buildTooltip;
                _liveBuildBtns.Add((bNow, capturedBid, "pc-btn--emerald"));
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
            var enemy = EnemyFaction;
            if (enemy == SquadFaction.Expedition)
            {
                BuildAnuEnemyIntelContent(parent, enemy);
                return;
            }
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

        private void BuildAnuEnemyIntelContent(VisualElement parent, SquadFaction enemy)
        {
            var ep = _sim.Player(enemy);
            SquadEntity citadel = null;
            int enemyTowers = 0;
            foreach (var e in _sim.Entities)
            {
                if (!e.Alive || e.Faction != enemy || !e.IsBuilding) continue;
                if (e.Building.IsMain) citadel = e;
                if (e.Building.StructureBranch == SquadStructureBranch.Tower) enemyTowers++;
            }

            string citStatus = citadel != null
                ? LocFmt("pc.anu_citadel_status",
                    "CIDADELA SOBERANA ANU: {0}/{1} HP (Nv.{2})  |  Torres Solares: {3} (Nv.{4})  |  Ondas ANU: #{5}",
                    "ANU SOVEREIGN CITADEL: {0}/{1} HP (Lv.{2})  |  Solar Towers: {3} (Lv.{4})  |  Waves: #{5}",
                    Mathf.CeilToInt(citadel.Hp),
                    Mathf.CeilToInt(citadel.MaxHp),
                    ep.GetStructureLevel(SquadStructureBranch.Citadel),
                    enemyTowers,
                    ep.GetStructureLevel(SquadStructureBranch.Tower),
                    ep.WaveConfig.WavesDispatched)
                : Loc("pc.anu_citadel_destroyed", "CIDADELA ANU DESTRUÍDA!", "ANU CITADEL DESTROYED!").ToUpperInvariant();

            var banner = new VisualElement();
            banner.AddToClassList("pc-status-banner");
            AddPngIcon(banner, IconStar, 20f);
            var bannerLbl = new Label(citStatus);
            bannerLbl.AddToClassList("pc-feedback-text");
            banner.Add(bannerLbl);
            parent.Add(banner);

            var groundList = BuildFactionGroundRoster(SquadFaction.Expedition);
            var groundHead = new Label(LocFmt("pc.head_anu_intel_ground",
                "CLASSES E HERÓIS ÚNICOS DA ALIANÇA ANU ({0})",
                "ANU ALLIANCE CLASSES & UNIQUE HEROES ({0})",
                groundList.Count));
            groundHead.AddToClassList("pc-section-heading");
            parent.Add(groundHead);
            var groundGrid = new VisualElement();
            groundGrid.AddToClassList("pc-grid-3");
            parent.Add(groundGrid);
            foreach (var u in groundList)
            {
                var br = u.Id == "anu_cls_nucleo_primordial" || IsAnuUniqueUnit(u.Id)
                    ? SquadStructureBranch.Sanctum
                    : SquadStructureBranch.GroundBarracks;
                BuildTroopCard(groundGrid, u, null, br, 5, null, false, readOnlyIntel: true);
            }

            var monList = BuildFactionMonsterRoster(SquadFaction.Expedition);
            var monHead = new Label(LocFmt("pc.head_anu_intel_monsters",
                "MONSTROS ALIADOS ANU ({0})",
                "ANU ALLIED MONSTERS ({0})",
                monList.Count));
            monHead.AddToClassList("pc-section-heading");
            parent.Add(monHead);
            var monGrid = new VisualElement();
            monGrid.AddToClassList("pc-grid-3");
            parent.Add(monGrid);
            foreach (var u in monList)
                BuildTroopCard(monGrid, u, null, SquadStructureBranch.MonsterDen, 5, null, false, readOnlyIntel: true);

            var shipList = BuildFactionShipRoster(SquadFaction.Expedition);
            var shipHead = new Label(LocFmt("pc.head_anu_intel_ships",
                "NAVES DA FROTA ESTELAR ANU ({0})",
                "ANU STARFLEET SHIPS ({0})",
                shipList.Count));
            shipHead.AddToClassList("pc-section-heading");
            parent.Add(shipHead);
            var shipGrid = new VisualElement();
            shipGrid.AddToClassList("pc-grid-3");
            parent.Add(shipGrid);
            foreach (var u in shipList)
                BuildTroopCard(shipGrid, u, null, SquadStructureBranch.ShipHangar, 5, null, false, readOnlyIntel: true);
        }

        private static bool IsAnuUniqueUnit(string unitId)
        {
            if (string.IsNullOrEmpty(unitId)) return false;
            var uniques = SquadConquestCatalog.AnuUniqueClasses;
            for (int i = 0; i < uniques.Count; i++)
                if (uniques[i] != null && string.Equals(uniques[i].Id, unitId, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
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
                "Falha ao carregar a cena Scene_ArchonBase. Verifique o BuildSettings apenas se ela estiver ausente.",
                "Failed to load Scene_ArchonBase. Check BuildSettings only if the scene is missing."), true);
            RebuildUi();
        }

        // ── Strip de Fila Global de Producao ao Vivo ─────────────────────────

        private void BuildGlobalQueueStrip(VisualElement shell)
        {
            var strip = new VisualElement();
            strip.AddToClassList("pc-global-queue-strip");
            strip.style.flexWrap = Wrap.NoWrap;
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

            _liveQueueScroll = new ScrollView(ScrollViewMode.Vertical);
            _liveQueueScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _liveQueueScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _liveQueueScroll.AddToClassList("pc-global-queue-list");
            _liveQueueScroll.style.flexGrow = 1f;
            _liveQueueScroll.style.flexShrink = 1f;
            _liveQueueScroll.style.minWidth = 0f;
            _liveQueueScroll.style.maxHeight = 100f;
            _liveQueueScroll.contentContainer.style.flexDirection = FlexDirection.Row;
            _liveQueueScroll.contentContainer.style.flexWrap = Wrap.Wrap;
            _liveQueueScroll.contentContainer.style.alignItems = Align.Center;
            strip.Add(_liveQueueScroll);

            _liveQueueList = _liveQueueScroll.contentContainer;
            PopulateGlobalQueueChips(_liveQueueList);
        }

        private void PopulateGlobalQueueChips(VisualElement container)
        {
            float savedQueueScrollY = _liveQueueScroll != null ? _liveQueueScroll.scrollOffset.y : 0f;
            container.Clear();
            var items = SquadTechTreeAndCounterRules.BuildGlobalProductionQueue(_sim, _human);
            if (items == null || items.Count == 0)
            {
                var empty = new Label(IsVoidPlayer
                    ? Loc("pc.global_queue_empty_void",
                        "Nenhum item em produção nas estruturas Arconde.",
                        "No items in Archon production queues.")
                    : Loc("pc.global_queue_empty",
                        "Nenhum item em produção nas estruturas ANU.",
                        "No items in ANU production queues."));
                empty.AddToClassList("pc-global-queue-empty");
                container.Add(empty);
                return;
            }

            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                int bid = item.BuildingId;
                int qIdx = item.QueueIndex;
                string itemDisplayName = LocPt(item.ItemNamePt);
                string buildingDisplayName = LocPt(item.BuildingNamePt);
                int pct = Mathf.RoundToInt(Mathf.Clamp01(item.Progress01) * 100f);

                var chip = new Button(() =>
                {
                    var b = _sim.GetAlive(bid);
                    if (b != null && b.IsBuilding && b.Faction == _human)
                    {
                        _sim.CancelProduction(b, qIdx);
                        SetFeedback(LocFmt("pc.queue_cancelled",
                            "Cancelado: {0} (reembolso 100%).",
                            "Cancelled: {0} (100% refund).",
                            itemDisplayName), false);
                        RebuildUi();
                    }
                });
                chip.AddToClassList("pc-queue-chip");
                chip.style.flexShrink = 0f;
                chip.style.marginBottom = 4f;
                chip.tooltip = string.IsNullOrEmpty(buildingDisplayName)
                    ? $"{itemDisplayName} ({pct}%)"
                    : $"{buildingDisplayName} - {itemDisplayName} ({pct}%)";
                var lbl = new Label($"{itemDisplayName} ({pct}%)");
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

            if (savedQueueScrollY > 0.1f && _liveQueueScroll != null)
            {
                var scrollRef = _liveQueueScroll;
                scrollRef.schedule.Execute(() => { scrollRef.scrollOffset = new Vector2(0f, savedQueueScrollY); });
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
            return LocFmt("pc.upkeep_pill_fmt", "Upkeep: {0}% ({1})", "Upkeep: {0}% ({1})", pct, band);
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

        private SquadEntity FindPlayerBuilding(SquadStructureBranch branch, string unitId = null)
        {
            foreach (var e in _sim.Entities)
            {
                if (!e.IsCompleteBuilding || e.Faction != _human || e.Building == null || e.Building.StructureBranch != branch) continue;
                if (!string.IsNullOrEmpty(unitId) && (e.Building.Trains == null || Array.IndexOf(e.Building.Trains, unitId) < 0)) continue;
                return e;
            }
            return null;
        }

        private SquadEntity FindBestProductionBuilding(SquadStructureBranch branch, string unitId = null)
        {
            SquadEntity best = null;
            foreach (var e in _sim.Entities)
            {
                if (!e.IsCompleteBuilding || e.Faction != _human || e.Building == null || e.Building.StructureBranch != branch) continue;
                if (!string.IsNullOrEmpty(unitId) && (e.Building.Trains == null || Array.IndexOf(e.Building.Trains, unitId) < 0)) continue;
                if (best == null || e.Production.Count < best.Production.Count) best = e;
            }
            return best;
        }

        private void ResolveTrainingBuildingAndBranch(SquadUnitDef u, SquadStructureBranch defaultBranch, out SquadEntity spawner, out SquadStructureBranch branch)
        {
            spawner = null;
            branch = defaultBranch;
            if (u == null || _sim == null) return;

            SquadEntity best = null;
            foreach (var e in _sim.Entities)
            {
                if (!e.IsCompleteBuilding || e.Faction != _human || e.Building == null || e.Building.Trains == null) continue;
                if (Array.IndexOf(e.Building.Trains, u.Id) < 0) continue;
                if (best == null || e.Production.Count < best.Production.Count) best = e;
            }
            if (best != null)
            {
                spawner = best;
                branch = best.Building.StructureBranch;
                return;
            }

            foreach (var bid in SquadCatalog.BuildMenuOf(_human))
            {
                var def = SquadCatalog.Building(bid);
                if (def?.Trains == null) continue;
                if (Array.IndexOf(def.Trains, u.Id) >= 0)
                {
                    branch = def.StructureBranch;
                    return;
                }
            }
        }

        private bool EvaluateBuildAvailability(SquadPlayerState p, string buildingId, out bool hasReq, out bool canAfford, out string tooltip)
        {
            hasReq = false;
            canAfford = false;
            tooltip = "";
            if (_sim == null || p == null || string.IsNullOrEmpty(buildingId)) return false;

            var def = SquadCatalog.Building(buildingId);
            if (def == null)
            {
                tooltip = Loc("err.invalid_target", "Comando inválido.", "Invalid command.");
                return false;
            }

            hasReq = string.IsNullOrEmpty(def.RequiresBuilding) || _sim.HasCompleted(_human, def.RequiresBuilding);
            bool hasMin = p.Minerals >= def.CostMinerals;
            bool hasMet = p.Metals >= def.CostMetals;
            canAfford = hasMin && hasMet;

            if (hasReq && canAfford)
            {
                tooltip = LocPt(def.NamePt);
                return true;
            }

            var reasons = new List<string>(3);
            if (!hasReq)
            {
                var reqDef = SquadCatalog.Building(def.RequiresBuilding);
                string reqName = reqDef != null ? LocPt(reqDef.NamePt) : def.RequiresBuilding;
                reasons.Add(LocFmt("pc.requires_fmt", "Requer: {0}", "Requires: {0}", reqName));
            }
            if (!hasMin)
            {
                reasons.Add(LocFmt("pc.tip_need_minerals",
                    "Cristais insuficientes: {0}/{1}.",
                    "Insufficient crystals: {0}/{1}.",
                    p.Minerals, def.CostMinerals));
            }
            if (!hasMet)
            {
                reasons.Add(LocFmt("pc.tip_need_metals",
                    "Metal insuficiente: {0}/{1}.",
                    "Insufficient metal: {0}/{1}.",
                    p.Metals, def.CostMetals));
            }
            tooltip = string.Join("\n", reasons);
            return false;
        }

        private string BuildUpgradeButtonTooltip(
            SquadPlayerState p,
            SquadStructureBranch branch,
            SquadStructureUpgradeRules.UpgradeSpec upSpec,
            SquadCommandResult canRes,
            bool hasBuilding,
            bool isMax)
        {
            if (isMax)
                return Loc("err.max_level", "Já está no nível máximo.", "Already at max level.");
            if (upSpec == null)
                return FormatCommandResult(canRes, _human);
            if (canRes == SquadCommandResult.Ok)
                return LocPt(upSpec.BenefitSummaryPt);

            var reasons = new List<string>(3);
            if (!hasBuilding)
            {
                reasons.Add(LocFmt("pc.tip_need_building",
                    "Construa primeiro: {0}.",
                    "Build first: {0}.",
                    LocPt(SquadStructureUpgradeRules.BranchNamePt(branch, _human))));
            }
            if (branch != SquadStructureBranch.Citadel && p != null && p.GetStructureLevel(SquadStructureBranch.Citadel) < upSpec.RequiredCitadelLevel)
            {
                reasons.Add(LocFmt("pc.tip_need_citadel",
                    "Requer Cidadela Nv.{0}+ (atual: Nv.{1}).",
                    "Requires Citadel Lv.{0}+ (current: Lv.{1}).",
                    upSpec.RequiredCitadelLevel,
                    p.GetStructureLevel(SquadStructureBranch.Citadel)));
            }
            if (p != null && p.Minerals < upSpec.CostMinerals)
            {
                reasons.Add(LocFmt("pc.tip_need_minerals",
                    "Cristais insuficientes: {0}/{1}.",
                    "Insufficient crystals: {0}/{1}.",
                    p.Minerals, upSpec.CostMinerals));
            }
            if (p != null && p.Metals < upSpec.CostMetals)
            {
                reasons.Add(LocFmt("pc.tip_need_metals",
                    "Metal insuficiente: {0}/{1}.",
                    "Insufficient metal: {0}/{1}.",
                    p.Metals, upSpec.CostMetals));
            }
            return reasons.Count > 0 ? string.Join("\n", reasons) : FormatCommandResult(canRes, _human);
        }

        private string BuildTrainButtonTooltip(
            SquadPlayerState p,
            SquadUnitDef u,
            SquadEntity spawner,
            SquadStructureBranch spawnerBranch,
            SquadStructureBranch reqLevelBranch,
            int reqLevel,
            SquadCommandResult canTrain)
        {
            if (canTrain == SquadCommandResult.Ok)
                return u != null ? LocPt(u.NamePt) : "";
            if (spawner == null)
                return LocFmt("pc.tip_need_building",
                    "Construa primeiro: {0}.",
                    "Build first: {0}.",
                    LocPt(SquadStructureUpgradeRules.BranchNamePt(spawnerBranch, _human)));
            if (p != null && reqLevelBranch != SquadStructureBranch.None && p.GetStructureLevel(reqLevelBranch) < reqLevel)
                return LocFmt("pc.tip_need_branch_lv",
                    "Requer {0} Nv.{1}+ (atual: Nv.{2}).",
                    "Requires {0} Lv.{1}+ (current: Lv.{2}).",
                    FormatBranchShortLabel(reqLevelBranch, _human),
                    reqLevel,
                    p.GetStructureLevel(reqLevelBranch));
            if (u != null && p != null)
            {
                if (canTrain == SquadCommandResult.NotEnoughMinerals)
                    return LocFmt("pc.tip_need_minerals", "Cristais insuficientes: {0}/{1}.", "Insufficient crystals: {0}/{1}.", p.Minerals, u.CostMinerals);
                if (canTrain == SquadCommandResult.NotEnoughMetals)
                    return LocFmt("pc.tip_need_metals", "Metal insuficiente: {0}/{1}.", "Insufficient metal: {0}/{1}.", p.Metals, u.CostMetals);
                if (canTrain == SquadCommandResult.NotEnoughOrganic)
                    return LocFmt("pc.tip_need_organic", "Orgânico insuficiente: {0}/{1}.", "Not enough Organic: {0}/{1}.", p.Organic, u.CostOrganic);
            }
            return FormatCommandResult(canTrain, _human);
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

        private static void AddEconCard(VisualElement parent, string iconPath, string value, string label, bool warn, string tooltip = null)
        {
            var card = new VisualElement();
            card.AddToClassList("pc-econ-card");
            if (warn) card.AddToClassList("pc-econ-card--warn");
            if (!string.IsNullOrEmpty(tooltip)) card.tooltip = tooltip;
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

        private static string FormatCommandResult(SquadCommandResult r, SquadFaction faction = SquadFaction.Expedition)
        {
            switch (r)
            {
                case SquadCommandResult.NotEnoughMinerals:
                    return Loc("err.insufficient_resources", "Cristais insuficientes.", "Insufficient crystals.");
                case SquadCommandResult.NotEnoughMetals:
                    return Loc("err.insufficient_metals", "Metal insuficiente.", "Insufficient metal.");
                case SquadCommandResult.NotEnoughOrganic:
                    return Loc("err.insufficient_organic", "Orgânico insuficiente.", "Not enough Organic.");
                case SquadCommandResult.SupplyBlocked:
                    return faction == SquadFaction.Void
                        ? LocalizationCatalog.T("Suprimento esgotado: construa mais Pilares de Sifão.", "Supply capped: build more Siphon Pylons.", ActiveLang)
                        : LocalizationCatalog.T("Suprimento esgotado: construa mais Pilares de Suprimento.", "Supply capped: build more Supply Pillars.", ActiveLang);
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
            switch (preset)
            {
                case SquadWavePreset.Rush: return Loc("pc.preset_rush", "Rush Rápido", "Fast Rush");
                case SquadWavePreset.Siege: return Loc("pc.preset_siege", "Cerco Pesado", "Heavy Siege");
                case SquadWavePreset.AirSuperiority: return Loc("pc.preset_air", "Superioridade Aérea e Cósmica", "Air & Cosmic Superiority");
                case SquadWavePreset.HeroEscort: return Loc("pc.preset_hero", "Escolta de Heróis", "Hero Escort");
                default: return Loc("pc.preset_balanced", "Equilibrado", "Balanced");
            }
        }

        private static string FormatBranchShortLabel(SquadStructureBranch branch, SquadFaction faction = SquadFaction.Expedition)
        {
            bool isVoid = faction == SquadFaction.Void;
            switch (branch)
            {
                case SquadStructureBranch.Citadel:
                    return isVoid
                        ? Loc("pc.br_short_archon_citadel", "Cidadela Catedral", "Cathedral Citadel")
                        : Loc("pc.br_short_citadel", "Cidadela", "Citadel");
                case SquadStructureBranch.Tower:
                    return isVoid
                        ? Loc("pc.br_short_archon_tower", "Espinho", "Spire")
                        : Loc("pc.br_short_tower", "Torre", "Tower");
                case SquadStructureBranch.GroundBarracks:
                    return isVoid
                        ? Loc("pc.br_short_archon_barracks", "Cripta", "Crypt")
                        : Loc("pc.br_short_barracks", "Quartel", "Barracks");
                case SquadStructureBranch.MonsterDen:
                    return isVoid
                        ? Loc("pc.br_short_archon_monster", "Fossa", "Abyss Pit")
                        : Loc("pc.br_short_monster", "Santuário", "Sanctuary");
                case SquadStructureBranch.ShipHangar:
                    return isVoid
                        ? Loc("pc.br_short_archon_hangar", "Doca", "Dock")
                        : Loc("pc.br_short_hangar", "Hangar", "Hangar");
                case SquadStructureBranch.MineRefinery:
                    return isVoid
                        ? Loc("pc.br_short_archon_refinery", "Extrator", "Extractor")
                        : Loc("pc.br_short_refinery", "Refinaria", "Refinery");
                case SquadStructureBranch.GeneralAltar:
                    return Loc("pc.br_short_general_altar", "Altar", "Altar");
                case SquadStructureBranch.Forge:
                    return isVoid
                        ? Loc("pc.br_short_archon_forge", "Forja Distorção", "Warp Forge")
                        : Loc("pc.br_short_forge", "Forja", "Forge");
                case SquadStructureBranch.SupplyPylon:
                    return isVoid
                        ? Loc("pc.br_short_archon_pylon", "Pilar", "Pylon")
                        : Loc("pc.br_short_supply_pylon", "Obelisco", "Obelisk");
                case SquadStructureBranch.Sanctum:
                    return isVoid
                        ? Loc("pc.br_short_archon_sanctum", "Obelisco", "War Obelisk")
                        : Loc("pc.br_short_sanctum", "Liceu", "Lyceum");
                default:
                    return Loc("pc.br_short_base", "Base", "Base");
            }
        }
    }
}
