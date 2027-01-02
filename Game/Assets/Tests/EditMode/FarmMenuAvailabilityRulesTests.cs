using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Farming;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Suite EditMode puro-Core (zero UnityEngine / zero Backend) validando a regra oficial
    /// <see cref="FarmMenuAvailabilityRules"/> e os contratos de guarda na UI para garantir que
    /// o menu/compartimento FAZENDA fique disponivel apenas no Modo Fazenda/Base colonizado.
    /// </summary>
    [TestFixture]
    public sealed class FarmMenuAvailabilityRulesTests
    {
        private static readonly string[] ValidBaseScenes =
        {
            "PlanetDiscover",
            "planetdiscover",
            "PLANETDISCOVER",
            " PlanetDiscover ",
            "\tPlanetDiscover\n"
        };

        private static readonly string[] NonBaseScenes =
        {
            "",
            null,
            "   ",
            "Scene_KharDun_CenarioA",
            "Scene_KharDun_Cavern",
            "Scene_KharDun_CenarioC",
            "Scene_MotherShip_Base",
            "Scene_AureaNexo",
            "Scene_VaelMora",
            "Scene_FerrumIX",
            "Scene_NoZero",
            "Scene_MiragemDeVidro",
            "Scene_SelvaVyr",
            "Scene_FendaDestrocos",
            "Scene_EclipsePerpetuo",
            "Scene_MarDeNevoa",
            "Scene_CoracaoAnu",
            "Scene_ArchonBase",
            "Scene_Secret_Aether",
            "Scene_Hangar360",
            "Scene_SquadBattle"
        };

        private static string ResolveGameAssetsRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < seeds.Length; s++)
            {
                string dir = seeds[s];
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(Path.Combine(candidate, "Scripts")))
                        return candidate;
                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts")))
                        return direct;
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }
            Assert.Fail("Nao foi possivel localizar Game/Assets.");
            return string.Empty;
        }

        private static string ReadRelativeAssetFile(params string[] relativeParts)
        {
            string[] allParts = new string[relativeParts.Length + 1];
            allParts[0] = ResolveGameAssetsRoot();
            Array.Copy(relativeParts, 0, allParts, 1, relativeParts.Length);
            string fullPath = Path.Combine(allParts);
            Assert.IsTrue(File.Exists(fullPath), $"Arquivo obrigatorio ausente: {fullPath}");
            return File.ReadAllText(fullPath);
        }

        private static string ExtractMethodBody(string source, string signatureMarker)
        {
            int sigIdx = source.IndexOf(signatureMarker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIdx, 0, $"Assinatura ausente: '{signatureMarker}'");
            int braceOpen = source.IndexOf('{', sigIdx);
            Assert.GreaterOrEqual(braceOpen, 0, $"Bloco '{{' ausente para: '{signatureMarker}'");

            int depth = 0;
            bool inStr = false;
            bool inVerbatim = false;
            bool inChar = false;
            bool inLineComment = false;
            bool inBlockComment = false;

            for (int i = braceOpen; i < source.Length; i++)
            {
                char ch = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (ch == '\n') inLineComment = false;
                    continue;
                }
                if (inBlockComment)
                {
                    if (ch == '*' && next == '/') { inBlockComment = false; i++; }
                    continue;
                }
                if (inStr)
                {
                    if (inVerbatim)
                    {
                        if (ch == '"' && next == '"') { i++; continue; }
                        if (ch == '"') { inStr = false; inVerbatim = false; }
                    }
                    else
                    {
                        if (ch == '\\') { i++; continue; }
                        if (ch == '"') { inStr = false; }
                    }
                    continue;
                }
                if (inChar)
                {
                    if (ch == '\\') { i++; continue; }
                    if (ch == '\'') { inChar = false; }
                    continue;
                }

                if (ch == '/' && next == '/') { inLineComment = true; i++; continue; }
                if (ch == '/' && next == '*') { inBlockComment = true; i++; continue; }
                if (ch == '@' && next == '"') { inStr = true; inVerbatim = true; i++; continue; }
                if (ch == '"') { inStr = true; inVerbatim = false; continue; }
                if (ch == '\'') { inChar = true; continue; }

                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(sigIdx, i - sigIdx + 1);
                }
            }

            Assert.Fail($"Fechamento '}}' nao encontrado para: '{signatureMarker}'");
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

        private static List<string> FindForbiddenUnicodeIconsInSource(string source, string fileLabel)
        {
            var violations = new List<string>();
            string[] lines = source.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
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
                        violations.Add($"{fileLabel}:{lineIdx + 1} U+{cp:X4}");
                        break;
                    }
                }
            }
            return violations;
        }

        [Test]
        public void PlanetaryBaseSceneName_MatchesPlanetDiscover()
        {
            Assert.AreEqual("PlanetDiscover", FarmMenuAvailabilityRules.PlanetaryBaseSceneName);
        }

        [Test]
        public void IsPlanetaryBaseScene_AcceptsOnlyTrimmedCaseInsensitivePlanetDiscover()
        {
            foreach (string valid in ValidBaseScenes)
            {
                Assert.IsTrue(FarmMenuAvailabilityRules.IsPlanetaryBaseScene(valid),
                    $"Cena valida da base deve retornar true: '{valid}'");
            }

            foreach (string invalid in NonBaseScenes)
            {
                Assert.IsFalse(FarmMenuAvailabilityRules.IsPlanetaryBaseScene(invalid),
                    $"Cena fora da base planetaria deve retornar false: '{invalid ?? "<null>"}'");
            }
        }

        [Test]
        public void IsFarmMenuAvailable_BoolOverload_ReturnsTrueOnlyInColonizedBaseMode()
        {
            // Defaults opcionais (isSquadBattleActive = false, isPlanetSurfaceVisible = true)
            Assert.IsTrue(FarmMenuAvailabilityRules.IsFarmMenuAvailable(
                isFarmAndExploreMode: true,
                isInChapter01KharDun: false,
                isActivePlanetConquered: true,
                activeSceneName: "PlanetDiscover"));

            foreach (string validScene in ValidBaseScenes)
            {
                Assert.IsTrue(FarmMenuAvailabilityRules.IsFarmMenuAvailable(
                    isFarmAndExploreMode: true,
                    isInChapter01KharDun: false,
                    isActivePlanetConquered: true,
                    activeSceneName: validScene,
                    isSquadBattleActive: false,
                    isPlanetSurfaceVisible: true),
                    $"Deve liberar menu Fazenda na cena '{validScene}'.");
            }

            // Cada pre-condicao individual falhando deve bloquear o menu Fazenda
            Assert.IsFalse(FarmMenuAvailabilityRules.IsFarmMenuAvailable(false, false, true, "PlanetDiscover", false, true),
                "Fora de FarmAndExplore (SpaceFlight3D, StarMap, OrbitalCombat, TacticalCombat, FreeRoamArenaCombat, PvPArena) deve bloquear.");
            Assert.IsFalse(FarmMenuAvailabilityRules.IsFarmMenuAvailable(true, true, true, "PlanetDiscover", false, true),
                "Capitulo 01 Khar'Dun deve bloquear.");
            Assert.IsFalse(FarmMenuAvailabilityRules.IsFarmMenuAvailable(true, false, false, "PlanetDiscover", false, true),
                "Planeta nao conquistado deve bloquear.");
            Assert.IsFalse(FarmMenuAvailabilityRules.IsFarmMenuAvailable(true, false, true, "PlanetDiscover", true, true),
                "SquadBattle ativo deve bloquear.");
            Assert.IsFalse(FarmMenuAvailabilityRules.IsFarmMenuAvailable(true, false, true, "PlanetDiscover", false, false),
                "Superficie planetaria oculta deve bloquear.");

            foreach (string scene in NonBaseScenes)
            {
                Assert.IsFalse(FarmMenuAvailabilityRules.IsFarmMenuAvailable(true, false, true, scene, false, true),
                    $"Cena invalida '{scene ?? "<null>"}' deve bloquear menu Fazenda.");
            }
        }

        [Test]
        public void IsFarmMenuAvailable_ConquestStageOverload_AllowsOnlyConquered()
        {
            foreach (PlanetConquestStage stage in Enum.GetValues(typeof(PlanetConquestStage)))
            {
                bool expected = stage == PlanetConquestStage.Conquered;
                bool actual = FarmMenuAvailabilityRules.IsFarmMenuAvailable(
                    isFarmAndExploreMode: true,
                    isInChapter01KharDun: false,
                    activePlanetStage: stage,
                    activeSceneName: "PlanetDiscover",
                    isSquadBattleActive: false,
                    isPlanetSurfaceVisible: true);

                Assert.AreEqual(expected, actual,
                    $"Estagio de conquista {stage} retornou {actual}, esperado {expected}.");
            }

            // Mesmo Conquered deve ser bloqueado se outra pre-condicao falhar
            Assert.IsFalse(FarmMenuAvailabilityRules.IsFarmMenuAvailable(false, false, PlanetConquestStage.Conquered, "PlanetDiscover", false, true));
            Assert.IsFalse(FarmMenuAvailabilityRules.IsFarmMenuAvailable(true, true, PlanetConquestStage.Conquered, "PlanetDiscover", false, true));
            Assert.IsFalse(FarmMenuAvailabilityRules.IsFarmMenuAvailable(true, false, PlanetConquestStage.Conquered, "Scene_KharDun_CenarioA", false, true));
            Assert.IsFalse(FarmMenuAvailabilityRules.IsFarmMenuAvailable(true, false, PlanetConquestStage.Conquered, "PlanetDiscover", true, true));
            Assert.IsFalse(FarmMenuAvailabilityRules.IsFarmMenuAvailable(true, false, PlanetConquestStage.Conquered, "PlanetDiscover", false, false));
        }

        [Test]
        public void SourceContracts_UiGuardsAndMetaAndZeroForbiddenIcons()
        {
            string tabsSrc = ReadRelativeAssetFile("Scripts", "Presentation", "UI", "SplitCharacterModalPanel.InventoryTabs.cs");
            string farmSrc = ReadRelativeAssetFile("Scripts", "Presentation", "UI", "SplitCharacterModalPanel.FarmTab.cs");
            string mainSrc = ReadRelativeAssetFile("Scripts", "Presentation", "UI", "SplitCharacterModalPanel.cs");
            string rulesSrc = ReadRelativeAssetFile("Scripts", "Core", "Farming", "FarmMenuAvailabilityRules.cs");
            string rulesMeta = ReadRelativeAssetFile("Scripts", "Core", "Farming", "FarmMenuAvailabilityRules.cs.meta");
            string testsSrc = ReadRelativeAssetFile("Tests", "EditMode", "FarmMenuAvailabilityRulesTests.cs");

            // InventoryTabs.cs
            string isAvailBody = ExtractMethodBody(tabsSrc, "public bool IsFarmInventoryMenuAvailable(");
            StringAssert.Contains("FarmMenuAvailabilityRules.IsFarmMenuAvailable(", isAvailBody);
            StringAssert.Contains("session.CurrentMode == GameModeState.FarmAndExplore", isAvailBody);
            StringAssert.Contains("session.IsInChapter01KharDun", isAvailBody);
            StringAssert.Contains("session.IsActivePlanetConquered", isAvailBody);

            string selectCompBody = ExtractMethodBody(tabsSrc, "public void SelectInventoryCompartment(");
            StringAssert.Contains("IsFarmInventoryMenuAvailable()", selectCompBody);

            string openFarmBody = ExtractMethodBody(tabsSrc, "public void OpenFarmInventory(");
            StringAssert.Contains("IsFarmInventoryMenuAvailable()", openFarmBody);

            string ribbonBody = ExtractMethodBody(tabsSrc, "internal VisualElement BuildInventoryCompartmentAndFilterRibbon(");
            StringAssert.Contains("bool farmMenuAvailable = IsFarmInventoryMenuAvailable();", ribbonBody);
            int guardIdx = ribbonBody.IndexOf("if (!isPetsMode && farmMenuAvailable)", StringComparison.Ordinal);
            int btnIdx = ribbonBody.IndexOf("btn_inv_compartment_farm", StringComparison.Ordinal);
            Assert.GreaterOrEqual(guardIdx, 0, "Ribbon deve guardar o botao da Fazenda com if (!isPetsMode && farmMenuAvailable).");
            Assert.Greater(btnIdx, guardIdx, "btn_inv_compartment_farm deve ficar dentro do bloco protegido.");

            // FarmTab.cs
            string buildFarmBody = ExtractMethodBody(farmSrc, "internal void BuildFarmInventoryView(");
            StringAssert.Contains("IsFarmInventoryMenuAvailable()", buildFarmBody);

            string selectFilterBody = ExtractMethodBody(farmSrc, "public void SelectFarmCategoryFilter(");
            StringAssert.Contains("IsFarmInventoryMenuAvailable()", selectFilterBody);

            // SplitCharacterModalPanel.cs
            string buildInvBody = ExtractMethodBody(mainSrc, "private void BuildInventoryView(");
            StringAssert.Contains("if (IsFarmInventoryMenuAvailable())", buildInvBody);

            string sigBody = ExtractMethodBody(mainSrc, "private static ulong ComputeInventoryGridSignature(");
            StringAssert.Contains("session.IsActivePlanetConquered", sigBody);

            // FarmMenuAvailabilityRules.cs.meta valido
            Assert.IsTrue(Regex.IsMatch(rulesMeta, @"^guid:\s*[0-9a-f]{32}\s*$", RegexOptions.Multiline),
                "FarmMenuAvailabilityRules.cs.meta deve conter guid hexadecimal minusculo de 32 caracteres.");

            // Zero emojis/glifos Unicode proibidos no codigo novo
            var violations = FindForbiddenUnicodeIconsInSource(rulesSrc, "FarmMenuAvailabilityRules.cs");
            violations.AddRange(FindForbiddenUnicodeIconsInSource(testsSrc, "FarmMenuAvailabilityRulesTests.cs"));
            Assert.IsEmpty(violations, "Glifos Unicode proibidos encontrados:\n" + string.Join("\n", violations));
        }
    }
}
