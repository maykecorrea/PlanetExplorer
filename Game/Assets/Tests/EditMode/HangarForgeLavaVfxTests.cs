using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida a suíte AAA reconstruída da Forja Espacial do Hangar 360°:
    /// 1) 5 shaders URP dedicados (lava animada, fumaça translúcida, partículas HDR de fogo/faíscas/motes,
    ///    distorção térmica e anel holográfico/magma rotativo);
    /// 2) Todas as texturas AAA (9 em ForgeVfx + 4 novas radiais alpha=0 em Hangar/Vfx) + áudio 3D espacial;
    /// 3) Rede de segurança anti-quadrados opacos (textura radial procedural com borda alpha=0 + autoconfiguração URP);
    /// 4) Inicialização integrada via <see cref="HangarInteriorRuntimeController"/> + <see cref="HangarForgeLavaVfxController"/>
    ///    incluindo brilho animado do cadinho, halo da coluna, vapor suave, faíscas, anel holográfico ciano acima do
    ///    Console da Forja, surto de forja (<see cref="HangarForgeLavaVfxController.TriggerForgeCraftBurst"/>) e
    ///    0 erros no <see cref="InteractableVisualGuard"/>.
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
                HangarForgeLavaVfxController.HoloRingShaderResourcePath,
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
                HangarForgeLavaVfxController.SteamWispTexPath,
                HangarForgeLavaVfxController.EmberGlowTexPath,
                HangarForgeLavaVfxController.CrucibleGlowTexPath,
                HangarForgeLavaVfxController.HoloBlueprintRingTexPath,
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
        public void HangarForgeLavaVfx_ProceduralFallbackTexture_HasZeroAlphaCornersAndBrightCenter()
        {
            Texture2D tex = HangarForgeLavaVfxController.CreateProceduralSoftRadialTexture(64);
            try
            {
                Assert.IsNotNull(tex);
                Assert.AreEqual(64, tex.width);
                Assert.AreEqual(64, tex.height);
                Assert.AreEqual(0f, tex.GetPixel(0, 0).a, 0.005f, "Canto (0,0) deve ter alpha 0 (zero quadrados).");
                Assert.AreEqual(0f, tex.GetPixel(63, 0).a, 0.005f, "Canto (63,0) deve ter alpha 0 (zero quadrados).");
                Assert.AreEqual(0f, tex.GetPixel(0, 63).a, 0.005f, "Canto (0,63) deve ter alpha 0 (zero quadrados).");
                Assert.AreEqual(0f, tex.GetPixel(63, 63).a, 0.005f, "Canto (63,63) deve ter alpha 0 (zero quadrados).");
                Assert.Greater(tex.GetPixel(32, 32).a, 0.90f, "Centro da textura radial deve ser luminoso.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        [Test]
        public void HangarForgeLavaVfx_RuntimeInitialization_MountsAllLayersHoloRingAndZeroOpaqueSquares()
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
            Assert.GreaterOrEqual(ctrl.ForgeLavaVfx.ActiveParticleSystemCount, 10,
                "Esperado >= 10 sistemas de partículas coordenados (halo coluna, fumaça, vapor, pingos, respingos, coroas, faíscas, brasas, chamas, motes holográficos).");

            // Garante ZERO quadrados opacos via auditoria completa de materiais/texturas
            Assert.IsTrue(ctrl.ForgeLavaVfx.ValidateNoOpaqueParticleQuads(out var vfxIssues),
                $"Auditoria anti-quadrados opacos falhou:\n{string.Join("\n", vfxIssues)}");

            var renderers = ctrl.ForgeLavaVfx.VfxRoot.GetComponentsInChildren<ParticleSystemRenderer>(true);
            Assert.GreaterOrEqual(renderers.Length, 10);
            foreach (var r in renderers)
            {
                Assert.IsNotNull(r.sharedMaterial, $"ParticleSystemRenderer '{r.name}' sem material.");
                Assert.AreNotEqual("Universal Render Pipeline/Particles/Unlit", r.sharedMaterial.shader.name,
                    $"Partícula '{r.name}' deve usar shader dedicado transparente/aditivo, não URP/Particles/Unlit opaco.");
            }

            // Garante brilho animado do cadinho + véu de distorção térmica + áudio espacial
            Assert.IsNotNull(ctrl.ForgeLavaVfx.CrucibleMagmaGlowObject, "Corona animada VFX_ForgeCrucibleMagmaGlow deve existir.");
            Assert.IsNotNull(ctrl.ForgeLavaVfx.VfxRoot.transform.Find("VFX_ForgeHeatHaze"), "Véu VFX_ForgeHeatHaze deve existir.");
            Assert.IsNotNull(ctrl.ForgeLavaVfx.VfxRoot.transform.Find("SFX_ForgeLavaAmbience"), "Áudio espacial SFX_ForgeLavaAmbience deve existir.");

            // Garante Anel Holográfico Ciano de Blueprints acima do Console da Forja
            Assert.IsNotNull(ctrl.ForgeLavaVfx.ConsoleHoloRoot, "Raiz VFX_ForgeConsoleHoloRoot deve existir sobre o Console da Forja.");
            Assert.IsNotNull(ctrl.ForgeLavaVfx.ConsoleHoloRoot.transform.Find("VFX_ForgeConsoleHoloRingOuter"), "Anel externo holográfico ciano deve existir.");
            Assert.IsNotNull(ctrl.ForgeLavaVfx.ConsoleHoloRoot.transform.Find("VFX_ForgeConsoleHoloRingInner"), "Anel interno holográfico ciano deve existir.");
            Assert.IsNotNull(ctrl.ForgeLavaVfx.ConsoleHoloRoot.transform.Find("VFX_ForgeConsoleHoloBeam"), "Cone suave de projeção holográfica deve existir.");
            Assert.IsNotNull(ctrl.ForgeLavaVfx.ConsoleHoloLight, "Luz de acento ciano L_ForgeConsoleHoloLight deve existir.");

            // Surto celebratório de forja e decodificação de blueprint executa sem exceções
            Assert.DoesNotThrow(() => ctrl.ForgeLavaVfx.TriggerForgeCraftBurst(blueprintDecoded: false));
            Assert.DoesNotThrow(() => ctrl.ForgeLavaVfx.TriggerForgeCraftBurst(blueprintDecoded: true));

            // InteractableVisualGuard continua 100% verde
            var problems = InteractableVisualGuard.AuditScene(ctrlGo.scene);
            Assert.AreEqual(0, problems.Count,
                $"InteractableVisualGuard reportou problemas após montar o VFX da Forja:\n{string.Join("\n", problems)}");
        }
    }
}
