using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Tests;
using PlanetDiscover.Tests.EditMode;
using UnityEngine;

namespace PlanetDiscover.E2EHarness
{
    public static class Program
    {
        private static readonly string[] Target21Ids =
        {
            "sucateiro", "bio_alquimista", "luminar", "terraformador", "vanguarda", "emissario",
            "sintetizador", "lancador_orbital", "psionico", "cronomante_estelar", "ronin_cristal",
            "saqueador", "cavaleiro_vazio", "oraculo_quantico", "arcanista_plasma", "atirador_fotons",
            "tecela_neon", "espectro_fase", "invocador_cosmico", "holografico", "nucleo_primordial"
        };

        private static readonly string[] All33CombatProfiles =
        {
            "hero_prince_anu", "hero_princess_anu",
            "paladina_solar", "grao_arquiteto_lamina", "engenheiro_balistico", "inquisidor_psionico",
            "hibrida_draconica", "quebradora_sistemas", "mercenario_dimensional", "gemeos_anomalia", "corsario_estelar",
            "sucateiro", "bio_alquimista", "luminar", "terraformador", "vanguarda", "emissario",
            "sintetizador", "lancador_orbital", "cibermonge", "psionico", "cronomante_estelar",
            "ronin_cristal", "saqueador", "cavaleiro_vazio", "oraculo_quantico", "arcanista_plasma",
            "atirador_fotons", "tecela_neon", "espectro_fase", "invocador_cosmico", "holografico", "nucleo_primordial"
        };

        public static int Main(string[] args)
        {
            string repoRoot = "";
            string jsonOut = "";
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--repo" && i + 1 < args.Length) repoRoot = args[++i];
                else if (args[i] == "--json-out" && i + 1 < args.Length) jsonOut = args[++i];
            }
            if (string.IsNullOrEmpty(repoRoot) || string.IsNullOrEmpty(jsonOut))
            {
                Console.Error.WriteLine("Usage: Harness.dll --repo <repo_root> --json-out <out.json>");
                return 2;
            }

            string assetsDir = Path.Combine(repoRoot, "Game", "Assets");
            Application.dataPath = assetsDir;
            Resources.AssetsRoot = assetsDir;
            HeroAnimationController.HeroAnimDir = Path.Combine(assetsDir, "Resources", "Animations", "Hero");

            var report = new Dictionary<string, object>
            {
                ["live_tests"] = RunLiveEditModeTests(),
                ["stage"] = InspectStage(),
                ["catalog"] = InspectCatalog(),
                ["profiles"] = InspectActionProfiles(assetsDir),
                ["weapons"] = InspectCombatWeapons(assetsDir),
                ["test_hygiene"] = InspectTestHygiene(assetsDir),
                ["driver_probes"] = RunLiveDriverProbes(),
                ["core_counts"] = InspectCoreCatalogs(),
            };

            var opts = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(jsonOut, JsonSerializer.Serialize(report, opts));
            return 0;
        }

        private static List<Dictionary<string, object>> RunLiveEditModeTests()
        {
            var results = new List<Dictionary<string, object>>();

            void Exec(string suite, string name, Action body, Action teardown = null)
            {
                bool ok = true;
                string err = "";
                try { body(); }
                catch (Exception ex)
                {
                    ok = false;
                    var inner = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                    err = $"{inner.GetType().Name}: {inner.Message}";
                }
                finally
                {
                    try { teardown?.Invoke(); } catch { }
                }
                results.Add(new Dictionary<string, object>
                {
                    ["suite"] = suite,
                    ["name"] = name,
                    ["passed"] = ok,
                    ["error"] = err,
                });
            }

            // 5 pure catalog tests in CharacterIdlePersonalityTests
            var cipt = new CharacterIdlePersonalityTests();
            Exec("CharacterIdlePersonalityTests", nameof(cipt.EveryCatalogCharacter_HasPersonality_WithExistingLoopClip), () => cipt.EveryCatalogCharacter_HasPersonality_WithExistingLoopClip());
            Exec("CharacterIdlePersonalityTests", nameof(cipt.NoTwoCharacters_ShareTheSameIdle), () => cipt.NoTwoCharacters_ShareTheSameIdle());
            Exec("CharacterIdlePersonalityTests", nameof(cipt.NoCharacter_HasHunchedSpineOrChinDown), () => cipt.NoCharacter_HasHunchedSpineOrChinDown());
            Exec("CharacterIdlePersonalityTests", nameof(cipt.Aliases_ResolveToSameCharacter_AndMuscleNamesExist), () => cipt.Aliases_ResolveToSameCharacter_AndMuscleNamesExist());
            Exec("CharacterIdlePersonalityTests", nameof(cipt.WeaponFamilies_AreClassifiedFromModelPath), () => cipt.WeaponFamilies_AreClassifiedFromModelPath());

            // 1 pure clip-uniqueness test in HeroAuthoredBatchTests
            var habt = new HeroAuthoredBatchTests();
            Exec("HeroAuthoredBatchTests", nameof(habt.EveryAuthoredCharacter_HasItsOwnClip), () => habt.EveryAuthoredCharacter_HasItsOwnClip());

            // 1 pure fallback test in HeroAuthoredPoseTests
            var hapt = new HeroAuthoredPoseTests();
            Exec("HeroAuthoredPoseTests", nameof(hapt.MissingAuthoredClip_FallsBackToProceduralIdle), () => hapt.MissingAuthoredClip_FallsBackToProceduralIdle());

            // 10 live unit tests in InteractableVisualGuardTests
            var ivgt = new InteractableVisualGuardTests();
            string[] ivgMethods =
            {
                nameof(ivgt.EmptySocket_HasNoVisual),
                nameof(ivgt.ChildMesh_WithValidMaterial_IsVisual),
                nameof(ivgt.NullMaterial_Fails),
                nameof(ivgt.ErrorShader_Fails),
                nameof(ivgt.MeshRendererWithoutMesh_Fails),
                nameof(ivgt.DisabledOnlyRenderer_Fails),
                nameof(ivgt.NeighbourProp_OnTopOfSocket_Counts_FarProp_DoesNot),
                nameof(ivgt.GroundTile_NeverCountsAsVisual),
                nameof(ivgt.PromptSocketRules_MatchRuntimeScan),
                nameof(ivgt.Runtime_LogsLoudErrorOnce_ForInteractableWithoutVisual),
            };
            foreach (var mname in ivgMethods)
            {
                var mi = typeof(InteractableVisualGuardTests).GetMethod(mname);
                Exec("InteractableVisualGuardTests", mname, () => mi.Invoke(ivgt, null), () => ivgt.Cleanup());
            }

            return results;
        }

