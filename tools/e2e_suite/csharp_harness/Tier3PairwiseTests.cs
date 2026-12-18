using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.VaelMora;

namespace PlanetDiscover.E2EHarness
{
    public sealed class Tier3PairwiseTests : IE2ETestModule
    {
        public void Register(IDictionary<string, Func<E2EContext, E2ECaseResult>> tests)
        {
            tests["T3-PW-03"] = Test_T3_PW_03_SecretPlanetRegistryAndTextures;
            tests["T3-PW-04"] = Test_T3_PW_04_WeaponCombosXArcanaClassSkills;
            tests["T3-PW-05"] = Test_T3_PW_05_CastSchoolsForAllCastTimeSkills;
            tests["T3-PW-06"] = Test_T3_PW_06_PhysicsSpellsXVfx24XUniqueIcons;
            tests["T3-PW-07"] = Test_T3_PW_07_GearedCasterDexHasteCastScaling;
            tests["T3-PW-08"] = Test_T3_PW_08_FullEconomyDropCapAndForgeLoop;
            tests["T3-PW-09"] = Test_T3_PW_09_VaelMoraVfxBossUniqueAndLevelGap;
            tests["T3-PW-11"] = Test_T3_PW_11_Phase3To6EconomyMiragemAndBossUnique;
            tests["T3-PW-12"] = Test_T3_PW_12_DreamTicketDeck3VsForceAwake;
            tests["T3-PW-17"] = Test_T3_PW_17_ShipSkills72IconsAndSpaceCurve;
        }

        // ---------------------------------------------------------------------
        // T3-PW-03: A01 + A10 (SecretPlanet Registry + 7 Shared Textures + Node)
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T3_PW_03_SecretPlanetRegistryAndTextures(E2EContext ctx)
        {
            const string id = "T3-PW-03";
            string planetId = SecretPlanetBiomeRegistry.SecretPlanetId;
            string classId = SecretPlanetBiomeRegistry.UnlocksSpecialClassId;
            string modelPath = SecretPlanetBiomeRegistry.ModelResourcePath;
            string shaderPath = SecretPlanetBiomeRegistry.SurfaceShaderResourcePath;
            string[] texPaths = SecretPlanetBiomeRegistry.SharedExteriorInteriorTexturePaths;
            PlanetNode node = SecretPlanetBiomeRegistry.CreateSecretPlanetNode(7742);

            List<string> repoAssets = new List<string>();
            List<string> missingOnDisk = new List<string>();
            if (!string.IsNullOrWhiteSpace(modelPath))
            {
                repoAssets.Add("Game/Assets/Resources/" + modelPath.Replace('\\', '/').TrimStart('/') + ".fbx");
                if (!ctx.ResourceExists(modelPath + ".fbx")) missingOnDisk.Add(modelPath + ".fbx");
            }
            for (int i = 0; i < texPaths.Length; i++)
            {
                string clean = texPaths[i].Replace('\\', '/').TrimStart('/');
                repoAssets.Add("Game/Assets/Resources/" + clean + ".png");
                if (!ctx.ResourceExists(clean + ".png")) missingOnDisk.Add(clean + ".png");
            }

            string ev = MiniJson.Obj(
                ("planet_id", MiniJson.Str(planetId)),
                ("unlocks_class", MiniJson.Str(classId)),
                ("shader_path", MiniJson.Str(shaderPath)),
                ("texture_count", MiniJson.Int(texPaths.Length)),
                ("repo_assets", MiniJson.StrArray(repoAssets)),
                ("missing_on_disk", MiniJson.StrArray(missingOnDisk))
            );
            if (planetId != "planet_secret_aether" || classId != "arconte_eter" ||
                texPaths.Length != 7 || node == null || node.PlanetId != "planet_secret_aether" || missingOnDisk.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4",
                    "SecretPlanetBiomeRegistry pairwise contract failed: texCount=" + texPaths.Length + ", missing=" + missingOnDisk.Count, ev);
            }
            return ctx.Pass(id, "SecretPlanetBiomeRegistry verified with 7 shared textures, model & arconte_eter link", ev);
        }

