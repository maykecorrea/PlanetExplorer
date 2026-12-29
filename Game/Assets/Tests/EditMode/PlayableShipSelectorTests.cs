using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida o seletor Full-Screen 3D estilo Ace Combat AAA do Hangar:
    /// - 8 naves jogáveis mapeadas para 8 modelos FBX 3D reais em Resources/Models/;
    /// - Arte 16:9 de fundo (bg_ace_hangar_stage.png) + StyleSheet (UI/HangarShipSelectModal.uss);
    /// - Desbloqueio por recursos e auto-desbloqueio via frota orbital + seleção persistida + modificadores reais de stats;
    /// - Abertura do HangarShipSelectModalView e HangarShipSelect3DStage sem erros.
    /// </summary>
    public sealed class PlayableShipSelectorTests
    {
        [Test]
        public void All8PlayableShips_HaveReal3DModelsAndAssetsInResources()
        {
            var all = PlayableShipCatalog.GetAll();
            Assert.AreEqual(13, all.Count, "Catálogo deve listar todas as 13 naves AAA 3D pilotáveis (2 clássicas + 11 da Armada).");

            string[] removedLegacyShips =
            {
                "ship_vyper_t1", "ship_titan_t1", "ship_longshot_t1",
                "ship_vyper_mk2", "ship_titan_mk2", "ship_longshot_mk2"
            };
            foreach (string legacyId in removedLegacyShips)
                Assert.IsNull(PlayableShipCatalog.TryGetExact(legacyId), $"Nave legada removida nao deve mais existir no catalogo: {legacyId}");

            foreach (var ship in all)
            {
                var prefab = Resources.Load<GameObject>(ship.ModelResourcePath);
                Assert.IsNotNull(prefab, $"FBX 3D ausente em Resources/{ship.ModelResourcePath} para {ship.Callsign}");
                if (!string.IsNullOrEmpty(ship.PbrTexturePrefix))
                {
                    Assert.IsNotNull(Resources.Load<Texture2D>($"{ship.PbrTexturePrefix}_albedo"),
                        $"Albedo PBR ausente: {ship.PbrTexturePrefix}_albedo");
                }
            }

            Assert.IsNotNull(Resources.Load<Texture2D>(HangarShipSelectModalView.BackdropArtResourcePath),
                "Arte 16:9 de fundo Ace Combat ausente em Resources/Textures/UI/Hangar/bg_ace_hangar_stage.");
            Assert.IsNotNull(Resources.Load<StyleSheet>(HangarShipSelectModalView.StyleSheetResourcePath),
                "StyleSheet USS ausente em Resources/UI/HangarShipSelectModal.");
        }

        [Test]
        public void PlayableShipCatalog_DefaultUnlocks_Commissioning_FleetAutoUnlock_AndStatsModifiers()
        {
            var session = new GameSession(7742);
            var initial = session.GetActivePilotShip();
            Assert.AreEqual(PlayableShipCatalog.SovereignShipId, initial.ShipId);
            Assert.AreEqual(PlayableShipCatalog.DefaultShipId, initial.ShipId);
            // Esquadrão inicial do Hangar libera 3 naves base AAA (Nave-Mãe ANU, Falcon e Águia Solar ANU) e mantém Armada avançada bloqueada
            Assert.AreEqual(3, PlayableShipCatalog.GetUnlockedCount(session.Hangar), "3 naves AAA base devem começar disponíveis com o esquadrão inicial.");
            Assert.IsFalse(PlayableShipCatalog.IsUnlocked(session.Hangar, "ship_anu_astrolabe_frigate"));

            // Migração automática de saves legados que caíram no Falcon sem escolha explícita do jogador
            session.Hangar.SelectedPilotShipId = PlayableShipCatalog.FalconShipId;
            session.Hangar.HasExplicitPilotShipSelection = false;
            Assert.AreEqual(PlayableShipCatalog.SovereignShipId, session.GetActivePilotShip().ShipId);

            // Trocar para a Falcon já desbloqueada funciona e altera os stats computados
            var sovStats = session.GetMothershipStats();
            var selFalcon = session.SelectPilotShip(PlayableShipCatalog.FalconShipId);
            Assert.IsTrue(selFalcon.Ok, selFalcon.Message);
            Assert.IsTrue(session.Hangar.HasExplicitPilotShipSelection);
            var falconStats = session.GetMothershipStats();
            Assert.Greater(sovStats.MaxHullHp, falconStats.MaxHullHp, "Nave-Mãe ANU (Soberana) deve ter casco maior que o Caça Leve.");
            Assert.Greater(falconStats.CruiseSpeed, sovStats.CruiseSpeed, "Caça Leve deve ser mais rápido que a Nave-Mãe ANU.");

            // Tentar selecionar nave bloqueada falha
            Assert.IsFalse(session.SelectPilotShip("ship_anu_astrolabe_frigate").Ok);

            // Sem recursos suficientes, desbloqueio falha
            session.Inventory.Gold = 0;
            session.ResourceMine.Metals = 0;
            session.ResourceMine.Minerals = 0;
            session.ResourceMine.OrganicMatter = 0;
            Assert.IsFalse(session.UnlockPilotShip("ship_anu_astrolabe_frigate").Ok);

            // Com recursos suficientes (sem Matéria Orgânica), comissiona Astrolábio Aegis, consome e equipa automaticamente
            var astrolabe = PlayableShipCatalog.Get("ship_anu_astrolabe_frigate");
            Assert.AreEqual(0, astrolabe.UnlockOrganic, "Desbloqueio de nave não deve exigir Matéria Orgânica.");
            session.Inventory.Gold = astrolabe.UnlockSovereigns + 100;
            session.ResourceMine.AddResource(PlanetResourceType.Metals, astrolabe.UnlockMetals + 5, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.Minerals, astrolabe.UnlockMinerals + 5, session.Inventory);
            int orgBeforeUnlock = session.ResourceMine.OrganicMatter;

            var unlockRes = session.UnlockPilotShip("ship_anu_astrolabe_frigate", autoSelect: true);
            Assert.IsTrue(unlockRes.Ok, unlockRes.Message);
            Assert.AreEqual("ship_anu_astrolabe_frigate", session.GetActivePilotShip().ShipId);
            Assert.AreEqual(100, session.Inventory.Gold);
            Assert.AreEqual(orgBeforeUnlock, session.ResourceMine.OrganicMatter, "Matéria Orgânica deve permanecer intacta ao desbloquear nave.");

            // Auto-desbloqueio por frota orbital: evoluir Bombardeiro para Tier 2 libera Tempestade de Órion (ANU-M3)
            Assert.IsFalse(PlayableShipCatalog.IsUnlocked(session.Hangar, "ship_anu_missile_cruiser"));
            session.Hangar.CombatShips.Add(new HangarShipInstance
            {
                ShipId = "fleet_test_bomber",
                Name = "Órion Frota Elite",
                Role = CombatShipRole.TankBomber,
                UpgradeTier = 2,
                IsDestroyed = false
            });
            Assert.IsTrue(PlayableShipCatalog.IsUnlocked(session.Hangar, "ship_anu_missile_cruiser"));
        }

        [Test]
        public void HangarShipSelectModal_OpensRenders3DStage_AndSwitchesShipsCleanly()
        {
            var session = new GameSession(7742);
            var host = new GameObject("AceShipSelectTestHost");
            try
            {
                var modal = host.AddComponent<HangarShipSelectModalView>();
                bool launched = false;
                modal.Initialize(null, onClose: () => modal.Hide(), onLaunchSpaceFlight: () => launched = true);
                modal.Open(session);

                Assert.IsTrue(modal.IsOpen);
                Assert.IsNotNull(modal.Stage3D);
                Assert.IsNotNull(modal.Stage3D.StageTexture);
                Assert.IsNotNull(modal.Stage3D.ShipModel);
                Assert.AreEqual(PlayableShipCatalog.DefaultShipId, modal.Stage3D.LoadedShipId);

                modal.SelectInspectedShip(PlayableShipCatalog.FalconShipId, triggerSweep: false);
                Assert.AreEqual(PlayableShipCatalog.FalconShipId, modal.Stage3D.LoadedShipId);
                Assert.IsNotNull(modal.Stage3D.ShipModel);

                modal.Stage3D.ApplyCameraPreset(AceShipCameraPreset.AfterburnerRear, instant: true);
                Assert.AreEqual(AceShipCameraPreset.AfterburnerRear, modal.Stage3D.ActivePreset);

                modal.Hide();
                Assert.IsFalse(modal.IsOpen);
                Assert.IsFalse(launched);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void ShipEquipmentModal_IsStrictlyItemsAndSkillsManagement_NeverShowsBuyCatalog()
        {
            var session = new GameSession(7742);
            var host = new GameObject("ShipEquipAdminOnlyTestHost");
            try
            {
                var modal = host.AddComponent<ShipEquipmentModalView>();
                bool forgeOpened = false;
                modal.Initialize(null, onClose: () => modal.Hide(), onOpenShipForge: () => forgeOpened = true);
                modal.Open(session, allowArsenalCatalog: true, startOnArsenalTab: true);

                Assert.IsTrue(modal.IsOpen);
                Assert.IsFalse(modal.IsArsenalCatalogAllowed, "Console Tático/Equipamentos nunca deve permitir compra de módulos (exclusivo da Forja).");
                Assert.IsNull(modal.GetComponentInChildren<UnityEngine.UIElements.UIDocument>(), "Modal usa UIThemeAndPanelManager sem UIDocument aninhado.");
                Assert.IsFalse(forgeOpened);
                modal.Hide();
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void HangarShipSelectModal_CommissioningLedgerAndModal_ShowsPriceVsOwned_AndConfirmsUnlock()
        {
            var session = new GameSession(7742);
            var targetShip = PlayableShipCatalog.Get("ship_anu_astrolabe_frigate");
            Assert.IsFalse(PlayableShipCatalog.IsUnlocked(session.Hangar, targetShip.ShipId));

            // Estado parcial: 3 recursos insuficientes (SOB, Metais, Minerais — zero Orgânica no comissionamento)
            Assert.AreEqual(0, targetShip.UnlockOrganic, "Nave alvo não deve exigir Matéria Orgânica.");
            session.Inventory.Gold = targetShip.UnlockSovereigns / 2;
            session.ResourceMine.Metals = 10;
            session.ResourceMine.Minerals = 5;
            session.ResourceMine.OrganicMatter = 7;

            var shortLedger = HangarShipSelectModalView.BuildResourceRequirements(targetShip, session);
            Assert.AreEqual(3, shortLedger.Length);
            Assert.AreEqual("sob", shortLedger[0].Key);
            Assert.AreEqual(targetShip.UnlockSovereigns, shortLedger[0].Cost);
            Assert.AreEqual(session.Inventory.Gold, shortLedger[0].Owned);
            Assert.IsFalse(shortLedger[0].IsSufficient);
            Assert.AreEqual(targetShip.UnlockSovereigns - session.Inventory.Gold, shortLedger[0].Missing);

            Assert.AreEqual("metals", shortLedger[1].Key);
            Assert.AreEqual(targetShip.UnlockMetals, shortLedger[1].Cost);
            Assert.AreEqual(10, shortLedger[1].Owned);
            Assert.IsFalse(shortLedger[1].IsSufficient);

            Assert.AreEqual("minerals", shortLedger[2].Key);
            Assert.AreEqual(targetShip.UnlockMinerals, shortLedger[2].Cost);
            Assert.AreEqual(5, shortLedger[2].Owned);
            Assert.IsFalse(shortLedger[2].IsSufficient);
            for (int i = 0; i < shortLedger.Length; i++)
                Assert.AreNotEqual("organic", shortLedger[i].Key, "Tabela de comissionamento não pode incluir linha de Matéria Orgânica.");

            var host = new GameObject("AceShipCommissionModalTestHost");
            try
            {
                var modal = host.AddComponent<HangarShipSelectModalView>();
                PlayableShipDefinition changedTo = null;
                modal.Initialize(
                    null,
                    onClose: () => modal.Hide(),
                    onLaunchSpaceFlight: () => { },
                    onActiveShipChanged: s => changedTo = s);
                modal.Open(session, targetShip.ShipId);

                Assert.IsFalse(modal.IsCommissionModalOpen);
                modal.OpenCommissionModal(targetShip.ShipId);
                Assert.IsTrue(modal.IsCommissionModalOpen);

                // Tentar confirmar com recursos insuficientes falha com segurança e mantém o modal aberto
                var failRes = modal.ConfirmCommissionFromModal();
                Assert.IsFalse(failRes.Ok);
                Assert.IsTrue(modal.IsCommissionModalOpen);

                Assert.IsTrue(modal.TryCloseCommissionModal());
                Assert.IsFalse(modal.IsCommissionModalOpen);
                Assert.IsFalse(modal.TryCloseCommissionModal());

                // Financiar os 3 recursos (SOB, Metais, Minerais), reabrir o modal e confirmar comissionamento
                session.Inventory.Gold = targetShip.UnlockSovereigns + 250;
                session.ResourceMine.Metals = targetShip.UnlockMetals + 4;
                session.ResourceMine.Minerals = targetShip.UnlockMinerals + 3;
                int orgBeforeModalUnlock = session.ResourceMine.OrganicMatter;

                var readyLedger = HangarShipSelectModalView.BuildResourceRequirements(targetShip, session);
                Assert.AreEqual(3, readyLedger.Length);
                for (int i = 0; i < readyLedger.Length; i++)
                    Assert.IsTrue(readyLedger[i].IsSufficient, $"Recurso {readyLedger[i].Key} deveria estar suficiente.");

                modal.OpenCommissionModal(targetShip.ShipId);
                Assert.IsTrue(modal.IsCommissionModalOpen);

                var okRes = modal.ConfirmCommissionFromModal();
                Assert.IsTrue(okRes.Ok, okRes.Message);
                Assert.IsFalse(modal.IsCommissionModalOpen, "Modal deve fechar após comissionamento bem-sucedido.");
                Assert.IsTrue(PlayableShipCatalog.IsUnlocked(session.Hangar, targetShip.ShipId));
                Assert.AreEqual(targetShip.ShipId, session.GetActivePilotShip().ShipId);
                Assert.IsNotNull(changedTo);
                Assert.AreEqual(targetShip.ShipId, changedTo.ShipId);
                Assert.AreEqual(250, session.Inventory.Gold);
                Assert.AreEqual(orgBeforeModalUnlock, session.ResourceMine.OrganicMatter, "Comissionamento via modal não pode tocar em Matéria Orgânica.");

                modal.Hide();
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
