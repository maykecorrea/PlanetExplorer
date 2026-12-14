using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Aba GRUPO (Full Screen AAA Rolável) dentro da Ficha do Personagem (<see cref="SplitCharacterModalPanel"/>):
    /// 1) Acima da dobra: Palco 3D Gigante de Formação (<see cref="PartyFormation3DStage"/>) sem apertos +
    ///    Inspetor Tático AAA do personagem selecionado com gestão completa de IA (seleção visual blindada).
    /// 2) Rolando para baixo: Central Tática de Formações com os 4 mapas holotáticos interativos
    ///    (Cunha de Vanguarda, Arco Astral, Falange, Losango Estelar), 5 pins de posicionamento em tempo real,
    ///    Vantagens, Desvantagens e bônus reais aplicados em combate.
    /// 3) Rolando mais para baixo: Elenco em Reserva (grade de cards ricos com retrato 2D, sem sobrepor o chat).
    ///    Ao mover um aliado para a Reserva, ele desaparece imediatamente do palco 3D e do mundo 3D.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        public const string PartyTabIconResource = "Textures/UI/Tabs/tab_party_icon";
        public const string PartyStylesheetResource = "UI/PartyFormationTab";
        public const string PartyStageBackdropResource = "Textures/UI/party/bg_party_formation_sanctuary";
        public const string PartyInspectorFrameResource = "Textures/UI/party/frame_party_inspector_cosmic";

        public const string FormationMapVanguardResource = PartyFormationLayoutRules.MapVanguardWedgeResource;
        public const string FormationMapCrescentResource = PartyFormationLayoutRules.MapCrescentArcResource;
        public const string FormationMapPhalanxResource = PartyFormationLayoutRules.MapPhalanxLineResource;
        public const string FormationMapStarDiamondResource = PartyFormationLayoutRules.MapStarDiamondResource;

        private PartyFormation3DStage _partyFormationStage;
        private Image _partyFormation3DImage;
        private ScrollView _partyPageScroll;
        private VisualElement _partyStageViewport;
        private VisualElement _partyNameplatesLayer;
        private VisualElement _partyInspectorCol;
        private VisualElement _partyInspectorScrollHost;
        private VisualElement _partyTacticsSection;
        private VisualElement _partyFormCardsRow;
        private VisualElement _partyHolomapHost;
        private VisualElement _partyReserveSection;
        private VisualElement _partyReserveRowHost;
        private Label _partySquadPowerLabel;
        private Button _partyActiveFormationPillBtn;
        private Label _partyFormationSubtitleLabel;
        private Label _partyReserveCountTag;
        private readonly Dictionary<PartyFormationKind, Button> _partyFormationButtons = new Dictionary<PartyFormationKind, Button>();
        private readonly VisualElement[] _partySlotPlates = new VisualElement[PartyFormationLayoutRules.MaxFormationSlots];

        private bool _partyStagePointerDown;
        private bool _partyStageDragging;
        private Vector2 _partyStageDownPos;
        private float _partyStageLastDragX;

        public PartyFormation3DStage PartyFormationStage => _partyFormationStage;

        private PartyFormation3DStage EnsurePartyFormationStage()
        {
            if (_partyFormationStage == null)
            {
                _partyFormationStage = GetComponent<PartyFormation3DStage>()
                                       ?? gameObject.AddComponent<PartyFormation3DStage>();
            }
            _partyFormationStage.EnsureBuilt();
            return _partyFormationStage;
        }

        private void SetPartyFormationStageVisible(bool visible)
        {
            if (_partyFormationStage != null)
                _partyFormationStage.SetStageVisible(visible);
        }

        /// <summary>
        /// Mantém o RenderTexture do palco com o MESMO aspecto do viewport (StretchToFill não distorce o personagem)
        /// e reatribui a textura nova ao Image. Picking/nameplates continuam corretos (u,v cobrem o viewport inteiro).
        /// </summary>
        private void SyncPartyStageTextureToViewport(float widthPx, float heightPx)
        {
            if (_partyFormationStage == null || _partyFormation3DImage == null) return;
            _partyFormationStage.ResizeToViewport(widthPx, heightPx);
            if (_partyFormation3DImage.image != _partyFormationStage.StageTexture)
                _partyFormation3DImage.image = _partyFormationStage.StageTexture;
            _partyFormation3DImage.MarkDirtyRepaint();
        }

        public const float PartyStageMinHeightPx = 900f;
        public const float PartyStageMaxHeightPx = 1240f;
        private float _partyStageAppliedHeight;

        /// <summary>Altura do viewport 3D = área visível da aba menos a barra superior (limitada). Evita ficar largo e baixo.</summary>
        private void FitPartyStageViewportHeight(float scrollHeightPx)
        {
            if (_partyStageViewport == null || float.IsNaN(scrollHeightPx) || scrollHeightPx < 100f) return;
            float target = Mathf.Clamp(scrollHeightPx - 78f, PartyStageMinHeightPx, PartyStageMaxHeightPx);
            if (Mathf.Abs(target - _partyStageAppliedHeight) < 2f) return;
            _partyStageAppliedHeight = target;
            _partyStageViewport.style.height = target;
            _partyStageViewport.style.minHeight = target;
        }

        private void UpdatePartyFormationTabVisuals()
        {
            if (_activeTab != CharacterModalTab.Party || _partyFormationStage == null) return;
            if (_partyFormation3DImage != null && _partyFormation3DImage.image != _partyFormationStage.StageTexture)
                _partyFormation3DImage.image = _partyFormationStage.StageTexture;
            _partyFormation3DImage?.MarkDirtyRepaint();
            RepositionPartyFloatingNameplates();
        }

        private List<CombatUnitState> ResolveActivePartyList(GameSession session)
        {
            session?.SanitizePartyAndReserveRoster();
            var list = new List<CombatUnitState>();
            if (session != null && session.PlayerSquad != null && session.PlayerSquad.Count > 0)
            {
                for (int i = 0; i < session.PlayerSquad.Count && list.Count < PartyFormationLayoutRules.MaxFormationSlots; i++)
                {
                    if (session.PlayerSquad[i] != null)
                        list.Add(session.PlayerSquad[i]);
                }
            }
            if (list.Count == 0 && _unit != null)
                list.Add(_unit);
            return list;
        }

        private void BuildPartyManagementView(VisualElement container)
        {
            var session = ResolveSession();
            session?.SyncStoryPartySquadForChapter01();
            session?.SanitizePartyAndReserveRoster();

            var uss = Resources.Load<StyleSheet>(PartyStylesheetResource);
            if (uss != null && !container.styleSheets.Contains(uss))
                container.styleSheets.Add(uss);

            var root = new VisualElement { name = "party_management_root" };
            root.AddToClassList("pd-party-root");

            var activeSquad = ResolveActivePartyList(session);
            bool isFemale = session != null && session.Journey != null && session.Journey.HeroIsFemale;
            PartyFormationKind activeFormation = session != null ? session.ActivePartyFormation : PartyFormationKind.VanguardWedge;

            // Garante que _unit aponta para alguém válido do elenco (evitando referência órfã)
            if (_unit == null || (session != null && session.FindRosterUnit(_unit.UnitId) == null))
            {
                if (activeSquad.Count > 0) _unit = activeSquad[0];
            }

            var stage = EnsurePartyFormationStage();
            stage.SetStageVisible(true);
            stage.SyncSquad(activeSquad, activeFormation, _unit != null ? _unit.UnitId : string.Empty, isFemale, session?.Avatar);

            // Página rolável vertical única: 1) Palco 3D Gigante + Inspetor | 2) Mapa de Formações & Prós/Contras | 3) Reserva
            _partyPageScroll = new ScrollView(ScrollViewMode.Vertical) { name = "party_page_scroll" };
            _partyPageScroll.AddToClassList("pd-party-page-scroll");
            _partyPageScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _partyPageScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _partyPageScroll.mouseWheelScrollSize = 72f;
            // Viewport 3D ocupa quase toda a altura visível do modal (mínimo 900px; rola o resto da aba).
            _partyPageScroll.RegisterCallback<GeometryChangedEvent>(evt => FitPartyStageViewportHeight(evt.newRect.height));

            var pageContent = new VisualElement { name = "party_page_content" };
            pageContent.AddToClassList("pd-party-page-content");

            // =========================================================================
            // SEÇÃO 1 (ACIMA DA DOBRA): PALCO 3D GIGANTE + INSPETOR TÁTICO AAA
            // =========================================================================
            var heroDeck = new VisualElement { name = "party_hero_deck" };
            heroDeck.AddToClassList("pd-party-hero-deck");

            var stageCol = new VisualElement { name = "party_stage_column" };
            stageCol.AddToClassList("pd-party-stage-col");

            // Barra superior enxuta e imponente (os 4 cards de formação ficam na Central Holotática abaixo!)
            var topBar = new VisualElement { name = "party_formation_topbar" };
            topBar.AddToClassList("pd-party-topbar");
            CosmicOrnateUi.Frame(topBar, CosmicOrnateStyle.Bar);

            var topLeft = new VisualElement();
            topLeft.AddToClassList("pd-party-topbar-left");
            var gem = new CosmicGemElement(true) { pickingMode = PickingMode.Ignore };
            gem.AddToClassList("pd-party-title-gem");
            var titleLbl = new Label("FORMAÇÃO DO GRUPO 3D") { pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("pd-party-topbar-title");
            var powerPill = new VisualElement { name = "party_squad_power_pill" };
            powerPill.AddToClassList("pd-party-power-pill");
            CosmicOrnateUi.Frame(powerPill, CosmicOrnateStyle.Pill);
            _partySquadPowerLabel = new Label("") { name = "party_squad_power_label" };
            _partySquadPowerLabel.AddToClassList("pd-party-power-text");
            powerPill.Add(_partySquadPowerLabel);
            topLeft.Add(gem);
            topLeft.Add(titleLbl);
            topLeft.Add(powerPill);
            topBar.Add(topLeft);

            var topRight = new VisualElement();
            topRight.AddToClassList("pd-party-topbar-right");
            _partyActiveFormationPillBtn = new Button(() => ScrollPartyPageTo(_partyTacticsSection))
            {
                name = "btn_party_active_formation_pill",
                text = "✦ CUNHA DE VANGUARDA"
            };
            _partyActiveFormationPillBtn.AddToClassList("pd-party-active-form-pill");
            CosmicOrnateUi.DressButton(_partyActiveFormationPillBtn, CosmicOrnateStyle.Pill, new Color(1f, 0.95f, 0.77f), 11f, 1f);
            _partyActiveFormationPillBtn.tooltip = "Clique para rolar até o Mapa Tático de Formações, Vantagens e Desvantagens.";
            topRight.Add(_partyActiveFormationPillBtn);

            var jumpReserveBtn = new Button(() => ScrollPartyPageTo(_partyReserveSection))
            {
                name = "btn_party_jump_reserve",
                text = "▼ RESERVA"
            };
            jumpReserveBtn.AddToClassList("pd-party-scroll-jump-btn");
            CosmicOrnateUi.DressButton(jumpReserveBtn, CosmicOrnateStyle.Button, new Color(0.76f, 0.94f, 1f), 10.5f);
            jumpReserveBtn.tooltip = "Rolar para o elenco em Reserva abaixo.";
            topRight.Add(jumpReserveBtn);

            topBar.Add(topRight);
            stageCol.Add(topBar);

            // Viewport 3D GIGANTE com fundo observatório + RenderTexture 3D transparente + placas flutuantes
            _partyStageViewport = new VisualElement { name = "party_formation_3d_viewport" };
            _partyStageViewport.AddToClassList("pd-party-stage-viewport");
            _partyStageAppliedHeight = 0f;

            var bgLayer = new VisualElement { name = "party_formation_bg_art", pickingMode = PickingMode.Ignore };
            bgLayer.AddToClassList("pd-party-stage-bg");
            var bgTex = Resources.Load<Texture2D>(PartyStageBackdropResource);
            if (bgTex != null) bgLayer.style.backgroundImage = new StyleBackground(bgTex);
            _partyStageViewport.Add(bgLayer);

            var vignette = new VisualElement { pickingMode = PickingMode.Ignore };
            vignette.AddToClassList("pd-party-stage-vignette");
            _partyStageViewport.Add(vignette);

            _partyFormation3DImage = new Image
            {
                name = "party_formation_3d_rt",
                image = stage.StageTexture,
                // O RT acompanha o aspecto do viewport; ScaleAndCrop garante que NUNCA estica o personagem (nem no 1º frame).
                scaleMode = ScaleMode.ScaleAndCrop,
                pickingMode = PickingMode.Ignore
            };
            _partyFormation3DImage.AddToClassList("pd-party-stage-rt");
            _partyStageViewport.Add(_partyFormation3DImage);

            // Interação direta sobre o 3D: clique escolhe o personagem 3D, arrastar gira a câmera, scroll (com Shift ou direto) dá zoom
            _partyStagePointerDown = false;
            _partyStageDragging = false;
            _partyStageViewport.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                _partyStagePointerDown = true;
                _partyStageDragging = false;
                _partyStageDownPos = evt.localPosition;
                _partyStageLastDragX = evt.localPosition.x;
                _partyStageViewport.CapturePointer(evt.pointerId);
            });
            _partyStageViewport.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!_partyStagePointerDown) return;
                float totalDist = Vector2.Distance(_partyStageDownPos, (Vector2)evt.localPosition);
                if (!_partyStageDragging && totalDist >= 7f)
                    _partyStageDragging = true;
                if (_partyStageDragging)
                {
                    float dx = evt.localPosition.x - _partyStageLastDragX;
                    _partyStageLastDragX = evt.localPosition.x;
                    _partyFormationStage?.OrbitHorizontal(dx * 0.28f);
                }
            });
            _partyStageViewport.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!_partyStagePointerDown) return;
                bool wasDrag = _partyStageDragging;
                _partyStagePointerDown = false;
                _partyStageDragging = false;
                if (_partyStageViewport.HasPointerCapture(evt.pointerId))
                    _partyStageViewport.ReleasePointer(evt.pointerId);

                if (!wasDrag)
                    HandleParty3DViewportClick(evt.localPosition);
            });
            _partyStageViewport.RegisterCallback<WheelEvent>(evt =>
            {
                // Com CTRL/ALT dá zoom no palco 3D; scroll livre rola a página naturalmente para o Mapa de Formações e Reserva!
                if (evt.ctrlKey || evt.altKey)
                {
                    _partyFormationStage?.ZoomCamera(evt.delta.y);
                    evt.StopPropagation();
                }
            });
            _partyStageViewport.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                SyncPartyStageTextureToViewport(evt.newRect.width, evt.newRect.height);
                RepositionPartyFloatingNameplates();
            });

            _partyNameplatesLayer = new VisualElement { name = "party_formation_nameplates_layer", pickingMode = PickingMode.Ignore };
            _partyNameplatesLayer.AddToClassList("pd-party-nameplates-layer");
            _partyStageViewport.Add(_partyNameplatesLayer);

            var hintBar = new VisualElement { pickingMode = PickingMode.Ignore };
            hintBar.AddToClassList("pd-party-stage-hint-bar");
            _partyFormationSubtitleLabel = new Label("✦ CLIQUE NO PERSONAGEM 3D · ARRASTE P/ GIRAR · ROLE P/ BAIXO P/ MAPA DE FORMAÇÃO E RESERVA")
            {
                name = "party_formation_hint_label",
                pickingMode = PickingMode.Ignore
            };
            _partyFormationSubtitleLabel.AddToClassList("pd-party-stage-hint");

            var camBtns = new VisualElement();
            camBtns.style.flexDirection = FlexDirection.Row;
            camBtns.style.alignItems = Align.Center;

            var zoomInBtn = new Button(() => { _partyFormationStage?.ZoomCamera(-3f); RepositionPartyFloatingNameplates(); })
            {
                name = "party_cam_zoom_in_btn",
                text = "+"
            };
            zoomInBtn.AddToClassList("pd-party-cam-reset-btn");
            zoomInBtn.style.marginRight = 4;
            zoomInBtn.tooltip = "Aproximar câmera 3D";

            var zoomOutBtn = new Button(() => { _partyFormationStage?.ZoomCamera(3f); RepositionPartyFloatingNameplates(); })
            {
                name = "party_cam_zoom_out_btn",
                text = "−"
            };
            zoomOutBtn.AddToClassList("pd-party-cam-reset-btn");
            zoomOutBtn.style.marginRight = 6;
            zoomOutBtn.tooltip = "Afastar câmera 3D";

            var resetCamBtn = new Button(() =>
            {
                _partyFormationStage?.ResetCamera();
                RepositionPartyFloatingNameplates();
            })
            {
                name = "party_cam_reset_btn",
                text = "CENTRALIZAR CÂMERA"
            };
            resetCamBtn.AddToClassList("pd-party-cam-reset-btn");
            camBtns.Add(zoomInBtn);
            camBtns.Add(zoomOutBtn);
            camBtns.Add(resetCamBtn);

            hintBar.Add(_partyFormationSubtitleLabel);
            hintBar.Add(camBtns);
            _partyStageViewport.Add(hintBar);

            stageCol.Add(_partyStageViewport);
            heroDeck.Add(stageCol);

            // Coluna Direita: Inspetor Tático AAA do Personagem Selecionado & Gestão da IA
            _partyInspectorCol = new VisualElement { name = "party_character_inspector_panel" };
            _partyInspectorCol.AddToClassList("pd-party-inspector-col");

            var frameArt = new VisualElement { name = "party_inspector_frame_art", pickingMode = PickingMode.Ignore };
            frameArt.AddToClassList("pd-party-inspector-frame");
            var frameTex = Resources.Load<Texture2D>(PartyInspectorFrameResource);
            if (frameTex != null) frameArt.style.backgroundImage = new StyleBackground(frameTex);
            _partyInspectorCol.Add(frameArt);

            var inspectorScroll = new ScrollView(ScrollViewMode.Vertical) { name = "party_inspector_scroll" };
            inspectorScroll.AddToClassList("pd-party-inspector-scroll");
            inspectorScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            inspectorScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _partyInspectorScrollHost = inspectorScroll.contentContainer;
            _partyInspectorCol.Add(inspectorScroll);

            heroDeck.Add(_partyInspectorCol);
            pageContent.Add(heroDeck);

            // =========================================================================
            // SEÇÃO 2 (ROLAR PARA BAIXO): CENTRAL TÁTICA DE FORMAÇÕES + MAPA + PRÓS/CONTRAS
            // =========================================================================
            _partyTacticsSection = new VisualElement { name = "party_formation_tactical_section" };
            _partyTacticsSection.AddToClassList("pd-party-tactics-section");

            var tacticsHdr = new VisualElement();
            tacticsHdr.AddToClassList("pd-party-banner-hdr");
            var tLeft = new VisualElement();
            tLeft.AddToClassList("pd-party-banner-hdr-left");
            var tGem = new VisualElement { pickingMode = PickingMode.Ignore };
            tGem.AddToClassList("pd-party-title-gem");
            var tTitle = new Label("CENTRAL TÁTICA DE FORMAÇÕES — MAPA DE POSICIONAMENTO, VANTAGENS & DESVANTAGENS");
            tTitle.AddToClassList("pd-party-banner-title");
            tLeft.Add(tGem);
            tLeft.Add(tTitle);
            var tBadge = new Label("✦ BÔNUS ATIVOS EM COMBATE");
            tBadge.AddToClassList("pd-party-banner-tag");
            tacticsHdr.Add(tLeft);
            tacticsHdr.Add(tBadge);
            _partyTacticsSection.Add(tacticsHdr);

            _partyFormCardsRow = new VisualElement { name = "party_formation_presets_bar" };
            _partyFormCardsRow.AddToClassList("pd-party-form-cards-row");
            _partyTacticsSection.Add(_partyFormCardsRow);

            _partyHolomapHost = new VisualElement { name = "party_formation_holomap_host" };
            _partyTacticsSection.Add(_partyHolomapHost);

            pageContent.Add(_partyTacticsSection);

            // =========================================================================
            // SEÇÃO 3 (ROLAR MAIS PARA BAIXO): ELENCO EM RESERVA
            // =========================================================================
            _partyReserveSection = new VisualElement { name = "party_reserve_section" };
            _partyReserveSection.AddToClassList("pd-party-reserve-section");

            var resHdr = new VisualElement();
            resHdr.AddToClassList("pd-party-banner-hdr");
            var rLeft = new VisualElement();
            rLeft.AddToClassList("pd-party-banner-hdr-left");
            var rGem = new VisualElement { pickingMode = PickingMode.Ignore };
            rGem.AddToClassList("pd-party-title-gem");
            var rTitle = new Label("ELENCO EM RESERVA — BANCO TÁTICO DE HERÓIS");
            rTitle.AddToClassList("pd-party-banner-title");
            rLeft.Add(rGem);
            rLeft.Add(rTitle);
            _partyReserveCountTag = new Label("0 EM RESERVA") { name = "party_reserve_count_tag" };
            _partyReserveCountTag.AddToClassList("pd-party-banner-tag");
            resHdr.Add(rLeft);
            resHdr.Add(_partyReserveCountTag);
            _partyReserveSection.Add(resHdr);

            var resDesc = new Label("Aliados na Reserva saem imediatamente do palco 3D e do campo de batalha, mantendo todo equipamento e progresso. Clique em ATIVAR para devolvê-los à formação ou clique no cartão para inspecionar.");
            resDesc.AddToClassList("pd-party-reserve-desc");
            _partyReserveSection.Add(resDesc);

            _partyReserveRowHost = new VisualElement { name = "party_reserve_row_host" };
            _partyReserveRowHost.AddToClassList("pd-party-reserve-grid");
            _partyReserveSection.Add(_partyReserveRowHost);

            pageContent.Add(_partyReserveSection);

            _partyPageScroll.Add(pageContent);
            root.Add(_partyPageScroll);
            container.Add(root);

            RefreshPartyManagementUI();
        }

        private void ScrollPartyPageTo(VisualElement target)
        {
            if (_partyPageScroll == null || target == null) return;
            _partyPageScroll.ScrollTo(target);
        }

        private void HandleParty3DViewportClick(Vector2 localPos)
        {
            if (_partyStageViewport == null || _partyFormationStage == null) return;
            Rect r = _partyStageViewport.layout;
            if (r.width < 2f || r.height < 2f) return;

            float u = Mathf.Clamp01(localPos.x / r.width);
            float v = Mathf.Clamp01(localPos.y / r.height);
            int slot = _partyFormationStage.PickSlotAtNormalizedViewport(u, v, out string unitId);
            if (slot < 0) return;

            if (!string.IsNullOrEmpty(unitId))
            {
                SelectPartyFormationMember(slot, unitId);
            }
            else
            {
                _feedback?.ShowToast(
                    $"Espaço {slot + 1} livre na formação — role para baixo até a Reserva para ativar um aliado aqui.",
                    CombatFeedbackStyle.AchievementToast,
                    2.2f);
            }
        }

        /// <summary>
        /// Seleciona diretamente um personagem da formação 3D (via clique no modelo 3D, placa flutuante, pin do mapa ou reserva),
        /// atualiza a seleção global da ficha e sincroniza o Inspetor Tático e o Console de IA daquele personagem.
        /// </summary>
        public bool SelectPartyFormationMember(int slotIndex, string unitId)
        {
            var session = ResolveSession();
            session?.SanitizePartyAndReserveRoster();
            var target = session != null ? session.FindRosterUnit(unitId) : null;
            if (target == null && slotIndex >= 0)
            {
                var active = ResolveActivePartyList(session);
                if (slotIndex < active.Count) target = active[slotIndex];
            }
            if (target == null) return false;

            if (_unit != null && _unit.HasPendingAttributeDraft && !ReferenceEquals(_unit, target))
                RevertPendingAttributeDraft(silent: true);

            _unit = target;
            _selectedSkillId = "";
            _inspectingProfessionClassId = "";
            _heroStagePreviewingOtherClass = false;

            if (slotIndex >= 0 && _partyFormationStage != null)
                _partyFormationStage.SetSelectedSlot(slotIndex, triggerReaction: true);

            SyncHeroStageToCurrentUnit();
            RefreshHeroInfo();
            RefreshPartyRosterSwitcherBar();
            RefreshPartyManagementUI();
            return true;
        }

        private void SelectPartyFormationPreset(PartyFormationKind kind)
        {
            var session = ResolveSession();
            session?.SetPartyFormation(kind);
            _partyFormationStage?.SetFormation(kind);
            var profile = PartyFormationLayoutRules.GetTacticalProfile(kind);
            _feedback?.ShowToast($"Formação alterada: {profile.TitlePt} ({profile.ShortSummaryPt})", CombatFeedbackStyle.AchievementToast, 2.4f);
            RefreshPartyManagementUI();
        }

        private void RefreshPartyManagementUI()
        {
            var session = ResolveSession();
            session?.SanitizePartyAndReserveRoster();
            var activeSquad = ResolveActivePartyList(session);
            PartyFormationKind formation = session != null
                ? session.ActivePartyFormation
                : (_partyFormationStage != null ? _partyFormationStage.ActiveFormation : PartyFormationKind.VanguardWedge);
            var formProfile = PartyFormationLayoutRules.GetTacticalProfile(formation);

            // Garante que _unit nunca fique órfão
            if (_unit == null || (session != null && session.FindRosterUnit(_unit.UnitId) == null))
            {
                if (activeSquad.Count > 0) _unit = activeSquad[0];
            }

            // 1) Atualiza cabeçalho do palco 3D
            int totalPower = 0;
            for (int i = 0; i < activeSquad.Count; i++)
                if (activeSquad[i] != null) totalPower += CombatPowerCalculator.Compute(activeSquad[i]);

            if (_partySquadPowerLabel != null)
                _partySquadPowerLabel.text = $"{activeSquad.Count}/{GameSession.MaxActivePartySize} ATIVOS  ·  PODER TOTAL {totalPower}";

            if (_partyActiveFormationPillBtn != null)
                CosmicOrnateUi.SetButtonText(_partyActiveFormationPillBtn, $"✦ {formProfile.TitlePt.ToUpperInvariant()}  ▼");

            if (_partyFormationSubtitleLabel != null)
                _partyFormationSubtitleLabel.text = $"✦ {formProfile.TitlePt.ToUpperInvariant()} ({formProfile.ShortSummaryPt}) · ARRASTE P/ GIRAR · ROLE P/ MAPA & RESERVA";

            // 2) Sincroniza o palco 3D (personagens em Reserva somem imediatamente daqui!) e placas flutuantes
            if (_partyFormationStage != null)
            {
                bool isFemale = session != null && session.Journey != null && session.Journey.HeroIsFemale;
                _partyFormationStage.SyncSquad(activeSquad, formation, _unit != null ? _unit.UnitId : string.Empty, isFemale, session?.Avatar);
            }
            RebuildPartyFloatingNameplates(session, activeSquad, formation);

            // 3) Atualiza Central Tática de Formações (4 cards + Mapa Holotático + Vantagens & Desvantagens)
            RebuildPartyFormationTacticsSection(session, activeSquad, formation);

            // 4) Atualiza Elenco em Reserva abaixo
            RebuildPartyReserveRow(session);

            // 5) Atualiza Inspetor Tático & Console de IA à direita
            RebuildPartyInspectorPanel(session, activeSquad);
        }

        // =========================================================================
        // CENTRAL TÁTICA DE FORMAÇÕES (4 CARDS + MAPA VISUAL + VANTAGENS/DESVANTAGENS)
        // =========================================================================
        private void RebuildPartyFormationTacticsSection(GameSession session, List<CombatUnitState> activeSquad, PartyFormationKind activeFormation)
        {
            if (_partyFormCardsRow == null || _partyHolomapHost == null) return;
            _partyFormCardsRow.Clear();
            _partyHolomapHost.Clear();
            _partyFormationButtons.Clear();

            PartyFormationKind[] allForms =
            {
                PartyFormationKind.VanguardWedge,
                PartyFormationKind.CrescentArc,
                PartyFormationKind.PhalanxLine,
                PartyFormationKind.StarDiamond
            };

            // 1) 4 Cards Selecionáveis de Formação com miniatura do mapa oficial
            for (int i = 0; i < allForms.Length; i++)
            {
                var capturedForm = allForms[i];
                var prof = PartyFormationLayoutRules.GetTacticalProfile(capturedForm);
                bool isSelected = capturedForm == activeFormation;

                var cardBtn = new Button(() => SelectPartyFormationPreset(capturedForm))
                {
                    name = $"btn_party_formation_{capturedForm}",
                    text = ""
                };
                cardBtn.AddToClassList("pd-party-form-card");
                if (isSelected) cardBtn.AddToClassList("pd-party-form-card--active");

                var thumb = new VisualElement { pickingMode = PickingMode.Ignore };
                thumb.AddToClassList("pd-party-form-thumb");
                var mapTex = Resources.Load<Texture2D>(prof.MapTextureResource);
                if (mapTex != null) thumb.style.backgroundImage = new StyleBackground(mapTex);
                if (isSelected)
                {
                    var ribbon = new Label("★ FORMAÇÃO ATIVA") { pickingMode = PickingMode.Ignore };
                    ribbon.AddToClassList("pd-party-form-active-ribbon");
                    thumb.Add(ribbon);
                }
                cardBtn.Add(thumb);

                var archLbl = new Label(prof.ArchetypeBadgePt) { pickingMode = PickingMode.Ignore };
                archLbl.AddToClassList("pd-party-form-card-arch");
                cardBtn.Add(archLbl);

                var titleLbl = new Label(isSelected ? $"✦ {prof.TitlePt}" : prof.TitlePt) { pickingMode = PickingMode.Ignore };
                titleLbl.AddToClassList("pd-party-form-card-title");
                cardBtn.Add(titleLbl);

                var sumLbl = new Label(prof.ShortSummaryPt) { pickingMode = PickingMode.Ignore };
                sumLbl.AddToClassList("pd-party-form-card-summary");
                cardBtn.Add(sumLbl);

                _partyFormCardsRow.Add(cardBtn);
                _partyFormationButtons[capturedForm] = cardBtn;
            }

            // 2) Painel Holotático Grande + Vantagens & Desvantagens da Formação Selecionada
            var activeProf = PartyFormationLayoutRules.GetTacticalProfile(activeFormation);
            var layout = new VisualElement { name = "party_holomap_layout" };
            layout.AddToClassList("pd-party-holomap-layout");

            // Mapa visual à esquerda com 5 pins dinâmicos sobre os pads
            var mapStage = new VisualElement { name = "party_formation_map_stage" };
            mapStage.AddToClassList("pd-party-holomap-stage");

            var mapArt = new VisualElement { name = "party_formation_map_art", pickingMode = PickingMode.Ignore };
            mapArt.AddToClassList("pd-party-holomap-art");
            var activeMapTex = Resources.Load<Texture2D>(activeProf.MapTextureResource);
            if (activeMapTex != null) mapArt.style.backgroundImage = new StyleBackground(activeMapTex);
            mapStage.Add(mapArt);

            var scrim = new VisualElement { pickingMode = PickingMode.Ignore };
            scrim.AddToClassList("pd-party-holomap-scrim");
            mapStage.Add(scrim);

            var frontRow = new VisualElement { pickingMode = PickingMode.Ignore };
            frontRow.AddToClassList("pd-party-holomap-front-banner");
            var frontTag = new Label("▲ FRENTE DE COMBATE · ZONA HOSTIL ▲") { pickingMode = PickingMode.Ignore };
            frontTag.AddToClassList("pd-party-front-tag");
            var mapNameTag = new Label($"✦ {activeProf.TitlePt.ToUpperInvariant()} · {activeProf.ArchetypeBadgePt}") { pickingMode = PickingMode.Ignore };
            mapNameTag.AddToClassList("pd-party-map-name-tag");
            frontRow.Add(frontTag);
            frontRow.Add(mapNameTag);
            mapStage.Add(frontRow);

            // 5 Pins sobre os pads reais da formação (mostra quem está em cada posição + clicável!)
            for (int i = 0; i < PartyFormationLayoutRules.MaxFormationSlots; i++)
            {
                var pose = PartyFormationLayoutRules.GetSlotPose(activeFormation, i);
                CombatUnitState occupant = i < activeSquad.Count ? activeSquad[i] : null;
                bool isLeader = i == 0;
                bool isSelectedUnit = occupant != null && _unit != null
                    && (ReferenceEquals(occupant, _unit) || string.Equals(occupant.UnitId, _unit.UnitId, StringComparison.OrdinalIgnoreCase));

                float nx = activeProf.SlotMapX != null && i < activeProf.SlotMapX.Length ? activeProf.SlotMapX[i] : 0.5f;
                float ny = activeProf.SlotMapY != null && i < activeProf.SlotMapY.Length ? activeProf.SlotMapY[i] : 0.5f;

                var pin = new VisualElement { name = $"party_map_pin_{i}" };
                pin.AddToClassList("pd-party-map-pin");
                if (isLeader && occupant != null) pin.AddToClassList("pd-party-map-pin--leader");
                else if (occupant == null) pin.AddToClassList("pd-party-map-pin--empty");
                if (isSelectedUnit) pin.AddToClassList("pd-party-map-pin--selected");

                pin.style.left = Length.Percent(Mathf.Clamp(nx * 100f - 10.5f, 2f, 78f));
                pin.style.top = Length.Percent(Mathf.Clamp(ny * 100f - 6.5f, 14f, 84f));

                var numLbl = new Label(isLeader ? "★" : (i + 1).ToString()) { pickingMode = PickingMode.Ignore };
                numLbl.AddToClassList("pd-party-map-pin-num");
                pin.Add(numLbl);

                var pinMeta = new VisualElement { pickingMode = PickingMode.Ignore };
                pinMeta.AddToClassList("pd-party-map-pin-meta");
                var pName = new Label(occupant != null ? occupant.Name : $"Vaga {i + 1} livre") { pickingMode = PickingMode.Ignore };
                pName.AddToClassList("pd-party-map-pin-name");
                var pRole = new Label(pose.SlotLabelPt) { pickingMode = PickingMode.Ignore };
                pRole.AddToClassList("pd-party-map-pin-role");
                pinMeta.Add(pName);
                pinMeta.Add(pRole);
                pin.Add(pinMeta);

                int capturedSlot = i;
                string capturedId = occupant != null ? occupant.UnitId : string.Empty;
                pin.RegisterCallback<ClickEvent>(_ =>
                {
                    if (!string.IsNullOrEmpty(capturedId))
                        SelectPartyFormationMember(capturedSlot, capturedId);
                    else
                        ScrollPartyPageTo(_partyReserveSection);
                });

                mapStage.Add(pin);
            }

            layout.Add(mapStage);

            // Direita: Vantagens, Desvantagens & Ideal Para
            var brief = new VisualElement { name = "party_formation_tactics_brief" };
            brief.AddToClassList("pd-party-tactics-brief");

            var head = new VisualElement();
            head.AddToClassList("pd-party-brief-head");
            var bTitle = new Label($"✦ {activeProf.TitlePt.ToUpperInvariant()}") { name = "party_formation_brief_title" };
            bTitle.AddToClassList("pd-party-brief-title");
            var bTag = new Label(activeProf.TaglinePt);
            bTag.AddToClassList("pd-party-brief-tagline");
            head.Add(bTitle);
            head.Add(bTag);
            brief.Add(head);

            // Bloco VANTAGENS
            var prosBox = new VisualElement { name = "party_formation_advantages_box" };
            prosBox.AddToClassList("pd-party-pros-box");
            var prosHdr = new Label("▲ VANTAGENS TÁTICAS");
            prosHdr.AddToClassList("pd-party-pros-hdr");
            prosBox.Add(prosHdr);
            if (activeProf.AdvantagesPt != null)
            {
                for (int i = 0; i < activeProf.AdvantagesPt.Length; i++)
                {
                    var item = new Label($"▲  {activeProf.AdvantagesPt[i]}");
                    item.AddToClassList("pd-party-pros-item");
                    prosBox.Add(item);
                }
            }
            brief.Add(prosBox);

            // Bloco DESVANTAGENS
            var consBox = new VisualElement { name = "party_formation_disadvantages_box" };
            consBox.AddToClassList("pd-party-cons-box");
            var consHdr = new Label("▼ DESVANTAGENS & VULNERABILIDADES");
            consHdr.AddToClassList("pd-party-cons-hdr");
            consBox.Add(consHdr);
            if (activeProf.DisadvantagesPt != null)
            {
                for (int i = 0; i < activeProf.DisadvantagesPt.Length; i++)
                {
                    var item = new Label($"▼  {activeProf.DisadvantagesPt[i]}");
                    item.AddToClassList("pd-party-cons-item");
                    consBox.Add(item);
                }
            }
            brief.Add(consBox);

            // Ideal Para
            var idealBox = new VisualElement { name = "party_formation_ideal_box" };
            idealBox.AddToClassList("pd-party-ideal-box");
            var idealLbl = new Label($"❖ IDEAL PARA: {activeProf.IdealForPt}");
            idealLbl.AddToClassList("pd-party-ideal-lbl");
            idealBox.Add(idealLbl);
            brief.Add(idealBox);

            layout.Add(brief);
            _partyHolomapHost.Add(layout);
        }

        // =========================================================================
        // PLACAS FLUTUANTES NO PALCO 3D
        // =========================================================================
        private void RebuildPartyFloatingNameplates(GameSession session, List<CombatUnitState> activeSquad, PartyFormationKind formation)
        {
            if (_partyNameplatesLayer == null) return;
            _partyNameplatesLayer.Clear();

            for (int i = 0; i < PartyFormationLayoutRules.MaxFormationSlots; i++)
            {
                var pose = PartyFormationLayoutRules.GetSlotPose(formation, i);
                CombatUnitState u = i < activeSquad.Count ? activeSquad[i] : null;
                int capturedSlot = i;

                if (u == null)
                {
                    var emptyPlate = new VisualElement { name = $"party_slot_plate_{i}" };
                    emptyPlate.AddToClassList("pd-party-float-plate");
                    emptyPlate.AddToClassList("pd-party-float-plate--empty");
                    var lbl = new Label($"VAGA {i + 1} · {pose.SlotLabelPt}") { pickingMode = PickingMode.Ignore };
                    lbl.style.fontSize = 10f;
                    lbl.style.color = new Color(0.64f, 0.82f, 0.96f, 0.82f);
                    emptyPlate.Add(lbl);
                    emptyPlate.RegisterCallback<ClickEvent>(_ =>
                    {
                        _feedback?.ShowToast(
                            $"Vaga {capturedSlot + 1} ({pose.SlotLabelPt}) aberta — ative um aliado na Reserva abaixo.",
                            CombatFeedbackStyle.AchievementToast,
                            2.2f);
                        ScrollPartyPageTo(_partyReserveSection);
                    });
                    _partyNameplatesLayer.Add(emptyPlate);
                    _partySlotPlates[i] = emptyPlate;
                    continue;
                }

                bool isSelected = _unit != null && (ReferenceEquals(u, _unit) || string.Equals(u.UnitId, _unit.UnitId, StringComparison.OrdinalIgnoreCase));
                bool isLeader = i == 0;
                string capturedId = u.UnitId;

                var plate = new VisualElement { name = $"party_slot_plate_{i}" };
                plate.AddToClassList("pd-party-float-plate");
                if (isSelected) plate.AddToClassList("pd-party-float-plate--selected");

                var top = new VisualElement { pickingMode = PickingMode.Ignore };
                top.AddToClassList("pd-party-plate-top");
                var nameLbl = new Label(isLeader ? $"★ {u.Name}" : u.Name) { pickingMode = PickingMode.Ignore };
                nameLbl.AddToClassList("pd-party-plate-name");
                top.Add(nameLbl);

                string badgeTxt = isLeader
                    ? "LÍDER"
                    : PartnerAiLabels.ModeShort(session != null ? session.GetPartnerAiSettings(u.UnitId).Mode : PartnerAiMode.Aggressive);
                var badge = new Label(badgeTxt) { name = $"party_slot_ai_badge_{i}", pickingMode = PickingMode.Ignore };
                badge.AddToClassList("pd-party-plate-badge");
                if (isLeader) badge.AddToClassList("pd-party-plate-badge--leader");
                top.Add(badge);
                plate.Add(top);

                var sub = new Label($"Nv.{u.Level} · {pose.SlotLabelPt}") { pickingMode = PickingMode.Ignore };
                sub.AddToClassList("pd-party-plate-sub");
                plate.Add(sub);

                float hpFrac = u.MaxHp > 0 ? Mathf.Clamp01((float)u.CurrentHp / u.MaxHp) : 1f;
                var hpBar = new VisualElement { pickingMode = PickingMode.Ignore };
                hpBar.AddToClassList("pd-party-mini-bar");
                var hpFill = new VisualElement { pickingMode = PickingMode.Ignore };
                hpFill.AddToClassList("pd-party-mini-hp-fill");
                hpFill.style.width = Length.Percent(hpFrac * 100f);
                hpBar.Add(hpFill);
                plate.Add(hpBar);

                float mpFrac = u.MaxMp > 0 ? Mathf.Clamp01((float)u.CurrentMp / u.MaxMp) : 1f;
                var mpBar = new VisualElement { pickingMode = PickingMode.Ignore };
                mpBar.AddToClassList("pd-party-mini-bar");
                var mpFill = new VisualElement { pickingMode = PickingMode.Ignore };
                mpFill.AddToClassList("pd-party-mini-mp-fill");
                mpFill.style.width = Length.Percent(mpFrac * 100f);
                mpBar.Add(mpFill);
                plate.Add(mpBar);

                plate.RegisterCallback<ClickEvent>(evt =>
                {
                    evt.StopPropagation();
                    SelectPartyFormationMember(capturedSlot, capturedId);
                });

                _partyNameplatesLayer.Add(plate);
                _partySlotPlates[i] = plate;
            }

            RepositionPartyFloatingNameplates();
        }

        private void RepositionPartyFloatingNameplates()
        {
            if (_partyStageViewport == null || _partyFormationStage == null) return;
            Rect r = _partyStageViewport.layout;
            float w = r.width > 10f ? r.width : 1140f;
            float h = r.height > 10f ? r.height : PartyStageMinHeightPx;

            for (int i = 0; i < _partySlotPlates.Length; i++)
            {
                var plate = _partySlotPlates[i];
                if (plate == null) continue;
                if (!_partyFormationStage.TryGetSlotScreenAnchors(i, out Vector2 headUv, out Vector2 feetUv))
                {
                    plate.style.display = DisplayStyle.None;
                    continue;
                }
                plate.style.display = DisplayStyle.Flex;
                bool occupied = _partyFormationStage.IsSlotOccupied(i);
                // Placas encolhem em viewports estreitos para as 5 vagas não se sobreporem.
                float plateW = occupied ? Mathf.Clamp(w / 6.2f, 132f, 184f) : Mathf.Clamp(w / 7.5f, 100f, 138f);
                plate.style.width = plateW;
                float plateH = occupied ? 60f : 26f;
                float anchorX = occupied ? headUv.x * w : feetUv.x * w;
                float anchorY = occupied ? (headUv.y * h - plateH - 10f) : (feetUv.y * h - plateH * 0.5f);
                float px = Mathf.Clamp(anchorX - plateW * 0.5f, 8f, Mathf.Max(8f, w - plateW - 8f));
                float py = Mathf.Clamp(anchorY, 8f, Mathf.Max(8f, h - plateH - 46f));
                plate.style.left = px;
                plate.style.top = py;
            }
        }

        // =========================================================================
        // SEÇÃO 3: ELENCO EM RESERVA (GRADE DE CARDS AAA ABAIXO DA DOBRA)
        // =========================================================================
        private void RebuildPartyReserveRow(GameSession session)
        {
            if (_partyReserveRowHost == null) return;
            _partyReserveRowHost.Clear();

            session?.SanitizePartyAndReserveRoster();
            var reserve = session != null ? session.ReserveSquad : null;
            int activeCount = session != null && session.PlayerSquad != null ? session.PlayerSquad.Count : 1;
            int freeSlots = Mathf.Max(0, GameSession.MaxActivePartySize - activeCount);
            int reserveCount = reserve != null ? reserve.Count : 0;

            if (_partyReserveCountTag != null)
                _partyReserveCountTag.text = $"{reserveCount} EM RESERVA  ·  {freeSlots} VAGAS LIVRES";

            if (reserve == null || reserveCount == 0)
            {
                var emptyBox = new VisualElement { name = "party_reserve_empty_box" };
                emptyBox.AddToClassList("pd-party-reserve-empty");
                var emptyLbl = new Label("Nenhum herói em Reserva no momento. Aliados retirados da formação 3D ou novos heróis recrutados além das 5 vagas ativas aparecerão organizados aqui.");
                emptyLbl.AddToClassList("pd-party-reserve-empty-lbl");
                emptyBox.Add(emptyLbl);
                _partyReserveRowHost.Add(emptyBox);
                return;
            }

            bool isFemale = session != null && session.Journey != null && session.Journey.HeroIsFemale;

            for (int i = 0; i < reserve.Count; i++)
            {
                var u = reserve[i];
                if (u == null) continue;
                var captured = u;
                bool isSelected = _unit != null && (ReferenceEquals(u, _unit) || string.Equals(u.UnitId, _unit.UnitId, StringComparison.OrdinalIgnoreCase));

                var card = new VisualElement { name = $"party_reserve_card_{u.UnitId}" };
                card.AddToClassList("pd-party-reserve-card");
                if (isSelected) card.AddToClassList("pd-party-reserve-card--selected");

                var port = new VisualElement { pickingMode = PickingMode.Ignore };
                port.AddToClassList("pd-party-reserve-portrait");
                var pTex = ResolvePartyPortraitTexture(session, u, isLeader: false, isFemale: isFemale);
                if (pTex != null) port.style.backgroundImage = new StyleBackground(pTex);
                card.Add(port);

                var info = new VisualElement { pickingMode = PickingMode.Ignore };
                info.AddToClassList("pd-party-reserve-info");
                var nLbl = new Label($"{u.Name} · Nv.{u.Level}") { pickingMode = PickingMode.Ignore };
                nLbl.AddToClassList("pd-party-reserve-name");
                var rLbl = new Label($"EM RESERVA · Poder {CombatPowerCalculator.Compute(u)}") { pickingMode = PickingMode.Ignore };
                rLbl.AddToClassList("pd-party-reserve-sub");
                info.Add(nLbl);
                info.Add(rLbl);

                float hpFrac = u.MaxHp > 0 ? Mathf.Clamp01((float)u.CurrentHp / u.MaxHp) : 1f;
                var hpBar = new VisualElement { pickingMode = PickingMode.Ignore };
                hpBar.AddToClassList("pd-party-mini-bar");
                var hpFill = new VisualElement { pickingMode = PickingMode.Ignore };
                hpFill.AddToClassList("pd-party-mini-hp-fill");
                hpFill.style.width = Length.Percent(hpFrac * 100f);
                hpBar.Add(hpFill);
                info.Add(hpBar);
                card.Add(info);

                var actBtn = new Button(() =>
                {
                    var res = session.SetUnitActiveInParty(captured.UnitId, true);
                    if (!string.IsNullOrEmpty(res.Message))
                        _feedback?.ShowToast(res.Message, res.Ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.4f);
                    if (res.Ok)
                    {
                        _unit = captured;
                        SyncHeroStageToCurrentUnit();
                    }
                    RefreshPartyRosterSwitcherBar();
                    RefreshPartyManagementUI();
                })
                {
                    name = $"btn_activate_reserve_{u.UnitId}",
                    text = "+ ATIVAR"
                };
                actBtn.AddToClassList("pd-party-action-btn");
                actBtn.AddToClassList("pd-party-action-btn--activate");
                actBtn.style.flexGrow = 0;
                actBtn.style.height = 30;
                actBtn.style.marginBottom = 0;
                actBtn.style.marginRight = 0;
                actBtn.style.flexShrink = 0;
                card.Add(actBtn);

                card.RegisterCallback<ClickEvent>(evt =>
                {
                    if (evt.target == actBtn) return;
                    SelectPartyFormationMember(-1, captured.UnitId);
                });

                _partyReserveRowHost.Add(card);
            }
        }

        // =========================================================================
        // COLUNA DIREITA: INSPETOR TÁTICO AAA DO PERSONAGEM & CONSOLE DE IA
        // =========================================================================
        private void RebuildPartyInspectorPanel(GameSession session, List<CombatUnitState> activeSquad)
        {
            if (_partyInspectorScrollHost == null) return;
            _partyInspectorScrollHost.Clear();

            var unit = _unit ?? (activeSquad.Count > 0 ? activeSquad[0] : null);
            if (unit == null) return;

            int activeIdx = activeSquad.FindIndex(x => x != null && (ReferenceEquals(x, unit) || string.Equals(x.UnitId, unit.UnitId, StringComparison.OrdinalIgnoreCase)));
            bool isActive = activeIdx >= 0;
            bool isLeader = activeIdx == 0;
            bool isFemale = session != null && session.Journey != null && session.Journey.HeroIsFemale;

            // 1) Cabeçalho Cinematográfico do Herói (Retrato + Nome + Status + Barras Reais HP/MP + PC)
            var hdr = new VisualElement { name = "party_inspector_hero_header" };
            hdr.AddToClassList("pd-party-hero-hdr");

            var portraitBox = new VisualElement { name = "party_inspector_portrait" };
            portraitBox.AddToClassList("pd-party-portrait-box");
            Texture2D portraitTex = ResolvePartyPortraitTexture(session, unit, isLeader, isFemale);
            if (portraitTex != null) portraitBox.style.backgroundImage = new StyleBackground(portraitTex);
            hdr.Add(portraitBox);

            var meta = new VisualElement();
            meta.AddToClassList("pd-party-hero-meta");

            var topRow = new VisualElement();
            topRow.AddToClassList("pd-party-hero-top-row");
            var nameLbl = new Label(isLeader ? $"★ {unit.Name}" : unit.Name) { name = "party_inspector_hero_name" };
            nameLbl.AddToClassList("pd-party-hero-name");
            topRow.Add(nameLbl);

            string statusTxt = isLeader ? "★ LÍDER" : (isActive ? $"● ESPAÇO {activeIdx + 1}" : "○ RESERVA");
            var statusPill = new Label(statusTxt) { name = "party_inspector_status_pill" };
            statusPill.AddToClassList("pd-party-status-pill");
            statusPill.AddToClassList(isLeader ? "pd-party-status-pill--leader" : (isActive ? "pd-party-status-pill--active" : "pd-party-status-pill--reserve"));
            topRow.Add(statusPill);
            meta.Add(topRow);

            var arcanaDef = !string.IsNullOrEmpty(unit.ArcanaClassId) ? AetherChroniclesCatalog.GetClass(unit.ArcanaClassId) : null;
            var profProfile = !string.IsNullOrEmpty(unit.ArcanaClassId) ? ArcanaProfessionCatalog.GetProfile(unit.ArcanaClassId) : null;
            string profTitle = arcanaDef != null && !string.IsNullOrEmpty(arcanaDef.Name)
                ? arcanaDef.Name
                : (profProfile != null && !string.IsNullOrEmpty(profProfile.RoleTitlePt)
                    ? profProfile.RoleTitlePt
                    : "Herdeiro de ANU");
            var roleLbl = new Label($"Nível {unit.Level} · {profTitle}");
            roleLbl.AddToClassList("pd-party-hero-role");
            meta.Add(roleLbl);

            // Barras visuais reais HP & MP + Badge dourado PC
            var barsRow = new VisualElement();
            barsRow.AddToClassList("pd-party-vital-bars");

            float hpPct = unit.MaxHp > 0 ? Mathf.Clamp01((float)unit.CurrentHp / unit.MaxHp) * 100f : 100f;
            barsRow.Add(BuildPartyVitalProgressBar($"HP {unit.CurrentHp}/{unit.MaxHp}", hpPct, "pd-party-bar-fill--hp"));

            float mpPct = unit.MaxMp > 0 ? Mathf.Clamp01((float)unit.CurrentMp / unit.MaxMp) * 100f : 100f;
            barsRow.Add(BuildPartyVitalProgressBar($"MP {unit.CurrentMp}/{unit.MaxMp}", mpPct, "pd-party-bar-fill--mp"));

            var pcBadge = new Label($"PC {CombatPowerCalculator.Compute(unit)}");
            pcBadge.AddToClassList("pd-party-pc-badge");
            barsRow.Add(pcBadge);
            meta.Add(barsRow);

            if (unit.SurvivalNeedsInitialized)
            {
                var survLbl = new Label($"Fome: {Mathf.RoundToInt(unit.Hunger)}%   ·   Sede: {Mathf.RoundToInt(unit.Thirst)}%");
                survLbl.style.fontSize = 10f;
                survLbl.style.marginTop = 2;
                survLbl.style.color = (unit.IsHungryWarning || unit.IsThirstyWarning)
                    ? new Color(1.00f, 0.56f, 0.38f)
                    : new Color(0.68f, 0.84f, 0.96f, 0.86f);
                meta.Add(survLbl);
            }

            hdr.Add(meta);
            _partyInspectorScrollHost.Add(hdr);

            // 2) Seção: Ações do Personagem + Posição + Enviar para Reserva / Ativar
            var actionsSec = new VisualElement { name = "party_inspector_actions_section" };
            actionsSec.AddToClassList("pd-party-section");
            var actHead = new VisualElement();
            actHead.AddToClassList("pd-party-section-head");
            var actTitle = new Label("✦ GERENCIAR ESTE PERSONAGEM");
            actTitle.AddToClassList("pd-party-section-title");
            actHead.Add(actTitle);
            actionsSec.Add(actHead);

            var navRow = new VisualElement();
            navRow.AddToClassList("pd-party-quick-row");
            navRow.Add(CreatePartyActionButton("btn_party_goto_equip", "⚔ EQUIP.", false, () => SelectTab(CharacterModalTab.Equipment)));
            navRow.Add(CreatePartyActionButton("btn_party_goto_attrs", "✦ ATRIBUTOS", false, () => SelectTab(CharacterModalTab.Attributes)));
            navRow.Add(CreatePartyActionButton("btn_party_goto_skills", "✧ MAGIAS", false, () => SelectTab(CharacterModalTab.SkillTree)));
            navRow.Add(CreatePartyActionButton("btn_party_goto_prof", "❖ PROFISSÕES", false, () => SelectTab(CharacterModalTab.Professions)));
            navRow.Add(CreatePartyActionButton("btn_party_open_autolevel",
                unit.AutoLevelUpEnabled
                    ? $"★ AUTO: {ExperienceSystem.GetAutoLevelUpDestinyTitle(unit.AutoLevelUpDestiny, GameLanguage.BR)}"
                    : "★ AUTO EVOLUÇÃO",
                unit.AutoLevelUpEnabled,
                OpenAutoLevelUpDestinyModal));
            actionsSec.Add(navRow);

            if (!isLeader && session != null)
            {
                var slotRow = new VisualElement();
                slotRow.AddToClassList("pd-party-quick-row");

                if (isActive && activeSquad.Count > 2)
                {
                    if (activeIdx > 1)
                    {
                        slotRow.Add(CreatePartyActionButton("btn_party_slot_prev", "◄ POSIÇÃO", false, () =>
                        {
                            if (session.MoveActivePartySlot(unit.UnitId, -1))
                                RefreshPartyManagementUI();
                        }));
                    }
                    if (activeIdx < activeSquad.Count - 1)
                    {
                        slotRow.Add(CreatePartyActionButton("btn_party_slot_next", "POSIÇÃO ►", false, () =>
                        {
                            if (session.MoveActivePartySlot(unit.UnitId, +1))
                                RefreshPartyManagementUI();
                        }));
                    }
                }

                string capturedUnitId = unit.UnitId;
                bool capturedWasActive = isActive;
                var toggleBtn = new Button(() =>
                {
                    var res = session.SetUnitActiveInParty(capturedUnitId, !capturedWasActive);
                    if (!string.IsNullOrEmpty(res.Message))
                        _feedback?.ShowToast(res.Message, res.Ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.6f);

                    if (res.Ok)
                    {
                        if (capturedWasActive)
                        {
                            // Saiu para a Reserva: some do palco 3D e foca no Líder para deixar o desaparecimento evidente!
                            var updatedActive = ResolveActivePartyList(session);
                            if (updatedActive.Count > 0)
                            {
                                _unit = updatedActive[0];
                                SyncHeroStageToCurrentUnit();
                            }
                        }
                        else
                        {
                            var activated = session.FindRosterUnit(capturedUnitId);
                            if (activated != null)
                            {
                                _unit = activated;
                                SyncHeroStageToCurrentUnit();
                            }
                        }
                    }
                    RefreshPartyRosterSwitcherBar();
                    RefreshPartyManagementUI();
                })
                {
                    name = "btn_party_inspector_toggle_active",
                    text = isActive ? "⬇ COLOCAR EM RESERVA" : "⬆ ATIVAR NA FORMAÇÃO 3D"
                };
                toggleBtn.AddToClassList("pd-party-action-btn");
                toggleBtn.AddToClassList(isActive ? "pd-party-action-btn--reserve" : "pd-party-action-btn--activate");
                slotRow.Add(toggleBtn);
                actionsSec.Add(slotRow);
            }
            _partyInspectorScrollHost.Add(actionsSec);

            // 3) Seção: Console Completo de IA com Seleção Visual 100% Destacada
            var aiSec = new VisualElement { name = "party_ai_console_section" };
            aiSec.AddToClassList("pd-party-section");

            if (isLeader)
            {
                var aiHead = new VisualElement();
                aiHead.AddToClassList("pd-party-section-head");
                var aiTitle = new Label("★ COMANDO TÁTICO DO ESQUADRÃO (LÍDER)");
                aiTitle.AddToClassList("pd-party-section-title");
                aiHead.Add(aiTitle);
                aiSec.Add(aiHead);

                var leaderDesc = new Label("Você controla o Líder diretamente no combate. Use os comandos abaixo para coordenar todos os aliados de uma vez ou clique em um companheiro no palco 3D para ajustar a IA individual dele.");
                leaderDesc.AddToClassList("pd-party-ai-desc");
                aiSec.Add(leaderDesc);

                var orderLbl = new Label("ORDEM RÁPIDA PARA TODOS OS ALIADOS");
                orderLbl.AddToClassList("pd-party-ai-sublabel");
                aiSec.Add(orderLbl);

                var globalGrid = new VisualElement();
                globalGrid.AddToClassList("pd-party-ai-grid");
                PartnerAiMode[] modes = { PartnerAiMode.Aggressive, PartnerAiMode.Defensive, PartnerAiMode.Passive, PartnerAiMode.Follow };
                for (int m = 0; m < modes.Length; m++)
                {
                    var capturedMode = modes[m];
                    bool allMatch = session != null && session.Chapter01Trilogy != null && session.Chapter01Trilogy.PartnerAi.Mode == capturedMode;
                    var btn = CreatePartyAiChip($"btn_party_all_mode_{capturedMode}", $"TODOS: {PartnerAiLabels.Mode(capturedMode).ToUpperInvariant()}", allMatch, () =>
                    {
                        session?.ApplyPartyWideAiMode(capturedMode);
                        _feedback?.ShowToast($"Ordem do grupo: Todos em modo {PartnerAiLabels.Mode(capturedMode)}!", CombatFeedbackStyle.AchievementToast, 2.0f);
                        RefreshPartyManagementUI();
                    });
                    globalGrid.Add(btn);
                }
                aiSec.Add(globalGrid);

                if (activeSquad.Count > 1)
                {
                    var allyListLbl = new Label("COMPANHEIROS NA FORMAÇÃO (CLIQUE PARA EDITAR IA)");
                    allyListLbl.AddToClassList("pd-party-ai-sublabel");
                    aiSec.Add(allyListLbl);

                    var allyRow = new VisualElement();
                    allyRow.AddToClassList("pd-party-quick-row");
                    for (int i = 1; i < activeSquad.Count; i++)
                    {
                        var ally = activeSquad[i];
                        if (ally == null) continue;
                        int allySlot = i;
                        var allyAi = session != null ? session.GetPartnerAiSettings(ally.UnitId) : new PartnerAiSettings();
                        allyRow.Add(CreatePartyActionButton(
                            $"btn_party_pick_ally_{ally.UnitId}",
                            $"{ally.Name} [{PartnerAiLabels.ModeShort(allyAi.Mode)}]",
                            false,
                            () => SelectPartyFormationMember(allySlot, ally.UnitId)));
                    }
                    aiSec.Add(allyRow);
                }
            }
            else
            {
                var aiSettings = session != null ? session.GetPartnerAiSettings(unit.UnitId) : new PartnerAiSettings { MemberId = unit.UnitId };

                var aiHead = new VisualElement();
                aiHead.AddToClassList("pd-party-section-head");
                var aiTitle = new Label($"❖ GESTÃO DA IA — {unit.Name.ToUpperInvariant()}");
                aiTitle.AddToClassList("pd-party-section-title");
                aiHead.Add(aiTitle);
                aiSec.Add(aiHead);

                // MODO DE COMPORTAMENTO
                var mLbl = new Label("MODO DE COMPORTAMENTO");
                mLbl.AddToClassList("pd-party-ai-sublabel");
                aiSec.Add(mLbl);

                var modeGrid = new VisualElement();
                modeGrid.AddToClassList("pd-party-ai-grid");
                PartnerAiMode[] modes = { PartnerAiMode.Aggressive, PartnerAiMode.Defensive, PartnerAiMode.Passive, PartnerAiMode.Follow };
                for (int i = 0; i < modes.Length; i++)
                {
                    var cm = modes[i];
                    modeGrid.Add(CreatePartyAiChip($"btn_party_ai_mode_{cm}", PartnerAiLabels.Mode(cm), aiSettings.Mode == cm, () =>
                    {
                        aiSettings.Mode = cm;
                        session?.NotifyPartyAiChanged();
                        RefreshPartyManagementUI();
                    }));
                }
                aiSec.Add(modeGrid);

                var modeDesc = new Label(PartnerAiLabels.ModeDescription(aiSettings.Mode)) { name = "party_ai_mode_desc" };
                modeDesc.AddToClassList("pd-party-ai-desc");
                aiSec.Add(modeDesc);

                // PRIORIDADE DE ALVO
                var tLbl = new Label("PRIORIDADE DE ALVO");
                tLbl.AddToClassList("pd-party-ai-sublabel");
                aiSec.Add(tLbl);
                var targetGrid = new VisualElement();
                targetGrid.AddToClassList("pd-party-ai-grid");
                PartnerTargetPolicy[] targets = { PartnerTargetPolicy.AssistHero, PartnerTargetPolicy.Nearest, PartnerTargetPolicy.Weakest };
                for (int i = 0; i < targets.Length; i++)
                {
                    var ct = targets[i];
                    targetGrid.Add(CreatePartyAiChip($"btn_party_ai_target_{ct}", PartnerAiLabels.Target(ct), aiSettings.Target == ct, () =>
                    {
                        aiSettings.Target = ct;
                        session?.NotifyPartyAiChanged();
                        RefreshPartyManagementUI();
                    }));
                }
                aiSec.Add(targetGrid);

                // USO DE HABILIDADES
                var sLbl = new Label("USO DE HABILIDADES ESPECIAIS");
                sLbl.AddToClassList("pd-party-ai-sublabel");
                aiSec.Add(sLbl);
                var skillGrid = new VisualElement();
                skillGrid.AddToClassList("pd-party-ai-grid");
                PartnerSkillPolicy[] skills = { PartnerSkillPolicy.Auto, PartnerSkillPolicy.SaveForBoss };
                for (int i = 0; i < skills.Length; i++)
                {
                    var cs = skills[i];
                    skillGrid.Add(CreatePartyAiChip($"btn_party_ai_skill_{cs}", PartnerAiLabels.Skill(cs), aiSettings.Skill == cs, () =>
                    {
                        aiSettings.Skill = cs;
                        session?.NotifyPartyAiChanged();
                        RefreshPartyManagementUI();
                    }));
                }
                aiSec.Add(skillGrid);

                // POÇÃO AUTOMÁTICA
                var pLbl = new Label("BEBER POÇÃO AUTOMÁTICA ABAIXO DE");
                pLbl.AddToClassList("pd-party-ai-sublabel");
                aiSec.Add(pLbl);
                var potGrid = new VisualElement();
                potGrid.AddToClassList("pd-party-ai-grid");
                for (int i = 0; i < PartnerAiSettings.PotionThresholdOptions.Length; i++)
                {
                    int pct = PartnerAiSettings.PotionThresholdOptions[i];
                    potGrid.Add(CreatePartyAiChip($"btn_party_ai_potion_{pct}", PartnerAiLabels.Potion(pct), aiSettings.PotionThresholdPercent == pct, () =>
                    {
                        aiSettings.PotionThresholdPercent = pct;
                        session?.NotifyPartyAiChanged();
                        RefreshPartyManagementUI();
                    }));
                }
                aiSec.Add(potGrid);

                // DISTÂNCIA DO HERÓI
                var dLbl = new Label("DISTÂNCIA NA FORMAÇÃO");
                dLbl.AddToClassList("pd-party-ai-sublabel");
                aiSec.Add(dLbl);
                var distGrid = new VisualElement();
                distGrid.AddToClassList("pd-party-ai-grid");
                PartnerKeepDistance[] dists = { PartnerKeepDistance.Close, PartnerKeepDistance.Medium, PartnerKeepDistance.Far };
                for (int i = 0; i < dists.Length; i++)
                {
                    var cd = dists[i];
                    distGrid.Add(CreatePartyAiChip($"btn_party_ai_dist_{cd}", PartnerAiLabels.Distance(cd), aiSettings.KeepDistance == cd, () =>
                    {
                        aiSettings.KeepDistance = cd;
                        session?.NotifyPartyAiChanged();
                        RefreshPartyManagementUI();
                    }));
                }
                aiSec.Add(distGrid);

                // Restaurar padrão individual (folga garantida sem cortar na borda)
                var resetBtn = CreatePartyActionButton("btn_party_ai_reset", "↺ RESTAURAR PADRÃO DA IA", false, () =>
                {
                    var def = new PartnerAiSettings { MemberId = aiSettings.MemberId };
                    aiSettings.Mode = def.Mode;
                    aiSettings.Target = def.Target;
                    aiSettings.Skill = def.Skill;
                    aiSettings.PotionThresholdPercent = def.PotionThresholdPercent;
                    aiSettings.KeepDistance = def.KeepDistance;
                    session?.NotifyPartyAiChanged();
                    RefreshPartyManagementUI();
                });
                resetBtn.style.marginTop = 6;
                resetBtn.style.marginBottom = 4;
                aiSec.Add(resetBtn);
            }

            _partyInspectorScrollHost.Add(aiSec);
        }

        private static VisualElement BuildPartyVitalProgressBar(string text, float pct01To100, string fillModifierClass)
        {
            var col = new VisualElement { pickingMode = PickingMode.Ignore };
            col.AddToClassList("pd-party-vital-bar-col");
            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.AddToClassList("pd-party-bar-track");
            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.AddToClassList("pd-party-bar-fill");
            fill.AddToClassList(fillModifierClass);
            fill.style.width = Length.Percent(Mathf.Clamp(pct01To100, 0f, 100f));
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.AddToClassList("pd-party-bar-lbl");
            track.Add(fill);
            track.Add(lbl);
            col.Add(track);
            return col;
        }

        private static Button CreatePartyActionButton(string name, string text, bool gold, Action onClick)
        {
            var btn = new Button(() => onClick?.Invoke()) { name = name, text = text };
            btn.AddToClassList("pd-party-action-btn");
            if (gold) btn.AddToClassList("pd-party-action-btn--gold");
            return btn;
        }

        private static Button CreatePartyAiChip(string name, string text, bool active, Action onClick)
        {
            string displayText = active ? $"✦ {text}" : text;
            var btn = new Button(() => onClick?.Invoke()) { name = name, text = displayText };
            btn.AddToClassList("pd-party-ai-chip");
            if (active) btn.AddToClassList("pd-party-ai-chip--active");
            return btn;
        }

        private static Texture2D ResolvePartyPortraitTexture(GameSession session, CombatUnitState unit, bool isLeader, bool isFemale)
        {
            if (unit == null) return null;
            string pid = session != null ? session.HeroPortraitId : string.Empty;
            string resolvedKey = PartyLeaderSwitchRules.ResolvePortraitKeyForUnit(unit, pid, isFemale);
            if (!string.IsNullOrWhiteSpace(resolvedKey))
            {
                var byResolved = CharacterPortraitView.LoadPreferred(resolvedKey);
                if (byResolved != null) return byResolved;
            }
            string key = !string.IsNullOrEmpty(unit.BaseLineageId) ? unit.BaseLineageId : unit.UnitId;
            return CharacterPortraitView.LoadForDialogueSpeaker(key, unit.Name, fallbackToHero: false)
                   ?? CharacterPortraitView.LoadPreferred(key)
                   ?? CharacterPortraitView.LoadPreferred(unit.Name);
        }
    }
}
