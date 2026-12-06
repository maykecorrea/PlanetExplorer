using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>DS-15 E: skillchain das skills de classe no combate em tempo real (propriedade pelo elemento, janelas de ação).</summary>
    public sealed class ClassSkillChainRulesTests
    {
        [Test]
        public void PhysicalThenFire_ClosesLiquefaction_WithBonusAndActionWindows()
        {
            var st = new ActiveSkillchainState();
            var open = ClassSkillChainRules.ApplyHit(st, ElementType.Physical, false, 100);
            Assert.IsFalse(open.Chain.Formed);
            Assert.AreEqual(100, open.TotalDamage);
            Assert.AreEqual(ClassSkillChainRules.ActionChainWindowSeconds, st.SkillchainWindowRemaining, 1e-4f);
            var close = ClassSkillChainRules.ApplyHit(st, ElementType.Fire, false, 100);
            Assert.IsTrue(close.Chain.Formed);
            Assert.AreEqual(SkillchainProperty.Liquefaction, close.Chain.ResultingSkillchain);
            Assert.Greater(close.TotalDamage, 100);
            Assert.LessOrEqual(st.MagicBurstWindowRemaining, ClassSkillChainRules.ActionBurstWindowSeconds + 1e-4f);
            Assert.IsTrue(st.IsMagicBurstOpen);
        }

        [Test]
        public void MagicBurst_OnlyWithChainElement_AndNotFromBasic()
        {
            var st = new ActiveSkillchainState();
            ClassSkillChainRules.ApplyHit(st, ElementType.Physical, false, 100);
            ClassSkillChainRules.ApplyHit(st, ElementType.Fire, false, 100); // fecha Liquefaction (Fogo)
            var basic = ClassSkillChainRules.ApplyHit(st, ElementType.Fire, true, 100);
            Assert.IsFalse(basic.MagicBurst);
            var st2 = new ActiveSkillchainState();
            ClassSkillChainRules.ApplyHit(st2, ElementType.Physical, false, 100);
            ClassSkillChainRules.ApplyHit(st2, ElementType.Fire, false, 100);
            var mb = ClassSkillChainRules.ApplyHit(st2, ElementType.Fire, false, 100);
            Assert.IsTrue(mb.MagicBurst);
            Assert.GreaterOrEqual(mb.TotalDamage, 130);
        }

        [Test]
        public void Window_ExpiresAfterActionWindow()
        {
            var st = new ActiveSkillchainState();
            ClassSkillChainRules.ApplyHit(st, ElementType.Physical, false, 100);
            st.Tick(ClassSkillChainRules.ActionChainWindowSeconds + 0.01f);
            var late = ClassSkillChainRules.ApplyHit(st, ElementType.Fire, false, 100);
            Assert.IsFalse(late.Chain.Formed);
        }

        [Test]
        public void Basic_OnlyOpens_AndCosmicClosesLevel3()
        {
            Assert.AreEqual(SkillchainProperty.None, ClassSkillChainRules.ForSkill(ElementType.Physical, true).SecondaryProperty);
            var st = new ActiveSkillchainState();
            ClassSkillChainRules.ApplyHit(st, ElementType.Ice, false, 100);   // Induration
            var frag = ClassSkillChainRules.ApplyHit(st, ElementType.Water, false, 100); // Induration + Reverberation
            Assert.IsTrue(frag.Chain.Formed);
            Assert.AreEqual(SkillchainProperty.Fragmentation, frag.Chain.ResultingSkillchain);
            var st3 = new ActiveSkillchainState();
            ClassSkillChainRules.ApplyHit(st3, ElementType.Cosmic, false, 100);   // abre Gravitation
            st3.OpenProperty = SkillchainProperty.Distortion; st3.SkillchainWindowRemaining = 1f; // cadeia Distortion aberta
            var dark = ClassSkillChainRules.ApplyHit(st3, ElementType.Cosmic, false, 100);
            Assert.IsTrue(dark.Chain.Formed);
            Assert.AreEqual(SkillchainProperty.Darkness, dark.Chain.ResultingSkillchain);
            Assert.AreEqual(3, dark.Chain.Level);
        }
    }
}
