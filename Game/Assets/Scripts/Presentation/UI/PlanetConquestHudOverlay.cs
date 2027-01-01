using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// HUD Cósmico AAA de Conquista Planetária & Colônia (exibido na superfície dos planetas em `PlanetDiscover.unity`):
    /// - Roda em um `UIDocument` isolado (`PlanetConquestHudDocument`) com `PanelSettings` próprio para impedir hijack de `.pd-root`.
    /// - Em planeta NÃO conquistado: rastreador em 3 etapas (Órbita 3D -> Conquista RTS -> Modo Base) sem bypass de pouso `[L]` antes da vitória RTS.
    /// - Em planeta CONQUISTADO: header limpo em 3 faixas sem sobreposição (título + pills / ações / progresso + chips PNG de recursos).
    /// - Ao fundar uma base (pouso completo da Gota d'Água): banner cerimonial posicionado dinamicamente abaixo do card principal.
    /// </summary>
    public sealed class PlanetConquestHudOverlay : MonoBehaviour
    {
        public const string StylesheetResourcePath = "UI/TerraNovaBaseAaa";
        private const string RuntimeThemeResourcePath = "UI/UnityDefaultRuntimeTheme";
        private const string DocumentObjectName = "PlanetConquestHudDocument";
        private const float BannerHoldSeconds = 5.2f;
        private const float BannerFadeOutSeconds = 0.75f;

        // Ícones PNG reais (Resources/Textures/UI/) — zero glifo-ícone Unicode
        private const string IconSob = "Textures/UI/GemSanctuary/icon_sob";
        private const string IconBuild = "Textures/UI/PlanetaryConquest/Icons/icon_pc_build";
        private const string IconUpgrade = "Textures/UI/PlanetaryConquest/Icons/icon_pc_upgrade";
        private const string IconMetal = "Textures/UI/PlanetaryConquest/Icons/icon_pc_metal";
        private const string IconCrystal = "Textures/UI/PlanetaryConquest/Icons/icon_pc_crystal";
        private const string IconOrganic = "Textures/UI/PlanetaryConquest/Icons/icon_pc_organic";
        private const string IconWarning = "Textures/UI/PlanetaryConquest/Icons/icon_pc_warning";
        private const string IconCheck = "Textures/UI/PlanetaryConquest/Icons/icon_pc_check";
        private const string IconCancel = "Textures/UI/PlanetaryConquest/Icons/icon_pc_cancel";
        private const string IconStar = "Textures/UI/PlanetaryConquest/Icons/icon_pc_star";
        private const string IconArmy = "Textures/UI/PlanetaryConquest/Icons/icon_pc_army";
        private const string IconShield = "Textures/UI/PlanetaryConquest/Icons/icon_pc_cmd_shield";
        private const string IconOrbital = "Textures/UI/PlanetaryConquest/Icons/icon_pc_orbital";
        private const string IconMothership = "Textures/UI/SpaceDeath/icon_space_death_mothership_anchor";
        private const string IconBuildTimer = "Textures/UI/ConstructionVfx/icon_build_timer";
        private const string IconBuildUpgrading = "Textures/UI/ConstructionVfx/icon_build_upgrading";

        private GameObject _docHost;
        private PanelSettings _panelSettings;
        private UIDocument _document;
        private VisualElement _root;

        private VisualElement _trackerCard;
        private VisualElement _accentBar;
        private VisualElement _trackerTagPill;
        private Label _trackerTag;
        private Label _trackerTitle;
        private Label _levelPill;
        private Label _trackerObjective;

        private VisualElement _stepperRow;
        private readonly VisualElement[] _stepDots = new VisualElement[3];
        private readonly VisualElement[] _stepChecks = new VisualElement[3];
        private readonly Label[] _stepLabels = new Label[3];

        // Barra de progresso da colônia + recursos ao vivo com ícones PNG
        private VisualElement _colonyMetaRow;
        private Label _buildingsProgressLabel;
        private VisualElement _buildingsCompleteIcon;
        private VisualElement _buildingsProgressFill;
        private VisualElement _colonyBonusWrap;
        private Label _colonyBonusLabel;
        private VisualElement _missingResourcesRow;
        private VisualElement _colonyUpgradeTimeBadge;
        private Label _colonyUpgradeTimeLabel;
        private VisualElement _colonyUpgradeRow;
        private Label _colonyUpgradeProgressLabel;
        private VisualElement _colonyUpgradeProgressFill;
        private Button _colonyUpgradeCancelBtn;
        private Label _resSobValue;
        private Label _resMetValue;
        private Label _resMinValue;
        private Label _resOrgValue;

        private Button _buildModeBtn;
        private Button _primaryActionBtn;
        private Button _secondaryActionBtn;
        private Button _shipReturnBtn;

        // Chip resumo dos Bônus de Império Galáctico + Banner de Cerco Arconde ativo
        private VisualElement _empireBonusWrap;
        private Label _empireBonusChip;
        private VisualElement _siegeBanner;
        private Label _siegeLabel;
        private Button _defendSiegeBtn;
        private bool _siegePulseActive;
        private float _siegePulseTime;

        // Banner cerimonial de fundação da base (em fluxo vertical logo abaixo do tracker)
        private VisualElement _victoryBanner;
        private Label _victoryTag;
        private Label _victoryTitle;
        private Label _victorySubtitle;
        private VisualElement _victoryRewardsList;
        private float _victoryTimer;
        private bool _victoryVisible;

        private GameSession _session;
        private Func<MothershipLandingAndGravityCollectorController> _mothershipProvider;
        private Action _onOpenBuildMode;
        private Action _onSummonMothership;
        private Action _onCancelMothershipHover;
        private Action _onCollectTributes;
        private Action _onUpgradeColony;
        private Action _onReturnToMotherShip;
        private Action _onLaunchConquestBattle;
        private Action _onDefendSiege;
        private Action _onCancelColonyUpgrade;

        private Action _primaryCallback;
        private Action _secondaryCallback;
        private bool _primaryHooked;
        private bool _secondaryHooked;

        private bool _isBuilt;
        private bool _isVisible;
        private bool _modalHidden;
        private string _lastSignature;
        private float _upgradeRefreshTimer;
        private bool _wasColonyUpgrading;

        public bool IsVictoryBannerShowing => _victoryVisible;
        public bool IsTrackerVisible => _isVisible && !_modalHidden && _trackerCard != null && _trackerCard.style.display != DisplayStyle.None;

        public void Initialize(
            GameSession session,
            Func<MothershipLandingAndGravityCollectorController> mothershipProvider,
            Action onOpenBuildMode,
            Action onSummonMothership,
            Action onCancelMothershipHover,
            Action onCollectTributes,
            Action onUpgradeColony,
            Action onReturnToMotherShip,
            Action onLaunchConquestBattle = null,
            Action onDefendSiege = null,
            Action onCancelColonyUpgrade = null,
            bool deferBuild = false)
        {
            _session = session;
            _mothershipProvider = mothershipProvider;
            _onOpenBuildMode = onOpenBuildMode;
            _onSummonMothership = onSummonMothership;
            _onCancelMothershipHover = onCancelMothershipHover;
            _onCollectTributes = onCollectTributes;
            _onUpgradeColony = onUpgradeColony;
            _onReturnToMotherShip = onReturnToMotherShip;
            _onLaunchConquestBattle = onLaunchConquestBattle;
            _onDefendSiege = onDefendSiege;
            _onCancelColonyUpgrade = onCancelColonyUpgrade;

            if (deferBuild)
            {
                _isVisible = false;
                return;
            }

            EnsureBuilt();
            RefreshNow(force: true);
        }

        public void SetVisible(bool visible)
        {
            if (!visible && !_isBuilt)
            {
                _isVisible = false;
                return;
            }
            if (_isBuilt && _isVisible == visible)
            {
                if (!visible)
                {
                    if (_trackerCard != null)
                        _trackerCard.style.display = DisplayStyle.None;
                    HideVictoryBanner();
                    StopSiegePulse();
                }
                else if (_modalHidden != IsBlockedByExternalModal())
                {
                    RefreshNow(force: true);
                }
                return;
            }
            _isVisible = visible;
            if (visible && !_isBuilt)
                EnsureBuilt();
            if (!visible)
            {
                if (_trackerCard != null)
                    _trackerCard.style.display = DisplayStyle.None;
                HideVictoryBanner();
                StopSiegePulse();
                return;
            }
            RefreshNow(force: true);
        }

        private void HideVictoryBanner()
        {
            _victoryVisible = false;
            _victoryTimer = 0f;
            if (_victoryBanner != null)
            {
                _victoryBanner.style.display = DisplayStyle.None;
                _victoryBanner.style.opacity = 1f;
            }
        }

        private void StopSiegePulse()
        {
            _siegePulseActive = false;
            _siegePulseTime = 0f;
            if (_siegeBanner != null)
            {
                _siegeBanner.RemoveFromClassList("tn-siege-banner--pulse");
                var nullColor = new StyleColor(StyleKeyword.Null);
                _siegeBanner.style.borderTopColor = nullColor;
                _siegeBanner.style.borderRightColor = nullColor;
                _siegeBanner.style.borderBottomColor = nullColor;
                _siegeBanner.style.borderLeftColor = nullColor;
                _siegeBanner.style.opacity = new StyleFloat(StyleKeyword.Null);
            }
        }

        private void OnDestroy()
        {
            if (_root != null)
            {
                UIInputBlocker.UnregisterPanelRoot(_root);
                _root = null;
            }
            if (_panelSettings != null)
            {
                SafeDestroy(_panelSettings);
                _panelSettings = null;
            }
            if (_docHost != null)
            {
                SafeDestroy(_docHost);
                _docHost = null;
            }
            _document = null;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }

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

        private static string SafeFormat(string pattern, params object[] args)
        {
            if (string.IsNullOrEmpty(pattern) || args == null || args.Length == 0)
                return pattern ?? string.Empty;
            try { return string.Format(pattern, args); }
            catch (FormatException) { return pattern; }
        }

        private static string LocStageLabel(PlanetConquestStage stage)
        {
            switch (stage)
            {
                case PlanetConquestStage.OrbitalContested:
                    return Loc("conquest.stage_orbital", "ÓRBITA HOSTIL", "HOSTILE ORBIT").ToUpperInvariant();
                case PlanetConquestStage.GroundConquestBattle:
                    return Loc("modal.ground_battle", "CONQUISTA (RTS)", "GROUND BATTLE").ToUpperInvariant();
                case PlanetConquestStage.ReadyForMothershipLanding:
                    return Loc("modal.ready_landing", "POUSAR NAVE-MÃE", "READY FOR LANDING").ToUpperInvariant();
                case PlanetConquestStage.Conquered:
                    return Loc("modal.conquered", "CONQUISTADO", "CONQUERED").ToUpperInvariant();
                default:
                    return Loc("conquest.stage_unexplored", "INEXPLORADO", "UNEXPLORED").ToUpperInvariant();
            }
        }

        private static string LocNextObjective(PlanetNode planet, PlanetConquestRecord record)
        {
            string name = planet != null ? planet.Name : (record != null ? record.PlanetId : Loc("conquest.planet_fallback", "Planeta", "Planet"));
            if (record == null)
                return LocFmt("conquest.obj_select",
                    "Selecione {0} no Mapa Estelar para iniciar a conquista.",
                    "Select {0} on the Star Map to begin conquest.", name);

            switch (record.Stage)
            {
                case PlanetConquestStage.OrbitalContested:
                    return LocFmt("conquest.obj_orbital",
                        "Romper bloqueio orbital de {0} no Voo Espacial 3D",
                        "Break orbital blockade of {0} in 3D Space Flight", name);
                case PlanetConquestStage.GroundConquestBattle:
                    return LocFmt("conquest.obj_ground",
                        "Vencer a Batalha de Conquista Planetária (Base ANU vs Base Arconde) em {0}",
                        "Win the Planetary Conquest Battle (ANU Base vs Archon Base) on {0}", name);
                case PlanetConquestStage.ReadyForMothershipLanding:
                    return record.GroundBattleWon
                        ? LocFmt("conquest.obj_land",
                            "Base Arconde derrotada em {0}! Convoque a Nave-Mãe [L] para fundar sua base",
                            "Archon Base defeated on {0}! Summon the Mothership [L] to found your base", name)
                        : LocFmt("conquest.obj_orbit_cleared",
                            "Órbita limpa em {0}! Vença a Batalha de Conquista Planetária [C] para liberar sua base",
                            "Orbit cleared at {0}! Win the Planetary Conquest Battle [C] to unlock your base", name);
                case PlanetConquestStage.Conquered:
                    return LocFmt("conquest.obj_conquered",
                        "Colônia ativa em {0} (Nv. {1}) — Modo Base e coletores Warcraft ativos",
                        "Active colony on {0} (Lv. {1}) — Base Mode and Warcraft harvesters active",
                        name, record.ColonyLevel);
                default:
                    return LocFmt("conquest.obj_explore",
                        "Explorar {0} a partir do Mapa Estelar da Nave-Mãe",
                        "Explore {0} from the Mothership Star Map", name);
            }
        }

        public void ShowConquestVictoryBanner(ColonyFoundingReward reward)
        {
            if (reward == null) return;
            EnsureBuilt();
            if (_victoryBanner == null) return;

            _victoryTag.text = reward.IsFirstBase
                ? Loc("conquest.first_base_founded", "1ª BASE PLANETÁRIA FUNDADA", "1ST PLANETARY BASE FOUNDED")
                : LocFmt("conquest.colony_founded_fmt", "COLÔNIA #{0} FUNDADA", "COLONY #{0} FOUNDED", reward.ConqueredOrder);
            string safePlanet = string.IsNullOrWhiteSpace(reward.PlanetName)
                ? Loc("conquest.planet_fallback", "PLANETA", "PLANET")
                : reward.PlanetName;
            _victoryTitle.text = LocFmt("conquest.victory_title_fmt",
                "{0} CONQUISTADO COM SUCESSO!",
                "{0} CONQUERED!",
                safePlanet.ToUpperInvariant());
            _victorySubtitle.text = reward.IsFirstBase
                ? Loc("conquest.victory_sub_first",
                    "Quartel General erguido! Aperte [B] ou clique em CONSTRUIR para montar sua colônia.",
                    "Headquarters raised! Press [B] or click BUILD to assemble your colony.")
                : Loc("conquest.colony_active",
                    "Colônia ativa — gerando recursos e SOB automaticamente a cada ciclo!",
                    "Active colony generating resources and SOB automatically.");

            GetLocalizedResourceLabels(out string sobLbl, out string metLbl, out string minLbl, out string orgLbl);
            string dustLbl = Loc("conquest.star_dust", "Pó de Estrela", "Star Dust");

            _victoryRewardsList.Clear();
            AddRewardChip(IconSob, $"+{reward.Sovereigns:N0} {sobLbl}", new Color(1.00f, 0.84f, 0.34f));
            AddRewardChip(IconMetal, $"+{reward.Metals} {metLbl}", new Color(0.76f, 0.88f, 1.00f));
            AddRewardChip(IconCrystal, $"+{reward.Minerals} {minLbl}", new Color(0.45f, 0.94f, 1.00f));
            if (reward.Organic > 0)
                AddRewardChip(IconOrganic, $"+{reward.Organic} {orgLbl}", new Color(0.45f, 0.96f, 0.66f));
            AddRewardChip(IconStar, $"+{reward.CrystalDust} {dustLbl}", new Color(0.84f, 0.56f, 1.00f));

            _victoryTimer = 0f;
            _victoryVisible = true;
            _victoryBanner.style.display = DisplayStyle.Flex;
            _victoryBanner.style.opacity = 1f;
            _lastSignature = null;
            if (IsBlockedByExternalModal())
                ApplyModalBlockedState(true);
            else
                RefreshNow(force: true);
        }

        private static bool IsBlockedByExternalModal()
        {
            return UIInputBlocker.IsModalOpen || MenuOpenState.IsAnyFullMenuOpen;
        }

        private void ApplyModalBlockedState(bool blocked)
        {
            _modalHidden = blocked;
            if (_root != null)
            {
                _root.style.display = blocked ? DisplayStyle.None : DisplayStyle.Flex;
                _root.SetEnabled(!blocked);
            }
            if (blocked && _trackerCard != null)
                _trackerCard.style.display = DisplayStyle.None;
            if (!blocked)
                _lastSignature = null;
        }

        private BaseFootprintGrid ResolveColonyFootprint(PlanetNode planet)
        {
            if (_session == null || planet == null) return null;
            if (_session.PlanetGrids != null && !string.IsNullOrWhiteSpace(planet.PlanetId))
            {
                if (_session.PlanetGrids.TryGetValue(planet.PlanetId, out var directGrid) && directGrid != null)
                    return BaseFootprintGrid.FromWorldGrid(directGrid, BaseBuildZone.Expanded);

                foreach (var kv in _session.PlanetGrids)
                {
                    if (kv.Value != null && string.Equals(kv.Key, planet.PlanetId, StringComparison.OrdinalIgnoreCase))
                        return BaseFootprintGrid.FromWorldGrid(kv.Value, BaseBuildZone.Expanded);
                }
            }
            return _session.GetActiveBaseFootprint();
        }

        private static (int sovereigns, int metals, int minerals, int organic) ComputeEffectiveCycleYield(
            PlanetNode planet,
            int colonyLevel,
            float galacticMult,
            float siegeFactor)
        {
            var (rawSov, rawMet, rawMin, rawOrg) = PlanetConquestManager.ComputeCycleYield(planet, colonyLevel);
            float safeGalacticMult = float.IsNaN(galacticMult) || float.IsInfinity(galacticMult) || galacticMult <= 0f ? 1f : galacticMult;
            float safeSiegeFactor = float.IsNaN(siegeFactor) || float.IsInfinity(siegeFactor) || siegeFactor <= 0f ? 1f : siegeFactor;
            float effectiveMult = safeGalacticMult * safeSiegeFactor;

            // Math.Round uses MidpointRounding.ToEven, matching PlanetConquestSystem.SettleRecordPendingCycles and Server roundHalfToEven.
            int sov = rawSov > 0 ? Math.Max(1, (int)Math.Round(rawSov * effectiveMult)) : 0;
            int met = rawMet > 0 ? Math.Max(1, (int)Math.Round(rawMet * effectiveMult)) : 0;
            int min = rawMin > 0 ? Math.Max(1, (int)Math.Round(rawMin * effectiveMult)) : 0;
            int org = rawOrg > 0 ? Math.Max(1, (int)Math.Round(rawOrg * effectiveMult)) : 0;
            return (sov, met, min, org);
        }

        private static string FormatMissingUpgradeResources(
            int missSov,
            int missMet,
            int missMin,
            int missOrg,
            string sobLbl,
            string metLbl,
            string minLbl,
            string orgLbl)
        {
            var parts = new System.Collections.Generic.List<string>(4);
            if (missSov > 0) parts.Add($"{missSov:N0} {sobLbl}");
            if (missMet > 0) parts.Add($"{missMet} {metLbl}");
            if (missMin > 0) parts.Add($"{missMin} {minLbl}");
            if (missOrg > 0) parts.Add($"{missOrg} {orgLbl}");
            return parts.Count == 0 ? string.Empty : string.Join(" · ", parts);
        }

        private static void GetLocalizedResourceLabels(out string sobLbl, out string metLbl, out string minLbl, out string orgLbl)
        {
            sobLbl = Loc("hud.resource_sovereigns", "Soberanos", "Sovereigns");
            metLbl = Loc("hud.resource_metals", "Metais", "Metals");
            minLbl = Loc("hud.resource_crystals", "Cristais", "Crystals");
            orgLbl = Loc("hud.resource_organic", "Orgânica", "Organic");
        }

        private void GetWalletCounts(out int gold, out int metals, out int minerals, out int organic)
        {
            gold = _session?.Inventory != null ? _session.Inventory.Gold : 0;
            metals = _session?.ResourceMine != null
                ? _session.ResourceMine.Metals
                : (_session?.Inventory != null ? _session.Inventory.GetCount("res_metals") : 0);
            minerals = _session?.ResourceMine != null
                ? _session.ResourceMine.Minerals
                : (_session?.Inventory != null ? _session.Inventory.GetCount("res_minerals") : 0);
            organic = _session?.ResourceMine != null
                ? _session.ResourceMine.OrganicMatter
                : (_session?.Inventory != null ? _session.Inventory.GetCount("res_organic") : 0);
        }

        public void RefreshNow(bool force = false)
        {
            if (!_isBuilt || _trackerCard == null || _session == null) return;
            if (!_isVisible) return;

            if (IsBlockedByExternalModal())
            {
                ApplyModalBlockedState(true);
                return;
            }
            if (_modalHidden)
                ApplyModalBlockedState(false);

            var planet = _session.ActivePlanet;
            var rec = _session.ActivePlanetConquestRecord;
            if (planet == null || rec == null)
            {
                _trackerCard.style.display = DisplayStyle.None;
                StopSiegePulse();
                return;
            }

            var ms = _mothershipProvider != null ? _mothershipProvider() : null;
            var msStage = ms != null ? ms.CurrentStage : MothershipConquestStage.LandedHeadquartersActive;
            bool isHovering = ms != null && ms.IsSelectingLandingZone;
            bool isLandingFx = msStage == MothershipConquestStage.DescendingTouchdown ||
                               msStage == MothershipConquestStage.SmokeLightningMetamorphosis;

            BaseFootprintGrid footprint = rec.IsConquered ? ResolveColonyFootprint(planet) : null;
            ColonyBuildProgress buildProgress = BaseBuildingCatalog.ComputeColonyBuildProgress(footprint, rec.IsConquered);
            int coreBuilt = buildProgress.CoreBuilt;
            int coreMax = buildProgress.CoreMax;
            int defBuilt = buildProgress.DefensesBuilt;
            int defMax = buildProgress.DefensesMax;

            var lang = ActiveLang;
            bool preferPt = lang == GameLanguage.BR || lang == GameLanguage.PT;
            BaseColonyBonus colonyBonuses = rec.IsConquered
                ? BaseBuildingCatalog.ComputeColonyBonuses(footprint)
                : default;
            string colonyBonusSummary = colonyBonuses.HasAny ? colonyBonuses.FormatSummary(preferPt) : string.Empty;

            GetWalletCounts(out int gold, out int metals, out int minerals, out int organic);

            var activeSiege = _session.PlanetConquest != null ? _session.PlanetConquest.GetActiveSiege(planet.PlanetId) : null;
            bool isUnderSiege = activeSiege != null && activeSiege.Active;
            var galacticBonuses = _session.PlanetConquest != null ? _session.PlanetConquest.GetGalacticConquestBonuses() : null;
            int colonyCount = galacticBonuses != null ? galacticBonuses.ConqueredColonyCount : 0;
            float prodPct = galacticBonuses != null ? galacticBonuses.PassiveProductionBonusPct : 0f;
            float galacticMult = galacticBonuses != null ? galacticBonuses.PassiveProductionMultiplier : 1f;
            float warpPct = galacticBonuses != null ? galacticBonuses.WarpFuelDiscountPct : 0f;
            int bonusSup = galacticBonuses != null ? galacticBonuses.InitialRtsSupplyBonus : 0;

            float siegeMitigation = 0f;
            if (isUnderSiege && _session.BarracksAndFleet != null && !string.IsNullOrWhiteSpace(planet.PlanetId))
            {
                siegeMitigation = _session.BarracksAndFleet.ComputeColonySiegeMitigation(planet.PlanetId, _session.PlayerSquad, footprint);
                siegeMitigation = float.IsNaN(siegeMitigation) || float.IsInfinity(siegeMitigation)
                    ? 0f
                    : Math.Max(0f, Math.Min(PlanetConquestManager.MaxDefenseSiegeMitigation, siegeMitigation));
            }
            float siegeFactor = isUnderSiege && _session.PlanetConquest != null
                ? _session.PlanetConquest.EvaluateColonySiegePenalty(planet.PlanetId, siegeMitigation)
                : 1f;
            int effectivePenaltyPct = isUnderSiege ? Math.Max(0, (int)Math.Round((1f - siegeFactor) * 100f)) : 0;
            int mitigationPct = isUnderSiege ? Math.Max(0, (int)Math.Round(siegeMitigation * 100f)) : 0;

            var (sovCycle, metCycle, minCycle, orgCycle) = rec.IsConquered
                ? ComputeEffectiveCycleYield(planet, rec.ColonyLevel, galacticMult, siegeFactor)
                : (0, 0, 0, 0);

            var (uSov, uMet, uMin, uOrg) = PlanetConquestManager.GetColonyUpgradeCost(rec.ColonyLevel);
            bool canAffordUpgrade = PlanetConquestManager.CanAfford(_session.Inventory, _session.ResourceMine, uSov, uMet, uMin, uOrg);
            bool canUpgrade = rec.IsConquered && rec.ColonyLevel < PlanetConquestManager.MaxColonyLevel && _onUpgradeColony != null && canAffordUpgrade;

            bool hasFirstBase = _session.PlanetConquest != null && _session.PlanetConquest.HasFirstBase;
            bool isTerraNova = TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(planet.PlanetId);
            bool colonyHandlesTerraNova = isTerraNova && rec.IsConquered;
            bool showLegacyTnPassive = isTerraNova && !colonyHandlesTerraNova && _session.PlanetConquest != null && _session.PlanetConquest.TerraNovaConquered;
            int tnPassMin = isTerraNova && _session.PlanetConquest != null ? _session.PlanetConquest.TerraNovaTotalPassiveMineralsCredited : 0;
            int tnPassOrg = isTerraNova && _session.PlanetConquest != null ? _session.PlanetConquest.TerraNovaTotalPassiveOrganicCredited : 0;
            string sig = $"{lang}|{planet.PlanetId}|{rec.Stage}|{rec.GroundBattleWon}|{rec.ColonyLevel}|{rec.AccumulatedSovereigns}|" +
                         $"{rec.TotalPendingResources}|{isHovering}|{isLandingFx}|{hasFirstBase}|" +
                         $"{isTerraNova}|{showLegacyTnPassive}|{tnPassMin}|{tnPassOrg}|" +
                         $"{coreBuilt}/{coreMax}|{defBuilt}/{defMax}|{colonyBonusSummary}|" +
                         $"{gold}|{metals}|{minerals}|{organic}|" +
                         $"{sovCycle}|{metCycle}|{minCycle}|{orgCycle}|" +
                         $"{isUnderSiege}|{effectivePenaltyPct}|{mitigationPct}|" +
                         $"{colonyCount}|{prodPct:0}|{warpPct:0}|{bonusSup}|{canAffordUpgrade}|{canUpgrade}|" +
                         $"{rec.IsUpgrading}|{rec.UpgradingTargetLevel}|{Mathf.CeilToInt(rec.UpgradeRemainingSeconds)}|{Mathf.RoundToInt(rec.UpgradeProgress01 * 100f)}";
            if (!force && sig == _lastSignature) return;
            _lastSignature = sig;
            _wasColonyUpgrading = rec.IsUpgrading;

            _trackerCard.style.display = DisplayStyle.Flex;

            if (_buildModeBtn != null)
            {
                string buildTxt = $"{Loc("cmd.build", "CONSTRUIR", "BUILD").ToUpperInvariant()} [B]";
                CosmicUi.SetButtonIconAndText(_buildModeBtn, IconBuild, buildTxt, 14f, 6f);
                _buildModeBtn.tooltip = Loc("conquest.build_tooltip",
                    "Abrir Modo Construção da Base (atalho [B])",
                    "Open Base Build Mode (hotkey [B])");
            }
            if (_shipReturnBtn != null)
            {
                CosmicUi.SetButtonIconAndText(_shipReturnBtn, IconMothership,
                    Loc("conquest.mothership_btn", "NAVE-MÃE", "MOTHERSHIP").ToUpperInvariant(), 14f, 6f);
            }
            if (_defendSiegeBtn != null)
            {
                CosmicUi.SetButtonIconAndText(_defendSiegeBtn, IconShield,
                    Loc("conquest.defend_colony", "DEFENDER COLÔNIA", "DEFEND COLONY").ToUpperInvariant(), 14f, 6f);
            }

            if (_empireBonusWrap != null)
                _empireBonusWrap.style.display = colonyCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (colonyCount > 0 && _empireBonusChip != null)
            {
                _empireBonusChip.text = LocFmt("conquest.empire_chip",
                    "IMPÉRIO ({0}): +{1:0}% prod · -{2:0}% warp · +{3} sup",
                    "EMPIRE ({0}): +{1:0}% prod · -{2:0}% warp · +{3} sup",
                    colonyCount, prodPct, warpPct, bonusSup);
            }

            if (_siegeBanner != null)
            {
                _siegeBanner.style.display = isUnderSiege ? DisplayStyle.Flex : DisplayStyle.None;
                if (isUnderSiege)
                {
                    _siegeBanner.EnableInClassList("tn-siege-banner--pulse", true);
                    _siegePulseActive = true;
                    if (_siegeLabel != null)
                    {
                        string penaltyText = mitigationPct > 0
                            ? ConquestLocalization.Format(
                                "conquest.siege_penalty_mitigated",
                                "Tributos em -{0}% (defesa mitigou {1}%) até defender a colônia",
                                "Tributes at -{0}% (defense mitigated {1}%) until defended",
                                effectivePenaltyPct, mitigationPct)
                            : Loc("conquest.siege_penalty", "Tributos em -50% até defender a colônia", "Tributes at -50% until defended");
                        _siegeLabel.text = $"{Loc("conquest.siege_alert", "CERCO ARCONDE: Colônia sob ataque!", "ARCHON SIEGE: Colony under attack!")} ({planet.Name.ToUpperInvariant()}) · {penaltyText}";
                    }
                }
                else
                {
                    StopSiegePulse();
                }
            }
            else
            {
                StopSiegePulse();
            }

            bool isConquered = rec.IsConquered;
            _trackerCard.EnableInClassList("tn-tracker-card--conquest", !isConquered);
            _accentBar.EnableInClassList("tn-tracker-accent-bar--gold", !isConquered);
            _trackerTagPill.EnableInClassList("tn-tracker-kicker-pill--gold", !isConquered);
            _trackerTag.EnableInClassList("tn-tracker-kicker--gold", !isConquered);

            if (!isConquered)
            {
                bool isFirstTarget = !hasFirstBase &&
                                     string.Equals(planet.PlanetId, PlanetConquestManager.RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase);

                _trackerTag.text = isFirstTarget
                    ? Loc("conquest.tag_first_target", "MISSÃO OFICIAL · 1ª BASE PLANETÁRIA", "OFFICIAL MISSION · 1ST PLANETARY BASE")
                    : Loc("conquest.tag_operation", "OPERAÇÃO DE CONQUISTA PLANETÁRIA", "PLANETARY CONQUEST OPERATION");
                _trackerTitle.text = $"{planet.Name.ToUpperInvariant()} · {LocStageLabel(rec.Stage)}";
                _levelPill.style.display = DisplayStyle.None;
                _stepperRow.style.display = DisplayStyle.Flex;
                _colonyMetaRow.style.display = DisplayStyle.None;
                if (_colonyBonusWrap != null)
                    _colonyBonusWrap.style.display = DisplayStyle.None;
                if (_colonyBonusLabel != null)
                    _colonyBonusLabel.style.display = DisplayStyle.None;
                HideMissingUpgradeChips();
                if (_colonyUpgradeTimeBadge != null) _colonyUpgradeTimeBadge.style.display = DisplayStyle.None;
                if (_colonyUpgradeRow != null) _colonyUpgradeRow.style.display = DisplayStyle.None;
                _buildModeBtn.style.display = DisplayStyle.None;
                _buildingsProgressLabel.tooltip = "";
                _trackerObjective.tooltip = "";

                UpdateStepVisual(0, Loc("conquest.step_orbit", "1. ÓRBITA 3D", "1. 3D ORBIT"), rec.OrbitCleared, rec.Stage == PlanetConquestStage.OrbitalContested);
                UpdateStepVisual(1, Loc("conquest.step_rts", "2. CONQUISTA (RTS)", "2. CONQUEST (RTS)"), rec.GroundBattleWon, rec.Stage == PlanetConquestStage.GroundConquestBattle || (rec.Stage == PlanetConquestStage.ReadyForMothershipLanding && !rec.GroundBattleWon));
                UpdateStepVisual(2, Loc("conquest.step_base", "3. MODO BASE", "3. BASE MODE"), rec.IsConquered, rec.GroundBattleWon || isHovering || isLandingFx);

                if (isLandingFx)
                {
                    _trackerObjective.text = Loc("conquest.obj_landing_fx",
                        "Nave-Mãe em metamorfose: erguendo Quartel General e liberando Coletores Warcraft...",
                        "Mothership transforming: raising Headquarters and deploying Warcraft Harvesters...");
                    ConfigureButton(_primaryActionBtn, false, null, "", null, null);
                    ConfigureButton(_secondaryActionBtn, false, null, "", null, null);
                }
                else if (isHovering)
                {
                    _trackerObjective.text = Loc("conquest.obj_hover",
                        "Mova o cursor sobre o platô e CLIQUE ESQUERDO (ou [L]) para pousar a Gota d'Água!",
                        "Move cursor over the plateau and LEFT-CLICK (or [L]) to land the Droplet!");
                    ConfigureButton(_primaryActionBtn, false, null, "", null, null);
                    ConfigureButton(_secondaryActionBtn, true, IconCancel,
                        Loc("conquest.cancel_landing", "CANCELAR POUSO", "CANCEL LANDING"), "tn-btn--danger", _onCancelMothershipHover);
                    _secondaryActionBtn.tooltip = Loc("conquest.cancel_landing_tip",
                        "Cancelar modo de pouso da Nave-Mãe [Esc]",
                        "Cancel Mothership landing mode [Esc]");
                }
                else if (rec.Stage == PlanetConquestStage.GroundConquestBattle || rec.Stage == PlanetConquestStage.ReadyForMothershipLanding)
                {
                    // Trava estrita: nunca oferecer [L] POUSAR NAVE-MÃE antes de vencer a batalha RTS em solo.
                    if (!rec.GroundBattleWon && !rec.IsConquered)
                    {
                        _trackerObjective.text = Loc("conquest.obj_need_rts",
                            "Base Arconde detectada! Conclua a Conquista Planetária (Modo StarCraft) para destruir a Cidadela e liberar o Modo Base.",
                            "Archon Base detected! Complete Planetary Conquest (StarCraft Mode) to destroy the Citadel and unlock Base Mode.");
                        ConfigureButton(_primaryActionBtn, true, IconArmy,
                            $"{Loc("conquest.status_title", "CONQUISTA PLANETÁRIA", "PLANETARY CONQUEST").ToUpperInvariant()} [C]", "tn-btn--gold", _onLaunchConquestBattle);
                        _primaryActionBtn.tooltip = Loc("conquest.launch_rts_tip",
                            "Abrir briefing e iniciar a Conquista Planetária RTS [C]",
                            "Open briefing and launch RTS Planetary Conquest [C]");
                        _primaryActionBtn.SetEnabled(_onLaunchConquestBattle != null);
                        ConfigureButton(_secondaryActionBtn, false, null, "", null, null);
                    }
                    else
                    {
                        _trackerObjective.text = Loc("conquest.obj_ready_land",
                            "Órbita e terreno limpos! Pouse a Nave-Mãe (Gota d'Água) [L] para fundar o Quartel General.",
                            "Orbit and ground cleared! Land the Mothership (Droplet) [L] to found Headquarters.");
                        ConfigureButton(_primaryActionBtn, _onSummonMothership != null, IconMothership,
                            $"{Loc("conquest.btn_land_mothership", "POUSAR NAVE-MÃE", "LAND MOTHERSHIP").ToUpperInvariant()} [L]", "tn-btn--gold", _onSummonMothership);
                        _primaryActionBtn.tooltip = Loc("conquest.land_mothership_tip",
                            "Posicionar e pousar a Nave-Mãe para fundar a colônia [L]",
                            "Position and land the Mothership to found the colony [L]");
                        _primaryActionBtn.SetEnabled(_onSummonMothership != null);
                        ConfigureButton(_secondaryActionBtn, _onLaunchConquestBattle != null, IconArmy,
                            Loc("conquest.rts_battle_btn", "BATALHA RTS [C]", "RTS BATTLE [C]"), "tn-btn--emerald", _onLaunchConquestBattle);
                        _secondaryActionBtn.tooltip = Loc("conquest.launch_rts_tip",
                            "Abrir briefing e iniciar a Conquista Planetária RTS [C]",
                            "Open briefing and launch RTS Planetary Conquest [C]");
                    }
                }
                else
                {
                    _trackerObjective.text = LocNextObjective(planet, rec);
                    ConfigureButton(_primaryActionBtn, false, null, "", null, null);
                    ConfigureButton(_secondaryActionBtn, false, null, "", null, null);
                }
            }
            else
            {
                _trackerTag.text = rec.IsFirstBase
                    ? Loc("conquest.tag_first_active", "1ª BASE OFICIAL · COLÔNIA ATIVA", "1ST OFFICIAL BASE · ACTIVE COLONY")
                    : LocFmt("conquest.tag_colony_active", "COLÔNIA #{0} · ATIVA", "COLONY #{0} · ACTIVE", rec.ConqueredOrder);
                _trackerTitle.text = $"{planet.Name.ToUpperInvariant()} · {Loc("conquest.colony_word", "COLÔNIA", "COLONY")}";
                _levelPill.text = $"{LocFmt("hud.level_fmt", "NV.{0}", "LV.{0}", rec.ColonyLevel)}/{PlanetConquestManager.MaxColonyLevel}".ToUpperInvariant();
                _levelPill.style.display = DisplayStyle.Flex;

                _stepperRow.style.display = DisplayStyle.None;
                _colonyMetaRow.style.display = DisplayStyle.Flex;

                _buildModeBtn.style.display = _onOpenBuildMode != null ? DisplayStyle.Flex : DisplayStyle.None;

                bool baseComplete = buildProgress.IsCoreComplete;
                float pct = coreMax > 0 ? Mathf.Clamp01(coreBuilt / (float)coreMax) * 100f : 100f;
                string coreLbl = Loc("conquest.core_short", "NÚCLEO", "CORE").ToUpperInvariant();
                string defLbl = Loc("conquest.defenses_short", "DEF", "DEF").ToUpperInvariant();
                _buildingsProgressLabel.text = baseComplete
                    ? $"{LocFmt("conquest.base_complete", "BASE COMPLETA ({0}/{1})", "BASE COMPLETE ({0}/{1})", coreBuilt, coreMax)} · {defLbl} {defBuilt}/{defMax}"
                    : $"{coreLbl} {coreBuilt}/{coreMax} · {defLbl} {defBuilt}/{defMax}";
                string bonusPrefix = LocalizationCatalog.T("Bônus da base", "Base bonuses", lang);
                _buildingsProgressLabel.tooltip = string.IsNullOrEmpty(colonyBonusSummary) ? "" : $"{bonusPrefix}: {colonyBonusSummary}";
                bool showBonus = !string.IsNullOrEmpty(colonyBonusSummary);
                if (_colonyBonusWrap != null)
                    _colonyBonusWrap.style.display = showBonus ? DisplayStyle.Flex : DisplayStyle.None;
                if (_colonyBonusLabel != null)
                {
                    _colonyBonusLabel.style.display = showBonus ? DisplayStyle.Flex : DisplayStyle.None;
                    if (showBonus)
                        _colonyBonusLabel.text = $"{bonusPrefix.ToUpperInvariant()}: {colonyBonusSummary}";
                }
                if (_buildingsCompleteIcon != null)
                    _buildingsCompleteIcon.style.display = baseComplete ? DisplayStyle.Flex : DisplayStyle.None;
                _buildingsProgressFill.style.width = Length.Percent(pct);

                GetLocalizedResourceLabels(out string sobLbl, out string metLbl, out string minLbl, out string orgLbl);

                _resSobValue.text = $"{gold:N0} {sobLbl}";
                _resMetValue.text = $"{metals:N0} {metLbl}";
                _resMinValue.text = $"{minerals:N0} {minLbl}";
                if (_resOrgValue != null)
                    _resOrgValue.text = $"{organic:N0} {orgLbl}";

                string modDetails = string.Empty;
                if (colonyCount > 0)
                    modDetails = $"+{prodPct:0}% {LocalizationCatalog.T("império", "empire", lang)}";
                if (isUnderSiege)
                {
                    string siegeDetail = mitigationPct > 0
                        ? ConquestLocalization.Format("conquest.siege_detail_mitigated", "-{0}% cerco ({1}% mitigado)", "-{0}% siege ({1}% mitigated)", effectivePenaltyPct, mitigationPct)
                        : $"-{effectivePenaltyPct}% {LocalizationCatalog.T("cerco", "siege", lang)}";
                    modDetails = string.IsNullOrEmpty(modDetails) ? siegeDetail : $"{modDetails} · {siegeDetail}";
                }

                if (rec.HasPendingTribute)
                {
                    string tribTxt = LocFmt("conquest.tributes_ready",
                        "Tributos prontos: +{0:N0} SOB · +{1} Metal · +{2} Cristal",
                        "Tributes ready: +{0:N0} SOB · +{1} Metals · +{2} Minerals",
                        rec.AccumulatedSovereigns, rec.AccumulatedMetals, rec.AccumulatedMinerals);
                    if (rec.AccumulatedOrganic > 0)
                        tribTxt += $" · +{rec.AccumulatedOrganic} {orgLbl}";
                    _trackerObjective.text = tribTxt;
                    string realRate = ConquestLocalization.Format(
                        "conquest.effective_cycle_fmt",
                        "Ciclo real: +{0} {1} · +{2} {3} · +{4} {5} · +{6} {7}",
                        "Effective cycle: +{0} {1} · +{2} {3} · +{4} {5} · +{6} {7}",
                        sovCycle, sobLbl, metCycle, metLbl, minCycle, minLbl, orgCycle, orgLbl);
                    _trackerObjective.tooltip = string.IsNullOrEmpty(modDetails)
                        ? $"{Loc("conquest.tributes", "Tributos", "Tributes")} — {realRate}"
                        : $"{Loc("conquest.tributes", "Tributos", "Tributes")} — {realRate} ({modDetails})";
                    ConfigureButton(_primaryActionBtn, true, IconSob,
                        $"{Loc("conquest.collect", "COLETAR", "COLLECT").ToUpperInvariant()} (+{rec.AccumulatedSovereigns:N0})",
                        "tn-btn--emerald", _onCollectTributes);
                    _primaryActionBtn.tooltip = _trackerObjective.tooltip;
                    _primaryActionBtn.SetEnabled(_onCollectTributes != null);
                }
                else
                {
                    string suffix = $" · +{orgCycle} {orgLbl}";
                    if (showLegacyTnPassive)
                    {
                        string totalSuffix = tnPassMin > 0
                            ? LocFmt("conquest.tn_passive_total", " (total +{0} Cristal)", " (total +{0} Minerals)", tnPassMin)
                            : "";
                        suffix += LocFmt("conquest.tn_passive_fmt",
                            "  ·  Terra Nova: +{0:0} Cristal/h{1}",
                            "  ·  Terra Nova: +{0:0} Minerals/h{1}",
                            _session.PlanetConquest.TerraNovaMineralsPerHour, totalSuffix);
                    }
                    else
                    {
                        string srcLabel;
                        if (isUnderSiege)
                        {
                            srcLabel = mitigationPct > 0
                                ? ConquestLocalization.Format(
                                    "conquest.income_src_siege_fmt",
                                    "Tributos 60s (-{0}% cerco)",
                                    "Tributes 60s (-{0}% siege)",
                                    effectivePenaltyPct)
                                : Loc("conquest.income_src_siege", "Tributos 60s (-50% cerco)", "Tributes 60s (-50% siege)");
                        }
                        else
                        {
                            srcLabel = Loc("conquest.income_src_tributes", "Tributos 60s", "Tributes 60s");
                        }
                        suffix += $" · {srcLabel}";
                    }
                    _trackerObjective.text = LocFmt("conquest.cycle_fmt",
                        "Ciclo: +{0} SOB · +{1} Metal · +{2} Cristal{3}",
                        "Cycle: +{0} SOB · +{1} Metals · +{2} Minerals{3}",
                        sovCycle, metCycle, minCycle, suffix);
                    string baseTooltip = tnPassMin > 0 || tnPassOrg > 0
                        ? LocFmt("conquest.cycle_tooltip_legacy",
                            "Fonte ativa: Tributos de Colônia (60s). Histórico legado: +{0} Cristal / +{1} Orgânico.",
                            "Active source: Colony Tributes (60s). Legacy credited: +{0} Minerals / +{1} Organic.",
                            tnPassMin, tnPassOrg)
                        : Loc("conquest.colony_active",
                            "Colônia ativa gerando recursos e SOB automaticamente.",
                            "Active colony generating resources and SOB automatically.");
                    _trackerObjective.tooltip = string.IsNullOrEmpty(modDetails)
                        ? baseTooltip
                        : $"{baseTooltip} ({modDetails})";
                    ConfigureButton(_primaryActionBtn, false, null, "", null, null);
                }

                if (rec.IsUpgrading)
                {
                    ConfigureButton(_secondaryActionBtn, false, null, "", null, null);
                    HideMissingUpgradeChips();
                    if (_colonyUpgradeTimeBadge != null)
                        _colonyUpgradeTimeBadge.style.display = DisplayStyle.None;
                    if (_colonyUpgradeRow != null)
                        _colonyUpgradeRow.style.display = DisplayStyle.Flex;
                    if (_colonyUpgradeProgressLabel != null)
                    {
                        _colonyUpgradeProgressLabel.text = LocFmt("base_build.colony_upgrading_fmt",
                            "EVOLUINDO NV.{0} ({1})",
                            "EVOLVING LV.{0} ({1})",
                            rec.UpgradingTargetLevel,
                            FormatDurationShort(rec.UpgradeRemainingSeconds));
                    }
                    if (_colonyUpgradeProgressFill != null)
                    {
                        float fillPct = Mathf.Clamp01(rec.UpgradeProgress01) * 100f;
                        _colonyUpgradeProgressFill.style.width = Length.Percent(fillPct);
                    }
                    if (_colonyUpgradeCancelBtn != null)
                    {
                        CosmicUi.SetButtonIconAndText(_colonyUpgradeCancelBtn, IconCancel,
                            Loc("base_build.colony_cancel_btn", "CANCELAR", "CANCEL"), 12f, 4f);
                        var (cSov, cMet, cMin, cOrg) = PlanetConquestManager.GetColonyUpgradeCost(Math.Max(1, rec.UpgradingTargetLevel - 1));
                        int rSov = (int)Math.Floor(cSov * PlanetConquestManager.ColonyUpgradeCancelRefundRatio);
                        int rMet = (int)Math.Floor(cMet * PlanetConquestManager.ColonyUpgradeCancelRefundRatio);
                        int rMin = (int)Math.Floor(cMin * PlanetConquestManager.ColonyUpgradeCancelRefundRatio);
                        int rOrg = (int)Math.Floor(cOrg * PlanetConquestManager.ColonyUpgradeCancelRefundRatio);
                        string refTip = LocFmt("conquest.upgrade_cancel_refund_tip",
                            "Cancelar evolução (reembolso 75%): +{0:N0} {1} · +{2} {3} · +{4} {5}",
                            "Cancel upgrade (75% refund): +{0:N0} {1} · +{2} {3} · +{4} {5}",
                            rSov, sobLbl, rMet, metLbl, rMin, minLbl);
                        if (rOrg > 0)
                            refTip += $" · +{rOrg} {orgLbl}";
                        _colonyUpgradeCancelBtn.tooltip = refTip;
                        _colonyUpgradeCancelBtn.SetEnabled(true);
                    }
                }
                else if (rec.ColonyLevel < PlanetConquestManager.MaxColonyLevel)
                {
                    if (_colonyUpgradeRow != null)
                        _colonyUpgradeRow.style.display = DisplayStyle.None;
                    string lvNext = LocFmt("hud.level_fmt", "NV.{0}", "LV.{0}", rec.ColonyLevel + 1).ToUpperInvariant();
                    string variant = canAffordUpgrade ? "tn-btn--gold" : "tn-btn--neutral";
                    ConfigureButton(_secondaryActionBtn, true, IconUpgrade,
                        $"{Loc("cmd.upgrade", "EVOLUIR", "UPGRADE").ToUpperInvariant()} {lvNext} ({uSov:N0})",
                        variant, canUpgrade ? _onUpgradeColony : null);
                    _secondaryActionBtn.SetEnabled(canUpgrade);

                    float durSec = PlanetConquestManager.GetColonyUpgradeDurationSeconds(rec.ColonyLevel + 1);
                    string durShort = FormatDurationShort(durSec);
                    if (_colonyUpgradeTimeBadge != null)
                        _colonyUpgradeTimeBadge.style.display = DisplayStyle.Flex;
                    if (_colonyUpgradeTimeLabel != null)
                    {
                        _colonyUpgradeTimeLabel.text = LocFmt("base_build.colony_upgrade_time_fmt",
                            "Tempo: {0}",
                            "Time: {0}",
                            durShort);
                    }

                    string baseUpgradeTip = LocFmt("conquest.upgrade_tooltip",
                        "Evoluir colônia para Nv.{0}: {1:N0} SOB · {2} Metal · {3} Cristal",
                        "Upgrade colony to Lv.{0}: {1:N0} SOB · {2} Metals · {3} Minerals",
                        rec.ColonyLevel + 1, uSov, uMet, uMin);
                    if (uOrg > 0)
                        baseUpgradeTip += $" · {uOrg} {orgLbl}";
                    baseUpgradeTip += $" · {LocFmt("base_build.colony_upgrade_time_fmt", "Tempo: {0}", "Time: {0}", durShort)}";

                    if (!canAffordUpgrade)
                    {
                        int missSov = uSov - gold;
                        int missMet = uMet - metals;
                        int missMin = uMin - minerals;
                        int missOrg = uOrg - organic;
                        string missing = FormatMissingUpgradeResources(
                            missSov, missMet, missMin, missOrg,
                            sobLbl, metLbl, minLbl, orgLbl);
                        string lackPrefix = LocalizationCatalog.T("Recursos insuficientes", "Insufficient resources", lang);
                        _secondaryActionBtn.tooltip = string.IsNullOrEmpty(missing)
                            ? $"{baseUpgradeTip} — {lackPrefix}"
                            : $"{baseUpgradeTip} — {lackPrefix} ({missing})";
                        PopulateMissingUpgradeChips(missSov, missMet, missMin, missOrg, sobLbl, metLbl, minLbl, orgLbl);
                    }
                    else
                    {
                        _secondaryActionBtn.tooltip = baseUpgradeTip;
                        HideMissingUpgradeChips();
                    }
                }
                else
                {
                    if (_colonyUpgradeTimeBadge != null)
                        _colonyUpgradeTimeBadge.style.display = DisplayStyle.None;
                    if (_colonyUpgradeRow != null)
                        _colonyUpgradeRow.style.display = DisplayStyle.None;
                    ConfigureButton(_secondaryActionBtn, false, null, "", null, null);
                    HideMissingUpgradeChips();
                }
            }
        }

        private void HideMissingUpgradeChips()
        {
            if (_missingResourcesRow == null) return;
            _missingResourcesRow.style.display = DisplayStyle.None;
            _missingResourcesRow.Clear();
        }

        private void PopulateMissingUpgradeChips(
            int missSov,
            int missMet,
            int missMin,
            int missOrg,
            string sobLbl,
            string metLbl,
            string minLbl,
            string orgLbl)
        {
            if (_missingResourcesRow == null) return;
            _missingResourcesRow.Clear();
            if (missSov <= 0 && missMet <= 0 && missMin <= 0 && missOrg <= 0)
            {
                _missingResourcesRow.style.display = DisplayStyle.None;
                return;
            }

            _missingResourcesRow.style.display = DisplayStyle.Flex;

            var leadIcon = CreateIcon(IconWarning, 11f, "tn-missing-chip-icon", null);
            if (leadIcon != null)
            {
                leadIcon.style.flexShrink = 0f;
                leadIcon.style.marginRight = 4f;
                _missingResourcesRow.Add(leadIcon);
            }

            var leadLbl = new Label($"{Loc("base_build.card.lack", "SEM RECURSOS", "LOW RESOURCES")}:");
            leadLbl.pickingMode = PickingMode.Ignore;
            leadLbl.AddToClassList("tn-missing-chip-text");
            leadLbl.style.marginRight = 6f;
            _missingResourcesRow.Add(leadLbl);

            if (missSov > 0) AddMissingChip(IconSob, $"-{missSov:N0} {sobLbl}", new Color(1.00f, 0.84f, 0.44f));
            if (missMet > 0) AddMissingChip(IconMetal, $"-{missMet} {metLbl}", new Color(0.78f, 0.89f, 1.00f));
            if (missMin > 0) AddMissingChip(IconCrystal, $"-{missMin} {minLbl}", new Color(0.50f, 0.94f, 1.00f));
            if (missOrg > 0) AddMissingChip(IconOrganic, $"-{missOrg} {orgLbl}", new Color(0.52f, 0.96f, 0.70f));
        }

        private void AddMissingChip(string iconPath, string text, Color labelColor)
        {
            var chip = new VisualElement();
            chip.pickingMode = PickingMode.Ignore;
            chip.AddToClassList("tn-missing-chip");

            var icon = CreateIcon(iconPath, 11f, "tn-missing-chip-icon", null);
            if (icon != null)
                chip.Add(icon);

            var lbl = new Label(text);
            lbl.pickingMode = PickingMode.Ignore;
            lbl.AddToClassList("tn-missing-chip-text");
            lbl.style.color = labelColor;
            chip.Add(lbl);

            _missingResourcesRow.Add(chip);
        }

        private static string FormatDurationShort(float seconds)
        {
            int total = Mathf.Max(0, Mathf.CeilToInt(seconds));
            if (total >= 60)
            {
                int m = total / 60;
                int s = total % 60;
                return s > 0 ? $"{m}m {s:00}s" : $"{m}m";
            }
            return $"{total}s";
        }

        private void HandleCancelColonyUpgradeClicked()
        {
            if (IsBlockedByExternalModal()) return;
            GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.72f);
            if (_onCancelColonyUpgrade != null)
            {
                _onCancelColonyUpgrade.Invoke();
                RefreshNow(force: true);
                return;
            }

            var planet = _session?.ActivePlanet;
            if (_session != null && planet != null && !string.IsNullOrEmpty(planet.PlanetId))
            {
                bool ok = _session.CancelPlanetColonyUpgrade(planet.PlanetId, out string msg);
                if (!string.IsNullOrEmpty(msg))
                    Debug.Log($"[PlanetConquestHud] {msg}");
                if (ok)
                    GameAudioManager.PlaySfxGlobal(GameSfxKind.UiCloseModal, 0.72f);
                RefreshNow(force: true);
            }
        }

        private void Update()
        {
            if (!_isBuilt) return;

            bool blockedByModal = IsBlockedByExternalModal();
            if (blockedByModal)
            {
                if (!_modalHidden || (_root != null && _root.style.display != DisplayStyle.None))
                    ApplyModalBlockedState(true);
                return;
            }
            if (_modalHidden)
            {
                ApplyModalBlockedState(false);
                if (_isVisible)
                    RefreshNow(force: true);
            }
            else if (_isVisible)
            {
                var activeRec = _session?.ActivePlanetConquestRecord;
                bool isUpgradingNow = activeRec != null && activeRec.IsUpgrading;
                if (isUpgradingNow)
                {
                    _upgradeRefreshTimer += Time.unscaledDeltaTime;
                    if (_upgradeRefreshTimer >= 0.25f)
                    {
                        _upgradeRefreshTimer = 0f;
                        RefreshNow(force: true);
                    }
                }
                else
                {
                    _upgradeRefreshTimer = 0f;
                    RefreshNow(force: _wasColonyUpgrading);
                }
            }

            if (_siegePulseActive && _isVisible && !_modalHidden && _siegeBanner != null && _siegeBanner.style.display != DisplayStyle.None)
            {
                _siegePulseTime += Time.unscaledDeltaTime;
                float wave = 0.5f + 0.5f * Mathf.Sin(_siegePulseTime * 4.2f);
                float borderAlpha = Mathf.Lerp(0.48f, 1.0f, wave);
                var borderCol = new Color(1.0f, Mathf.Lerp(0.28f, 0.44f, wave), Mathf.Lerp(0.32f, 0.42f, wave), borderAlpha);
                _siegeBanner.style.borderTopColor = borderCol;
                _siegeBanner.style.borderRightColor = borderCol;
                _siegeBanner.style.borderBottomColor = borderCol;
                _siegeBanner.style.borderLeftColor = borderCol;
                _siegeBanner.style.opacity = Mathf.Lerp(0.90f, 1.0f, wave);
            }

            if (_victoryVisible && _victoryBanner != null)
            {
                _victoryTimer += Time.unscaledDeltaTime;
                if (_victoryTimer >= BannerHoldSeconds + BannerFadeOutSeconds)
                {
                    _victoryVisible = false;
                    _victoryBanner.style.display = DisplayStyle.None;
                }
                else if (_victoryTimer > BannerHoldSeconds)
                {
                    float u = (_victoryTimer - BannerHoldSeconds) / BannerFadeOutSeconds;
                    _victoryBanner.style.opacity = Mathf.Clamp01(1f - u);
                }
            }
        }

        private void EnsureBuilt()
        {
            if (_isBuilt) return;
            _isBuilt = true;

            // UIDocument isolado em GameObject filho para nunca compartilhar `.pd-root` com UIThemeAndPanelManager.
            _docHost = new GameObject(DocumentObjectName);
            _docHost.transform.SetParent(transform, false);
            _document = _docHost.AddComponent<UIDocument>();

            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            var defaultTheme = Resources.Load<ThemeStyleSheet>(RuntimeThemeResourcePath);
            if (defaultTheme != null)
                _panelSettings.themeStyleSheet = defaultTheme;
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
            _panelSettings.sortingOrder = 252;
            _document.panelSettings = _panelSettings;

            _root = _document.rootVisualElement;
            _root.Clear();
            _root.pickingMode = PickingMode.Ignore;
            _root.AddToClassList("tn-hud-root");
            UIInputBlocker.RegisterPanelRoot(_root);

            var uss = Resources.Load<StyleSheet>(StylesheetResourcePath);
            if (uss != null) _root.styleSheets.Add(uss);

            // Ancoragem vertical no topo central: banner cerimonial sempre empurrado abaixo do card principal (zero overlap).
            var topAnchor = new VisualElement();
            topAnchor.pickingMode = PickingMode.Ignore;
            topAnchor.AddToClassList("tn-tracker-anchor");
            _root.Add(topAnchor);

            // --- 1. RASTREADOR TOP-CENTER DE CONQUISTA / COLÔNIA ---
            _trackerCard = new VisualElement { name = "planet_conquest_tracker_card" };
            _trackerCard.AddToClassList("tn-tracker-card");
            _trackerCard.style.display = DisplayStyle.None;
            topAnchor.Add(_trackerCard);

            var trackerInner = new VisualElement();
            trackerInner.pickingMode = PickingMode.Ignore;
            trackerInner.AddToClassList("tn-tracker-inner");
            _trackerCard.Add(trackerInner);

            _accentBar = new VisualElement();
            _accentBar.pickingMode = PickingMode.Ignore;
            _accentBar.AddToClassList("tn-tracker-accent-bar");
            trackerInner.Add(_accentBar);

            // Row 1: Kicker + Império na faixa superior, Título full-width + pill NV.X/5 logo abaixo (zero aperto)
            var topMetaRow = new VisualElement();
            topMetaRow.pickingMode = PickingMode.Ignore;
            topMetaRow.AddToClassList("tn-tracker-top-row");
            trackerInner.Add(topMetaRow);

            _trackerTagPill = new VisualElement();
            _trackerTagPill.pickingMode = PickingMode.Ignore;
            _trackerTagPill.AddToClassList("tn-tracker-kicker-pill");
            var starIcon = CreateIcon(IconStar, 12f, "tn-tracker-kicker-icon", "planet_conquest_kicker_icon");
            if (starIcon != null) _trackerTagPill.Add(starIcon);

            _trackerTag = new Label(Loc("conquest.tag_operation", "OPERAÇÃO DE CONQUISTA", "CONQUEST OPERATION"));
            _trackerTag.pickingMode = PickingMode.Ignore;
            _trackerTag.AddToClassList("tn-tracker-kicker");
            _trackerTagPill.Add(_trackerTag);
            topMetaRow.Add(_trackerTagPill);

            _empireBonusWrap = new VisualElement();
            _empireBonusWrap.pickingMode = PickingMode.Ignore;
            _empireBonusWrap.AddToClassList("tn-empire-chip");
            _empireBonusWrap.style.display = DisplayStyle.None;
            var empIcon = CreateIcon(IconOrbital, 12f, "tn-empire-chip-icon", "planet_conquest_empire_icon");
            if (empIcon != null) _empireBonusWrap.Add(empIcon);

            _empireBonusChip = new Label(LocFmt("conquest.empire_chip",
                "IMPÉRIO ({0}): +{1:0}% prod · -{2:0}% warp · +{3} sup",
                "EMPIRE ({0}): +{1:0}% prod · -{2:0}% warp · +{3} sup", 0, 0f, 0f, 0))
            { name = "planet_conquest_empire_bonus_chip" };
            _empireBonusChip.pickingMode = PickingMode.Ignore;
            _empireBonusChip.AddToClassList("tn-empire-chip-label");
            _empireBonusWrap.Add(_empireBonusChip);
            topMetaRow.Add(_empireBonusWrap);

            var titleRow = new VisualElement();
            titleRow.pickingMode = PickingMode.Ignore;
            titleRow.AddToClassList("tn-tracker-title-row");
            trackerInner.Add(titleRow);

            _trackerTitle = new Label($"{Loc("conquest.terra_nova", "TERRA NOVA", "TERRA NOVA").ToUpperInvariant()} · {Loc("conquest.colony_word", "COLÔNIA", "COLONY")}");
            _trackerTitle.pickingMode = PickingMode.Ignore;
            _trackerTitle.AddToClassList("tn-tracker-title");
            titleRow.Add(_trackerTitle);

            _levelPill = new Label($"{LocFmt("hud.level_fmt", "NV.{0}", "LV.{0}", 1)}/5".ToUpperInvariant()) { name = "planet_conquest_level_pill" };
            _levelPill.pickingMode = PickingMode.Ignore;
            _levelPill.AddToClassList("tn-level-pill");
            _levelPill.style.display = DisplayStyle.None;
            titleRow.Add(_levelPill);

            // Row 2: Faixa exclusiva full-width para botões de ação (sempre em linha única, margem zero à esquerda)
            var btnRow = new VisualElement();
            btnRow.pickingMode = PickingMode.Ignore;
            btnRow.AddToClassList("tn-tracker-actions");
            trackerInner.Add(btnRow);

            var primaryActionsGroup = new VisualElement();
            primaryActionsGroup.pickingMode = PickingMode.Ignore;
            primaryActionsGroup.AddToClassList("tn-tracker-actions-left");
            btnRow.Add(primaryActionsGroup);

            _buildModeBtn = CreateActionButton(IconBuild, $"{Loc("cmd.build", "CONSTRUIR", "BUILD").ToUpperInvariant()} [B]", "tn-btn--aqua");
            _buildModeBtn.name = "planet_conquest_build_btn";
            _buildModeBtn.tooltip = Loc("conquest.build_tooltip",
                "Abrir Modo Construção da Base (atalho [B])",
                "Open Base Build Mode (hotkey [B])");
            _buildModeBtn.clicked += () =>
            {
                if (IsBlockedByExternalModal()) return;
                GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.72f);
                _onOpenBuildMode?.Invoke();
            };

            _primaryActionBtn = CreateActionButton(null, Loc("conquest.action_placeholder", "AÇÃO", "ACTION"), "tn-btn--emerald");
            _primaryActionBtn.name = "planet_conquest_primary_btn";

            _secondaryActionBtn = CreateActionButton(IconUpgrade, Loc("cmd.upgrade", "EVOLUIR", "UPGRADE").ToUpperInvariant(), "tn-btn--gold");
            _secondaryActionBtn.name = "planet_conquest_secondary_btn";

            _shipReturnBtn = CreateActionButton(IconMothership, Loc("conquest.mothership_btn", "NAVE-MÃE", "MOTHERSHIP").ToUpperInvariant(), "tn-btn--neutral");
            _shipReturnBtn.name = "planet_conquest_ship_btn";
            _shipReturnBtn.tooltip = Loc("conquest.mothership_tip",
                "Retornar para a Nave-Mãe e salvar checkpoint",
                "Return to the Mothership and save checkpoint");
            _shipReturnBtn.AddToClassList("tn-btn--last");
            _shipReturnBtn.clicked += () =>
            {
                if (IsBlockedByExternalModal()) return;
                GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.72f);
                _onReturnToMotherShip?.Invoke();
            };

            _colonyUpgradeTimeBadge = new VisualElement { name = "planet_conquest_upgrade_time_badge" };
            _colonyUpgradeTimeBadge.pickingMode = PickingMode.Ignore;
            _colonyUpgradeTimeBadge.AddToClassList("tn-build-time-badge");
            _colonyUpgradeTimeBadge.style.display = DisplayStyle.None;
            var timerIcon = CreateIcon(IconBuildTimer, 12f, "tn-build-time-badge-icon", "planet_conquest_upgrade_timer_icon");
            if (timerIcon != null) _colonyUpgradeTimeBadge.Add(timerIcon);
            _colonyUpgradeTimeLabel = new Label { name = "planet_conquest_upgrade_time_label" };
            _colonyUpgradeTimeLabel.pickingMode = PickingMode.Ignore;
            _colonyUpgradeTimeLabel.AddToClassList("tn-build-time-badge-label");
            _colonyUpgradeTimeBadge.Add(_colonyUpgradeTimeLabel);

            primaryActionsGroup.Add(_buildModeBtn);
            primaryActionsGroup.Add(_primaryActionBtn);
            primaryActionsGroup.Add(_secondaryActionBtn);
            primaryActionsGroup.Add(_colonyUpgradeTimeBadge);
            btnRow.Add(_shipReturnBtn);

            _colonyUpgradeRow = new VisualElement { name = "planet_conquest_colony_upgrade_row" };
            _colonyUpgradeRow.AddToClassList("tn-colony-upgrade-row");
            _colonyUpgradeRow.style.display = DisplayStyle.None;

            var upgProgWrap = new VisualElement();
            upgProgWrap.pickingMode = PickingMode.Ignore;
            upgProgWrap.AddToClassList("tn-build-progress-wrap");

            var upgProgHead = new VisualElement();
            upgProgHead.pickingMode = PickingMode.Ignore;
            upgProgHead.AddToClassList("tn-build-progress-head");
            var upgIcon = CreateIcon(IconBuildUpgrading, 13f, "tn-build-progress-icon", "planet_conquest_upgrading_icon");
            if (upgIcon != null) upgProgHead.Add(upgIcon);
            _colonyUpgradeProgressLabel = new Label { name = "planet_conquest_upgrade_progress_label" };
            _colonyUpgradeProgressLabel.pickingMode = PickingMode.Ignore;
            _colonyUpgradeProgressLabel.AddToClassList("tn-build-progress-label");
            upgProgHead.Add(_colonyUpgradeProgressLabel);

            var upgProgFrame = new VisualElement();
            upgProgFrame.pickingMode = PickingMode.Ignore;
            upgProgFrame.AddToClassList("tn-build-progress-frame");
            _colonyUpgradeProgressFill = new VisualElement { name = "planet_conquest_upgrade_progress_fill" };
            _colonyUpgradeProgressFill.pickingMode = PickingMode.Ignore;
            _colonyUpgradeProgressFill.AddToClassList("tn-build-progress-fill");
            upgProgFrame.Add(_colonyUpgradeProgressFill);

            upgProgWrap.Add(upgProgHead);
            upgProgWrap.Add(upgProgFrame);

            _colonyUpgradeCancelBtn = new Button(HandleCancelColonyUpgradeClicked) { name = "planet_conquest_cancel_upgrade_btn" };
            _colonyUpgradeCancelBtn.AddToClassList("tn-btn");
            _colonyUpgradeCancelBtn.AddToClassList("tn-btn--cancel-upgrade");
            CosmicUi.SetButtonIconAndText(_colonyUpgradeCancelBtn, IconCancel,
                Loc("base_build.colony_cancel_btn", "CANCELAR", "CANCEL"), 12f, 4f);

            _colonyUpgradeRow.Add(upgProgWrap);
            _colonyUpgradeRow.Add(_colonyUpgradeCancelBtn);
            trackerInner.Add(_colonyUpgradeRow);

            _missingResourcesRow = new VisualElement { name = "planet_conquest_upgrade_missing_row" };
            _missingResourcesRow.pickingMode = PickingMode.Ignore;
            _missingResourcesRow.AddToClassList("tn-missing-chip-row");
            _missingResourcesRow.style.display = DisplayStyle.None;
            trackerInner.Add(_missingResourcesRow);

            // Stepper 3 Etapas (Conquista em andamento)
            _stepperRow = new VisualElement();
            _stepperRow.pickingMode = PickingMode.Ignore;
            _stepperRow.AddToClassList("tn-stepper-row");
            trackerInner.Add(_stepperRow);

            for (int i = 0; i < _stepLabels.Length; i++)
            {
                var stepItem = new VisualElement();
                stepItem.pickingMode = PickingMode.Ignore;
                stepItem.AddToClassList("tn-step-item");
                if (i == _stepLabels.Length - 1)
                    stepItem.AddToClassList("tn-step-item--last");

                var dot = new VisualElement();
                dot.pickingMode = PickingMode.Ignore;
                dot.AddToClassList("tn-step-dot");
                stepItem.Add(dot);

                var check = CreateIcon(IconCheck, 13f, "tn-step-check", $"planet_conquest_step_check_{i}");
                if (check != null)
                {
                    check.style.display = DisplayStyle.None;
                    stepItem.Add(check);
                }

                var lbl = new Label();
                lbl.pickingMode = PickingMode.Ignore;
                lbl.AddToClassList("tn-step-label");
                stepItem.Add(lbl);

                _stepDots[i] = dot;
                _stepChecks[i] = check;
                _stepLabels[i] = lbl;
                _stepperRow.Add(stepItem);
            }

            // Row 3: Progresso das Estruturas + Chips de Recursos ao Vivo com PNGs reais
            _colonyMetaRow = new VisualElement { name = "planet_conquest_colony_meta" };
            _colonyMetaRow.pickingMode = PickingMode.Ignore;
            _colonyMetaRow.AddToClassList("tn-colony-meta-row");
            _colonyMetaRow.style.display = DisplayStyle.None;

            var progWrap = new VisualElement();
            progWrap.pickingMode = PickingMode.Ignore;
            progWrap.AddToClassList("tn-progress-wrap");

            _buildingsProgressLabel = new Label($"{Loc("conquest.core_short", "NÚCLEO", "CORE").ToUpperInvariant()} 0/6 · {Loc("conquest.defenses_short", "DEF", "DEF").ToUpperInvariant()} 0/54");
            _buildingsProgressLabel.pickingMode = PickingMode.Ignore;
            _buildingsProgressLabel.AddToClassList("tn-progress-label");
            progWrap.Add(_buildingsProgressLabel);

            _buildingsCompleteIcon = CreateIcon(IconCheck, 13f, "tn-progress-check-icon", "planet_conquest_base_complete_icon");
            if (_buildingsCompleteIcon != null)
            {
                _buildingsCompleteIcon.style.display = DisplayStyle.None;
                progWrap.Add(_buildingsCompleteIcon);
            }

            var progTrack = new VisualElement();
            progTrack.pickingMode = PickingMode.Ignore;
            progTrack.AddToClassList("tn-progress-track");
            _buildingsProgressFill = new VisualElement();
            _buildingsProgressFill.pickingMode = PickingMode.Ignore;
            _buildingsProgressFill.AddToClassList("tn-progress-fill");
            _buildingsProgressFill.style.width = Length.Percent(0f);
            progTrack.Add(_buildingsProgressFill);
            progWrap.Add(progTrack);
            _colonyMetaRow.Add(progWrap);

            var resStrip = new VisualElement();
            resStrip.pickingMode = PickingMode.Ignore;
            resStrip.AddToClassList("tn-resource-strip");
            GetLocalizedResourceLabels(out string initSobLbl, out string initMetLbl, out string initMinLbl, out string initOrgLbl);
            resStrip.Add(CreateResIconChip(IconSob, $"0 {initSobLbl}", "tn-res-chip-item--sob", out _resSobValue));
            resStrip.Add(CreateResIconChip(IconMetal, $"0 {initMetLbl}", "tn-res-chip-item--met", out _resMetValue));
            resStrip.Add(CreateResIconChip(IconCrystal, $"0 {initMinLbl}", "tn-res-chip-item--min", out _resMinValue));
            resStrip.Add(CreateResIconChip(IconOrganic, $"0 {initOrgLbl}", "tn-res-chip-item--org", out _resOrgValue, isLast: true));
            _colonyMetaRow.Add(resStrip);
            trackerInner.Add(_colonyMetaRow);

            _trackerObjective = new Label();
            _trackerObjective.pickingMode = PickingMode.Ignore;
            _trackerObjective.AddToClassList("tn-tracker-objective");
            trackerInner.Add(_trackerObjective);

            _colonyBonusWrap = new VisualElement { name = "planet_conquest_colony_bonuses_pill" };
            _colonyBonusWrap.pickingMode = PickingMode.Ignore;
            _colonyBonusWrap.AddToClassList("tn-colony-pill");
            _colonyBonusWrap.style.display = DisplayStyle.None;
            var colonyBonusIcon = CreateIcon(IconStar, 12f, "tn-colony-pill-icon", "planet_conquest_colony_bonuses_icon");
            if (colonyBonusIcon != null) _colonyBonusWrap.Add(colonyBonusIcon);

            _colonyBonusLabel = new Label { name = "planet_conquest_colony_bonuses_label" };
            _colonyBonusLabel.pickingMode = PickingMode.Ignore;
            _colonyBonusLabel.AddToClassList("tn-colony-pill-label");
            _colonyBonusLabel.style.display = DisplayStyle.None;
            _colonyBonusWrap.Add(_colonyBonusLabel);
            trackerInner.Add(_colonyBonusWrap);

            // Banner de Cerco Arconde ativo com ícone PNG e CTA 'DEFENDER COLÔNIA'
            _siegeBanner = new VisualElement { name = "planet_conquest_siege_banner" };
            _siegeBanner.AddToClassList("tn-siege-banner");
            _siegeBanner.style.display = DisplayStyle.None;

            var siegeIcon = CreateIcon(IconWarning, 16f, "tn-siege-icon", "planet_conquest_siege_icon");
            if (siegeIcon != null) _siegeBanner.Add(siegeIcon);

            _siegeLabel = new Label(Loc("conquest.siege_alert", "CERCO ARCONDE: Colônia sob ataque!", "ARCHON SIEGE: Colony under attack!")) { name = "planet_conquest_siege_label" };
            _siegeLabel.pickingMode = PickingMode.Ignore;
            _siegeLabel.AddToClassList("tn-siege-label");
            _siegeBanner.Add(_siegeLabel);

            _defendSiegeBtn = CreateActionButton(IconShield, Loc("conquest.defend_colony", "DEFENDER COLÔNIA", "DEFEND COLONY").ToUpperInvariant(), "tn-btn--danger");
            _defendSiegeBtn.name = "planet_conquest_defend_siege_btn";
            _defendSiegeBtn.tooltip = Loc("conquest.defend_colony_tip",
                "Iniciar batalha RTS para defender a colônia do cerco",
                "Launch RTS battle to defend the colony from siege");
            _defendSiegeBtn.AddToClassList("tn-btn--last");
            _defendSiegeBtn.clicked += () =>
            {
                if (IsBlockedByExternalModal()) return;
                GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.80f);
                if (_onDefendSiege != null) _onDefendSiege.Invoke();
                else _onLaunchConquestBattle?.Invoke();
            };
            _siegeBanner.Add(_defendSiegeBtn);
            trackerInner.Add(_siegeBanner);

            // --- 2. BANNER CERIMONIAL DE FUNDAÇÃO DA BASE (LOGO ABAIXO DO TRACKER) ---
            var bannerWrap = new VisualElement();
            bannerWrap.pickingMode = PickingMode.Ignore;
            bannerWrap.AddToClassList("tn-victory-anchor");
            topAnchor.Add(bannerWrap);

            _victoryBanner = new VisualElement { name = "planet_conquest_victory_banner" };
            _victoryBanner.pickingMode = PickingMode.Ignore;
            _victoryBanner.AddToClassList("tn-victory-banner");
            _victoryBanner.style.display = DisplayStyle.None;
            bannerWrap.Add(_victoryBanner);

            var victoryTagRow = new VisualElement();
            victoryTagRow.pickingMode = PickingMode.Ignore;
            victoryTagRow.AddToClassList("tn-victory-tag-row");
            var vStarLeft = CreateIcon(IconStar, 14f, "tn-victory-tag-icon", "planet_conquest_victory_star_l");
            if (vStarLeft != null) victoryTagRow.Add(vStarLeft);

            _victoryTag = new Label();
            _victoryTag.pickingMode = PickingMode.Ignore;
            _victoryTag.AddToClassList("tn-victory-tag");
            victoryTagRow.Add(_victoryTag);

            var vStarRight = CreateIcon(IconStar, 14f, "tn-victory-tag-icon-right", "planet_conquest_victory_star_r");
            if (vStarRight != null) victoryTagRow.Add(vStarRight);
            _victoryBanner.Add(victoryTagRow);

            _victoryTitle = new Label();
            _victoryTitle.pickingMode = PickingMode.Ignore;
            _victoryTitle.AddToClassList("tn-victory-title");
            _victoryBanner.Add(_victoryTitle);

            var divider = new VisualElement();
            divider.pickingMode = PickingMode.Ignore;
            divider.AddToClassList("tn-victory-divider");
            _victoryBanner.Add(divider);

            _victorySubtitle = new Label();
            _victorySubtitle.pickingMode = PickingMode.Ignore;
            _victorySubtitle.AddToClassList("tn-victory-subtitle");
            _victoryBanner.Add(_victorySubtitle);

            _victoryRewardsList = new VisualElement();
            _victoryRewardsList.pickingMode = PickingMode.Ignore;
            _victoryRewardsList.AddToClassList("tn-victory-rewards");
            _victoryBanner.Add(_victoryRewardsList);
        }

        private static VisualElement CreateIcon(string resourcePath, float sizePx, string className, string name)
        {
            var icon = CosmicUi.CreateInlineImageIcon(resourcePath, sizePx, name);
            if (icon != null && !string.IsNullOrEmpty(className))
                icon.AddToClassList(className);
            return icon;
        }

        private static VisualElement CreateResIconChip(string iconPath, string initialText, string variantClass, out Label valueLabel, bool isLast = false)
        {
            var chip = new VisualElement();
            chip.pickingMode = PickingMode.Ignore;
            chip.AddToClassList("tn-res-chip-item");
            chip.AddToClassList(variantClass);
            if (isLast) chip.AddToClassList("tn-res-chip-item--last");

            var icon = CreateIcon(iconPath, 13f, "tn-res-chip-icon", null);
            if (icon != null) chip.Add(icon);

            valueLabel = new Label(initialText);
            valueLabel.pickingMode = PickingMode.Ignore;
            valueLabel.AddToClassList("tn-res-chip-text");
            chip.Add(valueLabel);
            return chip;
        }

        private void AddRewardChip(string iconPath, string text, Color color)
        {
            var chip = new VisualElement();
            chip.pickingMode = PickingMode.Ignore;
            chip.AddToClassList("tn-reward-chip");

            var icon = CreateIcon(iconPath, 14f, "tn-reward-chip-icon", null);
            if (icon != null) chip.Add(icon);

            var lbl = new Label(text);
            lbl.pickingMode = PickingMode.Ignore;
            lbl.AddToClassList("tn-reward-chip-label");
            lbl.style.color = color;
            chip.Add(lbl);
            _victoryRewardsList.Add(chip);
        }

        private void UpdateStepVisual(int idx, string text, bool completed, bool active)
        {
            if (idx < 0 || idx >= _stepDots.Length) return;
            _stepLabels[idx].text = text;

            if (_stepChecks[idx] != null)
            {
                _stepChecks[idx].style.display = completed ? DisplayStyle.Flex : DisplayStyle.None;
                _stepDots[idx].style.display = completed ? DisplayStyle.None : DisplayStyle.Flex;
            }
            else
            {
                _stepDots[idx].style.display = DisplayStyle.Flex;
            }

            _stepDots[idx].EnableInClassList("tn-step-dot--done", completed);
            _stepDots[idx].EnableInClassList("tn-step-dot--active", !completed && active);
            _stepDots[idx].EnableInClassList("tn-step-dot--idle", !completed && !active);

            _stepLabels[idx].EnableInClassList("tn-step-label--done", completed);
            _stepLabels[idx].EnableInClassList("tn-step-label--active", !completed && active);
            _stepLabels[idx].EnableInClassList("tn-step-label--idle", !completed && !active);
        }

        private static Button CreateActionButton(string iconPath, string text, string variantClass)
        {
            var btn = new Button { text = "" };
            btn.AddToClassList("tn-btn");
            if (!string.IsNullOrEmpty(variantClass)) btn.AddToClassList(variantClass);
            CosmicUi.SetButtonIconAndText(btn, iconPath, text, 14f, 6f);
            return btn;
        }

        private static void ApplyButtonVariant(Button btn, string variantClass)
        {
            btn.RemoveFromClassList("tn-btn--aqua");
            btn.RemoveFromClassList("tn-btn--gold");
            btn.RemoveFromClassList("tn-btn--emerald");
            btn.RemoveFromClassList("tn-btn--danger");
            btn.RemoveFromClassList("tn-btn--neutral");
            if (!string.IsNullOrEmpty(variantClass)) btn.AddToClassList(variantClass);
        }

        private void ConfigureButton(Button btn, bool visible, string iconPath, string label, string variantClass, Action onClick)
        {
            if (btn == null) return;
            btn.tooltip = string.Empty;
            btn.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible)
            {
                if (btn == _primaryActionBtn) _primaryCallback = null;
                else if (btn == _secondaryActionBtn) _secondaryCallback = null;
                return;
            }
            btn.SetEnabled(true);
            ApplyButtonVariant(btn, variantClass);
            CosmicUi.SetButtonIconAndText(btn, iconPath, label, 14f, 6f);

            if (btn == _primaryActionBtn)
            {
                _primaryCallback = onClick;
                if (!_primaryHooked)
                {
                    _primaryHooked = true;
                    btn.clicked += () =>
                    {
                        if (IsBlockedByExternalModal()) return;
                        GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.75f);
                        _primaryCallback?.Invoke();
                    };
                }
            }
            else if (btn == _secondaryActionBtn)
            {
                _secondaryCallback = onClick;
                if (!_secondaryHooked)
                {
                    _secondaryHooked = true;
                    btn.clicked += () =>
                    {
                        if (IsBlockedByExternalModal()) return;
                        GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.75f);
                        _secondaryCallback?.Invoke();
                    };
                }
            }
        }
    }
}
