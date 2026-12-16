using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida a suíte AAA de Lava Fundida &amp; Partículas da Forja do Hangar Espacial 360°:
    /// 1) 4 shaders URP dedicados em <c>Resources/Shaders/VFX/</c> (lava animada, fumaça volumétrica,
    ///    partículas HDR de fogo/pingos/faíscas/chamas e distorção de calor);
    /// 2) 9 texturas AAA (crosta de basalto, normal map, mapa de fluxo/bolhas, pingo de fogo,
    ///    coroa de respingo, folha 2×2 de faíscas/brasas, flipbook 4×4 de chamas, flipbook 4×4 de
    ///    fumaça volumétrica e normal de distorção térmica) + áudio 3D espacial de fornalha;
    /// 3) Inicialização integrada via <see cref="HangarInteriorRuntimeController"/> +
    ///    <see cref="HangarForgeLavaVfxController"/> sem quadrados opacos e com 0 erros no
    ///    <see cref="InteractableVisualGuard"/>.
    /// </summary>
    public class HangarForgeLavaVfxTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] != null)
                    UnityEngine.Object.DestroyImmediate(_created[i]);
            }
            _created.Clear();

            foreach (string name in new[]
            {
                "hangar_360_interior_Room3D",
                "Hangar360_LightsAndVfx",
                "Hangar360_InteractableStations",
                "Hangar360_HeroActor"
            })
            {
                var go = GameObject.Find(name);
                if (go != null) UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void HangarForgeLavaVfx_AllShadersTexturesAndAudio_ExistInResources()
        {
            string[] shaderPaths =
            {
                HangarForgeLavaVfxController.LavaShaderResourcePath,
                HangarForgeLavaVfxController.SmokeShaderResourcePath,
                HangarForgeLavaVfxController.FireParticleShaderResourcePath,
                HangarForgeLavaVfxController.HeatHazeShaderResourcePath,
            };
            foreach (string path in shaderPaths)
            {
                var shader = Resources.Load<Shader>(path);
                Assert.IsNotNull(shader, $"Shader VFX da Forja ausente em Resources/{path}");
            }

            string[] texturePaths =
            {
                HangarForgeLavaVfxController.LavaCrustAlbedoPath,
                HangarForgeLavaVfxController.LavaCrustNormalPath,
                HangarForgeLavaVfxController.LavaHeatFlowPath,
                HangarForgeLavaVfxController.MoltenDropletTexPath,
                HangarForgeLavaVfxController.SplashCrownTexPath,
                HangarForgeLavaVfxController.EmberSparkSheetTexPath,
                HangarForgeLavaVfxController.FlameLickSheetTexPath,
                HangarForgeLavaVfxController.SmokeSheetTexPath,
                HangarForgeLavaVfxController.HeatHazeNormalTexPath,
            };
            foreach (string path in texturePaths)
            {
                var tex = Resources.Load<Texture2D>(path);
                Assert.IsNotNull(tex, $"Textura AAA da Forja ausente em Resources/{path}");
                Assert.GreaterOrEqual(tex.width, 256, $"Textura {path} com largura inválida.");
                Assert.GreaterOrEqual(tex.height, 256, $"Textura {path} com altura inválida.");
            }

            var clip = Resources.Load<AudioClip>(HangarForgeLavaVfxController.LavaLoopAudioPath);
            Assert.IsNotNull(clip, $"Áudio espacial da fornalha ausente em Resources/{HangarForgeLavaVfxController.LavaLoopAudioPath}");
            Assert.Greater(clip.length, 1.0f, "Loop de áudio da lava deve possuir duração > 1s.");
        }

        [Test]
        public void HangarForgeLavaVfx_RuntimeInitialization_MountsAllLayersWithoutOpaqueParticleSquares()
        {
            var camGo = new GameObject("TestHangarLavaCam");
            var cam = camGo.AddComponent<Camera>();
            _created.Add(camGo);

            var ctrlGo = new GameObject("TestHangarLavaCtrl");
            var ctrl = ctrlGo.AddComponent<HangarInteriorRuntimeController>();
            ctrl.HangarCamera = cam;
            _created.Add(ctrlGo);

            ctrl.InitializeHangarRuntime(new GameSession(), createHud: false);

            Assert.IsNotNull(ctrl.ForgeLavaVfx, "HangarForgeLavaVfxController deve ser montado na inicialização do Hangar.");
            Assert.IsTrue(ctrl.ForgeLavaVfx.IsBuilt, "HangarForgeLavaVfxController deve concluir Initialize.");
            Assert.IsNotNull(ctrl.ForgeLavaVfx.VfxRoot, "Raiz VFX_HangarMoltenForgeRoot deve existir.");
            Assert.IsNotNull(ctrl.ForgeLavaVfx.LavaSurfaceMaterial, "Material animado da lava deve ser criado.");
            Assert.AreEqual(HangarForgeLavaVfxController.LavaShaderName, ctrl.ForgeLavaVfx.LavaSurfaceMaterial.shader.name);
            Assert.GreaterOrEqual(ctrl.ForgeLavaVfx.ActiveParticleSystemCount, 8,
                "Esperado >= 8 sistemas de partículas coordenados (fumaça, filetes, pingos, respingos, coroas, faíscas, brasas, chamas).");

            // Garante que nenhuma partícula da Forja usa o shader URP/Particles/Unlit em modo opaco
            var renderers = ctrl.ForgeLavaVfx.VfxRoot.GetComponentsInChildren<ParticleSystemRenderer>(true);
            Assert.GreaterOrEqual(renderers.Length, 8);
            foreach (var r in renderers)
            {
                Assert.IsNotNull(r.sharedMaterial, $"ParticleSystemRenderer '{r.name}' sem material.");
                Assert.AreNotEqual("Universal Render Pipeline/Particles/Unlit", r.sharedMaterial.shader.name,
                    $"Partícula '{r.name}' não deve usar URP/Particles/Unlit sem blend transparente.");
            }

            // Garante existência do véu de distorção térmica e do emissor de áudio espacial
            Assert.IsNotNull(ctrl.ForgeLavaVfx.VfxRoot.transform.Find("VFX_ForgeHeatHaze"), "Véu VFX_ForgeHeatHaze deve existir.");
            Assert.IsNotNull(ctrl.ForgeLavaVfx.VfxRoot.transform.Find("SFX_ForgeLavaAmbience"), "Áudio espacial SFX_ForgeLavaAmbience deve existir.");

            // InteractableVisualGuard continua 100% verde
            var problems = InteractableVisualGuard.AuditScene(ctrlGo.scene);
            Assert.AreEqual(0, problems.Count,
                $"InteractableVisualGuard reportou problemas após montar o VFX da Forja:\n{string.Join("\n", problems)}");
        }
    }
}
