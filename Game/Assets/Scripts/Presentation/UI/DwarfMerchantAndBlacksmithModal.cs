using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Video;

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
        DismantleGear = 1,
        GemWorkshop = 2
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
        private BlacksmithSubTab _forgeTab = BlacksmithSubTab.EnhanceWeapon;
        private UniversalNpcShopView _merchantShopView;

        // Estado do Ferreiro + Modal Visual de Guia de Brilho das Armas (+2 -> +11)
        private string _selectedForgeWeaponId = "";
        private string _selectedFodderWeaponId = "";
        private string _selectedDismantleItemId = "";
        private string _forgeStatusMessage = "";
        private bool _forgeStatusIsSuccess;
        private string _forgeStatusWeaponId = "";
        private int _selectedGemUnitIndex;
        public const string ForgeEnergyAltarAssetResourcePath = "Textures/UI/panels/bg_blacksmith_forge_modal";
        public const string ForgeEnchantVideoRelativePath = "Videos/blacksmith_forge_enchant.mp4";
        private static readonly string[] ForgeEnchantVideoCandidates =
        {
            "Videos/blacksmith_forge_enchant.mp4",
            "Videos/blacksmith_enchant.mp4",
            "Videos/forge_enchant.mp4"
        };
        private VideoPlayer _forgeEnchantVideoPlayer;
        private RenderTexture _forgeEnchantVideoRt;
        private Image _forgeEnchantVideoImage;
        private bool _isForgeEnchantVideoPlaying;
        private EquipmentSlot _selectedGemSlot = EquipmentSlot.Weapon;
        private string _selectedGemId = "";
        private int _dwarfTalkIndex;
        private string _activeDwarfSpeech;
        private bool _showEnchantGlowGuidePopup;
        private DismantleResultPopupData _dismantleResultPopup;
        private VisualElement _dismantleModalCard;
        private VisualElement _dismantleFlashOverlay;
        private readonly List<(VisualElement Spark, Vector2 Dir, float Speed)> _dismantleSparks = new List<(VisualElement, Vector2, float)>();
        private float _dismantleFxTimer;
        private const float DismantleFxDuration = 0.55f;
        private const string SeenEnchantGuidePrefKey = "PD_SeenBlacksmithEnchantGlowGuide_v1";

        private sealed class DismantleResultPopupData
        {
            public string ItemId;
            public string ItemName;
            public int Tier;
            public int DismantledQuantity;
            public int SovereignFee;
            public int MetalsYield;
            public int MineralsYield;
            public int NewMetalsTotal;
            public int NewMineralsTotal;
            public int NewSovereignsTotal;
        }
        public const string EnchantGlowGuideTextureResourcePath = "Textures/UI/panels/guide_blacksmith_enchant_glow";
        public const string OfficialDwarfPortraitResourcePath = "Textures/UI/panels/npc_dwarf_blacksmith_portrait";

        private static readonly string[] DwarfLiveTalkLines =
        {
            "\"Chega mais! Aqui na Sala de Máquinas não tem juros nem limite de poção. Quer negociar peças, temperar tua arma ou lapidar gemas?\"",
            "\"Segredo de mestre: armas +2 já acendem o primeiro brilho da lâmina, e nos marcos +2, +4, +6, +8, +10 e +11 você abre os 6 slots de Runa!\"",
            "\"Achou duas Gemas iguais na mochila? Traz aqui na minha bigorna que eu fundo 2 em 1 para subir o Tier — Rubi, Safira, Esmeralda, Diamante, Ametista ou Opala!\"",
            "\"Equipamento sobrando pesando na bolsa? Desmonta comigo para extrair Metais e Minerais puros — e se vender por engano, eu seguro na aba Buy Back enquanto a Nave não decolar!\"",
            "\"Meu ofício é arma, armadura, gema e comércio — controle, criação e reparo de naves da frota ficam lá no Hangar do Planeta Base!\""
        };

        public DwarfModalView CurrentView => _view;
        public BlacksmithSubTab CurrentForgeTab => _forgeTab;
        public string LastForgeStatusMessage => _forgeStatusMessage;
        public bool IsOpen => _ui != null && _ui.IsPanelOpen(ExclusivePanelId.DwarfMerchantAndBlacksmith); // estado lógico (não lê style.display)
        /// <summary>Aberto ou ainda fazendo a animação de saída: use para liberar input de jogo.</summary>
        public bool IsVisibleOrClosing => _ui != null && _ui.IsPanelVisibleOrClosing(ExclusivePanelId.DwarfMerchantAndBlacksmith);
        public bool IsEnchantGlowGuideOpen => _showEnchantGlowGuidePopup;
        public bool IsDismantleResultPopupOpen => _dismantleResultPopup != null;
        public event Action<GameSession> OnWeaponEnhanced;
        public event Action<bool> OnForgeActionPerformed;
        public event Action OnTradeCompleted;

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
            if (_session?.KoorDwarfMerchant != null && _session.KoorDwarfMerchant.IsPresentInShipEngineRoom)
                _session.SyncDwarfShipEquipmentStock();

            _view = startView;
            _forgeStatusMessage = "";
            _forgeStatusWeaponId = "";
            ClearTradeCarts();
            _ui.OpenExclusive(ExclusivePanelId.DwarfMerchantAndBlacksmith);
            RebuildView();
        }

        public void Close()
        {
            StopForgeEnchantVideo();
            _showEnchantGlowGuidePopup = false;
            _dismantleResultPopup = null;
            _forgeStatusMessage = "";
            _forgeStatusWeaponId = "";
            _dismantleFxTimer = 0f;
            _dismantleModalCard = null;
            _dismantleFlashOverlay = null;
            _dismantleSparks.Clear();
            ClearTradeCarts();
            _ui.CloseAll();
        }

        private void OnDestroy()
        {
            ReleaseForgeEnchantVideoResources();
        }

        private void Update()
        {
            if (!IsOpen) return;
            DesktopInputRouter.PollActiveDeviceAndRumble();
            UpdateDismantleModalVfx(Time.unscaledDeltaTime);

            if (DesktopInputRouter.WasCloseModalPressed())
            {
                if (_dismantleResultPopup != null)
                {
                    _dismantleResultPopup = null;
                    RebuildView();
                    return;
                }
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

            if (_dismantleResultPopup != null)
            {
                if (DesktopInputRouter.WasInteractOrConfirmPressed())
                {
                    _dismantleResultPopup = null;
                    RebuildView();
                }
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
                if (_merchantShopView != null && !_merchantShopView.IsSearchFocused)
                {
                    if (DesktopInputRouter.WasTabPrevPressed())
                        _merchantShopView.CycleMode(-1);
                    else if (DesktopInputRouter.WasTabNextPressed())
                        _merchantShopView.CycleMode(+1);
                }
            }
            else if (_view == DwarfModalView.BlacksmithForge)
            {
                if (DesktopInputRouter.WasTabPrevPressed())
                {
                    _forgeTab = (BlacksmithSubTab)(((int)_forgeTab + 2) % 3);
                    RebuildView();
                }
                else if (DesktopInputRouter.WasTabNextPressed())
                {
                    _forgeTab = (BlacksmithSubTab)(((int)_forgeTab + 1) % 3);
                    RebuildView();
                }
            }
        }

        private void ClearTradeCarts()
        {
            _merchantShopView = null;
        }

        private void BuildShell()
        {
            _overlay = new VisualElement();
            _overlay.AddToClassList("pd-overlay");
            _overlay.style.alignItems = Align.Center;
            _overlay.style.justifyContent = Justify.Center;

            _contentRoot = new VisualElement();
            _contentRoot.AddToClassList("pd-panel");
            _contentRoot.AddToClassList(CosmicThemeApplier.SkipClass);
            _contentRoot.style.width = 1360;
            _contentRoot.style.height = 780;
            _contentRoot.style.maxWidth = Length.Percent(97);
            _contentRoot.style.maxHeight = Length.Percent(95);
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

            if (_view == DwarfModalView.MerchantShop)
            {
                // Modal da Loja Universal (3 colunas) 100% responsivo em qualquer resolução (720p -> 4K) sem cortes
                _overlay.style.backgroundColor = StyleKeyword.Null;
                _contentRoot.RemoveFromClassList("pd-panel");
                _contentRoot.AddToClassList(CosmicThemeApplier.SkipClass);
                _contentRoot.style.width = Length.Percent(96);
                _contentRoot.style.height = Length.Percent(92);
                _contentRoot.style.maxWidth = 1580;
                _contentRoot.style.maxHeight = 900;
                _contentRoot.style.backgroundImage = StyleKeyword.None;
                _contentRoot.style.backgroundColor = Color.clear;
                _contentRoot.style.borderTopWidth = 0; _contentRoot.style.borderBottomWidth = 0;
                _contentRoot.style.borderLeftWidth = 0; _contentRoot.style.borderRightWidth = 0;
                _contentRoot.style.paddingLeft = 0; _contentRoot.style.paddingRight = 0;
                _contentRoot.style.paddingTop = 0; _contentRoot.style.paddingBottom = 0;
                BuildMerchantShopView(_contentRoot);
                return;
            }

            if (_view == DwarfModalView.BlacksmithForge)
            {
                // Modal AAA do Ferreiro quase full-screen, 100% sólido/opaco (sem transparência) e protegido contra re-skin no clique
                _overlay.style.backgroundColor = new Color(0.014f, 0.020f, 0.036f, 1.0f);
                _contentRoot.RemoveFromClassList("pd-panel");
                _contentRoot.AddToClassList(CosmicThemeApplier.SkipClass);
                _contentRoot.style.width = Length.Percent(98.5f);
                _contentRoot.style.height = Length.Percent(96.5f);
                _contentRoot.style.maxWidth = StyleKeyword.None;
                _contentRoot.style.maxHeight = StyleKeyword.None;
                _contentRoot.style.backgroundImage = StyleKeyword.None;
                _contentRoot.style.backgroundColor = new Color(0.032f, 0.044f, 0.068f, 1.0f);
                _contentRoot.style.borderTopWidth = 2.2f; _contentRoot.style.borderBottomWidth = 2.2f;
                _contentRoot.style.borderLeftWidth = 2.2f; _contentRoot.style.borderRightWidth = 2.2f;
                var goldEdge = new Color(0.80f, 0.67f, 0.36f, 1.0f);
                _contentRoot.style.borderTopColor = goldEdge; _contentRoot.style.borderBottomColor = goldEdge;
                _contentRoot.style.borderLeftColor = goldEdge; _contentRoot.style.borderRightColor = goldEdge;
                _contentRoot.style.borderTopLeftRadius = 8; _contentRoot.style.borderTopRightRadius = 8;
                _contentRoot.style.borderBottomLeftRadius = 8; _contentRoot.style.borderBottomRightRadius = 8;
                _contentRoot.style.paddingLeft = 18; _contentRoot.style.paddingRight = 18;
                _contentRoot.style.paddingTop = 14; _contentRoot.style.paddingBottom = 14;
                _contentRoot.style.overflow = Overflow.Hidden;
                BuildBlacksmithForgeView(_contentRoot);
                return;
            }

            _overlay.style.backgroundColor = StyleKeyword.Null;
            if (!_contentRoot.ClassListContains("pd-panel"))
                _contentRoot.AddToClassList("pd-panel");

            _contentRoot.style.width = Length.Percent(94);
            _contentRoot.style.height = Length.Percent(88);
            _contentRoot.style.maxWidth = 1360;
            _contentRoot.style.maxHeight = 780;
            _contentRoot.style.paddingLeft = 18; _contentRoot.style.paddingRight = 18;
            _contentRoot.style.paddingTop = 16; _contentRoot.style.paddingBottom = 16;
            _ui.ApplyArtIfPresent(_contentRoot, "bg_panel_clean_dark");
            BuildChoiceHubView(_contentRoot);
        }

        // =========================================================================
        // 0. MODAL PRINCIPAL: 2 CARDS GRANDES (1º VENDA DE ITENS | 2º FERREIRO)
        // =========================================================================
        private void BuildChoiceHubView(VisualElement root)
        {
            var header = BuildTopHeader("O ANÃO — MERCADOR & FERREIRO DA NAVE", showBackToHub: false);
            root.Add(header);

            bool present = _session?.KoorDwarfMerchant != null && _session.KoorDwarfMerchant.IsPresentInShipEngineRoom;
            bool bitter = present && _session.KoorDwarfMerchant.SurvivedAloneWithoutRescue && !_session.KoorDwarfMerchant.IsRescuedToShipEngineRoom;
            int surchargePct = _session?.KoorDwarfMerchant?.AffinitySurchargePercent ?? 0;

            var introRow = new VisualElement();
            introRow.style.flexDirection = FlexDirection.Row;
            introRow.style.alignItems = Align.Center;
            introRow.style.marginBottom = 14;
            introRow.AddToClassList("pd-card");

            var portraitTex = Resources.Load<Texture2D>(OfficialDwarfPortraitResourcePath)
                              ?? CharacterPortraitView.LoadForCharacter("koor_dwarf");
            if (portraitTex != null)
            {
                var pWrap = new VisualElement();
                pWrap.style.width = 112;
                pWrap.style.height = 112;
                pWrap.style.marginRight = 16;
                pWrap.style.flexShrink = 0;
                pWrap.style.borderTopWidth = 2; pWrap.style.borderBottomWidth = 2;
                pWrap.style.borderLeftWidth = 2; pWrap.style.borderRightWidth = 2;
                pWrap.style.borderTopColor = bitter ? new Color(0.95f, 0.36f, 0.36f) : new Color(0.98f, 0.82f, 0.34f);
                pWrap.style.borderBottomColor = bitter ? new Color(0.95f, 0.36f, 0.36f) : new Color(0.98f, 0.82f, 0.34f);
                pWrap.style.borderLeftColor = bitter ? new Color(0.95f, 0.36f, 0.36f) : new Color(0.98f, 0.82f, 0.34f);
                pWrap.style.borderRightColor = bitter ? new Color(0.95f, 0.36f, 0.36f) : new Color(0.98f, 0.82f, 0.34f);
                pWrap.style.borderTopLeftRadius = 10; pWrap.style.borderTopRightRadius = 10;
                pWrap.style.borderBottomLeftRadius = 10; pWrap.style.borderBottomRightRadius = 10;
                pWrap.style.overflow = Overflow.Hidden;
                var pImg = new Image { image = portraitTex, scaleMode = ScaleMode.ScaleAndCrop };
                pImg.style.width = Length.Percent(100);
                pImg.style.height = Length.Percent(100);
                pWrap.Add(pImg);
                introRow.Add(pWrap);
            }

            var speechCol = new VisualElement();
            speechCol.style.flexGrow = 1;
            string titleText = !present
                ? "Baía da Oficina Vazia (Conclua Khar-Dûn)"
                : (bitter
                    ? $"O Anão — Sobrevivente Ressentido (Afinidade Nv. {_session.KoorDwarfMerchant.AffinityLevel} · +{surchargePct}% Mais Caro)"
                    : "O Anão — Mestre Mercador & Ferreiro (Sala de Máquinas · 0% Juros)");
            var npcTitle = new Label(titleText);
            npcTitle.AddToClassList("pd-title");
            npcTitle.style.fontSize = 18;
            npcTitle.style.color = (present && !bitter) ? new Color(0.98f, 0.85f, 0.36f) : new Color(0.95f, 0.42f, 0.42f);

            string currentLine = !string.IsNullOrEmpty(_activeDwarfSpeech)
                ? _activeDwarfSpeech
                : (bitter
                    ? "Você me largou pra morrer naquela caverna depois de derrubar tudo em cima da gente. Sobrevivi pelas minhas próprias mãos — agora paga mais caro em tudo!"
                    : DwarfLiveTalkLines[_dwarfTalkIndex % DwarfLiveTalkLines.Length]);
            var speech = new Label(present
                ? currentLine
                : "Conclua o Capítulo I em Khar-Dûn para liberar a oficina do Anão na Nave-Mãe.");
            speech.style.fontSize = 13;
            speech.style.color = new Color(0.88f, 0.93f, 0.98f);
            speech.style.whiteSpace = WhiteSpace.Normal;
            speechCol.Add(npcTitle);
            speechCol.Add(speech);
            introRow.Add(speechCol);

            if (present)
            {
                var talkBtn = new Button(() =>
                {
                    _dwarfTalkIndex = (_dwarfTalkIndex + 1) % DwarfLiveTalkLines.Length;
                    _activeDwarfSpeech = bitter
                        ? "Não espera desconto nenhum de mim. Se vira com o preço cheio mais o acréscimo!"
                        : DwarfLiveTalkLines[_dwarfTalkIndex];
                    OnTradeCompleted?.Invoke();
                    RebuildView();
                }) { text = "💬 CONVERSAR" };
                talkBtn.AddToClassList("pd-btn-secondary");
                talkBtn.style.height = 36;
                talkBtn.style.marginLeft = 10;
                talkBtn.style.flexShrink = 0;
                introRow.Add(talkBtn);
            }
            root.Add(introRow);

            // 2 Cards Grandes lado a lado
            var cardsRow = new VisualElement();
            cardsRow.style.flexDirection = FlexDirection.Row;
            cardsRow.style.justifyContent = Justify.SpaceAround;
            cardsRow.style.alignItems = Align.Center;
            cardsRow.style.flexGrow = 1;

            cardsRow.Add(BuildBigServiceCard(
                "1º · VENDA & COMPRA DE ITENS",
                "Loja Universal (Comprar · Vender 25% · Buy Back +5% · Busca, Filtros, Afinidade & Vender Sucata) · 0% Juros na Nave-Mãe",
                "Textures/UI/panels/card_npc_merchant_shop",
                new Color(0.98f, 0.85f, 0.36f),
                () => { _view = DwarfModalView.MerchantShop; RebuildView(); }));

            cardsRow.Add(BuildBigServiceCard(
                "2º · OFICINA DO FERREIRO (4 FUNÇÕES)",
                "Evoluir Armas (+0 → +11 · 6 Runas) · Gemas & Fusão 2→1 · Desmontar em Metais/Minerais · Reparar Casco da Nave-Mãe",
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
        // 1. SUB-MODAL DE LOJA UNIVERSAL (PADRÃO OFICIAL 3 COLUNAS · BUY BACK +5%)
        // =========================================================================
        private void BuildMerchantShopView(VisualElement root)
        {
            _merchantShopView = new UniversalNpcShopView(
                host: root,
                sessionProvider: () => _session,
                shopProvider: () => _session?.KoorDwarfMerchant,
                theme: UniversalShopThemeSpec.CreateMotherShipDwarf(),
                onCloseOrBack: () =>
                {
                    ClearTradeCarts();
                    _view = DwarfModalView.ChoiceHub;
                    RebuildView();
                },
                onTradeCompleted: () => OnTradeCompleted?.Invoke(),
                onStatusToast: (msg, ok) =>
                {
                    if (!string.IsNullOrEmpty(msg))
                        _feedback?.ShowToast(msg, ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.0f);
                });
        }

        // =========================================================================
        // 2. SUB-MODAL DO FERREIRO AAA (3 COLUNAS · ALTAR DE ENERGIA · GEMAS · DESMONTAR · REPARO)
        // =========================================================================
        private void BuildBlacksmithForgeView(VisualElement root)
        {
            // Faixa de Título Superior (limpa, sem corte, botões Voltar & Fechar à direita)
            var topBar = new VisualElement();
            topBar.style.flexDirection = FlexDirection.Row;
            topBar.style.justifyContent = Justify.SpaceBetween;
            topBar.style.alignItems = Align.Center;
            topBar.style.flexShrink = 0;
            topBar.style.minHeight = 40;
            topBar.style.paddingBottom = 8;
            topBar.style.marginBottom = 8;
            topBar.style.borderBottomWidth = 1.5f;
            topBar.style.borderBottomColor = new Color(0.76f, 0.64f, 0.36f, 0.65f);

            var titleWrap = new VisualElement();
            titleWrap.style.flexDirection = FlexDirection.Row;
            titleWrap.style.alignItems = Align.Center;
            titleWrap.style.flexShrink = 1;
            titleWrap.style.minWidth = 0;

            var titleMain = new Label("OFICINA DO FERREIRO");
            titleMain.style.fontSize = 18;
            titleMain.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleMain.style.color = new Color(0.98f, 0.90f, 0.66f);
            titleMain.style.marginRight = 10;
            titleWrap.Add(titleMain);

            var titleSub = new Label("— FORJA (+0→+11) · GEMAS · DESMONTAR");
            titleSub.style.fontSize = 12;
            titleSub.style.color = new Color(0.72f, 0.78f, 0.86f);
            titleWrap.Add(titleSub);
            topBar.Add(titleWrap);

            var rightBtns = new VisualElement();
            rightBtns.style.flexDirection = FlexDirection.Row;
            rightBtns.style.alignItems = Align.Center;
            rightBtns.style.flexShrink = 0;

            var guideBtn = new Button(() => { _showEnchantGlowGuidePopup = true; RebuildView(); })
            {
                text = "GUIA (+2→+11)"
            };
            guideBtn.AddToClassList("pd-tw-btn");
            guideBtn.AddToClassList("pd-tw-btn-cyan");
            guideBtn.style.height = 32;
            guideBtn.style.marginRight = 8;
            guideBtn.style.paddingLeft = 12; guideBtn.style.paddingRight = 12;
            guideBtn.style.fontSize = 11f;
            rightBtns.Add(guideBtn);

            var backBtn = new Button(() => { ClearTradeCarts(); _view = DwarfModalView.ChoiceHub; RebuildView(); }) { text = "← VOLTAR" };
            backBtn.AddToClassList("pd-tw-btn");
            backBtn.AddToClassList("pd-tw-btn-slate");
            backBtn.style.height = 32;
            backBtn.style.marginRight = 8;
            backBtn.style.paddingLeft = 13; backBtn.style.paddingRight = 13;
            backBtn.style.fontSize = 11f;
            rightBtns.Add(backBtn);

            var closeBtn = new Button(Close) { text = "FECHAR" };
            closeBtn.AddToClassList("pd-tw-btn");
            closeBtn.AddToClassList("pd-tw-btn-slate");
            closeBtn.style.height = 32;
            closeBtn.style.paddingLeft = 13; closeBtn.style.paddingRight = 13;
            closeBtn.style.fontSize = 11f;
            rightBtns.Add(closeBtn);

            topBar.Add(rightBtns);
            root.Add(topBar);

            // Barra 2: Abas de Função (esquerda) + Recursos do Jogador (direita, estilo print de referência)
            var navAndResRow = new VisualElement();
            navAndResRow.style.flexDirection = FlexDirection.Row;
            navAndResRow.style.justifyContent = Justify.SpaceBetween;
            navAndResRow.style.alignItems = Align.Center;
            navAndResRow.style.flexShrink = 0;
            navAndResRow.style.marginBottom = 10;

            var tabsBar = new VisualElement();
            tabsBar.style.flexDirection = FlexDirection.Row;
            tabsBar.style.alignItems = Align.Center;
            tabsBar.Add(BuildMiniTab("FORJA (+0→+11)", _forgeTab == BlacksmithSubTab.EnhanceWeapon, "Textures/UI/panels/icon_anvil_hammer_forge", () => { _forgeTab = BlacksmithSubTab.EnhanceWeapon; RebuildView(); }));
            tabsBar.Add(BuildMiniTab("GEMAS & RUNAS", _forgeTab == BlacksmithSubTab.GemWorkshop, "Textures/UI/panels/icon_rune_socket_slot", () => { _forgeTab = BlacksmithSubTab.GemWorkshop; RebuildView(); }));
            tabsBar.Add(BuildMiniTab("DESMONTAR", _forgeTab == BlacksmithSubTab.DismantleGear, "Textures/UI/panels/icon_tab_dismantle", () => { _forgeTab = BlacksmithSubTab.DismantleGear; RebuildView(); }));
            navAndResRow.Add(tabsBar);

            var resBar = new VisualElement();
            resBar.style.flexDirection = FlexDirection.Row;
            resBar.style.alignItems = Align.Center;
            resBar.style.flexShrink = 0;
            resBar.style.backgroundColor = new Color(0.052f, 0.072f, 0.115f, 1.0f);
            resBar.style.paddingLeft = 10; resBar.style.paddingRight = 6;
            resBar.style.paddingTop = 4; resBar.style.paddingBottom = 4;
            SetForgeBorder(resBar, 1.2f, new Color(0.38f, 0.50f, 0.64f, 0.85f), 5f);
            resBar.Add(BuildResourceBadge("Textures/UI/panels/loot_screen_04_icon_sovereign_coins", $"Soberanos: {(_session?.Inventory?.Gold ?? 0):N0}", new Color(0.98f, 0.85f, 0.36f)));
            resBar.Add(BuildResourceBadge("Textures/UI/panels/icon_resource_metal", $"Metais: {(_session?.ResourceMine?.Metals ?? 0):N0}", new Color(0.76f, 0.88f, 0.98f)));
            resBar.Add(BuildResourceBadge("Textures/UI/panels/icon_resource_mineral", $"Minerais: {(_session?.ResourceMine?.Minerals ?? 0):N0}", new Color(0.42f, 0.94f, 1.0f)));
            navAndResRow.Add(resBar);

            root.Add(navAndResRow);

            switch (_forgeTab)
            {
                case BlacksmithSubTab.DismantleGear:
                    BuildDismantleSubView(root);
                    break;
                case BlacksmithSubTab.GemWorkshop:
                    BuildGemWorkshopSubView(root);
                    break;
                default:
                    BuildEnhanceWeaponSubView(root);
                    break;
            }

            if (_showEnchantGlowGuidePopup)
                root.Add(BuildEnchantGlowGuideModalOverlay());

            if (_dismantleResultPopup != null)
                root.Add(BuildDismantleResultModalOverlay(_dismantleResultPopup));
        }

        private void UpdateDismantleModalVfx(float dt)
        {
            if (_dismantleFxTimer <= 0f) return;
            _dismantleFxTimer = Mathf.Max(0f, _dismantleFxTimer - Mathf.Max(0.001f, dt));
            float p = 1f - (_dismantleFxTimer / DismantleFxDuration); // 0 -> 1
            float easeOut = 1f - (1f - p) * (1f - p) * (1f - p);

            if (_dismantleModalCard != null)
            {
                float s = Mathf.Lerp(0.88f, 1.0f, easeOut);
                _dismantleModalCard.style.scale = new Scale(new Vector3(s, s, 1f));
            }
            if (_dismantleFlashOverlay != null)
            {
                float flashAlpha = Mathf.Clamp01(1f - p * 1.85f) * 0.65f;
                _dismantleFlashOverlay.style.opacity = flashAlpha;
            }
            for (int i = 0; i < _dismantleSparks.Count; i++)
            {
                var (spark, dir, speed) = _dismantleSparks[i];
                if (spark == null) continue;
                float travel = easeOut * speed;
                spark.style.translate = new Translate(dir.x * travel, dir.y * travel + p * p * 26f, 0f);
                spark.style.opacity = Mathf.Clamp01(1f - p * 1.15f);
            }
        }

        /// <summary>Modal rápido AAA com clarão/faíscas de forja exibindo o item desmontado e os recursos extraídos.</summary>
        private VisualElement BuildDismantleResultModalOverlay(DismantleResultPopupData data)
        {
            bool pt = GameSettingsManager.CurrentLanguage == PlanetDiscover.Core.GameLanguage.BR
                   || GameSettingsManager.CurrentLanguage == PlanetDiscover.Core.GameLanguage.PT;
            _dismantleSparks.Clear();

            var backdrop = new VisualElement { name = "dismantle_result_modal_backdrop" };
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0; backdrop.style.top = 0; backdrop.style.right = 0; backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = new Color(0.01f, 0.02f, 0.05f, 0.84f);
            backdrop.style.alignItems = Align.Center;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.RegisterCallback<MouseDownEvent>(evt =>
            {
                if (evt.target == backdrop)
                {
                    _dismantleResultPopup = null;
                    _dismantleFxTimer = 0f;
                    RebuildView();
                    evt.StopPropagation();
                }
            });

            var card = new VisualElement { name = "dismantle_result_modal_card" };
            card.style.width = 640;
            card.style.maxWidth = Length.Percent(92);
            card.style.paddingLeft = 26; card.style.paddingRight = 26;
            card.style.paddingTop = 22; card.style.paddingBottom = 22;
            card.style.backgroundColor = new Color(0.045f, 0.068f, 0.120f, 0.99f);
            card.style.borderTopWidth = 2.5f; card.style.borderBottomWidth = 2.5f;
            card.style.borderLeftWidth = 2f; card.style.borderRightWidth = 2f;
            card.style.borderTopColor = new Color(1.0f, 0.84f, 0.34f);
            card.style.borderBottomColor = new Color(0.98f, 0.56f, 0.22f);
            card.style.borderLeftColor = new Color(0.38f, 0.88f, 1.0f);
            card.style.borderRightColor = new Color(0.38f, 0.88f, 1.0f);
            card.style.borderTopLeftRadius = 14; card.style.borderTopRightRadius = 14;
            card.style.borderBottomLeftRadius = 14; card.style.borderBottomRightRadius = 14;
            card.style.flexDirection = FlexDirection.Column;
            card.style.overflow = Overflow.Visible;
            _dismantleModalCard = card;

            // Efeito visual: clarão dourado de forja + 12 faíscas radiais animadas
            var flashOverlay = new VisualElement { pickingMode = PickingMode.Ignore };
            flashOverlay.style.position = Position.Absolute;
            flashOverlay.style.left = 0; flashOverlay.style.top = 0; flashOverlay.style.right = 0; flashOverlay.style.bottom = 0;
            flashOverlay.style.backgroundColor = new Color(1.0f, 0.72f, 0.26f, 0.45f);
            flashOverlay.style.borderTopLeftRadius = 12; flashOverlay.style.borderTopRightRadius = 12;
            flashOverlay.style.borderBottomLeftRadius = 12; flashOverlay.style.borderBottomRightRadius = 12;
            flashOverlay.style.opacity = _dismantleFxTimer > 0f ? 0.65f : 0f;
            _dismantleFlashOverlay = flashOverlay;

            var sparkHost = new VisualElement { pickingMode = PickingMode.Ignore };
            sparkHost.style.position = Position.Absolute;
            sparkHost.style.left = Length.Percent(50);
            sparkHost.style.top = 92;
            for (int i = 0; i < 12; i++)
            {
                float ang = (i / 12f) * Mathf.PI * 2f + 0.22f;
                var sp = new VisualElement { pickingMode = PickingMode.Ignore };
                float sz = (i % 2 == 0) ? 9f : 6f;
                sp.style.position = Position.Absolute;
                sp.style.width = sz; sp.style.height = sz;
                sp.style.borderTopLeftRadius = sz * 0.5f; sp.style.borderTopRightRadius = sz * 0.5f;
                sp.style.borderBottomLeftRadius = sz * 0.5f; sp.style.borderBottomRightRadius = sz * 0.5f;
                sp.style.backgroundColor = (i % 3 == 0)
                    ? new Color(0.45f, 0.96f, 1.0f, 1f)
                    : new Color(1.0f, 0.76f, 0.24f, 1f);
                sp.style.opacity = _dismantleFxTimer > 0f ? 1f : 0f;
                sparkHost.Add(sp);
                _dismantleSparks.Add((sp, new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.65f - 0.25f), 110f + (i % 3) * 42f));
            }

            var title = new Label(pt ? "DESMONTAGEM CONCLUÍDA" : "DISMANTLE COMPLETE");
            title.style.fontSize = 20;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(1.0f, 0.88f, 0.42f);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 14;
            card.Add(title);

            // Caixa destacada com DESENHO GRANDE (112x112) do item desmontado + taxa paga
            var itemBox = new VisualElement();
            itemBox.style.flexDirection = FlexDirection.Row;
            itemBox.style.alignItems = Align.Center;
            itemBox.style.backgroundColor = new Color(0.068f, 0.098f, 0.168f, 0.96f);
            SetForgeBorder(itemBox, 1.5f, GetDismantleTierColor(data.Tier), 10f);
            itemBox.style.paddingLeft = 16; itemBox.style.paddingRight = 16;
            itemBox.style.paddingTop = 12; itemBox.style.paddingBottom = 12;
            itemBox.style.marginBottom = 16;

            var itemThumb = new VisualElement();
            itemThumb.style.width = 112; itemThumb.style.height = 112;
            itemThumb.style.marginRight = 18;
            itemThumb.style.flexShrink = 0;
            itemThumb.style.backgroundColor = new Color(0.03f, 0.045f, 0.085f, 1f);
            itemThumb.style.paddingLeft = 6; itemThumb.style.paddingRight = 6;
            itemThumb.style.paddingTop = 6; itemThumb.style.paddingBottom = 6;
            SetForgeBorder(itemThumb, 1.8f, GetDismantleTierColor(data.Tier), 10f);
            var itemTex = SplitCharacterModalPanel.ResolveItemIconTexture(data.ItemId);
            if (itemTex != null)
            {
                var itemImg = new Image { image = itemTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                itemImg.style.width = Length.Percent(100); itemImg.style.height = Length.Percent(100);
                itemThumb.Add(itemImg);
            }
            itemBox.Add(itemThumb);

            var itemTextCol = new VisualElement();
            itemTextCol.style.flexGrow = 1;
            itemTextCol.style.minWidth = 0;

            string displayItemName = !pt && !string.IsNullOrEmpty(data.ItemName)
                ? PlanetDiscover.Core.EnglishTextCatalog.Translate(data.ItemName)
                : data.ItemName;

            int qtyDone = Mathf.Max(1, data.DismantledQuantity);
            var dismantledTag = new Label(pt
                ? $"ITEM DESMONTADO  ·  TIER {data.Tier}  ·  ×{qtyDone}"
                : $"DISMANTLED ITEM  ·  TIER {data.Tier}  ·  ×{qtyDone}");
            dismantledTag.style.fontSize = 11f;
            dismantledTag.style.unityFontStyleAndWeight = FontStyle.Bold;
            dismantledTag.style.color = new Color(0.98f, 0.62f, 0.36f);
            dismantledTag.style.marginBottom = 4;
            itemTextCol.Add(dismantledTag);

            var itemNameLbl = new Label(displayItemName);
            itemNameLbl.style.fontSize = 17f;
            itemNameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            itemNameLbl.style.color = Color.white;
            itemNameLbl.style.whiteSpace = WhiteSpace.Normal;
            itemNameLbl.style.marginBottom = 8;
            itemTextCol.Add(itemNameLbl);

            var feeRow = new VisualElement();
            feeRow.style.flexDirection = FlexDirection.Row;
            feeRow.style.alignItems = Align.Center;
            var sovTex = Resources.Load<Texture2D>("Textures/UI/panels/loot_screen_04_icon_sovereign_coins");
            if (sovTex != null)
            {
                var sovImg = new Image { image = sovTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                sovImg.style.width = 22; sovImg.style.height = 22; sovImg.style.marginRight = 8;
                feeRow.Add(sovImg);
            }
            var feeLbl = new Label(pt
                ? $"Taxa paga: -{data.SovereignFee:N0} Soberanos  (Saldo: {data.NewSovereignsTotal:N0})"
                : $"Fee paid: -{data.SovereignFee:N0} Sovereigns  (Balance: {data.NewSovereignsTotal:N0})");
            feeLbl.style.fontSize = 13f;
            feeLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            feeLbl.style.color = new Color(0.98f, 0.84f, 0.42f);
            feeRow.Add(feeLbl);
            itemTextCol.Add(feeRow);

            itemBox.Add(itemTextCol);
            card.Add(itemBox);

            // Seção de recursos extraídos
            var gainedHeader = new Label(pt ? "RECURSOS EXTRAÍDOS" : "RESOURCES EXTRACTED");
            gainedHeader.style.fontSize = 12f;
            gainedHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
            gainedHeader.style.color = new Color(0.62f, 0.90f, 1.0f);
            gainedHeader.style.unityTextAlign = TextAnchor.MiddleCenter;
            gainedHeader.style.marginBottom = 10;
            card.Add(gainedHeader);

            var rewardsRow = new VisualElement();
            rewardsRow.style.flexDirection = FlexDirection.Row;
            rewardsRow.style.justifyContent = Justify.SpaceBetween;
            rewardsRow.style.marginBottom = 18;

            rewardsRow.Add(BuildDismantleRewardCard(
                "Textures/UI/panels/icon_resource_metal",
                $"+{data.MetalsYield:N0}",
                pt ? "Metais" : "Metals",
                $"Total: {data.NewMetalsTotal:N0}",
                new Color(0.80f, 0.92f, 1.0f),
                new Color(0.46f, 0.76f, 0.98f, 0.92f),
                marginRight: 12));

            rewardsRow.Add(BuildDismantleRewardCard(
                "Textures/UI/panels/icon_resource_mineral",
                $"+{data.MineralsYield:N0}",
                pt ? "Minerais" : "Minerals",
                $"Total: {data.NewMineralsTotal:N0}",
                new Color(0.36f, 0.96f, 1.0f),
                new Color(0.26f, 0.90f, 0.98f, 0.92f),
                marginRight: 0));

            card.Add(rewardsRow);

            var okBtn = new Button(() =>
            {
                _dismantleResultPopup = null;
                _dismantleFxTimer = 0f;
                RebuildView();
            })
            {
                text = pt ? "CONTINUAR (OK)" : "CONTINUE (OK)"
            };
            okBtn.name = "dismantle_result_ok_btn";
            okBtn.AddToClassList("pd-tw-btn");
            okBtn.AddToClassList("pd-tw-btn-gold");
            okBtn.style.height = 44;
            okBtn.style.minWidth = 240;
            okBtn.style.alignSelf = Align.Center;
            okBtn.style.fontSize = 14.5f;
            card.Add(okBtn);

            card.Add(flashOverlay);
            card.Add(sparkHost);
            backdrop.Add(card);
            return backdrop;
        }

        private static VisualElement BuildDismantleRewardCard(string iconPath, string amountText, string labelText, string totalText, Color valueColor, Color borderColor, float marginRight)
        {
            var box = new VisualElement();
            box.style.flexGrow = 1;
            box.style.flexBasis = 0;
            box.style.marginRight = marginRight;
            box.style.paddingLeft = 16; box.style.paddingRight = 16;
            box.style.paddingTop = 14; box.style.paddingBottom = 14;
            box.style.backgroundColor = new Color(0.062f, 0.098f, 0.165f, 0.98f);
            SetForgeBorder(box, 1.8f, borderColor, 10f);
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.Center;

            var tex = Resources.Load<Texture2D>(iconPath);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.style.width = 52; img.style.height = 52; img.style.marginRight = 14;
                box.Add(img);
            }

            var col = new VisualElement();
            col.style.flexDirection = FlexDirection.Column;

            var amtLbl = new Label(amountText);
            amtLbl.style.fontSize = 26;
            amtLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            amtLbl.style.color = valueColor;
            col.Add(amtLbl);

            var nameLbl = new Label(labelText);
            nameLbl.style.fontSize = 14;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = Color.white;
            col.Add(nameLbl);

            var totLbl = new Label(totalText);
            totLbl.style.fontSize = 11.5f;
            totLbl.style.color = new Color(0.68f, 0.80f, 0.90f);
            col.Add(totLbl);

            box.Add(col);
            return box;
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

            var title = new Label("SEGREDO DO FERREIRO — EVOLUÇÃO VISUAL DA LÂMINA (+2 → +11)");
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
                var fallbackLbl = new Label("ARTE DO FERREIRO (Aguardando: Resources/Textures/UI/panels/guide_blacksmith_enchant_glow.png)\nVeja abaixo os 4 estágios visuais da lâmina:");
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
            stagesRow.Add(BuildGlowStageBadge("+8 → +11", "DIVINA SUPREMA", "Brilho máximo + Anel Rúnico + Partículas!", new Color(1.00f, 0.82f, 0.28f)));
            card.Add(stagesRow);

            var okBtn = new Button(() => CloseEnchantGlowGuide(markAsSeen: true))
            {
                text = "ENTENDI — VAMOS FORJAR!"
            };
            okBtn.AddToClassList("pd-tw-btn");
            okBtn.AddToClassList("pd-tw-btn-gold");
            okBtn.style.height = 42;
            okBtn.style.fontSize = 14;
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
            var hero = _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            var candidateIds = CollectPlayerWeaponIds();
            if (string.IsNullOrEmpty(_selectedForgeWeaponId) || !candidateIds.Exists(id => string.Equals(id, _selectedForgeWeaponId, StringComparison.OrdinalIgnoreCase)))
            {
                if (hero != null && !string.IsNullOrEmpty(hero.EquippedWeaponId))
                    _selectedForgeWeaponId = hero.EquippedWeaponId;
                else if (candidateIds.Count > 0)
                    _selectedForgeWeaponId = candidateIds[0];
            }

            var targetDef = !string.IsNullOrEmpty(_selectedForgeWeaponId) ? ItemCatalog.Get(_selectedForgeWeaponId) : null;
            var rec = !string.IsNullOrEmpty(_selectedForgeWeaponId) ? _session?.WeaponEnchants?.GetOrCreate(_selectedForgeWeaponId) : null;
            int curLv = rec != null ? rec.EnhanceLevel : 0;
            var cost = !string.IsNullOrEmpty(_selectedForgeWeaponId) ? BlacksmithEnchantAndDismantleSystem.GetUpgradeCost(_selectedForgeWeaponId, curLv) : null;
            int unlockedRunes = BlacksmithEnchantAndDismantleSystem.GetUnlockedRuneSlotsForEnhanceLevel(curLv);
            int reqTier = targetDef != null ? Math.Max(1, (int)targetDef.RarityTier) : 1;
            int xpEach = BlacksmithEnchantAndDismantleSystem.GetSacrificeXpForTier(reqTier);

            // Coleta fodders elegíveis (mesma Tier na bolsa)
            var fodderIds = new List<string>();
            if (_session?.Inventory?.GridPlacements != null && targetDef != null)
            {
                var seenFod = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in _session.Inventory.GridPlacements)
                {
                    if (p == null || string.IsNullOrEmpty(p.ItemId) || !seenFod.Add(p.ItemId)) continue;
                    var def = ItemCatalog.Get(p.ItemId);
                    if (def == null || (def.EquipSlot != EquipmentSlot.Weapon && def.EquipSlot != EquipmentSlot.Shield)) continue;
                    if ((int)def.RarityTier != reqTier) continue;
                    if (_session.Inventory.GetCount(p.ItemId) <= 0) continue;
                    fodderIds.Add(p.ItemId);
                }
            }
            if (fodderIds.Count == 0)
                _selectedFodderWeaponId = "";
            else if (string.IsNullOrEmpty(_selectedFodderWeaponId) || !fodderIds.Exists(id => string.Equals(id, _selectedFodderWeaponId, StringComparison.OrdinalIgnoreCase)))
                _selectedFodderWeaponId = fodderIds[0];

            // Layout 3 Colunas fiel ao Print AAA (Esquerda: Inventário + Detalhes/Preview | Centro: Altar de Energia c/ nosso asset | Direita: Fodder & Recursos + Sacrificar)
            var columns = new VisualElement();
            columns.style.flexDirection = FlexDirection.Row;
            columns.style.flexGrow = 1;
            columns.style.flexShrink = 1;
            columns.style.minHeight = 0;

            var cardBorderCol = new Color(0.34f, 0.52f, 0.68f, 0.88f);
            var cardBgCol = new Color(0.048f, 0.064f, 0.102f, 1.0f);
            var cyanAccent = new Color(0.34f, 0.88f, 1.0f);
            var goldAccent = new Color(0.98f, 0.85f, 0.36f);

            // =========================================================================
            // COLUNA 1 (ESQUERDA — 27%, compacta): INVENTÁRIO DO JOGADOR + DETALHES & PREVIEW (+2..+11)
            // =========================================================================
            var leftCol = new VisualElement();
            leftCol.style.width = Length.Percent(27);
            leftCol.style.minWidth = 260;
            leftCol.style.maxWidth = 390;
            leftCol.style.flexShrink = 0;
            leftCol.style.minHeight = 0;
            leftCol.style.flexDirection = FlexDirection.Column;
            leftCol.style.marginRight = 12;

            // Card Superior: INVENTÁRIO DO JOGADOR (grade limpa de slots quadrados #000000)
            var invCard = new VisualElement();
            invCard.style.flexGrow = 1;
            invCard.style.flexShrink = 1;
            invCard.style.minHeight = 0;
            invCard.style.backgroundColor = cardBgCol;
            invCard.style.paddingLeft = 10; invCard.style.paddingRight = 10;
            invCard.style.paddingTop = 8; invCard.style.paddingBottom = 10;
            SetForgeBorder(invCard, 1.4f, cardBorderCol, 6f);

            var invHdr = new Label("INVENTÁRIO DO JOGADOR");
            invHdr.style.flexShrink = 0;
            invHdr.style.fontSize = 12.5f;
            invHdr.style.unityFontStyleAndWeight = FontStyle.Bold;
            invHdr.style.color = new Color(0.92f, 0.94f, 0.98f);
            invHdr.style.unityTextAlign = TextAnchor.MiddleCenter;
            invHdr.style.marginBottom = 8;
            invCard.Add(invHdr);

            var invScroll = new ScrollView(ScrollViewMode.Vertical);
            invScroll.style.flexGrow = 1;
            invScroll.style.flexShrink = 1;
            invScroll.style.minHeight = 0;
            invScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;

            var gridWrap = new VisualElement();
            gridWrap.style.flexDirection = FlexDirection.Row;
            gridWrap.style.flexWrap = Wrap.Wrap;
            gridWrap.style.justifyContent = Justify.FlexStart;

            int minGridSlots = Math.Max(20, candidateIds.Count);
            for (int i = 0; i < minGridSlots; i++)
            {
                string wId = i < candidateIds.Count ? candidateIds[i] : null;
                bool isSel = !string.IsNullOrEmpty(wId) && string.Equals(wId, _selectedForgeWeaponId, StringComparison.OrdinalIgnoreCase);
                bool isEquipped = !string.IsNullOrEmpty(wId) && hero != null && string.Equals(wId, hero.EquippedWeaponId, StringComparison.OrdinalIgnoreCase);
                int lv = !string.IsNullOrEmpty(wId) ? (_session?.WeaponEnchants?.GetEnhanceLevel(wId) ?? 0) : 0;

                var slot = new VisualElement();
                slot.style.width = 74;
                slot.style.height = 74;
                slot.style.marginRight = 6;
                slot.style.marginBottom = 6;
                slot.style.backgroundColor = !string.IsNullOrEmpty(wId) ? Color.black : new Color(0.032f, 0.044f, 0.074f, 1.0f);
                slot.style.alignItems = Align.Center;
                slot.style.justifyContent = Justify.Center;
                slot.style.position = Position.Relative;
                slot.style.overflow = Overflow.Hidden;
                slot.style.paddingLeft = 4; slot.style.paddingRight = 4;
                slot.style.paddingTop = 4; slot.style.paddingBottom = 4;
                SetForgeBorder(slot, isSel ? 2.4f : 1.2f, isSel ? cyanAccent : new Color(0.24f, 0.34f, 0.46f, 0.85f), 6f);

                if (!string.IsNullOrEmpty(wId))
                {
                    var wTex = SplitCharacterModalPanel.ResolveItemIconTexture(wId);
                    if (wTex != null)
                    {
                        var img = new Image { image = wTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                        img.style.width = Length.Percent(100);
                        img.style.height = Length.Percent(100);
                        slot.Add(img);
                    }
                    if (lv > 0)
                    {
                        var lvTag = new Label($"+{lv}");
                        lvTag.pickingMode = PickingMode.Ignore;
                        lvTag.style.position = Position.Absolute;
                        lvTag.style.right = 2; lvTag.style.bottom = 1;
                        lvTag.style.fontSize = 9.5f;
                        lvTag.style.unityFontStyleAndWeight = FontStyle.Bold;
                        lvTag.style.color = goldAccent;
                        lvTag.style.backgroundColor = new Color(0f, 0f, 0f, 0.75f);
                        lvTag.style.paddingLeft = 3; lvTag.style.paddingRight = 3;
                        slot.Add(lvTag);
                    }
                    if (isEquipped)
                    {
                        var eqTag = new Label("EQ");
                        eqTag.pickingMode = PickingMode.Ignore;
                        eqTag.style.position = Position.Absolute;
                        eqTag.style.left = 2; eqTag.style.top = 1;
                        eqTag.style.fontSize = 8.5f;
                        eqTag.style.unityFontStyleAndWeight = FontStyle.Bold;
                        eqTag.style.color = cyanAccent;
                        eqTag.style.backgroundColor = new Color(0f, 0f, 0f, 0.78f);
                        eqTag.style.paddingLeft = 2; eqTag.style.paddingRight = 2;
                        slot.Add(eqTag);
                    }
                    string capturedId = wId;
                    slot.RegisterCallback<ClickEvent>(_ =>
                    {
                        _selectedForgeWeaponId = capturedId;
                        _forgeStatusMessage = "";
                        _forgeStatusWeaponId = "";
                        RebuildView();
                    });
                }
                gridWrap.Add(slot);
            }
            invScroll.Add(gridWrap);
            invCard.Add(invScroll);
            leftCol.Add(invCard);

            // Card Inferior Esquerdo: Status da Arma Selecionada + Preview (+2 → +4 → +6 → +8 → +10 → +11)
            var detailCard = new VisualElement();
            detailCard.style.flexShrink = 0;
            detailCard.style.marginTop = 8;
            detailCard.style.backgroundColor = cardBgCol;
            detailCard.style.paddingLeft = 10; detailCard.style.paddingRight = 10;
            detailCard.style.paddingTop = 10; detailCard.style.paddingBottom = 10;
            SetForgeBorder(detailCard, 1.4f, cardBorderCol, 6f);

            var detTop = new VisualElement();
            detTop.style.flexDirection = FlexDirection.Row;
            detTop.style.alignItems = Align.Center;
            detTop.style.marginBottom = 8;

            var selThumb = new VisualElement();
            selThumb.style.width = 84; selThumb.style.height = 84;
            selThumb.style.flexShrink = 0;
            selThumb.style.marginRight = 10;
            selThumb.style.backgroundColor = Color.black;
            selThumb.style.alignItems = Align.Center;
            selThumb.style.justifyContent = Justify.Center;
            selThumb.style.paddingLeft = 4; selThumb.style.paddingRight = 4;
            selThumb.style.paddingTop = 4; selThumb.style.paddingBottom = 4;
            SetForgeBorder(selThumb, 2.0f, cyanAccent, 6f);
            if (!string.IsNullOrEmpty(_selectedForgeWeaponId))
            {
                var stex = SplitCharacterModalPanel.ResolveItemIconTexture(_selectedForgeWeaponId);
                if (stex != null)
                {
                    var img = new Image { image = stex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    img.style.width = Length.Percent(100); img.style.height = Length.Percent(100);
                    selThumb.Add(img);
                }
            }
            detTop.Add(selThumb);

            var detMeta = new VisualElement();
            detMeta.style.flexGrow = 1; detMeta.style.minWidth = 0;
            var detName = new Label(targetDef != null ? $"{targetDef.Name}  +{curLv}" : "Selecione uma arma");
            detName.style.fontSize = 13.5f;
            detName.style.unityFontStyleAndWeight = FontStyle.Bold;
            detName.style.color = new Color(0.56f, 0.92f, 1.0f);
            detName.style.whiteSpace = WhiteSpace.Normal;
            detMeta.Add(detName);

            float curMult = BlacksmithEnchantAndDismantleSystem.GetDamageBonusMultiplier(curLv);
            float nextMult = BlacksmithEnchantAndDismantleSystem.GetDamageBonusMultiplier(Math.Min(11, curLv + 1));
            var statGrid = new VisualElement();
            statGrid.style.flexDirection = FlexDirection.Row;
            statGrid.style.justifyContent = Justify.SpaceBetween;
            statGrid.style.marginTop = 4;

            var statColL = new VisualElement();
            statColL.style.flexGrow = 1;
            statColL.Add(MakeForgeStatLine($"ATQ: +{(targetDef?.BonusAtk ?? 0)}", new Color(0.92f, 0.94f, 0.98f)));
            statColL.Add(MakeForgeStatLine($"MAG: +{(targetDef?.BonusMag ?? 0)}", new Color(0.92f, 0.94f, 0.98f)));
            statColL.Add(MakeForgeStatLine($"Dano: ×{curMult:0.00} → ×{nextMult:0.00}", new Color(0.42f, 0.96f, 0.72f)));

            var statColR = new VisualElement();
            statColR.style.flexGrow = 1;
            statColR.Add(MakeForgeStatLine($"DEF: +{(targetDef?.BonusDef ?? 0)}", new Color(0.84f, 0.88f, 0.94f)));
            statColR.Add(MakeForgeStatLine($"Tier: T{reqTier}", goldAccent));
            statColR.Add(MakeForgeStatLine($"Runas: {unlockedRunes}/6", cyanAccent));

            statGrid.Add(statColL);
            statGrid.Add(statColR);
            detMeta.Add(statGrid);
            detTop.Add(detMeta);
            detailCard.Add(detTop);

            // Faixa Preview (+2 -> +4 -> +6 -> +8 -> +10 -> +11) igual ao print de referência
            var prevTitle = new Label("Preview · Marcos de Brilho & Runas");
            prevTitle.style.fontSize = 10f;
            prevTitle.style.color = new Color(0.76f, 0.82f, 0.90f);
            prevTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            prevTitle.style.marginBottom = 5;
            detailCard.Add(prevTitle);

            var previewRow = new VisualElement();
            previewRow.style.flexDirection = FlexDirection.Row;
            previewRow.style.alignItems = Align.Center;
            previewRow.style.justifyContent = Justify.SpaceBetween;
            var runeTex = Resources.Load<Texture2D>("Textures/UI/panels/icon_rune_socket_slot");
            var wpnPreviewTex = !string.IsNullOrEmpty(_selectedForgeWeaponId) ? SplitCharacterModalPanel.ResolveItemIconTexture(_selectedForgeWeaponId) : null;
            int[] milestones = { 2, 4, 6, 8, 10, 11 };
            for (int i = 0; i < 6; i++)
            {
                bool open = i < unlockedRunes;
                var mBox = new VisualElement();
                mBox.style.flexGrow = 1;
                mBox.style.height = 62;
                mBox.style.backgroundColor = open ? new Color(0.08f, 0.18f, 0.24f, 1.0f) : new Color(0.030f, 0.042f, 0.072f, 1.0f);
                mBox.style.alignItems = Align.Center;
                mBox.style.justifyContent = Justify.Center;
                SetForgeBorder(mBox, open ? 1.5f : 1f, open ? GetEnhanceStageAuraColor(milestones[i]) : new Color(0.24f, 0.34f, 0.46f, 0.75f), 5f);

                var pTex = wpnPreviewTex ?? runeTex;
                if (pTex != null)
                {
                    var img = new Image { image = pTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    img.style.width = 36; img.style.height = 36;
                    img.style.opacity = open ? 1.0f : 0.50f;
                    mBox.Add(img);
                }
                var mLbl = new Label($"+{milestones[i]}");
                mLbl.style.fontSize = 10.5f;
                mLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                mLbl.style.color = open ? GetEnhanceStageAuraColor(milestones[i]) : new Color(0.62f, 0.68f, 0.76f);
                mBox.Add(mLbl);
                previewRow.Add(mBox);

                if (i < 5)
                {
                    var arr = new Label("▸");
                    arr.style.fontSize = 9;
                    arr.style.color = new Color(0.45f, 0.56f, 0.68f);
                    arr.style.marginLeft = 2; arr.style.marginRight = 2;
                    previewRow.Add(arr);
                }
            }
            detailCard.Add(previewRow);
            leftCol.Add(detailCard);
            columns.Add(leftCol);

            // =========================================================================
            // COLUNA 2 (CENTRO — ~49% larga e centralizada): ALTAR DE ENERGIA COM ANEL CENTRALIZADO!
            // =========================================================================
            var centerCol = new VisualElement();
            centerCol.style.flexGrow = 1;
            centerCol.style.flexShrink = 1;
            centerCol.style.minWidth = 380;
            centerCol.style.minHeight = 0;
            centerCol.style.flexDirection = FlexDirection.Column;
            centerCol.style.marginRight = 12;

            // Topo: Card ALTAR DE ENERGIA + Barra de XP + Taxa de Sucesso
            var altarHeaderCard = new VisualElement();
            altarHeaderCard.style.flexShrink = 0;
            altarHeaderCard.style.backgroundColor = cardBgCol;
            altarHeaderCard.style.paddingLeft = 12; altarHeaderCard.style.paddingRight = 12;
            altarHeaderCard.style.paddingTop = 8; altarHeaderCard.style.paddingBottom = 8;
            altarHeaderCard.style.marginBottom = 8;
            altarHeaderCard.style.alignItems = Align.Stretch;
            SetForgeBorder(altarHeaderCard, 1.4f, cardBorderCol, 6f);

            var altarTitle = new Label("ALTAR DE ENERGIA");
            altarTitle.style.fontSize = 14f;
            altarTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            altarTitle.style.color = new Color(0.96f, 0.94f, 0.88f);
            altarTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            altarTitle.style.marginBottom = 6;
            altarHeaderCard.Add(altarTitle);

            int curXp = rec != null ? rec.CurrentXp : 0;
            int reqXp = cost != null ? cost.XpRequired : 0;
            float xpFillPct = (cost != null && reqXp > 0) ? Mathf.Clamp01((float)curXp / reqXp) * 100f : 100f;

            var xpBarWrap = new VisualElement();
            xpBarWrap.style.height = 24;
            xpBarWrap.style.backgroundColor = new Color(0.03f, 0.05f, 0.09f, 0.96f);
            xpBarWrap.style.position = Position.Relative;
            xpBarWrap.style.overflow = Overflow.Hidden;
            xpBarWrap.style.justifyContent = Justify.Center;
            xpBarWrap.style.alignItems = Align.Center;
            SetForgeBorder(xpBarWrap, 1.2f, new Color(0.32f, 0.62f, 0.78f, 0.75f), 4f);

            var xpFill = new VisualElement { pickingMode = PickingMode.Ignore };
            xpFill.style.position = Position.Absolute;
            xpFill.style.left = 0; xpFill.style.top = 0; xpFill.style.bottom = 0;
            xpFill.style.width = Length.Percent(xpFillPct);
            xpFill.style.backgroundColor = xpFillPct >= 99.9f
                ? new Color(0.18f, 0.72f, 0.44f, 0.88f)
                : new Color(0.16f, 0.56f, 0.78f, 0.82f);
            xpBarWrap.Add(xpFill);

            string xpSummary = cost != null
                ? $"{curXp:N0} / {reqXp:N0} XP  ·  Sucesso: {cost.SuccessChance * 100f:0.#}%{(cost.RegressionChance > 0f ? $" (Risco → +{cost.RegressionTargetLevel})" : "")}"
                : "NÍVEL MÁXIMO (+11 DIVINO)";
            var xpLbl = new Label(xpSummary);
            xpLbl.pickingMode = PickingMode.Ignore;
            xpLbl.style.fontSize = 11.5f;
            xpLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            xpLbl.style.color = new Color(0.94f, 0.98f, 1.0f);
            xpBarWrap.Add(xpLbl);
            altarHeaderCard.Add(xpBarWrap);
            centerCol.Add(altarHeaderCard);

            // Palco Central do Altar: recorte simétrico de `bg_blacksmith_forge_modal` (centralizando exatamente o Anel Dourado!)
            var altarStage = new VisualElement();
            altarStage.name = "BlacksmithEnergyAltarStage";
            altarStage.style.flexGrow = 1;
            altarStage.style.flexShrink = 1;
            altarStage.style.minHeight = 220;
            altarStage.style.backgroundColor = new Color(0.024f, 0.034f, 0.056f, 1.0f);
            altarStage.style.position = Position.Relative;
            altarStage.style.alignItems = Align.Center;
            altarStage.style.justifyContent = Justify.Center;
            altarStage.style.overflow = Overflow.Hidden;
            Color stageAuraColor = GetEnhanceStageAuraColor(curLv);
            SetForgeBorder(altarStage, 2.0f, new Color(stageAuraColor.r, stageAuraColor.g, stageAuraColor.b, 0.88f), 8f);

            var altarAssetTex = Resources.Load<Texture2D>(ForgeEnergyAltarAssetResourcePath);
            if (altarAssetTex != null)
            {
                // Recorta exatamente a área simétrica do Altar de Energia (0.024..0.636 X, 0.05..0.95 Y),
                // removendo o painel vazio à direita da arte para que o Anel Dourado fique 100% centralizado!
                var altarBg = new Image
                {
                    image = altarAssetTex,
                    sourceRect = new Rect(
                        altarAssetTex.width * 0.024f,
                        altarAssetTex.height * 0.05f,
                        altarAssetTex.width * 0.612f,
                        altarAssetTex.height * 0.90f),
                    scaleMode = ScaleMode.ScaleAndCrop,
                    pickingMode = PickingMode.Ignore
                };
                altarBg.style.position = Position.Absolute;
                altarBg.style.left = 0; altarBg.style.right = 0;
                altarBg.style.top = 0; altarBg.style.bottom = 0;
                altarStage.Add(altarBg);
            }

            // Camada de vídeo do evento de encantamento (fica atrás da espada e substitui o fundo estático ao forjar)
            var altarVideoImg = new Image
            {
                image = _forgeEnchantVideoRt,
                scaleMode = ScaleMode.ScaleAndCrop,
                pickingMode = PickingMode.Ignore
            };
            altarVideoImg.name = "BlacksmithEnchantVideoLayer";
            altarVideoImg.style.position = Position.Absolute;
            altarVideoImg.style.left = 0; altarVideoImg.style.right = 0;
            altarVideoImg.style.top = 0; altarVideoImg.style.bottom = 0;
            altarVideoImg.style.display = (_isForgeEnchantVideoPlaying && _forgeEnchantVideoPlayer != null && _forgeEnchantVideoPlayer.isPlaying)
                ? DisplayStyle.Flex
                : DisplayStyle.None;
            altarStage.Add(altarVideoImg);
            _forgeEnchantVideoImage = altarVideoImg;

            // Vitrine central ampliada (260x260) centralizada exatamente no centro geométrico do Anel Dourado (50% X, 42.5% Y)!
            const float focalDiameter = 260f;
            var weaponFocalBox = new VisualElement { pickingMode = PickingMode.Ignore };
            weaponFocalBox.name = "BlacksmithWeaponFocalCircle";
            weaponFocalBox.style.position = Position.Absolute;
            weaponFocalBox.style.left = Length.Percent(50);
            weaponFocalBox.style.top = Length.Percent(42.5f);
            weaponFocalBox.style.marginLeft = -focalDiameter * 0.5f;
            weaponFocalBox.style.marginTop = -focalDiameter * 0.5f;
            weaponFocalBox.style.width = focalDiameter;
            weaponFocalBox.style.height = focalDiameter;
            weaponFocalBox.style.backgroundColor = new Color(0.012f, 0.018f, 0.034f, 0.62f);
            weaponFocalBox.style.alignItems = Align.Center;
            weaponFocalBox.style.justifyContent = Justify.Center;
            weaponFocalBox.style.paddingLeft = 14; weaponFocalBox.style.paddingRight = 14;
            weaponFocalBox.style.paddingTop = 14; weaponFocalBox.style.paddingBottom = 14;
            SetForgeBorder(weaponFocalBox, 2.4f, new Color(stageAuraColor.r, stageAuraColor.g, stageAuraColor.b, 0.90f), focalDiameter * 0.5f);

            if (wpnPreviewTex != null)
            {
                var wImg = new Image { image = wpnPreviewTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                wImg.style.width = Length.Percent(100);
                wImg.style.height = Length.Percent(100);
                weaponFocalBox.Add(wImg);
            }
            altarStage.Add(weaponFocalBox);

            // Placa flutuante sob o Anel no Altar
            var altarBadge = new Label(targetDef != null ? $"{targetDef.Name}  (+{curLv} · Tier {reqTier})" : "Selecione uma Arma à Esquerda");
            altarBadge.pickingMode = PickingMode.Ignore;
            altarBadge.style.position = Position.Absolute;
            altarBadge.style.bottom = 14;
            altarBadge.style.paddingLeft = 16; altarBadge.style.paddingRight = 16;
            altarBadge.style.paddingTop = 6; altarBadge.style.paddingBottom = 6;
            altarBadge.style.backgroundColor = new Color(0.030f, 0.044f, 0.078f, 1.0f);
            altarBadge.style.fontSize = 13.5f;
            altarBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            altarBadge.style.color = stageAuraColor;
            SetForgeBorder(altarBadge, 1.4f, new Color(stageAuraColor.r, stageAuraColor.g, stageAuraColor.b, 0.88f), 6f);
            altarStage.Add(altarBadge);

            centerCol.Add(altarStage);

            // Banner inline de feedback imediato da Forja (sempre visível dentro do modal, independente do toast)
            if (!string.IsNullOrEmpty(_forgeStatusMessage) &&
                (string.IsNullOrEmpty(_forgeStatusWeaponId) || string.Equals(_forgeStatusWeaponId, _selectedForgeWeaponId, StringComparison.OrdinalIgnoreCase)))
            {
                var statusBanner = new VisualElement { name = "forge_status_banner", pickingMode = PickingMode.Ignore };
                statusBanner.style.flexShrink = 0;
                statusBanner.style.marginTop = 8;
                statusBanner.style.paddingLeft = 12; statusBanner.style.paddingRight = 12;
                statusBanner.style.paddingTop = 6; statusBanner.style.paddingBottom = 6;
                statusBanner.style.backgroundColor = _forgeStatusIsSuccess
                    ? new Color(0.06f, 0.24f, 0.16f, 0.96f)
                    : new Color(0.28f, 0.10f, 0.12f, 0.96f);
                SetForgeBorder(statusBanner, 1.2f, _forgeStatusIsSuccess
                    ? new Color(0.32f, 0.88f, 0.62f, 0.85f)
                    : new Color(0.96f, 0.44f, 0.44f, 0.85f), 7f);

                var statusLbl = new Label(_forgeStatusMessage) { pickingMode = PickingMode.Ignore };
                statusLbl.style.fontSize = 11.5f;
                statusLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                statusLbl.style.color = _forgeStatusIsSuccess
                    ? new Color(0.74f, 0.98f, 0.86f)
                    : new Color(1.0f, 0.86f, 0.86f);
                statusLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                statusLbl.style.whiteSpace = WhiteSpace.Normal;
                statusBanner.Add(statusLbl);
                centerCol.Add(statusBanner);
            }

            // Botão Principal Inferior do Centro: FORJAR UPGRADE (+N) — Button real com estilo Tailwind suave/sutil
            long curSov = _session?.Inventory?.Gold ?? 0;
            int curMet = _session?.ResourceMine?.Metals ?? 0;
            int curMin = _session?.ResourceMine?.Minerals ?? 0;
            bool hasReqXp = cost != null && curXp >= cost.XpRequired;
            bool hasReqSov = cost != null && curSov >= cost.SovereignCost;
            bool hasReqMet = cost != null && curMet >= cost.MetalCost;
            bool hasReqMin = cost != null && curMin >= cost.MineralCost;
            bool canForgeNow = cost != null && hasReqXp && hasReqSov && hasReqMet && hasReqMin;

            string missingHint = "";
            if (cost != null && !canForgeNow)
            {
                var missing = new List<string>(4);
                if (!hasReqXp) missing.Add($"XP ({curXp:N0}/{cost.XpRequired:N0})");
                if (!hasReqSov) missing.Add("Soberanos");
                if (!hasReqMet) missing.Add("Metais");
                if (!hasReqMin) missing.Add("Minerais");
                missingHint = "  |  Falta: " + string.Join(", ", missing);
            }

            var forgeCta = new Button(() => ExecuteForgeEnhance()) { name = "btn_forge_upgrade" };
            forgeCta.AddToClassList("pd-tw-btn");
            forgeCta.AddToClassList(canForgeNow ? "pd-tw-btn-forge" : "pd-tw-btn-forge-locked");
            forgeCta.style.flexShrink = 0;
            forgeCta.style.height = 60;
            forgeCta.style.marginTop = 8;
            forgeCta.style.flexDirection = FlexDirection.Column;
            forgeCta.style.alignItems = Align.Center;
            forgeCta.style.justifyContent = Justify.Center;
            forgeCta.SetEnabled(cost != null);

            var forgeCtaTitle = new Label(cost != null ? $"FORJAR UPGRADE (+{cost.TargetLevel})" : "ARMA NO NÍVEL MÁXIMO (+11)");
            forgeCtaTitle.pickingMode = PickingMode.Ignore;
            forgeCtaTitle.style.fontSize = 14.5f;
            forgeCtaTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            forgeCtaTitle.style.color = canForgeNow ? new Color(1.0f, 0.96f, 0.84f) : new Color(0.88f, 0.84f, 0.74f);
            forgeCta.Add(forgeCtaTitle);

            var forgeCtaSub = new Label(cost != null
                ? $"{cost.SovereignCost:N0} Soberanos · {cost.MetalCost:N0} Metais · {cost.MineralCost:N0} Minerais{missingHint}"
                : "Todos os 6 slots de Runa liberados!");
            forgeCtaSub.pickingMode = PickingMode.Ignore;
            forgeCtaSub.style.fontSize = 11f;
            forgeCtaSub.style.color = canForgeNow ? new Color(0.95f, 0.88f, 0.66f) : new Color(0.98f, 0.68f, 0.60f);
            forgeCta.Add(forgeCtaSub);

            centerCol.Add(forgeCta);
            columns.Add(centerCol);

            // =========================================================================
            // COLUNA 3 (DIREITA — 24%, compacta): FODDER & RECURSOS + BOTÃO VERMELHO SACRIFICAR (+XP)
            // =========================================================================
            var rightCol = new VisualElement();
            rightCol.style.width = Length.Percent(24);
            rightCol.style.minWidth = 240;
            rightCol.style.maxWidth = 350;
            rightCol.style.flexShrink = 0;
            rightCol.style.minHeight = 0;
            rightCol.style.flexDirection = FlexDirection.Column;

            var fodderCard = new VisualElement();
            fodderCard.style.flexGrow = 1;
            fodderCard.style.flexShrink = 1;
            fodderCard.style.minHeight = 0;
            fodderCard.style.backgroundColor = cardBgCol;
            fodderCard.style.paddingLeft = 10; fodderCard.style.paddingRight = 10;
            fodderCard.style.paddingTop = 8; fodderCard.style.paddingBottom = 10;
            SetForgeBorder(fodderCard, 1.4f, cardBorderCol, 6f);

            var fodHdr = new Label($"FODDER & RECURSOS (TIER {reqTier})");
            fodHdr.style.flexShrink = 0;
            fodHdr.style.fontSize = 12.5f;
            fodHdr.style.unityFontStyleAndWeight = FontStyle.Bold;
            fodHdr.style.color = new Color(0.92f, 0.94f, 0.98f);
            fodHdr.style.unityTextAlign = TextAnchor.MiddleCenter;
            fodHdr.style.marginBottom = 8;
            fodderCard.Add(fodHdr);

            var fodScroll = new ScrollView(ScrollViewMode.Vertical);
            fodScroll.style.flexGrow = 1;
            fodScroll.style.flexShrink = 1;
            fodScroll.style.minHeight = 0;
            fodScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;

            if (fodderIds.Count > 0)
            {
                foreach (string fid in fodderIds)
                {
                    var fDef = ItemCatalog.Get(fid);
                    int qty = _session.Inventory.GetCount(fid);
                    bool selFod = string.Equals(fid, _selectedFodderWeaponId, StringComparison.OrdinalIgnoreCase);

                    var fRow = new VisualElement();
                    fRow.style.flexDirection = FlexDirection.Row;
                    fRow.style.alignItems = Align.Center;
                    fRow.style.paddingLeft = 8; fRow.style.paddingRight = 8;
                    fRow.style.paddingTop = 7; fRow.style.paddingBottom = 7;
                    fRow.style.marginBottom = 6;
                    fRow.style.backgroundColor = selFod ? new Color(0.065f, 0.17f, 0.24f, 1.0f) : new Color(0.036f, 0.050f, 0.082f, 1.0f);
                    SetForgeBorder(fRow, selFod ? 2.0f : 1.1f, selFod ? cyanAccent : new Color(0.28f, 0.38f, 0.50f, 0.80f), 6f);

                    var fThumb = new VisualElement { pickingMode = PickingMode.Ignore };
                    fThumb.style.width = 64; fThumb.style.height = 64;
                    fThumb.style.flexShrink = 0;
                    fThumb.style.marginRight = 10;
                    fThumb.style.backgroundColor = Color.black;
                    fThumb.style.paddingLeft = 3; fThumb.style.paddingRight = 3;
                    fThumb.style.paddingTop = 3; fThumb.style.paddingBottom = 3;
                    SetForgeBorder(fThumb, 1.6f, selFod ? cyanAccent : new Color(0.45f, 0.40f, 0.30f), 5f);
                    var fTex = SplitCharacterModalPanel.ResolveItemIconTexture(fid);
                    if (fTex != null)
                    {
                        var img = new Image { image = fTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                        img.style.width = Length.Percent(100); img.style.height = Length.Percent(100);
                        fThumb.Add(img);
                    }
                    fRow.Add(fThumb);

                    var fInfo = new VisualElement { pickingMode = PickingMode.Ignore };
                    fInfo.style.flexGrow = 1; fInfo.style.minWidth = 0;
                    var fName = new Label(fDef?.Name ?? fid);
                    fName.style.fontSize = 12f;
                    fName.style.unityFontStyleAndWeight = FontStyle.Bold;
                    fName.style.color = selFod ? new Color(0.62f, 0.94f, 1.0f) : new Color(0.92f, 0.94f, 0.98f);
                    fName.style.whiteSpace = WhiteSpace.Normal;
                    var fSub = new Label($"Sacrifício: +{xpEach:N0} XP");
                    fSub.style.fontSize = 10.5f;
                    fSub.style.color = new Color(0.82f, 0.86f, 0.90f);
                    fInfo.Add(fName);
                    fInfo.Add(fSub);
                    fRow.Add(fInfo);

                    var fQty = new Label($"x{qty}");
                    fQty.pickingMode = PickingMode.Ignore;
                    fQty.style.flexShrink = 0;
                    fQty.style.fontSize = 12f;
                    fQty.style.unityFontStyleAndWeight = FontStyle.Bold;
                    fQty.style.color = goldAccent;
                    fRow.Add(fQty);

                    string capturedFodId = fid;
                    fRow.RegisterCallback<ClickEvent>(_ => { _selectedFodderWeaponId = capturedFodId; RebuildView(); });
                    fodScroll.Add(fRow);
                }
            }
            else
            {
                var emptyFod = new Label($"Nenhuma arma Tier {reqTier} sobrando na bolsa para sacrificar.\n\nMate monstros ou abra baús para conseguir armas T{reqTier} como XP!");
                emptyFod.style.fontSize = 11.5f;
                emptyFod.style.color = new Color(0.68f, 0.74f, 0.82f);
                emptyFod.style.whiteSpace = WhiteSpace.Normal;
                emptyFod.style.marginBottom = 10;
                fodScroll.Add(emptyFod);
            }

            // Recursos de Forja logo abaixo na coluna Fodder & Recursos (Metais + Minerais)
            if (cost != null)
            {
                var resTitle = new Label("RECURSOS DO PRÓXIMO NÍVEL");
                resTitle.style.fontSize = 10f;
                resTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                resTitle.style.color = goldAccent;
                resTitle.style.marginTop = 8;
                resTitle.style.marginBottom = 5;
                fodScroll.Add(resTitle);

                int haveMetals = _session?.ResourceMine?.Metals ?? 0;
                int haveMinerals = _session?.ResourceMine?.Minerals ?? 0;
                fodScroll.Add(BuildForgeResourceRequirementRow("Textures/UI/panels/icon_resource_metal", "Metais", haveMetals, cost.MetalCost));
                fodScroll.Add(BuildForgeResourceRequirementRow("Textures/UI/panels/icon_resource_mineral", "Minerais", haveMinerals, cost.MineralCost));
            }

            fodderCard.Add(fodScroll);
            rightCol.Add(fodderCard);

            // Botão Inferior Direito: SACRIFICAR (+XP) — Button real com estilo Tailwind rubi suave
            bool canSacrifice = !string.IsNullOrEmpty(_selectedFodderWeaponId) && !string.IsNullOrEmpty(_selectedForgeWeaponId) && cost != null;
            string capturedSac = _selectedFodderWeaponId;
            var sacCta = new Button(() =>
            {
                if (!canSacrifice || _session == null) return;
                var res = _session.TryFeedWeaponSacrificeXp(_selectedForgeWeaponId, capturedSac, 1);
                _forgeStatusMessage = res.Message ?? "";
                _forgeStatusIsSuccess = res.Ok;
                _forgeStatusWeaponId = _selectedForgeWeaponId;
                _feedback?.ShowToast(res.Message, res.Ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.0f);
                if (res.Ok) OnForgeActionPerformed?.Invoke(false);
                RebuildView();
            })
            {
                name = "btn_forge_sacrifice",
                text = canSacrifice ? $"SACRIFICAR (+{xpEach:N0} XP)" : $"SEM FODDER T{reqTier}"
            };
            sacCta.AddToClassList("pd-tw-btn");
            sacCta.AddToClassList("pd-tw-btn-crimson");
            sacCta.style.flexShrink = 0;
            sacCta.style.height = 60;
            sacCta.style.marginTop = 8;
            sacCta.style.fontSize = 14.5f;
            sacCta.SetEnabled(canSacrifice);
            rightCol.Add(sacCta);
            columns.Add(rightCol);

            root.Add(columns);
        }

        public BlacksmithUpgradeResult ExecuteForgeEnhance()
        {
            if (_session == null || string.IsNullOrEmpty(_selectedForgeWeaponId))
            {
                _forgeStatusMessage = "Selecione uma arma válida para forjar o upgrade.";
                _forgeStatusIsSuccess = false;
                _forgeStatusWeaponId = _selectedForgeWeaponId;
                _feedback?.ShowToast(_forgeStatusMessage, CombatFeedbackStyle.NormalDamage, 2.5f);
                RebuildView();
                return null;
            }

            var res = _session.TryEnhanceWeaponAtBlacksmith(_selectedForgeWeaponId);
            _forgeStatusMessage = res?.Message ?? "Não foi possível realizar o upgrade da arma.";
            _forgeStatusIsSuccess = res != null && res.Ok;
            _forgeStatusWeaponId = _selectedForgeWeaponId;

            _feedback?.ShowToast(_forgeStatusMessage, _forgeStatusIsSuccess ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.5f);
            OnForgeActionPerformed?.Invoke(_forgeStatusIsSuccess);

            if (_forgeStatusIsSuccess)
            {
                TryPlayForgeEnchantVideo();
                var renderer = FindFirstObjectByType<PlanetSurfaceRenderer>();
                renderer?.RefreshLiveHeroEquipment(_session);
                var shipCtrl = FindFirstObjectByType<MotherShipInteriorRuntimeController>();
                shipCtrl?.gameObject.SendMessage("RefreshLiveHeroEquipment", _session, SendMessageOptions.DontRequireReceiver);
                OnWeaponEnhanced?.Invoke(_session);
            }

            RebuildView();
            return res;
        }

        private static Label MakeForgeStatLine(string text, Color col)
        {
            var l = new Label(text);
            l.style.fontSize = 11f;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.color = col;
            l.style.marginBottom = 1;
            return l;
        }

        private static VisualElement BuildForgeResourceRequirementRow(string iconPath, string name, int have, int need)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = 8; row.style.paddingRight = 8;
            row.style.paddingTop = 5; row.style.paddingBottom = 5;
            row.style.marginBottom = 4;
            row.style.backgroundColor = new Color(0.036f, 0.050f, 0.080f, 1.0f);
            SetForgeBorder(row, 1f, new Color(0.26f, 0.36f, 0.48f, 0.78f), 5f);

            var box = new VisualElement();
            box.style.width = 36; box.style.height = 36;
            box.style.marginRight = 8; box.style.flexShrink = 0;
            box.style.backgroundColor = Color.black;
            box.style.paddingLeft = 2; box.style.paddingRight = 2;
            box.style.paddingTop = 2; box.style.paddingBottom = 2;
            var tex = Resources.Load<Texture2D>(iconPath);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit };
                img.style.width = Length.Percent(100); img.style.height = Length.Percent(100);
                box.Add(img);
            }
            row.Add(box);

            var lbl = new Label(name);
            lbl.style.flexGrow = 1;
            lbl.style.fontSize = 11.5f;
            lbl.style.color = new Color(0.86f, 0.90f, 0.96f);
            row.Add(lbl);

            var cnt = new Label($"{have:N0} / {need:N0}");
            cnt.style.fontSize = 11.5f;
            cnt.style.unityFontStyleAndWeight = FontStyle.Bold;
            cnt.style.color = have >= need ? new Color(0.42f, 0.96f, 0.64f) : new Color(0.98f, 0.44f, 0.44f);
            row.Add(cnt);
            return row;
        }

        private static Color GetEnhanceStageAuraColor(int level)
        {
            if (level >= 8) return new Color(1.00f, 0.84f, 0.30f); // Divina Dourada
            if (level >= 5) return new Color(0.72f, 0.50f, 1.00f); // Colorida Violeta
            if (level >= 2) return new Color(0.32f, 0.88f, 1.00f); // Meio Colorida Ciano
            return new Color(0.70f, 0.78f, 0.88f);                 // Aço Puro
        }

        private static void SetForgeBorder(VisualElement el, float width, Color color, float radius)
        {
            el.style.borderTopWidth = width; el.style.borderBottomWidth = width;
            el.style.borderLeftWidth = width; el.style.borderRightWidth = width;
            el.style.borderTopColor = color; el.style.borderBottomColor = color;
            el.style.borderLeftColor = color; el.style.borderRightColor = color;
            el.style.borderTopLeftRadius = radius; el.style.borderTopRightRadius = radius;
            el.style.borderBottomLeftRadius = radius; el.style.borderBottomRightRadius = radius;
        }

        private static Color GetDismantleTierColor(int tier)
        {
            switch (tier)
            {
                case 2: return new Color(0.32f, 0.92f, 0.62f, 1f);
                case 3: return new Color(0.34f, 0.76f, 1.00f, 1f);
                case 4: return new Color(0.76f, 0.48f, 1.00f, 1f);
                case 5: return new Color(1.00f, 0.80f, 0.28f, 1f);
                default: return new Color(0.74f, 0.82f, 0.92f, 1f);
            }
        }

        private void ExecuteDismantle(string itemId, string itemName, BlacksmithDismantlePreview preview, int count)
        {
            if (_session == null || string.IsNullOrEmpty(itemId) || preview == null || count <= 0) return;

            int done = 0;
            int totalFee = 0;
            int totalMetals = 0;
            int totalMinerals = 0;
            string lastError = "";

            for (int i = 0; i < count; i++)
            {
                var res = _session.TryDismantleEquipmentAtBlacksmith(itemId);
                if (!res.Ok)
                {
                    lastError = res.Message;
                    break;
                }
                done++;
                totalFee += preview.SovereignFee;
                totalMetals += preview.MetalsYield;
                totalMinerals += preview.MineralsYield;
            }

            if (done > 0)
            {
                _dismantleResultPopup = new DismantleResultPopupData
                {
                    ItemId = itemId,
                    ItemName = itemName,
                    Tier = preview.Tier,
                    DismantledQuantity = done,
                    SovereignFee = totalFee,
                    MetalsYield = totalMetals,
                    MineralsYield = totalMinerals,
                    NewMetalsTotal = _session.ResourceMine?.Metals ?? 0,
                    NewMineralsTotal = _session.ResourceMine?.Minerals ?? 0,
                    NewSovereignsTotal = _session.Inventory?.Gold ?? 0
                };
                _dismantleFxTimer = DismantleFxDuration;
                OnForgeActionPerformed?.Invoke(true);
            }
            else if (!string.IsNullOrEmpty(lastError))
            {
                _feedback?.ShowToast(lastError, CombatFeedbackStyle.NormalDamage, 2.2f);
            }

            RebuildView();
        }

        private void BuildDismantleSubView(VisualElement root)
        {
            var entries = new List<(string ItemId, string Name, int Qty, BlacksmithDismantlePreview Preview)>();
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
                    var def = ItemCatalog.Get(p.ItemId);
                    entries.Add((p.ItemId, def?.Name ?? p.ItemId, qty, preview));
                }
            }

            int selectedIdx = -1;
            for (int i = 0; i < entries.Count; i++)
            {
                if (string.Equals(entries[i].ItemId, _selectedDismantleItemId, StringComparison.OrdinalIgnoreCase))
                {
                    selectedIdx = i;
                    break;
                }
            }
            if (selectedIdx < 0 && entries.Count > 0)
            {
                selectedIdx = 0;
                _selectedDismantleItemId = entries[0].ItemId;
            }
            else if (entries.Count == 0)
            {
                _selectedDismantleItemId = "";
            }

            // Layout 2 colunas ocupando 100% da área (62% Galeria de Cards Grandes 108x108 | 38% Estação de Extração 176x176)
            var split = new VisualElement();
            split.style.flexDirection = FlexDirection.Row;
            split.style.flexGrow = 1;
            split.style.flexShrink = 1;
            split.style.minHeight = 0;

            var leftPanel = new VisualElement();
            leftPanel.style.flexBasis = Length.Percent(62);
            leftPanel.style.flexGrow = 1;
            leftPanel.style.flexShrink = 1;
            leftPanel.style.minWidth = 0;
            leftPanel.style.minHeight = 0;
            leftPanel.style.marginRight = 14;
            leftPanel.style.backgroundColor = new Color(0.044f, 0.064f, 0.112f, 0.96f);
            leftPanel.style.paddingLeft = 14; leftPanel.style.paddingRight = 14;
            leftPanel.style.paddingTop = 12; leftPanel.style.paddingBottom = 12;
            SetForgeBorder(leftPanel, 1.4f, new Color(0.32f, 0.54f, 0.72f, 0.78f), 8f);

            var leftHeader = new VisualElement();
            leftHeader.style.flexDirection = FlexDirection.Row;
            leftHeader.style.justifyContent = Justify.SpaceBetween;
            leftHeader.style.alignItems = Align.Center;
            leftHeader.style.marginBottom = 10;
            leftHeader.style.paddingBottom = 8;
            leftHeader.style.borderBottomWidth = 1f;
            leftHeader.style.borderBottomColor = new Color(0.30f, 0.48f, 0.68f, 0.45f);

            var hdr = new Label("EQUIPAMENTOS NA BOLSA — SELECIONE PARA DESMONTAR");
            hdr.style.fontSize = 13;
            hdr.style.unityFontStyleAndWeight = FontStyle.Bold;
            hdr.style.color = new Color(0.98f, 0.82f, 0.38f);
            leftHeader.Add(hdr);

            var countPill = new Label($"{entries.Count} tipo(s) desmontável(is)");
            countPill.style.fontSize = 11.5f;
            countPill.style.unityFontStyleAndWeight = FontStyle.Bold;
            countPill.style.color = new Color(0.56f, 0.90f, 1.0f);
            leftHeader.Add(countPill);
            leftPanel.Add(leftHeader);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.minHeight = 0;

            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.justifyContent = Justify.FlexStart;
            grid.style.alignContent = Align.FlexStart;

            var metalTex = Resources.Load<Texture2D>("Textures/UI/panels/icon_resource_metal");
            var mineralTex = Resources.Load<Texture2D>("Textures/UI/panels/icon_resource_mineral");
            var sovTex = Resources.Load<Texture2D>("Textures/UI/panels/loot_screen_04_icon_sovereign_coins");

            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                bool isSel = (i == selectedIdx);
                Color tierCol = GetDismantleTierColor(e.Preview.Tier);
                string capturedId = e.ItemId;

                var card = new VisualElement();
                card.name = $"dismantle_card_{i}";
                card.style.width = Length.Percent(31.8f);
                card.style.minHeight = 224;
                card.style.marginRight = (i % 3 == 2) ? 0 : Length.Percent(2.2f);
                card.style.marginBottom = 12;
                card.style.paddingLeft = 12; card.style.paddingRight = 12;
                card.style.paddingTop = 10; card.style.paddingBottom = 10;
                card.style.flexDirection = FlexDirection.Column;
                card.style.alignItems = Align.Center;
                card.style.justifyContent = Justify.SpaceBetween;
                Color baseBg = isSel ? new Color(0.11f, 0.14f, 0.22f, 1f) : new Color(0.062f, 0.088f, 0.148f, 0.98f);
                Color hoverBg = isSel ? new Color(0.14f, 0.17f, 0.26f, 1f) : new Color(0.088f, 0.125f, 0.205f, 1f);
                card.style.backgroundColor = baseBg;
                SetForgeBorder(card, isSel ? 2.4f : 1.3f, isSel ? new Color(1.0f, 0.84f, 0.34f, 1f) : new Color(tierCol.r, tierCol.g, tierCol.b, 0.58f), 10f);
                card.RegisterCallback<MouseEnterEvent>(_ => card.style.backgroundColor = hoverBg);
                card.RegisterCallback<MouseLeaveEvent>(_ => card.style.backgroundColor = baseBg);
                card.RegisterCallback<ClickEvent>(_ =>
                {
                    _selectedDismantleItemId = capturedId;
                    RebuildView();
                });

                var topTags = new VisualElement { pickingMode = PickingMode.Ignore };
                topTags.style.width = Length.Percent(100);
                topTags.style.flexDirection = FlexDirection.Row;
                topTags.style.justifyContent = Justify.SpaceBetween;
                topTags.style.alignItems = Align.Center;
                topTags.style.marginBottom = 6;

                var tierBadge = new Label($"T{e.Preview.Tier}") { pickingMode = PickingMode.Ignore };
                tierBadge.style.fontSize = 11f;
                tierBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
                tierBadge.style.color = tierCol;
                tierBadge.style.backgroundColor = new Color(0.03f, 0.05f, 0.09f, 0.95f);
                tierBadge.style.paddingLeft = 7; tierBadge.style.paddingRight = 7;
                tierBadge.style.paddingTop = 2; tierBadge.style.paddingBottom = 2;
                SetForgeBorder(tierBadge, 1f, tierCol, 4f);
                topTags.Add(tierBadge);

                var qtyBadge = new Label($"×{e.Qty}") { pickingMode = PickingMode.Ignore };
                qtyBadge.style.fontSize = 11.5f;
                qtyBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
                qtyBadge.style.color = new Color(0.98f, 0.90f, 0.54f);
                qtyBadge.style.backgroundColor = new Color(0.14f, 0.11f, 0.05f, 0.95f);
                qtyBadge.style.paddingLeft = 7; qtyBadge.style.paddingRight = 7;
                qtyBadge.style.paddingTop = 2; qtyBadge.style.paddingBottom = 2;
                SetForgeBorder(qtyBadge, 1f, new Color(0.86f, 0.70f, 0.28f, 0.8f), 4f);
                topTags.Add(qtyBadge);
                card.Add(topTags);

                // Desenho GRANDE 108x108 px
                var artFrame = new VisualElement { pickingMode = PickingMode.Ignore };
                artFrame.style.width = 108; artFrame.style.height = 108;
                artFrame.style.marginBottom = 8;
                artFrame.style.backgroundColor = new Color(0.028f, 0.042f, 0.078f, 1f);
                artFrame.style.paddingLeft = 6; artFrame.style.paddingRight = 6;
                artFrame.style.paddingTop = 6; artFrame.style.paddingBottom = 6;
                artFrame.style.alignItems = Align.Center;
                artFrame.style.justifyContent = Justify.Center;
                SetForgeBorder(artFrame, 1.4f, isSel ? new Color(1.0f, 0.84f, 0.34f, 0.9f) : new Color(tierCol.r, tierCol.g, tierCol.b, 0.45f), 9f);
                var tex = SplitCharacterModalPanel.ResolveItemIconTexture(e.ItemId);
                if (tex != null)
                {
                    var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    img.style.width = Length.Percent(100); img.style.height = Length.Percent(100);
                    artFrame.Add(img);
                }
                card.Add(artFrame);

                var nameLbl = new Label(e.Name) { pickingMode = PickingMode.Ignore };
                nameLbl.style.fontSize = 12.5f;
                nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                nameLbl.style.color = isSel ? new Color(1.0f, 0.94f, 0.72f) : Color.white;
                nameLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                nameLbl.style.whiteSpace = WhiteSpace.Normal;
                nameLbl.style.marginBottom = 6;
                card.Add(nameLbl);

                var yieldRow = new VisualElement { pickingMode = PickingMode.Ignore };
                yieldRow.style.width = Length.Percent(100);
                yieldRow.style.flexDirection = FlexDirection.Row;
                yieldRow.style.justifyContent = Justify.Center;
                yieldRow.style.alignItems = Align.Center;
                yieldRow.style.paddingTop = 5;
                yieldRow.style.borderTopWidth = 1f;
                yieldRow.style.borderTopColor = new Color(0.28f, 0.42f, 0.58f, 0.35f);

                yieldRow.Add(BuildMiniYieldChip(metalTex, $"+{e.Preview.MetalsYield}", new Color(0.78f, 0.90f, 1.0f)));
                yieldRow.Add(BuildMiniYieldChip(mineralTex, $"+{e.Preview.MineralsYield}", new Color(0.38f, 0.96f, 1.0f)));
                yieldRow.Add(BuildMiniYieldChip(sovTex, $"{e.Preview.SovereignFee:N0}", new Color(0.98f, 0.82f, 0.36f)));
                card.Add(yieldRow);

                grid.Add(card);
            }

            if (entries.Count == 0)
            {
                var emptyBox = new VisualElement();
                emptyBox.style.width = Length.Percent(100);
                emptyBox.style.minHeight = 240;
                emptyBox.style.alignItems = Align.Center;
                emptyBox.style.justifyContent = Justify.Center;
                var empty = new Label("Nenhum equipamento desmontável na bolsa.\nEncontre armas e armaduras para extrair Metais e Minerais aqui.");
                empty.style.fontSize = 14;
                empty.style.color = new Color(0.70f, 0.78f, 0.88f);
                empty.style.unityTextAlign = TextAnchor.MiddleCenter;
                empty.style.whiteSpace = WhiteSpace.Normal;
                emptyBox.Add(empty);
                grid.Add(emptyBox);
            }

            scroll.Add(grid);
            leftPanel.Add(scroll);
            split.Add(leftPanel);

            // ---- COLUNA DIREITA: ESTAÇÃO DE DESMONTAGEM (DESENHO HEROICO 176x176 + EXTRATOR) ----
            var rightPanel = new VisualElement();
            rightPanel.style.flexBasis = Length.Percent(38);
            rightPanel.style.flexGrow = 0;
            rightPanel.style.flexShrink = 0;
            rightPanel.style.minHeight = 0;
            rightPanel.style.backgroundColor = new Color(0.050f, 0.072f, 0.125f, 0.98f);
            rightPanel.style.paddingLeft = 18; rightPanel.style.paddingRight = 18;
            rightPanel.style.paddingTop = 16; rightPanel.style.paddingBottom = 16;
            rightPanel.style.flexDirection = FlexDirection.Column;
            rightPanel.style.justifyContent = Justify.SpaceBetween;
            SetForgeBorder(rightPanel, 1.8f, new Color(0.92f, 0.72f, 0.32f, 0.82f), 10f);

            if (selectedIdx >= 0)
            {
                var sel = entries[selectedIdx];
                Color selTierCol = GetDismantleTierColor(sel.Preview.Tier);
                long curGold = _session?.Inventory?.Gold ?? 0;
                int curMetals = _session?.ResourceMine?.Metals ?? 0;
                int curMinerals = _session?.ResourceMine?.Minerals ?? 0;
                bool canAffordOne = curGold >= sel.Preview.SovereignFee;
                int maxAffordable = sel.Preview.SovereignFee > 0
                    ? Mathf.Min(sel.Qty, (int)(curGold / sel.Preview.SovereignFee))
                    : sel.Qty;

                var topCol = new VisualElement();
                topCol.style.flexDirection = FlexDirection.Column;
                topCol.style.alignItems = Align.Center;

                var stationLbl = new Label("ESTAÇÃO DE DESMONTAGEM");
                stationLbl.style.fontSize = 13;
                stationLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                stationLbl.style.color = new Color(1.0f, 0.84f, 0.36f);
                stationLbl.style.marginBottom = 12;
                topCol.Add(stationLbl);

                var heroArtFrame = new VisualElement();
                heroArtFrame.style.width = 176; heroArtFrame.style.height = 176;
                heroArtFrame.style.marginBottom = 12;
                heroArtFrame.style.backgroundColor = new Color(0.024f, 0.036f, 0.068f, 1f);
                heroArtFrame.style.paddingLeft = 10; heroArtFrame.style.paddingRight = 10;
                heroArtFrame.style.paddingTop = 10; heroArtFrame.style.paddingBottom = 10;
                heroArtFrame.style.alignItems = Align.Center;
                heroArtFrame.style.justifyContent = Justify.Center;
                SetForgeBorder(heroArtFrame, 2.4f, selTierCol, 14f);
                var heroTex = SplitCharacterModalPanel.ResolveItemIconTexture(sel.ItemId);
                if (heroTex != null)
                {
                    var img = new Image { image = heroTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    img.style.width = Length.Percent(100); img.style.height = Length.Percent(100);
                    heroArtFrame.Add(img);
                }
                topCol.Add(heroArtFrame);

                var selNameLbl = new Label(sel.Name);
                selNameLbl.style.fontSize = 17;
                selNameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                selNameLbl.style.color = Color.white;
                selNameLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                selNameLbl.style.whiteSpace = WhiteSpace.Normal;
                selNameLbl.style.marginBottom = 4;
                topCol.Add(selNameLbl);

                var selMetaLbl = new Label($"TIER {sel.Preview.Tier}  ·  DISPONÍVEL NA BOLSA: ×{sel.Qty}");
                selMetaLbl.style.fontSize = 12;
                selMetaLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                selMetaLbl.style.color = selTierCol;
                selMetaLbl.style.marginBottom = 14;
                topCol.Add(selMetaLbl);

                var feeBar = new VisualElement();
                feeBar.style.width = Length.Percent(100);
                feeBar.style.flexDirection = FlexDirection.Row;
                feeBar.style.justifyContent = Justify.SpaceBetween;
                feeBar.style.alignItems = Align.Center;
                feeBar.style.paddingLeft = 12; feeBar.style.paddingRight = 12;
                feeBar.style.paddingTop = 9; feeBar.style.paddingBottom = 9;
                feeBar.style.marginBottom = 12;
                feeBar.style.backgroundColor = new Color(0.036f, 0.052f, 0.092f, 1f);
                SetForgeBorder(feeBar, 1.2f, canAffordOne ? new Color(0.86f, 0.70f, 0.28f, 0.72f) : new Color(0.96f, 0.36f, 0.36f, 0.85f), 7f);

                var feeLeft = new VisualElement();
                feeLeft.style.flexDirection = FlexDirection.Row;
                feeLeft.style.alignItems = Align.Center;
                if (sovTex != null)
                {
                    var img = new Image { image = sovTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    img.style.width = 24; img.style.height = 24; img.style.marginRight = 8;
                    feeLeft.Add(img);
                }
                var feeTitle = new Label("TAXA POR UNIDADE");
                feeTitle.style.fontSize = 11.5f;
                feeTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                feeTitle.style.color = new Color(0.82f, 0.88f, 0.96f);
                feeLeft.Add(feeTitle);
                feeBar.Add(feeLeft);

                var feeVal = new Label($"{sel.Preview.SovereignFee:N0} Soberanos");
                feeVal.style.fontSize = 14f;
                feeVal.style.unityFontStyleAndWeight = FontStyle.Bold;
                feeVal.style.color = canAffordOne ? new Color(0.98f, 0.84f, 0.36f) : new Color(1.0f, 0.42f, 0.42f);
                feeBar.Add(feeVal);
                topCol.Add(feeBar);

                var yieldTitle = new Label("RECURSOS EXTRAÍDOS POR UNIDADE");
                yieldTitle.style.fontSize = 11f;
                yieldTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                yieldTitle.style.color = new Color(0.58f, 0.88f, 1.0f);
                yieldTitle.style.marginBottom = 8;
                topCol.Add(yieldTitle);

                var yieldCards = new VisualElement();
                yieldCards.style.width = Length.Percent(100);
                yieldCards.style.flexDirection = FlexDirection.Row;
                yieldCards.style.justifyContent = Justify.SpaceBetween;
                yieldCards.style.marginBottom = 14;

                yieldCards.Add(BuildDismantleRewardCard(
                    "Textures/UI/panels/icon_resource_metal",
                    $"+{sel.Preview.MetalsYield:N0}",
                    "Metais",
                    $"{curMetals:N0} → {curMetals + sel.Preview.MetalsYield:N0}",
                    new Color(0.80f, 0.92f, 1.0f),
                    new Color(0.46f, 0.72f, 0.96f, 0.80f),
                    marginRight: 8));

                yieldCards.Add(BuildDismantleRewardCard(
                    "Textures/UI/panels/icon_resource_mineral",
                    $"+{sel.Preview.MineralsYield:N0}",
                    "Minerais",
                    $"{curMinerals:N0} → {curMinerals + sel.Preview.MineralsYield:N0}",
                    new Color(0.36f, 0.96f, 1.0f),
                    new Color(0.26f, 0.88f, 0.96f, 0.80f),
                    marginRight: 0));
                topCol.Add(yieldCards);

                rightPanel.Add(topCol);

                var actionCol = new VisualElement();
                actionCol.style.width = Length.Percent(100);
                actionCol.style.flexDirection = FlexDirection.Column;

                string capId = sel.ItemId;
                string capName = sel.Name;
                var capPrev = sel.Preview;

                var btnOne = new Button(() => ExecuteDismantle(capId, capName, capPrev, 1))
                {
                    text = canAffordOne
                        ? $"DESMONTAR 1 UNIDADE  (-{sel.Preview.SovereignFee:N0} Sob.)"
                        : $"SOBERANOS INSUFICIENTES ({sel.Preview.SovereignFee:N0})"
                };
                btnOne.name = "btn_dismantle_one";
                btnOne.AddToClassList("pd-tw-btn");
                btnOne.AddToClassList("pd-tw-btn-gold");
                btnOne.style.height = 52;
                btnOne.style.fontSize = 14.5f;
                btnOne.SetEnabled(canAffordOne);
                actionCol.Add(btnOne);

                if (sel.Qty > 1)
                {
                    int batchCount = Mathf.Max(1, maxAffordable);
                    int batchFee = batchCount * sel.Preview.SovereignFee;
                    int batchMetals = batchCount * sel.Preview.MetalsYield;
                    int batchMinerals = batchCount * sel.Preview.MineralsYield;
                    var btnAll = new Button(() => ExecuteDismantle(capId, capName, capPrev, batchCount))
                    {
                        text = $"DESMONTAR TODAS (×{batchCount})  →  +{batchMetals}M · +{batchMinerals}Min (-{batchFee:N0} Sob.)"
                    };
                    btnAll.name = "btn_dismantle_all";
                    btnAll.AddToClassList("pd-tw-btn");
                    btnAll.AddToClassList("pd-tw-btn-cyan");
                    btnAll.style.height = 42;
                    btnAll.style.marginTop = 8;
                    btnAll.style.fontSize = 12f;
                    btnAll.SetEnabled(maxAffordable > 1);
                    actionCol.Add(btnAll);
                }

                rightPanel.Add(actionCol);
            }
            else
            {
                var noSel = new Label("ESTAÇÃO DE DESMONTAGEM\n\nNenhum equipamento disponível na bolsa para extrair Metais e Minerais.");
                noSel.style.fontSize = 14;
                noSel.style.unityFontStyleAndWeight = FontStyle.Bold;
                noSel.style.color = new Color(0.68f, 0.78f, 0.88f);
                noSel.style.unityTextAlign = TextAnchor.MiddleCenter;
                noSel.style.whiteSpace = WhiteSpace.Normal;
                noSel.style.flexGrow = 1;
                rightPanel.Add(noSel);
            }

            split.Add(rightPanel);
            root.Add(split);
        }

        private static VisualElement BuildMiniYieldChip(Texture2D iconTex, string text, Color col)
        {
            var chip = new VisualElement { pickingMode = PickingMode.Ignore };
            chip.style.flexDirection = FlexDirection.Row;
            chip.style.alignItems = Align.Center;
            chip.style.marginLeft = 4; chip.style.marginRight = 4;
            if (iconTex != null)
            {
                var img = new Image { image = iconTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.style.width = 16; img.style.height = 16; img.style.marginRight = 3;
                chip.Add(img);
            }
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.style.fontSize = 11f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = col;
            chip.Add(lbl);
            return chip;
        }

        // =========================================================================
        // 3. SUB-ABA DO FERREIRO: OFICINA DE GEMAS & RUNAS (ENGASTAR + FUSÃO 2→1)
        // =========================================================================
        private void BuildGemWorkshopSubView(VisualElement root)
        {
            var split = new VisualElement();
            split.style.flexDirection = FlexDirection.Row;
            split.style.flexGrow = 1;
            split.style.flexShrink = 1;
            split.style.minHeight = 0;

            var inv = _session?.Inventory;
            var squad = _session?.PlayerSquad;
            if (squad != null && squad.Count > 0)
                _selectedGemUnitIndex = Mathf.Clamp(_selectedGemUnitIndex, 0, squad.Count - 1);
            var unit = (squad != null && squad.Count > 0) ? squad[_selectedGemUnitIndex] : null;

            // ESQUERDA: Herói + Slots de Equipamento + Engaste/Remoção de Gemas
            var left = new VisualElement();
            left.style.width = Length.Percent(48);
            left.style.marginRight = 10;
            left.style.backgroundColor = new Color(0.05f, 0.07f, 0.13f, 0.88f);
            left.style.paddingLeft = 12; left.style.paddingRight = 12;
            left.style.paddingTop = 10; left.style.paddingBottom = 10;

            var lHdr = new Label("ENGASTAR GEMAS NOS EQUIPAMENTOS DO GRUPO");
            lHdr.style.fontSize = 12;
            lHdr.style.unityFontStyleAndWeight = FontStyle.Bold;
            lHdr.style.color = new Color(0.98f, 0.85f, 0.36f);
            lHdr.style.marginBottom = 6;
            left.Add(lHdr);

            // Seletor de Herói do Grupo
            if (squad != null && squad.Count > 0)
            {
                var heroRow = new VisualElement();
                heroRow.style.flexDirection = FlexDirection.Row;
                heroRow.style.flexWrap = Wrap.Wrap;
                heroRow.style.marginBottom = 6;
                for (int i = 0; i < squad.Count; i++)
                {
                    if (squad[i] == null) continue;
                    int capIdx = i;
                    heroRow.Add(BuildMiniTab($"{squad[i].Name} (Nv.{squad[i].Level})", i == _selectedGemUnitIndex, null, () =>
                    {
                        _selectedGemUnitIndex = capIdx;
                        RebuildView();
                    }));
                }
                left.Add(heroRow);
            }

            // Seletor de Slot equipado
            EquipmentSlot[] gemSlots =
            {
                EquipmentSlot.Weapon, EquipmentSlot.Shield, EquipmentSlot.Armor,
                EquipmentSlot.Headpiece, EquipmentSlot.Gloves, EquipmentSlot.LegShinKnee,
                EquipmentSlot.Feet, EquipmentSlot.Ring, EquipmentSlot.Ring2, EquipmentSlot.Necklace
            };

            var slotScroll = new ScrollView(ScrollViewMode.Vertical);
            slotScroll.style.flexGrow = 1;
            var runeTex = Resources.Load<Texture2D>("Textures/UI/panels/icon_rune_socket_slot");

            if (unit != null)
            {
                foreach (var sl in gemSlots)
                {
                    string eqId = EquipmentManager.GetEquippedItemId(unit, sl);
                    if (string.IsNullOrEmpty(eqId)) continue;
                    var eqDef = ItemCatalog.Get(eqId);
                    int unlocked = GemSocketManager.GetUnlockedSlotCount(unit, sl);

                    var card = new VisualElement();
                    card.style.backgroundColor = sl == _selectedGemSlot
                        ? new Color(0.11f, 0.18f, 0.28f, 0.94f)
                        : new Color(0.07f, 0.09f, 0.16f, 0.90f);
                    card.style.paddingLeft = 8; card.style.paddingRight = 8;
                    card.style.paddingTop = 6; card.style.paddingBottom = 6;
                    card.style.marginBottom = 5;
                    card.style.borderLeftWidth = 3;
                    card.style.borderLeftColor = unlocked > 0 ? new Color(0.42f, 0.94f, 1.0f) : new Color(0.35f, 0.40f, 0.50f);

                    var title = new Label($"{eqDef?.Name ?? eqId}  ({unlocked} socket{(unlocked == 1 ? "" : "s")} aberto{(unlocked == 1 ? "" : "s")})");
                    title.style.fontSize = 11;
                    title.style.unityFontStyleAndWeight = FontStyle.Bold;
                    title.style.color = Color.white;
                    card.Add(title);

                    var socketsRow = new VisualElement();
                    socketsRow.style.flexDirection = FlexDirection.Row;
                    socketsRow.style.flexWrap = Wrap.Wrap;
                    socketsRow.style.marginTop = 4;

                    if (unlocked <= 0)
                    {
                        var noSock = new Label("Sem sockets de gema despertos nesta peça.");
                        noSock.style.fontSize = 10;
                        noSock.style.color = new Color(0.62f, 0.68f, 0.78f);
                        socketsRow.Add(noSock);
                    }
                    else
                    {
                        for (int sIdx = 0; sIdx < unlocked; sIdx++)
                        {
                            int capSock = sIdx;
                            var capSlot = sl;
                            string sockGemId = GemSocketManager.GetSocketedGemId(unit, sl, sIdx);
                            bool hasGem = !string.IsNullOrEmpty(sockGemId);

                            var sockBtn = new Button(() =>
                            {
                                _selectedGemSlot = capSlot;
                                if (hasGem)
                                {
                                    bool ok = GemSocketManager.UnsocketGem(unit, capSlot, capSock, inv, out string msg);
                                    _feedback?.ShowToast(msg, ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.0f);
                                    if (ok) OnForgeActionPerformed?.Invoke(false);
                                }
                                else if (!string.IsNullOrEmpty(_selectedGemId))
                                {
                                    bool ok = GemSocketManager.SocketGem(unit, capSlot, capSock, _selectedGemId, inv, out string msg);
                                    _feedback?.ShowToast(msg, ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.2f);
                                    if (ok) OnForgeActionPerformed?.Invoke(true);
                                }
                                else
                                {
                                    _feedback?.ShowToast("Selecione uma gema na lista à direita para engastar neste socket.", CombatFeedbackStyle.NormalDamage, 1.8f);
                                }
                                RebuildView();
                            });
                            sockBtn.style.flexDirection = FlexDirection.Row;
                            sockBtn.style.alignItems = Align.Center;
                            sockBtn.style.height = 30;
                            sockBtn.style.marginRight = 5;
                            sockBtn.style.marginBottom = 3;
                            sockBtn.AddToClassList(hasGem ? "pd-btn-gold" : "pd-btn-secondary");

                            var gTex = hasGem ? SplitCharacterModalPanel.ResolveItemIconTexture(sockGemId) : runeTex;
                            if (gTex != null)
                            {
                                var gImg = new Image { image = gTex, scaleMode = ScaleMode.ScaleToFit };
                                gImg.style.width = 20; gImg.style.height = 20; gImg.style.marginRight = 4;
                                sockBtn.Add(gImg);
                            }
                            var sLbl = new Label(hasGem ? $"{ItemCatalog.Get(sockGemId)?.Name ?? sockGemId} (Remover)" : $"Socket {sIdx + 1}: +Engastar");
                            sLbl.style.fontSize = 9.5f;
                            sockBtn.Add(sLbl);
                            socketsRow.Add(sockBtn);
                        }
                    }

                    card.Add(socketsRow);
                    slotScroll.Add(card);
                }
            }
            left.Add(slotScroll);
            split.Add(left);

            // DIREITA: Gemas na Bolsa (Selecionar para Engastar + Combinar 2→1 na Bigorna!)
            var right = new VisualElement();
            right.style.flexGrow = 1;
            right.style.backgroundColor = new Color(0.05f, 0.07f, 0.13f, 0.88f);
            right.style.paddingLeft = 12; right.style.paddingRight = 12;
            right.style.paddingTop = 10; right.style.paddingBottom = 10;

            var rHdr = new Label("GEMAS NA MOCHILA — SELECIONE PARA ENGASTAR OU FUNDA 2 → 1");
            rHdr.style.fontSize = 12;
            rHdr.style.unityFontStyleAndWeight = FontStyle.Bold;
            rHdr.style.color = new Color(0.42f, 0.94f, 1.0f);
            rHdr.style.marginBottom = 6;
            right.Add(rHdr);

            var gemScroll = new ScrollView(ScrollViewMode.Vertical);
            gemScroll.style.flexGrow = 1;
            bool anyGem = false;
            if (inv?.Stacks != null)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var st in inv.Stacks)
                {
                    if (st == null || st.Quantity <= 0 || !GemSocketManager.TryParseGemId(st.ItemId, out _, out int tier)) continue;
                    if (!seen.Add(st.ItemId)) continue;
                    anyGem = true;
                    if (string.IsNullOrEmpty(_selectedGemId)) _selectedGemId = st.ItemId;

                    var def = ItemCatalog.Get(st.ItemId);
                    string capGemId = st.ItemId;
                    bool isSel = string.Equals(_selectedGemId, capGemId, StringComparison.OrdinalIgnoreCase);
                    bool canFuse = st.Quantity >= GemSocketManager.FusionRequiredCount && tier < GemSocketCatalog.TierCount;
                    int fuseCost = canFuse ? GemSocketManager.GetFusionSovereignCost(tier) : 0;
                    int fuseChance = canFuse ? GemSocketManager.GetFusionSuccessChancePercent(tier) : 0;

                    string sub = (def != null ? GemSocketManager.BuildGemShortBonusText(def) : "")
                                 + (canFuse ? $"  ·  Fusão 2→1: {fuseChance}% ({fuseCost:N0} Sob.)" : "");

                    gemScroll.Add(BuildItemRow(
                        capGemId,
                        $"{def?.Name ?? capGemId} x{st.Quantity}",
                        sub,
                        isSel ? new Color(0.98f, 0.85f, 0.36f) : new Color(0.42f, 0.85f, 1.0f),
                        canFuse ? $"FUNDIR 2→1 ({fuseChance}%)" : (isSel ? "SELECIONADA" : "SELECIONAR"),
                        onRowClick: () => { _selectedGemId = capGemId; RebuildView(); },
                        onActionClick: () =>
                        {
                            if (canFuse)
                            {
                                var outcome = GemSocketManager.TryFuseTwoGems(capGemId, inv, out string upgradedId, out string msg);
                                bool ok = outcome == GemFusionOutcome.Succeeded;
                                if (ok && !string.IsNullOrEmpty(upgradedId)) _selectedGemId = upgradedId;
                                _feedback?.ShowToast(msg, ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.4f);
                                OnForgeActionPerformed?.Invoke(ok);
                            }
                            else
                            {
                                _selectedGemId = capGemId;
                            }
                            RebuildView();
                        }));
                }
            }
            if (!anyGem)
            {
                var none = new Label("Nenhuma Gema na bolsa ainda. Abra Baús do Tesouro ou derrote Chefes para obter Gemas T1–T6!");
                none.style.fontSize = 12;
                none.style.color = new Color(0.68f, 0.75f, 0.84f);
                none.style.whiteSpace = WhiteSpace.Normal;
                gemScroll.Add(none);
            }
            right.Add(gemScroll);
            split.Add(right);
            root.Add(split);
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
            btn.AddToClassList("pd-tw-tab");
            if (active) btn.AddToClassList("pd-tw-tab--active");
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;
            btn.style.marginRight = 8;
            btn.style.height = 34;
            btn.style.backgroundImage = StyleKeyword.None;

            if (!string.IsNullOrEmpty(iconPath))
            {
                var tex = Resources.Load<Texture2D>(iconPath);
                if (tex != null)
                {
                    var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    img.style.width = 22; img.style.height = 22; img.style.marginRight = 6;
                    btn.Add(img);
                }
            }
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.style.fontSize = 11.5f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = active ? new Color(0.04f, 0.05f, 0.09f, 1.0f) : new Color(0.88f, 0.92f, 0.98f, 1.0f);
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
            pill.style.backgroundColor = new Color(0.075f, 0.105f, 0.170f, 1.0f);

            var tex = Resources.Load<Texture2D>(iconPath);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit };
                img.style.width = 24; img.style.height = 24; img.style.marginRight = 6;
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

        private string ResolveForgeEnchantVideoPath()
        {
            if (string.IsNullOrEmpty(Application.streamingAssetsPath)) return null;
            for (int i = 0; i < ForgeEnchantVideoCandidates.Length; i++)
            {
                string fullPath = Path.Combine(Application.streamingAssetsPath, ForgeEnchantVideoCandidates[i]);
                if (File.Exists(fullPath))
                    return fullPath;
            }
            return null;
        }

        private void TryPlayForgeEnchantVideo()
        {
            string fullPath = ResolveForgeEnchantVideoPath();
            if (string.IsNullOrEmpty(fullPath)) return;

            if (_forgeEnchantVideoRt == null)
            {
                _forgeEnchantVideoRt = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32)
                {
                    name = "PD_BlacksmithEnchantVideoRT"
                };
                _forgeEnchantVideoRt.Create();
            }

            if (_forgeEnchantVideoPlayer == null)
            {
                _forgeEnchantVideoPlayer = gameObject.AddComponent<VideoPlayer>();
                _forgeEnchantVideoPlayer.playOnAwake = false;
                _forgeEnchantVideoPlayer.isLooping = false;
                _forgeEnchantVideoPlayer.renderMode = VideoRenderMode.RenderTexture;
                _forgeEnchantVideoPlayer.targetTexture = _forgeEnchantVideoRt;
                _forgeEnchantVideoPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
                _forgeEnchantVideoPlayer.aspectRatio = VideoAspectRatio.FitOutside;
                _forgeEnchantVideoPlayer.skipOnDrop = true;
                _forgeEnchantVideoPlayer.prepareCompleted += OnForgeEnchantVideoPrepared;
                _forgeEnchantVideoPlayer.loopPointReached += OnForgeEnchantVideoEnded;
                _forgeEnchantVideoPlayer.errorReceived += OnForgeEnchantVideoError;
            }

            _forgeEnchantVideoPlayer.Stop();
            _forgeEnchantVideoPlayer.source = VideoSource.Url;
            _forgeEnchantVideoPlayer.url = new Uri(fullPath).AbsoluteUri;
            _isForgeEnchantVideoPlaying = true;
            _forgeEnchantVideoPlayer.Prepare();
        }

        private void OnForgeEnchantVideoPrepared(VideoPlayer vp)
        {
            if (!_isForgeEnchantVideoPlaying || !IsOpen || _view != DwarfModalView.BlacksmithForge || _forgeTab != BlacksmithSubTab.EnhanceWeapon)
            {
                StopForgeEnchantVideo();
                return;
            }

            if (_forgeEnchantVideoImage != null)
            {
                _forgeEnchantVideoImage.image = _forgeEnchantVideoRt;
                _forgeEnchantVideoImage.style.display = DisplayStyle.Flex;
            }
            vp.Play();
        }

        private void OnForgeEnchantVideoEnded(VideoPlayer vp)
        {
            StopForgeEnchantVideo();
        }

        private void OnForgeEnchantVideoError(VideoPlayer vp, string message)
        {
            StopForgeEnchantVideo();
        }

        private void StopForgeEnchantVideo()
        {
            _isForgeEnchantVideoPlaying = false;
            if (_forgeEnchantVideoPlayer != null && _forgeEnchantVideoPlayer.isPlaying)
                _forgeEnchantVideoPlayer.Stop();
            if (_forgeEnchantVideoImage != null)
                _forgeEnchantVideoImage.style.display = DisplayStyle.None;
        }

        private void ReleaseForgeEnchantVideoResources()
        {
            StopForgeEnchantVideo();
            if (_forgeEnchantVideoPlayer != null)
            {
                _forgeEnchantVideoPlayer.prepareCompleted -= OnForgeEnchantVideoPrepared;
                _forgeEnchantVideoPlayer.loopPointReached -= OnForgeEnchantVideoEnded;
                _forgeEnchantVideoPlayer.errorReceived -= OnForgeEnchantVideoError;
                _forgeEnchantVideoPlayer.targetTexture = null;
                Destroy(_forgeEnchantVideoPlayer);
                _forgeEnchantVideoPlayer = null;
            }
            if (_forgeEnchantVideoRt != null)
            {
                _forgeEnchantVideoRt.Release();
                Destroy(_forgeEnchantVideoRt);
                _forgeEnchantVideoRt = null;
            }
            _forgeEnchantVideoImage = null;
        }
    }
}
