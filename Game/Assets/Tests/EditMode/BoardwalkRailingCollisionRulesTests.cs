using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes puros em C# (sem UnityEngine) que garantem as regras de colisão sólida dos corrimãos
    /// das passarelas de madeira (WeatheredTimberWalkwayBuilder, Khar-Dun, Selva-Vyr e CharacterCollisionSweep).
    /// </summary>
    public sealed class BoardwalkRailingCollisionRulesTests
    {
        private static string ResolveGameAssetsRoot()
        {
            string[] startDirs =
            {
                Directory.GetCurrentDirectory(),
                AppDomain.CurrentDomain.BaseDirectory
            };

            for (int s = 0; s < startDirs.Length; s++)
            {
                string dir = startDirs[s];
                for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(candidate)) return candidate;
                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static string ReadAssetScript(string relativePathWithForwardSlashes)
        {
            string fullPath = Path.Combine(
                ResolveGameAssetsRoot(),
                relativePathWithForwardSlashes.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(fullPath), $"Script não encontrado: '{fullPath}'.");
            return File.ReadAllText(fullPath);
        }

        private static string ExtractBuildBoardwalkCall(string source, string boardwalkNameLiteral)
        {
            string marker = $"\"{boardwalkNameLiteral}\"";
            int nameIdx = source.IndexOf(marker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(nameIdx, 0, $"Chamada BuildBoardwalk para '{boardwalkNameLiteral}' não encontrada.");

            int callIdx = source.LastIndexOf("BuildBoardwalk(", nameIdx, StringComparison.Ordinal);
            Assert.GreaterOrEqual(callIdx, 0, $"Início de BuildBoardwalk( para '{boardwalkNameLiteral}' não encontrado.");

            int openParen = source.IndexOf('(', callIdx);
            int depth = 0;
            for (int i = openParen; i < source.Length; i++)
            {
                char c = source[i];
                if (c == '(') depth++;
                else if (c == ')')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(callIdx, i - callIdx + 1);
                }
            }

            Assert.Fail($"Chamada BuildBoardwalk para '{boardwalkNameLiteral}' sem parêntese de fechamento.");
            return string.Empty;
        }

        private static string ExtractBracedBlock(string source, string anchorText)
        {
            int anchorIdx = source.IndexOf(anchorText, StringComparison.Ordinal);
            Assert.GreaterOrEqual(anchorIdx, 0, $"Trecho '{anchorText}' não encontrado.");

            int openBrace = source.IndexOf('{', anchorIdx);
            Assert.GreaterOrEqual(openBrace, 0, $"Bloco '{{...}}' após '{anchorText}' não encontrado.");

            int depth = 0;
            for (int i = openBrace; i < source.Length; i++)
            {
                char c = source[i];
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openBrace, i - openBrace + 1);
                }
            }

            Assert.Fail($"Bloco '{{...}}' após '{anchorText}' sem chave de fechamento.");
            return string.Empty;
        }

        [Test]
        public void WeatheredTimberWalkwayBuilder_DeclaresDefaultsAssignsObstacleLayerAndCountsRailings()
        {
            string src = ReadAssetScript("Scripts/Presentation/Environment/WeatheredTimberWalkwayBuilder.cs");

            Assert.IsTrue(
                Regex.IsMatch(src, @"\bpublic\s+int\s+RailingColliderCount\s*;"),
                "BuiltWalkway deve declarar 'public int RailingColliderCount;'.");

            Assert.IsTrue(
                Regex.IsMatch(src, @"\bbool\s+addRailingColliders\s*=\s*true\b"),
                "BuildBoardwalk deve usar 'bool addRailingColliders = true' como padrão.");

            string railingBlock = ExtractBracedBlock(src, "if (addRailingColliders && addLowRailings");
            Assert.IsTrue(
                railingBlock.IndexOf("SolidWorldPropColliders.ObstacleLayerIndex", StringComparison.Ordinal) >= 0,
                "Colisores de corrimão devem usar SolidWorldPropColliders.ObstacleLayerIndex.");
            Assert.IsTrue(
                Regex.IsMatch(railingBlock, @"\bresult\.RailingColliderCount\s*\+\+\s*;"),
                "Bloco de corrimãos deve incrementar 'result.RailingColliderCount++;'.");
        }

        [Test]
        public void KharDunPhase1Skyline_BuildsBothBoardwalksWithWalkableAndRailingCollidersEnabled()
        {
            string src = ReadAssetScript("Scripts/Presentation/Environment/KharDunPhase1Skyline.cs");

            string[] boardwalks = { "KD_Boardwalk_ExpeditionTrail", "KD_Boardwalk_CaveApproach" };
            foreach (string name in boardwalks)
            {
                string call = ExtractBuildBoardwalkCall(src, name);
                Assert.IsTrue(
                    Regex.IsMatch(call, @"\baddWalkableCollider\s*:\s*true\b"),
                    $"'{name}' deve ser construída com addWalkableCollider: true.");
                Assert.IsTrue(
                    Regex.IsMatch(call, @"\baddRailingColliders\s*:\s*true\b"),
                    $"'{name}' deve ser construída com addRailingColliders: true.");
            }
        }

        [Test]
        public void SelvaVyrWorldBuilder_KeepsSwampDockOpenWithoutRailingsOrRailingColliders()
        {
            string src = ReadAssetScript("Scripts/Presentation/SelvaVyr/SelvaVyrWorldBuilder.cs");
            string call = ExtractBuildBoardwalkCall(src, "SV_Boardwalk_SwampDock");

            Assert.IsTrue(
                Regex.IsMatch(call, @"\baddLowRailings\s*:\s*false\b"),
                "'SV_Boardwalk_SwampDock' deve manter addLowRailings: false.");
            Assert.IsTrue(
                Regex.IsMatch(call, @"\baddRailingColliders\s*:\s*false\b"),
                "'SV_Boardwalk_SwampDock' deve manter addRailingColliders: false.");
        }

        [Test]
        public void CharacterCollisionSweep_ClassifiesRailingTokenAsNonWalkableObstacle()
        {
            string src = ReadAssetScript("Scripts/Presentation/CharacterCollisionSweep.cs");
            string tokensBlock = ExtractBracedBlock(src, "NonWalkableObstacleTokens");

            Assert.IsTrue(
                Regex.IsMatch(tokensBlock, @"""railing"""),
                "NonWalkableObstacleTokens deve conter o token \"railing\".");
        }
    }
}
