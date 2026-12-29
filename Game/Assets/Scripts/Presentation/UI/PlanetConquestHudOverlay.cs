using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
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

        private Action _primaryCallback;
        private Action _secondaryCallback;
        private bool _primaryHooked;
        private bool _secondaryHooked;

        private bool _isBuilt;
        private bool _isVisible;
        private string _lastSignature;

        public bool IsVictoryBannerShowing => _victoryVisible;
        public bool IsTrackerVisible => _isVisible && _trackerCard != null && _trackerCard.style.display != DisplayStyle.None;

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
            Action onDefendSiege = null)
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

            EnsureBuilt();
            RefreshNow(force: true);
        }

        public void SetVisible(bool visible)
        {
            if (_isBuilt && _isVisible == visible)
                return;
            _isVisible = visible;
            EnsureBuilt();
            if (_trackerCard != null)
                _trackerCard.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (visible)
                RefreshNow(force: true);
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

        public void ShowConquestVictoryBanner(ColonyFoundingReward reward)
        {
            if (reward == null) return;
            EnsureBuilt();
            if (_victoryBanner == null) return;

            _victoryTag.text = reward.IsFirstBase
                ? "1ª BASE PLANETÁRIA FUNDADA"
                : $"COLÔNIA #{reward.ConqueredOrder} FUNDADA";
            string safePlanet = string.IsNullOrWhiteSpace(reward.PlanetName) ? "PLANETA" : reward.PlanetName;
            _victoryTitle.text = $"{safePlanet.ToUpperInvariant()} CONQUISTADO COM SUCESSO!";
            _victorySubtitle.text = reward.IsFirstBase
                ? "Quartel General erguido! Aperte [B] ou clique em CONSTRUIR para montar sua colônia."
                : "Colônia ativa — gerando recursos e SOB automaticamente a cada ciclo!";

            _victoryRewardsList.Clear();
            AddRewardChip(IconSob, $"+{reward.Sovereigns:N0} SOB", new Color(1.00f, 0.84f, 0.34f));
            AddRewardChip(IconMetal, $"+{reward.Metals} Metal", new Color(0.76f, 0.88f, 1.00f));
            AddRewardChip(IconCrystal, $"+{reward.Minerals} Cristal", new Color(0.45f, 0.94f, 1.00f));
            AddRewardChip(IconOrganic, $"+{reward.Organic} Mat. Orgânica", new Color(0.38f, 0.96f, 0.58f));
            AddRewardChip(IconStar, $"+{reward.CrystalDust} Pó de Estrela", new Color(0.84f, 0.56f, 1.00f));

            _victoryTimer = 0f;
            _victoryVisible = true;
            _victoryBanner.style.display = DisplayStyle.Flex;
            _victoryBanner.style.opacity = 1f;
            _lastSignature = null;
            RefreshNow(force: true);
        }

        public void RefreshNow(bool force = false)
        {
            if (!_isBuilt || _trackerCard == null || _session == null) return;
            if (!_isVisible) return;

            var planet = _session.ActivePlanet;
            var rec = _session.ActivePlanetConquestRecord;
            if (planet == null || rec == null)
            {
                _trackerCard.style.display = DisplayStyle.None;
                return;
            }

            var ms = _mothershipProvider != null ? _mothershipProvider() : null;
            var msStage = ms != null ? ms.CurrentStage : MothershipConquestStage.LandedHeadquartersActive;
            bool isHovering = ms != null && ms.IsSelectingLandingZone;
            bool isLandingFx = msStage == MothershipConquestStage.DescendingTouchdown ||
                               msStage == MothershipConquestStage.SmokeLightningMetamorphosis;

            int builtCount = 0;
            int totalPalette = BaseBuildingCatalog.Palette().Count;
            if (rec.IsConquered)
            {
                var fp = _session.GetActiveBaseFootprint();
                foreach (var def in BaseBuildingCatalog.Palette())
                    if (fp.CountOf(def.Id) > 0) builtCount++;
            }

            int gold = _session.Inventory != null ? _session.Inventory.Gold : 0;
            int metals = _session.ResourceMine != null ? _session.ResourceMine.Metals : 0;
            int minerals = _session.ResourceMine != null ? _session.ResourceMine.Minerals : 0;
            int organic = _session.ResourceMine != null ? _session.ResourceMine.OrganicMatter : 0;

            var activeSiege = _session.PlanetConquest != null ? _session.PlanetConquest.GetActiveSiege(planet.PlanetId) : null;
            bool isUnderSiege = activeSiege != null && activeSiege.Active;
            var galacticBonuses = _session.PlanetConquest != null ? _session.PlanetConquest.GetGalacticConquestBonuses() : null;
            int colonyCount = galacticBonuses != null ? galacticBonuses.ConqueredColonyCount : 0;
            float prodPct = galacticBonuses != null ? galacticBonuses.PassiveProductionBonusPct : 0f;
            float warpPct = galacticBonuses != null ? galacticBonuses.WarpFuelDiscountPct : 0f;
            int bonusSup = galacticBonuses != null ? galacticBonuses.InitialRtsSupplyBonus : 0;

            bool hasFirstBase = _session.PlanetConquest != null && _session.PlanetConquest.HasFirstBase;
            bool terraNovaConquered = _session.PlanetConquest != null && _session.PlanetConquest.TerraNovaConquered;
            int tnPassMin = _session.PlanetConquest != null ? _session.PlanetConquest.TerraNovaTotalPassiveMineralsCredited : 0;
            int tnPassOrg = _session.PlanetConquest != null ? _session.PlanetConquest.TerraNovaTotalPassiveOrganicCredited : 0;
            string sig = $"{planet.PlanetId}|{rec.Stage}|{rec.GroundBattleWon}|{rec.ColonyLevel}|{rec.AccumulatedSovereigns}|" +
                         $"{rec.TotalPendingResources}|{isHovering}|{isLandingFx}|{hasFirstBase}|" +
                         $"{terraNovaConquered}|{tnPassMin}|{tnPassOrg}|" +
                         $"{builtCount}/{totalPalette}|{gold}|{metals}|{minerals}|{organic}|" +
                         $"{isUnderSiege}|{colonyCount}|{prodPct:0}|{warpPct:0}|{bonusSup}";
            if (!force && sig == _lastSignature) return;
            _lastSignature = sig;

            _trackerCard.style.display = DisplayStyle.Flex;

            if (_empireBonusChip != null)
            {
                _empireBonusChip.text = $"IMPÉRIO ({colonyCount}): +{prodPct:0}% prod · -{warpPct:0}% warp · +{bonusSup} sup";
                if (_empireBonusWrap != null) _empireBonusWrap.style.display = DisplayStyle.Flex;
            }

            if (_siegeBanner != null)
            {
                _siegeBanner.style.display = isUnderSiege ? DisplayStyle.Flex : DisplayStyle.None;
                if (isUnderSiege && _siegeLabel != null)
                {
                    _siegeLabel.text = $"CERCO ARCONDE: {planet.Name.ToUpperInvariant()} sob ataque! Tributos em -50% até defender a colônia.";
                }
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

                _trackerTag.text = isFirstTarget ? "MISSÃO OFICIAL · 1ª BASE PLANETÁRIA" : "OPERAÇÃO DE CONQUISTA PLANETÁRIA";
                _trackerTitle.text = $"{planet.Name.ToUpperInvariant()} · {PlanetConquestManager.GetStageLabel(rec.Stage)}";
                _levelPill.style.display = DisplayStyle.None;
                _stepperRow.style.display = DisplayStyle.Flex;
                _colonyMetaRow.style.display = DisplayStyle.None;
                _buildModeBtn.style.display = DisplayStyle.None;

                UpdateStepVisual(0, "1. ÓRBITA 3D", rec.OrbitCleared, rec.Stage == PlanetConquestStage.OrbitalContested);
                UpdateStepVisual(1, "2. CONQUISTA (RTS)", rec.GroundBattleWon, rec.Stage == PlanetConquestStage.GroundConquestBattle || (rec.Stage == PlanetConquestStage.ReadyForMothershipLanding && !rec.GroundBattleWon));
                UpdateStepVisual(2, "3. MODO BASE", rec.IsConquered, rec.GroundBattleWon || isHovering || isLandingFx);

                if (isLandingFx)
                {
                    _trackerObjective.text = "Nave-Mãe em metamorfose: erguendo Quartel General e liberando Coletores Warcraft...";
                    ConfigureButton(_primaryActionBtn, false, null, "", null, null);
                    ConfigureButton(_secondaryActionBtn, false, null, "", null, null);
                }
                else if (isHovering)
                {
                    _trackerObjective.text = "Mova o cursor sobre o platô e CLIQUE ESQUERDO (ou [L]) para pousar a Gota d'Água!";
                    ConfigureButton(_primaryActionBtn, false, null, "", null, null);
                    ConfigureButton(_secondaryActionBtn, true, IconCancel, "CANCELAR POUSO", "tn-btn--danger", _onCancelMothershipHover);
                }
                else if (rec.Stage == PlanetConquestStage.GroundConquestBattle || rec.Stage == PlanetConquestStage.ReadyForMothershipLanding)
                {
                    // Trava estrita: nunca oferecer [L] POUSAR NAVE-MÃE antes de vencer a batalha RTS em solo.
                    if (!rec.GroundBattleWon && !rec.IsConquered)
                    {
                        _trackerObjective.text = "Base Arconde detectada! Conclua a Conquista Planetária (Modo StarCraft) para destruir a Cidadela e liberar o Modo Base.";
                        ConfigureButton(_primaryActionBtn, true, IconArmy, "CONQUISTA PLANETÁRIA [C]", "tn-btn--gold", _onLaunchConquestBattle);
                        _primaryActionBtn.SetEnabled(_onLaunchConquestBattle != null);
                        ConfigureButton(_secondaryActionBtn, false, null, "", null, null);
                    }
                    else
                    {
                        _trackerObjective.text = "Órbita e terreno limpos! Pouse a Nave-Mãe (Gota d'Água) [L] para fundar o Quartel General.";
                        ConfigureButton(_primaryActionBtn, _onSummonMothership != null, IconMothership, "POUSAR NAVE-MÃE [L]", "tn-btn--gold", _onSummonMothership);
                        _primaryActionBtn.SetEnabled(_onSummonMothership != null);
                        ConfigureButton(_secondaryActionBtn, _onLaunchConquestBattle != null, IconArmy, "BATALHA RTS [C]", "tn-btn--emerald", _onLaunchConquestBattle);
                    }
                }
                else
                {
                    _trackerObjective.text = PlanetConquestManager.GetNextObjectiveText(planet, rec);
                    ConfigureButton(_primaryActionBtn, false, null, "", null, null);
                    ConfigureButton(_secondaryActionBtn, false, null, "", null, null);
                }
            }
            else
            {
                var (sovCycle, metCycle, minCycle, orgCycle) = PlanetConquestManager.ComputeCycleYield(planet, rec.ColonyLevel);
                _trackerTag.text = rec.IsFirstBase ? "1ª BASE OFICIAL · COLÔNIA ATIVA" : $"COLÔNIA #{rec.ConqueredOrder} · ATIVA";
                _trackerTitle.text = $"{planet.Name.ToUpperInvariant()} · COLÔNIA";
                _levelPill.text = $"NV.{rec.ColonyLevel}/{PlanetConquestManager.MaxColonyLevel}";
                _levelPill.style.display = DisplayStyle.Flex;

                _stepperRow.style.display = DisplayStyle.None;
                _colonyMetaRow.style.display = DisplayStyle.Flex;

                _buildModeBtn.style.display = _onOpenBuildMode != null ? DisplayStyle.Flex : DisplayStyle.None;

                bool baseComplete = builtCount >= totalPalette;
                float pct = totalPalette > 0 ? Mathf.Clamp01(builtCount / (float)totalPalette) * 100f : 100f;
                _buildingsProgressLabel.text = baseComplete
                    ? $"BASE COMPLETA ({builtCount}/{totalPalette})"
                    : $"ESTRUTURAS {builtCount}/{totalPalette}";
                if (_buildingsCompleteIcon != null)
                    _buildingsCompleteIcon.style.display = baseComplete ? DisplayStyle.Flex : DisplayStyle.None;
                _buildingsProgressFill.style.width = Length.Percent(pct);

                _resSobValue.text = $"{gold:N0} SOB";
                _resMetValue.text = $"{metals} Metal";
                _resMinValue.text = $"{minerals} Cristal";
                _resOrgValue.text = $"{organic} Mat. Orgânica";

                if (rec.HasPendingTribute)
                {
                    _trackerObjective.text = $"Tributos prontos: +{rec.AccumulatedSovereigns:N0} SOB · +{rec.AccumulatedMetals} Metal · +{rec.AccumulatedMinerals} Cristal · +{rec.AccumulatedOrganic} Mat. Orgânica";
                    ConfigureButton(_primaryActionBtn, true, IconSob, $"COLETAR (+{rec.AccumulatedSovereigns:N0})", "tn-btn--emerald", _onCollectTributes);
                    _primaryActionBtn.SetEnabled(_onCollectTributes != null);
                }
                else
                {
                    string tnPassiveStr = "";
                    if (terraNovaConquered)
                    {
                        string totalSuffix = (tnPassMin > 0 || tnPassOrg > 0)
                            ? $" (total +{tnPassMin} Cristal · +{tnPassOrg} Mat. Orgânica)"
                            : "";
                        tnPassiveStr = $"  ·  Terra Nova: +{_session.PlanetConquest.TerraNovaMineralsPerHour:0} Cristal/h · +{_session.PlanetConquest.TerraNovaOrganicPerHour:0} Mat. Orgânica/h{totalSuffix}";
                    }
                    _trackerObjective.text = $"Ciclo: +{sovCycle} SOB · +{metCycle} Metal · +{minCycle} Cristal · +{orgCycle} Mat. Orgânica{tnPassiveStr}";
                    ConfigureButton(_primaryActionBtn, false, null, "", null, null);
                }

                if (rec.ColonyLevel < PlanetConquestManager.MaxColonyLevel)
                {
                    var (uSov, uMet, uMin, _) = PlanetConquestManager.GetColonyUpgradeCost(rec.ColonyLevel);
                    ConfigureButton(_secondaryActionBtn, true, IconUpgrade, $"EVOLUIR NV.{rec.ColonyLevel + 1} ({uSov:N0})", "tn-btn--gold", _onUpgradeColony);
                    _secondaryActionBtn.SetEnabled(_onUpgradeColony != null);
                    _secondaryActionBtn.tooltip = $"Evoluir colônia para Nv.{rec.ColonyLevel + 1}: {uSov:N0} SOB · {uMet} Metal · {uMin} Cristal";
                }
                else
                {
                    ConfigureButton(_secondaryActionBtn, false, null, "", null, null);
                }
            }
        }

        private void Update()
        {
            if (!_isBuilt) return;

            if (_isVisible)
                RefreshNow(force: false);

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

            _trackerTag = new Label("OPERAÇÃO DE CONQUISTA");
            _trackerTag.pickingMode = PickingMode.Ignore;
            _trackerTag.AddToClassList("tn-tracker-kicker");
            _trackerTagPill.Add(_trackerTag);
            topMetaRow.Add(_trackerTagPill);

            _empireBonusWrap = new VisualElement();
            _empireBonusWrap.pickingMode = PickingMode.Ignore;
            _empireBonusWrap.AddToClassList("tn-empire-chip");
            var empIcon = CreateIcon(IconOrbital, 12f, "tn-empire-chip-icon", "planet_conquest_empire_icon");
            if (empIcon != null) _empireBonusWrap.Add(empIcon);

            _empireBonusChip = new Label("IMPÉRIO (0): +0% prod · -0% warp · +0 sup") { name = "planet_conquest_empire_bonus_chip" };
            _empireBonusChip.pickingMode = PickingMode.Ignore;
            _empireBonusChip.AddToClassList("tn-empire-chip-label");
            _empireBonusWrap.Add(_empireBonusChip);
            topMetaRow.Add(_empireBonusWrap);

            var titleRow = new VisualElement();
            titleRow.pickingMode = PickingMode.Ignore;
            titleRow.AddToClassList("tn-tracker-title-row");
            trackerInner.Add(titleRow);

            _trackerTitle = new Label("TERRA NOVA · COLÔNIA");
            _trackerTitle.pickingMode = PickingMode.Ignore;
            _trackerTitle.AddToClassList("tn-tracker-title");
            titleRow.Add(_trackerTitle);

            _levelPill = new Label("NV.1/5") { name = "planet_conquest_level_pill" };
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

            _buildModeBtn = CreateActionButton(IconBuild, "CONSTRUIR [B]", "tn-btn--aqua");
            _buildModeBtn.name = "planet_conquest_build_btn";
            _buildModeBtn.tooltip = "Abrir Modo Construção da Base (atalho [B])";
            _buildModeBtn.clicked += () =>
            {
                GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.72f);
                _onOpenBuildMode?.Invoke();
            };

            _primaryActionBtn = CreateActionButton(null, "AÇÃO", "tn-btn--emerald");
            _primaryActionBtn.name = "planet_conquest_primary_btn";

            _secondaryActionBtn = CreateActionButton(IconUpgrade, "EVOLUIR", "tn-btn--gold");
            _secondaryActionBtn.name = "planet_conquest_secondary_btn";

            _shipReturnBtn = CreateActionButton(IconMothership, "NAVE-MÃE", "tn-btn--neutral");
            _shipReturnBtn.name = "planet_conquest_ship_btn";
            _shipReturnBtn.AddToClassList("tn-btn--last");
            _shipReturnBtn.clicked += () =>
            {
                GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.72f);
                _onReturnToMotherShip?.Invoke();
            };

            primaryActionsGroup.Add(_buildModeBtn);
            primaryActionsGroup.Add(_primaryActionBtn);
            primaryActionsGroup.Add(_secondaryActionBtn);
            btnRow.Add(_shipReturnBtn);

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

            _buildingsProgressLabel = new Label("ESTRUTURAS 0/6");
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
            resStrip.Add(CreateResIconChip(IconSob, "0 SOB", "tn-res-chip-item--sob", out _resSobValue));
            resStrip.Add(CreateResIconChip(IconMetal, "0 Metal", "tn-res-chip-item--met", out _resMetValue));
            resStrip.Add(CreateResIconChip(IconCrystal, "0 Cristal", "tn-res-chip-item--min", out _resMinValue));
            resStrip.Add(CreateResIconChip(IconOrganic, "0 Mat. Orgânica", "tn-res-chip-item--org", out _resOrgValue, isLast: true));
            _colonyMetaRow.Add(resStrip);
            trackerInner.Add(_colonyMetaRow);

            _trackerObjective = new Label();
            _trackerObjective.pickingMode = PickingMode.Ignore;
            _trackerObjective.AddToClassList("tn-tracker-objective");
            trackerInner.Add(_trackerObjective);

            // Banner de Cerco Arconde ativo com ícone PNG e CTA 'DEFENDER COLÔNIA'
            _siegeBanner = new VisualElement { name = "planet_conquest_siege_banner" };
            _siegeBanner.AddToClassList("tn-siege-banner");
            _siegeBanner.style.display = DisplayStyle.None;

            var siegeIcon = CreateIcon(IconWarning, 16f, "tn-siege-icon", "planet_conquest_siege_icon");
            if (siegeIcon != null) _siegeBanner.Add(siegeIcon);

            _siegeLabel = new Label("CERCO ARCONDE: Colônia sob ataque! Tributos em -50%.") { name = "planet_conquest_siege_label" };
            _siegeLabel.pickingMode = PickingMode.Ignore;
            _siegeLabel.AddToClassList("tn-siege-label");
            _siegeBanner.Add(_siegeLabel);

            _defendSiegeBtn = CreateActionButton(IconShield, "DEFENDER COLÔNIA", "tn-btn--danger");
            _defendSiegeBtn.name = "planet_conquest_defend_siege_btn";
            _defendSiegeBtn.AddToClassList("tn-btn--last");
            _defendSiegeBtn.clicked += () =>
            {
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
            btn.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return;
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
                        GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.75f);
                        _secondaryCallback?.Invoke();
                    };
                }
            }
        }
    }
}
