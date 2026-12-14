using NUnit.Framework;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Input;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Órbita 360° da câmera (t532u): clique direito vs arrastar, Ctrl, yaw livre, pitch seguro e zoom inalterado.</summary>
    public sealed class CameraOrbitTests
    {
        private static CameraOrbitGestureState.Result Step(CameraOrbitGestureState g, float t, bool pressed, bool held, bool released,
            Vector2 delta, bool ctrl = false, bool blocked = false, bool modal = false, bool middleHeld = false) =>
            g.Update(t, pressed, held, released, ctrl, delta, blocked, modal, middleHeld);

        [Test]
        public void ShortRightClick_WithoutMovement_IsAClick_AndNeverOrbits()
        {
            var g = new CameraOrbitGestureState();
            var a = Step(g, 1.00f, true, true, false, Vector2.zero);
            Assert.IsFalse(a.RightClick, "O clique só vale ao soltar.");
            Assert.AreEqual(Vector2.zero, a.OrbitDelta);
            var b = Step(g, 1.10f, false, false, true, new Vector2(2f, 1f));
            Assert.IsTrue(b.RightClick);
            Assert.AreEqual(Vector2.zero, b.OrbitDelta);
        }

        [Test]
        public void RightDrag_PastThreshold_Orbits_AndNeverClicks()
        {
            var g = new CameraOrbitGestureState();
            Step(g, 1.00f, true, true, false, Vector2.zero);
            var a = Step(g, 1.02f, false, true, false, new Vector2(10f, 0f));
            Assert.AreEqual(new Vector2(10f, 0f), a.OrbitDelta);
            Assert.IsTrue(a.Orbiting);
            var b = Step(g, 1.05f, false, true, false, new Vector2(4f, 3f));
            Assert.AreEqual(new Vector2(4f, 3f), b.OrbitDelta);
            var c = Step(g, 1.40f, false, false, true, Vector2.zero);
            Assert.IsFalse(c.RightClick, "Arrastou: soltar não dispara skill nem picker.");
            Assert.IsFalse(g.IsOrbiting);
        }

        [Test]
        public void SmallJitterUnderSixPixels_StillAClick_ButSixOrMoreIsADrag()
        {
            var g = new CameraOrbitGestureState();
            Step(g, 0f, true, true, false, Vector2.zero);
            Step(g, 0.05f, false, true, false, new Vector2(2f, 2f)); // 2,8 px
            Assert.IsTrue(Step(g, 0.10f, false, false, true, new Vector2(1f, 1f)).RightClick);

            var h = new CameraOrbitGestureState();
            Step(h, 0f, true, true, false, Vector2.zero);
            var r = Step(h, 0.05f, false, true, false, new Vector2(6f, 0f));
            Assert.AreEqual(CameraOrbitGestureState.ClickMaxPixels, 6f);
            Assert.IsTrue(r.Orbiting);
            Assert.IsFalse(Step(h, 0.10f, false, false, true, Vector2.zero).RightClick);
        }

        [Test]
        public void HeldTooLongWithoutMoving_IsNotAClick()
        {
            var g = new CameraOrbitGestureState();
            Step(g, 0f, true, true, false, Vector2.zero);
            Assert.IsFalse(Step(g, CameraOrbitGestureState.ClickMaxSeconds + 0.3f, false, false, true, Vector2.zero).RightClick);
        }

        [Test]
        public void PressStartedOverUiOrModal_NeverClicksNorOrbits()
        {
            var g = new CameraOrbitGestureState();
            Step(g, 0f, true, true, false, Vector2.zero, blocked: true);
            var drag = Step(g, 0.05f, false, true, false, new Vector2(40f, 0f), blocked: true);
            Assert.AreEqual(Vector2.zero, drag.OrbitDelta, "Ponteiro sobre UI não inicia órbita (a UI trata o clique direito).");
            Assert.IsFalse(Step(g, 0.10f, false, false, true, Vector2.zero).RightClick);

            var m = new CameraOrbitGestureState();
            var r = Step(m, 0f, true, true, false, new Vector2(30f, 0f), modal: true);
            Assert.IsFalse(r.Orbiting);
            Assert.IsFalse(Step(m, 0.05f, false, false, true, Vector2.zero, modal: true).RightClick);
        }

        [Test]
        public void DragStartedInWorld_KeepsOrbitingOverHud_ButModalCancelsIt()
        {
            var g = new CameraOrbitGestureState();
            Step(g, 0f, true, true, false, Vector2.zero);
            Step(g, 0.02f, false, true, false, new Vector2(12f, 0f));
            // O ponteiro passa por cima do HUD (worldBlocked só vale no aperto).
            var over = Step(g, 0.04f, false, true, false, new Vector2(5f, 0f), blocked: true);
            Assert.AreEqual(new Vector2(5f, 0f), over.OrbitDelta);
            var modal = Step(g, 0.06f, false, true, false, new Vector2(5f, 0f), modal: true);
            Assert.AreEqual(Vector2.zero, modal.OrbitDelta);
            Assert.IsFalse(g.IsOrbiting);
        }

        [Test]
        public void CtrlPlusMouseMove_Orbits_WithoutAnyButton()
        {
            var g = new CameraOrbitGestureState();
            var r = Step(g, 0f, false, false, false, new Vector2(7f, -3f), ctrl: true);
            Assert.AreEqual(new Vector2(7f, -3f), r.OrbitDelta);
            Assert.IsTrue(r.Orbiting);
            Assert.AreEqual(new Vector2(2f, 0f), Step(g, 0.016f, false, false, false, new Vector2(2f, 0f), ctrl: true).OrbitDelta);
            var up = Step(g, 0.032f, false, false, false, new Vector2(9f, 9f), ctrl: false);
            Assert.AreEqual(Vector2.zero, up.OrbitDelta, "Soltou o Ctrl: acabou a órbita.");
        }

        [Test]
        public void MiddleDrag_Orbits_WithoutFiringRightClick()
        {
            var g = new CameraOrbitGestureState();
            var r = Step(g, 0f, false, false, false, new Vector2(8f, -4f), middleHeld: true);
            Assert.AreEqual(new Vector2(8f, -4f), r.OrbitDelta);
            Assert.IsTrue(r.Orbiting);
            Assert.IsFalse(r.RightClick);
            var overHud = Step(g, 0.02f, false, false, false, new Vector2(3f, 2f), blocked: true, middleHeld: true);
            Assert.AreEqual(new Vector2(3f, 2f), overHud.OrbitDelta);
            var up = Step(g, 0.04f, false, false, false, new Vector2(5f, 5f), middleHeld: false);
            Assert.AreEqual(Vector2.zero, up.OrbitDelta);
            Assert.IsFalse(up.RightClick);
        }

        [Test]
        public void Ctrl_OverUi_DoesNotStart_ButOnceStartedSurvivesHudHover_AndTinyJitterIgnored()
        {
            var g = new CameraOrbitGestureState();
            Assert.AreEqual(Vector2.zero, Step(g, 0f, false, false, false, new Vector2(20f, 0f), ctrl: true, blocked: true).OrbitDelta);
            Assert.AreEqual(Vector2.zero, Step(g, 0.01f, false, false, false, new Vector2(0.2f, 0f), ctrl: true).OrbitDelta, "Tremor < 0,5 px não gira (correr com Ctrl).");
            Step(g, 0.02f, false, false, false, new Vector2(5f, 0f), ctrl: true);
            var over = Step(g, 0.03f, false, false, false, new Vector2(5f, 0f), ctrl: true, blocked: true);
            Assert.AreEqual(new Vector2(5f, 0f), over.OrbitDelta);
        }

        [Test]
        public void RightDragWithCtrl_AppliesDeltaOnlyOnce()
        {
            var g = new CameraOrbitGestureState();
            Step(g, 0f, true, true, false, Vector2.zero, ctrl: true);
            var r = Step(g, 0.02f, false, true, false, new Vector2(10f, 0f), ctrl: true);
            Assert.AreEqual(new Vector2(10f, 0f), r.OrbitDelta);
        }

        [Test]
        public void Yaw_IsFree360_NoClamp()
        {
            float yaw = -35f;
            for (int i = 0; i < 100; i++) yaw = CameraOrbitRules.ApplyYaw(yaw, 100f);
            Assert.Greater(yaw, 360f * 4f, "Várias voltas completas, sem batente.");
            Assert.AreEqual(100f * CameraOrbitRules.YawDegreesPerPixel, CameraOrbitRules.ApplyYaw(0f, 100f), 1e-4f);
            Assert.Less(CameraOrbitRules.ApplyYaw(0f, -5000f), -360f);
        }

        [Test]
        public void Pitch_AllowsFullFreeVerticalTilt_WithoutFlippingUpsideDown()
        {
            float p = 38f;
            for (int i = 0; i < 400; i++) p = CameraOrbitRules.ApplyPitch(p, 50f);
            Assert.AreEqual(CameraOrbitRules.MinPitchDegrees, p, 1e-4f);
            for (int i = 0; i < 400; i++) p = CameraOrbitRules.ApplyPitch(p, -50f);
            Assert.AreEqual(CameraOrbitRules.MaxPitchDegrees, p, 1e-4f);
            Assert.LessOrEqual(CameraOrbitRules.MinPitchDegrees, 0f, "Permite inclinação livre baixa/contra-plongée.");
            Assert.GreaterOrEqual(CameraOrbitRules.MaxPitchDegrees, 80f, "Permite visão quase top-down sem capotar.");
            Assert.Less(CameraOrbitRules.MaxPitchDegrees, 90f, "Nunca capota de cabeça para baixo.");
            Assert.AreEqual(38f, CameraOrbitRules.ClampPitch(38f), "O pitch padrão (38°) cabe na faixa.");
        }

        [Test]
        public void Damping_IsFrameRateIndependent_AndInUnitRange()
        {
            float one = CameraOrbitRules.DampingFactor(1f / 30f);
            float two = 1f - Mathf.Pow(1f - CameraOrbitRules.DampingFactor(1f / 60f), 2f);
            Assert.AreEqual(one, two, 1e-4f, "Dois frames de 60 FPS = um de 30 FPS.");
            Assert.AreEqual(0f, CameraOrbitRules.DampingFactor(0f));
            Assert.LessOrEqual(CameraOrbitRules.DampingFactor(10f), 1f);
        }

        [Test]
        public void Zoom_UsesWideFreeLimits_AndSameFormula()
        {
            // Fórmula: Clamp(dist − delta·14, min, max) com faixa livre (1,6 m .. 85 m).
            Assert.AreEqual(14f, CameraOrbitRules.ZoomUnitsPerDelta);
            Assert.AreEqual(24f - 0.5f * 14f, CameraOrbitRules.ApplyZoom(24f, 0.5f, CameraOrbitRules.MinFreeZoomDistance, CameraOrbitRules.MaxFreeZoomDistance), 1e-4f);
            Assert.AreEqual(CameraOrbitRules.MaxFreeZoomDistance, CameraOrbitRules.ApplyZoom(84f, -3f, CameraOrbitRules.MinFreeZoomDistance, CameraOrbitRules.MaxFreeZoomDistance), "Zoom out amplo até 85 m.");
            Assert.AreEqual(CameraOrbitRules.MinFreeZoomDistance, CameraOrbitRules.ApplyZoom(2f, 3f, CameraOrbitRules.MinFreeZoomDistance, CameraOrbitRules.MaxFreeZoomDistance), "Zoom in bem próximo até 1,6 m.");

            var go = new GameObject("CamOrbitZoomProbe");
            try
            {
                var ctrl = go.AddComponent<KharDunSceneRuntimeController>();
                Assert.AreEqual(CameraOrbitRules.MinFreeZoomDistance, ctrl.MinCameraDistance);
                Assert.AreEqual(CameraOrbitRules.MaxFreeZoomDistance, ctrl.MaxCameraDistance);
                Assert.AreEqual(CameraDefaultPreset.Distance, ctrl.CameraDistance);
                Assert.AreEqual(CameraDefaultPreset.PitchDegrees, ctrl.CameraPitchDegrees);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void GlobalDefault_HD2DCameraRig_And_StarMap_AllowFreeYawAndPitch()
        {
            var go = new GameObject("GlobalOrbitRigTest");
            try
            {
                var cam = go.AddComponent<Camera>();
                var rig = go.AddComponent<HD2DCameraRig>();
                rig.TargetCamera = cam;

                Assert.IsFalse(rig.IsMonsterMapHeightLocked, "Por padrão global a câmera deve permitir mover em qualquer direção (yaw + pitch).");

                float initialPitch = rig.PitchDegrees;
                rig.ApplyFree360OrbitInput(75f, -18f, 0f);
                rig.UpdateTransformNow();
                Assert.AreNotEqual(initialPitch, rig.PitchDegrees, "Pitch vertical livre deve responder no modo padrão global.");

                rig.IsStarMapView = true;
                rig.UpdateTransformNow();
                float starPitchBefore = rig.PitchDegrees;
                rig.ApplyFree360OrbitInput(120f, 16f, 0f);
                rig.UpdateTransformNow();
                Assert.AreNotEqual(starPitchBefore, rig.PitchDegrees, "Mapa Estelar também deve permitir mover pitch + yaw com botão direito.");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void CustomPitchRange_And_MenuHeroStage_SupportAnyDirectionOrbit()
        {
            Assert.AreEqual(6f, CameraOrbitRules.ApplyPitch(10f, 500f, 6f, 74f), 1e-4f);
            Assert.AreEqual(74f, CameraOrbitRules.ApplyPitch(60f, -500f, 6f, 74f), 1e-4f);

            var holder = new GameObject("MenuStageOrbitTest");
            try
            {
                var stage = holder.AddComponent<PlanetDiscover.Presentation.UI.Hero3DInspectionStage>();
                stage.EnsureBuilt();
                stage.OrbitCamera(40f, 15f);
                Assert.AreEqual(15f, stage.OrbitPitchDegrees, 0.01f);
                stage.ResetCameraOrbit();
                Assert.AreEqual(0f, stage.OrbitPitchDegrees, 0.01f);
                Assert.AreEqual(PlanetDiscover.Presentation.UI.Hero3DInspectionStage.DefaultYawDegrees, stage.YawDegrees, 0.01f);
            }
            finally
            {
                var root = GameObject.Find("Hero3DInspectionStageRoot");
                if (root != null) Object.DestroyImmediate(root);
                Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void MotherShipInterior_CameraLaw_StaysFixedInsideSmallShipRooms()
        {
            var go = new GameObject("MotherShipCameraLawTest");
            try
            {
                var ship = go.AddComponent<MotherShipInteriorRuntimeController>();
                Assert.IsTrue(ship.IsFixedInteriorCamera,
                    "Lei de Câmera: apenas dentro da Nave-Mãe (cenário interno pequeno) a câmera permanece fixa; nos mapas abertos a câmera segue livre.");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
