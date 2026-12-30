using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core verification suite for Keplerian 3D orbital mechanics, Newton-Raphson solver,
    /// unified Kepler 3rd Law (with two-body mass term), astrophysical profiles, spin/retrograde
    /// cloud differential rotation, black hole monotonicity, comet exact focus, and gameplay safety.
    /// </summary>
    public sealed class PlanetKeplerAndMassPhysicsTests
    {
        private const int TestSeed = 7742;
        private const float LayoutReferenceCruiseSpeed = 85f;
        private const double TwoPi = Math.PI * 2.0;

        private static SpaceFlightPhysicsWorld CreateWorldWithSecret()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(TestSeed), TestSeed);
            var secret = world.EnsureSecretPlanetAetherRegistered(true);
            Assert.IsNotNull(secret, "planet_secret_aether must be registered when unlocked.");
            return world;
        }

        private static List<CelestialBodyPhysicsState> CollectAllOrbitingBodies(SpaceFlightPhysicsWorld world)
        {
            var list = new List<CelestialBodyPhysicsState>();
            for (int i = 0; i < world.Bodies.Count; i++)
            {
                var b = world.Bodies[i];
                if (b != null && !b.IsStar)
                    list.Add(b);
            }
            for (int i = 0; i < world.OrbitalHubs.Count; i++)
            {
                var h = world.OrbitalHubs[i];
                if (h != null)
                    list.Add(h);
            }
            return list;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool IsFiniteVec(CosmicVec3 v) => IsFinite(v.X) && IsFinite(v.Y) && IsFinite(v.Z);

        private static double VecMagD(CosmicVec3 v)
        {
            return Math.Sqrt((double)v.X * v.X + (double)v.Y * v.Y + (double)v.Z * v.Z);
        }

        private static double DotD(CosmicVec3 a, CosmicVec3 b)
        {
            return (double)a.X * b.X + (double)a.Y * b.Y + (double)a.Z * b.Z;
        }

        private static void CrossD(CosmicVec3 a, CosmicVec3 b, out double cx, out double cy, out double cz)
        {
            cx = (double)a.Y * b.Z - (double)a.Z * b.Y;
            cy = (double)a.Z * b.X - (double)a.X * b.Z;
            cz = (double)a.X * b.Y - (double)a.Y * b.X;
        }

        private static double WrapSignedDiffRad(double a, double b)
        {
            double diff = (a - b) % TwoPi;
            if (diff > Math.PI) diff -= TwoPi;
            if (diff < -Math.PI) diff += TwoPi;
            return diff;
        }

        private static float SurfaceGap(CelestialBodyPhysicsState a, CelestialBodyPhysicsState b)
        {
            return CosmicVec3.Distance(a.Position, b.Position) - a.SurfaceRadius - b.SurfaceRadius;
        }

        private static bool IsRockyClass(CelestialGravityClass cls)
        {
            return cls == CelestialGravityClass.LowMassDwarf
                || cls == CelestialGravityClass.Terrestrial
                || cls == CelestialGravityClass.SuperEarth;
        }

        private static bool IsGiantClass(CelestialGravityClass cls)
        {
            return cls == CelestialGravityClass.IceGiant
                || cls == CelestialGravityClass.GasGiant
                || cls == CelestialGravityClass.TitanicGasGiant;
        }

        [Test]
        public void KeplerFirstLaw_AllPlanetsSecretAndHubs_ExactFocusAndEllipseGeometry()
        {
            var world = CreateWorldWithSecret();
            var bodies = CollectAllOrbitingBodies(world);
            Assert.AreEqual(29, bodies.Count, "Expected 26 planets + planet_secret_aether + 2 OrbitalHubs.");

            const int sweepCount = 72;
            for (int bi = 0; bi < bodies.Count; bi++)
            {
                var body = bodies[bi];
                double a = body.SemiMajorAxis;
                double e = body.Eccentricity;
                Assert.Greater(a, 0.0, $"{body.BodyId} semi-major axis must be positive.");
                Assert.That(e, Is.InRange(0.0, 0.99), $"{body.BodyId} eccentricity out of valid range.");

                // Live t=0 body position matches exact focal equation.
                double liveR = VecMagD(body.Position);
                double liveExpectedR = a * (1.0 - e * Math.Cos(body.EccentricAnomalyRad));
                Assert.AreEqual(liveExpectedR, liveR, 1e-2,
                    $"{body.BodyId} t=0 radius does not match a*(1 - e*cos(E)).");

                // Sweep M across [0, 2*pi) including exact periapsis (k=0) and apoapsis (k=sweepCount/2).
                double minR = double.MaxValue;
                double maxR = 0.0;
                for (int k = 0; k < sweepCount; k++)
                {
                    float m = (float)(TwoPi * k / sweepCount);
                    PlanetOrbitalPhysicsCatalog.EvaluateKeplerOrbit3D(
                        body.SemiMajorAxis,
                        body.Eccentricity,
                        body.InclinationDeg,
                        body.LongitudeOfAscendingNodeDeg,
                        body.ArgumentOfPeriapsisDeg,
                        m,
                        body.AngularSpeedRadPerSec,
                        out CosmicVec3 pos,
                        out _,
                        out float eccAnom,
                        out _,
                        out float orbR);

                    double normP = VecMagD(pos);
                    double expectedR = a * (1.0 - e * Math.Cos(eccAnom));
                    Assert.AreEqual(expectedR, normP, 1e-2,
                        $"{body.BodyId} k={k}: ||P|| != a*(1 - e*cos(E)).");
                    Assert.AreEqual(expectedR, orbR, 1e-2,
                        $"{body.BodyId} k={k}: out orbitalRadius != a*(1 - e*cos(E)).");

                    CosmicVec3 sampled = PlanetOrbitalPhysicsCatalog.SampleKeplerOrbitPoint3D(
                        body.SemiMajorAxis,
                        body.Eccentricity,
                        body.InclinationDeg,
                        body.LongitudeOfAscendingNodeDeg,
                        body.ArgumentOfPeriapsisDeg,
                        eccAnom);
                    Assert.AreEqual(0.0, CosmicVec3.Distance(pos, sampled), 1e-2,
                        $"{body.BodyId} k={k}: SampleKeplerOrbitPoint3D diverged from EvaluateKeplerOrbit3D.");

                    if (normP < minR) minR = normP;
                    if (normP > maxR) maxR = normP;
                }

                Assert.AreEqual(a, (minR + maxR) * 0.5, 1e-2,
                    $"{body.BodyId}: (minR + maxR)/2 != a.");
                Assert.AreEqual(a * e, maxR - a, 1e-2,
                    $"{body.BodyId}: maxR - a != a*e.");
            }
        }

        [Test]
        public void KeplerSecondLaw_AngularMomentumConstant_AndPeriapsisApoapsisSpeedRatio()
        {
            var world = CreateWorldWithSecret();
            var bodies = CollectAllOrbitingBodies(world);
            Assert.AreEqual(29, bodies.Count);

            const int samples = 36;
            for (int bi = 0; bi < bodies.Count; bi++)
            {
                var body = bodies[bi];
                double a = body.SemiMajorAxis;
                double e = body.Eccentricity;
                double n = body.AngularSpeedRadPerSec;
                double hTheory = a * a * Math.Sqrt(Math.Max(0.0, 1.0 - e * e)) * n;
                Assert.Greater(hTheory, 0.0, $"{body.BodyId}: theoretical angular momentum must be positive.");

                double refNx = 0.0, refNy = 0.0, refNz = 0.0;
                for (int k = 0; k < samples; k++)
                {
                    float m = (float)(TwoPi * k / samples);
                    PlanetOrbitalPhysicsCatalog.EvaluateKeplerOrbit3D(
                        body.SemiMajorAxis,
                        body.Eccentricity,
                        body.InclinationDeg,
                        body.LongitudeOfAscendingNodeDeg,
                        body.ArgumentOfPeriapsisDeg,
                        m,
                        body.AngularSpeedRadPerSec,
                        out CosmicVec3 pos,
                        out CosmicVec3 vel,
                        out _,
                        out _,
                        out _);

                    CrossD(pos, vel, out double hx, out double hy, out double hz);
                    double h = Math.Sqrt(hx * hx + hy * hy + hz * hz);
                    double relErr = Math.Abs(h - hTheory) / hTheory;
                    Assert.Less(relErr, 1e-3,
                        $"{body.BodyId} k={k}: specific angular momentum h drifted (relErr={relErr}).");

                    double nx = hx / h, ny = hy / h, nz = hz / h;
                    if (k == 0)
                    {
                        refNx = nx;
                        refNy = ny;
                        refNz = nz;
                    }
                    else
                    {
                        double dotN = nx * refNx + ny * refNy + nz * refNz;
                        Assert.Greater(dotN, 0.9999,
                            $"{body.BodyId} k={k}: orbital plane normal tilted during orbit.");
                    }
                }

                // Periapsis (M = 0) vs Apoapsis (M = pi)
                PlanetOrbitalPhysicsCatalog.EvaluateKeplerOrbit3D(
                    body.SemiMajorAxis, body.Eccentricity, body.InclinationDeg,
                    body.LongitudeOfAscendingNodeDeg, body.ArgumentOfPeriapsisDeg,
                    0f, body.AngularSpeedRadPerSec,
                    out _, out CosmicVec3 vPeriVec, out _, out _, out _);

                PlanetOrbitalPhysicsCatalog.EvaluateKeplerOrbit3D(
                    body.SemiMajorAxis, body.Eccentricity, body.InclinationDeg,
                    body.LongitudeOfAscendingNodeDeg, body.ArgumentOfPeriapsisDeg,
                    (float)Math.PI, body.AngularSpeedRadPerSec,
                    out _, out CosmicVec3 vApoVec, out _, out _, out _);

                double vPeri = VecMagD(vPeriVec);
                double vApo = VecMagD(vApoVec);
                double expectedRatio = (1.0 + e) / (1.0 - e);
                double actualRatio = vPeri / vApo;
                double ratioRelErr = Math.Abs(actualRatio - expectedRatio) / expectedRatio;
                Assert.Less(ratioRelErr, 1e-3,
                    $"{body.BodyId}: v_peri/v_apo mismatch (got {actualRatio}, expected {expectedRatio}).");
                if (e > 0.0)
                {
                    Assert.Greater(vPeri, vApo,
                        $"{body.BodyId}: eccentric orbit must move faster at periapsis than apoapsis.");
                }
            }
        }

        [Test]
        public void KeplerThirdLaw_UnifiedConstantAcrossAllPlanetsSecretHubsAndAsteroids()
        {
            Assert.AreEqual(
                PlanetOrbitalPhysicsCatalog.DefaultOrbitalMotionScale,
                SpaceFlightPhysicsWorld.PlanetOrbitalMotionScale,
                1e-6,
                "SpaceFlightPhysicsWorld.PlanetOrbitalMotionScale must match catalog default (2.5).");
            Assert.AreEqual(2.5f, SpaceFlightPhysicsWorld.PlanetOrbitalMotionScale, 1e-6,
                "PlanetOrbitalMotionScale should be 2.5f.");

            var world = CreateWorldWithSecret();
            var bodies = CollectAllOrbitingBodies(world);
            Assert.AreEqual(29, bodies.Count, "Expected 26 planets + planet_secret_aether + 2 OrbitalHubs.");
            Assert.AreEqual(84, world.Asteroids.Count, "Expected 84 asteroids in the belt.");

            double scale = PlanetOrbitalPhysicsCatalog.UnifiedKeplerSpeedFactor
                * SpaceFlightPhysicsWorld.PlanetOrbitalMotionScale;
            double expectedK = (double)SpaceFlightPhysicsWorld.SunGravitationalParam * scale * scale;
            double sunMass = PlanetOrbitalPhysicsCatalog.SunMassEarthUnits;

            for (int i = 0; i < bodies.Count; i++)
            {
                var b = bodies[i];
                double a = b.SemiMajorAxis;
                double w = b.AngularSpeedRadPerSec;
                double massTerm = 1.0 + (double)b.MassEarthUnits / sunMass;
                double k = (w * w * a * a * a) / massTerm;
                double relErr = Math.Abs(k - expectedK) / expectedK;
                Assert.Less(relErr, 1e-3,
                    $"{b.BodyId}: Kepler 3rd Law constant diverged (relErr={relErr}, k={k}, expected={expectedK}).");
            }

            // Explicit regression check: mothership must not run ~777x faster, extras must not run 21.4% slower.
            var mothership = world.GetBody("hub_planetary_mothership");
            Assert.IsNotNull(mothership);
            double expectedMothershipOmega = PlanetOrbitalPhysicsCatalog.ComputeUnifiedAngularSpeedRadPerSec(
                SpaceFlightPhysicsWorld.SunGravitationalParam,
                mothership.SemiMajorAxis,
                mothership.MassEarthUnits,
                PlanetOrbitalPhysicsCatalog.SunMassEarthUnits,
                SpaceFlightPhysicsWorld.PlanetOrbitalMotionScale);
            double msRatio = mothership.AngularSpeedRadPerSec / expectedMothershipOmega;
            Assert.That(msRatio, Is.InRange(0.999, 1.001),
                $"hub_planetary_mothership omega ratio must be ~1.0 (not 777x faster), got {msRatio}.");

            var jupiter = world.GetBody("cosmos_planet_jupiter");
            Assert.IsNotNull(jupiter);
            double expectedJupiterOmega = PlanetOrbitalPhysicsCatalog.ComputeUnifiedAngularSpeedRadPerSec(
                SpaceFlightPhysicsWorld.SunGravitationalParam,
                jupiter.SemiMajorAxis,
                jupiter.MassEarthUnits,
                PlanetOrbitalPhysicsCatalog.SunMassEarthUnits,
                SpaceFlightPhysicsWorld.PlanetOrbitalMotionScale);
            double jupRatio = jupiter.AngularSpeedRadPerSec / expectedJupiterOmega;
            Assert.That(jupRatio, Is.InRange(0.999, 1.001),
                $"cosmos_planet_jupiter must match unified factor 0.14 (not 21.4% slower 0.11), got ratio {jupRatio}.");

            for (int i = 0; i < world.Asteroids.Count; i++)
            {
                var ast = world.Asteroids[i];
                double a = ast.OrbitRadius;
                double w = ast.OrbitAngularSpeed;
                double k = w * w * a * a * a;
                double relErr = Math.Abs(k - expectedK) / expectedK;
                Assert.Less(relErr, 1e-3,
                    $"Asteroid {ast.AsteroidId}: Kepler 3rd Law constant diverged (relErr={relErr}).");
            }
        }

        [Test]
        public void KeplerVisViva_AndRealOrbitMetrics_MatchEarthReferenceAndBodyState()
        {
            double earthPeriod = PlanetOrbitalPhysicsCatalog.ComputeRealOrbitPeriodDays(
                PlanetOrbitalPhysicsCatalog.ReferenceEarthSemiMajorMeters, 1.0f);
            Assert.AreEqual(PlanetOrbitalPhysicsCatalog.EarthYearDays, earthPeriod, 0.01,
                "Earth reference semi-major axis must yield ~365.256 day period.");

            double earthVel = PlanetOrbitalPhysicsCatalog.ComputeRealOrbitalVelocityKmPerSec(
                PlanetOrbitalPhysicsCatalog.ReferenceEarthSemiMajorMeters,
                PlanetOrbitalPhysicsCatalog.ReferenceEarthSemiMajorMeters,
                1.0f);
            Assert.AreEqual(PlanetOrbitalPhysicsCatalog.EarthMeanOrbitalVelocityKmPerSec, earthVel, 0.01,
                "Earth reference orbit velocity must yield ~29.78 km/s.");

            float earthHill = PlanetOrbitalPhysicsCatalog.ComputeHillSphereRadiusKm(
                PlanetOrbitalPhysicsCatalog.ReferenceEarthSemiMajorMeters, 0.0167f, 1.0f);
            Assert.That(earthHill, Is.InRange(1400000f, 1550000f),
                $"Earth Hill sphere radius should be ~1.47M km, got {earthHill}.");

            var world = CreateWorldWithSecret();
            var bodies = CollectAllOrbitingBodies(world);
            for (int i = 0; i < bodies.Count; i++)
            {
                var b = bodies[i];
                Assert.Greater(b.RealOrbitPeriodDays, 0f, $"{b.BodyId}: RealOrbitPeriodDays must be > 0.");
                Assert.Greater(b.RealOrbitalVelocityKmPerSec, 0f, $"{b.BodyId}: RealOrbitalVelocityKmPerSec must be > 0.");
                Assert.Greater(b.HillSphereRadiusKm, 0f, $"{b.BodyId}: HillSphereRadiusKm must be > 0.");

                double expectedGamePeriod = TwoPi / b.AngularSpeedRadPerSec;
                double relErr = Math.Abs(b.OrbitalPeriodSeconds - expectedGamePeriod) / expectedGamePeriod;
                Assert.Less(relErr, 1e-3,
                    $"{b.BodyId}: OrbitalPeriodSeconds mismatch (got {b.OrbitalPeriodSeconds}, expected {expectedGamePeriod}).");

                if (b.Eccentricity > 0f)
                {
                    double vPeri = PlanetOrbitalPhysicsCatalog.ComputeRealOrbitalVelocityKmPerSec(
                        b.SemiMajorAxis, b.SemiMajorAxis * (1f - b.Eccentricity), b.MassEarthUnits);
                    double vApo = PlanetOrbitalPhysicsCatalog.ComputeRealOrbitalVelocityKmPerSec(
                        b.SemiMajorAxis, b.SemiMajorAxis * (1f + b.Eccentricity), b.MassEarthUnits);
                    Assert.Greater(vPeri, vApo,
                        $"{b.BodyId}: vis-viva periapsis speed must exceed apoapsis speed.");
                }
            }
        }

        [Test]
        public void SolveEccentricAnomaly_HighAccuracyAcrossEccentricitiesAndMeanAnomalies()
        {
            double[] eccentricities = { 0.0, 0.02, 0.1, 0.35, 0.7, 0.95 };
            const int mCount = 50;

            for (int ei = 0; ei < eccentricities.Length; ei++)
            {
                double e = eccentricities[ei];
                for (int mi = 0; mi < mCount; mi++)
                {
                    double m = TwoPi * mi / mCount;
                    double E = PlanetOrbitalPhysicsCatalog.SolveEccentricAnomaly(m, e);
                    Assert.IsTrue(!double.IsNaN(E) && !double.IsInfinity(E),
                        $"Non-finite E for e={e}, M={m}.");
                    Assert.GreaterOrEqual(E, 0.0, $"E < 0 for e={e}, M={m}.");
                    Assert.Less(E, TwoPi, $"E >= 2*pi for e={e}, M={m}.");

                    double residual = Math.Abs(WrapSignedDiffRad(E - e * Math.Sin(E), m));
                    Assert.Less(residual, 1e-8,
                        $"Kepler residual exceeded 1e-8 for e={e}, M={m}: {residual}.");

                    // Round-trip E -> nu -> E -> M
                    double nu = PlanetOrbitalPhysicsCatalog.EccentricToTrueAnomaly(E, e);
                    double eBack = PlanetOrbitalPhysicsCatalog.TrueToEccentricAnomaly(nu, e);
                    double mBack = PlanetOrbitalPhysicsCatalog.TrueToMeanAnomaly(nu, e);
                    Assert.Less(Math.Abs(WrapSignedDiffRad(eBack, E)), 1e-8,
                        $"E -> nu -> E round-trip error for e={e}, M={m}.");
                    Assert.Less(Math.Abs(WrapSignedDiffRad(mBack, m)), 1e-8,
                        $"nu -> M round-trip error for e={e}, M={m}.");
                }
            }

            // Near-periapsis stress points at very high eccentricity
            double[] stressMs = { 1e-4, 1e-3, 0.01, 0.05, TwoPi - 0.05, TwoPi - 0.01, TwoPi - 1e-3 };
            for (int i = 0; i < stressMs.Length; i++)
            {
                double m = stressMs[i];
                double E = PlanetOrbitalPhysicsCatalog.SolveEccentricAnomaly(m, 0.95);
                double residual = Math.Abs(WrapSignedDiffRad(E - 0.95 * Math.Sin(E), m));
                Assert.Less(residual, 1e-8, $"High-ecc periapsis residual failed for M={m}: {residual}.");
            }

            // Non-finite guards
            Assert.AreEqual(0.0, PlanetOrbitalPhysicsCatalog.SolveEccentricAnomaly(double.NaN, 0.5), 1e-12);
            Assert.AreEqual(0.0, PlanetOrbitalPhysicsCatalog.SolveEccentricAnomaly(double.PositiveInfinity, 0.5), 1e-12);
        }

        [Test]
        public void OrbitalOrientation_DiverseNodesAndPeriapsis_AndOrthonormalRotationNoInflation()
        {
            var world = CreateWorldWithSecret();
            var bodies = CollectAllOrbitingBodies(world);
            Assert.AreEqual(29, bodies.Count);

            var uniqueNodes = new HashSet<int>();
            var uniqueArgPeri = new HashSet<int>();
            int nonZeroNodes = 0;
            int nonZeroArgPeri = 0;

            for (int i = 0; i < bodies.Count; i++)
            {
                var b = bodies[i];
                Assert.GreaterOrEqual(b.LongitudeOfAscendingNodeDeg, 0f, $"{b.BodyId}: Omega < 0.");
                Assert.Less(b.LongitudeOfAscendingNodeDeg, 360f, $"{b.BodyId}: Omega >= 360.");
                Assert.GreaterOrEqual(b.ArgumentOfPeriapsisDeg, 0f, $"{b.BodyId}: omega < 0.");
                Assert.Less(b.ArgumentOfPeriapsisDeg, 360f, $"{b.BodyId}: omega >= 360.");

                if (Math.Abs(b.LongitudeOfAscendingNodeDeg) > 0.1f) nonZeroNodes++;
                if (Math.Abs(b.ArgumentOfPeriapsisDeg) > 0.1f) nonZeroArgPeri++;

                uniqueNodes.Add((int)Math.Round(b.LongitudeOfAscendingNodeDeg * 10f));
                uniqueArgPeri.Add((int)Math.Round(b.ArgumentOfPeriapsisDeg * 10f));
            }

            Assert.GreaterOrEqual(nonZeroNodes, 25, "Expected diverse non-zero LongitudeOfAscendingNodeDeg values.");
            Assert.GreaterOrEqual(nonZeroArgPeri, 25, "Expected diverse non-zero ArgumentOfPeriapsisDeg values.");
            Assert.GreaterOrEqual(uniqueNodes.Count, 25, "Expected at least 25 unique Omega orientations.");
            Assert.GreaterOrEqual(uniqueArgPeri.Count, 25, "Expected at least 25 unique omega orientations.");

            // Test exact SO(3) orthonormality and zero semi-minor axis inflation at inc = 20 deg.
            const float a = 5000f;
            const float e = 0.35f;
            const float incDeg = 20f;
            const float omegaAscDeg = 47.3f;
            const float argPeriDeg = 131.8f;

            double incRad = incDeg * Math.PI / 180.0;
            double ascRad = omegaAscDeg * Math.PI / 180.0;
            double argRad = argPeriDeg * Math.PI / 180.0;

            CosmicVec3 basisX = PlanetOrbitalPhysicsCatalog.RotatePerifocalToEcliptic3D(1.0, 0.0, incRad, ascRad, argRad);
            CosmicVec3 basisZ = PlanetOrbitalPhysicsCatalog.RotatePerifocalToEcliptic3D(0.0, 1.0, incRad, ascRad, argRad);
            Assert.AreEqual(1.0, VecMagD(basisX), 1e-5, "Rotated perifocal +X basis vector must have unit length.");
            Assert.AreEqual(1.0, VecMagD(basisZ), 1e-5, "Rotated perifocal +Z basis vector must have unit length.");
            Assert.AreEqual(0.0, DotD(basisX, basisZ), 1e-5, "Rotated perifocal basis vectors must be orthogonal.");

            CrossD(basisX, basisZ, out double nx, out double ny, out double nz);
            CosmicVec3 normal = new CosmicVec3((float)nx, (float)ny, (float)nz);

            double minR = double.MaxValue;
            double maxR = 0.0;
            bool sawPositiveY = false;
            bool sawNegativeY = false;
            for (int k = 0; k < 72; k++)
            {
                float eccAnom = (float)(TwoPi * k / 72);
                CosmicVec3 p = PlanetOrbitalPhysicsCatalog.SampleKeplerOrbitPoint3D(
                    a, e, incDeg, omegaAscDeg, argPeriDeg, eccAnom);
                double r = VecMagD(p);
                if (r < minR) minR = r;
                if (r > maxR) maxR = r;
                if (p.Y > 1f) sawPositiveY = true;
                if (p.Y < -1f) sawNegativeY = true;

                // Coplanarity check against orbit normal.
                Assert.AreEqual(0.0, DotD(p, normal), 1e-2,
                    $"Sample k={k} deviated from the rotated orbital plane.");
            }

            Assert.AreEqual(a * (1.0 - e), minR, 1e-2, "Inclined orbit periapsis distance must equal a*(1-e).");
            Assert.AreEqual(a * (1.0 + e), maxR, 1e-2, "Inclined orbit apoapsis distance must equal a*(1+e).");
            Assert.IsTrue(sawPositiveY && sawNegativeY, "Inclined orbit must span both +Y and -Y ecliptic sides.");

            // Check semi-minor axis directly (no vertical inflation from old sin/cos bug):
            CosmicVec3 pPeri = PlanetOrbitalPhysicsCatalog.SampleKeplerOrbitPoint3D(a, e, incDeg, omegaAscDeg, argPeriDeg, 0f);
            CosmicVec3 pApo = PlanetOrbitalPhysicsCatalog.SampleKeplerOrbitPoint3D(a, e, incDeg, omegaAscDeg, argPeriDeg, (float)Math.PI);
            CosmicVec3 center = (pPeri + pApo) * 0.5f;
            CosmicVec3 pSemiMinor = PlanetOrbitalPhysicsCatalog.SampleKeplerOrbitPoint3D(a, e, incDeg, omegaAscDeg, argPeriDeg, (float)(Math.PI * 0.5));
            double expectedB = a * Math.Sqrt(1.0 - (double)e * e);
            Assert.AreEqual(expectedB, VecMagD(pSemiMinor - center), 1e-2,
                "Semi-minor axis at E=pi/2 must equal a*sqrt(1-e^2) even at inc=20 deg.");
        }

        [Test]
        public void PhysicalProfiles_CristalAnuCoreSpinRetrogradeCloudsTiltAndDensity()
        {
            var world = CreateWorldWithSecret();
            var canonicalPlanets = world.Bodies.FindAll(b =>
                !b.IsStar && !string.Equals(b.BodyId, "planet_secret_aether", StringComparison.OrdinalIgnoreCase));
            Assert.AreEqual(26, canonicalPlanets.Count, "Expected 26 canonical non-secret planets.");

            // Explicit fixed profiles for planet_cristal (Aetherion) and planet_anu_core.
            var cristal = world.GetBody("planet_cristal");
            Assert.IsNotNull(cristal);
            Assert.AreEqual(2.25f, cristal.MassEarthUnits, 1e-3,
                "planet_cristal (Aetherion) must use fixed 2.25 M profile, not fallback 8.0.");
            var cristalAlias = PlanetOrbitalPhysicsCatalog.GetProfile("custom_aetherion", "Aetherion");
            Assert.AreEqual(2.25f, cristalAlias.MassEarthUnits, 1e-3,
                "Alias lookup for Aetherion must resolve to planet_cristal (2.25 M).");

            var anuCore = world.GetBody("planet_anu_core");
            Assert.IsNotNull(anuCore);
            Assert.AreEqual(12.4f, anuCore.MassEarthUnits, 1e-3,
                "planet_anu_core must use explicit 12.4 M profile.");
            Assert.AreEqual(CelestialGravityClass.SuperEarth, anuCore.GravityClass,
                "planet_anu_core must be SuperEarth.");

            var secret = world.GetBody("planet_secret_aether");
            Assert.IsNotNull(secret);
            Assert.AreEqual(6.4f, secret.MassEarthUnits, 1e-3);
            Assert.AreEqual(CelestialGravityClass.SuperEarth, secret.GravityClass);

            // Jupiter fastest spinner among all 26 planets (~21.7 deg/s, 9.93h).
            var jupiter = world.GetBody("cosmos_planet_jupiter");
            Assert.IsNotNull(jupiter);
            Assert.AreEqual(9.93f, jupiter.RotationPeriodHours, 1e-2);
            Assert.That(jupiter.SpinDegPerSec, Is.InRange(21.4f, 22.0f),
                $"Jupiter spin should be ~21.7 deg/s, got {jupiter.SpinDegPerSec}.");
            Assert.AreEqual(3.13f, jupiter.AxialTiltDeg, 0.5, "Jupiter axial tilt should be ~3.1 deg.");

            for (int i = 0; i < canonicalPlanets.Count; i++)
            {
                var p = canonicalPlanets[i];
                if (ReferenceEquals(p, jupiter)) continue;
                Assert.Greater(Math.Abs(jupiter.SpinDegPerSec), Math.Abs(p.SpinDegPerSec),
                    $"Jupiter must spin faster than {p.BodyId} ({p.SpinDegPerSec} deg/s).");
            }

            // Terra Nova Earth-like reference values.
            var terra = world.GetBody("planet_terra_verde");
            Assert.IsNotNull(terra);
            Assert.AreEqual(23.4f, terra.AxialTiltDeg, 0.5, "Terra Nova axial tilt should be ~23.4 deg.");
            Assert.AreEqual(PlanetOrbitalPhysicsCatalog.EarthSiderealRotationHours, terra.RotationPeriodHours, 0.05);
            Assert.AreEqual(PlanetOrbitalPhysicsCatalog.EarthReferenceVisualSpinDegPerSec, terra.SpinDegPerSec, 0.05);

            // Pyros IV (planet_vulcan) retrograde rotation and retrograde faster cloud shell.
            var vulcan = world.GetBody("planet_vulcan");
            Assert.IsNotNull(vulcan);
            Assert.Less(vulcan.RotationPeriodHours, 0f, "planet_vulcan must have negative RotationPeriodHours.");
            Assert.Less(vulcan.SpinDegPerSec, 0f, "planet_vulcan must have negative SpinDegPerSec.");
            Assert.IsTrue(vulcan.IsRetrograde, "planet_vulcan must set IsRetrograde = true.");
            Assert.Less(vulcan.CloudSpinDegPerSec, vulcan.SpinDegPerSec,
                "planet_vulcan retrograde clouds must spin faster in the negative sense than surface.");

            // Check cloud differential spin, axial tilt diversity, densities, and physical self-consistency across all bodies.
            var distinctTilts = new HashSet<int>();
            float minTilt = float.MaxValue;
            float maxTilt = float.MinValue;

            for (int i = 0; i < world.Bodies.Count; i++)
            {
                var b = world.Bodies[i];
                Assert.Greater(Math.Abs(b.CloudSpinDegPerSec), Math.Abs(b.SpinDegPerSec),
                    $"{b.BodyId}: |CloudSpinDegPerSec| must exceed |SpinDegPerSec|.");
                Assert.AreEqual(Math.Sign(b.SpinDegPerSec), Math.Sign(b.CloudSpinDegPerSec),
                    $"{b.BodyId}: cloud spin sign must match surface spin sign.");
                Assert.GreaterOrEqual(b.CloudDifferentialMultiplier, 1.05f,
                    $"{b.BodyId}: CloudDifferentialMultiplier must be >= 1.05.");
                Assert.Greater(b.BulkDensityGPerCm3, 0f);
                Assert.Greater(b.RealRadiusEarthUnits, 0f);
                Assert.Greater(b.EscapeVelocityKmPerSec, 0f);
                Assert.Greater(b.SurfaceGravityG, 0f);

                if (b.IsStar) continue;

                if (IsGiantClass(b.GravityClass))
                {
                    Assert.Less(b.BulkDensityGPerCm3, 2.0f,
                        $"{b.BodyId} ({b.GravityClass}): giant bulk density must be < 2.0 g/cm3.");
                }
                else if (IsRockyClass(b.GravityClass))
                {
                    Assert.That(b.BulkDensityGPerCm3, Is.InRange(3.5f, 7.5f),
                        $"{b.BodyId} ({b.GravityClass}): rocky bulk density must be in [3.5, 7.5] g/cm3.");
                }

                // Self-consistency check on catalog profile.
                var prof = PlanetOrbitalPhysicsCatalog.GetProfile(b.BodyId, b.Name, b.GravityClass, b.MassEarthUnits, b.MagneticFieldGauss);
                double expectedR = Math.Pow(prof.MassEarthUnits / (prof.BulkDensityGPerCm3 / PlanetOrbitalPhysicsCatalog.EarthBulkDensityGPerCm3), 1.0 / 3.0);
                double expectedVesc = PlanetOrbitalPhysicsCatalog.EarthEscapeVelocityKmPerSec * Math.Sqrt(prof.MassEarthUnits / expectedR);
                Assert.AreEqual(expectedR, prof.RealRadiusEarthUnits, 1e-3, $"{b.BodyId}: radius inconsistent with mass/density.");
                Assert.AreEqual(expectedVesc, prof.EscapeVelocityKmPerSec, 1e-2, $"{b.BodyId}: escape velocity inconsistent.");

                if (!string.Equals(b.BodyId, "planet_secret_aether", StringComparison.OrdinalIgnoreCase))
                {
                    distinctTilts.Add((int)Math.Round(b.AxialTiltDeg * 10f));
                    if (b.AxialTiltDeg < minTilt) minTilt = b.AxialTiltDeg;
                    if (b.AxialTiltDeg > maxTilt) maxTilt = b.AxialTiltDeg;
                }
            }

            for (int i = 0; i < world.OrbitalHubs.Count; i++)
            {
                var h = world.OrbitalHubs[i];
                Assert.Greater(Math.Abs(h.CloudSpinDegPerSec), Math.Abs(h.SpinDegPerSec),
                    $"{h.BodyId}: |CloudSpinDegPerSec| must exceed |SpinDegPerSec|.");
                Assert.AreEqual(Math.Sign(h.SpinDegPerSec), Math.Sign(h.CloudSpinDegPerSec),
                    $"{h.BodyId}: cloud spin sign must match surface spin sign.");
            }

            Assert.GreaterOrEqual(distinctTilts.Count, 15, "Expected diverse AxialTiltDeg values across 26 planets.");
            Assert.GreaterOrEqual(maxTilt - minTilt, 25f, "Expected wide axial tilt range across 26 planets.");
        }

        [Test]
        public void BlackHoles_RadiiAndParameters_StrictlyMonotonicWithMass()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(TestSeed), TestSeed);
            Assert.AreEqual(4, world.BlackHoles.Count, "Expected 4 Kerr singularities.");

            var sorted = new List<BlackHolePhysicsBody>(world.BlackHoles);
            sorted.Sort((x, y) => x.MassSolarUnits.CompareTo(y.MassSolarUnits));

            Assert.AreEqual(14.5f, sorted[0].MassSolarUnits, 1e-3);
            Assert.AreEqual(19.0f, sorted[1].MassSolarUnits, 1e-3);
            Assert.AreEqual(28.0f, sorted[2].MassSolarUnits, 1e-3);
            Assert.AreEqual(64.0f, sorted[3].MassSolarUnits, 1e-3);

            for (int i = 0; i < sorted.Count; i++)
            {
                var bh = sorted[i];
                Assert.IsTrue(IsFiniteVec(bh.Position), $"{bh.BodyId}: position not finite.");
                Assert.Less(bh.EventHorizonRadius, bh.PhotonSphereRadius);
                Assert.Less(bh.PhotonSphereRadius, bh.AccretionInnerRadius);
                Assert.Less(bh.AccretionInnerRadius, bh.AccretionOuterRadius);
                Assert.Less(bh.EventHorizonRadius, bh.NoEscapeCaptureRadius);
                Assert.Less(bh.NoEscapeCaptureRadius, bh.GravityWellRadius);

                if (i > 0)
                {
                    var prev = sorted[i - 1];
                    Assert.Greater(bh.MassSolarUnits, prev.MassSolarUnits);
                    Assert.Greater(bh.EventHorizonRadius, prev.EventHorizonRadius,
                        $"{bh.BodyId} EventHorizonRadius must exceed {prev.BodyId}.");
                    Assert.Greater(bh.PhotonSphereRadius, prev.PhotonSphereRadius);
                    Assert.Greater(bh.AccretionInnerRadius, prev.AccretionInnerRadius);
                    Assert.Greater(bh.AccretionOuterRadius, prev.AccretionOuterRadius);
                    Assert.Greater(bh.NoEscapeCaptureRadius, prev.NoEscapeCaptureRadius,
                        $"{bh.BodyId} NoEscapeCaptureRadius must exceed {prev.BodyId}.");
                    Assert.Greater(bh.GravityWellRadius, prev.GravityWellRadius,
                        $"{bh.BodyId} GravityWellRadius must exceed {prev.BodyId}.");
                    Assert.Greater(bh.MagneticFieldRadius, prev.MagneticFieldRadius,
                        $"{bh.BodyId} MagneticFieldRadius must exceed {prev.BodyId}.");
                    Assert.Greater(bh.PeakMagneticFieldGauss, prev.PeakMagneticFieldGauss);
                    Assert.Greater(bh.GravitationalParameter, prev.GravitationalParameter);
                }
            }
        }

        [Test]
        public void InitialLayout_ZeroDockingOverlap_FlightBudgetAndCoordBounds()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(TestSeed), TestSeed);
            Assert.AreEqual(27, world.Bodies.Count, "Canonical unlocked=false world must have 27 bodies (Sun + 26 planets).");

            var planets = world.Bodies.FindAll(b => !b.IsStar);
            Assert.AreEqual(26, planets.Count);

            float maxCoord = 0f;
            for (int i = 0; i < planets.Count; i++)
            {
                maxCoord = Math.Max(maxCoord, CosmicVec3.Distance(planets[i].Position, CosmicVec3.Zero));
                for (int j = i + 1; j < planets.Count; j++)
                {
                    float dist = CosmicVec3.Distance(planets[i].Position, planets[j].Position);
                    float minAllowed = planets[i].DockingOrbitRadius + planets[j].DockingOrbitRadius;
                    Assert.Greater(dist, minAllowed,
                        $"DockingOrbitRadius overlap between {planets[i].BodyId} and {planets[j].BodyId} at t=0.");
                }
            }

            var terra = world.GetBody("planet_terra_verde");
            Assert.IsNotNull(terra);
            float far = 0f;
            for (int i = 0; i < planets.Count; i++)
            {
                if (!ReferenceEquals(planets[i], terra))
                    far = Math.Max(far, SurfaceGap(terra, planets[i]));
            }

            Assert.LessOrEqual(far / LayoutReferenceCruiseSpeed, 120.5f,
                $"Farthest surface gap from Terra Nova at 85 m/s must be <= 120.5 s, got {far / LayoutReferenceCruiseSpeed}.");
            Assert.Less(maxCoord, 20000f,
                $"Max planet coordinate must stay < 20000 m, got {maxCoord}.");

            var sun = world.Bodies[0];
            for (int i = 0; i < planets.Count; i++)
            {
                var p = planets[i];
                Assert.Greater(CosmicVec3.Distance(p.Position, sun.Position) - p.DockingOrbitRadius,
                    sun.AtmosphereRadius + 14f * SpaceFlightPhysicsWorld.SunScale,
                    $"{p.BodyId} docking ring invades Sun heat zone.");
                for (int hi = 0; hi < world.OrbitalHubs.Count; hi++)
                {
                    var hub = world.OrbitalHubs[hi];
                    Assert.Greater(CosmicVec3.Distance(p.Position, hub.Position),
                        p.DockingOrbitRadius + hub.DockingOrbitRadius + 300f,
                        $"{p.BodyId} too close to hub {hub.BodyId}.");
                }
                for (int bi = 0; bi < world.BlackHoles.Count; bi++)
                {
                    var bh = world.BlackHoles[bi];
                    Assert.Greater(CosmicVec3.Distance(p.Position, bh.Position),
                        p.DockingOrbitRadius + bh.GravityWellRadius,
                        $"{p.BodyId} docking ring enters black hole {bh.BodyId} well.");
                }
            }
        }

        [Test]
        public void SimulationStep600Seconds_VisibleMotion_WrappedAngles_NoNaN_NoPlanetCollision()
        {
            var world = CreateWorldWithSecret();
            var tracked = CollectAllOrbitingBodies(world);
            var startPositions = new CosmicVec3[tracked.Count];
            for (int i = 0; i < tracked.Count; i++)
                startPositions[i] = tracked[i].Position;

            // Step() caps each call at 0.25s, so 2400 calls advance exactly 600s of flight.
            for (int step = 0; step < 2400; step++)
                world.Step(default, 0.25f);

            Assert.GreaterOrEqual(world.SimulationClockSeconds, 599.5f,
                "Expected full 600 seconds of simulated flight.");

            float twoPiF = (float)TwoPi;
            for (int i = 0; i < tracked.Count; i++)
            {
                var b = tracked[i];
                Assert.IsTrue(IsFiniteVec(b.Position), $"{b.BodyId}: non-finite position after 600s.");
                Assert.IsTrue(IsFiniteVec(b.Velocity), $"{b.BodyId}: non-finite velocity after 600s.");

                float moved = CosmicVec3.Distance(b.Position, startPositions[i]);
                Assert.Greater(moved, 10f, $"{b.BodyId}: expected visible orbital displacement after 600s, got {moved} m.");

                Assert.GreaterOrEqual(b.MeanAnomalyRad, 0f, $"{b.BodyId}: MeanAnomalyRad < 0.");
                Assert.Less(b.MeanAnomalyRad, twoPiF, $"{b.BodyId}: MeanAnomalyRad >= 2*pi.");
                Assert.GreaterOrEqual(b.OrbitalAngleRad, 0f, $"{b.BodyId}: OrbitalAngleRad < 0.");
                Assert.Less(b.OrbitalAngleRad, twoPiF, $"{b.BodyId}: OrbitalAngleRad >= 2*pi.");
                Assert.GreaterOrEqual(b.EccentricAnomalyRad, 0f, $"{b.BodyId}: EccentricAnomalyRad < 0.");
                Assert.Less(b.EccentricAnomalyRad, twoPiF, $"{b.BodyId}: EccentricAnomalyRad >= 2*pi.");
                Assert.GreaterOrEqual(b.TrueAnomalyRad, 0f, $"{b.BodyId}: TrueAnomalyRad < 0.");
                Assert.Less(b.TrueAnomalyRad, twoPiF, $"{b.BodyId}: TrueAnomalyRad >= 2*pi.");
            }

            // Check no planet-to-planet surface collisions after 600s.
            var planets = world.Bodies.FindAll(b => !b.IsStar);
            for (int i = 0; i < planets.Count; i++)
            {
                for (int j = i + 1; j < planets.Count; j++)
                {
                    float dist = CosmicVec3.Distance(planets[i].Position, planets[j].Position);
                    float minSurfaceSum = planets[i].SurfaceRadius + planets[j].SurfaceRadius;
                    Assert.Greater(dist, minSurfaceSum,
                        $"Planet collision after 600s between {planets[i].BodyId} and {planets[j].BodyId}.");
                }
            }

            for (int i = 0; i < world.Asteroids.Count; i++)
            {
                var ast = world.Asteroids[i];
                Assert.IsTrue(IsFiniteVec(ast.Position), $"Asteroid {ast.AsteroidId}: non-finite position.");
                Assert.IsTrue(IsFiniteVec(ast.Velocity), $"Asteroid {ast.AsteroidId}: non-finite velocity.");
                Assert.GreaterOrEqual(ast.OrbitAngleRad, 0f);
                Assert.Less(ast.OrbitAngleRad, twoPiF);
            }

            for (int i = 0; i < world.Comets.Count; i++)
            {
                var cm = world.Comets[i];
                Assert.IsTrue(IsFiniteVec(cm.Position), $"Comet {cm.CometId}: non-finite position.");
                Assert.IsTrue(IsFiniteVec(cm.Velocity), $"Comet {cm.CometId}: non-finite velocity.");
            }
        }

        [Test]
        public void Comets_EllipticalOrbitFocusAndVelocityMonotonicity_NoCrashOrNaN()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(TestSeed), TestSeed);
            var elliptical = world.Comets.FindAll(c => c != null && !c.IsLocalSectorRoamer);
            Assert.GreaterOrEqual(elliptical.Count, 1, "Expected at least one elliptical comet.");

            double scale = PlanetOrbitalPhysicsCatalog.UnifiedKeplerSpeedFactor
                * SpaceFlightPhysicsWorld.PlanetOrbitalMotionScale;
            double expectedK = (double)SpaceFlightPhysicsWorld.SunGravitationalParam * scale * scale;

            // Check exact focus bounds (c = a*e) and unified Kepler angular speed at t=0.
            var initialR = new double[elliptical.Count];
            var initialV = new double[elliptical.Count];
            for (int i = 0; i < elliptical.Count; i++)
            {
                var c = elliptical[i];
                Assert.IsTrue(IsFiniteVec(c.Position), $"Comet {c.Name}: non-finite initial position.");
                Assert.IsTrue(IsFiniteVec(c.Velocity), $"Comet {c.Name}: non-finite initial velocity.");

                double a = c.OrbitSemiMajor;
                double e = c.OrbitEccentricity;
                double r = VecMagD(c.Position);
                double rMin = a * (1.0 - e);
                double rMax = a * (1.0 + e);
                Assert.That(r, Is.InRange(rMin - 1.0, rMax + 1.0),
                    $"Comet {c.Name}: heliocentric radius {r} outside exact focus bounds [{rMin}, {rMax}].");

                double w = c.OrbitAngularSpeed;
                double k = w * w * a * a * a;
                double relErr = Math.Abs(k - expectedK) / expectedK;
                Assert.Less(relErr, 1e-3, $"Comet {c.Name}: angular speed diverged from unified Kepler 3rd Law.");

                initialR[i] = r;
                initialV[i] = VecMagD(c.Velocity);
            }

            // Step 200 seconds and verify vis-viva monotonicity (closer radius => higher speed).
            for (int s = 0; s < 800; s++)
                world.Step(default, 0.25f);

            int compared = 0;
            for (int i = 0; i < elliptical.Count; i++)
            {
                var c = elliptical[i];
                Assert.IsTrue(IsFiniteVec(c.Position), $"Comet {c.Name}: non-finite position after stepping.");
                Assert.IsTrue(IsFiniteVec(c.Velocity), $"Comet {c.Name}: non-finite velocity after stepping.");

                double a = c.OrbitSemiMajor;
                double e = c.OrbitEccentricity;
                double r = VecMagD(c.Position);
                double v = VecMagD(c.Velocity);
                Assert.That(r, Is.InRange(a * (1.0 - e) - 1.0, a * (1.0 + e) + 1.0),
                    $"Comet {c.Name}: stepped radius left exact focus ellipse.");

                if (Math.Abs(r - initialR[i]) > 5.0)
                {
                    compared++;
                    if (r < initialR[i])
                        Assert.Greater(v, initialV[i], $"Comet {c.Name}: speed must increase when moving closer to Sun.");
                    else
                        Assert.Less(v, initialV[i], $"Comet {c.Name}: speed must decrease when moving farther from Sun.");
                }
            }
            Assert.GreaterOrEqual(compared, 1, "Expected at least one comet to shift radius > 5m over 200s.");
        }

        [Test]
        public void AutopilotAndWarp_WithMotionScale25_ConvergeToKharDunAndJupiter()
        {
            AssertAutopilotConverges("planet_terra_verde", "planet_khardun", 300f);
            AssertAutopilotConverges("planet_terra_verde", "cosmos_planet_jupiter", 360f);

            AssertWarpConverges("planet_terra_verde", "planet_khardun", 90f);
            AssertWarpConverges("planet_terra_verde", "cosmos_planet_jupiter", 90f);
        }

        private static void AssertAutopilotConverges(string startBodyId, string targetBodyId, float maxSeconds)
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(TestSeed), TestSeed);
            var start = world.GetBody(startBodyId);
            var target = world.GetBody(targetBodyId);
            Assert.IsNotNull(start, $"Missing start body {startBodyId}.");
            Assert.IsNotNull(target, $"Missing target body {targetBodyId}.");

            world.SpawnShipNearPlanet(start.BodyId);
            float arrive = SpaceAutopilotRules.ComputeArrivalRadius(target.DockingOrbitRadius, target.SurfaceRadius);
            var obstacles = new List<AutopilotObstacle>();
            bool arrived = false;
            float minSurfaceGap = float.MaxValue;
            const float dt = 0.05f;
            int maxSteps = (int)Math.Ceiling(maxSeconds / dt);

            for (int step = 0; step < maxSteps && !arrived; step++)
            {
                obstacles.Clear();
                for (int b = 0; b < world.Bodies.Count; b++)
                {
                    var body = world.Bodies[b];
                    if (ReferenceEquals(body, target)) continue;
                    float r = body.IsStar
                        ? Math.Max(body.AtmosphereRadius, body.SurfaceRadius * 1.6f) + 400f
                        : SpaceAutopilotRules.PlanetClearance(body.SurfaceRadius, body.AtmosphereRadius);
                    obstacles.Add(new AutopilotObstacle(body.Position, r));
                    if (!body.IsStar)
                        minSurfaceGap = Math.Min(minSurfaceGap, CosmicVec3.Distance(world.Ship.Position, body.Position) - body.SurfaceRadius);
                }

                float cruise = Math.Max(85f, world.Ship.MaxNormalSpeed);
                CosmicVec3 leadTarget = SpaceAutopilotRules.ComputeLeadTargetPosition(
                    world.Ship.Position, target.Position, target.Velocity, cruise, 45f);
                var heading = SpaceAutopilotRules.ComputeDesiredHeading(world.Ship.Position, leadTarget, obstacles, 1500f);
                var input = SpaceAutopilotRules.ComputeSteeringInput(
                    world.Ship.Orientation, world.Ship.LocalAngularVelocity, world.Ship.Velocity - target.Velocity * 0.5f, heading);
                world.Step(input, dt);

                Assert.IsTrue(IsFiniteVec(world.Ship.Position), $"Autopilot to {targetBodyId}: non-finite ship position.");
                arrived = SpaceAutopilotRules.HasArrived(CosmicVec3.Distance(world.Ship.Position, target.Position), arrive);
            }

            Assert.IsTrue(arrived,
                $"Autopilot failed to converge to {targetBodyId} within {maxSeconds}s at motionScale={SpaceFlightPhysicsWorld.PlanetOrbitalMotionScale}.");
            Assert.Greater(minSurfaceGap, 0f,
                $"Autopilot to {targetBodyId} penetrated another planet's surface.");
        }

        private static void AssertWarpConverges(string startBodyId, string targetBodyId, float maxSeconds)
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(TestSeed), TestSeed);
            var start = world.GetBody(startBodyId);
            var target = world.GetBody(targetBodyId);
            Assert.IsNotNull(start);
            Assert.IsNotNull(target);

            world.SpawnShipNearPlanet(start.BodyId);
            world.RefillWarpFuel();
            world.SelectTargetBody(target.BodyId);

            bool engaged = world.TryEngageWarpToTarget(out string msg);
            Assert.IsTrue(engaged, $"Warp to {targetBodyId} failed to engage: {msg}");

            const float dt = 0.05f;
            int maxSteps = (int)Math.Ceiling(maxSeconds / dt);
            bool exitedWarp = false;
            for (int step = 0; step < maxSteps; step++)
            {
                world.Step(default, dt);
                Assert.IsTrue(IsFiniteVec(world.Ship.Position), $"Warp to {targetBodyId}: non-finite ship position.");
                Assert.IsTrue(IsFiniteVec(world.Ship.Velocity), $"Warp to {targetBodyId}: non-finite ship velocity.");
                if (!world.Ship.WarpActive)
                {
                    exitedWarp = true;
                    break;
                }
            }

            Assert.IsTrue(exitedWarp, $"Warp to {targetBodyId} did not finish within {maxSeconds}s.");
            float finalDist = CosmicVec3.Distance(world.Ship.Position, target.Position);
            Assert.LessOrEqual(finalDist, target.DockingOrbitRadius * 1.45f,
                $"Warp to {targetBodyId} stopped too far from docking ring ({finalDist} vs {target.DockingOrbitRadius}).");
            Assert.Greater(finalDist, target.SurfaceRadius,
                $"Warp to {targetBodyId} ended inside planet surface.");
        }

        [Test]
        public void WrapAngleRad_AndSpinGuards_HandleNegativesTwoPiAndNonFinite()
        {
            float twoPiF = (float)TwoPi;
            float[] samples = { -10f * twoPiF, -0.0001f, 0f, twoPiF, twoPiF - 1e-7f, float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            for (int i = 0; i < samples.Length; i++)
            {
                float w = PlanetOrbitalPhysicsCatalog.WrapAngleRad(samples[i]);
                Assert.GreaterOrEqual(w, 0f, $"WrapAngleRad({samples[i]}) < 0.");
                Assert.Less(w, twoPiF, $"WrapAngleRad({samples[i]}) >= 2*pi.");
            }

            Assert.AreEqual(0.0, PlanetOrbitalPhysicsCatalog.WrapAngleRadDouble(double.NaN), 1e-12);
            Assert.AreEqual(0.0, PlanetOrbitalPhysicsCatalog.WrapAngleRadDouble(double.NegativeInfinity), 1e-12);
            Assert.AreEqual(0.0, PlanetOrbitalPhysicsCatalog.WrapAngleRadDouble(TwoPi), 1e-12);

            Assert.AreEqual(0f, PlanetOrbitalPhysicsCatalog.ComputeSpinDegPerSec(0f), 1e-6);
            Assert.AreEqual(0f, PlanetOrbitalPhysicsCatalog.ComputeSpinDegPerSec(0.001f), 1e-6);
            Assert.AreEqual(0f, PlanetOrbitalPhysicsCatalog.ComputeSpinDegPerSec(float.NaN), 1e-6);
            Assert.AreEqual(45f, PlanetOrbitalPhysicsCatalog.ComputeSpinDegPerSec(0.1f), 1e-6);
            Assert.AreEqual(-45f, PlanetOrbitalPhysicsCatalog.ComputeSpinDegPerSec(-0.1f), 1e-6);

            Assert.AreEqual(10.5f, PlanetOrbitalPhysicsCatalog.ComputeCloudSpinDegPerSec(10f, 0.5f), 1e-4,
                "Cloud differential multiplier must clamp to >= 1.05x.");
            Assert.AreEqual(-10.5f, PlanetOrbitalPhysicsCatalog.ComputeCloudSpinDegPerSec(-10f, float.NaN), 1e-4,
                "Cloud spin guard must preserve retrograde sign and clamp multiplier >= 1.05x.");
        }
    }
}
