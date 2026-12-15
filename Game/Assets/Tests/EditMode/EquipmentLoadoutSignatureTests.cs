using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests
{
    /// <summary>Visual 3D == equipamento real: qualquer remoção/troca (morte, desequipar, set) muda a assinatura e exige re-sync.</summary>
    public sealed class EquipmentLoadoutSignatureTests
    {
        private static CombatUnitState Hero() => new CombatUnitState { UnitId = "hero", Name = "hero", IsPlayerTeam = true };

        [Test]
        public void NullUnit_HasEmptySignature_AndNeverNeedsResyncAgainstEmpty()
        {
            Assert.AreEqual(string.Empty, EquipmentLoadoutSignature.Compute(null));
            Assert.IsFalse(EquipmentLoadoutSignature.NeedsVisualResync(null, null));
        }

        [Test]
        public void SameLoadout_SameSignature_DifferentInstances()
        {
            var a = Hero(); var b = Hero();
            a.EquippedWeaponId = "w1m_t1_lamina_titanio"; b.EquippedWeaponId = "w1m_t1_lamina_titanio";
            Assert.AreEqual(EquipmentLoadoutSignature.Compute(a), EquipmentLoadoutSignature.Compute(b));
            Assert.IsFalse(EquipmentLoadoutSignature.NeedsVisualResync(EquipmentLoadoutSignature.Compute(a), b), "instância nova com o mesmo loadout não re-monta");
        }

        [Test]
        public void ItemLostOnDeathRewind_WeaponGone_NeedsResync()
        {
            var u = Hero();
            u.EquippedWeaponId = "wpn_espada_do_destino";
            string shown = EquipmentLoadoutSignature.Compute(u); // o que o 3D desenhou (espada na mão)
            u.EquippedWeaponId = null;                           // o rewind restaurou o checkpoint sem a espada
            Assert.IsTrue(EquipmentLoadoutSignature.NeedsVisualResync(shown, u));
            Assert.IsFalse(EquipmentLoadoutSignature.NeedsVisualResync(EquipmentLoadoutSignature.Compute(u), u), "depois do re-sync fica em paz");
        }

        [Test]
        public void EveryVisualSlot_ChangeIsDetected()
        {
            foreach (var slot in EquipmentManager.CharacterArmorAndAccessorySlots)
            {
                var u = Hero();
                string empty = EquipmentLoadoutSignature.Compute(u);
                EquipmentManager.SetEquippedItemId(u, slot, "item_teste_" + slot);
                Assert.AreNotEqual(empty, EquipmentLoadoutSignature.Compute(u), "slot " + slot + " não entrou na assinatura");
                Assert.IsTrue(EquipmentLoadoutSignature.NeedsVisualResync(empty, u), slot.ToString());
            }
        }

        [Test]
        public void SwapSameSlot_ChangesSignature()
        {
            var u = Hero();
            u.EquippedWeaponId = "a";
            string a = EquipmentLoadoutSignature.Compute(u);
            u.EquippedWeaponId = "b";
            Assert.IsTrue(EquipmentLoadoutSignature.NeedsVisualResync(a, u));
        }

        [Test]
        public void EmptyAndNullIds_AreEquivalent()
        {
            var a = Hero(); a.EquippedShieldOrOffhandId = "";
            var b = Hero(); b.EquippedShieldOrOffhandId = null;
            Assert.AreEqual(EquipmentLoadoutSignature.Compute(a), EquipmentLoadoutSignature.Compute(b));
        }
    }
}
