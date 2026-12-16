using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Party;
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
        private bool _forgeWeaponFocalHas3D;
        private VisualElement _forgeHoloPlaque;
        private Button _forgeCtaButton;
        private VisualElement _forgeCtaFlameOverlay;
        private VisualElement _forgeCtaSheenOverlay;
        private bool _forgeCtaHovered;
        private float _forgeCtaHover01;
        private VisualElement _gemBurstOverlay;
        private VisualElement _gemHoloPlaque;

        private EquipmentSlot _selectedGemSlot = EquipmentSlot.Weapon;
        private int _selectedGemSocketIndex;
        private string _selectedGemId = "";
        private int _selectedGemFilterFamily = -1;
        private GemFamily _selectedCodexGemFamily = GemFamily.Rubi;
        private bool _gemAltarShowCodex;
        /// <summary>Onde este modal de gemas está aberto: no Anão (padrão, livre) ou pelo menu (só Premium).</summary>
        public GemWorkbenchVenue GemVenue { get; set; } = GemWorkbenchVenue.DwarfWorkshop;
        private float _gwArtTime;
        private IVisualElementScheduledItem _gwArtTicker;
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
        public const string HubStyleSheetResourcePath = "UI/DwarfWorkshopHubModal";
        public const string HubOuterFrameArtPath = "Textures/UI/Forge/frame_dwarf_hub_modal";
        public const string HubSanctumBackdropArtPath = "Textures/UI/Forge/bg_dwarf_hub_sanctum";
        public const string HubPortalGoldFrameArtPath = "Textures/UI/Forge/frame_dwarf_portal_gold";
        public const string HubPortalCyanFrameArtPath = "Textures/UI/Forge/frame_dwarf_portal_cyan";
        public const string GemWorkshopStyleSheetPath = "UI/GemWorkshopSanctum";
        public const string GemWorkshopSanctumBgPath = "Textures/UI/Forge/bg_gem_workshop_sanctum";
        public const string GemWorkshopAltarFramePath = "Textures/UI/Forge/frame_gem_crucible_altar";
        public const string GemWorkshopSideFramePath = "Textures/UI/Forge/frame_gem_panel_side";
        public const string GemWorkshopPedestalFramePath = "Textures/UI/Forge/frame_gem_socket_pedestal";
        public const string GemWorkshopCtaArtPath = "Textures/UI/Forge/btn_gem_fusion_cta";
        private StyleSheet _hubStyleSheet;
        private StyleSheet _gemWorkshopStyleSheet;

        private static readonly string[] DwarfLiveTalkLines =
        {
            "\"Chega mais! Aqui na Sala de Máquinas não tem juros nem limite de poção. Quer negociar peças, temperar tua arma ou lapidar gemas?\"",
            "\"Segredo de mestre: armas +2 já acendem o primeiro brilho da lâmina, e nos marcos +2, +4, +6, +8, +10 e +11 você abre os 6 slots de Runa!\"",
            "\"Achou duas Gemas iguais na mochila? Traz aqui na minha bigorna que eu fundo 2 em 1 para subir o Tier — Rubi, Safira, Esmeralda, Diamante, Ametista ou Opala!\"",
            "\"Equipamento sobrando pesando na bolsa? Desmonta comigo para extrair Metais e Minerais puros — e se vender por engano, eu seguro na aba Buy Back enquanto a Nave não decolar!\"",
            "\"Meu ofício é arma, armadura, gema e comércio — controle, criação e reparo de naves da frota ficam lá no Hangar do Planeta Base!\""
        };

        private static DwarfMerchantAndBlacksmithModal s_instance;
        /// <summary>Modal do Anão aberto (qualquer vista): o chat global se esconde para não sobrepor o modal.</summary>
        public static bool IsAnyOpen => s_instance != null && s_instance.IsOpen;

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

        public void SelectForgeTab(BlacksmithSubTab tab)
        {
            _forgeTab = tab;
            if (IsOpen && _view == DwarfModalView.BlacksmithForge)
                RebuildView();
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
            s_instance = this;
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
            _forgeWeaponFocalHas3D = false;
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
            _overlay.RegisterCallback<GeometryChangedEvent>(_ => ApplyHubFitScale());

            _ui.RegisterPanel(ExclusivePanelId.DwarfMerchantAndBlacksmith, _overlay);
        }

        // Hub (ChoiceHub): o modal tem tamanho de design FIXO (mesma proporção da moldura esculpida, 1600x960) e é
        // escalado uniformemente para caber na tela (720p -> 1440p -> ultrawide). Assim moldura, cabeçalho, recursos,
        // cards e rodapé nunca se cortam nem se sobrepõem, em nenhuma resolução/aspect.
        public const float HubDesignWidth = 1600f;
        public const float HubDesignHeight = 960f;
        public const float HubFitMarginX = 0.96f;
        public const float HubFitMarginY = 0.94f;

        public static float ComputeHubFitScale(float overlayWidth, float overlayHeight)
        {
            if (overlayWidth <= 1f || overlayHeight <= 1f) return 1f;
            float s = Mathf.Min(overlayWidth * HubFitMarginX / HubDesignWidth, overlayHeight * HubFitMarginY / HubDesignHeight);
            return Mathf.Clamp(s, 0.2f, 2.5f);
        }

        private void ApplyHubFitScale()
        {
            if (_overlay == null || _contentRoot == null) return;
            if (_view != DwarfModalView.ChoiceHub || !_contentRoot.ClassListContains("pd-dh-shell"))
            {
                _contentRoot.style.scale = StyleKeyword.Null;
                return;
            }
            float w = _overlay.resolvedStyle.width;
            float h = _overlay.resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w <= 1f || h <= 1f) return;
            float s = ComputeHubFitScale(w, h);
            _contentRoot.style.scale = new StyleScale(new Scale(new Vector3(s, s, 1f)));
        }

        private void EnsureHubStyleSheet()
        {
            if (_contentRoot == null) return;
            if (_hubStyleSheet == null)
                _hubStyleSheet = Resources.Load<StyleSheet>(HubStyleSheetResourcePath);
            if (_hubStyleSheet != null && !_contentRoot.styleSheets.Contains(_hubStyleSheet))
                _contentRoot.styleSheets.Add(_hubStyleSheet);
        }

        private void EnsureGemWorkshopStyleSheet()
        {
            if (_contentRoot == null) return;
            if (_gemWorkshopStyleSheet == null)
                _gemWorkshopStyleSheet = Resources.Load<StyleSheet>(GemWorkshopStyleSheetPath);
            if (_gemWorkshopStyleSheet != null && !_contentRoot.styleSheets.Contains(_gemWorkshopStyleSheet))
                _contentRoot.styleSheets.Add(_gemWorkshopStyleSheet);
        }

        private static void ApplyHubFont(VisualElement el, Font font)
        {
            if (el == null || font == null) return;
            el.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(font));
        }

        private void RebuildView()
        {
            if (_contentRoot == null) return;
            ClearForgeLiveElementRefs();
            _contentRoot.Clear();

            if (_view == DwarfModalView.MerchantShop)
            {
                // Modal da Loja Universal (3 colunas) 100% responsivo em qualquer resolução (720p -> 4K) sem cortes
                _contentRoot.style.scale = StyleKeyword.Null;
                _contentRoot.style.flexShrink = StyleKeyword.Null;
                _overlay.style.backgroundColor = StyleKeyword.Null;
                _contentRoot.RemoveFromClassList("pd-panel");
                _contentRoot.RemoveFromClassList("pd-dh-shell");
                _contentRoot.AddToClassList(CosmicThemeApplier.SkipClass);
                _contentRoot.style.width = Length.Percent(96);
                _contentRoot.style.height = Length.Percent(92);
                _contentRoot.style.maxWidth = 1580;
                _contentRoot.style.maxHeight = 900;
                _contentRoot.style.minWidth = StyleKeyword.Null;
                _contentRoot.style.minHeight = StyleKeyword.Null;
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
                _contentRoot.style.scale = StyleKeyword.Null;
                _contentRoot.style.flexShrink = StyleKeyword.Null;
                _overlay.style.backgroundColor = new Color(0.014f, 0.020f, 0.036f, 1.0f);
                _contentRoot.RemoveFromClassList("pd-panel");
                _contentRoot.RemoveFromClassList("pd-dh-shell");
                _contentRoot.AddToClassList(CosmicThemeApplier.SkipClass);
                _contentRoot.style.width = Length.Percent(98.5f);
                _contentRoot.style.height = Length.Percent(96.5f);
                _contentRoot.style.maxWidth = StyleKeyword.None;
                _contentRoot.style.maxHeight = StyleKeyword.None;
                _contentRoot.style.minWidth = StyleKeyword.Null;
                _contentRoot.style.minHeight = StyleKeyword.Null;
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

            // Modal Principal AAA (ChoiceHub): moldura esculpida com astrolábio no topo + santuário da forja + 2 portais
            EnsureHubStyleSheet();
            _overlay.style.backgroundColor = new Color(0.010f, 0.018f, 0.042f, 0.78f);
            _contentRoot.RemoveFromClassList("pd-panel");
            _contentRoot.AddToClassList(CosmicThemeApplier.SkipClass);
            if (!_contentRoot.ClassListContains("pd-dh-shell"))
                _contentRoot.AddToClassList("pd-dh-shell");

            _contentRoot.style.width = HubDesignWidth;
            _contentRoot.style.height = HubDesignHeight;
            _contentRoot.style.maxWidth = StyleKeyword.None;
            _contentRoot.style.maxHeight = StyleKeyword.None;
            _contentRoot.style.minWidth = 0;
            _contentRoot.style.minHeight = 0;
            _contentRoot.style.flexShrink = 0;
            _contentRoot.style.flexGrow = 0;
            _contentRoot.style.backgroundImage = StyleKeyword.Null;
            _contentRoot.style.backgroundColor = StyleKeyword.Null;
            _contentRoot.style.borderTopWidth = StyleKeyword.Null; _contentRoot.style.borderBottomWidth = StyleKeyword.Null;
            _contentRoot.style.borderLeftWidth = StyleKeyword.Null; _contentRoot.style.borderRightWidth = StyleKeyword.Null;
            _contentRoot.style.borderTopColor = StyleKeyword.Null; _contentRoot.style.borderBottomColor = StyleKeyword.Null;
            _contentRoot.style.borderLeftColor = StyleKeyword.Null; _contentRoot.style.borderRightColor = StyleKeyword.Null;
            _contentRoot.style.borderTopLeftRadius = StyleKeyword.Null; _contentRoot.style.borderTopRightRadius = StyleKeyword.Null;
            _contentRoot.style.borderBottomLeftRadius = StyleKeyword.Null; _contentRoot.style.borderBottomRightRadius = StyleKeyword.Null;
            _contentRoot.style.paddingLeft = StyleKeyword.Null; _contentRoot.style.paddingRight = StyleKeyword.Null;
            _contentRoot.style.paddingTop = StyleKeyword.Null; _contentRoot.style.paddingBottom = StyleKeyword.Null;
            _contentRoot.style.overflow = StyleKeyword.Null;

            BuildChoiceHubView(_contentRoot);
            ApplyHubFitScale();
            _overlay.schedule.Execute(ApplyHubFitScale);
        }

        // =========================================================================
        // 0. MODAL PRINCIPAL AAA: EMPÓRIO UNIVERSAL & OFICINA DO FERREIRO
        // =========================================================================
        private void BuildChoiceHubView(VisualElement root)
        {
            var titleFont = CosmicNameStyle.DisplayFont;
            var bodyFont = PartyUiKit.BodyFont;

            // Camada 1: Fundo arquitetônico escuro da Sala de Máquinas & Forja Cósmica
            var backdropArt = new VisualElement { name = "dwarf_hub_backdrop_art", pickingMode = PickingMode.Ignore };
            backdropArt.AddToClassList("pd-dh-backdrop-art");
            var sanctumTex = Resources.Load<Texture2D>(HubSanctumBackdropArtPath);
            if (sanctumTex != null)
                backdropArt.style.backgroundImage = new StyleBackground(sanctumTex);
            root.Add(backdropArt);

            // Camada 2: Véu obsidiana para contraste cristalino da tipografia
            var backdropScrim = new VisualElement { pickingMode = PickingMode.Ignore };
            backdropScrim.AddToClassList("pd-dh-backdrop-scrim");
            root.Add(backdropScrim);

            // Camada 3: Safe-Area interna calibrada abaixo do brasão astrolábio e dentro da moldura
            var safeContent = new VisualElement { name = "dwarf_hub_root" };
            safeContent.AddToClassList("pd-dh-safe-content");
            root.Add(safeContent);

            // ---- Cabeçalho Monumental + Telemetria de Recursos ao Vivo ----
            var header = new VisualElement();
            header.AddToClassList("pd-dh-header");

            var titleCol = new VisualElement();
            titleCol.AddToClassList("pd-dh-title-col");

            var kicker = new Label("SALA DE MÁQUINAS  ·  NAVE-MÃE");
            kicker.AddToClassList("pd-dh-kicker");
            ApplyHubFont(kicker, bodyFont);
            titleCol.Add(kicker);

            var mainTitle = new Label("O ANÃO — MERCADOR & FERREIRO");
            mainTitle.AddToClassList("pd-dh-title");
            ApplyHubFont(mainTitle, titleFont);
            titleCol.Add(mainTitle);
            header.Add(titleCol);

            var headerRight = new VisualElement();
            headerRight.AddToClassList("pd-dh-header-right");

            var resStrip = new VisualElement { name = "dwarf_hub_resource_strip" };
            resStrip.AddToClassList("pd-dh-res-strip");
            resStrip.Add(BuildHubResourcePill(
                "Textures/UI/panels/loot_screen_04_icon_sovereign_coins",
                $"SOB {(_session?.Inventory?.Gold ?? 0):N0}",
                new Color(1.00f, 0.90f, 0.56f),
                null,
                bodyFont));
            resStrip.Add(BuildHubResourcePill(
                CosmicTheme.IconCrystalDust,
                $"Pó de Estrela {(_session?.CrystalDust ?? 0):N0}",
                new Color(0.84f, 0.66f, 1.00f),
                "pd-dh-res-pill--dust",
                bodyFont));
            resStrip.Add(BuildHubResourcePill(
                "Textures/UI/panels/icon_resource_metal",
                $"Metais {(_session?.ResourceMine?.Metals ?? 0):N0}",
                new Color(0.76f, 0.89f, 0.98f),
                "pd-dh-res-pill--metal",
                bodyFont));
            resStrip.Add(BuildHubResourcePill(
                "Textures/UI/panels/icon_resource_mineral",
                $"Minerais {(_session?.ResourceMine?.Minerals ?? 0):N0}",
                new Color(0.50f, 0.94f, 1.00f),
                "pd-dh-res-pill--mineral",
                bodyFont));
            headerRight.Add(resStrip);

            var closeBtn = new Button(Close) { name = "btn_dwarf_hub_close", text = "FECHAR [ESC]" };
            closeBtn.AddToClassList("pd-dh-close-btn");
            ApplyHubFont(closeBtn, bodyFont);
            headerRight.Add(closeBtn);
            header.Add(headerRight);
            safeContent.Add(header);

            // ---- Divisor Ornamental Ouro-Ciano ----
            var divider = new VisualElement { pickingMode = PickingMode.Ignore };
            divider.AddToClassList("pd-dh-divider");
            var divLineL = new VisualElement { pickingMode = PickingMode.Ignore };
            divLineL.AddToClassList("pd-dh-divider-line");
            var divBeamL = new VisualElement { pickingMode = PickingMode.Ignore };
            divBeamL.AddToClassList("pd-dh-divider-beam");
            var divGem = new VisualElement { pickingMode = PickingMode.Ignore };
            divGem.AddToClassList("pd-dh-divider-gem");
            var divBeamR = new VisualElement { pickingMode = PickingMode.Ignore };
            divBeamR.AddToClassList("pd-dh-divider-beam");
            var divLineR = new VisualElement { pickingMode = PickingMode.Ignore };
            divLineR.AddToClassList("pd-dh-divider-line");
            divider.Add(divLineL);
            divider.Add(divBeamL);
            divider.Add(divGem);
            divider.Add(divBeamR);
            divider.Add(divLineR);
            safeContent.Add(divider);

            // ---- Santuário de Retrato & Diálogo do Anão ----
            bool present = _session?.KoorDwarfMerchant != null && _session.KoorDwarfMerchant.IsPresentInShipEngineRoom;
            bool bitter = present && _session.KoorDwarfMerchant.SurvivedAloneWithoutRescue && !_session.KoorDwarfMerchant.IsRescuedToShipEngineRoom;
            int surchargePct = _session?.KoorDwarfMerchant?.AffinitySurchargePercent ?? 0;
            int affinityLevel = _session?.KoorDwarfMerchant?.AffinityLevel ?? 1;

            var npcBanner = new VisualElement { name = "dwarf_hub_npc_banner" };
            npcBanner.AddToClassList("pd-dh-npc-banner");
            if (!present || bitter)
                npcBanner.AddToClassList("pd-dh-npc-banner--bitter");

            var portraitTex = Resources.Load<Texture2D>(OfficialDwarfPortraitResourcePath)
                              ?? CharacterPortraitView.LoadForCharacter("koor_dwarf");
            if (portraitTex != null)
            {
                var pWrap = new VisualElement();
                pWrap.AddToClassList("pd-dh-portrait-wrap");
                var pImg = new Image { image = portraitTex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                pImg.AddToClassList("pd-dh-portrait-img");
                pWrap.Add(pImg);
                npcBanner.Add(pWrap);
            }

            var speechCol = new VisualElement();
            speechCol.AddToClassList("pd-dh-speech-col");

            var topNpcRow = new VisualElement();
            topNpcRow.AddToClassList("pd-dh-npc-top-row");

            string npcTitleText = !present
                ? "Baía da Oficina Vazia"
                : (bitter
                    ? "O Anão — Sobrevivente Ressentido"
                    : "O Anão — Mestre Mercador & Ferreiro");
            var npcTitle = new Label(npcTitleText);
            npcTitle.AddToClassList("pd-dh-npc-name");
            ApplyHubFont(npcTitle, bodyFont);
            topNpcRow.Add(npcTitle);

            if (!present)
            {
                var lockChip = new Label("CONCLUA KHAR-DÛN");
                lockChip.AddToClassList("pd-dh-status-chip");
                lockChip.AddToClassList("pd-dh-status-chip--warn");
                ApplyHubFont(lockChip, bodyFont);
                topNpcRow.Add(lockChip);
            }
            else if (bitter)
            {
                var warnChip = new Label($"+{surchargePct}% JUROS");
                warnChip.AddToClassList("pd-dh-status-chip");
                warnChip.AddToClassList("pd-dh-status-chip--warn");
                ApplyHubFont(warnChip, bodyFont);
                topNpcRow.Add(warnChip);

                var affChip = new Label($"AFINIDADE NV. {affinityLevel}");
                affChip.AddToClassList("pd-dh-status-chip");
                affChip.AddToClassList("pd-dh-status-chip--gold");
                ApplyHubFont(affChip, bodyFont);
                topNpcRow.Add(affChip);
            }
            else
            {
                var okChip = new Label("0% JUROS · NAVE-MÃE");
                okChip.AddToClassList("pd-dh-status-chip");
                ApplyHubFont(okChip, bodyFont);
                topNpcRow.Add(okChip);

                var affChip = new Label($"AFINIDADE NV. {affinityLevel}");
                affChip.AddToClassList("pd-dh-status-chip");
                affChip.AddToClassList("pd-dh-status-chip--gold");
                ApplyHubFont(affChip, bodyFont);
                topNpcRow.Add(affChip);
            }
            speechCol.Add(topNpcRow);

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
                        ? "\"Você me largou pra morrer naquela caverna depois de derrubar tudo em cima da gente. Sobrevivi pelas minhas próprias mãos — agora paga mais caro em tudo!\""
                        : DwarfLiveTalkLines[_dwarfTalkIndex % DwarfLiveTalkLines.Length]));
            var speech = new Label(present
                ? currentLine
                : "Conclua o Capítulo I em Khar-Dûn para liberar a oficina do Anão na Nave-Mãe.");
            speech.AddToClassList("pd-dh-speech-text");
            ApplyHubFont(speech, bodyFont);
            speechCol.Add(speech);
            npcBanner.Add(speechCol);

            if (present)
            {
                var talkBtn = new Button(() =>
                {
                    _dwarfTalkIndex = (_dwarfTalkIndex + 1) % DwarfLiveTalkLines.Length;
                    _activeDwarfSpeech = bitter
                        ? "\"Não espera desconto nenhum de mim. Se vira com o preço cheio mais o acréscimo!\""
                        : DwarfLiveTalkLines[_dwarfTalkIndex];
                    OnTradeCompleted?.Invoke();
                    RebuildView();
                })
                {
                    name = "btn_dwarf_talk",
                    text = "✦ CONVERSAR"
                };
                talkBtn.AddToClassList("pd-dh-talk-btn");
                ApplyHubFont(talkBtn, bodyFont);
                npcBanner.Add(talkBtn);
            }
            safeContent.Add(npcBanner);

            // ---- Faixa de Missão Ativa (se houver) ----
            if (present && missionActive)
            {
                bool onShopStep = missionStage != DwarfForgeMissionStage.GoToForgeAndLearn;
                var missionBar = new VisualElement { name = "dwarf_hub_mission_bar" };
                missionBar.AddToClassList("pd-dh-mission-bar");
                if (!onShopStep)
                    missionBar.AddToClassList("pd-dh-mission-bar--forge");

                var missionLbl = new Label(onShopStep
                    ? "★ MISSÃO ATIVA (ETAPA 1/2): Abra '1º · VENDA & COMPRA DE ITENS' para conhecer o Empório Universal do Anão."
                    : "★ MISSÃO ATIVA (ETAPA 2/2): Agora abra '2º · OFICINA DO FERREIRO' para dominar a Forja (+0 → +17).");
                missionLbl.AddToClassList("pd-dh-mission-text");
                ApplyHubFont(missionLbl, bodyFont);
                missionBar.Add(missionLbl);
                safeContent.Add(missionBar);
            }

            // ---- 2 Portais Monumentais Esculpidos lado a lado ----
            var cardsRow = new VisualElement { name = "dwarf_hub_portals_row" };
            cardsRow.AddToClassList("pd-dh-portals-row");

            string shopMissionBadge = (present && missionActive && missionStage != DwarfForgeMissionStage.GoToForgeAndLearn)
                ? "★ MISSÃO (1/2) · ENTRAR NO EMPÓRIO UNIVERSAL"
                : null;
            string forgeMissionBadge = (present && missionActive && missionStage == DwarfForgeMissionStage.GoToForgeAndLearn)
                ? "★ MISSÃO (2/2) · IR PARA A FORJA (+0 → +17)"
                : null;

            cardsRow.Add(BuildBigServiceCard(
                cardName: "portal_card_merchant_shop",
                ctaName: "btn_enter_merchant_shop",
                keyBadge: "[1]  ·  EMPÓRIO",
                topTag: bitter ? $"+{surchargePct}% JUROS" : "0% JUROS NA NAVE",
                title: "1º · VENDA & COMPRA DE ITENS",
                subtitle: "Loja Universal de poções, armas, armaduras e recompra instantânea com busca e filtros.",
                chips: new[] { "Comprar & Vender 25%", "Buy Back +5%", "Vender Sucata", "Afinidade" },
                ctaText: "✦ ENTRAR NO EMPÓRIO  ▸",
                texPath: "Textures/UI/panels/card_npc_merchant_shop",
                frameArtPath: HubPortalGoldFrameArtPath,
                isCyanTheme: false,
                onClick: () =>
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
                missionBadgeText: shopMissionBadge));

            cardsRow.Add(BuildBigServiceCard(
                cardName: "portal_card_blacksmith_forge",
                ctaName: "btn_enter_blacksmith_forge",
                keyBadge: "[2]  ·  OFICINA",
                topTag: "FORJA +0 → +17",
                title: "2º · OFICINA DO FERREIRO",
                subtitle: "Tempere armas com Pó de Estrela, desbloqueie 6 Runas, funda Gemas 2→1 e desmonte peças.",
                chips: new[] { "Forja +0 → +17", "6 Runas", "Gemas 2→1", "Desmontar" },
                ctaText: "◈ ABRIR OFICINA DA FORJA  ▸",
                texPath: "Textures/UI/panels/card_npc_blacksmith_forge",
                frameArtPath: HubPortalCyanFrameArtPath,
                isCyanTheme: true,
                onClick: () =>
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
                missionBadgeText: forgeMissionBadge));

            safeContent.Add(cardsRow);

            // ---- Rodapé discreto de atalhos ----
            var hintLbl = new Label("[1] Empório Universal   ·   [2] Oficina do Ferreiro   ·   [Q / E] Atalho Rápido   ·   [ESC] Fechar");
            hintLbl.AddToClassList("pd-dh-bottom-hint");
            ApplyHubFont(hintLbl, bodyFont);
            safeContent.Add(hintLbl);

            // Camada 4: Moldura externa esculpida com brasão astrolábio sobreposta sem interceptar cliques
            var outerFrame = new VisualElement { name = "dwarf_hub_outer_frame", pickingMode = PickingMode.Ignore };
            outerFrame.AddToClassList("pd-dh-outer-frame");
            var outerFrameTex = Resources.Load<Texture2D>(HubOuterFrameArtPath);
            if (outerFrameTex != null)
                outerFrame.style.backgroundImage = new StyleBackground(outerFrameTex);
            root.Add(outerFrame);
        }

        private VisualElement BuildHubResourcePill(string iconPath, string text, Color valueColor, string variantClass, Font bodyFont)
        {
            var pill = new VisualElement();
            pill.AddToClassList("pd-dh-res-pill");
            if (!string.IsNullOrEmpty(variantClass))
                pill.AddToClassList(variantClass);

            var iconTex = Resources.Load<Texture2D>(iconPath);
            if (iconTex != null)
            {
                var iconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
                iconWrap.AddToClassList("pd-dh-res-icon");
                var img = new Image
                {
                    image = iconTex,
                    scaleMode = CosmicTheme.IconHasOpaqueBackground(iconPath) ? ScaleMode.ScaleAndCrop : ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                iconWrap.Add(img);
                pill.Add(iconWrap);
            }

            var lbl = new Label(text);
            lbl.AddToClassList("pd-dh-res-text");
            lbl.style.color = valueColor;
            ApplyHubFont(lbl, bodyFont);
            pill.Add(lbl);
            return pill;
        }

        private VisualElement BuildBigServiceCard(
            string cardName,
            string ctaName,
            string keyBadge,
            string topTag,
            string title,
            string subtitle,
            string[] chips,
            string ctaText,
            string texPath,
            string frameArtPath,
            bool isCyanTheme,
            Action onClick,
            string missionBadgeText = null)
        {
            var titleFont = CosmicNameStyle.DisplayFont;
            var bodyFont = PartyUiKit.BodyFont;
            bool highlighted = !string.IsNullOrEmpty(missionBadgeText);
            bool triggered = false;
            void InvokeOnce()
            {
                if (triggered) return;
                triggered = true;
                onClick?.Invoke();
            }

            var card = new VisualElement { name = cardName };
            card.AddToClassList("pd-dh-portal-card");
            if (isCyanTheme)
                card.AddToClassList("pd-dh-portal-card--cyan");

            // Arte principal inserida estritamente dentro do vão interno da moldura do portal
            var artClip = new VisualElement { pickingMode = PickingMode.Ignore };
            artClip.AddToClassList("pd-dh-portal-art");
            var tex = Resources.Load<Texture2D>(texPath);
            if (tex != null)
            {
                var bg = new Image { image = tex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                bg.style.width = Length.Percent(100);
                bg.style.height = Length.Percent(100);
                artClip.Add(bg);
            }
            card.Add(artClip);

            var topVignette = new VisualElement { pickingMode = PickingMode.Ignore };
            topVignette.AddToClassList("pd-dh-portal-vignette-top");
            card.Add(topVignette);

            // Moldura esculpida do portal sobre a arte (atrás dos badges e do rodapé interativo para nunca cortar texto)
            var frameOverlay = new VisualElement { name = cardName + "_frame", pickingMode = PickingMode.Ignore };
            frameOverlay.AddToClassList("pd-dh-portal-frame");
            var frameTex = Resources.Load<Texture2D>(frameArtPath);
            if (frameTex != null)
                frameOverlay.style.backgroundImage = new StyleBackground(frameTex);
            card.Add(frameOverlay);

            // Topo do Portal: Badge de Tecla + Selo Temático + Faixa de Missão opcional
            var topGroup = new VisualElement { pickingMode = PickingMode.Ignore };
            topGroup.style.flexDirection = FlexDirection.Column;
            topGroup.style.flexShrink = 0;

            var topBar = new VisualElement { pickingMode = PickingMode.Ignore };
            topBar.AddToClassList("pd-dh-portal-top");

            var keyLbl = new Label(keyBadge) { pickingMode = PickingMode.Ignore };
            keyLbl.AddToClassList("pd-dh-portal-keybadge");
            ApplyHubFont(keyLbl, bodyFont);
            topBar.Add(keyLbl);

            var tagLbl = new Label(topTag) { pickingMode = PickingMode.Ignore };
            tagLbl.AddToClassList("pd-dh-portal-tag");
            ApplyHubFont(tagLbl, bodyFont);
            topBar.Add(tagLbl);
            topGroup.Add(topBar);

            if (highlighted)
            {
                var ribbon = new Label(missionBadgeText) { pickingMode = PickingMode.Ignore };
                ribbon.AddToClassList("pd-dh-portal-mission-ribbon");
                ApplyHubFont(ribbon, bodyFont);
                topGroup.Add(ribbon);
            }
            card.Add(topGroup);

            // Rodapé em vidro obsidiana com título Cinzel, descrição, micro-chips e CTA esculpido
            var footer = new VisualElement();
            footer.AddToClassList("pd-dh-portal-footer");

            var tLbl = new Label(title) { pickingMode = PickingMode.Ignore };
            tLbl.AddToClassList("pd-dh-portal-title");
            ApplyHubFont(tLbl, titleFont);
            footer.Add(tLbl);

            var sLbl = new Label(subtitle) { pickingMode = PickingMode.Ignore };
            sLbl.AddToClassList("pd-dh-portal-desc");
            ApplyHubFont(sLbl, bodyFont);
            footer.Add(sLbl);

            if (chips != null && chips.Length > 0)
            {
                var chipsRow = new VisualElement { pickingMode = PickingMode.Ignore };
                chipsRow.AddToClassList("pd-dh-chips-row");
                for (int i = 0; i < chips.Length; i++)
                {
                    var chipLbl = new Label(chips[i]) { pickingMode = PickingMode.Ignore };
                    chipLbl.AddToClassList("pd-dh-feature-chip");
                    ApplyHubFont(chipLbl, bodyFont);
                    chipsRow.Add(chipLbl);
                }
                footer.Add(chipsRow);
            }

            var ctaBtn = new Button(InvokeOnce) { name = ctaName, text = ctaText };
            ctaBtn.AddToClassList("pd-dh-portal-cta");
            ctaBtn.AddToClassList(isCyanTheme ? "pd-dh-portal-cta--cyan" : "pd-dh-portal-cta--gold");
            ApplyHubFont(ctaBtn, bodyFont);
            ctaBtn.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
            footer.Add(ctaBtn);
            card.Add(footer);

            card.RegisterCallback<ClickEvent>(_ => InvokeOnce());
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
            resBar.Add(BuildResourceBadge(CosmicTheme.IconCrystalDust, $"Pó de Estrela: {(_session?.CrystalDust ?? 0):N0}", new Color(0.76f, 0.48f, 1.0f)));
            resBar.Add(BuildResourceBadge("Textures/UI/panels/loot_screen_04_icon_sovereign_coins", $"SOB: {(_session?.Inventory?.Gold ?? 0):N0}", new Color(0.98f, 0.85f, 0.36f)));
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

                    if (!_forgeWeaponFocalHas3D)
                    {
                        float rimFlash = Mathf.Clamp01(1f - t * 1.45f);
                        Color baseRim = GetEnhanceStageAuraColor(_forgeCurrentEnhanceLevel);
                        Color targetRim = isWeaponSuccess
                            ? Color.Lerp(baseRim, _forgeFxPalette.Core, rimFlash * 0.85f)
                            : Color.Lerp(baseRim, new Color(1.00f, 0.28f, 0.36f, 1f), rimFlash * 0.92f);
                        SetForgeBorder(_forgeWeaponFocalBox, 2.4f + rimFlash * 1.8f, targetRim, 130f);
                    }
                }
                else
                {
                    _forgeWeaponFocalBox.style.scale = new Scale(Vector3.one);
                    _forgeWeaponFocalBox.style.translate = new Translate(0f, 0f, 0f);
                    if (!_forgeWeaponFocalHas3D)
                    {
                        Color baseRim = GetEnhanceStageAuraColor(_forgeCurrentEnhanceLevel);
                        SetForgeBorder(_forgeWeaponFocalBox, 2.4f, new Color(baseRim.r, baseRim.g, baseRim.b, 0.90f), 130f);
                    }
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
            var titleFont = CosmicNameStyle.DisplayFont;
            var bodyFont = PartyUiKit.BodyFont;

            // Dimensões 4:3 (mesma proporção 1024x768 das molduras) com safe-area 100% interna às bordas esculpidas
            const float cardW = 760f;
            const float cardH = 570f;

            var backdrop = new VisualElement { name = ok ? "enchant_result_modal_success_backdrop" : "enchant_result_modal_fail_backdrop" };
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0; backdrop.style.top = 0; backdrop.style.right = 0; backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = ok
                ? new Color(0.012f, 0.018f, 0.044f, 0.86f)
                : new Color(0.024f, 0.014f, 0.018f, 0.88f);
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

            // Camada atmosférica sutil atrás do card (sem caixas/retângulos grossos explodindo fora da moldura)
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

            // Card Principal com Arte Personalizada 4:3 (safe-area 108px laterais, >106px topo, >82-98px base)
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
            card.style.paddingTop = ok ? 114 : 106;
            card.style.paddingBottom = ok ? 82 : 98;
            card.style.paddingLeft = 108;
            card.style.paddingRight = 108;

            var frameTex = Resources.Load<Texture2D>(ok ? ForgeResultModalSuccessArtPath : ForgeResultModalFailArtPath);
            if (frameTex != null)
            {
                var bgImg = new Image { image = frameTex, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
                bgImg.style.position = Position.Absolute;
                bgImg.style.left = 0; bgImg.style.top = 0; bgImg.style.right = 0; bgImg.style.bottom = 0;
                card.Add(bgImg);
            }

            // Reflexo sutil glassmórfico interno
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

            // Botão Circular Discreto [✕] posicionado estritamente dentro da safe-area (sem tocar na gema do canto)
            var closeX = new Button(CloseEnchantResultModal) { name = "btn_enchant_result_close_x", text = "✕" };
            closeX.AddToClassList("pd-enchant-close-x");
            closeX.AddToClassList(ok ? "pd-enchant-close-x--success" : "pd-enchant-close-x--fail");
            closeX.style.position = Position.Absolute;
            closeX.style.top = ok ? 96 : 92;
            closeX.style.right = 98;
            ApplyHubFont(closeX, bodyFont);
            card.Add(closeX);

            // 1. Cabeçalho Limpo e Elegante (filetes finos + losango discreto + título Cinzel — ZERO pílula oval ou ⚠)
            var header = new VisualElement { pickingMode = PickingMode.Ignore };
            header.style.alignItems = Align.Center;
            header.style.width = Length.Percent(100);
            header.style.flexShrink = 0;

            string kickerTxt = ok
                ? (data.UnlockedRuneSlot
                    ? (pt ? "SLOT DE RUNA DESBLOQUEADO" : "RUNE SLOT UNLOCKED")
                    : (pt ? "ENCANTAMENTO CONCLUÍDO" : "ENCHANTMENT SUCCEEDED"))
                : (pt ? "ENCANTAMENTO FALHOU" : "ENCHANTMENT FAILED");

            Color accentLine = ok
                ? new Color(0.36f, 0.88f, 1.00f, 0.48f)
                : new Color(0.94f, 0.42f, 0.36f, 0.48f);
            Color accentGem = ok
                ? new Color(1.00f, 0.88f, 0.48f, 0.92f)
                : new Color(0.98f, 0.48f, 0.36f, 0.92f);

            var kickerRow = new VisualElement { name = "enchant_result_kicker_row", pickingMode = PickingMode.Ignore };
            kickerRow.style.flexDirection = FlexDirection.Row;
            kickerRow.style.alignItems = Align.Center;
            kickerRow.style.justifyContent = Justify.Center;
            kickerRow.style.marginBottom = 6;

            var lineL = new VisualElement { pickingMode = PickingMode.Ignore };
            lineL.style.width = 48; lineL.style.height = 1; lineL.style.backgroundColor = accentLine;
            var gemL = new VisualElement { pickingMode = PickingMode.Ignore };
            gemL.style.width = 5; gemL.style.height = 5; gemL.style.marginLeft = 8; gemL.style.marginRight = 10;
            gemL.style.rotate = new Rotate(new Angle(45f, AngleUnit.Degree));
            gemL.style.backgroundColor = accentGem;

            var kickerLbl = new Label(kickerTxt) { name = "enchant_result_kicker_label", pickingMode = PickingMode.Ignore };
            kickerLbl.style.fontSize = 10.5f;
            kickerLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            kickerLbl.style.letterSpacing = 2.6f;
            kickerLbl.style.color = ok ? new Color(0.56f, 0.94f, 1.00f) : new Color(0.96f, 0.66f, 0.60f);
            ApplyHubFont(kickerLbl, bodyFont);

            var gemR = new VisualElement { pickingMode = PickingMode.Ignore };
            gemR.style.width = 5; gemR.style.height = 5; gemR.style.marginLeft = 10; gemR.style.marginRight = 8;
            gemR.style.rotate = new Rotate(new Angle(45f, AngleUnit.Degree));
            gemR.style.backgroundColor = accentGem;
            var lineR = new VisualElement { pickingMode = PickingMode.Ignore };
            lineR.style.width = 48; lineR.style.height = 1; lineR.style.backgroundColor = accentLine;

            kickerRow.Add(lineL);
            kickerRow.Add(gemL);
            kickerRow.Add(kickerLbl);
            kickerRow.Add(gemR);
            kickerRow.Add(lineR);
            header.Add(kickerRow);

            string titleTxt = ok
                ? (pt ? $"ARMA APRIMORADA  +{data.NewLevel}" : $"WEAPON ENHANCED  +{data.NewLevel}")
                : (pt ? "FORJA INSTÁVEL" : "UNSTABLE FORGE");
            var titleLbl = new Label(titleTxt) { name = "enchant_result_title_label", pickingMode = PickingMode.Ignore };
            titleLbl.style.fontSize = 22f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Normal;
            titleLbl.style.letterSpacing = 2.0f;
            titleLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            titleLbl.style.color = ok ? new Color(1.00f, 0.94f, 0.72f) : new Color(1.00f, 0.84f, 0.80f);
            titleLbl.style.unityTextOutlineWidth = 0.9f;
            titleLbl.style.unityTextOutlineColor = new Color(0.04f, 0.04f, 0.06f, 1f);
            titleLbl.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 1f),
                blurRadius = 10f,
                color = ok ? new Color(0.22f, 0.78f, 1.00f, 0.52f) : new Color(0.92f, 0.24f, 0.22f, 0.56f)
            };
            ApplyHubFont(titleLbl, titleFont);
            header.Add(titleLbl);
            card.Add(header);

            // 2. Centro: Medalhão da Arma + Cards de Status + Diagnóstico Limpo (100% dentro da largura útil de 544px)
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
            weaponRow.style.marginBottom = 14;

            var weaponMedal = new VisualElement { pickingMode = PickingMode.Ignore };
            weaponMedal.style.width = 84; weaponMedal.style.height = 84;
            weaponMedal.style.marginRight = 16;
            weaponMedal.style.flexShrink = 0;
            weaponMedal.style.paddingLeft = 8; weaponMedal.style.paddingRight = 8;
            weaponMedal.style.paddingTop = 8; weaponMedal.style.paddingBottom = 8;
            weaponMedal.style.alignItems = Align.Center;
            weaponMedal.style.justifyContent = Justify.Center;
            weaponMedal.style.backgroundColor = ok
                ? new Color(0.04f, 0.08f, 0.18f, 0.92f)
                : new Color(0.11f, 0.06f, 0.08f, 0.92f);
            SetForgeBorder(weaponMedal, 1.6f,
                ok ? new Color(0.98f, 0.82f, 0.36f, 0.82f) : new Color(0.92f, 0.36f, 0.32f, 0.72f), 10f);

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
            wpnNameLbl.style.letterSpacing = 0.4f;
            wpnNameLbl.style.color = new Color(0.98f, 0.96f, 0.92f);
            wpnNameLbl.style.whiteSpace = WhiteSpace.Normal;
            wpnNameLbl.style.marginBottom = 8;
            ApplyHubFont(wpnNameLbl, bodyFont);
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
                    marginRight: 10,
                    bodyFont: bodyFont));
                chipsRow.Add(BuildEnchantStatChip(
                    pt ? "PODER DA ARMA" : "WEAPON POWER",
                    $"×{data.PrevMultiplier:0.00} → ×{data.NewMultiplier:0.00}" + (pctGain > 0 ? $" (+{pctGain}%)" : ""),
                    new Color(0.46f, 0.95f, 1.00f),
                    isFail: false,
                    marginRight: 0,
                    bodyFont: bodyFont));
            }
            else
            {
                chipsRow.Add(BuildEnchantStatChip(
                    pt ? "NÍVEL PRESERVADO" : "LEVEL KEPT",
                    $"+{data.PrevLevel}",
                    new Color(1.00f, 0.82f, 0.68f),
                    isFail: true,
                    marginRight: 10,
                    bodyFont: bodyFont));
                chipsRow.Add(BuildEnchantStatChip(
                    pt ? "STATUS" : "STATUS",
                    pt ? "NÃO APRIMORADO" : "NOT ENHANCED",
                    new Color(1.00f, 0.56f, 0.54f),
                    isFail: true,
                    marginRight: 0,
                    bodyFont: bodyFont));
            }
            infoCol.Add(chipsRow);
            weaponRow.Add(infoCol);
            centerWrap.Add(weaponRow);

            // Caixa limpa e discreta de diagnóstico / resultado (obsidiana + filete lateral de cor)
            var detailBox = new VisualElement { name = "enchant_result_detail_box", pickingMode = PickingMode.Ignore };
            detailBox.style.width = Length.Percent(100);
            detailBox.style.paddingLeft = 18; detailBox.style.paddingRight = 18;
            detailBox.style.paddingTop = 11; detailBox.style.paddingBottom = 11;
            detailBox.style.backgroundColor = ok
                ? new Color(0.04f, 0.08f, 0.16f, 0.82f)
                : new Color(0.11f, 0.05f, 0.07f, 0.84f);
            SetForgeBorder(detailBox, 1.0f,
                ok ? new Color(0.32f, 0.84f, 1.00f, 0.28f) : new Color(0.90f, 0.36f, 0.34f, 0.30f), 8f);
            detailBox.style.borderLeftWidth = 3f;
            detailBox.style.borderLeftColor = ok
                ? new Color(0.38f, 0.90f, 1.00f, 0.88f)
                : new Color(0.96f, 0.40f, 0.34f, 0.88f);

            var detailLbl = new Label(string.IsNullOrWhiteSpace(data.DetailMessage)
                ? (ok ? "Energia cósmica selada com perfeição na lâmina!" : "A forja não conseguiu estabilizar o encantamento.")
                : data.DetailMessage) { pickingMode = PickingMode.Ignore };
            detailLbl.style.fontSize = 12f;
            detailLbl.style.unityFontStyleAndWeight = FontStyle.Normal;
            detailLbl.style.whiteSpace = WhiteSpace.Normal;
            detailLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            detailLbl.style.color = ok ? new Color(0.86f, 0.96f, 1.00f) : new Color(0.95f, 0.88f, 0.87f);
            ApplyHubFont(detailLbl, bodyFont);
            detailBox.Add(detailLbl);
            centerWrap.Add(detailBox);

            card.Add(centerWrap);

            // 3. Rodapé: Botão Esculpido de Fechar proporcional e 100% dentro da cavidade inferior
            var closeBtn = new Button(CloseEnchantResultModal) { name = "btn_enchant_result_close" };
            closeBtn.AddToClassList("pd-enchant-close-btn");
            closeBtn.AddToClassList(ok ? "pd-enchant-close-btn--success" : "pd-enchant-close-btn--fail");
            closeBtn.style.width = ok ? 248 : 212;
            closeBtn.style.height = 56;
            closeBtn.style.flexShrink = 0;
            closeBtn.style.marginTop = 10;
            closeBtn.style.position = Position.Relative;

            var btnArt = Resources.Load<Texture2D>(ok ? ForgeResultCloseBtnSuccessArtPath : ForgeResultCloseBtnFailArtPath);
            if (btnArt != null)
            {
                closeBtn.style.backgroundImage = new StyleBackground(btnArt);
                closeBtn.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                closeBtn.style.backgroundColor = Color.clear;
                closeBtn.style.borderTopWidth = 0; closeBtn.style.borderBottomWidth = 0;
                closeBtn.style.borderLeftWidth = 0; closeBtn.style.borderRightWidth = 0;
            }
            else
            {
                closeBtn.AddToClassList("pd-tw-btn");
                closeBtn.AddToClassList(ok ? "pd-tw-btn-gold" : "pd-tw-btn-forge-locked");
            }

            var closeBtnLbl = new Label(pt ? "FECHAR" : "CLOSE") { pickingMode = PickingMode.Ignore };
            closeBtnLbl.style.fontSize = 13f;
            closeBtnLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            closeBtnLbl.style.letterSpacing = 2.6f;
            closeBtnLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            closeBtnLbl.style.color = ok ? new Color(1.00f, 0.97f, 0.86f) : new Color(0.98f, 0.90f, 0.88f);
            closeBtnLbl.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 1f),
                blurRadius = 5f,
                color = new Color(0f, 0f, 0f, 0.95f)
            };
            ApplyHubFont(closeBtnLbl, bodyFont);
            closeBtn.Add(closeBtnLbl);
            card.Add(closeBtn);

            backdrop.Add(card);
            return backdrop;
        }

        private static VisualElement BuildEnchantStatChip(string caption, string value, Color valueColor, bool isFail, float marginRight, Font bodyFont = null)
        {
            var chip = new VisualElement { pickingMode = PickingMode.Ignore };
            chip.AddToClassList("pd-enchant-stat-chip");
            if (isFail) chip.AddToClassList("pd-enchant-stat-chip--fail");
            chip.style.marginRight = marginRight;

            var capLbl = new Label(caption) { pickingMode = PickingMode.Ignore };
            capLbl.style.fontSize = 9f;
            capLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            capLbl.style.letterSpacing = 1.2f;
            capLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            capLbl.style.color = isFail ? new Color(0.88f, 0.68f, 0.66f) : new Color(0.68f, 0.84f, 0.96f);
            capLbl.style.marginBottom = 3;
            ApplyHubFont(capLbl, bodyFont);
            chip.Add(capLbl);

            var valLbl = new Label(value) { pickingMode = PickingMode.Ignore };
            valLbl.style.fontSize = 13f;
            valLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            valLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            valLbl.style.whiteSpace = WhiteSpace.Normal;
            valLbl.style.color = valueColor;
            ApplyHubFont(valLbl, bodyFont);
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

            var titleFont = CosmicNameStyle.DisplayFont;
            var bodyFont = PartyUiKit.BodyFont;

            var card = new VisualElement { name = "dismantle_result_modal_card" };
            card.style.width = 640;
            card.style.maxWidth = Length.Percent(92);
            card.style.maxHeight = Length.Percent(90);
            card.style.paddingLeft = 28; card.style.paddingRight = 28;
            card.style.paddingTop = 24; card.style.paddingBottom = 24;
            card.style.backgroundColor = new Color(0.036f, 0.056f, 0.104f, 0.99f);
            SetForgeBorder(card, 1.8f, new Color(0.92f, 0.76f, 0.36f, 0.78f), 12f);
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
            title.style.unityFontStyleAndWeight = FontStyle.Normal;
            title.style.letterSpacing = 1.8f;
            title.style.color = new Color(1.0f, 0.90f, 0.54f);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 16;
            ApplyHubFont(title, titleFont);
            card.Add(title);

            // Caixa destacada com DESENHO GRANDE (96x96) do item desmontado + taxa paga
            var itemBox = new VisualElement();
            itemBox.style.flexDirection = FlexDirection.Row;
            itemBox.style.alignItems = Align.Center;
            itemBox.style.backgroundColor = new Color(0.056f, 0.084f, 0.146f, 0.96f);
            SetForgeBorder(itemBox, 1.4f, GetDismantleTierColor(data.Tier), 10f);
            itemBox.style.paddingLeft = 16; itemBox.style.paddingRight = 16;
            itemBox.style.paddingTop = 12; itemBox.style.paddingBottom = 12;
            itemBox.style.marginBottom = 16;

            var itemThumb = new VisualElement();
            itemThumb.style.width = 96; itemThumb.style.height = 96;
            itemThumb.style.marginRight = 16;
            itemThumb.style.flexShrink = 0;
            itemThumb.style.backgroundColor = new Color(0.03f, 0.045f, 0.085f, 1f);
            itemThumb.style.paddingLeft = 6; itemThumb.style.paddingRight = 6;
            itemThumb.style.paddingTop = 6; itemThumb.style.paddingBottom = 6;
            SetForgeBorder(itemThumb, 1.6f, GetDismantleTierColor(data.Tier), 10f);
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
            dismantledTag.style.fontSize = 10.5f;
            dismantledTag.style.unityFontStyleAndWeight = FontStyle.Bold;
            dismantledTag.style.letterSpacing = 1.0f;
            dismantledTag.style.color = new Color(0.98f, 0.68f, 0.42f);
            dismantledTag.style.marginBottom = 4;
            ApplyHubFont(dismantledTag, bodyFont);
            itemTextCol.Add(dismantledTag);

            var itemNameLbl = new Label(displayItemName);
            itemNameLbl.style.fontSize = 16f;
            itemNameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            itemNameLbl.style.color = Color.white;
            itemNameLbl.style.whiteSpace = WhiteSpace.Normal;
            itemNameLbl.style.marginBottom = 8;
            ApplyHubFont(itemNameLbl, bodyFont);
            itemTextCol.Add(itemNameLbl);

            var feeRow = new VisualElement();
            feeRow.style.flexDirection = FlexDirection.Row;
            feeRow.style.alignItems = Align.Center;
            var sovTex = Resources.Load<Texture2D>("Textures/UI/panels/loot_screen_04_icon_sovereign_coins");
            if (sovTex != null)
            {
                var sovImg = new Image { image = sovTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                sovImg.style.width = 20; sovImg.style.height = 20; sovImg.style.marginRight = 8; sovImg.style.flexShrink = 0;
                feeRow.Add(sovImg);
            }
            var feeLbl = new Label(pt
                ? $"Taxa paga: -{data.SovereignFee:N0} SOB  (Saldo: {data.NewSovereignsTotal:N0})"
                : $"Fee paid: -{data.SovereignFee:N0} SOB  (Balance: {data.NewSovereignsTotal:N0})");
            feeLbl.style.fontSize = 12.5f;
            feeLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            feeLbl.style.color = new Color(0.98f, 0.84f, 0.42f);
            feeLbl.style.whiteSpace = WhiteSpace.Normal;
            feeLbl.style.flexShrink = 1;
            ApplyHubFont(feeLbl, bodyFont);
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

            var titleFont = CosmicNameStyle.DisplayFont;
            var bodyFont = PartyUiKit.BodyFont;

            var card = new VisualElement();
            bool isMissionActive = _session?.Journey != null
                && _session.Journey.Chapter02Completed
                && _session.Journey.DwarfForgeMission == DwarfForgeMissionStage.GoToForgeAndLearn;

            card.style.width = 940;
            card.style.maxWidth = Length.Percent(94);
            card.style.maxHeight = Length.Percent(92);
            card.style.overflow = Overflow.Hidden;
            card.style.paddingLeft = 24; card.style.paddingRight = 24;
            card.style.paddingTop = 18; card.style.paddingBottom = 18;
            card.style.backgroundColor = new Color(0.036f, 0.056f, 0.104f, 0.99f);
            SetForgeBorder(card, 1.8f, new Color(0.92f, 0.76f, 0.36f, 0.78f), 12f);

            var title = new Label(isMissionActive
                ? "MISSÃO DA FORJA — MAESTRIA & OFICINA DO FERREIRO (+0 → +17)"
                : "COMO FUNCIONA A MAESTRIA & FORJA DE ARMAS (+0 → +17)");
            title.style.fontSize = 18;
            title.style.unityFontStyleAndWeight = FontStyle.Normal;
            title.style.letterSpacing = 1.4f;
            title.style.color = new Color(1.0f, 0.90f, 0.54f);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.whiteSpace = WhiteSpace.Normal;
            title.style.marginBottom = 6;
            ApplyHubFont(title, titleFont);
            card.Add(title);

            var quote = new Label("\"Cada arma tem seu tipo e sua Maestria! Abatendo monstros sua arma sobe até +17 (10 XP de mob = 1 XP), fortalecendo aquela arma 100% e compartilhando a Maestria com todas do mesmo tipo!\" — O Anão Ferreiro");
            quote.style.fontSize = 12;
            quote.style.color = new Color(0.84f, 0.92f, 0.98f);
            quote.style.unityTextAlign = TextAnchor.MiddleCenter;
            quote.style.whiteSpace = WhiteSpace.Normal;
            quote.style.marginBottom = 10;
            ApplyHubFont(quote, bodyFont);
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
                "3. PÓ DE ESTRELA, FORJA & 6 RUNAS",
                "Use Pó de Estrela diretamente para subir o nível das armas (+0 → +17) ou como catalisador na bigorna (junto a SOB, Metais e Minerais). Nos marcos +2, +4, +6, +8, +10 e +11 você libera até 6 espaços de Runa e acende a aura 3D da lâmina!",
                new Color(0.72f, 0.54f, 1.00f)));
            howGrid.Add(BuildForgeRuleStepCard(
                "4. GEMAS (2→1) & DESMONTAR SOBRAS",
                "Funda 2 Gemas iguais em 1 mais forte na aba GEMAS & RUNAS, e desmonte equipamentos sobrando para obter Metais e Minerais para a bigorna!",
                new Color(0.30f, 0.92f, 0.66f)));
            card.Add(howGrid);

            // Banner 16:9 da Arte Oficial do Anão explicando as 4 espadas (Preta -> Meio Colorida -> Colorida -> Divina!)
            var artFrame = new VisualElement();
            artFrame.style.height = 176;
            artFrame.style.flexShrink = 1;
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

            var forgeTitleFont = CosmicNameStyle.DisplayFont;
            var forgeBodyFont = PartyUiKit.BodyFont;

            var invHdr = new Label("INVENTÁRIO DO JOGADOR");
            invHdr.style.flexShrink = 0;
            invHdr.style.fontSize = 13.5f;
            invHdr.style.unityFontStyleAndWeight = FontStyle.Normal;
            invHdr.style.letterSpacing = 1.2f;
            invHdr.style.color = new Color(1.00f, 0.91f, 0.62f);
            invHdr.style.unityTextAlign = TextAnchor.MiddleCenter;
            invHdr.style.marginBottom = 8;
            ApplyHubFont(invHdr, forgeTitleFont);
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
                slot.style.width = 84;
                slot.style.height = 84;
                slot.style.marginRight = 6;
                slot.style.marginBottom = 6;
                slot.style.backgroundColor = !string.IsNullOrEmpty(wId) ? new Color(0.025f, 0.036f, 0.064f, 1.0f) : new Color(0.032f, 0.044f, 0.074f, 1.0f);
                slot.style.alignItems = Align.Center;
                slot.style.justifyContent = Justify.Center;
                slot.style.position = Position.Relative;
                slot.style.overflow = Overflow.Hidden;
                slot.style.paddingLeft = 5; slot.style.paddingRight = 5;
                slot.style.paddingTop = 5; slot.style.paddingBottom = 5;
                SetForgeBorder(slot, isSel ? 2.4f : 1.2f, isSel ? cyanAccent : new Color(0.24f, 0.34f, 0.46f, 0.85f), 8f);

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

            // Vitrine central limpa e ampliada (380x380 transparente sem textos/botões/barra, centrada em 50% X, 42.5% Y!)
            VisualElement forge3DViewport = null;
            if (!string.IsNullOrEmpty(_selectedForgeWeaponId))
            {
                var forgeOpts = Item3DViewportOptions.CreateDefault(ForgeFocal3DOwnerKey, stageAuraColor);
                forgeOpts.LightingPreset = Item3DLightingPreset.ForgeWarm;
                forgeOpts.Interactive = true;
                forgeOpts.ShowCompactToolbar = false;
                forgeOpts.ShowBadge = false;
                forgeOpts.ShowStudioBackdrop = false;
                forgeOpts.FillViewportCrop = true;
                forgeOpts.CircularClip = true;
                Item3DInspectionStage.UiHolderContext = null; // loja/forja: sem portador
                forge3DViewport = Item3DViewportFactory.TryCreateInteractive3DViewport(_selectedForgeWeaponId, forgeOpts);
            }
            bool forgeHas3D = forge3DViewport != null;

            const float forgeFocal3DSize = 380f;
            var weaponFocalBox = new VisualElement { pickingMode = forgeHas3D ? PickingMode.Position : PickingMode.Ignore };
            weaponFocalBox.name = "BlacksmithWeaponFocalCircle";
            weaponFocalBox.AddToClassList("pd-upgrade-focal-ring");
            weaponFocalBox.style.alignItems = Align.Center;
            weaponFocalBox.style.justifyContent = Justify.Center;
            weaponFocalBox.style.overflow = Overflow.Hidden;

            if (forgeHas3D)
            {
                // Host absoluto com bottom=15% -> centro vertical exato em (100% - 15%)/2 = 42.5% (centro do Anel Dourado em 720p..4K!)
                var focalCenterHost = new VisualElement { name = "BlacksmithWeaponFocalHost", pickingMode = PickingMode.Ignore };
                focalCenterHost.style.position = Position.Absolute;
                focalCenterHost.style.left = 0;
                focalCenterHost.style.right = 0;
                focalCenterHost.style.top = 0;
                focalCenterHost.style.bottom = Length.Percent(15f);
                focalCenterHost.style.alignItems = Align.Center;
                focalCenterHost.style.justifyContent = Justify.Center;

                weaponFocalBox.style.width = forgeFocal3DSize;
                weaponFocalBox.style.height = forgeFocal3DSize;
                weaponFocalBox.style.maxWidth = Length.Percent(92f);
                weaponFocalBox.style.maxHeight = Length.Percent(100f);
                weaponFocalBox.style.backgroundColor = Color.clear;
                weaponFocalBox.style.paddingLeft = 0; weaponFocalBox.style.paddingRight = 0;
                weaponFocalBox.style.paddingTop = 0; weaponFocalBox.style.paddingBottom = 0;
                weaponFocalBox.Add(forge3DViewport);

                focalCenterHost.Add(weaponFocalBox);
                altarStage.Add(focalCenterHost);
            }
            else
            {
                Item3DInspectionStage.ReleaseOwnerIfExists(ForgeFocal3DOwnerKey);
                weaponFocalBox.style.position = Position.Absolute;
                weaponFocalBox.style.left = Length.Percent(50);
                weaponFocalBox.style.top = Length.Percent(42.5f);
                weaponFocalBox.style.marginLeft = -focalDiameter * 0.5f;
                weaponFocalBox.style.marginTop = -focalDiameter * 0.5f;
                weaponFocalBox.style.width = focalDiameter;
                weaponFocalBox.style.height = focalDiameter;
                weaponFocalBox.style.backgroundColor = new Color(0.012f, 0.018f, 0.034f, 0.62f);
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
            }
            _forgeWeaponFocalBox = weaponFocalBox;
            _forgeWeaponFocalHas3D = forgeHas3D;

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
            int curDust = _session?.CrystalDust ?? 0;
            long curSov = _session?.Inventory?.Gold ?? 0;
            int curMet = _session?.ResourceMine?.Metals ?? 0;
            int curMin = _session?.ResourceMine?.Minerals ?? 0;
            bool hasReqXp = cost != null && curXp >= cost.XpRequired;
            bool hasReqDust = cost != null && curDust >= cost.CrystalDustCost;
            bool hasReqSov = cost != null && curSov >= cost.SovereignCost;
            bool hasReqMet = cost != null && curMet >= cost.MetalCost;
            bool hasReqMin = cost != null && curMin >= cost.MineralCost;
            bool canForgeNow = cost != null && hasReqXp && hasReqDust && hasReqSov && hasReqMet && hasReqMin;
            _forgeReadyToForge = canForgeNow;

            string missingHint = "";
            if (cost != null && !canForgeNow)
            {
                var missing = new List<string>(5);
                if (!hasReqXp) missing.Add($"XP ({curXp:N0}/{cost.XpRequired:N0})");
                if (!hasReqDust) missing.Add("Pó de Estrela");
                if (!hasReqSov) missing.Add("SOB");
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
            forgeCta.style.backgroundColor = new Color(0.015f, 0.018f, 0.025f, 1.0f);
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

            // Camada Interna: fundo preto puro sólido + filete fino na borda (zero ruído atrás do texto)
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

            // Texto principal bem nítido e destacado sobre o fundo preto puro
            var forgeCtaTitle = new Label(cost != null ? $"FORJAR UPGRADE (+{cost.TargetLevel})" : $"ARMA NO NÍVEL MÁXIMO (+{BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel})");
            forgeCtaTitle.pickingMode = PickingMode.Ignore;
            forgeCtaTitle.style.fontSize = 18.5f;
            forgeCtaTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            forgeCtaTitle.style.letterSpacing = 1.6f;
            forgeCtaTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            forgeCtaTitle.style.color = canForgeNow
                ? new Color(1.00f, 0.94f, 0.70f, 1f)
                : new Color(1.00f, 1.00f, 1.00f, 1f);
            forgeCtaTitle.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 1f),
                blurRadius = 4f,
                color = new Color(0f, 0f, 0f, 0.98f)
            };
            ApplyHubFont(forgeCtaTitle, forgeBodyFont);
            forgeCta.Add(forgeCtaTitle);

            // Texto inferior limpo e bem legível (custo / requisito)
            var forgeCtaSub = new Label(cost != null
                ? $"{cost.CrystalDustCost:N0} Pó de Estrela · {cost.SovereignCost:N0} SOB · {cost.MetalCost:N0} Metais · {cost.MineralCost:N0} Minerais{missingHint}"
                : "Maestria Suprema (+17) e todos os 6 slots de Runa liberados!");
            forgeCtaSub.pickingMode = PickingMode.Ignore;
            forgeCtaSub.style.fontSize = 11f;
            forgeCtaSub.style.unityFontStyleAndWeight = FontStyle.Bold;
            forgeCtaSub.style.marginTop = 3f;
            forgeCtaSub.style.unityTextAlign = TextAnchor.MiddleCenter;
            forgeCtaSub.style.color = canForgeNow
                ? new Color(0.98f, 0.92f, 0.72f, 1.0f)
                : new Color(0.94f, 0.80f, 0.76f, 1.0f);
            forgeCtaSub.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 1f),
                blurRadius = 3f,
                color = new Color(0f, 0f, 0f, 0.96f)
            };
            ApplyHubFont(forgeCtaSub, forgeBodyFont);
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
            // COLUNA 3 (DIREITA — 26%): SACRIFÍCIO LEVE & RECURSOS + BOTÃO SACRIFICAR (+XP)
            // =========================================================================
            var rightCol = new VisualElement();
            rightCol.style.width = Length.Percent(26);
            rightCol.style.minWidth = 280;
            rightCol.style.maxWidth = 390;
            rightCol.style.flexShrink = 0;
            rightCol.style.minHeight = 0;
            rightCol.style.flexDirection = FlexDirection.Column;

            var fodderCard = new VisualElement();
            fodderCard.style.flexGrow = 1;
            fodderCard.style.flexShrink = 1;
            fodderCard.style.minHeight = 0;
            fodderCard.style.backgroundColor = cardBgCol;
            fodderCard.style.paddingLeft = 14; fodderCard.style.paddingRight = 14;
            fodderCard.style.paddingTop = 12; fodderCard.style.paddingBottom = 12;
            SetForgeBorder(fodderCard, 1.4f, cardBorderCol, 8f);

            var fodHdrRow = new VisualElement();
            fodHdrRow.style.flexDirection = FlexDirection.Row;
            fodHdrRow.style.alignItems = Align.Center;
            fodHdrRow.style.justifyContent = Justify.Center;
            fodHdrRow.style.flexShrink = 0;
            fodHdrRow.style.marginBottom = 8;

            var fodHdr = new Label("SACRIFÍCIO & RECURSOS");
            fodHdr.style.fontSize = 13.5f;
            fodHdr.style.unityFontStyleAndWeight = FontStyle.Normal;
            fodHdr.style.letterSpacing = 1.2f;
            fodHdr.style.color = new Color(1.00f, 0.91f, 0.62f);
            fodHdr.style.marginRight = 8;
            ApplyHubFont(fodHdr, forgeTitleFont);
            fodHdrRow.Add(fodHdr);

            var tierPill = new Label($"TIER {reqTier}");
            tierPill.style.fontSize = 10f;
            tierPill.style.unityFontStyleAndWeight = FontStyle.Bold;
            tierPill.style.letterSpacing = 1.0f;
            tierPill.style.color = new Color(0.62f, 0.94f, 1.00f);
            tierPill.style.backgroundColor = new Color(0.06f, 0.16f, 0.28f, 0.96f);
            tierPill.style.paddingLeft = 7; tierPill.style.paddingRight = 7;
            tierPill.style.paddingTop = 2; tierPill.style.paddingBottom = 2;
            SetForgeBorder(tierPill, 1f, new Color(0.36f, 0.86f, 1.00f, 0.56f), 5f);
            ApplyHubFont(tierPill, forgeBodyFont);
            fodHdrRow.Add(tierPill);
            fodderCard.Add(fodHdrRow);

            var fodDivider = new VisualElement { pickingMode = PickingMode.Ignore };
            fodDivider.style.height = 1;
            fodDivider.style.flexShrink = 0;
            fodDivider.style.marginBottom = 10;
            fodDivider.style.backgroundColor = new Color(0.92f, 0.78f, 0.42f, 0.28f);
            fodderCard.Add(fodDivider);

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
                    fRow.style.paddingLeft = 10; fRow.style.paddingRight = 10;
                    fRow.style.paddingTop = 9; fRow.style.paddingBottom = 9;
                    fRow.style.marginBottom = 8;
                    fRow.style.backgroundColor = selFod ? new Color(0.068f, 0.165f, 0.245f, 1.0f) : new Color(0.032f, 0.048f, 0.084f, 1.0f);
                    SetForgeBorder(fRow, selFod ? 2.0f : 1.1f, selFod ? cyanAccent : new Color(0.28f, 0.38f, 0.50f, 0.72f), 8f);

                    var fThumb = new VisualElement { pickingMode = PickingMode.Ignore };
                    fThumb.style.width = 76; fThumb.style.height = 76;
                    fThumb.style.flexShrink = 0;
                    fThumb.style.marginRight = 12;
                    fThumb.style.backgroundColor = new Color(0.020f, 0.030f, 0.055f, 1.0f);
                    fThumb.style.paddingLeft = 4; fThumb.style.paddingRight = 4;
                    fThumb.style.paddingTop = 4; fThumb.style.paddingBottom = 4;
                    fThumb.style.overflow = Overflow.Hidden;
                    SetForgeBorder(fThumb, 1.6f, selFod ? cyanAccent : new Color(0.56f, 0.48f, 0.30f, 0.78f), 8f);
                    var fTex = SplitCharacterModalPanel.ResolveItemIconTexture(fid);
                    if (fTex != null)
                    {
                        var img = new Image { image = fTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                        img.style.width = Length.Percent(100); img.style.height = Length.Percent(100);
                        fThumb.Add(img);
                    }
                    fRow.Add(fThumb);

                    var fInfo = new VisualElement { pickingMode = PickingMode.Ignore };
                    fInfo.style.flexGrow = 1; fInfo.style.minWidth = 0; fInfo.style.marginRight = 8;
                    var fName = new Label(fDef?.Name ?? fid);
                    fName.style.fontSize = 13.5f;
                    fName.style.unityFontStyleAndWeight = FontStyle.Bold;
                    fName.style.color = selFod ? new Color(0.68f, 0.96f, 1.0f) : new Color(0.94f, 0.96f, 1.00f);
                    fName.style.whiteSpace = WhiteSpace.Normal;
                    fName.style.marginBottom = 4;
                    ApplyHubFont(fName, forgeBodyFont);

                    var fSub = new Label($"Sacrifício leve  ·  +{xpEach:N0} XP");
                    fSub.style.fontSize = 11.5f;
                    fSub.style.unityFontStyleAndWeight = FontStyle.Bold;
                    fSub.style.color = new Color(0.46f, 0.90f, 1.00f);
                    fSub.style.whiteSpace = WhiteSpace.Normal;
                    ApplyHubFont(fSub, forgeBodyFont);

                    fInfo.Add(fName);
                    fInfo.Add(fSub);
                    fRow.Add(fInfo);

                    var fQty = new Label($"×{qty}");
                    fQty.pickingMode = PickingMode.Ignore;
                    fQty.style.flexShrink = 0;
                    fQty.style.fontSize = 14f;
                    fQty.style.unityFontStyleAndWeight = FontStyle.Bold;
                    fQty.style.color = goldAccent;
                    ApplyHubFont(fQty, forgeBodyFont);
                    fRow.Add(fQty);

                    string capturedFodId = fid;
                    fRow.RegisterCallback<ClickEvent>(_ => { _selectedFodderWeaponId = capturedFodId; RebuildView(); });
                    fodScroll.Add(fRow);
                }
            }
            else
            {
                var emptyCard = new VisualElement { name = "forge_empty_fodder_callout", pickingMode = PickingMode.Ignore };
                emptyCard.style.paddingLeft = 14; emptyCard.style.paddingRight = 14;
                emptyCard.style.paddingTop = 12; emptyCard.style.paddingBottom = 12;
                emptyCard.style.marginBottom = 12;
                emptyCard.style.backgroundColor = new Color(0.032f, 0.052f, 0.092f, 0.94f);
                SetForgeBorder(emptyCard, 1.0f, new Color(0.32f, 0.56f, 0.78f, 0.36f), 8f);
                emptyCard.style.borderLeftWidth = 3f;
                emptyCard.style.borderLeftColor = new Color(0.38f, 0.88f, 1.00f, 0.84f);

                var emptyTitle = new Label($"Nenhuma arma Tier {reqTier} sobrando");
                emptyTitle.style.fontSize = 13f;
                emptyTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                emptyTitle.style.color = new Color(0.92f, 0.96f, 1.00f);
                emptyTitle.style.whiteSpace = WhiteSpace.Normal;
                emptyTitle.style.marginBottom = 5;
                ApplyHubFont(emptyTitle, forgeBodyFont);

                var emptyHint = new Label("Abata monstros com esta arma equipada (10 XP mob = +1 XP) para evoluir Maestria até +17.");
                emptyHint.style.fontSize = 11.5f;
                emptyHint.style.color = new Color(0.72f, 0.82f, 0.92f);
                emptyHint.style.whiteSpace = WhiteSpace.Normal;
                ApplyHubFont(emptyHint, forgeBodyFont);

                emptyCard.Add(emptyTitle);
                emptyCard.Add(emptyHint);
                fodScroll.Add(emptyCard);
            }

            // Recursos de Forja logo abaixo na coluna Fodder & Recursos (Pó de Estrela + Metais + Minerais)
            if (cost != null)
            {
                var resHdrRow = new VisualElement { pickingMode = PickingMode.Ignore };
                resHdrRow.style.flexDirection = FlexDirection.Row;
                resHdrRow.style.alignItems = Align.Center;
                resHdrRow.style.marginTop = 6;
                resHdrRow.style.marginBottom = 10;

                var resGem = new VisualElement { pickingMode = PickingMode.Ignore };
                resGem.style.width = 6; resGem.style.height = 6; resGem.style.marginRight = 8;
                resGem.style.rotate = new Rotate(new Angle(45f, AngleUnit.Degree));
                resGem.style.backgroundColor = goldAccent;

                var resTitle = new Label("RECURSOS DO PRÓXIMO NÍVEL");
                resTitle.style.fontSize = 11.5f;
                resTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                resTitle.style.letterSpacing = 1.4f;
                resTitle.style.color = new Color(1.00f, 0.88f, 0.46f);
                resTitle.style.marginRight = 8;
                ApplyHubFont(resTitle, forgeBodyFont);

                var resLine = new VisualElement { pickingMode = PickingMode.Ignore };
                resLine.style.flexGrow = 1; resLine.style.height = 1;
                resLine.style.backgroundColor = new Color(0.96f, 0.82f, 0.38f, 0.34f);

                resHdrRow.Add(resGem);
                resHdrRow.Add(resTitle);
                resHdrRow.Add(resLine);
                fodScroll.Add(resHdrRow);

                int haveDust = _session?.CrystalDust ?? 0;
                int haveMetals = _session?.ResourceMine?.Metals ?? 0;
                int haveMinerals = _session?.ResourceMine?.Minerals ?? 0;
                fodScroll.Add(BuildForgeResourceRequirementRow(CosmicTheme.IconCrystalDust, "Pó de Estrela", haveDust, cost.CrystalDustCost, forgeBodyFont));
                fodScroll.Add(BuildForgeResourceRequirementRow("Textures/UI/panels/icon_resource_metal", "Metais", haveMetals, cost.MetalCost, forgeBodyFont));
                fodScroll.Add(BuildForgeResourceRequirementRow("Textures/UI/panels/icon_resource_mineral", "Minerais", haveMinerals, cost.MineralCost, forgeBodyFont));
            }

            fodderCard.Add(fodScroll);
            rightCol.Add(fodderCard);

            // Botão Direto de Evolução com Pó de Estrela (sobe +1 nível diretamente consumindo Pó de Estrela)
            int directDustCost = (_session != null && !string.IsNullOrEmpty(_selectedForgeWeaponId) && cost != null)
                ? BlacksmithEnchantAndDismantleSystem.GetCrystalDustCostToLevelUpWeapon(_session.WeaponEnchants, _selectedForgeWeaponId)
                : 0;
            bool canDirectDustLevelUp = cost != null && directDustCost > 0 && curDust >= directDustCost;
            var dustLevelCta = new Button(() => ExecuteForgeCrystalDustLevelUp())
            {
                name = "btn_forge_crystal_levelup",
                text = cost == null
                    ? $"NÍVEL MÁXIMO (+{BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel})"
                    : (canDirectDustLevelUp
                        ? $"EVOLUIR (+{cost.TargetLevel}) · {directDustCost:N0} PÓ DE ESTRELA"
                        : $"PÓ DE ESTRELA (+{cost.TargetLevel}) · {curDust:N0}/{directDustCost:N0}")
            };
            dustLevelCta.AddToClassList("pd-tw-btn");
            dustLevelCta.AddToClassList("pd-tw-btn-cyan");
            dustLevelCta.style.flexShrink = 0;
            dustLevelCta.style.height = 46;
            dustLevelCta.style.marginTop = 8;
            dustLevelCta.style.fontSize = 12f;
            dustLevelCta.style.backgroundColor = canDirectDustLevelUp
                ? new Color(0.30f, 0.14f, 0.52f, 1.0f)
                : new Color(0.12f, 0.08f, 0.20f, 1.0f);
            SetForgeBorder(dustLevelCta, canDirectDustLevelUp ? 1.8f : 1.1f,
                canDirectDustLevelUp ? CosmicTheme.Hex(0xC27BFF) : new Color(0.45f, 0.34f, 0.58f, 0.78f), 6f);
            dustLevelCta.SetEnabled(cost != null);
            rightCol.Add(dustLevelCta);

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
            sacCta.style.height = 48;
            sacCta.style.marginTop = 6;
            sacCta.style.fontSize = 13.5f;
            sacCta.SetEnabled(canSacrifice);
            rightCol.Add(sacCta);
            columns.Add(rightCol);

            root.Add(columns);
            ApplyForgeVfxVisualState();
        }

        public BlacksmithUpgradeResult ExecuteForgeCrystalDustLevelUp()
        {
            if (_session == null || string.IsNullOrEmpty(_selectedForgeWeaponId))
            {
                _forgeStatusMessage = "Selecione uma arma válida para evoluir com Pó de Estrela.";
                _forgeStatusIsSuccess = false;
                _forgeStatusWeaponId = _selectedForgeWeaponId;
                _feedback?.ShowToast(_forgeStatusMessage, CombatFeedbackStyle.NormalDamage, 2.5f);
                RebuildView();
                return null;
            }

            int prevLv = _session.WeaponEnchants?.GetEnhanceLevel(_selectedForgeWeaponId) ?? 0;
            float prevMult = BlacksmithEnchantAndDismantleSystem.GetDamageBonusMultiplier(prevLv);
            var targetDef = ItemCatalog.Get(_selectedForgeWeaponId);

            var res = _session.TryLevelUpWeaponWithCrystalDust(_selectedForgeWeaponId);
            _forgeStatusMessage = res?.Message ?? "Não foi possível evoluir a arma com Pó de Estrela.";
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
                string kicker = unlockedRune ? "✦  SLOT DE RUNA DESBLOQUEADO  ✦" : "✦  EVOLUÇÃO COM PÓ DE ESTRELA  ✦";
                string title = $"+{newLv} EVOLUÍDO";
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
                    DetailMessage = _forgeStatusMessage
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
            }

            RebuildView();
            return res;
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

        private static VisualElement BuildForgeResourceRequirementRow(string iconPath, string name, int have, int need, Font bodyFont = null)
        {
            bool ok = have >= need;
            int missing = Math.Max(0, need - have);
            float ratio = need > 0 ? Mathf.Clamp01(have / (float)need) : 1f;
            Color accentCol = ok
                ? new Color(0.32f, 0.94f, 0.62f, 1.0f)
                : new Color(0.98f, 0.42f, 0.42f, 1.0f);

            var row = new VisualElement { name = "forge_resource_req_card" };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = 10; row.style.paddingRight = 14;
            row.style.paddingTop = 10; row.style.paddingBottom = 10;
            row.style.marginBottom = 8;
            row.style.backgroundColor = ok
                ? new Color(0.032f, 0.068f, 0.088f, 0.96f)
                : new Color(0.072f, 0.038f, 0.056f, 0.96f);
            SetForgeBorder(row, 1.1f, new Color(accentCol.r, accentCol.g, accentCol.b, 0.36f), 9f);
            row.style.borderLeftWidth = 3.2f;
            row.style.borderLeftColor = accentCol;

            var box = new VisualElement { name = "forge_resource_req_icon_box", pickingMode = PickingMode.Ignore };
            box.style.width = 68; box.style.height = 68;
            box.style.marginRight = 14; box.style.flexShrink = 0;
            box.style.backgroundColor = new Color(0.020f, 0.030f, 0.052f, 1.0f);
            box.style.paddingLeft = 4; box.style.paddingRight = 4;
            box.style.paddingTop = 4; box.style.paddingBottom = 4;
            box.style.overflow = Overflow.Hidden;
            SetForgeBorder(box, 1.4f, new Color(accentCol.r, accentCol.g, accentCol.b, 0.56f), 8f);
            var tex = Resources.Load<Texture2D>(iconPath);
            if (tex != null)
            {
                var img = new Image
                {
                    image = tex,
                    scaleMode = CosmicTheme.IconHasOpaqueBackground(iconPath) ? ScaleMode.ScaleAndCrop : ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                img.style.width = Length.Percent(100); img.style.height = Length.Percent(100);
                box.Add(img);
            }
            row.Add(box);

            var infoCol = new VisualElement { pickingMode = PickingMode.Ignore };
            infoCol.style.flexGrow = 1;
            infoCol.style.minWidth = 0;
            infoCol.style.flexDirection = FlexDirection.Column;
            infoCol.style.justifyContent = Justify.Center;

            var topLine = new VisualElement { pickingMode = PickingMode.Ignore };
            topLine.style.flexDirection = FlexDirection.Row;
            topLine.style.alignItems = Align.Center;
            topLine.style.justifyContent = Justify.SpaceBetween;
            topLine.style.marginBottom = 4;

            var lbl = new Label(name) { pickingMode = PickingMode.Ignore };
            lbl.style.fontSize = 14.5f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = new Color(0.95f, 0.97f, 1.00f);
            lbl.style.flexShrink = 1;
            lbl.style.marginRight = 6;
            ApplyHubFont(lbl, bodyFont);
            topLine.Add(lbl);

            var badge = new Label(ok ? "OK" : $"FALTA {missing:N0}") { pickingMode = PickingMode.Ignore };
            badge.style.fontSize = 9.5f;
            badge.style.unityFontStyleAndWeight = FontStyle.Bold;
            badge.style.letterSpacing = 0.8f;
            badge.style.flexShrink = 0;
            badge.style.color = ok ? new Color(0.72f, 1.00f, 0.84f) : new Color(1.00f, 0.80f, 0.78f);
            badge.style.backgroundColor = ok
                ? new Color(0.06f, 0.26f, 0.18f, 0.94f)
                : new Color(0.32f, 0.08f, 0.10f, 0.94f);
            badge.style.paddingLeft = 7; badge.style.paddingRight = 7;
            badge.style.paddingTop = 2; badge.style.paddingBottom = 2;
            SetForgeBorder(badge, 1f, new Color(accentCol.r, accentCol.g, accentCol.b, 0.52f), 5f);
            ApplyHubFont(badge, bodyFont);
            topLine.Add(badge);
            infoCol.Add(topLine);

            var cnt = new Label($"{have:N0} / {need:N0}") { pickingMode = PickingMode.Ignore };
            cnt.style.fontSize = 16f;
            cnt.style.unityFontStyleAndWeight = FontStyle.Bold;
            cnt.style.letterSpacing = 0.5f;
            cnt.style.color = accentCol;
            cnt.style.marginBottom = 6;
            ApplyHubFont(cnt, bodyFont);
            infoCol.Add(cnt);

            var barTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            barTrack.style.height = 5;
            barTrack.style.width = Length.Percent(100);
            barTrack.style.backgroundColor = new Color(0.08f, 0.12f, 0.20f, 0.96f);
            barTrack.style.borderTopLeftRadius = 3; barTrack.style.borderTopRightRadius = 3;
            barTrack.style.borderBottomLeftRadius = 3; barTrack.style.borderBottomRightRadius = 3;
            barTrack.style.overflow = Overflow.Hidden;

            var barFill = new VisualElement { pickingMode = PickingMode.Ignore };
            barFill.style.height = Length.Percent(100);
            barFill.style.width = Length.Percent(ratio * 100f);
            barFill.style.backgroundColor = accentCol;
            barTrack.Add(barFill);
            infoCol.Add(barTrack);

            row.Add(infoCol);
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

                var feeVal = new Label($"{sel.Preview.SovereignFee:N0} SOB");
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
                        ? $"DESMONTAR 1 UNIDADE  (-{sel.Preview.SovereignFee:N0} SOB)"
                        : $"SOB INSUFICIENTES ({sel.Preview.SovereignFee:N0})"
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
                        text = $"DESMONTAR TODAS (×{batchCount})  →  +{batchMetals}M · +{batchMinerals}Min (-{batchFee:N0} SOB)"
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
        // 3. SUB-ABA DO FERREIRO: SANTUÁRIO AAA DE GEMAS & RUNAS (ENGASTAR + FUSÃO 2→1)
        // =========================================================================
        private readonly struct GemVaultEntry
        {
            public readonly string GemId;
            public readonly GemFamily Family;
            public readonly int Tier;
            public readonly int Quantity;
            public readonly ItemDefinition Def;

            public GemVaultEntry(string gemId, GemFamily family, int tier, int quantity, ItemDefinition def)
            {
                GemId = gemId;
                Family = family;
                Tier = tier;
                Quantity = quantity;
                Def = def;
            }
        }

        private void BuildGemWorkshopSubView(VisualElement root)
        {
            EnsureGemWorkshopStyleSheet();

            var titleFont = CosmicNameStyle.DisplayFont;
            var bodyFont = PartyUiKit.BodyFont;
            var inv = _session?.Inventory;
            var squad = _session?.PlayerSquad;
            if (squad != null && squad.Count > 0)
                _selectedGemUnitIndex = Mathf.Clamp(_selectedGemUnitIndex, 0, squad.Count - 1);
            var unit = (squad != null && squad.Count > 0) ? squad[_selectedGemUnitIndex] : null;

            // Coleta todas as gemas da mochila com quantidade total real (sem duplicatas de pilha)
            var ownedGems = CollectOwnedGemVaultEntries(inv);
            if (ownedGems.Count > 0)
            {
                bool selValid = !string.IsNullOrEmpty(_selectedGemId)
                                && ownedGems.Exists(e => string.Equals(e.GemId, _selectedGemId, StringComparison.OrdinalIgnoreCase));
                if (!selValid)
                    _selectedGemId = ownedGems[0].GemId;
            }
            else
            {
                _selectedGemId = "";
            }

            // Garante que _selectedGemSlot aponte para um equipamento válido do herói (preferindo peça com socket aberto)
            EnsureValidSelectedGemSlot(unit);

            var sanctumRoot = new VisualElement { name = "gem_workshop_root" };
            sanctumRoot.AddToClassList("pd-gw-root");

            // Camada 0: Fundo arquitetônico do Santuário de Lapidação + Véu Obsidiana
            var bgArt = new VisualElement { name = "gem_workshop_backdrop_art", pickingMode = PickingMode.Ignore };
            bgArt.AddToClassList("pd-gw-backdrop-art");
            var sanctumBgTex = Resources.Load<Texture2D>(GemWorkshopSanctumBgPath);
            if (sanctumBgTex != null)
                bgArt.style.backgroundImage = new StyleBackground(sanctumBgTex);
            sanctumRoot.Add(bgArt);

            var bgScrim = new VisualElement { pickingMode = PickingMode.Ignore };
            bgScrim.AddToClassList("pd-gw-backdrop-scrim");
            sanctumRoot.Add(bgScrim);

            // ===== MODAL ÚNICO: UMA moldura procedural com divisões ornamentais internas =====
            sanctumRoot.AddToClassList("pd-gw-unified");
            bool gemMenuLocked = GemVenue == GemWorkbenchVenue.MenuAnywhere && GemWorkbenchAccess.IsMenuLocked();
            sanctumRoot.EnableInClassList("pd-gw--locked", gemMenuLocked);
            sanctumRoot.RegisterCallback<GeometryChangedEvent>(e => GemModalFrameArt.ApplyResponsiveClasses(sanctumRoot, e.newRect.width));

            var frame = new VisualElement { name = "gem_workshop_unified_frame" };
            frame.AddToClassList("pd-gw-frame");
            frame.generateVisualContent += ctx => GemModalFrameArt.PaintFrame(ctx, GemModalFrameArt.LocalRect(frame), _gwArtTime);
            sanctumRoot.Add(frame);

            frame.Add(BuildGemWorkshopTopBar(unit, inv, ownedGems, gemMenuLocked, titleFont, bodyFont));

            var columns = new VisualElement { name = "gem_workshop_columns" };
            columns.AddToClassList("pd-gw-columns");
            var animated = new List<VisualElement> { frame };

            // ---- COLUNA ESQUERDA: GRUPO & EQUIPAMENTOS COM SOCKETS ----
            var leftCol = BuildGemWorkshopPane("gem_workshop_equipment_col", "pd-gw-col-left", new Color(0.38f, 0.90f, 1f, 1f));
            var leftSafe = new VisualElement();
            leftSafe.AddToClassList("pd-gw-pane-safe");
            leftCol.Add(leftSafe);
            BuildGemWorkshopLeftEquipmentColumn(leftSafe, squad, unit, inv, titleFont, bodyFont);
            columns.Add(leftCol);
            columns.Add(BuildGemWorkshopColumnDivider("gem_workshop_divider_left", animated));

            // ---- COLUNA CENTRAL: ALTAR DE LAPIDAÇÃO & FUSÃO 2→1 (OU CÓDICE 6 GEMAS) ----
            var centerCol = BuildGemWorkshopPane("gem_workshop_crucible_col", "pd-gw-col-center", new Color(0.95f, 0.76f, 0.40f, 1f));
            var altarSafe = new VisualElement();
            altarSafe.AddToClassList("pd-gw-pane-safe");
            centerCol.Add(altarSafe);
            BuildGemWorkshopCenterCrucibleColumn(altarSafe, unit, inv, ownedGems, titleFont, bodyFont);
            columns.Add(centerCol);
            columns.Add(BuildGemWorkshopColumnDivider("gem_workshop_divider_right", animated));

            // ---- COLUNA DIREITA: COFRE DE GEMAS & TABELA DE FUSÃO ----
            var rightCol = BuildGemWorkshopPane("gem_workshop_bag_col", "pd-gw-col-right", new Color(0.70f, 0.48f, 1f, 1f));
            var rightSafe = new VisualElement();
            rightSafe.AddToClassList("pd-gw-pane-safe");
            rightCol.Add(rightSafe);
            BuildGemWorkshopRightVaultColumn(rightSafe, inv, ownedGems, titleFont, bodyFont);
            columns.Add(rightCol);

            frame.Add(columns);

            // Shimmer da moldura + pulso dos divisores (~30 fps, para sozinho quando o modal sai do painel)
            _gwArtTicker?.Pause();
            _gwArtTicker = frame.schedule.Execute(() =>
            {
                _gwArtTime += 0.033f;
                for (int i = 0; i < animated.Count; i++) animated[i].MarkDirtyRepaint();
            }).Every(33);

            // Camada de VFX de Fusão Cristalina centrada sobre o Pedestal do Altar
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
                    new Vector2(r.width * 0.52f, r.height * 0.40f),
                    Mathf.Min(r.width, r.height) * 0.24f,
                    t,
                    _forgeFxPalette,
                    _forgeFxKind == ForgeNextGenFxKind.GemFusionSuccess,
                    1.08f);
            };
            sanctumRoot.Add(gemBurst);
            _gemBurstOverlay = gemBurst;

            if (_forgeFxKind == ForgeNextGenFxKind.GemFusionSuccess && !string.IsNullOrEmpty(_forgeFxTitle))
            {
                var gemPlaque = BuildHoloCelebrationPlaque(
                    "GemWorkshopUpgradeHoloPlaque",
                    _forgeFxKicker,
                    _forgeFxTitle,
                    _forgeFxSubtitle,
                    _forgeFxPalette);
                gemPlaque.style.top = 18;
                sanctumRoot.Add(gemPlaque);
                _gemHoloPlaque = gemPlaque;
            }

            root.Add(sanctumRoot);
            ApplyForgeVfxVisualState();
        }

        // =====================================================================
        // MODAL ÚNICO DE GEMAS — peças de layout (moldura, painéis, divisores, barra superior, gate Premium)
        // =====================================================================

        private VisualElement BuildGemWorkshopPane(string name, string colClass, Color accent)
        {
            var pane = new VisualElement { name = name };
            pane.AddToClassList(colClass);
            pane.AddToClassList("pd-gw-pane");
            pane.generateVisualContent += ctx => GemModalFrameArt.PaintPane(ctx, GemModalFrameArt.LocalRect(pane), accent);
            return pane;
        }

        private VisualElement BuildGemWorkshopColumnDivider(string name, List<VisualElement> animated)
        {
            var div = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            div.AddToClassList("pd-gw-col-divider");
            div.generateVisualContent += ctx =>
            {
                GemModalFrameArt.PaintColumnDivider(ctx, GemModalFrameArt.LocalRect(div), _gwArtTime);
            };
            animated?.Add(div);
            return div;
        }

        private VisualElement BuildGemWorkshopTopBar(CombatUnitState unit, InventorySystem inv, List<GemVaultEntry> ownedGems, bool menuLocked, Font titleFont, Font bodyFont)
        {
            var wrap = new VisualElement { name = "gem_workshop_topbar_wrap" };
            wrap.AddToClassList("pd-gw-topbar-wrap");

            var bar = new VisualElement { name = "gem_workshop_topbar" };
            bar.AddToClassList("pd-gw-topbar");

            var titleStack = new VisualElement();
            titleStack.AddToClassList("pd-gw-topbar-titles");
            var kicker = new Label(GemVenue == GemWorkbenchVenue.DwarfWorkshop
                ? "OFICINA DO ANÃO · SALA DE MÁQUINAS · DECK 02"
                : "MENU DO HERÓI · ENGASTE REMOTO");
            kicker.AddToClassList("pd-gw-kicker");
            ApplyHubFont(kicker, bodyFont);
            titleStack.Add(kicker);
            var title = new Label("SANTUÁRIO DAS GEMAS");
            title.AddToClassList("pd-gw-topbar-title");
            ApplyHubFont(title, titleFont);
            titleStack.Add(title);
            bar.Add(titleStack);

            var chips = new VisualElement();
            chips.AddToClassList("pd-gw-topbar-chips");
            int totalGemUnits = 0;
            for (int i = 0; i < ownedGems.Count; i++) totalGemUnits += ownedGems[i].Quantity;
            chips.Add(BuildGemTopChip("gem_workshop_chip_sob", $"{(inv?.Gold ?? 0):N0} SOB", "pd-gw-top-chip--gold", bodyFont));
            chips.Add(BuildGemTopChip("gem_workshop_chip_stardust", $"{(_session?.CrystalDust ?? 0):N0} Pó de Estrela", "pd-gw-top-chip--violet", bodyFont));
            chips.Add(BuildGemTopChip("gem_workshop_chip_gems", $"{totalGemUnits} gema{(totalGemUnits == 1 ? "" : "s")} no Cofre", "pd-gw-top-chip--cyan", bodyFont));

            string accessText;
            string accessClass;
            if (GemVenue == GemWorkbenchVenue.DwarfWorkshop)
            {
                accessText = PlayerEntitlements.IsPremium ? "◆ PREMIUM · ANÃO" : "◆ ANÃO · ACESSO LIVRE";
                accessClass = "pd-gw-top-chip--ok";
            }
            else if (!menuLocked)
            {
                accessText = "◆ PREMIUM · QUALQUER LUGAR";
                accessClass = "pd-gw-top-chip--premium";
            }
            else
            {
                accessText = "◈ SÓ VISUALIZAÇÃO";
                accessClass = "pd-gw-top-chip--locked";
            }
            chips.Add(BuildGemTopChip("gem_workshop_access_badge", accessText, accessClass, bodyFont));
            bar.Add(chips);
            wrap.Add(bar);

            if (menuLocked)
            {
                var lockBox = new VisualElement { name = "gem_workshop_premium_lock" };
                lockBox.AddToClassList("pd-gw-premium-lock");
                var lt = new Label(GemWorkbenchAccess.LockedTitlePt);
                lt.AddToClassList("pd-gw-premium-lock-title");
                ApplyHubFont(lt, bodyFont);
                lockBox.Add(lt);
                var ld = new Label("Contas Premium engastam, removem e fundem gemas de qualquer lugar. " + GemWorkbenchAccess.DwarfHintPt);
                ld.AddToClassList("pd-gw-premium-lock-desc");
                ApplyHubFont(ld, bodyFont);
                lockBox.Add(ld);
                wrap.Add(lockBox);
            }

            var shimmer = new VisualElement { pickingMode = PickingMode.Ignore };
            shimmer.AddToClassList("pd-gw-topbar-rule");
            wrap.Add(shimmer);
            return wrap;
        }

        private static Label BuildGemTopChip(string name, string text, string modClass, Font bodyFont)
        {
            var chip = new Label(text) { name = name };
            chip.AddToClassList("pd-gw-top-chip");
            if (!string.IsNullOrEmpty(modClass)) chip.AddToClassList(modClass);
            ApplyHubFont(chip, bodyFont);
            return chip;
        }

        /// <summary>Regra Premium do engaste: no Anão é livre; pelo menu, só Premium. Mostra o motivo quando bloqueia.</summary>
        private bool PassGemWorkbenchGate(GemWorkbenchOperation op)
        {
            var d = GemWorkbenchAccess.Check(GemVenue, op);
            if (d.Allowed) return true;
            _feedback?.ShowToast(d.MessagePt, CombatFeedbackStyle.NormalDamage, 3.2f);
            return false;
        }

        private static readonly List<string> s_gemFamilyFilterChoices = new List<string>
        {
            "TODAS AS FAMÍLIAS", "RUBI", "SAFIRA", "ESMERALDA", "DIAMANTE", "AMETISTA", "OPALA",
        };

        private static int GemFamilyFilterToChoice(int family)
        {
            switch (family)
            {
                case (int)GemFamily.Rubi: return 1;
                case (int)GemFamily.Safira: return 2;
                case (int)GemFamily.Esmeralda: return 3;
                case (int)GemFamily.Diamante: return 4;
                case (int)GemFamily.Ametista: return 5;
                case (int)GemFamily.Opala: return 6;
                default: return 0;
            }
        }

        private static int GemChoiceToFamilyFilter(int choice)
        {
            switch (choice)
            {
                case 1: return (int)GemFamily.Rubi;
                case 2: return (int)GemFamily.Safira;
                case 3: return (int)GemFamily.Esmeralda;
                case 4: return (int)GemFamily.Diamante;
                case 5: return (int)GemFamily.Ametista;
                case 6: return (int)GemFamily.Opala;
                default: return -1;
            }
        }

        private static List<GemVaultEntry> CollectOwnedGemVaultEntries(InventorySystem inv)
        {
            var list = new List<GemVaultEntry>();
            if (inv?.Stacks == null) return list;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < inv.Stacks.Count; i++)
            {
                var st = inv.Stacks[i];
                if (st == null || st.Quantity <= 0 || !GemSocketManager.TryParseGemId(st.ItemId, out var family, out int tier))
                    continue;
                if (!seen.Add(st.ItemId)) continue;
                int totalQty = inv.GetCount(st.ItemId);
                if (totalQty <= 0) continue;
                list.Add(new GemVaultEntry(st.ItemId, family, tier, totalQty, ItemCatalog.Get(st.ItemId)));
            }

            list.Sort((a, b) =>
            {
                int tierCmp = b.Tier.CompareTo(a.Tier);
                if (tierCmp != 0) return tierCmp;
                int famCmp = ((int)a.Family).CompareTo((int)b.Family);
                if (famCmp != 0) return famCmp;
                return string.Compare(a.GemId, b.GemId, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        private void EnsureValidSelectedGemSlot(CombatUnitState unit)
        {
            if (unit == null) return;
            string currentEq = EquipmentManager.GetEquippedItemId(unit, _selectedGemSlot);
            if (!string.IsNullOrEmpty(currentEq) && GemSocketManager.GetMaxPossibleSlotCount(unit, _selectedGemSlot) > 0)
            {
                int unlockedCur = GemSocketManager.GetUnlockedSlotCount(unit, _selectedGemSlot);
                _selectedGemSocketIndex = unlockedCur > 0 ? Mathf.Clamp(_selectedGemSocketIndex, 0, unlockedCur - 1) : 0;
                return;
            }

            EquipmentSlot fallback = EquipmentSlot.None;
            for (int i = 0; i < GemSocketRules.SocketableSlots.Length; i++)
            {
                var sl = GemSocketRules.SocketableSlots[i];
                if (string.IsNullOrEmpty(EquipmentManager.GetEquippedItemId(unit, sl))) continue;
                if (fallback == EquipmentSlot.None) fallback = sl;
                if (GemSocketManager.GetUnlockedSlotCount(unit, sl) > 0)
                {
                    _selectedGemSlot = sl;
                    _selectedGemSocketIndex = FindFirstPreferredSocketIndex(unit, sl);
                    return;
                }
            }

            if (fallback != EquipmentSlot.None)
            {
                _selectedGemSlot = fallback;
                _selectedGemSocketIndex = 0;
            }
        }

        private static int FindFirstPreferredSocketIndex(CombatUnitState unit, EquipmentSlot slot)
        {
            int unlocked = GemSocketManager.GetUnlockedSlotCount(unit, slot);
            for (int i = 0; i < unlocked; i++)
            {
                if (string.IsNullOrEmpty(GemSocketManager.GetSocketedGemId(unit, slot, i)))
                    return i;
            }
            return 0;
        }

        private void BuildGemWorkshopLeftEquipmentColumn(
            VisualElement safe,
            List<CombatUnitState> squad,
            CombatUnitState unit,
            InventorySystem inv,
            Font titleFont,
            Font bodyFont)
        {
            var bonusTotals = unit != null ? GemSocketRules.AggregateActiveGemBonuses(unit) : new GemBonusTotals();
            string activeBadge = bonusTotals.Count == 1 ? "1 GEMA ATIVA" : $"{bonusTotals.Count} GEMAS ATIVAS";
            safe.Add(BuildGemWorkshopColumnHeader("EQUIPAMENTOS DO GRUPO", "ENGASTE & RUNAS", activeBadge, centered: false, titleFont, bodyFont));
            safe.Add(BuildGemWorkshopDivider());

            // Seletor de Herói: retrato do herói ativo + dropdown com o grupo inteiro (sem pílulas cortadas)
            if (squad != null && squad.Count > 0)
            {
                var heroBar = new VisualElement { name = "gem_workshop_hero_bar" };
                heroBar.AddToClassList("pd-gw-hero-bar");
                heroBar.AddToClassList("pd-gw-hero-bar--dropdown");

                var avatarBox = new VisualElement { pickingMode = PickingMode.Ignore };
                avatarBox.AddToClassList("pd-gw-hero-avatar-box");
                var pTex = unit != null ? ResolveGemWorkshopHeroPortrait(unit) : null;
                if (pTex != null)
                {
                    var pImg = new Image { image = pTex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                    pImg.AddToClassList("pd-gw-hero-avatar-img");
                    avatarBox.Add(pImg);
                }
                heroBar.Add(avatarBox);

                var heroChoices = new List<string>();
                var heroIndexMap = new List<int>();
                int selChoice = 0;
                for (int i = 0; i < squad.Count; i++)
                {
                    var hero = squad[i];
                    if (hero == null) continue;
                    int heroGemCount = GemSocketRules.AggregateActiveGemBonuses(hero).Count;
                    if (i == _selectedGemUnitIndex) selChoice = heroChoices.Count;
                    heroChoices.Add($"{hero.Name ?? "Herói"}  ·  Nv.{hero.Level}  ·  {heroGemCount} gema{(heroGemCount == 1 ? "" : "s")}");
                    heroIndexMap.Add(i);
                }
                var heroDrop = new DropdownField(heroChoices, selChoice) { name = "gem_workshop_hero_dropdown" };
                heroDrop.AddToClassList("pd-gw-dropdown");
                heroDrop.AddToClassList("pd-gw-hero-dropdown");
                ApplyHubFont(heroDrop, bodyFont);
                heroDrop.RegisterValueChangedCallback(evt =>
                {
                    int ci = heroChoices.IndexOf(evt.newValue);
                    if (ci < 0 || ci >= heroIndexMap.Count || heroIndexMap[ci] == _selectedGemUnitIndex) return;
                    _selectedGemUnitIndex = heroIndexMap[ci];
                    _selectedGemSocketIndex = 0;
                    RebuildView();
                });
                heroBar.Add(heroDrop);
                safe.Add(heroBar);
            }

            // Telemetria de Bônus Totais de Gemas do Herói Selecionado
            var bonusStrip = new VisualElement();
            bonusStrip.AddToClassList("pd-gw-bonus-strip");
            var bTitle = new Label($"✦ BÔNUS ATIVO DE GEMAS — {(unit?.Name ?? "HERÓI").ToUpperInvariant()}");
            bTitle.AddToClassList("pd-gw-bonus-strip-title");
            ApplyHubFont(bTitle, bodyFont);
            bonusStrip.Add(bTitle);

            var bVals = new Label(BuildGemWorkshopBonusSummaryText(bonusTotals));
            bVals.AddToClassList("pd-gw-bonus-strip-values");
            ApplyHubFont(bVals, bodyFont);
            bonusStrip.Add(bVals);
            safe.Add(bonusStrip);

            // Lista Rolável de Equipamentos com Miniaturas 54x54 e Sockets de Alto Contraste
            var slotScroll = new ScrollView(ScrollViewMode.Vertical);
            slotScroll.AddToClassList("pd-gw-scroll");
            var runeTex = Resources.Load<Texture2D>("Textures/UI/panels/icon_rune_socket_slot");

            if (unit != null)
            {
                var equippedEntries = new List<(EquipmentSlot Slot, string ItemId, int Unlocked, int MaxSockets)>();
                for (int i = 0; i < GemSocketRules.SocketableSlots.Length; i++)
                {
                    var sl = GemSocketRules.SocketableSlots[i];
                    string eqId = EquipmentManager.GetEquippedItemId(unit, sl);
                    if (string.IsNullOrEmpty(eqId)) continue;
                    equippedEntries.Add((sl, eqId, GemSocketManager.GetUnlockedSlotCount(unit, sl), GemSocketManager.GetMaxPossibleSlotCount(unit, sl)));
                }

                // Peças com sockets despertos vêm primeiro, mantendo ordem natural dos slots
                equippedEntries.Sort((a, b) =>
                {
                    bool aHas = a.Unlocked > 0;
                    bool bHas = b.Unlocked > 0;
                    if (aHas != bHas) return bHas.CompareTo(aHas);
                    return 0;
                });

                foreach (var entry in equippedEntries)
                {
                    slotScroll.Add(BuildGemWorkshopEquipmentCard(unit, entry.Slot, entry.ItemId, inv, runeTex, bodyFont));
                }

                // Folga inferior para o dock minimizado do chat nunca cobrir o último equipamento
                var bottomSpacer = new VisualElement { pickingMode = PickingMode.Ignore };
                bottomSpacer.style.height = 28;
                slotScroll.Add(bottomSpacer);
            }

            safe.Add(slotScroll);
        }

        private VisualElement BuildGemWorkshopEquipmentCard(
            CombatUnitState unit,
            EquipmentSlot slot,
            string eqId,
            InventorySystem inv,
            Texture2D runeTex,
            Font bodyFont)
        {
            var eqDef = ItemCatalog.Get(eqId);
            var socketViews = GemSocketRules.GetSocketViews(unit, slot);
            int unlocked = GemSocketManager.GetUnlockedSlotCount(unit, slot);
            int filledCount = GemSocketManager.CountSocketedGems(unit, slot);
            bool isSelected = slot == _selectedGemSlot;

            var card = new VisualElement();
            card.AddToClassList("pd-gw-equip-card");
            if (isSelected) card.AddToClassList("pd-gw-equip-card--selected");
            if (unlocked <= 0) card.AddToClassList("pd-gw-equip-card--locked");

            // Cabeçalho da Peça (Miniatura 54x54 + Nome + Slot + Contador de Sockets)
            var topRow = new VisualElement();
            topRow.AddToClassList("pd-gw-equip-top");
            topRow.RegisterCallback<ClickEvent>(_ =>
            {
                _selectedGemSlot = slot;
                _selectedGemSocketIndex = FindFirstPreferredSocketIndex(unit, slot);
                RebuildView();
            });

            var iconFrame = new VisualElement { pickingMode = PickingMode.Ignore };
            iconFrame.AddToClassList("pd-gw-equip-icon-frame");
            if (eqDef != null)
            {
                Color tierCol = GetGemTierAccentColor((int)eqDef.RarityTier);
                iconFrame.style.borderTopColor = tierCol;
                iconFrame.style.borderBottomColor = tierCol;
                iconFrame.style.borderLeftColor = tierCol;
                iconFrame.style.borderRightColor = tierCol;
            }
            var eqTex = SplitCharacterModalPanel.ResolveItemIconTexture(eqId);
            if (eqTex != null)
            {
                var eqImg = new Image { image = eqTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                eqImg.AddToClassList("pd-gw-equip-icon-img");
                iconFrame.Add(eqImg);
            }
            topRow.Add(iconFrame);

            var infoCol = new VisualElement { pickingMode = PickingMode.Ignore };
            infoCol.AddToClassList("pd-gw-equip-info");

            var nameLbl = new Label(eqDef?.Name ?? eqId) { pickingMode = PickingMode.Ignore };
            nameLbl.AddToClassList("pd-gw-equip-name");
            ApplyHubFont(nameLbl, bodyFont);
            infoCol.Add(nameLbl);

            var metaRow = new VisualElement { pickingMode = PickingMode.Ignore };
            metaRow.AddToClassList("pd-gw-equip-meta-row");

            var slotTag = new Label(GetEquipmentSlotShortLabel(slot)) { pickingMode = PickingMode.Ignore };
            slotTag.AddToClassList("pd-gw-slot-tag");
            ApplyHubFont(slotTag, bodyFont);
            metaRow.Add(slotTag);

            var sockTag = new Label(unlocked > 0 ? $"{filledCount}/{unlocked} SOCKETS" : "SEM SOCKETS") { pickingMode = PickingMode.Ignore };
            sockTag.AddToClassList("pd-gw-socket-count-tag");
            if (unlocked <= 0) sockTag.AddToClassList("pd-gw-socket-count-tag--none");
            ApplyHubFont(sockTag, bodyFont);
            metaRow.Add(sockTag);

            infoCol.Add(metaRow);
            topRow.Add(infoCol);
            card.Add(topRow);

            // Linha de Sockets Interativos (Alto Contraste + Ícones Reais das Gemas)
            var socketsRow = new VisualElement();
            socketsRow.AddToClassList("pd-gw-sockets-row");

            if (socketViews.Count == 0)
            {
                var lockedChip = new Label("Sem sockets de gema despertos nesta peça.");
                lockedChip.AddToClassList("pd-gw-socket-locked-chip");
                ApplyHubFont(lockedChip, bodyFont);
                socketsRow.Add(lockedChip);
            }
            else
            {
                bool hasSelectedBagGem = !string.IsNullOrEmpty(_selectedGemId) && inv != null && inv.GetCount(_selectedGemId) > 0;
                for (int i = 0; i < socketViews.Count; i++)
                {
                    var sv = socketViews[i];
                    if (!sv.Unlocked)
                    {
                        string lockTxt = sv.UnlockLevel > 0 ? $"Socket {sv.DisplayNumber} · Nv.{sv.UnlockLevel}" : $"Socket {sv.DisplayNumber} · Bloqueado";
                        var lockChip = new Label(lockTxt);
                        lockChip.AddToClassList("pd-gw-socket-locked-chip");
                        ApplyHubFont(lockChip, bodyFont);
                        socketsRow.Add(lockChip);
                        continue;
                    }

                    int capSock = sv.Index;
                    var capSlot = slot;
                    string sockGemId = sv.GemItemId;
                    bool hasGem = !string.IsNullOrEmpty(sockGemId);

                    var sockBtn = new Button(() =>
                    {
                        _selectedGemSlot = capSlot;
                        _selectedGemSocketIndex = capSock;
                        if (hasGem)
                        {
                            if (!PassGemWorkbenchGate(GemWorkbenchOperation.Unsocket)) { RebuildView(); return; }
                            bool ok = GemSocketManager.UnsocketGem(unit, capSlot, capSock, inv, out string msg);
                            if (ok)
                            {
                                GemWorkbenchAccess.RecordMutation(GemVenue);
                                _selectedGemId = sockGemId;
                                _gemAltarShowCodex = false;
                                OnForgeActionPerformed?.Invoke(false);
                            }
                            _feedback?.ShowToast(msg, ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.0f);
                        }
                        else if (!string.IsNullOrEmpty(_selectedGemId) && inv != null && inv.GetCount(_selectedGemId) > 0)
                        {
                            if (!PassGemWorkbenchGate(GemWorkbenchOperation.Socket)) { RebuildView(); return; }
                            bool ok = GemSocketManager.SocketGem(unit, capSlot, capSock, _selectedGemId, inv, out string msg);
                            if (ok) GemWorkbenchAccess.RecordMutation(GemVenue);
                            _feedback?.ShowToast(msg, ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.2f);
                            if (ok) OnForgeActionPerformed?.Invoke(true);
                        }
                        else
                        {
                            _feedback?.ShowToast("Selecione uma gema no Cofre à direita para engastar neste socket.", CombatFeedbackStyle.NormalDamage, 1.9f);
                        }
                        RebuildView();
                    })
                    {
                        name = $"gem_socket_btn_{slot}_{sv.Index}"
                    };

                    sockBtn.AddToClassList("pd-gw-socket-btn");
                    if (hasGem)
                    {
                        sockBtn.AddToClassList("pd-gw-socket-btn--filled");
                        if (GemSocketManager.TryParseGemId(sockGemId, out var gFam, out _))
                        {
                            Color famCol = GetGemFamilyAccentColor(gFam);
                            sockBtn.style.borderLeftWidth = 3f;
                            sockBtn.style.borderLeftColor = famCol;
                        }
                    }
                    else
                    {
                        sockBtn.AddToClassList(hasSelectedBagGem ? "pd-gw-socket-btn--ready" : "pd-gw-socket-btn--empty");
                    }

                    var gTex = hasGem ? SplitCharacterModalPanel.ResolveItemIconTexture(sockGemId) : runeTex;
                    if (gTex != null)
                    {
                        var gImg = new Image { image = gTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                        gImg.AddToClassList("pd-gw-socket-icon");
                        sockBtn.Add(gImg);
                    }

                    string labelTxt = hasGem
                        ? (ItemCatalog.Get(sockGemId)?.Name ?? sockGemId)
                        : (hasSelectedBagGem ? $"Socket {sv.DisplayNumber} · + ENGASTAR" : $"Socket {sv.DisplayNumber} · Livre");

                    var sLbl = new Label(labelTxt) { pickingMode = PickingMode.Ignore };
                    sLbl.AddToClassList("pd-gw-socket-text");
                    if (!hasGem) sLbl.AddToClassList("pd-gw-socket-text--empty");
                    // Cor explícita de alto contraste (impede texto escuro sobre fundo escuro)
                    sLbl.style.color = hasGem ? new Color(1.00f, 0.965f, 0.870f, 1f) : new Color(0.76f, 0.94f, 1.00f, 1f);
                    ApplyHubFont(sLbl, bodyFont);
                    sockBtn.Add(sLbl);

                    if (hasGem)
                    {
                        var rmChip = new Label("✕ REMOVER") { pickingMode = PickingMode.Ignore };
                        rmChip.AddToClassList("pd-gw-socket-remove-chip");
                        ApplyHubFont(rmChip, bodyFont);
                        sockBtn.Add(rmChip);
                    }

                    socketsRow.Add(sockBtn);
                }
            }

            card.Add(socketsRow);
            return card;
        }

        private void BuildGemWorkshopCenterCrucibleColumn(
            VisualElement altarSafe,
            CombatUnitState unit,
            InventorySystem inv,
            List<GemVaultEntry> ownedGems,
            Font titleFont,
            Font bodyFont)
        {
            bool hasOwnedSelected = ownedGems.Count > 0 && !string.IsNullOrEmpty(_selectedGemId);
            bool showCodex = !hasOwnedSelected || _gemAltarShowCodex;

            altarSafe.Add(BuildGemWorkshopColumnHeader(
                showCodex ? "ENCICLOPÉDIA DE LAPIDAÇÃO" : "ALTAR DE LAPIDAÇÃO & FUSÃO",
                showCodex ? "CÓDICE DAS GEMAS" : "CRISOL DAS GEMAS",
                countChip: null,
                centered: true,
                titleFont,
                bodyFont));
            altarSafe.Add(BuildGemWorkshopDivider());

            // Alternador rápido Altar <-> Códice quando o jogador possui gemas no cofre
            if (hasOwnedSelected)
            {
                var modeBar = new VisualElement();
                modeBar.AddToClassList("pd-gw-altar-mode-bar");

                var altarModeBtn = new Button(() => { _gemAltarShowCodex = false; RebuildView(); }) { text = "◈ CRISOL & FUSÃO 2→1" };
                altarModeBtn.AddToClassList("pd-gw-mode-btn");
                if (!showCodex) altarModeBtn.AddToClassList("pd-gw-mode-btn--active");
                ApplyHubFont(altarModeBtn, bodyFont);
                modeBar.Add(altarModeBtn);

                var codexModeBtn = new Button(() => { _gemAltarShowCodex = true; RebuildView(); }) { text = "✦ CÓDICE (6 FAMÍLIAS)" };
                codexModeBtn.AddToClassList("pd-gw-mode-btn");
                if (showCodex) codexModeBtn.AddToClassList("pd-gw-mode-btn--active");
                ApplyHubFont(codexModeBtn, bodyFont);
                modeBar.Add(codexModeBtn);

                altarSafe.Add(modeBar);
            }

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("pd-gw-altar-scroll");

            if (showCodex)
            {
                BuildGemWorkshopCodexView(scroll, titleFont, bodyFont);
                altarSafe.Add(scroll);
                return;
            }

            // ---- MODO ATIVO DO CRISOL: VITRINE DA GEMA + ENGASTE RÁPIDO + FUSÃO 2 → 1 ----
            var selEntry = ownedGems.Find(e => string.Equals(e.GemId, _selectedGemId, StringComparison.OrdinalIgnoreCase));
            var def = selEntry.Def ?? ItemCatalog.Get(_selectedGemId);
            GemSocketManager.TryParseGemId(_selectedGemId, out var family, out int tier);
            Color famColor = GetGemFamilyAccentColor(family);
            var pedestalTex = Resources.Load<Texture2D>(GemWorkshopPedestalFramePath);
            var ctaArtTex = Resources.Load<Texture2D>(GemWorkshopCtaArtPath);

            // 1. Pedestal Celestial + Nome + Badges + Atributos
            var stage = new VisualElement();
            stage.AddToClassList("pd-gw-pedestal-stage");

            var pedWrap = new VisualElement();
            pedWrap.AddToClassList("pd-gw-pedestal-wrap");

            var aura = new VisualElement { pickingMode = PickingMode.Ignore };
            aura.AddToClassList("pd-gw-pedestal-aura");
            aura.style.backgroundColor = new Color(famColor.r, famColor.g, famColor.b, 0.22f);
            aura.style.borderTopColor = new Color(famColor.r, famColor.g, famColor.b, 0.56f);
            aura.style.borderBottomColor = new Color(famColor.r, famColor.g, famColor.b, 0.56f);
            aura.style.borderLeftColor = new Color(famColor.r, famColor.g, famColor.b, 0.56f);
            aura.style.borderRightColor = new Color(famColor.r, famColor.g, famColor.b, 0.56f);
            pedWrap.Add(aura);

            var gemTex = SplitCharacterModalPanel.ResolveItemIconTexture(_selectedGemId);
            if (gemTex != null)
            {
                var gemImg = new Image { image = gemTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                gemImg.AddToClassList("pd-gw-pedestal-gem");
                pedWrap.Add(gemImg);
            }

            var pedFrame = new VisualElement { pickingMode = PickingMode.Ignore };
            pedFrame.AddToClassList("pd-gw-pedestal-frame");
            if (pedestalTex != null)
                pedFrame.style.backgroundImage = new StyleBackground(pedestalTex);
            pedWrap.Add(pedFrame);
            stage.Add(pedWrap);

            var focalName = new Label(def?.Name ?? _selectedGemId);
            focalName.AddToClassList("pd-gw-focal-name");
            ApplyHubFont(focalName, titleFont);
            stage.Add(focalName);

            var chipsRow = new VisualElement();
            chipsRow.AddToClassList("pd-gw-focal-chips");

            var tierChip = new Label($"TIER {tier} · {GetGemRarityLabel(tier)}");
            tierChip.AddToClassList("pd-gw-tier-chip");
            tierChip.style.borderTopColor = famColor; tierChip.style.borderBottomColor = famColor;
            tierChip.style.borderLeftColor = famColor; tierChip.style.borderRightColor = famColor;
            ApplyHubFont(tierChip, bodyFont);
            chipsRow.Add(tierChip);

            var qtyChip = new Label($"NA MOCHILA: ×{selEntry.Quantity}");
            qtyChip.AddToClassList("pd-gw-qty-chip");
            ApplyHubFont(qtyChip, bodyFont);
            chipsRow.Add(qtyChip);
            stage.Add(chipsRow);

            var statPills = new VisualElement();
            statPills.AddToClassList("pd-gw-stat-pills");
            foreach (string token in SplitGemBonusTokens(def))
            {
                var p = new Label(token);
                p.AddToClassList("pd-gw-stat-pill");
                ApplyHubFont(p, bodyFont);
                statPills.Add(p);
            }
            stage.Add(statPills);
            scroll.Add(stage);

            // 2. Cartão de Engaste Direto no Equipamento Selecionado + Prévia Real de Atributos
            if (unit != null)
            {
                string targetEqId = EquipmentManager.GetEquippedItemId(unit, _selectedGemSlot);
                var targetEqDef = !string.IsNullOrEmpty(targetEqId) ? ItemCatalog.Get(targetEqId) : null;
                int targetUnlocked = GemSocketManager.GetUnlockedSlotCount(unit, _selectedGemSlot);
                int targetSocketIdx = targetUnlocked > 0 ? Mathf.Clamp(_selectedGemSocketIndex, 0, targetUnlocked - 1) : 0;

                var sockBox = new VisualElement();
                sockBox.AddToClassList("pd-gw-altar-box");

                var sockHdr = new Label("◈ ENGASTE DIRETO NO EQUIPAMENTO");
                sockHdr.AddToClassList("pd-gw-altar-box-title");
                ApplyHubFont(sockHdr, bodyFont);
                sockBox.Add(sockHdr);

                if (targetEqDef != null && targetUnlocked > 0)
                {
                    string existingInTarget = GemSocketManager.GetSocketedGemId(unit, _selectedGemSlot, targetSocketIdx);
                    bool willReplace = !string.IsNullOrEmpty(existingInTarget);
                    bool sameAlready = willReplace && string.Equals(existingInTarget, _selectedGemId, StringComparison.OrdinalIgnoreCase);

                    var tgtRow = new VisualElement();
                    tgtRow.AddToClassList("pd-gw-altar-target-row");
                    var tgtLbl = new Label($"Alvo: {unit.Name} · {targetEqDef.Name} (Socket {targetSocketIdx + 1})");
                    tgtLbl.AddToClassList("pd-gw-altar-target-label");
                    ApplyHubFont(tgtLbl, bodyFont);
                    tgtRow.Add(tgtLbl);
                    sockBox.Add(tgtRow);

                    var deltas = GemSocketRules.PreviewChange(unit, _selectedGemSlot, targetSocketIdx, _selectedGemId);
                    var deltaRow = new VisualElement();
                    deltaRow.AddToClassList("pd-gw-delta-row");
                    int shownDeltas = 0;
                    for (int i = 0; i < deltas.Count; i++)
                    {
                        var dl = deltas[i];
                        if (!dl.HasChange) continue;
                        string sign = dl.Delta > 0f ? "+" : "";
                        string valStr = dl.IsPercent ? $"{sign}{dl.Delta:0.#}%" : $"{sign}{Mathf.RoundToInt(dl.Delta)}";
                        var dPill = new Label($"{dl.Label} {valStr}");
                        dPill.AddToClassList("pd-gw-delta-pill");
                        if (dl.Delta < 0f)
                        {
                            dPill.style.backgroundColor = new Color(0.28f, 0.10f, 0.12f, 0.95f);
                            dPill.style.borderTopColor = new Color(1f, 0.45f, 0.42f, 0.72f);
                            dPill.style.borderBottomColor = new Color(1f, 0.45f, 0.42f, 0.72f);
                            dPill.style.borderLeftColor = new Color(1f, 0.45f, 0.42f, 0.72f);
                            dPill.style.borderRightColor = new Color(1f, 0.45f, 0.42f, 0.72f);
                            dPill.style.color = new Color(1f, 0.76f, 0.74f, 1f);
                        }
                        ApplyHubFont(dPill, bodyFont);
                        deltaRow.Add(dPill);
                        shownDeltas++;
                    }
                    if (shownDeltas > 0) sockBox.Add(deltaRow);

                    string capGem = _selectedGemId;
                    var capSlot = _selectedGemSlot;
                    int capIdx = targetSocketIdx;
                    var quickSocketBtn = new Button(() =>
                    {
                        if (!PassGemWorkbenchGate(GemWorkbenchOperation.Socket)) return;
                        bool ok = GemSocketManager.SocketGem(unit, capSlot, capIdx, capGem, inv, out string msg);
                        if (ok) GemWorkbenchAccess.RecordMutation(GemVenue);
                        _feedback?.ShowToast(msg, ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.2f);
                        if (ok) OnForgeActionPerformed?.Invoke(true);
                        RebuildView();
                    })
                    {
                        name = "btn_gem_quick_socket_cta",
                        text = sameAlready
                            ? "GEMA IDÊNTICA JÁ ENGASTADA NESTE SOCKET"
                            : (willReplace ? $"◈ SUBSTITUIR NO SOCKET {targetSocketIdx + 1}" : $"◈ ENGASTAR NO SOCKET {targetSocketIdx + 1}")
                    };
                    quickSocketBtn.AddToClassList("pd-gw-action-btn");
                    if (sameAlready) quickSocketBtn.AddToClassList("pd-gw-action-btn--disabled");
                    ApplyHubFont(quickSocketBtn, bodyFont);
                    sockBox.Add(quickSocketBtn);
                }
                else
                {
                    var hintLbl = new Label("Selecione à esquerda uma peça equipada com socket desperto para engastar esta gema.");
                    hintLbl.AddToClassList("pd-gw-altar-target-label");
                    ApplyHubFont(hintLbl, bodyFont);
                    sockBox.Add(hintLbl);
                }

                scroll.Add(sockBox);
            }

            // 3. Crisol de Fusão Cristalina 2 → 1 (Soberanos OU Pó de Estrela)
            var fusionBox = new VisualElement();
            fusionBox.AddToClassList("pd-gw-altar-box");
            fusionBox.AddToClassList("pd-gw-altar-box--fusion");

            var fHdr = new Label("✦ CRISOL DE FUSÃO CRISTALINA (2 → 1)");
            fHdr.AddToClassList("pd-gw-altar-box-title");
            fHdr.AddToClassList("pd-gw-altar-box-title--violet");
            ApplyHubFont(fHdr, bodyFont);
            fusionBox.Add(fHdr);

            if (tier >= GemSocketCatalog.TierCount)
            {
                var apexLbl = new Label("✦ ÁPICE CÓSMICO ATINGIDO — TIER 6 (CÓSMICA DE ANU) MÁXIMO ✦");
                apexLbl.AddToClassList("pd-gw-fusion-rule-note");
                apexLbl.style.color = new Color(1.00f, 0.90f, 0.54f, 1f);
                apexLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                ApplyHubFont(apexLbl, bodyFont);
                fusionBox.Add(apexLbl);
            }
            else
            {
                string nextGemId = GemSocketCatalog.BuildGemId(family, tier + 1);
                var nextDef = ItemCatalog.Get(nextGemId);
                int sobCost = GemSocketManager.GetFusionSovereignCost(tier);
                int dustCost = GemSocketManager.GetFusionDustCost(tier);
                int chancePct = GemSocketManager.GetFusionSuccessChancePercent(tier);
                bool hasTwo = selEntry.Quantity >= GemSocketManager.FusionRequiredCount;
                bool hasSob = (inv?.Gold ?? 0) >= sobCost;
                bool hasDust = (_session?.CrystalDust ?? 0) >= dustCost;

                // Diagrama Visual [2x T(N)] ▸ [1x T(N+1)]
                var diagram = new VisualElement();
                diagram.AddToClassList("pd-gw-fusion-diagram");

                diagram.Add(BuildGemFusionDiagramNode(
                    _selectedGemId,
                    $"×{selEntry.Quantity}/2",
                    $"2× Tier {tier}",
                    isResult: false,
                    bodyFont));

                var arrow = new Label("▸") { pickingMode = PickingMode.Ignore };
                arrow.AddToClassList("pd-gw-fusion-arrow");
                diagram.Add(arrow);

                diagram.Add(BuildGemFusionDiagramNode(
                    nextGemId,
                    $"T{tier + 1}",
                    nextDef != null ? GemSocketManager.BuildGemShortBonusText(nextDef) : $"Tier {tier + 1}",
                    isResult: true,
                    bodyFont));

                fusionBox.Add(diagram);

                // Barra de Probabilidade Real
                Color chanceCol = GetGemFusionChanceColor(chancePct);
                var chanceRow = new VisualElement();
                chanceRow.AddToClassList("pd-gw-chance-row");
                var cLbl = new Label($"PROBABILIDADE REAL (T{tier} → T{tier + 1})");
                cLbl.AddToClassList("pd-gw-chance-label");
                ApplyHubFont(cLbl, bodyFont);
                var cVal = new Label($"{chancePct}%");
                cVal.AddToClassList("pd-gw-chance-value");
                cVal.style.color = chanceCol;
                ApplyHubFont(cVal, bodyFont);
                chanceRow.Add(cLbl);
                chanceRow.Add(cVal);
                fusionBox.Add(chanceRow);

                var track = new VisualElement();
                track.AddToClassList("pd-gw-chance-track");
                var fill = new VisualElement();
                fill.AddToClassList("pd-gw-chance-fill");
                fill.style.width = Length.Percent(chancePct);
                fill.style.backgroundColor = chanceCol;
                track.Add(fill);
                fusionBox.Add(track);

                var ruleNote = new Label("Regra da Bigorna: em falha preserva 1 gema e consome 1 gema + taxa.");
                ruleNote.AddToClassList("pd-gw-fusion-rule-note");
                ApplyHubFont(ruleNote, bodyFont);
                fusionBox.Add(ruleNote);

                // Botão Primário Esculpido: Fundir com Soberanos
                string capSourceId = _selectedGemId;
                int capTier = tier;
                var fuseSobBtn = new Button(() => ExecuteGemWorkshopFusion(capSourceId, capTier, useCrystalDust: false, inv))
                {
                    name = "btn_gem_fuse_cta"
                };
                fuseSobBtn.AddToClassList("pd-gw-cta-sculpted");
                if (!hasTwo || !hasSob) fuseSobBtn.AddToClassList("pd-gw-cta-sculpted--locked");
                fuseSobBtn.style.backgroundColor = Color.clear;
                fuseSobBtn.style.borderTopWidth = 0; fuseSobBtn.style.borderBottomWidth = 0;
                fuseSobBtn.style.borderLeftWidth = 0; fuseSobBtn.style.borderRightWidth = 0;
                if (ctaArtTex != null)
                    fuseSobBtn.style.backgroundImage = new StyleBackground(ctaArtTex);

                var ctaTitle = new Label($"✦ FUNDIR 2 → 1  ·  {sobCost:N0} SOB") { pickingMode = PickingMode.Ignore };
                ctaTitle.AddToClassList("pd-gw-cta-title");
                ApplyHubFont(ctaTitle, bodyFont);
                fuseSobBtn.Add(ctaTitle);

                string subReason = !hasTwo
                    ? $"PRECISA DE 2× GEMAS IGUAIS (ATUAL: {selEntry.Quantity})"
                    : (!hasSob ? $"SOB INSUFICIENTE ({(inv?.Gold ?? 0):N0} / {sobCost:N0})" : $"CHANCE {chancePct}% · RESULTA EM TIER {tier + 1}");
                var ctaSub = new Label(subReason) { pickingMode = PickingMode.Ignore };
                ctaSub.AddToClassList("pd-gw-cta-sub");
                ApplyHubFont(ctaSub, bodyFont);
                fuseSobBtn.Add(ctaSub);
                fusionBox.Add(fuseSobBtn);

                // Botão Alternativo: Fundir com Pó de Estrela (lógica oficial do GemSocketManager!)
                var fuseDustBtn = new Button(() => ExecuteGemWorkshopFusion(capSourceId, capTier, useCrystalDust: true, inv))
                {
                    name = "btn_gem_fuse_dust_cta",
                    text = $"◈ FUNDIR COM {dustCost:N0} PÓ DE ESTRELA  ({chancePct}%)"
                };
                fuseDustBtn.AddToClassList("pd-gw-action-btn");
                fuseDustBtn.AddToClassList("pd-gw-action-btn--dust");
                if (!hasTwo || !hasDust) fuseDustBtn.AddToClassList("pd-gw-action-btn--disabled");
                ApplyHubFont(fuseDustBtn, bodyFont);
                fusionBox.Add(fuseDustBtn);
            }

            scroll.Add(fusionBox);
            altarSafe.Add(scroll);
        }

        private void BuildGemWorkshopCodexView(VisualElement container, Font titleFont, Font bodyFont)
        {
            var fam = _selectedCodexGemFamily;
            Color famColor = GetGemFamilyAccentColor(fam);
            string previewId = GemSocketCatalog.BuildGemId(fam, GemSocketCatalog.TierCount);
            var t6Def = ItemCatalog.Get(previewId);
            var t1Def = ItemCatalog.Get(GemSocketCatalog.BuildGemId(fam, 1));
            var pedestalTex = Resources.Load<Texture2D>(GemWorkshopPedestalFramePath);

            // Pedestal Focal da Família Selecionada no Códice
            var stage = new VisualElement();
            stage.AddToClassList("pd-gw-pedestal-stage");

            var pedWrap = new VisualElement();
            pedWrap.AddToClassList("pd-gw-pedestal-wrap");
            pedWrap.style.width = 122;
            pedWrap.style.height = 122;

            var aura = new VisualElement { pickingMode = PickingMode.Ignore };
            aura.AddToClassList("pd-gw-pedestal-aura");
            aura.style.backgroundColor = new Color(famColor.r, famColor.g, famColor.b, 0.24f);
            aura.style.borderTopColor = new Color(famColor.r, famColor.g, famColor.b, 0.58f);
            aura.style.borderBottomColor = new Color(famColor.r, famColor.g, famColor.b, 0.58f);
            aura.style.borderLeftColor = new Color(famColor.r, famColor.g, famColor.b, 0.58f);
            aura.style.borderRightColor = new Color(famColor.r, famColor.g, famColor.b, 0.58f);
            pedWrap.Add(aura);

            var previewTex = SplitCharacterModalPanel.ResolveItemIconTexture(previewId);
            if (previewTex != null)
            {
                var pImg = new Image { image = previewTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                pImg.style.width = 72; pImg.style.height = 72;
                pedWrap.Add(pImg);
            }

            var pedFrame = new VisualElement { pickingMode = PickingMode.Ignore };
            pedFrame.AddToClassList("pd-gw-pedestal-frame");
            if (pedestalTex != null)
                pedFrame.style.backgroundImage = new StyleBackground(pedestalTex);
            pedWrap.Add(pedFrame);
            stage.Add(pedWrap);

            var famTitle = new Label($"FAMÍLIA {GemSocketCatalog.GetFamilyDisplayName(fam).ToUpperInvariant()} — T1 A T6");
            famTitle.AddToClassList("pd-gw-focal-name");
            ApplyHubFont(famTitle, titleFont);
            stage.Add(famTitle);

            var roleChips = new VisualElement();
            roleChips.AddToClassList("pd-gw-focal-chips");
            var rChip = new Label(GetGemFamilyRoleSummary(fam));
            rChip.AddToClassList("pd-gw-tier-chip");
            rChip.style.borderTopColor = famColor; rChip.style.borderBottomColor = famColor;
            rChip.style.borderLeftColor = famColor; rChip.style.borderRightColor = famColor;
            ApplyHubFont(rChip, bodyFont);
            roleChips.Add(rChip);
            stage.Add(roleChips);
            container.Add(stage);

            // Grade Interativa das 6 Famílias Oficiais (2 colunas × 3 linhas)
            var codexGrid = new VisualElement { name = "gem_workshop_codex_grid" };
            codexGrid.AddToClassList("pd-gw-codex-grid");

            for (int f = 0; f < GemSocketCatalog.FamilyCount; f++)
            {
                var capFam = (GemFamily)f;
                bool active = capFam == fam;
                string famT6Id = GemSocketCatalog.BuildGemId(capFam, GemSocketCatalog.TierCount);
                Color accent = GetGemFamilyAccentColor(capFam);

                var cBtn = new Button(() =>
                {
                    _selectedCodexGemFamily = capFam;
                    RebuildView();
                })
                {
                    name = $"gem_codex_family_{GemSocketCatalog.GetFamilySlug(capFam)}"
                };
                cBtn.AddToClassList("pd-gw-codex-card");
                if (active) cBtn.AddToClassList("pd-gw-codex-card--active");
                cBtn.style.borderLeftWidth = 3f;
                cBtn.style.borderLeftColor = accent;

                var cTex = SplitCharacterModalPanel.ResolveItemIconTexture(famT6Id);
                if (cTex != null)
                {
                    var cImg = new Image { image = cTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    cImg.AddToClassList("pd-gw-codex-icon");
                    cBtn.Add(cImg);
                }

                var cMeta = new VisualElement { pickingMode = PickingMode.Ignore };
                cMeta.AddToClassList("pd-gw-codex-meta");

                var cName = new Label(GemSocketCatalog.GetFamilyDisplayName(capFam).ToUpperInvariant()) { pickingMode = PickingMode.Ignore };
                cName.AddToClassList("pd-gw-codex-name");
                ApplyHubFont(cName, bodyFont);
                cMeta.Add(cName);

                var cRole = new Label(GetGemFamilyRoleSummary(capFam)) { pickingMode = PickingMode.Ignore };
                cRole.AddToClassList("pd-gw-codex-role");
                ApplyHubFont(cRole, bodyFont);
                cMeta.Add(cRole);

                cBtn.Add(cMeta);
                codexGrid.Add(cBtn);
            }
            container.Add(codexGrid);

            // Escala Visual T1 → T6 da Família Selecionada
            var progBox = new VisualElement();
            progBox.AddToClassList("pd-gw-altar-box");

            var progTitle = new Label($"✦ EVOLUÇÃO {GemSocketCatalog.GetFamilyDisplayName(fam).ToUpperInvariant()} (T1 BRUTA → T6 CÓSMICA DE ANU)");
            progTitle.AddToClassList("pd-gw-altar-box-title");
            ApplyHubFont(progTitle, bodyFont);
            progBox.Add(progTitle);

            var tierStrip = new VisualElement();
            tierStrip.AddToClassList("pd-gw-codex-tier-strip");
            for (int t = 1; t <= GemSocketCatalog.TierCount; t++)
            {
                string tid = GemSocketCatalog.BuildGemId(fam, t);
                var pip = new VisualElement();
                pip.AddToClassList("pd-gw-codex-tier-pip");
                var tTex = SplitCharacterModalPanel.ResolveItemIconTexture(tid);
                if (tTex != null)
                {
                    var tImg = new Image { image = tTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    tImg.AddToClassList("pd-gw-codex-tier-icon");
                    pip.Add(tImg);
                }
                var tLbl = new Label($"T{t}");
                tLbl.AddToClassList("pd-gw-codex-tier-lbl");
                ApplyHubFont(tLbl, bodyFont);
                pip.Add(tLbl);
                tierStrip.Add(pip);
            }
            progBox.Add(tierStrip);

            var compareLbl = new Label($"T1: {(t1Def != null ? GemSocketManager.BuildGemShortBonusText(t1Def) : "")}   ·   T6: {(t6Def != null ? GemSocketManager.BuildGemShortBonusText(t6Def) : "")}");
            compareLbl.AddToClassList("pd-gw-fusion-rule-note");
            compareLbl.style.marginTop = 6;
            compareLbl.style.marginBottom = 0;
            compareLbl.style.color = new Color(0.78f, 0.92f, 1.00f, 1f);
            ApplyHubFont(compareLbl, bodyFont);
            progBox.Add(compareLbl);

            container.Add(progBox);
        }

        private void BuildGemWorkshopRightVaultColumn(
            VisualElement rightSafe,
            InventorySystem inv,
            List<GemVaultEntry> ownedGems,
            Font titleFont,
            Font bodyFont)
        {
            int totalGemUnits = 0;
            for (int i = 0; i < ownedGems.Count; i++) totalGemUnits += ownedGems[i].Quantity;

            rightSafe.Add(BuildGemWorkshopColumnHeader(
                "MOCHILA CRISTALINA",
                "COFRE DE GEMAS",
                $"{totalGemUnits} GEMAS",
                centered: false,
                titleFont,
                bodyFont));
            rightSafe.Add(BuildGemWorkshopDivider());

            // Filtro por Família em dropdown (substitui 7 chips apertados)
            if (ownedGems.Count > 0)
            {
                var filterBar = new VisualElement { name = "gem_workshop_family_filter_bar" };
                filterBar.AddToClassList("pd-gw-filter-bar");
                filterBar.AddToClassList("pd-gw-filter-bar--dropdown");
                var famDrop = new DropdownField("FAMÍLIA", s_gemFamilyFilterChoices, GemFamilyFilterToChoice(_selectedGemFilterFamily)) { name = "gem_workshop_family_filter" };
                famDrop.AddToClassList("pd-gw-dropdown");
                ApplyHubFont(famDrop, bodyFont);
                famDrop.RegisterValueChangedCallback(evt =>
                {
                    int fam = GemChoiceToFamilyFilter(s_gemFamilyFilterChoices.IndexOf(evt.newValue));
                    if (fam == _selectedGemFilterFamily) return;
                    _selectedGemFilterFamily = fam;
                    RebuildView();
                });
                filterBar.Add(famDrop);
                rightSafe.Add(filterBar);
            }

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("pd-gw-scroll");

            if (ownedGems.Count > 0)
            {
                int shown = 0;
                for (int i = 0; i < ownedGems.Count; i++)
                {
                    var entry = ownedGems[i];
                    if (_selectedGemFilterFamily >= 0 && (int)entry.Family != _selectedGemFilterFamily)
                        continue;
                    shown++;

                    string capGemId = entry.GemId;
                    bool isSel = string.Equals(_selectedGemId, capGemId, StringComparison.OrdinalIgnoreCase);
                    bool canFuse = entry.Quantity >= GemSocketManager.FusionRequiredCount && entry.Tier < GemSocketCatalog.TierCount;
                    int fuseChance = canFuse ? GemSocketManager.GetFusionSuccessChancePercent(entry.Tier) : 0;
                    Color famCol = GetGemFamilyAccentColor(entry.Family);

                    var card = new Button(() =>
                    {
                        _selectedGemId = capGemId;
                        _gemAltarShowCodex = false;
                        RebuildView();
                    })
                    {
                        name = $"gem_vault_card_{capGemId}"
                    };
                    card.AddToClassList("pd-gw-gem-card");
                    if (isSel) card.AddToClassList("pd-gw-gem-card--selected");
                    card.style.borderLeftColor = famCol;

                    var iconFrame = new VisualElement { pickingMode = PickingMode.Ignore };
                    iconFrame.AddToClassList("pd-gw-gem-icon-frame");
                    iconFrame.style.borderTopColor = famCol; iconFrame.style.borderBottomColor = famCol;
                    iconFrame.style.borderLeftColor = famCol; iconFrame.style.borderRightColor = famCol;

                    var gTex = SplitCharacterModalPanel.ResolveItemIconTexture(capGemId);
                    if (gTex != null)
                    {
                        var gImg = new Image { image = gTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                        gImg.AddToClassList("pd-gw-gem-icon-img");
                        iconFrame.Add(gImg);
                    }

                    var tTag = new Label($"T{entry.Tier}") { pickingMode = PickingMode.Ignore };
                    tTag.AddToClassList("pd-gw-gem-tier-tag");
                    ApplyHubFont(tTag, bodyFont);
                    iconFrame.Add(tTag);

                    var qTag = new Label($"×{entry.Quantity}") { pickingMode = PickingMode.Ignore };
                    qTag.AddToClassList("pd-gw-gem-qty-tag");
                    ApplyHubFont(qTag, bodyFont);
                    iconFrame.Add(qTag);

                    card.Add(iconFrame);

                    var info = new VisualElement { pickingMode = PickingMode.Ignore };
                    info.AddToClassList("pd-gw-gem-info");

                    var gName = new Label(entry.Def?.Name ?? capGemId) { pickingMode = PickingMode.Ignore };
                    gName.AddToClassList("pd-gw-gem-name");
                    ApplyHubFont(gName, bodyFont);
                    info.Add(gName);

                    var gBonus = new Label(entry.Def != null ? GemSocketManager.BuildGemShortBonusText(entry.Def) : "") { pickingMode = PickingMode.Ignore };
                    gBonus.AddToClassList("pd-gw-gem-bonus");
                    ApplyHubFont(gBonus, bodyFont);
                    info.Add(gBonus);

                    if (canFuse)
                    {
                        var fuseTag = new Label($"✦ PRONTA P/ FUSÃO 2→1 ({fuseChance}%)") { pickingMode = PickingMode.Ignore };
                        fuseTag.AddToClassList("pd-gw-gem-fuse-ready");
                        ApplyHubFont(fuseTag, bodyFont);
                        info.Add(fuseTag);
                    }

                    card.Add(info);
                    scroll.Add(card);
                }

                if (shown == 0)
                {
                    var noMatch = new Label("Nenhuma gema desta família na mochila. Clique em TODAS para ver seu cofre.");
                    noMatch.AddToClassList("pd-gw-tip-box");
                    ApplyHubFont(noMatch, bodyFont);
                    scroll.Add(noMatch);
                }
            }
            else
            {
                // Estado Cofre Vazio AAA: Emblema Esculpido + Tabela Oficial de Fusão 2→1 + Dica de Remoção Gratuita
                var emptyBox = new VisualElement();
                emptyBox.AddToClassList("pd-gw-empty-vault");

                var emb = new VisualElement();
                emb.AddToClassList("pd-gw-empty-emblem");
                var runeTex = Resources.Load<Texture2D>("Textures/UI/panels/icon_rune_socket_slot");
                if (runeTex != null)
                {
                    var rImg = new Image { image = runeTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    rImg.style.width = 40; rImg.style.height = 40; rImg.style.opacity = 0.85f;
                    emb.Add(rImg);
                }
                var pedTex = Resources.Load<Texture2D>(GemWorkshopPedestalFramePath);
                if (pedTex != null)
                {
                    var pf = new VisualElement { pickingMode = PickingMode.Ignore };
                    pf.AddToClassList("pd-gw-pedestal-frame");
                    pf.style.backgroundImage = new StyleBackground(pedTex);
                    emb.Add(pf);
                }
                emptyBox.Add(emb);

                var eTitle = new Label("COFRE SEM GEMAS SOLTAS");
                eTitle.AddToClassList("pd-gw-empty-title");
                ApplyHubFont(eTitle, bodyFont);
                emptyBox.Add(eTitle);

                var eDesc = new Label("Derrote Chefes, abra Baús do Tesouro ou remova uma gema engastada para lapidar e fundir aqui.");
                eDesc.AddToClassList("pd-gw-empty-desc");
                ApplyHubFont(eDesc, bodyFont);
                emptyBox.Add(eDesc);
                scroll.Add(emptyBox);
            }

            // Tabela Oficial de Taxas & Custos de Fusão 2 → 1 (sempre útil e elimina espaço morto!)
            var ratesBox = new VisualElement();
            ratesBox.AddToClassList("pd-gw-rates-box");
            var rTitle = new Label("✦ TABELA OFICIAL DE FUSÃO 2 → 1");
            rTitle.AddToClassList("pd-gw-altar-box-title");
            ApplyHubFont(rTitle, bodyFont);
            ratesBox.Add(rTitle);

            for (int t = 1; t < GemSocketCatalog.TierCount; t++)
            {
                int pct = GemSocketManager.GetFusionSuccessChancePercent(t);
                int sob = GemSocketManager.GetFusionSovereignCost(t);
                int dust = GemSocketManager.GetFusionDustCost(t);

                var row = new VisualElement();
                row.AddToClassList("pd-gw-rates-row");

                var tLbl = new Label($"T{t} → T{t + 1}");
                tLbl.AddToClassList("pd-gw-rates-tier");
                ApplyHubFont(tLbl, bodyFont);

                var costLbl = new Label($"{sob:N0} SOB · {dust} Pó de Estrela");
                costLbl.AddToClassList("pd-gw-rates-cost");
                ApplyHubFont(costLbl, bodyFont);

                var pctLbl = new Label($"{pct}%");
                pctLbl.AddToClassList("pd-gw-rates-pct");
                pctLbl.style.color = GetGemFusionChanceColor(pct);
                ApplyHubFont(pctLbl, bodyFont);

                row.Add(tLbl);
                row.Add(costLbl);
                row.Add(pctLbl);
                ratesBox.Add(row);
            }
            scroll.Add(ratesBox);

            var tipLbl = new Label("Dica: clicar em uma gema já engastada à esquerda devolve-a intacta para o Cofre sem nenhum custo.");
            tipLbl.AddToClassList("pd-gw-tip-box");
            ApplyHubFont(tipLbl, bodyFont);
            scroll.Add(tipLbl);

            rightSafe.Add(scroll);
        }

        private void ExecuteGemWorkshopFusion(string sourceGemId, int tier, bool useCrystalDust, InventorySystem inv)
        {
            if (!PassGemWorkbenchGate(GemWorkbenchOperation.Fuse)) return;
            string upgradedId;
            string msg;
            GemFusionOutcome outcome;

            if (useCrystalDust)
            {
                int dust = _session != null ? _session.CrystalDust : 0;
                outcome = GemSocketManager.TryFuseTwoGemsWithDust(sourceGemId, inv, ref dust, out upgradedId, out msg);
                if (_session != null) _session.CrystalDust = dust;
            }
            else
            {
                outcome = GemSocketManager.TryFuseTwoGems(sourceGemId, inv, out upgradedId, out msg);
            }

            bool ok = outcome == GemFusionOutcome.Succeeded;
            if (outcome != GemFusionOutcome.Invalid) GemWorkbenchAccess.RecordMutation(GemVenue);
            if (ok && !string.IsNullOrEmpty(upgradedId))
            {
                _selectedGemId = upgradedId;
                _gemAltarShowCodex = false;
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
            else if (outcome == GemFusionOutcome.Failed)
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
            if (outcome != GemFusionOutcome.Invalid)
                OnForgeActionPerformed?.Invoke(ok);
            RebuildView();
        }

        private VisualElement BuildGemWorkshopColumnHeader(
            string kicker,
            string title,
            string countChip,
            bool centered,
            Font titleFont,
            Font bodyFont)
        {
            var head = new VisualElement();
            head.AddToClassList("pd-gw-col-head");
            if (centered) head.AddToClassList("pd-gw-col-head--center");

            var stack = new VisualElement();
            stack.AddToClassList("pd-gw-col-title-stack");
            if (centered) stack.style.alignItems = Align.Center;

            var kLbl = new Label(kicker);
            kLbl.AddToClassList("pd-gw-kicker");
            if (centered) kLbl.AddToClassList("pd-gw-kicker--gold");
            ApplyHubFont(kLbl, bodyFont);
            stack.Add(kLbl);

            var tLbl = new Label(title);
            tLbl.AddToClassList("pd-gw-col-title");
            if (centered) tLbl.AddToClassList("pd-gw-col-title--altar");
            ApplyHubFont(tLbl, titleFont);
            stack.Add(tLbl);
            head.Add(stack);

            if (!centered && !string.IsNullOrEmpty(countChip))
            {
                var chip = new Label(countChip);
                chip.AddToClassList("pd-gw-count-chip");
                ApplyHubFont(chip, bodyFont);
                head.Add(chip);
            }

            return head;
        }

        private static VisualElement BuildGemWorkshopDivider()
        {
            var div = new VisualElement { pickingMode = PickingMode.Ignore };
            div.AddToClassList("pd-gw-divider");

            var l1 = new VisualElement(); l1.AddToClassList("pd-gw-divider-line");
            var b1 = new VisualElement(); b1.AddToClassList("pd-gw-divider-beam");
            var gem = new VisualElement(); gem.AddToClassList("pd-gw-divider-gem");
            var b2 = new VisualElement(); b2.AddToClassList("pd-gw-divider-beam");
            var l2 = new VisualElement(); l2.AddToClassList("pd-gw-divider-line");

            div.Add(l1); div.Add(b1); div.Add(gem); div.Add(b2); div.Add(l2);
            return div;
        }

        private Button BuildGemFilterChip(string text, int familyIndex, Font bodyFont)
        {
            bool active = _selectedGemFilterFamily == familyIndex;
            var btn = new Button(() =>
            {
                _selectedGemFilterFamily = familyIndex;
                RebuildView();
            })
            {
                text = text
            };
            btn.AddToClassList("pd-gw-filter-chip");
            if (active) btn.AddToClassList("pd-gw-filter-chip--active");
            ApplyHubFont(btn, bodyFont);
            return btn;
        }

        private static VisualElement BuildGemFusionDiagramNode(
            string gemId,
            string cornerBadge,
            string caption,
            bool isResult,
            Font bodyFont)
        {
            var node = new VisualElement();
            node.AddToClassList("pd-gw-fusion-node");

            var box = new VisualElement();
            box.AddToClassList("pd-gw-fusion-icon-box");
            if (isResult) box.AddToClassList("pd-gw-fusion-icon-box--result");

            var tex = SplitCharacterModalPanel.ResolveItemIconTexture(gemId);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.AddToClassList("pd-gw-fusion-icon");
                box.Add(img);
            }

            var bdg = new Label(cornerBadge) { pickingMode = PickingMode.Ignore };
            bdg.AddToClassList("pd-gw-fusion-badge");
            ApplyHubFont(bdg, bodyFont);
            box.Add(bdg);
            node.Add(box);

            var cap = new Label(caption);
            cap.AddToClassList("pd-gw-fusion-node-caption");
            ApplyHubFont(cap, bodyFont);
            node.Add(cap);

            return node;
        }

        private Texture2D ResolveGemWorkshopHeroPortrait(CombatUnitState unit)
        {
            if (unit == null) return null;
            bool isFemale = _session?.Journey != null && _session.Journey.HeroIsFemale;
            string pid = _session != null ? _session.HeroPortraitId : string.Empty;
            string resolvedKey = PartyPortraitResolver.ResolveKey(unit, pid, isFemale, _session?.Avatar, _session != null && _session.PlayerSquad != null ? _session.PlayerSquad.IndexOf(unit) : -1);
            if (!string.IsNullOrWhiteSpace(resolvedKey))
            {
                var tex = CharacterPortraitView.LoadPreferred(resolvedKey);
                if (tex != null) return tex;
            }
            string key = !string.IsNullOrEmpty(unit.BaseLineageId) ? unit.BaseLineageId : unit.UnitId;
            return CharacterPortraitView.LoadForDialogueSpeaker(key, unit.Name, fallbackToHero: false)
                   ?? CharacterPortraitView.LoadPreferred(key)
                   ?? CharacterPortraitView.LoadPreferred(unit.Name);
        }

        private static string BuildGemWorkshopBonusSummaryText(GemBonusTotals t)
        {
            if (t == null || t.Count <= 0)
                return "Nenhuma gema engastada neste herói ainda. Selecione uma gema no Cofre ou explore o Códice ao centro.";

            var parts = new List<string>();
            if (t.Atk > 0) parts.Add($"+{t.Atk} ATK");
            if (t.Mag > 0) parts.Add($"+{t.Mag} MAG");
            if (t.Def > 0) parts.Add($"+{t.Def} DEF");
            if (t.MDef > 0) parts.Add($"+{t.MDef} MDEF");
            if (t.Str > 0) parts.Add($"+{t.Str} STR");
            if (t.Int > 0) parts.Add($"+{t.Int} INT");
            if (t.Dex > 0) parts.Add($"+{t.Dex} DEX");
            if (t.Sta > 0) parts.Add($"+{t.Sta} STA");
            if (t.Speed > 0) parts.Add($"+{t.Speed} SPD");
            if (t.MaxHp > 0) parts.Add($"+{t.MaxHp} HP");
            if (t.MaxMp > 0) parts.Add($"+{t.MaxMp} MP");
            if (t.Crit > 0f) parts.Add($"+{Mathf.RoundToInt(t.Crit * 100f)}% Crít");
            if (t.Hit > 0f) parts.Add($"+{Mathf.RoundToInt(t.Hit * 100f)}% Prec");
            if (t.AttackSpeed > 0f) parts.Add($"+{Mathf.RoundToInt(t.AttackSpeed * 100f)}% ASPD");
            if (t.ElementalResist > 0f) parts.Add($"+{Mathf.RoundToInt(t.ElementalResist * 100f)}% ResElem");
            if (t.DebuffResist > 0f) parts.Add($"+{Mathf.RoundToInt(t.DebuffResist * 100f)}% ResDebuff");
            return parts.Count > 0 ? string.Join("  ·  ", parts) : $"{t.Count} gema(s) ativa(s)";
        }

        private static List<string> SplitGemBonusTokens(ItemDefinition def)
        {
            var tokens = new List<string>();
            if (def == null) return tokens;
            if (def.BonusAtk > 0) tokens.Add($"+{def.BonusAtk} ATK");
            if (def.BonusMag > 0) tokens.Add($"+{def.BonusMag} MAG");
            if (def.BonusDef > 0) tokens.Add($"+{def.BonusDef} DEF");
            if (def.BonusMDef > 0) tokens.Add($"+{def.BonusMDef} MDEF");
            if (def.BonusStr > 0) tokens.Add($"+{def.BonusStr} STR");
            if (def.BonusInt > 0) tokens.Add($"+{def.BonusInt} INT");
            if (def.BonusDex > 0) tokens.Add($"+{def.BonusDex} DEX");
            if (def.BonusSta > 0) tokens.Add($"+{def.BonusSta} STA");
            if (def.BonusSpeed > 0) tokens.Add($"+{def.BonusSpeed} SPD");
            if (def.BonusMaxHp > 0) tokens.Add($"+{def.BonusMaxHp} HP");
            if (def.BonusMaxMp > 0) tokens.Add($"+{def.BonusMaxMp} MP");
            if (def.BonusCritChance > 0f) tokens.Add($"+{Mathf.RoundToInt(def.BonusCritChance * 100f)}% Crítico");
            if (def.BonusHitChance > 0f) tokens.Add($"+{Mathf.RoundToInt(def.BonusHitChance * 100f)}% Precisão");
            if (def.BonusAttackSpeedPercent > 0f) tokens.Add($"{AttackSpeedRules.FormatSigned(AttackSpeedRules.PercentBonusAsAttacksPerSecond(def.BonusAttackSpeedPercent), PlanetDiscover.Core.GameLanguage.BR)} {AttackSpeedRules.ShortPt}");
            if (def.BonusElementalResistPercent > 0f) tokens.Add($"+{Mathf.RoundToInt(def.BonusElementalResistPercent * 100f)}% Res.Elem");
            if (def.BonusDebuffResistPercent > 0f) tokens.Add($"+{Mathf.RoundToInt(def.BonusDebuffResistPercent * 100f)}% Res.Debuff");
            return tokens;
        }

        private static Color GetGemFamilyAccentColor(GemFamily family)
        {
            switch (family)
            {
                case GemFamily.Rubi: return new Color(0.98f, 0.36f, 0.42f, 1f);
                case GemFamily.Safira: return new Color(0.32f, 0.72f, 1.00f, 1f);
                case GemFamily.Esmeralda: return new Color(0.30f, 0.92f, 0.56f, 1f);
                case GemFamily.Diamante: return new Color(0.82f, 0.94f, 1.00f, 1f);
                case GemFamily.Ametista: return new Color(0.76f, 0.46f, 1.00f, 1f);
                case GemFamily.Opala: return new Color(0.98f, 0.84f, 0.44f, 1f);
                default: return new Color(0.45f, 0.90f, 1.00f, 1f);
            }
        }

        private static Color GetGemTierAccentColor(int tier)
        {
            switch (tier)
            {
                case 2: return new Color(0.36f, 0.78f, 1.00f, 0.88f);
                case 3: return new Color(0.76f, 0.46f, 1.00f, 0.90f);
                case 4: return new Color(0.98f, 0.78f, 0.34f, 0.94f);
                case 5: return new Color(1.00f, 0.52f, 0.32f, 0.96f);
                case 6: return new Color(0.48f, 0.96f, 1.00f, 1.00f);
                default: return new Color(0.72f, 0.64f, 0.44f, 0.65f);
            }
        }

        private static Color GetGemFusionChanceColor(int pct)
        {
            if (pct >= 65) return new Color(0.44f, 0.95f, 0.64f, 1f);
            if (pct >= 45) return new Color(0.98f, 0.85f, 0.42f, 1f);
            if (pct >= 20) return new Color(1.00f, 0.58f, 0.32f, 1f);
            return new Color(1.00f, 0.40f, 0.44f, 1f);
        }

        private static string GetGemFamilyRoleSummary(GemFamily family)
        {
            switch (family)
            {
                case GemFamily.Rubi: return "ATK · STR · Crítico%";
                case GemFamily.Safira: return "MAG · INT · MP Máx";
                case GemFamily.Esmeralda: return "SPD · DEX · ASPD · Precisão";
                case GemFamily.Diamante: return "DEF · MDEF · HP · STA";
                case GemFamily.Ametista: return "Res.Elem · Res.Debuff · MAG";
                case GemFamily.Opala: return "Híbrida Cósmica Completa";
                default: return "Atributos Cósmicos";
            }
        }

        private static string GetGemRarityLabel(int tier)
        {
            switch (tier)
            {
                case 1: return "NORMAL";
                case 2: return "RARO";
                case 3: return "ÉPICO";
                case 4: return "LENDÁRIO";
                case 5: return "ULTRA LENDÁRIO";
                case 6: return "ÚNICA DE ANU";
                default: return "COMUM";
            }
        }

        private static string GetEquipmentSlotShortLabel(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Weapon: return "ARMA";
                case EquipmentSlot.Shield: return "ESCUDO";
                case EquipmentSlot.Armor: return "ARMADURA";
                case EquipmentSlot.Shoulder: return "OMBREIRA";
                case EquipmentSlot.Forearm: return "ANTEBRAÇO";
                case EquipmentSlot.Arm: return "BRAÇADEIRA";
                case EquipmentSlot.LegShinKnee: return "PERNAS";
                case EquipmentSlot.Feet: return "BOTAS";
                case EquipmentSlot.Headpiece: return "ELMO";
                case EquipmentSlot.Necklace: return "COLAR";
                case EquipmentSlot.Ring: return "ANEL I";
                case EquipmentSlot.Ring2: return "ANEL II";
                case EquipmentSlot.Gloves: return "LUVAS";
                case EquipmentSlot.HiddenWeapon: return "ARMA OCULTA";
                case EquipmentSlot.Pet: return "COMPANHEIRO";
                default: return "EQUIP.";
            }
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
            var bodyFont = PartyUiKit.BodyFont;
            var row = new VisualElement();
            row.AddToClassList("pd-attr-row");
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = 10; row.style.paddingRight = 10;
            row.style.paddingTop = 8; row.style.paddingBottom = 8;
            row.style.marginBottom = 6;
            row.style.borderLeftWidth = 3;
            row.style.borderLeftColor = borderCol;

            var tex = SplitCharacterModalPanel.ResolveItemIconTexture(itemId);
            var thumb = new VisualElement { pickingMode = PickingMode.Ignore };
            thumb.style.width = 58; thumb.style.height = 58;
            thumb.style.marginRight = 12; thumb.style.flexShrink = 0;
            thumb.style.paddingLeft = 4; thumb.style.paddingRight = 4;
            thumb.style.paddingTop = 4; thumb.style.paddingBottom = 4;
            thumb.style.backgroundColor = new Color(0.022f, 0.032f, 0.056f, 1.0f);
            thumb.style.overflow = Overflow.Hidden;
            SetForgeBorder(thumb, 1.2f, new Color(borderCol.r, borderCol.g, borderCol.b, 0.56f), 7f);
            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.style.width = Length.Percent(100); img.style.height = Length.Percent(100);
                thumb.Add(img);
            }
            row.Add(thumb);

            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.style.flexGrow = 1; info.style.flexShrink = 1; info.style.minWidth = 0; info.style.marginRight = 8;
            var nLbl = new Label(nameText) { pickingMode = PickingMode.Ignore };
            nLbl.style.fontSize = 13.5f; nLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nLbl.style.color = new Color(0.95f, 0.97f, 1.0f);
            nLbl.style.whiteSpace = WhiteSpace.Normal;
            nLbl.style.marginBottom = 3;
            ApplyHubFont(nLbl, bodyFont);

            var sLbl = new Label(subText) { pickingMode = PickingMode.Ignore };
            sLbl.style.fontSize = 11.5f; sLbl.style.color = new Color(0.76f, 0.86f, 0.94f);
            sLbl.style.whiteSpace = WhiteSpace.Normal;
            ApplyHubFont(sLbl, bodyFont);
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
