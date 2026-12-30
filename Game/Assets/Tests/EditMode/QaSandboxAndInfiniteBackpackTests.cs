using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Quests;

namespace PlanetDiscover.Tests.EditMode
{
    public class QaSandboxAndInfiniteBackpackTests
    {
        [Test]
        public void InfiniteBackpack_AllowsAllWeaponsAndArmorsWithoutOverflowOrWeightReject()
        {
            var inv = new InventorySystem { InfiniteBackpack = true };
            var ids = QaSandboxAccountGrantRules.GetAllQaEquipmentItemIds();
            Assert.Greater(ids.Count, 80, "Catálogo oficial deve conter mais de 80 armas/escudos/armaduras para exercitar expansão além de 10x8.");

            for (int i = 0; i < ids.Count; i++)
            {
                bool added = inv.TryAddItemWithReason(ids[i], 1, out var reason);
                Assert.IsTrue(added, $"InfiniteBackpack não deveria rejeitar {ids[i]} (motivo: {reason}).");
                Assert.AreEqual(InventoryRejectReason.None, reason);
            }

            inv.EnsureGridSynchronized();
            Assert.AreEqual(0, inv.OverflowMailbox.Count, "InfiniteBackpack não pode mandar itens para OverflowMailbox.");
            int nonHistoricalExpected = 0;
            for (int i = 0; i < ids.Count; i++)
            {
                Assert.AreEqual(1, inv.GetCount(ids[i]), $"Item '{ids[i]}' deve existir exatamente 1x.");
                if (!InventorySystem.IsHistoricalItem(ids[i]))
                    nonHistoricalExpected++;
            }
            Assert.AreEqual(nonHistoricalExpected, inv.Stacks.Count);
            Assert.AreEqual(nonHistoricalExpected, inv.GridPlacements.Count);
            Assert.AreEqual(ids.Count, inv.Stacks.Count + inv.HistoricalStacks.Count);
            Assert.Greater(inv.EffectiveGridRows, InventorySystem.GridRows, "EffectiveGridRows deve expandir além das 8 linhas padrão.");
        }

        [Test]
        public void StandardBackpack_PreservesWeightAndGridLimitsWhenInfiniteDisabled()
        {
            var inv = new InventorySystem(10f) { InfiniteBackpack = false, MaxSlots = 48 };
            Assert.AreEqual(InventorySystem.GridRows, inv.EffectiveGridRows);

            var ids = QaSandboxAccountGrantRules.GetAllQaEquipmentItemIds();
            int addedCount = 0;
            bool rejectedAtLeastOnce = false;
            for (int i = 0; i < ids.Count; i++)
            {
                if (inv.TryAddItemWithReason(ids[i], 1, out var reason))
                    addedCount++;
                else if (reason == InventoryRejectReason.WeightExceeded || reason == InventoryRejectReason.GridFull)
                    rejectedAtLeastOnce = true;
            }

            Assert.IsTrue(rejectedAtLeastOnce, "Modo padrão deve continuar respeitando limite de peso/grade 10x8.");
            Assert.Less(addedCount, ids.Count);
        }

        [Test]
        public void QaEquipmentFilter_IncludesWeaponsShieldsAndArmors_ExcludesPotionsJewelryAndGems()
        {
            var ids = QaSandboxAccountGrantRules.GetAllQaEquipmentItemIds();
            Assert.Greater(ids.Count, 50);

            bool hasWeapon = false;
            bool hasArmor = false;
            bool hasShield = false;

            for (int i = 0; i < ids.Count; i++)
            {
                var def = ItemCatalog.Get(ids[i]);
                Assert.IsNotNull(def);
                Assert.AreEqual(ItemCategory.Equipment, def.Category, $"{def.Id} deve ser ItemCategory.Equipment.");
                Assert.IsFalse(def.IsMedicalSupply, $"{def.Id} não pode ser suprimento médico/poção.");
                Assert.IsFalse(GemSocketManager.IsGem(def.Id), $"{def.Id} não pode ser gema.");
                Assert.AreNotEqual(EquipmentSlot.Necklace, def.EquipSlot);
                Assert.AreNotEqual(EquipmentSlot.Ring, def.EquipSlot);
                Assert.AreNotEqual(EquipmentSlot.Ring2, def.EquipSlot);
                Assert.AreNotEqual(EquipmentSlot.Accessory, def.EquipSlot);
                Assert.AreNotEqual(EquipmentSlot.Pet, def.EquipSlot);
                Assert.AreNotEqual(EquipmentSlot.Backpack, def.EquipSlot);
                Assert.AreNotEqual(EquipmentSlot.ShipWeapon, def.EquipSlot);
                Assert.AreNotEqual(EquipmentSlot.ShipArmor, def.EquipSlot);
                Assert.AreNotEqual(EquipmentSlot.ShipModule, def.EquipSlot);
                Assert.AreNotEqual(EquipmentSlot.ShipRegenAi, def.EquipSlot);

                if (def.EquipSlot == EquipmentSlot.Weapon) hasWeapon = true;
                if (def.EquipSlot == EquipmentSlot.Armor) hasArmor = true;
                if (def.EquipSlot == EquipmentSlot.Shield) hasShield = true;
            }

            Assert.IsTrue(hasWeapon, "Filtro QA deve incluir armas.");
            Assert.IsTrue(hasArmor, "Filtro QA deve incluir armaduras.");
            Assert.IsTrue(hasShield, "Filtro QA deve incluir escudos.");
        }

