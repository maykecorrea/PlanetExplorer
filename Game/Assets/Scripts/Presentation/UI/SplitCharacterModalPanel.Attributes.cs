using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Aba AAA "NÍVEL" (Distribuição de Atributos Cósmicos) da Ficha do Personagem:
    /// - Separação limpa entre o cartão selecionável e o orbe circular "+1" (irmãos no flex-row, zero conflito de ClickEvent).
    /// - Visual Cósmico Nebula desenhado em Painter2D + suporte plug-and-play para texturas opcionais do Google Flow
    ///   em <c>Resources/Textures/UI/Attributes/</c> (já fica nível AAA imediatamente mesmo sem PNGs externos).
    /// - Sincronia imediata das barras HP/MP do herói 3D, limite de peso no cabeçalho e pílulas de status derivados com preview "+delta".
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        private CoreAttributeType _lastAllocatedAttr = CoreAttributeType.Strength;
        private float _lastAllocatedTime = -10f;

        private const string AttrArtRoot = "Textures/UI/Attributes/";

        private enum StatMicroIconKind
        {
            Hp,
            Mp,
            PhysAtk,
            MagAtk,
            Defense,
            Speed,
            Crit,
            DropBonus,
            ManaRegen,
            Weight,
            Fire,
            Ice,
            Poison,
            Lightning,
            Cosmic
        }

        /// <summary>
        /// Investe 1 ponto (ou até <paramref name="count"/> pontos) no atributo escolhido, atualiza ficha,
        /// barras HP/MP do palco 3D e peso máximo do cabeçalho imediatamente.
        /// </summary>
        public bool TrySpendAttributePoint(CoreAttributeType attr, int count = 1)
        {
            if (_unit == null || count <= 0) return false;
            _selectedAttribute = attr;

            int spent = 0;
            string lastReason = "";
            for (int i = 0; i < count; i++)
            {
                if (!ExperienceSystem.SpendAttributePoint(_unit, attr, GameSettingsManager.CurrentLanguage, out lastReason))
                    break;
                spent++;
            }

            if (spent > 0)
            {
                _lastAllocatedAttr = attr;
                _lastAllocatedTime = Time.realtimeSinceStartup;
                string attrName = AttributeNamePt(attr);
                string resistBonusMsg = "";
                if (attr == CoreAttributeType.Resistance && _unit.HasLastRolledResistanceSlot)
                {
                    string elemPt = ExperienceSystem.ResistanceSlotDisplayName(_unit.LastRolledResistanceSlot, GameSettingsManager.CurrentLanguage);
                    resistBonusMsg = spent == 1 ? $" → +0,5% Res. {elemPt}" : $" → +{spent * 0.5f:0.#}% Res. Elem.";
                }
                string msg = spent == 1
                    ? $"+1 {attrName} ({_unit.GetAttribute(attr)}){resistBonusMsg} — clique em SALVAR para confirmar!"
                    : $"+{spent} {attrName} ({_unit.GetAttribute(attr)}){resistBonusMsg} — clique em SALVAR para confirmar!";
                _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 1.8f);
                RefreshHeroInfo();
                RefreshHeaderResourceIndicators();
                if (_leftContentContainer != null && _activeTab == CharacterModalTab.Attributes)
                    RefreshActiveTabContent();
                return true;
            }

            if (!string.IsNullOrEmpty(lastReason))
                _feedback?.ShowToast(lastReason, CombatFeedbackStyle.NormalDamage, 1.5f);
            return false;
        }

        /// <summary>
        /// Reduz pontos AINDA EM RASCUNHO antes de salvar (devolve para redistribuir).
        /// Depois de salvo, não é mais possível reduzir por aqui — apenas com Poção do Esquecimento.
        /// </summary>
        public bool TryRefundAttributePoint(CoreAttributeType attr, int count = 1)
        {
            if (_unit == null || count <= 0) return false;
            _selectedAttribute = attr;

            int refunded = 0;
            string lastReason = "";
            for (int i = 0; i < count; i++)
            {
                if (!ExperienceSystem.RefundPendingAttributePoint(_unit, attr, GameSettingsManager.CurrentLanguage, out lastReason))
                    break;
                refunded++;
            }

            if (refunded > 0)
            {
                _lastAllocatedAttr = attr;
                _lastAllocatedTime = Time.realtimeSinceStartup;
                string attrName = AttributeNamePt(attr);
                string msg = $"-{refunded} {attrName} devolvido para redistribuição ({_unit.GetAttribute(attr)}).";
                _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 1.6f);
                RefreshHeroInfo();
                RefreshHeaderResourceIndicators();
                if (_leftContentContainer != null && _activeTab == CharacterModalTab.Attributes)
                    RefreshActiveTabContent();
                return true;
            }

            if (!string.IsNullOrEmpty(lastReason))
                _feedback?.ShowToast(lastReason, CombatFeedbackStyle.NormalDamage, 2.0f);
            return false;
        }

        public bool RevertPendingAttributeDraft(bool silent = false)
        {
            if (_unit == null || !_unit.HasPendingAttributeDraft) return false;
            bool ok = ExperienceSystem.RevertPendingAttributeDraft(_unit, GameSettingsManager.CurrentLanguage, out _, out string msg);
            if (!ok) return false;

            if (!silent && !string.IsNullOrEmpty(msg))
                _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 1.9f);
            RefreshHeroInfo();
            RefreshHeaderResourceIndicators();
            if (_leftContentContainer != null && _activeTab == CharacterModalTab.Attributes)
                RefreshActiveTabContent();
            return true;
        }

        public bool ConfirmAndSaveAttributeDistribution()
        {
            if (_unit == null) return false;
            bool ok;
            string msg;
            var sess = ResolveSession();
            if (sess != null && sess.PlayerSquad != null && sess.PlayerSquad.Contains(_unit))
            {
                var res = sess.CommitHeroAttributeDistribution(_unit.UnitId);
                ok = res.Ok;
                msg = res.Message;
            }
            else
            {
                ok = ExperienceSystem.CommitAllocatedAttributes(_unit, GameSettingsManager.CurrentLanguage, out _, out msg);
            }

            if (ok)
            {
                _session?.RecalculateInventoryMaxWeight();
                _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 2.6f);
                RefreshHeroInfo();
                RefreshHeaderResourceIndicators();
                if (_leftContentContainer != null && _activeTab == CharacterModalTab.Attributes)
                    RefreshActiveTabContent();
                return true;
            }

            if (!string.IsNullOrEmpty(msg))
                _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 1.8f);
            return false;
        }

        public bool TryUsePotionOfOblivion()
        {
            if (_unit == null) return false;
            // Se houver rascunho não salvo, reverte primeiro para devolver tudo junto sem perder nada
            if (_unit.HasPendingAttributeDraft)
                ExperienceSystem.RevertPendingAttributeDraft(_unit, GameSettingsManager.CurrentLanguage, out _, out _);

            bool ok = ExperienceSystem.UsePotionOfOblivion(
                _unit, _backpack, _inventory, GameSettingsManager.CurrentLanguage, out _, out string msg);
            if (ok)
            {
                _session?.RecalculateInventoryMaxWeight();
                _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 2.8f);
                RefreshHeroInfo();
                RefreshHeaderResourceIndicators();
                if (_leftContentContainer != null && _activeTab == CharacterModalTab.Attributes)
                    RefreshActiveTabContent();
                return true;
            }

            if (!string.IsNullOrEmpty(msg))
                _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 2.4f);
            return false;
        }

        private int CountPotionOfOblivionOwned()
        {
            int count = 0;
            if (_inventory != null) count += _inventory.GetCount("pot_oblivion");
            if (_backpack != null) count += _backpack.GetItemCount("pot_oblivion");
            return count;
        }

        // =========================================================================
        // 1. ABA DE ATRIBUTOS & LEVEL UP — LAYOUT CÓSMICO AAA
        // =========================================================================
        private void BuildAttributesView(VisualElement root)
        {
            root.style.flexGrow = 1;
            root.style.flexShrink = 1;
            root.style.minHeight = 0;
            root.style.paddingTop = 6;
            root.style.paddingBottom = 6;
            root.style.paddingLeft = 10;
            root.style.paddingRight = 6;

            int unspent = _unit != null ? _unit.UnspentAttributePoints : 0;

            // ── Cabeçalho fixo no topo: "SUBIR DE NÍVEL" + Card Explicativo do Atributo + Escudo de Pontos Restantes ──
            var headerRow = new VisualElement { name = "levelup_header_row" };
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.justifyContent = Justify.SpaceBetween;
            headerRow.style.flexShrink = 0;
            headerRow.style.marginBottom = 10;

            var titleCol = new VisualElement();
            titleCol.style.flexDirection = FlexDirection.Column;
            titleCol.style.flexGrow = 0;
            titleCol.style.flexShrink = 1;
            titleCol.style.maxWidth = 340;
            titleCol.style.marginRight = 14;

            var lvlTitle = new Label("SUBIR DE NÍVEL");
            lvlTitle.AddToClassList("pd-title");
            lvlTitle.style.fontSize = 26;
            lvlTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            lvlTitle.style.letterSpacing = 1.8f;
            lvlTitle.style.color = CosmicTheme.Hex(0xFFE699);
            lvlTitle.style.textShadow = CosmicUi.Glow(CosmicTheme.Gold, 10f, 0.72f);
            lvlTitle.style.marginTop = 0;
            lvlTitle.style.marginBottom = 3;

            var subDesc = new Label("Distribua seus pontos ganhos para aprimorar as capacidades vitais do seu herói.");
            subDesc.AddToClassList("pd-subtitle");
            subDesc.style.fontSize = 14;
            subDesc.style.color = CosmicTheme.Hex(0xB8CBE4);
            subDesc.style.whiteSpace = WhiteSpace.Normal;
            subDesc.style.marginTop = 0;
            subDesc.style.marginBottom = 0;

            titleCol.Add(lvlTitle);
            titleCol.Add(subDesc);

            // Painel Explicativo do atributo selecionado no topo (entre o título e o escudo de pontos)
            var explainPanel = BuildAttributeExplanationPanel(_selectedAttribute, unspent);
            explainPanel.style.flexGrow = 1;
            explainPanel.style.flexShrink = 1;
            explainPanel.style.minWidth = 0;
            explainPanel.style.minHeight = 62;
            explainPanel.style.marginTop = 0;
            explainPanel.style.marginBottom = 0;
            explainPanel.style.marginRight = 16;

            var pointsCrest = BuildRemainingPointsCrest(unspent);
            headerRow.Add(titleCol);
            headerRow.Add(explainPanel);
            headerRow.Add(pointsCrest);
            root.Add(headerRow);

            // ── Área rolável responsiva (nunca esmaga nem vaza bordas em nenhuma resolução!) ──
            var scroll = CreateTabScroll(root);
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.minHeight = 0;
            scroll.contentContainer.style.paddingRight = 6;
            scroll.contentContainer.style.paddingBottom = 10;

            // ── Grade Balanceada em 2 Colunas × 4 Linhas dos 8 Atributos (alinhamento simétrico) ──
            var attrGrid = new VisualElement { name = "levelup_attributes_list" };
            attrGrid.style.flexDirection = FlexDirection.Row;
            attrGrid.style.alignItems = Align.FlexStart;
            attrGrid.style.flexWrap = Wrap.Wrap;
            attrGrid.style.flexShrink = 0;
            attrGrid.style.marginBottom = 6;

            var leftAttrCol = new VisualElement { name = "levelup_attributes_col_left" };
            leftAttrCol.style.flexDirection = FlexDirection.Column;
            leftAttrCol.style.flexGrow = 1;
            leftAttrCol.style.flexShrink = 1;
            leftAttrCol.style.flexBasis = 0;
            leftAttrCol.style.minWidth = 340;
            leftAttrCol.style.marginRight = 14;

            BuildAttributeRow(leftAttrCol, CoreAttributeType.Strength, _unit != null ? _unit.GetAttribute(CoreAttributeType.Strength) : 10, unspent);
            BuildAttributeRow(leftAttrCol, CoreAttributeType.Intelligence, _unit != null ? _unit.GetAttribute(CoreAttributeType.Intelligence) : 10, unspent);
            BuildAttributeRow(leftAttrCol, CoreAttributeType.Dexterity, _unit != null ? _unit.GetAttribute(CoreAttributeType.Dexterity) : 10, unspent);
            BuildAttributeRow(leftAttrCol, CoreAttributeType.Stamina, _unit != null ? _unit.GetAttribute(CoreAttributeType.Stamina) : 10, unspent);

            var rightAttrCol = new VisualElement { name = "levelup_attributes_col_right" };
            rightAttrCol.style.flexDirection = FlexDirection.Column;
            rightAttrCol.style.flexGrow = 1;
            rightAttrCol.style.flexShrink = 1;
            rightAttrCol.style.flexBasis = 0;
            rightAttrCol.style.minWidth = 340;

            BuildAttributeRow(rightAttrCol, CoreAttributeType.Dharma, _unit != null ? _unit.GetAttribute(CoreAttributeType.Dharma) : 10, unspent);
            BuildAttributeRow(rightAttrCol, CoreAttributeType.Resistance, _unit != null ? _unit.GetAttribute(CoreAttributeType.Resistance) : 10, unspent);
            BuildAttributeRow(rightAttrCol, CoreAttributeType.Wisdom, _unit != null ? _unit.GetAttribute(CoreAttributeType.Wisdom) : 10, unspent);

            // SPEED na 4ª posição da coluna direita — fecha os 8 cards de status 100% alinhados (4×2)!
            var speedHost = new VisualElement { name = "levelup_speed_card_host" };
            speedHost.style.flexDirection = FlexDirection.Column;
            speedHost.style.flexShrink = 0;
            speedHost.style.marginBottom = 0;
            BuildAttributeRow(speedHost, CoreAttributeType.Speed, _unit != null ? _unit.GetAttribute(CoreAttributeType.Speed) : 10, unspent);
            rightAttrCol.Add(speedHost);

            attrGrid.Add(leftAttrCol);
            attrGrid.Add(rightAttrCol);
            scroll.Add(attrGrid);

            // ── Barra de Confirmação (SALVAR), Refazer Rascunho e Poção do Esquecimento ──
            var commitBar = BuildAttributeCommitAndOblivionBar();
            commitBar.style.flexShrink = 0;
            scroll.Add(commitBar);

            // ── Resumo COMPLETO da mudança do atributo selecionado (t509u) ──
            scroll.Add(BuildAttributeChangeSummaryBlock(_selectedAttribute));

            // ── Grade Inferior de Status Derivados & Resistências Elementais (altura automática sem corte/sobreposição!) ──
            scroll.Add(BuildDerivedStatsAndResistancesSection(_selectedAttribute, unspent));
        }

        private VisualElement BuildRemainingPointsCrest(int unspent)
        {
            bool hasPoints = unspent > 0;
            Color accent = hasPoints ? CosmicTheme.Gold : CosmicTheme.Cyan;

            var wrap = new VisualElement { name = "levelup_points_crest" };
            wrap.style.flexDirection = FlexDirection.Row;
            wrap.style.alignItems = Align.Center;
            wrap.style.height = 66;
            wrap.style.flexShrink = 0;
            wrap.style.position = Position.Relative;
            wrap.tooltip = FormatRemainingPoints(unspent);

            // Faixa chanfrada "PONTOS RESTANTES" colada atrás à direita do escudo
            var banner = new VisualElement { name = "levelup_points_banner" };
            banner.style.height = 44;
            banner.style.minWidth = 126;
            banner.style.marginLeft = 48;
            banner.style.paddingLeft = 20;
            banner.style.paddingRight = 14;
            banner.style.justifyContent = Justify.Center;
            banner.style.alignItems = Align.Center;
            banner.pickingMode = PickingMode.Ignore;
            var bannerSkin = CosmicSkin.Attach(banner, CosmicSurface.Badge, accent);
            bannerSkin.Chamfer = 9f;
            bannerSkin.GlowPad = hasPoints ? 10f : 5f;

            string bannerText = unspent == 1 ? "PONTO\nRESTANTE" : "PONTOS\nRESTANTES";
            var bannerLbl = new Label(bannerText) { name = "levelup_points_label" };
            bannerLbl.pickingMode = PickingMode.Ignore;
            bannerLbl.style.fontSize = 11;
            bannerLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            bannerLbl.style.letterSpacing = 0.9f;
            bannerLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            bannerLbl.style.color = hasPoints ? CosmicTheme.Hex(0xFFE7A3) : CosmicTheme.TextMuted;
            bannerLbl.style.textShadow = CosmicUi.Glow(accent, 5f, hasPoints ? 0.6f : 0.25f);
            banner.Add(bannerLbl);

            // Medalhão Escudo Hexagonal por cima da borda esquerda do banner
            var shield = new VisualElement { name = "levelup_points_shield" };
            shield.style.position = Position.Absolute;
            shield.style.left = 0;
            shield.style.top = 0;
            shield.style.width = 62;
            shield.style.height = 66;
            shield.style.justifyContent = Justify.Center;
            shield.style.alignItems = Align.Center;
            shield.style.overflow = Overflow.Visible;
            shield.pickingMode = PickingMode.Ignore;

            var crestTex = Resources.Load<Texture2D>(AttrArtRoot + "attr_points_crest");
            if (crestTex != null)
            {
                shield.style.backgroundImage = new StyleBackground(crestTex);
                shield.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            }
            else
            {
                shield.generateVisualContent += ctx => PaintPointsCrest(ctx.painter2D, shield.layout.size, hasPoints);
            }

            var countLbl = new Label(unspent.ToString()) { name = "levelup_points_count" };
            countLbl.pickingMode = PickingMode.Ignore;
            countLbl.style.fontSize = unspent >= 10 ? 22 : 27;
            countLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            countLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            countLbl.style.color = hasPoints ? CosmicTheme.Hex(0xFFF3C4) : CosmicTheme.Hex(0x9CB4D4);
            countLbl.style.textShadow = CosmicUi.Glow(accent, 10f, hasPoints ? 0.9f : 0.45f);
            shield.Add(countLbl);

            wrap.Add(banner);
            wrap.Add(shield);
            return wrap;
        }

        private void BuildAttributeRow(VisualElement parent, CoreAttributeType attr, int value, int unspent)
        {
            string key = AttributeKey(attr);
            string displayName = AttributeNamePt(attr).ToUpperInvariant();
            bool selected = _selectedAttribute == attr;
            bool canSpend = _unit != null && unspent > 0;
            bool recentlyAllocated = _lastAllocatedAttr == attr && (Time.realtimeSinceStartup - _lastAllocatedTime) < 1.35f;
            bool isSpeed = attr == CoreAttributeType.Speed; // cartão largo SPEED (arte própria em Textures/UI/Speed/)

            ResolveAttributePalette(attr, out Color primaryCol, out Color secondaryCol, out Color orbCol);
            Color frameAccent = selected ? CosmicTheme.Gold : primaryCol;

            // Container da linha: [Cartão Cósmico Selecionável] + [Orbe "+1" Independente] + [Traço Neural]
            var rowWrap = new VisualElement { name = "attr_row_" + key };
            rowWrap.AddToClassList("pd-attr-row");
            if (selected) rowWrap.AddToClassList("pd-attr-row-selected");
            rowWrap.style.flexDirection = FlexDirection.Row;
            rowWrap.style.alignItems = Align.Center;
            rowWrap.style.backgroundColor = Color.clear;
            SetBorderWidth(rowWrap.style, 0f);
            SetPadding(rowWrap.style, 0f);
            rowWrap.style.marginBottom = 8;
            rowWrap.style.flexShrink = 0;
            rowWrap.style.overflow = Overflow.Visible;

            // 1. Cartão Principal do Atributo compacto e equilibrado em 2 colunas (clicar seleciona e atualiza descrição + destaque dos status)
            var card = new VisualElement { name = "attr_card_" + key };
            card.style.flexGrow = 1;
            card.style.flexShrink = 1;
            card.style.height = isSpeed ? 86 : 76;
            card.style.flexDirection = FlexDirection.Row;
            card.style.alignItems = Align.Center;
            card.style.paddingLeft = 12;
            card.style.paddingRight = 16;
            card.style.marginRight = 10;
            card.style.overflow = Overflow.Visible;
            card.pickingMode = PickingMode.Position;
            card.tooltip = GetAttributeExplanation(attr);

            bool hovered = false;
            var bgTex = isSpeed
                ? Resources.Load<Texture2D>(SpeedArtRoot + SpeedArtCardBanner)
                : Resources.Load<Texture2D>(AttrArtRoot + "attr_bg_" + key);
            if (bgTex != null)
            {
                var bgImg = new VisualElement { name = "attr_bg_art_" + key, pickingMode = PickingMode.Ignore };
                bgImg.style.position = Position.Absolute;
                bgImg.style.left = 2.5f; bgImg.style.right = 2.5f; bgImg.style.top = 2.5f; bgImg.style.bottom = 2.5f;
                bgImg.style.backgroundImage = new StyleBackground(bgTex);
                bgImg.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                bgImg.style.opacity = isSpeed ? (selected ? 1f : 0.92f) : (selected ? 0.94f : 0.78f);
                SetBorderRadius(bgImg.style, 7f);
                card.Add(bgImg);
            }

            card.generateVisualContent += ctx =>
            {
                PaintAttributeCard(ctx.painter2D, card.layout.size, attr, selected, hovered, recentlyAllocated, primaryCol, secondaryCol, bgTex != null);
            };
            card.RegisterCallback<PointerEnterEvent>(_ => { hovered = true; card.MarkDirtyRepaint(); });
            card.RegisterCallback<PointerLeaveEvent>(_ => { hovered = false; card.MarkDirtyRepaint(); });
            card.RegisterCallback<ClickEvent>(evt =>
            {
                if (_selectedAttribute != attr)
                {
                    _selectedAttribute = attr;
                    RefreshActiveTabContent();
                }
                if (isSpeed) OpenSpeedStatModal(); // SPEED: o cartão abre o modal das 3 barras orgânicas
                evt.StopPropagation();
            });

            // Medalhão do Ícone (esquerda)
            var iconSocket = new VisualElement { name = "attr_icon_" + key, pickingMode = PickingMode.Ignore };
            iconSocket.style.width = isSpeed ? 66 : 42;
            iconSocket.style.height = isSpeed ? 66 : 42;
            iconSocket.style.marginRight = 11;
            iconSocket.style.flexShrink = 0;
            iconSocket.style.justifyContent = Justify.Center;
            iconSocket.style.alignItems = Align.Center;

            var iconTex = isSpeed
                ? Resources.Load<Texture2D>(SpeedArtRoot + SpeedArtIconMain)
                : Resources.Load<Texture2D>(AttrArtRoot + "attr_icon_" + key);
            if (isSpeed && iconTex != null)
            {
                // O ícone hexagonal do Mayke já tem moldura própria: ocupa o encaixe inteiro, sem socket pintado por trás
                iconSocket.style.backgroundImage = new StyleBackground(iconTex);
                iconSocket.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            }
            else if (iconTex != null)
            {
                iconSocket.generateVisualContent += ctx => PaintIconSocketFrame(ctx.painter2D, iconSocket.layout.size, selected ? CosmicTheme.Gold : primaryCol, selected);
                var texEl = new VisualElement { pickingMode = PickingMode.Ignore };
                texEl.style.width = 30;
                texEl.style.height = 30;
                texEl.style.backgroundImage = new StyleBackground(iconTex);
                texEl.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                iconSocket.Add(texEl);
            }
            else
            {
                iconSocket.generateVisualContent += ctx =>
                {
                    PaintIconSocketFrame(ctx.painter2D, iconSocket.layout.size, selected ? CosmicTheme.Gold : primaryCol, selected);
                    PaintAttributeVectorIcon(ctx.painter2D, iconSocket.layout.size, attr, selected ? CosmicTheme.Hex(0xFFE9A3) : Color.Lerp(primaryCol, Color.white, 0.45f));
                };
            }
            card.Add(iconSocket);

            // Nome + Micro-resumo de ganho por ponto
            var labelCol = new VisualElement { pickingMode = PickingMode.Ignore };
            labelCol.style.flexDirection = FlexDirection.Column;
            labelCol.style.justifyContent = Justify.Center;
            labelCol.style.flexGrow = 1;
            labelCol.style.flexShrink = 1;

            var nameLbl = new Label(displayName);
            nameLbl.AddToClassList("pd-attr-name");
            nameLbl.pickingMode = PickingMode.Ignore;
            nameLbl.style.fontSize = 15;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.letterSpacing = 1.0f;
            nameLbl.style.color = selected ? CosmicTheme.Hex(0xFFF1BD) : CosmicTheme.Hex(0xDCEBFF);
            nameLbl.style.textShadow = CosmicUi.Glow(frameAccent, selected ? 9f : 5f, selected ? 0.85f : 0.45f);
            nameLbl.style.marginTop = 0;
            nameLbl.style.marginBottom = 1;

            var gainHintLbl = new Label(GetAttributePerPointShortHint(attr));
            gainHintLbl.pickingMode = PickingMode.Ignore;
            gainHintLbl.style.fontSize = 10.5f;
            gainHintLbl.style.whiteSpace = WhiteSpace.Normal;
            gainHintLbl.style.color = selected ? CosmicTheme.Hex(0xF5D98C) : CosmicTheme.Hex(0x95B2D6);
            gainHintLbl.style.marginTop = 0;
            gainHintLbl.style.marginBottom = 0;

            labelCol.Add(nameLbl);
            labelCol.Add(gainHintLbl);
            card.Add(labelCol);

            // Valor numérico grande à direita do cartão + badge "+N" de rascunho não salvo
            int pendingDraft = _unit != null ? _unit.GetPendingDraftPoints(attr) : 0;
            bool canRefund = _unit != null && pendingDraft > 0;

            var valueWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            valueWrap.style.flexDirection = FlexDirection.Row;
            valueWrap.style.alignItems = Align.Center;
            valueWrap.style.flexShrink = 0;

            // "+N" PERSISTENTE: pontos já SALVOS (dourado) continuam na carta depois de SALVAR; rascunho (verde) soma ao lado.
            int savedInvested = _unit != null ? Math.Max(0, _unit.GetCommittedAttribute(attr) - CombatUnitState.BaseAttributeBaseline) : 0;
            Label savedBadge = null;
            if (savedInvested > 0)
            {
                savedBadge = new Label($"+{savedInvested}") { name = "attr_saved_" + key, pickingMode = PickingMode.Ignore };
                savedBadge.style.fontSize = 12;
                savedBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
                savedBadge.style.color = CosmicTheme.Hex(0xFFE08A);
                savedBadge.style.backgroundColor = new Color(0.24f, 0.17f, 0.04f, 0.92f);
                SetBorderWidth(savedBadge.style, 1f);
                SetBorderColor(savedBadge.style, CosmicTheme.Hex(0xFFD05E));
                SetBorderRadius(savedBadge.style, 6f);
                savedBadge.style.paddingLeft = 6;
                savedBadge.style.paddingRight = 6;
                savedBadge.style.paddingTop = 2;
                savedBadge.style.paddingBottom = 2;
                savedBadge.style.marginRight = 6;
                valueWrap.Add(savedBadge);
            }

            if (pendingDraft > 0)
            {
                var draftBadge = new Label($"+{pendingDraft}") { name = "attr_draft_" + key, pickingMode = PickingMode.Ignore };
                draftBadge.style.fontSize = 12;
                draftBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
                draftBadge.style.color = CosmicTheme.Hex(0x6FFFA8);
                draftBadge.style.backgroundColor = new Color(0.06f, 0.24f, 0.16f, 0.92f);
                SetBorderWidth(draftBadge.style, 1f);
                SetBorderColor(draftBadge.style, CosmicTheme.Hex(0x6FFFA8));
                SetBorderRadius(draftBadge.style, 6f);
                draftBadge.style.paddingLeft = 6;
                draftBadge.style.paddingRight = 6;
                draftBadge.style.paddingTop = 2;
                draftBadge.style.paddingBottom = 2;
                draftBadge.style.marginRight = 8;
                valueWrap.Add(draftBadge);
            }
            else if (savedBadge != null)
            {
                savedBadge.style.marginRight = 8;
            }
            if (savedInvested > 0 || pendingDraft > 0)
                card.tooltip = GetAttributeExplanation(attr) + "\n" + LocalizationCatalog.T(
                    $"Investido: +{savedInvested} salvo(s)" + (pendingDraft > 0 ? $" · +{pendingDraft} em rascunho" : ""),
                    $"Invested: +{savedInvested} saved" + (pendingDraft > 0 ? $" · +{pendingDraft} draft" : ""),
                    GameSettingsManager.CurrentLanguage);

            var valLbl = new Label(value.ToString()) { name = "attr_val_" + key };
            valLbl.AddToClassList("pd-attr-val");
            valLbl.pickingMode = PickingMode.Ignore;
            valLbl.style.fontSize = 26;
            valLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            valLbl.style.minWidth = 44;
            valLbl.style.unityTextAlign = TextAnchor.MiddleRight;
            valLbl.style.color = pendingDraft > 0
                ? CosmicTheme.Hex(0x88FFBA)
                : (recentlyAllocated
                    ? CosmicTheme.Hex(0xFFF6C2)
                    : (selected ? CosmicTheme.Hex(0xFFF6D6) : CosmicTheme.Hex(0xEDF5FF)));
            valLbl.style.textShadow = CosmicUi.Glow(
                recentlyAllocated || selected ? CosmicTheme.Gold : primaryCol,
                recentlyAllocated ? 14f : 8f,
                recentlyAllocated ? 0.95f : 0.6f);
            valueWrap.Add(valLbl);
            card.Add(valueWrap);

            // 1B. Orbe Circular "-1" (Reduz pontos em RASCUNHO antes de salvar; bloqueia após salvo!)
            var minusBtn = new Button(() =>
            {
                bool shiftBatch = UnityEngine.InputSystem.Keyboard.current != null
                                  && (UnityEngine.InputSystem.Keyboard.current.leftShiftKey.isPressed
                                      || UnityEngine.InputSystem.Keyboard.current.rightShiftKey.isPressed);
                int amount = shiftBatch ? Math.Min(5, pendingDraft) : 1;
                TryRefundAttributePoint(attr, Math.Max(1, amount));
            })
            {
                name = "attr_minus_" + key,
                text = ""
            };
            minusBtn.AddToClassList("pd-attr-minus-orb");
            minusBtn.style.width = 40;
            minusBtn.style.height = 40;
            minusBtn.style.marginRight = 6;
            minusBtn.style.flexShrink = 0;
            minusBtn.style.justifyContent = Justify.Center;
            minusBtn.style.alignItems = Align.Center;
            minusBtn.style.backgroundColor = canRefund
                ? new Color(0.18f, 0.08f, 0.16f, 0.96f)
                : new Color(0.05f, 0.07f, 0.13f, 0.50f);
            SetBorderWidth(minusBtn.style, canRefund ? 1.8f : 1f);
            SetBorderColor(minusBtn.style, canRefund
                ? CosmicTheme.Hex(0xFF7B9E)
                : new Color(0.32f, 0.42f, 0.58f, 0.28f));
            SetBorderRadius(minusBtn.style, 20f);
            SetPadding(minusBtn.style, 0f);
            minusBtn.style.opacity = canRefund ? 1f : 0.34f;
            minusBtn.SetEnabled(canRefund);
            minusBtn.tooltip = canRefund
                ? $"Reduzir -1 ponto de {AttributeNamePt(attr)} antes de salvar (Shift+Clique devolve até 5)"
                : "Pontos já salvos são permanentes. Use uma Poção do Esquecimento para resetar.";

            var minusLbl = new Label("-1") { pickingMode = PickingMode.Ignore };
            minusLbl.AddToClassList(PDDesignSystem.TypoFixedClass);
            minusLbl.style.fontSize = 14f;
            minusLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            minusLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            minusLbl.style.color = canRefund ? CosmicTheme.Hex(0xFFD6E4) : CosmicTheme.Hex(0x6C7E98);
            minusLbl.style.marginTop = minusLbl.style.marginBottom = 0;
            minusBtn.Add(minusLbl);
            minusBtn.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());

            // 2. Orbe Circular "+1" de Energia Cósmica (IRMÃO do cartão — nunca engolido por ClickEvent do card!)
            var plusBtn = new Button(() =>
            {
                bool shiftBatch = UnityEngine.InputSystem.Keyboard.current != null
                                  && (UnityEngine.InputSystem.Keyboard.current.leftShiftKey.isPressed
                                      || UnityEngine.InputSystem.Keyboard.current.rightShiftKey.isPressed);
                int amount = shiftBatch ? Math.Min(5, _unit != null ? _unit.UnspentAttributePoints : 1) : 1;
                TrySpendAttributePoint(attr, Math.Max(1, amount));
            })
            {
                name = "attr_plus_" + key,
                text = ""
            };
            plusBtn.AddToClassList("pd-attr-plus-orb");
            plusBtn.style.width = 58;
            plusBtn.style.height = 58;
            plusBtn.style.flexShrink = 0;
            plusBtn.style.justifyContent = Justify.Center;
            plusBtn.style.alignItems = Align.Center;
            plusBtn.style.backgroundColor = Color.clear;
            SetBorderWidth(plusBtn.style, 0f);
            SetBorderRadius(plusBtn.style, 29f);
            SetPadding(plusBtn.style, 0f);
            plusBtn.style.marginTop = 0;
            plusBtn.style.marginBottom = 0;
            plusBtn.style.marginLeft = 0;
            plusBtn.style.marginRight = 0;
            plusBtn.style.overflow = Overflow.Visible;
            plusBtn.SetEnabled(canSpend);
            plusBtn.tooltip = canSpend
                ? $"Investir +1 ponto em {AttributeNamePt(attr)} (Shift+Clique investe até 5)"
                : "Sem pontos disponíveis — derrote inimigos para subir de nível.";

            bool orbHovered = false;
            Color activeOrbCol = selected ? CosmicTheme.Gold : orbCol;
            bool useGoldOrb = selected
                || isSpeed
                || attr == CoreAttributeType.Strength
                || attr == CoreAttributeType.Stamina
                || attr == CoreAttributeType.Dharma;
            var orbTex = Resources.Load<Texture2D>(AttrArtRoot + (useGoldOrb ? "attr_orb_gold" : "attr_orb_cyan"));
            if (orbTex != null)
            {
                plusBtn.style.backgroundImage = new StyleBackground(orbTex);
                plusBtn.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                plusBtn.style.opacity = canSpend ? 1f : 0.38f;
            }
            else
            {
                plusBtn.generateVisualContent += ctx =>
                {
                    PaintPlusOneOrb(ctx.painter2D, plusBtn.layout.size, activeOrbCol, canSpend, orbHovered, selected);
                };
            }

            plusBtn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                orbHovered = true;
                if (canSpend) plusBtn.style.scale = new Scale(new Vector3(1.07f, 1.07f, 1f));
                plusBtn.MarkDirtyRepaint();
            });
            plusBtn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                orbHovered = false;
                plusBtn.style.scale = new Scale(Vector3.one);
                plusBtn.MarkDirtyRepaint();
            });
            plusBtn.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (canSpend) plusBtn.style.scale = new Scale(new Vector3(0.93f, 0.93f, 1f));
                evt.StopPropagation();
            });
            plusBtn.RegisterCallback<PointerUpEvent>(evt =>
            {
                plusBtn.style.scale = new Scale(orbHovered && canSpend ? new Vector3(1.07f, 1.07f, 1f) : Vector3.one);
                evt.StopPropagation();
            });
            plusBtn.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());

            var plusLbl = new Label("+1") { pickingMode = PickingMode.Ignore };
            plusLbl.AddToClassList(PDDesignSystem.TypoFixedClass);
            plusLbl.style.fontSize = 17.5f;
            plusLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            plusLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            plusLbl.style.marginLeft = 0;
            plusLbl.style.marginRight = 0;
            plusLbl.style.paddingLeft = 0;
            plusLbl.style.paddingRight = 1;
            plusLbl.style.color = canSpend ? Color.white : CosmicTheme.Hex(0x6C7E98);
            plusLbl.style.textShadow = CosmicUi.Glow(canSpend ? activeOrbCol : Color.black, 8f, canSpend ? 0.95f : 0.4f);
            plusBtn.Add(plusLbl);

            // 3. Traço neural sutil à direita
            var trace = new VisualElement { pickingMode = PickingMode.Ignore };
            trace.style.width = 14;
            trace.style.height = 14;
            trace.style.flexShrink = 0;
            trace.style.marginLeft = 2;
            trace.generateVisualContent += ctx => PaintConnectorTrace(ctx.painter2D, trace.layout.size, activeOrbCol, selected || canSpend);

            rowWrap.Add(card);
            rowWrap.Add(minusBtn);
            rowWrap.Add(plusBtn);
            rowWrap.Add(trace);
            parent.Add(rowWrap);
        }

        private VisualElement BuildAttributeCommitAndOblivionBar()
        {
            int pendingTotal = _unit != null ? _unit.TotalPendingAttributeDraftPoints : 0;
            int committedInvested = _unit != null ? _unit.TotalCommittedInvestedPoints : 0;
            int oblivionCount = CountPotionOfOblivionOwned();
            bool hasDraft = pendingTotal > 0;
            bool canOblivion = oblivionCount > 0 && (_unit != null && _unit.TotalInvestedAttributePoints > 0);

            var bar = new VisualElement { name = "levelup_commit_bar" };
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.justifyContent = Justify.SpaceBetween;
            bar.style.flexWrap = Wrap.Wrap;
            bar.style.marginTop = 2;
            bar.style.marginBottom = 10;
            bar.style.paddingLeft = 12;
            bar.style.paddingRight = 12;
            bar.style.paddingTop = 8;
            bar.style.paddingBottom = 8;
            bar.style.backgroundColor = hasDraft
                ? new Color(0.065f, 0.125f, 0.115f, 0.92f)
                : new Color(0.045f, 0.068f, 0.135f, 0.88f);
            SetBorderWidth(bar.style, hasDraft ? 1.5f : 1f);
            SetBorderColor(bar.style, hasDraft
                ? CosmicTheme.WithAlpha(CosmicTheme.Gold, 0.85f)
                : CosmicTheme.WithAlpha(CosmicTheme.Cyan, 0.35f));
            SetBorderRadius(bar.style, 8f);

            string statusMsg = hasDraft
                ? $"✦ {pendingTotal} ponto(s) em rascunho — ajuste com [-1] / [+1] e clique em SALVAR (permanente!)."
                : (committedInvested > 0
                    ? "🔒 Pontos já salvos são permanentes — só a Poção do Esquecimento redistribui."
                    : "Distribua pontos com [+1] acima e clique em SALVAR para confirmar.");

            var statusLbl = new Label(statusMsg) { name = "levelup_commit_status" };
            statusLbl.style.fontSize = 12f;
            statusLbl.style.unityFontStyleAndWeight = hasDraft ? FontStyle.Bold : FontStyle.Normal;
            statusLbl.style.color = hasDraft ? CosmicTheme.Hex(0xFFE79A) : CosmicTheme.Hex(0xAAC3E2);
            statusLbl.style.flexGrow = 1;
            statusLbl.style.flexShrink = 1;
            statusLbl.style.whiteSpace = WhiteSpace.Normal;
            statusLbl.style.marginRight = 10;
            bar.Add(statusLbl);

            var btnGroup = new VisualElement();
            btnGroup.style.flexDirection = FlexDirection.Row;
            btnGroup.style.alignItems = Align.Center;
            btnGroup.style.flexShrink = 0;

            var revertBtn = new Button(() => RevertPendingAttributeDraft(silent: false))
            {
                name = "btn_attr_revert_draft",
                text = "↺ REFAZER"
            };
            PDDesignSystem.ApplyButtonStyle(revertBtn, PDButtonStyle.Neutral, height: 34f);
            revertBtn.style.fontSize = 12f;
            revertBtn.style.paddingLeft = 12;
            revertBtn.style.paddingRight = 12;
            revertBtn.style.marginRight = 8;
            revertBtn.SetEnabled(hasDraft);
            revertBtn.style.opacity = hasDraft ? 1f : 0.42f;
            revertBtn.tooltip = "Devolve todos os pontos em rascunho não salvos para redistribuir.";
            btnGroup.Add(revertBtn);

            var saveBtn = new Button(() => ConfirmAndSaveAttributeDistribution())
            {
                name = "btn_attr_commit_save",
                text = hasDraft ? $"✓ SALVAR PONTOS ({pendingTotal})" : "✓ SALVO"
            };
            PDDesignSystem.ApplyButtonStyle(saveBtn, hasDraft ? PDButtonStyle.Gold : PDButtonStyle.Neutral, height: 34f);
            saveBtn.style.fontSize = 12.5f;
            saveBtn.style.paddingLeft = 14;
            saveBtn.style.paddingRight = 14;
            saveBtn.style.marginRight = 8;
            saveBtn.SetEnabled(hasDraft);
            saveBtn.style.opacity = hasDraft ? 1f : 0.50f;
            saveBtn.tooltip = hasDraft
                ? "Confirma e salva permanentemente seus atributos (após salvar, apenas a Poção do Esquecimento reseta)."
                : "Nenhuma alteração em rascunho pendente para salvar.";
            btnGroup.Add(saveBtn);

            var oblivionBtn = new Button(() => TryUsePotionOfOblivion())
            {
                name = "btn_attr_oblivion_reset",
                text = $"🧪 POÇÃO DO ESQUECIMENTO (x{oblivionCount})"
            };
            PDDesignSystem.ApplyButtonStyle(oblivionBtn, canOblivion ? PDButtonStyle.Sapphire : PDButtonStyle.Neutral, height: 34f);
            oblivionBtn.style.fontSize = 11.5f;
            oblivionBtn.style.paddingLeft = 12;
            oblivionBtn.style.paddingRight = 12;
            oblivionBtn.style.borderTopColor = CosmicTheme.WithAlpha(CosmicTheme.Violet, canOblivion ? 0.95f : 0.35f);
            oblivionBtn.style.borderBottomColor = CosmicTheme.WithAlpha(CosmicTheme.Violet, canOblivion ? 0.95f : 0.35f);
            oblivionBtn.style.borderLeftColor = CosmicTheme.WithAlpha(CosmicTheme.Violet, canOblivion ? 0.95f : 0.35f);
            oblivionBtn.style.borderRightColor = CosmicTheme.WithAlpha(CosmicTheme.Violet, canOblivion ? 0.95f : 0.35f);
            oblivionBtn.SetEnabled(canOblivion);
            oblivionBtn.style.opacity = canOblivion ? 1f : 0.52f;
            oblivionBtn.tooltip = oblivionCount <= 0
                ? "Sem Poção do Esquecimento no inventário (compre com O Anão na Nave-Mãe)."
                : (canOblivion
                    ? "Consome 1 Poção do Esquecimento para zerar atributos salvos e devolver 100% dos pontos."
                    : "Todos os atributos já estão no valor base (10).");
            btnGroup.Add(oblivionBtn);

            bar.Add(btnGroup);
            return bar;
        }

        private VisualElement BuildAttributeExplanationPanel(CoreAttributeType attr, int unspent)
        {
            ResolveAttributePalette(attr, out Color primaryCol, out _, out _);

            var explainCard = new VisualElement { name = "levelup_explain_panel" };
            explainCard.AddToClassList("pd-dark-tooltip");
            explainCard.style.flexDirection = FlexDirection.Column;
            explainCard.style.marginTop = 2;
            explainCard.style.marginBottom = 12;
            CosmicUi.SetPadding(explainCard, 12f, 16f);
            var skin = CosmicSkin.Attach(explainCard, CosmicSurface.Panel, CosmicTheme.Cyan);
            skin.Accent2 = primaryCol;
            skin.Chamfer = 10f;
            skin.GlowPad = 8f;

            var topLine = new VisualElement { pickingMode = PickingMode.Ignore };
            topLine.style.flexDirection = FlexDirection.Row;
            topLine.style.alignItems = Align.Center;
            topLine.style.justifyContent = Justify.SpaceBetween;
            topLine.style.marginBottom = 4;

            var titleLbl = new Label($"✦  {AttributeNamePt(attr).ToUpperInvariant()}");
            titleLbl.style.fontSize = 13;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.letterSpacing = 1.0f;
            titleLbl.style.color = CosmicTheme.Gold;
            titleLbl.style.textShadow = CosmicUi.Glow(CosmicTheme.Gold, 6f, 0.55f);

            var perPtLbl = new Label(unspent > 0
                ? $"PRÓXIMO PONTO: {GetAttributePerPointShortHint(attr)}"
                : GetAttributePerPointShortHint(attr));
            perPtLbl.style.fontSize = 11;
            perPtLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            perPtLbl.style.color = unspent > 0 ? CosmicTheme.Hex(0x88F0FF) : CosmicTheme.TextMuted;

            topLine.Add(titleLbl);
            topLine.Add(perPtLbl);

            var explainText = new Label(GetAttributeExplanation(attr));
            explainText.style.color = CosmicTheme.Hex(0xE8F2FF);
            explainText.style.fontSize = 13;
            explainText.style.whiteSpace = WhiteSpace.Normal;
            explainText.style.marginTop = 0;
            explainText.style.marginBottom = 0;

            explainCard.Add(topLine);
            explainCard.Add(explainText);
            return explainCard;
        }

        private static string FormatResistancePercent(float pct)
        {
            float clamped = Mathf.Clamp(pct, 0f, 100f);
            bool hasFraction = Mathf.Abs(clamped - Mathf.Round(clamped)) > 0.04f;
            return hasFraction ? $"{clamped.ToString("F1", PtBr)}%" : $"{Mathf.RoundToInt(clamped)}%";
        }

        private VisualElement BuildDerivedStatsAndResistancesSection(CoreAttributeType selectedAttr, int unspent)
        {
            var container = new VisualElement { name = "levelup_stats_summary" };
            container.style.flexDirection = FlexDirection.Row;
            container.style.alignItems = Align.FlexStart;
            container.style.flexWrap = Wrap.Wrap;
            container.style.flexGrow = 0;
            container.style.flexShrink = 0;
            container.style.height = StyleKeyword.Auto;
            container.style.marginTop = 2;

            bool showPreview = unspent > 0;
            int maxHp = _unit != null ? _unit.MaxHp : 100;
            int maxMp = _unit != null ? _unit.MaxMp : 50;
            int atk = _unit != null ? _unit.EffectiveAtk : 20;
            int mag = _unit != null ? _unit.EffectiveMag : 15;
            int def = _unit != null ? _unit.EffectiveDef : 10;
            int spd = _unit != null ? _unit.EffectiveSpeed : 12;
            float critPct = _unit != null ? _unit.BonusCritChance * 100f : 5.0f;
            float dropBonusPct = _unit != null ? _unit.DropBonusChancePercent : 0f;
            float mpRegen = _unit != null ? _unit.PassiveMpRegenPerSecond : 0f;
            float maxWeight = _inventory != null ? _inventory.MaxWeight : 175f;
            // t509u: bônus PERMANENTE dos atributos em cada status ("139 (+4)") — continua visível depois de SALVAR —
            // e prévia EXATA do próximo ponto do atributo selecionado ("→ 143 (+4)").
            var lang = GameSettingsManager.CurrentLanguage;
            var attrBonus = AttributeChangeSummary.AttributeBonusTotals(_unit);
            var nextPt = showPreview ? AttributeChangeSummary.NextPointDelta(_unit, selectedAttr) : default;
            var selectedFx = AttributeChangeSummary.EffectsOf(selectedAttr);

            string Pv(AttributeStatKind k, float cur, float d)
            {
                if (d <= 0.0001f) return null;
                return $"→ {AttributeChangeSummary.FormatValue(k, cur + d, lang)} ({AttributeChangeSummary.FormatDelta(k, d, lang)})";
            }
            string Bn(AttributeStatKind k, float b)
            {
                if (_unit == null || b <= 0.0001f) return null;
                return $"({AttributeChangeSummary.FormatDelta(k, b, lang)})";
            }
            bool Hl(AttributeStatKind k)
            {
                for (int i = 0; i < selectedFx.Length; i++)
                    if (selectedFx[i].kind == k) return true;
                return false;
            }

            // ── COLUNA ESQUERDA: LISTA AAA DE STATUS DE COMBATE (altura automática sem corte!) ──
            var combatPanel = new VisualElement { name = "levelup_derived_stats_row" };
            combatPanel.style.flexDirection = FlexDirection.Column;
            combatPanel.style.flexGrow = 1.25f;
            combatPanel.style.flexShrink = 1;
            combatPanel.style.flexBasis = 0;
            combatPanel.style.minWidth = 340;
            combatPanel.style.height = StyleKeyword.Auto;
            combatPanel.style.marginRight = 14;
            combatPanel.style.marginBottom = 8;
            CosmicUi.SetPadding(combatPanel, 12f, 14f);
            var combatSkin = CosmicSkin.Attach(combatPanel, CosmicSurface.Panel, CosmicTheme.Cyan);
            combatSkin.Accent2 = CosmicTheme.Gold;
            combatSkin.Chamfer = 10f;
            combatSkin.GlowPad = 6f;

            combatPanel.Add(BuildStatLedgerHeader("✦  STATUS DE COMBATE", showPreview ? "ATUAL  →  PRÓXIMO" : "ATRIBUTOS ATIVOS", CosmicTheme.Cyan));

            int rowIdx = 0;
            AddCosmicStatListRow(combatPanel, rowIdx++, StatMicroIconKind.Hp, CosmicTheme.Life,
                "HP Máximo", maxHp.ToString(),
                Pv(AttributeStatKind.MaxHp, maxHp, nextPt.MaxHp), Hl(AttributeStatKind.MaxHp), Bn(AttributeStatKind.MaxHp, attrBonus.MaxHp));

            AddCosmicStatListRow(combatPanel, rowIdx++, StatMicroIconKind.Mp, CosmicTheme.Mana,
                "MP Máximo", maxMp.ToString(),
                Pv(AttributeStatKind.MaxMp, maxMp, nextPt.MaxMp), Hl(AttributeStatKind.MaxMp), Bn(AttributeStatKind.MaxMp, attrBonus.MaxMp));

            AddCosmicStatListRow(combatPanel, rowIdx++, StatMicroIconKind.PhysAtk, CosmicTheme.Gold,
                "Dano Físico", atk.ToString(),
                Pv(AttributeStatKind.PhysDamage, atk, nextPt.Atk), Hl(AttributeStatKind.PhysDamage), Bn(AttributeStatKind.PhysDamage, attrBonus.Atk));

            AddCosmicStatListRow(combatPanel, rowIdx++, StatMicroIconKind.MagAtk, CosmicTheme.Cyan,
                "Dano Mágico", mag.ToString(),
                Pv(AttributeStatKind.MagicDamage, mag, nextPt.Mag), Hl(AttributeStatKind.MagicDamage), Bn(AttributeStatKind.MagicDamage, attrBonus.Mag));

            AddCosmicStatListRow(combatPanel, rowIdx++, StatMicroIconKind.Defense, CosmicTheme.Hex(0x4EE88B),
                "Defesa Física", def.ToString(),
                Pv(AttributeStatKind.Defense, def, nextPt.Def), Hl(AttributeStatKind.Defense), Bn(AttributeStatKind.Defense, attrBonus.Def));

            AddCosmicStatListRow(combatPanel, rowIdx++, StatMicroIconKind.Speed, CosmicTheme.Hex(0x3EE5D4),
                "Velocidade", spd.ToString(),
                Pv(AttributeStatKind.Speed, spd, nextPt.Speed), Hl(AttributeStatKind.Speed), Bn(AttributeStatKind.Speed, attrBonus.Speed));

            AddCosmicStatListRow(combatPanel, rowIdx++, StatMicroIconKind.Crit, CosmicTheme.Hex(0xFFB84D),
                "Chance de Crítico", $"{critPct.ToString("F1", PtBr)}%",
                Pv(AttributeStatKind.CritChance, critPct, nextPt.CritPct), Hl(AttributeStatKind.CritChance), Bn(AttributeStatKind.CritChance, attrBonus.CritPct));

            AddCosmicStatListRow(combatPanel, rowIdx++, StatMicroIconKind.DropBonus, CosmicTheme.Hex(0x52F0A8),
                "Bônus de Drop", $"+{dropBonusPct.ToString("F1", PtBr)}%",
                Pv(AttributeStatKind.DropBonus, dropBonusPct, nextPt.DropPct), Hl(AttributeStatKind.DropBonus), Bn(AttributeStatKind.DropBonus, attrBonus.DropPct));

            AddCosmicStatListRow(combatPanel, rowIdx++, StatMicroIconKind.ManaRegen, CosmicTheme.Hex(0x6CE2FF),
                "Regen. de Mana", $"+{mpRegen.ToString("F1", PtBr)}/s",
                Pv(AttributeStatKind.ManaRegen, mpRegen, nextPt.ManaRegen), Hl(AttributeStatKind.ManaRegen), Bn(AttributeStatKind.ManaRegen, attrBonus.ManaRegen));

            int speedInvested = _unit != null ? _unit.SpeedStatDelta : 0;
            float movePct = SpeedStatRules.MovementBonusPercent(speedInvested);
            float moveNextPct = SpeedStatRules.MovementBonusPercent(speedInvested + 1);
            AddCosmicStatListRow(combatPanel, rowIdx++, StatMicroIconKind.Speed, SpeedJade,
                "Movimento (Speed)", $"+{FormatResistancePercent(movePct)}",
                showPreview && selectedAttr == CoreAttributeType.Speed && moveNextPct > movePct
                    ? $"→ +{FormatResistancePercent(moveNextPct)} (+{FormatResistancePercent(moveNextPct - movePct)})"
                    : null,
                selectedAttr == CoreAttributeType.Speed);

            AddCosmicStatListRow(combatPanel, rowIdx++, StatMicroIconKind.Weight, CosmicTheme.Hex(0xD8B46C),
                "Peso Máximo", $"{Mathf.RoundToInt(maxWeight)} kg",
                nextPt.WeightBonus > 0.0001f
                    ? $"→ {Mathf.RoundToInt(maxWeight + nextPt.WeightBonus)} kg ({AttributeChangeSummary.FormatDelta(AttributeStatKind.MaxWeight, nextPt.WeightBonus, lang)})"
                    : null,
                Hl(AttributeStatKind.MaxWeight), Bn(AttributeStatKind.MaxWeight, attrBonus.WeightBonus));

            // ── COLUNA DIREITA: LISTA AAA DE RESISTÊNCIAS ELEMENTAIS + PODER DE COMBATE ──
            var resPanel = new VisualElement { name = "levelup_resistances_row" };
            resPanel.style.flexDirection = FlexDirection.Column;
            resPanel.style.flexGrow = 0.95f;
            resPanel.style.flexShrink = 1;
            resPanel.style.flexBasis = 0;
            resPanel.style.minWidth = 310;
            resPanel.style.height = StyleKeyword.Auto;
            resPanel.style.marginBottom = 8;
            CosmicUi.SetPadding(resPanel, 12f, 14f);
            var resSkin = CosmicSkin.Attach(resPanel, CosmicSurface.Panel, CosmicTheme.Violet);
            resSkin.Accent2 = CosmicTheme.Cyan;
            resSkin.Chamfer = 10f;
            resSkin.GlowPad = 6f;

            string resRightTag = showPreview && selectedAttr == CoreAttributeType.Resistance ? "+0,5% ALEATÓRIO" : "MITIGAÇÃO";
            resPanel.Add(BuildStatLedgerHeader("✦  RESISTÊNCIAS ELEMENTAIS", resRightTag, CosmicTheme.Hex(0xC59BFF)));

            float fFire = _unit != null ? _unit.GetEffectiveElementalResistancePercent(ElementalResistanceSlot.Fire, includeEquipmentAllBonus: true) : 0f;
            float fIce = _unit != null ? _unit.GetEffectiveElementalResistancePercent(ElementalResistanceSlot.Ice, includeEquipmentAllBonus: true) : 0f;
            float fPoison = _unit != null ? _unit.GetEffectiveElementalResistancePercent(ElementalResistanceSlot.Poison, includeEquipmentAllBonus: true) : 0f;
            float fLightning = _unit != null ? _unit.GetEffectiveElementalResistancePercent(ElementalResistanceSlot.Lightning, includeEquipmentAllBonus: true) : 0f;
            float fCosmic = _unit != null ? _unit.GetEffectiveElementalResistancePercent(ElementalResistanceSlot.Cosmic, includeEquipmentAllBonus: true) : 0f;

            bool highlightRoll = _unit != null && _unit.HasLastRolledResistanceSlot && selectedAttr == CoreAttributeType.Resistance;
            AddCosmicResistanceListRow(resPanel, StatMicroIconKind.Fire, ElementalColorPalette.ForResistance(ElementalResistanceSlot.Fire), "Fogo", fFire,
                highlightRoll && _unit.LastRolledResistanceSlot == ElementalResistanceSlot.Fire);
            AddCosmicResistanceListRow(resPanel, StatMicroIconKind.Ice, ElementalColorPalette.ForResistance(ElementalResistanceSlot.Ice), "Gelo", fIce,
                highlightRoll && _unit.LastRolledResistanceSlot == ElementalResistanceSlot.Ice);
            AddCosmicResistanceListRow(resPanel, StatMicroIconKind.Poison, ElementalColorPalette.ForResistance(ElementalResistanceSlot.Poison), "Veneno", fPoison,
                highlightRoll && _unit.LastRolledResistanceSlot == ElementalResistanceSlot.Poison);
            AddCosmicResistanceListRow(resPanel, StatMicroIconKind.Lightning, ElementalColorPalette.ForResistance(ElementalResistanceSlot.Lightning), "Raio", fLightning,
                highlightRoll && _unit.LastRolledResistanceSlot == ElementalResistanceSlot.Lightning);
            AddCosmicResistanceListRow(resPanel, StatMicroIconKind.Cosmic, ElementalColorPalette.ForResistance(ElementalResistanceSlot.Cosmic), "Cósmico", fCosmic,
                highlightRoll && _unit.LastRolledResistanceSlot == ElementalResistanceSlot.Cosmic);

            // Poder de Combate saiu daqui (t510u): vive na placa dourada do pedestal da ficha (CombatPowerPlaque).

            container.Add(combatPanel);
            container.Add(resPanel);
            return container;
        }

        private static VisualElement BuildStatLedgerHeader(string title, string rightTag, Color accent)
        {
            var wrap = new VisualElement { pickingMode = PickingMode.Ignore };
            wrap.style.flexDirection = FlexDirection.Column;
            wrap.style.marginBottom = 8;

            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.style.flexDirection = FlexDirection.Row;
            top.style.alignItems = Align.Center;
            top.style.justifyContent = Justify.SpaceBetween;
            top.style.marginBottom = 6;

            var titleLbl = new Label(title);
            titleLbl.style.fontSize = 12f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.letterSpacing = 1.2f;
            titleLbl.style.color = CosmicTheme.Hex(0xFFE6A3);
            titleLbl.style.textShadow = CosmicUi.Glow(accent, 5f, 0.45f);
            titleLbl.style.marginTop = titleLbl.style.marginBottom = 0;

            var tagLbl = new Label(rightTag);
            tagLbl.style.fontSize = 10f;
            tagLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            tagLbl.style.letterSpacing = 0.8f;
            tagLbl.style.color = CosmicTheme.WithAlpha(accent, 0.85f);
            tagLbl.style.marginTop = tagLbl.style.marginBottom = 0;

            top.Add(titleLbl);
            top.Add(tagLbl);

            var divider = new VisualElement { pickingMode = PickingMode.Ignore };
            divider.style.height = 1.5f;
            divider.style.backgroundColor = CosmicTheme.WithAlpha(accent, 0.36f);

            wrap.Add(top);
            wrap.Add(divider);
            return wrap;
        }

        private static void AddCosmicStatListRow(
            VisualElement parent,
            int index,
            StatMicroIconKind iconKind,
            Color accent,
            string label,
            string value,
            string deltaPreview,
            bool highlighted,
            string persistentBonus = null)
        {
            var row = new VisualElement();
            row.AddToClassList("pd-status-pill");
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = 33;
            row.style.flexGrow = 0;
            row.style.flexShrink = 0;
            row.style.paddingLeft = 10;
            row.style.paddingRight = 12;
            row.style.paddingTop = 4;
            row.style.paddingBottom = 4;
            row.style.marginBottom = 4;
            row.style.borderLeftWidth = highlighted ? 3.5f : 2.5f;
            row.style.borderLeftColor = highlighted ? CosmicTheme.Gold : CosmicTheme.WithAlpha(accent, 0.72f);
            row.style.borderTopWidth = highlighted ? 1f : 0f;
            row.style.borderRightWidth = highlighted ? 1f : 0f;
            row.style.borderBottomWidth = 1f;
            Color borderSub = highlighted
                ? CosmicTheme.WithAlpha(CosmicTheme.Gold, 0.72f)
                : new Color(0.24f, 0.36f, 0.56f, 0.20f);
            row.style.borderTopColor = borderSub;
            row.style.borderRightColor = borderSub;
            row.style.borderBottomColor = borderSub;
            SetBorderRadius(row.style, 6f);
            row.style.backgroundColor = highlighted
                ? new Color(accent.r * 0.24f + 0.06f, accent.g * 0.22f + 0.07f, accent.b * 0.22f + 0.13f, 0.90f)
                : (index % 2 == 0
                    ? new Color(0.055f, 0.085f, 0.160f, 0.72f)
                    : new Color(0.038f, 0.062f, 0.125f, 0.56f));

            // Medalhão circular do ícone
            var iconBadge = new VisualElement { pickingMode = PickingMode.Ignore };
            iconBadge.style.width = 24;
            iconBadge.style.height = 24;
            iconBadge.style.marginRight = 10;
            iconBadge.style.flexShrink = 0;
            iconBadge.style.justifyContent = Justify.Center;
            iconBadge.style.alignItems = Align.Center;
            iconBadge.style.backgroundColor = new Color(accent.r * 0.18f + 0.03f, accent.g * 0.18f + 0.04f, accent.b * 0.18f + 0.09f, 0.95f);
            SetBorderWidth(iconBadge.style, 1f);
            SetBorderColor(iconBadge.style, CosmicTheme.WithAlpha(highlighted ? CosmicTheme.Gold : accent, 0.65f));
            SetBorderRadius(iconBadge.style, 12f);

            var iconEl = new VisualElement { pickingMode = PickingMode.Ignore };
            iconEl.style.width = 16;
            iconEl.style.height = 16;
            iconEl.generateVisualContent += ctx => PaintStatMicroIcon(ctx.painter2D, iconEl.layout.size, iconKind, accent);
            iconBadge.Add(iconEl);
            row.Add(iconBadge);

            // Nome do atributo de combate
            var nameLbl = new Label(label);
            nameLbl.pickingMode = PickingMode.Ignore;
            nameLbl.style.fontSize = 13.5f;
            nameLbl.style.unityFontStyleAndWeight = highlighted ? FontStyle.Bold : FontStyle.Normal;
            nameLbl.style.color = highlighted ? CosmicTheme.Hex(0xFFF3CF) : CosmicTheme.Hex(0xD4E3F7);
            nameLbl.style.flexShrink = 0;
            nameLbl.style.marginTop = nameLbl.style.marginBottom = 0;
            row.Add(nameLbl);

            // Linha guia discreta estilo ficha RPG AAA
            var leader = new VisualElement { pickingMode = PickingMode.Ignore };
            leader.style.flexGrow = 1;
            leader.style.height = 1f;
            leader.style.marginLeft = 10;
            leader.style.marginRight = 10;
            leader.style.backgroundColor = CosmicTheme.WithAlpha(highlighted ? CosmicTheme.Gold : accent, highlighted ? 0.34f : 0.14f);
            row.Add(leader);

            // Valor numérico principal
            var valLbl = new Label(value);
            valLbl.pickingMode = PickingMode.Ignore;
            valLbl.style.fontSize = 15.5f;
            valLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            valLbl.style.color = Color.white;
            valLbl.style.textShadow = highlighted ? CosmicUi.Glow(accent, 6f, 0.55f) : default;
            valLbl.style.marginTop = valLbl.style.marginBottom = 0;
            row.Add(valLbl);

            // "(+N)" PERMANENTE do bônus de atributos ao lado do valor — não some depois de SALVAR
            if (!string.IsNullOrEmpty(persistentBonus))
            {
                var bonusLbl = new Label($" {persistentBonus}") { name = "stat_attr_bonus" };
                bonusLbl.pickingMode = PickingMode.Ignore;
                bonusLbl.style.fontSize = 12.5f;
                bonusLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                bonusLbl.style.color = CosmicTheme.Hex(0x58E3A8);
                bonusLbl.style.marginTop = bonusLbl.style.marginBottom = 0;
                row.tooltip = "Bônus vindo dos atributos";
                row.Add(bonusLbl);
            }

            if (!string.IsNullOrEmpty(deltaPreview))
            {
                bool isLoss = deltaPreview.TrimStart().StartsWith("-", StringComparison.Ordinal);
                bool hasArrow = deltaPreview.Contains("→");
                Color dCol = isLoss ? CosmicTheme.Hex(0xFF7B8E) : CosmicTheme.Hex(0x6FFFA8);
                var deltaLbl = new Label(hasArrow ? $"  {deltaPreview}" : $"  ({deltaPreview})");
                deltaLbl.pickingMode = PickingMode.Ignore;
                deltaLbl.style.fontSize = 13f;
                deltaLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                deltaLbl.style.color = dCol;
                deltaLbl.style.textShadow = CosmicUi.Glow(dCol, 6f, 0.65f);
                deltaLbl.style.marginTop = deltaLbl.style.marginBottom = 0;
                row.Add(deltaLbl);
            }

            parent.Add(row);
        }

        private static void AddCosmicResistanceListRow(
            VisualElement parent,
            StatMicroIconKind iconKind,
            Color accent,
            string label,
            float resistPercent,
            bool highlighted = false)
        {
            float clamped = Mathf.Clamp(resistPercent, 0f, 100f);
            float fillRatio = Mathf.Clamp01(clamped / 75f);

            var row = new VisualElement();
            row.AddToClassList("pd-status-pill");
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = 40;
            row.style.flexGrow = 0;
            row.style.flexShrink = 0;
            row.style.paddingLeft = 10;
            row.style.paddingRight = 12;
            row.style.paddingTop = 5;
            row.style.paddingBottom = 5;
            row.style.marginBottom = 6;
            row.style.backgroundColor = highlighted
                ? new Color(accent.r * 0.24f + 0.06f, accent.g * 0.22f + 0.07f, accent.b * 0.22f + 0.13f, 0.90f)
                : new Color(0.050f, 0.076f, 0.148f, 0.78f);
            row.style.borderLeftWidth = highlighted ? 3.5f : 2.5f;
            row.style.borderLeftColor = highlighted ? CosmicTheme.Gold : CosmicTheme.WithAlpha(accent, 0.85f);
            row.style.borderTopWidth = 1f;
            row.style.borderRightWidth = 1f;
            row.style.borderBottomWidth = 1f;
            Color rim = highlighted
                ? CosmicTheme.WithAlpha(CosmicTheme.Gold, 0.82f)
                : CosmicTheme.WithAlpha(accent, clamped > 0.01f ? 0.45f : 0.22f);
            row.style.borderTopColor = rim;
            row.style.borderRightColor = rim;
            row.style.borderBottomColor = rim;
            SetBorderRadius(row.style, 7f);

            // Medalhão elemental
            var iconBadge = new VisualElement { pickingMode = PickingMode.Ignore };
            iconBadge.style.width = 26;
            iconBadge.style.height = 26;
            iconBadge.style.marginRight = 10;
            iconBadge.style.flexShrink = 0;
            iconBadge.style.justifyContent = Justify.Center;
            iconBadge.style.alignItems = Align.Center;
            iconBadge.style.backgroundColor = new Color(accent.r * 0.20f + 0.03f, accent.g * 0.20f + 0.04f, accent.b * 0.20f + 0.08f, 0.96f);
            SetBorderWidth(iconBadge.style, 1.1f);
            SetBorderColor(iconBadge.style, CosmicTheme.WithAlpha(highlighted ? CosmicTheme.Gold : accent, 0.75f));
            SetBorderRadius(iconBadge.style, 13f);

            var iconEl = new VisualElement { pickingMode = PickingMode.Ignore };
            iconEl.style.width = 17;
            iconEl.style.height = 17;
            iconEl.generateVisualContent += ctx => PaintStatMicroIcon(ctx.painter2D, iconEl.layout.size, iconKind, accent);
            iconBadge.Add(iconEl);
            row.Add(iconBadge);

            // Coluna central: Nome + Barra medidora RPG (0% -> 75% cap)
            var midCol = new VisualElement { pickingMode = PickingMode.Ignore };
            midCol.style.flexDirection = FlexDirection.Column;
            midCol.style.flexGrow = 1;
            midCol.style.marginRight = 12;

            var nameLbl = new Label(highlighted ? $"{label}  ★ +0,5%" : label);
            nameLbl.pickingMode = PickingMode.Ignore;
            nameLbl.style.fontSize = 13f;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = highlighted ? CosmicTheme.Hex(0xFFF3CF) : CosmicTheme.Hex(0xDCE9FA);
            nameLbl.style.marginTop = 0;
            nameLbl.style.marginBottom = 4;
            midCol.Add(nameLbl);

            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.style.height = 6;
            track.style.width = Length.Percent(100);
            track.style.backgroundColor = new Color(0.025f, 0.040f, 0.085f, 0.95f);
            SetBorderWidth(track.style, 1f);
            SetBorderColor(track.style, CosmicTheme.WithAlpha(accent, 0.30f));
            SetBorderRadius(track.style, 3f);
            track.style.overflow = Overflow.Hidden;

            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.style.height = Length.Percent(100);
            fill.style.width = Length.Percent(Mathf.Max(clamped > 0.01f ? 4f : 0f, fillRatio * 100f));
            fill.style.backgroundColor = accent;
            SetBorderRadius(fill.style, 2f);
            track.Add(fill);
            midCol.Add(track);
            row.Add(midCol);

            // Porcentagem à direita (com suporte a 0,5% da Resistência)
            var valLbl = new Label(FormatResistancePercent(clamped));
            valLbl.pickingMode = PickingMode.Ignore;
            valLbl.style.minWidth = 46;
            valLbl.style.unityTextAlign = TextAnchor.MiddleRight;
            valLbl.style.fontSize = 15f;
            valLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            valLbl.style.color = clamped > 0.01f ? Color.Lerp(accent, Color.white, 0.5f) : CosmicTheme.Hex(0x9BB0CE);
            valLbl.style.textShadow = clamped > 0.01f ? CosmicUi.Glow(accent, 5f, 0.55f) : default;
            valLbl.style.marginTop = valLbl.style.marginBottom = 0;
            row.Add(valLbl);

            parent.Add(row);
        }

        private static void AddCosmicStatPill(
            VisualElement parent,
            StatMicroIconKind iconKind,
            Color accent,
            string labelText,
            string valueText,
            string previewText,
            bool highlight)
        {
            var pill = new VisualElement { pickingMode = PickingMode.Ignore };
            pill.style.flexDirection = FlexDirection.Row;
            pill.style.alignItems = Align.Center;
            pill.style.height = 28;
            pill.style.paddingLeft = 8;
            pill.style.paddingRight = 9;
            pill.style.marginRight = 6;
            pill.style.marginBottom = 4;
            pill.style.backgroundColor = new Color(0.052f, 0.078f, 0.148f, 0.90f);
            SetBorderWidth(pill.style, highlight ? 1.5f : 1f);
            SetBorderColor(pill.style, CosmicTheme.WithAlpha(accent, highlight ? 0.90f : 0.45f));
            SetBorderRadius(pill.style, 7f);

            var iconEl = new VisualElement { pickingMode = PickingMode.Ignore };
            iconEl.style.width = 15;
            iconEl.style.height = 15;
            iconEl.style.marginRight = 5;
            iconEl.generateVisualContent += ctx => PaintStatMicroIcon(ctx.painter2D, iconEl.layout.size, iconKind, accent);
            pill.Add(iconEl);

            var lbl = new Label($"{labelText}: {valueText}");
            lbl.pickingMode = PickingMode.Ignore;
            lbl.style.fontSize = 11.5f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = CosmicTheme.Hex(0xE8F1FF);
            lbl.style.marginTop = lbl.style.marginBottom = 0;
            pill.Add(lbl);

            if (!string.IsNullOrEmpty(previewText))
            {
                var pLbl = new Label($" ({previewText})");
                pLbl.pickingMode = PickingMode.Ignore;
                pLbl.style.fontSize = 11f;
                pLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                pLbl.style.color = previewText.StartsWith("-") ? CosmicTheme.Hex(0xFF7B8E) : CosmicTheme.Hex(0x7BF29A);
                pLbl.style.marginTop = pLbl.style.marginBottom = 0;
                pill.Add(pLbl);
            }

            parent.Add(pill);
        }

        // =========================================================================
        // 2. BARRAS HP/MP CÓSMICAS & ANEL CELESTIAL DO PALCO 3D (COLUNA DIREITA)
        // =========================================================================
        private VisualElement BuildHeroShowcaseVitalBars()
        {
            var row = new VisualElement { name = "hero_showcase_vitals_bars" };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.Center;
            row.style.marginTop = 4;
            row.style.marginBottom = 2;

            row.Add(BuildMiniShowcaseBar("hero_hp_bar", CosmicTheme.Life, CosmicTheme.Hex(0xFF7B8E), out _heroHpBarFill, out _heroHpBarValue, 12));
            row.Add(BuildMiniShowcaseBar("hero_mp_bar", CosmicTheme.Mana, CosmicTheme.Hex(0x7AD4FF), out _heroMpBarFill, out _heroMpBarValue, 0));
            return row;
        }

        private static VisualElement BuildMiniShowcaseBar(
            string name,
            Color barColor,
            Color textAccent,
            out VisualElement fillOut,
            out Label labelOut,
            float marginRight)
        {
            var host = new VisualElement { name = name };
            host.style.flexDirection = FlexDirection.Row;
            host.style.alignItems = Align.Center;
            host.style.marginRight = marginRight;

            var track = new VisualElement();
            track.style.width = 96;
            track.style.height = 10;
            track.style.marginRight = 6;
            track.style.backgroundColor = new Color(0.04f, 0.06f, 0.13f, 0.94f);
            SetBorderWidth(track.style, 1f);
            SetBorderColor(track.style, CosmicTheme.WithAlpha(barColor, 0.65f));
            SetBorderRadius(track.style, 4f);
            track.style.overflow = Overflow.Hidden;

            var fill = new VisualElement();
            fill.style.height = Length.Percent(100);
            fill.style.width = Length.Percent(100);
            fill.style.backgroundColor = barColor;
            SetBorderRadius(fill.style, 3f);
            track.Add(fill);
            fillOut = fill;

            var lbl = new Label();
            lbl.style.fontSize = 12;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = textAccent;
            lbl.style.textShadow = CosmicUi.Glow(barColor, 4f, 0.45f);
            lbl.style.marginTop = lbl.style.marginBottom = 0;
            labelOut = lbl;

            host.Add(track);
            host.Add(lbl);
            return host;
        }

        private static VisualElement BuildHeroCosmicConstellationHalo()
        {
            var halo = new VisualElement { name = "hero_cosmic_constellation_ring", pickingMode = PickingMode.Ignore };
            halo.style.position = Position.Absolute;
            halo.style.left = Length.Percent(3);
            halo.style.right = Length.Percent(3);
            halo.style.top = Length.Percent(2);
            halo.style.bottom = Length.Percent(20);

            var ringTex = Resources.Load<Texture2D>(AttrArtRoot + "hero_pedestal_constellation_ring");
            if (ringTex != null)
            {
                halo.style.backgroundImage = new StyleBackground(ringTex);
                halo.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                halo.style.opacity = 0.62f;
            }
            else
            {
                halo.generateVisualContent += ctx => PaintHeroConstellationHalo(ctx.painter2D, halo.layout.size);
            }
            return halo;
        }

        // =========================================================================
        // 3. HELPERS DE METADADOS & PALETA POR ATRIBUTO
        // =========================================================================
        private static string AttributeKey(CoreAttributeType attr)
        {
            switch (attr)
            {
                case CoreAttributeType.Strength: return "str";
                case CoreAttributeType.Intelligence: return "int";
                case CoreAttributeType.Dexterity: return "dex";
                case CoreAttributeType.Stamina: return "vit";
                case CoreAttributeType.Dharma: return "dharma";
                case CoreAttributeType.Resistance: return "resistance";
                case CoreAttributeType.Wisdom: return "wisdom";
                case CoreAttributeType.Speed: return "speed";
                default: return "attr";
            }
        }

        private static string GetAttributePerPointShortHint(CoreAttributeType attr)
        {
            switch (attr)
            {
                case CoreAttributeType.Strength: return "+2 Dano Físico  ·  +2,5 kg Peso Máx.";
                case CoreAttributeType.Intelligence: return "+2 Dano Mágico  ·  +4 MP Máx.";
                case CoreAttributeType.Dexterity: return "+1 Velocidade  ·  +1% Crítico (a cada 2 pts)";
                case CoreAttributeType.Stamina: return "+8 HP Máx.  ·  +1 Defesa Física  ·  +1,5 kg Peso Máx.";
                case CoreAttributeType.Dharma: return "+0,1% Drop Bônus  ·  +0,5% Crítico";
                case CoreAttributeType.Resistance: return "+0,5% Resist. Elemental (aleatória)";
                case CoreAttributeType.Wisdom: return "+0,2 Mana/s (Regen. Passiva)";
                case CoreAttributeType.Speed: return SpeedCardMicrocopy();
                default: return "";
            }
        }

        private static void ResolveAttributePalette(CoreAttributeType attr, out Color primary, out Color secondary, out Color orb)
        {
            switch (attr)
            {
                case CoreAttributeType.Strength:
                    primary = CosmicTheme.Gold;
                    secondary = CosmicTheme.Hex(0xE08B2E);
                    orb = CosmicTheme.Gold;
                    break;
                case CoreAttributeType.Intelligence:
                    primary = CosmicTheme.Hex(0x5EB8FF);
                    secondary = CosmicTheme.Violet;
                    orb = CosmicTheme.Cyan;
                    break;
                case CoreAttributeType.Dexterity:
                    primary = CosmicTheme.Hex(0x63D8FF);
                    secondary = CosmicTheme.Hex(0x748BFF);
                    orb = CosmicTheme.Cyan;
                    break;
                case CoreAttributeType.Dharma:
                    primary = CosmicTheme.Hex(0x4EE8A8);
                    secondary = CosmicTheme.Gold;
                    orb = CosmicTheme.Gold;
                    break;
                case CoreAttributeType.Resistance:
                    primary = CosmicTheme.Hex(0xB87BFF);
                    secondary = CosmicTheme.Hex(0x52D6FF);
                    orb = CosmicTheme.Cyan;
                    break;
                case CoreAttributeType.Wisdom:
                    primary = CosmicTheme.Hex(0x4AD4FF);
                    secondary = CosmicTheme.Hex(0x7C6BFF);
                    orb = CosmicTheme.Cyan;
                    break;
                case CoreAttributeType.Speed:
                    primary = SpeedJade;
                    secondary = SpeedGoldVine;
                    orb = CosmicTheme.Gold;
                    break;
                case CoreAttributeType.Stamina:
                default:
                    primary = CosmicTheme.Hex(0xFF7A85);
                    secondary = CosmicTheme.Gold;
                    orb = CosmicTheme.Gold;
                    break;
            }
        }

        // =========================================================================
        // 4. PAINTER2D — ARTE CÓSMICA NEBULA, CONSTELAÇÕES, ESCUDO & ORBES "+1"
        // =========================================================================
        private static void PaintPointsCrest(Painter2D p2, Vector2 size, bool active)
        {
            if (size.x < 8f || size.y < 8f) return;
            Vector2 c = size * 0.5f;
            float r = Mathf.Min(size.x, size.y) * 0.44f;
            Color accent = active ? CosmicTheme.Gold : CosmicTheme.Cyan;

            // Halo solar / cósmico difuso
            for (int k = 6; k >= 1; k--)
            {
                p2.fillColor = CosmicTheme.WithAlpha(accent, (active ? 0.055f : 0.025f) * (7 - k) * 0.28f);
                p2.BeginPath();
                p2.Arc(c, r * (0.95f + k * 0.13f), 0f, 360f);
                p2.Fill();
            }

            // Anel orbital fino de energia
            p2.strokeColor = CosmicTheme.WithAlpha(accent, active ? 0.65f : 0.30f);
            p2.lineWidth = 1.4f;
            p2.BeginPath();
            p2.Arc(c, r * 1.15f, -35f, 225f);
            p2.Stroke();

            // Polígono do escudo hexagonal
            Vector2[] shield =
            {
                new Vector2(c.x, c.y - r * 1.04f),
                new Vector2(c.x + r * 0.88f, c.y - r * 0.50f),
                new Vector2(c.x + r * 0.76f, c.y + r * 0.44f),
                new Vector2(c.x, c.y + r * 1.06f),
                new Vector2(c.x - r * 0.76f, c.y + r * 0.44f),
                new Vector2(c.x - r * 0.88f, c.y - r * 0.50f)
            };

            p2.fillColor = active ? new Color(0.14f, 0.11f, 0.06f, 1f) : new Color(0.05f, 0.08f, 0.16f, 1f);
            FillPolygon(p2, shield);

            // Brilho interno superior
            p2.fillColor = CosmicTheme.WithAlpha(accent, active ? 0.22f : 0.09f);
            p2.BeginPath();
            p2.Arc(new Vector2(c.x, c.y - r * 0.25f), r * 0.62f, 0f, 360f);
            p2.Fill();

            // Borda dupla metálica dourada
            p2.strokeColor = CosmicTheme.WithAlpha(accent, active ? 0.96f : 0.55f);
            p2.lineWidth = 2.4f;
            StrokePolygon(p2, shield);

            // Faíscas cósmicas ao redor do escudo
            if (active)
            {
                DrawFourPointStar(p2, new Vector2(c.x - r * 0.95f, c.y - r * 0.75f), 4.5f, CosmicTheme.Hex(0xFFF3B8));
                DrawFourPointStar(p2, new Vector2(c.x + r * 0.92f, c.y + r * 0.62f), 3.6f, CosmicTheme.Gold);
            }
        }

        private static void PaintAttributeCard(
            Painter2D p2,
            Vector2 size,
            CoreAttributeType attr,
            bool selected,
            bool hovered,
            bool flash,
            Color primary,
            Color secondary,
            bool hasCustomTexture)
        {
            if (size.x < 24f || size.y < 16f) return;
            float w = size.x;
            float h = size.y;
            float cham = 9f;
            Color borderCol = selected ? CosmicTheme.Gold : (hovered ? Color.Lerp(primary, Color.white, 0.35f) : Color.Lerp(primary, CosmicTheme.Hex(0x8AA6CC), 0.45f));

            Vector2[] poly = BuildChamferedRect(w, h, cham);

            // Glow externo suave (forte quando selecionado ou em flash pós-alocação)
            float glowBoost = (selected ? 1.0f : (hovered ? 0.65f : 0.25f)) + (flash ? 0.65f : 0f);
            for (int k = 4; k >= 1; k--)
            {
                p2.strokeColor = CosmicTheme.WithAlpha(borderCol, 0.075f * glowBoost * (5 - k) * 0.45f);
                p2.lineWidth = k * 3.4f;
                StrokePolygon(p2, poly);
            }

            if (!hasCustomTexture)
            {
                // Fundo vidro espacial escuro
                p2.fillColor = selected
                    ? new Color(0.11f, 0.09f, 0.07f, 0.92f)
                    : new Color(0.045f, 0.068f, 0.135f, 0.90f);
                FillPolygon(p2, poly);

                // Nebulosa horizontal em nuvens suaves (centro-esquerda até a barra diagonal)
                Color nebA = selected ? CosmicTheme.Gold : primary;
                Color nebB = selected ? CosmicTheme.Hex(0xFFB347) : secondary;
                PaintNebulaCloud(p2, new Vector2(w * 0.42f, h * 0.52f), h * 0.85f, nebA, selected ? 0.22f : 0.14f);
                PaintNebulaCloud(p2, new Vector2(w * 0.56f, h * 0.38f), h * 0.72f, nebB, selected ? 0.16f : 0.12f);
                PaintNebulaCloud(p2, new Vector2(w * 0.28f, h * 0.45f), h * 0.62f, Color.Lerp(nebA, Color.white, 0.3f), selected ? 0.12f : 0.07f);

                // Estrelinhas sutis na faixa cósmica
                int seed = ((int)attr + 1) * 19;
                for (int i = 0; i < 16; i++)
                {
                    float fx = Mathf.Repeat(Mathf.Sin((i + seed) * 12.9898f) * 43758.5453f, 1f);
                    float fy = Mathf.Repeat(Mathf.Sin((i + seed) * 78.233f) * 19341.123f, 1f);
                    float sx = 66f + fx * (w - 135f);
                    float sy = 8f + fy * (h - 16f);
                    p2.fillColor = new Color(0.92f, 0.96f, 1f, 0.22f + (i % 4) * 0.14f);
                    p2.BeginPath();
                    p2.Arc(new Vector2(sx, sy), 0.7f + (i % 3) * 0.4f, 0f, 360f);
                    p2.Fill();
                }

                // Painel diagonal translúcido à direita (efeito vidro chanfrado igual ao print AAA)
                float slashX = w * 0.61f;
                Vector2[] rightGlass =
                {
                    new Vector2(slashX + 18f, 2f),
                    new Vector2(w - cham, 2f),
                    new Vector2(w - 2f, cham),
                    new Vector2(w - 2f, h - cham),
                    new Vector2(w - cham, h - 2f),
                    new Vector2(slashX - 10f, h - 2f)
                };
                p2.fillColor = new Color(0.03f, 0.05f, 0.11f, 1f);
                FillPolygon(p2, rightGlass);

                // Linha diagonal luminosa separando a nebulosa do bloco de valor
                p2.strokeColor = CosmicTheme.WithAlpha(borderCol, selected ? 0.55f : 0.30f);
                p2.lineWidth = 1.2f;
                p2.BeginPath();
                p2.MoveTo(new Vector2(slashX + 18f, 2f));
                p2.LineTo(new Vector2(slashX - 10f, h - 2f));
                p2.Stroke();

                // Motivo constelação / símbolo luminoso exclusivo de cada atributo
                PaintAttributeCardConstellation(p2, attr, w, h, slashX, selected, primary, secondary);
            }

            // Borda externa metálica principal + linha interna fina
            p2.strokeColor = CosmicTheme.WithAlpha(borderCol, selected ? 0.98f : (hovered ? 0.85f : 0.62f));
            p2.lineWidth = selected ? 2.1f : 1.35f;
            StrokePolygon(p2, poly);

            Vector2[] innerPoly = BuildChamferedRectInset(w, h, cham - 1.5f, 3.5f);
            p2.strokeColor = CosmicTheme.WithAlpha(borderCol, selected ? 0.38f : 0.18f);
            p2.lineWidth = 0.9f;
            StrokePolygon(p2, innerPoly);

            // Micro-brilhos estelares nas quinas do cartão selecionado
            if (selected)
            {
                DrawFourPointStar(p2, new Vector2(w - 10f, 8f), 4.5f, CosmicTheme.Hex(0xFFF6C4));
                DrawFourPointStar(p2, new Vector2(8f, h - 8f), 3.5f, CosmicTheme.Gold);
            }
        }

        private static void PaintAttributeCardConstellation(
            Painter2D p2,
            CoreAttributeType attr,
            float w,
            float h,
            float slashX,
            bool selected,
            Color primary,
            Color secondary)
        {
            float cy = h * 0.5f;
            Color ink = Color.Lerp(selected ? CosmicTheme.Gold : primary, Color.white, 0.45f);

            switch (attr)
            {
                case CoreAttributeType.Strength:
                {
                    // Feixe estelar solar + 2 chevrons energéticos
                    float cx = slashX + 34f;
                    DrawFourPointStar(p2, new Vector2(w * 0.46f, cy - 3f), 8f, CosmicTheme.WithAlpha(CosmicTheme.Hex(0xFFF3B8), 0.75f));
                    p2.strokeColor = CosmicTheme.WithAlpha(ink, 0.55f);
                    p2.lineWidth = 1.6f;
                    for (int k = 0; k < 2; k++)
                    {
                        float ox = cx + k * 10f;
                        p2.BeginPath();
                        p2.MoveTo(new Vector2(ox - 5f, cy - 9f));
                        p2.LineTo(new Vector2(ox + 4f, cy));
                        p2.LineTo(new Vector2(ox - 5f, cy + 9f));
                        p2.Stroke();
                    }
                    break;
                }
                case CoreAttributeType.Intelligence:
                {
                    // Constelação neural de nós interligados (igual ao print!)
                    float ox = slashX + 36f;
                    Vector2[] pts =
                    {
                        new Vector2(ox - 16f, cy + 6f),
                        new Vector2(ox - 5f, cy - 8f),
                        new Vector2(ox + 7f, cy + 2f),
                        new Vector2(ox + 18f, cy - 7f),
                        new Vector2(ox + 12f, cy + 12f)
                    };
                    p2.strokeColor = CosmicTheme.WithAlpha(ink, 0.65f);
                    p2.lineWidth = 1.3f;
                    p2.BeginPath();
                    p2.MoveTo(pts[0]); p2.LineTo(pts[1]); p2.LineTo(pts[2]); p2.LineTo(pts[3]);
                    p2.MoveTo(pts[2]); p2.LineTo(pts[4]);
                    p2.Stroke();
                    for (int i = 0; i < pts.Length; i++)
                    {
                        p2.fillColor = CosmicTheme.WithAlpha(Color.white, 0.88f);
                        p2.BeginPath();
                        p2.Arc(pts[i], i == 2 ? 2.8f : 2.1f, 0f, 360f);
                        p2.Fill();
                    }
                    break;
                }
                case CoreAttributeType.Dexterity:
                {
                    // Cometa cadente + rastro luminoso + estrela 4 pontas (igual ao print!)
                    float ox = slashX + 40f;
                    p2.strokeColor = CosmicTheme.WithAlpha(ink, 0.72f);
                    p2.lineWidth = 1.8f;
                    p2.BeginPath();
                    p2.MoveTo(new Vector2(ox - 18f, cy + 11f));
                    p2.LineTo(new Vector2(ox + 6f, cy - 5f));
                    p2.Stroke();
                    p2.lineWidth = 1.0f;
                    p2.strokeColor = CosmicTheme.WithAlpha(ink, 0.45f);
                    p2.BeginPath();
                    p2.MoveTo(new Vector2(ox - 14f, cy + 14f));
                    p2.LineTo(new Vector2(ox + 3f, cy + 1f));
                    p2.MoveTo(new Vector2(ox - 20f, cy + 4f));
                    p2.LineTo(new Vector2(ox - 2f, cy - 7f));
                    p2.Stroke();
                    DrawFourPointStar(p2, new Vector2(ox + 9f, cy - 7f), 8.5f, CosmicTheme.Hex(0xE8F8FF));
                    break;
                }
                case CoreAttributeType.Stamina:
                {
                    // Coração cósmico luminoso + pulso ECG sutil (igual ao print!)
                    float hx = w * 0.48f;
                    PaintGlowHeart(p2, new Vector2(hx, cy), 14f, CosmicTheme.Hex(0xFF6B7B));

                    float ox = slashX + 36f;
                    p2.strokeColor = CosmicTheme.WithAlpha(Color.Lerp(primary, Color.white, 0.45f), 0.75f);
                    p2.lineWidth = 1.6f;
                    p2.BeginPath();
                    p2.MoveTo(new Vector2(ox - 18f, cy + 1f));
                    p2.LineTo(new Vector2(ox - 9f, cy + 1f));
                    p2.LineTo(new Vector2(ox - 4f, cy - 10f));
                    p2.LineTo(new Vector2(ox + 2f, cy + 10f));
                    p2.LineTo(new Vector2(ox + 7f, cy - 4f));
                    p2.LineTo(new Vector2(ox + 12f, cy + 1f));
                    p2.LineTo(new Vector2(ox + 20f, cy + 1f));
                    p2.Stroke();
                    break;
                }
                case CoreAttributeType.Dharma:
                {
                    // Roda do Darma / estrela octogonal da fortuna
                    float ox = slashX + 36f;
                    p2.strokeColor = CosmicTheme.WithAlpha(ink, 0.72f);
                    p2.lineWidth = 1.4f;
                    p2.BeginPath(); p2.Arc(new Vector2(ox, cy), 12f, 0f, 360f); p2.Stroke();
                    DrawFourPointStar(p2, new Vector2(ox, cy), 9f, CosmicTheme.WithAlpha(CosmicTheme.Gold, 0.85f));
                    break;
                }
                case CoreAttributeType.Resistance:
                {
                    // Prisma hexagonal de proteção elemental
                    float ox = slashX + 36f;
                    p2.strokeColor = CosmicTheme.WithAlpha(ink, 0.72f);
                    p2.lineWidth = 1.5f;
                    Vector2[] hex = new Vector2[6];
                    for (int k = 0; k < 6; k++)
                    {
                        float a = (k * 60f - 30f) * Mathf.Deg2Rad;
                        hex[k] = new Vector2(ox + Mathf.Cos(a) * 12f, cy + Mathf.Sin(a) * 12f);
                    }
                    StrokePolygon(p2, hex);
                    p2.BeginPath(); p2.Arc(new Vector2(ox, cy), 4.5f, 0f, 360f); p2.Stroke();
                    break;
                }
                case CoreAttributeType.Wisdom:
                {
                    // Ondas de fluxo de mana astral + gota luminosa
                    float ox = slashX + 36f;
                    p2.strokeColor = CosmicTheme.WithAlpha(ink, 0.70f);
                    p2.lineWidth = 1.5f;
                    p2.BeginPath(); p2.Arc(new Vector2(ox, cy), 13f, 200f, 340f); p2.Stroke();
                    p2.BeginPath(); p2.Arc(new Vector2(ox, cy), 8.5f, 20f, 160f); p2.Stroke();
                    DrawFourPointStar(p2, new Vector2(ox, cy), 5.5f, CosmicTheme.Hex(0xA6F2FF));
                    break;
                }
            }
        }

        private static void PaintIconSocketFrame(Painter2D p2, Vector2 size, Color accent, bool selected)
        {
            if (size.x < 8f || size.y < 8f) return;
            Vector2[] poly = BuildChamferedRect(size.x, size.y, 7f);
            p2.fillColor = selected ? new Color(0.16f, 0.12f, 0.05f, 1f) : new Color(0.06f, 0.09f, 0.18f, 1f);
            FillPolygon(p2, poly);

            p2.fillColor = CosmicTheme.WithAlpha(accent, selected ? 0.22f : 0.12f);
            p2.BeginPath();
            p2.Arc(size * 0.5f, size.x * 0.34f, 0f, 360f);
            p2.Fill();

            p2.strokeColor = CosmicTheme.WithAlpha(accent, selected ? 0.96f : 0.65f);
            p2.lineWidth = selected ? 2.0f : 1.4f;
            StrokePolygon(p2, poly);
        }

        private static void PaintAttributeVectorIcon(Painter2D p2, Vector2 size, CoreAttributeType attr, Color ink)
        {
            Vector2 c = size * 0.5f;
            p2.fillColor = ink;
            p2.strokeColor = ink;
            p2.lineWidth = 2.0f;
            p2.lineJoin = LineJoin.Round;
            p2.lineCap = LineCap.Round;

            switch (attr)
            {
                case CoreAttributeType.Strength:
                {
                    // Punho erguido estilizado (Força)
                    Vector2[] fist =
                    {
                        new Vector2(c.x - 8f, c.y + 11f),
                        new Vector2(c.x - 10f, c.y - 2f),
                        new Vector2(c.x - 9f, c.y - 10f),
                        new Vector2(c.x + 8f, c.y - 10f),
                        new Vector2(c.x + 10f, c.y + 1f),
                        new Vector2(c.x + 6f, c.y + 11f)
                    };
                    FillPolygon(p2, fist);
                    // Ranhuras dos dedos
                    p2.strokeColor = new Color(0.10f, 0.08f, 0.04f, 0.85f);
                    p2.lineWidth = 1.5f;
                    for (int i = -1; i <= 1; i++)
                    {
                        float x = c.x + i * 4.4f;
                        p2.BeginPath();
                        p2.MoveTo(new Vector2(x, c.y - 10f));
                        p2.LineTo(new Vector2(x, c.y - 2.5f));
                        p2.Stroke();
                    }
                    // Polegar dobrado
                    p2.BeginPath();
                    p2.MoveTo(new Vector2(c.x - 8f, c.y - 1f));
                    p2.LineTo(new Vector2(c.x + 3f, c.y - 1f));
                    p2.Stroke();
                    break;
                }
                case CoreAttributeType.Intelligence:
                {
                    // Cérebro / circuitos cósmicos (Inteligência)
                    p2.BeginPath();
                    p2.Arc(new Vector2(c.x - 4.5f, c.y - 3f), 7f, 80f, 290f);
                    p2.Stroke();
                    p2.BeginPath();
                    p2.Arc(new Vector2(c.x + 4.5f, c.y - 3f), 7f, -110f, 100f);
                    p2.Stroke();
                    p2.BeginPath();
                    p2.Arc(new Vector2(c.x - 3.5f, c.y + 4.5f), 5.5f, 40f, 230f);
                    p2.Stroke();
                    p2.BeginPath();
                    p2.Arc(new Vector2(c.x + 3.5f, c.y + 4.5f), 5.5f, -50f, 140f);
                    p2.Stroke();
                    // Sinapses luminosas centrais
                    p2.BeginPath();
                    p2.MoveTo(new Vector2(c.x, c.y - 10f));
                    p2.LineTo(new Vector2(c.x, c.y + 9f));
                    p2.Stroke();
                    p2.fillColor = Color.white;
                    p2.BeginPath(); p2.Arc(new Vector2(c.x - 4f, c.y - 3f), 1.8f, 0f, 360f); p2.Fill();
                    p2.BeginPath(); p2.Arc(new Vector2(c.x + 4f, c.y + 2f), 1.8f, 0f, 360f); p2.Fill();
                    break;
                }
                case CoreAttributeType.Dexterity:
                {
                    // Bota alada (Destreza)
                    Vector2[] boot =
                    {
                        new Vector2(c.x - 5f, c.y - 10f),
                        new Vector2(c.x + 3f, c.y - 10f),
                        new Vector2(c.x + 3f, c.y + 3f),
                        new Vector2(c.x + 11f, c.y + 6f),
                        new Vector2(c.x + 11f, c.y + 11f),
                        new Vector2(c.x - 7f, c.y + 11f)
                    };
                    FillPolygon(p2, boot);
                    // Asas de velocidade à esquerda
                    p2.strokeColor = ink;
                    p2.lineWidth = 2.0f;
                    for (int k = 0; k < 3; k++)
                    {
                        float y = c.y - 6f + k * 4.5f;
                        p2.BeginPath();
                        p2.MoveTo(new Vector2(c.x - 6f, y));
                        p2.LineTo(new Vector2(c.x - 13f + k * 1.5f, y - 3.5f));
                        p2.Stroke();
                    }
                    break;
                }
                case CoreAttributeType.Dharma:
                {
                    // Roda do Darma / Estrela da Fortuna (8 raios)
                    p2.lineWidth = 1.8f;
                    p2.BeginPath(); p2.Arc(c, 9.5f, 0f, 360f); p2.Stroke();
                    p2.BeginPath(); p2.Arc(c, 3.2f, 0f, 360f); p2.Fill();
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * 45f * Mathf.Deg2Rad;
                        p2.BeginPath();
                        p2.MoveTo(new Vector2(c.x + Mathf.Cos(a) * 3.5f, c.y + Mathf.Sin(a) * 3.5f));
                        p2.LineTo(new Vector2(c.x + Mathf.Cos(a) * 11.5f, c.y + Mathf.Sin(a) * 11.5f));
                        p2.Stroke();
                    }
                    break;
                }
                case CoreAttributeType.Resistance:
                {
                    // Égide Elemental prismática (escudo + losango interno)
                    Vector2[] sh =
                    {
                        new Vector2(c.x, c.y - 12f),
                        new Vector2(c.x + 10f, c.y - 7f),
                        new Vector2(c.x + 8.5f, c.y + 4f),
                        new Vector2(c.x, c.y + 12f),
                        new Vector2(c.x - 8.5f, c.y + 4f),
                        new Vector2(c.x - 10f, c.y - 7f)
                    };
                    p2.lineWidth = 2.0f;
                    StrokePolygon(p2, sh);
                    Vector2[] gem =
                    {
                        new Vector2(c.x, c.y - 6f),
                        new Vector2(c.x + 5f, c.y),
                        new Vector2(c.x, c.y + 6f),
                        new Vector2(c.x - 5f, c.y)
                    };
                    FillPolygon(p2, gem);
                    break;
                }
                case CoreAttributeType.Wisdom:
                {
                    // Lua crescente arcana + fonte de mana
                    p2.lineWidth = 2.0f;
                    p2.BeginPath();
                    p2.Arc(new Vector2(c.x - 1f, c.y), 9.5f, 55f, 305f);
                    p2.Stroke();
                    p2.BeginPath();
                    p2.Arc(new Vector2(c.x + 4f, c.y), 7.5f, 95f, 265f);
                    p2.Stroke();
                    DrawFourPointStar(p2, new Vector2(c.x + 5.5f, c.y - 1f), 4.5f, ink);
                    break;
                }
                case CoreAttributeType.Stamina:
                default:
                {
                    // Escudo com coração vital (Vitalidade)
                    Vector2[] sh =
                    {
                        new Vector2(c.x, c.y - 12f),
                        new Vector2(c.x + 10f, c.y - 8f),
                        new Vector2(c.x + 9f, c.y + 3f),
                        new Vector2(c.x, c.y + 12f),
                        new Vector2(c.x - 9f, c.y + 3f),
                        new Vector2(c.x - 10f, c.y - 8f)
                    };
                    p2.lineWidth = 2.0f;
                    StrokePolygon(p2, sh);
                    PaintGlowHeart(p2, new Vector2(c.x, c.y), 6.2f, ink);
                    break;
                }
            }
        }

        private static void PaintPlusOneOrb(Painter2D p2, Vector2 size, Color accent, bool enabled, bool hovered, bool selected)
        {
            if (size.x < 8f || size.y < 8f) return;
            Vector2 c = size * 0.5f;
            float r = Mathf.Min(size.x, size.y) * 0.43f;

            if (!enabled)
            {
                p2.fillColor = new Color(0.07f, 0.10f, 0.18f, 1f);
                p2.BeginPath(); p2.Arc(c, r, 0f, 360f); p2.Fill();
                p2.strokeColor = new Color(0.32f, 0.42f, 0.58f, 0.45f);
                p2.lineWidth = 1.4f;
                p2.BeginPath(); p2.Arc(c, r, 0f, 360f); p2.Stroke();
                return;
            }

            float boost = (hovered ? 1.25f : 1.0f) * (selected ? 1.12f : 1.0f);

            // Aura externa radial em camadas
            for (int k = 6; k >= 1; k--)
            {
                p2.fillColor = CosmicTheme.WithAlpha(accent, 0.045f * boost * (7 - k) * 0.32f);
                p2.BeginPath();
                p2.Arc(c, r * (0.95f + k * 0.13f), 0f, 360f);
                p2.Fill();
            }

            // Núcleo esférico de plasma
            p2.fillColor = Color.Lerp(new Color(0.05f, 0.08f, 0.18f, 1f), accent, 0.36f);
            p2.BeginPath(); p2.Arc(c, r, 0f, 360f); p2.Fill();

            p2.fillColor = CosmicTheme.WithAlpha(Color.Lerp(accent, Color.white, 0.45f), 0.32f * boost);
            p2.BeginPath(); p2.Arc(new Vector2(c.x, c.y - r * 0.18f), r * 0.72f, 0f, 360f); p2.Fill();

            // Anéis energéticos duplos
            p2.strokeColor = CosmicTheme.WithAlpha(Color.Lerp(accent, Color.white, 0.55f), 0.95f);
            p2.lineWidth = hovered ? 2.6f : 2.1f;
            p2.BeginPath(); p2.Arc(c, r, 0f, 360f); p2.Stroke();

            p2.strokeColor = CosmicTheme.WithAlpha(accent, 0.65f);
            p2.lineWidth = 1.2f;
            p2.BeginPath(); p2.Arc(c, r * 1.18f, -40f, 150f); p2.Stroke();
            p2.BeginPath(); p2.Arc(c, r * 1.18f, 175f, 320f); p2.Stroke();

            DrawFourPointStar(p2, new Vector2(c.x + r * 0.85f, c.y - r * 0.78f), 3.6f, Color.white);
        }

        private static void PaintConnectorTrace(Painter2D p2, Vector2 size, Color accent, bool lit)
        {
            float cy = size.y * 0.5f;
            p2.strokeColor = CosmicTheme.WithAlpha(accent, lit ? 0.55f : 0.22f);
            p2.lineWidth = 1.1f;
            p2.BeginPath();
            p2.MoveTo(new Vector2(0f, cy));
            p2.LineTo(new Vector2(size.x - 4f, cy));
            p2.Stroke();

            p2.fillColor = CosmicTheme.WithAlpha(accent, lit ? 0.92f : 0.35f);
            p2.BeginPath();
            p2.Arc(new Vector2(size.x - 3f, cy), 2.2f, 0f, 360f);
            p2.Fill();
        }

        private static void PaintHeroConstellationHalo(Painter2D p2, Vector2 size)
        {
            if (size.x < 40f || size.y < 40f) return;
            Vector2 c = new Vector2(size.x * 0.5f, size.y * 0.45f);
            float r = Mathf.Min(size.x, size.y) * 0.34f;

            // Anel estelar externo atrás do herói
            p2.strokeColor = CosmicTheme.WithAlpha(CosmicTheme.Cyan, 0.24f);
            p2.lineWidth = 1.6f;
            p2.BeginPath(); p2.Arc(c, r, 0f, 360f); p2.Stroke();

            p2.strokeColor = CosmicTheme.WithAlpha(CosmicTheme.Gold, 0.18f);
            p2.lineWidth = 1.1f;
            p2.BeginPath(); p2.Arc(c, r * 1.09f, -20f, 200f); p2.Stroke();
            p2.BeginPath(); p2.Arc(c, r * 1.09f, 220f, 330f); p2.Stroke();

            // Constelação sutil nos vértices do anel
            for (int i = 0; i < 8; i++)
            {
                float a = i * (Mathf.PI * 2f / 8f);
                var p = new Vector2(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r);
                p2.fillColor = CosmicTheme.WithAlpha(i % 2 == 0 ? CosmicTheme.Cyan : CosmicTheme.Gold, 0.55f);
                p2.BeginPath(); p2.Arc(p, 2.2f, 0f, 360f); p2.Fill();
            }
        }

        private static void PaintStatMicroIcon(Painter2D p2, Vector2 size, StatMicroIconKind kind, Color col)
        {
            Vector2 c = size * 0.5f;
            float r = Mathf.Min(size.x, size.y) * 0.42f;

            // Medalhão circular sutil atrás do micro-ícone
            p2.fillColor = CosmicTheme.WithAlpha(col, 0.20f);
            p2.BeginPath(); p2.Arc(c, r * 1.12f, 0f, 360f); p2.Fill();

            p2.fillColor = col;
            p2.strokeColor = col;
            p2.lineWidth = 1.4f;

            switch (kind)
            {
                case StatMicroIconKind.Hp:
                    PaintGlowHeart(p2, c, r * 0.95f, col);
                    break;
                case StatMicroIconKind.Mp:
                    p2.BeginPath();
                    p2.MoveTo(new Vector2(c.x, c.y - r));
                    p2.LineTo(new Vector2(c.x + r * 0.72f, c.y + r * 0.25f));
                    p2.Arc(new Vector2(c.x, c.y + r * 0.30f), r * 0.72f, 0f, 180f);
                    p2.ClosePath();
                    p2.Fill();
                    break;
                case StatMicroIconKind.PhysAtk:
                    p2.BeginPath();
                    p2.MoveTo(new Vector2(c.x - r * 0.8f, c.y + r * 0.8f));
                    p2.LineTo(new Vector2(c.x + r * 0.85f, c.y - r * 0.85f));
                    p2.Stroke();
                    p2.BeginPath();
                    p2.MoveTo(new Vector2(c.x - r * 0.45f, c.y + r * 0.1f));
                    p2.LineTo(new Vector2(c.x + r * 0.1f, c.y + r * 0.45f));
                    p2.Stroke();
                    break;
                case StatMicroIconKind.MagAtk:
                case StatMicroIconKind.Crit:
                    DrawFourPointStar(p2, c, r, col);
                    break;
                case StatMicroIconKind.DropBonus:
                {
                    Vector2[] gem =
                    {
                        new Vector2(c.x, c.y - r),
                        new Vector2(c.x + r * 0.85f, c.y),
                        new Vector2(c.x, c.y + r),
                        new Vector2(c.x - r * 0.85f, c.y)
                    };
                    FillPolygon(p2, gem);
                    break;
                }
                case StatMicroIconKind.ManaRegen:
                    p2.lineWidth = 1.6f;
                    p2.BeginPath(); p2.Arc(c, r * 0.88f, -150f, 120f); p2.Stroke();
                    p2.BeginPath(); p2.Arc(c, r * 0.35f, 0f, 360f); p2.Fill();
                    break;
                case StatMicroIconKind.Weight:
                {
                    Vector2[] bag =
                    {
                        new Vector2(c.x - r * 0.58f, c.y - r * 0.25f),
                        new Vector2(c.x + r * 0.58f, c.y - r * 0.25f),
                        new Vector2(c.x + r * 0.82f, c.y + r * 0.85f),
                        new Vector2(c.x - r * 0.82f, c.y + r * 0.85f)
                    };
                    FillPolygon(p2, bag);
                    p2.lineWidth = 1.4f;
                    p2.BeginPath();
                    p2.Arc(new Vector2(c.x, c.y - r * 0.30f), r * 0.36f, 180f, 360f);
                    p2.Stroke();
                    break;
                }
                case StatMicroIconKind.Defense:
                {
                    Vector2[] sh =
                    {
                        new Vector2(c.x, c.y - r),
                        new Vector2(c.x + r * 0.82f, c.y - r * 0.55f),
                        new Vector2(c.x + r * 0.7f, c.y + r * 0.35f),
                        new Vector2(c.x, c.y + r),
                        new Vector2(c.x - r * 0.7f, c.y + r * 0.35f),
                        new Vector2(c.x - r * 0.82f, c.y - r * 0.55f)
                    };
                    FillPolygon(p2, sh);
                    break;
                }
                case StatMicroIconKind.Speed:
                case StatMicroIconKind.Lightning:
                    p2.BeginPath();
                    p2.MoveTo(new Vector2(c.x + r * 0.25f, c.y - r));
                    p2.LineTo(new Vector2(c.x - r * 0.55f, c.y + r * 0.08f));
                    p2.LineTo(new Vector2(c.x + r * 0.08f, c.y + r * 0.08f));
                    p2.LineTo(new Vector2(c.x - r * 0.25f, c.y + r));
                    p2.Stroke();
                    break;
                case StatMicroIconKind.Fire:
                    p2.BeginPath();
                    p2.MoveTo(new Vector2(c.x, c.y - r));
                    p2.LineTo(new Vector2(c.x + r * 0.7f, c.y + r * 0.3f));
                    p2.LineTo(new Vector2(c.x, c.y + r));
                    p2.LineTo(new Vector2(c.x - r * 0.7f, c.y + r * 0.3f));
                    p2.ClosePath();
                    p2.Fill();
                    break;
                case StatMicroIconKind.Ice:
                    p2.BeginPath();
                    p2.MoveTo(new Vector2(c.x, c.y - r)); p2.LineTo(new Vector2(c.x, c.y + r));
                    p2.MoveTo(new Vector2(c.x - r, c.y)); p2.LineTo(new Vector2(c.x + r, c.y));
                    p2.MoveTo(new Vector2(c.x - r * 0.65f, c.y - r * 0.65f)); p2.LineTo(new Vector2(c.x + r * 0.65f, c.y + r * 0.65f));
                    p2.MoveTo(new Vector2(c.x + r * 0.65f, c.y - r * 0.65f)); p2.LineTo(new Vector2(c.x - r * 0.65f, c.y + r * 0.65f));
                    p2.Stroke();
                    break;
                case StatMicroIconKind.Poison:
                    p2.BeginPath(); p2.Arc(c, r * 0.65f, 0f, 360f); p2.Fill();
                    p2.fillColor = new Color(0.05f, 0.12f, 0.05f, 0.9f);
                    p2.BeginPath(); p2.Arc(new Vector2(c.x - 1.8f, c.y - 0.5f), 1.2f, 0f, 360f); p2.Fill();
                    p2.BeginPath(); p2.Arc(new Vector2(c.x + 1.8f, c.y - 0.5f), 1.2f, 0f, 360f); p2.Fill();
                    break;
                case StatMicroIconKind.Cosmic:
                    p2.BeginPath(); p2.Arc(c, r * 0.52f, 0f, 360f); p2.Fill();
                    p2.lineWidth = 1.1f;
                    p2.BeginPath(); p2.Arc(c, r * 0.95f, -30f, 160f); p2.Stroke();
                    break;
            }
        }

        private static void PaintNebulaCloud(Painter2D p2, Vector2 center, float radius, Color col, float maxAlpha)
        {
            const int rings = 7;
            for (int i = rings; i >= 1; i--)
            {
                float t = (float)i / rings;
                p2.fillColor = CosmicTheme.WithAlpha(col, maxAlpha * 0.22f);
                p2.BeginPath();
                p2.Arc(center, radius * Mathf.Sqrt(t), 0f, 360f);
                p2.Fill();
            }
        }

        private static void PaintGlowHeart(Painter2D p2, Vector2 c, float r, Color col)
        {
            p2.fillColor = CosmicTheme.WithAlpha(col, 0.25f);
            p2.BeginPath(); p2.Arc(c, r * 1.1f, 0f, 360f); p2.Fill();

            p2.fillColor = col;
            p2.BeginPath();
            p2.Arc(new Vector2(c.x - r * 0.36f, c.y - r * 0.22f), r * 0.44f, 0f, 360f);
            p2.Fill();
            p2.BeginPath();
            p2.Arc(new Vector2(c.x + r * 0.36f, c.y - r * 0.22f), r * 0.44f, 0f, 360f);
            p2.Fill();
            Vector2[] tri =
            {
                new Vector2(c.x - r * 0.78f, c.y - r * 0.04f),
                new Vector2(c.x + r * 0.78f, c.y - r * 0.04f),
                new Vector2(c.x, c.y + r * 0.88f)
            };
            FillPolygon(p2, tri);
        }

        private static void DrawFourPointStar(Painter2D p2, Vector2 c, float r, Color col)
        {
            float m = r * 0.26f;
            Vector2[] star =
            {
                new Vector2(c.x, c.y - r),
                new Vector2(c.x + m, c.y - m),
                new Vector2(c.x + r, c.y),
                new Vector2(c.x + m, c.y + m),
                new Vector2(c.x, c.y + r),
                new Vector2(c.x - m, c.y + m),
                new Vector2(c.x - r, c.y),
                new Vector2(c.x - m, c.y - m)
            };
            p2.fillColor = col;
            FillPolygon(p2, star);
        }

        private static Vector2[] BuildChamferedRect(float w, float h, float c)
        {
            c = Mathf.Clamp(c, 0f, Mathf.Min(w, h) * 0.35f);
            return new[]
            {
                new Vector2(c, 0f), new Vector2(w - c, 0f),
                new Vector2(w, c), new Vector2(w, h - c),
                new Vector2(w - c, h), new Vector2(c, h),
                new Vector2(0f, h - c), new Vector2(0f, c)
            };
        }

        private static Vector2[] BuildChamferedRectInset(float w, float h, float c, float inset)
        {
            float iw = Mathf.Max(4f, w - inset * 2f);
            float ih = Mathf.Max(4f, h - inset * 2f);
            c = Mathf.Clamp(c, 0f, Mathf.Min(iw, ih) * 0.35f);
            return new[]
            {
                new Vector2(inset + c, inset), new Vector2(w - inset - c, inset),
                new Vector2(w - inset, inset + c), new Vector2(w - inset, h - inset - c),
                new Vector2(w - inset - c, h - inset), new Vector2(inset + c, h - inset),
                new Vector2(inset, h - inset - c), new Vector2(inset, inset + c)
            };
        }

        private static void FillPolygon(Painter2D p2, Vector2[] pts)
        {
            if (pts == null || pts.Length < 3) return;
            p2.BeginPath();
            p2.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++) p2.LineTo(pts[i]);
            p2.ClosePath();
            p2.Fill();
        }

        private static void StrokePolygon(Painter2D p2, Vector2[] pts)
        {
            if (pts == null || pts.Length < 2) return;
            p2.BeginPath();
            p2.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++) p2.LineTo(pts[i]);
            p2.ClosePath();
            p2.Stroke();
        }
    }
}
