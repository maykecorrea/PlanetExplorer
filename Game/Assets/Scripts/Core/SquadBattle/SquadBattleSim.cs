using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Simulação determinística do modo Batalha de Esquadrão (WC3 + StarCraft): economia, produção, pesquisa,
    /// ordens, movimento com A*, combate com tabela de armaduras, campeões com níveis/habilidades, criaturas neutras,
    /// névoa de guerra e condições de vitória. Puro C# (sem UnityEngine) e testável em EditMode.
    /// </summary>
    public sealed partial class SquadBattleSim
    {
        public const float FixedStep = 0.05f;
        public const int MaxProductionQueue = 5;
        public const float GatherSeconds = 1.6f;
        public const int BaseCarryMinerals = 8;
        public const int BaseCarryMetals = 4;
        public const float CreepAggroRadius = 7.5f;
        public const float CreepLeashRadius = 15f;
        public const float OrbitalStrikeBaseCooldownSeconds = 60f;
        public const float OrbitalStrikeTelegraphSeconds = 1.8f;
        public const float OrbitalStrikeRadius = 11f;
        public const int OrbitalStrikeDamage = 480;
        public const float RelaySinglePassiveBonus = 0.25f;
        public const float RelayDualOrbitalCooldownFactor = 0.70f;
        public const float RelayCaptureRatePerSecond = 0.22f;
        public const int MaxUnderAttackAlerts = 8;
        public const int MaxOrderQueue = 16;
        public const float SiegeToggleMinCooldownSeconds = 2.0f;
        public const float SiegeDeploySeconds = 2.0f;
        public const float FountainOutOfCombatSeconds = 3.0f;
        public const float DefaultConquestOrbitalInitialCooldown = 30f;
        public const int DefaultConquestOrbitalCostMinerals = 150;
        public const int DefaultConquestOrbitalCostMetals = 75;

        public readonly SquadGrid Grid;
        public readonly SquadFog Fog;
        public readonly List<SquadEntity> Entities = new List<SquadEntity>();
        public readonly List<SquadCreepCamp> Camps = new List<SquadCreepCamp>();
        public readonly List<SquadEvent> Events = new List<SquadEvent>();
        public readonly List<SquadTacticalEvent> TacticalEvents = new List<SquadTacticalEvent>();
        public readonly List<(Vec2 Pos, float Time, string Text)> UnderAttackAlerts = new List<(Vec2 Pos, float Time, string Text)>();
        public readonly List<SquadControlRelay> Relays = new List<SquadControlRelay>();
        public readonly List<SquadPendingOrbitalStrike> PendingOrbitalStrikes = new List<SquadPendingOrbitalStrike>();
        public readonly float[] OrbitalStrikeCooldowns = new float[3];
        public int OrbitalStrikeCostMinerals;
        public int OrbitalStrikeCostMetals;
        public bool OrbitalStrikeRequiresVisible;
        internal bool _conquestOrbitalInitialized;
        public readonly int[] TroopsTrained = new int[3];
        public readonly int[] CreepsKilled = new int[3];
        public readonly int[] GeneralsDefeated = new int[3];
        public readonly int[] RelaysCapturedCount = new int[3];
        internal readonly HashSet<string> _defeatedUniqueGeneralIds = new HashSet<string>(StringComparer.Ordinal);
        internal readonly float[] _relayMineralsAccum = new float[3];
        internal readonly float[] _relayMetalsAccum = new float[3];
        internal readonly Dictionary<int, float> _repairMinAccumByEntity = new Dictionary<int, float>();
        internal readonly Dictionary<int, float> _repairMetAccumByEntity = new Dictionary<int, float>();
        public int InitialBonusSupplyExpedition;

        public readonly SquadPlayerState[] Players = new SquadPlayerState[3];
        internal readonly Dictionary<int, SquadEntity> _byId = new Dictionary<int, SquadEntity>();
        internal readonly Dictionary<int, SquadLastKnownBuilding>[] _lastKnownBuildings =
        {
            new Dictionary<int, SquadLastKnownBuilding>(),
            new Dictionary<int, SquadLastKnownBuilding>(),
            new Dictionary<int, SquadLastKnownBuilding>(),
        };
        private readonly List<SquadEntity>[] _detectorCache =
        {
            new List<SquadEntity>(),
            new List<SquadEntity>(),
            new List<SquadEntity>(),
        };
        internal bool _detectorCacheDirty = true;
        internal bool _fogInitialized;
        internal Random _rng;
        internal int _rngSeed;
        internal int _rngStepCount;
        internal int _nextId = 1;
        internal float _fogTimer;
        internal float _fogElapsed;
        internal float _victoryTimer;
        internal float _supplyTimer;
        internal readonly List<(float x, float z, float radius, float timer, SquadFaction viewer)> _revealZones = new List<(float x, float z, float radius, float timer, SquadFaction viewer)>();
        internal readonly float[] _lastUnderAttackAlert = { -99f, -99f, -99f };
        internal readonly bool[] _everHadBuilding = new bool[3];
        internal readonly bool[] _everHadPrimaryCitadel = new bool[3];
        internal readonly bool[] _everCompletedPrimaryCitadel = new bool[3];
        internal long _nextEventSeq;
        internal long _nextTacticalEventSeq;
        internal readonly Dictionary<int, float> _poisonAccum = new Dictionary<int, float>();
        internal readonly Dictionary<int, float> _siegeDeployTimer = new Dictionary<int, float>();
        internal readonly Dictionary<int, Vec2> _buildProgressAnchor = new Dictionary<int, Vec2>();
        internal readonly Dictionary<int, float> _buildProgressTime = new Dictionary<int, float>();

        public float Time { get; private set; }
        public bool IsOver { get; private set; }
        public bool IsSurrender { get; private set; }
        public bool IsDraw { get; private set; }
        public bool Paused;
        public SquadFaction Winner { get; private set; } = SquadFaction.Neutral;
        public SquadFaction HumanFaction = SquadFaction.Expedition;
        public bool FogEnabled = true;
        public bool UpkeepEnabled = false;
        public bool IsPlanetaryConquestMode;
        public string TargetPlanetId = "";
        public string TargetPlanetName = "";
        public SquadMapLayout ActiveMap;
        public SquadPlanetTheaterSpec ActiveTheater;
        public readonly List<SquadArchonGeneralDef> DefendingGenerals = new List<SquadArchonGeneralDef>();

        // Perigo ambiental de bioma
        public SquadBiomeHazardKind ActiveHazardKind = SquadBiomeHazardKind.None;
        public float ActiveHazardIntervalSeconds = 22f;
        public float ActiveHazardRadius = 8.5f;
        public int ActiveHazardDamage = 75;
        public float BiomeHazardTimer = 14f;
        public bool BiomeHazardTelegraphActive;
        public Vec2 BiomeHazardTelegraphPos;
        public float BiomeHazardTelegraphRemaining;
        public float BiomeHazardTelegraphTotal = 2.0f;

        public SquadBattleSim(int widthTiles, int heightTiles, int seed = 1337)
        {
            Grid = new SquadGrid(widthTiles, heightTiles);
            Fog = new SquadFog(Grid.Width, Grid.Height);
            SetRngSeed(seed);
            for (int i = 0; i < 3; i++) Players[i] = new SquadPlayerState { Faction = (SquadFaction)i };
        }

        internal void SetRngSeed(int seed)
        {
            _rngSeed = seed;
            _rngStepCount = 0;
            _rng = new Random(seed);
        }

        internal void RestoreRngState(int seed, int stepCount)
        {
            SetRngSeed(seed);
            int clamped = Math.Max(0, Math.Min(stepCount, 10_000_000));
            for (int i = 0; i < clamped; i++) _rng.NextDouble();
            _rngStepCount = clamped;
        }

        internal double NextRngDouble()
        {
            _rngStepCount++;
            return _rng.NextDouble();
        }

        internal int NextRngRange(int minInclusive, int maxExclusive)
        {
            _rngStepCount++;
            return _rng.Next(minInclusive, maxExclusive);
        }

        internal void SetMatchOutcome(bool isOver, SquadFaction winner, bool isDraw, bool isSurrender)
        {
            IsOver = isOver;
            Winner = winner;
            IsDraw = isDraw;
            IsSurrender = isSurrender;
        }

        internal void RestoreSimClock(float time)
        {
            Time = float.IsNaN(time) || float.IsInfinity(time) ? 0f : Math.Max(0f, time);
        }

        public SquadPlayerState Player(SquadFaction f)
        {
            int idx = (int)f;
            return idx >= 0 && idx < Players.Length ? Players[idx] : Players[0];
        }
        public SquadEntity Get(int id) => id != 0 && _byId.TryGetValue(id, out var e) ? e : null;
        public SquadEntity GetAlive(int id) { var e = Get(id); return e != null && e.Alive ? e : null; }

        public static bool AreEnemies(SquadFaction a, SquadFaction b) => a != b;

        public SquadCommandResult CanUpgradeStructure(SquadFaction f, SquadStructureBranch branch)
            => SquadStructureUpgradeRules.CanUpgrade(this, f, branch);

        public SquadCommandResult TryUpgradeStructure(SquadFaction f, SquadStructureBranch branch)
            => TryUpgradeStructureCore(f, branch, emitAlert: true);

        internal SquadCommandResult TryUpgradeStructureCore(SquadFaction f, SquadStructureBranch branch, bool emitAlert)
        {
            if (IsOver) return SquadCommandResult.Invalid;
            if (f == SquadFaction.Neutral || !Enum.IsDefined(typeof(SquadFaction), f)) return SquadCommandResult.Invalid;
            if (branch == SquadStructureBranch.None || !Enum.IsDefined(typeof(SquadStructureBranch), branch)) return SquadCommandResult.Invalid;
            var r = SquadStructureUpgradeTimerRules.TryStartUpgrade(this, f, branch, out _);
            if (r != SquadCommandResult.Ok && emitAlert)
            {
                string msg = r == SquadCommandResult.NotReady
                    ? ConquestLocalization.T(
                        "pc.err.upgrade_in_progress",
                        "Esta estrutura já está em evolução.",
                        "Already upgrading this structure.")
                    : SquadCommandResultText.Pt(r);
                Alert(f, msg);
            }
            return r;
        }

        public SquadCommandResult TryCancelStructureUpgrade(SquadFaction f, SquadStructureBranch branch)
            => TryCancelStructureUpgrade(f, branch, out _, out _);

        public SquadCommandResult TryCancelStructureUpgrade(SquadFaction f, SquadStructureBranch branch, out int crystalsRefund, out int metalsRefund)
        {
            crystalsRefund = 0;
            metalsRefund = 0;
            if (IsOver || f == SquadFaction.Neutral || !Enum.IsDefined(typeof(SquadFaction), f)
                || branch == SquadStructureBranch.None || !Enum.IsDefined(typeof(SquadStructureBranch), branch))
                return SquadCommandResult.Invalid;
            var p = Player(f);
            if (p == null || p.Defeated) return SquadCommandResult.Invalid;
            int canceledTargetLevel = p.ActiveStructureUpgrades.TryGetValue(branch, out var activeOrder) && activeOrder != null
                ? activeOrder.TargetLevel
                : 0;
            if (!SquadStructureUpgradeTimerRules.TryCancelUpgrade(p, Entities, branch, out crystalsRefund, out metalsRefund, out int anchorId, out Vec2 anchorPos))
                return SquadCommandResult.Invalid;

            Emit(new SquadEvent
            {
                Type = SquadEventType.StructureUpgradeCanceled,
                SourceId = anchorId,
                Point = anchorPos,
                Faction = f,
                Amount = canceledTargetLevel,
                Text = $"{SquadStructureUpgradeRules.BranchNamePt(branch, f)} Nv.{canceledTargetLevel}"
            });
            return SquadCommandResult.Ok;
        }

        public SquadStructureUpgradeOrder GetStructureUpgradeOrder(SquadFaction f, SquadStructureBranch branch)
        {
            if (f == SquadFaction.Neutral || branch == SquadStructureBranch.None) return null;
            var p = Player(f);
            if (p == null) return null;
            return p.ActiveStructureUpgrades.TryGetValue(branch, out var order) ? order : null;
        }

        public float GetStructureUpgradeDurationSeconds(SquadStructureBranch branch, int nextLevel)
            => SquadStructureUpgradeTimerRules.GetUpgradeDurationSeconds(branch, nextLevel);

        // ── Criação de entidades ─────────────────────────────────────────

        public SquadEntity SpawnUnit(string unitId, SquadFaction faction, Vec2 pos)
        {
            var def = SquadCatalog.Unit(unitId);
            if (def == null) return null;
            return SpawnUnitDef(def, faction, pos, SquadEntityKind.Unit, null);
        }

        public SquadEntity SpawnHero(SquadHeroDef hero, Vec2 pos)
        {
            if (hero == null || hero.Body == null) return null;
            var e = SpawnUnitDef(hero.Body, hero.Faction, pos, SquadEntityKind.Hero, hero);
            e.Level = 1;
            RefreshHeroStats(e, true);
            return e;
        }

        private SquadEntity SpawnUnitDef(SquadUnitDef def, SquadFaction faction, Vec2 pos, SquadEntityKind kind, SquadHeroDef hero)
        {
            var p = (def.IsFlying || def.ResolveAltitudeLayer() != SquadAltitudeLayer.Ground) ? ClampToWorld(pos) : Grid.NearestWalkable(pos);
            var e = new SquadEntity
            {
                Id = _nextId++, Kind = kind, Faction = faction, DefId = def.Id, NamePt = def.NamePt, Unit = def, Hero = hero,
                Pos = p, Radius = def.Radius, MaxHp = def.MaxHp, Hp = def.MaxHp, MaxMana = def.MaxMana, Mana = def.MaxMana,
                HomePos = p, FacingDeg = faction == SquadFaction.Void ? 225f : 45f,
            };
            if (def.UnitAbilities != null)
            {
                int acCount = Math.Min(e.AbilityAutocast.Length, def.UnitAbilities.Length);
                for (int i = 0; i < acCount; i++)
                    if (def.UnitAbilities[i] != null) e.AbilityAutocast[i] = def.UnitAbilities[i].AutocastEnabled;
            }
            Add(e);
            return e;
        }

        private Vec2 ClampToWorld(Vec2 p)
        {
            float pad = SquadGrid.TileSize * 1.5f;
            return new Vec2(
                Math.Max(pad, Math.Min(Grid.WorldWidth - pad, p.X)),
                Math.Max(pad, Math.Min(Grid.WorldHeight - pad, p.Z)));
        }

        public SquadEntity PlaceBuilding(string buildingId, SquadFaction faction, Vec2 center, bool complete)
        {
            var def = SquadCatalog.Building(buildingId);
            if (def == null) return null;
            var c = Grid.SnapBuildingCenter(center, def.FootprintTiles);
            int curLv = Player(faction).GetStructureLevel(def.StructureBranch);
            float scaledMaxHp = (float)Math.Round(def.MaxHp * SquadStructureUpgradeRules.BuildingHpMultiplier(curLv));
            bool isPrimary = false;
            if (def.IsMain && !_everHadPrimaryCitadel[(int)faction])
            {
                isPrimary = true;
                _everHadPrimaryCitadel[(int)faction] = true;
                if (complete) _everCompletedPrimaryCitadel[(int)faction] = true;
            }
            var e = new SquadEntity
            {
                Id = _nextId++, Kind = SquadEntityKind.Building, Faction = faction, DefId = def.Id, NamePt = def.NamePt, Building = def,
                Pos = c, Radius = def.FootprintTiles * SquadGrid.TileSize * 0.5f, MaxHp = scaledMaxHp, StructureLevel = curLv,
                Hp = complete ? scaledMaxHp : Math.Max(1f, scaledMaxHp * 0.1f), UnderConstruction = !complete, BuildProgress = complete ? 1f : 0f,
                IsPrimaryCitadel = isPrimary,
                StructureLevelResolver = branch => Player(faction).GetStructureLevel(branch),
            };
            SquadStructureUpgradeTimerRules.SyncEntityUpgradeVisualState(Player(faction), e);
            Grid.Occupy(c, def.FootprintTiles, e.Id);
            Add(e);
            _everHadBuilding[(int)faction] = true;
            PushUnitsOutOf(e);
            Emit(new SquadEvent { Type = SquadEventType.BuildingPlaced, SourceId = e.Id, Point = c, Faction = faction });
            RecomputeSupply();
            if (faction == HumanFaction && TerraNovaTutorial != null && complete
                && ((def.IsMain || def.Id == SquadCatalog.BarracksOf(faction))
                    || (IsTerraNovaMode && isPrimary && Time > 0f)))
                TerraNovaTutorial.NotifyBaseEstablished();
            return e;
        }

        public SquadEntity SpawnResource(PlanetResourceType type, Vec2 pos, int amount)
        {
            var c = Grid.SnapBuildingCenter(pos, 1);
            var e = new SquadEntity
            {
                Id = _nextId++, Kind = SquadEntityKind.Resource, Faction = SquadFaction.Neutral,
                DefId = type == PlanetResourceType.Metals ? SquadCatalog.ResMetal : type == PlanetResourceType.OrganicMatter ? SquadCatalog.ResOrganic : SquadCatalog.ResCrystal,
                NamePt = type == PlanetResourceType.Metals ? "Veio de Metal" : type == PlanetResourceType.OrganicMatter ? "Nódulo de Matéria Orgânica" : "Campo de Cristal",
                ResourceType = type, ResourceAmount = amount, ResourceMax = amount, Pos = c, Radius = 0.9f, MaxHp = 1, Hp = 1,
            };
            Grid.Occupy(c, 1, e.Id);
            Add(e);
            return e;
        }

        public SquadCreepCamp AddCreepCamp(string name, Vec2 center, params string[] creepIds)
        {
            var camp = new SquadCreepCamp { Id = Camps.Count + 1, NamePt = name, Center = center };
            for (int i = 0; i < creepIds.Length; i++)
            {
                float ang = (float)(i * Math.PI * 2 / Math.Max(1, creepIds.Length));
                var off = creepIds.Length == 1 ? Vec2.Zero : new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * 2.2f;
                var u = SpawnUnit(creepIds[i], SquadFaction.Neutral, center + off);
                if (u == null) continue;
                u.CampId = camp.Id;
                u.FacingDeg = (float)(NextRngDouble() * 360.0);
                camp.Members.Add(u.Id);
                camp.Level = Math.Max(camp.Level, u.Unit.Level);
            }
            Camps.Add(camp);
            return camp;
        }

        private void Add(SquadEntity e)
        {
            Entities.Add(e);
            _byId[e.Id] = e;
            _detectorCacheDirty = true;
            Emit(new SquadEvent { Type = SquadEventType.Spawned, SourceId = e.Id, Point = e.Pos, Faction = e.Faction });
        }

        private static bool IsPriorityEvent(SquadEventType type)
        {
            switch (type)
            {
                case SquadEventType.Victory:
                case SquadEventType.Defeat:
                case SquadEventType.Draw:
                case SquadEventType.StructureUpgraded:
                case SquadEventType.StructureUpgradeStarted:
                case SquadEventType.StructureUpgradeCanceled:
                case SquadEventType.BuildingComplete:
                case SquadEventType.HeroRevived:
                    return true;
                default:
                    return false;
            }
        }

        public void Emit(SquadEvent ev)
        {
            ev.Seq = ++_nextEventSeq;
            if (Events.Count < 4000)
            {
                Events.Add(ev);
                return;
            }
            if (!IsPriorityEvent(ev.Type)) return;
            int evictIdx = -1;
            for (int i = 0; i < Events.Count; i++)
            {
                if (!IsPriorityEvent(Events[i].Type))
                {
                    evictIdx = i;
                    break;
                }
            }
            if (evictIdx >= 0) Events.RemoveAt(evictIdx);
            else Events.RemoveAt(0);
            Events.Add(ev);
        }

        private void Alert(SquadFaction f, string text, Vec2 at = default(Vec2))
        {
            Emit(new SquadEvent { Type = SquadEventType.Alert, Faction = f, Text = text, Point = at });
        }

        // ── Estatísticas efetivas ───────────────────────────────────────

        public int EffectiveDamage(SquadEntity e)
        {
            if (e.Building != null)
            {
                if (e.Building.AttackDamage <= 0) return 0;
                int lv = Math.Max(e.StructureLevel, Player(e.Faction).GetStructureLevel(e.Building.StructureBranch));
                return (int)Math.Round(e.Building.AttackDamage * SquadStructureUpgradeRules.TowerDamageMultiplier(lv));
            }
            if (e.Unit == null) return 0;
            int dmg = e.Unit.Damage;
            if (e.IsHero) return (int)Math.Round(dmg * SquadCombatRules.HeroDamageScale(e.Level));
            if (e.Faction == SquadFaction.Neutral || e.IsWorker) return dmg;
            var p = Player(e.Faction);
            dmg += e.Unit.IsRanged ? p.SumEffect(SquadUpgradeEffect.RangedDamage) : p.SumEffect(SquadUpgradeEffect.MeleeDamage);
            SquadStructureBranch sb = BranchToStructure(e.Unit.Branch);
            if (sb != SquadStructureBranch.None)
                dmg = (int)Math.Round(dmg * SquadStructureUpgradeRules.TroopWaveStatScale(p.GetStructureLevel(sb)));
            return dmg;
        }

        public bool IsSiegeDeployed(SquadEntity e)
        {
            if (e == null || !e.SiegeModeActive) return false;
            return !_siegeDeployTimer.TryGetValue(e.Id, out float rem) || rem <= 0f;
        }

        public float EffectiveArmor(SquadEntity e)
        {
            if (e == null) return 0f;
            if (e.Building != null)
            {
                int lv = Math.Max(e.StructureLevel, Player(e.Faction).GetStructureLevel(e.Building.StructureBranch));
                return e.EffectiveArmor + SquadStructureUpgradeRules.BuildingArmorBonus(lv);
            }
            if (e.Unit == null) return 0f;
            float a = e.EffectiveArmor;
            if (!e.IsHero && e.Faction != SquadFaction.Neutral) a += Player(e.Faction).SumEffect(SquadUpgradeEffect.UnitArmor);
            return a;
        }

        public SquadArmorType ArmorTypeOf(SquadEntity e) => e.Building != null ? SquadArmorType.Fortified : e.Unit != null ? e.Unit.ArmorType : SquadArmorType.Medium;
        public float AttackRangeOf(SquadEntity e)
        {
            if (e.Building != null)
            {
                if (e.Building.AttackRange <= 0f) return 0f;
                int lv = Math.Max(e.StructureLevel, Player(e.Faction).GetStructureLevel(e.Building.StructureBranch));
                return e.Building.AttackRange + SquadStructureUpgradeRules.TowerRangeBonus(lv);
            }
            if (e.Unit == null) return 0f;
            float r = e.Unit.AttackRange;
            if (IsSiegeDeployed(e)) r += 2.5f;
            return r;
        }
        public float AttackCooldownOf(SquadEntity e)
        {
            float cd = e.Building != null
                ? e.Building.AttackCooldown * SquadStructureUpgradeRules.TowerCooldownMultiplier(Math.Max(e.StructureLevel, Player(e.Faction).GetStructureLevel(e.Building.StructureBranch)))
                : e.Unit != null ? e.Unit.AttackCooldown : 1f;
            return cd * e.EffectiveAttackCooldownFactor;
        }
        public float MoveSpeedOf(SquadEntity e)
        {
            if (e.Unit == null) return 0f;
            float spd = e.EffectiveMoveSpeed;
            if (spd <= 0f) return 0f;
            if (e.IsWorker && e.Faction != SquadFaction.Neutral)
            {
                var wp = Player(e.Faction);
                spd *= SquadStructureUpgradeRules.HarvesterSpeedMultiplier(wp.GetStructureLevel(SquadStructureBranch.MineRefinery));
                int carryBonus = wp.SumEffect(SquadUpgradeEffect.WorkerCarry);
                if (carryBonus > 0) spd *= 1f + 0.04f * carryBonus; // +8% move speed per upgrade level (AmountPerLevel=2)
            }
            return spd;
        }
        public bool CanAttack(SquadEntity e) => e.Alive && (e.Unit != null
            ? e.Unit.Damage > 0
            : e.Building != null && e.Building.AttackDamage > 0 && !e.UnderConstruction && (!e.Building.IsMain || IsPlanetaryConquestMode));

        private static SquadStructureBranch BranchToStructure(SquadTroopBranch b)
        {
            switch (b)
            {
                case SquadTroopBranch.GroundClass: return SquadStructureBranch.GroundBarracks;
                case SquadTroopBranch.Monster: return SquadStructureBranch.MonsterDen;
                case SquadTroopBranch.AirShip: return SquadStructureBranch.ShipHangar;
                default: return SquadStructureBranch.None;
            }
        }

        public void RefreshHeroStats(SquadEntity e, bool fill)
        {
            if (!e.IsHero || e.Unit == null) return;
            float hp01 = e.MaxHp > 0 ? e.Hp / e.MaxHp : 1f;
            float mp01 = e.MaxMana > 0 ? e.Mana / e.MaxMana : 1f;
            float s = SquadCombatRules.HeroStatScale(e.Level);
            float altarHpMult = e.Faction == SquadFaction.Void
                ? 1f + SquadStructureUpgradeRules.GetGeneralAltarHpBonusPct(Player(SquadFaction.Void).GetStructureLevel(SquadStructureBranch.GeneralAltar))
                : 1f;
            e.MaxHp = (float)Math.Round(e.Unit.MaxHp * s * altarHpMult);
            e.MaxMana = (float)Math.Round(e.Unit.MaxMana * s);
            e.Hp = fill ? e.MaxHp : Math.Max(1f, hp01 * e.MaxHp);
            e.Mana = fill ? e.MaxMana : mp01 * e.MaxMana;
        }

        // ── Visibilidade ────────────────────────────────────────────────

        private void RebuildDetectorCache()
        {
            _detectorCache[0].Clear();
            _detectorCache[1].Clear();
            _detectorCache[2].Clear();
            for (int i = 0; i < Entities.Count; i++)
            {
                var d = Entities[i];
                if (!d.Alive || d.Faction == SquadFaction.Neutral) continue;
                if (d.Building != null && d.UnderConstruction) continue;
                bool isBuildingDetector = d.Building != null && d.Building.IsDetector && d.Building.DetectionRadius > 0f;
                bool isUnitDetector = d.Unit != null && d.Unit.IsDetector;
                bool hasDetectorTag = (d.Tags & SquadUnitTags.Detector) != 0;
                if (!isUnitDetector && !isBuildingDetector && !hasDetectorTag) continue;
                _detectorCache[(int)d.Faction].Add(d);
            }
            _detectorCacheDirty = false;
        }

        private bool _inTick;

        public bool IsDetectedBy(SquadFaction viewer, SquadEntity target)
        {
            if (target == null || !target.Alive) return false;
            if (target.RevealedTimer > 0f) return true;
            int vIdx = (int)viewer;
            if ((uint)vIdx >= (uint)_detectorCache.Length) return false;
            if (!_inTick || _detectorCacheDirty) RebuildDetectorCache();
            var list = _detectorCache[vIdx];
            for (int i = 0; i < list.Count; i++)
            {
                var d = list[i];
                if (!d.Alive || d.Faction != viewer) continue;
                if (d.Building != null && d.UnderConstruction) continue;
                float radius = (d.Unit != null && d.Unit.DetectionRadius > 0f)
                    ? d.Unit.DetectionRadius
                    : (d.Building != null && d.Building.IsDetector && d.Building.DetectionRadius > 0f)
                        ? d.Building.DetectionRadius
                        : d.SightRange;
                if (Vec2.SqrDistance(d.Pos, target.Pos) <= radius * radius) return true;
            }
            return false;
        }

        public bool TryGetLastKnownBuilding(SquadFaction viewer, int entityId, out SquadLastKnownBuilding snapshot)
        {
            int vIdx = (int)viewer;
            if ((uint)vIdx >= (uint)_lastKnownBuildings.Length)
            {
                snapshot = default;
                return false;
            }
            return _lastKnownBuildings[vIdx].TryGetValue(entityId, out snapshot);
        }

        public IReadOnlyDictionary<int, SquadLastKnownBuilding> GetLastKnownBuildings(SquadFaction viewer)
        {
            int vIdx = (int)viewer;
            if ((uint)vIdx >= (uint)_lastKnownBuildings.Length)
                return new Dictionary<int, SquadLastKnownBuilding>();
            return new Dictionary<int, SquadLastKnownBuilding>(_lastKnownBuildings[vIdx]);
        }

        internal void RemoveLastKnownBuilding(int entityId)
        {
            _lastKnownBuildings[0].Remove(entityId);
            _lastKnownBuildings[1].Remove(entityId);
            _lastKnownBuildings[2].Remove(entityId);
        }

        internal void ClearLastKnownBuildings()
        {
            _lastKnownBuildings[0].Clear();
            _lastKnownBuildings[1].Clear();
            _lastKnownBuildings[2].Clear();
        }

        public bool IsVisibleTo(SquadFaction viewer, SquadEntity e)
        {
            if (e == null) return false;
            if (e.Faction == viewer) return true;
            if (viewer != SquadFaction.Neutral && FogEnabled)
            {
                int x = Grid.TileX(e.Pos.X), z = Grid.TileZ(e.Pos.Z);
                if (e.IsBuilding)
                    return Fog.IsVisible(viewer, x, z);
                if (e.IsResource) return Fog.IsExplored(viewer, x, z);
                if (!Fog.IsVisible(viewer, x, z)) return false;
            }
            else if (e.IsBuilding || e.IsResource)
            {
                return true;
            }
            if (e.IsUnitLike && e.IsCurrentlyCloaked && e.RevealedTimer <= 0f)
                return IsDetectedBy(viewer, e);
            return true;
        }

        public bool IsTileVisible(SquadFaction viewer, int x, int z) => !FogEnabled || Fog.IsVisible(viewer, x, z);

        private void UpdateFog(float elapsed = 0f)
        {
            for (int f = 1; f <= 2; f++)
            {
                var fac = (SquadFaction)f;
                Fog.BeginUpdate(fac);
                foreach (var e in Entities)
                {
                    if (e.Faction != fac || !e.Alive || e.IsResource) continue;
                    float sight = e.SightRange;
                    if (e.Unit != null && (e.Unit.IsDetector || (e.Tags & SquadUnitTags.Detector) != 0))
                        sight = Math.Max(sight, e.Unit.DetectionRadius);
                    else if (e.Building != null && e.Building.IsDetector && e.Building.DetectionRadius > 0f && !e.UnderConstruction)
                        sight = Math.Max(sight, e.Building.DetectionRadius);
                    Fog.Reveal(fac, e.Pos, sight);
                }
            }
            for (int i = _revealZones.Count - 1; i >= 0; i--)
            {
                var rz = _revealZones[i];
                float remaining = rz.timer - elapsed;
                if (remaining <= 0f)
                {
                    _revealZones.RemoveAt(i);
                    continue;
                }
                if (rz.viewer != SquadFaction.Neutral)
                    Fog.Reveal(rz.viewer, new Vec2(rz.x, rz.z), rz.radius);
                _revealZones[i] = (rz.x, rz.z, rz.radius, remaining, rz.viewer);
            }
            // Atualiza snapshots de memória de construções apenas nos tiles atualmente visíveis.
            for (int f = 1; f <= 2; f++)
            {
                var fac = (SquadFaction)f;
                var mem = _lastKnownBuildings[f];
                List<int> staleIds = null;
                foreach (var kv in mem)
                {
                    var snap = kv.Value;
                    int tx = Grid.TileX(snap.Pos.X), tz = Grid.TileZ(snap.Pos.Z);
                    if (!Fog.IsVisible(fac, tx, tz)) continue;
                    var live = GetAlive(snap.Id);
                    if (live == null || !live.IsBuilding)
                    {
                        if (staleIds == null) staleIds = new List<int>();
                        staleIds.Add(kv.Key);
                    }
                }
                if (staleIds != null)
                {
                    for (int i = 0; i < staleIds.Count; i++) mem.Remove(staleIds[i]);
                }
                for (int i = 0; i < Entities.Count; i++)
                {
                    var e = Entities[i];
                    if (!e.Alive || !e.IsBuilding || e.Faction == fac) continue;
                    int tx = Grid.TileX(e.Pos.X), tz = Grid.TileZ(e.Pos.Z);
                    if (!Fog.IsVisible(fac, tx, tz)) continue;
                    mem[e.Id] = new SquadLastKnownBuilding
                    {
                        Id = e.Id,
                        DefId = e.DefId,
                        Faction = e.Faction,
                        Pos = e.Pos,
                        Hp = e.Hp,
                        MaxHp = e.MaxHp,
                        UnderConstruction = e.UnderConstruction,
                        BuildProgress = e.BuildProgress,
                        StructureLevel = e.StructureLevel
                    };
                }
            }
        }

        // ── Economia e suprimento ───────────────────────────────────────

        public int GetSupplyUsed(SquadFaction f) => f == SquadFaction.Neutral ? 0 : Player(f).SupplyUsed;

        public void RecomputeSupply()
        {
            for (int f = 1; f <= 2; f++) { Players[f].SupplyUsed = 0; Players[f].SupplyCap = 0; }
            foreach (var e in Entities)
            {
                if (e.Faction == SquadFaction.Neutral) continue;
                var p = Players[(int)e.Faction];
                if (e.IsUnitLike && e.Alive && e.Unit != null && !e.IsWaveUnit && !e.IsSummoned) p.SupplyUsed += e.Unit.Supply;
                if (e.IsBuilding && e.Alive)
                {
                    if (!e.UnderConstruction)
                    {
                        p.SupplyCap += e.Building.SupplyProvided;
                        if (e.Building.IsMain)
                            p.SupplyCap += SquadStructureUpgradeRules.CitadelSupplyBonus(p.GetStructureLevel(SquadStructureBranch.Citadel));
                        else if (e.Building.StructureBranch == SquadStructureBranch.SupplyPylon)
                            p.SupplyCap += SquadStructureUpgradeRules.SupplyPylonSupplyBonus(Math.Max(e.StructureLevel, p.GetStructureLevel(SquadStructureBranch.SupplyPylon)));
                    }
                    foreach (var item in e.Production)
                        if (!item.IsUpgrade) { var u = SquadCatalog.Unit(item.Id); if (u != null) p.SupplyUsed += u.Supply; }
                }
            }
            for (int f = 1; f <= 2; f++)
            {
                if (f == (int)SquadFaction.Expedition && InitialBonusSupplyExpedition > 0)
                    Players[f].SupplyCap += InitialBonusSupplyExpedition;
                Players[f].SupplyCap = Math.Min(SquadCatalog.MaxSupply, Players[f].SupplyCap);
            }
        }

        public bool HasCompleted(SquadFaction f, string buildingId)
        {
            if (string.IsNullOrEmpty(buildingId)) return true;
            foreach (var e in Entities) if (e.Faction == f && e.DefId == buildingId && e.IsCompleteBuilding) return true;
            return false;
        }

        public int CountOwned(SquadFaction f, string defId, bool includeUnfinished = true)
        {
            int n = 0;
            foreach (var e in Entities)
                if (e.Faction == f && e.DefId == defId && e.Alive && (includeUnfinished || !e.UnderConstruction)) n++;
            return n;
        }

        private SquadCommandResult CheckCost(SquadPlayerState p, int min, int met, int org = 0)
        {
            if (p.Minerals < min) return SquadCommandResult.NotEnoughMinerals;
            if (p.Metals < met) return SquadCommandResult.NotEnoughMetals;
            if (org > 0 && p.Organic < org) return SquadCommandResult.NotEnoughOrganic;
            return SquadCommandResult.Ok;
        }

        internal static void GetResearchCostAndTime(SquadPlayerState p, SquadUpgradeDef d, int nextLevel, out int min, out int met, out float secs)
        {
            SquadStructureBranch discountBranch = p != null && p.Faction == SquadFaction.Void
                ? SquadStructureBranch.GeneralAltar
                : SquadStructureBranch.Forge;
            int forgeLv = p != null ? p.GetStructureLevel(discountBranch) : 1;
            float discount = Math.Max(0f, Math.Min(0.5f, SquadStructureUpgradeRules.GetForgeCostDiscount(forgeLv)));
            float costMult = 1f - discount;
            min = Math.Max(0, (int)Math.Round(d.CostMineralsAt(nextLevel) * costMult));
            met = Math.Max(0, (int)Math.Round(d.CostMetalsAt(nextLevel) * costMult));
            float speedMult = Math.Max(1f, SquadStructureUpgradeRules.GetForgeSpeedMultiplier(forgeLv));
            float baseSecs = d.ResearchSeconds + 10f * (nextLevel - 1);
            secs = Math.Max(1f, baseSecs / speedMult);
        }

        private static int ResolveProductionOrganicRefund(SquadProductionItem item)
        {
            if (item == null || item.IsUpgrade) return 0;
            var u = SquadCatalog.Unit(item.Id);
            return u != null && u.CostOrganic > 0 ? u.CostOrganic : 0;
        }

        public SquadCommandResult CanTrain(SquadEntity building, string unitId)
        {
            if (building == null || !building.IsCompleteBuilding) return SquadCommandResult.NotReady;
            if (Array.IndexOf(building.Building.Trains, unitId) < 0) return SquadCommandResult.Invalid;
            var u = SquadCatalog.Unit(unitId);
            if (u == null) return SquadCommandResult.Invalid;
            if (!HasCompleted(building.Faction, u.RequiresBuilding)) return SquadCommandResult.MissingRequirement;
            var p = Player(building.Faction);
            int reqLv = SquadStructureUpgradeRules.RequiredBuildingLevelForUnit(u);
            if (reqLv > 1)
            {
                var reqBranch = u.Role == SquadUnitRole.Worker ? SquadStructureBranch.MineRefinery : building.Building.StructureBranch;
                if (reqBranch == SquadStructureBranch.None && !string.IsNullOrEmpty(u.RequiresBuilding))
                {
                    var reqDef = SquadCatalog.Building(u.RequiresBuilding);
                    if (reqDef != null) reqBranch = reqDef.StructureBranch;
                }
                if (reqBranch != SquadStructureBranch.None && !SquadStructureUpgradeRules.CanTrainUnitAtLevel(u, p.GetStructureLevel(reqBranch)))
                    return SquadCommandResult.MissingRequirement;
            }
            if (building.Production.Count >= MaxProductionQueue) return SquadCommandResult.QueueFull;
            var c = CheckCost(p, u.CostMinerals, u.CostMetals, u.CostOrganic);
            if (c != SquadCommandResult.Ok) return c;
            if (p.SupplyUsed + u.Supply > p.SupplyCap) return SquadCommandResult.SupplyBlocked;
            return SquadCommandResult.Ok;
        }

        public SquadCommandResult TryTrain(SquadEntity building, string unitId)
        {
            if (IsOver) return SquadCommandResult.Invalid;
            var r = CanTrain(building, unitId);
            if (r != SquadCommandResult.Ok) { Alert(building?.Faction ?? SquadFaction.Neutral, SquadCommandResultText.Pt(r)); return r; }
            var u = SquadCatalog.Unit(unitId);
            var p = Player(building.Faction);
            p.Minerals -= u.CostMinerals; p.Metals -= u.CostMetals; p.Organic -= u.CostOrganic;
            building.Production.Add(new SquadProductionItem { Id = unitId, Total = u.TrainSeconds, Remaining = u.TrainSeconds, CostMinerals = u.CostMinerals, CostMetals = u.CostMetals });
            RecomputeSupply();
            if (building.Faction == HumanFaction && TerraNovaTutorial != null && u.Role == SquadUnitRole.Worker)
                TerraNovaTutorial.NotifyMinerQueued();
            return SquadCommandResult.Ok;
        }

        public SquadCommandResult CanResearch(SquadEntity building, string upgradeId)
        {
            if (building == null || !building.IsCompleteBuilding) return SquadCommandResult.NotReady;
            if (Array.IndexOf(building.Building.Researches, upgradeId) < 0) return SquadCommandResult.Invalid;
            var d = SquadCatalog.Upgrade(upgradeId);
            var p = Player(building.Faction);
            int next = p.UpgradeLevel(upgradeId) + 1;
            if (d == null || next > d.MaxLevel || p.ResearchInProgress.Contains(upgradeId)) return SquadCommandResult.Invalid;
            if (building.Production.Count >= MaxProductionQueue) return SquadCommandResult.QueueFull;
            GetResearchCostAndTime(p, d, next, out int min, out int met, out _);
            return CheckCost(p, min, met);
        }

        public SquadCommandResult TryResearch(SquadEntity building, string upgradeId)
        {
            if (IsOver) return SquadCommandResult.Invalid;
            var r = CanResearch(building, upgradeId);
            if (r != SquadCommandResult.Ok) { Alert(building?.Faction ?? SquadFaction.Neutral, SquadCommandResultText.Pt(r)); return r; }
            var d = SquadCatalog.Upgrade(upgradeId);
            var p = Player(building.Faction);
            int next = p.UpgradeLevel(upgradeId) + 1;
            GetResearchCostAndTime(p, d, next, out int min, out int met, out float secs);
            p.Minerals -= min; p.Metals -= met;
            p.ResearchInProgress.Add(upgradeId);
            building.Production.Add(new SquadProductionItem { Id = upgradeId, IsUpgrade = true, Total = secs, Remaining = secs, CostMinerals = min, CostMetals = met });
            return SquadCommandResult.Ok;
        }

        public void CancelProduction(SquadEntity building, int index)
        {
            if (building == null || !building.Alive || index < 0 || index >= building.Production.Count) return;
            CancelProduction(building, index, building.Faction);
        }

        public bool CancelProduction(SquadEntity building, int index, SquadFaction callerFaction)
        {
            if (building == null || !building.Alive || callerFaction == SquadFaction.Neutral || building.Faction != callerFaction || index < 0 || index >= building.Production.Count) return false;
            var item = building.Production[index];
            var p = Player(building.Faction);
            p.Minerals += item.CostMinerals;
            p.Metals += item.CostMetals;
            p.Organic += ResolveProductionOrganicRefund(item);
            if (item.IsUpgrade) p.ResearchInProgress.Remove(item.Id);
            else if (building.Faction == HumanFaction && TerraNovaTutorial != null)
            {
                var u = SquadCatalog.Unit(item.Id);
                if (u != null && u.Role == SquadUnitRole.Worker) TerraNovaTutorial.NotifyMinerCancelled();
            }
            building.Production.RemoveAt(index);
            RecomputeSupply();
            return true;
        }

        public void SetRally(SquadEntity building, Vec2 point, int targetId)
        {
            if (building == null || !building.IsBuilding || !IsFinite(point)) return;
            var clamped = new Vec2(
                Math.Max(0f, Math.Min(Grid.WorldWidth, point.X)),
                Math.Max(0f, Math.Min(Grid.WorldHeight, point.Z)));
            building.HasRally = true; building.RallyPoint = clamped; building.RallyTargetId = targetId;
        }

        /// <summary>Cancela obra em andamento, reembolsa 75% (padrao SC2/WC3) + custos enfileirados, libera tiles no grid e emite eventos.</summary>
        public SquadCommandResult CancelConstruction(SquadEntity building, float refundRatio = 0.75f)
        {
            if (building == null) return SquadCommandResult.Invalid;
            return CancelConstruction(building, building.Faction, refundRatio);
        }

        /// <summary>Cancela obra validando posse da facção solicitante.</summary>
        public SquadCommandResult CancelConstruction(SquadEntity building, SquadFaction callerFaction, float refundRatio = 0.75f)
        {
            if (IsOver) return SquadCommandResult.Invalid;
            if (building == null || !building.Alive || !building.IsBuilding || !building.UnderConstruction || building.Building == null)
                return SquadCommandResult.Invalid;
            if (callerFaction == SquadFaction.Neutral || building.Faction != callerFaction)
                return SquadCommandResult.Invalid;

            float ratio = (float.IsNaN(refundRatio) || float.IsInfinity(refundRatio)) ? 0.75f : Math.Max(0f, Math.Min(1f, refundRatio));
            var p = Player(building.Faction);
            int refundMin = (int)Math.Round(building.Building.CostMinerals * ratio);
            int refundMet = (int)Math.Round(building.Building.CostMetals * ratio);
            p.Minerals += refundMin;
            p.Metals += refundMet;

            foreach (var item in building.Production)
            {
                p.Minerals += item.CostMinerals;
                p.Metals += item.CostMetals;
                p.Organic += ResolveProductionOrganicRefund(item);
                if (item.IsUpgrade) p.ResearchInProgress.Remove(item.Id);
                else if (building.Faction == HumanFaction && TerraNovaTutorial != null)
                {
                    var u = SquadCatalog.Unit(item.Id);
                    if (u != null && u.Role == SquadUnitRole.Worker) TerraNovaTutorial.NotifyMinerCancelled();
                }
            }
            building.Production.Clear();

            building.Hp = 0f;
            building.UnderConstruction = false;
            if (building.IsPrimaryCitadel && !_everCompletedPrimaryCitadel[(int)building.Faction])
                _everHadPrimaryCitadel[(int)building.Faction] = false;
            Grid.Release(building.Id);
            Entities.Remove(building);
            _byId.Remove(building.Id);
            SquadStructureUpgradeTimerRules.OnBranchBuildingRemoved(this, building.Faction, building.Building.StructureBranch, building.Id);
            if (!_everCompletedPrimaryCitadel[(int)building.Faction])
            {
                bool hasAnyOtherBuilding = false;
                for (int i = 0; i < Entities.Count; i++)
                {
                    var e = Entities[i];
                    if (e.Alive && e.Faction == building.Faction && e.IsBuilding) { hasAnyOtherBuilding = true; break; }
                }
                if (!hasAnyOtherBuilding)
                    _everHadBuilding[(int)building.Faction] = false;
            }
            _poisonAccum.Remove(building.Id);
            _poisonSourceFaction.Remove(building.Id);
            _siegeDeployTimer.Remove(building.Id);
            _buildProgressAnchor.Remove(building.Id);
            _buildProgressTime.Remove(building.Id);
            _repairMinAccumByEntity.Remove(building.Id);
            _repairMetAccumByEntity.Remove(building.Id);
            _lastRepairNoResAlertTime.Remove(building.Id);
            RemoveLastKnownBuilding(building.Id);
            _detectorCacheDirty = true;
            RecomputeSupply();
            // Amount = -1 sinaliza cancelamento para VFX/SFX sem quebrar consumidores/testes de SquadEventType.Died.
            Emit(new SquadEvent { Type = SquadEventType.Died, SourceId = building.Id, Point = building.Pos, Faction = building.Faction, Amount = -1, Text = building.NamePt });
            Alert(building.Faction, $"Construção cancelada: {building.NamePt} (+{refundMin} cristais, +{refundMet} metal).", building.Pos);
            return SquadCommandResult.Ok;
        }

        /// <summary>Ordena trabalhadores aliados a reparar uma estrutura aliada danificada ou em construcao.</summary>
        public SquadCommandResult OrderRepair(IList<int> workerIds, int buildingId, bool queue = false)
        {
            if (workerIds == null || workerIds.Count == 0) return SquadCommandResult.Invalid;
            var b = GetAlive(buildingId);
            if (b == null || !b.IsBuilding || b.Building == null) return SquadCommandResult.Invalid;
            if (!b.UnderConstruction && b.Hp >= b.MaxHp - 0.01f) return SquadCommandResult.Invalid;

            int assigned = 0;
            for (int i = 0; i < workerIds.Count; i++)
            {
                var w = GetAlive(workerIds[i]);
                if (w == null || !w.IsWorker || w.Faction != b.Faction) continue;
                IssueOrder(w, SquadOrder.Repair(buildingId), queue);
                assigned++;
            }
            return assigned > 0 ? SquadCommandResult.Ok : SquadCommandResult.Invalid;
        }

        private void PushUnderAttackAlert(Vec2 pos, string text)
        {
            if (UnderAttackAlerts.Count >= MaxUnderAttackAlerts)
                UnderAttackAlerts.RemoveAt(0);
            UnderAttackAlerts.Add((pos, Time, string.IsNullOrEmpty(text) ? "Sob ataque!" : text));
        }

        public SquadCommandResult CanPlace(SquadFaction f, string buildingId, Vec2 center)
        {
            var d = SquadCatalog.Building(buildingId);
            if (d == null || d.Faction != f) return SquadCommandResult.Invalid;
            if (!HasCompleted(f, d.RequiresBuilding)) return SquadCommandResult.MissingRequirement;
            var c = CheckCost(Player(f), d.CostMinerals, d.CostMetals);
            if (c != SquadCommandResult.Ok) return c;
            if (!Grid.CanPlace(center, d.FootprintTiles, (x, z) => !FogEnabled || Fog.IsExplored(f, x, z))) return SquadCommandResult.InvalidPlacement;
            if (TooCloseToMineralLine(d, center)) return SquadCommandResult.InvalidPlacement;
            if (BlockedByForeignUnits(f, center, d.FootprintTiles)) return SquadCommandResult.InvalidPlacement;
            return SquadCommandResult.Ok;
        }

        private bool TooCloseToMineralLine(SquadBuildingDef def, Vec2 center)
        {
            if (def == null || def.IsDropoff) return false;
            int footprint = Math.Max(1, def.FootprintTiles);
            Grid.AnchorFor(center, footprint, out int ax, out int az);
            float minDist = SquadPlacementRules.MineralLineMinClearanceMeters;
            float minDistSqr = minDist * minDist - 1e-4f;
            for (int z = az; z < az + footprint; z++)
            {
                for (int x = ax; x < ax + footprint; x++)
                {
                    Vec2 tileCenter = Grid.TileCenter(x, z);
                    for (int i = 0; i < Entities.Count; i++)
                    {
                        var e = Entities[i];
                        if (!e.Alive || !e.IsResource) continue;
                        if (Vec2.SqrDistance(tileCenter, e.Pos) < minDistSqr)
                            return true;
                    }
                }
            }
            return false;
        }

        private bool BlockedByForeignUnits(SquadFaction f, Vec2 center, int footprint)
        {
            float half = footprint * SquadGrid.TileSize * 0.5f;
            var c = Grid.SnapBuildingCenter(center, footprint);
            foreach (var e in Entities)
            {
                if (!e.IsUnitLike || !e.Alive || e.Faction == f) continue;
                if (e.IsEffectivelyFlying) continue;
                if (!IsVisibleTo(f, e)) continue;
                if (Math.Abs(e.Pos.X - c.X) < half + e.Radius && Math.Abs(e.Pos.Z - c.Z) < half + e.Radius) return true;
            }
            return false;
        }

        /// <summary>Ordem de construção do trabalhador (verifica fila antes de cobrar; devolve se o local ficar inválido).</summary>
        public SquadCommandResult OrderBuild(SquadEntity worker, string buildingId, Vec2 center, bool queue = false)
        {
            if (IsOver) return SquadCommandResult.Invalid;
            if (worker == null || !worker.IsWorker || !worker.Alive) return SquadCommandResult.Invalid;
            var d = SquadCatalog.Building(buildingId);
            var snapped = d != null ? Grid.SnapBuildingCenter(center, d.FootprintTiles) : center;
            bool willQueue = queue && worker.Order.Type != SquadOrderType.None && worker.Order.Type != SquadOrderType.Stop && worker.Order.Type != SquadOrderType.Hold;
            if (willQueue && worker.Queue.Count >= MaxOrderQueue)
            {
                Alert(worker.Faction, SquadCommandResultText.Pt(SquadCommandResult.QueueFull), snapped);
                return SquadCommandResult.QueueFull;
            }
            var r = CanPlace(worker.Faction, buildingId, snapped);
            if (r != SquadCommandResult.Ok) { Alert(worker.Faction, SquadCommandResultText.Pt(r), snapped); return r; }
            var p = Player(worker.Faction);
            p.Minerals -= d.CostMinerals; p.Metals -= d.CostMetals;
            IssueOrder(worker, SquadOrder.Build(buildingId, snapped), queue);
            return SquadCommandResult.Ok;
        }

        private void PushUnitsOutOf(SquadEntity b)
        {
            float half = b.Footprint * SquadGrid.TileSize * 0.5f;
            foreach (var e in Entities)
            {
                if (!e.IsUnitLike || !e.Alive || e.IsEffectivelyFlying) continue;
                if (Math.Abs(e.Pos.X - b.Pos.X) <= half + e.Radius && Math.Abs(e.Pos.Z - b.Pos.Z) <= half + e.Radius)
                    e.Pos = Grid.NearestWalkable(e.Pos, 16);
            }
        }

        // ── Ordens ──────────────────────────────────────────────────────

        public void IssueOrder(SquadEntity e, SquadOrder order, bool queue = false)
        {
            if (e == null || !e.Alive) return;
            bool spatialOrder = order.Type == SquadOrderType.Move
                || order.Type == SquadOrderType.AttackMove
                || order.Type == SquadOrderType.Patrol
                || order.Type == SquadOrderType.Build;
            if (spatialOrder && !IsFinite(order.Point)) return;
            if (e.IsBuilding)
            {
                switch (order.Type)
                {
                    case SquadOrderType.Move:
                    case SquadOrderType.AttackMove:
                    case SquadOrderType.Patrol:
                        SetRally(e, order.Point, order.TargetId);
                        break;
                    case SquadOrderType.Gather:
                    case SquadOrderType.Attack:
                    case SquadOrderType.Repair:
                    case SquadOrderType.ReturnCargo:
                        SetRally(e, order.TargetId != 0 ? (Get(order.TargetId)?.Pos ?? order.Point) : order.Point, order.TargetId);
                        break;
                }
                return;
            }
            if (!e.IsUnitLike) return;
            bool willQueue = queue && e.Order.Type != SquadOrderType.None && e.Order.Type != SquadOrderType.Stop && e.Order.Type != SquadOrderType.Hold;
            if (willQueue)
            {
                if (e.Queue.Count < MaxOrderQueue) e.Queue.Add(order);
                return;
            }
            if (order.Type == SquadOrderType.Patrol && order.PatrolOrigin.SqrLength < 1e-6f) order.PatrolOrigin = e.Pos;
            // Construção cancelada sem iniciar: devolve o custo.
            if (e.Order.Type == SquadOrderType.Build) RefundBuildOrder(e.Faction, e.Order);
            foreach (var q in e.Queue) if (q.Type == SquadOrderType.Build) RefundBuildOrder(e.Faction, q);
            e.Queue.Clear();
            BeginOrder(e, order);
        }

        private void RefundBuildOrder(SquadFaction f, SquadOrder o)
        {
            var d = SquadCatalog.Building(o.BuildingId);
            if (d == null) return;
            Player(f).Minerals += d.CostMinerals; Player(f).Metals += d.CostMetals;
        }

        private void BeginOrder(SquadEntity e, SquadOrder order)
        {
            if (order.Type == SquadOrderType.Patrol && order.PatrolOrigin.SqrLength < 1e-6f)
                order.PatrolOrigin = e.Pos;
            // Mantem order.TargetId em ordens Move usadas para seguir aliados ou perseguir inimigos fora de dominio (#1649).
            if (order.Type == SquadOrderType.Move && order.TargetId != 0)
            {
                var followTarget = GetAlive(order.TargetId);
                if (followTarget != null && followTarget.Id != e.Id && (!FogEnabled || !_fogInitialized || IsVisibleTo(e.Faction, followTarget)))
                    order.Point = followTarget.Pos;
                else
                    order.TargetId = 0;
            }
            e.Order = order;
            e.Path.Clear(); e.PathIndex = 0; e.RepathTimer = 0f; e.StuckTimer = 0f; e.BuildStuckTimer = 0f;
            _buildProgressAnchor.Remove(e.Id);
            _buildProgressTime.Remove(e.Id);
            if (order.Type != SquadOrderType.Attack) e.TargetId = 0; else e.TargetId = order.TargetId;
            if (order.Type == SquadOrderType.Gather)
            {
                e.GatherNodeId = order.TargetId;
                if (order.TargetId != 0)
                {
                    e.LastGatherNodeId = order.TargetId;
                    e.LastGatherResourceId = order.TargetId;
                }
            }
            if (order.Type == SquadOrderType.Stop || order.Type == SquadOrderType.Hold) e.Velocity = Vec2.Zero;
            if (e.Leashing && order.Type != SquadOrderType.Move) e.Leashing = false;
        }

        private void CompleteOrder(SquadEntity e)
        {
            if (e.Order.Type == SquadOrderType.Patrol)
            {
                var o = e.Order; var back = o.PatrolOrigin; o.PatrolOrigin = o.Point; o.Point = back;
                BeginOrder(e, o);
                return;
            }
            if (e.Queue.Count > 0) { var next = e.Queue[0]; e.Queue.RemoveAt(0); BeginOrder(e, next); }
            else { BeginOrder(e, new SquadOrder { Type = e.Order.Type == SquadOrderType.Hold ? SquadOrderType.Hold : SquadOrderType.None }); }
        }

        /// <summary>Ordem para um grupo com formação em grade ao redor do ponto (evita todos empilharem no mesmo pixel).</summary>
        public void IssueGroupOrder(IList<int> ids, SquadOrder order, bool queue = false)
        {
            if (ids == null) return;
            bool spatial = order.Type == SquadOrderType.Move || order.Type == SquadOrderType.AttackMove || order.Type == SquadOrderType.Patrol;
            if (spatial && !IsFinite(order.Point)) return;
            var units = new List<SquadEntity>();
            foreach (var id in ids) { var e = GetAlive(id); if (e != null && (e.IsUnitLike || e.IsBuilding)) units.Add(e); }
            if (units.Count == 0) return;
            var movers = units.FindAll(u => u.IsUnitLike);
            if (!spatial || movers.Count <= 1) { foreach (var u in units) IssueOrder(u, order, queue); return; }
            foreach (var b in units) if (b.IsBuilding) IssueOrder(b, order, queue);
            float maxDiam = 0f;
            for (int i = 0; i < movers.Count; i++)
            {
                float d = movers[i].Radius * 2f + 0.2f;
                if (d > maxDiam) maxDiam = d;
            }
            var offsets = FormationOffsets(movers.Count, Math.Max(1.5f, maxDiam));
            Vec2 centroid = Vec2.Zero; foreach (var u in movers) centroid += u.Pos; centroid = centroid * (1f / movers.Count);
            // Mantém a posição relativa: ordena unidades e slots pelo mesmo eixo.
            var dir = (order.Point - centroid).Normalized; if (dir.SqrLength < 0.01f) dir = new Vec2(0, 1);
            var side = new Vec2(dir.Z, -dir.X);
            movers.Sort((a, b) => Dot(a.Pos - centroid, side).CompareTo(Dot(b.Pos - centroid, side)));
            var slots = new List<Vec2>();
            foreach (var off in offsets) slots.Add(order.Point + side * off.X + dir * off.Z);
            slots.Sort((a, b) => Dot(a - order.Point, side).CompareTo(Dot(b - order.Point, side)));
            for (int i = 0; i < movers.Count; i++)
            {
                var o = order;
                o.Point = movers[i].IsEffectivelyFlying ? ClampToWorld(slots[i]) : Grid.NearestWalkable(slots[i]);
                IssueOrder(movers[i], o, queue);
            }
        }

        private static float Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Z * b.Z;

        public static List<Vec2> FormationOffsets(int count, float spacing)
        {
            var list = new List<Vec2>(count);
            int cols = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(count * 1.6)));
            int rows = (int)Math.Ceiling(count / (float)cols);
            for (int i = 0; i < count; i++)
            {
                int r = i / cols, c = i % cols;
                int inRow = Math.Min(cols, count - r * cols);
                float x = (c - (inRow - 1) * 0.5f) * spacing;
                float z = -(r - (rows - 1) * 0.5f) * spacing;
                list.Add(new Vec2(x, z));
            }
            return list;
        }

        // ── Habilidades de campeão ──────────────────────────────────────

        public SquadCommandResult CanCast(SquadEntity hero, int slot)
        {
            if (hero == null || !hero.IsHero || !hero.Alive || hero.Hero == null) return SquadCommandResult.Invalid;
            if (slot < 0 || slot >= hero.Hero.Abilities.Count || slot >= hero.AbilityCooldowns.Length) return SquadCommandResult.Invalid;
            var a = hero.Hero.Abilities[slot];
            if (a == null) return SquadCommandResult.Invalid;
            if (hero.SilenceTimer > 0f || hero.StunTimer > 0f) return SquadCommandResult.NotReady;
            if (hero.Level < a.RequiredHeroLevel) return SquadCommandResult.MissingRequirement;
            if (hero.AbilityCooldowns[slot] > 0f) return SquadCommandResult.NotReady;
            if (hero.Mana < a.ManaCost) return SquadCommandResult.NotReady;
            return SquadCommandResult.Ok;
        }

        private static bool IsSingleTargetBlockedByMagicImmune(SquadAbilityDef a)
        {
            if (a == null) return false;
            switch (a.Kind)
            {
                case SquadAbilityKind.Damage:
                case SquadAbilityKind.Stun:
                case SquadAbilityKind.ManaBurn:
                case SquadAbilityKind.BlinkStrike:
                    return true;
                case SquadAbilityKind.Slow:
                case SquadAbilityKind.Silence:
                case SquadAbilityKind.PoisonDoT:
                case SquadAbilityKind.ArmorShred:
                case SquadAbilityKind.Ensnare:
                case SquadAbilityKind.GravityPull:
                    return a.Radius < 1.5f;
                default:
                    return false;
            }
        }

        private SquadCommandResult ValidateOrderCastTarget(SquadEntity caster, SquadAbilityDef a, int targetId, Vec2 point, out Vec2 castPoint)
        {
            bool allowBlinkPoint = a.Kind == SquadAbilityKind.BlinkStrike && targetId == 0;
            if (allowBlinkPoint)
            {
                if (!IsFinite(point))
                {
                    Alert(caster.Faction, "Destino inválido para conjuração.");
                    castPoint = caster.Pos;
                    return SquadCommandResult.Invalid;
                }
                castPoint = point;
                return SquadCommandResult.Ok;
            }
            if (a.NeedsPoint && !IsFinite(point))
            {
                Alert(caster.Faction, "Destino inválido para conjuração.");
                castPoint = caster.Pos;
                return SquadCommandResult.Invalid;
            }
            if (a.NeedsTarget)
            {
                var t = GetAlive(targetId);
                if (t == null || !AreEnemies(caster.Faction, t.Faction) || t.IsResource)
                {
                    Alert(caster.Faction, "Escolha um inimigo como alvo.");
                    castPoint = caster.Pos;
                    return SquadCommandResult.Invalid;
                }
                if ((!FogEnabled || _fogInitialized || t.IsCurrentlyCloaked) && !IsVisibleTo(caster.Faction, t))
                {
                    Alert(caster.Faction, "Alvo não está visível.");
                    castPoint = caster.Pos;
                    return SquadCommandResult.Invalid;
                }
                if (a.Kind != SquadAbilityKind.GravityPull && !CanHitDomain(caster, t))
                {
                    Alert(caster.Faction, "Alvo fora do alcance de altitude desta unidade.");
                    castPoint = caster.Pos;
                    return SquadCommandResult.Invalid;
                }
                if (t.IsMagicImmune && IsSingleTargetBlockedByMagicImmune(a))
                {
                    Alert(caster.Faction, "Alvo imune a magia.");
                    castPoint = caster.Pos;
                    return SquadCommandResult.Invalid;
                }
            }
            castPoint = a.NeedsPoint ? point : caster.Pos;
            if (!a.NeedsTarget && !a.NeedsPoint && targetId != 0 && (a.Kind == SquadAbilityKind.Heal || a.Kind == SquadAbilityKind.Shield))
            {
                var ally = GetAlive(targetId);
                if (ally != null && ally.Faction == caster.Faction && ally.IsUnitLike) castPoint = ally.Pos;
            }
            return SquadCommandResult.Ok;
        }

        public SquadCommandResult OrderCast(SquadEntity hero, int slot, int targetId, Vec2 point, bool queue = false)
        {
            var r = CanCast(hero, slot);
            if (r != SquadCommandResult.Ok)
            {
                string msg = r == SquadCommandResult.Invalid ? "Habilidade inválida."
                    : hero != null && hero.StunTimer > 0f ? "Atordoado: não pode conjurar agora."
                    : hero != null && hero.SilenceTimer > 0f ? "Silenciado: não pode conjurar agora."
                    : r == SquadCommandResult.MissingRequirement ? "Habilidade ainda bloqueada: suba o nível do campeão."
                    : hero != null && hero.Hero != null && slot >= 0 && slot < hero.Hero.Abilities.Count && hero.Hero.Abilities[slot] != null && hero.Mana < hero.Hero.Abilities[slot].ManaCost ? "Mana insuficiente."
                    : "Habilidade em recarga.";
                if (hero != null) Alert(hero.Faction, msg);
                return r;
            }
            var a = hero.Hero.Abilities[slot];
            var vr = ValidateOrderCastTarget(hero, a, targetId, point, out Vec2 castPoint);
            if (vr != SquadCommandResult.Ok) return vr;
            IssueOrder(hero, SquadOrder.Cast(slot, targetId, castPoint), queue);
            return SquadCommandResult.Ok;
        }

        public bool SetUnitAutocast(int entityId, int slot, bool enabled)
        {
            var e = GetAlive(entityId);
            if (e == null || e.Unit == null || slot < 0 || slot >= e.AbilityAutocast.Length) return false;
            var ab = GetAbilityAtSlot(e, slot);
            if (ab == null) return false;
            e.AbilityAutocast[slot] = enabled;
            return true;
        }

        public SquadAbilityDef GetAbilityAtSlot(SquadEntity e, int slot)
        {
            if (e == null || slot < 0) return null;
            if (e.IsHero && e.Hero != null && slot < e.Hero.Abilities.Count) return e.Hero.Abilities[slot];
            if (e.Unit != null && e.Unit.UnitAbilities != null && slot < e.Unit.UnitAbilities.Length) return e.Unit.UnitAbilities[slot];
            return null;
        }

        public static SquadAbilityKind ResolveAbilityKind(SquadEntity caster, int slot, string skillId)
        {
            if (caster != null && slot >= 0)
            {
                if (caster.IsHero && caster.Hero != null && slot < caster.Hero.Abilities.Count)
                {
                    var ha = caster.Hero.Abilities[slot];
                    if (ha != null && (string.IsNullOrEmpty(skillId) || string.Equals(ha.SkillId, skillId, StringComparison.OrdinalIgnoreCase)))
                        return ha.Kind;
                }
                if (caster.Unit != null && caster.Unit.UnitAbilities != null && slot < caster.Unit.UnitAbilities.Length)
                {
                    var ua = caster.Unit.UnitAbilities[slot];
                    if (ua != null && (string.IsNullOrEmpty(skillId) || string.Equals(ua.SkillId, skillId, StringComparison.OrdinalIgnoreCase)))
                        return ua.Kind;
                }
            }
            if (caster != null && !string.IsNullOrEmpty(skillId))
            {
                if (caster.Hero != null)
                    for (int i = 0; i < caster.Hero.Abilities.Count; i++)
                        if (caster.Hero.Abilities[i] != null && string.Equals(caster.Hero.Abilities[i].SkillId, skillId, StringComparison.OrdinalIgnoreCase))
                            return caster.Hero.Abilities[i].Kind;
                if (caster.Unit?.UnitAbilities != null)
                    for (int i = 0; i < caster.Unit.UnitAbilities.Length; i++)
                        if (caster.Unit.UnitAbilities[i] != null && string.Equals(caster.Unit.UnitAbilities[i].SkillId, skillId, StringComparison.OrdinalIgnoreCase))
                            return caster.Unit.UnitAbilities[i].Kind;
            }
            return SquadAbilityKind.Damage;
        }

        public SquadCommandResult ToggleSiege(int entityId)
        {
            var e = GetAlive(entityId);
            if (e == null || e.Unit == null || e.Unit.UnitAbilities == null) return SquadCommandResult.Invalid;
            if (e.StunTimer > 0f || e.SilenceTimer > 0f) return SquadCommandResult.NotReady;
            int siegeSlot = -1;
            SquadAbilityDef siegeAb = null;
            for (int i = 0; i < e.Unit.UnitAbilities.Length; i++)
            {
                var ab = e.Unit.UnitAbilities[i];
                if (ab != null && ab.Kind == SquadAbilityKind.SiegeToggle) { siegeSlot = i; siegeAb = ab; break; }
            }
            if (siegeSlot < 0 || siegeAb == null) return SquadCommandResult.Invalid;
            if (siegeSlot < e.AbilityCooldowns.Length && e.AbilityCooldowns[siegeSlot] > 0f) return SquadCommandResult.NotReady;
            if (e.Mana < siegeAb.ManaCost) return SquadCommandResult.NotReady;

            e.Mana = Math.Max(0f, e.Mana - siegeAb.ManaCost);
            if (siegeSlot < e.AbilityCooldowns.Length) e.AbilityCooldowns[siegeSlot] = Math.Max(SiegeToggleMinCooldownSeconds, siegeAb.Cooldown);
            e.SiegeModeActive = !e.SiegeModeActive;
            if (e.SiegeModeActive)
            {
                if (e.Order.Type == SquadOrderType.Build) RefundBuildOrder(e.Faction, e.Order);
                foreach (var q in e.Queue) if (q.Type == SquadOrderType.Build) RefundBuildOrder(e.Faction, q);
                e.Queue.Clear();
                BeginOrder(e, SquadOrder.Hold());
                e.IsDefendingStance = false;
                _siegeDeployTimer[e.Id] = SiegeDeploySeconds;
            }
            else
            {
                _siegeDeployTimer.Remove(e.Id);
            }
            Emit(new SquadEvent
            {
                Type = SquadEventType.Cast,
                SourceId = e.Id,
                TargetId = e.Id,
                Point = e.Pos,
                Text = siegeAb.SkillId,
                Amount = siegeSlot,
                Faction = e.Faction,
                AbilityKind = SquadAbilityKind.SiegeToggle
            });
            return SquadCommandResult.Ok;
        }

        public SquadCommandResult CanUnitCast(SquadEntity unit, int slot)
        {
            if (unit == null || !unit.Alive || !unit.IsUnitLike) return SquadCommandResult.Invalid;
            if (unit.IsHero) return CanCast(unit, slot);
            if (unit.Unit == null || unit.Unit.UnitAbilities == null || slot < 0 || slot >= unit.Unit.UnitAbilities.Length || slot >= unit.AbilityCooldowns.Length)
                return SquadCommandResult.Invalid;
            var a = unit.Unit.UnitAbilities[slot];
            if (a == null) return SquadCommandResult.Invalid;
            if (unit.SilenceTimer > 0f || unit.StunTimer > 0f) return SquadCommandResult.NotReady;
            if (unit.AbilityCooldowns[slot] > 0f) return SquadCommandResult.NotReady;
            if (unit.Mana < a.ManaCost) return SquadCommandResult.NotReady;
            return SquadCommandResult.Ok;
        }

        public SquadCommandResult OrderUnitCast(int entityId, int slot, int targetId, Vec2 point, bool queue = false)
        {
            var e = GetAlive(entityId);
            if (e == null) return SquadCommandResult.Invalid;
            if (e.IsHero) return OrderCast(e, slot, targetId, point, queue);
            var r = CanUnitCast(e, slot);
            if (r != SquadCommandResult.Ok)
            {
                string msg = r == SquadCommandResult.Invalid ? "Habilidade inválida."
                    : e.StunTimer > 0f ? "Atordoado: não pode conjurar agora."
                    : e.SilenceTimer > 0f ? "Silenciado: não pode conjurar agora."
                    : e.Unit?.UnitAbilities != null && slot >= 0 && slot < e.Unit.UnitAbilities.Length && e.Unit.UnitAbilities[slot] != null && e.Mana < e.Unit.UnitAbilities[slot].ManaCost ? "Mana insuficiente."
                    : "Habilidade em recarga.";
                Alert(e.Faction, msg);
                return r;
            }
            var a = e.Unit.UnitAbilities[slot];
            if (a.Kind == SquadAbilityKind.SiegeToggle)
                return ToggleSiege(entityId);
            var vr = ValidateOrderCastTarget(e, a, targetId, point, out Vec2 castPoint);
            if (vr != SquadCommandResult.Ok) return vr;
            IssueOrder(e, SquadOrder.Cast(slot, targetId, castPoint), queue);
            return SquadCommandResult.Ok;
        }

        private static bool IsFinite(Vec2 v)
            => !float.IsNaN(v.X) && !float.IsNaN(v.Z) && !float.IsInfinity(v.X) && !float.IsInfinity(v.Z);

        private static void ApplyPairedDebuff(ref float curTimer, ref float curMag, float newDur, float newMag)
        {
            if (newDur <= 0f || newMag <= 0f) return;
            if (curTimer <= 0f || newMag > curMag + 1e-4f)
            {
                curMag = newMag;
                curTimer = newDur;
            }
            else if (Math.Abs(newMag - curMag) <= 1e-4f)
            {
                curTimer = Math.Max(curTimer, newDur);
            }
        }

        private static bool ApplyPairedPoison(SquadEntity e, float newDur, float newDps, int sourceId)
        {
            if (newDur <= 0f || newDps <= 0f) return false;
            if (e.PoisonTimer <= 0f || newDps > e.PoisonDps + 1e-4f)
            {
                e.PoisonDps = newDps;
                e.PoisonTimer = newDur;
                e.PoisonSourceId = sourceId;
                return true;
            }
            if (Math.Abs(newDps - e.PoisonDps) <= 1e-4f)
            {
                e.PoisonTimer = Math.Max(e.PoisonTimer, newDur);
                e.PoisonSourceId = sourceId;
                return true;
            }
            return false;
        }

        private Vec2 ClampToAbilityRange(Vec2 origin, Vec2 point, float maxRange)
        {
            if (!IsFinite(point)) return origin;
            if (maxRange <= 0f) return point;
            Vec2 delta = point - origin;
            float sq = delta.SqrLength;
            if (sq <= maxRange * maxRange) return point;
            float len = (float)Math.Sqrt(sq);
            return origin + delta * (maxRange / Math.Max(1e-5f, len));
        }

        private bool ValidateAbilityExecution(SquadEntity caster, SquadAbilityDef a, SquadEntity target, Vec2 point, out Vec2 resolvedPoint)
        {
            resolvedPoint = IsFinite(point) ? point : caster.Pos;
            if (caster == null || !caster.Alive || a == null) return false;
            bool requiresLiveTarget = a.NeedsTarget && !a.NeedsPoint;

            switch (a.Kind)
            {
                case SquadAbilityKind.Damage:
                case SquadAbilityKind.Stun:
                    return target != null && target.Alive && AreEnemies(caster.Faction, target.Faction) && CanHitDomain(caster, target) && !target.IsMagicImmune;
                case SquadAbilityKind.Slow:
                case SquadAbilityKind.Silence:
                case SquadAbilityKind.PoisonDoT:
                    if (requiresLiveTarget && (target == null || !target.Alive)) return false;
                    if (a.Radius >= 1.5f) return IsFinite(target != null ? target.Pos : resolvedPoint);
                    return target != null && target.Alive && AreEnemies(caster.Faction, target.Faction) && CanHitDomain(caster, target) && !target.IsMagicImmune;
                case SquadAbilityKind.ArmorShred:
                    if (requiresLiveTarget && (target == null || !target.Alive)) return false;
                    if (a.Radius >= 1.5f) return IsFinite(target != null ? target.Pos : resolvedPoint);
                    return target != null && target.Alive && !target.IsResource && AreEnemies(caster.Faction, target.Faction) && CanHitDomain(caster, target) && !target.IsMagicImmune;
                case SquadAbilityKind.Ensnare:
                    if (requiresLiveTarget && (target == null || !target.Alive)) return false;
                    if (a.Radius >= 1.5f) return IsFinite(target != null ? target.Pos : resolvedPoint);
                    return target != null && target.Alive && AreEnemies(caster.Faction, target.Faction) && CanHitDomain(caster, target) && !target.IsMagicImmune && target.EffectiveAltitudeLayer != SquadAltitudeLayer.Cosmic;
                case SquadAbilityKind.GravityPull:
                    if (requiresLiveTarget && (target == null || !target.Alive)) return false;
                    if (a.Radius >= 1.5f) return IsFinite(target != null ? target.Pos : resolvedPoint);
                    return target != null && target.Alive && target.IsUnitLike && AreEnemies(caster.Faction, target.Faction) && !target.IsMagicImmune;
                case SquadAbilityKind.ManaBurn:
                    return target != null && target.Alive && !target.IsResource && AreEnemies(caster.Faction, target.Faction) && CanHitDomain(caster, target) && !target.IsMagicImmune;
                case SquadAbilityKind.Dispel:
                    if (a.Radius >= 1.0f) return IsFinite(target != null ? target.Pos : resolvedPoint);
                    return target != null && target.Alive && target.IsUnitLike;
                case SquadAbilityKind.Summon:
                {
                    if (string.IsNullOrEmpty(a.SummonUnitId)) return false;
                    if (SquadCatalog.Unit(a.SummonUnitId) == null) return false;
                    float maxRange = a.Range > 0f ? a.Range : 3f;
                    resolvedPoint = ClampToAbilityRange(caster.Pos, resolvedPoint, maxRange);
                    return true;
                }
                case SquadAbilityKind.BlinkStrike:
                {
                    if (caster.EnsnareTimer > 0f) return false;
                    if (target == null || !target.Alive || !AreEnemies(caster.Faction, target.Faction))
                    {
                        if (!IsFinite(point)) return false;
                        float maxRange = a.Range > 0f ? Math.Max(1.5f, a.Range) : 0f;
                        Vec2 clamped = maxRange > 0f ? ClampToAbilityRange(caster.Pos, point, maxRange) : point;
                        if (caster.IsEffectivelyFlying)
                        {
                            resolvedPoint = ClampToWorld(clamped);
                            return true;
                        }
                        if (!Grid.TryNearestWalkable(clamped, out Vec2 walkPos, 12)) return false;
                        resolvedPoint = walkPos;
                        return true;
                    }
                    if (!CanHitDomain(caster, target) || !IsVisibleTo(caster.Faction, target) || target.IsMagicImmune) return false;
                    Vec2 towardCaster = caster.Pos - target.Pos;
                    Vec2 dir = towardCaster.SqrLength > 1e-4f ? towardCaster.Normalized : new Vec2(-1f, 0f);
                    Vec2 dest = target.Pos + dir * Math.Max(0.8f, caster.Radius + target.Radius + 0.2f);
                    if (caster.IsEffectivelyFlying)
                    {
                        resolvedPoint = ClampToWorld(dest);
                        return true;
                    }
                    if (!Grid.TryNearestWalkable(dest, out Vec2 landPos, 12)) return false;
                    resolvedPoint = landPos;
                    return true;
                }
                case SquadAbilityKind.AreaDamage:
                case SquadAbilityKind.Reveal:
                    return IsFinite(resolvedPoint);
                default:
                    return true;
            }
        }

        internal bool IsCCBlockedByInvuln(SquadEntity target)
            => target != null && target.Faction == HumanFaction && InvulnerabilityGuard.IsInvulnerable;

        internal static bool IsCCBlockedByInvuln(SquadEntity target, SquadFaction humanFaction)
            => target != null && target.Faction == humanFaction && InvulnerabilityGuard.IsInvulnerable;

        private static bool IsOffensiveAbility(SquadAbilityKind kind)
        {
            switch (kind)
            {
                case SquadAbilityKind.Damage:
                case SquadAbilityKind.Stun:
                case SquadAbilityKind.AreaDamage:
                case SquadAbilityKind.Slow:
                case SquadAbilityKind.ArmorShred:
                case SquadAbilityKind.Silence:
                case SquadAbilityKind.Taunt:
                case SquadAbilityKind.Ensnare:
                case SquadAbilityKind.Dispel:
                case SquadAbilityKind.ManaBurn:
                case SquadAbilityKind.BlinkStrike:
                case SquadAbilityKind.PoisonDoT:
                case SquadAbilityKind.GravityPull:
                case SquadAbilityKind.SuicideDetonate:
                    return true;
                default:
                    return false;
            }
        }

        private static void BreakCloakIfOffensive(SquadEntity caster, SquadAbilityDef a, SquadEntity target)
        {
            if (caster == null || a == null || !IsOffensiveAbility(a.Kind)) return;
            // BlinkStrike para ponto vazio (fuga) e Dispel apenas em aliado preservam furtividade.
            if (a.Kind == SquadAbilityKind.BlinkStrike && target == null) return;
            if (a.Kind == SquadAbilityKind.Dispel && target != null && target.Faction == caster.Faction) return;
            if (caster.Unit != null && (caster.Unit.StartsCloaked || (caster.Tags & SquadUnitTags.Cloaked) != 0))
                caster.CloakDelayTimer = Math.Max(caster.CloakDelayTimer, 1.5f);
        }

        private bool ExecuteCast(SquadEntity hero, int slot, SquadEntity target, Vec2 point)
        {
            var a = hero.Hero.Abilities[slot];
            if (!ValidateAbilityExecution(hero, a, target, point, out Vec2 resolvedPoint))
                return false;
            hero.Mana -= a.ManaCost;
            hero.AbilityCooldowns[slot] = a.Cooldown;
            float scale = SquadCombatRules.ComputeAbilityPowerScale(hero.Level);
            int power = (int)Math.Round(a.Power * scale);
            Vec2 at = target != null ? target.Pos : resolvedPoint;
            Emit(new SquadEvent { Type = SquadEventType.Cast, SourceId = hero.Id, TargetId = target?.Id ?? 0, Point = at, Text = a.SkillId, Amount = slot, Faction = hero.Faction, AbilityKind = a.Kind });
            ApplyAbilityEffect(hero, a, target, resolvedPoint, power, scale, isHeroCast: true);
            return true;
        }

        public static float GetAbilityDuration(SquadAbilityDef a, float fallback)
            => a != null && a.DurationSeconds > 0f ? a.DurationSeconds : (a != null && a.Duration > 0f ? a.Duration : fallback);

        private bool ApplyAbilityEffect(SquadEntity caster, SquadAbilityDef a, SquadEntity target, Vec2 point, int power, float scale, bool isHeroCast)
        {
            bool applied = ApplyAbilityEffectCore(caster, a, target, point, power, scale, isHeroCast);
            if (applied) BreakCloakIfOffensive(caster, a, target);
            return applied;
        }

        private bool ApplyAbilityEffectCore(SquadEntity caster, SquadAbilityDef a, SquadEntity target, Vec2 point, int power, float scale, bool isHeroCast)
        {
            switch (a.Kind)
            {
                case SquadAbilityKind.Damage:
                    if (target == null || !target.Alive || !AreEnemies(caster.Faction, target.Faction) || !CanHitDomain(caster, target) || target.IsMagicImmune)
                        return false;
                    ApplySpellDamage(caster, target, power, a.BonusVsTags);
                    return true;
                case SquadAbilityKind.Stun:
                    if (target == null || !target.Alive || !AreEnemies(caster.Faction, target.Faction) || !CanHitDomain(caster, target) || target.IsMagicImmune)
                        return false;
                    ApplySpellDamage(caster, target, (int)(power * (isHeroCast ? 0.6f : 0.65f)), a.BonusVsTags);
                    float stunDur = GetAbilityDuration(a, 1.5f);
                    if (target.Alive && !target.IsMagicImmune && !IsCCBlockedByInvuln(target))
                        target.StunTimer = Math.Max(target.StunTimer, isHeroCast ? stunDur : Math.Max(0.8f, stunDur));
                    return true;
                case SquadAbilityKind.AreaDamage:
                {
                    float rad = isHeroCast ? Math.Max(1.5f, a.Radius) : Math.Max(2f, a.Radius);
                    foreach (var e in Snapshot())
                        if (e.Alive && !e.IsResource && AreEnemies(caster.Faction, e.Faction) && CanHitDomain(caster, e) && !e.IsMagicImmune && Vec2.Distance(e.Pos, point) <= rad + e.Radius)
                            ApplySpellDamage(caster, e, e.IsBuilding ? (isHeroCast ? power / 2 : (int)(power * 0.6f)) : power, a.BonusVsTags);
                    return true;
                }
                case SquadAbilityKind.Heal:
                {
                    int bonusPct = caster.Faction != SquadFaction.Neutral ? Player(caster.Faction).SumEffect(SquadUpgradeEffect.CasterPower) : 0;
                    float healAmt = power * (1f + bonusPct / 100f);
                    Vec2 healCenter = target != null ? target.Pos : point;
                    float hrad = isHeroCast ? Math.Max(2f, a.Radius) : Math.Max(3.5f, a.Radius);
                    foreach (var e in Entities)
                    {
                        if (!e.Alive || !e.IsUnitLike || e.Faction != caster.Faction) continue;
                        if (a.TargetTags != SquadUnitTags.None && (e.Tags & a.TargetTags) == 0) continue;
                        if (Vec2.Distance(e.Pos, healCenter) <= hrad)
                            e.Hp = Math.Min(e.MaxHp, e.Hp + healAmt);
                    }
                    return true;
                }
                case SquadAbilityKind.Rally:
                {
                    float rrad = isHeroCast ? a.Radius + 2f : Math.Max(4f, a.Radius);
                    float rdur = isHeroCast ? GetAbilityDuration(a, 8f) : Math.Max(3f, GetAbilityDuration(a, 8f));
                    bool validPoint = IsFinite(point) && point.SqrLength > 1e-4f;
                    Vec2 rallyCenter = target != null ? target.Pos : (validPoint ? point : caster.Pos);
                    foreach (var e in Entities)
                        if (e.Alive && e.IsUnitLike && e.Faction == caster.Faction && Vec2.Distance(e.Pos, rallyCenter) <= rrad)
                            e.RallyBuffTimer = Math.Max(e.RallyBuffTimer, rdur);
                    return true;
                }
                case SquadAbilityKind.Slow:
                {
                    float dur = GetAbilityDuration(a, 4f);
                    float slowFrac = a.EffectValue > 0f ? Math.Min(0.80f, a.EffectValue > 1f ? a.EffectValue / 100f : a.EffectValue) : 0.35f;
                    float atkSlowFrac = Math.Min(0.75f, slowFrac * 0.65f);
                    if (a.Radius >= 1.5f)
                    {
                        Vec2 center = target != null ? target.Pos : point;
                        foreach (var e in Snapshot())
                        {
                            if (!e.Alive || !e.IsUnitLike || !AreEnemies(caster.Faction, e.Faction) || !CanHitDomain(caster, e) || e.IsMagicImmune || IsCCBlockedByInvuln(e)) continue;
                            if (Vec2.Distance(e.Pos, center) > a.Radius + e.Radius) continue;
                            ApplyPairedDebuff(ref e.SlowTimer, ref e.SlowFactor, dur, slowFrac);
                            ApplyPairedDebuff(ref e.AttackSlowTimer, ref e.AttackSlowFactor, dur, atkSlowFrac);
                            if (a.Power > 0) ApplySpellDamage(caster, e, power, a.BonusVsTags);
                        }
                        return true;
                    }
                    if (target != null && target.Alive && AreEnemies(caster.Faction, target.Faction) && CanHitDomain(caster, target) && !target.IsMagicImmune)
                    {
                        if (IsCCBlockedByInvuln(target)) return true;
                        ApplyPairedDebuff(ref target.SlowTimer, ref target.SlowFactor, dur, slowFrac);
                        ApplyPairedDebuff(ref target.AttackSlowTimer, ref target.AttackSlowFactor, dur, atkSlowFrac);
                        if (a.Power > 0) ApplySpellDamage(caster, target, power, a.BonusVsTags);
                        return true;
                    }
                    return false;
                }
                case SquadAbilityKind.ArmorShred:
                {
                    float dur = GetAbilityDuration(a, 6f);
                    float shred = a.EffectValue > 0f
                        ? Math.Abs(a.EffectValue)
                        : (a.Power > 0 ? Math.Min(12f, Math.Max(2f, a.Power * 0.1f)) : 4f);
                    if (a.Radius >= 1.5f)
                    {
                        Vec2 center = target != null ? target.Pos : point;
                        foreach (var e in Snapshot())
                        {
                            if (!e.Alive || e.IsResource || !AreEnemies(caster.Faction, e.Faction) || !CanHitDomain(caster, e) || e.IsMagicImmune || IsCCBlockedByInvuln(e)) continue;
                            if (Vec2.Distance(e.Pos, center) > a.Radius + e.Radius) continue;
                            ApplyPairedDebuff(ref e.ArmorShredTimer, ref e.ArmorShredAmount, dur, shred);
                            if (a.Power > 0 && a.EffectValue > 0f) ApplySpellDamage(caster, e, power, a.BonusVsTags);
                        }
                        return true;
                    }
                    if (target != null && target.Alive && !target.IsResource && AreEnemies(caster.Faction, target.Faction) && CanHitDomain(caster, target) && !target.IsMagicImmune)
                    {
                        if (IsCCBlockedByInvuln(target)) return true;
                        ApplyPairedDebuff(ref target.ArmorShredTimer, ref target.ArmorShredAmount, dur, shred);
                        if (a.Power > 0 && a.EffectValue > 0f) ApplySpellDamage(caster, target, power, a.BonusVsTags);
                        return true;
                    }
                    return false;
                }
                case SquadAbilityKind.Silence:
                {
                    float dur = GetAbilityDuration(a, 3.5f);
                    if (a.Radius >= 1.5f)
                    {
                        Vec2 center = target != null ? target.Pos : point;
                        foreach (var e in Snapshot())
                        {
                            if (!e.Alive || !e.IsUnitLike || !AreEnemies(caster.Faction, e.Faction) || !CanHitDomain(caster, e) || e.IsMagicImmune || IsCCBlockedByInvuln(e)) continue;
                            if (Vec2.Distance(e.Pos, center) > a.Radius + e.Radius) continue;
                            e.SilenceTimer = Math.Max(e.SilenceTimer, dur);
                            if (a.Power > 0) ApplySpellDamage(caster, e, power, a.BonusVsTags);
                        }
                        return true;
                    }
                    if (target != null && target.Alive && AreEnemies(caster.Faction, target.Faction) && CanHitDomain(caster, target) && !target.IsMagicImmune)
                    {
                        if (IsCCBlockedByInvuln(target)) return true;
                        target.SilenceTimer = Math.Max(target.SilenceTimer, dur);
                        if (a.Power > 0) ApplySpellDamage(caster, target, power, a.BonusVsTags);
                        return true;
                    }
                    return false;
                }
                case SquadAbilityKind.Shield:
                {
                    float dur = GetAbilityDuration(a, 8f);
                    float shieldAmt = a.EffectValue > 0f ? a.EffectValue * scale : Math.Max(40f, power);
                    Vec2 center = target != null ? target.Pos : point;
                    if (a.IsAura || (target == null && a.Radius >= 2f))
                    {
                        float srad = Math.Max(3f, a.Radius);
                        foreach (var e in Entities)
                        {
                            if (!e.Alive || !e.IsUnitLike || e.Faction != caster.Faction) continue;
                            if (Vec2.Distance(e.Pos, center) > srad) continue;
                            ApplyPairedDebuff(ref e.ShieldTimer, ref e.ShieldHp, dur, shieldAmt);
                        }
                    }
                    else
                    {
                        var recipient = target != null && target.Alive && target.Faction == caster.Faction ? target : caster;
                        ApplyPairedDebuff(ref recipient.ShieldTimer, ref recipient.ShieldHp, dur, shieldAmt);
                    }
                    return true;
                }
                case SquadAbilityKind.Taunt:
                {
                    float dur = GetAbilityDuration(a, 3.0f);
                    float rad = Math.Max(6.5f, a.Radius);
                    foreach (var e in Entities)
                    {
                        if (!e.Alive || !e.IsUnitLike || !AreEnemies(caster.Faction, e.Faction)) continue;
                        if (!CanHitDomain(caster, e) || e.IsMagicImmune || IsCCBlockedByInvuln(e)) continue;
                        if (e.IsHero || (e.Tags & SquadUnitTags.Heroic) != 0) continue;
                        if (DistanceEdge(caster, e) > rad) continue;
                        e.TauntTargetId = caster.Id;
                        e.TauntTimer = Math.Max(e.TauntTimer, dur);
                        e.TargetId = caster.Id;
                    }
                    return true;
                }
                case SquadAbilityKind.Ensnare:
                {
                    float dur = GetAbilityDuration(a, 4.5f);
                    if (a.Radius >= 1.5f)
                    {
                        Vec2 center = target != null ? target.Pos : point;
                        foreach (var e in Snapshot())
                        {
                            if (!e.Alive || !e.IsUnitLike || !AreEnemies(caster.Faction, e.Faction)) continue;
                            if (!CanHitDomain(caster, e) || e.IsMagicImmune || IsCCBlockedByInvuln(e)) continue;
                            if (e.EffectiveAltitudeLayer == SquadAltitudeLayer.Cosmic) continue;
                            if (Vec2.Distance(e.Pos, center) > a.Radius + e.Radius) continue;
                            e.EnsnareTimer = Math.Max(e.EnsnareTimer, dur);
                            e.Path.Clear();
                            e.Velocity = Vec2.Zero;
                            if (a.Power > 0) ApplySpellDamage(caster, e, power, a.BonusVsTags);
                        }
                        return true;
                    }
                    if (target != null && target.Alive && AreEnemies(caster.Faction, target.Faction) && CanHitDomain(caster, target) && !target.IsMagicImmune && target.EffectiveAltitudeLayer != SquadAltitudeLayer.Cosmic)
                    {
                        if (IsCCBlockedByInvuln(target)) return true;
                        target.EnsnareTimer = Math.Max(target.EnsnareTimer, dur);
                        target.Path.Clear();
                        target.Velocity = Vec2.Zero;
                        if (a.Power > 0) ApplySpellDamage(caster, target, power, a.BonusVsTags);
                        return true;
                    }
                    return false;
                }
                case SquadAbilityKind.Reveal:
                {
                    float dur = GetAbilityDuration(a, 8f);
                    float rad = Math.Max(10f, a.Radius);
                    Vec2 center = target != null ? target.Pos : point;
                    if (caster.Faction != SquadFaction.Neutral)
                    {
                        Fog.Reveal(caster.Faction, center, rad);
                        if (dur > 0f) _revealZones.Add((center.X, center.Z, rad, dur, caster.Faction));
                    }
                    foreach (var e in Entities)
                    {
                        if (!e.Alive || !e.IsUnitLike || !AreEnemies(caster.Faction, e.Faction)) continue;
                        if (Vec2.Distance(e.Pos, center) <= rad + e.Radius)
                            e.RevealedTimer = Math.Max(e.RevealedTimer, dur);
                    }
                    return true;
                }
                case SquadAbilityKind.Dispel:
                {
                    Vec2 center = target != null ? target.Pos : point;
                    float rad = a.Radius >= 1.0f ? a.Radius : 0f;
                    if (rad <= 0f && (target == null || !target.Alive || !target.IsUnitLike)) return false;
                    var list = Snapshot();
                    for (int i = 0; i < list.Count; i++)
                    {
                        var e = list[i];
                        if (!e.Alive || !e.IsUnitLike) continue;
                        if (rad > 0f)
                        {
                            if (Vec2.Distance(e.Pos, center) > rad + e.Radius) continue;
                        }
                        else if (e != target)
                        {
                            continue;
                        }
                        if (AreEnemies(caster.Faction, e.Faction))
                        {
                            if (!CanHitDomain(caster, e) || e.IsMagicImmune) continue;
                            if (IsCCBlockedByInvuln(e)) continue;
                            e.RallyBuffTimer = 0f;
                            e.ShieldHp = 0f;
                            e.ShieldTimer = 0f;
                            e.StimpackTimer = 0f;
                            if (e.IsSummoned || (e.Tags & SquadUnitTags.Summoned) != 0)
                            {
                                int summonBonus = Math.Max(100, Math.Max(power, (int)Math.Round(a.EffectValue * scale)));
                                ApplySpellDamage(caster, e, summonBonus, a.BonusVsTags);
                            }
                        }
                        else if (e.Faction == caster.Faction)
                        {
                            e.StunTimer = 0f;
                            e.SlowTimer = 0f;
                            e.SlowFactor = 0f;
                            e.AttackSlowTimer = 0f;
                            e.AttackSlowFactor = 0f;
                            e.ArmorShredTimer = 0f;
                            e.ArmorShredAmount = 0f;
                            e.SilenceTimer = 0f;
                            e.PoisonTimer = 0f;
                            e.PoisonDps = 0f;
                            e.PoisonSourceId = 0;
                            _poisonAccum.Remove(e.Id);
                            _poisonSourceFaction.Remove(e.Id);
                            e.EnsnareTimer = 0f;
                            e.GravityPulledTimer = 0f;
                            e.TauntTimer = 0f;
                            e.TauntTargetId = 0;
                        }
                    }
                    return true;
                }
                case SquadAbilityKind.ManaBurn:
                    if (target == null || !target.Alive || target.IsResource || !AreEnemies(caster.Faction, target.Faction) || !CanHitDomain(caster, target) || target.IsMagicImmune)
                        return false;
                    if (IsCCBlockedByInvuln(target)) return true;
                    {
                        float burnCap = a.EffectValue > 0f ? a.EffectValue * scale : Math.Max(20f, power);
                        float burned = Math.Min(target.Mana, burnCap);
                        target.Mana = Math.Max(0f, target.Mana - burned);
                        int burnDmg = (int)Math.Round(burned);
                        if (burnDmg > 0) ApplySpellDamage(caster, target, burnDmg, a.BonusVsTags);
                    }
                    return true;
                case SquadAbilityKind.Summon:
                {
                    if (string.IsNullOrEmpty(a.SummonUnitId)) return false;
                    var sDef = SquadCatalog.Unit(a.SummonUnitId);
                    if (sDef == null) return false;
                    int count = Math.Max(1, a.SummonCount);
                    float life = GetAbilityDuration(a, 25f);
                    Vec2 basePos = ClampToAbilityRange(caster.Pos, point, a.Range > 0f ? a.Range : 3f);
                    for (int i = 0; i < count; i++)
                    {
                        float ang = (float)(i * Math.PI * 2.0 / Math.Max(1, count));
                        Vec2 offset = new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * 1.6f;
                        var su = SpawnUnitDef(sDef, caster.Faction, basePos + offset, SquadEntityKind.Unit, null);
                        su.IsSummoned = true;
                        su.SummonLifeTimer = life;
                        if (caster.TargetId != 0) su.TargetId = caster.TargetId;
                    }
                    RecomputeSupply();
                    return true;
                }
                case SquadAbilityKind.BlinkStrike:
                {
                    if (caster.EnsnareTimer > 0f) return false;
                    if (target == null || !target.Alive || !AreEnemies(caster.Faction, target.Faction))
                    {
                        if (!IsFinite(point)) return false;
                        Vec2 clamped = a.Range > 0f ? ClampToAbilityRange(caster.Pos, point, Math.Max(1.5f, a.Range)) : point;
                        Vec2 blinkPos = clamped;
                        if (caster.IsEffectivelyFlying) blinkPos = ClampToWorld(clamped);
                        else if (!Grid.TryNearestWalkable(clamped, out blinkPos, 12)) return false;
                        caster.Pos = blinkPos;
                        caster.Path.Clear();
                        caster.Velocity = Vec2.Zero;
                        return true;
                    }
                    if (!CanHitDomain(caster, target) || !IsVisibleTo(caster.Faction, target) || target.IsMagicImmune) return false;
                    Vec2 towardCaster = caster.Pos - target.Pos;
                    Vec2 dir = towardCaster.SqrLength > 1e-4f ? towardCaster.Normalized : new Vec2(-1f, 0f);
                    Vec2 dest = target.Pos + dir * Math.Max(0.8f, caster.Radius + target.Radius + 0.2f);
                    Vec2 landPos = dest;
                    if (caster.IsEffectivelyFlying) landPos = ClampToWorld(dest);
                    else if (!Grid.TryNearestWalkable(dest, out landPos, 12)) return false;
                    caster.Pos = landPos;
                    caster.Path.Clear();
                    caster.Velocity = Vec2.Zero;
                    Face(caster, target.Pos);
                    caster.TargetId = target.Id;
                    ApplySpellDamage(caster, target, Math.Max(1, power), a.BonusVsTags);
                    return true;
                }
                case SquadAbilityKind.SuicideDetonate:
                    ExecuteSuicideDetonate(caster, a, power, scale);
                    return true;
                case SquadAbilityKind.SiegeToggle:
                    caster.SiegeModeActive = !caster.SiegeModeActive;
                    if (caster.SiegeModeActive)
                    {
                        if (caster.Order.Type == SquadOrderType.Build) RefundBuildOrder(caster.Faction, caster.Order);
                        foreach (var q in caster.Queue) if (q.Type == SquadOrderType.Build) RefundBuildOrder(caster.Faction, q);
                        caster.Queue.Clear();
                        if (caster.Order.Type != SquadOrderType.Cast) caster.Order = SquadOrder.Hold();
                        caster.Path.Clear();
                        caster.PathIndex = 0;
                        caster.Velocity = Vec2.Zero;
                        _siegeDeployTimer[caster.Id] = SiegeDeploySeconds;
                    }
                    else
                    {
                        _siegeDeployTimer.Remove(caster.Id);
                    }
                    return true;
                case SquadAbilityKind.PoisonDoT:
                {
                    float dur = GetAbilityDuration(a, 6f);
                    float dps = a.EffectValue > 0f ? a.EffectValue * scale : Math.Max(4f, power / Math.Max(1f, dur));
                    if (a.Radius >= 1.5f)
                    {
                        Vec2 center = target != null ? target.Pos : point;
                        foreach (var e in Snapshot())
                        {
                            if (!e.Alive || !e.IsUnitLike || !AreEnemies(caster.Faction, e.Faction) || !CanHitDomain(caster, e) || e.IsMagicImmune || IsCCBlockedByInvuln(e)) continue;
                            if (Vec2.Distance(e.Pos, center) > a.Radius + e.Radius) continue;
                            if (ApplyPairedPoison(e, dur, dps, caster.Id))
                            {
                                if (caster.Faction != SquadFaction.Neutral) _poisonSourceFaction[e.Id] = caster.Faction;
                                else _poisonSourceFaction.Remove(e.Id);
                            }
                            if (a.Power > 0 && a.EffectValue > 0f) ApplySpellDamage(caster, e, power, a.BonusVsTags);
                        }
                        return true;
                    }
                    if (target != null && target.Alive && AreEnemies(caster.Faction, target.Faction) && CanHitDomain(caster, target) && !target.IsMagicImmune)
                    {
                        if (IsCCBlockedByInvuln(target)) return true;
                        if (ApplyPairedPoison(target, dur, dps, caster.Id))
                        {
                            if (caster.Faction != SquadFaction.Neutral) _poisonSourceFaction[target.Id] = caster.Faction;
                            else _poisonSourceFaction.Remove(target.Id);
                        }
                        if (a.Power > 0 && a.EffectValue > 0f) ApplySpellDamage(caster, target, power, a.BonusVsTags);
                        return true;
                    }
                    return false;
                }
                case SquadAbilityKind.Stimpack:
                {
                    float dur = GetAbilityDuration(a, 8f);
                    float hpCost = Math.Max(0f, Math.Min(caster.Hp - 1f, caster.Hp * 0.10f));
                    caster.Hp -= hpCost;
                    caster.StimpackTimer = Math.Max(caster.StimpackTimer, dur);
                    return true;
                }
                case SquadAbilityKind.GravityPull:
                {
                    float dur = GetAbilityDuration(a, 5.5f);
                    float slowFrac = a.EffectValue > 0f ? Math.Min(0.80f, a.EffectValue > 1f ? a.EffectValue / 100f : a.EffectValue) : 0f;
                    if (a.Radius >= 1.5f)
                    {
                        Vec2 center = target != null ? target.Pos : point;
                        foreach (var e in Snapshot())
                        {
                            if (!e.Alive || !e.IsUnitLike || !AreEnemies(caster.Faction, e.Faction) || e.IsMagicImmune || IsCCBlockedByInvuln(e)) continue;
                            if (Vec2.Distance(e.Pos, center) > a.Radius + e.Radius) continue;
                            e.GravityPulledTimer = Math.Max(e.GravityPulledTimer, dur);
                            if (slowFrac > 0f) ApplyPairedDebuff(ref e.SlowTimer, ref e.SlowFactor, dur, slowFrac);
                            if (a.Power > 0) ApplySpellDamage(caster, e, power, a.BonusVsTags);
                        }
                        return true;
                    }
                    if (target != null && target.Alive && target.IsUnitLike && AreEnemies(caster.Faction, target.Faction) && !target.IsMagicImmune)
                    {
                        if (IsCCBlockedByInvuln(target)) return true;
                        target.GravityPulledTimer = Math.Max(target.GravityPulledTimer, dur);
                        if (slowFrac > 0f) ApplyPairedDebuff(ref target.SlowTimer, ref target.SlowFactor, dur, slowFrac);
                        if (a.Power > 0) ApplySpellDamage(caster, target, power, a.BonusVsTags);
                        return true;
                    }
                    return false;
                }
            }
            return false;
        }

        private void ExecuteSuicideDetonate(SquadEntity caster, SquadAbilityDef a, int power, float scale)
        {
            float rad = Math.Max(2.0f, a.Radius);
            int raw = Math.Max(1, power > 0 ? power : (int)Math.Round(a.EffectValue * scale));

            bool isEmp;
            bool isAcid;
            bool isStun;
            if (a.SuicideEffects != SquadSuicideEffectFlags.None)
            {
                isEmp = (a.SuicideEffects & SquadSuicideEffectFlags.Emp) != 0;
                isAcid = (a.SuicideEffects & SquadSuicideEffectFlags.AcidShred) != 0;
                isStun = (a.SuicideEffects & SquadSuicideEffectFlags.Stun) != 0;
            }
            else
            {
                // Fallback estruturado (sem heuristica de substrings PT/EN) ate o catalogo definir SuicideEffects explicitamente.
                isEmp = false;
                isAcid = false;
                isStun = false;
                if ((a.TargetTags & (SquadUnitTags.Psionic | SquadUnitTags.Mechanical)) != 0
                    || (a.BonusVsTags & SquadUnitTags.Mechanical) != 0
                    || a.EffectValue >= 20f)
                {
                    isEmp = true;
                    isStun = true;
                }
                else if (a.EffectValue > 0f && a.EffectValue <= 12f)
                {
                    isAcid = true;
                }
                if (a.Duration > 0f || a.DurationSeconds > 0f)
                    isStun = true;
            }

            float dur = GetAbilityDuration(a, 0f);
            var bonusTags = a.BonusVsTags != SquadUnitTags.None
                ? a.BonusVsTags
                : (caster.Unit != null ? caster.Unit.BonusVsTags : SquadUnitTags.None);
            int bonusDmg = caster.Unit != null ? caster.Unit.BonusDamageAmount : 0;
            var atkType = caster.Unit != null ? caster.Unit.AttackType : SquadAttackType.Spell;

            foreach (var e in Snapshot())
            {
                if (e == caster || !e.Alive || e.IsResource || !AreEnemies(caster.Faction, e.Faction)) continue;
                if (!CanHitDomain(caster, e)) continue;
                if (Vec2.Distance(e.Pos, caster.Pos) > rad + e.Radius) continue;

                // ResolveDamageWithTags bloqueia apenas Magic/Spell contra MagicImmune; explosoes fisicas atravessam.
                float resist = e.Unit != null ? e.Unit.SpellResistanceFactor : 1f;
                int dmg = SquadCombatRules.ResolveDamageWithTags(raw, atkType, ArmorTypeOf(e), EffectiveArmor(e), e.Tags, bonusDmg, bonusTags, e.IsMagicImmune, resist);
                if (dmg > 0) DealDamage(caster, e, dmg);
                if (!e.Alive || e.IsMagicImmune || IsCCBlockedByInvuln(e)) continue;

                if (isAcid && (dur > 0f || a.EffectValue > 0f))
                {
                    float shredDur = dur > 0f ? dur : 5f;
                    float shredAmt = a.EffectValue > 0f ? Math.Abs(a.EffectValue) : 4f;
                    ApplyPairedDebuff(ref e.ArmorShredTimer, ref e.ArmorShredAmount, shredDur, shredAmt);
                }
                if (isEmp)
                {
                    float drain = Math.Min(e.Mana, Math.Max(30f, a.EffectValue > 0f ? a.EffectValue : 50f));
                    e.Mana = Math.Max(0f, e.Mana - drain);
                }
                if (isStun && (dur > 0f || isEmp))
                {
                    e.StunTimer = Math.Max(e.StunTimer, dur > 0f ? dur : 1.5f);
                }
            }

            SelfDestruct(caster);
        }

        private void SelfDestruct(SquadEntity e)
        {
            if (e == null || !e.Alive) return;
            e.Hp = 0f;
            Emit(new SquadEvent { Type = SquadEventType.Died, SourceId = e.Id, TargetId = 0, Point = e.Pos, Faction = e.Faction });
            if (e.Faction != SquadFaction.Neutral) Player(e.Faction).Losses++;
            RemoveNonHeroEntity(e, null);
        }

        private void ExpireSummon(SquadEntity e)
        {
            if (e == null || !e.Alive) return;
            e.Hp = 0f;
            Emit(new SquadEvent { Type = SquadEventType.Died, SourceId = e.Id, TargetId = 0, Point = e.Pos, Faction = e.Faction });
            RemoveNonHeroEntity(e, null);
        }

        private void RemoveNonHeroEntity(SquadEntity t, SquadEntity killer)
        {
            if (t.IsCreep)
            {
                var camp = Camps.Find(c => c.Id == t.CampId);
                if (camp != null)
                {
                    camp.Members.Remove(t.Id);
                    if (camp.Members.Count == 0 && !camp.Cleared)
                    {
                        camp.Cleared = true;
                        Alert(killer?.Faction ?? HumanFaction, "Acampamento limpo: " + camp.NamePt, camp.Center);
                    }
                }
            }
            Entities.Remove(t);
            _byId.Remove(t.Id);
            _poisonAccum.Remove(t.Id);
            _siegeDeployTimer.Remove(t.Id);
            _buildProgressAnchor.Remove(t.Id);
            _buildProgressTime.Remove(t.Id);
            _repairMinAccumByEntity.Remove(t.Id);
            _repairMetAccumByEntity.Remove(t.Id);
            RemoveLastKnownBuilding(t.Id);
            _idleLeashAnchor.Remove(t.Id);
            _unreachableGoalRetries.Remove(t.Id);
            _lastUnreachableGoal.Remove(t.Id);
            _moveStuckState.Remove(t.Id);
            _poisonSourceFaction.Remove(t.Id);
            _detectorCacheDirty = true;
            RecomputeSupply();
        }

        public bool CanHitDomain(SquadEntity attacker, SquadEntity target)
            => SquadUnitAutocastAi.CanHitDomain(attacker, target);

        private void ApplySpellDamage(SquadEntity src, SquadEntity t, int power, SquadUnitTags bonusVsTags = SquadUnitTags.None)
        {
            if (t == null || !t.Alive || t.IsResource) return;
            int bonus = (bonusVsTags != SquadUnitTags.None && (t.Tags & bonusVsTags) != 0) ? (int)Math.Round(power * 0.4f) : 0;
            float resist = t.Unit != null ? t.Unit.SpellResistanceFactor : 1f;
            int dmg = SquadCombatRules.ResolveDamageWithTags(
                power,
                SquadAttackType.Spell,
                ArmorTypeOf(t),
                EffectiveArmor(t) * 0.5f,
                t.Tags,
                bonus,
                bonusVsTags,
                t.IsMagicImmune,
                resist);
            if (dmg > 0) DealDamage(src, t, dmg);
        }

        // ── Relés Táticos, Ataque Orbital e Relatório da Partida ────────

        private static bool IsPriorityTacticalEvent(SquadTacticalEventType type)
            => type == SquadTacticalEventType.RelayCaptured
            || type == SquadTacticalEventType.OrbitalStrikeImpact
            || type == SquadTacticalEventType.BiomeHazardStrike;

        public void EmitTactical(SquadTacticalEvent ev)
        {
            ev.Time = Time;
            ev.Seq = ++_nextTacticalEventSeq;
            if (TacticalEvents.Count < 2000)
            {
                TacticalEvents.Add(ev);
                return;
            }
            if (!IsPriorityTacticalEvent(ev.Type)) return;
            int evictIdx = -1;
            for (int i = 0; i < TacticalEvents.Count; i++)
            {
                if (!IsPriorityTacticalEvent(TacticalEvents[i].Type))
                {
                    evictIdx = i;
                    break;
                }
            }
            if (evictIdx >= 0) TacticalEvents.RemoveAt(evictIdx);
            else TacticalEvents.RemoveAt(0);
            TacticalEvents.Add(ev);
        }

        internal bool TryRecordUniqueGeneralDefeat(SquadFaction killerFaction, SquadEntity hero)
        {
            if (hero == null || !hero.IsHero || !AreEnemies(killerFaction, hero.Faction)) return false;
            string generalId = !string.IsNullOrEmpty(hero.DefId)
                ? hero.DefId
                : (!string.IsNullOrEmpty(hero.Hero?.HeroId) ? hero.Hero.HeroId : $"entity:{hero.Id}");
            string key = $"{(int)killerFaction}:{generalId}";
            if (!_defeatedUniqueGeneralIds.Add(key)) return false;
            GeneralsDefeated[(int)killerFaction]++;
            return true;
        }

        private int ResolveUniqueGeneralsDefeated(int factionIdx)
        {
            string prefix = $"{factionIdx}:";
            int uniqueCount = 0;
            foreach (var k in _defeatedUniqueGeneralIds)
                if (k != null && k.StartsWith(prefix, StringComparison.Ordinal)) uniqueCount++;
            return uniqueCount > 0 ? uniqueCount : Math.Max(0, GeneralsDefeated[factionIdx]);
        }

        internal void ResyncOrbitalCooldownForRelays(SquadFaction faction)
        {
            if (faction == SquadFaction.Neutral) return;
            int idx = (int)faction;
            float maxCd = GetOrbitalStrikeCooldownForFaction(faction);
            if (OrbitalStrikeCooldowns[idx] > maxCd)
                OrbitalStrikeCooldowns[idx] = maxCd;
        }

        public SquadControlRelay AddControlRelay(string namePt, Vec2 pos, float captureRadius = 8.5f)
        {
            var safePos = Grid.NearestWalkable(pos, 18);
            var relay = new SquadControlRelay
            {
                Id = Relays.Count + 1,
                NamePt = string.IsNullOrWhiteSpace(namePt) ? $"Relé Tático {Relays.Count + 1}" : namePt,
                Pos = safePos,
                Owner = SquadFaction.Neutral,
                CaptureProgress01 = 0f,
                CapturingFaction = SquadFaction.Neutral,
                CaptureRadius = Math.Max(4f, captureRadius)
            };
            Relays.Add(relay);
            return relay;
        }

        public int CountRelaysOwnedBy(SquadFaction faction)
        {
            if (faction == SquadFaction.Neutral) return 0;
            int count = 0;
            for (int i = 0; i < Relays.Count; i++)
                if (Relays[i] != null && Relays[i].Owner == faction) count++;
            return count;
        }

        /// <summary>Controlar 1+ Relés Táticos concede +25% de geração passiva de recursos.</summary>
        public float GetPassiveIncomeBonusMultiplier(SquadFaction faction)
        {
            return CountRelaysOwnedBy(faction) >= 1 ? 1f + RelaySinglePassiveBonus : 1f;
        }

        /// <summary>Cooldown efetivo do Ataque Orbital (60s base; -30% ao controlar 2 Relés Táticos).</summary>
        public float GetOrbitalStrikeCooldownForFaction(SquadFaction faction)
        {
            return CountRelaysOwnedBy(faction) >= 2
                ? OrbitalStrikeBaseCooldownSeconds * RelayDualOrbitalCooldownFactor
                : OrbitalStrikeBaseCooldownSeconds;
        }

        public float GetOrbitalStrikeCooldownRemaining(SquadFaction faction)
        {
            if (faction == SquadFaction.Neutral) return OrbitalStrikeBaseCooldownSeconds;
            return Math.Max(0f, OrbitalStrikeCooldowns[(int)faction]);
        }

        public void ConfigureConquestOrbitalRules(
            float initialCooldown = DefaultConquestOrbitalInitialCooldown,
            int costMinerals = DefaultConquestOrbitalCostMinerals,
            int costMetals = DefaultConquestOrbitalCostMetals,
            bool requireVisible = false)
        {
            OrbitalStrikeCostMinerals = Math.Max(0, costMinerals);
            OrbitalStrikeCostMetals = Math.Max(0, costMetals);
            OrbitalStrikeRequiresVisible = requireVisible;
            float cd = float.IsNaN(initialCooldown) || float.IsInfinity(initialCooldown) ? 0f : Math.Max(0f, initialCooldown);
            OrbitalStrikeCooldowns[1] = Math.Min(cd, GetOrbitalStrikeCooldownForFaction(SquadFaction.Expedition));
            OrbitalStrikeCooldowns[2] = Math.Min(cd, GetOrbitalStrikeCooldownForFaction(SquadFaction.Void));
            if (!_conquestOrbitalInitialized)
            {
                if (IsPlanetaryConquestMode) UpkeepEnabled = true;
                _conquestOrbitalInitialized = true;
            }
        }

        private void EnsureConquestOrbitalRulesInitialized()
        {
            if (_conquestOrbitalInitialized) return;
            if (IsPlanetaryConquestMode && Time <= 0.0001f)
                ConfigureConquestOrbitalRules();
        }

        public bool Surrender(SquadFaction faction)
        {
            if (IsOver || faction == SquadFaction.Neutral) return false;
            Players[(int)faction].Defeated = true;
            IsOver = true;
            IsSurrender = true;
            IsDraw = false;
            Winner = faction == SquadFaction.Expedition ? SquadFaction.Void : SquadFaction.Expedition;
            PendingOrbitalStrikes.Clear();
            ClearActiveHazardTelegraphs();
            BiomeHazardTelegraphPos = Vec2.Zero;
            Emit(new SquadEvent
            {
                Type = Winner == HumanFaction ? SquadEventType.Victory : SquadEventType.Defeat,
                Faction = Winner,
                Text = "surrender"
            });
            return true;
        }

        public bool CanCallOrbitalStrike(SquadFaction faction)
        {
            EnsureConquestOrbitalRulesInitialized();
            if (IsOver || faction == SquadFaction.Neutral) return false;
            var p = Players[(int)faction];
            if (p.Defeated) return false;
            if (OrbitalStrikeCooldowns[(int)faction] > 0.001f) return false;
            if (p.Minerals < OrbitalStrikeCostMinerals || p.Metals < OrbitalStrikeCostMetals) return false;
            return true;
        }

        public bool TryCallOrbitalStrike(SquadFaction faction, Vec2 targetPos)
        {
            return TryCallOrbitalStrike(faction, targetPos, out _);
        }

        public bool TryCallOrbitalStrike(SquadFaction faction, Vec2 targetPos, out string reason)
        {
            EnsureConquestOrbitalRulesInitialized();
            if (IsOver)
            {
                reason = "Partida já encerrada.";
                return false;
            }
            if (faction == SquadFaction.Neutral)
            {
                reason = "Facção inválida para Ataque Orbital.";
                return false;
            }
            if (!IsFinite(targetPos))
            {
                reason = "Coordenada inválida para Ataque Orbital.";
                return false;
            }
            var p = Players[(int)faction];
            if (p.Defeated)
            {
                reason = "Facção derrotada.";
                return false;
            }
            float rem = OrbitalStrikeCooldowns[(int)faction];
            if (rem > 0.001f)
            {
                reason = $"Ataque Orbital em recarga ({rem:0.0}s).";
                return false;
            }
            if (p.Minerals < OrbitalStrikeCostMinerals)
            {
                reason = SquadCommandResultText.Pt(SquadCommandResult.NotEnoughMinerals);
                return false;
            }
            if (p.Metals < OrbitalStrikeCostMetals)
            {
                reason = SquadCommandResultText.Pt(SquadCommandResult.NotEnoughMetals);
                return false;
            }

            Vec2 clamped = ClampToWorld(targetPos);
            if (FogEnabled)
            {
                int tx = Grid.TileX(clamped.X), tz = Grid.TileZ(clamped.Z);
                bool validFog = OrbitalStrikeRequiresVisible
                    ? Fog.IsVisible(faction, tx, tz)
                    : Fog.IsExplored(faction, tx, tz);
                if (!validFog)
                {
                    reason = OrbitalStrikeRequiresVisible
                        ? "Alvo fora da linha de visão atual."
                        : "Alvo fora da área explorada.";
                    return false;
                }
            }

            p.Minerals -= OrbitalStrikeCostMinerals;
            p.Metals -= OrbitalStrikeCostMetals;
            float cd = GetOrbitalStrikeCooldownForFaction(faction);
            OrbitalStrikeCooldowns[(int)faction] = cd;

            PendingOrbitalStrikes.Add(new SquadPendingOrbitalStrike
            {
                Faction = faction,
                TargetPos = clamped,
                Radius = OrbitalStrikeRadius,
                Damage = OrbitalStrikeDamage,
                TimeRemaining = OrbitalStrikeTelegraphSeconds,
                TotalTelegraph = OrbitalStrikeTelegraphSeconds
            });

            EmitTactical(new SquadTacticalEvent
            {
                Type = SquadTacticalEventType.OrbitalStrikeTelegraph,
                Faction = faction,
                Point = clamped,
                Radius = OrbitalStrikeRadius,
                Amount = OrbitalStrikeDamage,
                Text = "orbital_strike_telegraph"
            });
            Emit(new SquadEvent
            {
                Type = SquadEventType.Cast,
                Faction = faction,
                Point = clamped,
                Amount = OrbitalStrikeDamage,
                Text = "orbital_strike_telegraph",
                AbilityKind = SquadAbilityKind.AreaDamage
            });
            Alert(faction, "Ataque Orbital da Nave-Mãe confirmado! Impacto em 1,8s.", clamped);
            reason = "Ataque Orbital agendado!";
            return true;
        }

        /// <summary>Constrói o relatório completo de resultado e recompensas usando a fórmula única oficial (espelhada em Server/planet_conquest.mjs).</summary>
        public SquadMatchReport BuildMatchReport(SquadFaction faction = SquadFaction.Expedition)
        {
            int f = (int)faction;
            var p = Player(faction);
            bool isDraw = IsDraw || (IsOver && Winner == SquadFaction.Neutral && !IsSurrender);
            bool won = !isDraw && faction != SquadFaction.Neutral && Winner == faction;
            bool isSurrender = IsSurrender && !won;
            int creeps = CreepsKilled[f];
            int relaysCap = RelaysCapturedCount[f];
            int relaysHeld = CountRelaysOwnedBy(faction);
            int generals = ResolveUniqueGeneralsDefeated(f);
            int troops = TroopsTrained[f];
            int danger = ActiveTheater != null ? Math.Max(1, ActiveTheater.DangerLevel) : 1;
            var rarity = ActiveTheater != null ? ActiveTheater.Rarity : PlanetDiscover.Core.Base.PlanetRarity.Common;

            bool noReward = !IsOver || faction == SquadFaction.Neutral || isDraw || (IsSurrender && !won);
            var reward = noReward
                ? default
                : PlanetDiscover.Core.Cosmos.PlanetConquestManager.ComputeBattleRewards(
                    rarity, danger, won, creeps, relaysCap, generals, troops);

            return new SquadMatchReport
            {
                PlanetId = TargetPlanetId ?? "",
                PlanetNamePt = TargetPlanetName ?? "",
                Faction = faction,
                Winner = Winner,
                Victory = won,
                IsDraw = isDraw,
                IsSurrender = isSurrender,
                DurationSeconds = Time,
                TroopsTrained = troops,
                Kills = p.Kills,
                Losses = p.Losses,
                CreepsKilled = creeps,
                RelaysCaptured = relaysCap,
                RelaysHeldAtEnd = relaysHeld,
                GeneralsDefeated = generals,
                RewardSovereigns = reward.Sovereigns,
                RewardMetals = reward.Metals,
                RewardMinerals = reward.Minerals,
                RewardOrganic = reward.Organic,
                RewardCrystalDust = reward.CrystalDust
            };
        }

        private List<SquadEntity> Snapshot() => new List<SquadEntity>(Entities);
    }

    /// <summary>Memória da última construção vista por uma facção sob névoa de guerra.</summary>
    [Serializable]
    public struct SquadLastKnownBuilding
    {
        public int Id;
        public string DefId;
        public SquadFaction Faction;
        public Vec2 Pos;
        public float Hp;
        public float MaxHp;
        public bool UnderConstruction;
        public float BuildProgress;
        public int StructureLevel;
    }

    public enum SquadTacticalEventType
    {
        RelayCaptureProgress = 0,
        RelayCaptured = 1,
        RelayNeutralized = 2,
        OrbitalStrikeTelegraph = 3,
        OrbitalStrikeImpact = 4,
        BiomeHazardTelegraph = 5,
        BiomeHazardStrike = 6
    }

    [Serializable]
    public struct SquadTacticalEvent
    {
        public SquadTacticalEventType Type;
        public SquadFaction Faction;
        public Vec2 Point;
        public float Radius;
        public int Amount;
        public int RelayId;
        public SquadBiomeHazardKind HazardKind;
        public string Text;
        public float Time;
        internal long Seq;
    }

    [Serializable]
    public sealed class SquadControlRelay
    {
        public int Id;
        public string NamePt = "Relé Tático";
        public Vec2 Pos;
        public SquadFaction Owner = SquadFaction.Neutral;
        public SquadFaction CapturingFaction = SquadFaction.Neutral;
        public float CaptureProgress01;
        public float CaptureRadius = 8.5f;
        public bool Contested;
        public bool EverCapturedByExpedition;
        public bool EverCapturedByVoid;
        public int TimesCaptured;
    }

    [Serializable]
    public struct SquadPendingOrbitalStrike
    {
        public SquadFaction Faction;
        public Vec2 TargetPos;
        public float Radius;
        public int Damage;
        public float TimeRemaining;
        public float TotalTelegraph;
    }

    [Serializable]
    public sealed class SquadMatchReport
    {
        public string PlanetId = "";
        public string PlanetNamePt = "";
        public SquadFaction Faction;
        public SquadFaction Winner;
        public bool Victory;
        public bool IsDraw;
        public bool IsSurrender;
        public float DurationSeconds;
        public int TroopsTrained;
        public int Kills;
        public int Losses;
        public int CreepsKilled;
        public int RelaysCaptured;
        public int RelaysHeldAtEnd;
        public int GeneralsDefeated;
        public int RewardSovereigns;
        public int RewardMetals;
        public int RewardMinerals;
        public int RewardOrganic;
        public int RewardCrystalDust;
    }
}
