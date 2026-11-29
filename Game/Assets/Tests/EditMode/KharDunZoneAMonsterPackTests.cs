using System;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Zona A v2: mapa 4× maior e muito mais monstros (bandos de 3–6 + soltos) sem travar a jogabilidade.</summary>
    public class KharDunZoneAMonsterPackTests
    {
        [Test]
        public void ZoneA_PacksAreAllPlaced_Walkable_Reachable_AndInLevelBand()
        {
            var g = KharDunCenarioAGridData.Build();
            var reach = g.ComputeReachableFromSpawn();
            var z = g.Sockets.Where(s => s.Name.StartsWith(KharDunCenarioAGridData.ZoneAPackPrefix)).ToList();
            Assert.GreaterOrEqual(z.Count, 35, "muitos monstros novos na Zona A");
            Assert.GreaterOrEqual(g.Sockets.Count(s => s.Category == KharDunSocketCategory.EncounterEnemy), 55);
            foreach (var pk in KharDunCenarioAGridData.ZoneAPacks)
            {
                int n = z.Count(s => s.Name.StartsWith(KharDunCenarioAGridData.ZoneAPackPrefix + pk.Id + "_"));
                Assert.AreEqual(pk.Count, n, $"bando {pk.Id} completo");
                if (!pk.Loose) Assert.That(pk.Count, Is.InRange(3, 6));
            }
            Assert.AreEqual(z.Count, z.Select(s => (s.GridX, s.GridY)).Distinct().Count(), "um monstro por tile");
            foreach (var s in z)
            {
                Assert.IsTrue(g.Walkable[s.GridX, s.GridY], s.Name);
                Assert.IsTrue(reach[s.GridX, s.GridY], s.Name + " alcançável do spawn");
                Assert.That(s.SuggestedEnemyLevel, Is.InRange(KharDunCenarioAGridData.CenarioAMinEnemyLevel, KharDunCenarioAGridData.CenarioAMaxEnemyLevel));
                Assert.IsFalse(string.IsNullOrEmpty(s.SuggestedEnemyAssetId));
            }
        }

        [Test]
        public void ZoneA_PacksKeepSafeSpotsClear()
        {
            var g = KharDunCenarioAGridData.Build();
            var z = g.Sockets.Where(s => s.Name.StartsWith(KharDunCenarioAGridData.ZoneAPackPrefix)).ToList();
            var safe = g.Sockets.Where(s => s.Name == "Socket_PlayerSpawn" || s.Category == KharDunSocketCategory.CampProp ||
                                            s.Category == KharDunSocketCategory.Checkpoint || s.Category == KharDunSocketCategory.CaveTrigger).ToList();
            foreach (var m in z)
            foreach (var s in safe)
            {
                double d = Math.Sqrt(Math.Pow(m.GridX - s.GridX, 2) + Math.Pow(m.GridY - s.GridY, 2)) * KharDunCenarioAGridData.TileSizeMeters;
                Assert.Greater(d, 15.0, $"{m.Name} longe de {s.Name}");
            }
        }
    }
}
