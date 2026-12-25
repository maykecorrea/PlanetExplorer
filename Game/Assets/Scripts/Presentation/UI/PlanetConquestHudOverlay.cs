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
    /// - Em planeta NÃO conquistado: rastreador compacto em 3 etapas (Órbita 3D -> Pouso Nave-Mãe -> Construir Base)
    ///   com botões de ação direta (Convocar Nave-Mãe [L], Cancelar Pouso, Retornar à Nave-Mãe).
    /// - Em planeta CONQUISTADO: painel AAA de Colônia com botão dedicado sempre visível para Modo Construção [B],
    ///   botão de Coleta de Tributos, Upgrade da Colônia, barra de progresso das estruturas (X/6) e chips de recursos ao vivo.
    /// - Ao fundar uma base (pouso completo da Gota d'Água): banner cerimonial de 6s listando as recompensas de fundação!
    /// </summary>
    public sealed class PlanetConquestHudOverlay : MonoBehaviour
    {
        public const string StylesheetResourcePath = "UI/TerraNovaBaseAaa";
        private const float BannerHoldSeconds = 5.2f;
        private const float BannerFadeOutSeconds = 0.75f;

        private UIDocument _document;
        private VisualElement _root;
        private VisualElement _trackerCard;
        private Label _trackerTag;
        private Label _trackerTitle;
        private Label _trackerObjective;
        private VisualElement _stepperRow;
        private readonly VisualElement[] _stepDots = new VisualElement[3];
        private readonly Label[] _stepLabels = new Label[3];

        // Barra de progresso da colônia + recursos ao vivo
        private VisualElement _colonyMetaRow;
        private Label _buildingsProgressLabel;
        private VisualElement _buildingsProgressFill;
        private Label _resSobChip;
        private Label _resMetChip;
        private Label _resMinChip;
        private Label _resOrgChip;

        private Button _buildModeBtn;
        private Button _primaryActionBtn;
        private Button _secondaryActionBtn;
        private Button _shipReturnBtn;

        // Chip resumo dos Bônus de Império Galáctico + Banner de Cerco Arconde ativo
        private Label _empireBonusChip;
        private VisualElement _siegeBanner;
        private Label _siegeLabel;
        private Button _defendSiegeBtn;

        // Banner cerimonial de fundação da base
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
                UIInputBlocker.UnregisterPanelRoot(_root);
        }

        public void ShowConquestVictoryBanner(ColonyFoundingReward reward)
        {
            if (reward == null) return;
            EnsureBuilt();
            if (_victoryBanner == null) return;

            _victoryTag.text = reward.IsFirstBase
                ? "✦ 1ª BASE PLANETÁRIA FUNDADA ✦"
                : $"✦ COLÔNIA #{reward.ConqueredOrder} FUNDADA ✦";
            _victoryTitle.text = $"{reward.PlanetName.ToUpperInvariant()} CONQUISTADO COM SUCESSO!";
            _victorySubtitle.text = reward.IsFirstBase
                ? "Quartel General erguido! Aperte [B] ou clique em CONSTRUIR para montar sua colônia."
                : "Colônia ativa — gerando recursos e SOB automaticamente a cada ciclo!";

            _victoryRewardsList.Clear();
            AddRewardChip($"+{reward.Sovereigns:N0} SOB", new Color(1.00f, 0.84f, 0.34f));
            AddRewardChip($"+{reward.Metals} Metais", new Color(0.76f, 0.88f, 1.00f));
            AddRewardChip($"+{reward.Minerals} Minerais", new Color(0.45f, 0.94f, 1.00f));
            AddRewardChip($"+{reward.Organic} Orgânicos", new Color(0.38f, 0.96f, 0.58f));
            AddRewardChip($"+{reward.CrystalDust} Pó de Estrela", new Color(0.84f, 0.56f, 1.00f));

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
                _empireBonusChip.text = $"IMPÉRIO ({colonyCount}): +{prodPct:0}% prod / -{warpPct:0}% warp / +{bonusSup} sup";
                _empireBonusChip.style.display = DisplayStyle.Flex;
            }

            if (_siegeBanner != null)
            {
                _siegeBanner.style.display = isUnderSiege ? DisplayStyle.Flex : DisplayStyle.None;
                if (isUnderSiege && _siegeLabel != null)
                {
                    _siegeLabel.text = $"[CERCO ARCONDE] {planet.Name.ToUpperInvariant()} sob ataque! Tributos em -50% até defender a colônia.";
                }
            }

            bool isConquered = rec.IsConquered;
            _trackerCard.EnableInClassList("tn-tracker-card--conquest", !isConquered);
            _trackerTag.EnableInClassList("tn-tracker-kicker--gold", !isConquered);

            if (!isConquered)
            {
                bool isFirstTarget = !hasFirstBase &&
                                     string.Equals(planet.PlanetId, PlanetConquestManager.RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase);

                _trackerTag.text = isFirstTarget ? "✦ MISSÃO OFICIAL · 1ª BASE PLANETÁRIA" : "✦ OPERAÇÃO DE CONQUISTA PLANETÁRIA";
                _trackerTitle.text = $"{planet.Name.ToUpperInvariant()}  ·  {PlanetConquestManager.GetStageLabel(rec.Stage)}";
                _stepperRow.style.display = DisplayStyle.Flex;
                _colonyMetaRow.style.display = DisplayStyle.None;
                _buildModeBtn.style.display = DisplayStyle.None;

                UpdateStepVisual(0, "1. ÓRBITA 3D", rec.OrbitCleared, rec.Stage == PlanetConquestStage.OrbitalContested);
                UpdateStepVisual(1, "2. CONQUISTA (RTS)", rec.GroundBattleWon, rec.Stage == PlanetConquestStage.GroundConquestBattle || (rec.Stage == PlanetConquestStage.ReadyForMothershipLanding && !rec.GroundBattleWon));
                UpdateStepVisual(2, "3. MODO BASE", rec.IsConquered, rec.GroundBattleWon || isHovering || isLandingFx);

                if (isLandingFx)
                {
                    _trackerObjective.text = "Nave-Mãe em metamorfose: erguendo Quartel General e liberando Coletores Warcraft...";
                    ConfigureButton(_primaryActionBtn, false, "", null, null);
                    ConfigureButton(_secondaryActionBtn, false, "", null, null);
                }
                else if (isHovering)
                {
                    _trackerObjective.text = "Mova o cursor sobre o platô e CLIQUE ESQUERDO (ou [L]) para pousar a Gota d'Água!";
                    ConfigureButton(_primaryActionBtn, false, "", null, null);
                    ConfigureButton(_secondaryActionBtn, true, "✕ CANCELAR POUSO", "tn-btn--danger", _onCancelMothershipHover);
                }
                else if (rec.Stage == PlanetConquestStage.GroundConquestBattle || rec.Stage == PlanetConquestStage.ReadyForMothershipLanding)
                {
                    if (_onLaunchConquestBattle != null && !rec.GroundBattleWon)
                    {
                        _trackerObjective.text = "Base Arconde detectada! Inicie a Conquista Planetária (Modo StarCraft) para destruir a Cidadela Arconde e liberar o Modo Base!";
                        ConfigureButton(_primaryActionBtn, true, "CONQUISTA PLANETÁRIA [C]", "tn-btn--gold", _onLaunchConquestBattle);
                        ConfigureButton(_secondaryActionBtn, _onSummonMothership != null, "✦ POUSAR NAVE-MÃE [L]", "tn-btn--emerald", _onSummonMothership);
                    }
                    else
                    {
                        _trackerObjective.text = "Órbita & terreno limpos! Convoque a Nave-Mãe (Gota d'Água) [L] e funde o Quartel General.";
                        ConfigureButton(_primaryActionBtn, true, "✦ CONVOCAR NAVE-MÃE [L]", "tn-btn--gold", _onSummonMothership);
                        ConfigureButton(_secondaryActionBtn, _onLaunchConquestBattle != null, "BATALHA RTS [C]", "tn-btn--emerald", _onLaunchConquestBattle);
                    }
                }
                else
                {
                    _trackerObjective.text = PlanetConquestManager.GetNextObjectiveText(planet, rec);
                    ConfigureButton(_primaryActionBtn, false, "", null, null);
                    ConfigureButton(_secondaryActionBtn, false, "", null, null);
                }
            }
            else
            {
                var (sovCycle, metCycle, minCycle, orgCycle) = PlanetConquestManager.ComputeCycleYield(planet, rec.ColonyLevel);
                _trackerTag.text = rec.IsFirstBase ? "✦ 1ª BASE OFICIAL · COLÔNIA ATIVA" : $"✦ COLÔNIA #{rec.ConqueredOrder} · ATIVA";
                _trackerTitle.text = $"{planet.Name.ToUpperInvariant()}  ·  COLÔNIA NV.{rec.ColonyLevel}/{PlanetConquestManager.MaxColonyLevel}";
                _stepperRow.style.display = DisplayStyle.None;
                _colonyMetaRow.style.display = DisplayStyle.Flex;

                // Botão dedicado do Modo Construção: SEMPRE visível mesmo quando há tributos pendentes!
                _buildModeBtn.style.display = _onOpenBuildMode != null ? DisplayStyle.Flex : DisplayStyle.None;

                float pct = totalPalette > 0 ? Mathf.Clamp01(builtCount / (float)totalPalette) * 100f : 100f;
                _buildingsProgressLabel.text = builtCount >= totalPalette
                    ? $"BASE COMPLETA ({builtCount}/{totalPalette}) ✓"
                    : $"ESTRUTURAS {builtCount}/{totalPalette}";
                _buildingsProgressFill.style.width = Length.Percent(pct);

                _resSobChip.text = $"{gold:N0} SOB";
                _resMetChip.text = $"{metals}M";
                _resMinChip.text = $"{minerals}Min";
                _resOrgChip.text = $"{organic}Org";

                if (rec.HasPendingTribute)
                {
                    _trackerObjective.text = $"Tributos prontos para coleta: +{rec.AccumulatedSovereigns:N0} SOB · +{rec.AccumulatedMetals}M / +{rec.AccumulatedMinerals}Min / +{rec.AccumulatedOrganic}Org";
                    ConfigureButton(_primaryActionBtn, true, $"COLETAR (+{rec.AccumulatedSovereigns:N0})", "tn-btn--emerald", _onCollectTributes);
                }
                else
                {
                    string tnPassiveStr = terraNovaConquered
                        ? $"  ·  Terra Nova: +{_session.PlanetConquest.TerraNovaMineralsPerHour:0} Min/h · +{_session.PlanetConquest.TerraNovaOrganicPerHour:0} Org/h (total +{tnPassMin}Min / +{tnPassOrg}Org)"
                        : "";
                    _trackerObjective.text = $"Produção por ciclo: +{sovCycle} SOB · +{metCycle}M / +{minCycle}Min / +{orgCycle}Org{tnPassiveStr}  ·  [B] Modo Construção";
                    ConfigureButton(_primaryActionBtn, false, "", null, null);
                }

                if (rec.ColonyLevel < PlanetConquestManager.MaxColonyLevel)
                {
                    var (uSov, uMet, uMin, uOrg) = PlanetConquestManager.GetColonyUpgradeCost(rec.ColonyLevel);
                    ConfigureButton(_secondaryActionBtn, true, $"[UP] EVOLUIR NV.{rec.ColonyLevel + 1} ({uSov:N0})", "tn-btn--gold", _onUpgradeColony);
                    _secondaryActionBtn.tooltip = $"Evoluir colônia para Nv.{rec.ColonyLevel + 1}: {uSov:N0} SOB · {uMet}M · {uMin}Min · {uOrg}Org";
                }
                else
                {
                    ConfigureButton(_secondaryActionBtn, false, "", null, null);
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

            _document = GetComponent<UIDocument>() ?? gameObject.AddComponent<UIDocument>();
            if (_document.panelSettings == null)
            {
                var ps = ScriptableObject.CreateInstance<PanelSettings>();
                ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                ps.referenceResolution = new Vector2Int(1920, 1080);
                ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                ps.match = 0.5f;
                ps.sortingOrder = 252;
                _document.panelSettings = ps;
            }
            else
            {
                _document.panelSettings.sortingOrder = 252;
            }

            _root = _document.rootVisualElement;
            _root.Clear();
            _root.pickingMode = PickingMode.Ignore;
            _root.AddToClassList("tn-hud-root");
            UIInputBlocker.RegisterPanelRoot(_root);

            var uss = Resources.Load<StyleSheet>(StylesheetResourcePath);
            if (uss != null) _root.styleSheets.Add(uss);

            // --- 1. RASTREADOR TOP-CENTER DE CONQUISTA / COLÔNIA ---
            var topAnchor = new VisualElement();
            topAnchor.pickingMode = PickingMode.Ignore;
            topAnchor.AddToClassList("tn-tracker-anchor");
            _root.Add(topAnchor);

            _trackerCard = new VisualElement { name = "planet_conquest_tracker_card" };
            _trackerCard.AddToClassList("tn-tracker-card");
            _trackerCard.style.display = DisplayStyle.None;
            topAnchor.Add(_trackerCard);

            var headerRow = new VisualElement();
            headerRow.pickingMode = PickingMode.Ignore;
            headerRow.AddToClassList("tn-tracker-header");
            _trackerCard.Add(headerRow);

            var titleCol = new VisualElement();
            titleCol.pickingMode = PickingMode.Ignore;
            titleCol.AddToClassList("tn-tracker-title-col");
            headerRow.Add(titleCol);

            _trackerTag = new Label("✦ OPERAÇÃO DE CONQUISTA");
            _trackerTag.AddToClassList("tn-tracker-kicker");
            titleCol.Add(_trackerTag);

            _trackerTitle = new Label("TERRA NOVA");
            _trackerTitle.AddToClassList("tn-tracker-title");
            titleCol.Add(_trackerTitle);

            var btnRow = new VisualElement();
            btnRow.AddToClassList("tn-tracker-actions");
            headerRow.Add(btnRow);

            _buildModeBtn = CreateActionButton("✦ CONSTRUIR [B]", "tn-btn--aqua");
            _buildModeBtn.name = "planet_conquest_build_btn";
            _buildModeBtn.tooltip = "Abrir Modo Construção da Base (atalho [B])";
            _buildModeBtn.clicked += () =>
            {
                GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.72f);
                _onOpenBuildMode?.Invoke();
            };

            _primaryActionBtn = CreateActionButton("AÇÃO", "tn-btn--emerald");
            _primaryActionBtn.name = "planet_conquest_primary_btn";

            _secondaryActionBtn = CreateActionButton("EVOLUIR", "tn-btn--gold");
            _secondaryActionBtn.name = "planet_conquest_secondary_btn";

            _shipReturnBtn = CreateActionButton("NAVE-MÃE", "tn-btn--neutral");
            _shipReturnBtn.name = "planet_conquest_ship_btn";
            _shipReturnBtn.clicked += () =>
            {
                GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.72f);
                _onReturnToMotherShip?.Invoke();
            };

            btnRow.Add(_buildModeBtn);
            btnRow.Add(_primaryActionBtn);
            btnRow.Add(_secondaryActionBtn);
            btnRow.Add(_shipReturnBtn);

            // Stepper 3 Etapas (Conquista)
            _stepperRow = new VisualElement();
            _stepperRow.pickingMode = PickingMode.Ignore;
            _stepperRow.AddToClassList("tn-stepper-row");
            _trackerCard.Add(_stepperRow);

            for (int i = 0; i < _stepLabels.Length; i++)
            {
                var stepItem = new VisualElement();
                stepItem.pickingMode = PickingMode.Ignore;
                stepItem.AddToClassList("tn-step-item");

                var dot = new VisualElement();
                dot.pickingMode = PickingMode.Ignore;
                dot.AddToClassList("tn-step-dot");
                stepItem.Add(dot);

                var lbl = new Label();
                lbl.pickingMode = PickingMode.Ignore;
                lbl.AddToClassList("tn-step-label");
                stepItem.Add(lbl);

                _stepDots[i] = dot;
                _stepLabels[i] = lbl;
                _stepperRow.Add(stepItem);
            }

            // Barra de Progresso das Estruturas + Recursos ao Vivo (Colônia Conquistada)
            _colonyMetaRow = new VisualElement { name = "planet_conquest_colony_meta" };
            _colonyMetaRow.pickingMode = PickingMode.Ignore;
            _colonyMetaRow.AddToClassList("tn-colony-meta-row");
            _colonyMetaRow.style.display = DisplayStyle.None;

            var progWrap = new VisualElement();
            progWrap.pickingMode = PickingMode.Ignore;
            progWrap.AddToClassList("tn-progress-wrap");

            _buildingsProgressLabel = new Label("ESTRUTURAS 0/6");
            _buildingsProgressLabel.AddToClassList("tn-progress-label");
            progWrap.Add(_buildingsProgressLabel);

            var progTrack = new VisualElement();
            progTrack.AddToClassList("tn-progress-track");
            _buildingsProgressFill = new VisualElement();
            _buildingsProgressFill.AddToClassList("tn-progress-fill");
            _buildingsProgressFill.style.width = Length.Percent(0f);
            progTrack.Add(_buildingsProgressFill);
            progWrap.Add(progTrack);
            _colonyMetaRow.Add(progWrap);

            var resStrip = new VisualElement();
            resStrip.pickingMode = PickingMode.Ignore;
            resStrip.AddToClassList("tn-resource-strip");
            _resSobChip = CreateResChip("0 SOB", "tn-res-chip--sob");
            _resMetChip = CreateResChip("0M", "tn-res-chip--met");
            _resMinChip = CreateResChip("0Min", "tn-res-chip--min");
            _resOrgChip = CreateResChip("0Org", "tn-res-chip--org");
            resStrip.Add(_resSobChip);
            resStrip.Add(_resMetChip);
            resStrip.Add(_resMinChip);
            resStrip.Add(_resOrgChip);
            _colonyMetaRow.Add(resStrip);
            _trackerCard.Add(_colonyMetaRow);

            _trackerObjective = new Label();
            _trackerObjective.pickingMode = PickingMode.Ignore;
            _trackerObjective.AddToClassList("tn-tracker-objective");
            _trackerCard.Add(_trackerObjective);

            // Chip resumo dos Bônus de Império Galáctico (prod / warp / sup RTS)
            _empireBonusChip = new Label("IMPÉRIO (0): +0% prod / -0% warp / +0 sup") { name = "planet_conquest_empire_bonus_chip" };
            _empireBonusChip.pickingMode = PickingMode.Ignore;
            _empireBonusChip.style.marginTop = 4;
            _empireBonusChip.style.paddingLeft = 8;
            _empireBonusChip.style.paddingRight = 8;
            _empireBonusChip.style.paddingTop = 2;
            _empireBonusChip.style.paddingBottom = 2;
            _empireBonusChip.style.alignSelf = Align.FlexStart;
            _empireBonusChip.style.fontSize = 11;
            _empireBonusChip.style.unityFontStyleAndWeight = FontStyle.Bold;
            _empireBonusChip.style.color = new Color(0.55f, 0.96f, 1.00f, 1f);
            _empireBonusChip.style.backgroundColor = new Color(0.06f, 0.14f, 0.22f, 0.90f);
            _empireBonusChip.style.borderTopWidth = 1;
            _empireBonusChip.style.borderBottomWidth = 1;
            _empireBonusChip.style.borderLeftWidth = 1;
            _empireBonusChip.style.borderRightWidth = 1;
            _empireBonusChip.style.borderTopColor = new Color(0.32f, 0.72f, 0.92f, 0.55f);
            _empireBonusChip.style.borderBottomColor = new Color(0.32f, 0.72f, 0.92f, 0.55f);
            _empireBonusChip.style.borderLeftColor = new Color(0.32f, 0.72f, 0.92f, 0.55f);
            _empireBonusChip.style.borderRightColor = new Color(0.32f, 0.72f, 0.92f, 0.55f);
            _empireBonusChip.style.borderTopLeftRadius = 4;
            _empireBonusChip.style.borderTopRightRadius = 4;
            _empireBonusChip.style.borderBottomLeftRadius = 4;
            _empireBonusChip.style.borderBottomRightRadius = 4;
            _trackerCard.Add(_empireBonusChip);

            // Banner de Cerco Arconde ativo com CTA 'DEFENDER COLONIA'
            _siegeBanner = new VisualElement { name = "planet_conquest_siege_banner" };
            _siegeBanner.style.display = DisplayStyle.None;
            _siegeBanner.style.flexDirection = FlexDirection.Row;
            _siegeBanner.style.alignItems = Align.Center;
            _siegeBanner.style.justifyContent = Justify.SpaceBetween;
            _siegeBanner.style.marginTop = 6;
            _siegeBanner.style.paddingLeft = 10;
            _siegeBanner.style.paddingRight = 8;
            _siegeBanner.style.paddingTop = 6;
            _siegeBanner.style.paddingBottom = 6;
            _siegeBanner.style.backgroundColor = new Color(0.28f, 0.06f, 0.09f, 0.94f);
            _siegeBanner.style.borderTopWidth = 1;
            _siegeBanner.style.borderBottomWidth = 1;
            _siegeBanner.style.borderLeftWidth = 1;
            _siegeBanner.style.borderRightWidth = 1;
            _siegeBanner.style.borderTopColor = new Color(1.00f, 0.34f, 0.36f, 0.90f);
            _siegeBanner.style.borderBottomColor = new Color(1.00f, 0.34f, 0.36f, 0.90f);
            _siegeBanner.style.borderLeftColor = new Color(1.00f, 0.34f, 0.36f, 0.90f);
            _siegeBanner.style.borderRightColor = new Color(1.00f, 0.34f, 0.36f, 0.90f);
            _siegeBanner.style.borderTopLeftRadius = 5;
            _siegeBanner.style.borderTopRightRadius = 5;
            _siegeBanner.style.borderBottomLeftRadius = 5;
            _siegeBanner.style.borderBottomRightRadius = 5;

            _siegeLabel = new Label("[CERCO ARCONDE] Colônia sob ataque! Tributos em -50%.") { name = "planet_conquest_siege_label" };
            _siegeLabel.pickingMode = PickingMode.Ignore;
            _siegeLabel.style.fontSize = 12;
            _siegeLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _siegeLabel.style.color = new Color(1.00f, 0.82f, 0.82f, 1f);
            _siegeLabel.style.flexGrow = 1;
            _siegeLabel.style.marginRight = 10;
            _siegeBanner.Add(_siegeLabel);

            _defendSiegeBtn = CreateActionButton("DEFENDER COLONIA", "tn-btn--danger");
            _defendSiegeBtn.name = "planet_conquest_defend_siege_btn";
            _defendSiegeBtn.clicked += () =>
            {
                GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick, 0.80f);
                if (_onDefendSiege != null) _onDefendSiege.Invoke();
                else _onLaunchConquestBattle?.Invoke();
            };
            _siegeBanner.Add(_defendSiegeBtn);
            _trackerCard.Add(_siegeBanner);

            // --- 2. BANNER CERIMONIAL DE FUNDAÇÃO DA BASE (CENTER-TOP) ---
            var bannerWrap = new VisualElement();
            bannerWrap.pickingMode = PickingMode.Ignore;
            bannerWrap.AddToClassList("tn-victory-anchor");
            _root.Add(bannerWrap);

            _victoryBanner = new VisualElement { name = "planet_conquest_victory_banner" };
            _victoryBanner.pickingMode = PickingMode.Ignore;
            _victoryBanner.AddToClassList("tn-victory-banner");
            _victoryBanner.style.display = DisplayStyle.None;
            bannerWrap.Add(_victoryBanner);

            _victoryTag = new Label();
            _victoryTag.pickingMode = PickingMode.Ignore;
            _victoryTag.AddToClassList("tn-victory-tag");
            _victoryBanner.Add(_victoryTag);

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

        private static Label CreateResChip(string text, string variantClass)
        {
            var lbl = new Label(text);
            lbl.pickingMode = PickingMode.Ignore;
            lbl.AddToClassList("tn-res-chip");
            lbl.AddToClassList(variantClass);
            return lbl;
        }

        private void AddRewardChip(string text, Color color)
        {
            var chip = new Label(text);
            chip.pickingMode = PickingMode.Ignore;
            chip.AddToClassList("tn-reward-chip");
            chip.style.color = color;
            _victoryRewardsList.Add(chip);
        }

        private void UpdateStepVisual(int idx, string text, bool completed, bool active)
        {
            if (idx < 0 || idx >= _stepDots.Length) return;
            _stepLabels[idx].text = completed ? $"{text} ✓" : text;

            _stepDots[idx].EnableInClassList("tn-step-dot--done", completed);
            _stepDots[idx].EnableInClassList("tn-step-dot--active", !completed && active);
            _stepDots[idx].EnableInClassList("tn-step-dot--idle", !completed && !active);

            _stepLabels[idx].EnableInClassList("tn-step-label--done", completed);
            _stepLabels[idx].EnableInClassList("tn-step-label--active", !completed && active);
            _stepLabels[idx].EnableInClassList("tn-step-label--idle", !completed && !active);
        }

        private static Button CreateActionButton(string text, string variantClass)
        {
            var btn = new Button { text = text };
            btn.AddToClassList("tn-btn");
            if (!string.IsNullOrEmpty(variantClass)) btn.AddToClassList(variantClass);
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

        private Action _primaryCallback;
        private Action _secondaryCallback;
        private bool _primaryHooked;
        private bool _secondaryHooked;

        private void ConfigureButton(Button btn, bool visible, string label, string variantClass, Action onClick)
        {
            if (btn == null) return;
            btn.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return;
            btn.text = label;
            ApplyButtonVariant(btn, variantClass);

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
