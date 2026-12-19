using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class RealisticPlanetsVisualPipelineTests
    {
        private static string PlanetTexturesDir =>
            Path.Combine(Application.dataPath, "Resources/Textures/Planets");

        private static string PlanetModelsDir =>
            Path.Combine(Application.dataPath, "Resources/Models/Planets");

        private static string EnvShadersDir =>
            Path.Combine(Application.dataPath, "Resources/Shaders/Environment");

        [Test]
        public void All11PlanetsHaveHighRes2KPbrTexturesAndPreservedOriginalMeshes()
        {
            for (int i = 1; i <= 11; i++)
            {
                string fbx = Path.Combine(PlanetModelsDir, $"planet_{i}.fbx");
                string albedo = Path.Combine(PlanetTexturesDir, $"planet_{i}_albedo.png");
                string normal = Path.Combine(PlanetTexturesDir, $"planet_{i}_normal.png");
                string emissive = Path.Combine(PlanetTexturesDir, $"planet_{i}_emissive.png");

                Assert.IsTrue(File.Exists(fbx), $"Malha original ausente: {fbx}");
                Assert.IsTrue(File.Exists(albedo), $"Textura 2K Albedo ausente: {albedo}");
                Assert.IsTrue(File.Exists(normal), $"Textura 2K Normal Map ausente: {normal}");
                Assert.IsTrue(File.Exists(emissive), $"Textura 2K Emissive ausente: {emissive}");

                // Garante que NÃO é mais o atlas antigo de 6KB ("massinha")
                Assert.Greater(new FileInfo(albedo).Length, 100_000, $"planet_{i}_albedo.png pequeno demais (deve ser 2K realista).");
                Assert.Greater(new FileInfo(normal).Length, 100_000, $"planet_{i}_normal.png pequeno demais (deve ser 2K realista).");
            }

            string clouds = Path.Combine(PlanetTexturesDir, "planet_clouds_realistic.png");
            Assert.IsTrue(File.Exists(clouds), "Camada de nuvens 2K ausente.");
            Assert.Greater(new FileInfo(clouds).Length, 100_000, "planet_clouds_realistic.png deve ser 2K realista.");
        }

        [Test]
        public void CustomPlanetaryShadersExistOnDisk()
        {
            Assert.IsTrue(File.Exists(Path.Combine(EnvShadersDir, "PD_RealisticPlanet.shader")),
                "Shader PD_RealisticPlanet.shader ausente.");
            Assert.IsTrue(File.Exists(Path.Combine(EnvShadersDir, "PD_PlanetAtmosphere.shader")),
                "Shader PD_PlanetAtmosphere.shader ausente.");
        }

        [Test]
        public void OfficialAndVariantPlanetLooksSupportShapeReuseAcrossAll11Worlds()
        {
            var galaxy = new StarGalaxySystem(7742);
            Assert.AreEqual(11, galaxy.Planets.Count, "A galáxia deve conter os 11 planetas oficiais.");

            for (int i = 1; i <= 11; i++)
            {
                var look = StarMapRenderer.GetOfficialPlanetLook(i);
                Assert.AreEqual(i, look.TextureIndex);
                Assert.Greater(look.BumpScale, 0.8f);
                Assert.Greater(look.AtmosphereIntensity, 0.5f);
            }

            var variant = StarMapRenderer.CreateVariantPlanetLook(
                baseTextureIndex: 6,
                surfaceTint: new Color(0.55f, 0.85f, 1.0f),
                atmosphereColor: new Color(0.25f, 0.90f, 1.0f),
                emissionTint: new Color(0.40f, 0.95f, 1.0f),
                glossScale: 1.15f,
                cloudOpacity: 0.45f);

            Assert.AreEqual(6, variant.TextureIndex);
            Assert.AreEqual(1.15f, variant.SmoothnessScale, 0.001f);
            Assert.AreEqual(0.45f, variant.CloudOpacity, 0.001f);
        }

        [Test]
        public void SecretPlanetModelShadersAndAllSharedExteriorInteriorTexturesExistOnDisk()
        {
            string fbx = Path.Combine(PlanetModelsDir, "planet_secret_aether.fbx");
            Assert.IsTrue(File.Exists(fbx), $"Malha 3D do Planeta Secreto ausente: {fbx}");
            Assert.Greater(new FileInfo(fbx).Length, 50_000, "planet_secret_aether.fbx parece vazio ou corrompido.");

            Assert.IsTrue(File.Exists(Path.Combine(EnvShadersDir, "PD_SecretPlanetAether.shader")),
                "Shader PD_SecretPlanetAether.shader ausente.");
            Assert.IsTrue(File.Exists(Path.Combine(EnvShadersDir, "PD_SecretPlanetRibbon.shader")),
                "Shader PD_SecretPlanetRibbon.shader ausente.");

            foreach (string resPath in SecretPlanetBiomeRegistry.SharedExteriorInteriorTexturePaths)
            {
                string fullPath = Path.Combine(Application.dataPath, "Resources", resPath + ".png");
                Assert.IsTrue(File.Exists(fullPath), $"Textura compartilhada Exterior/Interior ausente: {fullPath}");
                Assert.Greater(new FileInfo(fullPath).Length, 20_000, $"Textura compartilhada pequena demais: {fullPath}");
            }

            string cavityPath = Path.Combine(Application.dataPath, "Resources", SecretPlanetBiomeRegistry.ExteriorCavityMaskPath + ".png");
            Assert.IsTrue(File.Exists(cavityPath), $"Mapa AO/Cavity do Planeta Secreto ausente: {cavityPath}");

            var secretNode = SecretPlanetBiomeRegistry.CreateSecretPlanetNode(7742);
            Assert.AreEqual(SecretPlanetBiomeRegistry.SecretPlanetId, secretNode.PlanetId);
            Assert.AreEqual("arconte_eter", SecretPlanetBiomeRegistry.UnlocksSpecialClassId);
        }

        [Test]
        public void All28PlanetsAndCloudsAreFullHdOr4KUhdWithZeroDownscaleAndZeroCrunchInMeta()
        {
            // 1) Todos os 11 planetas oficiais de campanha + Confederado + Nuvens em 4K UHD (4096x2048 >= 1920x1080)
            for (int i = 1; i <= 11; i++)
            {
                AssertPngAtLeastAndHighResMeta(Path.Combine(PlanetTexturesDir, $"planet_{i}_albedo.png"), 3840, 1920, requireMaxTex4096: true);
                AssertPngAtLeastAndHighResMeta(Path.Combine(PlanetTexturesDir, $"planet_{i}_normal.png"), 3840, 1920, requireMaxTex4096: true);
                AssertPngAtLeastAndHighResMeta(Path.Combine(PlanetTexturesDir, $"planet_{i}_emissive.png"), 3840, 1920, requireMaxTex4096: true);
            }

            AssertPngAtLeastAndHighResMeta(Path.Combine(PlanetTexturesDir, "planet_confederado_galactico_albedo.png"), 3840, 1920, requireMaxTex4096: true);
            AssertPngAtLeastAndHighResMeta(Path.Combine(PlanetTexturesDir, "planet_confederado_galactico_normal.png"), 3840, 1920, requireMaxTex4096: true);
            AssertPngAtLeastAndHighResMeta(Path.Combine(PlanetTexturesDir, "planet_confederado_galactico_emissive.png"), 3840, 1920, requireMaxTex4096: true);
            AssertPngAtLeastAndHighResMeta(Path.Combine(PlanetTexturesDir, "planet_clouds_realistic.png"), 3840, 1920, requireMaxTex4096: true);

            // 2) Todos os 15 planetas Cosmos extras (12..25 + Júpiter Titã) em 4K UHD (4096x2048) + _tex opaco para Atlas 2D
            string cosmosDir = Path.Combine(PlanetTexturesDir, "Cosmos");
            for (int idx = 12; idx <= 26; idx++)
            {
                string prefix = idx == 26 ? "planet_cosmos_jupiter" : $"planet_cosmos_{idx:00}";
                AssertPngAtLeastAndHighResMeta(Path.Combine(cosmosDir, $"{prefix}_albedo.png"), 3840, 1920, requireMaxTex4096: true);
                AssertPngAtLeastAndHighResMeta(Path.Combine(cosmosDir, $"{prefix}_normal.png"), 3840, 1920, requireMaxTex4096: true);
                AssertPngAtLeastAndHighResMeta(Path.Combine(cosmosDir, $"{prefix}_emissive.png"), 3840, 1920, requireMaxTex4096: true);
                Assert.IsTrue(File.Exists(Path.Combine(cosmosDir, $"{prefix}_tex.png")), $"Textura opaca 2D ausente para Atlas Estelar: {prefix}_tex.png");
            }

            // 3) Todos os 8 mapas do Planeta Secreto >= 1080p (2048x2048 ou 2048x1152)
            string secretDir = Path.Combine(PlanetTexturesDir, "SecretPlanet");
            foreach (string png in Directory.GetFiles(secretDir, "*.png"))
            {
                AssertPngAtLeastAndHighResMeta(png, 1920, 1080, requireMaxTex4096: true);
            }
        }

        [Test]
        public void PlanetaryShadersAndLayersEnforceSeamless4KGradAlignedNormalsAndHighResSpheres()
        {
            string planetShader = File.ReadAllText(Path.Combine(EnvShadersDir, "PD_RealisticPlanet.shader"));
            StringAssert.Contains("ComputeSeamlessEquirectGrad", planetShader, "Shader planetário precisa de gradientes wrap-safe (zero costura no meridiano).");
            StringAssert.Contains("SAMPLE_TEXTURE2D_GRAD", planetShader, "Shader planetário deve amostrar 4K com SAMPLE_TEXTURE2D_GRAD.");
            StringAssert.Contains("SampleAlignedSphericalNormalOS", planetShader, "Normal map deve estar alinhado 1:1 à geologia equiretangular.");
            StringAssert.Contains("PD_PlanetMicroFbm", planetShader, "Shader deve injetar micro-detalhe orbital 3D em aproximação.");

            string cloudShader = File.ReadAllText(Path.Combine(EnvShadersDir, "PD_PlanetCloudLayer.shader"));
            StringAssert.Contains("SAMPLE_TEXTURE2D_GRAD", cloudShader, "Shader de nuvens deve usar SAMPLE_TEXTURE2D_GRAD sem costura.");

            Assert.GreaterOrEqual(SpaceFlightWorld3DController.PlanetSphereLonSegments, 96, "Esfera planetária deve ter malha suave AAA (>=96 segmentos).");
            Assert.GreaterOrEqual(SpaceFlightWorld3DController.PlanetSphereLatSegments, 64, "Esfera planetária deve ter malha suave AAA (>=64 anéis).");
        }

        private static void AssertPngAtLeastAndHighResMeta(string pngPath, int minW, int minH, bool requireMaxTex4096)
        {
            Assert.IsTrue(File.Exists(pngPath), $"Textura planetária 4K ausente: {pngPath}");
            ReadPngDimensions(pngPath, out int w, out int h);
            Assert.GreaterOrEqual(w, minW, $"Largura abaixo do padrão Full HD/4K em {Path.GetFileName(pngPath)}: {w}x{h}");
            Assert.GreaterOrEqual(h, minH, $"Altura abaixo do padrão Full HD/4K em {Path.GetFileName(pngPath)}: {w}x{h}");

            string metaPath = pngPath + ".meta";
            Assert.IsTrue(File.Exists(metaPath), $".meta ausente para {pngPath}");
            string meta = File.ReadAllText(metaPath);
            if (requireMaxTex4096)
            {
                StringAssert.Contains("maxTextureSize: 4096", meta, $"{Path.GetFileName(pngPath)} deve importar em 4096 no Unity (sem downscale).");
                StringAssert.DoesNotContain("maxTextureSize: 512", meta, $"{Path.GetFileName(pngPath)} ainda contém cap legado 512.");
                StringAssert.Contains("crunchedCompression: 0", meta, $"{Path.GetFileName(pngPath)} não pode usar Crunch lossy.");
                StringAssert.Contains("aniso: 16", meta, $"{Path.GetFileName(pngPath)} deve usar aniso 16.");
            }
        }

        private static void ReadPngDimensions(string pngPath, out int width, out int height)
        {
            byte[] hdr = new byte[24];
            using (var fs = File.OpenRead(pngPath))
            {
                int read = fs.Read(hdr, 0, hdr.Length);
                Assert.AreEqual(24, read, $"Cabeçalho PNG truncado: {pngPath}");
            }
            Assert.AreEqual(0x89, hdr[0], $"Assinatura PNG inválida: {pngPath}");
            Assert.AreEqual((byte)'P', hdr[1], $"Assinatura PNG inválida: {pngPath}");
            Assert.AreEqual((byte)'N', hdr[2], $"Assinatura PNG inválida: {pngPath}");
            Assert.AreEqual((byte)'G', hdr[3], $"Assinatura PNG inválida: {pngPath}");
            width = (hdr[16] << 24) | (hdr[17] << 16) | (hdr[18] << 8) | hdr[19];
            height = (hdr[20] << 24) | (hdr[21] << 16) | (hdr[22] << 8) | hdr[23];
        }
    }
}
