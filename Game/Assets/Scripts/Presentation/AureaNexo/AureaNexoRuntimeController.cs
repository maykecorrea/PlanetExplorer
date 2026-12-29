using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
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
            SpawnLivingCrowd();
            SpawnHeroAndPet();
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
                    TryAdjustBankResource(adjustedResources[r].kind, -adjustedResources[r].delta);
                return false;
            }

            offer.Accepted = true;
            offer.Completed = true;
            _acceptedContractIds.Add(offer.ContractId);
            _session?.MarkAureaNexoContractCompleted(offer.ContractId);
            if (_session?.Inventory != null)
                _session.Inventory.Gold = (int)Math.Min((long)int.MaxValue, (long)_session.Inventory.Gold + Math.Max(0, offer.RewardSob));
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
            _session?.NotifyStateChanged();
            _session?.TryAutoPersistActiveCampaignSlot();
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
            if (_aureaShopPanel != null && _aureaShopPanel.IsOpen)
                _aureaShopPanel.Close();
            CloseServiceModal();
            UIInputBlocker.SetModalOpen(ModalGateOwner, false);
        }

        private void OnDestroy()
        {
            _isTearingDown = true;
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
                    _worldPrompt.Hide(Time.unscaledDeltaTime);
                }
                TickOrbitCameraInput(dt);
            }
            else
            {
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
            RenderSettings.ambientSkyColor = new Color(0.26f, 0.32f, 0.46f);
            RenderSettings.ambientEquatorColor = new Color(0.22f, 0.24f, 0.30f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.16f, 0.22f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.02f, 0.03f, 0.07f);
            RenderSettings.fogDensity = 0.00042f;
            BiomeVisualPolishUtility.EnsureBiomePostVolume(transform, "AureaNexo_BiomePostVolume", BiomePostPreset.AureaNexo);

            if (FindFirstObjectByType<Light>() == null)
            {
                var sunGo = new GameObject("Sun_AureaNexo_Astral");
                var sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.color = new Color(1.00f, 0.94f, 0.84f);
                sun.intensity = 2.25f;
                sun.shadows = LightShadows.Soft;
                sunGo.transform.rotation = Quaternion.Euler(46f, -34f, 0f);
            }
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

            var starsGo = new GameObject("VfxCosmicStarfield");
            starsGo.transform.SetParent(_cosmosBackdropRoot.transform, false);
            var ps = starsGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = 750;
            main.startLifetime = 9999f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 4.4f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.75f, 0.88f, 1.00f, 0.92f),
                new Color(1.00f, 0.92f, 0.72f, 0.88f));
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 750) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 900f;
            shape.radiusThickness = 0.12f;
            var psr = starsGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = VfxObjectPoolAndLibrary.GetMicroParticleMaterial(2)
                ?? SkillWorldVfx.MaterialFor(AetherMagicArtEffect3DController.GetSoftGlowTexture(), additive: true);
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            ps.Play();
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
                _petController.WalkableConstraint = pos => { SampleActiveWalkableFloorY(pos.x, pos.z, out bool ok); return ok; };
                UpdatePetCompanion(0f);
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
            GameLanguage lang = CityLanguage;
            ShowToast(IsCosmicOverviewActive
                ? AureaNexoLocalizationCatalog.GetLyceumOpenOverviewButton(lang) + " · 360"
                : AureaNexoLocalizationCatalog.GetDistrictName(CurrentDistrict, lang));
        }

        private void TickHeroLocomotion(float dt)
        {
            if (_heroActor == null) return;
            bool keysBlocked = UIInputBlocker.AreGameplayKeysBlocked;
            Vector2 move = keysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool sprint = !keysBlocked && DesktopInputRouter.IsSprintHeld();
            bool jump = !keysBlocked && DesktopInputRouter.WasJumpPressed();

            if (jump && _jumpOffsetY <= 0.02f)
                _jumpVelocityY = HeroJumpVelocity;

            if (_jumpOffsetY > 0f || _jumpVelocityY > 0f)
            {
                _jumpOffsetY += _jumpVelocityY * dt;
                _jumpVelocityY -= HeroJumpGravity * dt;
                if (_jumpOffsetY <= 0f)
                {
                    _jumpOffsetY = 0f;
                    _jumpVelocityY = 0f;
                }
            }

            Vector3 cur = _heroActor.position;
            float footOff = _heroRig != null ? _heroRig.FootOffsetY : 0f;
            if (IsInsideInterior && _activeInteriorSpec != null && _activeInteriorRoom != null)
            {
                float lx = cur.x - _activeInteriorRoom.PocketOrigin.x;
                float lz = cur.z - _activeInteriorRoom.PocketOrigin.z;
                AureaNexoInteriorCatalog.ClampInteriorLocal(_activeInteriorSpec, ref lx, ref lz, InteriorWallMargin);
                cur.x = _activeInteriorRoom.PocketOrigin.x + lx;
                cur.z = _activeInteriorRoom.PocketOrigin.z + lz;
                _floorY = _activeInteriorRoom.PocketOrigin.y + _activeInteriorSpec.FloorY;
            }
            else
            {
                AureaNexoWorldData.SampleWalkableFloorY(cur.x, cur.z, out bool curWalkable);
                if (!curWalkable && HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(
                        cur,
                        (Vector3 p, out float gy) => { gy = AureaNexoWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok); return ok; },
                        out Vector3 snapped, out float snappedY, 16f))
                {
                    cur.x = snapped.x;
                    cur.z = snapped.z;
                    _floorY = snappedY;
                }
            }
            float speed = HeroMoveSpeed * (sprint ? SprintMultiplier : 1f);
            bool moving = move.sqrMagnitude > 0.001f;
            Vector3 worldDelta = Vector3.zero;
            if (moving)
            {
                move.Normalize();
                Quaternion yawRot = Quaternion.Euler(0f, OrbitYawDegrees, 0f);
                Vector3 dir = (yawRot * new Vector3(move.x, 0f, move.y)).normalized;
                float stepLen = speed * dt;
                float nx = cur.x + dir.x * stepLen;
                float nz = cur.z + dir.z * stepLen;
                ClampActiveWalkablePosition(cur.x, cur.z, nx, nz, out float cx, out float cz, out float fy);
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
                        if (rok) { cx = rx; cz = rz; fy = rfy; break; }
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
                            ClampActiveWalkablePosition(cur.x, cur.z, sx, sz, out cx, out cz, out fy);
                        }
                        if (PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.StepPenetratesAny(
                                cur.x, cur.z, cx, cz,
                                PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius, _npcBodyScratch))
                        {
                            cx = cur.x;
                            cz = cur.z;
                        }
                    }
                }
                _floorY = Mathf.Lerp(_floorY, fy, 1f - Mathf.Exp(-18f * dt));
                Vector3 nextPos = new Vector3(cx, _floorY + footOff + _jumpOffsetY, cz);
                worldDelta = nextPos - cur;
                _heroActor.position = nextPos;

                Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, targetRot, 1f - Mathf.Exp(-14f * dt));

                // Câmera Fluida Automática: acompanha suavemente a direção lateral do herói quando o jogador não está arrastando
                if (GameSettingsManager.CameraMode == CameraFollowMode.FluidAutoFollow && !_orbitDragging && Mathf.Abs(move.x) > 0.15f)
                {
                    float targetYaw = _heroActor.eulerAngles.y;
                    OrbitYawDegrees = Mathf.LerpAngle(OrbitYawDegrees, targetYaw, 1f - Mathf.Exp(-2.4f * dt));
                }
            }
            else
            {
                _heroActor.position = new Vector3(cur.x, _floorY + footOff + _jumpOffsetY, cur.z);
            }

            HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(
                _heroRig?.AnimatorController, worldDelta, _floorY, dt, sprint, HeroMoveSpeed);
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
            ForceExitInteriorForTeleport();
            AureaNexoWorldData.GetDistrictFastTravelPoint(district, out float x, out float y, out float z, out float yaw);
            _floorY = y;
            _jumpOffsetY = 0f;
            _jumpVelocityY = 0f;
            float footOff = _heroRig != null ? _heroRig.FootOffsetY : 0f;
            _heroActor.position = new Vector3(x, y + footOff, z);
            _heroActor.rotation = Quaternion.Euler(0f, yaw, 0f);
            OrbitYawDegrees = yaw;
            IsCosmicOverviewActive = false;
            CloseServiceModal();
            ShowToast(AureaNexoLocalizationCatalog.GetDistrictName(district, CityLanguage));
        }

        public void LaunchToCosmicSpaceFlight()
        {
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
            EnsureDwarfModal().Open(DwarfModalView.BlacksmithForge);
        }

        private void OpenKitchenCookingModal()
        {
            CloseAllOverlayModals();
            var theme = EnsureUiTheme();
            if (_kitchenModal == null)
            {
                _kitchenModal = GetComponent<KitchenCookingModalView>() ?? gameObject.AddComponent<KitchenCookingModalView>();
                _kitchenModal.Initialize(theme, () => _kitchenModal.Hide(), msg => ShowToast(msg));
            }
            if (_kitchenModal != null && _session != null)
                _kitchenModal.Open(_session, KitchenLocation.MotherShipGalley);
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
                style.flexGrow = 1;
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

        private static string ResolveServiceModalBackdropPath(ActiveServiceModalKind kind)
        {
            switch (kind)
            {
                case ActiveServiceModalKind.PrismaticExchange: return BgAureaExchange;
                case ActiveServiceModalKind.QuantumBank: return BgAureaBank;
                case ActiveServiceModalKind.CosmicApothecary: return BgAureaApothecary;
                case ActiveServiceModalKind.ImperialTavern: return BgAureaTavern;
                case ActiveServiceModalKind.ContractsBoard: return BgAureaContracts;
                case ActiveServiceModalKind.FastTravel:
                case ActiveServiceModalKind.LyceumArchive:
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
                    return "96560f61";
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
            _serviceModalBackdrop.pickingMode = UITK.PickingMode.Position;
            _serviceModalBackdrop.style.position = UITK.Position.Absolute;
            _serviceModalBackdrop.style.left = 0;
            _serviceModalBackdrop.style.top = 0;
            _serviceModalBackdrop.style.right = 0;
            _serviceModalBackdrop.style.bottom = 0;
            _serviceModalBackdrop.style.alignItems = UITK.Align.Center;
            _serviceModalBackdrop.style.justifyContent = UITK.Justify.Center;
            _serviceModalBackdrop.style.backgroundColor = new Color(0f, 0f, 0f, 0.86f);
            _serviceModalBackdrop.style.display = UITK.DisplayStyle.None;
            _serviceModalBackdrop.RegisterCallback<UITK.MouseDownEvent>(evt =>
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
            _serviceModalWindow.style.width = 1220;
            _serviceModalWindow.style.maxWidth = UITK.Length.Percent(95);
            _serviceModalWindow.style.height = 780;
            _serviceModalWindow.style.maxHeight = UITK.Length.Percent(92);
            _serviceModalWindow.style.paddingLeft = 46;
            _serviceModalWindow.style.paddingRight = 46;
            _serviceModalWindow.style.paddingTop = 52;
            _serviceModalWindow.style.paddingBottom = 52;
            _serviceModalWindow.style.flexDirection = UITK.FlexDirection.Column;
            _serviceModalWindow.style.backgroundColor = new Color(0.025f, 0.025f, 0.025f, 0.98f);
            _serviceModalWindow.style.borderTopLeftRadius = _serviceModalWindow.style.borderTopRightRadius =
                _serviceModalWindow.style.borderBottomLeftRadius = _serviceModalWindow.style.borderBottomRightRadius = 10;
            _serviceModalWindow.style.borderTopWidth = _serviceModalWindow.style.borderBottomWidth =
                _serviceModalWindow.style.borderLeftWidth = _serviceModalWindow.style.borderRightWidth = 1f;
            _serviceModalWindow.style.borderTopColor = _serviceModalWindow.style.borderBottomColor =
                _serviceModalWindow.style.borderLeftColor = _serviceModalWindow.style.borderRightColor = new Color(0.84f, 0.70f, 0.36f, 0.30f);
            _serviceModalWindow.style.overflow = UITK.Overflow.Hidden;

            // Arte arquitetonica full-bleed do distrito + scrim obsidiana para contraste cristalino
            _serviceModalBgArt = new UITK.VisualElement { name = "AureaModalBackdropArt", pickingMode = UITK.PickingMode.Ignore };
            _serviceModalBgArt.style.position = UITK.Position.Absolute;
            _serviceModalBgArt.style.left = _serviceModalBgArt.style.top =
                _serviceModalBgArt.style.right = _serviceModalBgArt.style.bottom = 0;
            _serviceModalBgArt.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            _serviceModalWindow.Add(_serviceModalBgArt);

            var bgScrim = new UITK.VisualElement { name = "AureaModalObsidianScrim", pickingMode = UITK.PickingMode.Ignore };
            bgScrim.style.position = UITK.Position.Absolute;
            bgScrim.style.left = bgScrim.style.top = bgScrim.style.right = bgScrim.style.bottom = 0;
            bgScrim.style.backgroundColor = new Color(0f, 0f, 0f, 0.62f);
            _serviceModalWindow.Add(bgScrim);

            // Header obsidiana elegante com retrato circular NPC, titulo dourado, pilulas de saldo e botao fechar X
            var header = new UITK.VisualElement { name = "AureaModalHeader" };
            header.style.flexDirection = UITK.FlexDirection.Row;
            header.style.alignItems = UITK.Align.Center;
            header.style.paddingLeft = 14;
            header.style.paddingRight = 14;
            header.style.paddingTop = 10;
            header.style.paddingBottom = 14;
            header.style.marginBottom = 16;
            header.style.flexShrink = 0;
            header.style.backgroundColor = new Color(0.03f, 0.03f, 0.03f, 0.88f);
            header.style.borderTopLeftRadius = header.style.borderTopRightRadius = 8;
            header.style.borderBottomLeftRadius = header.style.borderBottomRightRadius = 4;
            header.style.borderBottomWidth = 1f;
            header.style.borderBottomColor = GoldHairline;

            _serviceModalPortraitHost = new UITK.VisualElement { name = "AureaModalPortraitHost", pickingMode = UITK.PickingMode.Ignore };
            _serviceModalPortraitHost.style.width = 54;
            _serviceModalPortraitHost.style.height = 54;
            _serviceModalPortraitHost.style.flexShrink = 0;
            _serviceModalPortraitHost.style.marginRight = 14;
            _serviceModalPortraitHost.style.alignItems = UITK.Align.Center;
            _serviceModalPortraitHost.style.justifyContent = UITK.Justify.Center;
            header.Add(_serviceModalPortraitHost);

            var titleCol = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
            titleCol.style.flexGrow = 1;
            titleCol.style.flexShrink = 1;
            titleCol.style.minWidth = 0;

            var titleRow = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
            titleRow.style.flexDirection = UITK.FlexDirection.Row;
            titleRow.style.alignItems = UITK.Align.Center;

            _serviceModalHeaderIconHost = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
            _serviceModalHeaderIconHost.style.width = 22;
            _serviceModalHeaderIconHost.style.height = 22;
            _serviceModalHeaderIconHost.style.flexShrink = 0;
            _serviceModalHeaderIconHost.style.marginRight = 8;
            _serviceModalHeaderIconHost.style.alignItems = UITK.Align.Center;
            _serviceModalHeaderIconHost.style.justifyContent = UITK.Justify.Center;
            titleRow.Add(_serviceModalHeaderIconHost);

            _serviceModalTitleLbl = new UITK.Label { pickingMode = UITK.PickingMode.Ignore };
            _serviceModalTitleLbl.style.fontSize = 20;
            _serviceModalTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _serviceModalTitleLbl.style.color = GoldBright;
            _serviceModalTitleLbl.style.letterSpacing = 1.4f;
            _serviceModalTitleLbl.style.textShadow = CosmicUi.Glow(GoldAccent, 6f, 0.48f);
            _serviceModalTitleLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
            var dispFont = CosmicNameStyle.DisplayFont;
            if (dispFont != null)
                _serviceModalTitleLbl.style.unityFontDefinition = new UITK.StyleFontDefinition(UITK.FontDefinition.FromFont(dispFont));
            titleRow.Add(_serviceModalTitleLbl);
            titleCol.Add(titleRow);

            _serviceModalSubtitleLbl = new UITK.Label { pickingMode = UITK.PickingMode.Ignore };
            _serviceModalSubtitleLbl.style.fontSize = 12;
            _serviceModalSubtitleLbl.style.color = TextMuted;
            _serviceModalSubtitleLbl.style.marginTop = 3;
            _serviceModalSubtitleLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
            titleCol.Add(_serviceModalSubtitleLbl);
            header.Add(titleCol);

            _serviceModalBalanceHost = new UITK.VisualElement();
            _serviceModalBalanceHost.style.flexDirection = UITK.FlexDirection.Row;
            _serviceModalBalanceHost.style.flexWrap = UITK.Wrap.Wrap;
            _serviceModalBalanceHost.style.justifyContent = UITK.Justify.FlexEnd;
            _serviceModalBalanceHost.style.alignItems = UITK.Align.Center;
            _serviceModalBalanceHost.style.flexShrink = 0;
            _serviceModalBalanceHost.style.marginLeft = 10;
            _serviceModalBalanceHost.style.marginRight = 10;
            header.Add(_serviceModalBalanceHost);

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
            closeBtn.style.width = 38;
            closeBtn.style.height = 38;
            closeBtn.style.minWidth = 38;
            closeBtn.style.paddingLeft = closeBtn.style.paddingRight = closeBtn.style.paddingTop = closeBtn.style.paddingBottom = 0;
            closeBtn.style.borderTopLeftRadius = closeBtn.style.borderTopRightRadius =
                closeBtn.style.borderBottomLeftRadius = closeBtn.style.borderBottomRightRadius = 19;
            closeBtn.style.borderTopWidth = closeBtn.style.borderBottomWidth =
                closeBtn.style.borderLeftWidth = closeBtn.style.borderRightWidth = 1f;
            Color closeBgIdle = new Color(0.06f, 0.06f, 0.06f, 0.90f);
            Color closeBorderIdle = new Color(0.84f, 0.70f, 0.36f, 0.48f);
            closeBtn.style.backgroundColor = closeBgIdle;
            closeBtn.style.borderTopColor = closeBtn.style.borderBottomColor =
                closeBtn.style.borderLeftColor = closeBtn.style.borderRightColor = closeBorderIdle;
            closeBtn.style.alignItems = UITK.Align.Center;
            closeBtn.style.justifyContent = UITK.Justify.Center;
            closeBtn.RegisterCallback<UITK.PointerEnterEvent>(_ =>
            {
                closeBtn.style.backgroundColor = new Color(0.20f, 0.05f, 0.06f, 0.96f);
                closeBtn.style.borderTopColor = closeBtn.style.borderBottomColor =
                    closeBtn.style.borderLeftColor = closeBtn.style.borderRightColor = CrimsonAccent;
            });
            closeBtn.RegisterCallback<UITK.PointerLeaveEvent>(_ =>
            {
                closeBtn.style.backgroundColor = closeBgIdle;
                closeBtn.style.borderTopColor = closeBtn.style.borderBottomColor =
                    closeBtn.style.borderLeftColor = closeBtn.style.borderRightColor = closeBorderIdle;
            });
            var closeIcon = CosmicUi.CreateInlineImageIcon(IconAureaShopClose, 22f, "aurea_close_png");
            if (closeIcon != null) closeBtn.Add(closeIcon);
            else closeBtn.text = "X";
            header.Add(closeBtn);
            _serviceModalWindow.Add(header);

            // Area principal rolavel (ScrollView)
            _serviceModalScroll = new UITK.ScrollView(UITK.ScrollViewMode.Vertical) { name = "AureaModalScroll" };
            _serviceModalScroll.style.flexGrow = 1;
            _serviceModalScroll.style.flexShrink = 1;
            _serviceModalScroll.style.minHeight = 0;
            _serviceModalScroll.style.backgroundColor = new Color(0.02f, 0.02f, 0.02f, 0.68f);
            _serviceModalScroll.style.borderTopLeftRadius = _serviceModalScroll.style.borderTopRightRadius =
                _serviceModalScroll.style.borderBottomLeftRadius = _serviceModalScroll.style.borderBottomRightRadius = 8;
            _serviceModalScroll.style.borderTopWidth = _serviceModalScroll.style.borderBottomWidth =
                _serviceModalScroll.style.borderLeftWidth = _serviceModalScroll.style.borderRightWidth = 1f;
            _serviceModalScroll.style.borderTopColor = _serviceModalScroll.style.borderBottomColor =
                _serviceModalScroll.style.borderLeftColor = _serviceModalScroll.style.borderRightColor = new Color(0.84f, 0.70f, 0.36f, 0.20f);
            _serviceModalScroll.style.paddingLeft = 16;
            _serviceModalScroll.style.paddingRight = 16;
            _serviceModalScroll.style.paddingTop = 16;
            _serviceModalScroll.style.paddingBottom = 16;

            _serviceModalContent = new UITK.VisualElement { name = "AureaModalContent" };
            _serviceModalContent.style.flexDirection = UITK.FlexDirection.Column;
            _serviceModalScroll.Add(_serviceModalContent);
            _serviceModalWindow.Add(_serviceModalScroll);

            // Barra de rodape obsidiana para acoes globais + Fechar [ESC]
            _serviceModalFooter = new UITK.VisualElement { name = "AureaModalFooter" };
            _serviceModalFooter.style.flexDirection = UITK.FlexDirection.Row;
            _serviceModalFooter.style.flexWrap = UITK.Wrap.Wrap;
            _serviceModalFooter.style.alignItems = UITK.Align.Center;
            _serviceModalFooter.style.justifyContent = UITK.Justify.FlexEnd;
            _serviceModalFooter.style.marginTop = 12;
            _serviceModalFooter.style.paddingTop = 12;
            _serviceModalFooter.style.borderTopWidth = 1f;
            _serviceModalFooter.style.borderTopColor = new Color(0.84f, 0.70f, 0.36f, 0.22f);
            _serviceModalFooter.style.flexShrink = 0;
            _serviceModalWindow.Add(_serviceModalFooter);

            // Moldura perimetral filigrana dourada/obsidiana por cima do scrim (nao intercepta cliques)
            var perimeterTex = Resources.Load<Texture2D>(FrameAureaModalPerimeter);
            if (perimeterTex != null)
            {
                var perimeterOverlay = new UITK.VisualElement { name = "AureaModalPerimeterFrame", pickingMode = UITK.PickingMode.Ignore };
                perimeterOverlay.style.position = UITK.Position.Absolute;
                perimeterOverlay.style.left = perimeterOverlay.style.top =
                    perimeterOverlay.style.right = perimeterOverlay.style.bottom = 0;
                perimeterOverlay.style.backgroundImage = new UITK.StyleBackground(perimeterTex);
                perimeterOverlay.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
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
        }

        private void TickOpenServiceModalLive()
        {
            if (!_serviceModalOpen || _activeModalKind != ActiveServiceModalKind.ContractsBoard) return;
            UpdateContractsRenewButtonState();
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
            }
        }

        private bool BeginServiceModal(ActiveServiceModalKind kind, string title, string subtitle, string headerIconPath)
        {
            CloseAllOverlayModals();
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
                inner.style.width = 46;
                inner.style.height = 46;
                inner.style.borderTopLeftRadius = inner.style.borderTopRightRadius =
                    inner.style.borderBottomLeftRadius = inner.style.borderBottomRightRadius = 23;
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
            var iconEl = CosmicUi.CreateInlineImageIcon(string.IsNullOrEmpty(headerIconPath) ? IconAureaPlanetHub : headerIconPath, 20f, "aurea_hdr_icon");
            if (iconEl != null) _serviceModalHeaderIconHost.Add(iconEl);

            _serviceModalBalanceHost.Clear();
            _serviceModalContent.Clear();
            _serviceModalFooter.Clear();
            return true;
        }

        private void ShowPreparedServiceModal()
        {
            if (_serviceModalBackdrop == null) return;
            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetModalCloseButton(CityLanguage),
                IconAureaShopClose,
                AureaModalButtonStyle.DangerButton,
                new Color(1.00f, 0.88f, 0.90f, 1f),
                CloseServiceModal,
                height: 38f,
                minWidth: 150f,
                enabled: true));

            _serviceModalBackdrop.style.display = UITK.DisplayStyle.Flex;
            _serviceModalBackdrop.BringToFront();
            UIInputBlocker.RegisterPickArea(_serviceModalBackdrop);
            _serviceModalOpen = true;
            UIInputBlocker.SetModalOpen(ModalGateOwner, true);
            if (_modalLiveTick != null) _modalLiveTick.Resume();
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
            pill.style.flexDirection = UITK.FlexDirection.Row;
            pill.style.alignItems = UITK.Align.Center;
            pill.style.height = 34;
            pill.style.paddingLeft = 10;
            pill.style.paddingRight = 12;
            pill.style.marginLeft = 6;
            pill.style.marginTop = 2;
            pill.style.marginBottom = 2;
            pill.style.backgroundColor = new Color(0.039f, 0.039f, 0.039f, 0.92f);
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

        private void OpenServiceModal(string title, string body, List<(string Label, Action OnClick, string IconPath)> buttons, string headerIconPath = null)
        {
            if (!BeginServiceModal(ActiveServiceModalKind.Custom, title, "", headerIconPath ?? IconAureaDocks)) return;

            if (!string.IsNullOrWhiteSpace(body))
            {
                var bodyCard = CreateOrnateCard(marginBottom: 12f);
                var bodyLbl = new UITK.Label(body) { pickingMode = UITK.PickingMode.Ignore };
                bodyLbl.style.fontSize = 14;
                bodyLbl.style.color = TextLight;
                bodyLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                bodyCard.Add(bodyLbl);
                _serviceModalContent.Add(bodyCard);
            }

            if (buttons != null)
            {
                for (int i = 0; i < buttons.Count; i++)
                {
                    var b = buttons[i];
                    _serviceModalContent.Add(CreateOrnateActionButton(
                        b.Label, b.IconPath, AureaModalButtonStyle.Button, TextLight, b.OnClick, height: 44f));
                }
            }
            ShowPreparedServiceModal();
        }

        // ==================== 1. VIAGEM RAPIDA (9 DISTRITOS) ====================
        private void OpenFastTravelModal()
        {
            GameLanguage lang = CityLanguage;
            int loaded = LastAssetLoadReport != null ? LastAssetLoadReport.CustomLoadedCount : 0;
            int total = LastAssetLoadReport != null ? LastAssetLoadReport.Slots.Count : 0;
            if (!BeginServiceModal(
                    ActiveServiceModalKind.FastTravel,
                    AureaNexoLocalizationCatalog.GetFastTravelModalTitle(lang),
                    AureaNexoLocalizationCatalog.GetFastTravelBody(lang, loaded, total, _stations.Count),
                    IconAureaTravel))
                return;

            var districts = new (AureaNexoDistrict District, string IconPath)[]
            {
                (AureaNexoDistrict.AtrioDoSoberano, IconAureaTravel),
                (AureaNexoDistrict.CidadelaDoConclave, IconAureaConclave),
                (AureaNexoDistrict.DocasImperiaisBolsa, IconAureaDocks),
                (AureaNexoDistrict.LiceuAstralArquivo, IconAureaLyceum),
                (AureaNexoDistrict.CamaraDosContratos, IconAureaContracts),
                (AureaNexoDistrict.BancoCofreQuantico, IconAureaBank),
                (AureaNexoDistrict.BoticaReliquiasCosmicas, IconAureaApothecary),
                (AureaNexoDistrict.TavernaTermasImperiais, IconAureaTavern),
                (AureaNexoDistrict.ForjaEstaleiroAether, "Textures/UI/panels/icon_anvil_hammer_forge"),
            };

            var grid = new UITK.VisualElement();
            grid.style.flexDirection = UITK.FlexDirection.Row;
            grid.style.flexWrap = UITK.Wrap.Wrap;
            grid.style.justifyContent = UITK.Justify.SpaceBetween;

            for (int i = 0; i < districts.Length; i++)
            {
                var entry = districts[i];
                bool isCurrent = entry.District == CurrentDistrict;
                var card = CreateOrnateCard(marginBottom: 8f, selected: isCurrent ? 0.9f : 0f);
                card.style.width = UITK.Length.Percent(49);
                card.style.flexDirection = UITK.FlexDirection.Row;
                card.style.alignItems = UITK.Align.Center;

                var ic = CosmicUi.CreateInlineImageIcon(entry.IconPath, 30f, "aurea_ft_icon");
                if (ic != null) { ic.style.marginRight = 10; card.Add(ic); }

                var col = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                col.style.flexGrow = 1;
                col.style.flexShrink = 1;
                col.style.minWidth = 0;

                var nm = new UITK.Label(AureaNexoLocalizationCatalog.GetFastTravelDistrictButton(entry.District, lang)) { pickingMode = UITK.PickingMode.Ignore };
                nm.style.fontSize = 13.5f;
                nm.style.unityFontStyleAndWeight = FontStyle.Bold;
                nm.style.color = isCurrent ? GoldBright : TextLight;
                nm.style.whiteSpace = UITK.WhiteSpace.Normal;
                col.Add(nm);

                var sub = new UITK.Label(AureaNexoLocalizationCatalog.GetDistrictSubtitle(entry.District, lang)) { pickingMode = UITK.PickingMode.Ignore };
                sub.style.fontSize = 11f;
                sub.style.color = TextMuted;
                sub.style.whiteSpace = UITK.WhiteSpace.Normal;
                col.Add(sub);
                card.Add(col);

                var targetDistrict = entry.District;
                card.RegisterCallback<UITK.ClickEvent>(evt =>
                {
                    UIInputBlocker.SwallowPointer();
                    TeleportToDistrict(targetDistrict);
                    evt.StopPropagation();
                });
                grid.Add(card);
            }
            _serviceModalContent.Add(grid);

            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetLyceumOpenOverviewButton(lang), IconAureaLyceum,
                AureaModalButtonStyle.Button, CyanAccent, () => { CloseServiceModal(); ToggleCosmicOverview(); }, 38f));
            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetFastTravelLaunchSpaceButton(lang), IconAureaDocks,
                AureaModalButtonStyle.HeroButton, GoldBright, LaunchToCosmicSpaceFlight, 38f));
            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetFastTravelReturnMotherShipButton(lang), IconAureaPlanetHub,
                AureaModalButtonStyle.Button, TextLight, ReturnToMotherShip, 38f));

            ShowPreparedServiceModal();
        }

        // ==================== 2. BOLSA PRISMATICA (LOTES x1/x5/x10/MAX + SPARKLINE 24H) ====================
        private void OpenPrismaticExchangeModal()
        {
            GameLanguage lang = CityLanguage;
            int gold = _session?.Inventory != null ? _session.Inventory.Gold : 0;
            if (!BeginServiceModal(
                    ActiveServiceModalKind.PrismaticExchange,
                    AureaNexoLocalizationCatalog.GetExchangeModalTitle(lang),
                    AureaNexoLocalizationCatalog.GetExchangeHeader(lang, gold),
                    IconAureaExchange))
                return;

            AddHeaderBalancePill(CosmicTheme.IconSovereignCoin3D, $"{gold:N0} SOB", GoldBright);

            // Seletor de lotes: x1, x5, x10, MAX
            var batchBar = new UITK.VisualElement();
            batchBar.style.flexDirection = UITK.FlexDirection.Row;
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
            batchBar.Add(histLabel);
            _serviceModalContent.Add(batchBar);

            int hour = DateTime.UtcNow.Hour;
            var quotes = AureaNexoHubRules.BuildExchangeQuotes(_session?.Galaxy, hour);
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

                var card = CreateOrnateCard(marginBottom: 10f);
                card.style.flexDirection = UITK.FlexDirection.Row;
                card.style.alignItems = UITK.Align.Center;

                var iconWell = new UITK.VisualElement { name = "aurea_exch_icon_well", pickingMode = UITK.PickingMode.Ignore };
                iconWell.style.width = 46;
                iconWell.style.height = 46;
                iconWell.style.flexShrink = 0;
                iconWell.style.marginRight = 12;
                iconWell.style.alignItems = UITK.Align.Center;
                iconWell.style.justifyContent = UITK.Justify.Center;
                iconWell.style.backgroundColor = new Color(0.028f, 0.028f, 0.028f, 0.96f);
                iconWell.style.borderTopLeftRadius = iconWell.style.borderTopRightRadius =
                    iconWell.style.borderBottomLeftRadius = iconWell.style.borderBottomRightRadius = 7;
                iconWell.style.borderTopWidth = iconWell.style.borderBottomWidth =
                    iconWell.style.borderLeftWidth = iconWell.style.borderRightWidth = 1f;
                iconWell.style.borderTopColor = iconWell.style.borderBottomColor =
                    iconWell.style.borderLeftColor = iconWell.style.borderRightColor = new Color(0.84f, 0.70f, 0.36f, 0.40f);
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
                leftCol.style.width = 270;
                leftCol.style.flexShrink = 0;
                leftCol.style.marginRight = 10;

                var nameRow = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                nameRow.style.flexDirection = UITK.FlexDirection.Row;
                nameRow.style.alignItems = UITK.Align.Center;

                var nameLbl = new UITK.Label(itemName) { pickingMode = UITK.PickingMode.Ignore };
                nameLbl.style.fontSize = 14f;
                nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                nameLbl.style.color = TextLight;
                nameLbl.style.marginRight = 8;
                nameRow.Add(nameLbl);

                string trendStr = q.TrendPercent >= 0f ? $"+{q.TrendPercent:0.#}%" : $"{q.TrendPercent:0.#}%";
                var trendLbl = new UITK.Label(trendStr) { pickingMode = UITK.PickingMode.Ignore };
                trendLbl.style.fontSize = 12f;
                trendLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                trendLbl.style.color = q.TrendPercent >= 0f ? EmeraldAccent : CrimsonAccent;
                nameRow.Add(trendLbl);
                leftCol.Add(nameRow);

                var metaLbl = new UITK.Label(
                    AureaNexoLocalizationCatalog.GetExchangeRowText(lang, itemName, q.BestOriginPlanet, q.TrendPercent, owned, q.BuyPriceSob, q.SellPriceSob))
                {
                    pickingMode = UITK.PickingMode.Ignore
                };
                metaLbl.style.fontSize = 10.5f;
                metaLbl.style.color = TextMuted;
                metaLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
                metaLbl.style.marginTop = 3;
                leftCol.Add(metaLbl);
                card.Add(leftCol);

                // Sparkline 24h via Painter2D
                var sparkCol = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                sparkCol.style.flexGrow = 1;
                sparkCol.style.minWidth = 170;
                sparkCol.style.marginRight = 12;
                sparkCol.Add(new AureaExchangeSparklineElement(q.PriceHistorySob, q.HistoryMinSob, q.HistoryMaxSob, q.TrendPercent >= 0f));

                var rangeRow = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                rangeRow.style.flexDirection = UITK.FlexDirection.Row;
                rangeRow.style.justifyContent = UITK.Justify.SpaceBetween;
                var minLbl = new UITK.Label($"Min {q.HistoryMinSob} SOB") { pickingMode = UITK.PickingMode.Ignore };
                minLbl.style.fontSize = 10f; minLbl.style.color = TextMuted;
                var maxLbl = new UITK.Label($"Max {q.HistoryMaxSob} SOB") { pickingMode = UITK.PickingMode.Ignore };
                maxLbl.style.fontSize = 10f; maxLbl.style.color = TextMuted;
                rangeRow.Add(minLbl);
                rangeRow.Add(maxLbl);
                sparkCol.Add(rangeRow);
                card.Add(sparkCol);

                var actCol = new UITK.VisualElement();
                actCol.style.flexDirection = UITK.FlexDirection.Column;
                actCol.style.flexShrink = 0;
                actCol.style.width = 348;

                var capturedQuote = q;
                int buyQtyDisplay = Math.Max(0, buyTrade.Quantity);
                int sellQtyDisplay = Math.Max(0, sellTrade.Quantity);
                bool buyIsMax = _exchangeBatchIsMax;
                bool sellIsMax = _exchangeBatchIsMax;
                int reqBatch = _exchangeBatchSize;

                actCol.Add(CreateOrnateActionButton(
                    buyQtyDisplay > 0
                        ? AureaNexoLocalizationCatalog.GetExchangeBuyButton(lang, itemName, buyQtyDisplay, buyTrade.TotalSob)
                        : AureaNexoLocalizationCatalog.GetExchangeToastQtyZero(lang),
                    CosmicTheme.IconSovereignCoin3D,
                    AureaModalButtonStyle.Button,
                    GoldBright,
                    () => ExecutePrismaticTrade(capturedQuote, buy: true, buyIsMax ? -1 : reqBatch),
                    height: 36f, enabled: buyTrade.Allowed, fontSize: 11f));

                actCol.Add(CreateOrnateActionButton(
                    sellQtyDisplay > 0
                        ? AureaNexoLocalizationCatalog.GetExchangeSellButton(lang, itemName, sellQtyDisplay, sellTrade.TotalSob, owned)
                        : AureaNexoLocalizationCatalog.GetExchangeSellButton(lang, itemName, 0, 0, owned),
                    IconAureaExchange,
                    AureaModalButtonStyle.Button,
                    EmeraldAccent,
                    () => ExecutePrismaticTrade(capturedQuote, buy: false, sellIsMax ? -1 : reqBatch),
                    height: 36f, enabled: sellTrade.Allowed, fontSize: 11f));
                card.Add(actCol);
                _serviceModalContent.Add(card);
            }

            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetExchangeOpenEmporiumButton(lang), IconAureaExchange,
                AureaModalButtonStyle.Button, TextLight, OpenGrandEmporiumShopModal, 38f));
            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetExchangeRefreshButton(lang), IconAureaRefresh,
                AureaModalButtonStyle.Button, CyanAccent, OpenPrismaticExchangeModal, 38f));
            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetExchangeLaunchDocksButton(lang), IconAureaDocks,
                AureaModalButtonStyle.HeroButton, GoldBright, LaunchToCosmicSpaceFlight, 38f));

            ShowPreparedServiceModal();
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
            string itemName = AureaNexoLocalizationCatalog.GetExchangeCommodityName(quote.ItemId, lang);

            if (buy)
            {
                var trade = requestedQty <= 0
                    ? AureaNexoHubRules.CalculateMaxBatchBuy(quote, _session.Inventory.Gold)
                    : AureaNexoHubRules.CalculateBatchBuy(quote, requestedQty, _session.Inventory.Gold);
                if (trade.Quantity <= 0)
                {
                    ShowToast(trade.FailReasonKey == "insufficient_sob"
                        ? AureaNexoLocalizationCatalog.GetExchangeToastInsufficientSob(lang, itemName, quote.BuyPriceSob)
                        : AureaNexoLocalizationCatalog.GetExchangeToastQtyZero(lang));
                    return;
                }
                if (!trade.Allowed)
                {
                    ShowToast(AureaNexoLocalizationCatalog.GetExchangeToastInsufficientSob(lang, itemName, trade.TotalSob));
                    return;
                }
                int bought = 0;
                InventoryRejectReason lastRejectReason = InventoryRejectReason.None;
                for (int k = 0; k < trade.Quantity; k++)
                {
                    if (!_session.Inventory.TryAddItemWithReason(quote.ItemId, 1, out InventoryRejectReason rejectReason))
                    {
                        lastRejectReason = rejectReason;
                        break;
                    }
                    bought++;
                }
                if (bought <= 0)
                {
                    ShowToast(GetInventoryRejectToast(lastRejectReason, lang));
                    return;
                }
                int paid = bought * quote.BuyPriceSob;
                _session.Inventory.Gold -= paid;
                string boughtToast = AureaNexoLocalizationCatalog.GetExchangeToastBought(lang, bought, itemName, paid);
                if (bought < trade.Quantity && lastRejectReason != InventoryRejectReason.None)
                    boughtToast += " " + GetInventoryRejectToast(lastRejectReason, lang, chargedAny: true);
                ShowToast(boughtToast);
            }
            else
            {
                int owned = _session.Inventory.GetCount(quote.ItemId);
                var trade = requestedQty <= 0
                    ? AureaNexoHubRules.CalculateMaxBatchSell(quote, owned)
                    : AureaNexoHubRules.CalculateBatchSell(quote, requestedQty, owned);
                if (trade.Quantity <= 0 || !trade.Allowed)
                {
                    ShowToast(AureaNexoLocalizationCatalog.GetExchangeToastMissingItem(lang, itemName));
                    return;
                }
                if (!_session.Inventory.RemoveItem(quote.ItemId, trade.Quantity))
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

        // ==================== 3. BANCO QUANTICO ====================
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
                    AureaNexoLocalizationCatalog.GetBankHeader(lang, gold, dust, metals, minerals, organic),
                    IconAureaBank))
                return;

            AddHeaderBalancePill(CosmicTheme.IconSovereignCoin3D, $"{gold:N0} SOB", GoldBright);
            AddHeaderBalancePill(CosmicTheme.IconCrystalDust, $"{dust:N0}", CyanAccent);
            AddHeaderBalancePill(CosmicTheme.IconMetals, $"{metals:N0}", TextLight);
            AddHeaderBalancePill(CosmicTheme.IconMinerals, $"{minerals:N0}", TextLight);
            AddHeaderBalancePill(CosmicTheme.IconOrganic, $"{organic:N0}", EmeraldAccent);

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
                card.style.flexDirection = UITK.FlexDirection.Row;
                card.style.flexWrap = UITK.Wrap.Wrap;
                card.style.alignItems = UITK.Align.Center;

                var iconWell = new UITK.VisualElement { name = "aurea_bank_icon_well", pickingMode = UITK.PickingMode.Ignore };
                iconWell.style.width = 48;
                iconWell.style.height = 48;
                iconWell.style.flexShrink = 0;
                iconWell.style.marginRight = 14;
                iconWell.style.alignItems = UITK.Align.Center;
                iconWell.style.justifyContent = UITK.Justify.Center;
                iconWell.style.backgroundColor = new Color(0.028f, 0.028f, 0.028f, 0.96f);
                iconWell.style.borderTopLeftRadius = iconWell.style.borderTopRightRadius =
                    iconWell.style.borderBottomLeftRadius = iconWell.style.borderBottomRightRadius = 8;
                iconWell.style.borderTopWidth = iconWell.style.borderBottomWidth =
                    iconWell.style.borderLeftWidth = iconWell.style.borderRightWidth = 1f;
                iconWell.style.borderTopColor = iconWell.style.borderBottomColor =
                    iconWell.style.borderLeftColor = iconWell.style.borderRightColor = new Color(0.84f, 0.70f, 0.36f, 0.40f);
                var ic = CosmicUi.CreateInlineImageIcon(resIcon, 34f, "aurea_bank_icon");
                if (ic != null) iconWell.Add(ic);
                card.Add(iconWell);

                var infoCol = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                infoCol.style.flexGrow = 1;
                infoCol.style.flexShrink = 1;
                infoCol.style.minWidth = 180;
                infoCol.style.marginRight = 10;
                var titleLbl = new UITK.Label($"{resName}  ({ownedRes})") { pickingMode = UITK.PickingMode.Ignore };
                titleLbl.style.fontSize = 14.5f; titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold; titleLbl.style.color = TextLight;
                var rowLbl = new UITK.Label(AureaNexoLocalizationCatalog.GetBankRowText(lang, resName, r.BundleAmount, r.SellToBankSob, r.BuyFromBankSob)) { pickingMode = UITK.PickingMode.Ignore };
                rowLbl.style.fontSize = 11.5f; rowLbl.style.color = TextMuted; rowLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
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
                card.Add(infoCol);

                var captured = r;
                var btnRow = new UITK.VisualElement();
                btnRow.style.flexDirection = UITK.FlexDirection.Row;
                btnRow.style.flexWrap = UITK.Wrap.Wrap;
                btnRow.style.alignItems = UITK.Align.Center;
                btnRow.style.justifyContent = UITK.Justify.FlexEnd;
                btnRow.style.flexShrink = 0;
                btnRow.style.maxWidth = UITK.Length.Percent(100);

                var sellBtn = CreateOrnateActionButton(
                    AureaNexoLocalizationCatalog.GetBankSellButton(lang, r.BundleAmount, resName, r.SellToBankSob),
                    CosmicTheme.IconSovereignCoin3D, AureaModalButtonStyle.Button, EmeraldAccent,
                    () => ExecuteBankExchange(captured, sellToBank: true),
                    height: 36f, enabled: ownedRes >= r.BundleAmount, fontSize: 11.5f);
                sellBtn.style.flexShrink = 0;
                sellBtn.style.maxWidth = UITK.Length.Percent(100);
                btnRow.Add(sellBtn);

                var buyBtn = CreateOrnateActionButton(
                    AureaNexoLocalizationCatalog.GetBankBuyButton(lang, r.BundleAmount, resName, r.BuyFromBankSob),
                    resIcon, AureaModalButtonStyle.Button, GoldBright,
                    () => ExecuteBankExchange(captured, sellToBank: false),
                    height: 36f, enabled: storageAvailable && gold >= r.BuyFromBankSob, fontSize: 11.5f);
                buyBtn.style.flexShrink = 0;
                buyBtn.style.maxWidth = UITK.Length.Percent(100);
                btnRow.Add(buyBtn);

                card.Add(btnRow);
                _serviceModalContent.Add(card);
            }

            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetBankOpenCheckpointButton(lang), IconAureaBank,
                AureaModalButtonStyle.HeroButton, GoldBright, OpenCheckpointVaultModal, 38f));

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

        // ==================== 5. TAVERNA & GALE IMPERIAL ====================
        private void OpenImperialTavernModal()
        {
            GameLanguage lang = CityLanguage;
            int members = _session?.PlayerSquad != null ? _session.PlayerSquad.Count : 0;
            if (!BeginServiceModal(
                    ActiveServiceModalKind.ImperialTavern,
                    AureaNexoLocalizationCatalog.GetTavernModalTitle(lang),
                    "",
                    IconAureaTavern))
                return;

            var card = CreateOrnateCard(marginBottom: 12f);
            var bodyLbl = new UITK.Label(AureaNexoLocalizationCatalog.GetTavernBody(lang, members)) { pickingMode = UITK.PickingMode.Ignore };
            bodyLbl.style.fontSize = 14f; bodyLbl.style.color = TextLight; bodyLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
            card.Add(bodyLbl);
            _serviceModalContent.Add(card);

            _serviceModalContent.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetTavernOpenKitchenButton(lang), IconAureaTavern,
                AureaModalButtonStyle.Button, GoldBright, OpenKitchenCookingModal, height: 44f));
            _serviceModalContent.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetTavernRestButton(lang), IconAureaCheck,
                AureaModalButtonStyle.HeroButton, GoldBright, RestSquadAtImperialTavern, height: 46f));
            _serviceModalContent.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetTavernGoApothecaryButton(lang), IconAureaApothecary,
                AureaModalButtonStyle.Button, CyanAccent, () => TeleportToDistrict(AureaNexoDistrict.BoticaReliquiasCosmicas), height: 42f));

            ShowPreparedServiceModal();
        }

        private void RestSquadAtImperialTavern()
        {
            if (_session != null)
            {
                RecoverSquadAtTavern(_session.PlayerSquad);
                RecoverSquadAtTavern(_session.ReserveSquad);
                _session.NotifyStateChanged();
                _session.TryAutoPersistActiveCampaignSlot();
            }
            _unifiedCompactHud?.Refresh(_session);
            CloseServiceModal();
            ShowToast(AureaNexoLocalizationCatalog.GetTavernRestedToast(CityLanguage), 4.2f);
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
                {
                    u.DiedFromStarvationOrDehydration = false;
                    if (u.Hunger < SurvivalNeedsSystem.PostRewindSafeMinimum)
                        u.Hunger = SurvivalNeedsSystem.PostRewindSafeMinimum;
                    if (u.Thirst < SurvivalNeedsSystem.PostRewindSafeMinimum)
                        u.Thirst = SurvivalNeedsSystem.PostRewindSafeMinimum;
                }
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
                    AureaNexoLocalizationCatalog.GetContractRequirementLineLevel(lang, leaderLv, leaderLv),
                    IconAureaContracts))
                return;

            // Barra de renovacao com timer ao vivo e limite diario
            var renewRow = new UITK.VisualElement();
            renewRow.style.flexDirection = UITK.FlexDirection.Row;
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
                    if (TryRenewContractsBoard(nowUtc, out long rem, out bool cap))
                    {
                        ShowToast(AureaNexoLocalizationCatalog.GetContractRenewedToast(CityLanguage));
                    }
                    else
                    {
                        ShowToast(cap
                            ? AureaNexoLocalizationCatalog.GetContractRenewCapReachedButton(CityLanguage, _boardRefreshState.RefreshesUsedToday, AureaNexoHubRules.ContractBoardRefreshDailyCap)
                            : AureaNexoLocalizationCatalog.GetContractRenewCooldownButton(CityLanguage, AureaNexoLocalizationCatalog.GetFormatCooldown(CityLanguage, rem)));
                    }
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

                var headRow = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                headRow.style.flexDirection = UITK.FlexDirection.Row;
                headRow.style.alignItems = UITK.Align.Center;
                headRow.style.justifyContent = UITK.Justify.SpaceBetween;

                var leftHead = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                leftHead.style.flexDirection = UITK.FlexDirection.Row;
                leftHead.style.alignItems = UITK.Align.Center;
                var stIcon = CosmicUi.CreateInlineImageIcon(
                    c.Completed || validation.CanComplete ? IconAureaCheck : (c.Accepted ? IconAureaClock : IconAureaLock),
                    18f, "aurea_ctr_icon");
                if (stIcon != null) { stIcon.style.marginRight = 8; leftHead.Add(stIcon); }
                var tLbl = new UITK.Label($"{statusTag} {title}") { pickingMode = UITK.PickingMode.Ignore };
                tLbl.style.fontSize = 14f;
                tLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                tLbl.style.color = c.Completed ? EmeraldAccent : (validation.CanComplete ? GoldBright : TextLight);
                leftHead.Add(tLbl);
                headRow.Add(leftHead);

                var rewLbl = new UITK.Label($"+{c.RewardSob} SOB · +{c.RewardXp} XP · {factionName}") { pickingMode = UITK.PickingMode.Ignore };
                rewLbl.style.fontSize = 11.5f;
                rewLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                rewLbl.style.color = GoldAccent;
                headRow.Add(rewLbl);
                card.Add(headRow);

                var dLbl = new UITK.Label(desc) { pickingMode = UITK.PickingMode.Ignore };
                dLbl.style.fontSize = 12f; dLbl.style.color = TextMuted; dLbl.style.whiteSpace = UITK.WhiteSpace.Normal; dLbl.style.marginTop = 3;
                card.Add(dLbl);

                // Lista detalhada de requisitos (com icone PNG real check/lock)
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
                        reqBox.style.backgroundColor = new Color(0.025f, 0.025f, 0.025f, 0.86f);
                        reqBox.style.borderTopWidth = reqBox.style.borderBottomWidth =
                            reqBox.style.borderLeftWidth = reqBox.style.borderRightWidth = 1f;
                        reqBox.style.borderTopColor = reqBox.style.borderBottomColor =
                            reqBox.style.borderLeftColor = reqBox.style.borderRightColor = new Color(0.84f, 0.70f, 0.36f, 0.16f);
                        reqBox.style.borderTopLeftRadius = reqBox.style.borderTopRightRadius =
                            reqBox.style.borderBottomLeftRadius = reqBox.style.borderBottomRightRadius = 6;

                        if (!validation.CanComplete && c.Accepted)
                        {
                            var missHdr = new UITK.Label(AureaNexoLocalizationCatalog.GetContractRequirementsMissingHeader(lang)) { pickingMode = UITK.PickingMode.Ignore };
                            missHdr.style.fontSize = 10.5f; missHdr.style.color = CrimsonAccent; missHdr.style.unityFontStyleAndWeight = FontStyle.Bold;
                            reqBox.Add(missHdr);
                        }

                        for (int r = 0; r < reqList.Count; r++)
                        {
                            var item = reqList[r];
                            var rr = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
                            rr.style.flexDirection = UITK.FlexDirection.Row;
                            rr.style.alignItems = UITK.Align.Center;
                            rr.style.marginTop = 2;
                            var ri = CosmicUi.CreateInlineImageIcon(item.Met ? IconAureaCheck : IconAureaLock, 14f, "aurea_req_icon");
                            if (ri != null) { ri.style.marginRight = 6; rr.Add(ri); }
                            var rl = new UITK.Label(item.Text) { pickingMode = UITK.PickingMode.Ignore };
                            rl.style.fontSize = 11f;
                            rl.style.color = item.Met ? EmeraldAccent : new Color(1.00f, 0.76f, 0.56f, 1f);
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
                        height: 34f,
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
                            if (CompleteContract(captured.ContractId, out int totalLevelsGained))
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
                            OpenContractsModal();
                        },
                        height: 36f,
                        enabled: canTurnIn,
                        fontSize: 12f));
                }
                _serviceModalContent.Add(card);
            }

            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetContractOpenJournalButton(lang), IconAureaLyceum,
                AureaModalButtonStyle.Button, TextLight,
                () => { CloseServiceModal(); EnsureGameplayUi()?.ToggleJournal(_session, CurrentCityObjectiveText()); },
                38f));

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

        // ==================== 7. LICEU ASTRAL & ARQUIVO VIVO ====================
        private void OpenLyceumArchiveModal()
        {
            GameLanguage lang = CityLanguage;
            int planets = _session?.Galaxy?.Planets != null ? _session.Galaxy.Planets.Count : 11;
            int knownMonsters = _session?.Bestiary != null ? _session.Bestiary.DiscoveredCount : 0;
            if (!BeginServiceModal(
                    ActiveServiceModalKind.LyceumArchive,
                    AureaNexoLocalizationCatalog.GetLyceumModalTitle(lang),
                    "",
                    IconAureaLyceum))
                return;

            var card = CreateOrnateCard(marginBottom: 12f);
            var bodyLbl = new UITK.Label(AureaNexoLocalizationCatalog.GetLyceumBody(lang, planets, knownMonsters)) { pickingMode = UITK.PickingMode.Ignore };
            bodyLbl.style.fontSize = 14f; bodyLbl.style.color = TextLight; bodyLbl.style.whiteSpace = UITK.WhiteSpace.Normal;
            card.Add(bodyLbl);
            _serviceModalContent.Add(card);

            _serviceModalContent.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetLyceumOpenBestiaryButton(lang), IconAureaLyceum,
                AureaModalButtonStyle.HeroButton, GoldBright,
                () => { CloseServiceModal(); EnsureGameplayUi()?.ToggleBestiary(_session); }, height: 44f));
            _serviceModalContent.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetLyceumOpenJournalButton(lang), IconAureaContracts,
                AureaModalButtonStyle.Button, TextLight,
                () => { CloseServiceModal(); EnsureGameplayUi()?.ToggleJournal(_session, CurrentCityObjectiveText()); }, height: 42f));
            _serviceModalContent.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetLyceumOpenOverviewButton(lang), IconAureaTravel,
                AureaModalButtonStyle.Button, CyanAccent,
                () => { CloseServiceModal(); ToggleCosmicOverview(); }, height: 42f));
            _serviceModalContent.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetLyceumGoPlazaButton(lang), IconAureaPlanetHub,
                AureaModalButtonStyle.Button, TextLight,
                () => TeleportToDistrict(AureaNexoDistrict.AtrioDoSoberano), height: 42f));

            ShowPreparedServiceModal();
        }

        // ==================== 8. CIDADELA DO CONCLAVE (5 FACCOES + AVISO DE TREGUA) ====================
        private void OpenConclaveDiplomacyModal()
        {
            GameLanguage lang = CityLanguage;
            var briefs = AureaNexoHubRules.BuildConclaveFactionBriefs();
            if (!BeginServiceModal(
                    ActiveServiceModalKind.ConclaveDiplomacy,
                    AureaNexoLocalizationCatalog.GetConclaveModalTitle(lang),
                    AureaNexoLocalizationCatalog.GetConclaveIntro(lang),
                    IconAureaConclave))
                return;

            // Aviso oficial da Tregua Cosmica
            var truceCard = CreateOrnateCard(marginBottom: 10f, selected: 0.6f);
            truceCard.style.flexDirection = UITK.FlexDirection.Row;
            truceCard.style.alignItems = UITK.Align.Center;
            var truceIc = CosmicUi.CreateInlineImageIcon(IconAureaTruce, 30f, "aurea_truce_modal_ic");
            if (truceIc != null) { truceIc.style.marginRight = 10; truceCard.Add(truceIc); }
            var truceCol = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
            truceCol.style.flexGrow = 1;
            var trTitle = new UITK.Label(AureaNexoLocalizationCatalog.GetTruceNoticeTitle(lang)) { pickingMode = UITK.PickingMode.Ignore };
            trTitle.style.fontSize = 13f; trTitle.style.unityFontStyleAndWeight = FontStyle.Bold; trTitle.style.color = CyanAccent;
            var trBody = new UITK.Label(AureaNexoLocalizationCatalog.GetTruceNoticeBody(lang)) { pickingMode = UITK.PickingMode.Ignore };
            trBody.style.fontSize = 11.5f; trBody.style.color = TextLight; trBody.style.whiteSpace = UITK.WhiteSpace.Normal;
            truceCol.Add(trTitle); truceCol.Add(trBody);
            truceCard.Add(truceCol);
            _serviceModalContent.Add(truceCard);

            for (int i = 0; i < briefs.Count; i++)
            {
                var f = briefs[i];
                var card = CreateOrnateCard(marginBottom: 7f);
                var nm = new UITK.Label(AureaNexoLocalizationCatalog.GetFactionName(f.Faction, lang)) { pickingMode = UITK.PickingMode.Ignore };
                nm.style.fontSize = 14f; nm.style.unityFontStyleAndWeight = FontStyle.Bold; nm.style.color = GoldBright;
                var seat = new UITK.Label(AureaNexoLocalizationCatalog.GetFactionSeat(f.Faction, lang)) { pickingMode = UITK.PickingMode.Ignore };
                seat.style.fontSize = 11.5f; seat.style.color = CyanAccent; seat.style.whiteSpace = UITK.WhiteSpace.Normal;
                var spec = new UITK.Label(AureaNexoLocalizationCatalog.GetFactionSpecialty(f.Faction, lang)) { pickingMode = UITK.PickingMode.Ignore };
                spec.style.fontSize = 11.5f; spec.style.color = TextMuted; spec.style.whiteSpace = UITK.WhiteSpace.Normal;
                card.Add(nm); card.Add(seat); card.Add(spec);
                _serviceModalContent.Add(card);
            }

            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetConclaveOpenClanButton(lang), IconAureaConclave,
                AureaModalButtonStyle.HeroButton, GoldBright, OpenClanCitadelModal, 38f));
            _serviceModalFooter.Add(CreateOrnateActionButton(
                AureaNexoLocalizationCatalog.GetConclaveSaveVaultButton(lang), IconAureaBank,
                AureaModalButtonStyle.Button, CyanAccent, OpenCheckpointVaultModal, 38f));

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
