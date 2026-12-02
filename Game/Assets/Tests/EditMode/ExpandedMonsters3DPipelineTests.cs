using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class ExpandedMonsters3DPipelineTests
    {
        private static readonly string[] Expected20MonsterIds =
        {
            "monster_mechanical_dragon",
            "monster_abyssal_paladin",
            "monster_abyssal_eye",
            "mecha_raccoon_scrapper",
            "mecha_bee_sentinel",
            "shroom_warden_alpha",
            "mecha_frog_marsh",
            "mecha_flamingo_prism",
            "ferrum_slag_hound",
            "ferrum_iron_general",
            "pyros_obsidian_hound",
            "void_beetle",
            "dune_photon_scorpion",
            "vyr_carnivore_bloom",
            "vyr_venom_stalker",
            "vyr_crystal_wyvern",
            "rift_dimensional_reaper",
            "eclipse_hollow_knight",
            "eclipse_shadow_inquisitor",
            "anu_fractured_titan"
        };

        [Test]
        public void All20Monsters_HaveCompleteBattleProfiles_Skills_BestiarySync_AndPlanetMapping()
        {
            foreach (string id in Expected20MonsterIds)
            {
                var prof = MonsterBattleCatalog.Get(id);
                Assert.IsNotNull(prof, $"Perfil de combate ausente para {id}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(prof.PlanetId), $"PlanetId ausente para {id}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(prof.ModelResourcePath), $"ModelResourcePath ausente para {id}");
                Assert.GreaterOrEqual(prof.Skills.Count, 2, $"Monstro {id} deve possuir pelo menos 2 habilidades exclusivas.");

                var combatant = MonsterBattleCatalog.CreateArenaCombatant($"test_{id}", id, 25, 0f, 5f);
                Assert.IsNotNull(combatant);
                Assert.Greater(combatant.MaxHp, 500);

                var bestiary = MonsterBestiaryCodex.GetMonster(id);
                Assert.IsNotNull(bestiary, $"Bestiário deve conter {id}");
                Assert.AreEqual(prof.PlanetId, bestiary.PlanetId, $"Planeta divergente entre Bestiário e BattleCatalog em {id}");
                Assert.IsTrue(prof.ModelResourcePath.EndsWith("/" + bestiary.ModelAssetId, StringComparison.OrdinalIgnoreCase),
                    $"ModelAssetId do Bestiário ({bestiary.ModelAssetId}) deve bater com ModelResourcePath ({prof.ModelResourcePath})");
            }
        }

        [Test]
        public void All10GalacticPlanets_ResolveNative3DMonsters_InBattleCatalogAndArenaCombat()
        {
            string[] planetIds =
            {
                "planet_terra_verde",
                "planet_oceania",
                "planet_ferrum",
                "planet_cristal",
                "planet_vulcan",
                "planet_duna",
                "planet_vyr",
                "planet_fenda",
                "planet_eclipse",
                "planet_anu_core"
            };

            foreach (string pid in planetIds)
            {
                var list = MonsterBattleCatalog.GetProfilesForPlanet(pid, preferBossFirst: true);
                Assert.GreaterOrEqual(list.Count, 1, $"Planeta {pid} deve possuir ao menos 1 monstro 3D conectado.");
            }
        }

        [Test]
        public void All20Monster3DFbxAssets_ExistInUnityResources()
        {
            foreach (string id in Expected20MonsterIds)
            {
                var prof = MonsterBattleCatalog.Get(id);
                Assert.IsNotNull(prof);
                var prefab = Resources.Load<GameObject>(prof.ModelResourcePath);
                Assert.IsNotNull(prefab, $"FBX 3D não encontrado em Resources: {prof.ModelResourcePath}");
            }
        }

        [Test]
        public void MonsterSpellVfxAndTelegraph_SpawnsGroundWarningRingAndElementalOrb()
        {
            GameObject ring = null;
            GameObject orb = null;
            try
            {
                var pal = MonsterSpellVfxAndTelegraphController.GetPalette(ElementType.Dark);
                ring = MonsterSpellVfxAndTelegraphController.SpawnElementalGroundRing(Vector3.zero, 3.2f, 1.0f, pal, scorchMode: false);
                Assert.IsNotNull(ring);
                Assert.IsNotNull(ring.GetComponent<ElementalMonsterGroundEffectRunner>());

                orb = MonsterSpellVfxAndTelegraphController.SpawnElementalProjectile(Vector3.up, new Vector3(0f, 1f, 8f), pal, isHeavy: true);
                Assert.IsNotNull(orb);
                Assert.IsNotNull(orb.GetComponent<ElementalMonsterOrbRunner>());
                Assert.IsNotNull(orb.GetComponent<TrailRenderer>());
            }
            finally
            {
                if (ring != null) UnityEngine.Object.DestroyImmediate(ring);
                if (orb != null) UnityEngine.Object.DestroyImmediate(orb);
            }
        }
    }
}
