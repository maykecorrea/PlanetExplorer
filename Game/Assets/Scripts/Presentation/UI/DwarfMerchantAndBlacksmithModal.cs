using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Audio;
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
    public sealed partial class DwarfMerchantAndBlacksmithModal : MonoBehaviour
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
        private string _selectedDismantleItemId = "";
        private string _forgeStatusMessage = "";
        private bool _forgeStatusIsSuccess;
        private string _forgeStatusWeaponId = "";
        private int _selectedGemUnitIndex;
        public const string ForgeEnergyAltarAssetResourcePath = "Textures/UI/panels/bg_blacksmith_forge_modal";
        public const string ForgeSanctumVaultBgPath = "Textures/UI/Forge/forge_sanctum_vault_bg";
        public const string ForgeCrystalWingCyanPath = "Textures/UI/Forge/crystal_wing_aether_cyan";
        public const string ForgeCrystalWingAmberPath = "Textures/UI/Forge/crystal_wing_solar_amber";
        public const string ForgeSacredRingArtPath = "Textures/UI/Forge/forge_altar_sacred_ring";
        public const string ForgeFloorSigilArtPath = "Textures/UI/Forge/forge_altar_floor_sigil";
        public const string StarOrnamentIconPath = "Textures/UI/Common/icon_ui_star_ornament";

        private static void ApplyHubStarButtonIcon(
            Button btn, string labelText, Color textColor, float fontSize, float letterSpacing,
            float iconSize = 12f, float gap = 6f)
        {
            CosmicUi.SetButtonIconAndText(btn, StarOrnamentIconPath, labelText, iconSize, gap);
            var lbl = btn.Q<Label>("pd_btn_png_label");
            if (lbl == null) return;
            lbl.style.color = textColor;
            lbl.style.fontSize = fontSize;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.letterSpacing = letterSpacing;
        }

        private static VisualElement CreateHubStarRow(
            VisualElement label, float iconSize = 12f, float gap = 5f, bool center = false, bool trail = false)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            if (center) row.style.justifyContent = Justify.Center;
            var lead = CosmicUi.CreateInlineImageIcon(StarOrnamentIconPath, iconSize, "dwarf_star_icon_left");
            if (lead != null) { lead.style.marginRight = gap; row.Add(lead); }
            row.Add(label);
            if (trail)
            {
                var tr = CosmicUi.CreateInlineImageIcon(StarOrnamentIconPath, iconSize, "dwarf_star_icon_right");
                if (tr != null) { tr.style.marginLeft = gap; row.Add(tr); }
            }
            return row;
        }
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
        private VisualElement _forgeAltarStage;
        private VisualElement _forgeVaultBgLayer;
        private VisualElement _forgeFloorSigilEl;
        private VisualElement _forgeSacredRingEl;
        private readonly VisualElement[] _forgeCrystalPivots = new VisualElement[10];
        private readonly NextGenUpgradeCssVfx.LivingCrystalAnchor[] _forgeCrystalAnchors = new NextGenUpgradeCssVfx.LivingCrystalAnchor[10];
        private int _forgeCrystalAnchorCount;
        private Vector2 _forgeParallaxTarget;
        private Vector2 _forgeParallaxCurrent;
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
        /// <summary>Indica se a oficina do Anão foi aberta a partir da Nave-Mãe (habilita tutorial e replay "?").</summary>
        public bool OpenedFromShip { get; private set; }
        private string _forgeBackdropOverridePath;
        private string _vendorNpcId;
        private string _vendorDisplayName;
        private string _vendorSubtitle;
        private string _vendorPortraitPath;
        private string _vendorPortraitKey;
        private Func<NpcMerchantShop> _vendorShopProvider;
        private UniversalShopThemeSpec _vendorThemeOverride;
        private const string KoorDwarfNpcId = "npc_koor_dwarf_merchant";
        private const string ShipDwarfTutorialIconPath = "Textures/UI/Tutorial/icon_tut_manual_grid";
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
            public long SovereignFee;
            public long MetalsYield;
            public long MineralsYield;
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
            public float PrevDamageBonusPct;
            public float NewDamageBonusPct;
            public int PrevEffectiveAtk;
            public int NewEffectiveAtk;
            public int PrevEffectiveMag;
            public int NewEffectiveMag;
            public bool UnlockedRuneSlot;
            public int UnlockedRuneSlotIndex;
            public string UnlockedAuraLabel;
            public int PrevTypeMasteryLevel;
            public int NewTypeMasteryLevel;
            public string WeaponKindPluralName;
            public float AppliedSuccessChance;
            public float NextFervorBonusPct;
            public bool Regressed;
            public bool WasMissingMaterials;
            public string DetailMessage;
        }

        private enum EnchantResultParticleKind
        {
            IgnitionBurst = 0,
            RisingForgeSpark = 1,
            StardustBokeh = 2,
            ConstellationStar = 3
        }

        private sealed class EnchantResultParticleNode
        {
            public EnchantResultParticleKind Kind;
            public VisualElement El;
            public float BaseAngle;
            public float StartRx;
            public float StartRy;
            public float Travel;
            public float OriginX;
            public float OriginY;
            public float RiseSpeed;
            public float DriftAmp;
            public float DriftFreq;
            public float PhaseOffset;
            public float CycleSpeed;
            public float SpinSpeed;
            public float BaseAlpha;
            public bool IsStreakSpark;
        }

        private const float EnchantResultBurstDuration = 1.45f;
        private const int EnchantResultBurstCount = 24;
        private const int EnchantResultRisingSparkCount = 28;
        private const int EnchantResultStardustCount = 24;
        private const int EnchantResultConstellationStarCount = 16;

        private EnchantResultModalData _enchantResultModal;
        private VisualElement _enchantResultBackdropVfx;
        private VisualElement _enchantResultNebulaOuter;
        private VisualElement _enchantResultNebulaMid;
        private VisualElement _enchantResultNebulaCore;
        private VisualElement _enchantResultConstellationVfx;
        private VisualElement _enchantResultParticleField;
        private readonly List<EnchantResultParticleNode> _enchantResultParticles =
            new List<EnchantResultParticleNode>(EnchantResultBurstCount + EnchantResultRisingSparkCount + EnchantResultStardustCount + EnchantResultConstellationStarCount);
        private Texture2D _enchantAuraSuccessTex;
        private Texture2D _enchantAuraFailTex;
        private Texture2D _enchantParticleOrbTex;
        private Texture2D _enchantParticleStarTex;
        private Texture2D _enchantParticleStreakTex;
        private VisualElement _enchantResultCard;
        private VisualElement _enchantResultCardVfx;
        private VisualElement _enchantResultHaloRing;
        private const string ForgeResult3DOwnerKey = "ForgeEnchantResult3D";
        private float _enchantResultElapsed;

        public const string ForgeResultModalSuccessArtPath = "Textures/UI/Forge/forge_result_modal_success";
        public const string ForgeResultModalFailArtPath = "Textures/UI/Forge/forge_result_modal_fail";
        public const string ForgeResultCloseBtnSuccessArtPath = "Textures/UI/Forge/forge_result_btn_close_success";
        public const string ForgeResultCloseBtnFailArtPath = "Textures/UI/Forge/forge_result_btn_close_fail";
        public const string ForgeResultAuraSuccessArtPath = SaveLoadAlertModal.SuccessAuraArtResource;
        public const string ForgeResultAuraFailArtPath = SaveLoadAlertModal.ErrorAuraArtResource;
        public const string ForgeResultParticleOrbArtPath = SaveLoadAlertModal.ParticleOrbArtResource;
        public const string ForgeResultParticleStarArtPath = SaveLoadAlertModal.ParticleStarArtResource;
        public const string ForgeResultParticleStreakArtPath = SaveLoadAlertModal.ParticleStreakArtResource;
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
        public bool HasEnchantResultParticleBackdropBuilt =>
            _enchantResultNebulaOuter != null
            && _enchantResultNebulaMid != null
            && _enchantResultNebulaCore != null
            && _enchantResultConstellationVfx != null
            && _enchantResultParticles.Count >= 40;
        public int EnchantResultParticleCount => _enchantResultParticles.Count;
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

            if (IsActiveVendorDwarf()
                && _session?.Journey != null
                && _session.Journey.Chapter02Completed
                && _session.Journey.DwarfForgeMission == DwarfForgeMissionStage.GoToForgeAndLearn)
            {
                _session.Journey.DwarfForgeMission = DwarfForgeMissionStage.Completed;
                OnMissionProgressChanged?.Invoke();
                _feedback?.ShowToast("✓ MISSÃO CONCLUÍDA! Shopping de Itens e Forja do Anão dominados!", CombatFeedbackStyle.AchievementToast, 3.4f);
            }

            if (IsOpen) RebuildView();
        }

        private bool IsActiveVendorDwarf()
        {
            if (!string.IsNullOrWhiteSpace(_vendorNpcId))
            {
                return string.Equals(_vendorNpcId, KoorDwarfNpcId, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(_vendorNpcId, "koor_dwarf", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(_vendorNpcId, "gurim_korr", StringComparison.OrdinalIgnoreCase);
            }

            return _vendorShopProvider == null
                && string.IsNullOrWhiteSpace(_vendorDisplayName)
                && string.IsNullOrWhiteSpace(_vendorPortraitPath)
                && string.IsNullOrWhiteSpace(_vendorPortraitKey)
                && _vendorThemeOverride == null;
        }

        private NpcMerchantShop ResolveActiveMerchantShop()
        {
            if (_vendorShopProvider != null)
                return _vendorShopProvider.Invoke();

            if (string.IsNullOrWhiteSpace(_vendorNpcId)
                || string.Equals(_vendorNpcId, KoorDwarfNpcId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(_vendorNpcId, "koor_dwarf", StringComparison.OrdinalIgnoreCase)
                || string.Equals(_vendorNpcId, "gurim_korr", StringComparison.OrdinalIgnoreCase))
            {
                return _session?.KoorDwarfMerchant;
            }

            return null;
        }

        private Texture2D ResolveActiveVendorPortrait()
        {
            if (!string.IsNullOrWhiteSpace(_vendorPortraitPath))
            {
                var explicitTex = Resources.Load<Texture2D>(_vendorPortraitPath);
                if (explicitTex != null)
                    return explicitTex;
            }

            string keyToLoad = !string.IsNullOrWhiteSpace(_vendorPortraitKey) ? _vendorPortraitKey : _vendorNpcId;
            if (!string.IsNullOrWhiteSpace(keyToLoad))
            {
                var keyedTex = CharacterPortraitView.LoadForCharacter(keyToLoad);
                if (keyedTex != null)
                    return keyedTex;
            }

            if (IsActiveVendorDwarf())
            {
                return Resources.Load<Texture2D>(OfficialDwarfPortraitResourcePath)
                    ?? CharacterPortraitView.LoadForCharacter("koor_dwarf");
            }

            return null;
        }

        private string ResolveActiveVendorDisplayName()
        {
            if (!string.IsNullOrWhiteSpace(_vendorDisplayName))
                return _vendorDisplayName;
            return IsActiveVendorDwarf() ? "O Anão" : "Artífice";
        }

        private string ResolveActiveVendorSubtitle()
        {
            if (!string.IsNullOrWhiteSpace(_vendorSubtitle))
                return _vendorSubtitle;
            return IsActiveVendorDwarf() ? "Mestre Mercador & Ferreiro" : "Oficina & Comércio";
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

        public void Open(
            DwarfModalView startView = DwarfModalView.ChoiceHub,
            bool openedFromShip = false,
            string forgeBackdropOverridePath = null,
            string vendorNpcId = null,
            string vendorDisplayName = null,
            string vendorSubtitle = null,
            string vendorPortraitPath = null,
            string vendorPortraitKey = null,
            Func<NpcMerchantShop> vendorShopProvider = null,
            UniversalShopThemeSpec vendorThemeOverride = null)
        {
            OpenedFromShip = openedFromShip;
            _forgeBackdropOverridePath = string.IsNullOrWhiteSpace(forgeBackdropOverridePath) ? null : forgeBackdropOverridePath;
            _vendorNpcId = string.IsNullOrWhiteSpace(vendorNpcId) ? null : vendorNpcId;
            _vendorDisplayName = string.IsNullOrWhiteSpace(vendorDisplayName) ? null : vendorDisplayName;
            _vendorSubtitle = string.IsNullOrWhiteSpace(vendorSubtitle) ? null : vendorSubtitle;
            _vendorPortraitPath = string.IsNullOrWhiteSpace(vendorPortraitPath) ? null : vendorPortraitPath;
            _vendorPortraitKey = string.IsNullOrWhiteSpace(vendorPortraitKey) ? null : vendorPortraitKey;
            _vendorShopProvider = vendorShopProvider;
            _vendorThemeOverride = vendorThemeOverride;

            bool isDwarfVendor = IsActiveVendorDwarf();
            if (!isDwarfVendor)
                _activeDwarfSpeech = null;

            if (isDwarfVendor && _session?.KoorDwarfMerchant != null && _session.KoorDwarfMerchant.IsPresentInShipEngineRoom)
                _session.SyncDwarfShipEquipmentStock();

            if (isDwarfVendor)
                _session?.Journey?.EnsureDwarfForgeMissionStartedAfterChapter02();
            bool missionChanged = false;
            if (isDwarfVendor && _session?.Journey != null && _session.Journey.IsDwarfForgeMissionActive)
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
            ResetSanctuaryFusionState();
            ClearTradeCarts();
            _ui.OpenExclusive(ExclusivePanelId.DwarfMerchantAndBlacksmith);
            RebuildView();
            if (missionChanged)
                OnMissionProgressChanged?.Invoke();
            if (isDwarfVendor)
                OpenShipDwarfTutorialIfEligible(force: false);
        }

        private const string ForgeFocal3DOwnerKey = "BlacksmithForgeFocal";

        public void Close()
        {
            CloseShipDwarfTutorialOverlay(markCompleted: false);
            StopForgeEnchantVideo();
            Item3DInspectionStage.ReleaseOwnerIfExists(ForgeFocal3DOwnerKey);
            Item3DInspectionStage.ReleaseOwnerIfExists("UniversalShopInspector");
            _forgeBackdropOverridePath = null;
            _vendorNpcId = null;
            _vendorDisplayName = null;
            _vendorSubtitle = null;
            _vendorPortraitPath = null;
            _vendorPortraitKey = null;
            _vendorShopProvider = null;
            _vendorThemeOverride = null;
            _activeDwarfSpeech = null;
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
            ResetSanctuaryFusionState();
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
            _forgeAltarStage = null;
            _forgeVaultBgLayer = null;
            _forgeFloorSigilEl = null;
            _forgeSacredRingEl = null;
            for (int i = 0; i < _forgeCrystalPivots.Length; i++)
                _forgeCrystalPivots[i] = null;
            _forgeCrystalAnchorCount = 0;
            _forgeParallaxTarget = Vector2.zero;
            _forgeParallaxCurrent = Vector2.zero;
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
            _enchantResultNebulaOuter = null;
            _enchantResultNebulaMid = null;
            _enchantResultNebulaCore = null;
            _enchantResultConstellationVfx = null;
            _enchantResultParticleField = null;
            _enchantResultParticles.Clear();
            _enchantResultCard = null;
            _enchantResultCardVfx = null;
            _enchantResultHaloRing = null;
            _gemBurstOverlay = null;
            _gemHoloPlaque = null;
        }

        private void OnDisable()
        {
            CloseShipDwarfTutorialOverlay(markCompleted: false);
        }

        private void OnDestroy()
        {
            CloseShipDwarfTutorialOverlay(markCompleted: false);
            Item3DInspectionStage.ReleaseOwnerIfExists(ForgeFocal3DOwnerKey);
            Item3DInspectionStage.ReleaseOwnerIfExists(ForgeResult3DOwnerKey);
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
                        && IsActiveVendorDwarf()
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
                    if (IsActiveVendorDwarf()
                        && _session?.Journey != null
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
                    bool forceGuideForMission = IsActiveVendorDwarf()
                        && _session?.Journey != null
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
                _overlay.style.backgroundColor = new Color(0f, 0f, 0f, 1.0f);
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
                _contentRoot.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 1.0f);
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
            _overlay.style.backgroundColor = new Color(0f, 0f, 0f, 0.78f);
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

            // ---- Santuário de Retrato & Diálogo do Vendedor (100% abaixo do brasão superior, com botão FECHAR limpo) ----
            bool isDwarfVendor = IsActiveVendorDwarf();
            var activeShop = ResolveActiveMerchantShop();
            bool present = isDwarfVendor
                ? (_session?.KoorDwarfMerchant != null && _session.KoorDwarfMerchant.IsPresentInShipEngineRoom)
                : (activeShop != null || !string.IsNullOrWhiteSpace(_vendorDisplayName) || !string.IsNullOrWhiteSpace(_vendorNpcId));
            bool bitter = isDwarfVendor
                && present
                && _session.KoorDwarfMerchant.SurvivedAloneWithoutRescue
                && !_session.KoorDwarfMerchant.IsRescuedToShipEngineRoom;
            int surchargePct = activeShop?.AffinitySurchargePercent ?? 0;
            int affinityLevel = activeShop?.AffinityLevel ?? 1;

            var npcBanner = new VisualElement { name = "dwarf_hub_npc_banner" };
            npcBanner.AddToClassList("pd-dh-npc-banner");
            if (!present || bitter || surchargePct > 0)
                npcBanner.AddToClassList("pd-dh-npc-banner--bitter");

            var portraitTex = ResolveActiveVendorPortrait();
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

            string npcTitleText;
            if (!present)
            {
                npcTitleText = isDwarfVendor ? "Baía da Oficina Vazia" : "Oficina Indisponível";
            }
            else if (isDwarfVendor)
            {
                npcTitleText = bitter
                    ? "O Anão — Sobrevivente Ressentido"
                    : "O Anão — Mestre Mercador & Ferreiro";
            }
            else
            {
                npcTitleText = $"{ResolveActiveVendorDisplayName()} — {ResolveActiveVendorSubtitle()}";
            }
            var npcTitle = new Label(npcTitleText);
            npcTitle.AddToClassList("pd-dh-npc-name");
            ApplyHubFont(npcTitle, bodyFont);
            topNpcRow.Add(npcTitle);

            if (!present)
            {
                var lockChip = new Label(isDwarfVendor ? "CONCLUA KHAR-DÛN" : "INDISPONÍVEL");
                lockChip.AddToClassList("pd-dh-status-chip");
                lockChip.AddToClassList("pd-dh-status-chip--warn");
                ApplyHubFont(lockChip, bodyFont);
                topNpcRow.Add(lockChip);
            }
            else if (bitter || surchargePct > 0)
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
                string okLabel = isDwarfVendor
                    ? "0% JUROS · NAVE-MÃE"
                    : $"0% JUROS · {ResolveActiveVendorSubtitle().ToUpperInvariant()}";
                var okChip = new Label(okLabel);
                okChip.AddToClassList("pd-dh-status-chip");
                ApplyHubFont(okChip, bodyFont);
                topNpcRow.Add(okChip);

                if (isDwarfVendor || activeShop != null)
                {
                    var affChip = new Label($"AFINIDADE NV. {affinityLevel}");
                    affChip.AddToClassList("pd-dh-status-chip");
                    affChip.AddToClassList("pd-dh-status-chip--gold");
                    ApplyHubFont(affChip, bodyFont);
                    topNpcRow.Add(affChip);
                }
            }
            speechCol.Add(topNpcRow);

            var missionActive = isDwarfVendor && _session?.Journey != null && _session.Journey.IsDwarfForgeMissionActive;
            var missionStage = missionActive ? _session.Journey.DwarfForgeMission : DwarfForgeMissionStage.Completed;

            string missionSpeech = null;
            if (present && missionActive)
            {
                missionSpeech = missionStage == DwarfForgeMissionStage.GoToForgeAndLearn
                    ? "\"Agora que você já conheceu o Shopping de Itens, clique em '2º · OFICINA DO FERREIRO' que eu vou te explicar passo a passo como funciona a Forja (+0 → +17)!\""
                    : "\"Parabéns por concluir Vael-Mora! Primeiro, clique em '1º · VENDA & COMPRA DE ITENS' para conhecer o Shopping de Itens — logo depois vamos para a minha Forja!\"";
            }

            string defaultVendorLine = isDwarfVendor
                ? DwarfLiveTalkLines[_dwarfTalkIndex % DwarfLiveTalkLines.Length]
                : $"\"Bem-vindo à {ResolveActiveVendorSubtitle()}! Traga suas armas, gemas ou peças para aprimorar e negociar.\"";
            string currentLine = (isDwarfVendor && !string.IsNullOrEmpty(_activeDwarfSpeech))
                ? _activeDwarfSpeech
                : (!string.IsNullOrEmpty(missionSpeech)
                    ? missionSpeech
                    : (bitter
                        ? "\"Você me largou pra morrer naquela caverna depois de derrubar tudo em cima da gente. Sobrevivi pelas minhas próprias mãos — agora paga mais caro em tudo!\""
                        : defaultVendorLine));
            var speech = new Label(present
                ? currentLine
                : (isDwarfVendor
                    ? "Conclua o Capítulo I em Khar-Dûn para liberar a oficina do Anão na Nave-Mãe."
                    : "Esta oficina ainda não está disponível."));
            speech.AddToClassList("pd-dh-speech-text");
            ApplyHubFont(speech, bodyFont);
            speechCol.Add(speech);
            npcBanner.Add(speechCol);

            var npcActions = new VisualElement { name = "dwarf_hub_npc_actions" };
            npcActions.AddToClassList("pd-dh-npc-actions");

            if (present && isDwarfVendor)
            {
                var talkBtn = new Button(() =>
                {
                    _dwarfTalkIndex = (_dwarfTalkIndex + 1) % DwarfLiveTalkLines.Length;
                    _activeDwarfSpeech = bitter
                        ? "\"Não espera desconto nenhum de mim. Se vira com o preço cheio mais o acréscimo!\""
                        : DwarfLiveTalkLines[_dwarfTalkIndex];
                    RebuildView();
                })
                {
                    name = "btn_dwarf_talk",
                    text = "CONVERSAR"
                };
                talkBtn.AddToClassList("pd-dh-talk-btn");
                // Preserva talkBtn.text == "CONVERSAR" (assertado em BlacksmithBuybackAndMotherShipTests).
                var talkStar = CosmicUi.CreateInlineImageIcon(StarOrnamentIconPath, 13f, "dwarf_talk_star_icon");
                if (talkStar != null)
                {
                    talkBtn.style.paddingLeft = 32f;
                    talkStar.style.position = Position.Absolute;
                    talkStar.style.left = 13f;
                    talkStar.style.top = 11f;
                    talkBtn.Add(talkStar);
                }
                ApplyHubFont(talkBtn, bodyFont);
                npcActions.Add(talkBtn);
            }

            if (OpenedFromShip && isDwarfVendor)
                npcActions.Add(CreateShipDwarfTutorialReplayButton(height: 36f, marginRight: 10f, font: bodyFont));

            var closeBtn = new Button(Close) { name = "btn_dwarf_hub_close", text = "FECHAR [ESC]" };
            closeBtn.AddToClassList("pd-dh-close-btn");
            ApplyHubFont(closeBtn, bodyFont);
            npcActions.Add(closeBtn);

            npcBanner.Add(npcActions);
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
                topTag: (bitter || surchargePct > 0) ? $"+{surchargePct}% JUROS" : (isDwarfVendor ? "0% JUROS NA NAVE" : "0% JUROS"),
                title: "1º · VENDA & COMPRA DE ITENS",
                subtitle: "Loja Universal de poções, armas, armaduras e recompra instantânea com busca e filtros.",
                chips: new[] { "Comprar & Vender 25%", "Buy Back +5%", "Vender Sucata", "Afinidade" },
                ctaText: "ENTRAR NO EMPÓRIO  ▸",
                texPath: "Textures/UI/panels/card_npc_merchant_shop",
                frameArtPath: HubPortalGoldFrameArtPath,
                isCyanTheme: false,
                leadStarIcon: true,
                onClick: () =>
                {
                    if (isDwarfVendor
                        && _session?.Journey != null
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
                ctaText: "ABRIR OFICINA DA FORJA  ▸",
                texPath: "Textures/UI/panels/card_npc_blacksmith_forge",
                frameArtPath: HubPortalCyanFrameArtPath,
                isCyanTheme: true,
                onClick: () =>
                {
                    _view = DwarfModalView.BlacksmithForge;
                    _forgeTab = BlacksmithSubTab.EnhanceWeapon;
                    bool forceGuideForMission = isDwarfVendor
                        && _session?.Journey != null
                        && _session.Journey.IsDwarfForgeMissionActive
                        && _session.Journey.DwarfForgeMission == DwarfForgeMissionStage.GoToForgeAndLearn;
                    if (forceGuideForMission || PlayerPrefs.GetInt(SeenEnchantGuidePrefKey, 0) == 0)
                        _showEnchantGlowGuidePopup = true;
                    RebuildView();
                },
                missionBadgeText: forgeMissionBadge));

            safeContent.Add(cardsRow);

            // Camada 4: Moldura externa esculpida com brasão astrolábio sobreposta sem interceptar cliques
            var outerFrame = new VisualElement { name = "dwarf_hub_outer_frame", pickingMode = PickingMode.Ignore };
            outerFrame.AddToClassList("pd-dh-outer-frame");
            var outerFrameTex = Resources.Load<Texture2D>(HubOuterFrameArtPath);
            if (outerFrameTex != null)
                outerFrame.style.backgroundImage = new StyleBackground(outerFrameTex);
            root.Add(outerFrame);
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
            string missionBadgeText = null,
            bool leadStarIcon = false)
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
            if (leadStarIcon)
            {
                Color ctaCol = isCyanTheme ? new Color(235f / 255f, 252f / 255f, 1f) : new Color(1f, 248f / 255f, 222f / 255f);
                ApplyHubStarButtonIcon(ctaBtn, ctaText, ctaCol, 12f, 1.5f, iconSize: 13f, gap: 6f);
                var ctaLbl = ctaBtn.Q<Label>("pd_btn_png_label");
                if (ctaLbl != null) ApplyHubFont(ctaLbl, bodyFont);
            }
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
            bool isDwarfVendor = IsActiveVendorDwarf();
            bool isForgeMissionStep = isDwarfVendor
                && _session?.Journey != null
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
                missionStrip.style.backgroundColor = new Color(0.028f, 0.028f, 0.028f, 0.97f);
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

                if (OpenedFromShip && isDwarfVendor)
                    missionStrip.Add(CreateShipDwarfTutorialReplayButton(height: 36f, marginRight: 8f));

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
            else if (OpenedFromShip && isDwarfVendor)
            {
                var shipTutorialBar = new VisualElement { name = "merchant_shop_ship_tutorial_bar" };
                shipTutorialBar.style.flexDirection = FlexDirection.Row;
                shipTutorialBar.style.justifyContent = Justify.FlexEnd;
                shipTutorialBar.style.alignItems = Align.Center;
                shipTutorialBar.style.flexShrink = 0;
                shipTutorialBar.style.marginBottom = 6;
                shipTutorialBar.Add(CreateShipDwarfTutorialReplayButton(height: 30f, marginRight: 0f));
                root.Add(shipTutorialBar);

                shopHost = new VisualElement();
                shopHost.style.flexGrow = 1;
                shopHost.style.minHeight = 0;
                shopHost.style.flexDirection = FlexDirection.Column;
                root.Add(shopHost);
            }

            UniversalShopThemeSpec shopTheme = _vendorThemeOverride
                ?? (isDwarfVendor
                    ? UniversalShopThemeSpec.CreateMotherShipDwarf()
                    : new UniversalShopThemeSpec
                    {
                        VendorDisplayName = ResolveActiveVendorDisplayName().ToUpperInvariant(),
                        VendorSubtitle = ResolveActiveVendorSubtitle(),
                        VendorPortraitResourcePath = _vendorPortraitPath ?? "",
                        FallbackPortraitKey = _vendorPortraitKey ?? _vendorNpcId ?? "",
                        BackdropResourcePath = _forgeBackdropOverridePath ?? "",
                        MarkupReasonText = "Acréscimo Local",
                        ZeroMarkupReasonText = "0% Juros · " + ResolveActiveVendorSubtitle(),
                        ShowBuyBackTab = true,
                        ShowJunkSellButton = true,
                        ShowBackToHubLabel = true,
                        IdleQuotes = new[]
                        {
                            "\"Confira os suprimentos disponíveis nesta oficina.\""
                        },
                        BuyQuotes = new[]
                        {
                            "\"Negócio fechado! Volte sempre que precisar.\""
                        },
                        SellQuotes = new[]
                        {
                            "\"SOB creditados. Obrigado pela negociação.\""
                        },
                        ErrorQuotes = new[]
                        {
                            "\"SOB curtos ou mochila sem espaço.\""
                        }
                    });

            _merchantShopView = new UniversalNpcShopView(
                host: shopHost,
                sessionProvider: () => _session,
                shopProvider: ResolveActiveMerchantShop,
                theme: shopTheme,
                onCloseOrBack: () =>
                {
                    bool goDirectToForge = isDwarfVendor
                        && _session?.Journey != null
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
                onTradeCompleted: () =>
                {
                    OnTradeCompleted?.Invoke();
                },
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

        private Button CreateShipDwarfTutorialReplayButton(float height = 36f, float marginRight = 8f, Font font = null)
        {
            var btn = new Button(() => OpenShipDwarfTutorialIfEligible(force: true))
            {
                name = "btn_ship_dwarf_tutorial_replay",
                tooltip = "Rever o Tutorial da Oficina na Nave-Mãe"
            };
            CosmicUi.SetButtonIconAndText(btn, ShipDwarfTutorialIconPath, "? Tutorial", 14f, 6f);
            btn.style.height = height;
            btn.style.flexShrink = 0;
            btn.style.paddingLeft = 12;
            btn.style.paddingRight = 12;
            btn.style.marginRight = marginRight;
            btn.style.marginTop = 0;
            btn.style.marginBottom = 0;
            btn.style.marginLeft = 0;
            btn.style.backgroundColor = new Color(0.05f, 0.05f, 0.05f, 0.94f);
            btn.style.borderTopWidth = 1.4f;
            btn.style.borderBottomWidth = 1.4f;
            btn.style.borderLeftWidth = 1.4f;
            btn.style.borderRightWidth = 1.4f;
            var goldBorder = new Color(0.84f, 0.69f, 0.36f, 0.72f);
            btn.style.borderTopColor = goldBorder;
            btn.style.borderBottomColor = goldBorder;
            btn.style.borderLeftColor = goldBorder;
            btn.style.borderRightColor = goldBorder;
            btn.style.borderTopLeftRadius = 8;
            btn.style.borderTopRightRadius = 8;
            btn.style.borderBottomLeftRadius = 8;
            btn.style.borderBottomRightRadius = 8;
            btn.style.fontSize = 11.5f;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.color = new Color(0.96f, 0.89f, 0.68f);
            var lbl = btn.Q<Label>("pd_btn_png_label");
            if (lbl != null)
            {
                lbl.style.fontSize = 11.5f;
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lbl.style.color = new Color(0.96f, 0.89f, 0.68f);
                lbl.style.whiteSpace = WhiteSpace.NoWrap;
                if (font != null) ApplyHubFont(lbl, font);
            }
            if (font != null) ApplyHubFont(btn, font);
            return btn;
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

            bool isDwarfVendor = IsActiveVendorDwarf();
            var forgeVendorPortrait = ResolveActiveVendorPortrait();
            if (forgeVendorPortrait != null)
            {
                var pWrap = new VisualElement { name = "forge_vendor_portrait_wrap", pickingMode = PickingMode.Ignore };
                pWrap.style.width = 34;
                pWrap.style.height = 34;
                pWrap.style.marginRight = 10;
                pWrap.style.flexShrink = 0;
                pWrap.style.overflow = Overflow.Hidden;
                SetForgeBorder(pWrap, 1.4f, new Color(0.84f, 0.70f, 0.36f, 0.85f), 17f);
                var pImg = new Image
                {
                    name = "forge_vendor_portrait",
                    image = forgeVendorPortrait,
                    scaleMode = ScaleMode.ScaleAndCrop,
                    pickingMode = PickingMode.Ignore
                };
                pImg.style.width = Length.Percent(100);
                pImg.style.height = Length.Percent(100);
                pWrap.Add(pImg);
                titleWrap.Add(pWrap);
            }

            string forgeTitle = isDwarfVendor
                ? "OFICINA DO FERREIRO"
                : (!string.IsNullOrWhiteSpace(_vendorSubtitle)
                    ? _vendorSubtitle.ToUpperInvariant()
                    : "OFICINA DE FORJA");
            string forgeSub = isDwarfVendor
                ? "— MAESTRIA & FORJA (+0→+17) · GEMAS · DESMONTAR"
                : $"— {ResolveActiveVendorDisplayName().ToUpperInvariant()} · FORJA (+0→+17) · GEMAS · DESMONTAR";

            var titleMain = new Label(forgeTitle);
            titleMain.style.fontSize = 18;
            titleMain.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleMain.style.color = new Color(0.98f, 0.90f, 0.66f);
            titleMain.style.marginRight = 10;
            titleWrap.Add(titleMain);

            var titleSub = new Label(forgeSub);
            titleSub.style.fontSize = 12;
            titleSub.style.color = new Color(0.72f, 0.78f, 0.86f);
            titleWrap.Add(titleSub);
            topBar.Add(titleWrap);

            if (_forgeTab == BlacksmithSubTab.GemWorkshop)
                topBar.Add(BuildGemSanctuaryTopTrapezoidPlaque(CosmicNameStyle.DisplayFont));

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
            bool inGemSanctuary = _forgeTab == BlacksmithSubTab.GemWorkshop;
            tabsBar.Add(BuildMiniTab("FORJA (+0→+17)", _forgeTab == BlacksmithSubTab.EnhanceWeapon, inGemSanctuary ? GemSanctuaryArt.ResourceFolder + GemSanctuaryArt.TexIconTabForge : "Textures/UI/panels/icon_anvil_hammer_forge", () => { _forgeTab = BlacksmithSubTab.EnhanceWeapon; RebuildView(); }));
            tabsBar.Add(BuildMiniTab("GEMAS & RUNAS", _forgeTab == BlacksmithSubTab.GemWorkshop, inGemSanctuary ? GemSanctuaryArt.ResourceFolder + GemSanctuaryArt.TexIconTabGems : "Textures/UI/panels/icon_rune_socket_slot", () => { _forgeTab = BlacksmithSubTab.GemWorkshop; RebuildView(); }));
            tabsBar.Add(BuildMiniTab("DESMONTAR", _forgeTab == BlacksmithSubTab.DismantleGear, inGemSanctuary ? GemSanctuaryArt.ResourceFolder + GemSanctuaryArt.TexIconTabDismantle : "Textures/UI/panels/icon_tab_dismantle", () => { _forgeTab = BlacksmithSubTab.DismantleGear; RebuildView(); }));
            navAndResRow.Add(tabsBar);

            var resBar = new VisualElement();
            resBar.style.flexDirection = FlexDirection.Row;
            resBar.style.alignItems = Align.Center;
            resBar.style.flexShrink = 0;
            resBar.style.backgroundColor = new Color(0.028f, 0.028f, 0.028f, 1.0f);
            resBar.style.paddingLeft = 10; resBar.style.paddingRight = 6;
            resBar.style.paddingTop = 4; resBar.style.paddingBottom = 4;
            SetForgeBorder(resBar, 1.2f, new Color(0.38f, 0.50f, 0.64f, 0.85f), 5f);
            resBar.Add(BuildResourceBadge(inGemSanctuary ? GemSanctuaryArt.ResourceFolder + GemSanctuaryArt.TexIconSob : "Textures/UI/panels/loot_screen_04_icon_sovereign_coins", $"SOB: {(_session?.Inventory?.Gold ?? 0):N0}", new Color(0.98f, 0.85f, 0.36f)));
            resBar.Add(BuildResourceBadge(inGemSanctuary ? GemSanctuaryArt.ResourceFolder + GemSanctuaryArt.TexIconStardust : CosmicTheme.IconCrystalDust, $"Pó de Estrela: {(_session?.CrystalDust ?? 0):N0}", new Color(0.76f, 0.48f, 1.0f)));
            resBar.Add(BuildResourceBadge(inGemSanctuary ? GemSanctuaryArt.ResourceFolder + GemSanctuaryArt.TexIconMetal : "Textures/UI/panels/icon_resource_metal", $"Metais: {(_session?.ResourceMine?.Metals ?? 0):N0}", new Color(0.76f, 0.88f, 0.98f)));
            resBar.Add(BuildResourceBadge(inGemSanctuary ? GemSanctuaryArt.ResourceFolder + GemSanctuaryArt.TexIconMineral : "Textures/UI/panels/icon_resource_mineral", $"Minerais: {(_session?.ResourceMine?.Minerals ?? 0):N0}", new Color(0.42f, 0.94f, 1.0f)));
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
                UpdateLivingForgeAltar(safeDt);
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

        private void UpdateLivingForgeAltar(float dt)
        {
            if (_forgeAltarStage == null) return;
            Rect r = _forgeAltarStage.contentRect;
            if (r.width < 32f || r.height < 32f) return;

            float lerpK = 1f - Mathf.Exp(-7.5f * dt);
            _forgeParallaxCurrent = Vector2.Lerp(_forgeParallaxCurrent, _forgeParallaxTarget, lerpK);

            bool fxActive = _forgeFxKind == ForgeNextGenFxKind.WeaponUpgradeSuccess
                         || _forgeFxKind == ForgeNextGenFxKind.WeaponUpgradeFail
                         || _forgeFxKind == ForgeNextGenFxKind.SacrificeXp;
            float fxT = fxActive ? Mathf.Clamp01(_forgeFxElapsed / Mathf.Max(0.05f, _forgeFxDuration)) : 0f;
            float surge01 = 0f;
            float recoilPx = 0f;
            if (fxActive)
            {
                // Fase de convergência (0..0.22) puxa os cristais para dentro; impacto (0.22..1.0) expande com brilho!
                if (fxT < 0.22f)
                {
                    float u = fxT / 0.22f;
                    surge01 = u;
                    recoilPx = -24f * (u * u);
                }
                else
                {
                    float u = (fxT - 0.22f) / 0.78f;
                    surge01 = Mathf.Pow(1f - u, 1.8f);
                    recoilPx = Mathf.Sin(u * Mathf.PI) * (_forgeFxKind == ForgeNextGenFxKind.WeaponUpgradeFail ? 12f : 26f) * (1f - u * 0.55f);
                }
            }

            float tierBoost = Mathf.Clamp01(_forgeCurrentEnhanceLevel / 14f);
            float t = _forgeAmbientTime;
            float breath = 0.5f + 0.5f * Mathf.Sin(t * (_forgeReadyToForge ? 2.8f : 1.65f));
            Vector2 center = new Vector2(r.width * 0.5f, r.height * 0.425f) + _forgeParallaxCurrent * 4f;
            float minDim = Mathf.Min(r.width * 0.88f, r.height * 0.92f);
            float ringDiameter = Mathf.Clamp(minDim * 0.62f, 180f, 356f);
            float ringRadius = ringDiameter * 0.5f;

            // 1) Fundo da abóbada com leve paralaxe
            if (_forgeVaultBgLayer != null)
            {
                _forgeVaultBgLayer.style.translate = new Translate(-_forgeParallaxCurrent.x * 10f, -_forgeParallaxCurrent.y * 6f, 0f);
            }

            // 2) Sigilo no piso respirando suavemente
            if (_forgeFloorSigilEl != null)
            {
                float sigW = Mathf.Clamp(r.width * 0.68f, 240f, 520f);
                float sigH = sigW * 0.42f;
                float sigScale = 1.0f + 0.025f * breath + surge01 * 0.09f;
                _forgeFloorSigilEl.style.width = sigW;
                _forgeFloorSigilEl.style.height = sigH;
                _forgeFloorSigilEl.style.left = (r.width - sigW) * 0.5f + _forgeParallaxCurrent.x * 6f;
                _forgeFloorSigilEl.style.top = Mathf.Min(r.height - sigH * 0.72f, r.height * 0.68f) + _forgeParallaxCurrent.y * 4f;
                _forgeFloorSigilEl.style.scale = new Scale(new Vector2(sigScale, sigScale));
                _forgeFloorSigilEl.style.opacity = Mathf.Clamp01((_forgeReadyToForge ? 0.94f : 0.74f) + 0.14f * breath + surge01 * 0.2f);
            }

            // 3) Anel Dourado Sagrado girando em tempo real
            if (_forgeSacredRingEl != null)
            {
                float spinDeg = (t * ((_forgeReadyToForge ? 11f : 5.5f) + surge01 * 55f + tierBoost * 6f)) % 360f;
                float rScale = 1.0f + 0.022f * breath + surge01 * 0.08f;
                _forgeSacredRingEl.style.width = ringDiameter;
                _forgeSacredRingEl.style.height = ringDiameter;
                _forgeSacredRingEl.style.left = center.x - ringDiameter * 0.5f;
                _forgeSacredRingEl.style.top = center.y - ringDiameter * 0.5f;
                _forgeSacredRingEl.style.rotate = new Rotate(new Angle(spinDeg, AngleUnit.Degree));
                _forgeSacredRingEl.style.scale = new Scale(new Vector2(rScale, rScale));
                _forgeSacredRingEl.style.opacity = Mathf.Clamp01(0.84f + 0.16f * breath + surge01 * 0.16f);
            }

            // 4) 10 Cristais Vivos flutuando em leque simétrico (6 Ciano + 4 Âmbar Solar)
            float readyPull = _forgeReadyToForge ? -10f : 0f;
            float baseDist = Mathf.Max(ringRadius * 1.48f, r.width * 0.255f);
            float maxEdgeX = r.width * 0.48f;
            int idx = 0;
            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                int side = sideIdx == 0 ? -1 : 1; // -1 esquerda (aponta p/ direita), +1 direita (espelhado, aponta p/ esquerda)
                for (int row = 0; row < 5; row++)
                {
                    var pivot = _forgeCrystalPivots[idx];
                    if (pivot == null) { idx++; continue; }

                    bool isCyan = (row % 2) == 0; // 0=topo, 2=meio, 4=base ciano; 1,3=âmbar
                    float baseAngleDeg = row == 0 ? 33f : (row == 1 ? 16f : (row == 2 ? 0f : (row == 3 ? -16f : -33f)));
                    float bladeW = Mathf.Clamp(r.width * (isCyan ? (row == 2 ? 0.24f : 0.255f) : 0.215f), 118f, 224f);
                    float bladeH = bladeW * (160f / 512f);

                    float phase = idx * 0.87f + row * 0.55f;
                    float hoverRad = Mathf.Sin(t * (isCyan ? 1.55f : 1.95f) + phase) * 8.5f;
                    float hoverY = Mathf.Cos(t * 1.25f + phase * 1.3f) * 4.5f;
                    float swayDeg = Mathf.Sin(t * 1.7f + phase * 0.9f) * 2.4f;
                    float glow01 = 0.5f + 0.5f * Mathf.Sin(t * (isCyan ? 2.4f : 2.9f) + phase);
                    float scalePulse = 0.97f + 0.06f * glow01 + surge01 * 0.14f + (_forgeReadyToForge ? 0.03f : 0f);

                    // Raio saindo do centro em direção ao cristal (esquerda: -180°, direita: 0°)
                    float rayAngleDeg = side == -1 ? (180f - baseAngleDeg) : baseAngleDeg;
                    float rayRad = rayAngleDeg * Mathf.Deg2Rad;
                    float radialDist = Mathf.Min(
                        baseDist * (row == 2 ? 1.03f : (isCyan ? 1.06f : 0.96f)) + hoverRad + readyPull + recoilPx,
                        Mathf.Max(ringRadius * 1.25f, maxEdgeX - bladeW * 0.24f));

                    Vector2 cPos = center + new Vector2(Mathf.Cos(rayRad) * radialDist, Mathf.Sin(rayRad) * radialDist + hoverY);
                    cPos += _forgeParallaxCurrent * (isCyan ? 11f : 8f);

                    // Rotação CSS (sentido horário em tela Y+ para baixo):
                    // Esquerda aponta para direita (+X), logo topo gira +33° (p/ baixo);
                    // Direita (espelhada) aponta para esquerda (-X), logo topo gira -33° (p/ baixo)!
                    float rotDeg = side == -1 ? (baseAngleDeg + swayDeg) : -(baseAngleDeg + swayDeg);
                    float rotRad = rotDeg * Mathf.Deg2Rad;
                    Vector2 tipDir = side == -1
                        ? new Vector2(Mathf.Cos(rotRad), Mathf.Sin(rotRad))
                        : new Vector2(-Mathf.Cos(rotRad), -Mathf.Sin(rotRad));
                    Vector2 tipPos = cPos + tipDir * (bladeW * 0.45f * scalePulse);

                    pivot.style.width = bladeW;
                    pivot.style.height = bladeH;
                    pivot.style.left = cPos.x - bladeW * 0.5f;
                    pivot.style.top = cPos.y - bladeH * 0.5f;
                    pivot.style.rotate = new Rotate(new Angle(rotDeg, AngleUnit.Degree));
                    pivot.style.scale = new Scale(new Vector2(scalePulse, scalePulse));
                    pivot.style.opacity = Mathf.Clamp01((isCyan ? 0.90f : 0.88f) + 0.12f * glow01 + surge01 * 0.14f);

                    _forgeCrystalAnchors[idx] = new NextGenUpgradeCssVfx.LivingCrystalAnchor
                    {
                        Center = cPos,
                        Tip = tipPos,
                        IsCyan = isCyan,
                        Glow01 = glow01,
                        Side = side,
                        Row = row
                    };
                    idx++;
                }
            }
            _forgeCrystalAnchorCount = idx;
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
            _enchantResultNebulaOuter = null;
            _enchantResultNebulaMid = null;
            _enchantResultNebulaCore = null;
            _enchantResultConstellationVfx = null;
            _enchantResultParticleField = null;
            _enchantResultParticles.Clear();
            _enchantResultCard = null;
            _enchantResultCardVfx = null;
            _enchantResultHaloRing = null;
            Item3DInspectionStage.ReleaseOwnerIfExists(ForgeResult3DOwnerKey);
            RebuildView();
        }

        private void UpdateEnchantResultModalVfx(float dt)
        {
            if (_enchantResultModal == null) return;
            float safeDt = Mathf.Clamp(dt, 0.001f, 0.05f);
            _enchantResultElapsed += safeDt;

            UpdateEnchantResultBackdropParticles(_enchantResultElapsed);
            _enchantResultConstellationVfx?.MarkDirtyRepaint();
            _enchantResultCardVfx?.MarkDirtyRepaint();
            if (_enchantResultHaloRing != null)
            {
                float spinDeg = (_enchantResultElapsed * (_enchantResultModal.IsSuccess ? 10f : 4f)) % 360f;
                float breath = 1f + 0.024f * Mathf.Sin(_enchantResultElapsed * 2.1f);
                _enchantResultHaloRing.style.rotate = new Rotate(new Angle(spinDeg, AngleUnit.Degree));
                _enchantResultHaloRing.style.scale = new Scale(new Vector2(breath, breath));
            }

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

        private void EnsureEnchantResultVfxTextures()
        {
            if (_enchantAuraSuccessTex == null) _enchantAuraSuccessTex = Resources.Load<Texture2D>(ForgeResultAuraSuccessArtPath);
            if (_enchantAuraFailTex == null) _enchantAuraFailTex = Resources.Load<Texture2D>(ForgeResultAuraFailArtPath);
            if (_enchantParticleOrbTex == null) _enchantParticleOrbTex = Resources.Load<Texture2D>(ForgeResultParticleOrbArtPath);
            if (_enchantParticleStarTex == null) _enchantParticleStarTex = Resources.Load<Texture2D>(ForgeResultParticleStarArtPath);
            if (_enchantParticleStreakTex == null) _enchantParticleStreakTex = Resources.Load<Texture2D>(ForgeResultParticleStreakArtPath);
        }

        /// <summary>
        /// Constrói o fundo cósmico AAA de partículas atrás do Modal de Resultado do Encantamento:
        /// 3 camadas de brilho volumétrico suave + anéis orbitais sutis de constelação (Painter2D) +
        /// campo vivo de partículas GPU texturizadas (ignição radial, faíscas douradas/ciano ascendentes,
        /// poeira estelar/bokeh e estrelas cintilantes) — ZERO raios triangulares/chapados.
        /// </summary>
        private void BuildEnchantResultCosmicParticleBackdrop(VisualElement host, float cardW, float cardH, bool ok)
        {
            _enchantResultParticles.Clear();
            if (host == null) return;

            EnsureEnchantResultVfxTextures();
            bool lowSpec = PerformanceProfile.IsLowSpec;
            Texture2D auraTex = ok
                ? (_enchantAuraSuccessTex ?? _enchantAuraFailTex)
                : (_enchantAuraFailTex ?? _enchantAuraSuccessTex);

            // 1) Brilho Volumétrico Multi-Camada em Parallax (3 camadas suaves sem bordas duras)
            var nebulaOuter = new VisualElement { name = "enchant_result_nebula_outer", pickingMode = PickingMode.Ignore };
            nebulaOuter.style.position = Position.Absolute;
            nebulaOuter.style.width = 1580;
            nebulaOuter.style.height = 1160;
            nebulaOuter.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            nebulaOuter.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            nebulaOuter.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            nebulaOuter.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            if (auraTex != null) nebulaOuter.style.backgroundImage = new StyleBackground(auraTex);
            nebulaOuter.style.unityBackgroundImageTintColor = ok
                ? new Color(0.74f, 0.95f, 1.00f, 1f)
                : new Color(1.00f, 0.72f, 0.66f, 1f);
            host.Add(nebulaOuter);
            _enchantResultNebulaOuter = nebulaOuter;

            var nebulaMid = new VisualElement { name = "enchant_result_nebula_mid", pickingMode = PickingMode.Ignore };
            nebulaMid.style.position = Position.Absolute;
            nebulaMid.style.width = 1280;
            nebulaMid.style.height = 940;
            nebulaMid.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            nebulaMid.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            nebulaMid.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            nebulaMid.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            if (auraTex != null) nebulaMid.style.backgroundImage = new StyleBackground(auraTex);
            nebulaMid.style.unityBackgroundImageTintColor = ok
                ? new Color(1.00f, 0.86f, 0.44f, 1f)
                : new Color(1.00f, 0.50f, 0.20f, 1f);
            host.Add(nebulaMid);
            _enchantResultNebulaMid = nebulaMid;

            var nebulaCore = new VisualElement { name = "enchant_result_nebula_core", pickingMode = PickingMode.Ignore };
            nebulaCore.style.position = Position.Absolute;
            nebulaCore.style.width = 1080;
            nebulaCore.style.height = 820;
            nebulaCore.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            nebulaCore.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            nebulaCore.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            nebulaCore.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            if (_enchantParticleOrbTex != null) nebulaCore.style.backgroundImage = new StyleBackground(_enchantParticleOrbTex);
            nebulaCore.style.unityBackgroundImageTintColor = ok
                ? new Color(0.92f, 0.95f, 1.00f, 1f)
                : new Color(1.00f, 0.40f, 0.22f, 1f);
            host.Add(nebulaCore);
            _enchantResultNebulaCore = nebulaCore;

            // 2) Anéis Orbitais Sutis de Constelação + Onda Harmônica Fina (Painter2D — ZERO cunhas sólidas)
            var constellationVfx = new VisualElement { name = "enchant_result_constellation_vfx", pickingMode = PickingMode.Ignore };
            constellationVfx.style.position = Position.Absolute;
            constellationVfx.style.left = 0; constellationVfx.style.top = 0;
            constellationVfx.style.right = 0; constellationVfx.style.bottom = 0;
            constellationVfx.generateVisualContent += ctx =>
            {
                PaintEnchantResultConstellationRingsVfx(
                    ctx.painter2D,
                    constellationVfx.contentRect,
                    cardW,
                    cardH,
                    _enchantResultElapsed,
                    ok);
            };
            host.Add(constellationVfx);
            _enchantResultConstellationVfx = constellationVfx;

            // 3) Campo Vivo de Partículas Cósmicas & Faíscas da Forja (âncora central 0x0, pure GPU transforms)
            var field = new VisualElement { name = "enchant_result_particle_field", pickingMode = PickingMode.Ignore };
            field.style.position = Position.Absolute;
            field.style.width = 0;
            field.style.height = 0;
            field.style.overflow = Overflow.Visible;
            host.Add(field);
            _enchantResultParticleField = field;

            Color cGold    = ok ? new Color(1.00f, 0.85f, 0.34f, 1f) : new Color(1.00f, 0.46f, 0.18f, 1f);
            Color cCyan    = ok ? new Color(0.28f, 0.94f, 1.00f, 1f) : new Color(0.96f, 0.24f, 0.26f, 1f);
            Color cAmber   = ok ? new Color(1.00f, 0.72f, 0.26f, 1f) : new Color(1.00f, 0.72f, 0.30f, 1f);
            Color cPearl   = ok ? new Color(0.96f, 0.99f, 1.00f, 1f) : new Color(1.00f, 0.88f, 0.80f, 1f);

            Color PickColor(int slot)
            {
                return slot == 0 ? cGold : (slot == 1 ? cCyan : (slot == 2 ? cAmber : cPearl));
            }

            int burstCount  = lowSpec ? 12 : EnchantResultBurstCount;
            int risingCount = lowSpec ? 16 : EnchantResultRisingSparkCount;
            int dustCount   = lowSpec ? 12 : EnchantResultStardustCount;
            int starCount   = lowSpec ? 8  : EnchantResultConstellationStarCount;

            // 3a) Faíscas-cometa radiais de ignição saindo suavemente por trás do modal na abertura
            for (int i = 0; i < burstCount; i++)
            {
                float h1 = EnchantResultHash01(i * 19 + 5);
                float h2 = EnchantResultHash01(i * 37 + 13);
                float h3 = EnchantResultHash01(i * 53 + 29);
                float angle = (i / (float)burstCount) * Mathf.PI * 2f + (h1 - 0.5f) * 0.22f;
                float w = Mathf.Lerp(46f, 102f, h2);
                float h = Mathf.Lerp(9f, 17f, h1);
                int slot = i % 4;

                var el = CreateEnchantResultParticleEl(_enchantParticleStreakTex, w, h, PickColor(slot));
                field.Add(el);
                _enchantResultParticles.Add(new EnchantResultParticleNode
                {
                    Kind = EnchantResultParticleKind.IgnitionBurst,
                    El = el,
                    BaseAngle = angle,
                    StartRx = Mathf.Lerp(325f, 425f, h1),
                    StartRy = Mathf.Lerp(240f, 315f, h2),
                    Travel = Mathf.Lerp(155f, 310f, h3),
                    PhaseOffset = h1 * 0.16f,
                    BaseAlpha = Mathf.Lerp(0.70f, 0.96f, h2)
                });
            }

            // 3b) Faíscas ascendentes douradas & ciano da forja subindo pelos flancos e acima do brasão
            for (int i = 0; i < risingCount; i++)
            {
                float h1 = EnchantResultHash01(i * 29 + 7);
                float h2 = EnchantResultHash01(i * 43 + 17);
                float h3 = EnchantResultHash01(i * 61 + 31);
                bool isStreak = (i % 3) != 0 && _enchantParticleStreakTex != null;
                bool isFlank = (i % 10) < 7;

                float originX;
                float originY;
                float riseDist;
                if (isFlank)
                {
                    float side = (i % 2 == 0) ? -1f : 1f;
                    originX = side * Mathf.Lerp(360f, 615f, h1);
                    originY = Mathf.Lerp(260f, 460f, h2);
                    riseDist = Mathf.Lerp(640f, 940f, h3);
                }
                else
                {
                    originX = Mathf.Lerp(-360f, 360f, h1);
                    originY = Mathf.Lerp(-230f, -295f, h2);
                    riseDist = Mathf.Lerp(220f, 360f, h3);
                }

                float w = isStreak ? Mathf.Lerp(24f, 50f, h2) : Mathf.Lerp(8f, 18f, h2);
                float h = isStreak ? Mathf.Lerp(6f, 11f, h1) : w;
                int slot = (i % 4 == 0) ? 0 : ((i % 4 == 1) ? 1 : ((i % 4 == 2) ? 2 : 3));

                var el = CreateEnchantResultParticleEl(isStreak ? _enchantParticleStreakTex : _enchantParticleOrbTex, w, h, PickColor(slot));
                field.Add(el);
                _enchantResultParticles.Add(new EnchantResultParticleNode
                {
                    Kind = EnchantResultParticleKind.RisingForgeSpark,
                    El = el,
                    OriginX = originX,
                    OriginY = originY,
                    RiseSpeed = riseDist,
                    DriftAmp = Mathf.Lerp(14f, 40f, h1),
                    DriftFreq = Mathf.Lerp(1.2f, 2.6f, h2),
                    PhaseOffset = h3,
                    CycleSpeed = Mathf.Lerp(0.18f, 0.36f, h1),
                    BaseAlpha = isStreak ? Mathf.Lerp(0.62f, 0.94f, h2) : Mathf.Lerp(0.68f, 0.96f, h1),
                    IsStreakSpark = isStreak
                });
            }

            // 3c) Poeira estelar suave & bokeh luminosos orbitando/flutuando ao redor da moldura
            for (int i = 0; i < dustCount; i++)
            {
                float h1 = EnchantResultHash01(i * 23 + 11);
                float h2 = EnchantResultHash01(i * 41 + 19);
                float h3 = EnchantResultHash01(i * 59 + 37);
                bool bigBokeh = (i % 5) == 0;
                float size = bigBokeh ? Mathf.Lerp(34f, 52f, h1) : Mathf.Lerp(8f, 22f, h2);
                float angle = (i * 2.399963f) + (h3 - 0.5f) * 0.34f;
                int slot = i % 4;

                var el = CreateEnchantResultParticleEl(_enchantParticleOrbTex, size, size, PickColor(slot));
                field.Add(el);
                _enchantResultParticles.Add(new EnchantResultParticleNode
                {
                    Kind = EnchantResultParticleKind.StardustBokeh,
                    El = el,
                    BaseAngle = angle,
                    StartRx = Mathf.Lerp(400f, 615f, h1),
                    StartRy = Mathf.Lerp(290f, 440f, h2),
                    Travel = Mathf.Lerp(45f, 135f, h3),
                    RiseSpeed = Mathf.Lerp(28f, 82f, h2),
                    DriftAmp = Mathf.Lerp(12f, 30f, h1),
                    DriftFreq = Mathf.Lerp(0.95f, 2.2f, h3),
                    PhaseOffset = h3,
                    CycleSpeed = Mathf.Lerp(0.12f, 0.25f, h1),
                    BaseAlpha = bigBokeh ? Mathf.Lerp(0.24f, 0.40f, h2) : Mathf.Lerp(0.56f, 0.90f, h1)
                });
            }

            // 3d) Estrelas cintilantes de 4 pontas na coroa de constelação externa
            for (int i = 0; i < starCount; i++)
            {
                float h1 = EnchantResultHash01(i * 31 + 47);
                float h2 = EnchantResultHash01(i * 53 + 67);
                float size = Mathf.Lerp(20f, 46f, h1);
                float angle = (i / (float)starCount) * Mathf.PI * 2f + (h2 - 0.5f) * 0.28f;
                int slot = (i % 3 == 0) ? 3 : ((i % 3 == 1) ? 0 : 1);

                var el = CreateEnchantResultParticleEl(_enchantParticleStarTex, size, size, PickColor(slot));
                field.Add(el);
                _enchantResultParticles.Add(new EnchantResultParticleNode
                {
                    Kind = EnchantResultParticleKind.ConstellationStar,
                    El = el,
                    BaseAngle = angle,
                    StartRx = Mathf.Lerp(435f, 640f, h1),
                    StartRy = Mathf.Lerp(315f, 455f, h2),
                    DriftAmp = Mathf.Lerp(6f, 18f, h2),
                    DriftFreq = Mathf.Lerp(0.70f, 1.35f, h1),
                    PhaseOffset = h2 * Mathf.PI * 2f,
                    CycleSpeed = Mathf.Lerp(1.5f, 2.9f, h1),
                    SpinSpeed = (i % 2 == 0 ? 1f : -1f) * Mathf.Lerp(7f, 19f, h2),
                    BaseAlpha = Mathf.Lerp(0.68f, 0.98f, h1)
                });
            }
        }

        private static VisualElement CreateEnchantResultParticleEl(Texture2D tex, float width, float height, Color tint)
        {
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.style.position = Position.Absolute;
            el.style.width = width;
            el.style.height = height;
            el.style.left = -width * 0.5f;
            el.style.top = -height * 0.5f;
            el.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            el.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            el.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            el.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            if (tex != null)
                el.style.backgroundImage = new StyleBackground(tex);
            el.style.unityBackgroundImageTintColor = tint;
            el.style.opacity = 0f;
            return el;
        }

        private void UpdateEnchantResultBackdropParticles(float t)
        {
            bool ok = _enchantResultModal == null || _enchantResultModal.IsSuccess;
            float entryPop = t < 0.52f ? Mathf.SmoothStep(0.78f, 1.04f, t / 0.52f) : 1f;
            float flashDecay = Mathf.Exp(-3.1f * t);

            // 1) Brilho Volumétrico Multi-Camada em Parallax
            if (_enchantResultNebulaOuter != null)
            {
                float sc = entryPop * (1.00f + 0.045f * Mathf.Sin(t * 1.10f));
                _enchantResultNebulaOuter.style.scale = new Scale(new Vector3(sc, sc, 1f));
                _enchantResultNebulaOuter.style.rotate = new Rotate(Angle.Degrees(t * (ok ? 1.5f : -1.2f)));
                _enchantResultNebulaOuter.style.opacity = (0.80f + 0.12f * Mathf.Sin(t * 1.45f)) * Mathf.Clamp01(t / 0.25f + 0.38f);
            }
            if (_enchantResultNebulaMid != null)
            {
                float sc2 = entryPop * (1.03f + 0.055f * Mathf.Cos(t * 0.94f));
                _enchantResultNebulaMid.style.scale = new Scale(new Vector3(sc2, sc2, 1f));
                _enchantResultNebulaMid.style.rotate = new Rotate(Angle.Degrees(180f - t * (ok ? 2.1f : -1.4f)));
                _enchantResultNebulaMid.style.opacity = (0.42f + 0.14f * Mathf.Sin(t * 1.85f + 1.1f)) * Mathf.Clamp01(t / 0.30f + 0.28f);
            }
            if (_enchantResultNebulaCore != null)
            {
                float sc3 = (1.00f + 0.06f * Mathf.Sin(t * 2.1f)) + flashDecay * (ok ? 0.22f : 0.10f);
                _enchantResultNebulaCore.style.scale = new Scale(new Vector3(sc3, sc3, 1f));
                _enchantResultNebulaCore.style.opacity = Mathf.Clamp01((ok ? 0.32f : 0.26f) + 0.07f * Mathf.Sin(t * 2.2f) + flashDecay * (ok ? 0.34f : 0.18f));
            }

            // 2) Partículas GPU Texturizadas (ignição radial + faíscas ascendentes + stardust/bokeh + estrelas)
            for (int i = 0; i < _enchantResultParticles.Count; i++)
            {
                var p = _enchantResultParticles[i];
                if (p.Kind == EnchantResultParticleKind.IgnitionBurst)
                {
                    float localT = t - p.PhaseOffset;
                    if (localT <= 0f || localT >= EnchantResultBurstDuration)
                    {
                        p.El.style.opacity = 0f;
                        continue;
                    }
                    float u = Mathf.Clamp01(localT / EnchantResultBurstDuration);
                    float easeOut = 1f - (1f - u) * (1f - u) * (1f - u);
                    float cos = Mathf.Cos(p.BaseAngle);
                    float sin = Mathf.Sin(p.BaseAngle);
                    float x = cos * (p.StartRx + p.Travel * easeOut);
                    float y = sin * (p.StartRy + p.Travel * 0.72f * easeOut);
                    float fadeIn = Mathf.Clamp01(u / 0.10f);
                    float fadeOut = 1f - Mathf.SmoothStep(0.28f, 1.0f, u);
                    float sx = Mathf.Lerp(1.30f, 0.34f, easeOut);
                    float sy = Mathf.Lerp(1.05f, 0.46f, easeOut);

                    p.El.style.translate = new Translate(x, y, 0f);
                    p.El.style.rotate = new Rotate(Angle.Degrees(p.BaseAngle * Mathf.Rad2Deg));
                    p.El.style.scale = new Scale(new Vector3(sx, sy, 1f));
                    p.El.style.opacity = p.BaseAlpha * fadeIn * fadeOut;
                }
                else if (p.Kind == EnchantResultParticleKind.RisingForgeSpark)
                {
                    float phase = Mathf.Repeat(t * p.CycleSpeed + p.PhaseOffset, 1f);
                    float swayArg = t * p.DriftFreq + p.PhaseOffset * 12.566f;
                    float x = p.OriginX + Mathf.Sin(swayArg) * p.DriftAmp;
                    float y = p.OriginY - phase * p.RiseSpeed;
                    float lifeFade = Mathf.Sin(phase * Mathf.PI);
                    float flicker = 0.74f + 0.26f * Mathf.Sin(t * 7.2f + i * 1.9f);
                    float sc = Mathf.Lerp(1.04f, 0.46f, phase) * (0.85f + 0.20f * lifeFade);

                    p.El.style.translate = new Translate(x, y, 0f);
                    if (p.IsStreakSpark)
                    {
                        float vx = Mathf.Cos(swayArg) * p.DriftAmp * p.DriftFreq;
                        float vy = -p.RiseSpeed * p.CycleSpeed;
                        float angleDeg = Mathf.Atan2(vy, vx) * Mathf.Rad2Deg;
                        p.El.style.rotate = new Rotate(Angle.Degrees(angleDeg));
                    }
                    p.El.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    p.El.style.opacity = p.BaseAlpha * lifeFade * flicker;
                }
                else if (p.Kind == EnchantResultParticleKind.StardustBokeh)
                {
                    float phase = Mathf.Repeat(t * p.CycleSpeed + p.PhaseOffset, 1f);
                    float cos = Mathf.Cos(p.BaseAngle);
                    float sin = Mathf.Sin(p.BaseAngle);
                    float outward = phase * p.Travel;
                    float sway = Mathf.Sin(t * p.DriftFreq + p.PhaseOffset * 9.42f) * p.DriftAmp;
                    float x = cos * (p.StartRx + outward) + sway;
                    float y = sin * (p.StartRy + outward * 0.70f) - phase * p.RiseSpeed;
                    float lifeFade = Mathf.Sin(phase * Mathf.PI);
                    float twinkle = 0.72f + 0.28f * Mathf.Sin(t * (p.DriftFreq * 2.2f) + i * 1.3f);
                    float sc = Mathf.Lerp(0.62f, 1.15f, lifeFade);

                    p.El.style.translate = new Translate(x, y, 0f);
                    p.El.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    p.El.style.opacity = p.BaseAlpha * lifeFade * twinkle;
                }
                else // ConstellationStar
                {
                    float angle = p.BaseAngle + t * (ok ? 0.032f : -0.022f);
                    float driftX = Mathf.Cos(t * p.DriftFreq + p.PhaseOffset) * p.DriftAmp;
                    float driftY = Mathf.Sin(t * p.DriftFreq * 0.85f + p.PhaseOffset) * p.DriftAmp;
                    float x = Mathf.Cos(angle) * p.StartRx + driftX;
                    float y = Mathf.Sin(angle) * p.StartRy + driftY;
                    float twinkle = 0.5f + 0.5f * Mathf.Sin(t * p.CycleSpeed + p.PhaseOffset);
                    float sharpTwinkle = twinkle * twinkle;
                    float sc = 0.52f + 0.72f * sharpTwinkle;

                    p.El.style.translate = new Translate(x, y, 0f);
                    p.El.style.rotate = new Rotate(Angle.Degrees(t * p.SpinSpeed + p.PhaseOffset * 20f));
                    p.El.style.scale = new Scale(new Vector3(sc, sc, 1f));
                    p.El.style.opacity = p.BaseAlpha * (0.20f + 0.80f * sharpTwinkle);
                }
            }
        }

        /// <summary>
        /// Pinta apenas anéis orbitais sutis de constelação, nós estelares com filamentos finos e onda
        /// harmônica delicada na abertura atrás do modal (ZERO cunhas/raios sólidos chapados).
        /// </summary>
        private static void PaintEnchantResultConstellationRingsVfx(
            Painter2D p,
            Rect rect,
            float cardW,
            float cardH,
            float elapsed,
            bool isSuccess)
        {
            if (p == null || rect.width < 64f || rect.height < 64f)
                return;

            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            Vector2 center = new Vector2(rect.width * 0.5f, rect.height * 0.5f);
            float pulse = 0.86f + 0.14f * Mathf.Sin(elapsed * 2.2f);
            float entryFade = Mathf.Clamp01(elapsed / 0.35f + 0.25f);
            float openT = Mathf.Clamp01(elapsed / 0.95f);
            float easeOut = 1f - Mathf.Pow(1f - openT, 3f);

            Color primary   = isSuccess ? new Color(1.00f, 0.85f, 0.36f, 1f) : new Color(0.96f, 0.28f, 0.26f, 1f);
            Color secondary = isSuccess ? new Color(0.30f, 0.94f, 1.00f, 1f) : new Color(1.00f, 0.52f, 0.20f, 1f);
            Color starCore  = isSuccess ? new Color(0.98f, 0.99f, 1.00f, 1f) : new Color(1.00f, 0.86f, 0.78f, 1f);

            // 1) Onda harmônica fina na abertura (0 -> 0.95s)
            if (openT < 1f)
            {
                float ringAlpha = Mathf.Pow(1f - openT, 1.65f);
                float rx1 = Mathf.Lerp(cardW * 0.48f, cardW * 0.78f, easeOut);
                float ry1 = Mathf.Lerp(cardH * 0.48f, cardH * 0.78f, easeOut);
                DrawTiltedEllipseStroke(p, center, rx1, ry1, 0f, Mathf.Lerp(3.0f, 0.6f, openT),
                    new Color(primary.r, primary.g, primary.b, ringAlpha * (isSuccess ? 0.44f : 0.28f)));

                if (isSuccess)
                {
                    float rx2 = Mathf.Lerp(cardW * 0.44f, cardW * 0.71f, easeOut);
                    float ry2 = Mathf.Lerp(cardH * 0.44f, cardH * 0.71f, easeOut);
                    DrawTiltedEllipseStroke(p, center, rx2, ry2, 0f, Mathf.Lerp(1.8f, 0.5f, openT),
                        new Color(secondary.r, secondary.g, secondary.b, ringAlpha * 0.52f));
                }
            }

            // 2) Anel orbital primário de constelação (fino, elegante, elíptico ao redor do card 4:3)
            float rxA = cardW * 0.61f * (0.99f + 0.01f * pulse);
            float ryA = cardH * 0.63f * (0.99f + 0.01f * pulse);
            float tiltA = (isSuccess ? -0.10f : 0.08f) + Mathf.Sin(elapsed * 0.35f) * 0.015f;

            DrawTiltedEllipseStroke(p, center, rxA, ryA, tiltA, 1.0f,
                new Color(primary.r, primary.g, primary.b, (isSuccess ? 0.14f : 0.11f) * pulse * entryFade));

            float rotA = elapsed * (isSuccess ? 0.10f : -0.06f);
            int arcCountA = isSuccess ? 4 : 2;
            for (int i = 0; i < arcCountA; i++)
            {
                float a0 = rotA + (i / (float)arcCountA) * Mathf.PI * 2f;
                float sweep = isSuccess ? 0.72f : 0.55f;
                Color arcCol = (i % 2 == 0) ? primary : secondary;
                DrawTiltedEllipseArc(p, center, rxA, ryA, tiltA, a0, a0 + sweep, 1.5f,
                    new Color(arcCol.r, arcCol.g, arcCol.b, (isSuccess ? 0.30f : 0.22f) * pulse * entryFade));

                // Pequena centelha guia na ponta de cada arco orbital
                Vector2 tip = EvalTiltedEllipsePoint(center, rxA, ryA, tiltA, a0 + sweep);
                p.fillColor = new Color(arcCol.r, arcCol.g, arcCol.b, 0.24f * pulse * entryFade);
                p.BeginPath(); p.Arc(tip, 5.2f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                p.fillColor = new Color(starCore.r, starCore.g, starCore.b, 0.80f * entryFade);
                p.BeginPath(); p.Arc(tip, 1.8f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
            }

            // 3) Segundo anel astrolábio contra-rotativo + filamentos sutis de constelação (somente sucesso)
            if (isSuccess)
            {
                float rxB = cardW * 0.665f;
                float ryB = cardH * 0.685f;
                float tiltB = 0.12f - Mathf.Cos(elapsed * 0.28f) * 0.015f;
                float rotB = -elapsed * 0.07f + 0.45f;

                DrawTiltedEllipseStroke(p, center, rxB, ryB, tiltB, 0.9f,
                    new Color(secondary.r, secondary.g, secondary.b, 0.11f * pulse * entryFade));

                for (int i = 0; i < 3; i++)
                {
                    float a0 = rotB + (i / 3f) * Mathf.PI * 2f;
                    DrawTiltedEllipseArc(p, center, rxB, ryB, tiltB, a0, a0 + 0.62f, 1.15f,
                        new Color(secondary.r, secondary.g, secondary.b, 0.22f * pulse * entryFade));
                }

                // 8 nós estelares ligados aos pares por fios finíssimos de carta celeste
                const int nodeCount = 8;
                for (int i = 0; i < nodeCount; i++)
                {
                    float a = rotB * 0.65f + (i / (float)nodeCount) * Mathf.PI * 2f;
                    float radScale = (i % 2 == 0) ? 1.00f : 1.07f;
                    Vector2 nodePt = EvalTiltedEllipsePoint(center, rxB * radScale, ryB * radScale, tiltB, a);
                    float tw = 0.45f + 0.55f * Mathf.Sin(elapsed * 2.4f + i * 1.35f);

                    if (i % 2 == 0)
                    {
                        float nextA = rotB * 0.65f + ((i + 1) / (float)nodeCount) * Mathf.PI * 2f;
                        Vector2 nextPt = EvalTiltedEllipsePoint(center, rxB * 1.07f, ryB * 1.07f, tiltB, nextA);
                        p.lineWidth = 0.75f;
                        p.strokeColor = new Color(primary.r, primary.g, primary.b, 0.13f * entryFade);
                        p.BeginPath();
                        p.MoveTo(nodePt);
                        p.LineTo(nextPt);
                        p.Stroke();
                    }

                    Color nCol = (i % 2 == 0) ? primary : secondary;
                    p.fillColor = new Color(nCol.r, nCol.g, nCol.b, 0.22f * tw * entryFade);
                    p.BeginPath(); p.Arc(nodePt, 4.6f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                    p.fillColor = new Color(starCore.r, starCore.g, starCore.b, 0.82f * tw * entryFade);
                    p.BeginPath(); p.Arc(nodePt, 1.5f, Angle.Degrees(0f), Angle.Degrees(360f)); p.Fill();
                }
            }
        }

        private static Vector2 EvalTiltedEllipsePoint(Vector2 center, float rx, float ry, float tiltRad, float angleRad)
        {
            float lx = Mathf.Cos(angleRad) * rx;
            float ly = Mathf.Sin(angleRad) * ry;
            float ct = Mathf.Cos(tiltRad);
            float st = Mathf.Sin(tiltRad);
            return new Vector2(center.x + lx * ct - ly * st, center.y + lx * st + ly * ct);
        }

        private static void DrawTiltedEllipseStroke(Painter2D p, Vector2 center, float rx, float ry, float tiltRad, float lineWidth, Color color)
        {
            if (color.a <= 0.004f || rx <= 2f || ry <= 2f) return;
            const int segs = 72;
            p.lineWidth = lineWidth;
            p.strokeColor = color;
            p.BeginPath();
            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                Vector2 pt = EvalTiltedEllipsePoint(center, rx, ry, tiltRad, a);
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
            p.Stroke();
        }

        private static void DrawTiltedEllipseArc(Painter2D p, Vector2 center, float rx, float ry, float tiltRad, float startRad, float endRad, float lineWidth, Color color)
        {
            if (color.a <= 0.004f || rx <= 2f || ry <= 2f) return;
            const int segs = 24;
            p.lineWidth = lineWidth;
            p.strokeColor = color;
            p.BeginPath();
            for (int i = 0; i <= segs; i++)
            {
                float a = Mathf.Lerp(startRad, endRad, i / (float)segs);
                Vector2 pt = EvalTiltedEllipsePoint(center, rx, ry, tiltRad, a);
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.Stroke();
        }

        private static float EnchantResultHash01(int seed)
        {
            unchecked
            {
                uint n = (uint)seed * 747796405u + 2891336453u;
                n = ((n >> ((int)((n >> 28) + 4u))) ^ n) * 277803737u;
                n = (n >> 22) ^ n;
                return (n & 0x00FFFFFFu) / 16777215f;
            }
        }

        /// <summary>
        /// Modal AAA de Resultado do Encantamento com 2 artes exclusivas e campo cósmico de partículas AAA:
        /// - Positivo (Sucesso): moldura celestial ouro/ciano, brilho volumétrico multi-camada, anéis orbitais sutis
        ///   de constelação, poeira estelar e faíscas douradas/ciano ascendentes + botão alado personalizado.
        /// - Negativo (Falha): moldura obsidiana/magma rachada, nebulosa carmesim suave, brasas vulcânicas
        ///   ascendentes e botão rubi forjado.
        /// </summary>
        private VisualElement BuildEnchantResultModalOverlay(EnchantResultModalData data)
        {
            bool ok = data.IsSuccess;
            bool pt = GameSettingsManager.CurrentLanguage == PlanetDiscover.Core.GameLanguage.BR
                   || GameSettingsManager.CurrentLanguage == PlanetDiscover.Core.GameLanguage.PT;
            var titleFont = CosmicNameStyle.DisplayFont;
            var bodyFont = PartyUiKit.BodyFont;

            // Modal amplo dando protagonismo total à imagem da arma (safe-area 108/108/108/92 preserva 100% dos testes EditMode)
            const float cardW = 1160f;
            const float cardH = 760f;

            var backdrop = new VisualElement { name = ok ? "enchant_result_modal_success_backdrop" : "enchant_result_modal_fail_backdrop" };
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0; backdrop.style.top = 0; backdrop.style.right = 0; backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = ok
                ? new Color(0f, 0f, 0f, 0.88f)
                : new Color(0.022f, 0.010f, 0.016f, 0.90f);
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

            // Camada AAA de fundo atrás do card: nebulosa volumétrica + anéis sutis de constelação + partículas GPU
            var bgVfx = new VisualElement { name = "enchant_result_backdrop_vfx", pickingMode = PickingMode.Ignore };
            bgVfx.style.position = Position.Absolute;
            bgVfx.style.left = 0; bgVfx.style.top = 0; bgVfx.style.right = 0; bgVfx.style.bottom = 0;
            bgVfx.style.alignItems = Align.Center;
            bgVfx.style.justifyContent = Justify.Center;
            bgVfx.style.overflow = Overflow.Hidden;
            BuildEnchantResultCosmicParticleBackdrop(bgVfx, cardW, cardH, ok);
            UpdateEnchantResultBackdropParticles(0.06f);
            backdrop.Add(bgVfx);
            _enchantResultBackdropVfx = bgVfx;

            var card = new VisualElement { name = ok ? "enchant_result_modal_card_success" : "enchant_result_modal_card_fail" };
            card.AddToClassList("pd-enchant-result-card");
            card.AddToClassList(ok ? "pd-enchant-result-card--success" : "pd-enchant-result-card--fail");
            card.style.width = cardW;
            card.style.height = cardH;
            card.style.maxWidth = Length.Percent(94);
            card.style.maxHeight = Length.Percent(93);
            card.style.position = Position.Relative;
            card.style.flexDirection = FlexDirection.Row;
            card.style.alignItems = Align.Stretch;
            card.style.justifyContent = Justify.SpaceBetween;
            card.style.paddingTop = 108;
            card.style.paddingBottom = 92;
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

            // Reflexo especular restrito ao vidro interno (nunca corta os cantos dourados da moldura!)
            var cardVfx = new VisualElement { name = "enchant_result_card_vfx", pickingMode = PickingMode.Ignore };
            cardVfx.style.position = Position.Absolute;
            cardVfx.style.left = 92; cardVfx.style.top = 92; cardVfx.style.right = 92; cardVfx.style.bottom = 86;
            cardVfx.style.overflow = Overflow.Hidden;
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

            Color auraCol = ok
                ? GetEnhanceStageAuraColor(data.NewLevel)
                : new Color(0.95f, 0.34f, 0.32f, 1f);
            bool hasRuneUnlock = data.UnlockedRuneSlot || data.UnlockedRuneSlotIndex > 0;
            bool hasAuraUnlock = !string.IsNullOrWhiteSpace(data.UnlockedAuraLabel);
            string displayWpnName = !string.IsNullOrWhiteSpace(data.WeaponName) ? data.WeaponName : "Arma Forjada";

            // =========================================================================
            // COLUNA ESQUERDA (~48%): PALCO HERO DO ITEM (IMAGEM ENORME 3D / 2D)
            // =========================================================================
            var heroCol = new VisualElement { name = "enchant_result_hero_stage", pickingMode = PickingMode.Ignore };
            heroCol.style.width = Length.Percent(47.5f);
            heroCol.style.position = Position.Relative;
            heroCol.style.alignItems = Align.Center;
            heroCol.style.justifyContent = Justify.Center;
            heroCol.style.overflow = Overflow.Hidden;
            heroCol.style.backgroundColor = ok
                ? new Color(0f, 0f, 0f, 0.62f)
                : new Color(0.056f, 0.020f, 0.028f, 0.62f);
            SetForgeBorder(heroCol, 1.25f, new Color(auraCol.r, auraCol.g, auraCol.b, 0.42f), 14f);

            // Halo radial suave de energia atrás do item
            var radialGlow = new VisualElement { pickingMode = PickingMode.Ignore };
            radialGlow.style.position = Position.Absolute;
            radialGlow.style.width = 310; radialGlow.style.height = 310;
            radialGlow.style.borderTopLeftRadius = 155; radialGlow.style.borderTopRightRadius = 155;
            radialGlow.style.borderBottomLeftRadius = 155; radialGlow.style.borderBottomRightRadius = 155;
            radialGlow.style.backgroundColor = new Color(auraCol.r, auraCol.g, auraCol.b, ok ? 0.12f : 0.10f);
            heroCol.Add(radialGlow);

            // Anel sagrado giratório atrás da arma
            var haloRingTex = Resources.Load<Texture2D>(ForgeSacredRingArtPath);
            if (haloRingTex != null)
            {
                var ringEl = new Image { image = haloRingTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                ringEl.name = "enchant_result_hero_ring";
                ringEl.style.position = Position.Absolute;
                ringEl.style.width = 380;
                ringEl.style.height = 380;
                ringEl.style.opacity = ok ? 0.85f : 0.34f;
                if (!ok)
                    ringEl.tintColor = new Color(1.00f, 0.42f, 0.34f, 1f);
                heroCol.Add(ringEl);
                _enchantResultHaloRing = ringEl;
            }
            else
            {
                _enchantResultHaloRing = null;
            }

            // Viewport 3D interativo gigante (fallback automático para arte 2D enorme 320x380!)
            VisualElement result3D = null;
            if (!string.IsNullOrEmpty(data.WeaponId))
            {
                var resOpts = Item3DViewportOptions.CreateDefault(ForgeResult3DOwnerKey, auraCol);
                resOpts.LightingPreset = Item3DLightingPreset.ForgeWarm;
                resOpts.Interactive = true;
                resOpts.ShowCompactToolbar = false;
                resOpts.ShowBadge = false;
                resOpts.ShowStudioBackdrop = false;
                resOpts.FillViewportCrop = true;
                resOpts.CircularClip = true;
                Item3DInspectionStage.UiHolderContext = null;
                result3D = Item3DViewportFactory.TryCreateInteractive3DViewport(data.WeaponId, resOpts);
            }

            if (result3D != null)
            {
                var res3DBox = new VisualElement { name = "enchant_result_item_visual", pickingMode = PickingMode.Position };
                res3DBox.style.width = 390;
                res3DBox.style.height = 390;
                res3DBox.style.maxWidth = Length.Percent(96);
                res3DBox.style.maxHeight = Length.Percent(86);
                res3DBox.style.alignItems = Align.Center;
                res3DBox.style.justifyContent = Justify.Center;
                res3DBox.Add(result3D);
                heroCol.Add(res3DBox);
                heroCol.pickingMode = PickingMode.Position;
            }
            else
            {
                Item3DInspectionStage.ReleaseOwnerIfExists(ForgeResult3DOwnerKey);
                var wpnTex = !string.IsNullOrEmpty(data.WeaponId)
                    ? SplitCharacterModalPanel.ResolveItemIconTexture(data.WeaponId)
                    : null;
                var imgWrap = new VisualElement { name = "enchant_result_item_visual", pickingMode = PickingMode.Ignore };
                imgWrap.style.width = 330;
                imgWrap.style.height = 380;
                imgWrap.style.maxWidth = Length.Percent(90);
                imgWrap.style.maxHeight = Length.Percent(78);
                imgWrap.style.alignItems = Align.Center;
                imgWrap.style.justifyContent = Justify.Center;
                if (wpnTex != null)
                {
                    var wImg = new Image { image = wpnTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    wImg.style.width = Length.Percent(100);
                    wImg.style.height = Length.Percent(100);
                    imgWrap.Add(wImg);
                }
                heroCol.Add(imgWrap);
            }

            // Placa compacta com nome da arma ancorada na base do palco hero
            var heroBadge = new VisualElement { pickingMode = PickingMode.Ignore };
            heroBadge.style.position = Position.Absolute;
            heroBadge.style.bottom = 14;
            heroBadge.style.flexDirection = FlexDirection.Row;
            heroBadge.style.alignItems = Align.Center;
            heroBadge.style.paddingLeft = 12; heroBadge.style.paddingRight = 12;
            heroBadge.style.paddingTop = 4; heroBadge.style.paddingBottom = 4;
            heroBadge.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.92f);
            SetForgeBorder(heroBadge, 1.2f, new Color(auraCol.r, auraCol.g, auraCol.b, 0.72f), 10f);

            var badgeGem = new VisualElement { pickingMode = PickingMode.Ignore };
            badgeGem.style.width = 6; badgeGem.style.height = 6;
            badgeGem.style.marginRight = 7;
            badgeGem.style.rotate = new Rotate(new Angle(45f, AngleUnit.Degree));
            badgeGem.style.backgroundColor = auraCol;
            heroBadge.Add(badgeGem);

            var wpnNameLbl = new Label($"{displayWpnName}  +{data.NewLevel}") { pickingMode = PickingMode.Ignore };
            wpnNameLbl.style.fontSize = 12f;
            wpnNameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            wpnNameLbl.style.letterSpacing = 0.5f;
            wpnNameLbl.style.color = new Color(0.99f, 0.95f, 0.84f);
            ApplyHubFont(wpnNameLbl, bodyFont);
            heroBadge.Add(wpnNameLbl);
            heroCol.Add(heroBadge);

            card.Add(heroCol);

            // =========================================================================
            // COLUNA DIREITA (~50%): CABEÇALHO COMPACTO, CHIPS, DESBLOQUEIOS & FECHAR
            // =========================================================================
            var infoCol = new VisualElement { pickingMode = PickingMode.Ignore };
            infoCol.style.width = Length.Percent(49.5f);
            infoCol.style.flexDirection = FlexDirection.Column;
            infoCol.style.justifyContent = Justify.Center;
            infoCol.style.alignItems = Align.Center;
            infoCol.style.paddingLeft = 10;
            infoCol.style.paddingRight = 4;

            // 1. Cabeçalho compacto e elegante
            var header = new VisualElement { pickingMode = PickingMode.Ignore };
            header.style.alignItems = Align.Center;
            header.style.width = Length.Percent(100);
            header.style.marginBottom = 14;
            header.style.flexShrink = 0;

            string kickerTxt = ok
                ? (hasRuneUnlock
                    ? (pt ? "SLOT DE RUNA DESBLOQUEADO" : "RUNE SLOT UNLOCKED")
                    : (hasAuraUnlock
                        ? (pt ? "NOVA AURA 3D DESBLOQUEADA" : "NEW 3D AURA UNLOCKED")
                        : (pt ? "ENCANTAMENTO CONCLUÍDO" : "ENCHANTMENT SUCCEEDED")))
                : (data.WasMissingMaterials
                    ? (pt ? "ITENS NECESSÁRIOS FALTANDO" : "MISSING REQUIRED ITEMS")
                    : (data.Regressed
                        ? (pt ? "REGRESSÃO CRÍTICA NA FORJA" : "CRITICAL FORGE REGRESSION")
                        : (pt ? "ENCANTAMENTO FALHOU" : "ENCHANTMENT FAILED")));

            Color accentLine = ok
                ? new Color(0.36f, 0.88f, 1.00f, 0.46f)
                : new Color(0.94f, 0.42f, 0.36f, 0.46f);
            Color accentGem = ok
                ? new Color(1.00f, 0.88f, 0.48f, 0.92f)
                : new Color(0.98f, 0.48f, 0.36f, 0.92f);

            var kickerRow = new VisualElement { name = "enchant_result_kicker_row", pickingMode = PickingMode.Ignore };
            kickerRow.style.flexDirection = FlexDirection.Row;
            kickerRow.style.alignItems = Align.Center;
            kickerRow.style.justifyContent = Justify.Center;
            kickerRow.style.marginBottom = 4;

            var lineL = new VisualElement { pickingMode = PickingMode.Ignore };
            lineL.style.width = 28; lineL.style.height = 1; lineL.style.backgroundColor = accentLine;
            var gemL = new VisualElement { pickingMode = PickingMode.Ignore };
            gemL.style.width = 4; gemL.style.height = 4; gemL.style.marginLeft = 6; gemL.style.marginRight = 8;
            gemL.style.rotate = new Rotate(new Angle(45f, AngleUnit.Degree));
            gemL.style.backgroundColor = accentGem;

            var kickerLbl = new Label(kickerTxt) { name = "enchant_result_kicker_label", pickingMode = PickingMode.Ignore };
            kickerLbl.style.fontSize = 9.2f;
            kickerLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            kickerLbl.style.letterSpacing = 2.0f;
            kickerLbl.style.color = ok ? new Color(0.56f, 0.94f, 1.00f) : new Color(0.96f, 0.66f, 0.60f);
            ApplyHubFont(kickerLbl, bodyFont);

            var gemR = new VisualElement { pickingMode = PickingMode.Ignore };
            gemR.style.width = 4; gemR.style.height = 4; gemR.style.marginLeft = 8; gemR.style.marginRight = 6;
            gemR.style.rotate = new Rotate(new Angle(45f, AngleUnit.Degree));
            gemR.style.backgroundColor = accentGem;
            var lineR = new VisualElement { pickingMode = PickingMode.Ignore };
            lineR.style.width = 28; lineR.style.height = 1; lineR.style.backgroundColor = accentLine;

            kickerRow.Add(lineL);
            kickerRow.Add(gemL);
            kickerRow.Add(kickerLbl);
            kickerRow.Add(gemR);
            kickerRow.Add(lineR);
            header.Add(kickerRow);

            string titleTxt = ok
                ? (pt ? $"ARMA ENCANTADA  +{data.NewLevel}" : $"WEAPON ENCHANTED  +{data.NewLevel}")
                : (data.WasMissingMaterials
                    ? (pt ? "ITENS INSUFICIENTES" : "INSUFFICIENT MATERIALS")
                    : (pt ? "FORJA INSTÁVEL" : "UNSTABLE FORGE"));
            var titleLbl = new Label(titleTxt) { name = "enchant_result_title_label", pickingMode = PickingMode.Ignore };
            titleLbl.style.fontSize = 18.5f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Normal;
            titleLbl.style.letterSpacing = 1.6f;
            titleLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            titleLbl.style.color = ok ? new Color(1.00f, 0.94f, 0.72f) : new Color(1.00f, 0.84f, 0.80f);
            titleLbl.style.unityTextOutlineWidth = 0.8f;
            titleLbl.style.unityTextOutlineColor = new Color(0.04f, 0.04f, 0.06f, 1f);
            titleLbl.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 1f),
                blurRadius = 8f,
                color = ok ? new Color(0.22f, 0.78f, 1.00f, 0.48f) : new Color(0.92f, 0.24f, 0.22f, 0.52f)
            };
            ApplyHubFont(titleLbl, titleFont);
            header.Add(titleLbl);
            infoCol.Add(header);

            // 2. Chips compactos de Nível e Bônus (sem caixas gigantes vazias)
            var chipsRow = new VisualElement { pickingMode = PickingMode.Ignore };
            chipsRow.style.flexDirection = FlexDirection.Row;
            chipsRow.style.width = Length.Percent(100);
            chipsRow.style.marginBottom = 10;

            if (ok)
            {
                int prevBonusPct = Mathf.RoundToInt(data.PrevDamageBonusPct > 0f || data.PrevLevel == 0
                    ? data.PrevDamageBonusPct * 100f
                    : (data.PrevMultiplier - 1f) * 100f);
                int newBonusPct = Mathf.RoundToInt(data.NewDamageBonusPct > 0f
                    ? data.NewDamageBonusPct * 100f
                    : (data.NewMultiplier - 1f) * 100f);
                int deltaPct = Math.Max(0, newBonusPct - prevBonusPct);

                chipsRow.Add(BuildEnchantStatChip(
                    pt ? "NÍVEL" : "LEVEL",
                    $"+{data.PrevLevel} → +{data.NewLevel}",
                    new Color(1.00f, 0.88f, 0.44f),
                    isFail: false,
                    marginRight: 8,
                    bodyFont: bodyFont));
                chipsRow.Add(BuildEnchantStatChip(
                    pt ? "DANO" : "DAMAGE",
                    $"+{prevBonusPct}% → +{newBonusPct}%" + (deltaPct > 0 ? $" (+{deltaPct}%)" : ""),
                    new Color(0.42f, 0.98f, 0.78f),
                    isFail: false,
                    marginRight: 0,
                    bodyFont: bodyFont));
            }
            else
            {
                chipsRow.Add(BuildEnchantStatChip(
                    data.Regressed
                        ? (pt ? "RECUADO" : "DROPPED")
                        : (pt ? "PRESERVADO" : "KEPT"),
                    data.Regressed ? $"+{data.PrevLevel} → +{data.NewLevel}" : $"+{data.NewLevel}",
                    data.Regressed ? new Color(1.00f, 0.56f, 0.52f) : new Color(1.00f, 0.84f, 0.64f),
                    isFail: true,
                    marginRight: 8,
                    bodyFont: bodyFont));

                string secondCap = data.WasMissingMaterials
                    ? (pt ? "MOTIVO" : "REASON")
                    : (data.NextFervorBonusPct > 0.001f
                        ? (pt ? "FERVOR" : "FERVOR")
                        : (pt ? "STATUS" : "STATUS"));
                string secondVal = data.WasMissingMaterials
                    ? (pt ? "FALTA MATERIAL" : "MISSING ITEMS")
                    : (data.NextFervorBonusPct > 0.001f
                        ? $"+{Mathf.RoundToInt(data.NextFervorBonusPct * 100f)}% PRÓX."
                        : (pt ? "NÃO APRIMORADO" : "NOT ENHANCED"));
                Color secondCol = data.NextFervorBonusPct > 0.001f && !data.WasMissingMaterials
                    ? new Color(1.00f, 0.86f, 0.38f)
                    : new Color(1.00f, 0.56f, 0.54f);

                chipsRow.Add(BuildEnchantStatChip(
                    secondCap,
                    secondVal,
                    secondCol,
                    isFail: true,
                    marginRight: 0,
                    bodyFont: bodyFont));
            }
            infoCol.Add(chipsRow);

            // 3. Painel compacto de Melhorias & Desbloqueios
            if (ok)
            {
                var unlocksBox = new VisualElement { name = "enchant_result_unlocks_box", pickingMode = PickingMode.Ignore };
                unlocksBox.style.width = Length.Percent(100);
                unlocksBox.style.paddingLeft = 12; unlocksBox.style.paddingRight = 12;
                unlocksBox.style.paddingTop = 9; unlocksBox.style.paddingBottom = 8;
                unlocksBox.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.88f);
                SetForgeBorder(unlocksBox, 1.0f, new Color(0.36f, 0.86f, 1.00f, 0.34f), 9f);
                unlocksBox.style.borderLeftWidth = 2.5f;
                unlocksBox.style.borderLeftColor = new Color(0.40f, 0.94f, 1.00f, 0.90f);

                var unlocksHdr = new Label(pt ? "MELHORIAS APLICADAS" : "APPLIED UPGRADES")
                {
                    pickingMode = PickingMode.Ignore
                };
                unlocksHdr.style.fontSize = 8.8f;
                unlocksHdr.style.unityFontStyleAndWeight = FontStyle.Bold;
                unlocksHdr.style.letterSpacing = 1.6f;
                unlocksHdr.style.color = new Color(0.62f, 0.92f, 1.00f);
                unlocksHdr.style.marginBottom = 6;
                ApplyHubFont(unlocksHdr, bodyFont);
                unlocksBox.Add(unlocksHdr);

                bool addedStatLine = false;
                if (data.NewEffectiveAtk > data.PrevEffectiveAtk)
                {
                    int dAtk = data.NewEffectiveAtk - data.PrevEffectiveAtk;
                    unlocksBox.Add(BuildEnchantResultUnlockRow(
                        pt ? "ATQ" : "ATK",
                        $"{data.PrevEffectiveAtk:N0} → {data.NewEffectiveAtk:N0} (+{dAtk:N0})",
                        new Color(0.42f, 0.98f, 0.76f),
                        new Color(0.06f, 0.22f, 0.18f, 0.92f),
                        bodyFont));
                    addedStatLine = true;
                }
                if (data.NewEffectiveMag > data.PrevEffectiveMag)
                {
                    int dMag = data.NewEffectiveMag - data.PrevEffectiveMag;
                    unlocksBox.Add(BuildEnchantResultUnlockRow(
                        "MAG",
                        $"{data.PrevEffectiveMag:N0} → {data.NewEffectiveMag:N0} (+{dMag:N0})",
                        new Color(0.56f, 0.86f, 1.00f),
                        new Color(0.06f, 0.18f, 0.30f, 0.92f),
                        bodyFont));
                    addedStatLine = true;
                }
                if (!addedStatLine)
                {
                    unlocksBox.Add(BuildEnchantResultUnlockRow(
                        pt ? "PODER" : "POWER",
                        $"×{data.PrevMultiplier:0.00} → ×{data.NewMultiplier:0.00}",
                        new Color(0.42f, 0.98f, 0.76f),
                        new Color(0.06f, 0.22f, 0.18f, 0.92f),
                        bodyFont));
                }

                if (hasRuneUnlock)
                {
                    int slotIdx = data.UnlockedRuneSlotIndex > 0
                        ? data.UnlockedRuneSlotIndex
                        : BlacksmithEnchantAndDismantleSystem.GetUnlockedRuneSlotsForEnhanceLevel(data.NewLevel);
                    unlocksBox.Add(BuildEnchantResultUnlockRow(
                        pt ? "RUNA" : "RUNE",
                        pt ? $"{slotIdx}º Slot liberado!" : $"Rune Slot #{slotIdx} unlocked!",
                        new Color(1.00f, 0.88f, 0.38f),
                        new Color(0.28f, 0.20f, 0.05f, 0.94f),
                        bodyFont));
                }

                if (hasAuraUnlock)
                {
                    unlocksBox.Add(BuildEnchantResultUnlockRow(
                        pt ? "AURA 3D" : "3D AURA",
                        data.UnlockedAuraLabel,
                        new Color(0.84f, 0.68f, 1.00f),
                        new Color(0.20f, 0.10f, 0.34f, 0.94f),
                        bodyFont));
                }

                if (data.NewTypeMasteryLevel > data.PrevTypeMasteryLevel)
                {
                    string plural = !string.IsNullOrWhiteSpace(data.WeaponKindPluralName) ? data.WeaponKindPluralName : "Armas";
                    float sharedPct = data.NewTypeMasteryLevel * 2.5f;
                    unlocksBox.Add(BuildEnchantResultUnlockRow(
                        pt ? "MAESTRIA" : "MASTERY",
                        pt ? $"{plural}: Nv. {data.PrevTypeMasteryLevel} → {data.NewTypeMasteryLevel} (+{sharedPct:0.#}%)"
                           : $"{plural}: Lv. {data.PrevTypeMasteryLevel} → {data.NewTypeMasteryLevel} (+{sharedPct:0.#}%)",
                        new Color(0.56f, 0.96f, 0.84f),
                        new Color(0.06f, 0.22f, 0.20f, 0.92f),
                        bodyFont));
                }

                infoCol.Add(unlocksBox);
            }
            else
            {
                var detailBox = new VisualElement { name = "enchant_result_detail_box", pickingMode = PickingMode.Ignore };
                detailBox.style.width = Length.Percent(100);
                detailBox.style.paddingLeft = 14; detailBox.style.paddingRight = 14;
                detailBox.style.paddingTop = 10; detailBox.style.paddingBottom = 10;
                detailBox.style.backgroundColor = new Color(0.11f, 0.05f, 0.07f, 0.86f);
                SetForgeBorder(detailBox, 1.0f, new Color(0.90f, 0.36f, 0.34f, 0.34f), 8f);
                detailBox.style.borderLeftWidth = 2.5f;
                detailBox.style.borderLeftColor = new Color(0.96f, 0.40f, 0.34f, 0.90f);

                var detailLbl = new Label(string.IsNullOrWhiteSpace(data.DetailMessage)
                    ? "A forja não conseguiu estabilizar o encantamento."
                    : data.DetailMessage) { pickingMode = PickingMode.Ignore };
                detailLbl.style.fontSize = 11f;
                detailLbl.style.unityFontStyleAndWeight = FontStyle.Normal;
                detailLbl.style.whiteSpace = WhiteSpace.Normal;
                detailLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                detailLbl.style.color = new Color(0.96f, 0.90f, 0.88f);
                ApplyHubFont(detailLbl, bodyFont);
                detailBox.Add(detailLbl);

                if (!data.WasMissingMaterials && data.NextFervorBonusPct > 0.001f)
                {
                    var fervorTip = new Label(pt
                        ? $"Fervor da Bigorna: +{Mathf.RoundToInt(data.NextFervorBonusPct * 100f)}% na próxima tentativa."
                        : $"Anvil Fervor: +{Mathf.RoundToInt(data.NextFervorBonusPct * 100f)}% on your next attempt.")
                    {
                        pickingMode = PickingMode.Ignore
                    };
                    fervorTip.style.fontSize = 10.5f;
                    fervorTip.style.unityFontStyleAndWeight = FontStyle.Bold;
                    fervorTip.style.whiteSpace = WhiteSpace.Normal;
                    fervorTip.style.unityTextAlign = TextAnchor.MiddleCenter;
                    fervorTip.style.color = new Color(1.00f, 0.88f, 0.44f);
                    fervorTip.style.marginTop = 5;
                    ApplyHubFont(fervorTip, bodyFont);
                    detailBox.Add(fervorTip);
                }

                infoCol.Add(detailBox);
            }

            // 4. Botão único, menor e proporcional de Fechar (sem botão X duplicado!)
            var closeBtn = new Button(CloseEnchantResultModal) { name = "btn_enchant_result_close" };
            closeBtn.AddToClassList("pd-enchant-close-btn");
            closeBtn.AddToClassList(ok ? "pd-enchant-close-btn--success" : "pd-enchant-close-btn--fail");
            closeBtn.style.width = ok ? 168 : 156;
            closeBtn.style.height = 38;
            closeBtn.style.flexShrink = 0;
            closeBtn.style.marginTop = 16;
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
            closeBtnLbl.style.fontSize = 10.5f;
            closeBtnLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            closeBtnLbl.style.letterSpacing = 2.0f;
            closeBtnLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            closeBtnLbl.style.color = ok ? new Color(1.00f, 0.97f, 0.86f) : new Color(0.98f, 0.90f, 0.88f);
            closeBtnLbl.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 1f),
                blurRadius = 4f,
                color = new Color(0f, 0f, 0f, 0.95f)
            };
            ApplyHubFont(closeBtnLbl, bodyFont);
            closeBtn.Add(closeBtnLbl);
            infoCol.Add(closeBtn);

            card.Add(infoCol);
            backdrop.Add(card);
            return backdrop;
        }

        private static VisualElement BuildEnchantResultUnlockRow(string badgeText, string description, Color accentCol, Color badgeBgCol, Font bodyFont)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 4;

            var pill = new Label(badgeText) { pickingMode = PickingMode.Ignore };
            pill.style.flexShrink = 0;
            pill.style.minWidth = 66;
            pill.style.marginRight = 8;
            pill.style.fontSize = 8.5f;
            pill.style.unityFontStyleAndWeight = FontStyle.Bold;
            pill.style.letterSpacing = 0.8f;
            pill.style.unityTextAlign = TextAnchor.MiddleCenter;
            pill.style.color = accentCol;
            pill.style.backgroundColor = badgeBgCol;
            pill.style.paddingLeft = 6; pill.style.paddingRight = 6;
            pill.style.paddingTop = 2; pill.style.paddingBottom = 2;
            SetForgeBorder(pill, 1f, new Color(accentCol.r, accentCol.g, accentCol.b, 0.56f), 4f);
            ApplyHubFont(pill, bodyFont);
            row.Add(pill);

            var txt = new Label(description) { pickingMode = PickingMode.Ignore };
            txt.style.flexGrow = 1;
            txt.style.minWidth = 0;
            txt.style.fontSize = 10.8f;
            txt.style.unityFontStyleAndWeight = FontStyle.Bold;
            txt.style.color = new Color(0.95f, 0.97f, 1.00f);
            txt.style.whiteSpace = WhiteSpace.Normal;
            ApplyHubFont(txt, bodyFont);
            row.Add(txt);

            return row;
        }

        private static VisualElement BuildEnchantStatChip(string caption, string value, Color valueColor, bool isFail, float marginRight, Font bodyFont = null)
        {
            var chip = new VisualElement { pickingMode = PickingMode.Ignore };
            chip.AddToClassList("pd-enchant-stat-chip");
            if (isFail) chip.AddToClassList("pd-enchant-stat-chip--fail");
            chip.style.flexGrow = 1;
            chip.style.flexBasis = 0;
            chip.style.paddingTop = 6;
            chip.style.paddingBottom = 6;
            chip.style.paddingLeft = 8;
            chip.style.paddingRight = 8;
            chip.style.minHeight = 0;
            chip.style.marginRight = marginRight;

            var capLbl = new Label(caption) { pickingMode = PickingMode.Ignore };
            capLbl.style.fontSize = 8.2f;
            capLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            capLbl.style.letterSpacing = 1.2f;
            capLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            capLbl.style.color = isFail ? new Color(0.88f, 0.68f, 0.66f) : new Color(0.68f, 0.84f, 0.96f);
            capLbl.style.marginBottom = 2;
            ApplyHubFont(capLbl, bodyFont);
            chip.Add(capLbl);

            var valLbl = new Label(value) { pickingMode = PickingMode.Ignore };
            valLbl.style.fontSize = 11.5f;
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
            backdrop.style.backgroundColor = new Color(0f, 0f, 0f, 0.84f);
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
            card.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.99f);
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
            Color dismantleItemCol = GetDismantleTierColor(ItemCatalog.Get(data.ItemId), data.Tier);
            var itemBox = new VisualElement();
            itemBox.style.flexDirection = FlexDirection.Row;
            itemBox.style.alignItems = Align.Center;
            itemBox.style.backgroundColor = new Color(0.032f, 0.032f, 0.032f, 0.96f);
            SetForgeBorder(itemBox, 1.4f, dismantleItemCol, 10f);
            itemBox.style.paddingLeft = 16; itemBox.style.paddingRight = 16;
            itemBox.style.paddingTop = 12; itemBox.style.paddingBottom = 12;
            itemBox.style.marginBottom = 16;

            var itemThumb = new VisualElement();
            itemThumb.style.width = 96; itemThumb.style.height = 96;
            itemThumb.style.marginRight = 16;
            itemThumb.style.flexShrink = 0;
            itemThumb.style.backgroundColor = new Color(0f, 0f, 0f, 1f);
            itemThumb.style.paddingLeft = 6; itemThumb.style.paddingRight = 6;
            itemThumb.style.paddingTop = 6; itemThumb.style.paddingBottom = 6;
            SetForgeBorder(itemThumb, 1.6f, dismantleItemCol, 10f);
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
            box.style.backgroundColor = new Color(0.032f, 0.032f, 0.032f, 0.98f);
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
            backdrop.style.backgroundColor = new Color(0f, 0f, 0f, 0.88f);
            backdrop.style.alignItems = Align.Center;
            backdrop.style.justifyContent = Justify.Center;

            var titleFont = CosmicNameStyle.DisplayFont;
            var bodyFont = PartyUiKit.BodyFont;

            var card = new VisualElement();
            bool isDwarfVendor = IsActiveVendorDwarf();
            bool isMissionActive = isDwarfVendor
                && _session?.Journey != null
                && _session.Journey.Chapter02Completed
                && _session.Journey.DwarfForgeMission == DwarfForgeMissionStage.GoToForgeAndLearn;

            card.style.width = 940;
            card.style.maxWidth = Length.Percent(94);
            card.style.maxHeight = Length.Percent(92);
            card.style.overflow = Overflow.Hidden;
            card.style.paddingLeft = 24; card.style.paddingRight = 24;
            card.style.paddingTop = 18; card.style.paddingBottom = 18;
            card.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.99f);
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

            string quoteAuthor = isDwarfVendor ? "O Anão Ferreiro" : ResolveActiveVendorDisplayName();
            var quote = new Label($"\"Simples e direto na bigorna: traga os 4 itens necessários, veja sua Probabilidade de Sucesso e clique em ENCANTAR ARMA! Cada falha aumenta +10% na próxima chance pelo Fervor da Bigorna!\" — {quoteAuthor}");
            quote.style.fontSize = 12;
            quote.style.color = new Color(0.84f, 0.92f, 0.98f);
            quote.style.unityTextAlign = TextAnchor.MiddleCenter;
            quote.style.whiteSpace = WhiteSpace.Normal;
            quote.style.marginBottom = 10;
            ApplyHubFont(quote, bodyFont);
            card.Add(quote);

            // 4 Passos Práticos: Como Funciona o Encantamento AAA (+0 -> +17)
            var howGrid = new VisualElement();
            howGrid.style.flexDirection = FlexDirection.Row;
            howGrid.style.flexWrap = Wrap.Wrap;
            howGrid.style.justifyContent = Justify.SpaceBetween;
            howGrid.style.marginBottom = 10;

            howGrid.Add(BuildForgeRuleStepCard(
                "1. ITENS NECESSÁRIOS & CHANCE (+0 → +17)",
                "Escolha a arma, confira os 4 itens necessários (Pó de Estrela, SOB, Metais e Minerais) e a Probabilidade de Sucesso, e clique em ENCANTAR ARMA — sem barreira de XP!",
                new Color(1.00f, 0.82f, 0.30f)));
            howGrid.Add(BuildForgeRuleStepCard(
                "2. PROTEÇÃO & FERVOR DA BIGORNA",
                "De +1 até +4 é 100% garantido e +5/+6 nunca regridem. Se falhar, o Fervor da Bigorna soma +10% de chance extra a cada tentativa até chegar a 100% garantido!",
                new Color(0.32f, 0.88f, 1.00f)));
            howGrid.Add(BuildForgeRuleStepCard(
                "3. RUNAS, AURAS 3D & RESULTADO",
                "Ao encantar, o modal mostra tudo que subiu (ATQ, MAG, % de Dano) e o que foi liberado: 6 Slots de Runa (+2/+4/+6/+8/+10/+11) e Auras 3D na lâmina (+2/+5/+8/+11)!",
                new Color(0.72f, 0.54f, 1.00f)));
            howGrid.Add(BuildForgeRuleStepCard(
                "4. MAESTRIA, GEMAS (2→1) & DESMONTAR",
                "Subir armas eleva também a Maestria passiva daquele tipo. Funda 2 Gemas iguais em GEMAS & RUNAS e desmonte equipamentos sobrando para ganhar Metais e Minerais!",
                new Color(0.30f, 0.92f, 0.66f)));
            card.Add(howGrid);

            // Banner 16:9 da Arte Oficial do Anão explicando as 4 espadas (Preta -> Meio Colorida -> Colorida -> Divina!)
            var artFrame = new VisualElement();
            artFrame.style.height = 176;
            artFrame.style.flexShrink = 1;
            artFrame.style.backgroundColor = new Color(0f, 0f, 0f, 0.95f);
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

            stagesRow.Add(BuildGlowStageBadge("+0 / +1", "AÇO PURO", "100% garantido · +6% Dano", new Color(0.36f, 0.38f, 0.44f)));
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
            box.style.backgroundColor = new Color(0.032f, 0.032f, 0.032f, 0.96f);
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
            int consecutiveFails = rec != null ? rec.ConsecutiveFails : 0;
            var cost = !string.IsNullOrEmpty(_selectedForgeWeaponId) ? BlacksmithEnchantAndDismantleSystem.GetUpgradeCost(_selectedForgeWeaponId, curLv) : null;
            int unlockedRunes = BlacksmithEnchantAndDismantleSystem.GetUnlockedRuneSlotsForEnhanceLevel(curLv);
            int reqTier = targetDef != null ? Math.Max(1, (int)targetDef.RarityTier) : 1;
            float baseChance = cost != null ? cost.SuccessChance : 1f;
            float fervorBonus = cost != null ? BlacksmithEnchantAndDismantleSystem.GetFervorBonusChance(consecutiveFails) : 0f;
            float effectiveChance = cost != null ? BlacksmithEnchantAndDismantleSystem.GetEffectiveSuccessChance(baseChance, consecutiveFails) : 1f;

            // Layout 3 Colunas AAA simplificado (Esquerda: Inventário + Atributos | Centro: Probabilidade + Altar 3D + Encantar | Direita: 4 Itens Necessários + Guia)
            var columns = new VisualElement();
            columns.style.flexDirection = FlexDirection.Row;
            columns.style.flexGrow = 1;
            columns.style.flexShrink = 1;
            columns.style.minHeight = 0;

            var cardBorderCol = new Color(0.34f, 0.52f, 0.68f, 0.88f);
            var cardBgCol = new Color(0.024f, 0.024f, 0.024f, 1.0f);
            var cyanAccent = new Color(0.34f, 0.88f, 1.0f);
            var goldAccent = new Color(0.98f, 0.85f, 0.36f);

            // =========================================================================
            // COLUNA 1 (ESQUERDA — 26%): INVENTÁRIO DE ARMAS + ATRIBUTOS & MARCOS (+2..+11)
            // =========================================================================
            var leftCol = new VisualElement();
            leftCol.style.width = Length.Percent(26);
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
            Color histRoseColor = new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            for (int i = 0; i < minGridSlots; i++)
            {
                string wId = i < candidateIds.Count ? candidateIds[i] : null;
                var wDef = !string.IsNullOrEmpty(wId) ? ItemCatalog.Get(wId) : null;
                bool wHist = wDef != null && wDef.IsHistorical;
                bool isSel = !string.IsNullOrEmpty(wId) && string.Equals(wId, _selectedForgeWeaponId, StringComparison.OrdinalIgnoreCase);
                bool isEquipped = !string.IsNullOrEmpty(wId) && hero != null && string.Equals(wId, hero.EquippedWeaponId, StringComparison.OrdinalIgnoreCase);
                int lv = !string.IsNullOrEmpty(wId) ? (_session?.WeaponEnchants?.GetEnhanceLevel(wId) ?? 0) : 0;

                var slot = new VisualElement();
                slot.style.width = 84;
                slot.style.height = 84;
                slot.style.marginRight = 6;
                slot.style.marginBottom = 6;
                slot.style.backgroundColor = !string.IsNullOrEmpty(wId) ? new Color(0f, 0f, 0f, 1.0f) : new Color(0f, 0f, 0f, 1.0f);
                slot.style.alignItems = Align.Center;
                slot.style.justifyContent = Justify.Center;
                slot.style.position = Position.Relative;
                slot.style.overflow = Overflow.Hidden;
                slot.style.paddingLeft = 5; slot.style.paddingRight = 5;
                slot.style.paddingTop = 5; slot.style.paddingBottom = 5;
                Color slotBorder = isSel
                    ? (wHist ? histRoseColor : cyanAccent)
                    : (wHist
                        ? new Color(histRoseColor.r, histRoseColor.g, histRoseColor.b, 0.78f)
                        : new Color(0.24f, 0.34f, 0.46f, 0.85f));
                SetForgeBorder(slot, isSel ? 2.4f : (wHist ? 1.6f : 1.2f), slotBorder, 8f);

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
                        lvTag.style.right = 3; lvTag.style.bottom = 3;
                        lvTag.style.fontSize = 10f;
                        lvTag.style.unityFontStyleAndWeight = FontStyle.Bold;
                        lvTag.style.color = goldAccent;
                        lvTag.style.backgroundColor = new Color(0f, 0f, 0f, 0.82f);
                        lvTag.style.paddingLeft = 4; lvTag.style.paddingRight = 4;
                        lvTag.style.borderTopLeftRadius = 3; lvTag.style.borderTopRightRadius = 3;
                        lvTag.style.borderBottomLeftRadius = 3; lvTag.style.borderBottomRightRadius = 3;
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
                        eqTag.style.color = wHist ? histRoseColor : cyanAccent;
                        eqTag.style.backgroundColor = new Color(0f, 0f, 0f, 0.78f);
                        eqTag.style.paddingLeft = 2; eqTag.style.paddingRight = 2;
                        slot.Add(eqTag);
                    }
                    if (!isEquipped && wDef != null && hero != null)
                    {
                        EquipmentSlot forgeCompareSlot = wDef.EquipSlot == EquipmentSlot.Shield
                            ? EquipmentSlot.Shield
                            : EquipmentSlot.Weapon;
                        SplitCharacterModalPanel.TryAttachEquipComparisonArrow(
                            slot,
                            wDef,
                            hero,
                            isLargeTile: false,
                            compareSlot: forgeCompareSlot);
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

            // Card Inferior Esquerdo: Status Efetivos da Arma + Marcos (+2 → +11)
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

            bool targetIsHistorical = targetDef != null && targetDef.IsHistorical;
            Color targetColor = targetIsHistorical ? histRoseColor : cyanAccent;

            var selThumb = new VisualElement();
            selThumb.style.width = 80; selThumb.style.height = 80;
            selThumb.style.flexShrink = 0;
            selThumb.style.marginRight = 10;
            selThumb.style.backgroundColor = Color.black;
            selThumb.style.alignItems = Align.Center;
            selThumb.style.justifyContent = Justify.Center;
            selThumb.style.paddingLeft = 4; selThumb.style.paddingRight = 4;
            selThumb.style.paddingTop = 4; selThumb.style.paddingBottom = 4;
            SetForgeBorder(selThumb, 2.0f, targetColor, 6f);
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
            detName.style.color = targetIsHistorical ? histRoseColor : new Color(0.56f, 0.92f, 1.0f);
            detName.style.whiteSpace = WhiteSpace.Normal;
            detMeta.Add(detName);

            int nextLvPreview = Math.Min(BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel, curLv + 1);
            float curMult = BlacksmithEnchantAndDismantleSystem.GetDamageBonusMultiplier(curLv);
            float nextMult = BlacksmithEnchantAndDismantleSystem.GetDamageBonusMultiplier(nextLvPreview);
            int curBonusPct = Mathf.RoundToInt((curMult - 1f) * 100f);
            int nextBonusPct = Mathf.RoundToInt((nextMult - 1f) * 100f);
            int baseAtk = targetDef?.BonusAtk ?? 0;
            int baseMag = targetDef?.BonusMag ?? 0;
            int curEffAtk = BlacksmithEnchantAndDismantleSystem.ComputeEffectiveWeaponStat(baseAtk, curLv);
            int nextEffAtk = BlacksmithEnchantAndDismantleSystem.ComputeEffectiveWeaponStat(baseAtk, nextLvPreview);
            int curEffMag = BlacksmithEnchantAndDismantleSystem.ComputeEffectiveWeaponStat(baseMag, curLv);
            int nextEffMag = BlacksmithEnchantAndDismantleSystem.ComputeEffectiveWeaponStat(baseMag, nextLvPreview);

            var statGrid = new VisualElement();
            statGrid.style.flexDirection = FlexDirection.Row;
            statGrid.style.justifyContent = Justify.SpaceBetween;
            statGrid.style.marginTop = 4;

            var statColL = new VisualElement();
            statColL.style.flexGrow = 1;
            statColL.Add(MakeForgeStatLine(
                baseAtk > 0 ? (cost != null ? $"ATQ: {curEffAtk} → {nextEffAtk}" : $"ATQ: {curEffAtk}") : "ATQ: —",
                baseAtk > 0 ? new Color(0.92f, 0.96f, 1.00f) : new Color(0.56f, 0.62f, 0.70f)));
            statColL.Add(MakeForgeStatLine(
                baseMag > 0 ? (cost != null ? $"MAG: {curEffMag} → {nextEffMag}" : $"MAG: {curEffMag}") : "MAG: —",
                baseMag > 0 ? new Color(0.76f, 0.90f, 1.00f) : new Color(0.56f, 0.62f, 0.70f)));
            statColL.Add(MakeForgeStatLine(
                cost != null ? $"Dano: +{curBonusPct}% → +{nextBonusPct}%" : $"Dano: +{curBonusPct}% (MÁX)",
                new Color(0.42f, 0.96f, 0.72f)));

            var statColR = new VisualElement();
            statColR.style.flexGrow = 1;
            statColR.Add(MakeForgeStatLine($"Tipo: {masterySnap.WeaponKindDisplayName}", new Color(0.98f, 0.86f, 0.42f)));
            statColR.Add(MakeForgeStatLine($"Runas: {unlockedRunes}/6 · T{reqTier}", cyanAccent));
            statColR.Add(MakeForgeStatLine($"Maestria: Nv.{masterySnap.TypeMasteryLevel}/{BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel}", new Color(0.76f, 0.64f, 1.00f)));

            statGrid.Add(statColL);
            statGrid.Add(statColR);
            detMeta.Add(statGrid);
            detTop.Add(detMeta);
            detailCard.Add(detTop);

            // Faixa Marcos (+2 -> +4 -> +6 -> +8 -> +10 -> +11) de desbloqueio das 6 Runas & Auras 3D
            var prevTitle = new Label("Marcos · Runas & Auras 3D (+2 → +11)");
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
                mBox.style.height = 60;
                mBox.style.backgroundColor = open ? new Color(0.06f, 0.06f, 0.06f, 1.0f) : new Color(0f, 0f, 0f, 1.0f);
                mBox.style.alignItems = Align.Center;
                mBox.style.justifyContent = Justify.Center;
                SetForgeBorder(mBox, open ? 1.5f : 1f, open ? GetEnhanceStageAuraColor(milestones[i]) : new Color(0.24f, 0.34f, 0.46f, 0.75f), 5f);

                var pTex = wpnPreviewTex ?? runeTex;
                if (pTex != null)
                {
                    var img = new Image { image = pTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    img.style.width = 34; img.style.height = 34;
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
            // COLUNA 2 (CENTRO — ~44%): PROBABILIDADE DE SUCESSO + ALTAR 3D + ENCANTAR ARMA
            // =========================================================================
            var centerCol = new VisualElement();
            centerCol.style.flexGrow = 1;
            centerCol.style.flexShrink = 1;
            centerCol.style.minWidth = 380;
            centerCol.style.minHeight = 0;
            centerCol.style.flexDirection = FlexDirection.Column;
            centerCol.style.marginRight = 12;

            // Topo AAA: Painel Limpo de PROBABILIDADE + FERVOR + RISCO + PRÓXIMOS GANHOS (ZERO barras de XP confusas!)
            var altarHeaderCard = new VisualElement { name = "BlacksmithEnchantChanceHeader" };
            altarHeaderCard.style.flexShrink = 0;
            altarHeaderCard.style.backgroundColor = cardBgCol;
            altarHeaderCard.style.paddingLeft = 14; altarHeaderCard.style.paddingRight = 14;
            altarHeaderCard.style.paddingTop = 10; altarHeaderCard.style.paddingBottom = 10;
            altarHeaderCard.style.marginBottom = 8;
            altarHeaderCard.style.alignItems = Align.Stretch;
            SetForgeBorder(altarHeaderCard, 1.4f, cardBorderCol, 8f);

            var hdrTopRow = new VisualElement { pickingMode = PickingMode.Ignore };
            hdrTopRow.style.flexDirection = FlexDirection.Row;
            hdrTopRow.style.alignItems = Align.Center;
            hdrTopRow.style.justifyContent = Justify.SpaceBetween;
            hdrTopRow.style.marginBottom = 6;

            var altarTitle = new Label("ALTAR DE ENCANTAMENTO") { pickingMode = PickingMode.Ignore };
            altarTitle.style.fontSize = 13f;
            altarTitle.style.unityFontStyleAndWeight = FontStyle.Normal;
            altarTitle.style.letterSpacing = 1.4f;
            altarTitle.style.color = new Color(1.00f, 0.91f, 0.62f);
            ApplyHubFont(altarTitle, forgeTitleFont);
            hdrTopRow.Add(altarTitle);

            var stepPill = new Label(cost != null
                ? $"+{curLv}  →  +{cost.TargetLevel}"
                : $"★ NÍVEL MÁXIMO +{BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel}")
            {
                pickingMode = PickingMode.Ignore
            };
            stepPill.style.fontSize = 11.5f;
            stepPill.style.unityFontStyleAndWeight = FontStyle.Bold;
            stepPill.style.letterSpacing = 0.8f;
            stepPill.style.color = cost != null ? new Color(1.00f, 0.90f, 0.46f) : new Color(0.46f, 0.98f, 0.78f);
            stepPill.style.backgroundColor = new Color(0.028f, 0.028f, 0.028f, 0.96f);
            stepPill.style.paddingLeft = 9; stepPill.style.paddingRight = 9;
            stepPill.style.paddingTop = 2; stepPill.style.paddingBottom = 2;
            SetForgeBorder(stepPill, 1f, new Color(0.98f, 0.84f, 0.36f, 0.56f), 5f);
            ApplyHubFont(stepPill, forgeBodyFont);
            hdrTopRow.Add(stepPill);
            altarHeaderCard.Add(hdrTopRow);

            if (cost != null)
            {
                Color chanceCol = effectiveChance >= 0.999f
                    ? new Color(0.36f, 0.98f, 0.72f)
                    : (effectiveChance >= 0.60f
                        ? new Color(0.42f, 0.92f, 1.00f)
                        : (effectiveChance >= 0.30f
                            ? new Color(1.00f, 0.84f, 0.36f)
                            : new Color(1.00f, 0.56f, 0.44f)));

                var chanceMidRow = new VisualElement { pickingMode = PickingMode.Ignore };
                chanceMidRow.style.flexDirection = FlexDirection.Row;
                chanceMidRow.style.alignItems = Align.Center;
                chanceMidRow.style.justifyContent = Justify.SpaceBetween;
                chanceMidRow.style.marginBottom = 6;

                var chanceLeft = new VisualElement { pickingMode = PickingMode.Ignore };
                chanceLeft.style.flexDirection = FlexDirection.Row;
                chanceLeft.style.alignItems = Align.Center;

                var chanceCapWrap = new VisualElement { pickingMode = PickingMode.Ignore };
                chanceCapWrap.style.marginRight = 10;

                var chanceCap = new Label("PROBABILIDADE DE SUCESSO") { pickingMode = PickingMode.Ignore };
                chanceCap.style.fontSize = 9f;
                chanceCap.style.unityFontStyleAndWeight = FontStyle.Bold;
                chanceCap.style.letterSpacing = 1.2f;
                chanceCap.style.color = new Color(0.68f, 0.82f, 0.94f);
                ApplyHubFont(chanceCap, forgeBodyFont);
                chanceCapWrap.Add(chanceCap);

                var chanceValRow = new VisualElement { pickingMode = PickingMode.Ignore };
                chanceValRow.style.flexDirection = FlexDirection.Row;
                chanceValRow.style.alignItems = Align.Center;

                var chanceValLbl = new Label($"{effectiveChance * 100f:0.#}%")
                {
                    name = "forge_success_chance_value",
                    pickingMode = PickingMode.Ignore
                };
                chanceValLbl.style.fontSize = 23f;
                chanceValLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                chanceValLbl.style.color = chanceCol;
                chanceValLbl.style.marginRight = 8;
                ApplyHubFont(chanceValLbl, forgeBodyFont);
                chanceValRow.Add(chanceValLbl);

                if (fervorBonus > 0.001f)
                {
                    var fervorBadge = new Label($"+{Mathf.RoundToInt(fervorBonus * 100f)}% FERVOR")
                    {
                        name = "forge_fervor_bonus_pill",
                        pickingMode = PickingMode.Ignore
                    };
                    fervorBadge.style.fontSize = 10f;
                    fervorBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
                    fervorBadge.style.letterSpacing = 0.7f;
                    fervorBadge.style.color = new Color(1.00f, 0.90f, 0.42f);
                    fervorBadge.style.backgroundColor = new Color(0.28f, 0.20f, 0.04f, 0.96f);
                    fervorBadge.style.paddingLeft = 7; fervorBadge.style.paddingRight = 7;
                    fervorBadge.style.paddingTop = 2; fervorBadge.style.paddingBottom = 2;
                    SetForgeBorder(fervorBadge, 1f, new Color(1.00f, 0.84f, 0.32f, 0.70f), 5f);
                    ApplyHubFont(fervorBadge, forgeBodyFont);
                    chanceValRow.Add(fervorBadge);
                }
                chanceCapWrap.Add(chanceValRow);
                chanceLeft.Add(chanceCapWrap);
                chanceMidRow.Add(chanceLeft);

                // Pílula transparente de Risco / Proteção
                string riskLabelTxt = BlacksmithEnchantAndDismantleSystem.GetRiskSummaryLabel(cost, consecutiveFails);
                bool hasDropRisk = effectiveChance < 0.9999f && cost.RegressionChance > 0.0001f;
                bool isGuaranteed = effectiveChance >= 0.9999f;
                Color riskColor = isGuaranteed
                    ? new Color(0.44f, 0.98f, 0.76f)
                    : (hasDropRisk ? new Color(1.00f, 0.62f, 0.56f) : new Color(0.56f, 0.90f, 1.00f));
                Color riskBg = isGuaranteed
                    ? new Color(0.05f, 0.24f, 0.16f, 0.94f)
                    : (hasDropRisk ? new Color(0.30f, 0.08f, 0.10f, 0.94f) : new Color(0.06f, 0.16f, 0.28f, 0.94f));

                var riskPill = new Label(riskLabelTxt) { name = "forge_risk_pill", pickingMode = PickingMode.Ignore };
                riskPill.style.fontSize = 10f;
                riskPill.style.unityFontStyleAndWeight = FontStyle.Bold;
                riskPill.style.letterSpacing = 0.7f;
                riskPill.style.color = riskColor;
                riskPill.style.backgroundColor = riskBg;
                riskPill.style.paddingLeft = 9; riskPill.style.paddingRight = 9;
                riskPill.style.paddingTop = 4; riskPill.style.paddingBottom = 4;
                SetForgeBorder(riskPill, 1f, new Color(riskColor.r, riskColor.g, riskColor.b, 0.56f), 6f);
                ApplyHubFont(riskPill, forgeBodyFont);
                chanceMidRow.Add(riskPill);
                altarHeaderCard.Add(chanceMidRow);

                // Barra visual de probabilidade (Base + Fervor dourado)
                var probTrack = new VisualElement { pickingMode = PickingMode.Ignore };
                probTrack.style.height = 8;
                probTrack.style.width = Length.Percent(100);
                probTrack.style.flexDirection = FlexDirection.Row;
                probTrack.style.backgroundColor = new Color(0f, 0f, 0f, 0.98f);
                probTrack.style.borderTopLeftRadius = 4; probTrack.style.borderTopRightRadius = 4;
                probTrack.style.borderBottomLeftRadius = 4; probTrack.style.borderBottomRightRadius = 4;
                probTrack.style.overflow = Overflow.Hidden;
                probTrack.style.marginBottom = 7;

                float basePctFill = Mathf.Clamp01(baseChance) * 100f;
                float fervorPctFill = Mathf.Clamp01(effectiveChance - baseChance) * 100f;
                var baseFill = new VisualElement { pickingMode = PickingMode.Ignore };
                baseFill.style.height = Length.Percent(100);
                baseFill.style.width = Length.Percent(basePctFill);
                baseFill.style.backgroundColor = chanceCol;
                probTrack.Add(baseFill);

                if (fervorPctFill > 0.1f)
                {
                    var fervorFill = new VisualElement { pickingMode = PickingMode.Ignore };
                    fervorFill.style.height = Length.Percent(100);
                    fervorFill.style.width = Length.Percent(fervorPctFill);
                    fervorFill.style.backgroundColor = new Color(1.00f, 0.84f, 0.28f, 1.0f);
                    probTrack.Add(fervorFill);
                }
                altarHeaderCard.Add(probTrack);

                // Faixa Preview 1-linha: o que sobe e o que libera ao vencer este encantamento!
                var previewStrip = new VisualElement { name = "forge_next_level_preview_strip", pickingMode = PickingMode.Ignore };
                previewStrip.style.flexDirection = FlexDirection.Row;
                previewStrip.style.flexWrap = Wrap.Wrap;
                previewStrip.style.alignItems = Align.Center;
                previewStrip.style.justifyContent = Justify.Center;
                previewStrip.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.92f);
                previewStrip.style.paddingLeft = 8; previewStrip.style.paddingRight = 8;
                previewStrip.style.paddingTop = 5; previewStrip.style.paddingBottom = 5;
                SetForgeBorder(previewStrip, 1f, new Color(0.26f, 0.44f, 0.62f, 0.42f), 6f);

                int deltaDmgPct = Math.Max(0, nextBonusPct - curBonusPct);
                string nextStatsSummary = $"Ao vencer:  Dano +{curBonusPct}% → +{nextBonusPct}% (+{deltaDmgPct}%)";
                if (nextEffAtk > curEffAtk) nextStatsSummary += $"  ·  ATQ +{nextEffAtk - curEffAtk}";
                if (nextEffMag > curEffMag) nextStatsSummary += $"  ·  MAG +{nextEffMag - curEffMag}";

                var prevStatLbl = new Label(nextStatsSummary) { pickingMode = PickingMode.Ignore };
                prevStatLbl.style.fontSize = 11f;
                prevStatLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                prevStatLbl.style.color = new Color(0.76f, 0.96f, 0.88f);
                prevStatLbl.style.marginRight = 6;
                ApplyHubFont(prevStatLbl, forgeBodyFont);
                previewStrip.Add(prevStatLbl);

                if (cost.UnlocksRuneSlotIndex > 0)
                {
                    var runeUnlockPill = new Label($"★ LIBERA {cost.UnlocksRuneSlotIndex}ª RUNA") { pickingMode = PickingMode.Ignore };
                    runeUnlockPill.style.fontSize = 9.5f;
                    runeUnlockPill.style.unityFontStyleAndWeight = FontStyle.Bold;
                    runeUnlockPill.style.color = new Color(1.00f, 0.90f, 0.42f);
                    runeUnlockPill.style.backgroundColor = new Color(0.28f, 0.20f, 0.04f, 0.96f);
                    runeUnlockPill.style.paddingLeft = 6; runeUnlockPill.style.paddingRight = 6;
                    runeUnlockPill.style.paddingTop = 1; runeUnlockPill.style.paddingBottom = 1;
                    runeUnlockPill.style.marginLeft = 4;
                    SetForgeBorder(runeUnlockPill, 1f, new Color(1.00f, 0.84f, 0.34f, 0.68f), 4f);
                    ApplyHubFont(runeUnlockPill, forgeBodyFont);
                    previewStrip.Add(runeUnlockPill);
                }

                string nextAura = BlacksmithEnchantAndDismantleSystem.GetAuraMilestoneUnlockedAtLevel(cost.TargetLevel);
                if (!string.IsNullOrEmpty(nextAura))
                {
                    var auraUnlockPill = new Label("★ LIBERA AURA 3D") { pickingMode = PickingMode.Ignore };
                    auraUnlockPill.style.fontSize = 9.5f;
                    auraUnlockPill.style.unityFontStyleAndWeight = FontStyle.Bold;
                    auraUnlockPill.style.color = new Color(0.86f, 0.72f, 1.00f);
                    auraUnlockPill.style.backgroundColor = new Color(0.055f, 0.055f, 0.055f, 0.96f);
                    auraUnlockPill.style.paddingLeft = 6; auraUnlockPill.style.paddingRight = 6;
                    auraUnlockPill.style.paddingTop = 1; auraUnlockPill.style.paddingBottom = 1;
                    auraUnlockPill.style.marginLeft = 4;
                    SetForgeBorder(auraUnlockPill, 1f, new Color(0.76f, 0.56f, 1.00f, 0.68f), 4f);
                    ApplyHubFont(auraUnlockPill, forgeBodyFont);
                    previewStrip.Add(auraUnlockPill);
                }

                altarHeaderCard.Add(previewStrip);
            }
            else
            {
                var maxLbl = new Label($"Potência Suprema alcançada! Dano +{curBonusPct}% e todos os 6 Slots de Runa liberados.")
                {
                    pickingMode = PickingMode.Ignore
                };
                maxLbl.style.fontSize = 11.5f;
                maxLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                maxLbl.style.color = new Color(0.56f, 0.98f, 0.80f);
                maxLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                ApplyHubFont(maxLbl, forgeBodyFont);
                altarHeaderCard.Add(maxLbl);
            }

            centerCol.Add(altarHeaderCard);

            // Palco Central Vivo do Altar: Santuário ANU + Sigilo no Piso + 10 Cristais Vivos + Anel Sagrado Giratório + Conduítes Bézier
            var altarStage = new VisualElement();
            altarStage.name = "BlacksmithEnergyAltarStage";
            altarStage.style.flexGrow = 1;
            altarStage.style.flexShrink = 1;
            altarStage.style.minHeight = 220;
            altarStage.style.backgroundColor = new Color(0f, 0f, 0f, 1.0f);
            altarStage.style.position = Position.Relative;
            altarStage.style.alignItems = Align.Center;
            altarStage.style.justifyContent = Justify.Center;
            altarStage.style.overflow = Overflow.Hidden;
            Color stageAuraColor = GetEnhanceStageAuraColor(curLv);
            SetForgeBorder(altarStage, 2.0f, new Color(stageAuraColor.r, stageAuraColor.g, stageAuraColor.b, 0.88f), 10f);
            _forgeAltarStage = altarStage;

            // Paralaxe suave com o cursor sobre o palco do altar
            altarStage.RegisterCallback<PointerMoveEvent>(evt =>
            {
                Rect sr = altarStage.contentRect;
                if (sr.width < 10f || sr.height < 10f) return;
                float nx = Mathf.Clamp((evt.localPosition.x / sr.width - 0.5f) * 2f, -1f, 1f);
                float ny = Mathf.Clamp((evt.localPosition.y / sr.height - 0.5f) * 2f, -1f, 1f);
                _forgeParallaxTarget = new Vector2(nx, ny);
            });
            altarStage.RegisterCallback<PointerLeaveEvent>(_ => _forgeParallaxTarget = Vector2.zero);

            // 1) Abóbada escura do Santuário ANU (ou bg_aurea_forge quando aberto de Áurea-Nexo; fallback seguro para forge_sanctum_vault_bg / bg_blacksmith_forge_modal)
            var vaultTex = !string.IsNullOrEmpty(_forgeBackdropOverridePath)
                ? (Resources.Load<Texture2D>(_forgeBackdropOverridePath) ?? Resources.Load<Texture2D>(ForgeSanctumVaultBgPath))
                : Resources.Load<Texture2D>(ForgeSanctumVaultBgPath);
            var altarAssetTex = Resources.Load<Texture2D>(ForgeEnergyAltarAssetResourcePath);
            if (vaultTex != null)
            {
                var vaultBg = new Image { image = vaultTex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                vaultBg.name = "BlacksmithVaultBackdrop";
                vaultBg.style.position = Position.Absolute;
                vaultBg.style.left = -16; vaultBg.style.right = -16;
                vaultBg.style.top = -12; vaultBg.style.bottom = -12;
                altarStage.Add(vaultBg);
                _forgeVaultBgLayer = vaultBg;

                var moodVeil = new VisualElement { pickingMode = PickingMode.Ignore };
                moodVeil.style.position = Position.Absolute;
                moodVeil.style.left = 0; moodVeil.style.right = 0;
                moodVeil.style.top = 0; moodVeil.style.bottom = 0;
                moodVeil.style.backgroundColor = new Color(0f, 0f, 0f, 0.34f);
                altarStage.Add(moodVeil);
            }
            else if (altarAssetTex != null)
            {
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
                _forgeVaultBgLayer = altarBg;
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

            // 2) Sigilo rúnico ANU projetado no piso sob a arma flutuante
            var floorSigilTex = Resources.Load<Texture2D>(ForgeFloorSigilArtPath);
            if (floorSigilTex != null)
            {
                var sigilEl = new Image { image = floorSigilTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                sigilEl.name = "BlacksmithFloorSigil";
                sigilEl.style.position = Position.Absolute;
                sigilEl.style.width = 440;
                sigilEl.style.height = 185;
                sigilEl.style.opacity = 0.78f;
                altarStage.Add(sigilEl);
                _forgeFloorSigilEl = sigilEl;
            }

            _forgeCurrentEnhanceLevel = curLv;
            _forgeAmbientPalette = NextGenUpgradeCssVfx.GetWeaponEnhancePalette(curLv);

            // 3) Camada vetorial Painter2D: pilar volumétrico, halos coloridos dos cristais, astrolábio contra-rotativo,
            //    conduítes Bézier com pulsos de plasma viajando das pontas exatas dos cristais até a arma e brasas em paralaxe
            const float focalDiameter = 260f;
            var ambientOverlay = new VisualElement { name = "BlacksmithAltarAmbientLayer", pickingMode = PickingMode.Ignore };
            ambientOverlay.style.position = Position.Absolute;
            ambientOverlay.style.left = 0; ambientOverlay.style.right = 0;
            ambientOverlay.style.top = 0; ambientOverlay.style.bottom = 0;
            ambientOverlay.generateVisualContent += ctx =>
            {
                Rect r = ambientOverlay.contentRect;
                if (r.width < 16f || r.height < 16f) return;
                Vector2 c = new Vector2(r.width * 0.5f, r.height * 0.425f) + _forgeParallaxCurrent * 4f;
                float ringRad = Mathf.Clamp(Mathf.Min(r.width * 0.88f, r.height * 0.92f) * 0.62f, 180f, 356f) * 0.5f;
                Vector2 floorC = new Vector2(r.width * 0.5f + _forgeParallaxCurrent.x * 6f, r.height * 0.84f);

                bool fxActive = _forgeFxKind == ForgeNextGenFxKind.WeaponUpgradeSuccess
                             || _forgeFxKind == ForgeNextGenFxKind.WeaponUpgradeFail
                             || _forgeFxKind == ForgeNextGenFxKind.SacrificeXp;
                float fxT = fxActive ? Mathf.Clamp01(_forgeFxElapsed / Mathf.Max(0.05f, _forgeFxDuration)) : 0f;
                float surge01 = !fxActive ? 0f : (fxT < 0.22f ? fxT / 0.22f : Mathf.Pow(1f - (fxT - 0.22f) / 0.78f, 1.8f));

                NextGenUpgradeCssVfx.PaintLivingCrystalAltarVfx(
                    ctx.painter2D,
                    r,
                    c,
                    ringRad,
                    floorC,
                    _forgeAmbientTime,
                    _forgeAmbientPalette.Primary,
                    _forgeAmbientPalette.Secondary,
                    _forgeReadyToForge,
                    _forgeCurrentEnhanceLevel,
                    surge01,
                    fxActive && _forgeFxKind == ForgeNextGenFxKind.WeaponUpgradeFail,
                    _forgeCrystalAnchors,
                    _forgeCrystalAnchorCount);
            };
            altarStage.Add(ambientOverlay);
            _forgeAmbientOverlay = ambientOverlay;

            // 4) Anel Sagrado Dourado giratório atrás da arma 3D
            var sacredRingTex = Resources.Load<Texture2D>(ForgeSacredRingArtPath);
            if (sacredRingTex != null)
            {
                var ringEl = new Image { image = sacredRingTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                ringEl.name = "BlacksmithSacredGoldenRing";
                ringEl.style.position = Position.Absolute;
                ringEl.style.width = 320;
                ringEl.style.height = 320;
                ringEl.style.opacity = 0.90f;
                altarStage.Add(ringEl);
                _forgeSacredRingEl = ringEl;
            }

            // 5) 10 Cristais Vivos Flutuantes (6 Ciano Éter + 4 Âmbar Solar) — lado direito espelhado no filho Image
            var cyanBladeTex = Resources.Load<Texture2D>(ForgeCrystalWingCyanPath);
            var amberBladeTex = Resources.Load<Texture2D>(ForgeCrystalWingAmberPath);
            for (int i = 0; i < _forgeCrystalPivots.Length; i++)
                _forgeCrystalPivots[i] = null;
            _forgeCrystalAnchorCount = 0;

            if (cyanBladeTex != null || amberBladeTex != null)
            {
                int cIdx = 0;
                for (int sideIdx = 0; sideIdx < 2; sideIdx++)
                {
                    bool mirrorX = sideIdx == 1;
                    for (int row = 0; row < 5; row++)
                    {
                        bool isCyan = (row % 2) == 0;
                        var bladeTex = isCyan ? (cyanBladeTex ?? amberBladeTex) : (amberBladeTex ?? cyanBladeTex);
                        var pivot = new VisualElement { name = $"BlacksmithLivingCrystal_{cIdx}", pickingMode = PickingMode.Ignore };
                        pivot.style.position = Position.Absolute;
                        pivot.style.alignItems = Align.Center;
                        pivot.style.justifyContent = Justify.Center;
                        pivot.style.overflow = Overflow.Visible;

                        var bladeImg = new Image { image = bladeTex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                        bladeImg.style.width = Length.Percent(100);
                        bladeImg.style.height = Length.Percent(100);
                        if (mirrorX)
                            bladeImg.style.scale = new Scale(new Vector2(-1f, 1f));
                        pivot.Add(bladeImg);

                        altarStage.Add(pivot);
                        _forgeCrystalPivots[cIdx] = pivot;
                        cIdx++;
                    }
                }
                altarStage.RegisterCallback<GeometryChangedEvent>(_ => UpdateLivingForgeAltar(0.016f));
            }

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
                weaponFocalBox.style.backgroundColor = new Color(0f, 0f, 0f, 0.62f);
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

            // Placa estilizada ANU de obsidiana & ouro com losangos cristalinos laterais (zero glifos Unicode)
            var nameplate = new VisualElement { name = "BlacksmithWeaponNameplate", pickingMode = PickingMode.Ignore };
            nameplate.style.position = Position.Absolute;
            nameplate.style.bottom = 12;
            nameplate.style.flexDirection = FlexDirection.Row;
            nameplate.style.alignItems = Align.Center;
            nameplate.style.paddingLeft = 14; nameplate.style.paddingRight = 14;
            nameplate.style.paddingTop = 6; nameplate.style.paddingBottom = 6;
            nameplate.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.92f);
            Color nameplateAccent = targetIsHistorical ? histRoseColor : stageAuraColor;
            nameplate.style.borderTopColor = targetIsHistorical
                ? new Color(HistoricalItemRules.AccentR, HistoricalItemRules.AccentG, HistoricalItemRules.AccentB, 0.90f)
                : new Color(0.96f, 0.80f, 0.38f, 0.85f);
            nameplate.style.borderBottomColor = new Color(nameplateAccent.r, nameplateAccent.g, nameplateAccent.b, 0.78f);
            nameplate.style.borderLeftColor = new Color(nameplateAccent.r, nameplateAccent.g, nameplateAccent.b, 0.72f);
            nameplate.style.borderRightColor = new Color(nameplateAccent.r, nameplateAccent.g, nameplateAccent.b, 0.72f);
            nameplate.style.borderTopWidth = 1.6f; nameplate.style.borderBottomWidth = 1.6f;
            nameplate.style.borderLeftWidth = 1.6f; nameplate.style.borderRightWidth = 1.6f;
            nameplate.style.borderTopLeftRadius = 14f; nameplate.style.borderTopRightRadius = 14f;
            nameplate.style.borderBottomLeftRadius = 14f; nameplate.style.borderBottomRightRadius = 14f;

            var leftGem = new VisualElement { pickingMode = PickingMode.Ignore };
            leftGem.style.width = 7; leftGem.style.height = 7;
            leftGem.style.marginRight = 9;
            leftGem.style.backgroundColor = nameplateAccent;
            leftGem.style.rotate = new Rotate(new Angle(45f, AngleUnit.Degree));
            nameplate.Add(leftGem);

            var altarBadge = new Label(targetDef != null ? $"{targetDef.Name}  (+{curLv} · Tier {reqTier})" : "Selecione uma Arma à Esquerda");
            altarBadge.pickingMode = PickingMode.Ignore;
            altarBadge.style.fontSize = 13.5f;
            altarBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            altarBadge.style.letterSpacing = 0.6f;
            altarBadge.style.color = targetIsHistorical
                ? histRoseColor
                : Color.Lerp(stageAuraColor, new Color(1.00f, 0.94f, 0.74f, 1f), 0.35f);
            altarBadge.style.marginLeft = 0; altarBadge.style.marginRight = 0;
            altarBadge.style.marginTop = 0; altarBadge.style.marginBottom = 0;
            altarBadge.style.paddingLeft = 0; altarBadge.style.paddingRight = 0;
            altarBadge.style.paddingTop = 0; altarBadge.style.paddingBottom = 0;
            nameplate.Add(altarBadge);

            var rightGem = new VisualElement { pickingMode = PickingMode.Ignore };
            rightGem.style.width = 7; rightGem.style.height = 7;
            rightGem.style.marginLeft = 9;
            rightGem.style.backgroundColor = targetIsHistorical ? histRoseColor : new Color(1.00f, 0.76f, 0.30f, 1f);
            rightGem.style.rotate = new Rotate(new Angle(45f, AngleUnit.Degree));
            nameplate.Add(rightGem);

            altarStage.Add(nameplate);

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

            // Botão Principal Inferior do Centro: ENCANTAR ARMA (+N) — exige APENAS os 4 itens necessários (ZERO bloqueio de XP!)
            int curDust = _session?.CrystalDust ?? 0;
            long curSov = _session?.Inventory?.Gold ?? 0;
            int curMet = _session?.ResourceMine?.Metals ?? 0;
            int curMin = _session?.ResourceMine?.Minerals ?? 0;
            bool hasReqDust = cost != null && curDust >= cost.CrystalDustCost;
            bool hasReqSov = cost != null && curSov >= cost.SovereignCost;
            bool hasReqMet = cost != null && curMet >= cost.MetalCost;
            bool hasReqMin = cost != null && curMin >= cost.MineralCost;
            bool canForgeNow = cost != null && hasReqDust && hasReqSov && hasReqMet && hasReqMin;
            _forgeReadyToForge = canForgeNow;

            string missingSummary = "";
            if (cost != null && !canForgeNow)
            {
                var missing = new List<string>(4);
                if (!hasReqDust) missing.Add("Pó de Estrela");
                if (!hasReqSov) missing.Add("SOB");
                if (!hasReqMet) missing.Add("Metais");
                if (!hasReqMin) missing.Add("Minerais");
                missingSummary = "Falta: " + string.Join(", ", missing);
            }

            // Contêiner com overflow: Visible para as Chamas Cósmicas e Raios orbitarem ao redor da borda do botão
            var forgeCtaShell = new VisualElement { name = "btn_forge_upgrade_shell" };
            forgeCtaShell.style.flexShrink = 0;
            forgeCtaShell.style.height = 64;
            forgeCtaShell.style.marginTop = 10;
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
            forgeCta.style.backgroundColor = new Color(0f, 0f, 0f, 1.0f);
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
            var forgeCtaTitle = new Label(cost != null ? $"ENCANTAR ARMA (+{cost.TargetLevel})" : $"ARMA NO NÍVEL MÁXIMO (+{BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel})");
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

            // Texto inferior limpo e direto (chance real quando pronto, ou itens faltantes)
            string ctaSubText = cost == null
                ? "Potência Suprema (+17) e todos os 6 slots de Runa liberados!"
                : (canForgeNow
                    ? $"Chance de Sucesso: {effectiveChance * 100f:0.#}%{(fervorBonus > 0.001f ? $" (+{Mathf.RoundToInt(fervorBonus * 100f)}% Fervor)" : "")}  ·  Todos os itens prontos!"
                    : missingSummary);
            var forgeCtaSub = new Label(ctaSubText);
            forgeCtaSub.pickingMode = PickingMode.Ignore;
            forgeCtaSub.style.fontSize = 11.5f;
            forgeCtaSub.style.unityFontStyleAndWeight = FontStyle.Bold;
            forgeCtaSub.style.marginTop = 3f;
            forgeCtaSub.style.unityTextAlign = TextAnchor.MiddleCenter;
            forgeCtaSub.style.color = canForgeNow
                ? new Color(0.68f, 0.98f, 0.84f, 1.0f)
                : new Color(1.00f, 0.76f, 0.72f, 1.0f);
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
            // COLUNA 3 (DIREITA — 30%): ITENS NECESSÁRIOS (4 MATERIAIS) + COMO FUNCIONA + MAESTRIA PASSIVA
            // =========================================================================
            var rightCol = new VisualElement();
            rightCol.style.width = Length.Percent(30);
            rightCol.style.minWidth = 290;
            rightCol.style.maxWidth = 420;
            rightCol.style.flexShrink = 0;
            rightCol.style.minHeight = 0;
            rightCol.style.flexDirection = FlexDirection.Column;

            var reqCard = new VisualElement { name = "forge_requirements_panel" };
            reqCard.style.flexGrow = 1;
            reqCard.style.flexShrink = 1;
            reqCard.style.minHeight = 0;
            reqCard.style.backgroundColor = cardBgCol;
            reqCard.style.paddingLeft = 14; reqCard.style.paddingRight = 14;
            reqCard.style.paddingTop = 12; reqCard.style.paddingBottom = 10;
            SetForgeBorder(reqCard, 1.4f, cardBorderCol, 8f);

            var reqHdrRow = new VisualElement();
            reqHdrRow.style.flexDirection = FlexDirection.Row;
            reqHdrRow.style.alignItems = Align.Center;
            reqHdrRow.style.justifyContent = Justify.Center;
            reqHdrRow.style.flexShrink = 0;
            reqHdrRow.style.marginBottom = 8;

            var reqHdr = new Label("ITENS NECESSÁRIOS");
            reqHdr.style.fontSize = 13.5f;
            reqHdr.style.unityFontStyleAndWeight = FontStyle.Normal;
            reqHdr.style.letterSpacing = 1.2f;
            reqHdr.style.color = new Color(1.00f, 0.91f, 0.62f);
            reqHdr.style.marginRight = 8;
            ApplyHubFont(reqHdr, forgeTitleFont);
            reqHdrRow.Add(reqHdr);

            var tierPill = new Label($"TIER {reqTier}");
            tierPill.style.fontSize = 10f;
            tierPill.style.unityFontStyleAndWeight = FontStyle.Bold;
            tierPill.style.letterSpacing = 1.0f;
            tierPill.style.color = new Color(0.62f, 0.94f, 1.00f);
            tierPill.style.backgroundColor = new Color(0.055f, 0.055f, 0.055f, 0.96f);
            tierPill.style.paddingLeft = 7; tierPill.style.paddingRight = 7;
            tierPill.style.paddingTop = 2; tierPill.style.paddingBottom = 2;
            SetForgeBorder(tierPill, 1f, new Color(0.36f, 0.86f, 1.00f, 0.56f), 5f);
            ApplyHubFont(tierPill, forgeBodyFont);
            reqHdrRow.Add(tierPill);
            reqCard.Add(reqHdrRow);

            var reqDivider = new VisualElement { pickingMode = PickingMode.Ignore };
            reqDivider.style.height = 1;
            reqDivider.style.flexShrink = 0;
            reqDivider.style.marginBottom = 10;
            reqDivider.style.backgroundColor = new Color(0.92f, 0.78f, 0.42f, 0.28f);
            reqCard.Add(reqDivider);

            var reqScroll = new ScrollView(ScrollViewMode.Vertical);
            reqScroll.style.flexGrow = 1;
            reqScroll.style.flexShrink = 1;
            reqScroll.style.minHeight = 0;
            reqScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;

            if (cost != null)
            {
                reqScroll.Add(BuildForgeResourceRequirementRow(CosmicTheme.IconCrystalDust, "Pó de Estrela", curDust, cost.CrystalDustCost, forgeBodyFont));
                reqScroll.Add(BuildForgeResourceRequirementRow("Textures/UI/panels/loot_screen_04_icon_sovereign_coins", "Soberanos (SOB)", curSov, cost.SovereignCost, forgeBodyFont));
                reqScroll.Add(BuildForgeResourceRequirementRow("Textures/UI/panels/icon_resource_metal", "Metais", curMet, cost.MetalCost, forgeBodyFont));
                reqScroll.Add(BuildForgeResourceRequirementRow("Textures/UI/panels/icon_resource_mineral", "Minerais", curMin, cost.MineralCost, forgeBodyFont));
            }
            else
            {
                var maxCard = new VisualElement { pickingMode = PickingMode.Ignore };
                maxCard.style.paddingLeft = 14; maxCard.style.paddingRight = 14;
                maxCard.style.paddingTop = 14; maxCard.style.paddingBottom = 14;
                maxCard.style.marginBottom = 10;
                maxCard.style.backgroundColor = new Color(0.04f, 0.04f, 0.04f, 0.94f);
                SetForgeBorder(maxCard, 1.2f, new Color(0.36f, 0.96f, 0.72f, 0.60f), 8f);

                var maxT = new Label($"★ NÍVEL MÁXIMO (+{BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel})") { pickingMode = PickingMode.Ignore };
                maxT.style.fontSize = 13.5f;
                maxT.style.unityFontStyleAndWeight = FontStyle.Bold;
                maxT.style.color = new Color(0.56f, 0.98f, 0.80f);
                maxT.style.marginBottom = 4;
                ApplyHubFont(maxT, forgeBodyFont);

                var maxD = new Label("Esta arma já atingiu o poder supremo (+220% de Dano) e liberou todos os 6 Slots de Runa!") { pickingMode = PickingMode.Ignore };
                maxD.style.fontSize = 11.5f;
                maxD.style.color = new Color(0.84f, 0.94f, 0.92f);
                maxD.style.whiteSpace = WhiteSpace.Normal;
                ApplyHubFont(maxD, forgeBodyFont);

                maxCard.Add(maxT);
                maxCard.Add(maxD);
                reqScroll.Add(maxCard);
            }

            // Guia Limpo & Curto: Como Funciona o Encantamento (padrão AAA transparente)
            var guideCard = new VisualElement { name = "forge_how_it_works_card", pickingMode = PickingMode.Ignore };
            guideCard.style.marginTop = 4;
            guideCard.style.marginBottom = 6;
            guideCard.style.paddingLeft = 12; guideCard.style.paddingRight = 12;
            guideCard.style.paddingTop = 10; guideCard.style.paddingBottom = 10;
            guideCard.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.94f);
            SetForgeBorder(guideCard, 1.0f, new Color(0.34f, 0.62f, 0.84f, 0.34f), 8f);
            guideCard.style.borderLeftWidth = 3f;
            guideCard.style.borderLeftColor = new Color(0.38f, 0.88f, 1.00f, 0.84f);

            var guideHdr = new Label("COMO FUNCIONA O ENCANTAMENTO") { pickingMode = PickingMode.Ignore };
            guideHdr.style.fontSize = 10.5f;
            guideHdr.style.unityFontStyleAndWeight = FontStyle.Bold;
            guideHdr.style.letterSpacing = 1.2f;
            guideHdr.style.color = new Color(0.62f, 0.94f, 1.00f);
            guideHdr.style.marginBottom = 6;
            ApplyHubFont(guideHdr, forgeBodyFont);
            guideCard.Add(guideHdr);

            string[] guideLines =
            {
                "• Reúna os 4 itens acima e clique em ENCANTAR ARMA.",
                "• +1 a +4 são 100% garantidos; +5 e +6 nunca regridem.",
                "• Fervor da Bigorna: cada falha soma +10% na próxima chance até 100%.",
                "• Marcos +2/+4/+6/+8/+10/+11 liberam Runas e Auras 3D."
            };
            for (int g = 0; g < guideLines.Length; g++)
            {
                var gl = new Label(guideLines[g]) { pickingMode = PickingMode.Ignore };
                gl.style.fontSize = 11f;
                gl.style.color = g == 2 ? new Color(1.00f, 0.90f, 0.52f) : new Color(0.80f, 0.88f, 0.96f);
                gl.style.whiteSpace = WhiteSpace.Normal;
                gl.style.marginBottom = g < guideLines.Length - 1 ? 3 : 0;
                ApplyHubFont(gl, forgeBodyFont);
                guideCard.Add(gl);
            }
            reqScroll.Add(guideCard);
            reqCard.Add(reqScroll);

            // Rodapé discreto de Maestria Passiva compartilhada por tipo de arma (sem competir com o encantamento)
            var passivePill = new VisualElement { name = "forge_passive_mastery_pill", pickingMode = PickingMode.Ignore };
            passivePill.style.flexShrink = 0;
            passivePill.style.marginTop = 8;
            passivePill.style.paddingLeft = 10; passivePill.style.paddingRight = 10;
            passivePill.style.paddingTop = 6; passivePill.style.paddingBottom = 6;
            passivePill.style.backgroundColor = new Color(0.045f, 0.045f, 0.045f, 0.96f);
            SetForgeBorder(passivePill, 1f, new Color(0.68f, 0.54f, 1.00f, 0.44f), 6f);

            float sharedMasteryPct = masterySnap.SharedTypeDamageBonusPct * 100f;
            var passiveLbl = new Label($"Maestria {masterySnap.WeaponKindPluralName}: Nv. {masterySnap.TypeMasteryLevel}/{BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel}  ·  +{sharedMasteryPct:0.#}% ATQ/MAG em todas")
            {
                pickingMode = PickingMode.Ignore
            };
            passiveLbl.style.fontSize = 10.5f;
            passiveLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            passiveLbl.style.color = new Color(0.84f, 0.74f, 1.00f);
            passiveLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            passiveLbl.style.whiteSpace = WhiteSpace.Normal;
            ApplyHubFont(passiveLbl, forgeBodyFont);
            passivePill.Add(CreateHubStarRow(passiveLbl, 12f, 5f, center: true));
            reqCard.Add(passivePill);

            rightCol.Add(reqCard);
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
                int newLv = res.NewLevel;
                float newMult = BlacksmithEnchantAndDismantleSystem.GetDamageBonusMultiplier(newLv);
                bool unlockedRune = res.UnlockedRuneSlotIndex > 0 || newLv == 2 || newLv == 4 || newLv == 6 || newLv == 8 || newLv == 10 || newLv == 11;
                string kicker = unlockedRune ? "SLOT DE RUNA DESBLOQUEADO" : "EVOLUÇÃO COM PÓ DE ESTRELA";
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

                _enchantResultModal = BuildEnchantResultModalData(res, _selectedForgeWeaponId, weaponLabel, targetDef, prevLv, prevMult, _forgeStatusMessage);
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
            => ExecuteForgeEnhance(null, null);

        public BlacksmithUpgradeResult ExecuteForgeEnhance(double? forcedSuccessRoll, double? forcedRegressionRoll = null)
        {
            if (_session == null || string.IsNullOrEmpty(_selectedForgeWeaponId))
            {
                _forgeStatusMessage = "Selecione uma arma válida para encantar.";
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

            var res = _session.TryEnhanceWeaponAtBlacksmith(_selectedForgeWeaponId, forcedSuccessRoll, forcedRegressionRoll, ResolveActiveMerchantShop());
            _forgeStatusMessage = res?.Message ?? "Não foi possível realizar o encantamento da arma.";
            _forgeStatusIsSuccess = res != null && res.Ok;
            _forgeStatusWeaponId = _selectedForgeWeaponId;

            _feedback?.ShowToast(_forgeStatusMessage, _forgeStatusIsSuccess ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.5f);
            OnForgeActionPerformed?.Invoke(_forgeStatusIsSuccess);

            string weaponLabel = targetDef != null ? targetDef.Name : _selectedForgeWeaponId;

            if (_forgeStatusIsSuccess)
            {
                int newLv = res.NewLevel;
                float newMult = BlacksmithEnchantAndDismantleSystem.GetDamageBonusMultiplier(newLv);
                bool unlockedRune = res.UnlockedRuneSlotIndex > 0 || newLv == 2 || newLv == 4 || newLv == 6 || newLv == 8 || newLv == 10 || newLv == 11;
                string kicker = unlockedRune ? "SLOT DE RUNA DESBLOQUEADO" : "ENCANTAMENTO CONCLUÍDO";
                string title = $"+{newLv} ENCANTADO";
                string sub = $"{weaponLabel}  ·  Dano ×{prevMult:0.00} → ×{newMult:0.00}";

                TriggerForgeNextGenVfx(
                    ForgeNextGenFxKind.WeaponUpgradeSuccess,
                    2.15f,
                    NextGenUpgradeCssVfx.GetWeaponEnhancePalette(newLv),
                    newLv,
                    kicker,
                    title,
                    sub);

                _enchantResultModal = BuildEnchantResultModalData(res, _selectedForgeWeaponId, weaponLabel, targetDef, prevLv, prevMult, _forgeStatusMessage);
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

                _enchantResultModal = BuildEnchantResultModalData(res, _selectedForgeWeaponId, weaponLabel, targetDef, prevLv, prevMult, _forgeStatusMessage);
                _enchantResultElapsed = 0f;
            }

            RebuildView();
            return res;
        }

        private EnchantResultModalData BuildEnchantResultModalData(
            BlacksmithUpgradeResult res,
            string weaponId,
            string weaponLabel,
            ItemDefinition targetDef,
            int fallbackPrevLv,
            float fallbackPrevMult,
            string fallbackMessage)
        {
            bool ok = res != null && res.Ok;
            int prevLv = res != null ? res.PreviousLevel : fallbackPrevLv;
            int newLv = res != null && (res.Ok || res.Outcome == BlacksmithUpgradeOutcomeKind.FailedRegressed || res.Outcome == BlacksmithUpgradeOutcomeKind.FailedNoDrop)
                ? res.NewLevel
                : (_session?.WeaponEnchants?.GetEnhanceLevel(weaponId) ?? fallbackPrevLv);
            float prevMult = BlacksmithEnchantAndDismantleSystem.GetDamageBonusMultiplier(prevLv);
            float newMult = BlacksmithEnchantAndDismantleSystem.GetDamageBonusMultiplier(newLv);
            var kind = BlacksmithEnchantAndDismantleSystem.ResolveWeaponKind(targetDef);
            var snap = BlacksmithEnchantAndDismantleSystem.ComputeWeaponMasterySnapshot(_session?.WeaponEnchants, weaponId);

            int unlockedSlotIdx = res != null ? res.UnlockedRuneSlotIndex : 0;
            bool unlockedRune = ok && (unlockedSlotIdx > 0 || newLv == 2 || newLv == 4 || newLv == 6 || newLv == 8 || newLv == 10 || newLv == 11);
            string auraLabel = ok
                ? (!string.IsNullOrWhiteSpace(res?.UnlockedAuraLabel)
                    ? res.UnlockedAuraLabel
                    : BlacksmithEnchantAndDismantleSystem.GetAuraMilestoneUnlockedAtLevel(newLv))
                : "";

            return new EnchantResultModalData
            {
                IsSuccess = ok,
                WeaponId = weaponId,
                WeaponName = weaponLabel,
                PrevLevel = prevLv,
                NewLevel = newLv,
                PrevMultiplier = prevMult > 0f ? prevMult : fallbackPrevMult,
                NewMultiplier = newMult > 0f ? newMult : fallbackPrevMult,
                PrevDamageBonusPct = res != null && (res.Ok || res.Outcome != BlacksmithUpgradeOutcomeKind.Invalid)
                    ? res.PreviousDamageBonusPct
                    : (prevMult - 1f),
                NewDamageBonusPct = res != null && (res.Ok || res.Outcome != BlacksmithUpgradeOutcomeKind.Invalid)
                    ? res.NewDamageBonusPct
                    : (newMult - 1f),
                PrevEffectiveAtk = res != null && (res.Ok || res.Outcome != BlacksmithUpgradeOutcomeKind.Invalid)
                    ? res.PreviousEffectiveAtk
                    : BlacksmithEnchantAndDismantleSystem.ComputeEffectiveWeaponStat(targetDef?.BonusAtk ?? 0, prevLv),
                NewEffectiveAtk = res != null && (res.Ok || res.Outcome != BlacksmithUpgradeOutcomeKind.Invalid)
                    ? res.NewEffectiveAtk
                    : BlacksmithEnchantAndDismantleSystem.ComputeEffectiveWeaponStat(targetDef?.BonusAtk ?? 0, newLv),
                PrevEffectiveMag = res != null && (res.Ok || res.Outcome != BlacksmithUpgradeOutcomeKind.Invalid)
                    ? res.PreviousEffectiveMag
                    : BlacksmithEnchantAndDismantleSystem.ComputeEffectiveWeaponStat(targetDef?.BonusMag ?? 0, prevLv),
                NewEffectiveMag = res != null && (res.Ok || res.Outcome != BlacksmithUpgradeOutcomeKind.Invalid)
                    ? res.NewEffectiveMag
                    : BlacksmithEnchantAndDismantleSystem.ComputeEffectiveWeaponStat(targetDef?.BonusMag ?? 0, newLv),
                UnlockedRuneSlot = unlockedRune,
                UnlockedRuneSlotIndex = unlockedSlotIdx,
                UnlockedAuraLabel = auraLabel,
                PrevTypeMasteryLevel = res != null ? res.PreviousTypeMasteryLevel : snap.TypeMasteryLevel,
                NewTypeMasteryLevel = res != null ? res.NewTypeMasteryLevel : snap.TypeMasteryLevel,
                WeaponKindPluralName = kind != WeaponKind.None ? snap.WeaponKindPluralName : "Armas",
                AppliedSuccessChance = res != null ? res.AppliedSuccessChance : 0f,
                NextFervorBonusPct = res != null ? res.NextFervorBonusPct : 0f,
                Regressed = res != null && res.Outcome == BlacksmithUpgradeOutcomeKind.FailedRegressed,
                WasMissingMaterials = res == null || res.Outcome == BlacksmithUpgradeOutcomeKind.Invalid,
                DetailMessage = fallbackMessage
            };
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

        private static VisualElement BuildForgeResourceRequirementRow(string iconPath, string name, long have, long need, Font bodyFont = null)
        {
            bool ok = have >= need;
            long missing = Math.Max(0L, need - have);
            float ratio = need > 0 ? Mathf.Clamp01((float)(have / (double)need)) : 1f;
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
            box.style.backgroundColor = new Color(0f, 0f, 0f, 1.0f);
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
            barTrack.style.backgroundColor = new Color(0f, 0f, 0f, 0.96f);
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
                case 6: return new Color(1.00f, 0.92f, 0.45f, 1f);
                case 7: return new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 1f);
                default: return new Color(0.74f, 0.82f, 0.92f, 1f);
            }
        }

        private static Color GetDismantleTierColor(ItemDefinition def, int tier)
        {
            if (def != null && def.IsHistorical)
                return new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            if (def != null && (def.IsBossUnique || def.RarityTier == EquipmentRarityTier.BossUnique || BossUniqueItemRules.IsBossExclusive(def)))
                return new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 1f);
            return GetDismantleTierColor(tier);
        }

        private void ExecuteDismantle(string itemId, string itemName, BlacksmithDismantlePreview preview, int count)
        {
            if (_session == null || string.IsNullOrEmpty(itemId) || preview == null || count <= 0) return;

            int done = 0;
            long totalFee = 0;
            long totalMetals = 0;
            long totalMinerals = 0;
            string lastError = "";

            for (int i = 0; i < count; i++)
            {
                var res = _session.TryDismantleEquipmentAtBlacksmith(itemId, ResolveActiveMerchantShop());
                if (!res.Ok)
                {
                    lastError = res.Message;
                    break;
                }
                done++;
                totalFee += Math.Max(0L, preview.SovereignFee);
                totalMetals += Math.Max(0L, preview.MetalsYield);
                totalMinerals += Math.Max(0L, preview.MineralsYield);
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
            leftPanel.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.96f);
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

            var hero = _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                var eDef = ItemCatalog.Get(e.ItemId);
                bool isSel = (i == selectedIdx);
                Color tierCol = GetDismantleTierColor(eDef, e.Preview.Tier);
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
                Color baseBg = isSel ? new Color(0.068f, 0.068f, 0.068f, 1f) : new Color(0.028f, 0.028f, 0.028f, 0.98f);
                Color hoverBg = isSel ? new Color(0.080f, 0.080f, 0.080f, 1f) : new Color(0.058f, 0.058f, 0.058f, 1f);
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
                tierBadge.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.95f);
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
                artFrame.style.position = Position.Relative;
                artFrame.style.overflow = Overflow.Hidden;
                artFrame.style.width = 108; artFrame.style.height = 108;
                artFrame.style.marginBottom = 8;
                artFrame.style.backgroundColor = new Color(0f, 0f, 0f, 1f);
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
                if (eDef != null && hero != null)
                {
                    SplitCharacterModalPanel.TryAttachEquipComparisonArrow(artFrame, eDef, hero, isLargeTile: false);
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
            rightPanel.style.backgroundColor = new Color(0.028f, 0.028f, 0.028f, 0.98f);
            rightPanel.style.paddingLeft = 18; rightPanel.style.paddingRight = 18;
            rightPanel.style.paddingTop = 16; rightPanel.style.paddingBottom = 16;
            rightPanel.style.flexDirection = FlexDirection.Column;
            rightPanel.style.justifyContent = Justify.SpaceBetween;
            SetForgeBorder(rightPanel, 1.8f, new Color(0.92f, 0.72f, 0.32f, 0.82f), 10f);

            if (selectedIdx >= 0)
            {
                var sel = entries[selectedIdx];
                Color selTierCol = GetDismantleTierColor(ItemCatalog.Get(sel.ItemId), sel.Preview.Tier);
                long curGold = _session?.Inventory?.Gold ?? 0;
                int curMetals = _session?.ResourceMine?.Metals ?? 0;
                int curMinerals = _session?.ResourceMine?.Minerals ?? 0;
                bool canAffordOne = sel.Preview.SovereignFee >= 0 && curGold >= sel.Preview.SovereignFee;
                int maxAffordable = sel.Preview.SovereignFee > 0
                    ? Mathf.Min(sel.Qty, (int)Math.Min(int.MaxValue, Math.Max(0L, curGold / sel.Preview.SovereignFee)))
                    : (sel.Preview.SovereignFee == 0 ? sel.Qty : 0);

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
                heroArtFrame.style.backgroundColor = new Color(0f, 0f, 0f, 1f);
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
                feeBar.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 1f);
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
                    $"{curMetals:N0} → {(long)curMetals + Math.Max(0L, sel.Preview.MetalsYield):N0}",
                    new Color(0.80f, 0.92f, 1.0f),
                    new Color(0.46f, 0.72f, 0.96f, 0.80f),
                    marginRight: 8));

                yieldCards.Add(BuildDismantleRewardCard(
                    "Textures/UI/panels/icon_resource_mineral",
                    $"+{sel.Preview.MineralsYield:N0}",
                    "Minerais",
                    $"{curMinerals:N0} → {(long)curMinerals + Math.Max(0L, sel.Preview.MineralsYield):N0}",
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
                    long batchFee = (long)batchCount * Math.Max(0L, sel.Preview.SovereignFee);
                    long batchMetals = (long)batchCount * Math.Max(0L, sel.Preview.MetalsYield);
                    long batchMinerals = (long)batchCount * Math.Max(0L, sel.Preview.MineralsYield);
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
            BuildGemSanctuaryAaaView(root);
            return;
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
            bool isDwarfVendor = IsActiveVendorDwarf();
            string gemKicker = GemVenue == GemWorkbenchVenue.DwarfWorkshop
                ? (isDwarfVendor
                    ? "OFICINA DO ANÃO · SALA DE MÁQUINAS · DECK 02"
                    : $"{ResolveActiveVendorDisplayName().ToUpperInvariant()} · {ResolveActiveVendorSubtitle().ToUpperInvariant()}")
                : "MENU DO HERÓI · ENGASTE REMOTO";
            var kicker = new Label(gemKicker);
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
                accessText = isDwarfVendor
                    ? (PlayerEntitlements.IsPremium ? "◆ PREMIUM · ANÃO" : "◆ ANÃO · ACESSO LIVRE")
                    : (PlayerEntitlements.IsPremium ? "◆ PREMIUM · OFICINA" : "◆ OFICINA · ACESSO LIVRE");
                accessClass = "pd-gw-top-chip--ok";
            }
            else if (!menuLocked)
            {
                accessText = "◆ PREMIUM · QUALQUER LUGAR";
                accessClass = "pd-gw-top-chip--premium";
            }
            else
            {
                accessText = "SÓ VISUALIZAÇÃO";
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
            var bTitle = new Label($"BÔNUS ATIVO DE GEMAS — {(unit?.Name ?? "HERÓI").ToUpperInvariant()}");
            bTitle.AddToClassList("pd-gw-bonus-strip-title");
            ApplyHubFont(bTitle, bodyFont);
            bonusStrip.Add(CreateHubStarRow(bTitle, 12f, 5f));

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
                Color tierCol = eqDef.IsHistorical
                    ? new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f)
                    : (BossUniqueItemRules.IsBossExclusive(eqDef)
                        ? new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 1f)
                        : GetGemTierAccentColor((int)eqDef.RarityTier));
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
            if (eqDef != null && eqDef.IsHistorical)
                nameLbl.style.color = new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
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
                                GameAudioManager.PlaySfxResourceGlobal("Audio/SFX/mystic_general/gen_ui_gem_unsocket", 0.85f);
                                GemWorkbenchAccess.RecordMutation(GemVenue);
                                _session?.TryAutoPersistActiveCampaignSlot();
                                _session?.NotifyStateChanged();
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
                            if (ok)
                            {
                                GameAudioManager.PlaySfxResourceGlobal(
                                    DestinyCrystalGems.IsDestinySocketIndex(capSock)
                                        ? "Audio/SFX/mystic_general/gen_ui_gem_destiny_socket"
                                        : "Audio/SFX/mystic_general/gen_ui_gem_socket",
                                    0.90f);
                                GemWorkbenchAccess.RecordMutation(GemVenue);
                                _session?.TryAutoPersistActiveCampaignSlot();
                                _session?.NotifyStateChanged();
                            }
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

                var altarModeBtn = new Button(() => { _gemAltarShowCodex = false; RebuildView(); }) { text = "CRISOL & FUSÃO 2→1" };
                altarModeBtn.AddToClassList("pd-gw-mode-btn");
                if (!showCodex) altarModeBtn.AddToClassList("pd-gw-mode-btn--active");
                ApplyHubFont(altarModeBtn, bodyFont);
                modeBar.Add(altarModeBtn);

                var codexModeBtn = new Button(() => { _gemAltarShowCodex = true; RebuildView(); });
                codexModeBtn.AddToClassList("pd-gw-mode-btn");
                if (showCodex) codexModeBtn.AddToClassList("pd-gw-mode-btn--active");
                Color modeCol = showCodex ? new Color(1f, 239f / 255f, 190f / 255f) : new Color(183f / 255f, 200f / 255f, 224f / 255f);
                ApplyHubStarButtonIcon(codexModeBtn, "CÓDICE (6 FAMÍLIAS)", modeCol, 11f, 0.9f, iconSize: 11f, gap: 5f);
                var modeLbl = codexModeBtn.Q<Label>("pd_btn_png_label");
                if (modeLbl != null) ApplyHubFont(modeLbl, bodyFont);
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

                var sockHdr = new Label("ENGASTE DIRETO NO EQUIPAMENTO");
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
                        if (ok)
                        {
                            GameAudioManager.PlaySfxResourceGlobal(
                                DestinyCrystalGems.IsDestinySocketIndex(capIdx)
                                    ? "Audio/SFX/mystic_general/gen_ui_gem_destiny_socket"
                                    : "Audio/SFX/mystic_general/gen_ui_gem_socket",
                                0.90f);
                            GemWorkbenchAccess.RecordMutation(GemVenue);
                            _session?.TryAutoPersistActiveCampaignSlot();
                            _session?.NotifyStateChanged();
                        }
                        _feedback?.ShowToast(msg, ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.2f);
                        if (ok) OnForgeActionPerformed?.Invoke(true);
                        RebuildView();
                    })
                    {
                        name = "btn_gem_quick_socket_cta",
                        text = sameAlready
                            ? "GEMA IDÊNTICA JÁ ENGASTADA NESTE SOCKET"
                            : (willReplace ? $"SUBSTITUIR NO SOCKET {targetSocketIdx + 1}" : $"ENGASTAR NO SOCKET {targetSocketIdx + 1}")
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

            var fHdr = new Label("CRISOL DE FUSÃO CRISTALINA (2 → 1)");
            fHdr.AddToClassList("pd-gw-altar-box-title");
            fHdr.AddToClassList("pd-gw-altar-box-title--violet");
            ApplyHubFont(fHdr, bodyFont);
            fusionBox.Add(CreateHubStarRow(fHdr, 12f, 5f));

            if (tier >= GemSocketCatalog.TierCount)
            {
                var apexLbl = new Label("ÁPICE CÓSMICO ATINGIDO — TIER 6 (CÓSMICA DE ANU) MÁXIMO");
                apexLbl.AddToClassList("pd-gw-fusion-rule-note");
                apexLbl.style.color = new Color(1.00f, 0.90f, 0.54f, 1f);
                apexLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                ApplyHubFont(apexLbl, bodyFont);
                fusionBox.Add(CreateHubStarRow(apexLbl, 12f, 5f, center: true, trail: true));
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

                var ctaTitle = new Label($"FUNDIR 2 → 1  ·  {sobCost:N0} SOB") { pickingMode = PickingMode.Ignore };
                ctaTitle.AddToClassList("pd-gw-cta-title");
                ApplyHubFont(ctaTitle, bodyFont);
                fuseSobBtn.Add(CreateHubStarRow(ctaTitle, 13f, 6f, center: true));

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
                    text = $"FUNDIR COM {dustCost:N0} PÓ DE ESTRELA  ({chancePct}%)"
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

            var progTitle = new Label($"EVOLUÇÃO {GemSocketCatalog.GetFamilyDisplayName(fam).ToUpperInvariant()} (T1 BRUTA → T6 CÓSMICA DE ANU)");
            progTitle.AddToClassList("pd-gw-altar-box-title");
            ApplyHubFont(progTitle, bodyFont);
            progBox.Add(CreateHubStarRow(progTitle, 12f, 5f));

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
                        var fuseTag = new Label($"PRONTA P/ FUSÃO 2→1 ({fuseChance}%)") { pickingMode = PickingMode.Ignore };
                        fuseTag.AddToClassList("pd-gw-gem-fuse-ready");
                        ApplyHubFont(fuseTag, bodyFont);
                        info.Add(CreateHubStarRow(fuseTag, 11f, 4f));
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
            var rTitle = new Label("TABELA OFICIAL DE FUSÃO 2 → 1");
            rTitle.AddToClassList("pd-gw-altar-box-title");
            ApplyHubFont(rTitle, bodyFont);
            ratesBox.Add(CreateHubStarRow(rTitle, 12f, 5f));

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
            if (outcome != GemFusionOutcome.Invalid)
            {
                GemWorkbenchAccess.RecordMutation(GemVenue);
                _session?.TryAutoPersistActiveCampaignSlot();
                _session?.NotifyStateChanged();
            }
            if (ok && !string.IsNullOrEmpty(upgradedId))
            {
                GameAudioManager.PlaySfxResourceGlobal("Audio/SFX/mystic_general/gen_ui_gem_fuse_success", 0.92f);
                _selectedGemId = upgradedId;
                _gemAltarShowCodex = false;
                var upDef = ItemCatalog.Get(upgradedId);
                TriggerForgeNextGenVfx(
                    ForgeNextGenFxKind.GemFusionSuccess,
                    1.95f,
                    NextGenUpgradeCssVfx.GetGemFusionPalette(),
                    tier + 1,
                    "FUSÃO CRISTALINA 2 → 1",
                    upDef != null ? upDef.Name.ToUpperInvariant() : "GEMA APRIMORADA",
                    $"Tier {tier} → Tier {tier + 1}  ·  {(upDef != null ? GemSocketManager.BuildGemShortBonusText(upDef) : "Poder ampliado")}");
            }
            else if (outcome == GemFusionOutcome.Failed)
            {
                GameAudioManager.PlaySfxResourceGlobal("Audio/SFX/mystic_general/gen_ui_gem_fuse_fail", 0.85f);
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
                case 7: return new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 1.00f);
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
                case 7: return "ÚNICO DE CHEFE";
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
                    if (def != null && (def.EquipSlot == EquipmentSlot.Weapon || def.EquipSlot == EquipmentSlot.Shield) && seen.Add(def.Id))
                        list.Add(def.Id);
                }
            }
            if (_session?.Inventory?.HistoricalStacks != null)
            {
                foreach (var st in _session.Inventory.HistoricalStacks)
                {
                    if (st == null || st.Quantity <= 0 || string.IsNullOrEmpty(st.ItemId)) continue;
                    var def = ItemCatalog.Get(st.ItemId) ?? ItemCatalog.Get(st.ItemId.ToLowerInvariant());
                    if (def != null && (def.EquipSlot == EquipmentSlot.Weapon || def.EquipSlot == EquipmentSlot.Shield) && seen.Add(def.Id))
                        list.Add(def.Id);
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
            pill.style.backgroundColor = new Color(0.032f, 0.032f, 0.032f, 1.0f);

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
            thumb.style.backgroundColor = new Color(0f, 0f, 0f, 1.0f);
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
