using System;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Travas automatizadas anti-piscada e anti-overdraw do Campo de Força da nave no Espaço 3D:
    /// - Elimina strobe de 24 rad/s na saída da Sobrecarga [3];
    /// - Elimina alternância ON/OFF sob rajadas de frota/guardas ou repulsor planetário;
    /// - Impede falso impacto de 6 m/s na depenetração suave de planetas e garante Orbit Match seguro em todos os 27 corpos;
    /// - Garante renderQueue da lente espaço-tempo ANTES do domo/turbinas e silhueta cristalina sem corte seco nem banho branco.
    /// </summary>
    public class SpaceShieldFieldStabilityTests
    {
        [Test]
        public void ForceFieldOverchargeTail_FadesMonotonicallyWithoutStrobeFlicker()
        {
            var state = default(SpaceShieldFieldVisualState);

            // Rampa até regime estável de [3] CAMPO FORÇA
            float t = 0f;
            for (int i = 0; i < 60; i++)
            {
                t += 1f / 60f;
                SpaceShieldFieldVisualRules.Step(ref state, 1f / 60f, isForceFieldOvercharged: true, forceFieldRemainingSeconds: 3.0f, timeSeconds: t);
            }
            Assert.IsTrue(state.IsRigVisible);
            Assert.IsTrue(state.AreSacredOverchargeLayersVisible);
            Assert.Greater(state.DomeAlpha, 0.72f);
            Assert.Greater(state.MerkabaLineAlphaScale, 0.85f);

            // Durante o último 0.70s + pós-término: fade suave sem oscilações abruptas (> 0.04 por frame) nem religar
            float prevAlpha = state.DomeAlpha;
            int upwardReversals = 0;
            for (int i = 0; i < 90; i++)
            {
                t += 1f / 60f;
                float rem = Math.Max(0f, 0.70f - i * (1f / 60f));
                bool active = rem > 0.01f;
                SpaceShieldFieldVisualRules.Step(ref state, 1f / 60f, isForceFieldOvercharged: active, forceFieldRemainingSeconds: rem, timeSeconds: t);
                if (state.DomeAlpha > prevAlpha + 0.025f)
                    upwardReversals++;
                prevAlpha = state.DomeAlpha;
            }

            Assert.AreEqual(0, upwardReversals, "Saída do [3] Campo de Força não deve piscar/strobar.");
            Assert.IsFalse(state.IsRigVisible, "Rig do escudo deve desligar limpo após concluir o fade-out.");
            Assert.IsFalse(state.AreSacredOverchargeLayersVisible);
        }

        [Test]
        public void RapidPassiveFleetHits_StaySmoothWithoutRigThrashingOrWhiteout()
        {
            var state = default(SpaceShieldFieldVisualState);
            int visibilityToggles = 0;
            bool prevVisible = false;
            float maxDomeAlpha = 0f;
            float maxImpactFlash = 0f;

            // Simula 4 segundos de tiros rápidos de frota inimiga a cada 0.10s (sem [3] ativo, escudo HP > 0)
            float t = 0f;
            for (int frame = 0; frame < 240; frame++)
            {
                if (frame % 6 == 0)
                {
                    SpaceShieldFieldVisualRules.RegisterImpactPulse(
                        ref state,
                        strength01: 0.32f,
                        isForceFieldOvercharged: false,
                        currentShieldHp: 220f,
                        heavyImpact: false);
                }

                t += 1f / 60f;
                SpaceShieldFieldVisualRules.Step(ref state, 1f / 60f, isForceFieldOvercharged: false, forceFieldRemainingSeconds: 0f, timeSeconds: t);

                if (state.IsRigVisible != prevVisible)
                {
                    visibilityToggles++;
                    prevVisible = state.IsRigVisible;
                }
                if (state.DomeAlpha > maxDomeAlpha) maxDomeAlpha = state.DomeAlpha;
                if (state.ImpactFlash01 > maxImpactFlash) maxImpactFlash = state.ImpactFlash01;

                Assert.IsFalse(state.AreSacredOverchargeLayersVisible,
                    "Tiros passivos sem [3] não devem ligar/piscar discos Metatron nem anéis Merkaba.");
            }

            Assert.LessOrEqual(visibilityToggles, 2,
                $"Sob rajada contínua o campo deve manter ondulação estável sem ficar ligando/desligando (toggles={visibilityToggles}).");
            Assert.LessOrEqual(maxDomeAlpha, 0.45f, "Ripple passivo deve permanecer cristalino e translúcido.");
            Assert.LessOrEqual(maxImpactFlash, 0.53f, "ImpactFlash deve ser limitado para nunca estourar branco leitoso.");
        }

        [Test]
        public void DepletedShield_IgnoresPassiveImpactFlash()
        {
            var state = default(SpaceShieldFieldVisualState);
            bool accepted = SpaceShieldFieldVisualRules.RegisterImpactPulse(
                ref state,
                strength01: 0.5f,
                isForceFieldOvercharged: false,
                currentShieldHp: 0f,
                heavyImpact: false);

            SpaceShieldFieldVisualRules.Step(ref state, 1f / 60f, isForceFieldOvercharged: false, forceFieldRemainingSeconds: 0f, timeSeconds: 1f);

            Assert.IsFalse(accepted);
            Assert.IsFalse(state.IsRigVisible);
            Assert.AreEqual(0f, state.DomeAlpha, 1e-4f);
        }

        [Test]
        public void PlanetKeepOut_SoftDepenetrationReportsZeroImpact_AndOrbitMatchNeverTriggersCollisionSpam()
        {
            // 1. Depenetração suave sem velocidade de entrada não pode reportar falso choque de 6 m/s
            var pos = new CosmicVec3(699.8f, 0f, 0f);
            var vel = new CosmicVec3(0.5f, 0f, 0f);
            bool touched = SpacePlanetKeepOutRules.ResolveSegment(
                CosmicVec3.Zero, 700f, new CosmicVec3(699.9f, 0f, 0f), ref pos, ref vel, CosmicVec3.Zero, out float softImpact);
            Assert.IsTrue(touched);
            Assert.GreaterOrEqual(pos.Magnitude, 700f);
            Assert.AreEqual(0f, softImpact, 1e-4f, "Empurrão suave sem velocidade de entrada não deve disparar alerta/flash de impacto.");

            // 2. Orbit Match seguro acima de KeepOutRadius para TODOS os 27 corpos celestes (incluindo Júpiter Titã)
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            for (int i = 0; i < world.Bodies.Count; i++)
            {
                var b = world.Bodies[i];
                if (b.IsStar) continue;
                float keepOut = SpacePlanetKeepOutRules.KeepOutRadius(b.SurfaceRadius, b.AtmosphereRadius, isStar: false);
                float safeOrbit = SpacePlanetKeepOutRules.SafeOrbitDistance(b.SurfaceRadius, b.AtmosphereRadius, b.DockingOrbitRadius, isStar: false);
                Assert.Greater(safeOrbit, keepOut + 20f,
                    $"Planeta {b.Name} precisa de órbita segura > KeepOut+20m (safe={safeOrbit:0.0}, keepOut={keepOut:0.0}).");
            }

            // 3. Simula 10 segundos (600 steps) em Orbit Match ao redor de Júpiter Titã e Terra Nova: ZERO OnCollisionImpact!
            int impactEvents = 0;
            world.OnCollisionImpact += _ => impactEvents++;

            string[] testPlanets = { "planet_terra_verde", "cosmos_planet_jupiter" };
            foreach (string pid in testPlanets)
            {
                var planet = world.GetBody(pid);
                Assert.IsNotNull(planet);
                float keepOut = SpacePlanetKeepOutRules.KeepOutRadius(planet.SurfaceRadius, planet.AtmosphereRadius, isStar: false);
                world.Ship.Position = planet.Position + new CosmicVec3(keepOut + 32f, 0f, 0f);
                world.Ship.Velocity = planet.Velocity;
                world.Ship.OrbitMatchActive = true;
                world.Ship.OrbitMatchBodyId = planet.BodyId;

                for (int step = 0; step < 300; step++)
                    world.Step(default, 1f / 60f);
            }

            Assert.AreEqual(0, impactEvents, "Orbit Match estável ao redor de planetas não pode disparar colisões/piscadas do escudo.");
        }

        [Test]
        public void SacredShieldShadersAndRenderQueue_PreventOverdrawAndWhiteOvalCutout()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string sacredShader = File.ReadAllText(Path.Combine(assetsRoot, "Resources", "Shaders", "VFX", "VFX_SacredGeometryField.shader"));
            string lensShader = File.ReadAllText(Path.Combine(assetsRoot, "Resources", "Shaders", "VFX", "VFX_MagneticSpacetimeDistortion.shader"));
            string sacredCs = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "SpaceFlightWorld3DController.SacredFields.cs"));

            // Trava contra retorno da borda oval seca e do banho branco uniforme 0.32 no shader do escudo
            StringAssert.Contains("outerEdgeFeather", sacredShader,
                "VFX_SacredGeometryField.shader deve suavizar a silhueta externa para evitar corte oval seco.");
            StringAssert.DoesNotContain("_ImpactFlash * (0.32 +", sacredShader,
                "VFX_SacredGeometryField.shader não deve conter o banho branco uniforme 0.32 no centro do domo.");

            // Trava na lente espaço-tempo: feather suave + renderQueue antes do domo/turbinas (-10)
            StringAssert.Contains("outerFeather *= outerFeather", lensShader,
                "VFX_MagneticSpacetimeDistortion.shader deve suavizar quadraticamente a borda externa.");
            StringAssert.Contains("renderQueueOffset: -10", sacredCs,
                "ShieldSpacetimeLensShell / HealingSpacetimeLensShell devem renderizar antes do domo e turbinas (Transparent - 10).");
            StringAssert.DoesNotContain("Mathf.Sin(now * 24f)", sacredCs,
                "TickMothershipSacredFields não deve conter strobe de 24 rad/s.");
        }

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(dir); i++)
            {
                string direct = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(direct)) return direct;
                string directAssets = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(directAssets, "Scripts", "Core"))) return directAssets;
                dir = Path.GetDirectoryName(dir);
            }
            Assert.Fail("Não foi possível localizar Game/Assets.");
            return "";
        }
    }
}
