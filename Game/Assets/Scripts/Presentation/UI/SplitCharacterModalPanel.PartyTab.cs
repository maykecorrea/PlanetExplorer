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
        public const string PartyTotalPowerFrameResource = "Textures/UI/SkillTree/frame_skill_nameplate_selected";

        public const string FormationMapVanguardResource = PartyFormationLayoutRules.MapVanguardWedgeResource;
        public const string FormationMapCrescentResource = PartyFormationLayoutRules.MapCrescentArcResource;
        public const string FormationMapPhalanxResource = PartyFormationLayoutRules.MapPhalanxLineResource;
        public const string FormationMapStarDiamondResource = PartyFormationLayoutRules.MapStarDiamondResource;

        private PartyFormation3DStage _partyFormationStage;
        private Image _partyBackdropVideoImage;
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
        private Label _partySquadPowerKickerLabel;
        private Label _partySquadPowerLabel;
        private Label _partyFormationSubtitleLabel;
        private Label _partyReserveCountTag;
        private VisualElement _partyHeroDeck;
        private VisualElement _partyInspectorFixedHost;
        /// <summary>Aba ativa da coluna direita: 0 = Formações, 1 = Reserva, 2 = Comando/IA.</summary>
        private int _partyRightTab;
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

        public const float PartyStageMinHeightPx = 592f;
        public const float PartyStageMaxHeightPx = 1240f;
        private float _partyStageAppliedHeight;

        /// <summary>Altura do viewport 3D = altura visível da aba (alinhada ao topo da coluna direita, sem barra superior).</summary>
        private void FitPartyStageViewportHeight(float scrollHeightPx)
        {
            if (_partyStageViewport == null || float.IsNaN(scrollHeightPx) || scrollHeightPx < 100f) return;
            float target = Mathf.Clamp(scrollHeightPx - 14f, PartyStageMinHeightPx, PartyStageMaxHeightPx);
            if (Mathf.Abs(target - _partyStageAppliedHeight) < 2f) return;
            _partyStageAppliedHeight = target;
            _partyStageViewport.style.height = target;
            _partyStageViewport.style.minHeight = target;
            if (_partyInspectorCol != null)
            {
                // Janelas baixas (ex.: 1280x720): retrato, botões e mapa encolhem para caber sem rolar.
                bool compact = target < 712f;
                if (compact) _partyInspectorCol.AddToClassList("pd-pi-compact");
                else _partyInspectorCol.RemoveFromClassList("pd-pi-compact");
            }
            if (_partyHeroDeck != null)
            {
                // Palco 3D e coluna direita ocupam exatamente a mesma altura sem linha superior nem folga inferior.
                _partyHeroDeck.style.height = target;
                _partyHeroDeck.style.minHeight = target;
            }
        }

        private void UpdatePartyFormationTabVisuals()
        {
            if (_activeTab != CharacterModalTab.Party || _partyFormationStage == null) return;
            if (_partyBackdropVideoImage != null)
            {
                var videoTex = _partyFormationStage.BackdropVideoTexture;
                if (_partyBackdropVideoImage.image != videoTex)
                    _partyBackdropVideoImage.image = videoTex;
                float wantOpacity = _partyFormationStage.IsUsingStaticBackdropFallback
                    ? 0f
                    : _partyFormationStage.BackdropVideoOpacity;
                if (Mathf.Abs(_partyBackdropVideoImage.style.opacity.value - wantOpacity) > 0.002f)
                    _partyBackdropVideoImage.style.opacity = wantOpacity;
                if (wantOpacity > 0.001f && videoTex != null)
                    _partyBackdropVideoImage.MarkDirtyRepaint();
            }
            if (_partyFormation3DImage != null && _partyFormation3DImage.image != _partyFormationStage.StageTexture)
                _partyFormation3DImage.image = _partyFormationStage.StageTexture;
            _partyFormation3DImage?.MarkDirtyRepaint();
            RepositionPartyFloatingNameplates();
        }

        /// <summary>Sincroniza imediatamente o elemento de vídeo/opacidade da aba GRUPO (usado em testes EditMode).</summary>
        public void ForceSyncPartyBackdropVideoVisuals() => UpdatePartyFormationTabVisuals();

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

            // Viewport 3D GIGANTE com vídeo cósmico full-bleed + fallback estático + RenderTexture 3D transparente + placas flutuantes
            _partyStageViewport = new VisualElement { name = "party_formation_3d_viewport" };
            _partyStageViewport.AddToClassList("pd-party-stage-viewport");
            _partyStageAppliedHeight = 0f;

            // Camada 0 (Fallback estático instantâneo — evita tela preta durante prepareCompleted ou caso vídeo falhe)
            var bgLayer = new VisualElement { name = "party_formation_bg_art", pickingMode = PickingMode.Ignore };
            bgLayer.AddToClassList("pd-party-stage-bg");
            var bgTex = Resources.Load<Texture2D>(PartyStageBackdropResource);
            if (bgTex != null) bgLayer.style.backgroundImage = new StyleBackground(bgTex);
            _partyStageViewport.Add(bgLayer);

            // Camada 1 (Vídeo cósmico AAA em loop mudo 60 FPS full-bleed scale-and-crop, fade-in suave após prepareCompleted)
            _partyBackdropVideoImage = new Image
            {
                name = "party_formation_bg_video",
                image = stage.BackdropVideoTexture,
                scaleMode = ScaleMode.ScaleAndCrop,
                pickingMode = PickingMode.Ignore
            };
            _partyBackdropVideoImage.AddToClassList("pd-party-stage-video");
            _partyBackdropVideoImage.style.opacity = stage.IsUsingStaticBackdropFallback ? 0f : stage.BackdropVideoOpacity;
            _partyStageViewport.Add(_partyBackdropVideoImage);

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

            // Brasão AAA centralizado no topo do Palco 3D exibindo exclusivamente o Poder de Combate Total do grupo
            var powerBanner = new VisualElement { name = "party_total_power_banner", pickingMode = PickingMode.Ignore };
            powerBanner.AddToClassList("pd-party-power-banner");

            var powerCrest = new VisualElement
            {
                name = "party_squad_power_crest",
                pickingMode = PickingMode.Position,
                tooltip = "Poder de Combate Total somado de todos os heróis ativos na formação 3D."
            };
            powerCrest.AddToClassList("pd-party-power-crest");
            powerCrest.AddToClassList("pd-has-art-bg");
            var crestTex = Resources.Load<Texture2D>(PartyTotalPowerFrameResource);
            if (crestTex != null) powerCrest.style.backgroundImage = new StyleBackground(crestTex);
            else CosmicOrnateUi.Frame(powerCrest, CosmicOrnateStyle.Plate, 1f);

            _partySquadPowerKickerLabel = new Label("PODER DE COMBATE TOTAL")
            {
                name = "party_squad_power_kicker",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            _partySquadPowerKickerLabel.AddToClassList("pd-party-power-kicker");

            _partySquadPowerLabel = new Label("0")
            {
                name = "party_squad_power_label",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            _partySquadPowerLabel.AddToClassList("pd-party-power-value");

            powerCrest.Add(_partySquadPowerKickerLabel);
            powerCrest.Add(_partySquadPowerLabel);
            powerBanner.Add(powerCrest);
            _partyStageViewport.Add(powerBanner);

            var hintBar = new VisualElement { pickingMode = PickingMode.Ignore };
            hintBar.AddToClassList("pd-party-stage-hint-bar");
            _partyFormationSubtitleLabel = new Label("✦ CLIQUE NO PERSONAGEM 3D · ARRASTE P/ GIRAR · FORMAÇÕES E RESERVA NO PAINEL AO LADO")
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

            // Coluna direita: card do herói + ações + abas (Formações / Reserva / Comando) — tudo ao lado do palco, sem rolar a página.
            _partyInspectorCol = new VisualElement { name = "party_character_inspector_panel" };
            _partyInspectorCol.AddToClassList("pd-party-inspector-col");

            var frameArt = new VisualElement { name = "party_inspector_frame_art", pickingMode = PickingMode.Ignore };
            frameArt.AddToClassList("pd-party-inspector-frame");
            var frameTex = Resources.Load<Texture2D>(PartyInspectorFrameResource);
            if (frameTex != null) frameArt.style.backgroundImage = new StyleBackground(frameTex);
            _partyInspectorCol.Add(frameArt);

            // Parte fixa (card do herói, ações e abas) + corpo rolável só da aba ativa.
            _partyInspectorFixedHost = new VisualElement { name = "party_inspector_fixed_host" };
            _partyInspectorFixedHost.AddToClassList("pd-pi-fixed");
            _partyInspectorCol.Add(_partyInspectorFixedHost);

            var inspectorScroll = new ScrollView(ScrollViewMode.Vertical) { name = "party_inspector_scroll" };
            inspectorScroll.AddToClassList("pd-party-inspector-scroll");
            inspectorScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            inspectorScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _partyInspectorScrollHost = inspectorScroll.contentContainer;
            _partyInspectorCol.Add(inspectorScroll);

            heroDeck.Add(_partyInspectorCol);
            _partyHeroDeck = heroDeck;
            pageContent.Add(heroDeck);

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
                    $"Espaço {slot + 1} livre na formação — abra a aba Reserva ao lado para ativar um aliado aqui.",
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

            // 1) Atualiza brasão centralizado de Poder de Combate Total no topo do palco 3D
            int totalPower = 0;
            for (int i = 0; i < activeSquad.Count; i++)
                if (activeSquad[i] != null) totalPower += CombatPowerCalculator.Compute(activeSquad[i]);

            bool isPt = UiLang == GameLanguage.BR || UiLang == GameLanguage.PT;
            if (_partySquadPowerKickerLabel != null)
                _partySquadPowerKickerLabel.text = LocalizationCatalog.TranslateText("PODER DE COMBATE TOTAL", UiLang);

            if (_partySquadPowerLabel != null)
                _partySquadPowerLabel.text = CombatPowerCalculator.Format(totalPower, isPt);

            if (_partyFormationSubtitleLabel != null)
                _partyFormationSubtitleLabel.text = $"✦ {formProfile.TitlePt.ToUpperInvariant()} ({formProfile.ShortSummaryPt}) · ARRASTE P/ GIRAR";

            // 2) Sincroniza o palco 3D (personagens em Reserva somem imediatamente daqui!) e placas flutuantes
            if (_partyFormationStage != null)
            {
                bool isFemale = session != null && session.Journey != null && session.Journey.HeroIsFemale;
                _partyFormationStage.SyncSquad(activeSquad, formation, _unit != null ? _unit.UnitId : string.Empty, isFemale, session?.Avatar);
            }
            RebuildPartyFloatingNameplates(session, activeSquad, formation);

            // 3) Coluna direita: card do herói + ações + abas (Formações / Reserva / Comando)
            RebuildPartyRightColumn(session, activeSquad, formation);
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
                cardBtn.AddToClassList("pd-pi-form-card");
                if (isSelected) cardBtn.AddToClassList("pd-party-form-card--active");
                cardBtn.tooltip = $"{prof.TitlePt} — {prof.TaglinePt}";
                CosmicOrnateUi.Frame(cardBtn, CosmicOrnateStyle.Card, isSelected ? 1f : 0f);

                var thumb = new VisualElement { pickingMode = PickingMode.Ignore };
                thumb.AddToClassList("pd-party-form-thumb");
                var mapTex = Resources.Load<Texture2D>(prof.MapTextureResource);
                if (mapTex != null) thumb.style.backgroundImage = new StyleBackground(mapTex);
                if (isSelected)
                {
                    var ribbon = new Label("★ ATIVA") { pickingMode = PickingMode.Ignore };
                    ribbon.AddToClassList("pd-party-form-active-ribbon");
                    thumb.Add(ribbon);
                }
                cardBtn.Add(thumb);

                var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
                textCol.AddToClassList("pd-pi-form-text");

                var archLbl = new Label(prof.ArchetypeBadgePt) { pickingMode = PickingMode.Ignore };
                archLbl.AddToClassList("pd-party-form-card-arch");
                textCol.Add(archLbl);

                var titleLbl = new Label(isSelected ? $"✦ {prof.TitlePt}" : prof.TitlePt) { pickingMode = PickingMode.Ignore };
                titleLbl.AddToClassList("pd-party-form-card-title");
                textCol.Add(titleLbl);

                var sumLbl = new Label(prof.ShortSummaryPt) { pickingMode = PickingMode.Ignore };
                sumLbl.AddToClassList("pd-party-form-card-summary");
                textCol.Add(sumLbl);
                cardBtn.Add(textCol);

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

                pin.tooltip = occupant != null ? $"{occupant.Name} · {pose.SlotLabelPt}" : $"Vaga {i + 1} livre · {pose.SlotLabelPt}";
                pin.style.left = Length.Percent(Mathf.Clamp(nx * 100f - 3.4f, 1f, 93f));
                pin.style.top = Length.Percent(Mathf.Clamp(ny * 100f - 8f, 18f, 80f));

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
                        SetPartyRightTab(1);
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
            var prosConsRow = new VisualElement();
            prosConsRow.AddToClassList("pd-pi-proscons");
            prosConsRow.Add(prosBox);
            prosConsRow.Add(consBox);
            brief.Add(prosConsRow);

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
                            $"Vaga {capturedSlot + 1} ({pose.SlotLabelPt}) aberta — ative um aliado na aba Reserva.",
                            CombatFeedbackStyle.AchievementToast,
                            2.2f);
                        SetPartyRightTab(1);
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
                // Evita sobrepor o brasão centralizado de Poder de Combate Total no topo do palco 3D (412x106 @ top=10)
                const float crestHalfW = 214f;
                bool overlapsCenterCrestX = (px + plateW) > (w * 0.5f - crestHalfW) && px < (w * 0.5f + crestHalfW);
                float minTopY = overlapsCenterCrestX ? 122f : 10f;
                float py = Mathf.Clamp(anchorY, minTopY, Mathf.Max(minTopY, h - plateH - 46f));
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
                _partyReserveCountTag.text = $"{reserveCount} NA RESERVA · {freeSlots} {(freeSlots == 1 ? "VAGA" : "VAGAS")}";

            if (reserve == null || reserveCount == 0)
            {
                // Vazio: as vagas livres aparecem como slots com moldura e silhueta, em vez de um parágrafo.
                var emptyBox = new VisualElement { name = "party_reserve_empty_box" };
                emptyBox.AddToClassList("pd-pi-res-empty");
                var slotRow = new VisualElement();
                slotRow.AddToClassList("pd-pi-slot-row");
                int slotsToShow = Mathf.Clamp(freeSlots, 1, GameSession.MaxActivePartySize);
                for (int s = 0; s < slotsToShow; s++)
                {
                    var slot = new VisualElement { pickingMode = PickingMode.Ignore };
                    slot.AddToClassList("pd-pi-slot");
                    CosmicOrnateUi.Frame(slot, CosmicOrnateStyle.Card, 0f, 0.35f);
                    var sil = new VisualElement { pickingMode = PickingMode.Ignore };
                    sil.AddToClassList("pd-pi-sil");
                    var silHead = new VisualElement { pickingMode = PickingMode.Ignore };
                    silHead.AddToClassList("pd-pi-sil-head");
                    var silBody = new VisualElement { pickingMode = PickingMode.Ignore };
                    silBody.AddToClassList("pd-pi-sil-body");
                    sil.Add(silHead);
                    sil.Add(silBody);
                    slot.Add(sil);
                    var slotLbl = new Label("VAGA LIVRE") { pickingMode = PickingMode.Ignore };
                    slotLbl.AddToClassList("pd-pi-slot-label");
                    slot.Add(slotLbl);
                    slotRow.Add(slot);
                }
                emptyBox.Add(slotRow);
                var emptyLbl = new Label("Nenhum herói na reserva.") { pickingMode = PickingMode.Ignore };
                emptyLbl.AddToClassList("pd-pi-res-empty-lbl");
                emptyBox.Add(emptyLbl);
                _partyReserveRowHost.Add(emptyBox);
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
                card.AddToClassList("pd-pi-res-card");
                if (isSelected) card.AddToClassList("pd-party-reserve-card--selected");
                CosmicOrnateUi.Frame(card, CosmicOrnateStyle.Card, isSelected ? 1f : 0f);

                var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
                topRow.AddToClassList("pd-pi-res-top");

                // Miniatura real do herói (mesma fonte do retrato do avatar/companheiro no resto do jogo).
                var port = new VisualElement { pickingMode = PickingMode.Ignore };
                port.AddToClassList("pd-party-reserve-portrait");
                port.AddToClassList("pd-pi-res-portrait");
                var pTex = ResolvePartyPortraitTexture(session, u, -1);
                if (pTex != null) port.style.backgroundImage = new StyleBackground(pTex);
                var lvl = new Label(u.Level.ToString()) { pickingMode = PickingMode.Ignore };
                lvl.AddToClassList("pd-pi-level-gem");
                port.Add(lvl);
                topRow.Add(port);

                var info = new VisualElement { pickingMode = PickingMode.Ignore };
                info.AddToClassList("pd-party-reserve-info");
                var nLbl = new Label(u.Name) { pickingMode = PickingMode.Ignore };
                nLbl.AddToClassList("pd-party-reserve-name");
                var cLbl = new Label($"Nv.{u.Level} · {ResolvePartyClassTitle(u)}") { pickingMode = PickingMode.Ignore };
                cLbl.AddToClassList("pd-party-reserve-sub");
                var pcLbl = new Label($"PC {CombatPowerCalculator.Compute(u)}") { pickingMode = PickingMode.Ignore };
                pcLbl.AddToClassList("pd-pi-res-pc");
                info.Add(nLbl);
                info.Add(cLbl);
                info.Add(pcLbl);
                topRow.Add(info);
                card.Add(topRow);

                float hpFrac = u.MaxHp > 0 ? Mathf.Clamp01((float)u.CurrentHp / u.MaxHp) : 1f;
                var hpBar = new VisualElement { pickingMode = PickingMode.Ignore };
                hpBar.AddToClassList("pd-party-mini-bar");
                var hpFill = new VisualElement { pickingMode = PickingMode.Ignore };
                hpFill.AddToClassList("pd-party-mini-hp-fill");
                hpFill.style.width = Length.Percent(hpFrac * 100f);
                hpBar.Add(hpFill);
                card.Add(hpBar);

                float mpFrac = u.MaxMp > 0 ? Mathf.Clamp01((float)u.CurrentMp / u.MaxMp) : 1f;
                var mpBar = new VisualElement { pickingMode = PickingMode.Ignore };
                mpBar.AddToClassList("pd-party-mini-bar");
                var mpFill = new VisualElement { pickingMode = PickingMode.Ignore };
                mpFill.AddToClassList("pd-party-mini-mp-fill");
                mpFill.style.width = Length.Percent(mpFrac * 100f);
                mpBar.Add(mpFill);
                card.Add(mpBar);

                var actBtn = new Button(() =>
                {
                    var currentActive = ResolveActivePartyList(session);
                    ActionResult res;
                    if (currentActive.Count >= GameSession.MaxActivePartySize
                        && _unit != null
                        && session.IsUnitActiveInParty(_unit.UnitId)
                        && currentActive.Count > 0
                        && !string.Equals(currentActive[0].UnitId, _unit.UnitId, StringComparison.OrdinalIgnoreCase))
                    {
                        res = session.TrySwapActiveAndReserveUnit(_unit.UnitId, captured.UnitId);
                    }
                    else
                    {
                        res = session.SetUnitActiveInParty(captured.UnitId, true);
                    }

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
                    text = ResolveActivePartyList(session).Count >= GameSession.MaxActivePartySize ? "⇄ SUBSTITUIR" : "+ ATIVAR"
                };
                actBtn.AddToClassList("pd-party-action-btn");
                actBtn.AddToClassList("pd-party-action-btn--activate");
                actBtn.AddToClassList("pd-pi-res-activate");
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
            if (_partyInspectorScrollHost == null || _partyInspectorFixedHost == null) return;
            _partyInspectorFixedHost.Clear();
            _partyInspectorScrollHost.Clear();

            var unit = _unit ?? (activeSquad.Count > 0 ? activeSquad[0] : null);
            if (unit == null) return;

            int activeIdx = activeSquad.FindIndex(x => x != null && (ReferenceEquals(x, unit) || string.Equals(x.UnitId, unit.UnitId, StringComparison.OrdinalIgnoreCase)));
            bool isActive = activeIdx >= 0;
            bool isLeader = activeIdx == 0;

            // 1) Card do herói: retrato grande emoldurado + nome/status/classe + barras HP/MP legíveis
            var hdr = new VisualElement { name = "party_inspector_hero_header" };
            hdr.AddToClassList("pd-party-hero-hdr");
            CosmicOrnateUi.Frame(hdr, CosmicOrnateStyle.Card);

            var headRow = new VisualElement();
            headRow.AddToClassList("pd-pi-head-row");

            var portraitBox = new VisualElement { name = "party_inspector_portrait" };
            portraitBox.AddToClassList("pd-party-portrait-box");
            Texture2D portraitTex = ResolvePartyPortraitTexture(session, unit, activeIdx);
            if (portraitTex != null) portraitBox.style.backgroundImage = new StyleBackground(portraitTex);
            var lvlGem = new Label(unit.Level.ToString()) { name = "party_inspector_level_gem", pickingMode = PickingMode.Ignore };
            lvlGem.AddToClassList("pd-pi-level-gem");
            portraitBox.Add(lvlGem);
            headRow.Add(portraitBox);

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

            var roleLbl = new Label($"Nível {unit.Level} · {ResolvePartyClassTitle(unit)}");
            roleLbl.AddToClassList("pd-party-hero-role");
            meta.Add(roleLbl);

            var barsCol = new VisualElement();
            barsCol.AddToClassList("pd-pi-bars");
            float hpPct = unit.MaxHp > 0 ? Mathf.Clamp01((float)unit.CurrentHp / unit.MaxHp) * 100f : 100f;
            barsCol.Add(BuildPartyVitalProgressBar($"HP  {unit.CurrentHp}/{unit.MaxHp}", hpPct, "pd-party-bar-fill--hp"));
            float mpPct = unit.MaxMp > 0 ? Mathf.Clamp01((float)unit.CurrentMp / unit.MaxMp) * 100f : 100f;
            barsCol.Add(BuildPartyVitalProgressBar($"MP  {unit.CurrentMp}/{unit.MaxMp}", mpPct, "pd-party-bar-fill--mp"));
            meta.Add(barsCol);
            headRow.Add(meta);
            hdr.Add(headRow);
            _partyInspectorFixedHost.Add(hdr);

            // 2) Ações do personagem: grade uniforme (mesma largura, texto com ícone)
            var actionsSec = new VisualElement { name = "party_inspector_actions_section" };
            actionsSec.AddToClassList("pd-pi-actions");

            Button MakeAct(string btnName, string text, bool selected, Action onClick)
            {
                var b = new Button(() => onClick?.Invoke()) { name = btnName, text = text };
                b.AddToClassList("pd-party-action-btn");
                b.AddToClassList("pd-pi-act");
                if (selected) b.AddToClassList("pd-party-action-btn--gold");
                CosmicOrnateUi.DressButton(b, CosmicOrnateStyle.Button,
                    selected ? new Color(1f, 0.94f, 0.70f) : new Color(0.86f, 0.95f, 1f), 10.5f, selected ? 1f : 0f);
                return b;
            }

            // Atalhos EQUIP./ATRIBUTOS/MAGIAS/PROFISSÕES removidos daqui: seguem acessíveis pela barra de abas da Ficha.
            actionsSec.Add(BuildAutoEvolutionButton("btn_party_open_autolevel",
                unit.AutoLevelUpEnabled,
                unit.AutoLevelUpEnabled ? ExperienceSystem.GetAutoLevelUpDestinyTitle(unit.AutoLevelUpDestiny, UiLang) : string.Empty,
                OpenAutoLevelUpDestinyModal));

            if (!isLeader && session != null)
            {
                if (isActive && activeSquad.Count > 2)
                {
                    if (activeIdx > 1)
                    {
                        var prevBtn = MakeAct("btn_party_slot_prev", "◄ POSIÇÃO", false, () =>
                        {
                            if (session.MoveActivePartySlot(unit.UnitId, -1))
                                RefreshPartyManagementUI();
                        });
                        prevBtn.AddToClassList("pd-pi-act--half");
                        actionsSec.Add(prevBtn);
                    }
                    if (activeIdx < activeSquad.Count - 1)
                    {
                        var nextBtn = MakeAct("btn_party_slot_next", "POSIÇÃO ►", false, () =>
                        {
                            if (session.MoveActivePartySlot(unit.UnitId, +1))
                                RefreshPartyManagementUI();
                        });
                        nextBtn.AddToClassList("pd-pi-act--half");
                        actionsSec.Add(nextBtn);
                    }
                }

                string capturedUnitId = unit.UnitId;
                bool capturedWasActive = isActive;
                float lockRemainSec = 0f;
                bool hasCdLock = isActive && unit.GetLongestActiveCooldown(out _, out lockRemainSec);
                string toggleLabel = isActive
                    ? (hasCdLock
                        ? $"⏳ EM RECARGA ({CombatUnitState.FormatCooldownDuration(lockRemainSec)})"
                        : "⬇ COLOCAR EM RESERVA")
                    : (activeSquad.Count >= GameSession.MaxActivePartySize
                        ? "⇄ TROCAR COM O ÚLTIMO ATIVO"
                        : "⬆ ATIVAR NA FORMAÇÃO 3D");
                var toggleBtn = new Button(() =>
                {
                    ActionResult res;
                    if (!capturedWasActive && activeSquad.Count >= GameSession.MaxActivePartySize && activeSquad.Count > 1)
                    {
                        var lastNonLeader = activeSquad[activeSquad.Count - 1];
                        res = session.TrySwapActiveAndReserveUnit(lastNonLeader.UnitId, capturedUnitId);
                    }
                    else
                    {
                        res = session.SetUnitActiveInParty(capturedUnitId, !capturedWasActive);
                    }
                    if (!string.IsNullOrEmpty(res.Message))
                        _feedback?.ShowToast(res.Message, res.Ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.6f);

                    if (res.Ok)
                    {
                        if (capturedWasActive)
                        {
                            // Saiu para a Reserva: mantém o personagem visível no inspetor como RESERVA (com botão ⬆ ATIVAR)
                            // ou foca o líder caso não esteja mais no roster
                            var moved = session.FindRosterUnit(capturedUnitId);
                            var updatedActive = ResolveActivePartyList(session);
                            _unit = moved ?? (updatedActive.Count > 0 ? updatedActive[0] : _unit);
                            SyncHeroStageToCurrentUnit();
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
                    text = toggleLabel
                };
                toggleBtn.AddToClassList("pd-party-action-btn");
                toggleBtn.AddToClassList(isActive ? "pd-party-action-btn--reserve" : "pd-party-action-btn--activate");
                toggleBtn.AddToClassList("pd-pi-act--full");
                actionsSec.Add(toggleBtn);
            }
            _partyInspectorFixedHost.Add(actionsSec);

            // 3) Abas: Formações · Reserva · Comando/IA
            var tabBar = new VisualElement { name = "party_inspector_tabs" };
            tabBar.AddToClassList("pd-pi-tabs");
            int reserveTotal = session != null && session.ReserveSquad != null ? session.ReserveSquad.Count : 0;
            string[] tabText = { "✦ FORMAÇÕES", $"◈ RESERVA ({reserveTotal})", isLeader ? "❖ COMANDO" : "❖ IA BOT" };
            string[] tabName = { "btn_party_tab_formations", "btn_party_tab_reserve", "btn_party_tab_command" };
            for (int t = 0; t < 3; t++)
            {
                int capturedTab = t;
                bool on = _partyRightTab == t;
                var tb = new Button(() => { if (_partyRightTab != capturedTab) SetPartyRightTab(capturedTab); })
                {
                    name = tabName[t],
                    text = tabText[t]
                };
                tb.AddToClassList("pd-pi-tab");
                if (on) tb.AddToClassList("pd-pi-tab--on");
                CosmicOrnateUi.DressButton(tb, CosmicOrnateStyle.Pill,
                    on ? new Color(1f, 0.93f, 0.66f) : new Color(0.70f, 0.90f, 1f), 10.5f, on ? 1f : 0f);
                tabBar.Add(tb);
            }
            _partyInspectorFixedHost.Add(tabBar);

            // Painéis das abas (só o ativo aparece; o corpo rola sozinho se faltar altura)
            var paneForm = BuildPartyTacticsPaneShell();
            var paneRes = BuildPartyReservePaneShell();
            paneForm.style.display = _partyRightTab == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            paneRes.style.display = _partyRightTab == 1 ? DisplayStyle.Flex : DisplayStyle.None;
            _partyInspectorScrollHost.Add(paneForm);
            _partyInspectorScrollHost.Add(paneRes);

            // 3) Seção: Console Completo de IA com Seleção Visual 100% Destacada
            var aiSec = new VisualElement { name = "party_ai_console_section" };
            aiSec.AddToClassList("pd-party-section");

            if (isLeader)
            {
                var leaderHint = new Label("Você comanda o Líder. Clique num aliado no palco 3D para ajustar a IA dele.");
                leaderHint.AddToClassList("pd-party-ai-desc");
                aiSec.Add(leaderHint);

                var orderLbl = new Label("ORDEM RÁPIDA · TODOS OS ALIADOS");
                orderLbl.AddToClassList("pd-party-ai-sublabel");
                aiSec.Add(orderLbl);

                var globalGrid = new VisualElement();
                globalGrid.AddToClassList("pd-party-ai-grid");
                globalGrid.AddToClassList("pd-pi-cmd-grid");
                PartnerAiMode[] modes = { PartnerAiMode.Aggressive, PartnerAiMode.Defensive, PartnerAiMode.Passive, PartnerAiMode.Follow };
                for (int m = 0; m < modes.Length; m++)
                {
                    var capturedMode = modes[m];
                    bool allMatch = session != null && session.Chapter01Trilogy != null && session.Chapter01Trilogy.PartnerAi.Mode == capturedMode;
                    var btn = CreatePartyAiChip($"btn_party_all_mode_{capturedMode}", PartnerAiLabels.Mode(capturedMode).ToUpperInvariant(), allMatch, () =>
                    {
                        session?.ApplyPartyWideAiMode(capturedMode);
                        _partyFormationStage?.PlayPartyWideAttitudeReaction(capturedMode);
                        _feedback?.ShowToast($"Ordem do grupo: Todos em modo {PartnerAiLabels.Mode(capturedMode)}!", CombatFeedbackStyle.AchievementToast, 2.0f);
                        RefreshPartyManagementUI();
                    });
                    btn.AddToClassList("pd-pi-cmd");
                    btn.tooltip = $"Todos os aliados: {PartnerAiLabels.Mode(capturedMode)}";
                    globalGrid.Add(btn);
                }
                aiSec.Add(globalGrid);

                if (activeSquad.Count > 1)
                {
                    var allyListLbl = new Label("ALIADOS NA FORMAÇÃO · CLIQUE PARA EDITAR A IA");
                    allyListLbl.AddToClassList("pd-party-ai-sublabel");
                    aiSec.Add(allyListLbl);

                    var allyRow = new VisualElement();
                    allyRow.AddToClassList("pd-pi-ally-grid");
                    for (int i = 1; i < activeSquad.Count; i++)
                    {
                        var ally = activeSquad[i];
                        if (ally == null) continue;
                        int allySlot = i;
                        var allyAi = session != null ? session.GetPartnerAiSettings(ally.UnitId) : new PartnerAiSettings();
                        var allyBtn = new Button(() => SelectPartyFormationMember(allySlot, ally.UnitId))
                        {
                            name = $"btn_party_pick_ally_{ally.UnitId}",
                            text = string.Empty
                        };
                        allyBtn.AddToClassList("pd-pi-ally");
                        var allyPort = new VisualElement { pickingMode = PickingMode.Ignore };
                        allyPort.AddToClassList("pd-pi-ally-portrait");
                        var allyTex = ResolvePartyPortraitTexture(session, ally, i);
                        if (allyTex != null) allyPort.style.backgroundImage = new StyleBackground(allyTex);
                        allyBtn.Add(allyPort);
                        var allyInfo = new VisualElement { pickingMode = PickingMode.Ignore };
                        allyInfo.AddToClassList("pd-pi-ally-info");
                        var allyName = new Label(ally.Name) { pickingMode = PickingMode.Ignore };
                        allyName.AddToClassList("pd-pi-ally-name");
                        var allySub = new Label($"Nv.{ally.Level} · {PartnerAiLabels.ModeShort(allyAi.Mode)}") { pickingMode = PickingMode.Ignore };
                        allySub.AddToClassList("pd-pi-ally-sub");
                        allyInfo.Add(allyName);
                        allyInfo.Add(allySub);
                        allyBtn.Add(allyInfo);
                        allyRow.Add(allyBtn);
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
                        if (activeIdx >= 0)
                            _partyFormationStage?.PlayAttitudeReaction(activeIdx, cm);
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

            aiSec.AddToClassList("pd-pi-pane");
            aiSec.style.display = _partyRightTab == 2 ? DisplayStyle.Flex : DisplayStyle.None;
            _partyInspectorScrollHost.Add(aiSec);
        }

        // =========================================================================
        // COLUNA DIREITA: abas (Formações / Reserva / Comando) e utilitários de layout
        // =========================================================================
        private void SetPartyRightTab(int tab)
        {
            int clamped = Mathf.Clamp(tab, 0, 2);
            _partyRightTab = clamped;
            var session = ResolveSession();
            var squad = ResolveActivePartyList(session);
            PartyFormationKind formation = session != null
                ? session.ActivePartyFormation
                : (_partyFormationStage != null ? _partyFormationStage.ActiveFormation : PartyFormationKind.VanguardWedge);
            RebuildPartyRightColumn(session, squad, formation);
        }

        /// <summary>Recria a coluna direita inteira: o inspetor cria os painéis das abas e os outros dois métodos os preenchem.</summary>
        private void RebuildPartyRightColumn(GameSession session, List<CombatUnitState> squad, PartyFormationKind formation)
        {
            RebuildPartyInspectorPanel(session, squad);
            RebuildPartyFormationTacticsSection(session, squad, formation);
            RebuildPartyReserveRow(session);
        }

        private VisualElement BuildPartyTacticsPaneShell()
        {
            _partyTacticsSection = new VisualElement { name = "party_formation_tactical_section" };
            _partyTacticsSection.AddToClassList("pd-pi-pane");

            var head = new VisualElement();
            head.AddToClassList("pd-pi-pane-head");
            var title = new Label("CENTRAL TÁTICA DE FORMAÇÕES")
            {
                tooltip = "Mapa de posicionamento, vantagens e desvantagens de cada formação."
            };
            title.AddToClassList("pd-pi-pane-title");
            var tag = new Label("✦ BÔNUS EM COMBATE");
            tag.AddToClassList("pd-pi-pane-tag");
            head.Add(title);
            head.Add(tag);
            _partyTacticsSection.Add(head);

            _partyFormCardsRow = new VisualElement { name = "party_formation_presets_bar" };
            _partyFormCardsRow.AddToClassList("pd-pi-form-grid");
            _partyTacticsSection.Add(_partyFormCardsRow);

            _partyHolomapHost = new VisualElement { name = "party_formation_holomap_host" };
            _partyTacticsSection.Add(_partyHolomapHost);
            return _partyTacticsSection;
        }

        private VisualElement BuildPartyReservePaneShell()
        {
            _partyReserveSection = new VisualElement { name = "party_reserve_section" };
            _partyReserveSection.AddToClassList("pd-pi-pane");

            var head = new VisualElement();
            head.AddToClassList("pd-pi-pane-head");
            var title = new Label("ELENCO EM RESERVA")
            {
                tooltip = "Heróis na reserva saem do palco e do campo, mantendo equipamento e progresso. Ative-os para devolvê-los à formação."
            };
            title.AddToClassList("pd-pi-pane-title");
            _partyReserveCountTag = new Label("0 NA RESERVA") { name = "party_reserve_count_tag" };
            _partyReserveCountTag.AddToClassList("pd-pi-pane-tag");
            head.Add(title);
            head.Add(_partyReserveCountTag);
            _partyReserveSection.Add(head);

            var hint = new Label("Fora do campo até serem ativados · clique no cartão para inspecionar.");
            hint.AddToClassList("pd-pi-pane-hint");
            _partyReserveSection.Add(hint);

            _partyReserveRowHost = new VisualElement { name = "party_reserve_row_host" };
            _partyReserveRowHost.AddToClassList("pd-pi-reserve-grid");
            _partyReserveSection.Add(_partyReserveRowHost);
            return _partyReserveSection;
        }

        private static string ResolvePartyClassTitle(CombatUnitState unit)
        {
            if (unit == null) return "Herdeiro de ANU";
            var arcanaDef = !string.IsNullOrEmpty(unit.ArcanaClassId) ? AetherChroniclesCatalog.GetClass(unit.ArcanaClassId) : null;
            var profProfile = !string.IsNullOrEmpty(unit.ArcanaClassId) ? ArcanaProfessionCatalog.GetProfile(unit.ArcanaClassId) : null;
            if (arcanaDef != null && !string.IsNullOrEmpty(arcanaDef.Name)) return arcanaDef.Name;
            if (profProfile != null && !string.IsNullOrEmpty(profProfile.RoleTitlePt)) return profProfile.RoleTitlePt;
            return "Herdeiro de ANU";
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

        private static Texture2D ResolvePartyPortraitTexture(GameSession session, CombatUnitState unit, int squadSlot)
        {
            if (unit == null) return null;
            bool isFemale = session != null && session.Journey != null && session.Journey.HeroIsFemale;
            string pid = session != null ? session.HeroPortraitId : string.Empty;
            // Mesma regra do palco 3D: o avatar do jogador usa SEMPRE o retrato do corpo escolhido na criação.
            string resolvedKey = PartyPortraitResolver.ResolveKey(unit, pid, isFemale, session != null ? session.Avatar : null, squadSlot);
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
