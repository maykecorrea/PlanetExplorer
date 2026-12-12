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
    /// Aba GRUPO (Full Screen AAA) dentro do menu principal do personagem (<see cref="SplitCharacterModalPanel"/>):
    /// - Palco 3D interativo em tempo real com até 5 personagens em formação tática 3D (<see cref="PartyFormation3DStage"/>),
    ///   pedestais holográficos dourado/ciano, 4 formações selecionáveis, órbita por arraste e zoom no scroll.
    /// - Clique direto em cima de qualquer personagem 3D (ou placa flutuante) seleciona o personagem e abre/atualiza
    ///   o Painel Lateral de Gestão &amp; IA dedicado àquele personagem (Modo, Alvo, Habilidades, Poção, Distância,
    ///   Ordem na Formação, Ativar/Reserva, Auto Evolução e atalhos diretos para Equipamentos/Atributos/Magias/Profissões).
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        public const string PartyTabIconResource = "Textures/UI/Tabs/tab_party_icon";
        public const string PartyStylesheetResource = "UI/PartyFormationTab";
        public const string PartyStageBackdropResource = "Textures/UI/party/bg_party_formation_sanctuary";
        public const string PartyInspectorFrameResource = "Textures/UI/party/frame_party_inspector_cosmic";

        private PartyFormation3DStage _partyFormationStage;
        private Image _partyFormation3DImage;
        private VisualElement _partyStageViewport;
        private VisualElement _partyNameplatesLayer;
        private VisualElement _partyInspectorCol;
        private VisualElement _partyInspectorScrollHost;
        private VisualElement _partyReserveRowHost;
        private Label _partySquadPowerLabel;
        private Label _partyFormationSubtitleLabel;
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

        private void UpdatePartyFormationTabVisuals()
        {
            if (_activeTab != CharacterModalTab.Party || _partyFormationStage == null) return;
            _partyFormation3DImage?.MarkDirtyRepaint();
            RepositionPartyFloatingNameplates();
        }

        private List<CombatUnitState> ResolveActivePartyList(GameSession session)
        {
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

            var uss = Resources.Load<StyleSheet>(PartyStylesheetResource);
            if (uss != null && !container.styleSheets.Contains(uss))
                container.styleSheets.Add(uss);

            var root = new VisualElement { name = "party_management_root" };
            root.AddToClassList("pd-party-root");

            var activeSquad = ResolveActivePartyList(session);
            bool isFemale = session != null && session.Journey != null && session.Journey.HeroIsFemale;
            PartyFormationKind activeFormation = session != null ? session.ActivePartyFormation : PartyFormationKind.VanguardWedge;

            // Garante que _unit aponta para alguém válido do elenco
            if (_unit == null && activeSquad.Count > 0)
                _unit = activeSquad[0];

            var stage = EnsurePartyFormationStage();
            stage.SetStageVisible(true);
            stage.SyncSquad(activeSquad, activeFormation, _unit != null ? _unit.UnitId : string.Empty, isFemale, session?.Avatar);

            // =========================================================================
            // COLUNA ESQUERDA (~62%): COMANDO DE FORMAÇÃO + PALCO 3D INTERATIVO + RESERVA
            // =========================================================================
            var stageCol = new VisualElement { name = "party_stage_column" };
            stageCol.AddToClassList("pd-party-stage-col");

            // Barra superior: título + poder total do esquadrão + 4 formações táticas
            var topBar = new VisualElement { name = "party_formation_topbar" };
            topBar.AddToClassList("pd-party-topbar");

            var topLeft = new VisualElement();
            topLeft.AddToClassList("pd-party-topbar-left");
            var gem = new VisualElement { pickingMode = PickingMode.Ignore };
            gem.AddToClassList("pd-party-title-gem");
            var titleLbl = new Label("FORMAÇÃO DO GRUPO 3D") { pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("pd-party-topbar-title");
            var powerPill = new VisualElement { name = "party_squad_power_pill" };
            powerPill.AddToClassList("pd-party-power-pill");
            _partySquadPowerLabel = new Label("") { name = "party_squad_power_label" };
            _partySquadPowerLabel.AddToClassList("pd-party-power-text");
            powerPill.Add(_partySquadPowerLabel);
            topLeft.Add(gem);
            topLeft.Add(titleLbl);
            topLeft.Add(powerPill);
            topBar.Add(topLeft);

            var formBar = new VisualElement { name = "party_formation_presets_bar" };
            formBar.AddToClassList("pd-party-formation-bar");
            _partyFormationButtons.Clear();
            PartyFormationKind[] allForms =
            {
                PartyFormationKind.VanguardWedge,
                PartyFormationKind.CrescentArc,
                PartyFormationKind.PhalanxLine,
                PartyFormationKind.StarDiamond
            };
            for (int i = 0; i < allForms.Length; i++)
            {
                var capturedForm = allForms[i];
                var fBtn = new Button(() => SelectPartyFormationPreset(capturedForm))
                {
                    name = $"btn_party_formation_{capturedForm}",
                    text = PartyFormationLayoutRules.FormationTitle(capturedForm, english: false).ToUpperInvariant()
                };
                fBtn.AddToClassList("pd-party-formation-btn");
                fBtn.tooltip = PartyFormationLayoutRules.FormationSubtitle(capturedForm, english: false);
                formBar.Add(fBtn);
                _partyFormationButtons[capturedForm] = fBtn;
            }
            topBar.Add(formBar);
            stageCol.Add(topBar);

            // Viewport 3D de formação com fundo observatório + RenderTexture 3D transparente + placas flutuantes
            _partyStageViewport = new VisualElement { name = "party_formation_3d_viewport" };
            _partyStageViewport.AddToClassList("pd-party-stage-viewport");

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
                scaleMode = ScaleMode.StretchToFill,
                pickingMode = PickingMode.Ignore
            };
            _partyFormation3DImage.AddToClassList("pd-party-stage-rt");
            _partyStageViewport.Add(_partyFormation3DImage);

            // Interação direta sobre o 3D: clique escolhe o personagem 3D, arrastar gira a câmera, scroll dá zoom!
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
                _partyFormationStage?.ZoomCamera(evt.delta.y);
                evt.StopPropagation();
            });
            _partyStageViewport.RegisterCallback<GeometryChangedEvent>(_ => RepositionPartyFloatingNameplates());

            _partyNameplatesLayer = new VisualElement { name = "party_formation_nameplates_layer", pickingMode = PickingMode.Ignore };
            _partyNameplatesLayer.AddToClassList("pd-party-nameplates-layer");
            _partyStageViewport.Add(_partyNameplatesLayer);

            var hintBar = new VisualElement { pickingMode = PickingMode.Ignore };
            hintBar.AddToClassList("pd-party-stage-hint-bar");
            _partyFormationSubtitleLabel = new Label("CLIQUE NO PERSONAGEM 3D PARA GERENCIAR · ARRASTE P/ GIRAR · SCROLL ZOOM")
            {
                name = "party_formation_hint_label",
                pickingMode = PickingMode.Ignore
            };
            _partyFormationSubtitleLabel.AddToClassList("pd-party-stage-hint");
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
            hintBar.Add(_partyFormationSubtitleLabel);
            hintBar.Add(resetCamBtn);
            _partyStageViewport.Add(hintBar);

            stageCol.Add(_partyStageViewport);

            // Faixa inferior: Personagens em Reserva (OFF) para ativação rápida na formação
            var reserveDock = new VisualElement { name = "party_reserve_dock" };
            reserveDock.AddToClassList("pd-party-reserve-dock");
            var reserveHdr = new VisualElement();
            reserveHdr.AddToClassList("pd-party-reserve-hdr");
            var reserveTitle = new Label("ELENCO EM RESERVA (OFF) — CLIQUE PARA INSPECIONAR OU ATIVAR NA FORMAÇÃO");
            reserveTitle.AddToClassList("pd-party-reserve-title");
            reserveHdr.Add(reserveTitle);
            reserveDock.Add(reserveHdr);

            var reserveScroll = new ScrollView(ScrollViewMode.Horizontal);
            reserveScroll.horizontalScrollerVisibility = ScrollerVisibility.Auto;
            reserveScroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            _partyReserveRowHost = new VisualElement { name = "party_reserve_row_host" };
            _partyReserveRowHost.AddToClassList("pd-party-reserve-row");
            reserveScroll.Add(_partyReserveRowHost);
            reserveDock.Add(reserveScroll);
            stageCol.Add(reserveDock);

            root.Add(stageCol);

            // =========================================================================
            // COLUNA DIREITA (~38%): PAINEL DO PERSONAGEM SELECIONADO & GESTÃO DA IA
            // =========================================================================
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
            _partyInspectorScrollHost = inspectorScroll.contentContainer;
            _partyInspectorCol.Add(inspectorScroll);

            root.Add(_partyInspectorCol);
            container.Add(root);

            RefreshPartyManagementUI();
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
                    $"Espaço {slot + 1} livre na formação — ative um aliado na Reserva abaixo para posicioná-lo aqui.",
                    CombatFeedbackStyle.AchievementToast,
                    2.2f);
            }
        }

        /// <summary>
        /// Seleciona diretamente um personagem da formação 3D (via clique no modelo 3D, placa flutuante ou reserva),
        /// atualiza a seleção global da ficha e abre/sincroniza o painel de gestão e IA daquele personagem.
        /// </summary>
        public bool SelectPartyFormationMember(int slotIndex, string unitId)
        {
            var session = ResolveSession();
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
            RefreshPartyManagementUI();
        }

        private void RefreshPartyManagementUI()
        {
            var session = ResolveSession();
            var activeSquad = ResolveActivePartyList(session);
            PartyFormationKind formation = session != null ? session.ActivePartyFormation : (_partyFormationStage != null ? _partyFormationStage.ActiveFormation : PartyFormationKind.VanguardWedge);

            // 1) Atualiza barra de formações e resumo de Poder do Esquadrão
            int totalPower = 0;
            for (int i = 0; i < activeSquad.Count; i++)
                if (activeSquad[i] != null) totalPower += CombatPowerCalculator.Compute(activeSquad[i]);

            if (_partySquadPowerLabel != null)
                _partySquadPowerLabel.text = $"{activeSquad.Count}/{GameSession.MaxActivePartySize} ATIVOS  ·  PODER TOTAL {totalPower}";

            foreach (var kv in _partyFormationButtons)
                kv.Value.EnableInClassList("pd-party-formation-btn--active", kv.Key == formation);

            if (_partyFormationSubtitleLabel != null)
            {
                string formName = PartyFormationLayoutRules.FormationTitle(formation, english: false);
                _partyFormationSubtitleLabel.text = $"✦ {formName.ToUpperInvariant()} · CLIQUE NO PERSONAGEM 3D PARA GERENCIAR · ARRASTE P/ GIRAR";
            }

            // 2) Sincroniza o palco 3D e placas flutuantes dos 5 espaços
            if (_partyFormationStage != null)
            {
                bool isFemale = session != null && session.Journey != null && session.Journey.HeroIsFemale;
                _partyFormationStage.SyncSquad(activeSquad, formation, _unit != null ? _unit.UnitId : string.Empty, isFemale, session?.Avatar);
            }
            RebuildPartyFloatingNameplates(session, activeSquad, formation);
            RebuildPartyReserveRow(session);
            RebuildPartyInspectorPanel(session, activeSquad);
        }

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
                    lbl.style.fontSize = 9.5f;
                    lbl.style.color = new Color(0.60f, 0.78f, 0.94f, 0.78f);
                    emptyPlate.Add(lbl);
                    emptyPlate.RegisterCallback<ClickEvent>(_ =>
                    {
                        _feedback?.ShowToast(
                            $"Vaga {capturedSlot + 1} ({pose.SlotLabelPt}) aberta — ative um aliado na Reserva abaixo.",
                            CombatFeedbackStyle.AchievementToast,
                            2.2f);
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
            float w = r.width > 10f ? r.width : 1080f;
            float h = r.height > 10f ? r.height : 620f;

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
                float plateW = occupied ? 168f : 126f;
                float plateH = occupied ? 56f : 24f;
                float anchorX = occupied ? headUv.x * w : feetUv.x * w;
                float anchorY = occupied ? (headUv.y * h - plateH - 8f) : (feetUv.y * h - plateH * 0.5f);
                float px = Mathf.Clamp(anchorX - plateW * 0.5f, 8f, Mathf.Max(8f, w - plateW - 8f));
                float py = Mathf.Clamp(anchorY, 8f, Mathf.Max(8f, h - plateH - 44f));
                plate.style.left = px;
                plate.style.top = py;
            }
        }

        private void RebuildPartyReserveRow(GameSession session)
        {
            if (_partyReserveRowHost == null) return;
            _partyReserveRowHost.Clear();

            var reserve = session != null ? session.ReserveSquad : null;
            if (reserve == null || reserve.Count == 0)
            {
                var emptyLbl = new Label("Nenhum aliado em reserva no momento. Novos heróis recrutados além dos 5 espaços ativos aparecerão aqui.");
                emptyLbl.style.fontSize = 11f;
                emptyLbl.style.color = new Color(0.58f, 0.72f, 0.86f, 0.82f);
                emptyLbl.style.paddingTop = 4;
                emptyLbl.style.paddingBottom = 4;
                _partyReserveRowHost.Add(emptyLbl);
                return;
            }

            for (int i = 0; i < reserve.Count; i++)
            {
                var u = reserve[i];
                if (u == null) continue;
                var captured = u;
                bool isSelected = _unit != null && (ReferenceEquals(u, _unit) || string.Equals(u.UnitId, _unit.UnitId, StringComparison.OrdinalIgnoreCase));

                var card = new VisualElement { name = $"party_reserve_card_{u.UnitId}" };
                card.AddToClassList("pd-party-reserve-card");
                if (isSelected) card.AddToClassList("pd-party-reserve-card--selected");

                var meta = new VisualElement();
                meta.style.flexDirection = FlexDirection.Column;
                meta.style.marginRight = 10;
                var nLbl = new Label($"{u.Name} · Nv.{u.Level}") { pickingMode = PickingMode.Ignore };
                nLbl.style.fontSize = 11.5f;
                nLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                nLbl.style.color = isSelected ? CosmicTheme.Gold : CosmicTheme.TextTitle;
                var rLbl = new Label($"RESERVA (OFF) · Poder {CombatPowerCalculator.Compute(u)}") { pickingMode = PickingMode.Ignore };
                rLbl.style.fontSize = 9.5f;
                rLbl.style.color = CosmicTheme.TextMuted;
                meta.Add(nLbl);
                meta.Add(rLbl);
                card.Add(meta);

                var actBtn = new Button(() =>
                {
                    var res = session.SetUnitActiveInParty(captured.UnitId, true);
                    if (!string.IsNullOrEmpty(res.Message))
                        _feedback?.ShowToast(res.Message, res.Ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.4f);
                    if (res.Ok) _unit = captured;
                    RefreshPartyRosterSwitcherBar();
                    RefreshPartyManagementUI();
                })
                {
                    name = $"btn_activate_reserve_{u.UnitId}",
                    text = "+ ATIVAR"
                };
                actBtn.AddToClassList("pd-party-action-btn");
                actBtn.AddToClassList("pd-party-action-btn--gold");
                actBtn.style.height = 24;
                actBtn.style.marginBottom = 0;
                actBtn.style.marginRight = 0;
                card.Add(actBtn);

                card.RegisterCallback<ClickEvent>(evt =>
                {
                    if (evt.target == actBtn) return;
                    SelectPartyFormationMember(-1, captured.UnitId);
                });

                _partyReserveRowHost.Add(card);
            }
        }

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

            // 1) Cabeçalho do Personagem Selecionado (Retrato 2D + Nome + Função + Vitais + Sobrevivência)
            var hdr = new VisualElement { name = "party_inspector_hero_header" };
            hdr.AddToClassList("pd-party-hero-hdr");

            var portraitBox = new VisualElement { name = "party_inspector_portrait" };
            portraitBox.AddToClassList("pd-party-portrait-box");
            Texture2D portraitTex = ResolvePartyPortraitTexture(session, unit, isLeader, isFemale);
            if (portraitTex != null) portraitBox.style.backgroundImage = new StyleBackground(portraitTex);
            hdr.Add(portraitBox);

            var meta = new VisualElement();
            meta.AddToClassList("pd-party-hero-meta");

            var nameLbl = new Label(isLeader ? $"★ {unit.Name}" : unit.Name) { name = "party_inspector_hero_name" };
            nameLbl.AddToClassList("pd-party-hero-name");
            meta.Add(nameLbl);

            var arcanaDef = !string.IsNullOrEmpty(unit.ArcanaClassId) ? AetherChroniclesCatalog.GetClass(unit.ArcanaClassId) : null;
            var profProfile = !string.IsNullOrEmpty(unit.ArcanaClassId) ? ArcanaProfessionCatalog.GetProfile(unit.ArcanaClassId) : null;
            string profTitle = arcanaDef != null && !string.IsNullOrEmpty(arcanaDef.Name)
                ? arcanaDef.Name
                : (profProfile != null && !string.IsNullOrEmpty(profProfile.RoleTitlePt)
                    ? profProfile.RoleTitlePt
                    : "Herdeiro de ANU");
            string statusTag = isLeader ? "LÍDER DO GRUPO" : (isActive ? $"ATIVO · ESPAÇO {activeIdx + 1}" : "EM RESERVA (OFF)");
            var roleLbl = new Label($"Nv.{unit.Level} · {profTitle} · {statusTag}");
            roleLbl.AddToClassList("pd-party-hero-role");
            meta.Add(roleLbl);

            var vitalsRow = new VisualElement();
            vitalsRow.AddToClassList("pd-party-vitals-row");
            vitalsRow.Add(BuildPartyVitalChip($"HP {unit.CurrentHp}/{unit.MaxHp}", new Color(0.28f, 0.88f, 0.56f, 0.72f), new Color(0.68f, 1f, 0.82f)));
            vitalsRow.Add(BuildPartyVitalChip($"MP {unit.CurrentMp}/{unit.MaxMp}", new Color(0.28f, 0.72f, 1.00f, 0.72f), new Color(0.70f, 0.90f, 1f)));
            vitalsRow.Add(BuildPartyVitalChip($"PC {CombatPowerCalculator.Compute(unit)}", new Color(0.95f, 0.78f, 0.36f, 0.78f), new Color(1f, 0.92f, 0.65f)));
            meta.Add(vitalsRow);

            if (unit.SurvivalNeedsInitialized)
            {
                var survLbl = new Label($"Fome: {Mathf.RoundToInt(unit.Hunger)}%   ·   Sede: {Mathf.RoundToInt(unit.Thirst)}%");
                survLbl.style.fontSize = 10f;
                survLbl.style.marginTop = 4;
                survLbl.style.color = (unit.IsHungryWarning || unit.IsThirstyWarning)
                    ? new Color(1.00f, 0.56f, 0.38f)
                    : new Color(0.68f, 0.84f, 0.96f, 0.86f);
                meta.Add(survLbl);
            }

            hdr.Add(meta);
            _partyInspectorScrollHost.Add(hdr);

            // 2) Seção: Gerenciar Este Personagem (Atalhos diretos + Posição na Formação + Ativar/Reserva)
            var actionsSec = new VisualElement { name = "party_inspector_actions_section" };
            actionsSec.AddToClassList("pd-party-section");
            var actTitle = new Label("GERENCIAR ESTE PERSONAGEM");
            actTitle.AddToClassList("pd-party-section-title");
            actionsSec.Add(actTitle);

            var navRow = new VisualElement();
            navRow.AddToClassList("pd-party-quick-row");
            navRow.Add(CreatePartyActionButton("btn_party_goto_equip", "EQUIPAMENTOS", false, () => SelectTab(CharacterModalTab.Equipment)));
            navRow.Add(CreatePartyActionButton("btn_party_goto_attrs", "ATRIBUTOS", false, () => SelectTab(CharacterModalTab.Attributes)));
            navRow.Add(CreatePartyActionButton("btn_party_goto_skills", "MAGIAS", false, () => SelectTab(CharacterModalTab.SkillTree)));
            navRow.Add(CreatePartyActionButton("btn_party_goto_prof", "PROFISSÕES", false, () => SelectTab(CharacterModalTab.Professions)));
            navRow.Add(CreatePartyActionButton("btn_party_open_autolevel",
                unit.AutoLevelUpEnabled
                    ? $"AUTO: {ExperienceSystem.GetAutoLevelUpDestinyTitle(unit.AutoLevelUpDestiny, GameLanguage.BR)}"
                    : "AUTO EVOLUÇÃO",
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
                        slotRow.Add(CreatePartyActionButton("btn_party_slot_prev", "◄ MOVER POSIÇÃO", false, () =>
                        {
                            if (session.MoveActivePartySlot(unit.UnitId, -1))
                                RefreshPartyManagementUI();
                        }));
                    }
                    if (activeIdx < activeSquad.Count - 1)
                    {
                        slotRow.Add(CreatePartyActionButton("btn_party_slot_next", "MOVER POSIÇÃO ►", false, () =>
                        {
                            if (session.MoveActivePartySlot(unit.UnitId, +1))
                                RefreshPartyManagementUI();
                        }));
                    }
                }

                string toggleLabel = isActive ? "COLOCAR EM RESERVA (OFF)" : "ATIVAR NA FORMAÇÃO 3D";
                slotRow.Add(CreatePartyActionButton("btn_party_inspector_toggle_active", toggleLabel, !isActive, () =>
                {
                    ToggleSelectedUnitActiveInParty();
                    RefreshPartyManagementUI();
                }));
                actionsSec.Add(slotRow);
            }
            _partyInspectorScrollHost.Add(actionsSec);

            // 3) Seção: Console Completo de IA do Personagem (ou Ordens Globais se Líder selecionado)
            var aiSec = new VisualElement { name = "party_ai_console_section" };
            aiSec.AddToClassList("pd-party-section");

            if (isLeader)
            {
                var aiTitle = new Label("COMANDO TÁTICO DO ESQUADRÃO (LÍDER)");
                aiTitle.AddToClassList("pd-party-section-title");
                aiSec.Add(aiTitle);

                var leaderDesc = new Label("Você controla o Líder diretamente no combate. Use os comandos abaixo para coordenar instantaneamente todos os aliados ou clique em um companheiro no palco 3D para ajustar a IA individual dele.");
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

                var aiTitle = new Label($"GESTÃO DA IA — {unit.Name.ToUpperInvariant()}");
                aiTitle.AddToClassList("pd-party-section-title");
                aiSec.Add(aiTitle);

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

                // Restaurar padrão individual
                var resetBtn = CreatePartyActionButton("btn_party_ai_reset", "RESTAURAR PADRÃO DA IA", false, () =>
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
                resetBtn.style.marginTop = 4;
                aiSec.Add(resetBtn);
            }

            _partyInspectorScrollHost.Add(aiSec);
        }

        private static VisualElement BuildPartyVitalChip(string text, Color borderColor, Color textColor)
        {
            var lbl = new Label(text);
            lbl.AddToClassList("pd-party-vital-chip");
            lbl.style.borderTopColor = borderColor;
            lbl.style.borderBottomColor = borderColor;
            lbl.style.borderLeftColor = borderColor;
            lbl.style.borderRightColor = borderColor;
            lbl.style.color = textColor;
            return lbl;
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
            var btn = new Button(() => onClick?.Invoke()) { name = name, text = text };
            btn.AddToClassList("pd-party-ai-chip");
            if (active) btn.AddToClassList("pd-party-ai-chip--active");
            return btn;
        }

        private static Texture2D ResolvePartyPortraitTexture(GameSession session, CombatUnitState unit, bool isLeader, bool isFemale)
        {
            if (unit == null) return null;
            if (isLeader || PartyLeaderSwitchRules.IsProtagonistUnit(unit))
            {
                string pid = session != null && session.Journey != null ? session.Journey.HeroPortraitId : string.Empty;
                return CharacterPortraitView.LoadPreferredPlayer(pid, isFemale);
            }
            string key = !string.IsNullOrEmpty(unit.BaseLineageId) ? unit.BaseLineageId : unit.UnitId;
            return CharacterPortraitView.LoadForDialogueSpeaker(key, unit.Name, fallbackToHero: false)
                   ?? CharacterPortraitView.LoadPreferred(key)
                   ?? CharacterPortraitView.LoadPreferred(unit.Name);
        }
    }
}
