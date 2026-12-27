using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;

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
        public readonly int[] TroopsTrained = new int[3];
        public readonly int[] CreepsKilled = new int[3];
        public readonly int[] GeneralsDefeated = new int[3];
        public readonly int[] RelaysCapturedCount = new int[3];
        private readonly float[] _relayMineralsAccum = new float[3];
        private readonly float[] _relayMetalsAccum = new float[3];
        private readonly float[] _repairMinAccum = new float[3];
        private readonly float[] _repairMetAccum = new float[3];
        public int InitialBonusSupplyExpedition;

        public readonly SquadPlayerState[] Players = new SquadPlayerState[3];
        private readonly Dictionary<int, SquadEntity> _byId = new Dictionary<int, SquadEntity>();
        private readonly Random _rng;
        private int _nextId = 1;
        private float _fogTimer;
        private float _victoryTimer;
        private float _supplyTimer;
        private readonly float[] _lastUnderAttackAlert = { -99f, -99f, -99f };
        private readonly bool[] _everHadBuilding = new bool[3];

        public float Time { get; private set; }
        public bool IsOver { get; private set; }
        public SquadFaction Winner { get; private set; } = SquadFaction.Neutral;
        public SquadFaction HumanFaction = SquadFaction.Expedition;
        public bool FogEnabled = true;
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
            _rng = new Random(seed);
            for (int i = 0; i < 3; i++) Players[i] = new SquadPlayerState { Faction = (SquadFaction)i };
        }

        public SquadPlayerState Player(SquadFaction f) => Players[(int)f];
        public SquadEntity Get(int id) => id != 0 && _byId.TryGetValue(id, out var e) ? e : null;
        public SquadEntity GetAlive(int id) { var e = Get(id); return e != null && e.Alive ? e : null; }

        public static bool AreEnemies(SquadFaction a, SquadFaction b) => a != b;

        public SquadCommandResult CanUpgradeStructure(SquadFaction f, SquadStructureBranch branch)
            => SquadStructureUpgradeRules.CanUpgrade(this, f, branch);

        public SquadCommandResult TryUpgradeStructure(SquadFaction f, SquadStructureBranch branch)
        {
            var r = SquadStructureUpgradeRules.TryUpgrade(this, f, branch);
            if (r != SquadCommandResult.Ok) Alert(f, SquadCommandResultText.Pt(r));
            else if (f == HumanFaction && (branch == SquadStructureBranch.Citadel || branch == SquadStructureBranch.GroundBarracks))
                TerraNovaTutorial?.NotifyBaseEstablished();
            return r;
        }

        // ── Criação de entidades ─────────────────────────────────────────

        public SquadEntity SpawnUnit(string unitId, SquadFaction faction, Vec2 pos)
        {
            var def = SquadCatalog.Unit(unitId);
            if (def == null) return null;
            return SpawnUnitDef(def, faction, pos, SquadEntityKind.Unit, null);
        }

        public SquadEntity SpawnHero(SquadHeroDef hero, Vec2 pos)
        {
            if (hero == null) return null;
            var e = SpawnUnitDef(hero.Body, hero.Faction, pos, SquadEntityKind.Hero, hero);
            e.Level = 1;
            RefreshHeroStats(e, true);
            return e;
        }

        private SquadEntity SpawnUnitDef(SquadUnitDef def, SquadFaction faction, Vec2 pos, SquadEntityKind kind, SquadHeroDef hero)
        {
            var p = def.IsFlying ? ClampToWorld(pos) : Grid.NearestWalkable(pos);
            var e = new SquadEntity
            {
                Id = _nextId++, Kind = kind, Faction = faction, DefId = def.Id, NamePt = def.NamePt, Unit = def, Hero = hero,
                Pos = p, Radius = def.Radius, MaxHp = def.MaxHp, Hp = def.MaxHp, MaxMana = def.MaxMana, Mana = def.MaxMana,
                HomePos = p, FacingDeg = faction == SquadFaction.Void ? 225f : 45f,
            };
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
            var e = new SquadEntity
            {
                Id = _nextId++, Kind = SquadEntityKind.Building, Faction = faction, DefId = def.Id, NamePt = def.NamePt, Building = def,
                Pos = c, Radius = def.FootprintTiles * SquadGrid.TileSize * 0.5f, MaxHp = scaledMaxHp, StructureLevel = curLv,
                Hp = complete ? scaledMaxHp : Math.Max(1f, scaledMaxHp * 0.1f), UnderConstruction = !complete, BuildProgress = complete ? 1f : 0f,
            };
            Grid.Occupy(c, def.FootprintTiles, e.Id);
            Add(e);
            _everHadBuilding[(int)faction] = true;
            PushUnitsOutOf(e);
            Emit(new SquadEvent { Type = SquadEventType.BuildingPlaced, SourceId = e.Id, Point = c, Faction = faction });
            RecomputeSupply();
            if (faction == HumanFaction && !complete && TerraNovaTutorial != null && (def.IsMain || def.Id == SquadCatalog.BarracksOf(faction)))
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
                u.FacingDeg = (float)(_rng.NextDouble() * 360.0);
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
            Emit(new SquadEvent { Type = SquadEventType.Spawned, SourceId = e.Id, Point = e.Pos, Faction = e.Faction });
        }

        public void Emit(SquadEvent ev) { if (Events.Count < 4000) Events.Add(ev); }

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

        public float EffectiveArmor(SquadEntity e)
        {
            if (e.Building != null)
            {
                int lv = Math.Max(e.StructureLevel, Player(e.Faction).GetStructureLevel(e.Building.StructureBranch));
                return e.Building.Armor + SquadStructureUpgradeRules.BuildingArmorBonus(lv);
            }
            if (e.Unit == null) return 0f;
            float a = e.Unit.Armor;
            if (e.IsHero) a += (e.Level - 1) * 0.5f;
            else if (e.Faction != SquadFaction.Neutral) a += Player(e.Faction).SumEffect(SquadUpgradeEffect.UnitArmor);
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
            return e.Unit != null ? e.Unit.AttackRange : 0f;
        }
        public float AttackCooldownOf(SquadEntity e)
        {
            float cd = e.Building != null
                ? e.Building.AttackCooldown * SquadStructureUpgradeRules.TowerCooldownMultiplier(Math.Max(e.StructureLevel, Player(e.Faction).GetStructureLevel(e.Building.StructureBranch)))
                : e.Unit != null ? e.Unit.AttackCooldown : 1f;
            if (e.RallyBuffTimer > 0f) cd *= 0.75f;
            return cd;
        }
        public float MoveSpeedOf(SquadEntity e)
        {
            if (e.Unit == null) return 0f;
            float spd = e.Unit.MoveSpeed * (e.RallyBuffTimer > 0f ? 1.15f : 1f);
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
            e.MaxHp = (float)Math.Round(e.Unit.MaxHp * s);
            e.MaxMana = (float)Math.Round(e.Unit.MaxMana * s);
            e.Hp = fill ? e.MaxHp : Math.Max(1f, hp01 * e.MaxHp);
            e.Mana = fill ? e.MaxMana : mp01 * e.MaxMana;
        }

        // ── Visibilidade ────────────────────────────────────────────────

        public bool IsVisibleTo(SquadFaction viewer, SquadEntity e)
        {
            if (e == null) return false;
            if (!FogEnabled || viewer == SquadFaction.Neutral || e.Faction == viewer) return true;
            int x = Grid.TileX(e.Pos.X), z = Grid.TileZ(e.Pos.Z);
            if (e.IsBuilding || e.IsResource) return Fog.IsExplored(viewer, x, z);
            return Fog.IsVisible(viewer, x, z);
        }

        public bool IsTileVisible(SquadFaction viewer, int x, int z) => !FogEnabled || Fog.IsVisible(viewer, x, z);

        private void UpdateFog()
        {
            for (int f = 1; f <= 2; f++)
            {
                var fac = (SquadFaction)f;
                Fog.BeginUpdate(fac);
                foreach (var e in Entities)
                    if (e.Faction == fac && e.Alive && !e.IsResource) Fog.Reveal(fac, e.Pos, e.SightRange);
            }
        }

        // ── Economia e suprimento ───────────────────────────────────────

        public void RecomputeSupply()
        {
            for (int f = 1; f <= 2; f++) { Players[f].SupplyUsed = 0; Players[f].SupplyCap = 0; }
            foreach (var e in Entities)
            {
                if (e.Faction == SquadFaction.Neutral) continue;
                var p = Players[(int)e.Faction];
                if (e.IsUnitLike && e.Alive && e.Unit != null && !e.IsWaveUnit) p.SupplyUsed += e.Unit.Supply;
                if (e.IsBuilding && e.Alive)
                {
                    if (!e.UnderConstruction)
                    {
                        p.SupplyCap += e.Building.SupplyProvided;
                        if (e.Building.IsMain)
                            p.SupplyCap += SquadStructureUpgradeRules.CitadelSupplyBonus(p.GetStructureLevel(SquadStructureBranch.Citadel));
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

        private SquadCommandResult CheckCost(SquadPlayerState p, int min, int met)
        {
            if (p.Minerals < min) return SquadCommandResult.NotEnoughMinerals;
            if (p.Metals < met) return SquadCommandResult.NotEnoughMetals;
            return SquadCommandResult.Ok;
        }

        public SquadCommandResult CanTrain(SquadEntity building, string unitId)
        {
            if (building == null || !building.IsCompleteBuilding) return SquadCommandResult.NotReady;
            if (Array.IndexOf(building.Building.Trains, unitId) < 0) return SquadCommandResult.Invalid;
            var u = SquadCatalog.Unit(unitId);
            if (u == null) return SquadCommandResult.Invalid;
            if (!HasCompleted(building.Faction, u.RequiresBuilding)) return SquadCommandResult.MissingRequirement;
            var p = Player(building.Faction);
            if (u.RequiredStructureLevel > 1)
            {
                var reqBranch = u.Role == SquadUnitRole.Worker ? SquadStructureBranch.MineRefinery : building.Building.StructureBranch;
                if (reqBranch != SquadStructureBranch.None && p.GetStructureLevel(reqBranch) < u.RequiredStructureLevel)
                    return SquadCommandResult.MissingRequirement;
            }
            if (building.Production.Count >= MaxProductionQueue) return SquadCommandResult.QueueFull;
            var c = CheckCost(p, u.CostMinerals, u.CostMetals);
            if (c != SquadCommandResult.Ok) return c;
            if (p.SupplyUsed + u.Supply > p.SupplyCap) return SquadCommandResult.SupplyBlocked;
            return SquadCommandResult.Ok;
        }

        public SquadCommandResult TryTrain(SquadEntity building, string unitId)
        {
            var r = CanTrain(building, unitId);
            if (r != SquadCommandResult.Ok) { Alert(building?.Faction ?? SquadFaction.Neutral, SquadCommandResultText.Pt(r)); return r; }
            var u = SquadCatalog.Unit(unitId);
            var p = Player(building.Faction);
            p.Minerals -= u.CostMinerals; p.Metals -= u.CostMetals;
            building.Production.Add(new SquadProductionItem { Id = unitId, Total = u.TrainSeconds, Remaining = u.TrainSeconds, CostMinerals = u.CostMinerals, CostMetals = u.CostMetals });
            RecomputeSupply();
            if (building.Faction == HumanFaction && TerraNovaTutorial != null)
            {
                if (u.Role == SquadUnitRole.Worker) TerraNovaTutorial.NotifyMinerBuilt();
                else TerraNovaTutorial.NotifySoldierTrained();
            }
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
            return CheckCost(p, d.CostMineralsAt(next), d.CostMetalsAt(next));
        }

        public SquadCommandResult TryResearch(SquadEntity building, string upgradeId)
        {
            var r = CanResearch(building, upgradeId);
            if (r != SquadCommandResult.Ok) { Alert(building?.Faction ?? SquadFaction.Neutral, SquadCommandResultText.Pt(r)); return r; }
            var d = SquadCatalog.Upgrade(upgradeId);
            var p = Player(building.Faction);
            int next = p.UpgradeLevel(upgradeId) + 1;
            int min = d.CostMineralsAt(next), met = d.CostMetalsAt(next);
            p.Minerals -= min; p.Metals -= met;
            p.ResearchInProgress.Add(upgradeId);
            float secs = d.ResearchSeconds + 10f * (next - 1);
            building.Production.Add(new SquadProductionItem { Id = upgradeId, IsUpgrade = true, Total = secs, Remaining = secs, CostMinerals = min, CostMetals = met });
            return SquadCommandResult.Ok;
        }

        public void CancelProduction(SquadEntity building, int index)
        {
            if (building == null || index < 0 || index >= building.Production.Count) return;
            var item = building.Production[index];
            var p = Player(building.Faction);
            p.Minerals += item.CostMinerals; p.Metals += item.CostMetals;
            if (item.IsUpgrade) p.ResearchInProgress.Remove(item.Id);
            building.Production.RemoveAt(index);
            RecomputeSupply();
        }

        public void SetRally(SquadEntity building, Vec2 point, int targetId)
        {
            if (building == null || !building.IsBuilding) return;
            building.HasRally = true; building.RallyPoint = point; building.RallyTargetId = targetId;
        }

        /// <summary>Cancela obra em andamento, reembolsa 75% (padrao SC2/WC3), libera tiles no grid e emite eventos.</summary>
        public SquadCommandResult CancelConstruction(SquadEntity building, float refundRatio = 0.75f)
        {
            if (building == null || !building.Alive || !building.IsBuilding || !building.UnderConstruction || building.Building == null)
                return SquadCommandResult.Invalid;

            float ratio = Math.Max(0f, Math.Min(1f, refundRatio));
            var p = Player(building.Faction);
            int refundMin = (int)Math.Round(building.Building.CostMinerals * ratio);
            int refundMet = (int)Math.Round(building.Building.CostMetals * ratio);
            p.Minerals += refundMin;
            p.Metals += refundMet;

            foreach (var item in building.Production)
                if (item.IsUpgrade) p.ResearchInProgress.Remove(item.Id);
            building.Production.Clear();

            building.Hp = 0f;
            building.UnderConstruction = false;
            Grid.Release(building.Id);
            Entities.Remove(building);
            _byId.Remove(building.Id);
            RecomputeSupply();
            Emit(new SquadEvent { Type = SquadEventType.Died, SourceId = building.Id, Point = building.Pos, Faction = building.Faction, Text = building.NamePt });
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
            if (BlockedByForeignUnits(f, center, d.FootprintTiles)) return SquadCommandResult.InvalidPlacement;
            return SquadCommandResult.Ok;
        }

        private bool BlockedByForeignUnits(SquadFaction f, Vec2 center, int footprint)
        {
            float half = footprint * SquadGrid.TileSize * 0.5f;
            var c = Grid.SnapBuildingCenter(center, footprint);
            foreach (var e in Entities)
            {
                if (!e.IsUnitLike || !e.Alive || e.Faction == f) continue;
                if (Math.Abs(e.Pos.X - c.X) < half + e.Radius && Math.Abs(e.Pos.Z - c.Z) < half + e.Radius) return true;
            }
            return false;
        }

        /// <summary>Ordem de construção do trabalhador (custo cobrado ao colocar; devolvido se o local ficar inválido).</summary>
        public SquadCommandResult OrderBuild(SquadEntity worker, string buildingId, Vec2 center, bool queue = false)
        {
            if (worker == null || !worker.IsWorker || !worker.Alive) return SquadCommandResult.Invalid;
            var d = SquadCatalog.Building(buildingId);
            var snapped = d != null ? Grid.SnapBuildingCenter(center, d.FootprintTiles) : center;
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
                if (!e.IsUnitLike || !e.Alive) continue;
                if (Math.Abs(e.Pos.X - b.Pos.X) <= half + e.Radius && Math.Abs(e.Pos.Z - b.Pos.Z) <= half + e.Radius)
                    e.Pos = Grid.NearestWalkable(e.Pos, 16);
            }
        }

        // ── Ordens ──────────────────────────────────────────────────────

        public void IssueOrder(SquadEntity e, SquadOrder order, bool queue = false)
        {
            if (e == null || !e.Alive) return;
            if (e.IsBuilding)
            {
                if (order.Type == SquadOrderType.Move || order.Type == SquadOrderType.AttackMove || order.Type == SquadOrderType.Gather || order.Type == SquadOrderType.Attack)
                    SetRally(e, order.Type == SquadOrderType.Gather || order.Type == SquadOrderType.Attack ? (Get(order.TargetId)?.Pos ?? order.Point) : order.Point, order.TargetId);
                return;
            }
            if (!e.IsUnitLike) return;
            if (order.Type == SquadOrderType.Patrol) order.PatrolOrigin = e.Pos;
            if (queue && e.Order.Type != SquadOrderType.None && e.Order.Type != SquadOrderType.Stop && e.Order.Type != SquadOrderType.Hold)
            {
                if (e.Queue.Count < 16) e.Queue.Add(order);
                return;
            }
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
            e.Order = order;
            e.Path.Clear(); e.PathIndex = 0; e.RepathTimer = 0f; e.StuckTimer = 0f;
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
            var units = new List<SquadEntity>();
            foreach (var id in ids) { var e = GetAlive(id); if (e != null && (e.IsUnitLike || e.IsBuilding)) units.Add(e); }
            if (units.Count == 0) return;
            bool spatial = order.Type == SquadOrderType.Move || order.Type == SquadOrderType.AttackMove || order.Type == SquadOrderType.Patrol;
            var movers = units.FindAll(u => u.IsUnitLike);
            if (!spatial || movers.Count <= 1) { foreach (var u in units) IssueOrder(u, order, queue); return; }
            foreach (var b in units) if (b.IsBuilding) IssueOrder(b, order, queue);
            var offsets = FormationOffsets(movers.Count, 1.5f);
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
                var o = order; o.Point = Grid.NearestWalkable(slots[i]);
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
            if (slot < 0 || slot >= hero.Hero.Abilities.Count) return SquadCommandResult.Invalid;
            var a = hero.Hero.Abilities[slot];
            if (hero.Level < a.RequiredHeroLevel) return SquadCommandResult.MissingRequirement;
            if (hero.AbilityCooldowns[slot] > 0f) return SquadCommandResult.NotReady;
            if (hero.Mana < a.ManaCost) return SquadCommandResult.NotReady;
            return SquadCommandResult.Ok;
        }

        public SquadCommandResult OrderCast(SquadEntity hero, int slot, int targetId, Vec2 point, bool queue = false)
        {
            var r = CanCast(hero, slot);
            if (r != SquadCommandResult.Ok)
            {
                string msg = r == SquadCommandResult.MissingRequirement ? "Habilidade ainda bloqueada: suba o nível do campeão."
                    : hero != null && hero.Hero != null && slot >= 0 && slot < hero.Hero.Abilities.Count && hero.Mana < hero.Hero.Abilities[slot].ManaCost ? "Mana insuficiente."
                    : "Habilidade em recarga.";
                if (hero != null) Alert(hero.Faction, msg);
                return r;
            }
            var a = hero.Hero.Abilities[slot];
            if (a.NeedsTarget)
            {
                var t = GetAlive(targetId);
                if (t == null || !AreEnemies(hero.Faction, t.Faction) || t.IsResource) { Alert(hero.Faction, "Escolha um inimigo como alvo."); return SquadCommandResult.Invalid; }
            }
            IssueOrder(hero, SquadOrder.Cast(slot, targetId, a.NeedsPoint ? point : hero.Pos), queue);
            return SquadCommandResult.Ok;
        }

        private void ExecuteCast(SquadEntity hero, int slot, SquadEntity target, Vec2 point)
        {
            var a = hero.Hero.Abilities[slot];
            hero.Mana -= a.ManaCost;
            hero.AbilityCooldowns[slot] = a.Cooldown;
            float scale = 1f + 0.08f * (hero.Level - 1);
            int power = (int)Math.Round(a.Power * scale);
            Vec2 at = target != null ? target.Pos : point;
            Emit(new SquadEvent { Type = SquadEventType.Cast, SourceId = hero.Id, TargetId = target?.Id ?? 0, Point = at, Text = a.SkillId, Amount = slot, Faction = hero.Faction });
            switch (a.Kind)
            {
                case SquadAbilityKind.Damage:
                    if (target != null) ApplySpellDamage(hero, target, power);
                    break;
                case SquadAbilityKind.Stun:
                    if (target != null) { ApplySpellDamage(hero, target, (int)(power * 0.6f)); target.StunTimer = Math.Max(target.StunTimer, a.Duration); }
                    break;
                case SquadAbilityKind.AreaDamage:
                    foreach (var e in Snapshot())
                        if (e.Alive && !e.IsResource && AreEnemies(hero.Faction, e.Faction) && Vec2.Distance(e.Pos, point) <= a.Radius + e.Radius)
                            ApplySpellDamage(hero, e, e.IsBuilding ? power / 2 : power);
                    break;
                case SquadAbilityKind.Heal:
                    foreach (var e in Entities)
                        if (e.Alive && e.IsUnitLike && e.Faction == hero.Faction && Vec2.Distance(e.Pos, hero.Pos) <= a.Radius)
                            e.Hp = Math.Min(e.MaxHp, e.Hp + power);
                    break;
                case SquadAbilityKind.Rally:
                    foreach (var e in Entities)
                        if (e.Alive && e.IsUnitLike && e.Faction == hero.Faction && Vec2.Distance(e.Pos, hero.Pos) <= a.Radius + 2f)
                            e.RallyBuffTimer = Math.Max(e.RallyBuffTimer, a.Duration);
                    break;
            }
        }

        private void ApplySpellDamage(SquadEntity src, SquadEntity t, int power)
        {
            float dmg = power * SquadCombatRules.ArmorDamageFactor(EffectiveArmor(t) * 0.5f);
            if (t.IsHero) dmg *= 0.75f;
            DealDamage(src, t, Math.Max(1, (int)Math.Round(dmg)));
        }

        // ── Relés Táticos, Ataque Orbital e Relatório da Partida ────────

        public void EmitTactical(SquadTacticalEvent ev)
        {
            ev.Time = Time;
            if (TacticalEvents.Count < 2000) TacticalEvents.Add(ev);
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

        public bool CanCallOrbitalStrike(SquadFaction faction)
        {
            if (IsOver || faction == SquadFaction.Neutral) return false;
            if (Players[(int)faction].Defeated) return false;
            return OrbitalStrikeCooldowns[(int)faction] <= 0.001f;
        }

        public bool TryCallOrbitalStrike(SquadFaction faction, Vec2 targetPos)
        {
            return TryCallOrbitalStrike(faction, targetPos, out _);
        }

        public bool TryCallOrbitalStrike(SquadFaction faction, Vec2 targetPos, out string reason)
        {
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
            if (Players[(int)faction].Defeated)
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

            Vec2 clamped = ClampToWorld(targetPos);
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
                Text = "orbital_strike_telegraph"
            });
            Alert(faction, "Ataque Orbital da Nave-Mãe confirmado! Impacto em 1,8s.", clamped);
            reason = "Ataque Orbital agendado!";
            return true;
        }

        /// <summary>Constrói o relatório completo de resultado e recompensas calculadas da partida.</summary>
        public SquadMatchReport BuildMatchReport(SquadFaction faction = SquadFaction.Expedition)
        {
            int f = (int)faction;
            var p = Player(faction);
            bool won = Winner == faction;
            int creeps = CreepsKilled[f];
            int relaysCap = RelaysCapturedCount[f];
            int relaysHeld = CountRelaysOwnedBy(faction);
            int generals = GeneralsDefeated[f];
            int troops = TroopsTrained[f];
            int danger = ActiveTheater != null ? Math.Max(1, ActiveTheater.DangerLevel) : 1;
            int rarityMult = ActiveTheater != null && ActiveTheater.Rarity == PlanetDiscover.Core.Base.PlanetRarity.Legendary ? 3
                : ActiveTheater != null && ActiveTheater.Rarity == PlanetDiscover.Core.Base.PlanetRarity.Rare ? 2 : 1;

            int sovReward = (won ? 280 + danger * 120 + rarityMult * 150 : 60 + danger * 20)
                + p.Kills * 6 + creeps * 10 + relaysCap * 55 + generals * 120;
            int metalsReward = (won ? 80 + danger * 16 : 20) + p.MetalsGathered / 10 + p.Kills + relaysCap * 10;
            int mineralsReward = (won ? 120 + danger * 20 : 30) + p.MineralsGathered / 20 + p.Kills * 2 + relaysCap * 15;
            int organicReward = (won ? 40 + Camps.FindAll(c => c.Cleared).Count * 15 : 10) + p.OrganicGathered / 15 + creeps * 2;
            int dustReward = (won ? 40 + rarityMult * 25 + danger * 15 : 10) + generals * 20 + relaysCap * 8;

            return new SquadMatchReport
            {
                PlanetId = TargetPlanetId ?? "",
                PlanetNamePt = TargetPlanetName ?? "",
                Faction = faction,
                Winner = Winner,
                Victory = won,
                DurationSeconds = Time,
                TroopsTrained = troops,
                Kills = p.Kills,
                Losses = p.Losses,
                CreepsKilled = creeps,
                RelaysCaptured = relaysCap,
                RelaysHeldAtEnd = relaysHeld,
                GeneralsDefeated = generals,
                RewardSovereigns = sovReward,
                RewardMetals = metalsReward,
                RewardMinerals = mineralsReward,
                RewardOrganic = organicReward,
                RewardCrystalDust = dustReward
            };
        }

        private List<SquadEntity> Snapshot() => new List<SquadEntity>(Entities);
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
