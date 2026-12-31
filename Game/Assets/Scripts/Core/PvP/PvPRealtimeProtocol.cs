using System;
using System.Globalization;
using System.Text;

namespace PlanetDiscover.Core.PvP
{
    public enum PvPWsServerMessageType
    {
        Unknown = 0,
        MatchState = 1,
        ActionApplied = 2,
        MatchFinished = 3,
        Presence = 4,
        Pong = 5,
        Error = 6
    }

    [Serializable]
    public sealed class PvPWsClientEnvelope
    {
        public string type = string.Empty;
        public string matchId = string.Empty;
        public string playerId = string.Empty;
        public string action = string.Empty;
        public int sinceSeq;
        public long clientTimeMs;
        public string payloadJson = string.Empty;
    }

    [Serializable]
    public sealed class PvPWsServerEnvelope
    {
        public string type = string.Empty;
        public string matchId = string.Empty;
        public string playerId = string.Empty;
        public string code = string.Empty;
        public string message = string.Empty;
        public int seq;
        public bool online;
        public int connections;
        public string winnerId = string.Empty;
        public long clientTimeMs;
        public long serverTimeMs;
        public string rawJson = string.Empty;
    }

    /// <summary>
    /// Pure Core contract and serialization helpers for the realtime PvP WebSocket channel
    /// (<see cref="DefaultPath"/>). Compatible with Unity JsonUtility (flat DTOs, zero map types)
    /// and Node.js JSON.parse with zero engine dependencies.
    /// </summary>
    public static class PvPRealtimeProtocol
    {
        public const string DefaultPath = "/ws/pvp";
        public const int MaxPayloadBytes = 16384;
        public const float HeartbeatIntervalSeconds = 25f;
        public const float FallbackPollIntervalSeconds = 0.65f;

        public const string TypeSubscribe = "subscribe";
        public const string TypeUnsubscribe = "unsubscribe";
        public const string TypeAction = "action";
        public const string TypePing = "ping";

        public const string TypeMatchState = "match_state";
        public const string TypeActionApplied = "action_applied";
        public const string TypeMatchFinished = "match_finished";
        public const string TypePresence = "presence";
        public const string TypePong = "pong";
        public const string TypeError = "error";

        public static string BuildWebSocketUrl(string apiBaseUrl, string authToken = null)
        {
            if (string.IsNullOrWhiteSpace(apiBaseUrl))
                return string.Empty;

            string trimmed = apiBaseUrl.Trim();
            int hashIndex = trimmed.IndexOf('#');
            if (hashIndex >= 0)
                trimmed = trimmed.Substring(0, hashIndex).Trim();

            string query = string.Empty;
            int queryIndex = trimmed.IndexOf('?');
            if (queryIndex >= 0)
            {
                query = trimmed.Substring(queryIndex + 1);
                trimmed = trimmed.Substring(0, queryIndex).Trim();
            }

            string wsScheme;
            string remainder;
            if (trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                wsScheme = "wss://";
                remainder = trimmed.Substring(8);
            }
            else if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            {
                wsScheme = "ws://";
                remainder = trimmed.Substring(7);
            }
            else if (trimmed.StartsWith("wss://", StringComparison.OrdinalIgnoreCase))
            {
                wsScheme = "wss://";
                remainder = trimmed.Substring(6);
            }
            else if (trimmed.StartsWith("ws://", StringComparison.OrdinalIgnoreCase))
            {
                wsScheme = "ws://";
                remainder = trimmed.Substring(5);
            }
            else
            {
                return string.Empty;
            }

            remainder = remainder.TrimEnd('/');
            if (string.IsNullOrEmpty(remainder))
                return string.Empty;

            string normalizedBase = wsScheme + remainder;
            if (!Uri.TryCreate(normalizedBase, UriKind.Absolute, out Uri parsed) || string.IsNullOrEmpty(parsed.Host))
                return string.Empty;

            string path = parsed.AbsolutePath;
            string fullBase;
            if (path.EndsWith(DefaultPath, StringComparison.OrdinalIgnoreCase))
                fullBase = normalizedBase;
            else
                fullBase = normalizedBase + DefaultPath;

            string cleanToken = string.IsNullOrWhiteSpace(authToken) ? null : authToken.Trim();
            var sb = new StringBuilder(fullBase.Length + (query.Length > 0 ? query.Length + 1 : 0) + (cleanToken != null ? cleanToken.Length + 16 : 0));
            sb.Append(fullBase);

            bool hasQuery = false;
            if (!string.IsNullOrEmpty(query))
            {
                sb.Append('?');
                sb.Append(query);
                hasQuery = true;
            }

            if (cleanToken != null)
            {
                sb.Append(hasQuery ? '&' : '?');
                sb.Append("token=");
                sb.Append(Uri.EscapeDataString(cleanToken));
            }

            return sb.ToString();
        }

