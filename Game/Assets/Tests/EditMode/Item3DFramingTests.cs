using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Enquadramento automático do visualizador 3D de itens (função pura).</summary>
    public class Item3DFramingTests
    {
        private const float Fov = 34f;
        private const float TexAspect = 1024f / 720f;

        /// <summary>Raio projetado (em fração da meia-altura/meia-largura visível) da esfera na distância d.</summary>
        private static float ProjectedFill(float radius, float d, float fov, float aspect)
        {
            float tanV = Mathf.Tan(Mathf.Deg2Rad * fov * 0.5f);
            float tanMin = Mathf.Min(tanV, tanV * aspect);
            float sinHalf = tanMin / Mathf.Sqrt(1f + tanMin * tanMin);
            return (radius / d) / sinHalf;
        }

        [Test]
        public void Sphere_CombinesAllRenderers_AndCentersOnCombinedBounds()
        {
            var list = new List<Bounds>
            {
                new Bounds(new Vector3(1f, 0f, 0f), new Vector3(2f, 2f, 2f)),
                new Bounds(new Vector3(-1f, 0f, 0f), new Vector3(2f, 2f, 2f))
            };
            Assert.IsTrue(Item3DFraming.TryComputeSphere(list, out var c, out float r));
            Assert.AreEqual(0f, c.magnitude, 1e-4f);
            // Nenhum canto de nenhum Renderer pode ficar fora da esfera.
            foreach (var b in list)
                for (int sx = -1; sx <= 1; sx += 2) for (int sy = -1; sy <= 1; sy += 2) for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3(sx, sy, sz));
                    Assert.LessOrEqual(Vector3.Distance(corner, c), r + 1e-4f);
                }
        }

        [Test]
        public void Sphere_ThinLongWeapon_RadiusIsHalfLengthOrdered_AndEmptyListFails()
        {
            var sword = new List<Bounds> { new Bounds(Vector3.zero, new Vector3(0.1f, 3.0f, 0.1f)) };
            Assert.IsTrue(Item3DFraming.TryComputeSphere(sword, out _, out float r));
            Assert.AreEqual(1.5f, r, 0.02f);
            Assert.IsFalse(Item3DFraming.TryComputeSphere(new List<Bounds>(), out _, out _));
            Assert.IsFalse(Item3DFraming.TryComputeSphere(null, out _, out _));
        }

        [TestCase(0.95f, 1.42f)] [TestCase(0.40f, 1.42f)] [TestCase(2.5f, 1.0f)] [TestCase(0.95f, 0.6f)]
        public void FitDistance_SphereFitsWithTwelvePercentMargin_ScaleToFit(float radius, float displayAspect)
        {
            float d = Item3DFraming.ComputeFitDistance(radius, Fov, TexAspect, displayAspect, cropToFill: false);
            float fill = ProjectedFill(radius, d, Fov, TexAspect);
            Assert.AreEqual(1f / 1.12f, fill, 0.005f, "Esfera ocupa ~89% da menor dimensão (12% de respiro).");
        }

        [Test]
        public void FitDistance_CropToFill_NarrowViewportNeedsMoreDistanceThanWide()
        {
            float wide = Item3DFraming.ComputeFitDistance(1f, Fov, TexAspect, 2.2f, cropToFill: true);
            float same = Item3DFraming.ComputeFitDistance(1f, Fov, TexAspect, TexAspect, cropToFill: true);
            float narrow = Item3DFraming.ComputeFitDistance(1f, Fov, TexAspect, 0.7f, cropToFill: true);
            Assert.Greater(wide, same, "Viewport mais largo corta o topo/base do RT: precisa afastar.");
            Assert.Greater(narrow, same, "Viewport estreito corta as laterais do RT: precisa afastar.");
            // Com ScaleToFit o aspect do display não muda a distância.
            Assert.AreEqual(
                Item3DFraming.ComputeFitDistance(1f, Fov, TexAspect, 0.7f, false),
                Item3DFraming.ComputeFitDistance(1f, Fov, TexAspect, 2.2f, false), 1e-4f);
        }

        [Test]
        public void FitDistance_ScalesLinearlyWithRadius_AndMarginAddsDistance()
        {
            float a = Item3DFraming.ComputeFitDistance(1f, Fov, TexAspect, 0f, false);
            float b = Item3DFraming.ComputeFitDistance(2f, Fov, TexAspect, 0f, false);
            Assert.AreEqual(a * 2f, b, 1e-3f);
            Assert.Greater(Item3DFraming.ComputeFitDistance(1f, Fov, TexAspect, 0f, false, 0.20f), a);
        }

        [Test]
        public void ClipPlanes_ContainSphereAcrossZoomRange()
        {
            float fit = Item3DFraming.ComputeFitDistance(0.95f, Fov, TexAspect, 0f, false);
            Item3DFraming.ComputeZoomRange(fit, out float min, out float max);
            Assert.Less(min, fit); Assert.Greater(max, fit);
            Item3DFraming.ComputeClipPlanes(min, max, 0.95f, out float near, out float far);
            Assert.GreaterOrEqual(near, 0.02f);
            Assert.LessOrEqual(near, min - 0.95f + 1e-4f, "near não pode cortar a parte da frente da esfera no zoom máximo.");
            Assert.GreaterOrEqual(far, max + 0.95f, "far não pode cortar a parte de trás da esfera no zoom mínimo.");
        }

        [Test]
        public void FloorFraction_StaysInRange_AndTallerItemsPushFloorDown()
        {
            float d = 3f;
            float flat = Item3DFraming.ComputeFloorFraction(new Vector3(0.9f, 0.05f, 0.1f), 12f, d, Fov);
            float tall = Item3DFraming.ComputeFloorFraction(new Vector3(0.3f, 0.8f, 0.3f), 12f, d, Fov);
            Assert.GreaterOrEqual(flat, Item3DFraming.FloorMinFraction);
            Assert.LessOrEqual(tall, Item3DFraming.FloorMaxFraction);
            Assert.Greater(tall, flat);
        }

        [Test]
        public void MapTextureY_LetterboxShrinksTowardCenter_CropExpandsAwayFromCenter()
        {
            Assert.AreEqual(0.8f, Item3DFraming.MapTextureYToElement(0.8f, 1.42f, 1.42f, false), 1e-4f);
            Assert.Less(Item3DFraming.MapTextureYToElement(0.8f, 1.42f, 0.9f, false), 0.8f);
            Assert.Greater(Item3DFraming.MapTextureYToElement(0.8f, 1.42f, 2.4f, true), 0.8f);
            Assert.AreEqual(0.8f, Item3DFraming.MapTextureYToElement(0.8f, 1.42f, 2.4f, false), 1e-4f);
        }
    }
}
