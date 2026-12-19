using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class SamuraiFlameBladeRulesTests
    {
        [Test]
        public void All8SamuraiSkills_HaveDistinctPerceptualFlameColors()
        {
            Assert.AreEqual(8, SamuraiFlameBladeRules.AllSamuraiSkillIds.Length,
                "Ronin de Cristal (Samurai) deve possuir exatamente 8 skills oficiais mapeadas.");

            var palettes = new List<VolumetricFlamePalette>();
            var outerHexes = new HashSet<string>();

            foreach (var id in SamuraiFlameBladeRules.AllSamuraiSkillIds)
            {
                Assert.IsTrue(SamuraiFlameBladeRules.IsSamuraiSkill(id), $"Esperava IsSamuraiSkill=true para {id}");
                var p = SamuraiFlameBladeRules.ResolveForSkill(id);
                Assert.AreEqual(id, p.Id);
                Assert.Greater(p.FlameReachMultiplier, 1.5f, $"{id} deve projetar onda flamejante ampla acima da lâmina.");
                Assert.Greater(p.Intensity, 1.1f, $"{id} deve ter intensidade HDR viva.");
                Assert.IsTrue(outerHexes.Add(p.OuterHex),
                    $"Cor externa duplicada ({p.OuterHex}) detectada em {id} — cada magia Samurai precisa de uma cor única!");
                palettes.Add(p);
            }

            // Garante que nenhum par das 8 skills tenha cores parecidas demais (distância perceptual mínima >= 0.24)
            for (int i = 0; i < palettes.Count; i++)
            {
                for (int j = i + 1; j < palettes.Count; j++)
                {
                    float dist = VolumetricFlamePalette.ComputePerceptualDistance(palettes[i], palettes[j]);
                    Assert.GreaterOrEqual(dist, 0.24f,
                        $"Skills '{palettes[i].Id}' ({palettes[i].OuterHex}) e '{palettes[j].Id}' ({palettes[j].OuterHex}) têm chamas próximas demais (dist={dist:F3}).");
                }
            }
        }

        [Test]
        public void MuramasaAndBasicCombo_UseCrimsonRubySignatureAndScaleOnFinisher()
        {
            var muramasa = SamuraiFlameBladeRules.ResolveForSkill("ron_muramasa");
            Assert.Greater(muramasa.OuterR, 0.80f);
            Assert.Less(muramasa.OuterG, 0.15f);
            Assert.Greater(muramasa.CoreR, 0.90f);
            Assert.Greater(muramasa.CoreG, 0.85f);

            var s0 = SamuraiFlameBladeRules.ResolveForBasicStrike(0);
            var s1 = SamuraiFlameBladeRules.ResolveForBasicStrike(1);
            var s2 = SamuraiFlameBladeRules.ResolveForBasicStrike(2);

            Assert.Greater(s1.FlameReachMultiplier, s0.FlameReachMultiplier);
            Assert.Greater(s2.FlameReachMultiplier, s1.FlameReachMultiplier);
            Assert.Greater(s2.Intensity, s0.Intensity);
            Assert.Greater(s2.SwingRibbonPersistence, s0.SwingRibbonPersistence);
        }

        [Test]
        public void ShouldUseSamuraiFlame_MatchesSamuraiClassAndRonSkillsOnly()
        {
            Assert.IsTrue(SamuraiFlameBladeRules.ShouldUseSamuraiFlame("ronin_cristal", null));
            Assert.IsTrue(SamuraiFlameBladeRules.ShouldUseSamuraiFlame("RONIN_CRISTAL", "basic_1"));
            Assert.IsTrue(SamuraiFlameBladeRules.ShouldUseSamuraiFlame("templario_estelar", "ron_ashura"),
                "Personagem multiclasse usando skill do Samurai também deve acender a lâmina flamejante.");

            Assert.IsFalse(SamuraiFlameBladeRules.ShouldUseSamuraiFlame("templario_estelar", "tem_shield_bash"));
            Assert.IsFalse(SamuraiFlameBladeRules.ShouldUseSamuraiFlame("mago_abissal", null));
            Assert.IsFalse(SamuraiFlameBladeRules.ShouldUseSamuraiFlame(null, null));
        }

        [Test]
        public void All8SamuraiSkills_HaveExplicitProfilesInSkillCinematicsAndUxCatalog()
        {
            foreach (var id in SamuraiFlameBladeRules.AllSamuraiSkillIds)
            {
                Assert.IsTrue(SkillCinematicsAndUxCatalog.HasExplicitProfile(id),
                    $"Perfil UI-UX cinemático ausente para skill Samurai '{id}'.");
                var profile = SkillCinematicsAndUxCatalog.GetProfile(id);
                Assert.IsNotNull(profile);
                Assert.GreaterOrEqual(profile.Stages.Length, 5, $"Esperava 5+ estágios para {id}");
            }
        }

        [Test]
        public void ReusableVolumetricFlamePresets_ExposeAllShapesAndElementResolver()
        {
            Assert.GreaterOrEqual(VolumetricFlamePresets.AllPresets.Length, 10);
            Assert.AreEqual(VolumetricFlamePresets.PhoenixSupreme.Id, VolumetricFlamePresets.ResolveForElement(ElementType.Fire).Id);
            Assert.AreEqual(VolumetricFlamePresets.GlacialSilver.Id, VolumetricFlamePresets.ResolveForElement(ElementType.Ice).Id);
            Assert.AreEqual(VolumetricFlamePresets.VoidObsidian.Id, VolumetricFlamePresets.ResolveForElement(ElementType.Dark).Id);

            var tuned = VolumetricFlamePresets.CrimsonRuby.WithTuning(
                overrideId: "boss_cleave_custom",
                shape: VolumetricFlameShape.OrbitalRing,
                reachMultiplier: 2.40f,
                intensity: 1.75f);
            Assert.AreEqual("boss_cleave_custom", tuned.Id);
            Assert.AreEqual(VolumetricFlameShape.OrbitalRing, tuned.DefaultShape);
            Assert.AreEqual(2.40f, tuned.FlameReachMultiplier, 0.001f);
            Assert.AreEqual(1.75f, tuned.Intensity, 0.001f);
        }

        [Test]
        public void ComputePreCastIgniteDuration_AlwaysCoversCastTimePlusReleaseOverlap()
        {
            var pal = SamuraiFlameBladeRules.ResolveForSkill("ron_phantom_zanshin");
            float dur = SamuraiFlameBladeRules.ComputePreCastIgniteDuration(pal, 1.15f);
            Assert.GreaterOrEqual(dur, 1.75f);

            float instantDur = SamuraiFlameBladeRules.ComputePreCastIgniteDuration(pal, 0f);
            Assert.GreaterOrEqual(instantDur, pal.PreCastIgniteSeconds + 0.5f);
        }
    }
}
