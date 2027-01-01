using System;
using System.Globalization;
using System.Text;

namespace PlanetDiscover.Core.Audio
{
    /// <summary>
    /// Audio container format returned by the voice synthesis endpoint.
    /// </summary>
    public enum VoiceAudioFormat
    {
        Mpeg = 0,
        Wav = 1,
        Ogg = 2
    }

    /// <summary>
    /// Pure C# rules for voice playback formatting, caching, cancellation classification,
    /// volume resolution, tutorial voice gating, and server error message extraction.
    /// </summary>
    public static class VoicePlaybackRules
    {
        public const int DefaultRequestTimeoutSeconds = 15;
        public const float MinValidClipLengthSeconds = 0.01f;

        private const int MaxErrorMessageLength = 180;

        /// <summary>
        /// Resolves the audio format from an HTTP Content-Type header value, ignoring parameters such as charset.
        /// </summary>
        public static VoiceAudioFormat ResolveAudioFormatFromContentType(string contentType)
        {
            if (string.IsNullOrWhiteSpace(contentType))
            {
                return VoiceAudioFormat.Mpeg;
            }

            int semicolonIndex = contentType.IndexOf(';');
            string mimeType = (semicolonIndex >= 0 ? contentType.Substring(0, semicolonIndex) : contentType).Trim();

            if (string.Equals(mimeType, "audio/wav", StringComparison.OrdinalIgnoreCase)
                || string.Equals(mimeType, "audio/x-wav", StringComparison.OrdinalIgnoreCase)
                || string.Equals(mimeType, "audio/wave", StringComparison.OrdinalIgnoreCase))
            {
                return VoiceAudioFormat.Wav;
            }

            if (string.Equals(mimeType, "audio/ogg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(mimeType, "application/ogg", StringComparison.OrdinalIgnoreCase))
            {
                return VoiceAudioFormat.Ogg;
            }

            return VoiceAudioFormat.Mpeg;
        }

        /// <summary>
        /// Builds the in-memory voice clip cache key for a resolved character identifier and sanitized line text.
        /// </summary>
        public static string BuildCacheKey(string resolvedCharacterId, string sanitizedText)
        {
            string id = resolvedCharacterId == null ? string.Empty : resolvedCharacterId.Trim();
            string text = sanitizedText == null ? string.Empty : sanitizedText.Trim();
            return $"{id}::{text}";
        }

        /// <summary>
        /// Returns true when the completion error reason represents an intentional cancellation or teardown.
        /// </summary>
        public static bool IsIntentionalCancelReason(string errorReason)
        {
            if (string.IsNullOrWhiteSpace(errorReason))
            {
                return false;
            }

            string trimmed = errorReason.Trim();
            return string.Equals(trimmed, "Stopped", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "Superseded", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "Cancelled", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "Canceled", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "Destroyed", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Returns true when the completion error reason indicates voice output is muted.
        /// </summary>
        public static bool IsMutedReason(string errorReason)
        {
            if (string.IsNullOrWhiteSpace(errorReason))
            {
                return false;
            }

            return string.Equals(errorReason.Trim(), "Muted", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Determines whether a failed voice request may reset the caller's active playback latch.
        /// </summary>
        public static bool ShouldResetLatchOnFailure(
            string activeKey,
            string failedKey,
            int activeGeneration,
            int failedGeneration,
            bool isIntentionalCancel)
        {
            return activeGeneration == failedGeneration
                && !string.IsNullOrEmpty(failedKey)
                && string.Equals(activeKey, failedKey, StringComparison.Ordinal)
                && !isIntentionalCancel;
        }

        /// <summary>
        /// Resolves effective playback volume clamped to [0, 1], with explicit override taking precedence.
        /// </summary>
        public static float ResolveEffectiveVolume(
            bool usesSfxVolume,
            float voiceVolume,
            float sfxVolume,
            float? explicitOverride)
        {
            float raw = explicitOverride.HasValue
                ? explicitOverride.Value
                : (usesSfxVolume ? sfxVolume : voiceVolume);

            if (float.IsNaN(raw) || raw <= 0f)
            {
                return 0f;
            }

            if (raw >= 1f)
            {
                return 1f;
            }

            return raw;
        }

        /// <summary>
        /// Determines whether tutorial voice narration should trigger for the current step and UI state.
        /// </summary>
        public static bool ShouldPlayTutorialVoice(
            bool hasPainted,
            int paintedStep,
            int currentStep,
            bool paintedSummaryOnly,
            bool summaryOnly,
            string paintedLanguage,
            string currentLanguage,
            bool confirmPromptVisible)
        {
            if (confirmPromptVisible)
            {
                return false;
            }

            return !hasPainted
                || paintedStep != currentStep
                || paintedSummaryOnly != summaryOnly
                || !string.Equals(paintedLanguage ?? string.Empty, currentLanguage ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Extracts a concise single-line error message from a JSON response body without System.Text.Json,
        /// falling back to the HTTP status code and transport error text.
        /// </summary>
        public static string ExtractServerErrorMessage(string responseBody, int httpStatusCode, string fallbackError)
        {
            string errorField = null;
            string codeField = null;

            if (!string.IsNullOrWhiteSpace(responseBody))
            {
                ScanTopLevelJsonErrorFields(responseBody, out errorField, out codeField);
            }

            string cleanError = SanitizeSingleLine(errorField);
            string cleanCode = SanitizeSingleLine(codeField);

            if (cleanError.Length > 0)
            {
                if (cleanCode.Length > 0 && cleanError.IndexOf(cleanCode, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return Truncate($"{cleanError} ({cleanCode})", MaxErrorMessageLength);
                }

                return Truncate(cleanError, MaxErrorMessageLength);
            }

            if (cleanCode.Length > 0)
            {
                return Truncate(cleanCode, MaxErrorMessageLength);
            }

            string cleanFallback = SanitizeSingleLine(fallbackError);
            if (httpStatusCode > 0 && cleanFallback.Length > 0)
            {
                return Truncate($"HTTP {httpStatusCode}: {cleanFallback}", MaxErrorMessageLength);
            }

            if (httpStatusCode > 0)
            {
                return $"HTTP {httpStatusCode}";
            }

            if (cleanFallback.Length > 0)
            {
                return Truncate(cleanFallback, MaxErrorMessageLength);
            }

            return "Unknown error";
        }

        private static void ScanTopLevelJsonErrorFields(string json, out string errorField, out string codeField)
        {
            errorField = null;
            codeField = null;

            int length = json.Length;
            int index = 0;
            SkipWhitespace(json, ref index);
            if (index >= length || json[index] != '{')
            {
                return;
            }

            int objectDepth = 0;
            int arrayDepth = 0;

            while (index < length)
            {
                char ch = json[index];

                if (ch == '{')
                {
                    objectDepth++;
                    index++;
                    continue;
                }

                if (ch == '}')
                {
                    objectDepth--;
                    index++;
                    if (objectDepth <= 0)
                    {
                        break;
                    }

                    continue;
                }

                if (ch == '[')
                {
                    arrayDepth++;
                    index++;
                    continue;
                }

                if (ch == ']')
                {
                    if (arrayDepth > 0)
                    {
                        arrayDepth--;
                    }

                    index++;
                    continue;
                }

                if (ch == '"')
                {
                    if (!TryReadJsonString(json, ref index, out string token))
                    {
                        return;
                    }

                    if (objectDepth != 1 || arrayDepth != 0)
                    {
                        continue;
                    }

                    SkipWhitespace(json, ref index);
                    if (index >= length || json[index] != ':')
                    {
                        continue;
                    }

                    bool isErrorKey = string.Equals(token, "error", StringComparison.OrdinalIgnoreCase);
                    bool isCodeKey = string.Equals(token, "code", StringComparison.OrdinalIgnoreCase);
                    if (!isErrorKey && !isCodeKey)
                    {
                        continue;
                    }

                    index++; // Consume ':'.
                    SkipWhitespace(json, ref index);
                    if (index < length && json[index] == '"')
                    {
                        if (!TryReadJsonString(json, ref index, out string value))
                        {
                            return;
                        }

                        if (isErrorKey && errorField == null)
                        {
                            errorField = value;
                        }
                        else if (isCodeKey && codeField == null)
                        {
                            codeField = value;
                        }

                        if (errorField != null && codeField != null)
                        {
                            return;
                        }
                    }

                    continue;
                }

                index++;
            }
        }

        private static bool TryReadJsonString(string json, ref int index, out string value)
        {
            value = string.Empty;
            int length = json.Length;
            if (index >= length || json[index] != '"')
            {
                return false;
            }

            index++; // Consume opening quote.
            StringBuilder sb = new StringBuilder();

            while (index < length)
            {
                char ch = json[index++];
                if (ch == '"')
                {
                    value = sb.ToString();
                    return true;
                }

                if (ch == '\\')
                {
                    if (index >= length)
                    {
                        return false;
                    }

                    char escaped = json[index++];
                    switch (escaped)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append(' '); break;
                        case 'f': sb.Append(' '); break;
                        case 'n': sb.Append(' '); break;
                        case 'r': sb.Append(' '); break;
                        case 't': sb.Append(' '); break;
                        case 'u':
                            if (index + 4 <= length
                                && int.TryParse(
                                    json.Substring(index, 4),
                                    NumberStyles.HexNumber,
                                    CultureInfo.InvariantCulture,
                                    out int codePoint))
                            {
                                sb.Append((char)codePoint);
                                index += 4;
                            }
                            else
                            {
                                sb.Append("\\u");
                            }
                            break;
                        default:
                            sb.Append(escaped);
                            break;
                    }

                    continue;
                }

                sb.Append(ch);
            }

            return false;
        }

        private static void SkipWhitespace(string text, ref int index)
        {
            int length = text.Length;
            while (index < length && char.IsWhiteSpace(text[index]))
            {
                index++;
            }
        }

        private static string SanitizeSingleLine(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            StringBuilder sb = new StringBuilder(value.Length);
            bool previousWasSpace = true;

            for (int i = 0; i < value.Length; i++)
            {
                char ch = value[i];
                if (ch == '\r' || ch == '\n' || ch == '\t' || char.IsWhiteSpace(ch))
                {
                    if (!previousWasSpace)
                    {
                        sb.Append(' ');
                        previousWasSpace = true;
                    }

                    continue;
                }

                sb.Append(ch);
                previousWasSpace = false;
            }

            if (sb.Length > 0 && sb[sb.Length - 1] == ' ')
            {
                sb.Length--;
            }

            return sb.ToString();
        }

        private static string Truncate(string value, int maxLength)
        {
            if (value == null || value.Length <= maxLength)
            {
                return value ?? string.Empty;
            }

            if (maxLength <= 3)
            {
                return value.Substring(0, maxLength);
            }

            return value.Substring(0, maxLength - 3) + "...";
        }
    }
}
