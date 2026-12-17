using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class TerraNovaHudAndLocomotionTests
    {
        [Test]
        public void TerraNovaHud_MountsFullModernUnifiedHud_AndHasZeroLegacyWidgets()
        {
            var host = new GameObject("TerraNovaFullHudVerifyHost");
            try
            {
                var hud = host.AddComponent<GameHUDController>();
                hud.Initialize(null);

                Assert.IsNotNull(hud.CompactHud, "Cartão do herói + barras líquidas HP/MP/EXP + 8 skills devem estar montados.");
                Assert.IsNotNull(hud.UnifiedMinimap, "Minimapa holográfico padrão deve estar montado.");
                Assert.IsNotNull(hud.QuestTrackerCard, "Painel AAA de Missões abaixo do minimapa deve estar montado.");
                Assert.IsNotNull(hud.SideItemsDock, "Dock lateral de consumíveis e câmera deve estar montado.");
                Assert.IsNotNull(hud.PartyFrame, "Party Frame padrão deve estar montado.");
                Assert.IsNotNull(hud.PartnerAiPanel, "Controle de IA da Party deve estar montado.");
                Assert.IsNotNull(hud.TargetHeaderHud, "Barra de alvo unificada deve estar montada.");

                Transform root = hud.HudCanvasRoot;
                Assert.IsNotNull(root);
                foreach (var legacyName in new[]
                {
                    "EventBanner", "InteractPromptF", "AionBottomCenterDock", "AAA_MinimapRoot",
                    "TileInspector", "EventLog", "CombatBar", "FreeRoamArenaFFXIBar",
                    "CharacterSheetModal", "HudHeaderBar", "HudMinimapController"
                })
                {
                    Assert.IsNull(root.Find(legacyName), $"Widget legado '{legacyName}' não pode existir no HUD de Terra Nova.");
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void TerraNovaLocomotion_SpeedParityMatchesKharDunAndVaelMora()
        {
            Assert.AreEqual(5.40f, TerraNovaLocomotionRules.ComputeTargetSpeedMetersPerSec(false, false, false, 1f, 1f), 0.01f);
            Assert.GreaterOrEqual(TerraNovaLocomotionRules.ComputeTargetSpeedMetersPerSec(false, false, true, 1f, 1f), 7.4f);
            Assert.Less(TerraNovaLocomotionRules.ComputeTargetSpeedMetersPerSec(false, true, false, 1f, 1f), 3.0f);
            Assert.Less(TerraNovaLocomotionRules.ComputeTargetSpeedMetersPerSec(true, false, false, 1f, 1f), 2.2f);

            float tilesPerSec = TerraNovaLocomotionRules.ComputeTargetSpeedTilesPerSec(false, false, false, 1f, 1.15f);
            Assert.AreEqual((5.40f * 1.15f) / PlanetSurfaceRenderer.TileScale, tilesPerSec, 0.001f);
        }

        [Test]
        public void TerraNovaLocomotion_CameraRelativeMoveDir_IsAccurateAcrossAllCameraYaws()
        {
            Assert.IsTrue(TerraNovaLocomotionRules.ComputeCameraRelativeMoveDir(0f, 1f, 0f, out float dx0, out float dz0));
            Assert.AreEqual(0f, dx0, 1e-4f);
            Assert.AreEqual(1f, dz0, 1e-4f);

            Assert.IsTrue(TerraNovaLocomotionRules.ComputeCameraRelativeMoveDir(0f, 1f, 90f, out float dx90, out float dz90));
            Assert.AreEqual(1f, dx90, 1e-4f);
            Assert.AreEqual(0f, dz90, 1e-4f);

            Assert.IsTrue(TerraNovaLocomotionRules.ComputeCameraRelativeMoveDir(1f, 0f, 90f, out float rx90, out float rz90));
            Assert.AreEqual(0f, rx90, 1e-4f);
            Assert.AreEqual(-1f, rz90, 1e-4f);

            Assert.IsTrue(TerraNovaLocomotionRules.ComputeCameraRelativeMoveDir(0f, 1f, 180f, out float dx180, out float dz180));
            Assert.AreEqual(0f, dx180, 1e-4f);
            Assert.AreEqual(-1f, dz180, 1e-4f);

            Assert.IsFalse(TerraNovaLocomotionRules.ComputeCameraRelativeMoveDir(0f, 0f, 45f, out _, out _));
        }

        [Test]
        public void TerraNovaLocomotion_FarmZoneIsFullyWalkable_SolidBuildingsSlideCleanly_AndStuckHeroRecovers()
        {
            var grid = new WorldGrid3D(7742, PlanetBiome.Temperate);

            // Toda a zona de fazenda ([-6..4, -5..5]) deve ser 100% caminhável com altura plana de 0,45 m
            for (int tz = -5; tz <= 5; tz++)
            {
                for (int tx = -6; tx <= 4; tx++)
                {
                    Assert.IsTrue(TerraNovaLocomotionRules.IsFootprintWalkable(grid, tx, tz),
                        $"Tile da fazenda ({tx},{tz}) deve ser totalmente caminhável.");
                    Assert.AreEqual(0.45f, TerraNovaLocomotionRules.SampleSmoothSurfaceY(grid, tx + 0.35f, tz - 0.25f), 0.001f);
                }
            }

            // Prédio sólido colocado em (2, 0) 2x2 bloqueia o eixo X mas permite deslizar suavemente em Z
            Assert.IsTrue(grid.PlaceStructure("base_hub", 2, 0, 2, 2, solid: true));
            bool moved = TerraNovaLocomotionRules.StepMoveWithSlide(
                grid, 1.25f, 0.5f, 0.35f, 0.30f,
                out float outX, out float outZ, out bool blockedX, out bool blockedZ);
            Assert.IsTrue(moved, "Deve deslizar no eixo livre (Z) ao encostar na lateral de um prédio.");
            Assert.IsTrue(blockedX, "Movimento contra parede sólida do prédio em X deve ser bloqueado.");
            Assert.IsFalse(blockedZ, "Eixo Z paralelo à parede do prédio deve permanecer livre.");
            Assert.Greater(outZ, 0.5f);
            Assert.IsTrue(TerraNovaLocomotionRules.IsFootprintWalkable(grid, outX, outZ));

            // Herói preso dentro do prédio (ex.: pouso da Nave-Mãe ou prédio colocado sobre o herói) recupera automaticamente
            Assert.IsFalse(TerraNovaLocomotionRules.IsFootprintWalkable(grid, 2.0f, 0.5f));
            Assert.IsTrue(TerraNovaLocomotionRules.TryFindNearestWalkableTile(grid, 2.0f, 0.5f, out float safeX, out float safeZ));
            Assert.IsTrue(TerraNovaLocomotionRules.IsFootprintWalkable(grid, safeX, safeZ),
                "Recuperação automática precisa devolver o herói para um tile seguro caminhável.");
        }

        [Test]
        public void TerraNovaLocomotion_ChunkWindowHysteresis_AndCameraUnlockedPreserveUserZoomAndPitch()
        {
            Assert.IsFalse(TerraNovaLocomotionRules.ShouldRebuildChunkWindow(0, 0, 1, 0), "Cruzar 1 tile não deve reconstruir o cenário.");
            Assert.IsFalse(TerraNovaLocomotionRules.ShouldRebuildChunkWindow(0, 0, 3, -3), "Dentro da folga de 3 tiles não deve reconstruir.");
            Assert.IsTrue(TerraNovaLocomotionRules.ShouldRebuildChunkWindow(0, 0, 4, 0), "Ao avançar 4 tiles atualiza a janela de terreno.");

            var camGo = new GameObject("TerraNovaCamPreserveTest");
            try
            {
                var cam = camGo.AddComponent<Camera>();
                var rig = camGo.AddComponent<HD2DCameraRig>();
                rig.TargetCamera = cam;
                rig.ApplyFree360OrbitInput(35f, -15f, -6f);
                rig.UpdateTransformNow();
                float userPitch = rig.PitchDegrees;
                float userDist = rig.Distance;

                rig.EnsureSurfaceModeUnlocked(48f, 19.5f);
                rig.UpdateTransformNow();
                Assert.AreEqual(userPitch, rig.PitchDegrees, 0.01f, "EnsureSurfaceModeUnlocked não pode resetar o pitch do jogador.");
                Assert.AreEqual(userDist, rig.Distance, 0.01f, "EnsureSurfaceModeUnlocked não pode resetar o zoom do jogador.");
            }
            finally
            {
                Object.DestroyImmediate(camGo);
            }
        }
    }
}
