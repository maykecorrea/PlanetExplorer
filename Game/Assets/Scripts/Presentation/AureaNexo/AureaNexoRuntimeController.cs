using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Market;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UITK = UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.AureaNexo
{
    /// <summary>Estação interativa [F] de Áurea-Nexo (100% compatível com <see cref="InteractableVisualGuard"/>).</summary>
    public sealed class AureaNexoInteractableStation : MonoBehaviour, IWorldInteractable
    {
        public string SlotId = "";
        public AureaNexoStationKind StationKind;
        public float SearchRadiusMeters = 5.5f;
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    /// <summary>
    /// Controlador Runtime AAA da Capital Ecumenópole <b>Planeta Confederado Galáctico · Áurea-Nexo</b> (<c>Scene_AureaNexo.unity</c>):
    /// - Carrega a base caminhável 1:1 (<c>Models/AureaNexo/aurea_nexo_city_base.fbx</c>) em formato de
    ///   <b>Grande Círculo com Ruas em Estrela de 8 Pontas</b> + as 6 texturas PBR mestras;
    /// - Popula todos os 57 modelos 3D reais via <see cref="AureaNexoAssetSlotLoader"/> (Prédios, Entradas [F],
    ///   Casas dos 8 Quarteirões, Arquitetura Modular, Naves, Veículos Hover em Órbita, Tecnologias, NPCs, Props e Fauna Cósmica);
    /// - Integra 100% do HUD Unificado AAA do jogo (Cartão do Herói, Vitais HP/MP/EXP, Minimapa Holográfico,
    ///   Crônicas de ANU, Dock de Itens, Câmera Fluida Auto/Livre, Chat Online, Rádio Cósmica, Drops no Chão e Atalhos Globais);
    /// - Câmera Orbital 360° em 3ª pessoa + <b>Vista Cósmica Orbital (<c>[V]</c>)</b> elevada mostrando a estrela completa vista de cima;
    /// - Entradas reais 3D (<c>[F] Entrar ...</c>) para todos os prédios funcionais dos 9 Distritos:
    ///   Cidadela do Conclave, Chancelaria de Clãs, Grande Empório (Loja AAA), Bolsa Prismática negociável, Docas &amp; Estaleiro,
    ///   Liceu Astral &amp; Observatório, Câmara dos Contratos, Banco &amp; Cofre Quântico, Botica Cósmica,
    ///   Taverna/Galé Imperial (Cozinha &amp; Descanso), Forja Hidrelétrica Aether (Ferreiro &amp; Gemas) e Disco de Checkpoint.
    /// </summary>
    public sealed partial class AureaNexoRuntimeController : MonoBehaviour
    {
        public static string ReturnSceneName = "PlanetDiscover";

        [Header("Câmera Orbital 360° & Locomoção")]
        public Camera MainCamera;
        public float HeroMoveSpeed = 6.6f;
        public float OrbitYawDegrees = 0f;
        public float OrbitPitchDegrees = 18f;
        public float OrbitDistanceMeters = 9.5f;

        private const float MinOrbitPitch = -22f;
        private const float MaxOrbitPitch = 64f;
        private const float MinOrbitDistance = 4.2f;
        private const float MaxOrbitDistance = 28.0f;
        private const float SprintMultiplier = TerraNovaLocomotionRules.UnifiedHeroSprintMultiplier;
        private const float HeroJumpVelocity = 7.4f;
        private const float HeroJumpGravity = 22.0f;
        private const string ModalGateOwner = "AureaNexoRuntimeController";

        // Icones PNG transparentes oficiais de Aurea-Nexo (zero emoji / zero tofu glyph)
        public const string IconAureaExchange = "Textures/UI/AureaNexo/icon_aurea_exchange";
        public const string IconAureaBank = "Textures/UI/AureaNexo/icon_aurea_bank";
        public const string IconAureaApothecary = "Textures/UI/AureaNexo/icon_aurea_apothecary";
        public const string IconAureaContracts = "Textures/UI/AureaNexo/icon_aurea_contracts";
        public const string IconAureaConclave = "Textures/UI/AureaNexo/icon_aurea_conclave";
        public const string IconAureaTavern = "Textures/UI/AureaNexo/icon_aurea_tavern";
        public const string IconAureaTravel = "Textures/UI/AureaNexo/icon_aurea_travel";
        public const string IconAureaLyceum = "Textures/UI/AureaNexo/icon_aurea_lyceum";
        public const string IconAureaDocks = "Textures/UI/AureaNexo/icon_aurea_docks";
        public const string IconAureaClose = "Textures/UI/AureaNexo/icon_aurea_close";
        public const string IconAureaTruce = "Textures/UI/AureaNexo/icon_aurea_truce";
        public const string IconAureaCheck = "Textures/UI/AureaNexo/icon_aurea_check";
        public const string IconAureaLock = "Textures/UI/AureaNexo/icon_aurea_lock";
        public const string IconAureaPlanetHub = "Textures/UI/AureaNexo/icon_aurea_planet_hub";
        public const string IconAureaClock = "Textures/UI/AureaNexo/icon_aurea_clock";
        public const string IconAureaRefresh = "Textures/UI/AureaNexo/icon_aurea_refresh";

        // Artes AAA dedicadas dos Shoppings e Modais de Servico de Aurea-Nexo (Obsidiana + Ouro Antigo)
        public const string BgAureaApothecary = "Textures/UI/AureaNexo/Shops/bg_aurea_apothecary";
        public const string BgAureaEmporium = "Textures/UI/AureaNexo/Shops/bg_aurea_emporium";
        public const string BgAureaExchange = "Textures/UI/AureaNexo/Shops/bg_aurea_exchange";
        public const string BgAureaBank = "Textures/UI/AureaNexo/Shops/bg_aurea_bank";
        public const string BgAureaTavern = "Textures/UI/AureaNexo/Shops/bg_aurea_tavern";
        public const string BgAureaContracts = "Textures/UI/AureaNexo/Shops/bg_aurea_contracts";
        public const string BgAureaDocks = "Textures/UI/AureaNexo/Shops/bg_aurea_docks";
        public const string BgAureaCitadelHub = "Textures/UI/AureaNexo/Shops/bg_aurea_citadel_hub";
        public const string FrameAureaModalPerimeter = "Textures/UI/AureaNexo/Shops/frame_aurea_modal_perimeter";
        public const string FrameAureaPortraitRing = "Textures/UI/AureaNexo/Shops/frame_aurea_portrait_ring";
        public const string IconAureaShopClose = "Textures/UI/AureaNexo/Shops/icon_aurea_shop_close";

        // Stylesheet dedicado, backdrops exclusivos dos novos modais e molduras/icones esculpidos AAA
        public const string DistrictModalsStyleSheetPath = "UI/AureaNexoDistrictModals";
        public const string BgAureaLyceum = "Textures/UI/AureaNexo/Modals/bg_aurea_lyceum";
        public const string BgAureaAstrolabe = "Textures/UI/AureaNexo/Modals/bg_aurea_astrolabe";
        public const string BgAureaTermas = "Textures/UI/AureaNexo/Modals/bg_aurea_termas";
        public const string BgAureaForge = "Textures/UI/AureaNexo/Modals/bg_aurea_forge";
        public const string FrameAureaMedallionRing = "Textures/UI/AureaNexo/Shops/frame_aurea_medallion_ring";
        public const string FrameAureaTabBannerActive = "Textures/UI/AureaNexo/Shops/frame_aurea_tab_banner_active";
        public const string FrameAureaTabBannerIdle = "Textures/UI/AureaNexo/Shops/frame_aurea_tab_banner_idle";
        public const string IconAureaShopBuy = "Textures/UI/AureaNexo/Shops/icon_aurea_shop_buy";
        public const string IconAureaShopSell = "Textures/UI/AureaNexo/Shops/icon_aurea_shop_sell";
        public const string IconAureaTermas = "Textures/UI/AureaNexo/Modals/icon_aurea_termas";
        public const string IconAureaKitchenEmblem = "Textures/UI/AureaNexo/Modals/icon_aurea_kitchen_emblem";
        public const string IconAureaForgeEmblem = "Textures/UI/AureaNexo/Modals/icon_aurea_forge_emblem";
        public const string IconAureaAstrolabeEmblem = "Textures/UI/AureaNexo/Modals/icon_aurea_astrolabe_emblem";
        public const string IconAureaLyceumEmblem = "Textures/UI/AureaNexo/Modals/icon_aurea_lyceum_emblem";

        private enum ActiveServiceModalKind
        {
            None = 0,
            FastTravel = 1,
            PrismaticExchange = 2,
            QuantumBank = 3,
            CosmicApothecary = 4,
            ImperialTavern = 5,
            ContractsBoard = 6,
            LyceumArchive = 7,
            ConclaveDiplomacy = 8,
            Custom = 9
        }

        public bool IsInitialized { get; private set; }
        public bool IsCosmicOverviewActive { get; private set; }
        public AureaNexoDistrict CurrentDistrict { get; private set; } = AureaNexoDistrict.AtrioDoSoberano;
        public AureaNexoAssetLoadReport LastAssetLoadReport { get; private set; }
        public int LastVisualGuardFailures { get; private set; }
        public Transform HeroTransform => _heroActor;
        public GameSession Session => _session;
        public GameLanguage CityLanguage => ResolveCityLanguage();
        public IReadOnlyList<AureaNexoContractOffer> ActiveContracts => _contracts;
        public AureaNexoContractBoardRefreshState BoardRefreshState => _boardRefreshState;

        private sealed class RuntimeStation
        {
            public AureaNexoAssetSlotSpec Spec;
            public Vector3 WorldPos;
            public AureaNexoInteractableStation StationComponent;
        }

        private GameSession _session;
        private AureaNexoAssetSlotLoader _loader;
        private GameObject _cityBaseRoot;
        private GameObject _dropInSlotsRoot;
        private GameObject _cosmosBackdropRoot;
        private Transform _horizonPlanetTransform;
        private ReflectionProbe _plazaReflectionProbe;
        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig _heroRig;
        private Transform _heroActor;
        private PetCompanionController _petController;

        private float _floorY;
        private float _jumpOffsetY;
        private float _jumpVelocityY;
        private bool _orbitDragging;
        private Vector2 _lastPointerPos;
        private float _cosmicOverviewYaw = 18f;
        private float _cosmicOverviewAltitude = 345f;
        private float _cosmicOverviewBlend;

        private readonly List<RuntimeStation> _stations = new List<RuntimeStation>();
        private readonly List<Transform> _npcBodyTransforms = new List<Transform>();
        private readonly List<Transform> _allExteriorBodyTransforms = new List<Transform>(48);
        private readonly List<PlanetDiscover.Core.Navigation.SolidBodyCircle> _npcBodyScratch = new List<PlanetDiscover.Core.Navigation.SolidBodyCircle>(64);
        private Transform _lastBoundNpcHeroTarget;
        private AureaNexoCrowdController _crowdController;
        private RuntimeStation _nearestStation;
        private List<AureaNexoContractOffer> _contracts;
        private readonly HashSet<string> _acceptedContractIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly AureaNexoContractBoardRefreshState _boardRefreshState = new AureaNexoContractBoardRefreshState();
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();

        // HUD de distrito + Banner de tregua + Toast (uGUI)
        private Canvas _hudCanvas;
        private Font _hudFont;
        private Text _districtTitleText;
        private Text _districtSubText;
        private Text _truceBadgeText;
        private GameObject _toastRootGo;
        private Text _toastText;
        private float _toastTimer;

        // Modal AAA Obsidiana em UI Toolkit (Artes dedicadas + Retrato NPC + PNGs reais + Painter2D sparkline)
        private UITK.VisualElement _serviceModalBackdrop;
        private UITK.VisualElement _serviceModalWindow;
        private UITK.VisualElement _serviceModalBgArt;
        private UITK.VisualElement _serviceModalPortraitHost;
        private UITK.VisualElement _serviceModalHeaderIconHost;
        private UITK.Label _serviceModalTitleLbl;
        private UITK.Label _serviceModalSubtitleLbl;
        private UITK.VisualElement _serviceModalBalanceHost;
        private UITK.ScrollView _serviceModalScroll;
        private UITK.VisualElement _serviceModalContent;
        private UITK.VisualElement _serviceModalFooter;
        private UITK.IVisualElementScheduledItem _modalLiveTick;
        private UITK.Button _contractsRenewBtn;
        private ActiveServiceModalKind _activeModalKind = ActiveServiceModalKind.None;
        private bool _serviceModalOpen;
        private int _exchangeBatchSize = 1; // 1, 5, 10, ou <= 0 para MAX
        private bool _exchangeBatchIsMax;
        private int _exchangeOpenedHourSeed = -1;
        private bool _lastCustomModalIsDocks;
        private string _lastCustomModalTitle = "";
        private string _lastCustomModalBody = "";
        private string _lastCustomModalHeaderIcon = "";
        private List<(string Label, Action OnClick, string IconPath)> _lastCustomModalButtons;
        private float _pendingRestoreScrollY = -1f;
        private ActiveServiceModalKind _pendingRestoreScrollKind = ActiveServiceModalKind.None;

        // Modais AAA nativos integrados diretamente as entradas dos predios de Aurea-Nexo!
        private UIThemeAndPanelManager _uiTheme;
        private ShipEquipmentModalView _shipEquipModal;
        private DwarfMerchantAndBlacksmithModal _dwarfModal;
        private KoorDwarfShopPanel _aureaShopPanel;
        private KitchenCookingModalView _kitchenModal;
        private SaveSlotsModalPanel _saveSlotsModal;
        private CheckpointBannerUI _checkpointBanner;
        private bool _checkpointVaultAutoSavedInRange;
        private bool _isTearingDown;

        private void Awake()
        {
            _isTearingDown = false;
        }

        private void OnEnable()
        {
            _isTearingDown = false;
        }

        private void Start()
        {
            HeroMoveSpeed = TerraNovaLocomotionRules.UnifiedHeroMoveSpeedMetersPerSec; // DS-215: mesma velocidade em todos os mapas
            InitializeHub();
        }

        public void InitializeHub()
        {
            InitializeHub(null);
        }

        public void InitializeHub(GameSession injectedSession)
        {
            if (IsInitialized) return;
            IsInitialized = true;

            _session = injectedSession ?? KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession();
            KharDunSceneRuntimeController.SharedPhase1Session = _session;
            _session.SynchronizeChronologicalStoryProgress();
            _session.LiveWorldPoseSync = SyncLiveHeroPoseToSession;
            _loader = new AureaNexoAssetSlotLoader();
            _contracts = AureaNexoHubRules.BuildDefaultContracts();
            SyncContractsFromSession();

            EnsureCameraAndLighting();
            BuildCosmicSkyAndPlanetBackdrop();
            BuildCityBaseMesh();
            PopulateDropIn3DAssets();
            BuildUrbanLandscapingAndLampLights();
            BuildPlazaReflectionProbe();
            SpawnLivingCrowd();
            SpawnHeroAndPet();
            BindHeroTargetToExteriorNpcDrivers();
            BuildOverlayHud();
            EnsureUnifiedCityHudAndSystems();

            // Trava oficial em runtime/EditMode: garante que todos os 47 interagíveis [F] possuem visual 3D renderizável (<24m).
            LastVisualGuardFailures = InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "AureaNexo");

            if (Application.isPlaying && _session != null)
            {
                SyncLiveHeroPoseToSession(_session);
                var autoSaveRes = _session.TryAutoSaveOnFirstPlanetEntry(
                    "planet_aurea_nexo",
                    AureaNexoLocalizationCatalog.GetDistrictName(AureaNexoDistrict.AtrioDoSoberano, CityLanguage),
                    AureaNexoWorldData.SceneName,
                    out _);
                if (autoSaveRes.Ok)
                    ShowToast(autoSaveRes.Message, 3.6f);
                else
                    ShowToast(AureaNexoLocalizationCatalog.GetTruceNoticeBody(CityLanguage), 4.0f);
            }
        }

        public void SyncContractsFromSession()
        {
            if (_contracts == null)
                _contracts = AureaNexoHubRules.BuildDefaultContracts();
            for (int i = 0; i < _contracts.Count; i++)
            {
                var c = _contracts[i];
                if (c == null) continue;
                bool done = _session != null && _session.IsAureaNexoContractCompleted(c.ContractId);
                c.Completed = done;
                if (done)
                {
                    c.Accepted = true;
                    _acceptedContractIds.Add(c.ContractId);
                }
                else if (_acceptedContractIds.Contains(c.ContractId))
                {
                    c.Accepted = true;
                }
            }
        }

        public AureaNexoContractProgressSnapshot BuildContractSnapshot(AureaNexoContractOffer offer)
        {
            int leaderLv = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                ? _session.PlayerSquad[0].Level
                : 1;
            bool done = offer != null && (offer.Completed || (_session != null && _session.IsAureaNexoContractCompleted(offer.ContractId)));
            bool accepted = offer != null && (done || offer.Accepted || _acceptedContractIds.Contains(offer.ContractId));
            return new AureaNexoContractProgressSnapshot
            {
                LeaderLevel = leaderLv,
                IsAccepted = accepted,
                AlreadyCompleted = done,
                GetItemCount = itemId => _session?.Inventory != null ? _session.Inventory.GetCount(itemId) : 0,
                GetResourceCount = GetBankResourceAmount,
                GetKillCountForPlanet = planetId => AureaNexoHubRules.CountBestiaryKillsForPlanet(_session?.Bestiary, planetId),
                HasVisitedPlanet = HasSessionVisitedPlanet
            };
        }

        public AureaNexoContractValidationResult EvaluateContract(string contractId)
        {
            var offer = FindContractById(contractId);
            return AureaNexoHubRules.EvaluateContractCompletion(offer, BuildContractSnapshot(offer));
        }

        public bool AcceptContract(string contractId)
        {
            SyncContractsFromSession();
            var offer = FindContractById(contractId);
            if (offer == null || offer.Completed) return false;
            int leaderLv = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                ? _session.PlayerSquad[0].Level
                : 1;
            if (leaderLv < offer.MinLevel) return false;
            offer.Accepted = true;
            _acceptedContractIds.Add(offer.ContractId);
            return true;
        }

        public bool CompleteContract(string contractId, out int levelsGained)
        {
            levelsGained = 0;
            SyncContractsFromSession();
            var offer = FindContractById(contractId);
            if (offer == null) return false;

            var validation = AureaNexoHubRules.EvaluateContractCompletion(offer, BuildContractSnapshot(offer));
            if (!validation.CanComplete)
            {
                if (validation.Status == AureaNexoContractValidationStatus.AlreadyCompleted)
                {
                    offer.Accepted = true;
                    offer.Completed = true;
                }
                return false;
            }

            // Deduz itens e recursos obrigatorios de entrega antes de conceder recompensas (zero exploit!)
            bool allCostsConsumed = true;
            var removedItems = new List<(string itemId, ItemQuality quality, int count)>();
            var adjustedResources = new List<(AureaNexoBankResourceKind kind, int delta)>();
            AureaNexoHubRules.ConsumeContractTurnInCosts(
                offer,
                (itemId, count) =>
                {
                    if (!allCostsConsumed) return;
                    var inv = _session?.Inventory;
                    if (inv == null || count <= 0)
                    {
                        allCostsConsumed = false;
                        return;
                    }
                    inv.EnsureGridSynchronized();
                    var snapshot = new List<(string itemId, ItemQuality quality, int count)>();
                    int remaining = count;
                    for (int i = inv.Stacks.Count - 1; i >= 0 && remaining > 0; i--)
                    {
                        var s = inv.Stacks[i];
                        if (s == null || s.Quantity <= 0 || s.ItemId != itemId) continue;
                        int take = Math.Min(remaining, s.Quantity);
                        snapshot.Add((itemId, s.Quality, take));
                        remaining -= take;
                    }
                    if (remaining == 0 && inv.RemoveItem(itemId, count))
                        removedItems.AddRange(snapshot);
                    else
                        allCostsConsumed = false;
                },
                (kind, delta) =>
                {
                    if (!allCostsConsumed) return false;
                    if (TryAdjustBankResource(kind, delta))
                    {
                        adjustedResources.Add((kind, delta));
                        return true;
                    }
                    allCostsConsumed = false;
                    return false;
                });

            if (!allCostsConsumed)
            {
                var inv = _session?.Inventory;
                if (inv != null)
                {
                    for (int r = removedItems.Count - 1; r >= 0; r--)
                    {
                        var entry = removedItems[r];
                        if (entry.count <= 0) continue;
                        if (!inv.TryAddItemWithReason(entry.itemId, entry.count, out _, entry.quality))
                        {
                            if (inv.OverflowMailbox == null)
                                inv.OverflowMailbox = new List<ItemStack>();
                            inv.OverflowMailbox.Add(new ItemStack
                            {
                                ItemId = entry.itemId,
                                Quality = entry.quality,
                                Quantity = entry.count
                            });
                        }
                    }
                }
                for (int r = 0; r < adjustedResources.Count; r++)
                {
                    if (!TryAdjustBankResource(adjustedResources[r].kind, -adjustedResources[r].delta))
                    {
                        Debug.LogWarning($"[AureaNexo] Falha ao estornar recurso {adjustedResources[r].kind} ({-adjustedResources[r].delta}) no rollback do contrato '{offer.ContractId}'.");
                    }
                }
                return false;
            }

            offer.Accepted = true;
            offer.Completed = true;
            _acceptedContractIds.Add(offer.ContractId);
            if (_session?.Inventory != null)
                _session.Inventory.Gold = (int)Math.Min((long)int.MaxValue, (long)_session.Inventory.Gold + Math.Max(0, offer.RewardSob));
            if (_session != null && offer.RewardCrystalDust > 0)
                _session.CrystalDust = (int)Math.Min((long)int.MaxValue, (long)_session.CrystalDust + offer.RewardCrystalDust);
            if (_session?.PlayerSquad != null)
            {
                int jp = Math.Max(20, offer.RewardXp / 2);
                for (int u = 0; u < _session.PlayerSquad.Count; u++)
                {
                    var unit = _session.PlayerSquad[u];
                    if (unit == null) continue;
                    var award = ExperienceSystem.AwardExperience(unit, offer.RewardXp, jp, _session.PlayerSquad);
                    levelsGained += award.levelsGained;
                }
            }
            // Persiste e notifica somente APOS conceder SOB, Po de Estrela e XP (evita auto-save prematuro com recompensa zero).
            bool markedCompleted = _session != null && _session.MarkAureaNexoContractCompleted(offer.ContractId);
            if (!markedCompleted)
            {
                _session?.NotifyStateChanged();
                _session?.TryAutoPersistActiveCampaignSlot();
            }
            _unifiedCompactHud?.Refresh(_session);
            return true;
        }

        public bool TryRenewContractsBoard(long nowUtcSeconds, out long remainingCooldownSeconds, out bool dailyCapReached)
        {
            if (!AureaNexoHubRules.TryConsumeContractBoardRefresh(_boardRefreshState, nowUtcSeconds, out remainingCooldownSeconds, out dailyCapReached))
                return false;

            _session?.ClearCompletedAureaNexoContracts();
            _acceptedContractIds.Clear();
            _contracts = AureaNexoHubRules.BuildDefaultContracts();
            SyncContractsFromSession();
            _session?.NotifyStateChanged();
            _session?.TryAutoPersistActiveCampaignSlot();
            return true;
        }

        public void RenewContractsBoard()
        {
            long nowUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            TryRenewContractsBoard(nowUtc, out _, out _);
        }

        private AureaNexoContractOffer FindContractById(string contractId)
        {
            if (string.IsNullOrWhiteSpace(contractId)) return null;
            if (_contracts == null)
                _contracts = AureaNexoHubRules.BuildDefaultContracts();
            string trimmed = contractId.Trim();
            for (int i = 0; i < _contracts.Count; i++)
            {
                if (_contracts[i] != null && string.Equals(_contracts[i].ContractId, trimmed, StringComparison.OrdinalIgnoreCase))
                    return _contracts[i];
            }
            return null;
        }

        private int GetBankResourceAmount(AureaNexoBankResourceKind kind)
        {
            if (_session == null) return 0;
            switch (kind)
            {
                case AureaNexoBankResourceKind.Metals: return _session.ResourceMine != null ? _session.ResourceMine.Metals : 0;
                case AureaNexoBankResourceKind.Minerals: return _session.ResourceMine != null ? _session.ResourceMine.Minerals : 0;
                case AureaNexoBankResourceKind.OrganicMatter: return _session.ResourceMine != null ? _session.ResourceMine.OrganicMatter : 0;
                case AureaNexoBankResourceKind.CrystalDust: return _session.CrystalDust;
                default: return 0;
            }
        }

        private bool HasSessionVisitedPlanet(string planetId)
        {
            if (_session == null || string.IsNullOrWhiteSpace(planetId)) return false;
            if (_session.ActivePlanet != null && string.Equals(_session.ActivePlanet.PlanetId, planetId, StringComparison.OrdinalIgnoreCase))
                return true;
            var visited = _session.Story?.VisitedPlanetIds;
            if (visited != null)
            {
                for (int i = 0; i < visited.Count; i++)
                {
                    if (string.Equals(visited[i], planetId, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            var conquered = _session.Journey?.ConqueredPlanetIds;
            if (conquered != null)
            {
                for (int i = 0; i < conquered.Count; i++)
                {
                    if (string.Equals(conquered[i], planetId, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }

        private void SyncLiveHeroPoseToSession(GameSession targetSession)
        {
            if (targetSession == null || _heroActor == null) return;
            if (_activeInteriorSpec != null && _hasSavedExteriorReturnPose)
            {
                targetSession.UpdateLiveHeroPose(
                    _savedExteriorReturnPos.x,
                    _savedExteriorReturnPos.z,
                    _savedExteriorReturnYaw,
                    AureaNexoWorldData.SceneName);
                return;
            }
            targetSession.UpdateLiveHeroPose(
                _heroActor.position.x,
                _heroActor.position.z,
                _heroActor.eulerAngles.y,
                AureaNexoWorldData.SceneName);
        }

        private static readonly float[] MoveSlideAnglesDeg = { 30f, -30f, 55f, -55f, 75f, -75f };

        private void OnDisable()
        {
            _isTearingDown = true;
            ClearMapWalkTarget();
            if (_aureaShopPanel != null && _aureaShopPanel.IsOpen)
                _aureaShopPanel.Close();
            CloseServiceModal();
            UIInputBlocker.SetModalOpen(ModalGateOwner, false);
        }

        private void OnDestroy()
        {
            _isTearingDown = true;
            ClearMapWalkTarget();
            CleanupInteriorsOnDestroy();
            _smartOccluderFader.RestoreAll();
            CleanupNpcDialogue();
            CleanupUnifiedCityHudSubscriptions();
            if (_dwarfModal != null)
                _dwarfModal.OnTradeCompleted -= HandleDwarfTradeCompleted;
            if (_aureaShopPanel != null)
            {
                _aureaShopPanel.OnTradeCompleted -= HandleDwarfTradeCompleted;
                if (_aureaShopPanel.IsOpen)
                    _aureaShopPanel.Close();
            }
            DestroyServiceModalUi();
            if (_session != null && _session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                _session.LiveWorldPoseSync = null;
            _serviceModalOpen = false;
            UIInputBlocker.SetModalOpen(ModalGateOwner, false);
        }

        private bool IsAnyModalOpen()
        {
            return _serviceModalOpen
                || UIInputBlocker.IsModalOpen
                || PartyUiInputGate.IsBlocking
                || IsNpcDialogueOpen
                || IsGameplayUiBlockingWorld()
                || (_shipEquipModal != null && _shipEquipModal.IsOpen)
                || (_dwarfModal != null && _dwarfModal.IsOpen)
                || (_aureaShopPanel != null && _aureaShopPanel.IsOpen)
                || (_kitchenModal != null && _kitchenModal.IsOpen)
                || (_saveSlotsModal != null && _saveSlotsModal.IsVisibleOrClosing);
        }

        private void Update()
        {
            if (!Application.isPlaying || !IsInitialized) return;
            float dt = Mathf.Min(0.05f, Time.deltaTime);

            UpdateInteriorFade(Mathf.Min(0.05f, Time.unscaledDeltaTime));
            TickToast(dt);
            if (_horizonPlanetTransform != null && _cosmosBackdropRoot != null && _cosmosBackdropRoot.activeInHierarchy)
                _horizonPlanetTransform.Rotate(Vector3.up, 0.85f * dt, Space.Self);

            PollGlobalShortcutsInCity();
            HandleHotkeys();

            if (!IsInsideInterior && _heroActor != _lastBoundNpcHeroTarget)
                BindHeroTargetToExteriorNpcDrivers();

            if (_hasMapWalkTarget && (IsInsideInterior || _observatoryTempOverviewActive || IsInteriorFadeActive))
                ClearMapWalkTarget();

            bool uiBlocked = IsAnyModalOpen() || IsInteriorFadeActive;
            if (!uiBlocked)
            {
                if (!IsCosmicOverviewActive)
                {
                    TickHeroLocomotion(dt);
                    UpdatePetCompanion(dt);
                    TickNearestStation();
                }
                else
                {
                    if (_jumpOffsetY > 0f || _jumpVelocityY != 0f)
                        TickHeroJumpAndFloorSettle(dt);
                    _worldPrompt.Hide(Time.unscaledDeltaTime);
                }
                TickOrbitCameraInput(dt);
            }
            else
            {
                if (!IsInteriorFadeActive && (_jumpOffsetY > 0f || _jumpVelocityY != 0f))
                    TickHeroJumpAndFloorSettle(dt);
                _worldPrompt.Hide(Time.unscaledDeltaTime);
            }

            if (_crowdController != null && !IsInsideInterior)
                _crowdController.TickCrowd(dt, _heroActor, MainCamera);

            UpdateCamera(dt);
            UpdateDistrictHud();
            SuppressLowHpBloodOverlayForTruceMode();
        }

        // ==================== CONSTRUÇÃO DO MUNDO BÁSICO & BACKDROP CÓSMICO ====================
        private void EnsureCameraAndLighting()
        {
            if (MainCamera == null) MainCamera = Camera.main;
            if (MainCamera == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                MainCamera = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
                var urp = go.AddComponent<UniversalAdditionalCameraData>();
                urp.renderPostProcessing = true;
            }
            MainCamera.clearFlags = CameraClearFlags.SolidColor;
            MainCamera.backgroundColor = new Color(0.012f, 0.018f, 0.042f, 1f);
            MainCamera.fieldOfView = 56f;
            MainCamera.nearClipPlane = 0.12f;
            MainCamera.farClipPlane = 2600f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.38f, 0.44f, 0.58f);
            RenderSettings.ambientEquatorColor = new Color(0.34f, 0.35f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.23f, 0.30f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.075f, 0.105f, 0.165f);
            RenderSettings.fogDensity = 0.0012f;
            BiomeVisualPolishUtility.EnsureBiomePostVolume(transform, "AureaNexo_BiomePostVolume", BiomePostPreset.AureaNexo);

            Light sun = null;
            var existingSunGo = GameObject.Find("Sun_AureaNexo_Astral");
            if (existingSunGo != null) sun = existingSunGo.GetComponent<Light>();
            if (sun == null)
            {
                var allLights = FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < allLights.Length; i++)
                {
                    if (allLights[i] != null && allLights[i].type == LightType.Directional && allLights[i].name != "Fill_AureaNexo_MoonSilver")
                    {
                        sun = allLights[i];
                        break;
                    }
                }
            }
            if (sun == null)
            {
                var sunGo = new GameObject("Sun_AureaNexo_Astral");
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.color = new Color(1.00f, 0.94f, 0.84f);
                sun.intensity = 2.25f;
                sunGo.transform.rotation = Quaternion.Euler(46f, -34f, 0f);
            }
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.82f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;

            var existingFillGo = GameObject.Find("Fill_AureaNexo_MoonSilver");
            Light fill;
            if (existingFillGo == null)
            {
                var fillGo = new GameObject("Fill_AureaNexo_MoonSilver");
                fillGo.transform.SetParent(transform, false);
                fill = fillGo.AddComponent<Light>();
                fill.type = LightType.Directional;
                fill.color = new Color(0.84f, 0.88f, 1.00f);
                fillGo.transform.rotation = Quaternion.Euler(28f, 146f, 0f);
            }
            else
            {
                fill = existingFillGo.GetComponent<Light>() ?? existingFillGo.AddComponent<Light>();
            }
            fill.intensity = 0.42f;
            fill.shadows = LightShadows.None;
        }

        private void BuildCosmicSkyAndPlanetBackdrop()
        {
            _cosmosBackdropRoot = new GameObject("AureaNexo_CosmicVistaBackdrop");
            _cosmosBackdropRoot.transform.SetParent(transform, false);

            var planetBelow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            planetBelow.name = "VfxOrbitalPlanetHorizonBelow";
            SafeDestroy(planetBelow.GetComponent<Collider>());
            planetBelow.transform.SetParent(_cosmosBackdropRoot.transform, false);
            planetBelow.transform.position = new Vector3(0f, -720f, 140f);
            planetBelow.transform.localScale = Vector3.one * 1240f;
            _horizonPlanetTransform = planetBelow.transform;
            var pMr = planetBelow.GetComponent<MeshRenderer>();
            if (pMr != null)
            {
                string prefix = AureaNexoWorldData.ConfederatedPlanetTexturePrefix;
                var albedo = Resources.Load<Texture2D>($"{prefix}_albedo") ?? Resources.Load<Texture2D>($"{prefix}_tex");
                var normal = Resources.Load<Texture2D>($"{prefix}_normal");
                var emissive = Resources.Load<Texture2D>($"{prefix}_emissive");
                var clouds = Resources.Load<Texture2D>("Textures/Planets/planet_clouds_realistic");
                var realisticSh = Resources.Load<Shader>("Shaders/Environment/PD_RealisticPlanet")
                               ?? Shader.Find("PlanetDiscover/Environment/RealisticPlanet");

                Material pMat;
                if (realisticSh != null && realisticSh.isSupported && albedo != null)
                {
                    pMat = new Material(realisticSh) { name = "MAT_AureaNexo_HorizonConfederatedPlanet" };
                    pMat.SetTexture("_BaseMap", albedo);
                    if (normal != null) { pMat.SetTexture("_BumpMap", normal); pMat.EnableKeyword("_NORMALMAP"); }
                    if (emissive != null) { pMat.SetTexture("_EmissionMap", emissive); pMat.EnableKeyword("_EMISSION"); }
                    if (clouds != null) pMat.SetTexture("_CloudMap", clouds);
                    pMat.SetColor("_BaseColor", Color.white);
                    pMat.SetFloat("_BumpScale", 1.25f);
                    pMat.SetColor("_EmissionColor", new Color(1.00f, 0.92f, 0.72f, 1f));
                    pMat.SetFloat("_EmissionStrength", 1.95f);
                    pMat.SetFloat("_NightOnlyEmission", 0.35f);
                    pMat.SetFloat("_CloudOpacity", 0.24f);
                    pMat.SetColor("_AtmosphereColor", new Color(0.28f, 0.82f, 1.00f, 1f));
                    pMat.SetFloat("_AtmosphereIntensity", 0.95f);
                    pMat.SetFloat("_AmbientSpace", 0.38f);
                    pMat.SetVector("_SunWorldPos", new Vector4(1200f, 1400f, -900f, 1f));
                }
                else
                {
                    var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    pMat = new Material(sh) { name = "MAT_AureaNexo_HorizonPlanet" };
                    if (albedo != null) { pMat.SetTexture("_BaseMap", albedo); pMat.SetColor("_BaseColor", Color.white); }
                    else pMat.SetColor("_BaseColor", new Color(0.22f, 0.36f, 0.56f, 1f));
                    pMat.SetFloat("_Smoothness", 0.42f);
                    pMat.EnableKeyword("_EMISSION");
                    if (emissive != null) { pMat.SetTexture("_EmissionMap", emissive); pMat.SetColor("_EmissionColor", new Color(1.0f, 0.88f, 0.54f) * 1.4f); }
                    else pMat.SetColor("_EmissionColor", new Color(0.08f, 0.18f, 0.30f));
                }
                pMr.sharedMaterial = pMat;
                pMr.shadowCastingMode = ShadowCastingMode.Off;
                pMr.receiveShadows = false;
            }

            // Halo atmosférico AAA azul-dourado envolvendo o Planeta Confederado Galáctico abaixo da cidade
            var atmoSh = Resources.Load<Shader>("Shaders/Environment/PD_PlanetAtmosphere")
                      ?? Shader.Find("PlanetDiscover/Environment/PlanetAtmosphere");
            if (atmoSh != null)
            {
                var atmo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                atmo.name = "VfxOrbitalPlanetHorizonAtmosphere";
                SafeDestroy(atmo.GetComponent<Collider>());
                atmo.transform.SetParent(_cosmosBackdropRoot.transform, false);
                atmo.transform.position = planetBelow.transform.position;
                atmo.transform.localScale = Vector3.one * (1240f * 1.055f);
                var amr = atmo.GetComponent<MeshRenderer>();
                if (amr != null)
                {
                    var amat = new Material(atmoSh) { name = "MAT_AureaNexo_HorizonAtmo" };
                    amat.SetColor("_AtmosphereColor", new Color(0.26f, 0.82f, 1.00f, 1f));
                    amat.SetFloat("_FresnelPower", 3.2f);
                    amat.SetFloat("_Intensity", 1.18f);
                    amat.SetVector("_SunWorldPos", new Vector4(1200f, 1400f, -900f, 1f));
                    amat.renderQueue = (int)RenderQueue.Transparent + 6;
                    amr.sharedMaterial = amat;
                    amr.shadowCastingMode = ShadowCastingMode.Off;
                    amr.receiveShadows = false;
                }
            }

            // Hemisfério superior (eixo local +Z girado para +Y) com r=1400m fora do planeta abaixo (y=-720, r=620)
            var starsGo = new GameObject("VfxCosmicStarfield");
            starsGo.transform.SetParent(_cosmosBackdropRoot.transform, false);
            starsGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = starsGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = 900;
            main.startLifetime = 9999f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(2.0f, 5.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.75f, 0.88f, 1.00f, 0.92f),
                new Color(1.00f, 0.92f, 0.72f, 0.88f));
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 900) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 1400f;
            shape.radiusThickness = 0.08f;
            var psr = starsGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = VfxObjectPoolAndLibrary.GetMicroParticleMaterial(2)
                ?? SkillWorldVfx.MaterialFor(AetherMagicArtEffect3DController.GetSoftGlowTexture(), additive: true);
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            ps.Play();

            BuildPlazaAmbientDustMotes();
        }

        private void BuildCityBaseMesh()
        {
            _cityBaseRoot = GameObject.Find("aurea_nexo_city_base_World3D");
            if (_cityBaseRoot == null)
            {
                var prefab = Resources.Load<GameObject>(AureaNexoWorldData.CityBaseModelPath);
                if (prefab != null)
                {
                    _cityBaseRoot = Instantiate(prefab);
                    _cityBaseRoot.name = "aurea_nexo_city_base_World3D";
                    _cityBaseRoot.transform.position = Vector3.zero;
                    _cityBaseRoot.transform.rotation = Quaternion.identity;
                }
                else
                {
                    _cityBaseRoot = new GameObject("aurea_nexo_city_base_World3D");
                    var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    floor.name = "FallbackPlazaFloor";
                    floor.transform.SetParent(_cityBaseRoot.transform, false);
                    floor.transform.localPosition = new Vector3(0f, -0.5f, 0f);
                    floor.transform.localScale = new Vector3(76f, 0.5f, 76f);
                }
            }

            _loader.BindManifestMaterials(_cityBaseRoot, AureaNexoWorldData.CityBaseManifestPath);

            foreach (var mf in _cityBaseRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null)
                    mf.gameObject.AddComponent<MeshCollider>();
            }
        }

        private void PopulateDropIn3DAssets()
        {
            var old = GameObject.Find("AureaNexo_DropIn3D_Slots");
            if (old != null) SafeDestroy(old);

            _dropInSlotsRoot = new GameObject("AureaNexo_DropIn3D_Slots");
            _dropInSlotsRoot.transform.SetParent(transform, false);

            var slots = AureaNexoWorldData.GetCityAssetSlots();
            LastAssetLoadReport = _loader.PopulateSlots(_dropInSlotsRoot.transform, slots, addColliders: true);

            _stations.Clear();
            _npcBodyTransforms.Clear();
            for (int i = 0; i < LastAssetLoadReport.Slots.Count; i++)
            {
                var ps = LastAssetLoadReport.Slots[i];
                if (ps.RootObject == null) continue;
                if (ps.Spec.Category == AureaNexoAssetCategory.Npc)
                    _npcBodyTransforms.Add(ps.RootObject.transform);
                if (!ps.Spec.IsInteractable) continue;

                var comp = ps.RootObject.AddComponent<AureaNexoInteractableStation>();
                comp.SlotId = ps.Spec.SlotId;
                comp.StationKind = ps.Spec.StationKind;
                comp.SearchRadiusMeters = Mathf.Max(2.0f, ps.Spec.InteractRadiusMeters * 0.65f);

                _stations.Add(new RuntimeStation
                {
                    Spec = ps.Spec,
                    WorldPos = ps.RootObject.transform.position,
                    StationComponent = comp
                });
            }

            Debug.Log($"[AureaNexo] {LastAssetLoadReport.CustomLoadedCount}/{LastAssetLoadReport.Slots.Count} modelos 3D reais carregados; {LastAssetLoadReport.ProxyActiveCount} proxies; {_stations.Count} estações/entradas [F] ativas.");
        }

        private void BuildPlazaAmbientDustMotes()
        {
            if (_cosmosBackdropRoot == null) return;
            var motesGo = new GameObject("VfxPlazaGoldenDustMotes");
            motesGo.transform.SetParent(_cosmosBackdropRoot.transform, false);
            motesGo.transform.localPosition = new Vector3(0f, 4.5f, 0f);

            var ps = motesGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 140;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 9.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.88f, 0.52f, 0.55f),
                new Color(0.75f, 0.96f, 1.00f, 0.42f));

            var em = ps.emission;
            em.rateOverTime = 20f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(72f, 8.5f, 72f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.22f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.18f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.78f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var psr = motesGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = VfxObjectPoolAndLibrary.GetMicroParticleMaterial(0)
                ?? SkillWorldVfx.MaterialFor(AetherMagicArtEffect3DController.GetSoftGlowTexture(), additive: true);
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            ps.Play();
        }

        private void BuildPlazaReflectionProbe()
        {
            var old = GameObject.Find("AureaNexo_PlazaReflectionProbe");
            if (old != null) SafeDestroy(old);

            var go = new GameObject("AureaNexo_PlazaReflectionProbe");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, 14f, 0f);

            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.resolution = 128;
            probe.size = new Vector3(420f, 160f, 420f);
            probe.center = Vector3.zero;
            probe.hdr = true;
            probe.intensity = 1.0f;
            probe.blendDistance = 8f;
            probe.importance = 1;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(0.035f, 0.058f, 0.115f, 1f);
            probe.farClipPlane = 1600f;

            _plazaReflectionProbe = probe;
            if (Application.isPlaying)
                probe.RenderProbe();
        }

        private void BuildUrbanLandscapingAndLampLights()
        {
            if (_dropInSlotsRoot == null) return;

            var landscapingRoot = new GameObject("AureaNexo_UrbanLandscaping");
            landscapingRoot.transform.SetParent(_dropInSlotsRoot.transform, false);

            // 1) Luzes Point quentes/ciano sem sombra nos postes existentes da Praça, Anel e Lanternas
            // (espaçamento >= 11..126m mantém no máximo ~2 luzes por objeto -> seguro no URP Forward)
            if (LastAssetLoadReport?.Slots != null)
            {
                for (int i = 0; i < LastAssetLoadReport.Slots.Count; i++)
                {
                    var ps = LastAssetLoadReport.Slots[i];
                    if (ps?.RootObject == null || ps.Spec == null) continue;
                    string id = ps.Spec.SlotId;
                    if (string.IsNullOrEmpty(id)) continue;

                    if (id.StartsWith("Prop_Plaza_Lamp_", StringComparison.Ordinal))
                    {
                        AttachShadowlessPointLight(ps.RootObject.transform, "LampLight_WarmGold",
                            new Vector3(0f, 4.4f, 0f), new Color(1.00f, 0.80f, 0.46f), 2.6f, 13.5f);
                    }
                    else if (id.StartsWith("Prop_StarRing_Lamp_", StringComparison.Ordinal))
                    {
                        AttachShadowlessPointLight(ps.RootObject.transform, "LampLight_CoolCyanGold",
                            new Vector3(0f, 4.6f, 0f), new Color(0.58f, 0.86f, 1.00f), 2.8f, 14.0f);
                    }
                    else if (id.StartsWith("Prop_Lantern_Apoth_", StringComparison.Ordinal))
                    {
                        AttachShadowlessPointLight(ps.RootObject.transform, "LanternLight_Apothecary",
                            new Vector3(0f, 1.9f, 0f), new Color(0.38f, 0.96f, 0.78f), 2.1f, 10.5f);
                    }
                    else if (id.StartsWith("Prop_Lantern_Tavern_", StringComparison.Ordinal))
                    {
                        AttachShadowlessPointLight(ps.RootObject.transform, "LanternLight_Tavern",
                            new Vector3(0f, 1.9f, 0f), new Color(1.00f, 0.68f, 0.34f), 2.1f, 10.5f);
                    }
                }
            }

            const string jacarandaPath = "Models/EnvironmentKit/Phase2/vm_jacaranda_tree";
            const string willowPath = "Models/EnvironmentKit/Phase2/vm_tree_willow_glass";
            const string bushPath = "Models/EnvironmentKit/Phase2/vm_lupine_bush";
            const string lilyPath = "Models/EnvironmentKit/Phase2/vm_flower_glass_lily";
            const string bannerPath = "Models/EnvironmentKit/Phase10/f10_wall_banner_standard";
            const string brazierPath = "Models/EnvironmentKit/Phase1/int_standing_brazier_fire";

            var jacarandaPrefab = Resources.Load<GameObject>(jacarandaPath);
            var willowPrefab = Resources.Load<GameObject>(willowPath);
            var bushPrefab = Resources.Load<GameObject>(bushPath);
            var lilyPrefab = Resources.Load<GameObject>(lilyPath);
            var bannerPrefab = Resources.Load<GameObject>(bannerPath);
            var brazierPrefab = Resources.Load<GameObject>(brazierPath);

            // 2) Anel verde da Praça Central (fora da trilha de multidão R=30.8m e fora dos portões Arch_StarGate)
            for (int k = 0; k < 8; k++)
            {
                float treeDeg = 22.5f + k * 45f + (k % 2 == 0 ? -6.5f : 6.5f);
                float treeRad = treeDeg * Mathf.Deg2Rad;
                float tx = 34.8f * Mathf.Cos(treeRad);
                float tz = 34.8f * Mathf.Sin(treeRad);
                float ty = AureaNexoWorldData.SampleWalkableFloorY(tx, tz, out bool tOk);
                if (tOk)
                {
                    bool useJacaranda = (k % 2 == 0);
                    SpawnEnvKitProp(
                        landscapingRoot.transform,
                        useJacaranda ? jacarandaPrefab : willowPrefab,
                        useJacaranda ? jacarandaPath : willowPath,
                        $"Landscaping_PlazaTree_{k:00}",
                        new Vector3(tx, ty, tz),
                        yawDeg: treeDeg * 2.1f + 35f,
                        targetHeight: useJacaranda ? 7.8f : 7.2f,
                        embedY: 0.06f,
                        castShadows: true);

                    float bRad = (treeDeg + (k % 2 == 0 ? 2.4f : -2.4f)) * Mathf.Deg2Rad;
                    float bx = 34.4f * Mathf.Cos(bRad);
                    float bz = 34.4f * Mathf.Sin(bRad);
                    SpawnEnvKitProp(landscapingRoot.transform, bushPrefab, bushPath,
                        $"Landscaping_PlazaBush_{k:00}",
                        new Vector3(bx, AureaNexoWorldData.SampleWalkableFloorY(bx, bz, out _), bz),
                        yawDeg: treeDeg + 90f, targetHeight: 1.25f, embedY: 0.03f, castShadows: false);
                }

                // Flores de cristal ao lado das 8 jardineiras existentes (R=16.5m)
                float pDeg = 22.5f + k * 45f;
                float pRad = pDeg * Mathf.Deg2Rad;
                float tanX = -Mathf.Sin(pRad);
                float tanZ = Mathf.Cos(pRad);
                float px = 16.5f * Mathf.Cos(pRad);
                float pz = 16.5f * Mathf.Sin(pRad);
                for (int side = -1; side <= 1; side += 2)
                {
                    float fx = px + tanX * (side * 2.15f);
                    float fz = pz + tanZ * (side * 2.15f);
                    float fy = AureaNexoWorldData.SampleWalkableFloorY(fx, fz, out bool fOk);
                    if (!fOk) continue;
                    SpawnEnvKitProp(landscapingRoot.transform, lilyPrefab, lilyPath,
                        $"Landscaping_PlanterLily_{k:00}_{(side < 0 ? "L" : "R")}",
                        new Vector3(fx, fy, fz),
                        yawDeg: pDeg + side * 40f, targetHeight: 0.85f, embedY: 0.02f, castShadows: false);
                }
            }

            // 3) Os 8 Vales da Estrela (R=76.5m, ±5.2° do eixo mantendo corredor livre)
            for (int k = 0; k < 8; k++)
            {
                float baseDeg = 22.5f + k * 45f;
                float leftRad = (baseDeg - 5.2f) * Mathf.Deg2Rad;
                float lx = 76.5f * Mathf.Cos(leftRad);
                float lz = 76.5f * Mathf.Sin(leftRad);
                float ly = AureaNexoWorldData.SampleWalkableFloorY(lx, lz, out bool lOk);
                if (lOk)
                {
                    bool useWillow = (k % 2 == 1);
                    SpawnEnvKitProp(
                        landscapingRoot.transform,
                        useWillow ? willowPrefab : jacarandaPrefab,
                        useWillow ? willowPath : jacarandaPath,
                        $"Landscaping_ValleyTree_{k:00}",
                        new Vector3(lx, ly, lz),
                        yawDeg: baseDeg + 20f,
                        targetHeight: useWillow ? 6.2f : 6.6f,
                        embedY: 0.06f,
                        castShadows: true);
                }

                float rightRad = (baseDeg + 5.2f) * Mathf.Deg2Rad;
                float rx = 76.5f * Mathf.Cos(rightRad);
                float rz = 76.5f * Mathf.Sin(rightRad);
                float ry = AureaNexoWorldData.SampleWalkableFloorY(rx, rz, out bool rOk);
                if (rOk)
                {
                    SpawnEnvKitProp(landscapingRoot.transform, bushPrefab, bushPath,
                        $"Landscaping_ValleyBush_{k:00}",
                        new Vector3(rx, ry, rz),
                        yawDeg: baseDeg + 140f, targetHeight: 1.35f, embedY: 0.03f, castShadows: false);
                    float fx = 75.2f * Mathf.Cos(rightRad);
                    float fz = 75.2f * Mathf.Sin(rightRad);
                    SpawnEnvKitProp(landscapingRoot.transform, lilyPrefab, lilyPath,
                        $"Landscaping_ValleyLily_{k:00}",
                        new Vector3(fx, AureaNexoWorldData.SampleWalkableFloorY(fx, fz, out _), fz),
                        yawDeg: baseDeg - 30f, targetHeight: 0.88f, embedY: 0.02f, castShadows: false);
                }
            }

            // 4) Grande Avenida Circular Externa (R=177.5m, longe dos píeres Leste/Oeste e eixos diagonais)
            for (int k = 0; k < 8; k++)
            {
                float oDeg = 22.5f + k * 45f;
                float oRad = oDeg * Mathf.Deg2Rad;
                float ox = 177.5f * Mathf.Cos(oRad);
                float oz = 177.5f * Mathf.Sin(oRad);
                float oy = AureaNexoWorldData.SampleWalkableFloorY(ox, oz, out bool oOk);
                if (!oOk) continue;

                bool useJacaranda = (k % 2 == 0);
                SpawnEnvKitProp(
                    landscapingRoot.transform,
                    useJacaranda ? jacarandaPrefab : willowPrefab,
                    useJacaranda ? jacarandaPath : willowPath,
                    $"Landscaping_OuterTree_{k:00}",
                    new Vector3(ox, oy, oz),
                    yawDeg: oDeg + 70f,
                    targetHeight: 8.2f,
                    embedY: 0.06f,
                    castShadows: true);

                for (int side = -1; side <= 1; side += 2)
                {
                    float sRad = (oDeg + side * 4.0f) * Mathf.Deg2Rad;
                    float sx = 176.5f * Mathf.Cos(sRad);
                    float sz = 176.5f * Mathf.Sin(sRad);
                    float sy = AureaNexoWorldData.SampleWalkableFloorY(sx, sz, out bool sOk);
                    if (!sOk) continue;
                    bool isBush = side < 0;
                    SpawnEnvKitProp(
                        landscapingRoot.transform,
                        isBush ? bushPrefab : lilyPrefab,
                        isBush ? bushPath : lilyPath,
                        $"Landscaping_OuterFlora_{k:00}_{(isBush ? "B" : "L")}",
                        new Vector3(sx, sy, sz),
                        yawDeg: oDeg + side * 65f,
                        targetHeight: isBush ? 1.40f : 0.92f,
                        embedY: 0.03f,
                        castShadows: false);
                }
            }

            // 5) Estandartes Imperiais (Phase10) flanqueando os 8 Arch_StarGate + Cidadela e Contratos
            for (int k = 0; k < 8; k++)
            {
                float gDeg = k * 45f;
                float gRad = gDeg * Mathf.Deg2Rad;
                float cg = Mathf.Cos(gRad);
                float sg = Mathf.Sin(gRad);
                float tanX = -sg;
                float tanZ = cg;
                float yawInward = Mathf.Atan2(-cg, -sg) * Mathf.Rad2Deg;
                for (int side = -1; side <= 1; side += 2)
                {
                    float bx = cg * 36.2f + tanX * (side * 7.2f);
                    float bz = sg * 36.2f + tanZ * (side * 7.2f);
                    float by = AureaNexoWorldData.SampleWalkableFloorY(bx, bz, out bool bOk);
                    if (!bOk) continue;
                    SpawnEnvKitProp(landscapingRoot.transform, bannerPrefab, bannerPath,
                        $"Landscaping_StarGateBanner_{k:00}_{(side < 0 ? "L" : "R")}",
                        new Vector3(bx, by, bz),
                        yawDeg: yawInward, targetHeight: 4.6f, embedY: 0.0f, castShadows: true);
                }
            }
            SpawnEnvKitProp(landscapingRoot.transform, bannerPrefab, bannerPath, "Landscaping_CitadelBanner_W",
                new Vector3(-10.5f, AureaNexoWorldData.SampleWalkableFloorY(-10.5f, 108.5f, out _), 108.5f), 180f, 5.2f, 0f, true);
            SpawnEnvKitProp(landscapingRoot.transform, bannerPrefab, bannerPath, "Landscaping_CitadelBanner_E",
                new Vector3(10.5f, AureaNexoWorldData.SampleWalkableFloorY(10.5f, 108.5f, out _), 108.5f), 180f, 5.2f, 0f, true);
            SpawnEnvKitProp(landscapingRoot.transform, bannerPrefab, bannerPath, "Landscaping_ContractsBanner_W",
                new Vector3(-10.5f, AureaNexoWorldData.SampleWalkableFloorY(-10.5f, -108.5f, out _), -108.5f), 0f, 5.0f, 0f, true);
            SpawnEnvKitProp(landscapingRoot.transform, bannerPrefab, bannerPath, "Landscaping_ContractsBanner_E",
                new Vector3(10.5f, AureaNexoWorldData.SampleWalkableFloorY(10.5f, -108.5f, out _), -108.5f), 0f, 5.0f, 0f, true);

            // 6) Braseiros flamejantes (Phase1) flanqueando escadarias da Cidadela/Contratos e portais cardeais
            var brazierSpots = new (string name, float x, float z, bool addLight)[]
            {
                ("Landscaping_Brazier_Citadel_W",   -8.2f,  104.5f, true),
                ("Landscaping_Brazier_Citadel_E",    8.2f,  104.5f, true),
                ("Landscaping_Brazier_Contracts_W", -8.2f, -102.0f, true),
                ("Landscaping_Brazier_Contracts_E",  8.2f, -102.0f, true),
                ("Landscaping_Brazier_GateN_W",     -5.8f,   34.8f, false),
                ("Landscaping_Brazier_GateN_E",      5.8f,   34.8f, false),
                ("Landscaping_Brazier_GateS_W",     -5.8f,  -34.8f, false),
                ("Landscaping_Brazier_GateS_E",      5.8f,  -34.8f, false),
                ("Landscaping_Brazier_GateE_N",     34.8f,    5.8f, false),
                ("Landscaping_Brazier_GateE_S",     34.8f,   -5.8f, false),
                ("Landscaping_Brazier_GateW_N",    -34.8f,    5.8f, false),
                ("Landscaping_Brazier_GateW_S",    -34.8f,   -5.8f, false),
            };
            for (int i = 0; i < brazierSpots.Length; i++)
            {
                var bs = brazierSpots[i];
                float by = AureaNexoWorldData.SampleWalkableFloorY(bs.x, bs.z, out bool bOk);
                if (!bOk) continue;
                var brazierGo = SpawnEnvKitProp(landscapingRoot.transform, brazierPrefab, brazierPath, bs.name,
                    new Vector3(bs.x, by, bs.z), yawDeg: 0f, targetHeight: 1.95f, embedY: 0.0f, castShadows: true);
                if (bs.addLight && brazierGo != null)
                {
                    AttachShadowlessPointLight(brazierGo.transform, "BrazierLight_Warm",
                        new Vector3(0f, 1.95f, 0f), new Color(1.00f, 0.58f, 0.22f), 2.0f, 10.0f);
                }
            }
        }

        private static void AttachShadowlessPointLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var lt = go.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = color;
            lt.intensity = intensity;
            lt.range = range;
            lt.shadows = LightShadows.None;
            lt.renderMode = LightRenderMode.Auto;
        }

        private static GameObject SpawnEnvKitProp(
            Transform parent,
            GameObject prefab,
            string resourcePath,
            string name,
            Vector3 worldPos,
            float yawDeg,
            float targetHeight,
            float embedY,
            bool castShadows)
        {
            if (prefab == null) return null;
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            var inst = Instantiate(prefab, root.transform);
            inst.name = name + "_Mesh";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;

            var cols = inst.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) SafeDestroy(cols[i]);
            }

            PlanetaryDriveKitDresserBase.EnsureEnvironmentKitMaterialsHaveTextures(inst, resourcePath);

            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            if (renderers != null && renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

                if (targetHeight > 0.05f && b.size.y > 0.01f)
                {
                    float scaleFactor = Mathf.Clamp(targetHeight / b.size.y, 0.01f, 25f);
                    inst.transform.localScale *= scaleFactor;
                    b = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                }

                float dy = (worldPos.y - embedY) - b.min.y;
                if (Mathf.Abs(dy) > 0.002f && Mathf.Abs(dy) < 50f)
                    inst.transform.position += new Vector3(0f, dy, 0f);

                var shadowMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null)
                        renderers[i].shadowCastingMode = shadowMode;
                }
            }
            return root;
        }

        private void SpawnLivingCrowd()
        {
            var old = GameObject.Find("AureaNexo_LivingCrowd");
            if (old != null) SafeDestroy(old);

            var crowdGo = new GameObject("AureaNexo_LivingCrowd");
            crowdGo.transform.SetParent(transform, false);
            _crowdController = crowdGo.AddComponent<AureaNexoCrowdController>();
            _crowdController.Initialize(_loader);
        }

        private void SpawnHeroAndPet()
        {
            Vector3 spawn = new Vector3(AureaNexoWorldData.DefaultSpawnX, AureaNexoWorldData.DefaultSpawnY, AureaNexoWorldData.DefaultSpawnZ);
            float spawnYaw = 0f;
            bool restoredSavedPose = false;
            if (_session != null && _session.ConsumePendingRestoreExactSavedPose())
            {
                bool sceneMatches = string.IsNullOrEmpty(_session.CurrentSaveSceneName)
                    || string.Equals(_session.CurrentSaveSceneName, AureaNexoWorldData.SceneName, StringComparison.OrdinalIgnoreCase);
                if (sceneMatches && (Mathf.Abs(_session.HeroWorldX) > 0.01f || Mathf.Abs(_session.HeroWorldZ) > 0.01f))
                {
                    float savedY = AureaNexoWorldData.SampleWalkableFloorY(_session.HeroWorldX, _session.HeroWorldZ, out bool walkable);
                    if (walkable)
                    {
                        spawn = new Vector3(_session.HeroWorldX, savedY, _session.HeroWorldZ);
                        spawnYaw = _session.HeroYawDegrees;
                        restoredSavedPose = true;
                    }
                }
            }
            _floorY = AureaNexoWorldData.SampleWalkableFloorY(spawn.x, spawn.z, out _);
            spawn.y = _floorY;

            _heroRig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(
                existingPlaceholder: GameObject.Find("Hero_AureaNexo"),
                fallbackSpawnPos: spawn,
                fallbackYawDegrees: spawnYaw,
                session: _session,
                parent: null,
                combatStance: false,
                equipWeapon: false);

            if (_heroRig != null && _heroRig.Transform != null)
            {
                _heroActor = _heroRig.Transform;
                _heroActor.name = "Hero_AureaNexo";
                _heroActor.position = new Vector3(spawn.x, _floorY + _heroRig.FootOffsetY, spawn.z);
                _heroActor.rotation = Quaternion.Euler(0f, spawnYaw, 0f);
                if (restoredSavedPose) OrbitYawDegrees = spawnYaw;
                var leader = _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
                if (leader != null && _session != null)
                    HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, leader, _session.Avatar);
                EnforceHeroTruceHolster();
            }
            else
            {
                var fb = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                fb.name = "Hero_AureaNexo_Fallback";
                fb.transform.position = spawn + Vector3.up;
                _heroActor = fb.transform;
            }

            if (restoredSavedPose && _heroActor != null)
            {
                for (int i = 0; i < _stations.Count; i++)
                {
                    if (_stations[i].Spec.StationKind != AureaNexoStationKind.CheckpointSaveVault) continue;
                    if (Vector2.Distance(
                        new Vector2(_heroActor.position.x, _heroActor.position.z),
                        new Vector2(_stations[i].WorldPos.x, _stations[i].WorldPos.z)) < KharDunSceneRuntimeController.CheckpointRearmRadiusMeters)
                    {
                        _checkpointVaultAutoSavedInRange = true;
                        break;
                    }
                }
            }

            if (_heroActor != null && Application.isPlaying)
            {
                _petController = GetComponent<PetCompanionController>() ?? gameObject.AddComponent<PetCompanionController>();
                _petController.EnsureRoot(transform);
                _petController.WalkableConstraint = pos =>
                {
                    float py = SampleActiveWalkableFloorY(pos.x, pos.z, out bool ok);
                    if (!ok) return false;
                    if (!IsInsideInterior)
                    {
                        float px = pos.x;
                        float pz = pos.z;
                        if (AureaNexoWorldData.ResolveObstaclePushOutXZ(ref px, ref pz, py, 0.34f))
                            return false;
                    }
                    return true;
                };
                UpdatePetCompanion(0f);
            }
        }

        private void BindHeroTargetToExteriorNpcDrivers()
        {
            _lastBoundNpcHeroTarget = _heroActor;
            if (_dropInSlotsRoot != null)
            {
                var drivers = _dropInSlotsRoot.GetComponentsInChildren<AureaNexoStaticNpcLivingDriver>(true);
                for (int i = 0; i < drivers.Length; i++)
                {
                    if (drivers[i] != null)
                        drivers[i].SetHeroTarget(_heroActor);
                }
                return;
            }
            for (int i = 0; i < _npcBodyTransforms.Count; i++)
            {
                var tr = _npcBodyTransforms[i];
                if (tr == null) continue;
                var driver = tr.GetComponent<AureaNexoStaticNpcLivingDriver>()
                    ?? tr.GetComponentInChildren<AureaNexoStaticNpcLivingDriver>(true);
                if (driver != null)
                    driver.SetHeroTarget(_heroActor);
            }
        }

        private void UpdatePetCompanion(float dt)
        {
            if (_petController == null || _session == null || _heroActor == null) return;
            _petController.UpdateLiveForActor(_session, _heroActor, pos => SampleActiveWalkableFloorY(pos.x, pos.z, out _), dt, visible: true, isNight: false);
        }

        // ==================== LOCOMOÇÃO, CÂMERA 360° & VISTA CÓSMICA [V] ====================
        private void HandleHotkeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (_npcDialogueClosedFrame == Time.frameCount) return;
            if (IsAnyModalOpen() || IsInteriorFadeActive || UIInputBlocker.AreGameplayKeysBlocked) return;

            if (kb.vKey.wasPressedThisFrame)
                HandleInteriorToggleOverviewKey();
            if (!UIInputBlocker.AreConfirmKeysBlocked && GameInputBindings.WasPressed(GameInputAction.Interact) && _nearestStation != null)
                InteractWithStation(_nearestStation);
        }

        public void ToggleCosmicOverview()
        {
            if (IsInsideInterior && !_observatoryTempOverviewActive)
            {
                HandleInteriorToggleOverviewKey();
                return;
            }
            if (_observatoryTempOverviewActive)
            {
                ReturnFromObservatoryOrbitalPreview();
                return;
            }
            IsCosmicOverviewActive = !IsCosmicOverviewActive;
            if (IsCosmicOverviewActive && _heroActor != null)
            {
                ClearMapWalkTarget();
                float safeFy = SampleActiveWalkableFloorY(_heroActor.position.x, _heroActor.position.z, out bool walkOk);
                if (walkOk)
                    _floorY = safeFy;
                _jumpOffsetY = 0f;
                _jumpVelocityY = 0f;
                float footOff = _heroRig != null ? _heroRig.FootOffsetY : 0f;
                _heroActor.position = new Vector3(_heroActor.position.x, _floorY + footOff, _heroActor.position.z);
                HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(
                    _heroRig?.AnimatorController, Vector3.zero, _floorY, 0f, false, HeroMoveSpeed);
            }
            GameLanguage lang = CityLanguage;
            ShowToast(IsCosmicOverviewActive
                ? AureaNexoLocalizationCatalog.GetLyceumOpenOverviewButton(lang) + " · 360"
                : AureaNexoLocalizationCatalog.GetDistrictName(CurrentDistrict, lang));
        }

        private void ApplyVerticalFloorAndGravity(float targetFy, float dt)
        {
            if (targetFy < _floorY - 0.18f && _jumpOffsetY <= 0.01f)
            {
                _jumpOffsetY += (_floorY - targetFy);
                _floorY = targetFy;
            }
            else if (_jumpOffsetY > 0.01f && targetFy < _floorY)
            {
                _jumpOffsetY += (_floorY - targetFy);
                _floorY = targetFy;
            }
            else if (_jumpOffsetY > 0.01f && targetFy > _floorY)
            {
                float rise = Mathf.Min(targetFy - _floorY, _jumpOffsetY);
                _floorY += rise;
                _jumpOffsetY -= rise;
            }
            else
            {
                _floorY = Mathf.Lerp(_floorY, targetFy, 1f - Mathf.Exp(-18f * dt));
            }

            if (_jumpOffsetY > 0f || _jumpVelocityY != 0f)
            {
                _jumpOffsetY += _jumpVelocityY * dt;
                _jumpVelocityY -= HeroJumpGravity * dt;
                if (_jumpOffsetY <= 0f)
                {
                    _jumpOffsetY = 0f;
                    _jumpVelocityY = 0f;
                }
            }
        }

        private void TickHeroJumpAndFloorSettle(float dt)
        {
            if (_heroActor == null) return;
            Vector3 cur = _heroActor.position;
            float sampledFy = SampleActiveWalkableFloorY(cur.x, cur.z, out bool walkOk);
            float targetFy = walkOk ? sampledFy : _floorY;
            ApplyVerticalFloorAndGravity(targetFy, dt);
            float footOff = _heroRig != null ? _heroRig.FootOffsetY : 0f;
            _heroActor.position = new Vector3(cur.x, _floorY + footOff + _jumpOffsetY, cur.z);
            HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(
                _heroRig?.AnimatorController, Vector3.zero, _floorY, dt, false, HeroMoveSpeed);
            if (_heroRig != null && _jumpOffsetY <= 0.001f && Mathf.Abs(_jumpVelocityY) <= 0.001f)
            {
                _heroRig.FootOffsetY = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                    _heroActor, _heroRig.AnimatorController, _heroRig.FootOffsetY, _floorY, dt);
            }
        }

        private void TickHeroLocomotion(float dt)
        {
            if (_heroActor == null) return;
            bool keysBlocked = UIInputBlocker.AreGameplayKeysBlocked;
            Vector2 move = keysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool sprint = !keysBlocked && DesktopInputRouter.IsSprintHeld();
            bool jump = !keysBlocked && DesktopInputRouter.WasJumpPressed();

            if (jump && _jumpOffsetY <= 0.02f && Mathf.Abs(_jumpVelocityY) <= 0.02f)
                _jumpVelocityY = HeroJumpVelocity;

            Vector3 cur = _heroActor.position;
            float footOff = _heroRig != null ? _heroRig.FootOffsetY : 0f;
            float targetFy = _floorY;
            if (IsInsideInterior && _activeInteriorSpec != null && _activeInteriorRoom != null)
            {
                float lx = cur.x - _activeInteriorRoom.PocketOrigin.x;
                float lz = cur.z - _activeInteriorRoom.PocketOrigin.z;
                AureaNexoInteriorCatalog.ClampInteriorLocal(_activeInteriorSpec, ref lx, ref lz, InteriorWallMargin);
                cur.x = _activeInteriorRoom.PocketOrigin.x + lx;
                cur.z = _activeInteriorRoom.PocketOrigin.z + lz;
                targetFy = _activeInteriorRoom.PocketOrigin.y + _activeInteriorSpec.FloorY;
            }
            else
            {
                float curFy = AureaNexoWorldData.SampleWalkableFloorY(cur.x, cur.z, out bool curWalkable);
                if (!curWalkable && HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(
                        cur,
                        (Vector3 p, out float gy) => { gy = AureaNexoWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok); return ok; },
                        out Vector3 snapped, out float snappedY, 16f))
                {
                    cur.x = snapped.x;
                    cur.z = snapped.z;
                    curFy = snappedY;
                    curWalkable = true;
                }
                if (curWalkable)
                {
                    float px = cur.x;
                    float pz = cur.z;
                    if (AureaNexoWorldData.ResolveObstaclePushOutXZ(
                            ref px, ref pz, curFy, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius))
                    {
                        float pushedFy = AureaNexoWorldData.SampleWalkableFloorY(px, pz, out bool pushedOk);
                        if (pushedOk)
                        {
                            cur.x = px;
                            cur.z = pz;
                            curFy = pushedFy;
                        }
                    }
                    targetFy = curFy;
                }
            }
            if (IsInsideInterior || _observatoryTempOverviewActive)
            {
                if (_hasMapWalkTarget)
                    ClearMapWalkTarget();
            }

            bool moving = move.sqrMagnitude > 0.001f;
            bool mapWalking = false;
            Vector3 dir = Vector3.zero;
            float maxStepDist = float.PositiveInfinity;
            if (moving)
            {
                if (_hasMapWalkTarget)
                    ClearMapWalkTarget();
                move.Normalize();
                Quaternion yawRot = Quaternion.Euler(0f, OrbitYawDegrees, 0f);
                dir = (yawRot * new Vector3(move.x, 0f, move.y)).normalized;
            }
            else if (_hasMapWalkTarget)
            {
                float intermediateRadius = Mathf.Max(
                    PlanetDiscover.Core.Navigation.MapDoubleClickWalkRules.DefaultArrivalDistanceMeters,
                    1.0f);
                while (_mapWalkIndex < _mapWalkPath.Count - 1)
                {
                    var wpCheck = _mapWalkPath[_mapWalkIndex];
                    if (PlanetDiscover.Core.Navigation.MapDoubleClickWalkRules.HasArrivedXZ(
                            cur.x, cur.z, wpCheck.X, wpCheck.Z, intermediateRadius))
                    {
                        _mapWalkIndex++;
                        _mapWalkStuckTimer = 0f;
                        continue;
                    }
                    break;
                }

                if (_mapWalkIndex >= _mapWalkPath.Count
                    || PlanetDiscover.Core.Navigation.MapDoubleClickWalkRules.HasArrivedXZ(
                        cur.x, cur.z, _mapWalkDestX, _mapWalkDestZ,
                        PlanetDiscover.Core.Navigation.MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
                {
                    ClearMapWalkTarget();
                }
                else
                {
                    var wp = _mapWalkPath[_mapWalkIndex];
                    float toWpX = wp.X - cur.x;
                    float toWpZ = wp.Z - cur.z;
                    float distToWp = Mathf.Sqrt(toWpX * toWpX + toWpZ * toWpZ);
                    if (distToWp > 1e-4f)
                    {
                        dir = new Vector3(toWpX / distToWp, 0f, toWpZ / distToWp);
                        if (_mapWalkIndex == _mapWalkPath.Count - 1)
                            maxStepDist = distToWp;
                        moving = true;
                        mapWalking = true;
                    }
                    else
                    {
                        _mapWalkIndex++;
                        if (_mapWalkIndex >= _mapWalkPath.Count)
                            ClearMapWalkTarget();
                    }
                }
            }

            bool effectiveSprint = mapWalking ? false : sprint;
            float speed = HeroMoveSpeed * (effectiveSprint ? SprintMultiplier : 1f);
            Vector3 worldDelta = Vector3.zero;
            if (moving)
            {
                float stepLen = Mathf.Min(speed * dt, maxStepDist);
                float nx = cur.x + dir.x * stepLen;
                float nz = cur.z + dir.z * stepLen;
                float fy = targetFy;
                if (!IsInsideInterior)
                {
                    float preFy = AureaNexoWorldData.SampleWalkableFloorY(nx, nz, out bool preWalk);
                    if (preWalk) fy = preFy;
                    AureaNexoWorldData.ResolveObstaclePushOutXZ(
                        ref nx, ref nz, fy, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius);
                }
                ClampActiveWalkablePosition(cur.x, cur.z, nx, nz, out float cx, out float cz, out fy);
                if (!IsInsideInterior && Mathf.Abs(cx - cur.x) < 1e-4f && Mathf.Abs(cz - cur.z) < 1e-4f)
                {
                    for (int a = 0; a < MoveSlideAnglesDeg.Length; a++)
                    {
                        float rad = MoveSlideAnglesDeg[a] * Mathf.Deg2Rad;
                        float cos = Mathf.Cos(rad);
                        float sin = Mathf.Sin(rad);
                        float scale = Mathf.Max(0.45f, cos) * stepLen;
                        float rx = cur.x + (dir.x * cos - dir.z * sin) * scale;
                        float rz = cur.z + (dir.x * sin + dir.z * cos) * scale;
                        float rfy = AureaNexoWorldData.SampleWalkableFloorY(rx, rz, out bool rok);
                        if (!rok) continue;
                        if (AureaNexoWorldData.ResolveObstaclePushOutXZ(
                                ref rx, ref rz, rfy, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius))
                        {
                            rfy = AureaNexoWorldData.SampleWalkableFloorY(rx, rz, out rok);
                            if (!rok) continue;
                        }
                        float sdx = rx - cur.x;
                        float sdz = rz - cur.z;
                        if (sdx * dir.x + sdz * dir.z <= 1e-5f) continue;
                        cx = rx;
                        cz = rz;
                        fy = rfy;
                        break;
                    }
                }
                var activeNpcBodies = GetActiveNpcBodyTransforms();
                if (activeNpcBodies.Count > 0)
                {
                    _npcBodyScratch.Clear();
                    for (int n = 0; n < activeNpcBodies.Count; n++)
                    {
                        var npcTr = activeNpcBodies[n];
                        if (npcTr == null || !npcTr.gameObject.activeInHierarchy) continue;
                        Vector3 np = npcTr.position;
                        if (Mathf.Abs(np.y - cur.y) > 2.5f) continue;
                        _npcBodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(
                            np.x, np.z, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.NpcBodyRadius, movable: false, weight: 0f));
                    }
                    if (_npcBodyScratch.Count > 0)
                    {
                        if (PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.ResolveMoveWithCircularSlide(
                                cur.x, cur.z, cx, cz,
                                PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius,
                                _npcBodyScratch, out float sx, out float sz))
                        {
                            if (!IsInsideInterior)
                            {
                                float sfy = AureaNexoWorldData.SampleWalkableFloorY(sx, sz, out bool sOk);
                                AureaNexoWorldData.ResolveObstaclePushOutXZ(
                                    ref sx, ref sz, sOk ? sfy : fy, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius);
                            }
                            ClampActiveWalkablePosition(cur.x, cur.z, sx, sz, out cx, out cz, out fy);
                        }
                        if (PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.StepPenetratesAny(
                                cur.x, cur.z, cx, cz,
                                PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius, _npcBodyScratch))
                        {
                            cx = cur.x;
                            cz = cur.z;
                            fy = targetFy;
                        }
                    }
                }
                if (!IsInsideInterior)
                {
                    float ox = cx;
                    float oz = cz;
                    if (AureaNexoWorldData.ResolveObstaclePushOutXZ(
                            ref ox, ref oz, fy, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius))
                    {
                        ClampActiveWalkablePosition(cur.x, cur.z, ox, oz, out cx, out cz, out fy);
                    }
                }
                ApplyVerticalFloorAndGravity(fy, dt);
                Vector3 nextPos = new Vector3(cx, _floorY + footOff + _jumpOffsetY, cz);
                worldDelta = nextPos - cur;
                _heroActor.position = nextPos;

                Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, targetRot, 1f - Mathf.Exp(-14f * dt));

                if (mapWalking)
                {
                    float movedXZ = Mathf.Sqrt((cx - cur.x) * (cx - cur.x) + (cz - cur.z) * (cz - cur.z));
                    if (stepLen > 1e-4f && movedXZ < stepLen * 0.12f)
                    {
                        _mapWalkStuckTimer += dt;
                        if (_mapWalkStuckTimer >= 1.25f)
                            ClearMapWalkTarget();
                    }
                    else
                    {
                        _mapWalkStuckTimer = 0f;
                    }

                    if (_hasMapWalkTarget)
                    {
                        float wpArrRadius = _mapWalkIndex < _mapWalkPath.Count - 1
                            ? Mathf.Max(PlanetDiscover.Core.Navigation.MapDoubleClickWalkRules.DefaultArrivalDistanceMeters, 1.0f)
                            : PlanetDiscover.Core.Navigation.MapDoubleClickWalkRules.DefaultArrivalDistanceMeters;
                        var activeWp = _mapWalkPath[_mapWalkIndex];
                        if (PlanetDiscover.Core.Navigation.MapDoubleClickWalkRules.HasArrivedXZ(
                                cx, cz, activeWp.X, activeWp.Z, wpArrRadius))
                        {
                            _mapWalkIndex++;
                            _mapWalkStuckTimer = 0f;
                        }
                        if (_mapWalkIndex >= _mapWalkPath.Count
                            || PlanetDiscover.Core.Navigation.MapDoubleClickWalkRules.HasArrivedXZ(
                                cx, cz, _mapWalkDestX, _mapWalkDestZ,
                                PlanetDiscover.Core.Navigation.MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
                        {
                            ClearMapWalkTarget();
                        }
                    }
                }

                // Câmera Fluida Automática: acompanha suavemente a direção lateral do herói quando o jogador não está arrastando
                if (GameSettingsManager.CameraMode == CameraFollowMode.FluidAutoFollow && !_orbitDragging && Mathf.Abs(move.x) > 0.15f)
                {
                    float targetYaw = _heroActor.eulerAngles.y;
                    OrbitYawDegrees = Mathf.LerpAngle(OrbitYawDegrees, targetYaw, 1f - Mathf.Exp(-2.4f * dt));
                }
            }
            else
            {
                ApplyVerticalFloorAndGravity(targetFy, dt);
                _heroActor.position = new Vector3(cur.x, _floorY + footOff + _jumpOffsetY, cur.z);
            }

            Vector3 horizVel = dt > 1e-5f
                ? new Vector3(worldDelta.x / dt, 0f, worldDelta.z / dt)
                : Vector3.zero;
            HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(
                _heroRig?.AnimatorController, horizVel, _floorY, dt, effectiveSprint, HeroMoveSpeed);
            if (_heroRig != null && _jumpOffsetY <= 0.001f && Mathf.Abs(_jumpVelocityY) <= 0.001f)
            {
                _heroRig.FootOffsetY = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                    _heroActor, _heroRig.AnimatorController, _heroRig.FootOffsetY, _floorY, dt);
            }
        }

        private void TickOrbitCameraInput(float dt)
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;

            if (!UIInputBlocker.AreGameplayKeysBlocked)
            {
                float q = (GameInputBindings.IsHeld(GameInputAction.CameraLeft) ? -1f : 0f)
                        + (GameInputBindings.IsHeld(GameInputAction.CameraRight) ? 1f : 0f);
                if (Mathf.Abs(q) > 0.01f)
                {
                    if (IsCosmicOverviewActive) _cosmicOverviewYaw += q * 48f * dt;
                    else OrbitYawDegrees += q * 95f * dt;
                }
            }

            if (mouse != null)
            {
                bool ctrlOrbit = kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);
                bool dragBtn = mouse.rightButton.isPressed || mouse.middleButton.isPressed || (ctrlOrbit && (_orbitDragging || !UIInputBlocker.IsWorldPointerBlocked));
                Vector2 ptr = mouse.position.ReadValue();
                if (dragBtn)
                {
                    if (!_orbitDragging) { _orbitDragging = true; _lastPointerPos = ptr; }
                    Vector2 delta = ptr - _lastPointerPos;
                    _lastPointerPos = ptr;
                    if (IsCosmicOverviewActive)
                    {
                        _cosmicOverviewYaw += delta.x * 0.25f;
                        _cosmicOverviewAltitude = Mathf.Clamp(_cosmicOverviewAltitude - delta.y * 0.65f, 210f, 520f);
                    }
                    else
                    {
                        OrbitYawDegrees += delta.x * 0.30f;
                        OrbitPitchDegrees = Mathf.Clamp(OrbitPitchDegrees - delta.y * 0.22f, GetActiveMinOrbitPitch(), GetActiveMaxOrbitPitch());
                    }
                }
                else _orbitDragging = false;

                if (!KharDunHudMinimap.PointerCapturesScroll && !UIInputBlocker.IsWorldPointerBlocked)
                {
                    float scroll = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > 0.01f)
                    {
                        if (IsCosmicOverviewActive)
                            _cosmicOverviewAltitude = Mathf.Clamp(_cosmicOverviewAltitude - scroll * 0.28f, 210f, 520f);
                        else
                            OrbitDistanceMeters = Mathf.Clamp(OrbitDistanceMeters - scroll * 0.015f, GetActiveMinOrbitDistance(), GetActiveMaxOrbitDistance());
                    }
                }
            }

            if (IsCosmicOverviewActive && !_orbitDragging)
                _cosmicOverviewYaw += 3.8f * dt;
        }

        private float _smartPitchLiftDeg;
        private float _smartYawOffsetDeg;
        private float _smartCamDist = float.NaN;
        private readonly SmartCameraOccluderFader _smartOccluderFader = new SmartCameraOccluderFader();
        private readonly Transform[] _camIgnore = new Transform[1];

        private void UpdateCamera(float dt)
        {
            if (MainCamera == null || _heroActor == null) return;
            bool insideInterior = IsInsideInterior && !_observatoryTempOverviewActive;
            _cosmicOverviewBlend = insideInterior
                ? 0f
                : Mathf.MoveTowards(_cosmicOverviewBlend, IsCosmicOverviewActive ? 1f : 0f, dt * 1.4f);

            float activeDist = insideInterior
                ? Mathf.Clamp(OrbitDistanceMeters, GetActiveMinOrbitDistance(), GetActiveMaxOrbitDistance())
                : OrbitDistanceMeters;
            float activePitch = insideInterior
                ? Mathf.Clamp(OrbitPitchDegrees, GetActiveMinOrbitPitch(), GetActiveMaxOrbitPitch())
                : OrbitPitchDegrees;

            Vector3 feet = _heroActor.position;
            Vector3 heroPivot = feet + Vector3.up * 1.65f;
            float floorMinY = feet.y + 0.42f;
            float emergencyFloor = Mathf.Min(activeDist, CameraCollisionRules.EmergencyMinDistance);
            _camIgnore[0] = _heroActor;
            CameraCollisionRules.ResolveSmartCameraPoseIntelligent(
                heroPivot, OrbitYawDegrees, activePitch, activeDist, insideInterior ? 1.4f : 2.2f, emergencyFloor,
                _smartYawOffsetDeg, _camIgnore, out float smartYawOffset, out float smartPitch, out float smartDist,
                floorMinY: floorMinY);
            float targetLift = Mathf.Max(0f, smartPitch - activePitch);
            _smartYawOffsetDeg = CameraCollisionRules.SmoothSmartYawOffset(_smartYawOffsetDeg, smartYawOffset, dt);
            _smartPitchLiftDeg = CameraCollisionRules.SmoothSmartPitchOffset(_smartPitchLiftDeg, targetLift, dt);
            float effYaw = OrbitYawDegrees + _smartYawOffsetDeg;
            float effPitch = Mathf.Clamp(activePitch + _smartPitchLiftDeg, insideInterior ? GetActiveMinOrbitPitch() : CameraOrbitRules.MinPitchDegrees, insideInterior ? GetActiveMaxOrbitPitch() : CameraCollisionRules.MaxSmartPitchDegrees);
            Vector3 effFullPos = CameraCollisionRules.ComputeCandidateCameraPosition(heroPivot, effYaw, effPitch, activeDist, floorMinY);
            float liveBlocked = CameraCollisionRules.ResolveLineOfSightDistance(heroPivot, effFullPos, emergencyFloor, _camIgnore);
            float targetDist = Mathf.Min(smartDist, liveBlocked);
            _smartCamDist = float.IsNaN(_smartCamDist)
                ? targetDist
                : CameraCollisionRules.SmoothDistance(_smartCamDist, targetDist, dt);
            Vector3 heroDelta = effFullPos - heroPivot;
            float heroFullLen = heroDelta.magnitude;
            Vector3 heroCamPos = heroFullLen > 0.05f ? heroPivot + (heroDelta / heroFullLen) * Mathf.Min(_smartCamDist, heroFullLen) : effFullPos;
            if (heroCamPos.y < floorMinY) heroCamPos.y = floorMinY;
            Quaternion heroCamRot = Quaternion.LookRotation((heroPivot - heroCamPos).normalized, Vector3.up);
            if (!insideInterior && _cosmicOverviewBlend < 0.35f)
                _smartOccluderFader.Update(heroCamPos, feet, heroPivot, _camIgnore);
            else
                _smartOccluderFader.RestoreAll();

            // Pose Vista Cósmica Estelar elevada revelando o Grande Círculo e as Ruas em Estrela de 8 Pontas!
            float rad = _cosmicOverviewYaw * Mathf.Deg2Rad;
            float horizDist = Mathf.Lerp(320f, 180f, Mathf.InverseLerp(210f, 520f, _cosmicOverviewAltitude));
            Vector3 cosmicPos = new Vector3(Mathf.Sin(rad) * horizDist, _cosmicOverviewAltitude, -Mathf.Cos(rad) * horizDist);
            Quaternion cosmicRot = Quaternion.LookRotation((new Vector3(0f, 4f, 0f) - cosmicPos).normalized, Vector3.up);

            float t = _cosmicOverviewBlend * _cosmicOverviewBlend * (3f - 2f * _cosmicOverviewBlend);
            MainCamera.transform.position = Vector3.Lerp(heroCamPos, cosmicPos, t);
            MainCamera.transform.rotation = Quaternion.Slerp(heroCamRot, cosmicRot, t);
        }

        // ==================== ESTAÇÕES INTERATIVAS [F] & ENTRADAS DE TODOS OS PRÉDIOS ====================
        private void TickNearestStation()
        {
            if (_heroActor == null) return;
            Vector3 hp = _heroActor.position;
            RuntimeStation best = null;
            float bestD = float.MaxValue;
            RuntimeStation nearestCheckpointVault = null;
            float bestCpHorizDist = float.MaxValue;
            var activeStations = GetActiveStationsList();

            for (int i = 0; i < activeStations.Count; i++)
            {
                var st = activeStations[i];
                float d = Vector3.Distance(hp, st.WorldPos);
                if (d <= st.Spec.InteractRadiusMeters && d < bestD)
                {
                    bestD = d;
                    best = st;
                }
                if (!IsInsideInterior && st.Spec.StationKind == AureaNexoStationKind.CheckpointSaveVault)
                {
                    float hDist = Vector2.Distance(new Vector2(hp.x, hp.z), new Vector2(st.WorldPos.x, st.WorldPos.z));
                    if (hDist < bestCpHorizDist)
                    {
                        bestCpHorizDist = hDist;
                        nearestCheckpointVault = st;
                    }
                }
            }

            if (nearestCheckpointVault != null)
            {
                if (bestCpHorizDist <= KharDunSceneRuntimeController.CheckpointAutoTriggerRadiusMeters)
                {
                    if (!_checkpointVaultAutoSavedInRange)
                    {
                        _checkpointVaultAutoSavedInRange = true;
                        ActivateAndAutoSaveCheckpointVault(openSaveSlotsModal: false);
                    }
                }
                else if (bestCpHorizDist >= KharDunSceneRuntimeController.CheckpointRearmRadiusMeters)
                {
                    _checkpointVaultAutoSavedInRange = false;
                }
            }
            else if (!IsInsideInterior)
            {
                _checkpointVaultAutoSavedInRange = false;
            }

            _nearestStation = best;
            if (best != null)
            {
                if (best.StationComponent != null)
                    InteractableVisualGuard.VerifyRuntime(best.StationComponent.gameObject, $"AureaNexo.{best.Spec.SlotId}");
                string stationTitle = GetActiveStationPromptTitle(best);
                _worldPrompt.Tick(MainCamera, best.WorldPos + Vector3.up * 1.35f, $"[F] {stationTitle}", true, Time.unscaledDeltaTime);
            }
            else
            {
                _worldPrompt.Hide(Time.unscaledDeltaTime);
            }
        }

        private string stDisplayTitle(AureaNexoAssetSlotSpec spec)
        {
            if (spec == null) return "";
            if (spec.Category == AureaNexoAssetCategory.Npc)
                return ResolveLocalizedStationName(spec);
            string tag = AureaNexoLocalizationCatalog.GetShortStationTag(spec.StationKind, CityLanguage);
            return string.IsNullOrEmpty(tag) ? ResolveLocalizedStationName(spec) : tag;
        }

        private void InteractWithStation(RuntimeStation st)
        {
            if (st == null || st.Spec == null) return;
            ClearMapWalkTarget();
            if (IsInsideInterior && !_observatoryTempOverviewActive)
            {
                if (TryInteractWithInteriorStation(st))
                    return;
            }
            if (st.Spec.Category == AureaNexoAssetCategory.Npc)
            {
                OpenNpcDialogue(st);
                return;
            }
            if (TryEnterInteriorForDoor(st))
                return;
            DispatchStationService(st.Spec.StationKind, st);
        }

        private void DispatchStationService(AureaNexoStationKind kind, RuntimeStation sourceStation = null)
        {
            switch (kind)
            {
                case AureaNexoStationKind.AstrolabeFastTravel:
                    OpenFastTravelModal();
                    break;
                case AureaNexoStationKind.PrismaticExchangeMarket:
                    OpenPrismaticExchangeModal();
                    break;
                case AureaNexoStationKind.GrandEmporiumShop:
                    OpenGrandEmporiumShopModal();
                    break;
                case AureaNexoStationKind.ImperialDocksLaunchSpace:
                    LaunchToCosmicSpaceFlight();
                    break;
                case AureaNexoStationKind.ShipyardEquipment:
                    OpenShipyardEquipmentModal();
                    break;
                case AureaNexoStationKind.ContractsBoard:
                    OpenContractsModal();
                    break;
                case AureaNexoStationKind.AstralLyceumCodex:
                    OpenLyceumArchiveModal();
                    break;
                case AureaNexoStationKind.CosmicObservatoryView:
                    ToggleCosmicOverview();
                    break;
                case AureaNexoStationKind.ConclaveDiplomacy:
                    OpenConclaveDiplomacyModal();
                    break;
                case AureaNexoStationKind.ClanCitadelHall:
                    OpenClanCitadelModal();
                    break;
                case AureaNexoStationKind.QuantumBankExchange:
                    OpenQuantumBankModal();
                    break;
                case AureaNexoStationKind.CosmicApothecary:
                    OpenCosmicApothecaryModal();
                    break;
                case AureaNexoStationKind.ImperialForgeWorkshop:
                    OpenImperialForgeModal();
                    break;
                case AureaNexoStationKind.ImperialTavernKitchen:
                    OpenImperialTavernModal();
                    break;
                case AureaNexoStationKind.CheckpointSaveVault:
                    OpenCheckpointVaultModal();
                    break;
                case AureaNexoStationKind.ReturnMotherShip:
                    ReturnToMotherShip();
                    break;
                case AureaNexoStationKind.NpcDialogue:
                    if (sourceStation != null)
                        OpenNpcDialogue(sourceStation);
                    break;
            }
        }

        public void TeleportToDistrict(AureaNexoDistrict district)
        {
            if (_heroActor == null) return;
            ClearMapWalkTarget();
            ForceExitInteriorForTeleport();
            AureaNexoWorldData.GetDistrictFastTravelPoint(district, out float x, out float y, out float z, out float yaw);
            float sampledY = AureaNexoWorldData.SampleWalkableFloorY(x, z, out bool walkOk);
            float targetY = walkOk ? sampledY : y;
            _floorY = targetY;
            _jumpOffsetY = 0f;
            _jumpVelocityY = 0f;
            float footOff = _heroRig != null ? _heroRig.FootOffsetY : 0f;
            _heroActor.position = new Vector3(x, targetY + footOff, z);
            _heroActor.rotation = Quaternion.Euler(0f, yaw, 0f);
            OrbitYawDegrees = yaw;
            _smartPitchLiftDeg = 0f;
            _smartYawOffsetDeg = 0f;
            _smartCamDist = float.NaN;
            _smartOccluderFader?.RestoreAll();
            IsCosmicOverviewActive = false;
            if (_petController != null)
            {
                _petController.NotifyHeroTeleported();
                UpdatePetCompanion(0f);
            }
            RefreshWorldDropsGroundAnchor();
            SyncLiveHeroPoseToSession(_session);
            CloseServiceModal();
            ShowToast(AureaNexoLocalizationCatalog.GetDistrictName(district, CityLanguage));
        }

        public void LaunchToCosmicSpaceFlight()
        {
            ClearMapWalkTarget();
            CloseServiceModal();
            ForceExitInteriorForTeleport();
            if (_session != null)
            {
                _session.CurrentMode = GameModeState.SpaceFlight3D;
                if (_session.Galaxy?.Ship != null)
                    _session.Galaxy.Ship.CurrentPlanetId = AureaNexoWorldData.HubBodyId;
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
                GameBootstrapController.PendingCrossScenePlanetResume = true;
                GameBootstrapController.PendingCrossSceneSpaceFlightLaunch = true;
            }
            if (!MapTransitionLoadingController.TransitionToScene(ReturnSceneName, "cosmic_universe_map", _session))
                SceneManager.LoadScene(ReturnSceneName);
        }

        public void ReturnToMotherShip()
        {
            ClearMapWalkTarget();
            CloseServiceModal();
            ForceExitInteriorForTeleport();
            if (_session != null)
            {
                _session.EnterMotherShipDeck(MotherShipDeckLevel.Level1_Cockpit);
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
            }
            if (!MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", _session))
                SceneManager.LoadScene("Scene_MotherShip_Base");
        }

        // ==================== INTEGRACAO DIRETA COM MODAIS AAA DO JOGO ====================
        private UIThemeAndPanelManager EnsureUiTheme()
        {
            if (_uiTheme == null)
            {
                _uiTheme = GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>();
                if (_uiTheme == null) _uiTheme = gameObject.AddComponent<UIThemeAndPanelManager>();
                _uiTheme.EnsureInitialized();
            }
            return _uiTheme;
        }

        private DwarfMerchantAndBlacksmithModal EnsureDwarfModal()
        {
            if (_dwarfModal == null)
            {
                var theme = EnsureUiTheme();
                var feedback = EnsureGameplayUi()?.Feedback
                    ?? GetComponent<CombatFloatingFeedbackController>()
                    ?? FindFirstObjectByType<CombatFloatingFeedbackController>()
                    ?? gameObject.AddComponent<CombatFloatingFeedbackController>();
                feedback.Initialize(theme);
                _dwarfModal = GetComponent<DwarfMerchantAndBlacksmithModal>() ?? gameObject.AddComponent<DwarfMerchantAndBlacksmithModal>();
                _dwarfModal.Initialize(theme, _session, feedback);
                _dwarfModal.OnTradeCompleted -= HandleDwarfTradeCompleted;
                _dwarfModal.OnTradeCompleted += HandleDwarfTradeCompleted;
            }
            return _dwarfModal;
        }

        private void HandleDwarfTradeCompleted()
        {
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);
        }

        private void CloseAllOverlayModals()
        {
            CloseServiceModal();
            if (_kitchenModal != null && _kitchenModal.IsOpen)
                _kitchenModal.Hide();
            if (_aureaShopPanel != null && _aureaShopPanel.IsOpen)
                _aureaShopPanel.Close();
            if (_dwarfModal != null && _dwarfModal.IsOpen)
                _dwarfModal.Close();
            if (_shipEquipModal != null && _shipEquipModal.IsOpen)
                _shipEquipModal.Hide();
        }

        private void OpenShipyardEquipmentModal()
        {
            CloseAllOverlayModals();
            var theme = EnsureUiTheme();
            if (_shipEquipModal == null)
            {
                _shipEquipModal = GetComponent<ShipEquipmentModalView>() ?? gameObject.AddComponent<ShipEquipmentModalView>();
                _shipEquipModal.Initialize(
                    theme,
                    () => _shipEquipModal.Hide(),
                    onLoadoutChanged: () => ShowToast(AureaNexoLocalizationCatalog.GetShortStationTag(AureaNexoStationKind.ShipyardEquipment, CityLanguage)));
            }
            if (_shipEquipModal != null && _session != null)
                _shipEquipModal.Open(_session);
        }

        private KoorDwarfShopPanel EnsureAureaShopPanel()
        {
            if (_aureaShopPanel == null)
            {
                _aureaShopPanel = GetComponent<KoorDwarfShopPanel>() ?? gameObject.AddComponent<KoorDwarfShopPanel>();
                _aureaShopPanel.OnTradeCompleted -= HandleDwarfTradeCompleted;
                _aureaShopPanel.OnTradeCompleted += HandleDwarfTradeCompleted;
            }
            return _aureaShopPanel;
        }

        private void OpenGrandEmporiumShopModal()
        {
            CloseAllOverlayModals();
            if (_session == null) return;
            var shop = _session.GetOrCreateCustomNpcShop(
                AureaNexoShopCatalog.GrandEmporiumShopId,
                AureaNexoShopCatalog.CreateGrandEmporiumShop);
            if (shop == null) return;
            AureaNexoShopCatalog.SyncGrandEmporiumStock(shop);
            EnsureAureaShopPanel().Open(
                _session,
                onClosed: () =>
                {
                    if (!_isTearingDown)
                    {
                        _session?.TryAutoPersistActiveCampaignSlot();
                        _unifiedCompactHud?.Refresh(_session);
                        _questTracker?.Refresh(_session);
                    }
                },
                themeOverride: UniversalShopThemeSpec.CreateAureaGrandEmporium(CityLanguage),
                shopOverride: shop);
        }

        private void OpenImperialForgeModal()
        {
            CloseAllOverlayModals();
            if (_session == null) return;
            EnsureDwarfModal().Open(
                DwarfModalView.BlacksmithForge,
                forgeBackdropOverridePath: BgAureaForge,
                vendorNpcId: AureaNexoShopCatalog.AetherForgeShopId,
                vendorDisplayName: AureaNexoShopCatalog.AetherForgeDisplayName,
                vendorSubtitle: "Forja Aether",
                vendorPortraitPath: "Textures/UI/Portraits/Characters/char_portrait_eab84204",
                vendorPortraitKey: AureaNexoShopCatalog.AetherForgeNpcId,
                vendorShopProvider: () =>
                {
                    if (Session == null) return null;
                    var s = Session.GetOrCreateCustomNpcShop(
                        AureaNexoShopCatalog.AetherForgeShopId,
                        AureaNexoShopCatalog.CreateAetherForgeShop);
                    AureaNexoShopCatalog.SyncAetherForgeStock(s);
                    return s;
                },
                vendorThemeOverride: UniversalShopThemeSpec.CreateAureaAetherForge(CityLanguage));
        }

        private void OpenKitchenCookingModal()
        {
            CloseAllOverlayModals();
            var theme = EnsureUiTheme();
            if (_kitchenModal == null || !_kitchenModal.IsReady)
            {
                if (_kitchenModal == null)
                    _kitchenModal = GetComponent<KitchenCookingModalView>() ?? gameObject.AddComponent<KitchenCookingModalView>();
                _kitchenModal.Initialize(theme, () => _kitchenModal.Hide(), msg => ShowToast(msg));
            }
            if (_kitchenModal != null && _session != null)
                _kitchenModal.Open(_session, KitchenLocation.AureaNexoTavern);
        }

        private void OpenClanCitadelModal()
        {
            CloseAllOverlayModals();
            var panel = ClanManagementModalPanel.EnsureInstance();
            if (panel != null)
                panel.Open(_session);
        }

        private void OpenCheckpointVaultModal()
        {
            ActivateAndAutoSaveCheckpointVault(openSaveSlotsModal: true);
        }

        private void ActivateAndAutoSaveCheckpointVault(bool openSaveSlotsModal)
        {
            if (openSaveSlotsModal) CloseAllOverlayModals();
            if (_session == null) return;

            long consolidatedXp = SessionUnconsolidatedXpRules.ConsolidateSquad(_session.PlayerSquad, _session.ReserveSquad);

            const string cpId = "AureaNexo_CheckpointVault";
            GameLanguage lang = CityLanguage;
            string cpLabel = AureaNexoLocalizationCatalog.GetDistrictName(AureaNexoDistrict.AtrioDoSoberano, lang);
            Vector3 hp = (_activeInteriorSpec != null && _hasSavedExteriorReturnPose)
                ? _savedExteriorReturnPos
                : (_heroActor != null ? _heroActor.position : Vector3.zero);
            float yaw = (_activeInteriorSpec != null && _hasSavedExteriorReturnPose)
                ? _savedExteriorReturnYaw
                : (_heroActor != null ? _heroActor.eulerAngles.y : _session.HeroYawDegrees);
            var saveRes = _session.ActivateAndPersistCheckpoint(
                cpId,
                cpLabel,
                AureaNexoWorldData.SceneName,
                out int savedSlot,
                worldX: (_heroActor != null || (_activeInteriorSpec != null && _hasSavedExteriorReturnPose)) ? hp.x : (float?)null,
                worldZ: (_heroActor != null || (_activeInteriorSpec != null && _hasSavedExteriorReturnPose)) ? hp.z : (float?)null,
                yawDegrees: yaw);

            string xpNote = consolidatedXp > 0L ? $" (+{consolidatedXp:N0} XP)" : "";
            string saveTag = AureaNexoLocalizationCatalog.GetShortStationTag(AureaNexoStationKind.CheckpointSaveVault, lang);
            string bannerText = savedSlot >= 1
                ? $"{saveTag} · Slot {savedSlot}"
                : saveTag;
            ShowCheckpointSavedBanner(bannerText);

            if (!openSaveSlotsModal && saveRes.Ok)
            {
                ShowToast(savedSlot >= 1
                    ? $"{saveTag} · Slot {savedSlot}{xpNote} ([F])"
                    : $"{saveTag}{xpNote} ([F])", 3.8f);
                return;
            }

            if (_saveSlotsModal == null)
                _saveSlotsModal = GetComponent<SaveSlotsModalPanel>() ?? gameObject.AddComponent<SaveSlotsModalPanel>();
            _saveSlotsModal.Open(_session, cpLabel, () => ShowToast($"{saveTag}{xpNote}"));
        }

        private void ShowCheckpointSavedBanner(string bannerText)
        {
            if (_checkpointBanner == null)
            {
                _checkpointBanner = FindFirstObjectByType<CheckpointBannerUI>();
                if (_checkpointBanner == null)
                {
                    var theme = EnsureUiTheme();
                    _checkpointBanner = gameObject.AddComponent<CheckpointBannerUI>();
                    _checkpointBanner.Initialize(theme);
                }
            }
            _checkpointBanner.ShowBanner(bannerText);
        }

        // ==================== MODAIS AAA OBSIDIANA (ARTES DEDICADAS + RETRATO NPC + PNGs + SPARKLINE) ====================

        private enum AureaModalButtonStyle
        {
            Button = 0,
            HeroButton = 1,
            DangerButton = 2,
            Pill = 3
        }

        private static readonly Color GoldAccent = new Color(0.95f, 0.79f, 0.42f, 1f);
        private static readonly Color GoldBright = new Color(1.00f, 0.90f, 0.58f, 1f);
        private static readonly Color CyanAccent = new Color(0.36f, 0.88f, 0.96f, 1f);
        private static readonly Color EmeraldAccent = new Color(0.24f, 0.90f, 0.68f, 1f);
        private static readonly Color CrimsonAccent = new Color(1.00f, 0.38f, 0.48f, 1f);
        private static readonly Color TextLight = new Color(0.94f, 0.93f, 0.90f, 1f);
        private static readonly Color TextMuted = new Color(0.72f, 0.69f, 0.62f, 1f);
        private static readonly Color GoldHairline = new Color(0.84f, 0.70f, 0.36f, 0.34f);

        private sealed class AureaExchangeSparklineElement : UITK.VisualElement
        {
            private readonly List<int> _points;
            private readonly int _minVal;
            private readonly int _maxVal;
            private readonly Color _lineColor;

            public AureaExchangeSparklineElement(List<int> points, int minVal, int maxVal, bool positiveTrend)
            {
                _points = points;
                _minVal = minVal;
                _maxVal = maxVal;
                _lineColor = positiveTrend ? EmeraldAccent : CrimsonAccent;
                pickingMode = UITK.PickingMode.Ignore;
                style.flexGrow = 0;
                style.flexShrink = 0;
                style.width = UITK.Length.Percent(100f);
                style.height = 56;
                style.backgroundColor = new Color(0.02f, 0.02f, 0.02f, 0.94f);
                style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = 6;
                style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 1f;
                style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = new Color(0.84f, 0.70f, 0.36f, 0.28f);
                generateVisualContent += OnGenerateContent;
            }

            private void OnGenerateContent(UITK.MeshGenerationContext ctx)
            {
                if (_points == null || _points.Count < 2) return;
                Rect r = contentRect;
                if (r.width < 20f || r.height < 16f) return;

                var p = ctx.painter2D;
                float padX = 8f;
                float padY = 8f;
                float plotW = r.width - padX * 2f;
                float plotH = r.height - padY * 2f;
                float range = Mathf.Max(1f, _maxVal - _minVal);

                // Linha de referencia media horizontal
                p.lineWidth = 1f;
                p.strokeColor = new Color(0.84f, 0.70f, 0.36f, 0.20f);
                p.BeginPath();
                p.MoveTo(new Vector2(padX, padY + plotH * 0.5f));
                p.LineTo(new Vector2(padX + plotW, padY + plotH * 0.5f));
                p.Stroke();

                // Area sombreada sob a curva
                p.fillColor = new Color(_lineColor.r, _lineColor.g, _lineColor.b, 0.16f);
                p.BeginPath();
                for (int i = 0; i < _points.Count; i++)
                {
                    float t = i / (float)(_points.Count - 1);
                    float x = padX + t * plotW;
                    float ny = Mathf.Clamp01((_points[i] - _minVal) / range);
                    float y = padY + (1f - ny) * plotH;
                    if (i == 0) p.MoveTo(new Vector2(x, y));
                    else p.LineTo(new Vector2(x, y));
                }
                p.LineTo(new Vector2(padX + plotW, padY + plotH));
                p.LineTo(new Vector2(padX, padY + plotH));
                p.ClosePath();
                p.Fill();

                // Halo suave + curva principal
                p.lineWidth = 4.0f;
                p.strokeColor = new Color(_lineColor.r, _lineColor.g, _lineColor.b, 0.28f);
                p.BeginPath();
                Vector2 lastPt = Vector2.zero;
                for (int i = 0; i < _points.Count; i++)
                {
                    float t = i / (float)(_points.Count - 1);
                    float x = padX + t * plotW;
                    float ny = Mathf.Clamp01((_points[i] - _minVal) / range);
                    float y = padY + (1f - ny) * plotH;
                    Vector2 pt = new Vector2(x, y);
                    if (i == 0) p.MoveTo(pt);
                    else p.LineTo(pt);
                    lastPt = pt;
                }
                p.Stroke();

                p.lineWidth = 2.0f;
                p.strokeColor = Color.Lerp(_lineColor, Color.white, 0.22f);
                p.BeginPath();
                for (int i = 0; i < _points.Count; i++)
                {
                    float t = i / (float)(_points.Count - 1);
                    float x = padX + t * plotW;
                    float ny = Mathf.Clamp01((_points[i] - _minVal) / range);
                    float y = padY + (1f - ny) * plotH;
                    if (i == 0) p.MoveTo(new Vector2(x, y));
                    else p.LineTo(new Vector2(x, y));
                }
                p.Stroke();

                // Ponto atual luminoso no extremo direito
                p.fillColor = Color.white;
                p.BeginPath();
                p.Arc(lastPt, 3.2f, 0f, 360f);
                p.Fill();
                p.fillColor = new Color(_lineColor.r, _lineColor.g, _lineColor.b, 0.45f);
                p.BeginPath();
                p.Arc(lastPt, 6.2f, 0f, 360f);
                p.Fill();
            }
        }

        private static string ResolveIconWithFallback(string preferredPath, string fallbackPath)
        {
            if (!string.IsNullOrEmpty(preferredPath) && Resources.Load<Texture2D>(preferredPath) != null)
                return preferredPath;
            return fallbackPath;
        }

        private static string ResolveServiceModalBackdropPath(ActiveServiceModalKind kind)
        {
            switch (kind)
            {
                case ActiveServiceModalKind.PrismaticExchange: return BgAureaExchange;
                case ActiveServiceModalKind.QuantumBank: return BgAureaBank;
                case ActiveServiceModalKind.CosmicApothecary: return BgAureaApothecary;
                case ActiveServiceModalKind.ImperialTavern:
                    return Resources.Load<Texture2D>(BgAureaTermas) != null ? BgAureaTermas : BgAureaTavern;
                case ActiveServiceModalKind.ContractsBoard: return BgAureaContracts;
                case ActiveServiceModalKind.FastTravel:
                    return Resources.Load<Texture2D>(BgAureaAstrolabe) != null ? BgAureaAstrolabe : BgAureaCitadelHub;
                case ActiveServiceModalKind.LyceumArchive:
                    return Resources.Load<Texture2D>(BgAureaLyceum) != null ? BgAureaLyceum : BgAureaCitadelHub;
                case ActiveServiceModalKind.ConclaveDiplomacy:
                    return BgAureaCitadelHub;
                case ActiveServiceModalKind.Custom:
                default:
                    return BgAureaDocks;
            }
        }

        private static string ResolveServiceModalPortraitId(ActiveServiceModalKind kind)
        {
            switch (kind)
            {
                case ActiveServiceModalKind.PrismaticExchange: return "a9961265";
                case ActiveServiceModalKind.QuantumBank: return "329c3cdc";
                case ActiveServiceModalKind.CosmicApothecary: return "7a454c5f";
                case ActiveServiceModalKind.ImperialTavern: return "b706f29c";
                case ActiveServiceModalKind.ContractsBoard: return "ae48e026";
                case ActiveServiceModalKind.LyceumArchive: return "a6c27b70";
                case ActiveServiceModalKind.ConclaveDiplomacy: return "d2a2143b";
                case ActiveServiceModalKind.FastTravel: return "fd78da61";
                case ActiveServiceModalKind.Custom:
                default:
                    return "";
            }
        }

        private static string StripDuplicateBalancePrefix(string subtitle, ActiveServiceModalKind kind)
        {
            if (string.IsNullOrWhiteSpace(subtitle)) return "";
            if (kind == ActiveServiceModalKind.PrismaticExchange)
            {
                int sepIdx = subtitle.IndexOf('|');
                if (sepIdx >= 0 && sepIdx + 1 < subtitle.Length)
                    return subtitle.Substring(sepIdx + 1).Trim();
            }
            else if (kind == ActiveServiceModalKind.QuantumBank)
            {
                int paraIdx = subtitle.IndexOf("\n\n", StringComparison.Ordinal);
                if (paraIdx >= 0 && paraIdx + 2 < subtitle.Length)
                    return subtitle.Substring(paraIdx + 2).Trim();
            }
            return subtitle.Trim();
        }

        private static string StripLeadingBulletAndName(string text, string name)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string s = text.Trim();
            if (s.StartsWith("- ", StringComparison.Ordinal))
                s = s.Substring(2).TrimStart();
            if (!string.IsNullOrEmpty(name) && s.StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(name.Length).TrimStart();
                if (s.StartsWith(":", StringComparison.Ordinal) || s.StartsWith("\uFF1A", StringComparison.Ordinal))
                    s = s.Substring(1).TrimStart();
            }
            return s;
        }

        private static string StripExchangeRowPrefix(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            int pipeIdx = text.IndexOf('|');
            if (pipeIdx >= 0 && pipeIdx + 1 < text.Length)
                return text.Substring(pipeIdx + 1).Trim();
            string s = text.Trim();
            return s.StartsWith("- ", StringComparison.Ordinal) ? s.Substring(2).TrimStart() : s;
        }

        private static int CountLivingSquadMembers(List<CombatUnitState> squad)
        {
            if (squad == null) return 0;
            int count = 0;
            for (int i = 0; i < squad.Count; i++)
            {
                var u = squad[i];
                if (u != null && !u.IsPermanentlyDead)
                    count++;
            }
            return count;
        }

        private static int CountPermanentlyDeadMembers(List<CombatUnitState> squad)
        {
            if (squad == null) return 0;
            int count = 0;
            for (int i = 0; i < squad.Count; i++)
            {
                var u = squad[i];
                if (u != null && u.IsPermanentlyDead)
                    count++;
            }
            return count;
        }

        private static int EstimateMaxFitQuantity(InventorySystem inv, string itemId, int upperBound)
        {
            if (inv == null || upperBound <= 0 || string.IsNullOrWhiteSpace(itemId)) return 0;
            var def = ItemCatalog.Get(itemId);
            if (def == null) return 0;
            if (HistoricalItemRules.IsPet(def)) return upperBound;
            inv.EnsureGridSynchronized();

            long cap = upperBound;
            if (!inv.InfiniteBackpack)
            {
                if (def.Weight > 0f)
                {
                    double freeWeight = Math.Max(0d, (double)inv.MaxWeight - (double)inv.CurrentWeight + 0.0001d);
                    long byWeight = (long)Math.Floor(freeWeight / (double)def.Weight);
                    if (byWeight <= 0L) return 0;
                    if (byWeight < cap) cap = byWeight;
                }
            }
            else
            {
                return (int)Math.Min((long)int.MaxValue, cap);
            }

            int maxStack = Math.Max(1, def.MaxStack);
            long totalRoom = 0L;
            if (inv.Stacks != null)
            {
                for (int i = 0; i < inv.Stacks.Count && totalRoom < cap; i++)
                {
                    var s = inv.Stacks[i];
                    if (s == null || s.Quantity <= 0 || s.ItemId != itemId || s.Quality != ItemQuality.Normal) continue;
                    if (s.Quantity < maxStack)
                        totalRoom += (long)maxStack - s.Quantity;
                }
            }
            if (totalRoom >= cap) return (int)Math.Min((long)int.MaxValue, cap);

            int stackCount = inv.Stacks != null ? inv.Stacks.Count : 0;
            int freeSlotCount = Math.Max(0, inv.MaxSlots - stackCount);
            if (freeSlotCount > 0)
            {
                int itemW = Math.Max(1, def.GridWidth);
                int itemH = Math.Max(1, def.GridHeight);
                bool[,] occupied = new bool[InventorySystem.GridColumns, InventorySystem.GridRows];
                if (inv.GridPlacements != null)
                {
                    for (int i = 0; i < inv.GridPlacements.Count; i++)
                    {
                        var p = inv.GridPlacements[i];
                        if (p == null || p.Quantity <= 0) continue;
                        int w = Math.Max(1, p.Width);
                        int h = Math.Max(1, p.Height);
                        for (int dx = 0; dx < w; dx++)
                        {
                            for (int dy = 0; dy < h; dy++)
                            {
                                int gx = p.GridX + dx;
                                int gy = p.GridY + dy;
                                if (gx >= 0 && gx < InventorySystem.GridColumns && gy >= 0 && gy < InventorySystem.GridRows)
                                    occupied[gx, gy] = true;
                            }
                        }
                    }
                }
                int fitSlots = 0;
                for (int y = 0; y <= InventorySystem.GridRows - itemH && fitSlots < freeSlotCount; y++)
                {
                    for (int x = 0; x <= InventorySystem.GridColumns - itemW && fitSlots < freeSlotCount; x++)
                    {
                        bool blocked = false;
                        for (int dx = 0; dx < itemW && !blocked; dx++)
                        {
                            for (int dy = 0; dy < itemH; dy++)
                            {
                                if (occupied[x + dx, y + dy]) { blocked = true; break; }
                            }
                        }
                        if (!blocked)
                        {
                            for (int dx = 0; dx < itemW; dx++)
                                for (int dy = 0; dy < itemH; dy++)
                                    occupied[x + dx, y + dy] = true;
                            fitSlots++;
                            totalRoom += maxStack;
                            if (totalRoom >= cap) return (int)Math.Min((long)int.MaxValue, cap);
                        }
                    }
                }
            }
            return (int)Math.Min(Math.Max(0L, totalRoom), cap);
        }

        private static UITK.VisualElement CreateMedallionIcon(
            string iconPath,
            string fallbackIconPath,
            float ringSize = 58f,
            float iconSize = 36f,
            string iconName = "anx_medallion_icon",
            bool actionRingClass = false)
        {
            var host = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
            host.AddToClassList(actionRingClass ? "anx-svc-action-icon-ring" : "anx-svc-medallion");
            host.style.backgroundImage = UITK.StyleKeyword.None;
            host.style.width = ringSize;
            host.style.height = ringSize;
            host.style.flexShrink = 0;
            host.style.alignItems = UITK.Align.Center;
            host.style.justifyContent = UITK.Justify.Center;

            string resolvedIcon = ResolveIconWithFallback(iconPath, fallbackIconPath);
            var ic = CosmicUi.CreateInlineImageIcon(resolvedIcon, iconSize, iconName);
            if (ic != null)
            {
                if (actionRingClass) ic.AddToClassList("anx-svc-action-icon");
                host.Add(ic);
            }

            var ringTex = Resources.Load<Texture2D>(FrameAureaMedallionRing);
            if (ringTex != null)
            {
                var ring = new UITK.VisualElement { name = "AureaMedallionRingOverlay", pickingMode = UITK.PickingMode.Ignore };
                ring.style.position = UITK.Position.Absolute;
                ring.style.left = ring.style.top = ring.style.right = ring.style.bottom = 0;
                ring.style.backgroundImage = new UITK.StyleBackground(ringTex);
                ring.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                host.Add(ring);
            }
            else
            {
                host.style.borderTopLeftRadius = host.style.borderTopRightRadius =
                    host.style.borderBottomLeftRadius = host.style.borderBottomRightRadius = ringSize * 0.5f;
                host.style.borderTopWidth = host.style.borderBottomWidth =
                    host.style.borderLeftWidth = host.style.borderRightWidth = 1.5f;
                host.style.borderTopColor = host.style.borderBottomColor =
                    host.style.borderLeftColor = host.style.borderRightColor = new Color(0.84f, 0.70f, 0.36f, 0.68f);
            }
            return host;
        }

        private static UITK.Button CreateBannerCtaButton(
            string label,
            string iconPath,
            Action onClick,
            bool primary = false,
            bool enabled = true,
            float minHeight = 40f,
            float fontSize = 11.5f)
        {
            var btn = new UITK.Button(() =>
            {
                if (!enabled) return;
                UIInputBlocker.SwallowPointer();
                onClick?.Invoke();
            })
            {
                text = ""
            };
            btn.AddToClassList(CosmicThemeApplier.SkipClass);
            btn.AddToClassList("anx-svc-action-cta");
            if (primary) btn.AddToClassList("anx-svc-btn--gold");
            btn.style.minHeight = Mathf.Max(44f, minHeight);
            btn.style.height = UITK.StyleKeyword.Auto;
            btn.style.paddingLeft = 26;
            btn.style.paddingRight = 26;
            btn.style.paddingTop = 8;
            btn.style.paddingBottom = 8;
            btn.style.alignItems = UITK.Align.Center;
            btn.style.justifyContent = UITK.Justify.Center;
            btn.style.backgroundColor = Color.clear;
            btn.style.borderTopWidth = btn.style.borderBottomWidth =
                btn.style.borderLeftWidth = btn.style.borderRightWidth = 0f;

            var idleTex = Resources.Load<Texture2D>(FrameAureaTabBannerIdle);
            var activeTex = Resources.Load<Texture2D>(FrameAureaTabBannerActive);
            var baseTex = (primary && activeTex != null) ? activeTex : idleTex;
            if (baseTex != null)
            {
                btn.style.backgroundImage = new UITK.StyleBackground(baseTex);
                btn.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                btn.style.unitySliceLeft = 128;
                btn.style.unitySliceRight = 128;
                btn.style.unitySliceTop = 38;
                btn.style.unitySliceBottom = 38;
                btn.style.unitySliceScale = 0.24f;
            }
            else
            {
                btn.style.backgroundColor = primary ? new Color(0.18f, 0.14f, 0.06f, 0.96f) : new Color(0.06f, 0.06f, 0.06f, 0.96f);
                btn.style.borderTopWidth = btn.style.borderBottomWidth =
                    btn.style.borderLeftWidth = btn.style.borderRightWidth = 1f;
                btn.style.borderTopColor = btn.style.borderBottomColor =
                    btn.style.borderLeftColor = btn.style.borderRightColor = primary ? GoldBright : GoldHairline;
                btn.style.borderTopLeftRadius = btn.style.borderTopRightRadius =
                    btn.style.borderBottomLeftRadius = btn.style.borderBottomRightRadius = 6;
            }

            CosmicUi.SetButtonIconAndText(btn, iconPath, label, iconSizePx: 15f, gapPx: 6f);
            var lbl = UITK.UQueryExtensions.Q<UITK.Label>(btn, "pd_btn_png_label");
            if (lbl != null)
            {
                lbl.style.color = enabled ? (primary ? GoldBright : TextLight) : new Color(0.56f, 0.54f, 0.50f, 0.85f);
                lbl.style.fontSize = fontSize;
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                lbl.style.flexShrink = 1;
                lbl.style.minWidth = 0;
            }

            if (enabled && activeTex != null && idleTex != null)
            {
                btn.RegisterCallback<UITK.PointerEnterEvent>(_ =>
                {
                    btn.style.backgroundImage = new UITK.StyleBackground(activeTex);
                    if (lbl != null) lbl.style.color = GoldBright;
                });
                btn.RegisterCallback<UITK.PointerLeaveEvent>(_ =>
                {
                    btn.style.backgroundImage = new UITK.StyleBackground(primary ? activeTex : idleTex);
                    if (lbl != null) lbl.style.color = primary ? GoldBright : TextLight;
                });
            }

            btn.SetEnabled(enabled);
            btn.style.opacity = enabled ? 1f : 0.60f;
            return btn;
        }

        private void EnsureServiceModalUi()
        {
            if (_serviceModalBackdrop != null && _serviceModalBackdrop.parent != null)
                return;

            var theme = EnsureUiTheme();
            var root = theme != null ? theme.Root : null;
            if (root == null) return;

            _serviceModalBackdrop = new UITK.VisualElement { name = "AureaNexoServiceModalBackdrop" };
            _serviceModalBackdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            _serviceModalBackdrop.AddToClassList(SolidTextBackdrop.SkipClass);
            _serviceModalBackdrop.AddToClassList("anx-svc-backdrop");
            var districtSheet = Resources.Load<UITK.StyleSheet>(DistrictModalsStyleSheetPath);
            if (districtSheet != null)
                _serviceModalBackdrop.styleSheets.Add(districtSheet);
            _serviceModalBackdrop.pickingMode = UITK.PickingMode.Position;
            _serviceModalBackdrop.style.position = UITK.Position.Absolute;
            _serviceModalBackdrop.style.left = 0;
            _serviceModalBackdrop.style.top = 0;
            _serviceModalBackdrop.style.right = 0;
            _serviceModalBackdrop.style.bottom = 0;
            _serviceModalBackdrop.style.alignItems = UITK.Align.Center;
            _serviceModalBackdrop.style.justifyContent = UITK.Justify.Center;
            _serviceModalBackdrop.style.backgroundColor = new Color(0f, 0f, 0f, 0.88f);
            _serviceModalBackdrop.style.display = UITK.DisplayStyle.None;
            _serviceModalBackdrop.RegisterCallback<UITK.ClickEvent>(evt =>
            {
                if (evt.target == _serviceModalBackdrop)
                {
                    UIInputBlocker.SwallowPointer();
                    CloseServiceModal();
                    evt.StopPropagation();
                }
            });

            _serviceModalWindow = new UITK.VisualElement { name = "AureaNexoServiceModalWindow" };
            _serviceModalWindow.AddToClassList(CosmicThemeApplier.SkipClass);
            _serviceModalWindow.AddToClassList(SolidTextBackdrop.SkipClass);
            _serviceModalWindow.AddToClassList("anx-svc-shell");
            _serviceModalWindow.style.width = 1240;
            _serviceModalWindow.style.maxWidth = UITK.Length.Percent(96);
            _serviceModalWindow.style.height = 790;
            _serviceModalWindow.style.maxHeight = UITK.Length.Percent(93);
            _serviceModalWindow.style.paddingLeft = 42;
            _serviceModalWindow.style.paddingRight = 42;
            _serviceModalWindow.style.paddingTop = 36;
            _serviceModalWindow.style.paddingBottom = 30;
            _serviceModalWindow.style.flexDirection = UITK.FlexDirection.Column;
            _serviceModalWindow.style.backgroundColor = new Color(0.02f, 0.02f, 0.02f, 0.98f);
            _serviceModalWindow.style.borderTopLeftRadius = _serviceModalWindow.style.borderTopRightRadius =
                _serviceModalWindow.style.borderBottomLeftRadius = _serviceModalWindow.style.borderBottomRightRadius = 10;
            _serviceModalWindow.style.borderTopWidth = _serviceModalWindow.style.borderBottomWidth =
                _serviceModalWindow.style.borderLeftWidth = _serviceModalWindow.style.borderRightWidth = 1f;
            _serviceModalWindow.style.borderTopColor = _serviceModalWindow.style.borderBottomColor =
                _serviceModalWindow.style.borderLeftColor = _serviceModalWindow.style.borderRightColor = new Color(0.84f, 0.70f, 0.36f, 0.34f);
            _serviceModalWindow.style.overflow = UITK.Overflow.Hidden;

            // Arte arquitetonica exclusiva full-bleed do modulo + scrim obsidiana para contraste cristalino
            _serviceModalBgArt = new UITK.VisualElement { name = "AureaModalBackdropArt", pickingMode = UITK.PickingMode.Ignore };
            _serviceModalBgArt.AddToClassList("anx-svc-bg-art");
            _serviceModalBgArt.style.position = UITK.Position.Absolute;
            _serviceModalBgArt.style.left = _serviceModalBgArt.style.top =
                _serviceModalBgArt.style.right = _serviceModalBgArt.style.bottom = 0;
            _serviceModalBgArt.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            _serviceModalWindow.Add(_serviceModalBgArt);

            var bgScrim = new UITK.VisualElement { name = "AureaModalObsidianScrim", pickingMode = UITK.PickingMode.Ignore };
            bgScrim.AddToClassList("anx-svc-bg-scrim");
            bgScrim.style.position = UITK.Position.Absolute;
            bgScrim.style.left = bgScrim.style.top = bgScrim.style.right = bgScrim.style.bottom = 0;
            bgScrim.style.backgroundColor = new Color(0f, 0f, 0f, 0.56f);
            _serviceModalWindow.Add(bgScrim);

            // Header obsidiana com retrato circular NPC, emblema dourado, pilulas de saldo e botao fechar esculpido
            var header = new UITK.VisualElement { name = "AureaModalHeader" };
            header.AddToClassList("anx-svc-header");
            header.style.flexDirection = UITK.FlexDirection.Row;
            header.style.alignItems = UITK.Align.Center;
            header.style.paddingLeft = 14;
            header.style.paddingRight = 14;
            header.style.paddingTop = 10;
            header.style.paddingBottom = 12;
            header.style.marginBottom = 14;
            header.style.flexShrink = 0;
            header.style.backgroundColor = new Color(0.03f, 0.03f, 0.03f, 0.90f);
            header.style.borderTopLeftRadius = header.style.borderTopRightRadius = 8;
            header.style.borderBottomLeftRadius = header.style.borderBottomRightRadius = 4;
            header.style.borderBottomWidth = 1f;
            header.style.borderBottomColor = GoldHairline;

            var headerLeft = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
            headerLeft.AddToClassList("anx-svc-header-left");
            headerLeft.style.flexDirection = UITK.FlexDirection.Row;
            headerLeft.style.alignItems = UITK.Align.Center;
            headerLeft.style.flexGrow = 1;
            headerLeft.style.flexShrink = 1;
            headerLeft.style.minWidth = 0;

            _serviceModalPortraitHost = new UITK.VisualElement { name = "AureaModalPortraitHost", pickingMode = UITK.PickingMode.Ignore };
            _serviceModalPortraitHost.AddToClassList("anx-svc-portrait-wrap");
            _serviceModalPortraitHost.style.width = 68;
            _serviceModalPortraitHost.style.height = 68;
            _serviceModalPortraitHost.style.flexShrink = 0;
            _serviceModalPortraitHost.style.marginRight = 14;
            _serviceModalPortraitHost.style.alignItems = UITK.Align.Center;
            _serviceModalPortraitHost.style.justifyContent = UITK.Justify.Center;
            headerLeft.Add(_serviceModalPortraitHost);

            var titleCol = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
            titleCol.AddToClassList("anx-svc-title-col");
            titleCol.style.flexGrow = 1;
            titleCol.style.flexShrink = 1;
            titleCol.style.minWidth = 0;

            var titleRow = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
            titleRow.style.flexDirection = UITK.FlexDirection.Row;
            titleRow.style.alignItems = UITK.Align.Center;
            titleRow.style.minWidth = 0;

            _serviceModalHeaderIconHost = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
            _serviceModalHeaderIconHost.style.width = 24;
            _serviceModalHeaderIconHost.style.height = 24;
            _serviceModalHeaderIconHost.style.flexShrink = 0;
            _serviceModalHeaderIconHost.style.marginRight = 8;
            _serviceModalHeaderIconHost.style.alignItems = UITK.Align.Center;
            _serviceModalHeaderIconHost.style.justifyContent = UITK.Justify.Center;
            titleRow.Add(_serviceModalHeaderIconHost);

            _serviceModalTitleLbl = new UITK.Label { pickingMode = UITK.PickingMode.Ignore };
            _serviceModalTitleLbl.AddToClassList("anx-svc-title");
            _serviceModalTitleLbl.style.fontSize = 20;
            _serviceModalTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _serviceModalTitleLbl.style.color = GoldBright;
            _serviceModalTitleLbl.style.letterSpacing = 1.3f;
            _serviceModalTitleLbl.style.textShadow = CosmicUi.Glow(GoldAccent, 6f, 0.48f);
            _serviceModalTitleLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
            _serviceModalTitleLbl.style.flexShrink = 1;
            _serviceModalTitleLbl.style.minWidth = 0;
            var dispFont = CosmicNameStyle.DisplayFont;
            if (dispFont != null)
                _serviceModalTitleLbl.style.unityFontDefinition = new UITK.StyleFontDefinition(UITK.FontDefinition.FromFont(dispFont));
            titleRow.Add(_serviceModalTitleLbl);
            titleCol.Add(titleRow);

            _serviceModalSubtitleLbl = new UITK.Label { pickingMode = UITK.PickingMode.Ignore };
            _serviceModalSubtitleLbl.AddToClassList("anx-svc-subtitle");
            _serviceModalSubtitleLbl.style.fontSize = 12;
            _serviceModalSubtitleLbl.style.color = TextMuted;
            _serviceModalSubtitleLbl.style.marginTop = 3;
            _serviceModalSubtitleLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
            titleCol.Add(_serviceModalSubtitleLbl);
            headerLeft.Add(titleCol);
            header.Add(headerLeft);

            var headerRight = new UITK.VisualElement();
            headerRight.AddToClassList("anx-svc-header-right");
            headerRight.style.flexDirection = UITK.FlexDirection.Row;
            headerRight.style.alignItems = UITK.Align.Center;
            headerRight.style.flexShrink = 0;

            _serviceModalBalanceHost = new UITK.VisualElement();
            _serviceModalBalanceHost.AddToClassList("anx-svc-pills-row");
            _serviceModalBalanceHost.style.flexDirection = UITK.FlexDirection.Row;
            _serviceModalBalanceHost.style.flexWrap = UITK.Wrap.Wrap;
            _serviceModalBalanceHost.style.justifyContent = UITK.Justify.FlexEnd;
            _serviceModalBalanceHost.style.alignItems = UITK.Align.Center;
            _serviceModalBalanceHost.style.flexShrink = 0;
            _serviceModalBalanceHost.style.marginLeft = 10;
            _serviceModalBalanceHost.style.marginRight = 10;
            headerRight.Add(_serviceModalBalanceHost);

            var closeBtn = new UITK.Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                CloseServiceModal();
            })
            {
                name = "AureaNexoModalCloseBtn",
                text = ""
            };
            closeBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            closeBtn.AddToClassList("anx-svc-close-btn");
            closeBtn.style.width = 42;
            closeBtn.style.height = 42;
            closeBtn.style.minWidth = 42;
            closeBtn.style.paddingLeft = closeBtn.style.paddingRight = closeBtn.style.paddingTop = closeBtn.style.paddingBottom = 0;
            closeBtn.style.marginLeft = closeBtn.style.marginRight = closeBtn.style.marginTop = closeBtn.style.marginBottom = 0;
            closeBtn.style.borderTopWidth = closeBtn.style.borderBottomWidth =
                closeBtn.style.borderLeftWidth = closeBtn.style.borderRightWidth = 0f;
            closeBtn.style.backgroundColor = Color.clear;
            closeBtn.style.alignItems = UITK.Align.Center;
            closeBtn.style.justifyContent = UITK.Justify.Center;
            var closeIcon = CosmicUi.CreateInlineImageIcon(IconAureaShopClose, 36f, "aurea_close_png");
            if (closeIcon != null)
            {
                closeIcon.AddToClassList("anx-svc-close-icon");
                closeIcon.style.width = 36;
                closeIcon.style.height = 36;
                closeIcon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                closeBtn.Add(closeIcon);
            }
            else
            {
                closeBtn.text = "X";
                closeBtn.style.color = GoldBright;
            }
            headerRight.Add(closeBtn);
            header.Add(headerRight);
            _serviceModalWindow.Add(header);

            // Area principal rolavel (ScrollView)
            _serviceModalScroll = new UITK.ScrollView(UITK.ScrollViewMode.Vertical) { name = "AureaModalScroll" };
            _serviceModalScroll.AddToClassList("anx-svc-scroll");
            _serviceModalScroll.style.flexGrow = 1;
            _serviceModalScroll.style.flexShrink = 1;
            _serviceModalScroll.style.minHeight = 0;
            _serviceModalScroll.style.backgroundColor = new Color(0.02f, 0.02f, 0.02f, 0.62f);
            _serviceModalScroll.style.borderTopLeftRadius = _serviceModalScroll.style.borderTopRightRadius =
                _serviceModalScroll.style.borderBottomLeftRadius = _serviceModalScroll.style.borderBottomRightRadius = 8;
            _serviceModalScroll.style.borderTopWidth = _serviceModalScroll.style.borderBottomWidth =
                _serviceModalScroll.style.borderLeftWidth = _serviceModalScroll.style.borderRightWidth = 1f;
            _serviceModalScroll.style.borderTopColor = _serviceModalScroll.style.borderBottomColor =
                _serviceModalScroll.style.borderLeftColor = _serviceModalScroll.style.borderRightColor = new Color(0.84f, 0.70f, 0.36f, 0.22f);
            _serviceModalScroll.style.paddingLeft = 14;
            _serviceModalScroll.style.paddingRight = 14;
            _serviceModalScroll.style.paddingTop = 14;
            _serviceModalScroll.style.paddingBottom = 14;

            _serviceModalContent = new UITK.VisualElement { name = "AureaModalContent" };
            _serviceModalContent.style.flexDirection = UITK.FlexDirection.Column;
            _serviceModalScroll.Add(_serviceModalContent);
            _serviceModalWindow.Add(_serviceModalScroll);

            // Barra de rodape obsidiana para acoes globais + Fechar [ESC]
            _serviceModalFooter = new UITK.VisualElement { name = "AureaModalFooter" };
            _serviceModalFooter.AddToClassList("anx-svc-footer");
            _serviceModalFooter.style.flexDirection = UITK.FlexDirection.Row;
            _serviceModalFooter.style.flexWrap = UITK.Wrap.Wrap;
            _serviceModalFooter.style.alignItems = UITK.Align.Center;
            _serviceModalFooter.style.justifyContent = UITK.Justify.FlexEnd;
            _serviceModalFooter.style.marginTop = 12;
            _serviceModalFooter.style.paddingTop = 10;
            _serviceModalFooter.style.borderTopWidth = 1f;
            _serviceModalFooter.style.borderTopColor = new Color(0.84f, 0.70f, 0.36f, 0.24f);
            _serviceModalFooter.style.flexShrink = 0;
            _serviceModalWindow.Add(_serviceModalFooter);

            // Moldura perimetral filigrana 9-slice dourada/obsidiana (cantos nitidos em qualquer resolucao!)
            var perimeterTex = Resources.Load<Texture2D>(FrameAureaModalPerimeter);
            if (perimeterTex != null)
            {
                var perimeterOverlay = new UITK.VisualElement { name = "AureaModalPerimeterFrame", pickingMode = UITK.PickingMode.Ignore };
                perimeterOverlay.AddToClassList("anx-svc-frame-perimeter");
                perimeterOverlay.style.position = UITK.Position.Absolute;
                perimeterOverlay.style.left = perimeterOverlay.style.top =
                    perimeterOverlay.style.right = perimeterOverlay.style.bottom = 0;
                perimeterOverlay.style.backgroundImage = new UITK.StyleBackground(perimeterTex);
                perimeterOverlay.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                perimeterOverlay.style.unitySliceLeft = 192;
                perimeterOverlay.style.unitySliceRight = 192;
                perimeterOverlay.style.unitySliceTop = 112;
                perimeterOverlay.style.unitySliceBottom = 112;
                perimeterOverlay.style.unitySliceScale = 0.42f;
                _serviceModalWindow.Add(perimeterOverlay);
            }

            _serviceModalBackdrop.Add(_serviceModalWindow);
            root.Add(_serviceModalBackdrop);

            if (Application.isPlaying)
            {
                _modalLiveTick = _serviceModalBackdrop.schedule.Execute(TickOpenServiceModalLive).Every(1000);
                _modalLiveTick.Pause();
            }
        }

        private void DestroyServiceModalUi()
        {
            if (_modalLiveTick != null)
            {
                _modalLiveTick.Pause();
                _modalLiveTick = null;
            }
            if (_serviceModalBackdrop != null)
            {
                UIInputBlocker.UnregisterPickArea(_serviceModalBackdrop);
                _serviceModalBackdrop.RemoveFromHierarchy();
                _serviceModalBackdrop = null;
            }
            _serviceModalWindow = null;
            _serviceModalBgArt = null;
            _serviceModalPortraitHost = null;
            _serviceModalHeaderIconHost = null;
            _serviceModalTitleLbl = null;
            _serviceModalSubtitleLbl = null;
            _serviceModalBalanceHost = null;
            _serviceModalScroll = null;
            _serviceModalContent = null;
            _serviceModalFooter = null;
            _contractsRenewBtn = null;
            _activeModalKind = ActiveServiceModalKind.None;
            _exchangeOpenedHourSeed = -1;
            _pendingRestoreScrollY = -1f;
            _pendingRestoreScrollKind = ActiveServiceModalKind.None;
            _lastCustomModalIsDocks = false;
            _lastCustomModalButtons = null;
        }

        private void TickOpenServiceModalLive()
        {
            if (!_serviceModalOpen) return;
            if (_activeModalKind == ActiveServiceModalKind.ContractsBoard)
            {
                UpdateContractsRenewButtonState();
            }
            else if (_activeModalKind == ActiveServiceModalKind.PrismaticExchange)
            {
                int currentSeed = AureaNexoHubRules.ComputeRollingCosmicHourSeed(DateTime.UtcNow);
                if (_exchangeOpenedHourSeed >= 0 && currentSeed != _exchangeOpenedHourSeed)
                {
                    OpenPrismaticExchangeModal();
                    ShowToast(AureaNexoLocalizationCatalog.GetExchangeRefreshButton(CityLanguage));
                }
            }
        }

        private bool IsUnifiedHudStateSyncActive()
        {
            return _unifiedHudInitialized
                && _heroActor != null
                && _session?.PlayerSquad != null
                && _session.PlayerSquad.Count > 0
                && _session.PlayerSquad[0] != null;
        }

        private void RefreshServiceModalIfOpen()
        {
            if (!_serviceModalOpen) return;
            switch (_activeModalKind)
            {
                case ActiveServiceModalKind.FastTravel: OpenFastTravelModal(); break;
                case ActiveServiceModalKind.PrismaticExchange: OpenPrismaticExchangeModal(); break;
                case ActiveServiceModalKind.QuantumBank: OpenQuantumBankModal(); break;
                case ActiveServiceModalKind.ImperialTavern: OpenImperialTavernModal(); break;
                case ActiveServiceModalKind.ContractsBoard: OpenContractsModal(); break;
                case ActiveServiceModalKind.LyceumArchive: OpenLyceumArchiveModal(); break;
                case ActiveServiceModalKind.ConclaveDiplomacy: OpenConclaveDiplomacyModal(); break;
                case ActiveServiceModalKind.Custom:
                    if (_lastCustomModalIsDocks)
                        OpenImperialDocksCommandModal();
                    else if (!string.IsNullOrEmpty(_lastCustomModalTitle))
                        OpenServiceModal(_lastCustomModalTitle, _lastCustomModalBody, _lastCustomModalButtons, _lastCustomModalHeaderIcon);
                    break;
            }
        }

        private bool BeginServiceModal(ActiveServiceModalKind kind, string title, string subtitle, string headerIconPath)
        {
            bool isSameKindRefresh = _serviceModalOpen && _activeModalKind == kind;
            if (isSameKindRefresh)
            {
                if (_serviceModalScroll != null)
                {
                    _pendingRestoreScrollY = _serviceModalScroll.scrollOffset.y;
                    _pendingRestoreScrollKind = kind;
                }
            }
            else
            {
                _pendingRestoreScrollY = -1f;
                _pendingRestoreScrollKind = ActiveServiceModalKind.None;
                CloseAllOverlayModals();
            }

            EnsureServiceModalUi();
            if (_serviceModalBackdrop == null || _serviceModalContent == null || _serviceModalFooter == null)
                return false;

            _activeModalKind = kind;
            _contractsRenewBtn = null;
            _serviceModalTitleLbl.text = title ?? "";
            string cleanSub = StripDuplicateBalancePrefix(subtitle, kind);
            _serviceModalSubtitleLbl.text = cleanSub;
            _serviceModalSubtitleLbl.style.display = string.IsNullOrWhiteSpace(cleanSub)
                ? UITK.DisplayStyle.None
                : UITK.DisplayStyle.Flex;

            if (_serviceModalBgArt != null)
            {
                var bgTex = Resources.Load<Texture2D>(ResolveServiceModalBackdropPath(kind));
                _serviceModalBgArt.style.backgroundImage = bgTex != null
                    ? new UITK.StyleBackground(bgTex)
                    : new UITK.StyleBackground();
            }

            if (_serviceModalPortraitHost != null)
            {
                _serviceModalPortraitHost.Clear();
                string portraitId = ResolveServiceModalPortraitId(kind);
                Texture2D portraitTex = CharacterPortraitView.LoadPreferred(portraitId);

                var inner = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                inner.AddToClassList("anx-svc-portrait-img");
                inner.style.width = 48;
                inner.style.height = 48;
                inner.style.borderTopLeftRadius = inner.style.borderTopRightRadius =
                    inner.style.borderBottomLeftRadius = inner.style.borderBottomRightRadius = 24;
                inner.style.overflow = UITK.Overflow.Hidden;
                inner.style.backgroundColor = new Color(0.03f, 0.03f, 0.03f, 0.94f);
                inner.style.alignItems = UITK.Align.Center;
                inner.style.justifyContent = UITK.Justify.Center;
                if (portraitTex != null)
                {
                    inner.style.backgroundImage = new UITK.StyleBackground(portraitTex);
                    inner.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
                }
                else
                {
                    var fallbackIc = CosmicUi.CreateInlineImageIcon(
                        string.IsNullOrEmpty(headerIconPath) ? IconAureaPlanetHub : headerIconPath,
                        28f,
                        "aurea_portrait_fallback");
                    if (fallbackIc != null) inner.Add(fallbackIc);
                }
                _serviceModalPortraitHost.Add(inner);

                var ringTex = Resources.Load<Texture2D>(FrameAureaPortraitRing);
                if (ringTex != null)
                {
                    var ring = new UITK.VisualElement { name = "AureaModalPortraitRing", pickingMode = UITK.PickingMode.Ignore };
                    ring.AddToClassList("anx-svc-portrait-ring");
                    ring.style.position = UITK.Position.Absolute;
                    ring.style.left = ring.style.top = ring.style.right = ring.style.bottom = 0;
                    ring.style.backgroundImage = new UITK.StyleBackground(ringTex);
                    ring.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                    _serviceModalPortraitHost.Add(ring);
                }
                else
                {
                    inner.style.borderTopWidth = inner.style.borderBottomWidth =
                        inner.style.borderLeftWidth = inner.style.borderRightWidth = 1.5f;
                    inner.style.borderTopColor = inner.style.borderBottomColor =
                        inner.style.borderLeftColor = inner.style.borderRightColor = new Color(0.84f, 0.70f, 0.36f, 0.75f);
                }
            }

            _serviceModalHeaderIconHost.Clear();
            var iconEl = CosmicUi.CreateInlineImageIcon(string.IsNullOrEmpty(headerIconPath) ? IconAureaPlanetHub : headerIconPath, 22f, "aurea_hdr_icon");
            if (iconEl != null) _serviceModalHeaderIconHost.Add(iconEl);

            _serviceModalBalanceHost.Clear();
            _serviceModalContent.Clear();
            _serviceModalFooter.Clear();
            return true;
        }

        private void ShowPreparedServiceModal()
        {
            if (_serviceModalBackdrop == null) return;
            if (_serviceModalFooter != null)
            {
                _serviceModalFooter.style.display = _serviceModalFooter.childCount > 0
                    ? UITK.DisplayStyle.Flex
                    : UITK.DisplayStyle.None;
            }

            bool wasOpen = _serviceModalOpen;
            _serviceModalBackdrop.style.display = UITK.DisplayStyle.Flex;
            if (!wasOpen)
            {
                _serviceModalBackdrop.BringToFront();
                UIInputBlocker.RegisterPickArea(_serviceModalBackdrop);
                _serviceModalOpen = true;
                UIInputBlocker.SetModalOpen(ModalGateOwner, true);
            }
            if (_modalLiveTick != null) _modalLiveTick.Resume();

            if (_pendingRestoreScrollKind == _activeModalKind && _pendingRestoreScrollY >= 0f && _serviceModalScroll != null)
            {
                float restoreY = _pendingRestoreScrollY;
                _pendingRestoreScrollY = -1f;
                _pendingRestoreScrollKind = ActiveServiceModalKind.None;
                _serviceModalScroll.schedule.Execute(() =>
                {
                    if (_serviceModalScroll != null)
                        _serviceModalScroll.scrollOffset = new Vector2(0f, restoreY);
                });
            }
            else if (!wasOpen && _serviceModalScroll != null)
            {
                _serviceModalScroll.scrollOffset = Vector2.zero;
            }
        }

        private void CloseServiceModal()
        {
            if (_modalLiveTick != null) _modalLiveTick.Pause();
            if (_serviceModalBackdrop != null)
            {
                _serviceModalBackdrop.style.display = UITK.DisplayStyle.None;
                UIInputBlocker.UnregisterPickArea(_serviceModalBackdrop);
            }
            _activeModalKind = ActiveServiceModalKind.None;
            _contractsRenewBtn = null;
            _exchangeOpenedHourSeed = -1;
            _pendingRestoreScrollY = -1f;
            _pendingRestoreScrollKind = ActiveServiceModalKind.None;
            if (_serviceModalOpen)
            {
                _serviceModalOpen = false;
                UIInputBlocker.SetModalOpen(ModalGateOwner, false);
            }
        }

        private void AddHeaderBalancePill(string iconPath, string valueText, Color accentColor)
        {
            if (_serviceModalBalanceHost == null) return;
            var pill = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
            pill.AddToClassList("anx-svc-stat-pill");
            pill.style.flexDirection = UITK.FlexDirection.Row;
            pill.style.alignItems = UITK.Align.Center;
            pill.style.height = 34;
            pill.style.paddingLeft = 10;
            pill.style.paddingRight = 12;
            pill.style.marginLeft = 6;
            pill.style.marginTop = 2;
            pill.style.marginBottom = 2;
            pill.style.backgroundColor = new Color(0.04f, 0.04f, 0.04f, 0.92f);
            pill.style.borderTopLeftRadius = pill.style.borderTopRightRadius =
                pill.style.borderBottomLeftRadius = pill.style.borderBottomRightRadius = 6;
            pill.style.borderTopWidth = pill.style.borderBottomWidth =
                pill.style.borderLeftWidth = pill.style.borderRightWidth = 1f;
            pill.style.borderTopColor = pill.style.borderBottomColor =
                pill.style.borderLeftColor = pill.style.borderRightColor = new Color(0.84f, 0.70f, 0.36f, 0.44f);

            var ic = CosmicUi.CreateInlineImageIcon(iconPath, 18f, "aurea_bal_icon");
            if (ic != null)
            {
                ic.style.marginRight = 6;
                pill.Add(ic);
            }
            var lbl = new UITK.Label(valueText) { pickingMode = UITK.PickingMode.Ignore };
            lbl.style.fontSize = 12.5f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = accentColor;
            pill.Add(lbl);
            _serviceModalBalanceHost.Add(pill);
        }

        private static UITK.VisualElement CreateOrnateCard(float marginBottom = 10f, float selected = 0f, float dim = 0f)
        {
            bool isSelected = selected >= 0.45f;
            Color bgIdle = isSelected
                ? new Color(0.08f, 0.075f, 0.06f, 0.96f)
                : new Color(0.045f, 0.045f, 0.045f, 0.92f);
            Color bgHover = isSelected
                ? new Color(0.10f, 0.092f, 0.07f, 0.98f)
                : new Color(0.07f, 0.068f, 0.06f, 0.95f);
            Color borderIdle = isSelected
                ? new Color(0.95f, 0.79f, 0.42f, 0.56f)
                : new Color(0.76f, 0.64f, 0.36f, 0.28f);
            Color borderHover = isSelected
                ? new Color(1.00f, 0.90f, 0.58f, 0.82f)
                : new Color(0.90f, 0.76f, 0.44f, 0.58f);

            var card = new UITK.VisualElement();
            card.style.flexDirection = UITK.FlexDirection.Column;
            card.style.paddingLeft = 18;
            card.style.paddingRight = 18;
            card.style.paddingTop = 16;
            card.style.paddingBottom = 16;
            card.style.marginBottom = marginBottom;
            card.style.backgroundColor = bgIdle;
            card.style.borderTopLeftRadius = card.style.borderTopRightRadius =
                card.style.borderBottomLeftRadius = card.style.borderBottomRightRadius = 7;
            card.style.borderTopWidth = card.style.borderBottomWidth = card.style.borderRightWidth = 1f;
            card.style.borderLeftWidth = isSelected ? 3f : 1f;
            card.style.borderTopColor = card.style.borderBottomColor = card.style.borderRightColor = borderIdle;
            card.style.borderLeftColor = isSelected ? new Color(0.95f, 0.79f, 0.42f, 0.78f) : borderIdle;
            if (dim > 0.01f)
                card.style.opacity = Mathf.Clamp01(1f - dim * 0.55f);

            card.RegisterCallback<UITK.PointerEnterEvent>(_ =>
            {
                card.style.backgroundColor = bgHover;
                card.style.borderTopColor = card.style.borderBottomColor = card.style.borderRightColor = borderHover;
                if (!isSelected) card.style.borderLeftColor = borderHover;
            });
            card.RegisterCallback<UITK.PointerLeaveEvent>(_ =>
            {
                card.style.backgroundColor = bgIdle;
                card.style.borderTopColor = card.style.borderBottomColor = card.style.borderRightColor = borderIdle;
                card.style.borderLeftColor = isSelected ? new Color(0.95f, 0.79f, 0.42f, 0.78f) : borderIdle;
            });
            return card;
        }

        private static UITK.Button CreateOrnateActionButton(
            string label,
            string iconPath,
            AureaModalButtonStyle style,
            Color textColor,
            Action onClick,
            float height = 36f,
            float minWidth = 0f,
            bool enabled = true,
            float selected = 0f,
            float fontSize = 12.5f)
        {
            var btn = new UITK.Button(() =>
            {
                if (!enabled) return;
                UIInputBlocker.SwallowPointer();
                onClick?.Invoke();
            })
            {
                text = ""
            };
            btn.AddToClassList(CosmicThemeApplier.SkipClass);
            btn.style.minHeight = Mathf.Max(36f, height);
            btn.style.height = UITK.StyleKeyword.Auto;
            if (minWidth > 0f) btn.style.minWidth = minWidth;
            btn.style.paddingLeft = 16;
            btn.style.paddingRight = 16;
            btn.style.paddingTop = 6;
            btn.style.paddingBottom = 6;
            btn.style.marginLeft = 4;
            btn.style.marginRight = 4;
            btn.style.marginTop = 2;
            btn.style.marginBottom = 2;
            btn.style.borderTopLeftRadius = btn.style.borderTopRightRadius =
                btn.style.borderBottomLeftRadius = btn.style.borderBottomRightRadius = 6;
            btn.style.borderTopWidth = btn.style.borderBottomWidth =
                btn.style.borderLeftWidth = btn.style.borderRightWidth = 1f;

            Color bgIdle;
            Color bgHover;
            Color borderIdle;
            Color borderHover;
            switch (style)
            {
                case AureaModalButtonStyle.HeroButton:
                    bgIdle = new Color(0.18f, 0.14f, 0.06f, 0.96f);
                    bgHover = new Color(0.26f, 0.20f, 0.08f, 0.98f);
                    borderIdle = GoldBright;
                    borderHover = new Color(1.00f, 0.95f, 0.74f, 1f);
                    break;
                case AureaModalButtonStyle.DangerButton:
                    bgIdle = new Color(0.14f, 0.04f, 0.05f, 0.95f);
                    bgHover = new Color(0.22f, 0.06f, 0.07f, 0.98f);
                    borderIdle = new Color(1.00f, 0.38f, 0.48f, 0.72f);
                    borderHover = new Color(1.00f, 0.56f, 0.64f, 0.96f);
                    break;
                case AureaModalButtonStyle.Pill:
                    bool pillActive = selected >= 0.45f;
                    bgIdle = pillActive
                        ? new Color(0.16f, 0.13f, 0.06f, 0.95f)
                        : new Color(0.05f, 0.05f, 0.05f, 0.92f);
                    bgHover = new Color(0.10f, 0.095f, 0.08f, 0.96f);
                    borderIdle = pillActive
                        ? GoldBright
                        : new Color(0.76f, 0.64f, 0.36f, 0.40f);
                    borderHover = new Color(0.92f, 0.78f, 0.46f, 0.74f);
                    break;
                case AureaModalButtonStyle.Button:
                default:
                    bgIdle = new Color(0.06f, 0.06f, 0.06f, 0.96f);
                    bgHover = new Color(0.11f, 0.105f, 0.09f, 0.98f);
                    borderIdle = new Color(0.80f, 0.68f, 0.38f, 0.62f);
                    borderHover = GoldBright;
                    break;
            }

            btn.style.backgroundColor = bgIdle;
            btn.style.borderTopColor = btn.style.borderBottomColor =
                btn.style.borderLeftColor = btn.style.borderRightColor = borderIdle;

            CosmicUi.SetButtonIconAndText(btn, iconPath, label, iconSizePx: 16f, gapPx: 6f);
            var lbl = UITK.UQueryExtensions.Q<UITK.Label>(btn, "pd_btn_png_label");
            if (lbl != null)
            {
                lbl.style.color = enabled ? textColor : new Color(0.56f, 0.54f, 0.50f, 0.85f);
                lbl.style.fontSize = fontSize;
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                lbl.style.flexShrink = 1;
                lbl.style.minWidth = 0;
            }

            if (enabled)
            {
                btn.RegisterCallback<UITK.PointerEnterEvent>(_ =>
                {
                    btn.style.backgroundColor = bgHover;
                    btn.style.borderTopColor = btn.style.borderBottomColor =
                        btn.style.borderLeftColor = btn.style.borderRightColor = borderHover;
                });
                btn.RegisterCallback<UITK.PointerLeaveEvent>(_ =>
                {
                    btn.style.backgroundColor = bgIdle;
                    btn.style.borderTopColor = btn.style.borderBottomColor =
                        btn.style.borderLeftColor = btn.style.borderRightColor = borderIdle;
                });
            }

            btn.SetEnabled(enabled);
            btn.style.opacity = enabled ? 1f : 0.62f;
            return btn;
        }

        private static string ResolveDistrictBackdropPath(AureaNexoDistrict district)
        {
            switch (district)
            {
                case AureaNexoDistrict.AtrioDoSoberano: return ResolveIconWithFallback(BgAureaAstrolabe, BgAureaCitadelHub);
                case AureaNexoDistrict.CidadelaDoConclave: return BgAureaCitadelHub;
                case AureaNexoDistrict.DocasImperiaisBolsa: return BgAureaDocks;
                case AureaNexoDistrict.LiceuAstralArquivo: return ResolveIconWithFallback(BgAureaLyceum, BgAureaCitadelHub);
                case AureaNexoDistrict.CamaraDosContratos: return BgAureaContracts;
                case AureaNexoDistrict.BancoCofreQuantico: return BgAureaBank;
                case AureaNexoDistrict.BoticaReliquiasCosmicas: return BgAureaApothecary;
                case AureaNexoDistrict.TavernaTermasImperiais: return ResolveIconWithFallback(BgAureaTermas, BgAureaTavern);
                case AureaNexoDistrict.ForjaEstaleiroAether: return ResolveIconWithFallback(BgAureaForge, BgAureaEmporium);
                default: return BgAureaCitadelHub;
            }
        }

        private void OpenServiceModal(string title, string body, List<(string Label, Action OnClick, string IconPath)> buttons, string headerIconPath = null)
        {
            GameLanguage lang = CityLanguage;
            bool isDocks = headerIconPath == IconAureaDocks && buttons != null && buttons.Count == 3;
            _lastCustomModalIsDocks = isDocks;
            _lastCustomModalTitle = title ?? "";
            _lastCustomModalBody = body ?? "";
            _lastCustomModalHeaderIcon = headerIconPath ?? IconAureaDocks;
            _lastCustomModalButtons = buttons != null ? new List<(string Label, Action OnClick, string IconPath)>(buttons) : null;

            string subtitle = isDocks ? AureaNexoLocalizationCatalog.GetDocksSubtitle(lang) : "";
            if (!BeginServiceModal(ActiveServiceModalKind.Custom, title, subtitle, headerIconPath ?? IconAureaDocks)) return;

            if (!string.IsNullOrWhiteSpace(body))
            {
                var bodyCard = CreateOrnateCard(marginBottom: 12f);
                bodyCard.AddToClassList("anx-svc-hero-card");
                var bodyLbl = new UITK.Label(body) { pickingMode = UITK.PickingMode.Ignore };
                bodyLbl.style.fontSize = 13.5f;
                bodyLbl.style.color = TextLight;
                bodyLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                bodyCard.Add(bodyLbl);
                _serviceModalContent.Add(bodyCard);
            }

            if (buttons != null && buttons.Count > 0)
            {
                var grid = new UITK.VisualElement();
                grid.AddToClassList("anx-svc-action-grid");
                grid.style.flexDirection = UITK.FlexDirection.Row;
                grid.style.flexWrap = UITK.Wrap.Wrap;
                grid.style.alignItems = UITK.Align.Stretch;

                bool useHalf = buttons.Count == 2 || buttons.Count == 4;
                for (int i = 0; i < buttons.Count; i++)
                {
                    var b = buttons[i];
                    string iconPath = b.IconPath;
                    string cardDesc = "";
                    bool isPrimary = i == 0;
                    if (isDocks)
                    {
                        if (i == 0) { cardDesc = AureaNexoLocalizationCatalog.GetDocksLaunchCardDesc(lang); iconPath = IconAureaDocks; }
                        else if (i == 1) { cardDesc = AureaNexoLocalizationCatalog.GetDocksShipyardCardDesc(lang); iconPath = ResolveIconWithFallback(IconAureaForgeEmblem, b.IconPath ?? IconAureaTravel); }
                        else { cardDesc = AureaNexoLocalizationCatalog.GetDocksMotherShipCardDesc(lang); iconPath = IconAureaPlanetHub; }
                    }

                    var actionCard = CreateOrnateCard(marginBottom: 8f, selected: isPrimary ? 0.65f : 0f);
                    actionCard.AddToClassList("anx-svc-action-card");
                    if (useHalf) actionCard.AddToClassList("anx-svc-action-card--half");
                    actionCard.style.width = useHalf ? UITK.Length.Percent(48.5f) : (buttons.Count == 1 ? UITK.Length.Percent(100f) : UITK.Length.Percent(32f));
                    actionCard.style.minWidth = useHalf ? 280 : 240;
                    actionCard.style.flexGrow = 1;
                    actionCard.style.marginLeft = 4;
                    actionCard.style.marginRight = 4;
                    actionCard.style.justifyContent = UITK.Justify.SpaceBetween;
                    actionCard.style.alignItems = UITK.Align.Center;
                    actionCard.style.minHeight = 220;

                    var topStack = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                    topStack.style.alignItems = UITK.Align.Center;
                    topStack.style.width = UITK.Length.Percent(100f);

                    var medallion = CreateMedallionIcon(iconPath, IconAureaDocks, ringSize: 66f, iconSize: 40f, iconName: $"aurea_docks_card_ic_{i}", actionRingClass: true);
                    medallion.style.marginBottom = 12;
                    topStack.Add(medallion);

                    var cTitle = new UITK.Label(b.Label ?? "") { pickingMode = UITK.PickingMode.Ignore };
                    cTitle.AddToClassList("anx-svc-action-title");
                    cTitle.style.fontSize = 14.5f;
                    cTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                    cTitle.style.color = isPrimary ? GoldBright : TextLight;
                    cTitle.style.whiteSpace = UITK.WhiteSpace.Normal;
                    cTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
                    cTitle.style.marginBottom = 6;
                    topStack.Add(cTitle);

                    if (!string.IsNullOrWhiteSpace(cardDesc))
                    {
                        var cDesc = new UITK.Label(cardDesc) { pickingMode = UITK.PickingMode.Ignore };
                        cDesc.AddToClassList("anx-svc-action-desc");
                        cDesc.style.fontSize = 12f;
                        cDesc.style.color = TextMuted;
                        cDesc.style.whiteSpace = UITK.WhiteSpace.Normal;
                        cDesc.style.unityTextAlign = TextAnchor.MiddleCenter;
                        cDesc.style.marginBottom = 14;
                        topStack.Add(cDesc);
                    }
                    actionCard.Add(topStack);

                    var cta = CreateBannerCtaButton(b.Label ?? "", iconPath, b.OnClick, primary: isPrimary, enabled: b.OnClick != null, minHeight: 42f, fontSize: 11.5f);
                    cta.style.width = UITK.Length.Percent(100f);
                    actionCard.Add(cta);
                    grid.Add(actionCard);
                }
                _serviceModalContent.Add(grid);
            }
            ShowPreparedServiceModal();
        }

        // ==================== 1. VIAGEM RAPIDA / ASTROLABIO (GRADE 3x3 EQUILIBRADA) ====================
        private void OpenFastTravelModal()
        {
            GameLanguage lang = CityLanguage;
            int loaded = LastAssetLoadReport != null ? LastAssetLoadReport.CustomLoadedCount : 0;
            int total = LastAssetLoadReport != null ? LastAssetLoadReport.Slots.Count : 0;
            if (!BeginServiceModal(
                    ActiveServiceModalKind.FastTravel,
                    AureaNexoLocalizationCatalog.GetFastTravelModalTitle(lang),
                    AureaNexoLocalizationCatalog.GetFastTravelSubtitle(lang),
                    ResolveIconWithFallback(IconAureaAstrolabeEmblem, IconAureaTravel)))
                return;

            var introCard = CreateOrnateCard(marginBottom: 10f);
            introCard.AddToClassList("anx-svc-hero-card");
            var introLbl = new UITK.Label(AureaNexoLocalizationCatalog.GetFastTravelBody(lang, loaded, total, _stations.Count)) { pickingMode = UITK.PickingMode.Ignore };
            introLbl.style.fontSize = 12.5f;
            introLbl.style.color = TextLight;
            introLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
            introCard.Add(introLbl);
            _serviceModalContent.Add(introCard);

            var districts = new (AureaNexoDistrict District, string IconPath, string FallbackIcon)[]
            {
                (AureaNexoDistrict.AtrioDoSoberano, IconAureaAstrolabeEmblem, IconAureaTravel),
                (AureaNexoDistrict.CidadelaDoConclave, IconAureaConclave, IconAureaConclave),
                (AureaNexoDistrict.DocasImperiaisBolsa, IconAureaDocks, IconAureaDocks),
                (AureaNexoDistrict.LiceuAstralArquivo, IconAureaLyceumEmblem, IconAureaLyceum),
                (AureaNexoDistrict.CamaraDosContratos, IconAureaContracts, IconAureaContracts),
                (AureaNexoDistrict.BancoCofreQuantico, IconAureaBank, IconAureaBank),
                (AureaNexoDistrict.BoticaReliquiasCosmicas, IconAureaApothecary, IconAureaApothecary),
                (AureaNexoDistrict.TavernaTermasImperiais, IconAureaTermas, IconAureaTavern),
                (AureaNexoDistrict.ForjaEstaleiroAether, IconAureaForgeEmblem, "Textures/UI/panels/icon_anvil_hammer_forge"),
            };

            var grid = new UITK.VisualElement();
            grid.AddToClassList("anx-svc-ft-grid");
            grid.style.flexDirection = UITK.FlexDirection.Row;
            grid.style.flexWrap = UITK.Wrap.Wrap;
            grid.style.alignItems = UITK.Align.Stretch;

            for (int i = 0; i < districts.Length; i++)
            {
                var entry = districts[i];
                bool isCurrent = entry.District == CurrentDistrict;
                var card = CreateOrnateCard(marginBottom: 8f, selected: isCurrent ? 0.9f : 0f);
                card.AddToClassList("anx-svc-ft-card");
                if (isCurrent) card.AddToClassList("anx-svc-card--active");
                card.style.width = UITK.Length.Percent(32f);
                card.style.minWidth = 230;
                card.style.flexGrow = 1;
                card.style.marginLeft = 4;
                card.style.marginRight = 4;
                card.style.paddingLeft = 12;
                card.style.paddingRight = 12;
                card.style.paddingTop = 12;
                card.style.paddingBottom = 12;
                card.style.flexDirection = UITK.FlexDirection.Row;
                card.style.alignItems = UITK.Align.Center;
                card.style.justifyContent = UITK.Justify.FlexStart;
                card.style.minHeight = 92;
                card.style.overflow = UITK.Overflow.Hidden;
                card.focusable = true;

                // Marca d'agua sutil exclusiva do distrito (inclui bg_aurea_forge na Forja Aether)
                var distBgTex = Resources.Load<Texture2D>(ResolveDistrictBackdropPath(entry.District));
                if (distBgTex != null)
                {
                    var artTint = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                    artTint.style.position = UITK.Position.Absolute;
                    artTint.style.left = artTint.style.top = artTint.style.right = artTint.style.bottom = 0;
                    artTint.style.backgroundImage = new UITK.StyleBackground(distBgTex);
                    artTint.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
                    artTint.style.opacity = isCurrent ? 0.24f : 0.14f;
                    card.Add(artTint);
                }

                var medallion = CreateMedallionIcon(entry.IconPath, entry.FallbackIcon, ringSize: 50f, iconSize: 28f, iconName: $"aurea_ft_icon_{i}");
                medallion.style.marginRight = 10;
                card.Add(medallion);

                var col = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                col.style.flexGrow = 1;
                col.style.flexShrink = 1;
                col.style.minWidth = 0;

                var nm = new UITK.Label(AureaNexoLocalizationCatalog.GetFastTravelDistrictButton(entry.District, lang)) { pickingMode = UITK.PickingMode.Ignore };
                nm.style.fontSize = 13f;
                nm.style.unityFontStyleAndWeight = FontStyle.Bold;
                nm.style.color = isCurrent ? GoldBright : TextLight;
                nm.style.whiteSpace = UITK.WhiteSpace.Normal;
                col.Add(nm);

                var sub = new UITK.Label(AureaNexoLocalizationCatalog.GetDistrictSubtitle(entry.District, lang)) { pickingMode = UITK.PickingMode.Ignore };
                sub.style.fontSize = 10.5f;
                sub.style.color = TextMuted;
                sub.style.whiteSpace = UITK.WhiteSpace.Normal;
                sub.style.marginTop = 2;
                col.Add(sub);
                card.Add(col);

                var targetDistrict = entry.District;
                card.RegisterCallback<UITK.ClickEvent>(evt =>
                {
                    UIInputBlocker.SwallowPointer();
                    TeleportToDistrict(targetDistrict);
                    evt.StopPropagation();
                });
                card.RegisterCallback<UITK.KeyDownEvent>(evt =>
                {
                    if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter || evt.keyCode == KeyCode.Space)
                    {
                        TeleportToDistrict(targetDistrict);
                        evt.StopPropagation();
                    }
                });
                grid.Add(card);
            }
            _serviceModalContent.Add(grid);

            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetLyceumOpenOverviewButton(lang),
                ResolveIconWithFallback(IconAureaLyceumEmblem, IconAureaLyceum),
                AureaModalButtonStyle.Button, CyanAccent, () => { CloseServiceModal(); ToggleCosmicOverview(); }, 36f));
            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetFastTravelLaunchSpaceButton(lang), IconAureaDocks,
                AureaModalButtonStyle.HeroButton, GoldBright, LaunchToCosmicSpaceFlight, 36f));
            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetFastTravelReturnMotherShipButton(lang), IconAureaPlanetHub,
                AureaModalButtonStyle.Button, TextLight, ReturnToMotherShip, 36f));

            ShowPreparedServiceModal();
        }

        // ==================== 2. BOLSA PRISMATICA (HORA ROLANTE + CAPACIDADE REAL + SPARKLINE 24H) ====================
        private void OpenPrismaticExchangeModal()
        {
            GameLanguage lang = CityLanguage;
            int gold = _session?.Inventory != null ? _session.Inventory.Gold : 0;
            if (!BeginServiceModal(
                    ActiveServiceModalKind.PrismaticExchange,
                    AureaNexoLocalizationCatalog.GetExchangeModalTitle(lang),
                    AureaNexoLocalizationCatalog.GetExchangeSubtitle(lang),
                    IconAureaExchange))
                return;

            AddHeaderBalancePill(CosmicTheme.IconSovereignCoin3D, $"{gold:N0} SOB", GoldBright);

            // Seletor de lotes: x1, x5, x10, MAX
            var batchBar = new UITK.VisualElement();
            batchBar.style.flexDirection = UITK.FlexDirection.Row;
            batchBar.style.flexWrap = UITK.Wrap.Wrap;
            batchBar.style.alignItems = UITK.Align.Center;
            batchBar.style.marginBottom = 10;

            for (int p = 0; p < AureaNexoHubRules.ExchangeBatchPresets.Length; p++)
            {
                int preset = AureaNexoHubRules.ExchangeBatchPresets[p];
                bool active = !_exchangeBatchIsMax && _exchangeBatchSize == preset;
                string txt = AureaNexoLocalizationCatalog.GetExchangeBatchLabel(lang, preset, isMax: false);
                batchBar.Add(CreateOrnateActionButton(
                    txt, null, active ? AureaModalButtonStyle.HeroButton : AureaModalButtonStyle.Pill,
                    active ? GoldBright : TextLight,
                    () => { _exchangeBatchIsMax = false; _exchangeBatchSize = preset; OpenPrismaticExchangeModal(); },
                    height: 36f, minWidth: 66f, selected: active ? 1f : 0f, fontSize: 12f));
            }
            bool maxActive = _exchangeBatchIsMax;
            batchBar.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetExchangeBatchLabel(lang, 0, isMax: true),
                null, maxActive ? AureaModalButtonStyle.HeroButton : AureaModalButtonStyle.Pill,
                maxActive ? GoldBright : TextLight,
                () => { _exchangeBatchIsMax = true; OpenPrismaticExchangeModal(); },
                height: 36f, minWidth: 78f, selected: maxActive ? 1f : 0f, fontSize: 12f));

            var histLabel = new UITK.Label(AureaNexoLocalizationCatalog.GetExchangeHistoryLabel(lang)) { pickingMode = UITK.PickingMode.Ignore };
            histLabel.style.marginLeft = 14;
            histLabel.style.fontSize = 11.5f;
            histLabel.style.color = CyanAccent;
            histLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            histLabel.style.whiteSpace = UITK.WhiteSpace.Normal;
            batchBar.Add(histLabel);
            _serviceModalContent.Add(batchBar);

            int cosmicHourSeed = AureaNexoHubRules.ComputeRollingCosmicHourSeed(DateTime.UtcNow);
            _exchangeOpenedHourSeed = cosmicHourSeed;
            var quotes = AureaNexoHubRules.BuildExchangeQuotes(_session?.Galaxy, cosmicHourSeed);
            string buyIconPath = ResolveIconWithFallback(IconAureaShopBuy, CosmicTheme.IconSovereignCoin3D);
            string sellIconPath = ResolveIconWithFallback(IconAureaShopSell, IconAureaExchange);

            for (int i = 0; i < quotes.Count; i++)
            {
                var q = quotes[i];
                int owned = _session?.Inventory != null ? _session.Inventory.GetCount(q.ItemId) : 0;
                string itemName = AureaNexoLocalizationCatalog.GetExchangeCommodityName(q.ItemId, lang);

                var buyTrade = _exchangeBatchIsMax
                    ? AureaNexoHubRules.CalculateMaxBatchBuy(q, gold)
                    : AureaNexoHubRules.CalculateBatchBuy(q, _exchangeBatchSize, gold);
                var sellTrade = _exchangeBatchIsMax
                    ? AureaNexoHubRules.CalculateMaxBatchSell(q, owned)
                    : AureaNexoHubRules.CalculateBatchSell(q, _exchangeBatchSize, owned);

                int bagFitCap = _session?.Inventory != null
                    ? EstimateMaxFitQuantity(_session.Inventory, q.ItemId, Math.Max(0, buyTrade.Quantity))
                    : 0;
                int buyQtyDisplay = _exchangeBatchIsMax ? bagFitCap : Math.Max(0, buyTrade.Quantity);
                int buyTotalDisplay = (int)Math.Min((long)int.MaxValue, (long)buyQtyDisplay * (long)Math.Max(0, q.BuyPriceSob));
                bool buyAllowed = buyTrade.Allowed && buyQtyDisplay > 0 && bagFitCap > 0;

                var card = CreateOrnateCard(marginBottom: 10f);
                card.AddToClassList("anx-svc-ex-row");
                card.style.flexDirection = UITK.FlexDirection.Row;
                card.style.flexWrap = UITK.Wrap.Wrap;
                card.style.alignItems = UITK.Align.Center;
                card.style.justifyContent = UITK.Justify.SpaceBetween;

                var iconWell = new UITK.VisualElement { name = "aurea_exch_icon_well", pickingMode = UITK.PickingMode.Ignore };
                iconWell.style.width = 48;
                iconWell.style.height = 48;
                iconWell.style.flexShrink = 0;
                iconWell.style.marginRight = 12;
                iconWell.style.alignItems = UITK.Align.Center;
                iconWell.style.justifyContent = UITK.Justify.Center;
                iconWell.style.backgroundColor = new Color(0.03f, 0.03f, 0.03f, 0.96f);
                iconWell.style.borderTopLeftRadius = iconWell.style.borderTopRightRadius =
                    iconWell.style.borderBottomLeftRadius = iconWell.style.borderBottomRightRadius = 7;
                iconWell.style.borderTopWidth = iconWell.style.borderBottomWidth =
                    iconWell.style.borderLeftWidth = iconWell.style.borderRightWidth = 1f;
                iconWell.style.borderTopColor = iconWell.style.borderBottomColor =
                    iconWell.style.borderLeftColor = iconWell.style.borderRightColor = new Color(0.84f, 0.70f, 0.36f, 0.42f);
                var exchItemTex = Resources.Load<Texture2D>($"Textures/UI/Items/{q.ItemId}");
                if (exchItemTex != null)
                {
                    var exchIc = new UITK.VisualElement { name = "aurea_exch_item_icon", pickingMode = UITK.PickingMode.Ignore };
                    exchIc.style.width = 38;
                    exchIc.style.height = 38;
                    exchIc.style.backgroundImage = new UITK.StyleBackground(exchItemTex);
                    exchIc.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                    iconWell.Add(exchIc);
                }
                else
                {
                    var fallbackExchIc = CosmicUi.CreateInlineImageIcon(IconAureaExchange, 28f, "aurea_exch_item_icon");
                    if (fallbackExchIc != null) iconWell.Add(fallbackExchIc);
                }
                card.Add(iconWell);

                var leftCol = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                leftCol.AddToClassList("anx-svc-ex-left");
                leftCol.style.flexGrow = 1;
                leftCol.style.flexShrink = 1;
                leftCol.style.minWidth = 220;
                leftCol.style.marginRight = 10;

                var nameRow = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                nameRow.style.flexDirection = UITK.FlexDirection.Row;
                nameRow.style.flexWrap = UITK.Wrap.Wrap;
                nameRow.style.alignItems = UITK.Align.Center;

                var nameLbl = new UITK.Label(itemName) { pickingMode = UITK.PickingMode.Ignore };
                nameLbl.style.fontSize = 14f;
                nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                nameLbl.style.color = TextLight;
                nameLbl.style.marginRight = 8;
                nameLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                nameRow.Add(nameLbl);

                string trendStr = q.TrendPercent >= 0f ? $"+{q.TrendPercent:0.#}%" : $"{q.TrendPercent:0.#}%";
                var trendLbl = new UITK.Label(trendStr) { pickingMode = UITK.PickingMode.Ignore };
                trendLbl.style.fontSize = 12f;
                trendLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                trendLbl.style.color = q.TrendPercent >= 0f ? EmeraldAccent : CrimsonAccent;
                nameRow.Add(trendLbl);
                leftCol.Add(nameRow);

                var originLbl = new UITK.Label(q.BestOriginPlanet ?? "") { pickingMode = UITK.PickingMode.Ignore };
                originLbl.style.fontSize = 10.5f;
                originLbl.style.color = GoldAccent;
                originLbl.style.marginTop = 1;
                originLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                leftCol.Add(originLbl);

                string cleanMeta = StripExchangeRowPrefix(
                    AureaNexoLocalizationCatalog.GetExchangeRowText(lang, itemName, q.BestOriginPlanet, q.TrendPercent, owned, q.BuyPriceSob, q.SellPriceSob));
                var metaLbl = new UITK.Label(cleanMeta) { pickingMode = UITK.PickingMode.Ignore };
                metaLbl.style.fontSize = 10.5f;
                metaLbl.style.color = TextMuted;
                metaLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                metaLbl.style.marginTop = 2;
                leftCol.Add(metaLbl);
                card.Add(leftCol);

                // Sparkline 24h via Painter2D
                var sparkCol = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                sparkCol.AddToClassList("anx-svc-ex-spark");
                sparkCol.style.flexDirection = UITK.FlexDirection.Column;
                sparkCol.style.alignItems = UITK.Align.Stretch;
                sparkCol.style.justifyContent = UITK.Justify.FlexStart;
                sparkCol.style.height = UITK.StyleKeyword.Auto;
                sparkCol.style.minHeight = 76;
                sparkCol.style.flexGrow = 1;
                sparkCol.style.minWidth = 170;
                sparkCol.style.marginRight = 12;
                sparkCol.Add(new AureaExchangeSparklineElement(q.PriceHistorySob, q.HistoryMinSob, q.HistoryMaxSob, q.TrendPercent >= 0f));

                var rangeRow = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                rangeRow.style.flexDirection = UITK.FlexDirection.Row;
                rangeRow.style.justifyContent = UITK.Justify.SpaceBetween;
                rangeRow.style.marginTop = 4;
                rangeRow.style.flexShrink = 0;
                var minLbl = new UITK.Label($"Min {q.HistoryMinSob} SOB") { pickingMode = UITK.PickingMode.Ignore };
                minLbl.style.fontSize = 10f; minLbl.style.color = TextMuted;
                var maxLbl = new UITK.Label($"Max {q.HistoryMaxSob} SOB") { pickingMode = UITK.PickingMode.Ignore };
                maxLbl.style.fontSize = 10f; maxLbl.style.color = TextMuted;
                rangeRow.Add(minLbl);
                rangeRow.Add(maxLbl);
                sparkCol.Add(rangeRow);
                card.Add(sparkCol);

                var actCol = new UITK.VisualElement();
                actCol.AddToClassList("anx-svc-ex-actions");
                actCol.style.flexDirection = UITK.FlexDirection.Column;
                actCol.style.flexShrink = 0;
                actCol.style.minWidth = 280;
                actCol.style.maxWidth = UITK.Length.Percent(100f);

                var capturedQuote = q;
                int sellQtyDisplay = Math.Max(0, sellTrade.Quantity);
                bool buyIsMax = _exchangeBatchIsMax;
                bool sellIsMax = _exchangeBatchIsMax;
                int reqBatch = _exchangeBatchSize;

                string buyBtnText = buyQtyDisplay > 0 && bagFitCap > 0
                    ? AureaNexoLocalizationCatalog.GetExchangeBuyButton(lang, itemName, buyQtyDisplay, buyTotalDisplay)
                    : LocalizationCatalog.T("Saldo ou espaço insuficiente", "Insufficient SOB or bag space", lang);

                actCol.Add(CreateOrnateActionButton(
                    buyBtnText,
                    buyIconPath,
                    AureaModalButtonStyle.Button,
                    GoldBright,
                    () => ExecutePrismaticTrade(capturedQuote, buy: true, buyIsMax ? -1 : reqBatch),
                    height: 36f, enabled: buyAllowed, fontSize: 11f));

                actCol.Add(CreateOrnateActionButton(
                    sellQtyDisplay > 0
                        ? AureaNexoLocalizationCatalog.GetExchangeSellButton(lang, itemName, sellQtyDisplay, sellTrade.TotalSob, owned)
                        : AureaNexoLocalizationCatalog.GetExchangeSellButton(lang, itemName, 0, 0, owned),
                    sellIconPath,
                    AureaModalButtonStyle.Button,
                    EmeraldAccent,
                    () => ExecutePrismaticTrade(capturedQuote, buy: false, sellIsMax ? -1 : reqBatch),
                    height: 36f, enabled: sellTrade.Allowed, fontSize: 11f));
                card.Add(actCol);
                _serviceModalContent.Add(card);
            }

            var openGlobalMarketBtn = CreateOrnateActionButton(
                LocalizationCatalog.T("ABRIR MERCADO GLOBAL", "OPEN GLOBAL MARKET", lang),
                ResolveIconWithFallback("Textures/UI/Market/icon_market_stall", IconAureaExchange),
                AureaModalButtonStyle.HeroButton, GoldBright, OpenGlobalMarketFromExchange, 36f);
            openGlobalMarketBtn.name = "aurea_open_global_market_btn";
            _serviceModalFooter.Add(openGlobalMarketBtn);
            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetExchangeOpenEmporiumButton(lang), IconAureaExchange,
                AureaModalButtonStyle.Button, TextLight, OpenGrandEmporiumShopModal, 36f));
            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetExchangeRefreshButton(lang), IconAureaRefresh,
                AureaModalButtonStyle.Button, CyanAccent, () =>
                {
                    OpenPrismaticExchangeModal();
                    ShowToast(AureaNexoLocalizationCatalog.GetExchangeRefreshButton(CityLanguage));
                }, 36f));
            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetExchangeLaunchDocksButton(lang), IconAureaDocks,
                AureaModalButtonStyle.HeroButton, GoldBright, LaunchToCosmicSpaceFlight, 36f));

            ShowPreparedServiceModal();
        }

        private void OpenGlobalMarketFromExchange()
        {
            CloseServiceModal();
            var suite = FindFirstObjectByType<ExclusiveUISuiteController>();
            if (suite != null && suite.GlobalMarket != null)
            {
                suite.OpenGlobalMarket(MarketCategory.All, 0);
                return;
            }

            var existing = FindFirstObjectByType<GlobalMarketPanel>();
            if (existing != null)
            {
                existing.SetSession(_session);
                existing.OpenMarket(MarketCategory.All, 0);
                return;
            }

            var theme = EnsureUiTheme();
            if (theme != null)
            {
                var panel = gameObject.AddComponent<GlobalMarketPanel>();
                panel.Initialize(theme, _session);
                panel.OpenMarket(MarketCategory.All, 0);
            }
        }

        private static string GetInventoryRejectToast(InventoryRejectReason reason, GameLanguage lang, bool chargedAny = false)
        {
            switch (reason)
            {
                case InventoryRejectReason.WeightExceeded:
                    return chargedAny
                        ? LocalizationCatalog.T(
                            "Compra parcial: limite de peso atingido no inventário.",
                            "Partial purchase: inventory weight limit reached.",
                            lang)
                        : LocalizationCatalog.T(
                            "Limite de peso atingido no inventário. Nenhum SOB foi cobrado.",
                            "Inventory weight limit reached. No SOB was charged.",
                            lang);
                case InventoryRejectReason.InvalidItem:
                    return chargedAny
                        ? LocalizationCatalog.T(
                            "Compra parcial: item inválido ou indisponível no catálogo.",
                            "Partial purchase: invalid or unavailable catalog item.",
                            lang)
                        : LocalizationCatalog.T(
                            "Item inválido ou indisponível no catálogo. Nenhum SOB foi cobrado.",
                            "Invalid or unavailable catalog item. No SOB was charged.",
                            lang);
                case InventoryRejectReason.GridFull:
                default:
                    return AureaNexoLocalizationCatalog.GetCommonInventoryFullToast(lang);
            }
        }

        private void ExecutePrismaticTrade(AureaNexoExchangeQuote quote, bool buy, int requestedQty)
        {
            if (quote == null || _session?.Inventory == null) return;
            GameLanguage lang = CityLanguage;
            // Re-cota na hora cosmica rolante atual para impedir execucao com cotacao expirada.
            int liveSeed = AureaNexoHubRules.ComputeRollingCosmicHourSeed(DateTime.UtcNow);
            var liveQuotes = AureaNexoHubRules.BuildExchangeQuotes(_session?.Galaxy, liveSeed);
            var activeQuote = quote;
            for (int i = 0; i < liveQuotes.Count; i++)
            {
                if (liveQuotes[i] != null && string.Equals(liveQuotes[i].ItemId, quote.ItemId, StringComparison.OrdinalIgnoreCase))
                {
                    activeQuote = liveQuotes[i];
                    break;
                }
            }
            string itemName = AureaNexoLocalizationCatalog.GetExchangeCommodityName(activeQuote.ItemId, lang);

            if (buy)
            {
                var trade = requestedQty <= 0
                    ? AureaNexoHubRules.CalculateMaxBatchBuy(activeQuote, _session.Inventory.Gold)
                    : AureaNexoHubRules.CalculateBatchBuy(activeQuote, requestedQty, _session.Inventory.Gold);
                if (trade.Quantity <= 0)
                {
                    ShowToast(trade.FailReasonKey == "insufficient_sob"
                        ? AureaNexoLocalizationCatalog.GetExchangeToastInsufficientSob(lang, itemName, activeQuote.BuyPriceSob)
                        : AureaNexoLocalizationCatalog.GetExchangeToastQtyZero(lang));
                    return;
                }
                if (!trade.Allowed)
                {
                    ShowToast(AureaNexoLocalizationCatalog.GetExchangeToastInsufficientSob(lang, itemName, trade.TotalSob));
                    return;
                }
                int maxFit = EstimateMaxFitQuantity(_session.Inventory, activeQuote.ItemId, trade.Quantity);
                if (maxFit <= 0)
                {
                    var def = ItemCatalog.Get(activeQuote.ItemId);
                    InventoryRejectReason reason = def == null
                        ? InventoryRejectReason.InvalidItem
                        : (!_session.Inventory.InfiniteBackpack && def.Weight > 0f
                           && (double)_session.Inventory.CurrentWeight + def.Weight > (double)_session.Inventory.MaxWeight + 0.0001d
                            ? InventoryRejectReason.WeightExceeded
                            : InventoryRejectReason.GridFull);
                    ShowToast(GetInventoryRejectToast(reason, lang));
                    return;
                }
                int bought = 0;
                InventoryRejectReason lastRejectReason = InventoryRejectReason.None;
                if (_session.Inventory.TryAddItemWithReason(activeQuote.ItemId, maxFit, out lastRejectReason))
                {
                    bought = maxFit;
                }
                else
                {
                    for (int k = 0; k < maxFit; k++)
                    {
                        if (!_session.Inventory.TryAddItemWithReason(activeQuote.ItemId, 1, out InventoryRejectReason stepReason))
                        {
                            lastRejectReason = stepReason;
                            break;
                        }
                        bought++;
                    }
                }
                if (bought <= 0)
                {
                    ShowToast(GetInventoryRejectToast(lastRejectReason, lang));
                    return;
                }
                long paidLong = (long)bought * (long)Math.Max(0, activeQuote.BuyPriceSob);
                int paid = (int)Math.Min((long)int.MaxValue, paidLong);
                _session.Inventory.Gold = (int)Math.Max(0L, (long)_session.Inventory.Gold - paidLong);
                string boughtToast = AureaNexoLocalizationCatalog.GetExchangeToastBought(lang, bought, itemName, paid);
                if (bought < trade.Quantity && lastRejectReason != InventoryRejectReason.None)
                    boughtToast += " " + GetInventoryRejectToast(lastRejectReason, lang, chargedAny: true);
                ShowToast(boughtToast);
            }
            else
            {
                int owned = _session.Inventory.GetCount(activeQuote.ItemId);
                var trade = requestedQty <= 0
                    ? AureaNexoHubRules.CalculateMaxBatchSell(activeQuote, owned)
                    : AureaNexoHubRules.CalculateBatchSell(activeQuote, requestedQty, owned);
                if (trade.Quantity <= 0 || !trade.Allowed)
                {
                    ShowToast(AureaNexoLocalizationCatalog.GetExchangeToastMissingItem(lang, itemName));
                    return;
                }
                if (!_session.Inventory.RemoveItem(activeQuote.ItemId, trade.Quantity))
                {
                    ShowToast(AureaNexoLocalizationCatalog.GetExchangeToastMissingItem(lang, itemName));
                    return;
                }
                _session.Inventory.Gold = (int)Math.Min((long)int.MaxValue, (long)_session.Inventory.Gold + Math.Max(0, trade.TotalSob));
                ShowToast(AureaNexoLocalizationCatalog.GetExchangeToastSold(lang, trade.Quantity, itemName, trade.TotalSob));
            }
            _session.NotifyStateChanged();
            _session.TryAutoPersistActiveCampaignSlot();
            if (!IsUnifiedHudStateSyncActive())
            {
                _unifiedCompactHud?.Refresh(_session);
                OpenPrismaticExchangeModal();
            }
        }

        // ==================== 3. BANCO QUANTICO (GRADE 2x2 LIMPA) ====================
        private void OpenQuantumBankModal()
        {
            GameLanguage lang = CityLanguage;
            var rates = AureaNexoHubRules.BuildQuantumBankRates();
            int gold = _session?.Inventory != null ? _session.Inventory.Gold : 0;
            int metals = _session?.ResourceMine != null ? _session.ResourceMine.Metals : 0;
            int minerals = _session?.ResourceMine != null ? _session.ResourceMine.Minerals : 0;
            int organic = _session?.ResourceMine != null ? _session.ResourceMine.OrganicMatter : 0;
            int dust = _session != null ? _session.CrystalDust : 0;

            if (!BeginServiceModal(
                    ActiveServiceModalKind.QuantumBank,
                    AureaNexoLocalizationCatalog.GetBankModalTitle(lang),
                    AureaNexoLocalizationCatalog.GetBankSubtitle(lang),
                    IconAureaBank))
                return;

            AddHeaderBalancePill(CosmicTheme.IconSovereignCoin3D, $"{gold:N0} SOB", GoldBright);
            AddHeaderBalancePill(CosmicTheme.IconCrystalDust, $"{dust:N0}", CyanAccent);
            AddHeaderBalancePill(CosmicTheme.IconMetals, $"{metals:N0}", TextLight);
            AddHeaderBalancePill(CosmicTheme.IconMinerals, $"{minerals:N0}", TextLight);
            AddHeaderBalancePill(CosmicTheme.IconOrganic, $"{organic:N0}", EmeraldAccent);

            string bankBuyIcon = ResolveIconWithFallback(IconAureaShopBuy, CosmicTheme.IconSovereignCoin3D);
            string bankSellIcon = ResolveIconWithFallback(IconAureaShopSell, CosmicTheme.IconSovereignCoin3D);

            var grid = new UITK.VisualElement();
            grid.AddToClassList("anx-svc-bank-grid");
            grid.style.flexDirection = UITK.FlexDirection.Row;
            grid.style.flexWrap = UITK.Wrap.Wrap;
            grid.style.alignItems = UITK.Align.Stretch;

            for (int i = 0; i < rates.Count; i++)
            {
                var r = rates[i];
                string resName = AureaNexoLocalizationCatalog.GetBankResourceName(r.Resource, lang);
                int ownedRes = GetBankResourceAmount(r.Resource);
                string resIcon = r.Resource == AureaNexoBankResourceKind.Metals ? CosmicTheme.IconMetals
                    : r.Resource == AureaNexoBankResourceKind.Minerals ? CosmicTheme.IconMinerals
                    : r.Resource == AureaNexoBankResourceKind.OrganicMatter ? CosmicTheme.IconOrganic
                    : CosmicTheme.IconCrystalDust;

                var card = CreateOrnateCard(marginBottom: 10f);
                card.AddToClassList("anx-svc-bank-card");
                card.style.width = UITK.Length.Percent(48.5f);
                card.style.minWidth = 280;
                card.style.flexGrow = 1;
                card.style.marginLeft = 4;
                card.style.marginRight = 4;
                card.style.justifyContent = UITK.Justify.SpaceBetween;

                var topRow = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                topRow.style.flexDirection = UITK.FlexDirection.Row;
                topRow.style.alignItems = UITK.Align.Center;
                topRow.style.marginBottom = 10;

                var medallion = CreateMedallionIcon(resIcon, IconAureaBank, ringSize: 54f, iconSize: 32f, iconName: "aurea_bank_icon");
                medallion.style.marginRight = 12;
                topRow.Add(medallion);

                var infoCol = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                infoCol.style.flexGrow = 1;
                infoCol.style.flexShrink = 1;
                infoCol.style.minWidth = 0;
                var titleLbl = new UITK.Label($"{resName}  ({ownedRes:N0})") { pickingMode = UITK.PickingMode.Ignore };
                titleLbl.style.fontSize = 14.5f;
                titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                titleLbl.style.color = TextLight;
                titleLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                string cleanRow = StripLeadingBulletAndName(
                    AureaNexoLocalizationCatalog.GetBankRowText(lang, resName, r.BundleAmount, r.SellToBankSob, r.BuyFromBankSob),
                    resName);
                var rowLbl = new UITK.Label(cleanRow) { pickingMode = UITK.PickingMode.Ignore };
                rowLbl.style.fontSize = 11.5f;
                rowLbl.style.color = TextMuted;
                rowLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                rowLbl.style.marginTop = 2;
                infoCol.Add(titleLbl);
                infoCol.Add(rowLbl);
                bool storageAvailable = r.Resource == AureaNexoBankResourceKind.CrystalDust || _session?.ResourceMine != null;
                if (!storageAvailable)
                {
                    var warnLbl = new UITK.Label(LocalizationCatalog.T(
                        "Armazém de recursos indisponível no momento.",
                        "Resource storage is currently unavailable.",
                        lang))
                    { pickingMode = UITK.PickingMode.Ignore };
                    warnLbl.style.fontSize = 10.5f;
                    warnLbl.style.color = new Color(1.00f, 0.72f, 0.42f, 1f);
                    warnLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                    infoCol.Add(warnLbl);
                }
                topRow.Add(infoCol);
                card.Add(topRow);

                var captured = r;
                var btnRow = new UITK.VisualElement();
                btnRow.style.flexDirection = UITK.FlexDirection.Row;
                btnRow.style.flexWrap = UITK.Wrap.Wrap;
                btnRow.style.alignItems = UITK.Align.Center;
                btnRow.style.justifyContent = UITK.Justify.FlexStart;
                btnRow.style.maxWidth = UITK.Length.Percent(100);

                var sellBtn = CreateOrnateActionButton(
                    AureaNexoLocalizationCatalog.GetBankSellButton(lang, r.BundleAmount, resName, r.SellToBankSob),
                    bankSellIcon, AureaModalButtonStyle.Button, EmeraldAccent,
                    () => ExecuteBankExchange(captured, sellToBank: true),
                    height: 36f, enabled: ownedRes >= r.BundleAmount, fontSize: 11f);
                sellBtn.style.flexGrow = 1;
                sellBtn.style.maxWidth = UITK.Length.Percent(100);
                btnRow.Add(sellBtn);

                var buyBtn = CreateOrnateActionButton(
                    AureaNexoLocalizationCatalog.GetBankBuyButton(lang, r.BundleAmount, resName, r.BuyFromBankSob),
                    bankBuyIcon, AureaModalButtonStyle.Button, GoldBright,
                    () => ExecuteBankExchange(captured, sellToBank: false),
                    height: 36f, enabled: storageAvailable && gold >= r.BuyFromBankSob, fontSize: 11f);
                buyBtn.style.flexGrow = 1;
                buyBtn.style.maxWidth = UITK.Length.Percent(100);
                btnRow.Add(buyBtn);

                card.Add(btnRow);
                grid.Add(card);
            }
            _serviceModalContent.Add(grid);

            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetBankOpenCheckpointButton(lang), IconAureaBank,
                AureaModalButtonStyle.HeroButton, GoldBright, OpenCheckpointVaultModal, 36f));

            ShowPreparedServiceModal();
        }

        private void ExecuteBankExchange(AureaNexoBankExchangeRate rate, bool sellToBank)
        {
            if (_session == null || _session.Inventory == null) return;
            GameLanguage lang = CityLanguage;
            string resName = AureaNexoLocalizationCatalog.GetBankResourceName(rate.Resource, lang);
            int qty = rate.BundleAmount;
            if (sellToBank)
            {
                if (!TryAdjustBankResource(rate.Resource, -qty))
                {
                    ShowToast(AureaNexoLocalizationCatalog.GetBankToastInsufficientResource(lang, qty, resName));
                    return;
                }
                _session.Inventory.Gold = (int)Math.Min((long)int.MaxValue, (long)_session.Inventory.Gold + Math.Max(0, rate.SellToBankSob));
                ShowToast(AureaNexoLocalizationCatalog.GetBankToastSold(lang, qty, resName, rate.SellToBankSob));
            }
            else
            {
                if (_session.Inventory.Gold < rate.BuyFromBankSob)
                {
                    ShowToast(AureaNexoLocalizationCatalog.GetBankToastInsufficientSob(lang, rate.BuyFromBankSob));
                    return;
                }
                if (!TryAdjustBankResource(rate.Resource, qty))
                {
                    ShowToast(LocalizationCatalog.T(
                        $"Armazém de recursos indisponível para receber +{qty} {resName}. Nenhum SOB foi cobrado.",
                        $"Resource storage unavailable to receive +{qty} {resName}. No SOB was charged.",
                        lang));
                    return;
                }
                _session.Inventory.Gold -= rate.BuyFromBankSob;
                ShowToast(AureaNexoLocalizationCatalog.GetBankToastBought(lang, qty, resName, rate.BuyFromBankSob));
            }
            _session.NotifyStateChanged();
            _session.TryAutoPersistActiveCampaignSlot();
            if (!IsUnifiedHudStateSyncActive())
            {
                _unifiedCompactHud?.Refresh(_session);
                OpenQuantumBankModal();
            }
        }

        private bool TryAdjustBankResource(AureaNexoBankResourceKind kind, int delta)
        {
            if (_session == null) return false;
            switch (kind)
            {
                case AureaNexoBankResourceKind.Metals:
                    if (_session.ResourceMine == null) return false;
                    long nextMetals = (long)_session.ResourceMine.Metals + delta;
                    if (nextMetals < 0L || nextMetals > int.MaxValue) return false;
                    _session.ResourceMine.Metals = (int)nextMetals;
                    return true;
                case AureaNexoBankResourceKind.Minerals:
                    if (_session.ResourceMine == null) return false;
                    long nextMinerals = (long)_session.ResourceMine.Minerals + delta;
                    if (nextMinerals < 0L || nextMinerals > int.MaxValue) return false;
                    _session.ResourceMine.Minerals = (int)nextMinerals;
                    return true;
                case AureaNexoBankResourceKind.OrganicMatter:
                    if (_session.ResourceMine == null) return false;
                    long nextOrganic = (long)_session.ResourceMine.OrganicMatter + delta;
                    if (nextOrganic < 0L || nextOrganic > int.MaxValue) return false;
                    _session.ResourceMine.OrganicMatter = (int)nextOrganic;
                    return true;
                case AureaNexoBankResourceKind.CrystalDust:
                    long nextDust = (long)_session.CrystalDust + delta;
                    if (nextDust < 0L || nextDust > int.MaxValue) return false;
                    _session.CrystalDust = (int)nextDust;
                    return true;
                default:
                    return false;
            }
        }

        // ==================== 4. BOTICA COSMICA (3 COLUNAS AAA VIA UNIVERSALNPCSHOPVIEW) ====================
        private void OpenCosmicApothecaryModal()
        {
            CloseAllOverlayModals();
            if (_session == null) return;
            var shop = _session.GetOrCreateCustomNpcShop(
                AureaNexoShopCatalog.ApothecaryShopId,
                AureaNexoShopCatalog.CreateApothecaryShop);
            if (shop == null) return;
            AureaNexoShopCatalog.SyncApothecaryStock(shop);
            EnsureAureaShopPanel().Open(
                _session,
                onClosed: () =>
                {
                    if (!_isTearingDown)
                    {
                        _session?.TryAutoPersistActiveCampaignSlot();
                        _unifiedCompactHud?.Refresh(_session);
                        _questTracker?.Refresh(_session);
                    }
                },
                themeOverride: UniversalShopThemeSpec.CreateAureaCosmicApothecary(CityLanguage),
                shopOverride: shop);
        }

        // ==================== 5. TAVERNA & TERMAS IMPERIAIS (3 CARDS ORNAMENTADOS LADO A LADO) ====================
        private void OpenImperialTavernModal()
        {
            GameLanguage lang = CityLanguage;
            int livingMembers = CountLivingSquadMembers(_session?.PlayerSquad);
            if (!BeginServiceModal(
                    ActiveServiceModalKind.ImperialTavern,
                    AureaNexoLocalizationCatalog.GetTavernModalTitle(lang),
                    AureaNexoLocalizationCatalog.GetTavernSubtitle(lang),
                    IconAureaTavern))
                return;

            AddHeaderBalancePill(IconAureaCheck, $"{livingMembers}", EmeraldAccent);

            var introCard = CreateOrnateCard(marginBottom: 12f);
            introCard.AddToClassList("anx-svc-hero-card");
            var bodyLbl = new UITK.Label(AureaNexoLocalizationCatalog.GetTavernBody(lang, livingMembers)) { pickingMode = UITK.PickingMode.Ignore };
            bodyLbl.style.fontSize = 13f;
            bodyLbl.style.color = TextLight;
            bodyLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
            introCard.Add(bodyLbl);
            _serviceModalContent.Add(introCard);

            var actions = new (string Title, string Desc, string IconPath, string FallbackIcon, bool Primary, Action OnClick)[]
            {
                (
                    AureaNexoLocalizationCatalog.GetTavernOpenKitchenButton(lang),
                    AureaNexoLocalizationCatalog.GetTavernKitchenCardDesc(lang),
                    IconAureaKitchenEmblem,
                    IconAureaTavern,
                    false,
                    OpenKitchenCookingModal
                ),
                (
                    AureaNexoLocalizationCatalog.GetTavernRestButton(lang),
                    AureaNexoLocalizationCatalog.GetTavernTermasCardDesc(lang),
                    IconAureaTermas,
                    IconAureaCheck,
                    true,
                    RestSquadAtImperialTavern
                ),
                (
                    AureaNexoLocalizationCatalog.GetTavernGoApothecaryButton(lang),
                    AureaNexoLocalizationCatalog.GetTavernApothecaryCardDesc(lang),
                    IconAureaApothecary,
                    IconAureaApothecary,
                    false,
                    OpenCosmicApothecaryModal
                )
            };

            var grid = new UITK.VisualElement();
            grid.AddToClassList("anx-svc-action-grid");
            grid.style.flexDirection = UITK.FlexDirection.Row;
            grid.style.flexWrap = UITK.Wrap.Wrap;
            grid.style.alignItems = UITK.Align.Stretch;

            for (int i = 0; i < actions.Length; i++)
            {
                var act = actions[i];
                var card = CreateOrnateCard(marginBottom: 8f, selected: act.Primary ? 0.72f : 0f);
                card.AddToClassList("anx-svc-action-card");
                if (act.Primary) card.AddToClassList("anx-svc-card--gold");
                card.style.width = UITK.Length.Percent(32f);
                card.style.minWidth = 240;
                card.style.minHeight = 238;
                card.style.flexGrow = 1;
                card.style.marginLeft = 4;
                card.style.marginRight = 4;
                card.style.paddingLeft = 14;
                card.style.paddingRight = 14;
                card.style.paddingTop = 18;
                card.style.paddingBottom = 16;
                card.style.justifyContent = UITK.Justify.SpaceBetween;
                card.style.alignItems = UITK.Align.Center;

                var topStack = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                topStack.style.alignItems = UITK.Align.Center;
                topStack.style.width = UITK.Length.Percent(100f);

                var medallion = CreateMedallionIcon(act.IconPath, act.FallbackIcon, ringSize: 72f, iconSize: 44f, iconName: $"aurea_tavern_card_ic_{i}", actionRingClass: true);
                medallion.style.marginBottom = 12;
                topStack.Add(medallion);

                var tLbl = new UITK.Label(act.Title) { pickingMode = UITK.PickingMode.Ignore };
                tLbl.AddToClassList("anx-svc-action-title");
                tLbl.style.fontSize = 14f;
                tLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                tLbl.style.color = act.Primary ? GoldBright : TextLight;
                tLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                tLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                tLbl.style.marginBottom = 8;
                topStack.Add(tLbl);

                var dLbl = new UITK.Label(act.Desc) { pickingMode = UITK.PickingMode.Ignore };
                dLbl.AddToClassList("anx-svc-action-desc");
                dLbl.style.fontSize = 12f;
                dLbl.style.color = TextMuted;
                dLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                dLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                dLbl.style.marginBottom = 14;
                topStack.Add(dLbl);
                card.Add(topStack);

                string resolvedCtaIcon = ResolveIconWithFallback(act.IconPath, act.FallbackIcon);
                var cta = CreateBannerCtaButton(act.Title, resolvedCtaIcon, act.OnClick, primary: act.Primary, enabled: true, minHeight: 42f, fontSize: 11f);
                cta.style.width = UITK.Length.Percent(100f);
                card.Add(cta);
                grid.Add(card);
            }
            _serviceModalContent.Add(grid);

            ShowPreparedServiceModal();
        }

        private void RestSquadAtImperialTavern()
        {
            int deadSkipped = 0;
            // Fecha o modal ANTES de NotifyStateChanged() para evitar reconstrucao fantasma da Taverna.
            CloseServiceModal();
            if (_session != null)
            {
                deadSkipped += CountPermanentlyDeadMembers(_session.PlayerSquad);
                deadSkipped += CountPermanentlyDeadMembers(_session.ReserveSquad);
                RecoverSquadAtTavern(_session.PlayerSquad);
                RecoverSquadAtTavern(_session.ReserveSquad);
                _session.NotifyStateChanged();
                _session.TryAutoPersistActiveCampaignSlot();
            }
            _unifiedCompactHud?.Refresh(_session);
            GameLanguage lang = CityLanguage;
            string toast = AureaNexoLocalizationCatalog.GetTavernRestedToast(lang);
            if (deadSkipped > 0)
                toast += " " + AureaNexoLocalizationCatalog.GetTavernRestSkippedDeadNote(lang, deadSkipped);
            ShowToast(toast, deadSkipped > 0 ? 5.0f : 4.2f);
        }

        private static void RecoverSquadAtTavern(List<CombatUnitState> squad)
        {
            if (squad == null || squad.Count == 0) return;
            ConsumableAndFoodRules.ApplySleepRecovery(squad, "aurea_nexo", out _, out _);
            for (int i = 0; i < squad.Count; i++)
            {
                var u = squad[i];
                if (u == null || u.IsPermanentlyDead) continue;
                if (u.DiedFromStarvationOrDehydration)
                    u.DiedFromStarvationOrDehydration = false;
                if (u.Hunger < SurvivalNeedsSystem.PostRewindSafeMinimum)
                    u.Hunger = SurvivalNeedsSystem.PostRewindSafeMinimum;
                if (u.Thirst < SurvivalNeedsSystem.PostRewindSafeMinimum)
                    u.Thirst = SurvivalNeedsSystem.PostRewindSafeMinimum;
            }
        }

        // ==================== 6. CAMARA DOS CONTRATOS (VALIDACAO REAL + COOLDOWN DE RENOVACAO) ====================
        private void OpenContractsModal()
        {
            SyncContractsFromSession();
            GameLanguage lang = CityLanguage;
            int leaderLv = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                ? _session.PlayerSquad[0].Level
                : 1;

            if (!BeginServiceModal(
                    ActiveServiceModalKind.ContractsBoard,
                    AureaNexoLocalizationCatalog.GetContractsModalTitle(lang),
                    AureaNexoLocalizationCatalog.GetContractsSubtitle(lang, leaderLv),
                    IconAureaContracts))
                return;

            // Barra de renovacao com timer ao vivo e limite diario
            var renewRow = new UITK.VisualElement();
            renewRow.style.flexDirection = UITK.FlexDirection.Row;
            renewRow.style.flexWrap = UITK.Wrap.Wrap;
            renewRow.style.alignItems = UITK.Align.Center;
            renewRow.style.justifyContent = UITK.Justify.SpaceBetween;
            renewRow.style.marginBottom = 10;

            _contractsRenewBtn = CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetContractRenewButton(lang),
                IconAureaRefresh,
                AureaModalButtonStyle.Button,
                CyanAccent,
                () =>
                {
                    long nowUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    bool renewed = TryRenewContractsBoard(nowUtc, out long rem, out bool cap);
                    if (renewed)
                    {
                        ShowToast(AureaNexoLocalizationCatalog.GetContractRenewedToast(CityLanguage));
                    }
                    else
                    {
                        ShowToast(cap
                            ? AureaNexoLocalizationCatalog.GetContractRenewCapReachedButton(CityLanguage, _boardRefreshState.RefreshesUsedToday, AureaNexoHubRules.ContractBoardRefreshDailyCap)
                            : AureaNexoLocalizationCatalog.GetContractRenewCooldownButton(CityLanguage, AureaNexoLocalizationCatalog.GetFormatCooldown(CityLanguage, rem)));
                    }
                    if (!renewed || !IsUnifiedHudStateSyncActive())
                        OpenContractsModal();
                },
                height: 36f,
                fontSize: 12f);
            UpdateContractsRenewButtonState();
            renewRow.Add(_contractsRenewBtn);
            _serviceModalContent.Add(renewRow);

            for (int i = 0; i < _contracts.Count; i++)
            {
                var c = _contracts[i];
                var validation = AureaNexoHubRules.EvaluateContractCompletion(c, BuildContractSnapshot(c));
                string title = AureaNexoLocalizationCatalog.GetContractTitle(c.ContractId, lang);
                string desc = AureaNexoLocalizationCatalog.GetContractDescription(c.ContractId, lang);
                string statusTag = AureaNexoLocalizationCatalog.GetContractStatusTag(lang, c.Completed, c.Accepted, c.MinLevel);
                string factionName = AureaNexoLocalizationCatalog.GetFactionName(c.IssuerFaction, lang);

                var card = CreateOrnateCard(marginBottom: 8f, selected: c.Completed ? 0.5f : (validation.CanComplete ? 0.9f : 0f));
                card.AddToClassList("anx-svc-ctr-card");
                if (c.Completed) card.AddToClassList("anx-svc-card--emerald");
                else if (validation.CanComplete) card.AddToClassList("anx-svc-card--gold");

                var headRow = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                headRow.AddToClassList("anx-svc-ctr-head");
                headRow.style.flexDirection = UITK.FlexDirection.Row;
                headRow.style.flexWrap = UITK.Wrap.Wrap;
                headRow.style.alignItems = UITK.Align.Center;
                headRow.style.justifyContent = UITK.Justify.SpaceBetween;

                var leftHead = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                leftHead.style.flexDirection = UITK.FlexDirection.Row;
                leftHead.style.alignItems = UITK.Align.Center;
                leftHead.style.flexGrow = 1;
                leftHead.style.flexShrink = 1;
                leftHead.style.minWidth = 0;
                leftHead.style.marginRight = 8;
                var stIcon = CosmicUi.CreateInlineImageIcon(
                    c.Completed || validation.CanComplete ? IconAureaCheck : (c.Accepted ? IconAureaClock : IconAureaLock),
                    18f, "aurea_ctr_icon");
                if (stIcon != null) { stIcon.style.marginRight = 8; stIcon.style.flexShrink = 0; leftHead.Add(stIcon); }
                var tLbl = new UITK.Label($"{statusTag} {title}") { pickingMode = UITK.PickingMode.Ignore };
                tLbl.style.fontSize = 14f;
                tLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                tLbl.style.color = c.Completed ? EmeraldAccent : (validation.CanComplete ? GoldBright : TextLight);
                tLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                tLbl.style.flexShrink = 1;
                tLbl.style.minWidth = 0;
                leftHead.Add(tLbl);
                headRow.Add(leftHead);

                string dustSuffix = c.RewardCrystalDust > 0
                    ? $" · +{c.RewardCrystalDust} {(lang == GameLanguage.BR ? "Pó" : "Dust")}"
                    : "";
                var rewLbl = new UITK.Label($"+{c.RewardSob} SOB{dustSuffix} · +{c.RewardXp} XP · {factionName}") { pickingMode = UITK.PickingMode.Ignore };
                rewLbl.style.fontSize = 11.5f;
                rewLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                rewLbl.style.color = GoldAccent;
                rewLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                rewLbl.style.flexShrink = 1;
                rewLbl.style.minWidth = 0;
                headRow.Add(rewLbl);
                card.Add(headRow);

                var dLbl = new UITK.Label(desc) { pickingMode = UITK.PickingMode.Ignore };
                dLbl.style.fontSize = 12f;
                dLbl.style.color = TextMuted;
                dLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                dLbl.style.marginTop = 4;
                card.Add(dLbl);

                // Lista detalhada de requisitos (com icone PNG real check/lock e quebra segura)
                if (!c.Completed)
                {
                    var reqList = BuildContractRequirementRows(c, lang);
                    if (reqList.Count > 0)
                    {
                        var reqBox = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                        reqBox.style.marginTop = 6;
                        reqBox.style.paddingLeft = 10;
                        reqBox.style.paddingRight = 10;
                        reqBox.style.paddingTop = 6;
                        reqBox.style.paddingBottom = 6;
                        reqBox.style.backgroundColor = new Color(0.025f, 0.025f, 0.025f, 0.88f);
                        reqBox.style.borderTopWidth = reqBox.style.borderBottomWidth =
                            reqBox.style.borderLeftWidth = reqBox.style.borderRightWidth = 1f;
                        reqBox.style.borderTopColor = reqBox.style.borderBottomColor =
                            reqBox.style.borderLeftColor = reqBox.style.borderRightColor = new Color(0.84f, 0.70f, 0.36f, 0.16f);
                        reqBox.style.borderTopLeftRadius = reqBox.style.borderTopRightRadius =
                            reqBox.style.borderBottomLeftRadius = reqBox.style.borderBottomRightRadius = 6;

                        if (!validation.CanComplete && c.Accepted)
                        {
                            var missHdr = new UITK.Label(AureaNexoLocalizationCatalog.GetContractRequirementsMissingHeader(lang)) { pickingMode = UITK.PickingMode.Ignore };
                            missHdr.style.fontSize = 10.5f;
                            missHdr.style.color = CrimsonAccent;
                            missHdr.style.unityFontStyleAndWeight = FontStyle.Bold;
                            missHdr.style.whiteSpace = UITK.WhiteSpace.Normal;
                            reqBox.Add(missHdr);
                        }

                        for (int r = 0; r < reqList.Count; r++)
                        {
                            var item = reqList[r];
                            var rr = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                            rr.AddToClassList("anx-svc-ctr-req-row");
                            rr.style.flexDirection = UITK.FlexDirection.Row;
                            rr.style.flexWrap = UITK.Wrap.NoWrap;
                            rr.style.alignItems = UITK.Align.Center;
                            rr.style.justifyContent = UITK.Justify.FlexStart;
                            rr.style.paddingTop = 2;
                            rr.style.paddingBottom = 2;
                            rr.style.borderTopWidth = 0f;
                            rr.style.marginTop = 2;
                            rr.style.minWidth = 0;
                            var ri = CosmicUi.CreateInlineImageIcon(item.Met ? IconAureaCheck : IconAureaLock, 14f, "aurea_req_icon");
                            if (ri != null) { ri.style.marginRight = 8; ri.style.flexShrink = 0; rr.Add(ri); }
                            var rl = new UITK.Label(item.Text) { pickingMode = UITK.PickingMode.Ignore };
                            rl.style.fontSize = 11f;
                            rl.style.color = item.Met ? EmeraldAccent : new Color(1.00f, 0.76f, 0.56f, 1f);
                            rl.style.whiteSpace = UITK.WhiteSpace.Normal;
                            rl.style.flexShrink = 1;
                            rl.style.minWidth = 0;
                            rr.Add(rl);
                            reqBox.Add(rr);
                        }
                        card.Add(reqBox);
                    }
                }

                // Acao do contrato
                var captured = c;
                if (!c.Accepted)
                {
                    bool canAccept = leaderLv >= c.MinLevel;
                    card.Add(CreateOrnateActionButton(
                        AureaNexoLocalizationCatalog.GetContractAcceptButton(lang, title, c.MinLevel),
                        canAccept ? IconAureaContracts : IconAureaLock,
                        AureaModalButtonStyle.Button,
                        canAccept ? CyanAccent : TextMuted,
                        () =>
                        {
                            if (!AcceptContract(captured.ContractId))
                            {
                                ShowToast(AureaNexoLocalizationCatalog.GetContractValidationError(CityLanguage, AureaNexoContractValidationStatus.LevelTooLow));
                                return;
                            }
                            ShowToast(AureaNexoLocalizationCatalog.GetContractAcceptedToast(
                                CityLanguage, AureaNexoLocalizationCatalog.GetContractTitle(captured.ContractId, CityLanguage), captured.RewardSob));
                            OpenContractsModal();
                        },
                        height: 36f,
                        enabled: canAccept,
                        fontSize: 12f));
                }
                else if (!c.Completed)
                {
                    bool canTurnIn = validation.CanComplete;
                    string btnLabel = canTurnIn
                        ? AureaNexoLocalizationCatalog.GetContractDeliverButton(lang, title, c.RewardSob, c.RewardXp)
                        : AureaNexoLocalizationCatalog.GetContractDeliverLockedButton(lang, title);

                    card.Add(CreateOrnateActionButton(
                        btnLabel,
                        canTurnIn ? IconAureaCheck : IconAureaLock,
                        canTurnIn ? AureaModalButtonStyle.HeroButton : AureaModalButtonStyle.Pill,
                        canTurnIn ? GoldBright : TextMuted,
                        () =>
                        {
                            var liveVal = EvaluateContract(captured.ContractId);
                            if (!liveVal.CanComplete)
                            {
                                ShowToast(AureaNexoLocalizationCatalog.GetContractValidationError(CityLanguage, liveVal.Status));
                                OpenContractsModal();
                                return;
                            }
                            bool completed = CompleteContract(captured.ContractId, out int totalLevelsGained);
                            if (completed)
                            {
                                ShowToast(AureaNexoLocalizationCatalog.GetContractCompletedToast(CityLanguage, captured.RewardSob, captured.RewardXp, totalLevelsGained));
                            }
                            else
                            {
                                ShowToast(LocalizationCatalog.T(
                                    "Não foi possível entregar os itens ou recursos do contrato. Nenhuma recompensa foi aplicada.",
                                    "Could not consume contract turn-in items or resources. No reward was granted.",
                                    CityLanguage));
                            }
                            if (!completed || !IsUnifiedHudStateSyncActive())
                                OpenContractsModal();
                        },
                        height: 36f,
                        enabled: canTurnIn,
                        fontSize: 12f));
                }
                _serviceModalContent.Add(card);
            }

            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetContractOpenJournalButton(lang),
                ResolveIconWithFallback(IconAureaLyceumEmblem, IconAureaLyceum),
                AureaModalButtonStyle.Button, TextLight,
                () => { CloseServiceModal(); EnsureGameplayUi()?.ToggleJournal(_session, CurrentCityObjectiveText()); },
                36f));

            ShowPreparedServiceModal();
        }

        private void UpdateContractsRenewButtonState()
        {
            if (_contractsRenewBtn == null) return;
            GameLanguage lang = CityLanguage;
            long nowUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            bool canRefresh = AureaNexoHubRules.CanRefreshContractBoard(_boardRefreshState, nowUtc, out long remaining, out bool capReached);
            string label = canRefresh
                ? AureaNexoLocalizationCatalog.GetContractRenewButton(lang)
                : (capReached
                    ? AureaNexoLocalizationCatalog.GetContractRenewCapReachedButton(lang, _boardRefreshState.RefreshesUsedToday, AureaNexoHubRules.ContractBoardRefreshDailyCap)
                    : AureaNexoLocalizationCatalog.GetContractRenewCooldownButton(lang, AureaNexoLocalizationCatalog.GetFormatCooldown(lang, remaining)));
            CosmicUi.SetButtonIconAndText(_contractsRenewBtn, canRefresh ? IconAureaRefresh : IconAureaClock, label, 16f, 6f);
            var lbl = UITK.UQueryExtensions.Q<UITK.Label>(_contractsRenewBtn, "pd_btn_png_label");
            if (lbl != null) lbl.style.color = canRefresh ? CyanAccent : TextMuted;
            _contractsRenewBtn.SetEnabled(canRefresh);
            _contractsRenewBtn.style.opacity = canRefresh ? 1f : 0.72f;
        }

        private List<(string Text, bool Met)> BuildContractRequirementRows(AureaNexoContractOffer offer, GameLanguage lang)
        {
            var rows = new List<(string, bool)>();
            if (offer == null) return rows;
            var snap = BuildContractSnapshot(offer);

            rows.Add((AureaNexoLocalizationCatalog.GetContractRequirementLineLevel(lang, snap.LeaderLevel, offer.MinLevel), snap.LeaderLevel >= offer.MinLevel));
            if (offer.RequiredItems != null)
            {
                for (int i = 0; i < offer.RequiredItems.Count; i++)
                {
                    var req = offer.RequiredItems[i];
                    if (req == null || string.IsNullOrWhiteSpace(req.ItemId)) continue;
                    int own = snap.GetItemCount != null ? snap.GetItemCount(req.ItemId) : 0;
                    string itemName = AureaNexoLocalizationCatalog.GetExchangeCommodityName(req.ItemId, lang);
                    rows.Add((AureaNexoLocalizationCatalog.GetContractRequirementLineItem(lang, itemName, own, req.RequiredCount), own >= req.RequiredCount));
                }
            }
            if (offer.RequiredResources != null)
            {
                for (int i = 0; i < offer.RequiredResources.Count; i++)
                {
                    var req = offer.RequiredResources[i];
                    if (req == null) continue;
                    int own = snap.GetResourceCount != null ? snap.GetResourceCount(req.Resource) : 0;
                    string resName = AureaNexoLocalizationCatalog.GetBankResourceName(req.Resource, lang);
                    rows.Add((AureaNexoLocalizationCatalog.GetContractRequirementLineResource(lang, resName, own, req.RequiredAmount), own >= req.RequiredAmount));
                }
            }
            if (offer.RequiredVisits != null)
            {
                for (int i = 0; i < offer.RequiredVisits.Count; i++)
                {
                    var req = offer.RequiredVisits[i];
                    if (req == null || string.IsNullOrWhiteSpace(req.PlanetId)) continue;
                    bool vis = snap.HasVisitedPlanet != null && snap.HasVisitedPlanet(req.PlanetId);
                    string pLabel = LocalizationCatalog.IsPortuguese(lang) ? req.LabelPt : req.LabelEn;
                    rows.Add((AureaNexoLocalizationCatalog.GetContractRequirementLineVisit(lang, pLabel, vis), vis));
                }
            }
            if (offer.RequiredKills != null)
            {
                for (int i = 0; i < offer.RequiredKills.Count; i++)
                {
                    var req = offer.RequiredKills[i];
                    if (req == null || string.IsNullOrWhiteSpace(req.PlanetId)) continue;
                    int kills = snap.GetKillCountForPlanet != null ? snap.GetKillCountForPlanet(req.PlanetId) : 0;
                    string pLabel = LocalizationCatalog.IsPortuguese(lang) ? req.LabelPt : req.LabelEn;
                    rows.Add((AureaNexoLocalizationCatalog.GetContractRequirementLineKills(lang, pLabel, kills, req.RequiredKills), kills >= req.RequiredKills));
                }
            }
            return rows;
        }

        // ==================== 7. LICEU ASTRAL & ARQUIVO VIVO (GRADE 2x2 EQUILIBRADA) ====================
        private void OpenLyceumArchiveModal()
        {
            GameLanguage lang = CityLanguage;
            int planets = _session?.Galaxy?.Planets != null ? _session.Galaxy.Planets.Count : 11;
            int knownMonsters = _session?.Bestiary != null ? _session.Bestiary.DiscoveredCount : 0;
            if (!BeginServiceModal(
                    ActiveServiceModalKind.LyceumArchive,
                    AureaNexoLocalizationCatalog.GetLyceumModalTitle(lang),
                    AureaNexoLocalizationCatalog.GetLyceumSubtitle(lang),
                    ResolveIconWithFallback(IconAureaLyceumEmblem, IconAureaLyceum)))
                return;

            var introCard = CreateOrnateCard(marginBottom: 12f);
            introCard.AddToClassList("anx-svc-hero-card");
            var bodyLbl = new UITK.Label(AureaNexoLocalizationCatalog.GetLyceumBody(lang, planets, knownMonsters)) { pickingMode = UITK.PickingMode.Ignore };
            bodyLbl.style.fontSize = 13f;
            bodyLbl.style.color = TextLight;
            bodyLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
            introCard.Add(bodyLbl);
            _serviceModalContent.Add(introCard);

            var cards = new (string Title, string Desc, string IconPath, string FallbackIcon, bool Primary, Action OnClick)[]
            {
                (
                    AureaNexoLocalizationCatalog.GetLyceumOpenBestiaryButton(lang),
                    AureaNexoLocalizationCatalog.GetLyceumBestiaryCardDesc(lang),
                    IconAureaLyceumEmblem,
                    IconAureaLyceum,
                    true,
                    () => { CloseServiceModal(); EnsureGameplayUi()?.ToggleBestiary(_session); }
                ),
                (
                    AureaNexoLocalizationCatalog.GetLyceumOpenJournalButton(lang),
                    AureaNexoLocalizationCatalog.GetLyceumJournalCardDesc(lang),
                    IconAureaContracts,
                    IconAureaContracts,
                    false,
                    () => { CloseServiceModal(); EnsureGameplayUi()?.ToggleJournal(_session, CurrentCityObjectiveText()); }
                ),
                (
                    AureaNexoLocalizationCatalog.GetLyceumOpenOverviewButton(lang),
                    AureaNexoLocalizationCatalog.GetLyceumCosmosCardDesc(lang),
                    IconAureaAstrolabeEmblem,
                    IconAureaTravel,
                    false,
                    () => { CloseServiceModal(); ToggleCosmicOverview(); }
                ),
                (
                    AureaNexoLocalizationCatalog.GetLyceumGoPlazaButton(lang),
                    AureaNexoLocalizationCatalog.GetLyceumPlazaCardDesc(lang),
                    IconAureaPlanetHub,
                    IconAureaPlanetHub,
                    false,
                    () => TeleportToDistrict(AureaNexoDistrict.AtrioDoSoberano)
                )
            };

            var grid = new UITK.VisualElement();
            grid.AddToClassList("anx-svc-action-grid");
            grid.style.flexDirection = UITK.FlexDirection.Row;
            grid.style.flexWrap = UITK.Wrap.Wrap;
            grid.style.alignItems = UITK.Align.Stretch;

            for (int i = 0; i < cards.Length; i++)
            {
                var item = cards[i];
                var card = CreateOrnateCard(marginBottom: 8f, selected: item.Primary ? 0.65f : 0f);
                card.AddToClassList("anx-svc-action-card");
                card.AddToClassList("anx-svc-action-card--half");
                if (item.Primary) card.AddToClassList("anx-svc-card--gold");
                card.style.width = UITK.Length.Percent(48.5f);
                card.style.minWidth = 280;
                card.style.minHeight = 180;
                card.style.flexGrow = 1;
                card.style.marginLeft = 4;
                card.style.marginRight = 4;
                card.style.justifyContent = UITK.Justify.SpaceBetween;

                var topRow = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                topRow.style.flexDirection = UITK.FlexDirection.Row;
                topRow.style.alignItems = UITK.Align.Center;
                topRow.style.marginBottom = 12;

                var medallion = CreateMedallionIcon(item.IconPath, item.FallbackIcon, ringSize: 60f, iconSize: 36f, iconName: $"aurea_lyceum_card_ic_{i}", actionRingClass: true);
                medallion.style.marginRight = 14;
                topRow.Add(medallion);

                var col = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                col.style.flexGrow = 1;
                col.style.flexShrink = 1;
                col.style.minWidth = 0;

                var tLbl = new UITK.Label(item.Title) { pickingMode = UITK.PickingMode.Ignore };
                tLbl.AddToClassList("anx-svc-action-title");
                tLbl.style.fontSize = 14f;
                tLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                tLbl.style.color = item.Primary ? GoldBright : TextLight;
                tLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                col.Add(tLbl);

                var dLbl = new UITK.Label(item.Desc) { pickingMode = UITK.PickingMode.Ignore };
                dLbl.AddToClassList("anx-svc-action-desc");
                dLbl.style.fontSize = 11.5f;
                dLbl.style.color = TextMuted;
                dLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                dLbl.style.marginTop = 4;
                col.Add(dLbl);
                topRow.Add(col);
                card.Add(topRow);

                string resolvedCtaIcon = ResolveIconWithFallback(item.IconPath, item.FallbackIcon);
                var cta = CreateBannerCtaButton(item.Title, resolvedCtaIcon, item.OnClick, primary: item.Primary, enabled: true, minHeight: 40f, fontSize: 11.5f);
                cta.style.width = UITK.Length.Percent(100f);
                card.Add(cta);
                grid.Add(card);
            }
            _serviceModalContent.Add(grid);

            ShowPreparedServiceModal();
        }

        // ==================== 8. CIDADELA DO CONCLAVE (EXCLUSIVO bg_aurea_citadel_hub) ====================
        private void OpenConclaveDiplomacyModal()
        {
            GameLanguage lang = CityLanguage;
            var briefs = AureaNexoHubRules.BuildConclaveFactionBriefs();
            if (!BeginServiceModal(
                    ActiveServiceModalKind.ConclaveDiplomacy,
                    AureaNexoLocalizationCatalog.GetConclaveModalTitle(lang),
                    AureaNexoLocalizationCatalog.GetConclaveSubtitle(lang),
                    IconAureaConclave))
                return;

            // Aviso oficial da Tregua Cosmica
            var truceCard = CreateOrnateCard(marginBottom: 12f, selected: 0.65f);
            truceCard.AddToClassList("anx-svc-hero-card");
            truceCard.AddToClassList("anx-svc-card--emerald");
            truceCard.style.flexDirection = UITK.FlexDirection.Row;
            truceCard.style.alignItems = UITK.Align.Center;
            var truceMedallion = CreateMedallionIcon(IconAureaTruce, IconAureaConclave, ringSize: 52f, iconSize: 30f, iconName: "aurea_truce_modal_ic");
            truceMedallion.style.marginRight = 12;
            truceCard.Add(truceMedallion);
            var truceCol = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
            truceCol.style.flexGrow = 1;
            truceCol.style.flexShrink = 1;
            truceCol.style.minWidth = 0;
            var trTitle = new UITK.Label(AureaNexoLocalizationCatalog.GetTruceNoticeTitle(lang)) { pickingMode = UITK.PickingMode.Ignore };
            trTitle.style.fontSize = 13.5f;
            trTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            trTitle.style.color = CyanAccent;
            trTitle.style.whiteSpace = UITK.WhiteSpace.Normal;
            var trIntro = new UITK.Label(AureaNexoLocalizationCatalog.GetConclaveIntro(lang)) { pickingMode = UITK.PickingMode.Ignore };
            trIntro.style.fontSize = 11.5f;
            trIntro.style.color = GoldAccent;
            trIntro.style.whiteSpace = UITK.WhiteSpace.Normal;
            trIntro.style.marginTop = 2;
            var trBody = new UITK.Label(AureaNexoLocalizationCatalog.GetTruceNoticeBody(lang)) { pickingMode = UITK.PickingMode.Ignore };
            trBody.style.fontSize = 11.5f;
            trBody.style.color = TextLight;
            trBody.style.whiteSpace = UITK.WhiteSpace.Normal;
            trBody.style.marginTop = 2;
            truceCol.Add(trTitle);
            truceCol.Add(trIntro);
            truceCol.Add(trBody);
            truceCard.Add(truceCol);
            _serviceModalContent.Add(truceCard);

            for (int i = 0; i < briefs.Count; i++)
            {
                var f = briefs[i];
                var card = CreateOrnateCard(marginBottom: 8f);
                card.AddToClassList("anx-svc-ctr-card");
                card.AddToClassList("anx-svc-card--gold");
                card.style.flexDirection = UITK.FlexDirection.Row;
                card.style.alignItems = UITK.Align.Center;

                var emblem = CreateMedallionIcon(IconAureaConclave, IconAureaTruce, ringSize: 48f, iconSize: 26f, iconName: $"aurea_conclave_fac_{i}");
                emblem.style.marginRight = 12;
                card.Add(emblem);

                var col = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                col.style.flexGrow = 1;
                col.style.flexShrink = 1;
                col.style.minWidth = 0;
                var nm = new UITK.Label(AureaNexoLocalizationCatalog.GetFactionName(f.Faction, lang)) { pickingMode = UITK.PickingMode.Ignore };
                nm.style.fontSize = 14f;
                nm.style.unityFontStyleAndWeight = FontStyle.Bold;
                nm.style.color = GoldBright;
                nm.style.whiteSpace = UITK.WhiteSpace.Normal;
                var seat = new UITK.Label(AureaNexoLocalizationCatalog.GetFactionSeat(f.Faction, lang)) { pickingMode = UITK.PickingMode.Ignore };
                seat.style.fontSize = 11.5f;
                seat.style.color = CyanAccent;
                seat.style.whiteSpace = UITK.WhiteSpace.Normal;
                var spec = new UITK.Label(AureaNexoLocalizationCatalog.GetFactionSpecialty(f.Faction, lang)) { pickingMode = UITK.PickingMode.Ignore };
                spec.style.fontSize = 11.5f;
                spec.style.color = TextMuted;
                spec.style.whiteSpace = UITK.WhiteSpace.Normal;
                col.Add(nm);
                col.Add(seat);
                col.Add(spec);
                card.Add(col);
                _serviceModalContent.Add(card);
            }

            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetConclaveOpenClanButton(lang), IconAureaConclave,
                AureaModalButtonStyle.HeroButton, GoldBright, OpenClanCitadelModal, 36f));
            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetConclaveSaveVaultButton(lang), IconAureaBank,
                AureaModalButtonStyle.Button, CyanAccent, OpenCheckpointVaultModal, 36f));

            ShowPreparedServiceModal();
        }

        // ==================== HUD SUPERIOR DO DISTRITO, SELO DE TREGUA E TOAST ====================
        private void BuildOverlayHud()
        {
            var canvasGo = new GameObject("AureaNexo_HudCanvas");
            canvasGo.transform.SetParent(transform, false);
            _hudCanvas = canvasGo.AddComponent<Canvas>();
            _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _hudCanvas.sortingOrder = 100;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            _hudFont = PartyUiKit.BodyFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font font = _hudFont;

            // Banner Superior AAA Moldurado (zona segura central — zero conflito com Cartao Heroi e Minimapa!)
            var topBar = HudUiKit.CreateFramedRect(canvasGo.transform, "DistrictBanner",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -6f), new Vector2(740f, 118f), HudUiKit.TexBanner);
            HudUiKit.ApplyTopCenterSafeArea((RectTransform)topBar.transform, 740f, 118f, -6f);
            var topInner = HudUiKit.CreateInsetHost(topBar.transform, "DistrictInner", HudUiKit.InsetBanner);

            _districtTitleText = CreateUiText("Title", topInner, font, 16, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.88f, 0.50f), new Vector2(0f, 14f), new Vector2(610f, 24f));
            _districtTitleText.fontStyle = FontStyle.Bold;
            _districtTitleText.resizeTextForBestFit = true;
            _districtTitleText.resizeTextMinSize = 11;
            _districtTitleText.resizeTextMaxSize = 16;
            AddSoftTextShadow(_districtTitleText);

            _districtSubText = CreateUiText("Sub", topInner, font, 10, TextAnchor.MiddleCenter,
                new Color(0.62f, 0.92f, 1.00f), new Vector2(0f, -4f), new Vector2(610f, 16f));
            _districtSubText.text = AureaNexoLocalizationCatalog.GetDistrictBannerSubtitle(CityLanguage);
            _districtSubText.resizeTextForBestFit = true;
            _districtSubText.resizeTextMinSize = 8;
            _districtSubText.resizeTextMaxSize = 11;
            AddSoftTextShadow(_districtSubText);

            // Selo discreto de Modo Tregua com icone PNG real
            var truceRow = new GameObject("TruceBadgeRow", typeof(RectTransform));
            truceRow.transform.SetParent(topInner, false);
            var trt = truceRow.GetComponent<RectTransform>();
            trt.anchoredPosition = new Vector2(0f, -20f);
            trt.sizeDelta = new Vector2(360f, 16f);
            var truceTex = Resources.Load<Texture2D>(IconAureaTruce);
            if (truceTex != null)
            {
                var icGo = new GameObject("TruceIcon", typeof(RectTransform), typeof(RawImage));
                icGo.transform.SetParent(truceRow.transform, false);
                var irt = icGo.GetComponent<RectTransform>();
                irt.anchoredPosition = new Vector2(-118f, 0f);
                irt.sizeDelta = new Vector2(14f, 14f);
                var iraw = icGo.GetComponent<RawImage>();
                iraw.texture = truceTex;
                iraw.raycastTarget = false;
            }
            _truceBadgeText = CreateUiText("TruceLabel", truceRow.transform, font, 9, TextAnchor.MiddleCenter,
                new Color(0.56f, 0.96f, 0.84f), new Vector2(8f, 0f), new Vector2(310f, 15f));
            _truceBadgeText.fontStyle = FontStyle.Bold;
            _truceBadgeText.text = AureaNexoLocalizationCatalog.GetHolsteredWeaponBadge(CityLanguage);
            _truceBadgeText.resizeTextForBestFit = true;
            _truceBadgeText.resizeTextMinSize = 7;
            _truceBadgeText.resizeTextMaxSize = 10;
            AddSoftTextShadow(_truceBadgeText);

            // Toast central moldurado AAA
            _toastRootGo = HudUiKit.CreateFramedRect(canvasGo.transform, "AureaNexoToast",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -132f), new Vector2(700f, 118f), HudUiKit.TexBanner);
            HudUiKit.ApplyTopCenterSafeArea((RectTransform)_toastRootGo.transform, 700f, 118f, -132f);
            var toastInner = HudUiKit.CreateInsetHost(_toastRootGo.transform, "ToastInner", HudUiKit.InsetBanner);
            _toastText = CreateUiText("Toast", toastInner, font, 16, TextAnchor.MiddleCenter,
                new Color(0.48f, 0.96f, 1.00f), Vector2.zero, new Vector2(580f, 64f));
            _toastText.fontStyle = FontStyle.Bold;
            _toastText.resizeTextForBestFit = true;
            _toastText.resizeTextMinSize = 12;
            _toastText.resizeTextMaxSize = 17;
            AddSoftTextShadow(_toastText);
            _toastRootGo.SetActive(false);

            _worldPrompt.Ensure(_hudCanvas.transform, _hudFont, () => { if (_nearestStation != null) InteractWithStation(_nearestStation); });
        }

        private void UpdateDistrictHud()
        {
            if (_heroActor == null || _districtTitleText == null) return;
            GameLanguage lang = CityLanguage;
            if ((IsInsideInterior || _observatoryTempOverviewActive) && _activeInteriorSpec != null)
            {
                CurrentDistrict = _savedExteriorDistrict;
                _districtTitleText.text = GetActiveMinimapZoneTitle();
                if (_districtSubText != null)
                    _districtSubText.text = GetActiveBannerSubtitle(lang);
                if (_truceBadgeText != null)
                    _truceBadgeText.text = AureaNexoLocalizationCatalog.GetHolsteredWeaponBadge(lang);
                return;
            }
            var d = AureaNexoWorldData.ClassifyDistrict(_heroActor.position.x, _heroActor.position.z);
            CurrentDistrict = d;
            _districtTitleText.text = IsCosmicOverviewActive
                ? AureaNexoLocalizationCatalog.GetLyceumOpenOverviewButton(lang).ToUpperInvariant()
                : AureaNexoLocalizationCatalog.GetDistrictName(d, lang).ToUpperInvariant();
            if (_districtSubText != null)
                _districtSubText.text = AureaNexoLocalizationCatalog.GetDistrictBannerSubtitle(lang);
            if (_truceBadgeText != null)
                _truceBadgeText.text = AureaNexoLocalizationCatalog.GetHolsteredWeaponBadge(lang);
        }

        private void ShowToast(string msg, float seconds = 3.2f)
        {
            if (_toastText == null) return;
            _toastText.text = msg;
            if (_toastRootGo != null) _toastRootGo.SetActive(true);
            else _toastText.gameObject.SetActive(true);
            _toastTimer = seconds;
            SfxBus.RaiseToast(msg);
        }

        private void TickToast(float dt)
        {
            if (_toastTimer <= 0f) return;
            _toastTimer -= dt;
            if (_toastTimer <= 0f)
            {
                if (_toastRootGo != null) _toastRootGo.SetActive(false);
                else if (_toastText != null) _toastText.gameObject.SetActive(false);
            }
        }

        private static void AddSoftTextShadow(Text t)
        {
            if (t == null) return;
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.92f);
            sh.effectDistance = new Vector2(1.2f, -1.2f);
        }

        private static Text CreateUiText(string name, Transform parent, Font font, int fontSize, TextAnchor align, Color color, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            return t;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
