using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Valida a infraestrutura AAA de luzes volumétricas diagonais, névoas rasteiras esmeralda/violeta/magma,
    /// braseiros/tochas quentes e vaga-lumes/esporos nas cavernas e superfícies dos Cenários 1 (Khar-Dûn)
    /// e 2 (Vael-Mora — Grande Caverna da Serpente, Superfície e Abismo Submerso).
    /// </summary>
    public sealed class CavernAtmosphereAndVisualsTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _created.Count; i++)
                if (_created[i] != null) Object.DestroyImmediate(_created[i]);
            _created.Clear();
        }

        [Test]
        public void ProceduralCavernShaders_LoadCleanlyFromResources()
        {
            var godRayShader = Resources.Load<Shader>(CavernAtmosphereVfxController.GodRayShaderResource);
            var mistShader = Resources.Load<Shader>(CavernAtmosphereVfxController.MistShaderResource);
            var vmGodRayShader = Resources.Load<Shader>("Shaders/VaelMoraMap/VM_GodRay");

            Assert.IsNotNull(godRayShader, "PD_CavernVolumetricGodRay.shader precisa existir em Resources/Shaders/Environment/.");
            Assert.IsNotNull(mistShader, "PD_CavernVolumetricMist.shader precisa existir em Resources/Shaders/Environment/.");
            Assert.IsNotNull(vmGodRayShader, "VM_GodRay.shader precisa existir em Resources/Shaders/VaelMoraMap/.");
        }

        [Test]
        public void KharDunCavernAtmosphere_SpawnsGodRaysMistSconcesAndFireflies_WithoutColliders()
        {
            var host = new GameObject("Test_KharDunCenC_Host");
            _created.Add(host);

            var pools = new List<Vector3>
            {
                new Vector3(-170f, 0.45f, 10f), // Cidadela Oeste (magma)
                new Vector3(-95f, 0.45f, 22f),  // Abismo dos Cristais
                new Vector3(-20f, 0.45f, 14f),  // Galerias das Águas
                new Vector3(45f, 0.45f, 18f),   // Cidade de Koor
            };

            var ctrl = CavernAtmosphereVfxController.EnsureForKharDunCavern(
                host.transform,
                isCenarioB: false,
                waterPoolCenters: pools,
                boundsMin: new Vector3(-200f, 0f, -20f),
                boundsMax: new Vector3(88f, 0f, 98f));

            Assert.IsNotNull(ctrl);
            Assert.GreaterOrEqual(ctrl.GodRayShaftCount, 3, "Caverna de Khar-Dûn precisa de feixes diagonais volumétricos.");
            Assert.GreaterOrEqual(ctrl.MistBlanketCount, 6, "Caverna de Khar-Dûn precisa de mantos de névoa esmeralda/violeta.");
            Assert.GreaterOrEqual(ctrl.SconceCount, 2, "Caverna de Khar-Dûn precisa de braseiros/tochas quentes visíveis.");
            Assert.GreaterOrEqual(ctrl.AmbientParticleFieldCount, 1, "Caverna precisa de campos de vaga-lumes/esporos.");
            Assert.IsNotNull(ctrl.SharedGodRayMaterial);
            Assert.IsNotNull(ctrl.SharedMistMaterial);
            Assert.IsNotNull(ctrl.SharedBounceGlowMaterial);

            var colliders = ctrl.GetComponentsInChildren<Collider>(true);
            Assert.AreEqual(0, colliders.Length, "VFX atmosféricos e braseiros não podem criar colisores que travem o movimento.");
        }

        [Test]
        public void VaelMoraSerpentCavernAtmosphere_CoversAllPoolsWithGodRaysMistAndSconces()
        {
            var cavernRoot = new GameObject("Test_VaelMora_SerpentCavern");
            _created.Add(cavernRoot);

            var pools = new[]
            {
                new Vector3(-25f, 0.044f, -58f),
                new Vector3( 26f, 0.044f, -55f),
                new Vector3(-42f, 0.044f, -32f),
                new Vector3( 42f, 0.044f, -26f),
                new Vector3(-26f, 0.044f, -14f),
                new Vector3(-40f, 0.044f,  15f),
                new Vector3( 38f, 0.044f,  18f),
                new Vector3( 25f, 0.044f,  31f),
            };

            var ctrl = CavernAtmosphereVfxController.BuildForVaelMoraSerpentCavern(cavernRoot.transform, pools);

            Assert.IsNotNull(ctrl);
            Assert.GreaterOrEqual(ctrl.GodRayShaftCount, 8, "Grande Caverna da Serpente precisa de múltiplos feixes diagonais.");
            Assert.GreaterOrEqual(ctrl.MistBlanketCount, 12, "Grande Caverna precisa de mantos de névoa esmeralda e violeta.");
            Assert.AreEqual(12, ctrl.SconceCount, "Grande Caverna deve ter 12 braseiros/tochas flanqueando portais, nave e altar.");
            Assert.GreaterOrEqual(ctrl.AmbientParticleFieldCount, 2);

            var renderers = ctrl.GetComponentsInChildren<MeshRenderer>(true);
            Assert.Greater(renderers.Length, 20);
            for (int i = 0; i < renderers.Length; i++)
                Assert.IsNotNull(renderers[i].sharedMaterial, $"Renderer {renderers[i].name} não pode ficar sem material.");
        }

        [Test]
        public void KharDunZoneA_VaelMoraSurface_AndAbyssBuilders_InstantiateCleanly()
        {
            var rootA = new GameObject("Test_ZoneA");
            var rootSurface = new GameObject("Test_VMSurface");
            var rootAbyss = new GameObject("Test_VMAbyss");
            _created.Add(rootA);
            _created.Add(rootSurface);
            _created.Add(rootAbyss);

            var ctrlA = CavernAtmosphereVfxController.BuildForKharDunZoneACavernMouth(
                rootA.transform, new Vector3(110f, 1f, 20f), new Vector3(50f, 1f, 20f));
            var ctrlSurface = CavernAtmosphereVfxController.BuildForVaelMoraSurface(
                rootSurface.transform,
                new List<Vector3> { new Vector3(100f, -0.7f, 120f), new Vector3(160f, -0.7f, 180f) },
                new Vector3(200f, 2f, 240f),
                new Vector3(140f, 1f, 160f));
            var ctrlAbyss = CavernAtmosphereVfxController.BuildForVaelMoraAbyss(
                rootAbyss.transform, 140f, 64f);

            Assert.IsNotNull(ctrlA);
            Assert.GreaterOrEqual(ctrlA.GodRayShaftCount, 2);
            Assert.GreaterOrEqual(ctrlA.MistBlanketCount, 2);
            Assert.AreEqual(2, ctrlA.SconceCount);

            Assert.IsNotNull(ctrlSurface);
            Assert.GreaterOrEqual(ctrlSurface.MistBlanketCount, 3);
            Assert.AreEqual(2, ctrlSurface.AmbientParticleFieldCount);

            Assert.IsNotNull(ctrlAbyss);
            Assert.GreaterOrEqual(ctrlAbyss.GodRayShaftCount, 4);
            Assert.GreaterOrEqual(ctrlAbyss.MistBlanketCount, 4);
            Assert.AreEqual(1, ctrlAbyss.AmbientParticleFieldCount);
        }
    }
}
