using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI.CharacterCreation
{
    /// <summary>
    /// Componente modular AAA da Tela de Criação de Avatar responsável por:
    /// 1) <b>Dock / Lista Vertical Externa de Habilidades</b> (<c>cc_external_skills_dock</c>) montada FORA do Modal Direito,
    ///    acoplada ao seu flanco esquerdo sem cobrir o herói 3D central nem o rodapé, listando todas as habilidades reais da classe G1 selecionada;
    /// 2) <b>Modal Alert Cósmico 100% Personalizado AAA</b> (<c>cc_skill_detail_alert_modal</c>) aberto no hover (<see cref="PointerEnterEvent"/>)
    ///    ou foco de teclado/gamepad (<see cref="FocusInEvent"/>) com moldura 9-slice exclusiva, medalhão orbital, tipografia
    ///    <c>PlanetDiscoverCosmicTitle</c>, pílulas de MP / CT / Recarga / Tipo / Elemento / Alcance, descrição tática completa,
    ///    escalamento, efeitos de status e nota de sinergia da classe — com clamp inteligente para nunca sair da tela.
    /// </summary>
    public sealed class AvatarCreationSkillAlertView
    {
        public const float DefaultAlertWidth = 486f;
        public const float DefaultAlertHeight = 426f;
        public const float DockGapFromRightModal = 12f;

        private readonly VisualElement _root;
        private readonly List<AvatarCreationSkillCardData> _classSkills = new List<AvatarCreationSkillCardData>(8);
        private readonly List<Button> _skillItemButtons = new List<Button>(8);

        // Texturas exclusivas AAA em Resources/Textures/UI/CharacterCreation/
        private Texture2D _texAlertFrame;
        private Texture2D _texMedallion;
        private Texture2D _texDockFrame;
        private Texture2D _texDivDiamond;

        // Dock Externa
        private VisualElement _dockRoot;
        private Label _dockTitleLbl;
        private Label _dockClassSubLbl;
        private VisualElement _dockListContainer;
        private Label _dockHintLbl;
        private SkillsDockConnectorElement _dockConnector;

        // Modal Alert Personalizado AAA
        private VisualElement _alertRoot;
        private SkillAlertBackdropFxElement _alertBackdropFx;
        private VisualElement _alertFrameOverlay;
        private VisualElement _alertMedallionHalo;
        private Image _alertIconImage;
        private VisualElement _alertMedallionRing;
        private Label _alertSlotBadgeLbl;
        private Label _alertKickerLbl;
        private Label _alertTitleLbl;
        private Label _alertSubtitleLbl;
        private Label _alertPillMp;
        private Label _alertPillCt;
        private Label _alertPillCd;
        private Label _alertPillType;
        private Label _alertPillElem;
        private Label _alertPillRange;
        private Label _alertDescHeaderLbl;
        private Label _alertDescValLbl;
        private Label _alertVfxValLbl;
        private Label _alertScalingHeaderLbl;
        private Label _alertScalingValLbl;
        private Label _alertStatusHeaderLbl;
        private Label _alertStatusValLbl;
        private Label _alertSynergyHeaderLbl;
        private Label _alertSynergyValLbl;

        private AvatarCreationSkillCardData _activeSkill;
        private VisualElement _activeAnchor;
        private int _activeSkillIndex = -1;
        private bool _isAlertVisible;
        private bool _isDockFocused;
        private string _currentClassId = "";

        public VisualElement DockElement => _dockRoot;
        public VisualElement AlertModalElement => _alertRoot;
        public bool IsAlertVisible => _isAlertVisible;
        public AvatarCreationSkillCardData ActiveSkillData => _activeSkill;
        public int SkillCount => _classSkills.Count;
        public int ActiveSkillIndex => _activeSkillIndex;
        public string CurrentClassId => _currentClassId;
        public IReadOnlyList<AvatarCreationSkillCardData> CurrentSkills => _classSkills;
        public IReadOnlyList<Button> SkillItemButtons => _skillItemButtons;
        public bool HasCustomAlertFrameTexture => _texAlertFrame != null;
        public bool HasCustomMedallionTexture => _texMedallion != null;
        public bool HasCustomDockFrameTexture => _texDockFrame != null;

        public AvatarCreationSkillAlertView(VisualElement root)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            LoadArtTextures();
            BuildExternalSkillsDock();
            BuildCustomSkillAlertModal();
        }

        private void LoadArtTextures()
        {
            _texAlertFrame = Resources.Load<Texture2D>(AvatarCreationSkillCatalogHelper.AlertFrameResource);
            _texMedallion = Resources.Load<Texture2D>(AvatarCreationSkillCatalogHelper.AlertMedallionResource);
            _texDockFrame = Resources.Load<Texture2D>(AvatarCreationSkillCatalogHelper.SkillsDockFrameResource);
            _texDivDiamond = Resources.Load<Texture2D>(AvatarCreationScreenController.ResourceDir + "divider_diamond");
        }

        // =========================================================================
        // 1. CONSTRUÇÃO DA DOCK EXTERNA VERTICAL DE HABILIDADES (FORA DO MODAL)
        // =========================================================================
        private void BuildExternalSkillsDock()
        {
            _dockRoot = new VisualElement { name = "cc_external_skills_dock" };
            _dockRoot.AddToClassList("cc-ext-skills-dock");
            if (_texDockFrame != null)
            {
                _dockRoot.style.backgroundImage = new StyleBackground(_texDockFrame);
                _dockRoot.style.backgroundColor = Color.clear;
                _dockRoot.style.borderTopWidth = 0;
                _dockRoot.style.borderBottomWidth = 0;
                _dockRoot.style.borderLeftWidth = 0;
                _dockRoot.style.borderRightWidth = 0;
            }

            // Conector luminoso discreto no flanco direito apontando para o Modal de Classes
            _dockConnector = new SkillsDockConnectorElement { name = "cc_skills_dock_connector", pickingMode = PickingMode.Ignore };
            _dockConnector.AddToClassList("cc-ext-skills-connector");
            _dockRoot.Add(_dockConnector);

            // Cabeçalho da Dock
            var header = new VisualElement { name = "cc_skills_dock_header", pickingMode = PickingMode.Ignore };
            header.AddToClassList("cc-ext-skills-header");

            var titleRow = new VisualElement { pickingMode = PickingMode.Ignore };
            titleRow.AddToClassList("cc-ext-skills-title-row");

            var ouros = CosmicUi.CosmicOurosIcon(16f, "cc_skills_dock_ouros");
            ouros.AddToClassList("cc-ext-skills-ouros");
            titleRow.Add(ouros);

            _dockTitleLbl = new Label(AvatarCreationSkillCatalogHelper.TranslateUi("dock_title"))
            {
                name = "cc_skills_dock_title",
                pickingMode = PickingMode.Ignore
            };
            _dockTitleLbl.AddToClassList("cc-ext-skills-title");
            CosmicNameStyle.Apply(_dockTitleLbl, 11.5f);
            titleRow.Add(_dockTitleLbl);
            header.Add(titleRow);

            _dockClassSubLbl = new Label("")
            {
                name = "cc_skills_dock_class_sub",
                pickingMode = PickingMode.Ignore
            };
            _dockClassSubLbl.AddToClassList("cc-ext-skills-sub");
            header.Add(_dockClassSubLbl);

            var hdrRule = new VisualElement { pickingMode = PickingMode.Ignore };
            hdrRule.AddToClassList("cc-ext-skills-divider");
            if (_texDivDiamond != null)
                hdrRule.style.backgroundImage = new StyleBackground(_texDivDiamond);
            header.Add(hdrRule);

            _dockRoot.Add(header);

            // Lista vertical das habilidades reais da classe
            _dockListContainer = new VisualElement { name = "cc_skills_dock_list" };
            _dockListContainer.AddToClassList("cc-ext-skills-list");
            _dockRoot.Add(_dockListContainer);

            // Micro-dica no rodapé
            _dockHintLbl = new Label(AvatarCreationSkillCatalogHelper.TranslateUi("dock_hint"))
            {
                name = "cc_skills_dock_hint",
                pickingMode = PickingMode.Ignore
            };
            _dockHintLbl.AddToClassList("cc-ext-skills-hint");
            _dockRoot.Add(_dockHintLbl);

            _root.Add(_dockRoot);
        }

        // =========================================================================
        // 2. CONSTRUÇÃO DO MODAL ALERT CÓSMICO 100% PERSONALIZADO AAA (NO HOVER)
        // =========================================================================
        private void BuildCustomSkillAlertModal()
        {
            _alertRoot = new VisualElement
            {
                name = "cc_skill_detail_alert_modal",
                pickingMode = PickingMode.Ignore
            };
            _alertRoot.AddToClassList("cc-skill-alert-modal");
            _alertRoot.AddToClassList("cc-skill-alert-modal--hidden");
            _alertRoot.style.display = DisplayStyle.None;

            // Fundo + moldura 9-slice exclusiva gerada via generate_image
            _alertFrameOverlay = new VisualElement
            {
                name = "cc_skill_alert_frame_art",
                pickingMode = PickingMode.Ignore
            };
            _alertFrameOverlay.AddToClassList("cc-skill-alert-frame-art");
            if (_texAlertFrame != null)
            {
                _alertFrameOverlay.style.backgroundImage = new StyleBackground(_texAlertFrame);
                _alertFrameOverlay.style.backgroundColor = Color.clear;
                _alertFrameOverlay.style.borderTopWidth = 0;
                _alertFrameOverlay.style.borderBottomWidth = 0;
                _alertFrameOverlay.style.borderLeftWidth = 0;
                _alertFrameOverlay.style.borderRightWidth = 0;
            }
            _alertRoot.Add(_alertFrameOverlay);

            // Camada Painter2D cósmica (brilho elemental + poeira estelar + cantos vivos em 60 FPS)
            _alertBackdropFx = new SkillAlertBackdropFxElement
            {
                name = "cc_skill_alert_vfx_canvas",
                pickingMode = PickingMode.Ignore
            };
            _alertBackdropFx.AddToClassList("cc-skill-alert-vfx-canvas");
            _alertRoot.Add(_alertBackdropFx);

            // Conteúdo interno calibrado 100% dentro da safe-area da moldura AAA
            var content = new VisualElement
            {
                name = "cc_skill_alert_content",
                pickingMode = PickingMode.Ignore
            };
            content.AddToClassList("cc-skill-alert-content");

            // ---- Cabeçalho: Medalhão orbital com ícone real + Kicker + Título PlanetDiscoverCosmicTitle ----
            var header = new VisualElement { name = "cc_skill_alert_header", pickingMode = PickingMode.Ignore };
            header.AddToClassList("cc-skill-alert-header");

            var medalWrap = new VisualElement { name = "cc_skill_alert_medallion_wrap", pickingMode = PickingMode.Ignore };
            medalWrap.AddToClassList("cc-skill-alert-medallion-wrap");

            _alertMedallionHalo = new VisualElement { pickingMode = PickingMode.Ignore };
            _alertMedallionHalo.AddToClassList("cc-skill-alert-medallion-halo");
            medalWrap.Add(_alertMedallionHalo);

            var iconMask = new VisualElement { pickingMode = PickingMode.Ignore };
            iconMask.AddToClassList("cc-skill-alert-icon-mask");
            _alertIconImage = new Image
            {
                name = "cc_skill_alert_icon",
                scaleMode = ScaleMode.ScaleAndCrop,
                pickingMode = PickingMode.Ignore
            };
            _alertIconImage.AddToClassList("cc-skill-alert-icon");
            iconMask.Add(_alertIconImage);
            medalWrap.Add(iconMask);

            _alertMedallionRing = new VisualElement
            {
                name = "cc_skill_alert_medallion_ring",
                pickingMode = PickingMode.Ignore
            };
            _alertMedallionRing.AddToClassList("cc-skill-alert-medallion-ring");
            if (_texMedallion != null)
                _alertMedallionRing.style.backgroundImage = new StyleBackground(_texMedallion);
            medalWrap.Add(_alertMedallionRing);

            _alertSlotBadgeLbl = new Label("1")
            {
                name = "cc_skill_alert_slot_badge",
                pickingMode = PickingMode.Ignore
            };
            _alertSlotBadgeLbl.AddToClassList("cc-skill-alert-slot-badge");
            medalWrap.Add(_alertSlotBadgeLbl);

            header.Add(medalWrap);

            var titleCol = new VisualElement { pickingMode = PickingMode.Ignore };
            titleCol.AddToClassList("cc-skill-alert-title-col");

            _alertKickerLbl = new Label("") { name = "cc_skill_alert_kicker", pickingMode = PickingMode.Ignore };
            _alertKickerLbl.AddToClassList("cc-skill-alert-kicker");
            titleCol.Add(_alertKickerLbl);

            _alertTitleLbl = new Label("") { name = "cc_skill_alert_title", pickingMode = PickingMode.Ignore };
            _alertTitleLbl.AddToClassList("cc-skill-alert-title");
            CosmicNameStyle.Apply(_alertTitleLbl, 17.5f);
            titleCol.Add(_alertTitleLbl);

            _alertSubtitleLbl = new Label("") { name = "cc_skill_alert_subtitle", pickingMode = PickingMode.Ignore };
            _alertSubtitleLbl.AddToClassList("cc-skill-alert-subtitle");
            titleCol.Add(_alertSubtitleLbl);

            header.Add(titleCol);
            content.Add(header);

            // ---- Pílulas de Telemetria (MP / CT / Recarga / Tipo / Elemento / Alcance) ----
            var pillsRow = new VisualElement { name = "cc_skill_alert_pills_row", pickingMode = PickingMode.Ignore };
            pillsRow.AddToClassList("cc-skill-alert-pills-row");

            _alertPillMp = CreateTelemetryPill("cc_skill_alert_pill_mp", "cc-skill-pill--mp");
            _alertPillCt = CreateTelemetryPill("cc_skill_alert_pill_ct", "cc-skill-pill--ct");
            _alertPillCd = CreateTelemetryPill("cc_skill_alert_pill_cd", "cc-skill-pill--cd");
            _alertPillType = CreateTelemetryPill("cc_skill_alert_pill_type", "cc-skill-pill--type");
            _alertPillElem = CreateTelemetryPill("cc_skill_alert_pill_elem", "cc-skill-pill--elem");
            _alertPillRange = CreateTelemetryPill("cc_skill_alert_pill_range", "cc-skill-pill--range");

            pillsRow.Add(_alertPillMp);
            pillsRow.Add(_alertPillCt);
            pillsRow.Add(_alertPillCd);
            pillsRow.Add(_alertPillType);
            pillsRow.Add(_alertPillElem);
            pillsRow.Add(_alertPillRange);
            content.Add(pillsRow);

            // ---- Divisória Ornamental ----
            var div = new VisualElement { pickingMode = PickingMode.Ignore };
            div.AddToClassList("cc-skill-alert-divider");
            if (_texDivDiamond != null)
                div.style.backgroundImage = new StyleBackground(_texDivDiamond);
            content.Add(div);

            // ---- Descrição Tática Completa ----
            var descBox = new VisualElement { name = "cc_skill_alert_desc_box", pickingMode = PickingMode.Ignore };
            descBox.AddToClassList("cc-skill-alert-section-box");

            _alertDescHeaderLbl = new Label(AvatarCreationSkillCatalogHelper.TranslateUi("sec_tactical_desc"))
            {
                name = "cc_skill_alert_desc_header",
                pickingMode = PickingMode.Ignore
            };
            _alertDescHeaderLbl.AddToClassList("cc-skill-alert-sec-hdr");
            descBox.Add(_alertDescHeaderLbl);

            _alertDescValLbl = new Label("") { name = "cc_skill_alert_desc_val", pickingMode = PickingMode.Ignore };
            _alertDescValLbl.AddToClassList("cc-skill-alert-desc-text");
            descBox.Add(_alertDescValLbl);

            _alertVfxValLbl = new Label("") { name = "cc_skill_alert_vfx_val", pickingMode = PickingMode.Ignore };
            _alertVfxValLbl.AddToClassList("cc-skill-alert-vfx-text");
            descBox.Add(_alertVfxValLbl);
            content.Add(descBox);

            // ---- Escalamento & Efeitos de Status ----
            var metricsRow = new VisualElement { name = "cc_skill_alert_metrics_row", pickingMode = PickingMode.Ignore };
            metricsRow.AddToClassList("cc-skill-alert-metrics-row");

            var scalingCard = new VisualElement { name = "cc_skill_alert_scaling_box", pickingMode = PickingMode.Ignore };
            scalingCard.AddToClassList("cc-skill-alert-metric-card");
            _alertScalingHeaderLbl = new Label(AvatarCreationSkillCatalogHelper.TranslateUi("sec_scaling"))
            {
                pickingMode = PickingMode.Ignore
            };
            _alertScalingHeaderLbl.AddToClassList("cc-skill-alert-sec-hdr");
            _alertScalingValLbl = new Label("") { name = "cc_skill_alert_scaling_val", pickingMode = PickingMode.Ignore };
            _alertScalingValLbl.AddToClassList("cc-skill-alert-metric-val");
            scalingCard.Add(_alertScalingHeaderLbl);
            scalingCard.Add(_alertScalingValLbl);

            var statusCard = new VisualElement { name = "cc_skill_alert_status_box", pickingMode = PickingMode.Ignore };
            statusCard.AddToClassList("cc-skill-alert-metric-card");
            _alertStatusHeaderLbl = new Label(AvatarCreationSkillCatalogHelper.TranslateUi("sec_status"))
            {
                pickingMode = PickingMode.Ignore
            };
            _alertStatusHeaderLbl.AddToClassList("cc-skill-alert-sec-hdr");
            _alertStatusValLbl = new Label("") { name = "cc_skill_alert_status_val", pickingMode = PickingMode.Ignore };
            _alertStatusValLbl.AddToClassList("cc-skill-alert-metric-val");
            statusCard.Add(_alertStatusHeaderLbl);
            statusCard.Add(_alertStatusValLbl);

            metricsRow.Add(scalingCard);
            metricsRow.Add(statusCard);
            content.Add(metricsRow);

            // ---- Nota de Sinergia da Classe ----
            var synergyBox = new VisualElement { name = "cc_skill_alert_synergy_box", pickingMode = PickingMode.Ignore };
            synergyBox.AddToClassList("cc-skill-alert-synergy-box");
            _alertSynergyHeaderLbl = new Label("✦ " + AvatarCreationSkillCatalogHelper.TranslateUi("sec_synergy"))
            {
                name = "cc_skill_alert_synergy_header",
                pickingMode = PickingMode.Ignore
            };
            _alertSynergyHeaderLbl.AddToClassList("cc-skill-alert-synergy-hdr");
            _alertSynergyValLbl = new Label("") { name = "cc_skill_alert_synergy_val", pickingMode = PickingMode.Ignore };
            _alertSynergyValLbl.AddToClassList("cc-skill-alert-synergy-val");
            synergyBox.Add(_alertSynergyHeaderLbl);
            synergyBox.Add(_alertSynergyValLbl);
            content.Add(synergyBox);

            _alertRoot.Add(content);
            _alertRoot.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (_isAlertVisible)
                    PositionAlertNearAnchor(_activeAnchor);
            });
            _root.Add(_alertRoot);
        }

        private static Label CreateTelemetryPill(string name, string modifierClass)
        {
            var pill = new Label("") { name = name, pickingMode = PickingMode.Ignore };
            pill.AddToClassList("cc-skill-alert-pill");
            pill.AddToClassList(modifierClass);
            return pill;
        }

        // =========================================================================
        // 3. ATUALIZAÇÃO DA LISTA EXTERNA POR CLASSE SELECIONADA
        // =========================================================================
        public void RefreshForClass(string arcanaClassId)
        {
            _currentClassId = arcanaClassId ?? "";
            _classSkills.Clear();
            _skillItemButtons.Clear();
            _dockListContainer.Clear();
            _activeSkillIndex = -1;

            // Fecha alerta anterior se estava apontando para skill de outra classe
            if (_isAlertVisible && _activeSkill != null && !_activeSkill.IsClonePathSkill)
                HideSkillAlert();

            var resolved = AvatarCreationSkillCatalogHelper.ResolveClassSkills(arcanaClassId);
            _classSkills.AddRange(resolved);

            if (_dockTitleLbl != null)
                _dockTitleLbl.text = AvatarCreationSkillCatalogHelper.TranslateUi("dock_title");
            if (_dockHintLbl != null)
                _dockHintLbl.text = AvatarCreationSkillCatalogHelper.TranslateUi("dock_hint");

            if (_dockClassSubLbl != null)
            {
                if (_classSkills.Count > 0)
                {
                    var first = _classSkills[0];
                    string cmdPart = string.IsNullOrEmpty(first.CommandSetName) ? "" : $"  ·  {first.CommandSetName}";
                    _dockClassSubLbl.text = $"{first.SourceOwnerTitle.ToUpperInvariant()}{cmdPart}";
                }
                else
                {
                    _dockClassSubLbl.text = "";
                }
            }

            string lvPrefix = AvatarCreationSkillCatalogHelper.TranslateUi("level_short");

            for (int i = 0; i < _classSkills.Count; i++)
            {
                var skill = _classSkills[i];
                int capturedIdx = i;

                var btn = new Button
                {
                    name = "cc_ext_skill_item_" + i,
                    text = "",
                    focusable = true
                };
                btn.AddToClassList("cc-ext-skill-item");
                btn.AddToClassList("pd-has-art-bg");
                if (skill.IsUltimate)
                    btn.AddToClassList("cc-ext-skill-item--ult");

                // Filete lateral com a cor do elemento
                var accentBar = new VisualElement { pickingMode = PickingMode.Ignore };
                accentBar.AddToClassList("cc-ext-skill-accent");
                accentBar.style.backgroundColor = skill.ElementColor;
                btn.Add(accentBar);

                // Caixa do ícone real 256x256 + badge de slot (1..5 ou ★)
                var iconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
                iconWrap.AddToClassList("cc-ext-skill-icon-wrap");
                iconWrap.style.borderTopColor = skill.ElementColor;
                iconWrap.style.borderBottomColor = skill.ElementColor;
                iconWrap.style.borderLeftColor = skill.ElementColor;
                iconWrap.style.borderRightColor = skill.ElementColor;

                var iconImg = new Image
                {
                    name = "cc_ext_skill_icon_" + i,
                    image = skill.IconTexture,
                    scaleMode = ScaleMode.ScaleAndCrop,
                    pickingMode = PickingMode.Ignore
                };
                iconImg.AddToClassList("cc-ext-skill-icon");
                iconWrap.Add(iconImg);

                var slotBadge = new Label(skill.SlotBadgeText) { pickingMode = PickingMode.Ignore };
                slotBadge.AddToClassList("cc-ext-skill-slot-badge");
                if (skill.IsUltimate)
                    slotBadge.AddToClassList("cc-ext-skill-slot-badge--ult");
                iconWrap.Add(slotBadge);
                btn.Add(iconWrap);

                // Coluna central: Nome legível + sublinha (Nv · MP · Recarga)
                var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
                textCol.AddToClassList("cc-ext-skill-text-col");

                var nameLbl = new Label(skill.DisplayName)
                {
                    name = "cc_ext_skill_name_" + i,
                    pickingMode = PickingMode.Ignore
                };
                nameLbl.AddToClassList("cc-ext-skill-name");
                textCol.Add(nameLbl);

                string cdStr = AvatarCreationSkillCatalogHelper.FormatCooldownCompact(skill.CooldownSeconds);
                var metaLbl = new Label($"{lvPrefix}{skill.RequiredLevel}  ·  {skill.MpCost} MP  ·  {cdStr}")
                {
                    name = "cc_ext_skill_meta_" + i,
                    pickingMode = PickingMode.Ignore
                };
                metaLbl.AddToClassList("cc-ext-skill-meta");
                textCol.Add(metaLbl);
                btn.Add(textCol);

                // Badge direito de elemento + chevron indicador de detalhe
                var rightCol = new VisualElement { pickingMode = PickingMode.Ignore };
                rightCol.AddToClassList("cc-ext-skill-right-col");

                var elemBadge = new Label(skill.ElementShortTag)
                {
                    name = "cc_ext_skill_elem_" + i,
                    pickingMode = PickingMode.Ignore
                };
                elemBadge.AddToClassList("cc-ext-skill-elem-badge");
                elemBadge.style.color = skill.ElementColor;
                elemBadge.style.borderTopColor = new Color(skill.ElementColor.r, skill.ElementColor.g, skill.ElementColor.b, 0.55f);
                elemBadge.style.borderBottomColor = new Color(skill.ElementColor.r, skill.ElementColor.g, skill.ElementColor.b, 0.55f);
                elemBadge.style.borderLeftColor = new Color(skill.ElementColor.r, skill.ElementColor.g, skill.ElementColor.b, 0.55f);
                elemBadge.style.borderRightColor = new Color(skill.ElementColor.r, skill.ElementColor.g, skill.ElementColor.b, 0.55f);
                rightCol.Add(elemBadge);

                var chevron = new Label("▸") { pickingMode = PickingMode.Ignore };
                chevron.AddToClassList("cc-ext-skill-chevron");
                rightCol.Add(chevron);

                btn.Add(rightCol);

                // Eventos: PointerEnter / PointerLeave + FocusIn / FocusOut + Clique
                btn.RegisterCallback<PointerEnterEvent>(_ => HandleDockItemEnter(capturedIdx));
                btn.RegisterCallback<PointerLeaveEvent>(_ => HandleDockItemLeave(capturedIdx));
                btn.RegisterCallback<FocusInEvent>(_ => HandleDockItemEnter(capturedIdx));
                btn.RegisterCallback<FocusOutEvent>(_ => HandleDockItemLeave(capturedIdx));
                btn.clicked += () => HandleDockItemEnter(capturedIdx);

                _skillItemButtons.Add(btn);
                _dockListContainer.Add(btn);
            }
        }

        public void TriggerHoverEnterForSkill(int index) => HandleDockItemEnter(index);

        public void TriggerHoverLeaveForSkill(int index) => HandleDockItemLeave(index);

        private void HandleDockItemEnter(int index)
        {
            if (index < 0 || index >= _classSkills.Count) return;
            HighlightDockItem(index);
            var anchor = index < _skillItemButtons.Count ? (VisualElement)_skillItemButtons[index] : _dockRoot;
            ShowSkillAlert(_classSkills[index], anchor);
        }

        private void HandleDockItemLeave(int index)
        {
            if (index < 0 || index >= _classSkills.Count) return;
            ClearDockItemHighlight(index);
            HideSkillAlert(_classSkills[index].SkillId);
        }

        // =========================================================================
        // 4. ABERTURA, POSICIONAMENTO INTELIGENTE E FECHAMENTO DO MODAL ALERT AAA
        // =========================================================================
        public void ShowSkillAlert(AvatarCreationSkillCardData skill, VisualElement anchorElement = null)
        {
            if (skill == null || _alertRoot == null)
                return;

            _activeSkill = skill;
            _activeAnchor = anchorElement;
            _isAlertVisible = true;

            PopulateAlertContent(skill);

            _alertRoot.style.display = DisplayStyle.Flex;
            _alertRoot.RemoveFromClassList("cc-skill-alert-modal--hidden");
            _alertRoot.BringToFront();

            PositionAlertNearAnchor(anchorElement);
        }

        public void HideSkillAlert(string expectedSkillId = null)
        {
            if (_alertRoot == null) return;
            if (!string.IsNullOrEmpty(expectedSkillId)
                && _activeSkill != null
                && !string.Equals(_activeSkill.SkillId, expectedSkillId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _isAlertVisible = false;
            _activeSkill = null;
            _activeAnchor = null;
            _alertRoot.AddToClassList("cc-skill-alert-modal--hidden");
            _alertRoot.style.display = DisplayStyle.None;
        }

        public void SetDockFocused(bool focused)
        {
            _isDockFocused = focused;
            _dockRoot?.EnableInClassList("cc-ext-skills-dock--focused", focused);
            _dockConnector?.SetActive(focused);

            if (focused && _classSkills.Count > 0)
            {
                int idx = _activeSkillIndex >= 0 && _activeSkillIndex < _classSkills.Count ? _activeSkillIndex : 0;
                HighlightDockItem(idx);
                ShowSkillAlert(_classSkills[idx], idx < _skillItemButtons.Count ? _skillItemButtons[idx] : _dockRoot);
            }
            else if (!focused)
            {
                ClearAllDockHighlights();
                HideSkillAlert();
            }
        }

        public void StepSelectedSkillIndex(int delta)
        {
            if (_classSkills.Count == 0) return;
            int next = _activeSkillIndex < 0 ? 0 : (_activeSkillIndex + delta + _classSkills.Count) % _classSkills.Count;
            HighlightDockItem(next);
            ShowSkillAlert(_classSkills[next], next < _skillItemButtons.Count ? _skillItemButtons[next] : _dockRoot);
        }

        public void SyncDockLayout(VisualElement rightModal)
        {
            if (_dockRoot == null || _root == null) return;

            float rootW = _root.resolvedStyle.width;
            float rootH = _root.resolvedStyle.height;
            if (float.IsNaN(rootW) || rootW <= 1f) rootW = Screen.width > 1 ? Screen.width : 1920f;
            if (float.IsNaN(rootH) || rootH <= 1f) rootH = Screen.height > 1 ? Screen.height : 1080f;

            bool compactW = rootW < 1480f;
            float dockW = compactW ? 222f : 264f;
            _dockRoot.style.width = dockW;

            float rightModalW = 424f;
            if (rightModal != null)
            {
                float rw = rightModal.resolvedStyle.width;
                if (!float.IsNaN(rw) && rw > 200f)
                    rightModalW = rw;
            }

            // Alinha exatamente ao flanco externo esquerdo do Modal Direito (FORA do modal, sem deslocar o herói 3D central)
            float rightOffset = 38f + rightModalW + DockGapFromRightModal;
            if (rightModal != null && !float.IsNaN(rightModal.worldBound.xMin) && rightModal.worldBound.width > 100f
                && !float.IsNaN(_root.worldBound.xMax) && _root.worldBound.width > 100f)
            {
                float measuredFromRight = _root.worldBound.xMax - rightModal.worldBound.xMin;
                if (measuredFromRight > 200f && measuredFromRight < rootW * 0.55f)
                    rightOffset = measuredFromRight + DockGapFromRightModal;
            }

            // Garante que nunca invada a margem esquerda mesmo em resoluções estreitas
            if (rightOffset > rootW - dockW - 24f)
                rightOffset = Mathf.Max(16f, rootW - dockW - 24f);

            float topPx = rootH < 820f ? 114f : 146f;
            _dockRoot.style.right = Mathf.Round(rightOffset);
            _dockRoot.style.top = Mathf.Round(topPx);

            if (_isAlertVisible)
                PositionAlertNearAnchor(_activeAnchor);
        }

        public void TickFx(float pulseTime)
        {
            if (_isAlertVisible)
                _alertBackdropFx?.Tick(pulseTime);
            _dockConnector?.Tick(pulseTime);
        }

        private void PopulateAlertContent(AvatarCreationSkillCardData s)
        {
            string lvShort = AvatarCreationSkillCatalogHelper.TranslateUi("level_short");
            string slotWord = AvatarCreationSkillCatalogHelper.TranslateUi("slot_label");
            string cdWord = AvatarCreationSkillCatalogHelper.TranslateUi("pill_cd");
            string rangeWord = AvatarCreationSkillCatalogHelper.TranslateUi("pill_range");
            string areaTag = AvatarCreationSkillCatalogHelper.TranslateUi(s.IsAreaOfEffect ? "pill_aoe" : "pill_single");

            string kickerKey = s.IsClonePathSkill
                ? (s.IsUltimate ? "kicker_clone_ult" : "kicker_clone_path")
                : (s.IsUltimate ? "kicker_ultimate" : "kicker_class");
            string kickerPrefix = AvatarCreationSkillCatalogHelper.TranslateUi(kickerKey);

            _alertRoot.EnableInClassList("cc-skill-alert-modal--ultimate", s.IsUltimate);

            // Medalhão + ícone real da habilidade
            if (_alertIconImage != null)
                _alertIconImage.image = s.IconTexture;
            if (_alertMedallionHalo != null)
                _alertMedallionHalo.style.borderTopColor = _alertMedallionHalo.style.borderBottomColor =
                _alertMedallionHalo.style.borderLeftColor = _alertMedallionHalo.style.borderRightColor = s.ElementColor;
            if (_alertSlotBadgeLbl != null)
            {
                _alertSlotBadgeLbl.text = s.SlotBadgeText;
                _alertSlotBadgeLbl.EnableInClassList("cc-skill-alert-slot-badge--ult", s.IsUltimate);
            }

            // Cabeçalho com tipografia PlanetDiscoverCosmicTitle
            if (_alertKickerLbl != null)
            {
                _alertKickerLbl.text = $"✦ {kickerPrefix}  ·  {s.SourceOwnerTitle.ToUpperInvariant()}  ·  {lvShort}{s.RequiredLevel}";
                _alertKickerLbl.style.color = s.IsUltimate ? new Color(1.00f, 0.86f, 0.44f, 1f) : s.ElementColor;
            }
            if (_alertTitleLbl != null)
                _alertTitleLbl.text = s.DisplayName;
            if (_alertSubtitleLbl != null)
            {
                string cmdText = string.IsNullOrEmpty(s.CommandSetName) ? "" : $"{s.CommandSetName}  ·  ";
                _alertSubtitleLbl.text = $"{cmdText}{slotWord} {s.SlotIndex}";
            }

            // Pílulas de Telemetria (MP / CT / Recarga / Tipo / Elemento / Alcance — 100% glifos SDF verificados!)
            if (_alertPillMp != null)
                _alertPillMp.text = $"◆ {s.MpCost} MP";
            if (_alertPillCt != null)
                _alertPillCt.text = $"✦ {s.CtLabel}";
            if (_alertPillCd != null)
                _alertPillCd.text = $"▸ {cdWord} {AvatarCreationSkillCatalogHelper.FormatCooldownCompact(s.CooldownSeconds)}";
            if (_alertPillType != null)
            {
                _alertPillType.text = $"■ {s.DamageTypeLabel}";
                _alertPillType.style.color = s.DamageTypeColor;
                ApplyPillTint(_alertPillType, s.DamageTypeColor);
            }
            if (_alertPillElem != null)
            {
                _alertPillElem.text = $"● {s.ElementLabel}";
                _alertPillElem.style.color = s.ElementColor;
                ApplyPillTint(_alertPillElem, s.ElementColor);
            }
            if (_alertPillRange != null)
                _alertPillRange.text = $"◆ {rangeWord} {s.RangeMax}  ·  {areaTag}";

            // Seções de Descrição, Escalamento, Status e Sinergia (7 idiomas)
            if (_alertDescHeaderLbl != null)
                _alertDescHeaderLbl.text = AvatarCreationSkillCatalogHelper.TranslateUi("sec_tactical_desc");
            if (_alertDescValLbl != null)
                _alertDescValLbl.text = s.Description;
            if (_alertVfxValLbl != null)
            {
                bool hasFlavor = !string.IsNullOrWhiteSpace(s.VfxFlavor);
                _alertVfxValLbl.style.display = hasFlavor ? DisplayStyle.Flex : DisplayStyle.None;
                _alertVfxValLbl.text = hasFlavor ? $"✦ {s.VfxFlavor}" : "";
            }

            if (_alertScalingHeaderLbl != null)
                _alertScalingHeaderLbl.text = AvatarCreationSkillCatalogHelper.TranslateUi("sec_scaling");
            if (_alertScalingValLbl != null)
                _alertScalingValLbl.text = s.ScalingSummary;

            if (_alertStatusHeaderLbl != null)
                _alertStatusHeaderLbl.text = AvatarCreationSkillCatalogHelper.TranslateUi("sec_status");
            if (_alertStatusValLbl != null)
            {
                string stBody = s.InflictsStatus != StatusEffectType.None
                    ? $"✦ {s.StatusName} — {s.StatusDetail}"
                    : s.StatusDetail;
                _alertStatusValLbl.text = stBody;
                _alertStatusValLbl.style.color = s.InflictsStatus != StatusEffectType.None
                    ? s.StatusAccentColor
                    : new Color(0.84f, 0.93f, 0.99f, 1f);
            }

            if (_alertSynergyHeaderLbl != null)
                _alertSynergyHeaderLbl.text = "✦ " + AvatarCreationSkillCatalogHelper.TranslateUi("sec_synergy");
            if (_alertSynergyValLbl != null)
                _alertSynergyValLbl.text = s.SynergyNote;

            _alertBackdropFx?.SetAccentColor(s.IsUltimate ? new Color(1.00f, 0.82f, 0.36f, 1f) : s.ElementColor);
        }

        private static void ApplyPillTint(Label pill, Color c)
        {
            var border = new Color(c.r, c.g, c.b, 0.56f);
            pill.style.borderTopColor = border;
            pill.style.borderBottomColor = border;
            pill.style.borderLeftColor = border;
            pill.style.borderRightColor = border;
            pill.style.backgroundColor = new Color(c.r * 0.14f, c.g * 0.14f, c.b * 0.18f, 0.88f);
        }

        private void PositionAlertNearAnchor(VisualElement anchor)
        {
            if (_alertRoot == null || _root == null) return;

            float rootW = _root.resolvedStyle.width;
            float rootH = _root.resolvedStyle.height;
            if (float.IsNaN(rootW) || rootW <= 1f) rootW = Screen.width > 1 ? Screen.width : 1920f;
            if (float.IsNaN(rootH) || rootH <= 1f) rootH = Screen.height > 1 ? Screen.height : 1080f;

            float modalW = _alertRoot.resolvedStyle.width;
            float modalH = _alertRoot.resolvedStyle.height;
            if (float.IsNaN(modalW) || modalW < 100f) modalW = DefaultAlertWidth;
            if (float.IsNaN(modalH) || modalH < 100f) modalH = DefaultAlertHeight;

            Rect anchorInRoot = Rect.zero;
            if (anchor != null && _root.worldBound.width > 1f && anchor.worldBound.width > 1f)
            {
                var aw = anchor.worldBound;
                var rw = _root.worldBound;
                anchorInRoot = new Rect(aw.x - rw.x, aw.y - rw.y, aw.width, aw.height);
            }
            else if (_dockRoot != null && _root.worldBound.width > 1f && _dockRoot.worldBound.width > 1f)
            {
                var dw = _dockRoot.worldBound;
                var rw = _root.worldBound;
                anchorInRoot = new Rect(dw.x - rw.x, dw.y - rw.y, dw.width, dw.height);
            }

            Vector2 pos = AvatarCreationSkillCatalogHelper.ComputeClampedAlertPosition(
                anchorInRoot, rootW, rootH, modalW, modalH, gap: 14f, margin: 18f);
            _alertRoot.style.left = pos.x;
            _alertRoot.style.top = pos.y;
        }

        private void HighlightDockItem(int index)
        {
            _activeSkillIndex = index;
            for (int i = 0; i < _skillItemButtons.Count; i++)
                _skillItemButtons[i]?.EnableInClassList("cc-ext-skill-item--active", i == index);
        }

        private void ClearDockItemHighlight(int index)
        {
            if (index >= 0 && index < _skillItemButtons.Count)
                _skillItemButtons[index]?.RemoveFromClassList("cc-ext-skill-item--active");
            if (_activeSkillIndex == index && !_isDockFocused)
                _activeSkillIndex = -1;
        }

        private void ClearAllDockHighlights()
        {
            for (int i = 0; i < _skillItemButtons.Count; i++)
                _skillItemButtons[i]?.RemoveFromClassList("cc-ext-skill-item--active");
            _activeSkillIndex = -1;
        }

        // =========================================================================
        // 5. ELEMENTOS PAINTER2D AAA (CONECTOR ENERGÉTICO & SHIMMER DO MODAL ALERT)
        // =========================================================================
        private sealed class SkillsDockConnectorElement : VisualElement
        {
            private float _t;
            private bool _active;

            public SkillsDockConnectorElement()
            {
                generateVisualContent += OnGenerate;
            }

            public void SetActive(bool active)
            {
                if (_active == active) return;
                _active = active;
                MarkDirtyRepaint();
            }

            public void Tick(float t)
            {
                _t = t;
                MarkDirtyRepaint();
            }

            private void OnGenerate(MeshGenerationContext mgc)
            {
                Rect r = contentRect;
                if (r.width <= 2f || r.height <= 12f) return;
                var p = mgc.painter2D;
                float pulse = 0.55f + 0.45f * Mathf.Sin(_t * 2.6f);
                float alpha = (_active ? 0.85f : 0.46f) * pulse;

                float y1 = r.height * 0.24f;
                float y2 = r.height * 0.76f;

                // Duas pontes horizontais ciano-ouro ligando a Dock Externa ao Modal de Classes
                p.strokeColor = new Color(0.28f, 0.90f, 1.00f, alpha * 0.45f);
                p.lineWidth = 4.2f;
                p.BeginPath();
                p.MoveTo(new Vector2(0f, y1)); p.LineTo(new Vector2(r.width, y1));
                p.MoveTo(new Vector2(0f, y2)); p.LineTo(new Vector2(r.width, y2));
                p.Stroke();

                p.strokeColor = _active
                    ? new Color(0.45f, 0.97f, 1.00f, 0.95f)
                    : new Color(0.92f, 0.78f, 0.42f, 0.78f);
                p.lineWidth = 1.6f;
                p.BeginPath();
                p.MoveTo(new Vector2(0f, y1)); p.LineTo(new Vector2(r.width, y1));
                p.MoveTo(new Vector2(0f, y2)); p.LineTo(new Vector2(r.width, y2));
                p.Stroke();

                // Nós cristalinos na junção
                p.fillColor = new Color(0.56f, 0.98f, 1.00f, 0.92f);
                p.BeginPath(); p.Arc(new Vector2(r.width * 0.5f, y1), 2.5f, 0f, 360f); p.Fill();
                p.BeginPath(); p.Arc(new Vector2(r.width * 0.5f, y2), 2.5f, 0f, 360f); p.Fill();
            }
        }

        private sealed class SkillAlertBackdropFxElement : VisualElement
        {
            private Color _accent = new Color(0.32f, 0.94f, 1.00f, 1f);
            private float _t;

            public SkillAlertBackdropFxElement()
            {
                generateVisualContent += OnGenerate;
            }

            public void SetAccentColor(Color accent)
            {
                _accent = accent;
                MarkDirtyRepaint();
            }

            public void Tick(float t)
            {
                _t = t;
                MarkDirtyRepaint();
            }

            private void OnGenerate(MeshGenerationContext mgc)
            {
                Rect r = contentRect;
                if (r.width <= 40f || r.height <= 40f) return;
                var p = mgc.painter2D;
                float pulse = 0.55f + 0.45f * Mathf.Sin(_t * 2.8f);

                // Filete sutil de aura elemental no topo interno da moldura
                p.strokeColor = new Color(_accent.r, _accent.g, _accent.b, 0.24f + 0.14f * pulse);
                p.lineWidth = 2.2f;
                p.BeginPath();
                p.MoveTo(new Vector2(r.width * 0.14f, 17f));
                p.LineTo(new Vector2(r.width * 0.86f, 17f));
                p.Stroke();

                // Arco constelar etéreo atrás do medalhão (canto superior esquerdo interno)
                Vector2 center = new Vector2(56f, 56f);
                p.strokeColor = new Color(_accent.r, _accent.g, _accent.b, 0.16f + 0.10f * pulse);
                p.lineWidth = 1.2f;
                float rot = (_t * 18f) % 360f;
                p.BeginPath();
                p.Arc(center, 41f, rot, rot + 115f);
                p.Stroke();
                p.BeginPath();
                p.Arc(center, 41f, rot + 180f, rot + 295f);
                p.Stroke();

                // 8 micro-estrelas suaves na borda superior direita (poeira estelar AAA)
                for (int i = 0; i < 8; i++)
                {
                    float u = (i * 0.137f + 0.21f) % 0.72f + 0.20f;
                    float v = (i * 0.293f + 0.12f) % 0.26f + 0.08f;
                    float tw = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(_t * (1.7f + i * 0.25f) + i));
                    float rad = (i % 3 == 0) ? 1.55f : 1.0f;
                    p.fillColor = new Color(
                        Mathf.Lerp(0.85f, _accent.r, 0.45f),
                        Mathf.Lerp(0.92f, _accent.g, 0.45f),
                        Mathf.Lerp(1.00f, _accent.b, 0.45f),
                        0.32f * tw);
                    p.BeginPath();
                    p.Arc(new Vector2(r.width * u, r.height * v), rad, 0f, 360f);
                    p.Fill();
                }
            }
        }
    }
}
