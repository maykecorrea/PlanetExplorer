using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Motor puro C# de Ondas Automáticas + Movimentação de Rotas estilo LoL (Top / Mid / Bot)
    /// + Conjuração Automática de Skills Reais por Tropas, Monstros e Naves na Conquista Planetária.
    /// </summary>
    public static class SquadLaneWaveSystem
    {
        private const int MaxActiveWaveUnits = 42;
        private const float CapRetryDelaySeconds = 2.0f;
        private const float EscortUpdateMoveThresholdSqr = 9.0f;
        private const float EscortResumeRadiusSqr = 36.0f;

        private sealed class EscortRegistry
        {
            public readonly HashSet<int> UnitIds = new HashSet<int>();
            public readonly List<int> SnapshotBuffer = new List<int>();
            public readonly List<int> RemoveBuffer = new List<int>();
        }

        private static readonly ConditionalWeakTable<SquadBattleSim, EscortRegistry> EscortUnitsBySim =
            new ConditionalWeakTable<SquadBattleSim, EscortRegistry>();

        public static Vec2[] GetWaypoints(SquadMapLayout map, SquadLaneId lane, SquadFaction faction)
        {
            float size = Math.Max(16f, map != null ? map.WorldSize : 168f);
            float defaultStart = size * (30f / 168f);
            Vec2 anu = map != null ? map.ExpeditionStart : new Vec2(defaultStart, defaultStart);
            Vec2 archon = map != null ? map.VoidStart : new Vec2(size - defaultStart, size - defaultStart);

            float edgeCorner = Math.Min(19f, size * 0.14f);
            float edgeSide = Math.Min(28f, size * 0.17f);
            float nearShort = Math.Min(4f, size * 0.03f);
            float nearLong = Math.Min(18f, size * 0.11f);
            float midNear = Math.Min(14f, size * 0.09f);
            float auroraShort = Math.Min(9f, size * 0.06f);
            float auroraLong = Math.Min(21f, size * 0.13f);

            Vec2[] route;
            switch (lane)
            {
                case SquadLaneId.Top:
                    route = new[]
                    {
                        anu + new Vec2(nearShort, nearLong),
                        new Vec2(edgeSide, size * 0.50f),
                        new Vec2(edgeCorner, size - edgeCorner),
                        new Vec2(size * 0.50f, size - edgeSide),
                        archon - new Vec2(nearLong, nearShort),
                        archon
                    };
                    break;
                case SquadLaneId.Bot:
                    route = new[]
                    {
                        anu + new Vec2(nearLong, nearShort),
                        new Vec2(size * 0.50f, edgeSide),
                        new Vec2(size - edgeCorner, edgeCorner),
                        new Vec2(size - edgeSide, size * 0.50f),
                        archon - new Vec2(nearShort, nearLong),
                        archon
                    };
                    break;
                default: // Mid
                    if (map != null && string.Equals(map.Id, SquadMapCatalog.AuroraRiftId, StringComparison.Ordinal))
                    {
                        // Desvia das rochas (44,44)/(124,124) e cordilheiras (60,58)/(108,110) com folga >= 5m
                        route = new[]
                        {
                            anu + new Vec2(auroraShort, auroraLong),
                            new Vec2(size * 0.34f, size * 0.41f),
                            new Vec2(size * 0.50f, size * 0.50f),
                            new Vec2(size * 0.66f, size * 0.59f),
                            archon - new Vec2(auroraShort, auroraLong),
                            archon
                        };
                    }
                    else
                    {
                        route = new[]
                        {
                            anu + new Vec2(midNear, midNear),
                            new Vec2(size * 0.36f, size * 0.36f),
                            new Vec2(size * 0.50f, size * 0.50f),
                            new Vec2(size * 0.64f, size * 0.64f),
                            archon - new Vec2(midNear, midNear),
                            archon
                        };
                    }
                    break;
            }

            if (faction == SquadFaction.Void)
            {
                var reversed = new Vec2[route.Length];
                for (int i = 0; i < route.Length - 1; i++)
                    reversed[i] = route[route.Length - 2 - i];
                reversed[reversed.Length - 1] = anu;
                route = reversed;
            }
            return route;
        }

        public static void ConfigureDefaultLineups(SquadPlayerState player)
        {
            if (player == null) return;
            var cfg = player.WaveConfig;
            cfg.GroundLineup.Clear();
            cfg.MonsterLineup.Clear();
            cfg.ShipLineup.Clear();

            if (player.Faction == SquadFaction.Expedition)
            {
                cfg.GroundLineup.Add("anu_cls_sucateiro");
                cfg.GroundLineup.Add("anu_cls_bio_alquimista");
                cfg.MonsterLineup.Add("anu_mon_mecha_raccoon_scrapper");
                cfg.MonsterLineup.Add("anu_mon_mecha_bee_sentinel");
                cfg.ShipLineup.Add("anu_ship_ship_falcon_light");
            }
            else if (player.Faction == SquadFaction.Void)
            {
                cfg.GroundLineup.Add(SquadCatalog.VoidMelee);
                cfg.GroundLineup.Add(SquadCatalog.VoidRanged);
                cfg.MonsterLineup.Add("arc_mon_khardun_scout_weak");
                cfg.MonsterLineup.Add("arc_mon_khardun_lava_crab");
                cfg.ShipLineup.Add("arc_ship_ship_archon_void_scythe");
            }
        }

        public static void TickWaves(SquadBattleSim sim, float dt)
        {
            if (sim == null || sim.IsOver) return;
            UpdateHeroEscortUnits(sim);

            for (int f = 1; f <= 2; f++)
            {
                var fac = (SquadFaction)f;
                var p = sim.Player(fac);
                if (p.Defeated || !p.WaveConfig.AutoWavesEnabled) continue;

                // Durante o tutorial de Terra Nova, segura ondas Arconde nos Passos 1-3
                // e segura ondas ANU ate que a primeira Base Principal seja concluida.
                if (sim.TerraNovaTutorial != null)
                {
                    if (fac == SquadFaction.Void && sim.TerraNovaTutorial.ShouldHoldEnemyWaves) continue;
                    if (fac == SquadFaction.Expedition && sim.TerraNovaTutorial.IsActive
                        && !sim.TerraNovaTutorial.BaseEstablished && !HasCompletedMainBase(sim, fac))
                        continue;
                }

                p.WaveConfig.WaveTimer -= dt;
                if (p.WaveConfig.WaveTimer > 0f) continue;

                // Se atingiu o limite de tropas de onda, segura em atraso curto em vez de reiniciar o intervalo inteiro
                if (CountActiveWaveUnits(sim, fac) >= MaxActiveWaveUnits)
                {
                    p.WaveConfig.WaveTimer = CapRetryDelaySeconds;
                    continue;
                }

                int groundLv = p.GetStructureLevel(SquadStructureBranch.GroundBarracks);
                int monsterLv = p.GetStructureLevel(SquadStructureBranch.MonsterDen);
                int shipLv = p.GetStructureLevel(SquadStructureBranch.ShipHangar);
                float cadenceBonus = Math.Max(0, groundLv - 1) * 0.05f
                    + Math.Max(0, monsterLv - 1) * 0.025f
                    + Math.Max(0, shipLv - 1) * 0.025f;
                float cadenceScale = Math.Max(0.68f, 1f - cadenceBonus);
                if (p.WaveConfig.Preset == SquadWavePreset.Rush) cadenceScale *= 0.85f;
                else if (p.WaveConfig.Preset == SquadWavePreset.Siege) cadenceScale *= 1.12f;
                p.WaveConfig.WaveTimer = Math.Max(12f, p.WaveConfig.WaveIntervalSeconds * cadenceScale);
                DispatchWave(sim, fac);
            }
        }

        public static int DispatchWave(SquadBattleSim sim, SquadFaction faction)
        {
            if (sim == null || sim.IsOver || faction == SquadFaction.Neutral) return 0;
            var p = sim.Player(faction);
            var cfg = p.WaveConfig;

            // Evita superlotar o campo se já há muitas tropas de onda ativas dessa facção
            if (CountActiveWaveUnits(sim, faction) >= MaxActiveWaveUnits) return 0;

            var barracks = FindBranchBuilding(sim, faction, SquadStructureBranch.GroundBarracks);
            var monsterDen = FindBranchBuilding(sim, faction, SquadStructureBranch.MonsterDen);
            var shipHangar = FindBranchBuilding(sim, faction, SquadStructureBranch.ShipHangar);

            SquadLaneId[] lanes = cfg.FocusLane == SquadLaneId.All
                ? new[] { SquadLaneId.Top, SquadLaneId.Mid, SquadLaneId.Bot }
                : new[] { cfg.FocusLane };

            SquadEntity escortHero = cfg.Preset == SquadWavePreset.HeroEscort ? FindAliveHero(sim, faction) : null;
            int waveSeed = cfg.WavesDispatched + 1;
            int spawned = 0;
            int groundLv = p.GetStructureLevel(SquadStructureBranch.GroundBarracks);
            int monsterLv = p.GetStructureLevel(SquadStructureBranch.MonsterDen);
            int shipLv = p.GetStructureLevel(SquadStructureBranch.ShipHangar);

            foreach (var lane in lanes)
            {
                var waypoints = GetWaypoints(sim.ActiveMap, lane, faction);
                Vec2 goal = waypoints[waypoints.Length - 1];

                // Avalia naves antes das tropas terrenas para nao reduzir groundCount quando nao ha nave elegivel
                bool spawnShip = shipHangar != null && (
                    cfg.Preset == SquadWavePreset.AirSuperiority ||
                    lane == SquadLaneId.Mid ||
                    shipLv >= 3 ||
                    cfg.FocusLane != SquadLaneId.All);
                string firstShipId = spawnShip
                    ? PickWaveUnit(sim, faction, SquadTroopBranch.AirShip, shipLv, cfg.ShipLineup, waveSeed + (int)lane, cfg.Preset)
                    : null;

                // 1) Tropas Terrenas (22 Classes + Únicas no Time ANU / Cripta Arconde)
                if (barracks != null)
                {
                    int groundCount = cfg.FocusLane == SquadLaneId.All ? (1 + (groundLv >= 3 ? 1 : 0)) : (2 + (groundLv >= 4 ? 1 : 0));
                    if (cfg.Preset == SquadWavePreset.Rush) groundCount += 1;
                    else if (cfg.Preset == SquadWavePreset.AirSuperiority && groundCount > 1 && !string.IsNullOrEmpty(firstShipId)) groundCount -= 1;
                    else if (cfg.Preset == SquadWavePreset.HeroEscort) groundCount += 1;

                    for (int i = 0; i < groundCount; i++)
                    {
                        string uid = PickWaveUnit(sim, faction, SquadTroopBranch.GroundClass, groundLv, cfg.GroundLineup, waveSeed + i + (int)lane, cfg.Preset);
                        if (SpawnLaneWaveUnit(sim, barracks, uid, faction, lane, waypoints, goal, groundLv, escortHero))
                            spawned++;
                    }
                }

                // 2) Tropas de Monstros (Santuário ANU / Fossa Arconde)
                bool spawnMonster = monsterDen != null && (
                    cfg.Preset == SquadWavePreset.Siege ||
                    cfg.Preset == SquadWavePreset.HeroEscort ||
                    cfg.FocusLane != SquadLaneId.All ||
                    lane == SquadLaneId.Mid ||
                    (waveSeed + (int)lane) % 2 == 0);
                if (spawnMonster)
                {
                    int monsterCount = cfg.Preset == SquadWavePreset.Siege && (lane == SquadLaneId.Mid || cfg.FocusLane != SquadLaneId.All) ? 2 : 1;
                    for (int i = 0; i < monsterCount; i++)
                    {
                        string mid = PickWaveUnit(sim, faction, SquadTroopBranch.Monster, monsterLv, cfg.MonsterLineup, waveSeed + i + (int)lane, cfg.Preset);
                        if (SpawnLaneWaveUnit(sim, monsterDen, mid, faction, lane, waypoints, goal, monsterLv, escortHero))
                            spawned++;
                    }
                }

                // 3) Tropas de Naves Aéreas (Hangar ANU / Doca Orbital Arconde)
                if (spawnShip && !string.IsNullOrEmpty(firstShipId))
                {
                    int shipCount = cfg.Preset == SquadWavePreset.AirSuperiority && (lane == SquadLaneId.Mid || shipLv >= 2 || cfg.FocusLane != SquadLaneId.All) ? 2 : 1;
                    for (int i = 0; i < shipCount; i++)
                    {
                        string sid = i == 0
                            ? firstShipId
                            : PickWaveUnit(sim, faction, SquadTroopBranch.AirShip, shipLv, cfg.ShipLineup, waveSeed + i + (int)lane, cfg.Preset);
                        if (SpawnLaneWaveUnit(sim, shipHangar, sid, faction, lane, waypoints, goal, shipLv, escortHero))
                            spawned++;
                    }
                }
            }

            if (spawned > 0)
            {
                cfg.WavesDispatched++;
                sim.Emit(new SquadEvent
                {
                    Type = SquadEventType.WaveSpawned,
                    Faction = faction,
                    Amount = spawned,
                    Point = (barracks ?? monsterDen ?? shipHangar)?.Pos ?? Vec2.Zero,
                    Text = faction == SquadFaction.Expedition
                        ? $"Onda ANU #{cfg.WavesDispatched} despachada ({spawned} tropas)"
                        : $"Onda Arconde #{cfg.WavesDispatched} avançando ({spawned} tropas)"
                });
            }
            return spawned;
        }

        private static int CountActiveWaveUnits(SquadBattleSim sim, SquadFaction faction)
        {
            int activeWaveUnits = 0;
            foreach (var e in sim.Entities)
                if (e.Faction == faction && e.Alive && e.IsWaveUnit) activeWaveUnits++;
            return activeWaveUnits;
        }

        private static bool HasCompletedMainBase(SquadBattleSim sim, SquadFaction faction)
        {
            foreach (var e in sim.Entities)
                if (e.IsCompleteBuilding && e.Faction == faction && e.Building != null && e.Building.IsMain)
                    return true;
            return false;
        }

        private static void RegisterEscortUnit(SquadBattleSim sim, int unitId)
        {
            var registry = EscortUnitsBySim.GetOrCreateValue(sim);
            lock (registry)
            {
                registry.UnitIds.Add(unitId);
            }
        }

        private static void UpdateHeroEscortUnits(SquadBattleSim sim)
        {
            if (!EscortUnitsBySim.TryGetValue(sim, out var registry)) return;

            lock (registry)
            {
                if (registry.UnitIds.Count == 0) return;
                registry.SnapshotBuffer.Clear();
                registry.RemoveBuffer.Clear();
                foreach (int id in registry.UnitIds)
                    registry.SnapshotBuffer.Add(id);

                SquadEntity expHero = null;
                SquadEntity voidHero = null;
                bool expHeroLoaded = false;
                bool voidHeroLoaded = false;

                for (int i = 0; i < registry.SnapshotBuffer.Count; i++)
                {
                    int unitId = registry.SnapshotBuffer[i];
                    var u = sim.GetAlive(unitId);
                    if (u == null || !u.Alive || !u.IsWaveUnit || u.Queue.Count > 0)
                    {
                        registry.RemoveBuffer.Add(unitId);
                        continue;
                    }

                    // Nao sobrescreve ordens manuais dadas pelo jogador
                    if (u.Order.Type != SquadOrderType.AttackMove && u.Order.Type != SquadOrderType.None)
                    {
                        registry.RemoveBuffer.Add(unitId);
                        continue;
                    }

                    var p = sim.Player(u.Faction);
                    if (p.Defeated)
                    {
                        registry.RemoveBuffer.Add(unitId);
                        continue;
                    }

                    SquadEntity hero = null;
                    if (p.WaveConfig.Preset == SquadWavePreset.HeroEscort)
                    {
                        if (u.Faction == SquadFaction.Expedition)
                        {
                            if (!expHeroLoaded) { expHero = FindAliveHero(sim, SquadFaction.Expedition); expHeroLoaded = true; }
                            hero = expHero;
                        }
                        else if (u.Faction == SquadFaction.Void)
                        {
                            if (!voidHeroLoaded) { voidHero = FindAliveHero(sim, SquadFaction.Void); voidHeroLoaded = true; }
                            hero = voidHero;
                        }
                    }

                    if (hero == null)
                    {
                        // Heroi morreu ou preset mudou: retoma o avanco da rota a partir do proximo waypoint a frente
                        var lane = u.AssignedLane == SquadLaneId.All ? SquadLaneId.Mid : u.AssignedLane;
                        var wps = GetWaypoints(sim.ActiveMap, lane, u.Faction);
                        u.LaneWaypointIndex = FindResumeWaypointIndex(wps, u.Pos);
                        sim.IssueOrder(u, SquadOrder.LanePush(lane, wps[wps.Length - 1]));
                        registry.RemoveBuffer.Add(unitId);
                        continue;
                    }

                    if (u.Order.Type == SquadOrderType.None)
                    {
                        if (Vec2.SqrDistance(u.Pos, hero.Pos) > EscortResumeRadiusSqr)
                            sim.IssueOrder(u, SquadOrder.AttackMove(hero.Pos));
                    }
                    else if (Vec2.SqrDistance(u.Order.Point, hero.Pos) > EscortUpdateMoveThresholdSqr)
                    {
                        u.Order.Point = hero.Pos;
                        if (u.TargetId == 0)
                            u.Path.Clear();
                    }
                }

                for (int i = 0; i < registry.RemoveBuffer.Count; i++)
                    registry.UnitIds.Remove(registry.RemoveBuffer[i]);
            }
        }

        private static int FindResumeWaypointIndex(Vec2[] wps, Vec2 pos)
        {
            if (wps == null || wps.Length == 0) return 0;
            int closest = 0;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < wps.Length; i++)
            {
                float sqr = Vec2.SqrDistance(pos, wps[i]);
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    closest = i;
                }
            }
            if (closest < wps.Length - 1)
            {
                Vec2 seg = wps[closest + 1] - wps[closest];
                Vec2 rel = pos - wps[closest];
                if (rel.X * seg.X + rel.Z * seg.Z > 0f)
                    return closest + 1;
            }
            return closest;
        }

        private static bool SpawnLaneWaveUnit(SquadBattleSim sim, SquadEntity spawner, string unitId, SquadFaction faction,
            SquadLaneId lane, Vec2[] waypoints, Vec2 goal, int structureLevel, SquadEntity escortHero = null)
        {
            if (string.IsNullOrEmpty(unitId)) return false;
            var def = SquadCatalog.Unit(unitId);
            if (def == null) return false;

            float half = spawner.Footprint * SquadGrid.TileSize * 0.5f + 1.4f;
            var targetDirPoint = escortHero != null ? escortHero.Pos : waypoints[0];
            var dir = (targetDirPoint - spawner.Pos).Normalized;
            if (dir.SqrLength < 0.01f) dir = faction == SquadFaction.Void ? new Vec2(-0.7f, -0.7f) : new Vec2(0.7f, 0.7f);
            var u = sim.SpawnUnit(unitId, faction, spawner.Pos + dir * half);
            if (u == null) return false;

            float statScale = SquadStructureUpgradeRules.TroopWaveStatScale(structureLevel);
            u.MaxHp = (float)Math.Round(u.MaxHp * statScale);
            u.Hp = u.MaxHp;
            u.IsWaveUnit = true;
            u.AssignedLane = lane;
            u.LaneWaypointIndex = 0;
            if (escortHero != null)
            {
                sim.IssueOrder(u, SquadOrder.AttackMove(escortHero.Pos));
                RegisterEscortUnit(sim, u.Id);
            }
            else
            {
                sim.IssueOrder(u, SquadOrder.LanePush(lane, goal));
            }
            return true;
        }

        private static bool IsEligibleWaveUnit(SquadBattleSim sim, SquadUnitDef d, SquadFaction faction, SquadTroopBranch branch, int structureLevel)
        {
            if (d == null) return false;
            if (d.Faction != faction) return false;
            if (d.Branch != branch) return false;
            if (d.Role == SquadUnitRole.Worker) return false;
            if (SquadStructureUpgradeRules.RequiredBuildingLevelForUnit(d) > structureLevel) return false;
            if (sim != null && !string.IsNullOrEmpty(d.RequiresBuilding) && !sim.HasCompleted(faction, d.RequiresBuilding))
                return false;
            return true;
        }

        private static string PickWaveUnit(SquadBattleSim sim, SquadFaction faction, SquadTroopBranch branch, int structureLevel, List<string> preferred, int selector, SquadWavePreset preset)
        {
            // Filtra a escalação escolhida pelo jogador respeitando facção, ramo, pré-requisito e nível da estrutura
            var validPreferred = new List<string>();
            if (preferred != null)
            {
                foreach (var id in preferred)
                {
                    var d = SquadCatalog.Unit(id);
                    if (IsEligibleWaveUnit(sim, d, faction, branch, structureLevel))
                        validPreferred.Add(id);
                }
            }
            if (validPreferred.Count > 0)
                return validPreferred[Math.Abs(selector) % validPreferred.Count];

            // Fallback automático para todas as unidades desbloqueadas daquele ramo
            var pool = new List<SquadUnitDef>();
            foreach (var d in SquadCatalog.AllUnits)
            {
                if (IsEligibleWaveUnit(sim, d, faction, branch, structureLevel))
                    pool.Add(d);
            }
            if (pool.Count == 0) return null;

            // Respeita o preset mesmo no fallback quando a escalacao preferida ainda esta bloqueada por nivel
            List<SquadUnitDef> presetPool = null;
            switch (preset)
            {
                case SquadWavePreset.Rush:
                    presetPool = pool.FindAll(u => u.Role != SquadUnitRole.Siege);
                    if (presetPool.Count > 0)
                    {
                        presetPool.Sort((a, b) => a.CostMinerals.CompareTo(b.CostMinerals));
                        int take = Math.Min(2, presetPool.Count);
                        return presetPool[Math.Abs(selector) % take].Id;
                    }
                    break;
                case SquadWavePreset.Siege:
                    presetPool = pool.FindAll(u =>
                        u.Role == SquadUnitRole.Siege || u.Role == SquadUnitRole.Elite || u.Role == SquadUnitRole.Melee
                        || (u.Tags & SquadUnitTags.Massive) != 0 || u.AttackType == SquadAttackType.Siege);
                    break;
                case SquadWavePreset.AirSuperiority:
                    // Separa claramente camada Cosmic vs Air + suporta GravityPull e Detectores antiaereos
                    var cosmicPool = pool.FindAll(u => u.ResolveAltitudeLayer() == SquadAltitudeLayer.Cosmic);
                    var airPool = pool.FindAll(u => u.ResolveAltitudeLayer() == SquadAltitudeLayer.Air);
                    var antiCosmicSupport = pool.FindAll(u =>
                        HasUnitAbilityKind(u, SquadAbilityKind.GravityPull)
                        || u.IsDetector || (u.Tags & SquadUnitTags.Detector) != 0
                        || (u.ResolveDefaultTargetLayers() & SquadAltitudeLayer.Cosmic) != 0);
                    if (cosmicPool.Count > 0 || airPool.Count > 0)
                    {
                        presetPool = new List<SquadUnitDef>();
                        if (cosmicPool.Count > 0 && (Math.Abs(selector) % 2 == 0 || airPool.Count == 0))
                            presetPool.AddRange(cosmicPool);
                        else if (airPool.Count > 0)
                            presetPool.AddRange(airPool);
                        if (antiCosmicSupport.Count > 0 && Math.Abs(selector) % 3 == 0)
                            presetPool.AddRange(antiCosmicSupport);
                    }
                    else if (antiCosmicSupport.Count > 0)
                    {
                        presetPool = antiCosmicSupport;
                    }
                    else
                    {
                        presetPool = pool.FindAll(u => u.CanTargetAir && u.IsRanged);
                    }
                    break;
                case SquadWavePreset.HeroEscort:
                    presetPool = pool.FindAll(u =>
                        u.Role == SquadUnitRole.Caster || u.HealPower > 0 || u.Role == SquadUnitRole.Melee
                        || u.IsDetector || (u.Tags & SquadUnitTags.Detector) != 0
                        || HasUnitAbilityKind(u, SquadAbilityKind.Shield) || HasUnitAbilityKind(u, SquadAbilityKind.Dispel));
                    break;
            }
            if (presetPool != null && presetPool.Count > 0)
                pool = presetPool;

            // Privilegia unidades de tier próximo ao nível atual da estrutura
            var topTier = pool.FindAll(u => SquadStructureUpgradeRules.RequiredBuildingLevelForUnit(u) >= Math.Max(1, structureLevel - 1));
            var chosenPool = topTier.Count > 0 ? topTier : pool;
            return chosenPool[Math.Abs(selector) % chosenPool.Count].Id;
        }

        private static bool HasUnitAbilityKind(SquadUnitDef u, SquadAbilityKind kind)
        {
            if (u?.UnitAbilities == null) return false;
            for (int i = 0; i < u.UnitAbilities.Length; i++)
                if (u.UnitAbilities[i] != null && u.UnitAbilities[i].Kind == kind) return true;
            return false;
        }

        private static SquadEntity FindAliveHero(SquadBattleSim sim, SquadFaction faction)
        {
            foreach (var e in sim.Entities)
                if (e.Alive && e.Faction == faction && e.IsHero)
                    return e;
            return null;
        }

        private static SquadEntity FindBranchBuilding(SquadBattleSim sim, SquadFaction faction, SquadStructureBranch branch)
        {
            foreach (var e in sim.Entities)
            {
                if (!e.IsCompleteBuilding || e.Faction != faction || e.Building == null) continue;
                if (e.Building.StructureBranch != branch) continue;
                if (!e.Building.SpawnsAutoWaves) continue;
                return e;
            }
            return null;
        }
    }
}