        // ---------------------------------------------------------------------
        // T3-PW-04: A05 + A06 (17 WeaponKinds x 22 Arcana Classes M/F)
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T3_PW_04_WeaponCombosXArcanaClassSkills(E2EContext ctx)
        {
            const string id = "T3-PW-04";
            List<string> issues = new List<string>();

            // 1. Check NextVisualComboStep exists and cycles 0->1->2->0 across all 17 non-None WeaponKinds
            MethodInfo[] visMethods = ctx.Resolver.FindMethods(typeof(AttackTimingRules), "NextVisualComboStep", includeInstance: false);
            if (visMethods.Length == 0)
            {
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M2", "AttackTimingRules.NextVisualComboStep");
            }

            WeaponKind[] allKinds = (WeaponKind[])Enum.GetValues(typeof(WeaponKind));
            int nonNoneWeapons = 0;
            for (int i = 0; i < allKinds.Length; i++)
            {
                WeaponKind wk = allKinds[i];
                if (wk == WeaponKind.None) continue;
                nonNoneWeapons++;

                WeaponBasicAttackProfile prof = WeaponBasicAttackDynamics.ResolveForWeaponKind(wk);
                string hint = prof != null ? (prof.PreferredClipHint ?? "") : "";
                if (hint.IndexOf("blessing", StringComparison.OrdinalIgnoreCase) >= 0)
                    issues.Add("weapon:" + wk + ":blessing");
                if ((wk == WeaponKind.Rifle || wk == WeaponKind.DualPistols) &&
                    string.Equals(hint.Trim(), "Shooting Arrow", StringComparison.OrdinalIgnoreCase))
                    issues.Add("weapon:" + wk + ":Shooting Arrow");

                int s1, s2, s3;
                bool used4;
                string err;
                if (!E2E2ContractHelpers.TryInvokeNextVisualComboStep(ctx, 0, 0.25f, 1.0f, 3, out s1, out used4, out err) ||
                    !E2E2ContractHelpers.TryInvokeNextVisualComboStep(ctx, s1, 0.25f, 1.0f, 3, out s2, out used4, out err) ||
                    !E2E2ContractHelpers.TryInvokeNextVisualComboStep(ctx, s2, 0.25f, 1.0f, 3, out s3, out used4, out err) ||
                    s1 != 1 || s2 != 2 || s3 != 0)
                {
                    issues.Add("weapon:" + wk + ":visual_cycle_broken");
                }
            }

            // 2. Check all 22 Arcana classes for zero intra-class skill animation repeats & M/F distinct clips on disk
            Type catalogType = typeof(ArcanaClassAnimationProfileCatalog);
            Type spellSpecType = typeof(ArcanaSpellAnimationSpec);
            MethodInfo spell3Arg = ctx.Resolver.FindMethod(catalogType, "ResolveSpellAnimation", new Type[] { typeof(string), typeof(string), typeof(bool) }, staticOnly: true)
                ?? ctx.Resolver.FindMethod(catalogType, "ResolveSpellAnimationForGender", new Type[] { typeof(string), typeof(string), typeof(bool) }, staticOnly: true);
            bool spellHasFemaleProp = spellSpecType.GetProperty("FemaleClipName") != null || spellSpecType.GetField("FemaleClipName") != null;

            int repeatClasses = 0;
            int identicalMf = 0;
            int missingFbx = 0;
            IReadOnlyList<ArcanaClassDefinition> classes = AetherChroniclesCatalog.AllClasses;
            for (int i = 0; i < classes.Count; i++)
            {
                ArcanaClassDefinition cls = classes[i];
                HashSet<string> clips = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int s = 0; s < cls.ActiveSkills.Count; s++)
                {
                    string skId = cls.ActiveSkills[s].Id;
                    ArcanaSpellAnimationSpec sp = ArcanaClassAnimationProfileCatalog.ResolveSpellAnimation(skId, cls.Id);
                    if (sp != null && !string.IsNullOrWhiteSpace(sp.ClipName))
                        clips.Add(sp.ClipName);

                    if (spell3Arg != null || spellHasFemaleProp)
                    {
                        string mc = "";
                        string fc = "";
                        if (spell3Arg != null)
                        {
                            mc = E2E2ContractHelpers.ExtractClipNameFromSpecOrString(ctx, spell3Arg.Invoke(null, new object[] { skId, cls.Id, false }));
                            fc = E2E2ContractHelpers.ExtractClipNameFromSpecOrString(ctx, spell3Arg.Invoke(null, new object[] { skId, cls.Id, true }));
                        }
                        else if (sp != null)
                        {
                            mc = sp.ClipName ?? "";
                            fc = Convert.ToString(ctx.Resolver.GetMemberValue(sp, "FemaleClipName"), CultureInfo.InvariantCulture) ?? "";
                        }
                        if (string.IsNullOrEmpty(mc) || string.IsNullOrEmpty(fc) || string.Equals(mc, fc, StringComparison.OrdinalIgnoreCase))
                            identicalMf++;
                        if (!string.IsNullOrEmpty(mc) && !ctx.ResourceExists("Animations/Hero/" + mc + ".fbx")) missingFbx++;
                        if (!string.IsNullOrEmpty(fc) && !ctx.ResourceExists("Animations/Hero/" + fc + ".fbx")) missingFbx++;
                    }
                }
                if (clips.Count < cls.ActiveSkills.Count) repeatClasses++;
            }

            if (spell3Arg == null && !spellHasFemaleProp)
                issues.Add("missing_MF_skill_animation_API");
            if (repeatClasses > 0) issues.Add(repeatClasses + "/22_classes_repeat_skill_anims");
            if (identicalMf > 0) issues.Add(identicalMf + "_identical_MF_skill_clips");
            if (missingFbx > 0) issues.Add(missingFbx + "_missing_Hero_FBX_clips");

