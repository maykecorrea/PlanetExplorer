using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Guardas puro-Core EditMode (zero UnityEngine, zero Backend, zero Presentation) cobrindo:
    /// 1. Spawns secos do Oásis na Fase 1 (mb_escorpiao_carmesim, N1, L3 e todos Socket_Encounter_Z*)
    ///    com folga mínima contra todas as Oasis_ShoreRock_* e fora da água/espuma renderizadas do Oásis.
    /// 2. Travas de regressão estruturais de bounds medidos, LoS de ataque direto, detour de vantagem,
    ///    IsMounted do overlay de mini-bosses e blend aditivo de espuma do Oásis.
    /// 3. Auditoria de todos os monster_*.fbx.meta com clipAnimations explícitos (incluindo os 4 de
    ///    EclipsePerpetuo/Monsters/) contra os AnimStacks reais dentro dos respectivos binários FBX.
    /// </summary>
    public sealed class OasisAndAllPhasesMonsterAuditTests
    {
        private const float MinShoreRockClearanceTiles = 1.2f;
        private const float OasisCenterGridX = 24f;
        private const float OasisCenterGridY = 7f;
        private const float OasisWaterRadiusX = 10.5f;
        private const float OasisWaterRadiusZ = 8.6f;
        private const float OasisFoamOuterRadiusX = 11.4f;
        private const float OasisFoamOuterRadiusZ = 9.5f;
        private const float OasisOrganicWobble = 0.14f;
        private const int OasisEllipseBoundarySamples = 720;

        private static readonly (string Name, float GridX, float GridY)[] OasisShoreRocks =
        {
            ("Oasis_ShoreRock_01", 20.5f, 4.9f),
            ("Oasis_ShoreRock_02", 26.8f, 4.8f),
            ("Oasis_ShoreRock_03", 27.6f, 8.8f),
            ("Oasis_ShoreRock_04", 21.2f, 9.4f),
            ("Oasis_ShoreRock_05", 24.6f, 4.3f),
            ("Oasis_ShoreRock_06", 20.4f, 7.9f),
        };

        private static readonly string[] EclipsePerpetuoMonsterFiles =
        {
            "Game/Assets/Resources/Models/EclipsePerpetuo/Monsters/monster_abyssal_paladin.fbx.meta",
            "Game/Assets/Resources/Models/EclipsePerpetuo/Monsters/monster_eclipse_hollow_knight.fbx.meta",
            "Game/Assets/Resources/Models/EclipsePerpetuo/Monsters/monster_obsidian_hound.fbx.meta",
            "Game/Assets/Resources/Models/EclipsePerpetuo/Monsters/monster_shadow_inquisitor.fbx.meta",
        };

        private static readonly byte[] BinaryFbxMagic = Encoding.ASCII.GetBytes("Kaydara FBX Binary  ");
        private static readonly byte[] AnimStackSuffix = { 0x00, 0x01, (byte)'A', (byte)'n', (byte)'i', (byte)'m', (byte)'S', (byte)'t', (byte)'a', (byte)'c', (byte)'k' };

        private static string ResolveRepoRoot()
        {
            string[] seeds = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
            foreach (string seed in seeds)
            {
                string dir = seed;
                for (int depth = 0; depth < 12 && !string.IsNullOrEmpty(dir); depth++)
                {
                    if (Directory.Exists(Path.Combine(dir, "Game", "Assets")))
                        return dir;
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }

            Assert.Fail($"Nao foi possivel localizar a raiz do repositorio a partir de AppContext.BaseDirectory='{AppContext.BaseDirectory}' ou CWD='{Directory.GetCurrentDirectory()}'.");
            return string.Empty;
        }

        private static string ReadNormalized(string root, params string[] relParts)
        {
            string full = root;
            for (int i = 0; i < relParts.Length; i++)
                full = Path.Combine(full, relParts[i]);
            Assert.IsTrue(File.Exists(full), $"Arquivo ausente: {full}");
            return File.ReadAllText(full).Replace("\r\n", "\n");
        }

        private static string ExtractBracedBlock(string source, int openBraceIndex, string contextLabel)
        {
            Assert.GreaterOrEqual(openBraceIndex, 0, $"Chave de abertura nao encontrada para {contextLabel}.");
            Assert.AreEqual('{', source[openBraceIndex], $"Esperada '{{' para {contextLabel}.");

            int depth = 0;
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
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
                    if (c == '*' && next == '/') { inBlockComment = false; i++; }
                    continue;
                }
                if (inString)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '"') inString = false;
                    continue;
                }
                if (inChar)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '/' && next == '/') { inLineComment = true; i++; continue; }
                if (c == '/' && next == '*') { inBlockComment = true; i++; continue; }
                if (c == '"') { inString = true; continue; }
                if (c == '\'') { inChar = true; continue; }

                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openBraceIndex, i - openBraceIndex + 1);
                }
            }

            Assert.Fail($"Bloco desbalanceado para {contextLabel}.");
            return string.Empty;
        }

        private static string ExtractMethodBody(string source, string signaturePattern, string contextLabel)
        {
            Match m = Regex.Match(source, signaturePattern, RegexOptions.Singleline);
            Assert.IsTrue(m.Success, $"Assinatura nao encontrada para {contextLabel}: {signaturePattern}");
            int openBrace = source.IndexOf('{', m.Index + m.Length - 1);
            return ExtractBracedBlock(source, openBrace, contextLabel);
        }

        private static string StripComments(string code)
        {
            return Regex.Replace(
                code,
                @"//[^\n]*|/\*[\s\S]*?\*/",
                string.Empty);
        }

        private static void AssertClearOfOasisShoreRocks(string label, float gx, float gy)
        {
            foreach (var rock in OasisShoreRocks)
            {
                float dx = gx - rock.GridX;
                float dy = gy - rock.GridY;
                float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                Assert.GreaterOrEqual(
                    dist,
                    MinShoreRockClearanceTiles,
                    $"{label} em ({gx:F2},{gy:F2}) esta a {dist:F2} tiles de {rock.Name} ({rock.GridX:F1},{rock.GridY:F1}), abaixo do minimo {MinShoreRockClearanceTiles:F1} tiles.");
            }
        }

        private static double OasisWobbleMod(double angleRad, double wobble)
        {
            if (wobble <= 0.0) return 1.0;
            return 1.0 + wobble * (Math.Sin(angleRad * 3.0 + 0.5) * 0.6 + Math.Cos(angleRad * 5.0) * 0.4);
        }

        private static double ComputeOasisEllipseClearanceMeters(float gx, float gy, float rx, float rz, float wobble, out double normalizedRadius)
        {
            double ox = KharDunCenarioAGridData.GridToWorldX(OasisCenterGridX);
            double oz = KharDunCenarioAGridData.GridToWorldZ(OasisCenterGridY);
            double dx = KharDunCenarioAGridData.GridToWorldX(gx) - ox;
            double dz = KharDunCenarioAGridData.GridToWorldZ(gy) - oz;

            double angle = Math.Atan2(dz, dx);
            double modAtPoint = OasisWobbleMod(angle, wobble);
            double nx = dx / (rx * modAtPoint);
            double nz = dz / (rz * modAtPoint);
            normalizedRadius = Math.Sqrt(nx * nx + nz * nz);

            double minDist = double.MaxValue;
            for (int i = 0; i < OasisEllipseBoundarySamples; i++)
            {
                double a = (i / (double)OasisEllipseBoundarySamples) * (Math.PI * 2.0);
                double mod = OasisWobbleMod(a, wobble);
                double bx = Math.Cos(a) * rx * mod;
                double bz = Math.Sin(a) * rz * mod;
                double ddx = dx - bx;
                double ddz = dz - bz;
                double d = Math.Sqrt(ddx * ddx + ddz * ddz);
                if (d < minDist) minDist = d;
            }

            return normalizedRadius < 1.0 ? -minDist : minDist;
        }

        private static void AssertOutsideOasisRenderedEllipse(
            string label,
            float gx,
            float gy,
            string surfaceName,
            float rx,
            float rz,
            float wobble,
            float minClearanceMeters)
        {
            double clearance = ComputeOasisEllipseClearanceMeters(gx, gy, rx, rz, wobble, out double normalizedRadius);
            Assert.GreaterOrEqual(
                normalizedRadius,
                1.0,
                $"{label} em ({gx:F2},{gy:F2}) esta dentro de {surfaceName} (rx={rx:F1}m, rz={rz:F1}m, wobble={wobble:F2}): ell={normalizedRadius:F3}, clearance={clearance:F2}m.");
            Assert.GreaterOrEqual(
                clearance,
                minClearanceMeters,
                $"{label} em ({gx:F2},{gy:F2}) esta a {clearance:F2}m de {surfaceName} (rx={rx:F1}m, rz={rz:F1}m, wobble={wobble:F2}), abaixo da folga minima {minClearanceMeters:F2}m.");
        }

        private static bool StartsWith(byte[] data, byte[] prefix)
        {
            if (data.Length < prefix.Length) return false;
            for (int i = 0; i < prefix.Length; i++)
                if (data[i] != prefix[i]) return false;
            return true;
        }

        private static int IndexOfBytes(byte[] haystack, byte[] needle, int startIndex)
        {
            int limit = haystack.Length - needle.Length;
            for (int i = startIndex; i <= limit; i++)
            {
                bool match = true;
                for (int j = 0; j < needle.Length; j++)
                {
                    if (haystack[i + j] != needle[j])
                    {
                        match = false;
                        break;
                    }
                }
                if (match) return i;
            }
            return -1;
        }

        private static HashSet<string> ParseFbxAnimStacks(string fbxPath)
        {
            byte[] data = File.ReadAllBytes(fbxPath);
            var stacks = new HashSet<string>(StringComparer.Ordinal);

            if (StartsWith(data, BinaryFbxMagic))
            {
                int searchFrom = 0;
                while (true)
                {
                    int pos = IndexOfBytes(data, AnimStackSuffix, searchFrom);
                    if (pos < 0) break;
                    searchFrom = pos + AnimStackSuffix.Length;

                    for (int back = 1; back <= 200; back++)
                    {
                        int p = pos - back;
                        if (p < 5) break;
                        if (data[p - 5] != (byte)'S') continue;

                        uint slen = BitConverter.ToUInt32(data, p - 4);
                        if (p + (long)slen == pos + AnimStackSuffix.Length)
                        {
                            string name = Encoding.UTF8.GetString(data, p, pos - p);
                            if (!string.IsNullOrEmpty(name))
                                stacks.Add(name);
                            break;
                        }
                    }
                }
            }
            else
            {
                string txt = Encoding.UTF8.GetString(data);
                MatchCollection matches = Regex.Matches(txt, @"AnimationStack:\s*\d+,\s*""AnimStack::([^""]+)""");
                foreach (Match m in matches)
                    stacks.Add(m.Groups[1].Value);
            }

            return stacks;
        }

        private static List<string> ParseMetaClipTakeNames(string metaContent)
        {
            var takes = new List<string>();
            string[] lines = metaContent.Replace("\r\n", "\n").Split('\n');

            int clipHeaderIdx = -1;
            int headerIndent = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                Match m = Regex.Match(lines[i], @"^(\s*)clipAnimations:\s*(.*)$");
                if (!m.Success) continue;

                if (Regex.IsMatch(m.Groups[2].Value.Trim(), @"^\[\s*\]$"))
                    return takes;

                clipHeaderIdx = i;
                headerIndent = m.Groups[1].Value.Length;
                break;
            }

            if (clipHeaderIdx < 0)
                return takes;

            for (int i = clipHeaderIdx + 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;

                int indent = 0;
                while (indent < line.Length && line[indent] == ' ') indent++;
                string trimmed = line.Substring(indent);

                bool isItemStart = indent == headerIndent && trimmed.StartsWith("- ", StringComparison.Ordinal);
                if (indent <= headerIndent && !isItemStart)
                    break;

                if (isItemStart)
                    trimmed = trimmed.Substring(2).Trim();

                Match kv = Regex.Match(trimmed, @"^takeName:\s*(.*)$");
                if (!kv.Success) continue;

                string val = kv.Groups[1].Value.Trim().Trim('\'', '"');
                if (!string.IsNullOrEmpty(val))
                    takes.Add(val);
            }

            return takes;
        }

        private static Type TryFindLoadedType(string fullName)
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType(fullName, throwOnError: false);
                if (t != null) return t;
            }
            return null;
        }

        [Test]
        public void KharDunOasis_SpawnsAreDryWalkableAndClearOfShoreRocks()
        {
            string root = ResolveRepoRoot();
            string envSrc = ReadNormalized(root, "Game", "Assets", "Scripts", "Presentation", "Environment", "KharDunPhase1BiomeEnvironmentBuilder.cs");
            string buildOasisBody = ExtractMethodBody(envSrc, @"private\s+void\s+BuildOasis\s*\([^)]*\)\s*\{", "BuildOasis");
            StringAssert.Contains("KharDunCenarioAGridData.GridToWorldX(24f)", buildOasisBody);
            StringAssert.Contains("KharDunCenarioAGridData.GridToWorldZ(7f)", buildOasisBody);
            StringAssert.Contains("new Vector3(1f, 1f, 8.6f / 10.5f)", buildOasisBody);
            StringAssert.Contains("CreateSubdividedDiscMesh(\"OasisWaterDisc_AAA\", 10.5f, rings: 12, sectors: 48)", buildOasisBody);
            StringAssert.Contains("BuildOrganicDiscMesh(10.5f, 8.6f, 48, 0.14f)", buildOasisBody);
            StringAssert.Contains("BuildOrganicRingMesh(8.8f, 11.4f, 7.1f, 9.5f, 48, 0.14f)", buildOasisBody);

            var grid = KharDunCenarioAGridData.Build();
            StrategicMiniBossCatalog.EnsureInitialized();

            // 1. Strategic mini-boss mb_escorpiao_carmesim
            var scorpion = StrategicMiniBossCatalog.GetBySpeciesId(StrategicMiniBossCatalog.IdEscorpiaoCarmesim);
            Assert.IsNotNull(scorpion, "Placement mb_escorpiao_carmesim ausente no StrategicMiniBossCatalog.");
            Assert.IsNotNull(scorpion.Species, "Species de mb_escorpiao_carmesim ausente no StrategicMiniBossCatalog.");
            Assert.IsTrue(grid.Walkable[scorpion.GridX, scorpion.GridY],
                $"mb_escorpiao_carmesim ({scorpion.GridX},{scorpion.GridY}) deve estar em tile Walkable.");
            Assert.IsFalse(grid.WaterTiles[scorpion.GridX, scorpion.GridY],
                $"mb_escorpiao_carmesim ({scorpion.GridX},{scorpion.GridY}) nao pode nascer na agua.");
            Assert.AreEqual(KharDunBiomeZone.Oasis, grid.Biomes[scorpion.GridX, scorpion.GridY],
                $"mb_escorpiao_carmesim ({scorpion.GridX},{scorpion.GridY}) deve permanecer no bioma Oasis.");
            AssertClearOfOasisShoreRocks("mb_escorpiao_carmesim", scorpion.GridX, scorpion.GridY);
            float scorpionHitR = scorpion.Species.HitRadiusMeters;
            AssertOutsideOasisRenderedEllipse("mb_escorpiao_carmesim", scorpion.GridX, scorpion.GridY,
                "Oasis_TurquoiseWater (pure)", OasisWaterRadiusX, OasisWaterRadiusZ, 0f, scorpionHitR);
            AssertOutsideOasisRenderedEllipse("mb_escorpiao_carmesim", scorpion.GridX, scorpion.GridY,
                "Oasis_TurquoiseWater (fallback wobble)", OasisWaterRadiusX, OasisWaterRadiusZ, OasisOrganicWobble, scorpionHitR);
            AssertOutsideOasisRenderedEllipse("mb_escorpiao_carmesim", scorpion.GridX, scorpion.GridY,
                "Oasis_ShoreFoam (pure)", OasisFoamOuterRadiusX, OasisFoamOuterRadiusZ, 0f, scorpionHitR);
            AssertOutsideOasisRenderedEllipse("mb_escorpiao_carmesim", scorpion.GridX, scorpion.GridY,
                "Oasis_ShoreFoam (wobble)", OasisFoamOuterRadiusX, OasisFoamOuterRadiusZ, OasisOrganicWobble, scorpionHitR);

            // 2. Sockets de Oasis: N1 (4) e L3 (1) + auditoria global de todo Socket_Encounter_Z*
            int n1Count = 0;
            int l3Count = 0;
            int totalZoneZCount = 0;

            foreach (var socket in grid.Sockets)
            {
                if (socket == null || string.IsNullOrEmpty(socket.Name)) continue;
                if (!socket.Name.StartsWith("Socket_Encounter_Z", StringComparison.Ordinal)) continue;

                totalZoneZCount++;
                Assert.IsTrue(grid.Walkable[socket.GridX, socket.GridY],
                    $"Socket '{socket.Name}' ({socket.GridX},{socket.GridY}) deve estar em tile Walkable.");
                Assert.IsFalse(grid.WaterTiles[socket.GridX, socket.GridY],
                    $"Socket '{socket.Name}' ({socket.GridX},{socket.GridY}) nao pode nascer sobre WaterTiles=true.");

                if (socket.Name.StartsWith("Socket_Encounter_ZN1_", StringComparison.Ordinal))
                {
                    n1Count++;
                    AssertClearOfOasisShoreRocks(socket.Name, socket.GridX, socket.GridY);
                    AssertOutsideOasisRenderedEllipse(socket.Name, socket.GridX, socket.GridY,
                        "Oasis_TurquoiseWater (pure)", OasisWaterRadiusX, OasisWaterRadiusZ, 0f, 0f);
                    AssertOutsideOasisRenderedEllipse(socket.Name, socket.GridX, socket.GridY,
                        "Oasis_TurquoiseWater (fallback wobble)", OasisWaterRadiusX, OasisWaterRadiusZ, OasisOrganicWobble, 0f);
                    AssertOutsideOasisRenderedEllipse(socket.Name, socket.GridX, socket.GridY,
                        "Oasis_ShoreFoam (pure)", OasisFoamOuterRadiusX, OasisFoamOuterRadiusZ, 0f, 0f);
                }
                else if (socket.Name.StartsWith("Socket_Encounter_ZL3_", StringComparison.Ordinal))
                {
                    l3Count++;
                    AssertClearOfOasisShoreRocks(socket.Name, socket.GridX, socket.GridY);
                    AssertOutsideOasisRenderedEllipse(socket.Name, socket.GridX, socket.GridY,
                        "Oasis_TurquoiseWater (pure)", OasisWaterRadiusX, OasisWaterRadiusZ, 0f, 0f);
                    AssertOutsideOasisRenderedEllipse(socket.Name, socket.GridX, socket.GridY,
                        "Oasis_TurquoiseWater (fallback wobble)", OasisWaterRadiusX, OasisWaterRadiusZ, OasisOrganicWobble, 0f);
                    AssertOutsideOasisRenderedEllipse(socket.Name, socket.GridX, socket.GridY,
                        "Oasis_ShoreFoam (pure)", OasisFoamOuterRadiusX, OasisFoamOuterRadiusZ, 0f, 0f);
                }
            }

            Assert.AreEqual(4, n1Count, "O bando N1 (Oasis) deve posicionar exatamente 4 sockets secos.");
            Assert.AreEqual(1, l3Count, "O monstro solto L3 (Oasis) deve posicionar exatamente 1 socket seco.");
            Assert.Greater(totalZoneZCount, 5, "Esperados todos os sockets Socket_Encounter_Z* da Zona A.");
        }

        [Test]
        public void MonsterBoundsAndAttackLos_RegressionSourceGuards()
        {
            string root = ResolveRepoRoot();

            // 1. KharDunCustomMonsterAnimator.cs: declara HasMeasuredBounds/MeasuredHeight/MeasuredFootOffsetY
            //    e mede TryComputeCharacterBounds ANTES de inflar smr.localBounds.
            string customAnimSrc = ReadNormalized(root, "Game", "Assets", "Scripts", "Presentation", "KharDunCustomMonsterAnimator.cs");
            StringAssert.Contains("HasMeasuredBounds", customAnimSrc);
            StringAssert.Contains("MeasuredHeight", customAnimSrc);
            StringAssert.Contains("MeasuredFootOffsetY", customAnimSrc);
            int measureIdx = customAnimSrc.IndexOf("TryComputeCharacterBounds", StringComparison.Ordinal);
            int localBoundsIdx = customAnimSrc.IndexOf("smr.localBounds", StringComparison.Ordinal);
            Assert.GreaterOrEqual(measureIdx, 0, "KharDunCustomMonsterAnimator.cs deve chamar TryComputeCharacterBounds.");
            Assert.GreaterOrEqual(localBoundsIdx, 0, "KharDunCustomMonsterAnimator.cs deve configurar smr.localBounds.");
            Assert.Less(measureIdx, localBoundsIdx,
                "KharDunCustomMonsterAnimator.cs deve chamar TryComputeCharacterBounds ANTES de setar smr.localBounds.");

            // 2. MonsterAnimationController.cs: cacheia _cachedNativeBoundsHeight antes de EnforceAlwaysVisible
            //    e usa em EstimateNativeWalkSpeed.
            string macSrc = ReadNormalized(root, "Game", "Assets", "Scripts", "Presentation", "MonsterAnimationController.cs");
            StringAssert.Contains("_cachedNativeBoundsHeight", macSrc);
            string initBody = ExtractMethodBody(macSrc, @"public\s+void\s+Initialize\s*\(\s*\)\s*\{", "MonsterAnimationController.Initialize");
            int cacheInInit = initBody.IndexOf("_cachedNativeBoundsHeight", StringComparison.Ordinal);
            int enforceInInit = initBody.IndexOf("EnforceAlwaysVisible", StringComparison.Ordinal);
            Assert.GreaterOrEqual(cacheInInit, 0, "MonsterAnimationController.Initialize deve cachear _cachedNativeBoundsHeight.");
            Assert.GreaterOrEqual(enforceInInit, 0, "MonsterAnimationController.Initialize deve chamar EnforceAlwaysVisible.");
            Assert.Less(cacheInInit, enforceInInit,
                "MonsterAnimationController.Initialize deve cachear _cachedNativeBoundsHeight ANTES de EnforceAlwaysVisible.");
            string estWalkBody = ExtractMethodBody(macSrc, @"public\s+float\s+EstimateNativeWalkSpeed\s*\(\s*\)\s*\{", "MonsterAnimationController.EstimateNativeWalkSpeed");
            StringAssert.Contains("_cachedNativeBoundsHeight", estWalkBody,
                "MonsterAnimationController.EstimateNativeWalkSpeed deve reutilizar _cachedNativeBoundsHeight.");

            // 3. KharDunWorldCombatController.cs: le MeasuredHeight/MeasuredFootOffsetY quando HasMeasuredBounds
            //    e usa HasDirectAttackLineOfSight em TickEnemyCombat e ResolveEnemyAttack.
            string combatSrc = ReadNormalized(root, "Game", "Assets", "Scripts", "Presentation", "KharDunWorldCombatController.cs");
            Match measuredBranch = Regex.Match(combatSrc, @"if\s*\([^)]*HasMeasuredBounds[^)]*\)\s*\{");
            Assert.IsTrue(measuredBranch.Success, "KharDunWorldCombatController.cs deve testar HasMeasuredBounds.");
            string measuredBlock = ExtractBracedBlock(combatSrc, measuredBranch.Index + measuredBranch.Length - 1, "HasMeasuredBounds block");
            StringAssert.Contains("MeasuredHeight", measuredBlock);
            StringAssert.Contains("MeasuredFootOffsetY", measuredBlock);

            string tickEnemyBody = ExtractMethodBody(combatSrc, @"private\s+void\s+TickEnemyCombat\s*\([^)]*\)\s*\{", "KharDunWorldCombatController.TickEnemyCombat");
            StringAssert.Contains("HasDirectAttackLineOfSight", tickEnemyBody);

            string resolveAttackBody = ExtractMethodBody(combatSrc, @"private\s+void\s+ResolveEnemyAttack\s*\([^)]*\)\s*\{", "KharDunWorldCombatController.ResolveEnemyAttack");
            StringAssert.Contains("HasDirectAttackLineOfSight", resolveAttackBody);

            // 4. KharDunWorldCombatController.MonsterSkills.cs: usa HasDirectAttackLineOfSight.
            string skillsSrc = ReadNormalized(root, "Game", "Assets", "Scripts", "Presentation", "KharDunWorldCombatController.MonsterSkills.cs");
            StringAssert.Contains("HasDirectAttackLineOfSight", skillsSrc);
        }

        [Test]
        public void LineOfSightHelpersAndSmartAvoidance_RegressionGuards()
        {
            string root = ResolveRepoRoot();

            // 1. CombatLineOfSightAndDetour.cs
            string losSrc = ReadNormalized(root, "Game", "Assets", "Scripts", "Presentation", "CombatLineOfSightAndDetour.cs");
            StringAssert.Contains("public static float ComputeFullBodySphereCenterY", losSrc);
            StringAssert.Contains("public static bool ShouldIgnoreInitialSideGraze", losSrc);
            StringAssert.Contains("public static bool HasDirectAttackLineOfSight", losSrc);
            Assert.IsTrue(
                Regex.IsMatch(losSrc, @"ComputeFullBodySphereCenterY\s*\(\s*float\s+sphereRadius\s*\)\s*=>\s*Mathf\.Max\s*\(\s*0\.90f\s*,\s*sphereRadius\s*\+\s*0\.35f\s*\)"),
                "ComputeFullBodySphereCenterY deve manter formula Mathf.Max(0.90f, sphereRadius + 0.35f).");
            Assert.IsTrue(
                Regex.IsMatch(losSrc, @"ShouldIgnoreInitialSideGraze\s*\(\s*float\s+hitDistance\s*\)\s*=>\s*hitDistance\s*<=\s*0\.0001f"),
                "ShouldIgnoreInitialSideGraze deve manter formula hitDistance <= 0.0001f.");

            // Verificacao numerica pura das formulas + invocacao direta via reflection quando Presentation estiver carregado
            float formulaCenterY = Math.Max(0.90f, 0.72f + 0.35f);
            Assert.GreaterOrEqual(formulaCenterY, 1.07f - 1e-5f);
            Assert.IsTrue(0f <= 0.0001f);
            Assert.IsFalse(0.05f <= 0.0001f);

            Type losType = TryFindLoadedType("PlanetDiscover.Presentation.CombatLineOfSightAndDetour");
            if (losType != null)
            {
                MethodInfo centerMethod = losType.GetMethod("ComputeFullBodySphereCenterY", BindingFlags.Public | BindingFlags.Static);
                Assert.IsNotNull(centerMethod, "ComputeFullBodySphereCenterY nao encontrado via reflection.");
                float actualCenterY = (float)centerMethod.Invoke(null, new object[] { 0.72f });
                Assert.GreaterOrEqual(actualCenterY, 1.07f - 1e-5f, "ComputeFullBodySphereCenterY(0.72f) deve retornar >= 1.07f.");

                MethodInfo grazeMethod = losType.GetMethod("ShouldIgnoreInitialSideGraze", BindingFlags.Public | BindingFlags.Static);
                Assert.IsNotNull(grazeMethod, "ShouldIgnoreInitialSideGraze nao encontrado via reflection.");
                Assert.IsTrue((bool)grazeMethod.Invoke(null, new object[] { 0f }), "ShouldIgnoreInitialSideGraze(0f) deve retornar true.");
                Assert.IsFalse((bool)grazeMethod.Invoke(null, new object[] { 0.05f }), "ShouldIgnoreInitialSideGraze(0.05f) deve retornar false.");
            }

            // 2. KharDunWorldCombatController.SmartAvoidance.cs
            string avoidSrc = ReadNormalized(root, "Game", "Assets", "Scripts", "Presentation", "KharDunWorldCombatController.SmartAvoidance.cs");
            Assert.IsTrue(
                Regex.IsMatch(avoidSrc, @"ResolveVantageVerticalDelta\s*\(\s*float\s+maxStepUp\s*\)\s*=>\s*Mathf\.Max\s*\(\s*maxStepUp\s*\+\s*0\.55f\s*,\s*1\.25f\s*\)"),
                "ResolveVantageVerticalDelta deve retornar >= 1.25f via Mathf.Max(maxStepUp + 0.55f, 1.25f).");
            Assert.GreaterOrEqual(Math.Max(0.45f + 0.55f, 1.25f), 1.25f);

            Type combatType = TryFindLoadedType("PlanetDiscover.Presentation.KharDunWorldCombatController");
            if (combatType != null)
            {
                MethodInfo vantageDeltaMethod = combatType.GetMethod("ResolveVantageVerticalDelta", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
                if (vantageDeltaMethod != null)
                {
                    float v = (float)vantageDeltaMethod.Invoke(null, new object[] { 0f });
                    Assert.GreaterOrEqual(v, 1.25f - 1e-5f, "ResolveVantageVerticalDelta(0f) deve retornar >= 1.25f.");
                }
            }

            string vantageBody = ExtractMethodBody(avoidSrc, @"private\s+Vector3\s+ComputeVantageGoalWhenBlocked\s*\([^)]*\)\s*\{", "ComputeVantageGoalWhenBlocked");
            StringAssert.Contains("HasDirectAttackLineOfSight", vantageBody,
                "ComputeVantageGoalWhenBlocked deve consultar HasDirectAttackLineOfSight.");
            string strippedVantage = StripComments(vantageBody).Trim();
            Assert.IsFalse(
                Regex.IsMatch(strippedVantage, @"return\s+pFeet\s*;\s*\}\s*$"),
                "ComputeVantageGoalWhenBlocked nao deve terminar com 'return pFeet;' como fallback final.");
            Assert.IsTrue(
                Regex.IsMatch(strippedVantage, @"return\s+targetPos\s*;\s*\}\s*$"),
                "ComputeVantageGoalWhenBlocked deve retornar targetPos como fallback final.");
        }

        [Test]
        public void MiniBossOverlayAndOasisFoam_RegressionSourceGuards()
        {
            string root = ResolveRepoRoot();

            // 1. PlanetaryMonsterSkillUxOverlay.cs: EnsureMounted verifica if (IsMounted)
            string overlaySrc = ReadNormalized(root, "Game", "Assets", "Scripts", "Presentation", "UI", "PlanetaryMonsterSkillUxOverlay.cs");
            string ensureMountedBody = ExtractMethodBody(overlaySrc, @"public\s+void\s+EnsureMounted\s*\([^)]*\)\s*\{", "PlanetaryMonsterSkillUxOverlay.EnsureMounted");
            Assert.IsTrue(
                Regex.IsMatch(ensureMountedBody, @"if\s*\(\s*IsMounted\s*\)"),
                "PlanetaryMonsterSkillUxOverlay.EnsureMounted deve verificar 'if (IsMounted)'.");

            // 2. KharDunWorldCombatController.StrategicMiniBosses.cs
            string mbSrc = ReadNormalized(root, "Game", "Assets", "Scripts", "Presentation", "KharDunWorldCombatController.StrategicMiniBosses.cs");
            string cardActiveBody = ExtractMethodBody(mbSrc, @"private\s+bool\s+IsStrategicMiniBossCardActive\s*\([^)]*\)\s*\{", "IsStrategicMiniBossCardActive");
            StringAssert.Contains("_miniBossOverlay.IsMounted", cardActiveBody);

            string owningBody = ExtractMethodBody(mbSrc, @"private\s+bool\s+IsStrategicMiniBossOverlayOwningTarget\s*\([^)]*\)\s*\{", "IsStrategicMiniBossOverlayOwningTarget");
            StringAssert.Contains("_miniBossOverlay.IsMounted", owningBody);

            string tickOverlayBody = ExtractMethodBody(mbSrc, @"private\s+void\s+TickStrategicMiniBossOverlay\s*\([^)]*\)\s*\{", "TickStrategicMiniBossOverlay");
            StringAssert.Contains("_miniBossOverlay.IsMounted", tickOverlayBody);

            string tickCombatBody = ExtractMethodBody(mbSrc, @"private\s+bool\s+TickStrategicMiniBossCombat\s*\([^)]*\)\s*\{", "TickStrategicMiniBossCombat");
            StringAssert.Contains("HasDirectAttackLineOfSight", tickCombatBody);

            // 3. KharDunPhase1BiomeEnvironmentBuilder.cs: BuildFoamMaterial usa blend aditivo (BlendMode.One)
            string envSrc = ReadNormalized(root, "Game", "Assets", "Scripts", "Presentation", "Environment", "KharDunPhase1BiomeEnvironmentBuilder.cs");
            string foamBody = ExtractMethodBody(envSrc, @"private\s+Material\s+BuildFoamMaterial\s*\([^)]*\)\s*\{", "BuildFoamMaterial");
            StringAssert.Contains("BlendMode.One", foamBody,
                "BuildFoamMaterial deve usar blend aditivo (BlendMode.One).");
        }

        [Test]
        public void AllPhasesMonsterMetaTakeNames_MatchFbxAnimStacks()
        {
            string root = ResolveRepoRoot();
            string modelsRoot = Path.Combine(root, "Game", "Assets", "Resources", "Models");
            Assert.IsTrue(Directory.Exists(modelsRoot), $"Diretorio de modelos ausente: {modelsRoot}");

            string[] metaFiles = Directory.GetFiles(modelsRoot, "monster_*.fbx.meta", SearchOption.AllDirectories);
            Array.Sort(metaFiles, StringComparer.OrdinalIgnoreCase);

            var checkedRelPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var doubledErrors = new List<string>();
            var mismatchErrors = new List<string>();

            foreach (string metaPath in metaFiles)
            {
                string metaContent = File.ReadAllText(metaPath);
                List<string> takes = ParseMetaClipTakeNames(metaContent);
                if (takes.Count == 0) continue;

                string fbxPath = metaPath.Substring(0, metaPath.Length - ".meta".Length);
                Assert.IsTrue(File.Exists(fbxPath), $"FBX correspondente ausente para meta: {metaPath}");

                string relPath = Path.GetRelativePath(root, metaPath).Replace('\\', '/');
                checkedRelPaths.Add(relPath);

                HashSet<string> animStacks = ParseFbxAnimStacks(fbxPath);
                Assert.Greater(animStacks.Count, 0, $"Nenhum AnimStack encontrado no FBX: {fbxPath}");

                foreach (string take in takes)
                {
                    string[] parts = take.Split('|');
                    if (parts.Length >= 2 && string.Equals(parts[0], parts[1], StringComparison.Ordinal))
                        doubledErrors.Add($"{relPath}: takeName duplicado '{take}'");

                    if (!animStacks.Contains(take))
                        mismatchErrors.Add($"{relPath}: takeName '{take}' nao existe nos AnimStacks [{string.Join(", ", animStacks)}]");
                }
            }

            foreach (string required in EclipsePerpetuoMonsterFiles)
            {
                Assert.IsTrue(
                    checkedRelPaths.Contains(required),
                    $"Arquivo obrigatorio de EclipsePerpetuo nao foi auditado com clipAnimations/takeName: {required}");
            }

            Assert.GreaterOrEqual(checkedRelPaths.Count, 4, "Esperados pelo menos 4 monster_*.fbx.meta com clipAnimations explicitos.");
            Assert.IsEmpty(doubledErrors, "Encontrados takeNames com prefixo duplicado X|X|...:\n" + string.Join("\n", doubledErrors));
            Assert.IsEmpty(mismatchErrors, "Encontrados takeNames divergentes dos AnimStacks reais no FBX:\n" + string.Join("\n", mismatchErrors));
        }
    }
}
