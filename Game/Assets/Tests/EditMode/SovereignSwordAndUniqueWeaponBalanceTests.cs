using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class SovereignSwordAndUniqueWeaponBalanceTests
    {
        private static readonly string[] AllNineLegendaryWeaponIds =
        {
            "wpn_leg_inquisidor",
            "wpn_leg_hibrida",
            "wpn_leg_gemeos",
            "wpn_leg_paladina_solar",
            "wpn_leg_grao_arquiteto",
            "wpn_leg_quebradora",
            "wpn_leg_mercenario",
            "wpn_leg_engenheiro",
            "wpn_leg_corsario"
        };

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static string ExtractMethodBody(string source, string signaturePattern)
        {
            var match = Regex.Match(source, signaturePattern, RegexOptions.Singleline);
            Assert.IsTrue(match.Success, $"Could not find method signature matching: {signaturePattern}");
            int openBrace = source.IndexOf('{', match.Index + match.Length - 1);
            Assert.GreaterOrEqual(openBrace, 0, $"Missing opening brace for: {signaturePattern}");
            int depth = 0;
            for (int i = openBrace; i < source.Length; i++)
            {
                if (source[i] == '{') depth++;
                else if (source[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openBrace + 1, i - openBrace - 1);
                }
            }
            Assert.Fail($"Unbalanced braces for: {signaturePattern}");
            return string.Empty;
        }

        private static CombatUnitState CreateBaselineUnit(int level)
        {
            return new CombatUnitState
            {
                UnitId = "test_balance_unit",
                Name = "Test Unit",
                Level = level,
                ActiveJob = JobType.Colonist,
                BaseAtk = 10,
                BaseMag = 10,
                BaseDef = 10,
                BaseSpeed = 10,
                BaseMaxHp = 100,
                BaseMaxMp = 50,
                Strength = 10,
                Intelligence = 10,
                Dexterity = 10,
                Stamina = 10,
                Dharma = 10,
                ActiveWeaponMasteryDamageMult = 1.0f
            };
        }

        private static ItemStatDiffLine FindStatLine(ItemHoverComparisonReport report, string label)
        {
            Assert.IsNotNull(report);
            var line = report.StatLines.FirstOrDefault(l => string.Equals(l.StatLabel, label, StringComparison.OrdinalIgnoreCase));
            Assert.IsNotNull(line, $"Stat line '{label}' not found in comparison report.");
            return line;
        }

        [Test]
        public void KaelButterflySwordVisual_ReturnsNullOverrides_ForSwordOfDestiny()
        {
            string path = Path.Combine(ResolveGameAssetsRoot(), "Scripts", "Presentation", "KaelButterflySwordVisual.cs");
            Assert.IsTrue(File.Exists(path), $"Missing file: {path}");
            string src = File.ReadAllText(path);

            string modelBody = ExtractMethodBody(
                src,
                @"public\s+static\s+string\s+ResolveModelOverride\s*\(\s*string\s+equippedWeaponId\s*,\s*CombatUnitState\s+holder\s*,\s*bool\s+protagonistIsFemale\s*\)\s*\{");
            Assert.AreEqual("return null;", modelBody.Trim(), "ResolveModelOverride must return null without butterfly override.");
            StringAssert.DoesNotContain("ButterflyModelPath", modelBody);

            string iconBody = ExtractMethodBody(
                src,
                @"public\s+static\s+Texture2D\s+ResolveIconOverride\s*\(\s*string\s+itemId\s*,\s*CombatUnitState\s+holder\s*,\s*bool\s+protagonistIsFemale\s*\)\s*\{");
            Assert.AreEqual("return null;", iconBody.Trim(), "ResolveIconOverride must return null without butterfly icon override.");
            StringAssert.DoesNotContain("ButterflyIconPath", iconBody);
        }

        [Test]
        public void CharacterWeaponAttachmentController_GivesKaelCorteSoberano_AndTriggersExternalPbrMaps()
        {
            string path = Path.Combine(ResolveGameAssetsRoot(), "Scripts", "Presentation", "CharacterWeaponAttachmentController.cs");
            Assert.IsTrue(File.Exists(path), $"Missing file: {path}");
            string src = File.ReadAllText(path);

            var kaelArm = Regex.Match(
                src,
                @"case\s+""kael"":\s*case\s+""party_kael"":\s*case\s+""ally_kael_anu"":(?<body>.*?)\breturn;",
                RegexOptions.Singleline);
            Assert.IsTrue(kaelArm.Success, "Could not locate kael/party_kael/ally_kael_anu switch arm.");
            string body = kaelArm.Groups["body"].Value;
            StringAssert.Contains(@"mainHandResourcePath = ""Models/Weapons/wpn_t4_espada_2m"";", body);
            StringAssert.DoesNotContain("wpn_kael_asa_borboleta", body);
            StringAssert.DoesNotContain("offHandResourcePath", body);

            var pbrTrigger = Regex.Match(src, @"if\s*\(\s*albedoTex\s*!=\s*null\s*&&\s*\((?<cond>[^;]+)\)\s*\)");
            Assert.IsTrue(pbrTrigger.Success, "Could not locate external PBR override trigger condition.");
            string cond = pbrTrigger.Groups["cond"].Value;
            StringAssert.Contains("normalTex != null", cond);
            StringAssert.Contains("metallicTex != null", cond);
            StringAssert.Contains("emissiveTex != null", cond);
        }

        [Test]
        public void UniqueWeaponScaling_ConvexCurveAnchors_AndMonotonicGrowth()
        {
            Assert.AreEqual(0.14f, UniqueWeaponScalingSystem.ComputeWeaponStatMultiplier(1), 1e-5f);
            Assert.AreEqual(0.26f, UniqueWeaponScalingSystem.ComputeWeaponStatMultiplier(15), 1e-5f);
            Assert.AreEqual(0.43f, UniqueWeaponScalingSystem.ComputeWeaponStatMultiplier(35), 1e-5f);
            Assert.AreEqual(0.595f, UniqueWeaponScalingSystem.ComputeWeaponStatMultiplier(50), 1e-5f);
            Assert.AreEqual(0.65f, UniqueWeaponScalingSystem.ComputeWeaponStatMultiplier(55), 1e-5f);
            Assert.AreEqual(0.84f, UniqueWeaponScalingSystem.ComputeWeaponStatMultiplier(75), 1e-5f);
            Assert.AreEqual(0.95f, UniqueWeaponScalingSystem.ComputeWeaponStatMultiplier(90), 1e-5f);
            Assert.AreEqual(1.00f, UniqueWeaponScalingSystem.ComputeWeaponStatMultiplier(100), 1e-5f);

            Assert.AreEqual(UniqueWeaponScalingSystem.ComputeWeaponStatMultiplier(1), UniqueWeaponScalingSystem.ComputeWeaponStatMultiplier(0), 1e-5f);
            Assert.AreEqual(UniqueWeaponScalingSystem.ComputeWeaponStatMultiplier(100), UniqueWeaponScalingSystem.ComputeWeaponStatMultiplier(150), 1e-5f);

            float prev = UniqueWeaponScalingSystem.ComputeWeaponStatMultiplier(1);
            for (int lv = 2; lv <= UniqueWeaponScalingSystem.MaxCharacterLevel; lv++)
            {
                float cur = UniqueWeaponScalingSystem.ComputeWeaponStatMultiplier(lv);
                Assert.Greater(cur, prev, $"Curve must strictly increase between Lv.{lv - 1} and Lv.{lv}.");
                prev = cur;
            }
        }

        [Test]
        public void UniqueWeaponScaling_PlanetRequiredMinLevels_AlignWithStoryProgression()
        {
            Assert.AreEqual(1, UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel("planet_khardun"));
            Assert.AreEqual(12, UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel("planet_oceania"));
            Assert.AreEqual(22, UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel("planet_ferrum"));
            Assert.AreEqual(22, UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel("planet_ferrum_ix"));
            Assert.AreEqual(25, UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel("planet_cristal"));
            Assert.AreEqual(30, UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel("planet_no_zero"));
            Assert.AreEqual(42, UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel("planet_vulcan"));
            Assert.AreEqual(54, UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel("planet_duna"));
            Assert.AreEqual(54, UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel("planet_miragem_vidro"));
            Assert.AreEqual(65, UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel("planet_vyr"));
            Assert.AreEqual(65, UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel("planet_selva_vyr"));
            Assert.AreEqual(75, UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel("planet_fenda"));
            Assert.AreEqual(85, UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel("planet_eclipse"));
            Assert.AreEqual(90, UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel("planet_mar_nevoa"));
            Assert.AreEqual(90, UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel("planet_mar_nevoa_omega"));
            Assert.AreEqual(92, UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel("planet_anu_core"));
            Assert.AreEqual(92, UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel("planet_cidadela_final"));
        }

        [Test]
        public void SwordOfDestiny_PreservesRareSocketsAndZeroWeight_AndScalesByHolderLevel()
        {
            var sword = ItemCatalog.Get("wpn_espada_do_destino");
            Assert.IsNotNull(sword);
            Assert.AreEqual(EquipmentRarityTier.Rare, sword.RarityTier);
            Assert.AreEqual(2, sword.GemSlots);
            Assert.AreEqual(0f, sword.Weight, 1e-5f);
            Assert.AreEqual("Models/Weapons/wpn_t4_espada_2m", sword.ResourceModelPath);

            Assert.IsFalse(UniqueWeaponScalingSystem.IsDynamicUniqueWeapon(sword));
            Assert.IsTrue(UniqueWeaponScalingSystem.ScalesStatsByHolderLevel(sword));
            Assert.AreEqual(2, UniqueWeaponScalingSystem.GetUnlockedGemSlots(sword, 1));

            int atk1 = UniqueWeaponScalingSystem.ScaleIntBonus(sword, sword.BonusAtk, 1);
            int atk35 = UniqueWeaponScalingSystem.ScaleIntBonus(sword, sword.BonusAtk, 35);
            int atk75 = UniqueWeaponScalingSystem.ScaleIntBonus(sword, sword.BonusAtk, 75);
            int atk100 = UniqueWeaponScalingSystem.ScaleIntBonus(sword, sword.BonusAtk, 100);
            Assert.Less(atk1, atk35);
            Assert.Less(atk35, atk75);
            Assert.Less(atk75, atk100);
            Assert.AreEqual(108, atk100);
            Assert.AreEqual(15, atk1);

            int mag1 = UniqueWeaponScalingSystem.ScaleIntBonus(sword, sword.BonusMag, 1);
            int mag35 = UniqueWeaponScalingSystem.ScaleIntBonus(sword, sword.BonusMag, 35);
            int mag75 = UniqueWeaponScalingSystem.ScaleIntBonus(sword, sword.BonusMag, 75);
            int mag100 = UniqueWeaponScalingSystem.ScaleIntBonus(sword, sword.BonusMag, 100);
            Assert.Less(mag1, mag35);
            Assert.Less(mag35, mag75);
            Assert.Less(mag75, mag100);
            Assert.AreEqual(68, mag100);
            Assert.AreEqual(10, mag1);

            Assert.Less(UniqueWeaponScalingSystem.ScaleFloatBonus(sword, sword.BonusCritChance, 1), sword.BonusCritChance);
            Assert.AreEqual(0.15f, UniqueWeaponScalingSystem.ScaleFloatBonus(sword, sword.BonusCritChance, 100), 1e-5f);
            Assert.Less(UniqueWeaponScalingSystem.ScaleFloatBonus(sword, sword.BonusHitChance, 1), sword.BonusHitChance);
            Assert.AreEqual(0.12f, UniqueWeaponScalingSystem.ScaleFloatBonus(sword, sword.BonusHitChance, 100), 1e-5f);
        }

        [Test]
        public void ColossusCarapaceBlade_MatchesKharDunBossLevel15Balance()
        {
            var blade = ItemCatalog.Get(BossUniqueItemRules.LaminaCarapacaColossoId);
            Assert.IsNotNull(blade);
            Assert.AreEqual("boss_lamina_carapaca_colosso", blade.Id);
            Assert.AreEqual(EquipmentRarityTier.BossUnique, blade.RarityTier);
            Assert.AreEqual(15, blade.RequiredLevel);
            Assert.AreEqual(35, blade.BonusAtk);
            Assert.AreEqual(0.10f, blade.BonusCritChance, 1e-5f);
            Assert.AreEqual(8, blade.BonusDef);
            Assert.AreEqual(35, blade.BonusMaxHp);
            Assert.AreEqual(2, blade.GemSlots);
            Assert.AreEqual(3.2f, blade.Weight, 1e-5f);
        }

        [Test]
        public void LegendaryHeroWeapons_AreHarmonized_WithHybridRheaAndTrimmedTwins()
        {
            var rhea = ItemCatalog.Get("wpn_leg_quebradora");
            var twins = ItemCatalog.Get("wpn_leg_gemeos");
            var kieran = ItemCatalog.Get("wpn_leg_mercenario");
            var aurelia = ItemCatalog.Get("wpn_leg_paladina_solar");
            var lucien = ItemCatalog.Get("wpn_leg_inquisidor");
            var nyra = ItemCatalog.Get("wpn_leg_hibrida");
            var korr = ItemCatalog.Get("wpn_leg_grao_arquiteto");
            var dante = ItemCatalog.Get("wpn_leg_engenheiro");
            var darian = ItemCatalog.Get("wpn_leg_corsario");

            Assert.IsNotNull(rhea);
            Assert.AreEqual(162, rhea.BonusAtk);
            Assert.AreEqual(124, rhea.BonusMag);
            Assert.AreEqual(18, rhea.BonusDef);
            Assert.AreEqual(12, rhea.BonusMDef);
            Assert.AreEqual(60, rhea.BonusMaxMp);
            Assert.AreEqual(14, rhea.BonusStr);
            Assert.AreEqual(18, rhea.BonusInt);
            Assert.AreEqual(14, rhea.BonusSta);
            Assert.AreEqual(0.16f, rhea.BonusHitChance, 1e-5f);
            Assert.AreEqual(7.2f, rhea.Weight, 1e-5f);

            Assert.IsNotNull(twins);
            Assert.IsNotNull(kieran);
            Assert.AreEqual(42, twins.BonusAtk);
            Assert.AreEqual(112, twins.BonusMag);
            Assert.AreEqual(140, twins.BonusMaxMp);
            Assert.AreEqual(12, twins.BonusInt);
            Assert.AreEqual(0.18f, twins.BonusCritChance, 1e-5f);
            Assert.AreEqual(0.16f, twins.BonusHitChance, 1e-5f);
            Assert.AreEqual(184, kieran.BonusAtk);
            Assert.AreEqual(64, kieran.BonusMag);
            Assert.Less(twins.BonusMag, kieran.BonusAtk, "1H Twins MAG ceiling must stay below 2H Mercenario ATK ceiling.");

            Assert.AreEqual(168, aurelia.BonusAtk);
            Assert.AreEqual(104, aurelia.BonusMag);
            Assert.AreEqual(120, lucien.BonusAtk);
            Assert.AreEqual(96, lucien.BonusMag);
            Assert.AreEqual(118, nyra.BonusAtk);
            Assert.AreEqual(84, nyra.BonusMag);
            Assert.AreEqual(178, korr.BonusAtk);
            Assert.AreEqual(95, korr.BonusMag);
            Assert.AreEqual(174, dante.BonusAtk);
            Assert.AreEqual(164, darian.BonusAtk);
            Assert.AreEqual(82, darian.BonusMag);
        }

        [Test]
        public void AllNineLegendaryWeapons_AreProtectedAndDismantleBlocked_Keeping25HistoricalItems()
        {
            MethodInfo isDismantleBlocked = typeof(BlacksmithEnchantAndDismantleSystem).GetMethod(
                "IsDismantleBlocked",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(isDismantleBlocked, "Expected BlacksmithEnchantAndDismantleSystem.IsDismantleBlocked.");

            foreach (string id in AllNineLegendaryWeaponIds)
            {
                var def = ItemCatalog.Get(id);
                Assert.IsNotNull(def, $"Missing legendary weapon: {id}");
                Assert.IsTrue(UniqueWeaponScalingSystem.IsDynamicUniqueWeapon(def), $"{id} must be a dynamic unique weapon.");
                Assert.IsTrue(HistoricalItemRules.IsUniqueHeroWeapon(def), $"{id} must be marked as a unique hero weapon.");
                Assert.IsTrue(HistoricalItemRules.IsProtected(def), $"{id} must be protected.");
                Assert.IsTrue(HistoricalItemRules.IsProtected(id), $"{id} must be protected by id.");
                Assert.IsFalse(HistoricalItemRules.CanSell(def), $"{id} must block selling.");
                Assert.IsFalse(HistoricalItemRules.CanDiscard(def), $"{id} must block discarding.");
                Assert.IsFalse(HistoricalItemRules.CanListInShop(def), $"{id} must block shop listing.");

                object[] args = { id, def, null };
                bool blocked = (bool)isDismantleBlocked.Invoke(null, args);
                Assert.IsTrue(blocked, $"{id} must return IsDismantleBlocked == true.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(args[2] as string), $"{id} dismantle block must explain why.");
                Assert.IsNull(BlacksmithEnchantAndDismantleSystem.GetDismantlePreview(id), $"{id} must not generate a dismantle preview.");
            }

            Assert.AreEqual(18, HistoricalItemRules.FixedHistoricalIds.Count());
            int historicalCatalogCount = ItemCatalog.All.Count(d => d != null && d.IsStoryBound);
            Assert.AreEqual(25, historicalCatalogCount, "Total historical StoryBound items must remain 25 (18 fixed + 7 Destiny Crystals).");

            int storyBoundLegendaries = AllNineLegendaryWeaponIds.Count(id => ItemCatalog.Get(id).IsStoryBound);
            Assert.AreEqual(1, storyBoundLegendaries, "Only wpn_leg_grao_arquiteto among the 9 wpn_leg_* should be StoryBound.");
            Assert.IsTrue(ItemCatalog.Get("wpn_leg_grao_arquiteto").IsStoryBound);
        }

        [Test]
        public void UniqueWeaponPassiveEffects_ApplyCombatModifiersAndQueryHelpers()
        {
            var quebradora = new GearPassiveSummary();
            UniqueWeaponPassiveEffects.ApplyToGearPassives("wpn_leg_quebradora", quebradora);
            Assert.AreEqual(0.40f, quebradora.DefPenetrationPercent, 1e-5f);
            Assert.AreEqual(1.5f, quebradora.KnockbackBonusMeters, 1e-5f);

            var mercenario = new GearPassiveSummary();
            UniqueWeaponPassiveEffects.ApplyToGearPassives("  WPN_LEG_MERCENARIO ", mercenario);
            Assert.AreEqual(0.50f, mercenario.CritDamageBonusPercent, 1e-5f);

            var corsario = new GearPassiveSummary();
            UniqueWeaponPassiveEffects.ApplyToGearPassives("wpn_leg_corsario", corsario);
            Assert.AreEqual(0.25f, corsario.BonusDropRatePercent, 1e-5f);

            var colosso = new GearPassiveSummary();
            UniqueWeaponPassiveEffects.ApplyToGearPassives(BossUniqueItemRules.LaminaCarapacaColossoId, colosso);
            Assert.AreEqual(0.15f, colosso.DefPenetrationPercent, 1e-5f);

            // Null-safe and unknown id safety
            UniqueWeaponPassiveEffects.ApplyToGearPassives("wpn_leg_quebradora", null);
            var unknown = new GearPassiveSummary();
            UniqueWeaponPassiveEffects.ApplyToGearPassives("unknown_weapon", unknown);
            Assert.AreEqual(0f, unknown.DefPenetrationPercent, 1e-5f);
            Assert.AreEqual(0f, unknown.KnockbackBonusMeters, 1e-5f);
            Assert.AreEqual(0f, unknown.CritDamageBonusPercent, 1e-5f);
            Assert.AreEqual(0f, unknown.BonusDropRatePercent, 1e-5f);

            Assert.AreEqual(1, UniqueWeaponPassiveEffects.GetSkillBonusRange("wpn_leg_paladina_solar"));
            Assert.AreEqual(0, UniqueWeaponPassiveEffects.GetSkillBonusRange("wpn_leg_quebradora"));
            Assert.AreEqual(0.40f, UniqueWeaponPassiveEffects.GetLightDamageBonusPercent("wpn_leg_paladina_solar"), 1e-5f);
            Assert.AreEqual(0f, UniqueWeaponPassiveEffects.GetLightDamageBonusPercent("wpn_leg_mercenario"), 1e-5f);
            Assert.AreEqual(0.45f, UniqueWeaponPassiveEffects.GetSkillchainLv34Bonus("wpn_leg_grao_arquiteto"), 1e-5f);
            Assert.AreEqual(0f, UniqueWeaponPassiveEffects.GetSkillchainLv34Bonus("wpn_leg_corsario"), 1e-5f);
            Assert.AreEqual(1.0f, UniqueWeaponPassiveEffects.GetMagicBurstExtraPercent("wpn_leg_gemeos"), 1e-5f);
            Assert.AreEqual(0f, UniqueWeaponPassiveEffects.GetMagicBurstExtraPercent("wpn_leg_gemeos_fake"), 1e-5f);
            Assert.AreEqual(1.0f, UniqueWeaponPassiveEffects.GetHeadshotDamageBonusPercent("wpn_leg_engenheiro"), 1e-5f);
            Assert.AreEqual(0f, UniqueWeaponPassiveEffects.GetHeadshotDamageBonusPercent("wpn_leg_inquisidor"), 1e-5f);

            Assert.IsTrue(UniqueWeaponPassiveEffects.HasUniqueCombatPassive("wpn_leg_quebradora"));
            Assert.IsTrue(UniqueWeaponPassiveEffects.HasUniqueCombatPassive("wpn_leg_mercenario"));
            Assert.IsTrue(UniqueWeaponPassiveEffects.HasUniqueCombatPassive("wpn_leg_corsario"));
            Assert.IsTrue(UniqueWeaponPassiveEffects.HasUniqueCombatPassive("boss_lamina_carapaca_colosso"));
            Assert.IsTrue(UniqueWeaponPassiveEffects.HasUniqueCombatPassive("wpn_leg_paladina_solar"));
            Assert.IsTrue(UniqueWeaponPassiveEffects.HasUniqueCombatPassive("wpn_leg_grao_arquiteto"));
            Assert.IsTrue(UniqueWeaponPassiveEffects.HasUniqueCombatPassive("wpn_leg_gemeos"));
            Assert.IsTrue(UniqueWeaponPassiveEffects.HasUniqueCombatPassive("wpn_leg_engenheiro"));
            Assert.IsFalse(UniqueWeaponPassiveEffects.HasUniqueCombatPassive("wpn_leg_inquisidor"));
            Assert.IsFalse(UniqueWeaponPassiveEffects.HasUniqueCombatPassive(null));
        }

        [Test]
        public void Level1ScalingParity_CombatMasteryDualWieldExcludedDef_AndHoverComparison()
        {
            var quebradora = ItemCatalog.Get("wpn_leg_quebradora");
            var inquisidor = ItemCatalog.Get("wpn_leg_inquisidor");
            var hibrida = ItemCatalog.Get("wpn_leg_hibrida");
            var destinySword = ItemCatalog.Get("wpn_espada_do_destino");

            int qAtkLv1 = UniqueWeaponScalingSystem.ScaleIntBonus(quebradora, quebradora.BonusAtk, 1);
            int qMagLv1 = UniqueWeaponScalingSystem.ScaleIntBonus(quebradora, quebradora.BonusMag, 1);
            Assert.AreEqual(23, qAtkLv1);
            Assert.AreEqual(17, qMagLv1);

            // Mastery bonus at Lv.1 uses scaled weapon stats (not raw 162/124)
            var uMastery = CreateBaselineUnit(1);
            uMastery.EquippedWeaponId = quebradora.Id;
            var job = JobCatalog.Get(uMastery.ActiveJob);
            int expectedAtkNoMastery = Math.Max(1, (int)Math.Round((uMastery.BaseAtk + uMastery.StrDelta * 2 + qAtkLv1) * job.AtkMultiplier));
            int expectedMagNoMastery = Math.Max(1, (int)Math.Round((uMastery.BaseMag + uMastery.IntDelta * 2 + qMagLv1) * job.MagMultiplier));
            Assert.AreEqual(expectedAtkNoMastery, uMastery.EffectiveAtk);
            Assert.AreEqual(expectedMagNoMastery, uMastery.EffectiveMag);

            uMastery.ActiveWeaponMasteryDamageMult = 1.50f;
            int expectedAtkMastery = Math.Max(1, (int)Math.Round((uMastery.BaseAtk + uMastery.StrDelta * 2 + qAtkLv1 + (int)Math.Round(qAtkLv1 * 0.50f)) * job.AtkMultiplier));
            int expectedMagMastery = Math.Max(1, (int)Math.Round((uMastery.BaseMag + uMastery.IntDelta * 2 + qMagLv1 + (int)Math.Round(qMagLv1 * 0.50f)) * job.MagMultiplier));
            int rawLeakAtkMastery = Math.Max(1, (int)Math.Round((uMastery.BaseAtk + uMastery.StrDelta * 2 + qAtkLv1 + (int)Math.Round(quebradora.BonusAtk * 0.50f)) * job.AtkMultiplier));
            Assert.AreEqual(expectedAtkMastery, uMastery.EffectiveAtk);
            Assert.AreEqual(expectedMagMastery, uMastery.EffectiveMag);
            Assert.Less(uMastery.EffectiveAtk, rawLeakAtkMastery, "Lv.1 mastery must not leak raw Lv.100 ATK.");

            // Dual-wield synergy bonus at Lv.1 uses scaled 1H stats (not raw 120 + 118 = 238)
            var uDw = CreateBaselineUnit(1);
            uDw.EquippedWeaponId = inquisidor.Id;
            uDw.EquippedShieldOrOffhandId = hibrida.Id;
            Assert.IsTrue(uDw.IsDualWieldingTwoWeapons);
            int inqAtkLv1 = UniqueWeaponScalingSystem.ScaleIntBonus(inquisidor, inquisidor.BonusAtk, 1);
            int hibAtkLv1 = UniqueWeaponScalingSystem.ScaleIntBonus(hibrida, hibrida.BonusAtk, 1);
            int inqMagLv1 = UniqueWeaponScalingSystem.ScaleIntBonus(inquisidor, inquisidor.BonusMag, 1);
            int hibMagLv1 = UniqueWeaponScalingSystem.ScaleIntBonus(hibrida, hibrida.BonusMag, 1);
            int dwAtkSynergy = Math.Max(2, (int)Math.Round((inqAtkLv1 + hibAtkLv1) * 0.15f));
            int dwMagSynergy = Math.Max(2, (int)Math.Round((inqMagLv1 + hibMagLv1) * 0.15f));
            int expectedDwAtk = Math.Max(1, (int)Math.Round((uDw.BaseAtk + uDw.StrDelta * 2 + inqAtkLv1 + hibAtkLv1 + dwAtkSynergy) * job.AtkMultiplier));
            int expectedDwMag = Math.Max(1, (int)Math.Round((uDw.BaseMag + uDw.IntDelta * 2 + inqMagLv1 + hibMagLv1 + dwMagSynergy) * job.MagMultiplier));
            Assert.AreEqual(expectedDwAtk, uDw.EffectiveAtk);
            Assert.AreEqual(expectedDwMag, uDw.EffectiveMag);

            // Dual-wield excluded DEF must scale wpn_espada_do_destino DEF too (zero net DEF penalty at Lv.1)
            var uBare = CreateBaselineUnit(1);
            var uDwDef = CreateBaselineUnit(1);
            uDwDef.EquippedWeaponId = destinySword.Id;
            uDwDef.EquippedShieldOrOffhandId = inquisidor.Id;
            Assert.IsTrue(uDwDef.IsDualWieldingTwoWeapons);
            Assert.AreEqual(uBare.EffectiveDef, uDwDef.EffectiveDef, "Dual-wield DEF exclusion must use scaled DEF so Lv.1 never suffers a negative DEF leak.");

            // Hover comparison reflects Lv.1 scaled ATK/MAG for wpn_leg_quebradora (not raw 162/124)
            var compLv1 = ItemHoverComparisonEngine.BuildComparison(quebradora, uBare);
            Assert.AreEqual(qAtkLv1, FindStatLine(compLv1, "ATQ").CandidateValue, 1e-4f);
            Assert.AreEqual(qMagLv1, FindStatLine(compLv1, "MAG").CandidateValue, 1e-4f);

            var uLv100 = CreateBaselineUnit(100);
            var compLv100 = ItemHoverComparisonEngine.BuildComparison(quebradora, uLv100);
            Assert.AreEqual(162f, FindStatLine(compLv100, "ATQ").CandidateValue, 1e-4f);
            Assert.AreEqual(124f, FindStatLine(compLv100, "MAG").CandidateValue, 1e-4f);

            var compNoHolder = ItemHoverComparisonEngine.BuildComparison(quebradora, null);
            Assert.AreEqual(162f, FindStatLine(compNoHolder, "ATQ").CandidateValue, 1e-4f);
            Assert.AreEqual(124f, FindStatLine(compNoHolder, "MAG").CandidateValue, 1e-4f);
        }
    }
}
