using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Tests
{
    /// <summary>t670u: equipamento dos monstros — Nv.1 sem equipamento, Nv.2+ com chance sensata, General/Boss garantidos.</summary>
    public class MonsterEquipmentDropRulesTests
    {
        private const int Trials = 6000;

        private static int CountWithEquipment(string species, int level, MonsterCombatRank? rank, int seed, out int totalPieces)
        {
            var rng = new Random(seed);
            int hits = 0;
            totalPieces = 0;
            for (int i = 0; i < Trials; i++)
            {
                var drops = MonsterBestiaryCodex.RollMonsterDrops(species, rng, 1f, level, rank);
                int eq = 0;
                foreach (var d in drops) if (MonsterEquipmentDropRules.IsEquipmentItem(d.ItemId)) eq++;
                if (eq > 0) hits++;
                totalPieces += eq;
            }
            return hits;
        }

        [Test]
        public void Level1_Soldier_NeverDropsEquipment_ButStillDropsConsumablesOrMaterials()
        {
            foreach (var sp in new[] { "khardun_scout_weak", "khardun_lava_crab", "vaelmora_slimeacidocomum" })
            {
                int hits = CountWithEquipment(sp, 1, null, 11, out _);
                Assert.AreEqual(0, hits, sp + " Nv.1 não deve dropar equipamento");
            }
            var rng = new Random(5);
            int any = 0;
            for (int i = 0; i < 200; i++)
                if (MonsterBestiaryCodex.RollMonsterDrops("khardun_scout_weak", rng, 1f, 1, null).Count > 0) any++;
            Assert.Greater(any, 100, "Nv.1 ainda dropa materiais/consumíveis");
        }

        [Test]
        public void Level2Plus_Soldier_DropsEquipmentAtSensibleRate_AndScalesWithLevel()
        {
            int lv2 = CountWithEquipment("khardun_scout_strong", 2, null, 21, out _);
            int lv5 = CountWithEquipment("khardun_scout_strong", 5, null, 22, out _);
            float r2 = lv2 / (float)Trials;
            float r5 = lv5 / (float)Trials;
            Assert.That(r2, Is.InRange(0.12f, 0.20f), "Nv.2 ~16%");
            Assert.That(r5, Is.InRange(0.17f, 0.27f), "Nv.5 ~20%");
            Assert.Greater(r5, r2, "chance cresce com o nível");
            Assert.LessOrEqual(MonsterEquipmentDropRules.ComputeEquipmentDropChance(99, MonsterCombatRank.Soldier), 0.45f, "nunca inunda");
        }

        [Test]
        public void KharDun_CommonSpecies_Level2_DropEquipmentFromOwnTable()
        {
            var rng = new Random(33);
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in MonsterBestiaryCodex.GetMonster("khardun_scout_strong").Drops)
                if (MonsterEquipmentDropRules.IsEquipmentItem(d.ItemId)) allowed.Add(d.ItemId);
            int seen = 0;
            for (int i = 0; i < 3000; i++)
                foreach (var d in MonsterBestiaryCodex.RollMonsterDrops("khardun_scout_strong", rng, 1f, 3, null))
                    if (MonsterEquipmentDropRules.IsEquipmentItem(d.ItemId)) { seen++; Assert.IsTrue(allowed.Contains(d.ItemId), d.ItemId); }
            Assert.Greater(seen, 300);
        }

        [Test]
        public void General_AlwaysDropsEquipment_Boss_AlwaysDropsAtLeastTwo_AndAverageMoreThanGeneral()
        {
            int gHits = CountWithEquipment("monster_colosso_pedra_general", 4, null, 41, out int gPieces);
            int bHits = CountWithEquipment("khardun_crust_devourer", 8, null, 42, out int bPieces);
            Assert.AreEqual(Trials, gHits, "General sempre dropa");
            Assert.AreEqual(Trials, bHits, "Boss sempre dropa");
            Assert.Less(gPieces / (float)Trials, 1.45f, "General: ~1.3 peças, sem inundar");
            Assert.Greater(bPieces, gPieces, "Boss dropa mais que General");
            Assert.GreaterOrEqual(bPieces / (float)Trials, 2.5f, "Boss dropa múltiplos equipamentos variados por abate");
            Assert.Less(bPieces / (float)Trials, 5.5f, "Boss não inunda com dezenas de peças");
        }

        [Test]
        public void BossDrops_AreTrulyRandomizedCompleteAndNeverStuckOnSingleArmor()
        {
            MonsterBestiaryCodex.EnsureInitialized();
            var rng = new Random(20261217);
            const int kills = 120;

            var distinctEquipment = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var distinctSlots = new HashSet<EquipmentSlot>();
            var itemCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int totalEqDrops = 0;
            int gemDrops = 0;
            int bossUniqueDrops = 0;

            for (int i = 0; i < kills; i++)
            {
                var drops = MonsterBestiaryCodex.RollMonsterDrops("khardun_crust_devourer", rng, 1.0f, 8, MonsterCombatRank.UniqueBoss);
                Assert.GreaterOrEqual(drops.Count, 3, "Boss deve dropar múltiplos itens (materiais/gemas/equipamentos).");
                var perKill = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int eqThisKill = 0;

                foreach (var d in drops)
                {
                    Assert.IsTrue(perKill.Add(d.ItemId), "Drop duplicado na mesma morte do Boss: " + d.ItemId);
                    var def = ItemCatalog.Get(d.ItemId);
                    Assert.IsNotNull(def, "Item inválido: " + d.ItemId);
                    if (GemSocketManager.IsGem(def)) gemDrops++;
                    if (BossUniqueItemRules.IsBossExclusive(def)) bossUniqueDrops++;
                    if (def.Category == ItemCategory.Equipment)
                    {
                        eqThisKill++;
                        totalEqDrops++;
                        distinctEquipment.Add(def.Id);
                        distinctSlots.Add(def.EquipSlot);
                        itemCounts[def.Id] = itemCounts.TryGetValue(def.Id, out int c) ? c + 1 : 1;
                    }
                }
                Assert.GreaterOrEqual(eqThisKill, 2, "Chefe deve sempre dropar pelo menos 2 equipamentos distintos.");
            }

            Assert.GreaterOrEqual(distinctEquipment.Count, 30, "Khar-Dûn Boss deve sortear amplamente entre dezenas de equipamentos diferentes.");
            Assert.GreaterOrEqual(distinctSlots.Count, 6, "Drops do Boss devem cobrir Armas, Escudos, Armaduras, Elmos, Luvas, Calças, Botas, Anéis e Colares.");
            Assert.GreaterOrEqual(gemDrops, kills, "Boss deve dropar ao menos 1 Gema por abate.");
            Assert.Greater(bossUniqueDrops, 0, "Boss deve conseguir dropar itens ÚNICO DE CHEFE.");

            // Nenhuma armadura isolada (ex.: eq_t3_hv_basalto) pode dominar os drops do Boss!
            int basaltoCount = itemCounts.TryGetValue("eq_t3_hv_basalto", out int bc) ? bc : 0;
            Assert.Less(basaltoCount / (float)totalEqDrops, 0.12f,
                $"Armadura eq_t3_hv_basalto não pode monopolizar os drops do Boss ({basaltoCount}/{totalEqDrops}).");
        }

        [Test]
        public void VaelMoraSpeciesWithoutBestiaryEntry_StillDropEquipment_FromGlobalPool_EliteGuaranteed()
        {
            Assert.IsNull(MonsterBestiaryCodex.GetMonster("vaelmora_slimeacidocomum"), "pré-condição: espécie sem entrada");
            int soldier = CountWithEquipment("vaelmora_slimeacidocomum", 14, MonsterCombatRank.Soldier, 51, out _);
            int elite = CountWithEquipment("vaelmora_slimedivisormeduso", 17, MonsterCombatRank.General, 52, out _);
            Assert.That(soldier / (float)Trials, Is.InRange(0.18f, 0.32f));
            Assert.AreEqual(Trials, elite);
        }

        [Test]
        public void AllDroppedEquipment_ExistsInCatalog_HasThumbnail_AndNoDuplicatesInOneKill()
        {
            var rng = new Random(77);
            string[] species = { "khardun_scout_weak", "khardun_scout_strong", "khardun_lava_crab", "cavern_stone_monster", "khardun_crust_devourer", "vaelmora_slimeacidocomum" };
            foreach (var sp in species)
            {
                for (int i = 0; i < 1500; i++)
                {
                    var drops = MonsterBestiaryCodex.RollMonsterDrops(sp, rng, 1f, 4, sp.StartsWith("khardun_crust") ? MonsterCombatRank.UniqueBoss : (MonsterCombatRank?)null);
                    var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var d in drops)
                    {
                        var def = ItemCatalog.Get(d.ItemId);
                        Assert.IsNotNull(def, "item inexistente no catálogo: " + d.ItemId);
                        Assert.GreaterOrEqual(d.Quantity, 1);
                        Assert.IsTrue(ids.Add(d.ItemId), "item repetido na mesma morte: " + d.ItemId);
                        if (def.Category == ItemCategory.Equipment)
                            Assert.IsFalse(string.IsNullOrEmpty(def.ThumbnailResourcePath), "sem ícone: " + d.ItemId);
                    }
                }
            }
        }

        [Test]
        public void GlobalPool_EveryTierHasValidEquipment_AndRarityScalesWithLevel()
        {
            for (int t = 1; t <= 6; t++)
            {
                var pool = MonsterEquipmentDropRules.GetGlobalPool(t);
                Assert.Greater(pool.Count, 0, "pool vazio no tier " + t);
                foreach (var id in pool) Assert.IsTrue(MonsterEquipmentDropRules.IsEquipmentItem(id), id);
            }
            Assert.AreEqual(1, MonsterEquipmentDropRules.ResolveTierForLevel(2));
            Assert.Less(MonsterEquipmentDropRules.ResolveTierForLevel(10), MonsterEquipmentDropRules.ResolveTierForLevel(30));
            Assert.Less(MonsterEquipmentDropRules.ResolveTierForLevel(30), MonsterEquipmentDropRules.ResolveTierForLevel(95));
        }

        [Test]
        public void LegacyOverload_WithoutLevel_KeepsOldBehavior()
        {
            var rng = new Random(9);
            int equipHits = 0;
            for (int i = 0; i < 4000; i++)
                foreach (var d in MonsterBestiaryCodex.RollMonsterDrops("khardun_scout_weak", rng, 1f))
                    if (MonsterEquipmentDropRules.IsEquipmentItem(d.ItemId)) equipHits++;
            Assert.Greater(equipHits, 0);
            Assert.AreEqual(0, MonsterBestiaryCodex.RollMonsterDrops("espécie_inexistente", rng, 1f).Count);
        }
    }
}
