using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.PvP;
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
        OrbitalCombat = 4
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
    public class GameSession
    {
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
        public PvPRankingProfile PvPProfile { get; private set; }

        public List<CombatUnitState> PlayerSquad { get; } = new List<CombatUnitState>();
        public TacticalCombatEngine Combat { get; private set; }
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

        public WorldGrid3D ActiveGrid => GetOrCreateGrid(Galaxy.GetCurrentPlanet());
        public WorldGrid3D ActiveCombatOrSurfaceGrid =>
            CurrentMode == GameModeState.PvPArena && ActivePvPMatch != null ? ActivePvPMatch.ArenaGrid : ActiveGrid;
        public PlanetNode ActivePlanet => Galaxy.GetCurrentPlanet();

        public event Action<string> OnLogAdded;
        public event Action OnStateChanged;
        public event Action<PvPActionPayload> OnLocalPvPActionGenerated;
        public event Action<bool> OnOnlinePvPMatchEnded;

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
            PvPProfile = new PvPRankingProfile { PlayerId = "p_" + galaxySeed, DisplayName = "Kael" };

            SeedStarterState();
            Clock.SetPlanetaryTimezone(ActivePlanet.PlanetaryTimezoneOffsetHours);
            BindClockEvents();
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
                JobPoints = 120,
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
                JobPoints = 150,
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
            Clock.OnDayPassed += HandleNewDay;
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

        private void CheckCombatEndConditions()
        {
            if (!Combat.IsActive || CurrentMode != GameModeState.TacticalCombat) return;

            if (Combat.IsVictory())
            {
                int totalGold = 0;
                foreach (var u in Combat.Units)
                {
                    if (u.IsPlayerTeam) continue;
                    totalGold += 35 + u.Level * 12;
                    var drops = MonsterCatalog.RollLoot(u.MonsterSpeciesId, Rng);
                    foreach (var d in drops)
                    {
                        Inventory.AddItem(d.itemId, d.quantity);
                        var def = ItemCatalog.Get(d.itemId);
                        Log($"Loot obtido: {d.quantity}x {def?.Name ?? d.itemId}");
                    }
                }
                Inventory.Gold += totalGold;
                Story.TotalCombatsWon++;
                if (_isStoryBossEncounter)
                {
                    Story.BossesDefeated++;
                    _isStoryBossEncounter = false;
                    Log($"CHEFE DA HISTÓRIA DERROTADO! +{totalGold}G! Reivindique o Capítulo no painel História!");
                }
                else if (Events.IsPirateRaidPending)
                {
                    Events.MarkCurrentEventResolved();
                    Trade.ModifyReputation(ActivePlanet.ControllingFaction, 10);
                    Log($"Invasão Pirata repelida! +{totalGold}G e +10 reputação!");
                }
                else
                {
                    Log($"Vitória tática! +{totalGold}G obtidos.");
                }

                Combat.EndEncounter();
                CleanupCombatSurvivorsAndPermadeath();
                CurrentMode = GameModeState.FarmAndExplore;
                OnStateChanged?.Invoke();
            }
            else if (Combat.IsDefeat())
            {
                _isStoryBossEncounter = false;
                int penalty = Math.Min(Inventory.Gold / 4, 150);
                Inventory.Gold -= penalty;
                CleanupCombatSurvivorsAndPermadeath();
                foreach (var u in PlayerSquad)
                {
                    u.IsDowned = false;
                    u.DownedRoundsRemaining = 0;
                    u.CurrentHp = Math.Max(1, u.MaxHp / 2);
                    u.CurrentMp = Math.Min(u.MaxMp, u.CurrentMp); // Mana não regenera na derrota; exige Base Principal ou Poção Rara
                    u.Statuses.Clear();
                    u.ChargeTime = 0f;
                }
                if (Events.IsPirateRaidPending) Events.MarkCurrentEventResolved();

                Combat.EndEncounter();
                CurrentMode = GameModeState.FarmAndExplore;
                Log($"Esquadrão recuou para a base (-{penalty}G em reparos).");
                OnStateChanged?.Invoke();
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
                    break;
                case "water":
                    ok = FarmingEngine.WaterPlot(ActiveGrid, tx, tz, out msg);
                    break;
                case "fertilize":
                    ok = FarmingEngine.FertilizePlot(ActiveGrid, tx, tz, Inventory, out msg);
                    break;
                case "plant":
                    ok = FarmingEngine.PlantSeed(ActiveGrid, tx, tz, seedId, Inventory, out msg);
                    break;
                case "harvest":
                    ok = FarmingEngine.Harvest(ActiveGrid, tx, tz, Inventory, Upgrades.GreenhouseLevel, Rng, out _, out int amt, out _, out msg);
                    if (ok)
                    {
                        Story.TotalHarvests += amt;
                    }
                    break;
                case "mine":
                    ok = HarvestResourceNode(tx, tz, out msg);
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
                    ResourceMine.AddResource(PlanetResourceType.Metals, salvageMetals, Inventory);
                    ResourceMine.AddResource(PlanetResourceType.Minerals, salvageMinerals, Inventory);
                    Log($"Destroços orbitais coletados: +{goldReward}G, +{salvageMetals} Metais, +{salvageMinerals} Minerais! Pouso em {target.Name} liberado.");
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
            Log(msg);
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
            int healAmt = Math.Max(12, (int)Math.Round((caster.EffectiveMag * 1.4f + 15) * sk.PowerMultiplier));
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
            Log(msg);
            OnStateChanged?.Invoke();
            return ActionResult.Success(msg);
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
            HangarFleetManager hangar = null)
        {
            Clock = clock;
            Clock.SetPlanetaryTimezone(ActivePlanet.PlanetaryTimezoneOffsetHours);
            BindClockEvents();
            Inventory = inv;
            Livestock = livestock;
            Upgrades = upgrades;
            Galaxy = galaxy;
            Trade = trade;
            if (story != null) Story = story;
            if (pvpProfile != null) PvPProfile = pvpProfile;
            if (resourceMine != null) ResourceMine = resourceMine;
            if (barracksAndFleet != null) BarracksAndFleet = barracksAndFleet;
            if (medicalBackpack != null) MedicalBackpack = medicalBackpack;
            if (hangar != null) Hangar = hangar;
            PlayerSquad.Clear();
            if (squad != null && squad.Count > 0) PlayerSquad.AddRange(squad);
            Events.RestoreEvent(activeEvent);
            Stamina = stamina;
            Combat = new TacticalCombatEngine(ActiveGrid, Rng);
            ActivePvPMatch = null;
            CurrentMode = GameModeState.FarmAndExplore;
            OnStateChanged?.Invoke();
        }
    }
}
