using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class SpaceFlightPhysics3DTests
    {
        [Test]
        public void NewtonFirstAndSecondLaws_PureNewtonianConservesMomentum_AndFlightAssistDamps()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            // Coloca longe do Sol e planetas para isolar a 1ª Lei de Newton no vácuo
            world.Ship.Position = new CosmicVec3(0f, 380f, 0f);
            world.Ship.Velocity = CosmicVec3.Zero;
            world.Ship.Orientation = CosmicQuat.Identity;
            world.Ship.FlightAssistEnabled = false;

            var thrust = new SpaceFlightControlInput { ThrottleForward = 1f };
            for (int i = 0; i < 20; i++)
                world.Step(thrust, 0.05f); // 1.0s de empuxo

            float speedAfterBurn = world.Ship.Velocity.Magnitude;
            Assert.Greater(speedAfterBurn, 35f, "2ª Lei de Newton: empuxo contínuo deve acelerar a nave (a = F/m).");
            Assert.Greater(world.Telemetry.GForce, 2.0f, "Força G própria deve refletir o empuxo aplicado.");

            // Solta os propulsores em Modo Newtoniano Puro: velocidade no vácuo deve se conservar!
            var coast = default(SpaceFlightControlInput);
            for (int i = 0; i < 40; i++)
                world.Step(coast, 0.05f); // 2.0s de deriva livre

            Assert.Greater(world.Ship.Velocity.Magnitude, speedAfterBurn * 0.90f,
                "1ª Lei de Newton (Flight Assist OFF): nave deve conservar momento no vácuo sem atrito artificial.");

            // Liga Flight Assist (RCS): agora a nave desacelera suavemente até estacionar!
            world.ToggleFlightAssist();
            Assert.IsTrue(world.Ship.FlightAssistEnabled);
            for (int i = 0; i < 60; i++)
                world.Step(coast, 0.05f); // 3.0s

            Assert.Less(world.Ship.Velocity.Magnitude, speedAfterBurn * 0.15f,
                "Com Flight Assist ON (RCS), contra-empuxo automático deve estabilizar a nave.");
        }

        [Test]
        public void UniversalGravitation_And_KeplerThirdLaw_PullShipAndOrbitPlanetsCorrectly()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            Assert.AreEqual(12, world.Bodies.Count, "1 Sol Central + 11 Planetas oficiais.");
            Assert.AreEqual(84, world.Asteroids.Count, "84 asteroides físicos no cinturão.");

            // 3ª Lei de Kepler: planeta mais interno tem velocidade angular estritamente maior que planeta externo
            var inner = world.Bodies[1];
            var outer = world.Bodies[world.Bodies.Count - 1];
            Assert.Greater(inner.AngularSpeedRadPerSec, outer.AngularSpeedRadPerSec,
                "3ª Lei de Kepler: planetas internos devem orbitar mais rápido que planetas externos.");

            // Gravitação Universal: nave parada perto de Terra Nova deve ser puxada em direção ao planeta
            var terra = world.GetBody("planet_terra_verde");
            Assert.IsNotNull(terra);
            world.Ship.FlightAssistEnabled = false;
            world.Ship.Position = terra.Position + new CosmicVec3(terra.AtmosphereRadius + 14f, 0f, 0f);
            world.Ship.Velocity = terra.Velocity;

            CosmicVec3 grav = world.ComputeTotalGravityAcceleration(world.Ship.Position);
            CosmicVec3 towardTerra = (terra.Position - world.Ship.Position).Normalized;
            Assert.Greater(CosmicQuat.Dot(grav, towardTerra), 0.5f,
                "Poço gravitacional do planeta deve puxar a nave radialmente para seu centro de massa.");
            Assert.Greater(world.Telemetry.EscapeVelocity, world.Telemetry.CircularOrbitalVelocity,
                "Velocidade de escape deve ser sqrt(2) * velocidade orbital circular.");
        }

        [Test]
        public void AtmosphericRepulsor_AsteroidElasticCollision_And_6DofQuaternionStayStable()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            var terra = world.GetBody("planet_terra_verde");

            // 1. Escudo repulsor impede atravessar o planeta
            bool impactFired = false;
            world.OnCollisionImpact += _ => impactFired = true;
            world.Ship.FlightAssistEnabled = false;
            world.Ship.Position = terra.Position + new CosmicVec3(terra.AtmosphereRadius + 1.0f, 0f, 0f);
            world.Ship.Velocity = terra.Velocity + new CosmicVec3(-35f, 0f, 0f);
            world.Step(default, 0.1f);

            float distAfter = CosmicVec3.Distance(world.Ship.Position, terra.Position);
            Assert.GreaterOrEqual(distAfter, terra.AtmosphereRadius - 0.01f, "Escudo repulsor deve manter a nave fora da superfície.");
            Assert.IsTrue(impactFired, "Colisão forte no escudo repulsor deve disparar evento de impacto.");

            // 2. Colisão elástica com asteroide
            var ast = world.Asteroids[0];
            world.Ship.Position = ast.Position + new CosmicVec3(ast.Radius + 1.5f, 0f, 0f);
            world.Ship.Velocity = ast.Velocity + new CosmicVec3(-24f, 0f, 0f);
            world.Step(default, 0.05f);
            Assert.Greater(world.Ship.LastCollisionImpulse, 1f, "Colisão elástica com asteroide deve aplicar impulso físico real.");

            // 3. Quatérnion 6-DOF sem gimbal lock ao fazer loop vertical completo (> 90°)
            var pitchInput = new SpaceFlightControlInput { Pitch = 1f, Roll = 0.5f };
            for (int i = 0; i < 60; i++)
                world.Step(pitchInput, 0.05f);

            var q = world.Ship.Orientation;
            float qLen = Mathf.Sqrt(q.X * q.X + q.Y * q.Y + q.Z * q.Z + q.W * q.W);
            Assert.AreEqual(1.0f, qLen, 0.002f, "Quatérnion da nave deve permanecer unitário sem NaN nem gimbal lock.");
            Assert.IsFalse(float.IsNaN(world.Ship.Position.X));
        }

        [Test]
        public void QuantumWarp_ArrivesInTargetDockingOrbit_And_3DControllerWithHudBuildsCleanly()
        {
            var session = new GameSession(7742);
            var host = new GameObject("SpaceFlight3DTestHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                Assert.AreEqual(11, ctrl.SpawnedPlanetCount);
                Assert.AreEqual(84, ctrl.SpawnedAsteroidCount);
                Assert.IsNotNull(ctrl.PlayerShipObject);

                var hud = host.AddComponent<SpaceFlightHudOverlay>();
                hud.Initialize(session, ctrl, null);
                hud.SetVisible(true);

                // Trava alvo em Oceania Prime e aciona Dobra Quântica
                ctrl.PhysicsWorld.SelectTargetBody("planet_oceania");
                bool arrived = false;
                ctrl.PhysicsWorld.OnWarpArrived += b =>
                {
                    if (b.BodyId == "planet_oceania") arrived = true;
                };

                Assert.IsTrue(ctrl.PhysicsWorld.TryEngageWarpToTarget(out string warpMsg), warpMsg);
                for (int i = 0; i < 400 && !arrived; i++)
                    ctrl.StepAndSync(0.05f, readLiveInput: false);

                Assert.IsTrue(arrived, "Dobra Quântica deve levar a Nave-Mãe até a órbita de Oceania Prime.");
                Assert.IsTrue(ctrl.PhysicsWorld.Telemetry.IsInDockingOrbit, "Ao sair da Dobra, nave deve estar em órbita de acoplagem.");
                Assert.IsTrue(ctrl.PhysicsWorld.Ship.OrbitMatchActive, "Saída de Dobra deve engajar Sincronia Orbital automática.");

                hud.RefreshNow();
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
