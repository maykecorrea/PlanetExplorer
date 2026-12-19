using System;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes puros de Core para os raios elétricos vermelho-carmesim do ataque básico
    /// exclusivo dos Rifles de 2 mãos (<see cref="CrimsonRifleBeamRules"/> e <see cref="WeaponBasicAttackDynamics"/>).
    /// </summary>
    public class TwoHandedRifleCrimsonBeamTests
    {
        [Test]
        public void AllCatalogTwoHandedRifles_ActivateCrimsonLightningBeam_WithRedGoldPalette()
        {
            int rifleCount = 0;
            foreach (var item in ItemCatalog.All)
            {
                if (item == null || item.EquipSlot != EquipmentSlot.Weapon) continue;
                var kind = BlacksmithEnchantAndDismantleSystem.ResolveWeaponKind(item);
                if (kind != WeaponKind.Rifle) continue;
                bool is2H = item.IsTwoHanded || item.WeaponCategory == WeaponCombatCategory.TwoHandRanged;
                if (!is2H) continue;

                rifleCount++;
                var profile = WeaponBasicAttackDynamics.ResolveForItem(item);
                Assert.AreEqual(WeaponKind.Rifle, profile.WeaponKind, item.Id);
                Assert.IsTrue(profile.IsTwoHanded, $"Rifle 2M {item.Id} deve marcar IsTwoHanded.");
                Assert.IsTrue(profile.UsesCrimsonLightningBeam, $"Rifle 2M {item.Id} deve disparar feixe/raios vermelho-carmesim.");
                Assert.AreEqual(WeaponBasicProjectileKind.PlasmaBolt, profile.ProjectileKind, item.Id);

                // Paleta vermelho-carmesim (Primary) + núcleo branco-dourado (Core) + filamento âmbar-laranja (Secondary)
                Assert.GreaterOrEqual(profile.PrimaryR, 0.95f, item.Id);
                Assert.LessOrEqual(profile.PrimaryG, 0.25f, item.Id);
                Assert.LessOrEqual(profile.PrimaryB, 0.20f, item.Id);
                Assert.GreaterOrEqual(profile.CoreR, 0.95f, item.Id);
                Assert.GreaterOrEqual(profile.CoreG, 0.88f, item.Id);
                Assert.GreaterOrEqual(profile.SecondaryR, 0.95f, item.Id);
                Assert.Greater(profile.SecondaryG, profile.PrimaryG, item.Id);
            }

            Assert.GreaterOrEqual(rifleCount, 6, "Catálogo deve conter todos os rifles de 2 mãos (clássico + Tiers 1–6).");
        }

        [Test]
        public void PistolsBowsAndStaffs_DoNotActivateCrimsonRifleBeam()
        {
            var dualPistols = WeaponBasicAttackDynamics.ResolveForWeaponKind(WeaponKind.DualPistols, WeaponCombatCategory.OneHandRanged, 2, twoHanded: false);
            var bow = WeaponBasicAttackDynamics.ResolveForWeaponKind(WeaponKind.Bow, WeaponCombatCategory.TwoHandRanged, 3, twoHanded: true);
            var staff = WeaponBasicAttackDynamics.ResolveForWeaponKind(WeaponKind.Staff, WeaponCombatCategory.TwoHandRanged, 3, twoHanded: true);
            var oneHandRifle = WeaponBasicAttackDynamics.ResolveForWeaponKind(WeaponKind.Rifle, WeaponCombatCategory.OneHandRanged, 2, twoHanded: false);

            Assert.IsFalse(dualPistols.UsesCrimsonLightningBeam);
            Assert.IsFalse(bow.UsesCrimsonLightningBeam);
            Assert.IsFalse(staff.UsesCrimsonLightningBeam);
            Assert.IsFalse(oneHandRifle.UsesCrimsonLightningBeam);
        }

        [Test]
        public void CrimsonRifleBeamRules_LightningArcsAnchorAtEnds_AndCrackleInFlight()
        {
            Assert.AreEqual(5, CrimsonRifleBeamRules.ResolveArcCount(lowSpec: false));
            Assert.AreEqual(3, CrimsonRifleBeamRules.ResolveArcCount(lowSpec: true));

            for (int arc = 0; arc < CrimsonRifleBeamRules.LightningArcCountNormal; arc++)
            {
                CrimsonRifleBeamRules.EvaluateLightningArcOffset(arc, 0f, 12f, 1.5f, out float r0, out float u0);
                CrimsonRifleBeamRules.EvaluateLightningArcOffset(arc, 1f, 12f, 1.5f, out float r1, out float u1);
                Assert.AreEqual(0f, r0, 0.0001f, $"Arco {arc} deve nascer exato na boca do rifle.");
                Assert.AreEqual(0f, u0, 0.0001f);
                Assert.AreEqual(0f, r1, 0.0001f, $"Arco {arc} deve convergir exato no alvo.");
                Assert.AreEqual(0f, u1, 0.0001f);

                CrimsonRifleBeamRules.EvaluateLightningArcOffset(arc, 0.5f, 12f, 0.4f, out float rmA, out float umA);
                CrimsonRifleBeamRules.EvaluateLightningArcOffset(arc, 0.5f, 12f, 2.9f, out float rmB, out float umB);
                double magA = Math.Sqrt(rmA * rmA + umA * umA);
                double diffPhase = Math.Abs(rmA - rmB) + Math.Abs(umA - umB);
                Assert.Greater(magA, 0.04, $"Arco {arc} precisa abrir raio elétrico visível no meio do feixe.");
                Assert.Greater(diffPhase, 0.05, $"Arco {arc} precisa crepitar dinamicamente com a fase do tempo.");
            }

            CrimsonRifleBeamRules.EvaluateTwinBeamOffset(0f, 1f, out float tr0, out float tu0);
            CrimsonRifleBeamRules.EvaluateTwinBeamOffset(1f, 1f, out float tr1, out float tu1);
            Assert.Greater(Math.Abs(tr0), 0.08f, "Feixe gêmeo deve sair paralelo deslocado junto à boca.");
            Assert.AreEqual(0f, tr1, 0.0001f, "Feixe gêmeo deve convergir no ponto de impacto.");
            Assert.AreEqual(0f, tu1, 0.0001f);
        }
    }
}
