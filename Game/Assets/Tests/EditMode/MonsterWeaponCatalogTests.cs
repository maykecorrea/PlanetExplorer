using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Tests.EditMode
{
    public class MonsterWeaponCatalogTests
    {
        [Test]
        public void MinArmedLevel_IsOne()
        {
            Assert.AreEqual(1, MonsterWeaponCatalog.MinArmedLevel);
        }

        [Test]
        public void AllLevelsOneAndAbove_CompatibleHumanoidsAreArmed()
        {
            string[] samples =
            {
                "khardun_scout_weak", "khardun_scout_strong", "cavern_stone_monster",
                "monster_colosso_pedra_general", "monster_abyssal_paladin", "tide_weaver", "rift_corsair_raider"
            };
            for (int lv = 1; lv <= 5; lv++)
            {
                foreach (var id in samples)
                {
                    Assert.IsTrue(MonsterWeaponCatalog.ShouldWieldWeapon(id, lv),
                        $"{id} Nv.{lv} deveria estar armado.");
                    Assert.IsTrue(MonsterWeaponCatalog.TryGetLoadout(id, lv, out var lo) && lo.Weapon != null,
                        $"{id} Nv.{lv} precisa receber loadout armado.");
                }
            }
        }

        [Test]
        public void InstanceVariantRotation_DistributesAllEightWeaponsAcrossHumanoidSpawns()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < MonsterWeaponCatalog.AllWeaponIds.Length; i++)
            {
                Assert.IsTrue(MonsterWeaponCatalog.TryGetLoadoutForInstance("khardun_scout_weak", 1, i, out var lo) && lo.Weapon != null);
                seen.Add(lo.WeaponId);
            }
            Assert.AreEqual(8, seen.Count, "Todas as 8 armas (incluindo o par de adagas A/B) devem aparecer nos humanoides de Khar-Dûn.");
            Assert.IsFalse(MonsterWeaponCatalog.TryGetLoadoutForInstance("khardun_lava_crab", 10, 0, out _),
                "Bestas/caranguejos sem mãos continuam sem arma.");
        }

        [Test]
        public void LevelFourAndAbove_CompatibleHumanoidsAreArmed()
        {
            foreach (var kv in MonsterWeaponCatalog.SpeciesPrimaryWeapon)
            {
                Assert.IsTrue(MonsterWeaponCatalog.ShouldWieldWeapon(kv.Key, 4), kv.Key + " Nv.4 deveria estar armado.");
                Assert.IsTrue(MonsterWeaponCatalog.TryGetLoadout(kv.Key, 4, out var lo) && lo.Weapon != null, kv.Key);
                Assert.AreEqual(kv.Value, lo.WeaponId);
            }
        }

        [Test]
        public void NonHumanoidOrBeastSpecies_NeverReceiveHandheldWeapons()
        {
            string[] beasts =
            {
                "khardun_lava_crab", "khardun_crust_devourer", "monster_devorador_crosta", "monster_besta_crosta",
                "crystal_crab", "void_beetle", "magma_stalker", "monster_mechanical_dragon", "monster_abyssal_eye",
                "slime_sprout", "ferrum_slag_hound", "mecha_bee_sentinel", "dune_photon_scorpion"
            };
            foreach (var id in beasts)
            {
                Assert.IsFalse(MonsterWeaponCatalog.IsHumanoidCompatible(id), id + " não tem mãos para arma.");
                Assert.IsFalse(MonsterWeaponCatalog.ShouldWieldWeapon(id, 99), id + " Nv.99 ainda sem arma de mão.");
            }
        }

        [Test]
        public void EveryBestiaryHumanoidWithMaxLevelAtLeastFour_HasAPrimaryWeapon()
        {
            MonsterBestiaryCodex.EnsureInitialized();
            var missing = new List<string>();
            foreach (var m in MonsterBestiaryCodex.AllMonsters)
            {
                if (m == null || m.MaxLevel < MonsterWeaponCatalog.MinArmedLevel) continue;
                if (!IsExpectedHumanoid(m.SpeciesId)) continue;
                if (!MonsterWeaponCatalog.IsHumanoidCompatible(m.SpeciesId))
                    missing.Add($"{m.SpeciesId} ({m.Name}, Lv.{m.MinLevel}–{m.MaxLevel})");
            }
            Assert.IsEmpty(missing, "Humanoides de Nv.4+ sem arma: " + string.Join(", ", missing));
        }

        [Test]
        public void EachWeapon_HasComboDefendDodgeAndTwoSkills_AndAtLeastOneSpecies()
        {
            int count = 0;
            foreach (var w in MonsterWeaponCatalog.AllWeapons)
            {
                count++;
                Assert.IsFalse(string.IsNullOrEmpty(w.WeaponId));
                Assert.IsFalse(string.IsNullOrEmpty(w.ResourcePath));
                Assert.IsTrue(w.ComboMoveIds != null && w.ComboMoveIds.Length >= 3, w.WeaponId + " precisa de combo de 3 golpes.");
                Assert.Greater(w.BlockChance, 0f, w.WeaponId);
                Assert.Greater(w.DodgeChance, 0f, w.WeaponId);
                Assert.Greater(w.BlockDamageFactor, 0f);
                Assert.Less(w.BlockDamageFactor, 1f);
                Assert.IsTrue(w.Skills != null && w.Skills.Length == 2, w.WeaponId + " precisa de 2 skills.");
                foreach (var sk in w.Skills)
                {
                    Assert.IsFalse(string.IsNullOrEmpty(sk.SkillId));
                    Assert.IsFalse(string.IsNullOrEmpty(sk.DisplayName));
                    Assert.Greater(sk.TelegraphSeconds, 0.1f);
                    Assert.Greater(sk.TelegraphRadius, 0.4f);
                    Assert.Greater(sk.CooldownSeconds, 1f);
                    Assert.Greater(sk.DamageMultiplier, 1f);
                    Assert.IsFalse(string.IsNullOrEmpty(sk.TelegraphKind));
                }
                if (w.Hold == MonsterWeaponHold.DualWield)
                    Assert.IsFalse(string.IsNullOrEmpty(w.OffHandResourcePath), "Par de adagas precisa da malha B.");
                int users = 0;
                foreach (var _ in MonsterWeaponCatalog.SpeciesForWeapon(w.WeaponId)) users++;
                Assert.Greater(users, 0, w.WeaponId + " precisa de pelo menos uma espécie.");
            }
            Assert.AreEqual(8, count, "São 8 armas (o par de adagas conta como uma).");
        }

        [Test]
        public void DualDaggers_UseBothHandMeshes()
        {
            Assert.IsTrue(MonsterWeaponCatalog.TryGetWeapon(MonsterWeaponCatalog.DualDaggersId, out var w));
            Assert.AreEqual(MonsterWeaponHold.DualWield, w.Hold);
            StringAssert.Contains(MonsterWeaponCatalog.DaggerAId, w.ResourcePath);
            StringAssert.Contains(MonsterWeaponCatalog.DaggerBId, w.OffHandResourcePath);
        }

        [Test]
        public void EnemyPersistence_NeverLeashesByDistance_AndOnlyStopsIfHeroLeavesOrDies()
        {
            Assert.IsTrue(EnemyPersistenceRules.NeverGivesUp);
            Assert.IsFalse(EnemyPersistenceRules.ShouldLeashByDistance(0f, 22f));
            Assert.IsFalse(EnemyPersistenceRules.ShouldLeashByDistance(1000f, 22f));
            Assert.IsFalse(EnemyPersistenceRules.ShouldAbandonPursuit(false, false));
            Assert.IsTrue(EnemyPersistenceRules.ShouldAbandonPursuit(true, false));
            Assert.IsTrue(EnemyPersistenceRules.ShouldAbandonPursuit(false, true));
        }

        private static bool IsExpectedHumanoid(string speciesId)
        {
            // Espécies que o catálogo de nascimento marca como HumanoidClaw, mais paladino (mãos) e ceifador (foices).
            switch (speciesId)
            {
                case "khardun_scout_weak":
                case "khardun_scout_strong":
                case "cavern_stone_monster":
                case "monster_colosso_pedra_general":
                case "shroom_warden_alpha":
                case "tide_weaver":
                case "ferrum_rail_trooper":
                case "ferrum_iron_general":
                case "monster_abyssal_paladin":
                case "rift_corsair_raider":
                case "rift_chrono_golem":
                case "rift_dimensional_reaper":
                case "eclipse_hollow_knight":
                case "eclipse_shadow_inquisitor":
                case "eclipse_umbral_warden":
                case "anu_fractured_titan":
                case "anu_twilight_herald":
                    return true;
                default:
                    return false;
            }
        }
    }
}
