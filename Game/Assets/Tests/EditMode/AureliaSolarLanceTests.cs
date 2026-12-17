using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Garante que Aurelia / Angelica Solis (Paladina Solar) empunha sua Arma Única de 2 Mãos
    /// (Lança Solar de Solis — wpn_leg_paladina_solar), sem escudo na mão esquerda, com biomecânica de Lança/Polearm.
    /// </summary>
    public class AureliaSolarLanceTests
    {
        [Test]
        public void AureliaUniqueSolarLance_IsTwoHandedUniqueMeleeLance_WithLanceDisplayName()
        {
            var def = ItemCatalog.Get(GameSession.AureliaUniqueLanceItemId);
            Assert.IsNotNull(def, "Arma única wpn_leg_paladina_solar deve existir no ItemCatalog.");
            Assert.AreEqual(EquipmentRarityTier.Unique, def.RarityTier);
            Assert.AreEqual("paladina_solar", def.OwnerHeroOrClassId);
            Assert.IsTrue(def.IsTwoHanded, "Lança Solar de Aurelia deve ser de 2 mãos.");
            Assert.AreEqual(WeaponCombatCategory.TwoHandMelee, def.WeaponCategory);
            Assert.IsTrue(EquipmentManager.IsTwoHandedItem(def));
            Assert.IsTrue(EquipmentManager.OccupiesBothHands(def));
            Assert.IsFalse(EquipmentManager.IsOneHandWeapon(def));
            Assert.AreEqual("Lança", BlacksmithEnchantAndDismantleSystem.GetWeaponKindDisplayName(def.WeaponKind, def));
            Assert.AreEqual("Models/Weapons/wpn_leg_paladina_solar", def.ResourceModelPath);

            var attack = WeaponBasicAttackDynamics.ResolveForItem(def);
            Assert.IsFalse(attack.IsRanged, "Lança Solar de 2 Mãos deve atacar corpo-a-corpo com alcance estendido.");
            Assert.GreaterOrEqual(attack.ReachMeters, 3.0f, "Lança de 2 Mãos deve ter alcance estendido >= 3.0m.");
        }

        [Test]
        public void AureliaDefaultLoadout_AndAliases_MountSolarLanceWithNoShield_AndPolearmMotionStyle()
        {
            string[] aliases = { "paladina_solar", "angelica_solis", "party_angelica", "aurelia", "aurelia_solis", "party_aurelia", "party_aurelia_solis" };
            foreach (var alias in aliases)
            {
                CharacterWeaponAttachmentController.ResolveDefaultLoadoutForProfile(
                    alias, out string mainPath, out string offPath, out bool dualWield);

                Assert.AreEqual("Models/Weapons/wpn_leg_paladina_solar", mainPath, $"Alias '{alias}' deve resolver a Lança Solar única.");
                Assert.IsNull(offPath, $"Alias '{alias}' usa Lança de 2 Mãos e não pode ter escudo na mão esquerda.");
                Assert.IsFalse(dualWield, $"Alias '{alias}' não deve usar dual-wield espelhado.");
            }

            Assert.AreEqual(
                WeaponMotionStyle.TridentOrPolearm,
                WeaponMotionStyleCatalog.ResolveStyleForWeapon("Models/Weapons/wpn_leg_paladina_solar", hasOffhandShield: false),
                "Lança Solar deve usar estilo biomecânico TridentOrPolearm.");
            Assert.AreEqual(
                IdleWeaponFamily.Pole,
                CharacterIdlePersonalityCatalog.ClassifyWeapon("Models/Weapons/wpn_leg_paladina_solar"),
                "Lança Solar deve ser classificada como haste (Pole) no idle.");
            Assert.IsNotNull(Resources.Load<GameObject>("Models/Weapons/wpn_leg_paladina_solar"));
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/UI/Items/wpn_leg_paladina_solar"));
        }

        [Test]
        public void EnsureAureliaUniqueSolarLance_EquipsLance_AndUnequipsLegacyShieldToInventory()
        {
            var session = new GameSession();
            var aurelia = new CombatUnitState
            {
                UnitId = "party_aurelia",
                Name = "Aurelia Solis",
                ArcanaClassId = "paladina_solar",
                EquippedWeaponId = null,
                EquippedShieldOrOffhandId = "esc_t4_sarcofago_farao"
            };
            session.PlayerSquad.Add(aurelia);

            session.EnsureAureliaUniqueSolarLance(aurelia);

            Assert.AreEqual(GameSession.AureliaUniqueLanceItemId, aurelia.EquippedWeaponId);
            Assert.IsNull(aurelia.EquippedShieldOrOffhandId, "Escudo legado deve ser removido da mão esquerda ao equipar a Lança Solar de 2 Mãos.");
            Assert.GreaterOrEqual(session.Inventory.GetCount("esc_t4_sarcofago_farao"), 1, "Escudo removido deve voltar para a mochila sem perda.");
        }
    }
}
