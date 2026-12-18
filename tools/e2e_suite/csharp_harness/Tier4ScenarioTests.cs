using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.E2EHarness
{
    public sealed class Tier4ScenarioTests : IE2ETestModule
    {
        public void Register(IDictionary<string, Func<E2EContext, E2ECaseResult>> tests)
        {
            tests["T4-SC-02"] = Test_T4_SC_02_Full22Class19WeaponCombatShowcase;
            tests["T4-SC-03"] = Test_T4_SC_03_FullLv1To100ProgressionTtkLootForge;
            tests["T4-SC-04"] = Test_T4_SC_04_CompleteCosmicExplorationLoop;
            tests["T4-SC-05"] = Test_T4_SC_05_SequentialSixChapterCampaignWalkthrough;
            tests["T4-SC-06"] = Test_T4_SC_06_HighPressureBossCombatStressWorkload;
            tests["T4-SC-07"] = Test_T4_SC_07_MultiSlotSaveIsolationAndLegacyMigration;
        }

        // ---------------------------------------------------------------------
        // T4-SC-02: Full 22-Class x 19-Weapon Combat Showcase & Cast Rotation
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T4_SC_02_Full22Class19WeaponCombatShowcase(E2EContext ctx)
        {
            const string id = "T4-SC-02";
            List<string> issues = new List<string>();

            // Step 1: Cycle all 17 non-None WeaponKinds through 3-hit combos at 1.0x / 1.4x / 1.9x
            MethodInfo[] visMethods = ctx.Resolver.FindMethods(typeof(AttackTimingRules), "NextVisualComboStep", includeInstance: false);
            bool hasVisualCombo = visMethods.Length > 0;
            if (!hasVisualCombo)
                issues.Add("missing:AttackTimingRules.NextVisualComboStep");

            float[] speedProbes = new float[] { 1.0f, 1.4f, 1.9f };
            WeaponKind[] allKinds = (WeaponKind[])Enum.GetValues(typeof(WeaponKind));
            int weaponsChecked = 0;
            for (int w = 0; w < allKinds.Length; w++)
            {
                WeaponKind wk = allKinds[w];
                if (wk == WeaponKind.None) continue;
                weaponsChecked++;
                WeaponBasicAttackProfile prof = WeaponBasicAttackDynamics.ResolveForWeaponKind(wk);
                string hint = prof != null ? (prof.PreferredClipHint ?? "") : "";
                if (hint.IndexOf("blessing", StringComparison.OrdinalIgnoreCase) >= 0)
                    issues.Add("weapon_blessing:" + wk);
                if ((wk == WeaponKind.Rifle || wk == WeaponKind.DualPistols) &&
                    string.Equals(hint.Trim(), "Shooting Arrow", StringComparison.OrdinalIgnoreCase))
                    issues.Add("weapon_bow_hint_on_firearm:" + wk);

                if (hasVisualCombo)
                {
                    for (int spIdx = 0; spIdx < speedProbes.Length; spIdx++)
                    {
                        float cycle = 1.0f / speedProbes[spIdx];
                        int s1, s2, s3;
                        bool u4;
                        string err;
                        if (!E2E2ContractHelpers.TryInvokeNextVisualComboStep(ctx, 0, 0.2f, cycle, 3, out s1, out u4, out err) ||
                            !E2E2ContractHelpers.TryInvokeNextVisualComboStep(ctx, s1, 0.2f, cycle, 3, out s2, out u4, out err) ||
                            !E2E2ContractHelpers.TryInvokeNextVisualComboStep(ctx, s2, 0.2f, cycle, 3, out s3, out u4, out err) ||
                            s1 != 1 || s2 != 2 || s3 != 0)
                        {
                            issues.Add("visual_cycle_failed:" + wk + "@" + speedProbes[spIdx] + "x");
                            break;
                        }
                    }
                }
            }

            // Step 2: All 22 Arcana classes -> >=8 skills, 0 intra-class anim & VFX repeats, M/F clips on disk, >=24 archetypes
            int archCount = Enum.GetValues(typeof(SkillVfxArchetype)).Length;
            if (archCount < 24) issues.Add("vfx_archetypes=" + archCount + "(<24)");

            Type catType = typeof(ArcanaClassAnimationProfileCatalog);
            Type spType = typeof(ArcanaSpellAnimationSpec);
            MethodInfo spell3Arg = ctx.Resolver.FindMethod(catType, "ResolveSpellAnimation", new Type[] { typeof(string), typeof(string), typeof(bool) }, staticOnly: true)
                ?? ctx.Resolver.FindMethod(catType, "ResolveSpellAnimationForGender", new Type[] { typeof(string), typeof(string), typeof(bool) }, staticOnly: true);
            bool spellHasFemale = spType.GetProperty("FemaleClipName") != null || spType.GetField("FemaleClipName") != null;
            if (spell3Arg == null && !spellHasFemale)
                issues.Add("missing:MF_skill_animation_API");

            int classesUnder8 = 0;
            int animRepeatClasses = 0;
            int vfxRepeatClasses = 0;
            int mfIdentical = 0;
            int missingClips = 0;
            List<string> iconGroupPairs = new List<string>();
            int missingIcons = 0;

            foreach (ArcanaClassDefinition cls in AetherChroniclesCatalog.AllClasses)
            {
                if (cls.ActiveSkills.Count < 8) classesUnder8++;
                HashSet<string> clips = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                List<string> skIds = new List<string>();
                List<string> iconEntries = new List<string>();

                for (int s = 0; s < cls.ActiveSkills.Count; s++)
                {
                    string skId = cls.ActiveSkills[s].Id;
                    skIds.Add(skId);
                    ArcanaSpellAnimationSpec sp = ArcanaClassAnimationProfileCatalog.ResolveSpellAnimation(skId, cls.Id);
                    if (sp != null && !string.IsNullOrWhiteSpace(sp.ClipName))
                        clips.Add(sp.ClipName);

                    if (spell3Arg != null || spellHasFemale)
                    {
                        string mc = spell3Arg != null
                            ? E2E2ContractHelpers.ExtractClipNameFromSpecOrString(ctx, spell3Arg.Invoke(null, new object[] { skId, cls.Id, false }))
                            : (sp != null ? (sp.ClipName ?? "") : "");
                        string fc = spell3Arg != null
                            ? E2E2ContractHelpers.ExtractClipNameFromSpecOrString(ctx, spell3Arg.Invoke(null, new object[] { skId, cls.Id, true }))
                            : (sp != null ? (Convert.ToString(ctx.Resolver.GetMemberValue(sp, "FemaleClipName"), CultureInfo.InvariantCulture) ?? "") : "");
                        if (string.IsNullOrEmpty(mc) || string.IsNullOrEmpty(fc) || string.Equals(mc, fc, StringComparison.OrdinalIgnoreCase))
                            mfIdentical++;
                        if (!string.IsNullOrEmpty(mc) && !ctx.ResourceExists("Animations/Hero/" + mc + ".fbx")) missingClips++;
                        if (!string.IsNullOrEmpty(fc) && !ctx.ResourceExists("Animations/Hero/" + fc + ".fbx")) missingClips++;
                    }

                    string thumb = SkillTreeSystem.ResolveUniqueSkillThumbnailPath(skId);
                    if (string.IsNullOrWhiteSpace(thumb))
                        thumb = "Textures/UI/Skills/" + ClassSkillBarAndCooldownSystem.ResolveIconKey(skId);
                    string cleanThumb = thumb.Replace('\\', '/').TrimStart('/');
                    if (!ctx.ResourceExists(cleanThumb + ".png")) missingIcons++;
                    iconEntries.Add(MiniJson.Obj(("skill", MiniJson.Str(skId)), ("path", MiniJson.Str(cleanThumb))));
                }
                iconGroupPairs.Add(MiniJson.Str(cls.Id) + ":" + MiniJson.RawArray(iconEntries));

                if (clips.Count < cls.ActiveSkills.Count) animRepeatClasses++;
                List<string> dupes;
                if (!SkillVfxArchetypeCatalog.ValidateHotbarDiversity(skIds, out dupes) && dupes != null && dupes.Count > 0)
                    vfxRepeatClasses++;
            }

            if (classesUnder8 > 0) issues.Add(classesUnder8 + "/22_classes_have_<8_skills");
            if (animRepeatClasses > 0) issues.Add(animRepeatClasses + "/22_classes_repeat_skill_anims");
            if (vfxRepeatClasses > 0) issues.Add(vfxRepeatClasses + "/22_classes_repeat_VFX_archetypes");
            if (mfIdentical > 0) issues.Add(mfIdentical + "_identical_MF_skill_clips");
            if (missingClips > 0) issues.Add(missingClips + "_missing_Hero_FBXs");
            if (missingIcons > 0) issues.Add(missingIcons + "_missing_skill_icon_PNGs");

            // Step 3: Execute full cast rotation (ResolveSpec -> ComputeEffectiveCastSeconds -> TryAdvanceCast w/ 2x pushback -> Completed) across all 8 physics ultimates
            Type castRules = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.SkillCastRules");
            Type stateType = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.ActiveCastState");
            int completedUltimates = 0;
            if (castRules == null || stateType == null)
            {
                issues.Add("missing:SkillCastRules/ActiveCastState");
            }
            else
            {
                MethodInfo advance = E2E2ContractHelpers.FindTryAdvanceCastMethod(ctx, castRules);
                if (advance == null)
                {
                    issues.Add("missing:TryAdvanceCast_6arg");
                }
                else
                {
                    CombatUnitState hero = new CombatUnitState { Dexterity = 25, SpeedStat = 20 };
                    for (int i = 0; i < E2E2ContractHelpers.CanonicalPhysicsCastSpellIds.Length; i++)
                    {
                        string sid = E2E2ContractHelpers.CanonicalPhysicsCastSpellIds[i];
                        object spec;
                        string err;
                        if (!E2E2ContractHelpers.TryResolveCastSpec(ctx, castRules, sid, 60, 32, "Area", out spec, out err) || spec == null)
                        {
                            issues.Add("cast_spec_missing:" + sid);
                            continue;
                        }
                        float baseSec = Convert.ToSingle(ctx.Resolver.GetMemberValue(spec, "BaseCastSeconds") ?? 0f, CultureInfo.InvariantCulture);
                        if (baseSec < 1.0f || baseSec > 2.4f)
                        {
                            issues.Add("cast_base_out_of_range:" + sid + "(" + baseSec + ")");
                            continue;
                        }
                        object effObj;
                        if (!ctx.Resolver.TryInvokeStatic(castRules, "ComputeEffectiveCastSeconds", new object[] { hero, baseSec }, out effObj, out err))
                        {
                            issues.Add("eff_cast_failed:" + sid);
                            continue;
                        }
                        float effSec = Convert.ToSingle(effObj, CultureInfo.InvariantCulture);
                        object st = E2E2ContractHelpers.CreateActiveCastState(ctx, castRules, stateType, spec, effSec);
                        if (st == null) { issues.Add("state_init_failed:" + sid); continue; }

                        string phase = "";
                        for (int tick = 0; tick < 50; tick++)
                        {
                            object[] args = new object[] { st, 0.10f, false, false, tick == 1 || tick == 3, null };
                            advance.Invoke(null, args);
                            st = args[0];
                            phase = Convert.ToString(args[5], CultureInfo.InvariantCulture) ?? "";
                            if (string.Equals(phase, "Completed", StringComparison.OrdinalIgnoreCase)) break;
                        }
                        if (string.Equals(phase, "Completed", StringComparison.OrdinalIgnoreCase))
                            completedUltimates++;
                        else
                            issues.Add("cast_did_not_complete:" + sid + "(phase=" + phase + ")");
                    }
                }
            }

            string ev = MiniJson.Obj(
                ("weapons_checked", MiniJson.Int(weaponsChecked)),
                ("vfx_archetypes", MiniJson.Int(archCount)),
                ("classes_under_8_skills", MiniJson.Int(classesUnder8)),
                ("anim_repeat_classes", MiniJson.Int(animRepeatClasses)),
                ("vfx_repeat_classes", MiniJson.Int(vfxRepeatClasses)),
                ("completed_physics_ultimates", MiniJson.Int(completedUltimates)),
                ("issues", MiniJson.StrArray(issues.Take(16))),
                ("icon_groups", "{" + string.Join(",", iconGroupPairs) + "}")
            );
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M2", "22-Class x 19-Weapon combat showcase failed (" + issues.Count + " issues): " + string.Join("; ", issues.Take(6)), ev);
            return ctx.Pass(id, "Full 22-class x 17-WeaponKind combat showcase & 8/8 physics-defying cast rotations verified cleanly", ev);
        }

        // ---------------------------------------------------------------------
        // T4-SC-03: Full Lv. 1 -> Lv. 100 Hero Progression, TTK, Loot & Forge
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T4_SC_03_FullLv1To100ProgressionTtkLootForge(E2EContext ctx)
        {
            const string id = "T4-SC-03";
            List<string> issues = new List<string>();
            int[] milestones = new int[] { 1, 10, 18, 28, 40, 58, 72, 95, 100 };

            // 1. Monotonic curve across Lv.1->100 (especially 10->11 cliff!)
            for (int lv = 1; lv <= 99; lv++)
            {
                CombatUnitState e0 = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(lv);
                CombatUnitState e1 = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(lv + 1);
                if (e1.BaseMaxHp < e0.BaseMaxHp || e1.BaseDef < e0.BaseDef)
                {
                    issues.Add("EarlyCurve_drop_Lv" + lv + "->" + (lv + 1));
                    break;
                }
                BalancedEnemySnapshot s0 = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv);
                BalancedEnemySnapshot s1 = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv + 1);
                if (s1.MaxHp < s0.MaxHp || s1.Def < s0.Def || s1.XpReward < s0.XpReward || s1.SovereignsReward < s0.SovereignsReward)
                {
                    issues.Add("ProgCurve_drop_Lv" + lv + "->" + (lv + 1));
                    break;
                }
                if (ProgressionBalanceCurve.XpRequiredForLevel(lv + 1) <= ProgressionBalanceCurve.XpRequiredForLevel(lv))
                {
                    issues.Add("XpReq_non_monotonic_Lv" + lv);
                    break;
                }
            }

            // 2. Smooth solo ARPG TTK across Bands 1-4 (HeroWon == true & fluid duration)
            var ttkChecks = new (int lv, double maxSec)[]
            {
                (1, 18.0), (10, 18.0), (18, 22.0), (28, 22.0), (40, 28.0), (58, 28.0), (72, 28.0), (95, 36.0)
            };
            for (int i = 0; i < ttkChecks.Length; i++)
            {
                int lv = ttkChecks[i].lv;
                CombatUnitState bench = ProgressionBalanceCurve.CreateBenchmarkHeroForLevel(lv, true);
                MidEndgameDuelSimulationResult sim = ProgressionBalanceCurve.SimulateBandEncounter(lv, true, true, false);
                double ttk = sim.RoundsElapsed * AttackSpeedRules.IntervalSeconds(bench);
                if (!sim.HeroWon || ttk < 3.0 || ttk > ttkChecks[i].maxSec)
                    issues.Add("TTK_Lv" + lv + "(win=" + sim.HeroWon + ",s=" + ttk.ToString("F1", CultureInfo.InvariantCulture) + ")");
            }
            // Also check EarlyDuel Lv.10 specifically for 92.4s spike
            CombatUnitState h10 = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(10);
            CombatUnitState m10 = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(10);
            int d10 = Math.Max(1, CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(10, 10, h10.BaseAtk, m10.BaseDef));
            double earlyTtk10 = Math.Ceiling((double)m10.BaseMaxHp / d10) * AttackSpeedRules.IntervalSeconds(h10);
            if (earlyTtk10 > 18.0) issues.Add("EarlyTTK_Lv10_spike=" + earlyTtk10.ToString("F1", CultureInfo.InvariantCulture) + "s");

            // 3. MonsterAttackRules Lv.1-2 vs Lv.3+ damage
            MethodInfo m4 = ctx.Resolver.FindMethod(typeof(MonsterAttackRules), "ResolveHitDamage", new Type[] { typeof(MonsterCombatRank), typeof(int), typeof(int), typeof(int) }, staticOnly: true);
            MethodInfo m3 = ctx.Resolver.FindMethod(typeof(MonsterAttackRules), "ResolveHitDamage", new Type[] { typeof(MonsterCombatRank), typeof(int), typeof(int) }, staticOnly: true);
            if (m4 == null && m3 == null)
            {
                issues.Add("MonsterAttackRules_missing_level_aware_overload");
            }
            else
            {
                int lv2Dmg = m4 != null
                    ? Convert.ToInt32(m4.Invoke(null, new object[] { MonsterCombatRank.Soldier, 25, 2, 2 }), CultureInfo.InvariantCulture)
                    : Convert.ToInt32(m3.Invoke(null, new object[] { MonsterCombatRank.Soldier, 25, 2 }), CultureInfo.InvariantCulture);
                int lv5Dmg = m4 != null
                    ? Convert.ToInt32(m4.Invoke(null, new object[] { MonsterCombatRank.Soldier, 25, 5, 5 }), CultureInfo.InvariantCulture)
                    : Convert.ToInt32(m3.Invoke(null, new object[] { MonsterCombatRank.Soldier, 25, 5 }), CultureInfo.InvariantCulture);
                if (lv2Dmg != 1 || lv5Dmg <= 1)
                    issues.Add("MonsterAttackRules_scope_broken(lv2=" + lv2Dmg + ",lv5=" + lv5Dmg + ")");
            }

            // 4. Gray-mob LevelGapRewardPolicy
            if (LevelGapRewardPolicy.GrantsKillRewards(28, 26, MonsterCombatRank.Soldier) ||
                !LevelGapRewardPolicy.GrantsKillRewards(28, 27, MonsterCombatRank.Soldier) ||
                !LevelGapRewardPolicy.GrantsKillRewards(28, 10, MonsterCombatRank.UniqueBoss))
                issues.Add("LevelGapRewardPolicy_broken");

            // 5. 2-level preview drop tiers
            if (MonsterEquipmentDropRules.ResolveTierForLevel(12) != 1 ||
                MonsterEquipmentDropRules.ResolveTierForLevel(13) != 2 ||
                MonsterEquipmentDropRules.ResolveTierForLevel(86) != 6)
                issues.Add("DropTier_2level_preview_misaligned");

            // 6. Auto-enhance <= +3 + step-by-step Blacksmith +3->+11 on T6 weapon funded by simulated kills
            ItemDefinition t6Wpn = E2E2ContractHelpers.FindFirstT6Weapon();
            if (t6Wpn == null) return ctx.Error(id, "No T6 weapon in ItemCatalog.All");

            WeaponEnchantProgressState autoState = new WeaponEnchantProgressState();
            BlacksmithEnchantAndDismantleSystem.AwardMonsterKillWeaponXp(autoState, t6Wpn.Id, 1_500_000);
            int autoLv = autoState.GetEnhanceLevel(t6Wpn.Id);
            if (autoLv > 3) issues.Add("auto_enhance_reached_+" + autoLv + "(cap_+3)");

            BlacksmithUpgradeCost c11 = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost(t6Wpn.Id, 10);
            if (c11 == null || c11.SovereignCost > 75000)
                issues.Add("T6_+11_SOB=" + (c11 != null ? c11.SovereignCost : -1) + "(>75000)");

            WeaponEnchantProgressState forgeSt = new WeaponEnchantProgressState();
            forgeSt.GetOrCreate(t6Wpn.Id).EnhanceLevel = 3;
            BalancedEnemySnapshot boss95 = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(95, true, false);
            InventorySystem inv = new InventorySystem();
            inv.Gold = boss95.SovereignsReward * 150;
            int dust = Math.Max(6000, boss95.CrystalDustReward * 150);
            int metals = 50000, minerals = 50000;
            Random rng = new Random(100);
            for (int cur = 3; cur < 11; cur++)
            {
                BlacksmithUpgradeResult r = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(
                    forgeSt, inv, ref metals, ref minerals, ref dust, t6Wpn.Id, rng, 0.0, 1.0);
                if (!r.Ok || forgeSt.GetEnhanceLevel(t6Wpn.Id) != cur + 1)
                {
                    issues.Add("Forge_step_+" + (cur + 1) + "_failed");
                    break;
                }
            }

            // 7. Miragem Lv.44 -> 54 bridge (<= 48)
            int miragemMin = MiragemWorldData.GetEnemySpawns().Min(s => s.Level);
            if (miragemMin > 48) issues.Add("Miragem_min_level=" + miragemMin + "(>48)");

            string ev = MiniJson.Obj(
                ("milestones_count", MiniJson.Int(milestones.Length)),
                ("early_ttk_lv10", MiniJson.Num(Math.Round(earlyTtk10, 2))),
                ("auto_enhance_lv", MiniJson.Int(autoLv)),
                ("t6_plus11_sob", MiniJson.Int(c11 != null ? c11.SovereignCost : -1)),
                ("forged_lv", MiniJson.Int(forgeSt.GetEnhanceLevel(t6Wpn.Id))),
                ("miragem_min_lv", MiniJson.Int(miragemMin)),
                ("issues", MiniJson.StrArray(issues.Take(15)))
            );
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "Lv.1->100 lifecycle failed (" + issues.Count + " issues): " + string.Join("; ", issues.Take(6)), ev);
            return ctx.Pass(id, "Full Lv.1->100 progression, TTK, MonsterAttackRules, LevelGap, drops, +3 cap -> +11 Forge, and Miragem bridge verified", ev);
        }

        // ---------------------------------------------------------------------
        // T4-SC-04: Complete Cosmic Exploration Loop
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T4_SC_04_CompleteCosmicExplorationLoop(E2EContext ctx)
        {
            const string id = "T4-SC-04";
            List<string> issues = new List<string>();

            // 1. 72 distinct ship skills across 19+ ships
            IReadOnlyDictionary<string, List<ShipUniqueSkillDefinition>> shipSets = ShipUniqueSkillCatalog.GetAllShipSkillSets();
            HashSet<string> distinctShipIcons = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int shipSkillTotal = 0;
            foreach (KeyValuePair<string, List<ShipUniqueSkillDefinition>> kv in shipSets)
            {
                foreach (ShipUniqueSkillDefinition sk in kv.Value)
                {
                    shipSkillTotal++;
                    string ip = (sk.IconResourcePath ?? "").Replace('\\', '/').TrimStart('/');
                    if (!string.IsNullOrEmpty(ip)) distinctShipIcons.Add(ip);
                }
            }
            if (shipSets.Count < 19 || shipSkillTotal < 72 || distinctShipIcons.Count < shipSkillTotal)
                issues.Add("ShipIcons=" + distinctShipIcons.Count + "/" + shipSkillTotal);

            // 2. Terra Nova SquadBattleSession 30-tick RTS sim + Citadel Lv.1 -> 5
            SquadBattleSession rts = SquadBattleSession.CreatePlanetaryConquest("planet_terra_nova", "Terra Nova", 2, null, "E2EHero", SquadAiDifficulty.Normal, 2026);
            for (int t = 0; t < 30; t++) rts.Advance(0.05f);
            SquadPlayerState human = rts.Sim.Player(SquadFaction.Expedition);
            human.Minerals = 50000;
            human.Metals = 50000;
            for (int lv = 2; lv <= 5; lv++)
            {
                if (rts.Sim.TryUpgradeStructure(SquadFaction.Expedition, SquadStructureBranch.Citadel) != SquadCommandResult.Ok)
                {
                    issues.Add("TerraNova_Citadel_upgrade_" + lv + "_failed");
                    break;
                }
            }
            if (human.GetStructureLevel(SquadStructureBranch.Citadel) != 5)
                issues.Add("TerraNova_Citadel_final_lv!=5");

            // 3. Aurea Nexo 9 districts / 14 stations
            List<AureaNexoAssetSlotSpec> citySlots = AureaNexoWorldData.GetCityAssetSlots();
            HashSet<AureaNexoDistrict> districts = new HashSet<AureaNexoDistrict>();
            HashSet<AureaNexoStationKind> stations = new HashSet<AureaNexoStationKind>();
            for (int i = 0; i < citySlots.Count; i++)
            {
                districts.Add(citySlots[i].District);
                if (citySlots[i].StationKind != AureaNexoStationKind.None) stations.Add(citySlots[i].StationKind);
            }
            if (districts.Count < 9 || stations.Count < 14)
                issues.Add("AureaNexo_districts=" + districts.Count + "_stations=" + stations.Count);

            // 4. Dream World tier transitions + Deck 3 ticket cleared on ForceAwake (ALWAYS reset in finally!)
            try
            {
                DreamWorldState.ResetForTests();
                DreamReturnTicket deck3 = DreamWorldRules.MakeTicket("Scene_MotherShip_Base", "mothership_hub", "Socket_L3_CaptainCabin", 10f, 3f, 0f, 90f);
                DreamWorldState.Begin(deck3, 1);
                if (DreamWorldState.Tier != DreamTier.Errante) issues.Add("Dream_Tier1!=Errante");
                DreamWorldState.Begin(deck3, 4);
                if (DreamWorldState.Tier != DreamTier.Lucido) issues.Add("Dream_Tier4!=Lucido");
                DreamWorldState.Begin(deck3, 7);
                if (DreamWorldState.Tier != DreamTier.Pesadelo) issues.Add("Dream_Tier7!=Pesadelo");
                DreamWorldState.ForceAwake();
                if (DreamWorldState.IsDreaming || DreamWorldState.Ticket.IsValid)
                    issues.Add("Dream_ForceAwake_did_not_clear_Deck3_ticket");
            }
            finally
            {
                DreamWorldState.ResetForTests();
            }

            // 5. CosmicMapPathMinigameSystem: 5 winning boards -> 5/5 pieces -> unlock planet_secret_aether & arconte_eter
            Type cosmicType = ctx.Resolver.FindType("PlanetDiscover.Core.Cosmos.CosmicMapPathMinigameSystem");
            int boardsWon = 0;
            if (cosmicType == null)
            {
                issues.Add("missing:CosmicMapPathMinigameSystem");
            }
            else
            {
                for (int b = 0; b < 5; b++)
                {
                    object board = E2E2ContractHelpers.TryStartCosmicMinigameBoard(ctx, cosmicType, 4000 + b);
                    bool[,] grid;
                    if (board == null || !E2E2ContractHelpers.TryReadCosmicBoardGrid(ctx, cosmicType, board, 8, 4, out grid))
                    {
                        issues.Add("CosmicMap_board_" + b + "_unreadable");
                        break;
                    }
                    object lastRes = null;
                    string err = "";
                    bool ok = true;
                    for (int r = 0; r < 8; r++)
                    {
                        int safeCol = -1;
                        for (int c = 0; c < 4; c++) { if (grid[r, c]) { safeCol = c; break; } }
                        if (safeCol < 0 || !E2E2ContractHelpers.TryInvokeCosmicStep(ctx, cosmicType, board, r, safeCol, out lastRes, out err))
                        {
                            ok = false;
                            break;
                        }
                    }
                    bool won = ok && ((E2E2ContractHelpers.TryReadFirstBoolMember(ctx, board, E2E2ContractHelpers.WinMemberNames) ?? false)
                        || (E2E2ContractHelpers.TryReadFirstBoolMember(ctx, lastRes, E2E2ContractHelpers.WinMemberNames) ?? false)
                        || (E2E2ContractHelpers.TryReadFirstIntMember(ctx, board, E2E2ContractHelpers.PieceMemberNames) ?? 0) >= 1);
                    if (won) boardsWon++;
                }
                if (boardsWon < 5) issues.Add("CosmicMap_won_" + boardsWon + "/5_boards");
                if (!E2E2ContractHelpers.VerifyCosmicSecretPlanetUnlock(ctx, cosmicType))
                    issues.Add("CosmicMap_5of5_secret_planet_unlock_not_verified");
            }

            // 6. SecretPlanetBiomeRegistry 7 textures + arconte_eter
            if (SecretPlanetBiomeRegistry.SecretPlanetId != "planet_secret_aether" ||
                SecretPlanetBiomeRegistry.UnlocksSpecialClassId != "arconte_eter" ||
                SecretPlanetBiomeRegistry.SharedExteriorInteriorTexturePaths.Length != 7)
                issues.Add("SecretPlanetBiomeRegistry_mismatch");

            string ev = MiniJson.Obj(
                ("ship_distinct_icons", MiniJson.Int(distinctShipIcons.Count)),
                ("ship_total_skills", MiniJson.Int(shipSkillTotal)),
                ("aurea_districts", MiniJson.Int(districts.Count)),
                ("aurea_stations", MiniJson.Int(stations.Count)),
                ("cosmic_boards_won", MiniJson.Int(boardsWon)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4", "Cosmic exploration Core loop failed: " + string.Join("; ", issues.Take(6)), ev);
            return ctx.Pass(id, "Complete Cosmic Exploration Core loop verified (72 ship icons, Terra Nova RTS, Aurea Nexo, Dream tiers, 5/5 CosmicMap -> planet_secret_aether & arconte_eter)", ev);
        }

        // ---------------------------------------------------------------------
        // T4-SC-05: Sequential 6-Chapter Planetary Campaign Walkthrough (1/7..6/7)
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T4_SC_05_SequentialSixChapterCampaignWalkthrough(E2EContext ctx)
        {
            const string id = "T4-SC-05";
            List<string> issues = new List<string>();

            // Ch.1 Khar-Dun: 4-Pillar puzzle solved + Crab BossUnique
            Chapter01TrilogyProgressState ch1 = new Chapter01TrilogyProgressState();
            CavernPillarSymbol[] sol = KharDunPillarPuzzleData.Solution;
            for (int i = 0; i < 4; i++) KharDunPillarPuzzle.Choose(ch1, i, sol[i]);
            if (!ch1.CenarioBPillarPuzzleSolved || !ch1.CenarioBCrystalBridgeMaterialized)
                issues.Add("Ch1_PillarPuzzle_unsolved");
            ItemDefinition crabDrop = ItemCatalog.Get(BossUniqueItemRules.CoracaoMagmaColossoId);
            if (crabDrop == null || crabDrop.BossSourceSpeciesId != "khardun_crust_devourer")
                issues.Add("Ch1_CrabBossUnique_mismatch");

            // Ch.2 Vael-Mora: Temple + Serpent 5-round Tribunal -> Aprovado + Acid Immunity + 4 Abyss chests + 3 Keys + Gate + VaelBossFight + boss_ampulheta_vael
            VaelMoraProgress vm = new VaelMoraProgress();
            vm.ApplyTempleSolved();
            SerpentTribunal trib = new SerpentTribunal();
            trib.Begin(true, 2);
            trib.Answer("q1_b");
            trib.Answer("q2_b");
            trib.Tick(2.5f);
            trib.Answer("q3_a");
            trib.Answer("q4_c");
            trib.Answer("q5_c");
            if (trib.Phase != TribunalPhase.Aprovado) issues.Add("Ch2_Tribunal_failed:" + trib.Phase);

            vm.ResolveGuardian(VaelMoraGuardian.GiganteArvore, GuardianOutcome.ConvencidoEmPaz);
            vm.ResolveGuardian(VaelMoraGuardian.SerpenteTresCabecas, GuardianOutcome.ConvencidoEmPaz);
            vm.ResolveGuardian(VaelMoraGuardian.SlimeCosmico, GuardianOutcome.VencidoEmCombate);
            for (int i = 0; i < VaelMoraAbyssLabyrinth.Chests.Length; i++) vm.MarkChestOpened(VaelMoraAbyssLabyrinth.Chests[i].Id);
            vm.TryInsertKey(VaelMoraGuardian.GiganteArvore);
            vm.TryInsertKey(VaelMoraGuardian.SerpenteTresCabecas);
            vm.TryInsertKey(VaelMoraGuardian.SlimeCosmico);
            if (!vm.HasAcidImmunity || !vm.TryOpenGate()) issues.Add("Ch2_VaelMora_gate_failed");
            List<VaelEvent> vEv = new List<VaelEvent>();
            VaelBossFight vael = new VaelBossFight(VaelArenaGeometry.Default(new VmVec2(0f, 0f)), 35000, 7);
            vael.Begin(vEv);
            vael.ApplyHit(2000, true, false, true, vEv);
            vm.MarkVaelDefeated();
            if (vael.Hp >= 35000 || !VaelMoraProgress.FromSaveString(vm.ToSaveString()).VaelDefeated)
                issues.Add("Ch2_VaelBoss_or_save_failed");
            ItemDefinition amp = ItemCatalog.Get(BossUniqueItemRules.AmpulhetaVaelId);
            if (amp == null || amp.BossSourceSpeciesId != "vaelmora_boss_vael")
                issues.Add("Ch2_AmpulhetaVael_mismatch");

            // Ch.3-6: Multi-step enigmas + Third Way + Progress round-trips + Miragem Lv bridge
            var p36Enigmas = new (string label, string ns, string[] keywords)[]
            {
                ("FerrumIX", "PlanetDiscover.Core.FerrumIX", new string[] { "Enigma", "Puzzle", "Manometer" }),
                ("NoZero", "PlanetDiscover.Core.NoZero", new string[] { "Enigma", "Puzzle", "Harmonic", "Symphony" }),
                ("MiragemDeVidro", "PlanetDiscover.Core.MiragemDeVidro", new string[] { "Enigma", "Puzzle", "Chess" }),
                ("SelvaVyr", "PlanetDiscover.Core.SelvaVyr", new string[] { "Enigma", "Puzzle", "Pollination", "Spore" })
            };
            for (int i = 0; i < p36Enigmas.Length; i++)
            {
                Type et = E2E2ContractHelpers.FindEnigmaTypeInChapter(ctx, p36Enigmas[i].ns, p36Enigmas[i].keywords);
                if (et == null)
                {
                    issues.Add("missing_enigma:" + p36Enigmas[i].label);
                }
                else
                {
                    object inst = ctx.Resolver.TryCreateInstance(et);
                    bool solvedInit;
                    if (inst == null || !E2E2ContractHelpers.TryReadExplicitBoolSolved(et, inst, out solvedInit) || solvedInit)
                    {
                        issues.Add("bad_enigma_init:" + p36Enigmas[i].label);
                        continue;
                    }

                    // Genuine behavioral check: negative/out-of-range/single-click inputs must NOT solve the enigma
                    int[] probeInputs = new int[] { -1, 999, 0 };
                    bool actionOk = true;
                    for (int k = 0; k < probeInputs.Length; k++)
                    {
                        string mName;
                        string mErr;
                        if (!E2E2ContractHelpers.TryInvokeEnigmaAction(inst, et, probeInputs[k], "invalid_" + probeInputs[k], out mName, out mErr))
                        {
                            issues.Add("enigma_action_failed:" + p36Enigmas[i].label + "(" + (mErr ?? "no_action") + ")");
                            actionOk = false;
                            break;
                        }
                    }
                    if (actionOk)
                    {
                        bool solvedAfterBad;
                        if (!E2E2ContractHelpers.TryReadExplicitBoolSolved(et, inst, out solvedAfterBad) || solvedAfterBad)
                            issues.Add("enigma_solved_by_invalid_or_single_click:" + p36Enigmas[i].label);
                    }

                    string hint = E2E2ContractHelpers.TryReadNonEmptyHintOrFeedback(et, inst);
                    if (string.IsNullOrWhiteSpace(hint))
                        issues.Add("enigma_empty_hint:" + p36Enigmas[i].label);

                    object rDummy;
                    string rErr;
                    if (!ctx.Resolver.TryInvokeInstance(inst, "Reset", new object[0], out rDummy, out rErr))
                    {
                        issues.Add("enigma_Reset_failed:" + p36Enigmas[i].label);
                    }
                    else
                    {
                        bool solvedAfterReset;
                        if (!E2E2ContractHelpers.TryReadExplicitBoolSolved(et, inst, out solvedAfterReset) || solvedAfterReset)
                            issues.Add("enigma_solved_after_Reset:" + p36Enigmas[i].label);
                    }

                    // Genuine multi-step liveness, serialization round-trip & Reset restoration (rejects dead no-op stubs)
                    E2E2ContractHelpers.EnigmaVerificationReport rep = E2E2ContractHelpers.VerifyEnigmaFullBehavior(ctx, et);
                    if (rep.SolvedInOneClick)
                        issues.Add("enigma_solved_in_1_click:" + p36Enigmas[i].label);
                    if (!rep.ObservableStateMutated)
                        issues.Add("enigma_dead_noop:" + p36Enigmas[i].label);
                    if (!rep.SolvedInMultiStep || rep.SolveStepCount < 2)
                        issues.Add("enigma_not_solvable_multi_step:" + p36Enigmas[i].label);
                    if (string.IsNullOrWhiteSpace(rep.InitialSaveString) || (rep.SolvedInMultiStep && (!rep.SaveStringChangedOnSolve || !rep.DeserializationRoundTripOk)))
                        issues.Add("enigma_serialization_roundtrip_failed:" + p36Enigmas[i].label + "(" + (rep.SerializationDetail ?? "empty") + ")");
                    if (rep.SolvedInMultiStep && (!rep.ResetSucceeded || !rep.ResetClearedSolved || !rep.ResetRestoredInitialState))
                        issues.Add("enigma_reset_did_not_restore:" + p36Enigmas[i].label);
                }
            }

            // Ch.3 Ferrum-IX Progress
            FerrumIXProgress f = new FerrumIXProgress();
            f.ManometerAlphaEqualized = true;
            f.ManometerBetaEqualized = true;
            f.ManometerGammaEqualized = true;
            f.DilemmaChoice = FerrumIXDilemmaChoice.ThirdWayKineticBypass;
            f.KargosDefeated = true;
            f.Chapter03Completed = true;
            FerrumIXProgress f2 = FerrumIXProgress.FromSaveString(f.ToSaveString());
            if (!f2.CanChooseThirdWay || !f2.Chapter03Completed) issues.Add("Ch3_Ferrum_progress_failed");

            // Ch.4 No-Zero Progress
            NoZeroProgress n = new NoZeroProgress();
            n.FrequencyLowTuned = true;
            n.FrequencyMidTuned = true;
            n.FrequencyHighTuned = true;
            n.DilemmaChoice = NoZeroDilemmaChoice.ThirdWaySurgicalDissonance;
            n.SentinelBossDefeated = true;
            n.Chapter04Completed = true;
            NoZeroProgress n2 = NoZeroProgress.FromSaveString(n.ToSaveString());
            if (!n2.CanChooseThirdWay || !n2.Chapter04Completed) issues.Add("Ch4_NoZero_progress_failed");

            // Ch.5 Miragem Progress + Lv bridge
            int mirMin = MiragemWorldData.GetEnemySpawns().Min(s => s.Level);
            if (mirMin > 48) issues.Add("Ch5_Miragem_entry_Lv=" + mirMin);
            MiragemProgress m = new MiragemProgress();
            m.ChessRookInverted = true;
            m.ChessBishopInverted = true;
            m.ChessKingInverted = true;
            m.DilemmaChoice = MiragemDilemmaChoice.ThirdWaySynapticCut;
            m.ParasiteBossDefeated = true;
            m.Chapter05Completed = true;
            MiragemProgress m2 = MiragemProgress.FromSaveString(m.ToSaveString());
            if (!m2.CanChooseThirdWay || !m2.Chapter05Completed) issues.Add("Ch5_Miragem_progress_failed");

            // Ch.6 Selva Vyr Progress
            SelvaVyrProgress sv = new SelvaVyrProgress();
            sv.MotherFlowerAlphaPollinated = true;
            sv.MotherFlowerBetaPollinated = true;
            sv.MotherFlowerGammaPollinated = true;
            sv.DilemmaChoice = SelvaVyrDilemmaChoice.ThirdWayContainmentSpores;
            sv.AlchemistBossDefeated = true;
            sv.Chapter06Completed = true;
            SelvaVyrProgress sv2 = SelvaVyrProgress.FromSaveString(sv.ToSaveString());
            if (!sv2.CanChooseThirdWay || !sv2.Chapter06Completed) issues.Add("Ch6_SelvaVyr_progress_failed");

            string ev = MiniJson.Obj(
                ("miragem_min_lv", MiniJson.Int(mirMin)),
                ("issues", MiniJson.StrArray(issues.Take(15)))
            );
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M6", "6-Chapter campaign Core walkthrough failed: " + string.Join("; ", issues.Take(6)), ev);
            return ctx.Pass(id, "Sequential 6-Chapter campaign walkthrough (Khar-Dun -> Vael-Mora -> Ferrum-IX -> No-Zero -> Miragem -> Selva Vyr) verified", ev);
        }

        // ---------------------------------------------------------------------
        // T4-SC-06: High-Pressure Boss Combat Stress Workload
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T4_SC_06_HighPressureBossCombatStressWorkload(E2EContext ctx)
        {
            const string id = "T4-SC-06";
            Type castRules = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.SkillCastRules");
            Type stateType = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.ActiveCastState");
            if (castRules == null || stateType == null)
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M6", "PlanetDiscover.Core.Combat.SkillCastRules / ActiveCastState");

            MethodInfo advance = E2E2ContractHelpers.FindTryAdvanceCastMethod(ctx, castRules);
            if (advance == null)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M6", "TryAdvanceCast 6-arg signature missing");

            List<string> issues = new List<string>();

            // 1. Resolve arc_antimatter_collapse (~2.0s) & absorb 4 hits -> pushback caps at 2x0.15s = 0.30s
            object spec;
            string err;
            if (!E2E2ContractHelpers.TryResolveCastSpec(ctx, castRules, "arc_antimatter_collapse", 70, 36, "Area", out spec, out err) || spec == null)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M6", "ResolveSpec(arc_antimatter_collapse) failed: " + err);

            float baseSec = Convert.ToSingle(ctx.Resolver.GetMemberValue(spec, "BaseCastSeconds") ?? 0f, CultureInfo.InvariantCulture);
            if (!E2E2ContractHelpers.IsFinite(baseSec) || baseSec < 1.0f || baseSec > 2.4f)
                issues.Add("arc_antimatter_collapse_BaseCastSeconds=" + baseSec.ToString("F2", CultureInfo.InvariantCulture) + "(expected_1.0..2.4)");

            object pushSpec = E2E2ContractHelpers.CreateFreshCastSpec(ctx, 2.0f, "Rooted", true, true, 0.15f, 2, "AntimatterCollapse");
            object stPush = pushSpec != null ? E2E2ContractHelpers.CreateActiveCastState(ctx, castRules, stateType, pushSpec, 2.0f) : null;
            float pushElapsed = 0f;
            string pushPhase = "";
            if (pushSpec == null || stPush == null)
            {
                issues.Add("stPush_instantiation_failed");
            }
            else
            {
                for (int t = 0; t < 35; t++)
                {
                    object[] args = new object[] { stPush, 0.10f, false, false, t >= 3 && t < 7, null };
                    advance.Invoke(null, args);
                    stPush = args[0];
                    pushElapsed += 0.10f;
                    pushPhase = Convert.ToString(args[5], CultureInfo.InvariantCulture) ?? "";
                    if (string.Equals(pushPhase, "Completed", StringComparison.OrdinalIgnoreCase)) break;
                }
                if (!string.Equals(pushPhase, "Completed", StringComparison.OrdinalIgnoreCase) || pushElapsed < 2.15f || pushElapsed > 2.45f)
                    issues.Add("4hit_pushback_2s_cast_elapsed=" + pushElapsed.ToString("F2", CultureInfo.InvariantCulture) + "s(phase=" + pushPhase + ")");
            }

            // 2. Dodge/Move cancel mid-cast -> Interrupted, 0 MP/CD lost + CombatFluidityRules.CanDodgeCancelTimedAction contract
            if (!CombatFluidityRules.CanDodgeCancelTimedAction(true, 0.10f, 0.6f, false))
                issues.Add("CanDodgeCancelTimedAction_false_in_early_windup_0.10s");
            if (CombatFluidityRules.CanDodgeCancelTimedAction(true, 0.40f, 0.6f, false))
                issues.Add("CanDodgeCancelTimedAction_true_in_mid_swing_lock_0.40s");
            if (!CombatFluidityRules.CanDodgeCancelTimedAction(true, 0.65f, 0.6f, false))
                issues.Add("CanDodgeCancelTimedAction_false_in_post_impact_recovery_0.65s");

            object stDodge = pushSpec != null ? E2E2ContractHelpers.CreateActiveCastState(ctx, castRules, stateType, pushSpec, 2.0f) : null;
            string dodgePhase = "";
            if (stDodge == null)
            {
                issues.Add("stDodge_instantiation_failed");
            }
            else
            {
                object[] dArgs = new object[] { stDodge, 0.30f, true, false, false, null };
                advance.Invoke(null, dArgs);
                dodgePhase = Convert.ToString(dArgs[5], CultureInfo.InvariantCulture) ?? "";
                bool? dodgeConsumed = E2E2ContractHelpers.TryReadResourceConsumedFlag(ctx, dArgs[0]);
                if (!string.Equals(dodgePhase, "Interrupted", StringComparison.OrdinalIgnoreCase))
                    issues.Add("dodge_cancel_phase=" + dodgePhase);
                if (dodgeConsumed.HasValue && dodgeConsumed.Value)
                    issues.Add("dodge_cancel_deducted_resources");
            }

            // 3. Recast under Haste -> faster effective cast time, advances to Completed
            CombatUnitState normHero = new CombatUnitState { Dexterity = 20, SpeedStat = 20 };
            CombatUnitState hasteHero = new CombatUnitState { Dexterity = 20, SpeedStat = 20 };
            hasteHero.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Haste, RemainingSeconds = 12f });
            float evalBase = (E2E2ContractHelpers.IsFinite(baseSec) && baseSec >= 1.0f && baseSec <= 2.4f) ? baseSec : 2.0f;
            object rNorm, rHaste;
            ctx.Resolver.TryInvokeStatic(castRules, "ComputeEffectiveCastSeconds", new object[] { normHero, evalBase }, out rNorm, out err);
            ctx.Resolver.TryInvokeStatic(castRules, "ComputeEffectiveCastSeconds", new object[] { hasteHero, evalBase }, out rHaste, out err);
            float tNorm = rNorm != null ? Convert.ToSingle(rNorm, CultureInfo.InvariantCulture) : -1f;
            float tHaste = rHaste != null ? Convert.ToSingle(rHaste, CultureInfo.InvariantCulture) : -1f;
            if (!(tHaste > 0f && tHaste < tNorm))
                issues.Add("haste_recast_not_faster(" + tHaste + " vs " + tNorm + ")");

            object stHaste = pushSpec != null ? E2E2ContractHelpers.CreateActiveCastState(ctx, castRules, stateType, pushSpec, tHaste > 0f ? tHaste : 1.3f) : null;
            string hastePhase = "";
            if (stHaste == null)
            {
                issues.Add("stHaste_instantiation_failed");
            }
            else
            {
                for (int t = 0; t < 35; t++)
                {
                    object[] args = new object[] { stHaste, 0.10f, false, false, false, null };
                    advance.Invoke(null, args);
                    stHaste = args[0];
                    hastePhase = Convert.ToString(args[5], CultureInfo.InvariantCulture) ?? "";
                    if (string.Equals(hastePhase, "Completed", StringComparison.OrdinalIgnoreCase)) break;
                }
                if (!string.Equals(hastePhase, "Completed", StringComparison.OrdinalIgnoreCase))
                    issues.Add("haste_recast_did_not_complete(" + hastePhase + ")");
            }

            // 4. Hard-CC interrupt
            object stCc = pushSpec != null ? E2E2ContractHelpers.CreateActiveCastState(ctx, castRules, stateType, pushSpec, 2.0f) : null;
            string ccPhase = "";
            if (stCc == null)
            {
                issues.Add("stCc_instantiation_failed");
            }
            else
            {
                object[] ccArgs = new object[] { stCc, 0.20f, false, true, false, null };
                advance.Invoke(null, ccArgs);
                ccPhase = Convert.ToString(ccArgs[5], CultureInfo.InvariantCulture) ?? "";
                if (!string.Equals(ccPhase, "Interrupted", StringComparison.OrdinalIgnoreCase))
                    issues.Add("hardCc_interrupt_phase=" + ccPhase);
            }

            // 5. Status DoTs/CCs & Pressagio -15% Boss cap vs -25% mob
            CombatUnitState slowed = new CombatUnitState { CurrentHp = 500 };
            slowed.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Slow, RemainingSeconds = 5f });
            slowed.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Burn, RemainingSeconds = 5f });
            slowed.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Poison, RemainingSeconds = 5f });
            if (AetherStatusRules.GetChargeTimeMultiplier(slowed) >= 1.0f) issues.Add("Slow_did_not_reduce_CT_mult");
            if (Math.Abs(SpecialCosmicMageClassSystem.PressagioBossDefMultiplier - 0.85f) > 0.001f ||
                Math.Abs(SpecialCosmicMageClassSystem.PressagioPhysicalDefMultiplier - 0.75f) > 0.001f)
                issues.Add("Pressagio_boss_vs_mob_caps_drifted");

            string ev = MiniJson.Obj(
                ("pushback_4hits_elapsed", MiniJson.Num(Math.Round(pushElapsed, 3))),
                ("t_norm", MiniJson.Num(tNorm)),
                ("t_haste", MiniJson.Num(tHaste)),
                ("dodge_phase", MiniJson.Str(dodgePhase)),
                ("cc_phase", MiniJson.Str(ccPhase)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M6", "Boss combat stress workload failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "Boss combat stress workload verified: 4-hit pushback cap, dodge-cancel refund, Haste recast, hard-CC interrupt & status rules", ev);
        }

        // ---------------------------------------------------------------------
        // T4-SC-07: Multi-Slot Save Isolation, Legacy v6 Migration & CosmicMap
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T4_SC_07_MultiSlotSaveIsolationAndLegacyMigration(E2EContext ctx)
        {
            const string id = "T4-SC-07";
            List<string> issues = new List<string>();

            // Slot 1: Progress & serialize Vael-Mora + Ferrum-IX + No-Zero + Miragem + Selva Vyr + WeaponEnchants
            VaelMoraProgress vm1 = new VaelMoraProgress();
            vm1.ApplyTempleSolved();
            vm1.ResolveGuardian(VaelMoraGuardian.SerpenteTresCabecas, GuardianOutcome.ConvencidoEmPaz);
            vm1.MarkVaelDefeated();
            string vm1Save = vm1.ToSaveString();

            FerrumIXProgress f1 = new FerrumIXProgress();
            f1.ManometerAlphaEqualized = true;
            f1.ManometerBetaEqualized = true;
            f1.ManometerGammaEqualized = true;
            f1.DilemmaChoice = FerrumIXDilemmaChoice.ThirdWayKineticBypass;
            f1.OpenedChests.Add("slot1_fx_chest");
            string f1Save = f1.ToSaveString();

            NoZeroProgress n1 = new NoZeroProgress();
            n1.FrequencyLowTuned = true;
            n1.FrequencyMidTuned = true;
            n1.FrequencyHighTuned = true;
            n1.SentinelBossDefeated = true;
            string n1Save = n1.ToSaveString();

            MiragemProgress m1 = new MiragemProgress();
            m1.ChessRookInverted = true;
            m1.ChessBishopInverted = true;
            m1.ChessKingInverted = true;
            m1.ParasiteBossDefeated = true;
            string m1Save = m1.ToSaveString();

            SelvaVyrProgress s1 = new SelvaVyrProgress();
            s1.MotherFlowerAlphaPollinated = true;
            s1.MotherFlowerBetaPollinated = true;
            s1.MotherFlowerGammaPollinated = true;
            s1.AlchemistBossDefeated = true;
            string s1Save = s1.ToSaveString();

            ItemDefinition wpn = E2E2ContractHelpers.FindFirstT6Weapon();
            WeaponEnchantProgressState we1 = new WeaponEnchantProgressState();
            if (wpn != null) we1.GetOrCreate(wpn.Id).EnhanceLevel = 9;

            // Slot 2: Fresh initialization must have 0 static bleed from Slot 1
            VaelMoraProgress vm2 = new VaelMoraProgress();
            FerrumIXProgress f2 = new FerrumIXProgress();
            NoZeroProgress n2 = new NoZeroProgress();
            MiragemProgress m2 = new MiragemProgress();
            SelvaVyrProgress s2 = new SelvaVyrProgress();
            WeaponEnchantProgressState we2 = new WeaponEnchantProgressState();

            if (vm2.VaelDefeated || vm2.HasAcidImmunity || f2.CanChooseThirdWay || f2.OpenedChests.Count > 0 ||
                n2.SentinelBossDefeated || m2.ParasiteBossDefeated || s2.AlchemistBossDefeated ||
                (wpn != null && we2.GetEnhanceLevel(wpn.Id) != 0))
            {
                issues.Add("Slot2_suffered_static_bleed_from_Slot1");
            }

            // Round-trip Slot 1 reload
            VaelMoraProgress vm1Reload = VaelMoraProgress.FromSaveString(vm1Save);
            FerrumIXProgress f1Reload = FerrumIXProgress.FromSaveString(f1Save);
            NoZeroProgress n1Reload = NoZeroProgress.FromSaveString(n1Save);
            MiragemProgress m1Reload = MiragemProgress.FromSaveString(m1Save);
            SelvaVyrProgress s1Reload = SelvaVyrProgress.FromSaveString(s1Save);
            if (!vm1Reload.VaelDefeated || !f1Reload.CanChooseThirdWay || !f1Reload.OpenedChests.Contains("slot1_fx_chest") ||
                !n1Reload.SentinelBossDefeated || !m1Reload.ParasiteBossDefeated || !s1Reload.AlchemistBossDefeated)
            {
                issues.Add("Slot1_reload_lost_state");
            }

            // Empty / malformed / legacy v6 save strings deserialize to clean defaults with 0 exceptions
            string[] corruptInputs = new string[] { null, "", "   ", "corrupt|garbage|v6_legacy", "key=bad;broken" };
            for (int i = 0; i < corruptInputs.Length; i++)
            {
                string inp = corruptInputs[i];
                try
                {
                    VaelMoraProgress lv = VaelMoraProgress.FromSaveString(inp);
                    FerrumIXProgress lf = FerrumIXProgress.FromSaveString(inp);
                    NoZeroProgress ln = NoZeroProgress.FromSaveString(inp);
                    MiragemProgress lm = MiragemProgress.FromSaveString(inp);
                    SelvaVyrProgress ls = SelvaVyrProgress.FromSaveString(inp);
                    if (lv == null || lf == null || ln == null || lm == null || ls == null)
                        issues.Add("null_deserialization_on_legacy_input_" + i);
                }
                catch (Exception ex)
                {
                    issues.Add("exception_on_legacy_input_" + i + ":" + ex.GetType().Name);
                }
            }

            // CosmicMapPathMinigameSystem genuine 2-slot behavioral isolation + trigger liveness/stop check (M4/M6 contract)
            Type cosmicType = ctx.Resolver.FindType("PlanetDiscover.Core.Cosmos.CosmicMapPathMinigameSystem");
            bool cosmicIsolated = false;
            if (cosmicType == null)
            {
                issues.Add("missing:CosmicMapPathMinigameSystem");
            }
            else
            {
                object slot1Board = E2E2ContractHelpers.TryStartCosmicMinigameBoard(ctx, cosmicType, 7101);
                object slot2Board = E2E2ContractHelpers.TryStartCosmicMinigameBoard(ctx, cosmicType, 7102);
                bool[,] slot1Grid;
                if (slot1Board == null || slot2Board == null || !E2E2ContractHelpers.TryReadCosmicBoardGrid(ctx, cosmicType, slot1Board, 8, 4, out slot1Grid))
                {
                    issues.Add("CosmicMap_2slot_instantiation_or_grid_failed");
                }
                else
                {
                    int? s1StartAttempts = E2E2ContractHelpers.TryReadFirstIntMember(ctx, slot1Board, E2E2ContractHelpers.AttemptMemberNames);
                    int? s2StartAttempts = E2E2ContractHelpers.TryReadFirstIntMember(ctx, slot2Board, E2E2ContractHelpers.AttemptMemberNames);
                    int? s2StartRow = E2E2ContractHelpers.TryReadFirstIntMember(ctx, slot2Board, E2E2ContractHelpers.CurrentRowMemberNames);

                    int trapCol = -1;
                    int safeCol = -1;
                    for (int c = 0; c < 4; c++)
                    {
                        if (!slot1Grid[0, c] && trapCol < 0) trapCol = c;
                        if (slot1Grid[0, c] && safeCol < 0) safeCol = c;
                    }
                    if (trapCol < 0 || safeCol < 0)
                    {
                        issues.Add("CosmicMap_slot1_row0_missing_trap_or_safe");
                    }
                    else
                    {
                        object stepRes;
                        string stepErr;
                        if (!E2E2ContractHelpers.TryInvokeCosmicStep(ctx, cosmicType, slot1Board, 0, trapCol, out stepRes, out stepErr))
                        {
                            issues.Add("CosmicMap_slot1_trap_step_failed:" + stepErr);
                        }
                        else
                        {
                            int? s1AfterTrap = E2E2ContractHelpers.TryReadFirstIntMember(ctx, slot1Board, E2E2ContractHelpers.AttemptMemberNames);
                            if (!s1StartAttempts.HasValue || !s1AfterTrap.HasValue || s1AfterTrap.Value >= s1StartAttempts.Value)
                                issues.Add("CosmicMap_slot1_trap_did_not_decrement_attempts");
                        }

                        if (!E2E2ContractHelpers.TryInvokeCosmicStep(ctx, cosmicType, slot1Board, 0, safeCol, out stepRes, out stepErr))
                        {
                            issues.Add("CosmicMap_slot1_safe_step_failed:" + stepErr);
                        }

                        int? s2AfterAttempts = E2E2ContractHelpers.TryReadFirstIntMember(ctx, slot2Board, E2E2ContractHelpers.AttemptMemberNames);
                        int? s2AfterRow = E2E2ContractHelpers.TryReadFirstIntMember(ctx, slot2Board, E2E2ContractHelpers.CurrentRowMemberNames);
                        bool s2Won = E2E2ContractHelpers.TryReadFirstBoolMember(ctx, slot2Board, E2E2ContractHelpers.WinMemberNames) ?? false;
                        bool s2Lost = E2E2ContractHelpers.TryReadFirstBoolMember(ctx, slot2Board, E2E2ContractHelpers.DefeatMemberNames) ?? false;

                        bool attemptsIntact = !s2StartAttempts.HasValue || (s2AfterAttempts.HasValue && s2AfterAttempts.Value == s2StartAttempts.Value);
                        bool rowIntact = !s2StartRow.HasValue || (s2AfterRow.HasValue && s2AfterRow.Value == s2StartRow.Value);
                        if (!attemptsIntact || !rowIntact || s2Won || s2Lost)
                            issues.Add("CosmicMap_slot2_static_bleed_from_slot1");
                        else
                            cosmicIsolated = true;
                    }
                }

                // Trigger liveness at pieces=0 (roll=0.01 -> true) & strict stop at pieces=5 (roll=0.01 -> false)
                Random cRng0 = new Random(7103);
                bool trig0;
                string tm0;
                if (!E2E2ContractHelpers.TryRollCosmicChestTrigger(ctx, cosmicType, 0, cRng0, 0.01, out trig0, out tm0))
                {
                    issues.Add("CosmicMap_missing_trigger_method");
                }
                else if (tm0 != null && tm0.IndexOf("Random", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    int hits0 = trig0 ? 1 : 0;
                    for (int k = 1; k < 200; k++)
                    {
                        bool tk;
                        string tmk;
                        if (E2E2ContractHelpers.TryRollCosmicChestTrigger(ctx, cosmicType, 0, cRng0, 0.01, out tk, out tmk) && tk) hits0++;
                    }
                    if (hits0 == 0) issues.Add("CosmicMap_trigger_dead_at_pieces_0");
                }
                else if (!trig0)
                {
                    issues.Add("CosmicMap_trigger_false_at_pieces_0_roll_0.01");
                }

                Random cRng5 = new Random(7104);
                bool trig5;
                string tm5;
                if (!E2E2ContractHelpers.TryRollCosmicChestTrigger(ctx, cosmicType, 5, cRng5, 0.01, out trig5, out tm5))
                {
                    issues.Add("CosmicMap_missing_trigger_method_at_pieces_5");
                }
                else if (tm5 != null && tm5.IndexOf("Random", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    int hits5 = trig5 ? 1 : 0;
                    for (int k = 1; k < 200; k++)
                    {
                        bool tk;
                        string tmk;
                        if (E2E2ContractHelpers.TryRollCosmicChestTrigger(ctx, cosmicType, 5, cRng5, 0.01, out tk, out tmk) && tk) hits5++;
                    }
                    if (hits5 > 0) issues.Add("CosmicMap_trigger_still_true_at_pieces_5_hits=" + hits5);
                }
                else if (trig5)
                {
                    issues.Add("CosmicMap_trigger_still_true_at_pieces_5_roll_0.01");
                }
            }

            string ev = MiniJson.Obj(
                ("slot1_roundtrip_ok", MiniJson.Bool(vm1Reload.VaelDefeated && f1Reload.CanChooseThirdWay && s1Reload.AlchemistBossDefeated)),
                ("slot2_isolated", MiniJson.Bool(!vm2.VaelDefeated && !f2.CanChooseThirdWay && !s2.AlchemistBossDefeated)),
                ("cosmic_type_present", MiniJson.Bool(cosmicType != null)),
                ("cosmic_2slot_isolated", MiniJson.Bool(cosmicIsolated)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M6", "Multi-slot save isolation / CosmicMap Core check failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "Multi-slot save isolation (0 cross-slot bleed), round-trips, legacy/corrupt fallback, and 2-slot CosmicMap isolation/trigger verified", ev);
        }
    }
}
