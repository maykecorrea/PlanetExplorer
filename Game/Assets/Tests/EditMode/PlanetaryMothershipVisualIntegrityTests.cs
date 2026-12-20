using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Trava de regressão da Nave-Mãe Planetária (Base Central) no Espaço 3D:
    /// - MAGENTA: os materiais da Nave-Mãe não podem ir para <c>_playerShipRuntimeMats</c>, que é destruída
    ///   sempre que a nave do jogador é reconstruída (material destruído = render magenta).
    /// - CASCO RASGADO: o FBX <c>ship_anu_ark_planetary.fbx</c> precisa existir soldado (malha fechada) com as 4 texturas PBR.
    /// </summary>
    public sealed class PlanetaryMothershipVisualIntegrityTests
    {
        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        [Test]
        public void Mothership_UsesDedicatedMaterialList_NeverPlayerShipList()
        {
            string path = Path.Combine(ResolveGameAssetsRoot(), "Scripts", "Presentation", "SpaceFlightWorld3DController.cs");
            Assert.IsTrue(File.Exists(path), path);
            string src = File.ReadAllText(path);

            int idx = src.IndexOf("PlanetaryMothership_CentralBase_3D");
            Assert.Greater(idx, 0, "Spawn da Nave-Mãe não encontrado.");
            int start = src.LastIndexOf("InstantiateFittedShip(", idx);
            Assert.Greater(start, 0);
            string spawnCall = src.Substring(start, idx - start);

            StringAssert.Contains("createdMaterialsOut: _mothershipRuntimeMats", spawnCall);
            StringAssert.DoesNotContain("_playerShipRuntimeMats", spawnCall,
                "Materiais da Nave-Mãe na lista da nave do jogador => destruídos no rebuild => MAGENTA.");
            Assert.IsTrue(Regex.IsMatch(src, @"void\s+ClearMothershipRuntimeMaterials\s*\("));
        }

        [Test]
        public void ShipMaterials_ResolveUrpLit_FromSerializedResourcesTemplate()
        {
            string assets = ResolveGameAssetsRoot();
            string helper = File.ReadAllText(Path.Combine(assets, "Scripts", "Presentation", "PlayableShipVisualHelper.cs"));
            StringAssert.Contains("Shader litShader = ResolveShipLitShader();", helper);
            StringAssert.Contains("Resources.Load<Material>(\"HD2D_PBRNormalTemplate\")", helper);

            string template = File.ReadAllText(Path.Combine(assets, "Resources", "HD2D_PBRNormalTemplate.mat"));
            // guid oficial do shader "Universal Render Pipeline/Lit"
            StringAssert.Contains("933532a4fcc9baf4fa0491de14d08ed7", template);
        }

        [Test]
        public void Mothership_FbxAndPbrTextures_Exist()
        {
            Assert.AreEqual("ship_anu_ark_planetary", SpaceFlightPhysicsWorld.PlanetaryMothershipShipId);
            var def = PlayableShipCatalog.TryGetExact(SpaceFlightPhysicsWorld.PlanetaryMothershipShipId);
            Assert.IsNotNull(def);

            string res = Path.Combine(ResolveGameAssetsRoot(), "Resources");
            Assert.IsTrue(File.Exists(Path.Combine(res, def.ModelResourcePath + ".fbx")), def.ModelResourcePath);
            foreach (var suffix in new[] { "_albedo", "_normal", "_metallic", "_emissive" })
                Assert.IsTrue(File.Exists(Path.Combine(res, def.PbrTexturePrefix + suffix + ".png")), def.PbrTexturePrefix + suffix);
        }
    }
}