            string ev = MiniJson.Obj(
                ("weapon_kinds_checked", MiniJson.Int(nonNoneWeapons)),
                ("repeat_classes", MiniJson.Int(repeatClasses)),
                ("identical_mf_skills", MiniJson.Int(identicalMf)),
                ("missing_fbx", MiniJson.Int(missingFbx)),
                ("issues", MiniJson.StrArray(issues.Take(12)))
            );
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M2", "Weapon combos x Arcana class skills check failed: " + string.Join("; ", issues.Take(6)), ev);
            return ctx.Pass(id, "All " + nonNoneWeapons + " WeaponKinds & 22 Arcana classes verified (3-step cycling, 0 skill anim repeats, M/F distinct)", ev);
        }

        // ---------------------------------------------------------------------
        // T3-PW-05: A06 + A07 (Cast-Time Skill Schools -> Channel/Release FBX)
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T3_PW_05_CastSchoolsForAllCastTimeSkills(E2EContext ctx)
        {
            const string id = "T3-PW-05";
            Type castRules = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.SkillCastRules");
            if (castRules == null)
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M2", "PlanetDiscover.Core.Combat.SkillCastRules");

            List<ArcanaSkillEntry> allSkills = new List<ArcanaSkillEntry>();
            foreach (ArcanaClassDefinition cls in AetherChroniclesCatalog.AllClasses) allSkills.AddRange(cls.ActiveSkills);
            allSkills.AddRange(AetherChroniclesCatalog.ProtagonistClass.ActiveSkills);
            allSkills.AddRange(AetherChroniclesCatalog.SpecialCosmicMageClass.ActiveSkills);
            foreach (LegendaryArchetypeDefinition leg in AetherChroniclesCatalog.AllLegendaries) allSkills.AddRange(leg.UniqueSkills);

            HashSet<string> canonicalSet = new HashSet<string>(E2E2ContractHelpers.CanonicalPhysicsCastSpellIds, StringComparer.OrdinalIgnoreCase);
            HashSet<string> castSchools = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> missingSchool = new List<string>();
            List<string> issues = new List<string>();
            int castSkillCount = 0;
            int lv1NonCanonTotal = 0;
            int lv1NonCanonInstant = 0;

            for (int i = 0; i < allSkills.Count; i++)
            {
                ArcanaSkillEntry sk = allSkills[i];
                object spec;
                string err;
                if (!E2E2ContractHelpers.TryResolveCastSpec(ctx, castRules, sk.Id, sk.RequiredLevel, sk.MpCost, "Area", out spec, out err) || spec == null)
                    continue;
                float sec = Convert.ToSingle(ctx.Resolver.GetMemberValue(spec, "BaseCastSeconds") ?? 0f, CultureInfo.InvariantCulture);
                if (!canonicalSet.Contains(sk.Id) && sk.RequiredLevel <= 1)
                {
                    lv1NonCanonTotal++;
                    if (sec <= 0.001f) lv1NonCanonInstant++;
                }
                if (sec > 0.001f)
                {
                    castSkillCount++;
                    string school = Convert.ToString(ctx.Resolver.GetMemberValue(spec, "CastAnimationSchool"), CultureInfo.InvariantCulture) ?? "";
                    if (string.IsNullOrWhiteSpace(school))
                        missingSchool.Add(sk.Id);
                    else
                        castSchools.Add(school.Trim());
                }
            }

            // Explicitly verify all 8 CanonicalPhysicsCastSpellIds resolve within [1.0f..2.4f] with non-empty CastAnimationSchool
            for (int i = 0; i < E2E2ContractHelpers.CanonicalPhysicsCastSpellIds.Length; i++)
            {
                string cid = E2E2ContractHelpers.CanonicalPhysicsCastSpellIds[i];
                object cSpec;
                string cErr;
                if (!E2E2ContractHelpers.TryResolveCastSpec(ctx, castRules, cid, 60, 32, "Area", out cSpec, out cErr) || cSpec == null)
                {
                    issues.Add("canonical_missing:" + cid);
                    continue;
                }
                float cSec = Convert.ToSingle(ctx.Resolver.GetMemberValue(cSpec, "BaseCastSeconds") ?? 0f, CultureInfo.InvariantCulture);
                string cSchool = Convert.ToString(ctx.Resolver.GetMemberValue(cSpec, "CastAnimationSchool"), CultureInfo.InvariantCulture) ?? "";
                if (!E2E2ContractHelpers.IsFinite(cSec) || cSec < 1.0f || cSec > 2.4f)
                    issues.Add("canonical_cast_out_of_range:" + cid + "(" + cSec.ToString("F2", CultureInfo.InvariantCulture) + "s)");
                if (string.IsNullOrWhiteSpace(cSchool))
                    issues.Add("canonical_empty_school:" + cid);
                else
                    castSchools.Add(cSchool.Trim());
            }

            if (lv1NonCanonTotal > 0 && lv1NonCanonInstant == 0)
                issues.Add("all_" + lv1NonCanonTotal + "_lv1_non_canonical_skills_forced_to_cast_time");
            if (castSkillCount < 8)
                issues.Add("cast_skills=" + castSkillCount + "(<8)");
            if (castSchools.Count < 4)
                issues.Add("cast_schools=" + castSchools.Count + "(<4)");
            if (missingSchool.Count > 0)
                issues.Add("missing_school=" + missingSchool.Count);

            string ev = MiniJson.Obj(
                ("total_skills_checked", MiniJson.Int(allSkills.Count)),
                ("cast_time_skills", MiniJson.Int(castSkillCount)),
                ("lv1_non_canon_total", MiniJson.Int(lv1NonCanonTotal)),
                ("lv1_non_canon_instant", MiniJson.Int(lv1NonCanonInstant)),
                ("schools", MiniJson.StrArray(castSchools.OrderBy(s => s))),
                ("missing_school", MiniJson.StrArray(missingSchool.Take(12))),
                ("issues", MiniJson.StrArray(issues.Take(12)))
            );
            if (issues.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M2",
                    "Cast-time animation school mapping incomplete: " + string.Join("; ", issues.Take(6)), ev);
            }
            return ctx.Pass(id, "All " + castSkillCount + " cast-time skills (incl. 8 canonical physics spells) resolve to " + castSchools.Count + " non-empty CastAnimationSchools with instant Lv.1 fillers preserved (" + lv1NonCanonInstant + "/" + lv1NonCanonTotal + ")", ev);
        }

        // ---------------------------------------------------------------------
        // T3-PW-06: A07 + A08 (8 Physics Spells x 24+ VFX x Owning-Class Icons)
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T3_PW_06_PhysicsSpellsXVfx24XUniqueIcons(E2EContext ctx)
        {
            const string id = "T3-PW-06";
            Type castRules = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.SkillCastRules");
            if (castRules == null)
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M3", "PlanetDiscover.Core.Combat.SkillCastRules");

            int archCount = Enum.GetValues(typeof(SkillVfxArchetype)).Length;
            List<string> issues = new List<string>();
            if (archCount < 24) issues.Add("SkillVfxArchetype_count=" + archCount + " (<24)");

            Dictionary<string, ArcanaClassDefinition> ownerBySkill = new Dictionary<string, ArcanaClassDefinition>(StringComparer.OrdinalIgnoreCase);
            foreach (ArcanaClassDefinition cls in AetherChroniclesCatalog.AllClasses)
            {
                foreach (ArcanaSkillEntry sk in cls.ActiveSkills)
                    ownerBySkill[sk.Id] = cls;
            }

            HashSet<SkillVfxArchetype> spellArchetypes = new HashSet<SkillVfxArchetype>();
            HashSet<string> owningClassIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> groupJsonPairs = new List<string>();
            List<string> missingIcons = new List<string>();

            for (int i = 0; i < E2E2ContractHelpers.CanonicalPhysicsCastSpellIds.Length; i++)
            {
                string sid = E2E2ContractHelpers.CanonicalPhysicsCastSpellIds[i];
                object spec;
                string err;
                if (!E2E2ContractHelpers.TryResolveCastSpec(ctx, castRules, sid, 60, 32, "Area", out spec, out err) || spec == null)
                {
                    issues.Add(sid + ":no_cast_spec");
                }
                else
                {
                    float sec = Convert.ToSingle(ctx.Resolver.GetMemberValue(spec, "BaseCastSeconds") ?? 0f, CultureInfo.InvariantCulture);
                    if (sec < 1.10f || sec > 2.00f) issues.Add(sid + ":cast=" + sec.ToString("F2", CultureInfo.InvariantCulture));
                }

                SkillVfxArchetype arch = SkillVfxArchetypeCatalog.ResolveForSkill(sid);
                SkillVfxArchetypeSpec vfxSp = SkillVfxArchetypeCatalog.GetSpec(arch);
                if (vfxSp == null || vfxSp.UsesConeOrTornadoFunnel || vfxSp.MaxHeightMeters > 3.6f || vfxSp.MaxPeakAlpha > 0.72f)
                    issues.Add(sid + ":bad_vfx_spec");
                spellArchetypes.Add(arch);

                ArcanaClassDefinition owner;
                if (ownerBySkill.TryGetValue(sid, out owner) && owner != null)
                {
                    if (owningClassIds.Add(owner.Id))
                    {
                        List<string> dupes;
                        if (!SkillVfxArchetypeCatalog.ValidateHotbarDiversity(owner.ActiveSkills.Select(s => s.Id).ToList(), out dupes) && dupes != null && dupes.Count > 0)
                            issues.Add("owner:" + owner.Id + ":vfx_collision");

                        List<string> entries = new List<string>();
                        foreach (ArcanaSkillEntry osk in owner.ActiveSkills)
                        {
                            string thumb = SkillTreeSystem.ResolveUniqueSkillThumbnailPath(osk.Id);
                            if (string.IsNullOrWhiteSpace(thumb))
                                thumb = "Textures/UI/Skills/" + ClassSkillBarAndCooldownSystem.ResolveIconKey(osk.Id);
                            string clean = thumb.Replace('\\', '/').TrimStart('/');
                            if (!ctx.ResourceExists(clean + ".png"))
                                missingIcons.Add(owner.Id + "/" + osk.Id + "->" + clean + ".png");
                            entries.Add(MiniJson.Obj(("skill", MiniJson.Str(osk.Id)), ("path", MiniJson.Str(clean))));
                        }
                        groupJsonPairs.Add(MiniJson.Str(owner.Id) + ":" + MiniJson.RawArray(entries));
                    }
                }
                else
                {
                    issues.Add(sid + ":not_owned_by_arcana_class");
                }
            }

            if (spellArchetypes.Count < 8)
                issues.Add("distinct_physics_spell_archetypes=" + spellArchetypes.Count + " (need 8)");
            if (missingIcons.Count > 0)
                issues.Add("missing_icons=" + missingIcons.Count);

            string ev = MiniJson.Obj(
                ("archetype_count", MiniJson.Int(archCount)),
                ("distinct_spell_archetypes", MiniJson.Int(spellArchetypes.Count)),
                ("missing_icons", MiniJson.StrArray(missingIcons.Take(10))),
                ("issues", MiniJson.StrArray(issues.Take(15))),
                ("icon_groups", "{" + string.Join(",", groupJsonPairs) + "}")
            );
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "Physics spells x 24+ VFX x Icons failed: " + string.Join("; ", issues.Take(6)), ev);
            return ctx.Pass(id, "All 8 physics-defying cast spells map to 8 distinct expanded VFX archetypes and unique icons across owning classes", ev);
        }

        // ---------------------------------------------------------------------
        // T3-PW-07: A07 + A09 (Geared Caster Lv 10->70 + BaseMag + DEX/Haste)
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T3_PW_07_GearedCasterDexHasteCastScaling(E2EContext ctx)
        {
            const string id = "T3-PW-07";
            Type castRules = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.SkillCastRules");
            if (castRules == null)
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M3", "PlanetDiscover.Core.Combat.SkillCastRules");

            List<string> issues = new List<string>();
            CombatUnitState caster10 = ProgressionBalanceCurve.CreateBenchmarkHeroForLevel(10, true);
            CombatUnitState caster70 = ProgressionBalanceCurve.CreateBenchmarkHeroForLevel(70, true);

            // Capture level-scaled progression curve stats BEFORE ApplyProfessionToUnit (which writes Lv.1 profession defaults)
            int curve10BaseMag = caster10.BaseMag;
            int curve70BaseMag = caster70.BaseMag;
            int curve10BaseHp = caster10.BaseMaxHp;
            int curve70BaseHp = caster70.BaseMaxHp;
            int curve10BaseMp = caster10.BaseMaxMp;
            int curve70BaseMp = caster70.BaseMaxMp;
            if (curve70BaseMag <= curve10BaseMag)
                issues.Add("BaseMag_did_not_grow_Lv10_to_Lv70(" + curve10BaseMag + "->" + curve70BaseMag + ")");

            ArcanaProfessionCatalog.ApplyProfessionToUnit(caster10, "arcanista_plasma");
            ArcanaProfessionCatalog.ApplyProfessionToUnit(caster70, "arcanista_plasma");

            // Restore level-scaled BaseMag/BaseMaxHp/BaseMaxMp so geared Lv.10 vs Lv.70 comparison reflects actual curve scaling
            caster10.BaseMag = curve10BaseMag;
            caster10.BaseMaxHp = curve10BaseHp;
            caster10.BaseMaxMp = curve10BaseMp;
            caster70.BaseMag = curve70BaseMag;
            caster70.BaseMaxHp = curve70BaseHp;
            caster70.BaseMaxMp = curve70BaseMp;

            // Equip armor with BonusMaxHp / BonusMaxMp and verify bonuses are preserved on MaxHp / MaxMp
            ItemDefinition gearArmor = ItemCatalog.All.FirstOrDefault(delegate(ItemDefinition it)
            {
                return it != null && it.Category == ItemCategory.Equipment && it.EquipSlot == EquipmentSlot.Armor && it.BonusMaxHp > 0;
            });
            int baseHp70 = caster70.MaxHp;
            if (gearArmor != null)
            {
                caster70.EquippedArmorId = gearArmor.Id;
                if (caster70.MaxHp < baseHp70 + gearArmor.BonusMaxHp)
                    issues.Add("gear_BonusMaxHp_not_preserved");
            }
            if (caster70.BaseMag <= caster10.BaseMag)
                issues.Add("geared_BaseMag_did_not_grow_Lv10_to_Lv70(" + caster10.BaseMag + "->" + caster70.BaseMag + ")");

            // Resolve arc_antimatter_collapse cast spec and test DEX + Haste acceleration
            object spec;
            string err;
            if (!E2E2ContractHelpers.TryResolveCastSpec(ctx, castRules, "arc_antimatter_collapse", 70, 36, "Area", out spec, out err) || spec == null)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "ResolveSpec(arc_antimatter_collapse) failed: " + err);
            float baseCast = Convert.ToSingle(ctx.Resolver.GetMemberValue(spec, "BaseCastSeconds") ?? 0f, CultureInfo.InvariantCulture);
            if (baseCast < 1.0f) issues.Add("antimatter_base_cast=" + baseCast);

            caster10.Dexterity = 10;
            caster10.SpeedStat = 10;
            caster70.Dexterity = 85;
            caster70.SpeedStat = 70;
            CombatUnitState caster70Haste = ProgressionBalanceCurve.CreateBenchmarkHeroForLevel(70, true);
            caster70Haste.Dexterity = 85;
            caster70Haste.SpeedStat = 70;
            caster70Haste.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Haste, RemainingSeconds = 12f });

            object r10, r70, r70H;
            if (!ctx.Resolver.TryInvokeStatic(castRules, "ComputeEffectiveCastSeconds", new object[] { caster10, baseCast }, out r10, out err) ||
                !ctx.Resolver.TryInvokeStatic(castRules, "ComputeEffectiveCastSeconds", new object[] { caster70, baseCast }, out r70, out err) ||
                !ctx.Resolver.TryInvokeStatic(castRules, "ComputeEffectiveCastSeconds", new object[] { caster70Haste, baseCast }, out r70H, out err))
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "ComputeEffectiveCastSeconds failed: " + err);
            }
            float t10 = Convert.ToSingle(r10, CultureInfo.InvariantCulture);
            float t70 = Convert.ToSingle(r70, CultureInfo.InvariantCulture);
            float t70H = Convert.ToSingle(r70H, CultureInfo.InvariantCulture);
            if (!(t70 < t10 && t70H < t70))
                issues.Add("dex_haste_did_not_accelerate(" + t10 + "->" + t70 + "->" + t70H + ")");

            // Cast-time ultimate power multiplier must strictly exceed instant filler
            float ultPower = ClassSkillBarAndCooldownSystem.ResolveCombatPowerMultiplier("arc_antimatter_collapse");
            float fillerPower = ClassSkillBarAndCooldownSystem.ResolveCombatPowerMultiplier("anu_corte_soberano");
            if (!(ultPower > fillerPower))
                issues.Add("ult_power(" + ultPower + ")_not_gt_filler(" + fillerPower + ")");

            string ev = MiniJson.Obj(
                ("cast_lv10", MiniJson.Num(t10)),
                ("cast_lv70_dex", MiniJson.Num(t70)),
                ("cast_lv70_haste", MiniJson.Num(t70H)),
                ("ult_power", MiniJson.Num(ultPower)),
                ("filler_power", MiniJson.Num(fillerPower)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "Geared caster cast-scaling pairwise failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "Geared Caster Lv.10->70 preserves gear HP & BaseMag, DEX+Haste accelerates cast (" + t10.ToString("F2", CultureInfo.InvariantCulture) + "s->" + t70H.ToString("F2", CultureInfo.InvariantCulture) + "s), ult power > filler", ev);
        }

        // ---------------------------------------------------------------------
        // T3-PW-08: A09 + A09 (Full Economy -> Drops -> +3 Cap -> Forge +4..+11)
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T3_PW_08_FullEconomyDropCapAndForgeLoop(E2EContext ctx)
        {
            const string id = "T3-PW-08";
            List<string> issues = new List<string>();
            int[] sampleLevels = new int[] { 10, 25, 45, 65, 85 };

            int prevXp = 0;
            int prevSob = 0;
            int prevDust = 0;
            for (int i = 0; i < sampleLevels.Length; i++)
            {
                int lv = sampleLevels[i];
                BalancedEnemySnapshot snap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv, false, true);
                if (snap.XpReward <= prevXp) issues.Add("Xp_not_monotonic_at_Lv" + lv);
                if (snap.SovereignsReward <= prevSob) issues.Add("SOB_not_monotonic_at_Lv" + lv);
                if (snap.CrystalDustReward < prevDust) issues.Add("Dust_decreased_at_Lv" + lv);
                prevXp = snap.XpReward;
                prevSob = snap.SovereignsReward;
                prevDust = snap.CrystalDustReward;
            }

            // Drop tier preview window across T2..T6
            Dictionary<int, int> reqByTier = new Dictionary<int, int>();
            foreach (ItemDefinition it in ItemCatalog.All)
            {
                if (it.Category != ItemCategory.Equipment) continue;
                int t = (int)it.RarityTier;
                if (t < 2 || t > 6) continue;
                int cur;
                if (!reqByTier.TryGetValue(t, out cur) || it.RequiredLevel > cur)
                    reqByTier[t] = it.RequiredLevel;
            }
            for (int t = 2; t <= 6; t++)
            {
                int reqLv;
                if (!reqByTier.TryGetValue(t, out reqLv)) continue;
                int onset = 100;
                for (int lv = 1; lv <= 100; lv++)
                {
                    if (MonsterEquipmentDropRules.ResolveTierForLevel(lv) >= t) { onset = lv; break; }
                }
                int allowedMin = t == 6 ? reqLv - 4 : reqLv - 3;
                if (onset < allowedMin || onset > reqLv)
                    issues.Add("T" + t + "_drop_onset=" + onset + "_vs_req=" + reqLv);
            }

            // Auto-enhance cap <= +3 + Blacksmith +4..+11 funded by simulated kills under re-curved T6 cost
            ItemDefinition t6Wpn = E2E2ContractHelpers.FindFirstT6Weapon();
            if (t6Wpn == null) return ctx.Error(id, "No T6 weapon in ItemCatalog.All");

            WeaponEnchantProgressState state = new WeaponEnchantProgressState();
            BlacksmithEnchantAndDismantleSystem.AwardMonsterKillWeaponXp(state, t6Wpn.Id, 2_000_000);
            int autoLv = state.GetEnhanceLevel(t6Wpn.Id);
            if (autoLv > 3) issues.Add("auto_enhance_exceeded_+3(got_+" + autoLv + ")");

            BlacksmithUpgradeCost c11 = BlacksmithEnchantAndDismantleSystem.GetUpgradeCost(t6Wpn.Id, 10);
            int t6Plus11Sob = c11 != null ? c11.SovereignCost : -1;
            if (c11 == null || t6Plus11Sob > 75000)
                issues.Add("T6_+11_SOB=" + t6Plus11Sob + "(>75000)");

            // Simulate upgrading a fresh T6 weapon from +3 to +11 using accumulated SOB/Dust from Lv.85 Elite/Boss kills
            WeaponEnchantProgressState forgeState = new WeaponEnchantProgressState();
            forgeState.GetOrCreate(t6Wpn.Id).EnhanceLevel = 3;
            BalancedEnemySnapshot boss85 = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(85, true, false);
            InventorySystem inv = new InventorySystem();
            inv.Gold = boss85.SovereignsReward * 120;
            int dust = Math.Max(5000, boss85.CrystalDustReward * 120);
            int metals = 50000;
            int minerals = 50000;
            Random rng = new Random(77);
            for (int lv = 3; lv < 11; lv++)
            {
                BlacksmithUpgradeResult ur = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(
                    forgeState, inv, ref metals, ref minerals, ref dust, t6Wpn.Id, rng, 0.0, 1.0);
                if (!ur.Ok || forgeState.GetEnhanceLevel(t6Wpn.Id) != lv + 1)
                {
                    issues.Add("forge_step_+" + (lv + 1) + "_failed(" + ur.Outcome + ")");
                    break;
                }
            }

            string ev = MiniJson.Obj(
                ("auto_enhance_lv", MiniJson.Int(autoLv)),
                ("t6_plus11_sob", MiniJson.Int(t6Plus11Sob)),
                ("forged_to_level", MiniJson.Int(forgeState.GetEnhanceLevel(t6Wpn.Id))),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "Full economy -> drop -> +3 cap -> forge loop failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "Economy curve, 2-level preview drops, +3 auto-enhance cap, and T6 +3->+11 forge loop (cost=" + t6Plus11Sob + " SOB) verified", ev);
        }

        // ---------------------------------------------------------------------
        // T3-PW-09: A08 + A12 (Vael-Mora VFX 24+ x BossUnique x LevelGap x Vael)
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T3_PW_09_VaelMoraVfxBossUniqueAndLevelGap(E2EContext ctx)
        {
            const string id = "T3-PW-09";
            List<string> issues = new List<string>();
            int archCount = Enum.GetValues(typeof(SkillVfxArchetype)).Length;
            if (archCount < 24) issues.Add("SkillVfxArchetype_count=" + archCount + "(<24)");

            ItemDefinition amp = ItemCatalog.Get(BossUniqueItemRules.AmpulhetaVaelId);
            if (amp == null || amp.BossSourceSpeciesId != "vaelmora_boss_vael" || !BossUniqueItemRules.IsBossExclusive(amp))
                issues.Add("AmpulhetaVael_metadata_mismatch");
            if (!LevelGapRewardPolicy.GrantsKillRewards(80, 20, MonsterCombatRank.UniqueBoss))
                issues.Add("Vael_boss_not_exempt_from_LevelGap");
            if (LevelGapRewardPolicy.GrantsKillRewards(30, 20, MonsterCombatRank.Soldier))
                issues.Add("Vael_gray_mob_not_blocked_by_LevelGap");

            List<VaelEvent> evs = new List<VaelEvent>();
            VaelBossFight vael = new VaelBossFight(VaelArenaGeometry.Default(new VmVec2(0f, 0f)), 35000, 7);
            vael.Begin(evs);
            vael.Tick(0.5f, new VmVec2(4f, 0f), new VmVec2(0f, 0f), 0f, evs);
            vael.ApplyHit(1500, true, false, true, evs);
            if (vael.Hp >= 35000) issues.Add("VaelBossFight_did_not_take_damage");

            string ev = MiniJson.Obj(
                ("archetype_count", MiniJson.Int(archCount)),
                ("vael_hp", MiniJson.Int(vael.Hp)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M5", "Vael-Mora Core VFX/BossUnique/LevelGap check failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "Vael-Mora 24+ VFX, boss_ampulheta_vael, LevelGap policy, and VaelBossFight Core verified", ev);
        }

        // ---------------------------------------------------------------------
        // T3-PW-11: A09 + A13 (Phase 3-6 Curve x LevelGap x Miragem x BossUnique)
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T3_PW_11_Phase3To6EconomyMiragemAndBossUnique(E2EContext ctx)
        {
            const string id = "T3-PW-11";
            List<string> issues = new List<string>();
            int[] pLevels = new int[] { 24, 36, 60, 74 };
            int prevXp = 0, prevSob = 0, prevDust = 0, prevJp = 0;
            bool hasUnifiedJp = true;
            for (int i = 0; i < pLevels.Length; i++)
            {
                int lv = pLevels[i];
                BalancedEnemySnapshot s = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv, false, true);
                if (s.XpReward <= prevXp) issues.Add("XP_non_monotonic_Lv" + lv);
                if (s.SovereignsReward <= prevSob) issues.Add("SOB_non_monotonic_Lv" + lv);
                if (s.CrystalDustReward < prevDust) issues.Add("Dust_decreased_Lv" + lv);
                prevXp = s.XpReward;
                prevSob = s.SovereignsReward;
                prevDust = s.CrystalDustReward;

                int jp;
                string mUsed;
                if (E2E2ContractHelpers.TryComputeUnifiedJp(ctx, lv, false, false, out jp, out mUsed))
                {
                    if (jp <= prevJp) issues.Add("JP_non_monotonic_Lv" + lv);
                    prevJp = jp;
                }
                else
                {
                    hasUnifiedJp = false;
                }
            }
            if (!hasUnifiedJp) issues.Add("missing_unified_JP_API");

            if (LevelGapRewardPolicy.GrantsKillRewards(60, 58, MonsterCombatRank.Soldier))
                issues.Add("LevelGap_did_not_zero_gap_2");

            int miragemMin = MiragemWorldData.GetEnemySpawns().Min(s => s.Level);
            if (miragemMin > 48) issues.Add("Miragem_entry_Lv=" + miragemMin + "(>48)");

            ItemDefinition p5Boss = ItemCatalog.Get(BossUniqueItemRules.CoroaOraculoMiragemId);
            ItemDefinition p6Boss = ItemCatalog.Get(BossUniqueItemRules.ManoplasSoberanaVyrId);
            bool p5Ok = ItemCatalog.All.Any(i => i != null && i.IsBossExclusive && i.BossSourceSpeciesId == "mirage_psychic_parasite");
            bool p6Ok = ItemCatalog.All.Any(i => i != null && i.IsBossExclusive && i.BossSourceSpeciesId == "vyr_corrupted_alchemist");
            if (!p5Ok) issues.Add("BossUnique_missing_mirage_psychic_parasite_species");
            if (!p6Ok) issues.Add("BossUnique_missing_vyr_corrupted_alchemist_species");

            string ev = MiniJson.Obj(
                ("miragem_min_lv", MiniJson.Int(miragemMin)),
                ("p5_boss_ok", MiniJson.Bool(p5Ok)),
                ("p6_boss_ok", MiniJson.Bool(p6Ok)),
                ("p5_coroa_source", MiniJson.Str(p5Boss != null ? p5Boss.BossSourceSpeciesId : null)),
                ("p6_manoplas_source", MiniJson.Str(p6Boss != null ? p6Boss.BossSourceSpeciesId : null)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M6", "Phase 3-6 economy/Miragem/BossUnique Core check failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "Phase 3-6 curve (Lv.24/36/60/74), unified JP, LevelGap, Miragem bridge (Lv." + miragemMin + "), and BossUnique IDs verified", ev);
        }

        // ---------------------------------------------------------------------
        // T3-PW-12: A10 + A11 (DreamWorldState Ticket: End vs ForceAwake)
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T3_PW_12_DreamTicketDeck3VsForceAwake(E2EContext ctx)
        {
            const string id = "T3-PW-12";
            List<string> issues = new List<string>();
            try
            {
                DreamWorldState.ResetForTests();
                DreamReturnTicket ticket = DreamWorldRules.MakeTicket(
                    "Scene_MotherShip_Base", "mothership_hub", "Socket_L3_CaptainCabin", 12.5f, 3.0f, -4.0f, 180f);
                if (!ticket.IsValid) issues.Add("MakeTicket_Deck3_invalid");

                // Normal Wake (End) preserves Ticket.IsValid for Deck 3 return
                DreamWorldState.Begin(ticket, 4);
                if (!DreamWorldState.IsDreaming || DreamWorldState.Tier != DreamTier.Lucido)
                    issues.Add("Begin_failed_for_4_crystals");
                DreamWorldState.End();
                if (DreamWorldState.IsDreaming || !DreamWorldState.Ticket.IsValid || DreamWorldState.Ticket.CampSocketName != "Socket_L3_CaptainCabin")
                    issues.Add("End_did_not_preserve_Deck3_ticket");

                // Beam-to-Ship (ForceAwake) clears Ticket.IsValid to false and invokes ForcedAwake
                bool eventFired = false;
                Action handler = delegate() { eventFired = true; };
                DreamWorldState.ForcedAwake += handler;
                try
                {
                    DreamWorldState.Begin(ticket, 7);
                    if (!DreamWorldState.IsDreaming || DreamWorldState.Tier != DreamTier.Pesadelo)
                        issues.Add("Begin_failed_for_7_crystals");
                    DreamWorldState.ForceAwake();
                    if (DreamWorldState.IsDreaming || DreamWorldState.Ticket.IsValid || !eventFired)
                        issues.Add("ForceAwake_did_not_clear_ticket_or_fire_event");
                }
                finally
                {
                    DreamWorldState.ForcedAwake -= handler;
                }
            }
            finally
            {
                DreamWorldState.ResetForTests();
            }

            string ev = MiniJson.Obj(("issues", MiniJson.StrArray(issues)));
            if (issues.Count > 0)
                return ctx.Fail(id, "DreamWorldState Deck 3 vs ForceAwake contract failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "DreamWorldState.End() preserves Deck 3 return ticket while ForceAwake() cleanly clears Ticket.IsValid", ev);
        }

        // ---------------------------------------------------------------------
        // T3-PW-17: A09 + A10 (ShipUniqueSkillCatalog 72 Icons + Space Curve)
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T3_PW_17_ShipSkills72IconsAndSpaceCurve(E2EContext ctx)
        {
            const string id = "T3-PW-17";
            IReadOnlyDictionary<string, List<ShipUniqueSkillDefinition>> sets = ShipUniqueSkillCatalog.GetAllShipSkillSets();
            int totalSkills = 0;
            HashSet<string> distinctPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> missingOnDisk = new List<string>();
            List<string> invalidSpecs = new List<string>();

            foreach (KeyValuePair<string, List<ShipUniqueSkillDefinition>> kv in sets)
            {
                foreach (ShipUniqueSkillDefinition sk in kv.Value)
                {
                    totalSkills++;
                    string iconPath = (sk.IconResourcePath ?? "").Replace('\\', '/').TrimStart('/');
                    if (string.IsNullOrEmpty(iconPath))
                    {
                        missingOnDisk.Add(sk.SkillId + ":empty");
                    }
                    else
                    {
                        distinctPaths.Add(iconPath);
                        if (!ctx.ResourceExists(iconPath + ".png"))
                            missingOnDisk.Add(sk.SkillId + "->" + iconPath + ".png");
                    }
                    if (sk.CooldownSeconds <= 0f || string.IsNullOrWhiteSpace(sk.NamePt))
                        invalidSpecs.Add(sk.SkillId);
                }
            }

            int[] spaceLevels = new int[] { 10, 25, 45, 70, 95 };
            int prevXp = 0, prevSob = 0;
            List<string> curveIssues = new List<string>();
            for (int i = 0; i < spaceLevels.Length; i++)
            {
                BalancedEnemySnapshot snap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(spaceLevels[i], false, false);
                if (snap.XpReward <= prevXp) curveIssues.Add("XP_non_monotonic_Lv" + spaceLevels[i]);
                if (snap.SovereignsReward <= prevSob) curveIssues.Add("SOB_non_monotonic_Lv" + spaceLevels[i]);
                prevXp = snap.XpReward;
                prevSob = snap.SovereignsReward;
            }

            string ev = MiniJson.Obj(
                ("ships", MiniJson.Int(sets.Count)),
                ("total_skills", MiniJson.Int(totalSkills)),
                ("distinct_icons", MiniJson.Int(distinctPaths.Count)),
                ("missing_icons", MiniJson.Int(missingOnDisk.Count)),
                ("invalid_specs", MiniJson.Int(invalidSpecs.Count)),
                ("curve_issues", MiniJson.StrArray(curveIssues))
            );
            if (sets.Count < 19 || totalSkills < 72 || distinctPaths.Count < totalSkills || missingOnDisk.Count > 0 || invalidSpecs.Count > 0 || curveIssues.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4",
                    "Ship skills / Space curve pairwise failed: icons=" + distinctPaths.Count + "/" + totalSkills + ", missing=" + missingOnDisk.Count + ", curveIssues=" + curveIssues.Count, ev);
            }
            return ctx.Pass(id, "All " + totalSkills + " ship skills across " + sets.Count + " ships carry distinct existing icons & monotonic Space XP/SOB curve", ev);
        }
    }
}
