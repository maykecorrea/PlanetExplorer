using System;

namespace PlanetDiscover.Core.Audio
{
    /// <summary>
    /// Mirrors an entry inside <c>Server/catalog/voice_lines_manifest.json</c> profiles array.
    /// JsonUtility-safe flat DTO with zero UnityEngine or Dictionary dependencies.
    /// </summary>
    [Serializable]
    public sealed class VoiceDubbingProfileEntry
    {
        public string key;
        public string characterId;
        public string name;
        public string gender;
        public string voiceId;
        public float stability;
        public float similarityBoost;
        public float style;
    }

    /// <summary>
    /// Localized spoken text across all 7 official Planet Discover languages.
    /// JsonUtility-safe flat DTO matching <c>line.text</c> in <c>voice_lines_manifest.json</c>.
    /// </summary>
    [Serializable]
    public sealed class VoiceDubbingLocalizedText
    {
        public string br;
        public string pt;
        public string en;
        public string fr;
        public string al;
        public string ch;
        public string ar;

        public string GetText(GameLanguage language)
        {
            return GetText(VoiceDubbingManifestCatalog.GetLanguageCode(language));
        }

        public string GetText(string langCodeOrSuffix)
        {
            string code = VoiceDubbingManifestCatalog.NormalizeLanguageCode(langCodeOrSuffix);
            switch (code)
            {
                case "br": return br ?? string.Empty;
                case "pt": return pt ?? string.Empty;
                case "en": return en ?? string.Empty;
                case "fr": return fr ?? string.Empty;
                case "al": return al ?? string.Empty;
                case "ch": return ch ?? string.Empty;
                case "ar": return ar ?? string.Empty;
                default: return string.Empty;
            }
        }

        public bool HasAllLanguages()
        {
            return !string.IsNullOrWhiteSpace(br)
                && !string.IsNullOrWhiteSpace(pt)
                && !string.IsNullOrWhiteSpace(en)
                && !string.IsNullOrWhiteSpace(fr)
                && !string.IsNullOrWhiteSpace(al)
                && !string.IsNullOrWhiteSpace(ch)
                && !string.IsNullOrWhiteSpace(ar);
        }
    }

    /// <summary>
    /// Mirrors a single campaign/cutscene line inside <c>Server/catalog/voice_lines_manifest.json</c>.
    /// </summary>
    [Serializable]
    public sealed class VoiceDubbingLineEntry
    {
        public string id;
        public string scene;
        public string speaker;
        public string profileId;
        public string outputStem;
        public int priority;
        public string sourceRef;
        public VoiceDubbingLocalizedText text;
    }

    /// <summary>
    /// Root DTO mirroring <c>Server/catalog/voice_lines_manifest.json</c> (schemaVersion 1).
    /// </summary>
    [Serializable]
    public sealed class VoiceDubbingManifest
    {
        public int schemaVersion;
        public string catalogId;
        public string description;
        public string outputDirectory;
        public string resourcesPrefix;
        public string defaultModelId;
        public string outputExtension;
        public string[] languages;
        public VoiceDubbingProfileEntry[] profiles;
        public VoiceDubbingLineEntry[] lines;
    }

    /// <summary>
    /// Pure C# Core contract mirroring <c>Server/catalog/voice_lines_manifest.json</c>
    /// and canonical <c>VoiceLineService</c> drop-in clip resolution (<c>Resources/Audio/Voices/</c>).
    /// </summary>
    public static class VoiceDubbingManifestCatalog
    {
        public const int SchemaVersion = 1;
        public const string ManifestRelativePath = "Server/catalog/voice_lines_manifest.json";
        public const string OutputDirectoryRelativePath = "Game/Assets/Resources/Audio/Voices";
        public const string ResourcesVoicesPrefix = "Audio/Voices/";
        public const string DefaultModelId = "eleven_multilingual_v2";
        public const string OutputExtension = ".mp3";
        public const int ExpectedLanguageCount = 7;
        public const int ExpectedProfileCount = 14;
        public const int PriorityLineCount = 28;
        public const int TotalPlannedClipCount = PriorityLineCount * ExpectedLanguageCount;

        private static readonly string[] SupportedLanguageCodes =
        {
            "br", "pt", "en", "fr", "al", "ch", "ar"
        };

        private static readonly string[] SupportedLanguageSuffixes =
        {
            "_br", "_pt", "_en", "_fr", "_al", "_ch", "_ar"
        };

        private static readonly string[] VerifiedVoiceProfileKeys =
        {
            "hero_captain",
            "hero_aria",
            "syraa_anu_ai",
            "syraa",
            "syron_anu_ai",
            "syron",
            "narrator",
            "marshal",
            "merchant",
            "enemy_boss",
            "valerius_korr",
            "hero_prince_anu",
            "hero_princess_anu",
            "cronicas_de_anu"
        };

