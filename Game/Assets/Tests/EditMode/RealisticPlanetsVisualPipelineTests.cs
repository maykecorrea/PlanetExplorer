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
    }
}
