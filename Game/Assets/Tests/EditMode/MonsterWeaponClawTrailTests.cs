using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Integração monster-attack-speed × monster-weapons: monstro com arma equipada mostra só o VFX da arma
    /// (MonsterWeaponSkillVfx), sem o rastro de garra (MonsterSwingArcFx). Monstro sem arma mantém a garra.
    /// Chefe único nunca usa o rastro de garra comum.
    /// </summary>
    public class MonsterWeaponClawTrailTests
    {
        [Test]
        public void ArmedMonster_HasNoClawTrail()
        {
            Assert.IsFalse(MonsterAttackRules.ShouldPlayClawTrail(MonsterCombatRank.Soldier, hasEquippedWeapon: true));
            Assert.IsFalse(MonsterAttackRules.ShouldPlayClawTrail(MonsterCombatRank.General, hasEquippedWeapon: true));
        }

        [Test]
        public void UnarmedMonster_KeepsClawTrail()
        {
            Assert.IsTrue(MonsterAttackRules.ShouldPlayClawTrail(MonsterCombatRank.Soldier, hasEquippedWeapon: false));
            Assert.IsTrue(MonsterAttackRules.ShouldPlayClawTrail(MonsterCombatRank.General, hasEquippedWeapon: false));
        }

        [Test]
        public void UniqueBoss_NeverUsesCommonClawTrail()
        {
            Assert.IsFalse(MonsterAttackRules.ShouldPlayClawTrail(MonsterCombatRank.UniqueBoss, hasEquippedWeapon: false));
            Assert.IsFalse(MonsterAttackRules.ShouldPlayClawTrail(MonsterCombatRank.UniqueBoss, hasEquippedWeapon: true));
        }

        [Test]
        public void CompatibleSpecies_ClawTrailOnlyWhileUnarmed_ByLevel()
        {
            var species = MonsterWeaponCatalog.SpeciesPrimaryWeapon.Keys.ToArray();
            Assert.IsNotEmpty(species, "catálogo de armas sem espécies compatíveis");
            foreach (var id in species)
            {
                for (int lv = 1; lv < MonsterWeaponCatalog.MinArmedLevel; lv++)
                    Assert.IsTrue(MonsterAttackRules.ShouldPlayClawTrail(MonsterCombatRank.Soldier,
                        MonsterWeaponCatalog.ShouldWieldWeapon(id, lv)), $"{id} Nv.{lv} desarmado mantém a garra");
                foreach (int lv in new[] { MonsterWeaponCatalog.MinArmedLevel, 10, 40 })
                    Assert.IsFalse(MonsterAttackRules.ShouldPlayClawTrail(MonsterCombatRank.Soldier,
                        MonsterWeaponCatalog.ShouldWieldWeapon(id, lv)), $"{id} Nv.{lv} armado: só o VFX da arma");
            }
        }

        [Test]
        public void BeastSpecies_KeepClawTrailAtAnyLevel()
        {
            foreach (var id in new[] { "khardun_lava_crab", "void_beetle", "magma_stalker" })
                Assert.IsTrue(MonsterAttackRules.ShouldPlayClawTrail(MonsterCombatRank.Soldier,
                    MonsterWeaponCatalog.ShouldWieldWeapon(id, 99)), id);
        }
    }
}
