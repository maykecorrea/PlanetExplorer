using System;
using PlanetDiscover.Core.Combat;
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
                if (!ExperienceSystem.SpendAttributePoint(_unit, attr, out lastReason))
                    break;
                spent++;
            }

            if (spent > 0)
            {
                _lastAllocatedAttr = attr;
                _lastAllocatedTime = Time.realtimeSinceStartup;
                string attrName = AttributeNamePt(attr);
                string msg = spent == 1
                    ? $"+1 {attrName} ({_unit.GetAttribute(attr)})!"
                    : $"+{spent} {attrName} ({_unit.GetAttribute(attr)})!";
                _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 1.6f);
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

        // =========================================================================
        // 1. ABA DE ATRIBUTOS & LEVEL UP — LAYOUT CÓSMICO AAA
        // =========================================================================
        private void BuildAttributesView(VisualElement root)
        {
            root.style.paddingTop = 6;
            root.style.paddingBottom = 8;
            root.style.paddingLeft = 10;
            root.style.paddingRight = 6;

            int unspent = _unit != null ? _unit.UnspentAttributePoints : 0;

            // ── Cabeçalho: "SUBIR DE NÍVEL" + Emblema Escudo Cósmico de Pontos Restantes ──
            var headerRow = new VisualElement { name = "levelup_header_row" };
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.justifyContent = Justify.SpaceBetween;
            headerRow.style.marginBottom = 14;

            var titleCol = new VisualElement();
            titleCol.style.flexDirection = FlexDirection.Column;
            titleCol.style.flexGrow = 1;
            titleCol.style.flexShrink = 1;
            titleCol.style.marginRight = 12;

            var lvlTitle = new Label("SUBIR DE NÍVEL");
            lvlTitle.AddToClassList("pd-title");
            lvlTitle.style.fontSize = 24;
            lvlTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            lvlTitle.style.letterSpacing = 1.6f;
            lvlTitle.style.color = CosmicTheme.Hex(0xFFE699);
            lvlTitle.style.textShadow = CosmicUi.Glow(CosmicTheme.Gold, 10f, 0.72f);
            lvlTitle.style.marginTop = 0;
            lvlTitle.style.marginBottom = 3;

            var subDesc = new Label("Distribua seus pontos ganhos para aprimorar as capacidades vitais do seu herói.");
            subDesc.AddToClassList("pd-subtitle");
            subDesc.style.fontSize = 13;
            subDesc.style.color = CosmicTheme.Hex(0xB8CBE4);
            subDesc.style.whiteSpace = WhiteSpace.Normal;
            subDesc.style.marginTop = 0;
            subDesc.style.marginBottom = 0;

            titleCol.Add(lvlTitle);
            titleCol.Add(subDesc);

            var pointsCrest = BuildRemainingPointsCrest(unspent);
            headerRow.Add(titleCol);
            headerRow.Add(pointsCrest);
            root.Add(headerRow);

            // ── Lista dos 4 Atributos (Cartão Cósmico + Orbe "+1" separado + Traço Neural) ──
            var attrList = new VisualElement { name = "levelup_attributes_list" };
            attrList.style.flexDirection = FlexDirection.Column;
            attrList.style.marginBottom = 12;

            BuildAttributeRow(attrList, CoreAttributeType.Strength, _unit != null ? _unit.Strength : 10, unspent);
            BuildAttributeRow(attrList, CoreAttributeType.Intelligence, _unit != null ? _unit.Intelligence : 10, unspent);
            BuildAttributeRow(attrList, CoreAttributeType.Dexterity, _unit != null ? _unit.Dexterity : 10, unspent);
            BuildAttributeRow(attrList, CoreAttributeType.Stamina, _unit != null ? _unit.Stamina : 10, unspent);
            root.Add(attrList);

            // ── Painel Explicativo Cósmico do Atributo Selecionado ──
            root.Add(BuildAttributeExplanationPanel(_selectedAttribute, unspent));

            // ── Grade Inferior de Status Derivados & Resistências Elementais ──
            root.Add(BuildDerivedStatsAndResistancesSection(_selectedAttribute, unspent));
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
            rowWrap.style.marginBottom = 10;
            rowWrap.style.overflow = Overflow.Visible;

            // 1. Cartão Principal do Atributo (clicar seleciona e atualiza descrição + destaque dos status)
            var card = new VisualElement { name = "attr_card_" + key };
            card.style.flexGrow = 1;
            card.style.flexShrink = 1;
            card.style.height = 68;
            card.style.flexDirection = FlexDirection.Row;
            card.style.alignItems = Align.Center;
            card.style.paddingLeft = 10;
            card.style.paddingRight = 18;
            card.style.marginRight = 12;
            card.style.overflow = Overflow.Visible;
            card.pickingMode = PickingMode.Position;
            card.tooltip = GetAttributeExplanation(attr);

            bool hovered = false;
            var bgTex = Resources.Load<Texture2D>(AttrArtRoot + "attr_bg_" + key);
            if (bgTex != null)
            {
                var bgImg = new VisualElement { name = "attr_bg_art_" + key, pickingMode = PickingMode.Ignore };
                bgImg.style.position = Position.Absolute;
                bgImg.style.left = 2.5f; bgImg.style.right = 2.5f; bgImg.style.top = 2.5f; bgImg.style.bottom = 2.5f;
                bgImg.style.backgroundImage = new StyleBackground(bgTex);
                bgImg.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                bgImg.style.opacity = selected ? 0.94f : 0.78f;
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
                evt.StopPropagation();
            });

            // Medalhão do Ícone (esquerda)
            var iconSocket = new VisualElement { name = "attr_icon_" + key, pickingMode = PickingMode.Ignore };
            iconSocket.style.width = 50;
            iconSocket.style.height = 50;
            iconSocket.style.marginRight = 14;
            iconSocket.style.flexShrink = 0;
            iconSocket.style.justifyContent = Justify.Center;
            iconSocket.style.alignItems = Align.Center;

            var iconTex = Resources.Load<Texture2D>(AttrArtRoot + "attr_icon_" + key);
            if (iconTex != null)
            {
                iconSocket.generateVisualContent += ctx => PaintIconSocketFrame(ctx.painter2D, iconSocket.layout.size, selected ? CosmicTheme.Gold : primaryCol, selected);
                var texEl = new VisualElement { pickingMode = PickingMode.Ignore };
                texEl.style.width = 34;
                texEl.style.height = 34;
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
            nameLbl.style.fontSize = 17;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.letterSpacing = 1.2f;
            nameLbl.style.color = selected ? CosmicTheme.Hex(0xFFF1BD) : CosmicTheme.Hex(0xDCEBFF);
            nameLbl.style.textShadow = CosmicUi.Glow(frameAccent, selected ? 9f : 5f, selected ? 0.85f : 0.45f);
            nameLbl.style.marginTop = 0;
            nameLbl.style.marginBottom = 1;

            var gainHintLbl = new Label(GetAttributePerPointShortHint(attr));
            gainHintLbl.pickingMode = PickingMode.Ignore;
            gainHintLbl.style.fontSize = 11;
            gainHintLbl.style.color = selected ? CosmicTheme.Hex(0xF5D98C) : CosmicTheme.Hex(0x95B2D6);
            gainHintLbl.style.marginTop = 0;
            gainHintLbl.style.marginBottom = 0;

            labelCol.Add(nameLbl);
            labelCol.Add(gainHintLbl);
            card.Add(labelCol);

            // Valor numérico grande à direita do cartão
            var valLbl = new Label(value.ToString()) { name = "attr_val_" + key };
            valLbl.AddToClassList("pd-attr-val");
            valLbl.pickingMode = PickingMode.Ignore;
            valLbl.style.fontSize = 26;
            valLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            valLbl.style.minWidth = 44;
            valLbl.style.unityTextAlign = TextAnchor.MiddleRight;
            valLbl.style.color = recentlyAllocated
                ? CosmicTheme.Hex(0xFFF6C2)
                : (selected ? CosmicTheme.Hex(0xFFF6D6) : CosmicTheme.Hex(0xEDF5FF));
            valLbl.style.textShadow = CosmicUi.Glow(
                recentlyAllocated || selected ? CosmicTheme.Gold : primaryCol,
                recentlyAllocated ? 14f : 8f,
                recentlyAllocated ? 0.95f : 0.6f);
            card.Add(valLbl);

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
            plusBtn.style.width = 56;
            plusBtn.style.height = 56;
            plusBtn.style.flexShrink = 0;
            plusBtn.style.justifyContent = Justify.Center;
            plusBtn.style.alignItems = Align.Center;
            plusBtn.style.backgroundColor = Color.clear;
            SetBorderWidth(plusBtn.style, 0f);
            SetBorderRadius(plusBtn.style, 28f);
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
            var orbTex = Resources.Load<Texture2D>(AttrArtRoot + (selected || attr == CoreAttributeType.Strength || attr == CoreAttributeType.Stamina ? "attr_orb_gold" : "attr_orb_cyan"));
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
            plusLbl.style.fontSize = 18;
            plusLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            plusLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            plusLbl.style.color = canSpend ? Color.white : CosmicTheme.Hex(0x6C7E98);
            plusLbl.style.textShadow = CosmicUi.Glow(canSpend ? activeOrbCol : Color.black, 8f, canSpend ? 0.95f : 0.4f);
            plusBtn.Add(plusLbl);

            // 3. Traço neural sutil à direita apontando para o Herói 3D (igual ao conceito AAA)
            var trace = new VisualElement { pickingMode = PickingMode.Ignore };
            trace.style.width = 22;
            trace.style.height = 16;
            trace.style.flexShrink = 0;
            trace.style.marginLeft = 2;
            trace.generateVisualContent += ctx => PaintConnectorTrace(ctx.painter2D, trace.layout.size, activeOrbCol, selected || canSpend);

            rowWrap.Add(card);
            rowWrap.Add(plusBtn);
            rowWrap.Add(trace);
            parent.Add(rowWrap);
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

        private VisualElement BuildDerivedStatsAndResistancesSection(CoreAttributeType selectedAttr, int unspent)
        {
            var container = new VisualElement { name = "levelup_stats_summary" };
            container.style.flexDirection = FlexDirection.Column;

            bool showPreview = unspent > 0;
            int maxHp = _unit != null ? _unit.MaxHp : 100;
            int maxMp = _unit != null ? _unit.MaxMp : 50;
            int atk = _unit != null ? _unit.EffectiveAtk : 20;
            int mag = _unit != null ? _unit.EffectiveMag : 15;
            int def = _unit != null ? _unit.EffectiveDef : 10;
            int spd = _unit != null ? _unit.EffectiveSpeed : 12;
            float critPct = _unit != null ? _unit.BonusCritChance * 100f : 5.0f;
            int dexNextSteps = _unit != null && ((_unit.DexDelta + 1) % 2 == 0) ? 1 : 0;

            // Linha 1: Status Derivados com micro-ícones coloridos + destaque no que o atributo selecionado melhora
            var statsRow = new VisualElement { name = "levelup_derived_stats_row" };
            statsRow.style.flexDirection = FlexDirection.Row;
            statsRow.style.flexWrap = Wrap.Wrap;
            statsRow.style.marginBottom = 6;

            AddCosmicStatPill(statsRow, StatMicroIconKind.Hp, CosmicTheme.Life,
                "HP máx.", maxHp.ToString(),
                showPreview && selectedAttr == CoreAttributeType.Stamina ? $"→ {maxHp + 8} (+8)" : null,
                selectedAttr == CoreAttributeType.Stamina);

            AddCosmicStatPill(statsRow, StatMicroIconKind.Mp, CosmicTheme.Mana,
                "MP máx.", maxMp.ToString(),
                showPreview && selectedAttr == CoreAttributeType.Intelligence ? $"→ {maxMp + 4} (+4)" : null,
                selectedAttr == CoreAttributeType.Intelligence);

            AddCosmicStatPill(statsRow, StatMicroIconKind.PhysAtk, CosmicTheme.Gold,
                "Dano Físico", atk.ToString(),
                showPreview && selectedAttr == CoreAttributeType.Strength ? $"→ {atk + 2} (+2)" : null,
                selectedAttr == CoreAttributeType.Strength);

            AddCosmicStatPill(statsRow, StatMicroIconKind.MagAtk, CosmicTheme.Cyan,
                "Dano Mágico", mag.ToString(),
                showPreview && selectedAttr == CoreAttributeType.Intelligence ? $"→ {mag + 2} (+2)" : null,
                selectedAttr == CoreAttributeType.Intelligence);

            AddCosmicStatPill(statsRow, StatMicroIconKind.Defense, CosmicTheme.Hex(0x4EE88B),
                "Defesa", def.ToString(),
                showPreview && selectedAttr == CoreAttributeType.Stamina ? $"→ {def + 1} (+1)" : null,
                selectedAttr == CoreAttributeType.Stamina);

            AddCosmicStatPill(statsRow, StatMicroIconKind.Speed, CosmicTheme.Hex(0x3EE5D4),
                "Velocidade", spd.ToString(),
                showPreview && selectedAttr == CoreAttributeType.Dexterity && dexNextSteps > 0 ? $"→ {spd + 1} (+1)" : null,
                selectedAttr == CoreAttributeType.Dexterity);

            AddCosmicStatPill(statsRow, StatMicroIconKind.Crit, CosmicTheme.Hex(0xFFB84D),
                "Crítico", $"{critPct.ToString("F1", PtBr)}%",
                showPreview && selectedAttr == CoreAttributeType.Dexterity && dexNextSteps > 0 ? $"→ {(critPct + 1f).ToString("F1", PtBr)}% (+1%)" : null,
                selectedAttr == CoreAttributeType.Dexterity);

            // Linha 2: Resistências Elementais com emblemas circulares coloridos
            var resRow = new VisualElement { name = "levelup_resistances_row" };
            resRow.style.flexDirection = FlexDirection.Row;
            resRow.style.flexWrap = Wrap.Wrap;

            var r = _unit != null ? _unit.Resistances : new ElementalResistanceProfile();
            AddCosmicStatPill(resRow, StatMicroIconKind.Fire, CosmicTheme.Hex(0xFF6B35), "Fogo", $"{r.Fire}%", null, false);
            AddCosmicStatPill(resRow, StatMicroIconKind.Ice, CosmicTheme.Hex(0x52D6FF), "Gelo", $"{r.Ice}%", null, false);
            AddCosmicStatPill(resRow, StatMicroIconKind.Poison, CosmicTheme.Hex(0x7AE552), "Veneno", $"{r.Poison}%", null, false);
            AddCosmicStatPill(resRow, StatMicroIconKind.Lightning, CosmicTheme.Hex(0xA77BFF), "Raio", $"{r.Lightning}%", null, false);
            AddCosmicStatPill(resRow, StatMicroIconKind.Cosmic, CosmicTheme.Magenta, "Cósmico", $"{r.Cosmic}%", null, false);

            container.Add(statsRow);
            container.Add(resRow);
            return container;
        }

        private static void AddCosmicStatPill(
            VisualElement parent,
            StatMicroIconKind iconKind,
            Color accent,
            string label,
            string value,
            string deltaPreview,
            bool highlighted)
        {
            var pill = new VisualElement();
            pill.AddToClassList("pd-status-pill");
            pill.style.flexDirection = FlexDirection.Row;
            pill.style.alignItems = Align.Center;
            pill.style.paddingLeft = 7;
            pill.style.paddingRight = 9;
            pill.style.paddingTop = 4;
            pill.style.paddingBottom = 4;
            pill.style.marginRight = 6;
            pill.style.marginBottom = 6;
            pill.style.backgroundColor = highlighted
                ? new Color(accent.r * 0.22f + 0.05f, accent.g * 0.22f + 0.06f, accent.b * 0.22f + 0.12f, 0.92f)
                : new Color(0.055f, 0.082f, 0.155f, 0.88f);
            SetBorderWidth(pill.style, highlighted ? 1.4f : 1f);
            SetBorderColor(pill.style, CosmicTheme.WithAlpha(highlighted ? CosmicTheme.Gold : accent, highlighted ? 0.92f : 0.42f));
            SetBorderRadius(pill.style, 11f);

            var iconEl = new VisualElement { pickingMode = PickingMode.Ignore };
            iconEl.style.width = 16;
            iconEl.style.height = 16;
            iconEl.style.marginRight = 5;
            iconEl.style.flexShrink = 0;
            iconEl.generateVisualContent += ctx => PaintStatMicroIcon(ctx.painter2D, iconEl.layout.size, iconKind, accent);
            pill.Add(iconEl);

            var nameLbl = new Label($"{label}: ");
            nameLbl.pickingMode = PickingMode.Ignore;
            nameLbl.style.fontSize = 11.5f;
            nameLbl.style.color = CosmicTheme.Hex(0xC6D7EE);
            nameLbl.style.marginTop = nameLbl.style.marginBottom = 0;
            nameLbl.style.paddingLeft = nameLbl.style.paddingRight = 0;
            pill.Add(nameLbl);

            var valLbl = new Label(value);
            valLbl.pickingMode = PickingMode.Ignore;
            valLbl.style.fontSize = 12f;
            valLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            valLbl.style.color = Color.white;
            valLbl.style.marginTop = valLbl.style.marginBottom = 0;
            valLbl.style.paddingLeft = valLbl.style.paddingRight = 0;
            pill.Add(valLbl);

            if (!string.IsNullOrEmpty(deltaPreview))
            {
                bool isLoss = deltaPreview.TrimStart().StartsWith("-", StringComparison.Ordinal);
                bool hasArrow = deltaPreview.Contains("→");
                Color dCol = isLoss ? DeltaLossColor : DeltaGainColor;
                var deltaLbl = new Label(hasArrow ? $" {deltaPreview}" : $" ({deltaPreview})");
                deltaLbl.pickingMode = PickingMode.Ignore;
                deltaLbl.style.fontSize = 11f;
                deltaLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                deltaLbl.style.color = dCol;
                deltaLbl.style.textShadow = CosmicUi.Glow(dCol, 4f, 0.55f);
                deltaLbl.style.marginTop = deltaLbl.style.marginBottom = 0;
                deltaLbl.style.paddingLeft = deltaLbl.style.paddingRight = 0;
                pill.Add(deltaLbl);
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
            halo.style.left = 0;
            halo.style.right = 0;
            halo.style.top = 0;
            halo.style.bottom = 0;

            var ringTex = Resources.Load<Texture2D>(AttrArtRoot + "hero_pedestal_constellation_ring");
            if (ringTex != null)
            {
                halo.style.backgroundImage = new StyleBackground(ringTex);
                halo.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                halo.style.opacity = 0.72f;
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
                default: return "attr";
            }
        }

        private static string GetAttributePerPointShortHint(CoreAttributeType attr)
        {
            switch (attr)
            {
                case CoreAttributeType.Strength: return "+2 Dano Físico  ·  +4 kg Peso Máx.";
                case CoreAttributeType.Intelligence: return "+2 Dano Mágico  ·  +4 MP Máx.";
                case CoreAttributeType.Dexterity: return "+1 Velocidade  ·  +1% Crítico (a cada 2 pts)";
                case CoreAttributeType.Stamina: return "+8 HP Máx.  ·  +1 Defesa Física";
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

            p2.fillColor = active ? new Color(0.14f, 0.11f, 0.06f, 0.96f) : new Color(0.05f, 0.08f, 0.16f, 0.94f);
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
                p2.fillColor = new Color(0.03f, 0.05f, 0.11f, 0.42f);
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
            }
        }

        private static void PaintIconSocketFrame(Painter2D p2, Vector2 size, Color accent, bool selected)
        {
            if (size.x < 8f || size.y < 8f) return;
            Vector2[] poly = BuildChamferedRect(size.x, size.y, 7f);
            p2.fillColor = selected ? new Color(0.16f, 0.12f, 0.05f, 0.94f) : new Color(0.06f, 0.09f, 0.18f, 0.92f);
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
                p2.fillColor = new Color(0.07f, 0.10f, 0.18f, 0.78f);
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
            p2.fillColor = Color.Lerp(new Color(0.05f, 0.08f, 0.18f, 0.96f), accent, 0.36f);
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
