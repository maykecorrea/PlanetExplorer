using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Core.PvP;
using PlanetDiscover.Core.Quests;
using PlanetDiscover.Core.Security;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.TimeEvents;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Backend
{
    public enum GameModeState
    {
        FarmAndExplore = 0,
        TacticalCombat = 1,
        StarMap = 2,
        PvPArena = 3,
        OrbitalCombat = 4,
        FreeRoamArenaCombat = 5, // Arena Fechada Livre 360° (FFXI Semi Auto-Attack + MovePoints & Leis do FFT)
        SpaceFlight3D = 6        // Mapa Espacial 3D com Física Real 6-DOF (Nave-Mãe voando no Sistema Solar)
    }

    public class ActionResult
    {
        public bool Ok;
        public string Message;

        public static ActionResult Success(string msg) => new ActionResult { Ok = true, Message = msg };
        public static ActionResult Fail(string msg) => new ActionResult { Ok = false, Message = msg };
    }

    /// <summary>
    /// Snapshot autoritativo do Backend para o Header Bar (Vida %, Mana %, totais absolutos,
    /// 3 recursos planetários, Ouro e Relógio Mundial).
    /// </summary>
    public struct HudHeaderSnapshot
    {
        public string HeroName;
        public int HeroLevel;
        public int HpCurrent;
        public int HpMax;
        public float HpNormalized;
        public int HpPercentInt;
        public int MpCurrent;
        public int MpMax;
        public float MpNormalized;
        public int MpPercentInt;
        public int Metals;
        public int OrganicMatter;
        public int Minerals;
        public int Gold;
        public int CrystalDust;
        public int Hour;
        public int Minute;
        public int Second;
        public int Day;
        public PlanetaryDayPhase DayPhase;
        public string PlanetName;
        public bool SyncWithRealWorldClock;
    }

    /// <summary>
    /// Núcleo autoritativo de sessão do jogo (Back-End lógico):
    /// coordena Fazenda, Animais, Combate Tático RT, Modo História, Modo PvP (Local/Bot/Online),
    /// IA Monstros, Itens, Árvore de Classes/EXP/JP, Upgrades da Base, Exploração e Eventos.
    /// </summary>
    public class GameSession : IDisposable
    {
        private static readonly List<WeakReference<GameSession>> ActiveSessionRefs = new List<WeakReference<GameSession>>();
        private static readonly object SessionRelayLock = new object();
        private static bool _staticRelayRegistered;
        private volatile bool _disposed;
        public GalacticClock Clock { get; private set; }
        public SpecialEventsEngine Events { get; private set; }
        public InventorySystem Inventory { get; private set; }
        public LivestockSystem Livestock { get; private set; }
        public BaseUpgradeManager Upgrades { get; private set; }
        public ResourceMineSystem ResourceMine { get; private set; }

        /// <summary>Speed do herói (PlayerSquad[0]) · Ritmo de Colheita &amp; Mineração — mina e fazenda.</summary>
        public float HeroHarvestSpeedMultiplier => SpeedStatRules.LeaderHarvestMultiplier(PlayerSquad);

        /// <summary>Speed do herói (PlayerSquad[0]) · Fluxo de Movimento — velocidade de locomoção.</summary>
        public float HeroMovementSpeedMultiplier => SpeedStatRules.LeaderMovementMultiplier(PlayerSquad);
        public BarracksAndFleetSystem BarracksAndFleet { get; private set; }
        public HangarFleetManager Hangar { get; private set; }
        public MedicalBackpackState MedicalBackpack { get; private set; }
        public StarGalaxySystem Galaxy { get; private set; }
        public TradeDiplomacyEngine Trade { get; private set; }
        public StoryProgressState Story { get; private set; }
        public MainStoryChroniclesState MainStory { get; private set; }
        public Chapter01KharDunState Chapter01 { get; private set; }
        public bool IsInChapter01KharDun => Chapter01 != null && Chapter01.IsActive;
        private string _activeChapter01BattleTag = "";
        private float _chapter01ReturnWorldX;
        private float _chapter01ReturnWorldZ;
        public event Action<string> OnChapter01VideoCue;
        public event Action<int> OnChapter01StoneAmbushDropped;
        public SideQuestProgressState SideQuests { get; private set; }
        public DailyMissionBoardState DailyMissions { get; private set; }
        /// <summary>Último dia UTC sincronizado via GET /api/dailies/today.</summary>
        public string LastSyncedDailyUtcDay { get; private set; } = "";
        public BestiaryDiscoveryState Bestiary { get; private set; } = new BestiaryDiscoveryState();
        public event Action<string, string> OnBestiaryMonsterDiscovered;
        public TreasureChestProgressState TreasureChests { get; private set; } = new TreasureChestProgressState();
        public event Action<TreasureChestOpenResult> OnTreasureChestOpened;
        public event Action<TreasureChestWorldNode> OnSuperChestDropped;
        public KoorDwarfMerchantSystem KoorDwarfMerchant { get; private set; } = new KoorDwarfMerchantSystem();
        public List<NpcMerchantShop> CustomNpcShops = new List<NpcMerchantShop>();
        public WeaponEnchantProgressState WeaponEnchants { get; private set; } = new WeaponEnchantProgressState();
        public bool IsInsideMotherShip { get; private set; }
        public MotherShipDeckLevel ActiveMotherShipDeck { get; private set; } = MotherShipDeckLevel.Level2_EngineRoom;
        public PlayerJourneyProgressState Journey { get; private set; } = new PlayerJourneyProgressState();
        public AvatarCustomizationData Avatar { get; private set; } = new AvatarCustomizationData();
        public PlanetConquestManager PlanetConquest { get; private set; } = new PlanetConquestManager();
        public CosmicStoryCampaignProgressState CosmicStory { get; private set; } = new CosmicStoryCampaignProgressState();
        /// <summary>Quadro de contratos/recompensas espaciais diárias (compatível com saves v1–v8 via default seguro).</summary>
        public SpaceBountyBoardState SpaceBounties { get; set; } = new SpaceBountyBoardState();
        /// <summary>Progresso de descoberta de habitats e leitura de santuários de lore em mundos abertos.</summary>
        public HabitatDiscoveryProgress HabitatDiscovery { get; private set; } = new HabitatDiscoveryProgress();
        private PlanetConquestApiClient _planetConquestApi;
        private PlanetConquestUpgradeTimerApi _planetConquestTimerApi;
        private const float ColonySiegeEvaluationIntervalSeconds = 60f;
        private float _colonySiegeEvalAccumulator;
        /// <summary>Cliente HTTP offline-first para sincronização de Conquista Planetária (/api/conquest/*).</summary>
        public PlanetConquestApiClient PlanetConquestApi => _planetConquestApi ?? (_planetConquestApi = new PlanetConquestApiClient());
        /// <summary>Cliente HTTP auxiliar para timers em tempo real e cancelamento de upgrade de colônia.</summary>
        public PlanetConquestUpgradeTimerApi PlanetConquestTimerApi => _planetConquestTimerApi ?? (_planetConquestTimerApi = new PlanetConquestUpgradeTimerApi(PlanetConquestApi));

        /// <summary>Retorna o cliente compartilhado de Conquista Planetária alinhado ao <paramref name="baseUrl"/> ativo.</summary>
        public PlanetConquestApiClient GetOrCreateConquestApiClient(string baseUrl)
        {
            string raw = string.IsNullOrWhiteSpace(baseUrl)
                ? BackendEndpointConfig.ResolveApiBaseUrl()
                : baseUrl;
            string cleanBaseUrl = raw.Trim().TrimEnd('/');
            if (_planetConquestApi == null || !string.Equals(_planetConquestApi.BaseUrl, cleanBaseUrl, StringComparison.OrdinalIgnoreCase))
            {
                _planetConquestApi = new PlanetConquestApiClient(raw);
                _planetConquestTimerApi = new PlanetConquestUpgradeTimerApi(_planetConquestApi);
            }
            return _planetConquestApi;
        }
        private SpaceMissionsApiClient _spaceMissionsApi;
        /// <summary>Cliente HTTP offline-first para sincronização de Missões Espaciais (/api/space/*).</summary>
        public SpaceMissionsApiClient SpaceMissionsApi => _spaceMissionsApi ?? (_spaceMissionsApi = new SpaceMissionsApiClient());
        private StoryBackendHttpClient _storyBackendApi;
        /// <summary>Cliente HTTP offline-first para sincronização de História, Fases e Habitats (/api/story/*, /api/phases/*, /api/world/*).</summary>
        public StoryBackendHttpClient StoryBackendApi => _storyBackendApi ?? (_storyBackendApi = new StoryBackendHttpClient());
        /// <summary>Ato do Modo História Cósmico selecionado no Hangar para iniciar automaticamente ao decolar para o Espaço 3D.</summary>
        public string PendingCosmicStoryActId { get; set; } = "";
        public event Action<CosmicMissionCompletionEvent> OnCosmicMissionCompleted;
        public CosmicMissionCompletionEvent LastCosmicMissionCompletedEvent { get; private set; }
        public event Action<ColonyFoundingReward> OnPlanetConquestCompleted;
        public event Action<string, PlanetConquestStage> OnPlanetConquestStageChanged;
        public event Action<string, int> OnPlanetColonyUpgradeCompleted;
        public event Action<BaseModuleType, int> OnBaseModuleUpgradeCompleted;
        public bool LastConquestWasRepeatSkirmish { get; private set; }
        /// <summary>ID do General Arconde recém-derrotado na última vitória de conquista (vazio se já estava derrotado ou nenhum).</summary>
        public string LastConquestDefeatedNewGeneralId { get; private set; } = string.Empty;
        private string _activeHarvesterPlanetId;
        private float _activeHarvesterSuppressionSeconds;
        private bool _realtimeMiningDeliveredThisDay;
        public bool IsPlanetaryBaseUnlocked => Journey != null && Journey.IsPlanetaryBaseUnlocked;
        public bool CanAccessPlanetaryBase(bool devModeOverride = false) => IsPlanetaryBaseUnlocked || devModeOverride;
        public PlanetConquestRecord ActivePlanetConquestRecord =>
            PlanetConquest != null && ActivePlanet != null ? PlanetConquest.GetOrCreateRecord(ActivePlanet) : null;
        public bool IsActivePlanetConquered =>
            ActivePlanetConquestRecord != null && ActivePlanetConquestRecord.IsConquered;
        public KharDunCenarioCBossDilemmaState CenarioCBossDilemma { get; private set; } = new KharDunCenarioCBossDilemmaState();
        public Chapter01TrilogyProgressState Chapter01Trilogy { get; private set; } = new Chapter01TrilogyProgressState();
        public string VaelMoraProgressSerialized { get; private set; } = "";
        public string FerrumIXProgressSerialized { get; private set; } = "";
        public string NoZeroProgressSerialized { get; private set; } = "";
        public string MiragemProgressSerialized { get; private set; } = "";
        public string SelvaVyrProgressSerialized { get; private set; } = "";
        public string FendaDestrocosProgressSerialized { get; private set; } = "";
        public string EclipsePerpetuoProgressSerialized { get; private set; } = "";
        public string MarDeNevoaProgressSerialized { get; private set; } = "";
        public string CoracaoAnuProgressSerialized { get; private set; } = "";
        public string PlanetaryQuestsProgressSerialized { get; private set; } = "";
        private CosmicWorldFourLayerBackend _fourLayerBackend;
        public CosmicWorldFourLayerBackend FourLayerCosmos
        {
            get
            {
                if (_fourLayerBackend == null)
                {
                    _fourLayerBackend = new CosmicWorldFourLayerBackend();
                    if (!string.IsNullOrWhiteSpace(PlanetaryQuestsProgressSerialized))
                        _fourLayerBackend.LoadFromSaveString(PlanetaryQuestsProgressSerialized);
                }
                return _fourLayerBackend;
            }
        }
        public event Action<KharDunCenarioCBossDilemmaState> OnCenarioCSlowMoDilemmaStarted;
        public event Action<List<DialogueTurn>> OnDwarfShipGratitudeDialogueTriggered;
        public event Action<CenarioCDilemmaChoice, string> OnCenarioCDilemmaResolved;
        public event Action<string> OnCenarioCDilemmaTimedOutDeath;
        public string CampaignId { get; private set; } = Guid.NewGuid().ToString("N");
        public int ActiveSaveSlot { get; private set; }
        public string CurrentSaveSceneName { get; set; } = "";
        public string CurrentSaveLocationLabel { get; set; } = "Khar-Dûn";
        public string LastCheckpointSocketName { get; set; }
        public int LastCheckpointSaveSlot { get; private set; }
        /// <summary>
        /// Callback opcional registrado pelo controlador de cena 3D ativo (Khar-Dûn, Vael-Mora, Nave-Mãe, Áurea-Nexo)
        /// para sincronizar coordenadas reais (<see cref="HeroWorldX"/>, <see cref="HeroWorldZ"/>, <see cref="HeroYawDegrees"/>)
        /// e cena atual imediatamente antes de qualquer Save Game (manual ou Checkpoint por proximidade).
        /// </summary>
        public Action<GameSession> LiveWorldPoseSync { get; set; }
        /// <summary>
        /// Callback opcional registrado pelo controlador do Espaço 3D para capturar pose/velocidade/orientação/órbita/vitais
        /// da Nave-Mãe imediatamente antes de qualquer Save Game ou checkpoint em <see cref="GameModeState.SpaceFlight3D"/>.
        /// </summary>
        public Action<GameSession> LiveSpaceFlightPoseSync { get; set; }
        /// <summary>
        /// Flag estática cross-scene usada ao retomar um Save Game diretamente no Espaço 3D para pular o vídeo inicial de decolagem
        /// (espelha o padrão de <c>GameBootstrapController.PendingCrossSceneSpaceFlightLaunch</c>).
        /// </summary>
        public static bool PendingCrossSceneSpaceFlightSkipLaunchVideo;
        /// <summary>
        /// True imediatamente após carregar um Save Game (Continuar ou 4 Slots): instrui a próxima cena 3D
        /// a restaurar o herói na posição exata salva / Checkpoint em vez de reiniciar no spawn inicial do mapa.
        /// </summary>
        public bool PendingRestoreExactSavedPose { get; private set; }
        /// <summary>Chaves normalizadas dos planetas em que a 1ª entrada já disparou auto-save na campanha atual.</summary>
        public List<string> AutoSavedFirstEntryPlanets { get; private set; } = new List<string>();
        /// <summary>True quando a 1ª entrada da campanha no Modo Espacial 3D já disparou auto-save.</summary>
        public bool HasAutoSavedSpaceEntry { get; private set; }
        /// <summary>Estado 6-DOF/vitais da Nave-Mãe pendente de aplicação única após Load/Rewind de um save espacial.</summary>
        public SpaceFlightSaveSnapshot PendingRestoreSpaceFlightState { get; private set; }
        private SpaceFlightSaveSnapshot _capturedSpaceFlightState;
        public const int CosmicMapMinigameRequiredPieces = 5;
        /// <summary>IDs normalizados dos planetas de exploração colonizados no Modo Espaço (substitui _colonizedMockPlanets não salvo).</summary>
        public List<string> ColonizedExplorationPlanetIds { get; private set; } = new List<string>();
        /// <summary>IDs dos contratos concluídos em Áurea-Nexo por sessão/save (substitui HashSet estático vazando entre contas/saves).</summary>
        public List<string> CompletedAureaNexoContractIds { get; private set; } = new List<string>();
        /// <summary>Pedaços do Mapa Cósmico coletados no minigame de baús 5% (0..5).</summary>
        public int CosmicMapMinigamePiecesCollected { get; private set; }
        /// <summary>True quando 5/5 pedaços do Mapa Cósmico foram coletados e o Planeta Secreto (planet_secret_aether) foi desbloqueado.</summary>
        public bool SecretPlanetAetherUnlocked { get; private set; }
        /// <summary>IDs dos planetas secretos cuja reliquia do altar ja foi resgatada (evita farm infinito).</summary>
        public HashSet<string> SecretPlanetClaimedRelics { get; private set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>IDs dos planetas secretos cujo Guardiao ja foi derrotado e recompensado.</summary>
        public HashSet<string> SecretPlanetDefeatedGuardians { get; private set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>IDs dos Generais Arconde (gen_archon_*) derrotados em campanha/RTS.</summary>
        public HashSet<string> DefeatedArchonGeneralIds { get; private set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>IDs dos bosses cujo aviso de preparação de poções de buff já foi exibido na campanha atual.</summary>
        public HashSet<string> BossBuffWarningShownIds { get; private set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>IDs dos NPCs cuja primeira conversa já foi concluída na campanha atual.</summary>
        public HashSet<string> CompletedNpcFirstConversationIds { get; private set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Indica se o jogador ja visitou a Fortaleza Imperial Arconde (Scene_ArchonBase).</summary>
        public bool ArchonBaseVisited { get; private set; }
        /// <summary>IDs de planetas secretos descobertos no Mapa Estelar (isolado por conta/campanha, substitui PlayerPrefs global).</summary>
        public HashSet<string> StarMapSecretDiscoveries { get; private set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Preset preferido de ondas RTS (ex.: Balanced, Rush, Siege, AirSuperiority, HeroEscort).</summary>
        public string PreferredWavePreset { get; private set; } = "Balanced";
        /// <summary>Flags de conclusão dos enigmas multi-etapas das Fases 3–6 (Ferrum-IX, Nó-Zero, Miragem de Vidro, Selva Vyr).</summary>
        public Dictionary<string, bool> PhaseEnigmaSolvedFlags { get; private set; } =
            new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Vitals explícitos do último JSON carregado (Version 4+). Pode ser nulo em saves antigos.</summary>
        public List<PartyVitalSnapshot> LastLoadedPartyVitals { get; set; }
        private string _lastCheckpointPlainJson;
        private bool _allowCampaignDiskAutoCheckpointRewind;
        // Posição de mundo exata do instante do checkpoint (o JSON só guarda o tile inteiro HeroMapTile)
        private float _lastCheckpointWorldX, _lastCheckpointWorldZ;
        public bool HasCheckpointRewindSnapshot => !string.IsNullOrEmpty(_lastCheckpointPlainJson);
        public PvPRankingProfile PvPProfile { get; private set; }
        public int CrystalDust { get; set; } = 50;
        public CheckpointDiscSaveSystem CheckpointVault { get; private set; } = new CheckpointDiscSaveSystem();
        public GameLanguage ActiveLanguage { get; private set; } = GameLanguage.BR;
        public string ActiveAccountId { get; set; } = "DEFAULT_ACC";
        public string ActiveCheckpointSlot { get; set; } = "checkpoint_slot_1";
        private LocalJsonSaveRepository _saveRepository;
        private int _campaignEpoch;

        public void MarkPendingRestoreExactSavedPose() => PendingRestoreExactSavedPose = true;

        public bool ConsumePendingRestoreExactSavedPose()
        {
            bool pending = PendingRestoreExactSavedPose;
            PendingRestoreExactSavedPose = false;
            return pending;
        }

        public void UpdateLiveHeroPose(float worldX, float worldZ, float yawDegrees, string sceneName = null)
        {
            HeroWorldX = worldX;
            HeroWorldZ = worldZ;
            HeroYawDegrees = yawDegrees;
            HeroMapTile = new TileCoord((int)Math.Round(worldX), (int)Math.Round(worldZ));
            if (!string.IsNullOrWhiteSpace(sceneName))
                CurrentSaveSceneName = sceneName.Trim();
        }

        public void RestoreActiveMotherShipDeck(MotherShipDeckLevel deck)
        {
            ActiveMotherShipDeck = deck;
        }

        public void RestoreAutoSavedSpaceEntry(bool hasAutoSaved)
        {
            HasAutoSavedSpaceEntry = hasAutoSaved;
        }

        public void RestoreIsInsideMotherShip(bool isInside)
        {
            IsInsideMotherShip = isInside;
        }

        public void CaptureSpaceFlightState(SpaceFlightSaveSnapshot snapshot)
        {
            _capturedSpaceFlightState = snapshot != null ? snapshot.Clone() : null;
        }

        public SpaceFlightSaveSnapshot GetCapturedSpaceFlightStateForSave()
        {
            if (CurrentMode != GameModeState.SpaceFlight3D || _capturedSpaceFlightState == null)
                return null;
            return _capturedSpaceFlightState.Clone();
        }

        public void StagePendingSpaceFlightState(SpaceFlightSaveSnapshot snapshot)
        {
            if (snapshot == null)
            {
                ClearPendingSpaceFlightState();
                return;
            }
            var copy = snapshot.Clone();
            PendingRestoreSpaceFlightState = copy;
            _capturedSpaceFlightState = copy.Clone();
        }

        public SpaceFlightSaveSnapshot ConsumePendingSpaceFlightState()
        {
            var pending = PendingRestoreSpaceFlightState;
            PendingRestoreSpaceFlightState = null;
            return pending;
        }

        public void ClearPendingSpaceFlightState()
        {
            PendingRestoreSpaceFlightState = null;
            _capturedSpaceFlightState = null;
        }

        public string EnsureCampaignId()
        {
            if (string.IsNullOrWhiteSpace(CampaignId))
                CampaignId = Guid.NewGuid().ToString("N");
            return CampaignId;
        }

        public void BindActiveSaveSlot(int slotIndex)
        {
            if (slotIndex >= 1 && slotIndex <= LocalJsonSaveRepository.TotalManualSaveSlots)
                ActiveSaveSlot = slotIndex;
        }

        public void RestoreCampaignIdentity(string campaignId, int activeSaveSlot, string sceneName)
        {
            _campaignEpoch++;
            CampaignId = string.IsNullOrWhiteSpace(campaignId) ? Guid.NewGuid().ToString("N") : campaignId.Trim();
            if (activeSaveSlot >= 1 && activeSaveSlot <= LocalJsonSaveRepository.TotalManualSaveSlots)
                ActiveSaveSlot = activeSaveSlot;
            if (!string.IsNullOrWhiteSpace(sceneName))
                CurrentSaveSceneName = sceneName.Trim();
            BarracksAndFleet?.SyncStructureLevels(Upgrades);
        }

        /// <summary>
        /// Isola completamente uma nova campanha ou troca de conta: gera novo CampaignId e descarta
        /// qualquer snapshot/checkpoint e progresso em memória de jogos anteriores!
        /// Preserva <see cref="ActiveLanguage"/>, configurações de áudio/vídeo externas e <see cref="PvPProfile"/> (se online).
        /// </summary>
        public void ResetCampaignIdentityForNewGame()
        {
            _campaignEpoch++;
            CampaignId = Guid.NewGuid().ToString("N");
            ActiveSaveSlot = 0;
            LastCheckpointSaveSlot = 0;
            LastCheckpointSocketName = "";
            CurrentSaveSceneName = "";
            CurrentSaveLocationLabel = "Khar-Dûn";
            PendingRestoreExactSavedPose = false;
            HasAutoSavedSpaceEntry = false;
            ClearPendingSpaceFlightState();
            PendingCrossSceneSpaceFlightSkipLaunchVideo = false;
            if (AutoSavedFirstEntryPlanets == null) AutoSavedFirstEntryPlanets = new List<string>();
            else AutoSavedFirstEntryPlanets.Clear();
            if (ColonizedExplorationPlanetIds == null) ColonizedExplorationPlanetIds = new List<string>();
            else ColonizedExplorationPlanetIds.Clear();
            if (CompletedAureaNexoContractIds == null) CompletedAureaNexoContractIds = new List<string>();
            else CompletedAureaNexoContractIds.Clear();
            CosmicMapMinigamePiecesCollected = 0;
            SecretPlanetAetherUnlocked = false;
            Galaxy?.SetSecretPlanetAetherUnlocked(false);
            if (SecretPlanetClaimedRelics == null) SecretPlanetClaimedRelics = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            else SecretPlanetClaimedRelics.Clear();
            if (SecretPlanetDefeatedGuardians == null) SecretPlanetDefeatedGuardians = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            else SecretPlanetDefeatedGuardians.Clear();
            if (DefeatedArchonGeneralIds == null) DefeatedArchonGeneralIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            else DefeatedArchonGeneralIds.Clear();
            if (BossBuffWarningShownIds == null) BossBuffWarningShownIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            else BossBuffWarningShownIds.Clear();
            if (CompletedNpcFirstConversationIds == null) CompletedNpcFirstConversationIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            else CompletedNpcFirstConversationIds.Clear();
            ArchonBaseVisited = false;
            if (StarMapSecretDiscoveries == null) StarMapSecretDiscoveries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            else StarMapSecretDiscoveries.Clear();
            PreferredWavePreset = "Balanced";
            if (PhaseEnigmaSolvedFlags == null) PhaseEnigmaSolvedFlags = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            else PhaseEnigmaSolvedFlags.Clear();
            _lastCheckpointPlainJson = null;
            _allowCampaignDiskAutoCheckpointRewind = false;
            _lastCheckpointWorldX = 0f;
            _lastCheckpointWorldZ = 0f;
            LastLoadedPartyVitals = null;
            LastDeathRewindReport = null;

            // Preserva ActiveLanguage, configurações de áudio/vídeo externas e PvPProfile (se conta online).
            bool preservePvPProfile = VpsAccountBackend.ActiveBackend != null && VpsAccountBackend.ActiveBackend.IsOnline;
            if (!preservePvPProfile && PvPProfile == null)
                PvPProfile = new PvPRankingProfile { PlayerId = "p_" + (Galaxy != null ? Galaxy.GalaxySeed : 7742), DisplayName = "Kael" };

            Events = new SpecialEventsEngine();
            Inventory = new InventorySystem();
            EnsureStarterMountsOwned();
            CrystalDust = 50;
            Stamina = 100;
            MaxStamina = 100;
            Upgrades = new BaseUpgradeManager();
            ResourceMine = new ResourceMineSystem();
            Livestock = new LivestockSystem();
            BarracksAndFleet = new BarracksAndFleetSystem();
            MedicalBackpack = new MedicalBackpackState();
            TreasureChests = new TreasureChestProgressState();
            KoorDwarfMerchant = new KoorDwarfMerchantSystem();
            CustomNpcShops = new List<NpcMerchantShop>();
            Chapter01 = new Chapter01KharDunState();
            _activeChapter01BattleTag = "";
            _chapter01ReturnWorldX = 0f;
            _chapter01ReturnWorldZ = 0f;
            WeaponEnchants = new WeaponEnchantProgressState();
            Avatar = new AvatarCustomizationData();

            HeroMapTile = new TileCoord(0, 0);
            HeroFacing = Facing4.South;
            HeroWorldX = 0f;
            HeroWorldZ = 0f;
            HeroYawDegrees = 180f;
            IsMounted = false;
            ActiveMountMode = MountTravelMode.GroundHover;

            CurrentMode = GameModeState.FarmAndExplore;
            ArenaCombat = null;
            ArenaLeaderUnitId = null;
            ArenaSelectedTargetId = null;
            IsArenaVictoryBeatActive = false;
            ArenaVictoryBeatRemaining = 0f;
            PendingArenaVictoryRewards = null;
            PendingArenaVictorySuperChestDropped = false;
            _arenaVictoryModalDispatched = false;
            _arenaFlushedLogCount = 0;
            ActivePvPMatch = null;
            _isStoryBossEncounter = false;
            _activeStoryEncounterStance = ChapterConsequenceStance.None;

            CosmicStory = new CosmicStoryCampaignProgressState();
            PendingCosmicStoryActId = "";
            LastCosmicMissionCompletedEvent = null;
            DailyMissions = new DailyMissionBoardState();
            LastSyncedDailyUtcDay = "";
            SpaceBounties = new SpaceBountyBoardState();
            SpaceBounties.EnsureInitialized();
            HabitatDiscovery = new HabitatDiscoveryProgress();
            Hangar = new HangarFleetManager();
            if (Galaxy != null)
                Galaxy.ResetShipAndOrbitForNewCampaign();
            Bestiary = new BestiaryDiscoveryState();
            Trade = new TradeDiplomacyEngine();
            PlanetConquest?.ResetForNewCampaign(Galaxy);
            ActiveMotherShipDeck = MotherShipDeckLevel.Level2_EngineRoom;
            ActiveOrbitalBattle = null;
            _orbitalOutcomeApplied = false;
            IsInsideMotherShip = false;
            VaelMoraProgressSerialized = "";
            FerrumIXProgressSerialized = "";
            NoZeroProgressSerialized = "";
            MiragemProgressSerialized = "";
            SelvaVyrProgressSerialized = "";
            FendaDestrocosProgressSerialized = "";
            EclipsePerpetuoProgressSerialized = "";
            MarDeNevoaProgressSerialized = "";
            CoracaoAnuProgressSerialized = "";
            PlanetaryQuestsProgressSerialized = "";
            _fourLayerBackend = null;
            Story = new StoryProgressState();
            MainStory = new MainStoryChroniclesState();
            SideQuests = new SideQuestProgressState();
            CenarioCBossDilemma = new KharDunCenarioCBossDilemmaState();
            Chapter01Trilogy = new Chapter01TrilogyProgressState();

            if (Journey != null)
            {
                Journey.HeroCreated = false;
                Journey.PrologueCompleted = false;
                Journey.Chapter01Completed = false;
                Journey.Chapter02Completed = false;
                Journey.Chapter03Completed = false;
                Journey.Chapter04Completed = false;
                Journey.Chapter05Completed = false;
                Journey.Chapter06Completed = false;
                Journey.Chapter07Completed = false;
                Journey.Chapter08Completed = false;
                Journey.Chapter09Completed = false;
                Journey.Chapter10Completed = false;
                Journey.EpilogueCompleted = false;
                Journey.CosmicAct01Completed = false;
                Journey.CosmicAct02Completed = false;
                Journey.CosmicAct03Completed = false;
                Journey.CosmicAct04Completed = false;
                Journey.CosmicAct05Completed = false;
                Journey.CosmicAct06Completed = false;
                Journey.CosmicAct07Completed = false;
                Journey.CosmicAct08Completed = false;
                Journey.CosmicAct09Completed = false;
                Journey.CosmicAct10Completed = false;
                Journey.MotherShipDiscovered = false;
                Journey.MotherShipUnlocked = false;
                Journey.MotherShipQuestTalkedToDwarf = false;
                Journey.MotherShipQuestClickedWarpDrive = false;
                Journey.MotherShipQuestCookedFirstDish = false;
                Journey.MotherShipQuestOpenedShipSelector = false;
                Journey.MotherShipQuestEquippedShipItem = false;
                Journey.MotherShipQuestLaunchedFromBridge = false;
                Journey.Planet2Discovered = false;
                Journey.TerraNovaDiscovered = false;
                Journey.TerraNovaMissionUnlocked = false;
                Journey.DwarfForgeMission = DwarfForgeMissionStage.NotStarted;
                Journey.CurrentStage = PlayerJourneyStage.Prologue;
                if (Journey.DiscoveredRadarBodyIds != null) Journey.DiscoveredRadarBodyIds.Clear();
                else Journey.DiscoveredRadarBodyIds = new List<string>();
                if (Journey.ConqueredPlanetIds != null) Journey.ConqueredPlanetIds.Clear();
                else Journey.ConqueredPlanetIds = new List<string>();
                Journey.FirstPlanetConquered = false;
            }

            PlanetGrids.Clear();
            PlayerSquad.Clear();
            ReserveSquad.Clear();
            Party = new PartyGroupState();
            BindInventoryEvents();
            SeedStarterState();
            SurvivalNeedsSystem.EnsureSquadCompanionsSatiated(PlayerSquad, ReserveSquad);
            KoorDwarfMerchant?.EnsureCuratedStockForCosmicDay(Clock != null ? Clock.CosmicCycleDay : 0);
            DailyMissionSystem.EnsureBoardForDay(DailyMissions, Clock != null ? Clock.Day : 1, Galaxy != null ? Galaxy.GalaxySeed : 7742);
            RecalculateInventoryMaxWeight();
            Combat = new TacticalCombatEngine(ActiveGrid, Rng);
            StoryBackendApi.ClearPendingQueue();
            _colonySiegeEvalAccumulator = 0f;
            ClearLocalConquestPendingQueue();
            CheckpointVault?.ResetTransientCheckpointState();
        }

        /// <summary>
        /// Solicita reset de progresso de campanha no servidor (POST /api/story/reset) quando autenticado online.
        /// Offline-first: se offline ou fora de PlayMode, responde imediatamente com Status 0 sem lançar exceção.
        /// </summary>
        public void ResetCampaignOnlineAsync(Action<VpsResult<StoryResetResponseDto>> onDone = null, string campaignId = null)
        {
            try
            {
                ClearLocalConquestPendingQueue();
                if (!UnityEngine.Application.isPlaying)
                {
                    onDone?.Invoke(new VpsResult<StoryResetResponseDto> { Status = 0, Body = null });
                    return;
                }
                var backend = VpsAccountBackend.ActiveBackend;
                if (backend == null || !backend.IsOnline || string.IsNullOrWhiteSpace(backend.ActivePlayToken))
                {
                    onDone?.Invoke(new VpsResult<StoryResetResponseDto> { Status = 0, Body = null });
                    return;
                }
                StoryBackendApi.ClearPendingQueue();
                if (TryResolveConquestBackend(out var conquestClient, out string conquestToken, out string conquestAccountId))
                {
                    int conquestEpoch = _campaignEpoch;
                    conquestClient.ResetConquestState(conquestToken, conquestAccountId, blocking: false, resetRes =>
                    {
                        if (_disposed || conquestEpoch != _campaignEpoch) return;
                        if (resetRes == null || !resetRes.Ok)
                        {
                            string err = resetRes?.Body?.error ?? resetRes?.Body?.code ?? (resetRes != null ? $"HTTP {resetRes.Status}" : "sem resposta");
                            UnityEngine.Debug.LogWarning("[PlanetConquest] ResetConquestState falhou: " + err);
                            if (resetRes == null || resetRes.Status == 401 || PlanetConquestApiClient.IsTransientHttpStatus(resetRes.Status))
                                EnqueueTransientConquestOp(conquestClient, conquestAccountId, PlanetConquestApiClient.CreateResetPendingOp(conquestAccountId));
                        }
                    });
                }
                var body = new StoryResetBody
                {
                    accountId = ActiveAccountId ?? "",
                    campaignId = string.IsNullOrWhiteSpace(campaignId) ? EnsureCampaignId() : campaignId.Trim()
                };
                StoryBackendApi.ResetStoryCampaign(backend.ActivePlayToken, body, blocking: false, onDone);
            }
            catch
            {
                onDone?.Invoke(new VpsResult<StoryResetResponseDto> { Status = 0, Body = null });
            }
        }

        /// <summary>
        /// Exclui a conta autenticada via <see cref="VpsAccountApiClient.DeleteAccountAsync"/> (DELETE /api/account).
        /// Em sucesso, encerra a sessão local ativa via <see cref="VpsAccountBackend.SignOut"/>.
        /// </summary>
        public void DeleteAccountAsync(string password, Action<VpsResult<VpsAuthResponseDto>> onDone = null)
        {
            var backend = VpsAccountBackend.ActiveBackend;
            if (backend == null || !backend.IsOnline || string.IsNullOrWhiteSpace(backend.ActivePlayToken))
            {
                onDone?.Invoke(new VpsResult<VpsAuthResponseDto> { Status = 0, Body = null });
                return;
            }
            string prevRemoteAccountId = backend.ActiveRemoteAccountId;
            var api = new VpsAccountApiClient(backend.ActiveApiBaseUrl, new UnityWebRequestVpsTransport());
            DeleteAccountAsync(api, backend.ActivePlayToken, password, res =>
            {
                if (res != null && res.Ok && res.Body != null && res.Body.ok)
                {
                    ClearLocalConquestPendingQueue(prevRemoteAccountId);
                    backend.SignOut();
                }
                onDone?.Invoke(res);
            });
        }

        /// <summary>Overload testável de <see cref="DeleteAccountAsync(string, Action{VpsResult{VpsAuthResponseDto}})"/>.</summary>
        public void DeleteAccountAsync(VpsAccountApiClient api, string token, string password, Action<VpsResult<VpsAuthResponseDto>> onDone = null)
        {
            if (api == null || string.IsNullOrWhiteSpace(token))
            {
                onDone?.Invoke(new VpsResult<VpsAuthResponseDto> { Status = 0, Body = null });
                return;
            }
            api.DeleteAccountAsync(token, password, res =>
            {
                if (res != null && res.Ok && res.Body != null && res.Body.ok)
                    ClearLocalConquestPendingQueue();
                onDone?.Invoke(res);
            });
        }

        public const int MaxActivePartySize = 5;
        public List<CombatUnitState> PlayerSquad { get; } = new List<CombatUnitState>();
        /// <summary>Personagens recrutados em reserva (OFF): podem ser editados livremente e trocados com os até 5 ativos do grupo.</summary>
        public List<CombatUnitState> ReserveSquad { get; } = new List<CombatUnitState>();
        public PartyGroupState Party { get; private set; }
        public TacticalCombatEngine Combat { get; private set; }
        public RealTimeTacticalCombatEngine ArenaCombat { get; private set; }
        public bool IsWhiteboxSandboxArena => CurrentMode == GameModeState.FreeRoamArenaCombat && ArenaCombat?.TerrainMap != null && ArenaCombat.TerrainMap.IsWhiteboxSandbox;
        public string ArenaLeaderUnitId { get; private set; }
        public string ArenaSelectedTargetId { get; private set; }
        public bool IsArenaVictoryBeatActive { get; private set; }
        public float ArenaVictoryBeatRemaining { get; private set; }
        public BattleEndRewards PendingArenaVictoryRewards { get; private set; }
        public bool PendingArenaVictorySuperChestDropped { get; private set; }
        public event Action<BattleEndRewards, bool> OnArenaVictoryReady;
        /// <summary>Quando true (cena 3D ativa), combates táticos/Arena dropam SOB e itens no chão em vez de creditar direto.</summary>
        public bool DropCombatLootToWorldGround { get; set; }
        public event Action<int, List<RolledDropResult>> OnWorldMonsterLootDropped;
        public void NotifyStateChanged() => OnStateChanged?.Invoke();
        private bool _arenaVictoryModalDispatched;
        private int _arenaFlushedLogCount;
        public OrbitalBattleSimulation ActiveOrbitalBattle { get; private set; }
        public PvPMatchContext ActivePvPMatch { get; private set; }
        public GameModeState CurrentMode { get; set; } = GameModeState.FarmAndExplore;

        public int Stamina = 100;
        public int MaxStamina = 100;

        public TileCoord HeroMapTile = new TileCoord(0, 0);
        public Facing4 HeroFacing = Facing4.South;
        public float HeroWorldX;
        public float HeroWorldZ;
        public float HeroYawDegrees = 180f;

        /// <summary>True when the hero is currently riding a dual-mode ANU mount.</summary>
        public bool IsMounted { get; private set; }
        /// <summary>Active travel mode while mounted (GroundHover or Flight).</summary>
        public MountTravelMode ActiveMountMode { get; private set; } = MountTravelMode.GroundHover;
        /// <summary>Canonical ID of the equipped mount, falling back to DefaultStarterMountId when empty or unknown.</summary>
        public string EquippedMountId
        {
            get
            {
                string raw = Inventory?.EquippedMountId;
                return MountCatalog.Get(raw)?.Id ?? MountCatalog.DefaultStarterMountId;
            }
        }
        /// <summary>Active mount speed in meters/sec (0 while dismounted).</summary>
        public float ActiveMountSpeedMetersPerSec =>
            IsMounted ? MountCatalog.ResolveSpeedMetersPerSec(MountCatalog.GetOrDefault(EquippedMountId), ActiveMountMode) : 0f;
        /// <summary>Active mount target altitude/hover height in meters (0 while dismounted).</summary>
        public float ActiveMountAltitudeMeters =>
            IsMounted ? MountCatalog.ResolveAltitudeMeters(MountCatalog.GetOrDefault(EquippedMountId), ActiveMountMode) : 0f;

        private float _mountCombatLockRemaining;
        private int _lastMountCombatStepFrame = -1;
        /// <summary>Remaining seconds during which mounting is blocked due to recent combat.</summary>
        public float MountCombatLockRemainingSeconds => _mountCombatLockRemaining;
        /// <summary>True when mounting is blocked by the combat lock timer or an active combat mode.</summary>
        public bool IsMountBlockedByCombat =>
            _mountCombatLockRemaining > 0f || CurrentMode == GameModeState.TacticalCombat || CurrentMode == GameModeState.PvPArena;
        /// <summary>Calculated knock-off probability (0..1) from the most recent knock-off event.</summary>
        public float LastMountKnockOffChance01 { get; private set; }
        /// <summary>Damage amount that caused the most recent knock-off event.</summary>
        public int LastMountKnockOffDamage { get; private set; }
        /// <summary>Fired when attempting to mount is rejected (reason, remaining combat lock seconds).</summary>
        public event Action<MountBlockReason, float> OnMountActionBlocked;
        /// <summary>Fired when the hero is knocked off a mount by incoming damage (damage, maxHp, chance01).</summary>
        public event Action<int, int, float> OnKnockedOffMount;

        /// <summary>Starts or refreshes the mount combat lock timer without spamming state-changed events.</summary>
        public void NotifyHeroEnteredCombat(float lockSeconds = MountCombatRules.CombatLockSeconds)
        {
            bool wasLocked = _mountCombatLockRemaining > 0f;
            _mountCombatLockRemaining = MountCombatRules.RefreshCombatLock(_mountCombatLockRemaining, lockSeconds);
            if (!wasLocked && _mountCombatLockRemaining > 0f)
                NotifyStateChanged();
        }

        /// <summary>Clears the mount combat lock timer and knock-off telemetry.</summary>
        public void ClearMountCombatLock()
        {
            bool wasLocked = _mountCombatLockRemaining > 0f;
            _mountCombatLockRemaining = 0f;
            _lastMountCombatStepFrame = -1;
            LastMountKnockOffChance01 = 0f;
            LastMountKnockOffDamage = 0;
            if (wasLocked)
                NotifyStateChanged();
        }

        private static int TryResolveUnityFrameCount()
        {
            try
            {
                if (UnityEngine.Application.isPlaying)
                    return UnityEngine.Time.frameCount;
            }
            catch
            {
                // Ignora quando chamado fora de runtime Unity (testes unitários puros/headless).
            }

            return -1;
        }

        /// <summary>Advances the mount combat lock timer at most once per Unity frame in Play Mode.</summary>
        public void StepMountCombatLock(float deltaSeconds)
        {
            int frame = TryResolveUnityFrameCount();
            if (frame >= 0 && frame == _lastMountCombatStepFrame)
                return;
            if (frame >= 0)
                _lastMountCombatStepFrame = frame;

            float prev = _mountCombatLockRemaining;
            _mountCombatLockRemaining = MountCombatRules.StepCombatLock(prev, deltaSeconds);
            if (prev > 0f && _mountCombatLockRemaining <= 0f)
                NotifyStateChanged();
        }

        /// <summary>Applies combat lock on hero damage and optionally rolls to knock the hero off an active mount.</summary>
        public bool NotifyHeroDamagedAndRollMountKnockOff(int damage, int maxHp, bool allowKnockOff = true, double? rollOverride01 = null)
        {
            if (damage <= 0)
                return false;

            NotifyHeroEnteredCombat(MountCombatRules.CombatLockSeconds);
            if (!IsMounted || !allowKnockOff)
                return false;

            var def = MountCatalog.GetOrDefault(EquippedMountId);
            float chance = MountCombatRules.ComputeKnockOffChance01(damage, maxHp, def.Archetype, ActiveMountMode);
            double roll = rollOverride01.HasValue
                ? rollOverride01.Value
                : (LootRng != null ? LootRng.NextDouble() : (Rng != null ? Rng.NextDouble() : 0.5));

            if (MountCombatRules.ShouldKnockOff(chance, roll))
            {
                LastMountKnockOffChance01 = chance;
                LastMountKnockOffDamage = damage;
                IsMounted = false;
                ActiveMountMode = MountTravelMode.GroundHover;
                _mountCombatLockRemaining = MountCombatRules.RefreshCombatLock(_mountCombatLockRemaining, MountCombatRules.CombatLockSeconds);
                OnKnockedOffMount?.Invoke(damage, maxHp, chance);
                NotifyStateChanged();
                return true;
            }

            return false;
        }

        private static bool ContainsMountId(List<string> list, string mountId)
        {
            if (list == null || string.IsNullOrEmpty(mountId)) return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], mountId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /// <summary>Unlocks all 4 ANU mounts in Inventory.OwnedMountIds (0 kg, 0 bag slots) and initializes EquippedMountId if empty.</summary>
        public void EnsureStarterMountsOwned()
        {
            if (Inventory == null) return;
            if (Inventory.OwnedMountIds == null)
                Inventory.OwnedMountIds = new List<string>();

            var allMounts = MountCatalog.All;
            for (int i = 0; i < allMounts.Count; i++)
            {
                var def = allMounts[i];
                if (def == null || string.IsNullOrEmpty(def.Id)) continue;
                if (!ContainsMountId(Inventory.OwnedMountIds, def.Id))
                    Inventory.OwnedMountIds.Add(def.Id);
            }

            if (string.IsNullOrWhiteSpace(Inventory.EquippedMountId) || MountCatalog.Get(Inventory.EquippedMountId) == null)
                Inventory.EquippedMountId = MountCatalog.DefaultStarterMountId;
        }

        /// <summary>Validates mountId in MountCatalog, ensures ownership, sets EquippedMountId, and notifies listeners.</summary>
        public bool EquipMount(string mountId)
        {
            var def = MountCatalog.Get(mountId);
            if (def == null)
                return false;

            EnsureStarterMountsOwned();
            if (Inventory == null)
                return false;

            if (!ContainsMountId(Inventory.OwnedMountIds, def.Id))
                Inventory.OwnedMountIds.Add(def.Id);

            Inventory.EquippedMountId = def.Id;
            NotifyStateChanged();
            return true;
        }

        private string TryResolveActiveSceneName()
        {
            try
            {
                if (UnityEngine.Application.isPlaying)
                {
                    var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                    if (activeScene.IsValid() && !string.IsNullOrWhiteSpace(activeScene.name))
                        return activeScene.name;
                }
            }
            catch
            {
                // Ignora quando chamado fora de runtime Unity (testes unitários puros/headless).
            }

            return string.IsNullOrWhiteSpace(CurrentSaveSceneName) ? null : CurrentSaveSceneName;
        }

        /// <summary>Mounts or dismounts the hero, rejecting mount activation in disallowed scenes or combat.</summary>
        public bool SetMounted(bool mounted, string sceneName = null)
        {
            if (mounted)
            {
                string effectiveScene = string.IsNullOrWhiteSpace(sceneName)
                    ? TryResolveActiveSceneName()
                    : sceneName;
                if (!string.IsNullOrWhiteSpace(effectiveScene) && !MountCatalog.IsMountAllowedInScene(effectiveScene))
                {
                    OnMountActionBlocked?.Invoke(MountBlockReason.SceneDisallowed, 0f);
                    return false;
                }

                if (IsMountBlockedByCombat)
                {
                    OnMountActionBlocked?.Invoke(MountBlockReason.InCombat, _mountCombatLockRemaining);
                    return false;
                }
            }

            EnsureStarterMountsOwned();
            IsMounted = mounted;
            if (!mounted)
                ActiveMountMode = MountTravelMode.GroundHover;

            NotifyStateChanged();
            return true;
        }

        /// <summary>Toggles mounted state in the given scene.</summary>
        public bool ToggleMount(string sceneName = null) => SetMounted(!IsMounted, sceneName);

        /// <summary>Flips between GroundHover and Flight while mounted.</summary>
        public bool ToggleMountTravelMode()
        {
            if (!IsMounted)
                return false;

            ActiveMountMode = ActiveMountMode == MountTravelMode.GroundHover
                ? MountTravelMode.Flight
                : MountTravelMode.GroundHover;
            NotifyStateChanged();
            return true;
        }

        public readonly Dictionary<string, WorldGrid3D> PlanetGrids = new Dictionary<string, WorldGrid3D>();
        public readonly List<string> RecentLogs = new List<string>();
        public readonly Random Rng;
        /// <summary>
        /// Gerador aleatório de alta entropia exclusivo para drops de Chefes, monstros e baús:
        /// não fica travado na semente fixa <c>7742</c> do mapa nem repete a mesma sequência após recarregar checkpoint.
        /// </summary>
        public Random LootRng { get; private set; }

        private static Random CreateEntropicLootRng()
        {
            int seed = unchecked(
                Environment.TickCount * 397
                ^ Guid.NewGuid().GetHashCode()
                ^ (int)(DateTime.UtcNow.Ticks & 0x7FFFFFFF));
            return new Random(seed);
        }

        public void ReseedLootRng() => LootRng = CreateEntropicLootRng();

        private bool _isStoryBossEncounter;
        private ChapterConsequenceStance _activeStoryEncounterStance = ChapterConsequenceStance.None;

        public WorldGrid3D ActiveGrid => GetOrCreateGrid(Galaxy.GetCurrentPlanet());
        public WorldGrid3D ActiveCombatOrSurfaceGrid =>
            CurrentMode == GameModeState.PvPArena && ActivePvPMatch != null ? ActivePvPMatch.ArenaGrid : ActiveGrid;
        public PlanetNode ActivePlanet => Galaxy.GetCurrentPlanet();

        public event Action<string> OnLogAdded;
        public event Action OnStateChanged;
        public event Action<PvPActionPayload> OnLocalPvPActionGenerated;
        public event Action<bool> OnOnlinePvPMatchEnded;
        public event Action<string, string> OnPotionBuffApplied; // (unitId, vfxSkillId)
        public event Action<CombatUnitState, int> OnUnitLeveledUp;
        public event Action<InventoryRejectReason, string, GameLanguage> OnInventoryOverloaded;
        public event Action<string, bool> OnCheckpointSaveAttempted;
        public event Action<string> OnPlayerRespawnedFromDeath;
        /// <summary>Relatório da última morte (XP/nível antes e depois do rewind). Nulo até a primeira morte.</summary>
        public DeathRewindReport LastDeathRewindReport { get; private set; }
        /// <summary>
        /// Disparado em TODA morte do jogador, de qualquer cena (Khar-Dûn, Vael-Mora, Nave-Mãe, sobrevivência), logo após o rewind.
        /// A apresentação (modal de morte) assina aqui para não depender de quem chamou <see cref="TryRewindToLastCheckpoint"/>.
        /// </summary>
        public static event Action<GameSession, DeathRewindReport> AnyPlayerRewoundFromDeath;
        public event Action<string> OnSurvivalGameOver;
        public event Action<string> OnSurvivalWarning;

        public GameSession(int galaxySeed = 7742)
        {
            Rng = new Random(galaxySeed);
            LootRng = CreateEntropicLootRng();
            Clock = new GalacticClock();
            Events = new SpecialEventsEngine();
            Inventory = new InventorySystem();
            Livestock = new LivestockSystem();
            Upgrades = new BaseUpgradeManager();
            ResourceMine = new ResourceMineSystem();
            BarracksAndFleet = new BarracksAndFleetSystem();
            Hangar = new HangarFleetManager();
            MedicalBackpack = new MedicalBackpackState();
            Galaxy = new StarGalaxySystem(galaxySeed);
            Trade = new TradeDiplomacyEngine();
            Story = new StoryProgressState();
            MainStory = new MainStoryChroniclesState();
            Chapter01 = new Chapter01KharDunState();
            SideQuests = new SideQuestProgressState();
            DailyMissions = new DailyMissionBoardState();
            PvPProfile = new PvPRankingProfile { PlayerId = "p_" + galaxySeed, DisplayName = "Kael" };
            Party = new PartyGroupState();

            SeedStarterState();
            SurvivalNeedsSystem.EnsureSquadCompanionsSatiated(PlayerSquad, ReserveSquad);
            KoorDwarfMerchant?.EnsureCuratedStockForCosmicDay(Clock.CosmicCycleDay);
            DailyMissionSystem.EnsureBoardForDay(DailyMissions, Clock.Day, galaxySeed);
            Clock.SetPlanetaryTimezone(ActivePlanet.PlanetaryTimezoneOffsetHours);
            BindClockEvents();
            BindInventoryEvents();
            RecalculateInventoryMaxWeight();
            RegisterExperienceRelay(this);
            Combat = new TacticalCombatEngine(ActiveGrid, Rng);
            BindActiveHeroPortrait();
            Log("Bem-vindo ao Planet Discover! Jogue o Modo História ou desafie rivais no Modo PvP.");
        }

        private void SeedStarterState()
        {
            var hero = new CombatUnitState
            {
                UnitId = "hero_captain",
                Name = "Kael (Capitão)",
                IsPlayerTeam = true,
                ActiveJob = JobType.Colonist,
                SecondaryJob = JobType.Colonist,
                ArcanaClassId = ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                BaseLineageId = ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                BaseMaxHp = 130,
                CurrentHp = 130,
                BaseMaxMp = 40,
                CurrentMp = 40,
                BaseAtk = 20,
                BaseMag = 16,
                BaseDef = 12,
                BaseSpeed = 12,
                JobPoints = 0,
                Position = new TileCoord(0, 0),
                EquippedWeaponId = "wpn_espada_do_destino",
                EquippedShieldOrOffhandId = "eq_escudo_do_destino",
                EquippedPetId = "pet_partoralemao",
                UnlockedSkillIds = new List<string> { "anu_corte_soberano", "anu_lamina_astral", "skill_basic_strike", "skill_first_aid" }
            };
            hero.CurrentHp = hero.MaxHp;
            ExperienceSystem.GrantJobPoints(hero, JobType.Colonist, 120);

            var ally = new CombatUnitState
            {
                UnitId = "hero_aria",
                Name = "Aria (Bio-Maga)",
                IsPlayerTeam = true,
                ActiveJob = JobType.BioMage,
                SecondaryJob = JobType.Colonist,
                BaseMaxHp = 100,
                CurrentHp = 100,
                BaseMaxMp = 55,
                CurrentMp = 55,
                BaseAtk = 13,
                BaseMag = 24,
                BaseDef = 9,
                BaseSpeed = 11,
                JobPoints = 0,
                Position = new TileCoord(-1, 0),
                UnlockedSkillIds = new List<string> { "skill_basic_strike", "skill_first_aid", "skill_flare_burst" }
            };
            ExperienceSystem.GrantJobPoints(ally, JobType.Colonist, 100);
            ExperienceSystem.GrantJobPoints(ally, JobType.BioMage, 150);

            PlayerSquad.Add(hero);
            PlayerSquad.Add(ally);

            Inventory.AddItem("seed_turnip", 8);
            Inventory.AddItem("seed_moonwheat", 4);
            Inventory.AddItem("item_animal_feed", 6);
            Inventory.AddItem("item_fertilizer", 2);
            Inventory.AddItem("item_warp_fuel", 2);
            Inventory.AddItem("pot_heal", 2);
            Inventory.AddItem("pot_fury_t1", 2);
            Inventory.AddItem("pot_arcane_t1", 2);
            Inventory.AddItem("pot_iron_t1", 2);
            Inventory.AddItem("pot_vital_regen", 2);
            Inventory.AddItem("pot_haste_t1", 1);
            Inventory.AddItem("pot_panacea", 1);
            Inventory.AddItem("pot_xp_boost", 1);
            Inventory.AddItem("pot_crystal_luck", 1);
            Inventory.AddItem("drink_purified_water", 2);
            Inventory.AddItem("drink_electrolyte_flask", 1);
            Inventory.AddItem("drink_cosmic_espresso", 1);
            Inventory.AddItem("food_travel_ration", 2);
            Inventory.AddItem("food_reactor_biscuit", 1);
            Inventory.AddItem("res_metals", 10);
            Inventory.AddItem("res_organic", 10);
            Inventory.AddItem("res_minerals", 10);

            // Os outros 3 Pets Companheiros no inventário (1 equipado por vez na Ficha [C] -> status passivos!)
            Inventory.AddItem("pet_pug", 1);
            Inventory.AddItem("pet_roundrover", 1);
            Inventory.AddItem("pet_spacesgip", 1);

            // As 4 montarias ANU iniciais (0 kg e 0 espacos na mochila Tetris).
            EnsureStarterMountsOwned();

            // Inicializa a Mina e os primeiros Robô e Ser minerando no planeta inicial
            ResourceMine.GetOrCreateMine("planet_terra_verde");
            ResourceMine.Workers.Add(new MinerWorker
            {
                WorkerId = "starter_robot_1",
                Name = "Robô Escavador MK-1",
                Kind = MinerKind.Robot,
                Level = 1,
                Efficiency = 1.25f,
                AssignedPlanetId = "planet_terra_verde"
            });
            ResourceMine.Workers.Add(new MinerWorker
            {
                WorkerId = "starter_being_1",
                Name = "Ser Bio-Minerador #1",
                Kind = MinerKind.Being,
                Level = 1,
                Efficiency = 1.15f,
                AssignedPlanetId = "planet_terra_verde"
            });

            Livestock.Animals.Add(new AnimalInstance
            {
                InstanceId = "starter_moowarp",
                Name = "Luna (Moowarp)",
                Species = AnimalSpecies.Moowarp,
                Affection = 55,
                Hunger = 100,
                HasProductReady = true,
                PendingProductItemId = "prod_milk",
                PendingProductQuality = ItemQuality.Silver
            });

            Trade.RefreshContractBoard(Galaxy, Rng, maxActiveContracts: 4);
            PlanetConquest.EnsureInitializedForGalaxy(Galaxy);
            if (SpaceBounties == null) SpaceBounties = new SpaceBountyBoardState();
            SpaceBounties.EnsureInitialized();

            // Base Planetária: nenhum prédio pré-posicionado. O QG nasce do pouso da Nave-Mãe e o jogador
            // ergue os demais no Modo Construção (BasePlacementRules).
            var grid = ActiveGrid;

            FarmingEngine.TillSoil(grid, -2, 0, out _);
            FarmingEngine.TillSoil(grid, -2, 1, out _);
            var sampleCell = grid.GetTile(-2, 0);
            sampleCell.Crop.CropId = "turnip";
            sampleCell.Crop.GrowthProgress = 1.0f;
            sampleCell.Crop.IsWatered = true;
            sampleCell.Ground = GroundType.IrrigatedSoil;
        }

        private void BindClockEvents()
        {
            if (Clock == null) return;
            Clock.OnDayPassed -= HandleNewDay;
            Clock.OnDayPassed += HandleNewDay;
        }

        public void SetLanguage(GameLanguage lang)
        {
            ActiveLanguage = lang;
            LocalizationCatalog.ActiveLanguage = lang;
            if (Inventory != null) Inventory.PreferredLanguage = lang;
            OnStateChanged?.Invoke();
        }

        public void ConfigureSaveRepository(LocalJsonSaveRepository repo)
        {
            _saveRepository = repo;
        }

        private void BindInventoryEvents()
        {
            if (Inventory == null) return;
            Inventory.PreferredLanguage = ActiveLanguage;
            Inventory.EnsureGridSynchronized();
            Inventory.OnInventoryCapacityExceeded -= HandleInventoryCapacityExceeded;
            Inventory.OnInventoryCapacityExceeded += HandleInventoryCapacityExceeded;
        }

        private bool _suppressCapacityOverloadEvents;

        private void HandleInventoryCapacityExceeded(InventoryRejectReason reason, string msg)
        {
            if (_suppressCapacityOverloadEvents
                && (reason == InventoryRejectReason.WeightExceeded
                    || reason == InventoryRejectReason.GridFull))
            {
                return;
            }
            Log(msg);
            OnInventoryOverloaded?.Invoke(reason, msg, ActiveLanguage);
        }

        public SpaceLootGrantResult GrantSpaceLootDirectToBackpack(
            IEnumerable<SpaceLootCandidate> drops,
            bool notifyStateChanged = true)
        {
            if (drops == null || Inventory == null)
                return new SpaceLootGrantResult();

            SpaceLootGrantResult result;
            bool prevSuppress = _suppressCapacityOverloadEvents;
            _suppressCapacityOverloadEvents = true;
            try
            {
                result = SpaceLootDropSystem.GrantItemsDirectToBackpack(Inventory, drops);
            }
            finally
            {
                _suppressCapacityOverloadEvents = prevSuppress;
            }

            if (result.TotalRoutedToOverflow > 0)
            {
                InventoryRejectReason overflowReason = InventoryRejectReason.WeightExceeded;
                for (int i = 0; i < result.Entries.Count; i++)
                {
                    var r = result.Entries[i].RejectReason;
                    if (r == InventoryRejectReason.WeightExceeded
                        || r == InventoryRejectReason.GridFull)
                    {
                        overflowReason = r;
                        break;
                    }
                }
                string warnMsg = PlanetDiscover.Core.Localization.SpaceLootLocalizationCatalog.FormatOverflowWarning(
                    ActiveLanguage,
                    result.TotalRoutedToOverflow);
                Log(warnMsg);
                OnInventoryOverloaded?.Invoke(overflowReason, warnMsg, ActiveLanguage);
            }

            if (notifyStateChanged && (result.TotalAddedToBackpack > 0 || result.TotalRoutedToOverflow > 0))
                NotifyStateChanged();

            return result;
        }

        public bool TryAddItemOrOverflow(
            string itemId,
            int quantity,
            out int added,
            out int overflowed,
            ItemQuality quality = ItemQuality.Normal)
        {
            added = 0;
            overflowed = 0;
            if (Inventory == null || string.IsNullOrWhiteSpace(itemId) || quantity <= 0)
                return false;

            var res = GrantSpaceLootDirectToBackpack(
                new[] { new SpaceLootCandidate(itemId, quantity, quality) },
                notifyStateChanged: true);
            added = res.TotalAddedToBackpack;
            overflowed = res.TotalRoutedToOverflow;
            return added > 0 || overflowed > 0;
        }

        private static void RegisterExperienceRelay(GameSession session)
        {
            lock (SessionRelayLock)
            {
                if (!_staticRelayRegistered)
                {
                    ExperienceSystem.OnUnitLeveledUp += RelayExperienceUnitLeveledUp;
                    _staticRelayRegistered = true;
                }
                for (int i = ActiveSessionRefs.Count - 1; i >= 0; i--)
                {
                    if (!ActiveSessionRefs[i].TryGetTarget(out var existing) || existing._disposed)
                        ActiveSessionRefs.RemoveAt(i);
                }
                ActiveSessionRefs.Add(new WeakReference<GameSession>(session));
            }
        }

        private static void RelayExperienceUnitLeveledUp(CombatUnitState unit, int levelsGained)
        {
            List<GameSession> targets = null;
            lock (SessionRelayLock)
            {
                for (int i = ActiveSessionRefs.Count - 1; i >= 0; i--)
                {
                    if (ActiveSessionRefs[i].TryGetTarget(out var s) && !s._disposed)
                    {
                        if (targets == null) targets = new List<GameSession>();
                        targets.Add(s);
                    }
                    else
                    {
                        ActiveSessionRefs.RemoveAt(i);
                    }
                }
            }
            if (targets != null)
            {
                for (int i = 0; i < targets.Count; i++)
                    targets[i].HandleExperienceUnitLeveledUp(unit, levelsGained);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            lock (SessionRelayLock)
            {
                for (int i = ActiveSessionRefs.Count - 1; i >= 0; i--)
                {
                    if (!ActiveSessionRefs[i].TryGetTarget(out var s) || ReferenceEquals(s, this) || s._disposed)
                        ActiveSessionRefs.RemoveAt(i);
                }
            }
        }

        private void HandleExperienceUnitLeveledUp(CombatUnitState unit, int levelsGained)
        {
            bool inActiveSquad = PlayerSquad != null && PlayerSquad.Contains(unit);
            bool inRoster = inActiveSquad
                || (ReserveSquad != null && ReserveSquad.Contains(unit));
            if (_disposed || unit == null || !inRoster) return;
            if (inActiveSquad && unit.IsPlayerTeam && unit.AutoLevelUpEnabled && Inventory != null)
            {
                int eqCount = EquipmentManager.AutoEquipBestFromInventory(unit, Inventory, unit.AutoLevelUpDestiny, out var eqNames);
                if (eqCount > 0)
                {
                    ExperienceSystem.RestoreFullVitalsAndNeedsOnLevelUp(unit);
                    Log(LocalizationCatalog.T(
                        $"Auto Equip ({unit.DisplayNameWithStars}): +{eqCount} item(ns) ({string.Join(", ", eqNames)}).",
                        $"Auto Equip ({unit.DisplayNameWithStars}): +{eqCount} item(s) ({string.Join(", ", eqNames)}).",
                        ActiveLanguage));
                }
            }
            RecalculateInventoryMaxWeight();
            OnUnitLeveledUp?.Invoke(unit, levelsGained);
        }

        public List<CombatUnitState> GetAllRosterUnits()
        {
            var all = new List<CombatUnitState>((PlayerSquad?.Count ?? 0) + (ReserveSquad?.Count ?? 0));
            if (PlayerSquad != null)
            {
                for (int i = 0; i < PlayerSquad.Count; i++)
                    if (PlayerSquad[i] != null) all.Add(PlayerSquad[i]);
            }
            if (ReserveSquad != null)
            {
                for (int i = 0; i < ReserveSquad.Count; i++)
                    if (ReserveSquad[i] != null && !all.Contains(ReserveSquad[i])) all.Add(ReserveSquad[i]);
            }
            return all;
        }

        public CombatUnitState FindRosterUnit(string unitId)
        {
            if (string.IsNullOrEmpty(unitId))
                return PlayerSquad != null && PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
            var active = PlayerSquad?.Find(x => x != null && string.Equals(x.UnitId, unitId, StringComparison.OrdinalIgnoreCase));
            if (active != null) return active;
            return ReserveSquad?.Find(x => x != null && string.Equals(x.UnitId, unitId, StringComparison.OrdinalIgnoreCase));
        }

        public bool IsUnitActiveInParty(string unitId) =>
            !string.IsNullOrEmpty(unitId) && PlayerSquad != null
            && PlayerSquad.Exists(x => x != null && string.Equals(x.UnitId, unitId, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Higieniza o elenco ativo (<see cref="PlayerSquad"/>) e a Reserva (<see cref="ReserveSquad"/>):
        /// - Remove entradas nulas e duplicatas por <c>UnitId</c> (garantindo que um herói nunca fique em Ativo e Reserva ao mesmo tempo);
        /// - Quando o jogador já possui um Avatar Customizado (<c>hero_avatar</c>), remove clones fantasmas legados do protagonista
        ///   antigo (<c>hero_captain</c>/<c>hero_lead</c>/<c>hero_main</c>) que sobraram de saves antigos.
        /// </summary>
        public void SanitizePartyAndReserveRoster()
        {
            if (PlayerSquad == null || ReserveSquad == null) return;

            bool hasConfiguredAvatarLeader = Avatar != null && Avatar.IsConfigured
                && PlayerSquad.Exists(u => u != null && string.Equals(u.UnitId, AvatarCustomizationData.AvatarLeaderUnitId, StringComparison.OrdinalIgnoreCase));

            static bool IsGhostLegacyProtagonistClone(CombatUnitState u)
            {
                if (u == null || u.IsSeasonalEventMember) return false;
                if (IsPermanentProtagonistCompanion(u)) return false; // Kael/Aelira da PT desde o início (não é fantasma)
                string uid = (u.UnitId ?? string.Empty).Trim();
                if (string.Equals(uid, AvatarCustomizationData.AvatarLeaderUnitId, StringComparison.OrdinalIgnoreCase))
                    return false;
                if (string.Equals(uid, "hero_captain", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uid, "hero_lead", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uid, "hero_main", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uid, "hero_01", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uid, "hero", StringComparison.OrdinalIgnoreCase))
                    return true;
                // Kael/Aelira legado sem flag sazonal duplicado fora do slot de Avatar
                if (PartyLeaderSwitchRules.IsCanonicalAllyUnit(u, out _))
                    return true;
                return false;
            }

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenRefs = new HashSet<CombatUnitState>();

            // 1. Limpa PlayerSquad preservando a ordem e garantindo unicidade por UnitId
            for (int i = 0; i < PlayerSquad.Count; )
            {
                var u = PlayerSquad[i];
                if (u == null || seenRefs.Contains(u))
                {
                    PlayerSquad.RemoveAt(i);
                    continue;
                }
                if (hasConfiguredAvatarLeader && i > 0 && IsGhostLegacyProtagonistClone(u))
                {
                    PlayerSquad.RemoveAt(i);
                    continue;
                }
                string id = (u.UnitId ?? string.Empty).Trim();
                if (!string.IsNullOrEmpty(id) && !seenIds.Add(id))
                {
                    PlayerSquad.RemoveAt(i);
                    continue;
                }
                seenRefs.Add(u);
                i++;
            }

            // 2. Limpa ReserveSquad: nunca repete quem já está ativo, nem duplica UnitId ou clones fantasmas
            for (int i = 0; i < ReserveSquad.Count; )
            {
                var u = ReserveSquad[i];
                if (u == null || seenRefs.Contains(u))
                {
                    ReserveSquad.RemoveAt(i);
                    continue;
                }
                if (hasConfiguredAvatarLeader && IsGhostLegacyProtagonistClone(u))
                {
                    ReserveSquad.RemoveAt(i);
                    continue;
                }
                string id = (u.UnitId ?? string.Empty).Trim();
                if (!string.IsNullOrEmpty(id) && !seenIds.Add(id))
                {
                    ReserveSquad.RemoveAt(i);
                    continue;
                }
                seenRefs.Add(u);
                i++;
            }
        }

        public ActionResult AddRecruitToRoster(CombatUnitState recruit)
        {
            if (recruit == null) return ActionResult.Fail("Personagem inválido.");
            SanitizePartyAndReserveRoster();
            if (FindRosterUnit(recruit.UnitId) != null)
                return ActionResult.Success($"{recruit.Name} já faz parte do seu elenco.");

            if (PlayerSquad.Count < MaxActivePartySize)
            {
                PlayerSquad.Add(recruit);
                OnStateChanged?.Invoke();
                return ActionResult.Success($"{recruit.Name} entrou no grupo ativo ({PlayerSquad.Count}/{MaxActivePartySize}).");
            }

            ReserveSquad.Add(recruit);
            OnStateChanged?.Invoke();
            return ActionResult.Success($"{recruit.Name} entrou na Reserva (OFF) — grupo ativo já está em {MaxActivePartySize}/{MaxActivePartySize}.");
        }

        public ActionResult SetUnitActiveInParty(string unitId, bool makeActive)
        {
            if (string.IsNullOrEmpty(unitId))
                return ActionResult.Fail("Personagem inválido.");

            SanitizePartyAndReserveRoster();

            if (makeActive)
            {
                if (IsUnitActiveInParty(unitId))
                    return ActionResult.Success("Personagem já está ativo no grupo.");
                if (PlayerSquad.Count >= MaxActivePartySize)
                {
                    return ActionResult.Fail(LocalizationCatalog.T(
                        $"Grupo ativo cheio ({MaxActivePartySize}/{MaxActivePartySize})! Coloque alguém em reserva (OFF) primeiro.",
                        $"Active party full ({MaxActivePartySize}/{MaxActivePartySize})! Move someone to Reserve (OFF) first.",
                        ActiveLanguage));
                }

                var reserveUnit = ReserveSquad.Find(x => x != null && string.Equals(x.UnitId, unitId, StringComparison.OrdinalIgnoreCase));
                if (reserveUnit == null) return ActionResult.Fail("Personagem não encontrado na reserva.");
                ReserveSquad.RemoveAll(x => x == null || ReferenceEquals(x, reserveUnit) || string.Equals(x.UnitId, unitId, StringComparison.OrdinalIgnoreCase));
                if (!PlayerSquad.Exists(x => x != null && string.Equals(x.UnitId, unitId, StringComparison.OrdinalIgnoreCase)))
                    PlayerSquad.Add(reserveUnit);
                SanitizePartyAndReserveRoster();
                SyncLegacyPartyIdsWithActiveSquad();
                RecalculateInventoryMaxWeight();
                string msgOn = LocalizationCatalog.T(
                    $"{reserveUnit.DisplayNameWithStars} ativado na formação ({PlayerSquad.Count}/{MaxActivePartySize}).",
                    $"{reserveUnit.DisplayNameWithStars} activated in formation ({PlayerSquad.Count}/{MaxActivePartySize}).",
                    ActiveLanguage);
                Log(msgOn);
                OnStateChanged?.Invoke();
                return ActionResult.Success(msgOn);
            }

            int activeIdx = PlayerSquad.FindIndex(x => x != null && string.Equals(x.UnitId, unitId, StringComparison.OrdinalIgnoreCase));
            if (activeIdx < 0)
                return ActionResult.Success("Personagem já está na reserva (OFF).");
            var activeUnit = PlayerSquad[activeIdx];
            if (PlayerSquad.Count <= 1 || activeIdx == 0 || ReferenceEquals(activeUnit, PlayerSquad[0]))
            {
                return ActionResult.Fail(LocalizationCatalog.T(
                    "O protagonista (líder) sempre permanece ativo no grupo!",
                    "The main protagonist (leader) must always remain active in the party!",
                    ActiveLanguage));
            }
            if (activeUnit.GetLongestActiveCooldown(out string cdSkillId, out float cdRemaining))
            {
                string cdFormatted = CombatUnitState.FormatCooldownDuration(cdRemaining);
                string skillTitle = ResolveSkillDisplayName(cdSkillId);
                return ActionResult.Fail(LocalizationCatalog.T(
                    $"Não é possível retirar {activeUnit.DisplayNameWithStars} do grupo enquanto '{skillTitle}' estiver em recarga ({cdFormatted})!",
                    $"Cannot remove {activeUnit.DisplayNameWithStars} from the party while '{skillTitle}' is on cooldown ({cdFormatted})!",
                    ActiveLanguage));
            }

            // Remove TODAS as ocorrências desse UnitId da lista ativa (protegendo sempre o Líder no índice 0)
            for (int i = PlayerSquad.Count - 1; i >= 1; i--)
            {
                var cand = PlayerSquad[i];
                if (cand == null || ReferenceEquals(cand, activeUnit) || string.Equals(cand.UnitId, unitId, StringComparison.OrdinalIgnoreCase))
                    PlayerSquad.RemoveAt(i);
            }
            // Remove eventuais duplicatas antigas desse UnitId na Reserva antes de adicionar a instância atual
            ReserveSquad.RemoveAll(x => x == null || ReferenceEquals(x, activeUnit) || string.Equals(x.UnitId, unitId, StringComparison.OrdinalIgnoreCase));
            ReserveSquad.Add(activeUnit);
            SanitizePartyAndReserveRoster();
            SyncLegacyPartyIdsWithActiveSquad();
            RecalculateInventoryMaxWeight();
            string msgOff = LocalizationCatalog.T(
                $"{activeUnit.DisplayNameWithStars} movido para a Reserva (OFF) e removido da formação. Ativos: {PlayerSquad.Count}/{MaxActivePartySize}.",
                $"{activeUnit.DisplayNameWithStars} moved to Reserve (OFF) and removed from formation. Active: {PlayerSquad.Count}/{MaxActivePartySize}.",
                ActiveLanguage);
            Log(msgOff);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msgOff);
        }

        /// <summary>
        /// Substitui atomicamente um membro ativo (não-líder) por um membro da Reserva — funciona mesmo com a formação cheia (5/5).
        /// </summary>
        public ActionResult TrySwapActiveAndReserveUnit(string activeUnitId, string reserveUnitId)
        {
            if (string.IsNullOrWhiteSpace(activeUnitId) || string.IsNullOrWhiteSpace(reserveUnitId))
                return ActionResult.Fail("Personagem inválido para substituição.");

            SanitizePartyAndReserveRoster();

            int activeIdx = PlayerSquad.FindIndex(x => x != null && string.Equals(x.UnitId, activeUnitId, StringComparison.OrdinalIgnoreCase));
            if (activeIdx < 0)
                return ActionResult.Fail("Personagem selecionado não está ativo na formação.");
            if (activeIdx == 0)
            {
                return ActionResult.Fail(LocalizationCatalog.T(
                    "O protagonista (líder) não pode ser substituído para a reserva!",
                    "The active leader cannot be moved to Reserve!",
                    ActiveLanguage));
            }

            var activeUnit = PlayerSquad[activeIdx];
            if (activeUnit.GetLongestActiveCooldown(out string cdSkillId, out float cdRemaining))
            {
                string cdFormatted = CombatUnitState.FormatCooldownDuration(cdRemaining);
                string skillTitle = ResolveSkillDisplayName(cdSkillId);
                return ActionResult.Fail(LocalizationCatalog.T(
                    $"Não é possível substituir {activeUnit.DisplayNameWithStars} enquanto '{skillTitle}' estiver em recarga ({cdFormatted})!",
                    $"Cannot swap out {activeUnit.DisplayNameWithStars} while '{skillTitle}' is on cooldown ({cdFormatted})!",
                    ActiveLanguage));
            }

            int reserveIdx = ReserveSquad.FindIndex(x => x != null && string.Equals(x.UnitId, reserveUnitId, StringComparison.OrdinalIgnoreCase));
            if (reserveIdx < 0)
                return ActionResult.Fail("Personagem não encontrado na reserva.");

            var reserveUnit = ReserveSquad[reserveIdx];
            ReserveSquad.RemoveAll(x => x == null || ReferenceEquals(x, reserveUnit) || string.Equals(x.UnitId, reserveUnitId, StringComparison.OrdinalIgnoreCase));
            PlayerSquad[activeIdx] = reserveUnit;
            ReserveSquad.RemoveAll(x => x == null || ReferenceEquals(x, activeUnit) || string.Equals(x.UnitId, activeUnitId, StringComparison.OrdinalIgnoreCase));
            ReserveSquad.Add(activeUnit);

            SanitizePartyAndReserveRoster();
            SyncLegacyPartyIdsWithActiveSquad();
            RecalculateInventoryMaxWeight();
            string msg = LocalizationCatalog.T(
                $"{reserveUnit.DisplayNameWithStars} entrou no lugar de {activeUnit.DisplayNameWithStars} (movido para a Reserva).",
                $"{reserveUnit.DisplayNameWithStars} swapped in for {activeUnit.DisplayNameWithStars} (moved to Reserve).",
                ActiveLanguage);
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        private void SyncLegacyPartyIdsWithActiveSquad()
        {
            if (Party == null || PlayerSquad == null) return;
            var activeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < PlayerSquad.Count; i++)
            {
                var u = PlayerSquad[i];
                if (u != null && !string.IsNullOrWhiteSpace(u.UnitId))
                    activeIds.Add(u.UnitId);
            }

            // Remove da Party legada qualquer membro que foi movido para a Reserva (exceto "party_leader" quando há líder ativo)
            Party.Members.RemoveAll(m =>
                m != null
                && !m.IsLeader
                && !string.Equals(m.MemberId, "party_leader", StringComparison.OrdinalIgnoreCase)
                && !activeIds.Contains(m.MemberId));

            // Garante que todo membro ativo catalogado esteja refletido na Party legada
            for (int i = 0; i < PlayerSquad.Count; i++)
            {
                var u = PlayerSquad[i];
                if (u == null || string.IsNullOrWhiteSpace(u.UnitId)) continue;
                if (Party.Contains(u.UnitId)) continue;
                var spec = PartyRosterCatalog.Get(u.UnitId);
                if (spec != null && Party.Members.Count < PartyGroupState.MaxPartySize)
                {
                    var clone = spec.Clone();
                    clone.Level = Math.Max(1, u.Level);
                    Party.Members.Add(clone);
                }
            }
        }

        public PartyFormationKind ActivePartyFormation
        {
            get
            {
                Chapter01Trilogy?.EnsurePartyData();
                return Chapter01Trilogy != null ? Chapter01Trilogy.PartyFormation : PartyFormationKind.VanguardWedge;
            }
        }

        public PartyFormationTacticalProfile ActivePartyFormationProfile =>
            PartyFormationLayoutRules.GetTacticalProfile(ActivePartyFormation);

        public PartnerAiSettings GetPartnerAiSettings(string unitOrMemberId)
        {
            if (Chapter01Trilogy == null) return new PartnerAiSettings();
            return Chapter01Trilogy.GetOrCreateMemberAi(unitOrMemberId);
        }

        public void SetPartyFormation(PartyFormationKind formation)
        {
            if (Chapter01Trilogy == null) return;
            Chapter01Trilogy.EnsurePartyData();
            Chapter01Trilogy.PartyFormation = formation;
            OnStateChanged?.Invoke();
        }

        public void ApplyPartyWideAiMode(PartnerAiMode mode)
        {
            if (Chapter01Trilogy == null) return;
            Chapter01Trilogy.ApplyModeToAllMembers(mode);
            OnStateChanged?.Invoke();
        }

        public void NotifyPartyAiChanged()
        {
            Chapter01Trilogy?.EnsurePartyData();
            OnStateChanged?.Invoke();
        }

        /// <summary>Reordena um aliado entre os espaços ativos de formação (índices 1..N-1; o Líder permanece no espaço 0).</summary>
        public bool MoveActivePartySlot(string unitId, int delta)
        {
            if (string.IsNullOrEmpty(unitId) || delta == 0 || PlayerSquad == null || PlayerSquad.Count <= 2)
                return false;
            int idx = PlayerSquad.FindIndex(u => u != null && string.Equals(u.UnitId, unitId, StringComparison.OrdinalIgnoreCase));
            if (idx <= 0) return false; // Líder (0) ou não está no grupo ativo
            int target = Math.Clamp(idx + delta, 1, PlayerSquad.Count - 1);
            if (target == idx) return false;
            var tmp = PlayerSquad[idx];
            PlayerSquad[idx] = PlayerSquad[target];
            PlayerSquad[target] = tmp;
            OnStateChanged?.Invoke();
            return true;
        }

        public void RestoreReserveSquad(List<CombatUnitState> reserve)
        {
            ReserveSquad.Clear();
            if (reserve != null)
            {
                for (int i = 0; i < reserve.Count; i++)
                {
                    var u = reserve[i];
                    if (u != null && !IsUnitActiveInParty(u.UnitId))
                        ReserveSquad.Add(u);
                }
            }
            SanitizePartyAndReserveRoster();
        }

        public ActionResult ConfigureUnitAutoLevelUp(string unitId, bool enabled, AutoLevelUpDestinyMode destiny, bool applyImmediately = true)
        {
            var u = FindRosterUnit(unitId);
            if (u == null) return ActionResult.Fail("Unidade não encontrada.");

            u.AutoLevelUpEnabled = enabled;
            u.AutoLevelUpDestiny = destiny;

            string msg;
            if (enabled && applyImmediately)
            {
                ExperienceSystem.ApplyAutoLevelUp(u, ActiveLanguage, out _, out _, out msg);
                if (Inventory != null)
                {
                    int eqCount = EquipmentManager.AutoEquipBestFromInventory(u, Inventory, destiny, out var eqNames);
                    if (eqCount > 0)
                    {
                        msg += LocalizationCatalog.T(
                            $" +{eqCount} equipamento(s) ({string.Join(", ", eqNames)}).",
                            $" +{eqCount} equipment item(s) ({string.Join(", ", eqNames)}).",
                            ActiveLanguage);
                    }
                }
            }
            else
            {
                string modeTitle = ExperienceSystem.GetAutoLevelUpDestinyTitle(destiny, ActiveLanguage);
                msg = enabled
                    ? LocalizationCatalog.T(
                        $"Auto Lvl Up ligado em {u.DisplayNameWithStars} ({modeTitle}).",
                        $"Auto Level Up enabled on {u.DisplayNameWithStars} ({modeTitle}).",
                        ActiveLanguage)
                    : LocalizationCatalog.T(
                        $"Auto Lvl Up desligado em {u.DisplayNameWithStars} (controle manual).",
                        $"Auto Level Up disabled on {u.DisplayNameWithStars} (manual control).",
                        ActiveLanguage);
            }

            RecalculateInventoryMaxWeight();
            TryAutoPersistActiveCampaignSlot();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public void TryAutoPersistActiveCampaignSlot()
        {
            if (_saveRepository == null) return;
            if (PlanetDiscover.Core.Dream.DreamWorldState.IsDreaming) return;
            string campaignId = CampaignId;
            if (string.IsNullOrWhiteSpace(campaignId)) return;
            LiveWorldPoseSync?.Invoke(this);
            if (CurrentMode == GameModeState.SpaceFlight3D)
                LiveSpaceFlightPoseSync?.Invoke(this);
            int targetSlot = ActiveSaveSlot >= 1 ? ActiveSaveSlot : LastCheckpointSaveSlot;
            if (targetSlot >= 1 && _saveRepository.IsManualSlotOwnedByOrEmpty(targetSlot, campaignId))
                _saveRepository.SaveToSlot(this, targetSlot, CurrentSaveLocationLabel);
            _saveRepository.SaveCampaignAutoCheckpoint(this, CurrentSaveLocationLabel);
        }

        public void RecalculateInventoryMaxWeight()
        {
            if (Inventory == null) return;
            if (Inventory.InfiniteBackpack)
            {
                Inventory.MaxSlots = Math.Max(Inventory.MaxSlots, QaSandboxAccountGrantRules.InfiniteMaxSlots);
                Inventory.MaxWeight = Math.Max(Inventory.MaxWeight, QaSandboxAccountGrantRules.InfiniteMaxWeight);
                return;
            }
            var leader = PlayerSquad != null && PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
            int str = leader != null ? leader.Strength : CombatUnitState.BaseAttributeBaseline;
            int sta = leader != null ? leader.Stamina : CombatUnitState.BaseAttributeBaseline;
            int bpTier = MedicalBackpack != null ? MedicalBackpack.Tier : 1;
            int siloLv = Upgrades != null ? Upgrades.SiloLevel : 1;
            Inventory.MaxWeight = InventorySystem.ComputeMaxWeight(str, sta, bpTier, siloLv);
        }

        /// <summary>
        /// Aplica o pacote completo de testes QA (todas as classes, mochila infinita, todas as armas/armaduras, 9.999.999 Soberanos/Status/JB).
        /// </summary>
        public QaSandboxGrantSummary ApplyQaSandboxGrant(bool autoPersist = true)
        {
            var summary = QaSandboxAccountGrantRules.ApplyQaSandboxGrant(Inventory, SideQuests, PlayerSquad, ReserveSquad);
            RecalculateInventoryMaxWeight();
            if (autoPersist)
                TryAutoPersistActiveCampaignSlot();
            Log($"[QA] Conta sandbox aplicada: +{summary.ClassesUnlocked} classes, +{summary.EquipmentAdded} equipamentos ({summary.TotalEquipmentCatalogCount} no catálogo), Mochila ∞, {summary.Gold:N0} SOB / {summary.StatPoints:N0} Status / {summary.JobPoints:N0} JB.");
            OnStateChanged?.Invoke();
            return summary;
        }

        /// <summary>
        /// Garante que a conta QA autorizada (2@gmail.com) receba o pacote completo automaticamente ao carregar/logar.
        /// </summary>
        public bool TryAutoApplyQaSandboxGrantForSignedInAccount(bool autoPersist = true)
        {
            string email = VpsAccountBackend.ActiveBackend != null ? VpsAccountBackend.ActiveBackend.ActiveRemoteEmail : null;
            if (!QaSandboxAccountGrantRules.IsQaTesterEmail(email))
                return false;
            ApplyQaSandboxGrant(autoPersist);
            return true;
        }

        public ActionResult SpendHeroAttributePoint(string unitId, CoreAttributeType attr)
        {
            var u = FindRosterUnit(unitId);
            if (u == null) return ActionResult.Fail("Unidade não encontrada.");

            bool ok = ExperienceSystem.SpendAttributePoint(u, attr, ActiveLanguage, out string msg);
            if (!ok) return ActionResult.Fail(msg);

            RecalculateInventoryMaxWeight();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult RefundPendingHeroAttributePoint(string unitId, CoreAttributeType attr)
        {
            var u = FindRosterUnit(unitId);
            if (u == null) return ActionResult.Fail("Unidade não encontrada.");

            bool ok = ExperienceSystem.RefundPendingAttributePoint(u, attr, ActiveLanguage, out string msg);
            if (!ok) return ActionResult.Fail(msg);

            RecalculateInventoryMaxWeight();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult RevertPendingHeroAttributeDraft(string unitId)
        {
            var u = FindRosterUnit(unitId);
            if (u == null) return ActionResult.Fail("Unidade não encontrada.");

            bool ok = ExperienceSystem.RevertPendingAttributeDraft(u, ActiveLanguage, out _, out string msg);
            if (!ok) return ActionResult.Fail(msg);

            RecalculateInventoryMaxWeight();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult CommitHeroAttributeDistribution(string unitId)
        {
            var u = FindRosterUnit(unitId);
            if (u == null) return ActionResult.Fail("Unidade não encontrada.");

            bool ok = ExperienceSystem.CommitAllocatedAttributes(u, ActiveLanguage, out _, out string msg);
            if (!ok) return ActionResult.Fail(msg);

            RecalculateInventoryMaxWeight();
            TryAutoPersistActiveCampaignSlot();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult UsePotionOfOblivionOnUnit(string unitId)
        {
            var u = FindRosterUnit(unitId);
            if (u == null) return ActionResult.Fail("Unidade não encontrada.");

            bool ok = ExperienceSystem.UsePotionOfOblivion(u, MedicalBackpack, Inventory, ActiveLanguage, out _, out string msg);
            if (!ok) return ActionResult.Fail(msg);

            RecalculateInventoryMaxWeight();
            TryAutoPersistActiveCampaignSlot();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult UnlockOrUpgradeUnitSkill(string unitId, string skillId)
        {
            var u = FindRosterUnit(unitId);
            if (u == null) return ActionResult.Fail("Unidade não encontrada.");

            bool ok = SkillTreeSystem.TryUnlockOrUpgrade(u, skillId, ActiveLanguage, out string msg);
            if (!ok) return ActionResult.Fail(msg);

            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult AscendUnitSkill(string unitId, string skillId)
        {
            var u = FindRosterUnit(unitId);
            if (u == null) return ActionResult.Fail("Unidade não encontrada.");

            bool ok = SkillTreeSystem.TryAscendSkill(u, Inventory, skillId, ActiveLanguage, out string msg);
            if (!ok) return ActionResult.Fail(msg);

            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public bool TrySaveAtCheckpoint(out string bannerOrError, out bool saved)
        {
            if (CurrentMode != GameModeState.FarmAndExplore)
            {
                saved = false;
                bannerOrError = LocalizationCatalog.Get("checkpoint.refused.combat", ActiveLanguage);
                OnCheckpointSaveAttempted?.Invoke(bannerOrError, false);
                return false;
            }

            LiveWorldPoseSync?.Invoke(this);

            var serializer = _saveRepository ?? new LocalJsonSaveRepository("__memory__");
            string plainJson = serializer.SerializeToJson(this);
            string planetId = ActivePlanet?.PlanetId ?? "planet_terra_verde";
            var pos = new CosmicVec3(HeroWorldX, 0f, HeroWorldZ);

            if (!CheckpointVault.TrySaveProgressAtCheckpointDisc(
                    planetId,
                    pos,
                    plainJson,
                    ActiveAccountId,
                    out var activatedDisc,
                    out string encryptedEnvelope,
                    out _))
            {
                saved = false;
                bannerOrError = LocalizationCatalog.Get("checkpoint.refused.outside", ActiveLanguage);
                OnCheckpointSaveAttempted?.Invoke(bannerOrError, false);
                return false;
            }

            string cid = EnsureCampaignId();
            CheckpointVault.BindLastActivatedCampaignId(cid);
            string planetName = ActivePlanet != null && !string.IsNullOrWhiteSpace(ActivePlanet.Name)
                ? ActivePlanet.Name
                : "Terra Nova";
            string fullLabel = $"{planetName} · {activatedDisc.DiscName}";
            CurrentSaveLocationLabel = fullLabel;
            LastCheckpointSocketName = activatedDisc.DiscId;

            int savedManualSlot = 0;
            if (_saveRepository != null)
            {
                _saveRepository.WriteCheckpointEnvelope(ActiveCheckpointSlot, encryptedEnvelope);
                int targetSlot = ResolvePreferredManualSaveSlotForCampaign(_saveRepository, cid);
                if (targetSlot >= 1)
                {
                    ActiveSaveSlot = targetSlot;
                    LastCheckpointSaveSlot = targetSlot;
                    if (_saveRepository.SaveToSlot(this, targetSlot, fullLabel))
                        savedManualSlot = targetSlot;
                }
                _saveRepository.SaveCampaignAutoCheckpoint(this, fullLabel);
            }

            RememberCheckpointSnapshot(activatedDisc.DiscId);
            saved = true;
            bannerOrError = savedManualSlot >= 1
                ? LocalizationCatalog.T(
                    $"Jogo Salvo no Slot {savedManualSlot} ({activatedDisc.DiscName} · v{CheckpointVault.MonotonicSaveVersion})",
                    $"Game Saved to Slot {savedManualSlot} ({activatedDisc.DiscName} · v{CheckpointVault.MonotonicSaveVersion})",
                    ActiveLanguage)
                : LocalizationCatalog.Format("checkpoint.saved.detail", ActiveLanguage, activatedDisc.DiscName, CheckpointVault.MonotonicSaveVersion);
            Log(bannerOrError);
            OnCheckpointSaveAttempted?.Invoke(bannerOrError, true);
            OnStateChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Persiste diretamente o progresso da campanha ativa no slot manual preferencial e no checkpoint automático
        /// da campanha (<c>cp_&lt;campaignId&gt;</c>), sem exigir modo <see cref="GameModeState.FarmAndExplore"/>
        /// nem proximidade de um Disco de Checkpoint (ideal para Nave-Mãe, Base Arconde, Planetas Secretos e pós-RTS).
        /// </summary>
        public bool SaveActiveCampaignDirect()
        {
            if (PlanetDiscover.Core.Dream.DreamWorldState.IsDreaming)
                return false;

            LiveWorldPoseSync?.Invoke(this);
            if (CurrentMode == GameModeState.SpaceFlight3D)
                LiveSpaceFlightPoseSync?.Invoke(this);

            SessionUnconsolidatedXpRules.ConsolidateSquad(PlayerSquad, ReserveSquad);
            string campaignId = EnsureCampaignId();
            var repo = EnsureSaveRepository();
            if (repo == null)
                return false;

            bool savedManual = false;
            bool savedAutoCheckpoint = false;
            int prevActiveSlot = ActiveSaveSlot;
            int prevCheckpointSlot = LastCheckpointSaveSlot;
            int targetSlot = ResolvePreferredManualSaveSlotForCampaign(repo, campaignId);
            if (targetSlot >= 1)
            {
                ActiveSaveSlot = targetSlot;
                LastCheckpointSaveSlot = targetSlot;
                try
                {
                    savedManual = repo.SaveToSlot(this, targetSlot, CurrentSaveLocationLabel);
                    if (!savedManual)
                    {
                        ActiveSaveSlot = prevActiveSlot;
                        LastCheckpointSaveSlot = prevCheckpointSlot;
                    }
                }
                catch (Exception ex)
                {
                    ActiveSaveSlot = prevActiveSlot;
                    LastCheckpointSaveSlot = prevCheckpointSlot;
                    UnityEngine.Debug.LogWarning($"[SaveActiveCampaignDirect] Falha ao gravar slot {targetSlot}: {ex.Message}");
                }
            }

            try
            {
                savedAutoCheckpoint = repo.SaveCampaignAutoCheckpoint(this, CurrentSaveLocationLabel);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[SaveActiveCampaignDirect] Falha ao gravar auto-checkpoint: " + ex.Message);
            }

            return savedManual || savedAutoCheckpoint;
        }

        /// <summary>Esquece o snapshot de rewind (após carregar um save): a morte cai no recuo sem snapshot (HP/MP cheios).</summary>
        public void ClearCheckpointSnapshot()
        {
            _lastCheckpointPlainJson = null;
            _allowCampaignDiskAutoCheckpointRewind = false;
            LastCheckpointSaveSlot = 0;
        }

        /// <summary>
        /// Grava o snapshot completo do checkpoint atual (HP/MP, inventário, progresso...) para o rewind de morte
        /// e consolida todo o XP adquirido na sessão até este checkpoint.
        /// </summary>
        public void RememberCheckpointSnapshot(string socketName = null)
        {
            SessionUnconsolidatedXpRules.ConsolidateSquad(PlayerSquad, ReserveSquad);
            if (!string.IsNullOrWhiteSpace(socketName))
                LastCheckpointSocketName = socketName;
            if (CurrentMode == GameModeState.SpaceFlight3D)
                LiveSpaceFlightPoseSync?.Invoke(this);
            var repo = _saveRepository ?? new LocalJsonSaveRepository("__memory__");
            _lastCheckpointPlainJson = repo.SerializeToJson(this);
            _allowCampaignDiskAutoCheckpointRewind = true;
            _lastCheckpointWorldX = HeroWorldX;
            _lastCheckpointWorldZ = HeroWorldZ;
        }

        /// <summary>
        /// Consolida todo o XP adquirido na sessão atual (retornando à Nave-Mãe Planetária / Base Central)
        /// e grava um Save Game completo + Checkpoint de rewind.
        /// </summary>
        public ActionResult ConsolidateSessionXpAndSaveCheckpoint(
            string locationLabel,
            out long consolidatedXp,
            out string status,
            string customDirectory = null)
        {
            consolidatedXp = SessionUnconsolidatedXpRules.ConsolidateSquad(PlayerSquad, ReserveSquad);
            bool inSpace = CurrentMode == GameModeState.SpaceFlight3D;
            if (inSpace)
                LiveSpaceFlightPoseSync?.Invoke(this);
            string label = string.IsNullOrWhiteSpace(locationLabel)
                ? (inSpace ? "Mapa Espacial 3D — Sistema Hélios-ANU" : "Nave-Mãe Planetária · Base Central")
                : locationLabel.Trim();
            var res = ActivateAndPersistCheckpoint(
                socketName: "hub_planetary_mothership",
                locationLabel: label,
                sceneName: inSpace ? "PlanetDiscover" : "Scene_MotherShip_Base",
                out _,
                customDirectory: customDirectory);
            status = res.Message;
            OnStateChanged?.Invoke();
            return res;
        }

        /// <summary>
        /// Morte em expedição (ex.: materialização fatal dentro de planeta na Dobra ou destruição em combate espacial):
        /// remove TODO o XP não consolidado conquistado na sessão, preservando apenas o XP já salvo no último retorno/checkpoint.
        /// </summary>
        public bool ForfeitSessionUnconsolidatedXpOnDeath(out long xpLost, out int levelsLost)
        {
            bool lost = SessionUnconsolidatedXpRules.ForfeitUnconsolidatedXp(
                PlayerSquad,
                ReserveSquad,
                out xpLost,
                out levelsLost);
            if (lost)
            {
                Log($"[Sessão XP] Morte antes de retornar à Nave-Mãe Planetária: -{xpLost:N0} XP não consolidado perdido.");
                OnStateChanged?.Invoke();
            }
            return lost;
        }

        private bool IsInActiveCenarioCBossFlow =>
            CenarioCBossDilemma != null &&
            (CenarioCBossDilemma.Phase == CenarioCBossSequencePhase.BossAutoCheckpointSaved
             || CenarioCBossDilemma.Phase == CenarioCBossSequencePhase.PlayingTremorVideo
             || CenarioCBossDilemma.Phase == CenarioCBossSequencePhase.CavernCollapsingToDoor
             || CenarioCBossDilemma.Phase == CenarioCBossSequencePhase.SlowMoDecisionActive
             || CenarioCBossDilemma.Phase == CenarioCBossSequencePhase.TimedOutDeath);

        /// <summary>
        /// Morte: rebobina tudo o que aconteceu depois do último checkpoint (estilo Areias do Tempo).
        /// Recarrega SOMENTE o snapshot/checkpoint pertencente a ESTA campanha (<see cref="CampaignId"/>) —
        /// nunca puxa checkpoint ou boss_autocheckpoint de outro jogo/save!
        /// Sem snapshot, recua para HP/MP cheios no ponto seguro e perde todo o XP não consolidado da sessão.
        /// </summary>
        public bool TryRewindToLastCheckpoint(out string status)
        {
            ReseedLootRng();
            Combat?.EndEncounter();
            ArenaCombat = null;
            ActivePvPMatch = null;
            _isStoryBossEncounter = false;
            _activeStoryEncounterStance = ChapterConsequenceStance.None;

            var serializer = _saveRepository ?? new LocalJsonSaveRepository("__memory__");
            bool restored = false;
            string label = CurrentSaveLocationLabel;
            CheckpointDiscNode respawnDisc = null;
            CosmicVec3? vaultPos = null;
            string currentCampaignId = EnsureCampaignId();
            var deathLeaderBefore = PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
            int deathLevelBefore = deathLeaderBefore != null ? deathLeaderBefore.Level : 1;
            int deathExpBefore = deathLeaderBefore != null ? deathLeaderBefore.Experience : 0;

            float prevGroundX = HeroWorldX;
            float prevGroundZ = HeroWorldZ;
            float prevGroundYaw = HeroYawDegrees;
            TileCoord prevGroundTile = HeroMapTile;

            if (!string.IsNullOrEmpty(_lastCheckpointPlainJson))
            {
                serializer.DeserializeFromJson(this, _lastCheckpointPlainJson, isRewind: true);
                restored = true;
                if (CurrentMode == GameModeState.SpaceFlight3D)
                {
                    HeroWorldX = prevGroundX;
                    HeroWorldZ = prevGroundZ;
                    HeroYawDegrees = prevGroundYaw;
                    HeroMapTile = prevGroundTile;
                }
                else
                {
                    HeroWorldX = _lastCheckpointWorldX;   // volta ao ponto exato do checkpoint (não ao tile arredondado/0,0)
                    HeroWorldZ = _lastCheckpointWorldZ;
                    HeroMapTile = new TileCoord((int)Math.Round(HeroWorldX), (int)Math.Round(HeroWorldZ));
                }
                label = string.IsNullOrWhiteSpace(CurrentSaveLocationLabel) ? "Checkpoint" : CurrentSaveLocationLabel;
            }
            else
            {
                string planetId = ActivePlanet?.PlanetId ?? "planet_terra_verde";
                bool vaultOk = CheckpointVault.RespawnAtLastCheckpointOnDeath(
                    ActiveAccountId,
                    planetId,
                    out respawnDisc,
                    out var respawnPos,
                    out string restoredJson,
                    out string vaultStatus,
                    expectedCampaignId: currentCampaignId);
                bool vaultTampered = !vaultOk && !string.IsNullOrEmpty(CheckpointVault.LastEncryptedCheckpointEnvelope);

                if (vaultOk && !string.IsNullOrEmpty(restoredJson))
                {
                    serializer.DeserializeFromJson(this, restoredJson, isRewind: true);
                    restored = true;
                    if (CurrentMode == GameModeState.SpaceFlight3D)
                    {
                        HeroWorldX = prevGroundX;
                        HeroWorldZ = prevGroundZ;
                        HeroYawDegrees = prevGroundYaw;
                        HeroMapTile = prevGroundTile;
                    }
                    vaultPos = respawnPos;
                    label = respawnDisc != null ? respawnDisc.DiscName : "Checkpoint";
                }
                else if (LastCheckpointSaveSlot >= 1 && serializer.TryLoadManualSlotIfMatchesCampaign(this, LastCheckpointSaveSlot, currentCampaignId))
                {
                    restored = true;
                    RememberCheckpointSnapshot();
                    label = string.IsNullOrWhiteSpace(CurrentSaveLocationLabel)
                        ? $"Slot {LastCheckpointSaveSlot}"
                        : CurrentSaveLocationLabel;
                }
                else if (_allowCampaignDiskAutoCheckpointRewind && serializer.TryLoadCampaignAutoCheckpoint(this))
                {
                    restored = true;
                    RememberCheckpointSnapshot();
                    label = string.IsNullOrWhiteSpace(CurrentSaveLocationLabel) ? "Checkpoint" : CurrentSaveLocationLabel;
                }
                else if (serializer.HasBossEntryAutoCheckpointForCampaign(currentCampaignId, allowLegacyUnbound: IsInActiveCenarioCBossFlow)
                         && serializer.TryLoadBossEntryAutoCheckpointForCampaign(this, currentCampaignId, allowLegacyUnbound: IsInActiveCenarioCBossFlow))
                {
                    restored = true;
                    if (string.IsNullOrWhiteSpace(LastCheckpointSocketName))
                        LastCheckpointSocketName = "Socket_Checkpoint_BossEntry";
                    RememberCheckpointSnapshot();
                    label = string.IsNullOrWhiteSpace(CurrentSaveLocationLabel)
                        ? "Entrada do Boss"
                        : CurrentSaveLocationLabel;
                }
                else if (vaultOk)
                {
                    vaultPos = respawnPos;
                }
                else if (vaultTampered)
                {
                    status = vaultStatus;
                    return false;
                }

                if (!restored && vaultPos != null && CurrentMode != GameModeState.SpaceFlight3D)
                {
                    HeroWorldX = vaultPos.Value.X;
                    HeroWorldZ = vaultPos.Value.Z;
                    HeroMapTile = new TileCoord((int)Math.Round(vaultPos.Value.X), (int)Math.Round(vaultPos.Value.Z));
                }
            }

            bool missingSpaceFlightSnapshot = restored
                && CurrentMode == GameModeState.SpaceFlight3D
                && _capturedSpaceFlightState == null
                && PendingRestoreSpaceFlightState == null;
            if (missingSpaceFlightSnapshot)
            {
                restored = false;
                CurrentMode = GameModeState.FarmAndExplore;
            }

            if (!restored)
            {
                // Mesmo sem snapshot em disco (ou snapshot espacial sem dados 6-DOF), a morte perde o XP não consolidado da sessão atual!
                SessionUnconsolidatedXpRules.ForfeitUnconsolidatedXp(PlayerSquad, ReserveSquad, out _, out _);
            }

            if (restored && vaultPos != null && CurrentMode != GameModeState.SpaceFlight3D && HeroMapTile.X == 0 && HeroMapTile.Z == 0)
            {
                HeroWorldX = vaultPos.Value.X;
                HeroWorldZ = vaultPos.Value.Z;
                HeroMapTile = new TileCoord((int)Math.Round(vaultPos.Value.X), (int)Math.Round(vaultPos.Value.Z));
            }

            if (!restored || CurrentMode != GameModeState.SpaceFlight3D)
                CurrentMode = GameModeState.FarmAndExplore;
            ConsumableAndFoodRules.ApplyRewoundPartyVitals(PlayerSquad, LastLoadedPartyVitals, restored);
            if (restored) ConsumableAndFoodRules.EnsureLeaderMinHpAfterRewind(PlayerSquad); // líder volta com no mínimo 25% do HP máx
            SurvivalNeedsSystem.EnsurePostRewindSafeMinimum(PlayerSquad); // garante que rewind após Game Over por Fome/Sede não caia em loop de morte
            ClearMountCombatLock();

            status = missingSpaceFlightSnapshot
                ? LocalizationCatalog.T(
                    "Aviso: o checkpoint espacial não continha dados de voo 6-DOF; aplicando recuperação segura na base.",
                    "Warning: the space checkpoint lacked 6-DOF flight data; applying safe base fallback recovery.",
                    ActiveLanguage)
                : restored
                    ? LocalizationCatalog.Format("checkpoint.rewind", ActiveLanguage, label)
                    : LocalizationCatalog.Get("checkpoint.rewind.nosave", ActiveLanguage);
            Log(status);
            OnPlayerRespawnedFromDeath?.Invoke(status);
            var deathLeaderAfter = PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
            LastDeathRewindReport = DeathRewindNoticeRules.BuildReport(
                restored,
                deathLevelBefore, deathExpBefore,
                deathLeaderAfter != null ? deathLeaderAfter.Level : deathLevelBefore,
                deathLeaderAfter != null ? deathLeaderAfter.Experience : deathExpBefore);
            AnyPlayerRewoundFromDeath?.Invoke(this, LastDeathRewindReport);
            OnStateChanged?.Invoke();
            return !missingSpaceFlightSnapshot;
        }

        public bool HandlePlayerDefeatAndRespawnAtCheckpoint(out string status)
        {
            ClearMountCombatLock();
            return TryRewindToLastCheckpoint(out status);
        }

        public WorldGrid3D GetOrCreateGrid(PlanetNode planet)
        {
            if (planet == null) throw new ArgumentNullException(nameof(planet));
            if (!PlanetGrids.TryGetValue(planet.PlanetId, out var grid))
            {
                grid = new WorldGrid3D(planet.SurfaceSeed, planet.Biome);
                // Garante 1 Mina espaçosa na superfície de cada planeta onde os robôs e seres vão minerar.
                // Terra Nova (1ª Base) fica limpa: lá o jogador constrói a própria Mina no Modo Construção.
                if (!TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(planet.PlanetId))
                    grid.PlaceStructure("planetary_mine", -12, 10, 2, 2, true);
                PlanetGrids[planet.PlanetId] = grid;
            }
            return grid;
        }

        /// <summary>
        /// Avança o Relógio do Sol Central Cósmico e drena Fome &amp; Sede apenas do personagem principal
        /// (índice 0). Pausa automaticamente quando modais/cutscenes estão abertos e não drena Fome/Sede
        /// enquanto a tripulação estiver dentro da Nave-Mãe.
        /// </summary>
        public SurvivalTickReport TickCosmicTimeAndSurvival(float deltaSeconds, bool paused = false)
        {
            SurvivalNeedsSystem.EnsureSquadCompanionsSatiated(PlayerSquad, ReserveSquad);
            if (paused || InvulnerabilityGuard.IsInvulnerable || deltaSeconds <= 0f || Clock == null)
                return new SurvivalTickReport();

            float elapsedCosmicHours = Clock.TickAndGetElapsedHours(deltaSeconds, paused: false);
            if (elapsedCosmicHours <= 0f || IsInsideMotherShip)
                return new SurvivalTickReport();

            var report = SurvivalNeedsSystem.ApplyCosmicHoursDrain(PlayerSquad, elapsedCosmicHours, isSleeping: false);
            EmitSurvivalReportEvents(report);
            return report;
        }

        private void EmitSurvivalReportEvents(SurvivalTickReport report)
        {
            if (report == null) return;
            for (int i = 0; i < report.WarningMessages.Count; i++)
            {
                string w = report.WarningMessages[i];
                Log(w);
                OnSurvivalWarning?.Invoke(w);
            }
            for (int i = 0; i < report.SecondaryDeathMessages.Count; i++)
            {
                string d = report.SecondaryDeathMessages[i];
                Log(d);
                OnSurvivalWarning?.Invoke(d);
            }
            if (report.TriggerGameOver)
            {
                string reason = string.IsNullOrWhiteSpace(report.GameOverReason)
                    ? "GAME OVER — Fome e Sede esgotadas! Retornando ao último Checkpoint..."
                    : report.GameOverReason;
                Log(reason);
                OnSurvivalGameOver?.Invoke(reason);
            }
            if (report.AnyChanged || report.TriggerGameOver || report.WarningMessages.Count > 0 || report.SecondaryDeathMessages.Count > 0)
                OnStateChanged?.Invoke();
        }

        public void Tick(float deltaSeconds)
        {
            StepMountCombatLock(deltaSeconds);

            // Tick em tempo real dos Buffs de Poções (Regen HP/s + contagem regressiva em exploração e combate!)
            var expiredPotionLogs = new List<string>();
            PotionBuffSystem.TickPotionBuffs(PlayerSquad, deltaSeconds, expiredPotionLogs);
            if (expiredPotionLogs.Count > 0)
            {
                foreach (var pl in expiredPotionLogs) Log(pl);
                OnStateChanged?.Invoke();
            }

            // Economia de colônias conquistadas (Mina, Quartel, Hangar, Tributos) continua ativa em background mesmo na Nave-Mãe ou Voo 3D!
            if (CurrentMode == GameModeState.FarmAndExplore || CurrentMode == GameModeState.SpaceFlight3D || CurrentMode == GameModeState.StarMap)
            {
                TickBackgroundColonies(deltaSeconds);
            }

            if (CurrentMode == GameModeState.FarmAndExplore)
            {
                TickCosmicTimeAndSurvival(deltaSeconds, paused: false);

                // 3. Estudo / Academia Tática (24h, 48h ou 78h conforme o Tier 1..3 sorteado; 1s real = 0.25h de jogo)
                var gradLogs = ExperienceSystem.AdvanceStudyHours(PlayerSquad, deltaSeconds * 0.25f);
                if (gradLogs.Count > 0)
                {
                    foreach (var gl in gradLogs) Log(gl);
                    OnStateChanged?.Invoke();
                }

                // 4. Morte em Exploração (HP <= 0) -> retorna imediatamente ao último Checkpoint salvo!
                if (PlayerSquad.Count > 0 && PlayerSquad[0].CurrentHp <= 0)
                {
                    HandlePlayerDefeatAndRespawnAtCheckpoint(out _);
                    return;
                }
            }
            else if (CurrentMode == GameModeState.OrbitalCombat && ActiveOrbitalBattle != null)
            {
                if (ActiveOrbitalBattle.Phase == OrbitalBattlePhase.Simulating3D)
                {
                    ActiveOrbitalBattle.Tick(deltaSeconds);
                    FlushOrbitalBattleLogs();
                    if (ActiveOrbitalBattle.Phase == OrbitalBattlePhase.Finished)
                    {
                        ApplyOrbitalBattleOutcome();
                    }
                    OnStateChanged?.Invoke();
                }
            }
            else if (CurrentMode == GameModeState.FreeRoamArenaCombat && ArenaCombat != null)
            {
                if (IsArenaVictoryBeatActive)
                {
                    ArenaVictoryBeatRemaining -= deltaSeconds;
                    if (ArenaVictoryBeatRemaining <= 0f)
                    {
                        ArenaVictoryBeatRemaining = 0f;
                        if (CombatLogicSettings.Active.ShowVictoryLootModal && OnArenaVictoryReady != null)
                        {
                            // Mantém o estado aguardando o jogador clicar em "Coletar Despojos & Continuar" no modal!
                            var rewards = PendingArenaVictoryRewards;
                            bool superChest = PendingArenaVictorySuperChestDropped;
                            if (rewards != null && !_arenaVictoryModalDispatched)
                            {
                                _arenaVictoryModalDispatched = true;
                                OnArenaVictoryReady.Invoke(rewards, superChest);
                            }
                        }
                        else
                        {
                            ConfirmArenaVictoryAndReturn();
                        }
                    }
                    return;
                }

                ArenaCombat.Tick(deltaSeconds);
                var liveLeader = ArenaCombat.Get(ArenaLeaderUnitId);
                if (liveLeader != null)
                {
                    HeroWorldX = liveLeader.PositionX;
                    HeroWorldZ = liveLeader.PositionZ;
                    HeroYawDegrees = liveLeader.FacingYawDeg;
                }
                FlushArenaCombatLogs();
                CheckFreeRoamArenaEndConditions();
            }
            else if (CurrentMode == GameModeState.TacticalCombat)
            {
                var readyUnits = Combat.Tick(deltaSeconds);
                FlushCombatEventLogs();
                foreach (var unit in readyUnits)
                {
                    if (!unit.IsPlayerTeam && unit.IsAlive && unit.ChargeTime >= 100f)
                        ExecuteMonsterTurn(unit);
                }
                FlushCombatEventLogs();
                CheckCombatEndConditions();
            }
            else if (CurrentMode == GameModeState.PvPArena && ActivePvPMatch != null)
            {
                var readyUnits = Combat.Tick(deltaSeconds);
                FlushCombatEventLogs();
                if (ActivePvPMatch.Mode == PvPModeType.RankedBotArena)
                {
                    foreach (var unit in readyUnits)
                    {
                        if (!unit.IsPlayerTeam && unit.IsAlive && unit.ChargeTime >= 100f)
                            ExecuteMonsterTurn(unit);
                    }
                }
                FlushCombatEventLogs();
                CheckPvPEndConditions();
            }
        }

        private void FlushCombatEventLogs()
        {
            if (Combat == null || Combat.CombatEventsLog.Count == 0) return;
            foreach (var msg in Combat.CombatEventsLog)
                Log(msg);
            Combat.CombatEventsLog.Clear();
        }

        private void ApplyCollectedBattlefieldDrop(BattlefieldDropObject drop, bool collectedByPlayer)
        {
            if (drop == null) return;
            if (!collectedByPlayer) return;

            if (drop.Outcome == BattlefieldDropOutcome.EquipmentOrLoot)
            {
                Inventory.Gold += drop.BonusGold;
                if (!string.IsNullOrEmpty(drop.BonusItemId))
                    TryAddItemOrOverflow(drop.BonusItemId, 1, out _, out _);
                var def = ItemCatalog.Get(drop.BonusItemId);
                string prefix = drop.Kind == BattlefieldDropKind.HumanCrystal ? "Equipamento recuperado de Cristal" : "Poção/Loot de Ossada";
                Log($"{prefix} ({drop.RemainsLabel}): +{drop.BonusGold:N0} SOB e 1x {def?.Name ?? drop.BonusItemId}!");
            }
            else if (drop.Outcome == BattlefieldDropOutcome.RestoreHpMp)
            {
                Log($"{drop.RemainsLabel} restaurou 100% de Vida e Mana!");
            }
            else if (drop.Outcome == BattlefieldDropOutcome.LearnSkill)
            {
                Log($"CONHECIMENTO ABSORVIDO de {drop.RemainsLabel}!");
            }
        }

        private void ExecuteMonsterTurn(CombatUnitState aiUnit)
        {
            var decision = MonsterTacticalAI.DecideAction(aiUnit, Combat);
            if (decision.Destination != aiUnit.Position)
            {
                Combat.MoveUnit(aiUnit, decision.Destination, out _);
                var picked = Combat.TryPickupDropAtPosition(aiUnit);
                if (picked != null) ApplyCollectedBattlefieldDrop(picked, false);
            }

            if (!string.IsNullOrEmpty(decision.SkillId))
            {
                var reports = Combat.ExecuteSkill(aiUnit, decision.SkillId, decision.TargetCoord, out string msg);
                Log(msg);
                foreach (var r in reports)
                {
                    if (r.Hit)
                        Log($"  → {r.TargetId}: {r.FinalAmount} ({r.Arc}, ΔAlt {r.HeightDelta})");
                }
            }
            else
            {
                aiUnit.ChargeTime = 0f;
            }
            OnStateChanged?.Invoke();
        }

        public void RegisterBestiaryKill(string speciesId)
        {
            if (string.IsNullOrWhiteSpace(speciesId)) return;
            if (Bestiary == null) Bestiary = new BestiaryDiscoveryState();
            bool firstTime = Bestiary.RecordKill(speciesId, 1);
            if (firstTime)
            {
                var entry = MonsterBestiaryCodex.GetMonster(speciesId);
                string monsterName = entry != null ? entry.Name : speciesId;
                Log($"NOVA CRIATURA NO BESTIÁRIO: {monsterName} descoberta e registrada!");
                OnBestiaryMonsterDiscovered?.Invoke(speciesId, monsterName);
            }
        }

        public void RestoreBestiaryState(BestiaryDiscoveryState loaded)
        {
            Bestiary = loaded ?? new BestiaryDiscoveryState();
        }

        public void RestoreTreasureChestState(TreasureChestProgressState loaded)
        {
            TreasureChests = loaded ?? new TreasureChestProgressState();
        }

        public void RestoreKoorDwarfMerchantState(KoorDwarfMerchantSystem loaded)
        {
            if (loaded == null)
            {
                KoorDwarfMerchant = new KoorDwarfMerchantSystem();
            }
            else
            {
                if (loaded.Stock == null)
                    loaded.Stock = new List<MerchantStockEntry>();
                if (loaded.BuybackItems == null)
                    loaded.BuybackItems = new List<MerchantBuybackEntry>();
                bool hadNoStock = loaded.Stock.Count == 0;
                KoorDwarfMerchant = loaded;
                if (hadNoStock && Clock == null)
                    KoorDwarfMerchant.ResetDefaultStock();
            }
            if (Clock != null)
                KoorDwarfMerchant.EnsureCuratedStockForCosmicDay(Clock.CosmicCycleDay);
        }

        public NpcMerchantShop GetOrCreateCustomNpcShop(string npcId, Func<NpcMerchantShop> factory)
        {
            if (CustomNpcShops == null) CustomNpcShops = new List<NpcMerchantShop>();
            if (string.IsNullOrWhiteSpace(npcId)) return null;
            string normalizedId = npcId.Trim();
            for (int i = 0; i < CustomNpcShops.Count; i++)
            {
                var existing = CustomNpcShops[i];
                if (existing != null
                    && !string.IsNullOrWhiteSpace(existing.NpcId)
                    && string.Equals(existing.NpcId.Trim(), normalizedId, StringComparison.OrdinalIgnoreCase))
                {
                    if (existing.Stock == null) existing.Stock = new List<MerchantStockEntry>();
                    if (existing.BuybackItems == null) existing.BuybackItems = new List<MerchantBuybackEntry>();
                    return existing;
                }
            }

            if (factory == null) return null;
            var created = factory();
            if (created == null) return null;
            if (string.IsNullOrWhiteSpace(created.NpcId)
                || string.Equals(created.NpcId, "npc_generic_merchant", StringComparison.Ordinal))
            {
                created.NpcId = normalizedId;
            }
            if (created.Stock == null) created.Stock = new List<MerchantStockEntry>();
            if (created.BuybackItems == null) created.BuybackItems = new List<MerchantBuybackEntry>();
            CustomNpcShops.Add(created);
            return created;
        }

        public void RestoreCustomNpcShops(List<NpcMerchantShop> loaded)
        {
            CustomNpcShops = new List<NpcMerchantShop>();
            if (loaded == null) return;
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < loaded.Count; i++)
            {
                var shop = loaded[i];
                if (shop == null || string.IsNullOrWhiteSpace(shop.NpcId)) continue;
                string normalizedId = shop.NpcId.Trim();
                if (!seenIds.Add(normalizedId)) continue;
                shop.NpcId = normalizedId;
                if (shop.Stock == null) shop.Stock = new List<MerchantStockEntry>();
                if (shop.BuybackItems == null) shop.BuybackItems = new List<MerchantBuybackEntry>();
                CustomNpcShops.Add(shop);
            }
        }

        public void RestoreCenarioCBossDilemmaState(KharDunCenarioCBossDilemmaState loaded)
        {
            CenarioCBossDilemma = loaded ?? new KharDunCenarioCBossDilemmaState();
        }

        public void RestoreChapter01TrilogyState(Chapter01TrilogyProgressState loaded)
        {
            Chapter01Trilogy = loaded ?? new Chapter01TrilogyProgressState();
            Chapter01Trilogy.EnsurePartyData();
            if (Chapter01Trilogy != null && Chapter01Trilogy.KoorDwarfShopTutorialCompleted)
                UserTutorialRegistry.MarkSeen(UserTutorialId.KoorDwarfShop, ActiveAccountId);
            if (Chapter01Trilogy != null && Chapter01Trilogy.PartnerAiTutorialSeen)
                UserTutorialRegistry.MarkSeen(UserTutorialId.PartnerAi, ActiveAccountId);
        }

        public void RestoreVaelMoraProgress(string serialized)
        {
            VaelMoraProgressSerialized = serialized ?? "";
        }

        public void SaveVaelMoraProgress(string serialized)
        {
            VaelMoraProgressSerialized = serialized ?? "";
            var vm = !string.IsNullOrWhiteSpace(VaelMoraProgressSerialized)
                ? PlanetDiscover.Core.VaelMora.VaelMoraProgress.FromSaveString(VaelMoraProgressSerialized)
                : null;
            int vmDilemma = 0;
            if (vm != null && MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                if (vm.AureliaRecruited && !MainStory.RecruitedLegendaryIds.Contains("paladina_solar"))
                    MainStory.RecruitedLegendaryIds.Add("paladina_solar");
                if (vm.TempleSolved && MainStory.CurrentChapterIndex == 2)
                    MainStory.ChapterPuzzleSolved = true;
                if (vm.VaelDefeated && MainStory.CurrentChapterIndex == 2)
                    MainStory.ChapterBossDefeated = true;
                ChapterConsequenceStance lirFallback = (vm.TempleSolved
                    && vm.GiganteArvore == PlanetDiscover.Core.VaelMora.GuardianOutcome.ConvencidoEmPaz
                    && vm.Serpente == PlanetDiscover.Core.VaelMora.GuardianOutcome.ConvencidoEmPaz
                    && vm.Slime == PlanetDiscover.Core.VaelMora.GuardianOutcome.ConvencidoEmPaz)
                    ? ChapterConsequenceStance.AwakenedThirdWay
                    : ChapterConsequenceStance.None;
                vmDilemma = ResolveRecordedStanceInt(PlanetDiscover.Core.VaelMora.VaelMoraIds.ChapterId, 2, lirFallback);
                if (vmDilemma >= 1 && vmDilemma <= 3)
                    MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(MainStory, 2, (ChapterConsequenceStance)vmDilemma);
                // Evita antecipar Journey.Chapter02Completed antes de CompleteChapter02VaelMora quando apenas VaelDefeated=true.
                if (vm.Chapter02Completed)
                    SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            }
            if (vm != null)
            {
                var payload = new StoryPhaseProgressPayload
                {
                    phaseId = "planet_vael_mora",
                    progressSerialized = VaelMoraProgressSerialized,
                    enigmaSolved = vm.TempleSolved,
                    bossDefeated = vm.VaelDefeated,
                    dilemmaChoice = vmDilemma,
                    completed = vm.Chapter02Completed
                };
                TrySyncStoryOnline((api, token) => api.SyncPhaseProgressDetailed(token, payload, blocking: false, null));
            }
            OnStateChanged?.Invoke();
        }

        public void RestoreFerrumIXProgress(string serialized)
        {
            FerrumIXProgressSerialized = serialized ?? "";
        }

        public void SaveFerrumIXProgress(string serialized)
        {
            FerrumIXProgressSerialized = serialized ?? "";
            var fx = !string.IsNullOrWhiteSpace(FerrumIXProgressSerialized)
                ? PlanetDiscover.Core.FerrumIX.FerrumIXProgress.FromSaveString(FerrumIXProgressSerialized)
                : null;
            if (fx != null && MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                if (fx.DanteRecruited && !MainStory.RecruitedLegendaryIds.Contains(PlanetDiscover.Core.FerrumIX.FerrumIXIds.DanteLegendaryClassId))
                    MainStory.RecruitedLegendaryIds.Add(PlanetDiscover.Core.FerrumIX.FerrumIXIds.DanteLegendaryClassId);
                if (fx.PressureGridSolved && MainStory.CurrentChapterIndex == 3)
                    MainStory.ChapterPuzzleSolved = true;
                if (fx.KargosDefeated && MainStory.CurrentChapterIndex == 3)
                    MainStory.ChapterBossDefeated = true;
                SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            }
            if (fx != null)
            {
                var payload = new StoryPhaseProgressPayload
                {
                    phaseId = "planet_ferrum_ix",
                    progressSerialized = FerrumIXProgressSerialized,
                    enigmaSolved = fx.PressureGridSolved,
                    bossDefeated = fx.KargosDefeated,
                    dilemmaChoice = (int)fx.DilemmaChoice,
                    completed = fx.Chapter03Completed
                };
                TrySyncStoryOnline((api, token) => api.SyncPhaseProgressDetailed(token, payload, blocking: false, null));
            }
            OnStateChanged?.Invoke();
        }

        public void RestoreNoZeroProgress(string serialized)
        {
            NoZeroProgressSerialized = serialized ?? "";
        }

        public void SaveNoZeroProgress(string serialized)
        {
            NoZeroProgressSerialized = serialized ?? "";
            var nz = !string.IsNullOrWhiteSpace(NoZeroProgressSerialized)
                ? PlanetDiscover.Core.NoZero.NoZeroProgress.FromSaveString(NoZeroProgressSerialized)
                : null;
            if (nz != null && MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                if (nz.RheaRecruited && !MainStory.RecruitedLegendaryIds.Contains(PlanetDiscover.Core.NoZero.NoZeroIds.RheaLegendaryClassId))
                    MainStory.RecruitedLegendaryIds.Add(PlanetDiscover.Core.NoZero.NoZeroIds.RheaLegendaryClassId);
                if (nz.SymphonySolved && MainStory.CurrentChapterIndex == 4)
                    MainStory.ChapterPuzzleSolved = true;
                if (nz.SentinelBossDefeated && MainStory.CurrentChapterIndex == 4)
                    MainStory.ChapterBossDefeated = true;
                SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            }
            if (nz != null)
            {
                var payload = new StoryPhaseProgressPayload
                {
                    phaseId = "planet_no_zero",
                    progressSerialized = NoZeroProgressSerialized,
                    enigmaSolved = nz.SymphonySolved,
                    bossDefeated = nz.SentinelBossDefeated,
                    dilemmaChoice = (int)nz.DilemmaChoice,
                    completed = nz.Chapter04Completed
                };
                TrySyncStoryOnline((api, token) => api.SyncPhaseProgressDetailed(token, payload, blocking: false, null));
            }
            OnStateChanged?.Invoke();
        }

        public void RestoreMiragemProgress(string serialized)
        {
            MiragemProgressSerialized = serialized ?? "";
        }

        public void SaveMiragemProgress(string serialized)
        {
            MiragemProgressSerialized = serialized ?? "";
            var mg = !string.IsNullOrWhiteSpace(MiragemProgressSerialized)
                ? PlanetDiscover.Core.MiragemDeVidro.MiragemProgress.FromSaveString(MiragemProgressSerialized)
                : null;
            if (mg != null && MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                if (mg.LucienRecruited && !MainStory.RecruitedLegendaryIds.Contains(PlanetDiscover.Core.MiragemDeVidro.MiragemIds.LucienLegendaryClassId))
                    MainStory.RecruitedLegendaryIds.Add(PlanetDiscover.Core.MiragemDeVidro.MiragemIds.LucienLegendaryClassId);
                if (mg.ChessPuzzleSolved && MainStory.CurrentChapterIndex == 5)
                    MainStory.ChapterPuzzleSolved = true;
                if (mg.ParasiteBossDefeated && MainStory.CurrentChapterIndex == 5)
                    MainStory.ChapterBossDefeated = true;
                SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            }
            if (mg != null)
            {
                var payload = new StoryPhaseProgressPayload
                {
                    phaseId = "planet_miragem_vidro",
                    progressSerialized = MiragemProgressSerialized,
                    enigmaSolved = mg.ChessPuzzleSolved,
                    bossDefeated = mg.ParasiteBossDefeated,
                    dilemmaChoice = (int)mg.DilemmaChoice,
                    completed = mg.Chapter05Completed
                };
                TrySyncStoryOnline((api, token) => api.SyncPhaseProgressDetailed(token, payload, blocking: false, null));
            }
            OnStateChanged?.Invoke();
        }

        public void RestoreSelvaVyrProgress(string serialized)
        {
            SelvaVyrProgressSerialized = serialized ?? "";
        }

        public void SaveSelvaVyrProgress(string serialized)
        {
            SelvaVyrProgressSerialized = serialized ?? "";
            var sv = !string.IsNullOrWhiteSpace(SelvaVyrProgressSerialized)
                ? PlanetDiscover.Core.SelvaVyr.SelvaVyrProgress.FromSaveString(SelvaVyrProgressSerialized)
                : null;
            if (sv != null && MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                if (sv.NyraRecruited && !MainStory.RecruitedLegendaryIds.Contains(PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.NyraLegendaryClassId))
                    MainStory.RecruitedLegendaryIds.Add(PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.NyraLegendaryClassId);
                if (sv.CanopyBreathSolved && MainStory.CurrentChapterIndex == 6)
                    MainStory.ChapterPuzzleSolved = true;
                if (sv.AlchemistBossDefeated && MainStory.CurrentChapterIndex == 6)
                    MainStory.ChapterBossDefeated = true;
                SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            }
            if (sv != null)
            {
                var payload = new StoryPhaseProgressPayload
                {
                    phaseId = "planet_selva_vyr",
                    progressSerialized = SelvaVyrProgressSerialized,
                    enigmaSolved = sv.CanopyBreathSolved,
                    bossDefeated = sv.AlchemistBossDefeated,
                    dilemmaChoice = (int)sv.DilemmaChoice,
                    completed = sv.Chapter06Completed
                };
                TrySyncStoryOnline((api, token) => api.SyncPhaseProgressDetailed(token, payload, blocking: false, null));
            }
            OnStateChanged?.Invoke();
        }

        public void RestoreFendaDestrocosProgress(string serialized) { FendaDestrocosProgressSerialized = serialized ?? ""; }
        public void SaveFendaDestrocosProgress(string serialized)
        {
            FendaDestrocosProgressSerialized = serialized ?? "";
            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            var p = PlanetDiscover.Core.FendaDestrocos.FendaDestrocosProgress.FromSaveString(FendaDestrocosProgressSerialized);
            var payload = new StoryPhaseProgressPayload
            {
                phaseId = "planet_fenda_destrocos",
                progressSerialized = FendaDestrocosProgressSerialized,
                enigmaSolved = p.RealityAnchorsSolved,
                bossDefeated = p.CommanderBossDefeated,
                dilemmaChoice = (int)p.DilemmaChoice,
                completed = p.Chapter07Completed
            };
            TrySyncStoryOnline((api, token) => api.SyncPhaseProgress(token, payload, blocking: false, null));
            OnStateChanged?.Invoke();
        }

        public void RestoreEclipsePerpetuoProgress(string serialized) { EclipsePerpetuoProgressSerialized = serialized ?? ""; }
        public void SaveEclipsePerpetuoProgress(string serialized)
        {
            EclipsePerpetuoProgressSerialized = serialized ?? "";
            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            var p = PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoProgress.FromSaveString(EclipsePerpetuoProgressSerialized);
            var payload = new StoryPhaseProgressPayload
            {
                phaseId = "planet_eclipse_perpetuo",
                progressSerialized = EclipsePerpetuoProgressSerialized,
                enigmaSolved = p.BalanceEnigmaSolved,
                bossDefeated = p.VanguardBossDefeated,
                dilemmaChoice = (int)p.DilemmaChoice,
                completed = p.Chapter08Completed
            };
            TrySyncStoryOnline((api, token) => api.SyncPhaseProgress(token, payload, blocking: false, null));
            OnStateChanged?.Invoke();
        }

        public void RestoreMarDeNevoaProgress(string serialized) { MarDeNevoaProgressSerialized = serialized ?? ""; }
        public void SaveMarDeNevoaProgress(string serialized)
        {
            MarDeNevoaProgressSerialized = serialized ?? "";
            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            var p = PlanetDiscover.Core.MarDeNevoa.MarDeNevoaProgress.FromSaveString(MarDeNevoaProgressSerialized);
            var payload = new StoryPhaseProgressPayload
            {
                phaseId = "planet_mar_nevoa",
                progressSerialized = MarDeNevoaProgressSerialized,
                enigmaSolved = p.GravitySextantSolved,
                bossDefeated = p.DreadnoughtBossDefeated,
                dilemmaChoice = (int)p.DilemmaChoice,
                completed = p.Chapter09Completed
            };
            TrySyncStoryOnline((api, token) => api.SyncPhaseProgress(token, payload, blocking: false, null));
            OnStateChanged?.Invoke();
        }

        public void RestoreCoracaoAnuProgress(string serialized) { CoracaoAnuProgressSerialized = serialized ?? ""; }
        public void SaveCoracaoAnuProgress(string serialized)
        {
            CoracaoAnuProgressSerialized = serialized ?? "";
            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            var p = PlanetDiscover.Core.CoracaoAnu.CoracaoAnuProgress.FromSaveString(CoracaoAnuProgressSerialized);
            var payload = new StoryPhaseProgressPayload
            {
                phaseId = "planet_coracao_anu",
                progressSerialized = CoracaoAnuProgressSerialized,
                enigmaSolved = p.ThreeVisionsSolved,
                bossDefeated = p.MalakorDefeated,
                dilemmaChoice = (int)p.DilemmaChoice,
                completed = p.EpilogueCompleted || p.Chapter10Completed
            };
            TrySyncStoryOnline((api, token) => api.SyncPhaseProgress(token, payload, blocking: false, null));
            OnStateChanged?.Invoke();
        }

        public void TrySyncStoryOnline(Action<StoryBackendHttpClient, string> syncAction)
        {
            try
            {
                if (syncAction == null || !UnityEngine.Application.isPlaying) return;
                var backend = VpsAccountBackend.ActiveBackend;
                if (backend == null || !backend.IsOnline || string.IsNullOrWhiteSpace(backend.ActivePlayToken)) return;
                syncAction(StoryBackendApi, backend.ActivePlayToken);
            }
            catch
            {
                // Offline-first: falha de rede nunca bloqueia nem lança exceção no gameplay local.
            }
        }

        public bool RecordHabitatDiscovered(string planetKey, string habitatId, int xpReward, int dustReward, out bool isFirst)
        {
            if (HabitatDiscovery == null) HabitatDiscovery = new HabitatDiscoveryProgress();
            HabitatDiscovery.EnsureInitialized();
            HabitatDiscovery.TryDiscoverHabitat(habitatId, out isFirst);
            if (isFirst)
            {
                var body = new WorldHabitatDiscoverBody
                {
                    accountId = ActiveAccountId ?? "",
                    planetKey = planetKey ?? "",
                    habitatId = habitatId ?? "",
                    xpReward = Math.Max(0, xpReward),
                    dustReward = Math.Max(0, dustReward)
                };
                TrySyncStoryOnline((api, token) => api.DiscoverHabitat(token, body, blocking: false, null));
                OnStateChanged?.Invoke();
            }
            return isFirst;
        }

        public bool RecordLoreShrineRead(string planetKey, string shrineId, out bool isFirst)
        {
            if (HabitatDiscovery == null) HabitatDiscovery = new HabitatDiscoveryProgress();
            HabitatDiscovery.EnsureInitialized();
            HabitatDiscovery.TryMarkShrineRead(shrineId, out isFirst);
            if (isFirst)
            {
                var body = new WorldShrineReadBody
                {
                    accountId = ActiveAccountId ?? "",
                    planetKey = planetKey ?? "",
                    shrineId = shrineId ?? ""
                };
                TrySyncStoryOnline((api, token) => api.ReadLoreShrine(token, body, blocking: false, null));
                OnStateChanged?.Invoke();
            }
            return isFirst;
        }

        public bool RecordSurfaceHabitatDiscovered(string planetKey, string habitatKindName, out bool isFirst)
        {
            if (HabitatDiscovery == null) HabitatDiscovery = new HabitatDiscoveryProgress();
            HabitatDiscovery.EnsureInitialized();
            HabitatDiscovery.TryDiscoverSurfaceHabitat(planetKey, habitatKindName, out isFirst);
            if (isFirst)
            {
                string habitatId = HabitatDiscoveryProgress.BuildSurfaceHabitatKey(planetKey, habitatKindName);
                var body = new WorldHabitatDiscoverBody
                {
                    accountId = ActiveAccountId ?? "",
                    planetKey = planetKey ?? "",
                    habitatId = habitatId,
                    xpReward = 0,
                    dustReward = 0
                };
                TrySyncStoryOnline((api, token) => api.DiscoverHabitat(token, body, blocking: false, null));
                OnStateChanged?.Invoke();
            }
            return isFirst;
        }

        public void RestorePlanetaryQuestsProgress(string serialized)
        {
            PlanetaryQuestsProgressSerialized = serialized ?? "";
            _fourLayerBackend = new CosmicWorldFourLayerBackend();
            if (!string.IsNullOrWhiteSpace(PlanetaryQuestsProgressSerialized))
                _fourLayerBackend.LoadFromSaveString(PlanetaryQuestsProgressSerialized);
        }

        public void SavePlanetaryQuestsProgress()
        {
            if (_fourLayerBackend != null)
                PlanetaryQuestsProgressSerialized = _fourLayerBackend.ToSaveString();
            OnStateChanged?.Invoke();
        }

        /// <summary>
        /// Sincroniza em ordem cronológica estrita todas as máquinas de estado de missão do backend
        /// (Prólogo → Capítulos I–X → Epílogo) e auto-repara saves legados.
        /// </summary>
        public bool SynchronizeChronologicalStoryProgress(bool syncDestinyCrystalGems = false)
        {
            if (MainStory == null) MainStory = new MainStoryChroniclesState();
            if (Journey == null) Journey = new PlayerJourneyProgressState();
            if (Chapter01Trilogy == null) Chapter01Trilogy = new Chapter01TrilogyProgressState();

            var vm = !string.IsNullOrWhiteSpace(VaelMoraProgressSerialized)
                ? PlanetDiscover.Core.VaelMora.VaelMoraProgress.FromSaveString(VaelMoraProgressSerialized) : null;
            var fx = !string.IsNullOrWhiteSpace(FerrumIXProgressSerialized)
                ? PlanetDiscover.Core.FerrumIX.FerrumIXProgress.FromSaveString(FerrumIXProgressSerialized) : null;
            var nz = !string.IsNullOrWhiteSpace(NoZeroProgressSerialized)
                ? PlanetDiscover.Core.NoZero.NoZeroProgress.FromSaveString(NoZeroProgressSerialized) : null;
            var mr = !string.IsNullOrWhiteSpace(MiragemProgressSerialized)
                ? PlanetDiscover.Core.MiragemDeVidro.MiragemProgress.FromSaveString(MiragemProgressSerialized) : null;
            var sv = !string.IsNullOrWhiteSpace(SelvaVyrProgressSerialized)
                ? PlanetDiscover.Core.SelvaVyr.SelvaVyrProgress.FromSaveString(SelvaVyrProgressSerialized) : null;
            var fd = !string.IsNullOrWhiteSpace(FendaDestrocosProgressSerialized)
                ? PlanetDiscover.Core.FendaDestrocos.FendaDestrocosProgress.FromSaveString(FendaDestrocosProgressSerialized) : null;
            var ec = !string.IsNullOrWhiteSpace(EclipsePerpetuoProgressSerialized)
                ? PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoProgress.FromSaveString(EclipsePerpetuoProgressSerialized) : null;
            var mn = !string.IsNullOrWhiteSpace(MarDeNevoaProgressSerialized)
                ? PlanetDiscover.Core.MarDeNevoa.MarDeNevoaProgress.FromSaveString(MarDeNevoaProgressSerialized) : null;
            var ca = !string.IsNullOrWhiteSpace(CoracaoAnuProgressSerialized)
                ? PlanetDiscover.Core.CoracaoAnu.CoracaoAnuProgress.FromSaveString(CoracaoAnuProgressSerialized) : null;

            bool changed = MainStoryChroniclesCatalog.SynchronizeChronologicalProgress(
                MainStory,
                Journey,
                Chapter01Trilogy,
                CenarioCBossDilemma,
                vm,
                SideQuests,
                fx,
                nz,
                mr,
                sv,
                fd,
                ec,
                mn,
                ca);

            if (Journey.Chapter02Completed && vm != null && !vm.Chapter02Completed)
            {
                vm.MarkVaelDefeated();
                VaelMoraProgressSerialized = vm.ToSaveString();
                changed = true;
            }

            if (syncDestinyCrystalGems)
                SyncDestinyCrystalGems();

            return changed;
        }

        /// <summary>
        /// Registra a coleta do Cristal Flutuante Verde (Cristal da Gênese Viva — <c>relic_cristal_genese_viva</c>)
        /// no Altar do Cenário B de Khar-Dûn, desbloqueando a habilidade Raízes da Gênese e sincronizando MainStory e HUD.
        /// </summary>
        public void RecordCenarioBFloatingCrystalCollected()
        {
            if (Chapter01Trilogy == null) Chapter01Trilogy = new Chapter01TrilogyProgressState();
            Chapter01Trilogy.CenarioBCrystalBridgeMaterialized = true;
            Chapter01Trilogy.CollectCenarioBFloatingCrystal();
            var protagonist = (PlayerSquad != null && PlayerSquad.Count > 0) ? PlayerSquad[0] : null;
            if (protagonist != null)
                GenesisRootsSkill.GrantFromCenarioBPedestal(protagonist, Inventory);
            else if (Inventory != null && Inventory.GetCount(GenesisRootsSkill.RelicItemId) <= 0)
                TryAddItemOrOverflow(GenesisRootsSkill.RelicItemId, 1, out _, out _);
            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: true);
            OnStateChanged?.Invoke();
        }

        public void RestoreJourneyState(PlayerJourneyProgressState loaded)
        {
            Journey = loaded ?? new PlayerJourneyProgressState();
            BindActiveHeroPortrait();
            SyncJourneyConquestsToManager();
            if (Journey.GameplayTutorialFinished)
                UserTutorialRegistry.MarkSeen(UserTutorialId.GameplayIntro, ActiveAccountId);
            if (Journey.ShipDwarfWorkshopTutorialCompleted)
                UserTutorialRegistry.MarkSeen(UserTutorialId.ShipDwarfWorkshop, ActiveAccountId);
        }

        public void RestorePlanetConquestState(PlanetConquestManager loaded)
        {
            PlanetConquest = loaded ?? new PlanetConquestManager();
            if (PlanetConquest.ActiveSieges == null)
                PlanetConquest.ActiveSieges = new List<ColonySiegeAlert>();
            PlanetConquest.EnsureInitializedForGalaxy(Galaxy);
            var completedColonyUpgrades = PlanetConquest.CatchUpColonyUpgrades(DateTime.UtcNow, Galaxy);
            if (completedColonyUpgrades != null && completedColonyUpgrades.Count > 0)
                HandleCompletedPlanetColonyUpgrades(completedColonyUpgrades, persist: false);
            SyncJourneyConquestsToManager();
            if (PlanetConquest != null && PlanetConquest.TerraNovaRtsTutorialCompleted)
                UserTutorialRegistry.MarkSeen(UserTutorialId.TerraNovaRts, ActiveAccountId);
        }

        public void RestoreCosmicStoryState(CosmicStoryCampaignProgressState loaded)
        {
            CosmicStory = loaded ?? new CosmicStoryCampaignProgressState();
            if (CosmicStory.CompletedActIds == null)
                CosmicStory.CompletedActIds = new List<string>();
            if (SpaceBounties == null)
                SpaceBounties = new SpaceBountyBoardState();
            SpaceBounties.EnsureInitialized();
        }

        public void RestoreSpaceBountiesState(SpaceBountyBoardState loaded)
        {
            SpaceBounties = loaded ?? new SpaceBountyBoardState();
            SpaceBounties.EnsureInitialized();
        }

        public void RestoreHabitatDiscoveryState(HabitatDiscoveryProgress loaded)
        {
            HabitatDiscovery = loaded != null ? loaded.Clone() : new HabitatDiscoveryProgress();
            HabitatDiscovery.EnsureInitialized();
        }

        private void SyncJourneyConquestsToManager()
        {
            if (PlanetConquest == null) PlanetConquest = new PlanetConquestManager();
            PlanetConquest.EnsureInitializedForGalaxy(Galaxy);
            if (Journey?.ConqueredPlanetIds != null)
            {
                for (int i = 0; i < Journey.ConqueredPlanetIds.Count; i++)
                    PlanetConquest.SyncExternalConqueredPlanet(Journey.ConqueredPlanetIds[i], Galaxy);
            }
        }

        public void MarkGameplayTutorialFinished(bool skipped)
        {
            if (Journey == null) Journey = new PlayerJourneyProgressState();
            Journey.GameplayTutorialFinished = true;
            Journey.GameplayTutorialSkipped = skipped;
            UserTutorialRegistry.MarkSeen(UserTutorialId.GameplayIntro, ActiveAccountId);
        }

        public bool HasAnySavedGame(string customDirectory = null)
        {
            var repo = EnsureSaveRepository(customDirectory);
            return repo.HasAnySaveAcrossAll(ActiveAccountId);
        }

        /// <summary>
        /// Etapa 2 da Jornada Limpa (Criação do Herói — legado): mantido 100% compatível com testes e saves antigos.
        /// </summary>
        public ActionResult ConfigureNewGameHero(string heroName, bool isFemale, string portraitId = null)
        {
            string fallback = isFemale ? "Aelira" : "Kael";
            string cleanName = string.IsNullOrWhiteSpace(heroName) ? fallback : heroName.Trim();
            if (cleanName.Length > 24) cleanName = cleanName.Substring(0, 24);

            // Nova campanha: gera novo CampaignId e zera qualquer checkpoint/vault de partidas anteriores!
            ResetCampaignIdentityForNewGame();

            if (Journey == null) Journey = new PlayerJourneyProgressState();
            Journey.HeroCreated = true;
            Journey.HeroName = cleanName;
            Journey.HeroIsFemale = isFemale;
            Journey.HeroPortraitId = CharacterPortraitCatalog.SanitizePortraitId(portraitId, isFemale);
            CharacterPortraitCatalog.BindActiveHero(Journey.HeroPortraitId, isFemale);
            Journey.PrologueCompleted = false;
            Journey.Chapter01Completed = false;
            Journey.Chapter02Completed = false;
            Journey.Chapter03Completed = false;
            Journey.Chapter04Completed = false;
            Journey.Chapter05Completed = false;
            Journey.Chapter06Completed = false;
            Journey.Chapter07Completed = false;
            Journey.Chapter08Completed = false;
            Journey.Chapter09Completed = false;
            Journey.Chapter10Completed = false;
            Journey.EpilogueCompleted = false;
            Journey.DwarfForgeMission = DwarfForgeMissionStage.NotStarted;
            WeaponEnchants = new WeaponEnchantProgressState();
            SyncSquadWeaponMasteryBonuses();
            VaelMoraProgressSerialized = "";
            FerrumIXProgressSerialized = "";
            NoZeroProgressSerialized = "";
            MiragemProgressSerialized = "";
            SelvaVyrProgressSerialized = "";
            FendaDestrocosProgressSerialized = "";
            EclipsePerpetuoProgressSerialized = "";
            MarDeNevoaProgressSerialized = "";
            CoracaoAnuProgressSerialized = "";
            CosmicStory = new CosmicStoryCampaignProgressState();
            SpaceBounties = new SpaceBountyBoardState();
            SpaceBounties.EnsureInitialized();
            HabitatDiscovery = new HabitatDiscoveryProgress();
            Journey.MotherShipUnlocked = false;
            Journey.FirstPlanetConquered = false;
            Journey.ConqueredPlanetIds = new List<string>();
            PlanetConquest.ResetForNewCampaign(Galaxy);
            Trade.RefreshContractBoard(Galaxy, Rng, maxActiveContracts: 4);
            GameplayTutorialFlow.ResetForNewGame(Journey);
            Journey.CurrentStage = PlayerJourneyStage.Prologue;
            IsInsideMotherShip = false;

            if (PlayerSquad != null && PlayerSquad.Count > 0)
            {
                PlayerSquad[0].Name = cleanName;
                PlayerSquad[0].BodyPresetId = isFemale
                    ? AvatarCustomizationData.DefaultBodyPresetFemale
                    : AvatarCustomizationData.DefaultBodyPresetMale;
                PlayerSquad[0].IsCanonicalAlly = false;
                PlayerSquad[0].IsSeasonalEventMember = false;
                PlayerSquad[0].SeasonalEventId = "";
            }
            RemoveLegacyStarterMockAllyFromSquad();
            RemoveUnrecruitedAndNonSeasonalCompanionsForNewCampaign();
            ResetPartyGroupToSoloLeader();
            Avatar = AvatarCustomizationData.CreateLegacyMigrated(
                cleanName,
                isFemale,
                PlayerSquad != null && PlayerSquad.Count > 0 ? PlayerSquad[0].ArcanaClassId : AvatarCustomizationData.StarterClassSucateiro);

            // Reseta integralmente todos os estados de missão/história para a nova campanha não herdar progresso antigo!
            MainStory = new MainStoryChroniclesState
            {
                ProtagonistCustomName = cleanName,
                ProtagonistIsFemale = isFemale,
                ActiveBearerName = $"{cleanName} ({ClassSkillBarAndCooldownSystem.BearerHonorific(isFemale)})"
            };
            Story = new StoryProgressState();
            SideQuests = new SideQuestProgressState();
            CenarioCBossDilemma = new KharDunCenarioCBossDilemmaState();
            Chapter01Trilogy = new Chapter01TrilogyProgressState();

            CurrentSaveLocationLabel = "Prólogo — Cidadela de ANU";
            EnsureProtagonistInParty();
            Log($"✦ Novo Portador criado: {cleanName} ({(isFemale ? "Princesa de ANU" : "Príncipe de ANU")}). Prólogo iniciado!");
            OnStateChanged?.Invoke();
            return ActionResult.Success($"Herói {cleanName} criado! Avançando para o Prólogo.");
        }

        /// <summary>
        /// Criação de Avatar Customizável (14 Corpos M01..M07 / F01..F07 — Início 100% Solo):
        /// - A campanha começa com o Avatar escolhido pelo jogador + o protagonista oficial (Kael/Aelira) na PT (2/5 ativos).
        /// - O Personagem Principal da história (Kael / Aelira) entra na PT desde o início como companheiro permanente (Nv. 1);
        ///   Heróis Lendários (Valerius Korr, Angelica, etc.) e Personagens de Classes atuam como NPCs e Membros Sazonais
        ///   que ENTRAM e SAEM da PT conforme eventos.
        /// </summary>
        public ActionResult ConfigureNewGameAvatar(AvatarCustomizationData customization)
        {
            if (customization == null)
                return ActionResult.Fail("Dados de customização do Avatar ausentes.");

            if (!AvatarCustomizationData.ValidateDisplayName(customization.DisplayName, out string cleanName, out string errKey))
                return ActionResult.Fail($"Nome de Avatar inválido ({errKey}). Use de 3 a 16 caracteres.");

            // Nova campanha: gera novo CampaignId e descarta qualquer checkpoint/vault de partidas anteriores!
            ResetCampaignIdentityForNewGame();

            var avatar = customization.Clone();
            avatar.DisplayName = cleanName;
            avatar.ArcanaClassId = AvatarCustomizationData.NormalizeStarterClassId(avatar.ArcanaClassId);
            avatar.Sanitize();
            avatar.IsConfigured = true;
            Avatar = avatar;

            string portraitId = CharacterPortraitCatalog.AvatarPortraitIdForPreset(avatar.BodyPresetId, avatar.IsFemale);

            if (Journey == null) Journey = new PlayerJourneyProgressState();
            Journey.HeroCreated = true;
            Journey.HeroName = avatar.DisplayName;
            Journey.HeroIsFemale = avatar.IsFemale;
            Journey.HeroPortraitId = CharacterPortraitCatalog.SanitizePortraitId(portraitId, avatar.IsFemale);
            CharacterPortraitCatalog.BindActiveHero(Journey.HeroPortraitId, avatar.IsFemale);
            Journey.PrologueCompleted = false;
            Journey.Chapter01Completed = false;
            Journey.Chapter02Completed = false;
            Journey.Chapter03Completed = false;
            Journey.Chapter04Completed = false;
            Journey.Chapter05Completed = false;
            Journey.Chapter06Completed = false;
            Journey.Chapter07Completed = false;
            Journey.Chapter08Completed = false;
            Journey.Chapter09Completed = false;
            Journey.Chapter10Completed = false;
            Journey.EpilogueCompleted = false;
            Journey.DwarfForgeMission = DwarfForgeMissionStage.NotStarted;
            WeaponEnchants = new WeaponEnchantProgressState();
            SyncSquadWeaponMasteryBonuses();
            VaelMoraProgressSerialized = "";
            FerrumIXProgressSerialized = "";
            NoZeroProgressSerialized = "";
            MiragemProgressSerialized = "";
            SelvaVyrProgressSerialized = "";
            FendaDestrocosProgressSerialized = "";
            EclipsePerpetuoProgressSerialized = "";
            MarDeNevoaProgressSerialized = "";
            CoracaoAnuProgressSerialized = "";
            CosmicStory = new CosmicStoryCampaignProgressState();
            SpaceBounties = new SpaceBountyBoardState();
            SpaceBounties.EnsureInitialized();
            HabitatDiscovery = new HabitatDiscoveryProgress();
            Journey.MotherShipUnlocked = false;
            Journey.FirstPlanetConquered = false;
            Journey.ConqueredPlanetIds = new List<string>();
            PlanetConquest.ResetForNewCampaign(Galaxy);
            Trade.RefreshContractBoard(Galaxy, Rng, maxActiveContracts: 4);
            GameplayTutorialFlow.ResetForNewGame(Journey);
            Journey.CurrentStage = PlayerJourneyStage.Prologue;
            IsInsideMotherShip = false;

            // Reseta integralmente estado de história, missões e recrutamento para a nova campanha
            Chapter01Trilogy = new Chapter01TrilogyProgressState();
            CenarioCBossDilemma = new KharDunCenarioCBossDilemmaState();
            Story = new StoryProgressState();
            SideQuests = new SideQuestProgressState();
            MainStory = new MainStoryChroniclesState
            {
                ProtagonistCustomName = avatar.CanonicalAllyId,
                ProtagonistIsFemale = avatar.CanonicalAllyIsFemale,
                ActiveBearerName = $"{avatar.CanonicalAllyId} ({ClassSkillBarAndCooldownSystem.BearerHonorific(avatar.CanonicalAllyIsFemale)})"
            };
            ResetPartyGroupToSoloLeader();

            // PT inicial 100% solo: APENAS um CombatUnitState novo do Avatar Customizado (sem nível/XP/skills/equipamentos antigos!)
            PlayerSquad.Clear();
            ReserveSquad.Clear();
            var leader = new CombatUnitState
            {
                UnitId = AvatarCustomizationData.AvatarLeaderUnitId,
                IsPlayerTeam = true,
                Level = 1
            };
            leader.UnitId = AvatarCustomizationData.AvatarLeaderUnitId;
            leader.Name = avatar.DisplayName;
            leader.BodyPresetId = avatar.BodyPresetId;
            leader.IsCanonicalAlly = false;
            leader.IsSeasonalEventMember = false;
            leader.SeasonalEventId = "";
            leader.IsPlayerTeam = true;
            leader.Level = 1;
            leader.ArcanaClassId = avatar.ArcanaClassId;
            string clonePathId = ClonePathCatalog.NormalizePathId(avatar.ClonePathId);
            avatar.ClonePathId = clonePathId;
            leader.BaseLineageId = clonePathId;
            ApplyStarterClassDefaultsToAvatarUnit(leader, avatar.ArcanaClassId);
            var clonePathDef = ClonePathCatalog.GetPath(clonePathId);
            if (clonePathDef != null && !string.IsNullOrEmpty(clonePathDef.StarterSkillId))
            {
                leader.SetSkillRank(clonePathDef.StarterSkillId, 1);
                SkillHotbarBindings.BindNewlyLearnedSkill(leader, clonePathDef.StarterSkillId);
            }
            PlayerSquad.Add(leader);

            // O protagonista oficial da história (Kael / Aelira, Príncipe/Princesa de ANU) entra na PT desde o início, no Nv. 1,
            // ao lado do herói criado. Lendários (Valerius etc.) e classes continuam entrando por eventos.
            var protagonistAlly = EnsureProtagonistInParty();

            CurrentSaveLocationLabel = "Prólogo — Cidadela de ANU";
            Log($"✦ Avatar {avatar.DisplayName} ({avatar.BodyPresetId} · {clonePathDef?.TitlePt ?? clonePathId} · {avatar.ArcanaClassId}) pronto! {(protagonistAlly != null ? protagonistAlly.Name : "O protagonista")} já está na sua PT desde o Nv. 1. Lendários e classes entrarão por eventos!");
            OnStateChanged?.Invoke();
            return ActionResult.Success($"Avatar {avatar.DisplayName} criado ({clonePathDef?.TitlePt ?? clonePathId})! {(protagonistAlly != null ? protagonistAlly.Name : "O protagonista")} acompanha você desde o início — demais aliados entram na PT conforme os eventos.");
        }

        private void ResetPartyGroupToSoloLeader()
        {
            if (Party == null) return;
            while (Party.Count > 1)
                Party.TryRemoveLastAlly(out _);
        }

        private void RemoveUnrecruitedAndNonSeasonalCompanionsForNewCampaign()
        {
            if (PlayerSquad != null && PlayerSquad.Count > 1)
                PlayerSquad.RemoveRange(1, PlayerSquad.Count - 1);
            ReserveSquad?.Clear();
        }

        private static void ApplyStarterClassDefaultsToAvatarUnit(CombatUnitState unit, string starterClassId)
        {
            if (unit == null) return;
            var prof = ArcanaProfessionCatalog.GetProfile(starterClassId);
            if (prof != null)
            {
                unit.BaseMaxHp = prof.DefaultMaxHp;
                unit.BaseMaxMp = prof.DefaultMaxMp;
                unit.BaseAtk = prof.DefaultAtk;
                unit.BaseMag = prof.DefaultMag;
                unit.BaseDef = prof.DefaultDef;
                unit.BaseSpeed = prof.DefaultSpeed;
                unit.CurrentHp = unit.MaxHp;
                unit.CurrentMp = unit.MaxMp;
            }
            // Equipamento inicial G1 do Avatar
            bool isBio = string.Equals(starterClassId, AvatarCustomizationData.StarterClassBioAlquimista, StringComparison.OrdinalIgnoreCase);
            unit.EquippedWeaponId = isBio ? "w2r_t2_cajado_eter" : "w1m_t1_lamina_titanio";
            unit.EquippedShieldOrOffhandId = isBio ? "" : "esc_t1_broquel_titanio";
            unit.EquippedPetId = StarterPetItemId;
        }

        // =========================================================================
        // SISTEMA DE ALIADOS SAZONAIS / DE EVENTOS NA PT (PRINCIPAIS, LENDÁRIOS E CLASSES)
        // =========================================================================

        /// <summary>
        /// Insere Kael ou Aelira (Personagem Principal da Crônica) como aliado sazonal vinculado a um evento específico.
        /// Nunca é chamado no início automático da campanha — somente quando um evento de história/sazonal dispara.
        /// </summary>
        public CombatUnitState JoinSeasonalCanonicalAllyForEvent(string eventId, bool? forceFemale = null)
        {
            string cleanEventId = string.IsNullOrWhiteSpace(eventId) ? "story_canonical_ally" : eventId.Trim();
            bool allyFemale = forceFemale ?? (Avatar != null && Avatar.CanonicalAllyIsFemale);
            string allyUnitId = allyFemale
                ? AvatarCustomizationData.CanonicalAllyUnitIdAelira
                : AvatarCustomizationData.CanonicalAllyUnitIdKael;
            string allyName = allyFemale
                ? AvatarCustomizationData.CanonicalAllyAelira
                : AvatarCustomizationData.CanonicalAllyKael;

            // Evita duplicar Kael e Aelira ao mesmo tempo caso o evento alterne o herdeiro (devolve gear não-relíquia antes de remover)
            string oppositeId = allyFemale
                ? AvatarCustomizationData.CanonicalAllyUnitIdKael
                : AvatarCustomizationData.CanonicalAllyUnitIdAelira;
            RemoveFromRosterReturningGear(PlayerSquad, u => string.Equals(u.UnitId, oppositeId, StringComparison.OrdinalIgnoreCase) && !IsPermanentProtagonistCompanion(u));
            RemoveFromRosterReturningGear(ReserveSquad, u => string.Equals(u.UnitId, oppositeId, StringComparison.OrdinalIgnoreCase) && !IsPermanentProtagonistCompanion(u));

            CombatUnitState ally = FindRosterUnit(allyUnitId);
            int targetLv = PlayerSquad.Count > 0 && PlayerSquad[0] != null ? Math.Max(1, PlayerSquad[0].Level) : 1;

            if (ally == null)
            {
                ally = new CombatUnitState
                {
                    UnitId = allyUnitId,
                    Name = allyName,
                    BodyPresetId = allyFemale ? AvatarCustomizationData.DefaultBodyPresetFemale : AvatarCustomizationData.DefaultBodyPresetMale,
                    IsCanonicalAlly = true,
                    IsSeasonalEventMember = true,
                    SeasonalEventId = cleanEventId,
                    IsPlayerTeam = true,
                    Level = targetLv,
                    BaseMaxHp = 135,
                    BaseMaxMp = 55,
                    BaseAtk = 22,
                    BaseMag = 18,
                    BaseDef = 13,
                    BaseSpeed = 12,
                    ArcanaClassId = ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                    BaseLineageId = ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                    EquippedWeaponId = DestinyCrystalGems.SwordOfDestinyItemId,
                    EquippedShieldOrOffhandId = StarterShieldItemId,
                    EquippedRingId = "key_anel_dimensional"
                };
                EnsureProtagonistHeirLineageAndSkills(ally, allowClassMigrationFromDefaultSucateiro: true);
                ally.CurrentHp = ally.MaxHp;
                ally.CurrentMp = ally.MaxMp;
                AddEventCompanionToSquadOrReserve(ally);
            }
            else if (IsPermanentProtagonistCompanion(ally))
            {
                // Já é companheiro permanente da PT: garante linhagem Herdeiro de ANU e não o torna sazonal.
                EnsureProtagonistHeirLineageAndSkills(ally, allowClassMigrationFromDefaultSucateiro: true);
                return ally;
            }
            else
            {
                ally.Name = allyName;
                ally.IsCanonicalAlly = true;
                ally.IsSeasonalEventMember = true;
                ally.SeasonalEventId = cleanEventId;
                EnsureProtagonistHeirLineageAndSkills(ally, allowClassMigrationFromDefaultSucateiro: true);
                if (string.IsNullOrEmpty(ally.EquippedWeaponId))
                    ally.EquippedWeaponId = DestinyCrystalGems.SwordOfDestinyItemId;
                if (string.IsNullOrEmpty(ally.EquippedRingId))
                    ally.EquippedRingId = "key_anel_dimensional";
            }

            Log($"✦ [Evento: {cleanEventId}] {allyName} juntou-se temporariamente à Party!");
            OnStateChanged?.Invoke();
            return ally;
        }

        /// <summary>
        /// Compatibilidade explícita para eventos que convocam Kael/Aelira para a Party.
        /// Nunca é chamado automaticamente na criação do Avatar ou restauração de save.
        /// </summary>
        public CombatUnitState EnsureCanonicalAllyInSlot2()
        {
            if (Avatar == null || !Avatar.IsConfigured) return null;
            return JoinSeasonalCanonicalAllyForEvent("story_canonical_ally", Avatar.CanonicalAllyIsFemale);
        }

        // =========================================================================
        // PROTAGONISTA OFICIAL DA HISTÓRIA (Kael / Aelira) — COMPANHEIRO PERMANENTE DA PT DESDE O NV. 1
        // =========================================================================

        /// <summary>Marca (em <see cref="CombatUnitState.SeasonalEventId"/>) o Kael/Aelira permanente da PT, que NÃO é sazonal.</summary>
        public const string ProtagonistPartyEventId = "story_protagonist_party";
        public const string ProtagonistPartyMemberIdKael = "party_kael";
        public const string ProtagonistPartyMemberIdAelira = "party_aelira";

        /// <summary>True para o Kael/Aelira permanente da PT (IsCanonicalAlly, fora de evento, com a marca <see cref="ProtagonistPartyEventId"/>).</summary>
        public static bool IsPermanentProtagonistCompanion(CombatUnitState u) =>
            u != null
            && u.IsCanonicalAlly
            && !u.IsSeasonalEventMember
            && string.Equals(u.SeasonalEventId, ProtagonistPartyEventId, StringComparison.Ordinal);

        /// <summary>O Kael/Aelira permanente do elenco (PT ativa ou reserva), se existir.</summary>
        public CombatUnitState FindProtagonistCompanion()
        {
            CombatUnitState Find(List<CombatUnitState> list) =>
                list?.Find(IsPermanentProtagonistCompanion);
            return Find(PlayerSquad) ?? Find(ReserveSquad);
        }

        private bool IsRealCampaignForProtagonistParty() =>
            IsInChapter01KharDun
            || (Avatar != null && Avatar.IsConfigured)
            || (Journey != null && (Journey.HeroCreated || Journey.CurrentStage == PlayerJourneyStage.Chapter01_KharDun));

        /// <summary>
        /// Regra de escolha do companheiro oficial:
        /// 1) Avatar configurado: respeita a escolha "Herdeiro da Crônica" da criação (Kael por padrão, ou Aelira);
        /// 2) saves antigos / herói legado (sem escolha): o de gênero OPOSTO ao herói criado;
        /// 3) se o herói criado tem o mesmo nome do escolhido (ex.: herói "Kael"), usa o outro, para nunca haver dois com o mesmo nome.
        /// </summary>
        public bool ResolveProtagonistAllyIsFemale()
        {
            bool heroFemale = Avatar != null ? Avatar.IsFemale : (Journey != null && Journey.HeroIsFemale);
            bool allyFemale = Avatar != null && Avatar.IsConfigured
                ? Avatar.CanonicalAllyIsFemale
                : !heroFemale;

            string heroName = Avatar != null && !string.IsNullOrWhiteSpace(Avatar.DisplayName)
                ? Avatar.DisplayName
                : (Journey != null ? Journey.HeroName : null);
            if (!string.IsNullOrWhiteSpace(heroName))
            {
                string allyName = allyFemale ? AvatarCustomizationData.CanonicalAllyAelira : AvatarCustomizationData.CanonicalAllyKael;
                if (string.Equals(heroName.Trim(), allyName, StringComparison.OrdinalIgnoreCase))
                    allyFemale = !allyFemale;
            }
            return allyFemale;
        }

        /// <summary>
        /// Garante o protagonista oficial (Kael ou Aelira) como companheiro PERMANENTE da PT, separado do herói criado, uma única vez:
        /// novo jogo → Nv. 1; save antigo → entra com o nível do líder. Idempotente. Não fica no lugar do Valerius (que assume o slot 2 ao entrar).
        /// Só age em campanha real (Avatar configurado, herói criado ou Capítulo I ativo).
        /// </summary>
        public CombatUnitState EnsureProtagonistInParty()
        {
            if (PlayerSquad == null || ReserveSquad == null || PlayerSquad.Count == 0) return null;
            if (!IsRealCampaignForProtagonistParty()) return null;

            bool allyFemale = ResolveProtagonistAllyIsFemale();
            string unitId = allyFemale ? AvatarCustomizationData.CanonicalAllyUnitIdAelira : AvatarCustomizationData.CanonicalAllyUnitIdKael;
            string oppositeId = allyFemale ? AvatarCustomizationData.CanonicalAllyUnitIdKael : AvatarCustomizationData.CanonicalAllyUnitIdAelira;
            string name = allyFemale ? AvatarCustomizationData.CanonicalAllyAelira : AvatarCustomizationData.CanonicalAllyKael;
            string memberId = allyFemale ? ProtagonistPartyMemberIdAelira : ProtagonistPartyMemberIdKael;
            string oppositeMemberId = allyFemale ? ProtagonistPartyMemberIdKael : ProtagonistPartyMemberIdAelira;

            // Nunca os dois ao mesmo tempo (a escolha do Avatar pode ter mudado); devolve gear não-relíquia antes de remover
            RemoveFromRosterReturningGear(PlayerSquad, u => string.Equals(u.UnitId, oppositeId, StringComparison.OrdinalIgnoreCase) && !u.IsSeasonalEventMember);
            RemoveFromRosterReturningGear(ReserveSquad, u => string.Equals(u.UnitId, oppositeId, StringComparison.OrdinalIgnoreCase) && !u.IsSeasonalEventMember);

            CombatUnitState leader = PlayerSquad[0];
            int leaderLevel = leader != null ? Math.Max(1, leader.Level) : 1;

            CombatUnitState ally = FindRosterUnit(unitId);
            bool created = false;
            if (ally == null)
            {
                ally = CreateProtagonistCompanionUnit(unitId, name, allyFemale, leaderLevel);
                created = true;
            }
            // Adota (sem recriar) um Kael/Aelira legado ou de evento já presente: vira permanente e mantém nível/itens.
            ally.IsCanonicalAlly = true;
            ally.IsSeasonalEventMember = false;
            ally.SeasonalEventId = ProtagonistPartyEventId;
            ally.IsPlayerTeam = true;
            ally.Name = name;
            EnsureProtagonistHeirLineageAndSkills(ally, allowClassMigrationFromDefaultSucateiro: true);
            if (string.IsNullOrEmpty(ally.BodyPresetId))
                ally.BodyPresetId = allyFemale ? AvatarCustomizationData.DefaultBodyPresetFemale : AvatarCustomizationData.DefaultBodyPresetMale;

            if (created)
            {
                // Slot 2 da PT (logo após o líder); atrás do Valerius se ele já estiver no slot 2 (save antigo)
                bool inSquad = PlayerSquad.Contains(ally) || ReserveSquad.Contains(ally);
                if (!inSquad)
                {
                    if (PlayerSquad.Count < MaxActivePartySize)
                    {
                        int at = PlayerSquad.Count > 1 && IsValeriusKorrUnit(PlayerSquad[1]) ? 2 : 1;
                        PlayerSquad.Insert(Math.Min(at, PlayerSquad.Count), ally);
                    }
                    else
                    {
                        ReserveSquad.Add(ally);
                    }
                }
                Log($"✦ {name}, o {(allyFemale ? "Princesa" : "Príncipe")} de ANU, juntou-se à sua PT (Nv. {ally.Level}).");
            }

            // Party FFXI (arena/IA de aliados): espelha o membro, sem passar do limite de 5.
            if (Party != null)
            {
                if (Party.Contains(oppositeMemberId)) Party.TryRemoveMember(oppositeMemberId, out _);
                if (!Party.Contains(memberId))
                    Party.TryAddMember(memberId, leaderLevel, out _);
                var spec = Party.Members.Find(m => string.Equals(m.MemberId, memberId, StringComparison.OrdinalIgnoreCase));
                if (spec != null) spec.Level = Math.Max(1, ally.Level);
            }

            if (created) OnStateChanged?.Invoke();
            return ally;
        }

        /// <summary>
        /// Garante que o Personagem Principal canônico (Kael / Aelira) possua sua Tier Base oficial
        /// (`herdeiro_anu`) e suas habilidades iniciais do Herdeiro de ANU (`anu_corte_soberano` e `anu_lamina_astral`),
        /// migrando automaticamente saves antigos onde ele havia entrado com Sucateiro/Clone sem ranks investidos.
        /// </summary>
        private static void EnsureProtagonistHeirLineageAndSkills(CombatUnitState unit, bool allowClassMigrationFromDefaultSucateiro)
        {
            if (unit == null) return;
            unit.BaseLineageId = ClassSkillBarAndCooldownSystem.ProtagonistClassId;
            // Saves antigos: Kael/Aelira mostravam a árvore CLONE · SOLDADO; devolve o JP investido nela (idempotente).
            SkillTreeSystem.RefundOffLineageBaseTierRanks(unit);

            bool hasTrainedSucateiro = false;
            if (unit.SkillRanks != null)
            {
                for (int i = 0; i < unit.SkillRanks.Count; i++)
                {
                    var sr = unit.SkillRanks[i];
                    if (sr != null && sr.Rank > 0 && !string.IsNullOrEmpty(sr.SkillId)
                        && sr.SkillId.StartsWith("suc_", StringComparison.OrdinalIgnoreCase))
                    {
                        hasTrainedSucateiro = true;
                        break;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(unit.ArcanaClassId)
                || (allowClassMigrationFromDefaultSucateiro
                    && string.Equals(unit.ArcanaClassId, AvatarCustomizationData.StarterClassSucateiro, StringComparison.OrdinalIgnoreCase)
                    && !hasTrainedSucateiro))
            {
                unit.ArcanaClassId = ClassSkillBarAndCooldownSystem.ProtagonistClassId;
            }

            if (unit.UnlockedSkillIds == null) unit.UnlockedSkillIds = new List<string>();
            if (!unit.UnlockedSkillIds.Contains("anu_corte_soberano")) unit.UnlockedSkillIds.Add("anu_corte_soberano");
            if (!unit.UnlockedSkillIds.Contains("anu_lamina_astral")) unit.UnlockedSkillIds.Add("anu_lamina_astral");
            if (unit.GetSkillRank("anu_corte_soberano") <= 0) unit.SetSkillRank("anu_corte_soberano", 1);
            if (unit.GetSkillRank("anu_lamina_astral") <= 0) unit.SetSkillRank("anu_lamina_astral", 1);
            SkillHotbarBindings.BindNewlyLearnedSkill(unit, "anu_corte_soberano");
            SkillHotbarBindings.BindNewlyLearnedSkill(unit, "anu_lamina_astral");
        }

        private static CombatUnitState CreateProtagonistCompanionUnit(string unitId, string name, bool female, int level)
        {
            var unit = new CombatUnitState
            {
                UnitId = unitId,
                Name = name,
                BodyPresetId = female ? AvatarCustomizationData.DefaultBodyPresetFemale : AvatarCustomizationData.DefaultBodyPresetMale,
                IsCanonicalAlly = true,
                IsSeasonalEventMember = false,
                SeasonalEventId = ProtagonistPartyEventId,
                IsPlayerTeam = true,
                Level = 1,
                ArcanaClassId = ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                BaseLineageId = ClassSkillBarAndCooldownSystem.ProtagonistClassId
            };
            // Mesmos atributos base e equipamento T1 equilibrado no Nv. 1 (sem duplicar relíquias únicas)
            ApplyStarterClassDefaultsToAvatarUnit(unit, AvatarCustomizationData.StarterClassSucateiro);
            EnsureProtagonistHeirLineageAndSkills(unit, allowClassMigrationFromDefaultSucateiro: true);
            unit.EquippedPetId = "";
            unit.CurrentHp = unit.MaxHp;
            unit.CurrentMp = unit.MaxMp;
            // Save antigo: entra no nível do líder, subindo como qualquer outro membro
            while (unit.Level < level)
            {
                int needed = Math.Max(1, ExperienceSystem.XpForNextLevel(unit.Level) - unit.Experience);
                int before = unit.Level;
                ExperienceSystem.AwardExperience(unit, needed, 0, null);
                if (unit.Level <= before) break;
            }
            unit.CurrentHp = unit.MaxHp;
            unit.CurrentMp = unit.MaxMp;
            return unit;
        }

        /// <summary>
        /// Insere qualquer Herói Lendário (Valerius Korr, Angelica Solis, Dante Ferros, Rhea Voss, etc.)
        /// como aliado sazonal de evento na PT (entrando e saindo conforme o ciclo do evento).
        /// </summary>
        public CombatUnitState JoinSeasonalLegendaryForEvent(string legendaryId, string eventId)
        {
            if (string.IsNullOrWhiteSpace(legendaryId)) return null;
            string cleanEventId = string.IsNullOrWhiteSpace(eventId) ? "seasonal_legendary_event" : eventId.Trim();
            var leg = AetherChroniclesCatalog.GetLegendary(legendaryId);
            string unitId = string.Equals(legendaryId, PartyCompanionIds.ValeriusLegendaryId, StringComparison.OrdinalIgnoreCase)
                ? "party_valerius"
                : ("party_" + legendaryId.Trim().ToLowerInvariant());

            CombatUnitState existing = FindRosterUnit(unitId);
            if (existing != null)
            {
                if (!existing.IsSeasonalEventMember)
                {
                    EnsureUniqueWeaponForLegendaryUnit(existing);
                    return existing;
                }
                existing.IsSeasonalEventMember = true;
                existing.SeasonalEventId = cleanEventId;
                EnsureUniqueWeaponForLegendaryUnit(existing);
                OnStateChanged?.Invoke();
                return existing;
            }

            int targetLv = PlayerSquad.Count > 0 && PlayerSquad[0] != null ? Math.Max(1, PlayerSquad[0].Level) : 1;
            var unit = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(targetLv);
            unit.UnitId = unitId;
            unit.Name = leg != null && !string.IsNullOrWhiteSpace(leg.Name) ? leg.Name : legendaryId;
            unit.IsPlayerTeam = true;
            unit.IsCanonicalAlly = false;
            unit.IsSeasonalEventMember = true;
            unit.SeasonalEventId = cleanEventId;
            unit.BaseLineageId = leg != null ? leg.Id : legendaryId.Trim().ToLowerInvariant();
            unit.ArcanaClassId = unit.BaseLineageId;
            EnsureUniqueWeaponForLegendaryUnit(unit);
            AddEventCompanionToSquadOrReserve(unit);

            Log($"✦ [Evento: {cleanEventId}] Herói Lendário {unit.Name} entrou na Party!");
            OnStateChanged?.Invoke();
            return unit;
        }

        /// <summary>
        /// Insere um Personagem de Classe (ex.: Vanguarda, Cibermonge, Cronomante Estelar) como NPC aliado sazonal de evento.
        /// </summary>
        public CombatUnitState JoinSeasonalClassNpcForEvent(string classId, string displayName, string eventId, bool isFemale = false)
        {
            if (string.IsNullOrWhiteSpace(classId)) return null;
            string cleanClass = classId.Trim().ToLowerInvariant();
            string cleanEventId = string.IsNullOrWhiteSpace(eventId) ? "seasonal_class_event" : eventId.Trim();
            string unitId = $"party_event_{cleanClass}";

            CombatUnitState existing = FindRosterUnit(unitId);
            if (existing != null)
            {
                existing.IsSeasonalEventMember = true;
                existing.SeasonalEventId = cleanEventId;
                OnStateChanged?.Invoke();
                return existing;
            }

            var prof = ArcanaProfessionCatalog.GetProfile(cleanClass);
            int targetLv = PlayerSquad.Count > 0 && PlayerSquad[0] != null ? Math.Max(1, PlayerSquad[0].Level) : 1;
            var unit = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(targetLv);
            unit.UnitId = unitId;
            unit.Name = !string.IsNullOrWhiteSpace(displayName)
                ? displayName.Trim()
                : (prof != null && !string.IsNullOrWhiteSpace(prof.RoleTitlePt) ? prof.RoleTitlePt : cleanClass);
            unit.BodyPresetId = isFemale ? AvatarCustomizationData.DefaultBodyPresetFemale : AvatarCustomizationData.DefaultBodyPresetMale;
            unit.IsPlayerTeam = true;
            unit.IsCanonicalAlly = false;
            unit.IsSeasonalEventMember = true;
            unit.SeasonalEventId = cleanEventId;
            unit.BaseLineageId = SkillTreeSystem.CloneSoldierBaseLineageId;
            unit.ArcanaClassId = cleanClass;
            if (prof != null)
            {
                unit.BaseMaxHp = Math.Max(unit.BaseMaxHp, prof.DefaultMaxHp);
                unit.BaseMaxMp = Math.Max(unit.BaseMaxMp, prof.DefaultMaxMp);
                unit.BaseAtk = Math.Max(unit.BaseAtk, prof.DefaultAtk);
                unit.BaseMag = Math.Max(unit.BaseMag, prof.DefaultMag);
                unit.BaseDef = Math.Max(unit.BaseDef, prof.DefaultDef);
                unit.BaseSpeed = Math.Max(unit.BaseSpeed, prof.DefaultSpeed);
                unit.CurrentHp = unit.MaxHp;
                unit.CurrentMp = unit.MaxMp;
            }
            AddEventCompanionToSquadOrReserve(unit);

            Log($"✦ [Evento: {cleanEventId}] Aliado de Classe {unit.Name} ({cleanClass}) entrou na Party!");
            OnStateChanged?.Invoke();
            return unit;
        }

        private void AddEventCompanionToSquadOrReserve(CombatUnitState companion)
        {
            if (companion == null) return;
            if (PlayerSquad.Count < MaxActivePartySize)
                PlayerSquad.Add(companion);
            else if (!ReserveSquad.Contains(companion))
                ReserveSquad.Add(companion);
        }

        /// <summary>
        /// Remove da Party (ativa e reserva) todos os aliados sazonais vinculados ao <paramref name="eventId"/> ao encerrar o evento,
        /// devolvendo com segurança itens equipados pelo jogador à bolsa e restaurando o Avatar do jogador na liderança se necessário.
        /// </summary>
        public int LeaveSeasonalEventCompanions(string eventId)
        {
            if (string.IsNullOrWhiteSpace(eventId)) return 0;
            string cleanEventId = eventId.Trim();
            int removed = 0;

            for (int i = PlayerSquad.Count - 1; i >= 0; i--)
            {
                var u = PlayerSquad[i];
                if (u != null && u.IsSeasonalEventMember
                    && !string.Equals(u.UnitId, AvatarCustomizationData.AvatarLeaderUnitId, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(u.SeasonalEventId, cleanEventId, StringComparison.OrdinalIgnoreCase))
                {
                    ReturnNonRelicGearToInventoryBeforeLeaving(u);
                    PlayerSquad.RemoveAt(i);
                    Party?.TryRemoveMember(u.UnitId, out _);
                    removed++;
                }
            }

            for (int i = ReserveSquad.Count - 1; i >= 0; i--)
            {
                var u = ReserveSquad[i];
                if (u != null && u.IsSeasonalEventMember
                    && !string.Equals(u.UnitId, AvatarCustomizationData.AvatarLeaderUnitId, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(u.SeasonalEventId, cleanEventId, StringComparison.OrdinalIgnoreCase))
                {
                    ReturnNonRelicGearToInventoryBeforeLeaving(u);
                    ReserveSquad.RemoveAt(i);
                    Party?.TryRemoveMember(u.UnitId, out _);
                    removed++;
                }
            }

            EnsurePlayerAvatarAtLeaderSlotIfPresent();
            EnsureProtagonistInParty();
            if (removed > 0)
            {
                Log($"✦ [Evento: {cleanEventId}] {removed} aliado(s) sazonal(is) deixaram a Party ao encerrar o evento.");
                OnStateChanged?.Invoke();
            }
            return removed;
        }

        /// <summary>Remove um aliado específico (sazonal ou convidado) da Party por UnitId, preservando o Avatar do jogador.</summary>
        public bool LeaveSeasonalCompanionByUnitId(string unitId)
        {
            if (string.IsNullOrWhiteSpace(unitId)) return false;
            if (string.Equals(unitId, AvatarCustomizationData.AvatarLeaderUnitId, StringComparison.OrdinalIgnoreCase))
                return false;

            bool removed = false;
            for (int i = PlayerSquad.Count - 1; i >= 0; i--)
            {
                var u = PlayerSquad[i];
                if (u != null && string.Equals(u.UnitId, unitId, StringComparison.OrdinalIgnoreCase))
                {
                    ReturnNonRelicGearToInventoryBeforeLeaving(u);
                    PlayerSquad.RemoveAt(i);
                    Party?.TryRemoveMember(u.UnitId, out _);
                    removed = true;
                }
            }
            for (int i = ReserveSquad.Count - 1; i >= 0; i--)
            {
                var u = ReserveSquad[i];
                if (u != null && string.Equals(u.UnitId, unitId, StringComparison.OrdinalIgnoreCase))
                {
                    ReturnNonRelicGearToInventoryBeforeLeaving(u);
                    ReserveSquad.RemoveAt(i);
                    Party?.TryRemoveMember(u.UnitId, out _);
                    removed = true;
                }
            }

            if (removed)
            {
                EnsurePlayerAvatarAtLeaderSlotIfPresent();
                OnStateChanged?.Invoke();
            }
            return removed;
        }

        private void RemoveFromRosterReturningGear(List<CombatUnitState> list, Predicate<CombatUnitState> predicate)
        {
            if (list == null || predicate == null) return;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var u = list[i];
                if (u != null && predicate(u))
                {
                    ReturnNonRelicGearToInventoryBeforeLeaving(u);
                    list.RemoveAt(i);
                }
            }
        }

        private void ReturnNonRelicGearToInventoryBeforeLeaving(CombatUnitState departing)
        {
            if (departing == null) return;
            // Relíquias nativas de NPCs canônicos (ex.: Espada do Destino/Anel Dimensional de Kael/Aelira)
            // e arma única nativa emprestada a herói lendário sazonal pertencem ao NPC, não duplicam na bolsa.
            bool isCanonical = departing.IsCanonicalAlly;
            string nativeLegendaryWeaponId = departing.IsSeasonalEventMember
                ? ResolveLegendaryUniqueWeaponId(departing)
                : null;

            bool IsNativeBorrowedRelic(string itemId)
            {
                if (isCanonical && (string.Equals(itemId, DestinyCrystalGems.SwordOfDestinyItemId, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(itemId, StarterShieldItemId, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(itemId, "key_anel_dimensional", StringComparison.OrdinalIgnoreCase)))
                    return true;
                if (!string.IsNullOrEmpty(nativeLegendaryWeaponId)
                    && string.Equals(itemId, nativeLegendaryWeaponId, StringComparison.OrdinalIgnoreCase))
                    return true;
                return false;
            }

            if (departing.SocketedGems != null && departing.SocketedGems.Count > 0)
            {
                if (Inventory != null)
                {
                    GemSocketRules.TryReturnAllGemsFromSlots(departing, Inventory, GemSocketRules.SocketableSlots, out _);
                    for (int i = 0; i < departing.SocketedGems.Count; i++)
                    {
                        var gemEntry = departing.SocketedGems[i];
                        if (gemEntry == null || string.IsNullOrWhiteSpace(gemEntry.GemItemId))
                            continue;
                        string cleanGemId = gemEntry.GemItemId.Trim();
                        var gemDef = ItemCatalog.Get(cleanGemId) ?? ItemCatalog.Get(cleanGemId.ToLowerInvariant());
                        if (gemDef == null || !GemSocketRules.IsSocketableId(gemDef.Id))
                            continue;
                        string canonicalGemId = !string.IsNullOrEmpty(gemDef.Id) ? gemDef.Id : cleanGemId;
                        TryAddItemOrOverflow(canonicalGemId, 1, out _, out _);
                    }
                }
                departing.SocketedGems.Clear();
            }

            void ReturnAndClear(ref string slot)
            {
                string id = slot;
                if (string.IsNullOrWhiteSpace(id))
                {
                    slot = null;
                    return;
                }
                string cleanId = id.Trim();
                var def = ItemCatalog.Get(cleanId) ?? ItemCatalog.Get(cleanId.ToLowerInvariant());
                if (!IsNativeBorrowedRelic(cleanId) && Inventory != null && def != null)
                {
                    string canonicalId = !string.IsNullOrEmpty(def.Id) ? def.Id : cleanId;
                    if (!Inventory.AddItem(canonicalId, 1))
                        Log($"[Aviso] Inventário cheio ao devolver '{canonicalId}' de {departing.Name}.");
                }
                slot = null;
            }

            ReturnAndClear(ref departing.EquippedHeadpieceId);
            ReturnAndClear(ref departing.EquippedArmorId);
            ReturnAndClear(ref departing.EquippedArmId);
            ReturnAndClear(ref departing.EquippedForearmId);
            ReturnAndClear(ref departing.EquippedGlovesId);
            ReturnAndClear(ref departing.EquippedLegShinKneeId);
            ReturnAndClear(ref departing.EquippedFeetId);
            ReturnAndClear(ref departing.EquippedNecklaceId);
            ReturnAndClear(ref departing.EquippedRingId);
            ReturnAndClear(ref departing.EquippedRing2Id);
            ReturnAndClear(ref departing.EquippedWeaponId);
            ReturnAndClear(ref departing.EquippedShieldOrOffhandId);
            ReturnAndClear(ref departing.EquippedHiddenWeaponId);
            ReturnAndClear(ref departing.EquippedPetId);
        }

        private void EnsurePlayerAvatarAtLeaderSlotIfPresent()
        {
            if (PlayerSquad == null || PlayerSquad.Count == 0) return;
            if (PartyLeaderSwitchRules.IsProtagonistUnit(PlayerSquad[0])) return;
            for (int i = 1; i < PlayerSquad.Count; i++)
            {
                if (PlayerSquad[i] != null && PartyLeaderSwitchRules.IsProtagonistUnit(PlayerSquad[i]))
                {
                    // Se o líder atual em PlayerSquad[0] já é um membro válido e vivo da party (ex.: troca ativa via [TAB]), preserva o líder atual!
                    if (PlayerSquad[0] != null && !PlayerSquad[0].IsDowned && PlayerSquad[0].CurrentHp > 0)
                        return;
                    var av = PlayerSquad[i];
                    PlayerSquad.RemoveAt(i);
                    PlayerSquad.Insert(0, av);
                    return;
                }
            }
            for (int i = 0; i < ReserveSquad.Count; i++)
            {
                if (ReserveSquad[i] != null && PartyLeaderSwitchRules.IsProtagonistUnit(ReserveSquad[i]))
                {
                    var av = ReserveSquad[i];
                    ReserveSquad.RemoveAt(i);
                    PlayerSquad.Insert(0, av);
                    while (PlayerSquad.Count > MaxActivePartySize)
                    {
                        var overflow = PlayerSquad[PlayerSquad.Count - 1];
                        PlayerSquad.RemoveAt(PlayerSquad.Count - 1);
                        if (overflow != null && !ReserveSquad.Contains(overflow))
                            ReserveSquad.Insert(0, overflow);
                    }
                    SanitizePartyAndReserveRoster();
                    SyncLegacyPartyIdsWithActiveSquad();
                    return;
                }
            }
        }

        /// <summary>
        /// Restaura os dados de Avatar a partir do save local ou VPS, migrando automaticamente saves antigos (Version &lt; 5),
        /// curando retratos salvos antes da separação Avatar (M01..F07) e limpando Kael/Aelira não-sazonais inseridos em versões anteriores.
        /// </summary>
        public void RestoreAvatarCustomization(AvatarCustomizationData savedAvatar)
        {
            if (savedAvatar != null && savedAvatar.IsConfigured)
            {
                Avatar = savedAvatar.Clone();
                Avatar.Sanitize();
                Avatar.IsConfigured = true;

                // Encontra explicitamente o Avatar (mesmo se o jogador salvou após trocar de líder via [TAB] ou na Reserva)
                CombatUnitState avatarUnit = null;
                for (int i = 0; i < PlayerSquad.Count; i++)
                {
                    var u = PlayerSquad[i];
                    if (u != null && string.Equals(u.UnitId, AvatarCustomizationData.AvatarLeaderUnitId, StringComparison.OrdinalIgnoreCase))
                    {
                        avatarUnit = u;
                        break;
                    }
                }
                if (avatarUnit == null && ReserveSquad != null)
                {
                    for (int i = 0; i < ReserveSquad.Count; i++)
                    {
                        var u = ReserveSquad[i];
                        if (u != null && string.Equals(u.UnitId, AvatarCustomizationData.AvatarLeaderUnitId, StringComparison.OrdinalIgnoreCase))
                        {
                            avatarUnit = u;
                            break;
                        }
                    }
                }
                if (avatarUnit == null && PlayerSquad.Count > 0 && PlayerSquad[0] != null
                    && PartyLeaderSwitchRules.IsProtagonistUnit(PlayerSquad[0]))
                {
                    avatarUnit = PlayerSquad[0];
                    avatarUnit.UnitId = AvatarCustomizationData.AvatarLeaderUnitId;
                }
                if (avatarUnit != null)
                {
                    avatarUnit.BodyPresetId = Avatar.BodyPresetId;
                    avatarUnit.IsCanonicalAlly = false;
                    avatarUnit.IsSeasonalEventMember = false;
                    avatarUnit.SeasonalEventId = "";
                    string savedPathId = ClonePathCatalog.NormalizePathId(Avatar.ClonePathId);
                    Avatar.ClonePathId = savedPathId;
                    if (string.IsNullOrWhiteSpace(avatarUnit.BaseLineageId)
                        || !ClonePathCatalog.IsClonePathId(avatarUnit.BaseLineageId))
                    {
                        // Herói criado nunca usa Herdeiro de ANU, Herói Único (ex.: Grão-Arquiteto da Lâmina) nem Clone/Soldado.
                        avatarUnit.BaseLineageId = savedPathId;
                        if (AetherChroniclesCatalog.GetLegendary(avatarUnit.ArcanaClassId) != null
                            || ClassSkillBarAndCooldownSystem.IsProtagonistClassName(avatarUnit.ArcanaClassId))
                            avatarUnit.ArcanaClassId = string.IsNullOrWhiteSpace(Avatar.ArcanaClassId) ? AvatarCustomizationData.StarterClassSucateiro : Avatar.ArcanaClassId;
                    }
                    else if (ClonePathCatalog.IsClonePathId(avatarUnit.BaseLineageId))
                    {
                        Avatar.ClonePathId = ClonePathCatalog.NormalizePathId(avatarUnit.BaseLineageId);
                    }
                    int avatarRefund = SkillTreeSystem.RefundOffLineageBaseTierRanks(avatarUnit);
                    if (avatarRefund > 0)
                        Log($"✦ Árvore do herói corrigida para a Raiz do Clone: {avatarRefund} JP devolvidos.");
                    var pathDef = ClonePathCatalog.GetPath(Avatar.ClonePathId);
                    if (pathDef != null && !string.IsNullOrEmpty(pathDef.StarterSkillId) && avatarUnit.GetSkillRank(pathDef.StarterSkillId) <= 0)
                    {
                        avatarUnit.SetSkillRank(pathDef.StarterSkillId, 1);
                        SkillHotbarBindings.BindNewlyLearnedSkill(avatarUnit, pathDef.StarterSkillId);
                    }
                }

                // Auto-cura retrato do Avatar caso um save anterior tenha gravado o fallback de Aelira/Kael
                string expectedAvatarPortrait = CharacterPortraitCatalog.AvatarPortraitIdForPreset(Avatar.BodyPresetId, Avatar.IsFemale);
                if (Journey == null) Journey = new PlayerJourneyProgressState();
                Journey.HeroIsFemale = Avatar.IsFemale;
                if (!CharacterPortraitCatalog.IsAvatarPortraitId(Journey.HeroPortraitId)
                    || !string.Equals(Journey.HeroPortraitId, expectedAvatarPortrait, StringComparison.OrdinalIgnoreCase))
                {
                    Journey.HeroPortraitId = expectedAvatarPortrait;
                }
                BindActiveHeroPortrait();

                // Remove Kael/Aelira fixos herdados de saves antigos (agora Kael/Aelira só entram em eventos sazonais!)
                RemoveNonSeasonalCanonicalAlliesFromSquad();
                EnsurePlayerAvatarAtLeaderSlotIfPresent();
            }
            else
            {
                string legacyName = Journey != null && !string.IsNullOrWhiteSpace(Journey.HeroName)
                    ? Journey.HeroName
                    : (PlayerSquad.Count > 0 && PlayerSquad[0] != null ? PlayerSquad[0].Name : "Kael");
                bool legacyFemale = Journey != null && Journey.HeroIsFemale;
                string legacyClass = PlayerSquad.Count > 0 && PlayerSquad[0] != null
                    ? PlayerSquad[0].ArcanaClassId
                    : AvatarCustomizationData.StarterClassSucateiro;
                Avatar = AvatarCustomizationData.CreateLegacyMigrated(legacyName, legacyFemale, legacyClass);
                if (PlayerSquad.Count > 0 && PlayerSquad[0] != null && string.IsNullOrEmpty(PlayerSquad[0].BodyPresetId))
                    PlayerSquad[0].BodyPresetId = Avatar.BodyPresetId;
            }
        }

        private void RemoveNonSeasonalCanonicalAlliesFromSquad()
        {
            static bool IsNonSeasonalCanonicalAlly(CombatUnitState u) =>
                u != null
                && !u.IsSeasonalEventMember
                && !IsPermanentProtagonistCompanion(u)
                && PartyLeaderSwitchRules.IsCanonicalAllyUnit(u, out _);

            PlayerSquad?.RemoveAll(IsNonSeasonalCanonicalAlly);
            ReserveSquad?.RemoveAll(IsNonSeasonalCanonicalAlly);
        }

        public string HeroPortraitId
        {
            get
            {
                if (Avatar != null && Avatar.IsConfigured)
                {
                    if (Journey != null && CharacterPortraitCatalog.IsAvatarPortraitId(Journey.HeroPortraitId))
                        return CharacterPortraitCatalog.SanitizePortraitId(Journey.HeroPortraitId, Avatar.IsFemale);
                    return CharacterPortraitCatalog.AvatarPortraitIdForPreset(Avatar.BodyPresetId, Avatar.IsFemale);
                }
                return CharacterPortraitCatalog.SanitizePortraitId(Journey != null ? Journey.HeroPortraitId : null, Journey != null && Journey.HeroIsFemale);
            }
        }

        public ActionResult SetHeroPortrait(string portraitId)
        {
            if (Journey == null) Journey = new PlayerJourneyProgressState();
            Journey.HeroPortraitId = CharacterPortraitCatalog.SanitizePortraitId(portraitId, Journey.HeroIsFemale);
            BindActiveHeroPortrait();
            OnStateChanged?.Invoke();
            return ActionResult.Success("Retrato do portador atualizado.");
        }

        public void BindActiveHeroPortrait()
        {
            bool female = Avatar != null && Avatar.IsConfigured
                ? Avatar.IsFemale
                : (Journey != null && Journey.HeroIsFemale);
            string id = HeroPortraitId;
            CharacterPortraitCatalog.BindActiveHero(id, female);
        }


        private static string NormalizeCanonicalMonumentId(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string clean = raw.Trim().ToLowerInvariant();
            switch (clean)
            {
                case "mon_brasao_ponte":
                case "monument_bridge_crest":
                    return PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.MonumentBridgeCrestId;
                case "mon_circulo_dez":
                case "monument_circle_of_ten":
                    return PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.MonumentCircleOfTenId;
                case "mon_flor_vyr":
                case "monument_vyr_flower":
                    return PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.MonumentVyrFlowerId;
                default:
                    return raw.Trim();
            }
        }

        private bool HasCompletedPreviousChapterFor(int chapterIndex)
        {
            if (chapterIndex <= 0) return true;
            int prev = chapterIndex - 1;
            var prevDef = prev < MainStoryChroniclesCatalog.Chapters.Count
                ? MainStoryChroniclesCatalog.Chapters[prev]
                : null;
            if (prevDef != null && MainStory?.CompletedChapterIds != null &&
                MainStory.CompletedChapterIds.Contains(prevDef.ChapterId))
                return true;
            if (prev == 1 && Chapter01Trilogy != null && Chapter01Trilogy.Phase1Completed)
                return true;
            if (Journey == null) return false;
            switch (prev)
            {
                case 0: return Journey.PrologueCompleted;
                case 1: return Journey.Chapter01Completed;
                case 2: return Journey.Chapter02Completed;
                case 3: return Journey.Chapter03Completed;
                case 4: return Journey.Chapter04Completed;
                case 5: return Journey.Chapter05Completed;
                case 6: return Journey.Chapter06Completed;
                case 7: return Journey.Chapter07Completed;
                case 8: return Journey.Chapter08Completed;
                case 9: return Journey.Chapter09Completed;
                case 10: return Journey.Chapter10Completed;
                default: return false;
            }
        }

        private bool TryValidatePreviousChapterPrerequisite(int chapterIndex, bool devOverride, out string failMessage)
        {
            failMessage = "";
            if (devOverride || chapterIndex <= 0 || HasCompletedPreviousChapterFor(chapterIndex))
                return true;
            int prev = chapterIndex - 1;
            var prevDef = prev < MainStoryChroniclesCatalog.Chapters.Count
                ? MainStoryChroniclesCatalog.Chapters[prev]
                : null;
            string prevLabel = prevDef != null ? $"{prevDef.ActLabel} ({prevDef.ChapterId})" : $"Capítulo {prev}";
            failMessage = $"Conclua primeiro {prevLabel} antes de avançar para este capítulo.";
            return false;
        }

        private static (int gold, int dust, int xp, int jp) GetCatalogChapterRewards(int chapterIndex)
        {
            if (chapterIndex >= 0 && chapterIndex < MainStoryChroniclesCatalog.Chapters.Count)
            {
                var c = MainStoryChroniclesCatalog.Chapters[chapterIndex];
                return (c.RewardGold, c.RewardCrystalDust, c.RewardXp, c.RewardJp);
            }
            return (0, 0, 0, 0);
        }

        private int ResolveRecordedStanceInt(string chapterId, int chapterIndex, ChapterConsequenceStance fallback = ChapterConsequenceStance.None)
        {
            int fromStory = StoryBackendApiClient.ResolveChapterStanceInt(this, chapterId, chapterIndex);
            if (fromStory >= 1 && fromStory <= 3) return fromStory;
            return (int)fallback;
        }

        private int ResolveChapterStanceFallbackForOnlineSync(
            string chapterId,
            int chapterIndex,
            bool puzzleSolved,
            bool hordeCleared)
        {
            int recorded = ResolveRecordedStanceInt(chapterId, chapterIndex, ChapterConsequenceStance.None);
            if (recorded >= 1 && recorded <= 3)
                return recorded;

            if (chapterIndex == 1 && CenarioCBossDilemma != null)
            {
                return CenarioCBossDilemma.KorrCityAbandoned
                    ? (int)ChapterConsequenceStance.ShortcutAtCost
                    : (int)ChapterConsequenceStance.CompassionBrutalHorde;
            }
            if (chapterIndex == 2)
            {
                var vm = PlanetDiscover.Core.VaelMora.VaelMoraProgress.FromSaveString(VaelMoraProgressSerialized);
                bool allPeaceful = vm != null
                    && vm.GiganteArvore == PlanetDiscover.Core.VaelMora.GuardianOutcome.ConvencidoEmPaz
                    && vm.Serpente == PlanetDiscover.Core.VaelMora.GuardianOutcome.ConvencidoEmPaz
                    && vm.Slime == PlanetDiscover.Core.VaelMora.GuardianOutcome.ConvencidoEmPaz;
                if (puzzleSolved && hordeCleared && allPeaceful)
                    return (int)ChapterConsequenceStance.AwakenedThirdWay;
            }
            if (puzzleSolved && hordeCleared)
                return (int)ChapterConsequenceStance.AwakenedThirdWay;
            if (hordeCleared)
                return (int)ChapterConsequenceStance.CompassionBrutalHorde;
            return (int)ChapterConsequenceStance.ShortcutAtCost;
        }

        private void SyncChapterCompletedOnline(
            string chapterId,
            int chapterIndex,
            bool puzzleSolved,
            int stance,
            string monumentOptionId = "",
            Action afterComplete = null,
            bool bossDefeated = true,
            bool? hordeCleared = null,
            int currentChapterProgress = -1)
        {
            string bearerChoice = (MainStory != null && MainStory.PlayAsAngelicaSolisBearer)
                ? "bearer_angelica"
                : "bearer_protagonist";
            var ch = MainStoryChroniclesCatalog.GetChapterById(chapterId);
            int minProgress = Math.Max(1, ch != null ? ch.RequiredCount : 1);
            int stateProgress = (MainStory != null && MainStory.CurrentChapterIndex == chapterIndex)
                ? MainStory.CurrentChapterProgress
                : 0;
            int resolvedProgress = Math.Max(minProgress, Math.Max(currentChapterProgress, stateProgress));
            bool resolvedHordeCleared = hordeCleared
                ?? (stance == (int)ChapterConsequenceStance.CompassionBrutalHorde
                    || stance == (int)ChapterConsequenceStance.AwakenedThirdWay
                    || (MainStory != null && MainStory.CurrentChapterIndex == chapterIndex && MainStory.ChapterHordeCleared));
            bool requiresAnchorStance = (ch != null && ch.AnchorSpec != null) || (chapterIndex >= 0 && chapterIndex <= 10);
            if (requiresAnchorStance && (stance < 1 || stance > 3))
            {
                int fallbackStance = ResolveChapterStanceFallbackForOnlineSync(chapterId, chapterIndex, puzzleSolved, resolvedHordeCleared);
                UnityEngine.Debug.LogWarning(
                    $"[StorySync] Missing dilemma stance ({stance}) for chapter {chapterId} (ch={chapterIndex}); applying fallback stance={fallbackStance}.");
                stance = fallbackStance;
                if (stance == (int)ChapterConsequenceStance.CompassionBrutalHorde
                    || stance == (int)ChapterConsequenceStance.AwakenedThirdWay)
                    resolvedHordeCleared = true;
            }
            var syncPayload = new StoryChapterSyncPayload
            {
                chapterId = chapterId,
                chapterIndex = chapterIndex,
                currentChapterProgress = resolvedProgress,
                puzzleSolved = puzzleSolved,
                bossDefeated = bossDefeated,
                hordeCleared = resolvedHordeCleared,
                stance = stance,
                bearerChoice = bearerChoice,
                monumentOptionId = monumentOptionId ?? ""
            };
            var completeBody = new StoryChapterCompleteBody
            {
                accountId = ActiveAccountId ?? "",
                chapterId = chapterId,
                stance = stance,
                bearerChoice = bearerChoice,
                puzzleSolved = puzzleSolved,
                monumentOptionId = monumentOptionId ?? ""
            };
            TrySyncStoryOnline((api, token) => api.SyncChapterDetailed(token, syncPayload, blocking: false, syncRes =>
            {
                if (syncRes == null || !syncRes.Ok || syncRes.Body == null || !syncRes.Body.ok)
                {
                    int status = syncRes != null ? syncRes.Status : 0;
                    string code = syncRes?.Body != null ? (syncRes.Body.code ?? "") : "";
                    string err = syncRes?.Body != null ? (syncRes.Body.error ?? "") : "";
                    UnityEngine.Debug.LogWarning(
                        $"[StorySync] SyncChapter failed for {chapterId} (ch={chapterIndex}, stance={stance}): status={status}, code={code}, error={err}");
                    return;
                }
                TrySyncStoryOnline((api2, token2) => api2.CompleteChapterDetailed(token2, completeBody, blocking: false, completeRes =>
                {
                    bool alreadyCompleted = completeRes != null && completeRes.Status == 409 && completeRes.Body != null
                        && string.Equals(completeRes.Body.code, "already_completed", StringComparison.OrdinalIgnoreCase);
                    bool completedOk = completeRes != null && completeRes.Ok && completeRes.Body != null && completeRes.Body.ok;
                    if (!completedOk)
                    {
                        int status = completeRes != null ? completeRes.Status : 0;
                        string code = completeRes?.Body != null ? (completeRes.Body.code ?? "") : "";
                        string err = completeRes?.Body != null ? (completeRes.Body.error ?? "") : "";
                        UnityEngine.Debug.LogWarning(
                            $"[StorySync] CompleteChapter {(alreadyCompleted ? "conflict (already_completed)" : "failed")} for {chapterId} (ch={chapterIndex}, stance={stance}): status={status}, code={code}, error={err}");
                    }
                    if (afterComplete != null && (completedOk || alreadyCompleted))
                        afterComplete.Invoke();
                }));
            }));
        }

        /// <summary>
        /// Etapa 3 → 4 da Jornada Limpa: conclui o Prólogo e lança o jogador diretamente na Fase 1 (Khar-Dûn),
        /// sem abrir a Base Planetária antes da conquista do 1º planeta.
        /// </summary>
        public ActionResult CompletePrologueAndLaunchChapter01()
        {
            if (Journey == null) Journey = new PlayerJourneyProgressState();
            bool firstCompletion = !Journey.PrologueCompleted;
            bool ch0Puzzle = MainStory != null && MainStory.ChapterPuzzleSolved;
            bool ch0Boss = MainStory != null && MainStory.ChapterBossDefeated;
            bool ch0Horde = MainStory != null && MainStory.ChapterHordeCleared;
            int ch0Progress = MainStory != null ? MainStory.CurrentChapterProgress : 0;
            int ch0Stance = ResolveRecordedStanceInt("anu_00_prologo", 0, ChapterConsequenceStance.ShortcutAtCost);
            if (ch0Stance < 1 || ch0Stance > 3)
                ch0Stance = (int)ChapterConsequenceStance.ShortcutAtCost;
            if (MainStory != null)
                MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(MainStory, 0, (ChapterConsequenceStance)ch0Stance);

            Journey.PrologueCompleted = true;
            Journey.CurrentStage = PlayerJourneyStage.Chapter01_KharDun;
            IsInsideMotherShip = false;
            CurrentSaveLocationLabel = "Khar-Dûn (Cratera da Nave)";

            var ch01 = StartChapter01KharDunCampaign();
            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            if (firstCompletion)
            {
                SyncChapterCompletedOnline(
                    "anu_00_prologo",
                    0,
                    ch0Puzzle,
                    ch0Stance,
                    bossDefeated: ch0Boss,
                    hordeCleared: ch0Horde,
                    currentChapterProgress: ch0Progress);
            }
            OnStateChanged?.Invoke();
            return ch01.Ok
                ? ActionResult.Success("Prólogo concluído! Cápsula de emergência pousou em Khar-Dûn (Fase 1).")
                : ch01;
        }

        /// <summary>
        /// Etapa 4 → 5 da Jornada Limpa: conclui a Fase 1 (Khar-Dûn) e embarca o grupo na Nave-Mãe (Hub de 3 Níveis).
        /// A Base Planetária continua reservada até o jogador conquistar o 1º planeta!
        /// </summary>
        public ActionResult CompleteChapter01AndBoardMotherShip(MotherShipDeckLevel initialDeck = MotherShipDeckLevel.Level1_Cockpit)
        {
            if (Journey == null) Journey = new PlayerJourneyProgressState();
            bool firstCompletion = !Journey.Chapter01Completed;
            bool ch1Puzzle = MainStory != null && (MainStory.ChapterPuzzleSolved || (Chapter01Trilogy != null && Chapter01Trilogy.CenarioBPillarPuzzleSolved));
            int ch1Progress = MainStory != null ? MainStory.CurrentChapterProgress : 0;
            ChapterConsequenceStance makoFallback = (CenarioCBossDilemma != null && CenarioCBossDilemma.KorrCityAbandoned)
                ? ChapterConsequenceStance.ShortcutAtCost
                : ChapterConsequenceStance.CompassionBrutalHorde;
            int ch1Stance = ResolveRecordedStanceInt("anu_01_khar_dun", 1, makoFallback);
            if (ch1Stance < 1 || ch1Stance > 3)
                ch1Stance = (int)makoFallback;
            if (MainStory != null)
                MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(MainStory, 1, (ChapterConsequenceStance)ch1Stance);

            Journey.PrologueCompleted = true;
            Journey.Chapter01Completed = true;
            Journey.MotherShipUnlocked = true;
            Journey.CurrentStage = PlayerJourneyStage.MotherShipHub;
            if (Chapter01 != null) Chapter01.IsActive = false;
            if (Chapter01Trilogy != null) Chapter01Trilogy.Phase1Completed = true;

            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: true);
            ReconcileDwarfRescueStateForMotherShip();
            PlanetConquest.EnsureInitializedForGalaxy(Galaxy);
            var boardRes = EnterMotherShipDeck(initialDeck);
            if (firstCompletion)
            {
                bool ch1Horde = ch1Stance == (int)ChapterConsequenceStance.CompassionBrutalHorde
                    || ch1Stance == (int)ChapterConsequenceStance.AwakenedThirdWay;
                SyncChapterCompletedOnline(
                    "anu_01_khar_dun",
                    1,
                    ch1Puzzle,
                    ch1Stance,
                    bossDefeated: true,
                    hordeCleared: ch1Horde,
                    currentChapterProgress: ch1Progress);
            }
            Log("Fase 1 (Khar-Dûn) concluída! Embarque na Nave-Mãe liberado — acesse o Mapa Estelar (Deck 1) para conquistar sua 1ª Base em Terra Nova ou avançar ao Capítulo II (Vael-Mora)!");
            OnStateChanged?.Invoke();
            return boardRes;
        }

        /// <summary>
        /// Conclui o Capítulo II (Vael-Mora) após derrotar Vael / Guardião do Cristal:
        /// marca Chapter02Completed, registra conquista de planet_oceania, avança MainStory para o Capítulo III,
        /// concede idempotentemente o Fragmento 2/7 — Cristal da Chama Solar (crystal_02_chama_solar) na bolsa e entrega recompensas canônicas.
        /// </summary>
        public ActionResult CompleteChapter02VaelMora() => CompleteChapter02VaelMora(out _, devOverride: false);

        public ActionResult CompleteChapter02VaelMora(out bool crystalNewlyGranted)
            => CompleteChapter02VaelMora(out crystalNewlyGranted, devOverride: false);

        public ActionResult CompleteChapter02VaelMora(out bool crystalNewlyGranted, bool devOverride)
        {
            crystalNewlyGranted = false;
            if (Journey == null) Journey = new PlayerJourneyProgressState();
            bool firstCompletion = !Journey.Chapter02Completed;
            if (firstCompletion && !TryValidatePreviousChapterPrerequisite(2, devOverride, out string prereqErr))
                return ActionResult.Fail(prereqErr);

            var vm = PlanetDiscover.Core.VaelMora.VaelMoraProgress.FromSaveString(VaelMoraProgressSerialized);
            bool ch2Puzzle = vm.TempleSolved || (MainStory != null && MainStory.CurrentChapterIndex == 2 && MainStory.ChapterPuzzleSolved);
            ChapterConsequenceStance lirFallback = (vm.TempleSolved
                && vm.GiganteArvore == PlanetDiscover.Core.VaelMora.GuardianOutcome.ConvencidoEmPaz
                && vm.Serpente == PlanetDiscover.Core.VaelMora.GuardianOutcome.ConvencidoEmPaz
                && vm.Slime == PlanetDiscover.Core.VaelMora.GuardianOutcome.ConvencidoEmPaz)
                ? ChapterConsequenceStance.AwakenedThirdWay
                : ChapterConsequenceStance.None;
            int ch2Stance = ResolveRecordedStanceInt(PlanetDiscover.Core.VaelMora.VaelMoraIds.ChapterId, 2, lirFallback);
            if (MainStory != null && ch2Stance >= 1 && ch2Stance <= 3)
                MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(MainStory, 2, (ChapterConsequenceStance)ch2Stance);

            if (devOverride)
            {
                Journey.PrologueCompleted = true;
                Journey.Chapter01Completed = true;
            }
            Journey.OnPlanet2DestinyCrystalObtained();
            Log("2º CRISTAL DO DESTINO OBTIDO! Ferrum-IX foi revelado no Radar Galáctico — siga para o Capítulo III!");
            Journey.RegisterConqueredPlanet("planet_oceania");
            PlanetConquest?.SyncExternalConqueredPlanet("planet_oceania", Galaxy);
            if (Chapter01Trilogy != null) Chapter01Trilogy.Phase1Completed = true;
            if (Journey.DwarfForgeMission == DwarfForgeMissionStage.TalkToDwarfOnShip)
                Log("NOVA MISSÃO: Fale com o Anão na Sala de Máquinas da Nave-Mãe (Deck 2), abra o Shopping de Itens e aprenda a usar a Forja!");

            vm.VaelDefeated = true;
            vm.DestinyCrystalClaimed = true;
            vm.Chapter02Completed = true;
            VaelMoraProgressSerialized = vm.ToSaveString();

            if (MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                string canonical = PlanetDiscover.Core.VaelMora.VaelMoraIds.DestinyCrystalCanonicalName;
                if (!MainStory.CollectedSwordFragmentNames.Contains(canonical))
                    MainStory.CollectedSwordFragmentNames.Add(canonical);
                MainStory.SwordFragmentsCollected = Math.Max(MainStory.SwordFragmentsCollected, 2);
                if (!MainStory.CompletedChapterIds.Contains(PlanetDiscover.Core.VaelMora.VaelMoraIds.ChapterId))
                    MainStory.CompletedChapterIds.Add(PlanetDiscover.Core.VaelMora.VaelMoraIds.ChapterId);
            }

            // Avança cronologicamente para o Capítulo III (Ferrum-IX) e garante Lições/Lendários/Classes desbloqueadas
            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);

            var sync = SyncDestinyCrystalGems();
            crystalNewlyGranted = sync != null && sync.Granted.Contains(PlanetDiscover.Core.VaelMora.VaelMoraIds.DestinyCrystalItemId);
            // Garantia extra caso MainStory seja nulo em sessões sintéticas de teste
            if (!crystalNewlyGranted && Inventory != null)
            {
                var units = new List<CombatUnitState>();
                if (PlayerSquad != null) units.AddRange(PlayerSquad);
                if (ReserveSquad != null) units.AddRange(ReserveSquad);
                crystalNewlyGranted = DestinyCrystalGems.GrantIfMissing(PlanetDiscover.Core.VaelMora.VaelMoraIds.DestinyCrystalItemId, Inventory, units);
            }

            var (gold, dust, xp, jp) = GetCatalogChapterRewards(2);
            if (firstCompletion)
            {
                if (Inventory != null) Inventory.Gold += gold;
                CrystalDust += dust;
                AwardPartyChapterReward(xp, jp);
            }

            CurrentSaveLocationLabel = "Vael-Mora — Arena Cósmica (Concluída)";
            if (firstCompletion)
            {
                SyncChapterCompletedOnline(PlanetDiscover.Core.VaelMora.VaelMoraIds.ChapterId, 2, ch2Puzzle, ch2Stance);
            }
            string msg = $"FRAGMENTO 2/7 (CRISTAL DA CHAMA SOLAR) CONQUISTADO! +{gold:N0} SOB · +{dust} Pó de Estrela · Capítulo II (Vael-Mora) concluído!";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        /// <summary>
        /// Garante que Dante Ferros (Engenheiro Balístico · Cap. III Ferrum-IX) esteja recrutado na equipe
        /// ou reserva com seu rifle único <c>wpn_leg_engenheiro</c> (Canhão Gravitacional Singular).
        /// </summary>
        public CombatUnitState EnsureDanteFerrosInPlayerSquad()
        {
            string unitId = PlanetDiscover.Core.FerrumIX.FerrumIXIds.DantePartyUnitId;
            string classId = PlanetDiscover.Core.FerrumIX.FerrumIXIds.DanteLegendaryClassId;
            CombatUnitState existing = FindRosterUnit(unitId) ?? FindRosterUnit("party_" + classId);
            if (existing != null)
            {
                EnsureDanteUniqueRifle(existing);
                if (MainStory != null)
                {
                    MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                    if (!MainStory.RecruitedLegendaryIds.Contains(classId))
                        MainStory.RecruitedLegendaryIds.Add(classId);
                }
                OnStateChanged?.Invoke();
                return existing;
            }

            int leaderLv = PlayerSquad != null && PlayerSquad.Count > 0 && PlayerSquad[0] != null
                ? Math.Max(22, PlayerSquad[0].Level)
                : 22;
            var dante = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(leaderLv);
            dante.UnitId = unitId;
            dante.Name = "Dante Ferros";
            dante.IsPlayerTeam = true;
            dante.IsCanonicalAlly = true;
            dante.IsSeasonalEventMember = false;
            dante.BaseLineageId = classId;
            dante.ArcanaClassId = classId;
            EnsureDanteUniqueRifle(dante);

            if (PlayerSquad != null && PlayerSquad.Count < 5)
                PlayerSquad.Add(dante);
            else if (ReserveSquad != null)
                ReserveSquad.Add(dante);

            if (MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                if (!MainStory.RecruitedLegendaryIds.Contains(classId))
                    MainStory.RecruitedLegendaryIds.Add(classId);
            }

            Log("✦ Dante Ferros (Engenheiro Balístico) juntou-se ao Esquadrão com o Canhão Gravitacional Singular!");
            OnStateChanged?.Invoke();
            return dante;
        }

        public void EnsureDanteUniqueRifle(CombatUnitState dante)
        {
            if (dante == null) return;
            string rifleId = PlanetDiscover.Core.FerrumIX.FerrumIXIds.DanteUniqueWeaponId;
            if (ItemCatalog.Get(rifleId) == null) return;
            if (string.IsNullOrEmpty(dante.EquippedWeaponId) && !dante.WeaponManuallyUnequipped)
            {
                dante.EquippedWeaponId = rifleId;
                dante.EquippedShieldOrOffhandId = null;
            }
        }

        /// <summary>
        /// Conclui oficialmente a 3ª Fase (Capítulo III — Ferrum-IX): marca Chapter03Completed,
        /// registra conquista de Ferrum-IX, recruta Dante Ferros, concede idempotentemente o
        /// Fragmento 3/7 — Cristal Cinético (<c>crystal_03_cinetico</c>) e avança para o Cap. IV (Nó-Zero).
        /// </summary>
        public ActionResult CompleteChapter03FerrumIX() => CompleteChapter03FerrumIX(out _, devOverride: false);

        public ActionResult CompleteChapter03FerrumIX(out bool crystalNewlyGranted)
            => CompleteChapter03FerrumIX(out crystalNewlyGranted, devOverride: false);

        public ActionResult CompleteChapter03FerrumIX(out bool crystalNewlyGranted, bool devOverride)
        {
            crystalNewlyGranted = false;
            if (Journey == null) Journey = new PlayerJourneyProgressState();
            bool firstCompletion = !Journey.Chapter03Completed;
            if (firstCompletion && !TryValidatePreviousChapterPrerequisite(3, devOverride, out string prereqErr))
                return ActionResult.Fail(prereqErr);

            if (devOverride)
            {
                Journey.PrologueCompleted = true;
                Journey.Chapter01Completed = true;
                Journey.Chapter02Completed = true;
            }
            Journey.Chapter03Completed = true;
            Journey.MotherShipUnlocked = true;
            Journey.RegisterConqueredPlanet(PlanetDiscover.Core.FerrumIX.FerrumIXIds.SpacePlanetId);
            PlanetConquest?.SyncExternalConqueredPlanet(PlanetDiscover.Core.FerrumIX.FerrumIXIds.SpacePlanetId, Galaxy);

            EnsureDanteFerrosInPlayerSquad();

            var fx = PlanetDiscover.Core.FerrumIX.FerrumIXProgress.FromSaveString(FerrumIXProgressSerialized);
            bool ch3Puzzle = fx.PressureGridSolved || (MainStory != null && MainStory.CurrentChapterIndex == 3 && MainStory.ChapterPuzzleSolved);
            int ch3Stance = ResolveRecordedStanceInt(
                PlanetDiscover.Core.FerrumIX.FerrumIXIds.ChapterId,
                3,
                (ChapterConsequenceStance)(int)fx.DilemmaChoice);
            fx.DanteRecruited = true;
            fx.KargosDefeated = true;
            fx.KineticCrystalClaimed = true;
            fx.Chapter03Completed = true;
            FerrumIXProgressSerialized = fx.ToSaveString();

            if (MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                string canonical = PlanetDiscover.Core.FerrumIX.FerrumIXIds.DestinyCrystalCanonicalName;
                if (!MainStory.CollectedSwordFragmentNames.Contains(canonical))
                    MainStory.CollectedSwordFragmentNames.Add(canonical);
                MainStory.SwordFragmentsCollected = Math.Max(MainStory.SwordFragmentsCollected, 3);
                if (!MainStory.CompletedChapterIds.Contains(PlanetDiscover.Core.FerrumIX.FerrumIXIds.ChapterId))
                    MainStory.CompletedChapterIds.Add(PlanetDiscover.Core.FerrumIX.FerrumIXIds.ChapterId);
                if (MainStory.CurrentChapterIndex < 4)
                    MainStory.CurrentChapterIndex = 4;
                MainStoryChroniclesCatalog.AdvancePastCompletedChapters(MainStory);
            }

            var sync = SyncDestinyCrystalGems();
            crystalNewlyGranted = sync != null && sync.Granted.Contains(PlanetDiscover.Core.FerrumIX.FerrumIXIds.DestinyCrystalItemId);
            if (!crystalNewlyGranted && Inventory != null)
            {
                var units = new List<CombatUnitState>();
                if (PlayerSquad != null) units.AddRange(PlayerSquad);
                if (ReserveSquad != null) units.AddRange(ReserveSquad);
                crystalNewlyGranted = DestinyCrystalGems.GrantIfMissing(
                    PlanetDiscover.Core.FerrumIX.FerrumIXIds.DestinyCrystalItemId, Inventory, units);
            }

            var (gold, dust, xp, jp) = GetCatalogChapterRewards(3);
            if (firstCompletion)
            {
                if (Inventory != null)
                {
                    Inventory.Gold += gold;
                    Inventory.TryAddItemWithReason("pot_crit_t1", 2, out _);
                }
                CrystalDust += dust;
                AwardPartyChapterReward(xp, jp);
            }

            CurrentSaveSceneName = PlanetDiscover.Core.FerrumIX.FerrumIXIds.SceneName;
            CurrentSaveLocationLabel = "Ferrum-IX — Núcleo da Refinaria (Concluído)";
            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            if (firstCompletion)
            {
                SyncChapterCompletedOnline(PlanetDiscover.Core.FerrumIX.FerrumIXIds.ChapterId, 3, ch3Puzzle, ch3Stance);
            }
            string msg = $"FRAGMENTO 3/7 (CRISTAL CINÉTICO) CONQUISTADO! +{gold:N0} SOB · +{dust} Pó de Estrela · Capítulo III (Ferrum-IX) concluído!";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        /// <summary>
        /// Garante que Rhea Voss (Quebradora de Sistemas · Cap. IV Nó-Zero) esteja recrutada na equipe
        /// ou reserva com sua arma única <c>wpn_leg_quebradora</c> (Desmontadora Vulcânica Divina).
        /// </summary>
        public CombatUnitState EnsureRheaVossInPlayerSquad()
        {
            string unitId = PlanetDiscover.Core.NoZero.NoZeroIds.RheaPartyUnitId;
            string classId = PlanetDiscover.Core.NoZero.NoZeroIds.RheaLegendaryClassId;
            CombatUnitState existing = FindRosterUnit(unitId) ?? FindRosterUnit("party_" + classId);
            if (existing != null)
            {
                EnsureRheaUniqueWeapon(existing);
                if (MainStory != null)
                {
                    MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                    if (!MainStory.RecruitedLegendaryIds.Contains(classId))
                        MainStory.RecruitedLegendaryIds.Add(classId);
                }
                OnStateChanged?.Invoke();
                return existing;
            }

            int leaderLv = PlayerSquad != null && PlayerSquad.Count > 0 && PlayerSquad[0] != null
                ? Math.Max(30, PlayerSquad[0].Level)
                : 30;
            var rhea = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(leaderLv);
            rhea.UnitId = unitId;
            rhea.Name = "Rhea Voss";
            rhea.IsPlayerTeam = true;
            rhea.IsCanonicalAlly = true;
            rhea.IsSeasonalEventMember = false;
            rhea.BaseLineageId = classId;
            rhea.ArcanaClassId = classId;
            EnsureRheaUniqueWeapon(rhea);

            if (PlayerSquad != null && PlayerSquad.Count < 5)
                PlayerSquad.Add(rhea);
            else if (ReserveSquad != null)
                ReserveSquad.Add(rhea);

            if (MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                if (!MainStory.RecruitedLegendaryIds.Contains(classId))
                    MainStory.RecruitedLegendaryIds.Add(classId);
            }

            Log("✦ Rhea Voss (Quebradora de Sistemas) juntou-se ao Esquadrão com a Desmontadora Vulcânica Divina!");
            OnStateChanged?.Invoke();
            return rhea;
        }

        public void EnsureRheaUniqueWeapon(CombatUnitState rhea)
        {
            if (rhea == null) return;
            string weaponId = PlanetDiscover.Core.NoZero.NoZeroIds.RheaUniqueWeaponId;
            if (ItemCatalog.Get(weaponId) == null) return;
            if (string.IsNullOrEmpty(rhea.EquippedWeaponId) && !rhea.WeaponManuallyUnequipped)
            {
                rhea.EquippedWeaponId = weaponId;
                rhea.EquippedShieldOrOffhandId = null;
            }
        }

        /// <summary>
        /// Conclui oficialmente a 4ª Fase (Capítulo IV — Nó-Zero): marca Chapter04Completed,
        /// registra conquista de Nó-Zero (<c>planet_cristal</c>), recruta Rhea Voss, concede idempotentemente o
        /// Fragmento 4/7 — Cristal do Passado (<c>crystal_04_passado</c>) e avança para o Cap. V (Miragem de Vidro).
        /// </summary>
        public ActionResult CompleteChapter04NoZero() => CompleteChapter04NoZero(out _, devOverride: false);

        public ActionResult CompleteChapter04NoZero(out bool crystalNewlyGranted)
            => CompleteChapter04NoZero(out crystalNewlyGranted, devOverride: false);

        public ActionResult CompleteChapter04NoZero(out bool crystalNewlyGranted, bool devOverride)
        {
            crystalNewlyGranted = false;
            if (Journey == null) Journey = new PlayerJourneyProgressState();
            bool firstCompletion = !Journey.Chapter04Completed;
            if (firstCompletion && !TryValidatePreviousChapterPrerequisite(4, devOverride, out string prereqErr))
                return ActionResult.Fail(prereqErr);

            if (devOverride)
            {
                Journey.PrologueCompleted = true;
                Journey.Chapter01Completed = true;
                Journey.Chapter02Completed = true;
                Journey.Chapter03Completed = true;
            }
            Journey.Chapter04Completed = true;
            Journey.MotherShipUnlocked = true;
            Journey.RegisterConqueredPlanet(PlanetDiscover.Core.NoZero.NoZeroIds.SpacePlanetId);
            PlanetConquest?.SyncExternalConqueredPlanet(PlanetDiscover.Core.NoZero.NoZeroIds.SpacePlanetId, Galaxy);

            EnsureRheaVossInPlayerSquad();

            var nz = PlanetDiscover.Core.NoZero.NoZeroProgress.FromSaveString(NoZeroProgressSerialized);
            bool ch4Puzzle = nz.SymphonySolved || (MainStory != null && MainStory.CurrentChapterIndex == 4 && MainStory.ChapterPuzzleSolved);
            int ch4Stance = ResolveRecordedStanceInt(
                PlanetDiscover.Core.NoZero.NoZeroIds.ChapterId,
                4,
                (ChapterConsequenceStance)(int)nz.DilemmaChoice);
            nz.RheaRecruited = true;
            nz.SentinelBossDefeated = true;
            nz.CrystalClaimed = true;
            nz.Chapter04Completed = true;
            NoZeroProgressSerialized = nz.ToSaveString();

            if (MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                string canonical = PlanetDiscover.Core.NoZero.NoZeroIds.DestinyCrystalCanonicalName;
                if (!MainStory.CollectedSwordFragmentNames.Contains(canonical))
                    MainStory.CollectedSwordFragmentNames.Add(canonical);
                MainStory.SwordFragmentsCollected = Math.Max(MainStory.SwordFragmentsCollected, 4);
                if (!MainStory.CompletedChapterIds.Contains(PlanetDiscover.Core.NoZero.NoZeroIds.ChapterId))
                    MainStory.CompletedChapterIds.Add(PlanetDiscover.Core.NoZero.NoZeroIds.ChapterId);
                if (MainStory.CurrentChapterIndex < 5)
                    MainStory.CurrentChapterIndex = 5;
                MainStoryChroniclesCatalog.AdvancePastCompletedChapters(MainStory);
            }

            var sync = SyncDestinyCrystalGems();
            crystalNewlyGranted = sync != null && sync.Granted.Contains(PlanetDiscover.Core.NoZero.NoZeroIds.DestinyCrystalItemId);
            if (!crystalNewlyGranted && Inventory != null)
            {
                var units = new List<CombatUnitState>();
                if (PlayerSquad != null) units.AddRange(PlayerSquad);
                if (ReserveSquad != null) units.AddRange(ReserveSquad);
                crystalNewlyGranted = DestinyCrystalGems.GrantIfMissing(
                    PlanetDiscover.Core.NoZero.NoZeroIds.DestinyCrystalItemId, Inventory, units);
            }

            var (gold, dust, xp, jp) = GetCatalogChapterRewards(4);
            if (firstCompletion)
            {
                if (Inventory != null)
                {
                    Inventory.Gold += gold;
                    Inventory.TryAddItemWithReason("pot_haste_t1", 2, out _);
                }
                CrystalDust += dust;
                AwardPartyChapterReward(xp, jp);
            }

            CurrentSaveSceneName = PlanetDiscover.Core.NoZero.NoZeroIds.SceneName;
            CurrentSaveLocationLabel = "Nó-Zero — Torre do Metrônomo (Concluído)";
            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            if (firstCompletion)
            {
                SyncChapterCompletedOnline(PlanetDiscover.Core.NoZero.NoZeroIds.ChapterId, 4, ch4Puzzle, ch4Stance);
            }
            string msg = $"FRAGMENTO 4/7 (CRISTAL DO PASSADO) CONQUISTADO! +{gold:N0} SOB · +{dust} Pó de Estrela · Capítulo IV (Nó-Zero) concluído!";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        /// <summary>
        /// Garante que Lucien Vey (Inquisidor Psiônico · Cap. V Miragem de Vidro) esteja recrutado na equipe
        /// ou reserva com sua arma única <c>wpn_leg_inquisidor</c> (Rapieira Neural do Inquisidor).
        /// </summary>
        public CombatUnitState EnsureLucienVeyInPlayerSquad()
        {
            string unitId = PlanetDiscover.Core.MiragemDeVidro.MiragemIds.LucienPartyUnitId;
            string classId = PlanetDiscover.Core.MiragemDeVidro.MiragemIds.LucienLegendaryClassId;
            CombatUnitState existing = FindRosterUnit(unitId) ?? FindRosterUnit("party_" + classId);
            if (existing != null)
            {
                EnsureLucienUniqueWeapon(existing);
                if (MainStory != null)
                {
                    MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                    if (!MainStory.RecruitedLegendaryIds.Contains(classId))
                        MainStory.RecruitedLegendaryIds.Add(classId);
                }
                OnStateChanged?.Invoke();
                return existing;
            }

            int leaderLv = PlayerSquad != null && PlayerSquad.Count > 0 && PlayerSquad[0] != null
                ? Math.Max(54, PlayerSquad[0].Level)
                : 54;
            var lucien = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(leaderLv);
            lucien.UnitId = unitId;
            lucien.Name = "Lucien Vey";
            lucien.IsPlayerTeam = true;
            lucien.IsCanonicalAlly = true;
            lucien.IsSeasonalEventMember = false;
            lucien.BaseLineageId = classId;
            lucien.ArcanaClassId = classId;
            EnsureLucienUniqueWeapon(lucien);

            if (PlayerSquad != null && PlayerSquad.Count < 5)
                PlayerSquad.Add(lucien);
            else if (ReserveSquad != null)
                ReserveSquad.Add(lucien);

            if (MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                if (!MainStory.RecruitedLegendaryIds.Contains(classId))
                    MainStory.RecruitedLegendaryIds.Add(classId);
            }

            Log("✦ Lucien Vey (Inquisidor Psiônico) juntou-se ao Esquadrão com a Rapieira Neural do Inquisidor!");
            OnStateChanged?.Invoke();
            return lucien;
        }

        public void EnsureLucienUniqueWeapon(CombatUnitState lucien)
        {
            if (lucien == null) return;
            string weaponId = PlanetDiscover.Core.MiragemDeVidro.MiragemIds.LucienUniqueWeaponId;
            if (ItemCatalog.Get(weaponId) == null) return;
            if (string.IsNullOrEmpty(lucien.EquippedWeaponId) && !lucien.WeaponManuallyUnequipped)
            {
                lucien.EquippedWeaponId = weaponId;
                lucien.EquippedShieldOrOffhandId = null;
            }
        }

        /// <summary>
        /// Conclui oficialmente a 5ª Fase (Capítulo V — Miragem de Vidro): marca Chapter05Completed,
        /// registra conquista de Miragem de Vidro (<c>planet_duna</c>), recruta Lucien Vey, concede idempotentemente o
        /// Fragmento 5/7 — Cristal do Futuro (<c>crystal_05_futuro</c>) e avança para o Cap. VI (Selva de Vyr).
        /// </summary>
        public ActionResult CompleteChapter05MiragemDeVidro() => CompleteChapter05MiragemDeVidro(out _, devOverride: false);

        public ActionResult CompleteChapter05MiragemDeVidro(out bool crystalNewlyGranted)
            => CompleteChapter05MiragemDeVidro(out crystalNewlyGranted, devOverride: false);

        public ActionResult CompleteChapter05MiragemDeVidro(out bool crystalNewlyGranted, bool devOverride)
        {
            crystalNewlyGranted = false;
            if (Journey == null) Journey = new PlayerJourneyProgressState();
            bool firstCompletion = !Journey.Chapter05Completed;
            if (firstCompletion && !TryValidatePreviousChapterPrerequisite(5, devOverride, out string prereqErr))
                return ActionResult.Fail(prereqErr);

            if (devOverride)
            {
                Journey.PrologueCompleted = true;
                Journey.Chapter01Completed = true;
                Journey.Chapter02Completed = true;
                Journey.Chapter03Completed = true;
                Journey.Chapter04Completed = true;
            }
            Journey.Chapter05Completed = true;
            Journey.MotherShipUnlocked = true;
            Journey.RegisterConqueredPlanet(PlanetDiscover.Core.MiragemDeVidro.MiragemIds.SpacePlanetId);
            PlanetConquest?.SyncExternalConqueredPlanet(PlanetDiscover.Core.MiragemDeVidro.MiragemIds.SpacePlanetId, Galaxy);

            EnsureLucienVeyInPlayerSquad();

            var mg = PlanetDiscover.Core.MiragemDeVidro.MiragemProgress.FromSaveString(MiragemProgressSerialized);
            bool ch5Puzzle = mg.ChessPuzzleSolved || (MainStory != null && MainStory.CurrentChapterIndex == 5 && MainStory.ChapterPuzzleSolved);
            int ch5Stance = ResolveRecordedStanceInt(
                PlanetDiscover.Core.MiragemDeVidro.MiragemIds.ChapterId,
                5,
                (ChapterConsequenceStance)(int)mg.DilemmaChoice);
            mg.LucienRecruited = true;
            mg.ParasiteBossDefeated = true;
            mg.CrystalClaimed = true;
            mg.Chapter05Completed = true;
            MiragemProgressSerialized = mg.ToSaveString();

            if (MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                string canonical = PlanetDiscover.Core.MiragemDeVidro.MiragemIds.DestinyCrystalCanonicalName;
                if (!MainStory.CollectedSwordFragmentNames.Contains(canonical))
                    MainStory.CollectedSwordFragmentNames.Add(canonical);
                MainStory.SwordFragmentsCollected = Math.Max(MainStory.SwordFragmentsCollected, 5);
                if (!MainStory.CompletedChapterIds.Contains(PlanetDiscover.Core.MiragemDeVidro.MiragemIds.ChapterId))
                    MainStory.CompletedChapterIds.Add(PlanetDiscover.Core.MiragemDeVidro.MiragemIds.ChapterId);
                if (MainStory.CurrentChapterIndex < 6)
                    MainStory.CurrentChapterIndex = 6;
                MainStoryChroniclesCatalog.AdvancePastCompletedChapters(MainStory);
            }

            var sync = SyncDestinyCrystalGems();
            crystalNewlyGranted = sync != null && sync.Granted.Contains(PlanetDiscover.Core.MiragemDeVidro.MiragemIds.DestinyCrystalItemId);
            if (!crystalNewlyGranted && Inventory != null)
            {
                var units = new List<CombatUnitState>();
                if (PlayerSquad != null) units.AddRange(PlayerSquad);
                if (ReserveSquad != null) units.AddRange(ReserveSquad);
                crystalNewlyGranted = DestinyCrystalGems.GrantIfMissing(
                    PlanetDiscover.Core.MiragemDeVidro.MiragemIds.DestinyCrystalItemId, Inventory, units);
            }

            var (gold, dust, xp, jp) = GetCatalogChapterRewards(5);
            if (firstCompletion)
            {
                if (Inventory != null)
                {
                    Inventory.Gold += gold;
                    Inventory.TryAddItemWithReason("pot_arcane_t2", 2, out _);
                }
                CrystalDust += dust;
                AwardPartyChapterReward(xp, jp);
            }

            CurrentSaveSceneName = PlanetDiscover.Core.MiragemDeVidro.MiragemIds.SceneName;
            CurrentSaveLocationLabel = "Miragem de Vidro — Labirinto Psíquico (Concluído)";
            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            if (firstCompletion)
            {
                SyncChapterCompletedOnline(PlanetDiscover.Core.MiragemDeVidro.MiragemIds.ChapterId, 5, ch5Puzzle, ch5Stance);
            }
            string msg = $"FRAGMENTO 5/7 (CRISTAL DO FUTURO) CONQUISTADO! +{gold:N0} SOB · +{dust} Pó de Estrela · Capítulo V (Miragem de Vidro) concluído!";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        /// <summary>
        /// Garante que Nyra Astria (Híbrida Dracônica · Cap. VI Selva Venenosa de Vyr) esteja recrutada na equipe
        /// ou reserva com sua arma única <c>wpn_leg_hibrida</c> (Chicote Vivo Dracônico Estelar).
        /// </summary>
        public CombatUnitState EnsureNyraAstriaInPlayerSquad()
        {
            string unitId = PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.NyraPartyUnitId;
            string classId = PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.NyraLegendaryClassId;
            CombatUnitState existing = FindRosterUnit(unitId) ?? FindRosterUnit("party_" + classId);
            if (existing != null)
            {
                EnsureNyraUniqueWeapon(existing);
                if (MainStory != null)
                {
                    MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                    if (!MainStory.RecruitedLegendaryIds.Contains(classId))
                        MainStory.RecruitedLegendaryIds.Add(classId);
                }
                OnStateChanged?.Invoke();
                return existing;
            }

            int leaderLv = PlayerSquad != null && PlayerSquad.Count > 0 && PlayerSquad[0] != null
                ? Math.Max(65, PlayerSquad[0].Level)
                : 65;
            var nyra = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(leaderLv);
            nyra.UnitId = unitId;
            nyra.Name = "Nyra Astria";
            nyra.IsPlayerTeam = true;
            nyra.IsCanonicalAlly = true;
            nyra.IsSeasonalEventMember = false;
            nyra.BaseLineageId = classId;
            nyra.ArcanaClassId = classId;
            EnsureNyraUniqueWeapon(nyra);

            if (PlayerSquad != null && PlayerSquad.Count < 5)
                PlayerSquad.Add(nyra);
            else if (ReserveSquad != null)
                ReserveSquad.Add(nyra);

            if (MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                if (!MainStory.RecruitedLegendaryIds.Contains(classId))
                    MainStory.RecruitedLegendaryIds.Add(classId);
            }

            Log("✦ Nyra Astria (Híbrida Dracônica) juntou-se ao Esquadrão com o Chicote Vivo Dracônico Estelar!");
            OnStateChanged?.Invoke();
            return nyra;
        }

        public void EnsureNyraUniqueWeapon(CombatUnitState nyra)
        {
            if (nyra == null) return;
            string weaponId = PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.NyraUniqueWeaponId;
            if (ItemCatalog.Get(weaponId) == null) return;
            if (string.IsNullOrEmpty(nyra.EquippedWeaponId) && !nyra.WeaponManuallyUnequipped)
            {
                nyra.EquippedWeaponId = weaponId;
                nyra.EquippedShieldOrOffhandId = null;
            }
        }

        /// <summary>
        /// Conclui oficialmente a 6ª Fase (Capítulo VI — Selva Venenosa de Vyr): marca Chapter06Completed,
        /// registra conquista de Selva de Vyr (<c>planet_vyr</c>), recruta Nyra Astria, concede idempotentemente o
        /// Fragmento 6/7 — Cristal da Vida (<c>crystal_06_vida</c>) e avança para o Cap. VII (Fenda dos Destroços).
        /// </summary>
        public ActionResult CompleteChapter06SelvaVyr() => CompleteChapter06SelvaVyr(out _, devOverride: false);

        public ActionResult CompleteChapter06SelvaVyr(out bool crystalNewlyGranted)
            => CompleteChapter06SelvaVyr(out crystalNewlyGranted, devOverride: false);

        public ActionResult CompleteChapter06SelvaVyr(out bool crystalNewlyGranted, bool devOverride)
        {
            crystalNewlyGranted = false;
            if (Journey == null) Journey = new PlayerJourneyProgressState();
            bool firstCompletion = !Journey.Chapter06Completed;
            if (firstCompletion && !TryValidatePreviousChapterPrerequisite(6, devOverride, out string prereqErr))
                return ActionResult.Fail(prereqErr);

            if (devOverride)
            {
                Journey.PrologueCompleted = true;
                Journey.Chapter01Completed = true;
                Journey.Chapter02Completed = true;
                Journey.Chapter03Completed = true;
                Journey.Chapter04Completed = true;
                Journey.Chapter05Completed = true;
            }
            Journey.Chapter06Completed = true;
            Journey.MotherShipUnlocked = true;
            Journey.RegisterConqueredPlanet(PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.SpacePlanetId);
            PlanetConquest?.SyncExternalConqueredPlanet(PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.SpacePlanetId, Galaxy);

            EnsureNyraAstriaInPlayerSquad();

            var sv = PlanetDiscover.Core.SelvaVyr.SelvaVyrProgress.FromSaveString(SelvaVyrProgressSerialized);
            bool ch6Puzzle = sv.CanopyBreathSolved || (MainStory != null && MainStory.CurrentChapterIndex == 6 && MainStory.ChapterPuzzleSolved);
            int ch6Stance = ResolveRecordedStanceInt(
                PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.ChapterId,
                6,
                (ChapterConsequenceStance)(int)sv.DilemmaChoice);
            sv.NyraRecruited = true;
            sv.AlchemistBossDefeated = true;
            sv.CrystalClaimed = true;
            sv.Chapter06Completed = true;
            SelvaVyrProgressSerialized = sv.ToSaveString();

            if (MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                string canonical = PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.DestinyCrystalCanonicalName;
                if (!MainStory.CollectedSwordFragmentNames.Contains(canonical))
                    MainStory.CollectedSwordFragmentNames.Add(canonical);
                MainStory.SwordFragmentsCollected = Math.Max(MainStory.SwordFragmentsCollected, 6);
                if (!MainStory.CompletedChapterIds.Contains(PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.ChapterId))
                    MainStory.CompletedChapterIds.Add(PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.ChapterId);
                if (MainStory.CurrentChapterIndex < 7)
                    MainStory.CurrentChapterIndex = 7;
                MainStoryChroniclesCatalog.AdvancePastCompletedChapters(MainStory);
            }

            var sync = SyncDestinyCrystalGems();
            crystalNewlyGranted = sync != null && sync.Granted.Contains(PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.DestinyCrystalItemId);
            if (!crystalNewlyGranted && Inventory != null)
            {
                var units = new List<CombatUnitState>();
                if (PlayerSquad != null) units.AddRange(PlayerSquad);
                if (ReserveSquad != null) units.AddRange(ReserveSquad);
                crystalNewlyGranted = DestinyCrystalGems.GrantIfMissing(
                    PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.DestinyCrystalItemId, Inventory, units);
            }

            var (gold, dust, xp, jp) = GetCatalogChapterRewards(6);
            if (firstCompletion)
            {
                if (Inventory != null)
                {
                    Inventory.Gold += gold;
                    Inventory.TryAddItemWithReason("pot_panacea", 2, out _);
                }
                CrystalDust += dust;
                AwardPartyChapterReward(xp, jp);
            }

            CurrentSaveSceneName = PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.SceneName;
            CurrentSaveLocationLabel = "Selva de Vyr — Santuário da Draga (Concluído)";
            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            if (firstCompletion)
            {
                SyncChapterCompletedOnline(PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.ChapterId, 6, ch6Puzzle, ch6Stance);
            }
            string msg = $"FRAGMENTO 6/7 (CRISTAL DA VIDA) CONQUISTADO! +{gold:N0} SOB · +{dust} Pó de Estrela · Capítulo VI (Selva de Vyr) concluído!";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        // ==================== CAPÍTULO VII — FENDA DOS DESTROÇOS (KIERAN ASHVALE) ====================
        public CombatUnitState EnsureKieranAshvaleInPlayerSquad()
        {
            string unitId = PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.KieranPartyUnitId;
            string classId = PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.KieranLegendaryClassId;
            CombatUnitState existing = FindRosterUnit(unitId) ?? FindRosterUnit("party_" + classId);
            if (existing != null)
            {
                EnsureUniqueWeaponIfEmpty(existing, PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.KieranUniqueWeaponId);
                RegisterLegendaryRecruited(classId);
                OnStateChanged?.Invoke();
                return existing;
            }
            int leaderLv = PlayerSquad != null && PlayerSquad.Count > 0 && PlayerSquad[0] != null ? Math.Max(75, PlayerSquad[0].Level) : 75;
            var unit = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(leaderLv);
            unit.UnitId = unitId;
            unit.Name = "Kieran Ashvale";
            unit.IsPlayerTeam = true;
            unit.IsCanonicalAlly = true;
            unit.IsSeasonalEventMember = false;
            unit.BaseLineageId = classId;
            unit.ArcanaClassId = classId;
            EnsureUniqueWeaponIfEmpty(unit, PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.KieranUniqueWeaponId);
            AddUnitToSquadOrReserve(unit);
            RegisterLegendaryRecruited(classId);
            Log("✦ Kieran Ashvale (Mercenário Dimensional) juntou-se ao Esquadrão com a Âncora Dimensional de Fenda!");
            OnStateChanged?.Invoke();
            return unit;
        }

        public ActionResult CompleteChapter07FendaDestrocos() => CompleteChapter07FendaDestrocos(out _, devOverride: false);

        public ActionResult CompleteChapter07FendaDestrocos(out bool mapNewlyGranted)
            => CompleteChapter07FendaDestrocos(out mapNewlyGranted, devOverride: false);

        public ActionResult CompleteChapter07FendaDestrocos(out bool mapNewlyGranted, bool devOverride)
        {
            mapNewlyGranted = false;
            if (Journey == null) Journey = new PlayerJourneyProgressState();
            bool firstCompletion = !Journey.Chapter07Completed;
            if (firstCompletion && !TryValidatePreviousChapterPrerequisite(7, devOverride, out string prereqErr))
                return ActionResult.Fail(prereqErr);

            if (devOverride)
            {
                Journey.PrologueCompleted = true;
                Journey.Chapter01Completed = true;
                Journey.Chapter02Completed = true;
                Journey.Chapter03Completed = true;
                Journey.Chapter04Completed = true;
                Journey.Chapter05Completed = true;
                Journey.Chapter06Completed = true;
            }
            Journey.Chapter07Completed = true;
            Journey.MotherShipUnlocked = true;
            Journey.RegisterConqueredPlanet(PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.SpacePlanetId);
            PlanetConquest?.SyncExternalConqueredPlanet(PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.SpacePlanetId, Galaxy);

            EnsureKieranAshvaleInPlayerSquad();

            var fd = PlanetDiscover.Core.FendaDestrocos.FendaDestrocosProgress.FromSaveString(FendaDestrocosProgressSerialized);
            bool ch7Puzzle = fd.RealityAnchorsSolved || (MainStory != null && MainStory.CurrentChapterIndex == 7 && MainStory.ChapterPuzzleSolved);
            int ch7Stance = ResolveRecordedStanceInt(
                PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.ChapterId,
                7,
                (ChapterConsequenceStance)(int)fd.DilemmaChoice);
            fd.KieranRecruited = true;
            fd.CommanderBossDefeated = true;
            fd.EclipseMapClaimed = true;
            fd.Chapter07Completed = true;
            FendaDestrocosProgressSerialized = fd.ToSaveString();

            if (Inventory != null && Inventory.GetCount(PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.EclipseMapRelicId) <= 0)
            {
                mapNewlyGranted = Inventory.TryAddItemWithReason(PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.EclipseMapRelicId, 1, out _);
            }

            if (MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                if (!MainStory.CompletedChapterIds.Contains(PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.ChapterId))
                    MainStory.CompletedChapterIds.Add(PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.ChapterId);
                if (MainStory.CurrentChapterIndex < 8)
                    MainStory.CurrentChapterIndex = 8;
                MainStoryChroniclesCatalog.AdvancePastCompletedChapters(MainStory);
            }

            var (gold, dust, xp, jp) = GetCatalogChapterRewards(7);
            if (firstCompletion)
            {
                if (Inventory != null)
                {
                    Inventory.Gold += gold;
                    Inventory.TryAddItemWithReason("pot_fury_t2", 2, out _);
                }
                CrystalDust += dust;
                AwardPartyChapterReward(xp, jp);
            }

            CurrentSaveSceneName = PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.SceneName;
            CurrentSaveLocationLabel = "Fenda dos Destroços — Cruzador Sombrio (Concluído)";
            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            if (firstCompletion)
            {
                SyncChapterCompletedOnline(PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.ChapterId, 7, ch7Puzzle, ch7Stance);
            }
            string msg = $"MAPA DO SANTUÁRIO DO ECLIPSE CONQUISTADO! +{gold:N0} SOB · +{dust} Pó de Estrela · Capítulo VII concluído!";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        // ==================== CAPÍTULO VIII — SANTUÁRIO DO ECLIPSE (SELENE & NOXIAN VAELOR) ====================
        public CombatUnitState EnsureSeleneAndNoxianInPlayerSquad()
        {
            string classId = PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.TwinsLegendaryClassId;
            string weaponId = PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.TwinsUniqueWeaponId;
            int leaderLv = PlayerSquad != null && PlayerSquad.Count > 0 && PlayerSquad[0] != null ? Math.Max(85, PlayerSquad[0].Level) : 85;

            var selene = FindRosterUnit(PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.SelenePartyUnitId);
            if (selene == null)
            {
                selene = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(leaderLv);
                selene.UnitId = PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.SelenePartyUnitId;
                selene.Name = "Selene Vaelor";
                selene.IsPlayerTeam = true;
                selene.IsCanonicalAlly = true;
                selene.IsSeasonalEventMember = false;
                selene.BaseLineageId = "gemea_celeste";
                selene.ArcanaClassId = classId;
                AddUnitToSquadOrReserve(selene);
            }
            EnsureUniqueWeaponIfEmpty(selene, weaponId);

            var noxian = FindRosterUnit(PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.NoxianPartyUnitId);
            if (noxian == null)
            {
                noxian = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(leaderLv);
                noxian.UnitId = PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.NoxianPartyUnitId;
                noxian.Name = "Noxian Vaelor";
                noxian.IsPlayerTeam = true;
                noxian.IsCanonicalAlly = true;
                noxian.IsSeasonalEventMember = false;
                noxian.BaseLineageId = "gemeo_abissal";
                noxian.ArcanaClassId = classId;
                AddUnitToSquadOrReserve(noxian);
            }
            EnsureUniqueWeaponIfEmpty(noxian, weaponId);

            RegisterLegendaryRecruited(classId);
            Log("✦ Selene & Noxian Vaelor (Gêmeos da Anomalia) juntaram-se ao Esquadrão com o Orbe Astrolábio da Anomalia!");
            OnStateChanged?.Invoke();
            return selene;
        }

        public ActionResult CompleteChapter08EclipsePerpetuo() => CompleteChapter08EclipsePerpetuo(out _, devOverride: false);

        public ActionResult CompleteChapter08EclipsePerpetuo(out bool crystalNewlyGranted)
            => CompleteChapter08EclipsePerpetuo(out crystalNewlyGranted, devOverride: false);

        public ActionResult CompleteChapter08EclipsePerpetuo(out bool crystalNewlyGranted, bool devOverride)
        {
            crystalNewlyGranted = false;
            if (Journey == null) Journey = new PlayerJourneyProgressState();
            bool firstCompletion = !Journey.Chapter08Completed;
            if (firstCompletion && !TryValidatePreviousChapterPrerequisite(8, devOverride, out string prereqErr))
                return ActionResult.Fail(prereqErr);

            if (devOverride)
            {
                Journey.PrologueCompleted = true;
                Journey.Chapter01Completed = true;
                Journey.Chapter02Completed = true;
                Journey.Chapter03Completed = true;
                Journey.Chapter04Completed = true;
                Journey.Chapter05Completed = true;
                Journey.Chapter06Completed = true;
                Journey.Chapter07Completed = true;
            }
            Journey.Chapter08Completed = true;
            Journey.MotherShipUnlocked = true;
            Journey.RegisterConqueredPlanet(PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.SpacePlanetId);
            PlanetConquest?.SyncExternalConqueredPlanet(PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.SpacePlanetId, Galaxy);

            EnsureSeleneAndNoxianInPlayerSquad();

            var ec = PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoProgress.FromSaveString(EclipsePerpetuoProgressSerialized);
            bool ch8Puzzle = ec.BalanceEnigmaSolved || (MainStory != null && MainStory.CurrentChapterIndex == 8 && MainStory.ChapterPuzzleSolved);
            int ch8Stance = ResolveRecordedStanceInt(
                PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.ChapterId,
                8,
                (ChapterConsequenceStance)(int)ec.DilemmaChoice);
            ec.TwinsRecruited = true;
            ec.VanguardBossDefeated = true;
            ec.Fragment7ALightClaimed = true;
            ec.Fragment7BShadowClaimed = true;
            ec.Chapter08Completed = true;
            EclipsePerpetuoProgressSerialized = ec.ToSaveString();

            if (MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                string canonical = PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.DestinyCrystalCanonicalName;
                if (!MainStory.CollectedSwordFragmentNames.Contains(canonical))
                    MainStory.CollectedSwordFragmentNames.Add(canonical);
                MainStory.SwordFragmentsCollected = Math.Max(MainStory.SwordFragmentsCollected, 7);
                if (!MainStory.CompletedChapterIds.Contains(PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.ChapterId))
                    MainStory.CompletedChapterIds.Add(PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.ChapterId);
                if (MainStory.CurrentChapterIndex < 9)
                    MainStory.CurrentChapterIndex = 9;
                MainStoryChroniclesCatalog.AdvancePastCompletedChapters(MainStory);
            }

            var sync = SyncDestinyCrystalGems();
            crystalNewlyGranted = sync != null && sync.Granted.Contains(PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.DestinyCrystalItemId);
            if (!crystalNewlyGranted && Inventory != null)
            {
                var units = new List<CombatUnitState>();
                if (PlayerSquad != null) units.AddRange(PlayerSquad);
                if (ReserveSquad != null) units.AddRange(ReserveSquad);
                crystalNewlyGranted = DestinyCrystalGems.GrantIfMissing(
                    PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.DestinyCrystalItemId, Inventory, units);
            }

            var (gold, dust, xp, jp) = GetCatalogChapterRewards(8);
            if (firstCompletion)
            {
                if (Inventory != null)
                {
                    Inventory.Gold += gold;
                    Inventory.TryAddItemWithReason("pot_aegis_t2", 2, out _);
                }
                CrystalDust += dust;
                AwardPartyChapterReward(xp, jp);
            }

            CurrentSaveSceneName = PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.SceneName;
            CurrentSaveLocationLabel = "Santuário do Eclipse — Espada Completa 7/7 (Concluído)";
            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            if (firstCompletion)
            {
                SyncChapterCompletedOnline(PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.ChapterId, 8, ch8Puzzle, ch8Stance);
            }
            string msg = $"FRAGMENTOS 7A & 7B (POLARIDADE) CONQUISTADOS! Espada do Destino 7/7 completa! +{gold:N0} SOB · +{dust} Pó de Estrela!";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        // ==================== CAPÍTULO IX — MAR DE NÉVOA ÔMEGA (DARIAN LOCKE) ====================
        public CombatUnitState EnsureDarianLockeInPlayerSquad()
        {
            string unitId = PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.DarianPartyUnitId;
            string classId = PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.DarianLegendaryClassId;
            CombatUnitState existing = FindRosterUnit(unitId) ?? FindRosterUnit("party_" + classId);
            if (existing != null)
            {
                EnsureUniqueWeaponIfEmpty(existing, PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.DarianUniqueWeaponId);
                RegisterLegendaryRecruited(classId);
                OnStateChanged?.Invoke();
                return existing;
            }
            int leaderLv = PlayerSquad != null && PlayerSquad.Count > 0 && PlayerSquad[0] != null ? Math.Max(90, PlayerSquad[0].Level) : 90;
            var unit = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(leaderLv);
            unit.UnitId = unitId;
            unit.Name = "Darian Locke";
            unit.IsPlayerTeam = true;
            unit.IsCanonicalAlly = true;
            unit.IsSeasonalEventMember = false;
            unit.BaseLineageId = classId;
            unit.ArcanaClassId = classId;
            EnsureUniqueWeaponIfEmpty(unit, PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.DarianUniqueWeaponId);
            AddUnitToSquadOrReserve(unit);
            RegisterLegendaryRecruited(classId);
            Log("✦ Darian Locke (Corsário Estelar) juntou-se ao Esquadrão com o Tridente-Bússola do Corsário Estelar! (9/9 Lendários!)");
            OnStateChanged?.Invoke();
            return unit;
        }

        public ActionResult CompleteChapter09MarDeNevoa() => CompleteChapter09MarDeNevoa(out _, devOverride: false);

        public ActionResult CompleteChapter09MarDeNevoa(out bool sextantNewlyGranted)
            => CompleteChapter09MarDeNevoa(out sextantNewlyGranted, devOverride: false);

        public ActionResult CompleteChapter09MarDeNevoa(out bool sextantNewlyGranted, bool devOverride)
        {
            sextantNewlyGranted = false;
            if (Journey == null) Journey = new PlayerJourneyProgressState();
            bool firstCompletion = !Journey.Chapter09Completed;
            if (firstCompletion && !TryValidatePreviousChapterPrerequisite(9, devOverride, out string prereqErr))
                return ActionResult.Fail(prereqErr);

            if (devOverride)
            {
                Journey.PrologueCompleted = true;
                Journey.Chapter01Completed = true;
                Journey.Chapter02Completed = true;
                Journey.Chapter03Completed = true;
                Journey.Chapter04Completed = true;
                Journey.Chapter05Completed = true;
                Journey.Chapter06Completed = true;
                Journey.Chapter07Completed = true;
                Journey.Chapter08Completed = true;
            }
            Journey.Chapter09Completed = true;
            Journey.MotherShipUnlocked = true;
            Journey.DiscoverRadarBody(PlayerJourneyProgressState.Planet9MarDeNevoaId);

            EnsureDarianLockeInPlayerSquad();

            var mn = PlanetDiscover.Core.MarDeNevoa.MarDeNevoaProgress.FromSaveString(MarDeNevoaProgressSerialized);
            bool ch9Puzzle = mn.GravitySextantSolved || (MainStory != null && MainStory.CurrentChapterIndex == 9 && MainStory.ChapterPuzzleSolved);
            int ch9Stance = ResolveRecordedStanceInt(
                PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.ChapterId,
                9,
                (ChapterConsequenceStance)(int)mn.DilemmaChoice);
            mn.DarianRecruited = true;
            mn.DreadnoughtBossDefeated = true;
            mn.LivingSextantClaimed = true;
            mn.Chapter09Completed = true;
            if (mn.AreRefugeesSaved) mn.FreightersEscortedSafe = 3;
            MarDeNevoaProgressSerialized = mn.ToSaveString();

            if (Inventory != null && Inventory.GetCount(PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.LivingSextantRelicId) <= 0)
            {
                sextantNewlyGranted = Inventory.TryAddItemWithReason(PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.LivingSextantRelicId, 1, out _);
            }

            if (MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                if (!MainStory.CompletedChapterIds.Contains(PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.ChapterId))
                    MainStory.CompletedChapterIds.Add(PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.ChapterId);
                if (MainStory.CurrentChapterIndex < 10)
                    MainStory.CurrentChapterIndex = 10;
                MainStoryChroniclesCatalog.AdvancePastCompletedChapters(MainStory);
            }

            var (gold, dust, xp, jp) = GetCatalogChapterRewards(9);
            if (firstCompletion)
            {
                if (Inventory != null)
                {
                    Inventory.Gold += gold;
                    Inventory.TryAddItemWithReason("pot_crystal_luck", 2, out _);
                }
                CrystalDust += dust;
                AwardPartyChapterReward(xp, jp);
            }

            CurrentSaveSceneName = PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.SceneName;
            CurrentSaveLocationLabel = "Mar de Névoa Ômega — Sextante Vivo (Concluído)";
            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            if (firstCompletion)
            {
                SyncChapterCompletedOnline(PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.ChapterId, 9, ch9Puzzle, ch9Stance);
            }
            string msg = $"SEXTANTE VIVO CONQUISTADO! 9/9 Heróis Lendários reunidos! +{gold:N0} SOB · +{dust} Pó de Estrela · Capítulo IX concluído!";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        // ==================== CAPÍTULO X — CORAÇÃO DE ANU & EPÍLOGO PORTO LIVRE ====================
        public ActionResult CompleteChapter10CoracaoAnu(string monumentOptionId = null)
            => CompleteChapter10CoracaoAnu(monumentOptionId, devOverride: false);

        public ActionResult CompleteChapter10CoracaoAnu(string monumentOptionId, bool devOverride)
        {
            if (Journey == null) Journey = new PlayerJourneyProgressState();
            bool firstCompletion = !Journey.Chapter10Completed;
            if (firstCompletion && !TryValidatePreviousChapterPrerequisite(10, devOverride, out string prereqErr))
                return ActionResult.Fail(prereqErr);

            if (devOverride)
            {
                Journey.PrologueCompleted = true;
                Journey.Chapter01Completed = true;
                Journey.Chapter02Completed = true;
                Journey.Chapter03Completed = true;
                Journey.Chapter04Completed = true;
                Journey.Chapter05Completed = true;
                Journey.Chapter06Completed = true;
                Journey.Chapter07Completed = true;
                Journey.Chapter08Completed = true;
                Journey.Chapter09Completed = true;
            }
            Journey.Chapter10Completed = true;
            Journey.MotherShipUnlocked = true;
            Journey.RegisterConqueredPlanet(PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.SpacePlanetId);
            Journey.DiscoverRadarBody(PlayerJourneyProgressState.PortoLivreRadarId);
            PlanetConquest?.SyncExternalConqueredPlanet(PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.SpacePlanetId, Galaxy);

            string chosenMonument = string.IsNullOrWhiteSpace(monumentOptionId)
                ? PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.MonumentCircleOfTenId
                : NormalizeCanonicalMonumentId(monumentOptionId);

            var ca = PlanetDiscover.Core.CoracaoAnu.CoracaoAnuProgress.FromSaveString(CoracaoAnuProgressSerialized);
            bool ch10Puzzle = ca.ThreeVisionsSolved || (MainStory != null && MainStory.CurrentChapterIndex == 10 && MainStory.ChapterPuzzleSolved);
            int ch10Stance = ResolveRecordedStanceInt(
                PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.Chapter10Id,
                10,
                (ChapterConsequenceStance)(int)ca.DilemmaChoice);
            ca.AllTenHeroesAssembled = true;
            ca.MalakorDefeated = true;
            ca.ButterflyAwakened = true;
            ca.EpilogueMonumentId = chosenMonument;
            ca.Chapter10Completed = true;
            CoracaoAnuProgressSerialized = ca.ToSaveString();

            SideQuests?.UnlockClass(PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.NucleoPrimordialClassId);

            if (MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                MainStory.EpilogueMonumentId = chosenMonument;
                if (!MainStory.UnlockedCosmeticSignatures.Contains(chosenMonument))
                    MainStory.UnlockedCosmeticSignatures.Add(chosenMonument);
                if (!MainStory.CompletedChapterIds.Contains(PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.Chapter10Id))
                    MainStory.CompletedChapterIds.Add(PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.Chapter10Id);
                if (MainStory.CurrentChapterIndex < 11)
                    MainStory.CurrentChapterIndex = 11;
                MainStoryChroniclesCatalog.AdvancePastCompletedChapters(MainStory);
            }

            var (gold, dust, xp, jp) = GetCatalogChapterRewards(10);
            if (firstCompletion)
            {
                if (Inventory != null)
                {
                    Inventory.Gold += gold;
                    Inventory.TryAddItemWithReason("pot_supreme_anu", 3, out _);
                }
                CrystalDust += dust;
                AwardPartyChapterReward(xp, jp);
            }

            CurrentSaveSceneName = PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.SceneName;
            CurrentSaveLocationLabel = "Coração Estilhaçado de ANU — Despertar da Borboleta";
            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            var monumentBody = new StoryEpilogueMonumentBody
            {
                accountId = ActiveAccountId ?? "",
                monumentOptionId = chosenMonument
            };
            if (firstCompletion)
            {
                SyncChapterCompletedOnline(
                    PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.Chapter10Id,
                    10,
                    ch10Puzzle,
                    ch10Stance,
                    chosenMonument,
                    () => TrySyncStoryOnline((api2, token2) => api2.SetEpilogueMonumentDetailed(token2, monumentBody, blocking: false, null)));
            }
            else
            {
                TrySyncStoryOnline((api, token) => api.SetEpilogueMonumentDetailed(token, monumentBody, blocking: false, null));
            }
            string msg = $"DESPERTAR DA BORBOLETA CÓSMICA! Arquiteto Malakor redimido · Classe Núcleo Primordial liberada! +{gold:N0} SOB · +{dust} Pó!";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult CompleteEpiloguePortoLivre()
        {
            if (Journey == null) Journey = new PlayerJourneyProgressState();
            bool firstCompletion = !Journey.EpilogueCompleted;
            Journey.Chapter10Completed = true;
            Journey.EpilogueCompleted = true;
            Journey.DiscoverRadarBody(PlayerJourneyProgressState.PortoLivreRadarId);

            var ca = PlanetDiscover.Core.CoracaoAnu.CoracaoAnuProgress.FromSaveString(CoracaoAnuProgressSerialized);
            ca.Chapter10Completed = true;
            ca.EpilogueCompleted = true;
            CoracaoAnuProgressSerialized = ca.ToSaveString();

            if (MainStory != null)
            {
                MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
                if (!MainStory.CompletedChapterIds.Contains(PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.EpilogueChapterId))
                    MainStory.CompletedChapterIds.Add(PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.EpilogueChapterId);
                MainStory.ChroniclesCompleted = true;
                MainStoryChroniclesCatalog.AdvancePastCompletedChapters(MainStory);
            }

            var (gold, dust, xp, jp) = GetCatalogChapterRewards(11);
            if (firstCompletion)
            {
                if (Inventory != null)
                {
                    Inventory.Gold += gold;
                    Inventory.TryAddItemWithReason("pot_supreme_anu", 2, out _);
                }
                CrystalDust += dust;
                AwardPartyChapterReward(xp, jp);
            }

            CurrentSaveSceneName = PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.EpilogueSceneName;
            CurrentSaveLocationLabel = "Porto Livre de ANU — Crônicas Concluídas";
            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: false);
            if (firstCompletion)
            {
                string monId = NormalizeCanonicalMonumentId(MainStory != null ? MainStory.EpilogueMonumentId : ca.EpilogueMonumentId);
                SyncChapterCompletedOnline(
                    PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.EpilogueChapterId,
                    11,
                    puzzleSolved: true,
                    stance: 0,
                    monumentOptionId: monId);
            }
            string msg = $"EPÍLOGO CONCLUÍDO! Bem-vindo ao Porto Livre de ANU e ao Pós-Jogo das 22 Supremas Divindades! +{gold:N0} SOB · +{dust} Pó!";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        // ==================== LIVRO II-B — CENAS DA TRIPULAÇÃO (+15 PÓ / +40 JP) ====================
        public ActionResult WatchCrewDialogueScene(string sceneId)
        {
            var scene = CrewDialogueAndBanterCatalog.GetScene(sceneId);
            if (scene == null)
                return ActionResult.Fail("Cena da tripulação não encontrada.");
            if (MainStory == null) MainStory = new MainStoryChroniclesState();
            MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
            if (!CrewDialogueAndBanterCatalog.IsSceneUnlocked(scene, MainStory))
                return ActionResult.Fail($"Avance na campanha para desbloquear '{scene.Title}'.");

            bool firstWatch = !CrewDialogueAndBanterCatalog.HasWatchedScene(MainStory, scene.SceneId);
            if (firstWatch)
            {
                MainStory.WatchedCrewSceneIds.Add(scene.SceneId);
                CrystalDust += scene.RewardCrystalDust;
                AwardPartyChapterReward(0, scene.RewardJp);
                var body = new StoryCrewSceneWatchBody
                {
                    accountId = ActiveAccountId ?? "",
                    sceneId = scene.SceneId
                };
                TrySyncStoryOnline((api, token) => api.WatchCrewScene(token, body, blocking: false, null));
                string msg = $"Cena assistida: '{scene.Title}' (+{scene.RewardCrystalDust} Pó de Cristal · +{scene.RewardJp} JP)!";
                Log(msg);
                OnStateChanged?.Invoke();
                return ActionResult.Success(msg);
            }

            return ActionResult.Success($"Cena revisitada: '{scene.Title}'.");
        }

        // ==================== PILAR 4 — 22 QUESTS PLANETÁRIAS & ESCONDIDAS (11 MUNDOS) ====================
        public ActionResult CompleteFourLayerSecondaryQuest(string planetOrQuestId)
        {
            var cosmos = FourLayerCosmos;
            if (!cosmos.TryCompleteSecondaryQuest(planetOrQuestId, out string questId, out string msg))
                return ActionResult.Fail(msg);

            if (string.Equals(questId, "sq_10_mina_po_cristal", StringComparison.OrdinalIgnoreCase))
            {
                CrystalDust += 2500;
                if (Inventory != null) Inventory.Gold += 900;
            }
            else if (string.Equals(questId, "sq_11_bastiao_arquitetos", StringComparison.OrdinalIgnoreCase))
            {
                CrystalDust += 320;
                if (Inventory != null) Inventory.Gold += 1500;
            }
            else
            {
                CrystalDust += 120;
                if (Inventory != null) Inventory.Gold += 400;
            }
            SavePlanetaryQuestsProgress();
            var body = new PlanetaryQuestBody
            {
                accountId = ActiveAccountId ?? "",
                questId = questId
            };
            TrySyncStoryOnline((api, token) => api.ProgressPlanetaryQuest(token, body, blocking: false, _ =>
                TrySyncStoryOnline((api2, token2) => api2.ClaimPlanetaryQuest(token2, body, blocking: false, null))));
            Log(msg);
            return ActionResult.Success(msg);
        }

        public ActionResult CompleteFourLayerHiddenMission(string planetOrMissionId)
        {
            var cosmos = FourLayerCosmos;
            if (!cosmos.TryCompleteHiddenMission(planetOrMissionId, out string missionId, out string unlockedLegId, out string msg))
                return ActionResult.Fail(msg);

            if (string.Equals(missionId, "hm_11_forja_divindade", StringComparison.OrdinalIgnoreCase))
            {
                CrystalDust += 600;
                if (Inventory != null) Inventory.Gold += 2200;
            }
            else if (string.Equals(missionId, "hm_10_memoria_anu", StringComparison.OrdinalIgnoreCase))
            {
                CrystalDust += 350;
                if (Inventory != null) Inventory.Gold += 1200;
            }
            else
            {
                CrystalDust += 220;
                if (Inventory != null) Inventory.Gold += 600;
            }
            if (!string.IsNullOrEmpty(unlockedLegId))
                RegisterLegendaryRecruitedByFourLayerId(unlockedLegId);
            SavePlanetaryQuestsProgress();
            var body = new PlanetaryQuestBody
            {
                accountId = ActiveAccountId ?? "",
                questId = missionId
            };
            TrySyncStoryOnline((api, token) => api.ProgressPlanetaryQuest(token, body, blocking: false, _ =>
                TrySyncStoryOnline((api2, token2) => api2.ClaimPlanetaryQuest(token2, body, blocking: false, null))));
            Log(msg);
            return ActionResult.Success(msg);
        }

        private void RegisterLegendaryRecruitedByFourLayerId(string fourLayerLegId)
        {
            if (string.IsNullOrWhiteSpace(fourLayerLegId)) return;
            if (fourLayerLegId.Contains("angelica")) RegisterLegendaryRecruited("paladina_solar");
            else if (fourLayerLegId.Contains("valerius")) RegisterLegendaryRecruited("grao_arquiteto_lamina");
            else if (fourLayerLegId.Contains("dante")) RegisterLegendaryRecruited("engenheiro_balistico");
            else if (fourLayerLegId.Contains("rhea")) RegisterLegendaryRecruited("quebradora_sistemas");
            else if (fourLayerLegId.Contains("lucien")) RegisterLegendaryRecruited("inquisidor_psionico");
            else if (fourLayerLegId.Contains("nyra")) RegisterLegendaryRecruited("hibrida_draconica");
            else if (fourLayerLegId.Contains("kieran")) RegisterLegendaryRecruited("mercenario_dimensional");
            else if (fourLayerLegId.Contains("selene") || fourLayerLegId.Contains("noxian")) RegisterLegendaryRecruited("gemeos_anomalia");
            else if (fourLayerLegId.Contains("darian")) RegisterLegendaryRecruited("corsario_estelar");
        }

        private void EnsureUniqueWeaponIfEmpty(CombatUnitState unit, string weaponId)
        {
            if (unit == null || ItemCatalog.Get(weaponId) == null) return;
            if (string.IsNullOrEmpty(unit.EquippedWeaponId) && !unit.WeaponManuallyUnequipped)
            {
                unit.EquippedWeaponId = weaponId;
                unit.EquippedShieldOrOffhandId = null;
            }
        }

        private void AddUnitToSquadOrReserve(CombatUnitState unit)
        {
            if (unit == null) return;
            if (PlayerSquad != null && PlayerSquad.Count < MaxActivePartySize)
                PlayerSquad.Add(unit);
            else if (ReserveSquad != null)
                ReserveSquad.Add(unit);
        }

        private void RegisterLegendaryRecruited(string legendaryClassId)
        {
            if (MainStory == null || string.IsNullOrWhiteSpace(legendaryClassId)) return;
            MainStoryChroniclesCatalog.EnsureStateLists(MainStory);
            if (!MainStory.RecruitedLegendaryIds.Contains(legendaryClassId))
                MainStory.RecruitedLegendaryIds.Add(legendaryClassId);
        }

        private void AwardPartyChapterReward(int xp, int jp)
        {
            if (PlayerSquad == null) return;
            for (int i = 0; i < PlayerSquad.Count; i++)
            {
                var u = PlayerSquad[i];
                if (u == null) continue;
                ExperienceSystem.AwardExperience(u, xp, jp);
                if (xp > 0)
                {
                    u.CurrentHp = u.MaxHp;
                    u.CurrentMp = u.MaxMp;
                }
            }
            if (xp > 0) AwardCombatKillWeaponMasteryXp(xp);
        }

        /// <summary>
        /// Garante que o Anão Comerciante &amp; Ferreiro esteja ativo na Sala de Máquinas da Nave-Mãe
        /// sempre que o jogador embarcar na Nave sem ter abandonado a Cidade do Korr no Cenário C.
        /// Se `KorrCityAbandoned == true`, o Anão permanece permanentemente ausente.
        /// </summary>
        public void ReconcileDwarfRescueStateForMotherShip()
        {
            bool abandoned = CenarioCBossDilemma != null && CenarioCBossDilemma.KorrCityAbandoned;
            if (abandoned) return;
            if (KoorDwarfMerchant == null) KoorDwarfMerchant = new KoorDwarfMerchantSystem();
            if (!KoorDwarfMerchant.IsRescuedToShipEngineRoom)
                KoorDwarfMerchant.RelocateToShipEngineRoomAfterRescue();
        }

        /// <summary>
        /// Registra a conquista de um planeta na galáxia e desbloqueia a Tela da Base Planetária (Colônia & Produção)
        /// assim que o 1º planeta for conquistado!
        /// </summary>
        public ActionResult MarkPlanetConquered(string planetId)
            => MarkPlanetConqueredCore(planetId, notifyStateChanged: true);

        private ActionResult MarkPlanetConqueredCore(string planetId, bool notifyStateChanged)
        {
            if (string.IsNullOrWhiteSpace(planetId))
                return ActionResult.Fail("ID do planeta inválido.");

            if (Journey == null) Journey = new PlayerJourneyProgressState();
            bool wasUnlocked = Journey.IsPlanetaryBaseUnlocked;
            Journey.RegisterConqueredPlanet(planetId);
            if (Journey.CurrentStage < PlayerJourneyStage.ConqueredPlanetBase)
                Journey.CurrentStage = PlayerJourneyStage.ConqueredPlanetBase;
            PlanetConquest?.SyncExternalConqueredPlanet(planetId, Galaxy);

            var planet = Galaxy?.GetPlanetOrSecret(planetId);
            string pName = planet != null ? planet.Name : planetId;
            if (!wasUnlocked)
            {
                Log($"1º PLANETA CONQUISTADO ({pName})! A Tela da Base Planetária (Colônia & Produção) foi DESBLOQUEADA!");
            }
            else
            {
                Log($"Planeta conquistado: {pName} ({Journey.ConqueredPlanetIds.Count} planetas sob seu domínio).");
            }
            if (notifyStateChanged)
                OnStateChanged?.Invoke();
            return ActionResult.Success($"Planeta {pName} conquistado! Base Planetária desbloqueada.");
        }

        // =========================================================================
        // CONQUISTA DE PLANETAS (F1 -> NAVE-MÃE -> 1ª BASE TERRA NOVA -> COLÔNIAS)
        // =========================================================================

        private static bool IsNonRtsConquestPlanet(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            return SecretPlanetSceneCatalog.TryGetByPlanetId(planetId.Trim(), out var spec)
                && !spec.SupportsPlanetaryConquestRts;
        }

        private bool IsConquerableRtsPlanet(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string clean = planetId.Trim();
            if (string.Equals(clean, PlanetConquestManager.Chapter01OriginPlanetId, StringComparison.OrdinalIgnoreCase))
                return false;
            if (IsNonRtsConquestPlanet(clean))
                return false;
            return Galaxy != null && Galaxy.GetPlanetOrSecret(clean) != null;
        }

        private PlanetNode ResolveAndRegisterConquestPlanet(string planetId)
        {
            if (Galaxy == null || string.IsNullOrWhiteSpace(planetId)) return null;
            string cleanId = planetId.Trim();
            if (StarGalaxySystem.IsSecretCampaignPlanetId(cleanId))
                Galaxy.EnsureSecretCampaignPlanetRegistered(cleanId);
            if (StarGalaxySystem.IsExtraCosmosConquestPlanetId(cleanId))
                Galaxy.EnsureExtraConquestPlanetRegistered(cleanId);
            return Galaxy.GetPlanetOrSecret(cleanId);
        }

        /// <summary>
        /// Inicia ou retoma a operação de conquista de um planeta saindo da Ponte da Nave-Mãe.
        /// Não altera nem dispara o sistema de combate espacial — se o planeta ainda está em
        /// <see cref="PlanetConquestStage.OrbitalContested"/>, aguarda o hook <see cref="ClearOrbitalConquestHook"/>
        /// disparado pelo Combate Cósmico ao limpar a órbita (exceto sob <paramref name="devOverride"/>).
        /// </summary>
        public ActionResult StartPlanetConquestFromMotherShip(string planetId, bool devOverride = false)
        {
            if (Galaxy == null)
                return ActionResult.Fail("Sistema estelar indisponível.");

            PlanetConquest.EnsureInitializedForGalaxy(Galaxy);
            string targetId = string.IsNullOrWhiteSpace(planetId)
                ? PlanetConquestManager.RecommendedFirstBasePlanetId
                : planetId.Trim();

            if (IsNonRtsConquestPlanet(targetId))
                return ActionResult.Fail($"O planeta '{targetId}' não suporta conquista planetária RTS.");

            var target = ResolveAndRegisterConquestPlanet(targetId);
            if (target == null)
                return ActionResult.Fail($"Planeta '{targetId}' não encontrado na galáxia.");

            int heroLv = ResolvePrimaryHeroLevelForConquest();
            if (!PlanetConquest.BeginConquestOperation(target, heroLv, devOverride, out var stage, out string opMsg))
                return ActionResult.Fail(opMsg);

            if (stage == PlanetConquestStage.OrbitalContested && !devOverride)
            {
                Log(opMsg);
                OnStateChanged?.Invoke();
                return ActionResult.Fail(opMsg);
            }

            if (stage == PlanetConquestStage.OrbitalContested && devOverride)
            {
                PlanetConquest.MarkOrbitalPhaseCleared(target.PlanetId, Galaxy, out _);
                TrySyncClearOrbitWithBackend(target.PlanetId);
                stage = PlanetConquestStage.ReadyForMothershipLanding;
            }

            // Sai da Nave-Mãe: limpa BuyBack do Anão e desce para a superfície do planeta escolhido
            IsInsideMotherShip = false;
            KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
            // Pousar em um planeta-colônia (ex.: Terra Nova) encerra o estado de exploração do Capítulo I (Khar-Dûn),
            // senão IsInChapter01KharDun sequestraria o PlanetSurfaceRenderer e o planeta inicial não apareceria.
            if (Chapter01 != null) Chapter01.IsActive = false;

            if (Galaxy.Ship != null)
                Galaxy.Ship.CurrentPlanetId = target.PlanetId;

            if (!Story.VisitedPlanetIds.Contains(target.PlanetId))
                Story.VisitedPlanetIds.Add(target.PlanetId);

            MainStoryChroniclesCatalog.NotifyProgress(MainStory, ChronicleStageObjectiveType.VisitWorldPlanet, 1);
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.VisitAnyPlanet, 1);

            Clock.SetPlanetaryTimezone(target.PlanetaryTimezoneOffsetHours);
            GetOrCreateGrid(target);
            HeroMapTile = new TileCoord(0, 0);
            HeroWorldX = 0f;
            HeroWorldZ = 0f;
            HeroYawDegrees = 180f;
            CurrentMode = GameModeState.FarmAndExplore;
            CurrentSaveLocationLabel = stage == PlanetConquestStage.Conquered
                ? $"Colônia — {target.Name}"
                : $"Conquista — {target.Name}";

            Log(opMsg);
            OnPlanetConquestStageChanged?.Invoke(target.PlanetId, stage);
            OnStateChanged?.Invoke();
            return ActionResult.Success(opMsg);
        }

        /// <summary>
        /// Hook oficial chamado pelo Combate Cósmico (ex.: <c>SpaceFlightWorld3DController</c>) ao vencer a batalha orbital.
        /// Avança o planeta de OrbitalContested -> ReadyForMothershipLanding (órbita limpa: pouso liberado).
        /// </summary>
        public ActionResult ClearOrbitalConquestHook(string planetId)
        {
            PlanetConquest.EnsureInitializedForGalaxy(Galaxy);
            if (!PlanetConquest.MarkOrbitalPhaseCleared(planetId, Galaxy, out string msg))
                return ActionResult.Fail(msg);

            Log(msg);
            TrySyncClearOrbitWithBackend(planetId);
            OnPlanetConquestStageChanged?.Invoke(planetId, PlanetConquestStage.ReadyForMothershipLanding);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        /// <summary>
        /// Conclui oficialmente a conquista planetária quando a Nave-Mãe (Gota d'Água) pousa e
        /// se transforma no Quartel General Central (`base_hub`).
        /// </summary>
        public ActionResult CompleteMothershipLandingConquest(int tileX, int tileZ)
            => CompleteMothershipLandingConquest(tileX, tileZ, explicitPlanetId: null, syncWithBackend: true);

        /// <summary>
        /// Overload explícito para fundar/reposicionar a colônia de um planeta específico sem mutar o
        /// <see cref="ActivePlanet"/> incorreto; persiste a origem real do QG em <c>LandingTileX/Z</c> antes da sincronização.
        /// </summary>
        public ActionResult CompleteMothershipLandingConquest(int tileX, int tileZ, string explicitPlanetId, bool syncWithBackend = true)
        {
            var planet = !string.IsNullOrWhiteSpace(explicitPlanetId)
                ? ResolveAndRegisterConquestPlanet(explicitPlanetId)
                : ActivePlanet;
            if (planet == null)
                return ActionResult.Fail("Nenhum planeta ativo para pousar a Nave-Mãe.");

            PlanetConquest.EnsureInitializedForGalaxy(Galaxy);
            if (!PlanetConquest.CompleteMothershipLanding(planet, tileX, tileZ, out var reward, out string msg))
                return ActionResult.Fail(msg);

            // A Nave-Mãe pousada vira o Quartel General: resolve a origem real fora da fazenda e grava em LandingTileX/Z.
            var resolvedOrigin = EnsureHeadquartersAtLandingForPlanet(planet, tileX, tileZ);
            var rec = PlanetConquest.GetRecord(planet.PlanetId);
            if (rec != null)
            {
                rec.LandingTileX = resolvedOrigin.X;
                rec.LandingTileZ = resolvedOrigin.Z;
            }

            // Garante os 3 coletores iniciais estilo Warcraft (Rover Aranha, Drone, Golem) operando na nova base!
            ResourceMine?.EnsureStarterHarvestersForBase(planet.PlanetId);

            if (reward != null)
            {
                Inventory.Gold += reward.Sovereigns;
                ResourceMine.AddResource(PlanetResourceType.Metals, reward.Metals, Inventory);
                ResourceMine.AddResource(PlanetResourceType.Minerals, reward.Minerals, Inventory);
                ResourceMine.AddResource(PlanetResourceType.OrganicMatter, reward.Organic, Inventory);
                CrystalDust += reward.CrystalDust;
            }

            CurrentSaveLocationLabel = $"Base — {planet.Name}";
            MarkPlanetConqueredCore(planet.PlanetId, notifyStateChanged: false);

            if (reward != null)
            {
                Log($"{msg} Recompensa de Fundação: +{reward.Sovereigns:N0} SOB, +{reward.Metals} Metais, +{reward.Minerals} Minerais, +{reward.Organic} Orgânicos, +{reward.CrystalDust} Pó de Estrela!");
                OnPlanetConquestStageChanged?.Invoke(planet.PlanetId, PlanetConquestStage.Conquered);
                OnPlanetConquestCompleted?.Invoke(reward);
            }

            if (syncWithBackend)
                TrySyncFoundColonyWithBackend(planet.PlanetId, resolvedOrigin.X, resolvedOrigin.Z);

            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        /// <summary>
        /// Inicia a Batalha de Conquista Planetária (Modo StarCraft: Base ANU vs Base Arconde)
        /// para o planeta escolhido. Chamado sempre que o jogador decide conquistar um planeta.
        /// </summary>
        public ActionResult StartPlanetaryConquestBattle(string planetId, bool devOverride = false)
        {
            if (Galaxy == null)
                return ActionResult.Fail("Sistema estelar indisponível.");

            PlanetConquest.EnsureInitializedForGalaxy(Galaxy);
            string targetId = string.IsNullOrWhiteSpace(planetId)
                ? (ActivePlanet != null ? ActivePlanet.PlanetId : PlanetConquestManager.RecommendedFirstBasePlanetId)
                : planetId.Trim();

            if (IsNonRtsConquestPlanet(targetId))
                return ActionResult.Fail($"O planeta '{targetId}' não suporta conquista planetária RTS.");

            var target = ResolveAndRegisterConquestPlanet(targetId);
            if (target == null)
                return ActionResult.Fail($"Planeta '{targetId}' não encontrado na galáxia.");

            int heroLv = ResolvePrimaryHeroLevelForConquest();
            if (!PlanetConquest.BeginGroundConquestBattle(target, heroLv, devOverride, out string msg))
                return ActionResult.Fail(msg);

            Log(msg);
            OnPlanetConquestStageChanged?.Invoke(target.PlanetId, PlanetConquest.GetOrCreateRecord(target).Stage);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        /// <summary>
        /// Conclui a Batalha de Conquista Planetária (Modo StarCraft).
        /// Em caso de vitória, entrega espólios de guerra (fórmula única oficial espelhada em Server/planet_conquest.mjs),
        /// limita vitórias repetidas em planetas já conquistados ou já vencidos a uma escaramuça reduzida (20% com teto),
        /// e (com autoFoundBase=true) pousa direto no MODO BASE com QG e coletores Warcraft ativos.
        /// </summary>
        public ActionResult CompletePlanetaryConquestBattle(
            string planetId,
            bool victory,
            int bonusMetals = 0,
            int bonusMinerals = 0,
            int bonusOrganic = 0,
            bool autoFoundBase = true)
        {
            LastConquestWasRepeatSkirmish = false;
            LastConquestDefeatedNewGeneralId = string.Empty;
            if (Galaxy == null)
                return ActionResult.Fail("Sistema estelar indisponível.");

            PlanetConquest.EnsureInitializedForGalaxy(Galaxy);
            string targetId = string.IsNullOrWhiteSpace(planetId)
                ? (ActivePlanet != null ? ActivePlanet.PlanetId : PlanetConquestManager.RecommendedFirstBasePlanetId)
                : planetId.Trim();

            if (IsNonRtsConquestPlanet(targetId))
                return ActionResult.Fail($"O planeta '{targetId}' não suporta conquista planetária RTS.");

            var target = ResolveAndRegisterConquestPlanet(targetId);
            if (target == null)
                return ActionResult.Fail($"Planeta '{targetId}' não encontrado.");

            if (!victory)
            {
                NotifyConquestDailyProgress(false);
                string defeatMsg = $"Derrota na Conquista de {target.Name}. Reorganize suas 22 Classes, Monstros e Naves e tente novamente!";
                Log(defeatMsg);
                NotifyStateChanged();
                return ActionResult.Fail(defeatMsg);
            }

            // Captura antes de marcar como conquistado para impedir farm infinito da recompensa cheia (inclusive em callers isolados antes da fundação).
            var preRecord = PlanetConquest.GetRecord(target.PlanetId);
            bool wasAlreadyConquered = preRecord != null && preRecord.IsConquered;
            bool wasAlreadyWon = wasAlreadyConquered || (preRecord != null && (preRecord.GroundBattleWon || preRecord.GroundBattlesWonCount > 0));

            if (!PlanetConquest.MarkGroundConquestBattleWon(target, out string winMsg))
                return ActionResult.Fail(winMsg);

            LastConquestWasRepeatSkirmish = wasAlreadyConquered;
            if (wasAlreadyWon)
                LastConquestWasRepeatSkirmish = true;

            int met;
            int min;
            int org;
            int sob;
            int dust;
            if (wasAlreadyWon)
            {
                var skirmish = PlanetConquestManager.ComputeRepeatSkirmishRewards(
                    target.Rarity, target.DangerLevel, bonusMetals, bonusMinerals, bonusOrganic);
                met = skirmish.Metals;
                min = skirmish.Minerals;
                org = skirmish.Organic;
                sob = skirmish.Sovereigns;
                dust = skirmish.CrystalDust;
                winMsg = wasAlreadyConquered
                    ? $"Escaramuça vencida em {target.Name} (planeta já conquistado — recompensa reduzida)."
                    : $"Escaramuça vencida em {target.Name} (vitória terrestre já registrada — recompensa reduzida).";
            }
            else
            {
                var canonical = PlanetConquestManager.ComputeBattleRewards(target.Rarity, target.DangerLevel, won: true);
                met = Math.Max(canonical.Metals, bonusMetals);
                min = Math.Max(canonical.Minerals, bonusMinerals);
                org = Math.Max(canonical.Organic, bonusOrganic);
                sob = canonical.Sovereigns;
                dust = canonical.CrystalDust;
            }

            Inventory.Gold += sob;
            CrystalDust += dust;
            ResourceMine.AddResource(PlanetResourceType.Metals, met, Inventory);
            ResourceMine.AddResource(PlanetResourceType.Minerals, min, Inventory);
            ResourceMine.AddResource(PlanetResourceType.OrganicMatter, org, Inventory);
            if (wasAlreadyWon)
            {
                Log($"[CONQUISTA PLANETÁRIA - ESCARAMUÇA] Vitória repetida em {target.Name} (20% cap): +{sob:N0} SOB, +{met} Metais, +{min} Minerais, +{org} Orgânicos, +{dust} Pó de Estrela!");
            }
            else
            {
                Log($"[CONQUISTA PLANETÁRIA] Vitória em {target.Name}! Espólios: +{sob:N0} SOB, +{met} Metais, +{min} Minerais, +{org} Orgânicos, +{dust} Pó de Estrela!");
            }

            var rec = PlanetConquest.GetOrCreateRecord(target);
            if (rec != null && !string.IsNullOrWhiteSpace(rec.DefendingArchonGeneralId))
            {
                string generalId = rec.DefendingArchonGeneralId.Trim();
                if (DefeatedArchonGeneralIds == null)
                    DefeatedArchonGeneralIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (DefeatedArchonGeneralIds.Add(generalId))
                    LastConquestDefeatedNewGeneralId = generalId;
            }
            NotifyConquestDailyProgress(true);

            if (autoFoundBase)
            {
                // Desce para a superfície do planeta e entra imediatamente no Modo Base (QG + Coletores Warcraft).
                // Não sincroniza FoundColony aqui para evitar corrida HTTP 409 antes do ReportBattle do SquadBattleLauncher.
                var startRes = StartPlanetConquestFromMotherShip(target.PlanetId, devOverride: true);
                if (!startRes.Ok)
                {
                    Log($"[CONQUISTA PLANETÁRIA] Não foi possível pousar em {target.Name} para fundar base: {startRes.Message}");
                    OnPlanetConquestStageChanged?.Invoke(target.PlanetId, rec.Stage);
                    NotifyStateChanged();
                    return ActionResult.Success(winMsg);
                }
                if (!rec.IsConquered)
                {
                    CompleteMothershipLandingConquest(rec.LandingTileX, rec.LandingTileZ, target.PlanetId, syncWithBackend: false);
                }
                else
                {
                    ResourceMine?.EnsureStarterHarvestersForBase(target.PlanetId);
                }
            }
            else
            {
                // Isolamento total (Scene_ArchonBase / Scene_Secret_*): não muta ActivePlanet, CurrentMode,
                // IsInsideMotherShip, HeroWorldX/Z, CurrentSaveLocationLabel ou Chapter01.IsActive.
                OnPlanetConquestStageChanged?.Invoke(target.PlanetId, rec.Stage);
                NotifyStateChanged();
            }

            return ActionResult.Success(winMsg);
        }

        public void NotifyConquestDailyProgress(bool victory)
        {
            if (!victory) return;
            if (DailyMissions == null) DailyMissions = new DailyMissionBoardState();
            EnsureDailyBoardUpToDate();
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.WinTacticalBattles, 1);
        }

        private bool CanInventoryAcceptResource(PlanetResourceType type, int amount)
        {
            if (Inventory == null || Inventory.InfiniteBackpack || amount <= 0) return true;
            Inventory.EnsureGridSynchronized();
            string itemId = ResourceMineSystem.GetResourceItemId(type);
            var def = ItemCatalog.Get(itemId);
            if (def == null) return false;

            float addWeight = Math.Max(0f, def.Weight) * amount;
            if (Inventory.CurrentWeight + addWeight > Inventory.MaxWeight + 0.0001f)
                return false;

            int maxStack = Math.Max(1, def.MaxStack);
            int mergeRoom = 0;
            if (Inventory.Stacks != null)
            {
                for (int i = 0; i < Inventory.Stacks.Count; i++)
                {
                    var st = Inventory.Stacks[i];
                    if (st != null && st.ItemId == itemId && st.Quality == ItemQuality.Normal && st.Quantity < maxStack)
                    {
                        mergeRoom += (maxStack - st.Quantity);
                        if (mergeRoom >= amount) return true;
                    }
                }
            }

            int remaining = amount - mergeRoom;
            if (remaining <= 0) return true;
            int stacksNeeded = (remaining + maxStack - 1) / maxStack;
            int stackCount = Inventory.Stacks != null ? Inventory.Stacks.Count : 0;
            if (stackCount + stacksNeeded > Inventory.MaxSlots)
                return false;

            int gw = Math.Max(1, def.GridWidth);
            int gh = Math.Max(1, def.GridHeight);
            return stacksNeeded == 1
                ? Inventory.TryFindOpenCell(gw, gh, out _, out _)
                : Inventory.CurrentWeight + addWeight <= Inventory.MaxWeight + 0.0001f;
        }

        private bool CanInventoryAcceptAnyMiningResource()
        {
            return CanInventoryAcceptResource(PlanetResourceType.Metals, 1)
                || CanInventoryAcceptResource(PlanetResourceType.Minerals, 1)
                || CanInventoryAcceptResource(PlanetResourceType.OrganicMatter, 1);
        }

        /// <summary>
        /// Chamado pelo controlador visual dos bots coletores estilo Warcraft na superfície quando um bot
        /// conclui a viagem jazida -> Mina/Base e deposita a carga real no estoque do jogador!
        /// </summary>
        public int RecordHarvesterDeliveryForActivePlanet(PlanetResourceType type, int baseAmount = 2)
        {
            var planet = ActivePlanet;
            if (planet == null || ResourceMine == null) return 0;
            if (PlanetConquest != null && !PlanetConquest.IsPlanetConquered(planet.PlanetId)) return 0;
            var mine = ResourceMine.GetOrCreateMine(planet.PlanetId);
            int mineLevel = mine != null ? Math.Max(1, mine.MineLevel) : 1;
            int scaled = Math.Max(1, baseAmount + Math.Max(0, mineLevel - 1));
            if (!CanInventoryAcceptResource(type, scaled))
                return 0;

            int deposited = ResourceMine.RecordHarvesterDelivery(planet.PlanetId, type, baseAmount, Inventory);
            if (deposited > 0)
            {
                _activeHarvesterPlanetId = planet.PlanetId;
                _activeHarvesterSuppressionSeconds = 90f;
                _realtimeMiningDeliveredThisDay = true;
                OnStateChanged?.Invoke();
            }
            return deposited;
        }

        public void TickBackgroundColonies(float deltaSeconds)
        {
            if (deltaSeconds <= 0f) return;

            if (_activeHarvesterSuppressionSeconds > 0f)
            {
                _activeHarvesterSuppressionSeconds = Math.Max(0f, _activeHarvesterSuppressionSeconds - deltaSeconds);
                if (_activeHarvesterSuppressionSeconds <= 0f)
                    _activeHarvesterPlanetId = null;
            }

            // 1. Mineração em tempo real apenas em planetas conquistados sem coletores físicos ativos e com espaço na mochila
            if (ResourceMine != null && CanInventoryAcceptAnyMiningResource())
            {
                Func<string, bool> conqueredFilter = pid =>
                {
                    if (PlanetConquest != null && !PlanetConquest.IsPlanetConquered(pid)) return false;
                    if (_activeHarvesterSuppressionSeconds > 0f
                        && !string.IsNullOrEmpty(_activeHarvesterPlanetId)
                        && string.Equals(pid, _activeHarvesterPlanetId, StringComparison.OrdinalIgnoreCase))
                        return false;
                    return true;
                };
                int mined = ResourceMine.TickMining(Galaxy, Inventory, deltaSeconds, out string mineLog, HeroHarvestSpeedMultiplier, conqueredFilter);
                if (mined > 0)
                {
                    _realtimeMiningDeliveredThisDay = true;
                    if (!string.IsNullOrEmpty(mineLog)) Log(mineLog);
                    OnStateChanged?.Invoke();
                }
            }

            // 2. Quartel & Fábrica de Tropas (fila em tempo real)
            var spawnedTroops = BarracksAndFleet.TickTroopProduction(deltaSeconds, PlayerSquad, out var troopLogs);
            if (spawnedTroops.Count > 0)
            {
                foreach (var tl in troopLogs) Log(tl);
                OnStateChanged?.Invoke();
            }

            // 2b. Doca Espacial (fila de construção de Naves em tempo real)
            var builtShips = BarracksAndFleet.TickShipProduction(deltaSeconds, out var shipLogs);
            if (builtShips.Count > 0)
            {
                foreach (var sl in shipLogs) Log(sl);
                OnStateChanged?.Invoke();
            }

            if (BarracksAndFleet.TickResourceShipDispatches(deltaSeconds, ResourceMine, Inventory, out var fleetLogs) > 0)
            {
                foreach (var fl in fleetLogs) Log(fl);
                OnStateChanged?.Invoke();
            }

            // 2c. Hangar de Naves de Combate (fila de construção em tempo real)
            var builtCombatShips = Hangar.TickProduction(deltaSeconds, out var hangarLogs);
            if (builtCombatShips.Count > 0)
            {
                foreach (var hl in hangarLogs) Log(hl);
                OnStateChanged?.Invoke();
            }

            // 2d. Evoluções em tempo real dos módulos da Base (UTC persistente)
            if (Upgrades != null && Upgrades.TickUpgrades(deltaSeconds, Inventory, out var completedBaseModules))
            {
                HandleCompletedBaseModuleUpgrades(completedBaseModules, notifyQuests: true, persist: true);
            }

            // 3b. Produção passiva das colônias conquistadas (Soberanos + Recursos)
            bool terraNovaTickedByColony = false;
            if (PlanetConquest != null)
            {
                Func<string, float> mitigationProvider = pid =>
                {
                    if (BarracksAndFleet == null || string.IsNullOrWhiteSpace(pid)) return 0f;
                    WorldGrid3D colonyGrid = null;
                    if (PlanetGrids != null)
                        PlanetGrids.TryGetValue(pid, out colonyGrid);
                    return BarracksAndFleet.ComputeColonySiegeMitigation(pid, PlayerSquad, colonyGrid);
                };
                if (PlanetConquest.TickColonyProduction(deltaSeconds, Galaxy, mitigationProvider) > 0)
                {
                    OnStateChanged?.Invoke();
                }
                if (PlanetConquest.LastCompletedUpgradePlanetIds != null && PlanetConquest.LastCompletedUpgradePlanetIds.Count > 0)
                {
                    HandleCompletedPlanetColonyUpgrades(new List<string>(PlanetConquest.LastCompletedUpgradePlanetIds), persist: true);
                }
                if (deltaSeconds > 0f)
                {
                    _colonySiegeEvalAccumulator += deltaSeconds;
                    if (_colonySiegeEvalAccumulator >= ColonySiegeEvaluationIntervalSeconds)
                    {
                        _colonySiegeEvalAccumulator = 0f;
                        EvaluatePeriodicColonySieges();
                    }
                }
                terraNovaTickedByColony = PlanetConquest.LastTickCoveredTerraNovaColony;
            }

            // 3c. Renda passiva legada de Terra Nova (apenas quando TickColonyProduction não cobriu o mesmo tick)
            if (PlanetConquest != null && !terraNovaTickedByColony && PlanetConquest.TickTerraNovaPassiveIncome(deltaSeconds, out int tnMin, out int tnOrg))
            {
                if (tnMin > 0) ResourceMine.AddResource(PlanetResourceType.Minerals, tnMin, Inventory);
                if (tnOrg > 0) ResourceMine.AddResource(PlanetResourceType.OrganicMatter, tnOrg, Inventory);
                OnStateChanged?.Invoke();
            }
        }

        private void EnsureHeadquartersAtLanding(int tileX, int tileZ)
        {
            EnsureHeadquartersAtLandingForPlanet(ActivePlanet, tileX, tileZ);
        }

        private TileCoord EnsureHeadquartersAtLandingForPlanet(PlanetNode planet, int tileX, int tileZ)
        {
            var grid = planet != null ? GetOrCreateGrid(planet) : ActiveGrid;
            if (grid == null) return new TileCoord(tileX, tileZ);
            var fp = BaseFootprintGrid.FromWorldGrid(grid, BaseBuildZone.Expanded);
            if (fp.HasHeadquarters)
            {
                for (int i = 0; i < fp.Buildings.Count; i++)
                {
                    var b = fp.Buildings[i];
                    if (string.Equals(b.BuildingId, BaseBuildingCatalog.HeadquartersId, StringComparison.OrdinalIgnoreCase))
                        return new TileCoord(b.OriginX, b.OriginZ);
                }
                return new TileCoord(tileX, tileZ);
            }
            if (!BaseBuildingCatalog.TryGet(BaseBuildingCatalog.HeadquartersId, out var hq))
                return new TileCoord(tileX, tileZ);
            if (BasePlacementRules.TryFindHeadquartersOrigin(fp, tileX, tileZ, out var origin))
            {
                grid.PlaceStructure(hq.Id, origin.X, origin.Z, hq.Width, hq.Depth, true);
                return origin;
            }
            return new TileCoord(tileX, tileZ);
        }

        // =========================================================================
        // MODO CONSTRUÇÃO DA BASE (estilo StarCraft): palete -> fantasma -> confirmar
        // =========================================================================

        /// <summary>Grade de ocupação da base do planeta ativo (zona expandida [-24..24] lida do WorldGrid3D salvo).</summary>
        public BaseFootprintGrid GetActiveBaseFootprint()
        {
            return BaseFootprintGrid.FromWorldGrid(ActiveGrid, BaseBuildZone.Expanded);
        }

        public bool CanAffordBaseBuilding(BaseBuildingDefinition def)
        {
            if (def == null) return false;
            var c = def.Cost;
            return PlanetConquestManager.CanAfford(Inventory, ResourceMine, c.Sovereigns, c.Metals, c.Minerals, 0);
        }

        public BasePlacementEvaluation EvaluateBaseBuildingPlacement(string buildingId, int originX, int originZ, int rotationQuarterTurns, BaseFootprintGrid footprint = null)
        {
            BaseBuildingCatalog.TryGet(buildingId, out var def);
            var fp = footprint ?? GetActiveBaseFootprint();
            return BasePlacementRules.Evaluate(def, originX, originZ, rotationQuarterTurns, fp, IsActivePlanetConquered, CanAffordBaseBuilding(def));
        }

        /// <summary>Confirma a construção: valida, paga pela economia da colônia e grava o prédio na grade (vai no save).</summary>
        public ActionResult PlaceBaseBuilding(string buildingId, int originX, int originZ, int rotationQuarterTurns)
        {
            if (!BaseBuildingCatalog.TryGet(buildingId, out var def) || def.IsHeadquarters)
                return ActionResult.Fail("Este prédio não pode ser construído pelo Modo Construção.");

            var ev = EvaluateBaseBuildingPlacement(buildingId, originX, originZ, rotationQuarterTurns);
            if (!ev.IsValid)
                return ActionResult.Fail(ev.Message);

            var c = def.Cost;
            PlanetConquestManager.Spend(Inventory, ResourceMine, c.Sovereigns, c.Metals, c.Minerals, 0);
            if (!ActiveGrid.PlaceStructure(def.Id, ev.OriginX, ev.OriginZ, ev.Width, ev.Depth, true, def.CanPlaceOnWater, ev.RotationQuarterTurns))
            {
                // Nunca deveria acontecer (já validado); devolve o custo para não punir o jogador.
                Inventory.Gold += c.Sovereigns;
                ResourceMine.AddResource(PlanetResourceType.Metals, c.Metals, Inventory);
                ResourceMine.AddResource(PlanetResourceType.Minerals, c.Minerals, Inventory);
                return ActionResult.Fail("Não foi possível erguer o prédio nesta posição.");
            }

            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CollectBaseProduction, 1);
            string msg = $"{def.NamePt} construído! (-{BaseBuildingCatalog.FormatCost(c)})";
            Log("[Base] " + msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        /// <summary>Avalia realocar/girar um prédio já erguido na base ativa (ignora sua própria pegada antiga).</summary>
        public BasePlacementEvaluation EvaluateBaseBuildingMove(string buildingId, int newOriginX, int newOriginZ, int newRotationQuarterTurns, BaseFootprintGrid footprint = null)
        {
            BaseBuildingCatalog.TryGet(buildingId, out var def);
            var fp = footprint ?? GetActiveBaseFootprint();
            return BasePlacementRules.EvaluateMove(def, newOriginX, newOriginZ, newRotationQuarterTurns, fp, IsActivePlanetConquered);
        }

        /// <summary>Avalia realocar/girar uma instância específica (BuildingId + origem X/Z) na base ativa sem ocultar instâncias irmãs.</summary>
        public BasePlacementEvaluation EvaluateBaseBuildingMove(string buildingId, int newOriginX, int newOriginZ, int newRotationQuarterTurns, BaseFootprintGrid footprint, int sourceOriginX, int sourceOriginZ)
        {
            BaseBuildingCatalog.TryGet(buildingId, out var def);
            var fp = footprint ?? GetActiveBaseFootprint();
            return BasePlacementRules.EvaluateMove(def, newOriginX, newOriginZ, newRotationQuarterTurns, fp, IsActivePlanetConquered, sourceOriginX, sourceOriginZ);
        }

        /// <summary>Realoca/gira gratuitamente um prédio já erguido na base ativa (com rollback seguro em caso de falha).</summary>
        public ActionResult MoveBaseBuilding(string buildingId, int newOriginX, int newOriginZ, int newRotationQuarterTurns)
        {
            return MoveBaseBuildingInternal(buildingId, newOriginX, newOriginZ, newRotationQuarterTurns, hasSourceOrigin: false, 0, 0);
        }

        /// <summary>Realoca/gira gratuitamente uma instância específica (BuildingId + origem X/Z) na base ativa (com rollback seguro em caso de falha).</summary>
        public ActionResult MoveBaseBuilding(string buildingId, int newOriginX, int newOriginZ, int newRotationQuarterTurns, int sourceOriginX, int sourceOriginZ)
        {
            return MoveBaseBuildingInternal(buildingId, newOriginX, newOriginZ, newRotationQuarterTurns, hasSourceOrigin: true, sourceOriginX, sourceOriginZ);
        }

        private ActionResult MoveBaseBuildingInternal(string buildingId, int newOriginX, int newOriginZ, int newRotationQuarterTurns, bool hasSourceOrigin, int sourceOriginX, int sourceOriginZ)
        {
            if (!IsActivePlanetConquered)
                return ActionResult.Fail("Pouse a Nave-Mãe e funde a colônia antes de reorganizar a base.");

            var fp = GetActiveBaseFootprint();
            PlacedBaseBuilding existing;
            string err;
            bool canMove = hasSourceOrigin
                ? BasePlacementRules.CanDemolish(fp, buildingId, sourceOriginX, sourceOriginZ, out existing, out err)
                : BasePlacementRules.CanDemolish(fp, buildingId, out existing, out err);
            if (!canMove)
                return ActionResult.Fail(err);

            var ev = hasSourceOrigin
                ? EvaluateBaseBuildingMove(buildingId, newOriginX, newOriginZ, newRotationQuarterTurns, fp, sourceOriginX, sourceOriginZ)
                : EvaluateBaseBuildingMove(buildingId, newOriginX, newOriginZ, newRotationQuarterTurns, fp);
            if (!ev.IsValid)
                return ActionResult.Fail(ev.Message);

            BaseBuildingCatalog.TryGet(existing.BuildingId, out var def);
            bool allowWater = def != null && def.CanPlaceOnWater;

            if (!ActiveGrid.RemoveStructure(existing.OriginX, existing.OriginZ))
                return ActionResult.Fail("Não foi possível levantar a estrutura atual.");

            if (!ActiveGrid.PlaceStructure(existing.BuildingId, ev.OriginX, ev.OriginZ, ev.Width, ev.Depth, true, allowWater, ev.RotationQuarterTurns))
            {
                // Rollback garantido para a posição anterior
                ActiveGrid.PlaceStructure(existing.BuildingId, existing.OriginX, existing.OriginZ, existing.Width, existing.Depth, true, allowWater, existing.RotationQuarterTurns);
                return ActionResult.Fail("Não foi possível realocar o prédio nesta posição.");
            }

            string name = def != null ? def.NamePt : existing.BuildingId;
            string msg = $"{name} realocado para ({ev.OriginX}, {ev.OriginZ}) · {ev.RotationQuarterTurns * 90}°.";
            Log("[Base] " + msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        /// <summary>Demole um prédio da base (exceto QG), libera os tiles na grade e devolve 50% do custo.</summary>
        public ActionResult DemolishBaseBuilding(string buildingId)
        {
            return DemolishBaseBuildingInternal(buildingId, hasOrigin: false, 0, 0);
        }

        /// <summary>Demole uma instância específica (BuildingId + origem X/Z) da base (exceto QG), libera os tiles na grade e devolve 50% do custo.</summary>
        public ActionResult DemolishBaseBuilding(string buildingId, int originX, int originZ)
        {
            return DemolishBaseBuildingInternal(buildingId, hasOrigin: true, originX, originZ);
        }

        private ActionResult DemolishBaseBuildingInternal(string buildingId, bool hasOrigin, int originX, int originZ)
        {
            if (!IsActivePlanetConquered)
                return ActionResult.Fail("Nenhuma colônia ativa neste planeta.");

            var fp = GetActiveBaseFootprint();
            PlacedBaseBuilding existing;
            string err;
            bool canDemolish = hasOrigin
                ? BasePlacementRules.CanDemolish(fp, buildingId, originX, originZ, out existing, out err)
                : BasePlacementRules.CanDemolish(fp, buildingId, out existing, out err);
            if (!canDemolish)
                return ActionResult.Fail(err);

            if (!ActiveGrid.RemoveStructure(existing.OriginX, existing.OriginZ))
                return ActionResult.Fail("Não foi possível remover a estrutura da grade.");

            BaseBuildingCatalog.TryGet(existing.BuildingId, out var def);
            var refund = BasePlacementRules.ComputeDemolishRefund(def);
            if (refund.Sovereigns > 0) Inventory.Gold += refund.Sovereigns;
            if (refund.Metals > 0) ResourceMine.AddResource(PlanetResourceType.Metals, refund.Metals, Inventory);
            if (refund.Minerals > 0) ResourceMine.AddResource(PlanetResourceType.Minerals, refund.Minerals, Inventory);

            string name = def != null ? def.NamePt : existing.BuildingId;
            string msg = $"{name} demolido! Reembolso (50%): +{BaseBuildingCatalog.FormatCost(refund)}";
            Log("[Base] " + msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        /// <summary>
        /// Coleta os tributos passivos acumulados (Soberanos + Recursos) de uma colônia específica ou de todas.
        /// </summary>
        public ActionResult CollectColonyTributes(string planetIdOrNull = null)
        {
            if (PlanetConquest == null)
                return ActionResult.Fail("Nenhum tributo colonial acumulado para coletar no momento.");

            var snapshots = new List<(string planetId, int sov, int met, int min, int org)>();
            if (PlanetConquest.Records != null)
            {
                for (int i = 0; i < PlanetConquest.Records.Count; i++)
                {
                    var rec = PlanetConquest.Records[i];
                    if (rec == null || !rec.IsConquered || !rec.HasPendingTribute) continue;
                    if (!string.IsNullOrWhiteSpace(planetIdOrNull) &&
                        !string.Equals(rec.PlanetId, planetIdOrNull, StringComparison.OrdinalIgnoreCase))
                        continue;
                    snapshots.Add((rec.PlanetId, rec.AccumulatedSovereigns, rec.AccumulatedMetals, rec.AccumulatedMinerals, rec.AccumulatedOrganic));
                }
            }

            if (!PlanetConquest.CollectTributes(planetIdOrNull, out var collected) || !collected.HasAny)
                return ActionResult.Fail("Nenhum tributo colonial acumulado para coletar no momento.");

            int addedSov = Math.Max(0, collected.Sovereigns);
            int addedMet = Math.Max(0, collected.Metals);
            int addedMin = Math.Max(0, collected.Minerals);
            int addedOrg = Math.Max(0, collected.Organic);
            if (Inventory != null) Inventory.Gold += addedSov;
            if (ResourceMine != null)
            {
                if (addedMet > 0) ResourceMine.AddResource(PlanetResourceType.Metals, addedMet, Inventory);
                if (addedMin > 0) ResourceMine.AddResource(PlanetResourceType.Minerals, addedMin, Inventory);
                if (addedOrg > 0) ResourceMine.AddResource(PlanetResourceType.OrganicMatter, addedOrg, Inventory);
            }

            string msg = $"Tributos coletados ({collected.PlanetsCollected} colônia(s)): +{collected.Sovereigns:N0} SOB, +{collected.Metals} Metais, +{collected.Minerals} Minerais, +{collected.Organic} Orgânicos!";
            Log(msg);
            int epoch = _campaignEpoch;
            TrySyncCollectTributesWithBackend(planetIdOrNull, res =>
            {
                if (_disposed || epoch != _campaignEpoch || res == null) return;
                if (res.Ok) return;

                bool definitiveRejection = res.Status >= 400 && res.Status < 500 && res.Status != 401 && res.Status != 408 && res.Status != 429;
                if (!definitiveRejection) return;

                if (Inventory != null && addedSov > 0)
                    Inventory.Gold = Math.Max(0, Inventory.Gold - addedSov);
                if (ResourceMine != null)
                {
                    if (addedMet > 0) ResourceMine.ConsumeResource(PlanetResourceType.Metals, Math.Min(ResourceMine.Metals, addedMet), Inventory);
                    if (addedMin > 0) ResourceMine.ConsumeResource(PlanetResourceType.Minerals, Math.Min(ResourceMine.Minerals, addedMin), Inventory);
                    if (addedOrg > 0) ResourceMine.ConsumeResource(PlanetResourceType.OrganicMatter, Math.Min(ResourceMine.OrganicMatter, addedOrg), Inventory);
                }

                if (res.Body?.state != null)
                {
                    ApplyConquestServerStateDto(res.Body.state);
                }
                else if (PlanetConquest != null)
                {
                    for (int i = 0; i < snapshots.Count; i++)
                    {
                        var snap = snapshots[i];
                        var rec = PlanetConquest.GetRecord(snap.planetId);
                        if (rec == null) continue;
                        rec.AccumulatedSovereigns += snap.sov;
                        rec.AccumulatedMetals += snap.met;
                        rec.AccumulatedMinerals += snap.min;
                        rec.AccumulatedOrganic += snap.org;
                    }
                }

                string err = res.Body?.error ?? res.Body?.code ?? $"HTTP {res.Status}";
                Log($"[PlanetConquest] Coleta de tributos revertida após recusa do servidor ({err}).");
                OnStateChanged?.Invoke();
            });
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        private void PersistUpgradeTimerChange()
        {
            if (_disposed) return;
            if (!UnityEngine.Application.isPlaying && _saveRepository == null) return;
            try
            {
                SaveActiveCampaignDirect();
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[UpgradeTimer] Falha ao persistir estado do timer: " + ex.Message);
            }
        }

        private void HandleCompletedPlanetColonyUpgrades(List<string> completedPlanetIds, bool persist)
        {
            if (completedPlanetIds == null || completedPlanetIds.Count == 0) return;
            for (int i = 0; i < completedPlanetIds.Count; i++)
            {
                string pid = completedPlanetIds[i];
                if (string.IsNullOrWhiteSpace(pid)) continue;
                var rec = PlanetConquest != null ? PlanetConquest.GetRecord(pid) : null;
                int newLv = rec != null ? rec.ColonyLevel : 1;
                var planet = Galaxy != null ? Galaxy.GetPlanetOrSecret(pid) : null;
                string pName = planet != null ? planet.Name : pid;
                Log($"Evolução da colônia {pName} concluída (Nível {newLv})!");
                OnPlanetColonyUpgradeCompleted?.Invoke(pid, newLv);
            }
            if (persist)
                PersistUpgradeTimerChange();
            OnStateChanged?.Invoke();
        }

        private void HandleCompletedBaseModuleUpgrades(List<BaseModuleType> completedModules, bool notifyQuests, bool persist)
        {
            if (completedModules == null || completedModules.Count == 0 || Upgrades == null) return;
            bool siloCompleted = false;
            for (int i = 0; i < completedModules.Count; i++)
            {
                if (completedModules[i] == BaseModuleType.Silo)
                {
                    siloCompleted = true;
                    break;
                }
            }
            if (siloCompleted)
                RecalculateInventoryMaxWeight();
            BarracksAndFleet?.SyncStructureLevels(Upgrades);
            for (int i = 0; i < completedModules.Count; i++)
            {
                var mod = completedModules[i];
                int newLv = Upgrades.GetLevel(mod);
                string modName = BaseUpgradeManager.GetModuleDisplayName(mod, LocalizationCatalog.ActiveLanguage);
                if (notifyQuests)
                {
                    SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.UpgradeBase, 1);
                    DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CollectBaseProduction, 1);
                }
                Log($"{modName} concluído (Nível {newLv})!");
                OnBaseModuleUpgradeCompleted?.Invoke(mod, newLv);
            }
            if (persist)
                PersistUpgradeTimerChange();
            OnStateChanged?.Invoke();
        }

        public ActionResult UpgradePlanetColony(string planetId)
        {
            if (PlanetConquest == null)
                return ActionResult.Fail("Sistema de conquista indisponível.");
            if (Inventory == null || ResourceMine == null)
                return ActionResult.Fail("Sistemas de inventário/recursos indisponíveis.");

            // Snapshot pré-débito para o servidor validar affordance e permitir rollback/refresh em rejeição HTTP 4xx (ex.: 409 upgrade_in_progress).
            var rec = PlanetConquest.GetRecord(planetId);
            int prevColonyLevel = rec != null ? rec.ColonyLevel : 1;
            int prevUpgradingTarget = rec != null ? rec.UpgradingTargetLevel : 0;
            string prevStartedAtIso = rec != null ? (rec.UpgradeStartedAtIso ?? "") : "";
            string prevCompletesAtIso = rec != null ? (rec.UpgradeCompletesAtIso ?? "") : "";
            float prevTotalSeconds = rec != null ? rec.UpgradeTotalSeconds : 0f;
            float prevRemainingSeconds = rec != null ? rec.UpgradeRemainingSeconds : 0f;
            int goldBefore = Inventory.Gold;
            int metalsBefore = ResourceMine.Metals;
            int mineralsBefore = ResourceMine.Minerals;
            int organicBefore = ResourceMine.OrganicMatter;
            var preSpendWallet = new ConquestWalletDto
            {
                sovereigns = Math.Max(0, goldBefore),
                metals = Math.Max(0, metalsBefore),
                minerals = Math.Max(0, mineralsBefore),
                organic = Math.Max(0, organicBefore)
            };

            if (!PlanetConquest.TryStartColonyUpgrade(
                planetId,
                goldBefore,
                metalsBefore,
                mineralsBefore,
                organicBefore,
                DateTime.UtcNow,
                out float remainingGold,
                out int remainingMetals,
                out int remainingMinerals,
                out int remainingOrganic,
                out float durationSeconds,
                out string errMsg))
            {
                var afterFailRec = PlanetConquest.GetRecord(planetId);
                if (afterFailRec != null && afterFailRec.ColonyLevel > prevColonyLevel)
                    HandleCompletedPlanetColonyUpgrades(new List<string> { planetId }, persist: true);
                return ActionResult.Fail(errMsg ?? "Não foi possível iniciar a evolução da colônia.");
            }

            var startedRec = PlanetConquest.GetRecord(planetId);
            int settledLevelBeforeSpend = startedRec != null ? startedRec.ColonyLevel : prevColonyLevel;
            if (settledLevelBeforeSpend > prevColonyLevel)
            {
                HandleCompletedPlanetColonyUpgrades(new List<string> { planetId }, persist: false);
            }

            int spentGold = Math.Max(0, goldBefore - (int)Math.Round(remainingGold));
            int spentMetals = Math.Max(0, metalsBefore - remainingMetals);
            int spentMinerals = Math.Max(0, mineralsBefore - remainingMinerals);
            int spentOrganic = Math.Max(0, organicBefore - remainingOrganic);
            PlanetConquestManager.Spend(Inventory, ResourceMine, spentGold, spentMetals, spentMinerals, spentOrganic);

            int targetLevel = startedRec != null ? startedRec.UpgradingTargetLevel : settledLevelBeforeSpend + 1;
            string msg = $"Evolução da colônia para Nível {targetLevel} iniciada ({durationSeconds:0}s).";
            Log(msg);
            PersistUpgradeTimerChange();

            int epoch = _campaignEpoch;
            TrySyncUpgradeColonyWithTimersWithBackend(planetId, preSpendWallet, res =>
            {
                if (_disposed || epoch != _campaignEpoch || res == null) return;
                if (res.Ok && res.Body != null)
                {
                    if (res.Body.state == null && res.Body.record == null)
                    {
                        var currentRec = PlanetConquest != null ? PlanetConquest.GetRecord(planetId) : null;
                        bool updatedFallback = false;
                        if (currentRec != null && res.Body.upgrading && res.Body.upgradingTargetLevel > currentRec.ColonyLevel)
                        {
                            currentRec.UpgradingTargetLevel = res.Body.upgradingTargetLevel;
                            currentRec.UpgradeStartedAtIso = res.Body.upgradeStartedAtIso ?? "";
                            currentRec.UpgradeCompletesAtIso = res.Body.upgradeCompletesAtIso ?? "";
                            float total = res.Body.upgradeDurationSeconds > 0f
                                ? res.Body.upgradeDurationSeconds
                                : PlanetConquestManager.GetColonyUpgradeDurationSeconds(res.Body.upgradingTargetLevel);
                            currentRec.UpgradeTotalSeconds = total;
                            if (DateTime.TryParse(
                                    currentRec.UpgradeCompletesAtIso,
                                    System.Globalization.CultureInfo.InvariantCulture,
                                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal,
                                    out var completesUtc))
                            {
                                double rem = (completesUtc - DateTime.UtcNow).TotalSeconds;
                                currentRec.UpgradeRemainingSeconds = rem <= 0d ? 0f : (float)Math.Min(total, rem);
                            }
                            else
                            {
                                currentRec.UpgradeRemainingSeconds = total;
                            }
                            updatedFallback = true;
                        }
                        if (updatedFallback)
                        {
                            PersistUpgradeTimerChange();
                            OnStateChanged?.Invoke();
                        }
                    }
                    else
                    {
                        PersistUpgradeTimerChange();
                    }
                    return;
                }

                // Rejeição definitiva do servidor (4xx exceto timeout/auth/rate-limit, incluindo 409 upgrade_in_progress):
                // reembolsa o custo otimista e sincroniza o timer/nível autoritativo do servidor.
                bool definitiveRejection = res.Status >= 400 && res.Status < 500 && res.Status != 401 && res.Status != 408 && res.Status != 429;
                if (!definitiveRejection) return;

                if (Inventory != null && spentGold > 0) Inventory.Gold += spentGold;
                if (ResourceMine != null)
                {
                    if (spentMetals > 0) ResourceMine.AddResource(PlanetResourceType.Metals, spentMetals, Inventory);
                    if (spentMinerals > 0) ResourceMine.AddResource(PlanetResourceType.Minerals, spentMinerals, Inventory);
                    if (spentOrganic > 0) ResourceMine.AddResource(PlanetResourceType.OrganicMatter, spentOrganic, Inventory);
                }

                var rollbackRec = PlanetConquest != null ? PlanetConquest.GetRecord(planetId) : null;
                if (res.Body?.state != null)
                {
                    ApplyConquestTimerStateDto(res.Body.state);
                }
                else if (res.Body?.record != null)
                {
                    ApplyConquestTimerRecordDto(res.Body.record);
                }
                else if (rollbackRec != null)
                {
                    rollbackRec.ColonyLevel = settledLevelBeforeSpend;
                    rollbackRec.UpgradingTargetLevel = prevUpgradingTarget;
                    rollbackRec.UpgradeStartedAtIso = prevStartedAtIso;
                    rollbackRec.UpgradeCompletesAtIso = prevCompletesAtIso;
                    rollbackRec.UpgradeTotalSeconds = prevTotalSeconds;
                    rollbackRec.UpgradeRemainingSeconds = prevRemainingSeconds;
                }

                string err = res.Body?.error ?? res.Body?.code ?? $"HTTP {res.Status}";
                if (string.Equals(res.Body?.code, "upgrade_in_progress", StringComparison.OrdinalIgnoreCase))
                    Log($"[PlanetConquest] Upgrade já em andamento no servidor; estado sincronizado ({err}).");
                else
                    Log($"[PlanetConquest] Início de upgrade da colônia revertido após recusa do servidor ({err}).");
                PersistUpgradeTimerChange();
                OnStateChanged?.Invoke();
            });
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public bool CancelPlanetColonyUpgrade(string planetId, out string message)
        {
            if (PlanetConquest == null)
            {
                message = "Sistema de conquista indisponível.";
                return false;
            }

            var rec = PlanetConquest.GetRecord(planetId);
            int prevColonyLevel = rec != null ? rec.ColonyLevel : 1;
            int prevTargetLevel = rec != null ? rec.UpgradingTargetLevel : 0;
            string prevStartedAtIso = rec != null ? (rec.UpgradeStartedAtIso ?? "") : "";
            string prevCompletesAtIso = rec != null ? (rec.UpgradeCompletesAtIso ?? "") : "";
            float prevTotalSeconds = rec != null ? rec.UpgradeTotalSeconds : 0f;
            float prevRemainingSeconds = rec != null ? rec.UpgradeRemainingSeconds : 0f;

            if (!PlanetConquest.TryCancelColonyUpgrade(
                planetId,
                out int canceledTargetLevel,
                out int refundSovereigns,
                out int refundMetals,
                out int refundMinerals,
                out int refundOrganic))
            {
                message = "Nenhuma evolução de colônia em andamento para cancelar.";
                return false;
            }

            if (Inventory != null && refundSovereigns > 0)
                Inventory.Gold += refundSovereigns;
            if (ResourceMine != null)
            {
                if (refundMetals > 0) ResourceMine.AddResource(PlanetResourceType.Metals, refundMetals, Inventory);
                if (refundMinerals > 0) ResourceMine.AddResource(PlanetResourceType.Minerals, refundMinerals, Inventory);
                if (refundOrganic > 0) ResourceMine.AddResource(PlanetResourceType.OrganicMatter, refundOrganic, Inventory);
            }

            message = refundOrganic > 0
                ? $"Evolução para Nível {canceledTargetLevel} cancelada. Reembolso (75%): +{refundSovereigns:N0} SOB, +{refundMetals} Metais, +{refundMinerals} Minerais, +{refundOrganic} Orgânicos."
                : $"Evolução para Nível {canceledTargetLevel} cancelada. Reembolso (75%): +{refundSovereigns:N0} SOB, +{refundMetals} Metais, +{refundMinerals} Minerais.";
            Log(message);
            PersistUpgradeTimerChange();

            int epoch = _campaignEpoch;
            TrySyncCancelColonyUpgradeWithBackend(planetId, res =>
            {
                if (_disposed || epoch != _campaignEpoch || res == null) return;
                if (res.Ok)
                {
                    PersistUpgradeTimerChange();
                    OnStateChanged?.Invoke();
                    return;
                }

                bool definitiveRejection = res.Status >= 400 && res.Status < 500 && res.Status != 401 && res.Status != 408 && res.Status != 429;
                if (!definitiveRejection) return;

                if (Inventory != null && refundSovereigns > 0)
                    Inventory.Gold = Math.Max(0, Inventory.Gold - refundSovereigns);
                if (ResourceMine != null)
                {
                    if (refundMetals > 0) ResourceMine.ConsumeResource(PlanetResourceType.Metals, Math.Min(ResourceMine.Metals, refundMetals), Inventory);
                    if (refundMinerals > 0) ResourceMine.ConsumeResource(PlanetResourceType.Minerals, Math.Min(ResourceMine.Minerals, refundMinerals), Inventory);
                    if (refundOrganic > 0) ResourceMine.ConsumeResource(PlanetResourceType.OrganicMatter, Math.Min(ResourceMine.OrganicMatter, refundOrganic), Inventory);
                }

                var rollbackRec = PlanetConquest != null ? PlanetConquest.GetRecord(planetId) : null;
                if (res.Body?.state != null)
                {
                    ApplyConquestTimerStateDto(res.Body.state);
                }
                else if (res.Body?.record != null)
                {
                    ApplyConquestTimerRecordDto(res.Body.record);
                }
                else if (rollbackRec != null)
                {
                    rollbackRec.ColonyLevel = prevColonyLevel;
                    rollbackRec.UpgradingTargetLevel = prevTargetLevel;
                    rollbackRec.UpgradeStartedAtIso = prevStartedAtIso;
                    rollbackRec.UpgradeCompletesAtIso = prevCompletesAtIso;
                    rollbackRec.UpgradeTotalSeconds = prevTotalSeconds;
                    rollbackRec.UpgradeRemainingSeconds = prevRemainingSeconds;
                }

                string err = res.Body?.error ?? res.Body?.code ?? $"HTTP {res.Status}";
                Log($"[PlanetConquest] Cancelamento de upgrade revertido após recusa do servidor ({err}).");
                PersistUpgradeTimerChange();
                OnStateChanged?.Invoke();
            });

            OnStateChanged?.Invoke();
            return true;
        }

        private string ResolveEffectiveConquestAccountId()
        {
            try
            {
                var backend = VpsAccountBackend.ActiveBackend;
                if (backend != null && backend.IsOnline && !string.IsNullOrWhiteSpace(backend.ActiveRemoteAccountId))
                    return backend.ActiveRemoteAccountId.Trim();
            }
            catch
            {
                // Fallback para ActiveAccountId local caso o backend VPS esteja indisponível.
            }
            return string.IsNullOrWhiteSpace(ActiveAccountId) ? string.Empty : ActiveAccountId.Trim();
        }

        private void ClearLocalConquestPendingQueue(string extraAccountId = null)
        {
            _planetConquestApi?.ClearPendingOps();
            string activeAcc = !string.IsNullOrWhiteSpace(ActiveAccountId) ? ActiveAccountId.Trim() : null;
            string remoteAcc = null;
            try
            {
                var backend = VpsAccountBackend.ActiveBackend;
                if (backend != null && !string.IsNullOrWhiteSpace(backend.ActiveRemoteAccountId))
                    remoteAcc = backend.ActiveRemoteAccountId.Trim();
            }
            catch
            {
                // Mantém a limpeza das filas local e extraAccountId mesmo se a leitura do ID remoto falhar.
            }

            if (!string.IsNullOrEmpty(activeAcc))
                PlanetConquestApiClient.ClearPendingOpsFromPlayerPrefs(activeAcc);
            if (!string.IsNullOrEmpty(remoteAcc) && !string.Equals(remoteAcc, activeAcc, StringComparison.OrdinalIgnoreCase))
                PlanetConquestApiClient.ClearPendingOpsFromPlayerPrefs(remoteAcc);
            if (!string.IsNullOrWhiteSpace(extraAccountId))
            {
                string cleanExtra = extraAccountId.Trim();
                if (!string.Equals(cleanExtra, activeAcc, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(cleanExtra, remoteAcc, StringComparison.OrdinalIgnoreCase))
                    PlanetConquestApiClient.ClearPendingOpsFromPlayerPrefs(cleanExtra);
            }
        }

        /// <summary>
        /// Limpa a fila offline de conquista em memória ao trocar de conta, mantendo o PlayerPrefs
        /// particionado por <c>accountId</c> para que operações offline da conta retomada sejam
        /// sincronizadas por <see cref="FlushPendingConquestOpsAndRefresh"/>.
        /// (Limpeza de PlayerPrefs permanece em reset de campanha e exclusão de conta.)
        /// </summary>
        public void ResetConquestPendingQueueForAccountSwitch(string previousAccountId, string newAccountId)
        {
            _planetConquestApi?.ClearPendingOps();
        }

        /// <summary>
        /// Carrega/mescla a fila offline do PlayerPrefs, reenvia operações pendentes ao servidor,
        /// aplica o estado autoritativo retornado e atualiza o snapshot local via GET /api/conquest/state.
        /// </summary>
        public void FlushPendingConquestOpsAndRefresh(Action<bool> onDone = null)
        {
            if (_disposed)
            {
                onDone?.Invoke(false);
                return;
            }
            if (!TryResolveConquestBackend(out var client, out string token, out string accountId))
            {
                onDone?.Invoke(false);
                return;
            }

            int epoch = _campaignEpoch;
            try
            {
                client.LoadAndMergePendingOpsFromPlayerPrefs(accountId);
                client.FlushPendingOps(
                    token,
                    accountId,
                    maxItems: 10,
                    nowUtcMs: null,
                    blocking: false,
                    onDone: _ =>
                    {
                        if (_disposed || epoch != _campaignEpoch)
                        {
                            onDone?.Invoke(false);
                            return;
                        }
                        if (TryResolveConquestTimerBackend(out PlanetConquestApiClient unusedClient, out var timerApi, out string refreshToken, out string refreshAccountId))
                        {
                            timerApi.GetStateWithTimers(refreshAccountId, refreshToken, blocking: false, stateRes =>
                            {
                                if (_disposed || epoch != _campaignEpoch)
                                {
                                    onDone?.Invoke(false);
                                    return;
                                }
                                if (stateRes != null && stateRes.Ok && stateRes.Body != null && stateRes.Body.state != null)
                                {
                                    ApplyConquestTimerStateDto(stateRes.Body.state);
                                    OnStateChanged?.Invoke();
                                    onDone?.Invoke(true);
                                    return;
                                }
                                onDone?.Invoke(false);
                            });
                            return;
                        }
                        client.GetState(accountId, token, blocking: false, stateRes =>
                        {
                            if (_disposed || epoch != _campaignEpoch)
                            {
                                onDone?.Invoke(false);
                                return;
                            }
                            if (stateRes != null && stateRes.Ok && stateRes.Body != null && stateRes.Body.state != null)
                            {
                                ApplyConquestServerStateDto(stateRes.Body.state);
                                OnStateChanged?.Invoke();
                                onDone?.Invoke(true);
                                return;
                            }
                            onDone?.Invoke(false);
                        });
                    },
                    onStateSynced: stateRes =>
                    {
                        if (_disposed || epoch != _campaignEpoch) return;
                        if (stateRes != null && stateRes.state != null)
                        {
                            if (ApplyConquestServerStateDto(stateRes.state) > 0)
                                OnStateChanged?.Invoke();
                        }
                    });
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[PlanetConquest] FlushPendingConquestOpsAndRefresh falhou: " + ex.Message);
                onDone?.Invoke(false);
            }
        }

        private int ApplyConquestTimerStateDto(ConquestTimerStateDto dto)
        {
            if (dto == null || PlanetConquest == null) return 0;
            return PlanetConquest.ApplyServerState(dto.ToSnapshot(), Galaxy);
        }

        private bool ApplyConquestTimerRecordDto(ConquestTimerRecordDto dto)
        {
            if (dto == null || PlanetConquest == null) return false;
            return PlanetConquest.ApplyServerRecord(dto.ToSnapshot(), Galaxy);
        }

        private int ApplyConquestServerStateDto(ConquestStateDto dto)
        {
            if (dto == null || PlanetConquest == null) return 0;
            return PlanetConquest.ApplyServerState(dto.ToSnapshot(), Galaxy);
        }

        /// <summary>
        /// Avalia periodicamente cercos coloniais em colônias conquistadas elegíveis (cooldown de 30 min, sem spam).
        /// Dispara <see cref="OnStateChanged"/> apenas quando um novo cerco inicia ou um cerco expira.
        /// </summary>
        public int EvaluatePeriodicColonySieges(double nowUnixSeconds = 0)
        {
            if (_disposed || PlanetConquest == null || PlanetConquest.Records == null) return 0;

            DateTime nowUtc;
            if (nowUnixSeconds > 0 && !double.IsNaN(nowUnixSeconds) && !double.IsInfinity(nowUnixSeconds))
            {
                long maxSec = DateTimeOffset.MaxValue.ToUnixTimeSeconds();
                long clamped = (long)Math.Min(maxSec, Math.Max(0d, Math.Floor(nowUnixSeconds)));
                nowUtc = DateTimeOffset.FromUnixTimeSeconds(clamped).UtcDateTime;
            }
            else
            {
                nowUtc = DateTime.UtcNow;
            }

            var expired = PlanetConquest.ClearExpiredSieges(nowUtc);
            int newlyTriggered = 0;

            for (int i = 0; i < PlanetConquest.Records.Count; i++)
            {
                var rec = PlanetConquest.Records[i];
                if (rec == null || !rec.IsConquered || rec.ColonyLevel < PlanetConquestManager.MinColonyLevelForSiege)
                    continue;
                if (string.IsNullOrWhiteSpace(rec.PlanetId)) continue;
                if (string.Equals(rec.PlanetId, PlanetConquestManager.Chapter01OriginPlanetId, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (IsNonRtsConquestPlanet(rec.PlanetId))
                    continue;
                if (PlanetConquest.GetActiveSiege(rec.PlanetId) != null)
                    continue;

                if (PlanetConquest.TriggerOrCheckColonySiege(
                        rec.PlanetId,
                        Galaxy,
                        nowUtc,
                        PlanetConquestManager.DefaultSiegeDurationSeconds,
                        PlanetConquestManager.DefaultSiegeCooldownSeconds,
                        siegeStrengthOverride: 0,
                        out var alert)
                    && alert != null && alert.Active)
                {
                    newlyTriggered++;
                    Log($"[Cerco Colonial] Novo cerco Arconde em {alert.PlanetName} (Nv. {alert.ColonyLevel}, força {alert.SiegeStrength})!");
                }
            }

            if (newlyTriggered > 0 || (expired != null && expired.Count > 0))
                OnStateChanged?.Invoke();

            return newlyTriggered;
        }

        private bool TryResolveConquestBackend(out PlanetConquestApiClient client, out string token, out string accountId)
        {
            client = null;
            token = null;
            accountId = ResolveEffectiveConquestAccountId();
            try
            {
                if (!UnityEngine.Application.isPlaying) return false;
                var backend = VpsAccountBackend.ActiveBackend;
                if (backend == null || !backend.IsOnline || string.IsNullOrWhiteSpace(backend.ActivePlayToken)) return false;
                token = backend.ActivePlayToken;
                accountId = ResolveEffectiveConquestAccountId();
                if (string.IsNullOrWhiteSpace(accountId)) return false;
                string baseUrl = !string.IsNullOrWhiteSpace(backend.ActiveApiBaseUrl)
                    ? backend.ActiveApiBaseUrl
                    : BackendEndpointConfig.ResolveApiBaseUrl();
                client = GetOrCreateConquestApiClient(baseUrl);
                return true;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[PlanetConquest] Falha ao resolver contexto online: " + ex.Message);
                return false;
            }
        }

        private int ResolvePrimaryHeroLevelForConquest()
        {
            if (PlayerSquad == null || PlayerSquad.Count == 0) return 1;
            int lv = 1;
            for (int i = 0; i < PlayerSquad.Count; i++)
            {
                var u = PlayerSquad[i];
                if (u != null && u.Level > lv) lv = u.Level;
            }
            return lv;
        }

        private static void EnqueueTransientConquestOp(PlanetConquestApiClient client, string accountId, ConquestPendingOpDto op)
        {
            if (client == null || op == null) return;
            client.LoadAndMergePendingOpsFromPlayerPrefs(accountId);
            if (client.EnqueuePendingOp(op))
                client.SavePendingOpsToPlayerPrefs(accountId);
        }

        public bool TrySyncClearOrbitWithBackend(string planetId, Action<VpsResult<ConquestClearOrbitResponseDto>> cb = null)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            try
            {
                if (!TryResolveConquestBackend(out var client, out string token, out string accountId)) return false;
                int heroLevel = ResolvePrimaryHeroLevelForConquest();
                int epoch = _campaignEpoch;
                string cleanPlanet = planetId.Trim();
                client.ClearOrbit(token, accountId, cleanPlanet, heroLevel, blocking: false, res =>
                {
                    if (_disposed || epoch != _campaignEpoch) return;
                    if (res == null || !res.Ok)
                    {
                        string err = res?.Body?.error ?? res?.Body?.code ?? (res != null ? $"HTTP {res.Status}" : "sem resposta");
                        UnityEngine.Debug.LogWarning($"[PlanetConquest] ClearOrbit ({cleanPlanet}) falhou: {err}");
                        if (res == null || res.Status == 401 || PlanetConquestApiClient.IsTransientHttpStatus(res.Status))
                            EnqueueTransientConquestOp(client, accountId, PlanetConquestApiClient.CreateClearOrbitPendingOp(accountId, cleanPlanet, heroLevel));
                    }
                    else if (res.Body != null && res.Body.state != null)
                    {
                        if (ApplyConquestServerStateDto(res.Body.state) > 0)
                            OnStateChanged?.Invoke();
                    }
                    cb?.Invoke(res);
                });
                return true;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[PlanetConquest] ClearOrbit offline-safe ignorado: " + ex.Message);
                return false;
            }
        }

        public bool TrySyncFoundColonyWithBackend(string planetId, int tileX, int tileZ, Action<VpsResult<ConquestFoundColonyResponseDto>> cb = null, bool allowRelocate = false)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            try
            {
                if (!TryResolveConquestBackend(out var client, out string token, out string accountId)) return false;
                int heroLevel = ResolvePrimaryHeroLevelForConquest();
                int epoch = _campaignEpoch;
                string cleanPlanet = planetId.Trim();
                client.FoundColony(token, accountId, cleanPlanet, tileX, tileZ, allowRelocate, blocking: false, res =>
                {
                    if (_disposed || epoch != _campaignEpoch) return;
                    if (res == null || !res.Ok)
                    {
                        string err = res?.Body?.error ?? res?.Body?.code ?? (res != null ? $"HTTP {res.Status}" : "sem resposta");
                        UnityEngine.Debug.LogWarning($"[PlanetConquest] FoundColony ({cleanPlanet}) falhou: {err}");
                        if (res == null || res.Status == 401 || PlanetConquestApiClient.IsTransientHttpStatus(res.Status))
                        {
                            EnqueueTransientConquestOp(client, accountId, PlanetConquestApiClient.CreateFoundColonyPendingOp(
                                new ConquestFoundColonyBody
                                {
                                    accountId = accountId,
                                    planetId = cleanPlanet,
                                    tileX = tileX,
                                    tileZ = tileZ,
                                    allowRelocate = allowRelocate,
                                    heroLevel = heroLevel
                                }));
                        }
                    }
                    else if (res.Body != null && PlanetConquest != null)
                    {
                        if (res.Body.state != null)
                        {
                            if (ApplyConquestServerStateDto(res.Body.state) > 0)
                                OnStateChanged?.Invoke();
                        }
                        else if (res.Body.record != null)
                        {
                            var rec = PlanetConquest.GetRecord(cleanPlanet);
                            if (rec != null)
                            {
                                rec.LandingTileX = res.Body.record.landingTileX;
                                rec.LandingTileZ = res.Body.record.landingTileZ;
                                if (res.Body.record.colonyLevel > 0)
                                    rec.ColonyLevel = Math.Max(rec.ColonyLevel, res.Body.record.colonyLevel);
                            }
                        }
                    }
                    cb?.Invoke(res);
                }, heroLevel: heroLevel);
                return true;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[PlanetConquest] FoundColony offline-safe ignorado: " + ex.Message);
                return false;
            }
        }

        public bool TrySyncUpgradeColonyWithBackend(string planetId, ConquestWalletDto wallet, Action<VpsResult<ConquestUpgradeColonyResponseDto>> cb = null)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            try
            {
                if (!TryResolveConquestBackend(out var client, out string token, out string accountId)) return false;
                int epoch = _campaignEpoch;
                string cleanPlanet = planetId.Trim();
                client.UpgradeColony(token, accountId, cleanPlanet, wallet, blocking: false, res =>
                {
                    if (_disposed || epoch != _campaignEpoch) return;
                    if (res == null || !res.Ok)
                    {
                        string err = res?.Body?.error ?? res?.Body?.code ?? (res != null ? $"HTTP {res.Status}" : "sem resposta");
                        UnityEngine.Debug.LogWarning($"[PlanetConquest] UpgradeColony ({cleanPlanet}) falhou: {err}");
                        if (res == null || res.Status == 401 || PlanetConquestApiClient.IsTransientHttpStatus(res.Status))
                        {
                            EnqueueTransientConquestOp(client, accountId, PlanetConquestApiClient.CreateUpgradeColonyPendingOp(
                                new ConquestUpgradeColonyBody
                                {
                                    accountId = accountId,
                                    planetId = cleanPlanet,
                                    wallet = wallet
                                }));
                        }
                    }
                    else if (res.Body != null && res.Body.state != null)
                    {
                        if (ApplyConquestServerStateDto(res.Body.state) > 0)
                            OnStateChanged?.Invoke();
                    }
                    cb?.Invoke(res);
                });
                return true;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[PlanetConquest] UpgradeColony offline-safe ignorado: " + ex.Message);
                return false;
            }
        }

        private bool TryResolveConquestTimerBackend(
            out PlanetConquestApiClient queueClient,
            out PlanetConquestUpgradeTimerApi timerApi,
            out string token,
            out string accountId)
        {
            timerApi = null;
            if (!TryResolveConquestBackend(out queueClient, out token, out accountId))
                return false;
            if (_planetConquestTimerApi == null || !string.Equals(_planetConquestTimerApi.BaseUrl, queueClient.BaseUrl, StringComparison.OrdinalIgnoreCase))
                _planetConquestTimerApi = new PlanetConquestUpgradeTimerApi(queueClient);
            timerApi = _planetConquestTimerApi;
            return true;
        }

        public bool TrySyncUpgradeColonyWithTimersWithBackend(
            string planetId,
            ConquestWalletDto wallet,
            Action<VpsResult<ConquestTimerUpgradeColonyResponseDto>> cb = null)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            try
            {
                if (!TryResolveConquestTimerBackend(out var queueClient, out var timerApi, out string token, out string accountId))
                    return false;
                int epoch = _campaignEpoch;
                string cleanPlanet = planetId.Trim();
                timerApi.UpgradeColonyWithTimers(token, accountId, cleanPlanet, wallet, blocking: false, res =>
                {
                    if (_disposed || epoch != _campaignEpoch) return;
                    if (res == null || !res.Ok)
                    {
                        string err = res?.Body?.error ?? res?.Body?.code ?? (res != null ? $"HTTP {res.Status}" : "sem resposta");
                        UnityEngine.Debug.LogWarning($"[PlanetConquest] UpgradeColony ({cleanPlanet}) falhou: {err}");
                        if (res == null || res.Status == 401 || PlanetConquestApiClient.IsTransientHttpStatus(res.Status))
                        {
                            EnqueueTransientConquestOp(queueClient, accountId, PlanetConquestApiClient.CreateUpgradeColonyPendingOp(
                                new ConquestUpgradeColonyBody
                                {
                                    accountId = accountId,
                                    planetId = cleanPlanet,
                                    wallet = wallet
                                }));
                        }
                    }
                    else if (res.Body != null)
                    {
                        if (res.Body.state != null)
                        {
                            if (ApplyConquestTimerStateDto(res.Body.state) > 0)
                                OnStateChanged?.Invoke();
                        }
                        else if (res.Body.record != null)
                        {
                            if (ApplyConquestTimerRecordDto(res.Body.record))
                                OnStateChanged?.Invoke();
                        }
                    }
                    cb?.Invoke(res);
                });
                return true;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[PlanetConquest] UpgradeColonyWithTimers offline-safe ignorado: " + ex.Message);
                return false;
            }
        }

        public bool TrySyncCancelColonyUpgradeWithBackend(
            string planetId,
            Action<VpsResult<ConquestCancelColonyUpgradeResponseDto>> cb = null)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            try
            {
                if (!TryResolveConquestTimerBackend(out var queueClient, out var timerApi, out string token, out string accountId))
                    return false;
                int epoch = _campaignEpoch;
                string cleanPlanet = planetId.Trim();
                timerApi.CancelColonyUpgrade(token, accountId, cleanPlanet, blocking: false, res =>
                {
                    if (_disposed || epoch != _campaignEpoch) return;
                    if (res == null || !res.Ok)
                    {
                        string err = res?.Body?.error ?? res?.Body?.code ?? (res != null ? $"HTTP {res.Status}" : "sem resposta");
                        UnityEngine.Debug.LogWarning($"[PlanetConquest] CancelColonyUpgrade ({cleanPlanet}) falhou: {err}");
                        if (res == null || res.Status == 401 || PlanetConquestApiClient.IsTransientHttpStatus(res.Status))
                        {
                            EnqueueTransientConquestOp(
                                queueClient,
                                accountId,
                                PlanetConquestUpgradeTimerApi.CreateCancelColonyUpgradePendingOp(accountId, cleanPlanet));
                        }
                    }
                    else if (res.Body != null)
                    {
                        if (res.Body.state != null)
                        {
                            if (ApplyConquestTimerStateDto(res.Body.state) > 0)
                                OnStateChanged?.Invoke();
                        }
                        else if (res.Body.record != null)
                        {
                            if (ApplyConquestTimerRecordDto(res.Body.record))
                                OnStateChanged?.Invoke();
                        }
                    }
                    cb?.Invoke(res);
                });
                return true;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[PlanetConquest] CancelColonyUpgrade offline-safe ignorado: " + ex.Message);
                return false;
            }
        }

        public bool TrySyncCollectTributesWithBackend(string planetId = null, Action<VpsResult<ConquestCollectTributesResponseDto>> cb = null)
        {
            try
            {
                if (!TryResolveConquestBackend(out var client, out string token, out string accountId)) return false;
                int epoch = _campaignEpoch;
                string cleanPlanet = string.IsNullOrWhiteSpace(planetId) ? null : planetId.Trim();
                client.CollectTributes(token, accountId, cleanPlanet, blocking: false, res =>
                {
                    if (_disposed || epoch != _campaignEpoch) return;
                    if (res == null || !res.Ok)
                    {
                        string err = res?.Body?.error ?? res?.Body?.code ?? (res != null ? $"HTTP {res.Status}" : "sem resposta");
                        UnityEngine.Debug.LogWarning("[PlanetConquest] CollectTributes falhou: " + err);
                        if (res == null || res.Status == 401 || PlanetConquestApiClient.IsTransientHttpStatus(res.Status))
                            EnqueueTransientConquestOp(client, accountId, PlanetConquestApiClient.CreateCollectTributesPendingOp(accountId, cleanPlanet));
                    }
                    else if (res.Body != null && res.Body.state != null)
                    {
                        if (ApplyConquestServerStateDto(res.Body.state) > 0)
                            OnStateChanged?.Invoke();
                    }
                    cb?.Invoke(res);
                });
                return true;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[PlanetConquest] CollectTributes offline-safe ignorado: " + ex.Message);
                return false;
            }
        }

        public ActionResult BoardMotherShipFromPlanet(MotherShipDeckLevel deck = MotherShipDeckLevel.Level1_Cockpit)
        {
            if (CurrentMode == GameModeState.TacticalCombat || CurrentMode == GameModeState.FreeRoamArenaCombat || CurrentMode == GameModeState.OrbitalCombat)
                return ActionResult.Fail("Conclua o combate atual antes de retornar à Nave-Mãe.");

            if (Journey != null && Journey.CurrentStage < PlayerJourneyStage.MotherShipHub)
                Journey.CurrentStage = PlayerJourneyStage.MotherShipHub;
            if (Journey != null)
                Journey.MotherShipUnlocked = true;

            ReconcileDwarfRescueStateForMotherShip();
            PlanetConquest?.EnsureInitializedForGalaxy(Galaxy);
            return EnterMotherShipDeck(deck);
        }

        public ActionResult LaunchIntoSpaceFlight3D()
        {
            if (CurrentMode == GameModeState.TacticalCombat || CurrentMode == GameModeState.FreeRoamArenaCombat || CurrentMode == GameModeState.OrbitalCombat)
                return ActionResult.Fail("Conclua o combate atual antes de decolar para o espaço 3D.");

            ClearPendingSpaceFlightState();
            IsInsideMotherShip = false;
            KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
            PlanetConquest?.EnsureInitializedForGalaxy(Galaxy);
            if (PlanetConquest != null && PlanetConquest.ActiveSieges == null)
                PlanetConquest.ActiveSieges = new List<ColonySiegeAlert>();
            if (SpaceBounties == null)
                SpaceBounties = new SpaceBountyBoardState();
            SpaceBounties.EnsureInitialized();
            CurrentMode = GameModeState.SpaceFlight3D;
            CurrentSaveLocationLabel = "Mapa Espacial 3D — Sistema Hélios-ANU";
            Log("Nave-Mãe decolou para o Mapa Espacial 3D (Física 6-DOF ativa)!");
            OnStateChanged?.Invoke();
            return ActionResult.Success("Decolagem concluída! Assumindo controle 6-DOF da Nave-Mãe.");
        }

        /// <summary>
        /// Pouso em Terra Nova pela órbita do Voo 3D (o bloqueio de naves já foi vencido no espaço):
        /// trava a órbita como limpa e preserva GroundBattleWon == false até a vitória real na Batalha de
        /// Conquista RTS (etapa GroundConquestBattle antes da Colonização/Modo Base), sem passar pelo
        /// Marechal Orbital legado nem pelo Mapa Cósmico 2D.
        /// </summary>
        public ActionResult LandOnTerraNovaFromOrbit(bool devOverride = false)
        {
            if (Galaxy == null) return ActionResult.Fail("Sistema estelar indisponível.");
            string id = TerraNovaOrbitalEntryRules.TerraNovaPlanetId;
            PlanetConquest?.EnsureInitializedForGalaxy(Galaxy);
            if (PlanetConquest != null && TerraNovaFlowRules.ShouldClearOrbitBeforeLanding(id, true))
                ClearOrbitalConquestHook(id);
            var rec = PlanetConquest?.GetRecord(id);
            if (rec != null && TerraNovaFlowRules.MustLaunchConquestBattleFirst(id, rec.GroundBattleWon, rec.IsConquered))
            {
                rec.Stage = PlanetConquestStage.GroundConquestBattle;
                PlanetConquest.ActiveConquestPlanetId = id;
            }
            var res = StartPlanetConquestFromMotherShip(id, devOverride);
            if (res.Ok) CurrentMode = GameModeState.FarmAndExplore;
            return res;
        }

        /// <summary>
        /// Indica se o próximo pouso em Terra Nova ainda exige vencer a Batalha de Conquista RTS
        /// antes de liberar a fundação da colônia / Modo Base.
        /// </summary>
        public bool ShouldLaunchTerraNovaConquestFirst()
        {
            string id = TerraNovaOrbitalEntryRules.TerraNovaPlanetId;
            if (PlanetConquest == null) return false;
            var rec = PlanetConquest.GetRecord(id);
            bool won = rec != null && rec.GroundBattleWon;
            bool conquered = rec != null && rec.IsConquered;
            return TerraNovaFlowRules.MustLaunchConquestBattleFirst(id, won, conquered);
        }

        public void MarkTerraNovaRtsTutorialCompleted()
        {
            PlanetConquest?.MarkTerraNovaRtsTutorialCompleted();
            UserTutorialRegistry.MarkSeen(UserTutorialId.TerraNovaRts, ActiveAccountId);
        }

        /// <summary>Volta da superfície (Terra Nova ou outra colônia) para a Nave-Mãe no Voo Espacial 3D.</summary>
        public ActionResult ReturnToShipFromPlanet()
        {
            if (CurrentMode == GameModeState.StarMap) CurrentMode = GameModeState.FarmAndExplore;
            return LaunchIntoSpaceFlight3D();
        }

        private LocalJsonSaveRepository EnsureSaveRepository(string customDirectory = null)
        {
            if (!string.IsNullOrEmpty(customDirectory))
                return new LocalJsonSaveRepository(customDirectory);
            if (_saveRepository == null)
            {
                string userDir = LocalAccountDatabaseService.ActiveUserSaveDirectory;
                _saveRepository = !string.IsNullOrEmpty(userDir)
                    ? new LocalJsonSaveRepository(userDir)
                    : new LocalJsonSaveRepository();
            }
            return _saveRepository;
        }

        private int ResolvePreferredManualSaveSlotForCampaign(LocalJsonSaveRepository repo, string campaignId)
        {
            if (repo == null) return 0;
            if (ActiveSaveSlot >= 1 && repo.IsManualSlotOwnedByOrEmpty(ActiveSaveSlot, campaignId))
                return ActiveSaveSlot;
            if (LastCheckpointSaveSlot >= 1 && repo.IsManualSlotOwnedByOrEmpty(LastCheckpointSaveSlot, campaignId))
                return LastCheckpointSaveSlot;
            int ownedSlot = repo.FindMostRecentManualSlotForCampaign(campaignId);
            if (ownedSlot >= 1)
                return ownedSlot;
            return repo.FindFirstEmptyManualSlot();
        }

        /// <summary>
        /// Salva o progresso em um dos 4 slots independentes (1..4) sem sobrescrever os demais.
        /// Sincroniza a pose real do herói na cena 3D antes de gravar e vincula <see cref="ActiveSaveSlot"/> à campanha atual.
        /// </summary>
        public ActionResult SaveToManualSlot(int slotIndex, string locationLabel = null, string customDirectory = null)
        {
            if (slotIndex < 1 || slotIndex > LocalJsonSaveRepository.TotalManualSaveSlots)
                return ActionResult.Fail($"Slot inválido ({slotIndex}). Escolha entre 1 e {LocalJsonSaveRepository.TotalManualSaveSlots}.");

            LiveWorldPoseSync?.Invoke(this);
            if (CurrentMode == GameModeState.SpaceFlight3D)
                LiveSpaceFlightPoseSync?.Invoke(this);
            EnsureCampaignId();
            ActiveSaveSlot = slotIndex;
            var repo = EnsureSaveRepository(customDirectory);
            repo.SaveToSlot(this, slotIndex, locationLabel);
            // Save manual/rápido NÃO grava o snapshot de rewind (senão salvar e morrer seria "voltar no tempo" grátis):
            // só o disco de checkpoint (RememberCheckpointSnapshot na interação) e o acampamento/dormir gravam.
            return ActionResult.Success($"Jogo salvo no Slot {slotIndex} ({CurrentSaveLocationLabel}).");
        }

        private void PreserveLoadedSpaceCheckpointRewind(LocalJsonSaveRepository repo, int manualSlot)
        {
            var serializer = repo ?? _saveRepository ?? new LocalJsonSaveRepository("__memory__");
            _lastCheckpointPlainJson = serializer.SerializeToJson(this);
            _allowCampaignDiskAutoCheckpointRewind = true;
            _lastCheckpointWorldX = HeroWorldX;
            _lastCheckpointWorldZ = HeroWorldZ;
            if (manualSlot >= 1)
                LastCheckpointSaveSlot = manualSlot;
        }

        public ActionResult LoadFromManualSlot(int slotIndex, string customDirectory = null)
        {
            if (slotIndex < 1 || slotIndex > LocalJsonSaveRepository.TotalManualSaveSlots)
                return ActionResult.Fail($"Slot inválido ({slotIndex}). Escolha entre 1 e {LocalJsonSaveRepository.TotalManualSaveSlots}.");

            var repo = EnsureSaveRepository(customDirectory);
            if (!repo.LoadFromSlot(this, slotIndex))
                return ActionResult.Fail($"Slot {slotIndex} está vazio.");
            // Carregou outro estado: limpa vault transitório de outra partida; se for save espacial com snapshot 6-DOF, preserva o rewind!
            CheckpointVault?.ResetTransientCheckpointState();
            ActiveSaveSlot = slotIndex;
            if (CurrentMode == GameModeState.SpaceFlight3D
                && (_capturedSpaceFlightState != null || PendingRestoreSpaceFlightState != null))
            {
                PreserveLoadedSpaceCheckpointRewind(repo, slotIndex);
            }
            else
            {
                ClearCheckpointSnapshot();
            }
            PendingRestoreExactSavedPose = true;
            OnStateChanged?.Invoke();
            return ActionResult.Success($"Slot {slotIndex} carregado ({CurrentSaveLocationLabel}).");
        }

        /// <summary>
        /// Carrega o Save Game mais recente da conta entre os 4 slots manuais e os saves de Checkpoint de campanha (<c>cp_*</c>),
        /// habilitando a restauração da posição exata salva na cena 3D de destino.
        /// </summary>
        public ActionResult LoadMostRecentSave(
            out int loadedManualSlot,
            out SaveSlotSummary loadedSummary,
            string customDirectory = null)
        {
            loadedManualSlot = 0;
            loadedSummary = null;
            var repo = EnsureSaveRepository(customDirectory);
            if (!repo.FindMostRecentSaveAcrossAll(out string bestSlotName, out int manualSlot, out var summary, ActiveAccountId))
            {
                if (repo.Exists("save_slot_1"))
                {
                    loadedManualSlot = 1;
                    repo.TryReadSlotMetadata("save_slot_1", out loadedSummary, ActiveAccountId);
                    return LoadFromManualSlot(1, customDirectory);
                }
                return ActionResult.Fail("Nenhum save encontrado neste login — crie seu Herói para iniciar a Fase 1!");
            }

            loadedSummary = summary;
            if (manualSlot >= 1)
            {
                loadedManualSlot = manualSlot;
                return LoadFromManualSlot(manualSlot, customDirectory);
            }

            if (!repo.Load(this, bestSlotName))
                return ActionResult.Fail($"Não foi possível carregar o save de Checkpoint ({bestSlotName}).");

            CheckpointVault?.ResetTransientCheckpointState();
            if (CurrentMode == GameModeState.SpaceFlight3D
                && (_capturedSpaceFlightState != null || PendingRestoreSpaceFlightState != null))
            {
                PreserveLoadedSpaceCheckpointRewind(repo, manualSlot: 0);
            }
            else
            {
                ClearCheckpointSnapshot();
            }
            PendingRestoreExactSavedPose = true;
            OnStateChanged?.Invoke();
            return ActionResult.Success($"Jogo salvo carregado ({CurrentSaveLocationLabel}).");
        }

        /// <summary>Apaga um slot manual (1..4) e limpa vínculos ativos se apontavam para esse slot.</summary>
        public ActionResult DeleteManualSlot(int slotIndex, string customDirectory = null)
        {
            if (slotIndex < 1 || slotIndex > LocalJsonSaveRepository.TotalManualSaveSlots)
                return ActionResult.Fail($"Slot inválido ({slotIndex}). Escolha entre 1 e {LocalJsonSaveRepository.TotalManualSaveSlots}.");

            var repo = EnsureSaveRepository(customDirectory);
            if (!repo.DeleteSlot(slotIndex))
                return ActionResult.Fail($"Slot {slotIndex} já está vazio.");

            if (ActiveSaveSlot == slotIndex) ActiveSaveSlot = 0;
            if (LastCheckpointSaveSlot == slotIndex) LastCheckpointSaveSlot = 0;
            OnStateChanged?.Invoke();
            return ActionResult.Success($"Slot {slotIndex} removido com sucesso.");
        }

        /// <summary>
        /// Lista todos os jogos salvos disponíveis (slots manuais e auto-checkpoints) ordenados da data mais recente para a mais antiga.
        /// </summary>
        public List<SaveSlotSummary> ListAllSavedGamesByDate(string customDirectory = null)
        {
            return EnsureSaveRepository(customDirectory).GetAllSavedGamesSortedByDate(ActiveAccountId);
        }

        /// <summary>
        /// Carrega um jogo salvo identificado por nome de arquivo/slot (manual ou auto-checkpoint),
        /// preservando a restauração de pose exata e o rewind espacial quando aplicável.
        /// </summary>
        public ActionResult LoadFromNamedSlot(string slotName, int manualSlotIndex = 0, string customDirectory = null)
        {
            if (manualSlotIndex >= 1 && manualSlotIndex <= LocalJsonSaveRepository.TotalManualSaveSlots)
                return LoadFromManualSlot(manualSlotIndex, customDirectory);

            if (string.IsNullOrWhiteSpace(slotName))
                return ActionResult.Fail("Nenhum jogo salvo informado.");

            if (LocalJsonSaveRepository.IsManualSlotName(slotName, out int parsedManualSlot))
                return LoadFromManualSlot(parsedManualSlot, customDirectory);

            var repo = EnsureSaveRepository(customDirectory);
            if (!repo.Load(this, slotName))
                return ActionResult.Fail($"Não foi possível carregar o jogo salvo ({slotName}).");

            CheckpointVault?.ResetTransientCheckpointState();
            int matchedManual = repo.FindManualSlotForCampaign(CampaignId, ActiveAccountId);
            if (matchedManual >= 1)
                ActiveSaveSlot = matchedManual;
            else if (manualSlotIndex >= 1 && manualSlotIndex <= LocalJsonSaveRepository.TotalManualSaveSlots)
                ActiveSaveSlot = manualSlotIndex;
            else
                ActiveSaveSlot = 0;

            if (CurrentMode == GameModeState.SpaceFlight3D
                && (_capturedSpaceFlightState != null || PendingRestoreSpaceFlightState != null))
            {
                PreserveLoadedSpaceCheckpointRewind(repo, matchedManual >= 1 ? matchedManual : 0);
            }
            else
            {
                ClearCheckpointSnapshot();
            }
            PendingRestoreExactSavedPose = true;
            OnStateChanged?.Invoke();
            return ActionResult.Success($"Jogo salvo carregado ({CurrentSaveLocationLabel}).");
        }

        /// <summary>
        /// Remove um registro salvo por nome (slot manual ou auto-checkpoint).
        /// </summary>
        public ActionResult DeleteNamedSaveSlot(string slotName, int manualSlotIndex = 0, string customDirectory = null)
        {
            if (manualSlotIndex >= 1 && manualSlotIndex <= LocalJsonSaveRepository.TotalManualSaveSlots)
                return DeleteManualSlot(manualSlotIndex, customDirectory);

            if (string.IsNullOrWhiteSpace(slotName))
                return ActionResult.Fail("Registro salvo não encontrado.");

            if (LocalJsonSaveRepository.IsManualSlotName(slotName, out int parsedManualSlot))
                return DeleteManualSlot(parsedManualSlot, customDirectory);

            var repo = EnsureSaveRepository(customDirectory);
            if (!repo.DeleteNamedSlot(slotName))
                return ActionResult.Fail("Registro salvo não encontrado.");

            OnStateChanged?.Invoke();
            return ActionResult.Success("Registro salvo removido com sucesso.");
        }

        /// <summary>
        /// Ativa um Checkpoint 3D ao passar perto e executa um SAVE GAME COMPLETO (disco + nuvem VPS + posição exata + rewind):
        /// 1. Sincroniza coordenadas reais do herói na cena (<see cref="LiveWorldPoseSync"/> ou pose explícita).
        /// 2. Grava Save Game completo no slot manual da campanha (ou 1º slot livre — nunca sobrescreve outra campanha!).
        /// 3. Persiste também o save dedicado da campanha (<c>cp_&lt;campaignId&gt;</c>) para backup local + VPS + botão Continuar.
        /// 4. Atualiza snapshot de rewind em memória (<see cref="RememberCheckpointSnapshot"/>).
        /// </summary>
        public ActionResult ActivateAndPersistCheckpoint(
            string socketName,
            string locationLabel,
            string sceneName,
            out int persistedManualSlot,
            string customDirectory = null)
        {
            return ActivateAndPersistCheckpoint(
                socketName,
                locationLabel,
                sceneName,
                out persistedManualSlot,
                worldX: null,
                worldZ: null,
                yawDegrees: null,
                customDirectory: customDirectory);
        }

        public ActionResult ActivateAndPersistCheckpoint(
            string socketName,
            string locationLabel,
            string sceneName,
            out int persistedManualSlot,
            float? worldX,
            float? worldZ,
            float? yawDegrees,
            string customDirectory = null)
        {
            persistedManualSlot = 0;
            if (PlanetDiscover.Core.Dream.DreamWorldState.IsDreaming)
                return ActionResult.Fail("Mundo dos Sonhos não sobrescreve o Save Game real.");

            LiveWorldPoseSync?.Invoke(this);
            if (CurrentMode == GameModeState.SpaceFlight3D)
                LiveSpaceFlightPoseSync?.Invoke(this);
            if (worldX.HasValue && worldZ.HasValue)
            {
                UpdateLiveHeroPose(
                    worldX.Value,
                    worldZ.Value,
                    yawDegrees ?? HeroYawDegrees,
                    sceneName);
            }

            string campaignId = EnsureCampaignId();
            if (!string.IsNullOrWhiteSpace(locationLabel))
                CurrentSaveLocationLabel = locationLabel.Trim();
            if (!string.IsNullOrWhiteSpace(sceneName))
                CurrentSaveSceneName = sceneName.Trim();
            if (!string.IsNullOrWhiteSpace(socketName))
                LastCheckpointSocketName = socketName.Trim();

            SessionUnconsolidatedXpRules.ConsolidateSquad(PlayerSquad, ReserveSquad);

            var repo = EnsureSaveRepository(customDirectory);
            int targetSlot = ResolvePreferredManualSaveSlotForCampaign(repo, campaignId);

            if (targetSlot >= 1)
            {
                ActiveSaveSlot = targetSlot;
                LastCheckpointSaveSlot = targetSlot;
                if (repo.SaveToSlot(this, targetSlot, CurrentSaveLocationLabel))
                    persistedManualSlot = targetSlot;
            }

            repo.SaveCampaignAutoCheckpoint(this, CurrentSaveLocationLabel);
            RememberCheckpointSnapshot(socketName);

            string msg = persistedManualSlot >= 1
                ? LocalizationCatalog.T(
                    $"Jogo Salvo no Slot {persistedManualSlot} ({CurrentSaveLocationLabel}).",
                    $"Game Saved to Slot {persistedManualSlot} ({CurrentSaveLocationLabel}).",
                    ActiveLanguage)
                : LocalizationCatalog.T(
                    $"Jogo Salvo na Campanha ({CurrentSaveLocationLabel}).",
                    $"Campaign Game Saved ({CurrentSaveLocationLabel}).",
                    ActiveLanguage);

            Log(msg);
            OnCheckpointSaveAttempted?.Invoke(msg, true);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public bool HasAutoSavedFirstPlanetEntry(string planetKey)
        {
            if (string.IsNullOrWhiteSpace(planetKey) || AutoSavedFirstEntryPlanets == null) return false;
            string normalized = planetKey.Trim().ToLowerInvariant();
            for (int i = 0; i < AutoSavedFirstEntryPlanets.Count; i++)
            {
                if (string.Equals(AutoSavedFirstEntryPlanets[i], normalized, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public void RestoreAutoSavedFirstEntryPlanets(List<string> savedKeys)
        {
            if (AutoSavedFirstEntryPlanets == null) AutoSavedFirstEntryPlanets = new List<string>();
            AutoSavedFirstEntryPlanets.Clear();
            if (savedKeys == null) return;
            for (int i = 0; i < savedKeys.Count; i++)
            {
                string key = (savedKeys[i] ?? string.Empty).Trim().ToLowerInvariant();
                if (!string.IsNullOrEmpty(key) && !HasAutoSavedFirstPlanetEntry(key))
                    AutoSavedFirstEntryPlanets.Add(key);
            }
        }

        public bool IsExplorationPlanetColonized(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId) || ColonizedExplorationPlanetIds == null) return false;
            string normalized = planetId.Trim();
            for (int i = 0; i < ColonizedExplorationPlanetIds.Count; i++)
            {
                if (string.Equals(ColonizedExplorationPlanetIds[i], normalized, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public bool MarkExplorationPlanetColonized(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            if (ColonizedExplorationPlanetIds == null) ColonizedExplorationPlanetIds = new List<string>();
            string normalized = planetId.Trim();
            if (IsExplorationPlanetColonized(normalized)) return false;
            ColonizedExplorationPlanetIds.Add(normalized);
            OnStateChanged?.Invoke();
            return true;
        }

        public void RestoreColonizedExplorationPlanetIds(List<string> savedIds)
        {
            if (ColonizedExplorationPlanetIds == null) ColonizedExplorationPlanetIds = new List<string>();
            ColonizedExplorationPlanetIds.Clear();
            if (savedIds == null) return;
            for (int i = 0; i < savedIds.Count; i++)
            {
                string id = (savedIds[i] ?? string.Empty).Trim();
                if (!string.IsNullOrEmpty(id) && !IsExplorationPlanetColonized(id))
                    ColonizedExplorationPlanetIds.Add(id);
            }
        }

        public bool IsAureaNexoContractCompleted(string contractId)
        {
            if (string.IsNullOrWhiteSpace(contractId) || CompletedAureaNexoContractIds == null) return false;
            string normalized = contractId.Trim();
            for (int i = 0; i < CompletedAureaNexoContractIds.Count; i++)
            {
                if (string.Equals(CompletedAureaNexoContractIds[i], normalized, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public bool MarkAureaNexoContractCompleted(string contractId)
        {
            if (string.IsNullOrWhiteSpace(contractId)) return false;
            if (CompletedAureaNexoContractIds == null) CompletedAureaNexoContractIds = new List<string>();
            string normalized = contractId.Trim();
            if (IsAureaNexoContractCompleted(normalized)) return false;
            CompletedAureaNexoContractIds.Add(normalized);
            string accountId = ActiveAccountId ?? "";
            var acceptBody = new AureaContractIdBody
            {
                accountId = accountId,
                contractId = normalized
            };
            var progressBody = new AureaContractProgressBody
            {
                accountId = accountId,
                contractId = normalized
            };
            var claimBody = new AureaContractClaimBody
            {
                accountId = accountId,
                contractId = normalized
            };

            void SendClaim()
            {
                TrySyncStoryOnline((api, token) => api.ClaimAureaContract(token, claimBody, blocking: false, null));
            }

            void SendProgressThenClaim()
            {
                TrySyncStoryOnline((api, token) => api.ProgressAureaContract(token, progressBody, blocking: false, progRes =>
                {
                    if (progRes == null || !progRes.Ok || !progRes.Body.ok)
                        return;
                    SendClaim();
                }));
            }

            TrySyncStoryOnline((api, token) => api.AcceptAureaContract(token, acceptBody, blocking: false, acceptRes =>
            {
                bool acceptedOk = (acceptRes != null && acceptRes.Ok && acceptRes.Body.ok)
                    || (acceptRes != null && acceptRes.Status == 409 && acceptRes.Body != null
                        && string.Equals(acceptRes.Body.code, "already_accepted", StringComparison.OrdinalIgnoreCase));
                if (!acceptedOk)
                    return;
                if (acceptRes.Body != null && string.Equals(acceptRes.Body.status, "completed", StringComparison.OrdinalIgnoreCase))
                {
                    SendClaim();
                    return;
                }
                SendProgressThenClaim();
            }));
            TryAutoPersistActiveCampaignSlot();
            OnStateChanged?.Invoke();
            return true;
        }

        public void ClearCompletedAureaNexoContracts()
        {
            if (CompletedAureaNexoContractIds == null) CompletedAureaNexoContractIds = new List<string>();
            else CompletedAureaNexoContractIds.Clear();
            OnStateChanged?.Invoke();
        }

        public void RestoreCompletedAureaNexoContractIds(List<string> savedIds)
        {
            if (CompletedAureaNexoContractIds == null) CompletedAureaNexoContractIds = new List<string>();
            CompletedAureaNexoContractIds.Clear();
            if (savedIds == null) return;
            for (int i = 0; i < savedIds.Count; i++)
            {
                string id = (savedIds[i] ?? string.Empty).Trim();
                if (!string.IsNullOrEmpty(id) && !IsAureaNexoContractCompleted(id))
                    CompletedAureaNexoContractIds.Add(id);
            }
        }

        public int RecordCosmicMapPieceCollected()
        {
            return RecordCosmicMapPieceCollected(out _);
        }

        public int RecordCosmicMapPieceCollected(out bool newlyUnlockedSecretPlanet)
        {
            newlyUnlockedSecretPlanet = false;
            int clampedCurrent = Math.Max(0, Math.Min(CosmicMapMinigameRequiredPieces, CosmicMapMinigamePiecesCollected));
            CosmicMapMinigamePiecesCollected = Math.Min(CosmicMapMinigameRequiredPieces, clampedCurrent + 1);
            if (CosmicMapMinigamePiecesCollected >= CosmicMapMinigameRequiredPieces)
            {
                newlyUnlockedSecretPlanet = !SecretPlanetAetherUnlocked;
                SecretPlanetAetherUnlocked = true;
            }
            if (SecretPlanetAetherUnlocked)
                Galaxy?.SetSecretPlanetAetherUnlocked(true);
            OnStateChanged?.Invoke();
            return CosmicMapMinigamePiecesCollected;
        }

        public void RestoreCosmicMapMinigameProgress(int piecesCollected, bool secretPlanetAetherUnlocked)
        {
            CosmicMapMinigamePiecesCollected = Math.Max(0, Math.Min(CosmicMapMinigameRequiredPieces, piecesCollected));
            SecretPlanetAetherUnlocked = secretPlanetAetherUnlocked
                || CosmicMapMinigamePiecesCollected >= CosmicMapMinigameRequiredPieces;
            Galaxy?.SetSecretPlanetAetherUnlocked(SecretPlanetAetherUnlocked);
        }

        public bool HasClaimedSecretPlanetRelic(string planetId)
            => !string.IsNullOrWhiteSpace(planetId) && SecretPlanetClaimedRelics != null && SecretPlanetClaimedRelics.Contains(planetId.Trim());

        public bool MarkSecretPlanetRelicClaimed(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            if (SecretPlanetClaimedRelics == null) SecretPlanetClaimedRelics = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool added = SecretPlanetClaimedRelics.Add(planetId.Trim());
            if (added) OnStateChanged?.Invoke();
            return added;
        }

        public bool IsSecretPlanetGuardianDefeated(string planetId)
            => !string.IsNullOrWhiteSpace(planetId) && SecretPlanetDefeatedGuardians != null && SecretPlanetDefeatedGuardians.Contains(planetId.Trim());

        public bool MarkSecretPlanetGuardianDefeated(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            if (SecretPlanetDefeatedGuardians == null) SecretPlanetDefeatedGuardians = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool added = SecretPlanetDefeatedGuardians.Add(planetId.Trim());
            if (added) OnStateChanged?.Invoke();
            return added;
        }

        public bool IsArchonGeneralDefeated(string generalId)
            => !string.IsNullOrWhiteSpace(generalId) && DefeatedArchonGeneralIds != null && DefeatedArchonGeneralIds.Contains(generalId.Trim());

        public bool MarkArchonGeneralDefeated(string generalId)
        {
            if (string.IsNullOrWhiteSpace(generalId)) return false;
            if (DefeatedArchonGeneralIds == null) DefeatedArchonGeneralIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool added = DefeatedArchonGeneralIds.Add(generalId.Trim());
            if (added) OnStateChanged?.Invoke();
            return added;
        }

        public void MarkArchonBaseVisited()
        {
            if (ArchonBaseVisited) return;
            ArchonBaseVisited = true;
            OnStateChanged?.Invoke();
        }

        public bool HasDiscoveredStarMapSecret(string planetId)
            => !string.IsNullOrWhiteSpace(planetId) && StarMapSecretDiscoveries != null && StarMapSecretDiscoveries.Contains(planetId.Trim());

        public bool MarkStarMapSecretDiscovered(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            if (StarMapSecretDiscoveries == null) StarMapSecretDiscoveries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool added = StarMapSecretDiscoveries.Add(planetId.Trim());
            if (added) OnStateChanged?.Invoke();
            return added;
        }

        public void SetPreferredWavePreset(string presetName)
        {
            PreferredWavePreset = string.IsNullOrWhiteSpace(presetName) ? "Balanced" : presetName.Trim();
            OnStateChanged?.Invoke();
        }

        public void RestoreExtendedMetaProgress(
            List<string> claimedRelics,
            List<string> defeatedGuardians,
            List<string> defeatedGenerals,
            bool archonBaseVisited,
            List<string> starMapSecrets,
            string preferredWavePreset)
        {
            SecretPlanetClaimedRelics = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (claimedRelics != null)
                foreach (var id in claimedRelics)
                    if (!string.IsNullOrWhiteSpace(id)) SecretPlanetClaimedRelics.Add(id.Trim());

            SecretPlanetDefeatedGuardians = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (defeatedGuardians != null)
                foreach (var id in defeatedGuardians)
                    if (!string.IsNullOrWhiteSpace(id)) SecretPlanetDefeatedGuardians.Add(id.Trim());

            DefeatedArchonGeneralIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (defeatedGenerals != null)
                foreach (var id in defeatedGenerals)
                    if (!string.IsNullOrWhiteSpace(id)) DefeatedArchonGeneralIds.Add(id.Trim());

            ArchonBaseVisited = archonBaseVisited;

            StarMapSecretDiscoveries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (starMapSecrets != null)
                foreach (var id in starMapSecrets)
                    if (!string.IsNullOrWhiteSpace(id)) StarMapSecretDiscoveries.Add(id.Trim());

            PreferredWavePreset = string.IsNullOrWhiteSpace(preferredWavePreset) ? "Balanced" : preferredWavePreset.Trim();
        }

        public bool HasShownBossBuffWarning(string bossId)
            => !string.IsNullOrWhiteSpace(bossId)
               && BossBuffWarningShownIds != null
               && BossBuffWarningShownIds.Contains(bossId.Trim());

        public void MarkBossBuffWarningShown(string bossId)
        {
            if (string.IsNullOrWhiteSpace(bossId)) return;
            if (BossBuffWarningShownIds == null)
                BossBuffWarningShownIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (BossBuffWarningShownIds.Add(bossId.Trim()))
                OnStateChanged?.Invoke();
        }

        public void RestoreBossBuffWarningShownIds(List<string> ids)
        {
            if (BossBuffWarningShownIds == null)
                BossBuffWarningShownIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            else
                BossBuffWarningShownIds.Clear();

            if (ids == null) return;
            foreach (var id in ids)
            {
                if (!string.IsNullOrWhiteSpace(id))
                    BossBuffWarningShownIds.Add(id.Trim());
            }
        }

        public bool HasCompletedNpcFirstConversation(string npcId)
            => !string.IsNullOrWhiteSpace(npcId)
               && CompletedNpcFirstConversationIds != null
               && CompletedNpcFirstConversationIds.Contains(npcId.Trim());

        public bool MarkNpcFirstConversationCompleted(string npcId)
        {
            if (string.IsNullOrWhiteSpace(npcId)) return false;
            if (CompletedNpcFirstConversationIds == null)
                CompletedNpcFirstConversationIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!CompletedNpcFirstConversationIds.Add(npcId.Trim()))
                return false;
            OnStateChanged?.Invoke();
            return true;
        }

        public void RestoreCompletedNpcFirstConversationIds(List<string> ids)
        {
            if (CompletedNpcFirstConversationIds == null)
                CompletedNpcFirstConversationIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            else
                CompletedNpcFirstConversationIds.Clear();

            if (ids == null) return;
            foreach (var id in ids)
            {
                if (!string.IsNullOrWhiteSpace(id))
                    CompletedNpcFirstConversationIds.Add(id.Trim());
            }
        }

        public bool IsPhaseEnigmaSolved(string enigmaId)
        {
            if (string.IsNullOrWhiteSpace(enigmaId) || PhaseEnigmaSolvedFlags == null) return false;
            string key = enigmaId.Trim();
            return PhaseEnigmaSolvedFlags.TryGetValue(key, out bool solved) && solved;
        }

        public bool MarkPhaseEnigmaSolved(string enigmaId)
        {
            if (string.IsNullOrWhiteSpace(enigmaId)) return false;
            if (PhaseEnigmaSolvedFlags == null)
                PhaseEnigmaSolvedFlags = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            string key = enigmaId.Trim();
            bool wasSolved = PhaseEnigmaSolvedFlags.TryGetValue(key, out bool existing) && existing;
            PhaseEnigmaSolvedFlags[key] = true;
            OnStateChanged?.Invoke();
            return !wasSolved;
        }

        public void SetPhaseEnigmaSolved(string enigmaId, bool solved)
        {
            if (string.IsNullOrWhiteSpace(enigmaId)) return;
            if (PhaseEnigmaSolvedFlags == null)
                PhaseEnigmaSolvedFlags = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            PhaseEnigmaSolvedFlags[enigmaId.Trim()] = solved;
            OnStateChanged?.Invoke();
        }

        public void RestorePhaseEnigmaSolvedFlags(List<PhaseEnigmaSolvedFlagDto> savedEntries)
        {
            if (PhaseEnigmaSolvedFlags == null)
                PhaseEnigmaSolvedFlags = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            PhaseEnigmaSolvedFlags.Clear();
            if (savedEntries == null) return;
            for (int i = 0; i < savedEntries.Count; i++)
            {
                var entry = savedEntries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.EnigmaId)) continue;
                PhaseEnigmaSolvedFlags[entry.EnigmaId.Trim()] = entry.Solved;
            }
        }

        private static string DilemmaRewardPaidFlagKey(int chapterIndex) => $"__dilemma_paid_ch_{chapterIndex}";

        /// <summary>
        /// Verifica se o bônus de dilema do capítulo já foi pago (persistido em PhaseEnigmaSolvedFlags).
        /// </summary>
        public bool HasPaidDilemmaReward(int chapterIndex)
        {
            if (chapterIndex < 0) return false;
            return IsPhaseEnigmaSolved(DilemmaRewardPaidFlagKey(chapterIndex));
        }

        /// <summary>
        /// Marca de forma idempotente o bônus de dilema do capítulo como pago.
        /// Retorna true somente na primeira chamada para este capítulo (impede payout duplicado entre cena 3D e MissionsTab).
        /// </summary>
        public bool TryMarkDilemmaRewardPaid(int chapterIndex)
        {
            if (chapterIndex < 0) return false;
            return MarkPhaseEnigmaSolved(DilemmaRewardPaidFlagKey(chapterIndex));
        }

        private sealed class ArmoryFlatBonusLedger
        {
            public int AppliedAtk;
            public int AppliedMag;
        }

        private static readonly ConditionalWeakTable<CombatUnitState, ArmoryFlatBonusLedger> _armoryFlatBonusLedgers =
            new ConditionalWeakTable<CombatUnitState, ArmoryFlatBonusLedger>();

        /// <summary>
        /// Aplica o bônus plano do Laboratório de Armas sem sobrescrever bônus de passivas Arcana, forja ou mutações,
        /// e sem empilhar infinitamente entre batalhas.
        /// </summary>
        private static void ApplyArmoryFlatBonusPreservingPassives(CombatUnitState unit, int armoryBonus)
        {
            if (unit == null) return;
            int safeBonus = Math.Max(0, armoryBonus);
            var ledger = _armoryFlatBonusLedgers.GetOrCreateValue(unit);
            long baseAtk = (long)unit.BonusFlatAtk - ledger.AppliedAtk;
            long baseMag = (long)unit.BonusFlatMag - ledger.AppliedMag;
            unit.BonusFlatAtk = (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, baseAtk + safeBonus));
            unit.BonusFlatMag = (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, baseMag + safeBonus));
            ledger.AppliedAtk = safeBonus;
            ledger.AppliedMag = safeBonus;
        }

        /// <summary>
        /// Salva automaticamente o jogo na 1ª entrada em qualquer planeta real, gravando no último save spot do jogador
        /// (<see cref="ActiveSaveSlot"/> → <see cref="LastCheckpointSaveSlot"/> → slot mais recente da campanha → 1º slot livre)
        /// sem jamais sobrescrever o slot de outra campanha e ignorando o Mundo dos Sonhos.
        /// </summary>
        public ActionResult TryAutoSaveOnFirstPlanetEntry(
            string planetKey,
            string locationLabel,
            string sceneName,
            out int persistedManualSlot,
            string customDirectory = null)
        {
            persistedManualSlot = 0;
            if (PlanetDiscover.Core.Dream.DreamWorldState.IsDreaming)
                return ActionResult.Fail("Mundo dos Sonhos não gera salvamento automático.");
            if (string.IsNullOrWhiteSpace(planetKey))
                return ActionResult.Fail("Planeta inválido para salvamento automático.");

            string normalizedKey = planetKey.Trim().ToLowerInvariant();
            if (HasAutoSavedFirstPlanetEntry(normalizedKey))
                return ActionResult.Fail("Planeta já salvo automaticamente na primeira entrada.");

            if (AutoSavedFirstEntryPlanets == null) AutoSavedFirstEntryPlanets = new List<string>();
            bool addedKey = false;
            string prevSaveLocationLabel = CurrentSaveLocationLabel;
            string prevSaveSceneName = CurrentSaveSceneName;
            int prevActiveSlot = ActiveSaveSlot;
            int prevCheckpointSlot = LastCheckpointSaveSlot;
            bool cpSaved = false;

            try
            {
                LiveWorldPoseSync?.Invoke(this);

                string campaignId = EnsureCampaignId();
                if (!string.IsNullOrWhiteSpace(locationLabel))
                    CurrentSaveLocationLabel = locationLabel.Trim();
                if (!string.IsNullOrWhiteSpace(sceneName))
                    CurrentSaveSceneName = sceneName.Trim();

                var repo = EnsureSaveRepository(customDirectory);
                int targetSlot = ResolvePreferredManualSaveSlotForCampaign(repo, campaignId);

                AutoSavedFirstEntryPlanets.Add(normalizedKey);
                addedKey = true;

                if (targetSlot >= 1)
                {
                    ActiveSaveSlot = targetSlot;
                    LastCheckpointSaveSlot = targetSlot;
                    try
                    {
                        if (repo.SaveToSlot(this, targetSlot, CurrentSaveLocationLabel))
                            persistedManualSlot = targetSlot;
                        else
                        {
                            ActiveSaveSlot = prevActiveSlot;
                            LastCheckpointSaveSlot = prevCheckpointSlot;
                        }
                    }
                    catch
                    {
                        ActiveSaveSlot = prevActiveSlot;
                        LastCheckpointSaveSlot = prevCheckpointSlot;
                    }
                }

                try
                {
                    cpSaved = repo.SaveCampaignAutoCheckpoint(this, CurrentSaveLocationLabel);
                }
                catch
                {
                    cpSaved = false;
                }

                if (persistedManualSlot < 1 && !cpSaved)
                {
                    if (addedKey) AutoSavedFirstEntryPlanets.Remove(normalizedKey);
                    CurrentSaveLocationLabel = prevSaveLocationLabel;
                    CurrentSaveSceneName = prevSaveSceneName;
                    ActiveSaveSlot = prevActiveSlot;
                    LastCheckpointSaveSlot = prevCheckpointSlot;
                    return ActionResult.Fail("Não foi possível persistir o salvamento automático de 1ª entrada.");
                }
            }
            catch (Exception ex)
            {
                if (addedKey) AutoSavedFirstEntryPlanets.Remove(normalizedKey);
                CurrentSaveLocationLabel = prevSaveLocationLabel;
                CurrentSaveSceneName = prevSaveSceneName;
                ActiveSaveSlot = prevActiveSlot;
                LastCheckpointSaveSlot = prevCheckpointSlot;
                Log($"Aviso: falha ao salvar automaticamente na 1ª entrada ({ex.Message}).");
                return ActionResult.Fail("Falha ao gravar o salvamento automático de 1ª entrada.");
            }

            RememberCheckpointSnapshot("first_entry_" + normalizedKey);
            OnStateChanged?.Invoke();

            string msg = persistedManualSlot >= 1
                ? LocalizationCatalog.T(
                    $"✦ Progresso salvo automaticamente (1ª entrada) — Slot {persistedManualSlot} ({CurrentSaveLocationLabel}).",
                    $"✦ Progress auto-saved (1st entry) — Slot {persistedManualSlot} ({CurrentSaveLocationLabel}).",
                    ActiveLanguage)
                : LocalizationCatalog.T(
                    $"✦ Progresso salvo automaticamente (1ª entrada) — {CurrentSaveLocationLabel}.",
                    $"✦ Progress auto-saved (1st entry) — {CurrentSaveLocationLabel}.",
                    ActiveLanguage);
            return ActionResult.Success(msg);
        }

        /// <summary>
        /// Salva automaticamente o jogo na 1ª entrada da campanha no Modo Espacial 3D (uma única vez por campanha),
        /// usando a mesma regra de slot de <see cref="ActivateAndPersistCheckpoint"/> (slot da campanha ou 1º slot livre,
        /// mais <c>cp_&lt;campaignId&gt;</c> sem jamais sobrescrever o slot de outra campanha) e registrando o snapshot
        /// de rewind para que uma morte espacial possa rebobinar diretamente de volta ao Espaço.
        /// </summary>
        public bool TryAutoSaveOnFirstSpaceEntry(out int savedSlot)
        {
            return TryAutoSaveOnFirstSpaceEntry(out savedSlot, customDirectory: null);
        }

        public bool TryAutoSaveOnFirstSpaceEntry(out int savedSlot, string customDirectory)
        {
            savedSlot = 0;
            if (PlanetDiscover.Core.Dream.DreamWorldState.IsDreaming)
                return false;
            if (HasAutoSavedSpaceEntry)
                return false;

            GameModeState prevMode = CurrentMode;
            bool prevInsideMotherShip = IsInsideMotherShip;
            string prevSaveSceneName = CurrentSaveSceneName;
            string prevSaveLocationLabel = CurrentSaveLocationLabel;
            int prevActiveSlot = ActiveSaveSlot;
            int prevCheckpointSlot = LastCheckpointSaveSlot;
            bool cpSaved = false;

            try
            {
                CurrentMode = GameModeState.SpaceFlight3D;
                IsInsideMotherShip = false;
                CurrentSaveSceneName = "PlanetDiscover";
                bool keepExistingSpaceLabel = !string.IsNullOrWhiteSpace(CurrentSaveLocationLabel)
                    && (CurrentSaveLocationLabel.IndexOf("Mapa Espacial 3D", StringComparison.OrdinalIgnoreCase) >= 0
                        || CurrentSaveLocationLabel.IndexOf("Ato 1", StringComparison.OrdinalIgnoreCase) >= 0
                        || CurrentSaveLocationLabel.IndexOf("Ato I", StringComparison.OrdinalIgnoreCase) >= 0
                        || CurrentSaveLocationLabel.IndexOf("Act 1", StringComparison.OrdinalIgnoreCase) >= 0
                        || CurrentSaveLocationLabel.IndexOf("Act I", StringComparison.OrdinalIgnoreCase) >= 0);
                if (!keepExistingSpaceLabel)
                    CurrentSaveLocationLabel = "Mapa Espacial 3D — Sistema Hélios-ANU";

                LiveSpaceFlightPoseSync?.Invoke(this);

                string campaignId = EnsureCampaignId();
                var repo = EnsureSaveRepository(customDirectory);
                int targetSlot = ResolvePreferredManualSaveSlotForCampaign(repo, campaignId);

                HasAutoSavedSpaceEntry = true;

                if (targetSlot >= 1)
                {
                    ActiveSaveSlot = targetSlot;
                    LastCheckpointSaveSlot = targetSlot;
                    try
                    {
                        if (repo.SaveToSlot(this, targetSlot, CurrentSaveLocationLabel))
                        {
                            savedSlot = targetSlot;
                        }
                        else
                        {
                            ActiveSaveSlot = prevActiveSlot;
                            LastCheckpointSaveSlot = prevCheckpointSlot;
                        }
                    }
                    catch
                    {
                        ActiveSaveSlot = prevActiveSlot;
                        LastCheckpointSaveSlot = prevCheckpointSlot;
                    }
                }

                try
                {
                    cpSaved = repo.SaveCampaignAutoCheckpoint(this, CurrentSaveLocationLabel);
                }
                catch
                {
                    cpSaved = false;
                }

                if (savedSlot < 1 && !cpSaved)
                {
                    HasAutoSavedSpaceEntry = false;
                    CurrentMode = prevMode;
                    IsInsideMotherShip = prevInsideMotherShip;
                    CurrentSaveSceneName = prevSaveSceneName;
                    CurrentSaveLocationLabel = prevSaveLocationLabel;
                    ActiveSaveSlot = prevActiveSlot;
                    LastCheckpointSaveSlot = prevCheckpointSlot;
                    return false;
                }
            }
            catch (Exception ex)
            {
                HasAutoSavedSpaceEntry = false;
                CurrentMode = prevMode;
                IsInsideMotherShip = prevInsideMotherShip;
                CurrentSaveSceneName = prevSaveSceneName;
                CurrentSaveLocationLabel = prevSaveLocationLabel;
                ActiveSaveSlot = prevActiveSlot;
                LastCheckpointSaveSlot = prevCheckpointSlot;
                Log($"Aviso: falha no auto-save de 1ª entrada no Espaço ({ex.Message}).");
                return false;
            }

            // Consolida XP somente após persistência em disco bem-sucedida.
            RememberCheckpointSnapshot("first_entry_space_flight_3d");
            string msg = savedSlot >= 1
                ? LocalizationCatalog.T(
                    $"Progresso salvo automaticamente (1ª entrada no Espaço) — Slot {savedSlot} ({CurrentSaveLocationLabel}).",
                    $"Progress auto-saved (1st space entry) — Slot {savedSlot} ({CurrentSaveLocationLabel}).",
                    ActiveLanguage)
                : LocalizationCatalog.T(
                    $"Progresso salvo automaticamente (1ª entrada no Espaço) — {CurrentSaveLocationLabel}.",
                    $"Progress auto-saved (1st space entry) — {CurrentSaveLocationLabel}.",
                    ActiveLanguage);
            Log(msg);
            OnStateChanged?.Invoke();
            return true;
        }

        public SaveSlotSummary[] ListManualSaveSlots(string customDirectory = null)
        {
            return EnsureSaveRepository(customDirectory).GetAllSlotSummaries();
        }

        /// <summary>
        /// Disparado ao entrar na arena do BOSS Colosso Subterrâneo (Cenário C):
        /// grava automaticamente um Checkpoint Pré-Boss em slot dedicado (sem tocar nos 4 slots manuais!).
        /// </summary>
        public ActionResult EnterCenarioCBossArenaWithAutoCheckpoint(string customDirectory = null)
        {
            LiveWorldPoseSync?.Invoke(this);
            EnsureCampaignId();
            if (CenarioCBossDilemma == null) CenarioCBossDilemma = new KharDunCenarioCBossDilemmaState();
            CenarioCBossDilemma.OnEnterBossArena();
            var repo = EnsureSaveRepository(customDirectory);
            repo.SaveBossEntryAutoCheckpoint(this, "Khar-Dûn · Entrada do BOSS (Colosso Subterrâneo)");
            RememberCheckpointSnapshot("Socket_Checkpoint_BossEntry");
            return ActionResult.Success("Checkpoint automático salvo na entrada do Colosso Subterrâneo!");
        }

        /// <summary>
        /// Disparado ao vencer o Colosso Subterrâneo: inicia o vídeo de tremor/desabamento!
        /// </summary>
        public void CompleteCenarioCBossAndPlayTremorVideo()
        {
            if (CenarioCBossDilemma == null) CenarioCBossDilemma = new KharDunCenarioCBossDilemmaState();
            string cue = CenarioCBossDilemma.OnBossDefeated();
            if (MainStory != null && MainStory.CurrentChapterIndex == 1)
            {
                MainStory.ChapterBossDefeated = true;
                MainStoryChroniclesCatalog.NotifyProgress(MainStory, ChronicleStageObjectiveType.WinTacticalBattles, 1);
                MainStoryChroniclesCatalog.NotifyProgress(MainStory, ChronicleStageObjectiveType.DefeatChapterBoss, 1);
            }
            OnChapter01VideoCue?.Invoke(cue);
        }

        /// <summary>
        /// Disparado após o vídeo da derrota do Boss: inicia o desabamento contínuo da caverna (pedras caindo)
        /// enquanto o jogador corre até a porta de saída onde o dilema será perguntado.
        /// </summary>
        public void BeginCenarioCCavernCollapseToDoor()
        {
            if (CenarioCBossDilemma == null) CenarioCBossDilemma = new KharDunCenarioCBossDilemmaState();
            CenarioCBossDilemma.OnTremorVideoFinishedStartCollapse();
            Chapter01Trilogy?.UpdateObjectiveAfterCenarioCDilemma(CenarioCBossDilemma);
            OnStateChanged?.Invoke();
        }

        /// <summary>
        /// Disparado assim que o jogador chega perto da porta durante o desabamento (ou no fim do vídeo legado):
        /// entra em Câmera Lenta com exatamente 7s para decidir!
        /// </summary>
        public void BeginCenarioCSlowMoDecision()
        {
            if (CenarioCBossDilemma == null) CenarioCBossDilemma = new KharDunCenarioCBossDilemmaState();
            CenarioCBossDilemma.OnTremorVideoFinished();
            OnCenarioCSlowMoDilemmaStarted?.Invoke(CenarioCBossDilemma);
        }

        /// <summary>
        /// Disparado ao conversar com O Anão na Vila de Koor após escolher salvar todos:
        /// inicia a evacuação e a contagem regressiva de 25,0 segundos para sair pela entrada original.
        /// </summary>
        public ActionResult TalkToDwarfForCenarioCEvacuation()
        {
            if (CenarioCBossDilemma == null) return ActionResult.Fail("Dilema não iniciado.");
            if (!CenarioCBossDilemma.TryStartDwarfEvacuationCountdown(out string msg))
                return ActionResult.Fail(msg);

            Chapter01Trilogy?.UpdateObjectiveAfterCenarioCDilemma(CenarioCBossDilemma);
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        /// <summary>
        /// Avança a contagem regressiva de 2 minutos (120,0 segundos) após conversar com O Anão.
        /// Se zerar, o jogador MORRE no desabamento e volta ao Auto-Checkpoint da entrada do Boss (precisa matar o Boss de novo!).
        /// </summary>
        public bool TickCenarioCEvacuationEscape(float deltaSeconds, string customDirectory = null)
        {
            if (CenarioCBossDilemma == null) return false;
            if (!CenarioCBossDilemma.TickEvacuationEscape(deltaSeconds)) return false;

            int preservedDeaths = CenarioCBossDilemma.TimedOutDeathsCount;
            var repo = EnsureSaveRepository(customDirectory);
            string cid = EnsureCampaignId();
            if (repo.HasBossEntryAutoCheckpointForCampaign(cid, allowLegacyUnbound: false))
            {
                repo.TryLoadBossEntryAutoCheckpointForCampaign(this, cid, allowLegacyUnbound: false);
            }
            if (CenarioCBossDilemma != null)
            {
                CenarioCBossDilemma.TimedOutDeathsCount = Math.Max(CenarioCBossDilemma.TimedOutDeathsCount, preservedDeaths);
                CenarioCBossDilemma.ResetToBossEntryCheckpoint();
            }
            string deathMsg = "O tempo de 2 minutos acabou e a caverna desabou! Você morreu e precisa derrotar o Colosso Subterrâneo novamente.";
            OnCenarioCDilemmaTimedOutDeath?.Invoke(deathMsg);
            OnStateChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Avança o cronômetro de 7 segundos em tempo real. Se zerar, o jogador MORRE e volta ao Auto-Checkpoint da entrada do Boss!
        /// </summary>
        public bool TickCenarioCSlowMoDecision(float unscaledDeltaSeconds, string customDirectory = null)
        {
            if (CenarioCBossDilemma == null) return false;
            if (!CenarioCBossDilemma.TickSlowMoDecision(unscaledDeltaSeconds)) return false;

            int preservedDeaths = CenarioCBossDilemma.TimedOutDeathsCount;
            var repo = EnsureSaveRepository(customDirectory);
            string cid = EnsureCampaignId();
            if (repo.HasBossEntryAutoCheckpointForCampaign(cid, allowLegacyUnbound: false))
            {
                repo.TryLoadBossEntryAutoCheckpointForCampaign(this, cid, allowLegacyUnbound: false);
            }
            if (CenarioCBossDilemma != null)
            {
                CenarioCBossDilemma.TimedOutDeathsCount = Math.Max(CenarioCBossDilemma.TimedOutDeathsCount, preservedDeaths);
                CenarioCBossDilemma.ResetToBossEntryCheckpoint();
            }
            string deathMsg = "Você hesitou por mais de 7 segundos e morreu no desabamento! Retornando ao Checkpoint da entrada do Boss — derrote o Colosso Subterrâneo novamente.";
            OnCenarioCDilemmaTimedOutDeath?.Invoke(deathMsg);
            return true;
        }

        public ActionResult ChooseCenarioCDilemmaOption(CenarioCDilemmaChoice choice)
        {
            if (CenarioCBossDilemma == null) return ActionResult.Fail("Dilema não iniciado.");
            if (!CenarioCBossDilemma.TryChooseOption(choice, out string banner))
                return ActionResult.Fail(banner);

            if (MainStory != null)
            {
                var makoStance = choice == CenarioCDilemmaChoice.SaveCidadeDoKoor
                    ? ChapterConsequenceStance.CompassionBrutalHorde
                    : ChapterConsequenceStance.ShortcutAtCost;
                MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(MainStory, 1, makoStance);
            }

            if (choice == CenarioCDilemmaChoice.AbandonCityGoDirect)
                ConfirmCenarioCAbandonEscapeToCaveExit();
            else
                Chapter01Trilogy?.UpdateObjectiveAfterCenarioCDilemma(CenarioCBossDilemma);

            OnCenarioCDilemmaResolved?.Invoke(choice, banner);
            return ActionResult.Success(banner);
        }

        /// <summary>
        /// Opção 2 — abandonar a vila: cancela timers/ameaças de evacuação, grava o checkpoint
        /// na saída da caverna e coloca o herói (estado + coordenadas) no arco do Cenário A.
        /// Idempotente; a apresentação só faz a transição visual e o load da cena.
        /// </summary>
        public void ConfirmCenarioCAbandonEscapeToCaveExit()
        {
            if (CenarioCBossDilemma == null) return;

            CenarioCAbandonEscapeRules.ApplyEscapeState(CenarioCBossDilemma, Chapter01Trilogy);
            if (Chapter01 != null)
                Chapter01.CurrentMap = CenarioCAbandonEscapeRules.CaveExitMap;

            if (CenarioCAbandonEscapeRules.TryResolveCaveExitWorldPosition(out float x, out _, out float z, out float yaw))
            {
                HeroWorldX = x;
                HeroWorldZ = z;
                HeroYawDegrees = yaw;
                HeroMapTile = new TileCoord((int)Math.Round(x), (int)Math.Round(z));
            }

            RememberCheckpointSnapshot(CenarioCAbandonEscapeRules.CaveExitSocketId);
            CurrentSaveLocationLabel = CenarioCAbandonEscapeRules.CaveExitCheckpointLabel;
            OnStateChanged?.Invoke();
        }

        /// <summary>
        /// Conclui a volta pela entrada do Cenário C após salvar a Cidade do Koor e embarca O Anão
        /// na Sala de Máquinas da Nave (removendo +50% de juros e o limite de poções por gratidão!).
        /// </summary>
        public ActionResult CompleteCenarioCBacktrackEscapeToShip()
        {
            if (CenarioCBossDilemma == null || CenarioCBossDilemma.Phase != CenarioCBossSequencePhase.DecisionResolved)
                return ActionResult.Fail("O dilema pós-boss do Cenário C ainda não foi resolvido.");

            bool firstPrologue = Journey == null || !Journey.PrologueCompleted;
            bool firstCh1 = Journey == null || !Journey.Chapter01Completed;
            bool onCh0 = MainStory != null && MainStory.CurrentChapterIndex == 0;
            int ch0Stance = ResolveRecordedStanceInt("anu_00_prologo", 0, ChapterConsequenceStance.ShortcutAtCost);
            if (ch0Stance < 1 || ch0Stance > 3)
                ch0Stance = (int)ChapterConsequenceStance.ShortcutAtCost;
            bool ch0Puzzle = onCh0 && MainStory.ChapterPuzzleSolved;
            bool ch0Boss = !onCh0 || MainStory.ChapterBossDefeated;
            bool ch0Horde = onCh0
                ? MainStory.ChapterHordeCleared
                : (ch0Stance == (int)ChapterConsequenceStance.CompassionBrutalHorde
                    || ch0Stance == (int)ChapterConsequenceStance.AwakenedThirdWay);
            int ch0Progress = onCh0 ? MainStory.CurrentChapterProgress : 0;

            bool ch1Puzzle = MainStory != null && (MainStory.ChapterPuzzleSolved || (Chapter01Trilogy != null && Chapter01Trilogy.CenarioBPillarPuzzleSolved));
            int ch1Progress = (MainStory != null && MainStory.CurrentChapterIndex == 1) ? MainStory.CurrentChapterProgress : 0;
            ChapterConsequenceStance makoFallback = CenarioCBossDilemma.KorrCityAbandoned
                ? ChapterConsequenceStance.ShortcutAtCost
                : ChapterConsequenceStance.CompassionBrutalHorde;
            int ch1Stance = ResolveRecordedStanceInt("anu_01_khar_dun", 1, makoFallback);
            if (ch1Stance < 1 || ch1Stance > 3)
                ch1Stance = (int)makoFallback;
            bool ch1Horde = ch1Stance == (int)ChapterConsequenceStance.CompassionBrutalHorde
                || ch1Stance == (int)ChapterConsequenceStance.AwakenedThirdWay;
            if (MainStory != null)
            {
                if (firstPrologue)
                    MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(MainStory, 0, (ChapterConsequenceStance)ch0Stance);
                if (firstCh1)
                    MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(MainStory, 1, (ChapterConsequenceStance)ch1Stance);
            }

            CenarioCBossDilemma.OnCompletedBacktrackToEntry();
            if (Journey == null) Journey = new PlayerJourneyProgressState();
            Journey.PrologueCompleted = true;
            Journey.Chapter01Completed = true;
            Journey.CurrentStage = PlayerJourneyStage.CosmicAct01;
            PendingCosmicStoryActId = CosmicStoryCampaignCatalog.Act1Id;
            if (Chapter01 != null) Chapter01.IsActive = false;
            if (Chapter01Trilogy != null) Chapter01Trilogy.Phase1Completed = true;

            SynchronizeChronologicalStoryProgress(syncDestinyCrystalGems: true);
            PlanetConquest?.EnsureInitializedForGalaxy(Galaxy);
            GetOrCreateMothershipLoadout(); // Garante item inicial da nave no inventário desde o início!

            if (firstPrologue)
            {
                Action chainCh1 = firstCh1
                    ? (() => SyncChapterCompletedOnline(
                        "anu_01_khar_dun",
                        1,
                        ch1Puzzle,
                        ch1Stance,
                        bossDefeated: true,
                        hordeCleared: ch1Horde,
                        currentChapterProgress: ch1Progress))
                    : (Action)null;
                SyncChapterCompletedOnline(
                    "anu_00_prologo",
                    0,
                    ch0Puzzle,
                    ch0Stance,
                    bossDefeated: ch0Boss,
                    hordeCleared: ch0Horde,
                    currentChapterProgress: ch0Progress,
                    afterComplete: chainCh1);
            }
            else if (firstCh1)
            {
                SyncChapterCompletedOnline(
                    "anu_01_khar_dun",
                    1,
                    ch1Puzzle,
                    ch1Stance,
                    bossDefeated: true,
                    hordeCleared: ch1Horde,
                    currentChapterProgress: ch1Progress);
            }

            if (CenarioCBossDilemma.ChosenOption == CenarioCDilemmaChoice.SaveCidadeDoKoor && CenarioCBossDilemma.KorrLoyaltyEarned)
            {
                if (KoorDwarfMerchant == null) KoorDwarfMerchant = new KoorDwarfMerchantSystem();
                KoorDwarfMerchant.RelocateToShipEngineRoomAfterRescue();
                OnStateChanged?.Invoke();
                return ActionResult.Success("FASE 1 CONCLUÍDA! Decolando no Caça ANU-00 — Ato 1 do Cosmos: Chegar até a Nave-Mãe!");
            }

            OnStateChanged?.Invoke();
            return ActionResult.Success("FASE 1 CONCLUÍDA! Decolando no Caça ANU-00 — Ato 1 do Cosmos: Chegar até a Nave-Mãe!");
        }

        /// <summary>
        /// Conversa com O Anão na Sala de Máquinas da Nave.
        /// Na 1ª conversa após o resgate, dispara o diálogo especial de gratidão (0% juros + poções ilimitadas).
        /// </summary>
        public ActionResult TalkToDwarfInShipEngineRoom(out List<DialogueTurn> dialogueLines)
        {
            dialogueLines = null;
            if (KoorDwarfMerchant == null || !KoorDwarfMerchant.IsRescuedToShipEngineRoom)
                return ActionResult.Fail("O Anão não está na Sala de Máquinas da Nave.");

            SyncDwarfShipEquipmentStock();

            string heroName = (PlayerSquad != null && PlayerSquad.Count > 0 && !string.IsNullOrWhiteSpace(PlayerSquad[0].Name))
                ? PlayerSquad[0].Name
                : "Portador";

            if (KoorDwarfMerchant.TryTriggerFirstShipEngineRoomDialogue(heroName, out dialogueLines))
            {
                OnDwarfShipGratitudeDialogueTriggered?.Invoke(dialogueLines);
                return ActionResult.Success("Primeira conversa com O Anão na Sala de Máquinas concluída (preço sem juros e estoque ilimitado ativos!).");
            }

            dialogueLines = new List<DialogueTurn>
            {
                new DialogueTurn("O Anão", "sorrindo perto dos reatores",
                    $"E aí, {heroName}! Os destiladores da Sala de Máquinas estão a todo vapor — pode levar quantas Poções de Vida e de Mana precisar, sem um único SOB de juros!")
            };
            return ActionResult.Success("O Anão pronto para negociar na Sala de Máquinas.");
        }

        /// <summary>
        /// Sincroniza a vitrine curada do Anão (3..5 por tipo, baixo nível, Comum + máx. 1 Raro, limite 1×/item)
        /// de acordo com o Dia Cósmico do Sol Central (rotação a cada 24h).
        /// </summary>
        public int SyncDwarfShipEquipmentStock()
        {
            if (KoorDwarfMerchant == null)
                return 0;
            int cosmicDay = Clock != null ? Clock.CosmicCycleDay : 1;
            if (!KoorDwarfMerchant.IsPresentInShipEngineRoom)
                return KoorDwarfMerchant.EnsureCuratedStockForCosmicDay(cosmicDay);
            int heroLevel = PlayerSquad != null && PlayerSquad.Count > 0 ? PlayerSquad[0].Level : 1;
            int chapter = MainStory != null ? MainStory.CurrentChapterIndex + 1 : 1;
            return KoorDwarfMerchant.SyncShipBlacksmithEquipmentStock(heroLevel, chapter, cosmicDay);
        }

        /// <summary>
        /// Retorna a lista de Equipamentos 6 Tiers (T1..T5) à venda na Loja Planetária do planeta atual.
        /// </summary>
        public List<string> GetActivePlanetEquipmentShopIds()
        {
            string pid = ActivePlanet != null ? ActivePlanet.PlanetId : "planet_terra_verde";
            return SixTierLootAndShopCatalog.GetPlanetShopEquipmentIds(pid);
        }

        /// <summary>
        /// Compra item do Anão (vitrine curada low-lvl · rotação 24h pelo Sol Central Cósmico · limite 1× por item).
        /// </summary>
        public ActionResult TryBuyFromKoorDwarf(string itemId, int quantity = 1)
        {
            if (KoorDwarfMerchant == null) KoorDwarfMerchant = new KoorDwarfMerchantSystem();
            if (Clock != null) KoorDwarfMerchant.EnsureCuratedStockForCosmicDay(Clock.CosmicCycleDay);
            if (KoorDwarfMerchant.TryBuyItem(Inventory, itemId, quantity, out _, out string msg))
            {
                NotifyWorldTradeCompleted(1, fireStateChanged: false);
                TryAutoPersistActiveCampaignSlot();
                OnStateChanged?.Invoke();
                return ActionResult.Success(msg);
            }
            return ActionResult.Fail(msg);
        }

        /// <summary>
        /// Vende qualquer item da Bag para o 1º NPC Comerciante ("O Anão" — sempre paga 25% do preço normal de compra).
        /// </summary>
        public ActionResult TrySellToKoorDwarf(string itemId, int quantity = 1)
        {
            if (KoorDwarfMerchant == null) KoorDwarfMerchant = new KoorDwarfMerchantSystem();
            if (KoorDwarfMerchant.TrySellItem(Inventory, itemId, quantity, out _, out string msg))
            {
                NotifyWorldTradeCompleted(1, fireStateChanged: false);
                TryAutoPersistActiveCampaignSlot();
                OnStateChanged?.Invoke();
                return ActionResult.Success(msg);
            }
            return ActionResult.Fail(msg);
        }

        /// <summary>
        /// Recompra item vendido na 3ª aba BUY BACK (+5% sobre o valor recebido na venda).
        /// Só permanece ativo enquanto o jogador estiver na Nave — saiu para qualquer planeta, zera!
        /// </summary>
        public ActionResult TryBuybackFromKoorDwarf(int buybackIndex, int quantity = 1)
        {
            if (KoorDwarfMerchant == null) KoorDwarfMerchant = new KoorDwarfMerchantSystem();
            if (KoorDwarfMerchant.TryBuybackItem(Inventory, buybackIndex, quantity, out _, out string msg))
            {
                TryAutoPersistActiveCampaignSlot();
                OnStateChanged?.Invoke();
                return ActionResult.Success(msg);
            }
            return ActionResult.Fail(msg);
        }

        /// <summary>Entra na Nave-Mãe (Base Principal pós-Cap. I · 3 Níveis · sem produção de recursos).</summary>
        public ActionResult EnterMotherShipDeck(MotherShipDeckLevel deck = MotherShipDeckLevel.Level2_EngineRoom)
        {
            IsInsideMotherShip = true;
            ActiveMotherShipDeck = deck;
            CurrentSaveLocationLabel = deck == MotherShipDeckLevel.Level1_Cockpit ? "Nave-Mãe (Cockpit)"
                : (deck == MotherShipDeckLevel.Level3_CrewQuarters ? "Nave-Mãe (Cozinha & Quartos)" : "Nave-Mãe (Sala de Máquinas)");
            ReconcileDwarfRescueStateForMotherShip();
            if (KoorDwarfMerchant != null && KoorDwarfMerchant.IsPresentInShipEngineRoom)
                SyncDwarfShipEquipmentStock();
            OnStateChanged?.Invoke();
            return ActionResult.Success($"Embarcado na {CurrentSaveLocationLabel}.");
        }

        public void RestoreWeaponEnchants(WeaponEnchantProgressState loaded)
        {
            WeaponEnchants = loaded ?? new WeaponEnchantProgressState();
            if (WeaponEnchants.Weapons == null) WeaponEnchants.Weapons = new List<WeaponEnchantRecord>();
            if (WeaponEnchants.TypeMasteries == null) WeaponEnchants.TypeMasteries = new List<WeaponTypeMasteryRecord>();
            SyncSquadWeaponMasteryBonuses();
        }

        /// <summary>
        /// Sincroniza os bônus de Maestria &amp; Evolução (+0..+17) da arma equipada e da Maestria compartilhada
        /// do tipo de arma em todos os membros da party ativa e reserva.
        /// </summary>
        public void SyncSquadWeaponMasteryBonuses()
        {
            SyncUnitListWeaponMastery(PlayerSquad);
            SyncUnitListWeaponMastery(ReserveSquad);
        }

        private void SyncUnitListWeaponMastery(List<CombatUnitState> units)
        {
            if (units == null) return;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null) continue;
                string wpnId = !string.IsNullOrEmpty(u.EquippedWeaponId) ? u.EquippedWeaponId : u.EquippedShieldOrOffhandId;
                if (string.IsNullOrEmpty(wpnId) || WeaponEnchants == null)
                {
                    u.ActiveWeaponMasteryDamageMult = 1.0f;
                    u.ActiveWeaponMasteryCritBonus = 0f;
                    u.ActiveWeaponMasteryHitBonus = 0f;
                    continue;
                }

                var snap = BlacksmithEnchantAndDismantleSystem.ComputeWeaponMasterySnapshot(WeaponEnchants, wpnId);
                u.ActiveWeaponMasteryDamageMult = snap.TotalDamageMultiplier;
                u.ActiveWeaponMasteryCritBonus = snap.SharedTypeCritBonus;
                u.ActiveWeaponMasteryHitBonus = snap.SharedTypeHitBonus;
            }
        }

        /// <summary>
        /// Concede XP de Maestria e evolução (+0 → +17) às armas equipadas pelo esquadrão ao abater um monstro:
        /// 10 XP de mob = 1 XP de arma (350 → +150% → +300% → +450% ... até +17).
        /// </summary>
        public WeaponKillXpResult AwardCombatKillWeaponMasteryXp(int mobXp)
        {
            if (mobXp <= 0 || PlayerSquad == null || PlayerSquad.Count == 0) return null;
            if (WeaponEnchants == null) WeaponEnchants = new WeaponEnchantProgressState();

            WeaponKillXpResult highlight = null;
            var awardedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < PlayerSquad.Count; i++)
            {
                var u = PlayerSquad[i];
                if (u == null) continue;
                string wpnId = !string.IsNullOrEmpty(u.EquippedWeaponId) ? u.EquippedWeaponId : u.EquippedShieldOrOffhandId;
                if (string.IsNullOrEmpty(wpnId) || !awardedIds.Add(wpnId)) continue;

                var res = BlacksmithEnchantAndDismantleSystem.AwardMonsterKillWeaponXp(WeaponEnchants, wpnId, mobXp);
                if (res == null) continue;
                if (i == 0 || (highlight == null) || (res.WeaponLeveledUp && !highlight.WeaponLeveledUp))
                    highlight = res;

                if (res.WeaponLeveledUp)
                {
                    string kindName = BlacksmithEnchantAndDismantleSystem.GetWeaponKindDisplayName(res.WeaponKind);
                    Log($"MAESTRIA DE {kindName.ToUpperInvariant()}! {res.WeaponName} subiu para +{res.NewWeaponLevel} (Maestria {kindName}: Nv. {res.NewMasteryLevel}/17)!");
                }
            }

            SyncSquadWeaponMasteryBonuses();
            return highlight;
        }

        /// <summary>
        /// Alimenta XP simbólico na arma principal no Ferreiro (O Anão na Sala de Máquinas) sacrificando arma da mesma Tier.
        /// </summary>
        public BlacksmithUpgradeResult TryFeedWeaponSacrificeXp(string targetWeaponId, string sacrificeWeaponId, int quantity = 1)
        {
            if (KoorDwarfMerchant == null || !KoorDwarfMerchant.IsPresentInShipEngineRoom)
                return new BlacksmithUpgradeResult { Ok = false, Outcome = BlacksmithUpgradeOutcomeKind.Invalid, Message = "O Anão Ferreiro não está na Sala de Máquinas da Nave." };

            var res = BlacksmithEnchantAndDismantleSystem.FeedSacrificeWeaponXp(WeaponEnchants, Inventory, targetWeaponId, sacrificeWeaponId, quantity);
            if (res.Ok)
            {
                SyncSquadWeaponMasteryBonuses();
                TryAutoPersistActiveCampaignSlot();
                Log(res.Message);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        /// <summary>
        /// Usa Pó de Estrela diretamente para subir 1 nível (+0 → +17) de uma arma/escudo,
        /// sincronizando a Maestria compartilhada do tipo (`WeaponKind`) e os bônus de combate do grupo.
        /// </summary>
        public BlacksmithUpgradeResult TryLevelUpWeaponWithCrystalDust(string targetWeaponId)
        {
            int dust = CrystalDust;
            var res = BlacksmithEnchantAndDismantleSystem.LevelUpWeaponWithCrystalDust(
                WeaponEnchants, ref dust, targetWeaponId);
            CrystalDust = dust;
            if (res.Ok)
            {
                SyncSquadWeaponMasteryBonuses();
                NotifyWorldCraftOrCook(1, fireStateChanged: false);
                TryAutoPersistActiveCampaignSlot();
                Log(res.Message);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        /// <summary>
        /// Infunde uma quantidade de Pó de Estrela como XP na arma (sobe de nível automaticamente quando a barra enche).
        /// </summary>
        public BlacksmithUpgradeResult TryInfuseCrystalDustToWeapon(string targetWeaponId, int dustAmount)
        {
            int dust = CrystalDust;
            var res = BlacksmithEnchantAndDismantleSystem.InfuseCrystalDustWeaponXp(
                WeaponEnchants, ref dust, targetWeaponId, dustAmount);
            CrystalDust = dust;
            if (res.Ok)
            {
                SyncSquadWeaponMasteryBonuses();
                NotifyWorldCraftOrCook(1, fireStateChanged: false);
                TryAutoPersistActiveCampaignSlot();
                Log(res.Message);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        private static int ComputeHostileBlacksmithSurcharge(int baseFee, NpcMerchantShop shop, out bool overflowed)
        {
            overflowed = false;
            if (baseFee <= 0 || shop == null || shop.AffinityLevel >= 0)
                return 0;

            float rawMult = shop.HostilePriceMultiplier;
            if (float.IsNaN(rawMult) || float.IsInfinity(rawMult) || rawMult <= 1.0f)
                return 0;

            double totalDouble = (double)baseFee * rawMult;
            if (double.IsNaN(totalDouble) || double.IsInfinity(totalDouble) || totalDouble > int.MaxValue)
            {
                overflowed = true;
                return 0;
            }

            // Convert float multiplier to decimal so 1.05f/1.10f/1.15f don't suffer double ceiling jitter (e.g. 20 * 1.05f -> 22).
            decimal totalDec = Math.Ceiling((decimal)baseFee * (decimal)rawMult);
            if (totalDec > int.MaxValue)
            {
                overflowed = true;
                return 0;
            }

            return Math.Max(0, (int)totalDec - baseFee);
        }

        private bool IsDwarfBlacksmithShop(NpcMerchantShop merchantShop)
        {
            return merchantShop == null
                || ReferenceEquals(merchantShop, KoorDwarfMerchant)
                || string.Equals(merchantShop.NpcId?.Trim(), KoorDwarfMerchantSystem.MerchantNpcId, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Tenta forjar o próximo nível (+1..+17) da arma no Ferreiro, consumindo Pó de Estrela + Soberanos + Metais + Minerais.
        /// Aplica o acréscimo hostil (<see cref="NpcMerchantShop.HostilePriceMultiplier"/>) somente quando a afinidade do mercador é negativa.
        /// </summary>
        public BlacksmithUpgradeResult TryEnhanceWeaponAtBlacksmith(
            string targetWeaponId,
            double? forcedSuccessRoll = null,
            double? forcedRegressionRoll = null,
            NpcMerchantShop merchantShop = null)
        {
            if (IsDwarfBlacksmithShop(merchantShop)
                && (KoorDwarfMerchant == null || !KoorDwarfMerchant.IsPresentInShipEngineRoom))
                return new BlacksmithUpgradeResult { Ok = false, Outcome = BlacksmithUpgradeOutcomeKind.Invalid, Message = "O Anão Ferreiro não está na Sala de Máquinas da Nave." };

            NpcMerchantShop activeShop = merchantShop ?? KoorDwarfMerchant;
            int dust = CrystalDust;
            int hostileSurcharge = 0;
            if (activeShop != null && activeShop.AffinityLevel < 0 && WeaponEnchants != null && Inventory != null)
            {
                var targetDef = ItemCatalog.Get(targetWeaponId);
                if (BlacksmithEnchantAndDismantleSystem.IsWeaponOrShield(targetDef))
                {
                    int curLv = WeaponEnchants.GetEnhanceLevel(targetWeaponId);
                    var cost = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost(targetWeaponId, curLv);
                    if (cost != null && dust >= cost.CrystalDustCost)
                    {
                        hostileSurcharge = ComputeHostileBlacksmithSurcharge(cost.SovereignCost, activeShop, out bool overflowed);
                        if (overflowed)
                            return new BlacksmithUpgradeResult { Ok = false, Outcome = BlacksmithUpgradeOutcomeKind.Invalid, Message = "Taxa de forja inválida ou excede o limite permitido." };
                        if (hostileSurcharge > 0)
                        {
                            long totalSovereignCost = (long)cost.SovereignCost + hostileSurcharge;
                            if (totalSovereignCost > int.MaxValue)
                                return new BlacksmithUpgradeResult { Ok = false, Outcome = BlacksmithUpgradeOutcomeKind.Invalid, Message = "Taxa de forja inválida ou excede o limite permitido." };
                            if (Inventory.Gold < (int)totalSovereignCost)
                            {
                                var failRes = new BlacksmithUpgradeResult
                                {
                                    Ok = false,
                                    Outcome = BlacksmithUpgradeOutcomeKind.Invalid,
                                    Message = $"SOB insuficientes ({Inventory.Gold:N0}/{(int)totalSovereignCost:N0} necessários para +{cost.TargetLevel}, inclui +{activeShop.AffinitySurchargePercent}% taxa hostil)."
                                };
                                Log(failRes.Message);
                                return failRes;
                            }
                        }
                    }
                }
            }

            var res = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(
                WeaponEnchants, Inventory, ref ResourceMine.Metals, ref ResourceMine.Minerals, ref dust,
                targetWeaponId, Rng, forcedSuccessRoll, forcedRegressionRoll);
            CrystalDust = dust;
            if (res.Outcome == BlacksmithUpgradeOutcomeKind.Invalid)
            {
                Log(res.Message);
                return res;
            }
            if (hostileSurcharge > 0)
            {
                Inventory.Gold -= hostileSurcharge;
                res.SovereignsSpent += hostileSurcharge;
                res.Message = $"{res.Message} (+{activeShop.AffinitySurchargePercent}% taxa hostil: total {res.SovereignsSpent:N0} SOB)";
            }
            SyncSquadWeaponMasteryBonuses();
            if (res.Ok)
                NotifyWorldCraftOrCook(1, fireStateChanged: false);
            TryAutoPersistActiveCampaignSlot();
            Log(res.Message);
            OnStateChanged?.Invoke();
            return res;
        }

        /// <summary>
        /// Desmonta um equipamento sobrando no Ferreiro pagando taxa crescente em Soberanos em troca de Metais + Minerais.
        /// Aplica o acréscimo hostil (<see cref="NpcMerchantShop.HostilePriceMultiplier"/>) somente quando a afinidade do mercador é negativa.
        /// </summary>
        public ActionResult TryDismantleEquipmentAtBlacksmith(string itemId, NpcMerchantShop merchantShop = null)
        {
            if (IsDwarfBlacksmithShop(merchantShop)
                && (KoorDwarfMerchant == null || !KoorDwarfMerchant.IsPresentInShipEngineRoom))
                return ActionResult.Fail("O Anão Ferreiro não está na Sala de Máquinas da Nave.");

            NpcMerchantShop activeShop = merchantShop ?? KoorDwarfMerchant;
            int hostileSurcharge = 0;
            BlacksmithDismantlePreview preview = BlacksmithEnchantAndDismantleSystem.GetDismantlePreview(itemId);
            if (preview != null && activeShop != null && activeShop.AffinityLevel < 0)
            {
                hostileSurcharge = ComputeHostileBlacksmithSurcharge(preview.SovereignFee, activeShop, out bool overflowed);
                if (overflowed)
                    return ActionResult.Fail("Taxa de desmontagem inválida ou excede o limite permitido.");
                if (hostileSurcharge > 0 && Inventory != null && Inventory.GetCount(itemId) >= 1)
                {
                    long totalFee = (long)preview.SovereignFee + hostileSurcharge;
                    if (totalFee > int.MaxValue)
                        return ActionResult.Fail("Taxa de desmontagem inválida ou excede o limite permitido.");
                    if (Inventory.Gold < (int)totalFee)
                        return ActionResult.Fail($"SOB insuficientes para desmontagem ({(int)totalFee:N0} SOB necessários, inclui +{activeShop.AffinitySurchargePercent}% taxa hostil).");
                }
            }

            if (BlacksmithEnchantAndDismantleSystem.TryDismantleEquipment(
                Inventory, ref ResourceMine.Metals, ref ResourceMine.Minerals, itemId, out var result, out string msg))
            {
                if (hostileSurcharge > 0)
                {
                    Inventory.Gold -= hostileSurcharge;
                    if (result != null)
                    {
                        result.SovereignFee += hostileSurcharge;
                        msg = $"{msg} (+{activeShop.AffinitySurchargePercent}% taxa hostil: total {result.SovereignFee:N0} SOB)";
                    }
                    else
                    {
                        msg = $"{msg} (+{activeShop.AffinitySurchargePercent}% taxa hostil: +{hostileSurcharge:N0} SOB)";
                    }
                }
                NotifyWorldCraftOrCook(1, fireStateChanged: false);
                TryAutoPersistActiveCampaignSlot();
                Log(msg);
                OnStateChanged?.Invoke();
                return ActionResult.Success(msg);
            }
            return ActionResult.Fail(msg);
        }

        /// <summary>
        /// Dispara o vídeo final/tremor da 1ª Fase (Cenário C — após derrotar o Colosso Subterrâneo).
        /// </summary>
        public void TriggerChapter01BossEndingCutscene()
        {
            CompleteCenarioCBossAndPlayTremorVideo();
        }

        /// <summary>
        /// Rola o drop de um Super Baú do Tesouro (3x probabilidade) ao derrotar inimigo:
        /// - Chefe (UniqueBoss): 100% de chance garantida!
        /// - General: 1% de chance!
        /// - Soldado: 0%.
        /// Persiste em TreasureChests.PendingDynamicChests para aparecer em 3D no mapa até o jogador clicar e abrir.
        /// </summary>
        public bool TryRollAndSpawnSuperChestFromKill(
            MonsterCombatRank rank,
            string defeatedEnemyName,
            float worldX,
            float worldZ,
            out TreasureChestWorldNode spawnedChest,
            string planetIdOverride = null,
            double? deterministicRoll01 = null)
        {
            spawnedChest = null;
            if (TreasureChests == null) TreasureChests = new TreasureChestProgressState();
            string planetId = !string.IsNullOrWhiteSpace(planetIdOverride)
                ? planetIdOverride
                : (IsInChapter01KharDun
                    ? "planet_khardun"
                    : (ActivePlanet != null ? ActivePlanet.PlanetId : "planet_terra_verde"));

            if (!TreasureChestCatalog.TryRollSuperChestDrop(
                    rank, planetId, defeatedEnemyName, worldX, worldZ, Rng, out spawnedChest, deterministicRoll01))
                return false;

            TreasureChests.AddPendingDynamicChest(spawnedChest);
            string rankTag = rank == MonsterCombatRank.UniqueBoss
                ? "CHEFE (100%)"
                : (deterministicRoll01.HasValue && deterministicRoll01.Value <= 0.0 ? "MINI-CHEFE (100%)" : "GENERAL (1%)");
            Log($"SUPER BAÚ DO TESOURO DROPADO [{rankTag}] por {spawnedChest.SourceEnemyName}! Clique no Super Baú brilhante para abrir (3× chance de raridade)!");
            OnSuperChestDropped?.Invoke(spawnedChest);
            OnStateChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Abre um Baú do Tesouro (Comum 1x ou Super Baú 3x!) no mapa atual:
        /// - Comum (1x): 0.1% Lendário | 1% Épico | 5% Raro | 25% Normal | 68.9% Comum
        /// - Super (3x): 0.3% Lendário | 3% Épico | 15% Raro | 75% Normal | 6.7% Comum + 2.5x Soberanos/Pó + item extra!
        /// Credita Soberanos, Pó de Estrela e Itens na Bag e registra como aberto no Save.
        /// </summary>
        public ActionResult TryOpenTreasureChest(string chestId, out TreasureChestOpenResult result)
        {
            result = null;
            if (string.IsNullOrWhiteSpace(chestId))
                return ActionResult.Fail("Baú inválido.");

            if (TreasureChests == null) TreasureChests = new TreasureChestProgressState();
            if (TreasureChests.IsOpened(chestId))
                return ActionResult.Fail("Este Baú do Tesouro já foi aberto!");

            string planetId = IsInChapter01KharDun
                ? "planet_khardun"
                : (ActivePlanet != null ? ActivePlanet.PlanetId : "planet_terra_verde");
            int danger = ActivePlanet != null ? Math.Max(1, ActivePlanet.DangerLevel) : 1;

            var node = TreasureChestCatalog.FindChestNodeById(chestId, planetId, TreasureChests);
            TreasureChestKind kind = node != null ? node.Kind : TreasureChestKind.Common;
            string displayName = node?.DisplayName;
            string effectivePlanetId = !string.IsNullOrWhiteSpace(node?.PlanetId) ? node.PlanetId : planetId;

            result = TreasureChestCatalog.RollChestContents(chestId, effectivePlanetId, LootRng ?? Rng, danger, kind, displayName);
            CombatUnitState leader = PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
            float goldMult = leader != null ? leader.PotionGoldMultiplier : 1.0f;
            float dustMult = leader != null ? leader.PotionCrystalDustMultiplier : 1.0f;

            result.GoldEarned = Math.Max(1, (int)Math.Round(result.GoldEarned * goldMult));
            result.CrystalDustEarned = Math.Max(1, (int)Math.Round(result.CrystalDustEarned * dustMult));

            Inventory.Gold += result.GoldEarned;
            CrystalDust += result.CrystalDustEarned;

            foreach (var d in result.DroppedItems)
            {
                TryAddItemOrOverflow(d.ItemId, d.Quantity, out _, out _);
                var def = ItemCatalog.Get(d.ItemId);
                string tag = result.IsSuperChest ? "Super Baú" : "Baú";
                Log($"{tag} — Loot obtido: {d.Quantity}x {def?.Name ?? d.ItemId}");
            }

            TreasureChests.MarkOpened(chestId, result.IsJackpot, kind);
            Log(result.SummaryMessage);
            OnTreasureChestOpened?.Invoke(result);
            OnStateChanged?.Invoke();
            return ActionResult.Success(result.SummaryMessage);
        }

        private void CheckCombatEndConditions()
        {
            if (!Combat.IsActive || CurrentMode != GameModeState.TacticalCombat) return;

            if (Combat.IsVictory())
            {
                int totalGold = 0;
                int defeatedEnemies = 0;
                bool bossSuperChestSpawned = false;
                float dropBaseX = HeroWorldX * 2.0f + 1.6f;
                float dropBaseZ = HeroWorldZ * 2.0f + 1.2f;
                CombatUnitState leader = PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
                float baseLuck = (leader != null && leader.PotionCrystalDustMultiplier > 1.05f) ? 1.25f : 1.0f;
                float luckMult = baseLuck * (leader != null ? leader.DropLuckMultiplier : 1.0f);
                int playerLevel = LevelGapRewardPolicy.ResolvePlayerLevel(leader);
                int rewardingEnemies = 0;
                bool dropToWorldGround = DropCombatLootToWorldGround && OnWorldMonsterLootDropped != null;
                var worldGroundDrops = dropToWorldGround ? new List<RolledDropResult>() : null;
                foreach (var u in Combat.Units)
                {
                    if (u.IsPlayerTeam) continue;
                    defeatedEnemies++;
                    RegisterBestiaryKill(u.MonsterSpeciesId);

                    var codexEntry = MonsterBestiaryCodex.GetMonster(u.MonsterSpeciesId);
                    MonsterCombatRank enemyRank = codexEntry != null
                        ? codexEntry.Rank
                        : (_isStoryBossEncounter ? MonsterCombatRank.UniqueBoss : MonsterCombatRank.Soldier);
                    // História/chefe: o encontro inteiro fica de fora do corte de gap.
                    bool grants = _isStoryBossEncounter
                        || LevelGapRewardPolicy.GrantsKillRewards(playerLevel, u.Level, enemyRank);

                    if (!grants) continue;

                    rewardingEnemies++;
                    totalGold += 35 + u.Level * 12;
                    var drops = MonsterCatalog.RollLoot(u.MonsterSpeciesId, LootRng ?? Rng, luckMult, u.Level, enemyRank);
                    foreach (var d in drops)
                    {
                        var def = ItemCatalog.Get(d.itemId);
                        if (dropToWorldGround)
                        {
                            worldGroundDrops.Add(new RolledDropResult
                            {
                                ItemId = d.itemId,
                                Quantity = d.quantity,
                                RarityTier = def != null ? def.RarityTier : EquipmentRarityTier.Normal
                            });
                            Log($"Loot caiu no chão: {d.quantity}x {def?.Name ?? d.itemId}");
                        }
                        else
                        {
                            TryAddItemOrOverflow(d.itemId, d.quantity, out _, out _);
                            Log($"Loot obtido: {d.quantity}x {def?.Name ?? d.itemId}");
                        }
                    }

                    if (enemyRank == MonsterCombatRank.UniqueBoss || enemyRank == MonsterCombatRank.General)
                    {
                        if (TryRollAndSpawnSuperChestFromKill(enemyRank, u.Name, dropBaseX, dropBaseZ, out _))
                        {
                            if (enemyRank == MonsterCombatRank.UniqueBoss) bossSuperChestSpawned = true;
                            dropBaseX += 1.4f;
                        }
                    }
                }
                if (_isStoryBossEncounter && !bossSuperChestSpawned)
                {
                    TryRollAndSpawnSuperChestFromKill(MonsterCombatRank.UniqueBoss, "Chefe da História", dropBaseX, dropBaseZ, out _);
                }
                float goldMult = leader != null ? leader.PotionGoldMultiplier : 1.0f;
                float dustMult = leader != null ? leader.PotionCrystalDustMultiplier : 1.0f;
                int earnedCrystalDust = 0;
                if (rewardingEnemies > 0)
                {
                    totalGold = Math.Max(1, (int)Math.Round(totalGold * goldMult));
                    earnedCrystalDust = Math.Max(10, (int)Math.Round(18 * rewardingEnemies * dustMult));
                }
                else
                {
                    totalGold = 0;
                }

                // Bônus oficial de Equipamento 6 Tiers na vitória tática (garantido em Chefes da História!)
                var sixTierBonusDrops = rewardingEnemies > 0
                    ? SixTierLootAndShopCatalog.RollBattleSixTierEquipmentDrops(
                        ActivePlanet?.PlanetId ?? "planet_terra_verde",
                        ActivePlanet?.DangerLevel ?? 1,
                        rewardingEnemies,
                        _isStoryBossEncounter,
                        LootRng ?? Rng,
                        luckMult)
                    : new System.Collections.Generic.List<string>();
                foreach (var eqId in sixTierBonusDrops)
                {
                    var eqDef = ItemCatalog.Get(eqId);
                    if (dropToWorldGround)
                    {
                        worldGroundDrops.Add(new RolledDropResult
                        {
                            ItemId = eqId,
                            Quantity = 1,
                            RarityTier = eqDef != null ? eqDef.RarityTier : EquipmentRarityTier.Rare
                        });
                        Log($"✦ Equipamento 6 Tiers caiu no chão: {eqDef?.Name ?? eqId}");
                    }
                    else
                    {
                        TryAddSixTierEquipmentOrOverflow(eqId, eqDef, "✦ Equipamento 6 Tiers obtido: ");
                    }
                }

                if (dropToWorldGround)
                {
                    if (totalGold > 0 || worldGroundDrops.Count > 0)
                        OnWorldMonsterLootDropped?.Invoke(totalGold, worldGroundDrops);
                }
                else
                {
                    Inventory.Gold += totalGold;
                }
                CrystalDust += earnedCrystalDust;
                Story.TotalCombatsWon++;
                MainStoryChroniclesCatalog.NotifyProgress(MainStory, ChronicleStageObjectiveType.WinTacticalBattles, 1);
                SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.WinCombats, 1);
                SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.DefeatMonsters, Math.Max(1, defeatedEnemies));
                DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.WinTacticalBattles, 1);
                DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.DefeatMonsters, Math.Max(1, defeatedEnemies));
                ConsumableAndFoodRules.AdvanceCombatBuffs(PlayerSquad);

                if (_isStoryBossEncounter)
                {
                    Story.BossesDefeated++;
                    MainStory.ChapterBossDefeated = true;
                    MainStory.TotalHordeEnemiesSlainInStory += defeatedEnemies;
                    MainStoryChroniclesCatalog.NotifyProgress(MainStory, ChronicleStageObjectiveType.DefeatChapterBoss, 1);

                    bool clearedScaledHorde =
                        _activeStoryEncounterStance == ChapterConsequenceStance.CompassionBrutalHorde ||
                        _activeStoryEncounterStance == ChapterConsequenceStance.AwakenedThirdWay ||
                        defeatedEnemies >= 5;

                    if (clearedScaledHorde)
                    {
                        MainStory.ChapterHordeCleared = true;
                        var activeCh = MainStoryChroniclesCatalog.GetCurrentChapter(MainStory);
                        string anchorName = activeCh?.AnchorSpec?.AnchorNpcName ?? "os inocentes";
                        Log($"PROVAÇÃO DA HORDA VENCIDA! {defeatedEnemies} monstros abatidos! Você sangrou no tabuleiro e salvou {anchorName}! +{totalGold:N0} SOB · +{earnedCrystalDust} Pó de Estrela!");
                    }
                    else
                    {
                        Log($"CHEFE DA HISTÓRIA DERROTADO! +{totalGold:N0} SOB · +{earnedCrystalDust} Pó de Estrela! Reivindique o Capítulo no painel Missões!");
                    }
                    _isStoryBossEncounter = false;
                    _activeStoryEncounterStance = ChapterConsequenceStance.None;
                }
                else if (Events.IsPirateRaidPending)
                {
                    Events.MarkCurrentEventResolved();
                    Trade.ModifyReputation(ActivePlanet.ControllingFaction, 10);
                    Log($"Invasão Pirata repelida! +{totalGold:N0} SOB · +{earnedCrystalDust} Pó de Estrela e +10 reputação!");
                }
                else
                {
                    Log($"Vitória tática! +{totalGold:N0} SOB · +{earnedCrystalDust} Pó de Estrela obtidos.");
                }

                Combat.EndEncounter();
                CleanupCombatSurvivorsAndPermadeath();
                CurrentMode = GameModeState.FarmAndExplore;
                OnStateChanged?.Invoke();
            }
            else if (Combat.IsDefeat())
            {
                _isStoryBossEncounter = false;
                _activeStoryEncounterStance = ChapterConsequenceStance.None;
                if (Events.IsPirateRaidPending) Events.MarkCurrentEventResolved();

                Combat.EndEncounter();
                HandlePlayerDefeatAndRespawnAtCheckpoint(out _);
            }
        }

        private void CleanupCombatSurvivorsAndPermadeath()
        {
            // Se o soldado morreu permanentemente (passaram-se os 3 rounds sem reviver), ele é removido do esquadrão
            // (garantindo que o Capitão nunca deixe a lista totalmente vazia)
            for (int i = PlayerSquad.Count - 1; i >= 0; i--)
            {
                var u = PlayerSquad[i];
                if (u.IsPermanentlyDead && PlayerSquad.Count > 1)
                {
                    PlayerSquad.RemoveAt(i);
                }
            }
            // Vitória não cura mais (antes quem caiu voltava com 1/3 do HP): caído fica caído até checkpoint/acampamento
            for (int i = 0; i < PlayerSquad.Count; i++)
                ConsumableAndFoodRules.SettleVitalsAfterTacticalVictory(PlayerSquad[i], isLeader: i == 0);
        }

        private void CheckPvPEndConditions()
        {
            if (!Combat.IsActive || CurrentMode != GameModeState.PvPArena || ActivePvPMatch == null || ActivePvPMatch.MatchResolved)
                return;

            bool team1Won = Combat.IsVictory();
            bool team2Won = Combat.IsDefeat();
            if (!team1Won && !team2Won) return;

            ActivePvPMatch.MatchResolved = true;
            bool localWon = ActivePvPMatch.LocalTeamIndex == 1 ? team1Won : team2Won;

            if (ActivePvPMatch.Mode == PvPModeType.LocalHotseat)
            {
                Log(team1Won ? "PvP Local: TIME AZUL venceu o duelo!" : "PvP Local: TIME VERMELHO venceu o duelo!");
            }
            else
            {
                int delta = PvPSystem.UpdateEloAfterMatch(PvPProfile, ActivePvPMatch.OpponentElo, localWon);
                int goldReward = localWon ? 180 : 50;
                int jpReward = localWon ? 75 : 25;
                Inventory.Gold += goldReward;
                foreach (var u in PlayerSquad)
                    ExperienceSystem.GrantJobPoints(u, u.ActiveJob, jpReward);

                string sign = delta >= 0 ? "+" : "";
                Log(localWon
                    ? $"VITÓRIA NO PVP! {sign}{delta} ELO (Atual: {PvPProfile.EloRating} · {PvPProfile.RankTitle}) · +{goldReward:N0} SOB · +{jpReward} JP!"
                    : $"Derrota no PvP ({sign}{delta} ELO, Atual: {PvPProfile.EloRating}). +{goldReward:N0} SOB e +{jpReward} JP de treino.");

                if (ActivePvPMatch.Mode == PvPModeType.OnlineMatch)
                    OnOnlinePvPMatchEnded?.Invoke(localWon);
            }

            CrystalDust += localWon ? 30 : 12;
            SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.CompletePvPMatches, 1);
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.PlayPvPOrTraining, 1);
            ConsumableAndFoodRules.AdvanceCombatBuffs(PlayerSquad);

            Combat.EndEncounter();
            ActivePvPMatch = null;
            CurrentMode = GameModeState.FarmAndExplore;
            OnStateChanged?.Invoke();
        }

        // --- Modo História ---
        public int GetHighestBaseUpgradeLevel()
        {
            int best = 0;
            foreach (BaseModuleType mod in Enum.GetValues(typeof(BaseModuleType)))
                best = Math.Max(best, Upgrades.GetLevel(mod));
            return best;
        }

        public ActionResult ClaimCurrentStoryQuest(string chosenOptionId = null)
        {
            var quest = StoryCampaignCatalog.GetCurrentQuest(Story);
            if (quest == null) return ActionResult.Fail("Campanha já concluída!");

            var (_, _, ready) = StoryCampaignCatalog.GetObjectiveProgress(Story, GetHighestBaseUpgradeLevel());
            if (!ready) return ActionResult.Fail($"Objetivo ainda incompleto: {quest.ObjectiveSummary}");

            int totalGold = quest.RewardGold;
            int totalXp = quest.RewardXp;
            int totalJp = quest.RewardJp;
            string extraMsg = "";

            if (quest.Choices.Count > 0)
            {
                var choice = quest.Choices.Find(c => c.ChoiceId == chosenOptionId) ?? quest.Choices[0];
                totalGold += choice.BonusGold;
                totalXp += choice.BonusXp;
                totalJp += choice.BonusJp;
                if (choice.BonusReputation != 0)
                    Trade.ModifyReputation(ActivePlanet.ControllingFaction, choice.BonusReputation);
                Story.ChosenOptionIds.Add(choice.ChoiceId);
                extraMsg = " " + choice.ResultNarrative;
            }

            Inventory.Gold += totalGold;
            if (!string.IsNullOrEmpty(quest.RewardItemId) && quest.RewardItemQty > 0)
                TryAddItemOrOverflow(quest.RewardItemId, quest.RewardItemQty, out _, out _);

            foreach (var u in PlayerSquad)
                ExperienceSystem.AwardExperience(u, totalXp, totalJp, null);

            Story.CompletedQuestIds.Add(quest.QuestId);
            Story.CurrentQuestIndex++;
            if (Story.CurrentQuestIndex >= StoryCampaignCatalog.Quests.Count)
                Story.CampaignCompleted = true;

            string msg = $"Missão '{quest.ChapterTitle}' concluída! +{totalGold:N0} SOB, +{totalXp} XP/JP.{extraMsg}";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult StartStoryBossEncounter()
        {
            if (CurrentMode != GameModeState.FarmAndExplore)
                return ActionResult.Fail("Saia do combate/mapa atual antes de desafiar o Chefe.");

            var grid = ActiveGrid;
            grid.EnsureChunk(0, 0);
            int armoryBonus = Math.Max(0, Upgrades.ArmoryLabLevel - 1) * 2;
            for (int i = 0; i < PlayerSquad.Count; i++)
            {
                var u = PlayerSquad[i];
                ApplyArmoryFlatBonusPreservingPassives(u, armoryBonus);
                u.Statuses.Clear();
                u.Position = new TileCoord(0 + i, 2);
                u.Facing = Facing4.North;
            }

            var boss = MonsterCatalog.SpawnMonster("story_boss_titan", "void_beetle", 4, new TileCoord(0, 6), SporeMutationTrait.ThermalSkin);
            boss.Name = "Titã Ígneo (CHEFE)";
            boss.BaseMaxHp = 260;
            boss.CurrentHp = 260;
            boss.Facing = Facing4.South;

            var guard1 = MonsterCatalog.SpawnMonster("boss_guard_1", "magma_stalker", 2, new TileCoord(-2, 5), SporeMutationTrait.ArmoredShell);
            var guard2 = MonsterCatalog.SpawnMonster("boss_guard_2", "magma_stalker", 2, new TileCoord(2, 5), SporeMutationTrait.None);

            var participants = new List<CombatUnitState>(PlayerSquad) { boss, guard1, guard2 };
            _isStoryBossEncounter = true;
            Combat = new TacticalCombatEngine(grid, Rng);
            Combat.StartEncounter(participants, Events.CombatElementalMultiplier);
            CurrentMode = GameModeState.TacticalCombat;
            Log("BATALHA DO CHEFE: O Titã Ígneo surgiu! Derrote-o para concluir o Capítulo 4!");
            OnStateChanged?.Invoke();
            return ActionResult.Success("Batalha contra o Chefe iniciada!");
        }

        // --- Modo PvP ---
        public ActionResult StartPvPMatch(
            PvPModeType mode,
            bool balancedLevel10,
            IList<CombatUnitState> opponentSquad = null,
            string matchId = null,
            int localTeamIndex = 1,
            string opponentName = "Rival Estelar",
            int opponentElo = 1000)
        {
            if (CurrentMode == GameModeState.TacticalCombat || CurrentMode == GameModeState.PvPArena)
                return ActionResult.Fail("Já existe uma partida em andamento.");

            var arena = PvPSystem.BuildSymmetricPvPArena(Galaxy.GalaxySeed + Rng.Next(1, 999));
            var participants = PvPSystem.BuildPvPParticipants(PlayerSquad, opponentSquad, balancedLevel10, opponentElo);

            ActivePvPMatch = new PvPMatchContext
            {
                MatchId = matchId ?? $"pvp_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                Mode = mode,
                ArenaGrid = arena,
                LocalTeamIndex = localTeamIndex,
                BalancedRules = balancedLevel10,
                OpponentName = opponentName,
                OpponentElo = opponentElo
            };

            Combat = new TacticalCombatEngine(arena, Rng);
            Combat.StartEncounter(participants, 1.0f);
            CurrentMode = GameModeState.PvPArena;
            _isStoryBossEncounter = false;

            Log($"ARENA PVP ({mode}) iniciada contra {opponentName} (ELO {opponentElo})!");
            OnStateChanged?.Invoke();
            return ActionResult.Success("Arena PvP iniciada!");
        }

        public ActionResult ForfeitPvP()
        {
            if (CurrentMode != GameModeState.PvPArena || ActivePvPMatch == null)
                return ActionResult.Fail("Nenhuma partida PvP ativa.");

            if (ActivePvPMatch.Mode != PvPModeType.LocalHotseat)
            {
                int delta = PvPSystem.UpdateEloAfterMatch(PvPProfile, ActivePvPMatch.OpponentElo, won: false);
                Log($"Partida PvP abandonada ({delta} ELO).");
                if (ActivePvPMatch.Mode == PvPModeType.OnlineMatch)
                    OnOnlinePvPMatchEnded?.Invoke(false);
            }
            else
            {
                Log("Duelo PvP Local encerrado.");
            }

            Combat.EndEncounter();
            ActivePvPMatch = null;
            CurrentMode = GameModeState.FarmAndExplore;
            OnStateChanged?.Invoke();
            return ActionResult.Success("Saiu da Arena PvP.");
        }

        public void ApplyRemotePvPAction(PvPActionPayload payload)
        {
            if (CurrentMode != GameModeState.PvPArena || ActivePvPMatch == null || payload == null) return;
            if (payload.Seq <= ActivePvPMatch.LastProcessedSeq) return;
            ActivePvPMatch.LastProcessedSeq = payload.Seq;

            if (payload.PlayerId == PvPProfile.PlayerId) return;

            var unit = Combat.Units.Find(u => u.UnitId == payload.UnitId && u.IsAlive);
            if (unit == null) return;

            if (payload.ActionType == "move")
            {
                Combat.MoveUnit(unit, new TileCoord(payload.TargetX, payload.TargetZ), out string msg);
                Log("[Online] " + msg);
            }
            else if (payload.ActionType == "skill")
            {
                var reports = Combat.ExecuteSkill(unit, payload.SkillId, new TileCoord(payload.TargetX, payload.TargetZ), out string msg);
                Log("[Online] " + msg);
                foreach (var r in reports)
                {
                    if (r.Hit) Log($"  → {r.TargetId}: {r.FinalAmount} ({r.Arc})");
                }
                CheckPvPEndConditions();
            }
            else if (payload.ActionType == "wait")
            {
                unit.ChargeTime = 40f;
            }
            OnStateChanged?.Invoke();
        }

        // --- Ações da Fazenda & Coleta ---
        public ActionResult PerformFarmTool(string toolId, int tx, int tz, string seedId = "seed_turnip")
        {
            if (CurrentMode != GameModeState.FarmAndExplore)
                return ActionResult.Fail("Disponível apenas no modo Fazenda/Exploração.");
            if (Stamina < 2)
                return ActionResult.Fail("Sem energia! Durma para avançar para o próximo dia.");

            bool ok;
            string msg;

            switch (toolId)
            {
                case "till":
                    ok = FarmingEngine.TillSoil(ActiveGrid, tx, tz, out msg);
                    if (ok) DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CareForFarmOrAnimals, 1);
                    break;
                case "water":
                    ok = FarmingEngine.WaterPlot(ActiveGrid, tx, tz, out msg);
                    if (ok) DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CareForFarmOrAnimals, 1);
                    break;
                case "fertilize":
                    ok = FarmingEngine.FertilizePlot(ActiveGrid, tx, tz, Inventory, out msg);
                    if (ok) DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CareForFarmOrAnimals, 1);
                    break;
                case "plant":
                    ok = FarmingEngine.PlantSeed(ActiveGrid, tx, tz, seedId, Inventory, out msg);
                    if (ok) DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CareForFarmOrAnimals, 1);
                    break;
                case "harvest":
                    ok = FarmingEngine.Harvest(ActiveGrid, tx, tz, Inventory, Upgrades.GreenhouseLevel, Rng, out _, out int amt, out _, out msg);
                    if (ok)
                    {
                        Story.TotalHarvests += amt;
                        MainStoryChroniclesCatalog.NotifyProgress(MainStory, ChronicleStageObjectiveType.HarvestOrGather, amt);
                        SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.HarvestCrops, amt);
                        DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.HarvestCrops, amt);
                    }
                    break;
                case "mine":
                    ok = HarvestResourceNode(tx, tz, out msg);
                    if (ok)
                    {
                        MainStoryChroniclesCatalog.NotifyProgress(MainStory, ChronicleStageObjectiveType.HarvestOrGather, 1);
                        SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.MineResources, 1);
                        DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.MineResources, 1);
                    }
                    break;
                default:
                    return ActionResult.Fail("Ferramenta desconhecida.");
            }

            if (ok)
            {
                Stamina = Math.Max(0, Stamina - 2);
                Log(msg);
                OnStateChanged?.Invoke();
                return ActionResult.Success(msg);
            }
            return ActionResult.Fail(msg);
        }

        private bool HarvestResourceNode(int tx, int tz, out string reason)
        {
            var cell = ActiveGrid.GetTile(tx, tz);

            // Se clicar diretamente na estrutura da Mina (1 mina onde os robôs e seres vão minerar), extrai os recursos do planeta!
            if (cell.Structure != null && cell.Structure.BuildingId == "planetary_mine")
            {
                reason = ResourceMine.MineDirectlyAtFacility(ActivePlanet, Inventory, Rng);
                return true;
            }

            if (cell.ResourceNode == ResourceNodeType.None || cell.ResourceUses <= 0)
            {
                reason = "Nenhum recurso natural neste quadrado.";
                return false;
            }

            string itemId = "ore_iron";
            switch (cell.ResourceNode)
            {
                case ResourceNodeType.CrystalCluster: itemId = "ore_crystal"; break;
                case ResourceNodeType.FallenMeteor: itemId = "ore_meteor"; break;
                case ResourceNodeType.WildHerb: itemId = "seed_turnip"; break;
            }

            if (!Inventory.AddItem(itemId, 1))
            {
                reason = "Inventário cheio.";
                return false;
            }

            // Também concede um dos 3 recursos planetários (Metais, Matéria Orgânica ou Minerais) conforme a disponibilidade do planeta
            if (ActivePlanet.AvailableResources != null && ActivePlanet.AvailableResources.Count > 0)
            {
                var planetRes = ActivePlanet.AvailableResources[Rng.Next(ActivePlanet.AvailableResources.Count)];
                ResourceMine.AddResource(planetRes, 1, Inventory);
            }

            cell.ResourceUses--;
            if (cell.ResourceUses <= 0) cell.ResourceNode = ResourceNodeType.None;

            ActiveGrid.MarkDirty(tx, tz, true);
            var def = ItemCatalog.Get(itemId);
            reason = $"Coletado 1x {def?.Name ?? itemId} (+Recurso Planetário)!";
            return true;
        }

        public ActionResult SleepAndAdvanceDay()
        {
            string place = ActivePlanet != null ? ActivePlanet.PlanetId : "base";
            return RestAtCampOrShip(place, socketName: null);
        }

        /// <summary>
        /// Dorme/descansa no acampamento ou na nave:
        /// - Consome exatamente 12h do Relógio do Sol Central Cósmico (regra oficial).
        /// - Fora da Nave-Mãe, aplica desgaste moderado de Fome &amp; Sede apenas ao personagem principal (índice 0).
        /// - Dentro da Nave-Mãe, não há perda de Fome/Sede durante o descanso.
        /// - Se atravessar virada de 24h, rotaciona automaticamente o estoque do Anão.
        /// - Restaura HP/MP do grupo e grava o ponto de rewind (Checkpoint).
        /// </summary>
        public ActionResult RestAtCampOrShip(string placeLabel, string socketName = null)
        {
            string place = string.IsNullOrWhiteSpace(placeLabel) ? "camp" : placeLabel;
            SurvivalNeedsSystem.EnsureSquadCompanionsSatiated(PlayerSquad, ReserveSquad);
            int daysCrossed = Clock != null ? Clock.SleepHours(GalacticClock.DefaultSleepHours) : 0;

            var sleepSurvival = IsInsideMotherShip
                ? new SurvivalTickReport()
                : SurvivalNeedsSystem.ApplyCosmicHoursDrain(
                    PlayerSquad,
                    GalacticClock.DefaultSleepHours,
                    isSleeping: true);

            if (sleepSurvival.TriggerGameOver)
            {
                EmitSurvivalReportEvents(sleepSurvival);
                return ActionResult.Fail(sleepSurvival.GameOverReason);
            }

            ConsumableAndFoodRules.ApplySleepRecovery(PlayerSquad, place, out _, out string sleepLog);
            RememberCheckpointSnapshot(socketName);
            string clockTag = Clock != null ? Clock.FormatCosmicDateAndTimeCompact() : "Sol Central";
            string rotationNote = daysCrossed > 0 ? " · Nova rotação 24h da Loja do Anão disponível!" : "";
            string fullLog = $"Dormiu {GalacticClock.DefaultSleepHours}h ({clockTag}) — {sleepLog}{rotationNote}";
            Log(fullLog);
            EmitSurvivalReportEvents(sleepSurvival);
            OnStateChanged?.Invoke();
            return ActionResult.Success(fullLog);
        }

        private void HandleNewDay()
        {
            Stamina = MaxStamina;

            foreach (var planet in Galaxy.Planets)
            {
                if (!PlanetGrids.TryGetValue(planet.PlanetId, out var grid)) continue;
                FarmingEngine.AdvanceDay(
                    grid,
                    planet.Biome,
                    Clock.CurrentSeason,
                    Upgrades.GreenhouseLevel,
                    Events.CropGrowthMultiplier,
                    HeroHarvestSpeedMultiplier);
            }

            int prodCount = Livestock.AdvanceDay(
                Upgrades.BarnLevel,
                Inventory,
                Rng,
                Events.CurrentEvent?.EventType == SpecialEventType.BioBloom ? 1.5f : 1.0f);

            int minedCount = (_realtimeMiningDeliveredThisDay || !CanInventoryAcceptAnyMiningResource())
                ? 0
                : ResourceMine.AdvanceDay(Galaxy, Inventory, HeroHarvestSpeedMultiplier);
            _realtimeMiningDeliveredThisDay = false;

            // 1. Consumo Diário de Comida das Tropas (+Tropas = +Comida por Dia)
            string foodLog = BarracksAndFleet.ConsumeDailyTroopFood(PlayerSquad, Inventory, ResourceMine);
            Log(foodLog);

            // 2. Avança 24h do estudo/treinamento das unidades em Academia (24h / 48h / 78h)
            var studyGradLogs = ExperienceSystem.AdvanceStudyHours(PlayerSquad, 24f);
            foreach (var gl in studyGradLogs) Log(gl);

            // 3. Defesa de Planetas Sem Escudo ("coloca tropas ou perde!")
            var defLogs = BarracksAndFleet.EvaluatePlanetaryDefenseWithoutShields(Galaxy, ResourceMine, Inventory, PlayerSquad, PlanetGrids);
            foreach (var dl in defLogs) Log(dl);

            // 4. Embaixada & Radar Galáctico gera reputação diplomática contínua
            if (Upgrades.PlanetaryShieldLevel >= 1)
            {
                Trade.ModifyReputation(ActivePlanet.ControllingFaction, Upgrades.PlanetaryShieldLevel);
            }

            // 5. Buffs de Comida por Dia. HP/MP NÃO recuperam na virada automática do dia — só ao dormir no acampamento ou na nave.
            ConsumableAndFoodRules.AdvanceDayBuffs(PlayerSquad);

            // 5b. Rotação automática de 24h do Sol Central Cósmico para a Loja do Anão (limite 1×/item renovado!)
            if (KoorDwarfMerchant != null && Clock != null)
            {
                int rotatedCount = KoorDwarfMerchant.RotateDailyCuratedStock(Clock.CosmicCycleDay, forceReroll: true);
                if (rotatedCount > 0)
                    Log($"Sol Central Cósmico (Dia {Clock.CosmicCycleDay:00}): O Anão renovou os itens da loja ({rotatedCount} ofertas curadas · limite 1×/item)!");
            }

            Trade.AdvanceDay();
            Trade.RefreshContractBoard(Galaxy, Rng, maxActiveContracts: 5);

            var evOutcome = Events.EvaluateNewDay(
                ActiveGrid,
                Clock,
                Upgrades.PlanetaryShieldLevel,
                ActivePlanet.DangerLevel,
                Rng);

            if (Upgrades.WarpDockLevel >= 2 && Galaxy.Ship.Fuel < Galaxy.Ship.MaxFuel)
                Galaxy.Ship.Fuel++;

            // 6. Renova automaticamente as 5 Missões Diárias de Pó de Estrela no novo dia (respeitando dia UTC quando sincronizado)!
            if (!IsSyncedDailyUtcBoardActiveForToday()
                && DailyMissionSystem.EnsureBoardForDay(DailyMissions, Clock.Day, Galaxy.GalaxySeed))
                Log($"[Missões Diárias] 5 novas tarefas do dia disponíveis (Recompensas em Pó de Estrela · Sequência: {DailyMissions.DailyStreakDays} dia(s))!");

            Log($"Sol Central · Dia {Clock.CosmicCycleDay:00} (Ano {Clock.Year}) — Energia restaurada. Animais: {prodCount} | Mina: +{minedCount} recursos.");
            if (!string.IsNullOrEmpty(evOutcome.LogMessage))
                Log(evOutcome.LogMessage);

            OnStateChanged?.Invoke();
        }

        public ActionResult TryCompleteInterplanetaryContract(string contractId)
        {
            bool ok = Trade.CompleteContract(contractId, ActivePlanet, Inventory, out int dustEarned, out string msg);
            if (ok)
            {
                if (dustEarned > 0) CrystalDust += dustEarned;
                NotifyTradeCompleted(1);
            }
            Log(msg);
            return new ActionResult { Ok = ok, Message = msg };
        }

        public ActionResult TrySignFactionTradePact(FactionId faction)
        {
            bool ok = Trade.SignTradePact(faction, Inventory, out string msg);
            if (ok) OnStateChanged?.Invoke();
            Log(msg);
            return new ActionResult { Ok = ok, Message = msg };
        }

        public ActionResult TryOfferDiplomaticGift(FactionId faction, int sovereignsAmount = 100)
        {
            bool ok = Trade.OfferDiplomaticGift(faction, sovereignsAmount, Inventory, out string msg);
            if (ok) OnStateChanged?.Invoke();
            Log(msg);
            return new ActionResult { Ok = ok, Message = msg };
        }

        public ActionResult StartTacticalSkirmish(bool isRaid = false)
        {
            if (CurrentMode == GameModeState.TacticalCombat || CurrentMode == GameModeState.PvPArena)
                return ActionResult.Fail("Já está em combate.");

            var grid = ActiveGrid;
            grid.EnsureChunk(0, 0);
            grid.EnsureChunk(0, -1);

            int armoryBonus = Math.Max(0, Upgrades.ArmoryLabLevel - 1) * 2;
            HeroWorldX = HeroMapTile.X;
            HeroWorldZ = HeroMapTile.Z;
            for (int i = 0; i < PlayerSquad.Count; i++)
            {
                var u = PlayerSquad[i];
                ApplyArmoryFlatBonusPreservingPassives(u, armoryBonus);
                u.Statuses.Clear();
                u.Position = FindOpenCombatTile(grid, HeroMapTile.X + i, HeroMapTile.Z, new List<CombatUnitState>());
                u.Facing = Facing4.North;
            }

            var participants = new List<CombatUnitState>(PlayerSquad);
            var speciesPool = SpeciesForBiome(ActivePlanet.Biome);
            int enemyCount = ResourceMineSystem.GetDefenderMonsterCount(ActivePlanet.Rarity, ActivePlanet.DangerLevel, isRaid);

            for (int i = 0; i < enemyCount; i++)
            {
                string speciesId = speciesPool[i % speciesPool.Length];
                var spawnPos = FindOpenCombatTile(grid, -4 + i * 3, 7 + (i % 2) * 2, participants);
                var mutation = ActivePlanet.DangerLevel >= 2 && Rng.NextDouble() < 0.45
                    ? (SporeMutationTrait)Rng.Next(1, 5)
                    : SporeMutationTrait.None;

                int monsterLevel = Math.Max(1, ActivePlanet.DangerLevel + (PlayerSquad[0].Level - 1) / 2);
                var monster = MonsterCatalog.SpawnMonster($"enemy_{i + 1}", speciesId, monsterLevel, spawnPos, mutation, ActivePlanet.Biome);
                monster.Facing = Facing4.South;
                participants.Add(monster);
            }

            _isStoryBossEncounter = false;
            Combat = new TacticalCombatEngine(grid, Rng);
            Combat.StartEncounter(participants, Events.CombatElementalMultiplier);
            CurrentMode = GameModeState.TacticalCombat;
            Log($"Combate Tático iniciado em {ActivePlanet.Name} [{ResourceMineSystem.GetRarityDisplayName(ActivePlanet.Rarity)}] ({enemyCount} monstros defendendo)!");
            OnStateChanged?.Invoke();
            return ActionResult.Success("Combate iniciado!");
        }

        private static string[] SpeciesForBiome(PlanetBiome biome)
        {
            switch (biome)
            {
                case PlanetBiome.Crystalline: return new[] { "crystal_crab", "tide_weaver" };
                case PlanetBiome.Volcanic: return new[] { "magma_stalker", "void_beetle" };
                case PlanetBiome.Oceanic: return new[] { "tide_weaver", "slime_sprout" };
                case PlanetBiome.Arid: return new[] { "void_beetle", "crystal_crab" };
                default: return new[] { "slime_sprout", "crystal_crab" };
            }
        }

        private static TileCoord FindOpenCombatTile(WorldGrid3D grid, int startX, int startZ, List<CombatUnitState> occupied)
        {
            for (int radius = 0; radius <= 5; radius++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        var c = new TileCoord(startX + dx, startZ + dz);
                        if (!grid.IsWalkable(c.X, c.Z)) continue;
                        if (occupied.Exists(u => u.Position == c)) continue;
                        return c;
                    }
                }
            }
            return new TileCoord(startX, startZ);
        }

        public ActionResult PlayerMoveUnit(string unitId, TileCoord dest)
        {
            var unit = Combat.Units.Find(u => u.UnitId == unitId && u.IsAlive);
            if (unit == null) return ActionResult.Fail("Unidade não encontrada.");

            if (!CanLocalControlUnit(unit))
                return ActionResult.Fail("Aguarde a vez do outro jogador neste duelo PvP!");

            bool ok = Combat.MoveUnit(unit, dest, out string msg);
            if (!ok) return ActionResult.Fail(msg);

            Log(msg);
            FlushCombatEventLogs();
            var picked = Combat.TryPickupDropAtPosition(unit);
            if (picked != null)
            {
                FlushCombatEventLogs();
                ApplyCollectedBattlefieldDrop(picked, true);
            }
            if (CurrentMode == GameModeState.PvPArena && ActivePvPMatch?.Mode == PvPModeType.OnlineMatch)
            {
                OnLocalPvPActionGenerated?.Invoke(new PvPActionPayload
                {
                    PlayerId = PvPProfile.PlayerId,
                    ActionType = "move",
                    UnitId = unit.UnitId,
                    TargetX = dest.X,
                    TargetZ = dest.Z
                });
            }

            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult PlayerUseSkill(string unitId, string skillId, TileCoord target)
        {
            var unit = Combat.Units.Find(u => u.UnitId == unitId && u.IsAlive);
            if (unit == null) return ActionResult.Fail("Unidade não encontrada.");

            if (!CanLocalControlUnit(unit))
                return ActionResult.Fail("Esta unidade pertence ao adversário!");

            var reports = Combat.ExecuteSkill(unit, skillId, target, out string msg);
            if (reports.Count == 0 && msg.Contains("Aguarde"))
                return ActionResult.Fail(msg);

            SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.CastSkillsOrMagic, 1);
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CastMagicOrSkills, 1);

            Log(msg);
            FlushCombatEventLogs();
            foreach (var r in reports)
            {
                if (r.Hit)
                    Log($"  → {r.TargetId}: {r.FinalAmount} ({r.Arc}, ΔAlt {r.HeightDelta}, +{r.XpEarned}XP/+{r.JpEarned}JP)");
                else
                    Log($"  → {r.TargetId}: Errou!");
            }

            if (CurrentMode == GameModeState.PvPArena && ActivePvPMatch?.Mode == PvPModeType.OnlineMatch)
            {
                OnLocalPvPActionGenerated?.Invoke(new PvPActionPayload
                {
                    PlayerId = PvPProfile.PlayerId,
                    ActionType = "skill",
                    UnitId = unit.UnitId,
                    SkillId = skillId,
                    TargetX = target.X,
                    TargetZ = target.Z
                });
            }

            if (CurrentMode == GameModeState.PvPArena) CheckPvPEndConditions();
            else CheckCombatEndConditions();

            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        private bool CanLocalControlUnit(CombatUnitState unit)
        {
            if (CurrentMode != GameModeState.PvPArena || ActivePvPMatch == null)
                return unit.IsPlayerTeam;

            if (ActivePvPMatch.Mode == PvPModeType.LocalHotseat)
                return true; // P1 e P2 compartilham o controle no mesmo PC

            bool belongsToLocal = (ActivePvPMatch.LocalTeamIndex == 1 && unit.IsPlayerTeam) ||
                                  (ActivePvPMatch.LocalTeamIndex == 2 && !unit.IsPlayerTeam);
            return belongsToLocal;
        }

        public ActionResult MoveHeroFree360(float inputX, float inputZ, float cameraYawDegrees, float dt, float moveSpeed = 4.6f)
        {
            if (CurrentMode != GameModeState.FarmAndExplore)
                return ActionResult.Fail("Movimento livre 360º ativo apenas no modo Exploração/Fazenda.");

            float mag = (float)Math.Sqrt(inputX * inputX + inputZ * inputZ);
            if (mag < 0.001f)
                return ActionResult.Success("Parado.");

            float nx = inputX / mag;
            float nz = inputZ / mag;

            float rad = cameraYawDegrees * (float)(Math.PI / 180.0);
            float sin = (float)Math.Sin(rad);
            float cos = (float)Math.Cos(rad);

            // Frente da câmera = (sin, cos), Direita = (cos, -sin)
            float dirX = sin * nz + cos * nx;
            float dirZ = cos * nz - sin * nx;

            HeroYawDegrees = (float)(Math.Atan2(dirX, dirZ) * (180.0 / Math.PI));
            if (HeroYawDegrees < 0f) HeroYawDegrees += 360f;

            float nextX = HeroWorldX + dirX * moveSpeed * dt;
            float nextZ = HeroWorldZ + dirZ * moveSpeed * dt;

            int candTileX = (int)Math.Round(nextX);
            int currTileZ = (int)Math.Round(HeroWorldZ);
            if (ActiveGrid.IsWalkable(candTileX, currTileZ))
                HeroWorldX = nextX;

            int currTileX = (int)Math.Round(HeroWorldX);
            int candTileZ = (int)Math.Round(nextZ);
            if (ActiveGrid.IsWalkable(currTileX, candTileZ))
                HeroWorldZ = nextZ;

            var snapped = new TileCoord((int)Math.Round(HeroWorldX), (int)Math.Round(HeroWorldZ));
            if (snapped != HeroMapTile)
            {
                int stepX = snapped.X - HeroMapTile.X;
                int stepZ = snapped.Z - HeroMapTile.Z;
                HeroMapTile = snapped;
                HeroFacing = WorldMath.DirectionFromDelta(stepX, stepZ, HeroFacing);
                OnStateChanged?.Invoke();
            }

            return ActionResult.Success($"Hero Pos=({HeroWorldX:0.00}, {HeroWorldZ:0.00}) Tile={HeroMapTile} Yaw={HeroYawDegrees:0}°");
        }

        private bool _orbitalOutcomeApplied;

        private void FlushOrbitalBattleLogs()
        {
            if (ActiveOrbitalBattle == null || ActiveOrbitalBattle.BattleLogs.Count == 0) return;
            foreach (var msg in ActiveOrbitalBattle.BattleLogs)
                Log(msg);
            ActiveOrbitalBattle.BattleLogs.Clear();
        }

        private int ComputeValeriusCommanderRank()
        {
            int heroLv = (PlayerSquad != null && PlayerSquad.Count > 0) ? PlayerSquad[0].Level : 1;
            return Math.Max(1, Math.Min(5, 1 + heroLv / 18));
        }

        private void ApplyOrbitalBattleOutcome()
        {
            if (ActiveOrbitalBattle == null || _orbitalOutcomeApplied || ActiveOrbitalBattle.Phase != OrbitalBattlePhase.Finished)
                return;
            _orbitalOutcomeApplied = true;

            // REGRA ABSOLUTA DE PERMADEATH + HP PERSISTENTE ENTRE BATALHAS:
            // - Morreu (CurrentHp <= 0): IsDestroyed = true PARA SEMPRE (sem Hangar para reviver nave destruída!)
            // - Sobreviveu: mantém EXATAMENTE o HP restante (SurvivingHp = actor.CurrentHp) e acumula Veterania!
            if (Hangar != null && Hangar.CombatShips != null && ActiveOrbitalBattle.Actors != null)
            {
                foreach (var actor in ActiveOrbitalBattle.Actors)
                {
                    if (actor == null || !actor.IsPlayerFleet || actor.IsFlagship || string.IsNullOrEmpty(actor.SourceShipId)) continue;
                    var hShip = Hangar.CombatShips.Find(s => s != null && s.ShipId == actor.SourceShipId);
                    if (hShip == null) continue;

                    if (!actor.IsAlive)
                    {
                        hShip.IsDestroyed = true;
                        hShip.SurvivingHp = 0;
                        Log($"[PERDA PERMANENTE] {hShip.Name} foi destruída no combate cósmico e perdida para sempre!");
                    }
                    else
                    {
                        hShip.SurvivingHp = Math.Max(1, actor.CurrentHp);
                        if (ActiveOrbitalBattle.PlayerVictory)
                            hShip.BattlesWon++;
                    }
                }
            }

            if (ActiveOrbitalBattle.TriggeredEmergencyJump && Hangar != null)
            {
                Hangar.FlagshipStructuralDamagePercent = Math.Min(80, Hangar.FlagshipStructuralDamagePercent + 35);
                Log($"[NAVE-MÃE] Salto de Emergência (20% HP) causou dano estrutural ({Hangar.FlagshipStructuralDamagePercent}%). Repare no Hangar do Planeta Base com Metais + SOB!");
            }

            if (ActiveOrbitalBattle.PlayerVictory)
            {
                var target = ResolveAndRegisterConquestPlanet(ActiveOrbitalBattle.TargetPlanetId);
                if (target != null)
                {
                    target.OrbitalDefenseCleared = true;
                    if (PlanetConquest != null)
                        ClearOrbitalConquestHook(target.PlanetId);
                    else
                        TrySyncClearOrbitWithBackend(target.PlanetId);
                    int bonusCoreGold = ActiveOrbitalBattle.BonusQuantumCoresEarned * 90;
                    int goldReward = 140 + ActiveOrbitalBattle.EnemiesDestroyed * 75 + bonusCoreGold;
                    int salvageMetals = 4 + ActiveOrbitalBattle.EnemiesDestroyed * 2;
                    int salvageMinerals = 2 + ActiveOrbitalBattle.EnemiesDestroyed;
                    if (Inventory != null)
                        Inventory.Gold += goldReward;
                    int orbitalDust = 35 + ActiveOrbitalBattle.EnemiesDestroyed * 12 + ActiveOrbitalBattle.BonusQuantumCoresEarned * 25;
                    CrystalDust += orbitalDust;
                    MainStoryChroniclesCatalog.NotifyProgress(MainStory, ChronicleStageObjectiveType.WinOrbitalBattle, 1);
                    SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.WinOrbitalBattles, 1);
                    if (ResourceMine != null && Inventory != null)
                    {
                        ResourceMine.AddResource(PlanetResourceType.Metals, salvageMetals, Inventory);
                        ResourceMine.AddResource(PlanetResourceType.Minerals, salvageMinerals, Inventory);
                    }
                    Log($"Destroços orbitais coletados: +{goldReward:N0} SOB, +{orbitalDust} Pó de Estrela, +{salvageMetals} Metais, +{salvageMinerals} Minerais! Conquista Planetária de {target.Name} liberada.");
                }
            }
        }

        private bool IsInHangar360Scene()
        {
            if (UnityEngine.Application.isPlaying)
            {
                try
                {
                    var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                    return activeScene.IsValid()
                        && string.Equals(activeScene.name, HangarInteriorGridData.SceneName, StringComparison.OrdinalIgnoreCase);
                }
                catch
                {
                    return false;
                }
            }
            return string.Equals(CurrentSaveSceneName, HangarInteriorGridData.SceneName, StringComparison.OrdinalIgnoreCase);
        }

        private string ResolveHangarRepairPlanetId()
        {
            if (IsInsideMotherShip || IsInHangar360Scene())
                return BarracksAndFleetSystem.MainBasePlanetId;
            string planetId = ActivePlanet != null ? ActivePlanet.PlanetId : BarracksAndFleetSystem.MainBasePlanetId;
            if (BarracksAndFleetSystem.CanConstructBuildingsOnPlanet(planetId, PlanetConquest))
                return BarracksAndFleetSystem.MainBasePlanetId;
            return planetId;
        }

        public ActionResult RepairFlagshipStructuralDamage()
        {
            if (Hangar == null)
                return ActionResult.Fail("Hangar indisponível.");
            string planetId = ResolveHangarRepairPlanetId();
            if (!Hangar.RepairFlagshipHull(planetId, ResourceMine, Inventory, out string msg, PlanetConquest))
                return ActionResult.Fail(msg ?? "Não foi possível reparar a Nave-Mãe.");
            TryAutoPersistActiveCampaignSlot();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult RepairHangarCombatShip(string shipId)
        {
            if (Hangar == null)
                return ActionResult.Fail("Hangar indisponível.");
            string planetId = ResolveHangarRepairPlanetId();
            if (!Hangar.RepairCombatShip(shipId, planetId, ResourceMine, Inventory, out string msg, PlanetConquest))
                return ActionResult.Fail(msg ?? "Não foi possível reparar a nave.");
            TryAutoPersistActiveCampaignSlot();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult RepairEntireFleetInHangar()
        {
            if (Hangar == null)
                return ActionResult.Fail("Hangar indisponível.");
            string planetId = ResolveHangarRepairPlanetId();
            if (!Hangar.RepairEntireFleet(planetId, ResourceMine, Inventory, out string msg, PlanetConquest))
                return ActionResult.Fail(msg ?? "Não foi possível reparar a frota.");
            TryAutoPersistActiveCampaignSlot();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        /// <summary>
        /// Inicia o Combate Cósmico Tático diretamente a partir da órbita no Mapa Espacial 3D (`SpaceFlight3D`).
        /// </summary>
        public ActionResult StartOrbitalCombatFromSpace(string planetId)
        {
            var target = ResolveAndRegisterConquestPlanet(planetId);
            if (target == null) return ActionResult.Fail("Planeta inválido para combate cósmico.");

            IsInsideMotherShip = false;
            KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
            ActiveOrbitalBattle = new OrbitalBattleSimulation(Rng);
            _orbitalOutcomeApplied = false;
            ActiveOrbitalBattle.PrepareBriefing(target, Hangar.CombatShips, 0, ComputeValeriusCommanderRank(), Hangar.FlagshipStructuralDamagePercent);
            CurrentMode = GameModeState.OrbitalCombat;
            FlushOrbitalBattleLogs();
            OnStateChanged?.Invoke();
            return ActionResult.Success($"Combate Cósmico em órbita de {target.Name}! Configure a formação na Ponte do Marechal.");
        }

        public ActionResult TravelToPlanet(string planetId)
        {
            if (CurrentMode == GameModeState.TacticalCombat || CurrentMode == GameModeState.PvPArena || CurrentMode == GameModeState.OrbitalCombat)
                return ActionResult.Fail("Termine a batalha atual antes de iniciar nova viagem.");

            Galaxy.SyncColonyWarpFuelMultiplier(PlanetConquest);
            if (!Galaxy.CanTravelTo(planetId, Upgrades.WarpDockLevel, Upgrades.PlanetaryShieldLevel, ResolvePrimaryHeroLevelForConquest(), out int fuelCost, out string checkReason))
                return ActionResult.Fail(checkReason);

            var target = ResolveAndRegisterConquestPlanet(planetId);
            if (target != null && target.IsColonized && !target.OrbitalDefenseCleared)
            {
                // Planeta colonizado: antes de descer na terra, entra no Combate Orbital de Naves (Briefing do Marechal)!
                IsInsideMotherShip = false;
                KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                Galaxy.Ship.Fuel -= fuelCost;
                ActiveOrbitalBattle = new OrbitalBattleSimulation(Rng);
                _orbitalOutcomeApplied = false;
                ActiveOrbitalBattle.PrepareBriefing(target, Hangar.CombatShips, fuelCost, ComputeValeriusCommanderRank(), Hangar.FlagshipStructuralDamagePercent);
                CurrentMode = GameModeState.OrbitalCombat;
                FlushOrbitalBattleLogs();
                OnStateChanged?.Invoke();
                return ActionResult.Success($"Órbita de {target.Name} alcançada (-{fuelCost} combustível). Configure sua frota como Marechal!");
            }

            return CompletePlanetaryLanding(planetId);
        }

        /// <summary>
        /// Sai da Nave-Mãe rumo a um planeta selecionado no Mapa Estelar (Cockpit):
        /// zera a aba Buy Back do Anão (`ClearBuybackOnLeaveShip()`) e inicia viagem ou pouso direto.
        /// </summary>
        public ActionResult TravelFromMotherShipToPlanet(string planetId)
        {
            string targetId = string.IsNullOrWhiteSpace(planetId)
                ? (ActivePlanet != null ? ActivePlanet.PlanetId : "planet_terra_verde")
                : planetId.Trim();

            if (Galaxy != null && Galaxy.Ship != null &&
                string.Equals(Galaxy.Ship.CurrentPlanetId, targetId, StringComparison.OrdinalIgnoreCase))
            {
                return CompletePlanetaryLanding(targetId);
            }

            return TravelToPlanet(targetId);
        }

        private ActionResult CompletePlanetaryLanding(string planetId)
        {
            if (CurrentMode == GameModeState.OrbitalCombat && PlanetConquest != null)
            {
                if (Galaxy != null)
                    PlanetConquest.EnsureInitializedForGalaxy(Galaxy);
                string cleanLandingId = string.IsNullOrWhiteSpace(planetId) ? string.Empty : planetId.Trim();
                var conquestRec = PlanetConquest.GetRecord(cleanLandingId);
                bool groundWon = conquestRec != null && conquestRec.GroundBattleWon;
                bool isConquered = conquestRec != null && conquestRec.IsConquered;
                bool requiresGroundConquest = TerraNovaFlowRules.MustLaunchConquestBattleFirst(cleanLandingId, groundWon, isConquered)
                    || (IsConquerableRtsPlanet(cleanLandingId) && !groundWon && !isConquered);
                if (requiresGroundConquest)
                {
                    CurrentMode = GameModeState.SpaceFlight3D;
                    var targetPlanet = Galaxy?.GetPlanetOrSecret(cleanLandingId);
                    string targetName = TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(cleanLandingId)
                        ? "Terra Nova"
                        : (targetPlanet != null ? targetPlanet.Name : cleanLandingId);
                    string blockedMsg = $"{targetName} exige vencer a Batalha de Conquista RTS antes de concluir o pouso pela órbita legada.";
                    Log(blockedMsg);
                    OnStateChanged?.Invoke();
                    return ActionResult.Fail(blockedMsg);
                }
            }

            // Regra oficial: saiu da Nave para qualquer planeta -> ZERA completamente a 3ª aba BUY BACK do Anão!
            IsInsideMotherShip = false;
            KoorDwarfMerchant?.ClearBuybackOnLeaveShip();

            if (Galaxy.Ship.CurrentPlanetId != planetId)
            {
                bool ok = Galaxy.TravelTo(planetId, Upgrades.WarpDockLevel, Upgrades.PlanetaryShieldLevel, ResolvePrimaryHeroLevelForConquest(), out string msg);
                if (!ok) return ActionResult.Fail(msg);
            }

            if (!Story.VisitedPlanetIds.Contains(planetId))
                Story.VisitedPlanetIds.Add(planetId);

            MainStoryChroniclesCatalog.NotifyProgress(MainStory, ChronicleStageObjectiveType.VisitWorldPlanet, 1);
            if (planetId != BarracksAndFleetSystem.MainBasePlanetId)
                SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.VisitPlanets, 1);
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.VisitAnyPlanet, 1);

            Clock.SetPlanetaryTimezone(ActivePlanet.PlanetaryTimezoneOffsetHours);
            GetOrCreateGrid(ActivePlanet);
            HeroMapTile = new TileCoord(0, 0);
            HeroWorldX = 0f;
            HeroWorldZ = 0f;
            HeroYawDegrees = 180f;
            CurrentMode = GameModeState.FarmAndExplore;
            string landMsg = $"Pouso concluído em {ActivePlanet.Name} ({ActivePlanet.Biome})!";
            Log(landMsg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(landMsg);
        }

        // --- Hangar, Upgrades/Equipamentos de Nave & Combate Orbital Autônomo (Marechal) ---
        public ActionResult QueueBuildCombatShipInHangar(CombatShipRole role)
        {
            bool ok = Hangar.QueueBuildCombatShip(role, ActivePlanet.PlanetId, ResourceMine, Inventory, out string msg, PlanetConquest);
            if (!ok) return ActionResult.Fail(msg);
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult UpgradeHangarShip(string shipId)
        {
            bool ok = Hangar.UpgradeShip(shipId, ActivePlanet.PlanetId, ResourceMine, Inventory, out string msg, PlanetConquest);
            if (!ok) return ActionResult.Fail(msg);
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult UpgradeHangarFloor()
        {
            bool ok = Hangar.UpgradeHangarFloor(ActivePlanet.PlanetId, ResourceMine, Inventory, out string msg, PlanetConquest);
            if (!ok) return ActionResult.Fail(msg);
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult EquipHangarShipPart(string shipId, string itemId)
        {
            bool ok = Hangar.EquipShipPart(shipId, itemId, Inventory, out string msg);
            if (!ok) return ActionResult.Fail(msg);
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public MothershipLoadoutState GetOrCreateMothershipLoadout()
        {
            if (Hangar == null) Hangar = new HangarFleetManager();
            if (Hangar.MothershipLoadout == null) Hangar.MothershipLoadout = new MothershipLoadoutState();
            MothershipLoadoutSystem.EnsureStarterModulesIfEmpty(Hangar.MothershipLoadout, Inventory);
            return Hangar.MothershipLoadout;
        }

        public PlayableShipDefinition GetActivePilotShip()
        {
            if (Hangar == null) Hangar = new HangarFleetManager();
            return PlayableShipCatalog.GetActiveShip(Hangar);
        }

        public PlayableShipActionResult SelectPilotShip(string shipId)
        {
            if (Hangar == null) Hangar = new HangarFleetManager();
            var res = PlayableShipCatalog.TrySelectShip(Hangar, shipId);
            if (res.Ok)
            {
                TryAutoPersistActiveCampaignSlot();
                Log(res.Message);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        public PlayableShipActionResult UnlockPilotShip(string shipId, bool autoSelect = true)
        {
            if (Hangar == null) Hangar = new HangarFleetManager();
            var res = PlayableShipCatalog.TryUnlockShip(Hangar, ResourceMine, Inventory, shipId, autoSelect, CosmicStory);
            if (res.Ok)
            {
                TryAutoPersistActiveCampaignSlot();
                Log(res.Message);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        public IReadOnlyList<ShipUniqueSkillDefinition> GetActiveShipUniqueSkills()
        {
            var ship = GetActivePilotShip();
            return ShipUniqueSkillCatalog.GetSkillsForShip(ship != null ? ship.ShipId : PlayableShipCatalog.DefaultShipId);
        }

        public List<CraftedBattleFleetShip> GetAllBattleFleetShips()
        {
            if (Hangar == null) Hangar = new HangarFleetManager();
            HangarBattleFleetRules.EnsureInitialized(Hangar);
            return Hangar.BattleFleet;
        }

        public List<CraftedBattleFleetShip> GetDeployedBattleFleet()
        {
            if (Hangar == null) Hangar = new HangarFleetManager();
            return HangarBattleFleetRules.GetDeployedFleet(Hangar);
        }

        public HangarFleetActionResult BuildHangarBattleFleetShip(string shipCatalogId, bool deployImmediately = true, bool devFreeOverride = false)
        {
            if (Hangar == null) Hangar = new HangarFleetManager();
            var res = HangarBattleFleetRules.TryBuildFleetShip(Hangar, ResourceMine, Inventory, shipCatalogId, deployImmediately, devFreeOverride, CosmicStory);
            if (res.Ok)
            {
                TryAutoPersistActiveCampaignSlot();
                Log(res.Message);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        public HangarFleetActionResult ToggleHangarBattleFleetDeploy(string instanceId)
        {
            if (Hangar == null) Hangar = new HangarFleetManager();
            var res = HangarBattleFleetRules.TryToggleDeploy(Hangar, instanceId);
            if (res.Ok)
            {
                TryAutoPersistActiveCampaignSlot();
                Log(res.Message);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        public HangarFleetActionResult CycleHangarBattleFleetWing(string instanceId)
        {
            if (Hangar == null) Hangar = new HangarFleetManager();
            var res = HangarBattleFleetRules.TryCycleWingRole(Hangar, instanceId);
            if (res.Ok)
            {
                Log(res.Message);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        public HangarFleetActionResult UpgradeHangarBattleFleetShip(string instanceId, bool devFreeOverride = false)
        {
            if (Hangar == null) Hangar = new HangarFleetManager();
            var res = HangarBattleFleetRules.TryUpgradeFleetShip(Hangar, ResourceMine, Inventory, instanceId, devFreeOverride);
            if (res.Ok)
            {
                TryAutoPersistActiveCampaignSlot();
                Log(res.Message);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        public HangarFleetActionResult ScrapHangarBattleFleetShip(string instanceId)
        {
            if (Hangar == null) Hangar = new HangarFleetManager();
            var res = HangarBattleFleetRules.TryScrapFleetShip(Hangar, ResourceMine, Inventory, instanceId);
            if (res.Ok)
            {
                TryAutoPersistActiveCampaignSlot();
                Log(res.Message);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        public CosmicStoryCompletionResult CompleteCosmicStoryAct(
            string actId,
            int enemyShipsDestroyed,
            float objectiveIntegrity01 = 1f,
            float durationSeconds = 0f,
            int playerKills = -1,
            bool devOverride = false)
        {
            if (CosmicStory == null) CosmicStory = new CosmicStoryCampaignProgressState();
            if (Hangar == null) Hangar = new HangarFleetManager();
            var res = CosmicStoryCampaignCatalog.CompleteAct(
                CosmicStory,
                Hangar,
                ResourceMine,
                Inventory,
                actId,
                enemyShipsDestroyed,
                dust => CrystalDust += dust,
                devOverride);
            if (res.Ok)
            {
                // Registra batalha sobrevivida somente na 1ª vitória do ato (replays não inflacionam veterania).
                if (res.FirstTimeClear)
                {
                    var deployed = HangarBattleFleetRules.GetDeployedFleet(Hangar);
                    for (int i = 0; i < deployed.Count; i++)
                        deployed[i].BattlesSurvived++;
                }
                string revealedBodyId = Journey != null ? Journey.CompleteCosmicActAndRevealNextPlanet(res.ActId) : string.Empty;
                if (!string.IsNullOrEmpty(revealedBodyId))
                {
                    string revealName = PlayerJourneyProgressState.GetBodyDisplayNamePt(revealedBodyId);
                    string revealNote = string.Equals(revealedBodyId, PlayerJourneyProgressState.MotherShipRadarId, StringComparison.OrdinalIgnoreCase)
                        ? $" {revealName} revelada no Atlas Estelar!"
                        : $" {revealName} revelado no Atlas Estelar — pouse para iniciar a missão inicial!";
                    if (string.IsNullOrEmpty(res.SummaryMessage) || !res.SummaryMessage.Contains(revealName))
                        res.SummaryMessage = (res.SummaryMessage ?? "") + revealNote;
                }
                int resolvedPlayerKills = playerKills >= 0 ? playerKills : enemyShipsDestroyed;
                float clampedIntegrity = float.IsNaN(objectiveIntegrity01) || float.IsInfinity(objectiveIntegrity01)
                    ? 1f
                    : Math.Clamp(objectiveIntegrity01, 0f, 1f);
                float clampedDuration = float.IsNaN(durationSeconds) || float.IsInfinity(durationSeconds)
                    ? 0f
                    : Math.Max(0f, durationSeconds);
                var body = new CosmicActCompleteBody
                {
                    accountId = ActiveAccountId ?? "",
                    actId = res.ActId,
                    enemyShipsDestroyed = Math.Max(0, enemyShipsDestroyed),
                    playerKills = Math.Max(0, resolvedPlayerKills),
                    objectiveIntegrity01 = clampedIntegrity,
                    durationSeconds = clampedDuration
                };
                TrySyncStoryOnline((api, token) => api.CompleteCosmicAct(token, body, blocking: false, null));
                Log(res.SummaryMessage);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        public void NotifyCosmicMissionCompleted(CosmicMissionCompletionEvent evt)
        {
            LastCosmicMissionCompletedEvent = evt;
            if (evt != null && !string.IsNullOrEmpty(evt.StatusSummary))
                Log(evt.StatusSummary);
            OnCosmicMissionCompleted?.Invoke(evt);
        }

        public MothershipComputedStats GetMothershipStats()
        {
            var baseStats = MothershipLoadoutSystem.ComputeStats(GetOrCreateMothershipLoadout());
            return PlayableShipCatalog.ApplyHullModifiers(baseStats, GetActivePilotShip());
        }

        public ActionResult EquipMothershipPart(string itemId)
        {
            var loadout = GetOrCreateMothershipLoadout();
            bool ok = MothershipLoadoutSystem.Equip(loadout, itemId, Inventory, out string msg);
            if (!ok) return ActionResult.Fail(msg);
            if (Journey != null) Journey.MotherShipQuestEquippedShipItem = true;
            TryAutoPersistActiveCampaignSlot();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult UnequipMothershipPart(MothershipSlotType slot)
        {
            var loadout = GetOrCreateMothershipLoadout();
            bool ok = MothershipLoadoutSystem.Unequip(loadout, slot, Inventory, out string msg);
            if (!ok) return ActionResult.Fail(msg);
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult BuyMothershipModule(string itemId)
        {
            bool ok = MothershipLoadoutSystem.BuyShipModule(itemId, Inventory, out string msg);
            if (!ok) return ActionResult.Fail(msg);
            TryAutoPersistActiveCampaignSlot();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ShipForgeActionResult UnlockShipForgeBlueprint(string blueprintOrItemId)
        {
            if (Hangar == null) Hangar = new HangarFleetManager();
            var res = ShipForgeBlueprintSystem.TryUnlockBlueprint(Hangar, Inventory, blueprintOrItemId);
            if (res.Ok)
            {
                TryAutoPersistActiveCampaignSlot();
                Log(res.Message);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        public ShipForgeActionResult RecycleDuplicateShipBlueprint(string blueprintOrItemId)
        {
            if (Hangar == null) Hangar = new HangarFleetManager();
            var res = ShipForgeBlueprintSystem.TryRecycleDuplicateBlueprint(Hangar, ResourceMine, Inventory, blueprintOrItemId);
            if (res.Ok)
            {
                TryAutoPersistActiveCampaignSlot();
                Log(res.Message);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        public ShipForgeActionResult TryRecycleAllDuplicateBlueprintsFromSession()
        {
            if (Hangar == null) Hangar = new HangarFleetManager();
            var res = ShipForgeBlueprintSystem.TryRecycleAllDuplicateBlueprints(Hangar, ResourceMine, Inventory);
            if (res.Ok)
            {
                TryAutoPersistActiveCampaignSlot();
                Log(res.Message);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        public ShipForgeActionResult TrySmeltSpareShipModuleFromSession(string itemId)
        {
            if (Hangar == null) Hangar = new HangarFleetManager();
            var res = ShipForgeBlueprintSystem.TrySmeltSpareShipModule(ResourceMine, Inventory, itemId);
            if (res.Ok)
            {
                TryAutoPersistActiveCampaignSlot();
                Log(res.Message);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        public ShipForgeActionResult ForgeShipModule(string itemId, bool autoEquip = false)
        {
            if (Hangar == null) Hangar = new HangarFleetManager();
            var res = ShipForgeBlueprintSystem.TryCraftShipModule(Hangar, ResourceMine, Inventory, itemId, autoEquip);
            if (res.Ok && autoEquip && Journey != null) Journey.MotherShipQuestEquippedShipItem = true;
            if (res.Ok)
            {
                TryAutoPersistActiveCampaignSlot();
                Log(res.Message);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        public ActionResult ToggleMarshalShip(string shipId)
        {
            bool ok = Hangar.ToggleMarshalAssignment(shipId, out string msg);
            if (!ok) return ActionResult.Fail(msg);
            if (CurrentMode == GameModeState.OrbitalCombat && ActiveOrbitalBattle != null && ActiveOrbitalBattle.Phase == OrbitalBattlePhase.MarshalBriefing)
            {
                var target = ResolveAndRegisterConquestPlanet(ActiveOrbitalBattle.TargetPlanetId);
                if (target != null)
                {
                    ActiveOrbitalBattle.PrepareBriefing(target, Hangar.CombatShips, ActiveOrbitalBattle.FuelSpent, ComputeValeriusCommanderRank(), Hangar.FlagshipStructuralDamagePercent);
                    FlushOrbitalBattleLogs();
                }
            }
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult StartOrbitalSimulation3D()
        {
            if (CurrentMode != GameModeState.OrbitalCombat || ActiveOrbitalBattle == null)
                return ActionResult.Fail("Nenhuma batalha orbital em espera.");
            if (!ActiveOrbitalBattle.StartSimulation())
                return ActionResult.Fail("A simulação já foi iniciada ou finalizada.");
            FlushOrbitalBattleLogs();
            if (ActiveOrbitalBattle.Phase == OrbitalBattlePhase.Finished)
                ApplyOrbitalBattleOutcome();
            OnStateChanged?.Invoke();
            return ActionResult.Success("Simulação 3D orbital iniciada!");
        }

        public ActionResult SkipOrbitalToResult()
        {
            if (CurrentMode != GameModeState.OrbitalCombat || ActiveOrbitalBattle == null)
                return ActionResult.Fail("Nenhuma batalha orbital ativa.");
            ActiveOrbitalBattle.ResolveInstant();
            FlushOrbitalBattleLogs();
            ApplyOrbitalBattleOutcome();
            OnStateChanged?.Invoke();
            return ActionResult.Success(ActiveOrbitalBattle.PlayerVictory ? "Vitória Orbital!" : "Derrota Orbital!");
        }

        public ActionResult ConfirmOrbitalLandingOrRetreat()
        {
            if (CurrentMode != GameModeState.OrbitalCombat || ActiveOrbitalBattle == null)
                return ActionResult.Fail("Nenhuma batalha orbital ativa.");
            if (ActiveOrbitalBattle.Phase != OrbitalBattlePhase.Finished)
                return ActionResult.Fail("Conclua ou pule a batalha orbital primeiro.");

            string targetId = ActiveOrbitalBattle.TargetPlanetId;
            bool won = ActiveOrbitalBattle.PlayerVictory;
            ActiveOrbitalBattle = null;

            if (won)
            {
                // Combustível já foi descontado na decolagem para órbita; realiza pouso direto em terra
                Galaxy.Ship.CurrentPlanetId = targetId;
                return CompletePlanetaryLanding(targetId);
            }

            CurrentMode = GameModeState.FarmAndExplore;
            OnStateChanged?.Invoke();
            return ActionResult.Fail("Frota derrotada na órbita! Retornando sem pousar no planeta.");
        }

        public ActionResult UpgradeBaseModule(BaseModuleType module)
        {
            if (!BarracksAndFleetSystem.CanConstructBuildingsOnPlanet(ActivePlanet.PlanetId, PlanetConquest))
                return ActionResult.Fail("Conquiste este planeta (ou retorne à Base Principal) para construir e evoluir estruturas!");

            bool ok = Upgrades.TryUpgrade(module, Inventory, ResourceMine, out string msg);
            if (ok)
            {
                if (module == BaseModuleType.Silo)
                    RecalculateInventoryMaxWeight();
                BarracksAndFleet?.SyncStructureLevels(Upgrades);
                SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.UpgradeBase, 1);
                DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CollectBaseProduction, 1);
                Log(msg);
                OnStateChanged?.Invoke();
                return ActionResult.Success(msg);
            }
            return ActionResult.Fail(msg);
        }

        public bool StartBaseModuleUpgrade(BaseModuleType module, out string message)
        {
            if (Upgrades == null)
            {
                message = "Sistema de upgrades indisponível.";
                return false;
            }
            if (ActivePlanet == null || !BarracksAndFleetSystem.CanConstructBuildingsOnPlanet(ActivePlanet.PlanetId, PlanetConquest))
            {
                message = "Conquiste este planeta (ou retorne à Base Principal) para construir e evoluir estruturas!";
                return false;
            }

            if (Upgrades.CatchUpOfflineUpgrades(DateTime.UtcNow, Inventory, out var preCompleted) && preCompleted != null && preCompleted.Count > 0)
            {
                HandleCompletedBaseModuleUpgrades(preCompleted, notifyQuests: true, persist: false);
            }

            if (!Upgrades.TryStartUpgrade(module, DateTime.UtcNow, Inventory, ResourceMine, out message))
                return false;

            PersistUpgradeTimerChange();
            Log(message);
            OnStateChanged?.Invoke();
            return true;
        }

        public bool CancelBaseModuleUpgrade(BaseModuleType module, out string message)
        {
            if (Upgrades == null)
            {
                message = "Sistema de upgrades indisponível.";
                return false;
            }

            if (!Upgrades.TryCancelUpgrade(
                module,
                out var canceled,
                out int refundGold,
                out int refundMetals,
                out int refundOrganic,
                out int refundMinerals))
            {
                message = "Nenhuma evolução de módulo em andamento para cancelar.";
                return false;
            }

            if (Inventory != null && refundGold > 0)
                Inventory.Gold += refundGold;
            if (ResourceMine != null)
            {
                if (refundMetals > 0) ResourceMine.AddResource(PlanetResourceType.Metals, refundMetals, Inventory);
                if (refundOrganic > 0) ResourceMine.AddResource(PlanetResourceType.OrganicMatter, refundOrganic, Inventory);
                if (refundMinerals > 0) ResourceMine.AddResource(PlanetResourceType.Minerals, refundMinerals, Inventory);
            }
            else if (Inventory != null)
            {
                if (refundMetals > 0) Inventory.AddItem("res_metals", refundMetals);
                if (refundOrganic > 0) Inventory.AddItem("res_organic", refundOrganic);
                if (refundMinerals > 0) Inventory.AddItem("res_minerals", refundMinerals);
            }

            string modName = BaseUpgradeManager.GetModuleDisplayName(module, LocalizationCatalog.ActiveLanguage);
            int targetLv = canceled != null ? canceled.TargetLevel : Upgrades.GetLevel(module) + 1;
            message = refundOrganic > 0
                ? $"Evolução de {modName} (Nv. {targetLv}) cancelada. Reembolso (75%): +{refundGold:N0} SOB, +{refundMetals} Metais, +{refundOrganic} Orgânicos, +{refundMinerals} Minerais."
                : $"Evolução de {modName} (Nv. {targetLv}) cancelada. Reembolso (75%): +{refundGold:N0} SOB, +{refundMetals} Metais, +{refundMinerals} Minerais.";
            PersistUpgradeTimerChange();
            Log(message);
            OnStateChanged?.Invoke();
            return true;
        }

        public ActionResult QueueTroopInBarracks(TroopOriginKind kind)
        {
            bool ok = BarracksAndFleet.QueueTroopProduction(kind, ActivePlanet.PlanetId, ResourceMine, Inventory, Rng, out string msg, PlanetConquest);
            if (ok)
            {
                Log(msg);
                OnStateChanged?.Invoke();
                return ActionResult.Success(msg);
            }
            return ActionResult.Fail(msg);
        }

        public ActionResult StartUnitClassStudy(string unitId, JobType targetJob)
        {
            var u = FindRosterUnit(unitId);
            if (u == null) return ActionResult.Fail("Soldado não encontrado.");
            bool ok = ExperienceSystem.StartClassStudy(u, targetJob, Rng, out _, out _, out string msg);
            if (ok)
            {
                Log(msg);
                OnStateChanged?.Invoke();
                return ActionResult.Success(msg);
            }
            return ActionResult.Fail(msg);
        }

        public ActionResult BuildStarshipInDock(StarshipClass shipClass)
        {
            bool ok = BarracksAndFleet.BuildStarship(shipClass, ActivePlanet.PlanetId, ResourceMine, Inventory, out string msg, Upgrades.WarpDockLevel, PlanetConquest);
            if (ok)
            {
                Log(msg);
                OnStateChanged?.Invoke();
                return ActionResult.Success(msg);
            }
            return ActionResult.Fail(msg);
        }

        public ActionResult DeployMothershipOutpost(string targetPlanetId)
        {
            bool ok = BarracksAndFleet.DeployMothershipToPlanet(targetPlanetId, Galaxy, Upgrades.WarpDockLevel, out string msg);
            if (ok)
            {
                Log(msg);
                OnStateChanged?.Invoke();
                return ActionResult.Success(msg);
            }
            return ActionResult.Fail(msg);
        }

        public ActionResult DeployWarriorToPlanet(string unitId, string targetPlanetId)
        {
            var u = FindRosterUnit(unitId);
            bool ok = BarracksAndFleet.DeployWarriorToPlanet(u, targetPlanetId, Galaxy, Upgrades.WarpDockLevel, out string msg);
            if (ok)
            {
                Log(msg);
                OnStateChanged?.Invoke();
                return ActionResult.Success(msg);
            }
            return ActionResult.Fail(msg);
        }

        public ActionResult CollectResourcesWithFreighter(string targetPlanetId)
        {
            bool ok = BarracksAndFleet.DispatchResourceShipToCollect(targetPlanetId, Galaxy, ResourceMine, Inventory, Upgrades.WarpDockLevel, out string msg);
            if (ok)
            {
                Log(msg);
                OnStateChanged?.Invoke();
                return ActionResult.Success(msg);
            }
            return ActionResult.Fail(msg);
        }

        public ActionResult RecruitMinerForCurrentPlanet(MinerKind kind)
        {
            bool ok = ResourceMine.RecruitWorker(kind, ActivePlanet.PlanetId, Inventory, out string msg);
            if (ok)
            {
                Log(msg);
                OnStateChanged?.Invoke();
                return ActionResult.Success(msg);
            }
            return ActionResult.Fail(msg);
        }

        public ActionResult UpgradeCurrentPlanetMine()
        {
            bool ok = ResourceMine.UpgradeMine(ActivePlanet.PlanetId, Inventory, out string msg);
            if (ok)
            {
                Log(msg);
                OnStateChanged?.Invoke();
                return ActionResult.Success(msg);
            }
            return ActionResult.Fail(msg);
        }

        // --- Equipamentos, Mochilas (20 / 50 / 150), Cura/Mana & Comidas de Buff ---
        public ActionResult EquipUnitItem(string unitId, string itemId)
        {
            if (CurrentMode == GameModeState.TacticalCombat || CurrentMode == GameModeState.PvPArena)
                return ActionResult.Fail("Troque de equipamentos fora da batalha ativa.");

            var u = FindRosterUnit(unitId);
            bool ok = EquipmentManager.EquipItem(u, itemId, Inventory, out string msg);
            if (!ok) return ActionResult.Fail(msg);
            SyncSquadWeaponMasteryBonuses();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult UnequipUnitSlot(string unitId, EquipmentSlot slot)
        {
            if (CurrentMode == GameModeState.TacticalCombat || CurrentMode == GameModeState.PvPArena)
                return ActionResult.Fail("Desequipe itens fora da batalha ativa.");

            var u = FindRosterUnit(unitId);
            bool ok = EquipmentManager.UnequipSlot(u, slot, Inventory, out string msg);
            if (!ok) return ActionResult.Fail(msg);
            SyncSquadWeaponMasteryBonuses();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult EquipMedicalBackpack(string backpackItemId)
        {
            bool ok = MedicalBackpack.TryEquipBackpack(backpackItemId, Inventory, out string msg);
            if (!ok) return ActionResult.Fail(msg);
            RecalculateInventoryMaxWeight();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult StoreMedicalItemInBackpack(string itemId, int quantity = 1)
        {
            bool ok = MedicalBackpack.TryStoreItem(itemId, quantity, Inventory, out string msg);
            if (!ok) return ActionResult.Fail(msg);
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult UseMedicalItem(string unitId, string itemId)
        {
            // Se o item for uma Poção de Buff, redireciona automaticamente para o Sistema Completo de Buff de Poções!
            if (PotionBuffSystem.IsBuffPotion(itemId))
                return DrinkBuffPotion(unitId, itemId);

            var u = FindRosterUnit(unitId);
            bool inCombat = CurrentMode == GameModeState.TacticalCombat || CurrentMode == GameModeState.PvPArena;
            if (inCombat)
            {
                u = Combat.Units.Find(x => x.UnitId == unitId) ?? u;
                if (u == null) return ActionResult.Fail("Unidade não encontrada.");
                if (!CanLocalControlUnit(u)) return ActionResult.Fail("Você só pode usar itens em suas unidades.");
                if (u.ChargeTime < 100f) return ActionResult.Fail($"Aguarde o CT encher ({(int)u.ChargeTime}%) para usar poção.");
            }

            // Em outros planetas (expedição), exige que a poção esteja carregada dentro da Mochila de Cura (20/50/150)
            bool offBaseExpedition = ActivePlanet.PlanetId != BarracksAndFleetSystem.MainBasePlanetId;
            bool ok = ConsumableAndFoodRules.UseMedicalItem(
                itemId,
                u,
                MedicalBackpack,
                Inventory,
                requireBackpackOnly: offBaseExpedition || inCombat,
                out string msg);

            if (!ok) return ActionResult.Fail(msg);
            if (inCombat && u != null) u.ChargeTime = 0f;
            SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.UseOrDrinkPotions, 1);
            EnsureDailyBoardUpToDate();
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.DrinkOrUsePotions, 1);
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        /// <summary>
        /// 4º PILAR — Sistema Completo de Buff das Poções:
        /// Consome e aplica poções de buff (9 categorias empilháveis, duração em tempo real + combates,
        /// limpeza/imunidade de debuffs, Regen HP/s, Reraise e multiplicadores de XP/JP/Ouro/Pó de Estrela).
        /// </summary>
        public ActionResult DrinkBuffPotion(string unitId, string potionItemId)
        {
            var u = FindRosterUnit(unitId);
            bool inCombat = CurrentMode == GameModeState.TacticalCombat || CurrentMode == GameModeState.PvPArena;
            if (inCombat)
            {
                u = Combat.Units.Find(x => x.UnitId == unitId) ?? u;
                if (u == null) return ActionResult.Fail("Unidade não encontrada.");
                if (!CanLocalControlUnit(u)) return ActionResult.Fail("Você só pode usar poções em suas unidades.");
                if (u.ChargeTime < 100f) return ActionResult.Fail($"Aguarde o CT encher ({(int)u.ChargeTime}%) para beber poção.");
            }

            bool ok = PotionBuffSystem.DrinkBuffPotion(u, potionItemId, MedicalBackpack, Inventory, out string msg);
            if (!ok) return ActionResult.Fail(msg);

            if (inCombat && u != null) u.ChargeTime = 0f;
            SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.UseOrDrinkPotions, 1);
            EnsureDailyBoardUpToDate();
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.DrinkOrUsePotions, 1);

            var potDef = PotionBuffSystem.Get(potionItemId);
            if (potDef != null && u != null)
                OnPotionBuffApplied?.Invoke(u.UnitId, potDef.VfxSkillId);

            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult CastExplorationHealSkill(string casterUnitId, string targetUnitId, string skillId = "skill_first_aid")
        {
            if (CurrentMode == GameModeState.TacticalCombat || CurrentMode == GameModeState.PvPArena)
                return ActionResult.Fail("Em combate, use as habilidades pela barra tática.");

            var caster = FindRosterUnit(casterUnitId);
            if (caster != null && !caster.IsAlive) caster = null;
            var target = FindRosterUnit(targetUnitId);
            if (target != null && !target.IsAlive) target = null;
            if (caster == null || target == null)
                return ActionResult.Fail("Conjurador ou alvo indisponível.");

            var sk = JobCatalog.GetSkill(skillId);
            if (sk == null || !sk.IsHeal)
                return ActionResult.Fail("Esta habilidade não é uma magia de cura.");

            if (!caster.UnlockedSkillIds.Contains(skillId) && skillId != "skill_revive_spark")
                return ActionResult.Fail($"{caster.DisplayNameWithStars} ainda não aprendeu {sk.Name}.");

            int effMp = SkillTreeSystem.GetEffectiveMpCost(caster, skillId, sk.MpCost);
            if (caster.CurrentMp < effMp)
                return ActionResult.Fail("Mana (MP) insuficiente! Recupere dormindo no acampamento ou na nave, ou com uma Poção de Mana.");

            if (target.CurrentHp >= target.MaxHp)
                return ActionResult.Fail($"{target.DisplayNameWithStars} já está com HP completo.");

            caster.CurrentMp -= effMp;
            float rankMult = SkillTreeSystem.GetEffectiveSkillPowerMultiplier(caster, skillId);
            int healAmt = Math.Max(12, (int)Math.Round((caster.EffectiveMag * 1.4f + 15) * sk.PowerMultiplier * rankMult));
            int before = target.CurrentHp;
            target.CurrentHp = Math.Min(target.MaxHp, target.CurrentHp + healAmt);
            string msg = $"{caster.DisplayNameWithStars} conjurou {sk.Name} (-{effMp} MP) e curou +{target.CurrentHp - before} HP em {target.DisplayNameWithStars}!";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult EatFoodBuff(string unitId, string foodItemId)
        {
            var u = FindRosterUnit(unitId);
            bool ok = ConsumableAndFoodRules.EatBuffFood(u, foodItemId, Inventory, out string msg);
            if (!ok) return ActionResult.Fail(msg);
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult DrinkBeverage(string unitId, string drinkItemId)
        {
            var u = FindRosterUnit(unitId);
            bool ok = ConsumableAndFoodRules.DrinkBeverage(u, drinkItemId, Inventory, out string msg);
            if (!ok) return ActionResult.Fail(msg);
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult CraftItem(string recipeId)
        {
            bool ok = CraftingEngine.Craft(recipeId, Inventory, Upgrades.ArmoryLabLevel, ActivePlanet.PlanetId, out string msg);
            if (!ok) return ActionResult.Fail(msg);
            SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.CraftItemsOrPotions, 1);
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CraftItemOrPotion, 1);
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult CookKitchenRecipe(string recipeId, int quantity = 1, KitchenLocation location = KitchenLocation.MotherShipGalley)
        {
            int level = Upgrades != null ? Upgrades.ArmoryLabLevel : 1;
            var res = KitchenCookingSystem.Cook(recipeId, quantity, Inventory, level, location);
            if (!res.Ok) return ActionResult.Fail(res.Message);
            if (res.CookedCount > 0 && Journey != null) Journey.MotherShipQuestCookedFirstDish = true;
            SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.CraftItemsOrPotions, res.CookedCount);
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CraftItemOrPotion, res.CookedCount);
            TryAutoPersistActiveCampaignSlot();
            Log(res.Message);
            OnStateChanged?.Invoke();
            return ActionResult.Success(res.Message);
        }

        public KitchenCookResult CookKitchenRecipeDetailed(
            string recipeId,
            int quantity = 1,
            KitchenLocation location = KitchenLocation.MotherShipGalley,
            Func<float> rng01 = null)
        {
            int level = Upgrades != null ? Upgrades.ArmoryLabLevel : 1;
            var res = KitchenCookingSystem.CookWithOutcome(recipeId, quantity, Inventory, level, location, rng01);
            if (res.CookedCount > 0)
            {
                if (Journey != null) Journey.MotherShipQuestCookedFirstDish = true;
                SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.CraftItemsOrPotions, res.CookedCount);
                DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CraftItemOrPotion, res.CookedCount);
            }
            if (res.Ok || res.IsQualityFailure)
            {
                TryAutoPersistActiveCampaignSlot();
                Log(res.Message);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        public ActionResult CookAndServeKitchenRecipe(string recipeId, string unitId, KitchenLocation location = KitchenLocation.MotherShipGalley)
        {
            var u = PlayerSquad.Find(x => x.UnitId == unitId) ?? (PlayerSquad.Count > 0 ? PlayerSquad[0] : null);
            int level = Upgrades != null ? Upgrades.ArmoryLabLevel : 1;
            var res = KitchenCookingSystem.CookAndServe(recipeId, u, Inventory, level, location);
            if (!res.Ok) return ActionResult.Fail(res.Message);
            SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.CraftItemsOrPotions, res.CookedCount);
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CraftItemOrPotion, res.CookedCount);
            TryAutoPersistActiveCampaignSlot();
            Log(res.Message);
            OnStateChanged?.Invoke();
            return ActionResult.Success(res.Message);
        }

        public KitchenCookResult CookAndServeKitchenRecipeDetailed(
            string recipeId,
            string unitId,
            KitchenLocation location = KitchenLocation.MotherShipGalley,
            Func<float> rng01 = null)
        {
            var u = PlayerSquad.Find(x => x.UnitId == unitId) ?? (PlayerSquad.Count > 0 ? PlayerSquad[0] : null);
            int level = Upgrades != null ? Upgrades.ArmoryLabLevel : 1;
            var res = KitchenCookingSystem.CookAndServeWithOutcome(recipeId, u, Inventory, level, location, rng01);
            if (res.CookedCount > 0)
            {
                SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.CraftItemsOrPotions, res.CookedCount);
                DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CraftItemOrPotion, res.CookedCount);
            }
            if (res.Ok || res.IsQualityFailure)
            {
                TryAutoPersistActiveCampaignSlot();
                Log(res.Message);
                OnStateChanged?.Invoke();
            }
            return res;
        }

        public ActionResult BuyKitchenIngredient(string itemId, int quantity = 1)
        {
            if (!KitchenCookingSystem.BuyPantryIngredient(itemId, quantity, Inventory, out string msg))
                return ActionResult.Fail(msg);
            TryAutoPersistActiveCampaignSlot();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public void NotifyTradeCompleted(int count = 1)
        {
            if (count <= 0) return;
            Story.TotalTradesCompleted += count;
            SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.CompleteTrades, count);
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CompleteTrade, count);
            TryAutoPersistActiveCampaignSlot();
            OnStateChanged?.Invoke();
        }

        // =========================================================================
        // 1º PILAR — MISSÃO PRINCIPAL HISTÓRIA (CRÔNICAS DE ANU: A ESPIRAL DA BORBOLETA)
        // Espinha Linear Única + 7 Fragmentos da Espada + Peso Real (Horda Brutal vs Memorial)
        // =========================================================================
        public ActionResult SelectMainStoryStance(ChapterConsequenceStance stance)
        {
            var ch = MainStoryChroniclesCatalog.GetCurrentChapter(MainStory);
            if (ch == null) return ActionResult.Fail("Todas as Crônicas de ANU já foram concluídas!");
            if (ch.AnchorSpec == null)
                return ActionResult.Fail($"O {ch.ActLabel} é um ato de fechamento sem dilema de horda.");
            if (stance == ChapterConsequenceStance.None)
                return ActionResult.Fail("Selecione uma postura válida (Atalho, Provação da Compaixão ou Terceira Via).");

            if (!MainStory.ChapterPuzzleSolved && HasSolvedWorldEnigmaForChapter(ch.ChapterIndex))
                MainStory.ChapterPuzzleSolved = true;

            if (stance == ChapterConsequenceStance.AwakenedThirdWay && !MainStory.ChapterPuzzleSolved)
            {
                if (ch.ChapterIndex == 1)
                    return ActionResult.Fail($"Resolva primeiro o Enigma Integrado ('{ch.PuzzleTitle}') na fase 3D (Cenário B · Caverna dos 4 Pilares) para despertar a Terceira Via!");
                return ActionResult.Fail($"Resolva primeiro o Enigma Integrado ('{ch.PuzzleTitle}') na fase 3D de {ch.WorldName} para despertar a Terceira Via!");
            }

            // Evita burlar a horda/formação tática vencendo uma luta fraca antes de trocar para Horda Brutal ou Terceira Via
            if ((stance == ChapterConsequenceStance.CompassionBrutalHorde || stance == ChapterConsequenceStance.AwakenedThirdWay) &&
                MainStory.SelectedChapterStance != stance)
            {
                MainStory.ChapterHordeCleared = false;
            }

            MainStory.SelectedChapterStance = stance;
            int enemyCount = MainStoryChroniclesCatalog.GetExpectedEncounterEnemyCount(ch, stance);
            string msg;
            switch (stance)
            {
                case ChapterConsequenceStance.ShortcutAtCost:
                    msg = $"[{ch.ActLabel}] Postura ATALHO selecionada (1.0× · {enemyCount} inimigos). AVISO: {ch.AnchorSpec.AnchorNpcName} será sacrificado(a) e gravado(a) no Memorial de ANU!";
                    break;
                case ChapterConsequenceStance.CompassionBrutalHorde:
                    msg = $"[{ch.ActLabel}] PROVAÇÃO DA COMPAIXÃO ATIVADA! Horda Brutal {ch.AnchorSpec.HordeEnemyMultiplier:0.0}× ({enemyCount} monstros + Chefe em Fúria) para salvar {ch.AnchorSpec.AnchorNpcName}!";
                    break;
                default:
                    msg = $"[{ch.ActLabel}] TERCEIRA VIA DESPERTADA! Enfrente a formação tática ({enemyCount} inimigos) usando o Enigma '{ch.PuzzleTitle}' para salvar {ch.AnchorSpec.AnchorNpcName}!";
                    break;
            }
            var stancePayload = StoryBackendApiClient.BuildCurrentChapterPayload(this);
            TrySyncStoryOnline((api, token) => api.SelectStanceDetailed(token, stancePayload, blocking: false, null));
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult ChooseChapter2BearerIdentity(bool playAsAngelicaSolis)
        {
            MainStory.SovereignSacrificeOccurred = true;
            MainStory.PlayAsAngelicaSolisBearer = playAsAngelicaSolis;
            MainStory.ActiveBearerName = MainStory.GetEffectiveBearerDisplayName();

            string msg = playAsAngelicaSolis
                ? "SACRIFÍCIO SOBERANO: Angelica Solis assumiu definitivamente como [Portador], herdando 100% da Espada do Destino, do Anel Dimensional e do seu inventário!"
                : $"SACRIFÍCIO SOBERANO: {MainStory.ProtagonistCustomName} segue como [Portador], carregando a Chama Solar de Angelica Solis até o Coração de ANU!";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public bool HasSolvedWorldEnigmaForChapter(int chapterIndex)
        {
            switch (chapterIndex)
            {
                case 1:
                    return (Chapter01Trilogy != null && (Chapter01Trilogy.CenarioBPillarPuzzleSolved || Chapter01Trilogy.CenarioBCrystalBridgeMaterialized))
                        || (Chapter01 != null && (Chapter01.PillarPuzzleSolved || Chapter01.Fragment1Collected));
                case 2:
                    return PlanetDiscover.Core.VaelMora.VaelMoraProgress.FromSaveString(VaelMoraProgressSerialized).TempleSolved;
                case 3:
                    return PlanetDiscover.Core.FerrumIX.FerrumIXProgress.FromSaveString(FerrumIXProgressSerialized).PressureGridSolved
                        || IsPhaseEnigmaSolved(PlanetDiscover.Core.FerrumIX.FerrumManometerEnigma.SolvedFlagId);
                case 4:
                    return PlanetDiscover.Core.NoZero.NoZeroProgress.FromSaveString(NoZeroProgressSerialized).SymphonySolved
                        || IsPhaseEnigmaSolved(PlanetDiscover.Core.NoZero.NoZeroHarmonicEnigma.SolvedFlagId);
                case 5:
                    return PlanetDiscover.Core.MiragemDeVidro.MiragemProgress.FromSaveString(MiragemProgressSerialized).ChessPuzzleSolved
                        || IsPhaseEnigmaSolved(PlanetDiscover.Core.MiragemDeVidro.MiragemCausalChessEnigma.SolvedFlagId);
                case 6:
                    return PlanetDiscover.Core.SelvaVyr.SelvaVyrProgress.FromSaveString(SelvaVyrProgressSerialized).CanopyBreathSolved
                        || IsPhaseEnigmaSolved(PlanetDiscover.Core.SelvaVyr.SelvaVyrPollinationEnigma.SolvedFlagId);
                case 7:
                    return PlanetDiscover.Core.FendaDestrocos.FendaDestrocosProgress.FromSaveString(FendaDestrocosProgressSerialized).RealityAnchorsSolved
                        || IsPhaseEnigmaSolved("fenda_reality_anchors_enigma");
                case 8:
                    return PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoProgress.FromSaveString(EclipsePerpetuoProgressSerialized).BalanceEnigmaSolved
                        || IsPhaseEnigmaSolved("eclipse_polarity_balance_enigma");
                case 9:
                    return PlanetDiscover.Core.MarDeNevoa.MarDeNevoaProgress.FromSaveString(MarDeNevoaProgressSerialized).GravitySextantSolved
                        || IsPhaseEnigmaSolved("mar_nevoa_gravity_sextant_enigma");
                case 10:
                    return PlanetDiscover.Core.CoracaoAnu.CoracaoAnuProgress.FromSaveString(CoracaoAnuProgressSerialized).ThreeVisionsSolved
                        || IsPhaseEnigmaSolved("coracao_anu_three_visions_enigma");
                default:
                    return true;
            }
        }

        public ActionResult SolveCurrentMainStoryPuzzle()
        {
            var ch = MainStoryChroniclesCatalog.GetCurrentChapter(MainStory);
            if (ch == null) return ActionResult.Fail("Todas as Crônicas de ANU já foram concluídas!");
            if (string.IsNullOrEmpty(ch.PuzzleTitle))
                return ActionResult.Fail($"O {ch.ActLabel} não possui enigma integrado.");

            // Em produção (PlayMode), não permite pular enigmas de fases 3D ainda não resolvidos via aba Missões.
            // Em testes EditMode (!Application.isPlaying), preserva o fluxo unitário direto.
            if (UnityEngine.Application.isPlaying
                && ch.ChapterIndex >= 1 && ch.ChapterIndex <= 10
                && !MainStory.ChapterPuzzleSolved
                && !HasSolvedWorldEnigmaForChapter(ch.ChapterIndex))
            {
                if (ch.ChapterIndex == 1)
                    return ActionResult.Fail("Resolva o enigma 'Símbolos dos Pilares' na fase 3D (Cenário B · Caverna dos 4 Pilares: 1º NE → 2º SE → 3º NW → 4º SW · C · ◇ · ^^ · C*) antes de liberar a Terceira Via!");
                return ActionResult.Fail($"Resolva o enigma '{ch.PuzzleTitle}' diretamente na fase 3D de {ch.WorldName} antes de liberar a Terceira Via!");
            }

            MainStory.ChapterPuzzleSolved = true;
            if (ch.ObjectiveType == ChronicleStageObjectiveType.SolveChapterPuzzle ||
                ch.ObjectiveType == ChronicleStageObjectiveType.VisitWorldPlanet ||
                ch.ObjectiveType == ChronicleStageObjectiveType.UpgradeColonyOrShip)
            {
                MainStory.CurrentChapterProgress = Math.Max(MainStory.CurrentChapterProgress, ch.RequiredCount);
            }

            var puzzlePayload = StoryBackendApiClient.BuildCurrentChapterPayload(this);
            TrySyncStoryOnline((api, token) => api.SyncChapterDetailed(token, puzzlePayload, blocking: false, null));

            string msg = $"[{ch.ActLabel}] Enigma '{ch.PuzzleTitle}' resolvido em {ch.WorldName}! A Terceira Via foi liberada para o dilema deste capítulo.";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public void SyncMainStoryChapterOnline()
        {
            var puzzlePayload = StoryBackendApiClient.BuildCurrentChapterPayload(this);
            TrySyncStoryOnline((api, token) => api.SyncChapterDetailed(token, puzzlePayload, blocking: false, null));
        }

        public ActionResult StartCurrentMainStoryBossEncounter()
        {
            var ch = MainStoryChroniclesCatalog.GetCurrentChapter(MainStory);
            if (ch == null) return ActionResult.Fail("Crônicas de ANU já concluídas!");
            if (CurrentMode != GameModeState.FarmAndExplore)
                return ActionResult.Fail("Saia do combate/mapa atual antes de iniciar o confronto do capítulo.");

            var spec = ch.AnchorSpec;
            var stance = MainStory.SelectedChapterStance;
            if (spec == null)
                return StartStoryBossEncounter();

            var grid = ActiveGrid;
            grid.EnsureChunk(0, 0);
            grid.EnsureChunk(-1, 0);
            grid.EnsureChunk(0, 1);

            int armoryBonus = Math.Max(0, Upgrades.ArmoryLabLevel - 1) * 2;
            for (int i = 0; i < PlayerSquad.Count; i++)
            {
                var u = PlayerSquad[i];
                ApplyArmoryFlatBonusPreservingPassives(u, armoryBonus);
                u.Statuses.Clear();
                u.Position = new TileCoord(-1 + i, 2);
                u.Facing = Facing4.North;
            }

            bool isBrutalHorde = stance == ChapterConsequenceStance.CompassionBrutalHorde;
            bool isThirdWay = stance == ChapterConsequenceStance.AwakenedThirdWay;
            int totalEnemyTarget = MainStoryChroniclesCatalog.GetExpectedEncounterEnemyCount(ch, stance);

            string bossSpecies = MonsterCatalog.Species.ContainsKey(spec.ChapterBossSpeciesId)
                ? spec.ChapterBossSpeciesId
                : "void_beetle";
            string minionSpecies = MonsterCatalog.Species.ContainsKey(spec.HordeMinionSpeciesId)
                ? spec.HordeMinionSpeciesId
                : "magma_stalker";

            int bossLevel = spec.EncounterBaseLevel + (isBrutalHorde ? 2 : (isThirdWay ? 1 : 0));
            var boss = MonsterCatalog.SpawnMonster(
                $"story_boss_ch{ch.ChapterIndex}",
                bossSpecies,
                bossLevel,
                new TileCoord(0, 6),
                isBrutalHorde ? SporeMutationTrait.ThermalSkin : SporeMutationTrait.ArmoredShell);

            float bossHpMult = isBrutalHorde ? spec.EnragedBossHpMultiplier : (isThirdWay ? 1.25f : 1.0f);
            boss.Name = isBrutalHorde
                ? $"{spec.ChapterBossName} [FÚRIA DA HORDA]"
                : $"{spec.ChapterBossName} (CHEFE)";
            boss.BaseMaxHp = Math.Max(180, (int)Math.Round(spec.BossBaseHp * bossHpMult));
            boss.CurrentHp = boss.BaseMaxHp;
            if (isBrutalHorde)
                boss.BonusFlatAtk += spec.EnragedBossAtkBonus;
            boss.Facing = Facing4.South;

            var participants = new List<CombatUnitState>(PlayerSquad) { boss };

            // Posições táticas distribuídas em 2–3 fileiras para comportar até 10 monstros sem sobreposição
            var spawnOffsets = new[]
            {
                new TileCoord(-2, 5), new TileCoord(2, 5),
                new TileCoord(-3, 6), new TileCoord(3, 6),
                new TileCoord(-1, 7), new TileCoord(1, 7),
                new TileCoord(-3, 7), new TileCoord(3, 7),
                new TileCoord(0, 8),  new TileCoord(-2, 8),
                new TileCoord(2, 8),  new TileCoord(-4, 6)
            };
            var traits = new[]
            {
                SporeMutationTrait.ArmoredShell,
                SporeMutationTrait.ToxicGlands,
                SporeMutationTrait.ThermalSkin,
                SporeMutationTrait.WingedJump
            };

            int minionCount = Math.Max(2, totalEnemyTarget - 1);
            for (int m = 0; m < minionCount; m++)
            {
                TileCoord pos = spawnOffsets[m % spawnOffsets.Length];
                var trait = isBrutalHorde ? traits[m % traits.Length] : (m == 0 ? SporeMutationTrait.ArmoredShell : SporeMutationTrait.None);
                int mLvl = Math.Max(1, spec.EncounterBaseLevel - 1 + (isBrutalHorde && m >= 4 ? 1 : 0));
                var mob = MonsterCatalog.SpawnMonster(
                    $"story_ch{ch.ChapterIndex}_mob_{m + 1}",
                    minionSpecies,
                    mLvl,
                    pos,
                    trait);
                mob.Name = isBrutalHorde
                    ? $"Horda de {ch.WorldName.Split('(')[0].Trim()} #{m + 1}"
                    : $"Guarda de {spec.ChapterBossName} #{m + 1}";
                mob.Facing = Facing4.South;
                participants.Add(mob);
            }

            _isStoryBossEncounter = true;
            _activeStoryEncounterStance = stance;
            Combat = new TacticalCombatEngine(grid, Rng);
            Combat.StartEncounter(participants, Events.CombatElementalMultiplier);
            CurrentMode = GameModeState.TacticalCombat;

            string banner = isBrutalHorde
                ? $"[{ch.ActLabel} · HORDA BRUTAL {spec.HordeEnemyMultiplier:0.0}×] {participants.Count - PlayerSquad.Count} inimigos cercam {spec.AnchorNpcName}! Sobreviva e vença!"
                : isThirdWay
                    ? $"[{ch.ActLabel} · TERCEIRA VIA 1.6×] {participants.Count - PlayerSquad.Count} guardiões de elite bloqueiam o plano do Enigma '{ch.PuzzleTitle}'!"
                    : $"[{ch.ActLabel} · CONFRONTO PADRÃO 1.0×] {spec.ChapterBossName} e sua guarda surgem em {ch.WorldName}!";
            Log(banner);
            OnStateChanged?.Invoke();
            return ActionResult.Success(banner);
        }

        public ActionResult ClaimCurrentMainStoryChapter(string cosmeticOrChoiceArg = null)
        {
            var ch = MainStoryChroniclesCatalog.GetCurrentChapter(MainStory);
            if (ch == null) return ActionResult.Fail("Todas as Crônicas de ANU já foram concluídas!");

            // Se há Dilema de Peso Real neste capítulo e o jogador ainda não escolheu a postura:
            if (ch.AnchorSpec != null && MainStory.SelectedChapterStance == ChapterConsequenceStance.None)
            {
                if (string.Equals(cosmeticOrChoiceArg, "shortcut", StringComparison.OrdinalIgnoreCase))
                {
                    MainStory.SelectedChapterStance = ChapterConsequenceStance.ShortcutAtCost;
                }
                else
                {
                    return ActionResult.Fail($"Escolha primeiro sua postura no Dilema de Peso Real ({ch.AnchorSpec.AnchorNpcName}) antes de concluir o {ch.ActLabel}!");
                }
            }

            var (_, _, ready) = MainStoryChroniclesCatalog.GetChapterProgress(MainStory, GetHighestBaseUpgradeLevel(), Story.VisitedPlanetIds);
            if (!ready)
            {
                if (MainStoryChroniclesCatalog.RequiresBrutalHordeOrTacticalClear(MainStory, ch) && !MainStory.ChapterHordeCleared)
                {
                    int expectedEnemies = MainStoryChroniclesCatalog.GetExpectedEncounterEnemyCount(ch, MainStory.SelectedChapterStance);
                    return ActionResult.Fail($"Você escolheu salvar {ch.AnchorSpec.AnchorNpcName}! Vença primeiro a Batalha de Horda ({expectedEnemies} monstros) para provar sua compaixão!");
                }
                return ActionResult.Fail($"Objetivo do {ch.ActLabel} ainda incompleto: {ch.ObjectiveSummary}");
            }

            CombatUnitState leader = PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
            float xpMult = leader != null ? leader.PotionXpMultiplier : 1.0f;
            float jpMult = leader != null ? leader.PotionJpMultiplier : 1.0f;
            float goldMult = leader != null ? leader.PotionGoldMultiplier : 1.0f;
            float dustMult = leader != null ? leader.PotionCrystalDustMultiplier : 1.0f;

            int gold = ch.RewardGold;
            int dust = ch.RewardCrystalDust;
            int xp = ch.RewardXp;
            int jp = ch.RewardJp;
            string consequenceNote = "";

            // 1. Resolve o Destino Permanente do Personagem-Âncora (idempotente) e paga o bônus de dilema uma única vez
            var stance = MainStory.SelectedChapterStance;
            if (ch.AnchorSpec != null)
            {
                var spec = ch.AnchorSpec;
                bool alreadyResolvedFate = MainStory != null && (
                    (MainStory.SavedAnchorNpcs != null && MainStory.SavedAnchorNpcs.Exists(r => r != null && string.Equals(r.ChapterId, ch.ChapterId, StringComparison.OrdinalIgnoreCase)))
                    || (MainStory.FallenAnchorMemorial != null && MainStory.FallenAnchorMemorial.Exists(r => r != null && string.Equals(r.ChapterId, ch.ChapterId, StringComparison.OrdinalIgnoreCase))));
                // Para Cap. 3–10, saves legados já podem ter pago o bônus na cena 3D e gravado o destino do âncora antes desta trava existir.
                bool payDilemmaBonus = TryMarkDilemmaRewardPaid(ch.ChapterIndex) && !(ch.ChapterIndex >= 3 && alreadyResolvedFate);
                MainStoryChroniclesCatalog.RecordAnchorFateAndLesson(MainStory, ch.ChapterIndex, stance);

                if (stance == ChapterConsequenceStance.CompassionBrutalHorde)
                {
                    if (payDilemmaBonus) dust += spec.CompassionBonusCrystalDust;
                    consequenceNote = $" [VIDA SALVA: {spec.AnchorNpcName} viverá no Porto Livre!]";
                }
                else if (stance == ChapterConsequenceStance.AwakenedThirdWay)
                {
                    if (payDilemmaBonus) dust += spec.ThirdWayBonusCrystalDust;
                    consequenceNote = $" [TERCEIRA VIA · VIDA SALVA: {spec.AnchorNpcName} sobreviveu com maestria!]";
                }
                else
                {
                    // ShortcutAtCost: lucro imediato, mas o Personagem-Âncora MORRE permanentemente!
                    if (payDilemmaBonus)
                    {
                        gold += spec.ShortcutBonusGold;
                        xp += spec.ShortcutBonusXp;
                        jp += spec.ShortcutBonusJp;
                    }
                    consequenceNote = $" [MEMORIAL DE ANU — CICATRIZ PERMANENTE: {spec.AnchorNpcName} morreu no atalho.]";
                }
            }

            // 2. Assinatura Cosmética Expressiva / Monumento Final do Epílogo (IDs canônicos mon_*)
            string canonicalMonumentId = "";
            if (ch.CosmeticChoices != null && ch.CosmeticChoices.Count > 0)
            {
                string requestedNormalized = NormalizeCanonicalMonumentId(cosmeticOrChoiceArg);
                var cos = ch.CosmeticChoices.Find(c =>
                    string.Equals(c.OptionId, cosmeticOrChoiceArg, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(requestedNormalized) &&
                     string.Equals(NormalizeCanonicalMonumentId(c.OptionId), requestedNormalized, StringComparison.OrdinalIgnoreCase)))
                    ?? ch.CosmeticChoices[0];
                string storedOptionId = cos.Category == "EpilogueMonument"
                    ? NormalizeCanonicalMonumentId(cos.OptionId)
                    : cos.OptionId;
                if (!MainStory.UnlockedCosmeticSignatures.Contains(storedOptionId))
                    MainStory.UnlockedCosmeticSignatures.Add(storedOptionId);
                if (cos.Category == "EpilogueMonument")
                {
                    canonicalMonumentId = storedOptionId;
                    MainStory.EpilogueMonumentId = storedOptionId;
                }
            }

            // 3. Recompensas com multiplicadores ativos de Poções
            gold = Math.Max(1, (int)Math.Round(gold * goldMult));
            dust = Math.Max(1, (int)Math.Round(dust * dustMult));
            xp = Math.Max(1, (int)Math.Round(xp * xpMult));
            jp = Math.Max(1, (int)Math.Round(jp * jpMult));

            if (!MainStory.CompletedChapterIds.Contains(ch.ChapterId))
                MainStory.CompletedChapterIds.Add(ch.ChapterId);

            if (Inventory != null)
                Inventory.Gold += gold;
            CrystalDust += dust;
            if (!string.IsNullOrEmpty(ch.RewardItemId) && ch.RewardItemQty > 0)
                TryAddItemOrOverflow(ch.RewardItemId, ch.RewardItemQty, out _, out _);

            foreach (var u in PlayerSquad)
                ExperienceSystem.AwardExperience(u, xp, jp, null);

            string unlockExtra = "";

            // 4. Encaixe dos 7 Fragmentos da Espada do Destino
            if (ch.GrantsSwordFragmentNumber > 0)
            {
                if (MainStory.SwordFragmentsCollected < ch.GrantsSwordFragmentNumber)
                    MainStory.SwordFragmentsCollected = ch.GrantsSwordFragmentNumber;
                if (!string.IsNullOrEmpty(ch.SwordFragmentName) &&
                    !MainStory.CollectedSwordFragmentNames.Contains(ch.SwordFragmentName))
                    MainStory.CollectedSwordFragmentNames.Add(ch.SwordFragmentName);
                unlockExtra += $" [ESPADA DO DESTINO: {MainStory.SwordFragmentsCollected}/{MainStoryChroniclesCatalog.TotalSwordFragments} — {ch.SwordFragmentName}]";
                // O fragmento vira o item-gema Cristal do Destino na bolsa (único; engasta nos encaixes do destino da espada)
                var crystalSync = SyncDestinyCrystalGems();
                if (crystalSync.Granted.Count > 0)
                    unlockExtra += $" [CRISTAL DO DESTINO NA BOLSA: {string.Join(", ", crystalSync.Granted.ConvertAll(id => DestinyCrystalGems.NameOf(id, true)))}]";
            }

            // 5. Espelho da Consciência (Grava a Lição Filosófica no Códice da Borboleta)
            if (!string.IsNullOrEmpty(ch.LifeLessonTitle) &&
                !MainStory.UnlockedLifeLessons.Exists(l => l.ChapterId == ch.ChapterId))
            {
                MainStory.UnlockedLifeLessons.Add(new LifeLessonRecord
                {
                    ChapterId = ch.ChapterId,
                    LessonTitle = ch.LifeLessonTitle,
                    LessonTeaching = ch.LifeLessonTeaching,
                    AwakenedViaThirdWay = stance == ChapterConsequenceStance.AwakenedThirdWay
                });
            }

            // 6. Desbloqueio de Classe Arcana
            if (!string.IsNullOrEmpty(ch.UnlocksArcanaClassId) && SideQuests.UnlockClass(ch.UnlocksArcanaClassId))
                unlockExtra += $" [CLASSE DESBLOQUEADA: {ch.UnlocksArcanaClassId}]";

            // 7. Recrutamento 100% Linear dos 9 Heróis Lendários
            if (!string.IsNullOrEmpty(ch.FeaturedLegendaryId) &&
                ch.FeaturedLegendaryId != "hero_prince_anu" &&
                !MainStory.RecruitedLegendaryIds.Contains(ch.FeaturedLegendaryId))
            {
                MainStory.RecruitedLegendaryIds.Add(ch.FeaturedLegendaryId);
                unlockExtra += $" [LENDÁRIO RECRUTADO: {ch.FeaturedLegendaryName} ({MainStory.RecruitedLegendaryIds.Count}/9)]";
            }

            // 8. Troca Cosmética de Identidade do [Portador] no Cap. II (Sem ramificar a história!)
            if (ch.TriggersSovereignSacrifice)
            {
                MainStory.SovereignSacrificeOccurred = true;
                if (string.Equals(cosmeticOrChoiceArg, "bearer_angelica", StringComparison.OrdinalIgnoreCase))
                    MainStory.PlayAsAngelicaSolisBearer = true;
                else if (string.Equals(cosmeticOrChoiceArg, "bearer_protagonist", StringComparison.OrdinalIgnoreCase))
                    MainStory.PlayAsAngelicaSolisBearer = false;

                MainStory.ActiveBearerName = MainStory.GetEffectiveBearerDisplayName();
                unlockExtra += $" [SACRIFÍCIO SOBERANO · PORTADOR: {MainStory.ActiveBearerName}]";
            }

            // 9. Avança Linearmente para o Próximo Elo da Corrente Causal (e sincroniza Journey/Trilogy/Squad/Relíquias)
            bool korrAbandoned = CenarioCBossDilemma != null && CenarioCBossDilemma.KorrCityAbandoned;
            if (Journey != null)
            {
                if (ch.ChapterIndex == 0)
                {
                    Journey.PrologueCompleted = true;
                    if (Journey.CurrentStage < PlayerJourneyStage.Chapter01_KharDun)
                        Journey.CurrentStage = PlayerJourneyStage.Chapter01_KharDun;
                }
                else if (ch.ChapterIndex == 1)
                {
                    Journey.PrologueCompleted = true;
                    Journey.Chapter01Completed = true;
                    Journey.MotherShipUnlocked = true;
                    if (Journey.CurrentStage < PlayerJourneyStage.MotherShipHub)
                        Journey.CurrentStage = PlayerJourneyStage.MotherShipHub;
                    if (Chapter01Trilogy != null) Chapter01Trilogy.Phase1Completed = true;
                }
                else if (ch.ChapterIndex == 2)
                {
                    Journey.PrologueCompleted = true;
                    Journey.Chapter01Completed = true;
                    Journey.Chapter02Completed = true;
                    Journey.MotherShipUnlocked = true;
                    Journey.EnsureDwarfForgeMissionStartedAfterChapter02(korrCityAbandoned: korrAbandoned);
                    if (Chapter01Trilogy != null) Chapter01Trilogy.Phase1Completed = true;
                }
                else if (ch.ChapterIndex >= 3 && ch.ChapterIndex <= 11)
                {
                    Journey.PrologueCompleted = true;
                    Journey.Chapter01Completed = true;
                    Journey.Chapter02Completed = true;
                    Journey.Chapter03Completed = true;
                    if (ch.ChapterIndex >= 4) Journey.Chapter04Completed = true;
                    if (ch.ChapterIndex >= 5) Journey.Chapter05Completed = true;
                    if (ch.ChapterIndex >= 6) Journey.Chapter06Completed = true;
                    if (ch.ChapterIndex >= 7) Journey.Chapter07Completed = true;
                    if (ch.ChapterIndex >= 8) Journey.Chapter08Completed = true;
                    if (ch.ChapterIndex >= 9) Journey.Chapter09Completed = true;
                    if (ch.ChapterIndex >= 10) Journey.Chapter10Completed = true;
                    if (ch.ChapterIndex >= 11) Journey.EpilogueCompleted = true;
                    Journey.MotherShipUnlocked = true;
                    Journey.EnsureDwarfForgeMissionStartedAfterChapter02(korrCityAbandoned: korrAbandoned);
                    if (Chapter01Trilogy != null) Chapter01Trilogy.Phase1Completed = true;
                }
            }

            // Consistência de esquadrão, relíquias e conquistas planetárias (mesmos helpers de CompleteChapter03..11)
            switch (ch.ChapterIndex)
            {
                case 3:
                    Journey?.RegisterConqueredPlanet(PlanetDiscover.Core.FerrumIX.FerrumIXIds.SpacePlanetId);
                    PlanetConquest?.SyncExternalConqueredPlanet(PlanetDiscover.Core.FerrumIX.FerrumIXIds.SpacePlanetId, Galaxy);
                    EnsureDanteFerrosInPlayerSquad();
                    break;
                case 4:
                    Journey?.RegisterConqueredPlanet(PlanetDiscover.Core.NoZero.NoZeroIds.SpacePlanetId);
                    PlanetConquest?.SyncExternalConqueredPlanet(PlanetDiscover.Core.NoZero.NoZeroIds.SpacePlanetId, Galaxy);
                    EnsureRheaVossInPlayerSquad();
                    break;
                case 5:
                    Journey?.RegisterConqueredPlanet(PlanetDiscover.Core.MiragemDeVidro.MiragemIds.SpacePlanetId);
                    PlanetConquest?.SyncExternalConqueredPlanet(PlanetDiscover.Core.MiragemDeVidro.MiragemIds.SpacePlanetId, Galaxy);
                    EnsureLucienVeyInPlayerSquad();
                    break;
                case 6:
                    Journey?.RegisterConqueredPlanet(PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.SpacePlanetId);
                    PlanetConquest?.SyncExternalConqueredPlanet(PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.SpacePlanetId, Galaxy);
                    EnsureNyraAstriaInPlayerSquad();
                    break;
                case 7:
                    Journey?.RegisterConqueredPlanet(PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.SpacePlanetId);
                    PlanetConquest?.SyncExternalConqueredPlanet(PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.SpacePlanetId, Galaxy);
                    EnsureKieranAshvaleInPlayerSquad();
                    if (Inventory != null && Inventory.GetCount(PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.EclipseMapRelicId) <= 0)
                        TryAddItemOrOverflow(PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.EclipseMapRelicId, 1, out _, out _);
                    break;
                case 8:
                    Journey?.RegisterConqueredPlanet(PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.SpacePlanetId);
                    PlanetConquest?.SyncExternalConqueredPlanet(PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.SpacePlanetId, Galaxy);
                    EnsureSeleneAndNoxianInPlayerSquad();
                    break;
                case 9:
                    Journey?.DiscoverRadarBody(PlayerJourneyProgressState.Planet9MarDeNevoaId);
                    EnsureDarianLockeInPlayerSquad();
                    if (Inventory != null && Inventory.GetCount(PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.LivingSextantRelicId) <= 0)
                        TryAddItemOrOverflow(PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.LivingSextantRelicId, 1, out _, out _);
                    break;
                case 10:
                    Journey?.RegisterConqueredPlanet(PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.SpacePlanetId);
                    Journey?.DiscoverRadarBody(PlayerJourneyProgressState.PortoLivreRadarId);
                    PlanetConquest?.SyncExternalConqueredPlanet(PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.SpacePlanetId, Galaxy);
                    SideQuests?.UnlockClass(PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.NucleoPrimordialClassId);
                    break;
                case 11:
                    Journey?.DiscoverRadarBody(PlayerJourneyProgressState.PortoLivreRadarId);
                    break;
            }

            bool capturedPuzzleSolved = MainStory.ChapterPuzzleSolved;
            int capturedProgress = Math.Max(1, Math.Max(ch.RequiredCount, MainStory.CurrentChapterProgress));
            bool capturedBossDefeated = MainStory.ChapterBossDefeated || ch.ChapterIndex >= 1;
            bool capturedHordeCleared = MainStory.ChapterHordeCleared
                || stance == ChapterConsequenceStance.CompassionBrutalHorde
                || stance == ChapterConsequenceStance.AwakenedThirdWay;
            string capturedMonumentId = !string.IsNullOrEmpty(canonicalMonumentId)
                ? canonicalMonumentId
                : NormalizeCanonicalMonumentId(MainStory.EpilogueMonumentId);

            MainStory.CurrentChapterIndex = Math.Max(MainStory.CurrentChapterIndex + 1, ch.ChapterIndex + 1);
            MainStory.CurrentChapterProgress = 0;
            MainStory.ChapterPuzzleSolved = false;
            MainStory.ChapterBossDefeated = false;
            MainStory.ChapterHordeCleared = false;
            MainStory.SelectedChapterStance = ChapterConsequenceStance.None;
            MainStoryChroniclesCatalog.AdvancePastCompletedChapters(MainStory);

            if (MainStory.CurrentChapterIndex >= MainStoryChroniclesCatalog.Chapters.Count)
                MainStory.ChroniclesCompleted = true;

            SyncChapterCompletedOnline(
                ch.ChapterId,
                ch.ChapterIndex,
                capturedPuzzleSolved,
                (int)stance,
                ch.ChapterIndex == 10 ? capturedMonumentId : "",
                afterComplete: null,
                bossDefeated: capturedBossDefeated,
                hordeCleared: capturedHordeCleared,
                currentChapterProgress: capturedProgress);

            string msg = $"[{ch.ActLabel}] '{ch.Title}' concluído! +{gold:N0} SOB · +{dust} Pó de Estrela · +{xp} XP · +{jp} JP.{unlockExtra}{consequenceNote}";
            TryAutoPersistActiveCampaignSlot();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        // =========================================================================
        // SISTEMA DE PARTY (ATÉ 5 MEMBROS NO GRUPO) + ARENA BRANCA DE TESTES (WHITEBOX)
        // =========================================================================
        public ActionResult AddPartyMember(string memberId)
        {
            bool ok = Party.TryAddMember(memberId, out string msg);
            Log(msg);
            if (ok && IsWhiteboxSandboxArena) StartWhiteboxCombatSandbox();
            else OnStateChanged?.Invoke();
            return ok ? ActionResult.Success(msg) : ActionResult.Fail(msg);
        }

        public ActionResult AddNextPartyMember()
        {
            bool ok = Party.TryAddNextAvailableMember(out string msg);
            Log(msg);
            if (ok && IsWhiteboxSandboxArena) StartWhiteboxCombatSandbox();
            else OnStateChanged?.Invoke();
            return ok ? ActionResult.Success(msg) : ActionResult.Fail(msg);
        }

        private static string ResolveSkillDisplayName(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return "habilidade";
            var def = JobCatalog.GetSkill(skillId);
            if (def != null && !string.IsNullOrEmpty(def.Name)) return def.Name;
            var node = SkillTreeSystem.GetNode(skillId);
            if (node != null && !string.IsNullOrEmpty(node.TitlePt)) return node.TitlePt;
            return skillId;
        }

        private bool IsUnitBlockedByActiveCooldown(string memberId, out string failMessage)
        {
            failMessage = "";
            if (string.IsNullOrEmpty(memberId) || PlayerSquad == null) return false;
            var u = PlayerSquad.Find(x => x != null && string.Equals(x.UnitId, memberId, StringComparison.OrdinalIgnoreCase));
            if (u != null && u.GetLongestActiveCooldown(out string cdSkillId, out float cdRemaining))
            {
                string cdFormatted = CombatUnitState.FormatCooldownDuration(cdRemaining);
                string skillTitle = ResolveSkillDisplayName(cdSkillId);
                failMessage = LocalizationCatalog.T(
                    $"Não é possível retirar {u.DisplayNameWithStars} do grupo enquanto '{skillTitle}' estiver em recarga ({cdFormatted})!",
                    $"Cannot remove {u.DisplayNameWithStars} from the party while '{skillTitle}' is on cooldown ({cdFormatted})!",
                    ActiveLanguage);
                return true;
            }
            return false;
        }

        public ActionResult RemovePartyMember(string memberId)
        {
            if (IsUnitBlockedByActiveCooldown(memberId, out string blockedMsg))
            {
                Log(blockedMsg);
                return ActionResult.Fail(blockedMsg);
            }
            bool ok = Party.TryRemoveMember(memberId, out string msg);
            Log(msg);
            if (ok && IsWhiteboxSandboxArena) StartWhiteboxCombatSandbox();
            else OnStateChanged?.Invoke();
            return ok ? ActionResult.Success(msg) : ActionResult.Fail(msg);
        }

        public ActionResult RemoveLastPartyAlly()
        {
            if (Party != null && Party.Members != null && Party.Members.Count > 1)
            {
                var last = Party.Members[Party.Members.Count - 1];
                if (last != null && IsUnitBlockedByActiveCooldown(last.MemberId, out string blockedMsg))
                {
                    Log(blockedMsg);
                    return ActionResult.Fail(blockedMsg);
                }
            }
            bool ok = Party.TryRemoveLastAlly(out string msg);
            Log(msg);
            if (ok && IsWhiteboxSandboxArena) StartWhiteboxCombatSandbox();
            else OnStateChanged?.Invoke();
            return ok ? ActionResult.Success(msg) : ActionResult.Fail(msg);
        }

        public ActionResult SetPartySizeQuick(int targetCount)
        {
            if (Party != null && Party.Members != null && targetCount < Party.Members.Count)
            {
                for (int i = Math.Max(1, targetCount); i < Party.Members.Count; i++)
                {
                    var m = Party.Members[i];
                    if (m != null && IsUnitBlockedByActiveCooldown(m.MemberId, out string blockedMsg))
                    {
                        Log(blockedMsg);
                        return ActionResult.Fail(blockedMsg);
                    }
                }
            }
            Party.SetPartySizeQuick(targetCount);
            string msg = $"Grupo atualizado: {Party.BuildSummaryLine()}";
            Log(msg);
            if (IsWhiteboxSandboxArena) StartWhiteboxCombatSandbox();
            else OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult CyclePartyAllyRole(string memberId)
        {
            bool ok = Party.TryCycleAllyRole(memberId, out string msg);
            Log(msg);
            if (ok && IsWhiteboxSandboxArena) StartWhiteboxCombatSandbox();
            else OnStateChanged?.Invoke();
            return ok ? ActionResult.Success(msg) : ActionResult.Fail(msg);
        }

        /// <summary>
        /// Inicia o Cenário Branco de Testes (Whitebox Room) com Colinas em Cubo (+1.2m, +1.8m, +3.0m, +4.5m),
        /// os 3 Monstros 3D Rigados e a Party atual (1 até 5 membros) em 1 clique da Tela Inicial!
        /// </summary>
        public ActionResult StartWhiteboxCombatSandbox()
        {
            CurrentMode = GameModeState.FarmAndExplore;
            return StartFreeRoamArenaInternal(
                enemyCount: 3,
                isBossEncounter: true,
                bossName: null,
                whiteboxSandbox: true);
        }

        public ActionResult TeleportArenaLeaderToPosition(float x, float z, string label = null)
        {
            if (CurrentMode != GameModeState.FreeRoamArenaCombat || ArenaCombat == null)
                return ActionResult.Fail("Não está na Arena Livre 360°.");
            var leader = ArenaCombat.Get(ArenaLeaderUnitId);
            if (leader == null || !leader.IsAlive) return ActionResult.Fail("Líder indisponível.");

            leader.PositionX = x;
            leader.PositionZ = z;
            leader.ElevationY = ArenaCombat.SampleArenaElevation(x, z);
            leader.InWater = ArenaCombat.SampleArenaIsWater(x, z);
            leader.MovePoints = leader.MaxMovePoints;
            HeroWorldX = x;
            HeroWorldZ = z;
            string msg = $"Líder movido para {label ?? $"({x:0.1}, {z:0.1})"} · Alt +{leader.ElevationY:0.1}m!";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult ToggleArenaLeaderMonkStyle()
        {
            if (CurrentMode != GameModeState.FreeRoamArenaCombat || ArenaCombat == null)
                return ActionResult.Fail("Não está na Arena Livre 360°.");
            var leader = ArenaCombat.Get(ArenaLeaderUnitId);
            if (leader == null) return ActionResult.Fail("Líder indisponível.");

            bool nowMonk = !leader.EffectiveIsMonk;
            leader.IsMonkOrMartialArtist = nowMonk;
            leader.ArcanaClassId = nowMonk ? "cibermonge" : "vanguarda";
            leader.PhysicalWeaponType = nowMonk ? PhysicalDamageType.Blunt : PhysicalDamageType.Slashing;
            leader.Tp = Math.Max(leader.Tp, 1500);
            if (Party?.Leader != null)
            {
                Party.Leader.IsMonkOrMartialArtist = nowMonk;
                Party.Leader.ArcanaClassId = leader.ArcanaClassId;
            }
            string msg = nowMonk
                ? "MODO CIBERMONGE (MONK) ATIVO: Críticos arremessam 3.5m+! (TP recarregado para teste)"
                : "MODO ESPADACHIM PADRÃO ATIVO: Críticos arremessam 1.5m! (TP recarregado para teste)";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        // =========================================================================
        // ARENA FECHADA LIVRE 360° — COMBATE HÍBRIDO FFXI + LEIS DO FFT
        // =========================================================================
        public ActionResult StartFreeRoamArenaEncounter(int enemyCount = 3, bool isBossEncounter = false, string bossName = null)
        {
            if (CurrentMode != GameModeState.FarmAndExplore)
                return ActionResult.Fail("Saia do combate ou mapa atual antes de entrar na Arena Livre 360°.");
            return StartFreeRoamArenaInternal(enemyCount, isBossEncounter, bossName, whiteboxSandbox: false);
        }

        private ActionResult StartFreeRoamArenaInternal(int enemyCount, bool isBossEncounter, string bossName, bool whiteboxSandbox)
        {
            var arena = new RealTimeTacticalCombatEngine(Rng)
            {
                ArenaCenterX = 0f,
                ArenaCenterZ = 0f,
                ArenaRadius = whiteboxSandbox ? 18.0f : 16.0f,
                CurrentDay = (ElementalWeekday)(Math.Max(0, Clock.Day) % 8),
                CurrentWeather = whiteboxSandbox ? ArenaWeatherKind.Clear : ResolveArenaWeatherFromPlanet()
            };

            var grid = ActiveGrid;
            grid.EnsureChunk(0, 0);
            arena.TerrainMap = whiteboxSandbox
                ? ArenaTerrainMap.CreateWhiteboxCubeHillsArena()
                : ArenaTerrainMap.CreateDefaultTacticalArena();
            if (!whiteboxSandbox)
                arena.ElevationSampler = (wx, wz) => grid.PeekTile((int)Math.Round(wx), (int)Math.Round(wz)).Height * 0.5f;

            // 1. Party Oficial (1 até 5 membros: Slot 0 = Líder + até 4 Aliados configurados em Session.Party!)
            var heroSrc = PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
            string leaderId = heroSrc != null ? heroSrc.UnitId : "hero_captain";
            string leaderName = MainStory != null ? MainStory.GetBearerShortName() : (heroSrc?.Name ?? "Kael");
            var leaderSpec = Party?.Leader;
            bool leaderIsMonk = (leaderSpec != null && leaderSpec.IsMonkOrMartialArtist) ||
                                FFXIEnvironmentAndPhysicsSystem.IsMonkClassId(heroSrc?.ArcanaClassId);
            var leader = new FFXICombatant
            {
                UnitId = leaderId,
                Name = leaderName,
                IsPlayerTeam = true,
                Role = TrustAiRole.PlayerControlled,
                Level = Math.Max(15, (heroSrc?.Level ?? 1) * 8),
                MaxHp = Math.Max(1400, (heroSrc?.MaxHp ?? 120) * 12),
                CurrentHp = Math.Max(1400, (heroSrc?.MaxHp ?? 120) * 12),
                MaxMp = Math.Max(420, (heroSrc?.MaxMp ?? 40) * 9),
                CurrentMp = Math.Max(420, (heroSrc?.MaxMp ?? 40) * 9),
                Str = 95 + (heroSrc?.EffectiveAtk ?? 18),
                Dex = 95,
                Vit = 90,
                Int = 90 + (heroSrc?.EffectiveMag ?? 14),
                Mnd = 90,
                Attack = 920 + (heroSrc?.EffectiveAtk ?? 18) * 10,
                Defense = 780 + (heroSrc?.EffectiveDef ?? 10) * 10,
                WeaponDamage = 155,
                WeaponDelay = 240,
                PositionX = 0f,
                PositionZ = -4.5f,
                FacingYawDeg = 0f,
                AttackRange = CombatLogicSettings.Active.MeleeAttackRangeLogical,
                // Speed · Fluxo de Movimento do herói (+1%/pt, teto +30%); a passada é casada pela velocidade real
                MoveSpeedMetersPerSec = CombatLogicSettings.Active.HeroCombatMoveSpeed * (heroSrc != null ? heroSrc.SpeedMovementMultiplier : 1f),
                JumpHeight = leaderSpec != null ? leaderSpec.JumpHeight : 1.6f,
                MaxMovePoints = CombatLogicSettings.Active.CombatMaxMovePoints,
                MovePoints = CombatLogicSettings.Active.CombatMaxMovePoints,
                MoveRegenPerSecond = CombatLogicSettings.Active.CombatMovePointsRegen,
                Tp = whiteboxSandbox ? 1500 : 0,
                IsMonkOrMartialArtist = leaderIsMonk,
                PhysicalWeaponType = leaderIsMonk ? PhysicalDamageType.Blunt : PhysicalDamageType.Slashing,
                ArcanaClassId = ClassSkillBarAndCooldownSystem.ResolveEffectiveClassId(heroSrc, leaderIsMonk ? "cibermonge" : heroSrc?.ArcanaClassId),
                SubtleBlowPercent = 25f,
                PreferredWeaponSkillId = "ws_savage_blade",
                Haste = new HasteProfile { EquipmentHaste = 0.20f, StoreTpBonus = 20f }
            };
            if (heroSrc != null) leader.SyncFromCombatUnit(heroSrc);
            leader.ElevationY = arena.SampleArenaElevation(leader.PositionX, leader.PositionZ);
            leader.InWater = arena.SampleArenaIsWater(leader.PositionX, leader.PositionZ);
            leader.GearSwap.GetSet(EquipsetContext.Precast).FastCastPercent = 50f;
            leader.GearSwap.GetSet(EquipsetContext.WeaponSkill).WeaponSkillDamageBonus = 15f;
            leader.GearSwap.GetSet(EquipsetContext.Midcast).MagicBurstBonus1 = 0.30f;
            arena.AddCombatant(leader);

            // 2. Aliados da Party (até 4 aliados -> máximo estrito de 5 membros no grupo!)
            var allySpawns = new (float x, float z)[]
            {
                (-2.5f, -3.5f),
                ( 2.5f, -3.8f),
                (-3.5f, -8.5f),
                (whiteboxSandbox ? -7.0f : -7.5f, -2.0f) // 5º membro inicia no Platô/Colina Oeste!
            };
            int allySpawnIdx = 0;
            if (Party != null)
            {
                for (int i = 1; i < Party.Members.Count && i < PartyGroupState.MaxPartySize; i++)
                {
                    var spec = Party.Members[i];
                    var sp = allySpawns[Math.Min(allySpawnIdx, allySpawns.Length - 1)];
                    allySpawnIdx++;

                    // Preserva IDs canônicos nos 4 aliados iniciais para compatibilidade com HUD e testes existentes
                    string allyUnitId = spec.MemberId == "party_valerius" ? "trust_tank"
                        : spec.MemberId == "party_kieran" ? "trust_dd"
                        : spec.MemberId == "party_angelica" ? "trust_healer"
                        : spec.MemberId == "party_rhea" ? "trust_burster"
                        : spec.MemberId;

                    var t = new FFXICombatant
                    {
                        UnitId = allyUnitId,
                        Name = spec.DisplayName,
                        IsPlayerTeam = true,
                        Role = spec.Role,
                        Level = leader.Level,
                        MaxHp = spec.BaseMaxHp,
                        CurrentHp = spec.BaseMaxHp,
                        MaxMp = spec.BaseMaxMp,
                        CurrentMp = spec.BaseMaxMp,
                        Str = spec.Str,
                        Dex = spec.Dex,
                        Vit = spec.Vit,
                        Int = spec.Int,
                        Mnd = spec.Mnd,
                        Attack = spec.Attack,
                        Defense = spec.Defense,
                        WeaponDamage = spec.WeaponDamage,
                        WeaponDelay = spec.WeaponDelay,
                        PositionX = sp.x,
                        PositionZ = sp.z,
                        FacingYawDeg = 0f,
                        IsRangedArchetype = spec.IsRanged,
                        IsMonkOrMartialArtist = spec.IsMonkOrMartialArtist,
                        ArcanaClassId = spec.ArcanaClassId,
                        VisualModelResourcePath = spec.ModelResourcePath,
                        AttackRange = spec.IsRanged ? spec.AttackRange : Math.Min(spec.AttackRange, CombatLogicSettings.Active.MeleeAttackRangeLogical + 0.25f),
                        JumpHeight = spec.JumpHeight,
                        MaxMovePoints = CombatLogicSettings.Active.CombatMaxMovePoints,
                        MovePoints = CombatLogicSettings.Active.CombatMaxMovePoints,
                        MoveRegenPerSecond = CombatLogicSettings.Active.CombatMovePointsRegen,
                        PhysicalWeaponType = spec.PhysicalWeaponType,
                        PreferredWeaponSkillId = spec.PreferredWeaponSkillId,
                        Haste = new HasteProfile { EquipmentHaste = 0.18f, StoreTpBonus = 15f }
                    };
                    t.ElevationY = arena.SampleArenaElevation(t.PositionX, t.PositionZ);
                    t.InWater = arena.SampleArenaIsWater(t.PositionX, t.PositionZ);
                    if (spec.Role == TrustAiRole.MagicBurster)
                        t.GearSwap.GetSet(EquipsetContext.Midcast).MagicBurstBonus1 = 0.35f;
                    arena.AddCombatant(t);
                }
            }

            // 3. Monstros 3D Rigados & Habilidades Exclusivas conectados ao Planeta/Cenário ativo!
            int count = Math.Max(1, Math.Min(8, enemyCount));
            string firstEnemyId = null;
            var encounterProfileIds = new List<string>();
            if (!whiteboxSandbox && ActivePlanet != null && !string.IsNullOrWhiteSpace(ActivePlanet.PlanetId))
            {
                var planetMobs = MonsterBattleCatalog.GetProfilesForPlanet(ActivePlanet.PlanetId, preferBossFirst: isBossEncounter);
                for (int m = 0; m < planetMobs.Count; m++)
                    encounterProfileIds.Add(planetMobs[m].MonsterId);
            }
            if (encounterProfileIds.Count == 0)
            {
                encounterProfileIds.Add("monster_mechanical_dragon");
                encounterProfileIds.Add("monster_abyssal_paladin");
                encounterProfileIds.Add("monster_abyssal_eye");
            }

            for (int i = 0; i < count; i++)
            {
                bool thisIsBoss = isBossEncounter && i == 0;
                string profileId = encounterProfileIds[i % encounterProfileIds.Count];
                var pickedProf = MonsterBattleCatalog.Get(profileId);
                bool isPlateauSniper = (pickedProf != null && pickedProf.StartsFloatingPermanent && pickedProf.IsRanged) && i >= 2;
                string eid = thisIsBoss ? "arena_boss_1" : $"arena_enemy_{i + 1}";
                if (firstEnemyId == null) firstEnemyId = eid;

                float ex, ez;
                if (i == 0) { ex = 0f; ez = whiteboxSandbox ? 7.2f : 6.2f; }
                else if (i == 1) { ex = -3.8f; ez = 4.6f; }
                else if (isPlateauSniper) { ex = whiteboxSandbox ? 7.5f : 8.0f; ez = 2.5f; } // Colina Cubo / Bastião Leste (+3.0m) + Float!
                else
                {
                    float angle = (i - (count - 1) * 0.5f) * 0.60f;
                    ex = (float)Math.Sin(angle) * 7.5f;
                    ez = 5.5f + (i % 2) * 2.2f;
                }

                int mobLevel = Math.Clamp(leader.Level + (thisIsBoss ? 4 : 0), 1, 105);
                var mob = MonsterBattleCatalog.CreateArenaCombatant(
                    eid,
                    profileId,
                    mobLevel,
                    ex,
                    ez,
                    180f);
                if (!whiteboxSandbox)
                {
                    var bandProfile = ProgressionBalanceCurve.GetDifficultyProfile(mobLevel);
                    mob.MaxHp = Math.Max(mob.MaxHp, (int)Math.Round(mob.MaxHp * bandProfile.EnemyHpMultiplier));
                    mob.CurrentHp = mob.MaxHp;
                    mob.Attack = Math.Max(mob.Attack, (int)Math.Round(mob.Attack * bandProfile.EnemyAtkMultiplier));
                    mob.Defense = Math.Max(mob.Defense, (int)Math.Round(mob.Defense * bandProfile.EnemyDefMultiplier));
                }
                if (thisIsBoss && !string.IsNullOrEmpty(bossName))
                    mob.Name = bossName;
                mob.ElevationY = arena.SampleArenaElevation(mob.PositionX, mob.PositionZ);
                mob.InWater = arena.SampleArenaIsWater(mob.PositionX, mob.PositionZ);
                mob.MaxMovePoints = CombatLogicSettings.Active.CombatMaxMovePoints;
                mob.MovePoints = CombatLogicSettings.Active.CombatMaxMovePoints;
                mob.MoveRegenPerSecond = CombatLogicSettings.Active.CombatMovePointsRegen;
                arena.AddCombatant(mob);
            }

            ArenaCombat = arena;
            ArenaLeaderUnitId = leaderId;
            ArenaSelectedTargetId = firstEnemyId;
            IsArenaVictoryBeatActive = false;
            ArenaVictoryBeatRemaining = 0f;
            PendingArenaVictoryRewards = null;
            PendingArenaVictorySuperChestDropped = false;
            _arenaVictoryModalDispatched = false;
            _arenaFlushedLogCount = 0;
            CurrentMode = GameModeState.FreeRoamArenaCombat;

            arena.OnLeaderAutoRetargeted += nextId =>
            {
                ArenaSelectedTargetId = nextId;
                OnStateChanged?.Invoke();
            };

            if (!string.IsNullOrEmpty(firstEnemyId))
                arena.Engage(leaderId, firstEnemyId);

            string banner = whiteboxSandbox
                ? $"CENÁRIO BRANCO DE TESTES INICIADO! Colinas Cubo (+1.2m/+1.8m/+3.0m/+4.5m) · {Party.Count}/5 Membros na Party · 3 Monstros 3D Prontos!"
                : $"ARENA LIVRE 360° (FFXI + FFT) INICIADA! Dia: {arena.CurrentDay} · Clima: {arena.CurrentWeather} · {Party.Count}/5 Party vs {count} inimigo(s)!";
            Log(banner);
            OnStateChanged?.Invoke();
            return ActionResult.Success(banner);
        }

        /// <summary>
        /// Retorna os 8 slots oficiais da Barra de Habilidades do Personagem Principal (EXCLUSIVAMENTE da classe ativa!),
        /// já preenchidos com o Cooldown ao vivo (Arena 360° ou Tático/Exploração).
        /// </summary>
        public List<ClassSkillBarSlotData> GetActiveHeroSkillBarSlots(CombatUnitState unitOverride = null)
        {
            var heroUnit = unitOverride ?? (PlayerSquad != null && PlayerSquad.Count > 0 ? PlayerSquad[0] : null);
            bool inArena = CurrentMode == GameModeState.FreeRoamArenaCombat && ArenaCombat != null;
            var arenaLeader = inArena ? (ArenaCombat.Get(ArenaLeaderUnitId) ?? ArenaCombat.Combatants.Find(c => c.IsPlayerTeam)) : null;

            string classOverride = arenaLeader != null && !string.IsNullOrWhiteSpace(arenaLeader.ArcanaClassId)
                ? arenaLeader.ArcanaClassId
                : null;
            Func<string, float> cdProvider = arenaLeader != null
                ? (Func<string, float>)(sid => arenaLeader.GetSkillCooldown(sid))
                : (heroUnit != null ? (Func<string, float>)(sid => heroUnit.GetSkillCooldown(sid)) : null);

            return ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(
                heroUnit,
                overrideClassId: classOverride,
                cooldownRemainingProvider: cdProvider,
                levelOverride: heroUnit != null ? heroUnit.Level : 1);
        }

        // ===== Barra de habilidades livre (skill NÃO é fixa no slot) =====

        private CombatUnitState HotbarUnit(CombatUnitState unitOverride) =>
            unitOverride ?? (PlayerSquad != null && PlayerSquad.Count > 0 ? PlayerSquad[0] : null);

        /// <summary>Todas as skills desbloqueadas do personagem; <c>SlotIndex</c> = slot atual (-1 = fora da barra).</summary>
        public List<ClassSkillBarSlotData> GetUnlockedHotbarSkills(CombatUnitState unitOverride = null)
        {
            var unit = HotbarUnit(unitOverride);
            if (unit == null) return new List<ClassSkillBarSlotData>();
            return ClassSkillBarAndCooldownSystem.ResolveUnlockedSkills(unit, sid => unit.GetSkillCooldown(sid), unit.Level);
        }

        /// <summary>Liga uma skill aprendida ao slot 0..7 (troca se ela já estava em outro slot). Persiste no save do personagem.</summary>
        public ActionResult AssignHotbarSlot(int slotIndex, string skillId, CombatUnitState unitOverride = null)
        {
            var unit = HotbarUnit(unitOverride);
            if (unit == null) return ActionResult.Fail("Sem personagem ativo.");
            if (slotIndex < 0 || slotIndex >= SkillHotbarBindings.SlotCount) return ActionResult.Fail("Slot de habilidade inválido.");
            var pool = ClassSkillBarAndCooldownSystem.ResolveSkillPool(unit, null, out _, out _, out int primaryCount);
            if (!SkillHotbarBindings.Assign(unit, pool, slotIndex, skillId, primaryCount))
                return ActionResult.Fail("Essa habilidade ainda não foi aprendida.");
            OnStateChanged?.Invoke();
            return ActionResult.Success($"Habilidade no slot {slotIndex + 1}.");
        }

        public ActionResult ClearHotbarSlot(int slotIndex, CombatUnitState unitOverride = null)
        {
            var unit = HotbarUnit(unitOverride);
            if (unit == null || !SkillHotbarBindings.Clear(unit, slotIndex)) return ActionResult.Fail("Slot já está vazio.");
            OnStateChanged?.Invoke();
            return ActionResult.Success($"Slot {slotIndex + 1} esvaziado.");
        }

        /// <summary>
        /// Dispara o slot `0..7` da barra de habilidades da classe ativa na Arena 360°, respeitando nível, MP/TP e Cooldown real!
        /// </summary>
        public ActionResult TryExecuteClassBarSlotInArena(int slotIndex, out ClassSkillBarSlotData executedSlot)
        {
            executedSlot = null;
            if (CurrentMode != GameModeState.FreeRoamArenaCombat || ArenaCombat == null)
                return ActionResult.Fail("Você precisa estar em combate na Arena para usar essa habilidade.");

            var slots = GetActiveHeroSkillBarSlots();
            if (slotIndex < 0 || slotIndex >= slots.Count)
                return ActionResult.Fail("Slot de habilidade inválido.");

            executedSlot = slots[slotIndex];
            if (!executedSlot.HasSkill)
                return ActionResult.Fail("Nenhuma habilidade atribuída neste slot para a classe atual.");

            bool ok = ArenaCombat.ExecuteClassBarSkill(ArenaLeaderUnitId, ArenaSelectedTargetId, executedSlot, out string msg);
            FlushArenaCombatLogs();
            OnStateChanged?.Invoke();
            return ok ? ActionResult.Success(msg) : ActionResult.Fail(msg);
        }

        private ArenaWeatherKind ResolveArenaWeatherFromPlanet()
        {
            if (Events?.CurrentEvent != null && Events.CurrentEvent.EventType == SpecialEventType.SolarEclipse)
                return ArenaWeatherKind.Darkness;
            if (ActivePlanet == null) return ArenaWeatherKind.Clear;
            switch (ActivePlanet.Biome)
            {
                case PlanetBiome.Oceanic: return ArenaWeatherKind.Rain;
                case PlanetBiome.Volcanic: return ArenaWeatherKind.HeatWave;
                case PlanetBiome.Arid: return ArenaWeatherKind.DustStorm;
                case PlanetBiome.Crystalline: return ArenaWeatherKind.Auroras;
                default: return ArenaWeatherKind.Clear;
            }
        }

        public bool MoveArenaLeader(float dirX, float dirZ, float dt)
        {
            if (CurrentMode != GameModeState.FreeRoamArenaCombat || ArenaCombat == null || IsArenaVictoryBeatActive) return false;
            bool moved = ArenaCombat.TryMoveCombatant(ArenaLeaderUnitId, dirX, dirZ, dt, out _, isManualPlayerInput: true);
            if (moved)
            {
                var leader = ArenaCombat.Get(ArenaLeaderUnitId);
                if (leader != null)
                {
                    HeroWorldX = leader.PositionX;
                    HeroWorldZ = leader.PositionZ;
                    HeroYawDegrees = leader.FacingYawDeg;
                }
            }
            return moved;
        }

        public ActionResult EngageArenaTarget(string targetId)
        {
            if (CurrentMode != GameModeState.FreeRoamArenaCombat || ArenaCombat == null)
                return ActionResult.Fail("Não está em Arena Livre 360°.");
            var t = ArenaCombat.Get(targetId);
            if (t == null || !t.IsAlive || t.IsPlayerTeam) return ActionResult.Fail("Alvo inimigo inválido.");
            ArenaSelectedTargetId = targetId;
            ArenaCombat.Engage(ArenaLeaderUnitId, targetId);
            FlushArenaCombatLogs();
            OnStateChanged?.Invoke();
            return ActionResult.Success($"Alvo travado: {t.Name}!");
        }

        public ActionResult ExecuteArenaLeaderWeaponSkill(string wsId = "ws_savage_blade")
        {
            if (CurrentMode != GameModeState.FreeRoamArenaCombat || ArenaCombat == null)
                return ActionResult.Fail("Não está em Arena Livre 360°.");
            var target = ResolveArenaTarget();
            if (target == null) return ActionResult.Fail("Nenhum inimigo vivo selecionado.");

            var leader = ArenaCombat.Get(ArenaLeaderUnitId);
            if (leader == null || leader.Tp < DelayAndHasteCalculator.MinWsTp)
                return ActionResult.Fail($"TP insuficiente ({leader?.Tp ?? 0}/1000 TP) para Weapon Skill!");

            var res = ArenaCombat.ExecuteWeaponSkill(ArenaLeaderUnitId, target.UnitId, wsId);
            FlushArenaCombatLogs();
            CheckFreeRoamArenaEndConditions();
            OnStateChanged?.Invoke();
            return ActionResult.Success(res.Formed
                ? $"Weapon Skill + SKILLCHAIN [{res.ResultingSkillchain} Lv.{res.Level}]!"
                : $"Weapon Skill {wsId} executada em {target.Name}!");
        }

        public ActionResult CastArenaLeaderMagic(ElementType element, int baseDmg = 340, int mpCost = 35, float baseCastSec = 1.6f)
        {
            if (CurrentMode != GameModeState.FreeRoamArenaCombat || ArenaCombat == null)
                return ActionResult.Fail("Não está em Arena Livre 360°.");
            var target = ResolveArenaTarget();
            if (target == null) return ActionResult.Fail("Nenhum inimigo vivo selecionado.");

            bool ok = ArenaCombat.BeginCastElementalMagic(ArenaLeaderUnitId, target.UnitId, element, baseDmg, mpCost, baseCastSec);
            FlushArenaCombatLogs();
            OnStateChanged?.Invoke();
            return ok ? ActionResult.Success($"Iniciando Precast → Midcast de {element}!") : ActionResult.Fail("MP insuficiente ou silenciado.");
        }

        public ActionResult SwapArenaLeaderGearSet(EquipsetContext ctx)
        {
            if (CurrentMode != GameModeState.FreeRoamArenaCombat || ArenaCombat == null)
                return ActionResult.Fail("Não está em Arena Livre 360°.");
            var leader = ArenaCombat.Get(ArenaLeaderUnitId);
            if (leader == null) return ActionResult.Fail("Líder indisponível.");

            leader.GearSwap.SwapTo(ctx, null, ref leader.Tp);
            string msg = ctx == EquipsetContext.DamageTaken
                ? "[GearSwap] DT Set equipado (-50% Dano Físico/Mágico)!"
                : $"[GearSwap] Conjunto '{ctx}' equipado instantaneamente!";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult ActivateArenaSneakOrTrick(bool sneak, bool trick)
        {
            if (CurrentMode != GameModeState.FreeRoamArenaCombat || ArenaCombat == null)
                return ActionResult.Fail("Não está em Arena Livre 360°.");
            var leader = ArenaCombat.Get(ArenaLeaderUnitId);
            if (leader == null || !leader.IsAlive) return ActionResult.Fail("Líder indisponível.");
            if (sneak) leader.SneakAttackReady = true;
            if (trick) leader.TrickAttackReady = true;
            string msg = sneak && trick ? "Sneak Attack + Trick Attack preparados! Posicione-se atrás do Tanque/Inimigo!"
                : (sneak ? "Sneak Attack pronto (acerte pelas Costas para Crítico garantido)!" : "Trick Attack pronto (transfere Enmity para o aliado à frente)!");
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult CastArenaUtsusemi()
        {
            if (CurrentMode != GameModeState.FreeRoamArenaCombat || ArenaCombat == null)
                return ActionResult.Fail("Não está em Arena Livre 360°.");
            ArenaCombat.CastUtsusemiShadows(ArenaLeaderUnitId, 4);
            FlushArenaCombatLogs();
            OnStateChanged?.Invoke();
            return ActionResult.Success("Utsusemi: 4 sombras de evasão ativas!");
        }

        public ActionResult ExecuteArenaJump(bool superJump)
        {
            if (CurrentMode != GameModeState.FreeRoamArenaCombat || ArenaCombat == null)
                return ActionResult.Fail("Não está em Arena Livre 360°.");
            var target = ResolveArenaTarget();
            if (target == null) return ActionResult.Fail("Nenhum inimigo vivo.");
            ArenaCombat.ExecuteJumpEnmityReduction(ArenaLeaderUnitId, target.UnitId, superJump);
            FlushArenaCombatLogs();
            OnStateChanged?.Invoke();
            return ActionResult.Success(superJump ? "Super Jump: Enmity zerada!" : "High Jump: Enmity reduzida pela metade!");
        }

        public ActionResult ExecuteArenaLeaderKnockback(float pushMeters = 3.8f)
        {
            if (CurrentMode != GameModeState.FreeRoamArenaCombat || ArenaCombat == null)
                return ActionResult.Fail("Não está em Arena Livre 360°.");
            var target = ResolveArenaTarget();
            if (target == null) return ActionResult.Fail("Nenhum inimigo vivo.");
            int dmg = ArenaCombat.ApplyKnockbackAndFallDamage(ArenaLeaderUnitId, target.UnitId, pushMeters);
            FlushArenaCombatLogs();
            CheckFreeRoamArenaEndConditions();
            OnStateChanged?.Invoke();
            return dmg > 0
                ? ActionResult.Success($"Empurrão tático em {target.Name} ({dmg} dano)!")
                : ActionResult.Fail($"Aproxime-se ou alinhe a altura para empurrar {target.Name}!");
        }

        public ActionResult CastArenaRollbackOnSelf()
        {
            if (CurrentMode != GameModeState.FreeRoamArenaCombat || ArenaCombat == null)
                return ActionResult.Fail("Não está em Arena Livre 360°.");
            bool ok = ArenaCombat.CastQuantumRollback(ArenaLeaderUnitId, ArenaLeaderUnitId, 45f);
            FlushArenaCombatLogs();
            OnStateChanged?.Invoke();
            return ok ? ActionResult.Success("Rollback Quântico gravado (45s)!") : ActionResult.Fail("MP insuficiente (requer 26 MP).");
        }

        public ActionResult CastArenaSlowOrStopOnTarget()
        {
            if (CurrentMode != GameModeState.FreeRoamArenaCombat || ArenaCombat == null)
                return ActionResult.Fail("Não está em Arena Livre 360°.");
            var target = ResolveArenaTarget();
            if (target == null) return ActionResult.Fail("Nenhum inimigo vivo.");
            ArenaCombat.ApplyTimeSlowOrStop(ArenaLeaderUnitId, target.UnitId);
            FlushArenaCombatLogs();
            OnStateChanged?.Invoke();
            return ActionResult.Success($"Magia Temporal aplicada em {target.Name}!");
        }

        public void ToggleArenaPause()
        {
            if (ArenaCombat == null) return;
            ArenaCombat.IsTacticalPaused = false;
            OnStateChanged?.Invoke();
        }

        public void RetreatFromFreeRoamArena()
        {
            if (CurrentMode != GameModeState.FreeRoamArenaCombat) return;
            ArenaCombat = null;
            CurrentMode = GameModeState.FarmAndExplore;
            Log("Esquadrão recuou da Arena Livre 360° para a superfície.");
            OnStateChanged?.Invoke();
        }

        private FFXICombatant ResolveArenaTarget()
        {
            if (ArenaCombat == null) return null;
            var t = ArenaCombat.Get(ArenaSelectedTargetId);
            if (t != null && t.IsAlive && !t.IsPlayerTeam) return t;
            t = ArenaCombat.Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
            if (t != null) ArenaSelectedTargetId = t.UnitId;
            return t;
        }

        private void FlushArenaCombatLogs()
        {
            if (ArenaCombat == null) return;
            while (_arenaFlushedLogCount < ArenaCombat.CombatLog.Count)
            {
                Log(ArenaCombat.CombatLog[_arenaFlushedLogCount]);
                _arenaFlushedLogCount++;
            }
        }

        private void CheckFreeRoamArenaEndConditions()
        {
            if (ArenaCombat == null || CurrentMode != GameModeState.FreeRoamArenaCombat) return;

            if (ArenaCombat.IsVictory())
            {
                var defeatedList = ArenaCombat.Combatants.FindAll(c => !c.IsPlayerTeam);
                int enemiesDefeated = defeatedList.Count;
                bool hadBoss = defeatedList.Exists(c => c.HasTailSpikeFlail || c.MaxHp >= 5000);
                CombatUnitState leader = PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
                float baseLuck = (leader != null && leader.PotionCrystalDustMultiplier > 1.05f) ? 1.25f : 1.0f;
                float luckMult = baseLuck * (leader != null ? leader.DropLuckMultiplier : 1.0f);
                int gold = (int)Math.Round((140 + enemiesDefeated * 90) * (leader?.PotionGoldMultiplier ?? 1f));
                int dust = (int)Math.Round((45 + enemiesDefeated * 28) * (leader?.PotionCrystalDustMultiplier ?? 1f));
                bool dropToWorldGround = DropCombatLootToWorldGround && OnWorldMonsterLootDropped != null;

                if (!dropToWorldGround)
                    Inventory.Gold += gold;
                CrystalDust += dust;

                // Rola drops reais de Equipamentos 6 Tiers + Super Baú (Chefe 100% / General 1%) + registra monstros derrotados!
                string activePid = ActivePlanet?.PlanetId ?? "planet_terra_verde";
                int planetDanger = ActivePlanet?.DangerLevel ?? 1;
                bool arenaBossChestSpawned = false;
                float arenaDropX = HeroWorldX * 2.0f + 1.6f;
                float arenaDropZ = HeroWorldZ * 2.0f + 1.2f;
                foreach (var foe in defeatedList)
                {
                    if (!string.IsNullOrEmpty(foe.MonsterProfileId))
                        RegisterBestiaryKill(foe.MonsterProfileId);

                    var codexFoe = MonsterBestiaryCodex.GetMonster(foe.MonsterProfileId);
                    bool foeIsBoss = (codexFoe != null && codexFoe.Rank == MonsterCombatRank.UniqueBoss)
                                     || foe.HasTailSpikeFlail || foe.MaxHp >= 5000;
                    MonsterCombatRank foeRank = foeIsBoss
                        ? MonsterCombatRank.UniqueBoss
                        : (codexFoe != null ? codexFoe.Rank : MonsterCombatRank.Soldier);

                    if (foeRank == MonsterCombatRank.UniqueBoss || foeRank == MonsterCombatRank.General)
                    {
                        if (TryRollAndSpawnSuperChestFromKill(foeRank, foe.Name, arenaDropX, arenaDropZ, out _, activePid))
                        {
                            if (foeRank == MonsterCombatRank.UniqueBoss) arenaBossChestSpawned = true;
                            arenaDropX += 1.4f;
                        }
                    }
                }
                if (hadBoss && !arenaBossChestSpawned)
                {
                    TryRollAndSpawnSuperChestFromKill(MonsterCombatRank.UniqueBoss, "Chefe da Arena", arenaDropX, arenaDropZ, out _, activePid);
                }
                var arenaGearDrops = SixTierLootAndShopCatalog.RollBattleSixTierEquipmentDrops(
                    activePid, planetDanger, enemiesDefeated, hadBoss, Rng, luckMult);
                var worldGroundDrops = dropToWorldGround ? new List<RolledDropResult>(arenaGearDrops.Count) : null;
                foreach (var eqId in arenaGearDrops)
                {
                    var eqDef = ItemCatalog.Get(eqId);
                    if (dropToWorldGround)
                    {
                        worldGroundDrops.Add(new RolledDropResult
                        {
                            ItemId = eqId,
                            Quantity = 1,
                            RarityTier = eqDef != null ? eqDef.RarityTier : EquipmentRarityTier.Rare
                        });
                        Log($"✦ Drop 6 Tiers caiu no chão: {eqDef?.Name ?? eqId}");
                    }
                    else
                    {
                        TryAddSixTierEquipmentOrOverflow(eqId, eqDef, "✦ Drop 6 Tiers na Arena 360°: ");
                    }
                }
                if (dropToWorldGround && (gold > 0 || worldGroundDrops.Count > 0))
                    OnWorldMonsterLootDropped?.Invoke(gold, worldGroundDrops);

                Story.TotalCombatsWon++;
                MainStoryChroniclesCatalog.NotifyProgress(MainStory, ChronicleStageObjectiveType.WinTacticalBattles, 1);
                SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.WinCombats, 1);
                SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.DefeatMonsters, Math.Max(1, enemiesDefeated));
                DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.WinTacticalBattles, 1);
                DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.DefeatMonsters, Math.Max(1, enemiesDefeated));
                ConsumableAndFoodRules.AdvanceCombatBuffs(PlayerSquad);

                Log($"★ VITÓRIA NA ARENA LIVRE 360°! +{gold:N0} SOB · +{dust} Pó de Estrela!");

                var summaryRewards = new BattleEndRewards
                {
                    CrystalDustEarned = dust,
                    GoldEarned = gold,
                    MetalsEarned = Math.Max(4, enemiesDefeated * 3),
                    OrganicEarned = Math.Max(2, enemiesDefeated * 2),
                    MineralsEarned = Math.Max(3, enemiesDefeated * 2)
                };
                if (arenaGearDrops != null)
                    summaryRewards.CollectedLootItems.AddRange(arenaGearDrops);
                if (arenaBossChestSpawned)
                    summaryRewards.CollectedLootItems.Add("★ SUPER BAÚ DO TESOURO (3× CHANCE DE DROPS RAROS!)");

                // Entra em Victory Beat suave (1.2s por padrão) para tocar a animação Death das criaturas
                // e comemoração do herói antes de abrir o Modal de Vitória & Despojos!
                if (CombatLogicSettings.Active.VictoryBeatSeconds > 0.05f || CombatLogicSettings.Active.ShowVictoryLootModal)
                {
                    IsArenaVictoryBeatActive = true;
                    ArenaVictoryBeatRemaining = Math.Max(0.15f, CombatLogicSettings.Active.VictoryBeatSeconds);
                    PendingArenaVictoryRewards = summaryRewards;
                    PendingArenaVictorySuperChestDropped = arenaBossChestSpawned;
                    _arenaVictoryModalDispatched = false;
                    OnStateChanged?.Invoke();
                }
                else
                {
                    ConfirmArenaVictoryAndReturn();
                }
            }
            else if (ArenaCombat.IsDefeat())
            {
                ArenaCombat = null;
                IsArenaVictoryBeatActive = false;
                PendingArenaVictoryRewards = null;
                _activeChapter01BattleTag = "";
                HandlePlayerDefeatAndRespawnAtCheckpoint(out _);
            }
        }

        public void ConfirmArenaVictoryAndReturn()
        {
            if (CurrentMode != GameModeState.FreeRoamArenaCombat && !IsArenaVictoryBeatActive) return;
            IsArenaVictoryBeatActive = false;
            ArenaVictoryBeatRemaining = 0f;
            PendingArenaVictoryRewards = null;
            PendingArenaVictorySuperChestDropped = false;
            _arenaVictoryModalDispatched = false;
            ArenaCombat = null;
            CurrentMode = GameModeState.FarmAndExplore;
            ResolveChapter01BattleVictoryIfActive();
            OnStateChanged?.Invoke();
        }

        // =========================================================================
        // CAPÍTULO I — KHAR-DÛN (TERRA DE VALERIUS KORR · MAPA 1 + MAPA 2 CAVERNA)
        // =========================================================================
        public ActionResult StartChapter01KharDunCampaign()
        {
            string heroName = MainStory != null ? MainStory.GetBearerShortName() : "Kael";
            Chapter01.StartChapter01(heroName);
            _activeChapter01BattleTag = "";
            ArenaCombat = null;
            CurrentMode = GameModeState.FarmAndExplore;

            // Posiciona o herói saindo da nave acidentada (Mapa 1)
            SetHeroWorldMeters(Chapter01KharDunState.Map1HeroSpawnX, Chapter01KharDunState.Map1HeroSpawnZ);
            HeroYawDegrees = 0f;

            // Garante que o jogador inicia a 1ª batalha tutorial sozinho (antes de recrutar Valerius Korr)
            if (Party != null)
            {
                while (Party.Count > 1)
                    Party.TryRemoveLastAlly(out _);
            }
            SyncStoryPartySquadForChapter01();

            if (Chapter01.CurrentDialogueLine != null && !string.IsNullOrEmpty(Chapter01.CurrentDialogueLine.VideoCueId))
                OnChapter01VideoCue?.Invoke(Chapter01.CurrentDialogueLine.VideoCueId);

            string msg = "CAPÍTULO I INICIADO — KHAR-DÛN (MAPA 1): Você saiu da nave acidentada!";
            Log(msg);
            if (Chapter01.CurrentDialogueLine != null)
                Log($"[{Chapter01.CurrentDialogueLine.Speaker}]: \"{Chapter01.CurrentDialogueLine.Text}\"");

            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public void ExitChapter01KharDunCampaign()
        {
            if (Chapter01 == null || !Chapter01.IsActive) return;
            Chapter01.IsActive = false;
            Chapter01.CurrentMap = Chapter01MapId.None;
            _activeChapter01BattleTag = "";
            ArenaCombat = null;
            CurrentMode = GameModeState.FarmAndExplore;
            HeroWorldX = 0f;
            HeroWorldZ = 0f;
            HeroMapTile = new TileCoord(0, 0);
            Log("Retornou do Capítulo I (Khar-Dûn) para a Colônia Principal.");
            OnStateChanged?.Invoke();
        }

        public ActionResult AdvanceChapter01Dialogue()
        {
            if (!IsInChapter01KharDun || !Chapter01.HasActiveDialogue)
                return ActionResult.Fail("Nenhum diálogo ativo do Capítulo I.");

            Chapter01.AdvanceDialogue(out string completedSeq);
            if (Chapter01.HasActiveDialogue)
            {
                var line = Chapter01.CurrentDialogueLine;
                if (!string.IsNullOrEmpty(line.VideoCueId))
                    OnChapter01VideoCue?.Invoke(line.VideoCueId);
                Log($"[{line.Speaker}]: \"{line.Text}\"");
            }
            else if (completedSeq == "intro_crash_finished")
            {
                Log("Siga ao Norte pela trilha de destroços até os batedores saqueando escombros!");
            }
            else if (completedSeq == "valerius_alliance_finished")
            {
                RecruitValeriusKorrForChapter01();
                Log("Valerius Korr entrou no seu grupo! Entre no Portal da Caverna à frente para carregar o MAPA 2!");
            }

            OnStateChanged?.Invoke();
            return ActionResult.Success("Diálogo avançado.");
        }

        public Chapter01TriggerKind CheckChapter01WorldTriggers()
        {
            if (!IsInChapter01KharDun || CurrentMode != GameModeState.FarmAndExplore)
                return Chapter01TriggerKind.None;

            float wx = HeroWorldX * 1.60f;
            float wz = HeroWorldZ * 1.60f;
            var trigger = Chapter01.EvaluateProximityTrigger(wx, wz);

            switch (trigger)
            {
                case Chapter01TriggerKind.StartBattle1WeakScouts:
                    StartChapter01Battle1WeakScouts();
                    break;
                case Chapter01TriggerKind.StartBattle2StrongScouts:
                    StartChapter01Battle2StrongScouts();
                    break;
                case Chapter01TriggerKind.TriggerValeriusKorrEncounter:
                    TriggerChapter01ValeriusEncounter();
                    break;
                case Chapter01TriggerKind.EnterCavernMap2:
                    EnterChapter01CavernMap2();
                    break;
                case Chapter01TriggerKind.CollectFragment1Crystal:
                    CollectChapter01Fragment1();
                    break;
            }
            return trigger;
        }

        public ActionResult StartChapter01Battle1WeakScouts()
        {
            if (!IsInChapter01KharDun) return ActionResult.Fail("Capítulo I não está ativo.");
            _chapter01ReturnWorldX = HeroWorldX * 1.60f;
            _chapter01ReturnWorldZ = HeroWorldZ * 1.60f;
            _activeChapter01BattleTag = "ch01_battle1_weak";
            Chapter01.BeginBattle1WeakScouts();
            return StartChapter01CustomArena(
                enemyCount: Chapter01KharDunState.Battle1WeakScoutCount,
                enemyNamePrefix: "Batedor Saqueador Fraco",
                enemyHpScale: 0.42f,
                enemyLevelDelta: -2,
                banner: "1ª BATALHA (TUTORIAL): 3 Batedores Fracos saqueando os destroços! Vença para subir ao Nível 2!");
        }

        public ActionResult StartChapter01Battle2StrongScouts()
        {
            if (!IsInChapter01KharDun) return ActionResult.Fail("Capítulo I não está ativo.");
            _chapter01ReturnWorldX = HeroWorldX * 1.60f;
            _chapter01ReturnWorldZ = HeroWorldZ * 1.60f;
            _activeChapter01BattleTag = "ch01_battle2_strong";
            Chapter01.BeginBattle2StrongScouts();
            return StartChapter01CustomArena(
                enemyCount: Chapter01KharDunState.Battle2StrongScoutCount,
                enemyNamePrefix: "Batedor Veterano da Horda",
                enemyHpScale: 0.92f,
                enemyLevelDelta: 1,
                banner: "2ª BATALHA: 4 Batedores Fortes da Horda de Valerius! Vença para subir ao Nível 3!");
        }

        public ActionResult TriggerChapter01ValeriusEncounter()
        {
            if (!IsInChapter01KharDun) return ActionResult.Fail("Capítulo I não está ativo.");
            string heroName = MainStory != null ? MainStory.GetBearerShortName() : "Kael";
            Chapter01.TriggerValeriusKorrEncounter(heroName);
            if (Chapter01.CurrentDialogueLine != null)
            {
                if (!string.IsNullOrEmpty(Chapter01.CurrentDialogueLine.VideoCueId))
                    OnChapter01VideoCue?.Invoke(Chapter01.CurrentDialogueLine.VideoCueId);
                Log($"[{Chapter01.CurrentDialogueLine.Speaker}]: \"{Chapter01.CurrentDialogueLine.Text}\"");
            }
            OnStateChanged?.Invoke();
            return ActionResult.Success("Encontro com Valerius Korr iniciado na Entrada da Caverna!");
        }

        public ActionResult EnterChapter01CavernMap2()
        {
            if (!IsInChapter01KharDun) return ActionResult.Fail("Capítulo I não está ativo.");
            if (!Chapter01.EnterCavernMap2())
                return ActionResult.Fail("Conclua o encontro com Valerius Korr antes de entrar na Caverna.");

            SetHeroWorldMeters(Chapter01KharDunState.Map2HeroSpawnX, Chapter01KharDunState.Map2HeroSpawnZ);
            HeroYawDegrees = 0f;
            string msg = "MAPA 2 CARREGADO — CAVERNA SUBTERRÂNEA DE KHAR-DÛN! Desça a escadaria até a clareira dos 4 Pilares de Luz.";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult RotateChapter01CavernPillar(int rightToLeftIndex)
        {
            if (!IsInChapter01KharDun || Chapter01.CurrentMap != Chapter01MapId.Map2_KharDunCavern)
                return ActionResult.Fail("Você precisa estar na Caverna Subterrânea (Mapa 2).");

            var newSym = Chapter01.RotatePillar(rightToLeftIndex);
            string msg = $"Pilar {rightToLeftIndex + 1}/4 (Direita→Esquerda) girado para: {Chapter01KharDunState.GetSymbolLabel(newSym)}";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult ActivateChapter01CavernPillarSeal()
        {
            if (!IsInChapter01KharDun || Chapter01.CurrentMap != Chapter01MapId.Map2_KharDunCavern)
                return ActionResult.Fail("Você precisa estar na Caverna Subterrânea (Mapa 2).");

            bool solved = Chapter01.TryActivatePillarSeal(out bool triggeredAmbush);
            if (solved)
            {
                if (MainStory != null) MainStory.ChapterPuzzleSolved = true;
                string okMsg = "ORDEM CORRETA (1º NE → 2º SE → 3º NW → 4º SW: C · ◇ · ^^ · C*)! A Ponte de Cristal se materializou sobre o abismo!";
                Log(okMsg);
                OnStateChanged?.Invoke();
                return ActionResult.Success(okMsg);
            }

            if (triggeredAmbush)
            {
                _chapter01ReturnWorldX = HeroWorldX * 1.60f;
                _chapter01ReturnWorldZ = HeroWorldZ * 1.60f;
                _activeChapter01BattleTag = "ch01_stone_ambush";
                OnChapter01StoneAmbushDropped?.Invoke(Chapter01KharDunState.StoneAmbushMonsterCount);
                return StartChapter01CustomArena(
                    enemyCount: Chapter01KharDunState.StoneAmbushMonsterCount,
                    enemyNamePrefix: "Monstro de Pedra do Teto",
                    enemyHpScale: 0.78f,
                    enemyLevelDelta: 0,
                    banner: "ORDEM ERRADA NOS PILARES! 3 Monstros de Pedra despencaram do teto da caverna!");
            }

            return ActionResult.Fail("Não foi possível ativar o selo dos pilares.");
        }

        /// <summary>
        /// Cristais do Destino como gemas: garante na bolsa todo cristal que a história já concedeu (idempotente, saves antigos
        /// migram no load) e aplica a unicidade (no máximo 1 cópia somando bolsa + encaixes de todos os heróis).
        /// Quando o Cristal Flutuante Verde do Cenário B de Khar-Dûn foi coletado, garante o Cristal da Gênese Viva
        /// (<c>relic_cristal_genese_viva</c>) e suprime <c>crystal_01_materia</c> da bolsa.
        /// </summary>
        public DestinyCrystalGems.StorySyncReport SyncDestinyCrystalGems()
        {
            var units = new List<CombatUnitState>();
            if (PlayerSquad != null) units.AddRange(PlayerSquad);
            if (ReserveSquad != null) units.AddRange(ReserveSquad);

            bool cenarioBCollected = Chapter01Trilogy != null && Chapter01Trilogy.CenarioBFloatingCrystalCollected;
            if (cenarioBCollected && units.Count > 0)
                GenesisRootsSkill.GrantFromCenarioBPedestal(units[0], Inventory);

            bool suppressMatterCrystal = cenarioBCollected
                || (Inventory != null && Inventory.GetCount(GenesisRootsSkill.RelicItemId) > 0);
            if (!suppressMatterCrystal)
            {
                for (int i = 0; i < units.Count; i++)
                    if (GenesisRootsSkill.IsUnlocked(units[i])) { suppressMatterCrystal = true; break; }
            }

            return DestinyCrystalGems.SyncWithStory(MainStory, Inventory, units, suppressMatterCrystalForGenesis: suppressMatterCrystal);
        }

        /// <summary>
        /// Itens históricos perdidos por versões antigas (antes da camada HISTÓRICO / ÚNICO dava para vender o Cristal da
        /// Gênese Viva por 1 Soberano): se a história comprova a posse (Altar do Cenário B ou skill Raízes da Gênese aprendida)
        /// e o item sumiu, ele volta para a bolsa. Idempotente. Retorna quantos itens foram restaurados.
        /// </summary>
        public int RestoreLostHistoricalItems()
        {
            if (Inventory == null) return 0;
            int restored = 0;
            bool genesis = Chapter01Trilogy != null && Chapter01Trilogy.CenarioBFloatingCrystalCollected;
            if (PlayerSquad != null) foreach (var u in PlayerSquad) genesis |= GenesisRootsSkill.IsUnlocked(u);
            if (ReserveSquad != null) foreach (var u in ReserveSquad) genesis |= GenesisRootsSkill.IsUnlocked(u);
            if (genesis && Inventory.GetCount(GenesisRootsSkill.RelicItemId) <= 0 && Inventory.AddItem(GenesisRootsSkill.RelicItemId, 1))
                restored++;
            return restored;
        }

        public ActionResult CollectChapter01Fragment1()
        {
            if (!IsInChapter01KharDun || !Chapter01.CollectFragment1Crystal())
                return ActionResult.Fail("Resolva o enigma dos 4 pilares e atravesse a ponte primeiro.");

            if (MainStory != null)
            {
                MainStory.ChapterPuzzleSolved = true;
                if (!MainStory.CollectedSwordFragmentNames.Contains("Fragmento 1/7 — Cristal da Matéria"))
                {
                    MainStory.CollectedSwordFragmentNames.Add("Fragmento 1/7 — Cristal da Matéria");
                    MainStory.SwordFragmentsCollected = Math.Max(MainStory.SwordFragmentsCollected, 1);
                }
                SyncDestinyCrystalGems(); // Cristal da Matéria cai na bolsa como gema do destino
            }
            // Recompensa de SOB/Pó de Estrela é paga uma única vez em ClaimCurrentMainStoryChapter (evita payout duplicado).
            string msg = "FRAGMENTO 1/7 (CRISTAL DA MATÉRIA) COLETADO! Conclua o Capítulo I nas Crônicas para resgatar sua recompensa.";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public void SetHeroWorldMeters(float worldMetersX, float worldMetersZ)
        {
            HeroWorldX = worldMetersX / 1.60f;
            HeroWorldZ = worldMetersZ / 1.60f;
            HeroMapTile = new TileCoord((int)Math.Round(HeroWorldX), (int)Math.Round(HeroWorldZ));
        }

        private void RecruitValeriusKorrForChapter01()
        {
            if (MainStory != null && !MainStory.RecruitedLegendaryIds.Contains("grao_arquiteto_lamina"))
                MainStory.RecruitedLegendaryIds.Add("grao_arquiteto_lamina");

            if (Party != null && !Party.Contains("party_valerius"))
            {
                Party.TryAddMember("party_valerius", out _);
            }
            if (Chapter01Trilogy != null)
                Chapter01Trilogy.RecruitValeriusKorrAtEastGate();

            EnsureValeriusKorrInPlayerSquad();
        }

        private void RemoveLegacyStarterMockAllyFromSquad()
        {
            if (PlayerSquad != null)
                PlayerSquad.RemoveAll(u => u != null && string.Equals(u.UnitId, "hero_aria", StringComparison.OrdinalIgnoreCase));
            if (ReserveSquad != null)
                ReserveSquad.RemoveAll(u => u != null && string.Equals(u.UnitId, "hero_aria", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Espada única canônica do Valerius Korr (SixTierEquipmentCatalog, OwnerHero = grao_arquiteto_lamina).</summary>
        public const string ValeriusUniqueSwordItemId = "wpn_leg_grao_arquiteto";

        private bool TryUnequipOffhandToInventory(CombatUnitState unit)
        {
            if (unit == null || string.IsNullOrEmpty(unit.EquippedShieldOrOffhandId)) return true;
            if (Inventory == null) return false;
            string off = unit.EquippedShieldOrOffhandId;
            if (!Inventory.AddItem(off, 1))
                return false;
            unit.EquippedShieldOrOffhandId = null;
            return true;
        }

        private CombatUnitState FindUniqueWeaponHolder(string weaponId, CombatUnitState excludeUnit)
        {
            if (string.IsNullOrEmpty(weaponId)) return null;
            foreach (var list in new[] { PlayerSquad, ReserveSquad })
            {
                if (list == null) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    var u = list[i];
                    if (u != null && !ReferenceEquals(u, excludeUnit)
                        && string.Equals(u.EquippedWeaponId, weaponId, StringComparison.OrdinalIgnoreCase))
                        return u;
                }
            }
            return null;
        }

        private void TryEquipUniqueWeapon(CombatUnitState unit, string weaponId)
        {
            if (unit == null || string.IsNullOrEmpty(weaponId) || unit.WeaponManuallyUnequipped) return;
            var def = ItemCatalog.Get(weaponId);
            if (def == null) return;
            bool isTwoHanded = EquipmentManager.IsTwoHandedItem(def);

            if (string.Equals(unit.EquippedWeaponId, weaponId, StringComparison.OrdinalIgnoreCase))
            {
                if (isTwoHanded && !string.IsNullOrEmpty(unit.EquippedShieldOrOffhandId))
                    TryUnequipOffhandToInventory(unit);
                return;
            }
            if (!string.IsNullOrEmpty(unit.EquippedWeaponId)) return;

            CombatUnitState holder = FindUniqueWeaponHolder(weaponId, unit);
            bool inInventory = Inventory != null && Inventory.GetCount(weaponId) > 0;

            if (unit.IsSeasonalEventMember)
            {
                // Convidado sazonal não rouba arma única já possuída pelo jogador/elenco nem duplica uma segunda cópia.
                if (holder != null || inInventory) return;
                if (isTwoHanded && !TryUnequipOffhandToInventory(unit)) return;
                unit.EquippedWeaponId = weaponId;
                return;
            }

            if (isTwoHanded && !TryUnequipOffhandToInventory(unit)) return;
            if (holder != null)
                holder.EquippedWeaponId = null;
            else if (inInventory)
                Inventory.RemoveItem(weaponId, 1);

            unit.EquippedWeaponId = weaponId;
        }

        private static string ResolveLegendaryUniqueWeaponId(CombatUnitState unit)
        {
            if (unit == null) return null;
            if (IsValeriusKorrUnit(unit)) return ValeriusUniqueSwordItemId;
            if (IsAureliaSolisUnit(unit)) return AureliaUniqueLanceItemId;

            string cls = (unit.ArcanaClassId ?? unit.BaseLineageId ?? string.Empty).Trim().ToLowerInvariant();
            string uid = (unit.UnitId ?? string.Empty).Trim().ToLowerInvariant();
            if (cls == "engenheiro_balistico" || uid == "party_dante" || uid == "dante_ferros") return "wpn_leg_engenheiro";
            if (cls == "quebradora_sistemas" || uid == "party_rhea" || uid == "rhea_voss") return "wpn_leg_quebradora";
            if (cls == "inquisidor_psionico" || uid == "party_lucien" || uid == "lucien_vey") return "wpn_leg_inquisidor";
            if (cls == "hibrida_draconica" || uid == "party_nyra" || uid == "nyra_astria") return "wpn_leg_hibrida";
            if (cls == "mercenario_dimensional" || uid == "party_kieran" || uid == "kieran_ashvale") return "wpn_leg_mercenario";
            if (cls == "gemeos_anomalia" || cls == "gemea_celeste" || cls == "gemeo_abissal" || uid == "party_selene" || uid == "party_noxian" || uid == "selene_vaelor" || uid == "noxian_vaelor") return "wpn_leg_gemeos";
            if (cls == "corsario_estelar" || uid == "party_darian" || uid == "darian_locke") return "wpn_leg_corsario";
            return null;
        }

        /// <summary>
        /// Valerius Korr entra (e saves antigos são migrados) com a espada única dele na Mão Direita.
        /// Nunca duplica: se já existe em outro herói ou na mochila, move essa mesma cópia; só cria se não existir em lugar nenhum.
        /// Só age com a Mão Direita vazia (não substitui uma arma escolhida pelo jogador). Item histórico: não vende nem descarta.
        /// </summary>
        public void EnsureValeriusUniqueSword(CombatUnitState valerius)
        {
            TryEquipUniqueWeapon(valerius, ValeriusUniqueSwordItemId);
        }

        /// <summary>Lança única de 2 mãos canônica de Aurelia / Angelica Solis (SixTierEquipmentCatalog, OwnerHero = paladina_solar).</summary>
        public const string AureliaUniqueLanceItemId = "wpn_leg_paladina_solar";

        /// <summary>
        /// Garante que Aurelia Solis empunhe sua Lança Solar de 2 Mãos única (wpn_leg_paladina_solar)
        /// e nunca carregue escudo na mão esquerda junto da lança de 2 mãos (devolve eventual escudo à mochila sem perdê-lo).
        /// Nunca duplica a arma única nem sobrescreve outra arma escolhida pelo jogador.
        /// </summary>
        public void EnsureAureliaUniqueSolarLance(CombatUnitState aurelia)
        {
            TryEquipUniqueWeapon(aurelia, AureliaUniqueLanceItemId);
        }

        /// <summary>
        /// Garante a arma única canônica correspondente a qualquer um dos 9 Heróis Lendários quando o slot está vazio
        /// e não foi desequipado manualmente (nunca sobrescreve arma escolhida pelo jogador).
        /// </summary>
        public void EnsureUniqueWeaponForLegendaryUnit(CombatUnitState unit)
        {
            if (unit == null || unit.WeaponManuallyUnequipped) return;
            string weaponId = ResolveLegendaryUniqueWeaponId(unit);
            if (!string.IsNullOrEmpty(weaponId))
                TryEquipUniqueWeapon(unit, weaponId);
        }

        private static bool IsValeriusKorrUnit(CombatUnitState u)
        {
            if (u == null) return false;
            if (string.Equals(u.UnitId, "party_valerius", StringComparison.OrdinalIgnoreCase)
                || string.Equals(u.UnitId, PartyCompanionIds.ValeriusKorr, StringComparison.OrdinalIgnoreCase)
                || string.Equals(u.ArcanaClassId, PartyCompanionIds.ValeriusLegendaryId, StringComparison.OrdinalIgnoreCase))
                return true;
            return !string.IsNullOrEmpty(u.Name) && u.Name.IndexOf("Valerius", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsAureliaSolisUnit(CombatUnitState u)
        {
            if (u == null) return false;
            if (string.Equals(u.UnitId, "party_aurelia", StringComparison.OrdinalIgnoreCase)
                || string.Equals(u.UnitId, "party_aurelia_solis", StringComparison.OrdinalIgnoreCase)
                || string.Equals(u.UnitId, "party_angelica", StringComparison.OrdinalIgnoreCase)
                || string.Equals(u.UnitId, "party_event_paladina_solar", StringComparison.OrdinalIgnoreCase)
                || string.Equals(u.ArcanaClassId, "paladina_solar", StringComparison.OrdinalIgnoreCase)
                || string.Equals(u.BaseLineageId, "paladina_solar", StringComparison.OrdinalIgnoreCase))
                return true;
            return !string.IsNullOrEmpty(u.Name)
                && (u.Name.IndexOf("Aurelia", StringComparison.OrdinalIgnoreCase) >= 0
                    || u.Name.IndexOf("Angelica", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>
        /// Mantém <see cref="PlayerSquad"/> coerente com a narrativa real do Capítulo I:
        /// remove o mock legado "Aria (Bio-Maga)" em saves/campanhas reais e garante o verdadeiro Valerius Korr
        /// no grupo ativo (inclusive migrando saves antigos onde o slot 2 ainda aparecia como Aria).
        /// </summary>
        public const string StarterShieldItemId = "eq_escudo_do_destino";
        public const string StarterPetItemId = "pet_partoralemao";

        /// <summary>
        /// Garante que o protagonista (masculino ou feminino) possua a Espada do Destino, o Escudo do Destino e o Pet
        /// inicial como itens reais equipados — inclusive ao migrar saves antigos onde o slot estava vazio,
        /// sem re-equipar caso o jogador já tenha desequipado para a bolsa, trocado por outro item ou equipado arma 2M.
        /// </summary>
        private CombatUnitState FindProtagonistUnitInRoster()
        {
            if (PlayerSquad != null)
            {
                for (int i = 0; i < PlayerSquad.Count; i++)
                {
                    if (PlayerSquad[i] != null && PartyLeaderSwitchRules.IsProtagonistUnit(PlayerSquad[i]))
                        return PlayerSquad[i];
                }
            }
            if (ReserveSquad != null)
            {
                for (int i = 0; i < ReserveSquad.Count; i++)
                {
                    if (ReserveSquad[i] != null && PartyLeaderSwitchRules.IsProtagonistUnit(ReserveSquad[i]))
                        return ReserveSquad[i];
                }
            }
            return PlayerSquad != null && PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
        }

        private bool IsItemOwnedInSession(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return false;
            if (Inventory != null && Inventory.GetCount(itemId) > 0) return true;
            foreach (var list in new[] { PlayerSquad, ReserveSquad })
            {
                if (list == null) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    var u = list[i];
                    if (u == null) continue;
                    foreach (var equippedId in u.EnumerateEquippedItemIds())
                    {
                        if (string.Equals(equippedId, itemId, StringComparison.OrdinalIgnoreCase))
                            return true;
                    }
                }
            }
            return false;
        }

        public void EnsureProtagonistStarterGear()
        {
            Inventory?.MigratePetsFromBag();
            if (PlayerSquad == null || PlayerSquad.Count == 0) return;
            var protagonist = FindProtagonistUnitInRoster();
            if (protagonist == null) return;

            // Quando o Avatar Customizável está ativo, NUNCA força Kael/Aelira na PT (eles são NPCs / aliados sazonais de eventos).
            // Se Kael/Aelira já estiver na PT ou Reserva, apenas preserva suas relíquias sem duplicar nada já equipado ou na bolsa.
            if (Avatar != null && Avatar.IsConfigured)
            {
                var existingCanonicalAlly = PlayerSquad.Find(u => u != null && PartyLeaderSwitchRules.IsCanonicalAllyUnit(u, out _))
                    ?? ReserveSquad?.Find(u => u != null && PartyLeaderSwitchRules.IsCanonicalAllyUnit(u, out _));
                if (existingCanonicalAlly != null)
                {
                    if (string.IsNullOrEmpty(existingCanonicalAlly.EquippedWeaponId)
                        && !existingCanonicalAlly.WeaponManuallyUnequipped
                        && !IsItemOwnedInSession(DestinyCrystalGems.SwordOfDestinyItemId))
                        existingCanonicalAlly.EquippedWeaponId = DestinyCrystalGems.SwordOfDestinyItemId;
                    if (string.IsNullOrEmpty(existingCanonicalAlly.EquippedRingId)
                        && !existingCanonicalAlly.RingManuallyUnequipped
                        && !IsItemOwnedInSession("key_anel_dimensional"))
                        existingCanonicalAlly.EquippedRingId = "key_anel_dimensional";
                }
                if (!InventorySystem.IsPetItem(protagonist.EquippedPetId) && !HasAnyPetOwnedInSession())
                    protagonist.EquippedPetId = StarterPetItemId;
                return;
            }

            if (string.IsNullOrEmpty(protagonist.EquippedWeaponId)
                && !protagonist.WeaponManuallyUnequipped
                && !IsItemOwnedInSession("wpn_espada_do_destino"))
            {
                protagonist.EquippedWeaponId = "wpn_espada_do_destino";
            }

            if (string.IsNullOrEmpty(protagonist.EquippedShieldOrOffhandId)
                && !protagonist.OffhandManuallyUnequipped
                && !HasAnyShieldOwnedInSession())
            {
                var mainDef = !string.IsNullOrEmpty(protagonist.EquippedWeaponId) ? ItemCatalog.Get(protagonist.EquippedWeaponId) : null;
                if (mainDef == null || !mainDef.IsTwoHanded)
                {
                    protagonist.EquippedShieldOrOffhandId = StarterShieldItemId;
                    if (protagonist.CurrentHp > 0)
                        protagonist.CurrentHp = Math.Min(protagonist.MaxHp, protagonist.CurrentHp);
                }
            }

            if (!InventorySystem.IsPetItem(protagonist.EquippedPetId)
                && !HasAnyPetOwnedInSession())
            {
                protagonist.EquippedPetId = StarterPetItemId;
            }
        }

        private bool HasAnyShieldOwnedInSession()
        {
            if (PlayerSquad != null)
            {
                for (int i = 0; i < PlayerSquad.Count; i++)
                {
                    if (PlayerSquad[i] != null && !string.IsNullOrEmpty(PlayerSquad[i].EquippedShieldOrOffhandId))
                        return true;
                }
            }
            if (ReserveSquad != null)
            {
                for (int i = 0; i < ReserveSquad.Count; i++)
                {
                    if (ReserveSquad[i] != null && !string.IsNullOrEmpty(ReserveSquad[i].EquippedShieldOrOffhandId))
                        return true;
                }
            }
            if (Inventory != null && Inventory.Stacks != null)
            {
                for (int i = 0; i < Inventory.Stacks.Count; i++)
                {
                    var stack = Inventory.Stacks[i];
                    if (stack == null || stack.Quantity <= 0 || string.IsNullOrEmpty(stack.ItemId)) continue;
                    var def = ItemCatalog.Get(stack.ItemId);
                    if (def != null && def.EquipSlot == EquipmentSlot.Shield)
                        return true;
                }
            }
            if (Inventory != null && Inventory.HistoricalStacks != null)
            {
                for (int i = 0; i < Inventory.HistoricalStacks.Count; i++)
                {
                    var stack = Inventory.HistoricalStacks[i];
                    if (stack == null || stack.Quantity <= 0 || string.IsNullOrEmpty(stack.ItemId)) continue;
                    var def = ItemCatalog.Get(stack.ItemId) ?? ItemCatalog.Get(stack.ItemId.ToLowerInvariant());
                    if (def != null && def.EquipSlot == EquipmentSlot.Shield)
                        return true;
                }
            }
            return false;
        }

        private bool HasAnyPetOwnedInSession()
        {
            if (PlayerSquad != null)
            {
                for (int i = 0; i < PlayerSquad.Count; i++)
                {
                    if (PlayerSquad[i] != null && InventorySystem.IsPetItem(PlayerSquad[i].EquippedPetId))
                        return true;
                }
            }
            if (ReserveSquad != null)
            {
                for (int i = 0; i < ReserveSquad.Count; i++)
                {
                    if (ReserveSquad[i] != null && InventorySystem.IsPetItem(ReserveSquad[i].EquippedPetId))
                        return true;
                }
            }
            if (Inventory != null)
            {
                if (Inventory.OwnedPetIds != null)
                {
                    for (int i = 0; i < Inventory.OwnedPetIds.Count; i++)
                    {
                        var petId = Inventory.OwnedPetIds[i];
                        if (!string.IsNullOrWhiteSpace(petId) && InventorySystem.IsPetItem(petId))
                            return true;
                    }
                }
                if (Inventory.Stacks != null)
                {
                    for (int i = 0; i < Inventory.Stacks.Count; i++)
                    {
                        var stack = Inventory.Stacks[i];
                        if (stack != null && stack.Quantity > 0 && InventorySystem.IsPetItem(stack.ItemId))
                            return true;
                    }
                }
                if (Inventory.GridPlacements != null)
                {
                    for (int i = 0; i < Inventory.GridPlacements.Count; i++)
                    {
                        var placement = Inventory.GridPlacements[i];
                        if (placement != null && placement.Quantity > 0 && InventorySystem.IsPetItem(placement.ItemId))
                            return true;
                    }
                }
                if (Inventory.OverflowMailbox != null)
                {
                    for (int i = 0; i < Inventory.OverflowMailbox.Count; i++)
                    {
                        var overflow = Inventory.OverflowMailbox[i];
                        if (overflow != null && overflow.Quantity > 0 && InventorySystem.IsPetItem(overflow.ItemId))
                            return true;
                    }
                }
            }
            return false;
        }

        public void SyncStoryPartySquadForChapter01()
        {
            SyncStoryPartySquadForChapter01Core();
            // Novo jogo e saves antigos: o protagonista oficial (Kael/Aelira) sempre presente, uma única vez.
            EnsureProtagonistInParty();
        }

        private void SyncStoryPartySquadForChapter01Core()
        {
            EnsureProtagonistStarterGear();

            bool inRealCampaign =
                IsInChapter01KharDun
                || (Avatar != null && Avatar.IsConfigured)
                || (Journey != null && (Journey.HeroCreated || Journey.CurrentStage == PlayerJourneyStage.Chapter01_KharDun));

            // Kael/Aelira nunca ficam fixos fora de um evento sazonal ativo
            if (Avatar != null && Avatar.IsConfigured)
                RemoveNonSeasonalCanonicalAlliesFromSquad();

            // Valerius Korr SÓ entra na PT quando realmente recrutado pelo evento narrativo
            // (NUNCA pelo estado default pré-carregado de PartyGroupState que contém party_valerius em new GameSession()!)
            bool valeriusRecruited =
                (Chapter01Trilogy != null && (Chapter01Trilogy.ValeriusKorrRecruited || Chapter01Trilogy.IsPartyMember(PartyCompanionIds.ValeriusKorr)))
                || (MainStory != null && MainStory.RecruitedLegendaryIds != null
                    && MainStory.RecruitedLegendaryIds.Contains(PartyCompanionIds.ValeriusLegendaryId));

            if (valeriusRecruited)
            {
                EnsureValeriusKorrInPlayerSquad();
                EnsurePlayerAvatarAtLeaderSlotIfPresent();
                SanitizePartyAndReserveRoster();
                SyncLegacyPartyIdsWithActiveSquad();
                return;
            }

            if (inRealCampaign)
            {
                RemoveLegacyStarterMockAllyFromSquad();
                // Remove Valerius Korr indevido (de saves afetados pelo antigo bug de Party.Contains("party_valerius"))
                // preservando apenas caso tenha entrado explicitamente como membro sazonal de evento
                PlayerSquad?.RemoveAll(u => IsValeriusKorrUnit(u) && !u.IsSeasonalEventMember);
                ReserveSquad?.RemoveAll(u => IsValeriusKorrUnit(u) && !u.IsSeasonalEventMember);
                ResetPartyGroupToSoloLeader();
                EnsurePlayerAvatarAtLeaderSlotIfPresent();
            }
            SanitizePartyAndReserveRoster();
            SyncLegacyPartyIdsWithActiveSquad();
        }

        public CombatUnitState EnsureValeriusKorrInPlayerSquad()
        {
            if (MainStory != null && MainStory.RecruitedLegendaryIds != null
                && !MainStory.RecruitedLegendaryIds.Contains(PartyCompanionIds.ValeriusLegendaryId))
                MainStory.RecruitedLegendaryIds.Add(PartyCompanionIds.ValeriusLegendaryId);

            CombatUnitState existingActive = PlayerSquad?.Find(IsValeriusKorrUnit);
            CombatUnitState existingReserve = existingActive == null ? ReserveSquad?.Find(IsValeriusKorrUnit) : null;
            CombatUnitState existing = existingActive ?? existingReserve;
            if (existing != null)
            {
                existing.UnitId = "party_valerius";
                existing.Name = PartyCompanionIds.ValeriusDisplayName;
                if (string.IsNullOrEmpty(existing.BaseLineageId))
                    existing.BaseLineageId = PartyCompanionIds.ValeriusLegendaryId;
                if (string.IsNullOrEmpty(existing.ArcanaClassId))
                    existing.ArcanaClassId = PartyCompanionIds.ValeriusLegendaryId;
                EnsureValeriusUniqueSword(existing);
                RemoveLegacyStarterMockAllyFromSquad();
                if (existingActive != null && Party != null && !Party.Contains("party_valerius"))
                    Party.TryAddMember("party_valerius", out _);
                return existing;
            }
            CombatUnitState leader = PlayerSquad != null && PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
            int targetLv = leader != null ? Math.Max(1, leader.Level) : 1;

            // Save antigo tinha "hero_aria" ocupando o 2º slot: converte preservando nível/pontos/itens do jogador!
            CombatUnitState legacyAriaActive = PlayerSquad?.Find(u => u != null && string.Equals(u.UnitId, "hero_aria", StringComparison.OrdinalIgnoreCase));
            CombatUnitState legacyAria = legacyAriaActive
                                         ?? ReserveSquad?.Find(u => u != null && string.Equals(u.UnitId, "hero_aria", StringComparison.OrdinalIgnoreCase));
            if (legacyAria != null)
            {
                legacyAria.UnitId = "party_valerius";
                legacyAria.Name = PartyCompanionIds.ValeriusDisplayName;
                legacyAria.ActiveJob = JobType.Vanguard;
                legacyAria.SecondaryJob = JobType.StarPaladin;
                legacyAria.ArcanaClassId = PartyCompanionIds.ValeriusLegendaryId;
                legacyAria.BaseLineageId = PartyCompanionIds.ValeriusLegendaryId;
                legacyAria.BaseMaxHp = Math.Max(legacyAria.BaseMaxHp, 135);
                legacyAria.BaseMaxMp = Math.Max(legacyAria.BaseMaxMp, 45);
                legacyAria.BaseAtk = Math.Max(legacyAria.BaseAtk, 26);
                legacyAria.BaseDef = Math.Max(legacyAria.BaseDef, 18);
                legacyAria.BaseSpeed = Math.Max(legacyAria.BaseSpeed, 13);
                if (legacyAria.CurrentHp <= 0 || legacyAria.CurrentHp > legacyAria.MaxHp)
                {
                    legacyAria.CurrentHp = legacyAria.MaxHp;
                    legacyAria.IsDowned = false;
                    legacyAria.DownedRoundsRemaining = 0;
                }
                else if (legacyAria.IsDowned)
                {
                    legacyAria.IsDowned = false;
                    legacyAria.DownedRoundsRemaining = 0;
                }
                if (legacyAria.CurrentMp > legacyAria.MaxMp)
                    legacyAria.CurrentMp = legacyAria.MaxMp;
                if (legacyAria.UnlockedSkillIds == null)
                    legacyAria.UnlockedSkillIds = new List<string>();
                string[] valSkills = { "skill_basic_strike", "leg_orl_solar_cleave", "leg_orl_void_siphon", "leg_orl_armor_shatter", "leg_orl_trinity_blade" };
                for (int i = 0; i < valSkills.Length; i++)
                    if (!legacyAria.UnlockedSkillIds.Contains(valSkills[i]))
                        legacyAria.UnlockedSkillIds.Add(valSkills[i]);
                EnsureValeriusUniqueSword(legacyAria);
                if (legacyAriaActive != null && Party != null && !Party.Contains("party_valerius"))
                    Party.TryAddMember("party_valerius", Math.Max(1, legacyAria.Level), out _);
                return legacyAria;
            }

            var valerius = new CombatUnitState
            {
                UnitId = "party_valerius",
                Name = PartyCompanionIds.ValeriusDisplayName,
                IsPlayerTeam = true,
                Level = 1,
                ActiveJob = JobType.Vanguard,
                SecondaryJob = JobType.StarPaladin,
                ArcanaClassId = PartyCompanionIds.ValeriusLegendaryId,
                BaseLineageId = PartyCompanionIds.ValeriusLegendaryId,
                BaseMaxHp = 135,
                CurrentHp = 135,
                BaseMaxMp = 45,
                CurrentMp = 45,
                BaseAtk = 26,
                BaseMag = 14,
                BaseDef = 18,
                BaseSpeed = 13,
                JobPoints = 120,
                Position = new TileCoord(-1, 0),
                UnlockedSkillIds = new List<string>
                {
                    "skill_basic_strike",
                    "leg_orl_solar_cleave",
                    "leg_orl_void_siphon",
                    "leg_orl_armor_shatter",
                    "leg_orl_trinity_blade"
                }
            };
            while (valerius.Level < targetLv)
            {
                int needed = Math.Max(1, ExperienceSystem.XpForNextLevel(valerius.Level) - valerius.Experience);
                int before = valerius.Level;
                ExperienceSystem.AwardExperience(valerius, needed, 0, null);
                if (valerius.Level <= before) break;
            }
            valerius.CurrentHp = valerius.MaxHp;
            valerius.CurrentMp = valerius.MaxMp;
            ExperienceSystem.GrantJobPoints(valerius, JobType.Vanguard, 150);
            EnsureValeriusUniqueSword(valerius);

            if (PlayerSquad != null && PlayerSquad.Count < MaxActivePartySize)
            {
                // Valerius assume o slot 2 (parceiro de mundo/IA); o protagonista Kael/Aelira desce para o slot 3.
                int at = PlayerSquad.Count > 1 && IsPermanentProtagonistCompanion(PlayerSquad[1]) ? 1 : PlayerSquad.Count;
                PlayerSquad.Insert(at, valerius);
                if (Party != null && !Party.Contains("party_valerius"))
                    Party.TryAddMember("party_valerius", Math.Max(1, valerius.Level), out _);
            }
            else if (ReserveSquad != null)
                ReserveSquad.Add(valerius);

            return valerius;
        }

        private ActionResult StartChapter01CustomArena(
            int enemyCount,
            string enemyNamePrefix,
            float enemyHpScale,
            int enemyLevelDelta,
            string banner)
        {
            var res = StartFreeRoamArenaInternal(enemyCount, isBossEncounter: false, bossName: null, whiteboxSandbox: false);
            if (!res.Ok || ArenaCombat == null)
                return res;

            int enemyIdx = 0;
            for (int i = 0; i < ArenaCombat.Combatants.Count; i++)
            {
                var c = ArenaCombat.Combatants[i];
                if (c.IsPlayerTeam) continue;
                enemyIdx++;
                c.Name = $"{enemyNamePrefix} #{enemyIdx}";
                c.Level = Math.Max(1, c.Level + enemyLevelDelta);
                c.MaxHp = Math.Max(120, (int)Math.Round(c.MaxHp * enemyHpScale));
                c.CurrentHp = c.MaxHp;
                c.Str = Math.Max(12, (int)Math.Round(c.Str * Math.Max(0.55f, enemyHpScale)));
            }
            Log(banner);
            OnStateChanged?.Invoke();
            return ActionResult.Success(banner);
        }

        private void ResolveChapter01BattleVictoryIfActive()
        {
            if (!IsInChapter01KharDun || string.IsNullOrEmpty(_activeChapter01BattleTag))
                return;

            string tag = _activeChapter01BattleTag;
            _activeChapter01BattleTag = "";
            var hero = PlayerSquad.Count > 0 ? PlayerSquad[0] : null;

            if (tag == "ch01_battle1_weak")
            {
                Chapter01.CompleteBattle1WeakScouts();
                EnsureHeroMinimumLevel(hero, targetLevel: 2, bonusJp: 60);
                SetHeroWorldMeters(_chapter01ReturnWorldX, _chapter01ReturnWorldZ);
                Log("★ 1ª BATALHA VENCIDA! Você subiu para o NÍVEL 2! Siga ao Norte na trilha — inimigos muito mais fortes à frente!");
            }
            else if (tag == "ch01_battle2_strong")
            {
                Chapter01.CompleteBattle2StrongScouts();
                EnsureHeroMinimumLevel(hero, targetLevel: 3, bonusJp: 120);
                SetHeroWorldMeters(_chapter01ReturnWorldX, _chapter01ReturnWorldZ);
                Log("★ 2ª BATALHA VENCIDA (7 batedores derrotados)! Você subiu para o NÍVEL 3! Siga até a Entrada da Caverna!");
            }
            else if (tag == "ch01_stone_ambush")
            {
                Chapter01.CompleteStoneAmbushBattle();
                if (hero != null)
                    ExperienceSystem.AwardExperience(hero, 95, 50, PlayerSquad);
                SetHeroWorldMeters(_chapter01ReturnWorldX, _chapter01ReturnWorldZ);
                Log("Monstros de Pedra derrotados! Volte aos 4 Pilares de Luz e alinhe a ordem correta da DIREITA para a ESQUERDA!");
            }
        }

        private void EnsureHeroMinimumLevel(CombatUnitState hero, int targetLevel, int bonusJp)
        {
            if (hero == null) return;
            while (hero.Level < targetLevel)
            {
                int needed = Math.Max(1, ExperienceSystem.XpForNextLevel(hero.Level) - hero.Experience);
                ExperienceSystem.AwardExperience(hero, needed, bonusJp, PlayerSquad);
                bonusJp = 0;
            }
        }

        // =========================================================================
        // RELÉS UNIFICADOS DE PROGRESSO EM MUNDO 3D (HISTÓRIA · SECUNDÁRIAS · DIÁRIAS)
        // Garantem que ações executadas em cenas 3D (Khar-Dûn, Vael-Mora, Nave-Mãe,
        // Lojas, Forja, Combate 3D e Coleta Física) alimentem 100% do backend e do HUD!
        // =========================================================================
        private bool IsSyncedDailyUtcBoardActiveForToday()
        {
            if (DailyMissions == null || string.IsNullOrWhiteSpace(LastSyncedDailyUtcDay))
                return false;
            string utcToday = DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            return string.Equals(LastSyncedDailyUtcDay, utcToday, StringComparison.Ordinal)
                && DailyMissions.TodayMissions != null
                && DailyMissions.TodayMissions.Count > 0;
        }

        public void EnsureDailyBoardUpToDate()
        {
            if (DailyMissions == null) DailyMissions = new DailyMissionBoardState();
            if (IsSyncedDailyUtcBoardActiveForToday())
                return;
            if (Clock != null && Galaxy != null)
                DailyMissionSystem.EnsureBoardForDay(DailyMissions, Clock.Day, Galaxy.GalaxySeed);
        }

        public void NotifyWorldPotionUsed(int count = 1, bool fireStateChanged = true)
        {
            if (count <= 0) return;
            EnsureDailyBoardUpToDate();
            SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.UseOrDrinkPotions, count);
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.DrinkOrUsePotions, count);
            if (fireStateChanged) OnStateChanged?.Invoke();
        }

        public void NotifyWorldTradeCompleted(int count = 1, bool fireStateChanged = true)
        {
            if (count <= 0) return;
            EnsureDailyBoardUpToDate();
            SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.CompleteTrades, count);
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CompleteTrade, count);
            if (fireStateChanged) OnStateChanged?.Invoke();
        }

        public void NotifyWorldEnemyDefeated(int count = 1, bool isBoss = false, bool fireStateChanged = true)
            => NotifyWorldEnemyDefeated(count, isBoss, fireStateChanged, countAsBattleVictory: false, bossChapterId: null);

        public void NotifyWorldEnemyDefeated(
            int count,
            bool isBoss,
            bool fireStateChanged,
            bool countAsBattleVictory,
            string bossChapterId = null)
        {
            if (count <= 0) return;
            EnsureDailyBoardUpToDate();
            SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.DefeatMonsters, count);
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.DefeatMonsters, count);
            if (countAsBattleVictory)
            {
                SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.WinCombats, 1);
                DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.WinTacticalBattles, 1);
                MainStoryChroniclesCatalog.NotifyProgress(MainStory, ChronicleStageObjectiveType.WinTacticalBattles, 1);
            }
            if (isBoss && MainStory != null && !string.IsNullOrWhiteSpace(bossChapterId))
            {
                var currentChapter = MainStoryChroniclesCatalog.GetCurrentChapter(MainStory);
                if (currentChapter != null &&
                    string.Equals(currentChapter.ChapterId, bossChapterId.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    MainStory.ChapterBossDefeated = true;
                    MainStoryChroniclesCatalog.NotifyProgress(MainStory, ChronicleStageObjectiveType.DefeatChapterBoss, 1);
                }
            }
            if (fireStateChanged) OnStateChanged?.Invoke();
        }

        public void NotifyWorldTacticalBattleWon(int count = 1, bool fireStateChanged = true)
        {
            if (count <= 0) return;
            EnsureDailyBoardUpToDate();
            SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.WinCombats, count);
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.WinTacticalBattles, count);
            MainStoryChroniclesCatalog.NotifyProgress(MainStory, ChronicleStageObjectiveType.WinTacticalBattles, count);
            if (fireStateChanged) OnStateChanged?.Invoke();
        }

        public void NotifyWorldSkillCast(int count = 1, bool fireStateChanged = true)
        {
            if (count <= 0) return;
            EnsureDailyBoardUpToDate();
            SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.CastSkillsOrMagic, count);
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CastMagicOrSkills, count);
            if (fireStateChanged) OnStateChanged?.Invoke();
        }

        public void NotifyWorldResourceGathered(bool isMining, int amount = 1, bool fireStateChanged = true)
        {
            if (amount <= 0) return;
            EnsureDailyBoardUpToDate();
            MainStoryChroniclesCatalog.NotifyProgress(MainStory, ChronicleStageObjectiveType.HarvestOrGather, amount);
            if (isMining)
            {
                SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.MineResources, amount);
                DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.MineResources, amount);
            }
            else
            {
                SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.HarvestCrops, amount);
                DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.HarvestCrops, amount);
            }
            if (fireStateChanged) OnStateChanged?.Invoke();
        }

        public void NotifyWorldCraftOrCook(int count = 1, bool fireStateChanged = true)
        {
            if (count <= 0) return;
            EnsureDailyBoardUpToDate();
            SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.CraftItemsOrPotions, count);
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CraftItemOrPotion, count);
            if (fireStateChanged) OnStateChanged?.Invoke();
        }

        public void NotifyWorldPlanetVisited(string planetId, bool fireStateChanged = true)
        {
            EnsureDailyBoardUpToDate();
            bool newlyVisited = !string.IsNullOrWhiteSpace(planetId)
                                && Story != null
                                && Story.VisitedPlanetIds != null
                                && !Story.VisitedPlanetIds.Contains(planetId);
            if (newlyVisited)
            {
                Story.VisitedPlanetIds.Add(planetId);
                SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.VisitPlanets, 1);
            }
            MainStoryChroniclesCatalog.NotifyProgress(MainStory, ChronicleStageObjectiveType.VisitWorldPlanet, 1);
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.VisitAnyPlanet, 1);
            if (fireStateChanged) OnStateChanged?.Invoke();
        }

        // =========================================================================
        // 2º PILAR — MISSÕES SECUNDÁRIAS (RECOMPENSAS & DESBLOQUEIO DE CLASSES ARCANAS)
        // =========================================================================
        public ActionResult AcceptSideQuest(string questId)
        {
            if (MainStory != null)
                MainStoryChroniclesCatalog.AdvancePastCompletedChapters(MainStory);
            int currentChapterIndex = MainStory != null ? MainStory.CurrentChapterIndex : 0;
            bool ok = SideQuestCatalog.AcceptQuest(SideQuests, questId, currentChapterIndex, out string msg);
            if (!ok) return ActionResult.Fail(msg);
            var body = new SideQuestAcceptBody
            {
                accountId = ActiveAccountId ?? "",
                questId = questId
            };
            TrySyncStoryOnline((api, token) => api.AcceptSideQuest(token, body, blocking: false, null));
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult TrackSideQuest(string questId)
        {
            var def = SideQuestCatalog.Get(questId);
            if (def == null) return ActionResult.Fail("Missão secundária inválida.");
            SideQuests.TrackedSideQuestId = questId;
            OnStateChanged?.Invoke();
            return ActionResult.Success($"Rastreando missão secundária: {def.Title}");
        }

        public ActionResult ClaimSideQuest(string questId)
        {
            var def = SideQuestCatalog.Get(questId);
            if (def == null) return ActionResult.Fail("Missão secundária não encontrada.");

            if (MainStory != null)
                MainStoryChroniclesCatalog.AdvancePastCompletedChapters(MainStory);
            int currentChapterIndex = MainStory != null ? MainStory.CurrentChapterIndex : 0;
            var status = SideQuestCatalog.GetStatus(SideQuests, questId, currentChapterIndex);
            if (status != SideQuestStatus.ReadyToClaim)
                return ActionResult.Fail($"Missão '{def.Title}' ainda não está pronta para resgate (Status: {status}).");

            CombatUnitState leader = PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
            int gold = (int)Math.Round(def.RewardGold * (leader != null ? leader.PotionGoldMultiplier : 1.0f));
            int dust = (int)Math.Round(def.RewardCrystalDust * (leader != null ? leader.PotionCrystalDustMultiplier : 1.0f));
            int xp = (int)Math.Round(def.RewardXp * (leader != null ? leader.PotionXpMultiplier : 1.0f));
            int jp = (int)Math.Round(def.RewardJp * (leader != null ? leader.PotionJpMultiplier : 1.0f));

            var entry = SideQuests.AcceptedQuests?.Find(a => a != null && string.Equals(a.QuestId, questId, StringComparison.OrdinalIgnoreCase));
            if (entry != null) entry.Completed = true;
            if (SideQuests.CompletedQuestIds != null && !SideQuests.CompletedQuestIds.Exists(id => string.Equals(id, questId, StringComparison.OrdinalIgnoreCase)))
                SideQuests.CompletedQuestIds.Add(questId);
            if (string.Equals(SideQuests.TrackedSideQuestId, questId, StringComparison.OrdinalIgnoreCase))
                SideQuests.TrackedSideQuestId = "";

            if (Inventory != null)
                Inventory.Gold += gold;
            CrystalDust += dust;
            if (!string.IsNullOrEmpty(def.RewardItemId) && def.RewardItemQty > 0)
                TryAddItemOrOverflow(def.RewardItemId, def.RewardItemQty, out _, out _);
            string bonusGearMsg = "";
            if (!string.IsNullOrEmpty(def.BonusEquipmentRewardItemId) && ItemCatalog.Get(def.BonusEquipmentRewardItemId) != null)
            {
                TryAddItemOrOverflow(def.BonusEquipmentRewardItemId, 1, out _, out _);
                bonusGearMsg = $" · ✦ Equipamento: {ItemCatalog.Get(def.BonusEquipmentRewardItemId).Name}";
            }

            foreach (var u in PlayerSquad)
                ExperienceSystem.AwardExperience(u, xp, jp, null);

            string classMsg = "";
            if (!string.IsNullOrEmpty(def.UnlocksArcanaClassId))
            {
                SideQuests.UnlockClass(def.UnlocksArcanaClassId);
                if (def.HasJobTypeUnlock && leader != null && !leader.StudiedUnlockedJobs.Contains(def.UnlocksJobType))
                    leader.StudiedUnlockedJobs.Add(def.UnlocksJobType);

                var starterWpn = WeaponTierAndCrystalLootSystem.GetWeaponForOwner(def.UnlocksArcanaClassId);
                classMsg = $" [CLASSE DESBLOQUEADA: {def.UnlocksClassDisplayName}" +
                           (starterWpn != null ? $" + Arma Única: {starterWpn.Name}]" : "]");
            }

            string accountId = ActiveAccountId ?? "";
            var acceptBody = new SideQuestAcceptBody
            {
                accountId = accountId,
                questId = questId
            };
            var claimBody = new SideQuestClaimBody
            {
                accountId = accountId,
                questId = questId,
                progress = def.RequiredCount
            };
            int totalRequired = Math.Max(1, def.RequiredCount);

            void SendClaim()
            {
                TrySyncStoryOnline((api, token) => api.ClaimSideQuest(token, claimBody, blocking: false, null));
            }

            void SendProgressBatch(int remaining)
            {
                if (remaining <= 0)
                {
                    SendClaim();
                    return;
                }
                int delta = Math.Min(StoryBackendApiClient.MaxSideProgressDelta, remaining);
                var progBody = new SideQuestProgressBody
                {
                    accountId = accountId,
                    questId = questId,
                    amount = delta
                };
                TrySyncStoryOnline((api, token) => api.ProgressSideQuest(token, progBody, blocking: false, progRes =>
                {
                    if (progRes == null || !progRes.Ok || !progRes.Body.ok)
                        return;
                    if ((progRes.Body.target > 0 && progRes.Body.progress >= progRes.Body.target)
                        || string.Equals(progRes.Body.status, "completed", StringComparison.OrdinalIgnoreCase))
                    {
                        SendClaim();
                        return;
                    }
                    SendProgressBatch(remaining - delta);
                }));
            }

            TrySyncStoryOnline((api, token) => api.AcceptSideQuest(token, acceptBody, blocking: false, acceptRes =>
            {
                bool acceptedOk = (acceptRes != null && acceptRes.Ok && acceptRes.Body.ok)
                    || (acceptRes != null && acceptRes.Status == 409 && acceptRes.Body != null
                        && string.Equals(acceptRes.Body.code, "already_accepted", StringComparison.OrdinalIgnoreCase));
                if (!acceptedOk)
                    return;
                SendProgressBatch(totalRequired);
            }));

            string msg = $"Missão Secundária '{def.Title}' concluída! +{gold:N0} SOB · +{dust} Pó de Estrela · +{xp} XP · +{jp} JP.{classMsg}{bonusGearMsg}";
            TryAutoPersistActiveCampaignSlot();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult SwitchUnitArcanaClass(string unitId, string arcanaClassId)
        {
            var u = FindRosterUnit(unitId);
            if (u == null) return ActionResult.Fail("Unidade não encontrada.");
            if (!string.Equals(u.ArcanaClassId, arcanaClassId, StringComparison.OrdinalIgnoreCase) &&
                u.GetLongestActiveCooldown(out string cdSkillId, out float cdRemaining))
            {
                string cdFormatted = CombatUnitState.FormatCooldownDuration(cdRemaining);
                string skillTitle = ResolveSkillDisplayName(cdSkillId);
                return ActionResult.Fail(LocalizationCatalog.T(
                    $"Não é possível trocar a classe de {u.DisplayNameWithStars} enquanto '{skillTitle}' estiver em recarga ({cdFormatted})!",
                    $"Cannot switch {u.DisplayNameWithStars}'s class while '{skillTitle}' is on cooldown ({cdFormatted})!",
                    ActiveLanguage));
            }
            bool isUnlocked = ArcanaProfessionCatalog.IsStarterClassId(arcanaClassId)
                || SideQuests.IsClassUnlocked(arcanaClassId);
            if (!isUnlocked)
                return ActionResult.Fail($"A classe '{arcanaClassId}' ainda está bloqueada! Conclua a Missão Secundária de Classe dela para desbloquear.");

            if (ArcanaProfessionCatalog.GetProfile(arcanaClassId) != null)
            {
                if (!ArcanaProfessionCatalog.ApplyProfessionToUnit(u, arcanaClassId))
                    return ActionResult.Fail($"Não foi possível aplicar a Classe Arcana '{arcanaClassId}'.");
            }
            else
            {
                SkillTreeSystem.EnsureBaseLineageLocked(u);
                u.ArcanaClassId = arcanaClassId;
            }
            string msg = $"{u.DisplayNameWithStars} assumiu a Classe Arcana [{arcanaClassId}]!";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        // =========================================================================
        // 3º PILAR — MISSÕES DIÁRIAS (RECOMPENSAS EM PÓ DE ESTRELA & DIA A DIA)
        // =========================================================================
        /// <summary>
        /// Sincroniza o quadro diário UTC com o servidor (GET /api/dailies/today) quando online.
        /// Offline-first: se offline ou fora de PlayMode, mantém o quadro local intacto.
        /// </summary>
        public void SyncDailiesFromServerIfOnline(Action<bool> onDone = null)
        {
            var backend = VpsAccountBackend.ActiveBackend;
            if (!UnityEngine.Application.isPlaying || backend == null || !backend.IsOnline || string.IsNullOrWhiteSpace(backend.ActivePlayToken))
            {
                onDone?.Invoke(false);
                return;
            }

            string expectedCampaignId = CampaignId;
            int expectedEpoch = _campaignEpoch;

            TrySyncStoryOnline((api, token) => api.GetDailiesToday(token, blocking: false, res =>
            {
                if (_disposed || _campaignEpoch != expectedEpoch || !string.Equals(CampaignId, expectedCampaignId, StringComparison.Ordinal))
                {
                    onDone?.Invoke(false);
                    return;
                }
                if (res == null || !res.Ok || res.Body == null || !res.Body.ok)
                {
                    onDone?.Invoke(false);
                    return;
                }

                if (DailyMissions == null) DailyMissions = new DailyMissionBoardState();
                string incomingUtcDay = (res.Body.utcDay ?? "").Trim();
                bool dayChanged = !string.IsNullOrEmpty(incomingUtcDay)
                    && !string.Equals(LastSyncedDailyUtcDay, incomingUtcDay, StringComparison.Ordinal);

                DailyMissions.DailyStreakDays = Math.Max(0, res.Body.streakDays);
                DailyMissions.FullCompletionChestClaimed = (!dayChanged && DailyMissions.FullCompletionChestClaimed) || res.Body.chestClaimed;
                if (dayChanged && DailyMissions.TodayMissions != null)
                {
                    for (int i = 0; i < DailyMissions.TodayMissions.Count; i++)
                    {
                        var stale = DailyMissions.TodayMissions[i];
                        if (stale == null) continue;
                        stale.CurrentCount = 0;
                        stale.Claimed = false;
                    }
                }
                if (!string.IsNullOrEmpty(incomingUtcDay))
                    LastSyncedDailyUtcDay = incomingUtcDay;

                if (res.Body.missions != null && res.Body.missions.Count > 0)
                {
                    var templates = DailyMissionSystem.AllTemplates;
                    var synced = new List<DailyMissionInstance>(res.Body.missions.Count);
                    for (int i = 0; i < res.Body.missions.Count; i++)
                    {
                        var dto = res.Body.missions[i];
                        if (dto == null || string.IsNullOrWhiteSpace(dto.templateId)) continue;
                        DailyMissionTemplate tpl = null;
                        for (int t = 0; t < templates.Count; t++)
                        {
                            if (string.Equals(templates[t].TemplateId, dto.templateId, StringComparison.OrdinalIgnoreCase))
                            {
                                tpl = templates[t];
                                break;
                            }
                        }

                        var existing = DailyMissions.TodayMissions.Find(x =>
                            x != null && string.Equals(x.TemplateId, dto.templateId, StringComparison.OrdinalIgnoreCase));
                        int target = dto.target > 0 ? dto.target : (tpl != null ? tpl.TargetCount : 1);
                        int localProgress = (!dayChanged && existing != null) ? existing.CurrentCount : 0;
                        bool localClaimed = !dayChanged && existing != null && existing.Claimed;
                        int progress = Math.Max(localProgress, dto.progress);
                        progress = Math.Min(target, Math.Max(0, progress));

                        synced.Add(new DailyMissionInstance
                        {
                            TemplateId = dto.templateId,
                            Title = !string.IsNullOrWhiteSpace(dto.title) ? dto.title : (tpl != null ? tpl.Title : dto.templateId),
                            Description = tpl != null ? tpl.Description : (existing != null ? existing.Description : ""),
                            TaskType = tpl != null ? tpl.TaskType : (existing != null ? existing.TaskType : DailyTaskType.HarvestCrops),
                            CurrentCount = progress,
                            TargetCount = target,
                            RewardCrystalDust = dto.rewardDust > 0 ? dto.rewardDust : (tpl != null ? tpl.RewardCrystalDust : 0),
                            RewardGold = dto.rewardGold > 0 ? dto.rewardGold : (tpl != null ? tpl.RewardGold : 0),
                            RewardJp = dto.rewardJp > 0 ? dto.rewardJp : (tpl != null ? tpl.RewardJp : 0),
                            RewardItemId = tpl != null ? tpl.RewardItemId : (existing != null ? existing.RewardItemId : ""),
                            RewardItemQty = tpl != null ? tpl.RewardItemQty : (existing != null ? existing.RewardItemQty : 1),
                            Claimed = localClaimed || dto.claimed
                        });
                    }
                    if (synced.Count > 0)
                    {
                        DailyMissions.TodayMissions.Clear();
                        DailyMissions.TodayMissions.AddRange(synced);
                        if (Clock != null) DailyMissions.ActiveDayNumber = Clock.Day;
                    }
                }

                OnStateChanged?.Invoke();
                onDone?.Invoke(true);
            }));
        }

        private void SyncClaimedDailiesOnlineThen(
            List<(DailyProgressBody progress, DailyClaimBody claim)> updates,
            Action thenSendChestClaim)
        {
            if (updates == null || updates.Count == 0)
            {
                thenSendChestClaim?.Invoke();
                return;
            }

            void SendAt(int idx)
            {
                if (idx >= updates.Count)
                {
                    thenSendChestClaim?.Invoke();
                    return;
                }
                var entry = updates[idx];
                TrySyncStoryOnline((api, token) => api.ProgressDaily(token, entry.progress, blocking: false, _ =>
                    TrySyncStoryOnline((api2, token2) => api2.ClaimDaily(token2, entry.claim, blocking: false, claimRes =>
                    {
                        bool alreadyClaimed = claimRes != null && claimRes.Status == 409 && claimRes.Body != null
                            && string.Equals(claimRes.Body.code, "already_claimed", StringComparison.OrdinalIgnoreCase);
                        bool ok = claimRes != null && claimRes.Ok && claimRes.Body != null && claimRes.Body.ok;
                        if (!ok && !alreadyClaimed)
                        {
                            int status = claimRes != null ? claimRes.Status : 0;
                            string code = claimRes?.Body != null ? (claimRes.Body.code ?? "") : "";
                            string err = claimRes?.Body != null ? (claimRes.Body.error ?? "") : "";
                            UnityEngine.Debug.LogWarning(
                                $"[DailySync] ClaimDaily failed for {entry.claim?.templateId}: status={status}, code={code}, error={err}");
                        }
                        SendAt(idx + 1);
                    }))));
            }

            SendAt(0);
        }

        public ActionResult ClaimDailyMission(string templateId)
        {
            EnsureDailyBoardUpToDate();
            if (DailyMissions?.TodayMissions == null)
                return ActionResult.Fail("Missão diária não encontrada no quadro de hoje.");
            var m = DailyMissions.TodayMissions.Find(x => x != null && string.Equals(x.TemplateId, templateId, StringComparison.OrdinalIgnoreCase));
            if (m == null) return ActionResult.Fail("Missão diária não encontrada no quadro de hoje.");
            if (m.Claimed) return ActionResult.Fail($"A diária '{m.Title}' já foi resgatada hoje.");
            if (!m.IsReadyToClaim) return ActionResult.Fail($"Progresso insuficiente em '{m.Title}': {m.CurrentCount}/{m.TargetCount}.");

            CombatUnitState leader = PlayerSquad != null && PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
            float dustMult = DailyMissions.StreakCrystalDustMultiplier * (leader != null ? leader.PotionCrystalDustMultiplier : 1.0f);
            float goldMult = leader != null ? leader.PotionGoldMultiplier : 1.0f;
            float jpMult = leader != null ? leader.PotionJpMultiplier : 1.0f;

            int dust = Math.Max(1, (int)Math.Round(m.RewardCrystalDust * dustMult));
            int gold = Math.Max(1, (int)Math.Round(m.RewardGold * goldMult));
            int jp = Math.Max(1, (int)Math.Round(m.RewardJp * jpMult));

            m.Claimed = true;
            DailyMissions.TotalDailiesCompletedEver++;

            CrystalDust += dust;
            if (Inventory != null)
                Inventory.Gold += gold;
            if (!string.IsNullOrEmpty(m.RewardItemId) && m.RewardItemQty > 0)
                TryAddItemOrOverflow(m.RewardItemId, m.RewardItemQty, out _, out _);

            if (PlayerSquad != null)
            {
                foreach (var u in PlayerSquad)
                {
                    if (u != null)
                        ExperienceSystem.GrantJobPoints(u, u.ActiveJob, jp);
                }
            }

            var progressBody = new DailyProgressBody
            {
                accountId = ActiveAccountId ?? "",
                templateId = m.TemplateId,
                amount = Math.Max(1, m.TargetCount)
            };
            var dailyBody = new DailyClaimBody
            {
                accountId = ActiveAccountId ?? "",
                templateId = m.TemplateId
            };
            TrySyncStoryOnline((api, token) => api.ProgressDaily(token, progressBody, blocking: false, _ =>
                TrySyncStoryOnline((api2, token2) => api2.ClaimDaily(token2, dailyBody, blocking: false, claimRes =>
                {
                    bool alreadyClaimed = claimRes != null && claimRes.Status == 409 && claimRes.Body != null
                        && string.Equals(claimRes.Body.code, "already_claimed", StringComparison.OrdinalIgnoreCase);
                    bool ok = claimRes != null && claimRes.Ok && claimRes.Body != null && claimRes.Body.ok;
                    if (!ok && !alreadyClaimed)
                    {
                        int status = claimRes != null ? claimRes.Status : 0;
                        string code = claimRes?.Body != null ? (claimRes.Body.code ?? "") : "";
                        string err = claimRes?.Body != null ? (claimRes.Body.error ?? "") : "";
                        UnityEngine.Debug.LogWarning(
                            $"[DailySync] ClaimDaily failed for {dailyBody.templateId}: status={status}, code={code}, error={err}");
                    }
                }))));

            string chestHint = DailyMissions.IsFullChestReady ? " [BAÚ CÓSMICO DIÁRIO 5/5 PRONTO!]" : "";
            string msg = $"[Diária Concluída] {m.Title}: +{dust} Pó de Estrela · +{gold:N0} SOB · +{jp} JP!{chestHint}";
            TryAutoPersistActiveCampaignSlot();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult ClaimDailyCompletionChest()
        {
            EnsureDailyBoardUpToDate();
            if (DailyMissions == null || DailyMissions.TodayMissions == null)
                return ActionResult.Fail("Quadro de missões diárias indisponível.");
            if (DailyMissions.FullCompletionChestClaimed)
                return ActionResult.Fail("O Baú Cósmico Diário de hoje já foi resgatado.");
            if (!DailyMissions.IsFullChestReady)
                return ActionResult.Fail($"Complete todas as 5 missões diárias de hoje ({DailyMissions.ClaimedCountToday}/{DailyMissions.TodayMissions.Count}) para abrir o Baú Cósmico!");

            DailyMissions.DailyStreakDays++;
            DailyMissions.FullCompletionChestClaimed = true;

            CombatUnitState leader = PlayerSquad != null && PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
            float dustMult = DailyMissions.StreakCrystalDustMultiplier * (leader != null ? leader.PotionCrystalDustMultiplier : 1.0f);
            int dust = (int)Math.Round(DailyMissionSystem.DailyChestBaseCrystalDust * dustMult);
            int gold = DailyMissionSystem.DailyChestBaseGold;

            CrystalDust += dust;
            if (Inventory != null)
                Inventory.Gold += gold;
            TryAddItemOrOverflow(DailyMissionSystem.DailyChestBonusItemId, 1, out _, out _);

            string accountId = ActiveAccountId ?? "";
            var missionSyncBatch = new List<(DailyProgressBody progress, DailyClaimBody claim)>(DailyMissions.TodayMissions.Count);
            for (int i = 0; i < DailyMissions.TodayMissions.Count; i++)
            {
                var dm = DailyMissions.TodayMissions[i];
                if (dm == null || string.IsNullOrWhiteSpace(dm.TemplateId)) continue;
                if (!dm.Claimed && !dm.IsReadyToClaim) continue;
                missionSyncBatch.Add((
                    new DailyProgressBody
                    {
                        accountId = accountId,
                        templateId = dm.TemplateId,
                        amount = Math.Max(1, dm.TargetCount)
                    },
                    new DailyClaimBody
                    {
                        accountId = accountId,
                        templateId = dm.TemplateId
                    }));
            }
            var chestBody = new DailyChestClaimBody
            {
                accountId = accountId
            };
            SyncClaimedDailiesOnlineThen(missionSyncBatch, () =>
                TrySyncStoryOnline((api, token) => api.ClaimDailyChest(token, chestBody, blocking: false, chestRes =>
                {
                    bool alreadyClaimed = chestRes != null && chestRes.Status == 409 && chestRes.Body != null
                        && string.Equals(chestRes.Body.code, "already_claimed", StringComparison.OrdinalIgnoreCase);
                    bool ok = chestRes != null && chestRes.Ok && chestRes.Body != null && chestRes.Body.ok;
                    if (!ok && !alreadyClaimed)
                    {
                        int status = chestRes != null ? chestRes.Status : 0;
                        string code = chestRes?.Body != null ? (chestRes.Body.code ?? "") : "";
                        string err = chestRes?.Body != null ? (chestRes.Body.error ?? "") : "";
                        UnityEngine.Debug.LogWarning(
                            $"[DailySync] ClaimDailyChest failed: status={status}, code={code}, error={err}");
                    }
                })));

            string msg = $"[BAÚ CÓSMICO DIÁRIO 5/5] +{dust} Pó de Estrela · +{gold:N0} SOB · 1x Elixir Supremo da Borboleta de ANU! (Sequência: {DailyMissions.DailyStreakDays} dia(s)!)";
            TryAutoPersistActiveCampaignSlot();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public bool GetActiveQuestObjectiveMarker(out int tx, out int tz, out string label)
        {
            var ch = MainStoryChroniclesCatalog.GetCurrentChapter(MainStory);
            if (ch != null)
            {
                tx = ch.ObjectiveTileX;
                tz = ch.ObjectiveTileZ;
                label = $"{ch.ActLabel}: {ch.Title}";
                return true;
            }
            if (!string.IsNullOrEmpty(SideQuests.TrackedSideQuestId))
            {
                var sq = SideQuestCatalog.Get(SideQuests.TrackedSideQuestId);
                if (sq != null && !SideQuests.CompletedQuestIds.Contains(sq.QuestId))
                {
                    tx = sq.ObjectiveTileX;
                    tz = sq.ObjectiveTileZ;
                    label = sq.Title;
                    return true;
                }
            }
            tx = 0; tz = 0; label = "";
            return false;
        }

        public HudHeaderSnapshot GetHudHeaderSnapshot()
        {
            CombatUnitState hero = PlayerSquad != null && PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
            int hpCur = hero != null ? Math.Max(0, hero.CurrentHp) : 0;
            int hpMax = hero != null ? Math.Max(1, hero.MaxHp) : 1;
            int mpCur = hero != null ? Math.Max(0, hero.CurrentMp) : 0;
            int mpMax = hero != null ? Math.Max(1, hero.MaxMp) : 1;

            float hpNorm = Math.Max(0f, Math.Min(1f, (float)hpCur / hpMax));
            float mpNorm = Math.Max(0f, Math.Min(1f, (float)mpCur / mpMax));

            var planet = ActivePlanet;
            return new HudHeaderSnapshot
            {
                HeroName = hero != null ? hero.Name : "Herói",
                HeroLevel = hero != null ? hero.Level : 1,
                HpCurrent = hpCur,
                HpMax = hpMax,
                HpNormalized = hpNorm,
                HpPercentInt = (int)Math.Round(hpNorm * 100f),
                MpCurrent = mpCur,
                MpMax = mpMax,
                MpNormalized = mpNorm,
                MpPercentInt = (int)Math.Round(mpNorm * 100f),
                Metals = ResourceMine != null ? ResourceMine.Metals : 0,
                OrganicMatter = ResourceMine != null ? ResourceMine.OrganicMatter : 0,
                Minerals = ResourceMine != null ? ResourceMine.Minerals : 0,
                Gold = Inventory != null ? Inventory.Gold : 0,
                CrystalDust = CrystalDust,
                Hour = Clock != null ? Clock.Hour : 12,
                Minute = Clock != null ? Clock.Minute : 0,
                Second = Clock != null ? Clock.Second : 0,
                Day = Clock != null ? Clock.Day : 1,
                DayPhase = Clock != null ? Clock.CurrentPhase : PlanetaryDayPhase.Day,
                PlanetName = planet != null ? planet.Name : "Terra Verde",
                SyncWithRealWorldClock = Clock != null && Clock.SyncWithRealWorldClock
            };
        }

        public void Log(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            RecentLogs.Add(message);
            if (RecentLogs.Count > 40) RecentLogs.RemoveAt(0);
            OnLogAdded?.Invoke(message);
        }

        private void TryAddSixTierEquipmentOrOverflow(
            string eqId,
            ItemDefinition eqDef,
            string successLogPrefix,
            ItemQuality quality = ItemQuality.Normal)
        {
            string itemName = eqDef?.Name ?? eqId;
            if (Inventory == null)
            {
                string nullMsg = $"Aviso: inventário indisponível ao conceder equipamento '{itemName}'.";
                Log(nullMsg);
                OnSurvivalWarning?.Invoke(nullMsg);
                return;
            }
            if (Inventory.TryAddItemWithReason(eqId, 1, out var addReason, quality))
            {
                Log($"{successLogPrefix}{itemName}");
                NotifyStateChanged();
                return;
            }
            if (addReason == InventoryRejectReason.WeightExceeded
                || addReason == InventoryRejectReason.GridFull)
            {
                if (Inventory.OverflowMailbox == null) Inventory.OverflowMailbox = new List<ItemStack>();
                ItemStack existing = null;
                for (int i = 0; i < Inventory.OverflowMailbox.Count; i++)
                {
                    var st = Inventory.OverflowMailbox[i];
                    if (st != null && string.Equals(st.ItemId, eqId, StringComparison.OrdinalIgnoreCase) && st.Quality == quality)
                    {
                        existing = st;
                        break;
                    }
                }
                if (existing != null)
                    existing.Quantity = existing.Quantity < int.MaxValue ? existing.Quantity + 1 : int.MaxValue;
                else
                    Inventory.OverflowMailbox.Add(new ItemStack { ItemId = eqId, Quality = quality, Quantity = 1 });
                string warnMsg = $"Aviso: inventário cheio/sobrecarregado — {itemName} enviado à Caixa de Transbordo.";
                Log(warnMsg);
                OnSurvivalWarning?.Invoke(warnMsg);
                NotifyStateChanged();
                return;
            }
            string failMsg = $"Aviso: falha ao adicionar equipamento '{itemName}' ({addReason}).";
            Log(failMsg);
            OnSurvivalWarning?.Invoke(failMsg);
        }

        public void RestoreCoreState(
            GalacticClock clock,
            InventorySystem inv,
            LivestockSystem livestock,
            BaseUpgradeManager upgrades,
            StarGalaxySystem galaxy,
            TradeDiplomacyEngine trade,
            List<CombatUnitState> squad,
            ActiveSpecialEvent activeEvent,
            int stamina,
            StoryProgressState story = null,
            PvPRankingProfile pvpProfile = null,
            ResourceMineSystem resourceMine = null,
            BarracksAndFleetSystem barracksAndFleet = null,
            MedicalBackpackState medicalBackpack = null,
            HangarFleetManager hangar = null,
            int crystalDust = 50,
            MainStoryChroniclesState mainStory = null,
            SideQuestProgressState sideQuests = null,
            DailyMissionBoardState dailyMissions = null)
        {
            Galaxy = galaxy ?? Galaxy;
            Clock = clock ?? Clock;
            if (Clock != null)
            {
                Clock.SyncWithRealWorldClock = false;
                if (Clock.SecondsPerGameHour <= 1f) Clock.SecondsPerGameHour = 45f;
                if (ActivePlanet != null)
                    Clock.SetPlanetaryTimezone(ActivePlanet.PlanetaryTimezoneOffsetHours);
            }
            BindClockEvents();
            Inventory = inv ?? new InventorySystem();
            if (Inventory != null)
            {
                if (Inventory.OwnedPetIds == null) Inventory.OwnedPetIds = new List<string>();
                Inventory.FarmStacks ??= new List<ItemStack>();
                Inventory.HistoricalStacks ??= new List<ItemStack>();
                Inventory.MigratePetsFromBag();
                Inventory.MigrateFarmItemsFromBag();
                Inventory.MigrateHistoricalItemsFromBag();
                EnsureStarterMountsOwned();
            }
            IsMounted = false;
            ActiveMountMode = MountTravelMode.GroundHover;
            if (livestock != null) Livestock = livestock;
            if (upgrades != null) Upgrades = upgrades;
            if (trade != null) Trade = trade;
            if (story != null) Story = story;
            if (pvpProfile != null) PvPProfile = pvpProfile;
            if (resourceMine != null) ResourceMine = resourceMine;
            if (barracksAndFleet != null) BarracksAndFleet = barracksAndFleet;
            if (medicalBackpack != null) MedicalBackpack = medicalBackpack;
            if (hangar != null) Hangar = hangar;
            CrystalDust = crystalDust;
            if (mainStory != null) MainStory = mainStory;
            if (sideQuests != null) SideQuests = sideQuests;
            if (dailyMissions != null) DailyMissions = dailyMissions;
            if (DailyMissions == null) DailyMissions = new DailyMissionBoardState();
            DailyMissionSystem.EnsureBoardForDay(
                DailyMissions,
                Clock != null ? Clock.Day : 1,
                Galaxy != null ? Galaxy.GalaxySeed : 7742);
            PlayerSquad.Clear();
            if (squad != null && squad.Count > 0) PlayerSquad.AddRange(squad);
            SanitizePartyAndReserveRoster();
            SurvivalNeedsSystem.EnsureSquadCompanionsSatiated(PlayerSquad, ReserveSquad);
            BindInventoryEvents();
            if (Upgrades != null && Upgrades.CatchUpOfflineUpgrades(DateTime.UtcNow, Inventory, out var completedBaseModules))
            {
                HandleCompletedBaseModuleUpgrades(completedBaseModules, notifyQuests: false, persist: false);
            }
            RecalculateInventoryMaxWeight();
            Events?.RestoreEvent(activeEvent);
            Stamina = stamina;
            Combat = new TacticalCombatEngine(ActiveGrid, Rng);
            ActivePvPMatch = null;
            CurrentMode = GameModeState.FarmAndExplore;
            ClearMountCombatLock();
            OnStateChanged?.Invoke();
        }
    }
}
