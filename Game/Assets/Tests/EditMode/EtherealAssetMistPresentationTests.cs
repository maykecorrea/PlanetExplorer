using NUnit.Framework;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class EtherealAssetMistPresentationTests
    {
        [Test]
        public void EtherealAssetMistAuraController_BuildsSoftMistAndFloatingParticlesAndRespondsToIntensityAndTint()
        {
            var monolith = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            monolith.name = "TestCrimsonMonolith";
            monolith.transform.localScale = new Vector3(1.6f, 3.2f, 1.6f);
            try
            {
                var ctrl = EtherealAssetMistAuraController.Attach(monolith, EtherealMistTheme.CrimsonMonolith, 1.0f, 0.90f);
                Assert.IsNotNull(ctrl);
                Assert.IsTrue(ctrl.IsConfigured);
                Assert.AreEqual(EtherealMistTheme.CrimsonMonolith, ctrl.ActiveTheme);
                Assert.AreEqual(2, ctrl.MistLayerCount, "Deve construir névoa primária + névoa secundária complementar.");
                Assert.IsTrue(ctrl.HasFloatingParticles, "Deve construir pétalas/brasas leves + micro-poeira estelar.");
                Assert.LessOrEqual(ctrl.PrimaryMistColor.a, EtherealAssetMistRules.MaxSoftMistAlpha);
                Assert.Greater(ctrl.MeasuredAssetHeight, 2.0f);

                // Chamada idempotente não duplica filhos!
                var ctrl2 = EtherealAssetMistAuraController.Attach(monolith, EtherealMistTheme.CrimsonMonolith, 1.0f, 0.90f);
                Assert.AreSame(ctrl, ctrl2);

                // Sem colisores extras no VFX (não bloqueia jogador nem raycasts!)
                var auraRoot = monolith.transform.Find(EtherealAssetMistAuraController.ChildRootName);
                Assert.IsNotNull(auraRoot);
                Assert.AreEqual(0, auraRoot.GetComponentsInChildren<Collider>(true).Length);

                // Mudança dinâmica de cor e intensidade
                ctrl.SetDynamicTint(new Color(0.15f, 0.92f, 0.65f));
                Assert.Greater(ctrl.PrimaryMistColor.g, 0.65f);
                ctrl.SetIntensity(0.40f);
                Assert.AreEqual(0.40f, ctrl.Intensity01, 0.001f);
                ctrl.StepSimulation(0.25f);
            }
            finally
            {
                Object.DestroyImmediate(monolith);
            }
        }

        [Test]
        public void CheckpointMonolithVisual_AutoAttachesEtherealMistAndScalesIntensityOnActivation()
        {
            var go = new GameObject("TestCheckpointMonolith");
            try
            {
                var cp = go.AddComponent<CheckpointMonolithVisual>();
                cp.SetActivated(false, instant: true);
                cp.StepForCapture(0.05f);
                Assert.IsNotNull(cp.EtherealMist, "CheckpointMonolithVisual deve acoplar névoa etérea automaticamente.");
                float dormantIntensity = cp.EtherealMist.Intensity01;

                cp.SetActivated(true, instant: true);
                cp.StepForCapture(0.05f);
                Assert.Greater(cp.EtherealMist.Intensity01, dormantIntensity,
                    "Ativar o monólito de checkpoint deve intensificar suavemente a névoa etérea e partículas.");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
