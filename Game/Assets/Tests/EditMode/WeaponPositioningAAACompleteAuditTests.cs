using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Auditoria exaustiva pura-Core (zero UnityEngine) de posicionamento AAA de armas e escudos:
    /// cobre TODAS as 84 armas x TODOS os 48 rigs (4.032 combinações), empunhadura 3D, folga rente sem
    /// penetração nem flutuação, alinhamento de lâmina curva no quadril, espadões com punho para cima nas costas,
    /// armas ThinAxis=X achatadas, arma de fogo invertida (wpn_leg_engenheiro), offsets vivos de armadura e os 15 escudos.
    /// </summary>
    public class WeaponPositioningAAACompleteAuditTests
    {
        [Test]
        public void Catalog_HasExact48Rigs_84Weapons_15Shields_AndValidAliases()
        {
            Assert.AreEqual(48, WeaponMountMetricsCatalog.RigCount, "Catálogo deve conter exatamente 48 rigs.");
            Assert.AreEqual(84, WeaponMountMetricsCatalog.WeaponCount, "Catálogo deve conter exatamente 84 armas e escudos.");

            int shieldCount = WeaponMountMetricsCatalog.AllWeapons.Count(w => w.IsShield);
            Assert.AreEqual(15, shieldCount, "Catálogo deve conter exatamente 15 escudos.");

            Assert.IsTrue(WeaponMountMetricsCatalog.TryGetWeaponMetrics("Models/Weapons/boss_escudo_fornalha_kargos", out var kargos));
            Assert.IsTrue(kargos.IsShield);
            Assert.IsTrue(WeaponMountMetricsCatalog.TryGetWeaponMetrics("Models/Weapons/esc_2m_t5_monolito_runico", out var monolith));
            Assert.IsTrue(monolith.IsShield);

            // Aliases comuns (protagonistas, avatares curtos, heróis lendários)
            string[] aliases = { "kael", "aelira", "m01", "f01", "party_valerius", "grao_arquiteto_lamina", "party_cibermonge", "aurelia" };
            foreach (var alias in aliases)
            {
                Assert.IsTrue(WeaponMountMetricsCatalog.TryGetRigMetrics(alias, out var rig), $"Alias ausente: {alias}");
                Assert.IsNotNull(rig);
            }
        }

        [Test]
        public void All84Weapons_3DGripCenters_AreFiniteAndInsideWeaponBounds()
        {
            const float eps = 0.002f;
            foreach (var w in WeaponMountMetricsCatalog.AllWeapons)
            {
                Assert.IsTrue(w.GripLocal.IsFinite, $"{w.Key}: GripLocal inválido/NaN");
                Assert.Greater(w.HalfThickness, 0f, $"{w.Key}: HalfThickness deve ser > 0");
                Assert.GreaterOrEqual(w.GripX, w.MinX - eps, $"{w.Key}: GripX fora de bounds ({w.GripX} < {w.MinX})");
                Assert.LessOrEqual(w.GripX, w.MaxX + eps, $"{w.Key}: GripX fora de bounds ({w.GripX} > {w.MaxX})");
                Assert.GreaterOrEqual(w.GripY, w.MinY - eps, $"{w.Key}: GripY fora de bounds ({w.GripY} < {w.MinY})");
                Assert.LessOrEqual(w.GripY, w.MaxY + eps, $"{w.Key}: GripY fora de bounds ({w.GripY} > {w.MaxY})");
                Assert.GreaterOrEqual(w.GripZ, w.MinZ - eps, $"{w.Key}: GripZ fora de bounds ({w.GripZ} < {w.MinZ})");
                Assert.LessOrEqual(w.GripZ, w.MaxZ + eps, $"{w.Key}: GripZ fora de bounds ({w.GripZ} > {w.MaxZ})");
            }
        }

        [Test]
        public void All84x48_HolsterTransforms_HaveZeroNaN_FlushClearance_AndNoBodyPenetration()
        {
            int checkedPairs = 0;
            foreach (var rig in WeaponMountMetricsCatalog.AllRigs)
            {
                foreach (var w in WeaponMountMetricsCatalog.AllWeapons)
                {
                    checkedPairs++;
                    if (!w.CanHolster)
                        continue;

                    foreach (bool isLeftHand in new[] { false, true })
                    {
                        MountPoseMeters pose = w.IsBackArchetype
                            ? WeaponMountMetricsCatalog.ComputeBackHolsterTransform(rig, w, isLeftHand)
                            : WeaponMountMetricsCatalog.ComputeHipHolsterTransform(rig, w, isLeftHand);

                        Assert.IsTrue(pose.LocalPositionMeters.IsFinite, $"{rig.RigId} x {w.Key} (L={isLeftHand}): posição NaN/Inf");
                        Assert.IsTrue(pose.LocalRotation.IsFinite, $"{rig.RigId} x {w.Key} (L={isLeftHand}): rotação NaN/Inf");
                        Assert.Greater(pose.WorldScale, 0.4f, $"{rig.RigId} x {w.Key}: escala baixa demais");
                        Assert.Less(pose.WorldScale, 1.3f, $"{rig.RigId} x {w.Key}: escala alta demais");

                        float clearance = WeaponMountMetricsCatalog.ComputeSurfaceClearanceMeters(rig, w, pose, isLeftHand);
                        Assert.GreaterOrEqual(clearance, 0.006f,
                            $"{rig.RigId} x {w.Key} ({w.Archetype}, L={isLeftHand}): penetração no corpo (clearance={clearance:0.0000}m)");
                        Assert.LessOrEqual(clearance, 0.025f,
                            $"{rig.RigId} x {w.Key} ({w.Archetype}, L={isLeftHand}): arma flutuando > 2.5cm (clearance={clearance:0.0000}m)");
                    }
                }
            }
            Assert.AreEqual(48 * 84, checkedPairs);
        }

        [Test]
        public void AllHipBlades_FlatFaceAlignedToHipOutwardAxis_SweepingBackwardDown()
        {
            var rigM01 = ResolveRig("avatar_m01");
            var rigF01 = ResolveRig("avatar_f01");
            var testRigs = new[] { rigM01, rigF01, ResolveRig("hero_male"), ResolveRig("vanguarda") };

            foreach (var rig in testRigs)
            {
                foreach (var w in WeaponMountMetricsCatalog.AllWeapons.Where(x => x.CanHolster && !x.IsBackArchetype))
                {
                    var rightPose = WeaponMountMetricsCatalog.ComputeHipHolsterTransform(rig, w, isLeftHand: false);
                    var leftPose = WeaponMountMetricsCatalog.ComputeHipHolsterTransform(rig, w, isLeftHand: true);

                    // Dual-wield/offhand sempre espelha em lados opostos do quadril
                    var rightGrip = rightPose.LocalPositionMeters + rightPose.LocalRotation.Rotate(w.GripLocal * rightPose.WorldScale);
                    var leftGrip = leftPose.LocalPositionMeters + leftPose.LocalRotation.Rotate(w.GripLocal * leftPose.WorldScale);
                    Assert.Less(rightGrip.X, 0f, $"{rig.RigId} x {w.Key}: arma direita vai no quadril esquerdo (-X)");
                    Assert.Greater(leftGrip.X, 0f, $"{rig.RigId} x {w.Key}: arma esquerda vai no quadril direito (+X)");

                    // Face chata (ThinAxis) paralela à normal lateral do quadril (±X) — zero "garra de caranguejo"!
                    var thinLocal = w.ThinAxis == 'X' ? new MountVec3(1f, 0f, 0f) : new MountVec3(0f, 0f, 1f);
                    var thinWorld = rightPose.LocalRotation.Rotate(thinLocal);
                    Assert.GreaterOrEqual(Math.Abs(thinWorld.X), 0.99f,
                        $"{rig.RigId} x {w.Key}: face chata desalinhada do quadril (thinWorld={thinWorld})");

                    // Varredura para trás e para baixo
                    var bladeDir = rightPose.LocalRotation.Rotate(new MountVec3(0f, 1f, 0f));
                    if (w.IsPistol)
                    {
                        Assert.Less(bladeDir.Y, -0.88f, $"{rig.RigId} x {w.Key}: pistola deve pender quase vertical");
                        Assert.Less(bladeDir.Z, -0.20f, $"{rig.RigId} x {w.Key}: cano da pistola aponta para baixo-trás");
                    }
                    else
                    {
                        Assert.Less(bladeDir.Y, -0.70f, $"{rig.RigId} x {w.Key}: espada/lâmina deve descer ~48-55° (dir={bladeDir})");
                        Assert.Less(bladeDir.Z, -0.45f, $"{rig.RigId} x {w.Key}: espada/lâmina deve varrer para trás (dir={bladeDir})");
                    }
                }
            }
        }

        [Test]
        public void AllBackGreatswords_AreHiltUp_OverRightShoulder_PointingDownLeft()
        {
            var greatswords = WeaponMountMetricsCatalog.AllWeapons
                .Where(w => w.Archetype == WeaponHolsterArchetype.BackGreatswordHiltUp)
                .ToList();
            Assert.AreEqual(7, greatswords.Count, "Esperados exatamente 7 espadões BackGreatswordHiltUp.");

            foreach (var rig in WeaponMountMetricsCatalog.AllRigs)
            {
                foreach (var gs in greatswords)
                {
                    var pose = WeaponMountMetricsCatalog.ComputeBackHolsterTransform(rig, gs, isLeftHand: false);
                    var bladeDir = pose.LocalRotation.Rotate(new MountVec3(0f, 1f, 0f));
                    Assert.Less(bladeDir.Y, -0.78f, $"{rig.RigId} x {gs.Key}: espadão deve ter punho para cima e ponta apontando para baixo!");
                    Assert.Less(bladeDir.X, -0.45f, $"{rig.RigId} x {gs.Key}: ponta deve descer em diagonal para o quadril esquerdo (-X)!");
                    Assert.Less(Math.Abs(bladeDir.Z), 0.15f, $"{rig.RigId} x {gs.Key}: espadão deve repousar plano nas costas!");

                    var gripPos = pose.LocalPositionMeters + pose.LocalRotation.Rotate(gs.GripLocal * pose.WorldScale);
                    Assert.GreaterOrEqual(gripPos.Y, 0.15f, $"{rig.RigId} x {gs.Key}: punho deve ficar sobre o ombro direito!");
                    Assert.Greater(gripPos.X, 0.05f, $"{rig.RigId} x {gs.Key}: punho deve ficar do lado direito (+X) para saque!");
                }
            }
        }

        [Test]
        public void AllThinAxisXBackWeapons_LieFlatAgainstBack()
        {
            var thinXBack = WeaponMountMetricsCatalog.AllWeapons
                .Where(w => w.IsBackArchetype && !w.IsShield && w.ThinAxis == 'X')
                .ToList();
            Assert.IsNotEmpty(thinXBack);

            foreach (var rig in new[] { ResolveRig("avatar_m01"), ResolveRig("avatar_f01"), ResolveRig("hero_male") })
            {
                foreach (var w in thinXBack)
                {
                    var pose = WeaponMountMetricsCatalog.ComputeBackHolsterTransform(rig, w, isLeftHand: false);
                    var thinWorld = pose.LocalRotation.Rotate(new MountVec3(1f, 0f, 0f));
                    Assert.GreaterOrEqual(Math.Abs(thinWorld.Z), 0.98f,
                        $"{rig.RigId} x {w.Key}: arma ThinAxis=X precisa deitar chata nas costas (thinWorld={thinWorld})");
                }
            }
        }

        [Test]
        public void InvertedFirearm_WpnLegEngenheiro_IsExplicitlyFlagged_AllOther10AreStandard()
        {
            var firearms = WeaponMountMetricsCatalog.AllWeapons.Where(w => w.IsFirearm).ToList();
            Assert.AreEqual(11, firearms.Count);
            foreach (var f in firearms)
            {
                bool expectedInverted = string.Equals(f.Key, "wpn_leg_engenheiro", StringComparison.OrdinalIgnoreCase);
                Assert.AreEqual(expectedInverted, f.IsInvertedFirearmX, $"Flag IsInvertedFirearmX incorreta em {f.Key}");
            }
        }

        [Test]
        public void LiveArmorThicknessOffsets_ShiftHolsterOutwardWithoutPenetration()
        {
            var solon = ResolveRig("avatar_m01");
            Assert.IsTrue(WeaponMountMetricsCatalog.TryGetWeaponMetrics("wpn_ultra_meialua_runica", out var crescent));
            Assert.IsTrue(WeaponMountMetricsCatalog.TryGetWeaponMetrics("void_greatsword", out var gs));

            var hipBare = WeaponMountMetricsCatalog.ComputeHipHolsterTransform(solon, crescent, isLeftHand: false, hipArmorExtraMeters: 0f);
            var hipArmored = WeaponMountMetricsCatalog.ComputeHipHolsterTransform(solon, crescent, isLeftHand: false, hipArmorExtraMeters: 0.028f);
            Assert.AreEqual(0.028f, Math.Abs(hipArmored.LocalPositionMeters.X) - Math.Abs(hipBare.LocalPositionMeters.X), 0.0005f);

            var backBare = WeaponMountMetricsCatalog.ComputeBackHolsterTransform(solon, gs, isLeftHand: false, chestBackArmorExtraMeters: 0f);
            var backArmored = WeaponMountMetricsCatalog.ComputeBackHolsterTransform(solon, gs, isLeftHand: false, chestBackArmorExtraMeters: 0.036f);
            Assert.AreEqual(0.036f, Math.Abs(backArmored.LocalPositionMeters.Z) - Math.Abs(backBare.LocalPositionMeters.Z), 0.0005f);
        }

        [Test]
        public void HandGripOffsets_AreFinite_AndUseMeasuredRigPalmCenter()
        {
            var bladeRotR = MountQuat.FromEulerDegrees(0f, 0f, 78f);
            var bladeRotL = MountQuat.FromEulerDegrees(0f, 0f, -78f);
            foreach (var rig in WeaponMountMetricsCatalog.AllRigs)
            {
                Assert.GreaterOrEqual(rig.RightPalmY, 0.032f, $"{rig.RigId}: RightPalmY baixo demais");
                Assert.LessOrEqual(rig.RightPalmY, 0.068f, $"{rig.RigId}: RightPalmY alto demais");
                Assert.GreaterOrEqual(rig.RightPalmInnerZ, 0.018f, $"{rig.RigId}: RightPalmInnerZ baixo demais");
                Assert.LessOrEqual(rig.RightPalmInnerZ, 0.034f, $"{rig.RigId}: RightPalmInnerZ alto demais (bind-pose outlier?)");

                foreach (var w in WeaponMountMetricsCatalog.AllWeapons)
                {
                    float sc = WeaponMountMetricsCatalog.ResolveDrawnWeaponScale(w, rig.IsFemale);
                    var offR = WeaponMountMetricsCatalog.ComputeHandGripOffset(rig, w, false, bladeRotR, sc);
                    var offL = WeaponMountMetricsCatalog.ComputeHandGripOffset(rig, w, true, bladeRotL, sc);
                    Assert.IsTrue(offR.IsFinite, $"{rig.RigId} x {w.Key}: offset R NaN");
                    Assert.IsTrue(offL.IsFinite, $"{rig.RigId} x {w.Key}: offset L NaN");
                }
            }
        }

        [Test]
        public void All15Shields_HaveMeasuredBackWallDepth_AndCorrectFrontSign()
        {
            var shields = WeaponMountMetricsCatalog.AllWeapons.Where(w => w.IsShield).ToList();
            Assert.AreEqual(15, shields.Count);
            foreach (var s in shields)
            {
                Assert.Greater(s.ShieldBackWallDepthMeters, 0.008f, $"{s.Key}: backWallDepth inválido");
                Assert.Greater(s.ShieldScaleMale, 0.5f, $"{s.Key}: scale M inválido");
                Assert.Greater(s.ShieldScaleFemale, 0.45f, $"{s.Key}: scale F inválido");
                Assert.IsTrue(s.ShieldFrontFaceSignZ == -1 || s.ShieldFrontFaceSignZ == 1, $"{s.Key}: frontFaceSignZ inválido");
            }

            Assert.IsTrue(WeaponMountMetricsCatalog.TryGetWeaponMetrics("boss_escudo_fornalha_kargos", out var kargos));
            Assert.AreEqual(-1, kargos.ShieldFrontFaceSignZ);
            Assert.AreEqual(0.052f, kargos.ShieldBackWallDepthMeters, 0.002f);

            Assert.IsTrue(WeaponMountMetricsCatalog.TryGetWeaponMetrics("eq_t4_escudo_lendario", out var kite));
            Assert.AreEqual(1, kite.ShieldFrontFaceSignZ);

            Assert.IsTrue(WeaponMountMetricsCatalog.TryGetWeaponMetrics("esc_2m_t5_monolito_runico", out var mono));
            Assert.AreEqual(-1, mono.ShieldFrontFaceSignZ);
            Assert.AreEqual(0.128f, mono.ShieldBackWallDepthMeters, 0.002f);
        }

        [Test]
        public void Round1QaFixes_ClearThigh_MirrorPistols_LowerCrescent_AndLowerGravityHammer()
        {
            var f01 = ResolveRig("avatar_f01");
            var m01 = ResolveRig("avatar_m01");

            // 1. Thigh-aware hip clearance: avatar_f01 x wpn_ultra_leques_eclipse clears outer thigh/glute (>= 10mm)
            Assert.IsTrue(WeaponMountMetricsCatalog.TryGetWeaponMetrics("wpn_ultra_leques_eclipse", out var fan));
            var fanPose = WeaponMountMetricsCatalog.ComputeHipHolsterTransform(f01, fan, isLeftHand: false);
            var fanGrip = fanPose.LocalPositionMeters + fanPose.LocalRotation.Rotate(fan.GripLocal * fanPose.WorldScale);
            float fanClearThigh = Math.Abs(fanGrip.X) - fan.HalfThickness * fanPose.WorldScale - f01.ThighHalfX;
            Assert.GreaterOrEqual(fanClearThigh, 0.009f, $"Fan clips avatar_f01 thigh (clear={fanClearThigh:0.0000}m)");

            // 2. Left-hand mirrored pistols have exact 10mm clearance (0mm shift bug!)
            foreach (var p in WeaponMountMetricsCatalog.AllWeapons.Where(w => w.IsPistol))
            {
                var lp = WeaponMountMetricsCatalog.ComputeHipHolsterTransform(m01, p, isLeftHand: true, mirrorScaleX: true);
                float c = WeaponMountMetricsCatalog.ComputeSurfaceClearanceMeters(m01, p, lp, isLeftHand: true, mirrorScaleX: true);
                Assert.AreEqual(0.010f, c, 0.001f, $"Left mirrored pistol {p.Key} shifted (clearance={c:0.0000}m)");
            }

            // 3. wpn_ultra_meialua_runica drapes below armpit/shoulder on both m01 and f01
            Assert.IsTrue(WeaponMountMetricsCatalog.TryGetWeaponMetrics("wpn_ultra_meialua_runica", out var crescent));
            foreach (var (rig, maxAllowedY) in new[] { (m01, 1.29f), (f01, 1.20f) })
            {
                var cp = WeaponMountMetricsCatalog.ComputeHipHolsterTransform(rig, crescent, isLeftHand: false);
                float maxWorldY = float.MinValue;
                foreach (float sx in new[] { crescent.MinX, crescent.MaxX })
                foreach (float sy in new[] { crescent.MinY, crescent.MaxY })
                {
                    var corner = cp.LocalPositionMeters + cp.LocalRotation.Rotate(new MountVec3(sx, sy, 0f) * cp.WorldScale);
                    maxWorldY = Math.Max(maxWorldY, rig.HipsWorldY + corner.Y);
                }
                Assert.LessOrEqual(maxWorldY, maxAllowedY, $"{rig.RigId}: crescent too high ({maxWorldY:0.000}m > {maxAllowedY:0.000}m)");
            }

            // 4. w2m_t2_marreta_gravidade anchor lowered for nape clearance
            Assert.IsTrue(WeaponMountMetricsCatalog.TryGetWeaponMetrics("w2m_t2_marreta_gravidade", out var hammer));
            var hp = WeaponMountMetricsCatalog.ComputeBackHolsterTransform(m01, hammer, isLeftHand: false);
            var hCenter = hp.LocalPositionMeters + hp.LocalRotation.Rotate(hammer.CenterLocal * hp.WorldScale);
            Assert.LessOrEqual(hCenter.Y, -0.09f, $"Gravity hammer centerY too high ({hCenter.Y:0.000}m)");

            // 5. Real blade-tip floor clearance across ALL 48 rigs x ALL hip weapons (prevents regressions like wpn_leg_hibrida under floor)
            foreach (var rig in WeaponMountMetricsCatalog.AllRigs)
            {
                foreach (var w in WeaponMountMetricsCatalog.AllWeapons.Where(x => x.CanHolster && !x.IsBackArchetype))
                {
                    var wp = WeaponMountMetricsCatalog.ComputeHipHolsterTransform(rig, w, isLeftHand: false);
                    var tipLocal = new MountVec3(w.GripX + w.TipOffsetFromGripX, w.MaxY, w.GripZ) * wp.WorldScale;
                    var tipPos = wp.LocalPositionMeters + wp.LocalRotation.Rotate(tipLocal);
                    float tipWorldY = rig.HipsWorldY + tipPos.Y;
                    Assert.GreaterOrEqual(tipWorldY, 0.13f,
                        $"{rig.RigId} x {w.Key}: blade tip too close to floor ({tipWorldY:0.000}m)");
                }
            }
        }

        private static RigHolsterMetrics ResolveRig(string rigId)
        {
            Assert.IsTrue(WeaponMountMetricsCatalog.TryGetRigMetrics(rigId, out var rig), $"Rig ausente: {rigId}");
            return rig;
        }
    }
}
