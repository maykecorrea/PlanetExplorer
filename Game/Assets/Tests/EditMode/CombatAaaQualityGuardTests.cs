using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode regression guards for Onda 1 AAA combat, VFX, audio, HUD, shader, and USS fixes.
    /// Zero engine or presentation compile dependencies so this suite runs directly inside PureCoreEditMode.dll.
    /// </summary>
    public sealed class CombatAaaQualityGuardTests
    {
        private static readonly string[] PolishUssFiles =
        {
            "Resources/UI/SaveLoadAlertModal.uss",
            "Resources/UI/CosmicNeon.uss",
            "Resources/UI/DreamSleepPrelude.uss",
            "Resources/UI/SpaceBlackHoleAndMagneticOverlay.uss",
            "Resources/UI/GemWorkshopSanctum.uss"
        };

        private static readonly string[] Phase7To9Folders =
        {
            "FendaDestrocos/FendaDestrocosRuntimeController.UnifiedHud.cs",
            "EclipsePerpetuo/EclipsePerpetuoRuntimeController.UnifiedHud.cs",
            "MarDeNevoa/MarDeNevoaRuntimeController.UnifiedHud.cs"
        };

        private static readonly string[] Phase7To10Folders =
        {
            "FendaDestrocos/FendaDestrocosRuntimeController.UnifiedHud.cs",
            "EclipsePerpetuo/EclipsePerpetuoRuntimeController.UnifiedHud.cs",
            "MarDeNevoa/MarDeNevoaRuntimeController.UnifiedHud.cs",
            "CoracaoAnu/CoracaoAnuRuntimeController.UnifiedHud.cs"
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

        private static string ReadAssetText(string relativeFromAssets)
        {
            string fullPath = Path.Combine(ResolveGameAssetsRoot(), relativeFromAssets.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(fullPath), $"Required asset file missing: {relativeFromAssets} ({fullPath}).");
            return File.ReadAllText(fullPath, Encoding.UTF8);
        }

        /// <summary>
        /// Strips // line comments and /* ... */ block comments while preserving string/char literals and line breaks.
        /// </summary>
        private static string StripCStyleComments(string src)
        {
            var sb = new StringBuilder(src.Length);
            int i = 0;
            int n = src.Length;
            while (i < n)
            {
                char c = src[i];
                char next = i + 1 < n ? src[i + 1] : '\0';

                // Line comment
                if (c == '/' && next == '/')
                {
                    i += 2;
                    while (i < n && src[i] != '\n') i++;
                    continue;
                }

                // Block comment
                if (c == '/' && next == '*')
                {
                    i += 2;
                    while (i + 1 < n && !(src[i] == '*' && src[i + 1] == '/'))
                    {
                        if (src[i] == '\n') sb.Append('\n');
                        i++;
                    }
                    i += 2;
                    continue;
                }

                // Char literal
                if (c == '\'')
                {
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        sb.Append(src[i]);
                        if (src[i] == '\\' && i + 1 < n)
                        {
                            i++;
                            sb.Append(src[i]);
                        }
                        else if (src[i] == '\'')
                        {
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }

                // Verbatim or regular string literal
                if (c == '"')
                {
                    bool isVerbatim = (i >= 1 && src[i - 1] == '@')
                        || (i >= 2 && ((src[i - 2] == '@' && src[i - 1] == '$') || (src[i - 2] == '$' && src[i - 1] == '@')));
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        char sc = src[i];
                        sb.Append(sc);
                        if (isVerbatim)
                        {
                            if (sc == '"' && i + 1 < n && src[i + 1] == '"')
                            {
                                i++;
                                sb.Append(src[i]);
                                i++;
                                continue;
                            }
                            if (sc == '"')
                            {
                                i++;
                                break;
                            }
                        }
                        else
                        {
                            if (sc == '\\' && i + 1 < n)
                            {
                                i++;
                                sb.Append(src[i]);
                                i++;
                                continue;
                            }
                            if (sc == '"')
                            {
                                i++;
                                break;
                            }
                        }
                        i++;
                    }
                    continue;
                }

                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        private static string StripUssComments(string src)
        {
            return Regex.Replace(
                src,
                @"/\*[\s\S]*?\*/",
                m => new string('\n', m.Value.Split('\n').Length - 1));
        }

        private static string ExtractMethodBody(string code, string signaturePattern, string label)
        {
            Match m = Regex.Match(code, signaturePattern, RegexOptions.Multiline);
            Assert.IsTrue(m.Success, $"Could not locate method matching '{signaturePattern}' in {label}.");

            int braceStart = code.IndexOf('{', m.Index + m.Length);
            Assert.GreaterOrEqual(braceStart, 0, $"Missing opening brace for method '{signaturePattern}' in {label}.");

            int depth = 0;
            bool inStr = false;
            bool inChar = false;
            bool isVerbatim = false;
            for (int i = braceStart; i < code.Length; i++)
            {
                char c = code[i];
                if (inStr)
                {
                    if (isVerbatim)
                    {
                        if (c == '"' && i + 1 < code.Length && code[i + 1] == '"') { i++; continue; }
                        if (c == '"') inStr = false;
                    }
                    else
                    {
                        if (c == '\\') { i++; continue; }
                        if (c == '"') inStr = false;
                    }
                    continue;
                }
                if (inChar)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '\'') inChar = false;
                    continue;
                }
                if (c == '"')
                {
                    isVerbatim = (i >= 1 && code[i - 1] == '@')
                        || (i >= 2 && ((code[i - 2] == '@' && code[i - 1] == '$') || (code[i - 2] == '$' && code[i - 1] == '@')));
                    inStr = true;
                    continue;
                }
                if (c == '\'')
                {
                    inChar = true;
                    continue;
                }
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return code.Substring(braceStart, i - braceStart + 1);
                }
            }

            Assert.Fail($"Unbalanced braces while extracting method '{signaturePattern}' in {label}.");
            return string.Empty;
        }

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        private static void AssertBalancedBraces(string strippedCode, string fileLabel)
        {
            int depth = 0;
            bool inStr = false;
            char quote = '"';
            for (int i = 0; i < strippedCode.Length; i++)
            {
                char c = strippedCode[i];
                if (inStr)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == quote) inStr = false;
                    continue;
                }
                if (c == '"' || c == '\'')
                {
                    inStr = true;
                    quote = c;
                    continue;
                }
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    Assert.GreaterOrEqual(depth, 0, $"{fileLabel} has an unmatched closing brace '}}'.");
                }
            }
            Assert.AreEqual(0, depth, $"{fileLabel} has unbalanced braces (final depth {depth}).");
        }

        private static float ParsePx(string token, string context)
        {
            Match m = Regex.Match(token.Trim(), @"^(-?[0-9]+(?:\.[0-9]+)?)px$");
            if (token.Trim() == "0") return 0f;
            Assert.IsTrue(m.Success, $"Expected px measurement in {context}, found '{token}'.");
            return float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        // 1. CombatCameraFeel.cs & HD2DCameraRig.cs
        [Test]
        public void CameraFeelAndRig_GuardShakeDurationAndUnifyHitStop()
        {
            string feelCode = StripCStyleComments(ReadAssetText("Scripts/Presentation/CombatCameraFeel.cs"));
            string rigCode = StripCStyleComments(ReadAssetText("Scripts/Presentation/HD2DCameraRig.cs"));

            string feelShake = ExtractMethodBody(feelCode, @"\bvoid\s+TriggerShake\s*\([^)]*\)", "CombatCameraFeel.cs");
            bool feelGuardsDuration = feelShake.Contains("Mathf.Max(_shakeDuration", StringComparison.Ordinal)
                || feelShake.Contains("_shakeRemaining <= 0", StringComparison.Ordinal);
            Assert.IsTrue(feelGuardsDuration,
                "CombatCameraFeel.TriggerShake must guard _shakeDuration so a shorter hit cannot shrink an active shake and spike decay > 1f.");

            string feelOffset = ExtractMethodBody(feelCode, @"\bVector3\s+CurrentShakeOffset\s*\([^)]*\)", "CombatCameraFeel.cs");
            Assert.IsTrue(Regex.IsMatch(feelOffset, @"Mathf\.Clamp01\s*\(\s*_shakeRemaining\s*/"),
                "CombatCameraFeel.CurrentShakeOffset must clamp shake decay with Mathf.Clamp01(_shakeRemaining / ...).");

            string rigShake = ExtractMethodBody(rigCode, @"\bvoid\s+TriggerMicroShake\s*\([^)]*\)", "HD2DCameraRig.cs");
            bool rigGuardsDuration = rigShake.Contains("Mathf.Max(_shakeDuration", StringComparison.Ordinal)
                || rigShake.Contains("_shakeRemaining <= 0", StringComparison.Ordinal);
            Assert.IsTrue(rigGuardsDuration,
                "HD2DCameraRig.TriggerMicroShake must guard _shakeDuration so overlapping shakes never shrink duration.");

            Assert.IsTrue(Regex.IsMatch(rigCode, @"Mathf\.Clamp01\s*\(\s*\(?\s*_shakeRemaining\s*/"),
                "HD2DCameraRig shake decay must be clamped via Mathf.Clamp01(_shakeRemaining / ...).");

            string rigHitStop = ExtractMethodBody(rigCode, @"\bvoid\s+TriggerHitStop\s*\([^)]*\)", "HD2DCameraRig.cs");
            StringAssert.Contains("CombatCameraFeel.TriggerHitStop(", rigHitStop,
                "HD2DCameraRig.TriggerHitStop must delegate to CombatCameraFeel.TriggerHitStop to prevent dual Time.timeScale races.");
            Assert.IsFalse(Regex.IsMatch(rigHitStop, @"\bTime\.timeScale\s*="),
                "HD2DCameraRig.TriggerHitStop must not mutate Time.timeScale directly.");
            Assert.IsFalse(rigHitStop.Contains("_timeScaleBeforeHitStop =", StringComparison.Ordinal),
                "HD2DCameraRig.TriggerHitStop must not snapshot _timeScaleBeforeHitStop independently of CombatCameraFeel.");
        }

        // 2. WeaponBasicProjectileVfx.cs
        [Test]
        public void WeaponBasicProjectileVfx_UsesPropertyBlockCachedMaterialsAndLightPool()
        {
            string code = StripCStyleComments(ReadAssetText("Scripts/Presentation/Vfx/WeaponBasicProjectileVfx.cs"));

            StringAssert.Contains("MaterialPropertyBlock", code,
                "WeaponBasicProjectileVfx must tint projectile instances via MaterialPropertyBlock.");
            StringAssert.Contains("VfxDynamicLightPool", code,
                "WeaponBasicProjectileVfx must allocate muzzle/impact flash lights via VfxDynamicLightPool.");
            Assert.IsFalse(Regex.IsMatch(code, @"AddComponent\s*<\s*Light\s*>\s*\("),
                "WeaponBasicProjectileVfx must not spawn unbudgeted AddComponent<Light>() per projectile.");

            Assert.IsTrue(Regex.IsMatch(code, @"\bstatic\s+Shader\s+\w+"),
                "WeaponBasicProjectileVfx must cache Shader.Find lookups in static Shader fields.");
            Assert.IsTrue(Regex.IsMatch(code, @"\bstatic\s+(?:readonly\s+)?(?:Material\s+\w+|Dictionary<[^>]*\bMaterial\s*>)"),
                "WeaponBasicProjectileVfx must cache shared Material instances statically instead of leaking per-shot materials.");

            string[] legacyHelpers = { "CreateAdditiveHdrMaterial", "CreateLitMetallicMaterial" };
            foreach (string helper in legacyHelpers)
            {
                if (!Regex.IsMatch(code, $@"\bMaterial\s+{helper}\s*\("))
                    continue;
                string body = ExtractMethodBody(code, $@"\bMaterial\s+{helper}\s*\([^)]*\)", $"WeaponBasicProjectileVfx.{helper}");
                Assert.IsFalse(Regex.IsMatch(body, @"Shader\.Find\s*\("),
                    $"WeaponBasicProjectileVfx.{helper} must not invoke Shader.Find() on every shot.");
                if (Regex.IsMatch(body, @"\bnew\s+Material\s*\("))
                {
                    bool hasCacheCheck = body.Contains("TryGetValue", StringComparison.Ordinal)
                        || Regex.IsMatch(body, @"\bif\s*\([^)]*(?:cache|Cache|BaseMat|SharedMat|Material\s*==\s*null)");
                    Assert.IsTrue(hasCacheCheck,
                        $"WeaponBasicProjectileVfx.{helper} allocates 'new Material(' without a cache lookup guard.");
                }
            }
        }

        // 3. FloatingDamageNumberSystem.cs
        [Test]
        public void FloatingDamageNumberSystem_ExcludesIncomingEnemyCritFromBannerAndUsesUnscaledDeltaTime()
        {
            string code = StripCStyleComments(ReadAssetText("Scripts/Presentation/FloatingDamageNumberSystem.cs"));

            Match bannerMatch = Regex.Match(code, @"CriticalHitImpactBannerOverlay\.TriggerCritical\s*\(");
            Assert.IsTrue(bannerMatch.Success,
                "FloatingDamageNumberSystem should still trigger CriticalHitImpactBannerOverlay for player crits.");

            int sliceStart = Math.Max(0, bannerMatch.Index - 500);
            string bannerGuardWindow = code.Substring(sliceStart, bannerMatch.Index - sliceStart);
            int lastIfIdx = bannerGuardWindow.LastIndexOf("if", StringComparison.Ordinal);
            Assert.GreaterOrEqual(lastIfIdx, 0,
                "Could not locate enclosing 'if' guard before CriticalHitImpactBannerOverlay.TriggerCritical.");
            string guardSnippet = bannerGuardWindow.Substring(lastIfIdx);
            Assert.IsTrue(
                guardSnippet.Contains("IncomingEnemyCrit", StringComparison.Ordinal)
                && (guardSnippet.Contains("!=", StringComparison.Ordinal) || guardSnippet.Contains("!", StringComparison.Ordinal)),
                "FloatingDamageNumberSystem must exclude DamagePopupKind.IncomingEnemyCrit from triggering the celebratory crit banner.");

            Assert.IsFalse(Regex.IsMatch(code, @"StepSimulation\s*\(\s*Time\.deltaTime\s*\)"),
                "FloatingDamageNumberSystem must not step popup simulation with scaled Time.deltaTime.");
            Assert.IsTrue(Regex.IsMatch(code, @"StepSimulation\s*\([^)]*unscaledDeltaTime"),
                "FloatingDamageNumberSystem must step popup animation using Time.unscaledDeltaTime so popups remain crisp during hit-stop.");
        }

        // 4. MonsterSpellVfxAndTelegraphController.cs
        [Test]
        public void MonsterSpellVfxAndTelegraphController_FrontalConeUsesDirectionalLookRotation()
        {
            string code = StripCStyleComments(ReadAssetText("Scripts/Presentation/MonsterSpellVfxAndTelegraphController.cs"));

            // Exclude any projectile runner class at the bottom so projectile homing LookRotation cannot satisfy telegraph cone check.
            Match projClass = Regex.Match(code, @"\bclass\s+\w*Projectile\w*Runner\b");
            string telegraphAndControllerCode = projClass.Success ? code.Substring(0, projClass.Index) : code;

            Assert.IsTrue(telegraphAndControllerCode.Contains("MonsterSkillTargetKind.FrontalCone", StringComparison.Ordinal),
                "MonsterSpellVfxAndTelegraphController must explicitly handle MonsterSkillTargetKind.FrontalCone.");

            Match teleStart = Regex.Match(telegraphAndControllerCode, @"if\s*\(\s*ev\.IsTelegraphStart\s*\)");
            Assert.IsTrue(teleStart.Success, "Could not locate ev.IsTelegraphStart branch in MonsterSpellVfxAndTelegraphController.");
            int teleWindowLen = Math.Min(1600, telegraphAndControllerCode.Length - teleStart.Index);
            string teleBranch = telegraphAndControllerCode.Substring(teleStart.Index, teleWindowLen);
            StringAssert.Contains("FrontalCone", teleBranch,
                "ev.IsTelegraphStart must branch on FrontalCone instead of drawing a generic target ring.");

            Assert.IsTrue(telegraphAndControllerCode.Contains("Quaternion.LookRotation(", StringComparison.Ordinal),
                "MonsterSpellVfxAndTelegraphController telegraph/cone path must orient FrontalCone telegraphs using Quaternion.LookRotation.");
        }

        // 5. WeaponComboClipMotionExtras.cs (parsed purely as text so zero Presentation compile ref is required)
        [Test]
        public void WeaponComboClipMotionExtras_GenderImpactRatiosStayBalanced()
        {
            string src = StripCStyleComments(ReadAssetText("Scripts/Presentation/WeaponComboClipMotionExtras.cs"));
            var rx = new Regex(
                "\"(?<name>[^\"]+)\"\\s*,\\s*new\\s+ClipMotionData\\s*\\(\\s*" +
                "(?<len>[0-9]+(?:\\.[0-9]+)?)f\\s*,\\s*" +
                "(?<stride>-?[0-9]+(?:\\.[0-9]+)?)f\\s*,\\s*" +
                "(?<left>-?[0-9]+(?:\\.[0-9]+)?)f\\s*,\\s*" +
                "(?<windup>[0-9]+(?:\\.[0-9]+)?)f\\s*,\\s*" +
                "(?<impact>[0-9]+(?:\\.[0-9]+)?)f\\s*,\\s*" +
                "(?<recovery>[0-9]+(?:\\.[0-9]+)?)f\\s*,",
                RegexOptions.Compiled);

            var impacts = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in rx.Matches(src))
            {
                string name = m.Groups["name"].Value;
                float impact = float.Parse(m.Groups["impact"].Value, CultureInfo.InvariantCulture);
                Assert.Greater(impact, 0f, $"Impact time must be > 0 for clip '{name}'.");
                impacts[name] = impact;
            }

            void AssertPairRatio(string baseName, float maxRatio)
            {
                string mKey = baseName + "_M";
                string fKey = baseName + "_F";
                Assert.IsTrue(impacts.TryGetValue(mKey, out float mImpact), $"Missing clip entry '{mKey}' in WeaponComboClipMotionExtras.cs.");
                Assert.IsTrue(impacts.TryGetValue(fKey, out float fImpact), $"Missing clip entry '{fKey}' in WeaponComboClipMotionExtras.cs.");
                float ratio = Math.Max(mImpact, fImpact) / Math.Max(0.0001f, Math.Min(mImpact, fImpact));
                Assert.LessOrEqual(ratio, maxRatio,
                    $"M/F impact ratio too high for '{baseName}': _M={mImpact.ToString(CultureInfo.InvariantCulture)} vs _F={fImpact.ToString(CultureInfo.InvariantCulture)} (ratio={ratio.ToString("F2", CultureInfo.InvariantCulture)} > {maxRatio.ToString("F2", CultureInfo.InvariantCulture)}).");
            }

            AssertPairRatio("WeaponAnim_Rapier_LungeRiposte4", 1.6f);
            AssertPairRatio("WeaponAnim_WarFans_TwinFan2", 1.6f);

            int checkedPairs = 0;
            foreach (string key in impacts.Keys)
            {
                if (!key.EndsWith("_M", StringComparison.OrdinalIgnoreCase)) continue;
                string baseName = key.Substring(0, key.Length - 2);
                if (!impacts.ContainsKey(baseName + "_F")) continue;
                AssertPairRatio(baseName, 1.6f);
                checkedPairs++;
            }
            Assert.GreaterOrEqual(checkedPairs, 20,
                $"Expected to validate at least 20 _M/_F clip pairs in WeaponComboClipMotionExtras.cs, found {checkedPairs}.");
        }

        // 6. BgmMusicPlayerOverlay.cs
        [Test]
        public void BgmMusicPlayerOverlay_ChecksIsUnifiedBottomDockedInUpdateRightDockClearance()
        {
            string code = StripCStyleComments(ReadAssetText("Scripts/Presentation/UI/BgmMusicPlayerOverlay.cs"));
            string body = ExtractMethodBody(code, @"\bvoid\s+UpdateRightDockClearance\s*\([^)]*\)", "BgmMusicPlayerOverlay.cs");
            StringAssert.Contains("IsUnifiedBottomDocked", body,
                "BgmMusicPlayerOverlay.UpdateRightDockClearance must check IsUnifiedBottomDocked to prevent the -126px dock offset bug.");
        }

        // 7. PlayerCastBarHud.cs
        [Test]
        public void PlayerCastBarHud_DefaultOffsetAboveDockClearsCenterLightningRift()
        {
            string code = StripCStyleComments(ReadAssetText("Scripts/Presentation/UI/PlayerCastBarHud.cs"));
            Match m = Regex.Match(code, @"const\s+float\s+DefaultOffsetAboveDockY\s*=\s*([0-9]+(?:\.[0-9]+)?)f\s*;");
            Assert.IsTrue(m.Success, "Could not parse DefaultOffsetAboveDockY constant in PlayerCastBarHud.cs.");
            float offsetY = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.GreaterOrEqual(offsetY, 44f,
                $"PlayerCastBarHud.DefaultOffsetAboveDockY must be >= 44f to clear CenterLightningRift (found {offsetY.ToString(CultureInfo.InvariantCulture)}f).");
        }

        // 8. GameSettingsManager.cs
        [Test]
        public void GameSettingsManager_ExcludesMysticVoiceAndAmbFromApplyAudio()
        {
            string code = StripCStyleComments(ReadAssetText("Scripts/Presentation/GameSettingsManager.cs"));
            string body = ExtractMethodBody(code, @"\bvoid\s+ApplyAudio\s*\([^)]*\)", "GameSettingsManager.cs");
            StringAssert.Contains("\"MysticVoice_\"", body,
                "GameSettingsManager.ApplyAudio must exclude MysticVoice_ audio sources from global volume clobber.");
            StringAssert.Contains("\"MysticAmb_\"", body,
                "GameSettingsManager.ApplyAudio must exclude MysticAmb_ audio sources from global volume clobber.");
        }

        // 9. GameAudioManager.cs
        [Test]
        public void GameAudioManager_UsesEqualPowerCrossfade()
        {
            string code = StripCStyleComments(ReadAssetText("Scripts/Presentation/Audio/GameAudioManager.cs"));
            string syncBody = ExtractMethodBody(code, @"\bvoid\s+SyncVolumes\s*\([^)]*\)", "GameAudioManager.cs");

            // Include any small helper in the same class if equal-power math was extracted out of SyncVolumes.
            string combined = syncBody;
            foreach (Match hm in Regex.Matches(code, @"\bfloat\s+(?:Compute|Evaluate|Get)\w*(?:Crossfade|Fade|Gain)\w*\s*\([^)]*\)"))
            {
                combined += "\n" + ExtractMethodBody(code, Regex.Escape(hm.Value), "GameAudioManager.cs");
            }

            StringAssert.Contains("Mathf.Sin(", combined,
                "GameAudioManager crossfade must use Mathf.Sin(...) for equal-power gain curves.");
            StringAssert.Contains("Mathf.Cos(", combined,
                "GameAudioManager crossfade must use Mathf.Cos(...) for equal-power gain curves.");
        }

        // 10. VFX_GroundRuneDecal.shader & VFX_ShockwaveRing.shader
        [Test]
        public void VfxGroundRuneAndShockwaveShaders_NormalizeDissolveSampleAlphaAndUseDeterministicQueues()
        {
            var expectations = new (string Path, string ExpectedQueue)[]
            {
                ("Resources/Shaders/VFX/VFX_GroundRuneDecal.shader", "Transparent-10"),
                ("Resources/Shaders/VFX/VFX_ShockwaveRing.shader", "Transparent+40")
            };

            foreach (var (path, expectedQueue) in expectations)
            {
                string code = StripCStyleComments(ReadAssetText(path));
                AssertBalancedBraces(code, path);

                Assert.IsFalse(Regex.IsMatch(code, @"smoothstep\s*\(\s*(?:_Dissolve|dissolveClamped)\s*-"),
                    $"{path} must not use unscaled smoothstep(_Dissolve - ...) because dissolve never reaches 0 at _Dissolve = 1.0.");
                Match dissolveScaleMatch = Regex.Match(code, @"\b(?:_Dissolve|dissolveClamped)\s*\*\s*\(");
                Assert.IsTrue(dissolveScaleMatch.Success,
                    $"{path} must scale _Dissolve threshold cleanly (e.g. dissolveClamped * (1.0h + soft * 2.0h) - soft) so _Dissolve = 1.0 reaches 0.");
                if (dissolveScaleMatch.Value.StartsWith("dissolveClamped", StringComparison.Ordinal))
                {
                    Assert.IsTrue(
                        Regex.IsMatch(code, @"\bdissolveClamped\s*=\s*saturate\s*\(\s*_Dissolve\s*\)"),
                        $"{path} must assign dissolveClamped = saturate(_Dissolve) before scaling it.");
                }

                bool samplesAlpha = Regex.IsMatch(code, @"SAMPLE_TEXTURE2D\s*\(\s*_MainTex\b[^;]*\.a\b")
                    || Regex.IsMatch(code, @"\.\s*r\s*\*\s*[A-Za-z_]\w*\.a\b")
                    || Regex.IsMatch(code, @"[A-Za-z_]\w*\.a\s*\*\s*[A-Za-z_]\w*\.r\b");
                Assert.IsTrue(samplesAlpha,
                    $"{path} must sample and multiply _MainTex alpha (.a) to prevent opaque-corner quad boxes.");

                Assert.IsTrue(
                    Regex.IsMatch(code, $"\"Queue\"\\s*=\\s*\"{Regex.Escape(expectedQueue)}\""),
                    $"{path} must declare deterministic render queue tag \"Queue\" = \"{expectedQueue}\".");
            }
        }

        // 11. SkillTreeConstellation.uss
        [Test]
        public void SkillTreeConstellationUss_BranchBannerHorizontalPaddingPreventsCollapse()
        {
            string uss = StripUssComments(ReadAssetText("Resources/UI/SkillTreeConstellation.uss"));
            MatchCollection matches = Regex.Matches(uss, @"\.pd-st-branch-banner\s*\{([^}]*)\}", RegexOptions.Singleline);
            Assert.GreaterOrEqual(matches.Count, 1,
                "Could not find .pd-st-branch-banner rule block in SkillTreeConstellation.uss.");

            bool sawHorizontalPadding = false;
            foreach (Match m in matches)
            {
                string body = m.Groups[1].Value;

                Match leftM = Regex.Match(body, @"padding-left\s*:\s*([^;]+);");
                if (leftM.Success)
                {
                    sawHorizontalPadding = true;
                    float leftPx = ParsePx(leftM.Groups[1].Value, "SkillTreeConstellation.uss .pd-st-branch-banner padding-left");
                    Assert.LessOrEqual(leftPx, 40f,
                        $".pd-st-branch-banner padding-left must be <= 40px to prevent title collapse (found {leftPx.ToString(CultureInfo.InvariantCulture)}px).");
                }

                Match rightM = Regex.Match(body, @"padding-right\s*:\s*([^;]+);");
                if (rightM.Success)
                {
                    sawHorizontalPadding = true;
                    float rightPx = ParsePx(rightM.Groups[1].Value, "SkillTreeConstellation.uss .pd-st-branch-banner padding-right");
                    Assert.LessOrEqual(rightPx, 40f,
                        $".pd-st-branch-banner padding-right must be <= 40px to prevent title collapse (found {rightPx.ToString(CultureInfo.InvariantCulture)}px).");
                }

                Match shortM = Regex.Match(body, @"(?<![a-z-])padding\s*:\s*([^;]+);");
                if (shortM.Success)
                {
                    string[] parts = Regex.Split(shortM.Groups[1].Value.Trim(), @"\s+");
                    if (parts.Length >= 1 && parts.Length <= 4)
                    {
                        sawHorizontalPadding = true;
                        string rightTok = parts.Length == 1 ? parts[0] : parts[1];
                        string leftTok = parts.Length == 4 ? parts[3] : rightTok;
                        float rPx = ParsePx(rightTok, "SkillTreeConstellation.uss .pd-st-branch-banner padding (right)");
                        float lPx = ParsePx(leftTok, "SkillTreeConstellation.uss .pd-st-branch-banner padding (left)");
                        Assert.LessOrEqual(rPx, 40f,
                            $".pd-st-branch-banner shorthand right padding must be <= 40px (found {rPx.ToString(CultureInfo.InvariantCulture)}px).");
                        Assert.LessOrEqual(lPx, 40f,
                            $".pd-st-branch-banner shorthand left padding must be <= 40px (found {lPx.ToString(CultureInfo.InvariantCulture)}px).");
                    }
                }
            }

            Assert.IsTrue(sawHorizontalPadding,
                "Expected explicit horizontal padding declaration on .pd-st-branch-banner in SkillTreeConstellation.uss.");
        }

        // 12. Balanced braces + zero forbidden Unicode across polished USS files
        [Test]
        public void PolishUssFiles_HaveBalancedBracesAndZeroForbiddenUnicode()
        {
            var unicodeViolations = new List<string>();
            foreach (string relPath in PolishUssFiles)
            {
                string stripped = StripUssComments(ReadAssetText(relPath));
                AssertBalancedBraces(stripped, relPath);

                string[] lines = stripped.Split('\n');
                for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
                {
                    string line = lines[lineIdx];
                    for (int k = 0; k < line.Length; k++)
                    {
                        int cp = char.IsHighSurrogate(line, k) && k + 1 < line.Length && char.IsLowSurrogate(line, k + 1)
                            ? char.ConvertToUtf32(line, k++)
                            : line[k];
                        if (IsForbiddenIconCodePoint(cp))
                        {
                            unicodeViolations.Add($"{Path.GetFileName(relPath)}:{lineIdx + 1} U+{cp:X4}");
                            break;
                        }
                    }
                }
            }

            Assert.IsEmpty(unicodeViolations,
                "Forbidden emoji/icon Unicode glyphs found in USS files:\n" + string.Join("\n", unicodeViolations));
        }

        // 13. Phases 7-9 minimap markers & Phases 7-10 QuickSaveSessionOnly
        [Test]
        public void Phases7To10UnifiedHud_CollectMinimapMarkersAndUseQuickSaveSessionOnly()
        {
            foreach (string rel in Phase7To9Folders)
            {
                string code = StripCStyleComments(ReadAssetText("Scripts/Presentation/" + rel));
                StringAssert.Contains("CollectMinimapMarkers(", code,
                    $"{rel} must call CollectMinimapMarkers so monsters render on the minimap.");
            }

            foreach (string rel in Phase7To10Folders)
            {
                string code = StripCStyleComments(ReadAssetText("Scripts/Presentation/" + rel));
                StringAssert.Contains("QuickSaveSessionOnly", code,
                    $"{rel} must wire [F5] quickSave to QuickSaveSessionOnly instead of ActivateCheckpoint.");

                Match qsMatch = Regex.Match(code, @"quickSave\s*:\s*([^,\r\n;]+)");
                Assert.IsTrue(qsMatch.Success, $"Could not find 'quickSave:' argument wiring in {rel}.");
                int qsWindowLen = Math.Min(220, code.Length - qsMatch.Index);
                string qsSnippet = code.Substring(qsMatch.Index, qsWindowLen);
                int commaIdx = qsSnippet.IndexOf(',');
                if (commaIdx > 0) qsSnippet = qsSnippet.Substring(0, commaIdx);
                StringAssert.DoesNotContain("ActivateCheckpoint", qsSnippet,
                    $"{rel} must not invoke ActivateCheckpoint on [F5] quickSave.");
            }
        }

        // 14. Ban invalid Unity 6000.7 enum member HorizontalWrapMode.Truncate across all Scripts
        [Test]
        public void PresentationScripts_DoNotUseInvalidHorizontalWrapModeTruncate()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string scriptsRoot = Path.Combine(assetsRoot, "Scripts");
            Assert.IsTrue(Directory.Exists(scriptsRoot), $"Required scripts directory missing: {scriptsRoot}.");

            string[] csFiles = Directory.GetFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories);
            Array.Sort(csFiles, StringComparer.OrdinalIgnoreCase);
            Assert.Greater(csFiles.Length, 0, $"Expected .cs files under {scriptsRoot}.");

            var rx = new Regex(@"\bHorizontalWrapMode\s*\.\s*Truncate\b", RegexOptions.Compiled);
            var violations = new List<string>();
            foreach (string fullPath in csFiles)
            {
                string raw = File.ReadAllText(fullPath, Encoding.UTF8);
                if (raw.IndexOf("Truncate", StringComparison.Ordinal) < 0)
                    continue;

                string stripped = StripCStyleComments(raw);
                foreach (Match m in rx.Matches(stripped))
                {
                    int lineNumber = 1;
                    for (int idx = 0; idx < m.Index; idx++)
                    {
                        if (stripped[idx] == '\n') lineNumber++;
                    }
                    string rel = fullPath.Substring(assetsRoot.Length)
                        .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                        .Replace('\\', '/');
                    violations.Add($"{rel}:{lineNumber}");
                }
            }

            Assert.IsEmpty(violations,
                "Invalid HorizontalWrapMode.Truncate found (Unity 6000.7 defines only Wrap and Overflow):\n"
                + string.Join("\n", violations));
        }
    }
}
