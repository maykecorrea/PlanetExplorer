using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes Core (Zero UnityEngine) para o contrato oficial do Ato I do Cosmos ("Proteger a Nave-Mãe"):
    /// meta de 10 abates pessoais do jogador, vida/escudo reais da Nave-Mãe, esquadrão hostil variado (4 classes),
    /// priorização de ataque à Nave-Mãe mesmo com escolta aliada viva, impacto na carcaça externa e proteção na introdução.
    /// </summary>
    public sealed class CosmicAct1MothershipDefenseCoreTests
    {
        [Test]
        public void Act1_IsConfiguredForMothershipDefense_With10KillsAndMultipleShipTypes()
        {
            var act1 = CosmicStoryCampaignCatalog.GetAct(CosmicStoryCampaignCatalog.Act1Id);
            Assert.IsNotNull(act1);
            Assert.IsTrue(act1.ProtectMothershipObjective, "Ato I deve ativar objetivo de defesa da Nave-Mãe.");
            Assert.AreEqual(10, act1.RequiredPlayerKills, "Ato I deve exigir 10 abates pessoais do jogador.");
            Assert.Greater(act1.MothershipMaxHp, 1000f, "Nave-Mãe deve ter casco/vida real durante a defesa.");
            Assert.Greater(act1.MothershipMaxShield, 500f, "Nave-Mãe deve ter escudo real durante a defesa.");
            Assert.AreEqual(10, CosmicStoryCampaignCatalog.GetTotalHostileShipsInAct(act1), "Onda inicial do Ato I deve somar 10 naves hostis.");
            Assert.IsNotNull(act1.Waves);
            Assert.GreaterOrEqual(act1.Waves.Count, 1);

            var hostileTypes = new HashSet<string>();
            foreach (var entry in act1.Waves[0].HostileShips)
            {
                Assert.IsNotNull(PlayableShipCatalog.TryGetExact(entry.ShipCatalogId), $"Nave hostil inexistente no catálogo: {entry.ShipCatalogId}");
                Assert.Greater(entry.Count, 0);
                hostileTypes.Add(entry.ShipCatalogId);
            }
            Assert.GreaterOrEqual(hostileTypes.Count, 4, "Ato I deve conter pelo menos 4 tipos diferentes de naves inimigas atacando a Nave-Mãe.");

            var alliedTypes = new HashSet<string>();
            foreach (var entry in act1.InitialAlliedTeam)
            {
                Assert.IsNotNull(PlayableShipCatalog.TryGetExact(entry.ShipCatalogId), $"Nave aliada inexistente no catálogo: {entry.ShipCatalogId}");
                alliedTypes.Add(entry.ShipCatalogId);
            }
            Assert.GreaterOrEqual(alliedTypes.Count, 2, "Ato I deve conter escolta aliada variada.");
        }

        [Test]
        public void Acts2To6_KeepNonMothershipDefenseFlag()
        {
            var acts = CosmicStoryCampaignCatalog.GetAllActs();
            Assert.AreEqual(6, acts.Count);
            for (int i = 1; i < acts.Count; i++)
            {
                Assert.IsFalse(acts[i].ProtectMothershipObjective, $"Ato {acts[i].ActNumber} não deve herdar o objetivo exclusivo do Ato I.");
            }
        }

        [Test]
        public void FleetSim_HostilesPrioritizeMothershipHullSurface_EvenWithAlliesAlive()
        {
            var engine = new SpaceFleetSimulationEngine(32, 64)
            {
                HostilesPrioritizeMothership = true,
                MothershipHullRadiusMeters = 175f,
                PreventHostileKillsDuringIntro = true,
                PauseCombatForIntro = false
            };

            var ms = CosmicVec3.Zero;
            // Aliado muito perto dos inimigos (no modelo antigo desviava 100% do fogo!)
            engine.RegisterCustomAgent(SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.Interceptor, new CosmicVec3(350f, 0f, 10f), CosmicVec3.Forward, 1f, 3f, 1f, 1f);
            // Mix de 3 classes hostis já apontadas para a Nave-Mãe com cooldown baixo
            int f1 = engine.RegisterCustomAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Interceptor, new CosmicVec3(360f, 0f, 0f), new CosmicVec3(-1f, 0f, 0f), 1f, 1f, 1f, 1f);
            int fr = engine.RegisterCustomAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Frigate, new CosmicVec3(410f, 15f, 0f), new CosmicVec3(-1f, 0f, 0f), 1f, 1f, 1f, 1f);
            int cr = engine.RegisterCustomAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.SiegeCruiser, new CosmicVec3(470f, -15f, 0f), new CosmicVec3(-1f, 0f, 0f), 1f, 1f, 1f, 1f);

            engine.SetAgentForward(f1, new CosmicVec3(-1f, 0f, 0f), 0.01f);
            engine.SetAgentForward(fr, new CosmicVec3(-1f, 0f, 0f), 0.01f);
            engine.SetAgentForward(cr, new CosmicVec3(-1f, 0f, 0f), 0.01f);

            int shotsAtMothership = 0;
            float minSurfaceHitDist = float.MaxValue;
            float minAgentDist = float.MaxValue;

            for (int tick = 0; tick < 120; tick++)
            {
                int shots = engine.Step(0.05f, ms, new CosmicVec3(0f, -5000f, 0f), 0f, false, CosmicVec3.Zero);
                for (int s = 0; s < shots; s++)
                {
                    var ev = engine.GetShotEvent(s);
                    if (ev.Faction == SpaceFleetFaction.HostileArchon && ev.VictimAgentIndex == SpaceFleetSimulationEngine.VictimPlayerMothershipCode)
                    {
                        shotsAtMothership++;
                        float d = ev.EndPoint.Magnitude;
                        if (d < minSurfaceHitDist) minSurfaceHitDist = d;
                    }
                }
                for (int i = 0; i < engine.AgentCount; i++)
                {
                    float d = engine.CurrentAgents[i].Position.Magnitude;
                    if (d < minAgentDist) minAgentDist = d;
                }
            }

            Assert.Greater(shotsAtMothership, 0, "Hostis devem atacar a Nave-Mãe imediatamente mesmo com escolta aliada viva.");
            Assert.Greater(minSurfaceHitDist, 80f, "Tiros devem atingir a carcaça externa da Nave-Mãe (~119m), não o centro vazio.");
            Assert.Greater(minAgentDist, 140f, "Naves não devem atravessar o casco da Nave-Mãe.");
            Assert.AreEqual(3, engine.AliveHostileCount, "PreventHostileKillsDuringIntro deve manter os hostis vivos na introdução.");
            Assert.AreEqual(1, engine.AliveAlliedCount, "PreventHostileKillsDuringIntro deve manter aliados vivos na introdução.");
        }

        [Test]
        public void FleetSim_AllowKillsAfterIntroEnds()
        {
            var engine = new SpaceFleetSimulationEngine(8, 32)
            {
                PreventHostileKillsDuringIntro = true
            };
            int target = engine.RegisterCustomAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.Interceptor, new CosmicVec3(120f, 0f, 0f), new CosmicVec3(-1f, 0f, 0f), 0.25f, 1f, 1f, 1f);
            int ally = engine.RegisterCustomAgent(SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.SiegeCruiser, CosmicVec3.Zero, new CosmicVec3(1f, 0f, 0f), 1f, 50f, 1f, 2f);
            engine.SetAgentForward(ally, new CosmicVec3(1f, 0f, 0f), 0.0f);

            engine.Step(0.05f, CosmicVec3.Zero, new CosmicVec3(0f, -5000f, 0f), 0f, false, CosmicVec3.Zero);
            Assert.AreEqual(1, engine.CurrentAgents[target].Alive, "Durante intro, alvo não deve morrer por fogo aliado.");

            engine.PreventHostileKillsDuringIntro = false;
            engine.SetAgentForward(ally, new CosmicVec3(1f, 0f, 0f), 0.0f);
            engine.Step(0.05f, CosmicVec3.Zero, new CosmicVec3(0f, -5000f, 0f), 0f, false, CosmicVec3.Zero);
            Assert.AreEqual(0, engine.CurrentAgents[target].Alive, "Após liberar intro, dano letal deve abater normalmente.");
        }
    }
}
