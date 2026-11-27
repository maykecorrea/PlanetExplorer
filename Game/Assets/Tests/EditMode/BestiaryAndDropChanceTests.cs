using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Tests
{
    public class BestiaryAndDropChanceTests
    {
        [Test]
        public void CodexHas44UniqueMonstersAcrossAll11Planets_AndAllDropItemIdsExistInCatalog()
        {
            MonsterBestiaryCodex.EnsureInitialized();
            MonsterCatalog.SyncCodexSpecies();

            Assert.GreaterOrEqual(MonsterBestiaryCodex.AllMonsters.Count, 44, "O Códice oficial deve conter pelo menos 44 monstros (11 planetas × 4+, incluindo Generais).");

            var galaxy = new StarGalaxySystem(7742);
            Assert.AreEqual(11, galaxy.Planets.Count, "A galáxia oficial deve conter todos os 11 planetas.");

            var missingItems = new List<string>();
            foreach (var planet in galaxy.Planets)
            {
                var summary = MonsterBestiaryCodex.GetPlanetSummary(planet.PlanetId);
                Assert.IsNotNull(summary, $"Planeta sem resumo no Bestiário: {planet.PlanetId}");
                Assert.GreaterOrEqual(summary.Monsters.Count, 4, $"Planeta {planet.PlanetId} deve ter pelo menos 4 monstros.");
                Assert.IsNotEmpty(summary.PresentMonsterTiers);
                Assert.IsNotEmpty(summary.GeneralDropsByTier);

                foreach (var m in summary.Monsters)
                {
                    Assert.IsTrue(MonsterCatalog.Species.ContainsKey(m.SpeciesId), $"Monstro ausente em MonsterCatalog.Species: {m.SpeciesId}");
                    Assert.IsNotEmpty(m.Drops, $"Monstro sem tabela de drops: {m.SpeciesId}");
                    foreach (var d in m.Drops)
                    {
                        var def = ItemCatalog.Get(d.ItemId);
                        if (def == null)
                            missingItems.Add($"{m.SpeciesId}:{d.ItemId}");
                    }
                }
            }

            Assert.IsEmpty(missingItems, $"Drops apontando para ItemId inexistente no ItemCatalog: {string.Join(", ", missingItems)}");
        }

        [Test]
        public void BestiaryDiscoveryFogOfWar_RemainsHiddenUntilKilledOnce_AndPersistsInSaveLoad()
        {
            var session = new GameSession(7742);
            try
            {
                Assert.IsFalse(session.Bestiary.IsDiscovered("khardun_scout_weak"));
                Assert.AreEqual(0, session.Bestiary.GetKillCount("khardun_scout_weak"));

                string discoveredId = null;
                session.OnBestiaryMonsterDiscovered += (id, _) => discoveredId = id;

                session.RegisterBestiaryKill("khardun_scout_weak");
                Assert.AreEqual("khardun_scout_weak", discoveredId);
                Assert.IsTrue(session.Bestiary.IsDiscovered("khardun_scout_weak"));
                Assert.AreEqual(1, session.Bestiary.GetKillCount("khardun_scout_weak"));

                // Persiste no ciclo Save/Load JSON
                var repo = new LocalJsonSaveRepository();
                string json = repo.SerializeToJson(session);

                var restored = new GameSession(7742);
                try
                {
                    Assert.IsFalse(restored.Bestiary.IsDiscovered("khardun_scout_weak"));
                    repo.DeserializeFromJson(restored, json);
                    Assert.IsTrue(restored.Bestiary.IsDiscovered("khardun_scout_weak"));
                    Assert.AreEqual(1, restored.Bestiary.GetKillCount("khardun_scout_weak"));
                    Assert.IsFalse(restored.Bestiary.IsDiscovered("malakor_sovereign_eclipse"));
                }
                finally
                {
                    restored.Dispose();
                }
            }
            finally
            {
                session.Dispose();
            }
        }

        [Test]
        public void DropChanceEngine_RollsWeightedItemsAndRespectsLuckMultiplier()
        {
            var rngBase = new Random(12345);
            var rngLuck = new Random(12345);
            int rareHitsBase = 0;
            int rareHitsLuck = 0;

            for (int i = 0; i < 1000; i++)
            {
                var dropsBase = MonsterBestiaryCodex.RollMonsterDrops("malakor_sovereign_eclipse", rngBase, 1.0f);
                var dropsLuck = MonsterBestiaryCodex.RollMonsterDrops("malakor_sovereign_eclipse", rngLuck, 1.5f);
                if (dropsBase.Exists(d => d.ItemId == "eq_t6_md_borboleta")) rareHitsBase++;
                if (dropsLuck.Exists(d => d.ItemId == "eq_t6_md_borboleta")) rareHitsLuck++;
            }

            Assert.Greater(rareHitsBase, 150, "Drop de 25% deve cair ~250 vezes em 1000 rolagens.");
            Assert.Greater(rareHitsLuck, rareHitsBase, "Multiplicador de sorte deve aumentar a taxa real de drops raros.");
        }

        [Test]
        public void InventoryBag_TryMovePlacementAndEquip_WorksCleanlyWithoutOverlap()
        {
            var inv = new InventorySystem(250f);
            Assert.IsTrue(inv.AddItem("eq_t2_hv_colosso", 1));
            Assert.IsTrue(inv.AddItem("ring_prot_t3", 1));

            var armorPlacement = inv.GridPlacements.Find(p => p.ItemId == "eq_t2_hv_colosso");
            Assert.IsNotNull(armorPlacement);

            // Move armadura 2x3 para célula livre (6, 2)
            Assert.IsTrue(inv.TryMovePlacement(armorPlacement.PlacementId, 6, 2));
            Assert.AreEqual(6, armorPlacement.GridX);
            Assert.AreEqual(2, armorPlacement.GridY);

            // Impede mover para fora dos limites 10x8
            Assert.IsFalse(inv.TryMovePlacement(armorPlacement.PlacementId, 9, 7));

            // Equipa diretamente da Bag no herói
            var unit = new CombatUnitState { UnitId = "hero_test", Name = "Kael", Level = 40 };
            Assert.IsTrue(EquipmentManager.EquipItem(unit, "eq_t2_hv_colosso", inv, out _));
            Assert.AreEqual("eq_t2_hv_colosso", unit.EquippedArmorId);
        }

        [Test]
        public void TreasureChest_ExactProbabilities_All11PlanetsValidJackpots_AndSaveLoadPersistence()
        {
            TreasureChestCatalog.EnsureInitialized();
            var galaxy = new StarGalaxySystem(7742);

            // 1. Todos os 11 planetas possuem Baús + Prêmio Lendário (0.1%) válido no ItemCatalog
            var missing = new List<string>();
            foreach (var p in galaxy.Planets)
            {
                var table = TreasureChestCatalog.GetTableForPlanet(p.PlanetId);
                Assert.IsNotNull(table);
                Assert.IsNotEmpty(table.LegendaryJackpotItems, $"Planeta {p.PlanetId} sem Jackpot 0.1%.");
                Assert.IsNotEmpty(table.EpicItems);
                Assert.IsNotEmpty(table.RareItems);
                Assert.IsNotEmpty(table.NormalItems);
                Assert.IsNotEmpty(table.CommonLootItems);
                Assert.AreEqual(3, TreasureChestCatalog.GetChestsForPlanet(p.PlanetId).Count);

                foreach (string id in table.LegendaryJackpotItems) if (ItemCatalog.Get(id) == null) missing.Add($"{p.PlanetId}:JP:{id}");
                foreach (string id in table.EpicItems) if (ItemCatalog.Get(id) == null) missing.Add($"{p.PlanetId}:EP:{id}");
                foreach (string id in table.RareItems) if (ItemCatalog.Get(id) == null) missing.Add($"{p.PlanetId}:RA:{id}");
                foreach (string id in table.NormalItems) if (ItemCatalog.Get(id) == null) missing.Add($"{p.PlanetId}:NO:{id}");
                foreach (string id in table.CommonLootItems) if (ItemCatalog.Get(id) == null) missing.Add($"{p.PlanetId}:CO:{id}");
            }
            Assert.IsEmpty(missing, $"Itens de baú inexistentes no ItemCatalog: {string.Join(", ", missing)}");

            // 2. Valida exatamente as fronteiras 0.1% / 1% / 5% / 25% / 68.9%
            Assert.AreEqual(TreasureChestRewardTier.LegendaryJackpot, TreasureChestCatalog.RollRewardBracket(0.0005));
            Assert.AreEqual(TreasureChestRewardTier.Epic, TreasureChestCatalog.RollRewardBracket(0.005));
            Assert.AreEqual(TreasureChestRewardTier.Rare, TreasureChestCatalog.RollRewardBracket(0.03));
            Assert.AreEqual(TreasureChestRewardTier.Normal, TreasureChestCatalog.RollRewardBracket(0.15));
            Assert.AreEqual(TreasureChestRewardTier.CommonLoot, TreasureChestCatalog.RollRewardBracket(0.50));

            // 3. Simulação estatística de 50.000 aberturas validando distribuição real
            var rng = new Random(998877);
            int jp = 0, ep = 0, ra = 0, no = 0, co = 0;
            for (int i = 0; i < 50000; i++)
            {
                switch (TreasureChestCatalog.RollRewardBracket(rng.NextDouble()))
                {
                    case TreasureChestRewardTier.LegendaryJackpot: jp++; break;
                    case TreasureChestRewardTier.Epic: ep++; break;
                    case TreasureChestRewardTier.Rare: ra++; break;
                    case TreasureChestRewardTier.Normal: no++; break;
                    default: co++; break;
                }
            }
            Assert.That(jp, Is.InRange(20, 90), "0.1% de 50.000 ≈ 50 jackpots");
            Assert.That(ep, Is.InRange(350, 650), "1% de 50.000 ≈ 500 épicos");
            Assert.That(ra, Is.InRange(2200, 2800), "5% de 50.000 ≈ 2500 raros");
            Assert.That(no, Is.InRange(11800, 13200), "25% de 50.000 ≈ 12500 normais");
            Assert.That(co, Is.InRange(33500, 35500), "68.9% de 50.000 ≈ 34450 comuns");

            // 4. Abrir baú na sessão entrega ouro/pó/itens, bloqueia reabertura e persiste no Save/Load
            var session = new GameSession(7742);
            try
            {
                int goldBefore = session.Inventory.Gold;
                int dustBefore = session.CrystalDust;
                var openRes = session.TryOpenTreasureChest("chest_planet_terra_verde_01", out var chestData);
                Assert.IsTrue(openRes.Ok);
                Assert.IsNotNull(chestData);
                Assert.IsNotEmpty(chestData.DroppedItems);
                Assert.Greater(session.Inventory.Gold, goldBefore);
                Assert.Greater(session.CrystalDust, dustBefore);
                Assert.IsTrue(session.TreasureChests.IsOpened("chest_planet_terra_verde_01"));

                // Não permite abrir o mesmo baú 2x
                var secondTry = session.TryOpenTreasureChest("chest_planet_terra_verde_01", out _);
                Assert.IsFalse(secondTry.Ok);

                var repo = new LocalJsonSaveRepository();
                string json = repo.SerializeToJson(session);
                var restored = new GameSession(7742);
                try
                {
                    repo.DeserializeFromJson(restored, json);
                    Assert.IsTrue(restored.TreasureChests.IsOpened("chest_planet_terra_verde_01"));
                    Assert.AreEqual(1, restored.TreasureChests.TotalChestsOpened);
                }
                finally { restored.Dispose(); }
            }
            finally { session.Dispose(); }
        }
    }
}
