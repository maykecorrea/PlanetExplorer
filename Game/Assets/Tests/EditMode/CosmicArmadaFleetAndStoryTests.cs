using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class CosmicArmadaFleetAndStoryTests
    {
        [Test]
        public void All13Ships_Have2To6UniqueSkills_WithRealIconsAnd3DModels()
        {
            var ships = PlayableShipCatalog.GetAll();
            Assert.AreEqual(13, ships.Count, "Catálogo deve conter todas as 13 naves AAA 3D.");

            var uniqueSkillIds = new HashSet<string>();
            foreach (var ship in ships)
            {
                Assert.IsNotNull(Resources.Load<GameObject>(ship.ModelResourcePath), $"Modelo 3D ausente: {ship.ModelResourcePath}");
                Assert.IsFalse(string.IsNullOrEmpty(ship.PortraitResourcePath), $"PortraitResourcePath vazio para {ship.ShipId}");
                Assert.IsNotNull(Resources.Load<Texture2D>(ship.PortraitResourcePath), $"Retrato ausente: {ship.PortraitResourcePath}");

                var skills = ShipUniqueSkillCatalog.GetSkillsForShip(ship.ShipId);
                Assert.IsNotNull(skills);
                Assert.GreaterOrEqual(skills.Count, 2, $"Nave {ship.ShipId} precisa de no mínimo 2 skills.");
                Assert.LessOrEqual(skills.Count, 6, $"Nave {ship.ShipId} precisa de no máximo 6 skills.");

                foreach (var sk in skills)
                {
                    Assert.IsTrue(uniqueSkillIds.Add(sk.SkillId), $"Skill duplicada: {sk.SkillId}");
                    Assert.IsNotNull(Resources.Load<Texture2D>(sk.IconResourcePath), $"Ícone ausente: {sk.IconResourcePath}");
                }
            }

            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/UI/CosmicStory/bg_cosmic_story_campaign"));
            Assert.IsNotNull(Resources.Load<StyleSheet>("UI/SpaceShipSkillUx"));
            Assert.IsNotNull(Resources.Load<StyleSheet>("UI/HangarFleetBuilder"));
            Assert.IsNotNull(Resources.Load<StyleSheet>("UI/CosmicStoryCampaignModal"));
        }

        [Test]
        public void HangarBattleFleet_BuildDeployUpgrade_AndCosmicStory6Acts_FlowWorks()
        {
            var session = new GameSession(9944);
            Assert.AreEqual(2, session.GetDeployedBattleFleet().Count);

            session.Inventory.Gold += 60000;
            session.ResourceMine.AddResource(PlanetResourceType.Metals, 2000, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.Minerals, 2000, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.OrganicMatter, 1500, session.Inventory);

            var build = session.BuildHangarBattleFleetShip("ship_anu_railgun_destroyer", deployImmediately: true);
            Assert.IsTrue(build.Ok, build.Message);
            Assert.AreEqual(3, session.GetDeployedBattleFleet().Count);
            Assert.IsTrue(session.UpgradeHangarBattleFleetShip(build.InstanceId).Ok);
            Assert.IsTrue(session.CycleHangarBattleFleetWing(build.InstanceId).Ok);

            var acts = CosmicStoryCampaignCatalog.GetAllActs();
            Assert.AreEqual(6, acts.Count);
            foreach (var act in acts)
            {
                Assert.IsTrue(CosmicStoryCampaignCatalog.IsActUnlocked(session.CosmicStory, act.ActId));
                var res = session.CompleteCosmicStoryAct(act.ActId, CosmicStoryCampaignCatalog.GetTotalHostileShipsInAct(act));
                Assert.IsTrue(res.Ok);
            }

            Assert.IsTrue(PlayableShipCatalog.IsUnlocked(session.Hangar, "ship_anu_ark_planetary"));
            Assert.IsTrue(PlayableShipCatalog.IsUnlocked(session.Hangar, "ship_archon_world_eater"));
        }
    }
}
