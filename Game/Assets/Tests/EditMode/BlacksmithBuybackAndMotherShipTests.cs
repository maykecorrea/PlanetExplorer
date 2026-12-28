using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public class BlacksmithBuybackAndMotherShipTests
    {
        [Test]
        public void Blacksmith_WeaponEnchant_0To17_CombatMasteryXp_SharedTypeBonus_LowSacrifice_6Runes_AndRegression()
        {
            var state = new WeaponEnchantProgressState();
            var inv = new InventorySystem(500f) { Gold = 1000000 };
            int metals = 50000;
            int minerals = 50000;

            Assert.AreEqual(17, BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel);
            // Curva oficial: 350 -> +150% (875) -> +300% (1400) -> +450% (1925) ... -> +2400% (8750 no +17)
            Assert.AreEqual(350,  BlacksmithEnchantAndDismantleSystem.GetRequiredXpForTargetLevel(1));
            Assert.AreEqual(875,  BlacksmithEnchantAndDismantleSystem.GetRequiredXpForTargetLevel(2));
            Assert.AreEqual(1400, BlacksmithEnchantAndDismantleSystem.GetRequiredXpForTargetLevel(3));
            Assert.AreEqual(1925, BlacksmithEnchantAndDismantleSystem.GetRequiredXpForTargetLevel(4));
            Assert.AreEqual(8750, BlacksmithEnchantAndDismantleSystem.GetRequiredXpForTargetLevel(17));

            // T1 arma principal e T1 arma secundária (mesma Tier!) + T2 arma diferente (deve bloquear!)
            string mainWpn = "w2m_t1_machado_orbital";
            string sacT1 = "w2r_t1_arco_composto";
            string sacT2 = "w2r_t2_cajado_eter";
            Assert.IsTrue(inv.AddItem(sacT1, 2));
            Assert.IsTrue(inv.AddItem(sacT2, 1));

            // Bloqueia sacrifício de Tier diferente!
            var wrongTier = BlacksmithEnchantAndDismantleSystem.FeedSacrificeWeaponXp(state, inv, mainWpn, sacT2, 1);
            Assert.IsFalse(wrongTier.Ok, "Não pode sacrificar arma T2 para alimentar arma T1.");

            // Sacrifício dá XP simbólico bem baixo (T1 = 12 XP cada)
            int sacXpT1 = BlacksmithEnchantAndDismantleSystem.GetSacrificeXpForTier(1);
            Assert.LessOrEqual(sacXpT1, 20, "Sacrificar arma deve dar bem pouco XP.");
            var fed = BlacksmithEnchantAndDismantleSystem.FeedSacrificeWeaponXp(state, inv, mainWpn, sacT1, 2);
            Assert.IsTrue(fed.Ok, fed.Message);
            Assert.AreEqual(sacXpT1 * 2, fed.CurrentXp);

            // Combate: 10 XP de mob = 1 XP de arma!
            string swordA = "wpn_espada_do_destino";
            string swordB = "w1m_t1_lamina_titanio";
            var k1 = BlacksmithEnchantAndDismantleSystem.AwardMonsterKillWeaponXp(state, swordA, 10);
            Assert.IsNotNull(k1);
            Assert.AreEqual(1, k1.WeaponXpGained, "Mob com 10 XP deve conceder exatamente 1 XP à arma.");
            Assert.AreEqual(0, k1.NewWeaponLevel);

            // 3490 XP de mob (+349 XP arma -> total 350 XP) sobe Espada A para +1 e Maestria de Espadas para Nv. 1!
            var k2 = BlacksmithEnchantAndDismantleSystem.AwardMonsterKillWeaponXp(state, swordA, 3490);
            Assert.IsTrue(k2.WeaponLeveledUp);
            Assert.AreEqual(1, k2.NewWeaponLevel);
            Assert.AreEqual(1, k2.NewMasteryLevel);
            Assert.AreEqual(875, k2.WeaponNextXp, "Após +1, próximo nível exige 875 XP (+150%).");

            // Maestria de Espadas vale 100% na Espada A e transfere bônus de Maestria para outra Espada (Espada B), mas não para Machado!
            var snapA = BlacksmithEnchantAndDismantleSystem.ComputeWeaponMasterySnapshot(state, swordA);
            var snapB = BlacksmithEnchantAndDismantleSystem.ComputeWeaponMasterySnapshot(state, swordB);
            var snapAxe = BlacksmithEnchantAndDismantleSystem.ComputeWeaponMasterySnapshot(state, mainWpn);
            Assert.AreEqual(WeaponKind.Sword, snapA.WeaponKind);
            Assert.AreEqual(1, snapA.WeaponLevel);
            Assert.AreEqual(1, snapA.TypeMasteryLevel);
            Assert.AreEqual(1, snapB.TypeMasteryLevel, "Outra Espada herda a Maestria de Espadas!");
            Assert.Greater(snapB.SharedTypeDamageBonusPct, 0f);
            Assert.Greater(snapA.TotalDamageMultiplier, snapB.TotalDamageMultiplier, "A Espada A treinada recebe 100% do próprio +1 além da Maestria.");
            Assert.AreEqual(0, snapAxe.TypeMasteryLevel, "Machado tem Maestria separada de Espadas.");

            // Confere evolução pela Forja até +2 (libera 1ª Runa) e marcos das 6 Runas: +2, +4, +6, +8, +10, +11
            var axeRec = state.GetOrCreate(mainWpn);
            axeRec.CurrentXp = BlacksmithEnchantAndDismantleSystem.GetRequiredXpForTargetLevel(1);
            var up1 = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(state, inv, ref metals, ref minerals, mainWpn, new System.Random(1), forcedSuccessRoll: 0.1);
            Assert.IsTrue(up1.Ok, up1.Message);
            Assert.AreEqual(1, up1.NewLevel);
            Assert.AreEqual(0, up1.UnlockedRuneSlots);

            axeRec.CurrentXp = BlacksmithEnchantAndDismantleSystem.GetRequiredXpForTargetLevel(2);
            var up2 = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(state, inv, ref metals, ref minerals, mainWpn, new System.Random(1), forcedSuccessRoll: 0.1);
            Assert.IsTrue(up2.Ok);
            Assert.AreEqual(2, up2.NewLevel);
            Assert.AreEqual(1, up2.UnlockedRuneSlots, "+2 deve liberar a 1ª Runa.");
            Assert.AreEqual(2, state.GetTypeMasteryLevel(WeaponKind.Axe), "Subir o Machado para +2 eleva a Maestria de Machados.");

            Assert.AreEqual(2, BlacksmithEnchantAndDismantleSystem.GetUnlockedRuneSlotsForEnhanceLevel(4));
            Assert.AreEqual(3, BlacksmithEnchantAndDismantleSystem.GetUnlockedRuneSlotsForEnhanceLevel(6));
            Assert.AreEqual(4, BlacksmithEnchantAndDismantleSystem.GetUnlockedRuneSlotsForEnhanceLevel(8));
            Assert.AreEqual(5, BlacksmithEnchantAndDismantleSystem.GetUnlockedRuneSlotsForEnhanceLevel(10));
            Assert.AreEqual(6, BlacksmithEnchantAndDismantleSystem.GetUnlockedRuneSlotsForEnhanceLevel(11));
            Assert.AreEqual(6, BlacksmithEnchantAndDismantleSystem.GetUnlockedRuneSlotsForEnhanceLevel(17));

            // M3a: nova curva sustentável por Tier — Soberanos 2,05^(T-1) (era 3,2^(T-1)), Metais/Minerais 3^(T-1), Pó de Estrela [1.0..3.5]
            var cT1 = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost("w2m_t1_machado_orbital", 0);
            var cT2 = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost("w2r_t2_cajado_eter", 0);
            Assert.AreEqual(150, cT1.SovereignCost);
            Assert.AreEqual(308, cT2.SovereignCost, "Soberanos da Forja devem escalar em 2,05^(Tier-1) (150 -> 308 na T2).");
            Assert.GreaterOrEqual(cT2.MetalCost, cT1.MetalCost * 3);
            Assert.GreaterOrEqual(cT2.MineralCost, cT1.MineralCost * 3);
            Assert.AreEqual(25, cT1.CrystalDustCost);
            Assert.AreEqual(32, cT2.CrystalDustCost, "Pó de Estrela T2 usa multiplicador 1,3x (25 * 1.3 = 32,5 -> 32).");

            // Testa falha crítica no +10 -> +11 (5% sucesso, 1,0% regressão VOLTA PRO +9!)
            axeRec.EnhanceLevel = 10;
            axeRec.CurrentXp = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost(mainWpn, 10).XpRequired;

            var critFail = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(
                state, inv, ref metals, ref minerals, mainWpn, new System.Random(1),
                forcedSuccessRoll: 0.50,     // falha (> 0.05)
                forcedRegressionRoll: 0.005  // dispara regressão (< 0.01)
            );
            Assert.IsFalse(critFail.Ok);
            Assert.AreEqual(BlacksmithUpgradeOutcomeKind.FailedRegressed, critFail.Outcome);
            Assert.AreEqual(9, critFail.NewLevel, "Regressão crítica no +10->+11 deve voltar exatamente para +9!");

            // Widget CSS/Painter2D de barra de Maestria renderiza para qualquer arma nos 3 tamanhos
            var swordDef = ItemCatalog.Get(swordA);
            Assert.IsNotNull(WeaponMasteryXpBarView.Build(state, swordDef, WeaponMasteryBarSize.FullCard));
            Assert.IsNotNull(WeaponMasteryXpBarView.Build(state, swordDef, WeaponMasteryBarSize.Compact));
            Assert.IsNotNull(WeaponMasteryXpBarView.Build(state, swordDef, WeaponMasteryBarSize.MicroStrip));
        }

        [Test]
        public void Blacksmith_CombatAutoEnhance_CapsAtPlus3_WhileSharedMasteryContinuesTo17_AndForgeAdvancesPlus4Plus()
        {
            Assert.AreEqual(3, BlacksmithEnchantAndDismantleSystem.MaxCombatAutoEnhanceLevel);

            var state = new WeaponEnchantProgressState();
            const string swordId = "w1m_t1_lamina_titanio";

            // 1) +0 -> +3 exige exatamente 350 + 875 + 1400 = 2625 Wpn XP (= 26.250 Mob XP)
            var rCap = BlacksmithEnchantAndDismantleSystem.AwardMonsterKillWeaponXp(state, swordId, 26250);
            Assert.IsNotNull(rCap);
            Assert.IsTrue(rCap.WeaponLeveledUp);
            Assert.IsTrue(rCap.MasteryLeveledUp);
            Assert.IsTrue(rCap.ReachedCombatAutoEnhanceCap);
            Assert.IsFalse(rCap.ReadyForBlacksmithForge);
            Assert.AreEqual(3, rCap.NewWeaponLevel);
            Assert.AreEqual(0, rCap.WeaponCurrentXp);
            Assert.AreEqual(1925, rCap.WeaponNextXp);
            Assert.AreEqual(3, rCap.NewMasteryLevel);

            // 2) Combate adicional no +3 enche CurrentXp sem subir para +4
            var rPartial = BlacksmithEnchantAndDismantleSystem.AwardMonsterKillWeaponXp(state, swordId, 5000);
            Assert.IsFalse(rPartial.WeaponLeveledUp);
            Assert.IsFalse(rPartial.MasteryLeveledUp);
            Assert.IsFalse(rPartial.ReadyForBlacksmithForge);
            Assert.AreEqual(3, rPartial.NewWeaponLevel);
            Assert.AreEqual(500, rPartial.WeaponCurrentXp);
            Assert.AreEqual(3, rPartial.NewMasteryLevel);

            // 3) Estouro de XP no +3 trava CurrentXp em 100% de req(4)=1925, mas continua upando Maestria compartilhada (3 -> 4)
            var rOverflow = BlacksmithEnchantAndDismantleSystem.AwardMonsterKillWeaponXp(state, swordId, 20000);
            Assert.IsFalse(rOverflow.WeaponLeveledUp);
            Assert.IsTrue(rOverflow.MasteryLeveledUp);
            Assert.IsTrue(rOverflow.ReachedCombatAutoEnhanceCap);
            Assert.IsTrue(rOverflow.ReadyForBlacksmithForge);
            Assert.AreEqual(3, rOverflow.NewWeaponLevel);
            Assert.AreEqual(BlacksmithEnchantAndDismantleSystem.GetRequiredXpForTargetLevel(4), rOverflow.WeaponCurrentXp);
            Assert.AreEqual(4, rOverflow.NewMasteryLevel);
            Assert.AreEqual(575, rOverflow.MasteryCurrentXp);

            // 4) Um único abate massivo em arma +0 trava estritamente em +3 (1925/1925 XP) enquanto Maestria sobe até 17!
            const string axeId = "w2m_t1_machado_orbital";
            var rHuge = BlacksmithEnchantAndDismantleSystem.AwardMonsterKillWeaponXp(state, axeId, 100000);
            Assert.IsTrue(rHuge.WeaponLeveledUp);
            Assert.IsTrue(rHuge.ReadyForBlacksmithForge);
            Assert.AreEqual(3, rHuge.NewWeaponLevel);
            Assert.AreEqual(1925, rHuge.WeaponCurrentXp);
            Assert.AreEqual(6, rHuge.NewMasteryLevel);
            Assert.AreEqual(25, rHuge.MasteryCurrentXp);

            var rEndgame = BlacksmithEnchantAndDismantleSystem.AwardMonsterKillWeaponXp(state, axeId, 1000000);
            Assert.IsFalse(rEndgame.WeaponLeveledUp);
            Assert.AreEqual(3, rEndgame.NewWeaponLevel, "Combate gratuito jamais deve passar de +3.");
            Assert.AreEqual(1925, rEndgame.WeaponCurrentXp);
            Assert.AreEqual(17, rEndgame.NewMasteryLevel, "Maestria compartilhada do tipo deve continuar subindo até Nv. 17.");
            Assert.AreEqual(0, rEndgame.MasteryCurrentXp);

            // 5) Forja do Anão promove +3 -> +4 (zera CurrentXp da arma e libera 2ª Runa); novos abates no +4 travam CurrentXp em req(5)=2450
            var inv = new InventorySystem(200f) { Gold = 100000 };
            int metals = 5000, minerals = 5000, dust = 5000;
            var forge4 = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(
                state, inv, ref metals, ref minerals, ref dust, axeId, new System.Random(7), forcedSuccessRoll: 0.1);
            Assert.IsTrue(forge4.Ok, forge4.Message);
            Assert.AreEqual(4, forge4.NewLevel);
            Assert.AreEqual(0, forge4.CurrentXp, "Forja bem-sucedida deve zerar CurrentXp da arma para o próximo degrau.");
            Assert.AreEqual(2, forge4.UnlockedRuneSlots, "+4 deve liberar o 2º slot de Runa.");

            var rAtPlus4 = BlacksmithEnchantAndDismantleSystem.AwardMonsterKillWeaponXp(state, axeId, 50000);
            Assert.IsFalse(rAtPlus4.WeaponLeveledUp);
            Assert.AreEqual(4, rAtPlus4.NewWeaponLevel, "Combate gratuito não deve auto-encantar +4 -> +5.");
            Assert.AreEqual(BlacksmithEnchantAndDismantleSystem.GetRequiredXpForTargetLevel(5), rAtPlus4.WeaponCurrentXp);
            Assert.IsTrue(rAtPlus4.ReadyForBlacksmithForge);
        }

        [Test]
        public void Blacksmith_ForgeEconomyRecurve_Sovereign205AndCrystalDustMultipliers_AcrossAllSixTiers()
        {
            Assert.AreEqual(2.05, BlacksmithEnchantAndDismantleSystem.ForgeSovereignTierScaleBase, 1e-9);

            double[] expectedDustMults = { 1.0, 1.3, 1.7, 2.2, 2.8, 3.5 };
            for (int t = 1; t <= 6; t++)
                Assert.AreEqual(expectedDustMults[t - 1], BlacksmithEnchantAndDismantleSystem.GetCrystalDustTierMultiplier(t), 1e-9, $"Multiplicador Pó T{t}");
            Assert.AreEqual(1.0, BlacksmithEnchantAndDismantleSystem.GetCrystalDustTierMultiplier(0), 1e-9);
            Assert.AreEqual(3.5, BlacksmithEnchantAndDismantleSystem.GetCrystalDustTierMultiplier(7), 1e-9);

            string[] tierWeapons =
            {
                "w2m_t1_machado_orbital",  // T1
                "w2r_t2_cajado_eter",      // T2
                "w1m_t3_katana_prisma",    // T3
                "w1m_t4_lamina_supernova", // T4
                "wpn_ultra_espada_lira",   // T5
                "esc_t6_baluarte_eterno"   // T6
            };

            // Custos exatos verificados em C# float32->double Math.Round para +1, +4, +11 e +17 nas 6 Tiers
            int[,] expectedSov =
            {
                { 150,   352,   900,   1425 },
                { 308,   723,  1845,   2921 },
                { 630,  1481,  3782,   5989 },
                { 1292, 3037,  7754,  12277 },
                { 2649, 6226, 15895,  25167 },
                { 5431, 12762, 32585, 51592 }
            };
            int[,] expectedDust =
            {
                { 25,  59, 150, 238 },
                { 32,  76, 195, 309 },
                { 42, 100, 255, 404 },
                { 55, 129, 330, 523 },
                { 70, 164, 420, 665 },
                { 88, 206, 525, 831 }
            };
            int[] sampleCurrentLevels = { 0, 3, 10, 16 }; // target +1, +4, +11, +17

            int[] prevTierSov = new int[sampleCurrentLevels.Length];
            int[] prevTierDust = new int[sampleCurrentLevels.Length];
            for (int t = 0; t < tierWeapons.Length; t++)
            {
                int prevLvSov = 0;
                int prevLvDust = 0;
                for (int lv = 0; lv < BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel; lv++)
                {
                    var cost = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost(tierWeapons[t], lv);
                    Assert.IsNotNull(cost);
                    Assert.AreEqual(t + 1, cost.Tier, $"Arma {tierWeapons[t]} deve pertencer à T{t + 1}.");
                    Assert.Greater(cost.SovereignCost, prevLvSov, $"SOB deve crescer de +{lv} para +{lv + 1} na T{t + 1}.");
                    Assert.Greater(cost.CrystalDustCost, prevLvDust, $"Pó deve crescer de +{lv} para +{lv + 1} na T{t + 1}.");
                    prevLvSov = cost.SovereignCost;
                    prevLvDust = cost.CrystalDustCost;
                }

                for (int s = 0; s < sampleCurrentLevels.Length; s++)
                {
                    int curLv = sampleCurrentLevels[s];
                    var cost = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost(tierWeapons[t], curLv);
                    Assert.AreEqual(expectedSov[t, s], cost.SovereignCost, $"T{t + 1} +{curLv + 1} SOB");
                    Assert.AreEqual(expectedDust[t, s], cost.CrystalDustCost, $"T{t + 1} +{curLv + 1} Dust");
                    Assert.Greater(cost.SovereignCost, prevTierSov[s], $"SOB T{t + 1} deve superar T{t} em +{curLv + 1}.");
                    Assert.Greater(cost.CrystalDustCost, prevTierDust[s], $"Dust T{t + 1} deve superar T{t} em +{curLv + 1}.");
                    prevTierSov[s] = cost.SovereignCost;
                    prevTierDust[s] = cost.CrystalDustCost;
                }
            }
        }

        [Test]
        public void Blacksmith_CrystalDustCostFloorMonotonic_InfuseBlocksPlus4Bypass_AndAwardMobXpNoInt32Overflow()
        {
            string[] tierWeapons =
            {
                "w2m_t1_machado_orbital",  // T1
                "w2r_t2_cajado_eter",      // T2
                "w1m_t3_katana_prisma",    // T3
                "w1m_t4_lamina_supernova", // T4
                "wpn_ultra_espada_lira",   // T5
                "esc_t6_baluarte_eterno"   // T6
            };
            int[] sampleLevels = { 0, 3, 10, 16 };

            // 1) FIX-2: GetCrystalDustCostToLevelUpWeapon é estritamente não-crescente de CurrentXp=0 até XpRequired
            //    em todas as 6 Tiers (zero exploit de 1 Pó em req-1 e zero degrau 59x-831x ao atingir 100% de XP).
            for (int t = 0; t < tierWeapons.Length; t++)
            {
                string wpnId = tierWeapons[t];
                for (int s = 0; s < sampleLevels.Length; s++)
                {
                    int curLv = sampleLevels[s];
                    var cost = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost(wpnId, curLv);
                    Assert.IsNotNull(cost);
                    int req = cost.XpRequired;
                    int[] sampleXps = { 0, req / 4, req / 2, Math.Max(0, req - 10), Math.Max(0, req - 1), req };

                    var st = new WeaponEnchantProgressState();
                    var rec = st.GetOrCreate(wpnId);
                    rec.EnhanceLevel = curLv;

                    int prevDustCost = int.MaxValue;
                    for (int k = 0; k < sampleXps.Length; k++)
                    {
                        rec.CurrentXp = sampleXps[k];
                        int dustCost = BlacksmithEnchantAndDismantleSystem.GetCrystalDustCostToLevelUpWeapon(st, wpnId);
                        Assert.LessOrEqual(dustCost, prevDustCost, $"Custo de Pó não pode saltar para cima na T{t + 1} +{curLv}->{curLv + 1} (xp={sampleXps[k]}).");
                        Assert.GreaterOrEqual(dustCost, cost.CrystalDustCost, $"Custo de Pó deve respeitar piso CrystalDustCost ({cost.CrystalDustCost}) na T{t + 1} +{curLv}->{curLv + 1}.");
                        prevDustCost = dustCost;
                    }

                    rec.CurrentXp = Math.Max(0, req - 1);
                    int costAtMinusOne = BlacksmithEnchantAndDismantleSystem.GetCrystalDustCostToLevelUpWeapon(st, wpnId);
                    rec.CurrentXp = req;
                    int costAtCap = BlacksmithEnchantAndDismantleSystem.GetCrystalDustCostToLevelUpWeapon(st, wpnId);
                    Assert.AreEqual(cost.CrystalDustCost, costAtMinusOne, $"req-1 deve estar no piso CrystalDustCost (sem exploit de 1 Pó) na T{t + 1} +{curLv}->{curLv + 1}.");
                    Assert.AreEqual(cost.CrystalDustCost, costAtCap, $"req deve igualar CrystalDustCost sem degrau na T{t + 1} +{curLv}->{curLv + 1}.");
                }
            }

            // 2) FIX-3: InfuseCrystalDustWeaponXp(..., 1) JAMAIS promove +3->+4, +10->+11 ou +16->+17 (nem com 100% XP nem com req-1 nem em massa do +0)
            var infuseState = new WeaponEnchantProgressState();
            const string t6Shield = "esc_t6_baluarte_eterno";
            var t6Rec = infuseState.GetOrCreate(t6Shield);
            int dustWallet = 50000;

            foreach (int cappedLv in new[] { 3, 10, 16 })
            {
                int req = BlacksmithEnchantAndDismantleSystem.GetRequiredXpForTargetLevel(cappedLv + 1);
                t6Rec.EnhanceLevel = cappedLv;
                t6Rec.CurrentXp = req;

                int dustBefore = dustWallet;
                var blocked = BlacksmithEnchantAndDismantleSystem.InfuseCrystalDustWeaponXp(infuseState, ref dustWallet, t6Shield, 1);
                Assert.IsFalse(blocked.Ok, $"Infuse(1) deve falhar sem consumir Pó quando +{cappedLv} já está em 100% XP.");
                Assert.AreEqual(0, blocked.CrystalDustSpent);
                Assert.AreEqual(dustBefore, dustWallet);
                Assert.AreEqual(cappedLv, t6Rec.EnhanceLevel, $"Infuse(1) não pode furar a Forja de +{cappedLv} para +{cappedLv + 1}.");
                Assert.AreEqual(req, t6Rec.CurrentXp);

                // Em req-1, pode completar a barra até req mas NUNCA promover acima do +3!
                t6Rec.CurrentXp = req - 1;
                var fillOnly = BlacksmithEnchantAndDismantleSystem.InfuseCrystalDustWeaponXp(infuseState, ref dustWallet, t6Shield, 1);
                Assert.IsTrue(fillOnly.Ok, fillOnly.Message);
                Assert.AreEqual(BlacksmithUpgradeOutcomeKind.FedXpOnly, fillOnly.Outcome);
                Assert.AreEqual(cappedLv, t6Rec.EnhanceLevel, $"Completar barra via Infuse em +{cappedLv} não pode promover para +{cappedLv + 1}.");
                Assert.AreEqual(req, t6Rec.CurrentXp);
            }

            // Infusão massiva do +0 trava estritamente em +3 (1925/1925)
            const string t1Sword = "w1m_t1_lamina_titanio";
            int massDust = 100000;
            var massInfuse = BlacksmithEnchantAndDismantleSystem.InfuseCrystalDustWeaponXp(infuseState, ref massDust, t1Sword, 10000);
            Assert.IsTrue(massInfuse.Ok, massInfuse.Message);
            Assert.AreEqual(3, massInfuse.NewLevel, "InfuseCrystalDustWeaponXp massivo não deve auto-promover acima de +3.");
            Assert.AreEqual(BlacksmithEnchantAndDismantleSystem.GetRequiredXpForTargetLevel(4), massInfuse.CurrentXp);

            // 3) FIX-4: AwardMonsterKillWeaponXp com PendingMobXpRemainder=7 + mobXp=int.MaxValue nunca sofre overflow de Int32
            var ovState = new WeaponEnchantProgressState();
            const string ovWeapon = "w1m_t1_lamina_titanio";
            BlacksmithEnchantAndDismantleSystem.AwardMonsterKillWeaponXp(ovState, ovWeapon, 7);
            var ovWpnRec = ovState.GetOrCreate(ovWeapon);
            var ovTypeRec = ovState.GetOrCreateTypeMastery(BlacksmithEnchantAndDismantleSystem.ResolveWeaponKind(ovWeapon));
            Assert.AreEqual(7, ovWpnRec.PendingMobXpRemainder);
            Assert.AreEqual(7, ovTypeRec.PendingMobXpRemainder);

            var ovRes = BlacksmithEnchantAndDismantleSystem.AwardMonsterKillWeaponXp(ovState, ovWeapon, int.MaxValue);
            Assert.IsNotNull(ovRes);
            Assert.AreEqual(214748365, ovRes.WeaponXpGained, "(7 + int.MaxValue) / 10 deve resultar em 214748365 sem overflow.");
            Assert.AreEqual(4, ovWpnRec.PendingMobXpRemainder, "(7 + int.MaxValue) % 10 deve resultar em resto positivo 4.");
            Assert.AreEqual(4, ovTypeRec.PendingMobXpRemainder, "Resto da Maestria também deve ser positivo 4.");
            Assert.AreEqual(3, ovRes.NewWeaponLevel, "Arma deve travar de forma limpa no teto de combate +3.");
            Assert.AreEqual(1925, ovRes.WeaponCurrentXp, "CurrentXp da arma deve travar em 1925/1925.");
            Assert.AreEqual(17, ovRes.NewMasteryLevel, "Maestria compartilhada deve atingir o máximo 17.");
            Assert.AreEqual(0, ovRes.MasteryCurrentXp, "Maestria no máximo 17 deve zerar CurrentXp.");
            Assert.AreEqual(214748365L, ovTypeRec.TotalMasteryXp, "TotalMasteryXp deve permanecer positivo sem overflow.");
        }

        [Test]
        public void Blacksmith_Dismantle_ChargesGrowingSovereigns_AndYieldsMetalsAndMinerals()
        {
            var inv = new InventorySystem(200f) { Gold = 5000 };
            int metals = 0;
            int minerals = 0;

            inv.AddItem("eq_t1_hv_bastiao", 1);
            inv.AddItem("eq_t2_hv_colosso", 1);

            var p1 = BlacksmithEnchantAndDismantleSystem.GetDismantlePreview("eq_t1_hv_bastiao");
            var p2 = BlacksmithEnchantAndDismantleSystem.GetDismantlePreview("eq_t2_hv_colosso");
            Assert.AreEqual(p1.SovereignFee * 3, p2.SovereignFee, "Taxa de desmontagem deve escalar 3x por Tier.");

            Assert.IsTrue(BlacksmithEnchantAndDismantleSystem.TryDismantleEquipment(inv, ref metals, ref minerals, "eq_t1_hv_bastiao", out _, out _));
            Assert.AreEqual(3, metals);
            Assert.AreEqual(2, minerals);
            Assert.AreEqual(5000 - 60, inv.Gold);
        }

        [Test]
        public void DwarfMerchant_BuyBack_CostsPlus5Percent_AndClearsWhenLeavingShip()
        {
            var session = new GameSession();
            session.KoorDwarfMerchant.RelocateToShipEngineRoomAfterRescue();
            session.EnterMotherShipDeck(MotherShipDeckLevel.Level2_EngineRoom);

            session.Inventory.Gold = 500;
            session.Inventory.AddItem("pot_heal_high", 1); // BasePrice = 160 -> venda 25% = 40 -> BuyBack +5% = 42!

            Assert.IsTrue(session.TrySellToKoorDwarf("pot_heal_high", 1).Ok);
            Assert.AreEqual(540, session.Inventory.Gold);
            Assert.AreEqual(1, session.KoorDwarfMerchant.BuybackItems.Count);
            Assert.AreEqual(42, session.KoorDwarfMerchant.BuybackItems[0].BuybackUnitSovereigns, "Buy Back deve custar +5% sobre o valor recebido (40 -> 42).");

            // Recompra ainda na Nave funciona!
            Assert.IsTrue(session.TryBuybackFromKoorDwarf(0, 1).Ok);
            Assert.AreEqual(540 - 42, session.Inventory.Gold);
            Assert.AreEqual(1, session.Inventory.GetCount("pot_heal_high"));

            // Vende de novo e sai da Nave -> Buy Back ZERA!
            Assert.IsTrue(session.TrySellToKoorDwarf("pot_heal_high", 1).Ok);
            Assert.AreEqual(1, session.KoorDwarfMerchant.BuybackItems.Count);

            session.KoorDwarfMerchant.ClearBuybackOnLeaveShip();
            Assert.AreEqual(0, session.KoorDwarfMerchant.BuybackItems.Count, "Sair da Nave deve zerar completamente o Buy Back!");
        }

        [Test]
        public void MotherShip_3Levels_Sockets_AndAll11Ferreiro2DAnd3DAssets_ExistInResources()
        {
            var sockets = MotherShipInteriorGridData.GetAllSockets();
            Assert.GreaterOrEqual(sockets.Count, 16, "Nave-Mãe deve possuir todos os sockets dos 3 níveis.");
            Assert.IsTrue(sockets.Exists(s => s.SocketId == "Socket_L2_DwarfCounter3D" && s.RequiresDwarfRescued));
            Assert.IsTrue(sockets.Exists(s => s.SocketId == "Socket_L2_DwarfNpc3D" && s.RequiresDwarfRescued));
            Assert.IsTrue(sockets.Exists(s => s.SocketId == "Socket_L2_DwarfAnvil3D" && s.RequiresDwarfRescued));

            // 3D models reais do Balcão, Bigorna e Anão em Resources/Models/
            Assert.IsNotNull(Resources.Load<GameObject>("Models/Ship/prop_dwarf_merchant_counter"), "FBX do Balcão 3D não encontrado!");
            Assert.IsNotNull(Resources.Load<GameObject>("Models/Ship/prop_dwarf_blacksmith_anvil"), "FBX da Bigorna 3D não encontrado!");
            Assert.IsNotNull(Resources.Load<GameObject>("Models/KharDun/npc_koor_dwarf_merchant"), "FBX do Anão 3D não encontrado!");

            // Todas as 11 Artes 2D em Resources/Textures/UI/panels/
            string[] expected2D =
            {
                "npc_dwarf_blacksmith_portrait",
                "card_npc_merchant_shop",
                "card_npc_blacksmith_forge",
                "frame_shop_split_trade",
                "bg_blacksmith_forge_modal",
                "icon_anvil_hammer_forge",
                "icon_tab_buyback",
                "icon_tab_dismantle",
                "icon_resource_metal",
                "icon_resource_mineral",
                "icon_rune_socket_slot"
            };
            foreach (string nm in expected2D)
                Assert.IsNotNull(Resources.Load<Texture2D>($"Textures/UI/panels/{nm}"), $"Arte 2D ausente em Resources: {nm}");
        }

        [Test]
        public void MotherShipNavigationRules_Deck2_CameraRelativeMovement_BlocksBlackVoid_AndSlidesAroundReactor()
        {
            var bounds = MotherShipInteriorGridData.GetNavBounds(MotherShipDeckLevel.Level2_EngineRoom);

            // Câmera do Deck 2 olha para -Z: W -> -Z (fundo), S -> +Z (frente), D -> -X (Anão à direita), A -> +X (Elevador à esquerda)
            Assert.IsTrue(MotherShipNavigationRules.ComputeCameraRelativePlanarDirection(0f, -1f, 1f, 0f, out float dxRight, out float dzRight));
            Assert.Less(dxRight, -0.95f, "Tecla D no Deck 2 deve mover para -X (lado direito da tela / Oficina do Anão).");
            Assert.Less(Mathf.Abs(dzRight), 0.05f);

            Assert.IsTrue(MotherShipNavigationRules.ComputeCameraRelativePlanarDirection(0f, -1f, 0f, 1f, out float dxFwd, out float dzFwd));
            Assert.Less(dzFwd, -0.95f, "Tecla W no Deck 2 deve mover para -Z (para dentro da sala / Reator).");
            Assert.Less(Mathf.Abs(dxFwd), 0.05f);

            // Não pode caminhar para o vazio preto atrás do Reator (Z < 0.50)
            Assert.IsFalse(bounds.IsWorldPointWalkable(0f, -1.5f, out _, MotherShipNavigationRules.DefaultAgentRadius),
                "Área atrás do Reator no Deck 2 (vazio preto) deve ser bloqueada.");

            // Deslizamento diagonal encostado na frente do Reator (Z ≈ 3.25) deve deslizar lateralmente sem travar!
            Assert.IsTrue(MotherShipNavigationRules.ComputeSmartSlideStep(
                bounds, 0.2f, 3.25f, -0.45f, -0.45f, MotherShipNavigationRules.DefaultAgentRadius,
                out float nextX, out float nextZ, out _),
                "Movimento diagonal contra a frente do Reator deve deslizar suavemente sem travar o herói.");
            Assert.Less(nextX, 0.2f, "Deslizamento deve progredir para -X conforme o input diagonal.");
            Assert.IsTrue(bounds.IsWorldPointWalkable(nextX, nextZ, out _, MotherShipNavigationRules.DefaultAgentRadius));

            // Clamp de altura impede o herói de subir no teto/turbinas via Raycast
            Assert.AreEqual(0.232f + MotherShipNavigationRules.MaxGroundSnapAboveNavY,
                MotherShipNavigationRules.ClampSampledFloorY(4.25f, 0.232f), 0.001f);
        }

        [Test]
        public void MotherShipNavigationRules_ResolveClickOnDwarfCounterOrNpc_ReturnsWalkableApproachPoint()
        {
            var bounds = MotherShipInteriorGridData.GetNavBounds(MotherShipDeckLevel.Level2_EngineRoom);

            // Clique direto em cima do Anão (-4.98, 8.55) ou do Balcão (-4.42, 8.55), que ficam fora de MinLocalX (-3.85)
            Assert.IsTrue(MotherShipNavigationRules.ResolveClickDestinationWalkable(
                bounds, -4.98f, 8.55f, MotherShipNavigationRules.DefaultAgentRadius,
                out float rx, out float rz, out _),
                "Clique no Anão deve resolver para um ponto caminhável bem diante do balcão.");

            Assert.IsTrue(bounds.IsWorldPointWalkable(rx, rz, out _, MotherShipNavigationRules.DefaultAgentRadius));
            Assert.LessOrEqual(Vector2.Distance(new Vector2(rx, rz), new Vector2(-2.85f, 7.45f)), 2.2f,
                "Ponto de aproximação do Anão deve ficar dentro do raio de interação da oficina.");
        }

        [Test]
        public void MotherShipRuntime_DwarfInteractionWorksEvenWithoutFooterPromptText()
        {
            var camGo = new GameObject("TestShipCam");
            var cam = camGo.AddComponent<Camera>();
            var ctrlGo = new GameObject("TestShipCtrl");
            var ctrl = ctrlGo.AddComponent<MotherShipInteriorRuntimeController>();
            ctrl.ShipCamera = cam;

            try
            {
                var session = new GameSession();
                session.KoorDwarfMerchant.RelocateToShipEngineRoomAfterRescue();
                session.EnterMotherShipDeck(MotherShipDeckLevel.Level2_EngineRoom);

                ctrl.InitializeMotherShipRuntime(session, createHud: true);

                // Posiciona o herói em frente à oficina do Anão no Deck 2
                Assert.IsNotNull(ctrl.HeroTransform, "Herói deve estar instanciado na Nave-Mãe.");
                ctrl.HeroTransform.position = new Vector3(-2.90f, ctrl.CurrentHeroGroundY, 7.60f);

                // Regressão do bug crítico: com _promptText == null, a interação com O Anão DEVE funcionar e abrir o modal!
                bool interacted = ctrl.TryInteractNearestForTest();
                Assert.IsTrue(interacted, "Interação na Nave-Mãe não pode ser abortada quando _promptText é null.");
                Assert.AreEqual("Trigger_L2_DwarfShopAndForge", ctrl.ActiveNearestInteractableId);
                Assert.IsTrue(ctrl.IsDwarfWorkshopModalOpen, "Interagir com O Anão no Deck 2 deve abrir o DwarfMerchantAndBlacksmithModal.");

                // O Anão deve estar vivo (controlador ativo, olhando/animando e com VFX de forja na bigorna)
                Assert.IsNotNull(ctrl.LivingDwarf, "O Anão na Sala de Máquinas deve possuir DwarfBlacksmithLivingController ativo.");
                Assert.IsTrue(ctrl.LivingDwarf.IsAliveAndAnimating, "O Anão não pode ficar congelado como estátua.");
                Assert.IsTrue(ctrl.LivingDwarf.HasAnvilForgeVfx, "A bigorna do Anão deve ter faíscas e luz quente de forja.");
                Assert.IsNotNull(Resources.Load<Texture2D>(PlanetDiscover.Presentation.UI.DwarfMerchantAndBlacksmithModal.OfficialDwarfPortraitResourcePath),
                    "Retrato oficial do Anão da pasta FERREIRO deve carregar em Resources.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(ctrlGo);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void UniversalShopLogic_FilterSearchSortMaxQtyAffinityAndSellJunk_WorksForEveryVendor()
        {
            var session = new GameSession();
            session.Inventory.Gold += 5000;
            var shop = session.KoorDwarfMerchant;

            // 1. Filtro por categoria e busca textual na compra (Caverna de Koor +50%)
            var buyAll = UniversalShopLogic.BuildRows(shop, session.Inventory, ShopModeTab.Buy, ShopCategoryFilter.All, ShopSortMode.Name, "");
            Assert.GreaterOrEqual(buyAll.Count, 2, "Loja do Anão deve expor pelo menos Poção de HP e Poção de Mana.");
            Assert.IsTrue(buyAll[0].HasPriceMarkup, "Na Caverna do Koor, itens de compra devem indicar markup para exibir preço riscado.");

            var searchMana = UniversalShopLogic.BuildRows(shop, session.Inventory, ShopModeTab.Buy, ShopCategoryFilter.Consumables, ShopSortMode.PriceDesc, "Mana");
            Assert.AreEqual(1, searchMana.Count, "Busca por 'Mana' deve filtrar exatamente a poção de mana.");
            Assert.AreEqual("pot_mana", searchMana[0].ItemId);

            // 2. Poção de Mana do Anão é ilimitada: MÁX depende só de ouro e mochila
            Assert.LessOrEqual(searchMana[0].MaxStock, 0, "Poção de Mana do Anão deve ter estoque ilimitado.");
            int maxQty = UniversalShopLogic.ComputeMaxActionQuantity(searchMana[0], session.Inventory);
            int unit = Math.Max(1, searchMana[0].EffectiveUnitPrice);
            Assert.AreEqual(Math.Min(UniversalShopLogic.UnlimitedBuyCap, session.Inventory.Gold / unit), maxQty,
                "MÁX da poção ilimitada deve ser limitado pelo ouro (mochila com folga).");
            Assert.Greater(maxQty, 5);

            // 3. Afinidade do Mercador evolui com compras/vendas e aplica desconto de 5% no Nível 2
            Assert.AreEqual(1, shop.AffinityLevel);
            Assert.AreEqual(0, shop.AffinityDiscountPercent);
            shop.RecordTradeAffinity(2000); // 0,05 XP por Soberano gasto: Nv. 2 = 100 XP (≈2.000 Sob. em compras)
            Assert.GreaterOrEqual(shop.AffinityLevel, 2, "Gastar ~2.000 Soberanos em compras deve subir a Afinidade do Mercador para Nv. 2+.");
            Assert.GreaterOrEqual(shop.AffinityDiscountPercent, 5, "Afinidade Nv. 2 deve conceder pelo menos 5% de desconto.");
            int discountedHpPrice = shop.GetBuyPrice("pot_heal");
            Assert.Less(discountedHpPrice, 53, "Desconto de afinidade deve reduzir o preço efetivo abaixo dos 53 Sob. iniciais.");

            // 4. VENDER SUCATA vende equipamentos Normais/sucata sem jamais tocar em poções de cura!
            session.Inventory.AddItem("pot_heal", 2);
            session.Inventory.AddItem("w2m_t1_machado_orbital", 1);
            int potBefore = session.Inventory.GetCount("pot_heal");
            int goldBefore = session.Inventory.Gold;

            bool soldJunk = UniversalShopLogic.TrySellAllJunk(shop, session.Inventory, out int soldCount, out int earned, out string junkMsg);
            Assert.IsTrue(soldJunk, $"TrySellAllJunk deveria vender equipamento Normal sobrando: {junkMsg}");
            Assert.GreaterOrEqual(soldCount, 1);
            Assert.Greater(earned, 0);
            Assert.Greater(session.Inventory.Gold, goldBefore);
            Assert.AreEqual(potBefore, session.Inventory.GetCount("pot_heal"), "VENDER SUCATA nunca pode vender poções consumíveis!");
        }

        [Test]
        public void KoorDwarfShopPanel_UniversalShop_OpensAndClosesCleanly()
        {
            var go = new GameObject("TestKoorUniversalShop");
            try
            {
                var panel = go.AddComponent<PlanetDiscover.Presentation.UI.KoorDwarfShopPanel>();
                Assert.IsFalse(panel.IsOpen);
                Assert.IsFalse(panel.IsVisibleOrClosing);

                var session = new GameSession();
                bool closedCalled = false;
                panel.Open(session, () => closedCalled = true);
                Assert.IsTrue(panel.IsOpen);

                panel.Close();
                Assert.IsFalse(panel.IsOpen);
                Assert.IsTrue(closedCalled, "Callback onClosed deve disparar ao fechar a loja.");

                // Verifica integridade dos assets oficiais Google Flow instalados para a Loja Universal AAA
                var theme = PlanetDiscover.Presentation.UI.UniversalShopThemeSpec.CreateKoorCavernDwarf();
                Assert.IsNotNull(Resources.Load<Texture2D>(theme.BackdropResourcePath), "shop_bg_dwarf_workshop deve carregar em Resources.");
                Assert.IsNotNull(Resources.Load<Texture2D>(theme.PerimeterFrameResourcePath), "shop_frame_perimeter deve carregar em Resources.");
                Assert.IsNotNull(Resources.Load<Texture2D>(theme.PortraitRingResourcePath), "shop_frame_portrait_ring deve carregar em Resources.");
                Assert.IsNotNull(Resources.Load<Texture2D>(theme.ItemCardSelectedPath), "shop_item_card_selected deve carregar em Resources.");
                Assert.IsNotNull(Resources.Load<Texture2D>(theme.ActionButtonChamferPath), "shop_btn_action_chamfer deve carregar em Resources.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void BlacksmithForgeUpgradeButton_ExecutesUpgrade_ReportsMissingReason_AndHasNoTofuGlyphs()
        {
            var go = new GameObject("TestBlacksmithForgeModal");
            try
            {
                var ui = go.AddComponent<PlanetDiscover.Presentation.UI.UIThemeAndPanelManager>();
                var fb = go.AddComponent<PlanetDiscover.Presentation.UI.CombatFloatingFeedbackController>();
                fb.Initialize(ui);
                var modal = go.AddComponent<PlanetDiscover.Presentation.UI.DwarfMerchantAndBlacksmithModal>();

                var session = new GameSession();
                session.KoorDwarfMerchant.RelocateToShipEngineRoomAsBitterSurvivor();
                session.Inventory.Gold = 50000;
                session.ResourceMine.Metals = 500;
                session.ResourceMine.Minerals = 500;
                session.Inventory.AddItem("w2m_t1_machado_orbital", 1);
                if (session.PlayerSquad.Count > 0)
                    session.PlayerSquad[0].EquippedWeaponId = "w2m_t1_machado_orbital";

                modal.Initialize(ui, session, fb);
                modal.Open(PlanetDiscover.Presentation.UI.DwarfModalView.BlacksmithForge);

                // Cabeçalho limpo de Probabilidade + 4 itens necessários (SEM botões duplicados ou XP bloqueando)
                Assert.IsNotNull(ui.Root.Q<VisualElement>("BlacksmithEnchantChanceHeader"), "Altar da Forja deve exibir cabeçalho limpo de Probabilidade de Sucesso.");
                Assert.IsNull(ui.Root.Q<Button>("btn_forge_sacrifice"), "Botão confuso de Sacrifício deve ter sido removido da Forja.");
                Assert.IsNull(ui.Root.Q<Button>("btn_forge_crystal_levelup"), "Botão concorrente de Pó de Estrela deve ter sido unificado no fluxo principal.");

                // Sem Pó de Estrela: clicar em Encantar Arma abre o Modal Negativo e informa exatamente o item faltante
                session.CrystalDust = 0;
                var failRes = modal.ExecuteForgeEnhance();
                Assert.IsNotNull(failRes);
                Assert.IsFalse(failRes.Ok);
                StringAssert.Contains("Pó de Estrela insuficiente", modal.LastForgeStatusMessage);
                Assert.IsTrue(modal.IsEnchantResultModalOpen, "Resultado negativo deve abrir o modal personalizado de falha.");
                Assert.IsFalse(modal.LastEnchantResultWasSuccess);
                Assert.IsTrue(modal.HasEnchantResultParticleBackdropBuilt, "Modal de falha deve montar o novo campo cósmico AAA de partículas atrás do card.");
                Assert.GreaterOrEqual(modal.EnchantResultParticleCount, 48, "Campo de partículas AAA da Forja deve possuir partículas GPU texturizadas ativas.");
                var failVfx = ui.Root.Q<VisualElement>("enchant_result_backdrop_vfx");
                Assert.IsNotNull(failVfx);
                Assert.IsNotNull(failVfx.Q<VisualElement>("enchant_result_nebula_outer"));
                Assert.IsNotNull(failVfx.Q<VisualElement>("enchant_result_nebula_mid"));
                Assert.IsNotNull(failVfx.Q<VisualElement>("enchant_result_nebula_core"));
                Assert.IsNotNull(failVfx.Q<VisualElement>("enchant_result_constellation_vfx"));
                var failParticleField = failVfx.Q<VisualElement>("enchant_result_particle_field");
                Assert.IsNotNull(failParticleField);
                Assert.GreaterOrEqual(failParticleField.childCount, 48);
                var failCard = ui.Root.Q<UnityEngine.UIElements.VisualElement>("enchant_result_modal_card_fail");
                Assert.IsNotNull(failCard);
                Assert.GreaterOrEqual(failCard.style.paddingLeft.value.value, 104f, "Safe-area esquerda deve manter todo conteúdo dentro dos pilares da moldura.");
                Assert.GreaterOrEqual(failCard.style.paddingRight.value.value, 104f, "Safe-area direita deve manter todo conteúdo dentro dos pilares da moldura.");
                Assert.GreaterOrEqual(failCard.style.paddingTop.value.value, 100f, "Safe-area superior deve ficar abaixo do brasão central da moldura.");
                Assert.GreaterOrEqual(failCard.style.paddingBottom.value.value, 90f, "Safe-area inferior deve manter o botão FECHAR dentro da moldura.");
                var failKicker = failCard.Q<Label>("enchant_result_kicker_label");
                Assert.IsNotNull(failKicker, "Cabeçalho limpo com kicker deve existir.");
                StringAssert.DoesNotContain("⚠", failKicker.text, "Triângulo ⚠ da pílula oval antiga não pode existir.");
                Assert.IsNotNull(ui.Root.Q<UnityEngine.UIElements.Button>("btn_enchant_result_close"));
                modal.CloseEnchantResultModal();
                Assert.IsFalse(modal.IsEnchantResultModalOpen);
                Assert.IsFalse(modal.HasEnchantResultParticleBackdropBuilt, "Fechar modal de resultado deve limpar as camadas de partículas.");
                Assert.AreEqual(0, modal.EnchantResultParticleCount);

                // Com os 4 itens necessários e ZERO XP na arma: encantamento executa direto (sem barreira de XP!)
                var cost = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost("w2m_t1_machado_orbital", 0);
                Assert.Greater(cost.CrystalDustCost, 0, "Custo da Forja deve exigir Pó de Estrela.");
                session.CrystalDust = 500;
                int dustBefore = session.CrystalDust;
                session.WeaponEnchants.GetOrCreate("w2m_t1_machado_orbital").CurrentXp = 0;

                var okRes = modal.ExecuteForgeEnhance();
                Assert.IsNotNull(okRes);
                Assert.IsTrue(okRes.Ok, okRes.Message);
                Assert.AreEqual(1, session.WeaponEnchants.GetEnhanceLevel("w2m_t1_machado_orbital"));
                Assert.AreEqual(cost.CrystalDustCost, okRes.CrystalDustSpent, "Forja deve consumir exatamente o Pó de Estrela exigido.");
                Assert.AreEqual(dustBefore - cost.CrystalDustCost, session.CrystalDust, "Saldo de Pó de Estrela na sessão deve diminuir após encantar.");
                Assert.Greater(okRes.NewEffectiveAtk, okRes.PreviousEffectiveAtk, "Resultado deve informar o ganho real de ATQ da arma.");
                Assert.IsTrue(modal.IsEnchantResultModalOpen, "Resultado positivo deve abrir o modal personalizado de sucesso.");
                Assert.IsTrue(modal.LastEnchantResultWasSuccess);
                Assert.IsTrue(modal.HasEnchantResultParticleBackdropBuilt, "Modal de sucesso deve montar o novo campo cósmico AAA de partículas (sem raios triangulares).");
                Assert.GreaterOrEqual(modal.EnchantResultParticleCount, 48);
                var okVfx = ui.Root.Q<VisualElement>("enchant_result_backdrop_vfx");
                Assert.IsNotNull(okVfx);
                Assert.IsNotNull(okVfx.Q<VisualElement>("enchant_result_nebula_outer"));
                Assert.IsNotNull(okVfx.Q<VisualElement>("enchant_result_nebula_mid"));
                Assert.IsNotNull(okVfx.Q<VisualElement>("enchant_result_nebula_core"));
                Assert.IsNotNull(okVfx.Q<VisualElement>("enchant_result_constellation_vfx"));
                var okParticleField = okVfx.Q<VisualElement>("enchant_result_particle_field");
                Assert.IsNotNull(okParticleField);
                Assert.GreaterOrEqual(okParticleField.childCount, 48);
                var okCard = ui.Root.Q<UnityEngine.UIElements.VisualElement>("enchant_result_modal_card_success");
                Assert.IsNotNull(okCard);
                Assert.GreaterOrEqual(okCard.style.paddingLeft.value.value, 104f);
                Assert.GreaterOrEqual(okCard.style.paddingTop.value.value, 108f);
                Assert.GreaterOrEqual(okCard.style.paddingBottom.value.value, 90f);
                Assert.IsNotNull(okCard.Q<Label>("enchant_result_kicker_label"));
                Assert.IsNotNull(okCard.Q<VisualElement>("enchant_result_unlocks_box"), "Modal de sucesso deve apresentar a caixa estruturada com melhorias e desbloqueios.");
                Assert.IsNotNull(ui.Root.Q<UnityEngine.UIElements.Button>("btn_enchant_result_close"));
                Assert.IsNotNull(Resources.Load<Texture2D>(PlanetDiscover.Presentation.UI.DwarfMerchantAndBlacksmithModal.ForgeResultModalSuccessArtPath));
                Assert.IsNotNull(Resources.Load<Texture2D>(PlanetDiscover.Presentation.UI.DwarfMerchantAndBlacksmithModal.ForgeResultModalFailArtPath));
                Assert.IsNotNull(Resources.Load<Texture2D>(PlanetDiscover.Presentation.UI.DwarfMerchantAndBlacksmithModal.ForgeResultCloseBtnSuccessArtPath));
                Assert.IsNotNull(Resources.Load<Texture2D>(PlanetDiscover.Presentation.UI.DwarfMerchantAndBlacksmithModal.ForgeResultCloseBtnFailArtPath));
                Assert.IsNotNull(Resources.Load<Texture2D>(PlanetDiscover.Presentation.UI.DwarfMerchantAndBlacksmithModal.ForgeResultAuraSuccessArtPath));
                Assert.IsNotNull(Resources.Load<Texture2D>(PlanetDiscover.Presentation.UI.DwarfMerchantAndBlacksmithModal.ForgeResultAuraFailArtPath));
                Assert.IsNotNull(Resources.Load<Texture2D>(PlanetDiscover.Presentation.UI.DwarfMerchantAndBlacksmithModal.ForgeResultParticleOrbArtPath));
                Assert.IsNotNull(Resources.Load<Texture2D>(PlanetDiscover.Presentation.UI.DwarfMerchantAndBlacksmithModal.ForgeResultParticleStarArtPath));
                Assert.IsNotNull(Resources.Load<Texture2D>(PlanetDiscover.Presentation.UI.DwarfMerchantAndBlacksmithModal.ForgeResultParticleStreakArtPath));
                modal.CloseEnchantResultModal();
                Assert.IsFalse(modal.HasEnchantResultParticleBackdropBuilt);
                Assert.AreEqual(0, modal.EnchantResultParticleCount);

                // Verifica botão real com classe Tailwind e zero glifos ⚒/⚡ nos botões
                var upgradeBtn = ui.Root.Q<UnityEngine.UIElements.Button>("btn_forge_upgrade");
                Assert.IsNotNull(upgradeBtn, "Botão ENCANTAR ARMA deve ser um Button real.");
                Assert.IsTrue(upgradeBtn.ClassListContains("pd-tw-btn"));
                foreach (var lbl in upgradeBtn.Query<UnityEngine.UIElements.Label>().ToList())
                {
                    StringAssert.DoesNotContain("⚒", lbl.text);
                    StringAssert.DoesNotContain("⚡", lbl.text);
                }

                // Vitrine 3D do Altar da Forja: ampliada (>= 360px), transparente, ScaleAndCrop e ZERO textos/botões sobre o item
                var focalCircle = ui.Root.Q<VisualElement>("BlacksmithWeaponFocalCircle");
                Assert.IsNotNull(focalCircle, "Vitrine focal BlacksmithWeaponFocalCircle deve existir no Altar da Forja.");
                Assert.IsNull(focalCircle.Q("item_3d_badge"), "Altar da Forja não pode exibir badge '3D' sobre a arma.");
                Assert.IsNull(focalCircle.Q("item_3d_studio_toolbar"), "Altar da Forja não pode exibir barra BASE/botões sobre a arma.");
                Assert.IsNull(focalCircle.Q("item_3d_passive_hint_bar"), "Altar da Forja não pode exibir faixa de texto passivo.");
                Assert.AreEqual(0, focalCircle.Query<Label>().ToList().Count, "Altar da Forja deve exibir apenas o item, sem textos.");
                Assert.AreEqual(0, focalCircle.Query<Button>().ToList().Count, "Altar da Forja não deve exibir botões sobre a arma.");
                var focalImg = focalCircle.Q<Image>("item_3d_viewport_image");
                if (focalImg != null)
                {
                    Assert.GreaterOrEqual(focalCircle.style.width.value.value, 360f, "Vitrine 3D da Forja deve estar ampliada (>= 360px).");
                    Assert.GreaterOrEqual(focalCircle.style.height.value.value, 360f, "Vitrine 3D da Forja deve estar ampliada (>= 360px).");
                    Assert.AreEqual(ScaleMode.ScaleAndCrop, focalImg.scaleMode, "RenderTexture 3D na Forja deve usar ScaleAndCrop para maximizar o tamanho da arma.");
                }

                // Cartões dos 4 itens necessários (Pó de Estrela, Soberanos, Metais, Minerais) com ícones ampliados (>= 64px)
                var resBoxes = ui.Root.Query<VisualElement>("forge_resource_req_icon_box").ToList();
                Assert.AreEqual(4, resBoxes.Count, "Coluna ITENS NECESSÁRIOS deve exibir exatamente os 4 materiais necessários.");
                foreach (var rb in resBoxes)
                {
                    Assert.GreaterOrEqual(rb.style.width.value.value, 64f, "Ícone de recurso da Forja deve estar ampliado (>= 64px).");
                    Assert.GreaterOrEqual(rb.style.height.value.value, 64f, "Ícone de recurso da Forja deve estar ampliado (>= 64px).");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void HudUiKit_AddFrame_IgnoresParentLayoutGroup_SoSkillTooltipModalNeverCollapses()
        {
            var go = new GameObject("TestTooltipLayoutModal", typeof(RectTransform), typeof(UnityEngine.UI.VerticalLayoutGroup));
            try
            {
                var frame = PlanetDiscover.Presentation.UI.HudUiKit.AddFrame(go.transform, PlanetDiscover.Presentation.UI.HudUiKit.TexDeityGold);
                Assert.IsNotNull(frame);
                var le = frame.GetComponent<UnityEngine.UI.LayoutElement>();
                Assert.IsNotNull(le, "FrameArt precisa de LayoutElement para não ser esmagado por VerticalLayoutGroup.");
                Assert.IsTrue(le.ignoreLayout, "FrameArt deve ignorar o layout do pai para preencher 100% do modal.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void UniversalNpcShopView_InspectorResponsiveLayout_ExpandsArtForShortItems_AndCompactsForDenseText()
        {
            // Item curto como Poção do Esquecimento em painel 360x480: modo vitrine ocupando o espaço vazio
            var shortSpec = PlanetDiscover.Presentation.UI.UniversalNpcShopView.ComputeInspectorResponsiveLayout(
                availWidth: 360f, availHeight: 480f, effectLineCount: 0, descriptionLength: 112);
            Assert.IsTrue(shortSpec.UseShowcaseLayout, "Item com pouco texto deve usar vitrine ampla sem espaço morto.");
            Assert.GreaterOrEqual(shortSpec.ArtSize, 180f, "Arte deve expandir para preencher o espaço livre do inspetor.");
            Assert.GreaterOrEqual(shortSpec.DescFontSize, 14.5f, "Texto curto deve usar fonte mais generosa.");

            // Item denso (6 linhas de atributos + descrição longa): adapta automaticamente para modo compacto
            var denseSpec = PlanetDiscover.Presentation.UI.UniversalNpcShopView.ComputeInspectorResponsiveLayout(
                availWidth: 360f, availHeight: 480f, effectLineCount: 6, descriptionLength: 380);
            Assert.IsFalse(denseSpec.UseShowcaseLayout, "Item com muito texto e muitos atributos deve compactar o cabeçalho.");
            Assert.LessOrEqual(denseSpec.ArtSize, 108f);
            Assert.LessOrEqual(denseSpec.DescFontSize, 13f);

            // Tela reduzida verticalmente: também adapta automaticamente para compacto
            var smallScreenSpec = PlanetDiscover.Presentation.UI.UniversalNpcShopView.ComputeInspectorResponsiveLayout(
                availWidth: 300f, availHeight: 270f, effectLineCount: 2, descriptionLength: 140);
            Assert.IsFalse(smallScreenSpec.UseShowcaseLayout, "Resolução baixa deve adaptar automaticamente para o modo compacto.");
        }

        [Test]
        public void MotherShipRuntime_ElevatorInteraction_OpensCyberpunkModal_WithoutNestedUIDocumentCrash()
        {
            var camGo = new GameObject("TestShipElevatorCam");
            var cam = camGo.AddComponent<Camera>();
            var ctrlGo = new GameObject("TestShipElevatorCtrl");
            var ctrl = ctrlGo.AddComponent<MotherShipInteriorRuntimeController>();
            ctrl.ShipCamera = cam;

            try
            {
                var session = new GameSession();
                session.EnterMotherShipDeck(MotherShipDeckLevel.Level2_EngineRoom);
                ctrl.InitializeMotherShipRuntime(session, createHud: true);

                var ui = ctrlGo.GetComponent<PlanetDiscover.Presentation.UI.UIThemeAndPanelManager>();
                Assert.IsNotNull(ui, "UIThemeAndPanelManager deve estar presente na Nave-Mãe.");
                Assert.IsNotNull(ui.Root, "Root UI Toolkit compartilhada deve estar inicializada.");

                // CRÍTICO Unity 6: nenhum UIDocument aninhado pode existir sob o controller (causava AssertionException e impedia [F] de abrir o elevador)
                var docsInHierarchy = ctrlGo.GetComponentsInChildren<UnityEngine.UIElements.UIDocument>(true);
                Assert.AreEqual(1, docsInHierarchy.Length,
                    "MotherShipElevatorModalView deve montar na raiz do UIThemeAndPanelManager sem criar UIDocument filho aninhado.");

                var elevSocket = MotherShipInteriorGridData.GetAllSockets().Find(s => s.SocketId == "Socket_L2_Elevator");
                Assert.IsNotNull(elevSocket, "Socket_L2_Elevator deve existir no layout do Deck 2.");
                Assert.IsNotNull(ctrl.HeroTransform, "Herói deve estar instanciado na Nave-Mãe.");

                ctrl.HeroTransform.position = new Vector3(elevSocket.X - 0.65f, ctrl.CurrentHeroGroundY, elevSocket.Z);

                bool interacted = ctrl.TryInteractNearestForTest();
                Assert.IsTrue(interacted, "Pressionar [F] em frente ao Elevador do Deck 2 deve disparar a interação.");
                Assert.AreEqual("Socket_L2_Elevator", ctrl.ActiveNearestInteractableId);
                Assert.IsTrue(ctrl.IsElevatorModalOpen, "Interagir com o Elevador da Nave deve abrir o modal Cyberpunk Neon.");

                // Verifica estrutura completa do modal Teletransporte Quântico na raiz compartilhada + artes reais dos 3 conveses
                var backdrop = ui.Root.Q<UnityEngine.UIElements.VisualElement>("MotherShipElevatorBackdrop");
                Assert.IsNotNull(backdrop);
                Assert.IsNotNull(ui.Root.Q<UnityEngine.UIElements.VisualElement>("MotherShipElevatorWindow"));
                Assert.IsNotNull(ui.Root.Q<UnityEngine.UIElements.Button>("MotherShipElevatorCloseBtn"));
                var titleLbl = backdrop.Q<UnityEngine.UIElements.Label>(className: "elev-title");
                Assert.IsNotNull(titleLbl);
                Assert.IsTrue(titleLbl.text.Contains("TELETRANSPORTE") || titleLbl.text.Contains("QUANTUM TELEPORT"),
                    $"Título do modal deve ser Teletransporte Quântico (atual: '{titleLbl.text}').");
                foreach (string resPath in new[]
                {
                    "Textures/UI/MotherShip/deck_01_bridge",
                    "Textures/UI/MotherShip/deck_02_engineering",
                    "Textures/UI/MotherShip/deck_03_habitation"
                })
                {
                    var tex = Resources.Load<Texture2D>(resPath);
                    Assert.IsNotNull(tex, $"Arte real do convés ausente em Resources: {resPath}");
                }
                for (int deck = 1; deck <= MotherShipElevatorModalView.DeckEntryCount; deck++)
                {
                    Assert.IsNotNull(ui.Root.Q<UnityEngine.UIElements.VisualElement>($"ElevatorDeckCard_{deck}"),
                        $"Cartão do Deck {deck} deve estar montado no modal do Teletransporte Quântico.");
                    Assert.IsNotNull(ui.Root.Q<UnityEngine.UIElements.VisualElement>($"ElevatorRailNode_{deck}"),
                        $"Nó da coluna holográfica do Deck {deck} deve estar montado no modal do Teletransporte Quântico.");
                }

                // Selecionar outro andar via controller fecha automaticamente o modal
                ctrl.SwitchToDeck(MotherShipDeckLevel.Level1_Cockpit);
                Assert.AreEqual(MotherShipDeckLevel.Level1_Cockpit, ctrl.ActiveDeck);
                Assert.IsFalse(ctrl.IsElevatorModalOpen, "Trocar de andar deve fechar automaticamente o modal do elevador.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(ctrlGo);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void MotherShipRuntime_CaptainCabinSleep_RestoresParty_CreatesDreamTicket_AndRestoresPoseOnWake()
        {
            var camGo = new GameObject("TestShipCabinCam");
            var cam = camGo.AddComponent<Camera>();
            var ctrlGo = new GameObject("TestShipCabinCtrl");
            var ctrl = ctrlGo.AddComponent<MotherShipInteriorRuntimeController>();
            ctrl.ShipCamera = cam;

            try
            {
                KharDunSceneRuntimeController.PendingDreamReturn = default;
                PlanetDiscover.Core.Dream.DreamWorldState.ResetForTests();

                var session = new GameSession();
                session.EnterMotherShipDeck(MotherShipDeckLevel.Level3_CrewQuarters);
                Assert.Greater(session.PlayerSquad.Count, 0);
                var heroUnit = session.PlayerSquad[0];
                heroUnit.CurrentHp = 1;
                heroUnit.CurrentMp = 0;

                ctrl.InitializeMotherShipRuntime(session, createHud: true);

                var cabinSocket = MotherShipInteriorGridData.GetAllSockets().Find(s => s.SocketId == "Socket_L3_CaptainCabin");
                Assert.IsNotNull(cabinSocket, "Socket_L3_CaptainCabin deve existir no Deck 3.");
                Assert.IsNotNull(ctrl.HeroTransform, "Herói deve estar instanciado na Nave-Mãe.");

                // Posiciona o herói diante da porta do Quarto do Capitão
                Vector3 sleepPos = new Vector3(cabinSocket.X + 0.85f, ctrl.CurrentHeroGroundY, cabinSocket.Z);
                ctrl.HeroTransform.position = sleepPos;
                ctrl.HeroTransform.rotation = Quaternion.Euler(0f, 115f, 0f);

                bool interacted = ctrl.TryInteractNearestForTest();
                Assert.IsTrue(interacted, "Pressionar [F] no Quarto do Capitão deve disparar a ação de dormir.");
                Assert.AreEqual("Socket_L3_CaptainCabin", ctrl.ActiveNearestInteractableId);

                // Dormir cura 100% HP/MP e prepara ticket de retorno do Mundo dos Sonhos para o Quarto do Capitão
                Assert.AreEqual(heroUnit.MaxHp, heroUnit.CurrentHp, "Dormir no Quarto do Capitão deve restaurar 100% HP.");
                Assert.AreEqual(heroUnit.MaxMp, heroUnit.CurrentMp, "Dormir no Quarto do Capitão deve restaurar 100% MP.");
                Assert.IsFalse(ctrl.IsShipInfoModalOpen, "Dormir no Quarto do Capitão não deve abrir diálogo de banter em vez de dormir.");

                var ticket = ctrl.LastCaptainCabinDreamTicket;
                Assert.IsTrue(ticket.IsValid, "Ticket de retorno do Mundo dos Sonhos deve ser válido.");
                Assert.AreEqual("Socket_L3_CaptainCabin", ticket.CampSocketName);
                Assert.AreEqual(sleepPos.x, ticket.X, 0.05f);
                Assert.AreEqual(sleepPos.z, ticket.Z, 0.05f);

                // Simula o despertar do Mundo dos Sonhos voltando para a Nave-Mãe (mesmo que outro deck estivesse selecionado)
                session.EnterMotherShipDeck(MotherShipDeckLevel.Level1_Cockpit);
                KharDunSceneRuntimeController.PendingDreamReturn = ticket;

                ctrl.InitializeMotherShipRuntime(session, createHud: false);

                Assert.IsFalse(KharDunSceneRuntimeController.PendingDreamReturn.IsValid,
                    "PendingDreamReturn deve ser consumido uma única vez ao acordar na Nave-Mãe.");
                Assert.AreEqual(MotherShipDeckLevel.Level3_CrewQuarters, ctrl.ActiveDeck,
                    "Ao acordar do Mundo dos Sonhos o herói deve retornar ao Deck 3 (Quarto do Capitão).");
                float wakeDist = Vector2.Distance(
                    new Vector2(ctrl.HeroTransform.position.x, ctrl.HeroTransform.position.z),
                    new Vector2(sleepPos.x, sleepPos.z));
                Assert.LessOrEqual(wakeDist, 1.5f,
                    "Ao acordar do Mundo dos Sonhos o herói deve reaparecer diante da porta do Quarto do Capitão.");
            }
            finally
            {
                KharDunSceneRuntimeController.PendingDreamReturn = default;
                PlanetDiscover.Core.Dream.DreamWorldState.ResetForTests();
                UnityEngine.Object.DestroyImmediate(ctrlGo);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void DwarfBlacksmithLivingController_AnvilForgeVfx_UsesAdditiveSoftGlowTextures_WithZeroHardSquares()
        {
            var heroGo = new GameObject("TestHero");
            var anvilGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            anvilGo.name = "TestAnvil";
            anvilGo.transform.position = new Vector3(0f, 0.46f, 0f);
            anvilGo.transform.localScale = new Vector3(0.70f, 0.92f, 0.55f);
            var dwarfGo = new GameObject("TestDwarf");

            try
            {
                var ctrl = dwarfGo.AddComponent<DwarfBlacksmithLivingController>();
                ctrl.Configure(heroGo.transform, anvilGo.transform, counterTransform: null, isInMotherShip: true);

                Assert.IsTrue(ctrl.HasAnvilForgeVfx, "Bigorna deve criar o VFX vivo de forja.");
                Assert.IsNotNull(ctrl.AnvilAmbientSparks, "PS_ForgeEmbersAmbient deve existir.");
                Assert.IsNotNull(ctrl.AnvilHeatGlow, "PS_ForgeHeatHazeGlow deve existir.");
                Assert.IsNotNull(ctrl.AnvilBurstSparks, "PS_ForgeHammerBurst deve existir.");

                // Verifica cada camada: material transparente/aditivo + textura radial suave sem bordas quadradas!
                var systems = new[] { ctrl.AnvilAmbientSparks, ctrl.AnvilHeatGlow, ctrl.AnvilBurstSparks };
                for (int i = 0; i < systems.Length; i++)
                {
                    var ps = systems[i];
                    var rend = ps.GetComponent<ParticleSystemRenderer>();
                    Assert.IsNotNull(rend);
                    Assert.IsNotNull(rend.sharedMaterial, $"{ps.name} precisa de material atribuído.");
                    Assert.GreaterOrEqual(rend.sharedMaterial.renderQueue, 3000,
                        $"{ps.name} deve renderizar em fila Transparent/Additive (>= 3000), nunca Opaque.");

                    var tex = rend.sharedMaterial.mainTexture as Texture2D;
                    Assert.IsNotNull(tex, $"{ps.name} deve usar textura radial/faísca suave (nunca quad sem textura!).");

                    Color corner = tex.GetPixel(0, 0);
                    Color center = tex.GetPixel(tex.width / 2, tex.height / 2);
                    Assert.Less(corner.r, 0.02f, $"{ps.name} não pode ter RGB aceso nos cantos (evita quadrados).");
                    Assert.Less(corner.a, 0.02f, $"{ps.name} não pode ter alfa nos cantos (evita quadrados).");
                    Assert.Greater(center.r, 0.70f, $"{ps.name} deve ter núcleo incandescente brilhante no centro.");
                    Assert.Greater(center.a, 0.70f, $"{ps.name} deve ter alfa cheio no centro.");
                }

                // Brasas ambiente: cone apontado para cima + turbulência orgânica + redução de tamanho ao morrer
                Assert.AreEqual(ParticleSystemShapeType.Cone, ctrl.AnvilAmbientSparks.shape.shapeType);
                Assert.IsTrue(ctrl.AnvilAmbientSparks.noise.enabled, "Brasas da bigorna devem ter turbulência orgânica (Noise).");
                Assert.IsTrue(ctrl.AnvilAmbientSparks.sizeOverLifetime.enabled, "Brasas devem diminuir até desaparecer.");
                Assert.IsTrue(ctrl.AnvilAmbientSparks.colorOverLifetime.enabled);

                // Explosão de martelada: faíscas metálicas esticadas pela velocidade (Stretched Billboard)
                var burstRend = ctrl.AnvilBurstSparks.GetComponent<ParticleSystemRenderer>();
                Assert.AreEqual(ParticleSystemRenderMode.Stretch, burstRend.renderMode,
                    "Faíscas de martelada devem usar Stretched Billboard para parecer metal incandescente real.");

                Assert.DoesNotThrow(() => ctrl.TriggerForgeWorkBurst(isMajorSuccess: true));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(dwarfGo);
                UnityEngine.Object.DestroyImmediate(anvilGo);
                UnityEngine.Object.DestroyImmediate(heroGo);
            }
        }

        [Test]
        public void KitchenCookingSystem_UnifiedCatalog_BatchCook_CookAndServe_AndAntiExploitPantry()
        {
            var recipes = KitchenCookingSystem.GetAllRecipes();
            Assert.AreEqual(20, recipes.Count, "Cozinha unificada deve expor todas as 20 receitas oficiais (7 pratos de buff + 3 banquetes + 10 bebidas artesanais/especiais).");
            Assert.AreEqual(7, KitchenCookingSystem.GetFilteredRecipes(KitchenRecipeCategory.CombatBuff, null).Count);
            Assert.AreEqual(3, KitchenCookingSystem.GetFilteredRecipes(KitchenRecipeCategory.SpecialBanquet, null).Count);
            Assert.AreEqual(10, KitchenCookingSystem.GetFilteredRecipes(KitchenRecipeCategory.Beverage, null).Count);

            var offers = KitchenCookingSystem.GetPantryOffers();
            Assert.GreaterOrEqual(offers.Count, 9, "Despensa deve oferecer todos os ingredientes culinários crus.");

            // Anti-exploit: custo de comprar os ingredientes crus na Despensa sempre excede o preço de venda (50%) do prato
            foreach (var info in recipes)
            {
                int rawBuyCost = 0;
                foreach (var ing in info.Recipe.Ingredients)
                {
                    var offer = KitchenCookingSystem.GetPantryOffer(ing.ItemId);
                    Assert.IsNotNull(offer, $"Ingrediente {ing.ItemId} da receita {info.Recipe.RecipeId} deve estar na Despensa.");
                    rawBuyCost += offer.UnitPriceSovereigns * ing.Quantity;
                }
                int maxSellValue = (int)System.Math.Ceiling(info.ResultDef.BasePrice * 0.65f);
                Assert.Greater(rawBuyCost, maxSellValue,
                    $"Receita {info.Recipe.RecipeId} não pode gerar exploit de ouro pela Despensa ({rawBuyCost} vs venda {maxSellValue}).");
            }

            var session = new GameSession(9201);
            session.Inventory.MaxSlots = 64;
            session.Inventory.Gold = 5000;
            var hero = session.PlayerSquad[0];

            // Compra ingredientes na Despensa
            int goldBefore = session.Inventory.Gold;
            Assert.IsTrue(session.BuyKitchenIngredient("crop_turnip", 10).Ok);
            Assert.IsTrue(session.BuyKitchenIngredient("res_organic", 6).Ok);
            Assert.IsTrue(session.BuyKitchenIngredient("prod_milk", 4).Ok);
            Assert.Less(session.Inventory.Gold, goldBefore);
            Assert.GreaterOrEqual(session.Inventory.GetCount("crop_turnip"), 10);

            // Cozinha em lote na Nave-Mãe (Deck 3)
            int maxSteaks = KitchenCookingSystem.GetMaxCookableQuantity("cook_atk_steak", session.Inventory, 1, KitchenLocation.MotherShipGalley);
            Assert.GreaterOrEqual(maxSteaks, 3);
            var batchRes = session.CookKitchenRecipe("cook_atk_steak", 3, KitchenLocation.MotherShipGalley);
            Assert.IsTrue(batchRes.Ok, batchRes.Message);
            Assert.GreaterOrEqual(session.Inventory.GetCount("food_atk_steak"), 3);

            // Banquete Especial funciona de forma idêntica na Nave-Mãe e na Base Planetária
            var shipSpecial = session.CookKitchenRecipe("cook_special_tupa_feast", 1, KitchenLocation.MotherShipGalley);
            Assert.IsTrue(shipSpecial.Ok, shipSpecial.Message);
            var baseSpecial = session.CookKitchenRecipe("cook_special_tupa_feast", 1, KitchenLocation.PlanetaryBase);
            Assert.IsTrue(baseSpecial.Ok, baseSpecial.Message);
            Assert.GreaterOrEqual(session.Inventory.GetCount("food_special_tupa_feast"), 2);

            // Cozinhar e Servir aplica buff real e impede desperdício se o buff já estiver ativo
            Assert.IsTrue(session.BuyKitchenIngredient("crop_solarpepper", 6).Ok);
            int spdBefore = hero.EffectiveSpeed;
            int peppersBefore = session.Inventory.GetCount("crop_solarpepper");
            var serve1 = session.CookAndServeKitchenRecipe("cook_spd_pepper", hero.UnitId, KitchenLocation.PlanetaryBase);
            Assert.IsTrue(serve1.Ok, serve1.Message);
            Assert.Greater(hero.EffectiveSpeed, spdBefore, "Comida servida pela Cozinha deve aplicar bônus real de atributo.");
            Assert.AreEqual(peppersBefore - 2, session.Inventory.GetCount("crop_solarpepper"));

            int peppersAfterFirst = session.Inventory.GetCount("crop_solarpepper");
            var serveDuplicate = session.CookAndServeKitchenRecipe("cook_spd_pepper", hero.UnitId, KitchenLocation.MotherShipGalley);
            Assert.IsFalse(serveDuplicate.Ok, "Não deve desperdiçar ingredientes se o herói já está sob o mesmo buff de comida.");
            Assert.AreEqual(peppersAfterFirst, session.Inventory.GetCount("crop_solarpepper"));
        }

        [Test]
        public void MotherShipRuntime_Deck3DiningBanterRemoved_AndKitchenCounterOpensUnifiedKitchenModal()
        {
            var session = new GameSession(9202);
            session.Inventory.Gold = 2000;

            var ctrlGo = new GameObject("MotherShipKitchenTestHost");
            var camGo = new GameObject("MotherShipKitchenTestCamera");
            var cam = camGo.AddComponent<Camera>();
            var ctrl = ctrlGo.AddComponent<MotherShipInteriorRuntimeController>();
            ctrl.ShipCamera = cam;

            try
            {
                session.EnterMotherShipDeck(MotherShipDeckLevel.Level3_CrewQuarters);
                Assert.DoesNotThrow(() => ctrl.InitializeMotherShipRuntime(session, createHud: true));

                // Posiciona o herói exatamente onde ficava a antiga Mesa de Refeições (Conversas & Banters)
                var diningSocket = MotherShipInteriorGridData.GetAllSockets().Find(s => s.SocketId == "Socket_L3_BanterDiningTable");
                Assert.IsNotNull(diningSocket);
                Assert.IsNotNull(ctrl.HeroTransform);
                ctrl.HeroTransform.position = new Vector3(diningSocket.X, ctrl.CurrentHeroGroundY, diningSocket.Z);

                var checkNearest = typeof(MotherShipInteriorRuntimeController).GetMethod(
                    "CheckNearestInteraction",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.IsNotNull(checkNearest);
                checkNearest.Invoke(ctrl, new object[] { false });

                Assert.AreNotEqual("Socket_L3_BanterDiningTable", ctrl.ActiveNearestInteractableId,
                    "O interagível antigo de Conversas & Banters da Mesa de Refeições deve ter sido removido.");
                Assert.AreEqual("Socket_L3_KitchenCounter", ctrl.ActiveNearestInteractableId,
                    "A área da mesa/balcão no Deck 3 deve apontar diretamente para a Cozinha unificada.");

                bool triggered = false;
                Assert.DoesNotThrow(() => triggered = ctrl.TryInteractNearestForTest(),
                    "Pressionar [F] na Cozinha deve abrir o modal unificado sem AssertionException de UIDocument aninhado.");
                Assert.IsTrue(triggered, "Interação [F] na Cozinha deve disparar o modal unificado.");
                Assert.IsTrue(ctrl.IsKitchenModalOpen, "Modal da Cozinha deve estar aberto após pressionar [F].");
                Assert.IsFalse(ctrl.IsShipInfoModalOpen, "Não deve abrir diálogo/conversa da tripulação na Cozinha.");

                var kitchenView = ctrlGo.GetComponent<KitchenCookingModalView>();
                Assert.IsNotNull(kitchenView);
                Assert.AreEqual(KitchenLocation.MotherShipGalley, kitchenView.CurrentLocation);
                Assert.AreEqual(KitchenCookingModalView.ModalSortingOrder, kitchenView.CurrentSortingOrder,
                    "Modal da Cozinha deve renderizar no UIDocument dedicado Full Screen acima de todos os HUDs/rádio (sortingOrder 9955).");
                Assert.NotNull(kitchenView.RootBackdrop);
                Assert.AreEqual(UnityEngine.UIElements.Length.Percent(100), kitchenView.RootBackdrop.style.width.value,
                    "Backdrop da Cozinha deve ocupar 100% da largura da tela.");
                Assert.AreEqual(UnityEngine.UIElements.Length.Percent(100), kitchenView.RootBackdrop.style.height.value,
                    "Backdrop da Cozinha deve ocupar 100% da altura da tela.");
                Assert.NotNull(kitchenView.RootBackdrop.Q<UnityEngine.UIElements.VisualElement>("KitchenDishArtFrame"),
                    "Vitrine ampliada do prato (KitchenDishArtFrame) deve existir no modal da Cozinha.");
                Assert.IsNotNull(Resources.Load<UnityEngine.UIElements.StyleSheet>(KitchenCookingModalView.StyleSheetResourcePath),
                    "Stylesheet KitchenCookingModal.uss deve existir em Resources/UI/.");
                Assert.IsNotNull(Resources.Load<Texture2D>(KitchenCookingModalView.BgGalleyArtPath),
                    "Arte de fundo AAA da Cozinha (kitchen_bg_cosmic_galley) deve existir em Resources/Textures/UI/Kitchen/.");
                Assert.IsNotNull(Resources.Load<Texture2D>(KitchenCookingModalView.ResultSuccessArtPath),
                    "Moldura AAA de Sucesso Culinário deve existir em Resources/Textures/UI/Kitchen/.");
                Assert.IsNotNull(Resources.Load<Texture2D>(KitchenCookingModalView.ResultGreatSuccessArtPath),
                    "Moldura AAA de Grande Sucesso Culinário deve existir em Resources/Textures/UI/Kitchen/.");
                Assert.IsNotNull(Resources.Load<Texture2D>(KitchenCookingModalView.ResultFailArtPath),
                    "Moldura AAA de Falha Culinária deve existir em Resources/Textures/UI/Kitchen/.");
                Assert.IsNotNull(Resources.Load<Texture2D>(KitchenCookingModalView.ResultCulinaryAuraArtPath),
                    "Aura volumétrica AAA Verdinho/Laranja/Vermelho (vfx_kitchen_aura_culinary) deve existir em Resources/Textures/UI/Kitchen/.");

                var steakInfo = KitchenCookingSystem.GetRecipe("cook_atk_steak");
                Assert.IsNotNull(steakInfo);
                var mockGreat = new KitchenCookResult(
                    ok: true,
                    cookedCount: 1,
                    resultItemId: steakInfo.ResultDef.Id,
                    resultName: steakInfo.ResultDef.Name,
                    message: "GRANDE SUCESSO!",
                    outcome: KitchenCookOutcome.GreatSuccess,
                    attemptedCount: 1,
                    normalProducedCount: 0,
                    superiorProducedCount: 1,
                    failedCount: 0,
                    superiorItemId: steakInfo.SuperiorResultDef.Id,
                    superiorItemName: steakInfo.SuperiorResultDef.Name);
                Assert.DoesNotThrow(() => kitchenView.ShowCookResultModal(mockGreat, steakInfo));
                Assert.IsTrue(kitchenView.IsResultModalOpen);
                Assert.IsTrue(kitchenView.HasResultParticleBackdropBuilt, "Modal de resultado da Cozinha deve usar o novo campo de partículas AAA Verdinho/Laranja/Vermelho.");
                Assert.AreEqual(76, kitchenView.ResultParticleCount);
                Assert.AreEqual(KitchenCookOutcome.GreatSuccess, kitchenView.LastResultOutcome);
                kitchenView.RequestClose();
                Assert.IsFalse(kitchenView.IsResultModalOpen, "ESC/RequestClose com modal de resultado aberto deve fechar apenas o resultado.");
                Assert.IsTrue(kitchenView.IsOpen, "A Cozinha deve permanecer aberta ao fechar o modal de resultado.");

                ctrl.CloseKitchenCookingModal();
                Assert.IsFalse(ctrl.IsKitchenModalOpen);
            }
            finally
            {
                var standaloneDoc = GameObject.Find("KitchenCookingModal_UIDoc");
                if (standaloneDoc != null) UnityEngine.Object.DestroyImmediate(standaloneDoc);
                var elevDoc = GameObject.Find("MotherShipElevatorModal_UIDoc");
                if (elevDoc != null) UnityEngine.Object.DestroyImmediate(elevDoc);
                UnityEngine.Object.DestroyImmediate(ctrlGo);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void KitchenCookingSystem_QualityOutcomes_FailureSuccessAndGreatSuccessSuperiorFood()
        {
            var recipes = KitchenCookingSystem.GetAllRecipes();
            Assert.AreEqual(20, recipes.Count);
            foreach (var info in recipes)
            {
                Assert.IsNotNull(info.SuperiorResultDef, $"Receita {info.Recipe.RecipeId} deve possuir versão Superior ★ registrada no ItemCatalog.");
                Assert.IsTrue(info.SuperiorResultDef.IsSuperiorQuality);
                Assert.Greater((int)info.SuperiorResultDef.RarityTier, (int)info.ResultDef.RarityTier,
                    $"Alimento Superior de {info.ResultDef.Id} deve subir pelo menos 1 grau de raridade.");
                Assert.Greater(info.SuperiorResultDef.BuffDurationSeconds, info.ResultDef.BuffDurationSeconds);
                Assert.GreaterOrEqual(info.SuperiorResultDef.HealHp, info.ResultDef.HealHp);
            }

            var session = new GameSession(9205);
            session.Inventory.MaxSlots = 64;
            session.Inventory.Gold = 5000;
            var hero = session.PlayerSquad[0];

            Assert.IsTrue(session.BuyKitchenIngredient("crop_turnip", 12).Ok);
            Assert.IsTrue(session.BuyKitchenIngredient("res_organic", 12).Ok);

            // 1) Falha (roll 0.01f < failChance): ingredientes consumidos, 0 pratos gerados, IsQualityFailure = true
            int turnipsBeforeFail = session.Inventory.GetCount("crop_turnip");
            var failRes = session.CookKitchenRecipeDetailed("cook_atk_steak", 1, KitchenLocation.MotherShipGalley, () => 0.01f);
            Assert.IsFalse(failRes.Ok);
            Assert.IsTrue(failRes.IsQualityFailure);
            Assert.AreEqual(KitchenCookOutcome.Failure, failRes.Outcome);
            Assert.AreEqual(1, failRes.FailedCount);
            Assert.AreEqual(0, failRes.CookedCount);
            Assert.Less(session.Inventory.GetCount("crop_turnip"), turnipsBeforeFail);

            // 2) Sucesso Padrão (roll 0.50f): gera alimento padrão
            var okRes = session.CookKitchenRecipeDetailed("cook_atk_steak", 1, KitchenLocation.MotherShipGalley, () => 0.50f);
            Assert.IsTrue(okRes.Ok);
            Assert.AreEqual(KitchenCookOutcome.Success, okRes.Outcome);
            Assert.AreEqual(1, okRes.NormalProducedCount);
            Assert.AreEqual(0, okRes.SuperiorProducedCount);
            Assert.AreEqual(1, session.Inventory.GetCount("food_atk_steak"));

            // 3) GRANDE SUCESSO (roll 0.99f): gera alimento de NÍVEL SUPERIOR (*_superior)
            var greatRes = session.CookKitchenRecipeDetailed("cook_atk_steak", 1, KitchenLocation.MotherShipGalley, () => 0.99f);
            Assert.IsTrue(greatRes.Ok);
            Assert.AreEqual(KitchenCookOutcome.GreatSuccess, greatRes.Outcome);
            Assert.AreEqual(1, greatRes.SuperiorProducedCount);
            Assert.AreEqual("food_atk_steak_superior", greatRes.SuperiorItemId);
            Assert.AreEqual(1, session.Inventory.GetCount("food_atk_steak_superior"));

            // 4) Servir o prato Padrão e depois fazer UPGRADE direto para o Superior ★ na mesma família!
            int atkBase = hero.EffectiveAtk;
            Assert.IsTrue(session.EatFoodBuff(hero.UnitId, "food_atk_steak").Ok);
            int atkWithNormal = hero.EffectiveAtk;
            Assert.Greater(atkWithNormal, atkBase);

            Assert.IsTrue(session.EatFoodBuff(hero.UnitId, "food_atk_steak_superior").Ok,
                "Comer a versão Superior ★ deve atualizar o buff normal da mesma comida.");
            Assert.Greater(hero.EffectiveAtk, atkWithNormal,
                "O alimento de Nível Superior ★ gerado no Grande Sucesso deve conceder bônus estritamente maior que o padrão.");

            // 5) CookAndServeWithOutcome com Grande Sucesso serve diretamente o Superior ★ ao herói!
            Assert.IsTrue(session.BuyKitchenIngredient("crop_solarpepper", 6).Ok);
            int spdBefore = hero.EffectiveSpeed;
            var serveGreat = session.CookAndServeKitchenRecipeDetailed("cook_spd_pepper", hero.UnitId, KitchenLocation.PlanetaryBase, () => 0.99f);
            Assert.IsTrue(serveGreat.Ok);
            Assert.AreEqual(KitchenCookOutcome.GreatSuccess, serveGreat.Outcome);
            Assert.IsTrue(serveGreat.ServedWasSuperior);
            Assert.AreEqual("food_spd_pepper_superior", serveGreat.ServedItemId);
            var supPepper = ItemCatalog.Get("food_spd_pepper_superior");
            Assert.AreEqual(spdBefore + supPepper.BuffSpeed, hero.EffectiveSpeed);
        }

        [Test]
        public void DreamSleepPrelude_AllSevenLanguagesAndEntryDetection_WorkCleanly()
        {
            Assert.IsTrue(DreamSleepPreludeOverlay.IsDreamEntryMap("dream_errante"));
            Assert.IsTrue(DreamSleepPreludeOverlay.IsDreamEntryMap("dream_lucido"));
            Assert.IsTrue(DreamSleepPreludeOverlay.IsDreamEntryMap("dream_pesadelo"));
            Assert.IsFalse(DreamSleepPreludeOverlay.IsDreamEntryMap("dream_wake"),
                "Acordar do sonho não deve exibir o prelúdio 'Dormindo'.");
            Assert.IsFalse(DreamSleepPreludeOverlay.IsDreamEntryMap("mothership_hub"));
            Assert.IsFalse(DreamSleepPreludeOverlay.IsDreamEntryMap("planet_vael_mora"));

            Assert.IsNotNull(Resources.Load<UnityEngine.UIElements.StyleSheet>(DreamSleepPreludeOverlay.StyleSheetResourcePath),
                "Stylesheet DreamSleepPrelude.uss deve existir em Resources/UI/.");

            var host = new GameObject("DreamSleepPreludeTestHost");
            try
            {
                var overlay = host.AddComponent<DreamSleepPreludeOverlay>();
                GameLanguage[] all7 =
                {
                    GameLanguage.BR, GameLanguage.EN, GameLanguage.PT,
                    GameLanguage.FR, GameLanguage.AL, GameLanguage.CH, GameLanguage.AR
                };

                foreach (var lang in all7)
                {
                    string expectedTitle = LocalizationCatalog.GetDreamSleepingTitle(lang);
                    string expectedSub = LocalizationCatalog.GetDreamSleepingSubtitle(lang);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(expectedTitle), $"Título vazio para {lang}");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(expectedSub), $"Subtítulo vazio para {lang}");
                    Assert.DoesNotThrow(() => overlay.ApplyLocalizedContent(lang));
                    Assert.AreEqual(expectedTitle, overlay.LastDisplayedTitle);
                    Assert.AreEqual(expectedSub, overlay.LastDisplayedSubtitle);
                }

                Assert.AreEqual("Dormindo", LocalizationCatalog.GetDreamSleepingTitle(GameLanguage.BR));
                Assert.AreEqual("Sleeping", LocalizationCatalog.GetDreamSleepingTitle(GameLanguage.EN));
                Assert.AreEqual("A dormir", LocalizationCatalog.GetDreamSleepingTitle(GameLanguage.PT));
                Assert.AreEqual("En sommeil", LocalizationCatalog.GetDreamSleepingTitle(GameLanguage.FR));
                Assert.AreEqual("Schlafend", LocalizationCatalog.GetDreamSleepingTitle(GameLanguage.AL));
                Assert.AreEqual("沉睡中", LocalizationCatalog.GetDreamSleepingTitle(GameLanguage.CH));
                Assert.AreEqual("نائم", LocalizationCatalog.GetDreamSleepingTitle(GameLanguage.AR));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void MotherShipRuntime_Deck3CrewCabins_RestDirectlyWith100PercentHpMp_AndZeroDialogueModal()
        {
            var camGo = new GameObject("TestShipDirectCabinCam");
            var cam = camGo.AddComponent<Camera>();
            var ctrlGo = new GameObject("TestShipDirectCabinCtrl");
            var ctrl = ctrlGo.AddComponent<MotherShipInteriorRuntimeController>();
            ctrl.ShipCamera = cam;

            try
            {
                var session = new GameSession(9401);
                session.EnterMotherShipDeck(MotherShipDeckLevel.Level3_CrewQuarters);
                Assert.Greater(session.PlayerSquad.Count, 0);
                for (int i = 0; i < session.PlayerSquad.Count; i++)
                {
                    session.PlayerSquad[i].CurrentHp = 1;
                    session.PlayerSquad[i].CurrentMp = 0;
                }

                Assert.DoesNotThrow(() => ctrl.InitializeMotherShipRuntime(session, createHud: true));

                // 1. Garante que o modal legado de Comunicação Interna / Canal da Tripulação não existe mais
                Assert.IsNull(GameObject.Find("CrewDialogueOverlay"),
                    "O modal legado CrewDialogueOverlay (Comunicação Interna) deve ter sido completamente removido.");
                Assert.IsNull(typeof(MotherShipQuantumAndCommsModal).GetMethod("OpenDialogue"),
                    "O modo OpenDialogue (Comunicação Interna · Canal da Tripulação) deve ter sido removido.");

                // 2. Posiciona o herói diante das Cabines da Tripulação (Deck 3) e interage com [F]
                var cabinsSocket = MotherShipInteriorGridData.GetAllSockets().Find(s => s.SocketId == "Socket_L3_KorrAndLegendariesCabins");
                Assert.IsNotNull(cabinsSocket, "Socket_L3_KorrAndLegendariesCabins deve existir no Deck 3.");
                Assert.IsNotNull(ctrl.HeroTransform);
                ctrl.HeroTransform.position = new Vector3(cabinsSocket.X + 0.85f, ctrl.CurrentHeroGroundY, cabinsSocket.Z);

                bool interacted = false;
                Assert.DoesNotThrow(() => interacted = ctrl.TryInteractNearestForTest(),
                    "Interagir [F] nas Cabines não pode lançar erro após a remoção do sistema de conversa.");
                Assert.IsTrue(interacted, "Pressionar [F] nas Cabines deve executar o descanso direto.");
                Assert.AreEqual("Socket_L3_KorrAndLegendariesCabins", ctrl.ActiveNearestInteractableId);

                // 3. Restaura 100% HP/MP de todo o grupo, NÃO abre nenhuma tela de conversa e exibe aviso discreto
                for (int i = 0; i < session.PlayerSquad.Count; i++)
                {
                    Assert.AreEqual(session.PlayerSquad[i].MaxHp, session.PlayerSquad[i].CurrentHp,
                        $"Descanso direto nas Cabines deve restaurar 100% HP do membro {i}.");
                    Assert.AreEqual(session.PlayerSquad[i].MaxMp, session.PlayerSquad[i].CurrentMp,
                        $"Descanso direto nas Cabines deve restaurar 100% MP do membro {i}.");
                }
                Assert.IsTrue(ctrl.LastCabinRestCompletedDirect);
                Assert.IsFalse(ctrl.IsShipInfoModalOpen, "Cabines NUNCA devem abrir tela de conversa/diálogo.");
                Assert.IsFalse(ctrl.IsElevatorModalOpen);
                Assert.IsFalse(ctrl.IsKitchenModalOpen);
                Assert.AreEqual("HP/MP 100% restaurados", ctrl.LastToastMessage,
                    "Aviso discreto de restauração direta deve ser exibido após descansar nas Cabines.");

                // 4. Integridade: Teletransporte Quântico continua funcionando sem nenhuma referência quebrada
                var elevSocket = MotherShipInteriorGridData.GetAllSockets().Find(s => s.SocketId == "Socket_L3_Elevator");
                Assert.IsNotNull(elevSocket);
                ctrl.HeroTransform.position = new Vector3(elevSocket.X, ctrl.CurrentHeroGroundY, elevSocket.Z);
                Assert.DoesNotThrow(() => ctrl.TryInteractNearestForTest(),
                    "Teletransporte Quântico deve continuar operando normalmente sem referências quebradas.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(ctrlGo);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void CrystalDust_LevelsUpWeapons_DirectlyInSession_InForge_AndBlocksWhenInsufficient()
        {
            var session = new GameSession();
            string weaponId = "w2m_t1_machado_orbital";
            session.Inventory.AddItem(weaponId, 1);
            if (session.PlayerSquad.Count > 0)
                session.PlayerSquad[0].EquippedWeaponId = weaponId;

            // 1. Pó de Estrela inicial (50) permite evoluir diretamente arma T1 de +0 -> +1 (custa 35 Pó de Estrela)
            int costLv1 = BlacksmithEnchantAndDismantleSystem.GetCrystalDustCostToLevelUpWeapon(session.WeaponEnchants, weaponId);
            Assert.AreEqual(35, costLv1, "Arma T1 (+0 -> +1, 350 XP) deve custar 35 Pó de Estrela.");
            Assert.GreaterOrEqual(session.CrystalDust, costLv1);

            int dustStart = session.CrystalDust;
            var up1 = session.TryLevelUpWeaponWithCrystalDust(weaponId);
            Assert.IsTrue(up1.Ok, up1.Message);
            Assert.AreEqual(1, up1.NewLevel);
            Assert.AreEqual(costLv1, up1.CrystalDustSpent);
            Assert.AreEqual(dustStart - costLv1, session.CrystalDust);
            Assert.AreEqual(1, session.WeaponEnchants.GetEnhanceLevel(weaponId));
            Assert.AreEqual(1, session.WeaponEnchants.GetTypeMasteryLevel(BlacksmithEnchantAndDismantleSystem.ResolveWeaponKind(weaponId)));

            // 2. Com Pó de Estrela insuficiente para +2 (15 < 88), evolução direta bloqueia sem gastar
            int dustBeforeFail = session.CrystalDust;
            var failInsufficient = session.TryLevelUpWeaponWithCrystalDust(weaponId);
            Assert.IsFalse(failInsufficient.Ok);
            StringAssert.Contains("Pó de Estrela insuficiente", failInsufficient.Message);
            Assert.AreEqual(dustBeforeFail, session.CrystalDust);

            // 3. Infusão parcial de Pó de Estrela converte em XP e reduz o custo restante para o próximo nível
            int costLv2Full = BlacksmithEnchantAndDismantleSystem.GetCrystalDustCostToLevelUpWeapon(session.WeaponEnchants, weaponId);
            var infuseRes = session.TryInfuseCrystalDustToWeapon(weaponId, 10);
            Assert.IsTrue(infuseRes.Ok, infuseRes.Message);
            Assert.AreEqual(10, infuseRes.CrystalDustSpent);
            Assert.AreEqual(100, session.WeaponEnchants.GetOrCreate(weaponId).CurrentXp);
            int costLv2AfterInfuse = BlacksmithEnchantAndDismantleSystem.GetCrystalDustCostToLevelUpWeapon(session.WeaponEnchants, weaponId);
            Assert.Less(costLv2AfterInfuse, costLv2Full, "Infundir Pó de Estrela reduz o custo restante para subir de nível.");

            // 4. Com Pó suficiente, sobe +1 -> +2 e libera a 1ª Runa!
            session.CrystalDust = 500;
            var up2 = session.TryLevelUpWeaponWithCrystalDust(weaponId);
            Assert.IsTrue(up2.Ok, up2.Message);
            Assert.AreEqual(2, up2.NewLevel);
            Assert.AreEqual(1, up2.UnlockedRuneSlots, "Subir arma para +2 via Pó de Estrela deve liberar o 1º Slot de Runa.");

            // 5. Forja do Anão bloqueia quando Pó de Estrela == 0 e consome Pó de Estrela quando suficiente
            session.KoorDwarfMerchant.RelocateToShipEngineRoomAfterRescue();
            session.Inventory.Gold = 50000;
            session.ResourceMine.Metals = 500;
            session.ResourceMine.Minerals = 500;
            var forgeCostLv3 = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost(weaponId, 2);
            session.WeaponEnchants.GetOrCreate(weaponId).CurrentXp = forgeCostLv3.XpRequired;

            session.CrystalDust = 0;
            var forgeNoDust = session.TryEnhanceWeaponAtBlacksmith(weaponId, forcedSuccessRoll: 0.05);
            Assert.IsFalse(forgeNoDust.Ok);
            StringAssert.Contains("Pó de Estrela insuficiente", forgeNoDust.Message);

            session.CrystalDust = 500;
            var forgeWithDust = session.TryEnhanceWeaponAtBlacksmith(weaponId, forcedSuccessRoll: 0.05);
            Assert.IsTrue(forgeWithDust.Ok, forgeWithDust.Message);
            Assert.AreEqual(3, forgeWithDust.NewLevel);
            Assert.AreEqual(forgeCostLv3.CrystalDustCost, forgeWithDust.CrystalDustSpent);
            Assert.AreEqual(500 - forgeCostLv3.CrystalDustCost, session.CrystalDust);

            // 6. Modal da Forja exibe fluxo unificado AAA (Probabilidade + 4 materiais incluindo Pó de Estrela) e API de Pó continua funcional
            var go = new GameObject("TestCrystalDustForgeModal");
            try
            {
                var ui = go.AddComponent<UIThemeAndPanelManager>();
                var fb = go.AddComponent<CombatFloatingFeedbackController>();
                fb.Initialize(ui);
                var modal = go.AddComponent<DwarfMerchantAndBlacksmithModal>();
                session.CrystalDust = 1000;
                modal.Initialize(ui, session, fb);
                modal.Open(DwarfModalView.BlacksmithForge);

                Assert.IsNotNull(ui.Root.Q<VisualElement>("BlacksmithEnchantChanceHeader"), "Forja deve exibir cabeçalho de Probabilidade de Sucesso.");
                Assert.IsNotNull(ui.Root.Q<Button>("btn_forge_upgrade"), "Forja deve exibir botão unificado ENCANTAR ARMA.");
                Assert.AreEqual(4, ui.Root.Query<VisualElement>("forge_resource_req_icon_box").ToList().Count, "Forja deve exibir os 4 itens necessários.");

                var directModalRes = modal.ExecuteForgeCrystalDustLevelUp();
                Assert.IsNotNull(directModalRes);
                Assert.IsTrue(directModalRes.Ok, directModalRes.Message);
                Assert.AreEqual(4, session.WeaponEnchants.GetEnhanceLevel(weaponId));
                Assert.AreEqual(2, directModalRes.UnlockedRuneSlotIndex, "+4 deve liberar o 2º Slot de Runa.");
                Assert.Less(session.CrystalDust, 1000);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void BlacksmithSimplifiedAaaEnchant_ZeroXpGate_FervorPity_AndRichUnlockDeltas()
        {
            var state = new WeaponEnchantProgressState();
            var inv = new InventorySystem(200f) { Gold = 500000 };
            int metals = 5000;
            int minerals = 5000;
            int dust = 5000;
            const string weaponId = "w2m_t1_machado_orbital";

            // 1. ZERO bloqueio de XP: arma com 0 XP encanta direto para +1 e +2 (desbloqueando 1ª Runa + Aura 3D Ciano)
            var rec = state.GetOrCreate(weaponId);
            rec.CurrentXp = 0;

            var up1 = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(
                state, inv, ref metals, ref minerals, ref dust, weaponId, new System.Random(1), forcedSuccessRoll: 0.25);
            Assert.IsTrue(up1.Ok, up1.Message);
            Assert.AreEqual(1, up1.NewLevel);
            Assert.Greater(up1.NewEffectiveAtk, up1.PreviousEffectiveAtk);
            Assert.Greater(up1.NewDamageBonusPct, up1.PreviousDamageBonusPct);
            Assert.AreEqual(0, up1.UnlockedRuneSlotIndex);
            Assert.IsTrue(string.IsNullOrEmpty(up1.UnlockedAuraLabel));

            var up2 = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(
                state, inv, ref metals, ref minerals, ref dust, weaponId, new System.Random(1), forcedSuccessRoll: 0.25);
            Assert.IsTrue(up2.Ok, up2.Message);
            Assert.AreEqual(2, up2.NewLevel);
            Assert.AreEqual(1, up2.UnlockedRuneSlotIndex, "+2 deve indicar 1º Slot de Runa liberado.");
            StringAssert.Contains("Aura Desperta 3D", up2.UnlockedAuraLabel, "+2 deve indicar desbloqueio da Aura Desperta 3D.");
            Assert.AreEqual(2, up2.NewTypeMasteryLevel);

            // 2. Fervor da Bigorna (+10% por falha consecutiva até 100% garantido): em +5 -> +6 (base 85%, protegido)
            rec.EnhanceLevel = 5;
            rec.ConsecutiveFails = 0;
            var costLv6 = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost(weaponId, 5);
            StringAssert.Contains("NÍVEL PROTEGIDO", BlacksmithEnchantAndDismantleSystem.GetRiskSummaryLabel(costLv6, 0));

            // 1ª falha: 85% base, rola 0.90 -> falha sem regressão, Fervor vai para +10% (próxima chance = 95%)
            var fail1 = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(
                state, inv, ref metals, ref minerals, ref dust, weaponId, new System.Random(1), forcedSuccessRoll: 0.90);
            Assert.IsFalse(fail1.Ok);
            Assert.AreEqual(BlacksmithUpgradeOutcomeKind.FailedNoDrop, fail1.Outcome);
            Assert.AreEqual(5, fail1.NewLevel, "+5 -> +6 é protegido e não pode regredir.");
            Assert.AreEqual(1, rec.ConsecutiveFails);
            Assert.AreEqual(0.10f, fail1.NextFervorBonusPct, 0.0001f);
            Assert.AreEqual(0.95f, BlacksmithEnchantAndDismantleSystem.GetEffectiveSuccessChance(costLv6.SuccessChance, rec.ConsecutiveFails), 0.0001f);

            // 2ª falha: 95% efetiva, rola 0.97 -> falha sem regressão, Fervor vai para +20% -> próxima chance = 100% GARANTIDO!
            var fail2 = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(
                state, inv, ref metals, ref minerals, ref dust, weaponId, new System.Random(1), forcedSuccessRoll: 0.97);
            Assert.IsFalse(fail2.Ok);
            Assert.AreEqual(2, rec.ConsecutiveFails);
            Assert.AreEqual(0.20f, fail2.NextFervorBonusPct, 0.0001f);
            Assert.AreEqual(1.00f, BlacksmithEnchantAndDismantleSystem.GetEffectiveSuccessChance(costLv6.SuccessChance, rec.ConsecutiveFails), 0.0001f);
            StringAssert.Contains("100% GARANTIDO", BlacksmithEnchantAndDismantleSystem.GetRiskSummaryLabel(costLv6, rec.ConsecutiveFails));

            // 3ª tentativa: 100% garantida pelo Fervor mesmo com roll alto (0.99) -> sucesso, 3ª Runa liberada e Fervor zera!
            var okPity = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(
                state, inv, ref metals, ref minerals, ref dust, weaponId, new System.Random(1), forcedSuccessRoll: 0.99);
            Assert.IsTrue(okPity.Ok, okPity.Message);
            Assert.AreEqual(6, okPity.NewLevel);
            Assert.AreEqual(3, okPity.UnlockedRuneSlotIndex, "+6 deve liberar a 3ª Runa.");
            Assert.AreEqual(0, rec.ConsecutiveFails, "Fervor deve zerar após sucesso.");

            // 3. Marcos de Aura 3D e rótulos de risco para níveis avançados (+7..+11)
            StringAssert.Contains("Aura Vibrante 3D", BlacksmithEnchantAndDismantleSystem.GetAuraMilestoneUnlockedAtLevel(5));
            StringAssert.Contains("Aura Transcendental 3D", BlacksmithEnchantAndDismantleSystem.GetAuraMilestoneUnlockedAtLevel(8));
            StringAssert.Contains("Ascensão Mítica", BlacksmithEnchantAndDismantleSystem.GetAuraMilestoneUnlockedAtLevel(11));

            var costLv11 = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost(weaponId, 10);
            StringAssert.Contains("RISCO DE QUEDA", BlacksmithEnchantAndDismantleSystem.GetRiskSummaryLabel(costLv11, 0));
        }

        [Test]
        public void DwarfWorkshopHub_AaaModal_LoadsCustomFramesStylesheet_RemovesClippedHeaderAndFooter_AndKeepsUnclippedCloseButton()
        {
            Assert.IsNotNull(Resources.Load<StyleSheet>(DwarfMerchantAndBlacksmithModal.HubStyleSheetResourcePath),
                "DwarfWorkshopHubModal.uss deve carregar via Resources.");
            Assert.IsNotNull(Resources.Load<Texture2D>(DwarfMerchantAndBlacksmithModal.HubOuterFrameArtPath),
                "frame_dwarf_hub_modal deve carregar via Resources.");
            Assert.IsNotNull(Resources.Load<Texture2D>(DwarfMerchantAndBlacksmithModal.HubSanctumBackdropArtPath),
                "bg_dwarf_hub_sanctum deve carregar via Resources.");
            Assert.IsNotNull(Resources.Load<Texture2D>(DwarfMerchantAndBlacksmithModal.HubPortalGoldFrameArtPath),
                "frame_dwarf_portal_gold deve carregar via Resources.");
            Assert.IsNotNull(Resources.Load<Texture2D>(DwarfMerchantAndBlacksmithModal.HubPortalCyanFrameArtPath),
                "frame_dwarf_portal_cyan deve carregar via Resources.");

            var go = new GameObject("TestDwarfWorkshopHubAaaModal");
            try
            {
                var ui = go.AddComponent<UIThemeAndPanelManager>();
                var fb = go.AddComponent<CombatFloatingFeedbackController>();
                fb.Initialize(ui);
                var modal = go.AddComponent<DwarfMerchantAndBlacksmithModal>();

                var session = new GameSession();
                session.KoorDwarfMerchant.RelocateToShipEngineRoomAfterRescue();
                session.Inventory.Gold = 12345;
                session.CrystalDust = 789;
                session.ResourceMine.Metals = 456;
                session.ResourceMine.Minerals = 321;

                modal.Initialize(ui, session, fb);
                modal.Open(DwarfModalView.ChoiceHub);

                var hubRoot = ui.Root.Q<VisualElement>("dwarf_hub_root");
                Assert.IsNotNull(hubRoot, "ChoiceHub AAA deve montar a safe-area dwarf_hub_root.");
                Assert.IsNotNull(ui.Root.Q<VisualElement>("dwarf_hub_outer_frame"), "Moldura externa esculpida deve estar presente.");
                Assert.IsNotNull(ui.Root.Q<VisualElement>("dwarf_hub_backdrop_art"), "Fundo arquitetônico do santuário deve estar presente.");
                var npcBanner = ui.Root.Q<VisualElement>("dwarf_hub_npc_banner");
                Assert.IsNotNull(npcBanner, "Santuário de retrato e diálogo do Anão deve estar presente.");
                Assert.IsNotNull(ui.Root.Q<VisualElement>("portal_card_merchant_shop"), "Portal do Empório Universal deve estar presente.");
                Assert.IsNotNull(ui.Root.Q<VisualElement>("portal_card_blacksmith_forge"), "Portal da Oficina do Ferreiro deve estar presente.");
                Assert.IsNotNull(ui.Root.Q<Button>("btn_enter_merchant_shop"), "Botão CTA do Empório deve estar presente.");
                Assert.IsNotNull(ui.Root.Q<Button>("btn_enter_blacksmith_forge"), "Botão CTA da Oficina da Forja deve estar presente.");

                // Print 6: Cabeçalho superior cortado (títulos + faixa de recursos atrás do brasão) completamente removido
                Assert.IsNull(ui.Root.Q<VisualElement>("dwarf_hub_resource_strip"),
                    "Faixa cortada de recursos atrás do brasão superior deve ter sido completamente removida.");
                Assert.IsNull(hubRoot.Q<VisualElement>(className: "pd-dh-header"),
                    "Cabeçalho superior cortado atrás da moldura dourada deve ter sido completamente removido.");
                Assert.IsNull(hubRoot.Q<VisualElement>(className: "pd-dh-divider"),
                    "Divisor do cabeçalho superior removido não deve existir.");

                // Print 2: Rodapé cortado atrás da barra metálica inferior completamente removido
                Assert.IsNull(hubRoot.Q<Label>(className: "pd-dh-bottom-hint"),
                    "Texto de atalhos cortado atrás da barra metálica inferior deve ter sido completamente removido.");

                // Botão FECHAR limpo e sem corte dentro do banner do NPC (além do fechamento por ESC)
                var closeBtn = npcBanner.Q<Button>("btn_dwarf_hub_close");
                Assert.IsNotNull(closeBtn, "Botão FECHAR [ESC] limpo e sem corte deve residir dentro do banner do NPC.");
                Assert.IsNotNull(npcBanner.Q<VisualElement>("dwarf_hub_npc_actions"), "Ações do NPC (CONVERSAR + FECHAR) devem estar agrupadas no banner.");

                var talkBtn = npcBanner.Q<Button>("btn_dwarf_talk");
                Assert.IsNotNull(talkBtn, "Botão CONVERSAR deve estar presente quando o Anão está na Nave-Mãe.");
                StringAssert.Contains("CONVERSAR", talkBtn.text);
                StringAssert.DoesNotContain("💬", talkBtn.text, "Botão CONVERSAR não pode usar emoji 💬 que vira quadrado (tofu).");

                // Nenhum label do ChoiceHub pode conter os textos deletados (Prints 2 & 6) nem emojis tofu
                foreach (var lbl in hubRoot.Query<Label>().ToList())
                {
                    StringAssert.DoesNotContain("SALA DE MÁQUINAS  ·  NAVE-MÃE", lbl.text, "Kicker cortado do topo deve estar removido.");
                    StringAssert.DoesNotContain("O ANÃO — MERCADOR & FERREIRO", lbl.text, "Título cortado do topo deve estar removido.");
                    StringAssert.DoesNotContain("Atalho Rápido", lbl.text, "Texto de rodapé cortado deve estar removido.");
                    StringAssert.DoesNotContain("[1] Empório Universal", lbl.text, "Texto de rodapé cortado deve estar removido.");
                    StringAssert.DoesNotContain("💬", lbl.text);
                    StringAssert.DoesNotContain("⚒", lbl.text);
                    StringAssert.DoesNotContain("⚡", lbl.text);
                }
                foreach (var btn in hubRoot.Query<Button>().ToList())
                {
                    StringAssert.DoesNotContain("💬", btn.text);
                    StringAssert.DoesNotContain("⚒", btn.text);
                    StringAssert.DoesNotContain("⚡", btn.text);
                }

                // Mesmo quando o Anão ainda não foi resgatado (!present), o botão FECHAR [ESC] continua presente e sem corte
                var emptySession = new GameSession();
                modal.BindSession(emptySession);
                var emptyBanner = ui.Root.Q<VisualElement>("dwarf_hub_npc_banner");
                Assert.IsNotNull(emptyBanner);
                Assert.IsNotNull(emptyBanner.Q<Button>("btn_dwarf_hub_close"),
                    "Botão FECHAR [ESC] deve continuar disponível no banner mesmo quando o Anão ainda não foi resgatado.");
                modal.BindSession(session);

                // Transição limpa ChoiceHub -> MerchantShop -> BlacksmithForge -> ChoiceHub
                var shell = ui.Root.Q<VisualElement>("dwarf_hub_root").parent;
                Assert.IsTrue(shell.ClassListContains("pd-dh-shell"), "ChoiceHub deve aplicar a classe pd-dh-shell.");

                modal.Open(DwarfModalView.MerchantShop);
                Assert.IsFalse(shell.ClassListContains("pd-dh-shell"), "MerchantShop não deve manter pd-dh-shell.");

                modal.Open(DwarfModalView.BlacksmithForge);
                Assert.IsFalse(shell.ClassListContains("pd-dh-shell"), "BlacksmithForge não deve manter pd-dh-shell.");

                modal.Open(DwarfModalView.ChoiceHub);
                Assert.IsTrue(shell.ClassListContains("pd-dh-shell"), "Voltar ao ChoiceHub deve restaurar pd-dh-shell.");
                Assert.IsNotNull(ui.Root.Q<VisualElement>("dwarf_hub_outer_frame"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void BlacksmithGemWorkshop_AaaSanctum_LoadsAssetsAndStylesheet_ShowsCodexWhenEmpty_AndDisplaysHighContrastSocketsAndFusion()
        {
            Assert.IsNotNull(Resources.Load<StyleSheet>(DwarfMerchantAndBlacksmithModal.GemWorkshopStyleSheetPath),
                "GemWorkshopSanctum.uss deve carregar via Resources.");
            Assert.IsNotNull(Resources.Load<Texture2D>(DwarfMerchantAndBlacksmithModal.GemWorkshopSanctumBgPath),
                "bg_gem_workshop_sanctum deve carregar via Resources.");
            Assert.IsNotNull(Resources.Load<Texture2D>(DwarfMerchantAndBlacksmithModal.GemWorkshopAltarFramePath),
                "frame_gem_crucible_altar deve carregar via Resources.");
            Assert.IsNotNull(Resources.Load<Texture2D>(DwarfMerchantAndBlacksmithModal.GemWorkshopSideFramePath),
                "frame_gem_panel_side deve carregar via Resources.");
            Assert.IsNotNull(Resources.Load<Texture2D>(DwarfMerchantAndBlacksmithModal.GemWorkshopPedestalFramePath),
                "frame_gem_socket_pedestal deve carregar via Resources.");
            Assert.IsNotNull(Resources.Load<Texture2D>(DwarfMerchantAndBlacksmithModal.GemWorkshopCtaArtPath),
                "btn_gem_fusion_cta deve carregar via Resources.");

            var go = new GameObject("TestGemWorkshopAaaSanctum");
            try
            {
                var ui = go.AddComponent<UIThemeAndPanelManager>();
                var fb = go.AddComponent<CombatFloatingFeedbackController>();
                fb.Initialize(ui);
                var modal = go.AddComponent<DwarfMerchantAndBlacksmithModal>();

                var session = new GameSession();
                session.KoorDwarfMerchant.RelocateToShipEngineRoomAfterRescue();
                session.Inventory.Gold = 5000;
                session.CrystalDust = 200;
                var hero = session.PlayerSquad[0];

                // Garante uma peça com socket aberto e engasta Rubi T1, deixando a bolsa vazia para testar o estado Códice + socket ocupado de alto contraste
                ItemDefinition armorWithSocket = null;
                foreach (var d in ItemCatalog.All)
                {
                    if (d != null && d.EquipSlot == EquipmentSlot.Armor && d.GemSlots > 0)
                    {
                        armorWithSocket = d;
                        break;
                    }
                }
                Assert.IsNotNull(armorWithSocket, "Deve existir ao menos uma armadura com socket no ItemCatalog.");
                EquipmentManager.SetEquippedItemId(hero, EquipmentSlot.Armor, armorWithSocket.Id);
                session.Inventory.AddItem("gem_rubi_t1", 1);
                Assert.IsTrue(GemSocketManager.SocketGem(hero, EquipmentSlot.Armor, 0, "gem_rubi_t1", session.Inventory, out _));
                Assert.AreEqual(0, session.Inventory.GetCount("gem_rubi_t1"), "Mochila deve estar sem gemas soltas após engastar a única Rubi T1.");

                modal.Initialize(ui, session, fb);
                modal.Open(DwarfModalView.BlacksmithForge);
                modal.SelectForgeTab(BlacksmithSubTab.GemWorkshop);

                var gwRoot = ui.Root.Q<VisualElement>("gem_workshop_root");
                Assert.IsNotNull(gwRoot, "Aba GEMAS & RUNAS deve montar gem_workshop_root.");
                Assert.IsNotNull(gwRoot.Q<VisualElement>("gem_workshop_backdrop_art"), "Fundo da catedral de lapidação deve estar montado.");
                Assert.IsNotNull(gwRoot.Q<VisualElement>("gem_workshop_equipment_col"), "Coluna esquerda de equipamentos deve estar montada.");
                Assert.IsNotNull(gwRoot.Q<VisualElement>("gem_workshop_crucible_col"), "Coluna central do Altar/Crisol deve estar montada.");
                Assert.IsNotNull(gwRoot.Q<VisualElement>("gem_workshop_unified_frame"), "Modal único: uma só moldura com divisões internas.");
                Assert.IsNotNull(gwRoot.Q<VisualElement>("gem_workshop_divider_left"), "Divisor ornamental entre Equipamentos e Altar.");
                Assert.IsNotNull(gwRoot.Q<VisualElement>("gem_workshop_divider_right"), "Divisor ornamental entre Altar e Cofre.");
                Assert.IsNotNull(gwRoot.Q<DropdownField>("gem_workshop_hero_dropdown"), "Seletor de herói em dropdown.");
                Assert.IsNull(gwRoot.Q<VisualElement>("gem_workshop_premium_lock"), "No Anão o engaste é livre: sem faixa Premium.");
                Assert.IsNotNull(gwRoot.Q<VisualElement>("gem_workshop_bag_col"), "Coluna direita do Cofre deve estar montada.");
                Assert.IsNotNull(gwRoot.Q<VisualElement>("gem_workshop_hero_bar"), "Barra de retratos dos heróis deve estar montada.");
                Assert.IsNotNull(gwRoot.Q<VisualElement>("GemWorkshopUpgradeVfxLayer"), "Camada VFX de fusão deve ser preservada.");

                // Sem gemas soltas na bolsa, o Altar deve exibir o Códice das 6 famílias (sem espaço preto vazio!)
                var codexGrid = gwRoot.Q<VisualElement>("gem_workshop_codex_grid");
                Assert.IsNotNull(codexGrid, "Quando a bolsa estiver sem gemas, o Altar central deve exibir o Códice das 6 famílias.");
                Assert.AreEqual(GemSocketCatalog.FamilyCount, codexGrid.childCount, "Códice deve listar todas as 6 famílias oficiais de gemas.");

                // Socket ocupado deve usar estilo de alto contraste (texto claro sobre fundo escuro, nunca .pd-btn-gold preto-no-preto)
                var filledSock = gwRoot.Q<Button>($"gem_socket_btn_{EquipmentSlot.Armor}_0");
                Assert.IsNotNull(filledSock, "Botão do socket ocupado da armadura deve estar presente.");
                Assert.IsTrue(filledSock.ClassListContains("pd-gw-socket-btn--filled"));
                Assert.IsFalse(filledSock.ClassListContains("pd-btn-gold"), "Socket ocupado não pode herdar pd-btn-gold que escurece o texto.");
                var sockLabel = filledSock.Q<Label>(className: "pd-gw-socket-text");
                Assert.IsNotNull(sockLabel);
                Assert.Greater(sockLabel.style.color.value.r, 0.85f, "Texto da gema engastada deve ter alto contraste luminoso.");

                // Nenhum glifo emoji/tofu permitido no Santuário
                foreach (var lbl in gwRoot.Query<Label>().ToList())
                {
                    StringAssert.DoesNotContain("💬", lbl.text);
                    StringAssert.DoesNotContain("⚒", lbl.text);
                    StringAssert.DoesNotContain("⚡", lbl.text);
                    StringAssert.DoesNotContain("⚠", lbl.text);
                }

                // Agora adiciona 2x gem_rubi_t1 na bolsa -> Altar entra no Modo Crisol com CTAs de Fusão 2->1 (SOB e Pó de Estrela) e Engaste Direto
                session.Inventory.AddItem("gem_rubi_t1", 2);
                modal.SelectForgeTab(BlacksmithSubTab.GemWorkshop);

                gwRoot = ui.Root.Q<VisualElement>("gem_workshop_root");
                Assert.IsNotNull(gwRoot.Q<Button>("btn_gem_fuse_cta"), "Com 2+ gemas iguais na bolsa, CTA esculpido de Fusão 2->1 (SOB) deve aparecer.");
                Assert.IsNotNull(gwRoot.Q<Button>("btn_gem_fuse_dust_cta"), "CTA alternativo de Fusão 2->1 com Pó de Estrela deve aparecer.");
                Assert.IsNotNull(gwRoot.Q<Button>("btn_gem_quick_socket_cta"), "CTA de engaste direto no equipamento selecionado deve aparecer.");
                Assert.IsNotNull(gwRoot.Q<Button>("gem_vault_card_gem_rubi_t1"), "Card da Rubi T1 deve estar visível no Cofre à direita.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void UniversalNpcShopView_AaaRefinedLayout_BorderlessNpcHeader_MovesQuoteBalanceAffinityLeft_AndRemovesDuplicateInspectorPrices()
        {
            var go = new GameObject("TestUniversalShopRefinedLayout");
            try
            {
                var ui = go.AddComponent<UIThemeAndPanelManager>();
                var fb = go.AddComponent<CombatFloatingFeedbackController>();
                fb.Initialize(ui);
                var modal = go.AddComponent<DwarfMerchantAndBlacksmithModal>();

                var session = new GameSession();
                session.KoorDwarfMerchant.RelocateToShipEngineRoomAfterRescue();
                session.Inventory.Gold = 3759;

                modal.Initialize(ui, session, fb);
                modal.Open(DwarfModalView.MerchantShop);

                var shopRoot = ui.Root.Q<VisualElement>("UniversalShopRoot");
                Assert.IsNotNull(shopRoot, "UniversalShopRoot deve estar montado.");
                Assert.LessOrEqual(shopRoot.style.paddingLeft.value.value, 14f, "Espaço lateral externo deve ser apenas o estritamente necessário.");

                var leftCol = shopRoot.Q<VisualElement>("ShopLeftColumn");
                var rightCol = shopRoot.Q<VisualElement>("ShopRightColumn");
                Assert.IsNotNull(leftCol);
                Assert.IsNotNull(rightCol);

                // 1. Nome do NPC direto no modal (sem fundo retangular nem borda grossa)
                var vendorHeader = leftCol.Q<VisualElement>("ShopVendorHeaderLeft");
                Assert.IsNotNull(vendorHeader, "Cabeçalho do NPC deve estar no topo da coluna esquerda.");
                Assert.AreEqual(0f, vendorHeader.style.backgroundColor.value.a, 0.01f, "Nome do NPC deve ficar direto no modal, sem fundo retangular.");
                Assert.AreEqual(0f, vendorHeader.style.borderTopWidth.value, 0.01f, "Nome do NPC não deve ter borda de caixa fechada.");

                // 2. Fala, Rotação 24h, Saldo e Afinidade movidos para a coluna esquerda (ausentes na coluna direita)
                Assert.IsNotNull(leftCol.Q<Label>("ShopVendorQuoteLabel"), "Fala do NPC deve estar na coluna esquerda abaixo do nome.");
                Assert.IsNotNull(leftCol.Q<Label>("ShopRotationPillLabel"), "Aviso de rotação Sol Central deve estar na coluna esquerda.");
                Assert.IsNotNull(leftCol.Q<VisualElement>("ShopBalanceAndAffinityBox"), "SEU SALDO e AFINIDADE devem estar na coluna esquerda.");
                Assert.IsNull(rightCol.Q<Label>("ShopVendorQuoteLabel"), "Fala do NPC não pode mais ocupar a coluna direita.");
                Assert.IsNull(rightCol.Q<Label>("ShopRotationPillLabel"), "Rotação Sol Central não pode mais ocupar a coluna direita.");
                Assert.IsNull(rightCol.Q<VisualElement>("ShopBalanceAndAffinityBox"), "SEU SALDO e AFINIDADE não podem mais ocupar a coluna direita.");

                // 3. Medalhões na coluna esquerda ancorados no topo (sem grande espaço vazio acima)
                var medallionsHost = leftCol.Q<VisualElement>("ShopLeftMedallionsHost");
                Assert.IsNotNull(medallionsHost);
                Assert.AreEqual(Justify.FlexStart, medallionsHost.style.justifyContent.value, "Botões laterais devem ficar ancorados sem buraco vazio acima.");

                // 4. Rodapé duplicado de preços (VALOR BASE / PREÇO ATUAL) removido do Inspetor
                var inspectorBox = rightCol.Q<VisualElement>("ShopInspectorBox");
                Assert.IsNotNull(inspectorBox, "Inspetor deve ocupar a coluna direita livre.");
                Assert.IsNull(inspectorBox.Q<VisualElement>("ShopInspectorFooterStrip"),
                    "Rodapé redundante de VALOR BASE / PREÇO ATUAL deve ter sido removido do Inspetor.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CosmicOurosEmblem_LoadsAaaArtwork_AndReplacesPlainDiamondGlyphsAcrossModals()
        {
            var emblemTex = Resources.Load<Texture2D>(CosmicTheme.IconCosmicOurosEmblem);
            Assert.IsNotNull(emblemTex, "Arte oficial AAA icon_cosmic_ouros_emblem.png deve carregar via Resources.");

            var iconEl = CosmicUi.CosmicOurosIcon(48f, "test_ouros_emblem");
            Assert.IsInstanceOf<Image>(iconEl, "CosmicUi.CosmicOurosIcon deve instanciar Image real com a arte AAA.");
            Assert.AreEqual(emblemTex, ((Image)iconEl).image);

            var go = new GameObject("TestCosmicOurosAcrossModals");
            try
            {
                var ui = go.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();

                // 1. Modal do Núcleo Quântico da Nave-Mãe
                var shipModal = new MotherShipQuantumAndCommsModal(ui);
                shipModal.OpenReactorCore("NÚCLEO QUÂNTICO", "ESTÁVEL", 80, 100, 2, 2, "Terra Nova", 1000, null, "Comandante");
                var shipEmblemImg = ui.Root.Q<Image>("ship_ouros_emblem");
                Assert.IsNotNull(shipEmblemImg, "Cabeçalho do Núcleo Quântico deve exibir a imagem AAA do Símbolo de Ouros.");
                Assert.AreEqual(emblemTex, shipEmblemImg.image);
                shipModal.Close();

                // 2. Modal do Elevador / Teletransporte Quântico
                var elevModal = go.AddComponent<MotherShipElevatorModalView>();
                elevModal.Initialize(ui, _ => { }, () => { });
                elevModal.Open(2);
                var elevEmblemImg = ui.Root.Q<Image>("elev_ouros_emblem");
                Assert.IsNotNull(elevEmblemImg, "Cabeçalho do Teletransporte Quântico deve exibir a imagem AAA do Símbolo de Ouros.");
                Assert.AreEqual(emblemTex, elevEmblemImg.image);
                elevModal.Hide();

                // 3. Modal da Cozinha & Culinária Cósmica
                var session = new GameSession();
                var kitchenModal = go.AddComponent<KitchenCookingModalView>();
                kitchenModal.Initialize(ui, () => { });
                kitchenModal.Open(session, KitchenLocation.MotherShipGalley);
                var kitchenEmblemImg = kitchenModal.RootBackdrop.Q<Image>("kitchen_ouros_emblem");
                Assert.IsNotNull(kitchenEmblemImg, "Cabeçalho da Cozinha Cósmica deve exibir a imagem AAA do Símbolo de Ouros.");
                Assert.AreEqual(emblemTex, kitchenEmblemImg.image);
                kitchenModal.RequestClose();
            }
            finally
            {
                var standaloneDoc = GameObject.Find("KitchenCookingModal_UIDoc");
                if (standaloneDoc != null) UnityEngine.Object.DestroyImmediate(standaloneDoc);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void KitchenHeaderTelemetry_LoadsStatic3DSobCoin_ReplacesOvalPills_AndUpdatesBagGauge()
        {
            var coinTex = Resources.Load<Texture2D>(CosmicTheme.IconSovereignCoin3D);
            Assert.IsNotNull(coinTex, $"Imagem estática da moeda 3D SOB ausente em Resources/{CosmicTheme.IconSovereignCoin3D}.png");
            Assert.GreaterOrEqual(coinTex.width, 256);
            Assert.GreaterOrEqual(coinTex.height, 256);

            var go = new GameObject("KitchenTelemetryTestHost");
            try
            {
                var ui = go.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();

                var session = new GameSession();
                session.Inventory.Gold = 2830;
                var kitchenModal = go.AddComponent<KitchenCookingModalView>();
                kitchenModal.Initialize(ui, () => { });
                kitchenModal.Open(session, KitchenLocation.MotherShipGalley);

                var goldPlaque = kitchenModal.RootBackdrop.Q<VisualElement>("KitchenGoldPlaque");
                var coinIcon = kitchenModal.RootBackdrop.Q<Image>("KitchenSobCoinIcon");
                var goldValue = kitchenModal.RootBackdrop.Q<Label>("KitchenGoldValue");
                var mealsPlaque = kitchenModal.RootBackdrop.Q<VisualElement>("KitchenMealsPlaque");
                var bagPlaque = kitchenModal.RootBackdrop.Q<VisualElement>("KitchenBagPlaque");
                var bagFill = kitchenModal.RootBackdrop.Q<VisualElement>("KitchenBagGaugeFill");

                Assert.IsNotNull(goldPlaque, "Placa de Soberanos (KitchenGoldPlaque) deve existir no cabeçalho da Cozinha.");
                Assert.IsNotNull(coinIcon, "Imagem estática da moeda 3D SOB deve estar montada no cabeçalho.");
                Assert.AreEqual(coinTex, coinIcon.image, "KitchenSobCoinIcon deve exibir icon_sovereign_coin_3d.png.");
                Assert.IsNotNull(goldValue);
                Assert.IsFalse(goldValue.text.Contains("◈"), "Saldo SOB não deve mais usar o caractere '◈' após receber a imagem 3D da moeda.");
                Assert.IsTrue(goldValue.text.Contains("SOB"), "Saldo deve exibir a unidade SOB.");
                Assert.IsNotNull(mealsPlaque);
                Assert.IsNotNull(bagPlaque);
                Assert.IsNotNull(bagFill);
                Assert.IsFalse(goldPlaque.ClassListContains("kitchen-stat-pill"), "Placas AAA não devem usar a classe oval antiga kitchen-stat-pill.");

                kitchenModal.RequestClose();
            }
            finally
            {
                var standaloneDoc = GameObject.Find("KitchenCookingModal_UIDoc");
                if (standaloneDoc != null) UnityEngine.Object.DestroyImmediate(standaloneDoc);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TwoHandedMonolithShield_HasCatalog3DFbxPbrTexturesIcon_AndEnforcesBidirectionalTwoHandEquipRules()
        {
            const string shieldId = "esc_2m_t5_monolito_runico";
            var def = ItemCatalog.Get(shieldId);
            Assert.IsNotNull(def, "Escudo de 2 Mãos esc_2m_t5_monolito_runico deve existir no ItemCatalog.");
            Assert.AreEqual(EquipmentSlot.Shield, def.EquipSlot);
            Assert.AreEqual(WeaponKind.Shield, def.WeaponKind);
            Assert.AreEqual(WeaponCombatCategory.TwoHandShield, def.WeaponCategory);
            Assert.IsTrue(def.IsTwoHanded, "Escudo Monólito Rúnico deve ser de 2 mãos (IsTwoHanded = true).");
            Assert.IsTrue(EquipmentManager.IsTwoHandedItem(def));
            Assert.AreEqual(2, def.GridWidth);
            Assert.AreEqual(3, def.GridHeight);
            Assert.AreEqual(CharacterWeaponAttachmentController.MonolithTwoHandShieldResourcePath, def.ResourceModelPath);

            // 1. Verifica modelo 3D FBX, 3 texturas PBR 1K e ícone 2D em Resources
            var prefab = Resources.Load<GameObject>(def.ResourceModelPath);
            Assert.IsNotNull(prefab, $"FBX 3D ausente em Resources/{def.ResourceModelPath}.fbx");
            Assert.Greater(prefab.GetComponentsInChildren<Renderer>(true).Length, 0);
            Assert.IsNotNull(Resources.Load<Texture2D>($"Textures/Weapons/{shieldId}_albedo"), "Albedo PBR ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>($"Textures/Weapons/{shieldId}_normal"), "Normal PBR ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>($"Textures/Weapons/{shieldId}_emissive"), "Emissive PBR (runas azuis) ausente.");
            Assert.IsNotNull(Resources.Load<Texture2D>(def.ThumbnailResourcePath), "Miniatura 2D ausente.");

            Item3DModelResolver.ClearCache();
            Assert.IsTrue(Item3DModelResolver.TryResolve(def, out var resolved));
            Assert.IsTrue(resolved.HasRealAsset, "Escudo 2M deve resolver ativo 3D real (não mock procedural).");

            // 2. Verifica distribuição automática na Tier 5 (baús/lojas/drops)
            var t5Pool = SixTierLootAndShopCatalog.GetEquipmentIdsForTier(5);
            Assert.IsTrue(t5Pool.Contains(shieldId), "Escudo 2M T5 deve constar no pool oficial de Tier 5.");

            // 3. Verifica regra bidirecional de 2 Mãos no EquipmentManager:
            //    - Equipar Escudo 2M guarda espada 1M equipada
            //    - Equipar espada 1M guarda o Escudo 2M equipado
            var inv = new InventorySystem(200f);
            inv.AddItem("w1m_t1_lamina_titanio", 1);
            inv.AddItem(shieldId, 1);

            var unit = new PlanetDiscover.Core.Combat.CombatUnitState
            {
                UnitId = "hero_avatar",
                Name = "Guardião Teste",
                Level = 80,
                BaseMaxHp = 1000,
                CurrentHp = 1000,
                BaseMaxMp = 200,
                CurrentMp = 200
            };

            Assert.IsTrue(EquipmentManager.EquipItem(unit, "w1m_t1_lamina_titanio", inv, out _));
            Assert.AreEqual("w1m_t1_lamina_titanio", unit.EquippedWeaponId);

            Assert.IsTrue(EquipmentManager.EquipItem(unit, shieldId, inv, out string equipShieldMsg), equipShieldMsg);
            Assert.AreEqual(shieldId, unit.EquippedShieldOrOffhandId);
            Assert.IsNull(unit.EquippedWeaponId, "Equipar Escudo de 2 Mãos deve guardar automaticamente a arma de 1 mão.");
            Assert.AreEqual(1, inv.GetCount("w1m_t1_lamina_titanio"), "Espada 1M deve voltar para o inventário.");

            // Loadout 3D nunca deve exibir arma fantasma na mão direita quando equipado com Escudo 2M
            CharacterWeaponAttachmentController.ResolveLoadoutForUnit(unit, "vanguarda", null,
                out _, out string mainPath, out string offPath, out bool dualWield, out _);
            Assert.IsNull(mainPath, "ResolveLoadoutForUnit não pode montar arma na mão direita com Escudo de 2 Mãos.");
            Assert.AreEqual(def.ResourceModelPath, offPath);
            Assert.IsFalse(dualWield);

            // Equipar espada 1M deve guardar o Escudo de 2 Mãos de volta no inventário
            Assert.IsTrue(EquipmentManager.EquipItem(unit, "w1m_t1_lamina_titanio", inv, out string reequipSwordMsg), reequipSwordMsg);
            Assert.AreEqual("w1m_t1_lamina_titanio", unit.EquippedWeaponId);
            Assert.IsNull(unit.EquippedShieldOrOffhandId, "Equipar qualquer arma deve guardar automaticamente o Escudo de 2 Mãos.");
            Assert.AreEqual(1, inv.GetCount(shieldId), "Escudo 2M deve voltar para o inventário.");
        }

        [Test]
        public void UniversalNpcShopView_NoClippedButtonsOrLoreDescription_AcrossLanguagesAndViewports()
        {
            // 1. Orçamento vertical da vitrine 3D (Adaga de Obsidiana Bruta em 1580x900 e com faixa de missão)
            const string daggerDesc = "Lâmina curta lascada em vidro vulcânico escuro, leve e ágil para golpes rápidos.";
            var daggerEffects = new[] { "ATQ +15" };

            float artFull = PlanetDiscover.Presentation.UI.UniversalNpcShopView.Compute3DShowcaseArtHeight(
                availWidth: 364f, availHeight: 674f, titleLength: 24, effectLines: daggerEffects,
                descriptionLength: daggerDesc.Length, hasMasteryBar: true,
                titleFontSize: 21f, statFontSize: 14f, descFontSize: 13.5f, sectionGap: 8f);
            // Altura exata: gap (8) + título (34) + badge (34) + maestria (106) + stats (71) + desc 3 linhas (90) = 343px
            // Sobra 307px para o 3D dentro de 650px úteis (zero corte do card de lore!).
            Assert.GreaterOrEqual(artFull, 240f, "Vitrine 3D da adaga deve permanecer ampla em 1580x900.");
            Assert.LessOrEqual(artFull + 343f, 650f + 1f, "Vitrine 3D + maestria + atributos + lore devem caber em ShopInspectorBox sem cortar a descrição.");

            float artMission = PlanetDiscover.Presentation.UI.UniversalNpcShopView.Compute3DShowcaseArtHeight(
                availWidth: 364f, availHeight: 612f, titleLength: 24, effectLines: daggerEffects,
                descriptionLength: daggerDesc.Length, hasMasteryBar: true,
                titleFontSize: 21f, statFontSize: 14f, descFontSize: 13.5f, sectionGap: 8f);
            Assert.GreaterOrEqual(artMission, 180f, "Vitrine 3D deve continuar legível mesmo com a faixa de missão.");
            Assert.LessOrEqual(artMission + 343f, 588f + 1f, "Com faixa de missão, o card de lore ainda deve caber inteiro sem corte vertical.");

            float artDense = PlanetDiscover.Presentation.UI.UniversalNpcShopView.Compute3DShowcaseArtHeight(
                availWidth: 364f, availHeight: 540f, titleLength: 32,
                effectLines: new[] { "ATQ +120", "DEF +40", "◆ Conjunto do Abismo (5)", "(2 peças): +10% ATQ", "(3 peças): +15% DEF", "(5 peças): +25% Crítico" },
                descriptionLength: 220, hasMasteryBar: true,
                titleFontSize: 18f, statFontSize: 12.8f, descFontSize: 12.8f, sectionGap: 8f);
            Assert.AreEqual(160f, artDense, 0.01f, "Itens muito densos devem respeitar o piso mínimo 160px da vitrine 3D com scroll suave.");

            // 2. Estrutura real de UI no UniversalNpcShopView (ShopActionContent dentro do bisel + ScrollView 100% + descCard/descLbl)
            var prevLang = LocalizationCatalog.ActiveLanguage;
            LocalizationCatalog.ActiveLanguage = GameLanguage.BR;
            var go = new GameObject("TestShopNoClip");
            try
            {
                var ui = go.AddComponent<UIThemeAndPanelManager>();
                var fb = go.AddComponent<CombatFloatingFeedbackController>();
                fb.Initialize(ui);
                var modal = go.AddComponent<DwarfMerchantAndBlacksmithModal>();

                var session = new GameSession();
                session.Inventory.Gold = 5000;
                session.Inventory.AddItem("w1m_t1_adaga_obsidiana", 1);
                modal.Initialize(ui, session, fb);
                modal.Open(DwarfModalView.MerchantShop);

                var shopRoot = ui.Root.Q<VisualElement>("UniversalShopRoot");
                Assert.IsNotNull(shopRoot);

                // Todos os ShopActionButton devem manter padding=0 na raiz e padding real >= 14px no filho ShopActionContent
                var actionContents = shopRoot.Query<VisualElement>("ShopActionContent").ToList();
                Assert.Greater(actionContents.Count, 0, "ShopActionButton deve expor o container interno ShopActionContent para que o bisel envolva o padding.");
                foreach (var content in actionContents)
                {
                    var btn = content.parent;
                    Assert.AreEqual(0f, btn.style.paddingLeft.value.value, 0.01f, "Padding esquerdo da raiz do ShopActionButton deve ser 0 para DrawFrame cobrir todo o botão.");
                    Assert.AreEqual(0f, btn.style.paddingRight.value.value, 0.01f, "Padding direito da raiz do ShopActionButton deve ser 0 para DrawFrame cobrir todo o botão.");
                    Assert.GreaterOrEqual(content.style.paddingLeft.value.value, 14f, "Padding interno esquerdo dentro do bisel deve ser >= 14px.");
                    Assert.GreaterOrEqual(content.style.paddingRight.value.value, 14f, "Padding interno direito dentro do bisel deve ser >= 14px.");
                    Assert.AreEqual(Overflow.Hidden, btn.style.overflow.value, "ShopActionButton deve impedir vazamento visual fora do bisel.");
                    var lbl = content.Q<Label>();
                    Assert.IsNotNull(lbl);
                    Assert.AreEqual(TextOverflow.Ellipsis, lbl.style.textOverflow.value, "Label de botão deve usar Ellipsis apenas como último recurso.");
                    Assert.AreEqual(Overflow.Hidden, lbl.style.overflow.value);
                }

                // Inspetor: ScrollView sem scroll horizontal, conteúdo em 100% e lore com quebra de linha real
                var inspectorScroll = shopRoot.Q<ScrollView>("ShopInspectorScroll");
                Assert.IsNotNull(inspectorScroll);
                Assert.AreEqual(ScrollerVisibility.Hidden, inspectorScroll.horizontalScrollerVisibility);
                var inspectorContent = shopRoot.Q<VisualElement>("ShopInspectorContent");
                Assert.IsNotNull(inspectorContent);
                Assert.AreEqual(LengthUnit.Percent, inspectorContent.style.width.value.unit);
                Assert.AreEqual(100f, inspectorContent.style.width.value.value, 0.01f);

                var descCard = shopRoot.Q<VisualElement>("ShopInspectorDescCard");
                var descLbl = shopRoot.Q<Label>("ShopInspectorDescLabel");
                Assert.IsNotNull(descCard, "Aba Buy deve renderizar ShopInspectorDescCard para o item selecionado.");
                Assert.IsNotNull(descLbl, "Aba Buy deve renderizar ShopInspectorDescLabel para o item selecionado.");
                Assert.AreEqual(100f, descCard.style.width.value.value, 0.01f);
                Assert.GreaterOrEqual(descCard.style.paddingLeft.value.value, 12f);
                Assert.GreaterOrEqual(descCard.style.paddingRight.value.value, 12f);
                Assert.AreEqual(WhiteSpace.Normal, descLbl.style.whiteSpace.value, "Descrição do item deve sempre quebrar linha.");
                Assert.AreEqual(100f, descLbl.style.width.value.value, 0.01f);
                Assert.AreEqual(TextAnchor.UpperLeft, descLbl.style.unityTextAlign.value);

                // 3. Verifica especificamente a Adaga de Obsidiana Bruta na aba Sell (lore exato do print)
                var sellSession = new GameSession();
                sellSession.Inventory.Stacks.Clear();
                sellSession.Inventory.GridPlacements.Clear();
                Assert.IsTrue(sellSession.Inventory.AddItem("w1m_t1_adaga_obsidiana", 1));
                var sellHost = new VisualElement();
                var sellView = new PlanetDiscover.Presentation.UI.UniversalNpcShopView(
                    host: sellHost,
                    sessionProvider: () => sellSession,
                    shopProvider: () => sellSession.KoorDwarfMerchant,
                    theme: PlanetDiscover.Presentation.UI.UniversalShopThemeSpec.CreateKoorCavernDwarf(),
                    onCloseOrBack: null);
                sellView.SetMode(ShopModeTab.Sell);
                var daggerDescCard = sellHost.Q<VisualElement>("ShopInspectorDescCard");
                var daggerDescLbl = sellHost.Q<Label>("ShopInspectorDescLabel");
                Assert.IsNotNull(daggerDescCard, "ShopInspectorDescCard deve estar presente para Adaga de Obsidiana Bruta na aba Sell.");
                Assert.IsNotNull(daggerDescLbl, "ShopInspectorDescLabel deve estar presente para Adaga de Obsidiana Bruta na aba Sell.");
                StringAssert.Contains("vidro vulcânico", daggerDescLbl.text);
                Assert.AreEqual(100f, daggerDescCard.style.width.value.value, 0.01f);
                Assert.AreEqual(WhiteSpace.Normal, daggerDescLbl.style.whiteSpace.value);
                Assert.AreEqual(100f, daggerDescLbl.style.width.value.value, 0.01f);
                Assert.AreEqual(TextAnchor.UpperLeft, daggerDescLbl.style.unityTextAlign.value);
            }
            finally
            {
                LocalizationCatalog.ActiveLanguage = prevLang;
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
