using NUnit.Framework;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Auditoria de encaixe (rodada 2): deltoide por item, centro de empunhadura por arma e guarda por estilo.</summary>
    public class EquipmentFitRound2Tests
    {
        [Test]
        public void Shoulders_OnlyForMalePiecesThatReallyCoverTheShoulder()
        {
            Assert.IsTrue(AvatarCoverageRules.ArmorModelCoversShoulders("Models/Equipment/eq_t3_md_arconte", AvatarGenderArchetype.Male));
            Assert.IsTrue(AvatarCoverageRules.ArmorModelCoversShoulders("eq_t4_md_equilibrio", AvatarGenderArchetype.Male));
            Assert.IsFalse(AvatarCoverageRules.ArmorModelCoversShoulders("eq_t2_hv_colosso", AvatarGenderArchetype.Male));
            Assert.IsFalse(AvatarCoverageRules.ArmorModelCoversShoulders("eq_t3_md_arconte", AvatarGenderArchetype.Female));
            var m = BodyCoverageMask.Torso | BodyCoverageMask.Shoulders;
            Assert.AreEqual(BodyCoverageMask.Torso, AvatarCoverageRules.ApplyGenderCoverage(m, AvatarGenderArchetype.Female, "eq_t3_md_arconte"));
            Assert.AreEqual(1f, AvatarCoverageRules.GetShaderCoveredZones(m).W);
            Assert.AreEqual(0f, AvatarCoverageRules.GetShaderCoveredZones(BodyCoverageMask.Torso).W);
        }

        [Test]
        public void GripCenter_CalibratedForMeasuredWeapons_ZeroForUnknown()
        {
            Assert.GreaterOrEqual(WeaponGripCalibration.CalibratedCount, 30);
            Assert.AreEqual(Vector3.zero, WeaponGripCalibration.ResolveGripCenterLocal("Models/Weapons/nao_existe"));
            Assert.AreNotEqual(Vector3.zero, WeaponGripCalibration.ResolveGripCenterLocal("Models/Weapons/wpn_leg_gemeos"));
        }

        [Test]
        public void LongGuns_DetectedByPath()
        {
            Assert.IsTrue(CharacterWeaponAttachmentController.IsLongGunPath("Models/Weapons/wpn_t4_rifle_lendario"));
            Assert.IsFalse(CharacterWeaponAttachmentController.IsLongGunPath("Models/Weapons/wpn_t4_luva_lendaria"));
        }
    }
}