        [Test]
        public void ApplyQaSandboxGrant_UnlocksAllClassesGrantsAllEquipmentAnd9999999Resources_Idempotently()
        {
            var inv = new InventorySystem();
            var sideQuests = new SideQuestProgressState();
            var hero = new CombatUnitState
            {
                UnitId = "hero",
                Name = "TestHero",
                IsPlayerTeam = true,
                ActiveJob = JobType.Colonist,
                Level = 1
            };
            var squad = new List<CombatUnitState> { hero };

            var first = QaSandboxAccountGrantRules.ApplyQaSandboxGrant(inv, sideQuests, squad);

            Assert.IsTrue(inv.InfiniteBackpack);
            Assert.GreaterOrEqual(inv.Gold, QaSandboxAccountGrantRules.QaGrantAmount);
            Assert.GreaterOrEqual(hero.UnspentAttributePoints, QaSandboxAccountGrantRules.QaGrantAmount);
            Assert.GreaterOrEqual(hero.JobPoints, QaSandboxAccountGrantRules.QaGrantAmount);
            Assert.AreEqual(0, inv.OverflowMailbox.Count);
            Assert.AreEqual(first.TotalEquipmentCatalogCount, first.EquipmentAdded);

            // Todas as 22 classes Arcana + Arconte do Éter devem estar desbloqueadas
            var allClasses = QaSandboxAccountGrantRules.GetAllUnlockableArcanaClassIds();
            Assert.GreaterOrEqual(allClasses.Count, 23);
            for (int i = 0; i < allClasses.Count; i++)
            {
                Assert.IsTrue(sideQuests.IsClassUnlocked(allClasses[i]), $"Classe {allClasses[i]} não foi desbloqueada.");
                var eval = ArcanaProfessionCatalog.EvaluateUnlock(allClasses[i], sideQuests, hero, currentChapterIndex: 0);
                Assert.IsTrue(eval.IsUnlocked, $"ArcanaProfessionCatalog.EvaluateUnlock falhou para {allClasses[i]}.");
            }

            // Todos os JobType devem ter 9.999.999 AvailableJp e estar desbloqueados
            var allJobs = (JobType[])Enum.GetValues(typeof(JobType));
            for (int j = 0; j < allJobs.Length; j++)
            {
                var prog = hero.GetOrCreateJobProgress(allJobs[j]);
                Assert.GreaterOrEqual(prog.AvailableJp, QaSandboxAccountGrantRules.QaGrantAmount);
                Assert.IsTrue(hero.StudiedUnlockedJobs.Contains(allJobs[j]));
            }

            // Segunda chamada deve ser idempotente (não duplicar equipamentos)
            var second = QaSandboxAccountGrantRules.ApplyQaSandboxGrant(inv, sideQuests, squad);
            Assert.AreEqual(0, second.EquipmentAdded);
            Assert.AreEqual(0, second.ClassesUnlocked);
            Assert.AreEqual(first.TotalEquipmentCatalogCount, inv.Stacks.Count + inv.HistoricalStacks.Count);
        }

        [Test]
        public void IsQaTesterEmail_MatchesCaseInsensitiveTrimmedOnly()
        {
            Assert.IsTrue(QaSandboxAccountGrantRules.IsQaTesterEmail("2@gmail.com"));
            Assert.IsTrue(QaSandboxAccountGrantRules.IsQaTesterEmail("  2@GMAIL.COM "));
            Assert.IsFalse(QaSandboxAccountGrantRules.IsQaTesterEmail("other@gmail.com"));
            Assert.IsFalse(QaSandboxAccountGrantRules.IsQaTesterEmail(""));
            Assert.IsFalse(QaSandboxAccountGrantRules.IsQaTesterEmail(null));
        }
    }
}
