using System;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class WarpMaterializationAndUnconsolidatedXpTests
    {
        [Test]
        public void Warp_PassesStraightThroughPlanetWithoutBlockingOrRepulsorImpact()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            var planet = world.GetBody("planet_terra_verde");
            Assert.IsNotNull(planet);

            // Posiciona a nave em frente ao planeta apontando direto para o centro dele
            CosmicVec3 startDir = new CosmicVec3(1f, 0f, 0f);
            float startOffset = planet.SurfaceRadius + 420f;
            world.Ship.Position = planet.Position - startDir * startOffset;
            world.Ship.Velocity = CosmicVec3.Zero;
            world.Ship.Orientation = CosmicQuat.LookRotation(startDir, new CosmicVec3(0f, 1f, 0f));
            world.RefillWarpFuel();

            int impacts = 0;
            int fatalEvents = 0;
            world.OnCollisionImpact += _ => impacts++;
            world.OnWarpMaterializedInsidePlanet += _ => fatalEvents++;

            Assert.IsTrue(world.TryEngageDirectionalWarp(startDir, out string msg), msg);
            Assert.IsTrue(world.Ship.WarpActive);

            bool passedInsidePlanet = false;
            bool emergedOnOtherSide = false;
            for (int step = 0; step < 300; step++)
            {
                world.Step(new SpaceFlightControlInput { ThrottleForward = 1f }, 0.02f);
                if (!world.Ship.WarpActive) break;

                float distToCenter = CosmicVec3.Distance(world.Ship.Position, planet.Position);
                if (distToCenter < planet.SurfaceRadius * 0.85f)
                    passedInsidePlanet = true;

                float proj = CosmicQuat.Dot(world.Ship.Position - planet.Position, startDir);
                if (passedInsidePlanet && proj > planet.SurfaceRadius + 250f)
                {
                    emergedOnOtherSide = true;
                    break;
                }
            }

            Assert.IsTrue(passedInsidePlanet, "Em Dobra, a nave deve passar por dentro do planeta sem bloqueio.");
            Assert.IsTrue(emergedOnOtherSide, "Em Dobra, a nave deve emergir do outro lado do planeta sem ser parada.");
            Assert.AreEqual(0, impacts, "Durante a Dobra não deve haver colisão/repulsão planetária.");
            Assert.AreEqual(0, fatalEvents, "Atravessar o planeta em Dobra sem sair lá dentro NÃO mata a nave.");

            // Sair da Dobra no espaço aberto depois de atravessar o planeta é totalmente seguro
            world.DisengageWarp();
            Assert.AreEqual(0, fatalEvents, "Rematerializar no espaço aberto após atravessar o planeta é seguro.");
        }

        [Test]
        public void DisengageWarp_InsidePlanet_TriggersInstantFatalMaterializationEvent()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            var planet = world.GetBody("planet_terra_verde");
            Assert.IsNotNull(planet);

            world.Ship.Position = planet.Position + new CosmicVec3(planet.SurfaceRadius * 0.25f, 0f, 0f);
            world.RefillWarpFuel();
            Assert.IsTrue(world.TryEngageDirectionalWarp(new CosmicVec3(1f, 0f, 0f), out _));

            CelestialBodyPhysicsState fatalBody = null;
            world.OnWarpMaterializedInsidePlanet += b => fatalBody = b;

            world.DisengageWarp();

            Assert.IsNotNull(fatalBody, "Rematerializar dentro do planeta ao sair da Dobra deve disparar morte instantânea.");
            Assert.AreEqual(planet.BodyId, fatalBody.BodyId);

            var combat = new MothershipCombatState();
            var stats = MothershipLoadoutSystem.ComputeStats(null);
            combat.SyncCaps(stats, refillAll: true);
            Assert.IsTrue(combat.ForceInstantFatalHullBreach(), "ForceInstantFatalHullBreach deve zerar casco/escudo instantaneamente.");
            Assert.AreEqual(0f, combat.CurrentHullHp);
            Assert.AreEqual(0f, combat.CurrentShieldHp);
            Assert.IsTrue(combat.IsHullBreached);
        }

        [Test]
        public void DisengageWarp_ViaFuelDepletionInsidePlanet_TriggersInstantDeathWithoutSpuriousRepulsorImpact()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            var planet = world.GetBody("planet_terra_verde");
            Assert.IsNotNull(planet);

            world.Ship.Position = planet.Position;
            world.Ship.WarpFuel = 6f;
            Assert.IsTrue(world.TryEngageDirectionalWarp(new CosmicVec3(0f, 0f, 1f), out _));
            world.Ship.WarpFuel = 0.05f; // esgota no próximo passo dentro do planeta

            CelestialBodyPhysicsState fatalBody = null;
            int repulsorImpacts = 0;
            world.OnWarpMaterializedInsidePlanet += b => fatalBody = b;
            world.OnCollisionImpact += _ => repulsorImpacts++;

            world.Step(default, 0.02f);

            Assert.IsNotNull(fatalBody, "Ficar sem combustível e rematerializar dentro de um planeta também deve matar instantaneamente.");
            Assert.AreEqual(planet.BodyId, fatalBody.BodyId);
            Assert.AreEqual(0, repulsorImpacts, "Não deve disparar impacto de repulsor no substep da morte por materialização.");
        }

        [Test]
        public void PlanetaryMothership_RoamsInOrbitalHubs_WithoutBreaking27BodiesCount()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);

            Assert.AreEqual(27, world.Bodies.Count, "Contagem canônica de 27 corpos (Sol + 26 planetas) permanece intacta.");
            var mothershipHub = world.GetBody(SpaceFlightPhysicsWorld.PlanetaryMothershipHubId);
            Assert.IsNotNull(mothershipHub, "Nave-Mãe Planetária (Base Central) deve existir em OrbitalHubs.");
            Assert.GreaterOrEqual(mothershipHub.SurfaceRadius, 160f, "Nave-Mãe Planetária em órbita deve ser colossal.");
            Assert.GreaterOrEqual(mothershipHub.DockingOrbitRadius, 280f, "Órbita de acoplagem deve acompanhar o raio colossal da Nave-Mãe Planetária.");
            Assert.Greater(mothershipHub.Velocity.Magnitude, 5f, "Nave-Mãe Planetária deve vagar/cruzar ativamente pelo espaço.");
            Assert.Less(mothershipHub.Velocity.Magnitude, 12f, "Nave-Mãe Planetária deve cruzeirar suavemente e levemente lenta em órbita.");

            CosmicVec3 pos0 = mothershipHub.Position;
            for (int i = 0; i < 60; i++)
                world.Step(default, 0.02f);
            CosmicVec3 pos1 = mothershipHub.Position;

            Assert.Greater(CosmicVec3.Distance(pos0, pos1), 5f, "A posição da Nave-Mãe Planetária deve avançar continuamente pelo espaço.");
        }

        [Test]
        public void SessionUnconsolidatedXp_DeathForfeitsPendingXp_ReturnToPlanetaryMothershipConsolidatesAndSaves()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "pd_xp_consolidate_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                var session = new GameSession();
                var leader = session.PlayerSquad[0];
                SessionUnconsolidatedXpRules.EnsureBaselineInitialized(session.PlayerSquad);

                int startLv = leader.Level;
                int startXp = leader.Experience;
                int startUnspent = leader.UnspentAttributePoints;

                // 1. Ganha XP na sessão (inclusive subindo de nível) -> fica NÃO consolidado (em risco!)
                int xpToNext = ExperienceSystem.XpForNextLevel(startLv);
                ExperienceSystem.AwardExperience(leader, xpToNext + 35, 0, null);

                Assert.Greater(leader.Level, startLv);
                var segBeforeDeath = SessionUnconsolidatedXpRules.ComputeBarSegments(leader);
                Assert.IsTrue(segBeforeDeath.HasUnconsolidatedXp);
                Assert.IsTrue(segBeforeDeath.HasUnconsolidatedLevelUp);
                Assert.AreEqual(0f, segBeforeDeath.ConsolidatedFill01, 0.001f, "Após subir de nível sem salvar, toda a barra atual fica escurecida (pendente).");
                Assert.Greater(segBeforeDeath.TotalFill01, 0f);
                Assert.AreEqual((long)(xpToNext + 35), segBeforeDeath.UnconsolidatedXp);

                // 2. Morte antes de retornar à Nave-Mãe Planetária -> PERDE TODO O XP DA SESSÃO!
                bool lost = session.ForfeitSessionUnconsolidatedXpOnDeath(out long xpLost, out int levelsLost);
                Assert.IsTrue(lost);
                Assert.AreEqual((long)(xpToNext + 35), xpLost);
                Assert.AreEqual(1, levelsLost);
                Assert.AreEqual(startLv, leader.Level);
                Assert.AreEqual(startXp, leader.Experience);
                Assert.AreEqual(startUnspent, leader.UnspentAttributePoints);
                Assert.AreEqual(0L, SessionUnconsolidatedXpRules.GetUnconsolidatedXp(leader));

                // 3. Ganha XP dentro do mesmo nível -> faixa consolidada < faixa total (trecho escuro proporcional)
                ExperienceSystem.AwardExperience(leader, 20, 0, null);
                var midSeg = SessionUnconsolidatedXpRules.ComputeBarSegments(leader);
                Assert.IsTrue(midSeg.HasUnconsolidatedXp);
                Assert.IsFalse(midSeg.HasUnconsolidatedLevelUp);
                Assert.Less(midSeg.ConsolidatedFill01, midSeg.TotalFill01);
                Assert.AreEqual(20L, midSeg.UnconsolidatedXp);

                // 4. Retorna à Nave-Mãe Planetária -> CONSOLIDA XP E SALVA COMO CHECKPOINT!
                var saveRes = session.ConsolidateSessionXpAndSaveCheckpoint(
                    "Nave-Mãe Planetária · Base Central",
                    out long bankedXp,
                    out _,
                    customDirectory: tempDir);
                Assert.IsTrue(saveRes.Ok, saveRes.Message);
                Assert.AreEqual(20L, bankedXp);

                var afterBankSeg = SessionUnconsolidatedXpRules.ComputeBarSegments(leader);
                Assert.IsFalse(afterBankSeg.HasUnconsolidatedXp, "Após retornar à Nave-Mãe Planetária, todo o XP deve ficar consolidado.");
                Assert.AreEqual(afterBankSeg.TotalFill01, afterBankSeg.ConsolidatedFill01, 0.0001f);

                // 5. Morre DEPOIS de consolidar -> XP consolidado NÃO é perdido!
                ExperienceSystem.AwardExperience(leader, 15, 0, null);
                bool lostSecond = session.ForfeitSessionUnconsolidatedXpOnDeath(out long xpLost2, out _);
                Assert.IsTrue(lostSecond);
                Assert.AreEqual(15L, xpLost2, "Apenas os +15 XP pós-retorno devem ser perdidos; os +20 XP salvos na Nave-Mãe permanecem!");
                Assert.AreEqual(startXp + 20, leader.Experience);
            }
            finally
            {
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
