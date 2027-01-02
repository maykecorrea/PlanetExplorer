using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Permanent pure-Core EditMode guard:
    /// 1) Parses the 28 guarded static binary FBX v7400 scene props (6 KharDun + 7 ScenarioPhase1 + 15 chest FBXs
    ///    across KharDun, Props, VaelMora, FerrumIX, NoZero, MiragemDeVidro, and SelvaVyr)
    ///    and verifies UnitScaleFactor == 100.0 (+/- 1e-3) with no Model Lcl Scaling near (100, 100, 100),
    ///    preventing PR #38's 100x shrink regression when scene instances override local scale.
    /// 2) Verifies deployment nginx SSE/WebSocket routes and smoke-test script presence.
    /// </summary>
    public sealed class StaticFbxUnitScaleGuardTests
    {
        private static readonly string[] RepairedStaticFbxPaths =
        {
            "Game/Assets/Resources/Models/KharDun/cave_entrance_arch_khardun.fbx",
            "Game/Assets/Resources/Models/KharDun/cavern_crystal_bridge.fbx",
            "Game/Assets/Resources/Models/KharDun/cavern_light_pillar_4sides.fbx",
            "Game/Assets/Resources/Models/KharDun/floor_inscription_tablet.fbx",
            "Game/Assets/Resources/Models/KharDun/super_treasure_chest_anu.fbx",
            "Game/Assets/Resources/Models/KharDun/treasure_chest_anu.fbx",
            "Game/Assets/Resources/Models/KharDun/treasure_chest_anu_open.fbx",
            "Game/Assets/Resources/Models/KharDun/wreckage_debris_03.fbx",
            "Game/Assets/Resources/Models/Props/super_treasure_chest_anu.fbx",
            "Game/Assets/Resources/Models/Props/treasure_chest_anu.fbx",
            "Game/Assets/Resources/Models/Props/treasure_chest_anu_hinged.fbx",
            "Game/Assets/Resources/Models/Props/treasure_chest_anu_open.fbx",
            "Game/Assets/Resources/Models/VaelMora/bau_reliquia.fbx",
            "Game/Assets/Resources/Models/FerrumIX/Interactives/chest_ferrum_supply.fbx",
            "Game/Assets/Resources/Models/FerrumIX/Interactives/super_chest_ferrum_vault.fbx",
            "Game/Assets/Resources/Models/NoZero/Props/chest_nozero_quantum_cache.fbx",
            "Game/Assets/Resources/Models/NoZero/Props/super_chest_nozero_metronome_vault.fbx",
            "Game/Assets/Resources/Models/MiragemDeVidro/Props/chest_miragem_reliquary.fbx",
            "Game/Assets/Resources/Models/MiragemDeVidro/Props/super_chest_miragem_oracle_vault.fbx",
            "Game/Assets/Resources/Models/SelvaVyr/Props/prop_vyr_dredge_super_chest.fbx",
            "Game/Assets/Resources/Models/SelvaVyr/Props/prop_vyr_spore_chest.fbx",
            "Game/Assets/Resources/Models/ScenarioPhase1/ruin_vm_serpent_altar.fbx",
            "Game/Assets/Resources/Models/ScenarioPhase1/ruin_vm_serpent_pillar.fbx",
            "Game/Assets/Resources/Models/ScenarioPhase1/ruin_vm_serpent_wall_arch.fbx",
            "Game/Assets/Resources/Models/ScenarioPhase1/ruin_vm_serpent_wall_broken.fbx",
            "Game/Assets/Resources/Models/ScenarioPhase1/ruin_vm_serpent_wall_corner.fbx",
            "Game/Assets/Resources/Models/ScenarioPhase1/ruin_vm_serpent_wall_straight.fbx",
            "Game/Assets/Resources/Models/ScenarioPhase1/ruin_vm_serpent_wall_tall.fbx"
        };

        private sealed class StaticFbxScaleInfo
        {
            public uint Version;
            public bool HasUnitScaleFactor;
            public double UnitScaleFactor;
            public readonly List<string> OverscaledModels = new List<string>();
        }

        private static string ResolveRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
            {
                if (Directory.Exists(Path.Combine(dir, "Game", "Assets"))
                    && Directory.Exists(Path.Combine(dir, "Server")))
                {
                    return dir;
                }
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Directory.GetCurrentDirectory();
        }

        private static StaticFbxScaleInfo ParseBinaryFbxScale(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            Assert.GreaterOrEqual(data.Length, 27, $"Truncated FBX file: {path}");

            string magic = Encoding.ASCII.GetString(data, 0, 21);
            Assert.AreEqual("Kaydara FBX Binary  \0", magic, $"Not a binary FBX file: {path}");

            uint version = BitConverter.ToUInt32(data, 23);
            Assert.GreaterOrEqual(version, 7400u, $"Expected FBX v7400+ in {path}, got v{version}");

            bool is64 = version >= 7500u;
            int headerSize = is64 ? 25 : 13;

            var info = new StaticFbxScaleInfo { Version = version };

            void ReadProperties(long offset, long count, List<object> outProps)
            {
                long p = offset;
                for (long i = 0; i < count; i++)
                {
                    if (p >= data.Length)
                        throw new InvalidDataException($"Unexpected EOF reading FBX properties in {path}");

                    char typeCode = (char)data[p++];
                    switch (typeCode)
                    {
                        case 'Y':
                            outProps.Add((double)BitConverter.ToInt16(data, (int)p));
                            p += 2;
                            break;
                        case 'C':
                            outProps.Add(data[p] != 0);
                            p += 1;
                            break;
                        case 'I':
                            outProps.Add((double)BitConverter.ToInt32(data, (int)p));
                            p += 4;
                            break;
                        case 'F':
                            outProps.Add((double)BitConverter.ToSingle(data, (int)p));
                            p += 4;
                            break;
                        case 'D':
                            outProps.Add(BitConverter.ToDouble(data, (int)p));
                            p += 8;
                            break;
                        case 'L':
                            outProps.Add((double)BitConverter.ToInt64(data, (int)p));
                            p += 8;
                            break;
                        case 'f':
                        case 'd':
                        case 'l':
                        case 'i':
                        case 'b':
                        {
                            uint compressedLen = BitConverter.ToUInt32(data, (int)p + 8);
                            p += 12 + compressedLen;
                            outProps.Add(null);
                            break;
                        }
                        case 'S':
                        {
                            uint strLen = BitConverter.ToUInt32(data, (int)p);
                            p += 4;
                            outProps.Add(Encoding.UTF8.GetString(data, (int)p, (int)strLen));
                            p += strLen;
                            break;
                        }
                        case 'R':
                        {
                            uint rawLen = BitConverter.ToUInt32(data, (int)p);
                            p += 4 + rawLen;
                            outProps.Add(null);
                            break;
                        }
                        default:
                            throw new InvalidDataException($"Unknown FBX property type '{typeCode}' in {path}");
                    }
                }
            }

            void Walk(long start, long end, string parentNode, string modelName)
            {
                long off = start;
                var props = new List<object>(8);
                while (off + headerSize <= end)
                {
                    long endOff;
                    long numProps;
                    long propLen;
                    if (is64)
                    {
                        endOff = BitConverter.ToInt64(data, (int)off);
                        numProps = BitConverter.ToInt64(data, (int)off + 8);
                        propLen = BitConverter.ToInt64(data, (int)off + 16);
                    }
                    else
                    {
                        endOff = BitConverter.ToUInt32(data, (int)off);
                        numProps = BitConverter.ToUInt32(data, (int)off + 4);
                        propLen = BitConverter.ToUInt32(data, (int)off + 8);
                    }

                    if (endOff == 0)
                        break;
                    if (endOff > end || endOff <= off)
                        throw new InvalidDataException($"Invalid FBX node boundary in {path} at offset {off}");

                    long nameOff = off + headerSize - 1;
                    byte nameLen = data[nameOff];
                    string name = Encoding.ASCII.GetString(data, (int)nameOff + 1, nameLen);
                    long propsStart = nameOff + 1 + nameLen;
                    long propsEnd = propsStart + propLen;

                    string nextParentNode = parentNode;
                    string nextModelName = modelName;

                    if (name == "Model" && numProps >= 2)
                    {
                        props.Clear();
                        ReadProperties(propsStart, numProps, props);
                        string rawName = props[1] as string ?? string.Empty;
                        int nulIdx = rawName.IndexOf('\0');
                        nextModelName = nulIdx >= 0 ? rawName.Substring(0, nulIdx) : rawName;
                        nextParentNode = "Model";
                    }
                    else if (name == "P" && numProps >= 5)
                    {
                        props.Clear();
                        ReadProperties(propsStart, numProps, props);
                        string propName = props[0] as string;
                        if (propName == "UnitScaleFactor" && props[4] is double usf)
                        {
                            info.HasUnitScaleFactor = true;
                            info.UnitScaleFactor = usf;
                        }
                        else if (propName == "Lcl Scaling"
                                 && parentNode == "Model"
                                 && numProps >= 7
                                 && props[4] is double sx
                                 && props[5] is double sy
                                 && props[6] is double sz)
                        {
                            if (IsNearHundred(sx) || IsNearHundred(sy) || IsNearHundred(sz))
                            {
                                info.OverscaledModels.Add($"{modelName} ({sx:F3}, {sy:F3}, {sz:F3})");
                            }
                        }
                    }

                    if (propsEnd < endOff && (name == "GlobalSettings"
                                              || name == "Properties70"
                                              || name == "Objects"
                                              || name == "Model"))
                    {
                        Walk(propsEnd, endOff, nextParentNode, nextModelName);
                    }

                    off = endOff;
                }
            }

            Walk(27, data.Length, string.Empty, string.Empty);
            return info;
        }

        private static bool IsNearHundred(double value)
        {
            return Math.Abs(Math.Abs(value) - 100.0) <= 2.0;
        }

        [Test]
        public void RepairedStaticSceneFbxFiles_UseUnitScaleFactor100AndNo100xModelLclScaling()
        {
            string repoRoot = ResolveRepoRoot();
            var failures = new List<string>();

            foreach (string relPath in RepairedStaticFbxPaths)
            {
                string fullPath = Path.Combine(repoRoot, relPath.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(fullPath))
                {
                    failures.Add($"{relPath}: file missing");
                    continue;
                }

                StaticFbxScaleInfo info = ParseBinaryFbxScale(fullPath);
                if (!info.HasUnitScaleFactor)
                {
                    failures.Add($"{relPath}: missing UnitScaleFactor property");
                }
                else if (Math.Abs(info.UnitScaleFactor - 100.0) > 1e-3)
                {
                    failures.Add($"{relPath}: expected UnitScaleFactor=100.0 (+/- 1e-3), got {info.UnitScaleFactor:G6}");
                }

                if (info.OverscaledModels.Count > 0)
                {
                    failures.Add($"{relPath}: overscaled Model Lcl Scaling detected: {string.Join(", ", info.OverscaledModels)}");
                }
            }

            Assert.IsEmpty(failures,
                $"Static FBX unit scale regression detected ({failures.Count} issue(s)):\n"
                + string.Join("\n", failures));
        }

        [Test]
        public void DeployNginxConfigAndSmokeTestScript_ExposeSseAndWebSocketRoutes()
        {
            string repoRoot = ResolveRepoRoot();

            string nginxPath = Path.Combine(repoRoot, "Server", "deploy", "nginx-planet-discover-api.conf");
            Assert.IsTrue(File.Exists(nginxPath), $"Missing nginx config: {nginxPath}");
            string nginx = File.ReadAllText(nginxPath);

            StringAssert.Contains("location = /api/market/stream", nginx,
                "Nginx config must expose SSE route location = /api/market/stream.");
            StringAssert.Contains("proxy_buffering off;", nginx,
                "Nginx config must disable proxy_buffering for SSE/WebSocket streaming.");
            StringAssert.Contains("location = /ws/pvp", nginx,
                "Nginx config must expose WebSocket route location = /ws/pvp.");
            StringAssert.Contains("Upgrade $http_upgrade;", nginx,
                "Nginx config must forward Upgrade $http_upgrade for /ws/pvp.");

            string sseBlock = ExtractLocationBlock(nginx, "location = /api/market/stream");
            Assert.IsNotNull(sseBlock, "Could not parse location = /api/market/stream block in nginx config.");
            StringAssert.Contains("proxy_buffering off;", sseBlock,
                "location = /api/market/stream block must set proxy_buffering off;.");

            string wsBlock = ExtractLocationBlock(nginx, "location = /ws/pvp");
            Assert.IsNotNull(wsBlock, "Could not parse location = /ws/pvp block in nginx config.");
            StringAssert.Contains("Upgrade $http_upgrade;", wsBlock,
                "location = /ws/pvp block must set Upgrade $http_upgrade;.");

            string smokePath = Path.Combine(repoRoot, "Server", "scripts", "deploy-smoke-test.sh");
            Assert.IsTrue(File.Exists(smokePath), $"Missing deploy smoke test script: {smokePath}");
            Assert.Greater(new FileInfo(smokePath).Length, 0L,
                "Server/scripts/deploy-smoke-test.sh must not be empty.");
        }

        private static string ExtractLocationBlock(string config, string marker)
        {
            int idx = config.IndexOf(marker, StringComparison.Ordinal);
            if (idx < 0)
                return null;
            int openBrace = config.IndexOf('{', idx + marker.Length);
            if (openBrace < 0)
                return null;
            int depth = 0;
            for (int i = openBrace; i < config.Length; i++)
            {
                if (config[i] == '{')
                    depth++;
                else if (config[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                        return config.Substring(openBrace, i - openBrace + 1);
                }
            }
            return null;
        }
    }
}
