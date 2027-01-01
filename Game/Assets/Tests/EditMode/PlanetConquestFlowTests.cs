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

            // 2. Fluxo novo: a órbita de Terra Nova é limpa no Voo Espacial 3D e o herói pousa direto na superfície
            var launchRes = session.LandOnTerraNovaFromOrbit();
            Assert.IsTrue(launchRes.Ok, launchRes.Message);
            Assert.IsFalse(session.IsInsideMotherShip);
            Assert.AreEqual("planet_terra_verde", session.ActivePlanet.PlanetId);
            Assert.IsTrue(session.ActivePlanetConquestRecord.OrbitCleared);
            Assert.AreEqual(PlanetConquestStage.GroundConquestBattle, session.ActivePlanetConquestRecord.Stage,
                "Apos limpar a orbita de Terra Nova, o 1o pouso deve iniciar na etapa de Batalha de Conquista RTS.");
            Assert.IsFalse(session.ActivePlanetConquestRecord.GroundBattleWon,
                "GroundBattleWon deve permanecer false ate vencer a Batalha de Conquista RTS.");
            Assert.IsTrue(session.ShouldLaunchTerraNovaConquestFirst(),
                "Terra Nova deve exigir a Batalha de Conquista RTS antes da colonizacao.");

            // 3. Nenhum prédio pré-posicionado: a base nasce vazia até o pouso
            var emptyBase = session.GetActiveBaseFootprint();
            Assert.AreEqual(0, emptyBase.Buildings.Count, "A base não pode ter prédios antes do pouso da Nave-Mãe.");

            // 3b. Bypass [L] selado: não permite pousar Nave-Mãe / fundar colônia antes de vencer a batalha RTS
            var blockedLand = session.CompleteMothershipLandingConquest(9, -2);
            Assert.IsFalse(blockedLand.Ok, "Pouso da Nave-Mãe [L] deve ficar bloqueado antes de vencer a Batalha de Conquista.");
            Assert.IsFalse(session.PlanetConquest.TerraNovaConquered, "TerraNovaConquered deve permanecer false antes da vitoria e do pouso.");

            // 3c. Vitória na Batalha de Conquista libera o pouso, mas ainda não marca TerraNovaConquered até o QG pousar
            Assert.IsTrue(session.PlanetConquest.MarkGroundConquestBattleWon(session.ActivePlanet, out _));
            Assert.IsTrue(session.ActivePlanetConquestRecord.GroundBattleWon);
            Assert.IsFalse(session.ShouldLaunchTerraNovaConquestFirst());
            Assert.IsFalse(session.PlanetConquest.TerraNovaConquered, "TerraNovaConquered deve continuar false ate o QG pousar.");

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
            Assert.IsTrue(session.PlanetConquest.TerraNovaConquered);
            Assert.IsTrue(session.IsPlanetaryBaseUnlocked);
            Assert.AreEqual(PlayerJourneyStage.ConqueredPlanetBase, session.Journey.CurrentStage);
            Assert.AreEqual("planet_terra_verde", session.PlanetConquest.FirstBasePlanetId);

            // O pouso vira o Quartel General (único prédio automático); o resto é do Modo Construção
            var founded = session.GetActiveBaseFootprint();
            Assert.AreEqual(1, founded.Buildings.Count);
            Assert.AreEqual(BaseBuildingCatalog.HeadquartersId, founded.Buildings[0].BuildingId);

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
            Assert.AreEqual(PlanetConquestStage.ReadyForMothershipLanding, rec.Stage);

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
            Assert.IsTrue(session.LandOnTerraNovaFromOrbit().Ok);
            Assert.IsTrue(session.PlanetConquest.MarkGroundConquestBattleWon(session.ActivePlanet, out _));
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

            // Upgrade da Colônia Nv.1 -> Nv.2 (temporizado: 30s)
            session.Inventory.Gold += 5000;
            session.ResourceMine.AddResource(PlanetResourceType.Metals, 100, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.Minerals, 100, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.OrganicMatter, 100, session.Inventory);
            var upgRes = session.UpgradePlanetColony("planet_terra_verde");
            Assert.IsTrue(upgRes.Ok, upgRes.Message);
            var upgradingRec = session.PlanetConquest.GetRecord("planet_terra_verde");
            Assert.IsNotNull(upgradingRec);
            Assert.IsTrue(upgradingRec.IsUpgrading);
            Assert.AreEqual(2, upgradingRec.UpgradingTargetLevel);
            Assert.AreEqual(1, upgradingRec.ColonyLevel);
            Assert.AreEqual(30f, upgradingRec.UpgradeTotalSeconds, 0.001f);
            string expectedCompletesAtIso = upgradingRec.UpgradeCompletesAtIso;
            Assert.IsFalse(string.IsNullOrEmpty(expectedCompletesAtIso));

            // Roundtrip JSON Save/Load preserva upgrade em andamento e prazo UTC exato
            var repo = new LocalJsonSaveRepository();
            string json = repo.SerializeToJson(session);
            var restored = new GameSession(999);
            repo.DeserializeFromJson(restored, json);

            var restoredRec = restored.PlanetConquest.GetRecord("planet_terra_verde");
            Assert.IsNotNull(restoredRec);
            Assert.IsTrue(restoredRec.IsConquered);
            Assert.IsTrue(restoredRec.IsUpgrading);
            Assert.AreEqual(2, restoredRec.UpgradingTargetLevel);
            Assert.AreEqual(1, restoredRec.ColonyLevel);
            Assert.AreEqual(expectedCompletesAtIso, restoredRec.UpgradeCompletesAtIso);
            Assert.AreEqual(7, restoredRec.LandingTileX);
            Assert.AreEqual(-3, restoredRec.LandingTileZ);
            Assert.AreEqual("planet_terra_verde", restored.PlanetConquest.FirstBasePlanetId);

            // Avança além de UpgradeCompletesAtIso para concluir a evolução para Nv.2
            restored.PlanetConquest.CatchUpColonyUpgrades(System.DateTime.UtcNow.AddSeconds(35), restored.Galaxy);
            Assert.AreEqual(2, restoredRec.ColonyLevel);
            Assert.IsFalse(restoredRec.IsUpgrading);
        }

        [Test]
        public void ConquestHudOverlay_And_MothershipLandingEvent_WorkCleanly()
        {
            var host = new GameObject("PlanetConquestUiTestHost");
            try
            {
                var session = new GameSession(7742);
                session.ConfigureNewGameHero("Kael", isFemale: false);
                session.LandOnTerraNovaFromOrbit();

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
