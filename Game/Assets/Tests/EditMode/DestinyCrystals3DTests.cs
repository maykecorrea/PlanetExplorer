using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class DestinyCrystals3DTests
    {
        [Test]
        public void DestinyCrystalCatalog_HasAll7CanonicalCrystals_AlignedWithMainStory()
        {
            Assert.AreEqual(7, DestinyCrystalCatalog.All.Count, "Devem existir exatamente 7 Cristais do Destino.");

            var seenIds = new HashSet<string>();
            for (int n = 1; n <= 7; n++)
            {
                var def = DestinyCrystalCatalog.GetByNumber(n);
                Assert.IsNotNull(def, $"Cristal #{n} ausente no catálogo.");
                Assert.AreEqual(n, def.FragmentNumber);
                Assert.IsTrue(seenIds.Add(def.CrystalId), $"ID duplicado: {def.CrystalId}");
                Assert.IsNotNull(DestinyCrystalCatalog.GetById(def.CrystalId));
                Assert.IsNotNull(DestinyCrystalCatalog.GetByChapterId(def.ChapterId));
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.CanonicalFragmentName));
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.ModelResourcePath));
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.IconResourcePath));
            }
        }

        [Test]
        public void All7DestinyCrystals_HaveReal3DModels_PbrTexturesOrMultiMat_And256IconsInResources()
        {
            for (int n = 1; n <= 7; n++)
            {
                var def = DestinyCrystalCatalog.GetByNumber(n);
                var prefab = Resources.Load<GameObject>(def.ModelResourcePath);
                Assert.IsNotNull(prefab, $"FBX 3D ausente em Resources: {def.ModelResourcePath}");
                var mf = prefab.GetComponentInChildren<MeshFilter>(true);
                Assert.IsNotNull(mf, $"MeshFilter ausente em {def.ModelResourcePath}");
                Assert.IsNotNull(mf.sharedMesh, $"Mesh vazia em {def.ModelResourcePath}");
                Assert.Greater(mf.sharedMesh.vertexCount, 100, $"Mesh de {def.ModelResourcePath} com poucos vértices.");

                var icon = Resources.Load<Texture2D>(def.IconResourcePath);
                Assert.IsNotNull(icon, $"Ícone UI 256×256 ausente em Resources: {def.IconResourcePath}");
                Assert.GreaterOrEqual(icon.width, 256, $"Largura do ícone {def.IconResourcePath} deveria ser >= 256 (arte do Mayke em 512).");
                Assert.AreEqual(icon.width, icon.height, $"Ícone {def.IconResourcePath} deve ser quadrado.");

                if (!def.UsesMultiMaterialPbr)
                {
                    var albedo = Resources.Load<Texture2D>(def.AlbedoTextureResourcePath);
                    var normal = Resources.Load<Texture2D>(def.NormalTextureResourcePath);
                    Assert.IsNotNull(albedo, $"Albedo PBR ausente para cristal #{n}: {def.AlbedoTextureResourcePath}");
                    Assert.IsNotNull(normal, $"Normal PBR ausente para cristal #{n}: {def.NormalTextureResourcePath}");
                }
            }
        }

        [Test]
        public void DestinyCrystalFloating3DController_SpawnsOnAltar_AndSwordOrbitRing()
        {
            var altar = new GameObject("TestAltarRoot");
            var swordAnchor = new GameObject("TestSwordAnchor");
            try
            {
                var ctrl = DestinyCrystalFloating3DController.SpawnCrystalOnAltar(
                    fragmentNumber: 1,
                    parent: altar.transform,
                    localPosition: new Vector3(0f, 1.5f, 0f),
                    uniformScale: 1.0f,
                    addShadowlessLight: true,
                    addAuraMotes: true);

                Assert.IsNotNull(ctrl);
                Assert.AreEqual(1, ctrl.FragmentNumber);
                Assert.IsNotNull(ctrl.ModelInstance);
                Assert.IsNotNull(ctrl.GlowLight);
                Assert.AreEqual(LightShadows.None, ctrl.GlowLight.shadows, "Luz do cristal deve ser shadowless.");

                var ring = DestinyCrystalFloating3DController.SpawnCollectedSwordOrbitRing(swordAnchor.transform, 7);
                Assert.AreEqual(7, ring.Count, "Órbita completa da Espada do Destino deve instanciar os 7 cristais.");
                for (int i = 0; i < 7; i++)
                {
                    Assert.AreEqual(i + 1, ring[i].FragmentNumber);
                    Assert.IsNotNull(ring[i].ModelInstance);
                }
            }
            finally
            {
                Object.DestroyImmediate(altar);
                Object.DestroyImmediate(swordAnchor);
            }
        }
    }
}
