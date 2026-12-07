using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Pontos de contato da integração (integ/build-0712): adaptador arena→boss, portão da história e teclas Z/U.</summary>
    public class VaelMoraIntegrationContractTests
    {
        [Test]
        public void RigAdapter_FourActiveNiches_RingBandsBetweenMidpoints_SpawnOnDais()
        {
            var root = new GameObject("ArenaRoot");
            try
            {
                root.transform.position = new Vector3(10f, 0f, 20f);
                var rig = root.AddComponent<VaelArenaRig>();
                float[] radii = { 2f, 4f, 8f };
                var rings = new Renderer[radii.Length];
                for (int i = 0; i < radii.Length; i++) { var g = new GameObject("Ring" + i); g.transform.SetParent(root.transform, false); rings[i] = g.AddComponent<MeshRenderer>(); }
                rig.Rings = rings; rig.RingRadii = radii;
                for (int i = 0; i < 12; i++)
                {
                    var n = new GameObject("Niche" + i); n.transform.SetParent(root.transform, false);
                    rig.Niches.Add(new VaelArenaNiche { Index = i, AngleDeg = i * 30f, Root = n.transform, Crystal = n.transform, BeamOrigin = n.transform, CrystalRenderers = new Renderer[0] });
                }
                rig.Init();
                var a = VaelArenaRigAdapter.Attach(rig);
                Assert.IsNotNull(a);
                Assert.AreEqual(4, a.NicheCrystals.Count, "o design pede 4 feixes (nichos 45/135/225/315°)");
                Assert.AreEqual(3, a.ArenaRings.Count);
                Assert.AreEqual(0f, a.ArenaRings[0].InnerRadius, 1e-4f);
                Assert.AreEqual(3f, a.ArenaRings[0].OuterRadius, 1e-4f);
                Assert.AreEqual(3f, a.ArenaRings[1].InnerRadius, 1e-4f);
                Assert.AreEqual(6f, a.ArenaRings[1].OuterRadius, 1e-4f);
                Assert.AreEqual(10f, a.ArenaRings[2].OuterRadius, 1e-4f);
                Assert.AreEqual(root.transform.position.y + VaelMoraWorldBuilder.ArenaDaisTop, a.BossSpawn.position.y, 1e-4f);
                Assert.AreEqual(VaelMoraWorldBuilder.BossSpawnYaw, a.BossSpawn.eulerAngles.y, 0.01f);
                Assert.DoesNotThrow(() => { a.SetRingGlow(1, Color.yellow, 3f); a.SetNicheGlow(2, Color.cyan, 4f); a.SetNicheGlow(9, Color.cyan, 4f); });
                var geo = VaelArenaUtil.ToGeometry(a);
                Assert.AreEqual(4, geo.Niches.Count);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void RigAdapter_WithoutArenaArt_FallsBackToProxy()
        {
            Assert.IsNull(VaelArenaRigAdapter.Attach(null));
            var go = new GameObject("EmptyRig");
            try { Assert.IsNull(VaelArenaRigAdapter.Attach(go.AddComponent<VaelArenaRig>())); }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void StoryGate_OpensOnlyAfterPreviousPhase()
        {
            try
            {
                VaelMoraFeatureRules.ResetStoryGateForTests();
                Assert.IsFalse(VaelMoraFeatureRules.IsUnlockedByStory(false));
                Assert.IsFalse(VaelMoraFeatureRules.OpenStoryGate(false), "sem a fase anterior concluída o portão fica fechado");
                Assert.IsTrue(VaelMoraFeatureRules.OpenStoryGate(true));
                Assert.IsTrue(VaelMoraFeatureRules.StoryGateOpen);
            }
            finally { VaelMoraFeatureRules.ResetStoryGateForTests(); }
        }

        [Test]
        public void Keys_TimeShiftU_TacticalPauseZ()
        {
            var go = new GameObject("Ctrl");
            try
            {
                var c = go.AddComponent<VaelMoraSceneRuntimeController>();
                Assert.AreEqual(UnityEngine.InputSystem.Key.U, c.TimeShiftKey, "Z é da Pausa Tática no jogo todo");
                Assert.AreEqual(UnityEngine.InputSystem.Key.Z, c.TacticalPauseKey);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
