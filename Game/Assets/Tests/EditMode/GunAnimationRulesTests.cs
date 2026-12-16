using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Armas de fogo: família pelo modelo, idle de combate, disparo e locomoção com rifle.</summary>
    public class GunAnimationRulesTests
    {
        [TestCase("Models/Weapons/w1r_t1_pistola_pulso", GunFamily.Pistol)]
        [TestCase("Models/Weapons/w1r_t3_pistolas_quanticas", GunFamily.DualPistol)]
        [TestCase("Models/Weapons/w1r_t3_pistola_coracao_carmesim", GunFamily.Pistol)]
        [TestCase("Models/Weapons/w2r_t3_rifle_pulso_pesado", GunFamily.Rifle)]
        [TestCase("Models/Weapons/wpn_t4_rifle_lendario", GunFamily.Rifle)]
        [TestCase("Models/Weapons/w1m_t1_lamina_titanio", GunFamily.None)]
        [TestCase("Models/Weapons/w2r_t1_arco_composto", GunFamily.Bow)]
        [TestCase(null, GunFamily.None)]
        public void Family_From_Model_Path(string path, GunFamily expected)
        {
            Assert.AreEqual(expected, GunAnimationRules.FamilyForModelPath(path));
        }

        [Test]
        public void Guns_Do_Not_Use_Bow_Draw_Or_Bow_Idle()
        {
            foreach (var f in new[] { GunFamily.Pistol, GunFamily.Rifle })
            {
                Assert.AreNotEqual("Shooting Arrow", GunAnimationRules.FireClip(f));
                Assert.AreNotEqual("Longbow_Locomotion_Pack_standing idle 01", GunAnimationRules.CombatIdleClip(f));
                Assert.IsFalse(string.IsNullOrEmpty(GunAnimationRules.FireClip(f)));
                Assert.IsFalse(string.IsNullOrEmpty(GunAnimationRules.CombatIdleClip(f)));
            }
            Assert.IsNull(GunAnimationRules.FireClip(GunFamily.None));
            Assert.IsNull(GunAnimationRules.CombatIdleClip(GunFamily.None));
        }

        [Test]
        public void Pistol_Combat_Idle_Is_A_Single_Swappable_Slot()
        {
            // Hoje aponta para o idle de mira do rifle; trocar por "Pistol_Idle_Combate" quando o arquivo do Mayke chegar.
            Assert.AreEqual(GunAnimationRules.PistolCombatIdleClip, GunAnimationRules.CombatIdleClip(GunFamily.Pistol));
            Assert.AreEqual("Rifle_Idle_Automatico", GunAnimationRules.CombatIdleClip(GunFamily.Rifle));
        }

        [Test]
        public void Rifle_Combat_Locomotion_Uses_Rifle_Clips()
        {
            Assert.AreEqual("Rifle_Walk", GunAnimationRules.RifleCombatLocomotionClip(HeroMotionState.HeroWalk1));
            Assert.AreEqual("Rifle_Walk", GunAnimationRules.RifleCombatLocomotionClip(HeroMotionState.RunForward));
            Assert.AreEqual("Rifle_Run_Stop", GunAnimationRules.RifleCombatLocomotionClip(HeroMotionState.RunStopTransition));
            Assert.IsNull(GunAnimationRules.RifleCombatLocomotionClip(HeroMotionState.IdleOrStop));
        }

        [Test]
        public void Gun_Fire_Clip_Has_Measured_Recoil_And_Ranged_Tempo()
        {
            Assert.IsTrue(ClipMotionTable.TryGet("Rifle_Fire", out var d));
            Assert.Greater(d.ImpactT * d.LengthSeconds, 0.12f);
            Assert.Greater(d.RecoveryStartT, d.ImpactT);
            Assert.AreEqual(AttackTempoClass.Ranged, AttackTimingRules.TempoFor(WeaponKind.Rifle));
            Assert.AreEqual(AttackTempoClass.Ranged, AttackTimingRules.TempoFor(WeaponKind.DualPistols));
            // ciclo cheio: o disparo preenche o ciclo e o impacto cai dentro dele
            var t = AttackTimingRules.FitClip(d.LengthSeconds, 0f, d.ImpactT, d.RecoveryStartT, 1.47f,
                AttackTimingRules.ImpactSecondsFor(1.47f, 1.47f, AttackTempoClass.Ranged, false));
            Assert.IsTrue(t.Valid);
            Assert.GreaterOrEqual(t.DurationSeconds, 1.47f - 0.001f);
            Assert.Less(t.ImpactSeconds, t.DurationSeconds);
            Assert.GreaterOrEqual(t.PostImpactPlayback, AttackTimingRules.MinPostImpactPlayback - 0.0001f);
        }
    }
}
