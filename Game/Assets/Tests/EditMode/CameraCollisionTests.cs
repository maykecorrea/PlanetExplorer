using NUnit.Framework;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Colisão da câmera tática: obstáculo aproxima, sem obstáculo devolve o zoom, limites intactos.</summary>
    public sealed class CameraCollisionTests
    {
        private Scene _scene;

        [SetUp]
        public void SetUp()
        {
#if UNITY_EDITOR
            _scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
#else
            _scene = SceneManager.CreateScene("CameraCollisionTest");
            SceneManager.SetActiveScene(_scene);
#endif
        }

        [TearDown]
        public void TearDown()
        {
            var roots = _scene.IsValid() ? _scene.GetRootGameObjects() : new GameObject[0];
            for (int i = 0; i < roots.Length; i++)
                if (roots[i] != null) Object.DestroyImmediate(roots[i]);
        }

        private static GameObject PlaceBox(string name, Vector3 pos, Vector3 size, int layer, bool trigger = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = layer;
            go.transform.position = pos;
            go.transform.localScale = size;
            var col = go.GetComponent<BoxCollider>();
            col.isTrigger = trigger;
            Physics.SyncTransforms();
            return go;
        }

        private static float Resolve(Vector3 focus, Quaternion rot, float desired, float min, float pitch, Transform[] ignore = null)
        {
            Physics.SyncTransforms();
            return CameraCollisionRules.ResolveDistance(focus, rot, desired, min, pitch, ignore);
        }

        [Test]
        public void ZoomLimits_MatchUnlockedFreeCameraBounds()
        {
            Assert.AreEqual(14f, CameraOrbitRules.ZoomUnitsPerDelta);
            Assert.AreEqual(24f - 0.5f * 14f, CameraOrbitRules.ApplyZoom(24f, 0.5f, CameraOrbitRules.MinFreeZoomDistance, CameraOrbitRules.MaxFreeZoomDistance), 1e-4f);
            Assert.AreEqual(CameraOrbitRules.MaxFreeZoomDistance, CameraOrbitRules.ApplyZoom(84f, -3f, CameraOrbitRules.MinFreeZoomDistance, CameraOrbitRules.MaxFreeZoomDistance), "Zoom out livre até 85 m.");
            Assert.AreEqual(CameraOrbitRules.MinFreeZoomDistance, CameraOrbitRules.ApplyZoom(2f, 3f, CameraOrbitRules.MinFreeZoomDistance, CameraOrbitRules.MaxFreeZoomDistance), "Zoom in livre até 1,6 m.");

            var go = new GameObject("CamCollisionZoomProbe");
            try
            {
                var ctrl = go.AddComponent<KharDunSceneRuntimeController>();
                Assert.AreEqual(CameraOrbitRules.MinFreeZoomDistance, ctrl.MinCameraDistance);
                Assert.AreEqual(CameraOrbitRules.MaxFreeZoomDistance, ctrl.MaxCameraDistance);
                Assert.AreEqual(CameraDefaultPreset.Distance, ctrl.CameraDistance, "Preset padrão atrás do herói (t666u), não mais o isométrico 24 m.");
                Assert.AreEqual(CameraDefaultPreset.PitchDegrees, ctrl.CameraPitchDegrees);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void EnvironmentMask_IsOnlyDefaultAndWorldObstacle()
        {
            int mask = CameraCollisionRules.EnvironmentLayerMask;
            Assert.AreNotEqual(0, mask & (1 << 0), "Default (paredes/teto/chão da caverna).");
            int world = SolidWorldPropColliders.ObstacleLayerIndex;
            if (world > 0) Assert.AreNotEqual(0, mask & (1 << world), "WorldObstacle (rochas/props).");
            Assert.AreEqual(0, mask & (1 << 1), "TransparentFX / VFX de fora.");
            Assert.AreEqual(0, mask & (1 << 2), "Ignore Raycast: paredões da borda já somem no KharDunEdgeOccluderFader.");
            Assert.AreEqual(0, mask & (1 << 4), "Water de fora.");
            Assert.AreEqual(0, mask & (1 << 5), "UI de fora.");
            Assert.IsTrue(CameraCollisionRules.LayerBitIsEnvironment(0));
            Assert.IsFalse(CameraCollisionRules.LayerBitIsEnvironment(2));
        }

        [Test]
        public void NoObstacle_KeepsDesiredZoomDistance()
        {
            Vector3 focus = Vector3.zero;
            Quaternion rot = Quaternion.Euler(38f, 0f, 0f);
            Assert.AreEqual(24f, Resolve(focus, rot, 24f, 12f, 38f), 0.02f);
        }

        [Test]
        public void ObstacleOnArm_PullsCameraCloser_ButNotBelowMinZoom()
        {
            Vector3 focus = Vector3.zero;
            const float pitch = 38f;
            const float desired = 24f;
            const float min = 12f;
            Quaternion rot = Quaternion.Euler(pitch, 0f, 0f);
            Vector3 arm = -(rot * Vector3.forward);
            PlaceBox("Wall", focus + arm * 16f, new Vector3(6f, 6f, 1.2f), 0);

            float d = Resolve(focus, rot, desired, min, pitch);
            Assert.Less(d, desired - 1f, "A parede no braço aproxima a câmera.");
            Assert.GreaterOrEqual(d, min, "Nunca abaixo do zoom mínimo.");
            Assert.Greater(d, 12.5f);
            Assert.Less(d, 16.5f);
        }

        [Test]
        public void ObstacleCloserThanMinZoom_ClampsToMin()
        {
            Vector3 focus = Vector3.zero;
            const float pitch = 38f;
            Quaternion rot = Quaternion.Euler(pitch, 0f, 0f);
            Vector3 arm = -(rot * Vector3.forward);
            PlaceBox("CloseWall", focus + arm * 8f, new Vector3(6f, 6f, 1.2f), 0);

            float d = Resolve(focus, rot, 24f, 12f, pitch);
            Assert.AreEqual(12f, d, 0.05f, "Obstáculo mais perto que o mínimo: fica no mínimo, não entra em 1ª pessoa.");
        }

        [Test]
        public void RemovingObstacle_ReturnsToDesired_AndSmoothReleaseHasNoPop()
        {
            Vector3 focus = Vector3.zero;
            const float pitch = 38f;
            const float desired = 24f;
            Quaternion rot = Quaternion.Euler(pitch, 0f, 0f);
            Vector3 arm = -(rot * Vector3.forward);
            var wall = PlaceBox("TempWall", focus + arm * 16f, new Vector3(6f, 6f, 1.2f), 0);

            float blocked = Resolve(focus, rot, desired, 12f, pitch);
            Assert.Less(blocked, desired - 1f);

            Object.DestroyImmediate(wall);
            Physics.SyncTransforms();
            float clear = Resolve(focus, rot, desired, 12f, pitch);
            Assert.AreEqual(desired, clear, 0.02f, "Sem obstáculo, volta à distância do zoom.");

            float s = blocked;
            for (int i = 0; i < 8; i++)
            {
                float n = CameraCollisionRules.SmoothDistance(s, clear, 1f / 60f);
                Assert.GreaterOrEqual(n, s - 1e-5f, "A saída nunca recua (sem jitter).");
                Assert.Less(n, clear, "A saída é suave: não salta o zoom num único frame.");
                s = n;
            }
            for (int i = 0; i < 180; i++)
                s = CameraCollisionRules.SmoothDistance(s, clear, 1f / 60f);
            Assert.AreEqual(clear, s, 0.05f, "Depois de uns instantes chega na distância do zoom.");
        }

        [Test]
        public void Smooth_PullsInFasterThanItReleases()
        {
            const float from = 24f, to = 14f, dt = 1f / 60f;
            float inStep = from - CameraCollisionRules.SmoothDistance(from, to, dt);
            float outStep = CameraCollisionRules.SmoothDistance(to, from, dt) - to;
            Assert.Greater(inStep, outStep * 2f, "Entrada rápida, saída suave.");
            Assert.AreEqual(to, CameraCollisionRules.SmoothDistance(float.NaN, to, dt));
            Assert.AreEqual(from, CameraCollisionRules.SmoothDistance(from, to, 0f));
        }

        [Test]
        public void TriggerAndIgnoreRaycastAndVfx_DoNotPull()
        {
            Vector3 focus = Vector3.zero;
            const float pitch = 38f;
            Quaternion rot = Quaternion.Euler(pitch, 0f, 0f);
            Vector3 arm = -(rot * Vector3.forward);
            Vector3 pos = focus + arm * 16f;

            PlaceBox("TriggerVolume", pos, new Vector3(6f, 6f, 1.2f), 0, trigger: true);
            Assert.AreEqual(24f, Resolve(focus, rot, 24f, 12f, pitch), 0.05f, "Trigger não puxa a câmera.");

            PlaceBox("EdgeOccluder", pos, new Vector3(6f, 6f, 1.2f), 2);
            Assert.AreEqual(24f, Resolve(focus, rot, 24f, 12f, pitch), 0.05f,
                "Paredão de borda (Ignore Raycast) não puxa: o fader já o esconde.");

            PlaceBox("Vfx", pos, new Vector3(6f, 6f, 1.2f), 1);
            Assert.AreEqual(24f, Resolve(focus, rot, 24f, 12f, pitch), 0.05f);
        }

        [Test]
        public void WorldObstacleLayer_DoesPull()
        {
            int world = SolidWorldPropColliders.ObstacleLayerIndex;
            if (world <= 0) Assert.Ignore("Layer WorldObstacle ausente neste projeto.");
            Vector3 focus = Vector3.zero;
            const float pitch = 38f;
            Quaternion rot = Quaternion.Euler(pitch, 0f, 0f);
            Vector3 arm = -(rot * Vector3.forward);
            PlaceBox("Rock", focus + arm * 16f, new Vector3(6f, 6f, 1.2f), world);
            float d = Resolve(focus, rot, 24f, 12f, pitch);
            Assert.Less(d, 23f);
            Assert.GreaterOrEqual(d, 12f);
        }

        [Test]
        public void HeroColliderOnTheArm_IsIgnored()
        {
            Vector3 focus = Vector3.zero;
            const float pitch = 38f;
            Quaternion rot = Quaternion.Euler(pitch, 0f, 0f);
            Vector3 arm = -(rot * Vector3.forward);
            var hero = PlaceBox("HeroBody", focus + arm * 2.0f, new Vector3(0.8f, 1.8f, 0.8f), 0);
            Assert.AreEqual(24f, Resolve(focus, rot, 24f, 12f, pitch, new[] { hero.transform }), 0.05f);
        }

        [Test]
        public void SpiritGlideBelowMin_IsNotRaisedByCollisionFloor()
        {
            // A troca de líder pode pedir Min*0,82: a colisão não sobe essa distância na ausência de parede.
            float desired = 12f * 0.82f;
            Assert.AreEqual(desired, CameraCollisionRules.CollisionFloor(desired, 12f), 1e-4f);
            Assert.AreEqual(desired, CameraCollisionRules.ClampResolved(24f, desired, 12f), 1e-4f);
            Assert.AreEqual(12f, CameraCollisionRules.CollisionFloor(24f, 12f), 1e-4f);
        }

        [Test]
        public void ExistingEdgeOccluderFader_StillHandlesThinWallFade()
        {
            Assert.AreEqual(2, KharDunEdgeOccluderFader.OccluderLayer,
                "O sistema já existente de fade (ShadowsOnly) cobre os paredões finos da borda; a colisão não compete com ele.");
        }

        [Test]
        public void SmartYawOffsetOrder_PrefersPreviousSideToPreventFlicker()
        {
            var buf = new float[8];
            Assert.AreEqual(8, CameraCollisionRules.BuildPreferredYawOffsetOrder(0f, buf));
            Assert.AreEqual(18f, buf[0], 1e-4f);
            Assert.AreEqual(-18f, buf[1], 1e-4f);

            Assert.AreEqual(8, CameraCollisionRules.BuildPreferredYawOffsetOrder(-20f, buf));
            Assert.AreEqual(-18f, buf[0], 1e-4f);
            Assert.AreEqual(18f, buf[1], 1e-4f);
            Assert.AreEqual(-68f, buf[6], 1e-4f);
            Assert.AreEqual(68f, buf[7], 1e-4f);
        }

        [Test]
        public void SmoothSmartYawOffset_DodgesFasterThanItReturnsToFreeYaw()
        {
            const float dt = 1f / 60f;
            float dodgeStep = CameraCollisionRules.SmoothSmartYawOffset(0f, 34f, dt);
            float returnStep = 34f - CameraCollisionRules.SmoothSmartYawOffset(34f, 0f, dt);
            Assert.Greater(dodgeStep, returnStep * 2f, "Desvia rápido ao detectar parede e retorna suave ao yaw livre do jogador.");
            Assert.AreEqual(18f, CameraCollisionRules.SmoothSmartYawOffset(float.NaN, 18f, dt));
            Assert.AreEqual(12f, CameraCollisionRules.SmoothSmartYawOffset(12f, 34f, 0f));

            float s = 34f;
            for (int i = 0; i < 180; i++) s = CameraCollisionRules.SmoothSmartYawOffset(s, 0f, dt);
            Assert.AreEqual(0f, s, 0.05f, "Quando a visão limpa, retorna exatamente ao yaw manual (0 offset).");
        }

        [Test]
        public void SmartPoseIntelligent_UnobstructedNegativePitch_StaysUntouched()
        {
            Vector3 aimOrigin = new Vector3(0f, 1.35f, 0f);
            CameraCollisionRules.ResolveSmartCameraPoseIntelligent(
                aimOrigin, 45f, -6f, 10f, 1.6f, CameraCollisionRules.EmergencyMinDistance, 0f, null,
                out float yawOff, out float resolvedPitch, out float resolvedDist, floorMinY: 0.42f);
            Assert.AreEqual(0f, yawOff, 1e-4f);
            Assert.AreEqual(-6f, resolvedPitch, 1e-4f, "Sem obstáculo, CAM LIVRE preserva inclusive pitch negativo.");
            Assert.AreEqual(10f, resolvedDist, 1e-4f);
        }

        [Test]
        public void SmartPoseIntelligent_TallWallDirectlyBehindHero_DodgesLaterallyInYaw()
        {
            Vector3 aimOrigin = new Vector3(0f, 1.35f, 0f);
            Quaternion baseRot = Quaternion.Euler(18f, 0f, 0f);
            Vector3 arm = -(baseRot * Vector3.forward);
            // Paredão largo/alto logo atrás do herói (não dá para passar por cima em elevação moderada).
            PlaceBox("TallCliffWall", aimOrigin + arm * 2.5f + Vector3.up * 6f, new Vector3(5f, 20f, 1.4f), 0);
            Physics.SyncTransforms();

            CameraCollisionRules.ResolveSmartCameraPoseIntelligent(
                aimOrigin, 0f, 18f, 10f, 1.6f, CameraCollisionRules.EmergencyMinDistance, 0f, null,
                out float yawOff, out float resolvedPitch, out float resolvedDist, floorMinY: 0.42f);
            Assert.Greater(Mathf.Abs(yawOff), 1f, "Diante de paredão alto, desvia lateralmente em yaw sem alterar o alvo manual.");
            Assert.Greater(resolvedDist, 5f, "Mantém ótimo enquadramento contornando o penhasco.");
            Assert.LessOrEqual(resolvedPitch, CameraCollisionRules.MaxSmartPitchDegrees);
        }

        [Test]
        public void SmartPoseIntelligent_TightEnclosedBox_PullsBelowMinDistanceToEmergencyFloor()
        {
            Vector3 aimOrigin = new Vector3(0f, 1.35f, 0f);
            // Caixa apertada fechando todos os lados a ~1,4 m (menor que minDistance = 2,2 m).
            PlaceBox("Back", aimOrigin + new Vector3(0f, 0f, -1.4f), new Vector3(6f, 6f, 0.4f), 0);
            PlaceBox("Left", aimOrigin + new Vector3(-1.4f, 0f, 0f), new Vector3(0.4f, 6f, 6f), 0);
            PlaceBox("Right", aimOrigin + new Vector3(1.4f, 0f, 0f), new Vector3(0.4f, 6f, 6f), 0);
            PlaceBox("Top", aimOrigin + new Vector3(0f, 1.4f, 0f), new Vector3(6f, 0.4f, 6f), 0);
            Physics.SyncTransforms();

            CameraCollisionRules.ResolveSmartCameraPoseIntelligent(
                aimOrigin, 0f, 18f, 8f, 2.2f, CameraCollisionRules.EmergencyMinDistance, 0f, null,
                out _, out _, out float resolvedDist, floorMinY: 0.42f);
            Assert.Less(resolvedDist, 2.2f, "Em beco apertado, puxa abaixo do zoom mínimo em vez de atravessar a parede.");
            Assert.GreaterOrEqual(resolvedDist, CameraCollisionRules.EmergencyMinDistance - 0.01f);
        }

        [Test]
        public void ComputeAimHeight_MatchesCloseAndFarRanges()
        {
            float nearH = CameraCollisionRules.ComputeAimHeight(1.6f, 1.6f);
            float farH = CameraCollisionRules.ComputeAimHeight(12f, 1.6f);
            Assert.AreEqual(1.55f, nearH, 0.01f);
            Assert.AreEqual(1.22f, farH, 0.01f);
        }

        [Test]
        public void FreeManualMode_NeverMutatesTargetYawOrPitch_WhenMoving()
        {
            float grace = 0f, yaw = 123f, pitch = -4f;
            for (int i = 0; i < 60; i++)
            {
                CameraAutoFollowRules.StepFluidFollow(
                    CameraFollowMode.FreeManual, 1f / 60f, false, true, true,
                    Vector3.forward, Vector3.right, ref grace, ref yaw, ref pitch);
            }
            Assert.AreEqual(123f, yaw, 1e-4f, "Em CAM LIVRE, andar/combater nunca gira o yaw manual.");
            Assert.AreEqual(-4f, pitch, 1e-4f, "Em CAM LIVRE, andar/combater nunca puxa o pitch manual.");
        }
    }
}
