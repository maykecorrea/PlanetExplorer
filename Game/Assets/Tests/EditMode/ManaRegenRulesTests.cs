using NUnit.Framework;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Regeneração passiva de MP (ManaRegenRules + CombatUnitState): taxas, combate, frações, morto e pausa.</summary>
    public class ManaRegenRulesTests
    {
        private static int Run(ManaRegenState s, float seconds, int hp, ref int mp, int maxMp, float outRate, float dt = 0.1f, bool alive = true)
        {
            int total = 0;
            for (float t = 0f; t < seconds - 1e-4f; t += dt)
            {
                int g = ManaRegenRules.Step(s, dt, alive, hp, mp, maxMp, outRate);
                mp += g; total += g;
            }
            return total;
        }

        [Test]
        public void OutOfCombat_Level1_FillsFrom0To100_InAbout25To30Seconds()
        {
            const int maxMp = 73;
            float rate = ManaRegenRules.OutOfCombatPerSecond(maxMp, 1, 0, 0, 0f);
            Assert.AreEqual(maxMp * 0.034f, rate, 0.001f);
            var s = new ManaRegenState();
            int mp = 0;
            Run(s, 25f, 191, ref mp, maxMp, rate);
            Assert.Less(mp, maxMp, "25 s ainda não enche");
            Run(s, 6f, 191, ref mp, maxMp, rate);
            Assert.AreEqual(maxMp, mp, "em ~30 s enche (nunca passa do máximo)");
            float secs = 1f / ManaRegenRules.OutOfCombatPercentPerSecond(1, 0, 0f);
            Assert.That(secs, Is.InRange(25f, 30f));
        }

        [Test]
        public void InCombat_IsAboutOneThird_AndRoughlyOnePointTwoPercentPerSecond()
        {
            float outPct = ManaRegenRules.OutOfCombatPercentPerSecond(1, 0, 0f);
            Assert.AreEqual(0.012f, outPct * ManaRegenRules.CombatRateFactor, 0.0005f);
            Assert.AreEqual(1f / 3f, ManaRegenRules.CombatRateFactor, 0.02f);
        }

        [Test]
        public void DamageTaken_SwitchesToCombatRate_ThenFullRateAfter4SecondsWithoutDamage()
        {
            const int maxMp = 1000;
            float rate = ManaRegenRules.OutOfCombatPerSecond(maxMp, 1, 0, 0, 0f); // 34 MP/s
            var s = new ManaRegenState();
            int mp = 0, hp = 100;
            Run(s, 1f, hp, ref mp, maxMp, rate);
            Assert.IsFalse(ManaRegenRules.IsInCombat(s));
            hp = 90; // levou dano
            int g1 = ManaRegenRules.Step(s, 0.1f, true, hp, mp, maxMp, rate);
            mp += g1;
            Assert.IsTrue(ManaRegenRules.IsInCombat(s));
            int mpBefore = mp;
            Run(s, 3.5f, hp, ref mp, maxMp, rate);
            Assert.AreEqual(34f * 0.35f * 3.5f, mp - mpBefore, 2f, "taxa de combate ~35%");
            Run(s, 1f, hp, ref mp, maxMp, rate);
            Assert.IsFalse(ManaRegenRules.IsInCombat(s), "após ~4 s sem dano volta à taxa cheia");
            mpBefore = mp;
            Run(s, 2f, hp, ref mp, maxMp, rate);
            Assert.AreEqual(34f * 2f, mp - mpBefore, 2f);
        }

        [Test]
        public void SpendingMp_CountsAsCombat()
        {
            var s = new ManaRegenState();
            int mp = 500;
            ManaRegenRules.Step(s, 0.1f, true, 100, mp, 1000, 34f);
            Assert.IsFalse(ManaRegenRules.IsInCombat(s));
            mp -= 50; // usou habilidade
            ManaRegenRules.Step(s, 0.1f, true, 100, mp, 1000, 34f);
            Assert.IsTrue(ManaRegenRules.IsInCombat(s));
        }

        [Test]
        public void Fractions_AreAccumulated_NotLost()
        {
            var s = new ManaRegenState();
            int mp = 0;
            // 0,5 MP/s em passos de 0,1 s: cada passo rende 0,05 — só inteiro depois de 20 passos
            int total = Run(s, 10f, 100, ref mp, 1000, 0.5f / 1f, 0.1f);
            Assert.AreEqual(5, total, 1);
        }

        [Test]
        public void Dead_DoesNotRegenerate_AndPause_FreezesEverything()
        {
            var s = new ManaRegenState();
            int mp = 0;
            Assert.AreEqual(0, Run(s, 5f, 0, ref mp, 100, 10f, 0.1f, alive: false));
            Assert.AreEqual(0, mp);
            // dt = 0 (menu/cutscene): nada acontece e o relógio de combate não anda
            ManaRegenRules.NotifyCombat(s);
            float before = s.SecondsSinceCombat;
            for (int i = 0; i < 100; i++) Assert.AreEqual(0, ManaRegenRules.Step(s, 0f, true, 100, mp, 100, 10f));
            Assert.AreEqual(before, s.SecondsSinceCombat);
        }

        [Test]
        public void Intelligence_Level_Gear_AndWisdom_IncreaseTheRate()
        {
            float basePct = ManaRegenRules.OutOfCombatPercentPerSecond(1, 0, 0f);
            Assert.Greater(ManaRegenRules.OutOfCombatPercentPerSecond(1, 10, 0f), basePct);
            Assert.Greater(ManaRegenRules.OutOfCombatPercentPerSecond(20, 0, 0f), basePct);
            Assert.AreEqual(basePct + 0.04f / 3f, ManaRegenRules.OutOfCombatPercentPerSecond(1, 0, 0.04f), 1e-5f);
            Assert.LessOrEqual(ManaRegenRules.OutOfCombatPercentPerSecond(99, 999, 0f), ManaRegenRules.MaxOutOfCombatPctPerSecond + 1e-6f);
            Assert.AreEqual(1.0f + 100 * basePct, ManaRegenRules.OutOfCombatPerSecond(100, 1, 0, 5, 0f), 1e-3f);
        }

        [Test]
        public void CombatUnitState_Tick_RegeneratesHeroFromZeroAndShowsRateOnSheet()
        {
            var u = new CombatUnitState { UnitId = "hero_t", Name = "Herói", IsPlayerTeam = true };
            u.CurrentHp = u.MaxHp;
            u.CurrentMp = 0;
            Assert.Greater(u.PassiveMpRegenPerSecond, 0f, "ficha 'Regen. de Mana' mostra a taxa fora de combate");
            Assert.AreEqual(u.PassiveMpRegenPerSecond * ManaRegenRules.CombatRateFactor, u.PassiveMpRegenInCombatPerSecond, 1e-4f);
            for (int i = 0; i < 400; i++) u.TickPassiveManaRegen(0.1f); // 40 s
            Assert.AreEqual(u.MaxMp, u.CurrentMp);

            u.CurrentMp = 0;
            u.NotifyManaRegenCombat();
            Assert.IsTrue(u.IsInManaRegenCombat);
            int g = 0;
            for (int i = 0; i < 30; i++) g += u.TickPassiveManaRegen(0.1f); // 3 s em combate
            Assert.Less(g, u.MaxMp * 0.034f * 3f * 0.6f);

            u.CurrentHp = 0; // morto
            u.CurrentMp = 0;
            for (int i = 0; i < 50; i++) u.TickPassiveManaRegen(0.1f);
            Assert.AreEqual(0, u.CurrentMp);
        }
    }
}
