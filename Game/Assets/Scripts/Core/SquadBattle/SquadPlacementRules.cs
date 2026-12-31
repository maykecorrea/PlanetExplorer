using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.SquadBattle
{
    public enum SquadPlacementFailReason
    {
        Ok,
        InvalidDef,
        MissingRequirement,
        NotEnoughMinerals,
        NotEnoughMetals,
        OutOfBounds,
        UnwalkableTerrain,
        FogUnexplored,
        OccupiedByBuilding,
        OccupiedByResource,
        TooCloseToMineralLine,
        BlockedByEnemyUnit,
        BlockedByNeutralCreep
    }

    public enum SquadWavePreset
    {
        Balanced = 0,
        Rush = 1,
        Siege = 2,
        AirSuperiority = 3,
        HeroEscort = 4
    }

    public readonly struct SquadTilePlacementInfo
    {
        public readonly int Tx;
        public readonly int Tz;
        public readonly SquadPlacementFailReason Reason;
        public bool IsOk => Reason == SquadPlacementFailReason.Ok;

        public SquadTilePlacementInfo(int tx, int tz, SquadPlacementFailReason reason)
        {
            Tx = tx;
            Tz = tz;
            Reason = reason;
        }
    }

    public sealed class SquadPlacementEvaluation
    {
        public Vec2 SnappedCenter;
        public SquadPlacementFailReason OverallReason;
        public readonly List<SquadTilePlacementInfo> Tiles = new List<SquadTilePlacementInfo>();
        public float AttackRange;
        public float SplashRadius;
        public float AuraOrGatherRadius;
        public List<Vec2> ResourceLinks = new List<Vec2>();
        public bool CanPlace => OverallReason == SquadPlacementFailReason.Ok;
    }

    /// <summary>
    /// Avaliacao detalhada por tile de posicionamento de estruturas RTS (estilo WC3 / StarCraft 2),
    /// incluindo bloqueio de linha mineral para nao-depositos, busca do ponto valido mais proximo,
    /// alcances de preview (torres/refinarias/santuarios/cidadela) e vinculos visuais com recursos.
    /// </summary>
    public static class SquadPlacementRules
    {
        public const float MineralLineMinClearanceTiles = 2.5f;
        public const float MineralLineMinClearanceMeters = MineralLineMinClearanceTiles * SquadGrid.TileSize;
        public const float DropoffResourceLinkRadius = 14f;
        public const float MainBaseAuraRadius = 15f;
        public const int MaxResourceLinks = 12;

        public static SquadPlacementEvaluation Evaluate(SquadBattleSim sim, SquadFaction f, string buildingId, Vec2 center)
        {
            var eval = new SquadPlacementEvaluation { SnappedCenter = center, OverallReason = SquadPlacementFailReason.InvalidDef };
            if (sim == null || string.IsNullOrEmpty(buildingId)) return eval;

            var def = SquadCatalog.Building(buildingId);
            if (def == null || def.Faction != f) return eval;

            int footprint = Math.Max(1, def.FootprintTiles);
            sim.Grid.AnchorFor(center, footprint, out int ax, out int az);
            eval.SnappedCenter = sim.Grid.CenterForAnchor(ax, az, footprint);

            PopulatePreviewRangesAndLinks(sim, f, def, eval);

            var worstTileReason = EvaluateTiles(sim, f, def, ax, az, footprint, eval.Tiles);

            var player = sim.Player(f);
            if (!sim.HasCompleted(f, def.RequiresBuilding))
                eval.OverallReason = SquadPlacementFailReason.MissingRequirement;
            else if (player.Minerals < def.CostMinerals)
                eval.OverallReason = SquadPlacementFailReason.NotEnoughMinerals;
            else if (player.Metals < def.CostMetals)
                eval.OverallReason = SquadPlacementFailReason.NotEnoughMetals;
            else
                eval.OverallReason = worstTileReason;

            return eval;
        }

        public static bool TryFindNearestValid(SquadBattleSim sim, SquadFaction f, string buildingId, Vec2 desired, int maxTileRadius, out Vec2 result)
        {
            result = desired;
            if (sim == null || string.IsNullOrEmpty(buildingId)) return false;

            var def = SquadCatalog.Building(buildingId);
            if (def == null || def.Faction != f) return false;

            var grid = sim.Grid;
            int footprint = Math.Max(1, def.FootprintTiles);
            grid.AnchorFor(desired, footprint, out int baseAx, out int baseAz);
            result = grid.CenterForAnchor(baseAx, baseAz, footprint);

            var player = sim.Player(f);
            if (player == null || !sim.HasCompleted(f, def.RequiresBuilding) || player.Minerals < def.CostMinerals || player.Metals < def.CostMetals)
                return false;

            bool isDropoffLike = IsDropoffLike(def);
            if (CanPlaceAnchor(sim, grid, f, isDropoffLike, baseAx, baseAz, footprint))
                return true;

            int maxValidAx = grid.Width - footprint;
            int maxValidAz = grid.Height - footprint;
            if (maxValidAx < 0 || maxValidAz < 0) return false;

            int dxToMap = baseAx < 0 ? -baseAx : (baseAx > maxValidAx ? baseAx - maxValidAx : 0);
            int dzToMap = baseAz < 0 ? -baseAz : (baseAz > maxValidAz ? baseAz - maxValidAz : 0);
            int startR = Math.Max(1, Math.Max(dxToMap, dzToMap));

            int maxDistX = Math.Max(Math.Abs(baseAx), Math.Abs(maxValidAx - baseAx));
            int maxDistZ = Math.Max(Math.Abs(baseAz), Math.Abs(maxValidAz - baseAz));
            int gridBoundR = Math.Max(maxDistX, maxDistZ);
            int maxR = Math.Min(Math.Max(0, maxTileRadius), gridBoundR);
            if (startR > maxR) return false;

            for (int r = startR; r <= maxR; r++)
            {
                bool foundInRing = false;
                float bestDistSqr = float.MaxValue;
                Vec2 bestCenter = result;

                int minDz = Math.Max(-r, -baseAz);
                int maxDz = Math.Min(r, maxValidAz - baseAz);
                int minDx = Math.Max(-r, -baseAx);
                int maxDx = Math.Min(r, maxValidAx - baseAx);
                if (minDz > maxDz || minDx > maxDx) continue;

                bool testLeft = -r >= minDx && -r <= maxDx;
                bool testRight = r >= minDx && r <= maxDx;

                for (int dz = minDz; dz <= maxDz; dz++)
                {
                    if (dz == -r || dz == r)
                    {
                        for (int dx = minDx; dx <= maxDx; dx++)
                        {
                            TryUpdateBest(sim, grid, f, isDropoffLike, baseAx + dx, baseAz + dz, footprint, desired,
                                ref foundInRing, ref bestDistSqr, ref bestCenter);
                        }
                    }
                    else
                    {
                        if (testLeft)
                            TryUpdateBest(sim, grid, f, isDropoffLike, baseAx - r, baseAz + dz, footprint, desired,
                                ref foundInRing, ref bestDistSqr, ref bestCenter);
                        if (testRight)
                            TryUpdateBest(sim, grid, f, isDropoffLike, baseAx + r, baseAz + dz, footprint, desired,
                                ref foundInRing, ref bestDistSqr, ref bestCenter);
                    }
                }

                if (foundInRing)
                {
                    result = bestCenter;
                    return true;
                }
            }

            return false;
        }

        public static string FailReasonTextPt(SquadPlacementFailReason r)
        {
            switch (r)
            {
                case SquadPlacementFailReason.Ok: return "";
                case SquadPlacementFailReason.InvalidDef: return "Estrutura inválida para esta facção.";
                case SquadPlacementFailReason.MissingRequirement: return "Requisito de tecnologia ou estrutura não cumprido.";
                case SquadPlacementFailReason.NotEnoughMinerals: return "Cristais insuficientes.";
                case SquadPlacementFailReason.NotEnoughMetals: return "Metal insuficiente.";
                case SquadPlacementFailReason.OutOfBounds: return "Fora dos limites do mapa.";
                case SquadPlacementFailReason.UnwalkableTerrain: return "Terreno bloqueado ou intransponível.";
                case SquadPlacementFailReason.FogUnexplored: return "Área não explorada pela sua facção.";
                case SquadPlacementFailReason.OccupiedByBuilding: return "Espaço ocupado por outra estrutura.";
                case SquadPlacementFailReason.OccupiedByResource: return "Espaço ocupado por depósito de recurso.";
                case SquadPlacementFailReason.TooCloseToMineralLine: return "Muito próximo da linha mineral (mínimo 2,5 células).";
                case SquadPlacementFailReason.BlockedByEnemyUnit: return "Bloqueado por unidade inimiga.";
                case SquadPlacementFailReason.BlockedByNeutralCreep: return "Bloqueado por criatura neutra.";
                default: return "Não é possível construir aqui.";
            }
        }

        private static bool IsDropoffLike(SquadBuildingDef def)
            => def != null && (def.IsDropoff || def.StructureBranch == SquadStructureBranch.MineRefinery);

        private static void TryUpdateBest(
            SquadBattleSim sim,
            SquadGrid grid,
            SquadFaction f,
            bool isDropoffLike,
            int ax,
            int az,
            int footprint,
            Vec2 desired,
            ref bool foundInRing,
            ref float bestDistSqr,
            ref Vec2 bestCenter)
        {
            Vec2 candidate = grid.CenterForAnchor(ax, az, footprint);
            float d2 = Vec2.SqrDistance(candidate, desired);
            if (foundInRing && d2 >= bestDistSqr) return;
            if (!CanPlaceAnchor(sim, grid, f, isDropoffLike, ax, az, footprint)) return;

            foundInRing = true;
            bestDistSqr = d2;
            bestCenter = candidate;
        }

        private static bool CanPlaceAnchor(
            SquadBattleSim sim,
            SquadGrid grid,
            SquadFaction f,
            bool isDropoffLike,
            int ax,
            int az,
            int footprint)
        {
            for (int z = az; z < az + footprint; z++)
            {
                for (int x = ax; x < ax + footprint; x++)
                {
                    if (!grid.InBounds(x, z)) return false;
                    if (grid.IsTerrainBlocked(x, z)) return false;
                    if (sim.FogEnabled && !sim.Fog.IsExplored(f, x, z)) return false;
                    if (grid.OccupantAt(x, z) != 0) return false;
                }
            }

            float halfTile = SquadGrid.TileSize * 0.5f;
            float halfFootprint = footprint * halfTile;
            Vec2 center = grid.CenterForAnchor(ax, az, footprint);
            float minCx = (ax + 0.5f) * SquadGrid.TileSize;
            float maxCx = (ax + footprint - 0.5f) * SquadGrid.TileSize;
            float minCz = (az + 0.5f) * SquadGrid.TileSize;
            float maxCz = (az + footprint - 0.5f) * SquadGrid.TileSize;
            float minDistSqr = MineralLineMinClearanceMeters * MineralLineMinClearanceMeters - 1e-4f;

            for (int i = 0; i < sim.Entities.Count; i++)
            {
                var e = sim.Entities[i];
                if (!e.Alive) continue;

                if (e.IsUnitLike && e.Faction != f)
                {
                    if (e.IsEffectivelyFlying || !sim.IsVisibleTo(f, e))
                        continue;
                    if (Math.Abs(e.Pos.X - center.X) < halfFootprint + e.Radius &&
                        Math.Abs(e.Pos.Z - center.Z) < halfFootprint + e.Radius)
                    {
                        return false;
                    }
                }
                else if (!isDropoffLike && e.IsResource)
                {
                    float clampedX = Math.Max(minCx, Math.Min(maxCx, e.Pos.X));
                    float clampedZ = Math.Max(minCz, Math.Min(maxCz, e.Pos.Z));
                    float rdx = e.Pos.X - clampedX;
                    float rdz = e.Pos.Z - clampedZ;
                    if (rdx * rdx + rdz * rdz >= minDistSqr) continue;

                    for (int z = az; z < az + footprint; z++)
                    {
                        for (int x = ax; x < ax + footprint; x++)
                        {
                            if (Vec2.SqrDistance(grid.TileCenter(x, z), e.Pos) < minDistSqr)
                                return false;
                        }
                    }
                }
            }

            return true;
        }

        private static SquadPlacementFailReason EvaluateTiles(
            SquadBattleSim sim,
            SquadFaction f,
            SquadBuildingDef def,
            int ax,
            int az,
            int footprint,
            List<SquadTilePlacementInfo> outTiles)
        {
            var grid = sim.Grid;
            var worst = SquadPlacementFailReason.Ok;
            float halfTile = SquadGrid.TileSize * 0.5f;
            bool isDropoffLike = IsDropoffLike(def);

            for (int z = az; z < az + footprint; z++)
            {
                for (int x = ax; x < ax + footprint; x++)
                {
                    var reason = EvaluateSingleTile(sim, grid, f, isDropoffLike, x, z, halfTile);
                    outTiles.Add(new SquadTilePlacementInfo(x, z, reason));
                    if (PriorityOf(reason) > PriorityOf(worst))
                        worst = reason;
                }
            }

            return worst;
        }

        private static SquadPlacementFailReason EvaluateSingleTile(
            SquadBattleSim sim,
            SquadGrid grid,
            SquadFaction f,
            bool isDropoffLike,
            int tx,
            int tz,
            float halfTile)
        {
            if (!grid.InBounds(tx, tz))
                return SquadPlacementFailReason.OutOfBounds;

            if (grid.IsTerrainBlocked(tx, tz))
                return SquadPlacementFailReason.UnwalkableTerrain;

            if (sim.FogEnabled && !sim.Fog.IsExplored(f, tx, tz))
                return SquadPlacementFailReason.FogUnexplored;

            int occ = grid.OccupantAt(tx, tz);
            if (occ != 0)
            {
                var occEnt = sim.GetAlive(occ) ?? sim.Get(occ);
                return occEnt != null && occEnt.IsResource
                    ? SquadPlacementFailReason.OccupiedByResource
                    : SquadPlacementFailReason.OccupiedByBuilding;
            }

            Vec2 tileCenter = grid.TileCenter(tx, tz);
            bool blockedByNeutral = false;
            bool tooCloseToMineral = false;
            float minDistSqr = MineralLineMinClearanceMeters * MineralLineMinClearanceMeters;

            for (int i = 0; i < sim.Entities.Count; i++)
            {
                var e = sim.Entities[i];
                if (!e.Alive) continue;

                if (e.IsUnitLike && e.Faction != f)
                {
                    if (e.IsEffectivelyFlying || !sim.IsVisibleTo(f, e))
                        continue;
                    if (Math.Abs(e.Pos.X - tileCenter.X) < halfTile + e.Radius &&
                        Math.Abs(e.Pos.Z - tileCenter.Z) < halfTile + e.Radius)
                    {
                        if (e.Faction == SquadFaction.Neutral)
                            blockedByNeutral = true;
                        else
                            return SquadPlacementFailReason.BlockedByEnemyUnit;
                    }
                }
                else if (!isDropoffLike && e.IsResource)
                {
                    if (Vec2.SqrDistance(tileCenter, e.Pos) < minDistSqr - 1e-4f)
                        tooCloseToMineral = true;
                }
            }

            if (blockedByNeutral)
                return SquadPlacementFailReason.BlockedByNeutralCreep;

            return tooCloseToMineral
                ? SquadPlacementFailReason.TooCloseToMineralLine
                : SquadPlacementFailReason.Ok;
        }

        private static void PopulatePreviewRangesAndLinks(
            SquadBattleSim sim,
            SquadFaction f,
            SquadBuildingDef def,
            SquadPlacementEvaluation eval)
        {
            int branchLv = sim.Player(f).GetStructureLevel(def.StructureBranch);

            bool canAttack = def.AttackDamage > 0 && (!def.IsMain || sim.IsPlanetaryConquestMode);
            if (canAttack && def.AttackRange > 0f)
            {
                eval.AttackRange = def.AttackRange + SquadStructureUpgradeRules.TowerRangeBonus(branchLv);
                eval.SplashRadius = Math.Max(def.AttackSplashRadius, SquadStructureUpgradeRules.TowerSplashRadius(branchLv));
            }
            else
            {
                eval.AttackRange = 0f;
                eval.SplashRadius = 0f;
            }

            bool isDropoffLike = IsDropoffLike(def);
            bool isSanctum = def.Id == SquadCatalog.ExpSanctum || def.Id == SquadCatalog.VoidSanctum;
            bool isMainOrDropoff = def.IsMain || isDropoffLike;
            if (def.IsMain || isSanctum)
            {
                eval.AuraOrGatherRadius = MainBaseAuraRadius;
            }
            else if (isDropoffLike)
            {
                eval.AuraOrGatherRadius = DropoffResourceLinkRadius;
            }

            if (!isMainOrDropoff) return;

            var nearby = new List<(float DistSqr, Vec2 Pos)>();
            float linkRadSqr = DropoffResourceLinkRadius * DropoffResourceLinkRadius;
            for (int i = 0; i < sim.Entities.Count; i++)
            {
                var e = sim.Entities[i];
                if (!e.Alive || !e.IsResource) continue;
                float d2 = Vec2.SqrDistance(eval.SnappedCenter, e.Pos);
                if (d2 <= linkRadSqr)
                    nearby.Add((d2, e.Pos));
            }

            nearby.Sort((a, b) => a.DistSqr.CompareTo(b.DistSqr));
            int count = Math.Min(MaxResourceLinks, nearby.Count);
            for (int i = 0; i < count; i++)
                eval.ResourceLinks.Add(nearby[i].Pos);
        }

        private static int PriorityOf(SquadPlacementFailReason r)
        {
            switch (r)
            {
                case SquadPlacementFailReason.OutOfBounds: return 8;
                case SquadPlacementFailReason.UnwalkableTerrain: return 7;
                case SquadPlacementFailReason.OccupiedByBuilding: return 6;
                case SquadPlacementFailReason.OccupiedByResource: return 5;
                case SquadPlacementFailReason.BlockedByEnemyUnit: return 4;
                case SquadPlacementFailReason.BlockedByNeutralCreep: return 3;
                case SquadPlacementFailReason.FogUnexplored: return 2;
                case SquadPlacementFailReason.TooCloseToMineralLine: return 1;
                default: return 0;
            }
        }
    }
}
