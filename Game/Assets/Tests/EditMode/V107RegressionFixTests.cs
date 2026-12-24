using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Party;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Regressões do build v107: arma de fogo de cabeça para baixo na mão, idle travado, troca de corpo da party, barras.</summary>
    public class V107RegressionFixTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void Firearm_Top_Points_To_Thumb_And_Barrel_Along_Fingers(bool leftHand)
        {
            Vector3 top = WeaponHandOrientationRules.FirearmTopInHand(leftHand);
            Assert.Greater(Vector3.Dot(top, WeaponHandOrientationRules.ThumbSide(leftHand)), 0.99f, "ferrolho do lado do polegar (coronha para o mindinho)");
            Vector3 barrel = WeaponHandOrientationRules.ResolveHandRotation(true, leftHand) * Vector3.up;
            Assert.Greater(Vector3.Dot(barrel, Vector3.up), 0.99f, "cano continua ao longo dos dedos");
        }

        [Test]
        public void Blades_Keep_The_Thumb_Roll()
        {
            Assert.AreEqual(78f, WeaponHandOrientationRules.ResolveHandRotation(false, false).eulerAngles.z, 0.01f);
            Assert.AreEqual(360f - 78f, WeaponHandOrientationRules.ResolveHandRotation(false, true).eulerAngles.z, 0.01f);
        }

        [Test]
        public void Relaxed_Gun_Idle_Is_Not_Replayed_Every_Frame()
        {
            Assert.IsTrue(GunAnimationRules.RelaxedIdleNeedsReplay(alreadyApplied: false, idleSlotHasClip: false));
            Assert.IsFalse(GunAnimationRules.RelaxedIdleNeedsReplay(alreadyApplied: true, idleSlotHasClip: true));
            Assert.IsTrue(GunAnimationRules.RelaxedIdleNeedsReplay(alreadyApplied: true, idleSlotHasClip: false));
        }

        [Test]
        public void Party_Swap_Takes_The_Body_That_Belongs_To_The_New_Leader()
        {
            Assert.AreEqual(PartyBodySwapRules.BodyToControl.PartnerBody, PartyBodySwapRules.ChooseBodyForNewLeader(false, false, false));
            Assert.AreEqual(PartyBodySwapRules.BodyToControl.PartnerBody, PartyBodySwapRules.ChooseBodyForNewLeader(true, true, false));
            Assert.AreEqual(PartyBodySwapRules.BodyToControl.ExtraBody, PartyBodySwapRules.ChooseBodyForNewLeader(true, false, true));
        }

        [Test]
        public void Equipment_Only_Reapplied_On_The_Leaders_Own_Body()
        {
            Assert.IsTrue(PartyBodySwapRules.ShouldReapplyLeaderEquipment(hasBodyMap: false, controlledBodyIsNewLeader: false));
            Assert.IsTrue(PartyBodySwapRules.ShouldReapplyLeaderEquipment(true, true));
            Assert.IsFalse(PartyBodySwapRules.ShouldReapplyLeaderEquipment(true, false));
            Assert.IsTrue(PartyBodySwapRules.ShouldReviveControlledBody(bodyIsDead: true, unitAlive: true));
            Assert.IsFalse(PartyBodySwapRules.ShouldReviveControlledBody(true, false));
            Assert.IsFalse(PartyBodySwapRules.ShouldReviveControlledBody(false, true));
            Assert.IsTrue(PartyBodySwapRules.ShouldSwapSimpleTwoBodyPair(hasBodyMap: false, partnerBodyIsNewLeader: false, controlledBodyIsNewLeader: false));
            Assert.IsTrue(PartyBodySwapRules.ShouldSwapSimpleTwoBodyPair(true, true, false));
            Assert.IsFalse(PartyBodySwapRules.ShouldSwapSimpleTwoBodyPair(true, false, false), "4o/5o membro sem corpo nao troca corpo errado");
            Assert.IsFalse(PartyBodySwapRules.ShouldSwapSimpleTwoBodyPair(true, true, true));
            Assert.IsTrue(PartyBodySwapRules.ShouldSwapHeroAndPartnerEnmity(true, true, true));
            Assert.IsFalse(PartyBodySwapRules.ShouldSwapHeroAndPartnerEnmity(false, true, true));
            Assert.IsFalse(PartyBodySwapRules.ShouldSwapHeroAndPartnerEnmity(true, true, false));
        }

        [Test]
        public void Mob_Bar_Shimmer_Is_Throttled_And_Boss_Bar_Not_Toggled_In_Outro()
        {
            Assert.IsTrue(CombatBarVisualRules.ShimmerShouldRebuild(true, 1f, 2f));
            Assert.IsFalse(CombatBarVisualRules.ShimmerShouldRebuild(false, 1f, 1.04f));
            Assert.IsTrue(CombatBarVisualRules.ShimmerShouldRebuild(false, 1.05f, 1.04f));
            Assert.IsTrue(CombatBarVisualRules.BossBarHoldsActiveForOutro(bossOn: false, wasOn: true, outroT: -1f));
            Assert.IsTrue(CombatBarVisualRules.BossBarHoldsActiveForOutro(false, false, 0.2f));
            Assert.IsFalse(CombatBarVisualRules.BossBarHoldsActiveForOutro(false, false, -1f));
            Assert.IsFalse(CombatBarVisualRules.BossBarHoldsActiveForOutro(true, true, -1f));
        }

        [Test]
        public void Kael_Sword_Override_Skips_Session_Lookup_For_Other_Weapons()
        {
            Assert.IsNull(KaelButterflySwordVisual.ResolveModelOverride("wpn_t4_espada_2m", new CombatUnitState { UnitId = "kael" }));
            Assert.IsNull(KaelButterflySwordVisual.ResolveModelOverride(null, null));
        }
    }
}
