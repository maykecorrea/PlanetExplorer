using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    public class ExpandedPetsSystemTests
    {
        private static readonly string[] StarterPetIds =
        {
            "pet_partoralemao", "pet_pug", "pet_roundrover", "pet_spacesgip"
        };

        [Test]
        public void All64Pets_RegisteredWithUniqueIds_ProtectedFromSale_AndProperGemSlots()
        {
            Assert.AreEqual(60, ExpandedPetCatalog.AllSixtyNewPetIds.Length);
            Assert.AreEqual(64, PetPassiveEffectsSystem.Count, "4 iniciais + 60 novos = 64 passivas únicas de pet.");

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenPassives = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var sid in StarterPetIds)
            {
                var def = ItemCatalog.Get(sid);
                Assert.IsNotNull(def, $"Pet inicial ausente: {sid}");
                Assert.AreEqual(EquipmentSlot.Pet, def.EquipSlot);
                Assert.IsTrue(HistoricalItemRules.IsPet(def));
                Assert.IsFalse(HistoricalItemRules.CanSell(def));
                Assert.IsFalse(HistoricalItemRules.CanDiscard(def));
                Assert.IsFalse(HistoricalItemRules.CanListInShop(def));
                Assert.IsTrue(seenIds.Add(def.Id));
                var p = PetPassiveEffectsSystem.GetForPet(def.Id);
                Assert.IsNotNull(p, $"Pet inicial sem micro-passiva: {sid}");
                Assert.IsTrue(seenPassives.Add(p.PassiveId));
            }

            foreach (var id in ExpandedPetCatalog.AllSixtyNewPetIds)
            {
                var def = ItemCatalog.Get(id);
                Assert.IsNotNull(def, $"Pet ausente no ItemCatalog: {id}");
                Assert.AreEqual(EquipmentSlot.Pet, def.EquipSlot, id);
                Assert.AreEqual(ItemCategory.Equipment, def.Category, id);
                Assert.AreEqual(1, def.MaxStack, id);
                Assert.IsTrue(HistoricalItemRules.IsPet(def), id);
                Assert.IsFalse(HistoricalItemRules.CanSell(def), id);
                Assert.IsFalse(HistoricalItemRules.CanDiscard(def), id);
                Assert.IsFalse(HistoricalItemRules.CanListInShop(def), id);
                Assert.IsTrue(seenIds.Add(def.Id), $"ID duplicado: {id}");

                int expectedTier = (int)def.RarityTier;
                Assert.That(expectedTier, Is.InRange(1, 6), id);
                Assert.AreEqual(expectedTier - 1, def.GemSlots, $"GemSlots deve escalar 0..5 por tier em {id}");

                var passive = PetPassiveEffectsSystem.GetForPet(id);
                Assert.IsNotNull(passive, $"Passiva ausente para {id}");
                Assert.IsTrue(seenPassives.Add(passive.PassiveId), $"PassiveId duplicado em {id}");
                Assert.IsNotNull(PetCompanionController.ResolvePetDefinition(id), $"ResolvePetDefinition nulo para {id}");
            }
        }

        [Test]
        public void All60NewPets_Have2DIcons_3DFbxModels_AndPbrAlbedoMapsOnDisk()
        {
            string resRoot = Path.Combine(Application.dataPath, "Resources");
            foreach (var id in ExpandedPetCatalog.AllSixtyNewPetIds)
            {
                string iconPath = Path.Combine(resRoot, "Textures", "UI", "Items", id + ".png");
                string fbxPath = Path.Combine(resRoot, "Models", "Pets", id + ".fbx");
                string albedoPath = Path.Combine(resRoot, "Textures", "Pets", "PBR", id + "_albedo.png");

                Assert.IsTrue(File.Exists(iconPath), $"Ícone 2D ausente: {iconPath}");
                Assert.IsTrue(File.Exists(fbxPath), $"Modelo 3D FBX ausente: {fbxPath}");
                Assert.IsTrue(File.Exists(albedoPath), $"Albedo PBR ausente: {albedoPath}");
            }
        }

        [Test]
        public void PetPassives_ApplyToGearPassiveSummary_AndFFXICombatant_WithSafeCaps()
        {
            var unit = new CombatUnitState
            {
                UnitId = "hero_test_pet",
                Name = "Tester",
                IsPlayerTeam = true,
                BaseMaxHp = 1000,
                CurrentHp = 1000,
                EquippedPetId = "pet_t6_borboleta_anu"
            };
            var gear = GearPassiveEffectsEngine.Evaluate(unit);
            Assert.IsTrue(gear.StartsWithHaste);
            Assert.IsTrue(gear.ImmuneSlowOrStop);
            Assert.GreaterOrEqual(gear.CooldownReductionPercent, 0.14f);
            Assert.GreaterOrEqual(gear.PhysicalDamageBonusPercent, 0.18f);
            Assert.GreaterOrEqual(gear.MagicalDamageBonusPercent, 0.18f);

            var ffxi = new FFXICombatant
            {
                UnitId = unit.UnitId,
                Name = unit.Name,
                IsPlayerTeam = unit.IsPlayerTeam
            };
            ffxi.SyncFromCombatUnit(unit);
            Assert.AreEqual("pet_t6_borboleta_anu", ffxi.EquippedPetId);
            ffxi.StartSkillCooldown("skill_test", 10f);
            Assert.Less(ffxi.GetSkillCooldown("skill_test"), 9.0f, "CDR do pet deve reduzir recarga no combate em tempo real.");

            // Verifica teto rígido
            var capped = new GearPassiveSummary { CooldownReductionPercent = 0.50f, AllDamageTakenMult = 0.45f };
            PetPassiveEffectsSystem.ApplyToGearPassives("pet_t6_borboleta_anu", capped);
            Assert.LessOrEqual(capped.CooldownReductionPercent, PetPassiveEffectsSystem.MaxCdr + 1e-4f);
            PetPassiveEffectsSystem.ApplyToGearPassives("pet_t6_egide_arquiteto", capped);
            Assert.GreaterOrEqual(capped.AllDamageTakenMult, PetPassiveEffectsSystem.MaxDamageTakenMultFloor - 1e-4f);
        }

        [Test]
        public void ExpandedPetRoster_PreservesFourStarterRosterCount_AndResolvesAllSixty()
        {
            Assert.AreEqual(4, PetCompanionController.Roster.Length);
            Assert.AreEqual(60, PetCompanionExpandedRoster.All.Length);
        }
    }
}
