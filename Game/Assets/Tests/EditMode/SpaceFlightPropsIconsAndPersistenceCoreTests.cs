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
        public void ShipUniqueSkillCatalog_All19Ships_Have72TotalSkills_And72UniqueIconPaths()
        {
            var ships = PlayableShipCatalog.GetAll();
            Assert.IsNotNull(ships);
            Assert.AreEqual(19, ships.Count, "O catalogo oficial deve conter exatamente 19 naves jogaveis.");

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

            Assert.AreEqual(72, totalSkills, "Total de skills unicas across 19 naves deve ser exatamente 72.");
            Assert.AreEqual(72, uniqueSkillIds.Count, "Todas as 72 skills devem ter SkillId unico.");
            Assert.AreEqual(72, uniqueIconPaths.Count, "Todas as 72 skills devem ter IconResourcePath 100% unico (zero reutilizacao).");
            Assert.AreEqual(51, dedicatedShipPrefixCount, "As 51 novas skills dedicadas devem apontar para Textures/UI/SpaceCombat/Skills/skill_ship_*.");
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
    }
}