        public static string SerializeSubscribe(string matchId, string playerId, int sinceSeq = 0, long clientTimeMs = 0)
        {
            var envelope = new PvPWsClientEnvelope
            {
                type = TypeSubscribe,
                matchId = matchId ?? string.Empty,
                playerId = playerId ?? string.Empty,
                action = string.Empty,
                sinceSeq = Math.Max(0, sinceSeq),
                clientTimeMs = ResolveClientTimeMs(clientTimeMs),
                payloadJson = string.Empty
            };
            return SerializeClientEnvelope(envelope);
        }

        public static string SerializeUnsubscribe(string matchId, string playerId = null, long clientTimeMs = 0)
        {
            var envelope = new PvPWsClientEnvelope
            {
                type = TypeUnsubscribe,
                matchId = matchId ?? string.Empty,
                playerId = playerId ?? string.Empty,
                action = string.Empty,
                sinceSeq = 0,
                clientTimeMs = ResolveClientTimeMs(clientTimeMs),
                payloadJson = string.Empty
            };
            return SerializeClientEnvelope(envelope);
        }

        public static string SerializeAction(
            string matchId,
            string playerId,
            string action,
            string payloadJson = null,
            long clientTimeMs = 0)
        {
            var envelope = new PvPWsClientEnvelope
            {
                type = TypeAction,
                matchId = matchId ?? string.Empty,
                playerId = playerId ?? string.Empty,
                action = action ?? string.Empty,
                sinceSeq = 0,
                clientTimeMs = ResolveClientTimeMs(clientTimeMs),
                payloadJson = payloadJson ?? string.Empty
            };
            return SerializeClientEnvelope(envelope);
        }

        public static string SerializePing(long clientTimeMs = 0)
        {
            var envelope = new PvPWsClientEnvelope
            {
                type = TypePing,
                matchId = string.Empty,
                playerId = string.Empty,
                action = string.Empty,
                sinceSeq = 0,
                clientTimeMs = ResolveClientTimeMs(clientTimeMs),
                payloadJson = string.Empty
            };
            return SerializeClientEnvelope(envelope);
        }

        public static string SerializeClientEnvelope(PvPWsClientEnvelope envelope)
        {
            if (envelope == null)
                return "{}";

            var sb = new StringBuilder(192);
            sb.Append("{\"type\":");
            AppendJsonString(sb, envelope.type);
            sb.Append(",\"matchId\":");
            AppendJsonString(sb, envelope.matchId);
            sb.Append(",\"playerId\":");
            AppendJsonString(sb, envelope.playerId);
            sb.Append(",\"action\":");
            AppendJsonString(sb, envelope.action);
            sb.Append(",\"sinceSeq\":");
            sb.Append(envelope.sinceSeq.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"clientTimeMs\":");
            sb.Append(envelope.clientTimeMs.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"payloadJson\":");
            AppendJsonString(sb, envelope.payloadJson);
            sb.Append('}');
            return sb.ToString();
        }

        public static PvPWsServerMessageType ParseServerEnvelopeType(string rawType)
        {
            if (string.IsNullOrWhiteSpace(rawType))
                return PvPWsServerMessageType.Unknown;

            string key = rawType.Trim();
            if (string.Equals(key, TypeMatchState, StringComparison.OrdinalIgnoreCase))
                return PvPWsServerMessageType.MatchState;
            if (string.Equals(key, TypeActionApplied, StringComparison.OrdinalIgnoreCase))
                return PvPWsServerMessageType.ActionApplied;
            if (string.Equals(key, TypeMatchFinished, StringComparison.OrdinalIgnoreCase))
                return PvPWsServerMessageType.MatchFinished;
            if (string.Equals(key, TypePresence, StringComparison.OrdinalIgnoreCase))
                return PvPWsServerMessageType.Presence;
            if (string.Equals(key, TypePong, StringComparison.OrdinalIgnoreCase))
                return PvPWsServerMessageType.Pong;
            if (string.Equals(key, TypeError, StringComparison.OrdinalIgnoreCase))
                return PvPWsServerMessageType.Error;

            return PvPWsServerMessageType.Unknown;
        }

        public static bool ValidatePayloadSize(string json)
        {
            if (json == null)
                return false;
            return Encoding.UTF8.GetByteCount(json) <= MaxPayloadBytes;
        }

        public static int GetPayloadByteCount(string json)
        {
            if (string.IsNullOrEmpty(json))
                return 0;
            return Encoding.UTF8.GetByteCount(json);
        }

