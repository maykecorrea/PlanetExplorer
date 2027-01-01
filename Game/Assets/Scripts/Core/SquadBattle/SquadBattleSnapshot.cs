using System;
using System.Collections.Generic;
using System.Reflection;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.SquadBattle
{
    [Serializable]
    public struct SquadStringIntEntry
    {
        public string Key;
        public int Value;
    }

    [Serializable]
    public struct SquadIntFloatEntry
    {
        public int Key;
        public float Value;
    }

    [Serializable]
    public struct SquadBranchLevelEntry
    {
        public SquadStructureBranch Branch;
        public int Level;
    }

    [Serializable]
    public sealed class SquadStructureUpgradeOrderSnapshot
    {
        public SquadStructureBranch Branch;
        public int TargetLevel;
        public float TotalSeconds;
        public float RemainingSeconds;
        public int AnchorEntityId;
        public Vec2 AnchorPos;
        public int PaidCrystals;
        public int PaidMetals;
    }

    [Serializable]
    public sealed class SquadWaveConfigSnapshot
    {
        public bool AutoWavesEnabled;
        public SquadLaneId FocusLane = SquadLaneId.All;
        public SquadWavePreset Preset = SquadWavePreset.Balanced;
        public float WaveIntervalSeconds = 26f;
        public float WaveTimer = 8f;
        public int WavesDispatched;
        public List<string> GroundLineup = new List<string>();
        public List<string> MonsterLineup = new List<string>();
        public List<string> ShipLineup = new List<string>();
    }

    [Serializable]
    public sealed class SquadPlayerStateSnapshot
    {
        public SquadFaction Faction;
        public int Minerals;
        public int Metals;
        public int Organic;
        public int SupplyUsed;
        public int SupplyCap;
        public bool Defeated;
        public int Kills;
        public int Losses;
        public int MineralsGathered;
        public int MetalsGathered;
        public int OrganicGathered;
        public float IncomeMultiplier = 1f;
        public List<SquadStringIntEntry> UpgradeLevels = new List<SquadStringIntEntry>();
        public List<string> ResearchInProgress = new List<string>();
        public List<SquadBranchLevelEntry> StructureLevels = new List<SquadBranchLevelEntry>();
        public List<SquadStructureUpgradeOrderSnapshot> ActiveStructureUpgrades = new List<SquadStructureUpgradeOrderSnapshot>();
        public SquadWaveConfigSnapshot WaveConfig = new SquadWaveConfigSnapshot();
    }

    [Serializable]
    public sealed class SquadProductionItemSnapshot
    {
        public string Id;
        public bool IsUpgrade;
        public float Total;
        public float Remaining;
        public int CostMinerals;
        public int CostMetals;
    }

    [Serializable]
    public sealed class SquadAbilitySnapshot
    {
        public string SkillId;
        public string NamePt;
        public string IconKey;
        public SquadAbilityKind Kind;
        public int ManaCost;
        public float Cooldown;
        public float Range;
        public float Radius;
        public int Power;
        public float Duration;
        public float DurationSeconds;
        public float EffectValue;
        public int RequiredHeroLevel = 1;
        public bool IsUltimate;
        public bool AutocastEnabled = true;
        public int AutocastMinEnemies = 1;
        public float AutocastHpThreshold = 0.68f;
        public float AutocastManaReserve;
        public int AutocastPriority;
        public SquadUnitTags TargetTags;
        public string SummonUnitId;
        public int SummonCount = 1;
        public bool IsAura;
        public SquadUnitTags BonusVsTags;
        public SquadSuicideEffectFlags SuicideEffects;
    }

    [Serializable]
    public sealed class SquadHeroDefSnapshot
    {
        public string HeroId;
        public string NamePt;
        public string TitlePt;
        public string ClassId;
        public string PortraitPath;
        public SquadFaction Faction;

        // Dados de corpo do heroi para reconstrucao exata mesmo em sessoes com outra party/skillProvider.
        public string BodyId;
        public string BodyNamePt;
        public string BodyDescriptionPt;
        public SquadUnitRole Role = SquadUnitRole.Hero;
        public SquadTroopBranch Branch = SquadTroopBranch.GroundClass;
        public int MaxHp;
        public int MaxMana;
        public float HpRegen = 1.2f;
        public float ManaRegen = 1.4f;
        public int Armor;
        public SquadArmorType ArmorType = SquadArmorType.Hero;
        public int Damage;
        public int DamageSpread = 4;
        public SquadAttackType AttackType = SquadAttackType.Hero;
        public float AttackRange = 1.8f;
        public float AttackCooldown = 1.2f;
        public float SplashRadius;
        public float MoveSpeed = 5.0f;
        public float SightRange = 14f;
        public float Radius = 0.6f;
        public int Supply;
        public string ModelPath;
        public string FallbackModelPath;
        public float ModelHeight = 1.85f;
        public string IconKey;
        public string BodyPortraitPath;
        public bool IsFlying;
        public float FlightAltitude;
        public SquadAltitudeLayer AltitudeLayer = SquadAltitudeLayer.Ground;
        public SquadAltitudeLayer TargetLayers = SquadAltitudeLayer.None;
        public bool CanTargetAir = true;
        public bool CanTargetGround = true;
        public int XpValue = 100;
        public int BountyMinerals = 60;
        public SquadUnitTags Tags = SquadUnitTags.Heroic;
        public int BonusDamageAmount;
        public SquadUnitTags BonusVsTags;
        public bool IsDetector;
        public float DetectionRadius;
        public bool StartsCloaked;
        public float SpellResistanceFactor = 1f;
        public SquadUnitTags PreferredTargetTags;
        public List<SquadAbilitySnapshot> Abilities = new List<SquadAbilitySnapshot>();
    }

    [Serializable]
    public sealed class SquadEntitySnapshot
    {
        public int Id;
        public SquadEntityKind Kind;
        public SquadFaction Faction;
        public string DefId;
        public string NamePt;
        public bool IsHero;
        public string HeroId;
        public string ModelPath;
        public SquadHeroDefSnapshot HeroDef;

        public Vec2 Pos;
        public Vec2 Velocity;
        public float FacingDeg;
        public float Radius = 0.55f;
        public float Hp;
        public float MaxHp;
        public float Mana;
        public float MaxMana;

        // Recurso
        public PlanetResourceType ResourceType;
        public int ResourceAmount;
        public int ResourceMax;

        // Ordens e navegacao
        public SquadOrder Order;
        public List<SquadOrder> Queue = new List<SquadOrder>();
        public List<Vec2> Path = new List<Vec2>();
        public int PathIndex;
        public Vec2 PathGoal;
        public float RepathTimer;
        public float StuckTimer;
        public float BuildStuckTimer;
        public int TargetId;
        public float AttackTimer;
        public float AttackAnimTimer;

        // Rota automatica
        public SquadLaneId AssignedLane = SquadLaneId.Mid;
        public int LaneWaypointIndex;
        public bool IsWaveUnit;

        // Trabalhador
        public int GatherNodeId;
        public int LastGatherNodeId;
        public int LastGatherResourceId;
        public Vec2 LastGatherPos;
        public PlanetResourceType LastGatherType = PlanetResourceType.Minerals;
        public bool HasLastGatherPos;
        public int Carry;
        public PlanetResourceType CarryType = PlanetResourceType.Minerals;
        public float GatherTimer;

        // Construcao
        public bool UnderConstruction;
        public bool IsPrimaryCitadel;
        public float BuildProgress = 1f;
        public int StructureLevel = 1;
        public bool Upgrading;
        public int UpgradeTargetLevel;
        public float UpgradeProgress;
        public float UpgradeRemainingSeconds;
        public float UpgradeTotalSeconds;
        public List<SquadProductionItemSnapshot> Production = new List<SquadProductionItemSnapshot>();
        public bool HasRally;
        public Vec2 RallyPoint;
        public int RallyTargetId;

        // Heroi & skills de tropa
        public int Level = 1;
        public int Xp;
        public float[] AbilityCooldowns = new float[4];
        public bool[] AbilityAutocast = new bool[4] { true, true, true, true };
        public float UnitSkillCheckTimer;
        public bool HeroDead;
        public float ReviveTimer;

        // Status, stealth, siege, summon
        public float StunTimer;
        public float RallyBuffTimer;
        public float HealTimer;
        public float SlowTimer;
        public float SlowFactor;
        public float AttackSlowTimer;
        public float AttackSlowFactor;
        public float PoisonTimer;
        public float PoisonDps;
        public int PoisonSourceId;
        public float ArmorShredTimer;
        public float ArmorShredAmount;
        public float SilenceTimer;
        public float ShieldHp;
        public float ShieldTimer;
        public float TauntTimer;
        public int TauntTargetId;
        public float EnsnareTimer;
        public float GravityPulledTimer;
        public float RevealedTimer;
        public float CloakDelayTimer;
        public bool SiegeModeActive;
        public bool IsDefendingStance;
        public float ManualMoveGraceTimer;
        public float StimpackTimer;
        public bool IsSummoned;
        public float SummonLifeTimer;
        public float CreepLastSwitchTimer;
        public float AutocastTickCooldown;
        public float LastDamagedAt = -999f;
        public int LastAttackerId;

        // Criaturas
        public int CampId;
        public Vec2 HomePos;
        public bool Leashing;

        // Estado auxiliar por entidade mantido nos dicionarios de SquadBattleSim
        public bool HasPoisonAccum;
        public float PoisonAccum;
        public bool HasSiegeDeployTimer;
        public float SiegeDeployTimer;
        public bool HasBuildProgressAnchor;
        public Vec2 BuildProgressAnchor;
        public bool HasBuildProgressTime;
        public float BuildProgressTime;
        public bool HasRepairMinAccum;
        public float RepairMinAccum;
        public bool HasRepairMetAccum;
        public float RepairMetAccum;
        public bool HasIdleLeashAnchor;
        public Vec2 IdleLeashAnchor;
        public bool HasUnreachableGoalRetries;
        public int UnreachableGoalRetries;
        public bool HasLastUnreachableGoal;
        public Vec2 LastUnreachableGoal;
        public bool HasMoveStuckState;
        public Vec2 MoveStuckAnchor;
        public Vec2 MoveStuckGoal;
        public bool HasPoisonSourceFaction;
        public SquadFaction PoisonSourceFaction;
        public bool HasLastRepairNoResAlertTime;
        public float LastRepairNoResAlertTime;
    }

    [Serializable]
    public sealed class SquadCreepCampSnapshot
    {
        public int Id;
        public string NamePt;
        public Vec2 Center;
        public int Level;
        public List<int> Members = new List<int>();
        public bool Cleared;
    }

    [Serializable]
    public sealed class SquadFactionFogSnapshot
    {
        public SquadFaction Faction;
        public int Width;
        public int Height;
        public byte[] Data = Array.Empty<byte>();
    }

    [Serializable]
    public sealed class SquadFactionLastKnownBuildingsSnapshot
    {
        public SquadFaction Faction;
        public List<SquadLastKnownBuilding> Buildings = new List<SquadLastKnownBuilding>();
    }

    [Serializable]
    public struct SquadRevealZoneSnapshot
    {
        public float X;
        public float Z;
        public float Radius;
        public float Timer;
        public SquadFaction Viewer;
    }

    [Serializable]
    public struct SquadBiomeHazardTelegraphSnapshot
    {
        public SquadBiomeHazardKind Kind;
        public Vec2 Pos;
        public float Remaining;
        public float Total;
        public float Radius;
        public int Damage;
    }

    [Serializable]
    public sealed class SquadBiomeHazardSnapshot
    {
        public SquadBiomeHazardKind ActiveKind = SquadBiomeHazardKind.None;
        public float IntervalSeconds = 22f;
        public float Radius = 8.5f;
        public int Damage = 75;
        public float Timer = 14f;
        public bool TelegraphActive;
        public Vec2 TelegraphPos;
        public float TelegraphRemaining;
        public float TelegraphTotal = 2.0f;
        public List<SquadBiomeHazardTelegraphSnapshot> ActiveTelegraphs = new List<SquadBiomeHazardTelegraphSnapshot>();
    }

    [Serializable]
    public sealed class TerraNovaTutorialSnapshot
    {
        public bool HasTutorial;
        public TerraNovaTutorialStep Step = TerraNovaTutorialStep.Step1_BuildBase;
        public bool Skipped;
        public bool WasSkipped;
        public bool BaseEstablished;
        public int MinersBuilt;
        public int MinersQueuedInStep;
        public int MinersCompletedInStep;
        public int MineralsDelivered;
        public int MetalsDelivered;
        public int OrganicDelivered;
        public int BaselineMineralsDelivered;
        public int BaselineMetalsDelivered;
        public int BaselineOrganicDelivered;
        public int SoldiersTrained;
        public bool AttackCommandIssued;
        public bool JustCompleted;
        public int PendingQueuedMiners;
        public int TotalPendingQueuedMiners;
    }

    [Serializable]
    public struct SquadUnderAttackAlertSnapshot
    {
        public Vec2 Pos;
        public float Time;
        public string Text;
    }

    [Serializable]
    public struct SquadEventSnapshot
    {
        public SquadEventType Type;
        public int SourceId;
        public int TargetId;
        public Vec2 Point;
        public string Text;
        public int Amount;
        public SquadFaction Faction;
        public SquadAbilityKind AbilityKind;
    }

    [Serializable]
    public sealed class SquadControlGroupSnapshot
    {
        public int Index;
        public List<int> MemberIds = new List<int>();
    }

    /// <summary>
    /// Snapshot puro-Core (compativel com Unity JsonUtility e com System.Text.Json usando
    /// IncludeFields = true e IgnoreReadOnlyProperties = true, devido a propriedade computada Vec2.Normalized)
    /// para salvar e retomar uma partida de Conquista Planetaria / Batalha de Esquadrao em meio ao combate.
    /// </summary>
    [Serializable]
    public sealed class SquadBattleSnapshot
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;
        public SquadFaction HumanFaction = SquadFaction.Expedition;
        public SquadFaction EnemyFaction = SquadFaction.Void;
        public string MapId = "";
        public int MapWidthTiles;
        public int MapHeightTiles;
        public float ElapsedSeconds;
        public bool IsOver;
        public bool Paused;
        public float TimeScale = 1f;
        public SquadFaction Winner = SquadFaction.Neutral;
        public bool IsDraw;
        public bool IsSurrender;
        public bool IsPlanetaryConquestMode;
        public bool IsTerraNovaMode;
        public string TargetPlanetId = "";
        public string TargetPlanetName = "";
        public bool ActiveTheaterCaptured;
        public bool HasActiveTheater;
        public string ActiveTheaterId = "";
        public string ActiveTheaterNamePt = "";
        public SquadTheaterLayoutKind ActiveTheaterLayoutKind;
        public PlanetBiome ActiveTheaterBiome;
        public int ActiveTheaterDangerLevel = 1;
        public PlanetRarity ActiveTheaterRarity = PlanetRarity.Common;
        public bool UpkeepEnabled;
        public bool FogEnabled = true;
        public int InitialBonusSupplyExpedition;
        public SquadAiDifficulty Difficulty = SquadAiDifficulty.Normal;
        public int RngSeed;
        public int RngStepCount;
        public float SessionAccumulator;

        public int NextEntityId = 1;
        public int[] TroopsTrained = new int[3];
        public int[] CreepsKilled = new int[3];
        public int[] GeneralsDefeated = new int[3];
        public int[] RelaysCapturedCount = new int[3];
        public List<string> DefeatedUniqueGeneralIds = new List<string>();
        public bool[] EverHadBuilding = new bool[3];
        public bool[] EverHadPrimaryCitadel = new bool[3];
        public bool[] EverCompletedPrimaryCitadel = new bool[3];
        public float[] LastUnderAttackAlert = { -99f, -99f, -99f };
        public float[] RelayMineralsAccum = new float[3];
        public float[] RelayMetalsAccum = new float[3];
        public float[] RelayOrganicAccum = new float[3];

        public float FogTimer;
        public float FogElapsed;
        public float VictoryTimer;
        public float SupplyTimer;
        public bool FogInitialized;

        public float[] OrbitalStrikeCooldowns = new float[3];
        public int OrbitalStrikeCostMinerals;
        public int OrbitalStrikeCostMetals;
        public bool OrbitalStrikeRequiresVisible;
        public bool ConquestOrbitalInitialized;

        public List<SquadPlayerStateSnapshot> PlayerStates = new List<SquadPlayerStateSnapshot>();
        public List<SquadEntitySnapshot> Entities = new List<SquadEntitySnapshot>();
        public List<SquadCreepCampSnapshot> Camps = new List<SquadCreepCampSnapshot>();
        public List<SquadFactionFogSnapshot> FogRaw = new List<SquadFactionFogSnapshot>();
        public List<SquadFactionLastKnownBuildingsSnapshot> LastKnownBuildings = new List<SquadFactionLastKnownBuildingsSnapshot>();
        public List<SquadRevealZoneSnapshot> RevealZones = new List<SquadRevealZoneSnapshot>();
        public List<SquadControlRelay> Relays = new List<SquadControlRelay>();
        public List<SquadIntFloatEntry> LastRelayProgressEmitTimes = new List<SquadIntFloatEntry>();
        public List<SquadPendingOrbitalStrike> PendingOrbitalStrikes = new List<SquadPendingOrbitalStrike>();
        public SquadBiomeHazardSnapshot BiomeHazards = new SquadBiomeHazardSnapshot();
        public SquadAiDirectorState AiState;
        public TerraNovaTutorialSnapshot TutorialState = new TerraNovaTutorialSnapshot();
        public List<SquadUnderAttackAlertSnapshot> UnderAttackAlerts = new List<SquadUnderAttackAlertSnapshot>();
        public List<SquadTacticalEvent> TacticalEvents = new List<SquadTacticalEvent>();
        public List<SquadEventSnapshot> PendingEvents = new List<SquadEventSnapshot>();

        public List<int> HeroIds = new List<int>();
        public List<int> SelectedIds = new List<int>();
        public List<SquadControlGroupSnapshot> ControlGroups = new List<SquadControlGroupSnapshot>();

        /// <summary>Captura de forma deterministica todo o estado relevante de uma sessao ativa.</summary>
        public static SquadBattleSnapshot Capture(SquadBattleSession session)
        {
            if (session == null || session.Sim == null) return null;

            var sim = session.Sim;
            var snap = new SquadBattleSnapshot
            {
                Version = CurrentVersion,
                EnemyFaction = session.Enemy,
                MapId = session.Map != null && !string.IsNullOrEmpty(session.Map.Id)
                    ? session.Map.Id
                    : (sim.ActiveMap != null && !string.IsNullOrEmpty(sim.ActiveMap.Id) ? sim.ActiveMap.Id : ""),
                MapWidthTiles = sim.Grid.Width,
                MapHeightTiles = sim.Grid.Height,
                Paused = session.Paused || sim.Paused,
                TimeScale = NormalizeTimeScale(session.TimeScale),
                SessionAccumulator = IsFinite(session.Accumulator) ? Math.Max(0f, session.Accumulator) : 0f,
                Difficulty = session.Ai != null ? session.Ai.Difficulty : SquadAiDifficulty.Normal,
                AiState = session.Ai != null ? session.Ai.ExportAiState() : default(SquadAiDirectorState)
            };

            sim.ExportToSnapshot(snap);

            if (session.HeroIds != null)
                snap.HeroIds.AddRange(session.HeroIds);

            if (session.Selection != null)
            {
                snap.SelectedIds.AddRange(session.Selection.Selected);
                for (int i = 0; i < 10; i++)
                {
                    var group = session.Selection.Group(i);
                    if (group == null || group.Count == 0) continue;
                    var gs = new SquadControlGroupSnapshot { Index = i };
                    for (int k = 0; k < group.Count; k++) gs.MemberIds.Add(group[k]);
                    snap.ControlGroups.Add(gs);
                }
            }

            return snap;
        }

        /// <summary>
        /// Restaura uma sessao existente a partir de um snapshot previamente capturado.
        /// Valida versao, dimensoes do mapa, IDs unicos e definicoes antes de mutar a sessao.
        /// </summary>
        public static bool Restore(SquadBattleSession session, SquadBattleSnapshot snapshot)
        {
            if (session == null || session.Sim == null || snapshot == null) return false;
            if (snapshot.Version <= 0 || snapshot.Version > CurrentVersion) return false;

            var sim = session.Sim;
            if (!sim.ValidateSnapshotCompatibility(session.Map, snapshot)) return false;
            if (snapshot.HumanFaction != session.Human) return false;
            if (!sim.ImportFromSnapshot(snapshot)) return false;

            session.TimeScale = NormalizeTimeScale(snapshot.TimeScale);
            session.Accumulator = IsFinite(snapshot.SessionAccumulator) ? Math.Max(0f, snapshot.SessionAccumulator) : 0f;
            session.Paused = snapshot.Paused;
            sim.Paused = snapshot.Paused;

            if (session.HeroIds != null)
            {
                session.HeroIds.Clear();
                if (snapshot.HeroIds != null)
                {
                    for (int i = 0; i < snapshot.HeroIds.Count; i++)
                    {
                        int id = snapshot.HeroIds[i];
                        var e = sim.Get(id);
                        if (e != null && e.IsHero && !session.HeroIds.Contains(id))
                            session.HeroIds.Add(id);
                    }
                }
            }

            if (session.Ai != null)
                session.Ai.ImportAiState(snapshot.AiState);

            if (session.Selection != null)
            {
                session.Selection.Clear();
                for (int i = 0; i < 10; i++)
                    session.Selection.AssignGroup(i, sim);

                if (snapshot.ControlGroups != null)
                {
                    for (int i = 0; i < snapshot.ControlGroups.Count; i++)
                    {
                        var cg = snapshot.ControlGroups[i];
                        if (cg == null || cg.Index < 0 || cg.Index > 9) continue;
                        session.Selection.Clear();
                        if (cg.MemberIds != null)
                        {
                            for (int k = 0; k < cg.MemberIds.Count; k++)
                            {
                                int id = cg.MemberIds[k];
                                if (!session.Selection.Selected.Contains(id))
                                    session.Selection.Selected.Add(id);
                            }
                        }
                        session.Selection.AssignGroup(cg.Index, sim);
                    }
                }

                session.Selection.Clear();
                if (snapshot.SelectedIds != null)
                {
                    for (int i = 0; i < snapshot.SelectedIds.Count; i++)
                    {
                        int id = snapshot.SelectedIds[i];
                        if (!session.Selection.Selected.Contains(id))
                            session.Selection.Selected.Add(id);
                    }
                }
                session.Selection.Prune(sim);
            }

            if (session.FrameEvents != null)
                session.FrameEvents.Clear();

            return true;
        }

        internal static float NormalizeTimeScale(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f) return 1f;
            return Math.Max(0.25f, Math.Min(3.0f, value));
        }

        internal static bool IsValidFaction(SquadFaction f)
        {
            return f == SquadFaction.Neutral || f == SquadFaction.Expedition || f == SquadFaction.Void;
        }

        internal static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        internal static bool IsFinite(Vec2 v) => IsFinite(v.X) && IsFinite(v.Z);
        internal static float SanitizeFloat(float v, float fallback, float min = float.MinValue, float max = float.MaxValue)
        {
            if (!IsFinite(v)) return fallback;
            return Math.Max(min, Math.Min(max, v));
        }
        internal static float SanitizeNonNeg(float v, float fallback = 0f) => SanitizeFloat(v, fallback, 0f, float.MaxValue);
        internal static float SanitizeUnit01(float v, float fallback = 0f) => SanitizeFloat(v, fallback, 0f, 1f);
        internal static Vec2 SanitizeVec(Vec2 v) => IsFinite(v) ? v : Vec2.Zero;
        internal static SquadFaction SanitizeFaction(SquadFaction f) => IsValidFaction(f) ? f : SquadFaction.Neutral;

        internal static SquadControlRelay CloneRelay(SquadControlRelay src)
        {
            if (src == null) return null;
            return new SquadControlRelay
            {
                Id = Math.Max(0, src.Id),
                NamePt = src.NamePt ?? "Rele Tatico",
                Pos = SanitizeVec(src.Pos),
                Owner = SanitizeFaction(src.Owner),
                CaptureProgress01 = SanitizeUnit01(src.CaptureProgress01),
                CapturingFaction = SanitizeFaction(src.CapturingFaction),
                CaptureRadius = SanitizeFloat(src.CaptureRadius, 8.5f, 4f, 100f),
                Contested = src.Contested,
                EverCapturedByExpedition = src.EverCapturedByExpedition,
                EverCapturedByVoid = src.EverCapturedByVoid,
                TimesCaptured = Math.Max(0, src.TimesCaptured)
            };
        }

        internal static SquadOrder CloneOrder(SquadOrder src)
        {
            return new SquadOrder
            {
                Type = src.Type,
                Point = src.Point,
                TargetId = src.TargetId,
                BuildingId = src.BuildingId,
                AbilitySlot = src.AbilitySlot,
                PatrolOrigin = src.PatrolOrigin,
                Lane = src.Lane
            };
        }

        internal static SquadHeroDefSnapshot ExportHeroDef(SquadHeroDef hero)
        {
            if (hero == null) return null;
            var snap = new SquadHeroDefSnapshot
            {
                HeroId = hero.HeroId,
                NamePt = hero.NamePt,
                TitlePt = hero.TitlePt,
                ClassId = hero.ClassId,
                PortraitPath = hero.PortraitPath,
                Faction = hero.Faction
            };
            var b = hero.Body;
            if (b != null)
            {
                snap.BodyId = b.Id;
                snap.BodyNamePt = b.NamePt;
                snap.BodyDescriptionPt = b.DescriptionPt;
                snap.Role = b.Role;
                snap.Branch = b.Branch;
                snap.MaxHp = b.MaxHp;
                snap.MaxMana = b.MaxMana;
                snap.HpRegen = b.HpRegen;
                snap.ManaRegen = b.ManaRegen;
                snap.Armor = b.Armor;
                snap.ArmorType = b.ArmorType;
                snap.Damage = b.Damage;
                snap.DamageSpread = b.DamageSpread;
                snap.AttackType = b.AttackType;
                snap.AttackRange = b.AttackRange;
                snap.AttackCooldown = b.AttackCooldown;
                snap.SplashRadius = b.SplashRadius;
                snap.MoveSpeed = b.MoveSpeed;
                snap.SightRange = b.SightRange;
                snap.Radius = b.Radius;
                snap.Supply = b.Supply;
                snap.ModelPath = b.ModelPath;
                snap.FallbackModelPath = b.FallbackModelPath;
                snap.ModelHeight = b.ModelHeight;
                snap.IconKey = b.IconKey;
                snap.BodyPortraitPath = b.PortraitPath;
                snap.IsFlying = b.IsFlying;
                snap.FlightAltitude = b.FlightAltitude;
                snap.AltitudeLayer = b.AltitudeLayer;
                snap.TargetLayers = b.TargetLayers;
                snap.CanTargetAir = b.CanTargetAir;
                snap.CanTargetGround = b.CanTargetGround;
                snap.XpValue = b.XpValue;
                snap.BountyMinerals = b.BountyMinerals;
                snap.Tags = b.Tags;
                snap.BonusDamageAmount = b.BonusDamageAmount;
                snap.BonusVsTags = b.BonusVsTags;
                snap.IsDetector = b.IsDetector;
                snap.DetectionRadius = b.DetectionRadius;
                snap.StartsCloaked = b.StartsCloaked;
                snap.SpellResistanceFactor = b.SpellResistanceFactor;
                snap.PreferredTargetTags = b.PreferredTargetTags;
            }
            for (int i = 0; i < hero.Abilities.Count; i++)
            {
                var ab = hero.Abilities[i];
                if (ab == null) continue;
                snap.Abilities.Add(new SquadAbilitySnapshot
                {
                    SkillId = ab.SkillId,
                    NamePt = ab.NamePt,
                    IconKey = ab.IconKey,
                    Kind = ab.Kind,
                    ManaCost = ab.ManaCost,
                    Cooldown = ab.Cooldown,
                    Range = ab.Range,
                    Radius = ab.Radius,
                    Power = ab.Power,
                    Duration = ab.Duration,
                    DurationSeconds = ab.DurationSeconds,
                    EffectValue = ab.EffectValue,
                    RequiredHeroLevel = ab.RequiredHeroLevel,
                    IsUltimate = ab.IsUltimate,
                    AutocastEnabled = ab.AutocastEnabled,
                    AutocastMinEnemies = ab.AutocastMinEnemies,
                    AutocastHpThreshold = ab.AutocastHpThreshold,
                    AutocastManaReserve = ab.AutocastManaReserve,
                    AutocastPriority = ab.AutocastPriority,
                    TargetTags = ab.TargetTags,
                    SummonUnitId = ab.SummonUnitId,
                    SummonCount = ab.SummonCount,
                    IsAura = ab.IsAura,
                    BonusVsTags = ab.BonusVsTags,
                    SuicideEffects = ab.SuicideEffects
                });
            }
            return snap;
        }

        internal static SquadHeroDef ImportHeroDef(SquadHeroDefSnapshot snap)
        {
            if (snap == null || string.IsNullOrEmpty(snap.HeroId)) return null;
            var body = new SquadUnitDef
            {
                Id = string.IsNullOrEmpty(snap.BodyId) ? "hero_" + snap.HeroId : snap.BodyId,
                NamePt = snap.BodyNamePt ?? snap.NamePt,
                DescriptionPt = snap.BodyDescriptionPt,
                Faction = SanitizeFaction(snap.Faction),
                Role = Enum.IsDefined(typeof(SquadUnitRole), snap.Role) ? snap.Role : SquadUnitRole.Hero,
                Branch = Enum.IsDefined(typeof(SquadTroopBranch), snap.Branch) ? snap.Branch : SquadTroopBranch.General,
                MaxHp = Math.Max(1, snap.MaxHp),
                MaxMana = Math.Max(0, snap.MaxMana),
                HpRegen = SanitizeNonNeg(snap.HpRegen),
                ManaRegen = SanitizeNonNeg(snap.ManaRegen),
                Armor = snap.Armor,
                ArmorType = Enum.IsDefined(typeof(SquadArmorType), snap.ArmorType) ? snap.ArmorType : SquadArmorType.Hero,
                Damage = Math.Max(0, snap.Damage),
                DamageSpread = Math.Max(0, snap.DamageSpread),
                AttackType = Enum.IsDefined(typeof(SquadAttackType), snap.AttackType) ? snap.AttackType : SquadAttackType.Hero,
                AttackRange = SanitizeNonNeg(snap.AttackRange, 1.6f),
                AttackCooldown = SanitizeFloat(snap.AttackCooldown, 1.25f, 0.1f, 30f),
                SplashRadius = SanitizeNonNeg(snap.SplashRadius),
                MoveSpeed = SanitizeNonNeg(snap.MoveSpeed, 4.2f),
                SightRange = SanitizeNonNeg(snap.SightRange, 12f),
                Radius = SanitizeFloat(snap.Radius, 0.6f, 0.1f, 20f),
                Supply = Math.Max(0, snap.Supply),
                ModelPath = snap.ModelPath,
                FallbackModelPath = snap.FallbackModelPath,
                ModelHeight = SanitizeFloat(snap.ModelHeight, 1.85f, 0.1f, 40f),
                IconKey = snap.IconKey,
                PortraitPath = snap.BodyPortraitPath ?? snap.PortraitPath,
                IsFlying = snap.IsFlying,
                FlightAltitude = SanitizeNonNeg(snap.FlightAltitude),
                AltitudeLayer = Enum.IsDefined(typeof(SquadAltitudeLayer), snap.AltitudeLayer) ? snap.AltitudeLayer : SquadAltitudeLayer.Ground,
                TargetLayers = snap.TargetLayers,
                CanTargetAir = snap.CanTargetAir,
                CanTargetGround = snap.CanTargetGround,
                XpValue = Math.Max(0, snap.XpValue),
                BountyMinerals = Math.Max(0, snap.BountyMinerals),
                Tags = snap.Tags,
                BonusDamageAmount = Math.Max(0, snap.BonusDamageAmount),
                BonusVsTags = snap.BonusVsTags,
                IsDetector = snap.IsDetector,
                DetectionRadius = SanitizeNonNeg(snap.DetectionRadius),
                StartsCloaked = snap.StartsCloaked,
                SpellResistanceFactor = SanitizeFloat(snap.SpellResistanceFactor, 1f, 0f, 5f),
                PreferredTargetTags = snap.PreferredTargetTags
            };
            var hero = new SquadHeroDef
            {
                HeroId = snap.HeroId,
                NamePt = snap.NamePt,
                TitlePt = snap.TitlePt,
                ClassId = snap.ClassId,
                PortraitPath = snap.PortraitPath,
                Faction = SanitizeFaction(snap.Faction),
                Body = body
            };
            if (snap.Abilities != null)
            {
                for (int i = 0; i < snap.Abilities.Count; i++)
                {
                    var ab = snap.Abilities[i];
                    if (ab == null) continue;
                    if (!Enum.IsDefined(typeof(SquadAbilityKind), ab.Kind)) continue;
                    float rawDur = IsFinite(ab.DurationSeconds) && ab.DurationSeconds > 0f ? ab.DurationSeconds : (IsFinite(ab.Duration) && ab.Duration > 0f ? ab.Duration : 0f);
                    float dur = SanitizeNonNeg(rawDur);
                    hero.Abilities.Add(new SquadAbilityDef
                    {
                        SkillId = ab.SkillId,
                        NamePt = ab.NamePt,
                        IconKey = ab.IconKey,
                        Kind = ab.Kind,
                        ManaCost = Math.Max(0, ab.ManaCost),
                        Cooldown = SanitizeNonNeg(ab.Cooldown),
                        Range = SanitizeNonNeg(ab.Range),
                        Radius = SanitizeNonNeg(ab.Radius),
                        Power = Math.Max(0, ab.Power),
                        Duration = IsFinite(ab.Duration) && ab.Duration > 0f ? ab.Duration : dur,
                        DurationSeconds = IsFinite(ab.DurationSeconds) && ab.DurationSeconds > 0f ? ab.DurationSeconds : dur,
                        EffectValue = SanitizeFloat(ab.EffectValue, 0f, -10000f, 10000f),
                        RequiredHeroLevel = Math.Max(1, ab.RequiredHeroLevel),
                        IsUltimate = ab.IsUltimate,
                        AutocastEnabled = ab.AutocastEnabled,
                        AutocastMinEnemies = Math.Max(1, ab.AutocastMinEnemies),
                        AutocastHpThreshold = SanitizeUnit01(ab.AutocastHpThreshold, 0.68f),
                        AutocastManaReserve = SanitizeNonNeg(ab.AutocastManaReserve),
                        AutocastPriority = ab.AutocastPriority,
                        TargetTags = ab.TargetTags,
                        SummonUnitId = ab.SummonUnitId,
                        SummonCount = Math.Max(1, ab.SummonCount),
                        IsAura = ab.IsAura,
                        BonusVsTags = ab.BonusVsTags,
                        SuicideEffects = ab.SuicideEffects
                    });
                }
            }
            return hero;
        }

        internal static TerraNovaTutorialSnapshot ExportTutorial(TerraNovaRtsTutorialState tutorial)
        {
            if (tutorial == null) return new TerraNovaTutorialSnapshot { HasTutorial = false };
            var s = new TerraNovaTutorialSnapshot
            {
                HasTutorial = true,
                Step = tutorial.Step,
                Skipped = tutorial.Skipped,
                WasSkipped = tutorial.WasSkipped,
                BaseEstablished = tutorial.BaseEstablished,
                MinersBuilt = tutorial.MinersBuilt,
                MinersQueuedInStep = tutorial.MinersQueuedInStep,
                MinersCompletedInStep = tutorial.MinersCompletedInStep,
                MineralsDelivered = tutorial.MineralsDelivered,
                MetalsDelivered = tutorial.MetalsDelivered,
                OrganicDelivered = tutorial.OrganicDelivered,
                BaselineMineralsDelivered = tutorial.BaselineMineralsDelivered,
                BaselineMetalsDelivered = tutorial.BaselineMetalsDelivered,
                BaselineOrganicDelivered = tutorial.BaselineOrganicDelivered,
                SoldiersTrained = tutorial.SoldiersTrained,
                AttackCommandIssued = tutorial.AttackCommandIssued
            };
            if (TutorialFieldJustCompleted != null)
                s.JustCompleted = (bool)TutorialFieldJustCompleted.GetValue(tutorial);
            if (TutorialFieldPendingQueued != null)
                s.PendingQueuedMiners = (int)TutorialFieldPendingQueued.GetValue(tutorial);
            if (TutorialFieldTotalPendingQueued != null)
                s.TotalPendingQueuedMiners = (int)TutorialFieldTotalPendingQueued.GetValue(tutorial);
            return s;
        }

        internal static void ImportTutorial(TerraNovaTutorialSnapshot snap, TerraNovaRtsTutorialState tutorial)
        {
            if (snap == null || tutorial == null || !snap.HasTutorial) return;
            var safeStep = Enum.IsDefined(typeof(TerraNovaTutorialStep), snap.Step)
                ? snap.Step
                : TerraNovaTutorialStep.Step1_BuildBase;
            SetPrivateProp(tutorial, "Step", safeStep);
            SetPrivateProp(tutorial, "Skipped", snap.Skipped);
            SetPrivateProp(tutorial, "WasSkipped", snap.WasSkipped);
            SetPrivateProp(tutorial, "BaseEstablished", snap.BaseEstablished);
            SetPrivateProp(tutorial, "MinersBuilt", Math.Max(0, snap.MinersBuilt));
            SetPrivateProp(tutorial, "MinersQueuedInStep", Math.Max(0, snap.MinersQueuedInStep));
            SetPrivateProp(tutorial, "MinersCompletedInStep", Math.Max(0, snap.MinersCompletedInStep));
            SetPrivateProp(tutorial, "MineralsDelivered", Math.Max(0, snap.MineralsDelivered));
            SetPrivateProp(tutorial, "MetalsDelivered", Math.Max(0, snap.MetalsDelivered));
            SetPrivateProp(tutorial, "OrganicDelivered", Math.Max(0, snap.OrganicDelivered));
            SetPrivateProp(tutorial, "BaselineMineralsDelivered", Math.Max(0, snap.BaselineMineralsDelivered));
            SetPrivateProp(tutorial, "BaselineMetalsDelivered", Math.Max(0, snap.BaselineMetalsDelivered));
            SetPrivateProp(tutorial, "BaselineOrganicDelivered", Math.Max(0, snap.BaselineOrganicDelivered));
            SetPrivateProp(tutorial, "SoldiersTrained", Math.Max(0, snap.SoldiersTrained));
            SetPrivateProp(tutorial, "AttackCommandIssued", snap.AttackCommandIssued);
            if (TutorialFieldJustCompleted != null)
                TutorialFieldJustCompleted.SetValue(tutorial, snap.JustCompleted);
            if (TutorialFieldPendingQueued != null)
                TutorialFieldPendingQueued.SetValue(tutorial, Math.Max(0, snap.PendingQueuedMiners));
            if (TutorialFieldTotalPendingQueued != null)
                TutorialFieldTotalPendingQueued.SetValue(tutorial, Math.Max(0, snap.TotalPendingQueuedMiners));
        }

        private static readonly BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly BindingFlags PublicInstance = BindingFlags.Instance | BindingFlags.Public;

        private static readonly FieldInfo TutorialFieldJustCompleted =
            typeof(TerraNovaRtsTutorialState).GetField("_justCompleted", NonPublicInstance);
        private static readonly FieldInfo TutorialFieldPendingQueued =
            typeof(TerraNovaRtsTutorialState).GetField("_pendingQueuedMiners", NonPublicInstance);
        private static readonly FieldInfo TutorialFieldTotalPendingQueued =
            typeof(TerraNovaRtsTutorialState).GetField("_totalPendingQueuedMiners", NonPublicInstance);

        private static void SetPrivateProp(TerraNovaRtsTutorialState target, string name, object value)
        {
            var prop = typeof(TerraNovaRtsTutorialState).GetProperty(name, PublicInstance);
            var setter = prop?.GetSetMethod(nonPublic: true);
            setter?.Invoke(target, new[] { value });
        }
    }

    public sealed partial class SquadBattleSim
    {
        internal bool ValidateSnapshotCompatibility(SquadMapLayout sessionMap, SquadBattleSnapshot snap)
        {
            if (snap == null || snap.Entities == null) return false;
            if (snap.MapWidthTiles != Grid.Width || snap.MapHeightTiles != Grid.Height) return false;
            if (!string.IsNullOrEmpty(snap.MapId) && sessionMap != null && !string.IsNullOrEmpty(sessionMap.Id)
                && !string.Equals(snap.MapId, sessionMap.Id, StringComparison.Ordinal))
                return false;
            if (!SquadBattleSnapshot.IsValidFaction(snap.HumanFaction)
                || !SquadBattleSnapshot.IsValidFaction(snap.Winner)
                || !SquadBattleSnapshot.IsValidFaction(snap.EnemyFaction))
                return false;
            if (snap.HumanFaction == SquadFaction.Neutral
                || snap.EnemyFaction == SquadFaction.Neutral
                || snap.HumanFaction == snap.EnemyFaction)
                return false;
            if (!SquadBattleSnapshot.IsFinite(snap.ElapsedSeconds) || snap.ElapsedSeconds < 0f) return false;

            if (snap.FogRaw != null)
            {
                int expected = Fog.Width * Fog.Height;
                for (int i = 0; i < snap.FogRaw.Count; i++)
                {
                    var fg = snap.FogRaw[i];
                    if (fg == null) continue;
                    if (!SquadBattleSnapshot.IsValidFaction(fg.Faction)) return false;
                    if (fg.Width != 0 && fg.Width != Fog.Width) return false;
                    if (fg.Height != 0 && fg.Height != Fog.Height) return false;
                    if (fg.Data != null && fg.Data.Length > 0 && fg.Data.Length != expected) return false;
                }
            }

            var seenIds = new HashSet<int>();
            for (int i = 0; i < snap.Entities.Count; i++)
            {
                var es = snap.Entities[i];
                if (es == null || es.Id <= 0 || !seenIds.Add(es.Id)) return false;
                if (!Enum.IsDefined(typeof(SquadEntityKind), es.Kind)) return false;
                if (!SquadBattleSnapshot.IsValidFaction(es.Faction)) return false;
                if (!SquadBattleSnapshot.IsFinite(es.Pos) || !SquadBattleSnapshot.IsFinite(es.Hp) || !SquadBattleSnapshot.IsFinite(es.MaxHp))
                    return false;
                if (es.Kind == SquadEntityKind.Unit && SquadCatalog.Unit(es.DefId) == null) return false;
                if (es.Kind == SquadEntityKind.Building && SquadCatalog.Building(es.DefId) == null) return false;
                if (es.Kind == SquadEntityKind.Hero && es.HeroDef == null && string.IsNullOrEmpty(es.HeroId) && string.IsNullOrEmpty(es.DefId))
                    return false;
            }
            return true;
        }

        internal void ExportToSnapshot(SquadBattleSnapshot snap)
        {
            snap.HumanFaction = HumanFaction;
            if (snap.EnemyFaction == SquadFaction.Neutral)
                snap.EnemyFaction = HumanFaction == SquadFaction.Expedition ? SquadFaction.Void : SquadFaction.Expedition;
            snap.ElapsedSeconds = Time;
            snap.IsOver = IsOver;
            snap.IsDraw = IsDraw;
            snap.IsSurrender = IsSurrender;
            snap.RngSeed = _rngSeed;
            snap.RngStepCount = _rngStepCount;
            snap.Paused = Paused;
            snap.Winner = Winner;
            snap.IsPlanetaryConquestMode = IsPlanetaryConquestMode;
            snap.IsTerraNovaMode = IsTerraNovaMode;
            snap.TargetPlanetId = TargetPlanetId ?? "";
            snap.TargetPlanetName = TargetPlanetName ?? "";
            snap.ActiveTheaterCaptured = true;
            if (ActiveTheater != null)
            {
                snap.HasActiveTheater = true;
                snap.ActiveTheaterId = ActiveTheater.PlanetId ?? "";
                snap.ActiveTheaterNamePt = ActiveTheater.PlanetNamePt ?? "";
                snap.ActiveTheaterLayoutKind = ActiveTheater.LayoutKind;
                snap.ActiveTheaterBiome = ActiveTheater.Biome;
                snap.ActiveTheaterDangerLevel = Math.Max(1, ActiveTheater.DangerLevel);
                snap.ActiveTheaterRarity = ActiveTheater.Rarity;
            }
            else
            {
                snap.HasActiveTheater = false;
                snap.ActiveTheaterId = "";
                snap.ActiveTheaterNamePt = "";
                snap.ActiveTheaterLayoutKind = default(SquadTheaterLayoutKind);
                snap.ActiveTheaterBiome = default(PlanetBiome);
                snap.ActiveTheaterDangerLevel = 1;
                snap.ActiveTheaterRarity = PlanetRarity.Common;
            }
            snap.UpkeepEnabled = UpkeepEnabled;
            snap.FogEnabled = FogEnabled;
            snap.InitialBonusSupplyExpedition = InitialBonusSupplyExpedition;

            snap.NextEntityId = _nextId;
            CopyInt3(TroopsTrained, snap.TroopsTrained);
            CopyInt3(CreepsKilled, snap.CreepsKilled);
            CopyInt3(GeneralsDefeated, snap.GeneralsDefeated);
            CopyInt3(RelaysCapturedCount, snap.RelaysCapturedCount);
            snap.DefeatedUniqueGeneralIds.Clear();
            foreach (var key in _defeatedUniqueGeneralIds)
                snap.DefeatedUniqueGeneralIds.Add(key);
            snap.DefeatedUniqueGeneralIds.Sort(StringComparer.Ordinal);
            CopyBool3(_everHadBuilding, snap.EverHadBuilding);
            CopyBool3(_everHadPrimaryCitadel, snap.EverHadPrimaryCitadel);
            CopyBool3(_everCompletedPrimaryCitadel, snap.EverCompletedPrimaryCitadel);
            CopyFloat3(_lastUnderAttackAlert, snap.LastUnderAttackAlert);
            CopyFloat3(_relayMineralsAccum, snap.RelayMineralsAccum);
            CopyFloat3(_relayMetalsAccum, snap.RelayMetalsAccum);
            CopyFloat3(_relayOrganicAccum, snap.RelayOrganicAccum);

            snap.FogTimer = _fogTimer;
            snap.FogElapsed = _fogElapsed;
            snap.VictoryTimer = _victoryTimer;
            snap.SupplyTimer = _supplyTimer;
            snap.FogInitialized = _fogInitialized;

            CopyFloat3(OrbitalStrikeCooldowns, snap.OrbitalStrikeCooldowns);
            snap.OrbitalStrikeCostMinerals = OrbitalStrikeCostMinerals;
            snap.OrbitalStrikeCostMetals = OrbitalStrikeCostMetals;
            snap.OrbitalStrikeRequiresVisible = OrbitalStrikeRequiresVisible;
            snap.ConquestOrbitalInitialized = _conquestOrbitalInitialized;

            snap.PlayerStates.Clear();
            for (int f = 0; f < 3; f++)
            {
                var p = Players[f];
                var ps = new SquadPlayerStateSnapshot
                {
                    Faction = (SquadFaction)f,
                    Minerals = p.Minerals,
                    Metals = p.Metals,
                    Organic = p.Organic,
                    SupplyUsed = p.SupplyUsed,
                    SupplyCap = p.SupplyCap,
                    Defeated = p.Defeated,
                    Kills = p.Kills,
                    Losses = p.Losses,
                    MineralsGathered = p.MineralsGathered,
                    MetalsGathered = p.MetalsGathered,
                    OrganicGathered = p.OrganicGathered,
                    IncomeMultiplier = p.IncomeMultiplier,
                    WaveConfig = new SquadWaveConfigSnapshot
                    {
                        AutoWavesEnabled = p.WaveConfig.AutoWavesEnabled,
                        FocusLane = p.WaveConfig.FocusLane,
                        Preset = p.WaveConfig.Preset,
                        WaveIntervalSeconds = p.WaveConfig.WaveIntervalSeconds,
                        WaveTimer = p.WaveConfig.WaveTimer,
                        WavesDispatched = p.WaveConfig.WavesDispatched
                    }
                };
                foreach (var kv in p.UpgradeLevels)
                    ps.UpgradeLevels.Add(new SquadStringIntEntry { Key = kv.Key, Value = kv.Value });
                foreach (var id in p.ResearchInProgress)
                    ps.ResearchInProgress.Add(id);
                foreach (var kv in p.StructureLevels)
                    ps.StructureLevels.Add(new SquadBranchLevelEntry { Branch = kv.Key, Level = kv.Value });
                if (p.ActiveStructureUpgrades.Count > 0)
                {
                    var activeBranches = new List<SquadStructureBranch>(p.ActiveStructureUpgrades.Count);
                    foreach (var kv in p.ActiveStructureUpgrades)
                        activeBranches.Add(kv.Key);
                    activeBranches.Sort((a, b) => ((int)a).CompareTo((int)b));
                    for (int bi = 0; bi < activeBranches.Count; bi++)
                    {
                        var br = activeBranches[bi];
                        if (!p.ActiveStructureUpgrades.TryGetValue(br, out var ord) || ord == null) continue;
                        ps.ActiveStructureUpgrades.Add(new SquadStructureUpgradeOrderSnapshot
                        {
                            Branch = ord.Branch,
                            TargetLevel = ord.TargetLevel,
                            TotalSeconds = ord.TotalSeconds,
                            RemainingSeconds = ord.RemainingSeconds,
                            AnchorEntityId = ord.AnchorEntityId,
                            AnchorPos = ord.AnchorPos,
                            PaidCrystals = ord.PaidCrystals,
                            PaidMetals = ord.PaidMetals
                        });
                    }
                }
                ps.WaveConfig.GroundLineup.AddRange(p.WaveConfig.GroundLineup);
                ps.WaveConfig.MonsterLineup.AddRange(p.WaveConfig.MonsterLineup);
                ps.WaveConfig.ShipLineup.AddRange(p.WaveConfig.ShipLineup);
                snap.PlayerStates.Add(ps);
            }

            snap.Entities.Clear();
            for (int i = 0; i < Entities.Count; i++)
            {
                var e = Entities[i];
                if (e == null) continue;
                var es = new SquadEntitySnapshot
                {
                    Id = e.Id,
                    Kind = e.Kind,
                    Faction = e.Faction,
                    DefId = e.DefId,
                    NamePt = e.NamePt,
                    IsHero = e.IsHero,
                    HeroId = e.Hero != null ? e.Hero.HeroId : null,
                    ModelPath = e.Unit != null ? e.Unit.ModelPath : (e.Building != null ? e.Building.ModelPath : null),
                    HeroDef = e.IsHero ? SquadBattleSnapshot.ExportHeroDef(e.Hero) : null,

                    Pos = e.Pos,
                    Velocity = e.Velocity,
                    FacingDeg = e.FacingDeg,
                    Radius = e.Radius,
                    Hp = e.Hp,
                    MaxHp = e.MaxHp,
                    Mana = e.Mana,
                    MaxMana = e.MaxMana,

                    ResourceType = e.ResourceType,
                    ResourceAmount = e.ResourceAmount,
                    ResourceMax = e.ResourceMax,

                    Order = SquadBattleSnapshot.CloneOrder(e.Order),
                    PathIndex = e.PathIndex,
                    PathGoal = e.PathGoal,
                    RepathTimer = e.RepathTimer,
                    StuckTimer = e.StuckTimer,
                    BuildStuckTimer = e.BuildStuckTimer,
                    TargetId = e.TargetId,
                    AttackTimer = e.AttackTimer,
                    AttackAnimTimer = e.AttackAnimTimer,

                    AssignedLane = e.AssignedLane,
                    LaneWaypointIndex = e.LaneWaypointIndex,
                    IsWaveUnit = e.IsWaveUnit,

                    GatherNodeId = e.GatherNodeId,
                    LastGatherNodeId = e.LastGatherNodeId,
                    LastGatherResourceId = e.LastGatherResourceId,
                    LastGatherPos = e.LastGatherPos,
                    LastGatherType = e.LastGatherType,
                    HasLastGatherPos = e.HasLastGatherPos,
                    Carry = e.Carry,
                    CarryType = e.CarryType,
                    GatherTimer = e.GatherTimer,

                    UnderConstruction = e.UnderConstruction,
                    IsPrimaryCitadel = e.IsPrimaryCitadel,
                    BuildProgress = e.BuildProgress,
                    StructureLevel = e.StructureLevel,
                    Upgrading = e.Upgrading,
                    UpgradeTargetLevel = e.UpgradeTargetLevel,
                    UpgradeProgress = e.UpgradeProgress,
                    UpgradeRemainingSeconds = e.UpgradeRemainingSeconds,
                    UpgradeTotalSeconds = e.UpgradeTotalSeconds,
                    HasRally = e.HasRally,
                    RallyPoint = e.RallyPoint,
                    RallyTargetId = e.RallyTargetId,

                    Level = e.Level,
                    Xp = e.Xp,
                    UnitSkillCheckTimer = e.UnitSkillCheckTimer,
                    HeroDead = e.HeroDead,
                    ReviveTimer = e.ReviveTimer,

                    StunTimer = e.StunTimer,
                    RallyBuffTimer = e.RallyBuffTimer,
                    HealTimer = e.HealTimer,
                    SlowTimer = e.SlowTimer,
                    SlowFactor = e.SlowFactor,
                    AttackSlowTimer = e.AttackSlowTimer,
                    AttackSlowFactor = e.AttackSlowFactor,
                    PoisonTimer = e.PoisonTimer,
                    PoisonDps = e.PoisonDps,
                    PoisonSourceId = e.PoisonSourceId,
                    ArmorShredTimer = e.ArmorShredTimer,
                    ArmorShredAmount = e.ArmorShredAmount,
                    SilenceTimer = e.SilenceTimer,
                    ShieldHp = e.ShieldHp,
                    ShieldTimer = e.ShieldTimer,
                    TauntTimer = e.TauntTimer,
                    TauntTargetId = e.TauntTargetId,
                    EnsnareTimer = e.EnsnareTimer,
                    GravityPulledTimer = e.GravityPulledTimer,
                    RevealedTimer = e.RevealedTimer,
                    CloakDelayTimer = e.CloakDelayTimer,
                    SiegeModeActive = e.SiegeModeActive,
                    IsDefendingStance = e.IsDefendingStance,
                    ManualMoveGraceTimer = e.ManualMoveGraceTimer,
                    StimpackTimer = e.StimpackTimer,
                    IsSummoned = e.IsSummoned,
                    SummonLifeTimer = e.SummonLifeTimer,
                    CreepLastSwitchTimer = e.CreepLastSwitchTimer,
                    AutocastTickCooldown = e.AutocastTickCooldown,
                    LastDamagedAt = e.LastDamagedAt,
                    LastAttackerId = e.LastAttackerId,

                    CampId = e.CampId,
                    HomePos = e.HomePos,
                    Leashing = e.Leashing
                };

                for (int k = 0; k < e.Queue.Count; k++)
                    es.Queue.Add(SquadBattleSnapshot.CloneOrder(e.Queue[k]));
                if (e.Path != null)
                    es.Path.AddRange(e.Path);
                for (int k = 0; k < e.Production.Count; k++)
                {
                    var item = e.Production[k];
                    if (item == null) continue;
                    es.Production.Add(new SquadProductionItemSnapshot
                    {
                        Id = item.Id,
                        IsUpgrade = item.IsUpgrade,
                        Total = item.Total,
                        Remaining = item.Remaining,
                        CostMinerals = item.CostMinerals,
                        CostMetals = item.CostMetals
                    });
                }
                for (int k = 0; k < 4; k++)
                {
                    es.AbilityCooldowns[k] = k < e.AbilityCooldowns.Length ? e.AbilityCooldowns[k] : 0f;
                    es.AbilityAutocast[k] = k < e.AbilityAutocast.Length ? e.AbilityAutocast[k] : true;
                }

                if (_poisonAccum.TryGetValue(e.Id, out float pa)) { es.HasPoisonAccum = true; es.PoisonAccum = pa; }
                if (_siegeDeployTimer.TryGetValue(e.Id, out float sd)) { es.HasSiegeDeployTimer = true; es.SiegeDeployTimer = sd; }
                if (_buildProgressAnchor.TryGetValue(e.Id, out Vec2 ba)) { es.HasBuildProgressAnchor = true; es.BuildProgressAnchor = ba; }
                if (_buildProgressTime.TryGetValue(e.Id, out float bt)) { es.HasBuildProgressTime = true; es.BuildProgressTime = bt; }
                if (_repairMinAccumByEntity.TryGetValue(e.Id, out float rmin)) { es.HasRepairMinAccum = true; es.RepairMinAccum = rmin; }
                if (_repairMetAccumByEntity.TryGetValue(e.Id, out float rmet)) { es.HasRepairMetAccum = true; es.RepairMetAccum = rmet; }
                if (_idleLeashAnchor.TryGetValue(e.Id, out Vec2 il)) { es.HasIdleLeashAnchor = true; es.IdleLeashAnchor = il; }
                if (_unreachableGoalRetries.TryGetValue(e.Id, out int ur)) { es.HasUnreachableGoalRetries = true; es.UnreachableGoalRetries = ur; }
                if (_lastUnreachableGoal.TryGetValue(e.Id, out Vec2 lug)) { es.HasLastUnreachableGoal = true; es.LastUnreachableGoal = lug; }
                if (_moveStuckState.TryGetValue(e.Id, out var ms) && SquadBattleSnapshot.IsFinite(ms.Anchor) && SquadBattleSnapshot.IsFinite(ms.Goal))
                {
                    es.HasMoveStuckState = true;
                    es.MoveStuckAnchor = ms.Anchor;
                    es.MoveStuckGoal = ms.Goal;
                }
                if (_poisonSourceFaction.TryGetValue(e.Id, out SquadFaction psf))
                {
                    es.HasPoisonSourceFaction = true;
                    es.PoisonSourceFaction = psf;
                }
                if (_lastRepairNoResAlertTime.TryGetValue(e.Id, out float lra) && SquadBattleSnapshot.IsFinite(lra))
                {
                    es.HasLastRepairNoResAlertTime = true;
                    es.LastRepairNoResAlertTime = lra;
                }

                snap.Entities.Add(es);
            }

            snap.Camps.Clear();
            for (int i = 0; i < Camps.Count; i++)
            {
                var c = Camps[i];
                if (c == null) continue;
                var cs = new SquadCreepCampSnapshot
                {
                    Id = c.Id,
                    NamePt = c.NamePt,
                    Center = c.Center,
                    Level = c.Level,
                    Cleared = c.Cleared
                };
                cs.Members.AddRange(c.Members);
                snap.Camps.Add(cs);
            }

            snap.FogRaw.Clear();
            for (int f = 0; f < 3; f++)
            {
                var raw = Fog.Raw((SquadFaction)f);
                var copy = new byte[raw.Length];
                if (raw.Length > 0) Buffer.BlockCopy(raw, 0, copy, 0, raw.Length);
                snap.FogRaw.Add(new SquadFactionFogSnapshot
                {
                    Faction = (SquadFaction)f,
                    Width = Fog.Width,
                    Height = Fog.Height,
                    Data = copy
                });
            }

            snap.LastKnownBuildings.Clear();
            for (int f = 0; f < 3; f++)
            {
                var lkb = new SquadFactionLastKnownBuildingsSnapshot { Faction = (SquadFaction)f };
                foreach (var kv in _lastKnownBuildings[f])
                    lkb.Buildings.Add(kv.Value);
                snap.LastKnownBuildings.Add(lkb);
            }

            snap.RevealZones.Clear();
            for (int i = 0; i < _revealZones.Count; i++)
            {
                var rz = _revealZones[i];
                snap.RevealZones.Add(new SquadRevealZoneSnapshot
                {
                    X = rz.x,
                    Z = rz.z,
                    Radius = rz.radius,
                    Timer = rz.timer,
                    Viewer = rz.viewer
                });
            }

            snap.Relays.Clear();
            for (int i = 0; i < Relays.Count; i++)
            {
                var r = SquadBattleSnapshot.CloneRelay(Relays[i]);
                if (r != null) snap.Relays.Add(r);
            }

            snap.LastRelayProgressEmitTimes.Clear();
            foreach (var kv in _lastRelayProgressEmitTime)
            {
                if (kv.Key > 0 && SquadBattleSnapshot.IsFinite(kv.Value))
                    snap.LastRelayProgressEmitTimes.Add(new SquadIntFloatEntry { Key = kv.Key, Value = kv.Value });
            }
            snap.LastRelayProgressEmitTimes.Sort((a, b) => a.Key.CompareTo(b.Key));

            snap.PendingOrbitalStrikes.Clear();
            for (int i = 0; i < PendingOrbitalStrikes.Count; i++)
                snap.PendingOrbitalStrikes.Add(PendingOrbitalStrikes[i]);

            var hazardSnap = new SquadBiomeHazardSnapshot
            {
                ActiveKind = ActiveHazardKind,
                IntervalSeconds = ActiveHazardIntervalSeconds,
                Radius = ActiveHazardRadius,
                Damage = ActiveHazardDamage,
                Timer = BiomeHazardTimer,
                TelegraphActive = BiomeHazardTelegraphActive,
                TelegraphPos = BiomeHazardTelegraphPos,
                TelegraphRemaining = BiomeHazardTelegraphRemaining,
                TelegraphTotal = BiomeHazardTelegraphTotal
            };
            for (int i = 0; i < ActiveBiomeHazardTelegraphs.Count; i++)
            {
                var ht = ActiveBiomeHazardTelegraphs[i];
                if (ht == null) continue;
                hazardSnap.ActiveTelegraphs.Add(new SquadBiomeHazardTelegraphSnapshot
                {
                    Kind = ht.Kind,
                    Pos = ht.Pos,
                    Radius = ht.Radius,
                    Damage = ht.Damage,
                    Remaining = ht.Remaining,
                    Total = ht.Total
                });
            }
            snap.BiomeHazards = hazardSnap;

            snap.TutorialState = SquadBattleSnapshot.ExportTutorial(TerraNovaTutorial);

            snap.UnderAttackAlerts.Clear();
            for (int i = 0; i < UnderAttackAlerts.Count; i++)
            {
                var a = UnderAttackAlerts[i];
                snap.UnderAttackAlerts.Add(new SquadUnderAttackAlertSnapshot { Pos = a.Pos, Time = a.Time, Text = a.Text });
            }

            snap.TacticalEvents.Clear();
            for (int i = 0; i < TacticalEvents.Count; i++)
                snap.TacticalEvents.Add(TacticalEvents[i]);

            snap.PendingEvents.Clear();
            for (int i = 0; i < Events.Count; i++)
            {
                var ev = Events[i];
                snap.PendingEvents.Add(new SquadEventSnapshot
                {
                    Type = ev.Type,
                    SourceId = ev.SourceId,
                    TargetId = ev.TargetId,
                    Point = ev.Point,
                    Text = ev.Text,
                    Amount = ev.Amount,
                    Faction = ev.Faction,
                    AbilityKind = ev.AbilityKind
                });
            }
        }

        internal bool ImportFromSnapshot(SquadBattleSnapshot snap)
        {
            // Preserva definicoes de heroi ja existentes para fallback caso o snapshot nao traga HeroDef completo.
            var existingHeroById = new Dictionary<int, SquadHeroDef>();
            var existingHeroByKey = new Dictionary<string, SquadHeroDef>(StringComparer.Ordinal);
            for (int i = 0; i < Entities.Count; i++)
            {
                var old = Entities[i];
                if (old == null || !old.IsHero || old.Hero == null) continue;
                existingHeroById[old.Id] = old.Hero;
                string key = ((int)old.Faction) + ":" + (old.Hero.HeroId ?? "");
                if (!existingHeroByKey.ContainsKey(key)) existingHeroByKey[key] = old.Hero;
            }

            // Pre-resolve todas as entidades antes de mutar a grade/listas vivas (evita corrupcao parcial).
            var builtEntities = new List<SquadEntity>(snap.Entities.Count);
            int maxEntityId = 0;
            for (int i = 0; i < snap.Entities.Count; i++)
            {
                var es = snap.Entities[i];
                var entity = BuildEntityFromSnapshot(es, existingHeroById, existingHeroByKey);
                if (entity == null) return false;
                builtEntities.Add(entity);
                if (entity.Id > maxEntityId) maxEntityId = entity.Id;
            }

            // Libera ocupacoes atuais da grade preservando _terrainBlocked do mapa.
            for (int i = 0; i < Entities.Count; i++)
            {
                var old = Entities[i];
                if (old != null) Grid.Release(old.Id);
            }

            Entities.Clear();
            _byId.Clear();
            Camps.Clear();
            Relays.Clear();
            PendingOrbitalStrikes.Clear();
            UnderAttackAlerts.Clear();
            TacticalEvents.Clear();
            Events.Clear();
            _revealZones.Clear();
            ClearLastKnownBuildings();
            _defeatedUniqueGeneralIds.Clear();
            _poisonAccum.Clear();
            _siegeDeployTimer.Clear();
            _buildProgressAnchor.Clear();
            _buildProgressTime.Clear();
            _repairMinAccumByEntity.Clear();
            _repairMetAccumByEntity.Clear();
            _idleLeashAnchor.Clear();
            _unreachableGoalRetries.Clear();
            _lastUnreachableGoal.Clear();
            _moveStuckState.Clear();
            _poisonSourceFaction.Clear();
            _lastRepairNoResAlertTime.Clear();
            _lastRelayProgressEmitTime.Clear();
            ResetDeferredVictoryCheck();

            HumanFaction = snap.HumanFaction;
            RestoreSimClock(snap.ElapsedSeconds);
            SetMatchOutcome(snap.IsOver, snap.Winner, snap.IsDraw, snap.IsSurrender);
            RestoreRngState(snap.RngSeed, snap.RngStepCount);
            Paused = snap.Paused;
            IsPlanetaryConquestMode = snap.IsPlanetaryConquestMode;
            IsTerraNovaMode = snap.IsTerraNovaMode;
            TargetPlanetId = snap.TargetPlanetId ?? "";
            TargetPlanetName = snap.TargetPlanetName ?? "";
            RestoreActiveTheaterFromSnapshot(snap);
            UpkeepEnabled = snap.UpkeepEnabled;
            FogEnabled = snap.FogEnabled;
            InitialBonusSupplyExpedition = snap.InitialBonusSupplyExpedition;

            _nextEventSeq = 0;
            _nextTacticalEventSeq = 0;
            int safeNextId = maxEntityId == int.MaxValue ? int.MaxValue : maxEntityId + 1;
            _nextId = Math.Max(1, Math.Max(snap.NextEntityId, safeNextId));
            CopyInt3(snap.TroopsTrained, TroopsTrained);
            CopyInt3(snap.CreepsKilled, CreepsKilled);
            CopyInt3(snap.GeneralsDefeated, GeneralsDefeated);
            CopyInt3(snap.RelaysCapturedCount, RelaysCapturedCount);
            if (snap.DefeatedUniqueGeneralIds != null)
            {
                for (int i = 0; i < snap.DefeatedUniqueGeneralIds.Count; i++)
                {
                    string key = snap.DefeatedUniqueGeneralIds[i];
                    if (!string.IsNullOrEmpty(key)) _defeatedUniqueGeneralIds.Add(key);
                }
            }
            CopyBool3(snap.EverHadBuilding, _everHadBuilding);
            CopyBool3(snap.EverHadPrimaryCitadel, _everHadPrimaryCitadel);
            CopyBool3(snap.EverCompletedPrimaryCitadel, _everCompletedPrimaryCitadel);
            CopyFloat3(snap.LastUnderAttackAlert, _lastUnderAttackAlert);
            for (int i = 0; i < 3; i++)
                _lastUnderAttackAlert[i] = SquadBattleSnapshot.SanitizeFloat(_lastUnderAttackAlert[i], -99f, -999f, 1e7f);
            CopyFloat3(snap.RelayMineralsAccum, _relayMineralsAccum);
            CopyFloat3(snap.RelayMetalsAccum, _relayMetalsAccum);
            CopyFloat3(snap.RelayOrganicAccum, _relayOrganicAccum);
            for (int i = 0; i < 3; i++)
            {
                _relayMineralsAccum[i] = SquadBattleSnapshot.SanitizeNonNeg(_relayMineralsAccum[i]);
                _relayMetalsAccum[i] = SquadBattleSnapshot.SanitizeNonNeg(_relayMetalsAccum[i]);
                _relayOrganicAccum[i] = SquadBattleSnapshot.SanitizeNonNeg(_relayOrganicAccum[i]);
            }

            _fogTimer = SquadBattleSnapshot.SanitizeNonNeg(snap.FogTimer);
            _fogElapsed = SquadBattleSnapshot.SanitizeNonNeg(snap.FogElapsed);
            _victoryTimer = SquadBattleSnapshot.SanitizeNonNeg(snap.VictoryTimer);
            _supplyTimer = SquadBattleSnapshot.SanitizeNonNeg(snap.SupplyTimer);
            _fogInitialized = snap.FogInitialized;

            CopyFloat3(snap.OrbitalStrikeCooldowns, OrbitalStrikeCooldowns);
            for (int i = 0; i < 3; i++)
                OrbitalStrikeCooldowns[i] = SquadBattleSnapshot.SanitizeNonNeg(OrbitalStrikeCooldowns[i]);
            OrbitalStrikeCostMinerals = Math.Max(0, snap.OrbitalStrikeCostMinerals);
            OrbitalStrikeCostMetals = Math.Max(0, snap.OrbitalStrikeCostMetals);
            OrbitalStrikeRequiresVisible = snap.OrbitalStrikeRequiresVisible;
            _conquestOrbitalInitialized = snap.ConquestOrbitalInitialized;

            for (int f = 0; f < 3; f++)
            {
                var p = Players[f];
                p.Faction = (SquadFaction)f;
                p.UpgradeLevels.Clear();
                p.ResearchInProgress.Clear();
                p.StructureLevels.Clear();
                p.ActiveStructureUpgrades.Clear();
                p.WaveConfig.GroundLineup.Clear();
                p.WaveConfig.MonsterLineup.Clear();
                p.WaveConfig.ShipLineup.Clear();
            }

            if (snap.PlayerStates != null)
            {
                for (int i = 0; i < snap.PlayerStates.Count; i++)
                {
                    var ps = snap.PlayerStates[i];
                    if (ps == null || !SquadBattleSnapshot.IsValidFaction(ps.Faction)) continue;
                    var p = Players[(int)ps.Faction];
                    p.Minerals = Math.Max(0, ps.Minerals);
                    p.Metals = Math.Max(0, ps.Metals);
                    p.Organic = Math.Max(0, ps.Organic);
                    p.SupplyUsed = Math.Max(0, ps.SupplyUsed);
                    p.SupplyCap = Math.Max(0, ps.SupplyCap);
                    p.Defeated = ps.Defeated;
                    p.Kills = Math.Max(0, ps.Kills);
                    p.Losses = Math.Max(0, ps.Losses);
                    p.MineralsGathered = Math.Max(0, ps.MineralsGathered);
                    p.MetalsGathered = Math.Max(0, ps.MetalsGathered);
                    p.OrganicGathered = Math.Max(0, ps.OrganicGathered);
                    p.IncomeMultiplier = ps.IncomeMultiplier > 0f && SquadBattleSnapshot.IsFinite(ps.IncomeMultiplier) ? Math.Min(100f, ps.IncomeMultiplier) : 1f;
                    if (ps.UpgradeLevels != null)
                    {
                        for (int k = 0; k < ps.UpgradeLevels.Count; k++)
                        {
                            var u = ps.UpgradeLevels[k];
                            if (!string.IsNullOrEmpty(u.Key)) p.UpgradeLevels[u.Key] = Math.Max(0, u.Value);
                        }
                    }
                    if (ps.ResearchInProgress != null)
                    {
                        for (int k = 0; k < ps.ResearchInProgress.Count; k++)
                        {
                            string r = ps.ResearchInProgress[k];
                            if (!string.IsNullOrEmpty(r)) p.ResearchInProgress.Add(r);
                        }
                    }
                    if (ps.StructureLevels != null)
                    {
                        for (int k = 0; k < ps.StructureLevels.Count; k++)
                        {
                            var b = ps.StructureLevels[k];
                            if (!Enum.IsDefined(typeof(SquadStructureBranch), b.Branch) || b.Branch == SquadStructureBranch.None) continue;
                            p.SetStructureLevel(b.Branch, Math.Max(1, Math.Min(SquadStructureUpgradeRules.MaxLevel, b.Level)));
                        }
                    }
                    if (ps.ActiveStructureUpgrades != null)
                    {
                        for (int k = 0; k < ps.ActiveStructureUpgrades.Count; k++)
                        {
                            var ord = ps.ActiveStructureUpgrades[k];
                            if (ord == null || ord.Branch == SquadStructureBranch.None || !Enum.IsDefined(typeof(SquadStructureBranch), ord.Branch)) continue;
                            int curLv = p.GetStructureLevel(ord.Branch);
                            int targetLv = Math.Max(2, Math.Min(SquadStructureUpgradeRules.MaxLevel, ord.TargetLevel));
                            if (targetLv <= curLv) continue;
                            float total = SquadBattleSnapshot.IsFinite(ord.TotalSeconds) && ord.TotalSeconds > 0f
                                ? ord.TotalSeconds
                                : SquadStructureUpgradeTimerRules.GetUpgradeDurationSeconds(ord.Branch, targetLv);
                            float rem = SquadBattleSnapshot.IsFinite(ord.RemainingSeconds)
                                ? Math.Max(0f, Math.Min(total, ord.RemainingSeconds))
                                : total;
                            Vec2 anchorPos = SquadBattleSnapshot.IsFinite(ord.AnchorPos) ? ord.AnchorPos : Vec2.Zero;
                            p.ActiveStructureUpgrades[ord.Branch] = new SquadStructureUpgradeOrder
                            {
                                Branch = ord.Branch,
                                TargetLevel = targetLv,
                                TotalSeconds = total,
                                RemainingSeconds = rem,
                                AnchorEntityId = Math.Max(0, ord.AnchorEntityId),
                                AnchorPos = anchorPos,
                                PaidCrystals = Math.Max(0, ord.PaidCrystals),
                                PaidMetals = Math.Max(0, ord.PaidMetals)
                            };
                        }
                    }
                    if (ps.WaveConfig != null)
                    {
                        p.WaveConfig.AutoWavesEnabled = ps.WaveConfig.AutoWavesEnabled;
                        p.WaveConfig.FocusLane = Enum.IsDefined(typeof(SquadLaneId), ps.WaveConfig.FocusLane) ? ps.WaveConfig.FocusLane : SquadLaneId.All;
                        p.WaveConfig.Preset = Enum.IsDefined(typeof(SquadWavePreset), ps.WaveConfig.Preset) ? ps.WaveConfig.Preset : SquadWavePreset.Balanced;
                        p.WaveConfig.WaveIntervalSeconds = SquadBattleSnapshot.SanitizeFloat(ps.WaveConfig.WaveIntervalSeconds, 26f, 1f, 600f);
                        p.WaveConfig.WaveTimer = SquadBattleSnapshot.SanitizeFloat(ps.WaveConfig.WaveTimer, 8f, 0f, 600f);
                        p.WaveConfig.WavesDispatched = Math.Max(0, ps.WaveConfig.WavesDispatched);
                        if (ps.WaveConfig.GroundLineup != null) p.WaveConfig.GroundLineup.AddRange(ps.WaveConfig.GroundLineup);
                        if (ps.WaveConfig.MonsterLineup != null) p.WaveConfig.MonsterLineup.AddRange(ps.WaveConfig.MonsterLineup);
                        if (ps.WaveConfig.ShipLineup != null) p.WaveConfig.ShipLineup.AddRange(ps.WaveConfig.ShipLineup);
                    }
                }
            }

            for (int i = 0; i < builtEntities.Count; i++)
            {
                var e = builtEntities[i];
                var es = snap.Entities[i];
                Entities.Add(e);
                _byId[e.Id] = e;
                if (e.IsBuilding)
                {
                    if (e.Alive)
                    {
                        Grid.Occupy(e.Pos, e.Footprint, e.Id);
                        SquadStructureUpgradeTimerRules.SyncEntityUpgradeVisualState(Player(e.Faction), e);
                    }
                    else
                    {
                        SquadStructureUpgradeTimerRules.ClearEntityUpgradeVisualState(e);
                    }
                }
                else if (e.IsResource && e.ResourceAmount > 0)
                    Grid.Occupy(e.Pos, 1, e.Id);

                if (es.HasPoisonAccum && SquadBattleSnapshot.IsFinite(es.PoisonAccum) && es.PoisonAccum >= 0f) _poisonAccum[e.Id] = es.PoisonAccum;
                if (es.HasSiegeDeployTimer && SquadBattleSnapshot.IsFinite(es.SiegeDeployTimer) && es.SiegeDeployTimer >= 0f) _siegeDeployTimer[e.Id] = es.SiegeDeployTimer;
                if (es.HasBuildProgressAnchor && SquadBattleSnapshot.IsFinite(es.BuildProgressAnchor)) _buildProgressAnchor[e.Id] = es.BuildProgressAnchor;
                if (es.HasBuildProgressTime && SquadBattleSnapshot.IsFinite(es.BuildProgressTime) && es.BuildProgressTime >= 0f) _buildProgressTime[e.Id] = es.BuildProgressTime;
                if (es.HasRepairMinAccum && SquadBattleSnapshot.IsFinite(es.RepairMinAccum) && es.RepairMinAccum >= 0f) _repairMinAccumByEntity[e.Id] = es.RepairMinAccum;
                if (es.HasRepairMetAccum && SquadBattleSnapshot.IsFinite(es.RepairMetAccum) && es.RepairMetAccum >= 0f) _repairMetAccumByEntity[e.Id] = es.RepairMetAccum;
                if (es.HasIdleLeashAnchor && SquadBattleSnapshot.IsFinite(es.IdleLeashAnchor)) _idleLeashAnchor[e.Id] = es.IdleLeashAnchor;
                if (es.HasUnreachableGoalRetries && es.UnreachableGoalRetries >= 0) _unreachableGoalRetries[e.Id] = es.UnreachableGoalRetries;
                if (es.HasLastUnreachableGoal && SquadBattleSnapshot.IsFinite(es.LastUnreachableGoal)) _lastUnreachableGoal[e.Id] = es.LastUnreachableGoal;
                if (es.HasMoveStuckState && SquadBattleSnapshot.IsFinite(es.MoveStuckAnchor) && SquadBattleSnapshot.IsFinite(es.MoveStuckGoal))
                    _moveStuckState[e.Id] = (es.MoveStuckAnchor, es.MoveStuckGoal);
                if (es.HasPoisonSourceFaction && SquadBattleSnapshot.IsValidFaction(es.PoisonSourceFaction))
                    _poisonSourceFaction[e.Id] = es.PoisonSourceFaction;
                if (es.HasLastRepairNoResAlertTime && SquadBattleSnapshot.IsFinite(es.LastRepairNoResAlertTime))
                    _lastRepairNoResAlertTime[e.Id] = es.LastRepairNoResAlertTime;
            }

            if (snap.Camps != null)
            {
                var seenCampIds = new HashSet<int>();
                for (int i = 0; i < snap.Camps.Count; i++)
                {
                    var cs = snap.Camps[i];
                    if (cs == null || cs.Id <= 0 || !seenCampIds.Add(cs.Id)) continue;
                    if (!SquadBattleSnapshot.IsFinite(cs.Center)) continue;
                    var camp = new SquadCreepCamp
                    {
                        Id = cs.Id,
                        NamePt = cs.NamePt,
                        Center = cs.Center,
                        Level = Math.Max(1, cs.Level),
                        Cleared = cs.Cleared
                    };
                    if (cs.Members != null)
                    {
                        for (int m = 0; m < cs.Members.Count; m++)
                        {
                            int mid = cs.Members[m];
                            if (mid > 0 && !camp.Members.Contains(mid) && _byId.ContainsKey(mid))
                                camp.Members.Add(mid);
                        }
                    }
                    Camps.Add(camp);
                }
            }

            int fogLen = Fog.Width * Fog.Height;
            for (int f = 0; f < 3; f++)
            {
                var dst = Fog.Raw((SquadFaction)f);
                Array.Clear(dst, 0, dst.Length);
            }
            bool anyFogLoaded = false;
            if (snap.FogRaw != null && snap.FogRaw.Count > 0)
            {
                for (int i = 0; i < snap.FogRaw.Count; i++)
                {
                    var fg = snap.FogRaw[i];
                    if (fg == null || !SquadBattleSnapshot.IsValidFaction(fg.Faction) || fg.Data == null || fg.Data.Length != fogLen) continue;
                    var dst = Fog.Raw(fg.Faction);
                    if (dst.Length != fogLen) continue;
                    for (int k = 0; k < fogLen; k++)
                    {
                        byte v = fg.Data[k];
                        dst[k] = v > SquadFog.Visible ? SquadFog.Visible : v;
                    }
                    anyFogLoaded = true;
                }
            }
            if (!anyFogLoaded && _fogInitialized)
                _fogInitialized = false;

            if (snap.LastKnownBuildings != null)
            {
                for (int i = 0; i < snap.LastKnownBuildings.Count; i++)
                {
                    var lkb = snap.LastKnownBuildings[i];
                    if (lkb == null || !SquadBattleSnapshot.IsValidFaction(lkb.Faction) || lkb.Buildings == null) continue;
                    var dict = _lastKnownBuildings[(int)lkb.Faction];
                    for (int k = 0; k < lkb.Buildings.Count; k++)
                    {
                        var b = lkb.Buildings[k];
                        if (!SquadBattleSnapshot.IsValidFaction(b.Faction) || !SquadBattleSnapshot.IsFinite(b.Pos)) continue;
                        b.Hp = SquadBattleSnapshot.SanitizeNonNeg(b.Hp);
                        b.MaxHp = SquadBattleSnapshot.SanitizeNonNeg(b.MaxHp, 1f);
                        b.BuildProgress = SquadBattleSnapshot.SanitizeUnit01(b.BuildProgress, 1f);
                        b.StructureLevel = Math.Max(1, Math.Min(SquadStructureUpgradeRules.MaxLevel, b.StructureLevel));
                        dict[b.Id] = b;
                    }
                }
            }

            if (snap.RevealZones != null)
            {
                for (int i = 0; i < snap.RevealZones.Count; i++)
                {
                    var rz = snap.RevealZones[i];
                    if (!SquadBattleSnapshot.IsValidFaction(rz.Viewer) || rz.Viewer == SquadFaction.Neutral) continue;
                    if (!SquadBattleSnapshot.IsFinite(rz.X) || !SquadBattleSnapshot.IsFinite(rz.Z)
                        || !SquadBattleSnapshot.IsFinite(rz.Radius) || rz.Radius <= 0f
                        || !SquadBattleSnapshot.IsFinite(rz.Timer) || rz.Timer <= 0f)
                        continue;
                    _revealZones.Add((rz.X, rz.Z, rz.Radius, rz.Timer, rz.Viewer));
                }
            }

            if (snap.Relays != null)
            {
                for (int i = 0; i < snap.Relays.Count; i++)
                {
                    var r = SquadBattleSnapshot.CloneRelay(snap.Relays[i]);
                    if (r != null) Relays.Add(r);
                }
            }

            if (snap.LastRelayProgressEmitTimes != null)
            {
                for (int i = 0; i < snap.LastRelayProgressEmitTimes.Count; i++)
                {
                    var entry = snap.LastRelayProgressEmitTimes[i];
                    if (entry.Key > 0 && SquadBattleSnapshot.IsFinite(entry.Value))
                        _lastRelayProgressEmitTime[entry.Key] = entry.Value;
                }
            }

            if (snap.PendingOrbitalStrikes != null)
            {
                for (int i = 0; i < snap.PendingOrbitalStrikes.Count; i++)
                {
                    var os = snap.PendingOrbitalStrikes[i];
                    if (!SquadBattleSnapshot.IsValidFaction(os.Faction) || os.Faction == SquadFaction.Neutral) continue;
                    if (!SquadBattleSnapshot.IsFinite(os.TargetPos)) continue;
                    if (!SquadBattleSnapshot.IsFinite(os.Radius) || os.Radius <= 0f) continue;
                    if (!SquadBattleSnapshot.IsFinite(os.TimeRemaining) || os.TimeRemaining < 0f) continue;
                    if (!SquadBattleSnapshot.IsFinite(os.TotalTelegraph) || os.TotalTelegraph < 0f) continue;
                    os.Damage = Math.Max(0, os.Damage);
                    PendingOrbitalStrikes.Add(os);
                }
            }

            ClearActiveHazardTelegraphs();
            if (snap.BiomeHazards != null)
            {
                ActiveHazardKind = Enum.IsDefined(typeof(SquadBiomeHazardKind), snap.BiomeHazards.ActiveKind)
                    ? snap.BiomeHazards.ActiveKind
                    : SquadBiomeHazardKind.None;
                ActiveHazardIntervalSeconds = SquadBattleSnapshot.SanitizeFloat(snap.BiomeHazards.IntervalSeconds, 22f, 1f, 600f);
                ActiveHazardRadius = SquadBattleSnapshot.SanitizeFloat(snap.BiomeHazards.Radius, 8.5f, 1f, 100f);
                ActiveHazardDamage = Math.Max(0, snap.BiomeHazards.Damage);
                BiomeHazardTimer = SquadBattleSnapshot.SanitizeNonNeg(snap.BiomeHazards.Timer, 14f);
                if (snap.BiomeHazards.ActiveTelegraphs != null && snap.BiomeHazards.ActiveTelegraphs.Count > 0)
                {
                    for (int i = 0; i < snap.BiomeHazards.ActiveTelegraphs.Count; i++)
                    {
                        var ht = snap.BiomeHazards.ActiveTelegraphs[i];
                        if (!Enum.IsDefined(typeof(SquadBiomeHazardKind), ht.Kind)) continue;
                        if (!SquadBattleSnapshot.IsFinite(ht.Pos)) continue;
                        float total = SquadBattleSnapshot.SanitizeFloat(ht.Total, 2.0f, 0.05f, 60f);
                        float rem = SquadBattleSnapshot.SanitizeFloat(ht.Remaining, total, 0f, total);
                        ActiveBiomeHazardTelegraphs.Add(new SquadBiomeHazardTelegraph
                        {
                            Kind = ht.Kind,
                            Pos = ht.Pos,
                            Radius = SquadBattleSnapshot.SanitizeFloat(ht.Radius, ActiveHazardRadius, 0.5f, 100f),
                            Damage = Math.Max(0, ht.Damage),
                            Remaining = rem,
                            Total = total
                        });
                    }
                    SyncLegacyBiomeHazardTelegraph();
                }
                else if (snap.BiomeHazards.TelegraphActive && SquadBattleSnapshot.IsFinite(snap.BiomeHazards.TelegraphPos))
                {
                    float total = SquadBattleSnapshot.SanitizeFloat(snap.BiomeHazards.TelegraphTotal, 2.0f, 0.05f, 60f);
                    float rem = SquadBattleSnapshot.SanitizeFloat(snap.BiomeHazards.TelegraphRemaining, total, 0f, total);
                    ActiveBiomeHazardTelegraphs.Add(new SquadBiomeHazardTelegraph
                    {
                        Kind = ActiveHazardKind,
                        Pos = snap.BiomeHazards.TelegraphPos,
                        Radius = ActiveHazardRadius,
                        Damage = ActiveHazardDamage,
                        Remaining = rem > 0f ? rem : total,
                        Total = total
                    });
                    SyncLegacyBiomeHazardTelegraph();
                }
                else
                {
                    BiomeHazardTelegraphPos = SquadBattleSnapshot.SanitizeVec(snap.BiomeHazards.TelegraphPos);
                    BiomeHazardTelegraphTotal = SquadBattleSnapshot.SanitizeFloat(snap.BiomeHazards.TelegraphTotal, 2.0f, 0.05f, 60f);
                }
            }

            if (snap.TutorialState != null && snap.TutorialState.HasTutorial)
            {
                if (TerraNovaTutorial == null) TerraNovaTutorial = new TerraNovaRtsTutorialState();
                SquadBattleSnapshot.ImportTutorial(snap.TutorialState, TerraNovaTutorial);
            }
            else
            {
                TerraNovaTutorial = null;
            }

            if (snap.UnderAttackAlerts != null)
            {
                for (int i = 0; i < snap.UnderAttackAlerts.Count; i++)
                {
                    var a = snap.UnderAttackAlerts[i];
                    if (!SquadBattleSnapshot.IsFinite(a.Pos) || !SquadBattleSnapshot.IsFinite(a.Time)) continue;
                    UnderAttackAlerts.Add((a.Pos, a.Time, a.Text));
                }
            }

            if (snap.TacticalEvents != null)
            {
                for (int i = 0; i < snap.TacticalEvents.Count; i++)
                {
                    var te = snap.TacticalEvents[i];
                    te.Seq = 0;
                    TacticalEvents.Add(te);
                }
            }

            if (snap.PendingEvents != null)
            {
                for (int i = 0; i < snap.PendingEvents.Count; i++)
                {
                    var ev = snap.PendingEvents[i];
                    Events.Add(new SquadEvent
                    {
                        Type = ev.Type,
                        SourceId = ev.SourceId,
                        TargetId = ev.TargetId,
                        Point = SquadBattleSnapshot.SanitizeVec(ev.Point),
                        Text = ev.Text,
                        Amount = ev.Amount,
                        Faction = SquadBattleSnapshot.SanitizeFaction(ev.Faction),
                        AbilityKind = ev.AbilityKind,
                        Seq = 0
                    });
                }
            }

            _detectorCacheDirty = true;
            RecomputeSupply();
            return true;
        }

        private static SquadOrder SanitizeOrder(SquadOrder src)
        {
            var ord = SquadBattleSnapshot.CloneOrder(src);
            if (!Enum.IsDefined(typeof(SquadOrderType), ord.Type))
                ord.Type = SquadOrderType.None;
            ord.Point = SquadBattleSnapshot.SanitizeVec(ord.Point);
            ord.PatrolOrigin = SquadBattleSnapshot.SanitizeVec(ord.PatrolOrigin);
            if (!Enum.IsDefined(typeof(SquadLaneId), ord.Lane))
                ord.Lane = SquadLaneId.Mid;
            return ord;
        }

        private SquadEntity BuildEntityFromSnapshot(
            SquadEntitySnapshot es,
            Dictionary<int, SquadHeroDef> existingHeroById,
            Dictionary<string, SquadHeroDef> existingHeroByKey)
        {
            SquadUnitDef unitDef = null;
            SquadBuildingDef buildingDef = null;
            SquadHeroDef heroDef = null;

            if (es.Kind == SquadEntityKind.Hero)
            {
                heroDef = ResolveHeroDefForSnapshot(es, existingHeroById, existingHeroByKey);
                if (heroDef == null || heroDef.Body == null) return null;
                unitDef = heroDef.Body;
            }
            else if (es.Kind == SquadEntityKind.Unit)
            {
                unitDef = SquadCatalog.Unit(es.DefId);
                if (unitDef == null) return null;
            }
            else if (es.Kind == SquadEntityKind.Building)
            {
                buildingDef = SquadCatalog.Building(es.DefId);
                if (buildingDef == null) return null;
            }

            var faction = es.Faction;
            float maxHp = SquadBattleSnapshot.SanitizeNonNeg(es.MaxHp, 1f);
            float maxMana = SquadBattleSnapshot.SanitizeNonNeg(es.MaxMana);
            var e = new SquadEntity
            {
                Id = es.Id,
                Kind = es.Kind,
                Faction = faction,
                DefId = es.DefId,
                NamePt = es.NamePt,
                Unit = unitDef,
                Building = buildingDef,
                Hero = heroDef,

                Pos = SquadBattleSnapshot.SanitizeVec(es.Pos),
                Velocity = SquadBattleSnapshot.SanitizeVec(es.Velocity),
                FacingDeg = SquadBattleSnapshot.SanitizeFloat(es.FacingDeg, 0f, -3600f, 3600f),
                Radius = SquadBattleSnapshot.SanitizeFloat(es.Radius, 0.55f, 0.05f, 30f),
                Hp = SquadBattleSnapshot.SanitizeFloat(es.Hp, maxHp, 0f, Math.Max(0f, maxHp)),
                MaxHp = maxHp,
                Mana = SquadBattleSnapshot.SanitizeFloat(es.Mana, 0f, 0f, Math.Max(0f, maxMana)),
                MaxMana = maxMana,

                ResourceType = es.ResourceType,
                ResourceAmount = Math.Max(0, es.ResourceAmount),
                ResourceMax = Math.Max(0, es.ResourceMax),

                Order = SanitizeOrder(es.Order),
                PathIndex = Math.Max(0, es.PathIndex),
                PathGoal = SquadBattleSnapshot.SanitizeVec(es.PathGoal),
                RepathTimer = SquadBattleSnapshot.SanitizeNonNeg(es.RepathTimer),
                StuckTimer = SquadBattleSnapshot.SanitizeNonNeg(es.StuckTimer),
                BuildStuckTimer = SquadBattleSnapshot.SanitizeNonNeg(es.BuildStuckTimer),
                TargetId = es.TargetId,
                AttackTimer = SquadBattleSnapshot.SanitizeNonNeg(es.AttackTimer),
                AttackAnimTimer = SquadBattleSnapshot.SanitizeNonNeg(es.AttackAnimTimer),

                AssignedLane = Enum.IsDefined(typeof(SquadLaneId), es.AssignedLane) ? es.AssignedLane : SquadLaneId.Mid,
                LaneWaypointIndex = Math.Max(0, es.LaneWaypointIndex),
                IsWaveUnit = es.IsWaveUnit,

                GatherNodeId = es.GatherNodeId,
                LastGatherNodeId = es.LastGatherNodeId,
                LastGatherResourceId = es.LastGatherResourceId,
                LastGatherPos = SquadBattleSnapshot.SanitizeVec(es.LastGatherPos),
                LastGatherType = es.LastGatherType,
                HasLastGatherPos = es.HasLastGatherPos,
                Carry = Math.Max(0, es.Carry),
                CarryType = es.CarryType,
                GatherTimer = SquadBattleSnapshot.SanitizeNonNeg(es.GatherTimer),

                UnderConstruction = es.UnderConstruction,
                IsPrimaryCitadel = es.IsPrimaryCitadel,
                BuildProgress = SquadBattleSnapshot.SanitizeUnit01(es.BuildProgress, 1f),
                StructureLevel = Math.Max(1, Math.Min(SquadStructureUpgradeRules.MaxLevel, es.StructureLevel)),
                Upgrading = es.Upgrading,
                UpgradeTargetLevel = Math.Max(0, Math.Min(SquadStructureUpgradeRules.MaxLevel, es.UpgradeTargetLevel)),
                UpgradeProgress = SquadBattleSnapshot.SanitizeUnit01(es.UpgradeProgress),
                UpgradeRemainingSeconds = SquadBattleSnapshot.SanitizeNonNeg(es.UpgradeRemainingSeconds),
                UpgradeTotalSeconds = SquadBattleSnapshot.SanitizeNonNeg(es.UpgradeTotalSeconds),
                HasRally = es.HasRally,
                RallyPoint = SquadBattleSnapshot.SanitizeVec(es.RallyPoint),
                RallyTargetId = es.RallyTargetId,

                Level = Math.Max(1, es.Level),
                Xp = Math.Max(0, es.Xp),
                UnitSkillCheckTimer = SquadBattleSnapshot.SanitizeNonNeg(es.UnitSkillCheckTimer),
                HeroDead = es.HeroDead,
                ReviveTimer = SquadBattleSnapshot.SanitizeNonNeg(es.ReviveTimer),

                StunTimer = SquadBattleSnapshot.SanitizeNonNeg(es.StunTimer),
                RallyBuffTimer = SquadBattleSnapshot.SanitizeNonNeg(es.RallyBuffTimer),
                HealTimer = SquadBattleSnapshot.SanitizeNonNeg(es.HealTimer),
                SlowTimer = SquadBattleSnapshot.SanitizeNonNeg(es.SlowTimer),
                SlowFactor = SquadBattleSnapshot.SanitizeFloat(es.SlowFactor, 0f, 0f, 0.80f),
                AttackSlowTimer = SquadBattleSnapshot.SanitizeNonNeg(es.AttackSlowTimer),
                AttackSlowFactor = SquadBattleSnapshot.SanitizeFloat(es.AttackSlowFactor, 0f, 0f, 0.75f),
                PoisonTimer = SquadBattleSnapshot.SanitizeNonNeg(es.PoisonTimer),
                PoisonDps = SquadBattleSnapshot.SanitizeNonNeg(es.PoisonDps),
                PoisonSourceId = es.PoisonSourceId,
                ArmorShredTimer = SquadBattleSnapshot.SanitizeNonNeg(es.ArmorShredTimer),
                ArmorShredAmount = SquadBattleSnapshot.SanitizeNonNeg(es.ArmorShredAmount),
                SilenceTimer = SquadBattleSnapshot.SanitizeNonNeg(es.SilenceTimer),
                ShieldHp = SquadBattleSnapshot.SanitizeNonNeg(es.ShieldHp),
                ShieldTimer = SquadBattleSnapshot.SanitizeNonNeg(es.ShieldTimer),
                TauntTimer = SquadBattleSnapshot.SanitizeNonNeg(es.TauntTimer),
                TauntTargetId = es.TauntTargetId,
                EnsnareTimer = SquadBattleSnapshot.SanitizeNonNeg(es.EnsnareTimer),
                GravityPulledTimer = SquadBattleSnapshot.SanitizeNonNeg(es.GravityPulledTimer),
                RevealedTimer = SquadBattleSnapshot.SanitizeNonNeg(es.RevealedTimer),
                CloakDelayTimer = SquadBattleSnapshot.SanitizeNonNeg(es.CloakDelayTimer),
                SiegeModeActive = es.SiegeModeActive,
                IsDefendingStance = es.IsDefendingStance,
                ManualMoveGraceTimer = SquadBattleSnapshot.SanitizeNonNeg(es.ManualMoveGraceTimer),
                StimpackTimer = SquadBattleSnapshot.SanitizeNonNeg(es.StimpackTimer),
                IsSummoned = es.IsSummoned,
                SummonLifeTimer = SquadBattleSnapshot.SanitizeNonNeg(es.SummonLifeTimer),
                CreepLastSwitchTimer = SquadBattleSnapshot.SanitizeNonNeg(es.CreepLastSwitchTimer),
                AutocastTickCooldown = SquadBattleSnapshot.SanitizeNonNeg(es.AutocastTickCooldown),
                LastDamagedAt = SquadBattleSnapshot.SanitizeFloat(es.LastDamagedAt, -999f, -999f, 1e7f),
                LastAttackerId = es.LastAttackerId,

                CampId = es.CampId,
                HomePos = SquadBattleSnapshot.SanitizeVec(es.HomePos),
                Leashing = es.Leashing
            };

            if (e.IsBuilding)
                e.StructureLevelResolver = branch => Player(faction).GetStructureLevel(branch);

            if (es.Queue != null)
            {
                for (int k = 0; k < es.Queue.Count; k++)
                    e.Queue.Add(SanitizeOrder(es.Queue[k]));
            }
            if (es.Path != null)
            {
                for (int k = 0; k < es.Path.Count; k++)
                    if (SquadBattleSnapshot.IsFinite(es.Path[k])) e.Path.Add(es.Path[k]);
            }
            if (es.Production != null)
            {
                for (int k = 0; k < es.Production.Count; k++)
                {
                    var p = es.Production[k];
                    if (p == null) continue;
                    e.Production.Add(new SquadProductionItem
                    {
                        Id = p.Id,
                        IsUpgrade = p.IsUpgrade,
                        Total = SquadBattleSnapshot.SanitizeNonNeg(p.Total),
                        Remaining = SquadBattleSnapshot.SanitizeNonNeg(p.Remaining),
                        CostMinerals = Math.Max(0, p.CostMinerals),
                        CostMetals = Math.Max(0, p.CostMetals)
                    });
                }
            }
            for (int k = 0; k < 4; k++)
            {
                float cd = (es.AbilityCooldowns != null && k < es.AbilityCooldowns.Length) ? es.AbilityCooldowns[k] : 0f;
                e.AbilityCooldowns[k] = SquadBattleSnapshot.SanitizeNonNeg(cd);
                e.AbilityAutocast[k] = (es.AbilityAutocast != null && k < es.AbilityAutocast.Length) ? es.AbilityAutocast[k] : true;
            }
            return e;
        }

        private SquadHeroDef ResolveHeroDefForSnapshot(
            SquadEntitySnapshot es,
            Dictionary<int, SquadHeroDef> existingHeroById,
            Dictionary<string, SquadHeroDef> existingHeroByKey)
        {
            var fromSnap = SquadBattleSnapshot.ImportHeroDef(es.HeroDef);
            if (fromSnap != null) return fromSnap;

            string heroId = !string.IsNullOrEmpty(es.HeroId) ? es.HeroId : null;
            if (string.IsNullOrEmpty(heroId) && !string.IsNullOrEmpty(es.DefId) && es.DefId.StartsWith("hero_", StringComparison.Ordinal))
                heroId = es.DefId.Substring(5);

            if (existingHeroById.TryGetValue(es.Id, out var byId)
                && byId.Faction == es.Faction
                && (string.IsNullOrEmpty(heroId) || string.Equals(byId.HeroId, heroId, StringComparison.Ordinal)))
                return byId;

            if (!string.IsNullOrEmpty(heroId))
            {
                string key = ((int)es.Faction) + ":" + heroId;
                if (existingHeroByKey.TryGetValue(key, out var byKey)) return byKey;

                for (int i = 0; i < DefendingGenerals.Count; i++)
                {
                    var g = DefendingGenerals[i];
                    if (g == null || g.HeroDef == null) continue;
                    if (string.Equals(g.GeneralId, heroId, StringComparison.Ordinal)
                        || string.Equals(g.HeroDef.HeroId, heroId, StringComparison.Ordinal))
                        return g.HeroDef;
                }

                var gen = SquadConquestCatalog.GetArchonGeneral(heroId);
                if (gen != null && gen.HeroDef != null) return gen.HeroDef;

                if (string.Equals(heroId, "cavaleiro_vazio", StringComparison.OrdinalIgnoreCase))
                    return SquadHeroFactory.BuildVoidChampion();

                var fromParty = SquadHeroFactory.BuildFromParty(heroId, es.Faction, es.NamePt, null, es.ModelPath);
                if (fromParty != null) return fromParty;
            }

            if (es.Faction == SquadFaction.Void)
                return SquadHeroFactory.BuildVoidChampion();

            return SquadHeroFactory.BuildFromParty(SquadHeroFactory.DefaultPartyIds[0], es.Faction, es.NamePt, null, es.ModelPath);
        }

        private static void CopyInt3(int[] src, int[] dst)
        {
            if (dst == null) return;
            Array.Clear(dst, 0, dst.Length);
            if (src == null) return;
            int n = Math.Min(src.Length, dst.Length);
            for (int i = 0; i < n; i++) dst[i] = src[i];
        }

        private static void CopyFloat3(float[] src, float[] dst)
        {
            if (dst == null) return;
            Array.Clear(dst, 0, dst.Length);
            if (src == null) return;
            int n = Math.Min(src.Length, dst.Length);
            for (int i = 0; i < n; i++) dst[i] = src[i];
        }

        private void RestoreActiveTheaterFromSnapshot(SquadBattleSnapshot snap)
        {
            if (snap == null) return;
            bool hasTheaterData = snap.HasActiveTheater || !string.IsNullOrEmpty(snap.ActiveTheaterId);
            if (!hasTheaterData)
            {
                if (snap.ActiveTheaterCaptured)
                    ActiveTheater = null;
                return;
            }

            PlanetBiome biome = Enum.IsDefined(typeof(PlanetBiome), snap.ActiveTheaterBiome)
                ? snap.ActiveTheaterBiome
                : PlanetBiome.Temperate;
            PlanetRarity rarity = Enum.IsDefined(typeof(PlanetRarity), snap.ActiveTheaterRarity)
                ? snap.ActiveTheaterRarity
                : PlanetRarity.Common;
            int danger = Math.Max(1, snap.ActiveTheaterDangerLevel > 0 ? snap.ActiveTheaterDangerLevel : 1);
            string displayName = !string.IsNullOrEmpty(snap.ActiveTheaterNamePt) ? snap.ActiveTheaterNamePt : null;
            SquadTheaterLayoutKind layout = Enum.IsDefined(typeof(SquadTheaterLayoutKind), snap.ActiveTheaterLayoutKind)
                ? snap.ActiveTheaterLayoutKind
                : SquadPlanetTheaterCatalog.GetLayoutForBiome(biome, danger, rarity);

            var resolved = SquadPlanetTheaterCatalog.GetForPlanetId(
                snap.ActiveTheaterId,
                biome,
                danger,
                rarity,
                displayName);

            bool differs = resolved == null
                || resolved.DangerLevel != danger
                || resolved.Rarity != rarity
                || resolved.Biome != biome
                || resolved.LayoutKind != layout
                || (displayName != null && !string.Equals(resolved.PlanetNamePt, displayName, StringComparison.Ordinal))
                || (!string.IsNullOrEmpty(snap.ActiveTheaterId) && !string.Equals(resolved.PlanetId, snap.ActiveTheaterId, StringComparison.OrdinalIgnoreCase));

            if (!differs)
            {
                ActiveTheater = resolved;
                return;
            }

            ActiveTheater = new SquadPlanetTheaterSpec
            {
                PlanetId = !string.IsNullOrEmpty(snap.ActiveTheaterId) ? snap.ActiveTheaterId : (resolved?.PlanetId ?? ""),
                PlanetNamePt = displayName ?? (resolved?.PlanetNamePt ?? ""),
                LayoutKind = layout,
                Biome = biome,
                DangerLevel = danger,
                Rarity = rarity,
                HazardKind = resolved != null ? resolved.HazardKind : SquadBiomeHazardKind.None,
                HazardIntervalSeconds = resolved != null ? resolved.HazardIntervalSeconds : 22f,
                HazardRadius = resolved != null ? resolved.HazardRadius : 8.5f,
                HazardDamage = resolved != null ? resolved.HazardDamage : 75,
                Palette = resolved != null ? resolved.Palette : SquadPlanetTheaterCatalog.GetPaletteForLayout(layout),
                CreepPool = resolved?.CreepPool != null ? (string[])resolved.CreepPool.Clone() : Array.Empty<string>(),
                BossCreepId = resolved != null ? resolved.BossCreepId : "creep_dragao",
                StartMinerals = resolved != null ? resolved.StartMinerals : 650,
                StartMetals = resolved != null ? resolved.StartMetals : 320,
                StartOrganic = resolved != null ? resolved.StartOrganic : 120,
                ArchonAiMultiplier = resolved != null ? resolved.ArchonAiMultiplier : 1.0f,
                DefendingGeneralIds = resolved?.DefendingGeneralIds != null ? (string[])resolved.DefendingGeneralIds.Clone() : Array.Empty<string>(),
                WidthTiles = resolved != null ? resolved.WidthTiles : Grid.Width,
                HeightTiles = resolved != null ? resolved.HeightTiles : Grid.Height,
                RelayNamesPt = resolved?.RelayNamesPt != null ? (string[])resolved.RelayNamesPt.Clone() : new[] { "Relé Tático Alfa", "Relé Tático Beta" },
                DescriptionPt = resolved != null ? resolved.DescriptionPt : "",
                DescriptionEn = resolved != null ? resolved.DescriptionEn : "",
                SupportsRts = resolved == null || resolved.SupportsRts
            };
        }

        private static void CopyBool3(bool[] src, bool[] dst)
        {
            if (dst == null) return;
            Array.Clear(dst, 0, dst.Length);
            if (src == null) return;
            int n = Math.Min(src.Length, dst.Length);
            for (int i = 0; i < n; i++) dst[i] = src[i];
        }
    }
}
