using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;

namespace PlanetDiscover.Core.SquadBattle
{
    public enum SquadOrderType { None, Move, AttackMove, Attack, Stop, Hold, Gather, ReturnCargo, Build, Cast, Patrol, LanePush, Repair }

    [Serializable]
    public struct SquadOrder
    {
        public SquadOrderType Type;
        public Vec2 Point;
        public int TargetId;
        public string BuildingId;
        public int AbilitySlot;
        public Vec2 PatrolOrigin;
        public SquadLaneId Lane;

        public static SquadOrder Move(Vec2 p) => new SquadOrder { Type = SquadOrderType.Move, Point = p };
        public static SquadOrder AttackMove(Vec2 p) => new SquadOrder { Type = SquadOrderType.AttackMove, Point = p };
        public static SquadOrder Attack(int targetId) => new SquadOrder { Type = SquadOrderType.Attack, TargetId = targetId };
        public static SquadOrder Stop() => new SquadOrder { Type = SquadOrderType.Stop };
        public static SquadOrder Hold() => new SquadOrder { Type = SquadOrderType.Hold };
        public static SquadOrder Gather(int nodeId) => new SquadOrder { Type = SquadOrderType.Gather, TargetId = nodeId };
        public static SquadOrder Return() => new SquadOrder { Type = SquadOrderType.ReturnCargo };
        public static SquadOrder Build(string buildingId, Vec2 center) => new SquadOrder { Type = SquadOrderType.Build, BuildingId = buildingId, Point = center };
        public static SquadOrder Cast(int slot, int targetId, Vec2 point) => new SquadOrder { Type = SquadOrderType.Cast, AbilitySlot = slot, TargetId = targetId, Point = point };
        public static SquadOrder Patrol(Vec2 p) => new SquadOrder { Type = SquadOrderType.Patrol, Point = p };
        public static SquadOrder LanePush(SquadLaneId lane, Vec2 goal) => new SquadOrder { Type = SquadOrderType.LanePush, Lane = lane, Point = goal };
        public static SquadOrder Repair(int targetId) => new SquadOrder { Type = SquadOrderType.Repair, TargetId = targetId };
    }

    public sealed class SquadProductionItem
    {
        public string Id;
        public bool IsUpgrade;
        public float Total;
        public float Remaining;
        public int CostMinerals;
        public int CostMetals;
        public float Progress01 => Total <= 0.01f ? 1f : 1f - Math.Max(0f, Remaining) / Total;
    }

    public enum SquadCommandResult { Ok, NotEnoughMinerals, NotEnoughMetals, SupplyBlocked, MissingRequirement, QueueFull, InvalidPlacement, NotReady, Invalid }

    public static class SquadCommandResultText
    {
        public static string Pt(SquadCommandResult r)
        {
            switch (r)
            {
                case SquadCommandResult.NotEnoughMinerals: return "Cristais insuficientes.";
                case SquadCommandResult.NotEnoughMetals: return "Metal insuficiente.";
                case SquadCommandResult.SupplyBlocked: return "Suprimento esgotado: construa mais silos.";
                case SquadCommandResult.MissingRequirement: return "Requisito de tecnologia ou nível de base não cumprido.";
                case SquadCommandResult.QueueFull: return "Fila de produção cheia.";
                case SquadCommandResult.InvalidPlacement: return "Não é possível construir aqui.";
                case SquadCommandResult.NotReady: return "Ainda não está pronto.";
                case SquadCommandResult.Invalid: return "Comando inválido.";
                default: return "";
            }
        }
    }

    public sealed class SquadEntity
    {
        public int Id;
        public SquadEntityKind Kind;
        public SquadFaction Faction;
        public string DefId;
        public string NamePt;
        public SquadUnitDef Unit;
        public SquadBuildingDef Building;
        public SquadHeroDef Hero;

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

        // Ordens
        public SquadOrder Order;
        public readonly List<SquadOrder> Queue = new List<SquadOrder>();
        public List<Vec2> Path = new List<Vec2>();
        public int PathIndex;
        public Vec2 PathGoal;
        public float RepathTimer;
        public float StuckTimer;
        public float BuildStuckTimer;
        public int TargetId;
        public float AttackTimer;
        public float AttackAnimTimer;

        // Rota automática estilo LoL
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

        // Construção
        public bool UnderConstruction;
        public float BuildProgress = 1f;
        public int StructureLevel = 1;
        public readonly List<SquadProductionItem> Production = new List<SquadProductionItem>();
        public bool HasRally;
        public Vec2 RallyPoint;
        public int RallyTargetId;

