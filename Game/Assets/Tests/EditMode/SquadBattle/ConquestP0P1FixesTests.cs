using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Testes deterministicos pure-Core EditMode cobrindo todas as correcoes P0/P1 de Conquista Planetaria,
    /// RTS SquadBattle, Base Arconde, Planetas Secretos, Servidor e contratos de integracao em Presentation.
    /// Sem dependencias de UnityEngine, UnityEditor ou Presentation.
    /// </summary>
    public sealed class ConquestP0P1FixesTests
    {
        private static readonly GameLanguage[] AllSevenLanguages =
        {
            GameLanguage.EN,
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.CH,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.AR
        };

        private static string ResolveRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                if (Directory.Exists(Path.Combine(dir, "Game", "Assets", "Scripts")))
                    return dir;
                if (Directory.Exists(Path.Combine(dir, "Assets", "Scripts")))
                    return Directory.GetParent(dir)?.FullName ?? dir;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Directory.GetCurrentDirectory();
        }

        private static string ReadRepoFile(string relativePath)
        {
            string full = Path.Combine(ResolveRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(full), $"Arquivo esperado ausente: {relativePath}");
            return File.ReadAllText(full);
        }

        private static string StripCSharpComments(string src)
        {
            if (string.IsNullOrEmpty(src)) return string.Empty;
            var sb = new System.Text.StringBuilder(src.Length);
            int i = 0;
            while (i < src.Length)
            {
                char c = src[i];
                char next = i + 1 < src.Length ? src[i + 1] : '\0';

                // Comentario de linha //
                if (c == '/' && next == '/')
                {
                    while (i < src.Length && src[i] != '\n') i++;
                    continue;
                }
                // Comentario de bloco /* ... */
                if (c == '/' && next == '*')
                {
                    i += 2;
                    while (i + 1 < src.Length && !(src[i] == '*' && src[i + 1] == '/')) i++;
                    i += 2;
                    continue;
                }
                // String verbatim @"..."
                if (c == '@' && next == '"')
                {
                    sb.Append(c);
                    sb.Append(next);
                    i += 2;
                    while (i < src.Length)
                    {
                        sb.Append(src[i]);
                        if (src[i] == '"')
                        {
                            if (i + 1 < src.Length && src[i + 1] == '"')
                            {
                                sb.Append(src[i + 1]);
                                i += 2;
                                continue;
                            }
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }
                // String regular "..." ou char literal '...'
                if (c == '"' || c == '\'')
                {
                    char quote = c;
                    sb.Append(c);
                    i++;
                    while (i < src.Length)
                    {
                        sb.Append(src[i]);
                        if (src[i] == '\\' && i + 1 < src.Length)
                        {
                            sb.Append(src[i + 1]);
                            i += 2;
                            continue;
                        }
                        if (src[i] == quote)
                        {
                            i++;
                            break;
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

        private static string ExtractMethodBody(string codeNoComments, string signatureStart)
        {
            int startIdx = codeNoComments.IndexOf(signatureStart, StringComparison.Ordinal);
            Assert.GreaterOrEqual(startIdx, 0, $"Assinatura nao encontrada: {signatureStart}");
            int openBraceIdx = codeNoComments.IndexOf('{', startIdx);
            Assert.GreaterOrEqual(openBraceIdx, 0, $"Abre-chaves nao encontrado para: {signatureStart}");
            int depth = 0;
            for (int i = openBraceIdx; i < codeNoComments.Length; i++)
            {
                char ch = codeNoComments[i];
                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return codeNoComments.Substring(startIdx, i - startIdx + 1);
                }
            }
            Assert.Fail($"Metodo sem fechamento de chaves balanceado: {signatureStart}");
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

        private static void AdvanceSim(SquadBattleSim sim, float seconds)
        {
            float step = SquadBattleSim.FixedStep;
            int ticks = Math.Max(1, (int)Math.Ceiling(seconds / step));
            for (int i = 0; i < ticks; i++)
                sim.Tick(step);
        }

        private static void AdvanceUntilComplete(SquadBattleSim sim, SquadEntity building, float maxSeconds)
        {
            float step = SquadBattleSim.FixedStep;
            int maxTicks = Math.Max(1, (int)Math.Ceiling(maxSeconds / step));
            for (int i = 0; i < maxTicks && building.UnderConstruction; i++)
                sim.Tick(step);
        }

        private static SquadBattleSim BuildTheaterSim(string planetId, out SquadPlanetTheaterSpec spec)
        {
            spec = SquadPlanetTheaterCatalog.GetForPlanetId(planetId);
            var sim = new SquadBattleSim(spec.WidthTiles, spec.HeightTiles);
            sim.FogEnabled = false;
            SquadMapCatalog.BuildForPlanet(sim, spec, null, null, startWithoutPlayerMain: false);
            return sim;
        }

        // ------------------------------------------------------------------
        // 1. SquadGrid.FindPath (96x96) + Waypoints de CanyonDunas e LabirintoPrismas
        // ------------------------------------------------------------------

        [Test]
        public void SquadGrid_FindPath_DefaultMaxExpanded_CoversFull96x96ComplexMaze()
        {
            var grid = new SquadGrid(96, 96);

            // Borda externa intransponivel (igual aos mapas de Conquista).
            grid.BlockRect(0, 0, 95, 0);
            grid.BlockRect(0, 95, 95, 95);
            grid.BlockRect(0, 0, 0, 95);
            grid.BlockRect(95, 0, 95, 95);

            // Caixa [3..89]x[3..89] fechada exceto na fenda ortogonal (3,3)-(3,4).
            // Com inicio em (48,48) e destino em (92,92), A* precisa expandir os 7.225 tiles
            // internos antes de escapar por (3,4) e contornar ate (92,92) - falha se maxExpanded <= 6000.
            grid.BlockRect(89, 3, 89, 89);
            grid.BlockRect(3, 89, 89, 89);
            grid.BlockRect(3, 5, 3, 89);
            grid.BlockRect(4, 3, 89, 3);

            Vec2 start = grid.TileCenter(48, 48);
            Vec2 goal = grid.TileCenter(92, 92);

            List<Vec2> limited = grid.FindPath(start, goal, maxExpanded: 6000);
            float limitedEndDist = limited.Count > 0 ? Vec2.Distance(limited[limited.Count - 1], goal) : float.MaxValue;
            Assert.Greater(limitedEndDist, SquadGrid.TileSize * 2f,
                "Labirinto 96x96 deveria exigir mais de 6000 expansoes para provar cobertura >= 9216.");

            List<Vec2> defaultPath = grid.FindPath(start, goal);
            Assert.IsNotNull(defaultPath);
            Assert.Greater(defaultPath.Count, 0, "FindPath com maxExpanded padrao deve encontrar rota completa no labirinto 96x96.");
            Assert.LessOrEqual(Vec2.Distance(defaultPath[defaultPath.Count - 1], goal), SquadGrid.TileSize * 1.5f,
                $"FindPath padrao parou longe do objetivo (final={defaultPath[defaultPath.Count - 1]}, goal={goal}).");

            List<Vec2> largeUnitPath = grid.FindPath(start, goal, 12000, unitRadius: 1.5f);
            Assert.IsNotNull(largeUnitPath);
            Assert.Greater(largeUnitPath.Count, 0);
            Assert.LessOrEqual(Vec2.Distance(largeUnitPath[largeUnitPath.Count - 1], goal), SquadGrid.TileSize * 1.5f,
                "FindPath com unitRadius grande deve concluir o contorno 96x96.");
        }

        [Test]
        public void SquadMapCatalog_CanyonDunas_MidWaypointsAreClearOfTerrainBlocks()
        {
            var sim = BuildTheaterSim("planet_duna", out var spec);
            Assert.AreEqual(SquadTheaterLayoutKind.CanyonDunas, spec.LayoutKind);

            var midWps = SquadLaneWaveSystem.GetWaypoints(sim.ActiveMap, SquadLaneId.Mid, SquadFaction.Expedition);
            Assert.GreaterOrEqual(midWps.Length, 5);

            for (int i = 1; i <= 3; i++)
            {
                Vec2 wp = midWps[i];
                int tx = sim.Grid.TileX(wp.X);
                int tz = sim.Grid.TileZ(wp.Z);
                Assert.IsFalse(sim.Grid.IsTerrainBlocked(tx, tz),
                    $"CanyonDunas Mid WP[{i}] ({wp.X:0.00},{wp.Z:0.00}) tile ({tx},{tz}) nao pode estar bloqueado por rocha.");
                Assert.IsTrue(sim.Grid.IsWalkable(tx, tz),
                    $"CanyonDunas Mid WP[{i}] ({wp.X:0.00},{wp.Z:0.00}) tile ({tx},{tz}) deve estar caminhavel.");
            }
        }

        [Test]
        public void SquadMapCatalog_LabirintoPrismas_MidWaypointsAndTowerM2ClearOfRock()
        {
            var sim = BuildTheaterSim("planet_cristal", out var spec);
            Assert.AreEqual(SquadTheaterLayoutKind.LabirintoPrismas, spec.LayoutKind);

            var midWps = SquadLaneWaveSystem.GetWaypoints(sim.ActiveMap, SquadLaneId.Mid, SquadFaction.Expedition);
            Assert.GreaterOrEqual(midWps.Length, 5);

            for (int i = 1; i <= 3; i++)
            {
                Vec2 wp = midWps[i];
                int tx = sim.Grid.TileX(wp.X);
                int tz = sim.Grid.TileZ(wp.Z);
                Assert.IsFalse(sim.Grid.IsTerrainBlocked(tx, tz),
                    $"LabirintoPrismas Mid WP[{i}] ({wp.X:0.00},{wp.Z:0.00}) tile ({tx},{tz}) bloqueado.");
                Assert.IsTrue(sim.Grid.IsWalkable(tx, tz),
                    $"LabirintoPrismas Mid WP[{i}] ({wp.X:0.00},{wp.Z:0.00}) tile ({tx},{tz}) nao caminhavel.");
            }

            // TowerM2 (torre avancada do meio em ws * 0.34 / ws * 0.66) e seu entorno devem estar livres de rocha.
            float ws = sim.ActiveMap.WorldSize;
            var expectedTowers = new[]
            {
                new Vec2(ws * 0.34f, ws * 0.34f),
                new Vec2(ws * 0.66f, ws * 0.66f)
            };

            foreach (var pos in expectedTowers)
            {
                var tower = sim.Entities.FirstOrDefault(e =>
                    e.IsBuilding && e.Building != null && e.Building.StructureBranch == SquadStructureBranch.Tower
                    && Vec2.Distance(e.Pos, pos) <= 4f);
                Assert.IsNotNull(tower, $"TowerM2 esperada perto de ({pos.X:0.0},{pos.Z:0.0}) em LabirintoPrismas.");

                int tx = sim.Grid.TileX(tower.Pos.X);
                int tz = sim.Grid.TileZ(tower.Pos.Z);
                Assert.IsFalse(sim.Grid.IsTerrainBlocked(tx, tz),
                    $"TowerM2 em ({tower.Pos.X:0.0},{tower.Pos.Z:0.0}) esta sobre terreno bloqueado.");

                var rockDecor = sim.ActiveMap.Decor
                    .Where(d => d.Kind == "rock" || d.Kind == "cliff")
                    .ToList();
                foreach (var dec in rockDecor)
                {
                    float dist = Vec2.Distance(tower.Pos, dec.Pos);
                    Assert.GreaterOrEqual(dist, 4.0f,
                        $"TowerM2 em ({tower.Pos.X:0.0},{tower.Pos.Z:0.0}) esta perto demais de '{dec.Kind}' em ({dec.Pos.X:0.0},{dec.Pos.Z:0.0}): {dist:0.00}m.");
                }
            }
        }

        // ------------------------------------------------------------------
        // 2. ConquestLocalization (7 idiomas, >= 100 chaves, zero glifos proibidos)
        // ------------------------------------------------------------------

        [Test]
        public void ConquestLocalization_CoversAllSevenLanguages_WithAtLeast100NonEmptyKeys()
        {
            Assert.GreaterOrEqual(ConquestLocalization.KeyCount, 100,
                "ConquestLocalization precisa ter ao menos 100 chaves registradas.");
            Assert.AreEqual(ConquestLocalization.KeyCount, ConquestLocalization.AllKeys.Count);

            foreach (string key in ConquestLocalization.AllKeys)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(key), "Chave vazia em ConquestLocalization.");
                foreach (var lang in AllSevenLanguages)
                {
                    string value = ConquestLocalization.Get(lang, key);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(value),
                        $"Traducao vazia para chave '{key}' no idioma {lang}.");
                    Assert.AreNotEqual(key, value,
                        $"Traducao caiu na chave bruta '{key}' no idioma {lang}.");
                }
            }

            var prevLang = LocalizationCatalog.ActiveLanguage;
            try
            {
                foreach (var lang in AllSevenLanguages)
                {
                    LocalizationCatalog.ActiveLanguage = lang;
                    Assert.IsFalse(string.IsNullOrWhiteSpace(ConquestLocalization.CurrentLangCode()));
                    string sample = ConquestLocalization.T(ConquestLocalization.AllKeys.First());
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sample));
                }
            }
            finally
            {
                LocalizationCatalog.ActiveLanguage = prevLang;
            }
        }

        [Test]
        public void ConquestLocalization_ContainsZeroForbiddenUnicodeIconGlyphs()
        {
            var violations = new List<string>();
            foreach (string key in ConquestLocalization.AllKeys)
            {
                foreach (var lang in AllSevenLanguages)
                {
                    string value = ConquestLocalization.Get(lang, key);
                    for (int i = 0; i < value.Length; i++)
                    {
                        int cp = char.IsHighSurrogate(value, i) && i + 1 < value.Length && char.IsLowSurrogate(value, i + 1)
                            ? char.ConvertToUtf32(value, i++)
                            : value[i];
                        if (IsForbiddenIconCodePoint(cp))
                        {
                            violations.Add($"{key}[{lang}]=U+{cp:X4}");
                            break;
                        }
                    }
                }
            }

            Assert.IsEmpty(violations,
                "ConquestLocalization contem glifos/emojis Unicode proibidos: " + string.Join(", ", violations.Take(20)));
        }

        // ------------------------------------------------------------------
        // 3. CompletePlanetaryConquestBattle: anti-farm + isolamento autoFoundBase: false
        //    (pure-Core via PlanetConquestManager; GameSession reside em Backend com UnityEngine
        //     e e executado diretamente nas suites EditMode completas — aqui mantemos guardas
        //     estruturais sem comentarios para manter este arquivo executavel em E2EHarness.dll)
        // ------------------------------------------------------------------

        [Test]
        public void CompletePlanetaryConquestBattle_RepeatWin_GrantsStrictlyReducedReward()
        {
            var rarities = new[] { PlanetRarity.Common, PlanetRarity.Rare, PlanetRarity.Legendary };
            foreach (var rarity in rarities)
            {
                for (int danger = 1; danger <= 4; danger++)
                {
                    var full = PlanetConquestManager.ComputeBattleRewards(rarity, danger, won: true);
                    var skirmish = PlanetConquestManager.ComputeRepeatSkirmishRewards(rarity, danger);

                    Assert.Less(skirmish.Sovereigns, full.Sovereigns,
                        $"SOB de revanche deve ser menor ({rarity}/D{danger}).");
                    Assert.Less(skirmish.CrystalDust, full.CrystalDust,
                        $"CrystalDust de revanche deve ser menor ({rarity}/D{danger}).");
                    Assert.Less(skirmish.Metals, full.Metals,
                        $"Metais de revanche devem ser menores ({rarity}/D{danger}).");
                    Assert.Less(skirmish.Minerals, full.Minerals,
                        $"Minerais de revanche devem ser menores ({rarity}/D{danger}).");
                    Assert.Less(skirmish.Organic, full.Organic,
                        $"Organicos de revanche devem ser menores ({rarity}/D{danger}).");

                    Assert.LessOrEqual(skirmish.Sovereigns, PlanetConquestManager.RepeatSkirmishMaxSovereigns);
                    Assert.LessOrEqual(skirmish.CrystalDust, PlanetConquestManager.RepeatSkirmishMaxCrystalDust);
                    Assert.LessOrEqual(skirmish.Metals, PlanetConquestManager.RepeatSkirmishMaxMetals);
                    Assert.LessOrEqual(skirmish.Minerals, PlanetConquestManager.RepeatSkirmishMaxMinerals);
                    Assert.LessOrEqual(skirmish.Organic, PlanetConquestManager.RepeatSkirmishMaxOrganic);
                }
            }

            // Verifica que bonus gigantes tambem ficam contidos pelo cap anti-farm.
            var capped = PlanetConquestManager.ComputeRepeatSkirmishRewards(
                PlanetRarity.Legendary, 4, bonusMetals: 50000, bonusMinerals: 50000, bonusOrganic: 50000);
            Assert.LessOrEqual(capped.Metals, PlanetConquestManager.RepeatSkirmishMaxMetals);
            Assert.LessOrEqual(capped.Minerals, PlanetConquestManager.RepeatSkirmishMaxMinerals);
            Assert.LessOrEqual(capped.Organic, PlanetConquestManager.RepeatSkirmishMaxOrganic);

            // Execucao direta pure-Core do estado de vitorias pre-colonia e bloqueio de santuario non-RTS.
            var galaxy = new StarGalaxySystem();
            var conquest = new PlanetConquestManager();
            conquest.EnsureInitializedForGalaxy(galaxy);

            var secretSanctuary = galaxy.EnsureSecretPlanetAetherUnlocked();
            Assert.IsNotNull(secretSanctuary);
            Assert.IsFalse(conquest.MarkGroundConquestBattleWon(secretSanctuary, out _),
                "planet_secret_aether nao pode aceitar MarkGroundConquestBattleWon.");

            var terraVerde = galaxy.GetPlanet("planet_terra_verde");
            Assert.IsNotNull(terraVerde);
            var recBefore = conquest.GetRecord(terraVerde.PlanetId);
            Assert.IsTrue(recBefore == null || (!recBefore.IsConquered && !recBefore.GroundBattleWon && recBefore.GroundBattlesWonCount == 0));

            Assert.IsTrue(conquest.MarkGroundConquestBattleWon(terraVerde, out _));
            var recAfterFirst = conquest.GetRecord(terraVerde.PlanetId);
            Assert.IsNotNull(recAfterFirst);
            Assert.IsTrue(recAfterFirst.GroundBattleWon);
            Assert.AreEqual(1, recAfterFirst.GroundBattlesWonCount);
            Assert.IsFalse(recAfterFirst.IsConquered);
            Assert.AreEqual(PlanetConquestStage.ReadyForMothershipLanding, recAfterFirst.Stage);

            // Segunda vitoria ANTES de fundar colonia deve elevar o contador mantendo IsConquered == false.
            Assert.IsTrue(conquest.MarkGroundConquestBattleWon(terraVerde, out _));
            var recAfterRepeat = conquest.GetRecord(terraVerde.PlanetId);
            Assert.AreEqual(2, recAfterRepeat.GroundBattlesWonCount);
            Assert.IsFalse(recAfterRepeat.IsConquered);

            // Guarda estrutural minima sem comentarios no wrapper de sessao (Backend nao compilavel em pure-Core).
            string sessionCode = StripCSharpComments(ReadRepoFile("Game/Assets/Scripts/Backend/GameSession.cs"));
            string methodBody = ExtractMethodBody(sessionCode, "public ActionResult CompletePlanetaryConquestBattle(");

            var conqueredRead = Regex.Match(methodBody, @"\.IsConquered\b");
            var groundWonRead = Regex.Match(methodBody, @"\.GroundBattleWon\b");
            var groundCountRead = Regex.Match(methodBody, @"\.GroundBattlesWonCount\b");
            int markWonIdx = methodBody.IndexOf("MarkGroundConquestBattleWon(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(markWonIdx, 0, "CompletePlanetaryConquestBattle deve chamar MarkGroundConquestBattleWon.");
            Assert.IsTrue(conqueredRead.Success && conqueredRead.Index < markWonIdx,
                "CompletePlanetaryConquestBattle deve ler IsConquered ANTES de MarkGroundConquestBattleWon.");
            Assert.IsTrue(groundWonRead.Success && groundWonRead.Index < markWonIdx,
                "CompletePlanetaryConquestBattle deve ler GroundBattleWon ANTES de MarkGroundConquestBattleWon.");
            Assert.IsTrue(groundCountRead.Success && groundCountRead.Index < markWonIdx,
                "CompletePlanetaryConquestBattle deve ler GroundBattlesWonCount ANTES de MarkGroundConquestBattleWon.");
            Assert.IsTrue(Regex.IsMatch(methodBody, @"\bLastConquestWasRepeatSkirmish\s*="),
                "CompletePlanetaryConquestBattle deve atualizar LastConquestWasRepeatSkirmish.");
            Assert.IsTrue(methodBody.Contains("ComputeRepeatSkirmishRewards("),
                "CompletePlanetaryConquestBattle deve usar ComputeRepeatSkirmishRewards em vitorias repetidas.");
        }

        [Test]
        public void CompletePlanetaryConquestBattle_AutoFoundBaseFalse_PreservesActiveSessionState()
        {
            string sessionCode = StripCSharpComments(ReadRepoFile("Game/Assets/Scripts/Backend/GameSession.cs"));
            string methodBody = ExtractMethodBody(sessionCode, "public ActionResult CompletePlanetaryConquestBattle(");

            var ifMatch = Regex.Match(methodBody, @"\bif\s*\(\s*autoFoundBase\s*\)");
            Assert.IsTrue(ifMatch.Success, "CompletePlanetaryConquestBattle deve ramificar em if (autoFoundBase).");
            int openBraceIdx = methodBody.IndexOf('{', ifMatch.Index);
            Assert.GreaterOrEqual(openBraceIdx, 0);
            int depth = 0;
            int closeBraceIdx = -1;
            for (int i = openBraceIdx; i < methodBody.Length; i++)
            {
                if (methodBody[i] == '{') depth++;
                else if (methodBody[i] == '}')
                {
                    depth--;
                    if (depth == 0) { closeBraceIdx = i; break; }
                }
            }
            Assert.Greater(closeBraceIdx, openBraceIdx, "Bloco if (autoFoundBase) mal balanceado.");
            int elseIdx = methodBody.IndexOf("else", closeBraceIdx, StringComparison.Ordinal);
            Assert.GreaterOrEqual(elseIdx, 0, "CompletePlanetaryConquestBattle deve ter ramo else para autoFoundBase == false.");

            string beforeBranch = methodBody.Substring(0, ifMatch.Index);
            string elseBranch = methodBody.Substring(elseIdx);

            // Nem antes do if(autoFoundBase), nem no else pode chamar transicao de pouso ou mutar estado ativo da sessao.
            var forbiddenOutsideAutoFound = new[]
            {
                ("StartPlanetConquestFromMotherShip(", @"\bStartPlanetConquestFromMotherShip\s*\("),
                ("CompleteMothershipLandingConquest(", @"\bCompleteMothershipLandingConquest\s*\("),
                ("ActivePlanet =", @"\bActivePlanet\s*=(?!=)"),
                ("CurrentMode =", @"\bCurrentMode\s*=(?!=)"),
                ("IsInsideMotherShip =", @"\bIsInsideMotherShip\s*=(?!=)"),
                ("CurrentSaveLocationLabel =", @"\bCurrentSaveLocationLabel\s*=(?!=)"),
                ("Chapter01.IsActive =", @"\bChapter01\.IsActive\s*=(?!=)"),
                ("HeroWorldX =", @"\bHeroWorldX\s*=(?!=)"),
                ("HeroWorldZ =", @"\bHeroWorldZ\s*=(?!=)")
            };
            foreach (var (label, pattern) in forbiddenOutsideAutoFound)
            {
                Assert.IsFalse(Regex.IsMatch(beforeBranch, pattern),
                    $"CompletePlanetaryConquestBattle nao pode executar '{label}' antes de if (autoFoundBase).");
                Assert.IsFalse(Regex.IsMatch(elseBranch, pattern),
                    $"Ramo autoFoundBase=false nao pode executar '{label}'.");
            }
            Assert.IsTrue(Regex.IsMatch(elseBranch, @"\bOnPlanetConquestStageChanged\s*\?\.\s*Invoke\s*\("));
        }

        // ------------------------------------------------------------------
        // 4. Correcoes de SquadBattleSim, Catalogos, Upgrade e Bioma
        // ------------------------------------------------------------------

        [Test]
        public void TerraNovaTutorial_DoesNotCompleteStep3OnTryTrainQueue_OnlyAfterSpawnTrained()
        {
            var sim = new SquadBattleSim(48, 48);
            sim.FogEnabled = false;
            sim.TerraNovaTutorial = new TerraNovaRtsTutorialState();

            var p = sim.Player(SquadFaction.Expedition);
            p.Minerals = 2000;
            p.Metals = 1000;
            p.Organic = 500;

            var main = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(18f, 18f), complete: true);
            sim.PlaceBuilding(SquadCatalog.ExpSupply, SquadFaction.Expedition, new Vec2(18f, 28f), complete: true);
            var barracks = sim.PlaceBuilding(SquadCatalog.ExpBarracks, SquadFaction.Expedition, new Vec2(30f, 18f), complete: true);
            Assert.IsNotNull(main);
            Assert.IsNotNull(barracks);

            // Avanca Passo 1 (base) -> Passo 2 (minerador + coleta) -> Passo 3 (treinar soldados).
            sim.TerraNovaTutorial.NotifyBaseEstablished();
            sim.TerraNovaTutorial.NotifyMinerBuilt();
            sim.TerraNovaTutorial.NotifyResourceDelivered(PlanetResourceType.Minerals, 100);
            sim.TerraNovaTutorial.NotifyResourceDelivered(PlanetResourceType.Metals, 50);
            sim.TerraNovaTutorial.NotifyResourceDelivered(PlanetResourceType.OrganicMatter, 50);
            Assert.AreEqual(TerraNovaTutorialStep.Step3_TrainSoldiers, sim.TerraNovaTutorial.Step);

            var trainDef = SquadCatalog.Unit(SquadCatalog.ExpMelee);
            Assert.IsNotNull(trainDef);

            var trainRes = sim.TryTrain(barracks, SquadCatalog.ExpMelee);
            Assert.AreEqual(SquadCommandResult.Ok, trainRes);

            // Apenas enfileirar NAO pode concluir o Passo 3!
            Assert.AreEqual(TerraNovaTutorialStep.Step3_TrainSoldiers, sim.TerraNovaTutorial.Step,
                "Enfileirar soldado em TryTrain nao pode completar o Passo 3 antes de SpawnTrained.");
            Assert.AreEqual(0, sim.TerraNovaTutorial.SoldiersTrained);

            // Avanca ate SpawnTrained concluir.
            AdvanceSim(sim, trainDef.TrainSeconds + 1.5f);

            Assert.GreaterOrEqual(sim.TerraNovaTutorial.SoldiersTrained, 1,
                "SpawnTrained deve incrementar SoldiersTrained.");
            Assert.AreEqual(TerraNovaTutorialStep.Step4_CommandAttack, sim.TerraNovaTutorial.Step,
                "Passo 3 deve avancar para Passo 4 somente apos SpawnTrained.");
        }

        [Test]
        public void CanHitDomain_PreventsGroundMeleeFromDamagingOrCCingCosmicUnits_ViaOrderCast()
        {
            SquadConquestCatalog.EnsureInitialized();
            var sim = new SquadBattleSim(48, 48);
            sim.FogEnabled = false;

            var groundHeroDef = new SquadHeroDef
            {
                HeroId = "test_ground_melee_hero",
                NamePt = "Guerreiro Teste",
                Faction = SquadFaction.Expedition,
                Body = new SquadUnitDef
                {
                    Id = "test_ground_melee_body",
                    NamePt = "Corpo Terrestre",
                    Faction = SquadFaction.Expedition,
                    Role = SquadUnitRole.Melee,
                    MaxHp = 900,
                    MaxMana = 300,
                    Damage = 25,
                    AttackRange = 1.6f,
                    AttackCooldown = 1.0f,
                    MoveSpeed = 4.5f,
                    SightRange = 14f,
                    AltitudeLayer = SquadAltitudeLayer.Ground,
                    IsFlying = false,
                    CanTargetGround = true,
                    CanTargetAir = false,
                    TargetLayers = SquadAltitudeLayer.Ground
                }
            };
            groundHeroDef.Abilities.Add(new SquadAbilityDef
            {
                SkillId = "test_ground_stun",
                NamePt = "Golpe Sismico",
                Kind = SquadAbilityKind.Stun,
                ManaCost = 10,
                Cooldown = 2f,
                Range = 8f,
                Power = 120,
                Duration = 3f,
                RequiredHeroLevel = 1
            });

            var cosmicDef = new SquadUnitDef
            {
                Id = "test_cosmic_ship",
                NamePt = "Cruzador Orbital Teste",
                Faction = SquadFaction.Void,
                Role = SquadUnitRole.Ranged,
                MaxHp = 1000,
                Armor = 0,
                Damage = 0,
                AttackRange = 1f,
                AttackCooldown = 10f,
                MoveSpeed = 0f,
                SightRange = 10f,
                AltitudeLayer = SquadAltitudeLayer.Cosmic,
                IsFlying = true,
                FlightAltitude = 14f,
                CanTargetGround = false,
                CanTargetAir = false,
                TargetLayers = SquadAltitudeLayer.Cosmic
            };
            var cosmicHeroDef = new SquadHeroDef
            {
                HeroId = "test_cosmic_dummy_hero",
                NamePt = "Nave Orbital Dummy",
                Faction = SquadFaction.Void,
                Body = cosmicDef
            };

            var hero = sim.SpawnHero(groundHeroDef, new Vec2(30f, 30f));
            var cosmic = sim.SpawnHero(cosmicHeroDef, new Vec2(34f, 30f));
            float hpBefore = cosmic.Hp;

            Assert.IsFalse(sim.CanHitDomain(hero, cosmic),
                "Heroi terrestre corpo a corpo nao pode atingir camada Cosmic.");

            var castResult = sim.OrderCast(hero, 0, cosmic.Id, cosmic.Pos);
            AdvanceSim(sim, 1.5f);

            Assert.AreNotEqual(SquadCommandResult.Ok, castResult,
                "OrderCast de habilidade ofensiva terrestre em alvo Cosmic deve ser bloqueado.");
            Assert.AreEqual(hpBefore, cosmic.Hp, 0.01f,
                "Unidade Cosmic nao pode sofrer dano de habilidade terrestre corpo a corpo.");
            Assert.AreEqual(0f, cosmic.StunTimer, 0.01f,
                "Unidade Cosmic nao pode receber Stun de habilidade terrestre corpo a corpo.");
        }

        [Test]
        public void MagicImmune_BlocksAttackTypeSpell()
        {
            int dmgByFlag = SquadCombatRules.ResolveDamageWithTags(
                raw: 100,
                atk: SquadAttackType.Spell,
                armType: SquadArmorType.Heavy,
                armor: 0f,
                targetTags: SquadUnitTags.None,
                bonusDmg: 0,
                bonusVsTags: SquadUnitTags.None,
                isMagicImmune: true);
            Assert.AreEqual(0, dmgByFlag, "isMagicImmune=true deve bloquear SquadAttackType.Spell.");

            int dmgByTag = SquadCombatRules.ResolveDamageWithTags(
                raw: 100,
                atk: SquadAttackType.Spell,
                armType: SquadArmorType.Heavy,
                armor: 0f,
                targetTags: SquadUnitTags.MagicImmune,
                bonusDmg: 0,
                bonusVsTags: SquadUnitTags.None,
                isMagicImmune: false);
            Assert.AreEqual(0, dmgByTag, "Tag SquadUnitTags.MagicImmune deve bloquear SquadAttackType.Spell.");

            int dmgNormal = SquadCombatRules.ResolveDamageWithTags(
                raw: 100,
                atk: SquadAttackType.Spell,
                armType: SquadArmorType.Heavy,
                armor: 0f,
                targetTags: SquadUnitTags.None,
                bonusDmg: 0,
                bonusVsTags: SquadUnitTags.None,
                isMagicImmune: false);
            Assert.Greater(dmgNormal, 0, "Alvo nao-imune deve receber dano Spell normalmente.");
        }

        private static void AssertRealDetectorTowerLifecycle(
            string towerDefId,
            SquadFaction towerFaction,
            string cloakedUnitId,
            SquadFaction enemyFaction)
        {
            var towerDef = SquadCatalog.Building(towerDefId);
            Assert.IsNotNull(towerDef, $"{towerDefId} deve existir no SquadCatalog.");
            Assert.IsTrue(towerDef.IsDetector, $"{towerDefId} deve declarar IsDetector == true no catalogo real.");
            Assert.GreaterOrEqual(towerDef.DetectionRadius, 11f,
                $"{towerDefId} deve declarar DetectionRadius >= 11f no catalogo real.");

            // Fase 1: enquanto em construcao (UnderConstruction == true), NAO detecta inimigo camuflado.
            var simUnderBuild = new SquadBattleSim(48, 48);
            simUnderBuild.FogEnabled = false;

            var cloakedWhileBuilding = simUnderBuild.SpawnUnit(cloakedUnitId, enemyFaction, new Vec2(32f, 32f));
            Assert.IsNotNull(cloakedWhileBuilding, $"{cloakedUnitId} deve existir no catalogo.");
            Assert.IsTrue(cloakedWhileBuilding.IsCurrentlyCloaked, $"{cloakedUnitId} deve iniciar camuflado.");
            Assert.IsFalse(simUnderBuild.IsDetectedBy(towerFaction, cloakedWhileBuilding),
                $"Sem detector proximo, {cloakedUnitId} nao deve ser detectado.");

            var unfinishedTower = simUnderBuild.PlaceBuilding(towerDefId, towerFaction, new Vec2(36f, 32f), complete: false);
            Assert.IsNotNull(unfinishedTower);
            Assert.IsNull(unfinishedTower.Unit, $"{towerDefId} real nao deve depender de tower.Unit sintetico.");
            Assert.IsNotNull(unfinishedTower.Building);
            Assert.IsTrue(unfinishedTower.Building.IsDetector, $"{towerDefId} instanciada deve ter IsDetector == true.");
            Assert.GreaterOrEqual(unfinishedTower.Building.DetectionRadius, 11f);
            Assert.IsTrue(unfinishedTower.UnderConstruction);
            Assert.IsFalse(simUnderBuild.IsDetectedBy(towerFaction, cloakedWhileBuilding),
                $"{towerDefId} em construcao (UnderConstruction) nao deve detectar {cloakedUnitId}.");

            // Fase 2: conclui via ticks reais de TickBuilding -> OnBuildingCompleted (sem mutar UnderConstruction).
            var simComplete = new SquadBattleSim(48, 48);
            simComplete.FogEnabled = false;
            var completedTower = simComplete.PlaceBuilding(towerDefId, towerFaction, new Vec2(36f, 32f), complete: false);
            Assert.IsNotNull(completedTower);
            Assert.IsNull(completedTower.Unit);
            AdvanceUntilComplete(simComplete, completedTower, towerDef.BuildSeconds + 2.0f);
            Assert.IsFalse(completedTower.UnderConstruction, $"{towerDefId} deve concluir via TickBuilding.");
            Assert.IsTrue(completedTower.IsCompleteBuilding, $"{towerDefId} concluida deve reportar IsCompleteBuilding.");

            var cloakedInside = simComplete.SpawnUnit(cloakedUnitId, enemyFaction,
                new Vec2(completedTower.Pos.X - 4f, completedTower.Pos.Z));
            Assert.IsNotNull(cloakedInside);
            Assert.IsTrue(cloakedInside.IsCurrentlyCloaked);
            Assert.IsTrue(simComplete.IsDetectedBy(towerFaction, cloakedInside),
                $"{towerDefId} concluida deve detectar {cloakedUnitId} dentro de DetectionRadius.");

            // Fora de DetectionRadius (ainda dentro de SightRange=13f quando DetectionRadius=11f) nao deve detectar.
            var cloakedOutside = simComplete.SpawnUnit(cloakedUnitId, enemyFaction,
                new Vec2(completedTower.Pos.X + towerDef.DetectionRadius + 1f, completedTower.Pos.Z));
            Assert.IsNotNull(cloakedOutside);
            Assert.IsTrue(cloakedOutside.IsCurrentlyCloaked);
            Assert.IsFalse(simComplete.IsDetectedBy(towerFaction, cloakedOutside),
                $"{towerDefId} concluida nao deve detectar {cloakedUnitId} fora de DetectionRadius.");
        }

        [Test]
        public void DetectorBuilding_DetectsCloakedUnits()
        {
            SquadConquestCatalog.EnsureInitialized();
            AssertRealDetectorTowerLifecycle(
                SquadCatalog.ExpTower,
                SquadFaction.Expedition,
                "arc_inf_stalker",
                SquadFaction.Void);
            AssertRealDetectorTowerLifecycle(
                SquadCatalog.VoidTower,
                SquadFaction.Void,
                "anu_cls_saqueador",
                SquadFaction.Expedition);
        }

        [Test]
        public void VoidWorker_IsFlyingAndAltitudeLayerAir()
        {
            SquadConquestCatalog.EnsureInitialized();
            var def = SquadCatalog.Unit(SquadCatalog.VoidWorker);
            Assert.IsNotNull(def);
            Assert.IsTrue(def.IsFlying, "VoidWorker deve ter IsFlying == true.");
            Assert.AreEqual(SquadAltitudeLayer.Air, def.AltitudeLayer, "VoidWorker deve ter AltitudeLayer == Air.");
            Assert.AreEqual(SquadAltitudeLayer.Air, def.ResolveAltitudeLayer(),
                "VoidWorker.ResolveAltitudeLayer() deve retornar Air.");
        }

        [Test]
        public void GeneralAltar_HasExplicitUpgradeRuleInSquadStructureUpgradeRules()
        {
            var archon = new SquadPlayerState { Faction = SquadFaction.Void };
            int prevMin = 0;
            int prevMet = 0;
            for (int level = 1; level < SquadStructureUpgradeRules.MaxLevel; level++)
            {
                archon.SetStructureLevel(SquadStructureBranch.GeneralAltar, level);
                var spec = SquadStructureUpgradeRules.GetUpgradeSpec(archon, SquadStructureBranch.GeneralAltar, SquadFaction.Void);
                Assert.IsNotNull(spec);
                Assert.AreEqual(SquadStructureBranch.GeneralAltar, spec.Branch);
                Assert.AreEqual(level, spec.CurrentLevel);
                Assert.AreEqual(level + 1, spec.NextLevel);
                Assert.IsFalse(spec.IsMaxed);
                Assert.Greater(spec.CostMinerals, prevMin, $"Custo de Minerais do GeneralAltar deve crescer no Nv.{level + 1}.");
                Assert.Greater(spec.CostMetals, prevMet, $"Custo de Metais do GeneralAltar deve crescer no Nv.{level + 1}.");
                Assert.AreEqual(Math.Max(1, level), spec.RequiredCitadelLevel);
                Assert.AreNotEqual("Estrutura", spec.TitlePt);
                Assert.IsTrue(spec.TitlePt.Contains("Altar"), $"TitlePt inesperado para GeneralAltar: {spec.TitlePt}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.BenefitSummaryPt));
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.UnlockSummaryPt));
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.ThumbnailPath));
                prevMin = spec.CostMinerals;
                prevMet = spec.CostMetals;
            }

            archon.SetStructureLevel(SquadStructureBranch.GeneralAltar, SquadStructureUpgradeRules.MaxLevel);
            var maxSpec = SquadStructureUpgradeRules.GetUpgradeSpec(archon, SquadStructureBranch.GeneralAltar, SquadFaction.Void);
            Assert.IsTrue(maxSpec.IsMaxed);
            Assert.AreEqual(0, maxSpec.CostMinerals);
            Assert.AreEqual(0, maxSpec.CostMetals);

            Assert.AreEqual(1.00f, SquadStructureUpgradeRules.GetGeneralAltarReviveSpeedMultiplier(1), 1e-4f);
            Assert.AreEqual(1.48f, SquadStructureUpgradeRules.GetGeneralAltarReviveSpeedMultiplier(5), 1e-4f);
            Assert.AreEqual(0.00f, SquadStructureUpgradeRules.GetGeneralAltarHpBonusPct(1), 1e-4f);
            Assert.AreEqual(0.32f, SquadStructureUpgradeRules.GetGeneralAltarHpBonusPct(5), 1e-4f);

            // Execucao direta em SquadBattleSim real: exige estrutura GeneralAltar construida e aplica bonus de HP/nivel.
            SquadConquestCatalog.EnsureInitialized();
            var sim = new SquadBattleSim(48, 48);
            sim.FogEnabled = false;
            var p = sim.Player(SquadFaction.Void);
            p.Minerals = 5000;
            p.Metals = 5000;
            sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(16f, 16f), complete: true);
            sim.PlaceBuilding(SquadCatalog.VoidBarracks, SquadFaction.Void, new Vec2(28f, 16f), complete: true);
            Assert.AreEqual(SquadCommandResult.MissingRequirement,
                SquadStructureUpgradeRules.CanUpgrade(sim, SquadFaction.Void, SquadStructureBranch.GeneralAltar));

            var altar = sim.PlaceBuilding(SquadCatalog.VoidForge, SquadFaction.Void, new Vec2(16f, 28f), complete: true);
            Assert.IsNotNull(altar);
            Assert.AreEqual(SquadStructureBranch.GeneralAltar, altar.Building.StructureBranch);
            float baseMaxHp = altar.MaxHp;

            Assert.AreEqual(SquadCommandResult.Ok,
                SquadStructureUpgradeRules.TryUpgrade(sim, SquadFaction.Void, SquadStructureBranch.GeneralAltar));
            Assert.AreEqual(2, p.GetStructureLevel(SquadStructureBranch.GeneralAltar));
            Assert.AreEqual(2, altar.StructureLevel);
            Assert.Greater(altar.MaxHp, baseMaxHp);
        }

        [Test]
        public void PlanetBiomeArid_DoesNotMapToSporeStorm()
        {
            var hazard = SquadPlanetTheaterCatalog.GetDefaultHazardForBiome(PlanetBiome.Arid);
            Assert.AreNotEqual(SquadBiomeHazardKind.SporeStorm, hazard,
                "PlanetBiome.Arid nao pode mapear para SporeStorm.");

            var duna = SquadPlanetTheaterCatalog.GetForPlanetId("planet_duna");
            Assert.IsNotNull(duna);
            Assert.AreNotEqual(SquadBiomeHazardKind.SporeStorm, duna.HazardKind,
                "planet_duna (Arid) nao pode usar SporeStorm.");
        }

        [Test]
        public void SquadAiDirector_TicksOnConquestTheater_ProducesValidStateWithoutNaNOrExceptions()
        {
            SquadConquestCatalog.EnsureInitialized();
            SquadAiDirector easyRef = null;
            SquadAiDirector hardRef = null;

            foreach (var diff in new[] { SquadAiDifficulty.Easy, SquadAiDifficulty.Normal, SquadAiDifficulty.Hard })
            {
                var sim = BuildTheaterSim("planet_terra_verde", out _);
                var ai = new SquadAiDirector(sim, SquadFaction.Void, diff);
                if (diff == SquadAiDifficulty.Easy) easyRef = ai;
                if (diff == SquadAiDifficulty.Hard) hardRef = ai;

                float step = SquadBattleSim.FixedStep;
                int ticks = (int)Math.Ceiling(20f / step);
                for (int i = 0; i < ticks; i++)
                {
                    sim.Tick(step);
                    ai.Tick(step);
                }

                var voidState = sim.Player(SquadFaction.Void);
                Assert.GreaterOrEqual(voidState.Minerals, 0, $"Minerais negativos ({diff}).");
                Assert.GreaterOrEqual(voidState.Metals, 0, $"Metais negativos ({diff}).");
                Assert.GreaterOrEqual(voidState.Organic, 0, $"Organicos negativos ({diff}).");

                foreach (var e in sim.Entities)
                {
                    if (!e.Alive) continue;
                    Assert.IsFalse(float.IsNaN(e.Pos.X) || float.IsInfinity(e.Pos.X), $"Pos.X invalida ({diff}).");
                    Assert.IsFalse(float.IsNaN(e.Pos.Z) || float.IsInfinity(e.Pos.Z), $"Pos.Z invalida ({diff}).");
                    Assert.IsFalse(float.IsNaN(e.Hp) || float.IsInfinity(e.Hp), $"Hp invalido ({diff}).");
                    Assert.IsFalse(float.IsNaN(e.MaxHp) || float.IsInfinity(e.MaxHp), $"MaxHp invalido ({diff}).");
                }

                var exported = ai.ExportAiState();
                var restored = new SquadAiDirector(sim, SquadFaction.Void, diff);
                restored.ImportAiState(exported);
                var reExported = restored.ExportAiState();
                Assert.AreEqual(exported.WavesLaunched, reExported.WavesLaunched);
                Assert.AreEqual(exported.TargetWorkers, reExported.TargetWorkers);
                Assert.AreEqual(exported.ThinkInterval, reExported.ThinkInterval, 1e-4f);
                Assert.AreEqual(exported.FirstWaveSeconds, reExported.FirstWaveSeconds, 1e-4f);
                Assert.AreEqual(exported.AttackThreshold, reExported.AttackThreshold);
                Assert.AreEqual(exported.Timer, reExported.Timer, 1e-4f);
            }

            Assert.IsNotNull(easyRef);
            Assert.IsNotNull(hardRef);
            Assert.Less(hardRef.ThinkInterval, easyRef.ThinkInterval);
            Assert.Greater(hardRef.TargetWorkers, easyRef.TargetWorkers);
            Assert.Less(hardRef.FirstWaveSeconds, easyRef.FirstWaveSeconds);

            // Tutorial hold deve manter WavesLaunched == 0 para a faccao Void mesmo no Hard.
            var tutSim = BuildTheaterSim("planet_terra_verde", out _);
            tutSim.TerraNovaTutorial = new TerraNovaRtsTutorialState();
            var tutAi = new SquadAiDirector(tutSim, SquadFaction.Void, SquadAiDifficulty.Hard);
            tutAi.FirstWaveSeconds = 0.5f;
            float tutStep = SquadBattleSim.FixedStep;
            int tutTicks = (int)Math.Ceiling(10f / tutStep);
            for (int i = 0; i < tutTicks; i++)
            {
                tutSim.Tick(tutStep);
                tutAi.Tick(tutStep);
            }
            Assert.AreEqual(0, tutAi.WavesLaunched, "Durante TerraNovaTutorial, IA Void nao deve lancar ondas.");
        }

        // ------------------------------------------------------------------
        // 5. Paridade com o Servidor (25 conquistaveis + 1 santuario + origem = 27)
        // ------------------------------------------------------------------

        [Test]
        public void ServerParity_All26ConquerablePlanetsExistInPlanetConquestMjs_AndRoutesMounted()
        {
            Assert.IsFalse(SquadPlanetTheaterCatalog.IsConquerablePlanetId(SquadPlanetTheaterCatalog.OriginPlanetKharDun),
                "planet_khardun (origem) nao deve ser conquistavel.");
            Assert.IsFalse(SquadPlanetTheaterCatalog.IsConquerablePlanetId(SecretPlanetBiomeRegistry.SecretPlanetId),
                "planet_secret_aether (santuario) nao deve ser conquistavel.");

            var conquerableIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in SquadPlanetTheaterCatalog.GetAllMappedCampaignTheaters())
            {
                Assert.IsTrue(SquadPlanetTheaterCatalog.IsConquerablePlanetId(s.PlanetId),
                    $"Planeta de campanha deve ser conquistavel: {s.PlanetId}");
                conquerableIds.Add(s.PlanetId);
            }
            foreach (var s in SquadPlanetTheaterCatalog.GetAllCosmosExtraTheaters())
            {
                Assert.IsTrue(SquadPlanetTheaterCatalog.IsConquerablePlanetId(s.PlanetId),
                    $"Planeta cosmos extra deve ser conquistavel: {s.PlanetId}");
                conquerableIds.Add(s.PlanetId);
            }
            Assert.AreEqual(25, conquerableIds.Count,
                $"Esperado 25 planetas conquistaveis (10 campanha + 15 cosmos extra, incl. 5 secretos RTS), obtido {conquerableIds.Count}.");

            var allServerIds = new HashSet<string>(conquerableIds, StringComparer.OrdinalIgnoreCase)
            {
                SecretPlanetBiomeRegistry.SecretPlanetId,
                SquadPlanetTheaterCatalog.OriginPlanetKharDun
            };
            Assert.AreEqual(27, allServerIds.Count,
                $"Esperado 27 planetas no servidor (25 conquistaveis + planet_secret_aether + planet_khardun), obtido {allServerIds.Count}.");

            string serverConquest = ReadRepoFile("Server/planet_conquest.mjs");
            var missing = allServerIds.Where(id => !serverConquest.Contains($"'{id}'") && !serverConquest.Contains($"\"{id}\"")).ToList();
            Assert.IsEmpty(missing,
                "Planetas ausentes em Server/planet_conquest.mjs: " + string.Join(", ", missing));

            Assert.IsTrue(serverConquest.Contains("'/api/conquest/trigger-siege'"),
                "Server/planet_conquest.mjs deve tratar /api/conquest/trigger-siege.");
            Assert.IsTrue(serverConquest.Contains("'/api/conquest/start-battle'"),
                "Server/planet_conquest.mjs deve tratar /api/conquest/start-battle.");

            string serverMain = ReadRepoFile("Server/server.mjs");
            Assert.IsTrue(serverMain.Contains("createPlanetConquestHttpHandler")
                && (serverMain.Contains("pathname.startsWith('/api/conquest')") || serverMain.Contains("pathname.startsWith('/api/conquest/')")),
                "Server/server.mjs deve montar planetConquestHandler em /api/conquest.");
        }

        // ------------------------------------------------------------------
        // 6. Guardas de wiring genuinamente Presentation (Unity scene/MonoBehaviour)
        // ------------------------------------------------------------------

        [Test]
        public void PresentationSourceWiring_MatchesAllP0P1Fixes()
        {
            string entityView = StripCSharpComments(ReadRepoFile("Game/Assets/Scripts/Presentation/SquadBattle/SquadEntityView.cs"));
            Assert.IsTrue(Regex.IsMatch(entityView, @"\.IsMatchPaused\b"),
                "SquadEntityView.cs deve consultar .IsMatchPaused para congelar animacoes em pausa/modal.");

            string controller = StripCSharpComments(ReadRepoFile("Game/Assets/Scripts/Presentation/SquadBattle/SquadBattleController.cs"));
            Assert.IsTrue(controller.Contains("SquadRtsAudioRouter.EnsureOn("),
                "SquadBattleController.cs deve inicializar SquadRtsAudioRouter via EnsureOn.");

            string upgradeModal = StripCSharpComments(ReadRepoFile("Game/Assets/Scripts/Presentation/UI/PlanetaryConquest/PlanetaryConquestBaseUpgradeModalView.cs"));
            Assert.IsTrue(upgradeModal.Contains("SquadBattleLauncher.LaunchArchonBase("),
                "PlanetaryConquestBaseUpgradeModalView.cs deve usar SquadBattleLauncher.LaunchArchonBase.");
            Assert.IsFalse(Regex.IsMatch(upgradeModal, @"SceneManager\.LoadScene\s*\(\s*""Scene_ArchonBase""\s*\)"),
                "PlanetaryConquestBaseUpgradeModalView.cs nao pode chamar SceneManager.LoadScene(\"Scene_ArchonBase\") diretamente.");

            string spaceCtrl = StripCSharpComments(ReadRepoFile("Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.cs"));
            Assert.IsTrue(Regex.IsMatch(spaceCtrl, @"\bIsPlanetUnderSiege\s*\("),
                "SpaceFlightWorld3DController.cs deve consultar IsPlanetUnderSiege para anel visual de cerco.");
            Assert.IsTrue(Regex.IsMatch(spaceCtrl, @"\bResolveConquestRingColor\s*\([^;]*\bisUnderSiege\b"),
                "SpaceFlightWorld3DController.cs deve passar isUnderSiege para ResolveConquestRingColor.");

            string launcher = StripCSharpComments(ReadRepoFile("Game/Assets/Scripts/Presentation/SquadBattle/SquadBattleLauncher.cs"));
            string exitBody = ExtractMethodBody(launcher,
                "public static void Exit(bool applyRewards, int metals, int minerals, int organic, bool victory, SquadMatchReport report");

            var onDoneMatch = Regex.Match(exitBody, @"\bonDone\??\.Invoke\s*\(\s*victory\s*\)");
            int persistIdx = exitBody.IndexOf("PersistSessionSafe(", StringComparison.Ordinal);
            Assert.IsTrue(onDoneMatch.Success, "Exit deve invocar onDone.Invoke(victory) / onDone?.Invoke(victory).");
            Assert.GreaterOrEqual(persistIdx, 0, "Exit deve invocar PersistSessionSafe.");
            Assert.Less(onDoneMatch.Index, persistIdx,
                "SquadBattleLauncher.Exit deve chamar onDone antes de PersistSessionSafe para persistir flags gravadas no callback.");
        }
    }
}
