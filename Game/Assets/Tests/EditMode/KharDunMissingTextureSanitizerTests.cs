using NUnit.Framework;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class KharDunMissingTextureSanitizerTests
    {
        private static KharDunMissingTextureSanitizer.FixKind C(
            string path, Vector3 size, bool nullMat = false, bool error = false, bool hasAlbedo = false,
            bool transparent = false, bool emissive = false)
            => KharDunMissingTextureSanitizer.Classify(path, nullMat, error, hasAlbedo, transparent, emissive, size);

        [Test]
        public void TexturedSurface_IsNeverTouched()
        {
            Assert.AreEqual(KharDunMissingTextureSanitizer.FixKind.None, C("floor5x_03_02", new Vector3(20f, 0.2f, 20f), hasAlbedo: true));
        }

        [Test]
        public void UntexturedHorizontalSlab_GetsFloorMaterial()
        {
            Assert.AreEqual(KharDunMissingTextureSanitizer.FixKind.Floor, C("someslab", new Vector3(6f, 0.4f, 3f), nullMat: true));
            Assert.AreEqual(KharDunMissingTextureSanitizer.FixKind.Floor, C("quad", new Vector3(8f, 0.01f, 5f)));
        }

        [Test]
        public void UntexturedVerticalBlock_GetsWallMaterial()
        {
            Assert.AreEqual(KharDunMissingTextureSanitizer.FixKind.Wall, C("edge_prop_basalt_columns", new Vector3(6f, 8f, 5f), error: true));
            Assert.AreEqual(KharDunMissingTextureSanitizer.FixKind.Wall, C("pillar", new Vector3(2f, 6f, 2f), nullMat: true));
        }

        [Test]
        public void SmallProps_Water_Vfx_Characters_Crystals_AreSkipped()
        {
            Assert.AreEqual(KharDunMissingTextureSanitizer.FixKind.None, C("smallrock", new Vector3(1f, 0.2f, 1f), nullMat: true));
            Assert.AreEqual(KharDunMissingTextureSanitizer.FixKind.None, C("kharduncavern_waterpools/cavernwaterpool_4", new Vector3(10f, 0.05f, 8f), nullMat: true));
            Assert.AreEqual(KharDunMissingTextureSanitizer.FixKind.None, C("cavernwaterpool_4_wetrockrim", new Vector3(20f, 0.01f, 18f)));
            Assert.AreEqual(KharDunMissingTextureSanitizer.FixKind.None, C("poolmist_2", new Vector3(20f, 0.5f, 18f), nullMat: true));
            Assert.AreEqual(KharDunMissingTextureSanitizer.FixKind.None, C("prop_crystal_cluster_5x_03", new Vector3(3f, 3f, 3f), nullMat: true));
            Assert.AreEqual(KharDunMissingTextureSanitizer.FixKind.None, C("hero", new Vector3(1f, 2f, 1f), nullMat: true));
            Assert.AreEqual(KharDunMissingTextureSanitizer.FixKind.None, C("slab", new Vector3(6f, 0.3f, 6f), nullMat: true, transparent: true));
            Assert.AreEqual(KharDunMissingTextureSanitizer.FixKind.None, C("glowpanel", new Vector3(6f, 0.3f, 6f), emissive: true));
        }

        [Test]
        public void ErrorShader_OnEmissiveMaterial_IsStillFixed()
        {
            Assert.AreEqual(KharDunMissingTextureSanitizer.FixKind.Wall, C("block", new Vector3(3f, 4f, 3f), error: true, emissive: true));
        }
    }
}
