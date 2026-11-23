using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Security;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using CharacterModalTab = PlanetDiscover.Presentation.UI.CharacterModalTab;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Suíte E2E de Aceitação Completa do Marco M2 (Requisitos 1 a 12 + F13 Câmera/Limites + F14 Água + F15 Magias Reais).
    /// </summary>
    public class RequirementAcceptanceE2ETests
    {
        private GameObject _root;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("E2E_AcceptanceRoot");
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_root);
                else UnityEngine.Object.DestroyImmediate(_root);
            }
        }

        [Test]
        public void E2E_F13_CameraHeightLock_Free360Yaw_And_MonumentalTreesTranscendingCamera()
        {
            var camGo = new GameObject("E2E_Cam");
            camGo.transform.SetParent(_root.transform);
            var cam = camGo.AddComponent<Camera>();

            var rig = _root.AddComponent<HD2DCameraRig>();
            rig.TargetCamera = cam;
            rig.IsStarMapView = false;
            rig.SetMonsterMapCameraLock(true, 48f, 19.5f);
            rig.SetFocus(Vector3.zero);
            rig.UpdateTransformNow();

            float lockedPitch = rig.PitchDegrees;
            float camWorldHeight = rig.EffectiveCameraWorldHeight;

            // Tenta alterar pitch verticalmente -> deve permanecer travado!
            // Gira Yaw em 360° -> deve girar livremente em múltiplos ângulos!
            rig.ApplyFree360OrbitInput(90f, -25f, 0f);
            rig.UpdateTransformNow();
            Assert.AreEqual(lockedPitch, rig.PitchDegrees, 0.01f, "Pitch deve permanecer travado em mapas de monstros.");

            float yawAfter90 = rig.YawDegrees;
            rig.ApplyFree360OrbitInput(135f, 30f, 0f);
            rig.UpdateTransformNow();
            Assert.AreEqual(lockedPitch, rig.PitchDegrees, 0.01f, "Pitch não deve destravar ao arrastar verticalmente.");
            Assert.AreNotEqual(yawAfter90, rig.YawDegrees, "Rotação horizontal 360° (Yaw) deve ser livre.");

            // Constrói limites monumentais com árvores e pedras transcendendo a altura da câmera!
            var report = ScenarioMonumentalBoundaryBuilder.BuildPerimeter(
                _root.transform,
                Vector3.zero,
                playableRadiusWorld: 24f,
                groundY: 0f,
                cameraWorldHeight: camWorldHeight);

            Assert.GreaterOrEqual(report.TreeCount, 20, "Deve spawnar anel denso de árvores perimetrais.");
            Assert.GreaterOrEqual(report.RockCount, 12, "Deve spawnar paredões/megálitos rochosos perimetrais.");
            Assert.Greater(report.TallestPropTopY, camWorldHeight,
                $"Árvores/rochas monumentais ({report.TallestPropTopY:F1}m) devem transcender a altura da câmera ({camWorldHeight:F1}m).");

            // Clamp de foco impede ver vazio fora do cenário
            rig.SetScenarioFocusBounds(report.SafeFocusMinXZ, report.SafeFocusMaxXZ, true);
            rig.SetFocus(new Vector3(999f, 0f, -999f));
            rig.UpdateTransformNow();
            Assert.LessOrEqual(cam.transform.position.x, report.SafeFocusMaxXZ.x + 25f);
            Assert.GreaterOrEqual(cam.transform.position.z, report.SafeFocusMinXZ.y - 25f);
        }

        [Test]
        public void E2E_F14_RealisticWater_TranslucentShader_SubmergedStones_And_WalkWakeRipples()
        {
            var waterShader = Shader.Find("PlanetDiscover/Environment/RealisticWater")
                ?? Resources.Load<Shader>("Shaders/Environment/PD_RealisticWater");
            Assert.IsNotNull(waterShader, "Shader URP PlanetDiscover/Environment/RealisticWater deve existir.");

            var waterCtrl = _root.AddComponent<RealisticWaterInteractionController>();
            var poolGo = waterCtrl.BuildRealisticWaterPool(
                _root.transform,
                "e2e_stream",
                new Vector3(0f, 0f, 0f),
                surfaceY: 0.12f,
                isBox: true,
                halfSizeX: 4.5f,
                halfSizeZ: 3.5f,
                radius: 4.0f);

            Assert.IsNotNull(poolGo);
            Assert.AreEqual(1, waterCtrl.RegisteredWaterZoneCount);
            Assert.GreaterOrEqual(poolGo.transform.childCount, 20,
                "Poça realista deve conter leito, pedras submersas, pedras de margem e superfície translúcida.");

            // Fora da água -> sem desaceleração, sem wake
            waterCtrl.TickWaterInteraction(new Vector3(25f, 0f, 25f), 0.1f);
            Assert.IsFalse(waterCtrl.IsHeroInWater);
            Assert.AreEqual(1.0f, waterCtrl.WaterMovementSpeedMultiplier, 0.001f);

            // Entrando e caminhando dentro da água -> detecta água, aplica resistência realista e cria ondas/wake!
            waterCtrl.TickWaterInteraction(new Vector3(0f, 0f, 0f), 0.1f);
            Assert.IsTrue(waterCtrl.IsHeroInWater, "Deve detectar personagem dentro da água.");
            Assert.Less(waterCtrl.WaterMovementSpeedMultiplier, 1.0f, "Água deve aplicar resistência realista ao andar.");

            waterCtrl.TickWaterInteraction(new Vector3(0.8f, 0f, 0.4f), 0.25f);
            Assert.Greater(waterCtrl.ActiveWakeRippleCount, 0, "Caminhar na água deve emitir anéis de ondulação (wake/ripples).");
        }

        [Test]
        public void E2E_F15_RealElementalMagic3D_Fire_Ice_Poison_Aether_Lightning_SpawnValidVfx()
        {
            var schools = new[]
            {
                ElementalMagicSchool.Fire,
                ElementalMagicSchool.Ice,
                ElementalMagicSchool.Poison,
                ElementalMagicSchool.Aether,
                ElementalMagicSchool.Lightning
            };

            foreach (var school in schools)
            {
                var fxGo = AetherMagicArtEffect3DController.PlayElementalRealMagicEffect(
                    school,
                    new Vector3(-3f, 0f, 0f),
                    new Vector3(3f, 0f, 0f));

                Assert.IsNotNull(fxGo, $"Efeito real 3D de {school} deve instanciar.");
                var runner = fxGo.GetComponent<MagicArtEffectRunner>();
                Assert.IsNotNull(runner);
                Assert.GreaterOrEqual(runner.PooledMeshFxCount, 2, $"Magia {school} deve combinar múltiplos meshes 3D AAA.");
                Assert.Greater(runner.TotalDuration, 0.35f, $"Magia {school} deve ter duração animada real.");

                if (Application.isPlaying) UnityEngine.Object.Destroy(fxGo);
                else UnityEngine.Object.DestroyImmediate(fxGo);
            }
        }

        [Test]
        public void E2E_CheckpointOnlySave_RespawnOnDeath_And_BilingualOverweightVoice()
        {
            // 1. Save exclusivo no Disco de Checkpoint + Respawn
            var vault = new CheckpointDiscSaveSystem();

            bool blockedOutside = vault.TrySaveProgressAtCheckpointDisc(
                "planet_terra_verde",
                new CosmicVec3(99f, 0f, 99f),
                "{\"gold\":999}",
                "acc_e2e",
                out _,
                out _,
                out _);
            Assert.IsFalse(blockedOutside, "Salvar longe de um Disco de Checkpoint deve ser bloqueado.");

            bool savedAtDisc = vault.TrySaveProgressAtCheckpointDisc(
                "planet_terra_verde",
                new CosmicVec3(6.5f, 0f, 4.5f),
                "{\"gold\":557,\"level\":3}",
                "acc_e2e",
                out var disc,
                out var envelope,
                out var bannerMsg);
            Assert.IsTrue(savedAtDisc, "Salvar sobre o Disco de Checkpoint deve ser permitido.");
            Assert.IsNotNull(disc);
            Assert.IsFalse(string.IsNullOrEmpty(envelope));
            StringAssert.Contains("CHECK POINT SAVED", bannerMsg.ToUpperInvariant());

            bool respawned = vault.RespawnAtLastCheckpointOnDeath(
                "acc_e2e",
                "planet_terra_verde",
                out var respawnDisc,
                out _,
                out var restoredJson,
                out _);
            Assert.IsTrue(respawned);
            Assert.AreEqual(disc.DiscId, respawnDisc.DiscId);
            StringAssert.Contains("557", restoredJson);

            // 2. Inventário Tetris 10x8 com limite de peso + fala bilíngue (PT-BR e EN)
            var inv = new InventorySystem(10.0f);
            var voice = _root.AddComponent<VoiceLineService>();

            string ptLine = LocalizationCatalog.GetOverweightVoiceLine(GameLanguage.BR);
            string enLine = LocalizationCatalog.GetOverweightVoiceLine(GameLanguage.EN);
            Assert.IsFalse(string.IsNullOrWhiteSpace(ptLine));
            Assert.IsFalse(string.IsNullOrWhiteSpace(enLine));
            Assert.AreNotEqual(ptLine, enLine, "As falas de sobrecarga em PT-BR e EN devem ser distintas.");

            GameLanguage? lastLang = null;
            string lastText = null;
            voice.OnVoiceLineTriggered += (lang, key, txt) => { lastLang = lang; lastText = txt; };

            voice.PlayLocalizedOverweightLine(GameLanguage.BR);
            Assert.AreEqual(GameLanguage.BR, lastLang);
            Assert.AreEqual(ptLine, lastText);

            voice.PlayLocalizedOverweightLine(GameLanguage.EN);
            Assert.AreEqual(GameLanguage.EN, lastLang);
            Assert.AreEqual(enLine, lastText);

            Assert.AreEqual(10.0f, inv.MaxWeight, 0.01f);
        }
    }
}
