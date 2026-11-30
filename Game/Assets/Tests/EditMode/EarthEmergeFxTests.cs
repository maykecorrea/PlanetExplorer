using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Saída da terra (revisão do Mayke em 842bed1): decal de rachaduras pequeno e que some; poeira curta; nada chapado/laranja.</summary>
    public class EarthEmergeFxTests
    {
        [Test]
        public void DecalAlpha_FadesInFast_AndIsGoneWithin2Seconds()
        {
            Assert.AreEqual(0f, EarthEmergeFx.DecalAlphaAt(0f), 1e-5f);
            Assert.Greater(EarthEmergeFx.DecalAlphaAt(0.3f), 0.95f, "aparece rápido");
            Assert.Greater(EarthEmergeFx.DecalAlphaAt(1.0f), 0.95f);
            Assert.Less(EarthEmergeFx.DecalAlphaAt(1.6f), 0.25f, "já sumindo");
            Assert.AreEqual(0f, EarthEmergeFx.DecalAlphaAt(EarthEmergeFx.DecalLifeSeconds), 1e-5f);
            Assert.That(EarthEmergeFx.DecalLifeSeconds, Is.InRange(1.5f, 2.0f));
            Assert.LessOrEqual(EarthEmergeFx.MaxDecalRadius, 1.2f);
            Assert.LessOrEqual(EarthEmergeFx.DustLifeMaxSeconds, 1.2f, "poeira se dissipa em ~1 s");
        }

        [Test]
        public void Tint_IsNeutralDark_NeverSaturatedOrange()
        {
            foreach (var g in new[] { new Color(1f, 0.5f, 0.1f), new Color(0.2f, 0.45f, 0.9f), Color.white, Color.black })
            {
                var c = EarthEmergeFx.TintFromGround(g);
                float sat = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                Assert.Less(sat, 0.12f, $"dessaturado ({g})");
            }
            var d = EarthEmergeFx.DefaultTint;
            Assert.Less(Mathf.Max(d.r, Mathf.Max(d.g, d.b)) - Mathf.Min(d.r, Mathf.Min(d.g, d.b)), 0.06f);
        }

        [Test]
        public void Play_SmallGroundAlignedDecal_EndsByItself()
        {
            var root = new GameObject("earth_test_root");
            try
            {
                var fx = EarthEmergeFx.Create(root.transform);
                fx.Play(new Vector3(0f, -500f, 0f), new Vector3(0.3f, 0.8f, 1f), 0.45f, 0.95f, 2f);
                Assert.IsTrue(fx.Playing);
                Assert.LessOrEqual(fx.DecalRadius, EarthEmergeFx.MaxDecalRadius + 1e-4f);
                Assert.Greater(Vector3.Dot(fx.DecalUp, Vector3.up), 0.99f, "deitado no chão (sem chão: normal +Y), sem giro próprio");
                const float dt = 1f / 30f;
                for (float t = 0f; t < 3.5f && fx.Playing; t += dt) { fx.Tick(dt); fx.Simulate(dt); }
                Assert.IsFalse(fx.Playing, "termina sozinho");
                Assert.AreEqual(0, fx.LiveParticles);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
