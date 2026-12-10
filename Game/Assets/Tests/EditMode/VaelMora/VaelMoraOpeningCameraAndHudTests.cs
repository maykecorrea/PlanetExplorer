using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>
    /// Regressão da abertura do mapa Vael-Mora:
    /// 1) Câmera inicial jamais pode ficar em (0,0,0) (canto do terreno/borda) nem colidir com a nave pousada;
    /// 2) Recuo de colisão nunca empurra a câmera para dentro de rochas/paredes próximas;
    /// 3) Altura mínima do terreno impede que a câmera mergulhe sob o solo;
    /// 4) Caixa de diálogo no modo HUD unificado usa ScreenSpaceOverlay (sortingOrder > 100) acima da barra de HP/MP/skills.
    /// </summary>
    public sealed class VaelMoraOpeningCameraAndHudTests
    {
        [Test]
        public void OpeningArrivalCamera_StaysClearOfOriginCornerAndLandingShip()
        {
            var sp = VaelMoraLayout.PlayerSpawn;
            float gy = VaelMoraWorldBuilder.TerrainHeight(sp.X, sp.Z);
            var pivot = new Vector3(sp.X, gy + 0.9f, sp.Z);

            Vector3 arrivalOffset = VaelMoraSceneRuntimeController.ComputeSurfaceFollowOffset(
                VaelMoraSceneRuntimeController.ArrivalCutscenePitchDegrees,
                VaelMoraSceneRuntimeController.ArrivalCutsceneDistanceMeters);
            arrivalOffset = VaelMoraSceneRuntimeController.ApplyTerrainFloorClearance(
                pivot, Quaternion.identity, arrivalOffset, VaelMoraWorldBuilder.TerrainHeight);

            Vector3 camPos = pivot + arrivalOffset;

            // Nunca pode ficar perto de (0, 0, 0) (canto do paredão da borda do mapa)
            Assert.Greater(Vector2.Distance(new Vector2(camPos.x, camPos.z), Vector2.zero), 200f);
            // Fica atrás do PlayerSpawn (Z=58) mas com folga limpa à frente do bico da nave pousada (LandingShip Z=34, bico ~44.85)
            Assert.That(camPos.z, Is.InRange(46.5f, 54.0f));
            Assert.GreaterOrEqual(camPos.y, VaelMoraWorldBuilder.TerrainHeight(camPos.x, camPos.z) + 2.5f);
        }

        [Test]
        public void ClampSurfaceCollisionDistance_NeverPushesCameraPastObstacle()
        {
            // Antes, Clamp(..., MinSurfaceCamDistance = 1.6f, desiredLen) empurrava a câmera PARA DENTRO de paredes a 1.0 m
            float closeWallHit = 1.0f;
            float clamped = VaelMoraSceneRuntimeController.ClampSurfaceCollisionDistance(closeWallHit, 12.2f);
            Assert.Less(clamped, closeWallHit, "Câmera deve parar ANTES do ponto de impacto, nunca atravessá-lo");
            Assert.GreaterOrEqual(clamped, 0.25f);

            float veryCloseHit = 0.4f;
            float clampedTight = VaelMoraSceneRuntimeController.ClampSurfaceCollisionDistance(veryCloseHit, 12.2f);
            Assert.Less(clampedTight, veryCloseHit);
        }

        [Test]
        public void ApplyTerrainFloorClearance_LiftsCameraAboveSteepTerrain()
        {
            var pivot = new Vector3(250f, 1.0f, 58f);
            var lowOffset = new Vector3(0f, 0.35f, -10f);
            Vector3 lifted = VaelMoraSceneRuntimeController.ApplyTerrainFloorClearance(
                pivot, Quaternion.identity, lowOffset, (x, z) => 4.0f);

            float worldCamY = pivot.y + lifted.y;
            Assert.GreaterOrEqual(worldCamY, 4.0f + VaelMoraSceneRuntimeController.SurfaceCameraTerrainClearanceMeters - 1e-3f);
        }

        [Test]
        public void VaelMoraHud_UnifiedMode_RendersOverlayAboveBottomVitalsBar()
        {
            var camGo = new GameObject("TestCam_VaelMoraHud");
            var cam = camGo.AddComponent<Camera>();
            VaelMoraHud hud = null;
            try
            {
                hud = VaelMoraHud.Create(cam);
                hud.EnableUnifiedHudMode();

                Assert.IsTrue(hud.IsUnifiedHudMode);
                Assert.IsNotNull(hud.HudCanvas);
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, hud.HudCanvas.renderMode,
                    "HUD de diálogo precisa ser ScreenSpaceOverlay para ficar acima do _unifiedHudCanvas (Overlay 100)");
                Assert.Greater(hud.HudCanvas.sortingOrder, 100);

                var rt = hud.DialoguePanelRect;
                Assert.IsNotNull(rt);
                float bottomY = rt.anchoredPosition.y - rt.sizeDelta.y * 0.5f;
                float topY = rt.anchoredPosition.y + rt.sizeDelta.y * 0.5f;
                Assert.GreaterOrEqual(bottomY, 200f, "Caixa de diálogo precisa ficar estritamente acima da barra inferior de HP/MP/skills");
                Assert.LessOrEqual(topY, 470f, "Caixa de diálogo compacta preserva a visão da cena 3D acima");

                // Verifica narração sem falante (Cena1Chegada), fala com personagem e escolha com opções (Tribunal)
                hud.ShowDialogue("", "A rampa da nave desce.", "", null, -1f);
                Assert.IsTrue(hud.DialogueVisible);
                hud.ShowDialogue("Valerius", "olhando o horizonte", "O ácido não é natural daqui.", null, -1f);
                Assert.IsTrue(hud.DialogueVisible);
                hud.ShowDialogue("Cabeça do Passado", "Rodada 1/5", "Qual é a raiz do erro?", new[] { "A pressa", "O silêncio", "O medo" }, 0.7f);
                Assert.IsTrue(hud.DialogueVisible);
                float optionsBottomY = rt.anchoredPosition.y - rt.sizeDelta.y * 0.5f;
                Assert.GreaterOrEqual(optionsBottomY, 200f, "Diálogo com opções mantém folga limpa acima da barra inferior");
                hud.HideDialogue();
                Assert.IsFalse(hud.DialogueVisible);
            }
            finally
            {
                if (hud != null) Object.DestroyImmediate(hud.gameObject);
                Object.DestroyImmediate(camGo);
            }
        }
    }
}
