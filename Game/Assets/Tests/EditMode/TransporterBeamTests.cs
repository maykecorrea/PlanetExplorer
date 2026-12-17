using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class TransporterBeamTests
    {
        private readonly List<Object> _spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _spawned.Count; i++)
                if (_spawned[i] != null) Object.DestroyImmediate(_spawned[i]);
            _spawned.Clear();
            foreach (var fx in Object.FindObjectsByType<TransporterBeamFx>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(fx.gameObject);
            TransporterBeamFx.ConsumePendingArrival();
        }

        [Test]
        public void Dematerialize_StartsWhole_EndsFullyDissolved_AndIsMonotonic()
        {
            Assert.AreEqual(0f, TransporterBeamTimeline.Evaluate(TransporterBeamMode.Dematerialize, 0f).Dissolve, 1e-5f);
            Assert.AreEqual(0f, TransporterBeamTimeline.Evaluate(TransporterBeamMode.Dematerialize, TransporterBeamTimeline.ChargeEnd).Dissolve, 1e-5f,
                "Durante a carga o corpo só cintila, ainda não some.");
            Assert.AreEqual(1f, TransporterBeamTimeline.Evaluate(TransporterBeamMode.Dematerialize, TransporterBeamTimeline.DissolveEnd).Dissolve, 1e-5f);
            Assert.AreEqual(1f, TransporterBeamTimeline.Evaluate(TransporterBeamMode.Dematerialize, 1f).Dissolve, 1e-5f);
            float prev = -1f;
            for (int i = 0; i <= 100; i++)
            {
                float d = TransporterBeamTimeline.Evaluate(TransporterBeamMode.Dematerialize, i / 100f).Dissolve;
                Assert.GreaterOrEqual(d, prev - 1e-6f);
                prev = d;
            }
        }

        [Test]
        public void Materialize_IsTimeMirrorOfDematerialize_ForDissolve()
        {
            for (int i = 0; i <= 20; i++)
            {
                float t = i / 20f;
                float a = TransporterBeamTimeline.Evaluate(TransporterBeamMode.Materialize, t).Dissolve;
                float b = TransporterBeamTimeline.Evaluate(TransporterBeamMode.Dematerialize, 1f - t).Dissolve;
                Assert.AreEqual(b, a, 1e-5f);
            }
            Assert.AreEqual(1f, TransporterBeamTimeline.Evaluate(TransporterBeamMode.Materialize, 0f).Dissolve, 1e-5f, "Chegada começa invisível.");
            Assert.AreEqual(0f, TransporterBeamTimeline.Evaluate(TransporterBeamMode.Materialize, 1f).Dissolve, 1e-5f, "Chegada termina com o corpo inteiro.");
        }

        [Test]
        public void Energy_Light_Ground_AreZeroAtEnds_AndPeakMidway()
        {
            var a = TransporterBeamTimeline.Evaluate(TransporterBeamMode.Dematerialize, 0f);
            var z = TransporterBeamTimeline.Evaluate(TransporterBeamMode.Dematerialize, 1f);
            var m = TransporterBeamTimeline.Evaluate(TransporterBeamMode.Dematerialize, 0.5f);
            Assert.AreEqual(0f, a.Emission01, 1e-5f);
            Assert.AreEqual(0f, z.Emission01, 1e-5f);
            Assert.AreEqual(0f, z.Light01, 1e-5f);
            Assert.AreEqual(0f, z.Ground01, 1e-5f);
            Assert.Greater(m.Emission01, 0.9f);
            Assert.Greater(m.Light01, 0.9f);
            Assert.Greater(m.Shimmer, 0.9f);
            Assert.AreEqual(1f - m.Dissolve, m.SweepFront01, 1e-5f, "Frente de dissolução desce de cima para baixo.");
            var flash = TransporterBeamTimeline.Evaluate(TransporterBeamMode.Materialize, 0.88f);
            Assert.Greater(flash.Light01, 0.9f, "Clarão de chegada quando o corpo se recompõe.");
        }

        [Test]
        public void Evaluate_ClampsAndHandlesNaN()
        {
            Assert.AreEqual(0f, TransporterBeamTimeline.Evaluate(TransporterBeamMode.Dematerialize, -3f).Dissolve, 1e-5f);
            Assert.AreEqual(1f, TransporterBeamTimeline.Evaluate(TransporterBeamMode.Dematerialize, 9f).Dissolve, 1e-5f);
            Assert.AreEqual(0f, TransporterBeamTimeline.Evaluate(TransporterBeamMode.Dematerialize, float.NaN).Dissolve, 1e-5f);
            Assert.AreEqual(TransporterBeamTimeline.DefaultDuration, TransporterBeamTimeline.ClampDuration(0f), 1e-5f);
            Assert.AreEqual(TransporterBeamTimeline.DefaultDuration, TransporterBeamTimeline.ClampDuration(float.NaN), 1e-5f);
            Assert.AreEqual(TransporterBeamTimeline.MaxDuration, TransporterBeamTimeline.ClampDuration(99f), 1e-5f);
            Assert.AreEqual(TransporterBeamTimeline.MinDuration, TransporterBeamTimeline.ClampDuration(0.1f), 1e-5f);
            Assert.AreEqual(0.5f, TransporterBeamTimeline.Progress(1.1f, 2.2f), 1e-5f);
            Assert.AreEqual(1f, TransporterBeamTimeline.Progress(50f, 2.2f), 1e-5f);
            Assert.GreaterOrEqual(TransporterBeamTimeline.DefaultDuration, 1.5f);
            Assert.LessOrEqual(TransporterBeamTimeline.DefaultDuration, 2.5f);
        }

        [Test]
        public void MotesToEmit_AccumulatesFractions_AndRespectsCap()
        {
            float carry = 0f;
            int total = 0;
            for (int i = 0; i < 60; i++) total += TransporterBeamTimeline.MotesToEmit(100f, 1f / 60f, ref carry);
            Assert.AreEqual(100, total, 1, "100/s por 1 s ≈ 100 partículas, sem perder frações.");
            carry = 0f;
            Assert.AreEqual(TransporterBeamTimeline.MaxMotesPerFrame, TransporterBeamTimeline.MotesToEmit(100000f, 0.1f, ref carry));
            Assert.AreEqual(0f, carry, 1e-5f, "Estouro de teto zera o acumulador (sem rajada atrasada).");
            Assert.AreEqual(0, TransporterBeamTimeline.MotesToEmit(0f, 0.1f, ref carry));
            Assert.AreEqual(0, TransporterBeamTimeline.MotesToEmit(50f, 0f, ref carry));
        }

        [Test]
        public void SilhouetteProfile_IsNotACylinder()
        {
            float hips = TransporterBeamTimeline.SilhouetteRadius01(0.45f);
            float shoulders = TransporterBeamTimeline.SilhouetteRadius01(0.72f);
            float neck = TransporterBeamTimeline.SilhouetteRadius01(0.80f);
            float top = TransporterBeamTimeline.SilhouetteRadius01(1f);
            Assert.Greater(shoulders, hips);
            Assert.Less(neck, shoulders * 0.5f);
            Assert.Less(top, neck);
            for (int i = 0; i <= 50; i++)
            {
                float r = TransporterBeamTimeline.SilhouetteRadius01(i / 50f);
                Assert.Greater(r, 0f);
                Assert.LessOrEqual(r, 1f);
            }
        }

        [Test]
        public void PendingArrival_IsConsumedOnce()
        {
            TransporterBeamFx.ConsumePendingArrival();
            Assert.IsFalse(TransporterBeamFx.HasPendingArrival);
            TransporterBeamFx.RequestArrivalOnNextScene();
            Assert.IsTrue(TransporterBeamFx.HasPendingArrival);
            Assert.IsTrue(TransporterBeamFx.ConsumePendingArrival());
            Assert.IsFalse(TransporterBeamFx.ConsumePendingArrival());
        }

        [Test]
        public void Play_NullTarget_InvokesCallback_AndReturnsNull()
        {
            int calls = 0;
            Assert.IsNull(TransporterBeamFx.Play(null, TransporterBeamMode.Dematerialize, onComplete: () => calls++));
            Assert.AreEqual(1, calls);
            int lead = 0;
            TransporterBeamFx.PlayGroup(new List<Transform>(), TransporterBeamMode.Dematerialize, 2f, () => lead++);
            Assert.AreEqual(1, lead, "Grupo vazio não pode travar quem espera o fim do feixe.");
        }

        [Test]
        public void Play_OnCharacter_BuildsEnergyFx_WithoutCylinder_AndRestoresOriginalMaterials()
        {
            var hero = new GameObject("Hero"); _spawned.Add(hero);
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule); _spawned.Add(body);
            body.transform.SetParent(hero.transform, false);
            body.transform.localPosition = Vector3.up;
            var r = body.GetComponent<Renderer>();
            var original = r.sharedMaterials;

            var fx = TransporterBeamFx.Play(hero.transform, TransporterBeamMode.Materialize, playSound: false);
            Assert.IsNotNull(fx);
            Assert.IsTrue(TransporterBeamFx.IsPlayingOn(hero.transform));
            Assert.AreEqual(1, fx.AffectedRendererCount);
            Assert.Greater(fx.SurfacePointCount, 63, "Partículas nascem da superfície/silhueta do personagem.");
            Assert.IsNotNull(fx.GetComponentInChildren<ParticleSystem>());
            Assert.IsNotNull(fx.GetComponentInChildren<Light>());
            foreach (var mf in fx.GetComponentsInChildren<MeshFilter>(true))
                Assert.IsFalse(mf.sharedMesh != null && mf.sharedMesh.name.Contains("Cylinder"), "Nada de cilindro/tubo reto.");
            Assert.IsTrue(r.HasPropertyBlock() || !r.enabled, "Chegada começa dissolvida (corpo não pisca inteiro).");

            fx.StopAndRestore();
            CollectionAssert.AreEqual(original, r.sharedMaterials, "Materiais originais restaurados.");
            Assert.IsFalse(r.HasPropertyBlock(), "MaterialPropertyBlock limpo ao final.");
            Assert.IsTrue(r.enabled);
            Assert.IsFalse(TransporterBeamFx.IsPlayingOn(hero.transform));
        }

        [Test]
        public void Play_Twice_OnSameTarget_ReplacesPrevious_AndKeepsMaterialsIntact()
        {
            var hero = GameObject.CreatePrimitive(PrimitiveType.Cube); _spawned.Add(hero);
            var r = hero.GetComponent<Renderer>();
            var original = r.sharedMaterials;
            var a = TransporterBeamFx.Play(hero.transform, TransporterBeamMode.Dematerialize, playSound: false);
            var b = TransporterBeamFx.Play(hero.transform, TransporterBeamMode.Materialize, playSound: false);
            Assert.IsTrue(a == null, "O efeito anterior é encerrado e destruído.");
            Assert.IsNotNull(b);
            b.StopAndRestore();
            CollectionAssert.AreEqual(original, r.sharedMaterials);
            Assert.IsTrue(r.enabled);
        }

        [Test]
        public void BeamTargets_HeroFirst_ThenPartner_NoDuplicates()
        {
            var hero = new GameObject("Hero"); _spawned.Add(hero);
            var partner = new GameObject("Partner"); _spawned.Add(partner);
            var into = new List<Transform>();
            KharDunHudMinimap.CollectBeamTargets(new Src { Hero = hero.transform, Partner = partner.transform }, into);
            Assert.AreEqual(2, into.Count);
            Assert.AreSame(hero.transform, into[0], "Herói é o líder do feixe (dono do som e do callback).");
            KharDunHudMinimap.CollectBeamTargets(new Src { Hero = hero.transform, Partner = hero.transform }, into);
            Assert.AreEqual(1, into.Count);
            KharDunHudMinimap.CollectBeamTargets(null, into);
            Assert.AreEqual(0, into.Count);
        }

        [Test]
        public void BeamTargets_IncludesExtraPartyCompanions_LikeKael_WithoutDuplicates()
        {
            var hero = new GameObject("Vespera"); _spawned.Add(hero);
            var partner = new GameObject("Valerius"); _spawned.Add(partner);
            var kael = new GameObject("Kael"); _spawned.Add(kael);
            var into = new List<Transform>();

            var src = new SrcWithExtra
            {
                Hero = hero.transform,
                Partner = partner.transform,
                ExtraAllies = { kael.transform, partner.transform }
            };

            KharDunHudMinimap.CollectBeamTargets(src, into);
            Assert.AreEqual(3, into.Count, "Herói, Parceiro e Kael (acompanhante extra) devem teletransportar juntos sem duplicatas.");
            Assert.AreSame(hero.transform, into[0]);
            Assert.AreSame(partner.transform, into[1]);
            Assert.AreSame(kael.transform, into[2]);
        }

        [Test]
        public void Play_OnCharacter_HidesAndRestoresAuxVfxParticleAndLight()
        {
            var kael = new GameObject("KaelWithEyeFlame"); _spawned.Add(kael);
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule); _spawned.Add(body);
            body.transform.SetParent(kael.transform, false);

            var eyeVfx = new GameObject("CelestialEyeFlameVfxRoot"); _spawned.Add(eyeVfx);
            eyeVfx.transform.SetParent(kael.transform, false);
            var ps = eyeVfx.AddComponent<ParticleSystem>();
            var psr = eyeVfx.GetComponent<ParticleSystemRenderer>();
            var light = eyeVfx.AddComponent<Light>();
            psr.enabled = true;
            light.enabled = true;

            // Materialize começa dissolvido (Dissolve == 1): luz ocular e partículas auxiliares começam ocultas.
            var fx = TransporterBeamFx.Play(kael.transform, TransporterBeamMode.Materialize, playSound: false);
            Assert.IsNotNull(fx);
            Assert.IsFalse(psr.enabled, "Partículas auxiliares (fogo ocular) precisam ocultar enquanto o corpo está dissolvido.");
            Assert.IsFalse(light.enabled, "Luz ocular auxiliar precisa ocultar enquanto o corpo está dissolvido.");

            fx.StopAndRestore();
            Assert.IsTrue(psr.enabled, "Partículas auxiliares devem restaurar ao finalizar o teletransporte.");
            Assert.IsTrue(light.enabled, "Luz ocular auxiliar deve restaurar ao finalizar o teletransporte.");
        }

        private class Src : IKharDunMinimapSource
        {
            public PlanetDiscover.Core.Navigation.WalkGridNavGraph Nav { get; set; }
            public string ZoneTitle { get; set; } = "Teste";
            public bool IsCave { get; set; }
            public Transform Hero { get; set; }
            public Transform Partner { get; set; }
            public float CameraYawDegrees { get; set; }
            public void CollectMarkers(List<KharDunHudMinimap.Marker> into) { }
        }

        private sealed class SrcWithExtra : Src, IKharDunExtraBeamTargetsSource
        {
            public readonly List<Transform> ExtraAllies = new List<Transform>();
            public void CollectExtraBeamTargets(List<Transform> into)
            {
                for (int i = 0; i < ExtraAllies.Count; i++)
                {
                    var t = ExtraAllies[i];
                    if (t != null && !into.Contains(t)) into.Add(t);
                }
            }
        }
    }
}