        public static bool TryParseServerEnvelope(string rawJson, out PvPWsServerEnvelope envelope)
        {
            envelope = null;
            if (string.IsNullOrWhiteSpace(rawJson))
                return false;

            string trimmed = rawJson.Trim();
            if (trimmed.Length < 2 || trimmed[0] != '{' || trimmed[trimmed.Length - 1] != '}')
                return false;

            var parsed = new PvPWsServerEnvelope
            {
                rawJson = trimmed
            };

            bool hasMessage = false;
            string errorFallback = string.Empty;

            int index = 1;
            while (index < trimmed.Length)
            {
                index = SkipWhitespace(trimmed, index);
                if (index >= trimmed.Length)
                    return false;
                if (trimmed[index] == '}')
                    break;

                if (!TryReadJsonString(trimmed, ref index, out string key))
                    return false;

                index = SkipWhitespace(trimmed, index);
                if (index >= trimmed.Length || trimmed[index] != ':')
                    return false;

                index = SkipWhitespace(trimmed, index + 1);
                if (index >= trimmed.Length)
                    return false;

                if (string.Equals(key, "type", StringComparison.Ordinal))
                {
                    if (TryReadNullableString(trimmed, ref index, out string val))
                        parsed.type = val;
                    else
                        return false;
                }
                else if (string.Equals(key, "matchId", StringComparison.Ordinal))
                {
                    if (TryReadNullableString(trimmed, ref index, out string val))
                        parsed.matchId = val;
                    else
                        return false;
                }
                else if (string.Equals(key, "playerId", StringComparison.Ordinal))
                {
                    if (TryReadNullableString(trimmed, ref index, out string val))
                        parsed.playerId = val;
                    else
                        return false;
                }
                else if (string.Equals(key, "code", StringComparison.Ordinal))
                {
                    if (TryReadNullableString(trimmed, ref index, out string val))
                        parsed.code = val;
                    else
                        return false;
                }
                else if (string.Equals(key, "message", StringComparison.Ordinal))
                {
                    if (TryReadNullableString(trimmed, ref index, out string val))
                    {
                        parsed.message = val;
                        hasMessage = !string.IsNullOrEmpty(val);
                    }
                    else
                        return false;
                }
                else if (string.Equals(key, "error", StringComparison.Ordinal))
                {
                    if (TryReadNullableString(trimmed, ref index, out string val))
                        errorFallback = val;
                    else
                        return false;
                }
                else if (string.Equals(key, "winnerId", StringComparison.Ordinal))
                {
                    if (TryReadNullableString(trimmed, ref index, out string val))
                        parsed.winnerId = val;
                    else
                        return false;
                }
                else if (string.Equals(key, "seq", StringComparison.Ordinal))
                {
                    if (TryReadRawToken(trimmed, ref index, out string rawNum))
                    {
                        if (int.TryParse(rawNum, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seqVal))
                            parsed.seq = seqVal;
                    }
                    else
                        return false;
                }
                else if (string.Equals(key, "connections", StringComparison.Ordinal))
                {
                    if (TryReadRawToken(trimmed, ref index, out string rawNum))
                    {
                        if (int.TryParse(rawNum, NumberStyles.Integer, CultureInfo.InvariantCulture, out int connVal))
                            parsed.connections = connVal;
                    }
                    else
                        return false;
                }
                else if (string.Equals(key, "online", StringComparison.Ordinal))
                {
                    if (TryReadRawToken(trimmed, ref index, out string rawBool))
                        parsed.online = string.Equals(rawBool, "true", StringComparison.Ordinal);
                    else
                        return false;
                }
                else if (string.Equals(key, "clientTimeMs", StringComparison.Ordinal))
                {
                    if (TryReadRawToken(trimmed, ref index, out string rawNum))
                    {
                        if (long.TryParse(rawNum, NumberStyles.Integer, CultureInfo.InvariantCulture, out long msVal))
                            parsed.clientTimeMs = msVal;
                    }
                    else
                        return false;
                }
                else if (string.Equals(key, "serverTimeMs", StringComparison.Ordinal))
                {
                    if (TryReadRawToken(trimmed, ref index, out string rawNum))
                    {
                        if (long.TryParse(rawNum, NumberStyles.Integer, CultureInfo.InvariantCulture, out long msVal))
                            parsed.serverTimeMs = msVal;
                    }
                    else
                        return false;
                }
                else
                {
                    if (!SkipJsonValue(trimmed, ref index))
                        return false;
                }

                index = SkipWhitespace(trimmed, index);
                if (index >= trimmed.Length)
                    return false;
                if (trimmed[index] == ',')
                {
                    index++;
                    continue;
                }
                if (trimmed[index] == '}')
                    break;
                return false;
            }

            if (!hasMessage && !string.IsNullOrEmpty(errorFallback))
                parsed.message = errorFallback;

            envelope = parsed;
            return true;
        }

