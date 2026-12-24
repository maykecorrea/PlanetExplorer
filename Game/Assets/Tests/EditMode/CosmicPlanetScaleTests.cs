using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Escala do cosmos (t689u): planetas 84x maiores, layout calibrado originalmente em cruzeiro de referência (85 m/s, sem dobra):
    /// vizinhos mais próximos >= 10 s, média ~25 s, planeta mais distante de Terra Nova <= 2 min; sem sobreposição e precisão float segura.
    /// Após reajuste de top speed da nave (85 -> 240 m/s), valida também os novos tempos reais de viagem.
    /// </summary>
    public class CosmicPlanetScaleTests
    {
        private const float LayoutReferenceCruiseSpeed = 85f;
        private static float Dist(CosmicVec3 a, CosmicVec3 b) => CosmicVec3.Distance(a, b);
        private static float SurfaceGap(CelestialBodyPhysicsState a, CelestialBodyPhysicsState b) => Dist(a.Position, b.Position) - a.SurfaceRadius - b.SurfaceRadius;

        [Test]
        public void Planets_AreScaledAndDoNotOverlap_NorTheirDockingRings()
        {
            var w = new SpaceFlightPhysicsWorld();
            var planets = w.Bodies.FindAll(b => !b.IsStar);
            Assert.AreEqual(26, planets.Count);
            foreach (var p in planets)
            {
                Assert.GreaterOrEqual(p.SurfaceRadius, 7f * SpaceFlightPhysicsWorld.PlanetRadiusScale - 0.01f);
                Assert.Greater(p.AtmosphereRadius, p.SurfaceRadius);
                Assert.Greater(p.DockingOrbitRadius, p.AtmosphereRadius);
                Assert.GreaterOrEqual(p.GravityWellRadius, p.DockingOrbitRadius * 1.9f);
            }
            for (int i = 0; i < planets.Count; i++)
                for (int j = i + 1; j < planets.Count; j++)
                {
                    Assert.Greater(Dist(planets[i].Position, planets[j].Position), planets[i].DockingOrbitRadius + planets[j].DockingOrbitRadius,
                        $"anéis de acoplagem de {planets[i].BodyId} e {planets[j].BodyId} se sobrepõem");
                }
        }

        [Test]
        public void SunHubAndBlackHoles_KeepClearOfPlanets()
        {
            var w = new SpaceFlightPhysicsWorld();
            var sun = w.Bodies[0];
            foreach (var p in w.Bodies.FindAll(b => !b.IsStar))
            {
                Assert.Greater(Dist(p.Position, sun.Position) - p.DockingOrbitRadius, sun.AtmosphereRadius + 14f * SpaceFlightPhysicsWorld.SunScale,
                    $"{p.BodyId} acoplagem invade a zona de calor do Sol");
                foreach (var hub in w.OrbitalHubs)
                    Assert.Greater(Dist(p.Position, hub.Position), p.DockingOrbitRadius + hub.DockingOrbitRadius + 300f);
                foreach (var bh in w.BlackHoles)
                    Assert.Greater(Dist(p.Position, bh.Position), p.DockingOrbitRadius + bh.GravityWellRadius);
            }
        }

        [Test]
        public void CruiseFlightTimes_NearestNeighbours10s_Mean20to35s_FarthestFromTerraNova_Within2Min()
        {
            var w = new SpaceFlightPhysicsWorld();
            float refCruise = LayoutReferenceCruiseSpeed;
            float cruise = w.Ship.MaxNormalSpeed;
            Assert.GreaterOrEqual(cruise, 240f, "top speed de cruzeiro reajustado para >= 240 m/s");
            var planets = w.Bodies.FindAll(b => !b.IsStar);
            var nn = new List<float>();
            float maxCoord = 0f;
            foreach (var a in planets)
            {
                float best = float.MaxValue;
                foreach (var b in planets)
                    if (!ReferenceEquals(a, b)) best = Math.Min(best, SurfaceGap(a, b));
                nn.Add(best);
                maxCoord = Math.Max(maxCoord, Dist(a.Position, CosmicVec3.Zero));
            }
            nn.Sort();
            Assert.GreaterOrEqual(nn[0] / refCruise, 10f - 0.2f, "escala do layout (ref. 85 m/s): vizinhos mais próximos >= ~10 s");
            float mean = 0f; foreach (var g in nn) mean += g; mean /= nn.Count;
            Assert.That(mean / refCruise, Is.InRange(20f, 35f), "escala do layout (ref. 85 m/s): média do vizinho mais próximo ~20-35 s");

            var terra = w.GetBody("planet_terra_verde");
            float far = 0f;
            foreach (var p in planets) if (!ReferenceEquals(p, terra)) far = Math.Max(far, SurfaceGap(terra, p));
            Assert.LessOrEqual(far / refCruise, 120.5f, "escala do layout (ref. 85 m/s): planeta mais distante de Terra Nova <= ~2 min");

            // Tempos reais no novo top speed de cruzeiro (240 m/s)
            Assert.GreaterOrEqual(nn[0] / cruise, 3.0f, "vizinhos mais próximos permanecem bem separados no cruzeiro atual");
            Assert.That(mean / cruise, Is.InRange(7f, 13f), "média de voo entre vizinhos no cruzeiro atual");
            Assert.LessOrEqual(far / cruise, 45f, "planeta mais distante de Terra Nova <= 45 s no cruzeiro atual");
            Assert.Less(maxCoord, 20000f, "coordenadas dos planetas < 20 km: sem jitter float e sem floating origin");
        }
    }
}

