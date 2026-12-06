using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    // Sonda temporária (só bancada, antes da correção): o catálogo arma estes monstros e onde a arma fica
    public class MonsterCatalogWeaponProbe
    {
        [TestCase("monster_iron_general", "ferrum_iron_general")]
        [TestCase("monster_rift_reaper", "rift_dimensional_reaper")]
        public void Probe(string model, string species)
        {
            var go = Object.Instantiate(Resources.Load<GameObject>("Models/Monsters/" + model));
            try
            {
                var rig = MonsterWeaponRig.AttachIfArmed(go, species, 30, 0);
                string r = rig == null ? "rig=null" : $"rig weapon={rig.Weapon?.WeaponId} R={(rig.RightWeapon ? rig.RightWeapon.transform.parent.name : "-")} L={(rig.LeftWeapon ? rig.LeftWeapon.transform.parent.name : "-")} handR={(rig.FindHandBone(false) ? rig.FindHandBone(false).name : "null")} handL={(rig.FindHandBone(true) ? rig.FindHandBone(true).name : "null")}";
                Debug.Log($"PROBE {model}/{species}: {r}"); TestContext.WriteLine($"PROBE {model}/{species}: {r}");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
