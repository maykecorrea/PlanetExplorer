using System;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    public class FFXICombatSystemTests
    {
        [Test]
        public void DelayAndHaste_CapsAt80Percent_AndOvercapDualWieldPenalizesTP()
        {
            var cappedProfile = new HasteProfile
            {
                EquipmentHaste = 0.40f,   // deve travar em 25%
                MagicHaste = 0.60f,       // deve travar em 43.75%
                JobAbilityHaste = 0.30f,  // deve travar em 25%
                DualWield = 0.25f,
                StoreTpBonus = 0f
            };

            var res = DelayAndHasteCalculator.Compute(480, cappedProfile, isDualWielding: true);
            Assert.AreEqual(0.25f, res.EffectiveEquipmentHaste, 0.001f);
            Assert.AreEqual(448f / 1024f, res.EffectiveMagicHaste, 0.001f);
            Assert.AreEqual(0.25f, res.EffectiveJobAbilityHaste, 0.001f);
            Assert.AreEqual(0.20f, res.ClampedDelayMultiplier, 0.001f);
            Assert.IsTrue(res.IsDualWieldOvercapped);

            // Compara DW 25% vs DW 50% (ambos travados em 0.20 de velocidade, mas DW 50% gera MENOS TP por golpe!)
            var overDwProfile = cappedProfile;
            overDwProfile.DualWield = 0.50f;
            var resOver = DelayAndHasteCalculator.Compute(480, overDwProfile, isDualWielding: true);
            Assert.AreEqual(res.FinalDelaySeconds, resOver.FinalDelaySeconds, 0.001f);
            Assert.Less(resOver.FinalTpPerHit, res.FinalTpPerHit);
        }

        [Test]
        public void Skillchain_Lv1ToLv4_AndMagicBurstWindow10s_CalculateCorrectDamage()
        {
            var scState = new ActiveSkillchainState();
            var wsFrag = WeaponSkillCatalog.Get("ws_savage_blade");   // Fragmentation
            var wsFus = WeaponSkillCatalog.Get("ws_blade_shun");      // Fusion
            var wsLight = WeaponSkillCatalog.Get("ws_void_torcleaver"); // Light

            // 1. Abre com Fragmentation
            var r1 = SkillchainAndBurstEngine.ApplyWeaponSkillHit(scState, wsFrag, 1200, false);
            Assert.IsFalse(r1.Formed);
            Assert.AreEqual(SkillchainProperty.Fragmentation, scState.OpenProperty);

            // 2. Fecha Fragmentation + Fusion -> Light (Lv. 3) + abre janela Magic Burst de 10s
            var r2 = SkillchainAndBurstEngine.ApplyWeaponSkillHit(scState, wsFus, 2000, false);
            Assert.IsTrue(r2.Formed);
            Assert.AreEqual(SkillchainProperty.Light, r2.ResultingSkillchain);
            Assert.AreEqual(3, r2.Level);
            Assert.Greater(r2.BonusDamage, 1500);
            Assert.IsTrue(scState.IsMagicBurstOpen);
            Assert.AreEqual(10f, scState.MagicBurstWindowRemaining, 0.01f);
            Assert.IsTrue(SkillchainAndBurstEngine.CanMagicBurstWithElement(scState, ElementType.Fire));
            Assert.IsFalse(SkillchainAndBurstEngine.CanMagicBurstWithElement(scState, ElementType.Ice));

            // 3. Magic Burst com MBB I (cap 40%) + MBB II (15%) supera dano mágico normal
            int normalMagic = FFXIDamageFormula.ComputeMagicalDamage(new MagicalAttackParams
            {
                BaseSpellDamage = 500, AttackerIntOrMnd = 120, DefenderIntOrMnd = 80, IntMultiplier = 1.5f,
                MagicAttackBonus = 200, MagicDefenseBonus = 100, IsMagicBurst = false
            });
            int burstMagic = FFXIDamageFormula.ComputeMagicalDamage(new MagicalAttackParams
            {
                BaseSpellDamage = 500, AttackerIntOrMnd = 120, DefenderIntOrMnd = 80, IntMultiplier = 1.5f,
                MagicAttackBonus = 200, MagicDefenseBonus = 100, IsMagicBurst = true,
                SkillchainStepCount = 2, MagicBurstBonus1 = 0.60f, MagicBurstBonus2 = 0.15f
            });
            Assert.Greater(burstMagic, normalMagic * 1.8f);

            // 4. Com Aeonic Aftermath: Light + Light -> Radiance (Lv. 4)
            var r4 = SkillchainAndBurstEngine.ApplyWeaponSkillHit(scState, wsLight, 3000, hasAeonicAftermath: true);
            Assert.IsTrue(r4.Formed);
            Assert.AreEqual(SkillchainProperty.Radiance, r4.ResultingSkillchain);
            Assert.AreEqual(4, r4.Level);
        }

        [Test]
        public void Enmity_CEAndVE_Decay60PerSec_AndTieBreakAt60k()
        {
            var table = new EnmityTable();
            table.ApplyProvoke("tank");
            Assert.AreEqual(1800f, table.GetOrCreate("tank").VolatileEnmity, 0.01f);
            Assert.AreEqual(0f, table.GetOrCreate("tank").CumulativeEnmity, 0.01f);

            // Após exatos 30s (-60 VE/s), Provoke zera completamente!
            table.Tick(30f);
            Assert.AreEqual(0f, table.GetOrCreate("tank").VolatileEnmity, 0.01f);

            // Teto global 60.000 (30k CE + 30k VE) e desempate por última ação
            table.AddEnmity("tank", 40000f, 40000f);
            Assert.AreEqual(60000f, table.GetOrCreate("tank").TotalEnmity, 0.01f);
            table.AddEnmity("dd", 40000f, 40000f);
            Assert.AreEqual("dd", table.GetTopHateUnitId()); // dd agiu por último no teto!

            // Super Jump zera ameaça do DD -> volta para o tank
            table.ResetEnmity("dd");
            Assert.AreEqual("tank", table.GetTopHateUnitId());
        }

        [Test]
        public void GearSwap_SwapsInstant_AndWeaponSwapResetsTP()
        {
            var unit = new CombatUnitState { EquippedWeaponId = "eq_sword_iron", EquippedArmorId = "eq_exoarmor" };
            var swap = new GearSwapLoadout();
            swap.GetSet(EquipsetContext.WeaponSkill).SlotItemIds[EquipmentSlot.Armor] = "eq_armor_ws";
            swap.GetSet(EquipsetContext.Precast).FastCastPercent = 95f; // cap em 80%
            swap.GetSet(EquipsetContext.Idle).SlotItemIds[EquipmentSlot.Weapon] = "eq_aetherstaff";

            int tp = 2400;
            // Trocar armadura para WS NÃO zera TP
            Assert.IsFalse(swap.SwapTo(EquipsetContext.WeaponSkill, unit, ref tp));
            Assert.AreEqual(2400, tp);

            // Fast Cast trava em 80% (10s -> 2s)
            Assert.AreEqual(2.0f, swap.ComputeEffectiveCastTime(10f), 0.01f);

            // Trocar arma principal ZERA TP para 0!
            Assert.IsTrue(swap.SwapTo(EquipsetContext.Idle, unit, ref tp));
            Assert.AreEqual(0, tp);
        }

        [Test]
        public void ClassLevel100_UnlocksSupremeDeity_AndLegendariesDoNot()
        {
            Assert.AreEqual(22, SupremeDeityCatalog.All.Count);

            var prog = new FFXIProgressionState { CharacterLevel = 99, EquippedItemLevel = 119, MainArcanaClassId = "cavaleiro_vazio", SubArcanaClassId = "vanguarda" };
            prog.SetClassLevel("vanguarda", 80);
            Assert.AreEqual(119, prog.EffectiveLevel);
            Assert.AreEqual(49, prog.GetEffectiveSubjobLevel());

            // 2100 JP -> Job Master + 50 Master Levels -> Subjob sobe de 49 para 59!
            Assert.IsTrue(prog.AddJobPoints("cavaleiro_vazio", 2100));
            Assert.IsTrue(prog.AdvanceMasterLevel("cavaleiro_vazio", 50));
            Assert.AreEqual(59, prog.GetEffectiveSubjobLevel());

            // Lv. 99 não libera Suprema Divindade; Lv. 100 libera!
            Assert.IsFalse(prog.SetClassLevel("cavaleiro_vazio", 99));
            Assert.IsTrue(prog.SetClassLevel("cavaleiro_vazio", 100));
            Assert.IsTrue(prog.TryActivateSupremeDeity("cavaleiro_vazio"));

            // Arquétipo Lendário NÃO libera Suprema Divindade
            var leg = new FFXIProgressionState { IsLegendaryArchetype = true };
            Assert.IsFalse(leg.SetClassLevel("cavaleiro_vazio", 100));
            Assert.IsFalse(leg.TryActivateSupremeDeity("cavaleiro_vazio"));
        }

        [Test]
        public void TrustAI_TankHoldsEnmity_AndDDClosesSkillchainWithMagicBurst()
        {
            var engine = new RealTimeTacticalCombatEngine(new Random(42));
            var hero = new FFXICombatant { UnitId = "hero", Name = "Kael", IsPlayerTeam = true, Role = TrustAiRole.PlayerControlled, Tp = 1500 };
            var tank = new FFXICombatant { UnitId = "trust_tank", Name = "Vanguarda IA", IsPlayerTeam = true, Role = TrustAiRole.Tank };
            var dd = new FFXICombatant { UnitId = "trust_dd", Name = "Ninja IA", IsPlayerTeam = true, Role = TrustAiRole.DamageDealer, Tp = 1500, PreferredWeaponSkillId = "ws_blade_shun" };
            var mage = new FFXICombatant { UnitId = "trust_mage", Name = "Aria IA", IsPlayerTeam = true, Role = TrustAiRole.MagicBurster };
            var boss = new FFXICombatant { UnitId = "boss", Name = "Arconte", IsPlayerTeam = false, Role = TrustAiRole.MonsterEnemy, MaxHp = 50000, CurrentHp = 50000 };

            engine.AddCombatant(hero);
            engine.AddCombatant(tank);
            engine.AddCombatant(dd);
            engine.AddCombatant(mage);
            engine.AddCombatant(boss);

            // Jogador abre com Savage Blade (Fragmentation) -> Trust DD fecha com Blade Shun (Fusion -> LIGHT!) -> Trust Mage faz Magic Burst!
            engine.ExecuteWeaponSkill("hero", "boss", "ws_savage_blade");
            engine.Tick(0.5f);
            engine.Tick(0.5f);

            Assert.AreEqual(SkillchainProperty.Light, boss.SkillchainState.LastFormedSkillchain);
            Assert.IsTrue(engine.CombatLog.Exists(l => l.Contains("SKILLCHAIN [Light")));
            Assert.IsTrue(engine.CombatLog.Exists(l => l.Contains("MAGIC BURST!")));
        }
    }
}
