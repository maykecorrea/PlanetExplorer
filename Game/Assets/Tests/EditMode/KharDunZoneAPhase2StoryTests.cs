using System;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class KharDunZoneAPhase2StoryTests
    {
        [Test]
        public void Phase2Plan_HasAllRequiredUrpDecalCategories()
        {
            var grid = KharDunCenarioAGridData.Build();
            var plan = KharDunZoneAPhase2StoryDresser.BuildDeterministicPlan(grid);

            Assert.Greater(plan.Decals.Count(d => d.Kind == ZoneADecalKind.ImpactCraterGroove), 0, "Falta sulco de impacto da nave");
            Assert.Greater(plan.Decals.Count(d => d.Kind == ZoneADecalKind.ScorchBurn), 0, "Falta queimado da nave");
            Assert.Greater(plan.Decals.Count(d => d.Kind == ZoneADecalKind.DragTrail), 0, "Falta rastro de arrasto até o acampamento");
            Assert.Greater(plan.Decals.Count(d => d.Kind == ZoneADecalKind.FootprintTrail), 0, "Faltam pegadas na trilha");
            Assert.Greater(plan.Decals.Count(d => d.Kind == ZoneADecalKind.OilStain), 0, "Faltam manchas de óleo");
            Assert.Greater(plan.Decals.Count(d => d.Kind == ZoneADecalKind.GroundCrack), 0, "Faltam rachaduras no solo");
        }

        [Test]
        public void Phase2Plan_Spawns350To500PropsInClustersOf3To7_WithValidScaleAndCaveOnlyStalagmites()
        {
            var grid = KharDunCenarioAGridData.Build();
            var plan = KharDunZoneAPhase2StoryDresser.BuildDeterministicPlan(grid);

            Assert.GreaterOrEqual(plan.ScatteredProps.Count, KharDunZoneAPhase2StoryDresser.MinScatteredPropCount,
                $"Esperado >= 350 props espalhados, obteve {plan.ScatteredProps.Count}");
            Assert.LessOrEqual(plan.ScatteredProps.Count, KharDunZoneAPhase2StoryDresser.MaxScatteredPropCount,
                $"Esperado <= 500 props espalhados, obteve {plan.ScatteredProps.Count}");

            Assert.IsNotEmpty(plan.ClusterSizes);
            foreach (int clusterSize in plan.ClusterSizes)
            {
                Assert.GreaterOrEqual(clusterSize, 3, "Cluster menor que 3 peças");
                Assert.LessOrEqual(clusterSize, 7, "Cluster maior que 7 peças");
            }

            int stalagmiteCount = 0;
            foreach (var prop in plan.ScatteredProps)
            {
                Assert.GreaterOrEqual(prop.Scale, 0.70f - 1e-4f, $"Escala abaixo de 0.7x em {prop.AssetKey}");
                Assert.LessOrEqual(prop.Scale, 2.50f + 1e-4f, $"Escala acima de 2.5x em {prop.AssetKey}");

                if (string.Equals(prop.AssetKey, "prop_stalagmite_a", StringComparison.Ordinal))
                {
                    stalagmiteCount++;
                    float distToCave = Vector2.Distance(new Vector2(prop.Position.x, prop.Position.z), plan.CaveXZ);
                    Assert.LessOrEqual(distToCave, KharDunZoneAPhase2StoryDresser.CaveStalagmiteMaxRadiusMeters,
                        $"prop_stalagmite_a posicionada longe da caverna ({distToCave:F1} m)");
                }

                if (prop.AssetKey.IndexOf("crystal", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    float distToShip = Vector2.Distance(new Vector2(prop.Position.x, prop.Position.z), plan.ShipXZ);
                    Assert.Greater(distToShip, KharDunZoneAPhase2StoryDresser.ShipCrystalExclusionRadiusMeters,
                        $"Cristal '{prop.AssetKey}' não deve aparecer perto da Nave Acidentada ({distToShip:F1} m).");
                }
            }

            Assert.Greater(stalagmiteCount, 0, "Deve existir ao menos 1 prop_stalagmite_a perto da caverna");
        }
    }
}
