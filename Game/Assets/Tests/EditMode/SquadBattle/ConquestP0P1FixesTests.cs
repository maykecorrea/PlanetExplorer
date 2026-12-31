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
        //    (pure-Core via PlanetConquestManager + guarda de codigo em GameSession.cs
        //     para manter o arquivo executavel pelo tools/e2e_suite/engines/csharp_engine.py sem Backend)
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

            string sessionSrc = ReadRepoFile("Game/Assets/Scripts/Backend/GameSession.cs");
            int startIdx = sessionSrc.IndexOf("public ActionResult CompletePlanetaryConquestBattle(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(startIdx, 0, "CompletePlanetaryConquestBattle nao encontrado em GameSession.cs.");
            int endIdx = sessionSrc.IndexOf("public void NotifyConquestDailyProgress(", startIdx, StringComparison.Ordinal);
            string methodBody = endIdx > startIdx ? sessionSrc.Substring(startIdx, endIdx - startIdx) : sessionSrc.Substring(startIdx);

            int preCheckIdx = methodBody.IndexOf("bool wasAlreadyConquered = preRecord != null && preRecord.IsConquered;", StringComparison.Ordinal);
            int markWonIdx = methodBody.IndexOf("PlanetConquest.MarkGroundConquestBattleWon(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(preCheckIdx, 0, "CompletePlanetaryConquestBattle deve capturar wasAlreadyConquered.");
            Assert.GreaterOrEqual(markWonIdx, 0);
            Assert.Less(preCheckIdx, markWonIdx,
                "wasAlreadyConquered deve ser capturado ANTES de MarkGroundConquestBattleWon.");
            Assert.IsTrue(methodBody.Contains("LastConquestWasRepeatSkirmish = wasAlreadyConquered;"));
            Assert.IsTrue(methodBody.Contains("PlanetConquestManager.ComputeRepeatSkirmishRewards("));
        }

        [Test]
        public void CompletePlanetaryConquestBattle_AutoFoundBaseFalse_PreservesActiveSessionState()
        {
            string sessionSrc = ReadRepoFile("Game/Assets/Scripts/Backend/GameSession.cs");
            int startIdx = sessionSrc.IndexOf("public ActionResult CompletePlanetaryConquestBattle(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(startIdx, 0);
            int endIdx = sessionSrc.IndexOf("public void NotifyConquestDailyProgress(", startIdx, StringComparison.Ordinal);
            string methodBody = endIdx > startIdx ? sessionSrc.Substring(startIdx, endIdx - startIdx) : sessionSrc.Substring(startIdx);

            int ifIdx = methodBody.IndexOf("if (autoFoundBase)", StringComparison.Ordinal);
            Assert.GreaterOrEqual(ifIdx, 0, "CompletePlanetaryConquestBattle deve ramificar em if (autoFoundBase).");
            int openBraceIdx = methodBody.IndexOf('{', ifIdx);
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

            string beforeBranch = methodBody.Substring(0, ifIdx);
            string elseBranch = methodBody.Substring(elseIdx);

            // Nem antes do if(autoFoundBase), nem no else pode mutar localizacao/modo/capitulo da sessao.
            string[] forbiddenOutsideAutoFound =
            {
                "StartPlanetConquestFromMotherShip(",
                "CompleteMothershipLandingConquest(",
                "ActivePlanet =",
                "CurrentMode =",
                "IsInsideMotherShip =",
                "CurrentSaveLocationLabel =",
                "Chapter01.IsActive =",
                "HeroWorldX =",
                "HeroWorldZ ="
            };
            foreach (string token in forbiddenOutsideAutoFound)
            {
                Assert.IsFalse(beforeBranch.Contains(token),
                    $"CompletePlanetaryConquestBattle nao pode executar '{token}' antes de if (autoFoundBase).");
                Assert.IsFalse(elseBranch.Contains(token),
                    $"Ramo autoFoundBase=false nao pode executar '{token}'.");
            }
            Assert.IsTrue(elseBranch.Contains("OnPlanetConquestStageChanged?.Invoke("));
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

        [Test]
        public void DetectorBuilding_DetectsCloakedUnits()
        {
            SquadConquestCatalog.EnsureInitialized();
            var sim = new SquadBattleSim(48, 48);
            sim.FogEnabled = false;

            var cloaked = sim.SpawnUnit("arc_inf_stalker", SquadFaction.Void, new Vec2(32f, 32f));
            Assert.IsNotNull(cloaked);
            Assert.IsTrue(cloaked.IsCurrentlyCloaked, "arc_inf_stalker deve iniciar camuflado.");
            Assert.IsFalse(sim.IsDetectedBy(SquadFaction.Expedition, cloaked),
                "Sem detector proximo, unidade camuflada nao deve ser detectada.");

            var expTowerDef = SquadCatalog.Building(SquadCatalog.ExpTower);
            Assert.IsNotNull(expTowerDef, "exp_torre deve existir no SquadCatalog.");
            Assert.IsTrue(expTowerDef.IsDetector, "exp_torre deve declarar IsDetector == true no catalogo real.");
            Assert.GreaterOrEqual(expTowerDef.DetectionRadius, 11f,
                "exp_torre deve declarar DetectionRadius >= 11f no catalogo real.");

            var voidTowerDef = SquadCatalog.Building(SquadCatalog.VoidTower);
            Assert.IsNotNull(voidTowerDef, "void_espinho deve existir no SquadCatalog.");
            Assert.IsTrue(voidTowerDef.IsDetector, "void_espinho deve declarar IsDetector == true no catalogo real.");
            Assert.GreaterOrEqual(voidTowerDef.DetectionRadius, 11f,
                "void_espinho deve declarar DetectionRadius >= 11f no catalogo real.");

            // Verifica a torre detectora real sem mutar tower.Unit:
            // enquanto em construcao NAO detecta; ao concluir passa a detectar dentro de DetectionRadius.
            var tower = sim.PlaceBuilding(SquadCatalog.ExpTower, SquadFaction.Expedition, new Vec2(36f, 32f), complete: false);
            Assert.IsNotNull(tower);
            Assert.IsNull(tower.Unit, "Construcao detectora real nao deve depender de tower.Unit sintetico.");
            Assert.IsNotNull(tower.Building);
            Assert.IsTrue(tower.Building.IsDetector, "exp_torre instanciada deve ter IsDetector == true.");
            Assert.GreaterOrEqual(tower.Building.DetectionRadius, 11f,
                "exp_torre instanciada deve ter DetectionRadius >= 11f.");
            Assert.IsTrue(tower.UnderConstruction);
            Assert.IsFalse(sim.IsDetectedBy(SquadFaction.Expedition, cloaked),
                "Construcao detectora inacabada (UnderConstruction) nao deve detectar unidade camuflada.");

            tower.UnderConstruction = false;
            Assert.IsTrue(tower.IsCompleteBuilding);
            Assert.IsTrue(sim.IsDetectedBy(SquadFaction.Expedition, cloaked),
                "exp_torre concluida deve detectar unidade camuflada dentro de DetectionRadius.");

            // Fora de DetectionRadius (mas ainda dentro de SightRange=13f quando DetectionRadius=11f) nao deve detectar.
            var cloakedOutside = sim.SpawnUnit("arc_inf_stalker", SquadFaction.Void,
                new Vec2(tower.Pos.X + expTowerDef.DetectionRadius + 1f, tower.Pos.Z));
            Assert.IsNotNull(cloakedOutside);
            Assert.IsTrue(cloakedOutside.IsCurrentlyCloaked);
            Assert.IsFalse(sim.IsDetectedBy(SquadFaction.Expedition, cloakedOutside),
                "exp_torre concluida nao deve detectar unidade camuflada fora de DetectionRadius.");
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
            var spec = SquadStructureUpgradeRules.GetUpgradeSpec(archon, SquadStructureBranch.GeneralAltar);
            Assert.IsNotNull(spec);
            Assert.AreEqual(SquadStructureBranch.GeneralAltar, spec.Branch);
            Assert.IsFalse(spec.IsMaxed);
            Assert.Greater(spec.CostMinerals, 0, "GeneralAltar precisa ter custo explicito de Minerais.");
            Assert.Greater(spec.CostMetals, 0, "GeneralAltar precisa ter custo explicito de Metais.");
            Assert.AreNotEqual("Estrutura", spec.TitlePt);
            Assert.IsTrue(spec.TitlePt.Contains("Altar"), $"TitlePt inesperado para GeneralAltar: {spec.TitlePt}");

            string src = ReadRepoFile("Game/Assets/Scripts/Core/SquadBattle/SquadStructureUpgradeRules.cs");
            int getSpecIdx = src.IndexOf("public static UpgradeSpec GetUpgradeSpec", StringComparison.Ordinal);
            Assert.GreaterOrEqual(getSpecIdx, 0);
            int nextMethodIdx = src.IndexOf("public static float BuildingHpMultiplier", getSpecIdx, StringComparison.Ordinal);
            string getSpecBody = nextMethodIdx > getSpecIdx ? src.Substring(getSpecIdx, nextMethodIdx - getSpecIdx) : src.Substring(getSpecIdx);
            Assert.IsTrue(getSpecBody.Contains("case SquadStructureBranch.GeneralAltar:"),
                "GetUpgradeSpec precisa ter case explicito para SquadStructureBranch.GeneralAltar (sem cair no default).");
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

        // ------------------------------------------------------------------
        // 5. Paridade com o Servidor (26 planetas conquistaveis + rotas)
        // ------------------------------------------------------------------

        [Test]
        public void ServerParity_All26ConquerablePlanetsExistInPlanetConquestMjs_AndRoutesMounted()
        {
            var allIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in SquadPlanetTheaterCatalog.GetAllMappedCampaignTheaters())
                if (SquadPlanetTheaterCatalog.IsConquerablePlanetId(s.PlanetId))
                    allIds.Add(s.PlanetId);
            foreach (var s in SquadPlanetTheaterCatalog.GetAllCosmosExtraTheaters())
                if (SquadPlanetTheaterCatalog.IsConquerablePlanetId(s.PlanetId))
                    allIds.Add(s.PlanetId);
            allIds.Add(SecretPlanetBiomeRegistry.SecretPlanetId);

            Assert.AreEqual(26, allIds.Count,
                $"Esperado 26 planetas conquistaveis (10 campanha + 1 secreto + 15 cosmos extra), obtido {allIds.Count}.");

            string serverConquest = ReadRepoFile("Server/planet_conquest.mjs");
            var missing = allIds.Where(id => !serverConquest.Contains($"'{id}'") && !serverConquest.Contains($"\"{id}\"")).ToList();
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
        // 6. Guardas de wiring em codigo-fonte de Presentation
        // ------------------------------------------------------------------

        [Test]
        public void PresentationSourceWiring_MatchesAllP0P1Fixes()
        {
            string entityView = ReadRepoFile("Game/Assets/Scripts/Presentation/SquadBattle/SquadEntityView.cs");
            Assert.IsTrue(entityView.Contains("IsMatchPaused"),
                "SquadEntityView.cs deve verificar IsMatchPaused para congelar animacoes em pausa/modal.");

            string controller = ReadRepoFile("Game/Assets/Scripts/Presentation/SquadBattle/SquadBattleController.cs");
            Assert.IsTrue(controller.Contains("SquadRtsAudioRouter"),
                "SquadBattleController.cs deve acionar SquadRtsAudioRouter.");

            string upgradeModal = ReadRepoFile("Game/Assets/Scripts/Presentation/UI/PlanetaryConquest/PlanetaryConquestBaseUpgradeModalView.cs");
            Assert.IsTrue(upgradeModal.Contains("SquadBattleLauncher.LaunchArchonBase"),
                "PlanetaryConquestBaseUpgradeModalView.cs deve usar SquadBattleLauncher.LaunchArchonBase.");
            Assert.IsFalse(Regex.IsMatch(upgradeModal, @"SceneManager\.LoadScene\s*\(\s*""Scene_ArchonBase""\s*\)"),
                "PlanetaryConquestBaseUpgradeModalView.cs nao pode chamar SceneManager.LoadScene(\"Scene_ArchonBase\") diretamente.");

            string spaceCtrl = ReadRepoFile("Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.cs");
            Assert.IsTrue(spaceCtrl.Contains("IsPlanetUnderSiege"),
                "SpaceFlightWorld3DController.cs deve consultar IsPlanetUnderSiege para anel visual de cerco.");
            Assert.IsTrue(spaceCtrl.Contains("Siege") || spaceCtrl.Contains("siege"),
                "SpaceFlightWorld3DController.cs deve possuir logica de anel/estagio de cerco.");

            string launcher = ReadRepoFile("Game/Assets/Scripts/Presentation/SquadBattle/SquadBattleLauncher.cs");
            int exitIdx = launcher.IndexOf("public static void Exit(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(exitIdx, 0, "Metodo Exit nao encontrado em SquadBattleLauncher.cs.");
            int nextPrivateIdx = launcher.IndexOf("private static void PersistSessionSafe(", exitIdx, StringComparison.Ordinal);
            string exitBody = nextPrivateIdx > exitIdx ? launcher.Substring(exitIdx, nextPrivateIdx - exitIdx) : launcher.Substring(exitIdx);

            var onDoneMatch = Regex.Match(exitBody, @"\bonDone\??\.Invoke\s*\(\s*victory\s*\)");
            int persistIdx = exitBody.IndexOf("PersistSessionSafe(", StringComparison.Ordinal);
            Assert.IsTrue(onDoneMatch.Success, "Exit deve invocar onDone.Invoke(victory) / onDone?.Invoke(victory).");
            Assert.GreaterOrEqual(persistIdx, 0, "Exit deve invocar PersistSessionSafe.");
            Assert.Less(onDoneMatch.Index, persistIdx,
                "SquadBattleLauncher.Exit deve chamar onDone antes de PersistSessionSafe para persistir flags gravadas no callback.");
        }
    }
}
