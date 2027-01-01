using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>Ordem ativa de evolucao temporizada (Nv.1 -> Nv.5) de um ramo estrutural da base RTS.</summary>
    [Serializable]
    public sealed class SquadStructureUpgradeOrder
    {
        public SquadStructureBranch Branch;
        public int TargetLevel;
        public float TotalSeconds;
        public float RemainingSeconds;
        public int AnchorEntityId;
        public Vec2 AnchorPos;
        public int PaidCrystals;
        public int PaidMetals;

        public float Progress01
        {
            get
            {
                if (float.IsNaN(TotalSeconds) || float.IsInfinity(TotalSeconds) || TotalSeconds <= 0f) return 1f;
                float raw = 1f - RemainingSeconds / TotalSeconds;
                if (float.IsNaN(raw) || float.IsInfinity(raw)) return 1f;
                return Math.Max(0f, Math.Min(1f, raw));
            }
        }
    }

    /// <summary>
    /// Regras puras C# (sem UnityEngine) para evolucoes temporizadas de estruturas RTS
    /// em todos os 10 ramos de <see cref="SquadStructureBranch"/> (ANU e Arconde).
    /// </summary>
    public static class SquadStructureUpgradeTimerRules
    {
        public const float CancelRefundRatio = 0.75f;

        /// <summary>Duracao deterministica em segundos para evoluir o ramo ate <paramref name="nextLevel"/> (2..5).</summary>
        public static float GetUpgradeDurationSeconds(SquadStructureBranch branch, int nextLevel)
        {
            if (branch == SquadStructureBranch.None) return 0f;
            int lv = Math.Max(2, Math.Min(SquadStructureUpgradeRules.MaxLevel, nextLevel));
            switch (branch)
            {
                case SquadStructureBranch.Citadel:
                    return lv == 2 ? 18f : lv == 3 ? 28f : lv == 4 ? 40f : 55f;
                case SquadStructureBranch.MineRefinery:
                case SquadStructureBranch.Tower:
                case SquadStructureBranch.SupplyPylon:
                    return lv == 2 ? 10f : lv == 3 ? 15f : lv == 4 ? 22f : 30f;
                case SquadStructureBranch.GroundBarracks:
                case SquadStructureBranch.MonsterDen:
                case SquadStructureBranch.ShipHangar:
                case SquadStructureBranch.GeneralAltar:
                case SquadStructureBranch.Sanctum:
                case SquadStructureBranch.Forge:
                default:
                    return lv == 2 ? 12f : lv == 3 ? 18f : lv == 4 ? 26f : 36f;
            }
        }

        public static bool IsUpgrading(SquadPlayerState player, SquadStructureBranch branch)
        {
            return player != null && branch != SquadStructureBranch.None && player.ActiveStructureUpgrades.ContainsKey(branch);
        }

        public static SquadCommandResult TryStartUpgrade(
            SquadBattleSim sim,
            SquadFaction faction,
            SquadStructureBranch branch,
            out SquadStructureUpgradeOrder order)
        {
            order = null;
            if (sim == null || sim.IsOver)
                return SquadCommandResult.Invalid;
            if (faction == SquadFaction.Neutral || !Enum.IsDefined(typeof(SquadFaction), faction))
                return SquadCommandResult.Invalid;
            if (branch == SquadStructureBranch.None || !Enum.IsDefined(typeof(SquadStructureBranch), branch))
                return SquadCommandResult.Invalid;

            var player = sim.Player(faction);
            if (player == null || player.Defeated) return SquadCommandResult.Invalid;
            if (player.ActiveStructureUpgrades.ContainsKey(branch))
                return SquadCommandResult.NotReady;

            var check = SquadStructureUpgradeRules.CanUpgrade(sim, faction, branch);
            if (check != SquadCommandResult.Ok)
                return check;

            var spec = SquadStructureUpgradeRules.GetUpgradeSpec(player, branch, faction);
            float duration = GetUpgradeDurationSeconds(branch, spec.NextLevel);
            if (duration <= 0f)
                return SquadCommandResult.Invalid;

            player.Minerals -= spec.CostMinerals;
            player.Metals -= spec.CostMetals;

            ResolveBranchAnchor(sim.Entities, faction, branch, out int anchorId, out Vec2 anchorPos, out int _);

            order = new SquadStructureUpgradeOrder
            {
                Branch = branch,
                TargetLevel = spec.NextLevel,
                TotalSeconds = duration,
                RemainingSeconds = duration,
                AnchorEntityId = anchorId,
                AnchorPos = anchorPos,
                PaidCrystals = spec.CostMinerals,
                PaidMetals = spec.CostMetals
            };
            player.ActiveStructureUpgrades[branch] = order;

            for (int i = 0; i < sim.Entities.Count; i++)
            {
                var e = sim.Entities[i];
                if (!IsMatchingLiveBranchBuilding(e, faction, branch)) continue;
                StampEntityUpgradeState(e, order);
            }

            sim.Emit(new SquadEvent
            {
                Type = SquadEventType.StructureUpgradeStarted,
                SourceId = anchorId,
                Point = anchorPos,
                Faction = faction,
                Amount = spec.NextLevel,
                Text = $"{spec.TitlePt} Nv.{spec.NextLevel}"
            });

            return SquadCommandResult.Ok;
        }

        public static void TickUpgrades(SquadBattleSim sim, SquadPlayerState player, float dt)
        {
            if (sim == null || sim.IsOver || player == null || player.Faction == SquadFaction.Neutral || player.Defeated) return;
            if (player.ActiveStructureUpgrades.Count == 0) return;
            if (dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt)) return;

            var branches = new List<SquadStructureBranch>(player.ActiveStructureUpgrades.Count);
            foreach (var kv in player.ActiveStructureUpgrades)
                branches.Add(kv.Key);
            branches.Sort((a, b) => ((int)a).CompareTo((int)b));

            for (int bi = 0; bi < branches.Count; bi++)
            {
                var branch = branches[bi];
                if (branch == SquadStructureBranch.None || !Enum.IsDefined(typeof(SquadStructureBranch), branch))
                {
                    player.ActiveStructureUpgrades.Remove(branch);
                    continue;
                }
                if (!player.ActiveStructureUpgrades.TryGetValue(branch, out var order) || order == null)
                {
                    player.ActiveStructureUpgrades.Remove(branch);
                    continue;
                }

                int curLv = player.GetStructureLevel(branch);
                if (order.TargetLevel <= curLv)
                {
                    player.ActiveStructureUpgrades.Remove(branch);
                    for (int i = 0; i < sim.Entities.Count; i++)
                    {
                        var e = sim.Entities[i];
                        if (e == null || !e.IsBuilding || e.Faction != player.Faction || e.Building == null) continue;
                        if (e.Building.StructureBranch != branch) continue;
                        ClearEntityUpgradeVisualState(e);
                    }
                    continue;
                }

                if (float.IsNaN(order.TotalSeconds) || float.IsInfinity(order.TotalSeconds) || order.TotalSeconds <= 0f)
                    order.TotalSeconds = GetUpgradeDurationSeconds(branch, order.TargetLevel);
                if (float.IsNaN(order.RemainingSeconds) || float.IsInfinity(order.RemainingSeconds))
                    order.RemainingSeconds = order.TotalSeconds;

                ResolveBranchAnchor(sim.Entities, player.Faction, branch, out int fallbackAnchorId, out Vec2 fallbackAnchorPos, out int liveCount);
                if (liveCount <= 0)
                {
                    CancelOrderWithoutRefund(sim, player, branch, order);
                    continue;
                }

                if (!IsAnchorValidForBranch(sim.Get(order.AnchorEntityId), player.Faction, branch))
                {
                    order.AnchorEntityId = fallbackAnchorId;
                    order.AnchorPos = fallbackAnchorPos;
                }

                order.RemainingSeconds = Math.Max(0f, order.RemainingSeconds - dt);
                if (order.RemainingSeconds <= 0f)
                {
                    player.ActiveStructureUpgrades.Remove(branch);
                    SquadStructureUpgradeRules.ApplyCompletedUpgradeLevel(sim, player.Faction, branch, order.TargetLevel, out _, out _);
                }
                else
                {
                    for (int i = 0; i < sim.Entities.Count; i++)
                    {
                        var e = sim.Entities[i];
                        if (!IsMatchingLiveBranchBuilding(e, player.Faction, branch)) continue;
                        StampEntityUpgradeState(e, order);
                    }
                }
            }
        }

        public static bool TryCancelUpgrade(
            SquadPlayerState player,
            IReadOnlyList<SquadEntity> entities,
            SquadStructureBranch branch,
            out int crystalsRefund,
            out int metalsRefund,
            out int anchorId,
            out Vec2 anchorPos)
        {
            crystalsRefund = 0;
            metalsRefund = 0;
            anchorId = 0;
            anchorPos = Vec2.Zero;

            if (player == null || player.Faction == SquadFaction.Neutral || player.Defeated) return false;
            if (branch == SquadStructureBranch.None || !Enum.IsDefined(typeof(SquadStructureBranch), branch)) return false;
            if (!player.ActiveStructureUpgrades.TryGetValue(branch, out var order) || order == null)
                return false;
            if (float.IsNaN(order.RemainingSeconds) || float.IsInfinity(order.RemainingSeconds) || order.RemainingSeconds <= 0f)
                return false;
            if (order.TargetLevel <= player.GetStructureLevel(branch))
                return false;

            crystalsRefund = (int)Math.Floor(Math.Max(0, order.PaidCrystals) * (double)CancelRefundRatio);
            metalsRefund = (int)Math.Floor(Math.Max(0, order.PaidMetals) * (double)CancelRefundRatio);
            anchorId = order.AnchorEntityId;
            anchorPos = order.AnchorPos;

            player.Minerals += crystalsRefund;
            player.Metals += metalsRefund;
            player.ActiveStructureUpgrades.Remove(branch);

            if (entities != null)
            {
                for (int i = 0; i < entities.Count; i++)
                {
                    var e = entities[i];
                    if (e == null || !e.IsBuilding || e.Faction != player.Faction || e.Building == null) continue;
                    if (e.Building.StructureBranch != branch) continue;
                    if (anchorId == 0)
                    {
                        anchorId = e.Id;
                        anchorPos = e.Pos;
                    }
                    ClearEntityUpgradeVisualState(e);
                }
            }

            return true;
        }

        /// <summary>Reancora a evolucao se o ancora morreu, ou cancela sem reembolso se a ultima estrutura do ramo foi perdida.</summary>
        public static void OnBranchBuildingRemoved(SquadBattleSim sim, SquadFaction faction, SquadStructureBranch branch, int removedEntityId)
        {
            if (sim == null || faction == SquadFaction.Neutral || branch == SquadStructureBranch.None) return;
            var player = sim.Player(faction);
            if (player == null || !player.ActiveStructureUpgrades.TryGetValue(branch, out var order) || order == null)
                return;

            ResolveBranchAnchor(sim.Entities, faction, branch, out int fallbackAnchorId, out Vec2 fallbackAnchorPos, out int liveCount);
            if (liveCount <= 0)
            {
                CancelOrderWithoutRefund(sim, player, branch, order);
                return;
            }

            if (order.AnchorEntityId == removedEntityId || !IsAnchorValidForBranch(sim.Get(order.AnchorEntityId), faction, branch))
            {
                order.AnchorEntityId = fallbackAnchorId;
                order.AnchorPos = fallbackAnchorPos;
            }
        }

        /// <summary>Sincroniza as flags visuais de upgrade em uma estrutura recem-posicionada ou concluida.</summary>
        public static void SyncEntityUpgradeVisualState(SquadPlayerState player, SquadEntity entity)
        {
            if (entity == null || !entity.IsBuilding || entity.Building == null) return;
            var branch = entity.Building.StructureBranch;
            if (player != null && branch != SquadStructureBranch.None
                && entity.IsCompleteBuilding
                && player.ActiveStructureUpgrades.TryGetValue(branch, out var order) && order != null)
            {
                StampEntityUpgradeState(entity, order);
            }
            else
            {
                ClearEntityUpgradeVisualState(entity);
            }
        }

        internal static void StampEntityUpgradeState(SquadEntity entity, SquadStructureUpgradeOrder order)
        {
            entity.Upgrading = true;
            entity.UpgradeTargetLevel = order.TargetLevel;
            entity.UpgradeTotalSeconds = order.TotalSeconds;
            entity.UpgradeRemainingSeconds = Math.Max(0f, order.RemainingSeconds);
            entity.UpgradeProgress = order.Progress01;
        }

        internal static void ClearEntityUpgradeVisualState(SquadEntity entity)
        {
            entity.Upgrading = false;
            entity.UpgradeTargetLevel = 0;
            entity.UpgradeProgress = 0f;
            entity.UpgradeRemainingSeconds = 0f;
            entity.UpgradeTotalSeconds = 0f;
        }

        private static void CancelOrderWithoutRefund(SquadBattleSim sim, SquadPlayerState player, SquadStructureBranch branch, SquadStructureUpgradeOrder order)
        {
            int anchorId = order.AnchorEntityId;
            Vec2 anchorPos = order.AnchorPos;
            int targetLevel = order.TargetLevel;
            player.ActiveStructureUpgrades.Remove(branch);

            for (int i = 0; i < sim.Entities.Count; i++)
            {
                var e = sim.Entities[i];
                if (e == null || !e.IsBuilding || e.Faction != player.Faction || e.Building == null) continue;
                if (e.Building.StructureBranch != branch) continue;
                ClearEntityUpgradeVisualState(e);
            }

            sim.Emit(new SquadEvent
            {
                Type = SquadEventType.StructureUpgradeCanceled,
                SourceId = anchorId,
                Point = anchorPos,
                Faction = player.Faction,
                Amount = targetLevel,
                Text = $"{SquadStructureUpgradeRules.BranchNamePt(branch, player.Faction)} Nv.{targetLevel}"
            });
        }

        private static bool IsMatchingLiveBranchBuilding(SquadEntity e, SquadFaction faction, SquadStructureBranch branch)
        {
            return e != null && e.IsCompleteBuilding && e.Faction == faction
                && e.Building != null && e.Building.StructureBranch == branch;
        }

        private static bool IsAnchorValidForBranch(SquadEntity e, SquadFaction faction, SquadStructureBranch branch)
        {
            return IsMatchingLiveBranchBuilding(e, faction, branch);
        }

        private static void ResolveBranchAnchor(
            IReadOnlyList<SquadEntity> entities,
            SquadFaction faction,
            SquadStructureBranch branch,
            out int anchorId,
            out Vec2 anchorPos,
            out int liveCount)
        {
            anchorId = 0;
            anchorPos = Vec2.Zero;
            liveCount = 0;
            bool pickedComplete = false;
            bool pickedPrimary = false;
            if (entities == null) return;

            for (int i = 0; i < entities.Count; i++)
            {
                var e = entities[i];
                if (!IsMatchingLiveBranchBuilding(e, faction, branch)) continue;
                liveCount++;
                bool isPrimaryComplete = branch == SquadStructureBranch.Citadel && e.IsPrimaryCitadel && e.IsCompleteBuilding;
                if (anchorId == 0
                    || (e.IsCompleteBuilding && !pickedComplete)
                    || (isPrimaryComplete && !pickedPrimary))
                {
                    anchorId = e.Id;
                    anchorPos = e.Pos;
                    pickedComplete = e.IsCompleteBuilding;
                    pickedPrimary = isPrimaryComplete;
                }
            }
        }
    }
}