        private static long ResolveClientTimeMs(long clientTimeMs)
        {
            if (clientTimeMs > 0L)
                return clientTimeMs;
            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        private static void AppendJsonString(StringBuilder sb, string value)
        {
            sb.Append('"');
            if (!string.IsNullOrEmpty(value))
            {
                for (int i = 0; i < value.Length; i++)
                {
                    char c = value[i];
                    switch (c)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\b': sb.Append("\\b"); break;
                        case '\f': sb.Append("\\f"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default:
                            if (c < ' ')
                            {
                                sb.Append("\\u");
                                sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                            }
                            else
                            {
                                sb.Append(c);
                            }
                            break;
                    }
                }
            }
            sb.Append('"');
        }

        private static int SkipWhitespace(string s, int index)
        {
            while (index < s.Length && char.IsWhiteSpace(s[index]))
                index++;
            return index;
        }

        private static bool TryReadNullableString(string s, ref int index, out string value)
        {
            value = string.Empty;
            if (index >= s.Length)
                return false;

            if (s[index] == '"')
                return TryReadJsonString(s, ref index, out value);

            if (MatchesLiteral(s, index, "null"))
            {
                index += 4;
                value = string.Empty;
                return true;
            }

            return false;
        }

        private static bool MatchesLiteral(string s, int index, string literal)
        {
            if (index + literal.Length > s.Length)
                return false;
            if (string.Compare(s, index, literal, 0, literal.Length, StringComparison.Ordinal) != 0)
                return false;
            int end = index + literal.Length;
            if (end >= s.Length)
                return true;
            char next = s[end];
            return char.IsWhiteSpace(next) || next == ',' || next == '}' || next == ']';
        }

        private static bool TryReadJsonString(string s, ref int index, out string value)
        {
            value = string.Empty;
            if (index >= s.Length || s[index] != '"')
                return false;

            index++;
            var sb = new StringBuilder();
            while (index < s.Length)
            {
                char c = s[index++];
                if (c == '"')
                {
                    value = sb.ToString();
                    return true;
                }
                if (c != '\\')
                {
                    sb.Append(c);
                    continue;
                }
                if (index >= s.Length)
                    return false;

                char esc = s[index++];
                switch (esc)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (index + 4 > s.Length)
                            return false;
                        int code = 0;
                        for (int k = 0; k < 4; k++)
                        {
                            char h = s[index + k];
                            int digit;
                            if (h >= '0' && h <= '9') digit = h - '0';
                            else if (h >= 'a' && h <= 'f') digit = 10 + (h - 'a');
                            else if (h >= 'A' && h <= 'F') digit = 10 + (h - 'A');
                            else return false;
                            code = (code << 4) | digit;
                        }
                        index += 4;
                        sb.Append((char)code);
                        break;
                    default:
                        return false;
                }
            }

            return false;
        }

        private static bool TryReadRawToken(string s, ref int index, out string token)
        {
            token = string.Empty;
            int start = index;
            while (index < s.Length)
            {
                char c = s[index];
                if (char.IsWhiteSpace(c) || c == ',' || c == '}' || c == ']')
                    break;
                index++;
            }
            if (index <= start)
                return false;

            token = s.Substring(start, index - start);
            return true;
        }

        private static bool SkipJsonValue(string s, ref int index)
        {
            if (index >= s.Length)
                return false;

            char c = s[index];
            if (c == '"')
                return TryReadJsonString(s, ref index, out _);
            if (c == '{')
                return SkipBalancedContainer(s, ref index, '{', '}');
            if (c == '[')
                return SkipBalancedContainer(s, ref index, '[', ']');

            return TryReadRawToken(s, ref index, out _);
        }

        private static bool SkipBalancedContainer(string s, ref int index, char open, char close)
        {
            if (index >= s.Length || s[index] != open)
                return false;

            int depth = 0;
            bool inString = false;
            bool escaped = false;
            while (index < s.Length)
            {
                char c = s[index++];
                if (inString)
                {
                    if (escaped) escaped = false;
                    else if (c == '\\') escaped = true;
                    else if (c == '"') inString = false;
                    continue;
                }

                if (c == '"')
                    inString = true;
                else if (c == open)
                    depth++;
                else if (c == close)
                {
                    depth--;
                    if (depth == 0)
                        return true;
                }
            }

            return false;
        }
    }
}