        private static readonly string[] PriorityLineIds =
        {
            "vo_prologue_opening_cocoon",
            "vo_prologue_ring_awakening",
            "vo_prologue_pod_launch",
            "vo_aurelia_bridge_greeting",
            "vo_aurelia_gate_three_keys",
            "vo_aurelia_solar_oath",
            "vo_valerius_korr_khardun_challenge",
            "vo_valerius_korr_acid_river_clue",
            "vo_valerius_korr_iron_discipline",
            "vo_syron_orbital_scan",
            "vo_syron_ring_resonance",
            "vo_syron_beacon_ready",
            "vo_narrator_spiral_butterfly",
            "vo_narrator_gate_of_light",
            "vo_marshal_fleet_alert",
            "vo_marshal_extract_corridor",
            "vo_hero_prince_anu_accept_sword",
            "vo_hero_prince_anu_lead_frontier",
            "vo_hero_princess_anu_carry_light",
            "vo_hero_princess_anu_protect_crew",
            "vo_hero_captain_breach_order",
            "vo_hero_captain_hold_line",
            "vo_hero_aria_aether_barrier",
            "vo_hero_aria_bio_scan",
            "vo_merchant_forge_welcome",
            "vo_merchant_rare_relays",
            "vo_enemy_boss_malakor_threat",
            "vo_enemy_boss_abyss_awakens"
        };

        public static string[] GetSupportedLanguageCodes()
        {
            return (string[])SupportedLanguageCodes.Clone();
        }

        public static string[] GetSupportedLanguageSuffixes()
        {
            return (string[])SupportedLanguageSuffixes.Clone();
        }

        public static string[] GetVerifiedVoiceProfileKeys()
        {
            return (string[])VerifiedVoiceProfileKeys.Clone();
        }

        public static string[] GetPriorityLineIds()
        {
            return (string[])PriorityLineIds.Clone();
        }

        public static string GetLanguageCode(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "br";
                case GameLanguage.PT: return "pt";
                case GameLanguage.EN: return "en";
                case GameLanguage.FR: return "fr";
                case GameLanguage.AL: return "al";
                case GameLanguage.CH: return "ch";
                case GameLanguage.AR: return "ar";
                default: return "en";
            }
        }

        public static string GetLanguageSuffix(GameLanguage language)
        {
            return "_" + GetLanguageCode(language);
        }

        public static string NormalizeLanguageCode(string langCodeOrSuffix)
        {
            if (string.IsNullOrWhiteSpace(langCodeOrSuffix)) return string.Empty;
            string s = langCodeOrSuffix.Trim().ToLowerInvariant();
            if (s.StartsWith("_", StringComparison.Ordinal))
                s = s.Substring(1);
            for (int i = 0; i < SupportedLanguageCodes.Length; i++)
            {
                if (string.Equals(SupportedLanguageCodes[i], s, StringComparison.Ordinal))
                    return SupportedLanguageCodes[i];
            }
            return string.Empty;
        }

        public static string NormalizeLanguageSuffix(string langCodeOrSuffix)
        {
            string code = NormalizeLanguageCode(langCodeOrSuffix);
            return string.IsNullOrEmpty(code) ? string.Empty : "_" + code;
        }

