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
        BlockedByEnemyUnit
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
    /// alcances de preview (torres/refinarias/silos/cidadela) e vinculos visuais com recursos.
    /// </summary>
    public static class SquadPlacementRules
    {
        public const float MineralLineMinClearanceTiles = 2.5f;
        public const float MineralLineMinClearanceMeters = MineralLineMinClearanceTiles * SquadGrid.TileSize;
        public const float DropoffResourceLinkRadius = 14f;
        public const float MainBaseAuraRadius = 15f;
        public const float SupplyAuraRadius = 6f;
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

            int footprint = Math.Max(1, def.FootprintTiles);
            var initial = Evaluate(sim, f, buildingId, desired);
            result = initial.SnappedCenter;
            if (initial.CanPlace) return true;

            var player = sim.Player(f);
            if (!sim.HasCompleted(f, def.RequiresBuilding) || player.Minerals < def.CostMinerals || player.Metals < def.CostMetals)
                return false;

            sim.Grid.AnchorFor(desired, footprint, out int baseAx, out int baseAz);
            int maxR = Math.Max(0, maxTileRadius);

            for (int r = 1; r <= maxR; r++)
            {
                bool foundInRing = false;
                float bestDistSqr = float.MaxValue;
                Vec2 bestCenter = result;

                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Abs(dx) != r && Math.Abs(dz) != r) continue;
                        Vec2 candidate = sim.Grid.CenterForAnchor(baseAx + dx, baseAz + dz, footprint);
                        var ev = Evaluate(sim, f, buildingId, candidate);
                        if (!ev.CanPlace) continue;

                        float d2 = Vec2.SqrDistance(ev.SnappedCenter, desired);
                        if (!foundInRing || d2 < bestDistSqr)
                        {
                            foundInRing = true;
                            bestDistSqr = d2;
                            bestCenter = ev.SnappedCenter;
                        }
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
                default: return "Não é possível construir aqui.";
            }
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

            for (int z = az; z < az + footprint; z++)
            {
                for (int x = ax; x < ax + footprint; x++)
                {
                    var reason = EvaluateSingleTile(sim, grid, f, def, x, z, halfTile);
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
            SquadBuildingDef def,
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
            bool tooCloseToMineral = false;
            float minDistSqr = MineralLineMinClearanceMeters * MineralLineMinClearanceMeters;

            for (int i = 0; i < sim.Entities.Count; i++)
            {
                var e = sim.Entities[i];
                if (!e.Alive) continue;

                if (e.IsUnitLike && e.Faction != f)
                {
                    if (Math.Abs(e.Pos.X - tileCenter.X) < halfTile + e.Radius &&
                        Math.Abs(e.Pos.Z - tileCenter.Z) < halfTile + e.Radius)
                    {
                        return SquadPlacementFailReason.BlockedByEnemyUnit;
                    }
                }
                else if (!def.IsDropoff && e.IsResource)
                {
                    if (Vec2.SqrDistance(tileCenter, e.Pos) < minDistSqr - 1e-4f)
                        tooCloseToMineral = true;
                }
            }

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

            if (def.AttackRange > 0f)
            {
                eval.AttackRange = def.StructureBranch == SquadStructureBranch.Tower
                    ? def.AttackRange + SquadStructureUpgradeRules.TowerRangeBonus(branchLv)
                    : def.AttackRange;
            }

            if (def.StructureBranch == SquadStructureBranch.Tower)
            {
                eval.SplashRadius = Math.Max(def.AttackSplashRadius, SquadStructureUpgradeRules.TowerSplashRadius(branchLv));
            }
            else
            {
                eval.SplashRadius = def.AttackSplashRadius;
            }

            bool isMainOrDropoff = def.IsMain || def.IsDropoff || def.StructureBranch == SquadStructureBranch.MineRefinery;
            if (def.IsMain)
            {
                eval.AuraOrGatherRadius = MainBaseAuraRadius;
            }
            else if (def.IsDropoff || def.StructureBranch == SquadStructureBranch.MineRefinery)
            {
                eval.AuraOrGatherRadius = DropoffResourceLinkRadius;
            }
            else if (def.SupplyProvided > 0)
            {
                eval.AuraOrGatherRadius = SupplyAuraRadius;
            }
            else if (def.Id == SquadCatalog.ExpSanctum || def.Id == SquadCatalog.VoidSanctum)
            {
                eval.AuraOrGatherRadius = MainBaseAuraRadius;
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
                case SquadPlacementFailReason.OutOfBounds: return 7;
                case SquadPlacementFailReason.UnwalkableTerrain: return 6;
                case SquadPlacementFailReason.OccupiedByBuilding: return 5;
                case SquadPlacementFailReason.OccupiedByResource: return 4;
                case SquadPlacementFailReason.BlockedByEnemyUnit: return 3;
                case SquadPlacementFailReason.FogUnexplored: return 2;
                case SquadPlacementFailReason.TooCloseToMineralLine: return 1;
                default: return 0;
            }
        }
    }
}
