using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Item 8 (Fase 2) — Espalhamento regrado e não-uniforme de props em Khar-Dûn Cenário A:
    /// - Clusters determinísticos de 3 a 7 peças (alvo ~420 peças, sempre entre 350 e 500)
    /// - Denso nas laterais rochosas e rigorosamente limpo no eixo central da trilha / arenas / sockets
    /// - Escala variando de 0,7× a 2,5× (âncora maior + satélites menores) com inclinação orgânica
    /// - `prop_stalagmite_a` restrito EXCLUSIVAMENTE à vizinhança da entrada da caverna.
    /// </summary>
    public sealed partial class KharDunZoneAPhase2StoryDresser
    {
        public const int MinScatteredPropCount = 350;
        public const int MaxScatteredPropCount = 500;
        private const int TargetScatteredPropCount = 425;

        private readonly struct PropCatalogEntry
        {
            public readonly string AssetKey;
            public readonly string ResourcePath;
            public readonly float BaseHeight;

            public PropCatalogEntry(string key, string path, float baseHeight)
            {
                AssetKey = key;
                ResourcePath = path;
                BaseHeight = baseHeight;
            }
        }

        private static readonly PropCatalogEntry[] DesertLateralPool =
        {
            new PropCatalogEntry("prop_basalt_boulder", "Models/Stage01Props/prop_basalt_boulder", 1.35f),
            new PropCatalogEntry("prop_rock_cluster", "Models/KharDun/prop_rock_cluster", 1.45f),
            new PropCatalogEntry("prop_basalt_columns", "Models/KharDun/prop_basalt_columns", 2.25f),
            new PropCatalogEntry("prop_sword_rock_a", "Models/KharDun/prop_sword_rock_a", 1.85f),
            new PropCatalogEntry("prop_sword_rock_b", "Models/KharDun/prop_sword_rock_b", 1.75f),
            new PropCatalogEntry("prop_tree_ancient_dead", "Models/Stage01Props/prop_tree_ancient_dead", 2.90f),
            new PropCatalogEntry("prop_orange_crystal_01", "Models/Stage01Props/prop_orange_crystal_01", 1.15f),
            new PropCatalogEntry("prop_orange_crystal_03", "Models/Stage01Props/prop_orange_crystal_03", 1.25f)
        };

        private static readonly PropCatalogEntry[] CaveNeighborPool =
        {
            new PropCatalogEntry("prop_stalagmite_a", "Models/KharDun/prop_stalagmite_a", 2.40f),
            new PropCatalogEntry("prop_stalagmite_b", "Models/KharDun/prop_stalagmite_b", 2.10f),
            new PropCatalogEntry("prop_basalt_columns", "Models/KharDun/prop_basalt_columns", 2.45f),
            new PropCatalogEntry("prop_crystal_cluster", "Models/KharDun/prop_crystal_cluster", 1.55f),
            new PropCatalogEntry("prop_rock_cluster", "Models/KharDun/prop_rock_cluster", 1.50f)
        };

        private static readonly Dictionary<string, float> PropBaseHeights = BuildBaseHeightLookup();

        private static Dictionary<string, float> BuildBaseHeightLookup()
        {
            var d = new Dictionary<string, float>(StringComparer.Ordinal)
            {
                ["wreckage_debris_03"] = 0.95f,
                ["wreckage_debris_04"] = 2.20f,
                ["camp_supplies_khardun"] = 1.25f,
                ["prop_crystal_cluster"] = 1.55f,
                ["vm_serpent_skull"] = 1.35f
            };
            foreach (var e in DesertLateralPool) d[e.AssetKey] = e.BaseHeight;
            foreach (var e in CaveNeighborPool) d[e.AssetKey] = e.BaseHeight;
            return d;
        }

        private static void PlanClusteredProps(KharDunCenarioAGridData grid, KharDunZoneAHeightField hf, ZoneAPhase2LayoutPlan plan)
        {
            // Coleta âncoras candidatas nas laterais das trilhas (borda da rocha, fora do eixo limpo da trilha)
            var edgeCandidates = new List<Vector2>(512);
            var caveCandidates = new List<Vector2>(96);

            const float step = 4.2f;
            for (float x = 4f; x < hf.Wm - 4f; x += step)
            {
                for (float z = 4f; z < hf.Hm - 4f; z += step)
                {
                    if (KharDunZoneAHeightField.InHillRect(x, z)) continue;

                    // SignedDistAt: negativo = andável, positivo = dentro da rocha.
                    // Corredor limpo: rejeita o miolo andável da trilha (sd < -TrailAxisClearHalfWidthMeters)
                    // e rejeita o interior profundo das montanhas (sd > 9.5 m) para concentrar nas laterais visíveis!
                    float sd = hf.SignedDistAt(x, z);
                    if (sd < -1.15f || sd > 9.2f) continue;

                    if (IsNearAnySocket(grid, x, z, 4.6f)) continue;
                    if (IsNearAnyArenaCenter(grid, x, z, 0.8f)) continue;

                    var p = new Vector2(x, z);
                    if (Vector2.Distance(p, plan.CaveXZ) <= CaveStalagmiteMaxRadiusMeters - 4.5f)
                        caveCandidates.Add(p);
                    else
                        edgeCandidates.Add(p);
                }
            }

            var rng = new System.Random(Seed + 303);
            ShuffleDeterministic(edgeCandidates, rng);
            ShuffleDeterministic(caveCandidates, rng);

            var placedClusterCenters = new List<Vector2>(110);
            int clusterId = 0;

            // Primeiro: 14 clusters perto da caverna (única zona autorizada a receber prop_stalagmite_a!)
            PlaceClustersFromPool(
                grid, hf, plan, caveCandidates, placedClusterCenters, rng,
                ref clusterId, maxClusters: 14, isCaveZone: true, minCenterSpacing: 6.2f);

            // Segundo: clusters laterais pelo restante do deserto até atingir o alvo (~425 peças, sempre em 350..500)
            PlaceClustersFromPool(
                grid, hf, plan, edgeCandidates, placedClusterCenters, rng,
                ref clusterId, maxClusters: 95, isCaveZone: false, minCenterSpacing: 7.4f);
        }

        private static void PlaceClustersFromPool(
            KharDunCenarioAGridData grid,
            KharDunZoneAHeightField hf,
            ZoneAPhase2LayoutPlan plan,
            List<Vector2> candidates,
            List<Vector2> placedCenters,
            System.Random rng,
            ref int clusterId,
            int maxClusters,
            bool isCaveZone,
            float minCenterSpacing)
        {
            float minSpacingSq = minCenterSpacing * minCenterSpacing;
            int created = 0;

            for (int c = 0; c < candidates.Count && created < maxClusters; c++)
            {
                if (plan.ScatteredProps.Count >= TargetScatteredPropCount) break;

                Vector2 center = candidates[c];
                bool tooClose = false;
                for (int k = 0; k < placedCenters.Count; k++)
                {
                    if ((placedCenters[k] - center).sqrMagnitude < minSpacingSq) { tooClose = true; break; }
                }
                if (tooClose) continue;

                int remainingBudget = MaxScatteredPropCount - plan.ScatteredProps.Count;
                if (remainingBudget < 3) break;

                int desiredSize = 3 + rng.Next(5); // 3..7 peças por cluster
                desiredSize = Mathf.Min(desiredSize, remainingBudget);
                if (desiredSize < 3) break;

                var members = new List<ZoneAPropPlacementSpec>(desiredSize);
                var pool = isCaveZone ? CaveNeighborPool : DesertLateralPool;

                for (int m = 0; m < desiredSize; m++)
                {
                    bool isAnchor = (m == 0);
                    Vector2 posXZ;
                    if (isAnchor)
                    {
                        posXZ = center;
                    }
                    else
                    {
                        float angle = (m / (float)(desiredSize - 1)) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.7f;
                        float radius = 1.45f + (float)rng.NextDouble() * 3.15f;
                        posXZ = center + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
                    }

                    // Garante que nenhuma peça satélite invade o eixo limpo da trilha, sockets ou o morro do Valerius
                    if (KharDunZoneAHeightField.InHillRect(posXZ.x, posXZ.y)) continue;
                    float sd = hf.SignedDistAt(posXZ.x, posXZ.y);
                    if (sd < -1.4f) continue;
                    if (IsNearAnySocket(grid, posXZ.x, posXZ.y, 4.0f)) continue;

                    PropCatalogEntry entry = pool[rng.Next(pool.Length)];
                    // Trava absoluta de segurança: stalagmite_a NUNCA fora do raio da caverna!
                    if (string.Equals(entry.AssetKey, "prop_stalagmite_a", StringComparison.Ordinal) &&
                        Vector2.Distance(posXZ, plan.CaveXZ) > CaveStalagmiteMaxRadiusMeters)
                    {
                        entry = DesertLateralPool[0];
                    }

                    float scale = isAnchor
                        ? (1.50f + (float)rng.NextDouble() * 1.00f)  // 1.50..2.50x
                        : (0.70f + (float)rng.NextDouble() * 1.05f); // 0.70..1.75x
                    scale = Mathf.Clamp(scale, 0.70f, 2.50f);

                    float yaw = (float)(rng.NextDouble() * 360.0);
                    float tiltX = ((float)rng.NextDouble() - 0.5f) * 26f; // -13..+13 deg
                    float tiltZ = ((float)rng.NextDouble() - 0.5f) * 26f;
                    float y = hf.HeightAt(posXZ.x, posXZ.y) - 0.08f;

                    members.Add(new ZoneAPropPlacementSpec(
                        entry.ResourcePath,
                        entry.AssetKey,
                        clusterId,
                        new Vector3(posXZ.x, y, posXZ.y),
                        yaw,
                        scale,
                        tiltX,
                        tiltZ));
                }

                // Só confirma o cluster se tiver entre 3 e 7 peças válidas
                if (members.Count >= 3 && members.Count <= 7)
                {
                    placedCenters.Add(center);
                    plan.ClusterSizes.Add(members.Count);
                    plan.ScatteredProps.AddRange(members);
                    clusterId++;
                    created++;
                }
            }
        }

        private void InstantiateClusteredProps(ZoneAPhase2LayoutPlan plan)
        {
            if (plan == null || plan.ScatteredProps.Count == 0) return;

            var root = new GameObject("ZoneA_ClusteredProps");
            root.transform.SetParent(transform, false);

            for (int i = 0; i < plan.ScatteredProps.Count; i++)
            {
                var spec = plan.ScatteredProps[i];
                float baseH = PropBaseHeights.TryGetValue(spec.AssetKey, out float h) ? h : 1.5f;
                SpawnModelAt(root.transform, spec, baseH);
            }
        }

        private static void ShuffleDeterministic<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
