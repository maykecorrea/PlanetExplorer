using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Monstros com arma embutida na mão (iron_general = ferrum_iron_general, rift_reaper = rift_dimensional_reaper) não recebem
    /// segunda arma do catálogo (mangual / adagas); o FindHandBone acha as mãos dos rigs "Bone.0xx" pela tabela de pegas;
    /// e um monstro sem arma embutida (paladino) continua armado pelo catálogo.
    /// </summary>
    public class MonsterEmbeddedWeaponCatalogTests
    {
        [TestCase("monster_iron_general", "ferrum_iron_general")]
        [TestCase("monster_rift_reaper", "rift_dimensional_reaper")]
        public void EmbeddedWeapon_NoSecondCatalogWeapon_AndHandsFound(string model, string species)
        {
            Assert.IsTrue(MonsterEmbeddedWeaponGrips.TryGet(model, out var g));
            var wrapper = new GameObject("Mob_" + species);
            var go = Object.Instantiate(Resources.Load<GameObject>("Models/Monsters/" + model), wrapper.transform);
            try
            {
                Assert.IsTrue(PlanetDiscover.Core.Monsters.MonsterWeaponCatalog.ShouldWieldWeapon(species, 30), $"{species}: o catálogo deveria querer armá-lo (pré-condição)");
                foreach (var target in new[] { go, wrapper })
                {
                    var rig = MonsterWeaponRig.AttachIfArmed(target, species, 30, 0);
                    Assert.IsNull(rig, $"{species}: recebeu arma do catálogo ({rig?.Weapon?.WeaponId}) além da embutida");
                    rig = MonsterWeaponRig.AttachIfArmed(target, species, 30);
                    Assert.IsNull(rig, $"{species}: recebeu arma do catálogo sem variante");
                }
                foreach (var t in wrapper.GetComponentsInChildren<Transform>(true))
                    Assert.IsFalse(t.name.StartsWith("MonsterWeapon_"), $"{species}: arma do catálogo '{t.name}' em {t.parent?.name}");
                Assert.IsTrue(MonsterEmbeddedWeaponGrips.TryFindEmbedded(wrapper.transform, out _, out var weapon));
                Assert.AreEqual(g.HandBone, weapon.parent.name, $"{species}: a arma embutida saiu da mão");

                var finder = go.AddComponent<MonsterWeaponRig>();
                var left = finder.FindHandBone(true); var right = finder.FindHandBone(false);
                Assert.IsNotNull(left, $"{model}: mão esquerda não encontrada"); Assert.IsNotNull(right, $"{model}: mão direita não encontrada");
                Assert.AreEqual(g.WeaponHandIsLeft ? g.HandBone : g.OtherHandBone, left.name);
                Assert.AreEqual(g.WeaponHandIsLeft ? g.OtherHandBone : g.HandBone, right.name);
                // esquerda = -X local do modelo (ele olha para +Z)
                Assert.Less(go.transform.InverseTransformPoint(left.position).x, go.transform.InverseTransformPoint(right.position).x, $"{model}: mãos trocadas");
                TestContext.WriteLine($"MCAT {model}/{species}: sem arma do catálogo; arma embutida em {weapon.parent.name}; mãos L={left.name} R={right.name}");
            }
            finally { Object.DestroyImmediate(wrapper); }
        }

        [Test]
        public void MonsterWithoutEmbeddedWeapon_StillArmedByCatalog()
        {
            var go = Object.Instantiate(Resources.Load<GameObject>("Models/Monsters/monster_abyssal_paladin"));
            try
            {
                var rig = MonsterWeaponRig.AttachIfArmed(go, "monster_abyssal_paladin", 30, 0);
                Assert.IsNotNull(rig, "paladino deixou de ser armado pelo catálogo");
                Assert.IsNotNull(rig.RightWeapon, "paladino sem arma na mão direita");
                Assert.AreNotEqual(go.transform, rig.RightWeapon.transform.parent, "arma do paladino na raiz");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
