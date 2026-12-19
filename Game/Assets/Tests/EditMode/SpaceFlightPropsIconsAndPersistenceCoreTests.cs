using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class SpaceFlightPropsIconsAndPersistenceCoreTests
    {
        [Test]
        public void ShipUniqueSkillCatalog_All13Ships_Have53TotalSkills_And53UniqueIconPaths()
        {
            var ships = PlayableShipCatalog.GetAll();
            Assert.IsNotNull(ships);
            Assert.AreEqual(13, ships.Count, "O catalogo oficial deve conter exatamente 13 naves AAA jogaveis.");

            string[] removedLegacyIds =
            {
                "ship_vyper_t1", "ship_titan_t1", "ship_longshot_t1",
                "ship_vyper_mk2", "ship_titan_mk2", "ship_longshot_mk2"
            };
            for (int r = 0; r < removedLegacyIds.Length; r++)
                Assert.IsNull(PlayableShipCatalog.TryGetExact(removedLegacyIds[r]),
                    $"Nave legada removida nao deve permanecer no catalogo: {removedLegacyIds[r]}");

            var ark = PlayableShipCatalog.TryGetExact("ship_anu_ark_planetary");
            Assert.IsNotNull(ark, "Arca Planetaria ANU (ANU-X5) deve existir no catalogo.");
            Assert.GreaterOrEqual(ark.FlightVisualRadius, 14f, "Arca Planetaria ANU deve ter escala colossal em voo.");
            Assert.Less(ark.SpeedMult, 0.90f, "Arca Planetaria ANU deve ser levemente lenta e imponente.");

            int totalSkills = 0;
            int dedicatedShipPrefixCount = 0;
            var uniqueSkillIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var uniqueIconPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < ships.Count; i++)
            {
                var ship = ships[i];
                Assert.IsNotNull(ship);
                var skills = ShipUniqueSkillCatalog.GetSkillsForShip(ship.ShipId);
                Assert.IsNotNull(skills, $"Nave {ship.ShipId} sem lista de skills.");
                Assert.GreaterOrEqual(skills.Count, ShipUniqueSkillCatalog.MinSkillsPerShip, $"Nave {ship.ShipId} abaixo do minimo de skills.");
                Assert.LessOrEqual(skills.Count, ShipUniqueSkillCatalog.MaxSkillsPerShip, $"Nave {ship.ShipId} acima do maximo de skills.");

                for (int s = 0; s < skills.Count; s++)
                {
                    var sk = skills[s];
                    Assert.IsNotNull(sk);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.SkillId), $"Skill vazia na nave {ship.ShipId}.");
                    Assert.IsTrue(uniqueSkillIds.Add(sk.SkillId), $"SkillId duplicado: {sk.SkillId}");

                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.IconResourcePath), $"IconResourcePath vazio em {sk.SkillId}.");
                    Assert.IsTrue(sk.IconResourcePath.StartsWith("Textures/UI/SpaceCombat/", StringComparison.Ordinal),
                        $"IconResourcePath fora de SpaceCombat em {sk.SkillId}: {sk.IconResourcePath}");
                    Assert.IsFalse(sk.IconResourcePath.EndsWith(".png", StringComparison.OrdinalIgnoreCase),
                        $"IconResourcePath nao deve incluir extensao .png em {sk.SkillId}: {sk.IconResourcePath}");
                    Assert.IsTrue(uniqueIconPaths.Add(sk.IconResourcePath),
                        $"IconResourcePath duplicado ({sk.IconResourcePath}) na skill {sk.SkillId} da nave {ship.ShipId}.");

                    if (sk.IconResourcePath.StartsWith("Textures/UI/SpaceCombat/Skills/skill_ship_", StringComparison.Ordinal))
                        dedicatedShipPrefixCount++;

                    totalSkills++;
                }
            }

            Assert.AreEqual(53, totalSkills, "Total de skills unicas across 13 naves AAA deve ser exatamente 53.");
            Assert.AreEqual(53, uniqueSkillIds.Count, "Todas as 53 skills devem ter SkillId unico.");
            Assert.AreEqual(53, uniqueIconPaths.Count, "Todas as 53 skills devem ter IconResourcePath 100% unico (zero reutilizacao).");
            Assert.AreEqual(32, dedicatedShipPrefixCount, "As 32 skills dedicadas das naves AAA devem apontar para Textures/UI/SpaceCombat/Skills/skill_ship_*.");
        }

        [Test]
        public void ShipUniqueSkillCombatState_ActivationCooldownEnergyAndReset_WorkAcrossAllFactions()
        {
            var targets = new[]
            {
                new KeyValuePair<string, int>("ship_anu_ark_planetary", 6),
                new KeyValuePair<string, int>("ship_archon_world_eater", 6),
                new KeyValuePair<string, int>(PlayableShipCatalog.SovereignShipId, 5)
            };

            var stats = new MothershipComputedStats
            {
                BaseAttack = 120f,
                BaseDefense = 80f,
                MaxHullHp = 1000f,
                MaxShieldHp = 600f,
                MaxAttackEnergy = 200f
            };

            var state = new ShipUniqueSkillCombatState();
            for (int i = 0; i < targets.Length; i++)
            {
                string shipId = targets[i].Key;
                int expectedCount = targets[i].Value;

                state.BindShip(shipId);
                Assert.AreEqual(expectedCount, state.SkillCount, $"Contagem inesperada de skills para {shipId}.");

                var combat = new MothershipCombatState
                {
                    CurrentHullHp = 500f,
                    CurrentShieldHp = 200f,
                    CurrentAttackEnergy = 200f
                };

                var first = state.TryActivateSlot(1, combat, stats);
                Assert.IsTrue(first.Ok, $"Slot 1 deveria ativar em {shipId}: {first.Reason}");
                Assert.Greater(state.GetCooldownForSlot1Based(1), 0.1f, $"Cooldown do slot 1 deve iniciar > 0 em {shipId}.");

                var blocked = state.TryActivateSlot(1, combat, stats);
                Assert.IsFalse(blocked.Ok, $"Slot 1 nao deveria reativar durante cooldown em {shipId}.");

                state.Tick(25f);
                Assert.AreEqual(0f, state.GetCooldownForSlot1Based(1), 0.001f, $"Cooldown deveria zerar apos Tick(25s) em {shipId}.");

                state.ResetRuntimeTimers();
                Assert.AreEqual(1f, state.BonusAttackMult, 0.001f);
                Assert.AreEqual(1f, state.FleetDamageBuffMult, 0.001f);
                Assert.IsFalse(state.PhaseInvulnerableActive);
            }
        }

        [Test]
        public void HangarAndMotherShipGridData_AllSocketsAndWalkability_RemainValid()
        {
            var hangarSockets = HangarInteriorGridData.GetAllSockets();
            Assert.IsNotNull(hangarSockets);
            int hangarStations = 0;
            for (int i = 0; i < hangarSockets.Count; i++)
            {
                if (hangarSockets[i].Kind != HangarStationKind.Spawn)
                    hangarStations++;
            }
            Assert.GreaterOrEqual(hangarStations, 5, "Hangar 360 deve manter ao menos 5 estacoes interativas.");

            var shipSockets = MotherShipInteriorGridData.GetAllSockets();
            Assert.IsNotNull(shipSockets);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < shipSockets.Count; i++)
                ids.Add(shipSockets[i].SocketId);

            Assert.IsTrue(ids.Contains("Socket_L1_Elevator"));
            Assert.IsTrue(ids.Contains("Socket_L2_Elevator"));
            Assert.IsTrue(ids.Contains("Socket_L3_Elevator"));
            Assert.IsTrue(ids.Contains("Trigger_L2_DwarfShopAndForge"));
            Assert.IsTrue(ids.Contains("Socket_L2_ShipCheckpoint"));

            Assert.IsNotNull(MotherShipInteriorGridData.GetNavBounds(MotherShipDeckLevel.Level1_Cockpit));
            Assert.IsNotNull(MotherShipInteriorGridData.GetNavBounds(MotherShipDeckLevel.Level2_EngineRoom));
            Assert.IsNotNull(MotherShipInteriorGridData.GetNavBounds(MotherShipDeckLevel.Level3_CrewQuarters));
        }

        [Test]
        public void SpaceFlight_DuplicateProgradeReticleLogic_IsRemovedWhileOfficialCrosshairRemains()
        {
            string dir = System.IO.Directory.GetCurrentDirectory();
            string assetsRoot = null;
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(dir); i++)
            {
                string candidate = System.IO.Path.Combine(dir, "Game", "Assets");
                if (System.IO.Directory.Exists(candidate)) { assetsRoot = candidate; break; }
                string direct = System.IO.Path.Combine(dir, "Assets");
                if (System.IO.Directory.Exists(System.IO.Path.Combine(direct, "Scripts", "Core"))) { assetsRoot = direct; break; }
                dir = System.IO.Path.GetDirectoryName(dir);
            }
            Assert.IsNotNull(assetsRoot, "Nao foi possivel localizar Game/Assets.");

            string ctrlSrc = System.IO.File.ReadAllText(System.IO.Path.Combine(
                assetsRoot, "Scripts", "Presentation", "SpaceFlightWorld3DController.cs"));
            StringAssert.DoesNotContain("_progradeMarker", ctrlSrc,
                "A logica duplicada do marcador progrado 3D deve permanecer deletada.");
            StringAssert.DoesNotContain("ProgradeVelocityMarker", ctrlSrc,
                "ProgradeVelocityMarker nao deve mais ser instanciado no voo espacial.");

            string hudSrc = System.IO.File.ReadAllText(System.IO.Path.Combine(
                assetsRoot, "Scripts", "Presentation", "UI", "SpaceFlightHudOverlay.cs"));
            StringAssert.Contains("SpaceCrosshairArt", hudSrc,
                "A mira oficial central do HUD (SpaceCrosshairArt) deve permanecer intacta.");
            StringAssert.Contains("MothershipLoadoutSystem.CrosshairResourcePath", hudSrc,
                "A mira oficial central deve continuar carregando CrosshairResourcePath.");
        }

        [Test]
        public void SpaceFlight_LivePhaseRibbonAndCosmicSandBanner_AreCompletelyDeleted()
        {
            string dir = System.IO.Directory.GetCurrentDirectory();
            string assetsRoot = null;
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(dir); i++)
            {
                string candidate = System.IO.Path.Combine(dir, "Game", "Assets");
                if (System.IO.Directory.Exists(candidate)) { assetsRoot = candidate; break; }
                string direct = System.IO.Path.Combine(dir, "Assets");
                if (System.IO.Directory.Exists(System.IO.Path.Combine(direct, "Scripts", "Core"))) { assetsRoot = direct; break; }
                dir = System.IO.Path.GetDirectoryName(dir);
            }
            Assert.IsNotNull(assetsRoot, "Nao foi possivel localizar Game/Assets.");

            string[] deletedFiles =
            {
                System.IO.Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "CosmicSandProgressBarElement.cs"),
                System.IO.Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "SacredFieldSigilBadgeElement.cs"),
                System.IO.Path.Combine(assetsRoot, "Resources", "UI", "SpaceCosmicSandBar.uss"),
                System.IO.Path.Combine(assetsRoot, "Resources", "Textures", "UI", "SpaceCombat", "hud_frame_cosmic_sand_bar.png"),
                System.IO.Path.Combine(assetsRoot, "Resources", "Textures", "UI", "SpaceCombat", "hud_frame_sacred_phase_panel.png")
            };
            foreach (string path in deletedFiles)
                Assert.IsFalse(System.IO.File.Exists(path), $"Arquivo deletado nao deve existir: {path}");

            string hudSrc = System.IO.File.ReadAllText(System.IO.Path.Combine(
                assetsRoot, "Scripts", "Presentation", "UI", "SpaceFlightHudOverlay.cs"));
            StringAssert.DoesNotContain("SpaceLive8PhaseRibbon", hudSrc);
            StringAssert.DoesNotContain("CosmicSandProgressBarElement", hudSrc);
            StringAssert.DoesNotContain("SacredFieldSigilBadgeElement", hudSrc);
            StringAssert.DoesNotContain("RefreshLivePhaseRibbon", hudSrc);

            string loadoutSrc = System.IO.File.ReadAllText(System.IO.Path.Combine(
                assetsRoot, "Scripts", "Core", "Cosmos", "MothershipLoadoutSystem.cs"));
            StringAssert.DoesNotContain("MothershipSkillRechargeSnapshot", loadoutSrc);
            StringAssert.DoesNotContain("GetFeaturedSkillRechargeSnapshot", loadoutSrc);
        }
    }
}
