using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class HumanoidAnatomicalHandAndArmPoseTests
    {
        [Test]
        public void SwingTwist_ReconstructsOriginalRotation_AndIsolatesSignedTwistAngle()
        {
            Vector3 axis = Vector3.up;
            Quaternion expectedSwing = Quaternion.Euler(28f, 0f, -19f);
            Quaternion expectedTwist = Quaternion.AngleAxis(54f, axis);
            Quaternion combined = expectedSwing * expectedTwist;

            AnatomicalArmMath.DecomposeSwingTwist(combined, axis, out Quaternion swing, out Quaternion twist);

            float angleErr = Quaternion.Angle(combined, swing * twist);
            Assert.Less(angleErr, 0.05f, "Swing * Twist deve reconstruir a rotação original.");

            float measuredTwist = AnatomicalArmMath.SignedTwistAngleDegrees(twist, axis);
            Assert.AreEqual(54f, measuredTwist, 0.5f, "Ângulo axial isolado deve bater com a torção aplicada.");
        }

        [Test]
        public void ClampSwingAngle_PreventsBrokenDollWrists_WhileKeepingNaturalAnglesUntouched()
        {
            Quaternion mild = Quaternion.Euler(20f, 0f, 10f);
            Quaternion clampedMild = AnatomicalArmMath.ClampSwingAngle(mild, 42f);
            Assert.Less(Quaternion.Angle(mild, clampedMild), 0.05f, "Ângulos naturais não podem ser alterados.");

            Quaternion broken = Quaternion.Euler(85f, 0f, 0f);
            Quaternion clampedBroken = AnatomicalArmMath.ClampSwingAngle(broken, 42f);
            Assert.AreEqual(42f, Quaternion.Angle(Quaternion.identity, clampedBroken), 0.25f,
                "Punho dobrado excessivamente (>42°) deve ser contido no limite fisiológico.");
        }

        [Test]
        public void FingerCurlAxis_CurlsBothLeftAndRightFingersStrictlyTowardThePalm()
        {
            // Mão Direita estendida em +X, palma para -Y, indicador em +Z, mindinho em -Z (Unity LH)
            Vector3 rFinger = Vector3.right;
            Vector3 rIdxToPinky = Vector3.back;
            Vector3 rPalm = AnatomicalArmMath.ComputePalmarDirection(rFinger, rIdxToPinky, isLeftHand: false);
            Assert.Greater(Vector3.Dot(rPalm, Vector3.down), 0.99f, "Palma direita deve apontar para baixo (-Y).");

            Vector3 rAxis = AnatomicalArmMath.ComputeFingerCurlAxisLocal(rFinger, rPalm);
            Vector3 rCurled = Quaternion.AngleAxis(60f, rAxis) * rFinger;
            Assert.Greater(Vector3.Dot(rCurled, rPalm), 0.80f, "Flexão positiva deve dobrar o dedo direito PARA A PALMA.");

            // Mão Esquerda estendida em -X, palma para -Y, indicador em +Z, mindinho em -Z
            Vector3 lFinger = Vector3.left;
            Vector3 lIdxToPinky = Vector3.back;
            Vector3 lPalm = AnatomicalArmMath.ComputePalmarDirection(lFinger, lIdxToPinky, isLeftHand: true);
            Assert.Greater(Vector3.Dot(lPalm, Vector3.down), 0.99f, "Palma esquerda deve apontar para baixo (-Y).");

            Vector3 lAxis = AnatomicalArmMath.ComputeFingerCurlAxisLocal(lFinger, lPalm);
            Vector3 lCurled = Quaternion.AngleAxis(60f, lAxis) * lFinger;
            Assert.Greater(Vector3.Dot(lCurled, lPalm), 0.80f, "Flexão positiva deve dobrar o dedo esquerdo PARA A PALMA.");
        }

        [Test]
        public void FingerCurlProfiles_EnforceNaturalTendonCascade_AndFirmWeaponPowerGrip()
        {
            var rIndex = AnatomicalArmMath.GetFingerCurlProfile(AnatomicalHandGripMode.RelaxedHuman, 1);
            var rMiddle = AnatomicalArmMath.GetFingerCurlProfile(AnatomicalHandGripMode.RelaxedHuman, 2);
            var rRing = AnatomicalArmMath.GetFingerCurlProfile(AnatomicalHandGripMode.RelaxedHuman, 3);
            var rPinky = AnatomicalArmMath.GetFingerCurlProfile(AnatomicalHandGripMode.RelaxedHuman, 4);

            Assert.Greater(rIndex.ProximalDeg, 10f, "Mão relaxada humana nunca fica espalmada 0°.");
            Assert.Less(rIndex.ProximalDeg, rMiddle.ProximalDeg);
            Assert.Less(rMiddle.ProximalDeg, rRing.ProximalDeg);
            Assert.Less(rRing.ProximalDeg, rPinky.ProximalDeg);

            var gripIndex = AnatomicalArmMath.GetFingerCurlProfile(AnatomicalHandGripMode.WeaponPowerGrip, 1);
            var gripMiddle = AnatomicalArmMath.GetFingerCurlProfile(AnatomicalHandGripMode.WeaponPowerGrip, 2);
            var gripThumb = AnatomicalArmMath.GetFingerCurlProfile(AnatomicalHandGripMode.WeaponPowerGrip, 0);
            Assert.GreaterOrEqual(gripIndex.ProximalDeg, 55f);
            Assert.GreaterOrEqual(gripMiddle.IntermediateDeg, 75f);
            Assert.GreaterOrEqual(gripThumb.ProximalDeg, 30f, "Polegar deve opor-se firmemente ao cabo.");
        }

        [Test]
        public void HeroFemaleAndMale_ResourcesModels_HaveArticulatedFingerBonesInSkinnedMesh()
        {
            foreach (string resPath in new[] { "Models/Characters/Hero_Female_Base", "Models/Characters/Hero_Male_Base" })
            {
                var prefab = Resources.Load<GameObject>(resPath);
                Assert.NotNull(prefab, $"Prefab ausente: {resPath}");
                var smr = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
                Assert.NotNull(smr, $"SkinnedMeshRenderer ausente em {resPath}");

                var boneNames = new HashSet<string>();
                if (smr.bones != null)
                {
                    foreach (var b in smr.bones)
                        if (b != null) boneNames.Add(b.name);
                }

                foreach (string side in new[] { "Left", "Right" })
                foreach (string finger in new[] { "Thumb", "Index", "Middle", "Ring", "Pinky" })
                {
                    string b1 = $"mixamorig:{side}Hand{finger}1";
                    string b2 = $"mixamorig:{side}Hand{finger}2";
                    Assert.IsTrue(boneNames.Contains(b1), $"{resPath}: osso {b1} precisa estar no SkinnedMeshRenderer para articular os dedos!");
                    Assert.IsTrue(boneNames.Contains(b2), $"{resPath}: osso {b2} precisa estar no SkinnedMeshRenderer para articular os dedos!");
                }
            }
        }
    }
}
