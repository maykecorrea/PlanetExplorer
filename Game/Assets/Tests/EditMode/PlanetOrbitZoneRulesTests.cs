using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// t731u/t734u: zonas orbitais por planeta (altitude à superfície), aggro por esquadrão do planeta com trela,
    /// anéis de patrulha que nunca cruzam o vizinho, escudo magnético abaixo da acoplagem e telemetria por altitude.
    /// </summary>
    public class PlanetOrbitZoneRulesTests
    {
        private const float Z = PlanetOrbitZoneRules.ZoneAltitude;
        private const float Far = 99999f;

        [Test]
        public void Squad_EngagesOnlyInsideItsOwnPlanetZone()
        {
            Assert.IsFalse(PlanetOrbitZoneRules.ShouldEngage(false, Z + 1f, Far, 450f, false, 0f, 0f), "fora da zona: não engaja");
            Assert.IsTrue(PlanetOrbitZoneRules.ShouldEngage(false, Z - 1f, Far, 450f, false, 0f, 0f), "dentro da zona: engaja");
            Assert.IsFalse(PlanetOrbitZoneRules.ShouldEngage(false, 600f, 300f, 450f, false, 0f, 0f), "jogador mais perto da superfície do vizinho: zona do vizinho");
        }

        [Test]
        public void Squad_LeashHoldsWithHysteresis_ThenReleasesAndDoesNotReengageOutside()
        {
            Assert.IsTrue(PlanetOrbitZoneRules.ShouldEngage(true, Z * 1.1f, Far, 700f, false, 0f, 0f), "engajada segura até 1,2x a zona");
            Assert.IsFalse(PlanetOrbitZoneRules.ShouldEngage(true, Z * PlanetOrbitZoneRules.LeashAltitudeFactor + 1f, Far, 700f, false, 0f, 0f), "saiu da trela: solta");
            Assert.IsFalse(PlanetOrbitZoneRules.ShouldEngage(false, Z * 1.1f, Far, 700f, false, 0f, 0f), "depois de soltar, só reengaja dentro da zona");
        }

        [Test]
        public void Squad_HandsOffToNeighbour_AndNeverChasesTooFarFromItsPlanet()
        {
            Assert.IsTrue(PlanetOrbitZoneRules.ShouldEngage(true, 600f, 450f, 500f, false, 0f, 0f), "margem de 200 m antes de passar ao vizinho");
            Assert.IsFalse(PlanetOrbitZoneRules.ShouldEngage(true, 700f, 450f, 500f, false, 0f, 0f), "jogador claramente na zona do vizinho: solta");
            Assert.IsFalse(PlanetOrbitZoneRules.ShouldEngage(true, 500f, Far, Z * PlanetOrbitZoneRules.GuardLeashAltitudeFactor + 1f, false, 0f, 0f), "nave arrastada longe demais volta à órbita");
        }

        [Test]
        public void Warp_StillDropsAggro_CooldownAndSpawnGraceBlockNewEngage()
        {
            Assert.IsFalse(PlanetOrbitZoneRules.ShouldEngage(true, 300f, Far, 400f, true, 0f, 0f), "dobra derruba o aggro");
            Assert.IsFalse(PlanetOrbitZoneRules.ShouldEngage(false, 300f, Far, 400f, false, 1f, 0f), "cooldown pós-dobra impede readquirir");
            Assert.IsFalse(PlanetOrbitZoneRules.ShouldEngage(true, 300f, Far, 400f, false, 1f, 0f), "cooldown pós-dobra solta o alvo");
            Assert.IsFalse(PlanetOrbitZoneRules.ShouldEngage(false, 300f, Far, 400f, false, 0f, 2f), "graça de spawn impede engajar");
            Assert.IsTrue(PlanetOrbitZoneRules.ShouldEngage(true, 300f, Far, 400f, false, 0f, 2f), "graça de spawn não solta quem já engajou");
        }

        [Test]
        public void ZoneOwner_IsLowestAltitudeInsideZone()
        {
            Assert.AreEqual(2, PlanetOrbitZoneRules.ResolveZoneOwner(new[] { 1200f, 400f, 300f }));
            Assert.AreEqual(-1, PlanetOrbitZoneRules.ResolveZoneOwner(new[] { Z + 50f, Z + 100f }));
            Assert.AreEqual(-1, PlanetOrbitZoneRules.ResolveZoneOwner(null));
            Assert.AreEqual(0f, PlanetOrbitZoneRules.Altitude(500f, 588f), "dentro do raio = altitude 0");
        }

        [Test]
        public void SquadComposition_UsesUnscaledRadius()
        {
            float s = SpaceFlightPhysicsWorld.PlanetRadiusScale;
            Assert.AreEqual(3, PlanetOrbitZoneRules.GuardCountFor(7.0f * s, 1, false));
            Assert.AreEqual(4, PlanetOrbitZoneRules.GuardCountFor(8.2f * s, 1, false));
            Assert.AreEqual(2, PlanetOrbitZoneRules.GuardCountFor(9.5f * s, 1, true));
            Assert.IsFalse(PlanetOrbitZoneRules.SpawnsFlagship(7.0f * s, 1, false, false));
            Assert.IsTrue(PlanetOrbitZoneRules.SpawnsFlagship(9.5f * s, 1, false, false));
            Assert.IsFalse(PlanetOrbitZoneRules.SpawnsFlagship(9.5f * s, 1, false, true), "planeta inicial nunca tem capitânia");
        }

        [Test]
        public void PatrolRings_AreAboveDock_InsideOwnZone_AndNeverCrossNeighbours()
        {
            var w = new SpaceFlightPhysicsWorld();
            var planets = w.Bodies.FindAll(b => !b.IsStar);
            float dockAlt = SpaceFlightPhysicsWorld.PlanetDockAltitude;
            var maxAlt = new Dictionary<CelestialBodyPhysicsState, float>();
            foreach (var p in planets)
            {
                float gap = PlanetOrbitZoneRules.NearestSurfaceGap(w.Bodies, p);
                float top = 0f;
                foreach (bool conquered in new[] { false, true })
                    for (int slot = 0; slot < 4; slot++)
                    {
                        float alt = PlanetOrbitZoneRules.GuardOrbitRadius(p.SurfaceRadius, slot, conquered, gap) - p.SurfaceRadius;
                        float altWithElev = (float)Math.Sqrt((p.SurfaceRadius + alt) * (p.SurfaceRadius + alt) + PlanetOrbitZoneRules.GuardElevationMax * PlanetOrbitZoneRules.GuardElevationMax) - p.SurfaceRadius;
                        Assert.Greater(alt, dockAlt + 20f, $"{p.BodyId}: patrulha acima da acoplagem");
                        Assert.Less(altWithElev, Z, $"{p.BodyId}: patrulha dentro da zona orbital");
                        Assert.Less(altWithElev, gap - altWithElev, $"{p.BodyId}: anel de patrulha fica do lado do próprio planeta");
                        top = Math.Max(top, altWithElev);
                    }
                maxAlt[p] = top;
            }
            for (int i = 0; i < planets.Count; i++)
                for (int j = i + 1; j < planets.Count; j++)
                {
                    float gap = CosmicVec3.Distance(planets[i].Position, planets[j].Position) - planets[i].SurfaceRadius - planets[j].SurfaceRadius;
                    Assert.Less(maxAlt[planets[i]] + maxAlt[planets[j]], gap, $"anéis de {planets[i].BodyId} e {planets[j].BodyId} se cruzam");
                }
        }

        [Test]
        public void CorsairHomes_Exist_AndTheirOuterRingStaysInZone()
        {
            var w = new SpaceFlightPhysicsWorld();
            int homes = 0;
            foreach (var p in w.Bodies.FindAll(b => !b.IsStar))
            {
                if (TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(p.BodyId)) continue;
                float gap = PlanetOrbitZoneRules.NearestSurfaceGap(w.Bodies, p);
                if (gap < PlanetOrbitZoneRules.CorsairHomeMinSurfaceGap) continue;
                homes++;
                for (int slot = 0; slot < 3; slot++)
                {
                    float alt = PlanetOrbitZoneRules.CorsairOrbitRadius(p.SurfaceRadius, slot, gap) - p.SurfaceRadius;
                    Assert.Less(alt + 10f, Z, $"{p.BodyId}: corsários dentro da zona");
                    Assert.Less(alt + 10f, gap - alt - 10f, $"{p.BodyId}: corsários do lado do próprio planeta");
                    Assert.Greater(alt, PlanetOrbitZoneRules.GuardOrbitRadius(p.SurfaceRadius, 3, false, gap) - p.SurfaceRadius, "corsários por fora do esquadrão orbital");
                }
            }
            Assert.GreaterOrEqual(homes, 4, "4 esquadrões corsários precisam de 4 planetas-base");
        }

        [Test]
        public void MagnetosphereShells_StayBetweenAtmosphereAndDockOrbit()
        {
            float atmoAlt = SpaceFlightPhysicsWorld.PlanetAtmosphereAltitude;
            float dockAlt = SpaceFlightPhysicsWorld.PlanetDockAltitude;
            foreach (float r in new[] { 588f, 806f, 1134f })
                foreach (float k in new[] { 1.52f, 2.05f, 2.65f, 3.25f, 3.95f, 6f })
                {
                    float inner = PlanetOrbitZoneRules.MagnetosphereShellRadius(r, k) - r;
                    float outer = PlanetOrbitZoneRules.MagnetosphereOuterShellRadius(r, k) - r;
                    float dist = PlanetOrbitZoneRules.MagnetosphereDistortionRadius(r, k, true) - r;
                    Assert.Greater(inner, atmoAlt);
                    Assert.GreaterOrEqual(outer, inner);
                    Assert.Less(dist, dockAlt, "nave em órbita de acoplagem nunca fica dentro do domo");
                }
        }

        [Test]
        public void Telemetry_ReportsAltitude_AndDominantIsLowestAltitudeBody()
        {
            var w = new SpaceFlightPhysicsWorld();
            var terra = w.GetBody(TerraNovaOrbitalEntryRules.TerraNovaPlanetId);
            var ferrum = w.GetBody("planet_ferrum");
            Assert.IsNotNull(terra);
            Assert.IsNotNull(ferrum);

            w.SpawnShipNearPlanet(terra.BodyId);
            w.Step(default, 0.02f);
            var tel = w.Telemetry;
            Assert.AreEqual(terra.BodyId, tel.DominantBodyId);
            Assert.AreEqual(tel.DistanceToDominantBody - terra.SurfaceRadius, tel.AltitudeAboveDominantBody, 0.5f);

            // Ponto mais perto do CENTRO de Terra Nova (raio menor) mas da SUPERFÍCIE de Ferrum-IX: domina Ferrum-IX
            CosmicVec3 tc = terra.Position, fc = ferrum.Position;
            float d = CosmicVec3.Distance(tc, fc);
            float x = (d - (ferrum.SurfaceRadius - terra.SurfaceRadius)) * 0.5f + 25f; // altF < altT
            Assume.That(x < d * 0.5f, "layout: ponto escolhido ainda mais perto do centro de Terra Nova");
            CosmicVec3 dir = (fc - tc) * (1f / d);
            w.Ship.Position = tc + dir * x;
            w.Ship.Velocity = ferrum.Velocity;
            w.Step(default, 0.02f);
            Assert.AreEqual(ferrum.BodyId, w.Telemetry.DominantBodyId, "dominante = menor altitude");
        }
    }
}
