using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Rei Glob real: skill→clipe, corpo mole, tinta e contorno que atravessa o vórtice.</summary>
    public class VaelMoraBossModelsGlobTests
    {
        [Test]
        public void GlobSkills_HaveClips_CoreOpen_FacesPlusZ()
        {
            foreach (GlobSkill s in System.Enum.GetValues(typeof(GlobSkill)))
                if (s != GlobSkill.Nenhuma) CollectionAssert.Contains(VaelMoraBossModels.Glob.Clips, VaelMoraBossModels.ClipFor(s), s.ToString());
            CollectionAssert.Contains(VaelMoraBossModels.Glob.Clips, "CerneAberto"); CollectionAssert.Contains(VaelMoraBossModels.All, VaelMoraBossModels.Glob);
            Assert.AreEqual(6.5f, VaelMoraBossModels.Glob.DesignHeight);
            VaelMoraBossModelsTests.AssertFront(VaelMoraBossModels.Glob, "jaw", "body");
        }

        [Test]
        public void GlobModel_SoftBodyBlendShapes_AndRematchTint()
        {
            var holder = new GameObject("GlobBody").transform; holder.localScale = new Vector3(7f, 7f, 1.6f);
            try
            {
                var m = VaelMoraBossModel.Spawn(VaelMoraBossModels.Glob, holder, new Vector3(0f, -0.45f, 0f), Quaternion.Euler(0f, 180f, 0f));
                Assert.IsNotNull(m); Assert.IsTrue(m.HasSoftBody, "Glob importa Squash/Stretch/Inflate");
                m.Kick(1f); for (int i = 0; i < 6; i++) m.StepSoftBody(1f / 30f);
                Assert.Greater(m.Squash, 0.05f);
                for (int i = 0; i < 120; i++) m.StepSoftBody(1f / 30f);
                Assert.Less(Mathf.Abs(m.Squash), 0.05f, "mola amortecida volta ao repouso");
                m.SetTint(VaelMoraSceneRuntimeController.RematchTint, VaelMoraSceneRuntimeController.RematchEmission); Assert.IsTrue(m.Tinted);
                m.SetTint(null); Assert.IsFalse(m.Tinted);
                m.EnableRim(VaelMoraBossModels.GlobRim, VaelMoraBossModels.GlobRimBase); Assert.IsTrue(m.HasRim, "shader " + VaelMoraBossModel.RimShader);
                Assert.IsTrue(m.GetComponentsInChildren<SkinnedMeshRenderer>().All(r => r.sharedMaterials.Length == 2 && r.sharedMaterials[1].renderQueue > 3000), "contorno depois dos transparentes (vórtice)");
                m.SetRimBoost(VaelMoraBossModels.GlobRimVortex); for (int i = 0; i < 30; i++) m.DebugStep(1f / 30f);
                Assert.Greater(m.Rim, VaelMoraBossModels.GlobRimBase + 0.8f, "vórtice cobre o corpo: contorno reforçado");
                m.SetRimEnabled(false); m.SetRimBoost(1f); m.DebugStep(1f / 30f); Assert.AreEqual(0f, m.Rim, "titã 12x atrás do fundo: sem contorno");
                Assert.IsTrue(VaelMoraSceneRuntimeController.GlobRimCovered(GlobSkill.Esmagamento) && VaelMoraSceneRuntimeController.GlobRimCovered(GlobSkill.TudoQueAfunda));
                var smr = m.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name.EndsWith("_LOD0")); var baked = new Mesh(); smr.BakeMesh(baked, true);
                float minZ = baked.vertices.Min(v => smr.transform.localToWorldMatrix.MultiplyPoint3x4(v).z); Object.DestroyImmediate(baked);
                Assert.Greater(minZ, -0.5f * 1.6f, "corpo do Glob não sai da caixa do corpo (atrás do plano de jogo)");
            }
            finally { Object.DestroyImmediate(holder.gameObject); }
        }
    }
}
