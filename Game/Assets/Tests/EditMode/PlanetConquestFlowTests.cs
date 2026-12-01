using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class PlanetConquestFlowTests
    {
        [Test]
        public void OfficialLine_F1_To_MotherShip_To_ConquerFirstBase_TerraNova_WorksEndToEnd()
        {
            var session = new GameSession(7742);

            // 1. Novo jogo -> Prólogo -> Fase 1 (Khar-Dûn) -> Nave-Mãe
            Assert.IsTrue(session.ConfigureNewGameHero("Kael", isFemale: false).Ok);
            Assert.IsTrue(session.CompletePrologueAndLaunchChapter01().Ok);
            Assert.IsTrue(session.CompleteChapter01AndBoardMotherShip(MotherShipDeckLevel.Level1_Cockpit).Ok);

            Assert.IsTrue(session.IsInsideMotherShip);
            Assert.AreEqual(PlayerJourneyStage.MotherShipHub, session.Journey.CurrentStage);
            Assert.IsFalse(session.IsPlanetaryBaseUnlocked, "Antes de conquistar Terra Nova, a Base Planetária ainda deve estar bloqueada.");
            Assert.IsFalse(session.PlanetConquest.HasFirstBase);

            // 2. Na Ponte da Nave-Mãe: inicia conquista da 1ª Base (Terra Nova)
            var launchRes = session.StartPlanetConquestFromMotherShip(PlanetConquestManager.RecommendedFirstBasePlanetId);
            Assert.IsTrue(launchRes.Ok, launchRes.Message);
            Assert.IsFalse(session.IsInsideMotherShip);
            Assert.AreEqual("planet_terra_verde", session.ActivePlanet.PlanetId);
            Assert.AreEqual(PlanetConquestStage.SurfaceLandingContested, session.ActivePlanetConquestRecord.Stage);
            Assert.AreEqual(2, session.ActivePlanetConquestRecord.RequiredGuardianClears);

            // Não pode pousar a Nave-Mãe antes de purificar os 2 guardiões!
            var prematureLand = session.CompleteMothershipLandingConquest(9, -2);
            Assert.IsFalse(prematureLand.Ok, "Pouso deve ser bloqueado enquanto restarem guardiões na superfície.");

            // 3. Purifica os 2 Guardiões do Território -> libera o Sinalizador de Pouso da Nave-Mãe
            Assert.IsTrue(session.RecordConquestGuardianVictory(1).Ok);
            Assert.AreEqual(PlanetConquestStage.SurfaceLandingContested, session.ActivePlanetConquestRecord.Stage);
            Assert.AreEqual(1, session.ActivePlanetConquestRecord.GuardiansRemaining);

            Assert.IsTrue(session.RecordConquestGuardianVictory(1).Ok);
            Assert.AreEqual(PlanetConquestStage.ReadyForMothershipLanding, session.ActivePlanetConquestRecord.Stage);
            Assert.AreEqual(0, session.ActivePlanetConquestRecord.GuardiansRemaining);

            // 4. Pouso & Metamorfose da Nave-Mãe (Gota d'Água -> QG) funda oficialmente a 1ª Base!
            int goldBefore = session.Inventory.Gold;
            int dustBefore = session.CrystalDust;
            ColonyFoundingReward capturedReward = null;
            session.OnPlanetConquestCompleted += r => capturedReward = r;

            var landRes = session.CompleteMothershipLandingConquest(9, -2);
            Assert.IsTrue(landRes.Ok, landRes.Message);
            Assert.IsNotNull(capturedReward, "Evento OnPlanetConquestCompleted deve disparar com recompensas.");
            Assert.IsTrue(capturedReward.IsFirstBase);
            Assert.AreEqual(1, capturedReward.ConqueredOrder);
            Assert.Greater(session.Inventory.Gold, goldBefore);
            Assert.Greater(session.CrystalDust, dustBefore);

            Assert.AreEqual(PlanetConquestStage.Conquered, session.ActivePlanetConquestRecord.Stage);
            Assert.IsTrue(session.IsPlanetaryBaseUnlocked);
            Assert.AreEqual(PlayerJourneyStage.ConqueredPlanetBase, session.Journey.CurrentStage);
            Assert.AreEqual("planet_terra_verde", session.PlanetConquest.FirstBasePlanetId);

            // 5. Retorno limpo à Nave-Mãe preservando conquista
            var backRes = session.BoardMotherShipFromPlanet(MotherShipDeckLevel.Level1_Cockpit);
            Assert.IsTrue(backRes.Ok, backRes.Message);
            Assert.IsTrue(session.IsInsideMotherShip);
            Assert.IsTrue(session.PlanetConquest.IsPlanetConquered("planet_terra_verde"));
        }

        [Test]
        public void FutureCosmicCombatHook_OrbitalContested_BlocksLandingUntilHookCleared()
        {
            var session = new GameSession(7742);
            session.ConfigureNewGameHero("Aelira", isFemale: true);
            session.PlayerSquad[0].Level = 30; // acima do nível mínimo de Oceania Prime (Lv. 12)

            var rec = session.PlanetConquest.GetOrCreateRecord(session.Galaxy.GetPlanet("planet_oceania"));
            Assert.AreEqual(PlanetConquestStage.OrbitalContested, rec.Stage);

            // Sem o futuro Combate Cósmico vencer a órbita, desembarque normal é bloqueado
            var blocked = session.StartPlanetConquestFromMotherShip("planet_oceania", devOverride: false);
            Assert.IsFalse(blocked.Ok);

            // Hook oficial que o futuro Combate Cósmico chamará ao vencer
            var cleared = session.ClearOrbitalConquestHook("planet_oceania");
            Assert.IsTrue(cleared.Ok, cleared.Message);
            Assert.AreEqual(PlanetConquestStage.SurfaceLandingContested, rec.Stage);

            // Agora desembarque de conquista na superfície funciona normalmente!
            var land = session.StartPlanetConquestFromMotherShip("planet_oceania", devOverride: false);
            Assert.IsTrue(land.Ok, land.Message);
            Assert.AreEqual("planet_oceania", session.ActivePlanet.PlanetId);
        }

        [Test]
        public void ColonyPassiveEconomy_Upgrade_And_SaveLoadRoundtrip_PersistCleanly()
        {
            var session = new GameSession(7742);
            session.ConfigureNewGameHero("Kael", isFemale: false);
            session.StartPlanetConquestFromMotherShip("planet_terra_verde");
            session.RecordConquestGuardianVictory(2);
            Assert.IsTrue(session.CompleteMothershipLandingConquest(7, -3).Ok);

            // Simula 2 ciclos completos de produção passiva (120s)
            int cycles = session.PlanetConquest.TickColonyProduction(PlanetConquestManager.ProductionCycleSeconds * 2f, session.Galaxy);
            Assert.AreEqual(2, cycles);

            var pending = session.PlanetConquest.GetTotalPendingTributes();
            Assert.IsTrue(pending.HasAny);
            Assert.Greater(pending.Sovereigns, 0);

            int goldBefore = session.Inventory.Gold;
            var collectRes = session.CollectColonyTributes("planet_terra_verde");
            Assert.IsTrue(collectRes.Ok, collectRes.Message);
            Assert.AreEqual(goldBefore + pending.Sovereigns, session.Inventory.Gold);
            Assert.IsFalse(session.PlanetConquest.GetTotalPendingTributes().HasAny);

            // Upgrade da Colônia Nv.1 -> Nv.2
            session.Inventory.Gold += 5000;
            session.ResourceMine.AddResource(PlanetResourceType.Metals, 100, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.Minerals, 100, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.OrganicMatter, 100, session.Inventory);
            var upgRes = session.UpgradePlanetColony("planet_terra_verde");
            Assert.IsTrue(upgRes.Ok, upgRes.Message);
            Assert.AreEqual(2, session.PlanetConquest.GetRecord("planet_terra_verde").ColonyLevel);

            // Roundtrip JSON Save/Load
            var repo = new LocalJsonSaveRepository();
            string json = repo.SerializeToJson(session);
            var restored = new GameSession(999);
            repo.DeserializeFromJson(restored, json);

            var restoredRec = restored.PlanetConquest.GetRecord("planet_terra_verde");
            Assert.IsNotNull(restoredRec);
            Assert.IsTrue(restoredRec.IsConquered);
            Assert.AreEqual(2, restoredRec.ColonyLevel);
            Assert.AreEqual(7, restoredRec.LandingTileX);
            Assert.AreEqual(-3, restoredRec.LandingTileZ);
            Assert.AreEqual("planet_terra_verde", restored.PlanetConquest.FirstBasePlanetId);
        }

        [Test]
        public void ConquestHudOverlay_And_MothershipLandingEvent_WorkCleanly()
        {
            var host = new GameObject("PlanetConquestUiTestHost");
            try
            {
                var session = new GameSession(7742);
                session.ConfigureNewGameHero("Kael", isFemale: false);
                session.StartPlanetConquestFromMotherShip("planet_terra_verde");

                var ms = host.AddComponent<MothershipLandingAndGravityCollectorController>();
                ms.EnsureRoot(host.transform);
                ms.ConfigureConquestMode(planetAlreadyConquered: false);
                Assert.IsTrue(ms.IsAwaitingConquestLanding);

                bool landedEventFired = false;
                ms.OnLandingMetamorphosisCompleted += _ => landedEventFired = true;
                ms.BeginPlanetaryConquestHover(new Vector3(14f, 0f, -3f));
                Assert.IsTrue(ms.IsSelectingLandingZone);
                ms.ConfirmLandingAtSelectedLocation(new Vector3(14f, 0f, -3f));
                // Avança descida + metamorfose completa
                ms.StepConquest(MothershipLandingAndGravityCollectorController.DescentDuration + 0.05f);
                ms.StepConquest(MothershipLandingAndGravityCollectorController.MetamorphosisFadeDuration + 0.05f);
                Assert.IsTrue(landedEventFired, "OnLandingMetamorphosisCompleted deve disparar ao concluir a metamorfose.");
                Assert.IsFalse(ms.IsAwaitingConquestLanding);

                var hud = host.AddComponent<PlanetConquestHudOverlay>();
                hud.Initialize(session, () => ms, null, null, null, null, null, null);
                hud.SetVisible(true);
                hud.ShowConquestVictoryBanner(new ColonyFoundingReward
                {
                    PlanetId = "planet_terra_verde",
                    PlanetName = "Terra Nova",
                    IsFirstBase = true,
                    ConqueredOrder = 1,
                    Sovereigns = 810,
                    Metals = 26,
                    Minerals = 22,
                    Organic = 20,
                    CrystalDust = 75
                });
                Assert.IsTrue(hud.IsVictoryBannerShowing);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
