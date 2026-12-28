using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes EditMode pure-Core (zero UnityEngine, zero Backend) para:
    /// - Envelope de colisao solida nao-letal da Nave-Mae Planetaria em SpaceFlightPhysicsWorld;
    /// - Clamp radial da Nave-Mae real e temporizador de assistencia do jogador em SpaceFleetSimulationEngine;
    /// - Catalogo de dialogos e rotulos de UI do Capitao Alden Vance nos 7 idiomas (Zero-Emoji);
    /// - Preservacao integral dos campos de CosmicMissionCompletionEvent.
    /// </summary>
    public sealed class MothershipCollisionAndMissionEventTests
    {
        private static readonly string[] AllSevenLanguages = { "BR", "PT", "EN", "FR", "AL", "CH", "AR" };

        private static readonly string[] AllFifteenUiLabelKeys =
        {
            "mission_complete",
            "mission_failed",
            "btn_continue",
            "btn_finish",
            "btn_board_mothership",
            "btn_next_act",
            "rewards_header",
            "unlocked_ships",
            "kills_label",
            "integrity_label",
            "duration_label",
            "hint_enter",
            "radio_badge",
            "next_objective",
            "replay_note"
        };

        // Espelha exatamente NoBrokenUnicodeIconsInUiTests.IsForbiddenIconCodePoint.
        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        private static void AssertZeroForbiddenIcons(string value, string context)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"Texto vazio ou em branco em {context}.");
            for (int k = 0; k < value.Length; k++)
            {
                int cp = char.IsHighSurrogate(value, k) && k + 1 < value.Length && char.IsLowSurrogate(value, k + 1)
                    ? char.ConvertToUtf32(value, k++)
                    : value[k];
                Assert.IsFalse(
                    IsForbiddenIconCodePoint(cp),
                    $"Glifo-icone ou emoji proibido U+{cp:X4} encontrado em {context}: \"{value}\"");
            }
        }

        [Test]
        public void PlanetaryMothershipCollisionRadius_MatchesSafeDockingAndHullEnvelope()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            var mothershipHub = world.GetBody(SpaceFlightPhysicsWorld.PlanetaryMothershipHubId);
            Assert.IsNotNull(mothershipHub, "Nave-Mae Planetaria deve existir em OrbitalHubs.");

            float r = SpaceFlightPhysicsWorld.PlanetaryMothershipCollisionRadius;
            Assert.AreEqual(187.0f, r, 0.0001f);
            Assert.Greater(r, 180.0f, "Raio de colisao deve superar o SurfaceRadius de 180m.");
            Assert.Greater(r, mothershipHub.SurfaceRadius, "Raio de colisao deve superar SurfaceRadius real do hub.");
            Assert.Less(r, 245.2f, "Raio de colisao deve preservar folga ate o ponto de atracagem de vitoria do Ato I (245.2m).");
            Assert.Less(r, 310.0f, "Raio de colisao deve ficar abaixo do DockingOrbitRadius de 310m.");
            Assert.Less(r, mothershipHub.DockingOrbitRadius, "Raio de colisao deve ficar abaixo do DockingOrbitRadius real do hub.");
        }

        [Test]
        public void PhysicsEngine_PlayerShipCannotFlyThroughMothership_AndStaysNonLethal()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            var hub = world.GetBody(SpaceFlightPhysicsWorld.PlanetaryMothershipHubId);
            Assert.IsNotNull(hub);

            CosmicVec3 inwardDir = new CosmicVec3(-1f, 0f, 0f);
            world.Ship.Position = hub.Position + new CosmicVec3(230f, 0f, 0f);
            world.Ship.Velocity = inwardDir * 160f;
            world.Ship.Orientation = CosmicQuat.LookRotation(inwardDir, new CosmicVec3(0f, 1f, 0f));

            int impactCount = 0;
            float maxImpact = 0f;
            int fatalEvents = 0;
            world.OnCollisionImpact += imp =>
            {
                impactCount++;
                if (imp > maxImpact) maxImpact = imp;
            };
            world.OnWarpMaterializedInsidePlanet += _ => fatalEvents++;

            float minDistance = float.MaxValue;
            for (int step = 0; step < 120; step++)
            {
                world.Step(new SpaceFlightControlInput { ThrottleForward = 1f }, 0.02f);
                float dist = CosmicVec3.Distance(world.Ship.Position, hub.Position);
                if (dist < minDistance) minDistance = dist;
                Assert.GreaterOrEqual(
                    dist,
                    SpaceFlightPhysicsWorld.PlanetaryMothershipCollisionRadius - 0.5f,
                    $"Passo {step}: nave atravessou o casco da Nave-Mae (dist={dist:F2}m).");
            }

            Assert.Greater(impactCount, 0, "Colisao sub-warp contra a Nave-Mae deve disparar OnCollisionImpact.");
            Assert.Greater(maxImpact, 0.01f, "Impulso de colisao deve ser positivo.");
            Assert.AreEqual(0, fatalEvents, "Colisao sub-warp na Nave-Mae deve ser nao-letal.");

            // Verifica saida de dobra dentro da Nave-Mae: empurra para fora sem morte fatal.
            world.Ship.Position = hub.Position + new CosmicVec3(25f, 0f, 0f);
            world.Ship.Velocity = CosmicVec3.Zero;
            world.RefillWarpFuel();
            Assert.IsTrue(world.TryEngageDirectionalWarp(new CosmicVec3(1f, 0f, 0f), out string warpMsg), warpMsg);
            world.DisengageWarp();

            Assert.AreEqual(0, fatalEvents, "Sair da dobra dentro da Nave-Mae NAO deve matar o jogador.");
            Assert.IsFalse(world.Ship.WarpActive, "Dobra deve estar encerrada apos DisengageWarp.");
            float postWarpDist = CosmicVec3.Distance(world.Ship.Position, hub.Position);
            Assert.GreaterOrEqual(
                postWarpDist,
                SpaceFlightPhysicsWorld.PlanetaryMothershipCollisionRadius - 0.05f,
                $"Saida de dobra dentro da Nave-Mae deve empurrar a nave para fora do casco (dist={postWarpDist:F2}m).");

            // Tambem cobre saida de dobra exatamente no centro do hub (dist == 0).
            world.Ship.Position = hub.Position;
            world.RefillWarpFuel();
            Assert.IsTrue(world.TryEngageDirectionalWarp(new CosmicVec3(0f, 0f, 1f), out string warpCenterMsg), warpCenterMsg);
            world.DisengageWarp();

            Assert.AreEqual(0, fatalEvents, "Sair da dobra no centro da Nave-Mae NAO deve matar o jogador.");
            Assert.GreaterOrEqual(
                CosmicVec3.Distance(world.Ship.Position, hub.Position),
                SpaceFlightPhysicsWorld.PlanetaryMothershipCollisionRadius - 0.05f,
                "Saida de dobra no centro deve empurrar a nave para fora do casco.");
        }

        [Test]
        public void FleetSimulation_RealMothershipObstacle_HardClampsAgentsOutsideHull()
        {
            var engine = new SpaceFleetSimulationEngine(16, 32)
            {
                PauseCombatForIntro = true
            };

            const float hullRadius = 187f;
            engine.SetPlanetaryMothershipObstacle(new CosmicVec3(0f, 0f, 0f), -50f);
            Assert.AreEqual(0f, engine.RealMothershipCollisionRadius, 0.0001f, "Raio negativo deve ser limitado a 0.");

            engine.SetPlanetaryMothershipObstacle(new CosmicVec3(0f, 0f, 0f), hullRadius);
            Assert.AreEqual(hullRadius, engine.RealMothershipCollisionRadius, 0.0001f);

            int ally1 = engine.RegisterCustomAgent(
                SpaceFleetFaction.AlliedAnu,
                SpaceFleetShipClass.Interceptor,
                new CosmicVec3(205f, 0f, 0f),
                new CosmicVec3(-1f, 0f, 0f),
                1f, 1f, 1f, 1f);
            int ally2 = engine.RegisterCustomAgent(
                SpaceFleetFaction.AlliedAnu,
                SpaceFleetShipClass.Frigate,
                new CosmicVec3(0f, 0f, -205f),
                new CosmicVec3(0f, 0f, 1f),
                1f, 1f, 1f, 1f);
            int hostile1 = engine.RegisterCustomAgent(
                SpaceFleetFaction.HostileArchon,
                SpaceFleetShipClass.Interceptor,
                new CosmicVec3(-205f, 0f, 0f),
                new CosmicVec3(1f, 0f, 0f),
                1f, 1f, 1f, 1f);
            int hostile2 = engine.RegisterCustomAgent(
                SpaceFleetFaction.HostileArchon,
                SpaceFleetShipClass.SiegeCruiser,
                new CosmicVec3(60f, 0f, 0f),
                new CosmicVec3(-1f, 0f, 0f),
                1f, 1f, 1f, 1f);

            Assert.GreaterOrEqual(ally1, 0);
            Assert.GreaterOrEqual(ally2, 0);
            Assert.GreaterOrEqual(hostile1, 0);
            Assert.GreaterOrEqual(hostile2, 0);

            for (int tick = 0; tick < 120; tick++)
            {
                engine.Step(
                    0.05f,
                    new CosmicVec3(2000f, 0f, 0f),
                    new CosmicVec3(0f, -5000f, 0f),
                    0f,
                    false,
                    CosmicVec3.Zero);

                int aliveChecked = 0;
                for (int i = 0; i < engine.AgentCount; i++)
                {
                    var agent = engine.CurrentAgents[i];
                    if (agent.Alive == 0) continue;
                    aliveChecked++;
                    float dist = agent.Position.Magnitude;
                    Assert.GreaterOrEqual(
                        dist,
                        hullRadius,
                        $"Tick {tick}, agente {i} ({agent.Faction}) invadiu o casco da Nave-Mae (dist={dist:F2}m).");
                }
                Assert.AreEqual(4, aliveChecked, "Todos os 4 agentes de teste devem permanecer vivos para validacao completa.");
            }

            engine.Clear();
            Assert.AreEqual(0f, engine.RealMothershipCollisionRadius, 0.0001f, "Clear() deve zerar RealMothershipCollisionRadius.");
        }

        [Test]
        public void FleetSimulation_PlayerTagTimer_TracksRecentAssistAndExpires()
        {
            var engine = new SpaceFleetSimulationEngine(8, 16)
            {
                PauseCombatForIntro = true
            };

            Assert.IsFalse(engine.WasRecentlyTaggedByPlayer(-1), "Indice negativo deve retornar false.");
            Assert.IsFalse(engine.WasRecentlyTaggedByPlayer(99), "Indice fora dos limites deve retornar false.");

            int idx = engine.RegisterCustomAgent(
                SpaceFleetFaction.HostileArchon,
                SpaceFleetShipClass.Interceptor,
                new CosmicVec3(400f, 0f, 0f),
                new CosmicVec3(-1f, 0f, 0f),
                1f, 1f, 1f, 1f);

            Assert.IsFalse(engine.WasRecentlyTaggedByPlayer(idx), "Agente recem-criado nao deve comecar marcado pelo jogador.");

            engine.TagAgentByPlayer(idx, 12f);
            Assert.IsTrue(engine.WasRecentlyTaggedByPlayer(idx), "TagAgentByPlayer(idx, 12f) deve ativar assistencia.");

            // Marcar novamente com duracao menor nao deve encurtar a janela ativa.
            engine.TagAgentByPlayer(idx, 3f);

            for (int tick = 0; tick < 230; tick++)
                engine.Step(0.05f, CosmicVec3.Zero, new CosmicVec3(0f, -5000f, 0f), 0f, false, CosmicVec3.Zero);

            Assert.IsTrue(
                engine.WasRecentlyTaggedByPlayer(idx),
                "Apos 11.5s a tag de 12s ainda deve estar ativa (e nao ter sido encurtada para 3s).");

            for (int tick = 0; tick < 20; tick++)
                engine.Step(0.05f, CosmicVec3.Zero, new CosmicVec3(0f, -5000f, 0f), 0f, false, CosmicVec3.Zero);

            Assert.IsFalse(
                engine.WasRecentlyTaggedByPlayer(idx),
                "Apos passar de 12s (12.5s acumulados) a tag de assistencia deve expirar.");
        }

        [Test]
        public void CaptainAldenVanceCatalog_DialogueAndUiLabels_All7Languages_ZeroBrokenIcons()
        {
            Assert.AreEqual(CaptainAldenVanceCatalog.PortraitIdleResource, CaptainAldenVanceCatalog.ResolvePortraitResource(CaptainExpressionKind.Idle));
            Assert.AreEqual(CaptainAldenVanceCatalog.PortraitAlertResource, CaptainAldenVanceCatalog.ResolvePortraitResource(CaptainExpressionKind.Alert));
            Assert.AreEqual(CaptainAldenVanceCatalog.PortraitProudResource, CaptainAldenVanceCatalog.ResolvePortraitResource(CaptainExpressionKind.Proud));
            Assert.IsFalse(string.IsNullOrWhiteSpace(CaptainAldenVanceCatalog.PortraitBustResource));

            string[] positiveSpeakers =
            {
                "PONTE DA NAVE-MÃE ANU",
                "PONTE DA NAVE-MAE",
                "PONTE ANU",
                "PONTE DE EMERGÊNCIA",
                "PONTE DE EMERGENCIA",
                "Capitão Alden Vance",
                "Captain Alden Vance",
                "MOTHERSHIP BRIDGE",
                "ANU BRIDGE",
                "EMERGENCY BRIDGE"
            };
            foreach (string speaker in positiveSpeakers)
                Assert.IsTrue(CaptainAldenVanceCatalog.IsMothershipBridgeSpeaker(speaker), $"Deveria reconhecer locutor da ponte: {speaker}");

            string[] negativeSpeakers =
            {
                null,
                "",
                "   ",
                "ANGELICA SOLIS · COMANDO",
                "ALMIRANTE KAEL · FROTA ANU",
                "DARIAN LOCKE",
                "Valerius Korr",
                "SYRON"
            };
            foreach (string speaker in negativeSpeakers)
                Assert.IsFalse(CaptainAldenVanceCatalog.IsMothershipBridgeSpeaker(speaker), $"Nao deveria tratar como ponte da Nave-Mae: {speaker}");

            var displayNames = new HashSet<string>();
            var roleSubtitles = new HashSet<string>();
            var act1TextsByLine = new[] { new HashSet<string>(), new HashSet<string>(), new HashSet<string>() };
            var act5TextsByLine = new[] { new HashSet<string>(), new HashSet<string>(), new HashSet<string>() };
            var defeatTextsByLine = new[] { new HashSet<string>(), new HashSet<string>(), new HashSet<string>() };

            foreach (string lang in AllSevenLanguages)
            {
                string displayName = CaptainAldenVanceCatalog.ResolveDisplayName(lang);
                string roleSubtitle = CaptainAldenVanceCatalog.ResolveRoleSubtitle(lang);
                AssertZeroForbiddenIcons(displayName, $"ResolveDisplayName({lang})");
                AssertZeroForbiddenIcons(roleSubtitle, $"ResolveRoleSubtitle({lang})");
                displayNames.Add(displayName);
                roleSubtitles.Add(roleSubtitle);

                var act1Victory = CaptainAldenVanceCatalog.BuildMissionCompleteDialogue(
                    actNumber: 1, isVictory: true, playerKills: 10, requiredKills: 10,
                    enemiesDestroyed: 10, objectiveIntegrity01: 0.92f, unlockedMotherShip: true, langCode: lang);
                Assert.AreEqual(3, act1Victory.Length, $"Ato I vitoria deve ter 3 falas ({lang}).");
                Assert.AreEqual(CaptainExpressionKind.Alert, act1Victory[0].Expression);
                Assert.AreEqual(CaptainExpressionKind.Idle, act1Victory[1].Expression);
                Assert.AreEqual(CaptainExpressionKind.Proud, act1Victory[2].Expression);
                for (int i = 0; i < 3; i++)
                {
                    Assert.AreEqual(displayName, act1Victory[i].SpeakerName);
                    AssertZeroForbiddenIcons(act1Victory[i].Text, $"Act1Victory[{i}]({lang})");
                    act1TextsByLine[i].Add(act1Victory[i].Text);
                }

                var act5Victory = CaptainAldenVanceCatalog.BuildMissionCompleteDialogue(
                    actNumber: 5, isVictory: true, playerKills: 0, requiredKills: 0,
                    enemiesDestroyed: 14, objectiveIntegrity01: 0.85f, unlockedMotherShip: false, langCode: lang);
                Assert.AreEqual(3, act5Victory.Length, $"Ato V vitoria deve ter 3 falas ({lang}).");
                Assert.AreEqual(CaptainExpressionKind.Alert, act5Victory[0].Expression);
                Assert.AreEqual(CaptainExpressionKind.Idle, act5Victory[1].Expression);
                Assert.AreEqual(CaptainExpressionKind.Proud, act5Victory[2].Expression);
                for (int i = 0; i < 3; i++)
                {
                    Assert.AreEqual(displayName, act5Victory[i].SpeakerName);
                    AssertZeroForbiddenIcons(act5Victory[i].Text, $"Act5Victory[{i}]({lang})");
                    act5TextsByLine[i].Add(act5Victory[i].Text);
                }

                var defeat = CaptainAldenVanceCatalog.BuildMissionCompleteDialogue(
                    actNumber: 1, isVictory: false, playerKills: 4, requiredKills: 10,
                    enemiesDestroyed: 6, objectiveIntegrity01: 0.0f, unlockedMotherShip: false, langCode: lang);
                Assert.AreEqual(3, defeat.Length, $"Derrota deve ter 3 falas ({lang}).");
                Assert.AreEqual(CaptainExpressionKind.Alert, defeat[0].Expression);
                Assert.AreEqual(CaptainExpressionKind.Alert, defeat[1].Expression);
                Assert.AreEqual(CaptainExpressionKind.Idle, defeat[2].Expression);
                for (int i = 0; i < 3; i++)
                {
                    Assert.AreEqual(displayName, defeat[i].SpeakerName);
                    AssertZeroForbiddenIcons(defeat[i].Text, $"Defeat[{i}]({lang})");
                    defeatTextsByLine[i].Add(defeat[i].Text);
                }
            }

            Assert.GreaterOrEqual(displayNames.Count, 6, "ResolveDisplayName deve variar entre os idiomas (BR/PT compartilham).");
            Assert.GreaterOrEqual(roleSubtitles.Count, 6, "ResolveRoleSubtitle deve variar entre os idiomas.");
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(7, act1TextsByLine[i].Count, $"Ato I vitoria fala {i} deve ser distinta nos 7 idiomas.");
                Assert.AreEqual(7, act5TextsByLine[i].Count, $"Ato V vitoria fala {i} deve ser distinta nos 7 idiomas.");
                Assert.AreEqual(7, defeatTextsByLine[i].Count, $"Derrota fala {i} deve ser distinta nos 7 idiomas.");
            }

            Assert.AreEqual(15, AllFifteenUiLabelKeys.Length);
            foreach (string key in AllFifteenUiLabelKeys)
            {
                var distinctValues = new HashSet<string>();
                foreach (string lang in AllSevenLanguages)
                {
                    string label = CaptainAldenVanceCatalog.ResolveUiLabel(key, lang);
                    AssertZeroForbiddenIcons(label, $"ResolveUiLabel({key}, {lang})");
                    Assert.AreNotEqual(key, label, $"Chave de UI sem traducao explicita: {key} ({lang}).");
                    distinctValues.Add(label);
                }
                Assert.GreaterOrEqual(distinctValues.Count, 6, $"Rotulo '{key}' deve estar traduzido de forma distinta entre os idiomas.");
            }
        }

        [Test]
        public void CosmicMissionCompletionEvent_PreservesRealFields()
        {
            var fresh = new CosmicMissionCompletionEvent();
            Assert.IsNotNull(fresh.UnlockedShipIds);
            Assert.AreEqual(0, fresh.UnlockedShipIds.Length);
            Assert.IsNotNull(fresh.CaptainDialogue);
            Assert.AreEqual(0, fresh.CaptainDialogue.Length);

            var dialogue = CaptainAldenVanceCatalog.BuildMissionCompleteDialogue(
                actNumber: 1,
                isVictory: true,
                playerKills: 10,
                requiredKills: 10,
                enemiesDestroyed: 10,
                objectiveIntegrity01: 0.88f,
                unlockedMotherShip: true,
                langCode: "BR");

            var evt = new CosmicMissionCompletionEvent
            {
                ActId = "cosmic_act_01_orion_ambush",
                ActNumber = 1,
                CodeLabel = "ATO I",
                IsVictory = true,
                FirstTimeClear = true,
                PlayerKills = 10,
                RequiredPlayerKills = 10,
                EnemiesDestroyed = 10,
                ObjectiveIntegrity01 = 0.88f,
                DurationSeconds = 142.5f,
                RewardSovereigns = 2500,
                RewardMetals = 320,
                RewardMinerals = 180,
                RewardOrganic = 90,
                RewardCrystalDust = 45,
                NextDestinationLabel = "Nave-Mae ANU",
                StatusSummary = "Defesa da Nave-Mae concluida.",
                UnlockedShipIds = new[] { SpaceFlightPhysicsWorld.PlanetaryMothershipShipId },
                CaptainDialogue = dialogue
            };

            Assert.AreEqual("cosmic_act_01_orion_ambush", evt.ActId);
            Assert.AreEqual(1, evt.ActNumber);
            Assert.AreEqual("ATO I", evt.CodeLabel);
            Assert.IsTrue(evt.IsVictory);
            Assert.IsTrue(evt.FirstTimeClear);
            Assert.AreEqual(10, evt.PlayerKills);
            Assert.AreEqual(10, evt.RequiredPlayerKills);
            Assert.AreEqual(10, evt.EnemiesDestroyed);
            Assert.AreEqual(0.88f, evt.ObjectiveIntegrity01, 0.0001f);
            Assert.AreEqual(142.5f, evt.DurationSeconds, 0.0001f);
            Assert.AreEqual(2500, evt.RewardSovereigns);
            Assert.AreEqual(320, evt.RewardMetals);
            Assert.AreEqual(180, evt.RewardMinerals);
            Assert.AreEqual(90, evt.RewardOrganic);
            Assert.AreEqual(45, evt.RewardCrystalDust);
            Assert.AreEqual("Nave-Mae ANU", evt.NextDestinationLabel);
            Assert.AreEqual("Defesa da Nave-Mae concluida.", evt.StatusSummary);
            Assert.AreEqual(1, evt.UnlockedShipIds.Length);
            Assert.AreEqual(SpaceFlightPhysicsWorld.PlanetaryMothershipShipId, evt.UnlockedShipIds[0]);
            Assert.AreEqual(3, evt.CaptainDialogue.Length);
            Assert.AreEqual(CaptainAldenVanceCatalog.CaptainDisplayName, evt.CaptainDialogue[0].SpeakerName);
        }
    }
}
