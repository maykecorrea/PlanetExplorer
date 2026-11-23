using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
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
        FreeRoamArenaCombat = 5 // Arena Fechada Livre 360° (FFXI Semi Auto-Attack + MovePoints & Leis do FFT)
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
        public BarracksAndFleetSystem BarracksAndFleet { get; private set; }
        public HangarFleetManager Hangar { get; private set; }
        public MedicalBackpackState MedicalBackpack { get; private set; }
        public StarGalaxySystem Galaxy { get; private set; }
        public TradeDiplomacyEngine Trade { get; private set; }
        public StoryProgressState Story { get; private set; }
        public MainStoryChroniclesState MainStory { get; private set; }
        public SideQuestProgressState SideQuests { get; private set; }
        public DailyMissionBoardState DailyMissions { get; private set; }
        public PvPRankingProfile PvPProfile { get; private set; }
        public int CrystalDust { get; set; } = 50;
        public CheckpointDiscSaveSystem CheckpointVault { get; private set; } = new CheckpointDiscSaveSystem();
        public GameLanguage ActiveLanguage { get; private set; } = GameLanguage.BR;
        public string ActiveAccountId { get; set; } = "DEFAULT_ACC";
        public string ActiveCheckpointSlot { get; set; } = "checkpoint_slot_1";
        private LocalJsonSaveRepository _saveRepository;

        public List<CombatUnitState> PlayerSquad { get; } = new List<CombatUnitState>();
        public PartyGroupState Party { get; private set; }
        public TacticalCombatEngine Combat { get; private set; }
        public RealTimeTacticalCombatEngine ArenaCombat { get; private set; }
        public bool IsWhiteboxSandboxArena => CurrentMode == GameModeState.FreeRoamArenaCombat && ArenaCombat?.TerrainMap != null && ArenaCombat.TerrainMap.IsWhiteboxSandbox;
        public string ArenaLeaderUnitId { get; private set; }
        public string ArenaSelectedTargetId { get; private set; }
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

        public readonly Dictionary<string, WorldGrid3D> PlanetGrids = new Dictionary<string, WorldGrid3D>();
        public readonly List<string> RecentLogs = new List<string>();
        public readonly Random Rng;

        private bool _isStoryBossEncounter;
        private ChapterConsequenceStance _activeStoryEncounterStance = ChapterConsequenceStance.None;
        private string _lastBanterId = "";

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

        public GameSession(int galaxySeed = 7742)
        {
            Rng = new Random(galaxySeed);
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
            SideQuests = new SideQuestProgressState();
            DailyMissions = new DailyMissionBoardState();
            PvPProfile = new PvPRankingProfile { PlayerId = "p_" + galaxySeed, DisplayName = "Kael" };
            Party = new PartyGroupState();

            SeedStarterState();
            DailyMissionSystem.EnsureBoardForDay(DailyMissions, Clock.Day, galaxySeed);
            Clock.SetPlanetaryTimezone(ActivePlanet.PlanetaryTimezoneOffsetHours);
            BindClockEvents();
            BindInventoryEvents();
            RecalculateInventoryMaxWeight();
            RegisterExperienceRelay(this);
            Combat = new TacticalCombatEngine(ActiveGrid, Rng);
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
                EquippedPetId = "pet_partoralemao",
                UnlockedSkillIds = new List<string> { "skill_basic_strike", "skill_first_aid" }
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
            Inventory.AddItem("res_metals", 10);
            Inventory.AddItem("res_organic", 10);
            Inventory.AddItem("res_minerals", 10);

            // Os outros 3 Pets Companheiros no inventário (1 equipado por vez na Ficha [C] -> status passivos!)
            Inventory.AddItem("pet_pug", 1);
            Inventory.AddItem("pet_roundrover", 1);
            Inventory.AddItem("pet_spacesgip", 1);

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

            Trade.GenerateContractFor(Galaxy.GetPlanet("planet_oceania"), Rng);

            var grid = ActiveGrid;
            // Construções bem espaçadas pelos quadrantes da base (mapa amplo 33x33 seguro)
            grid.PlaceStructure("base_hub", 9, -2, 2, 2, true);
            grid.PlaceStructure("barn_building", -12, -10, 2, 2, true);
            grid.PlaceStructure("starship_pad", 10, 8, 3, 2, true);
            grid.PlaceStructure("planetary_mine", -12, 10, 2, 2, true);
            grid.PlaceStructure("barracks_factory", 0, -12, 2, 2, true);
            grid.PlaceStructure("embassy_comms", 9, -11, 2, 2, true);
            grid.PlaceStructure("hangar_building", 0, 12, 2, 2, true);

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

        private void HandleInventoryCapacityExceeded(InventoryRejectReason reason, string msg)
        {
            Log(msg);
            OnInventoryOverloaded?.Invoke(reason, msg, ActiveLanguage);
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
            if (_disposed || unit == null || PlayerSquad == null || !PlayerSquad.Contains(unit)) return;
            RecalculateInventoryMaxWeight();
            OnUnitLeveledUp?.Invoke(unit, levelsGained);
        }

        public void RecalculateInventoryMaxWeight()
        {
            if (Inventory == null) return;
            var leader = PlayerSquad != null && PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
            int str = leader != null ? leader.Strength : CombatUnitState.BaseAttributeBaseline;
            int sta = leader != null ? leader.Stamina : CombatUnitState.BaseAttributeBaseline;
            int bpTier = MedicalBackpack != null ? MedicalBackpack.Tier : 1;
            int siloLv = Upgrades != null ? Upgrades.SiloLevel : 1;
            Inventory.MaxWeight = InventorySystem.ComputeMaxWeight(str, sta, bpTier, siloLv);
        }

        public ActionResult SpendHeroAttributePoint(string unitId, CoreAttributeType attr)
        {
            var u = string.IsNullOrEmpty(unitId)
                ? (PlayerSquad.Count > 0 ? PlayerSquad[0] : null)
                : PlayerSquad.Find(x => x.UnitId == unitId);
            if (u == null) return ActionResult.Fail("Unidade não encontrada.");

            bool ok = ExperienceSystem.SpendAttributePoint(u, attr, ActiveLanguage, out string msg);
            if (!ok) return ActionResult.Fail(msg);

            RecalculateInventoryMaxWeight();
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult UnlockOrUpgradeUnitSkill(string unitId, string skillId)
        {
            var u = string.IsNullOrEmpty(unitId)
                ? (PlayerSquad.Count > 0 ? PlayerSquad[0] : null)
                : PlayerSquad.Find(x => x.UnitId == unitId);
            if (u == null) return ActionResult.Fail("Unidade não encontrada.");

            bool ok = SkillTreeSystem.TryUnlockOrUpgrade(u, skillId, ActiveLanguage, out string msg);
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

            if (_saveRepository != null)
                _saveRepository.WriteCheckpointEnvelope(ActiveCheckpointSlot, encryptedEnvelope);

            saved = true;
            bannerOrError = LocalizationCatalog.Format("checkpoint.saved.detail", ActiveLanguage, activatedDisc.DiscName, CheckpointVault.MonotonicSaveVersion);
            Log(bannerOrError);
            OnCheckpointSaveAttempted?.Invoke(bannerOrError, true);
            return true;
        }

        public bool HandlePlayerDefeatAndRespawnAtCheckpoint(out string status)
        {
            Combat?.EndEncounter();
            ArenaCombat = null;
            ActivePvPMatch = null;
            _isStoryBossEncounter = false;
            _activeStoryEncounterStance = ChapterConsequenceStance.None;

            string planetId = ActivePlanet?.PlanetId ?? "planet_terra_verde";
            if (!CheckpointVault.RespawnAtLastCheckpointOnDeath(
                    ActiveAccountId,
                    planetId,
                    out var respawnDisc,
                    out var respawnPos,
                    out string restoredJson,
                    out string vaultStatus))
            {
                status = vaultStatus;
                return false;
            }

            if (!string.IsNullOrEmpty(restoredJson))
            {
                var serializer = _saveRepository ?? new LocalJsonSaveRepository("__memory__");
                serializer.DeserializeFromJson(this, restoredJson);
            }

            HeroWorldX = respawnPos.X;
            HeroWorldZ = respawnPos.Z;
            HeroMapTile = new TileCoord((int)Math.Round(respawnPos.X), (int)Math.Round(respawnPos.Z));
            CurrentMode = GameModeState.FarmAndExplore;

            if (PlayerSquad != null)
            {
                for (int i = 0; i < PlayerSquad.Count; i++)
                {
                    var u = PlayerSquad[i];
                    if (u == null) continue;
                    u.IsDowned = false;
                    u.IsPermanentlyDead = false;
                    u.DownedRoundsRemaining = 0;
                    u.Statuses?.Clear();
                    u.ChargeTime = 0f;
                    u.CurrentHp = Math.Max(1, u.CurrentHp > 0 ? u.CurrentHp : u.MaxHp / 2);
                }
            }

            status = respawnDisc != null
                ? LocalizationCatalog.Format("checkpoint.respawn", ActiveLanguage, respawnDisc.DiscName)
                : vaultStatus;
            Log(status);
            OnPlayerRespawnedFromDeath?.Invoke(status);
            OnStateChanged?.Invoke();
            return true;
        }

        public WorldGrid3D GetOrCreateGrid(PlanetNode planet)
        {
            if (planet == null) throw new ArgumentNullException(nameof(planet));
            if (!PlanetGrids.TryGetValue(planet.PlanetId, out var grid))
            {
                grid = new WorldGrid3D(planet.SurfaceSeed, planet.Biome);
                // Garante 1 Mina espaçosa na superfície de cada planeta onde os robôs e seres vão minerar
                grid.PlaceStructure("planetary_mine", -12, 10, 2, 2, true);
                PlanetGrids[planet.PlanetId] = grid;
            }
            return grid;
        }

        public void Tick(float deltaSeconds)
        {
            // Tick em tempo real dos Buffs de Poções (Regen HP/s + contagem regressiva em exploração e combate!)
            var expiredPotionLogs = new List<string>();
            PotionBuffSystem.TickPotionBuffs(PlayerSquad, deltaSeconds, expiredPotionLogs);
            if (expiredPotionLogs.Count > 0)
            {
                foreach (var pl in expiredPotionLogs) Log(pl);
                OnStateChanged?.Invoke();
            }

            if (CurrentMode == GameModeState.FarmAndExplore)
            {
                Clock.Tick(deltaSeconds, paused: false);

                // 1. Mineração em tempo real
                if (ResourceMine.TickMining(Galaxy, Inventory, deltaSeconds, out string mineLog) > 0 && !string.IsNullOrEmpty(mineLog))
                {
                    Log(mineLog);
                    OnStateChanged?.Invoke();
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

                // 2c. Hangar de Naves de Combate (fila de construção em tempo real)
                var builtCombatShips = Hangar.TickProduction(deltaSeconds, out var hangarLogs);
                if (builtCombatShips.Count > 0)
                {
                    foreach (var hl in hangarLogs) Log(hl);
                    OnStateChanged?.Invoke();
                }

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
                ArenaCombat.Tick(deltaSeconds);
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
                    Inventory.AddItem(drop.BonusItemId, 1);
                var def = ItemCatalog.Get(drop.BonusItemId);
                string prefix = drop.Kind == BattlefieldDropKind.HumanCrystal ? "Equipamento recuperado de Cristal" : "Poção/Loot de Ossada";
                Log($"{prefix} ({drop.RemainsLabel}): +{drop.BonusGold}G e 1x {def?.Name ?? drop.BonusItemId}!");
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
                bool anyPlayerLowHp = false;
                foreach (var r in reports)
                {
                    if (r.Hit)
                    {
                        Log($"  → {r.TargetId}: {r.FinalAmount} ({r.Arc}, ΔAlt {r.HeightDelta})");
                        var hitAlly = PlayerSquad.Find(p => p.UnitId == r.TargetId && p.IsAlive);
                        if (hitAlly != null && hitAlly.MaxHp > 0 && ((float)hitAlly.CurrentHp / hitAlly.MaxHp) <= 0.35f)
                            anyPlayerLowHp = true;
                    }
                }
                if (anyPlayerLowHp)
                    EmitLiveCrewBanter(LiveBanterTrigger.LowHpWarning);
            }
            else
            {
                aiUnit.ChargeTime = 0f;
            }
            OnStateChanged?.Invoke();
        }

        private void CheckCombatEndConditions()
        {
            if (!Combat.IsActive || CurrentMode != GameModeState.TacticalCombat) return;

            if (Combat.IsVictory())
            {
                int totalGold = 0;
                int defeatedEnemies = 0;
                foreach (var u in Combat.Units)
                {
                    if (u.IsPlayerTeam) continue;
                    defeatedEnemies++;
                    totalGold += 35 + u.Level * 12;
                    var drops = MonsterCatalog.RollLoot(u.MonsterSpeciesId, Rng);
                    foreach (var d in drops)
                    {
                        Inventory.AddItem(d.itemId, d.quantity);
                        var def = ItemCatalog.Get(d.itemId);
                        Log($"Loot obtido: {d.quantity}x {def?.Name ?? d.itemId}");
                    }
                }
                CombatUnitState leader = PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
                float goldMult = leader != null ? leader.PotionGoldMultiplier : 1.0f;
                float dustMult = leader != null ? leader.PotionCrystalDustMultiplier : 1.0f;
                totalGold = Math.Max(1, (int)Math.Round(totalGold * goldMult));
                int earnedCrystalDust = Math.Max(10, (int)Math.Round(18 * Math.Max(1, defeatedEnemies) * dustMult));

                Inventory.Gold += totalGold;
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
                        Log($"PROVAÇÃO DA HORDA VENCIDA! {defeatedEnemies} monstros abatidos! Você sangrou no tabuleiro e salvou {anchorName}! +{totalGold}G · +{earnedCrystalDust} Pó de Cristal!");
                    }
                    else
                    {
                        Log($"CHEFE DA HISTÓRIA DERROTADO! +{totalGold}G · +{earnedCrystalDust} Pó de Cristal! Reivindique o Capítulo no painel Missões!");
                    }
                    _isStoryBossEncounter = false;
                    _activeStoryEncounterStance = ChapterConsequenceStance.None;
                }
                else if (Events.IsPirateRaidPending)
                {
                    Events.MarkCurrentEventResolved();
                    Trade.ModifyReputation(ActivePlanet.ControllingFaction, 10);
                    Log($"Invasão Pirata repelida! +{totalGold}G · +{earnedCrystalDust} Pó de Cristal e +10 reputação!");
                }
                else
                {
                    Log($"Vitória tática! +{totalGold}G · +{earnedCrystalDust} Pó de Cristal obtidos.");
                }

                Combat.EndEncounter();
                CleanupCombatSurvivorsAndPermadeath();
                EmitLiveCrewBanter(LiveBanterTrigger.AfterBattleVictory);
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
                else
                {
                    u.IsPermanentlyDead = false;
                    u.IsDowned = false;
                    u.DownedRoundsRemaining = 0;
                    if (u.CurrentHp <= 0) u.CurrentHp = Math.Max(1, u.MaxHp / 3);
                }
            }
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
                    ? $"VITÓRIA NO PVP! {sign}{delta} ELO (Atual: {PvPProfile.EloRating} · {PvPProfile.RankTitle}) · +{goldReward}G · +{jpReward} JP!"
                    : $"Derrota no PvP ({sign}{delta} ELO, Atual: {PvPProfile.EloRating}). +{goldReward}G e +{jpReward} JP de treino.");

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
                Inventory.AddItem(quest.RewardItemId, quest.RewardItemQty);

            foreach (var u in PlayerSquad)
                ExperienceSystem.AwardExperience(u, totalXp, totalJp, null);

            Story.CompletedQuestIds.Add(quest.QuestId);
            Story.CurrentQuestIndex++;
            if (Story.CurrentQuestIndex >= StoryCampaignCatalog.Quests.Count)
                Story.CampaignCompleted = true;

            string msg = $"Missão '{quest.ChapterTitle}' concluída! +{totalGold}G, +{totalXp} XP/JP.{extraMsg}";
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
                u.BonusFlatAtk = armoryBonus;
                u.BonusFlatMag = armoryBonus;
                u.CurrentHp = Math.Max(1, u.MaxHp);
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
            Clock.SleepToNextMorning();
            return ActionResult.Success("Novo dia iniciado!");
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
                    Events.CropGrowthMultiplier);
            }

            int prodCount = Livestock.AdvanceDay(
                Upgrades.BarnLevel,
                Inventory,
                Rng,
                Events.CurrentEvent?.EventType == SpecialEventType.BioBloom ? 1.5f : 1.0f);

            int minedCount = ResourceMine.AdvanceDay(Galaxy, Inventory);

            // 1. Consumo Diário de Comida das Tropas (+Tropas = +Comida por Dia)
            string foodLog = BarracksAndFleet.ConsumeDailyTroopFood(PlayerSquad, Inventory, ResourceMine);
            Log(foodLog);

            // 2. Avança 24h do estudo/treinamento das unidades em Academia (24h / 48h / 78h)
            var studyGradLogs = ExperienceSystem.AdvanceStudyHours(PlayerSquad, 24f);
            foreach (var gl in studyGradLogs) Log(gl);

            // 3. Defesa de Planetas Sem Escudo ("coloca tropas ou perde!")
            var defLogs = BarracksAndFleet.EvaluatePlanetaryDefenseWithoutShields(Galaxy, ResourceMine, Inventory, PlayerSquad);
            foreach (var dl in defLogs) Log(dl);

            // 4. Embaixada & Radar Galáctico gera reputação diplomática contínua
            if (Upgrades.PlanetaryShieldLevel >= 1)
            {
                Trade.ModifyReputation(ActivePlanet.ControllingFaction, Upgrades.PlanetaryShieldLevel);
            }

            // 5. Buffs de Comida por Dia + Regra de Sono: HP recupera, Mana SÓ recupera dormindo na Base Principal!
            ConsumableAndFoodRules.AdvanceDayBuffs(PlayerSquad);
            ConsumableAndFoodRules.ApplySleepRecovery(PlayerSquad, ActivePlanet.PlanetId, out _, out string sleepLog);
            Log(sleepLog);

            Trade.AdvanceDay();

            var evOutcome = Events.EvaluateNewDay(
                ActiveGrid,
                Clock,
                Upgrades.PlanetaryShieldLevel,
                ActivePlanet.DangerLevel,
                Rng);

            if (Upgrades.WarpDockLevel >= 2 && Galaxy.Ship.Fuel < Galaxy.Ship.MaxFuel)
                Galaxy.Ship.Fuel++;

            // 6. Renova automaticamente as 5 Missões Diárias de Pó de Cristal no novo dia!
            if (DailyMissionSystem.EnsureBoardForDay(DailyMissions, Clock.Day, Galaxy.GalaxySeed))
                Log($"[Missões Diárias] 5 novas tarefas do dia disponíveis (Recompensas em Pó de Cristal · Sequência: {DailyMissions.DailyStreakDays} dia(s))!");

            Log($"Dia {Clock.Day} ({Clock.CurrentSeason}, Ano {Clock.Year}) — Energia restaurada. Animais: {prodCount} | Mina (Robôs/Seres): +{minedCount} recursos.");
            if (!string.IsNullOrEmpty(evOutcome.LogMessage))
                Log(evOutcome.LogMessage);

            OnStateChanged?.Invoke();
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
                u.BonusFlatAtk = armoryBonus;
                u.BonusFlatMag = armoryBonus;
                u.CurrentHp = Math.Max(1, u.MaxHp);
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
            bool anyBigHit = false;
            foreach (var r in reports)
            {
                if (r.Hit)
                {
                    Log($"  → {r.TargetId}: {r.FinalAmount} ({r.Arc}, ΔAlt {r.HeightDelta}, +{r.XpEarned}XP/+{r.JpEarned}JP)");
                    if (r.FinalAmount >= 40) anyBigHit = true;
                }
                else
                    Log($"  → {r.TargetId}: Errou!");
            }
            if (anyBigHit && CurrentMode == GameModeState.TacticalCombat)
                EmitLiveCrewBanter(LiveBanterTrigger.CriticalOrBigHit);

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

        private void ApplyOrbitalBattleOutcome()
        {
            if (ActiveOrbitalBattle == null || _orbitalOutcomeApplied || ActiveOrbitalBattle.Phase != OrbitalBattlePhase.Finished)
                return;
            _orbitalOutcomeApplied = true;

            // Atualiza estatísticas e baixas reais das naves do Hangar
            foreach (var actor in ActiveOrbitalBattle.Actors)
            {
                if (!actor.IsPlayerFleet || string.IsNullOrEmpty(actor.SourceShipId)) continue;
                var hShip = Hangar.CombatShips.Find(s => s.ShipId == actor.SourceShipId);
                if (hShip == null) continue;

                if (!actor.IsAlive)
                {
                    hShip.IsDestroyed = true;
                    Log($"Hangar: {hShip.Name} foi destruída no combate orbital!");
                }
                else if (ActiveOrbitalBattle.PlayerVictory)
                {
                    hShip.BattlesWon++;
                }
            }

            if (ActiveOrbitalBattle.PlayerVictory)
            {
                var target = Galaxy.GetPlanet(ActiveOrbitalBattle.TargetPlanetId);
                if (target != null)
                {
                    target.OrbitalDefenseCleared = true;
                    int goldReward = 140 + ActiveOrbitalBattle.EnemiesDestroyed * 75;
                    int salvageMetals = 4 + ActiveOrbitalBattle.EnemiesDestroyed * 2;
                    int salvageMinerals = 2 + ActiveOrbitalBattle.EnemiesDestroyed;
                    Inventory.Gold += goldReward;
                    int orbitalDust = 35 + ActiveOrbitalBattle.EnemiesDestroyed * 12;
                    CrystalDust += orbitalDust;
                    MainStoryChroniclesCatalog.NotifyProgress(MainStory, ChronicleStageObjectiveType.WinOrbitalBattle, 1);
                    SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.WinOrbitalBattles, 1);
                    ResourceMine.AddResource(PlanetResourceType.Metals, salvageMetals, Inventory);
                    ResourceMine.AddResource(PlanetResourceType.Minerals, salvageMinerals, Inventory);
                    Log($"Destroços orbitais coletados: +{goldReward}G, +{orbitalDust} Pó de Cristal, +{salvageMetals} Metais, +{salvageMinerals} Minerais! Pouso em {target.Name} liberado.");
                }
            }
        }

        public ActionResult TravelToPlanet(string planetId)
        {
            if (CurrentMode == GameModeState.TacticalCombat || CurrentMode == GameModeState.PvPArena || CurrentMode == GameModeState.OrbitalCombat)
                return ActionResult.Fail("Termine a batalha atual antes de iniciar nova viagem.");

            if (!Galaxy.CanTravelTo(planetId, Upgrades.WarpDockLevel, Upgrades.PlanetaryShieldLevel, out int fuelCost, out string checkReason))
                return ActionResult.Fail(checkReason);

            var target = Galaxy.GetPlanet(planetId);
            if (target != null && target.IsColonized && !target.OrbitalDefenseCleared)
            {
                // Planeta colonizado: antes de descer na terra, entra no Combate Orbital de Naves (Briefing do Marechal)!
                Galaxy.Ship.Fuel -= fuelCost;
                ActiveOrbitalBattle = new OrbitalBattleSimulation(Rng);
                _orbitalOutcomeApplied = false;
                ActiveOrbitalBattle.PrepareBriefing(target, Hangar.CombatShips, fuelCost);
                CurrentMode = GameModeState.OrbitalCombat;
                FlushOrbitalBattleLogs();
                OnStateChanged?.Invoke();
                return ActionResult.Success($"Órbita de {target.Name} alcançada (-{fuelCost} combustível). Configure sua frota como Marechal!");
            }

            return CompletePlanetaryLanding(planetId);
        }

        private ActionResult CompletePlanetaryLanding(string planetId)
        {
            if (Galaxy.Ship.CurrentPlanetId != planetId)
            {
                bool ok = Galaxy.TravelTo(planetId, Upgrades.WarpDockLevel, Upgrades.PlanetaryShieldLevel, out string msg);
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
            bool ok = Hangar.QueueBuildCombatShip(role, ActivePlanet.PlanetId, ResourceMine, Inventory, out string msg);
            if (!ok) return ActionResult.Fail(msg);
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult UpgradeHangarShip(string shipId)
        {
            bool ok = Hangar.UpgradeShip(shipId, ActivePlanet.PlanetId, ResourceMine, Inventory, out string msg);
            if (!ok) return ActionResult.Fail(msg);
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult UpgradeHangarFloor()
        {
            bool ok = Hangar.UpgradeHangarFloor(ActivePlanet.PlanetId, ResourceMine, Inventory, out string msg);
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

        public ActionResult ToggleMarshalShip(string shipId)
        {
            bool ok = Hangar.ToggleMarshalAssignment(shipId, out string msg);
            if (!ok) return ActionResult.Fail(msg);
            if (CurrentMode == GameModeState.OrbitalCombat && ActiveOrbitalBattle != null && ActiveOrbitalBattle.Phase == OrbitalBattlePhase.MarshalBriefing)
            {
                var target = Galaxy.GetPlanet(ActiveOrbitalBattle.TargetPlanetId);
                if (target != null)
                {
                    ActiveOrbitalBattle.PrepareBriefing(target, Hangar.CombatShips, ActiveOrbitalBattle.FuelSpent);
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
            if (!BarracksAndFleetSystem.CanConstructBuildingsOnPlanet(ActivePlanet.PlanetId))
                return ActionResult.Fail("Apenas na Base Principal (Terra Nova) é possível construir e evoluir estruturas! Outros planetas são apenas fontes de recursos.");

            bool ok = Upgrades.TryUpgrade(module, Inventory, ResourceMine, out string msg);
            if (ok)
            {
                if (module == BaseModuleType.Silo)
                    RecalculateInventoryMaxWeight();
                SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.UpgradeBase, 1);
                DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CollectBaseProduction, 1);
                Log(msg);
                OnStateChanged?.Invoke();
                return ActionResult.Success(msg);
            }
            return ActionResult.Fail(msg);
        }

        public ActionResult QueueTroopInBarracks(TroopOriginKind kind)
        {
            bool ok = BarracksAndFleet.QueueTroopProduction(kind, ActivePlanet.PlanetId, ResourceMine, Inventory, Rng, out string msg);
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
            var u = PlayerSquad.Find(x => x.UnitId == unitId);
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
            bool ok = BarracksAndFleet.BuildStarship(shipClass, ActivePlanet.PlanetId, ResourceMine, Inventory, out string msg, Upgrades.WarpDockLevel);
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
            var u = PlayerSquad.Find(x => x.UnitId == unitId);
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

            var u = PlayerSquad.Find(x => x.UnitId == unitId);
            bool ok = EquipmentManager.EquipItem(u, itemId, Inventory, out string msg);
            if (!ok) return ActionResult.Fail(msg);
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult UnequipUnitSlot(string unitId, EquipmentSlot slot)
        {
            if (CurrentMode == GameModeState.TacticalCombat || CurrentMode == GameModeState.PvPArena)
                return ActionResult.Fail("Desequipe itens fora da batalha ativa.");

            var u = PlayerSquad.Find(x => x.UnitId == unitId);
            bool ok = EquipmentManager.UnequipSlot(u, slot, Inventory, out string msg);
            if (!ok) return ActionResult.Fail(msg);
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

            var u = PlayerSquad.Find(x => x.UnitId == unitId);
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
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.DrinkOrUsePotions, 1);
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        /// <summary>
        /// 4º PILAR — Sistema Completo de Buff das Poções:
        /// Consome e aplica poções de buff (9 categorias empilháveis, duração em tempo real + combates,
        /// limpeza/imunidade de debuffs, Regen HP/s, Reraise e multiplicadores de XP/JP/Ouro/Pó de Cristal).
        /// </summary>
        public ActionResult DrinkBuffPotion(string unitId, string potionItemId)
        {
            var u = PlayerSquad.Find(x => x.UnitId == unitId);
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
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.DrinkOrUsePotions, 1);

            var potDef = PotionBuffSystem.Get(potionItemId);
            if (potDef != null && u != null)
                OnPotionBuffApplied?.Invoke(u.UnitId, potDef.VfxSkillId);

            Log(msg);
            EmitLiveCrewBanter(LiveBanterTrigger.AllyHealedOrPotion);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult CastExplorationHealSkill(string casterUnitId, string targetUnitId, string skillId = "skill_first_aid")
        {
            if (CurrentMode == GameModeState.TacticalCombat || CurrentMode == GameModeState.PvPArena)
                return ActionResult.Fail("Em combate, use as habilidades pela barra tática.");

            var caster = PlayerSquad.Find(x => x.UnitId == casterUnitId && x.IsAlive);
            var target = PlayerSquad.Find(x => x.UnitId == targetUnitId && x.IsAlive);
            if (caster == null || target == null)
                return ActionResult.Fail("Conjurador ou alvo indisponível.");

            var sk = JobCatalog.GetSkill(skillId);
            if (sk == null || !sk.IsHeal)
                return ActionResult.Fail("Esta habilidade não é uma magia de cura.");

            if (!caster.UnlockedSkillIds.Contains(skillId) && skillId != "skill_revive_spark")
                return ActionResult.Fail($"{caster.DisplayNameWithStars} ainda não aprendeu {sk.Name}.");

            if (caster.CurrentMp < sk.MpCost)
                return ActionResult.Fail("Mana (MP) insuficiente! Recupere dormindo na Base Principal ou com uma rara Poção de Mana.");

            if (target.CurrentHp >= target.MaxHp)
                return ActionResult.Fail($"{target.DisplayNameWithStars} já está com HP completo.");

            caster.CurrentMp -= sk.MpCost;
            float rankMult = SkillTreeSystem.GetRankPowerMultiplier(caster.GetSkillRank(skillId));
            int healAmt = Math.Max(12, (int)Math.Round((caster.EffectiveMag * 1.4f + 15) * sk.PowerMultiplier * rankMult));
            int before = target.CurrentHp;
            target.CurrentHp = Math.Min(target.MaxHp, target.CurrentHp + healAmt);
            string msg = $"{caster.DisplayNameWithStars} conjurou {sk.Name} (-{sk.MpCost} MP) e curou +{target.CurrentHp - before} HP em {target.DisplayNameWithStars}!";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult EatFoodBuff(string unitId, string foodItemId)
        {
            var u = PlayerSquad.Find(x => x.UnitId == unitId);
            bool ok = ConsumableAndFoodRules.EatBuffFood(u, foodItemId, Inventory, out string msg);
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

        public void NotifyTradeCompleted(int count = 1)
        {
            if (count <= 0) return;
            Story.TotalTradesCompleted += count;
            SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.CompleteTrades, count);
            DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.CompleteTrade, count);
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

            if (stance == ChapterConsequenceStance.AwakenedThirdWay && !MainStory.ChapterPuzzleSolved)
                return ActionResult.Fail($"Resolva primeiro o Enigma Integrado ('{ch.PuzzleTitle}') para despertar a Terceira Via!");

            // Evita burlar a horda vencendo uma luta fraca antes de trocar para Horda Brutal
            if (stance == ChapterConsequenceStance.CompassionBrutalHorde &&
                MainStory.SelectedChapterStance != ChapterConsequenceStance.CompassionBrutalHorde)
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

        public ActionResult SolveCurrentMainStoryPuzzle()
        {
            var ch = MainStoryChroniclesCatalog.GetCurrentChapter(MainStory);
            if (ch == null) return ActionResult.Fail("Todas as Crônicas de ANU já foram concluídas!");
            if (string.IsNullOrEmpty(ch.PuzzleTitle))
                return ActionResult.Fail($"O {ch.ActLabel} não possui enigma integrado.");

            MainStory.ChapterPuzzleSolved = true;
            if (ch.ObjectiveType == ChronicleStageObjectiveType.SolveChapterPuzzle ||
                ch.ObjectiveType == ChronicleStageObjectiveType.VisitWorldPlanet ||
                ch.ObjectiveType == ChronicleStageObjectiveType.UpgradeColonyOrShip)
            {
                MainStory.CurrentChapterProgress = Math.Max(MainStory.CurrentChapterProgress, ch.RequiredCount);
            }

            string msg = $"[{ch.ActLabel}] Enigma '{ch.PuzzleTitle}' resolvido em {ch.WorldName}! A Terceira Via foi liberada para o dilema deste capítulo.";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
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
                u.BonusFlatAtk = armoryBonus;
                u.BonusFlatMag = armoryBonus;
                u.CurrentHp = Math.Max(1, u.MaxHp);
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
            EmitLiveCrewBanter(isBrutalHorde ? LiveBanterTrigger.BrutalHordeStart : LiveBanterTrigger.CombatStart);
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

            // 1. Resolve o Destino Permanente do Personagem-Âncora (Memorial vs Epílogo Vivo)
            var stance = MainStory.SelectedChapterStance;
            if (ch.AnchorSpec != null)
            {
                var spec = ch.AnchorSpec;
                if (stance == ChapterConsequenceStance.CompassionBrutalHorde)
                {
                    dust += spec.CompassionBonusCrystalDust;
                    MainStory.CompassionTrialsCompleted++;
                    if (!string.IsNullOrEmpty(spec.CompassionCosmeticSignature) &&
                        !MainStory.UnlockedCosmeticSignatures.Contains(spec.CompassionCosmeticSignature))
                        MainStory.UnlockedCosmeticSignatures.Add(spec.CompassionCosmeticSignature);

                    MainStory.SavedAnchorNpcs.Add(new AnchorFateRecord
                    {
                        ChapterId = ch.ChapterId,
                        AnchorNpcId = spec.AnchorNpcId,
                        AnchorNpcName = spec.AnchorNpcName,
                        RoleTitle = spec.RoleTitle,
                        Survived = true,
                        StanceUsed = stance,
                        NoteOrEpitaph = spec.SavedEpilogueNote
                    });
                    consequenceNote = $" [VIDA SALVA: {spec.AnchorNpcName} viverá no Porto Livre!]";
                }
                else if (stance == ChapterConsequenceStance.AwakenedThirdWay)
                {
                    dust += spec.ThirdWayBonusCrystalDust;
                    MainStory.ThirdWayAwakenings++;
                    if (!string.IsNullOrEmpty(spec.ThirdWayCosmeticSignature) &&
                        !MainStory.UnlockedCosmeticSignatures.Contains(spec.ThirdWayCosmeticSignature))
                        MainStory.UnlockedCosmeticSignatures.Add(spec.ThirdWayCosmeticSignature);

                    MainStory.SavedAnchorNpcs.Add(new AnchorFateRecord
                    {
                        ChapterId = ch.ChapterId,
                        AnchorNpcId = spec.AnchorNpcId,
                        AnchorNpcName = spec.AnchorNpcName,
                        RoleTitle = spec.RoleTitle,
                        Survived = true,
                        StanceUsed = stance,
                        NoteOrEpitaph = spec.SavedEpilogueNote
                    });
                    consequenceNote = $" [TERCEIRA VIA · VIDA SALVA: {spec.AnchorNpcName} sobreviveu com maestria!]";
                }
                else
                {
                    // ShortcutAtCost: lucro imediato, mas o Personagem-Âncora MORRE permanentemente!
                    gold += spec.ShortcutBonusGold;
                    xp += spec.ShortcutBonusXp;
                    jp += spec.ShortcutBonusJp;
                    MainStory.ShortcutsTaken++;

                    MainStory.FallenAnchorMemorial.Add(new AnchorFateRecord
                    {
                        ChapterId = ch.ChapterId,
                        AnchorNpcId = spec.AnchorNpcId,
                        AnchorNpcName = spec.AnchorNpcName,
                        RoleTitle = spec.RoleTitle,
                        Survived = false,
                        StanceUsed = ChapterConsequenceStance.ShortcutAtCost,
                        NoteOrEpitaph = spec.FallenMemorialEpitaph
                    });
                    consequenceNote = $" [MEMORIAL DE ANU — CICATRIZ PERMANENTE: {spec.AnchorNpcName} morreu no atalho.]";
                }
            }

            // 2. Assinatura Cosmética Expressiva / Monumento Final do Epílogo
            if (ch.CosmeticChoices != null && ch.CosmeticChoices.Count > 0)
            {
                var cos = ch.CosmeticChoices.Find(c => c.OptionId == cosmeticOrChoiceArg) ?? ch.CosmeticChoices[0];
                if (!MainStory.UnlockedCosmeticSignatures.Contains(cos.OptionId))
                    MainStory.UnlockedCosmeticSignatures.Add(cos.OptionId);
                if (cos.Category == "EpilogueMonument")
                    MainStory.EpilogueMonumentId = cos.OptionId;
            }

            // 3. Recompensas com multiplicadores ativos de Poções
            gold = Math.Max(1, (int)Math.Round(gold * goldMult));
            dust = Math.Max(1, (int)Math.Round(dust * dustMult));
            xp = Math.Max(1, (int)Math.Round(xp * xpMult));
            jp = Math.Max(1, (int)Math.Round(jp * jpMult));

            Inventory.Gold += gold;
            CrystalDust += dust;
            if (!string.IsNullOrEmpty(ch.RewardItemId) && ch.RewardItemQty > 0)
                Inventory.AddItem(ch.RewardItemId, ch.RewardItemQty);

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

            // 9. Avança Linearmente para o Próximo Elo da Corrente Causal
            MainStory.CompletedChapterIds.Add(ch.ChapterId);
            MainStory.CurrentChapterIndex++;
            MainStory.CurrentChapterProgress = 0;
            MainStory.ChapterPuzzleSolved = false;
            MainStory.ChapterBossDefeated = false;
            MainStory.ChapterHordeCleared = false;
            MainStory.SelectedChapterStance = ChapterConsequenceStance.None;

            if (MainStory.CurrentChapterIndex >= MainStoryChroniclesCatalog.Chapters.Count)
                MainStory.ChroniclesCompleted = true;

            string msg = $"[{ch.ActLabel}] '{ch.Title}' concluído! +{gold}G · +{dust} Pó de Cristal · +{xp} XP · +{jp} JP.{unlockExtra}{consequenceNote}";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult PlayCrewDialogueScene(string sceneId)
        {
            var scene = CrewDialogueAndBanterCatalog.GetScene(sceneId);
            if (scene == null)
                return ActionResult.Fail("Cena de conversa da tripulação não encontrada.");

            var available = CrewDialogueAndBanterCatalog.GetAvailableScenes(MainStory);
            if (!available.Exists(s => string.Equals(s.SceneId, scene.SceneId, StringComparison.OrdinalIgnoreCase)))
                return ActionResult.Fail($"A conversa '{scene.Title}' ainda não foi desbloqueada nesta etapa da jornada.");

            string bearer = MainStory.GetBearerShortName();
            Log($"═══ CONVERSA NA NAVE: {scene.Title} ({scene.LocationLabel}) ═══");
            foreach (var turn in scene.Turns)
            {
                string spk = turn.Speaker.Replace("[Portador]", bearer);
                string txt = turn.Text.Replace("[Portador]", bearer);
                Log($"  {spk} ({turn.Mood}): \"{txt}\"");
            }

            string bonusMsg = "";
            if (!MainStory.WatchedCrewSceneIds.Contains(scene.SceneId))
            {
                MainStory.WatchedCrewSceneIds.Add(scene.SceneId);
                CrystalDust += 15;
                foreach (var u in PlayerSquad)
                    ExperienceSystem.AwardExperience(u, 0, 40, null);
                bonusMsg = " [VÍNCULO DA TRIPULAÇÃO: +15 Pó de Cristal · +40 JP!]";
                Log($"Vínculo fortalecido após '{scene.Title}'! +15 Pó de Cristal · +40 JP para o esquadrão.");
            }

            OnStateChanged?.Invoke();
            return ActionResult.Success($"Conversa '{scene.Title}' exibida.{bonusMsg}");
        }

        public void EmitLiveCrewBanter(LiveBanterTrigger trigger)
        {
            var banter = CrewDialogueAndBanterCatalog.PickBanter(trigger, MainStory, Rng, _lastBanterId);
            if (banter == null || banter.Lines == null || banter.Lines.Count == 0) return;
            _lastBanterId = banter.BanterId;

            string bearer = MainStory.GetBearerShortName();
            foreach (var line in banter.Lines)
            {
                string spk = line.Speaker.Replace("[Portador]", bearer);
                string txt = line.Text.Replace("[Portador]", bearer);
                Log($"[Tripulação · {spk} ({line.Mood})]: \"{txt}\"");
            }
        }

        public bool TriggerExplorationBanter()
        {
            var before = RecentLogs.Count;
            EmitLiveCrewBanter(LiveBanterTrigger.ExplorationIdle);
            if (RecentLogs.Count > before)
            {
                OnStateChanged?.Invoke();
                return true;
            }
            return false;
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

        public ActionResult RemovePartyMember(string memberId)
        {
            bool ok = Party.TryRemoveMember(memberId, out string msg);
            Log(msg);
            if (ok && IsWhiteboxSandboxArena) StartWhiteboxCombatSandbox();
            else OnStateChanged?.Invoke();
            return ok ? ActionResult.Success(msg) : ActionResult.Fail(msg);
        }

        public ActionResult RemoveLastPartyAlly()
        {
            bool ok = Party.TryRemoveLastAlly(out string msg);
            Log(msg);
            if (ok && IsWhiteboxSandboxArena) StartWhiteboxCombatSandbox();
            else OnStateChanged?.Invoke();
            return ok ? ActionResult.Success(msg) : ActionResult.Fail(msg);
        }

        public ActionResult SetPartySizeQuick(int targetCount)
        {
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
            string msg = $"📍 Líder movido para {label ?? $"({x:0.1}, {z:0.1})"} · Alt +{leader.ElevationY:0.1}m!";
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
                ? "🥊 MODO CIBERMONGE (MONK) ATIVO: Críticos arremessam 3.5m+! (TP recarregado para teste)"
                : "⚔ MODO ESPADACHIM PADRÃO ATIVO: Críticos arremessam 1.5m! (TP recarregado para teste)";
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
                AttackRange = 2.8f,
                JumpHeight = leaderSpec != null ? leaderSpec.JumpHeight : 1.6f,
                MaxMovePoints = whiteboxSandbox ? 12.0f : 7.5f,
                MovePoints = whiteboxSandbox ? 12.0f : 7.5f,
                Tp = whiteboxSandbox ? 1500 : 0,
                IsMonkOrMartialArtist = leaderIsMonk,
                PhysicalWeaponType = leaderIsMonk ? PhysicalDamageType.Blunt : PhysicalDamageType.Slashing,
                ArcanaClassId = leaderIsMonk ? "cibermonge" : (heroSrc?.ArcanaClassId ?? ""),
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
                        AttackRange = spec.AttackRange,
                        JumpHeight = spec.JumpHeight,
                        MaxMovePoints = 6.5f,
                        MovePoints = 6.5f,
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

            // 3. Monstros 3D Rigados & Habilidades Exclusivas (Hidra Mecânica 4 Cabeças, Paladino Abissal Alado, Olho Abissal na Colina +3.0m!)
            int count = Math.Max(1, Math.Min(8, enemyCount));
            string firstEnemyId = null;
            string[] showcaseProfiles =
            {
                "monster_mechanical_dragon",
                "monster_abyssal_paladin",
                "monster_abyssal_eye"
            };
            for (int i = 0; i < count; i++)
            {
                bool thisIsBoss = isBossEncounter && i == 0;
                string profileId = showcaseProfiles[i % showcaseProfiles.Length];
                bool isPlateauSniper = profileId == "monster_abyssal_eye" && i == 2;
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

                var mob = MonsterBattleCatalog.CreateArenaCombatant(
                    eid,
                    profileId,
                    leader.Level + (thisIsBoss ? 4 : 0),
                    ex,
                    ez,
                    180f);
                if (thisIsBoss && !string.IsNullOrEmpty(bossName))
                    mob.Name = bossName;
                mob.ElevationY = arena.SampleArenaElevation(mob.PositionX, mob.PositionZ);
                mob.InWater = arena.SampleArenaIsWater(mob.PositionX, mob.PositionZ);
                arena.AddCombatant(mob);
            }

            ArenaCombat = arena;
            ArenaLeaderUnitId = leaderId;
            ArenaSelectedTargetId = firstEnemyId;
            _arenaFlushedLogCount = 0;
            CurrentMode = GameModeState.FreeRoamArenaCombat;

            if (!string.IsNullOrEmpty(firstEnemyId))
                arena.Engage(leaderId, firstEnemyId);

            string banner = whiteboxSandbox
                ? $"🧪 CENÁRIO BRANCO DE TESTES INICIADO! Colinas Cubo (+1.2m/+1.8m/+3.0m/+4.5m) · {Party.Count}/5 Membros na Party · 3 Monstros 3D Prontos!"
                : $"ARENA LIVRE 360° (FFXI + FFT) INICIADA! Dia: {arena.CurrentDay} · Clima: {arena.CurrentWeather} · {Party.Count}/5 Party vs {count} inimigo(s)!";
            Log(banner);
            EmitLiveCrewBanter(isBossEncounter ? LiveBanterTrigger.BrutalHordeStart : LiveBanterTrigger.CombatStart);
            OnStateChanged?.Invoke();
            return ActionResult.Success(banner);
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
            if (CurrentMode != GameModeState.FreeRoamArenaCombat || ArenaCombat == null) return false;
            bool moved = ArenaCombat.TryMoveCombatant(ArenaLeaderUnitId, dirX, dirZ, dt, out _);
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
            ArenaCombat.IsTacticalPaused = !ArenaCombat.IsTacticalPaused;
            Log(ArenaCombat.IsTacticalPaused ? "Arena Livre PAUSADA (planeje posicionamento, WS e GearSwap)." : "Arena Livre RETOMADA.");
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
                int enemiesDefeated = ArenaCombat.Combatants.FindAll(c => !c.IsPlayerTeam).Count;
                CombatUnitState leader = PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
                int gold = (int)Math.Round((140 + enemiesDefeated * 90) * (leader?.PotionGoldMultiplier ?? 1f));
                int dust = (int)Math.Round((45 + enemiesDefeated * 28) * (leader?.PotionCrystalDustMultiplier ?? 1f));

                Inventory.Gold += gold;
                CrystalDust += dust;
                Story.TotalCombatsWon++;
                MainStoryChroniclesCatalog.NotifyProgress(MainStory, ChronicleStageObjectiveType.WinTacticalBattles, 1);
                SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.WinCombats, 1);
                SideQuestCatalog.NotifyProgress(SideQuests, SideQuestObjectiveType.DefeatMonsters, Math.Max(1, enemiesDefeated));
                DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.WinTacticalBattles, 1);
                DailyMissionSystem.NotifyProgress(DailyMissions, DailyTaskType.DefeatMonsters, Math.Max(1, enemiesDefeated));
                ConsumableAndFoodRules.AdvanceCombatBuffs(PlayerSquad);

                Log($"★ VITÓRIA NA ARENA LIVRE 360°! +{gold}G · +{dust} Pó de Cristal obtidos!");
                EmitLiveCrewBanter(LiveBanterTrigger.AfterBattleVictory);
                ArenaCombat = null;
                CurrentMode = GameModeState.FarmAndExplore;
                OnStateChanged?.Invoke();
            }
            else if (ArenaCombat.IsDefeat())
            {
                ArenaCombat = null;
                HandlePlayerDefeatAndRespawnAtCheckpoint(out _);
            }
        }

        // =========================================================================
        // 2º PILAR — MISSÕES SECUNDÁRIAS (RECOMPENSAS & DESBLOQUEIO DE CLASSES ARCANAS)
        // =========================================================================
        public ActionResult AcceptSideQuest(string questId)
        {
            bool ok = SideQuestCatalog.AcceptQuest(SideQuests, questId, MainStory.CurrentChapterIndex, out string msg);
            if (!ok) return ActionResult.Fail(msg);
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

            var status = SideQuestCatalog.GetStatus(SideQuests, questId, MainStory.CurrentChapterIndex);
            if (status != SideQuestStatus.ReadyToClaim)
                return ActionResult.Fail($"Missão '{def.Title}' ainda não está pronta para resgate (Status: {status}).");

            CombatUnitState leader = PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
            int gold = (int)Math.Round(def.RewardGold * (leader != null ? leader.PotionGoldMultiplier : 1.0f));
            int dust = (int)Math.Round(def.RewardCrystalDust * (leader != null ? leader.PotionCrystalDustMultiplier : 1.0f));
            int xp = (int)Math.Round(def.RewardXp * (leader != null ? leader.PotionXpMultiplier : 1.0f));
            int jp = (int)Math.Round(def.RewardJp * (leader != null ? leader.PotionJpMultiplier : 1.0f));

            Inventory.Gold += gold;
            CrystalDust += dust;
            if (!string.IsNullOrEmpty(def.RewardItemId) && def.RewardItemQty > 0)
                Inventory.AddItem(def.RewardItemId, def.RewardItemQty);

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

            var entry = SideQuests.AcceptedQuests.Find(a => a.QuestId == questId);
            if (entry != null) entry.Completed = true;
            if (!SideQuests.CompletedQuestIds.Contains(questId))
                SideQuests.CompletedQuestIds.Add(questId);
            if (SideQuests.TrackedSideQuestId == questId)
                SideQuests.TrackedSideQuestId = "";

            string msg = $"Missão Secundária '{def.Title}' concluída! +{gold}G · +{dust} Pó de Cristal · +{xp} XP · +{jp} JP.{classMsg}";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult SwitchUnitArcanaClass(string unitId, string arcanaClassId)
        {
            var u = PlayerSquad.Find(x => x.UnitId == unitId);
            if (u == null) return ActionResult.Fail("Unidade não encontrada.");
            if (!SideQuests.IsClassUnlocked(arcanaClassId))
                return ActionResult.Fail($"A classe '{arcanaClassId}' ainda está bloqueada! Conclua a Missão Secundária de Classe dela para desbloquear.");

            u.ArcanaClassId = arcanaClassId;
            string msg = $"{u.DisplayNameWithStars} assumiu a Classe Arcana [{arcanaClassId}]!";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        // =========================================================================
        // 3º PILAR — MISSÕES DIÁRIAS (RECOMPENSAS EM PÓ DE CRISTAL & DIA A DIA)
        // =========================================================================
        public ActionResult ClaimDailyMission(string templateId)
        {
            DailyMissionSystem.EnsureBoardForDay(DailyMissions, Clock.Day, Galaxy.GalaxySeed);
            var m = DailyMissions.TodayMissions.Find(x => x.TemplateId == templateId);
            if (m == null) return ActionResult.Fail("Missão diária não encontrada no quadro de hoje.");
            if (m.Claimed) return ActionResult.Fail($"A diária '{m.Title}' já foi resgatada hoje.");
            if (!m.IsReadyToClaim) return ActionResult.Fail($"Progresso insuficiente em '{m.Title}': {m.CurrentCount}/{m.TargetCount}.");

            CombatUnitState leader = PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
            float dustMult = DailyMissions.StreakCrystalDustMultiplier * (leader != null ? leader.PotionCrystalDustMultiplier : 1.0f);
            float goldMult = leader != null ? leader.PotionGoldMultiplier : 1.0f;
            float jpMult = leader != null ? leader.PotionJpMultiplier : 1.0f;

            int dust = Math.Max(1, (int)Math.Round(m.RewardCrystalDust * dustMult));
            int gold = Math.Max(1, (int)Math.Round(m.RewardGold * goldMult));
            int jp = Math.Max(1, (int)Math.Round(m.RewardJp * jpMult));

            CrystalDust += dust;
            Inventory.Gold += gold;
            if (!string.IsNullOrEmpty(m.RewardItemId) && m.RewardItemQty > 0)
                Inventory.AddItem(m.RewardItemId, m.RewardItemQty);

            foreach (var u in PlayerSquad)
                ExperienceSystem.GrantJobPoints(u, u.ActiveJob, jp);

            m.Claimed = true;
            DailyMissions.TotalDailiesCompletedEver++;

            string chestHint = DailyMissions.IsFullChestReady ? " [BAÚ CÓSMICO DIÁRIO 5/5 PRONTO!]" : "";
            string msg = $"[Diária Concluída] {m.Title}: +{dust} Pó de Cristal · +{gold}G · +{jp} JP!{chestHint}";
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
        }

        public ActionResult ClaimDailyCompletionChest()
        {
            DailyMissionSystem.EnsureBoardForDay(DailyMissions, Clock.Day, Galaxy.GalaxySeed);
            if (DailyMissions.FullCompletionChestClaimed)
                return ActionResult.Fail("O Baú Cósmico Diário de hoje já foi resgatado.");
            if (!DailyMissions.IsFullChestReady)
                return ActionResult.Fail($"Complete todas as 5 missões diárias de hoje ({DailyMissions.ClaimedCountToday}/{DailyMissions.TodayMissions.Count}) para abrir o Baú Cósmico!");

            DailyMissions.DailyStreakDays++;
            DailyMissions.FullCompletionChestClaimed = true;

            CombatUnitState leader = PlayerSquad.Count > 0 ? PlayerSquad[0] : null;
            float dustMult = DailyMissions.StreakCrystalDustMultiplier * (leader != null ? leader.PotionCrystalDustMultiplier : 1.0f);
            int dust = (int)Math.Round(DailyMissionSystem.DailyChestBaseCrystalDust * dustMult);
            int gold = DailyMissionSystem.DailyChestBaseGold;

            CrystalDust += dust;
            Inventory.Gold += gold;
            Inventory.AddItem(DailyMissionSystem.DailyChestBonusItemId, 1);

            string msg = $"[BAÚ CÓSMICO DIÁRIO 5/5] +{dust} Pó de Cristal · +{gold}G · 1x Elixir Supremo da Borboleta de ANU! (Sequência: {DailyMissions.DailyStreakDays} dia(s)!)";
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
            if (Clock != null && ActivePlanet != null)
                Clock.SetPlanetaryTimezone(ActivePlanet.PlanetaryTimezoneOffsetHours);
            BindClockEvents();
            Inventory = inv ?? new InventorySystem();
            Livestock = livestock;
            Upgrades = upgrades;
            Trade = trade;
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
            DailyMissionSystem.EnsureBoardForDay(DailyMissions, Clock.Day, Galaxy.GalaxySeed);
            PlayerSquad.Clear();
            if (squad != null && squad.Count > 0) PlayerSquad.AddRange(squad);
            BindInventoryEvents();
            RecalculateInventoryMaxWeight();
            Events.RestoreEvent(activeEvent);
            Stamina = stamina;
            Combat = new TacticalCombatEngine(ActiveGrid, Rng);
            ActivePvPMatch = null;
            CurrentMode = GameModeState.FarmAndExplore;
            OnStateChanged?.Invoke();
        }
    }
}