        public static bool IsSupportedLanguageSuffix(string langSuffix)
        {
            if (string.IsNullOrWhiteSpace(langSuffix)) return false;
            string trimmed = langSuffix.Trim().ToLowerInvariant();
            for (int i = 0; i < SupportedLanguageSuffixes.Length; i++)
            {
                if (string.Equals(SupportedLanguageSuffixes[i], trimmed, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        public static bool IsVerifiedVoiceProfileKey(string profileKey)
        {
            if (string.IsNullOrWhiteSpace(profileKey)) return false;
            string trimmed = profileKey.Trim();
            for (int i = 0; i < VerifiedVoiceProfileKeys.Length; i++)
            {
                if (string.Equals(VerifiedVoiceProfileKeys[i], trimmed, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        public static bool IsValidIdentifier(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_';
                if (!ok) return false;
            }
            return true;
        }

        public static bool IsValidOutputStem(string outputStem)
        {
            if (string.IsNullOrEmpty(outputStem)) return false;
            if (!outputStem.StartsWith("vo_", StringComparison.Ordinal)) return false;
            if (outputStem.Length <= 3) return false;
            return IsValidIdentifier(outputStem);
        }

        public static string BuildOutputStem(string scene, string lineId)
        {
            if (string.IsNullOrWhiteSpace(scene))
                throw new ArgumentException("Scene identifier is required.", nameof(scene));
            if (string.IsNullOrWhiteSpace(lineId))
                throw new ArgumentException("Line identifier is required.", nameof(lineId));
            string normScene = scene.Trim().ToLowerInvariant();
            string normId = lineId.Trim().ToLowerInvariant();
            if (!IsValidIdentifier(normScene))
                throw new ArgumentException("Scene identifier must match [a-z0-9_]+.", nameof(scene));
            if (!IsValidIdentifier(normId))
                throw new ArgumentException("Line identifier must match [a-z0-9_]+.", nameof(lineId));
            return "vo_" + normScene + "_" + normId;
        }

        /// <summary>
        /// Builds the exact Unity <c>Resources.Load&lt;AudioClip&gt;</c> path matching <c>VoiceLineService.cs</c>:
        /// <c>Audio/Voices/&lt;outputStem&gt;_&lt;lang&gt;</c> (without file extension).
        /// Accepts either bare codes (<c>"br"</c>) or underscore suffixes (<c>"_br"</c>).
        /// </summary>
        public static string BuildResourcePath(string outputStem, string langSuffix)
        {
            string resourcePath;
            string error;
            if (!TryResolveVoiceServiceResourcePath(outputStem, langSuffix, out resourcePath, out error))
                throw new ArgumentException(error);
            return resourcePath;
        }

        public static string BuildResourcePath(string outputStem, GameLanguage language)
        {
            return BuildResourcePath(outputStem, GetLanguageSuffix(language));
        }

        public static string BuildOutputFileRelativePath(string outputStem, string langSuffix)
        {
            string resourcePath = BuildResourcePath(outputStem, langSuffix);
            string clipKey = resourcePath.Substring(ResourcesVoicesPrefix.Length);
            return OutputDirectoryRelativePath + "/" + clipKey + OutputExtension;
        }

        /// <summary>
        /// Validates that <paramref name="outputStem"/> and <paramref name="langSuffix"/> resolve cleanly
        /// to the exact <c>Resources/Audio/Voices/</c> key format consumed by <c>VoiceLineService.LoadDropInVoiceClip</c>.
        /// </summary>
        public static bool TryResolveVoiceServiceResourcePath(
            string outputStem,
            string langSuffix,
            out string resourcePath,
            out string error)
        {
            resourcePath = string.Empty;
            error = string.Empty;

            if (string.IsNullOrWhiteSpace(outputStem))
            {
                error = "outputStem is required.";
                return false;
            }

            string stem = outputStem.Trim();
            if (stem.IndexOf('/') >= 0 || stem.IndexOf('\\') >= 0 || stem.IndexOf("..", StringComparison.Ordinal) >= 0)
            {
                error = "outputStem must not contain path separators or traversal tokens.";
                return false;
            }
            if (stem.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)
                || stem.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase)
                || stem.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
            {
                error = "outputStem must not include a file extension.";
                return false;
            }
            if (!IsValidOutputStem(stem))
            {
                error = "outputStem must match vo_[a-z0-9_]+.";
                return false;
            }

            string suffix = NormalizeLanguageSuffix(langSuffix);
            if (string.IsNullOrEmpty(suffix))
            {
                error = "Unsupported language suffix; expected one of _br, _pt, _en, _fr, _al, _ch, _ar.";
                return false;
            }

            string resolvedKey = stem.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
                ? stem
                : stem + suffix;
            resourcePath = ResourcesVoicesPrefix + resolvedKey;
            return true;
        }

        public static bool ValidateVoiceServicePath(string resourcePath)
        {
            if (string.IsNullOrWhiteSpace(resourcePath)) return false;
            if (!resourcePath.StartsWith(ResourcesVoicesPrefix, StringComparison.Ordinal)) return false;
            if (resourcePath.IndexOf('\\') >= 0 || resourcePath.IndexOf("..", StringComparison.Ordinal) >= 0) return false;
            if (resourcePath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)
                || resourcePath.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase)
                || resourcePath.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
                return false;

            string clipKey = resourcePath.Substring(ResourcesVoicesPrefix.Length);
            if (string.IsNullOrEmpty(clipKey) || clipKey.IndexOf('/') >= 0) return false;
            if (!IsValidOutputStem(clipKey)) return false;

            for (int i = 0; i < SupportedLanguageSuffixes.Length; i++)
            {
                string suffix = SupportedLanguageSuffixes[i];
                if (clipKey.EndsWith(suffix, StringComparison.Ordinal) && clipKey.Length > suffix.Length + 3)
                    return true;
            }
            return false;
        }

        public static bool ValidateManifest(VoiceDubbingManifest manifest, out string[] errors)
        {
            string[] buffer = new string[64];
            int errorCount = 0;

            void AddError(string msg)
            {
                if (errorCount == buffer.Length)
                {
                    string[] bigger = new string[buffer.Length * 2];
                    Array.Copy(buffer, bigger, buffer.Length);
                    buffer = bigger;
                }
                buffer[errorCount++] = msg;
            }

            if (manifest == null)
            {
                errors = new[] { "Manifest instance is null." };
                return false;
            }

            if (manifest.schemaVersion != SchemaVersion)
                AddError("schemaVersion must equal " + SchemaVersion + ".");
            if (!string.Equals(manifest.resourcesPrefix, ResourcesVoicesPrefix, StringComparison.Ordinal))
                AddError("resourcesPrefix must equal " + ResourcesVoicesPrefix + ".");
            if (!string.Equals(manifest.outputExtension, OutputExtension, StringComparison.Ordinal))
                AddError("outputExtension must equal " + OutputExtension + ".");

            if (manifest.languages == null || manifest.languages.Length != SupportedLanguageCodes.Length)
            {
                AddError("languages must contain all " + ExpectedLanguageCount + " official codes.");
            }
            else
            {
                for (int i = 0; i < SupportedLanguageCodes.Length; i++)
                {
                    if (!string.Equals(manifest.languages[i], SupportedLanguageCodes[i], StringComparison.Ordinal))
                        AddError("languages[" + i + "] must be " + SupportedLanguageCodes[i] + ".");
                }
            }

            if (manifest.profiles == null || manifest.profiles.Length == 0)
            {
                AddError("profiles must be non-empty.");
            }
            else
            {
                for (int i = 0; i < manifest.profiles.Length; i++)
                {
                    VoiceDubbingProfileEntry p = manifest.profiles[i];
                    if (p == null || string.IsNullOrWhiteSpace(p.key))
                    {
                        AddError("profiles[" + i + "] is missing key.");
                        continue;
                    }
                    if (!IsVerifiedVoiceProfileKey(p.key))
                        AddError("profiles[" + i + "] has unverified key: " + p.key);
                    for (int j = 0; j < i; j++)
                    {
                        if (manifest.profiles[j] != null && string.Equals(manifest.profiles[j].key, p.key, StringComparison.Ordinal))
                        {
                            AddError("Duplicate profile key: " + p.key);
                            break;
                        }
                    }
                }
                for (int k = 0; k < VerifiedVoiceProfileKeys.Length; k++)
                {
                    string expected = VerifiedVoiceProfileKeys[k];
                    bool found = false;
                    for (int i = 0; i < manifest.profiles.Length; i++)
                    {
                        if (manifest.profiles[i] != null && string.Equals(manifest.profiles[i].key, expected, StringComparison.Ordinal))
                        {
                            found = true;
                            break;
                        }
                    }
                    if (!found)
                        AddError("Missing verified profile key: " + expected);
                }
            }

            if (manifest.lines == null || manifest.lines.Length < 24)
            {
                AddError("lines must contain at least 24 entries.");
            }
            else
            {
                for (int i = 0; i < manifest.lines.Length; i++)
                {
                    VoiceDubbingLineEntry line = manifest.lines[i];
                    if (line == null)
                    {
                        AddError("lines[" + i + "] is null.");
                        continue;
                    }
                    if (!IsValidIdentifier(line.scene) || !IsValidIdentifier(line.id))
                    {
                        AddError("lines[" + i + "] has invalid scene/id.");
                        continue;
                    }
                    string expectedStem = "vo_" + line.scene + "_" + line.id;
                    if (!string.Equals(line.outputStem, expectedStem, StringComparison.Ordinal))
                        AddError("lines[" + i + "] outputStem must equal " + expectedStem + ".");
                    if (!IsVerifiedVoiceProfileKey(line.profileId))
                        AddError(expectedStem + " uses unverified profileId: " + line.profileId);

                    for (int j = 0; j < i; j++)
                    {
                        if (manifest.lines[j] != null && string.Equals(manifest.lines[j].outputStem, line.outputStem, StringComparison.Ordinal))
                        {
                            AddError("Duplicate outputStem: " + line.outputStem);
                            break;
                        }
                    }

                    if (line.text == null || !line.text.HasAllLanguages())
                        AddError(expectedStem + " is missing one or more localized language strings.");

                    for (int l = 0; l < SupportedLanguageSuffixes.Length; l++)
                    {
                        string pathOut;
                        string pathErr;
                        if (!TryResolveVoiceServiceResourcePath(line.outputStem, SupportedLanguageSuffixes[l], out pathOut, out pathErr)
                            || !ValidateVoiceServicePath(pathOut))
                        {
                            AddError(expectedStem + " failed VoiceLineService path check: " + pathErr);
                            break;
                        }
                    }
                }
            }

            errors = new string[errorCount];
            if (errorCount > 0)
                Array.Copy(buffer, errors, errorCount);
            return errorCount == 0;
        }
    }
}
