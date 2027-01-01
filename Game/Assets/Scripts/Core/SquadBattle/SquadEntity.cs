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
        public float Progress01
        {
            get
            {
                if (float.IsNaN(Total) || float.IsInfinity(Total) || Total <= 0.01f) return 1f;
                if (float.IsNaN(Remaining) || float.IsInfinity(Remaining)) return 0f;
                float raw = 1f - Math.Max(0f, Remaining) / Total;
                return Math.Max(0f, Math.Min(1f, raw));
            }
        }
    }

    public enum SquadCommandResult
    {
        Ok = 0,
        NotEnoughMinerals = 1,
        NotEnoughMetals = 2,
        SupplyBlocked = 3,
        MissingRequirement = 4,
        QueueFull = 5,
        InvalidPlacement = 6,
        NotReady = 7,
        Invalid = 8,
        NotEnoughOrganic = 9
    }

    public static class SquadCommandResultText
    {
        public static string Pt(SquadCommandResult r)
        {
            switch (r)
            {
                case SquadCommandResult.NotEnoughMinerals: return "Cristais insuficientes.";
                case SquadCommandResult.NotEnoughMetals: return "Metal insuficiente.";
                case SquadCommandResult.NotEnoughOrganic: return "Orgânico insuficiente.";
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
        /// <summary>Legado / compatibilidade de serialização: mantido sincronizado para ondas automáticas e testes; prefira <see cref="SquadOrder.Lane"/> em novas lógicas de ordem.</summary>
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
        public bool IsPrimaryCitadel;
        public float BuildProgress = 1f;
        public int StructureLevel = 1;
        public bool Upgrading;
        public int UpgradeTargetLevel;
        public float UpgradeProgress;
        public float UpgradeRemainingSeconds;
        public float UpgradeTotalSeconds;
        public readonly List<SquadProductionItem> Production = new List<SquadProductionItem>();
        public bool HasRally;
        public Vec2 RallyPoint;
        public int RallyTargetId;

        // Campeão & Skills automáticas de Tropa
        public int Level = 1;
        public int Xp;
        // Tamanho fixo 4 mantido para compatibilidade com heróis, tropas e snapshots existentes.
        public readonly float[] AbilityCooldowns = new float[4];
        public readonly bool[] AbilityAutocast = new bool[4] { true, true, true, true };
        /// <summary>Depreciado (mantido para compatibilidade de serialização): apenas decrementado em SquadBattleSim.Tick; use <see cref="AutocastTickCooldown"/>.</summary>
        public float UnitSkillCheckTimer;
        public bool HeroDead;
        public float ReviveTimer;

        // Status
        public float StunTimer;
        public float RallyBuffTimer;
        public float HealTimer;
        public float SlowTimer;
        public float SlowFactor;          // fracao de lentidao [0..0.80]: 0.35 = -35% velocidade
        public float AttackSlowTimer;
        public float AttackSlowFactor;    // fracao de lentidao de ataque [0..0.75]: 0.30 = -30% vel. ataque
        public float PoisonTimer;
        public float PoisonDps;
        public int PoisonSourceId;
        public float ArmorShredTimer;
        public float ArmorShredAmount;    // magnitude positiva removida da armadura enquanto ativo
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
        /// <summary>Gravado em SquadBattleSim.Tick e lido por SquadUnitAutocastAi.IsPassiveNeutralCreep; prefira eventos <see cref="SquadEventType.Hit"/> para novos consumidores.</summary>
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
        public bool IsFlying => Unit != null && (Unit.IsFlying || Unit.ResolveAltitudeLayer() != SquadAltitudeLayer.Ground);

        /// <summary>Camada vertical efetiva: Cosmic -> Air sob GravityPull; Air -> Ground sob Ensnare.</summary>
        public SquadAltitudeLayer EffectiveAltitudeLayer
        {
            get
            {
                if (Unit == null) return SquadAltitudeLayer.Ground;
                SquadAltitudeLayer baseLayer = Unit.ResolveAltitudeLayer();
                if (baseLayer == SquadAltitudeLayer.Cosmic)
                    return GravityPulledTimer > 0f ? SquadAltitudeLayer.Air : SquadAltitudeLayer.Cosmic;
                if (baseLayer == SquadAltitudeLayer.Air)
                    return EnsnareTimer > 0f ? SquadAltitudeLayer.Ground : SquadAltitudeLayer.Air;
                return SquadAltitudeLayer.Ground;
            }
        }

        /// <summary>Opcional: consulta o nível atual do ramo na facção para manter EffectiveTargetLayers alinhado a upgrades globais.</summary>
        public Func<SquadStructureBranch, int> StructureLevelResolver;

        /// <summary>Camadas de altitude atingiveis pela entidade (torres Nv.4+ incluem Cosmic).</summary>
        public SquadAltitudeLayer EffectiveTargetLayers
        {
            get
            {
                if (Building != null)
                {
                    int branchLv = StructureLevelResolver != null ? StructureLevelResolver(Building.StructureBranch) : 1;
                    return Building.ResolveDefaultTargetLayers(Math.Max(StructureLevel, branchLv));
                }
                if (Unit != null) return Unit.ResolveDefaultTargetLayers();
                return SquadAltitudeLayer.None;
            }
        }

        /// <summary>Camadas de altitude atingiveis considerando o maior nivel entre a estrutura e o ramo da faccao.</summary>
        public SquadAltitudeLayer ResolveEffectiveTargetLayers(int branchStructureLevel)
        {
            if (Building != null) return Building.ResolveDefaultTargetLayers(Math.Max(StructureLevel, branchStructureLevel));
            if (Unit != null) return Unit.ResolveDefaultTargetLayers();
            return SquadAltitudeLayer.None;
        }

        public bool IsEffectivelyFlying => EffectiveAltitudeLayer != SquadAltitudeLayer.Ground;
        public bool IsCreep => Faction == SquadFaction.Neutral && Kind == SquadEntityKind.Unit;
        public bool Alive => IsResource ? ResourceAmount > 0 : (Hp > 0f && !HeroDead);
        public bool IsCompleteBuilding => IsBuilding && !UnderConstruction && Alive;
        public float Hp01 => MaxHp <= 0f ? 0f : Math.Max(0f, Hp) / MaxHp;
        public string RoleKey => IsHero ? "hero" : IsBuilding ? "b:" + DefId : DefId;
        public SquadUnitTags Tags => Unit != null ? Unit.Tags : (Building != null ? SquadUnitTags.Structure | SquadUnitTags.ArmoredTag : SquadUnitTags.None);
        public bool IsMagicImmune => Unit != null && (Unit.Tags & SquadUnitTags.MagicImmune) != 0;
        public bool IsCurrentlyCloaked =>
            Unit != null
            && (Unit.StartsCloaked || (Unit.Tags & SquadUnitTags.Cloaked) != 0)
            && RevealedTimer <= 0f
            && CloakDelayTimer <= 0f;

        /// <summary>Armadura base da entidade (inclui bônus de nível de herói e <see cref="ArmorShredAmount"/> ativo). Não inclui bônus de nível de estrutura nem o upgrade global <c>UnitArmor</c>: para cálculo de combate/UI use <c>SquadBattleSim.EffectiveArmor(e)</c>.</summary>
        public float EffectiveArmor
        {
            get
            {
                float a = Building != null ? Building.Armor : (Unit != null ? Unit.Armor : 0f);
                if (IsHero) a += (Level - 1) * 0.5f;
                if (ArmorShredTimer > 0f) a -= Math.Abs(ArmorShredAmount);
                return a;
            }
        }

        public float EffectiveMoveSpeed
        {
            get
            {
                if (Unit == null) return 0f;
                if (SiegeModeActive || EnsnareTimer > 0f) return 0f;
                float spd = Unit.MoveSpeed;
                if (float.IsNaN(spd) || float.IsInfinity(spd)) return 0f;
                if (RallyBuffTimer > 0f) spd *= 1.15f;
                if (StimpackTimer > 0f) spd *= 1.40f;
                if (SlowTimer > 0f)
                {
                    float slow = (float.IsNaN(SlowFactor) || float.IsInfinity(SlowFactor)) ? 0f : Math.Max(0f, Math.Min(0.80f, SlowFactor));
                    spd *= 1f - slow;
                }
                return Math.Max(0f, spd);
            }
        }

        public float EffectiveAttackCooldownFactor
        {
            get
            {
                float f = 1f;
                if (RallyBuffTimer > 0f) f *= 0.75f;
                if (StimpackTimer > 0f) f /= 1.40f;
                if (AttackSlowTimer > 0f)
                {
                    float slow = (float.IsNaN(AttackSlowFactor) || float.IsInfinity(AttackSlowFactor)) ? 0f : Math.Max(0f, Math.Min(0.75f, AttackSlowFactor));
                    f /= 1f - slow;
                }
                return f;
            }
        }

        public float SightRange
        {
            get
            {
                if (Unit != null) return Unit.SightRange;
                if (Building != null)
                {
                    if (UnderConstruction) return 5f;
                    int lv = StructureLevelResolver != null ? Math.Max(StructureLevel, StructureLevelResolver(Building.StructureBranch)) : StructureLevel;
                    return Building.SightRange + SquadStructureUpgradeRules.BuildingSightBonus(lv);
                }
                return 0f;
            }
        }

        public int Footprint => Building != null ? Building.FootprintTiles : 1;
    }

    public enum SquadEventType
    {
        Spawned = 0, Died = 1, Attack = 2, Hit = 3, Cast = 4, LevelUp = 5, BuildingPlaced = 6, BuildingComplete = 7,
        TrainComplete = 8, ResearchComplete = 9, Alert = 10, ResourceDelivered = 11, HeroRevived = 12,
        UnderAttack = 13, Victory = 14, Defeat = 15, StructureUpgraded = 16, WaveSpawned = 17, Draw = 18,
        StructureUpgradeStarted = 19, StructureUpgradeCanceled = 20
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
        public SquadAbilityKind AbilityKind;
        internal long Seq;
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
        public readonly Dictionary<SquadStructureBranch, SquadStructureUpgradeOrder> ActiveStructureUpgrades = new Dictionary<SquadStructureBranch, SquadStructureUpgradeOrder>();
        public readonly SquadFactionWaveConfig WaveConfig = new SquadFactionWaveConfig();

        public int UpgradeLevel(string id) => id != null && UpgradeLevels.TryGetValue(id, out int l) ? l : 0;

        public int GetStructureLevel(SquadStructureBranch branch)
        {
            if (branch == SquadStructureBranch.None) return 1;
            return StructureLevels.TryGetValue(branch, out int lv) ? Math.Max(1, Math.Min(SquadStructureUpgradeRules.MaxLevel, lv)) : 1;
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
