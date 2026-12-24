using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.Vfx;
using PlanetDiscover.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class EnemyBloodFluidVfxTests
    {
        [Test]
        public void ClassifyEnemy_MapsRobotsToBlueWithSparks_HumanoidsToRed_CrystalsAndAliensToFluorescentGreen()
        {
            // Robôs / Mecânicos / Drones -> Líquido Azul + Faíscas na morte
            Assert.AreEqual(EnemyBloodArchetype.MechanicalRobot, EnemyBloodFluidRules.ClassifyEnemy("mecha_raccoon_scrapper", "Guaxinim-Sucateiro Mecânico"));
            Assert.AreEqual(EnemyBloodArchetype.MechanicalRobot, EnemyBloodFluidRules.ClassifyEnemy("mecha_bee_sentinel", "Vespa-Drone Sentinela"));
            Assert.AreEqual(EnemyBloodArchetype.MechanicalRobot, EnemyBloodFluidRules.ClassifyEnemy("mecha_frog_marsh", "Anfíbio-Meca do Pântano"));
            Assert.AreEqual(EnemyBloodArchetype.MechanicalRobot, EnemyBloodFluidRules.ClassifyEnemy("mecha_flamingo_prism", "Flamingo-Prisma Vítreo"));
            Assert.AreEqual(EnemyBloodArchetype.MechanicalRobot, EnemyBloodFluidRules.ClassifyEnemy("ferrum_smog_drone", "Drone de Fumaça Ácida"));
            Assert.AreEqual(EnemyBloodArchetype.MechanicalRobot, EnemyBloodFluidRules.ClassifyEnemy("ferrum_slag_hound", "Cão de Escória Industrial"));
            Assert.AreEqual(EnemyBloodArchetype.MechanicalRobot, EnemyBloodFluidRules.ClassifyEnemy("monster_mechanical_dragon", "Hidra Mecânica de ANU"));
            Assert.AreEqual(EnemyBloodArchetype.MechanicalRobot, EnemyBloodFluidRules.ClassifyEnemy("nozero_prism_architect", "Sentinela Prismática de Nó-Zero"));
            Assert.AreEqual(EnemyBloodArchetype.MechanicalRobot, EnemyBloodFluidRules.ClassifyEnemy("anu_omega_sentinel", "Sentinela Ômega de Névoa"));
            Assert.AreEqual(EnemyBloodArchetype.MechanicalRobot, EnemyBloodFluidRules.ClassifyEnemy("vaelmora_droneordemcrepuscular", "Drone da Ordem Crepuscular", VaelMoraMobKind.DroneOrdemCrepuscular.ToString()));
            Assert.AreEqual(EnemyBloodArchetype.MechanicalRobot, EnemyBloodFluidRules.ClassifyEnemy("vaelmora_sentinelaelitedeanu", "Sentinela Elite de ANU", VaelMoraMobKind.SentinelaEliteDeAnu.ToString()));

            // Humanoides / Orgânicos -> Sangue Vermelho Realista
            Assert.AreEqual(EnemyBloodArchetype.HumanoidOrganic, EnemyBloodFluidRules.ClassifyEnemy("khardun_scout_weak", "Batedor Fraco da Horda"));
            Assert.AreEqual(EnemyBloodArchetype.HumanoidOrganic, EnemyBloodFluidRules.ClassifyEnemy("khardun_scout_strong", "Batedor Pesado da Horda"));
            Assert.AreEqual(EnemyBloodArchetype.HumanoidOrganic, EnemyBloodFluidRules.ClassifyEnemy("ferrum_rail_trooper", "Soldado Balístico da Ordem"));
            Assert.AreEqual(EnemyBloodArchetype.HumanoidOrganic, EnemyBloodFluidRules.ClassifyEnemy("ferrum_iron_general", "General Blindado Kargos"));
            Assert.AreEqual(EnemyBloodArchetype.HumanoidOrganic, EnemyBloodFluidRules.ClassifyEnemy("monster_abyssal_paladin", "Paladino Abissal Alado"));
            Assert.AreEqual(EnemyBloodArchetype.HumanoidOrganic, EnemyBloodFluidRules.ClassifyEnemy("rift_corsair_raider", "Corsário da Fenda Dimensional"));
            Assert.AreEqual(EnemyBloodArchetype.HumanoidOrganic, EnemyBloodFluidRules.ClassifyEnemy("eclipse_hollow_knight", "Cavaleiro Oco do Eclipse"));
            Assert.AreEqual(EnemyBloodArchetype.HumanoidOrganic, EnemyBloodFluidRules.ClassifyEnemy("malakor_sovereign_eclipse", "Malakor — Soberano do Éter Partido"));

            // Cristais / Aracnídeos / Slimes / Caranguejos / Alienígenas -> Sangue Verde Fluorescente
            Assert.AreEqual(EnemyBloodArchetype.CrystalAndAlien, EnemyBloodFluidRules.ClassifyEnemy("slime_sprout", "Slime Broto"));
            Assert.AreEqual(EnemyBloodArchetype.CrystalAndAlien, EnemyBloodFluidRules.ClassifyEnemy("cavern_stone_monster", "Monstro de Pedra da Caverna"));
            Assert.AreEqual(EnemyBloodArchetype.CrystalAndAlien, EnemyBloodFluidRules.ClassifyEnemy("monster_colosso_pedra_general", "Colosso de Pedra da Crosta"));
            Assert.AreEqual(EnemyBloodArchetype.CrystalAndAlien, EnemyBloodFluidRules.ClassifyEnemy("khardun_crust_devourer", "Colosso Caranguejo Cósmico das Espadas"));
            Assert.AreEqual(EnemyBloodArchetype.CrystalAndAlien, EnemyBloodFluidRules.ClassifyEnemy("crystal_crab", "Caranguejo-Cristal"));
            Assert.AreEqual(EnemyBloodArchetype.CrystalAndAlien, EnemyBloodFluidRules.ClassifyEnemy("vaelmora_sentineladecristal", "Sentinela de Cristal", VaelMoraMobKind.SentinelaDeCristal.ToString()));
            Assert.AreEqual(EnemyBloodArchetype.CrystalAndAlien, EnemyBloodFluidRules.ClassifyEnemy("vaelmora_aracnideoosseo", "Aracnídeo Ósseo"));
            Assert.AreEqual(EnemyBloodArchetype.CrystalAndAlien, EnemyBloodFluidRules.ClassifyEnemy("vaelmora_aracnideovenenocaverna", "Matriarca Abissal"));
            Assert.AreEqual(EnemyBloodArchetype.CrystalAndAlien, EnemyBloodFluidRules.ClassifyEnemy("vyr_crystal_wyvern", "Serpe-Cristal de Vyr"));
            Assert.AreEqual(EnemyBloodArchetype.CrystalAndAlien, EnemyBloodFluidRules.ClassifyEnemy("genesis_vital_node", "Nódulo Vital"));
        }

        [Test]
        public void Palettes_MatchExactVisualContract_RedHumanoid_BlueRobotWithSparks_FluorescentGreenCrystal()
        {
            var red = EnemyBloodFluidRules.GetPalette(EnemyBloodArchetype.HumanoidOrganic);
            Assert.IsFalse(red.EmitsDeathSparks);
            Assert.Greater(red.PuddleEdgeColor.R, red.PuddleEdgeColor.G * 10f);
            Assert.Greater(red.PuddleEdgeColor.R, red.PuddleEdgeColor.B * 10f);
            Assert.Less(red.EmissionStrength, 0.2f);

            var blue = EnemyBloodFluidRules.GetPalette(EnemyBloodArchetype.MechanicalRobot);
            Assert.IsTrue(blue.EmitsDeathSparks);
            Assert.Greater(blue.PuddleEdgeColor.B, blue.PuddleEdgeColor.R * 4f);
            Assert.Greater(blue.EmissionStrength, 0.8f);

            var green = EnemyBloodFluidRules.GetPalette(EnemyBloodArchetype.CrystalAndAlien);
            Assert.IsFalse(green.EmitsDeathSparks);
            Assert.Greater(green.PuddleEdgeColor.G, green.PuddleEdgeColor.R * 3f);
            Assert.Greater(green.PuddleEdgeColor.G, green.PuddleEdgeColor.B * 2f);
            Assert.Greater(green.EmissionStrength, 1.5f);
        }

        [Test]
        public void Resources_ContainAllGeneratedBloodVfxArtTexturesAndUrpShader()
        {
            Assert.IsNotNull(Resources.Load<Shader>("Shaders/VFX/VFX_EnemyFluidPuddle"), "Shader URP VFX_EnemyFluidPuddle faltando em Resources.");
            Assert.IsNotNull(Resources.Load<Shader>("Shaders/VFX/VFX_EnemyFluidParticle"), "Shader URP VFX_EnemyFluidParticle faltando em Resources.");
            string[] expectedTex =
            {
                "Textures/VFX/Blood/vfx_fluid_puddle_splatter_a",
                "Textures/VFX/Blood/vfx_fluid_puddle_splatter_b",
                "Textures/VFX/Blood/vfx_fluid_puddle_normal_a",
                "Textures/VFX/Blood/vfx_fluid_puddle_normal_b",
                "Textures/VFX/Blood/vfx_fluid_flow_noise",
                "Textures/VFX/Blood/vfx_fluid_droplet_sheet",
                "Textures/VFX/Blood/vfx_fluid_droplet_streak",
                "Textures/VFX/Blood/vfx_fluid_burst_mist",
                "Textures/VFX/Blood/vfx_robot_spark_arc",
                "Textures/VFX/Blood/vfx_robot_spark_needle"
            };
            foreach (string path in expectedTex)
                Assert.IsNotNull(Resources.Load<Texture2D>(path), $"Textura VFX de sangue/fluido faltando em Resources: {path}");
        }

        [Test]
        public void Controller_ExecutesFullLifecycle_Explode_LandOnFloor_ViscousSpread_OrganicDissolveAndRecycle()
        {
            var scene = SceneManager.GetActiveScene();
            var ctrl = EnemyBloodFluidVfxController.EnsureForScene(scene);
            try
            {
                Assert.AreSame(ctrl, EnemyBloodFluidVfxController.EnsureForScene(scene),
                    "EnsureForScene não pode criar controladores duplicados na mesma cena.");
                Assert.AreSame(ctrl, EnemyBloodFluidVfxController.FindForScene(scene));

                int origHandle = scene.handle.LegacyHandle();
                ctrl.RegisterForSceneHandle(-42018);
                Assert.AreSame(ctrl, EnemyBloodFluidVfxController.FindForSceneHandle(-42018),
                    "Controlador de fluido precisa resolver handles negativos de cena (Unity 6 runtime).");
                ctrl.RegisterForSceneHandle(origHandle);

                var arch = ctrl.TriggerDeathFluidExplosion(
                    new Vector3(0f, 0f, 0f),
                    2.0f,
                    "mecha_bee_sentinel",
                    "Vespa-Drone Sentinela",
                    isBoss: false,
                    isElite: false,
                    hitDirection: Vector3.forward,
                    groundYSampler: (_, __) => 0f);

                Assert.AreEqual(EnemyBloodArchetype.MechanicalRobot, arch);
                Assert.Greater(ctrl.LastSparkBurstCount, 30, "Robô precisa disparar explosão intensa de faíscas na morte.");
                Assert.Greater(ctrl.PendingLandingCount, 0, "Gotas balísticas devem agendar aterrissagem de poças no chão.");

                // Avança 0.7s: todas as gotas balísticas já caíram no chão e começaram a escorrer!
                for (int i = 0; i < 14; i++) ctrl.StepSimulation(0.05f);
                Assert.AreEqual(0, ctrl.PendingLandingCount);
                Assert.GreaterOrEqual(ctrl.ActivePuddleCount, 5, "Poça principal + satélites devem estar ativas e escorrendo no chão.");

                // Avança 12s: todas as poças devem evaporar suavemente e voltar ao pool sem vazar!
                for (int i = 0; i < 120; i++) ctrl.StepSimulation(0.10f);
                Assert.AreEqual(0, ctrl.ActivePuddleCount, "Poças devem evaporar completamente e sumir do chão.");
                Assert.GreaterOrEqual(ctrl.TotalPuddlesRecycled, ctrl.TotalPuddlesSpawned);
            }
            finally
            {
                if (ctrl != null) Object.DestroyImmediate(ctrl.gameObject);
            }
        }

        [Test]
        public void Bestiary_AllEntriesClassifyCleanlyIntoAllThreeFluidArchetypes()
        {
            MonsterBestiaryCodex.EnsureInitialized();
            var all = MonsterBestiaryCodex.AllMonsters;
            Assert.Greater(all.Count, 30);

            int reds = all.Count(e => EnemyBloodFluidRules.ClassifyEnemy(e.SpeciesId, e.Name, e.ModelAssetId) == EnemyBloodArchetype.HumanoidOrganic);
            int blues = all.Count(e => EnemyBloodFluidRules.ClassifyEnemy(e.SpeciesId, e.Name, e.ModelAssetId) == EnemyBloodArchetype.MechanicalRobot);
            int greens = all.Count(e => EnemyBloodFluidRules.ClassifyEnemy(e.SpeciesId, e.Name, e.ModelAssetId) == EnemyBloodArchetype.CrystalAndAlien);

            Assert.GreaterOrEqual(reds, 8, "Esperado >= 8 inimigos humanoides (sangue vermelho).");
            Assert.GreaterOrEqual(blues, 8, "Esperado >= 8 inimigos robôs/mecânicos (fluido azul + faíscas).");
            Assert.GreaterOrEqual(greens, 16, "Esperado >= 16 inimigos cristais/aracnídeos/slimes/alienígenas (verde fluorescente).");
            Assert.AreEqual(all.Count, reds + blues + greens);
        }
    }
}
