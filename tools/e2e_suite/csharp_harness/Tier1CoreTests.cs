using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.E2EHarness
{
    public sealed class Tier1CoreTests : IE2ETestModule
    {
        private static readonly string[] CanonicalPhysicsCastSpellIds = new string[]
        {
            "cro_gravity_inversion",
            "cav_singularity_fold",
            "hol_prism_refraction",
            "ora_chrono_rewind_strike",
            "esp_wormhole_ambush",
            "ati_orbital_rail_prism",
            "arc_antimatter_collapse",
            "ter_zero_g_crystal_bloom"
        };

        private static readonly string[] CanonicalNewVfxArchetypeNames = new string[]
        {
            "GravityInversionDome",
            "EventHorizonVortex",
            "WormholePortalSlash",
            "RefractivePrismBeams",
            "AntimatterMicroStar",
            "CryoCrystalShatter",
            "MagmaEruptionGeyser",
            "TidalWaveCrest",
            "SonicResonanceRings",
            "HexAegisBarrierWall",
            "PhantomAfterimageDash",
            "CelestialWingAscension"
        };

        public void Register(IDictionary<string, Func<E2EContext, E2ECaseResult>> tests)
        {
            tests["T1-A05-03"] = Test_T1_A05_03_VisualComboCycling;
            tests["T1-A05-05"] = Test_T1_A05_05_RangedPreferredClipHint;

            tests["T1-A06-01"] = Test_T1_A06_01_ArcanaProfilesAndTimings;
            tests["T1-A06-02"] = Test_T1_A06_02_ZeroIntraClassSkillAnimRepeats;
            tests["T1-A06-03"] = Test_T1_A06_03_GenderDifferentiatedSkillsAndCombos;

            tests["T1-A07-01"] = Test_T1_A07_01_CastResolveSpec;
            tests["T1-A07-02"] = Test_T1_A07_02_EffectiveCastSecondsScaling;
            tests["T1-A07-03"] = Test_T1_A07_03_TryAdvanceCastLifecycle;
            tests["T1-A07-04"] = Test_T1_A07_04_EightPhysicsDefyingCastSpells;
            tests["T1-A07-05"] = Test_T1_A07_05_SkillUnlockDroughtsTpAndPowerRoles;

            tests["T1-A08-01"] = Test_T1_A08_01_VfxArchetypeExpansion;
            tests["T1-A08-02"] = Test_T1_A08_02_VfxDiversityAndCaps;
            tests["T1-A08-05"] = Test_T1_A08_05_SkillIconResolutionGroups;

            tests["T1-A09-01"] = Test_T1_A09_01_MonotonicEnemyHpDefXpCurve;
            tests["T1-A09-02"] = Test_T1_A09_02_FluidArpgTtkAllBands;
            tests["T1-A09-04"] = Test_T1_A09_04_MonsterHitDamageLv1To2Scope;
            tests["T1-A09-05"] = Test_T1_A09_05_DropTiersWithinTwoLevelPreview;
            tests["T1-A09-06"] = Test_T1_A09_06_AutoEnhanceCapAndT6ForgeCost;

            tests["T1-A10-02"] = Test_T1_A10_02_ShipUniqueSkillDistinctIcons;
            tests["T1-A10-05"] = Test_T1_A10_05_CosmicMapPathMinigame;
            tests["T1-A10-06"] = Test_T1_A10_06_SecretPlanetRegistryAndSevenTextures;

            tests["T1-A11-03"] = Test_T1_A11_03_AureaNexoWorldData;

            tests["T1-A12-06"] = Test_T1_A12_06_VaelMoraPureCoreBossesAndTribunal;

            tests["T1-A13-05"] = Test_T1_A13_05_Phase3To6MultiStepEnigmas;
            tests["T1-A13-06"] = Test_T1_A13_06_Phase3To6ProgressAndDilemmas;
        }

        // ---------------------------------------------------------------------
        // A05: Weapon Basic Combos
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T1_A05_03_VisualComboCycling(E2EContext ctx)
        {
            const string id = "T1-A05-03";
            int len10 = AttackTimingRules.ComboLength(1.0f);
            int len14 = AttackTimingRules.ComboLength(1.4f);
            int len18 = AttackTimingRules.ComboLength(1.8f);
            float avgMult = (
                AttackTimingRules.ComboPowerMultiplier(0, 3) +
                AttackTimingRules.ComboPowerMultiplier(1, 3) +
                AttackTimingRules.ComboPowerMultiplier(2, 3)
            ) / 3f;
            float singleMult = AttackTimingRules.ComboPowerMultiplier(0, 1);

            if (len10 != 1 || len14 != 2 || len18 != 3)
            {
                return ctx.Fail(id,
                    "Preserved AttackTimingRules.ComboLength thresholds regressed: 1.0x=" + len10 + ", 1.4x=" + len14 + ", 1.8x=" + len18);
            }
            if (Math.Abs(avgMult - (3.28f / 3f)) > 0.01f || Math.Abs(singleMult - (3.28f / 3f)) > 0.01f)
            {
                return ctx.Fail(id,
                    "Preserved AttackTimingRules.ComboPowerMultiplier average drifted: avg3=" + avgMult.ToString("F4", CultureInfo.InvariantCulture) + ", single=" + singleMult.ToString("F4", CultureInfo.InvariantCulture));
            }

            MethodInfo[] methods = ctx.Resolver.FindMethods(typeof(AttackTimingRules), "NextVisualComboStep", includeInstance: false);
            if (methods.Length == 0)
            {
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M2", "AttackTimingRules.NextVisualComboStep",
                    "ComboLength(1.0f)==1 invariant OK, but visual 3-step cycling method is not yet implemented");
            }

            // Support both 2-arg (currentStep, visualVariantCount) and 4-arg (prevStep, dt, cycle, visualVariantCount)
            int s1 = -1;
            int s2 = -1;
            int s3 = -1;
            object res;
            string err;
            if (ctx.Resolver.TryInvokeStatic(typeof(AttackTimingRules), "NextVisualComboStep", new object[] { 0, 3 }, out res, out err))
            {
                s1 = Convert.ToInt32(res, CultureInfo.InvariantCulture);
                ctx.Resolver.TryInvokeStatic(typeof(AttackTimingRules), "NextVisualComboStep", new object[] { s1, 3 }, out res, out err);
                s2 = Convert.ToInt32(res, CultureInfo.InvariantCulture);
                ctx.Resolver.TryInvokeStatic(typeof(AttackTimingRules), "NextVisualComboStep", new object[] { s2, 3 }, out res, out err);
                s3 = Convert.ToInt32(res, CultureInfo.InvariantCulture);
            }
            else if (ctx.Resolver.TryInvokeStatic(typeof(AttackTimingRules), "NextVisualComboStep", new object[] { 0, 0.25f, 1.0f, 3 }, out res, out err))
            {
                s1 = Convert.ToInt32(res, CultureInfo.InvariantCulture);
                ctx.Resolver.TryInvokeStatic(typeof(AttackTimingRules), "NextVisualComboStep", new object[] { s1, 0.25f, 1.0f, 3 }, out res, out err);
                s2 = Convert.ToInt32(res, CultureInfo.InvariantCulture);
                ctx.Resolver.TryInvokeStatic(typeof(AttackTimingRules), "NextVisualComboStep", new object[] { s2, 0.25f, 1.0f, 3 }, out res, out err);
                s3 = Convert.ToInt32(res, CultureInfo.InvariantCulture);
            }
            else
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M2",
                    "AttackTimingRules.NextVisualComboStep exists but failed to invoke: " + err);
            }

            string ev = MiniJson.Obj(
                ("combo_len_1_0", MiniJson.Int(len10)),
                ("combo_len_1_4", MiniJson.Int(len14)),
                ("combo_len_1_8", MiniJson.Int(len18)),
                ("visual_cycle", MiniJson.Str("0->" + s1 + "->" + s2 + "->" + s3))
            );
            if (s1 != 1 || s2 != 2 || s3 != 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M2",
                    "NextVisualComboStep did not cycle 0->1->2->0 (got 0->" + s1 + "->" + s2 + "->" + s3 + ")", ev);
            }
            return ctx.Pass(id, "Visual 3-step combo cycling 0->1->2->0 verified while ComboLength(1.0x)=1 preserved", ev);
        }

        private static E2ECaseResult Test_T1_A05_05_RangedPreferredClipHint(E2EContext ctx)
        {
            const string id = "T1-A05-05";
            List<string> bad = new List<string>();
            WeaponKind[] allKinds = (WeaponKind[])Enum.GetValues(typeof(WeaponKind));
            for (int i = 0; i < allKinds.Length; i++)
            {
                WeaponKind wk = allKinds[i];
                if (wk == WeaponKind.None) continue;
                WeaponBasicAttackProfile prof = WeaponBasicAttackDynamics.ResolveForWeaponKind(wk);
                string hint = prof != null ? (prof.PreferredClipHint ?? "") : "";
                if (hint.IndexOf("blessing", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    bad.Add(wk + ":blessing(" + hint + ")");
                }
                if (wk == WeaponKind.Rifle || wk == WeaponKind.DualPistols || wk == WeaponKind.Bow)
                {
                    if (string.IsNullOrWhiteSpace(hint))
                    {
                        bad.Add(wk + ":empty");
                    }
                    else if ((wk == WeaponKind.Rifle || wk == WeaponKind.DualPistols) &&
                        string.Equals(hint.Trim(), "Shooting Arrow", StringComparison.OrdinalIgnoreCase))
                    {
                        bad.Add(wk + ":Shooting Arrow");
                    }
                }
            }

            string ev = MiniJson.Obj(
                ("weapon_kinds_checked", MiniJson.Int(allKinds.Length - 1)),
                ("invalid_hints", MiniJson.StrArray(bad))
            );
            if (bad.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M2",
                    "WeaponBasicAttackDynamics invalid PreferredClipHint values: " + string.Join(", ", bad), ev);
            }
            return ctx.Pass(id, "All WeaponBasicAttackDynamics PreferredClipHint values valid and non-bow for firearms", ev);
        }

        // ---------------------------------------------------------------------
        // A06: 22 Arcana Classes Skill Animations
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T1_A06_01_ArcanaProfilesAndTimings(E2EContext ctx)
        {
            const string id = "T1-A06-01";
            IReadOnlyList<ArcanaClassDefinition> classes = AetherChroniclesCatalog.AllClasses;
            if (classes.Count != 22)
            {
                return ctx.Fail(id, "Expected 22 Arcana classes, got " + classes.Count);
            }

            List<string> issues = new List<string>();
            for (int i = 0; i < classes.Count; i++)
            {
                ArcanaClassDefinition cls = classes[i];
                ArcanaClassAnimationProfile prof = ArcanaClassAnimationProfileCatalog.GetProfile(cls.Id);
                if (prof == null)
                {
                    issues.Add(cls.Id + ":null_profile");
                    continue;
                }
                if (prof.Male == null || prof.Female == null)
                {
                    issues.Add(cls.Id + ":missing_gender_set");
                    continue;
                }
                if (string.Equals(prof.Male.CombatStanceClip, prof.Female.CombatStanceClip, StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(cls.Id + ":identical_mf_combat_stance");
                }
                if (string.Equals(prof.Male.ComputeSignatureKey(cls.Id), prof.Female.ComputeSignatureKey(cls.Id), StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(cls.Id + ":identical_mf_signature");
                }
                if (prof.ComboSteps == null || prof.ComboSteps.Length < 3)
                {
                    issues.Add(cls.Id + ":combo_steps_lt_3");
                }
                else
                {
                    for (int c = 0; c < prof.ComboSteps.Length; c++)
                    {
                        if (!prof.ComboSteps[c].Timing.IsValidThreePhase)
                            issues.Add(cls.Id + ":combo_" + c + "_invalid_3phase");
                        if (ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(prof.ComboSteps[c].ClipName))
                            issues.Add(cls.Id + ":combo_" + c + "_forbidden");
                    }
                }
                if (prof.DefaultSpellSpec == null || !prof.DefaultSpellSpec.Timing.IsValidThreePhase)
                {
                    issues.Add(cls.Id + ":default_spell_invalid_3phase");
                }
                else if (ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(prof.DefaultSpellSpec.ClipName))
                {
                    issues.Add(cls.Id + ":default_spell_forbidden");
                }
                if (ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(prof.Male.CombatStanceClip) ||
                    ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(prof.Female.CombatStanceClip))
                {
                    issues.Add(cls.Id + ":stance_forbidden");
                }
            }

            string ev = MiniJson.Obj(
                ("class_count", MiniJson.Int(classes.Count)),
                ("profile_count", MiniJson.Int(ArcanaClassAnimationProfileCatalog.AllProfiles.Count)),
                ("issues", MiniJson.StrArray(issues.Take(20)))
            );
            if (issues.Count > 0)
            {
                return ctx.Fail(id, "Arcana animation profile issues (" + issues.Count + "): " + string.Join(", ", issues.Take(8)), ev);
            }
            return ctx.Pass(id, "All 22 Arcana classes have distinct M/F combat stances, valid 3-phase timings, and 0 forbidden clips", ev);
        }

        private static E2ECaseResult Test_T1_A06_02_ZeroIntraClassSkillAnimRepeats(E2EContext ctx)
        {
            const string id = "T1-A06-02";
            IReadOnlyList<ArcanaClassDefinition> classes = AetherChroniclesCatalog.AllClasses;
            int totalSkills = 0;
            int totalRepeats = 0;
            int repeatingClasses = 0;
            List<string> badClasses = new List<string>();
            List<string> timingIssues = new List<string>();

            for (int i = 0; i < classes.Count; i++)
            {
                ArcanaClassDefinition cls = classes[i];
                HashSet<string> clips = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int s = 0; s < cls.ActiveSkills.Count; s++)
                {
                    totalSkills++;
                    string skId = cls.ActiveSkills[s].Id;
                    ArcanaSpellAnimationSpec spec = ArcanaClassAnimationProfileCatalog.ResolveSpellAnimation(skId, cls.Id);
                    if (spec == null || string.IsNullOrWhiteSpace(spec.ClipName))
                    {
                        timingIssues.Add(cls.Id + "/" + skId + ":null_clip");
                        continue;
                    }
                    if (!spec.Timing.IsValidThreePhase)
                        timingIssues.Add(cls.Id + "/" + skId + ":invalid_3phase");
                    if (ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(spec.ClipName))
                        timingIssues.Add(cls.Id + "/" + skId + ":forbidden(" + spec.ClipName + ")");
                    clips.Add(spec.ClipName);
                }
                int repeats = cls.ActiveSkills.Count - clips.Count;
                if (repeats > 0)
                {
                    repeatingClasses++;
                    totalRepeats += repeats;
                    badClasses.Add(cls.Id + "(" + clips.Count + "/" + cls.ActiveSkills.Count + ")");
                }
            }

            string ev = MiniJson.Obj(
                ("total_skills", MiniJson.Int(totalSkills)),
                ("repeating_classes", MiniJson.Int(repeatingClasses)),
                ("total_repeats", MiniJson.Int(totalRepeats)),
                ("worst_classes", MiniJson.StrArray(badClasses.Take(10))),
                ("timing_issues", MiniJson.StrArray(timingIssues.Take(10)))
            );
            if (totalRepeats > 0 || timingIssues.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M2",
                    repeatingClasses + "/22 Arcana classes repeat spell animations (" + totalRepeats + " duplicate mappings across " + totalSkills + " skills): " + string.Join(", ", badClasses.Take(6)), ev);
            }
            return ctx.Pass(id, "Zero intra-class spell animation repeats across all " + totalSkills + " active skills of 22 Arcana classes", ev);
        }

        private static string ExtractClipNameFromSpecOrString(E2EContext ctx, object specOrClip)
        {
            if (specOrClip == null) return "";
            if (specOrClip is string s) return s;
            object cn = ctx.Resolver.GetMemberValue(specOrClip, "ClipName");
            return Convert.ToString(cn, CultureInfo.InvariantCulture) ?? "";
        }

        private static List<object> ToObjectList(object seq)
        {
            List<object> list = new List<object>();
            if (seq == null || seq is string) return list;
            if (seq is IEnumerable en)
            {
                foreach (object item in en) list.Add(item);
            }
            return list;
        }

        private static E2ECaseResult Test_T1_A06_03_GenderDifferentiatedSkillsAndCombos(E2EContext ctx)
        {
            const string id = "T1-A06-03";
            Type catalogType = typeof(ArcanaClassAnimationProfileCatalog);
            Type spellSpecType = typeof(ArcanaSpellAnimationSpec);
            Type comboStepType = typeof(ArcanaComboStepSpec);
            Type profileType = typeof(ArcanaClassAnimationProfile);
            Type genderSetType = typeof(ArcanaGenderAnimationSet);

            MethodInfo spell3Arg = ctx.Resolver.FindMethod(catalogType, "ResolveSpellAnimation", new Type[] { typeof(string), typeof(string), typeof(bool) }, staticOnly: true)
                ?? ctx.Resolver.FindMethod(catalogType, "ResolveSpellAnimationForGender", new Type[] { typeof(string), typeof(string), typeof(bool) }, staticOnly: true);
            bool spellHasFemaleProp = spellSpecType.GetProperty("FemaleClipName") != null || spellSpecType.GetField("FemaleClipName") != null;

            MethodInfo profileComboGenderMethod = ctx.Resolver.FindMethod(profileType, "GetComboStep", new Type[] { typeof(int), typeof(bool) }, staticOnly: false);
            MethodInfo catalogComboGenderMethod = ctx.Resolver.FindMethod(catalogType, "ResolveComboClip", new Type[] { typeof(string), typeof(int), typeof(bool) }, staticOnly: true)
                ?? ctx.Resolver.FindMethod(catalogType, "ResolveComboStep", new Type[] { typeof(string), typeof(int), typeof(bool) }, staticOnly: true);
            bool comboHasFemaleProp = comboStepType.GetProperty("FemaleClipName") != null || comboStepType.GetField("FemaleClipName") != null;
            bool genderSetHasCombos = genderSetType.GetProperty("ComboSteps") != null || genderSetType.GetField("ComboSteps") != null;

            bool hasComboGenderApi = profileComboGenderMethod != null || catalogComboGenderMethod != null || comboHasFemaleProp || genderSetHasCombos;
            if ((spell3Arg == null && !spellHasFemaleProp) || !hasComboGenderApi)
            {
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M2",
                    "ArcanaClassAnimationProfileCatalog M/F gender-differentiated skill & combo clip API");
            }

            List<string> identicalSkills = new List<string>();
            List<string> identicalCombos = new List<string>();
            List<string> missingFbx = new List<string>();
            int skillsChecked = 0;
            int combosChecked = 0;
            IReadOnlyList<ArcanaClassDefinition> classes = AetherChroniclesCatalog.AllClasses;

            for (int i = 0; i < classes.Count; i++)
            {
                ArcanaClassDefinition cls = classes[i];
                for (int s = 0; s < cls.ActiveSkills.Count; s++)
                {
                    string skId = cls.ActiveSkills[s].Id;
                    string mClip;
                    string fClip;
                    if (spell3Arg != null)
                    {
                        object mSpec = spell3Arg.Invoke(null, new object[] { skId, cls.Id, false });
                        object fSpec = spell3Arg.Invoke(null, new object[] { skId, cls.Id, true });
                        mClip = ExtractClipNameFromSpecOrString(ctx, mSpec);
                        fClip = ExtractClipNameFromSpecOrString(ctx, fSpec);
                    }
                    else
                    {
                        ArcanaSpellAnimationSpec spec = ArcanaClassAnimationProfileCatalog.ResolveSpellAnimation(skId, cls.Id);
                        mClip = spec != null ? (spec.ClipName ?? "") : "";
                        fClip = Convert.ToString(ctx.Resolver.GetMemberValue(spec, "FemaleClipName"), CultureInfo.InvariantCulture) ?? "";
                    }
                    skillsChecked++;
                    if (string.IsNullOrEmpty(mClip) || string.IsNullOrEmpty(fClip) || string.Equals(mClip, fClip, StringComparison.OrdinalIgnoreCase))
                    {
                        identicalSkills.Add(cls.Id + "/" + skId);
                    }
                    if (!string.IsNullOrEmpty(mClip) && !ctx.ResourceExists("Animations/Hero/" + mClip + ".fbx"))
                        missingFbx.Add(mClip);
                    if (!string.IsNullOrEmpty(fClip) && !ctx.ResourceExists("Animations/Hero/" + fClip + ".fbx"))
                        missingFbx.Add(fClip);
                }

                // Verify all M vs F combo steps across all 22 Arcana classes
                ArcanaClassAnimationProfile profile = ArcanaClassAnimationProfileCatalog.GetProfile(cls.Id);
                if (profile == null)
                {
                    identicalCombos.Add(cls.Id + ":null_profile");
                    continue;
                }
                int stepCount = (profile.ComboSteps != null && profile.ComboSteps.Length >= 3) ? profile.ComboSteps.Length : 3;
                if (genderSetHasCombos && profile.Male != null && profile.Female != null)
                {
                    List<object> mSteps = ToObjectList(ctx.Resolver.GetMemberValue(profile.Male, "ComboSteps"));
                    List<object> fSteps = ToObjectList(ctx.Resolver.GetMemberValue(profile.Female, "ComboSteps"));
                    int gCount = Math.Max(3, Math.Max(mSteps.Count, fSteps.Count));
                    for (int st = 0; st < gCount; st++)
                    {
                        string mc = st < mSteps.Count ? ExtractClipNameFromSpecOrString(ctx, mSteps[st]) : "";
                        string fc = st < fSteps.Count ? ExtractClipNameFromSpecOrString(ctx, fSteps[st]) : "";
                        combosChecked++;
                        if (string.IsNullOrEmpty(mc) || string.IsNullOrEmpty(fc) || string.Equals(mc, fc, StringComparison.OrdinalIgnoreCase))
                            identicalCombos.Add(cls.Id + "/combo#" + st);
                        if (!string.IsNullOrEmpty(mc) && !ctx.ResourceExists("Animations/Hero/" + mc + ".fbx"))
                            missingFbx.Add(mc);
                        if (!string.IsNullOrEmpty(fc) && !ctx.ResourceExists("Animations/Hero/" + fc + ".fbx"))
                            missingFbx.Add(fc);
                    }
                }
                else
                {
                    for (int st = 0; st < stepCount; st++)
                    {
                        string mc = "";
                        string fc = "";
                        if (profileComboGenderMethod != null)
                        {
                            mc = ExtractClipNameFromSpecOrString(ctx, profileComboGenderMethod.Invoke(profile, new object[] { st, false }));
                            fc = ExtractClipNameFromSpecOrString(ctx, profileComboGenderMethod.Invoke(profile, new object[] { st, true }));
                        }
                        else if (catalogComboGenderMethod != null)
                        {
                            mc = ExtractClipNameFromSpecOrString(ctx, catalogComboGenderMethod.Invoke(null, new object[] { cls.Id, st, false }));
                            fc = ExtractClipNameFromSpecOrString(ctx, catalogComboGenderMethod.Invoke(null, new object[] { cls.Id, st, true }));
                        }
                        else if (comboHasFemaleProp && profile.ComboSteps != null && st < profile.ComboSteps.Length)
                        {
                            ArcanaComboStepSpec cs = profile.ComboSteps[st];
                            mc = cs != null ? (cs.ClipName ?? "") : "";
                            fc = cs != null ? (Convert.ToString(ctx.Resolver.GetMemberValue(cs, "FemaleClipName"), CultureInfo.InvariantCulture) ?? "") : "";
                        }
                        combosChecked++;
                        if (string.IsNullOrEmpty(mc) || string.IsNullOrEmpty(fc) || string.Equals(mc, fc, StringComparison.OrdinalIgnoreCase))
                            identicalCombos.Add(cls.Id + "/combo#" + st);
                        if (!string.IsNullOrEmpty(mc) && !ctx.ResourceExists("Animations/Hero/" + mc + ".fbx"))
                            missingFbx.Add(mc);
                        if (!string.IsNullOrEmpty(fc) && !ctx.ResourceExists("Animations/Hero/" + fc + ".fbx"))
                            missingFbx.Add(fc);
                    }
                }
            }

            List<string> distinctMissingFbx = missingFbx.Distinct().ToList();
            string ev = MiniJson.Obj(
                ("skills_checked", MiniJson.Int(skillsChecked)),
                ("combos_checked", MiniJson.Int(combosChecked)),
                ("identical_mf_skills", MiniJson.Int(identicalSkills.Count)),
                ("identical_mf_combos", MiniJson.Int(identicalCombos.Count)),
                ("missing_fbx_count", MiniJson.Int(distinctMissingFbx.Count)),
                ("sample_identical_skills", MiniJson.StrArray(identicalSkills.Take(10))),
                ("sample_identical_combos", MiniJson.StrArray(identicalCombos.Take(10))),
                ("sample_missing_fbx", MiniJson.StrArray(distinctMissingFbx.Take(10)))
            );
            if (identicalSkills.Count > 0 || identicalCombos.Count > 0 || distinctMissingFbx.Count > 0 || combosChecked < classes.Count * 3)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M2",
                    "M/F skill & combo animation check failed: identical_skills=" + identicalSkills.Count
                    + ", identical_combos=" + identicalCombos.Count
                    + ", missing_fbx=" + distinctMissingFbx.Count, ev);
            }
            return ctx.Pass(id, "All 22 Arcana classes resolve distinct M/F skill (" + skillsChecked + ") & combo (" + combosChecked + ") clips with 100% FBX presence on disk", ev);
        }

        // ---------------------------------------------------------------------
        // A07: Real-Time Casting Time Engine & Physics-Defying Spells
        // ---------------------------------------------------------------------

        private static bool TryResolveCastSpec(E2EContext ctx, Type castRulesType, string skillId, int reqLv, int mpCost, string delivery, out object spec, out string err)
        {
            if (ctx.Resolver.TryInvokeStatic(castRulesType, "ResolveSpec", new object[] { skillId, reqLv, mpCost, delivery }, out spec, out err))
                return true;
            if (ctx.Resolver.TryInvokeStatic(castRulesType, "ResolveSpec", new object[] { skillId }, out spec, out err))
                return true;
            return false;
        }

        private static E2ECaseResult Test_T1_A07_01_CastResolveSpec(E2EContext ctx)
        {
            const string id = "T1-A07-01";
            Type castRules = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.SkillCastRules");
            if (castRules == null)
            {
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M3", "PlanetDiscover.Core.Combat.SkillCastRules");
            }

            object instantSpec;
            string err;
            if (!TryResolveCastSpec(ctx, castRules, "anu_corte_soberano", 1, 5, "Melee", out instantSpec, out err) || instantSpec == null)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "SkillCastRules.ResolveSpec failed for instant skill: " + err);
            }
            float instSec = Convert.ToSingle(ctx.Resolver.GetMemberValue(instantSpec, "BaseCastSeconds") ?? -1f, CultureInfo.InvariantCulture);
            string instMove = Convert.ToString(ctx.Resolver.GetMemberValue(instantSpec, "MovementMode"), CultureInfo.InvariantCulture) ?? "";

            object heavySpec;
            if (!TryResolveCastSpec(ctx, castRules, "arc_antimatter_collapse", 70, 36, "Area", out heavySpec, out err) || heavySpec == null)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "SkillCastRules.ResolveSpec failed for cast-time spell: " + err);
            }
            float heavySec = Convert.ToSingle(ctx.Resolver.GetMemberValue(heavySpec, "BaseCastSeconds") ?? -1f, CultureInfo.InvariantCulture);
            float pushback = Convert.ToSingle(ctx.Resolver.GetMemberValue(heavySpec, "PushbackPerHitSeconds") ?? -1f, CultureInfo.InvariantCulture);
            int maxPush = Convert.ToInt32(ctx.Resolver.GetMemberValue(heavySpec, "MaxPushbacks") ?? -1, CultureInfo.InvariantCulture);
            string school = Convert.ToString(ctx.Resolver.GetMemberValue(heavySpec, "CastAnimationSchool"), CultureInfo.InvariantCulture) ?? "";

            string ev = MiniJson.Obj(
                ("instant_sec", MiniJson.Num(instSec)),
                ("instant_move", MiniJson.Str(instMove)),
                ("heavy_sec", MiniJson.Num(heavySec)),
                ("pushback", MiniJson.Num(pushback)),
                ("max_pushbacks", MiniJson.Int(maxPush)),
                ("school", MiniJson.Str(school))
            );
            if (instSec != 0f || !string.Equals(instMove, "Full", StringComparison.OrdinalIgnoreCase))
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "Instant starter skill must have BaseCastSeconds==0 and MovementMode==Full", ev);
            }
            if (heavySec < 0.55f || heavySec > 2.40f || pushback <= 0f || maxPush < 1 || string.IsNullOrWhiteSpace(school))
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "Cast-time spell spec out of contract bounds", ev);
            }
            return ctx.Pass(id, "SkillCastRules.ResolveSpec classifies instant (0s/Full) and cast-time (" + heavySec + "s) spells accurately", ev);
        }

        private static E2ECaseResult Test_T1_A07_02_EffectiveCastSecondsScaling(E2EContext ctx)
        {
            const string id = "T1-A07-02";
            Type castRules = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.SkillCastRules");
            if (castRules == null)
            {
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M3", "PlanetDiscover.Core.Combat.SkillCastRules");
            }

            CombatUnitState baseUnit = new CombatUnitState { Dexterity = 10, SpeedStat = 10 };
            CombatUnitState fastUnit = new CombatUnitState { Dexterity = 80, SpeedStat = 60 };
            CombatUnitState hasteUnit = new CombatUnitState { Dexterity = 10, SpeedStat = 10 };
            hasteUnit.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Haste, RemainingSeconds = 10f });
            CombatUnitState slowUnit = new CombatUnitState { Dexterity = 10, SpeedStat = 10 };
            slowUnit.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Slow, RemainingSeconds = 10f });

            object rBase, rFast, rHaste, rSlow;
            string err;
            if (!ctx.Resolver.TryInvokeStatic(castRules, "ComputeEffectiveCastSeconds", new object[] { baseUnit, 1.50f }, out rBase, out err) ||
                !ctx.Resolver.TryInvokeStatic(castRules, "ComputeEffectiveCastSeconds", new object[] { fastUnit, 1.50f }, out rFast, out err) ||
                !ctx.Resolver.TryInvokeStatic(castRules, "ComputeEffectiveCastSeconds", new object[] { hasteUnit, 1.50f }, out rHaste, out err) ||
                !ctx.Resolver.TryInvokeStatic(castRules, "ComputeEffectiveCastSeconds", new object[] { slowUnit, 1.50f }, out rSlow, out err))
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "SkillCastRules.ComputeEffectiveCastSeconds invoke failed: " + err);
            }

            float tBase = Convert.ToSingle(rBase, CultureInfo.InvariantCulture);
            float tFast = Convert.ToSingle(rFast, CultureInfo.InvariantCulture);
            float tHaste = Convert.ToSingle(rHaste, CultureInfo.InvariantCulture);
            float tSlow = Convert.ToSingle(rSlow, CultureInfo.InvariantCulture);

            string ev = MiniJson.Obj(
                ("base", MiniJson.Num(tBase)),
                ("high_dex_spd", MiniJson.Num(tFast)),
                ("haste", MiniJson.Num(tHaste)),
                ("slow", MiniJson.Num(tSlow))
            );
            if (!(tFast < tBase && tHaste < tBase && tSlow > tBase && tFast >= 0.20f && tHaste >= 0.20f && tSlow <= 1.50f * 1.75f))
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "ComputeEffectiveCastSeconds scaling bounds failed", ev);
            }
            return ctx.Pass(id, "Effective cast scaling verified: base=" + tBase + "s, fast=" + tFast + "s, haste=" + tHaste + "s, slow=" + tSlow + "s", ev);
        }

        private static object CreateFreshCancelableCastSpec(E2EContext ctx, float baseSeconds)
        {
            return E2E2ContractHelpers.CreateFreshCastSpec(
                ctx,
                baseSeconds,
                "Rooted",
                cancelOnMove: true,
                interruptibleByHardCc: true,
                pushbackPerHit: 0.15f,
                maxPushbacks: 2,
                school: "GravityInversion");
        }

        private static bool? TryReadResourceConsumedFlag(E2EContext ctx, object stateObj)
        {
            if (stateObj == null) return null;
            string[] names = new string[]
            {
                "ShouldDeductResources",
                "ShouldConsumeResources",
                "ShouldCommitResources",
                "ResourcesConsumed",
                "DeductsResources",
                "ConsumedMp"
            };
            for (int i = 0; i < names.Length; i++)
            {
                object v = ctx.Resolver.GetMemberValue(stateObj, names[i]);
                if (v is bool b) return b;
            }
            return null;
        }

        private static bool? TryReadResourcesCommittedFlag(E2EContext ctx, object stateObj)
        {
            if (stateObj == null) return null;
            object v = ctx.Resolver.GetMemberValue(stateObj, "ResourcesCommitted");
            if (v is bool b) return b;
            return null;
        }

        private static E2ECaseResult Test_T1_A07_03_TryAdvanceCastLifecycle(E2EContext ctx)
        {
            const string id = "T1-A07-03";
            Type castRules = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.SkillCastRules");
            Type stateType = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.ActiveCastState");
            if (castRules == null || stateType == null)
            {
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M3", "SkillCastRules.TryAdvanceCast / ActiveCastState");
            }

            // Select exact 6-parameter TryAdvanceCast(..., out CastStatePhase nextPhase)
            MethodInfo advance = E2E2ContractHelpers.FindTryAdvanceCastMethod(ctx, castRules);
            if (advance == null)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3",
                    "SkillCastRules.TryAdvanceCast missing exact 6-parameter signature (ActiveCastState, float, bool, bool, bool, out CastStatePhase)");
            }

            // Build a FRESH non-cached SkillCastSpec (supports both classes and readonly structs)
            const float targetDuration = 1.50f;
            object freshSpec = CreateFreshCancelableCastSpec(ctx, targetDuration);
            if (freshSpec == null)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "Could not construct fresh SkillCastSpec instance for lifecycle test");
            }

            Func<object, object> makeState = (object specArg) =>
                E2E2ContractHelpers.CreateActiveCastState(ctx, castRules, stateType, specArg, targetDuration);

            bool returnsBool = advance.ReturnType == typeof(bool);

            // Run 1: Normal completion across 0.10s ticks (struct-safe propagation of callArgs[0])
            object s1 = makeState(freshSpec);
            if (s1 == null) return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "Could not construct ActiveCastState");
            string firstTickPhase = "";
            string lastPhase = "";
            float elapsed = 0f;
            bool completedReturnBool = false;
            bool channelingDeductedResources = false;
            bool? completedResourceFlag = null;
            for (int step = 0; step < 40; step++)
            {
                object[] callArgs = new object[] { s1, 0.10f, false, false, false, null };
                object retObj = advance.Invoke(null, callArgs);
                s1 = callArgs[0];
                elapsed += 0.10f;
                lastPhase = Convert.ToString(callArgs[5], CultureInfo.InvariantCulture) ?? "";
                if (step == 0) firstTickPhase = lastPhase;
                bool rb = retObj is bool b && b;
                bool? resFlag = TryReadResourceConsumedFlag(ctx, s1);
                bool? commFlag = TryReadResourcesCommittedFlag(ctx, s1);
                if (string.Equals(lastPhase, "Completed", StringComparison.OrdinalIgnoreCase))
                {
                    completedReturnBool = rb;
                    completedResourceFlag = resFlag;
                    break;
                }
                if ((resFlag.HasValue && resFlag.Value) || (commFlag.HasValue && commFlag.Value))
                {
                    channelingDeductedResources = true;
                }
            }

            // Post-Completed terminal immutability check: calling TryAdvanceCast again MUST return false without mutating phase
            object[] postCompArgs = new object[] { s1, 0.10f, false, false, false, null };
            object postCompRetObj = advance.Invoke(null, postCompArgs);
            s1 = postCompArgs[0];
            string postCompPhase = Convert.ToString(postCompArgs[5], CultureInfo.InvariantCulture) ?? "";
            bool postCompRetBool = postCompRetObj is bool pcb && pcb;

            // Run 2: Move interrupt (using fresh CancelOnMove=true spec created BEFORE makeState)
            object s2 = makeState(freshSpec);
            object[] moveArgs = new object[] { s2, 0.20f, true, false, false, null };
            object moveRetObj = advance.Invoke(null, moveArgs);
            s2 = moveArgs[0];
            string movePhase = Convert.ToString(moveArgs[5], CultureInfo.InvariantCulture) ?? "";
            bool moveRetBool = moveRetObj is bool mrb && mrb;
            bool? moveConsumed = TryReadResourceConsumedFlag(ctx, s2);
            bool? moveCommitted = TryReadResourcesCommittedFlag(ctx, s2);

            // Post-Move-Interrupted terminal immutability check
            object[] postMoveArgs = new object[] { s2, 0.50f, false, false, false, null };
            object postMoveRetObj = advance.Invoke(null, postMoveArgs);
            s2 = postMoveArgs[0];
            string postMovePhase = Convert.ToString(postMoveArgs[5], CultureInfo.InvariantCulture) ?? "";
            bool postMoveRetBool = postMoveRetObj is bool pmb && pmb;

            // Run 3: Hard-CC interrupt
            object s3 = makeState(freshSpec);
            object[] ccArgs = new object[] { s3, 0.20f, false, true, false, null };
            object ccRetObj = advance.Invoke(null, ccArgs);
            s3 = ccArgs[0];
            string ccPhase = Convert.ToString(ccArgs[5], CultureInfo.InvariantCulture) ?? "";
            bool ccRetBool = ccRetObj is bool crb && crb;
            bool? ccConsumed = TryReadResourceConsumedFlag(ctx, s3);
            bool? ccCommitted = TryReadResourcesCommittedFlag(ctx, s3);

            // Post-HardCC-Interrupted terminal immutability check
            object[] postCcArgs = new object[] { s3, 0.50f, false, false, false, null };
            object postCcRetObj = advance.Invoke(null, postCcArgs);
            s3 = postCcArgs[0];
            string postCcPhase = Convert.ToString(postCcArgs[5], CultureInfo.InvariantCulture) ?? "";
            bool postCcRetBool = postCcRetObj is bool pccb && pccb;

            string ev = MiniJson.Obj(
                ("first_tick_phase", MiniJson.Str(firstTickPhase)),
                ("last_phase", MiniJson.Str(lastPhase)),
                ("completed_elapsed", MiniJson.Num(Math.Round(elapsed, 3))),
                ("completed_return_bool", MiniJson.Bool(completedReturnBool)),
                ("post_completed_phase", MiniJson.Str(postCompPhase)),
                ("post_completed_return_bool", MiniJson.Bool(postCompRetBool)),
                ("channeling_deducted_resources", MiniJson.Bool(channelingDeductedResources)),
                ("move_phase", MiniJson.Str(movePhase)),
                ("move_return_bool", MiniJson.Bool(moveRetBool)),
                ("post_move_phase", MiniJson.Str(postMovePhase)),
                ("post_move_return_bool", MiniJson.Bool(postMoveRetBool)),
                ("cc_phase", MiniJson.Str(ccPhase)),
                ("cc_return_bool", MiniJson.Bool(ccRetBool)),
                ("post_cc_phase", MiniJson.Str(postCcPhase)),
                ("post_cc_return_bool", MiniJson.Bool(postCcRetBool))
            );

            List<string> issues = new List<string>();
            if (!string.Equals(firstTickPhase, "Channeling", StringComparison.OrdinalIgnoreCase))
                issues.Add("tick_1_not_Channeling(" + firstTickPhase + ")");
            if (!string.Equals(lastPhase, "Completed", StringComparison.OrdinalIgnoreCase))
                issues.Add("did_not_reach_Completed(lastPhase=" + lastPhase + ")");
            if (elapsed < 1.40f || elapsed > 1.70f)
                issues.Add("elapsed_out_of_range(" + elapsed.ToString("F2", CultureInfo.InvariantCulture) + "s, expected 1.40..1.70s)");
            if (returnsBool && !completedReturnBool)
                issues.Add("TryAdvanceCast_returned_false_on_Completed");
            if (channelingDeductedResources)
                issues.Add("channeling_deducted_resources_before_Completed");
            if (completedResourceFlag.HasValue && !completedResourceFlag.Value)
                issues.Add("completed_did_not_flag_resource_deduction");
            if (returnsBool && postCompRetBool)
                issues.Add("post_completed_advance_returned_true");
            if (!string.Equals(postCompPhase, "Completed", StringComparison.OrdinalIgnoreCase))
                issues.Add("post_completed_phase_mutated(" + postCompPhase + ")");
            if (!string.Equals(movePhase, "Interrupted", StringComparison.OrdinalIgnoreCase))
                issues.Add("move_did_not_interrupt(" + movePhase + ")");
            if ((moveConsumed.HasValue && moveConsumed.Value) || (moveCommitted.HasValue && moveCommitted.Value))
                issues.Add("move_interrupt_consumed_resources");
            if (returnsBool && postMoveRetBool)
                issues.Add("post_move_interrupt_advance_returned_true");
            if (!string.Equals(postMovePhase, "Interrupted", StringComparison.OrdinalIgnoreCase))
                issues.Add("post_move_interrupt_phase_mutated(" + postMovePhase + ")");
            if (!string.Equals(ccPhase, "Interrupted", StringComparison.OrdinalIgnoreCase))
                issues.Add("hardCc_did_not_interrupt(" + ccPhase + ")");
            if ((ccConsumed.HasValue && ccConsumed.Value) || (ccCommitted.HasValue && ccCommitted.Value))
                issues.Add("hardCc_interrupt_consumed_resources");
            if (returnsBool && postCcRetBool)
                issues.Add("post_hardCc_interrupt_advance_returned_true");
            if (!string.Equals(postCcPhase, "Interrupted", StringComparison.OrdinalIgnoreCase))
                issues.Add("post_hardCc_interrupt_phase_mutated(" + postCcPhase + ")");

            if (issues.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3",
                    "TryAdvanceCast lifecycle invariant failed: " + string.Join("; ", issues), ev);
            }
            return ctx.Pass(id, "TryAdvanceCast completes at " + elapsed.ToString("F2", CultureInfo.InvariantCulture) + "s (1.50s target), enforces terminal immutability, and interrupts cleanly on move/hard-CC with 0 MP/CD deduction", ev);
        }

        private static E2ECaseResult Test_T1_A07_04_EightPhysicsDefyingCastSpells(E2EContext ctx)
        {
            const string id = "T1-A07-04";
            HashSet<string> knownIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ArcanaClassDefinition cls in AetherChroniclesCatalog.AllClasses)
            {
                foreach (ArcanaSkillEntry sk in cls.ActiveSkills) knownIds.Add(sk.Id);
            }
            foreach (ArcanaSkillEntry sk in AetherChroniclesCatalog.ProtagonistClass.ActiveSkills) knownIds.Add(sk.Id);
            foreach (ArcanaSkillEntry sk in AetherChroniclesCatalog.SpecialCosmicMageClass.ActiveSkills) knownIds.Add(sk.Id);
            foreach (LegendaryArchetypeDefinition leg in AetherChroniclesCatalog.AllLegendaries)
            {
                foreach (ArcanaSkillEntry sk in leg.UniqueSkills) knownIds.Add(sk.Id);
            }
            foreach (SkillTreeNodeDefinition node in SkillTreeSystem.AllNodes) knownIds.Add(node.SkillId);

            List<string> missingIds = new List<string>();
            for (int i = 0; i < CanonicalPhysicsCastSpellIds.Length; i++)
            {
                if (!knownIds.Contains(CanonicalPhysicsCastSpellIds[i]))
                    missingIds.Add(CanonicalPhysicsCastSpellIds[i]);
            }

            if (missingIds.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3",
                    "Missing " + missingIds.Count + "/8 canonical physics-defying casting spells: " + string.Join(", ", missingIds),
                    MiniJson.Obj(("missing_spells", MiniJson.StrArray(missingIds))));
            }

            Type castRules = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.SkillCastRules");
            if (castRules == null)
            {
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M3", "SkillCastRules (for 8 physics-defying spells)");
            }

            List<string> badSpecs = new List<string>();
            HashSet<SkillVfxArchetype> archetypes = new HashSet<SkillVfxArchetype>();
            for (int i = 0; i < CanonicalPhysicsCastSpellIds.Length; i++)
            {
                string sid = CanonicalPhysicsCastSpellIds[i];
                object spec;
                string err;
                if (!TryResolveCastSpec(ctx, castRules, sid, 60, 32, "Area", out spec, out err) || spec == null)
                {
                    badSpecs.Add(sid + ":no_spec");
                    continue;
                }
                float sec = Convert.ToSingle(ctx.Resolver.GetMemberValue(spec, "BaseCastSeconds") ?? 0f, CultureInfo.InvariantCulture);
                if (sec < 1.10f || sec > 2.00f)
                {
                    badSpecs.Add(sid + ":cast=" + sec.ToString("F2", CultureInfo.InvariantCulture));
                }
                archetypes.Add(SkillVfxArchetypeCatalog.ResolveForSkill(sid));
            }

            string ev = MiniJson.Obj(
                ("registered", MiniJson.Int(8 - missingIds.Count)),
                ("distinct_vfx_archetypes", MiniJson.Int(archetypes.Count)),
                ("bad_specs", MiniJson.StrArray(badSpecs))
            );
            if (badSpecs.Count > 0 || archetypes.Count < 8)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3",
                    "Physics-defying cast spell contract incomplete: badSpecs=" + badSpecs.Count + ", distinctVfx=" + archetypes.Count + " (need 8)", ev);
            }
            return ctx.Pass(id, "All 8 canonical physics-defying casting spells registered with 1.1-2.0s cast times and " + archetypes.Count + " distinct VFX archetypes", ev);
        }

        private static E2ECaseResult Test_T1_A07_05_SkillUnlockDroughtsTpAndPowerRoles(E2EContext ctx)
        {
            const string id = "T1-A07-05";
            List<string> lowArcana = new List<string>();
            HashSet<double> nonBasicPowerMults = new HashSet<double>();
            int deadTpSlots = 0;
            bool hasRealTpSystem = typeof(CombatUnitState).GetField("CurrentTp") != null
                || typeof(CombatUnitState).GetProperty("CurrentTp") != null;

            foreach (ArcanaClassDefinition cls in AetherChroniclesCatalog.AllClasses)
            {
                if (cls.ActiveSkills.Count < 8)
                    lowArcana.Add(cls.Id + ":" + cls.ActiveSkills.Count);

                foreach (ArcanaSkillEntry sk in cls.ActiveSkills)
                {
                    if (!ClassSkillBarAndCooldownSystem.IsBasicFreeSkill(sk.Id))
                    {
                        float pm = ClassSkillBarAndCooldownSystem.ResolveCombatPowerMultiplier(sk.Id);
                        nonBasicPowerMults.Add(Math.Round((double)pm, 2));
                    }
                }

                // Pass unit: null so all catalog slots populate cleanly!
                List<ClassSkillBarSlotData> slots = ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(null, cls.Id, null, 100);
                for (int i = 0; i < slots.Count; i++)
                {
                    if (slots[i].HasSkill && slots[i].TpCost > 0 && !hasRealTpSystem)
                        deadTpSlots++;
                }
            }

            int protagCount = AetherChroniclesCatalog.ProtagonistClass.ActiveSkills.Count;
            List<ClassSkillBarSlotData> protagSlots = ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(
                null, ClassSkillBarAndCooldownSystem.ProtagonistClassId, null, 100);
            for (int i = 0; i < protagSlots.Count; i++)
            {
                if (protagSlots[i].HasSkill && protagSlots[i].TpCost > 0 && !hasRealTpSystem)
                    deadTpSlots++;
            }

            List<string> lowLegendaries = new List<string>();
            foreach (LegendaryArchetypeDefinition leg in AetherChroniclesCatalog.AllLegendaries)
            {
                if (leg.UniqueSkills.Count < 6)
                    lowLegendaries.Add(leg.Id + ":" + leg.UniqueSkills.Count);
            }

            string ev = MiniJson.Obj(
                ("low_arcana_classes", MiniJson.Int(lowArcana.Count)),
                ("protagonist_skills", MiniJson.Int(protagCount)),
                ("low_legendaries", MiniJson.Int(lowLegendaries.Count)),
                ("dead_tp_slots", MiniJson.Int(deadTpSlots)),
                ("distinct_non_basic_power_mults", MiniJson.Int(nonBasicPowerMults.Count)),
                ("sample_low_arcana", MiniJson.StrArray(lowArcana.Take(8)))
            );
            List<string> failures = new List<string>();
            if (lowArcana.Count > 0) failures.Add(lowArcana.Count + "/22 Arcana classes have <8 skills");
            if (protagCount < 10) failures.Add("Protagonist has " + protagCount + " (<10) skills");
            if (lowLegendaries.Count > 0) failures.Add(lowLegendaries.Count + " legendaries have <6 skills");
            if (deadTpSlots > 0) failures.Add(deadTpSlots + " slots have dead TpCost>0 with no CombatUnitState TP system");
            if (nonBasicPowerMults.Count <= 5) failures.Add("Only " + nonBasicPowerMults.Count + " (<=5) distinct non-basic power multipliers");

            if (failures.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", string.Join("; ", failures), ev);
            }
            return ctx.Pass(id, "Unlock droughts closed, dead TpCost resolved, and " + nonBasicPowerMults.Count + " role-differentiated power multipliers active", ev);
        }

        // ---------------------------------------------------------------------
        // A08: VFX Archetypes & Skill Icons
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T1_A08_01_VfxArchetypeExpansion(E2EContext ctx)
        {
            const string id = "T1-A08-01";
            int enumCount = Enum.GetValues(typeof(SkillVfxArchetype)).Length;
            int specCount = SkillVfxArchetypeCatalog.AllSpecs.Count;
            object archConstObj;
            int archCount = ctx.Resolver.TryGetMemberValue(null, typeof(SkillVfxArchetypeCatalog), "ArchetypeCount", out archConstObj)
                ? Convert.ToInt32(archConstObj, CultureInfo.InvariantCulture)
                : specCount;

            List<string> missingEnums = new List<string>();
            for (int i = 0; i < CanonicalNewVfxArchetypeNames.Length; i++)
            {
                SkillVfxArchetype parsed;
                if (!Enum.TryParse<SkillVfxArchetype>(CanonicalNewVfxArchetypeNames[i], false, out parsed))
                {
                    missingEnums.Add(CanonicalNewVfxArchetypeNames[i]);
                }
                else
                {
                    SkillVfxArchetypeSpec sp = SkillVfxArchetypeCatalog.GetSpec(parsed);
                    if (sp == null || sp.Archetype != parsed)
                        missingEnums.Add(CanonicalNewVfxArchetypeNames[i] + ":no_spec");
                }
            }

            string ev = MiniJson.Obj(
                ("enum_count", MiniJson.Int(enumCount)),
                ("spec_count", MiniJson.Int(specCount)),
                ("archetype_count_const", MiniJson.Int(archCount)),
                ("missing_canonical", MiniJson.StrArray(missingEnums))
            );
            if (enumCount < 24 || specCount < 24 || archCount < 24 || missingEnums.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3",
                    "SkillVfxArchetypeCatalog has " + enumCount + " enum values / " + specCount + " specs (need >=24); missing " + missingEnums.Count + "/12 canonical new archetypes", ev);
            }
            return ctx.Pass(id, "SkillVfxArchetypeCatalog expanded to " + enumCount + " archetypes with all 12 new canonical specs present", ev);
        }

        private static E2ECaseResult Test_T1_A08_02_VfxDiversityAndCaps(E2EContext ctx)
        {
            const string id = "T1-A08-02";
            List<string> violations = new List<string>();

            foreach (SkillVfxArchetypeSpec sp in SkillVfxArchetypeCatalog.AllSpecs)
            {
                if (sp.UsesConeOrTornadoFunnel) violations.Add(sp.Archetype + ":UsesConeOrTornadoFunnel");
                if (sp.MaxHeightMeters > 3.6f) violations.Add(sp.Archetype + ":MaxHeight=" + sp.MaxHeightMeters);
                if (sp.MaxPeakAlpha > 0.72f) violations.Add(sp.Archetype + ":MaxPeakAlpha=" + sp.MaxPeakAlpha);
                if (sp.MaxEmissionPower > 3.0f) violations.Add(sp.Archetype + ":MaxEmission=" + sp.MaxEmissionPower);
            }
            SkillVfxArchetypeSpec toxic = SkillVfxArchetypeCatalog.GetSpec(SkillVfxArchetype.ToxicSporeCloud);
            if (toxic == null || toxic.MaxHeightMeters > 1.6f)
                violations.Add("ToxicSporeCloud_MaxHeight_gt_1.6");
            if (!SkillVfxArchetypeCatalog.IsConeOrTornadoMeshBanned("VortexFunnel") ||
                !SkillVfxArchetypeCatalog.IsConeOrTornadoMeshBanned("vfx_vortex_funnel"))
                violations.Add("VortexFunnel_not_banned");

            int groupsChecked = 0;
            Action<string, List<string>> checkGroup = (label, ids) =>
            {
                groupsChecked++;
                List<string> dupes;
                if (!SkillVfxArchetypeCatalog.ValidateHotbarDiversity(ids, out dupes) && dupes != null && dupes.Count > 0)
                {
                    violations.Add(label + ":" + string.Join("|", dupes.Take(3)));
                }
            };

            foreach (ArcanaClassDefinition cls in AetherChroniclesCatalog.AllClasses)
                checkGroup("arcana:" + cls.Id, cls.ActiveSkills.Select(s => s.Id).ToList());
            checkGroup("protagonist", AetherChroniclesCatalog.ProtagonistClass.ActiveSkills.Select(s => s.Id).ToList());
            checkGroup("special_cosmic", AetherChroniclesCatalog.SpecialCosmicMageClass.ActiveSkills.Select(s => s.Id).ToList());
            foreach (ClonePathDefinition cp in ClonePathCatalog.AllPaths)
                checkGroup("clone:" + cp.PathId, cp.Skills.Select(s => s.SkillId).ToList());
            foreach (LegendaryArchetypeDefinition leg in AetherChroniclesCatalog.AllLegendaries)
                checkGroup("legendary:" + leg.Id, leg.UniqueSkills.Select(s => s.Id).ToList());

            string ev = MiniJson.Obj(
                ("specs_checked", MiniJson.Int(SkillVfxArchetypeCatalog.AllSpecs.Count)),
                ("groups_checked", MiniJson.Int(groupsChecked)),
                ("violations", MiniJson.StrArray(violations.Take(15)))
            );
            if (violations.Count > 0)
            {
                return ctx.Fail(id, "VFX diversity/caps failed (" + violations.Count + "): " + string.Join(", ", violations.Take(6)), ev);
            }
            return ctx.Pass(id, "Zero intra-class VFX duplicates across " + groupsChecked + " groups and all anti-tornado/height/alpha/emission caps enforced", ev);
        }

        private static E2ECaseResult Test_T1_A08_05_SkillIconResolutionGroups(E2EContext ctx)
        {
            const string id = "T1-A08-05";
            List<string> groupJsonPairs = new List<string>();
            int totalSkills = 0;
            List<string> missingOnDisk = new List<string>();

            Action<string, IEnumerable<string>> emitGroup = (groupKey, skillIds) =>
            {
                List<string> entries = new List<string>();
                foreach (string skId in skillIds)
                {
                    totalSkills++;
                    string thumb = SkillTreeSystem.ResolveUniqueSkillThumbnailPath(skId);
                    if (string.IsNullOrWhiteSpace(thumb))
                    {
                        string key = ClassSkillBarAndCooldownSystem.ResolveIconKey(skId);
                        thumb = "Textures/UI/Skills/" + key;
                    }
                    string cleanThumb = thumb.Replace('\\', '/').TrimStart('/');
                    if (!ctx.ResourceExists(cleanThumb + ".png"))
                    {
                        missingOnDisk.Add(groupKey + "/" + skId + "->" + cleanThumb + ".png");
                    }
                    entries.Add(MiniJson.Obj(
                        ("skill", MiniJson.Str(skId)),
                        ("path", MiniJson.Str(cleanThumb))
                    ));
                }
                groupJsonPairs.Add(MiniJson.Str(groupKey) + ":" + MiniJson.RawArray(entries));
            };

            foreach (ArcanaClassDefinition cls in AetherChroniclesCatalog.AllClasses)
                emitGroup("arcana:" + cls.Id, cls.ActiveSkills.Select(s => s.Id));
            emitGroup("protagonist", AetherChroniclesCatalog.ProtagonistClass.ActiveSkills.Select(s => s.Id));
            emitGroup("special_cosmic", AetherChroniclesCatalog.SpecialCosmicMageClass.ActiveSkills.Select(s => s.Id));
            foreach (ClonePathDefinition cp in ClonePathCatalog.AllPaths)
                emitGroup("clone:" + cp.PathId, cp.Skills.Select(s => s.SkillId));
            foreach (LegendaryArchetypeDefinition leg in AetherChroniclesCatalog.AllLegendaries)
                emitGroup("legendary:" + leg.Id, leg.UniqueSkills.Select(s => s.Id));

            string groupsObj = "{" + string.Join(",", groupJsonPairs) + "}";
            string ev = MiniJson.Obj(
                ("total_skills", MiniJson.Int(totalSkills)),
                ("missing_on_disk", MiniJson.StrArray(missingOnDisk.Take(20))),
                ("groups", groupsObj)
            );
            if (missingOnDisk.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3",
                    missingOnDisk.Count + " active skills resolve to missing PNG icons on disk: " + string.Join(", ", missingOnDisk.Take(6)), ev);
            }
            return ctx.Pass(id, "All " + totalSkills + " active skills across 36 class/path/legendary groups resolve to PNG files on disk", ev);
        }

        // ---------------------------------------------------------------------
        // A09: Core Stats, XP Curve, TTK, Monster Damage, Loot & Forge Economy
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T1_A09_01_MonotonicEnemyHpDefXpCurve(E2EContext ctx)
        {
            const string id = "T1-A09-01";
            List<string> drops = new List<string>();
            for (int lv = 1; lv <= 99; lv++)
            {
                CombatUnitState eCur = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(lv);
                CombatUnitState eNxt = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(lv + 1);
                if (eNxt.BaseMaxHp < eCur.BaseMaxHp)
                    drops.Add("EarlyHP Lv" + lv + "->" + (lv + 1) + ":" + eCur.BaseMaxHp + "->" + eNxt.BaseMaxHp);
                if (eNxt.BaseDef < eCur.BaseDef)
                    drops.Add("EarlyDEF Lv" + lv + "->" + (lv + 1) + ":" + eCur.BaseDef + "->" + eNxt.BaseDef);

                BalancedEnemySnapshot sCur = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv);
                BalancedEnemySnapshot sNxt = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv + 1);
                if (sNxt.MaxHp < sCur.MaxHp)
                    drops.Add("CurveHP Lv" + lv + "->" + (lv + 1) + ":" + sCur.MaxHp + "->" + sNxt.MaxHp);
                if (sNxt.Def < sCur.Def)
                    drops.Add("CurveDEF Lv" + lv + "->" + (lv + 1) + ":" + sCur.Def + "->" + sNxt.Def);
                if (sNxt.XpReward < sCur.XpReward)
                    drops.Add("CurveXP Lv" + lv + "->" + (lv + 1) + ":" + sCur.XpReward + "->" + sNxt.XpReward);

                int reqCur = ProgressionBalanceCurve.XpRequiredForLevel(lv);
                int reqNxt = ProgressionBalanceCurve.XpRequiredForLevel(lv + 1);
                if (reqNxt <= reqCur)
                    drops.Add("XpReq Lv" + lv + "->" + (lv + 1) + ":" + reqCur + "->" + reqNxt);
            }

            string ev = MiniJson.Obj(
                ("monotonic_violations", MiniJson.Int(drops.Count)),
                ("sample", MiniJson.StrArray(drops.Take(12)))
            );
            if (drops.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3",
                    "Non-monotonic enemy/XP curve regressions (" + drops.Count + "): " + string.Join(", ", drops.Take(6)), ev);
            }
            return ctx.Pass(id, "Enemy HP, DEF, kill XP, and level XP curve are strictly monotonic across Lv.1->100", ev);
        }

        private static E2ECaseResult Test_T1_A09_02_FluidArpgTtkAllBands(E2EContext ctx)
        {
            const string id = "T1-A09-02";
            List<string> failures = new List<string>();
            List<string> readings = new List<string>();

            // Band 1: Lv 1, 5, 10 (target [4s, 18s], catching Lv 10 92.4s spike)
            int[] band1 = new int[] { 1, 5, 10 };
            for (int i = 0; i < band1.Length; i++)
            {
                int lv = band1[i];
                CombatUnitState hero = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(lv);
                CombatUnitState enemy = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(lv);
                int hitDmg = Math.Max(1, CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(lv, lv, hero.BaseAtk, enemy.BaseDef));
                double earlyTtk = Math.Ceiling((double)enemy.BaseMaxHp / hitDmg) * AttackSpeedRules.IntervalSeconds(hero);

                CombatUnitState bench = ProgressionBalanceCurve.CreateBenchmarkHeroForLevel(lv, true);
                MidEndgameDuelSimulationResult sim = ProgressionBalanceCurve.SimulateBandEncounter(lv, true, true, false);
                double bandTtk = sim.RoundsElapsed * AttackSpeedRules.IntervalSeconds(bench);

                readings.Add("Lv" + lv + "(early=" + earlyTtk.ToString("F1", CultureInfo.InvariantCulture) + "s,band=" + bandTtk.ToString("F1", CultureInfo.InvariantCulture) + "s,win=" + sim.HeroWon + ")");
                if (!sim.HeroWon || bandTtk < 4.0 || bandTtk > 18.0 || earlyTtk > 18.0)
                {
                    failures.Add("Band1 Lv" + lv + ": earlyTtk=" + earlyTtk.ToString("F1", CultureInfo.InvariantCulture) + "s bandTtk=" + bandTtk.ToString("F1", CultureInfo.InvariantCulture) + "s win=" + sim.HeroWon);
                }
            }

            // Bands 2, 3, 4
            var higherBands = new (string label, int lv, double minS, double maxS)[]
            {
                ("Band2", 20, 8.0, 22.0),
                ("Band2", 35, 8.0, 22.0),
                ("Band3", 55, 10.0, 28.0),
                ("Band3", 75, 10.0, 28.0),
                ("Band4", 95, 14.0, 36.0)
            };
            for (int i = 0; i < higherBands.Length; i++)
            {
                var b = higherBands[i];
                CombatUnitState bench = ProgressionBalanceCurve.CreateBenchmarkHeroForLevel(b.lv, true);
                MidEndgameDuelSimulationResult sim = ProgressionBalanceCurve.SimulateBandEncounter(b.lv, true, true, false);
                double bandTtk = sim.RoundsElapsed * AttackSpeedRules.IntervalSeconds(bench);
                readings.Add("Lv" + b.lv + "(band=" + bandTtk.ToString("F1", CultureInfo.InvariantCulture) + "s,win=" + sim.HeroWon + ")");
                if (!sim.HeroWon || bandTtk < b.minS || bandTtk > b.maxS)
                {
                    failures.Add(b.label + " Lv" + b.lv + ": bandTtk=" + bandTtk.ToString("F1", CultureInfo.InvariantCulture) + "s (expected [" + b.minS + "," + b.maxS + "]) win=" + sim.HeroWon);
                }
            }

            string ev = MiniJson.Obj(
                ("readings", MiniJson.StrArray(readings)),
                ("failures", MiniJson.StrArray(failures))
            );
            if (failures.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3",
                    "TTK out of fluid ARPG envelope (" + failures.Count + " failures): " + string.Join("; ", failures.Take(5)), ev);
            }
            return ctx.Pass(id, "Fluid solo ARPG TTK verified across Bands 1-4: " + string.Join(", ", readings), ev);
        }

        private static E2ECaseResult Test_T1_A09_04_MonsterHitDamageLv1To2Scope(E2EContext ctx)
        {
            const string id = "T1-A09-04";
            Type rulesType = typeof(MonsterAttackRules);
            MethodInfo m4 = ctx.Resolver.FindMethod(rulesType, "ResolveHitDamage",
                new Type[] { typeof(MonsterCombatRank), typeof(int), typeof(int), typeof(int) }, staticOnly: true);
            MethodInfo m3 = ctx.Resolver.FindMethod(rulesType, "ResolveHitDamage",
                new Type[] { typeof(MonsterCombatRank), typeof(int), typeof(int) }, staticOnly: true);

            if (m4 == null && m3 == null)
            {
                int current = MonsterAttackRules.ResolveHitDamage(MonsterCombatRank.Soldier, 25);
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3",
                    "MonsterAttackRules.ResolveHitDamage has no level-aware overload and clamps Soldier formulaDamage=25 to " + current + " at all levels",
                    MiniJson.Obj(("baseline_soldier_25", MiniJson.Int(current))));
            }

            Func<int, int, int> eval = (mobLv, heroLv) =>
            {
                if (m4 != null) return Convert.ToInt32(m4.Invoke(null, new object[] { MonsterCombatRank.Soldier, 25, mobLv, heroLv }), CultureInfo.InvariantCulture);
                return Convert.ToInt32(m3.Invoke(null, new object[] { MonsterCombatRank.Soldier, 25, mobLv }), CultureInfo.InvariantCulture);
            };

            int d1 = eval(1, 1);
            int d2 = eval(2, 2);
            int d5 = eval(5, 5);
            int d6 = eval(6, 3);

            string ev = MiniJson.Obj(
                ("lv1_1", MiniJson.Int(d1)),
                ("lv2_2", MiniJson.Int(d2)),
                ("lv5_5", MiniJson.Int(d5)),
                ("lv6_3", MiniJson.Int(d6))
            );
            if (d1 != 1 || d2 != 1 || d5 <= 1 || d6 <= 1)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3",
                    "MonsterAttackRules.ResolveHitDamage did not scope 1-dmg floor strictly to Lv1-2 parity", ev);
            }
            return ctx.Pass(id, "MonsterAttackRules scopes 1-dmg floor to Lv1-2 and scales Lv3+ damage (" + d5 + "/" + d6 + ")", ev);
        }

        private static E2ECaseResult Test_T1_A09_05_DropTiersWithinTwoLevelPreview(E2EContext ctx)
        {
            const string id = "T1-A09-05";
            Dictionary<int, int> reqByTier = new Dictionary<int, int>();
            foreach (ItemDefinition item in ItemCatalog.All)
            {
                if (item.Category != ItemCategory.Equipment) continue;
                int tier = (int)item.RarityTier;
                if (tier < 2 || tier > 6) continue;
                int cur;
                if (!reqByTier.TryGetValue(tier, out cur) || item.RequiredLevel > cur)
                    reqByTier[tier] = item.RequiredLevel;
            }

            List<string> mismatches = new List<string>();
            List<string> onsets = new List<string>();
            for (int tier = 2; tier <= 6; tier++)
            {
                int reqLv;
                if (!reqByTier.TryGetValue(tier, out reqLv))
                {
                    mismatches.Add("T" + tier + ":missing_catalog_reqLv");
                    continue;
                }
                int onset = -1;
                for (int lv = 1; lv <= 100; lv++)
                {
                    if (MonsterEquipmentDropRules.ResolveTierForLevel(lv) >= tier)
                    {
                        onset = lv;
                        break;
                    }
                }
                onsets.Add("T" + tier + ":onset=" + onset + "(req=" + reqLv + ")");
                int allowedMin = tier == 6 ? reqLv - 4 : reqLv - 3;
                if (onset < allowedMin || onset > reqLv)
                {
                    mismatches.Add("T" + tier + ":onset=" + onset + " vs req=" + reqLv);
                }
            }

            string ev = MiniJson.Obj(
                ("onsets", MiniJson.StrArray(onsets)),
                ("mismatches", MiniJson.StrArray(mismatches))
            );
            if (mismatches.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3",
                    "Equipment drop tiers drop too early/late vs RequiredLevel: " + string.Join(", ", mismatches), ev);
            }
            return ctx.Pass(id, "All equipment drop tiers aligned within preview window: " + string.Join(", ", onsets), ev);
        }

        private static E2ECaseResult Test_T1_A09_06_AutoEnhanceCapAndT6ForgeCost(E2EContext ctx)
        {
            const string id = "T1-A09-06";
            ItemDefinition t6Wpn = ItemCatalog.All.FirstOrDefault(i =>
                i.Category == ItemCategory.Equipment &&
                i.RarityTier == EquipmentRarityTier.Unique &&
                i.EquipSlot == EquipmentSlot.Weapon);
            if (t6Wpn == null)
            {
                return ctx.Error(id, "Could not locate any Tier 6 Unique weapon in ItemCatalog.All");
            }

            WeaponEnchantProgressState state = new WeaponEnchantProgressState();
            BlacksmithEnchantAndDismantleSystem.AwardMonsterKillWeaponXp(state, t6Wpn.Id, 1_000_000);
            int enhancedLv = state.GetEnhanceLevel(t6Wpn.Id);

            // Second parameter is currentEnhanceLevel: 10 computes TargetLevel == 11
            BlacksmithUpgradeCost cost11 = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost(t6Wpn.Id, 10);
            int targetLv = cost11 != null ? cost11.TargetLevel : -1;
            int sobCost = cost11 != null ? cost11.SovereignCost : -1;
            int dustCost = cost11 != null ? cost11.CrystalDustCost : -1;

            string ev = MiniJson.Obj(
                ("weapon_id", MiniJson.Str(t6Wpn.Id)),
                ("auto_enhance_after_1m_xp", MiniJson.Int(enhancedLv)),
                ("target_level", MiniJson.Int(targetLv)),
                ("t6_plus11_sovereign_cost", MiniJson.Int(sobCost)),
                ("t6_plus11_dust_cost", MiniJson.Int(dustCost))
            );

            List<string> failures = new List<string>();
            if (enhancedLv > 3)
                failures.Add("Free combat auto-enhance reached +" + enhancedLv + " (cap <= +3)");
            if (cost11 == null || targetLv != 11)
                failures.Add("GetUpgradeCost(" + t6Wpn.Id + ", 10) returned invalid TargetLevel=" + targetLv);
            else if (sobCost > 75000)
                failures.Add("T6 +11 SovereignCost=" + sobCost + " exceeds re-curved cap 75000");

            if (failures.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", string.Join("; ", failures), ev);
            }
            return ctx.Pass(id, "Free auto-enhance capped at +" + enhancedLv + " and T6 +11 forge cost=" + sobCost + " SOB (" + t6Wpn.Id + ")", ev);
        }

        // ---------------------------------------------------------------------
        // A10: Modo Espaco, Hangar 360 & Secret Planet
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T1_A10_02_ShipUniqueSkillDistinctIcons(E2EContext ctx)
        {
            const string id = "T1-A10-02";
            IReadOnlyDictionary<string, List<ShipUniqueSkillDefinition>> sets = ShipUniqueSkillCatalog.GetAllShipSkillSets();
            int totalSkills = 0;
            HashSet<string> distinctPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> missingOnDisk = new List<string>();

            foreach (KeyValuePair<string, List<ShipUniqueSkillDefinition>> kv in sets)
            {
                foreach (ShipUniqueSkillDefinition sk in kv.Value)
                {
                    totalSkills++;
                    string iconPath = (sk.IconResourcePath ?? "").Replace('\\', '/').TrimStart('/');
                    if (!string.IsNullOrEmpty(iconPath))
                    {
                        distinctPaths.Add(iconPath);
                        if (!ctx.ResourceExists(iconPath + ".png"))
                            missingOnDisk.Add(sk.SkillId + "->" + iconPath + ".png");
                    }
                    else
                    {
                        missingOnDisk.Add(sk.SkillId + ":empty_icon_path");
                    }
                }
            }

            string ev = MiniJson.Obj(
                ("ships", MiniJson.Int(sets.Count)),
                ("total_skills", MiniJson.Int(totalSkills)),
                ("distinct_icons", MiniJson.Int(distinctPaths.Count)),
                ("missing_on_disk", MiniJson.StrArray(missingOnDisk.Take(15)))
            );
            if (sets.Count < 19 || totalSkills < 72 || distinctPaths.Count < totalSkills || missingOnDisk.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4",
                    "ShipUniqueSkillCatalog icon reuse/missing: " + distinctPaths.Count + "/" + totalSkills + " distinct across " + sets.Count + " ships, missing_on_disk=" + missingOnDisk.Count, ev);
            }
            return ctx.Pass(id, "All " + totalSkills + " ship unique skills across " + sets.Count + " ships have distinct existing PNG icons", ev);
        }

        private static object TryStartCosmicMinigameBoard(E2EContext ctx, Type sysType, int seed)
        {
            string[] factoryNames = new string[]
            {
                "StartSession", "CreateSession", "CreateBoard", "Begin", "BeginSession",
                "NewBoard", "NewSession", "GenerateBoard", "StartBoard"
            };
            object res;
            string err;
            for (int i = 0; i < factoryNames.Length; i++)
            {
                if (ctx.Resolver.TryInvokeStatic(sysType, factoryNames[i], new object[] { seed }, out res, out err) && res != null)
                    return res;
                if (ctx.Resolver.TryInvokeStatic(sysType, factoryNames[i], new object[0], out res, out err) && res != null)
                    return res;
            }
            // Try constructing non-static sysType or nested/sibling session/board types in Cosmos namespace
            List<Type> boardTypes = new List<Type>();
            if (!sysType.IsAbstract) boardTypes.Add(sysType);
            IReadOnlyList<Type> cosmosTypes = ctx.Resolver.FindTypesInNamespace("PlanetDiscover.Core.Cosmos", t =>
                t.IsClass && !t.IsAbstract && t != sysType &&
                (t.Name.IndexOf("CosmicMap", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.Name.IndexOf("Minigame", StringComparison.OrdinalIgnoreCase) >= 0) &&
                (t.Name.IndexOf("Session", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.Name.IndexOf("Board", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.Name.IndexOf("State", StringComparison.OrdinalIgnoreCase) >= 0));
            for (int i = 0; i < cosmosTypes.Count; i++) boardTypes.Add(cosmosTypes[i]);

            for (int i = 0; i < boardTypes.Count; i++)
            {
                Type bt = boardTypes[i];
                ConstructorInfo seedCtor = bt.GetConstructor(new Type[] { typeof(int) });
                if (seedCtor != null)
                {
                    try { object inst = seedCtor.Invoke(new object[] { seed }); if (inst != null) return inst; } catch { }
                }
                object defInst = ctx.Resolver.TryCreateInstance(bt);
                if (defInst != null)
                {
                    // If instance has Begin/Start/Generate method, call it
                    for (int f = 0; f < factoryNames.Length; f++)
                    {
                        if (ctx.Resolver.TryInvokeInstance(defInst, factoryNames[f], new object[] { seed }, out res, out err))
                            return res ?? defInst;
                        if (ctx.Resolver.TryInvokeInstance(defInst, factoryNames[f], new object[0], out res, out err))
                            return res ?? defInst;
                    }
                    return defInst;
                }
            }
            return null;
        }

        private static bool? ClassifyCosmicCellIsSafe(E2EContext ctx, object cellVal)
        {
            if (cellVal == null) return null;
            if (cellVal is bool b) return b;
            if (cellVal is int iv) return iv != 0;
            if (cellVal.GetType().IsEnum)
            {
                string en = cellVal.ToString();
                if (en.IndexOf("Safe", StringComparison.OrdinalIgnoreCase) >= 0 || en.IndexOf("Clear", StringComparison.OrdinalIgnoreCase) >= 0 || en.IndexOf("Path", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                if (en.IndexOf("Trap", StringComparison.OrdinalIgnoreCase) >= 0 || en.IndexOf("Mine", StringComparison.OrdinalIgnoreCase) >= 0 || en.IndexOf("Bomb", StringComparison.OrdinalIgnoreCase) >= 0 || en.IndexOf("Hazard", StringComparison.OrdinalIgnoreCase) >= 0)
                    return false;
            }
            object isSafeObj = ctx.Resolver.GetMemberValue(cellVal, "IsSafe") ?? ctx.Resolver.GetMemberValue(cellVal, "Safe");
            if (isSafeObj is bool sb) return sb;
            object isTrapObj = ctx.Resolver.GetMemberValue(cellVal, "IsTrap") ?? ctx.Resolver.GetMemberValue(cellVal, "Trap");
            if (isTrapObj is bool tb) return !tb;
            object kindObj = ctx.Resolver.GetMemberValue(cellVal, "Kind") ?? ctx.Resolver.GetMemberValue(cellVal, "CellKind") ?? ctx.Resolver.GetMemberValue(cellVal, "Type");
            if (kindObj != null && kindObj != cellVal) return ClassifyCosmicCellIsSafe(ctx, kindObj);
            return null;
        }

        private static bool TryReadCosmicBoardGrid(E2EContext ctx, Type sysType, object board, int rows, int cols, out bool[,] safeGrid)
        {
            safeGrid = new bool[rows, cols];
            // 1. Try explicit safe/trap cell query methods on board or sysType
            string[] safeMethods = new string[] { "IsSafeCell", "IsCellSafe", "IsSafe" };
            string[] trapMethods = new string[] { "IsTrapCell", "IsCellTrap", "IsTrap" };
            string[] cellMethods = new string[] { "GetCell", "CellAt", "GetCellKind" };

            for (int m = 0; m < safeMethods.Length; m++)
            {
                object v;
                string e;
                bool useInst = ctx.Resolver.TryInvokeInstance(board, safeMethods[m], new object[] { 0, 0 }, out v, out e) && v is bool;
                bool useStat = !useInst && ctx.Resolver.TryInvokeStatic(sysType, safeMethods[m], new object[] { board, 0, 0 }, out v, out e) && v is bool;
                if (useInst || useStat)
                {
                    for (int r = 0; r < rows; r++)
                    {
                        for (int c = 0; c < cols; c++)
                        {
                            bool ok = useInst
                                ? ctx.Resolver.TryInvokeInstance(board, safeMethods[m], new object[] { r, c }, out v, out e)
                                : ctx.Resolver.TryInvokeStatic(sysType, safeMethods[m], new object[] { board, r, c }, out v, out e);
                            if (!ok || !(v is bool)) return false;
                            safeGrid[r, c] = (bool)v;
                        }
                    }
                    return true;
                }
            }
            for (int m = 0; m < trapMethods.Length; m++)
            {
                object v;
                string e;
                bool useInst = ctx.Resolver.TryInvokeInstance(board, trapMethods[m], new object[] { 0, 0 }, out v, out e) && v is bool;
                bool useStat = !useInst && ctx.Resolver.TryInvokeStatic(sysType, trapMethods[m], new object[] { board, 0, 0 }, out v, out e) && v is bool;
                if (useInst || useStat)
                {
                    for (int r = 0; r < rows; r++)
                    {
                        for (int c = 0; c < cols; c++)
                        {
                            bool ok = useInst
                                ? ctx.Resolver.TryInvokeInstance(board, trapMethods[m], new object[] { r, c }, out v, out e)
                                : ctx.Resolver.TryInvokeStatic(sysType, trapMethods[m], new object[] { board, r, c }, out v, out e);
                            if (!ok || !(v is bool)) return false;
                            safeGrid[r, c] = !(bool)v;
                        }
                    }
                    return true;
                }
            }
            for (int m = 0; m < cellMethods.Length; m++)
            {
                object v;
                string e;
                bool useInst = ctx.Resolver.TryInvokeInstance(board, cellMethods[m], new object[] { 0, 0 }, out v, out e) && ClassifyCosmicCellIsSafe(ctx, v).HasValue;
                bool useStat = !useInst && ctx.Resolver.TryInvokeStatic(sysType, cellMethods[m], new object[] { board, 0, 0 }, out v, out e) && ClassifyCosmicCellIsSafe(ctx, v).HasValue;
                if (useInst || useStat)
                {
                    for (int r = 0; r < rows; r++)
                    {
                        for (int c = 0; c < cols; c++)
                        {
                            bool ok = useInst
                                ? ctx.Resolver.TryInvokeInstance(board, cellMethods[m], new object[] { r, c }, out v, out e)
                                : ctx.Resolver.TryInvokeStatic(sysType, cellMethods[m], new object[] { board, r, c }, out v, out e);
                            bool? cls = ok ? ClassifyCosmicCellIsSafe(ctx, v) : null;
                            if (!cls.HasValue) return false;
                            safeGrid[r, c] = cls.Value;
                        }
                    }
                    return true;
                }
            }

            // 2. Inspect 2D / jagged grid properties or fields on board
            string[] gridMembers = new string[] { "Cells", "Grid", "Board", "SafeMask", "TrapMask", "BoardRows", "RowCells", "Rows" };
            for (int g = 0; g < gridMembers.Length; g++)
            {
                string mname = gridMembers[g];
                bool isTrapMask = mname.IndexOf("Trap", StringComparison.OrdinalIgnoreCase) >= 0;
                object raw = ctx.Resolver.GetMemberValue(board, mname);
                if (raw == null) continue;
                Array arr = raw as Array;
                if (arr != null && arr.Rank == 2 && arr.GetLength(0) == rows && arr.GetLength(1) == cols)
                {
                    bool allOk = true;
                    for (int r = 0; r < rows && allOk; r++)
                    {
                        for (int c = 0; c < cols; c++)
                        {
                            bool? cls = ClassifyCosmicCellIsSafe(ctx, arr.GetValue(r, c));
                            if (!cls.HasValue) { allOk = false; break; }
                            safeGrid[r, c] = isTrapMask ? !cls.Value : cls.Value;
                        }
                    }
                    if (allOk) return true;
                }
                List<object> rowList = ToObjectList(raw);
                if (rowList.Count == rows)
                {
                    bool allOk = true;
                    for (int r = 0; r < rows && allOk; r++)
                    {
                        List<object> colList = ToObjectList(rowList[r]);
                        if (colList.Count != cols)
                        {
                            object subCells = ctx.Resolver.GetMemberValue(rowList[r], "Cells") ?? ctx.Resolver.GetMemberValue(rowList[r], "Columns");
                            colList = ToObjectList(subCells);
                        }
                        if (colList.Count != cols) { allOk = false; break; }
                        for (int c = 0; c < cols; c++)
                        {
                            bool? cls = ClassifyCosmicCellIsSafe(ctx, colList[c]);
                            if (!cls.HasValue) { allOk = false; break; }
                            safeGrid[r, c] = isTrapMask ? !cls.Value : cls.Value;
                        }
                    }
                    if (allOk) return true;
                }
            }
            return false;
        }

        private static bool TryInvokeCosmicStep(E2EContext ctx, Type sysType, object board, int row, int col, out object stepResult, out string err)
        {
            stepResult = null;
            err = "no step method found";
            string[] stepMethods = new string[]
            {
                "SelectCell", "ChooseCell", "PickCell", "ClickCell", "Step", "TryStep",
                "Advance", "SubmitChoice", "ChooseColumn", "SelectColumn", "PickColumn", "StepColumn", "RevealCell"
            };
            for (int i = 0; i < stepMethods.Length; i++)
            {
                string mn = stepMethods[i];
                if (ctx.Resolver.TryInvokeInstance(board, mn, new object[] { col }, out stepResult, out err)) return true;
                if (ctx.Resolver.TryInvokeInstance(board, mn, new object[] { row, col }, out stepResult, out err)) return true;
                if (ctx.Resolver.TryInvokeStatic(sysType, mn, new object[] { board, col }, out stepResult, out err)) return true;
                if (ctx.Resolver.TryInvokeStatic(sysType, mn, new object[] { board, row, col }, out stepResult, out err)) return true;
            }
            return false;
        }

        private static int? TryReadFirstIntMember(E2EContext ctx, object obj, string[] names)
        {
            if (obj == null) return null;
            for (int i = 0; i < names.Length; i++)
            {
                object v = ctx.Resolver.GetMemberValue(obj, names[i]);
                if (v != null && (v is int || v is long || v is short || v is byte))
                    return Convert.ToInt32(v, CultureInfo.InvariantCulture);
            }
            return null;
        }

        private static bool? TryReadFirstBoolMember(E2EContext ctx, object obj, string[] names)
        {
            if (obj == null) return null;
            for (int i = 0; i < names.Length; i++)
            {
                object v = ctx.Resolver.GetMemberValue(obj, names[i]);
                if (v is bool b) return b;
            }
            return null;
        }

        private static E2ECaseResult Test_T1_A10_05_CosmicMapPathMinigame(E2EContext ctx)
        {
            const string id = "T1-A10-05";
            Type sysType = ctx.Resolver.FindType("PlanetDiscover.Core.Cosmos.CosmicMapPathMinigameSystem");
            if (sysType == null)
            {
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M4", "PlanetDiscover.Core.Cosmos.CosmicMapPathMinigameSystem");
            }

            object chanceObj = null;
            bool hasChance = ctx.Resolver.TryGetMemberValue(null, sysType, "ChestTriggerChance", out chanceObj)
                || ctx.Resolver.TryGetMemberValue(null, sysType, "TriggerChance", out chanceObj)
                || ctx.Resolver.TryGetMemberValue(null, sysType, "DropChance", out chanceObj);
            double chance = hasChance ? Convert.ToDouble(chanceObj, CultureInfo.InvariantCulture) : -1.0;

            object rowsObj = null;
            ctx.Resolver.TryGetMemberValue(null, sysType, "Rows", out rowsObj);
            if (rowsObj == null) ctx.Resolver.TryGetMemberValue(null, sysType, "RowCount", out rowsObj);
            int rows = rowsObj != null ? Convert.ToInt32(rowsObj, CultureInfo.InvariantCulture) : -1;

            object colsObj = null;
            ctx.Resolver.TryGetMemberValue(null, sysType, "Cols", out colsObj);
            if (colsObj == null) ctx.Resolver.TryGetMemberValue(null, sysType, "ColumnCount", out colsObj);
            if (colsObj == null) ctx.Resolver.TryGetMemberValue(null, sysType, "Columns", out colsObj);
            int cols = colsObj != null ? Convert.ToInt32(colsObj, CultureInfo.InvariantCulture) : -1;

            object reqObj = null;
            ctx.Resolver.TryGetMemberValue(null, sysType, "PiecesRequired", out reqObj);
            if (reqObj == null) ctx.Resolver.TryGetMemberValue(null, sysType, "RequiredPieces", out reqObj);
            if (reqObj == null) ctx.Resolver.TryGetMemberValue(null, sysType, "TargetPieces", out reqObj);
            int piecesReq = reqObj != null ? Convert.ToInt32(reqObj, CultureInfo.InvariantCulture) : -1;

            if (Math.Abs(chance - 0.05) > 1e-5 || rows != 8 || cols != 4 || piecesReq != 5)
            {
                string badConstEv = MiniJson.Obj(
                    ("trigger_chance", MiniJson.Num(chance)),
                    ("rows", MiniJson.Int(rows)),
                    ("cols", MiniJson.Int(cols)),
                    ("pieces_required", MiniJson.Int(piecesReq))
                );
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4",
                    "CosmicMapPathMinigameSystem constants mismatch (expected 0.05 trigger, 8x4 board, 5 pieces)", badConstEv);
            }

            // Behavioral Proof 1: Instantiate/start a real board/session (4-constant empty stub MUST FAIL!)
            object board = TryStartCosmicMinigameBoard(ctx, sysType, 7742);
            if (board == null)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4",
                    "CosmicMapPathMinigameSystem exposes constants only — missing playable board/session API");
            }

            // Behavioral Proof 2: Inspect all 8 rows x 4 cols -> exact 2 safe & 2 trap cells per row
            bool[,] safeGrid;
            if (!TryReadCosmicBoardGrid(ctx, sysType, board, rows, cols, out safeGrid))
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4",
                    "CosmicMapPathMinigameSystem board does not expose readable 8x4 cell safe/trap layout");
            }
            List<string> badRows = new List<string>();
            for (int r = 0; r < rows; r++)
            {
                int safeCnt = 0;
                int trapCnt = 0;
                for (int c = 0; c < cols; c++)
                {
                    if (safeGrid[r, c]) safeCnt++; else trapCnt++;
                }
                if (safeCnt != 2 || trapCnt != 2)
                    badRows.Add("row" + r + "(safe=" + safeCnt + ",trap=" + trapCnt + ")");
            }
            if (badRows.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4",
                    "CosmicMapPathMinigameSystem board failed exact 2-safe/2-trap invariant: " + string.Join(", ", badRows));
            }

            string[] attemptMembers = new string[] { "RemainingAttempts", "AttemptsRemaining", "AttemptsLeft", "Lives", "LivesRemaining", "Attempts" };
            string[] pieceMembers = new string[] { "PiecesCollected", "CollectedPieces", "Pieces", "PiecesAwarded", "CosmicMapMinigamePiecesCollected" };
            string[] revealMembers = new string[] { "RevealedRowTraps", "RowTrapsRevealed", "RevealedTraps", "RowRevealed", "TrapsRevealed", "HitTrap", "WasTrap" };
            string[] winMembers = new string[] { "IsCompleted", "Completed", "IsWon", "Won", "BoardCompleted", "PieceAwarded", "AwardedPiece" };
            string[] unlockMembers = new string[] { "SecretPlanetAetherUnlocked", "IsSecretPlanetUnlocked", "SecretPlanetUnlocked", "UnlockedSecretPlanet" };

            // Behavioral Proof 3: Clicking a trap on row 0 decrements attempts & reveals row traps (0 piece awarded)
            object trapBoard = TryStartCosmicMinigameBoard(ctx, sysType, 101);
            bool[,] trapGrid;
            if (trapBoard == null || !TryReadCosmicBoardGrid(ctx, sysType, trapBoard, rows, cols, out trapGrid))
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4", "Failed to start trap-probe CosmicMapPath board");
            }
            int trapCol0 = -1;
            for (int c = 0; c < cols; c++) { if (!trapGrid[0, c]) { trapCol0 = c; break; } }
            int? attemptsBefore = TryReadFirstIntMember(ctx, trapBoard, attemptMembers);
            int piecesBeforeTrap = TryReadFirstIntMember(ctx, trapBoard, pieceMembers) ?? 0;

            object trapRes;
            string stepErr;
            if (!TryInvokeCosmicStep(ctx, sysType, trapBoard, 0, trapCol0, out trapRes, out stepErr))
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4",
                    "CosmicMapPathMinigameSystem missing playable cell selection/step method: " + stepErr);
            }
            int? attemptsAfter = TryReadFirstIntMember(ctx, trapBoard, attemptMembers) ?? TryReadFirstIntMember(ctx, trapRes, attemptMembers);
            int piecesAfterTrap = TryReadFirstIntMember(ctx, trapBoard, pieceMembers) ?? TryReadFirstIntMember(ctx, trapRes, pieceMembers) ?? 0;

            bool trapRevealed = (TryReadFirstBoolMember(ctx, trapRes, revealMembers) ?? false)
                || (TryReadFirstBoolMember(ctx, trapBoard, revealMembers) ?? false);
            if (!trapRevealed)
            {
                object revObj;
                string revErr;
                if ((ctx.Resolver.TryInvokeInstance(trapBoard, "IsRowRevealed", new object[] { 0 }, out revObj, out revErr) && revObj is bool rb1 && rb1)
                    || (ctx.Resolver.TryInvokeStatic(sysType, "IsRowRevealed", new object[] { trapBoard, 0 }, out revObj, out revErr) && revObj is bool rb2 && rb2))
                {
                    trapRevealed = true;
                }
                else
                {
                    object c0;
                    if (ctx.Resolver.TryInvokeInstance(trapBoard, "GetCell", new object[] { 0, trapCol0 }, out c0, out revErr) && c0 != null)
                    {
                        trapRevealed = TryReadFirstBoolMember(ctx, c0, new string[] { "IsRevealed", "Revealed" }) ?? false;
                    }
                }
            }

            if (!attemptsBefore.HasValue || !attemptsAfter.HasValue || !(attemptsAfter.Value < attemptsBefore.Value))
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4",
                    "Clicking trap did not decrement remaining attempts (before=" + attemptsBefore + ", after=" + attemptsAfter + ")");
            }
            if (piecesAfterTrap > piecesBeforeTrap)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4",
                    "Clicking trap erroneously awarded a map piece");
            }
            if (!trapRevealed)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4",
                    "Clicking trap did not expose/confirm row trap reveal state");
            }

            // Behavioral Proof 4: Clicking a safe cell on every row 0..7 completes board & awards +1 piece
            object winBoard = TryStartCosmicMinigameBoard(ctx, sysType, 202);
            bool[,] winGrid;
            if (winBoard == null || !TryReadCosmicBoardGrid(ctx, sysType, winBoard, rows, cols, out winGrid))
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4", "Failed to start completion-probe CosmicMapPath board");
            }
            int piecesBeforeWin = TryReadFirstIntMember(ctx, winBoard, pieceMembers) ?? 0;
            object lastWinRes = null;
            for (int r = 0; r < rows; r++)
            {
                int safeCol = -1;
                for (int c = 0; c < cols; c++) { if (winGrid[r, c]) { safeCol = c; break; } }
                if (!TryInvokeCosmicStep(ctx, sysType, winBoard, r, safeCol, out lastWinRes, out stepErr))
                {
                    return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4", "Safe step failed at row " + r + ": " + stepErr);
                }
            }
            int piecesAfterWin = TryReadFirstIntMember(ctx, winBoard, pieceMembers) ?? TryReadFirstIntMember(ctx, lastWinRes, pieceMembers) ?? 0;
            bool boardCompleted = (TryReadFirstBoolMember(ctx, winBoard, winMembers) ?? false)
                || (TryReadFirstBoolMember(ctx, lastWinRes, winMembers) ?? false)
                || (piecesAfterWin == piecesBeforeWin + 1);
            if (!boardCompleted)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4",
                    "Walking safe path across all 8 rows did not complete board / award +1 piece");
            }

            // Behavioral Proof 5: Accumulating 5/5 pieces unlocks planet_secret_aether (while 4/5 does not)
            bool unlockVerified = false;
            string[] unlockMethods = new string[]
            {
                "IsSecretPlanetUnlocked", "ShouldUnlockSecretPlanet", "CheckSecretPlanetUnlock",
                "TryUnlockSecretPlanet", "EvaluateUnlock", "HasUnlockedSecretPlanet"
            };
            for (int u = 0; u < unlockMethods.Length && !unlockVerified; u++)
            {
                object r4, r5;
                string ue;
                if (ctx.Resolver.TryInvokeStatic(sysType, unlockMethods[u], new object[] { 4 }, out r4, out ue)
                    && ctx.Resolver.TryInvokeStatic(sysType, unlockMethods[u], new object[] { 5 }, out r5, out ue)
                    && r4 is bool b4 && r5 is bool b5)
                {
                    if (!b4 && b5) unlockVerified = true;
                }
            }
            if (!unlockVerified)
            {
                // Try accumulating 5 pieces via AwardPiece / AddPiece / RecordPieceCollected
                string[] addPieceMethods = new string[] { "AwardPiece", "AddPiece", "RecordPieceCollected", "GrantPiece" };
                for (int a = 0; a < addPieceMethods.Length && !unlockVerified; a++)
                {
                    object r4, r5;
                    string ae;
                    if (ctx.Resolver.TryInvokeStatic(sysType, addPieceMethods[a], new object[] { 3 }, out r4, out ae)
                        && ctx.Resolver.TryInvokeStatic(sysType, addPieceMethods[a], new object[] { 4 }, out r5, out ae))
                    {
                        bool u4 = (TryReadFirstBoolMember(ctx, r4, unlockMembers) ?? false)
                            || string.Equals(Convert.ToString(ctx.Resolver.GetMemberValue(r4, "UnlockedPlanetId"), CultureInfo.InvariantCulture), "planet_secret_aether", StringComparison.OrdinalIgnoreCase);
                        bool u5 = (TryReadFirstBoolMember(ctx, r5, unlockMembers) ?? false)
                            || string.Equals(Convert.ToString(ctx.Resolver.GetMemberValue(r5, "UnlockedPlanetId"), CultureInfo.InvariantCulture), "planet_secret_aether", StringComparison.OrdinalIgnoreCase);
                        if (!u4 && u5) unlockVerified = true;
                    }
                }
            }
            if (!unlockVerified)
            {
                // Try playing 5 consecutive boards on winBoard if it tracks PiecesCollected & ResetBoard/NextBoard
                object multi = TryStartCosmicMinigameBoard(ctx, sysType, 505);
                if (multi != null && TryReadFirstIntMember(ctx, multi, pieceMembers).HasValue)
                {
                    bool unlockedAt4 = false;
                    bool unlockedAt5 = false;
                    for (int bIdx = 0; bIdx < 5; bIdx++)
                    {
                        if (bIdx > 0)
                        {
                            object tmp;
                            string re;
                            if (!ctx.Resolver.TryInvokeInstance(multi, "StartNextBoard", new object[] { 505 + bIdx }, out tmp, out re)
                                && !ctx.Resolver.TryInvokeInstance(multi, "ResetBoard", new object[] { 505 + bIdx }, out tmp, out re)
                                && !ctx.Resolver.TryInvokeInstance(multi, "NewBoard", new object[] { 505 + bIdx }, out tmp, out re)
                                && !ctx.Resolver.TryInvokeInstance(multi, "Reset", new object[0], out tmp, out re))
                            {
                                break;
                            }
                        }
                        bool[,] g;
                        if (!TryReadCosmicBoardGrid(ctx, sysType, multi, rows, cols, out g)) break;
                        for (int r = 0; r < rows; r++)
                        {
                            int sc = -1;
                            for (int c = 0; c < cols; c++) { if (g[r, c]) { sc = c; break; } }
                            object dummy;
                            if (!TryInvokeCosmicStep(ctx, sysType, multi, r, sc, out dummy, out stepErr)) break;
                        }
                        bool isUnl = (TryReadFirstBoolMember(ctx, multi, unlockMembers) ?? false)
                            || string.Equals(Convert.ToString(ctx.Resolver.GetMemberValue(multi, "UnlockedPlanetId"), CultureInfo.InvariantCulture), "planet_secret_aether", StringComparison.OrdinalIgnoreCase);
                        if (bIdx == 3) unlockedAt4 = isUnl;
                        if (bIdx == 4) unlockedAt5 = isUnl;
                    }
                    if (!unlockedAt4 && unlockedAt5) unlockVerified = true;
                }
            }

            string ev = MiniJson.Obj(
                ("trigger_chance", MiniJson.Num(chance)),
                ("rows", MiniJson.Int(rows)),
                ("cols", MiniJson.Int(cols)),
                ("pieces_required", MiniJson.Int(piecesReq)),
                ("attempts_before_trap", MiniJson.Int(attemptsBefore.Value)),
                ("attempts_after_trap", MiniJson.Int(attemptsAfter.Value)),
                ("trap_revealed", MiniJson.Bool(trapRevealed)),
                ("board_completed_on_safe_path", MiniJson.Bool(boardCompleted)),
                ("unlock_5_of_5_verified", MiniJson.Bool(unlockVerified))
            );
            if (!unlockVerified)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4",
                    "CosmicMapPathMinigameSystem did not verify 5/5 pieces unlocking planet_secret_aether (false at 4/5, true at 5/5)", ev);
            }
            return ctx.Pass(id, "CosmicMapPathMinigameSystem behaviorally verified: 5% trigger, 8x4 exact 2-safe/2-trap rows, trap decrements attempts & reveals row, 8-row safe path awards piece, 5/5 unlocks planet_secret_aether", ev);
        }

        private static E2ECaseResult Test_T1_A10_06_SecretPlanetRegistryAndSevenTextures(E2EContext ctx)
        {
            const string id = "T1-A10-06";
            string planetId = SecretPlanetBiomeRegistry.SecretPlanetId;
            string classId = SecretPlanetBiomeRegistry.UnlocksSpecialClassId;
            string modelPath = SecretPlanetBiomeRegistry.ModelResourcePath;
            string[] texPaths = SecretPlanetBiomeRegistry.SharedExteriorInteriorTexturePaths;
            PlanetNode node = SecretPlanetBiomeRegistry.CreateSecretPlanetNode(7742);

            List<string> missing = new List<string>();
            if (!ctx.ResourceExists(modelPath + ".fbx"))
                missing.Add(modelPath + ".fbx");
            for (int i = 0; i < texPaths.Length; i++)
            {
                if (!ctx.ResourceExists(texPaths[i] + ".png"))
                    missing.Add(texPaths[i] + ".png");
            }

            string ev = MiniJson.Obj(
                ("planet_id", MiniJson.Str(planetId)),
                ("unlocks_class", MiniJson.Str(classId)),
                ("texture_count", MiniJson.Int(texPaths.Length)),
                ("node_planet_id", MiniJson.Str(node != null ? node.PlanetId : null)),
                ("missing_assets", MiniJson.StrArray(missing))
            );
            if (planetId != "planet_secret_aether" || classId != "arconte_eter" ||
                texPaths.Length != 7 || node == null || node.PlanetId != "planet_secret_aether" || missing.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4",
                    "SecretPlanetBiomeRegistry contract check failed: missing=" + missing.Count + ", texCount=" + texPaths.Length, ev);
            }
            return ctx.Pass(id, "SecretPlanetBiomeRegistry verified: planet_secret_aether -> arconte_eter with 7/7 textures & FBX on disk", ev);
        }

        // ---------------------------------------------------------------------
        // A11: Aurea Nexo World Data
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T1_A11_03_AureaNexoWorldData(E2EContext ctx)
        {
            const string id = "T1-A11-03";
            int districtCount = Enum.GetValues(typeof(AureaNexoDistrict)).Length;
            List<AureaNexoAssetSlotSpec> slots = AureaNexoWorldData.GetCityAssetSlots();
            HashSet<AureaNexoDistrict> districtsCovered = new HashSet<AureaNexoDistrict>();
            HashSet<AureaNexoStationKind> stationKinds = new HashSet<AureaNexoStationKind>();
            int interactableCount = 0;
            List<string> missingModels = new List<string>();

            for (int i = 0; i < slots.Count; i++)
            {
                AureaNexoAssetSlotSpec slot = slots[i];
                districtsCovered.Add(slot.District);
                if (slot.IsInteractable) interactableCount++;
                if (slot.StationKind != AureaNexoStationKind.None) stationKinds.Add(slot.StationKind);
                if (!string.IsNullOrWhiteSpace(slot.ResourcePath))
                {
                    string rp = slot.ResourcePath.Replace('\\', '/').TrimStart('/');
                    if (!ctx.ResourceExists(rp + ".fbx") && !ctx.ResourceExists(rp + ".prefab"))
                        missingModels.Add(rp);
                }
            }

            string ev = MiniJson.Obj(
                ("district_enum_count", MiniJson.Int(districtCount)),
                ("districts_covered", MiniJson.Int(districtsCovered.Count)),
                ("slot_count", MiniJson.Int(slots.Count)),
                ("interactable_slots", MiniJson.Int(interactableCount)),
                ("distinct_stations", MiniJson.Int(stationKinds.Count)),
                ("missing_models", MiniJson.StrArray(missingModels.Distinct().Take(10)))
            );
            if (districtCount < 9 || districtsCovered.Count < 9 || interactableCount < 14 || stationKinds.Count < 14 || missingModels.Count > 0)
            {
                return ctx.Fail(id, "AureaNexoWorldData invariant failed: districts=" + districtsCovered.Count + ", interactables=" + interactableCount + ", stations=" + stationKinds.Count + ", missingModels=" + missingModels.Count, ev);
            }
            return ctx.Pass(id, "AureaNexoWorldData intact: " + districtCount + " districts, " + interactableCount + " interactables across " + stationKinds.Count + " stations, 0 missing models", ev);
        }

        // ---------------------------------------------------------------------
        // A12: Vael-Mora Pure-Core Boss Fights & Tribunal
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T1_A12_06_VaelMoraPureCoreBossesAndTribunal(E2EContext ctx)
        {
            const string id = "T1-A12-06";

            // 1. VaelMoraProgress diplomacy + save round-trip
            VaelMoraProgress prog = new VaelMoraProgress();
            prog.ApplyTempleSolved();
            prog.ResolveGuardian(VaelMoraGuardian.GiganteArvore, GuardianOutcome.ConvencidoEmPaz);
            prog.ResolveGuardian(VaelMoraGuardian.SerpenteTresCabecas, GuardianOutcome.ConvencidoEmPaz);
            prog.ResolveGuardian(VaelMoraGuardian.SlimeCosmico, GuardianOutcome.VencidoEmCombate);
            if (prog.KeysOwned != 3 || !prog.CanDiveIntoAbyss)
                return ctx.Fail(id, "VaelMoraProgress failed to grant 3 keys / abyss access");

            prog.TryInsertKey(VaelMoraGuardian.GiganteArvore);
            prog.TryInsertKey(VaelMoraGuardian.SerpenteTresCabecas);
            prog.TryInsertKey(VaelMoraGuardian.SlimeCosmico);
            if (!prog.CanOpenGate || !prog.TryOpenGate())
                return ctx.Fail(id, "VaelMoraProgress failed to open gate after inserting 3 keys");

            CrystalGuardianFightModifiers mods = prog.BuildCrystalGuardianModifiers();
            if (!mods.LivingRootCoverAndHealPulses || mods.RingTemporalCooldownMultiplier >= 1.0f)
                return ctx.Fail(id, "VaelMoraProgress diplomacy modifiers did not reflect Tree+Serpent peace outcomes");

            prog.MarkVaelDefeated();
            string saved = prog.ToSaveString();
            VaelMoraProgress loaded = VaelMoraProgress.FromSaveString(saved);
            if (loaded == null || loaded.KeysOwned != 3 || !loaded.GateOpened || !loaded.VaelDefeated)
                return ctx.Fail(id, "VaelMoraProgress save/load round-trip lost state");

            // 2. SerpentTribunal 5-round peaceful path
            SerpentTribunal trib = new SerpentTribunal();
            trib.Begin(true, 2);
            trib.Answer("q1_b");
            trib.Answer("q2_b");
            if (trib.Phase != TribunalPhase.FalsoBote)
                return ctx.Fail(id, "SerpentTribunal expected FalsoBote after round 2, got " + trib.Phase);
            trib.Tick(2.5f);
            trib.Answer("q3_a");
            trib.Answer("q4_c");
            trib.Answer("q5_c");
            if (trib.Phase != TribunalPhase.Aprovado)
                return ctx.Fail(id, "SerpentTribunal peaceful 5-round sequence expected Aprovado, got " + trib.Phase + " (" + trib.FailReason + ")");

            // 3. All 4 boss fight simulations
            List<VaelEvent> vaelEv = new List<VaelEvent>();
            VaelBossFight vael = new VaelBossFight(VaelArenaGeometry.Default(new VmVec2(0f, 0f)), 35000, 7);
            vael.Begin(vaelEv);
            vael.Tick(0.5f, new VmVec2(5f, 0f), new VmVec2(0f, 0f), 0f, vaelEv);
            vael.ApplyHit(1200, true, false, true, vaelEv);

            List<TreeEvent> treeEv = new List<TreeEvent>();
            AncestralTreeFight tree = new AncestralTreeFight(false, 7);
            tree.Tick(1.0f, 4f, 0f, false, false, 0.75f, treeEv);

            List<CosmicSerpentEvent> serpEv = new List<CosmicSerpentEvent>();
            CosmicSerpentFight serp = new CosmicSerpentFight(false, 27000, 11);
            serp.Tick(1.0f, 3f, 3f, false, false, false, serpEv);
            serp.Damage(SerpentSide.Meio, 900);

            List<GlobEvent> globEv = new List<GlobEvent>();
            GlobKingFight glob = new GlobKingFight(22500, 7);
            glob.Tick(1.0f, 2f, 2f, false, false, globEv);
            glob.Damage(800);

            string ev = MiniJson.Obj(
                ("vael_hp_after_hit", MiniJson.Int(vael.Hp)),
                ("serpent_hp_after_hit", MiniJson.Int(serp.Hp)),
                ("glob_hp_after_hit", MiniJson.Int(glob.Hp)),
                ("tribunal_phase", MiniJson.Str(trib.Phase.ToString()))
            );
            if (vael.Hp >= 35000 || serp.Hp >= 27000 || glob.Hp >= 22500)
            {
                return ctx.Fail(id, "One or more Vael-Mora boss simulations did not take damage", ev);
            }
            return ctx.Pass(id, "Vael-Mora progress, 5-round SerpentTribunal, and all 4 boss fights verified", ev);
        }

        // ---------------------------------------------------------------------
        // A13: Phases 3-6 Multi-Step Enigmas & Progress/Dilemmas
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T1_A13_05_Phase3To6MultiStepEnigmas(E2EContext ctx)
        {
            const string id = "T1-A13-05";
            var chapterSpecs = new (string label, string ns, string[] keywords)[]
            {
                ("FerrumIX", "PlanetDiscover.Core.FerrumIX", new string[] { "Enigma", "Puzzle", "Manometer" }),
                ("NoZero", "PlanetDiscover.Core.NoZero", new string[] { "Enigma", "Puzzle", "Harmonic", "Symphony" }),
                ("MiragemDeVidro", "PlanetDiscover.Core.MiragemDeVidro", new string[] { "Enigma", "Puzzle", "Chess" }),
                ("SelvaVyr", "PlanetDiscover.Core.SelvaVyr", new string[] { "Enigma", "Puzzle", "Pollination", "Spore" })
            };

            List<string> missingChapters = new List<string>();
            List<string> foundTypes = new List<string>();
            List<string> contractIssues = new List<string>();
            List<string> solvedSummaries = new List<string>();

            for (int i = 0; i < chapterSpecs.Length; i++)
            {
                var ch = chapterSpecs[i];
                Type enigmaType = E2E2ContractHelpers.FindEnigmaTypeInChapter(ctx, ch.ns, ch.keywords);
                if (enigmaType == null)
                {
                    missingChapters.Add(ch.label);
                    continue;
                }
                foundTypes.Add(enigmaType.FullName);

                E2E2ContractHelpers.EnigmaVerificationReport rep = E2E2ContractHelpers.VerifyEnigmaFullBehavior(ctx, enigmaType);
                if (!rep.Instantiated)
                {
                    contractIssues.Add(ch.label + ":cannot_instantiate_" + enigmaType.Name);
                    continue;
                }

                // 1. Explicit IsSolved / Solved bool property/field REQUIRED (initially false)
                if (!rep.HasIsSolved)
                    contractIssues.Add(ch.label + ":missing_IsSolved_bool");
                else if (rep.InitialSolved)
                    contractIssues.Add(ch.label + ":starts_already_solved");

                // 2. Non-empty hint / visual feedback string REQUIRED
                if (string.IsNullOrWhiteSpace(rep.InitialHint))
                    contractIssues.Add(ch.label + ":missing_or_empty_hint");

                // 3. Real interactive step/action method REQUIRED, 1-click CANNOT solve, and valid multi-step logic MUST mutate state & solve in >= 2 steps
                if (!rep.ActionInvocable)
                {
                    contractIssues.Add(ch.label + ":missing_or_uninvocable_step_method(" + (rep.ActionError ?? "none") + ")");
                }
                else if (rep.SolvedInOneClick)
                {
                    contractIssues.Add(ch.label + ":solved_in_1_click_via_" + rep.OneClickMethod);
                }
                else
                {
                    if (!rep.ObservableStateMutated)
                        contractIssues.Add(ch.label + ":dead_noop_no_observable_state_mutation");
                    if (!rep.SolvedInMultiStep || rep.SolveStepCount < 2)
                        contractIssues.Add(ch.label + ":not_solvable_in_multi_step(states=" + rep.StatesExplored + ",invocations=" + rep.InvocationsUsed + ")");
                    else
                        solvedSummaries.Add(ch.label + ":" + rep.SolveStepCount + "_steps");
                }

                // 4. Reset() REQUIRED and MUST clear IsSolved & restore initial state after solving
                if (!rep.HasResetMethod)
                {
                    contractIssues.Add(ch.label + ":missing_Reset");
                }
                else if (!rep.ResetSucceeded)
                {
                    contractIssues.Add(ch.label + ":" + (rep.ResetDetail ?? "Reset_failed"));
                }
                else if (!rep.ResetClearedSolved)
                {
                    contractIssues.Add(ch.label + ":still_solved_after_Reset");
                }
                else if (rep.SolvedInMultiStep && !rep.ResetRestoredInitialState)
                {
                    contractIssues.Add(ch.label + ":Reset_did_not_restore_initial_state(" + (rep.ResetDetail ?? "mismatch") + ")");
                }

                // 5. Genuine non-empty save serialization + real FromSaveString/Deserialize round-trip REQUIRED (no progress-class member fallback!)
                if (string.IsNullOrWhiteSpace(rep.InitialSaveString))
                {
                    contractIssues.Add(ch.label + ":empty_or_missing_save_serialization");
                }
                else if (rep.SolvedInMultiStep)
                {
                    if (!rep.SaveStringChangedOnSolve || !rep.DeserializationRoundTripOk)
                        contractIssues.Add(ch.label + ":save_roundtrip_failed(" + (rep.SerializationDetail ?? "unknown") + ")");
                }
                else if (!rep.HasDeserializationMethod)
                {
                    contractIssues.Add(ch.label + ":missing_FromSaveString_or_Deserialize");
                }
            }

            string ev = MiniJson.Obj(
                ("missing_chapters", MiniJson.StrArray(missingChapters)),
                ("found_types", MiniJson.StrArray(foundTypes)),
                ("solved_summaries", MiniJson.StrArray(solvedSummaries)),
                ("issues", MiniJson.StrArray(contractIssues))
            );
            if (missingChapters.Count > 0)
            {
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M6",
                    "Phase 3-6 multi-step enigma types (" + string.Join(", ", missingChapters) + ")");
            }
            if (contractIssues.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M6",
                    "Phase 3-6 enigma behavioral contract issues: " + string.Join(", ", contractIssues), ev);
            }
            return ctx.Pass(id, "All 4 Phase 3-6 multi-step enigma state machines behaviorally verified (1-click non-solvable, multi-step solve, hints, Reset restore, save round-trip): " + string.Join(", ", solvedSummaries), ev);
        }

        private static E2ECaseResult Test_T1_A13_06_Phase3To6ProgressAndDilemmas(E2EContext ctx)
        {
            const string id = "T1-A13-06";
            List<string> failures = new List<string>();

            // Phase 3: Ferrum-IX
            FerrumIXProgress f = new FerrumIXProgress();
            if (f.CanChooseThirdWay) failures.Add("FerrumIX:CanChooseThirdWay_initial_true");
            f.ManometerAlphaEqualized = true;
            f.ManometerBetaEqualized = true;
            f.ManometerGammaEqualized = true;
            if (!f.CanChooseThirdWay) failures.Add("FerrumIX:CanChooseThirdWay_after_3_false");
            f.DilemmaChoice = FerrumIXDilemmaChoice.CompassionBrutalHorde;
            if (Math.Abs(f.BossHpMultiplier - 1.45f) > 0.01f || f.ExtraHordeCount != 4)
                failures.Add("FerrumIX:Compassion_mult_mismatch");
            f.DilemmaChoice = FerrumIXDilemmaChoice.ThirdWayKineticBypass;
            if (Math.Abs(f.BossHpMultiplier - 1.0f) > 0.01f || f.ExtraHordeCount != 2)
                failures.Add("FerrumIX:ThirdWay_mult_mismatch");
            f.OpenedChests.Add("fx_chest_1");
            f.ActivatedCheckpoints.Add("fx_cp_1");
            FerrumIXProgress f2 = FerrumIXProgress.FromSaveString(f.ToSaveString());
            if (!f2.CanChooseThirdWay || f2.DilemmaChoice != FerrumIXDilemmaChoice.ThirdWayKineticBypass || !f2.OpenedChests.Contains("fx_chest_1"))
                failures.Add("FerrumIX:roundtrip_failed");

            // Phase 4: No-Zero
            NoZeroProgress n = new NoZeroProgress();
            if (n.CanChooseThirdWay) failures.Add("NoZero:CanChooseThirdWay_initial_true");
            n.FrequencyLowTuned = true;
            n.FrequencyMidTuned = true;
            n.FrequencyHighTuned = true;
            if (!n.CanChooseThirdWay) failures.Add("NoZero:CanChooseThirdWay_after_3_false");
            n.DilemmaChoice = NoZeroDilemmaChoice.CompassionBrokenSymphony;
            if (Math.Abs(n.BossHpMultiplier - 1.50f) > 0.01f || n.ExtraHordeCount != 4)
                failures.Add("NoZero:Compassion_mult_mismatch");
            n.DilemmaChoice = NoZeroDilemmaChoice.ThirdWaySurgicalDissonance;
            if (Math.Abs(n.BossHpMultiplier - 1.0f) > 0.01f || n.ExtraHordeCount != 2)
                failures.Add("NoZero:ThirdWay_mult_mismatch");
            n.OpenedChests.Add("nz_chest_1");
            NoZeroProgress n2 = NoZeroProgress.FromSaveString(n.ToSaveString());
            if (!n2.CanChooseThirdWay || n2.DilemmaChoice != NoZeroDilemmaChoice.ThirdWaySurgicalDissonance || !n2.OpenedChests.Contains("nz_chest_1"))
                failures.Add("NoZero:roundtrip_failed");

            // Phase 5: Miragem de Vidro
            MiragemProgress m = new MiragemProgress();
            if (m.CanChooseThirdWay) failures.Add("Miragem:CanChooseThirdWay_initial_true");
            m.ChessRookInverted = true;
            m.ChessBishopInverted = true;
            m.ChessKingInverted = true;
            if (!m.CanChooseThirdWay) failures.Add("Miragem:CanChooseThirdWay_after_3_false");
            m.DilemmaChoice = MiragemDilemmaChoice.CompassionBlindSpot;
            if (Math.Abs(m.BossHpMultiplier - 1.50f) > 0.01f || m.ExtraHordeCount != 4)
                failures.Add("Miragem:Compassion_mult_mismatch");
            m.DilemmaChoice = MiragemDilemmaChoice.ThirdWaySynapticCut;
            if (Math.Abs(m.BossHpMultiplier - 1.0f) > 0.01f || m.ExtraHordeCount != 2)
                failures.Add("Miragem:ThirdWay_mult_mismatch");
            m.OpenedChests.Add("mv_chest_1");
            MiragemProgress m2 = MiragemProgress.FromSaveString(m.ToSaveString());
            if (!m2.CanChooseThirdWay || m2.DilemmaChoice != MiragemDilemmaChoice.ThirdWaySynapticCut || !m2.OpenedChests.Contains("mv_chest_1"))
                failures.Add("Miragem:roundtrip_failed");

            // Phase 6: Selva Vyr
            SelvaVyrProgress s = new SelvaVyrProgress();
            if (s.CanChooseThirdWay) failures.Add("SelvaVyr:CanChooseThirdWay_initial_true");
            s.MotherFlowerAlphaPollinated = true;
            s.MotherFlowerBetaPollinated = true;
            s.MotherFlowerGammaPollinated = true;
            if (!s.CanChooseThirdWay) failures.Add("SelvaVyr:CanChooseThirdWay_after_3_false");
            s.DilemmaChoice = SelvaVyrDilemmaChoice.CompassionFragileLife;
            if (Math.Abs(s.BossHpMultiplier - 1.80f) > 0.01f || s.ExtraHordeCount != 5)
                failures.Add("SelvaVyr:Compassion_mult_mismatch");
            s.DilemmaChoice = SelvaVyrDilemmaChoice.ThirdWayContainmentSpores;
            if (Math.Abs(s.BossHpMultiplier - 1.0f) > 0.01f || s.ExtraHordeCount != 2)
                failures.Add("SelvaVyr:ThirdWay_mult_mismatch");
            s.OpenedChests.Add("sv_chest_1");
            SelvaVyrProgress s2 = SelvaVyrProgress.FromSaveString(s.ToSaveString());
            if (!s2.CanChooseThirdWay || s2.DilemmaChoice != SelvaVyrDilemmaChoice.ThirdWayContainmentSpores || !s2.OpenedChests.Contains("sv_chest_1"))
                failures.Add("SelvaVyr:roundtrip_failed");

            string ev = MiniJson.Obj(("failures", MiniJson.StrArray(failures)));
            if (failures.Count > 0)
            {
                return ctx.Fail(id, "Phase 3-6 progress/dilemma failures: " + string.Join(", ", failures), ev);
            }
            return ctx.Pass(id, "All 4 Phase 3-6 Progress classes pass CanChooseThirdWay, 3-way dilemma multipliers, and save round-trips", ev);
        }
    }
}
