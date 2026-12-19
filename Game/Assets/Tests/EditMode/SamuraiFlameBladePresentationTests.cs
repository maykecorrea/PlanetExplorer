using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class SamuraiFlameBladePresentationTests
    {
        [Test]
        public void VolumetricBladeFlameController_IgnitesPreCastSweepsUpBladeAndExtinguishesCleanly()
        {
            var weaponGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            weaponGo.transform.localScale = new Vector3(0.12f, 1.25f, 0.08f);
            try
            {
                var ctrl = weaponGo.AddComponent<VolumetricBladeFlameController>();
                ctrl.ConfigureForWeapon(weaponGo.transform, "Models/Weapons/w1m_t3_katana_prisma");
                Assert.IsTrue(ctrl.IsConfigured);
                Assert.IsFalse(ctrl.IsIgnited);

                var palAshura = SamuraiFlameBladeRules.ResolveForSkill("ron_ashura");
                ctrl.Ignite(palAshura, durationSeconds: 1.20f, isPreCastCharge: true);
                Assert.IsTrue(ctrl.IsIgnited);
                Assert.IsTrue(ctrl.IsPreCastCharging);
                Assert.AreEqual("ron_ashura", ctrl.ActivePaletteId);

                ctrl.StepSimulation(0.20f);
                Assert.GreaterOrEqual(ctrl.IgnitionSweep01, 0.99f, "Onda de fogo deve percorrer da guarda até a ponta da espada.");
                Assert.Greater(ctrl.Intensity01, 0.5f);

                // Troca para outra magia -> cor da chama na lâmina muda imediatamente!
                var palKiku = SamuraiFlameBladeRules.ResolveForSkill("ron_kiku");
                ctrl.Ignite(palKiku, durationSeconds: 0.90f, isPreCastCharge: false);
                Assert.AreEqual("ron_kiku", ctrl.ActivePaletteId);
                Assert.Greater(ctrl.ActiveOuterColor.r, 0.90f);
                Assert.Less(ctrl.ActiveOuterColor.b, 0.15f);

                ctrl.ExtinguishSmooth(0.15f);
                ctrl.StepSimulation(0.20f);
                Assert.IsFalse(ctrl.IsIgnited);
                Assert.IsFalse(ctrl.IsVisuallyActive);
            }
            finally
            {
                Object.DestroyImmediate(weaponGo);
            }
        }

        [Test]
        public void WeaponSwingTrailController_VolumetricFlameMode_Builds3LayerExpandedMeshAndPreservesNormalMode()
        {
            var swordGo = new GameObject("TestSamuraiKatana");
            try
            {
                var trail = swordGo.AddComponent<WeaponSwingTrailController>();
                trail.ConfigureForLimb(swordGo.transform, 1.0f);

                var pal = SamuraiFlameBladeRules.ResolveForSkill("ron_muramasa");
                trail.BeginVolumetricFlameSwing(pal, durationSeconds: 0.45f);
                Assert.IsTrue(trail.IsVolumetricFlameMode);
                Assert.IsTrue(trail.IsEmitting);
                Assert.AreEqual(pal.FlameReachMultiplier, trail.FlameReachMultiplier, 0.001f);

                // Simula um arco de corte girando a espada
                for (int i = 1; i <= 5; i++)
                {
                    swordGo.transform.rotation = Quaternion.Euler(0f, i * 24f, 0f);
                    trail.StepSimulation(0.025f);
                }

                // Modo chama volumétrica gera 3 faixas sobrepostas = 6 vértices por amostra (vs 2 no modo normal)
                int flameVerts = trail.GeneratedVertexCount;
                int flameSamples = trail.ActiveSampleCount;
                Assert.GreaterOrEqual(flameSamples, 3);
                Assert.AreEqual(flameSamples * 6, flameVerts,
                    "Onda flamejante volumétrica deve gerar 3 camadas sobrepostas (cortina + estrias + fio incandescente).");

                // Voltar para BeginSwing normal restaura exatamente o modo padrão (2 vértices por amostra)!
                trail.BeginSwing(0.35f);
                Assert.IsFalse(trail.IsVolumetricFlameMode);
                swordGo.transform.rotation = Quaternion.Euler(0f, 150f, 0f);
                trail.StepSimulation(0.03f);
                Assert.AreEqual(trail.ActiveSampleCount * 2, trail.GeneratedVertexCount);
            }
            finally
            {
                Object.DestroyImmediate(swordGo);
            }
        }

        [Test]
        public void VolumetricFlameVfxLibrary_SpawnsAllReusableShapesCleanly()
        {
            var runners = new[]
            {
                VolumetricFlameVfxLibrary.SpawnFlameArcWave(Vector3.zero, Vector3.forward, 2.5f, 170f, VolumetricFlamePresets.CrimsonRuby, 0.40f),
                VolumetricFlameVfxLibrary.SpawnFlameOrbitalRing(Vector3.zero, 2.8f, VolumetricFlamePresets.EmeraldJade, 0.50f),
                VolumetricFlameVfxLibrary.SpawnFlameAuraFlare(Vector3.zero, 2.2f, VolumetricFlamePresets.ImperialSapphire, 0.45f),
                VolumetricFlameVfxLibrary.SpawnFlameTrailWake(Vector3.zero, Vector3.forward * 4f, VolumetricFlamePresets.PhantomAmethyst, 0.42f)
            };

            try
            {
                foreach (var r in runners)
                {
                    Assert.IsNotNull(r);
                    Assert.Greater(r.VertexCount, 100, $"Malha 3 camadas esperada para forma {r.Shape}");
                    r.StepSimulation(0.15f);
                    Assert.IsFalse(r.IsFinished);
                }
            }
            finally
            {
                foreach (var r in runners)
                    if (r != null) Object.DestroyImmediate(r.gameObject);
            }
        }
    }
}
