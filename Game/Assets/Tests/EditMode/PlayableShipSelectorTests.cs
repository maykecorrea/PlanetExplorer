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
            Assert.AreEqual(19, all.Count, "Catálogo deve listar todas as 19 naves 3D pilotáveis (8 clássicas + 11 da Armada).");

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
            // Esquadrão inicial do Hangar libera 6 naves base (Nave-Mãe ANU, Falcon, Águia Solar ANU + 3 Mk-I) e mantém Mk-II/Armada avançada bloqueadas
            Assert.AreEqual(6, PlayableShipCatalog.GetUnlockedCount(session.Hangar), "6 naves base devem começar disponíveis com o esquadrão inicial.");
            Assert.IsFalse(PlayableShipCatalog.IsUnlocked(session.Hangar, "ship_vyper_mk2"));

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

            // Tentar selecionar nave Mk-II bloqueada falha
            Assert.IsFalse(session.SelectPilotShip("ship_vyper_mk2").Ok);

            // Sem recursos suficientes, desbloqueio falha
            session.Inventory.Gold = 0;
            session.ResourceMine.Metals = 0;
            session.ResourceMine.Minerals = 0;
            session.ResourceMine.OrganicMatter = 0;
            Assert.IsFalse(session.UnlockPilotShip("ship_vyper_mk2").Ok);

            // Com recursos suficientes, comissiona Mk-II, consome e equipa automaticamente
            var vyperMk2 = PlayableShipCatalog.Get("ship_vyper_mk2");
            session.Inventory.Gold = vyperMk2.UnlockSovereigns + 100;
            session.ResourceMine.AddResource(PlanetResourceType.Metals, vyperMk2.UnlockMetals + 5, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.Minerals, vyperMk2.UnlockMinerals + 5, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.OrganicMatter, vyperMk2.UnlockOrganic + 5, session.Inventory);

            var unlockRes = session.UnlockPilotShip("ship_vyper_mk2", autoSelect: true);
            Assert.IsTrue(unlockRes.Ok, unlockRes.Message);
            Assert.AreEqual("ship_vyper_mk2", session.GetActivePilotShip().ShipId);
            Assert.AreEqual(100, session.Inventory.Gold);

            // Auto-desbloqueio por frota orbital: evoluir Bombardeiro para Tier 2 libera Titan Aegis Mk-II
            Assert.IsFalse(PlayableShipCatalog.IsUnlocked(session.Hangar, "ship_titan_mk2"));
            session.Hangar.CombatShips.Add(new HangarShipInstance
            {
                ShipId = "fleet_test_bomber",
                Name = "Titan Frota Elite",
                Role = CombatShipRole.TankBomber,
                UpgradeTier = 2,
                IsDestroyed = false
            });
            Assert.IsTrue(PlayableShipCatalog.IsUnlocked(session.Hangar, "ship_titan_mk2"));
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
                Assert.IsFalse(forgeOpened);
                modal.Hide();
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