        // Campeão & Skills automáticas de Tropa
        public int Level = 1;
        public int Xp;
        public readonly float[] AbilityCooldowns = new float[4];
        public float UnitSkillCheckTimer;
        public bool HeroDead;
        public float ReviveTimer;

        // Status
        public float StunTimer;
        public float RallyBuffTimer;
        public float HealTimer;
        public float LastDamagedAt = -999f;
        public int LastAttackerId;

        // Criaturas
        public int CampId;
        public Vec2 HomePos;
        public bool Leashing;

        public bool IsUnitLike => Kind == SquadEntityKind.Unit || Kind == SquadEntityKind.Hero;
        public bool IsBuilding => Kind == SquadEntityKind.Building;
        public bool IsResource => Kind == SquadEntityKind.Resource;
        public bool IsHero => Kind == SquadEntityKind.Hero;
        public bool IsWorker => Unit != null && Unit.Role == SquadUnitRole.Worker;
        public bool IsFlying => Unit != null && Unit.IsFlying;
        public bool IsCreep => Faction == SquadFaction.Neutral && Kind == SquadEntityKind.Unit;
        public bool Alive => IsResource ? ResourceAmount > 0 : (Hp > 0f && !HeroDead);
        public bool IsCompleteBuilding => IsBuilding && !UnderConstruction && Alive;
        public float Hp01 => MaxHp <= 0f ? 0f : Math.Max(0f, Hp) / MaxHp;
        public string RoleKey => IsHero ? "hero" : IsBuilding ? "b:" + DefId : DefId;

        public float SightRange
        {
            get
            {
                if (Unit != null) return Unit.SightRange;
                if (Building != null) return UnderConstruction ? 5f : Building.SightRange + Math.Max(0, StructureLevel - 1) * 1.2f;
                return 0f;
            }
        }

        public int Footprint => Building != null ? Building.FootprintTiles : 1;
    }

    public enum SquadEventType
    {
        Spawned, Died, Attack, Hit, Cast, LevelUp, BuildingPlaced, BuildingComplete,
        TrainComplete, ResearchComplete, Alert, ResourceDelivered, HeroRevived,
        UnderAttack, Victory, Defeat, StructureUpgraded, WaveSpawned
    }

    public struct SquadEvent
    {
        public SquadEventType Type;
        public int SourceId;
        public int TargetId;
        public Vec2 Point;
        public string Text;
        public int Amount;
        public SquadFaction Faction;
    }

    /// <summary>Configuração das ondas automáticas (estilo LoL) de uma facção nos 3 ramos de tropas.</summary>
    public sealed class SquadFactionWaveConfig
    {
        public bool AutoWavesEnabled;
        public SquadLaneId FocusLane = SquadLaneId.All;
        public SquadWavePreset Preset = SquadWavePreset.Balanced;
        public float WaveIntervalSeconds = 26f;
        public float WaveTimer = 8f;
        public int WavesDispatched;
        public readonly List<string> GroundLineup = new List<string>();
        public readonly List<string> MonsterLineup = new List<string>();
        public readonly List<string> ShipLineup = new List<string>();
    }

    public sealed class SquadPlayerState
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
        public readonly Dictionary<string, int> UpgradeLevels = new Dictionary<string, int>(StringComparer.Ordinal);
        public readonly HashSet<string> ResearchInProgress = new HashSet<string>(StringComparer.Ordinal);
        public readonly Dictionary<SquadStructureBranch, int> StructureLevels = new Dictionary<SquadStructureBranch, int>();
        public readonly SquadFactionWaveConfig WaveConfig = new SquadFactionWaveConfig();

        public int UpgradeLevel(string id) => id != null && UpgradeLevels.TryGetValue(id, out int l) ? l : 0;

        public int GetStructureLevel(SquadStructureBranch branch)
        {
            if (branch == SquadStructureBranch.None) return 1;
            return StructureLevels.TryGetValue(branch, out int lv) ? Math.Max(1, lv) : 1;
        }

        public void SetStructureLevel(SquadStructureBranch branch, int level)
        {
            if (branch == SquadStructureBranch.None) return;
            StructureLevels[branch] = Math.Max(1, Math.Min(5, level));
        }

        public int SumEffect(SquadUpgradeEffect effect)
        {
            int total = 0;
            foreach (var kv in UpgradeLevels)
            {
                var d = SquadCatalog.Upgrade(kv.Key);
                if (d != null && d.Effect == effect) total += d.AmountPerLevel * kv.Value;
            }
            return total;
        }
    }

    public sealed class SquadCreepCamp
    {
        public int Id;
        public string NamePt;
        public Vec2 Center;
        public int Level;
        public readonly List<int> Members = new List<int>();
        public bool Cleared;
    }
}
