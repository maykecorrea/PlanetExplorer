using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>t804u: Coroa de Fogo (sol_manto_solar) e Sobrecarga (suc_focus) com VFX assinatura e texturas/ícones próprios.</summary>
    public sealed class HeroSignatureSkillVfxTests
    {
        [Test]
        public void BothSkills_AreHandled_WithBuffDurations()
        {
            Assert.IsTrue(HeroSignatureSkillVfx.Handles(ClonePathCatalog.SolMantoSolar));
            Assert.IsTrue(HeroSignatureSkillVfx.Handles("SUC_FOCUS"));
            Assert.IsFalse(HeroSignatureSkillVfx.Handles("sol_pilares_fogo"));
            Assert.IsFalse(HeroSignatureSkillVfx.Handles(null));
            Assert.AreEqual(10f, HeroSignatureSkillVfx.DurationFor(ClonePathCatalog.SolMantoSolar), 0.001f, "Coroa dura o mesmo que a aura (10 s).");
            Assert.Greater(HeroSignatureSkillVfx.DurationFor("suc_focus"), 3f);
            Assert.LessOrEqual(HeroSignatureSkillVfx.MaxParticlesPerSystem, 160, "Partículas limitadas por sistema.");
        }

        [Test]
        public void AllNineVfxTextures_ExistInResources()
        {
            Assert.AreEqual(9, HeroSignatureSkillVfx.CrownTexturePaths.Length + HeroSignatureSkillVfx.OverchargeTexturePaths.Length);
            foreach (var p in HeroSignatureSkillVfx.CrownTexturePaths)
                Assert.IsNotNull(Resources.Load<Texture2D>(p), "Textura da Coroa ausente: " + p);
            foreach (var p in HeroSignatureSkillVfx.OverchargeTexturePaths)
                Assert.IsNotNull(Resources.Load<Texture2D>(p), "Textura da Sobrecarga ausente: " + p);
        }

        [Test]
        public void Crown3DModelAndTextures_ExistInResources()
        {
            Assert.IsNotNull(Resources.Load<GameObject>(HeroSignatureSkillVfx.CrownModelResourcePath), "Modelo 3D da Coroa de Fogo ausente.");
            foreach (var p in HeroSignatureSkillVfx.Crown3DTexturePaths)
                Assert.IsNotNull(Resources.Load<Texture2D>(p), "Textura 3D da Coroa de Fogo ausente: " + p);
        }

        [Test]
        public void SkillBarIcons_ResolveToOwnTextures()
        {
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/UI/Skills/" + ClassSkillBarAndCooldownSystem.ResolveIconKey(ClonePathCatalog.SolMantoSolar)));
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/UI/Skills/" + ClassSkillBarAndCooldownSystem.ResolveIconKey("suc_focus")));
            // t822u: ícones novos servidos por nome novo em todos os caminhos (barra, árvore, tooltip, picker)
            Assert.AreEqual("Textures/UI/Skills/sol_manto_solar_coroa_fogo", SkillTreeSystem.ResolveUniqueSkillThumbnailPath(ClonePathCatalog.SolMantoSolar));
            Assert.AreEqual("Textures/UI/Skills/suc_focus_sobrecarga_raio", SkillTreeSystem.ResolveUniqueSkillThumbnailPath("suc_focus"));
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/UI/Skills/sol_manto_solar_coroa_fogo"));
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/UI/Skills/suc_focus_sobrecarga_raio"));
            Assert.AreEqual("COROA", ClassSkillBarAndCooldownSystem.ShortLabelFor(ClonePathCatalog.SolMantoSolar, "Manto da Coroa Solar", false));
            Assert.AreEqual("SOBRECARGA", ClassSkillBarAndCooldownSystem.MakeShortLabel("Sobrecarga de Núcleo"));
        }

        [Test]
        public void TryPlay_OutsidePlayMode_IsSafeNoOp()
        {
            var go = new GameObject("HeroProbe");
            try
            {
                Assert.IsNull(HeroSignatureSkillVfx.TryPlay("suc_focus", go.transform));
                Assert.IsNull(HeroSignatureSkillVfx.TryPlay("sol_pilares_fogo", go.transform));
                HeroSignatureSkillVfx.StopAll(true);
                Assert.AreEqual(0, HeroSignatureSkillVfx.ActiveCount);
            }
            finally { Object.DestroyImmediate(go); }
        }
        [Test]
        public void FlameFrameQuads4x3_ProducesTwelveDistinctUvTiles()
        {
            var quads = HeroSignatureSkillVfx.FlameFrameQuads4x3();
            Assert.AreEqual(12, quads.Length);
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < quads.Length; i++)
            {
                Assert.IsNotNull(quads[i]);
                var uvs = quads[i].uv;
                Assert.AreEqual(4, uvs.Length);
                foreach (var uv in uvs)
                {
                    Assert.That(uv.x, Is.InRange(0f, 1f));
                    Assert.That(uv.y, Is.InRange(0f, 1f));
                }
                Assert.IsTrue(seen.Add($"{uvs[0].x:0.000},{uvs[0].y:0.000}"), $"Quadro {i} duplicado");
            }
        }
    }
}
