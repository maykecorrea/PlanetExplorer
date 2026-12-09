using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class LevelUpCelestialVfxTests
    {
        [Test]
        public void All8LevelUpCelestialTextures_ExistInResources()
        {
            for (int i = 0; i < LevelUpCelestialVfxController.StageTexturePaths.Length; i++)
            {
                string path = LevelUpCelestialVfxController.StageTexturePaths[i];
                var tex = Resources.Load<Texture2D>(path);
                Assert.IsNotNull(tex, $"Textura do estágio {i + 1} ausente em Resources: {path}");
            }
            Assert.IsNotNull(Resources.Load<Texture2D>(LevelUpCelestialVfxController.GroundSealTexturePath), "lvlup_ground_seal ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(LevelUpCelestialVfxController.CelestialStarTexturePath), "lvlup_celestial_star ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(LevelUpCelestialVfxController.ImpactBurstTexturePath), "lvlup_impact_burst ausente.");
        }

        [Test]
        public void Timeline_ProgressesAll5StagesInOrder_SkyBeamDropsFromAbove_AndCompletesCleanly()
        {
            // Estágio 1 domina no início
            var s1 = LevelUpVfxTimeline.Evaluate(0.20f);
            Assert.Greater(s1.Stage1Alpha, 0.8f);
            Assert.AreEqual(0f, s1.Stage2Alpha, 0.001f);
            Assert.AreEqual(0f, s1.SkyBeamDrop01, 0.001f);
            Assert.Greater(s1.GroundSealAlpha, 0.5f);

            // Estágio 2 desperta a estrela lá no alto
            var s2 = LevelUpVfxTimeline.Evaluate(0.50f);
            Assert.Greater(s2.Stage2Alpha, 0.8f);
            Assert.Greater(s2.StarAlpha, 0.8f);
            Assert.Greater(s2.StarHeight01, 0.95f, "Estrela começa lá no alto no vórtice.");

            // Estágio 3: raio de luz desce do céu lá de cima até o chão
            var s3Mid = LevelUpVfxTimeline.Evaluate(0.67f);
            Assert.Greater(s3Mid.SkyBeamDrop01, 0.1f);
            Assert.Less(s3Mid.SkyBeamDrop01, 0.95f, "Raio deve descer progressivamente do céu.");

            var s3Full = LevelUpVfxTimeline.Evaluate(1.05f);
            Assert.Greater(s3Full.Stage3Alpha, 0.8f);
            Assert.AreEqual(1f, s3Full.SkyBeamDrop01, 0.001f, "Raio já tocou o chão no Estágio 3.");
            Assert.Greater(s3Full.SkyBeamAlpha, 0.8f);
            Assert.Less(s3Full.StarHeight01, 0.7f, "Estrela mergulhando pelo raio.");

            // Estágio 4: impacto + fusão + explosão estelar + onda de choque
            var s4 = LevelUpVfxTimeline.Evaluate(1.36f);
            Assert.Greater(s4.Stage4Alpha, 0.8f);
            Assert.IsTrue(s4.IsImpactMoment);
            Assert.Greater(s4.ImpactBurstAlpha, 0.4f);
            Assert.Greater(s4.ShockwaveAlpha, 0.4f);
            Assert.Greater(s4.LightIntensity, 5f);

            // Estágio 5: dissipação suave
            var s5 = LevelUpVfxTimeline.Evaluate(1.92f);
            Assert.Greater(s5.Stage5Alpha, 0.8f);
            Assert.AreEqual(0f, s5.Stage1Alpha, 0.001f);
            Assert.AreEqual(0f, s5.Stage3Alpha, 0.001f);

            // Fim completo
            var end = LevelUpVfxTimeline.Evaluate(LevelUpVfxTimeline.TotalDurationSeconds + 0.05f);
            Assert.IsTrue(end.IsComplete);
            Assert.AreEqual(0f, end.Stage5Alpha, 0.001f);
            Assert.AreEqual(0f, end.SkyBeamAlpha, 0.001f);
            Assert.AreEqual(0f, end.GroundSealAlpha, 0.001f);
        }

        [Test]
        public void Controller_SpawnsAroundHero_AndGlobalHookFiresOnAwardExperience()
        {
            var heroGo = new GameObject("TestHeroLevelUp");
            heroGo.transform.position = new Vector3(4f, 1.0f, -3f);
            var unit = new CombatUnitState { UnitId = "test_lvlup_hero", Name = "Herói", IsPlayerTeam = true, Level = 1 };

            LevelUpCelestialVfxController.UnitTransformResolver resolver = (CombatUnitState u, out Transform t, out float foot) =>
            {
                if (ReferenceEquals(u, unit)) { t = heroGo.transform; foot = 0.0f; return true; }
                t = null; foot = 0f; return false;
            };

            bool prevAllow = SkillWorldVfx.AllowEditModeForTests;
            SkillWorldVfx.AllowEditModeForTests = true;
            LevelUpCelestialVfxController.RegisterTargetResolver(resolver);
            try
            {
                int needed = ExperienceSystem.XpForNextLevel(unit.Level);
                var res = ExperienceSystem.AwardExperience(unit, needed + 5, 0);
                Assert.GreaterOrEqual(res.levelsGained, 1);

                var vfx = Object.FindFirstObjectByType<LevelUpCelestialVfxController>();
                Assert.IsNotNull(vfx, "Subir de nível deve instanciar o LevelUpCelestialVfxController ao redor do personagem.");
                Assert.AreEqual(unit.Level, vfx.NewLevel);

                vfx.Step(0.95f);
                Assert.IsFalse(vfx.IsFinished);
                vfx.Step(LevelUpVfxTimeline.TotalDurationSeconds);
                Assert.IsTrue(vfx.IsFinished);

                Object.DestroyImmediate(vfx.gameObject);
            }
            finally
            {
                SkillWorldVfx.AllowEditModeForTests = prevAllow;
                LevelUpCelestialVfxController.UnregisterTargetResolver(resolver);
                Object.DestroyImmediate(heroGo);
            }
        }
    }
}
