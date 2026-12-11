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
        private enum ForgeNextGenFxKind
        {
            None = 0,
            WeaponUpgradeSuccess = 1,
            WeaponUpgradeFail = 2,
            SacrificeXp = 3,
            GemFusionSuccess = 4,
            GemFusionFail = 5
        }

        private ForgeNextGenFxKind _forgeFxKind = ForgeNextGenFxKind.None;
        private float _forgeFxElapsed;
        private float _forgeFxDuration = 2.15f;
        private int _forgeFxTargetLevel;
        private NextGenUpgradeCssVfx.UpgradePalette _forgeFxPalette;
        private string _forgeFxKicker = "";
        private string _forgeFxTitle = "";
        private string _forgeFxSubtitle = "";
        private float _forgeAmbientTime;
        private bool _forgeReadyToForge;
        private int _forgeCurrentEnhanceLevel;
        private NextGenUpgradeCssVfx.UpgradePalette _forgeAmbientPalette;
        private VisualElement _forgeAmbientOverlay;
        private VisualElement _forgeBurstOverlay;
        private VisualElement _forgeWeaponFocalBox;
        private VisualElement _forgeHoloPlaque;
        private Button _forgeCtaButton;
        private VisualElement _forgeCtaFlameOverlay;
        private VisualElement _forgeCtaSheenOverlay;
        private bool _forgeCtaHovered;
        private float _forgeCtaHover01;
        private VisualElement _gemBurstOverlay;
        private VisualElement _gemHoloPlaque;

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
        private const float DismantleFxDuration = 0.95f;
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

        private sealed class EnchantResultModalData
        {
            public bool IsSuccess;
            public string WeaponId;
            public string WeaponName;
            public int PrevLevel;
            public int NewLevel;
            public float PrevMultiplier;
            public float NewMultiplier;
            public bool UnlockedRuneSlot;
            public string DetailMessage;
        }

        private EnchantResultModalData _enchantResultModal;
        private VisualElement _enchantResultBackdropVfx;
        private VisualElement _enchantResultCard;
        private VisualElement _enchantResultCardVfx;
        private float _enchantResultElapsed;

        public const string ForgeResultModalSuccessArtPath = "Textures/UI/Forge/forge_result_modal_success";
        public const string ForgeResultModalFailArtPath = "Textures/UI/Forge/forge_result_modal_fail";
        public const string ForgeResultCloseBtnSuccessArtPath = "Textures/UI/Forge/forge_result_btn_close_success";
        public const string ForgeResultCloseBtnFailArtPath = "Textures/UI/Forge/forge_result_btn_close_fail";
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
        public bool IsEnchantResultModalOpen => _enchantResultModal != null;
        public bool LastEnchantResultWasSuccess => _enchantResultModal != null && _enchantResultModal.IsSuccess;
        public bool IsForgeUpgradeVfxActive => _forgeFxKind != ForgeNextGenFxKind.None && _forgeFxElapsed < _forgeFxDuration;
        public event Action<GameSession> OnWeaponEnhanced;
        public event Action<bool> OnForgeActionPerformed;
        public event Action OnTradeCompleted;
        public event Action OnMissionProgressChanged;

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

            if (_session?.Journey != null
                && _session.Journey.Chapter02Completed
                && _session.Journey.DwarfForgeMission == DwarfForgeMissionStage.GoToForgeAndLearn)
            {
                _session.Journey.DwarfForgeMission = DwarfForgeMissionStage.Completed;
                OnMissionProgressChanged?.Invoke();
                _feedback?.ShowToast("✓ MISSÃO CONCLUÍDA! Shopping de Itens e Forja do Anão dominados!", CombatFeedbackStyle.AchievementToast, 3.4f);
            }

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

            _session?.Journey?.EnsureDwarfForgeMissionStartedAfterChapter02();
            bool missionChanged = false;
            if (_session?.Journey != null && _session.Journey.IsDwarfForgeMissionActive)
            {
                _activeDwarfSpeech = null;
                if (startView == DwarfModalView.ChoiceHub && _session.Journey.DwarfForgeMission == DwarfForgeMissionStage.TalkToDwarfOnShip)
                {
                    _session.Journey.DwarfForgeMission = DwarfForgeMissionStage.OpenDwarfItemShop;
                    missionChanged = true;
                }
                else if (startView == DwarfModalView.MerchantShop && _session.Journey.DwarfForgeMission < DwarfForgeMissionStage.GoToForgeAndLearn)
                {
                    _session.Journey.DwarfForgeMission = DwarfForgeMissionStage.GoToForgeAndLearn;
                    missionChanged = true;
                }
                else if (startView == DwarfModalView.BlacksmithForge && _session.Journey.DwarfForgeMission == DwarfForgeMissionStage.GoToForgeAndLearn)
                {
                    _showEnchantGlowGuidePopup = true;
                }
            }

            _view = startView;
            _forgeStatusMessage = "";
            _forgeStatusWeaponId = "";
            ClearForgeNextGenVfxState();
            ClearTradeCarts();
            _ui.OpenExclusive(ExclusivePanelId.DwarfMerchantAndBlacksmith);
            RebuildView();
            if (missionChanged)
                OnMissionProgressChanged?.Invoke();
        }

        private const string ForgeFocal3DOwnerKey = "BlacksmithForgeFocal";

        public void Close()
        {
            StopForgeEnchantVideo();
            Item3DInspectionStage.ReleaseOwnerIfExists(ForgeFocal3DOwnerKey);
            Item3DInspectionStage.ReleaseOwnerIfExists("UniversalShopInspector");
            _showEnchantGlowGuidePopup = false;
            _dismantleResultPopup = null;
            _enchantResultModal = null;
            _enchantResultElapsed = 0f;
            _forgeStatusMessage = "";
            _forgeStatusWeaponId = "";
            _dismantleFxTimer = 0f;
            _dismantleModalCard = null;
            _dismantleFlashOverlay = null;
            _dismantleSparks.Clear();
            ClearForgeNextGenVfxState();
            ClearTradeCarts();
            _ui.CloseAll();
        }

        private void ClearForgeNextGenVfxState()
        {
            _forgeFxKind = ForgeNextGenFxKind.None;
            _forgeFxElapsed = 0f;
            _forgeFxKicker = "";
            _forgeFxTitle = "";
            _forgeFxSubtitle = "";
            ClearForgeLiveElementRefs();
        }

        private void ClearForgeLiveElementRefs()
        {
            _forgeAmbientOverlay = null;
            _forgeBurstOverlay = null;
            _forgeWeaponFocalBox = null;
            _forgeHoloPlaque = null;
            _forgeCtaButton = null;
            _forgeCtaFlameOverlay = null;
            _forgeCtaSheenOverlay = null;
            _forgeCtaHovered = false;
            _forgeCtaHover01 = 0f;
            _enchantResultBackdropVfx = null;
            _enchantResultCard = null;
            _enchantResultCardVfx = null;
            _gemBurstOverlay = null;
            _gemHoloPlaque = null;
        }

        private void OnDestroy()
        {
            Item3DInspectionStage.ReleaseOwnerIfExists(ForgeFocal3DOwnerKey);
            Item3DInspectionStage.ReleaseOwnerIfExists("UniversalShopInspector");
            ReleaseForgeEnchantVideoResources();
        }

        private void Update()
        {
            if (!IsOpen) return;
            DesktopInputRouter.PollActiveDeviceAndRumble();
            float dt = Time.unscaledDeltaTime;
            UpdateDismantleModalVfx(dt);
            UpdateEnchantResultModalVfx(dt);
            UpdateForgeNextGenVfx(dt);
            if (Item3DFullInspectorModal.IsOpenOrClosedThisFrame) return;

            if (DesktopInputRouter.WasCloseModalPressed())
            {
                if (_enchantResultModal != null)
                {
                    CloseEnchantResultModal();
                    return;
                }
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
                    if (_view == DwarfModalView.MerchantShop
                        && _session?.Journey != null
                        && _session.Journey.IsDwarfForgeMissionActive
                        && _session.Journey.DwarfForgeMission == DwarfForgeMissionStage.GoToForgeAndLearn)
                    {
                        EnterForgeWithTutorialGuide();
                        return;
                    }
                    ClearTradeCarts();
                    _view = DwarfModalView.ChoiceHub;
                    RebuildView();
                    return;
                }
                Close();
                return;
            }

            if (_enchantResultModal != null)
            {
                if (DesktopInputRouter.WasInteractOrConfirmPressed())
                    CloseEnchantResultModal();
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
                    if (_session?.Journey != null
                        && _session.Journey.IsDwarfForgeMissionActive
                        && _session.Journey.DwarfForgeMission < DwarfForgeMissionStage.GoToForgeAndLearn)
                    {
                        _session.Journey.DwarfForgeMission = DwarfForgeMissionStage.GoToForgeAndLearn;
                        OnMissionProgressChanged?.Invoke();
                    }
                    _view = DwarfModalView.MerchantShop;
                    RebuildView();
                }
                else if (DesktopInputRouter.WasDigitPressed(2) || DesktopInputRouter.WasTabNextPressed())
                {
                    _view = DwarfModalView.BlacksmithForge;
                    _forgeTab = BlacksmithSubTab.EnhanceWeapon;
                    bool forceGuideForMission = _session?.Journey != null
                        && _session.Journey.IsDwarfForgeMissionActive
                        && _session.Journey.DwarfForgeMission == DwarfForgeMissionStage.GoToForgeAndLearn;
                    if (forceGuideForMission || PlayerPrefs.GetInt(SeenEnchantGuidePrefKey, 0) == 0)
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
            ClearForgeLiveElementRefs();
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

            var missionActive = _session?.Journey != null && _session.Journey.IsDwarfForgeMissionActive;
            var missionStage = missionActive ? _session.Journey.DwarfForgeMission : DwarfForgeMissionStage.Completed;

            string missionSpeech = null;
            if (present && missionActive)
            {
                missionSpeech = missionStage == DwarfForgeMissionStage.GoToForgeAndLearn
                    ? "\"Agora que você já conheceu o Shopping de Itens, clique em '2º · OFICINA DO FERREIRO' que eu vou te explicar passo a passo como funciona a Forja (+0 → +17)!\""
                    : "\"Parabéns por concluir Vael-Mora! Primeiro, clique em '1º · VENDA & COMPRA DE ITENS' para conhecer o Shopping de Itens — logo depois vamos para a minha Forja!\"";
            }

            string currentLine = !string.IsNullOrEmpty(_activeDwarfSpeech)
                ? _activeDwarfSpeech
                : (!string.IsNullOrEmpty(missionSpeech)
                    ? missionSpeech
                    : (bitter
                        ? "Você me largou pra morrer naquela caverna depois de derrubar tudo em cima da gente. Sobrevivi pelas minhas próprias mãos — agora paga mais caro em tudo!"
                        : DwarfLiveTalkLines[_dwarfTalkIndex % DwarfLiveTalkLines.Length]));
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

            if (present && missionActive)
            {
                bool onShopStep = missionStage != DwarfForgeMissionStage.GoToForgeAndLearn;
                Color bannerAccent = onShopStep ? new Color(1.00f, 0.84f, 0.30f) : new Color(0.32f, 0.92f, 1.00f);
                var missionBar = new VisualElement();
                missionBar.style.flexDirection = FlexDirection.Row;
                missionBar.style.alignItems = Align.Center;
                missionBar.style.justifyContent = Justify.SpaceBetween;
                missionBar.style.flexShrink = 0;
                missionBar.style.marginBottom = 10;
                missionBar.style.paddingLeft = 14; missionBar.style.paddingRight = 14;
                missionBar.style.paddingTop = 8; missionBar.style.paddingBottom = 8;
                missionBar.style.backgroundColor = new Color(bannerAccent.r * 0.14f, bannerAccent.g * 0.14f, bannerAccent.b * 0.18f, 0.95f);
                missionBar.style.borderLeftWidth = 4;
                missionBar.style.borderTopWidth = 1.5f; missionBar.style.borderBottomWidth = 1.5f; missionBar.style.borderRightWidth = 1.5f;
                missionBar.style.borderLeftColor = bannerAccent;
                missionBar.style.borderTopColor = new Color(bannerAccent.r, bannerAccent.g, bannerAccent.b, 0.65f);
                missionBar.style.borderBottomColor = new Color(bannerAccent.r, bannerAccent.g, bannerAccent.b, 0.65f);
                missionBar.style.borderRightColor = new Color(bannerAccent.r, bannerAccent.g, bannerAccent.b, 0.65f);
                missionBar.style.borderTopLeftRadius = 8; missionBar.style.borderTopRightRadius = 8;
                missionBar.style.borderBottomLeftRadius = 8; missionBar.style.borderBottomRightRadius = 8;

                var missionLbl = new Label(onShopStep
                    ? "★ MISSÃO ATIVA (ETAPA 1/2): Clique em '1º · VENDA & COMPRA DE ITENS' para abrir o Shopping de Itens do Anão!"
                    : "★ MISSÃO ATIVA (ETAPA 2/2): Agora clique em '2º · OFICINA DO FERREIRO' para conhecer a Forja (+0 → +17)!");
                missionLbl.style.fontSize = 13;
                missionLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                missionLbl.style.color = bannerAccent;
                missionLbl.style.whiteSpace = WhiteSpace.Normal;
                missionBar.Add(missionLbl);
                root.Add(missionBar);
            }

            // 2 Cards Grandes lado a lado
            var cardsRow = new VisualElement();
            cardsRow.style.flexDirection = FlexDirection.Row;
            cardsRow.style.justifyContent = Justify.SpaceAround;
            cardsRow.style.alignItems = Align.Center;
            cardsRow.style.flexGrow = 1;

            string shopMissionBadge = (present && missionActive && missionStage != DwarfForgeMissionStage.GoToForgeAndLearn)
                ? "★ MISSÃO (1/2) · CLIQUE NO SHOPPING DE ITENS"
                : null;
            string forgeMissionBadge = (present && missionActive && missionStage == DwarfForgeMissionStage.GoToForgeAndLearn)
                ? "★ MISSÃO (2/2) · IR PARA A FORJA (+0 → +17)"
                : null;

            cardsRow.Add(BuildBigServiceCard(
                "1º · VENDA & COMPRA DE ITENS",
                "Loja Universal (Comprar · Vender 25% · Buy Back +5% · Busca, Filtros, Afinidade & Vender Sucata) · 0% Juros na Nave-Mãe",
                "Textures/UI/panels/card_npc_merchant_shop",
                new Color(0.98f, 0.85f, 0.36f),
                () =>
                {
                    if (_session?.Journey != null
                        && _session.Journey.IsDwarfForgeMissionActive
                        && _session.Journey.DwarfForgeMission < DwarfForgeMissionStage.GoToForgeAndLearn)
                    {
                        _session.Journey.DwarfForgeMission = DwarfForgeMissionStage.GoToForgeAndLearn;
                        OnMissionProgressChanged?.Invoke();
                    }
                    _view = DwarfModalView.MerchantShop;
                    RebuildView();
                },
                shopMissionBadge));

            cardsRow.Add(BuildBigServiceCard(
                "2º · OFICINA DO FERREIRO (4 FUNÇÕES)",
                "Evoluir Armas (+0 → +17 · 6 Runas) · Gemas & Fusão 2→1 · Desmontar em Metais/Minerais · Reparar Casco da Nave-Mãe",
                "Textures/UI/panels/card_npc_blacksmith_forge",
                new Color(0.42f, 0.92f, 1.0f),
                () =>
                {
                    _view = DwarfModalView.BlacksmithForge;
                    _forgeTab = BlacksmithSubTab.EnhanceWeapon;
                    bool forceGuideForMission = _session?.Journey != null
                        && _session.Journey.IsDwarfForgeMissionActive
                        && _session.Journey.DwarfForgeMission == DwarfForgeMissionStage.GoToForgeAndLearn;
                    if (forceGuideForMission || PlayerPrefs.GetInt(SeenEnchantGuidePrefKey, 0) == 0)
                        _showEnchantGlowGuidePopup = true;
                    RebuildView();
                },
                forgeMissionBadge));

            root.Add(cardsRow);
        }

        private VisualElement BuildBigServiceCard(string title, string subtitle, string texPath, Color borderCol, Action onClick, string missionBadgeText = null)
        {
            bool highlighted = !string.IsNullOrEmpty(missionBadgeText);
            var card = new VisualElement();
            card.style.width = 430;
            card.style.height = highlighted ? 452 : 472;
            float bw = highlighted ? 3f : 2f;
            card.style.borderTopWidth = bw; card.style.borderBottomWidth = bw;
            card.style.borderLeftWidth = bw; card.style.borderRightWidth = bw;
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

            if (highlighted)
            {
                var badge = new VisualElement();
                badge.style.position = Position.Absolute;
                badge.style.left = 12; badge.style.right = 12; badge.style.top = 12;
                badge.style.paddingLeft = 12; badge.style.paddingRight = 12;
                badge.style.paddingTop = 7; badge.style.paddingBottom = 7;
                badge.style.backgroundColor = new Color(0.04f, 0.06f, 0.12f, 0.94f);
                badge.style.borderTopWidth = 2; badge.style.borderBottomWidth = 2;
                badge.style.borderLeftWidth = 2; badge.style.borderRightWidth = 2;
                badge.style.borderTopColor = borderCol; badge.style.borderBottomColor = borderCol;
                badge.style.borderLeftColor = borderCol; badge.style.borderRightColor = borderCol;
                badge.style.borderTopLeftRadius = 8; badge.style.borderTopRightRadius = 8;
                badge.style.borderBottomLeftRadius = 8; badge.style.borderBottomRightRadius = 8;

                var badgeLbl = new Label(missionBadgeText);
                badgeLbl.style.fontSize = 12;
                badgeLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                badgeLbl.style.color = borderCol;
                badgeLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                badge.Add(badgeLbl);
                card.Add(badge);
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
            bool isForgeMissionStep = _session?.Journey != null
                && _session.Journey.IsDwarfForgeMissionActive
                && _session.Journey.DwarfForgeMission == DwarfForgeMissionStage.GoToForgeAndLearn;

            VisualElement shopHost = root;
            if (isForgeMissionStep)
            {
                var missionStrip = new VisualElement();
                missionStrip.style.flexDirection = FlexDirection.Row;
                missionStrip.style.justifyContent = Justify.SpaceBetween;
                missionStrip.style.alignItems = Align.Center;
                missionStrip.style.flexShrink = 0;
                missionStrip.style.marginBottom = 8;
                missionStrip.style.paddingLeft = 16; missionStrip.style.paddingRight = 14;
                missionStrip.style.paddingTop = 9; missionStrip.style.paddingBottom = 9;
                missionStrip.style.backgroundColor = new Color(0.05f, 0.08f, 0.15f, 0.97f);
                missionStrip.style.borderTopWidth = 2; missionStrip.style.borderBottomWidth = 2;
                missionStrip.style.borderLeftWidth = 4; missionStrip.style.borderRightWidth = 2;
                var gold = new Color(1.00f, 0.84f, 0.30f);
                missionStrip.style.borderLeftColor = gold;
                missionStrip.style.borderTopColor = new Color(gold.r, gold.g, gold.b, 0.72f);
                missionStrip.style.borderBottomColor = new Color(gold.r, gold.g, gold.b, 0.72f);
                missionStrip.style.borderRightColor = new Color(0.32f, 0.92f, 1.00f, 0.72f);
                missionStrip.style.borderTopLeftRadius = 8; missionStrip.style.borderTopRightRadius = 8;
                missionStrip.style.borderBottomLeftRadius = 8; missionStrip.style.borderBottomRightRadius = 8;

                var infoCol = new VisualElement();
                infoCol.style.flexGrow = 1;
                infoCol.style.marginRight = 14;

                var stepTitle = new Label("★ MISSÃO DA OFICINA · SHOPPING DE ITENS ABERTO (ETAPA 1/2 CONCLUÍDA)");
                stepTitle.style.fontSize = 13;
                stepTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                stepTitle.style.color = gold;
                infoCol.Add(stepTitle);

                var stepDesc = new Label("Explore as poções, armas e Buy Back (+5%) do Anão. Quando terminar de ver o Shop, clique ao lado (ou em Voltar) para ir direto à FORJA e aprender como ela funciona!");
                stepDesc.style.fontSize = 11.5f;
                stepDesc.style.color = new Color(0.88f, 0.94f, 1.0f);
                stepDesc.style.whiteSpace = WhiteSpace.Normal;
                infoCol.Add(stepDesc);
                missionStrip.Add(infoCol);

                var goForgeBtn = new Button(EnterForgeWithTutorialGuide)
                {
                    text = "IR PARA A FORJA (+0 → +17) ▸"
                };
                goForgeBtn.AddToClassList("pd-tw-btn");
                goForgeBtn.AddToClassList("pd-tw-btn-gold");
                goForgeBtn.style.height = 38;
                goForgeBtn.style.paddingLeft = 16; goForgeBtn.style.paddingRight = 16;
                goForgeBtn.style.fontSize = 12.5f;
                goForgeBtn.style.flexShrink = 0;
                missionStrip.Add(goForgeBtn);

                root.Add(missionStrip);

                shopHost = new VisualElement();
                shopHost.style.flexGrow = 1;
                shopHost.style.minHeight = 0;
                shopHost.style.flexDirection = FlexDirection.Column;
                root.Add(shopHost);
            }

            _merchantShopView = new UniversalNpcShopView(
                host: shopHost,
                sessionProvider: () => _session,
                shopProvider: () => _session?.KoorDwarfMerchant,
                theme: UniversalShopThemeSpec.CreateMotherShipDwarf(),
                onCloseOrBack: () =>
                {
                    bool goDirectToForge = _session?.Journey != null
                        && _session.Journey.IsDwarfForgeMissionActive
                        && _session.Journey.DwarfForgeMission == DwarfForgeMissionStage.GoToForgeAndLearn;
                    if (goDirectToForge)
                    {
                        EnterForgeWithTutorialGuide();
                        return;
                    }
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

        private void EnterForgeWithTutorialGuide()
        {
            ClearTradeCarts();
            _view = DwarfModalView.BlacksmithForge;
            _forgeTab = BlacksmithSubTab.EnhanceWeapon;
            _showEnchantGlowGuidePopup = true;
            RebuildView();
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

            var titleSub = new Label("— MAESTRIA & FORJA (+0→+17) · GEMAS · DESMONTAR");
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
                text = "? COMO FUNCIONA A FORJA"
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
            tabsBar.Add(BuildMiniTab("FORJA (+0→+17)", _forgeTab == BlacksmithSubTab.EnhanceWeapon, "Textures/UI/panels/icon_anvil_hammer_forge", () => { _forgeTab = BlacksmithSubTab.EnhanceWeapon; RebuildView(); }));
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

            if (_enchantResultModal != null)
                root.Add(BuildEnchantResultModalOverlay(_enchantResultModal));
        }

        private void TriggerForgeNextGenVfx(
            ForgeNextGenFxKind kind,
            float durationSeconds,
            NextGenUpgradeCssVfx.UpgradePalette palette,
            int targetLevel,
            string kicker,
            string title,
            string subtitle)
        {
            _forgeFxKind = kind;
            _forgeFxElapsed = 0f;
            _forgeFxDuration = Mathf.Max(0.35f, durationSeconds);
            _forgeFxTargetLevel = targetLevel;
            _forgeFxPalette = palette;
            _forgeFxKicker = kicker ?? "";
            _forgeFxTitle = title ?? "";
            _forgeFxSubtitle = subtitle ?? "";
        }

        private void UpdateForgeNextGenVfx(float dt)
        {
            float safeDt = Mathf.Clamp(dt, 0.001f, 0.05f);
            _forgeAmbientTime += safeDt;
            float hoverTarget = _forgeCtaHovered ? 1f : 0f;
            _forgeCtaHover01 = Mathf.MoveTowards(_forgeCtaHover01, hoverTarget, safeDt * 5.5f);

            if (_view == DwarfModalView.BlacksmithForge && _forgeTab == BlacksmithSubTab.EnhanceWeapon)
            {
                _forgeAmbientOverlay?.MarkDirtyRepaint();
                _forgeCtaFlameOverlay?.MarkDirtyRepaint();
                _forgeCtaSheenOverlay?.MarkDirtyRepaint();
            }

            if (_forgeFxKind == ForgeNextGenFxKind.None)
                return;

            _forgeFxElapsed += safeDt;
            if (_forgeFxElapsed >= _forgeFxDuration)
            {
                _forgeFxKind = ForgeNextGenFxKind.None;
                _forgeFxElapsed = 0f;
                ApplyForgeVfxVisualState();
                return;
            }

            ApplyForgeVfxVisualState();
        }

        private void ApplyForgeVfxVisualState()
        {
            bool active = _forgeFxKind != ForgeNextGenFxKind.None && _forgeFxDuration > 0.01f;
            float t = active ? Mathf.Clamp01(_forgeFxElapsed / _forgeFxDuration) : 1f;

            bool isWeaponFx = active && (_forgeFxKind == ForgeNextGenFxKind.WeaponUpgradeSuccess
                                      || _forgeFxKind == ForgeNextGenFxKind.WeaponUpgradeFail
                                      || _forgeFxKind == ForgeNextGenFxKind.SacrificeXp);
            bool isWeaponSuccess = _forgeFxKind == ForgeNextGenFxKind.WeaponUpgradeSuccess
                                || _forgeFxKind == ForgeNextGenFxKind.SacrificeXp;

            if (_forgeWeaponFocalBox != null)
            {
                if (isWeaponFx)
                {
                    float s = NextGenUpgradeCssVfx.EvaluateElasticPopScale(t, isWeaponSuccess);
                    float shakeX = isWeaponSuccess ? 0f : NextGenUpgradeCssVfx.EvaluateErrorShakeX(t);
                    _forgeWeaponFocalBox.style.scale = new Scale(new Vector3(s, s, 1f));
                    _forgeWeaponFocalBox.style.translate = new Translate(shakeX, 0f, 0f);

                    float rimFlash = Mathf.Clamp01(1f - t * 1.45f);
                    Color baseRim = GetEnhanceStageAuraColor(_forgeCurrentEnhanceLevel);
                    Color targetRim = isWeaponSuccess
                        ? Color.Lerp(baseRim, _forgeFxPalette.Core, rimFlash * 0.85f)
                        : Color.Lerp(baseRim, new Color(1.00f, 0.28f, 0.36f, 1f), rimFlash * 0.92f);
                    SetForgeBorder(_forgeWeaponFocalBox, 2.4f + rimFlash * 1.8f, targetRim, 130f);
                }
                else
                {
                    _forgeWeaponFocalBox.style.scale = new Scale(Vector3.one);
                    _forgeWeaponFocalBox.style.translate = new Translate(0f, 0f, 0f);
                    Color baseRim = GetEnhanceStageAuraColor(_forgeCurrentEnhanceLevel);
                    SetForgeBorder(_forgeWeaponFocalBox, 2.4f, new Color(baseRim.r, baseRim.g, baseRim.b, 0.90f), 130f);
                }
            }

            if (_forgeCtaButton != null)
            {
                bool ignited = active && _forgeFxKind == ForgeNextGenFxKind.WeaponUpgradeSuccess && t < 0.42f;
                if (ignited)
                    _forgeCtaButton.AddToClassList("pd-upgrade-cta-ignited");
                else
                    _forgeCtaButton.RemoveFromClassList("pd-upgrade-cta-ignited");
            }

            if (_forgeBurstOverlay != null)
            {
                _forgeBurstOverlay.style.display = isWeaponFx ? DisplayStyle.Flex : DisplayStyle.None;
                if (isWeaponFx) _forgeBurstOverlay.MarkDirtyRepaint();
            }

            if (_forgeHoloPlaque != null)
            {
                bool showPlaque = isWeaponFx && isWeaponSuccess && !string.IsNullOrEmpty(_forgeFxTitle);
                if (showPlaque)
                {
                    NextGenUpgradeCssVfx.EvaluatePlaqueMotion(t, out float offY, out float sc, out float op);
                    _forgeHoloPlaque.style.display = op > 0.01f ? DisplayStyle.Flex : DisplayStyle.None;
                    _forgeHoloPlaque.style.opacity = op;
                    _forgeHoloPlaque.style.translate = new Translate(0f, offY, 0f);
                    _forgeHoloPlaque.style.scale = new Scale(new Vector3(sc, sc, 1f));
                }
                else
                {
                    _forgeHoloPlaque.style.display = DisplayStyle.None;
                }
            }

            bool isGemFx = active && (_forgeFxKind == ForgeNextGenFxKind.GemFusionSuccess
                                   || _forgeFxKind == ForgeNextGenFxKind.GemFusionFail);
            if (_gemBurstOverlay != null)
            {
                _gemBurstOverlay.style.display = isGemFx ? DisplayStyle.Flex : DisplayStyle.None;
                if (isGemFx) _gemBurstOverlay.MarkDirtyRepaint();
            }
            if (_gemHoloPlaque != null)
            {
                bool showGemPlaque = isGemFx && _forgeFxKind == ForgeNextGenFxKind.GemFusionSuccess && !string.IsNullOrEmpty(_forgeFxTitle);
                if (showGemPlaque)
                {
                    NextGenUpgradeCssVfx.EvaluatePlaqueMotion(t, out float offY, out float sc, out float op);
                    _gemHoloPlaque.style.display = op > 0.01f ? DisplayStyle.Flex : DisplayStyle.None;
                    _gemHoloPlaque.style.opacity = op;
                    _gemHoloPlaque.style.translate = new Translate(0f, offY, 0f);
                    _gemHoloPlaque.style.scale = new Scale(new Vector3(sc, sc, 1f));
                }
                else
                {
                    _gemHoloPlaque.style.display = DisplayStyle.None;
                }
            }
        }

        private static VisualElement BuildHoloCelebrationPlaque(
            string elementName,
            string kickerText,
            string titleText,
            string subtitleText,
            NextGenUpgradeCssVfx.UpgradePalette palette)
        {
            var plaque = new VisualElement { name = elementName, pickingMode = PickingMode.Ignore };
            plaque.AddToClassList("pd-upgrade-holo-plaque");
            plaque.style.position = Position.Absolute;
            plaque.style.top = 14;
            plaque.style.alignSelf = Align.Center;
            plaque.style.minWidth = 260;
            plaque.style.maxWidth = 440;
            plaque.style.borderTopColor = palette.Core;
            plaque.style.borderBottomColor = palette.Primary;
            plaque.style.borderLeftColor = new Color(palette.Primary.r, palette.Primary.g, palette.Primary.b, 0.72f);
            plaque.style.borderRightColor = new Color(palette.Secondary.r, palette.Secondary.g, palette.Secondary.b, 0.72f);

            if (!string.IsNullOrEmpty(kickerText))
            {
                var kicker = new Label(kickerText) { pickingMode = PickingMode.Ignore };
                kicker.style.fontSize = 10f;
                kicker.style.letterSpacing = 2.0f;
                kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
                kicker.style.color = palette.Secondary;
                kicker.style.unityTextAlign = TextAnchor.MiddleCenter;
                kicker.style.marginBottom = 2;
                plaque.Add(kicker);
            }

            var title = new Label(titleText) { pickingMode = PickingMode.Ignore };
            title.style.fontSize = 19f;
            title.style.letterSpacing = 1.1f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = palette.Primary;
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.textShadow = new TextShadow
            {
                offset = Vector2.zero,
                blurRadius = 10f,
                color = new Color(palette.Primary.r, palette.Primary.g, palette.Primary.b, 0.65f)
            };
            plaque.Add(title);

            if (!string.IsNullOrEmpty(subtitleText))
            {
                var sub = new Label(subtitleText) { pickingMode = PickingMode.Ignore };
                sub.style.fontSize = 11.5f;
                sub.style.unityFontStyleAndWeight = FontStyle.Bold;
                sub.style.color = new Color(0.92f, 0.96f, 1.00f, 0.96f);
                sub.style.unityTextAlign = TextAnchor.MiddleCenter;
                sub.style.marginTop = 2;
                sub.style.whiteSpace = WhiteSpace.Normal;
                plaque.Add(sub);
            }

            return plaque;
        }

        private void UpdateDismantleModalVfx(float dt)
        {
            if (_dismantleFxTimer <= 0f) return;
            _dismantleFxTimer = Mathf.Max(0f, _dismantleFxTimer - Mathf.Max(0.001f, dt));
            float p = 1f - (_dismantleFxTimer / DismantleFxDuration); // 0 -> 1

            if (_dismantleModalCard != null)
            {
                float s = NextGenUpgradeCssVfx.EvaluateElasticPopScale(p, isSuccess: true);
                _dismantleModalCard.style.scale = new Scale(new Vector3(s, s, 1f));
            }
            if (_dismantleFlashOverlay != null)
            {
                _dismantleFlashOverlay.style.display = _dismantleFxTimer > 0f ? DisplayStyle.Flex : DisplayStyle.None;
                _dismantleFlashOverlay.MarkDirtyRepaint();
            }
        }

        public void CloseEnchantResultModal()
        {
            if (_enchantResultModal == null) return;
            _enchantResultModal = null;
            _enchantResultElapsed = 0f;
            _enchantResultBackdropVfx = null;
            _enchantResultCard = null;
            _enchantResultCardVfx = null;
            RebuildView();
        }

        private void UpdateEnchantResultModalVfx(float dt)
        {
            if (_enchantResultModal == null) return;
            float safeDt = Mathf.Clamp(dt, 0.001f, 0.05f);
            _enchantResultElapsed += safeDt;

            _enchantResultBackdropVfx?.MarkDirtyRepaint();
            _enchantResultCardVfx?.MarkDirtyRepaint();

            if (_enchantResultCard != null)
            {
                if (_enchantResultModal.IsSuccess)
                {
                    float tOpen = Mathf.Clamp01(_enchantResultElapsed / 0.44f);
                    float sc = tOpen < 1f
                        ? NextGenUpgradeCssVfx.EvaluateElasticPopScale(tOpen, isSuccess: true)
                        : 1f;
                    _enchantResultCard.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    _enchantResultCard.style.translate = new Translate(0f, 0f, 0f);
                }
                else
                {
                    // Tremor físico de impacto ao falhar (0 -> 0.38s)
                    float shakeX = 0f;
                    float shakeY = 0f;
                    if (_enchantResultElapsed < 0.38f)
                    {
                        float decay = 1f - (_enchantResultElapsed / 0.38f);
                        shakeX = Mathf.Sin(_enchantResultElapsed * 58f) * 9.5f * decay;
                        shakeY = Mathf.Cos(_enchantResultElapsed * 44f) * 3.5f * decay;
                    }
                    float tIn = Mathf.Clamp01(_enchantResultElapsed / 0.18f);
                    float sc = Mathf.Lerp(0.92f, 1.0f, tIn);
                    _enchantResultCard.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    _enchantResultCard.style.translate = new Translate(shakeX, shakeY, 0f);
                }
            }
        }

        /// <summary>
        /// Modal AAA de Resultado do Encantamento com 2 artes exclusivas e efeitos CSS/Painter2D distintos:
        /// - Positivo (Sucesso): moldura celestial ouro/ciano, raios estelares girando, onda prismática e botão alado personalizado.
        /// - Negativo (Falha): moldura obsidiana/magma rachada, pulso carmesim, raios instáveis nos cantos e botão rubi forjado.
        /// </summary>
        private VisualElement BuildEnchantResultModalOverlay(EnchantResultModalData data)
        {
            bool ok = data.IsSuccess;
            bool pt = GameSettingsManager.CurrentLanguage == PlanetDiscover.Core.GameLanguage.BR
                   || GameSettingsManager.CurrentLanguage == PlanetDiscover.Core.GameLanguage.PT;

            const float cardW = 660f;
            const float cardH = 495f;

            var backdrop = new VisualElement { name = ok ? "enchant_result_modal_success_backdrop" : "enchant_result_modal_fail_backdrop" };
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0; backdrop.style.top = 0; backdrop.style.right = 0; backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = ok
                ? new Color(0.012f, 0.020f, 0.055f, 0.86f)
                : new Color(0.045f, 0.012f, 0.022f, 0.88f);
            backdrop.style.alignItems = Align.Center;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.RegisterCallback<MouseDownEvent>(evt =>
            {
                if (evt.target == backdrop)
                {
                    CloseEnchantResultModal();
                    evt.StopPropagation();
                }
            });

            // Camada cinematográfica full-screen atrás do card (raios celestiais/ondas no sucesso, fraturas/brasas na falha)
            var bgVfx = new VisualElement { name = "enchant_result_backdrop_vfx", pickingMode = PickingMode.Ignore };
            bgVfx.style.position = Position.Absolute;
            bgVfx.style.left = 0; bgVfx.style.top = 0; bgVfx.style.right = 0; bgVfx.style.bottom = 0;
            bgVfx.generateVisualContent += ctx =>
            {
                Rect r = bgVfx.contentRect;
                NextGenUpgradeCssVfx.PaintEnchantResultModalBackdropVfx(
                    ctx.painter2D,
                    r,
                    cardW,
                    cardH,
                    _enchantResultElapsed,
                    ok);
            };
            backdrop.Add(bgVfx);
            _enchantResultBackdropVfx = bgVfx;

            // Card Principal com Arte Personalizada 4:3 (Positivo vs Negativo)
            var card = new VisualElement { name = ok ? "enchant_result_modal_card_success" : "enchant_result_modal_card_fail" };
            card.AddToClassList("pd-enchant-result-card");
            card.AddToClassList(ok ? "pd-enchant-result-card--success" : "pd-enchant-result-card--fail");
            card.style.width = cardW;
            card.style.height = cardH;
            card.style.maxWidth = Length.Percent(94);
            card.style.maxHeight = Length.Percent(92);
            card.style.position = Position.Relative;
            card.style.flexDirection = FlexDirection.Column;
            card.style.alignItems = Align.Center;
            card.style.justifyContent = Justify.SpaceBetween;
            card.style.paddingTop = 52;
            card.style.paddingBottom = 38;
            card.style.paddingLeft = 58;
            card.style.paddingRight = 58;

            var frameTex = Resources.Load<Texture2D>(ok ? ForgeResultModalSuccessArtPath : ForgeResultModalFailArtPath);
            if (frameTex != null)
            {
                var bgImg = new Image { image = frameTex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
                bgImg.style.position = Position.Absolute;
                bgImg.style.left = 0; bgImg.style.top = 0; bgImg.style.right = 0; bgImg.style.bottom = 0;
                card.Add(bgImg);
            }

            // Varredura specular glassmórfica / pulso interno
            var cardVfx = new VisualElement { name = "enchant_result_card_vfx", pickingMode = PickingMode.Ignore };
            cardVfx.style.position = Position.Absolute;
            cardVfx.style.left = 0; cardVfx.style.top = 0; cardVfx.style.right = 0; cardVfx.style.bottom = 0;
            cardVfx.generateVisualContent += ctx =>
            {
                NextGenUpgradeCssVfx.PaintEnchantResultModalCardOverlayVfx(
                    ctx.painter2D,
                    cardVfx.contentRect,
                    _enchantResultElapsed,
                    ok);
            };
            card.Add(cardVfx);
            _enchantResultCardVfx = cardVfx;
            _enchantResultCard = card;

            // Botão Circular Personalizado [✕] no Canto Superior Direito
            var closeX = new Button(CloseEnchantResultModal) { name = "btn_enchant_result_close_x", text = "✕" };
            closeX.AddToClassList("pd-enchant-close-x");
            closeX.AddToClassList(ok ? "pd-enchant-close-x--success" : "pd-enchant-close-x--fail");
            closeX.style.position = Position.Absolute;
            closeX.style.top = 26;
            closeX.style.right = 26;
            card.Add(closeX);

            // 1. Cabeçalho (Kicker + Título Nítido)
            var header = new VisualElement { pickingMode = PickingMode.Ignore };
            header.style.alignItems = Align.Center;
            header.style.width = Length.Percent(100);

            string kickerTxt = ok
                ? (data.UnlockedRuneSlot
                    ? (pt ? "✦  SLOT DE RUNA DESBLOQUEADO  ✦" : "✦  RUNE SLOT UNLOCKED  ✦")
                    : (pt ? "✦  ENCANTAMENTO BEM-SUCEDIDO  ✦" : "✦  ENCHANTMENT SUCCEEDED  ✦"))
                : (pt ? "⚠  ENCANTAMENTO FALHOU  ⚠" : "⚠  ENCHANTMENT FAILED  ⚠");

            var kickerPill = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerPill.style.paddingLeft = 14; kickerPill.style.paddingRight = 14;
            kickerPill.style.paddingTop = 3; kickerPill.style.paddingBottom = 3;
            kickerPill.style.marginBottom = 6;
            kickerPill.style.backgroundColor = ok
                ? new Color(0.06f, 0.14f, 0.28f, 0.88f)
                : new Color(0.24f, 0.05f, 0.08f, 0.90f);
            SetForgeBorder(kickerPill, 1.2f,
                ok ? new Color(0.32f, 0.92f, 1.00f, 0.78f) : new Color(1.00f, 0.36f, 0.26f, 0.82f), 99f);

            var kickerLbl = new Label(kickerTxt) { pickingMode = PickingMode.Ignore };
            kickerLbl.style.fontSize = 10.5f;
            kickerLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            kickerLbl.style.letterSpacing = 1.8f;
            kickerLbl.style.color = ok ? new Color(0.62f, 0.96f, 1.00f) : new Color(1.00f, 0.68f, 0.56f);
            kickerPill.Add(kickerLbl);
            header.Add(kickerPill);

            string titleTxt = ok
                ? (pt ? $"ARMA APRIMORADA  +{data.NewLevel}" : $"WEAPON ENHANCED  +{data.NewLevel}")
                : (pt ? "FORJA INSTÁVEL" : "UNSTABLE FORGE");
            var titleLbl = new Label(titleTxt) { pickingMode = PickingMode.Ignore };
            titleLbl.style.fontSize = 24f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.letterSpacing = 2.0f;
            titleLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            titleLbl.style.color = ok ? new Color(1.00f, 0.96f, 0.80f) : new Color(1.00f, 0.82f, 0.80f);
            titleLbl.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 2f),
                blurRadius = 10f,
                color = ok ? new Color(0.18f, 0.78f, 1.00f, 0.70f) : new Color(0.98f, 0.18f, 0.22f, 0.78f)
            };
            header.Add(titleLbl);
            card.Add(header);

            // 2. Centro: Medalhão da Arma + Evolução ou Diagnóstico da Falha
            var centerWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            centerWrap.style.width = Length.Percent(100);
            centerWrap.style.flexDirection = FlexDirection.Column;
            centerWrap.style.alignItems = Align.Center;
            centerWrap.style.flexGrow = 1;
            centerWrap.style.justifyContent = Justify.Center;

            var weaponRow = new VisualElement { pickingMode = PickingMode.Ignore };
            weaponRow.style.flexDirection = FlexDirection.Row;
            weaponRow.style.alignItems = Align.Center;
            weaponRow.style.justifyContent = Justify.Center;
            weaponRow.style.width = Length.Percent(100);
            weaponRow.style.marginBottom = 12;

            var weaponMedal = new VisualElement { pickingMode = PickingMode.Ignore };
            weaponMedal.style.width = 96; weaponMedal.style.height = 96;
            weaponMedal.style.marginRight = 16;
            weaponMedal.style.flexShrink = 0;
            weaponMedal.style.paddingLeft = 8; weaponMedal.style.paddingRight = 8;
            weaponMedal.style.paddingTop = 8; weaponMedal.style.paddingBottom = 8;
            weaponMedal.style.alignItems = Align.Center;
            weaponMedal.style.justifyContent = Justify.Center;
            weaponMedal.style.backgroundColor = ok
                ? new Color(0.05f, 0.09f, 0.20f, 0.95f)
                : new Color(0.16f, 0.05f, 0.08f, 0.95f);
            SetForgeBorder(weaponMedal, 2.2f,
                ok ? new Color(1.00f, 0.84f, 0.36f, 0.95f) : new Color(0.98f, 0.30f, 0.26f, 0.92f), 12f);

            var wpnTex = !string.IsNullOrEmpty(data.WeaponId)
                ? SplitCharacterModalPanel.ResolveItemIconTexture(data.WeaponId)
                : null;
            if (wpnTex != null)
            {
                var wImg = new Image { image = wpnTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                wImg.style.width = Length.Percent(100);
                wImg.style.height = Length.Percent(100);
                weaponMedal.Add(wImg);
            }
            weaponRow.Add(weaponMedal);

            var infoCol = new VisualElement { pickingMode = PickingMode.Ignore };
            infoCol.style.flexGrow = 1;
            infoCol.style.minWidth = 0;
            infoCol.style.flexDirection = FlexDirection.Column;
            infoCol.style.justifyContent = Justify.Center;

            string displayWpnName = !string.IsNullOrWhiteSpace(data.WeaponName) ? data.WeaponName : "Arma Forjada";
            var wpnNameLbl = new Label(displayWpnName) { pickingMode = PickingMode.Ignore };
            wpnNameLbl.style.fontSize = 15.5f;
            wpnNameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            wpnNameLbl.style.color = Color.white;
            wpnNameLbl.style.whiteSpace = WhiteSpace.Normal;
            wpnNameLbl.style.marginBottom = 8;
            infoCol.Add(wpnNameLbl);

            var chipsRow = new VisualElement { pickingMode = PickingMode.Ignore };
            chipsRow.style.flexDirection = FlexDirection.Row;
            chipsRow.style.width = Length.Percent(100);

            if (ok)
            {
                int pctGain = Mathf.RoundToInt((data.NewMultiplier - data.PrevMultiplier) * 100f);
                chipsRow.Add(BuildEnchantStatChip(
                    pt ? "NÍVEL" : "LEVEL",
                    $"+{data.PrevLevel}  →  +{data.NewLevel}",
                    new Color(1.00f, 0.88f, 0.44f),
                    isFail: false,
                    marginRight: 8));
                chipsRow.Add(BuildEnchantStatChip(
                    pt ? "PODER DA ARMA" : "WEAPON POWER",
                    $"×{data.PrevMultiplier:0.00} → ×{data.NewMultiplier:0.00}" + (pctGain > 0 ? $" (+{pctGain}%)" : ""),
                    new Color(0.42f, 0.96f, 1.00f),
                    isFail: false,
                    marginRight: 0));
            }
            else
            {
                chipsRow.Add(BuildEnchantStatChip(
                    pt ? "NÍVEL PRESERVADO" : "LEVEL KEPT",
                    $"+{data.PrevLevel}",
                    new Color(1.00f, 0.72f, 0.62f),
                    isFail: true,
                    marginRight: 8));
                chipsRow.Add(BuildEnchantStatChip(
                    pt ? "STATUS" : "STATUS",
                    pt ? "NÃO APRIMORADO" : "NOT ENHANCED",
                    new Color(1.00f, 0.46f, 0.48f),
                    isFail: true,
                    marginRight: 0));
            }
            infoCol.Add(chipsRow);
            weaponRow.Add(infoCol);
            centerWrap.Add(weaponRow);

            // Caixa limpa de mensagem detalhada (conquista / motivo da falha)
            var detailBox = new VisualElement { pickingMode = PickingMode.Ignore };
            detailBox.style.width = Length.Percent(100);
            detailBox.style.paddingLeft = 14; detailBox.style.paddingRight = 14;
            detailBox.style.paddingTop = 9; detailBox.style.paddingBottom = 9;
            detailBox.style.backgroundColor = ok
                ? new Color(0.04f, 0.10f, 0.22f, 0.84f)
                : new Color(0.20f, 0.05f, 0.08f, 0.88f);
            SetForgeBorder(detailBox, 1.2f,
                ok ? new Color(0.32f, 0.84f, 1.00f, 0.45f) : new Color(0.98f, 0.32f, 0.30f, 0.56f), 8f);

            var detailLbl = new Label(string.IsNullOrWhiteSpace(data.DetailMessage)
                ? (ok ? "Energia cósmica selada com perfeição na lâmina!" : "A forja não conseguiu estabilizar o encantamento.")
                : data.DetailMessage) { pickingMode = PickingMode.Ignore };
            detailLbl.style.fontSize = 11.5f;
            detailLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            detailLbl.style.whiteSpace = WhiteSpace.Normal;
            detailLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            detailLbl.style.color = ok ? new Color(0.84f, 0.96f, 1.00f) : new Color(1.00f, 0.82f, 0.78f);
            detailBox.Add(detailLbl);
            centerWrap.Add(detailBox);

            card.Add(centerWrap);

            // 3. Rodapé: Botão Personalizado Esculpido de Fechar (Asas Ouro/Ciano no Sucesso | Ferro/Rubi na Falha)
            var closeBtn = new Button(CloseEnchantResultModal) { name = "btn_enchant_result_close" };
            closeBtn.AddToClassList("pd-enchant-close-btn");
            closeBtn.AddToClassList(ok ? "pd-enchant-close-btn--success" : "pd-enchant-close-btn--fail");
            closeBtn.style.width = ok ? 292 : 244;
            closeBtn.style.height = 76;
            closeBtn.style.flexShrink = 0;
            closeBtn.style.marginTop = 8;
            closeBtn.style.position = Position.Relative;

            var btnArt = Resources.Load<Texture2D>(ok ? ForgeResultCloseBtnSuccessArtPath : ForgeResultCloseBtnFailArtPath);
            if (btnArt != null)
            {
                closeBtn.style.backgroundImage = new StyleBackground(btnArt);
                closeBtn.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            }
            else
            {
                closeBtn.AddToClassList("pd-tw-btn");
                closeBtn.AddToClassList(ok ? "pd-tw-btn-gold" : "pd-tw-btn-forge-locked");
            }

            var closeBtnLbl = new Label(ok
                ? (pt ? "✦  FECHAR  ✦" : "✦  CLOSE  ✦")
                : (pt ? "✕  FECHAR" : "✕  CLOSE")) { pickingMode = PickingMode.Ignore };
            closeBtnLbl.style.fontSize = 14.5f;
            closeBtnLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            closeBtnLbl.style.letterSpacing = 2.0f;
            closeBtnLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            closeBtnLbl.style.color = ok ? new Color(1.00f, 0.98f, 0.88f) : new Color(1.00f, 0.88f, 0.84f);
            closeBtnLbl.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 2f),
                blurRadius = 6f,
                color = new Color(0f, 0f, 0f, 0.98f)
            };
            closeBtn.Add(closeBtnLbl);
            card.Add(closeBtn);

            backdrop.Add(card);
            return backdrop;
        }

        private static VisualElement BuildEnchantStatChip(string caption, string value, Color valueColor, bool isFail, float marginRight)
        {
            var chip = new VisualElement { pickingMode = PickingMode.Ignore };
            chip.AddToClassList("pd-enchant-stat-chip");
            if (isFail) chip.AddToClassList("pd-enchant-stat-chip--fail");
            chip.style.marginRight = marginRight;

            var capLbl = new Label(caption) { pickingMode = PickingMode.Ignore };
            capLbl.style.fontSize = 9.5f;
            capLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            capLbl.style.letterSpacing = 1.1f;
            capLbl.style.color = isFail ? new Color(0.94f, 0.66f, 0.66f) : new Color(0.68f, 0.84f, 0.96f);
            capLbl.style.marginBottom = 2;
            chip.Add(capLbl);

            var valLbl = new Label(value) { pickingMode = PickingMode.Ignore };
            valLbl.style.fontSize = 13f;
            valLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            valLbl.style.color = valueColor;
            chip.Add(valLbl);

            return chip;
        }

        /// <summary>Modal rápido AAA com burst vetorial next-gen exibindo o item desmontado e os recursos extraídos.</summary>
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
            card.style.overflow = Overflow.Hidden;
            _dismantleModalCard = card;

            // Efeito visual next-gen Painter2D: ondas cromáticas + flare anamórfico + faíscas + sheen diagonal
            var dismantlePalette = new NextGenUpgradeCssVfx.UpgradePalette
            {
                Primary = new Color(1.00f, 0.82f, 0.32f, 1f),
                Secondary = new Color(0.32f, 0.92f, 1.00f, 1f),
                Core = new Color(1.00f, 0.98f, 0.90f, 1f)
            };
            var flashOverlay = new VisualElement { name = "dismantle_nextgen_burst", pickingMode = PickingMode.Ignore };
            flashOverlay.style.position = Position.Absolute;
            flashOverlay.style.left = 0; flashOverlay.style.top = 0; flashOverlay.style.right = 0; flashOverlay.style.bottom = 0;
            flashOverlay.style.display = _dismantleFxTimer > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            flashOverlay.generateVisualContent += ctx =>
            {
                if (_dismantleFxTimer <= 0f) return;
                Rect r = flashOverlay.contentRect;
                float progress = Mathf.Clamp01(1f - (_dismantleFxTimer / DismantleFxDuration));
                NextGenUpgradeCssVfx.PaintUpgradeBurst(
                    ctx.painter2D,
                    r,
                    new Vector2(r.width * 0.5f, r.height * 0.34f),
                    Mathf.Min(r.width, r.height) * 0.24f,
                    progress,
                    dismantlePalette,
                    isSuccess: true,
                    intensityScale: 0.95f);
            };
            _dismantleFlashOverlay = flashOverlay;

            var sparkHost = new VisualElement { pickingMode = PickingMode.Ignore };
            sparkHost.style.display = DisplayStyle.None;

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
            bool isMissionActive = _session?.Journey != null
                && _session.Journey.Chapter02Completed
                && _session.Journey.DwarfForgeMission == DwarfForgeMissionStage.GoToForgeAndLearn;

            card.style.width = 980;
            card.style.paddingLeft = 24; card.style.paddingRight = 24;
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

            var title = new Label(isMissionActive
                ? "MISSÃO DA FORJA — MAESTRIA & OFICINA DO FERREIRO (+0 → +17)"
                : "COMO FUNCIONA A MAESTRIA & FORJA DE ARMAS (+0 → +17)");
            title.style.fontSize = 18;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(1.0f, 0.88f, 0.40f);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 4;
            card.Add(title);

            var quote = new Label("\"Cada arma tem seu tipo e sua Maestria! Abatendo monstros sua arma sobe até +17 (10 XP de mob = 1 XP), fortalecendo aquela arma 100% e compartilhando a Maestria com todas do mesmo tipo!\" — O Anão Ferreiro");
            quote.style.fontSize = 12;
            quote.style.color = new Color(0.84f, 0.92f, 0.98f);
            quote.style.unityTextAlign = TextAnchor.MiddleCenter;
            quote.style.whiteSpace = WhiteSpace.Normal;
            quote.style.marginBottom = 10;
            card.Add(quote);

            // 4 Passos Práticos: Como Funciona a Maestria & Forja (+0 -> +17)
            var howGrid = new VisualElement();
            howGrid.style.flexDirection = FlexDirection.Row;
            howGrid.style.flexWrap = Wrap.Wrap;
            howGrid.style.justifyContent = Justify.SpaceBetween;
            howGrid.style.marginBottom = 10;

            howGrid.Add(BuildForgeRuleStepCard(
                "1. COMBATE & MAESTRIA (+0 → +17)",
                "Matar monstros evolui a arma equipada: a cada 10 XP do mob a arma ganha 1 XP! Meta inicial de 350 XP (+0→+1), subindo +150%, +300%, +450%... até +17 (+220% ATK/MAG).",
                new Color(1.00f, 0.82f, 0.30f)));
            howGrid.Add(BuildForgeRuleStepCard(
                "2. MAESTRIA POR TIPO DE ARMA",
                "Espadas, Machados, Cajados, Arcos e cada tipo têm Maestria própria! Vale 100% na arma equipada e compartilha bônus de ATQ/MAG, Crítico e Precisão com TODAS as outras armas daquele tipo.",
                new Color(0.32f, 0.88f, 1.00f)));
            howGrid.Add(BuildForgeRuleStepCard(
                "3. FORJA, SACRIFÍCIO LEVE & 6 RUNAS",
                "Sacrificar armas da mesma Tier dá apenas um pequeno reforço simbólico de XP. Nos marcos +2, +4, +6, +8, +10 e +11 você libera até 6 espaços de Runa e acende a aura 3D da lâmina!",
                new Color(0.72f, 0.54f, 1.00f)));
            howGrid.Add(BuildForgeRuleStepCard(
                "4. GEMAS (2→1) & DESMONTAR SOBRAS",
                "Funda 2 Gemas iguais em 1 mais forte na aba GEMAS & RUNAS, e desmonte equipamentos sobrando para obter Metais e Minerais para a bigorna!",
                new Color(0.30f, 0.92f, 0.66f)));
            card.Add(howGrid);

            // Banner 16:9 da Arte Oficial do Anão explicando as 4 espadas (Preta -> Meio Colorida -> Colorida -> Divina!)
            var artFrame = new VisualElement();
            artFrame.style.height = 220;
            artFrame.style.backgroundColor = new Color(0.03f, 0.04f, 0.08f, 0.95f);
            artFrame.style.borderTopWidth = 1; artFrame.style.borderBottomWidth = 1;
            artFrame.style.borderLeftWidth = 1; artFrame.style.borderRightWidth = 1;
            artFrame.style.borderTopColor = new Color(0.35f, 0.55f, 0.78f, 0.7f);
            artFrame.style.borderBottomColor = new Color(0.35f, 0.55f, 0.78f, 0.7f);
            artFrame.style.borderLeftColor = new Color(0.35f, 0.55f, 0.78f, 0.7f);
            artFrame.style.borderRightColor = new Color(0.35f, 0.55f, 0.78f, 0.7f);
            artFrame.style.marginBottom = 10;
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
                var fallbackLbl = new Label("EVOLUÇÃO VISUAL DA LÂMINA NA BIGORNA (+0 → +17)");
                fallbackLbl.style.fontSize = 13;
                fallbackLbl.style.color = new Color(0.70f, 0.80f, 0.92f);
                fallbackLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                fallbackLbl.style.whiteSpace = WhiteSpace.Normal;
                artFrame.Add(fallbackLbl);
            }
            card.Add(artFrame);

            // 4 Cartões Visuais Ultra-Diretos (Preta -> Meio Colorida -> Colorida -> Suprema +17!)
            var stagesRow = new VisualElement();
            stagesRow.style.flexDirection = FlexDirection.Row;
            stagesRow.style.justifyContent = Justify.SpaceBetween;
            stagesRow.style.marginBottom = 12;

            stagesRow.Add(BuildGlowStageBadge("+0 / +1", "AÇO PURO", "Sem brilho · 350 XP p/ +1", new Color(0.36f, 0.38f, 0.44f)));
            stagesRow.Add(BuildGlowStageBadge("+2 → +4", "MEIO COLORIDA", "Aura ciano suave + Runas 1–2", new Color(0.30f, 0.82f, 1.00f)));
            stagesRow.Add(BuildGlowStageBadge("+5 → +7", "COLORIDA VIVA", "Brilho forte + faíscas + Runa 3", new Color(0.68f, 0.48f, 1.00f)));
            stagesRow.Add(BuildGlowStageBadge("+8 → +17", "SUPREMA CÓSMICA", "Aura máxima + Anel Rúnico + 6 Runas!", new Color(1.00f, 0.82f, 0.28f)));
            card.Add(stagesRow);

            var okBtn = new Button(() => CloseEnchantGlowGuide(markAsSeen: true))
            {
                text = isMissionActive
                    ? "✓ ENTENDI COMO A FORJA FUNCIONA! (CONCLUIR MISSÃO)"
                    : "ENTENDI — VAMOS FORJAR!"
            };
            okBtn.AddToClassList("pd-tw-btn");
            okBtn.AddToClassList("pd-tw-btn-gold");
            okBtn.style.height = 44;
            okBtn.style.fontSize = 14;
            card.Add(okBtn);

            backdrop.Add(card);
            return backdrop;
        }

        private static VisualElement BuildForgeRuleStepCard(string heading, string body, Color accent)
        {
            var box = new VisualElement();
            box.style.width = Length.Percent(49.2f);
            box.style.paddingLeft = 12; box.style.paddingRight = 12;
            box.style.paddingTop = 8; box.style.paddingBottom = 8;
            box.style.marginBottom = 8;
            box.style.backgroundColor = new Color(0.07f, 0.11f, 0.20f, 0.96f);
            box.style.borderLeftWidth = 3;
            box.style.borderTopWidth = 1; box.style.borderBottomWidth = 1; box.style.borderRightWidth = 1;
            box.style.borderLeftColor = accent;
            box.style.borderTopColor = new Color(accent.r, accent.g, accent.b, 0.32f);
            box.style.borderBottomColor = new Color(accent.r, accent.g, accent.b, 0.24f);
            box.style.borderRightColor = new Color(accent.r, accent.g, accent.b, 0.24f);
            box.style.borderTopLeftRadius = 7; box.style.borderTopRightRadius = 7;
            box.style.borderBottomLeftRadius = 7; box.style.borderBottomRightRadius = 7;

            var h = new Label(heading);
            h.style.fontSize = 12;
            h.style.unityFontStyleAndWeight = FontStyle.Bold;
            h.style.color = accent;
            h.style.marginBottom = 3;
            box.Add(h);

            var b = new Label(body);
            b.style.fontSize = 11;
            b.style.color = new Color(0.88f, 0.93f, 0.98f);
            b.style.whiteSpace = WhiteSpace.Normal;
            box.Add(b);
            return box;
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
                        lvTag.style.right = 2; lvTag.style.bottom = 7;
                        lvTag.style.fontSize = 9.5f;
                        lvTag.style.unityFontStyleAndWeight = FontStyle.Bold;
                        lvTag.style.color = goldAccent;
                        lvTag.style.backgroundColor = new Color(0f, 0f, 0f, 0.78f);
                        lvTag.style.paddingLeft = 3; lvTag.style.paddingRight = 3;
                        slot.Add(lvTag);
                    }
                    var slotDef = ItemCatalog.Get(wId);
                    var microBar = WeaponMasteryXpBarView.Build(_session?.WeaponEnchants, slotDef, WeaponMasteryBarSize.MicroStrip);
                    if (microBar != null)
                    {
                        microBar.style.position = Position.Absolute;
                        microBar.style.left = 2; microBar.style.right = 2; microBar.style.bottom = 2;
                        microBar.style.width = StyleKeyword.Auto;
                        slot.Add(microBar);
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

            // Card Inferior Esquerdo: Status da Arma Selecionada + Maestria + Preview (+0 → +17)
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

            var masterySnap = BlacksmithEnchantAndDismantleSystem.ComputeWeaponMasterySnapshot(_session?.WeaponEnchants, _selectedForgeWeaponId);
            var detMeta = new VisualElement();
            detMeta.style.flexGrow = 1; detMeta.style.minWidth = 0;
            var detName = new Label(targetDef != null ? $"{targetDef.Name}  +{curLv}/{BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel}" : "Selecione uma arma");
            detName.style.fontSize = 13.5f;
            detName.style.unityFontStyleAndWeight = FontStyle.Bold;
            detName.style.color = new Color(0.56f, 0.92f, 1.0f);
            detName.style.whiteSpace = WhiteSpace.Normal;
            detMeta.Add(detName);

            float curMult = BlacksmithEnchantAndDismantleSystem.GetDamageBonusMultiplier(curLv);
            float nextMult = BlacksmithEnchantAndDismantleSystem.GetDamageBonusMultiplier(Math.Min(BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel, curLv + 1));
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
            statColR.Add(MakeForgeStatLine($"Tipo: {masterySnap.WeaponKindDisplayName}", new Color(0.98f, 0.86f, 0.42f)));
            statColR.Add(MakeForgeStatLine($"Maestria: Nv.{masterySnap.TypeMasteryLevel}/{BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel}", new Color(0.76f, 0.64f, 1.00f)));
            statColR.Add(MakeForgeStatLine($"Runas: {unlockedRunes}/6 · T{reqTier}", cyanAccent));

            statGrid.Add(statColL);
            statGrid.Add(statColR);
            detMeta.Add(statGrid);
            detTop.Add(detMeta);
            detailCard.Add(detTop);

            // Faixa Preview (+2 -> +4 -> +6 -> +8 -> +10 -> +11) de desbloqueio das 6 Runas
            var prevTitle = new Label("Preview · Marcos de Brilho & 6 Runas (+0 → +17)");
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

            // Topo: Card ALTAR DE ENERGIA + Barra Personalizada CSS/Painter2D de XP & Maestria (+0 → +17)
            var altarHeaderCard = new VisualElement();
            altarHeaderCard.style.flexShrink = 0;
            altarHeaderCard.style.backgroundColor = cardBgCol;
            altarHeaderCard.style.paddingLeft = 12; altarHeaderCard.style.paddingRight = 12;
            altarHeaderCard.style.paddingTop = 8; altarHeaderCard.style.paddingBottom = 8;
            altarHeaderCard.style.marginBottom = 8;
            altarHeaderCard.style.alignItems = Align.Stretch;
            SetForgeBorder(altarHeaderCard, 1.4f, cardBorderCol, 6f);

            var altarTitle = new Label("ALTAR DE ENERGIA & MAESTRIA DA ARMA");
            altarTitle.style.fontSize = 13.5f;
            altarTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            altarTitle.style.color = new Color(0.96f, 0.94f, 0.88f);
            altarTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            altarTitle.style.marginBottom = 2;
            altarHeaderCard.Add(altarTitle);

            int curXp = rec != null ? rec.CurrentXp : 0;
            string forgeSuffix = cost != null
                ? $"Forja: {cost.SuccessChance * 100f:0.#}%{(cost.RegressionChance > 0f ? $" (Risco → +{cost.RegressionTargetLevel})" : "")}"
                : null;
            var masteryWidget = targetDef != null
                ? WeaponMasteryXpBarView.Build(_session?.WeaponEnchants, targetDef, WeaponMasteryBarSize.FullCard, extraBarSuffix: forgeSuffix, showForgeHint: true)
                : null;
            if (masteryWidget != null)
            {
                masteryWidget.style.marginTop = 2;
                masteryWidget.style.marginBottom = 0;
                altarHeaderCard.Add(masteryWidget);
            }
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

            // Camada de vídeo do evento de encantamento (usada apenas se um vídeo existir em StreamingAssets)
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

            _forgeCurrentEnhanceLevel = curLv;
            _forgeAmbientPalette = NextGenUpgradeCssVfx.GetWeaponEnhancePalette(curLv);

            // Camada ambiente futurista (anéis orbitais, marcações de precisão e brilho vivo atrás da vitrine)
            const float focalDiameter = 260f;
            var ambientOverlay = new VisualElement { name = "BlacksmithAltarAmbientLayer", pickingMode = PickingMode.Ignore };
            ambientOverlay.style.position = Position.Absolute;
            ambientOverlay.style.left = 0; ambientOverlay.style.right = 0;
            ambientOverlay.style.top = 0; ambientOverlay.style.bottom = 0;
            ambientOverlay.generateVisualContent += ctx =>
            {
                Rect r = ambientOverlay.contentRect;
                if (r.width < 16f || r.height < 16f) return;
                Vector2 c = new Vector2(r.width * 0.5f, r.height * 0.425f);
                NextGenUpgradeCssVfx.PaintAltarAmbientAura(
                    ctx.painter2D,
                    r,
                    c,
                    focalDiameter * 0.5f,
                    _forgeAmbientTime,
                    _forgeAmbientPalette.Primary,
                    _forgeAmbientPalette.Secondary,
                    _forgeReadyToForge,
                    _forgeCurrentEnhanceLevel);
            };
            altarStage.Add(ambientOverlay);
            _forgeAmbientOverlay = ambientOverlay;

            // Vitrine central ampliada (260x260) centralizada exatamente no centro geométrico do Anel Dourado (50% X, 42.5% Y)!
            VisualElement forge3DViewport = null;
            if (!string.IsNullOrEmpty(_selectedForgeWeaponId))
            {
                var forgeOpts = Item3DViewportOptions.CreateDefault(ForgeFocal3DOwnerKey, stageAuraColor);
                forgeOpts.LightingPreset = Item3DLightingPreset.ForgeWarm;
                forgeOpts.Interactive = true;
                forgeOpts.ShowCompactToolbar = true;
                forgeOpts.CircularClip = true;
                forge3DViewport = Item3DViewportFactory.TryCreateInteractive3DViewport(_selectedForgeWeaponId, forgeOpts);
            }
            bool forgeHas3D = forge3DViewport != null;

            var weaponFocalBox = new VisualElement { pickingMode = forgeHas3D ? PickingMode.Position : PickingMode.Ignore };
            weaponFocalBox.name = "BlacksmithWeaponFocalCircle";
            weaponFocalBox.AddToClassList("pd-upgrade-focal-ring");
            weaponFocalBox.style.position = Position.Absolute;
            weaponFocalBox.style.left = Length.Percent(50);
            weaponFocalBox.style.top = Length.Percent(42.5f);
            weaponFocalBox.style.marginLeft = -focalDiameter * 0.5f;
            weaponFocalBox.style.marginTop = -focalDiameter * 0.5f;
            weaponFocalBox.style.width = focalDiameter;
            weaponFocalBox.style.height = focalDiameter;
            weaponFocalBox.style.overflow = Overflow.Hidden;
            weaponFocalBox.style.backgroundColor = new Color(0.012f, 0.018f, 0.034f, 0.62f);
            weaponFocalBox.style.alignItems = Align.Center;
            weaponFocalBox.style.justifyContent = Justify.Center;
            weaponFocalBox.style.paddingLeft = forgeHas3D ? 4 : 14; weaponFocalBox.style.paddingRight = forgeHas3D ? 4 : 14;
            weaponFocalBox.style.paddingTop = forgeHas3D ? 4 : 14; weaponFocalBox.style.paddingBottom = forgeHas3D ? 4 : 14;
            SetForgeBorder(weaponFocalBox, 2.4f, new Color(stageAuraColor.r, stageAuraColor.g, stageAuraColor.b, 0.90f), focalDiameter * 0.5f);

            if (forgeHas3D)
            {
                weaponFocalBox.Add(forge3DViewport);
            }
            else
            {
                Item3DInspectionStage.ReleaseOwnerIfExists(ForgeFocal3DOwnerKey);
                if (wpnPreviewTex != null)
                {
                    var wImg = new Image { image = wpnPreviewTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    wImg.style.width = Length.Percent(100);
                    wImg.style.height = Length.Percent(100);
                    weaponFocalBox.Add(wImg);
                }
            }
            altarStage.Add(weaponFocalBox);
            _forgeWeaponFocalBox = weaponFocalBox;

            // Camada VFX Next-Gen de 6 fases ao executar Upgrade / Sacrifício / Erro
            var burstOverlay = new VisualElement { name = "BlacksmithUpgradeNextGenVfxLayer", pickingMode = PickingMode.Ignore };
            burstOverlay.style.position = Position.Absolute;
            burstOverlay.style.left = 0; burstOverlay.style.right = 0;
            burstOverlay.style.top = 0; burstOverlay.style.bottom = 0;
            burstOverlay.style.display = DisplayStyle.None;
            burstOverlay.generateVisualContent += ctx =>
            {
                if (_forgeFxKind != ForgeNextGenFxKind.WeaponUpgradeSuccess
                    && _forgeFxKind != ForgeNextGenFxKind.WeaponUpgradeFail
                    && _forgeFxKind != ForgeNextGenFxKind.SacrificeXp)
                    return;
                Rect r = burstOverlay.contentRect;
                if (r.width < 16f || r.height < 16f) return;
                float t = Mathf.Clamp01(_forgeFxElapsed / Mathf.Max(0.01f, _forgeFxDuration));
                Vector2 c = new Vector2(r.width * 0.5f, r.height * 0.425f);
                bool ok = _forgeFxKind != ForgeNextGenFxKind.WeaponUpgradeFail;
                float tierScale = _forgeFxKind == ForgeNextGenFxKind.SacrificeXp
                    ? 0.88f
                    : (1.0f + Mathf.Clamp01(_forgeFxTargetLevel / 11f) * 0.35f);
                NextGenUpgradeCssVfx.PaintUpgradeBurst(
                    ctx.painter2D,
                    r,
                    c,
                    focalDiameter * 0.5f,
                    t,
                    _forgeFxPalette,
                    ok,
                    tierScale);
            };
            altarStage.Add(burstOverlay);
            _forgeBurstOverlay = burstOverlay;

            // Placa holográfica glassmórfica flutuante durante a celebração do upgrade
            if (!string.IsNullOrEmpty(_forgeFxTitle)
                && (_forgeFxKind == ForgeNextGenFxKind.WeaponUpgradeSuccess || _forgeFxKind == ForgeNextGenFxKind.SacrificeXp))
            {
                var plaque = BuildHoloCelebrationPlaque(
                    "BlacksmithUpgradeHoloPlaque",
                    _forgeFxKicker,
                    _forgeFxTitle,
                    _forgeFxSubtitle,
                    _forgeFxPalette);
                altarStage.Add(plaque);
                _forgeHoloPlaque = plaque;
            }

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

            // Banner glassmórfico inline de feedback imediato da Forja
            if (!string.IsNullOrEmpty(_forgeStatusMessage) &&
                (string.IsNullOrEmpty(_forgeStatusWeaponId) || string.Equals(_forgeStatusWeaponId, _selectedForgeWeaponId, StringComparison.OrdinalIgnoreCase)))
            {
                var statusBanner = new VisualElement { name = "forge_status_banner", pickingMode = PickingMode.Ignore };
                statusBanner.AddToClassList("pd-upgrade-banner");
                statusBanner.AddToClassList(_forgeStatusIsSuccess ? "pd-upgrade-banner--success" : "pd-upgrade-banner--error");
                statusBanner.style.flexShrink = 0;

                var statusLbl = new Label(_forgeStatusMessage) { pickingMode = PickingMode.Ignore };
                statusLbl.style.fontSize = 11.5f;
                statusLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                statusLbl.style.color = _forgeStatusIsSuccess
                    ? new Color(0.76f, 0.99f, 0.90f)
                    : new Color(1.00f, 0.84f, 0.86f);
                statusLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                statusLbl.style.whiteSpace = WhiteSpace.Normal;
                statusBanner.Add(statusLbl);
                centerCol.Add(statusBanner);
            }

            // Botão Principal Inferior do Centro: FORJAR UPGRADE (+N) — Button real com estilo Tailwind next-gen + brilho especular
            long curSov = _session?.Inventory?.Gold ?? 0;
            int curMet = _session?.ResourceMine?.Metals ?? 0;
            int curMin = _session?.ResourceMine?.Minerals ?? 0;
            bool hasReqXp = cost != null && curXp >= cost.XpRequired;
            bool hasReqSov = cost != null && curSov >= cost.SovereignCost;
            bool hasReqMet = cost != null && curMet >= cost.MetalCost;
            bool hasReqMin = cost != null && curMin >= cost.MineralCost;
            bool canForgeNow = cost != null && hasReqXp && hasReqSov && hasReqMet && hasReqMin;
            _forgeReadyToForge = canForgeNow;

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

            // Contêiner com overflow: Visible para as Chamas Cósmicas e Raios orbitarem ao redor da borda do botão
            var forgeCtaShell = new VisualElement { name = "btn_forge_upgrade_shell" };
            forgeCtaShell.style.flexShrink = 0;
            forgeCtaShell.style.height = 64;
            forgeCtaShell.style.marginTop = 12;
            forgeCtaShell.style.marginBottom = 4;
            forgeCtaShell.style.marginLeft = 4;
            forgeCtaShell.style.marginRight = 4;
            forgeCtaShell.style.position = Position.Relative;
            forgeCtaShell.style.overflow = Overflow.Visible;

            var forgeCta = new Button(() => ExecuteForgeEnhance()) { name = "btn_forge_upgrade" };
            forgeCta.AddToClassList("pd-tw-btn");
            forgeCta.AddToClassList(canForgeNow ? "pd-tw-btn-forge" : "pd-tw-btn-forge-locked");
            forgeCta.style.width = Length.Percent(100);
            forgeCta.style.height = Length.Percent(100);
            forgeCta.style.marginTop = 0;
            forgeCta.style.marginBottom = 0;
            forgeCta.style.marginLeft = 0;
            forgeCta.style.marginRight = 0;
            forgeCta.style.paddingTop = 6;
            forgeCta.style.paddingBottom = 6;
            forgeCta.style.paddingLeft = 14;
            forgeCta.style.paddingRight = 14;
            forgeCta.style.flexDirection = FlexDirection.Column;
            forgeCta.style.alignItems = Align.Center;
            forgeCta.style.justifyContent = Justify.Center;
            forgeCta.style.position = Position.Relative;
            forgeCta.style.overflow = Overflow.Hidden;
            forgeCta.SetEnabled(cost != null);
            forgeCta.RegisterCallback<MouseEnterEvent>(_ => _forgeCtaHovered = true);
            forgeCta.RegisterCallback<MouseLeaveEvent>(_ => _forgeCtaHovered = false);

            // Camada Interna: núcleo cósmico escuro de alto contraste (mantém o texto ultra-nítido) + brasa nas bordas + varredura
            var ctaSheen = new VisualElement { name = "btn_forge_upgrade_sheen", pickingMode = PickingMode.Ignore };
            ctaSheen.style.position = Position.Absolute;
            ctaSheen.style.left = 0; ctaSheen.style.right = 0;
            ctaSheen.style.top = 0; ctaSheen.style.bottom = 0;
            ctaSheen.generateVisualContent += ctx =>
            {
                Rect r = ctaSheen.contentRect;
                if (r.width < 20f || r.height < 12f) return;

                float fxPhase = -1f;
                Color? fxTint = null;
                if (_forgeFxKind == ForgeNextGenFxKind.WeaponUpgradeSuccess && _forgeFxDuration > 0.01f)
                {
                    float fxT = Mathf.Clamp01(_forgeFxElapsed / _forgeFxDuration);
                    if (fxT < 0.48f)
                    {
                        fxPhase = fxT / 0.48f;
                        fxTint = _forgeFxPalette.Primary;
                    }
                }

                NextGenUpgradeCssVfx.PaintCosmicFlameButtonInterior(
                    ctx.painter2D,
                    r,
                    _forgeAmbientTime,
                    _forgeReadyToForge,
                    _forgeCtaHover01,
                    fxPhase,
                    fxTint);
            };
            forgeCta.Add(ctaSheen);
            _forgeCtaButton = forgeCta;
            _forgeCtaSheenOverlay = ctaSheen;

            // Texto principal bem nítido e destacado exatamente no centro
            var forgeCtaTitle = new Label(cost != null ? $"FORJAR UPGRADE (+{cost.TargetLevel})" : $"ARMA NO NÍVEL MÁXIMO (+{BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel})");
            forgeCtaTitle.pickingMode = PickingMode.Ignore;
            forgeCtaTitle.style.fontSize = 18.5f;
            forgeCtaTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            forgeCtaTitle.style.letterSpacing = 1.6f;
            forgeCtaTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            forgeCtaTitle.style.color = canForgeNow
                ? new Color(1.00f, 0.99f, 0.94f, 1f)
                : new Color(0.97f, 0.96f, 1.00f, 1f);
            forgeCtaTitle.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 2f),
                blurRadius = 6f,
                color = new Color(0f, 0f, 0f, 0.98f)
            };
            forgeCta.Add(forgeCtaTitle);

            // Texto inferior pequeno e limpo (custo / requisito)
            var forgeCtaSub = new Label(cost != null
                ? $"{cost.SovereignCost:N0} Soberanos · {cost.MetalCost:N0} Metais · {cost.MineralCost:N0} Minerais{missingHint}"
                : "Maestria Suprema (+17) e todos os 6 slots de Runa liberados!");
            forgeCtaSub.pickingMode = PickingMode.Ignore;
            forgeCtaSub.style.fontSize = 9.5f;
            forgeCtaSub.style.marginTop = 2f;
            forgeCtaSub.style.unityTextAlign = TextAnchor.MiddleCenter;
            forgeCtaSub.style.color = canForgeNow
                ? new Color(1.00f, 0.90f, 0.64f, 0.94f)
                : new Color(1.00f, 0.72f, 0.64f, 0.92f);
            forgeCtaSub.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 1f),
                blurRadius = 4f,
                color = new Color(0f, 0f, 0f, 0.96f)
            };
            forgeCta.Add(forgeCtaSub);

            forgeCtaShell.Add(forgeCta);

            // Camada Externa: Chamas Cósmicas vivas + brasas ascendentes + raios elétricos percorrendo toda a borda
            const float flamePad = 16f;
            var ctaFlameAura = new VisualElement { name = "btn_forge_upgrade_cosmic_flames", pickingMode = PickingMode.Ignore };
            ctaFlameAura.style.position = Position.Absolute;
            ctaFlameAura.style.left = -flamePad;
            ctaFlameAura.style.right = -flamePad;
            ctaFlameAura.style.top = -flamePad;
            ctaFlameAura.style.bottom = -flamePad;
            ctaFlameAura.style.overflow = Overflow.Visible;
            ctaFlameAura.generateVisualContent += ctx =>
            {
                Rect r = ctaFlameAura.contentRect;
                if (r.width < 40f || r.height < 24f) return;

                float burstBoost = 0f;
                if (_forgeFxKind == ForgeNextGenFxKind.WeaponUpgradeSuccess && _forgeFxDuration > 0.01f)
                {
                    float fxT = Mathf.Clamp01(_forgeFxElapsed / _forgeFxDuration);
                    if (fxT < 0.55f)
                        burstBoost = 1f - (fxT / 0.55f);
                }

                NextGenUpgradeCssVfx.PaintCosmicFlameAndLightningAura(
                    ctx.painter2D,
                    r,
                    flamePad,
                    flamePad,
                    _forgeAmbientTime,
                    _forgeReadyToForge,
                    _forgeCtaHover01,
                    burstBoost);
            };
            forgeCtaShell.Add(ctaFlameAura);
            _forgeCtaFlameOverlay = ctaFlameAura;

            centerCol.Add(forgeCtaShell);
            columns.Add(centerCol);

            // =========================================================================
            // COLUNA 3 (DIREITA — 24%, compacta): SACRIFÍCIO LEVE & RECURSOS + BOTÃO SACRIFICAR (+XP)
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

            var fodHdr = new Label($"SACRIFÍCIO LEVE & RECURSOS (T{reqTier})");
            fodHdr.style.flexShrink = 0;
            fodHdr.style.fontSize = 12f;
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
                    var fSub = new Label($"Sacrifício leve: +{xpEach:N0} XP");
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
                var emptyFod = new Label($"Nenhuma arma Tier {reqTier} sobrando na bolsa.\n\nAbata monstros com esta arma equipada (10 XP mob = +1 XP de arma) para subir Maestria até +17!");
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
            int capturedXpGain = xpEach;
            var sacCta = new Button(() =>
            {
                if (!canSacrifice || _session == null) return;
                var res = _session.TryFeedWeaponSacrificeXp(_selectedForgeWeaponId, capturedSac, 1);
                _forgeStatusMessage = res.Message ?? "";
                _forgeStatusIsSuccess = res.Ok;
                _forgeStatusWeaponId = _selectedForgeWeaponId;
                _feedback?.ShowToast(res.Message, res.Ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.0f);
                if (res.Ok)
                {
                    TriggerForgeNextGenVfx(
                        ForgeNextGenFxKind.SacrificeXp,
                        1.15f,
                        NextGenUpgradeCssVfx.GetSacrificePalette(),
                        curLv,
                        "✦  INFUSÃO DO ALTAR  ✦",
                        $"+{capturedXpGain:N0} XP ABSORVIDO",
                        targetDef != null ? targetDef.Name : "Energia concentrada na arma");
                    OnForgeActionPerformed?.Invoke(false);
                }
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
            ApplyForgeVfxVisualState();
        }

        public BlacksmithUpgradeResult ExecuteForgeEnhance()
        {
            if (_session == null || string.IsNullOrEmpty(_selectedForgeWeaponId))
            {
                _forgeStatusMessage = "Selecione uma arma válida para forjar o upgrade.";
                _forgeStatusIsSuccess = false;
                _forgeStatusWeaponId = _selectedForgeWeaponId;
                TriggerForgeNextGenVfx(
                    ForgeNextGenFxKind.WeaponUpgradeFail,
                    0.68f,
                    NextGenUpgradeCssVfx.GetWeaponEnhancePalette(0),
                    0,
                    "",
                    "",
                    "");
                _feedback?.ShowToast(_forgeStatusMessage, CombatFeedbackStyle.NormalDamage, 2.5f);
                RebuildView();
                return null;
            }

            int prevLv = _session.WeaponEnchants?.GetEnhanceLevel(_selectedForgeWeaponId) ?? 0;
            float prevMult = BlacksmithEnchantAndDismantleSystem.GetDamageBonusMultiplier(prevLv);
            var targetDef = ItemCatalog.Get(_selectedForgeWeaponId);

            var res = _session.TryEnhanceWeaponAtBlacksmith(_selectedForgeWeaponId);
            _forgeStatusMessage = res?.Message ?? "Não foi possível realizar o upgrade da arma.";
            _forgeStatusIsSuccess = res != null && res.Ok;
            _forgeStatusWeaponId = _selectedForgeWeaponId;

            _feedback?.ShowToast(_forgeStatusMessage, _forgeStatusIsSuccess ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.5f);
            OnForgeActionPerformed?.Invoke(_forgeStatusIsSuccess);

            string weaponLabel = targetDef != null ? targetDef.Name : _selectedForgeWeaponId;

            if (_forgeStatusIsSuccess)
            {
                int newLv = _session.WeaponEnchants?.GetEnhanceLevel(_selectedForgeWeaponId) ?? (prevLv + 1);
                float newMult = BlacksmithEnchantAndDismantleSystem.GetDamageBonusMultiplier(newLv);
                bool unlockedRune = newLv == 2 || newLv == 4 || newLv == 6 || newLv == 8 || newLv == 10 || newLv == 11;
                string kicker = unlockedRune ? "✦  SLOT DE RUNA DESBLOQUEADO  ✦" : "✦  ASCENSÃO DA FORJA  ✦";
                string title = $"+{newLv} APRIMORADO";
                string sub = $"{weaponLabel}  ·  Dano ×{prevMult:0.00} → ×{newMult:0.00}";

                TriggerForgeNextGenVfx(
                    ForgeNextGenFxKind.WeaponUpgradeSuccess,
                    2.15f,
                    NextGenUpgradeCssVfx.GetWeaponEnhancePalette(newLv),
                    newLv,
                    kicker,
                    title,
                    sub);

                _enchantResultModal = new EnchantResultModalData
                {
                    IsSuccess = true,
                    WeaponId = _selectedForgeWeaponId,
                    WeaponName = weaponLabel,
                    PrevLevel = prevLv,
                    NewLevel = newLv,
                    PrevMultiplier = prevMult,
                    NewMultiplier = newMult,
                    UnlockedRuneSlot = unlockedRune,
                    DetailMessage = unlockedRune
                        ? $"{weaponLabel} atingiu +{newLv} e desbloqueou um novo Slot de Runa! ({_forgeStatusMessage})"
                        : _forgeStatusMessage
                };
                _enchantResultElapsed = 0f;

                TryPlayForgeEnchantVideo();
                var renderer = FindFirstObjectByType<PlanetSurfaceRenderer>();
                renderer?.RefreshLiveHeroEquipment(_session);
                var shipCtrl = FindFirstObjectByType<MotherShipInteriorRuntimeController>();
                shipCtrl?.gameObject.SendMessage("RefreshLiveHeroEquipment", _session, SendMessageOptions.DontRequireReceiver);
                OnWeaponEnhanced?.Invoke(_session);
            }
            else
            {
                TriggerForgeNextGenVfx(
                    ForgeNextGenFxKind.WeaponUpgradeFail,
                    0.68f,
                    NextGenUpgradeCssVfx.GetWeaponEnhancePalette(prevLv),
                    prevLv,
                    "",
                    "",
                    "");

                _enchantResultModal = new EnchantResultModalData
                {
                    IsSuccess = false,
                    WeaponId = _selectedForgeWeaponId,
                    WeaponName = weaponLabel,
                    PrevLevel = prevLv,
                    NewLevel = prevLv,
                    PrevMultiplier = prevMult,
                    NewMultiplier = prevMult,
                    UnlockedRuneSlot = false,
                    DetailMessage = _forgeStatusMessage
                };
                _enchantResultElapsed = 0f;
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
                                if (ok && !string.IsNullOrEmpty(upgradedId))
                                {
                                    _selectedGemId = upgradedId;
                                    var upDef = ItemCatalog.Get(upgradedId);
                                    TriggerForgeNextGenVfx(
                                        ForgeNextGenFxKind.GemFusionSuccess,
                                        1.95f,
                                        NextGenUpgradeCssVfx.GetGemFusionPalette(),
                                        tier + 1,
                                        "✦  FUSÃO CRISTALINA 2 → 1  ✦",
                                        upDef != null ? upDef.Name.ToUpperInvariant() : "GEMA APRIMORADA",
                                        $"Tier {tier} → Tier {tier + 1}  ·  {(upDef != null ? GemSocketManager.BuildGemShortBonusText(upDef) : "Poder ampliado")}");
                                }
                                else
                                {
                                    TriggerForgeNextGenVfx(
                                        ForgeNextGenFxKind.GemFusionFail,
                                        0.68f,
                                        NextGenUpgradeCssVfx.GetGemFusionPalette(),
                                        tier,
                                        "",
                                        "",
                                        "");
                                }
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

            split.style.position = Position.Relative;
            split.style.overflow = Overflow.Hidden;
            var gemBurst = new VisualElement { name = "GemWorkshopUpgradeVfxLayer", pickingMode = PickingMode.Ignore };
            gemBurst.style.position = Position.Absolute;
            gemBurst.style.left = 0; gemBurst.style.right = 0;
            gemBurst.style.top = 0; gemBurst.style.bottom = 0;
            gemBurst.style.display = DisplayStyle.None;
            gemBurst.generateVisualContent += ctx =>
            {
                if (_forgeFxKind != ForgeNextGenFxKind.GemFusionSuccess && _forgeFxKind != ForgeNextGenFxKind.GemFusionFail)
                    return;
                Rect r = gemBurst.contentRect;
                if (r.width < 16f || r.height < 16f) return;
                float t = Mathf.Clamp01(_forgeFxElapsed / Mathf.Max(0.01f, _forgeFxDuration));
                NextGenUpgradeCssVfx.PaintUpgradeBurst(
                    ctx.painter2D,
                    r,
                    new Vector2(r.width * 0.72f, r.height * 0.45f),
                    Mathf.Min(r.width, r.height) * 0.22f,
                    t,
                    _forgeFxPalette,
                    _forgeFxKind == ForgeNextGenFxKind.GemFusionSuccess,
                    1.05f);
            };
            split.Add(gemBurst);
            _gemBurstOverlay = gemBurst;

            if (_forgeFxKind == ForgeNextGenFxKind.GemFusionSuccess && !string.IsNullOrEmpty(_forgeFxTitle))
            {
                var gemPlaque = BuildHoloCelebrationPlaque(
                    "GemWorkshopUpgradeHoloPlaque",
                    _forgeFxKicker,
                    _forgeFxTitle,
                    _forgeFxSubtitle,
                    _forgeFxPalette);
                gemPlaque.style.top = 20;
                split.Add(gemPlaque);
                _gemHoloPlaque = gemPlaque;
            }

            root.Add(split);
            ApplyForgeVfxVisualState();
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
