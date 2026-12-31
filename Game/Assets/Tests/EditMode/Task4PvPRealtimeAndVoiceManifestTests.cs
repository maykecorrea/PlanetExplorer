using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.PvP;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode regression suite covering Task 4 deliverables:
    /// 1) PvPRealtimeProtocol URL normalization, serialization, envelope parsing, and 16 KB UTF-8 limit.
    /// 2) PvPWebSocketClient and Server/pvp_websocket.mjs contract, zero Dictionary in Core, zero new npm deps.
    /// 3) VoiceDubbingManifestCatalog parity with Server/catalog/voice_lines_manifest.json and zero clip collisions.
    /// 4) All 35 Idle_Authored_*.fbx clips, valid .meta GUIDs, Blender 4.0.2 audit script, and Option A status doc.
    /// </summary>
    public sealed class Task4PvPRealtimeAndVoiceManifestTests
    {
        private const int ExpectedIdleAuthoredCount = 35;
        private const long MinIdleFbxBytes = 100L * 1024L;
        private const string ExpectedArconteEterGuid = "ef87fd644c6540938443f9c700b9e717";

        private static readonly byte[] FbxBinarySignature =
        {
            (byte)'K', (byte)'a', (byte)'y', (byte)'d', (byte)'a', (byte)'r', (byte)'a', (byte)' ',
            (byte)'F', (byte)'B', (byte)'X', (byte)' ', (byte)'B', (byte)'i', (byte)'n', (byte)'a',
            (byte)'r', (byte)'y', (byte)' ', (byte)' ', 0x00, 0x1A, 0x00
        };

        private static readonly Regex MetaGuidRx = new Regex(
            @"(?m)^guid:\s*([0-9a-f]{32})\s*$",
            RegexOptions.Compiled);

        private static readonly Regex DictionaryTokenRx = new Regex(
            @"\b(?:Dictionary|SortedDictionary|ConcurrentDictionary|Hashtable)\b",
            RegexOptions.Compiled);

        private static readonly Regex EngineTokenRx = new Regex(
            @"\b(?:UnityEngine|UnityEditor)\b",
            RegexOptions.Compiled);

        private static readonly Regex ImportSpecifierRx = new Regex(
            @"(?m)^\s*import\s+(?:[\s\S]*?\s+from\s+)?['""]([^'""]+)['""]",
            RegexOptions.Compiled);

        private static string ResolveGameAssetsRoot()
        {
            string assemblyDir = null;
            try
            {
                string loc = typeof(Task4PvPRealtimeAndVoiceManifestTests).Assembly.Location;
                if (!string.IsNullOrEmpty(loc))
                    assemblyDir = Path.GetDirectoryName(loc);
            }
            catch
            {
                assemblyDir = null;
            }

            string[] startDirs =
            {
                Directory.GetCurrentDirectory(),
                AppDomain.CurrentDomain.BaseDirectory,
                assemblyDir
            };

            for (int s = 0; s < startDirs.Length; s++)
            {
                string dir = startDirs[s];
                for (int depth = 0; depth < 10 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(Path.Combine(candidate, "Scripts")))
                        return candidate;

                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts")))
                        return direct;

                    DirectoryInfo parent = Directory.GetParent(dir);
                    dir = parent != null ? parent.FullName : null;
                }
            }

            Assert.Fail("Could not locate Game/Assets directory from cwd, BaseDirectory, or assembly location.");
            return string.Empty;
        }

        private static string ResolveRepoRoot(string assetsRoot)
        {
            DirectoryInfo gameDir = Directory.GetParent(assetsRoot);
            Assert.IsNotNull(gameDir, "Could not resolve Game directory from: " + assetsRoot);
            DirectoryInfo repoDir = gameDir.Parent;
            Assert.IsNotNull(repoDir, "Could not resolve repository root from: " + gameDir.FullName);
            return repoDir.FullName;
        }

        private static string CombineRel(string root, string relativeForwardSlashes)
        {
            return Path.Combine(root, relativeForwardSlashes.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string ReadUtf8(string fullPath)
        {
            Assert.IsTrue(File.Exists(fullPath), "Expected file missing: " + fullPath);
            return File.ReadAllText(fullPath, Encoding.UTF8);
        }

        private static string ExtractValidLowercaseGuid(string metaPath)
        {
            Assert.IsTrue(File.Exists(metaPath), "Meta file missing: " + metaPath);
            string text = File.ReadAllText(metaPath, Encoding.UTF8);
            Match m = MetaGuidRx.Match(text);
            Assert.IsTrue(m.Success, "Meta file missing valid 32-hex lowercase guid: " + metaPath);
            return m.Groups[1].Value;
        }

        private static void AssertPureLf(string text, string label)
        {
            Assert.IsFalse(text.IndexOf('\r') >= 0, "Expected pure LF line endings in " + label);
        }

        private static void AssertPureAscii(string text, string label)
        {
            for (int i = 0; i < text.Length; i++)
            {
                Assert.LessOrEqual((int)text[i], 127,
                    "Unexpected non-ASCII character at index " + i + " in " + label);
            }
        }

        private static void AssertNoForbiddenUnicodeIcons(string text, string label)
        {
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.ConvertToUtf32(text, i);
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                    i++;

                bool forbidden =
                    cp == 0xFE0F ||
                    cp == 0xFFFD ||
                    (cp >= 0x2300 && cp <= 0x23FF) ||
                    (cp >= 0x2600 && cp <= 0x27BF) ||
                    (cp >= 0x2B00 && cp <= 0x2BFF) ||
                    (cp >= 0x1F000 && cp <= 0x1FAFF);

                Assert.IsFalse(forbidden,
                    "Forbidden Unicode emoji/icon U+" + cp.ToString("X4", CultureInfo.InvariantCulture) + " found in " + label);
            }
        }

        private static void AssertFbxBinaryMagic(string filePath)
        {
            Assert.IsTrue(File.Exists(filePath), "FBX missing: " + filePath);
            long length = new FileInfo(filePath).Length;
            Assert.GreaterOrEqual(length, (long)FbxBinarySignature.Length, "FBX truncated: " + filePath);

            var header = new byte[FbxBinarySignature.Length];
            using (FileStream fs = File.OpenRead(filePath))
            {
                int read = fs.Read(header, 0, header.Length);
                Assert.AreEqual(header.Length, read, "Failed to read FBX header: " + filePath);
            }

            for (int i = 0; i < FbxBinarySignature.Length; i++)
            {
                Assert.AreEqual(FbxBinarySignature[i], header[i],
                    "Invalid FBX binary header byte at index " + i + " for " + filePath);
            }
        }

        private static void AssertNoDictionaryFields(Type dtoType)
        {
            Assert.IsTrue(dtoType.IsSerializable, dtoType.Name + " must be [Serializable].");
            FieldInfo[] fields = dtoType.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                string typeName = fields[i].FieldType.FullName ?? string.Empty;
                Assert.IsFalse(DictionaryTokenRx.IsMatch(typeName),
                    dtoType.Name + "." + fields[i].Name + " must not use dictionary type: " + typeName);
            }
        }

        private static string StripCSharpComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            int len = source.Length;

            while (i < len)
            {
                char ch = source[i];
                char next = i + 1 < len ? source[i + 1] : '\0';

                if (ch == '/' && next == '/')
                {
                    i += 2;
                    while (i < len && source[i] != '\n') i++;
                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    i += 2;
                    while (i < len)
                    {
                        if (source[i] == '*' && i + 1 < len && source[i + 1] == '/')
                        {
                            i += 2;
                            break;
                        }
                        if (source[i] == '\n') sb.Append('\n');
                        i++;
                    }
                    continue;
                }

                if (ch == '"')
                {
                    bool isVerbatim = (i >= 1 && source[i - 1] == '@')
                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$')
                            || (source[i - 2] == '$' && source[i - 1] == '@')));
                    sb.Append(ch);
                    i++;
                    while (i < len)
                    {
                        if (isVerbatim)
                        {
                            if (source[i] == '"' && i + 1 < len && source[i + 1] == '"')
                            {
                                sb.Append("\"\"");
                                i += 2;
                                continue;
                            }
                            sb.Append(source[i]);
                            if (source[i] == '"') { i++; break; }
                            i++;
                        }
                        else
                        {
                            if (source[i] == '\\' && i + 1 < len)
                            {
                                sb.Append(source[i]);
                                sb.Append(source[i + 1]);
                                i += 2;
                                continue;
                            }
                            sb.Append(source[i]);
                            if (source[i] == '"') { i++; break; }
                            i++;
                        }
                    }
                    continue;
                }

                if (ch == '\'')
                {
                    sb.Append(ch);
                    i++;
                    while (i < len)
                    {
                        if (source[i] == '\\' && i + 1 < len)
                        {
                            sb.Append(source[i]);
                            sb.Append(source[i + 1]);
                            i += 2;
                            continue;
                        }
                        sb.Append(source[i]);
                        if (source[i] == '\'') { i++; break; }
                        i++;
                    }
                    continue;
                }

                sb.Append(ch);
                i++;
            }

            return sb.ToString();
        }

        // =====================================================================
        // 1) PvPRealtimeProtocol Tests
        // =====================================================================

        [Test]
        public void PvPRealtimeProtocol_ConstantsAndBuildWebSocketUrl_HandlesSchemesPathsQueriesAndTokens()
        {
            Assert.AreEqual("/ws/pvp", PvPRealtimeProtocol.DefaultPath);
            Assert.AreEqual(16384, PvPRealtimeProtocol.MaxPayloadBytes);
            Assert.AreEqual(25f, PvPRealtimeProtocol.HeartbeatIntervalSeconds, 0.001f);
            Assert.AreEqual(0.65f, PvPRealtimeProtocol.FallbackPollIntervalSeconds, 0.001f);

            Assert.AreEqual(string.Empty, PvPRealtimeProtocol.BuildWebSocketUrl(null));
            Assert.AreEqual(string.Empty, PvPRealtimeProtocol.BuildWebSocketUrl("   "));
            Assert.AreEqual(string.Empty, PvPRealtimeProtocol.BuildWebSocketUrl("ftp://example.com"));
            Assert.AreEqual(string.Empty, PvPRealtimeProtocol.BuildWebSocketUrl("example.com/api"));
            Assert.AreEqual(string.Empty, PvPRealtimeProtocol.BuildWebSocketUrl("https://"));
            Assert.AreEqual(string.Empty, PvPRealtimeProtocol.BuildWebSocketUrl("http:///"));

            Assert.AreEqual(
                "wss://api.example.com/ws/pvp",
                PvPRealtimeProtocol.BuildWebSocketUrl("https://api.example.com"));
            Assert.AreEqual(
                "wss://api.example.com/ws/pvp",
                PvPRealtimeProtocol.BuildWebSocketUrl("  https://api.example.com/  ", "   "));
            Assert.AreEqual(
                "ws://127.0.0.1:8080/ws/pvp",
                PvPRealtimeProtocol.BuildWebSocketUrl("http://127.0.0.1:8080"));
            Assert.AreEqual(
                "ws://127.0.0.1:8080/game/ws/pvp",
                PvPRealtimeProtocol.BuildWebSocketUrl("http://127.0.0.1:8080/game/"));

            // Dedupe /ws/pvp (including trailing slash and case-insensitivity)
            Assert.AreEqual(
                "wss://api.example.com/ws/pvp",
                PvPRealtimeProtocol.BuildWebSocketUrl("wss://api.example.com/ws/pvp"));
            Assert.AreEqual(
                "wss://api.example.com/ws/pvp",
                PvPRealtimeProtocol.BuildWebSocketUrl("https://api.example.com/ws/pvp/"));
            Assert.AreEqual(
                "wss://api.example.com/WS/PVP",
                PvPRealtimeProtocol.BuildWebSocketUrl("HTTPS://api.example.com/WS/PVP"));

            // Strip #fragment and preserve existing query parameters
            Assert.AreEqual(
                "ws://localhost:3000/ws/pvp",
                PvPRealtimeProtocol.BuildWebSocketUrl("ws://localhost:3000/ws/pvp#section"));
            Assert.AreEqual(
                "wss://api.example.com/game/ws/pvp?region=sa&v=2",
                PvPRealtimeProtocol.BuildWebSocketUrl("https://api.example.com/game?region=sa&v=2#top"));

            // URL-encode optional token (standalone and appended to existing query)
            const string rawToken = "tok+a/b=c&d e";
            string encodedToken = Uri.EscapeDataString(rawToken);
            Assert.AreEqual(
                "wss://api.example.com/ws/pvp?token=" + encodedToken,
                PvPRealtimeProtocol.BuildWebSocketUrl("https://api.example.com", " " + rawToken + " "));
            Assert.AreEqual(
                "wss://api.example.com/ws/pvp?region=sa&token=" + encodedToken,
                PvPRealtimeProtocol.BuildWebSocketUrl("https://api.example.com/ws/pvp?region=sa#frag", rawToken));
        }

        [Test]
        public void PvPRealtimeProtocol_SerializeMethods_ProduceValidFlatJsonEnvelopes()
        {
            AssertNoDictionaryFields(typeof(PvPWsClientEnvelope));
            AssertNoDictionaryFields(typeof(PvPWsServerEnvelope));

            Assert.AreEqual("{}", PvPRealtimeProtocol.SerializeClientEnvelope(null));

            string subJson = PvPRealtimeProtocol.SerializeSubscribe("match-01", "player-a", 7, 1700000001000L);
            Dictionary<string, object> sub = ParseJsonObject(subJson);
            Assert.AreEqual("subscribe", GetString(sub, "type"));
            Assert.AreEqual("match-01", GetString(sub, "matchId"));
            Assert.AreEqual("player-a", GetString(sub, "playerId"));
            Assert.AreEqual(string.Empty, GetString(sub, "action"));
            Assert.AreEqual(7L, GetLong(sub, "sinceSeq"));
            Assert.AreEqual(1700000001000L, GetLong(sub, "clientTimeMs"));
            Assert.AreEqual(string.Empty, GetString(sub, "payloadJson"));

            string subClampedJson = PvPRealtimeProtocol.SerializeSubscribe("match-02", null, -5, 0L);
            Dictionary<string, object> subClamped = ParseJsonObject(subClampedJson);
            Assert.AreEqual(0L, GetLong(subClamped, "sinceSeq"));
            Assert.AreEqual(string.Empty, GetString(subClamped, "playerId"));
            Assert.Greater(GetLong(subClamped, "clientTimeMs"), 0L);

            string unsubJson = PvPRealtimeProtocol.SerializeUnsubscribe("match-01", "player-a", 1700000002000L);
            Dictionary<string, object> unsub = ParseJsonObject(unsubJson);
            Assert.AreEqual("unsubscribe", GetString(unsub, "type"));
            Assert.AreEqual("match-01", GetString(unsub, "matchId"));
            Assert.AreEqual("player-a", GetString(unsub, "playerId"));
            Assert.AreEqual(0L, GetLong(unsub, "sinceSeq"));
            Assert.AreEqual(1700000002000L, GetLong(unsub, "clientTimeMs"));

            const string payload = "{\"skillId\":\"nova\",\"note\":\"a\\\"b\\nc\\t\\u0007\"}";
            string actionJson = PvPRealtimeProtocol.SerializeAction("match-01", "player-a", "use_skill", payload, 1700000003000L);
            Dictionary<string, object> action = ParseJsonObject(actionJson);
            Assert.AreEqual("action", GetString(action, "type"));
            Assert.AreEqual("match-01", GetString(action, "matchId"));
            Assert.AreEqual("player-a", GetString(action, "playerId"));
            Assert.AreEqual("use_skill", GetString(action, "action"));
            Assert.AreEqual(payload, GetString(action, "payloadJson"));
            Assert.AreEqual(1700000003000L, GetLong(action, "clientTimeMs"));

            string pingJson = PvPRealtimeProtocol.SerializePing(1700000004000L);
            Dictionary<string, object> ping = ParseJsonObject(pingJson);
            Assert.AreEqual("ping", GetString(ping, "type"));
            Assert.AreEqual(string.Empty, GetString(ping, "matchId"));
            Assert.AreEqual(string.Empty, GetString(ping, "playerId"));
            Assert.AreEqual(string.Empty, GetString(ping, "action"));
            Assert.AreEqual(0L, GetLong(ping, "sinceSeq"));
            Assert.AreEqual(1700000004000L, GetLong(ping, "clientTimeMs"));
            Assert.AreEqual(string.Empty, GetString(ping, "payloadJson"));
        }

        [Test]
        public void PvPRealtimeProtocol_ParseServerEnvelopeType_AndTryParseServerEnvelope()
        {
            Assert.AreEqual(PvPWsServerMessageType.MatchState, PvPRealtimeProtocol.ParseServerEnvelopeType("match_state"));
            Assert.AreEqual(PvPWsServerMessageType.ActionApplied, PvPRealtimeProtocol.ParseServerEnvelopeType("action_applied"));
            Assert.AreEqual(PvPWsServerMessageType.MatchFinished, PvPRealtimeProtocol.ParseServerEnvelopeType("match_finished"));
            Assert.AreEqual(PvPWsServerMessageType.Presence, PvPRealtimeProtocol.ParseServerEnvelopeType("presence"));
            Assert.AreEqual(PvPWsServerMessageType.Pong, PvPRealtimeProtocol.ParseServerEnvelopeType("pong"));
            Assert.AreEqual(PvPWsServerMessageType.Error, PvPRealtimeProtocol.ParseServerEnvelopeType("error"));
            Assert.AreEqual(PvPWsServerMessageType.MatchState, PvPRealtimeProtocol.ParseServerEnvelopeType("  MATCH_STATE "));
            Assert.AreEqual(PvPWsServerMessageType.Unknown, PvPRealtimeProtocol.ParseServerEnvelopeType("invalid_kind"));
            Assert.AreEqual(PvPWsServerMessageType.Unknown, PvPRealtimeProtocol.ParseServerEnvelopeType(null));
            Assert.AreEqual(PvPWsServerMessageType.Unknown, PvPRealtimeProtocol.ParseServerEnvelopeType("   "));

            PvPWsServerEnvelope env;
            Assert.IsFalse(PvPRealtimeProtocol.TryParseServerEnvelope(null, out env));
            Assert.IsNull(env);
            Assert.IsFalse(PvPRealtimeProtocol.TryParseServerEnvelope("   ", out env));
            Assert.IsFalse(PvPRealtimeProtocol.TryParseServerEnvelope("[]", out env));
            Assert.IsFalse(PvPRealtimeProtocol.TryParseServerEnvelope("{bad", out env));
            Assert.IsFalse(PvPRealtimeProtocol.TryParseServerEnvelope("{\"type\":123}", out env));
            Assert.IsFalse(PvPRealtimeProtocol.TryParseServerEnvelope("{\"type\":\"pong\"", out env));
            Assert.IsFalse(PvPRealtimeProtocol.TryParseServerEnvelope("{\"type\":\"pong\" \"seq\":1}", out env));

            // Nested match object and eventsSince array (with escaped quotes and braces inside strings)
            const string matchStateRaw =
                "{\"type\":\"match_state\",\"matchId\":\"m-42\",\"seq\":12," +
                "\"match\":{\"status\":\"active\",\"note\":\"a\\\"{b}]c\"}," +
                "\"eventsSince\":[{\"seq\":11,\"action\":\"move\"},{\"seq\":12,\"action\":\"hit\"}]}";
            Assert.IsTrue(PvPRealtimeProtocol.TryParseServerEnvelope(matchStateRaw, out env));
            Assert.AreEqual(PvPWsServerMessageType.MatchState, PvPRealtimeProtocol.ParseServerEnvelopeType(env.type));
            Assert.AreEqual("m-42", env.matchId);
            Assert.AreEqual(12, env.seq);
            Assert.AreEqual(matchStateRaw, env.rawJson);

            // Presence envelope
            Assert.IsTrue(PvPRealtimeProtocol.TryParseServerEnvelope(
                "{\"type\":\"presence\",\"matchId\":\"m-42\",\"playerId\":\"p-1\",\"online\":true,\"connections\":2}",
                out env));
            Assert.AreEqual("p-1", env.playerId);
            Assert.IsTrue(env.online);
            Assert.AreEqual(2, env.connections);

            // Match finished envelope with skipped eloDelta object
            Assert.IsTrue(PvPRealtimeProtocol.TryParseServerEnvelope(
                "{\"type\":\"match_finished\",\"matchId\":\"m-42\",\"winnerId\":\"p-1\",\"seq\":19,\"eloDelta\":{\"winnerDelta\":18,\"loserDelta\":-18}}",
                out env));
            Assert.AreEqual("p-1", env.winnerId);
            Assert.AreEqual(19, env.seq);

            // Pong envelope with 64-bit timestamps
            Assert.IsTrue(PvPRealtimeProtocol.TryParseServerEnvelope(
                "{\"type\":\"pong\",\"clientTimeMs\":1700000000123,\"serverTimeMs\":1700000000456}",
                out env));
            Assert.AreEqual(1700000000123L, env.clientTimeMs);
            Assert.AreEqual(1700000000456L, env.serverTimeMs);

            // Error envelope fallback + unicode escape decoding + explicit message precedence
            Assert.IsTrue(PvPRealtimeProtocol.TryParseServerEnvelope(
                "{\"type\":\"error\",\"code\":\"unauthorized\",\"error\":\"bad token \\u00e9\\nretry\"}",
                out env));
            Assert.AreEqual("unauthorized", env.code);
            Assert.AreEqual("bad token \u00e9\nretry", env.message);

            Assert.IsTrue(PvPRealtimeProtocol.TryParseServerEnvelope(
                "{\"type\":\"error\",\"code\":\"bad_req\",\"message\":\"explicit\",\"error\":\"fallback\",\"matchId\":null}",
                out env));
            Assert.AreEqual("explicit", env.message);
            Assert.AreEqual(string.Empty, env.matchId);
        }

        [Test]
        public void PvPRealtimeProtocol_ValidatePayloadSize_Enforces16KbUtf8Boundary()
        {
            Assert.IsFalse(PvPRealtimeProtocol.ValidatePayloadSize(null));
            Assert.AreEqual(0, PvPRealtimeProtocol.GetPayloadByteCount(null));
            Assert.IsTrue(PvPRealtimeProtocol.ValidatePayloadSize(string.Empty));
            Assert.AreEqual(0, PvPRealtimeProtocol.GetPayloadByteCount(string.Empty));

            string asciiExact = new string('a', PvPRealtimeProtocol.MaxPayloadBytes);
            string asciiOver = new string('a', PvPRealtimeProtocol.MaxPayloadBytes + 1);
            Assert.AreEqual(16384, PvPRealtimeProtocol.GetPayloadByteCount(asciiExact));
            Assert.IsTrue(PvPRealtimeProtocol.ValidatePayloadSize(asciiExact));
            Assert.AreEqual(16385, PvPRealtimeProtocol.GetPayloadByteCount(asciiOver));
            Assert.IsFalse(PvPRealtimeProtocol.ValidatePayloadSize(asciiOver));

            // 2-byte UTF-8 character (U+00E9)
            string twoByteExact = new string('\u00e9', 8192);
            string twoByteOver = twoByteExact + "a";
            Assert.AreEqual(8192, twoByteExact.Length);
            Assert.AreEqual(16384, PvPRealtimeProtocol.GetPayloadByteCount(twoByteExact));
            Assert.IsTrue(PvPRealtimeProtocol.ValidatePayloadSize(twoByteExact));
            Assert.AreEqual(16385, PvPRealtimeProtocol.GetPayloadByteCount(twoByteOver));
            Assert.IsFalse(PvPRealtimeProtocol.ValidatePayloadSize(twoByteOver));

            // 3-byte UTF-8 character (U+4E2D)
            string threeByteExact = new string('\u4e2d', 5461) + "a";
            string threeByteOver = new string('\u4e2d', 5461) + "ab";
            Assert.AreEqual(16384, PvPRealtimeProtocol.GetPayloadByteCount(threeByteExact));
            Assert.IsTrue(PvPRealtimeProtocol.ValidatePayloadSize(threeByteExact));
            Assert.AreEqual(16385, PvPRealtimeProtocol.GetPayloadByteCount(threeByteOver));
            Assert.IsFalse(PvPRealtimeProtocol.ValidatePayloadSize(threeByteOver));
        }

        // =====================================================================
        // 2) PvPWebSocketClient & Server Contract Tests
        // =====================================================================

        [Test]
        public void PvPRealtimeContract_ClientServerFilesExist_NoDictionaryInCore_NoNewNpmDeps()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string repoRoot = ResolveRepoRoot(assetsRoot);

            string protocolPath = CombineRel(assetsRoot, "Scripts/Core/PvP/PvPRealtimeProtocol.cs");
            string protocolMetaPath = protocolPath + ".meta";
            string clientPath = CombineRel(assetsRoot, "Scripts/Backend/PvPWebSocketClient.cs");
            string clientMetaPath = clientPath + ".meta";
            string serverWsPath = CombineRel(repoRoot, "Server/pvp_websocket.mjs");
            string serverMainPath = CombineRel(repoRoot, "Server/server.mjs");
            string packageJsonPath = CombineRel(repoRoot, "Server/package.json");

            string protocolSource = ReadUtf8(protocolPath);
            string clientSource = ReadUtf8(clientPath);
            string serverWsSource = ReadUtf8(serverWsPath);
            string serverMainSource = ReadUtf8(serverMainPath);
            string packageJsonText = ReadUtf8(packageJsonPath);

            AssertPureLf(protocolSource, "PvPRealtimeProtocol.cs");
            AssertPureAscii(protocolSource, "PvPRealtimeProtocol.cs");
            AssertPureLf(clientSource, "PvPWebSocketClient.cs");
            AssertPureAscii(clientSource, "PvPWebSocketClient.cs");
            AssertPureLf(serverWsSource, "Server/pvp_websocket.mjs");
            AssertNoForbiddenUnicodeIcons(serverWsSource, "Server/pvp_websocket.mjs");

            string protocolGuid = ExtractValidLowercaseGuid(protocolMetaPath);
            string clientGuid = ExtractValidLowercaseGuid(clientMetaPath);
            Assert.AreNotEqual(protocolGuid, clientGuid, "PvPRealtimeProtocol and PvPWebSocketClient GUIDs must differ.");

            string protocolCode = StripCSharpComments(protocolSource);
            Assert.IsFalse(DictionaryTokenRx.IsMatch(protocolCode),
                "PvPRealtimeProtocol.cs must not reference Dictionary types.");
            Assert.IsFalse(EngineTokenRx.IsMatch(protocolCode),
                "PvPRealtimeProtocol.cs must remain engine-free pure Core.");

            string clientCode = StripCSharpComments(clientSource);
            StringAssert.Contains("PvPRealtimeProtocol", clientCode);
            StringAssert.Contains("ClientWebSocket", clientCode);
            StringAssert.Contains("ShouldPollFallback", clientCode);
            StringAssert.Contains("public void Tick(", clientCode);
            StringAssert.Contains("public bool Subscribe(", clientCode);
            StringAssert.Contains("public bool SendAction(", clientCode);
            StringAssert.Contains("public void Dispose()", clientCode);
            StringAssert.Contains("UNITY_SERVER", clientCode);
            StringAssert.Contains("UNITY_WEBGL", clientCode);

            // Server WebSocket helper uses only Node built-in modules and exposes expected contract
            StringAssert.Contains("export function attachPvPWebSocketServer", serverWsSource);
            StringAssert.Contains("PVP_WS_DEFAULT_PATH = '/ws/pvp'", serverWsSource);
            StringAssert.Contains("PVP_WS_DEFAULT_HEARTBEAT_MS = 25000", serverWsSource);
            StringAssert.Contains("PVP_WS_MAX_PAYLOAD_BYTES = 16384", serverWsSource);
            StringAssert.Contains("PVP_WS_MAX_CONNECTIONS_PER_KEY = 4", serverWsSource);

            MatchCollection imports = ImportSpecifierRx.Matches(serverWsSource);
            Assert.Greater(imports.Count, 0, "Expected Node built-in imports in Server/pvp_websocket.mjs.");
            for (int i = 0; i < imports.Count; i++)
            {
                string spec = imports[i].Groups[1].Value;
                Assert.IsTrue(spec.StartsWith("node:", StringComparison.Ordinal),
                    "Server/pvp_websocket.mjs must import only node: built-ins, found: " + spec);
            }

            StringAssert.Contains("./pvp_websocket.mjs", serverMainSource);
            StringAssert.Contains("attachPvPWebSocketServer", serverMainSource);
            StringAssert.Contains("applyPvPMatchAction", serverMainSource);
            StringAssert.Contains("broadcastMatchUpdate", serverMainSource);

            // Zero new npm dependencies in Server/package.json
            Dictionary<string, object> pkg = ParseJsonObject(packageJsonText);
            Assert.IsTrue(pkg.ContainsKey("dependencies"), "Server/package.json missing dependencies object.");
            var deps = pkg["dependencies"] as Dictionary<string, object>;
            Assert.IsNotNull(deps, "Server/package.json dependencies must be an object.");
            Assert.AreEqual(2, deps.Count, "Server/package.json must not add new runtime npm dependencies.");
            Assert.IsTrue(deps.ContainsKey("argon2"), "Missing baseline dependency argon2.");
            Assert.IsTrue(deps.ContainsKey("better-sqlite3"), "Missing baseline dependency better-sqlite3.");
            Assert.IsFalse(pkg.ContainsKey("devDependencies"), "Server/package.json must not add devDependencies.");
        }

        // =====================================================================
        // 3) VoiceDubbingManifestCatalog Tests
        // =====================================================================

        [Test]
        public void VoiceDubbingManifest_MatchesCatalog_AllPathsValid_ZeroCollisions()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string repoRoot = ResolveRepoRoot(assetsRoot);

            string catalogCsPath = CombineRel(assetsRoot, "Scripts/Core/Audio/VoiceDubbingManifestCatalog.cs");
            string catalogCsText = ReadUtf8(catalogCsPath);
            AssertPureLf(catalogCsText, "VoiceDubbingManifestCatalog.cs");
            AssertPureAscii(catalogCsText, "VoiceDubbingManifestCatalog.cs");
            ExtractValidLowercaseGuid(catalogCsPath + ".meta");

            string catalogCode = StripCSharpComments(catalogCsText);
            Assert.IsFalse(DictionaryTokenRx.IsMatch(catalogCode),
                "VoiceDubbingManifestCatalog.cs must not reference Dictionary types.");
            Assert.IsFalse(EngineTokenRx.IsMatch(catalogCode),
                "VoiceDubbingManifestCatalog.cs must remain engine-free pure Core.");

            string generatorPath = CombineRel(repoRoot, "Server/scripts/generate_voice_dubbing.mjs");
            Assert.IsTrue(File.Exists(generatorPath), "Missing voice dubbing generator script: " + generatorPath);
            Assert.Greater(new FileInfo(generatorPath).Length, 0L);

            string manifestPath = CombineRel(repoRoot, VoiceDubbingManifestCatalog.ManifestRelativePath);
            string manifestRaw = ReadUtf8(manifestPath);
            AssertPureLf(manifestRaw, "voice_lines_manifest.json");
            AssertNoForbiddenUnicodeIcons(manifestRaw, "voice_lines_manifest.json");

            VoiceDubbingManifest manifest = ParseVoiceManifest(ParseJsonObject(manifestRaw));

            Assert.AreEqual(1, manifest.schemaVersion);
            Assert.AreEqual(VoiceDubbingManifestCatalog.SchemaVersion, manifest.schemaVersion);
            Assert.IsFalse(string.IsNullOrWhiteSpace(manifest.catalogId));
            Assert.AreEqual(VoiceDubbingManifestCatalog.OutputDirectoryRelativePath, manifest.outputDirectory);
            Assert.AreEqual(VoiceDubbingManifestCatalog.ResourcesVoicesPrefix, manifest.resourcesPrefix);
            Assert.AreEqual(VoiceDubbingManifestCatalog.DefaultModelId, manifest.defaultModelId);
            Assert.AreEqual(VoiceDubbingManifestCatalog.OutputExtension, manifest.outputExtension);

            string[] expectedLangs = VoiceDubbingManifestCatalog.GetSupportedLanguageCodes();
            string[] expectedSuffixes = VoiceDubbingManifestCatalog.GetSupportedLanguageSuffixes();
            Assert.AreEqual(7, expectedLangs.Length);
            Assert.AreEqual(expectedLangs.Length, manifest.languages.Length);
            for (int i = 0; i < expectedLangs.Length; i++)
            {
                Assert.AreEqual(expectedLangs[i], manifest.languages[i]);
                Assert.AreEqual("_" + expectedLangs[i], expectedSuffixes[i]);
            }

            string[] expectedProfiles = VoiceDubbingManifestCatalog.GetVerifiedVoiceProfileKeys();
            Assert.AreEqual(14, expectedProfiles.Length);
            Assert.AreEqual(VoiceDubbingManifestCatalog.ExpectedProfileCount, manifest.profiles.Length);
            Assert.AreEqual(14, manifest.profiles.Length);

            string elevenLabsPath = CombineRel(repoRoot, "Server/elevenlabs_voice.mjs");
            string elevenLabsText = ReadUtf8(elevenLabsPath);
            for (int i = 0; i < manifest.profiles.Length; i++)
            {
                VoiceDubbingProfileEntry p = manifest.profiles[i];
                Assert.IsNotNull(p);
                Assert.IsTrue(VoiceDubbingManifestCatalog.IsVerifiedVoiceProfileKey(p.key),
                    "Unverified profile key: " + p.key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.voiceId), "Missing voiceId for profile: " + p.key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.characterId), "Missing characterId for profile: " + p.key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.name), "Missing name for profile: " + p.key);
                Assert.IsTrue(p.stability >= 0f && p.stability <= 1f, "Invalid stability for: " + p.key);
                Assert.IsTrue(p.similarityBoost >= 0f && p.similarityBoost <= 1f, "Invalid similarityBoost for: " + p.key);
                Assert.IsTrue(p.style >= 0f && p.style <= 1f, "Invalid style for: " + p.key);
                Assert.IsTrue(Regex.IsMatch(elevenLabsText, @"(?m)^\s*" + Regex.Escape(p.key) + @"\s*:\s*\{"),
                    "Profile key missing from Server/elevenlabs_voice.mjs: " + p.key);
            }

            string[] expectedLineIds = VoiceDubbingManifestCatalog.GetPriorityLineIds();
            Assert.AreEqual(28, expectedLineIds.Length);
            Assert.AreEqual(VoiceDubbingManifestCatalog.PriorityLineCount, manifest.lines.Length);
            Assert.AreEqual(196, VoiceDubbingManifestCatalog.TotalPlannedClipCount);

            var expectedLineSet = new HashSet<string>(expectedLineIds, StringComparer.Ordinal);
            var actualLineSet = new HashSet<string>(StringComparer.Ordinal);

            string[] validationErrors;
            bool isValid = VoiceDubbingManifestCatalog.ValidateManifest(manifest, out validationErrors);
            Assert.IsTrue(isValid, "ValidateManifest failed: " + string.Join("; ", validationErrors));
            Assert.IsEmpty(validationErrors);

            string voicesDir = CombineRel(assetsRoot, "Resources/Audio/Voices");
            Assert.IsTrue(Directory.Exists(voicesDir), "Existing Resources/Audio/Voices directory missing.");

            var existingFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var existingStems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] existingFiles = Directory.GetFiles(voicesDir);
            for (int i = 0; i < existingFiles.Length; i++)
            {
                string fileName = Path.GetFileName(existingFiles[i]);
                if (fileName.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                    continue;
                existingFileNames.Add(fileName);
                existingStems.Add(Path.GetFileNameWithoutExtension(fileName));
            }
            Assert.Greater(existingFileNames.Count, 0, "Expected existing voice clips in Resources/Audio/Voices.");

            var plannedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var plannedStems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            GameLanguage[] enumLangs =
            {
                GameLanguage.BR, GameLanguage.PT, GameLanguage.EN,
                GameLanguage.FR, GameLanguage.AL, GameLanguage.CH, GameLanguage.AR
            };

            for (int i = 0; i < manifest.lines.Length; i++)
            {
                VoiceDubbingLineEntry line = manifest.lines[i];
                Assert.IsTrue(actualLineSet.Add(line.outputStem), "Duplicate outputStem: " + line.outputStem);
                Assert.IsTrue(expectedLineSet.Contains(line.outputStem),
                    "Manifest line not in VoiceDubbingManifestCatalog.GetPriorityLineIds: " + line.outputStem);

                for (int l = 0; l < expectedLangs.Length; l++)
                {
                    string langCode = expectedLangs[l];
                    string suffix = expectedSuffixes[l];
                    string text = line.text.GetText(langCode);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(text),
                        "Empty localized text for " + line.outputStem + " [" + langCode + "]");
                    AssertNoForbiddenUnicodeIcons(text, line.outputStem + "_" + langCode);

                    string expectedResPath = "Audio/Voices/" + line.outputStem + suffix;
                    string fromCode = VoiceDubbingManifestCatalog.BuildResourcePath(line.outputStem, langCode);
                    string fromSuffix = VoiceDubbingManifestCatalog.BuildResourcePath(line.outputStem, suffix);
                    string fromEnum = VoiceDubbingManifestCatalog.BuildResourcePath(line.outputStem, enumLangs[l]);

                    Assert.AreEqual(expectedResPath, fromCode);
                    Assert.AreEqual(expectedResPath, fromSuffix);
                    Assert.AreEqual(expectedResPath, fromEnum);
                    Assert.IsTrue(VoiceDubbingManifestCatalog.ValidateVoiceServicePath(fromCode));

                    string expectedFileRel = "Game/Assets/Resources/Audio/Voices/" + line.outputStem + suffix + ".mp3";
                    string actualFileRel = VoiceDubbingManifestCatalog.BuildOutputFileRelativePath(line.outputStem, langCode);
                    Assert.AreEqual(expectedFileRel, actualFileRel);

                    string plannedName = line.outputStem + suffix + ".mp3";
                    string plannedStem = line.outputStem + suffix;
                    Assert.IsTrue(plannedFiles.Add(plannedName), "Duplicate planned filename: " + plannedName);
                    Assert.IsTrue(plannedStems.Add(plannedStem), "Duplicate planned stem: " + plannedStem);
                    Assert.IsFalse(existingFileNames.Contains(plannedName),
                        "Planned clip collides with existing file: " + plannedName);
                    Assert.IsFalse(existingStems.Contains(plannedStem),
                        "Planned clip stem collides with existing audio asset: " + plannedStem);
                }
            }

            Assert.AreEqual(196, plannedFiles.Count);
        }

        [Test]
        public void VoiceDubbingManifestCatalog_PathValidation_RejectsUnsafeInputsAndDedupsSuffix()
        {
            Assert.AreEqual(
                "Audio/Voices/vo_prologue_opening_cocoon_br",
                VoiceDubbingManifestCatalog.BuildResourcePath("vo_prologue_opening_cocoon_br", "_br"));

            string resPath;
            string err;
            Assert.IsFalse(VoiceDubbingManifestCatalog.TryResolveVoiceServiceResourcePath("../evil", "_br", out resPath, out err));
            Assert.IsFalse(VoiceDubbingManifestCatalog.TryResolveVoiceServiceResourcePath("vo_a/b", "_br", out resPath, out err));
            Assert.IsFalse(VoiceDubbingManifestCatalog.TryResolveVoiceServiceResourcePath("vo_test.mp3", "_br", out resPath, out err));
            Assert.IsFalse(VoiceDubbingManifestCatalog.TryResolveVoiceServiceResourcePath("bad_prefix", "_br", out resPath, out err));
            Assert.IsFalse(VoiceDubbingManifestCatalog.TryResolveVoiceServiceResourcePath("vo_test", "_jp", out resPath, out err));
            Assert.IsFalse(VoiceDubbingManifestCatalog.ValidateVoiceServicePath("Audio/Voices/vo_test_br.mp3"));
            Assert.IsFalse(VoiceDubbingManifestCatalog.ValidateVoiceServicePath("Audio/Voices/sub/vo_test_br"));
            Assert.IsFalse(VoiceDubbingManifestCatalog.ValidateVoiceServicePath("Audio/Voices/vo__br"));
            Assert.Throws<ArgumentException>(() => VoiceDubbingManifestCatalog.BuildResourcePath("vo_test", "jp"));
        }

        // =====================================================================
        // 4) Authored Hero Poses & Blender 4.0.2 Audit Verification
        // =====================================================================

        [Test]
        public void AuthoredPoses_All35IdleAuthoredFbxExistWithValidMetasAndAuditDoc()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string repoRoot = ResolveRepoRoot(assetsRoot);
            string heroAnimDir = CombineRel(assetsRoot, "Resources/Animations/Hero");
            Assert.IsTrue(Directory.Exists(heroAnimDir), "Hero animations directory missing: " + heroAnimDir);

            string[] fbxFiles = Directory.GetFiles(heroAnimDir, "Idle_Authored_*.fbx", SearchOption.TopDirectoryOnly);
            string[] metaFiles = Directory.GetFiles(heroAnimDir, "Idle_Authored_*.fbx.meta", SearchOption.TopDirectoryOnly);
            Array.Sort(fbxFiles, StringComparer.Ordinal);
            Array.Sort(metaFiles, StringComparer.Ordinal);

            Assert.AreEqual(ExpectedIdleAuthoredCount, fbxFiles.Length,
                "Expected exactly 35 Idle_Authored_*.fbx files.");
            Assert.AreEqual(ExpectedIdleAuthoredCount, metaFiles.Length,
                "Expected exactly 35 Idle_Authored_*.fbx.meta files.");

            var seenGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            bool foundArconteEter = false;
            bool foundPrince = false;
            bool foundPrincess = false;

            for (int i = 0; i < fbxFiles.Length; i++)
            {
                string fbxPath = fbxFiles[i];
                string fileName = Path.GetFileName(fbxPath);
                long bytes = new FileInfo(fbxPath).Length;
                Assert.Greater(bytes, MinIdleFbxBytes,
                    "Idle_Authored FBX unexpectedly small: " + fileName + " (" + bytes + " bytes)");
                AssertFbxBinaryMagic(fbxPath);

                string metaPath = fbxPath + ".meta";
                string guid = ExtractValidLowercaseGuid(metaPath);
                Assert.IsFalse(seenGuids.ContainsKey(guid),
                    "Duplicate Idle_Authored GUID " + guid + " between " +
                    (seenGuids.ContainsKey(guid) ? seenGuids[guid] : string.Empty) + " and " + fileName);
                seenGuids[guid] = fileName;

                string metaText = File.ReadAllText(metaPath, Encoding.UTF8);
                Assert.IsTrue(Regex.IsMatch(metaText, @"(?m)^ModelImporter:\s*$"),
                    "Meta missing ModelImporter header: " + fileName);
                Assert.IsTrue(Regex.IsMatch(metaText, @"(?m)^\s*firstFrame:\s*1\b"),
                    "Meta missing firstFrame: 1 for " + fileName);
                Assert.IsTrue(Regex.IsMatch(metaText, @"(?m)^\s*lastFrame:\s*204\b"),
                    "Meta missing lastFrame: 204 for " + fileName);
                Assert.IsTrue(Regex.IsMatch(metaText, @"(?m)^\s*loopTime:\s*1\b"),
                    "Meta missing loopTime: 1 for " + fileName);
                Assert.IsTrue(Regex.IsMatch(metaText, @"(?m)^\s*takeName:\s*Scene\b"),
                    "Meta missing takeName: Scene for " + fileName);

                if (string.Equals(fileName, "Idle_Authored_arconte_eter.fbx", StringComparison.Ordinal))
                {
                    foundArconteEter = true;
                    Assert.AreEqual(ExpectedArconteEterGuid, guid,
                        "Unexpected GUID for Idle_Authored_arconte_eter.fbx.meta");
                }
                else if (string.Equals(fileName, "Idle_Authored_hero_prince_anu.fbx", StringComparison.Ordinal))
                {
                    foundPrince = true;
                }
                else if (string.Equals(fileName, "Idle_Authored_hero_princess_anu.fbx", StringComparison.Ordinal))
                {
                    foundPrincess = true;
                }
            }

            Assert.AreEqual(ExpectedIdleAuthoredCount, seenGuids.Count);
            Assert.IsTrue(foundArconteEter, "Missing Idle_Authored_arconte_eter.fbx");
            Assert.IsTrue(foundPrince, "Missing Idle_Authored_hero_prince_anu.fbx");
            Assert.IsTrue(foundPrincess, "Missing Idle_Authored_hero_princess_anu.fbx");

            string auditScriptPath = CombineRel(repoRoot, "BlenderSource/Scripts/audit_authored_poses_and_fingers.py");
            string auditScriptText = ReadUtf8(auditScriptPath);
            Assert.Greater(auditScriptText.Length, 1000, "Audit script unexpectedly short.");
            AssertPureLf(auditScriptText, "audit_authored_poses_and_fingers.py");
            AssertPureAscii(auditScriptText, "audit_authored_poses_and_fingers.py");

            string statusDocPath = CombineRel(repoRoot, "docs/hero_pose_pipeline/CHARACTER_POSE_STATUS.md");
            string statusDocText = ReadUtf8(statusDocPath);
            AssertPureLf(statusDocText, "CHARACTER_POSE_STATUS.md");
            AssertNoForbiddenUnicodeIcons(statusDocText, "CHARACTER_POSE_STATUS.md");

            StringAssert.Contains("2026-12-31", statusDocText);
            StringAssert.Contains("Blender 4.0.2", statusDocText);
            StringAssert.Contains("35/35", statusDocText);
            StringAssert.Contains("audit_authored_poses_and_fingers.py", statusDocText);
            StringAssert.Contains("arconte_eter", statusDocText);
            StringAssert.Contains("Op\u00e7\u00e3o A", statusDocText);
            StringAssert.Contains("Unity 6.7", statusDocText);
        }

        // =====================================================================
        // Pure-Core Minimal JSON Parser (zero external deps, C# 9.0)
        // =====================================================================

        private static Dictionary<string, object> ParseJsonObject(string json)
        {
            object parsed = MiniJsonParser.Parse(json);
            var obj = parsed as Dictionary<string, object>;
            Assert.IsNotNull(obj, "Expected top-level JSON object.");
            return obj;
        }

        private static string GetString(Dictionary<string, object> obj, string key)
        {
            Assert.IsTrue(obj.ContainsKey(key), "Missing JSON key: " + key);
            object val = obj[key];
            if (val == null) return string.Empty;
            var str = val as string;
            Assert.IsNotNull(str, "Expected string JSON value for key: " + key);
            return str;
        }

        private static int GetInt(Dictionary<string, object> obj, string key)
        {
            return (int)GetLong(obj, key);
        }

        private static long GetLong(Dictionary<string, object> obj, string key)
        {
            Assert.IsTrue(obj.ContainsKey(key), "Missing JSON key: " + key);
            Assert.IsTrue(obj[key] is double, "Expected numeric JSON value for key: " + key);
            return Convert.ToInt64((double)obj[key], CultureInfo.InvariantCulture);
        }

        private static float GetFloat(Dictionary<string, object> obj, string key)
        {
            Assert.IsTrue(obj.ContainsKey(key), "Missing JSON key: " + key);
            Assert.IsTrue(obj[key] is double, "Expected numeric JSON value for key: " + key);
            return Convert.ToSingle((double)obj[key], CultureInfo.InvariantCulture);
        }

        private static string[] GetStringArray(Dictionary<string, object> obj, string key)
        {
            Assert.IsTrue(obj.ContainsKey(key), "Missing JSON key: " + key);
            var list = obj[key] as List<object>;
            Assert.IsNotNull(list, "Expected array JSON value for key: " + key);
            var result = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i] as string;
                Assert.IsNotNull(item, "Expected string item in array " + key + "[" + i + "]");
                result[i] = item;
            }
            return result;
        }

        private static VoiceDubbingManifest ParseVoiceManifest(Dictionary<string, object> root)
        {
            var manifest = new VoiceDubbingManifest
            {
                schemaVersion = GetInt(root, "schemaVersion"),
                catalogId = GetString(root, "catalogId"),
                description = GetString(root, "description"),
                outputDirectory = GetString(root, "outputDirectory"),
                resourcesPrefix = GetString(root, "resourcesPrefix"),
                defaultModelId = GetString(root, "defaultModelId"),
                outputExtension = GetString(root, "outputExtension"),
                languages = GetStringArray(root, "languages")
            };

            var profilesList = root["profiles"] as List<object>;
            Assert.IsNotNull(profilesList, "Manifest profiles must be an array.");
            manifest.profiles = new VoiceDubbingProfileEntry[profilesList.Count];
            for (int i = 0; i < profilesList.Count; i++)
            {
                var po = profilesList[i] as Dictionary<string, object>;
                Assert.IsNotNull(po, "Manifest profiles[" + i + "] must be an object.");
                manifest.profiles[i] = new VoiceDubbingProfileEntry
                {
                    key = GetString(po, "key"),
                    characterId = GetString(po, "characterId"),
                    name = GetString(po, "name"),
                    gender = GetString(po, "gender"),
                    voiceId = GetString(po, "voiceId"),
                    stability = GetFloat(po, "stability"),
                    similarityBoost = GetFloat(po, "similarityBoost"),
                    style = GetFloat(po, "style")
                };
            }

            var linesList = root["lines"] as List<object>;
            Assert.IsNotNull(linesList, "Manifest lines must be an array.");
            manifest.lines = new VoiceDubbingLineEntry[linesList.Count];
            for (int i = 0; i < linesList.Count; i++)
            {
                var lo = linesList[i] as Dictionary<string, object>;
                Assert.IsNotNull(lo, "Manifest lines[" + i + "] must be an object.");
                var to = lo["text"] as Dictionary<string, object>;
                Assert.IsNotNull(to, "Manifest lines[" + i + "].text must be an object.");
                manifest.lines[i] = new VoiceDubbingLineEntry
                {
                    id = GetString(lo, "id"),
                    scene = GetString(lo, "scene"),
                    speaker = GetString(lo, "speaker"),
                    profileId = GetString(lo, "profileId"),
                    outputStem = GetString(lo, "outputStem"),
                    priority = GetInt(lo, "priority"),
                    sourceRef = GetString(lo, "sourceRef"),
                    text = new VoiceDubbingLocalizedText
                    {
                        br = GetString(to, "br"),
                        pt = GetString(to, "pt"),
                        en = GetString(to, "en"),
                        fr = GetString(to, "fr"),
                        al = GetString(to, "al"),
                        ch = GetString(to, "ch"),
                        ar = GetString(to, "ar")
                    }
                };
            }

            return manifest;
        }

        private sealed class MiniJsonParser
        {
            private readonly string _src;
            private int _pos;

            private MiniJsonParser(string src)
            {
                _src = src;
                _pos = 0;
            }

            public static object Parse(string json)
            {
                Assert.IsNotNull(json, "Cannot parse null JSON.");
                var parser = new MiniJsonParser(json);
                object value = parser.ReadValue();
                parser.SkipWs();
                Assert.AreEqual(parser._src.Length, parser._pos, "Trailing characters in JSON at index " + parser._pos);
                return value;
            }

            private void SkipWs()
            {
                while (_pos < _src.Length)
                {
                    char c = _src[_pos];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                        _pos++;
                    else
                        break;
                }
            }

            private object ReadValue()
            {
                SkipWs();
                Assert.Less(_pos, _src.Length, "Unexpected end of JSON.");
                char c = _src[_pos];
                if (c == '{') return ReadObject();
                if (c == '[') return ReadArray();
                if (c == '"') return ReadString();
                if (c == 't') { ExpectLiteral("true"); return true; }
                if (c == 'f') { ExpectLiteral("false"); return false; }
                if (c == 'n') { ExpectLiteral("null"); return null; }
                return ReadNumber();
            }

            private void ExpectLiteral(string literal)
            {
                Assert.IsTrue(_pos + literal.Length <= _src.Length &&
                    string.Compare(_src, _pos, literal, 0, literal.Length, StringComparison.Ordinal) == 0,
                    "Expected JSON literal '" + literal + "' at index " + _pos);
                _pos += literal.Length;
            }

            private Dictionary<string, object> ReadObject()
            {
                _pos++;
                var map = new Dictionary<string, object>(StringComparer.Ordinal);
                SkipWs();
                if (_pos < _src.Length && _src[_pos] == '}')
                {
                    _pos++;
                    return map;
                }

                while (true)
                {
                    SkipWs();
                    string key = ReadString();
                    SkipWs();
                    Assert.IsTrue(_pos < _src.Length && _src[_pos] == ':', "Expected ':' in JSON object at " + _pos);
                    _pos++;
                    map[key] = ReadValue();
                    SkipWs();
                    Assert.Less(_pos, _src.Length, "Unterminated JSON object.");
                    char sep = _src[_pos++];
                    if (sep == '}')
                        return map;
                    Assert.AreEqual(',', sep, "Expected ',' or '}' in JSON object at " + (_pos - 1));
                }
            }

            private List<object> ReadArray()
            {
                _pos++;
                var list = new List<object>();
                SkipWs();
                if (_pos < _src.Length && _src[_pos] == ']')
                {
                    _pos++;
                    return list;
                }

                while (true)
                {
                    list.Add(ReadValue());
                    SkipWs();
                    Assert.Less(_pos, _src.Length, "Unterminated JSON array.");
                    char sep = _src[_pos++];
                    if (sep == ']')
                        return list;
                    Assert.AreEqual(',', sep, "Expected ',' or ']' in JSON array at " + (_pos - 1));
                }
            }

            private string ReadString()
            {
                Assert.IsTrue(_pos < _src.Length && _src[_pos] == '"', "Expected '\"' at index " + _pos);
                _pos++;
                var sb = new StringBuilder();
                while (_pos < _src.Length)
                {
                    char c = _src[_pos++];
                    if (c == '"')
                        return sb.ToString();
                    if (c != '\\')
                    {
                        sb.Append(c);
                        continue;
                    }
                    Assert.Less(_pos, _src.Length, "Unterminated JSON escape sequence.");
                    char esc = _src[_pos++];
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
                            Assert.LessOrEqual(_pos + 4, _src.Length, "Truncated \\u escape in JSON.");
                            int code = int.Parse(_src.Substring(_pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                            _pos += 4;
                            sb.Append((char)code);
                            break;
                        default:
                            Assert.Fail("Invalid JSON escape '\\" + esc + "' at " + (_pos - 1));
                            break;
                    }
                }
                Assert.Fail("Unterminated JSON string.");
                return string.Empty;
            }

            private double ReadNumber()
            {
                int start = _pos;
                if (_src[_pos] == '-') _pos++;
                while (_pos < _src.Length && _src[_pos] >= '0' && _src[_pos] <= '9') _pos++;
                if (_pos < _src.Length && _src[_pos] == '.')
                {
                    _pos++;
                    while (_pos < _src.Length && _src[_pos] >= '0' && _src[_pos] <= '9') _pos++;
                }
                if (_pos < _src.Length && (_src[_pos] == 'e' || _src[_pos] == 'E'))
                {
                    _pos++;
                    if (_pos < _src.Length && (_src[_pos] == '+' || _src[_pos] == '-')) _pos++;
                    while (_pos < _src.Length && _src[_pos] >= '0' && _src[_pos] <= '9') _pos++;
                }
                string token = _src.Substring(start, _pos - start);
                double parsed;
                Assert.IsTrue(double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed),
                    "Invalid JSON number '" + token + "' at " + start);
                return parsed;
            }
        }
    }
}
