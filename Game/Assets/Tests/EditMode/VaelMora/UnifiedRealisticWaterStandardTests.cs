using System;
using NUnit.Framework;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Dream;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>
    /// Valida a padronização global da água física realista em todo o jogo:
    /// - Mesmo shader URP (PlanetDiscover/Environment/RealisticWater) e mesma dinâmica física (4 ondas de Gerstner,
    ///   absorção Beer-Lambert, refração de Snell, Fresnel, espuma e ripples) em todos os presets;
    /// - Apenas as 6 propriedades cromáticas mudam entre cenas/biomas (Vael-Mora verde esmeralda, Planetas azul/bioma, Sonhos astral/lúcido/pesadelo);
    /// - Malhas subdivididas reais (nunca Quad de 4 vértices ou Plane 10x10) em Vael-Mora, Planetas e Mundo dos Sonhos.
    /// </summary>
    public sealed class UnifiedRealisticWaterStandardTests
    {
        [Test]
        public void AllPresets_ShareIdenticalPhysicalDynamics_AndOnlyVaryColors()
        {
            var shader = RealisticWaterSurfaceLibrary.LoadUnifiedShader();
            Assert.IsNotNull(shader, "Shader unificado PlanetDiscover/Environment/RealisticWater deve existir.");

            var baseline = RealisticWaterSurfaceLibrary.CreateWaterMaterial(RealisticWaterPreset.RiverCrystalBlue, "BaselineWater");
            try
            {
                string[] physicsFloatProps =
                {
                    "_WaveAmp", "_DepthAbsorption", "_RefractionStrength", "_FoamDepth",
                    "_NormalStrength", "_FresnelPower", "_SpecularIntensity", "_CausticScale"
                };
                string[] physicsVectorProps = { "_FlowDir", "_WaveSpeed", "_Tiling", "_Wave0", "_Wave1", "_Wave2", "_Wave3" };

                foreach (RealisticWaterPreset preset in Enum.GetValues(typeof(RealisticWaterPreset)))
                {
                    var mat = RealisticWaterSurfaceLibrary.CreateWaterMaterial(preset, $"TestWater_{preset}");
                    try
                    {
                        Assert.AreEqual(baseline.shader.name, mat.shader.name,
                            $"Preset {preset} deve usar exatamente o mesmo shader unificado.");

                        foreach (var prop in physicsFloatProps)
                        {
                            Assert.IsTrue(mat.HasProperty(prop), $"Propriedade física {prop} ausente no shader unificado.");
                            Assert.AreEqual(baseline.GetFloat(prop), mat.GetFloat(prop), 1e-4f,
                                $"Dinâmica física {prop} deve ser idêntica entre {preset} e RiverCrystalBlue.");
                        }

                        foreach (var prop in physicsVectorProps)
                        {
                            Assert.IsTrue(mat.HasProperty(prop), $"Vetor físico {prop} ausente no shader unificado.");
                            Assert.AreEqual(baseline.GetVector(prop), mat.GetVector(prop),
                                $"Espectro/fluxo {prop} deve ser idêntico entre {preset} e RiverCrystalBlue.");
                        }
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(mat);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baseline);
            }
        }

        [Test]
        public void VaelMoraPreset_IsVibrantEmeraldGreen_AndDiffersInColorFromBlueWater()
        {
            var green = RealisticWaterSurfaceLibrary.GetPalette(RealisticWaterPreset.VaelMoraEmeraldGreen);
            var blue = RealisticWaterSurfaceLibrary.GetPalette(RealisticWaterPreset.RiverCrystalBlue);

            Assert.Greater(green.ShallowColor.g, green.ShallowColor.r, "Água rasa de Vael-Mora deve ser verde dominante sobre R.");
            Assert.Greater(green.ShallowColor.g, green.ShallowColor.b, "Água rasa de Vael-Mora deve ser verde dominante sobre B.");
            Assert.Greater(green.DeepColor.g, green.DeepColor.r, "Água funda de Vael-Mora deve ser verde esmeralda sobre R.");
            Assert.Greater(green.DeepColor.g, green.DeepColor.b, "Água funda de Vael-Mora deve ser verde esmeralda sobre B.");
            Assert.Greater(green.ScatterColor.g, green.ScatterColor.b, "SSS das ondas de Vael-Mora deve brilhar verde esmeralda.");
            Assert.Greater(blue.ShallowColor.b, blue.ShallowColor.g, "Água cristalina azul deve ter B dominante.");
            Assert.AreNotEqual(green.ShallowColor, blue.ShallowColor);
        }

        [Test]
        public void SubdividedWaterMeshes_And_CpuGerstnerSampler_AreValidAndBounded()
        {
            var grid = RealisticWaterSurfaceLibrary.CreateSubdividedWaterMesh("TestGrid", 20f, 16f, 20, 16);
            var disc = RealisticWaterSurfaceLibrary.CreateSubdividedDiscMesh("TestDisc", 12f, 12, 40);
            try
            {
                Assert.AreEqual(21 * 17, grid.vertexCount, "Malha retangular subdividida deve ter (segX+1)*(segZ+1) vértices.");
                Assert.AreEqual(1 + 12 * 40, disc.vertexCount, "Disco radial subdividido deve ter 1 + rings*sectors vértices.");
                Assert.Greater(grid.triangles.Length, 1000);
                Assert.Greater(disc.triangles.Length, 1000);
                Assert.AreEqual(Vector3.up, grid.normals[0]);
                Assert.AreEqual(Vector3.up, disc.normals[0]);

                float h0 = RealisticWaterSurfaceLibrary.SampleGerstnerWaveHeight(new Vector3(12f, 0f, 24f), 0f);
                float h1 = RealisticWaterSurfaceLibrary.SampleGerstnerWaveHeight(new Vector3(12f, 0f, 24f), 1.35f);
                Assert.IsFalse(float.IsNaN(h0) || float.IsInfinity(h0));
                Assert.IsFalse(float.IsNaN(h1) || float.IsInfinity(h1));
                Assert.Less(Mathf.Abs(h0), 0.35f, "Amplitude vertical de Gerstner deve permanecer física e controlada.");
                Assert.Greater(Mathf.Abs(h1 - h0), 0.001f, "Altura de onda Gerstner deve evoluir dinamicamente no tempo.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(grid);
                UnityEngine.Object.DestroyImmediate(disc);
            }
        }

        [Test]
        public void AllWorldBuilders_UseUnifiedRealisticWaterShader_AndSubdividedGeometry()
        {
            var root = new GameObject("UnifiedWaterSceneAudit");
            DreamWorld dream = null;
            try
            {
                // 1) Vael-Mora (rio principal + fosso do templo)
                var vm = VaelMoraWorldBuilder.Build(root.transform);
                var acidRiver = VaelMoraMapDresser.FindDeep(vm.SurfaceRoot, "Acid_River_Surface");
                Assert.IsNotNull(acidRiver, "Acid_River_Surface deve existir em Vael-Mora.");
                var riverMf = acidRiver.GetComponent<MeshFilter>();
                var riverMr = acidRiver.GetComponent<MeshRenderer>();
                Assert.IsNotNull(riverMf?.sharedMesh);
                Assert.Greater(riverMf.sharedMesh.vertexCount, 500, "Rio de Vael-Mora deve usar malha subdividida real (não Plane 10x10).");
                Assert.AreEqual(RealisticWaterSurfaceLibrary.UnifiedWaterShaderName, riverMr.sharedMaterial.shader.name);

                var pitAcid = VaelMoraMapDresser.FindDeep(vm.Root, "PitAcid_Present");
                Assert.IsNotNull(pitAcid, "PitAcid_Present deve existir no Templo.");
                Assert.Greater(pitAcid.GetComponent<MeshFilter>().sharedMesh.vertexCount, 200, "PitAcid_Present deve usar disco subdividido.");
                Assert.AreEqual(RealisticWaterSurfaceLibrary.UnifiedWaterShaderName, pitAcid.GetComponent<MeshRenderer>().sharedMaterial.shader.name);

                // 2) Planetas / Base Terra Nova (RealisticWaterInteractionController)
                var waterCtrl = root.AddComponent<RealisticWaterInteractionController>();
                var pool = waterCtrl.BuildRealisticWaterPool(root.transform, "audit_pool", Vector3.zero, 0.25f, true, 5f, 4f, 0f);
                var surf = pool.transform.Find("WaterSurface_audit_pool");
                Assert.IsNotNull(surf);
                Assert.Greater(surf.GetComponent<MeshFilter>().sharedMesh.vertexCount, 100, "Piscina de planeta deve usar malha subdividida (não Quad 4 vértices).");
                Assert.AreEqual(RealisticWaterSurfaceLibrary.UnifiedWaterShaderName, surf.GetComponent<MeshRenderer>().sharedMaterial.shader.name);

                // 3) Mundo dos Sonhos (MirrorLake + TeacupLake)
                dream = DreamWorldBuilder.Build(root.transform, DreamTier.Errante, 1);
                var mirror = VaelMoraMapDresser.FindDeep(dream.Root, "MirrorLake");
                var teacup = VaelMoraMapDresser.FindDeep(dream.Root, "TeacupLake");
                Assert.IsNotNull(mirror, "MirrorLake deve existir no Mundo dos Sonhos.");
                Assert.IsNotNull(teacup, "TeacupLake deve existir no Mundo dos Sonhos.");
                Assert.Greater(mirror.GetComponent<MeshFilter>().sharedMesh.vertexCount, 400, "MirrorLake deve usar disco subdividido.");
                Assert.Greater(teacup.GetComponent<MeshFilter>().sharedMesh.vertexCount, 200, "TeacupLake deve usar disco subdividido.");
                Assert.AreEqual(RealisticWaterSurfaceLibrary.UnifiedWaterShaderName, mirror.GetComponent<MeshRenderer>().sharedMaterial.shader.name);
                Assert.AreEqual(RealisticWaterSurfaceLibrary.UnifiedWaterShaderName, teacup.GetComponent<MeshRenderer>().sharedMaterial.shader.name);
            }
            finally
            {
                if (dream?.WaterMaterial != null) UnityEngine.Object.DestroyImmediate(dream.WaterMaterial);
                UnityEngine.Object.DestroyImmediate(root);
                DreamMaterials.ReleaseAll();
                Physics.SyncTransforms();
            }
        }

        [Test]
        public void CavernWaterPools_LightweightMeshes_SerpentCavern_AndKharDunCaverns()
        {
            // 1) Malha de poça de caverna deve ser ultra-leve (145 vértices, sem pesar!)
            var puddle = RealisticWaterSurfaceLibrary.CreateCavernPuddleMesh("TestCavernPuddle", 8f, 6f);
            try
            {
                Assert.AreEqual(145, puddle.vertexCount, "Poça de caverna deve usar malha leve de 6×24 = 145 vértices.");
                Assert.LessOrEqual(puddle.triangles.Length / 3, 280, "Orçamento leve de triângulos por poça de caverna.");
                Assert.AreEqual(Vector3.up, puddle.normals[0]);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(puddle);
            }

            // 2) Grande Caverna da Serpente (Vael-Mora): 8 poças rasas + gotejamento + Altar central seco
            var vmRoot = new GameObject("CavernWaterAudit_VaelMora");
            try
            {
                var vm = VaelMoraWorldBuilder.Build(vmRoot.transform);
                var pools = VaelMoraMapDresser.FindDeep(vm.SurfaceRoot, "SerpentCavern_WaterPools");
                Assert.IsNotNull(pools, "SerpentCavern_WaterPools deve existir na Grande Caverna da Serpente.");
                var pool0 = pools.Find("CavernWaterPool_0");
                var pool7 = pools.Find("CavernWaterPool_7");
                Assert.IsNotNull(pool0, "CavernWaterPool_0 deve existir.");
                Assert.IsNotNull(pool7, "Todas as 8 poças da Grande Caverna devem existir.");
                Assert.IsNotNull(pools.Find("Cavern_WaterDrips_FX"), "Efeito leve de gotas do teto deve existir.");
                Assert.AreEqual(RealisticWaterSurfaceLibrary.UnifiedWaterShaderName, pool0.GetComponent<MeshRenderer>().sharedMaterial.shader.name);
                Assert.AreEqual(1f, pool0.GetComponent<MeshRenderer>().sharedMaterial.GetFloat("_UseEdgeMask"), 1e-4f);
                Assert.IsNull(pool0.GetComponent<Collider>(), "Poça rasa de caverna não deve bloquear caminhada.");

                // Centro da 1ª poça (-25, -58 local) deve ativar wakes; Altar central (0,0) deve permanecer seco
                var p0World = PlanetDiscover.Core.VaelMora.VaelMoraLayout.SerpentLocalToWorld(-25f, -58f);
                var altarWorld = PlanetDiscover.Core.VaelMora.VaelMoraLayout.SerpentAltar;
                Assert.IsTrue(VaelMoraWorldBuilder.IsPointInSerpentCavernWater(new Vector3(p0World.X, 0.05f, p0World.Z), out _));
                Assert.IsFalse(VaelMoraWorldBuilder.IsPointInSerpentCavernWater(new Vector3(altarWorld.X, 0.05f, altarWorld.Z), out _));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(vmRoot);
            }

            // 3) Cavernas de Khar-Dûn (Cenário B + Cenário C)
            foreach (var kind in new[] { KharDunSceneKind.CenarioB_CavernaDos4Pilares, KharDunSceneKind.CenarioC_CidadeDoKoorEColosso })
            {
                var host = new GameObject("CavernWaterAudit_" + kind);
                var enclGo = new GameObject("Enclosure_" + kind);
                try
                {
                    var rt = host.AddComponent<KharDunSceneRuntimeController>();
                    rt.SceneKind = kind;
                    var encl = enclGo.AddComponent<KharDunCavernEnclosureController>();
                    encl.BuildForScene(rt);

                    int minPools = kind == KharDunSceneKind.CenarioB_CavernaDos4Pilares ? 5 : 6;
                    Assert.GreaterOrEqual(encl.SpawnedCavernWaterPoolCount, minPools, $"Caverna {kind} deve gerar poças de água realistas.");
                    var p0 = encl.transform.Find("KharDunCavern_WaterPools/CavernWaterPool_0");
                    Assert.IsNotNull(p0, $"{kind}: CavernWaterPool_0 ausente.");
                    Assert.AreEqual(RealisticWaterSurfaceLibrary.UnifiedWaterShaderName, p0.GetComponent<MeshRenderer>().sharedMaterial.shader.name);
                    Assert.IsNotNull(encl.transform.Find("KharDunCavern_WaterPools/Cavern_WaterDrips_FX"), $"{kind}: Cavern_WaterDrips_FX ausente.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(enclGo);
                    UnityEngine.Object.DestroyImmediate(host);
                }
            }
        }
    }
}