        private static Dictionary<string, object> InspectStage()
        {
            return new Dictionary<string, object>
            {
                ["show_weapons_on_stage"] = Hero3DInspectionStage.ShowWeaponsOnStage,
                ["default_yaw_degrees"] = Hero3DInspectionStage.DefaultYawDegrees,
                ["stage_fov"] = Hero3DInspectionStage.StageFieldOfView,
            };
        }

        private static float? ReadLivingMotionScale(IdlePersonality p)
        {
            if (p == null) return null;
            var t = typeof(IdlePersonality);
            var f = t.GetField("LivingMotionScale", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (f != null) return Convert.ToSingle(f.GetValue(p));
            var prop = t.GetProperty("LivingMotionScale", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (prop != null) return Convert.ToSingle(prop.GetValue(p));
            return null;
        }

        private static float[] Vec3Arr(Vector3 v) => new[] { v.x, v.y, v.z };
        private static float[] QuatArr(Quaternion q) => new[] { q.x, q.y, q.z, q.w };

        private static Dictionary<string, object> DumpFullPersonality(IdlePersonality p, bool includeFallback)
        {
            if (p == null) return null;
            var postureList = new List<object[]>();
            if (p.Posture != null)
            {
                foreach (var kv in p.Posture)
                    postureList.Add(new object[] { kv.Key, kv.Value });
            }
            var d = new Dictionary<string, object>
            {
                ["CharacterId"] = p.CharacterId ?? "",
                ["ClipName"] = p.ClipName ?? "",
                ["Speed"] = p.Speed,
                ["StartNormalized"] = p.StartNormalized,
                ["Mood"] = p.Mood ?? "",
                ["BladeCarry"] = p.BladeCarry.ToString(),
                ["PoleCarry"] = p.PoleCarry.ToString(),
                ["RifleCarry"] = p.RifleCarry.ToString(),
                ["BreathPeriod"] = p.BreathPeriod,
                ["BreathAmount"] = p.BreathAmount,
                ["SwayPeriod"] = p.SwayPeriod,
                ["SwayAmount"] = p.SwayAmount,
                ["HeadLookPeriod"] = p.HeadLookPeriod,
                ["HeadLookAmount"] = p.HeadLookAmount,
                ["BounceMeters"] = p.BounceMeters,
                ["BouncePeriod"] = p.BouncePeriod,
                ["LevitateMeters"] = p.LevitateMeters,
                ["LevitatePeriod"] = p.LevitatePeriod,
                ["GlitchAmount"] = p.GlitchAmount,
                ["FreeHandHip"] = p.FreeHandHip,
                ["FacingFix"] = p.FacingFix,
                ["BladedDegrees"] = p.BladedDegrees,
                ["MaxArmOutDegrees"] = p.MaxArmOutDegrees,
                ["AuthoredPose"] = p.AuthoredPose,
                ["AuthoredGripOffsetMeters"] = Vec3Arr(p.AuthoredGripOffsetMeters),
                ["AuthoredGripTwistDegrees"] = p.AuthoredGripTwistDegrees,
                ["AuthoredGripRotation"] = QuatArr(p.AuthoredGripRotation),
                ["AuthoredHandIK"] = p.AuthoredHandIK,
                ["AuthoredRHandPos"] = Vec3Arr(p.AuthoredRHandPos),
                ["AuthoredRHandUp"] = Vec3Arr(p.AuthoredRHandUp),
                ["AuthoredRHandFwd"] = Vec3Arr(p.AuthoredRHandFwd),
                ["AuthoredBladeDir"] = Vec3Arr(p.AuthoredBladeDir),
                ["AuthoredLHandPos"] = Vec3Arr(p.AuthoredLHandPos),
                ["AuthoredLHandUp"] = Vec3Arr(p.AuthoredLHandUp),
                ["AuthoredLHandFwd"] = Vec3Arr(p.AuthoredLHandFwd),
                ["LivingMotionScale"] = ReadLivingMotionScale(p),
                ["Posture"] = postureList,
                ["Signature"] = p.Signature ?? "",
            };
            if (includeFallback)
                d["Fallback"] = p.Fallback != null ? DumpFullPersonality(p.Fallback, includeFallback: false) : null;
            return d;
        }

        private static Dictionary<string, object> InspectCatalog()
        {
            var t = typeof(IdlePersonality);
            bool hasLms = t.GetField("LivingMotionScale", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) != null
                       || t.GetProperty("LivingMotionScale", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) != null;

            var entries = new Dictionary<string, object>();
            foreach (var kv in CharacterIdlePersonalityCatalog.All)
            {
                var p = kv.Value;
                var fb = p.Fallback;
                var badPosture = new List<string>();
                foreach (var m in p.Posture)
                {
                    if ((m.Key == "Spine Front-Back" || m.Key == "Chest Front-Back" || m.Key == "Head Nod Down-Up" || m.Key == "Neck Nod Down-Up") && m.Value > 0.001f)
                        badPosture.Add($"{m.Key}={m.Value}");
                }
                var badFbPosture = new List<string>();
                if (fb != null)
                {
                    foreach (var m in fb.Posture)
                    {
                        if ((m.Key == "Spine Front-Back" || m.Key == "Chest Front-Back" || m.Key == "Head Nod Down-Up" || m.Key == "Neck Nod Down-Up") && m.Value > 0.001f)
                            badFbPosture.Add($"{m.Key}={m.Value}");
                    }
                }

                entries[kv.Key] = new Dictionary<string, object>
                {
                    ["clip_name"] = p.ClipName ?? "",
                    ["authored_pose"] = p.AuthoredPose,
                    ["authored_hand_ik"] = p.AuthoredHandIK,
                    ["r_hand_pos"] = Vec3Arr(p.AuthoredRHandPos),
                    ["r_hand_up"] = Vec3Arr(p.AuthoredRHandUp),
                    ["r_hand_fwd"] = Vec3Arr(p.AuthoredRHandFwd),
                    ["blade_dir"] = Vec3Arr(p.AuthoredBladeDir),
                    ["blade_dir_is_zero"] = p.AuthoredBladeDir == Vector3.zero,
                    ["l_hand_pos"] = Vec3Arr(p.AuthoredLHandPos),
                    ["l_hand_up"] = Vec3Arr(p.AuthoredLHandUp),
                    ["l_hand_fwd"] = Vec3Arr(p.AuthoredLHandFwd),
                    ["grip_offset"] = Vec3Arr(p.AuthoredGripOffsetMeters),
                    ["grip_rot_angle_deg"] = Quaternion.Angle(Quaternion.identity, p.AuthoredGripRotation),
                    ["breath_period"] = p.BreathPeriod,
                    ["bounce_meters"] = p.BounceMeters,
                    ["levitate_meters"] = p.LevitateMeters,
                    ["fallback_levitate_meters"] = fb != null ? fb.LevitateMeters : 0f,
                    ["fallback_clip_name"] = fb != null ? (fb.ClipName ?? "") : "",
                    ["glitch_amount"] = p.GlitchAmount,
                    ["living_motion_scale"] = ReadLivingMotionScale(p),
                    ["fallback_living_motion_scale"] = ReadLivingMotionScale(fb),
                    ["mood"] = p.Mood ?? "",
                    ["signature"] = p.Signature ?? "",
                    ["pole_carry"] = p.PoleCarry.ToString(),
                    ["blade_carry"] = p.BladeCarry.ToString(),
                    ["bad_posture"] = badPosture,
                    ["bad_fallback_posture"] = badFbPosture,
                    ["r_up_len"] = p.AuthoredRHandUp.magnitude,
                    ["r_fwd_len"] = p.AuthoredRHandFwd.magnitude,
                    ["r_up_fwd_dot"] = Mathf.Abs(Vector3.Dot(p.AuthoredRHandUp, p.AuthoredRHandFwd)),
                    ["l_up_len"] = p.AuthoredLHandUp.magnitude,
                    ["l_fwd_len"] = p.AuthoredLHandFwd.magnitude,
                    ["l_up_fwd_dot"] = Mathf.Abs(Vector3.Dot(p.AuthoredLHandUp, p.AuthoredLHandFwd)),
                };
            }

            var withWeapon = HeroAuthoredBatchTests.AuthoredIdsWithWeapon().ToList();
            var allAuthored = HeroAuthoredBatchTests.AuthoredIds.ToList();
            CharacterIdlePersonalityCatalog.All.TryGetValue("cibermonge", out var cibPersonality);
            return new Dictionary<string, object>
            {
                ["total_count"] = CharacterIdlePersonalityCatalog.All.Count,
                ["has_living_motion_scale_member"] = hasLms,
                ["authored_ids"] = allAuthored,
                ["authored_ids_with_weapon"] = withWeapon,
                ["cibermonge_full_snapshot"] = DumpFullPersonality(cibPersonality, includeFallback: true),
                ["entries"] = entries,
            };
        }

        private static Dictionary<string, object> InspectActionProfiles(string assetsDir)
        {
            var missingModels = new List<string>();
            var missingIdles = new List<string>();
            var missingFallbacks = new List<string>();
            var clipMismatches = new List<string>();
            string resRoot = Path.Combine(assetsDir, "Resources");

            foreach (var kv in CharacterActionProfileCatalog.AllProfiles)
            {
                var prof = kv.Value;
                string mPath = Path.Combine(resRoot, prof.ModelResourcePath.Replace('/', Path.DirectorySeparatorChar) + ".fbx");
                if (!File.Exists(mPath)) missingModels.Add($"{kv.Key}:{prof.ModelResourcePath}");
                if (HeroAnimationController.LoadClipByResourceName(prof.IdleClip) == null)
                    missingIdles.Add($"{kv.Key}:{prof.IdleClip}");
                if (!string.IsNullOrEmpty(prof.IdleClipFallback) && HeroAnimationController.LoadClipByResourceName(prof.IdleClipFallback) == null)
                    missingFallbacks.Add($"{kv.Key}:{prof.IdleClipFallback}");
                var pers = CharacterIdlePersonalityCatalog.Get(kv.Key);
                if (pers == null || !string.Equals(pers.ClipName, prof.IdleClip, StringComparison.OrdinalIgnoreCase))
                    clipMismatches.Add($"{kv.Key}:prof={prof.IdleClip} vs pers={pers?.ClipName}");
            }

            return new Dictionary<string, object>
            {
                ["total_profiles"] = CharacterActionProfileCatalog.AllProfiles.Count,
                ["missing_models"] = missingModels,
                ["missing_idles"] = missingIdles,
                ["missing_fallbacks"] = missingFallbacks,
                ["clip_mismatches"] = clipMismatches,
            };
        }

        private static Dictionary<string, object> InspectCombatWeapons(string assetsDir)
        {
            var allExpected = CharacterWeaponAttachmentController.All23CalibratedWeaponResourcePaths;
            string resRoot = Path.Combine(assetsDir, "Resources");
            var missingFbx = new List<string>();
            foreach (var wp in allExpected)
            {
                string f = Path.Combine(resRoot, wp.Replace('/', Path.DirectorySeparatorChar) + ".fbx");
                if (!File.Exists(f)) missingFbx.Add(wp);
            }

            var expectedSet = new HashSet<string>(allExpected, StringComparer.OrdinalIgnoreCase);
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var unmappedProfiles = new List<string>();
            var invalidWeaponRefs = new List<string>();

            foreach (var pid in All33CombatProfiles)
            {
                CharacterWeaponAttachmentController.ResolveDefaultLoadoutForProfile(pid, out string mainP, out string offP, out bool _);
                if (string.IsNullOrEmpty(mainP)) unmappedProfiles.Add(pid);
                else
                {
                    if (!expectedSet.Contains(mainP)) invalidWeaponRefs.Add($"{pid}:main={mainP}");
                    used.Add(mainP);
                }
                if (!string.IsNullOrEmpty(offP))
                {
                    if (!expectedSet.Contains(offP)) invalidWeaponRefs.Add($"{pid}:off={offP}");
                    used.Add(offP);
                }
            }

            var unused = allExpected.Where(w => !used.Contains(w)).ToList();
            return new Dictionary<string, object>
            {
                ["calibrated_count"] = allExpected.Length,
                ["used_count"] = used.Count,
                ["missing_fbx"] = missingFbx,
                ["unmapped_profiles"] = unmappedProfiles,
                ["invalid_weapon_refs"] = invalidWeaponRefs,
                ["unused_weapons"] = unused,
            };
        }

        private static string StripComments(string src)
        {
            var sb = new StringBuilder(src.Length);
            int i = 0, n = src.Length;
            var interpStack = new Stack<(bool isVerbatim, int braceDepth)>();
            int braceDepth = 0;

            while (i < n)
            {
                char c = src[i];
                char next = i + 1 < n ? src[i + 1] : '\0';

                if (c == '/' && next == '/')
                {
                    i += 2;
                    while (i < n && src[i] != '\n') i++;
                    sb.Append(' ');
                    continue;
                }
                if (c == '/' && next == '*')
                {
                    i += 2;
                    while (i + 1 < n && !(src[i] == '*' && src[i + 1] == '/'))
                    {
                        if (src[i] == '\n') sb.Append('\n');
                        i++;
                    }
                    i = Math.Min(n, i + 2);
                    sb.Append(' ');
                    continue;
                }
                if (((c == '$' && next == '@') || (c == '@' && next == '$')) && i + 2 < n && src[i + 2] == '"')
                {
                    sb.Append(src, i, 3);
                    i += 3;
                    ConsumeInterpolatedString(src, ref i, sb, isVerbatim: true, interpStack, braceDepth);
                    continue;
                }
                if (c == '@' && next == '"')
                {
                    sb.Append("@\"");
                    i += 2;
                    while (i < n)
                    {
                        if (src[i] == '"')
                        {
                            if (i + 1 < n && src[i + 1] == '"') { sb.Append("\"\""); i += 2; }
                            else { sb.Append('"'); i++; break; }
                        }
                        else { sb.Append(src[i]); i++; }
                    }
                    continue;
                }
                if (c == '$' && next == '"')
                {
                    sb.Append("$\"");
                    i += 2;
                    ConsumeInterpolatedString(src, ref i, sb, isVerbatim: false, interpStack, braceDepth);
                    continue;
                }
                if (c == '"')
                {
                    sb.Append('"');
                    i++;
                    while (i < n)
                    {
                        if (src[i] == '\\' && i + 1 < n) { sb.Append(src[i]); sb.Append(src[i + 1]); i += 2; }
                        else if (src[i] == '"') { sb.Append('"'); i++; break; }
                        else { sb.Append(src[i]); i++; }
                    }
                    continue;
                }
                if (c == '\'')
                {
                    sb.Append('\'');
                    i++;
                    while (i < n)
                    {
                        if (src[i] == '\\' && i + 1 < n) { sb.Append(src[i]); sb.Append(src[i + 1]); i += 2; }
                        else if (src[i] == '\'') { sb.Append('\''); i++; break; }
                        else { sb.Append(src[i]); i++; }
                    }
                    continue;
                }

                if (c == '{') { braceDepth++; sb.Append(c); i++; continue; }
                if (c == '}')
                {
                    if (interpStack.Count > 0 && interpStack.Peek().braceDepth == braceDepth)
                    {
                        var top = interpStack.Pop();
                        sb.Append('}');
                        i++;
                        ConsumeInterpolatedString(src, ref i, sb, top.isVerbatim, interpStack, braceDepth);
                        continue;
                    }
                    braceDepth--;
                    sb.Append(c);
                    i++;
                    continue;
                }
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        private static void ConsumeInterpolatedString(
            string src, ref int i, StringBuilder sb, bool isVerbatim,
            Stack<(bool isVerbatim, int braceDepth)> interpStack, int curBraceDepth)
        {
            int n = src.Length;
            while (i < n)
            {
                char c = src[i];
                if (!isVerbatim && c == '\\' && i + 1 < n) { sb?.Append(src[i]); sb?.Append(src[i + 1]); i += 2; continue; }
                if (isVerbatim && c == '"' && i + 1 < n && src[i + 1] == '"') { sb?.Append("\"\""); i += 2; continue; }
                if (c == '"') { sb?.Append('"'); i++; return; }
                if (c == '{')
                {
                    if (i + 1 < n && src[i + 1] == '{') { sb?.Append("{{"); i += 2; continue; }
                    sb?.Append('{'); i++;
                    interpStack.Push((isVerbatim, curBraceDepth));
                    return;
                }
                if (c == '}' && i + 1 < n && src[i + 1] == '}') { sb?.Append("}}"); i += 2; continue; }
                sb?.Append(c); i++;
            }
        }

        private static int ScanBalancedDelimiter(string src, int openIdx, char openCh, char closeCh)
        {
            int n = src.Length, depth = 0, braceDepth = 0;
            var interpStack = new Stack<(bool isVerbatim, int braceDepth)>();
            for (int i = openIdx; i < n; )
            {
                char c = src[i];
                char next = i + 1 < n ? src[i + 1] : '\0';
                if (((c == '$' && next == '@') || (c == '@' && next == '$')) && i + 2 < n && src[i + 2] == '"')
                { i += 3; ConsumeInterpolatedString(src, ref i, null, true, interpStack, braceDepth); continue; }
                if (c == '@' && next == '"')
                {
                    i += 2;
                    while (i < n) { if (src[i] == '"') { if (i + 1 < n && src[i + 1] == '"') i += 2; else { i++; break; } } else i++; }
                    continue;
                }
                if (c == '$' && next == '"')
                { i += 2; ConsumeInterpolatedString(src, ref i, null, false, interpStack, braceDepth); continue; }
                if (c == '"')
                {
                    i++;
                    while (i < n) { if (src[i] == '\\' && i + 1 < n) i += 2; else if (src[i] == '"') { i++; break; } else i++; }
                    continue;
                }
                if (c == '\'')
                {
                    i++;
                    while (i < n) { if (src[i] == '\\' && i + 1 < n) i += 2; else if (src[i] == '\'') { i++; break; } else i++; }
                    continue;
                }
                if (c == '{') braceDepth++;
                else if (c == '}')
                {
                    if (interpStack.Count > 0 && interpStack.Peek().braceDepth == braceDepth)
                    { var top = interpStack.Pop(); i++; ConsumeInterpolatedString(src, ref i, null, top.isVerbatim, interpStack, braceDepth); continue; }
                    braceDepth--;
                }
                if (c == openCh) depth++;
                else if (c == closeCh) { depth--; if (depth == 0) return i; }
                i++;
            }
            return -1;
        }

        private static bool[] BuildCodeMask(string src)
        {
            int n = src.Length, braceDepth = 0;
            var mask = new bool[n];
            var interpStack = new Stack<(bool isVerbatim, int braceDepth)>();
            for (int i = 0; i < n; )
            {
                char c = src[i];
                char next = i + 1 < n ? src[i + 1] : '\0';
                if (((c == '$' && next == '@') || (c == '@' && next == '$')) && i + 2 < n && src[i + 2] == '"')
                { i += 3; ConsumeInterpolatedString(src, ref i, null, true, interpStack, braceDepth); continue; }
                if (c == '@' && next == '"')
                {
                    i += 2;
                    while (i < n) { if (src[i] == '"') { if (i + 1 < n && src[i + 1] == '"') i += 2; else { i++; break; } } else i++; }
                    continue;
                }
                if (c == '$' && next == '"')
                { i += 2; ConsumeInterpolatedString(src, ref i, null, false, interpStack, braceDepth); continue; }
                if (c == '"')
                {
                    i++;
                    while (i < n) { if (src[i] == '\\' && i + 1 < n) i += 2; else if (src[i] == '"') { i++; break; } else i++; }
                    continue;
                }
                if (c == '\'')
                {
                    i++;
                    while (i < n) { if (src[i] == '\\' && i + 1 < n) i += 2; else if (src[i] == '\'') { i++; break; } else i++; }
                    continue;
                }
                if (c == '{') braceDepth++;
                else if (c == '}')
                {
                    if (interpStack.Count > 0 && interpStack.Peek().braceDepth == braceDepth)
                    { var top = interpStack.Pop(); i++; ConsumeInterpolatedString(src, ref i, null, top.isVerbatim, interpStack, braceDepth); continue; }
                    braceDepth--;
                }
                mask[i] = true;
                i++;
            }
            return mask;
        }

        private static string ExtractMethodBodyByBraceDepth(string rawSrc, string methodName)
        {
            string src = StripComments(rawSrc);
            bool[] isCode = BuildCodeMask(src);
            var pat = new Regex(@"\bvoid\s+" + Regex.Escape(methodName) + @"\s*\(");
            foreach (Match m in pat.Matches(src))
            {
                if (!isCode[m.Index]) continue;
                int openParen = m.Index + m.Length - 1;
                int closeParen = ScanBalancedDelimiter(src, openParen, '(', ')');
                if (closeParen < 0) continue;
                int idx = closeParen + 1;
                while (idx < src.Length && char.IsWhiteSpace(src[idx])) idx++;
                if (idx >= src.Length || src[idx] != '{') continue;
                int closeBrace = ScanBalancedDelimiter(src, idx, '{', '}');
                if (closeBrace < 0) continue;
                return src.Substring(idx + 1, closeBrace - (idx + 1));
            }
            return null;
        }

        private static List<(string pid, string source)> ExtractProfilesFromAttributes(MethodInfo mi)
        {
            var found = new List<(string pid, string source)>();
            if (mi == null) return found;
            foreach (var attr in mi.GetCustomAttributes<TestCaseAttribute>())
            {
                if (attr.Arguments.Length > 0 && attr.Arguments[0] != null)
                {
                    string s = attr.Arguments[0].ToString();
                    if (!string.IsNullOrWhiteSpace(s))
                        found.Add((s, "TestCase"));
                }
            }
            var declType = mi.DeclaringType;
            const BindingFlags anyFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
            foreach (var srcAttr in mi.GetCustomAttributes<TestCaseSourceAttribute>())
            {
                if (declType == null || string.IsNullOrEmpty(srcAttr.SourceName)) continue;
                object rawObj = null;
                object inst = null;
                var f = declType.GetField(srcAttr.SourceName, anyFlags);
                if (f != null)
                {
                    if (!f.IsStatic) inst = Activator.CreateInstance(declType);
                    rawObj = f.GetValue(f.IsStatic ? null : inst);
                }
                else
                {
                    var prop = declType.GetProperty(srcAttr.SourceName, anyFlags);
                    if (prop != null)
                    {
                        var gm = prop.GetGetMethod(nonPublic: true);
                        bool isStat = gm != null && gm.IsStatic;
                        if (!isStat) inst = Activator.CreateInstance(declType);
                        rawObj = prop.GetValue(isStat ? null : inst);
                    }
                    else
                    {
                        var m = declType.GetMethod(srcAttr.SourceName, anyFlags, null, Type.EmptyTypes, null);
                        if (m != null)
                        {
                            if (!m.IsStatic) inst = Activator.CreateInstance(declType);
                            rawObj = m.Invoke(m.IsStatic ? null : inst, null);
                        }
                    }
                }
                if (rawObj is IEnumerable seq && !(rawObj is string))
                {
                    foreach (var item in seq)
                    {
                        if (item is string s && !string.IsNullOrWhiteSpace(s))
                            found.Add((s, "TestCaseSource"));
                        else if (item is object[] arr && arr.Length > 0 && arr[0] != null)
                        {
                            string s0 = arr[0].ToString();
                            if (!string.IsNullOrWhiteSpace(s0))
                                found.Add((s0, "TestCaseSource"));
                        }
                    }
                }
            }
            return found;
        }

        private static Dictionary<string, object> InspectTestHygiene(string assetsDir)
        {
            const BindingFlags anyFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            var poleMethod = typeof(CharacterIdlePersonalityTests).GetMethod("PoleCarry_StaffStandsUp_BaseOnFloor_HandOnShaft", anyFlags);
            var poleCases = new List<Dictionary<string, object>>();
            var seenPole = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (pid, _) in ExtractProfilesFromAttributes(poleMethod))
            {
                if (!seenPole.Add(pid)) continue;
                string resolvedId = CharacterIdlePersonalityCatalog.ResolveId(pid) ?? pid;
                var p = CharacterIdlePersonalityCatalog.Get(pid);
                CharacterWeaponAttachmentController.ResolveDefaultLoadoutForProfile(pid, out string mainP, out _, out _);
                var fam = CharacterIdlePersonalityCatalog.ClassifyWeapon(mainP);
                bool isTarget21 = Target21Ids.Any(id => string.Equals(id, resolvedId, StringComparison.OrdinalIgnoreCase));
                bool isExcluded = string.Equals(resolvedId, "cibermonge", StringComparison.OrdinalIgnoreCase);
                float angUp;
                if (p != null && p.AuthoredPose)
                    angUp = p.AuthoredBladeDir != Vector3.zero ? Vector3.Angle(p.AuthoredBladeDir, Vector3.up) : 999f;
                else if (p != null && p.PoleCarry == IdleWeaponCarry.PolePlanted)
                    angUp = 1.92f;
                else if (p != null && p.PoleCarry == IdleWeaponCarry.PoleLean)
                    angUp = 9.91f;
                else if (p != null && p.PoleCarry == IdleWeaponCarry.PoleCradle)
                    angUp = 46.10f;
                else
                    angUp = 999f;

                poleCases.Add(new Dictionary<string, object>
                {
                    ["profile_id"] = pid,
                    ["resolved_id"] = resolvedId,
                    ["exists_in_catalog"] = p != null,
                    ["is_target_21"] = isTarget21,
                    ["is_excluded"] = isExcluded,
                    ["authored_pose"] = p != null && p.AuthoredPose,
                    ["weapon_family"] = fam.ToString(),
                    ["pole_carry"] = p != null ? p.PoleCarry.ToString() : "None",
                    ["blade_dir_is_zero"] = p == null || p.AuthoredBladeDir == Vector3.zero,
                    ["blade_angle_to_up_deg"] = angUp,
                });
            }

            // Extract profile IDs for LeavingIdle_RestoresCombatWeaponCalibration via reflection AND brace-depth body scan
            var leavingRaw = new List<(string pid, string source)>();
            var leavingMethod = typeof(CharacterIdlePersonalityTests).GetMethod("LeavingIdle_RestoresCombatWeaponCalibration", anyFlags);
            leavingRaw.AddRange(ExtractProfilesFromAttributes(leavingMethod));

            string testSrcPath = Path.Combine(assetsDir, "Tests", "EditMode", "CharacterIdlePersonalityTests.cs");
            if (File.Exists(testSrcPath))
            {
                string rawSrc = File.ReadAllText(testSrcPath);
                string body = ExtractMethodBodyByBraceDepth(rawSrc, "LeavingIdle_RestoresCombatWeaponCalibration");
                if (!string.IsNullOrEmpty(body))
                {
                    foreach (Match sm in Regex.Matches(body, @"SpawnWithLoadout\s*\(\s*""([^""]+)"""))
                        leavingRaw.Add((sm.Groups[1].Value, "BodyLiteral"));
                    foreach (Match vm in Regex.Matches(body, @"SpawnWithLoadout\s*\(\s*([A-Za-z_]\w*)\s*,"))
                    {
                        string varName = vm.Groups[1].Value;
                        var assign = Regex.Match(body, @"\b(?:const\s+string|string|var)\s+" + Regex.Escape(varName) + @"\s*=\s*""([^""]+)""");
                        if (assign.Success)
                            leavingRaw.Add((assign.Groups[1].Value, "BodyLocalVar"));
                    }
                }
            }

            var leavingProfiles = new List<string>();
            var leavingCases = new List<Dictionary<string, object>>();
            var seenLeaving = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (pid, srcTag) in leavingRaw)
            {
                if (!seenLeaving.Add(pid)) continue;
                string resolvedId = CharacterIdlePersonalityCatalog.ResolveId(pid) ?? pid;
                var p = CharacterIdlePersonalityCatalog.Get(pid);
                CharacterWeaponAttachmentController.ResolveDefaultLoadoutForProfile(pid, out string mainP, out _, out _);
                var fam = CharacterIdlePersonalityCatalog.ClassifyWeapon(mainP);
                bool isTarget21 = Target21Ids.Any(id => string.Equals(id, resolvedId, StringComparison.OrdinalIgnoreCase));
                bool isExcluded = string.Equals(resolvedId, "cibermonge", StringComparison.OrdinalIgnoreCase);

                leavingProfiles.Add(pid);
                leavingCases.Add(new Dictionary<string, object>
                {
                    ["profile_id"] = pid,
                    ["resolved_id"] = resolvedId,
                    ["exists_in_catalog"] = p != null,
                    ["is_target_21"] = isTarget21,
                    ["is_excluded"] = isExcluded,
                    ["authored_pose"] = p != null && p.AuthoredPose,
                    ["weapon_family"] = fam.ToString(),
                    ["active_carry"] = p != null ? p.CarryFor(fam).ToString() : "None",
                    ["blade_dir_is_zero"] = p == null || p.AuthoredBladeDir == Vector3.zero,
                    ["source"] = srcTag,
                });
            }

            return new Dictionary<string, object>
            {
                ["pole_carry_cases"] = poleCases,
                ["leaving_idle_profiles"] = leavingProfiles,
                ["leaving_idle_cases"] = leavingCases,
            };
        }

        private static Dictionary<string, object> ProbeSingleDriver(string characterId)
        {
            var p = CharacterIdlePersonalityCatalog.Get(characterId);
            if (p == null) return new Dictionary<string, object> { ["error"] = "Personality not found" };

            var root = new GameObject("Mock_" + characterId);
            var animator = root.AddComponent<Animator>();
            animator.avatar = new Avatar { isHuman = true, isValid = true };

            var boneDefs = new (HumanBodyBones bone, Vector3 pos)[]
            {
                (HumanBodyBones.Hips, new Vector3(0f, 0.90f, 0f)),
                (HumanBodyBones.Spine, new Vector3(0f, 1.02f, 0f)),
                (HumanBodyBones.Chest, new Vector3(0f, 1.18f, 0f)),
                (HumanBodyBones.UpperChest, new Vector3(0f, 1.32f, 0f)),
                (HumanBodyBones.Neck, new Vector3(0f, 1.46f, 0f)),
                (HumanBodyBones.Head, new Vector3(0f, 1.56f, 0f)),
                (HumanBodyBones.LeftShoulder, new Vector3(-0.08f, 1.40f, 0f)),
                (HumanBodyBones.RightShoulder, new Vector3(0.08f, 1.40f, 0f)),
                (HumanBodyBones.LeftUpperArm, new Vector3(-0.18f, 1.38f, 0f)),
                (HumanBodyBones.RightUpperArm, new Vector3(0.18f, 1.38f, 0f)),
                (HumanBodyBones.LeftLowerArm, new Vector3(-0.42f, 1.38f, 0f)),
                (HumanBodyBones.RightLowerArm, new Vector3(0.42f, 1.38f, 0f)),
                (HumanBodyBones.LeftHand, new Vector3(-0.64f, 1.38f, 0f)),
                (HumanBodyBones.RightHand, new Vector3(0.64f, 1.38f, 0f)),
                (HumanBodyBones.LeftFoot, new Vector3(-0.12f, 0.11f, 0f)),
                (HumanBodyBones.RightFoot, new Vector3(0.12f, 0.11f, 0f)),
                (HumanBodyBones.LeftToes, new Vector3(-0.12f, 0.02f, 0.12f)),
                (HumanBodyBones.RightToes, new Vector3(0.12f, 0.02f, 0.12f)),
            };

            var boneTransforms = new Dictionary<HumanBodyBones, (Transform t, Vector3 basePos)>();
            foreach (var (bone, pos) in boneDefs)
            {
                var bgo = new GameObject(bone.ToString());
                bgo.transform.SetParent(root.transform, false);
                bgo.transform.localPosition = pos;
                bgo.transform.localRotation = Quaternion.identity;
                animator.BoneMap[bone] = bgo.transform;
                boneTransforms[bone] = (bgo.transform, pos);
            }

            var anim = root.AddComponent<HeroAnimationController>();
            anim.CurrentState = HeroMotionState.IdleOrStop;
            anim.ActiveClipResourceName = p.ClipName;

            var driver = root.AddComponent<CharacterIdlePersonalityDriver>();
            driver.Configure(p, fullLayer: true);

            bool prevFlag = CharacterIdlePersonalityDriver.ForceLivingMotionInEditModeForTests;
            bool prevPlay = Application.isPlaying;
            CharacterIdlePersonalityDriver.ForceLivingMotionInEditModeForTests = true;
            Application.isPlaying = false;

            float maxHipDispMm = 0f, maxHipVertMm = 0f, maxHipLatMm = 0f;
            float maxChestRotDeg = 0f, maxHeadRotDeg = 0f;

            try
            {
                var hips = boneTransforms[HumanBodyBones.Hips];
                var chest = boneTransforms[HumanBodyBones.Chest];
                var head = boneTransforms[HumanBodyBones.Head];

                for (int step = 0; step < 24; step++)
                {
                    // Simulate Animator re-evaluating base clip pose before LateUpdate driver runs
                    foreach (var kv in boneTransforms)
                    {
                        kv.Value.t.localPosition = kv.Value.basePos;
                        kv.Value.t.localRotation = Quaternion.identity;
                    }
                    Time.frameCount++;
                    driver.ApplyNow(0.25f);

                    Vector3 dHip = hips.t.localPosition - hips.basePos;
                    maxHipDispMm = Mathf.Max(maxHipDispMm, dHip.magnitude * 1000f);
                    maxHipVertMm = Mathf.Max(maxHipVertMm, Mathf.Abs(dHip.y) * 1000f);
                    maxHipLatMm = Mathf.Max(maxHipLatMm, Mathf.Abs(dHip.x) * 1000f);
                    maxChestRotDeg = Mathf.Max(maxChestRotDeg, Quaternion.Angle(Quaternion.identity, chest.t.localRotation));
                    maxHeadRotDeg = Mathf.Max(maxHeadRotDeg, Quaternion.Angle(Quaternion.identity, head.t.localRotation));
                }
            }
            finally
            {
                CharacterIdlePersonalityDriver.ForceLivingMotionInEditModeForTests = prevFlag;
                Application.isPlaying = prevPlay;
            }

            return new Dictionary<string, object>
            {
                ["max_hip_disp_mm"] = Math.Round(maxHipDispMm, 4),
                ["max_hip_vert_mm"] = Math.Round(maxHipVertMm, 4),
                ["max_hip_lat_mm"] = Math.Round(maxHipLatMm, 4),
                ["max_chest_rot_deg"] = Math.Round(maxChestRotDeg, 4),
                ["max_head_rot_deg"] = Math.Round(maxHeadRotDeg, 4),
            };
        }

        private static Dictionary<string, object> RunLiveDriverProbes()
        {
            var outMap = new Dictionary<string, object>();
            outMap["hero_prince_anu"] = ProbeSingleDriver("hero_prince_anu");
            outMap["cibermonge"] = ProbeSingleDriver("cibermonge");
            foreach (var cid in Target21Ids)
                outMap[cid] = ProbeSingleDriver(cid);
            return outMap;
        }

        private static Dictionary<string, object> InspectCoreCatalogs()
        {
            AetherChroniclesCatalog.EnsureInitialized();
            return new Dictionary<string, object>
            {
                ["arcana_professions_count"] = ArcanaProfessionCatalog.AllProfiles.Count,
                ["aether_classes_count"] = AetherChroniclesCatalog.AllClasses.Count,
                ["aether_legendaries_count"] = AetherChroniclesCatalog.AllLegendaries.Count,
            };
        }
    }
}
