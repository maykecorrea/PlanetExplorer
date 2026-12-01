using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// HUD Cósmico Neon de Conquista Planetária (exibido na superfície dos planetas em `PlanetDiscover.unity`):
    /// - Em planeta NÃO conquistado: rastreador compacto em 4 etapas (Órbita -> Guardiões -> Pouso Nave-Mãe -> Base Ativa)
    ///   com botões de ação direta (Enfrentar Guardião, Convocar Nave-Mãe [L], Retornar à Nave-Mãe).
    /// - Em planeta CONQUISTADO: pílula discreta de Colônia (Nível, Coleta de Tributos, Upgrade, Retornar à Nave-Mãe).
    /// - Ao fundar uma base (pouso completo da Gota d'Água): banner cerimonial de 6s listando as recompensas de fundação!
    /// </summary>
    public sealed class PlanetConquestHudOverlay : MonoBehaviour
    {
        private const float BannerHoldSeconds = 5.2f;
        private const float BannerFadeOutSeconds = 0.75f;

        private UIDocument _document;
        private VisualElement _root;
        private VisualElement _trackerCard;
        private Label _trackerTag;
        private Label _trackerTitle;
        private Label _trackerObjective;
        private VisualElement _stepperRow;
        private readonly VisualElement[] _stepDots = new VisualElement[4];
        private readonly Label[] _stepLabels = new Label[4];
        private Button _primaryActionBtn;
        private Button _secondaryActionBtn;
        private Button _shipReturnBtn;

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
        private Action _onFightGuardian;
        private Action _onSummonMothership;
        private Action _onCancelMothershipHover;
        private Action _onCollectTributes;
        private Action _onUpgradeColony;
        private Action _onReturnToMotherShip;

        private bool _isBuilt;
        private bool _isVisible;
        private string _lastSignature;

        public bool IsVictoryBannerShowing => _victoryVisible;

        public void Initialize(
            GameSession session,
            Func<MothershipLandingAndGravityCollectorController> mothershipProvider,
            Action onFightGuardian,
            Action onSummonMothership,
            Action onCancelMothershipHover,
            Action onCollectTributes,
            Action onUpgradeColony,
            Action onReturnToMotherShip)
        {
            _session = session;
            _mothershipProvider = mothershipProvider;
            _onFightGuardian = onFightGuardian;
            _onSummonMothership = onSummonMothership;
            _onCancelMothershipHover = onCancelMothershipHover;
            _onCollectTributes = onCollectTributes;
            _onUpgradeColony = onUpgradeColony;
            _onReturnToMotherShip = onReturnToMotherShip;

            EnsureBuilt();
            RefreshNow(force: true);
        }

        public void SetVisible(bool visible)
        {
            _isVisible = visible;
            EnsureBuilt();
            if (_trackerCard != null)
                _trackerCard.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void ShowConquestVictoryBanner(ColonyFoundingReward reward)
        {
            if (reward == null) return;
            EnsureBuilt();
            if (_victoryBanner == null) return;

            _victoryTag.text = reward.IsFirstBase
                ? "1ª BASE PLANETÁRIA FUNDADA"
                : $"COLÔNIA #{reward.ConqueredOrder} FUNDADA";
            _victoryTitle.text = $"{reward.PlanetName.ToUpperInvariant()} CONQUISTADO COM SUCESSO!";
            _victorySubtitle.text = reward.IsFirstBase
                ? "Quartel General, Coletores Gravitacionais, Mina, Fazenda e Hangar desbloqueados!"
                : "Colônia ativa — gerando recursos e Soberanos automaticamente a cada ciclo!";

            _victoryRewardsList.Clear();
            AddRewardChip($"+{reward.Sovereigns:N0} Soberanos", new Color(1.00f, 0.84f, 0.34f));
            AddRewardChip($"+{reward.Metals} Metais", new Color(0.76f, 0.88f, 1.00f));
            AddRewardChip($"+{reward.Minerals} Minerais", new Color(0.45f, 0.94f, 1.00f));
            AddRewardChip($"+{reward.Organic} Orgânicos", new Color(0.38f, 0.96f, 0.58f));
            AddRewardChip($"+{reward.CrystalDust} Pó de Cristal", new Color(0.84f, 0.56f, 1.00f));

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

            string sig = $"{planet.PlanetId}|{rec.Stage}|{rec.GuardiansDefeated}/{rec.RequiredGuardianClears}|" +
                         $"{rec.ColonyLevel}|{rec.AccumulatedSovereigns}|{rec.TotalPendingResources}|" +
                         $"{isHovering}|{isLandingFx}|{_session.PlanetConquest.HasFirstBase}";
            if (!force && sig == _lastSignature) return;
            _lastSignature = sig;

            _trackerCard.style.display = DisplayStyle.Flex;

            bool isConquered = rec.IsConquered;
            if (!isConquered)
            {
                bool isFirstTarget = !_session.PlanetConquest.HasFirstBase &&
                                     string.Equals(planet.PlanetId, PlanetConquestManager.RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase);

                _trackerTag.text = isFirstTarget ? "MISSÃO OFICIAL · 1ª BASE PLANETÁRIA" : "OPERAÇÃO DE CONQUISTA PLANETÁRIA";
                _trackerTag.style.color = new Color(1.00f, 0.84f, 0.34f);
                _trackerTitle.text = $"{planet.Name.ToUpperInvariant()}  ·  {PlanetConquestManager.GetStageLabel(rec.Stage)}";
                _stepperRow.style.display = DisplayStyle.Flex;

                UpdateStepVisual(0, "1. ÓRBITA", rec.OrbitCleared, rec.Stage == PlanetConquestStage.OrbitalContested);
                UpdateStepVisual(1, $"2. GUARDIÕES {rec.GuardiansDefeated}/{rec.RequiredGuardianClears}",
                    rec.GuardiansRemaining <= 0, rec.Stage == PlanetConquestStage.SurfaceLandingContested);
                UpdateStepVisual(2, "3. POUSO NAVE-MÃE",
                    rec.MothershipLanded, rec.Stage == PlanetConquestStage.ReadyForMothershipLanding || isHovering || isLandingFx);
                UpdateStepVisual(3, "4. BASE ATIVA", false, false);

                if (isLandingFx)
                {
                    _trackerObjective.text = "Nave-Mãe em metamorfose: erguendo Quartel General e liberando Coletores Gravitacionais...";
                    ConfigureButton(_primaryActionBtn, false, "", default, null);
                    ConfigureButton(_secondaryActionBtn, false, "", default, null);
                }
                else if (isHovering)
                {
                    _trackerObjective.text = "Mova o cursor sobre o terreno e CLIQUE ESQUERDO (ou [L]) para pousar a Gota d'Água!";
                    ConfigureButton(_primaryActionBtn, false, "", default, null);
                    ConfigureButton(_secondaryActionBtn, true, "CANCELAR POUSO", new Color(0.50f, 0.22f, 0.26f, 0.92f), _onCancelMothershipHover);
                }
                else if (rec.Stage == PlanetConquestStage.ReadyForMothershipLanding)
                {
                    _trackerObjective.text = "Zona de pouso purificada! Convoque a Nave-Mãe (Gota d'Água) para fundar sua Base.";
                    ConfigureButton(_primaryActionBtn, true, "CONVOCAR NAVE-MÃE [L]", new Color(0.76f, 0.54f, 0.10f, 0.96f), _onSummonMothership);
                    ConfigureButton(_secondaryActionBtn, false, "", default, null);
                }
                else if (rec.Stage == PlanetConquestStage.SurfaceLandingContested)
                {
                    _trackerObjective.text = $"Derrote {rec.GuardiansRemaining} Guardião(ões) do Território para liberar o Sinalizador de Pouso.";
                    ConfigureButton(_primaryActionBtn, true, $"ENFRENTAR GUARDIÃO ({rec.GuardiansDefeated}/{rec.RequiredGuardianClears})",
                        new Color(0.14f, 0.48f, 0.68f, 0.96f), _onFightGuardian);
                    ConfigureButton(_secondaryActionBtn, false, "", default, null);
                }
                else
                {
                    _trackerObjective.text = PlanetConquestManager.GetNextObjectiveText(planet, rec);
                    ConfigureButton(_primaryActionBtn, false, "", default, null);
                    ConfigureButton(_secondaryActionBtn, false, "", default, null);
                }
            }
            else
            {
                var (sovCycle, metCycle, minCycle, orgCycle) = PlanetConquestManager.ComputeCycleYield(planet, rec.ColonyLevel);
                _trackerTag.text = rec.IsFirstBase ? "1ª BASE OFICIAL · COLÔNIA ATIVA" : $"COLÔNIA #{rec.ConqueredOrder} · ATIVA";
                _trackerTag.style.color = new Color(0.36f, 0.95f, 0.88f);
                _trackerTitle.text = $"{planet.Name.ToUpperInvariant()}  ·  COLÔNIA NV.{rec.ColonyLevel}/{PlanetConquestManager.MaxColonyLevel}";
                _stepperRow.style.display = DisplayStyle.None;

                if (rec.HasPendingTribute)
                {
                    _trackerObjective.text = $"Tributos prontos: +{rec.AccumulatedSovereigns:N0} Soberanos, +{rec.AccumulatedMetals}M / +{rec.AccumulatedMinerals}Min / +{rec.AccumulatedOrganic}Org";
                    ConfigureButton(_primaryActionBtn, true, $"COLETAR (+{rec.AccumulatedSovereigns:N0} SOB.)",
                        new Color(0.14f, 0.56f, 0.40f, 0.96f), _onCollectTributes);
                }
                else
                {
                    _trackerObjective.text = $"Produção por ciclo: +{sovCycle} Soberanos · +{metCycle}M / +{minCycle}Min / +{orgCycle}Org";
                    ConfigureButton(_primaryActionBtn, false, "", default, null);
                }

                if (rec.ColonyLevel < PlanetConquestManager.MaxColonyLevel)
                {
                    var (uSov, _, _, _) = PlanetConquestManager.GetColonyUpgradeCost(rec.ColonyLevel);
                    ConfigureButton(_secondaryActionBtn, true, $"EVOLUIR NV.{rec.ColonyLevel + 1} ({uSov:N0})",
                        new Color(0.22f, 0.34f, 0.62f, 0.94f), _onUpgradeColony);
                }
                else
                {
                    ConfigureButton(_secondaryActionBtn, false, "", default, null);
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
            _root.style.position = Position.Absolute;
            _root.style.left = 0;
            _root.style.right = 0;
            _root.style.top = 0;
            _root.style.bottom = 0;

            // --- 1. RASTREADOR TOP-CENTER DE CONQUISTA / COLÔNIA ---
            var topAnchor = new VisualElement();
            topAnchor.pickingMode = PickingMode.Ignore;
            topAnchor.style.position = Position.Absolute;
            topAnchor.style.top = 74;
            topAnchor.style.left = 0;
            topAnchor.style.right = 0;
            topAnchor.style.alignItems = Align.Center;
            _root.Add(topAnchor);

            _trackerCard = new VisualElement();
            _trackerCard.name = "planet_conquest_tracker_card";
            _trackerCard.style.minWidth = 520;
            _trackerCard.style.maxWidth = 760;
            _trackerCard.style.paddingLeft = 18;
            _trackerCard.style.paddingRight = 18;
            _trackerCard.style.paddingTop = 10;
            _trackerCard.style.paddingBottom = 10;
            _trackerCard.style.backgroundColor = new Color(0.03f, 0.06f, 0.13f, 0.90f);
            _trackerCard.style.borderTopWidth = 1.5f;
            _trackerCard.style.borderBottomWidth = 1.5f;
            _trackerCard.style.borderLeftWidth = 1.5f;
            _trackerCard.style.borderRightWidth = 1.5f;
            Color rim = new Color(0.24f, 0.78f, 0.96f, 0.85f);
            _trackerCard.style.borderTopColor = rim;
            _trackerCard.style.borderBottomColor = rim;
            _trackerCard.style.borderLeftColor = rim;
            _trackerCard.style.borderRightColor = rim;
            _trackerCard.style.borderTopLeftRadius = 10;
            _trackerCard.style.borderTopRightRadius = 10;
            _trackerCard.style.borderBottomLeftRadius = 10;
            _trackerCard.style.borderBottomRightRadius = 10;
            _trackerCard.style.display = DisplayStyle.None;
            topAnchor.Add(_trackerCard);

            var headerRow = new VisualElement();
            headerRow.pickingMode = PickingMode.Ignore;
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.justifyContent = Justify.SpaceBetween;
            headerRow.style.alignItems = Align.Center;
            _trackerCard.Add(headerRow);

            var titleCol = new VisualElement();
            titleCol.pickingMode = PickingMode.Ignore;
            headerRow.Add(titleCol);

            _trackerTag = new Label("OPERAÇÃO DE CONQUISTA");
            _trackerTag.style.fontSize = 11;
            _trackerTag.style.unityFontStyleAndWeight = FontStyle.Bold;
            _trackerTag.style.letterSpacing = 1.1f;
            _trackerTag.style.color = new Color(1.00f, 0.84f, 0.34f);
            titleCol.Add(_trackerTag);

            _trackerTitle = new Label("TERRA NOVA");
            _trackerTitle.style.fontSize = 16;
            _trackerTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _trackerTitle.style.color = new Color(0.95f, 0.98f, 1.00f);
            titleCol.Add(_trackerTitle);

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.alignItems = Align.Center;
            headerRow.Add(btnRow);

            _primaryActionBtn = CreateActionButton("ENFRENTAR GUARDIÃO", new Color(0.14f, 0.48f, 0.68f, 0.96f));
            _secondaryActionBtn = CreateActionButton("EVOLUIR", new Color(0.22f, 0.34f, 0.62f, 0.94f));
            _shipReturnBtn = CreateActionButton("NAVE-MÃE", new Color(0.14f, 0.22f, 0.38f, 0.94f));
            _shipReturnBtn.clicked += () => _onReturnToMotherShip?.Invoke();

            btnRow.Add(_primaryActionBtn);
            btnRow.Add(_secondaryActionBtn);
            btnRow.Add(_shipReturnBtn);

            _stepperRow = new VisualElement();
            _stepperRow.pickingMode = PickingMode.Ignore;
            _stepperRow.style.flexDirection = FlexDirection.Row;
            _stepperRow.style.justifyContent = Justify.SpaceBetween;
            _stepperRow.style.marginTop = 8;
            _stepperRow.style.marginBottom = 4;
            _trackerCard.Add(_stepperRow);

            for (int i = 0; i < 4; i++)
            {
                var stepItem = new VisualElement();
                stepItem.pickingMode = PickingMode.Ignore;
                stepItem.style.flexDirection = FlexDirection.Row;
                stepItem.style.alignItems = Align.Center;
                stepItem.style.marginRight = 10;

                var dot = new VisualElement();
                dot.pickingMode = PickingMode.Ignore;
                dot.style.width = 10;
                dot.style.height = 10;
                dot.style.borderTopLeftRadius = 5;
                dot.style.borderTopRightRadius = 5;
                dot.style.borderBottomLeftRadius = 5;
                dot.style.borderBottomRightRadius = 5;
                dot.style.marginRight = 6;
                stepItem.Add(dot);

                var lbl = new Label();
                lbl.pickingMode = PickingMode.Ignore;
                lbl.style.fontSize = 12;
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                stepItem.Add(lbl);

                _stepDots[i] = dot;
                _stepLabels[i] = lbl;
                _stepperRow.Add(stepItem);
            }

            _trackerObjective = new Label();
            _trackerObjective.pickingMode = PickingMode.Ignore;
            _trackerObjective.style.fontSize = 13;
            _trackerObjective.style.marginTop = 4;
            _trackerObjective.style.color = new Color(0.82f, 0.92f, 0.98f);
            _trackerCard.Add(_trackerObjective);

            // --- 2. BANNER CERIMONIAL DE FUNDAÇÃO DA BASE (CENTER-TOP) ---
            var bannerWrap = new VisualElement();
            bannerWrap.pickingMode = PickingMode.Ignore;
            bannerWrap.style.position = Position.Absolute;
            bannerWrap.style.top = 195;
            bannerWrap.style.left = 0;
            bannerWrap.style.right = 0;
            bannerWrap.style.alignItems = Align.Center;
            _root.Add(bannerWrap);

            _victoryBanner = new VisualElement();
            _victoryBanner.name = "planet_conquest_victory_banner";
            _victoryBanner.pickingMode = PickingMode.Ignore;
            _victoryBanner.style.minWidth = 560;
            _victoryBanner.style.maxWidth = 820;
            _victoryBanner.style.paddingLeft = 28;
            _victoryBanner.style.paddingRight = 28;
            _victoryBanner.style.paddingTop = 18;
            _victoryBanner.style.paddingBottom = 18;
            _victoryBanner.style.backgroundColor = new Color(0.03f, 0.07f, 0.16f, 0.95f);
            Color goldRim = new Color(1.00f, 0.80f, 0.28f, 0.96f);
            _victoryBanner.style.borderTopWidth = 2f;
            _victoryBanner.style.borderBottomWidth = 2f;
            _victoryBanner.style.borderLeftWidth = 2f;
            _victoryBanner.style.borderRightWidth = 2f;
            _victoryBanner.style.borderTopColor = goldRim;
            _victoryBanner.style.borderBottomColor = goldRim;
            _victoryBanner.style.borderLeftColor = goldRim;
            _victoryBanner.style.borderRightColor = goldRim;
            _victoryBanner.style.borderTopLeftRadius = 12;
            _victoryBanner.style.borderTopRightRadius = 12;
            _victoryBanner.style.borderBottomLeftRadius = 12;
            _victoryBanner.style.borderBottomRightRadius = 12;
            _victoryBanner.style.alignItems = Align.Center;
            _victoryBanner.style.display = DisplayStyle.None;
            bannerWrap.Add(_victoryBanner);

            _victoryTag = new Label();
            _victoryTag.pickingMode = PickingMode.Ignore;
            _victoryTag.style.fontSize = 12;
            _victoryTag.style.letterSpacing = 1.6f;
            _victoryTag.style.unityFontStyleAndWeight = FontStyle.Bold;
            _victoryTag.style.color = new Color(1.00f, 0.84f, 0.36f);
            _victoryBanner.Add(_victoryTag);

            _victoryTitle = new Label();
            _victoryTitle.pickingMode = PickingMode.Ignore;
            _victoryTitle.style.fontSize = 24;
            _victoryTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _victoryTitle.style.marginTop = 4;
            _victoryTitle.style.color = Color.white;
            _victoryBanner.Add(_victoryTitle);

            _victorySubtitle = new Label();
            _victorySubtitle.pickingMode = PickingMode.Ignore;
            _victorySubtitle.style.fontSize = 14;
            _victorySubtitle.style.marginTop = 4;
            _victorySubtitle.style.color = new Color(0.68f, 0.94f, 0.96f);
            _victoryBanner.Add(_victorySubtitle);

            _victoryRewardsList = new VisualElement();
            _victoryRewardsList.pickingMode = PickingMode.Ignore;
            _victoryRewardsList.style.flexDirection = FlexDirection.Row;
            _victoryRewardsList.style.flexWrap = Wrap.Wrap;
            _victoryRewardsList.style.justifyContent = Justify.Center;
            _victoryRewardsList.style.marginTop = 10;
            _victoryBanner.Add(_victoryRewardsList);
        }

        private void AddRewardChip(string text, Color color)
        {
            var chip = new Label(text);
            chip.pickingMode = PickingMode.Ignore;
            chip.style.fontSize = 13;
            chip.style.unityFontStyleAndWeight = FontStyle.Bold;
            chip.style.color = color;
            chip.style.backgroundColor = new Color(0.08f, 0.14f, 0.26f, 0.92f);
            chip.style.paddingLeft = 10;
            chip.style.paddingRight = 10;
            chip.style.paddingTop = 4;
            chip.style.paddingBottom = 4;
            chip.style.marginLeft = 4;
            chip.style.marginRight = 4;
            chip.style.marginTop = 4;
            chip.style.borderTopLeftRadius = 6;
            chip.style.borderTopRightRadius = 6;
            chip.style.borderBottomLeftRadius = 6;
            chip.style.borderBottomRightRadius = 6;
            _victoryRewardsList.Add(chip);
        }

        private void UpdateStepVisual(int idx, string text, bool completed, bool active)
        {
            if (idx < 0 || idx >= _stepDots.Length) return;
            _stepLabels[idx].text = completed ? $"{text} ✓" : text;
            if (completed)
            {
                _stepDots[idx].style.backgroundColor = new Color(0.28f, 0.94f, 0.56f);
                _stepLabels[idx].style.color = new Color(0.56f, 0.98f, 0.74f);
            }
            else if (active)
            {
                _stepDots[idx].style.backgroundColor = new Color(1.00f, 0.80f, 0.24f);
                _stepLabels[idx].style.color = new Color(1.00f, 0.90f, 0.52f);
            }
            else
            {
                _stepDots[idx].style.backgroundColor = new Color(0.32f, 0.40f, 0.52f);
                _stepLabels[idx].style.color = new Color(0.58f, 0.66f, 0.78f);
            }
        }

        private static Button CreateActionButton(string text, Color bg)
        {
            var btn = new Button { text = text };
            btn.style.height = 30;
            btn.style.paddingLeft = 12;
            btn.style.paddingRight = 12;
            btn.style.marginLeft = 8;
            btn.style.fontSize = 12;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.color = Color.white;
            btn.style.backgroundColor = bg;
            btn.style.borderTopLeftRadius = 6;
            btn.style.borderTopRightRadius = 6;
            btn.style.borderBottomLeftRadius = 6;
            btn.style.borderBottomRightRadius = 6;
            btn.style.borderTopWidth = 1f;
            btn.style.borderBottomWidth = 1f;
            btn.style.borderLeftWidth = 1f;
            btn.style.borderRightWidth = 1f;
            Color bCol = new Color(0.45f, 0.88f, 1.00f, 0.75f);
            btn.style.borderTopColor = bCol;
            btn.style.borderBottomColor = bCol;
            btn.style.borderLeftColor = bCol;
            btn.style.borderRightColor = bCol;
            return btn;
        }

        private Action _primaryCallback;
        private Action _secondaryCallback;
        private bool _primaryHooked;
        private bool _secondaryHooked;

        private void ConfigureButton(Button btn, bool visible, string label, Color bg, Action onClick)
        {
            if (btn == null) return;
            btn.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return;
            btn.text = label;
            btn.style.backgroundColor = bg;

            if (btn == _primaryActionBtn)
            {
                _primaryCallback = onClick;
                if (!_primaryHooked)
                {
                    _primaryHooked = true;
                    btn.clicked += () => _primaryCallback?.Invoke();
                }
            }
            else if (btn == _secondaryActionBtn)
            {
                _secondaryCallback = onClick;
                if (!_secondaryHooked)
                {
                    _secondaryHooked = true;
                    btn.clicked += () => _secondaryCallback?.Invoke();
                }
            }
        }
    }
}
