using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Pure-Core EditMode audit tests for Conquest PBR textures (18 cq01..cq18 monsters),
    /// VaelMora materialImportMode: 2, presentation source guards (ModelVisuals, EntityView,
    /// VFX library, Controller, Animator, AudioRouter, HUD, ore_pile_unit path), and Core
    /// combat balance fixes (hero survivability, melee anti-air restriction, kiting threshold).
    /// Zero UnityEngine / UnityEditor dependency.
    /// </summary>
    public sealed class ConquestTexturesAndAttacksAuditTests
    {
        private static readonly string[] ConquestMonsterStems =
        {
            "cq01_lebre_farpa_quartzo",
            "cq02_acaro_ferreiro",
            "cq03_morcego_lodo_fosforico",
            "cq04_andarilho_fungico",
            "cq05_hiena_escoria",
            "cq06_camaleao_lamina",
            "cq07_vigia_mil_olhos",
            "cq08_bisao_basalto",
            "cq09_rato_garimpeiro",
            "cq10_serpe_tempestade_ionica",
            "cq11_colosso_luloide_pantano",
            "cq12_centauro_aranha_obsidiana",
            "cq13_ogro_ferro_fundido",
            "cq14_manticora_alada_elemental",
            "cq15_tita_escavador_ancestral",
            "cq16_raia_vazio_abissal",
            "cq17_arauto_cefalopode_eclipse",
            "cq18_serpente_dragao_estelar",
        };

        private static readonly string[] VaelMoraModelMetas =
        {
            "Models/VaelMora/Bosses/boss_serpente_cosmica.fbx.meta",
            "Models/VaelMora/Mobs/mob_aracnideo_osseo.fbx.meta",
            "Models/VaelMora/Mobs/mob_aracnideo_veneno.fbx.meta",
        };

        private static readonly string[] RequiredVfxTextureStems =
        {
            "vfx_07_impact_star",
            "vfx_hex_shield_alpha",
            "vfx_01b_pierce_streak",
            "vfx_04_lightning_arc",
        };

        private static readonly Regex FileFormatVersion2Regex =
            new Regex(@"^fileFormatVersion:\s*2\s*$", RegexOptions.Multiline);
        private static readonly Regex GuidRegex =
            new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
        private static readonly Regex TextureType1Regex =
            new Regex(@"^\s*textureType:\s*1\s*$", RegexOptions.Multiline);
        private static readonly Regex SrgbTexture0Regex =
            new Regex(@"^\s*sRGBTexture:\s*0\s*$", RegexOptions.Multiline);
        private static readonly Regex MaterialImportMode2Regex =
            new Regex(@"^\s*materialImportMode:\s*2\s*$", RegexOptions.Multiline);
        private static readonly Regex CreatePrimitiveRegex =
            new Regex(@"\b(?:CreatePrimitive|PrimitiveType)\b", RegexOptions.CultureInvariant);
        private static readonly Regex QuickBuildSizeRegex =
            new Regex(
                @"MakeButton\s*\([^;]*?""BtnQuickBuild""\s*,\s*new\s+Vector2\s*\([^)]*\)\s*,\s*new\s+Vector2\s*\(\s*(-?\d+(?:\.\d+)?)f?\s*,",
                RegexOptions.CultureInvariant);
        private static readonly Regex PlayAttackFloatNullableRegex =
            new Regex(@"\bPlayAttack\s*\(\s*float\?", RegexOptions.CultureInvariant);
        private static readonly Regex SampleCallRegex =
            new Regex(@"\.Sample\s*\(\s*\)", RegexOptions.CultureInvariant);
        private static readonly Regex MultiMatLengthRegex =
            new Regex(@"\.Length\s*>\s*1", RegexOptions.CultureInvariant);
        private static readonly Regex TargetIsAirRegex =
            new Regex(@"\btarget\??\.(?:IsEffectivelyFlying|IsAir)\b", RegexOptions.CultureInvariant);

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

        private static string ReadRequiredFile(string path)
        {
            Assert.IsTrue(File.Exists(path), "Required file missing: " + path);
            return File.ReadAllText(path);
        }

        private static string StripCSharpComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inVerbatimString = false;
            bool inChar = false;

            for (int i = 0; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n')
                    {
                        inLineComment = false;
                        sb.Append(c);
                    }
                    continue;
                }
                if (inBlockComment)
                {
                    if (c == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }
                    else if (c == '\n')
                    {
                        sb.Append(c);
                    }
                    continue;
                }
                if (inVerbatimString)
                {
                    sb.Append(c);
                    if (c == '"')
                    {
                        if (next == '"')
                        {
                            sb.Append(next);
                            i++;
                        }
                        else
                        {
                            inVerbatimString = false;
                        }
                    }
                    continue;
                }
                if (inString)
                {
                    sb.Append(c);
                    if (c == '\\' && i + 1 < source.Length)
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (c == '"')
                    {
                        inString = false;
                    }
                    continue;
                }
                if (inChar)
                {
                    sb.Append(c);
                    if (c == '\\' && i + 1 < source.Length)
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (c == '\'')
                    {
                        inChar = false;
                    }
                    continue;
                }

                if (c == '/' && next == '/')
                {
                    inLineComment = true;
                    i++;
                    continue;
                }
                if (c == '/' && next == '*')
                {
                    inBlockComment = true;
                    i++;
                    continue;
                }
                if (c == '@' && next == '"')
                {
                    inVerbatimString = true;
                    sb.Append(c);
                    sb.Append(next);
                    i++;
                    continue;
                }
                if (c == '"')
                {
                    inString = true;
                    sb.Append(c);
                    continue;
                }
                if (c == '\'')
                {
                    inChar = true;
                    sb.Append(c);
                    continue;
                }

                sb.Append(c);
            }

            return sb.ToString();
        }

        private static string ExtractBraceBlock(string source, int openBraceIndex)
        {
            if (openBraceIndex < 0 || openBraceIndex >= source.Length || source[openBraceIndex] != '{')
                return string.Empty;

            int depth = 0;
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inVerbatimString = false;
            bool inChar = false;

            for (int i = openBraceIndex; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n') inLineComment = false;
                    continue;
                }
                if (inBlockComment)
                {
                    if (c == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }
                    continue;
                }
                if (inVerbatimString)
                {
                    if (c == '"')
                    {
                        if (next == '"') i++;
                        else inVerbatimString = false;
                    }
                    continue;
                }
                if (inString)
                {
                    if (c == '\\') i++;
                    else if (c == '"') inString = false;
                    continue;
                }
                if (inChar)
                {
                    if (c == '\\') i++;
                    else if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '/' && next == '/')
                {
                    inLineComment = true;
                    i++;
                    continue;
                }
                if (c == '/' && next == '*')
                {
                    inBlockComment = true;
                    i++;
                    continue;
                }
                if (c == '@' && next == '"')
                {
                    inVerbatimString = true;
                    i++;
                    continue;
                }
                if (c == '"')
                {
                    inString = true;
                    continue;
                }
                if (c == '\'')
                {
                    inChar = true;
                    continue;
                }

                if (c == '{')
                {
                    depth++;
                }
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openBraceIndex, i - openBraceIndex + 1);
                }
            }

            return string.Empty;
        }

        [Test]
        public void All18ConquestMonsters_HaveExtractedAlbedoAndValidMeta()
        {
            Assert.AreEqual(18, ConquestMonsterStems.Length, "Expected exactly 18 cq01..cq18 monster stems.");

            string assetsRoot = ResolveGameAssetsRoot();
            string squadTexturesDir = Path.Combine(assetsRoot, "Resources", "Textures", "SquadBattle");
            string modelsDir = Path.Combine(squadTexturesDir, "Models");
            Assert.IsTrue(Directory.Exists(modelsDir), "Missing texture directory: " + modelsDir);

            var failures = new List<string>();
            var seenGuids = new Dictionary<string, string>(StringComparer.Ordinal);

            // Index all existing GUIDs in Resources/Textures/SquadBattle/Models/ (including Models.meta)
            // so collisions with any sibling texture are caught too.
            string modelsFolderMeta = Path.Combine(squadTexturesDir, "Models.meta");
            if (File.Exists(modelsFolderMeta))
            {
                Match fm = GuidRegex.Match(File.ReadAllText(modelsFolderMeta));
                if (fm.Success)
                    seenGuids[fm.Groups[1].Value] = "Models.meta";
            }

            string[] allMetas = Directory.GetFiles(modelsDir, "*.png.meta", SearchOption.TopDirectoryOnly);
            Array.Sort(allMetas, StringComparer.Ordinal);
            for (int i = 0; i < allMetas.Length; i++)
            {
                string metaPath = allMetas[i];
                string fileName = Path.GetFileName(metaPath);
                string metaText = File.ReadAllText(metaPath);
                Match gm = GuidRegex.Match(metaText);
                if (!gm.Success)
                {
                    if (fileName.StartsWith("cq", StringComparison.Ordinal))
                        failures.Add(fileName + ": missing valid lowercase 32-hex guid");
                    continue;
                }

                string guid = gm.Groups[1].Value;
                if (seenGuids.TryGetValue(guid, out string existingOwner))
                {
                    failures.Add("Duplicate GUID '" + guid + "' between " + existingOwner + " and " + fileName);
                }
                else
                {
                    seenGuids[guid] = fileName;
                }
            }

            for (int i = 0; i < ConquestMonsterStems.Length; i++)
            {
                string stem = ConquestMonsterStems[i];
                string albedoPng = Path.Combine(modelsDir, stem + "_albedo.png");
                string albedoMeta = albedoPng + ".meta";

                if (!File.Exists(albedoPng))
                {
                    failures.Add(stem + ": missing extracted albedo PNG -> " + stem + "_albedo.png");
                }
                else if (new FileInfo(albedoPng).Length <= 0)
                {
                    failures.Add(stem + ": extracted albedo PNG is empty -> " + stem + "_albedo.png");
                }

                if (!File.Exists(albedoMeta))
                {
                    failures.Add(stem + ": missing .png.meta -> " + stem + "_albedo.png.meta");
                }
                else
                {
                    string metaText = File.ReadAllText(albedoMeta);
                    if (!FileFormatVersion2Regex.IsMatch(metaText))
                        failures.Add(stem + "_albedo.png.meta: missing fileFormatVersion: 2");
                    if (!GuidRegex.IsMatch(metaText))
                        failures.Add(stem + "_albedo.png.meta: missing valid lowercase 32-hex guid");
                }

                string normalPng = Path.Combine(modelsDir, stem + "_normal.png");
                if (File.Exists(normalPng))
                {
                    string normalMeta = normalPng + ".meta";
                    if (!File.Exists(normalMeta))
                    {
                        failures.Add(stem + ": missing normal map meta -> " + stem + "_normal.png.meta");
                    }
                    else
                    {
                        string metaText = File.ReadAllText(normalMeta);
                        if (!FileFormatVersion2Regex.IsMatch(metaText))
                            failures.Add(stem + "_normal.png.meta: missing fileFormatVersion: 2");
                        if (!GuidRegex.IsMatch(metaText))
                            failures.Add(stem + "_normal.png.meta: missing valid lowercase 32-hex guid");
                        if (!TextureType1Regex.IsMatch(metaText))
                            failures.Add(stem + "_normal.png.meta: normal map must have textureType: 1");
                        if (!SrgbTexture0Regex.IsMatch(metaText))
                            failures.Add(stem + "_normal.png.meta: normal map must have sRGBTexture: 0");
                    }
                }

                string msPng = Path.Combine(modelsDir, stem + "_metallic_smoothness.png");
                if (File.Exists(msPng))
                {
                    string msMeta = msPng + ".meta";
                    if (!File.Exists(msMeta))
                    {
                        failures.Add(stem + ": missing metallic/smoothness meta -> " + stem + "_metallic_smoothness.png.meta");
                    }
                    else
                    {
                        string metaText = File.ReadAllText(msMeta);
                        if (!FileFormatVersion2Regex.IsMatch(metaText))
                            failures.Add(stem + "_metallic_smoothness.png.meta: missing fileFormatVersion: 2");
                        if (!GuidRegex.IsMatch(metaText))
                            failures.Add(stem + "_metallic_smoothness.png.meta: missing valid lowercase 32-hex guid");
                        if (!SrgbTexture0Regex.IsMatch(metaText))
                            failures.Add(stem + "_metallic_smoothness.png.meta: metallic/smoothness map must have sRGBTexture: 0");
                    }
                }

                // Also catch any cqXX_*_normal.png / _metallic_smoothness.png variants matching this stem prefix.
                string[] stemPngs = Directory.GetFiles(modelsDir, stem + "*.png", SearchOption.TopDirectoryOnly);
                for (int p = 0; p < stemPngs.Length; p++)
                {
                    string name = Path.GetFileName(stemPngs[p]);
                    string meta = stemPngs[p] + ".meta";
                    if (!File.Exists(meta))
                    {
                        string msg = name + ": missing .png.meta";
                        if (!failures.Contains(msg)) failures.Add(msg);
                        continue;
                    }
                    string metaText = File.ReadAllText(meta);
                    if (name.EndsWith("_normal.png", StringComparison.Ordinal))
                    {
                        if (!TextureType1Regex.IsMatch(metaText))
                        {
                            string msg = name + ".meta: normal map must have textureType: 1";
                            if (!failures.Contains(msg)) failures.Add(msg);
                        }
                        if (!SrgbTexture0Regex.IsMatch(metaText))
                        {
                            string msg = name + ".meta: normal map must have sRGBTexture: 0";
                            if (!failures.Contains(msg)) failures.Add(msg);
                        }
                    }
                    else if (name.EndsWith("_metallic_smoothness.png", StringComparison.Ordinal))
                    {
                        if (!SrgbTexture0Regex.IsMatch(metaText))
                        {
                            string msg = name + ".meta: metallic/smoothness map must have sRGBTexture: 0";
                            if (!failures.Contains(msg)) failures.Add(msg);
                        }
                    }
                }
            }

            Assert.IsEmpty(failures,
                "Conquest 18 monster texture validation failures (" + failures.Count + "):\n"
                + string.Join("\n", failures));
        }

        [Test]
        public void VaelMoraModels_UseMaterialImportMode2()
        {
            string resourcesRoot = Path.Combine(ResolveGameAssetsRoot(), "Resources");
            var failures = new List<string>();

            for (int i = 0; i < VaelMoraModelMetas.Length; i++)
            {
                string rel = VaelMoraModelMetas[i];
                string metaPath = Path.Combine(resourcesRoot, rel.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(metaPath))
                {
                    failures.Add(rel + ": missing .fbx.meta");
                    continue;
                }

                string metaText = File.ReadAllText(metaPath);
                if (!MaterialImportMode2Regex.IsMatch(metaText))
                    failures.Add(rel + ": expected materialImportMode: 2");
            }

            Assert.IsEmpty(failures,
                "VaelMora materialImportMode failures (" + failures.Count + "):\n"
                + string.Join("\n", failures));
        }

        [Test]
        public void SourceGuards_ModelVisuals_EntityView_Vfx_Audio_Hud_AndOrePath()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string presentationRoot = Path.Combine(assetsRoot, "Scripts", "Presentation");
            string squadPresentationRoot = Path.Combine(presentationRoot, "SquadBattle");

            // 1. SquadBattleModelVisuals.cs
            string modelVisualsSrc = ReadRequiredFile(Path.Combine(squadPresentationRoot, "SquadBattleModelVisuals.cs"));
            StringAssert.Contains("Models/ConquestMonsters/", modelVisualsSrc,
                "SquadBattleModelVisuals.cs must handle Models/ConquestMonsters/.");
            StringAssert.Contains("Models/VaelMora/", modelVisualsSrc,
                "SquadBattleModelVisuals.cs must handle Models/VaelMora/.");
            StringAssert.Contains("Models/KharDun/", modelVisualsSrc,
                "SquadBattleModelVisuals.cs must handle Models/KharDun/.");
            StringAssert.Contains("Models/Ships/", modelVisualsSrc,
                "SquadBattleModelVisuals.cs must handle Models/Ships/.");
            StringAssert.Contains("HD2D_PBRNormalTemplate", modelVisualsSrc,
                "SquadBattleModelVisuals.cs must load HD2D_PBRNormalTemplate.");
            StringAssert.Contains("HD2D_LitTemplate", modelVisualsSrc,
                "SquadBattleModelVisuals.cs must fallback to HD2D_LitTemplate.");
            StringAssert.Contains("IsErrorShader", modelVisualsSrc,
                "SquadBattleModelVisuals.cs must check IsErrorShader.");

            // 2. SquadEntityView.cs
            string entityViewSrc = ReadRequiredFile(Path.Combine(squadPresentationRoot, "SquadEntityView.cs"));
            string entityViewCode = StripCSharpComments(entityViewSrc);
            StringAssert.Contains("BaseColorId", entityViewCode,
                "SquadEntityView.cs must reference BaseColorId.");
            int multiMatIdx = entityViewCode.IndexOf("HasMultipleMaterials(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(multiMatIdx, 0,
                "SquadEntityView.cs must declare HasMultipleMaterials(Renderer) to detect sharedMaterials.Length > 1.");
            string multiMatBody = ExtractBraceBlock(entityViewCode, entityViewCode.IndexOf('{', multiMatIdx));
            StringAssert.Contains("sharedMaterials", multiMatBody,
                "SquadEntityView.cs HasMultipleMaterials must inspect r.sharedMaterials.");
            Assert.IsTrue(MultiMatLengthRegex.IsMatch(multiMatBody),
                "SquadEntityView.cs HasMultipleMaterials must check sharedMaterials length > 1.");
            StringAssert.Contains("if (!isMultiMat)", entityViewCode,
                "SquadEntityView.cs must skip BaseColorId clobber when isMultiMat is true.");
            StringAssert.Contains("ShouldUseSecondSkillClip", entityViewSrc,
                "SquadEntityView.cs must preserve ShouldUseSecondSkillClip hook.");
            StringAssert.Contains("_monsterAnim.PlaySkill(ShouldUseSecondSkillClip", entityViewSrc,
                "SquadEntityView.cs must preserve _monsterAnim.PlaySkill(ShouldUseSecondSkillClip(...)) hook.");
            StringAssert.Contains("_monsterAnim.PlaySpawn()", entityViewSrc,
                "SquadEntityView.cs must preserve _monsterAnim.PlaySpawn() hook.");
            int monsterBranchIdx = entityViewSrc.IndexOf("else if (_monsterAnim != null)", StringComparison.Ordinal);
            Assert.GreaterOrEqual(monsterBranchIdx, 0,
                "SquadEntityView.cs must preserve 'else if (_monsterAnim != null)' locomotion branch.");
            string monsterBranchBody = ExtractBraceBlock(entityViewSrc, entityViewSrc.IndexOf('{', monsterBranchIdx));
            StringAssert.Contains("yawRate", monsterBranchBody,
                "SquadEntityView.cs must preserve yawRate flying banking hook.");
            Assert.IsFalse(CreatePrimitiveRegex.IsMatch(entityViewCode),
                "SquadEntityView.cs must have ZERO CreatePrimitive/PrimitiveType calls.");

            // 3. SquadCombatVfxLibrary.cs + real VFX textures on disk
            string vfxLibSrc = ReadRequiredFile(Path.Combine(squadPresentationRoot, "SquadCombatVfxLibrary.cs"));
            string vfxLibCode = StripCSharpComments(vfxLibSrc);
            Assert.IsFalse(CreatePrimitiveRegex.IsMatch(vfxLibCode),
                "SquadCombatVfxLibrary.cs must have ZERO CreatePrimitive/PrimitiveType calls.");
            string vfxTexDir = Path.Combine(assetsRoot, "Resources", "Textures", "VFX");
            for (int i = 0; i < RequiredVfxTextureStems.Length; i++)
            {
                string stem = RequiredVfxTextureStems[i];
                StringAssert.Contains(stem, vfxLibCode,
                    "SquadCombatVfxLibrary.cs must reference real VFX texture '" + stem + "'.");
                Assert.IsTrue(File.Exists(Path.Combine(vfxTexDir, stem + ".png")),
                    "Referenced VFX texture PNG missing on disk: " + stem + ".png");
            }

            // 4. SquadBattleController.cs
            string ctrlSrc = ReadRequiredFile(Path.Combine(squadPresentationRoot, "SquadBattleController.cs"));
            StringAssert.Contains("icon_pc_metal", ctrlSrc,
                "SquadBattleController.cs must wire icon_pc_metal resource portrait.");
            StringAssert.Contains("icon_pc_crystal", ctrlSrc,
                "SquadBattleController.cs must wire icon_pc_crystal resource portrait.");
            StringAssert.Contains("icon_pc_organic", ctrlSrc,
                "SquadBattleController.cs must wire icon_pc_organic resource portrait.");
            StringAssert.Contains("SquadCombatVfxLibrary", ctrlSrc,
                "SquadBattleController.cs must wire SquadCombatVfxLibrary.");
            StringAssert.Contains("_audio?.PlayResourceDeposit()", ctrlSrc,
                "SquadBattleController.cs must keep PR #119 _audio?.PlayResourceDeposit() hook.");
            StringAssert.Contains("ApplyTexturesIfUntextured", ctrlSrc,
                "SquadBattleController.cs must keep PR #126 ApplyTexturesIfUntextured call.");

            // 5. UniversalMonsterIdleAndCombatAnimator.cs
            string animSrc = ReadRequiredFile(Path.Combine(presentationRoot, "Combat", "UniversalMonsterIdleAndCombatAnimator.cs"));
            string animCode = StripCSharpComments(animSrc);
            StringAssert.Contains("ExternalTimeScale", animCode,
                "UniversalMonsterIdleAndCombatAnimator.cs must expose ExternalTimeScale.");
            Assert.IsTrue(PlayAttackFloatNullableRegex.IsMatch(animCode),
                "UniversalMonsterIdleAndCombatAnimator.cs must expose PlayAttack(float? ...).");
            Assert.IsTrue(SampleCallRegex.IsMatch(animCode),
                "UniversalMonsterIdleAndCombatAnimator.cs must call Legacy Sample().");
            StringAssert.Contains("Bote", animCode,
                "UniversalMonsterIdleAndCombatAnimator.cs must map PT clip 'Bote'.");
            StringAssert.Contains("Sopro", animCode,
                "UniversalMonsterIdleAndCombatAnimator.cs must map PT clip 'Sopro'.");
            StringAssert.Contains("Martelo", animCode,
                "UniversalMonsterIdleAndCombatAnimator.cs must map PT clip 'Martelo'.");

            // 6. SquadRtsAudioRouter.cs
            string audioSrc = ReadRequiredFile(Path.Combine(squadPresentationRoot, "SquadRtsAudioRouter.cs"));
            int depositIdx = audioSrc.IndexOf("public void PlayResourceDeposit()", StringComparison.Ordinal);
            Assert.GreaterOrEqual(depositIdx, 0,
                "SquadRtsAudioRouter.cs must declare public void PlayResourceDeposit().");
            int depositBrace = audioSrc.IndexOf('{', depositIdx);
            string depositBody = ExtractBraceBlock(audioSrc, depositBrace);
            Assert.IsNotEmpty(depositBody,
                "Failed to extract body of PlayResourceDeposit() in SquadRtsAudioRouter.cs.");
            string depositStripped = StripCSharpComments(depositBody).Replace(" ", "").Replace("\t", "").Replace("\r", "").Replace("\n", "");
            Assert.AreEqual("{}", depositStripped,
                "SquadRtsAudioRouter.PlayResourceDeposit() must remain empty (PR #119 silence guard).");

            string audioCode = StripCSharpComments(audioSrc);
            StringAssert.Contains("TurretAa", audioCode,
                "SquadRtsAudioRouter.cs must map SquadWeaponSfxKind.TurretAa.");
            StringAssert.Contains("anu_aa_orbital_flak", audioCode,
                "SquadRtsAudioRouter.cs must map TurretAa for anu_aa_orbital_flak.");
            StringAssert.Contains("archon_aa_orbital_flak", audioCode,
                "SquadRtsAudioRouter.cs must map TurretAa for archon_aa_orbital_flak.");
            Assert.IsTrue(TargetIsAirRegex.IsMatch(audioCode),
                "SquadRtsAudioRouter.cs must map TurretAa using target.IsEffectivelyFlying (air target check).");

            // 7. SquadHud.cs
            string hudSrc = ReadRequiredFile(Path.Combine(squadPresentationRoot, "SquadHud.cs"));
            Match quickBuildMatch = QuickBuildSizeRegex.Match(StripCSharpComments(hudSrc));
            Assert.IsTrue(quickBuildMatch.Success,
                "Could not locate BtnQuickBuild width in SquadHud.cs.");
            float quickBuildWidth;
            Assert.IsTrue(float.TryParse(
                quickBuildMatch.Groups[1].Value,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out quickBuildWidth),
                "Could not parse BtnQuickBuild width '" + quickBuildMatch.Groups[1].Value + "'.");
            Assert.GreaterOrEqual(quickBuildWidth, 104f,
                "SquadHud.cs BtnQuickBuild width (" + quickBuildWidth.ToString("F1", CultureInfo.InvariantCulture)
                + "f) must be >= 104f to prevent '[B] CONSTRUI / R' wrapping.");

            // 8. BaseBuildingMotionAndPileController.cs
            string oreCtrlSrc = ReadRequiredFile(Path.Combine(presentationRoot, "BaseBuildingMotionAndPileController.cs"));
            string oreCtrlCode = StripCSharpComments(oreCtrlSrc);
            StringAssert.Contains("Models/Props/ore_pile_unit", oreCtrlCode,
                "BaseBuildingMotionAndPileController.cs must load Models/Props/ore_pile_unit.");
            StringAssert.DoesNotContain("Models/ore_pile_unit", oreCtrlCode,
                "BaseBuildingMotionAndPileController.cs must not reference missing bare Models/ore_pile_unit.");
        }

        [Test]
        public void CombatBalance_HeroSurvivability_AndMeleeNoAirTarget()
        {
            PartyMemberSpec leaderSpec = PartyRosterCatalog.Get("party_leader");
            Assert.IsNotNull(leaderSpec, "PartyRosterCatalog must contain party_leader.");

            SquadHeroDef leader = SquadHeroFactory.BuildHero(
                "party_leader",
                "Ronan",
                "vanguarda",
                SquadFaction.Expedition,
                leaderSpec.IsRanged,
                leaderSpec.AttackRange,
                leaderSpec.BaseMaxHp,
                leaderSpec.BaseMaxMp,
                leaderSpec.WeaponDamage,
                leaderSpec.Str,
                leaderSpec.Defense,
                leaderSpec.WeaponDelay,
                leaderSpec.ModelResourcePath);
            Assert.IsNotNull(leader, "BuildHero returned null for party_leader.");
            Assert.IsNotNull(leader.Body, "party_leader Body must not be null.");
            Assert.GreaterOrEqual(leader.Body.MaxHp, 1000,
                "party_leader MaxHp must be >= 1000 for Conquest survivability.");
            Assert.Less(leader.Body.SpellResistanceFactor, 1.0f,
                "party_leader SpellResistanceFactor must be < 1.0f.");

            Assert.IsFalse(leader.Body.IsRanged, "party_leader fixture must be melee.");
            Assert.AreEqual(
                SquadAltitudeLayer.None,
                leader.Body.ResolveDefaultTargetLayers() & SquadAltitudeLayer.Air,
                "Melee hero must NOT target SquadAltitudeLayer.Air.");

            SquadHeroDef rangedHero = SquadHeroFactory.BuildHero(
                "party_rhea",
                "Rhea",
                "artilheira",
                SquadFaction.Expedition,
                true,
                10f,
                1500,
                600,
                140,
                100,
                700,
                220,
                "Models/Characters/Hero_Female_Base");
            Assert.GreaterOrEqual(rangedHero.Body.AttackRange, 4.0f,
                "Ranged hero AttackRange must be >= 4.0f.");
            Assert.AreNotEqual(
                SquadAltitudeLayer.None,
                rangedHero.Body.ResolveDefaultTargetLayers() & SquadAltitudeLayer.Air,
                "Ranged hero MUST target SquadAltitudeLayer.Air.");

            var threat = new SquadEntity
            {
                Id = 2,
                Kind = SquadEntityKind.Unit,
                Faction = SquadFaction.Void,
                Pos = new Vec2(11.8f, 10f),
                Radius = 0.5f,
                Hp = 300f,
                MaxHp = 300f,
                Unit = new SquadUnitDef
                {
                    Id = "test_melee_threat",
                    Role = SquadUnitRole.Melee,
                    MaxHp = 300,
                    AttackRange = 1.8f,
                    ArmorType = SquadArmorType.Heavy,
                },
            };

            var shortRangeBruiser = new SquadEntity
            {
                Id = 1,
                Kind = SquadEntityKind.Unit,
                Faction = SquadFaction.Expedition,
                Pos = new Vec2(10f, 10f),
                Radius = 0.5f,
                Hp = 400f,
                MaxHp = 400f,
                AttackTimer = 0.8f,
                Unit = new SquadUnitDef
                {
                    Id = "test_32_bruiser",
                    Role = SquadUnitRole.Ranged,
                    MaxHp = 400,
                    AttackRange = 3.2f,
                    ArmorType = SquadArmorType.Light,
                    Tags = SquadUnitTags.LightTag,
                },
            };
            Assert.IsFalse(SquadUnitAutocastAi.ShouldKite(shortRangeBruiser, threat, out _),
                "ShouldKite must skip units with AttackRange <= 3.5f (3.2f melee bruiser/assassin).");

            shortRangeBruiser.Unit.AttackRange = 3.5f;
            Assert.IsFalse(SquadUnitAutocastAi.ShouldKite(shortRangeBruiser, threat, out _),
                "ShouldKite must skip units at exact boundary AttackRange == 3.5f.");

            shortRangeBruiser.Unit.AttackRange = 6.0f;
            Assert.IsTrue(SquadUnitAutocastAi.ShouldKite(shortRangeBruiser, threat, out Vec2 retreatDir),
                "ShouldKite must still kite for fragile ranged units with AttackRange > 3.5f.");
            Assert.Less(retreatDir.X, 0f, "Retreat direction must point away from the threat.");
        }
    }
}
