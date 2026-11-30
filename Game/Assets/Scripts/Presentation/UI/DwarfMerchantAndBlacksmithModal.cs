using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public enum DwarfModalView
    {
        ChoiceHub = 0,       // Modal Principal: 2 Cards Grandes (1º Venda de Itens | 2º Ferreiro)
        MerchantShop = 1,    // Sub-Modal 1: Loja Dupla << Nosso Inventário 10x8 | Vendedor & Buy Back (+5%) >> + Saldo do Lucro
        BlacksmithForge = 2  // Sub-Modal 2: Ferreiro (Evoluir +0..+11 por sacrifício + 6 Runas | Desmontar em Metais/Minerais)
    }

    public enum MerchantRightTab
    {
        PotionsAndGear = 0,
        EquipmentOnly = 1,
        BuyBack = 2          // 3ª aba oficial: Recompra +5% (zera ao sair da Nave!)
    }

    public enum BlacksmithSubTab
    {
        EnhanceWeapon = 0,
        DismantleGear = 1
    }

    /// <summary>
    /// Interface Completa AAA do NPC Anão Mercador &amp; Ferreiro (Sala de Máquinas da Nave-Mãe):
    /// - Tela 0: Modal de Escolha com 2 Cards Grandes (card_npc_merchant_shop + card_npc_blacksmith_forge) e Retrato do Anão
    /// - Sub-Modal 1 (Loja): << Nosso Inventário (Grade 10x8 c/ Scroll) | >> Inventário do Vendedor (c/ Scroll + 3ª aba BUY BACK +5%)
    ///   com mecânica clica-no-item -> clica-na-loja e barra inferior de SALDO DO LUCRO em Soberanos ao vivo!
    /// - Sub-Modal 2 (Ferreiro): Evolução de Armas (+0..+11) por sacrifício da mesma Tier + 6 Runas + Custos (Soberanos/Metais/Minerais)
    ///   e Aba de Desmontagem (taxa em Soberanos -> Metais + Minerais). Sem crafting de itens!
    /// </summary>
    public sealed class DwarfMerchantAndBlacksmithModal : MonoBehaviour
    {
        private UIThemeAndPanelManager _ui;
        private GameSession _session;
        private CombatFloatingFeedbackController _feedback;

        private VisualElement _overlay;
        private VisualElement _contentRoot;

        private DwarfModalView _view = DwarfModalView.ChoiceHub;
        private MerchantRightTab _merchantTab = MerchantRightTab.PotionsAndGear;
        private BlacksmithSubTab _forgeTab = BlacksmithSubTab.EnhanceWeapon;

        // Estado da bandeja de negociação ao vivo (clica -> clica antes de confirmar!)
        private string _selectedPlayerItemId = "";
        private string _selectedMerchantItemId = "";
        private readonly Dictionary<string, int> _pendingSellCart = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _pendingBuyCart = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        // Estado do Ferreiro + Modal Visual de Guia de Brilho das Armas (+2 -> +11)
        private string _selectedForgeWeaponId = "";
        private bool _showEnchantGlowGuidePopup;
        private const string SeenEnchantGuidePrefKey = "PD_SeenBlacksmithEnchantGlowGuide_v1";
        public const string EnchantGlowGuideTextureResourcePath = "Textures/UI/panels/guide_blacksmith_enchant_glow";

        public DwarfModalView CurrentView => _view;
        public bool IsOpen => _ui != null && _ui.IsPanelOpen(ExclusivePanelId.DwarfMerchantAndBlacksmith); // estado lógico (não lê style.display)
        /// <summary>Aberto ou ainda fazendo a animação de saída: use para liberar input de jogo.</summary>
        public bool IsVisibleOrClosing => _ui != null && _ui.IsPanelVisibleOrClosing(ExclusivePanelId.DwarfMerchantAndBlacksmith);
        public bool IsEnchantGlowGuideOpen => _showEnchantGlowGuidePopup;
        public event Action<GameSession> OnWeaponEnhanced;

        public void OpenEnchantGlowGuide()
        {
            _showEnchantGlowGuidePopup = true;
            if (IsOpen) RebuildView();
        }

        public void CloseEnchantGlowGuide(bool markAsSeen = true)
        {
            _showEnchantGlowGuidePopup = false;
            if (markAsSeen)
                PlayerPrefs.SetInt(SeenEnchantGuidePrefKey, 1);
            if (IsOpen) RebuildView();
        }

        public void Initialize(UIThemeAndPanelManager uiManager, GameSession session, CombatFloatingFeedbackController feedback = null)
        {
            _ui = uiManager;
            _ui.EnsureInitialized();
            _session = session;
            _feedback = feedback;
            BuildShell();
        }

        public void BindSession(GameSession session)
        {
            _session = session ?? _session;
            if (IsOpen) RebuildView();
        }

        public void Open(DwarfModalView startView = DwarfModalView.ChoiceHub)
        {
            if (_session?.KoorDwarfMerchant != null && _session.KoorDwarfMerchant.IsRescuedToShipEngineRoom)
                _session.SyncDwarfShipEquipmentStock();

            _view = startView;
            ClearTradeCarts();
            _ui.OpenExclusive(ExclusivePanelId.DwarfMerchantAndBlacksmith);
            RebuildView();
        }

        public void Close()
        {
            _showEnchantGlowGuidePopup = false;
            ClearTradeCarts();
            _ui.CloseAll();
        }

        private void Update()
        {
            if (!IsOpen) return;
            DesktopInputRouter.PollActiveDeviceAndRumble();

            if (DesktopInputRouter.WasCloseModalPressed())
            {
                if (_showEnchantGlowGuidePopup)
                {
                    CloseEnchantGlowGuide(markAsSeen: true);
                    return;
                }
                if (_view != DwarfModalView.ChoiceHub)
                {
                    ClearTradeCarts();
                    _view = DwarfModalView.ChoiceHub;
                    RebuildView();
                    return;
                }
                Close();
                return;
            }

            if (_showEnchantGlowGuidePopup)
            {
                if (DesktopInputRouter.WasInteractOrConfirmPressed())
                    CloseEnchantGlowGuide(markAsSeen: true);
                return;
            }

            if (_view == DwarfModalView.ChoiceHub)
            {
                if (DesktopInputRouter.WasDigitPressed(1) || DesktopInputRouter.WasTabPrevPressed())
                {
                    _view = DwarfModalView.MerchantShop;
                    RebuildView();
                }
                else if (DesktopInputRouter.WasDigitPressed(2) || DesktopInputRouter.WasTabNextPressed())
                {
                    _view = DwarfModalView.BlacksmithForge;
                    if (PlayerPrefs.GetInt(SeenEnchantGuidePrefKey, 0) == 0)
                        _showEnchantGlowGuidePopup = true;
                    RebuildView();
                }
            }
            else if (_view == DwarfModalView.MerchantShop)
            {
                if (DesktopInputRouter.WasTabPrevPressed())
                {
                    _merchantTab = (MerchantRightTab)(((int)_merchantTab + 2) % 3);
                    RebuildView();
                }
                else if (DesktopInputRouter.WasTabNextPressed())
                {
                    _merchantTab = (MerchantRightTab)(((int)_merchantTab + 1) % 3);
                    RebuildView();
                }
            }
            else if (_view == DwarfModalView.BlacksmithForge)
            {
                if (DesktopInputRouter.WasTabPrevPressed() || DesktopInputRouter.WasTabNextPressed())
                {
                    _forgeTab = _forgeTab == BlacksmithSubTab.EnhanceWeapon
                        ? BlacksmithSubTab.DismantleGear
                        : BlacksmithSubTab.EnhanceWeapon;
                    RebuildView();
                }
            }
        }

        private void ClearTradeCarts()
        {
            _selectedPlayerItemId = "";
            _selectedMerchantItemId = "";
            _pendingSellCart.Clear();
            _pendingBuyCart.Clear();
        }

        private void BuildShell()
        {
            _overlay = new VisualElement();
            _overlay.AddToClassList("pd-overlay");
            _overlay.style.alignItems = Align.Center;
            _overlay.style.justifyContent = Justify.Center;

            _contentRoot = new VisualElement();
            _contentRoot.AddToClassList("pd-panel");
            _contentRoot.style.width = 1220;
            _contentRoot.style.height = 700;
            _contentRoot.style.flexDirection = FlexDirection.Column;
            _contentRoot.style.paddingLeft = 18;
            _contentRoot.style.paddingRight = 18;
            _contentRoot.style.paddingTop = 14;
            _contentRoot.style.paddingBottom = 14;
            _overlay.Add(_contentRoot);

            _ui.RegisterPanel(ExclusivePanelId.DwarfMerchantAndBlacksmith, _overlay);
        }

        private void RebuildView()
        {
            if (_contentRoot == null) return;
            _contentRoot.Clear();
            // Loja/Ferreiro usam a moldura ornamentada do Flow (barras de ~40 px): conteúdo fica DENTRO da arte.
            bool ornate = _view == DwarfModalView.MerchantShop || _view == DwarfModalView.BlacksmithForge;
            float padX = ornate ? 40f : 16f, padY = ornate ? 40f : 16f;
            _contentRoot.style.paddingLeft = padX; _contentRoot.style.paddingRight = padX;
            _contentRoot.style.paddingTop = padY; _contentRoot.style.paddingBottom = padY;

            switch (_view)
            {
                case DwarfModalView.MerchantShop:
                    _ui.ApplyArtIfPresent(_contentRoot, "frame_shop_split_trade");
                    BuildMerchantShopView(_contentRoot);
                    break;
                case DwarfModalView.BlacksmithForge:
                    _ui.ApplyArtIfPresent(_contentRoot, "bg_blacksmith_forge_modal");
                    BuildBlacksmithForgeView(_contentRoot);
                    break;
                default:
                    _ui.ApplyArtIfPresent(_contentRoot, "bg_panel_clean_dark");
                    BuildChoiceHubView(_contentRoot);
                    break;
            }
        }

        // =========================================================================
        // 0. MODAL PRINCIPAL: 2 CARDS GRANDES (1º VENDA DE ITENS | 2º FERREIRO)
        // =========================================================================
        private void BuildChoiceHubView(VisualElement root)
        {
            var header = BuildTopHeader("O ANÃO — MERCADOR & FERREIRO DA NAVE", showBackToHub: false);
            root.Add(header);

            bool rescued = _session?.KoorDwarfMerchant != null && _session.KoorDwarfMerchant.IsRescuedToShipEngineRoom;

            var introRow = new VisualElement();
            introRow.style.flexDirection = FlexDirection.Row;
            introRow.style.alignItems = Align.Center;
            introRow.style.marginBottom = 14;
            introRow.AddToClassList("pd-card");

            var portraitTex = CharacterPortraitView.LoadForCharacter("koor_dwarf");
            if (portraitTex != null)
            {
                var pImg = CharacterPortraitView.CreateFramedUitk(96, portraitTex);
                pImg.style.marginRight = 14;
                introRow.Add(pImg);
            }

            var speechCol = new VisualElement();
            speechCol.style.flexGrow = 1;
            var npcTitle = new Label(rescued ? "O Anão (Sala de Máquinas · 0% Juros)" : "Baía da Oficina Vazia (Cidade do Korr não foi salva)");
            npcTitle.AddToClassList("pd-title");
            npcTitle.style.fontSize = 18;
            npcTitle.style.color = rescued ? new Color(0.98f, 0.85f, 0.36f) : new Color(0.95f, 0.42f, 0.42f);

            var speech = new Label(rescued
                ? "\"Chega mais! Aqui na Sala de Máquinas não tem juros nem limite de poção. Quer negociar peças na minha Loja ou temperar tua arma na Bigorna?\""
                : "Sem o resgate da Cidade do Korr no Capítulo I, o Anão não embarcou na Nave-Mãe.");
            speech.style.fontSize = 13;
            speech.style.color = new Color(0.88f, 0.93f, 0.98f);
            speech.style.whiteSpace = WhiteSpace.Normal;
            speechCol.Add(npcTitle);
            speechCol.Add(speech);
            introRow.Add(speechCol);
            root.Add(introRow);

            // 2 Cards Grandes lado a lado
            var cardsRow = new VisualElement();
            cardsRow.style.flexDirection = FlexDirection.Row;
            cardsRow.style.justifyContent = Justify.SpaceAround;
            cardsRow.style.alignItems = Align.Center;
            cardsRow.style.flexGrow = 1;

            cardsRow.Add(BuildBigServiceCard(
                "1º · VENDA & COMPRA DE ITENS",
                "Loja Dupla (<< Seu Inventário | Loja & Buy Back +5% >>) · Saldo do Lucro em Soberanos",
                "Textures/UI/panels/card_npc_merchant_shop",
                new Color(0.98f, 0.85f, 0.36f),
                () => { _view = DwarfModalView.MerchantShop; RebuildView(); }));

            cardsRow.Add(BuildBigServiceCard(
                "2º · FERREIRO (FORJA & DESMONTAR)",
                "Evolua armas (+0 → +11 · 6 Runas · Brilho da Lâmina a partir do +2!) ou desmonte em Metais & Minerais",
                "Textures/UI/panels/card_npc_blacksmith_forge",
                new Color(0.42f, 0.92f, 1.0f),
                () =>
                {
                    _view = DwarfModalView.BlacksmithForge;
                    if (PlayerPrefs.GetInt(SeenEnchantGuidePrefKey, 0) == 0)
                        _showEnchantGlowGuidePopup = true;
                    RebuildView();
                }));

            root.Add(cardsRow);
        }

        private VisualElement BuildBigServiceCard(string title, string subtitle, string texPath, Color borderCol, Action onClick)
        {
            var card = new VisualElement();
            card.style.width = 430;
            card.style.height = 490;
            card.style.borderTopWidth = 2; card.style.borderBottomWidth = 2;
            card.style.borderLeftWidth = 2; card.style.borderRightWidth = 2;
            card.style.borderTopColor = borderCol; card.style.borderBottomColor = borderCol;
            card.style.borderLeftColor = borderCol; card.style.borderRightColor = borderCol;
            card.style.borderTopLeftRadius = 10; card.style.borderTopRightRadius = 10;
            card.style.borderBottomLeftRadius = 10; card.style.borderBottomRightRadius = 10;
            card.style.backgroundColor = new Color(0.06f, 0.08f, 0.14f, 0.94f);
            card.style.flexDirection = FlexDirection.Column;
            card.style.justifyContent = Justify.FlexEnd;
            card.style.overflow = Overflow.Hidden;

            var tex = Resources.Load<Texture2D>(texPath);
            if (tex != null)
            {
                var bg = new Image { image = tex, scaleMode = ScaleMode.ScaleAndCrop };
                bg.style.position = Position.Absolute;
                bg.style.left = 0; bg.style.top = 0; bg.style.right = 0; bg.style.bottom = 0;
                card.Add(bg);
            }

            var footer = new VisualElement();
            footer.style.backgroundColor = new Color(0.04f, 0.06f, 0.11f, 0.88f);
            footer.style.paddingLeft = 14; footer.style.paddingRight = 14;
            footer.style.paddingTop = 12; footer.style.paddingBottom = 12;

            var tLbl = new Label(title);
            tLbl.style.fontSize = 16;
            tLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            tLbl.style.color = borderCol;

            var sLbl = new Label(subtitle);
            sLbl.style.fontSize = 11;
            sLbl.style.color = new Color(0.86f, 0.92f, 0.98f);
            sLbl.style.whiteSpace = WhiteSpace.Normal;
            sLbl.style.marginTop = 4;

            footer.Add(tLbl);
            footer.Add(sLbl);
            card.Add(footer);

            card.RegisterCallback<ClickEvent>(_ => onClick?.Invoke());
            return card;
        }

        // =========================================================================
        // 1. SUB-MODAL DE LOJA DUPLA (<< NOSSO INVENTÁRIO | >> VENDEDOR / BUY BACK)
        // =========================================================================
        private void BuildMerchantShopView(VisualElement root)
        {
            root.Add(BuildTopHeader("LOJA DO ANÃO — COMPRA, VENDA & BUY BACK (+5%)", showBackToHub: true));

            var inv = _session?.Inventory;
            var shop = _session?.KoorDwarfMerchant;

            // Colunas espelhadas << Nosso Inventário | >> Inventário do Vendedor
            var split = new VisualElement();
            split.style.flexDirection = FlexDirection.Row;
            split.style.flexGrow = 1;
            split.style.marginTop = 6;

            // ---- ESQUERDA: << NOSSO INVENTÁRIO (Com Scroll Vertical!) ----
            var leftCol = new VisualElement();
            leftCol.style.flexGrow = 1;
            leftCol.style.width = Length.Percent(49);
            leftCol.style.marginRight = 10;
            leftCol.style.backgroundColor = new Color(0.05f, 0.07f, 0.13f, 0.82f);
            leftCol.style.paddingLeft = 10; leftCol.style.paddingRight = 10;
            leftCol.style.paddingTop = 8; leftCol.style.paddingBottom = 8;

            var leftTitle = new Label($"<< NOSSO INVENTÁRIO  |  {(inv != null ? inv.Gold : 0):N0} Soberanos  |  Peso: {(inv != null ? inv.CurrentWeight : 0f):0.0}/{(inv != null ? inv.MaxWeight : 100f):0.0} kg");
            leftTitle.style.fontSize = 12;
            leftTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            leftTitle.style.color = new Color(0.42f, 0.94f, 1.0f);
            leftTitle.style.marginBottom = 6;
            leftCol.Add(leftTitle);

            var leftScroll = new ScrollView(ScrollViewMode.Vertical);
            leftScroll.style.flexGrow = 1;

            // Clicar no fundo da coluna esquerda quando há item selecionado na Loja -> coloca na bandeja de COMPRA!
            leftCol.RegisterCallback<ClickEvent>(_ =>
            {
                if (!string.IsNullOrEmpty(_selectedMerchantItemId))
                {
                    AddToPendingBuy(_selectedMerchantItemId);
                    _selectedMerchantItemId = "";
                    RebuildView();
                }
            });

            if (inv?.GridPlacements != null)
            {
                var grouped = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in inv.GridPlacements)
                {
                    if (p == null || string.IsNullOrEmpty(p.ItemId) || p.Quantity <= 0) continue;
                    grouped[p.ItemId] = grouped.TryGetValue(p.ItemId, out int cur) ? cur + p.Quantity : p.Quantity;
                }

                foreach (var kvp in grouped)
                {
                    string itemId = kvp.Key;
                    int ownedQty = kvp.Value;
                    int queuedSell = _pendingSellCart.TryGetValue(itemId, out int qs) ? qs : 0;
                    int remaining = ownedQty - queuedSell;
                    if (remaining <= 0) continue;

                    var def = ItemCatalog.Get(itemId);
                    int sellUnit = NpcMerchantShop.ComputeSellValue(itemId);
                    bool isSel = string.Equals(_selectedPlayerItemId, itemId, StringComparison.OrdinalIgnoreCase);

                    var row = BuildItemRow(
                        itemId,
                        $"{def?.Name ?? itemId} x{remaining}",
                        $"Venda (25%): +{sellUnit:N0} Soberanos/un" + (queuedSell > 0 ? $" · Na bandeja: {queuedSell}x" : ""),
                        isSel ? new Color(0.32f, 0.95f, 0.58f) : new Color(0.35f, 0.52f, 0.72f),
                        "VENDER →",
                        onRowClick: () =>
                        {
                            _selectedMerchantItemId = "";
                            _selectedPlayerItemId = isSel ? "" : itemId;
                            RebuildView();
                        },
                        onActionClick: () =>
                        {
                            AddToPendingSell(itemId, ownedQty);
                            _selectedPlayerItemId = "";
                            RebuildView();
                        });
                    leftScroll.Add(row);
                }
            }
            leftCol.Add(leftScroll);
            split.Add(leftCol);

            // ---- DIREITA: >> INVENTÁRIO DO VENDEDOR + 3ª ABA BUY BACK (+5%) (Com Scroll Vertical!) ----
            var rightCol = new VisualElement();
            rightCol.style.flexGrow = 1;
            rightCol.style.width = Length.Percent(49);
            rightCol.style.backgroundColor = new Color(0.05f, 0.07f, 0.13f, 0.82f);
            rightCol.style.paddingLeft = 10; rightCol.style.paddingRight = 10;
            rightCol.style.paddingTop = 8; rightCol.style.paddingBottom = 8;

            // Clicar na coluna direita quando há item selecionado no Nosso Inventário -> joga pra VENDA!
            rightCol.RegisterCallback<ClickEvent>(_ =>
            {
                if (!string.IsNullOrEmpty(_selectedPlayerItemId) && inv != null)
                {
                    AddToPendingSell(_selectedPlayerItemId, inv.GetCount(_selectedPlayerItemId));
                    _selectedPlayerItemId = "";
                    RebuildView();
                }
            });

            // Abas da direita: 1) Loja Geral | 2) Equipamentos | 3) BUY BACK (+5%)
            var tabsRow = new VisualElement();
            tabsRow.style.flexDirection = FlexDirection.Row;
            tabsRow.style.marginBottom = 6;
            tabsRow.Add(BuildMiniTab("LOJA GERAL", _merchantTab == MerchantRightTab.PotionsAndGear, null, () => { _merchantTab = MerchantRightTab.PotionsAndGear; RebuildView(); }));
            tabsRow.Add(BuildMiniTab("EQUIPAMENTOS", _merchantTab == MerchantRightTab.EquipmentOnly, null, () => { _merchantTab = MerchantRightTab.EquipmentOnly; RebuildView(); }));
            int bbCount = shop?.BuybackItems != null ? shop.BuybackItems.Count : 0;
            tabsRow.Add(BuildMiniTab($"BUY BACK (+5%) [{bbCount}]", _merchantTab == MerchantRightTab.BuyBack, "Textures/UI/panels/icon_tab_buyback", () => { _merchantTab = MerchantRightTab.BuyBack; RebuildView(); }));
            rightCol.Add(tabsRow);

            var rightScroll = new ScrollView(ScrollViewMode.Vertical);
            rightScroll.style.flexGrow = 1;

            if (_merchantTab == MerchantRightTab.BuyBack)
            {
                var warn = new Label("Itens vendidos nesta visita na Nave. Recompra custa +5% acima da venda e ZERA ao sair da Nave!");
                warn.style.fontSize = 10;
                warn.style.color = new Color(0.98f, 0.78f, 0.35f);
                warn.style.whiteSpace = WhiteSpace.Normal;
                warn.style.marginBottom = 6;
                rightScroll.Add(warn);

                if (shop?.BuybackItems == null || shop.BuybackItems.Count == 0)
                {
                    var empty = new Label("Nenhum item em Buy Back nesta visita.");
                    empty.style.color = new Color(0.6f, 0.66f, 0.75f);
                    empty.style.fontSize = 12;
                    rightScroll.Add(empty);
                }
                else
                {
                    for (int i = 0; i < shop.BuybackItems.Count; i++)
                    {
                        var bb = shop.BuybackItems[i];
                        if (bb == null || bb.Quantity <= 0) continue;
                        int capturedIdx = i;
                        var row = BuildItemRow(
                            bb.ItemId,
                            $"{bb.DisplayName} x{bb.Quantity}",
                            $"Recompra (+5%): {bb.BuybackUnitSovereigns:N0} Soberanos/un (vendeu por {bb.SoldUnitSovereigns:N0})",
                            new Color(0.98f, 0.78f, 0.32f),
                            "RECOMPRAR",
                            onRowClick: null,
                            onActionClick: () =>
                            {
                                var res = _session.TryBuybackFromKoorDwarf(capturedIdx, 1);
                                _feedback?.ShowToast(res.Message, res.Ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.0f);
                                RebuildView();
                            });
                        rightScroll.Add(row);
                    }
                }
            }
            else if (shop?.Stock != null)
            {
                foreach (var entry in shop.Stock)
                {
                    if (entry == null) continue;
                    var def = ItemCatalog.Get(entry.ItemId);
                    if (_merchantTab == MerchantRightTab.EquipmentOnly && (def == null || def.Category != ItemCategory.Equipment))
                        continue;

                    bool isSel = string.Equals(_selectedMerchantItemId, entry.ItemId, StringComparison.OrdinalIgnoreCase);
                    int queuedBuy = _pendingBuyCart.TryGetValue(entry.ItemId, out int qb) ? qb : 0;
                    string stockLabel = entry.MaxStock <= 0 ? "∞" : $"{entry.RemainingStock}/{entry.MaxStock}";

                    var row = BuildItemRow(
                        entry.ItemId,
                        $"{entry.DisplayName} ({stockLabel})",
                        $"Compra: {entry.MerchantUnitPrice:N0} Soberanos/un" + (queuedBuy > 0 ? $" · No carrinho: {queuedBuy}x" : ""),
                        isSel ? new Color(0.98f, 0.85f, 0.36f) : new Color(0.45f, 0.48f, 0.62f),
                        "← COMPRAR",
                        onRowClick: () =>
                        {
                            _selectedPlayerItemId = "";
                            _selectedMerchantItemId = isSel ? "" : entry.ItemId;
                            RebuildView();
                        },
                        onActionClick: () =>
                        {
                            AddToPendingBuy(entry.ItemId);
                            _selectedMerchantItemId = "";
                            RebuildView();
                        });
                    rightScroll.Add(row);
                }
            }

            rightCol.Add(rightScroll);
            split.Add(rightCol);
            root.Add(split);

            // ---- BARRA INFERIOR: SALDO DO LUCRO EM SOBERANOS + CONFIRMAR / CANCELAR ----
            int totalSellGain = 0;
            foreach (var kv in _pendingSellCart)
                totalSellGain += NpcMerchantShop.ComputeSellValue(kv.Key) * kv.Value;

            int totalBuyCost = 0;
            foreach (var kv in _pendingBuyCart)
                totalBuyCost += (shop != null ? shop.GetBuyPrice(kv.Key) : 0) * kv.Value;

            int netBalance = totalSellGain - totalBuyCost;

            var balanceBar = new VisualElement();
            balanceBar.style.flexDirection = FlexDirection.Row;
            balanceBar.style.justifyContent = Justify.SpaceBetween;
            balanceBar.style.alignItems = Align.Center;
            balanceBar.style.marginTop = 8;
            balanceBar.style.paddingLeft = 14; balanceBar.style.paddingRight = 14;
            balanceBar.style.paddingTop = 8; balanceBar.style.paddingBottom = 8;
            balanceBar.style.backgroundColor = new Color(0.06f, 0.08f, 0.15f, 0.94f);

            var balText = new Label($"Vendas: +{totalSellGain:N0} Sob.   |   Compras: -{totalBuyCost:N0} Sob.   |   SALDO DO LUCRO: {(netBalance >= 0 ? "+" : "")}{netBalance:N0} Soberanos");
            balText.style.fontSize = 14;
            balText.style.unityFontStyleAndWeight = FontStyle.Bold;
            balText.style.color = netBalance >= 0 ? new Color(0.35f, 0.96f, 0.58f) : new Color(1.0f, 0.52f, 0.42f);
            balanceBar.Add(balText);

            var actionBtns = new VisualElement();
            actionBtns.style.flexDirection = FlexDirection.Row;

            var cancelBtn = new Button(() => { ClearTradeCarts(); RebuildView(); }) { text = "CANCELAR" };
            cancelBtn.AddToClassList("pd-btn-secondary");
            cancelBtn.style.marginRight = 8;

            var confirmBtn = new Button(ConfirmPendingTradeCart) { text = "CONFIRMAR NEGÓCIO" };
            confirmBtn.AddToClassList("pd-btn-gold");

            actionBtns.Add(cancelBtn);
            actionBtns.Add(confirmBtn);
            balanceBar.Add(actionBtns);
            root.Add(balanceBar);
        }

        private void AddToPendingSell(string itemId, int maxOwned)
        {
            int cur = _pendingSellCart.TryGetValue(itemId, out int q) ? q : 0;
            if (cur < maxOwned) _pendingSellCart[itemId] = cur + 1;
        }

        private void AddToPendingBuy(string itemId)
        {
            int cur = _pendingBuyCart.TryGetValue(itemId, out int q) ? q : 0;
            _pendingBuyCart[itemId] = cur + 1;
        }

        private void ConfirmPendingTradeCart()
        {
            if (_session == null) return;
            if (_pendingSellCart.Count == 0 && _pendingBuyCart.Count == 0)
            {
                _feedback?.ShowToast("Selecione itens para vender ou comprar primeiro.", CombatFeedbackStyle.NormalDamage, 1.6f);
                return;
            }

            int soldCount = 0;
            int boughtCount = 0;
            foreach (var kv in new Dictionary<string, int>(_pendingSellCart))
            {
                if (_session.TrySellToKoorDwarf(kv.Key, kv.Value).Ok)
                    soldCount += kv.Value;
            }
            foreach (var kv in new Dictionary<string, int>(_pendingBuyCart))
            {
                if (_session.TryBuyFromKoorDwarf(kv.Key, kv.Value).Ok)
                    boughtCount += kv.Value;
            }

            ClearTradeCarts();
            _feedback?.ShowToast($"Negócio concluído! Vendeu {soldCount}x · Comprou {boughtCount}x.", CombatFeedbackStyle.AchievementToast, 2.2f);
            RebuildView();
        }

        // =========================================================================
        // 2. SUB-MODAL DO FERREIRO (EVOLUIR +0..+11 & 6 RUNAS | DESMONTAR)
        // =========================================================================
        private void BuildBlacksmithForgeView(VisualElement root)
        {
            root.Add(BuildTopHeader("OFICINA DO FERREIRO — EVOLUÇÃO DE ARMAS (+0 → +11) & DESMONTAGEM", showBackToHub: true));

            // Barra de recursos do jogador com os ícones oficiais (Soberanos, Metais, Minerais)
            var resBar = new VisualElement();
            resBar.style.flexDirection = FlexDirection.Row;
            resBar.style.alignItems = Align.Center;
            resBar.style.marginTop = 4;
            resBar.style.marginBottom = 8;

            resBar.Add(BuildResourceBadge("Textures/UI/panels/loot_screen_04_icon_sovereign_coins", $"Soberanos: {(_session?.Inventory?.Gold ?? 0):N0}", new Color(0.98f, 0.85f, 0.36f)));
            resBar.Add(BuildResourceBadge("Textures/UI/panels/icon_resource_metal", $"Metais: {(_session?.ResourceMine?.Metals ?? 0):N0}", new Color(0.75f, 0.86f, 0.98f)));
            resBar.Add(BuildResourceBadge("Textures/UI/panels/icon_resource_mineral", $"Minerais: {(_session?.ResourceMine?.Minerals ?? 0):N0}", new Color(0.42f, 0.94f, 1.0f)));

            resBar.Add(BuildMiniTab("EVOLUIR ARMA (+0→+11)", _forgeTab == BlacksmithSubTab.EnhanceWeapon, "Textures/UI/panels/icon_anvil_hammer_forge", () => { _forgeTab = BlacksmithSubTab.EnhanceWeapon; RebuildView(); }));
            resBar.Add(BuildMiniTab("DESMONTAR EQUIPAMENTOS", _forgeTab == BlacksmithSubTab.DismantleGear, "Textures/UI/panels/icon_tab_dismantle", () => { _forgeTab = BlacksmithSubTab.DismantleGear; RebuildView(); }));

            var guideBtn = new Button(() => { _showEnchantGlowGuidePopup = true; RebuildView(); })
            {
                text = "✨ GUIA DE BRILHO (+2→+11)"
            };
            guideBtn.style.marginLeft = 8;
            guideBtn.style.height = 30;
            guideBtn.style.paddingLeft = 10; guideBtn.style.paddingRight = 10;
            guideBtn.style.backgroundColor = new Color(0.16f, 0.30f, 0.48f, 0.96f);
            guideBtn.style.color = new Color(0.68f, 0.96f, 1.0f);
            guideBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            guideBtn.style.fontSize = 11;
            resBar.Add(guideBtn);

            root.Add(resBar);

            if (_forgeTab == BlacksmithSubTab.DismantleGear)
                BuildDismantleSubView(root);
            else
                BuildEnhanceWeaponSubView(root);

            if (_showEnchantGlowGuidePopup)
                root.Add(BuildEnchantGlowGuideModalOverlay());
        }

        /// <summary>
        /// Modal Visual Educativo do Anão Ferreiro explicando com imagem a evolução do brilho da lâmina:
        /// +0/+1 (Preta / Sem Brilho) → +2..+4 (Meio Colorida) → +5..+7 (Colorida Viva) → +8..+11 (Divina Transcendental!).
        /// Carrega automaticamente 'Resources/Textures/UI/panels/guide_blacksmith_enchant_glow.png' assim que adicionada!
        /// </summary>
        private VisualElement BuildEnchantGlowGuideModalOverlay()
        {
            var backdrop = new VisualElement();
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0; backdrop.style.top = 0; backdrop.style.right = 0; backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = new Color(0.01f, 0.02f, 0.05f, 0.88f);
            backdrop.style.alignItems = Align.Center;
            backdrop.style.justifyContent = Justify.Center;

            var card = new VisualElement();
            card.style.width = 920;
            card.style.paddingLeft = 22; card.style.paddingRight = 22;
            card.style.paddingTop = 18; card.style.paddingBottom = 18;
            card.style.backgroundColor = new Color(0.05f, 0.08f, 0.14f, 0.98f);
            card.style.borderTopWidth = 2; card.style.borderBottomWidth = 2;
            card.style.borderLeftWidth = 2; card.style.borderRightWidth = 2;
            card.style.borderTopColor = new Color(0.98f, 0.82f, 0.34f);
            card.style.borderBottomColor = new Color(0.98f, 0.82f, 0.34f);
            card.style.borderLeftColor = new Color(0.42f, 0.90f, 1.0f);
            card.style.borderRightColor = new Color(0.42f, 0.90f, 1.0f);
            card.style.borderTopLeftRadius = 12; card.style.borderTopRightRadius = 12;
            card.style.borderBottomLeftRadius = 12; card.style.borderBottomRightRadius = 12;

            var title = new Label("⚒ SEGREDO DO FERREIRO — EVOLUÇÃO VISUAL DA LÂMINA (+2 → +11)");
            title.style.fontSize = 18;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(1.0f, 0.88f, 0.40f);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 6;
            card.Add(title);

            var quote = new Label("\"Quanto mais você encanta sua arma na bigorna, mais forte a lâmina brilha! A partir do +2 a energia desperta — e no +10/+11 ela vira uma relíquia divina!\" — O Anão Ferreiro");
            quote.style.fontSize = 12;
            quote.style.color = new Color(0.84f, 0.92f, 0.98f);
            quote.style.unityTextAlign = TextAnchor.MiddleCenter;
            quote.style.whiteSpace = WhiteSpace.Normal;
            quote.style.marginBottom = 12;
            card.Add(quote);

            // Banner 16:9 da Arte Oficial do Anão explicando as 4 espadas (Preta -> Meio Colorida -> Colorida -> Divina!)
            var artFrame = new VisualElement();
            artFrame.style.height = 380;
            artFrame.style.backgroundColor = new Color(0.03f, 0.04f, 0.08f, 0.95f);
            artFrame.style.borderTopWidth = 1; artFrame.style.borderBottomWidth = 1;
            artFrame.style.borderLeftWidth = 1; artFrame.style.borderRightWidth = 1;
            artFrame.style.borderTopColor = new Color(0.35f, 0.55f, 0.78f, 0.7f);
            artFrame.style.borderBottomColor = new Color(0.35f, 0.55f, 0.78f, 0.7f);
            artFrame.style.borderLeftColor = new Color(0.35f, 0.55f, 0.78f, 0.7f);
            artFrame.style.borderRightColor = new Color(0.35f, 0.55f, 0.78f, 0.7f);
            artFrame.style.marginBottom = 12;
            artFrame.style.alignItems = Align.Center;
            artFrame.style.justifyContent = Justify.Center;
            artFrame.style.overflow = Overflow.Hidden;

            var guideTex = Resources.Load<Texture2D>(EnchantGlowGuideTextureResourcePath);
            if (guideTex != null)
            {
                var img = new Image { image = guideTex, scaleMode = ScaleMode.ScaleToFit };
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                artFrame.Add(img);
            }
            else
            {
                var fallbackLbl = new Label("⚔ ARTE DO FERREIRO (Aguardando: Resources/Textures/UI/panels/guide_blacksmith_enchant_glow.png)\nVeja abaixo os 4 estágios visuais da lâmina:");
                fallbackLbl.style.fontSize = 13;
                fallbackLbl.style.color = new Color(0.70f, 0.80f, 0.92f);
                fallbackLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                fallbackLbl.style.whiteSpace = WhiteSpace.Normal;
                artFrame.Add(fallbackLbl);
            }
            card.Add(artFrame);

            // 4 Cartões Visuais Ultra-Diretos (Preta -> Meio Colorida -> Colorida -> Mt Fodona!)
            var stagesRow = new VisualElement();
            stagesRow.style.flexDirection = FlexDirection.Row;
            stagesRow.style.justifyContent = Justify.SpaceBetween;
            stagesRow.style.marginBottom = 14;

            stagesRow.Add(BuildGlowStageBadge("+0 / +1", "AÇO PURO", "Sem brilho na lâmina", new Color(0.36f, 0.38f, 0.44f)));
            stagesRow.Add(BuildGlowStageBadge("+2 → +4", "MEIO COLORIDA", "Aura ciano suave + Runas 1–2", new Color(0.30f, 0.82f, 1.00f)));
            stagesRow.Add(BuildGlowStageBadge("+5 → +7", "COLORIDA VIVA", "Brilho forte + faíscas + Runa 3", new Color(0.68f, 0.48f, 1.00f)));
            stagesRow.Add(BuildGlowStageBadge("+8 → +11 ★", "DIVINA SUPREMA", "Brilho máximo + Anel Rúnico + Partículas!", new Color(1.00f, 0.82f, 0.28f)));
            card.Add(stagesRow);

            var okBtn = new Button(() => CloseEnchantGlowGuide(markAsSeen: true))
            {
                text = "⚒ ENTENDI — VAMOS FORJAR!"
            };
            okBtn.AddToClassList("pd-btn-gold");
            okBtn.style.height = 40;
            okBtn.style.fontSize = 14;
            okBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            card.Add(okBtn);

            backdrop.Add(card);
            return backdrop;
        }

        private static VisualElement BuildGlowStageBadge(string levelRange, string tierName, string desc, Color accent)
        {
            var box = new VisualElement();
            box.style.width = Length.Percent(23.5f);
            box.style.paddingLeft = 8; box.style.paddingRight = 8;
            box.style.paddingTop = 8; box.style.paddingBottom = 8;
            box.style.backgroundColor = new Color(accent.r * 0.14f, accent.g * 0.14f, accent.b * 0.16f, 0.92f);
            box.style.borderTopWidth = 2; box.style.borderBottomWidth = 1;
            box.style.borderLeftWidth = 1; box.style.borderRightWidth = 1;
            box.style.borderTopColor = accent;
            box.style.borderBottomColor = new Color(accent.r, accent.g, accent.b, 0.45f);
            box.style.borderLeftColor = new Color(accent.r, accent.g, accent.b, 0.45f);
            box.style.borderRightColor = new Color(accent.r, accent.g, accent.b, 0.45f);
            box.style.borderTopLeftRadius = 6; box.style.borderTopRightRadius = 6;
            box.style.borderBottomLeftRadius = 6; box.style.borderBottomRightRadius = 6;
            box.style.alignItems = Align.Center;

            var lv = new Label(levelRange);
            lv.style.fontSize = 13;
            lv.style.unityFontStyleAndWeight = FontStyle.Bold;
            lv.style.color = accent;
            box.Add(lv);

            var nm = new Label(tierName);
            nm.style.fontSize = 11;
            nm.style.unityFontStyleAndWeight = FontStyle.Bold;
            nm.style.color = Color.white;
            nm.style.marginTop = 2;
            box.Add(nm);

            var ds = new Label(desc);
            ds.style.fontSize = 10;
            ds.style.color = new Color(0.82f, 0.88f, 0.94f);
            ds.style.unityTextAlign = TextAnchor.MiddleCenter;
            ds.style.whiteSpace = WhiteSpace.Normal;
            ds.style.marginTop = 3;
            box.Add(ds);
            return box;
        }

        private void BuildEnhanceWeaponSubView(VisualElement root)
        {
            var split = new VisualElement();
            split.style.flexDirection = FlexDirection.Row;
            split.style.flexGrow = 1;

            // Esquerda: Escolha da Arma Principal + Status + 6 Runas + Barra de XP
            var left = new VisualElement();
            left.style.width = Length.Percent(48);
            left.style.marginRight = 10;
            left.style.backgroundColor = new Color(0.05f, 0.07f, 0.13f, 0.86f);
            left.style.paddingLeft = 12; left.style.paddingRight = 12;
            left.style.paddingTop = 10; left.style.paddingBottom = 10;

            var hero = _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            if (string.IsNullOrEmpty(_selectedForgeWeaponId) && hero != null && !string.IsNullOrEmpty(hero.EquippedWeaponId))
                _selectedForgeWeaponId = hero.EquippedWeaponId;

            var targetDef = !string.IsNullOrEmpty(_selectedForgeWeaponId) ? ItemCatalog.Get(_selectedForgeWeaponId) : null;
            var rec = !string.IsNullOrEmpty(_selectedForgeWeaponId) ? _session?.WeaponEnchants?.GetOrCreate(_selectedForgeWeaponId) : null;
            int curLv = rec != null ? rec.EnhanceLevel : 0;
            var cost = !string.IsNullOrEmpty(_selectedForgeWeaponId) ? BlacksmithEnchantAndDismantleSystem.GetUpgradeCost(_selectedForgeWeaponId, curLv) : null;
            int unlockedRunes = BlacksmithEnchantAndDismantleSystem.GetUnlockedRuneSlotsForEnhanceLevel(curLv);

            var titleLbl = new Label(targetDef != null ? $"{targetDef.Name}  (+{curLv})" : "Selecione uma arma na lista abaixo");
            titleLbl.style.fontSize = 15;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = new Color(0.98f, 0.85f, 0.36f);
            left.Add(titleLbl);

            // 6 Slots de Runa (+2/+4/+6/+8/+10/+11) com ícone oficial icon_rune_socket_slot!
            var runesRow = new VisualElement();
            runesRow.style.flexDirection = FlexDirection.Row;
            runesRow.style.marginTop = 8;
            runesRow.style.marginBottom = 8;
            var runeTex = Resources.Load<Texture2D>("Textures/UI/panels/icon_rune_socket_slot");
            int[] milestones = { 2, 4, 6, 8, 10, 11 };
            for (int i = 0; i < 6; i++)
            {
                bool open = i < unlockedRunes;
                var slotBox = new VisualElement();
                slotBox.style.width = 48; slotBox.style.height = 54;
                slotBox.style.marginRight = 6;
                slotBox.style.alignItems = Align.Center;
                slotBox.style.backgroundColor = open ? new Color(0.16f, 0.24f, 0.32f, 0.95f) : new Color(0.08f, 0.09f, 0.14f, 0.85f);
                if (runeTex != null)
                {
                    var img = new Image { image = runeTex, scaleMode = ScaleMode.ScaleToFit };
                    img.style.width = 34; img.style.height = 34;
                    img.style.opacity = open ? 1.0f : 0.32f;
                    slotBox.Add(img);
                }
                var mLbl = new Label($"+{milestones[i]}");
                mLbl.style.fontSize = 9;
                mLbl.style.color = open ? new Color(0.42f, 0.96f, 0.72f) : new Color(0.55f, 0.60f, 0.68f);
                slotBox.Add(mLbl);
                runesRow.Add(slotBox);
            }
            left.Add(runesRow);

            if (cost != null)
            {
                int curXp = rec != null ? rec.CurrentXp : 0;
                var xpLbl = new Label($"XP da Arma (Tier {cost.Tier}): {curXp:N0} / {cost.XpRequired:N0}  ·  Próximo: +{cost.TargetLevel} (Sucesso: {cost.SuccessChance * 100f:0.#}%{(cost.RegressionChance > 0f ? $" · Risco Regressão: {cost.RegressionChance * 100f:0.#}% → +{cost.RegressionTargetLevel}" : "")})");
                xpLbl.style.fontSize = 11;
                xpLbl.style.color = new Color(0.84f, 0.92f, 1.0f);
                xpLbl.style.whiteSpace = WhiteSpace.Normal;
                left.Add(xpLbl);

                var costLbl = new Label($"Custo Forja +{cost.TargetLevel}: {cost.SovereignCost:N0} Soberanos · {cost.MetalCost:N0} Metais · {cost.MineralCost:N0} Minerais");
                costLbl.style.fontSize = 11;
                costLbl.style.color = new Color(0.98f, 0.85f, 0.36f);
                costLbl.style.marginTop = 4;
                left.Add(costLbl);

                var forgeBtn = new Button(() =>
                {
                    var res = _session.TryEnhanceWeaponAtBlacksmith(_selectedForgeWeaponId);
                    _feedback?.ShowToast(res.Message, res.Ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.5f);
                    // Atualiza o brilho 3D da espada na mão do herói imediatamente (+2 → +11)!
                    if (res.Ok)
                    {
                        var renderer = FindFirstObjectByType<PlanetSurfaceRenderer>();
                        renderer?.RefreshLiveHeroEquipment(_session);
                        var shipCtrl = FindFirstObjectByType<MotherShipInteriorRuntimeController>();
                        shipCtrl?.gameObject.SendMessage("RefreshLiveHeroEquipment", _session, SendMessageOptions.DontRequireReceiver);
                        OnWeaponEnhanced?.Invoke(_session);
                    }
                    RebuildView();
                }) { text = $"⚒ FORJAR EVOLUÇÃO (+{cost.TargetLevel})" };
                forgeBtn.AddToClassList("pd-btn-gold");
                forgeBtn.style.marginTop = 8;
                forgeBtn.style.height = 36;
                left.Add(forgeBtn);
            }

            // Lista de armas elegíveis (equipada + bolsa) com scroll vertical
            var wScroll = new ScrollView(ScrollViewMode.Vertical);
            wScroll.style.flexGrow = 1;
            wScroll.style.marginTop = 8;
            var candidateIds = CollectPlayerWeaponIds();
            foreach (string wId in candidateIds)
            {
                var def = ItemCatalog.Get(wId);
                int lv = _session?.WeaponEnchants?.GetEnhanceLevel(wId) ?? 0;
                bool isSel = string.Equals(wId, _selectedForgeWeaponId, StringComparison.OrdinalIgnoreCase);
                wScroll.Add(BuildItemRow(
                    wId,
                    $"{def?.Name ?? wId} (+{lv})",
                    $"Tier {(int)(def?.RarityTier ?? EquipmentRarityTier.Normal)} · Dano ×{BlacksmithEnchantAndDismantleSystem.GetDamageBonusMultiplier(lv):0.00}",
                    isSel ? new Color(0.98f, 0.85f, 0.36f) : new Color(0.35f, 0.45f, 0.62f),
                    "SELECIONAR",
                    onRowClick: () => { _selectedForgeWeaponId = wId; RebuildView(); },
                    onActionClick: () => { _selectedForgeWeaponId = wId; RebuildView(); }));
            }
            left.Add(wScroll);
            split.Add(left);

            // Direita: Armas Secundárias da MESMA TIER na Bolsa para Sacrificar como XP!
            var right = new VisualElement();
            right.style.flexGrow = 1;
            right.style.backgroundColor = new Color(0.05f, 0.07f, 0.13f, 0.86f);
            right.style.paddingLeft = 12; right.style.paddingRight = 12;
            right.style.paddingTop = 10; right.style.paddingBottom = 10;

            int reqTier = targetDef != null ? Math.Max(1, (int)targetDef.RarityTier) : 1;
            int xpEach = BlacksmithEnchantAndDismantleSystem.GetSacrificeXpForTier(reqTier);
            var rTitle = new Label($"ARMAS SECUNDÁRIAS (MESMA TIER T{reqTier} · +{xpEach:N0} XP CADA)");
            rTitle.style.fontSize = 12;
            rTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            rTitle.style.color = new Color(0.42f, 0.94f, 1.0f);
            rTitle.style.marginBottom = 6;
            right.Add(rTitle);

            var sacScroll = new ScrollView(ScrollViewMode.Vertical);
            sacScroll.style.flexGrow = 1;
            bool anySac = false;
            if (_session?.Inventory?.GridPlacements != null && targetDef != null)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in _session.Inventory.GridPlacements)
                {
                    if (p == null || string.IsNullOrEmpty(p.ItemId) || !seen.Add(p.ItemId)) continue;
                    var def = ItemCatalog.Get(p.ItemId);
                    if (def == null || (def.EquipSlot != EquipmentSlot.Weapon && def.EquipSlot != EquipmentSlot.Shield)) continue;
                    if ((int)def.RarityTier != reqTier) continue;
                    int qty = _session.Inventory.GetCount(p.ItemId);
                    if (qty <= 0) continue;

                    anySac = true;
                    string capturedSacId = p.ItemId;
                    sacScroll.Add(BuildItemRow(
                        p.ItemId,
                        $"{def.Name} x{qty}",
                        $"Sacrificar 1× concede +{xpEach:N0} XP para {targetDef.Name}",
                        new Color(0.95f, 0.55f, 0.30f),
                        $"SACRIFICAR (+{xpEach} XP)",
                        onRowClick: null,
                        onActionClick: () =>
                        {
                            var res = _session.TryFeedWeaponSacrificeXp(_selectedForgeWeaponId, capturedSacId, 1);
                            _feedback?.ShowToast(res.Message, res.Ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.0f);
                            RebuildView();
                        }));
                }
            }
            if (!anySac)
            {
                var none = new Label($"Nenhuma arma T{reqTier} sobrando na bolsa para sacrificar. Mate monstros ou abra baús para conseguir armas da mesma Tier!");
                none.style.fontSize = 12;
                none.style.color = new Color(0.66f, 0.72f, 0.80f);
                none.style.whiteSpace = WhiteSpace.Normal;
                sacScroll.Add(none);
            }
            right.Add(sacScroll);
            split.Add(right);
            root.Add(split);
        }

        private void BuildDismantleSubView(VisualElement root)
        {
            var box = new VisualElement();
            box.style.flexGrow = 1;
            box.style.backgroundColor = new Color(0.05f, 0.07f, 0.13f, 0.86f);
            box.style.paddingLeft = 12; box.style.paddingRight = 12;
            box.style.paddingTop = 10; box.style.paddingBottom = 10;

            var hdr = new Label("DESMONTAR EQUIPAMENTOS → METAIS & MINERAIS (Taxa crescente em Soberanos por Tier)");
            hdr.style.fontSize = 12;
            hdr.style.unityFontStyleAndWeight = FontStyle.Bold;
            hdr.style.color = new Color(0.98f, 0.76f, 0.35f);
            hdr.style.marginBottom = 8;
            box.Add(hdr);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            bool any = false;
            if (_session?.Inventory?.GridPlacements != null)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in _session.Inventory.GridPlacements)
                {
                    if (p == null || string.IsNullOrEmpty(p.ItemId) || !seen.Add(p.ItemId)) continue;
                    var preview = BlacksmithEnchantAndDismantleSystem.GetDismantlePreview(p.ItemId);
                    if (preview == null) continue;
                    int qty = _session.Inventory.GetCount(p.ItemId);
                    if (qty <= 0) continue;

                    any = true;
                    var def = ItemCatalog.Get(p.ItemId);
                    string capturedId = p.ItemId;
                    scroll.Add(BuildItemRow(
                        p.ItemId,
                        $"{def?.Name ?? p.ItemId} (T{preview.Tier}) x{qty}",
                        $"Taxa: {preview.SovereignFee:N0} Soberanos  →  Recebe +{preview.MetalsYield:N0} Metais e +{preview.MineralsYield:N0} Minerais",
                        new Color(0.95f, 0.48f, 0.36f),
                        "DESMONTAR",
                        onRowClick: null,
                        onActionClick: () =>
                        {
                            var res = _session.TryDismantleEquipmentAtBlacksmith(capturedId);
                            _feedback?.ShowToast(res.Message, res.Ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.2f);
                            RebuildView();
                        }));
                }
            }
            if (!any)
            {
                var empty = new Label("Nenhum equipamento desmontável na bolsa.");
                empty.style.color = new Color(0.65f, 0.70f, 0.78f);
                scroll.Add(empty);
            }
            box.Add(scroll);
            root.Add(box);
        }

        private List<string> CollectPlayerWeaponIds()
        {
            var list = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var hero = _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            if (hero != null && !string.IsNullOrEmpty(hero.EquippedWeaponId) && seen.Add(hero.EquippedWeaponId))
                list.Add(hero.EquippedWeaponId);
            if (_session?.Inventory?.GridPlacements != null)
            {
                foreach (var p in _session.Inventory.GridPlacements)
                {
                    if (p == null || string.IsNullOrEmpty(p.ItemId)) continue;
                    var def = ItemCatalog.Get(p.ItemId);
                    if (def != null && (def.EquipSlot == EquipmentSlot.Weapon || def.EquipSlot == EquipmentSlot.Shield) && seen.Add(p.ItemId))
                        list.Add(p.ItemId);
                }
            }
            return list;
        }

        // ---- Helpers de UI ----
        private VisualElement BuildTopHeader(string titleText, bool showBackToHub)
        {
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.alignItems = Align.Center;
            header.style.marginBottom = 8;
            // Loja/Ferreiro têm a moldura ornamentada do Flow: o canto da arte cobria o começo do título.
            if (showBackToHub) { header.style.paddingLeft = 88; header.style.paddingRight = 8; }

            var lbl = new Label(titleText);
            lbl.AddToClassList("pd-title");
            lbl.style.fontSize = 18;
            // Loja: a arte "split trade" tem o divisor central no topo — título cabe na metade esquerda.
            if (showBackToHub && _view == DwarfModalView.MerchantShop) lbl.style.fontSize = 15;
            header.Add(lbl);

            var rightBtns = new VisualElement();
            rightBtns.style.flexDirection = FlexDirection.Row;
            if (showBackToHub)
            {
                var backBtn = new Button(() => { ClearTradeCarts(); _view = DwarfModalView.ChoiceHub; RebuildView(); }) { text = "← VOLTAR" };
                backBtn.AddToClassList("pd-btn-secondary");
                backBtn.style.marginRight = 8;
                rightBtns.Add(backBtn);
            }
            var closeBtn = new Button(Close) { text = "FECHAR" };
            closeBtn.AddToClassList("pd-btn-secondary");
            rightBtns.Add(closeBtn);
            header.Add(rightBtns);
            return header;
        }

        private VisualElement BuildMiniTab(string text, bool active, string iconPath, Action onClick)
        {
            var btn = new Button(onClick);
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;
            btn.style.marginRight = 6;
            btn.style.height = 30;
            btn.AddToClassList(active ? "pd-btn-gold" : "pd-btn-secondary");

            if (!string.IsNullOrEmpty(iconPath))
            {
                var tex = Resources.Load<Texture2D>(iconPath);
                if (tex != null)
                {
                    var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit };
                    img.style.width = 18; img.style.height = 18; img.style.marginRight = 4;
                    btn.Add(img);
                }
            }
            var lbl = new Label(text);
            lbl.style.fontSize = 10;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.Add(lbl);
            return btn;
        }

        private VisualElement BuildResourceBadge(string iconPath, string text, Color col)
        {
            var pill = new VisualElement();
            pill.style.flexDirection = FlexDirection.Row;
            pill.style.alignItems = Align.Center;
            pill.style.marginRight = 10;
            pill.style.paddingLeft = 8; pill.style.paddingRight = 10;
            pill.style.paddingTop = 4; pill.style.paddingBottom = 4;
            pill.style.backgroundColor = new Color(0.08f, 0.11f, 0.18f, 0.92f);

            var tex = Resources.Load<Texture2D>(iconPath);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit };
                img.style.width = 20; img.style.height = 20; img.style.marginRight = 6;
                pill.Add(img);
            }
            var lbl = new Label(text);
            lbl.style.fontSize = 11;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = col;
            pill.Add(lbl);
            return pill;
        }

        private VisualElement BuildItemRow(string itemId, string nameText, string subText, Color borderCol, string actionLabel, Action onRowClick, Action onActionClick)
        {
            var row = new VisualElement();
            row.AddToClassList("pd-attr-row");
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 4;
            row.style.borderLeftWidth = 3;
            row.style.borderLeftColor = borderCol;

            var tex = SplitCharacterModalPanel.ResolveItemIconTexture(itemId);
            var thumb = new VisualElement();
            thumb.style.width = 34; thumb.style.height = 34;
            thumb.style.marginRight = 8; thumb.style.flexShrink = 0;
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit };
                img.style.width = Length.Percent(100); img.style.height = Length.Percent(100);
                thumb.Add(img);
            }
            row.Add(thumb);

            var info = new VisualElement();
            info.style.flexGrow = 1; info.style.flexShrink = 1;
            var nLbl = new Label(nameText);
            nLbl.style.fontSize = 11; nLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nLbl.style.color = new Color(0.95f, 0.97f, 1.0f);
            var sLbl = new Label(subText);
            sLbl.style.fontSize = 9.5f; sLbl.style.color = new Color(0.74f, 0.84f, 0.92f);
            sLbl.style.whiteSpace = WhiteSpace.Normal;
            info.Add(nLbl); info.Add(sLbl);
            row.Add(info);

            if (onRowClick != null)
                row.RegisterCallback<ClickEvent>(evt => { evt.StopPropagation(); onRowClick(); });

            if (!string.IsNullOrEmpty(actionLabel) && onActionClick != null)
            {
                var btn = new Button(onActionClick) { text = actionLabel };
                btn.AddToClassList("pd-btn-primary");
                btn.style.fontSize = 9.5f;
                btn.style.flexShrink = 0;
                row.Add(btn);
            }
            return row;
        }
    }
}
