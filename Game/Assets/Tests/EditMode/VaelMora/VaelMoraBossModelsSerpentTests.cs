using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Serpente Cósmica real: skill→clipe, IK das 3 cabeças e câmera que recua pelo tamanho dela.</summary>
    public class VaelMoraBossModelsSerpentTests
    {
        [Test]
        public void SerpentSkills_HaveClips_DesignHeight90_FacesPlusZ()
        {
            foreach (CosmicSerpentSkill s in System.Enum.GetValues(typeof(CosmicSerpentSkill)))
                if (s != CosmicSerpentSkill.Nenhuma) CollectionAssert.Contains(VaelMoraBossModels.Serpent.Clips, VaelMoraBossModels.ClipFor(s), s.ToString());
            CollectionAssert.Contains(VaelMoraBossModels.All, VaelMoraBossModels.Serpent);
            Assert.AreEqual(90f, VaelMoraBossModels.Serpent.DesignHeight);
            VaelMoraBossModelsTests.AssertFront(VaelMoraBossModels.Serpent, "head1", "coil");
        }

        [Test]
        public void SerpentCamera_PullsBackUntilHeadsAndBodyFit_ResetsWhenLookingAway()
        {
            var pivot = new Vector3(0f, 0f, 0f);
            var pts = new List<Vector3> { pivot + Vector3.up * 2f };
            for (int i = 0; i < 3; i++) { pts.Add(new Vector3(-14f + 14f * i, 70f, 40f)); pts.Add(new Vector3(-14f + 14f * i, 60f, 40f)); }
            pts.Add(new Vector3(0f, 8f, 50f)); pts.Add(new Vector3(0f, 20f, 48f));
            float s = VaelMoraSceneRuntimeController.SerpentFrameFit(pivot, 0f, pts, 16f / 9f);
            Assert.Greater(s, 0.2f, "cabeças a 70 m não cabem na câmera normal");
            Assert.Less(s, VaelMoraSceneRuntimeController.SerpentCamMaxSteps / 20f, "existe um recuo que enquadra tudo");
            VaelMoraSceneRuntimeController.SerpentCamPose(pivot, 0f, s, out var pos, out var rot);
            float tv = Mathf.Tan(VaelMoraSceneRuntimeController.SerpentCamFov * 0.5f * Mathf.Deg2Rad);
            foreach (var p in pts) { var v = Quaternion.Inverse(rot) * (p - pos); Assert.Greater(v.z, 0f); Assert.LessOrEqual(Mathf.Abs(v.y / v.z), tv, "ponto " + p); Assert.LessOrEqual(Mathf.Abs(v.x / v.z), tv * 16f / 9f, "ponto " + p); }
            Assert.AreEqual(0f, VaelMoraSceneRuntimeController.SerpentFrameFit(pivot, 180f, pts, 16f / 9f), "olhando para fora: câmera normal");
            var near = new List<Vector3> { pivot + Vector3.up * 2f, new Vector3(0f, 3f, 8f) };
            Assert.AreEqual(0f, VaelMoraSceneRuntimeController.SerpentFrameFit(pivot, 0f, near, 16f / 9f), "nada grande à vista: câmera normal");
        }

        [Test]
        public void SerpentLiveCamera_CapsPullbackAndAimWithinGreatCavern_EvenAtMaxFit()
        {
            var near = VaelMoraSceneRuntimeController.SerpentCamNearOffset;
            VaelMoraSceneRuntimeController.ComputeLiveSerpentCamera(near, 0f, out var off0, out var aim0);
            Assert.AreEqual(near, off0, "blend 0 mantém exatamente o offset do jogador");
            Assert.AreEqual(VaelMoraSceneRuntimeController.SerpentCamNearAim, aim0, "blend 0 mantém a mira normal");

            VaelMoraSceneRuntimeController.ComputeLiveSerpentCamera(near, 3f, out var offMax, out var aimMax);
            Assert.LessOrEqual(Mathf.Abs(offMax.z), VaelMoraSceneRuntimeController.SerpentLiveCamMaxPullbackMeters + 0.01f, "nunca arremessa a câmera -163 m para fora da caverna");
            Assert.LessOrEqual(offMax.y, VaelMoraSceneRuntimeController.SerpentLiveCamMaxHeightMeters + 0.01f, "nunca sobe +87 m acima da caverna");
            Assert.LessOrEqual(aimMax.y, VaelMoraSceneRuntimeController.SerpentLiveCamMaxAimY + 0.01f, "nunca aponta +75 m para o céu");

            var manualWide = new Vector3(0f, 16f, -35f);
            VaelMoraSceneRuntimeController.ComputeLiveSerpentCamera(manualWide, 1f, out var offWide, out _);
            Assert.AreEqual(-35f, offWide.z, 0.01f, "preserva zoom manual mais afastado do jogador");
        }

        [Test]
        public void SerpentModel_IkReachesGameplayHeads_AtRestAndOnSlam()
        {
            var wgo = new GameObject("W"); var w = wgo.AddComponent<VaelMoraWorld>();
            var root = new GameObject("SerpentRoot").transform;
            try
            {
                var rig = VaelMoraSerpentRig.Build(root, w);
                var sm = VaelMoraSerpentModel.Attach(rig);
                Assert.IsNotNull(sm); Assert.IsTrue(sm.Valid, "ossos body0..2 / neck{i}_{k} / head{i} / jaw{i}");
                Assert.IsFalse(rig.GetComponentsInChildren<Renderer>().Any(r => r.enabled && !r.transform.IsChildOf(sm.transform)), "procedural invisível");
                void Run(float s) { for (float t = 0f; t < s; t += 1f / 30f) { rig.Step(1f / 30f); sm.Model.DebugStep(1f / 30f); sm.Solve(); } }
                Run(1f);
                for (int i = 0; i < 3; i++) Assert.Less(sm.HeadError(i), 7f, "repouso: cabeça " + i);
                var al = VaelMoraLayout.SerpentAltar; var floor = new Vector3(al.X, 3.4f, al.Z);
                rig.SetPose(1, VaelMoraSerpentRig.HeadPose.Slam, floor + (rig.RestPosition(1) - floor).normalized * 12f);
                Run(2f);
                Assert.Less(sm.HeadError(1), 8f, "martelo: cabeça do meio no chão da praça");
                Assert.Greater(sm.HeadBone(1).position.y - VaelMoraWorldBuilder.TerrainHeight(al.X, al.Z), -2f, "não atravessa o chão");
            }
            finally { Object.DestroyImmediate(root.gameObject); Object.DestroyImmediate(wgo); }
        }
    }
}
