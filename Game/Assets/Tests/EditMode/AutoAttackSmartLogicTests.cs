using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes pure-Core e guardas estáticas (sem UnityEngine) da reforma de Ataque Automático inteligente:
    /// alcance tático 6.5m/10m, desnível vertical 3m, prioridade de Golden Goblin vs engajado em combate,
    /// pontuação sem clamp, Decide 8 argumentos, fallback em bloqueio por parede e contratos dos controladores.
    /// </summary>
    public sealed class AutoAttackSmartLogicTests
    {
        private const string RulesRelPath = "Game/Assets/Scripts/Core/Combat/AutoAttackToggleRules.cs";

        private const string KharDunToggleRelPath = "Game/Assets/Scripts/Presentation/KharDunWorldCombatController.AutoAttackToggle.cs";
        private const string KharDunAutoCombatRelPath = "Game/Assets/Scripts/Presentation/KharDunWorldCombatController.AutoCombat.cs";
        private const string KharDunEngagedRelPath = "Game/Assets/Scripts/Presentation/KharDunWorldCombatController.EngagedCombat.cs";

        private const string VaelMoraBossCombatRelPath = "Game/Assets/Scripts/Presentation/VaelMora/VaelMoraSceneRuntimeController.BossCombat.cs";
        private const string VaelMoraAutoToggleRelPath = "Game/Assets/Scripts/Presentation/VaelMora/VaelMoraSceneRuntimeController.AutoAttackToggle.cs";

        private const string DreamNightmareRelPath = "Game/Assets/Scripts/Presentation/Dream/DreamNightmare.cs";
        private const string DreamControllerRelPath = "Game/Assets/Scripts/Presentation/Dream/DreamWorldSceneRuntimeController.cs";

        private const string UnifiedWorldCombatRelPath = "Game/Assets/Scripts/Presentation/Combat/UnifiedWorldCombatService.cs";
        private const string VaelMoraCombatRelPath = "Game/Assets/Scripts/Presentation/VaelMora/VaelMoraSceneRuntimeController.Combat.cs";
        private const string KharDunCombatRelPath = "Game/Assets/Scripts/Presentation/KharDunWorldCombatController.cs";

        private static readonly string[] PlanetaryCombatRelPaths =
        {
            "Game/Assets/Scripts/Presentation/FerrumIX/FerrumIXRuntimeController.Combat.cs",
            "Game/Assets/Scripts/Presentation/NoZero/NoZeroRuntimeController.Combat.cs",
            "Game/Assets/Scripts/Presentation/MiragemDeVidro/MiragemRuntimeController.Combat.cs",
            "Game/Assets/Scripts/Presentation/SelvaVyr/SelvaVyrRuntimeController.Combat.cs",
            "Game/Assets/Scripts/Presentation/FendaDestrocos/FendaDestrocosRuntimeController.Combat.cs",
            "Game/Assets/Scripts/Presentation/EclipsePerpetuo/EclipsePerpetuoRuntimeController.Combat.cs",
            "Game/Assets/Scripts/Presentation/MarDeNevoa/MarDeNevoaRuntimeController.Combat.cs",
            "Game/Assets/Scripts/Presentation/CoracaoAnu/CoracaoAnuRuntimeController.Combat.cs"
        };

        private static readonly string[] PlanetaryMonstersRelPaths =
        {
            "Game/Assets/Scripts/Presentation/FerrumIX/FerrumIXRuntimeController.PlanetaryMonsters.cs",
            "Game/Assets/Scripts/Presentation/NoZero/NoZeroRuntimeController.PlanetaryMonsters.cs",
            "Game/Assets/Scripts/Presentation/MiragemDeVidro/MiragemRuntimeController.PlanetaryMonsters.cs",
            "Game/Assets/Scripts/Presentation/SelvaVyr/SelvaVyrRuntimeController.PlanetaryMonsters.cs",
            "Game/Assets/Scripts/Presentation/FendaDestrocos/FendaDestrocosRuntimeController.PlanetaryMonsters.cs",
            "Game/Assets/Scripts/Presentation/EclipsePerpetuo/EclipsePerpetuoRuntimeController.PlanetaryMonsters.cs",
            "Game/Assets/Scripts/Presentation/MarDeNevoa/MarDeNevoaRuntimeController.PlanetaryMonsters.cs"
        };

        private static readonly Regex ReHugeBossOverride =
            new Regex(@"Mathf\.Max\s*\(\s*maxSurfaceDist\s*,\s*(28|36|42)(?:\.0+)?f?\s*\)");

        private static readonly Regex ReKeepDistance48 =
            new Regex(@"\bSelectedPlanetaryMaxKeepDistanceMeters\s*=\s*48(?:\.0+)?f?\b");

        private static readonly Regex ReDreamChainSearch12 =
            new Regex(@"Mathf\.Max\s*\(\s*12(?:\.0+)?f?\s*,");

        private static readonly Regex ReDreamDirectPositionAdd =
            new Regex(@"_hero\.position\s*\+=\s*stepDir\s*\*\s*stepDist");

        private static string FindRepoRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };

            foreach (string seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed)) continue;
                var dir = new DirectoryInfo(seed);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, RulesRelPath)))
                        return dir.FullName;
                    dir = dir.Parent;
                }
            }

            Assert.Fail("Nao foi possivel localizar a raiz do repositorio contendo " + RulesRelPath);
            return null;
        }

        private static string ReadRepoFile(string relPath)
        {
            string full = Path.Combine(FindRepoRoot(), relPath);
            Assert.IsTrue(File.Exists(full), "Arquivo ausente: " + relPath);
            return File.ReadAllText(full);
        }

        private static string StripComments(string src)
        {
            var sb = new StringBuilder(src.Length);
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inVerbatimString = false;
            bool inChar = false;

            for (int i = 0; i < src.Length; i++)
            {
                char c = src[i];
                char next = i + 1 < src.Length ? src[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n')
                    {
                        inLineComment = false;
                        sb.Append('\n');
                    }
                    continue;
                }
                if (inBlockComment)
                {
                    if (c == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }
                    else if (c == '\n')
                    {
                        sb.Append('\n');
                    }
                    continue;
                }
                if (inVerbatimString)
                {
                    sb.Append(c);
                    if (c == '"' && next == '"')
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (c == '"')
                    {
                        inVerbatimString = false;
                    }
                    continue;
                }
                if (inString)
                {
                    sb.Append(c);
                    if (c == '\\' && next != '\0')
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (c == '"')
                    {
                        inString = false;
                    }
                    continue;
                }
                if (inChar)
                {
                    sb.Append(c);
                    if (c == '\\' && next != '\0')
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (c == '\'')
                    {
                        inChar = false;
                    }
                    continue;
                }

                if (c == '/' && next == '/')
                {
                    inLineComment = true;
                    i++;
                    continue;
                }
                if (c == '/' && next == '*')
                {
                    inBlockComment = true;
                    i++;
                    continue;
                }
                if (c == '@' && next == '"')
                {
                    inVerbatimString = true;
                    sb.Append(c);
                    sb.Append(next);
                    i++;
                    continue;
                }
                if (c == '"')
                {
                    inString = true;
                    sb.Append(c);
                    continue;
                }
                if (c == '\'')
                {
                    inChar = true;
                    sb.Append(c);
                    continue;
                }

                sb.Append(c);
            }

            return sb.ToString();
        }

        private static string ExtractMethodBody(string code, string signaturePattern)
        {
            var m = Regex.Match(code, signaturePattern);
            Assert.IsTrue(m.Success, "Assinatura de metodo nao encontrada: " + signaturePattern);

            int braceStart = code.IndexOf('{', m.Index);
            Assert.Greater(braceStart, -1, "Chave de abertura nao encontrada para: " + signaturePattern);

            int depth = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;
            for (int i = braceStart; i < code.Length; i++)
            {
                char c = code[i];
                char next = i + 1 < code.Length ? code[i + 1] : '\0';

                if (inVerbatim)
                {
                    if (c == '"' && next == '"') { i++; continue; }
                    if (c == '"') inVerbatim = false;
                    continue;
                }
                if (inString)
                {
                    if (c == '\\' && next != '\0') { i++; continue; }
                    if (c == '"') inString = false;
                    continue;
                }
                if (inChar)
                {
                    if (c == '\\' && next != '\0') { i++; continue; }
                    if (c == '\'') inChar = false;
                    continue;
                }
                if (c == '@' && next == '"') { inVerbatim = true; i++; continue; }
                if (c == '"') { inString = true; continue; }
                if (c == '\'') { inChar = true; continue; }

                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return code.Substring(braceStart, i - braceStart + 1);
                }
            }

            Assert.Fail("Chave de fechamento nao encontrada para: " + signaturePattern);
            return string.Empty;
        }

        private static bool HasCallWithArgumentCount(string code, string callPattern, int expectedArgCount)
        {
            foreach (Match m in Regex.Matches(code, callPattern))
            {
                int parenOpen = m.Index + m.Length - 1;
                if (parenOpen < 0 || code[parenOpen] != '(') continue;

                int depth = 0;
                int args = 0;
                bool hasToken = false;
                bool inString = false;
                bool inVerbatim = false;
                bool inChar = false;

                for (int i = parenOpen; i < code.Length; i++)
                {
                    char c = code[i];
                    char next = i + 1 < code.Length ? code[i + 1] : '\0';

                    if (inVerbatim)
                    {
                        if (c == '"' && next == '"') { i++; continue; }
                        if (c == '"') inVerbatim = false;
                        continue;
                    }
                    if (inString)
                    {
                        if (c == '\\' && next != '\0') { i++; continue; }
                        if (c == '"') inString = false;
                        continue;
                    }
                    if (inChar)
                    {
                        if (c == '\\' && next != '\0') { i++; continue; }
                        if (c == '\'') inChar = false;
                        continue;
                    }
                    if (c == '@' && next == '"') { inVerbatim = true; i++; continue; }
                    if (c == '"') { inString = true; continue; }
                    if (c == '\'') { inChar = true; continue; }

                    if (c == '(')
                    {
                        depth++;
                        if (depth > 1) hasToken = true;
                    }
                    else if (c == ')')
                    {
                        depth--;
                        if (depth == 0)
                        {
                            int total = hasToken ? args + 1 : 0;
                            if (total == expectedArgCount) return true;
                            break;
                        }
                    }
                    else if (depth == 1 && c == ',')
                    {
                        args++;
                        hasToken = false;
                    }
                    else if (depth == 1 && !char.IsWhiteSpace(c))
                    {
                        hasToken = true;
                    }
                }
            }

            return false;
        }

        // --- 1. Testes comportamentais pure-Core ---

        [Test]
        public void TightRangeAndVerticalDelta()
        {
            Assert.AreEqual(6.5f, AutoAttackToggleRules.AggroRadiusMeters, 1e-4f);
            Assert.AreEqual(10.0f, AutoAttackToggleRules.LeashMeters, 1e-4f);
            Assert.AreEqual(3.0f, AutoAttackToggleRules.MaxVerticalDeltaMeters, 1e-4f);

            Assert.IsTrue(AutoAttackToggleRules.HasVerticalDeltaOk(1.0f, 4.0f));
            Assert.IsTrue(AutoAttackToggleRules.HasVerticalDeltaOk(4.0f, 1.0f));
            Assert.IsTrue(AutoAttackToggleRules.HasVerticalDeltaOk(10.0f, 7.5f));
            Assert.IsFalse(AutoAttackToggleRules.HasVerticalDeltaOk(0.0f, 3.01f));
            Assert.IsFalse(AutoAttackToggleRules.HasVerticalDeltaOk(0.0f, -3.01f));
        }

        [Test]
        public void GoldenGoblinPriority_AcquiresBeforeIdleMob_WhileMeleeEngagedStillWins()
        {
            // Distancia exata do print: Golden Goblin a 3.7m de superficie (x=4.2, r=0.5) => score 3.7 - 3.0 = 0.7
            // Mob parado a 1.5m de superficie (x=2.0, r=0.5) => score 1.5
            var vsIdle = new List<AutoAttackCandidate>
            {
                new AutoAttackCandidate(1, 2.0f, 0f, 0.5f, targetable: true, reachable: true, engaged: false, passiveNeutral: false, isPriorityTarget: false),
                new AutoAttackCandidate(2, 4.2f, 0f, 0.5f, targetable: true, reachable: true, engaged: false, passiveNeutral: false, isPriorityTarget: true)
            };
            Assert.AreEqual(2, AutoAttackToggleRules.PickNearest(0f, 0f, vsIdle, AutoAttackToggleRules.AggroRadiusMeters));

            // Atacante corpo a corpo engajado a 1.0m de superficie (x=1.5, r=0.5) => score 1.0 - 2.5 = -1.5 < 0.7
            var vsMeleeEngaged = new List<AutoAttackCandidate>
            {
                new AutoAttackCandidate(2, 4.2f, 0f, 0.5f, targetable: true, reachable: true, engaged: false, passiveNeutral: false, isPriorityTarget: true),
                new AutoAttackCandidate(3, 1.5f, 0f, 0.5f, targetable: true, reachable: true, engaged: true, passiveNeutral: false, isPriorityTarget: false)
            };
            Assert.AreEqual(3, AutoAttackToggleRules.PickNearest(0f, 0f, vsMeleeEngaged, AutoAttackToggleRules.AggroRadiusMeters));
        }

        [Test]
        public void UnclampedScoring_OrdersTwoEngagedEnemiesByExactDistance()
        {
            // Sem clamp a 0f: 2.0 - 2.5 = -0.5 (listado primeiro) vs 1.0 - 2.5 = -1.5 (deve vencer!)
            var list = new List<AutoAttackCandidate>
            {
                new AutoAttackCandidate(10, 2.5f, 0f, 0.5f, targetable: true, reachable: true, engaged: true, passiveNeutral: false),
                new AutoAttackCandidate(11, 1.5f, 0f, 0.5f, targetable: true, reachable: true, engaged: true, passiveNeutral: false)
            };
            Assert.AreEqual(11, AutoAttackToggleRules.PickNearest(0f, 0f, list, AutoAttackToggleRules.AggroRadiusMeters));
        }

        [Test]
        public void Decide8Arg_DropsUnreachableCurrentTarget_AndAcquiresSecondClosest()
        {
            var list = new List<AutoAttackCandidate>
            {
                new AutoAttackCandidate(100, 1.7f, 0f, 0.5f, targetable: true, reachable: false, engaged: false, passiveNeutral: false),
                new AutoAttackCandidate(101, 4.7f, 0f, 0.5f, targetable: true, reachable: true, engaged: false, passiveNeutral: false),
                new AutoAttackCandidate(102, 6.3f, 0f, 0.5f, targetable: true, reachable: true, engaged: false, passiveNeutral: false)
            };

            AutoAttackDecision decision = AutoAttackToggleRules.Decide(
                canAct: true,
                currentAliveAndTargetable: true,
                currentReachable: false,
                currentSurfaceDistance: 2.5f,
                heroX: 0f,
                heroZ: 0f,
                candidates: list,
                out int pick);

            Assert.AreEqual(AutoAttackDecision.Acquire, decision);
            Assert.AreEqual(101, pick);
        }

        [Test]
        public void WallBlockedCandidate1_FallsThroughToCandidate2()
        {
            // Candidato #1 a 1.2m (bloqueado por parede) cai para candidato #2 a 5.5m
            var list = new List<AutoAttackCandidate>
            {
                new AutoAttackCandidate(201, 1.7f, 0f, 0.5f, targetable: true, reachable: false, engaged: false, passiveNeutral: false),
                new AutoAttackCandidate(202, 6.0f, 0f, 0.5f, targetable: true, reachable: true, engaged: false, passiveNeutral: false)
            };
            Assert.AreEqual(202, AutoAttackToggleRules.PickNearest(0f, 0f, list, AutoAttackToggleRules.AggroRadiusMeters));
        }

        // --- 2. Guardas estáticas de código-fonte ---

        [Test]
        public void KharDunPartials_AllowIdleWaitingGoldenGoblin_AndUse8ArgDecide_AndNoReturnTarget()
        {
            string toggleCode = StripComments(ReadRepoFile(KharDunToggleRelPath));
            string autoCode = StripComments(ReadRepoFile(KharDunAutoCombatRelPath));
            string engagedCode = StripComments(ReadRepoFile(KharDunEngagedRelPath));

            string[] paths = { KharDunToggleRelPath, KharDunAutoCombatRelPath, KharDunEngagedRelPath };
            string[] contents = { toggleCode, autoCode, engagedCode };

            for (int i = 0; i < contents.Length; i++)
            {
                StringAssert.DoesNotContain("Phase != JackpotGoblinPhase.Fleeing", contents[i],
                    paths[i] + " nao deve excluir Golden Goblin fora de Fleeing.");
                StringAssert.DoesNotContain("Phase != PlanetDiscover.Core.Monsters.JackpotGoblinPhase.Fleeing", contents[i],
                    paths[i] + " nao deve excluir Golden Goblin fora de Fleeing.");
                StringAssert.Contains("IsJackpotAutoAttackEligible", contents[i],
                    paths[i] + " precisa usar IsJackpotAutoAttackEligible.");
                StringAssert.Contains("EnemyState.Return", contents[i],
                    paths[i] + " precisa ignorar inimigos em EnemyState.Return.");
            }

            StringAssert.Contains("HasVerticalDeltaOk", autoCode,
                KharDunAutoCombatRelPath + " precisa checar AutoAttackToggleRules.HasVerticalDeltaOk.");
            StringAssert.Contains("HasVerticalDeltaOk", engagedCode,
                KharDunEngagedRelPath + " precisa checar AutoAttackToggleRules.HasVerticalDeltaOk.");
            Assert.IsTrue(
                HasCallWithArgumentCount(toggleCode, @"\bAutoAttackToggleRules\.Decide\s*\(", 8),
                KharDunToggleRelPath + " precisa chamar a sobrecarga de 8 argumentos de AutoAttackToggleRules.Decide.");
        }

        [Test]
        public void VaelMora_RemovesHugeBossOverrides_AndChecksLos()
        {
            string bossCode = StripComments(ReadRepoFile(VaelMoraBossCombatRelPath));
            string toggleCode = StripComments(ReadRepoFile(VaelMoraAutoToggleRelPath));

            Assert.IsFalse(ReHugeBossOverride.IsMatch(bossCode),
                VaelMoraBossCombatRelPath + " nao pode manter overrides Mathf.Max(maxSurfaceDist, 28f/36f/42f).");
            StringAssert.Contains("HasCombatLineOfSight", bossCode,
                VaelMoraBossCombatRelPath + " precisa checar HasCombatLineOfSight.");
            StringAssert.Contains("HasVerticalDeltaOk", bossCode,
                VaelMoraBossCombatRelPath + " precisa checar HasVerticalDeltaOk.");

            StringAssert.Contains("JackpotGoblinRuntimeActor", toggleCode,
                VaelMoraAutoToggleRelPath + " precisa suportar JackpotGoblinRuntimeActor.");
            StringAssert.Contains("HasCombatLineOfSight", toggleCode,
                VaelMoraAutoToggleRelPath + " precisa checar HasCombatLineOfSight.");
        }

        [Test]
        public void PlanetaryControllers_HaveTightKeepDistance_AndUseFindBestAutoAttackTarget()
        {
            foreach (string relPath in PlanetaryCombatRelPaths)
            {
                string code = StripComments(ReadRepoFile(relPath));
                StringAssert.Contains("FindBestAutoAttackLegacyEnemy", code,
                    relPath + " precisa definir/usar FindBestAutoAttackLegacyEnemy.");
                StringAssert.Contains("HasCombatLineOfSight", code,
                    relPath + " precisa checar HasCombatLineOfSight.");
                Assert.IsFalse(ReKeepDistance48.IsMatch(code),
                    relPath + " nao pode manter SelectedPlanetaryMaxKeepDistanceMeters = 48f.");
            }

            foreach (string relPath in PlanetaryMonstersRelPaths)
            {
                string code = StripComments(ReadRepoFile(relPath));
                Assert.IsFalse(ReKeepDistance48.IsMatch(code),
                    relPath + " nao pode manter SelectedPlanetaryMaxKeepDistanceMeters = 48f.");
                StringAssert.Contains("HasCombatLineOfSight", code,
                    relPath + " precisa checar HasCombatLineOfSight.");
            }
        }

        [Test]
        public void DreamWorld_UsesLosAndTightSearch_AndNoWallClippingDirectPositionAdd()
        {
            string nightmareCode = StripComments(ReadRepoFile(DreamNightmareRelPath));
            string controllerCode = StripComments(ReadRepoFile(DreamControllerRelPath));

            Assert.IsTrue(
                Regex.IsMatch(nightmareCode, @"\bFindBestAutoAttackEcho\s*\("),
                DreamNightmareRelPath + " precisa definir FindBestAutoAttackEcho.");

            StringAssert.Contains("FindBestAutoAttackEcho", controllerCode,
                DreamControllerRelPath + " precisa usar FindBestAutoAttackEcho.");
            StringAssert.Contains("HasCombatLineOfSight", controllerCode,
                DreamControllerRelPath + " precisa checar HasCombatLineOfSight.");

            string autoMoveBody = ExtractMethodBody(controllerCode, @"\bVector3\s+ResolveDreamNightmareAutoMove\s*\([^)]*\)");
            Assert.IsFalse(ReDreamChainSearch12.IsMatch(autoMoveBody),
                DreamControllerRelPath + ".ResolveDreamNightmareAutoMove nao pode usar Mathf.Max(12.0f, ...).");

            Assert.IsFalse(ReDreamDirectPositionAdd.IsMatch(controllerCode),
                DreamControllerRelPath + " nao deve aplicar _hero.position += stepDir * stepDist direto atravessando paredes.");
        }

        [Test]
        public void Wave2bCoreFiles_AllowIdleWaitingGoblin_TightenVaelChain_AndGuardKdCycleRetaliate()
        {
            string unifiedCode = StripComments(ReadRepoFile(UnifiedWorldCombatRelPath));
            StringAssert.DoesNotContain("Phase != PlanetDiscover.Core.Monsters.JackpotGoblinPhase.Fleeing", unifiedCode,
                UnifiedWorldCombatRelPath + " nao deve excluir Golden Goblin fora de Fleeing.");
            StringAssert.DoesNotContain("Phase != JackpotGoblinPhase.Fleeing", unifiedCode,
                UnifiedWorldCombatRelPath + " nao deve excluir Golden Goblin fora de Fleeing.");
            StringAssert.Contains("IsJackpotPhaseAutoEligible", unifiedCode,
                UnifiedWorldCombatRelPath + " precisa usar IsJackpotPhaseAutoEligible.");
            StringAssert.Contains("IsTargetOnPlanetAutoUnreachableCooldown", unifiedCode,
                UnifiedWorldCombatRelPath + " precisa usar IsTargetOnPlanetAutoUnreachableCooldown.");
            StringAssert.Contains("ClearPlanetAutoMoveIfOwned", unifiedCode,
                UnifiedWorldCombatRelPath + " precisa usar ClearPlanetAutoMoveIfOwned.");

            string vaelCombatCode = StripComments(ReadRepoFile(VaelMoraCombatRelPath));
            Assert.IsFalse(
                Regex.IsMatch(vaelCombatCode, @"\bAutoHuntChainRadiusMeters\s*=\s*12(?:\.0+)?f?\b"),
                VaelMoraCombatRelPath + " nao pode manter AutoHuntChainRadiusMeters = 12.0f.");
            Assert.IsTrue(
                Regex.IsMatch(vaelCombatCode, @"\bAutoHuntChainRadiusMeters\s*=\s*AutoAttackToggleRules\.AggroRadiusMeters\b"),
                VaelMoraCombatRelPath + " precisa usar AutoHuntChainRadiusMeters = AutoAttackToggleRules.AggroRadiusMeters.");
            StringAssert.Contains("_vmUnreachableMobs", vaelCombatCode,
                VaelMoraCombatRelPath + " precisa rastrear _vmUnreachableMobs.");
            StringAssert.Contains("MarkVmMobUnreachable", vaelCombatCode,
                VaelMoraCombatRelPath + " precisa chamar MarkVmMobUnreachable.");

            string kdCode = StripComments(ReadRepoFile(KharDunCombatRelPath));
            string addCandidateBody = ExtractMethodBody(kdCode, @"\bvoid\s+AddTargetCandidate\s*\([^)]*\)");
            StringAssert.Contains("HasVerticalDeltaOk", addCandidateBody,
                KharDunCombatRelPath + ".AddTargetCandidate precisa checar HasVerticalDeltaOk.");
            StringAssert.Contains("HasClearAttackLineOfSightForTarget", addCandidateBody,
                KharDunCombatRelPath + ".AddTargetCandidate precisa checar HasClearAttackLineOfSightForTarget.");
            StringAssert.Contains("EnemyState.Return", addCandidateBody,
                KharDunCombatRelPath + ".AddTargetCandidate precisa ignorar EnemyState.Return.");

            Assert.IsTrue(
                Regex.IsMatch(kdCode, @"\bFindAutoTarget\s*\(\s*hp\s*,\s*AutoAttackToggleRules\.AggroRadiusMeters\s*,\s*engagedOnly\s*:\s*true\s*\)"),
                KharDunCombatRelPath + " (revide) precisa usar FindAutoTarget com AggroRadiusMeters e engagedOnly: true.");
            Assert.IsFalse(
                Regex.IsMatch(kdCode, @"\bFindAutoTarget\s*\(\s*hp\s*,\s*AutoAttackToggleRules\.AggroRadiusMeters\s*,\s*engagedOnly\s*:\s*false\s*\)"),
                KharDunCombatRelPath + " (revide) nao deve usar engagedOnly: false.");
        }
    }
}
