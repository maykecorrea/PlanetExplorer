using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    [TestFixture]
    public sealed class SpaceFlightProgressionAndSecretPlanetTests
    {
        private string _tempSaveDir;

        [SetUp]
        public void SetUp()
        {
            _tempSaveDir = Path.Combine(Path.GetTempPath(), "pd_m4c_space_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempSaveDir);
            CosmicMapPathMinigameOverlay.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            CosmicMapPathMinigameOverlay.ResetForTests();
            try
            {
                if (!string.IsNullOrEmpty(_tempSaveDir) && Directory.Exists(_tempSaveDir))
                    Directory.Delete(_tempSaveDir, recursive: true);
            }
            catch
            {
                // Cleanup defensivo do diretorio temporario
            }
        }

        [Test]
        public void Phase3To6ProgressionGates_BlockUnderleveledOrLockedStory_AndAllowEligibleCaptain()
        {
            var session = new GameSession(7742);
            var host = new GameObject("M4cGateTestHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());

                // Jogador inicial Lv.10 sem capitulos concluidos -> bloqueado em Fases 2..6 com mensagem bilingue
                session.PlayerSquad[0].Level = 10;
                session.Upgrades.WarpDockLevel = 1;
                session.Upgrades.PlanetaryShieldLevel = 0;

                string[] gatedPlanets = { "planet_oceania", "planet_ferrum", "planet_cristal", "planet_duna", "planet_vyr" };
                for (int i = 0; i < gatedPlanets.Length; i++)
                {
                    bool allowed = ctrl.CanLandOnMappedPlanetNow(gatedPlanets[i], out string pt, out string en);
                    Assert.IsFalse(allowed, $"Planeta {gatedPlanets[i]} deveria estar bloqueado para heroi Lv.10 sem historia.");
                    Assert.IsNotEmpty(pt);
                    Assert.IsNotEmpty(en);
                }

                // Libera Cap. I..V, nivel 68, Dobra Nv.2 (Tier 2) e Escudo Nv.1 (Tier 1) -> todos liberados
                session.Journey.Chapter01Completed = true;
                session.Journey.Chapter02Completed = true;
                session.Journey.Chapter03Completed = true;
                session.Journey.Chapter04Completed = true;
                session.Journey.Chapter05Completed = true;
                session.PlayerSquad[0].Level = 68;
                session.Upgrades.WarpDockLevel = 2;
                session.Upgrades.PlanetaryShieldLevel = 1;

                for (int i = 0; i < gatedPlanets.Length; i++)
                {
                    bool allowed = ctrl.CanLandOnMappedPlanetNow(gatedPlanets[i], out string pt, out string en);
                    Assert.IsTrue(allowed, $"Planeta {gatedPlanets[i]} deveria liberar para capitao elegivel. PT={pt} EN={en}");
                }

                // Reduzir Escudo para 0 bloqueia Selva de Vyr mesmo com Cap. V concluido e Lv.68
                session.Upgrades.PlanetaryShieldLevel = 0;
                Assert.IsFalse(ctrl.CanLandOnMappedPlanetNow("planet_vyr", out _, out _));

                // Reduzir Dobra para 1 bloqueia Miragem de Vidro mesmo com Cap. IV concluido e Lv.68
                session.Upgrades.WarpDockLevel = 1;
                Assert.IsFalse(ctrl.CanLandOnMappedPlanetNow("planet_duna", out _, out _));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SpaceRewardsScaling_UsesProgressionBalanceCurve_AndZeroFlat55Or180XpLiterals()
        {
            string entryPath = Path.Combine(Application.dataPath, "Scripts", "Presentation", "SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs");
            if (File.Exists(entryPath))
            {
                string src = File.ReadAllText(entryPath);
                StringAssert.Contains("ProgressionBalanceCurve.EvaluateEnemyStatsForLevel", src);
                StringAssert.Contains("ColonizedExplorationPlanetIds", src);
                Assert.IsFalse(
                    Regex.IsMatch(src, @"\b(?:55|180)\b(?=[^\n;]{0,40}(?:Xp|XP|Experience|Award))"),
                    "GrantSpaceKillRewards nao pode manter XP fixo 55 ou 180.");
            }

            var low = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(5, MonsterCombatRank.Soldier);
            var mid = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(28, MonsterCombatRank.General);
            var highBoss = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(68, MonsterCombatRank.UniqueBoss);
            Assert.Greater(mid.XpReward, low.XpReward);
            Assert.Greater(highBoss.XpReward, mid.XpReward);
            Assert.Greater(highBoss.SovereignsReward, mid.SovereignsReward);
            Assert.Greater(highBoss.CrystalDustReward, low.CrystalDustReward);
        }

        [Test]
        public void ColonizedExplorationPlanets_PersistInSaveV7_AndIsolateAcrossTwoSlots()
        {
            var session1 = new GameSession(7742);
            var host = new GameObject("M4cColonizeTestHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session1, new PixelArtGenerator());

                Assert.IsFalse(ctrl.IsPlanetColonized("cosmos_planet_14"));
                Assert.IsTrue(session1.MarkExplorationPlanetColonized("cosmos_planet_14"));
                Assert.IsTrue(ctrl.IsPlanetColonized("cosmos_planet_14"));

                var save1 = session1.SaveToManualSlot(1, "Cosmos Slot 1", _tempSaveDir);
                Assert.IsTrue(save1.Ok, save1.Message);

                var slot2Clean = new GameSession(7742);
                var save2 = slot2Clean.SaveToManualSlot(2, "Cosmos Slot 2", _tempSaveDir);
                Assert.IsTrue(save2.Ok, save2.Message);

                var reloaded = new GameSession(7742);
                Assert.IsTrue(reloaded.LoadFromManualSlot(1, _tempSaveDir).Ok);
                Assert.IsTrue(reloaded.IsExplorationPlanetColonized("cosmos_planet_14"));

                Assert.IsTrue(reloaded.LoadFromManualSlot(2, _tempSaveDir).Ok);
                Assert.IsFalse(reloaded.IsExplorationPlanetColonized("cosmos_planet_14"));
                Assert.AreEqual(0, reloaded.ColonizedExplorationPlanetIds.Count);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SecretPlanetAssets_All7SharedTextures_AndSanctumSpacePropsExist()
        {
            Assert.AreEqual(7, SecretPlanetBiomeRegistry.SharedExteriorInteriorTexturePaths.Length);
            for (int i = 0; i < SecretPlanetBiomeRegistry.SharedExteriorInteriorTexturePaths.Length; i++)
            {
                string resPath = SecretPlanetBiomeRegistry.SharedExteriorInteriorTexturePaths[i];
                string diskPath = Path.Combine(Application.dataPath, "Resources", resPath + ".png");
                Assert.IsTrue(File.Exists(diskPath), $"Textura obrigatoria ausente: {diskPath}");
            }

            string[] requiredProps =
            {
                "Models/SpaceProps/space_sanctum_platform",
                "Models/SpaceProps/space_sanctum_altar",
                "Models/SpaceProps/space_sanctum_crystal_pillar",
                "Models/SpaceProps/space_sanctum_guardian",
                "Models/SpaceProps/space_colony_beacon"
            };
            for (int i = 0; i < requiredProps.Length; i++)
            {
                string diskPath = Path.Combine(Application.dataPath, "Resources", requiredProps[i] + ".fbx");
                Assert.IsTrue(File.Exists(diskPath), $"SpaceProp AAA obrigatorio ausente: {diskPath}");
            }
        }

        [Test]
        public void CosmicMapOverlay_ChestHook5Of5Boards_UnlocksSecretPlanet_AndCleansUpInResetForTests()
        {
            var session = new GameSession(7742);
            var overlay = CosmicMapPathMinigameOverlay.EnsureAttached(session, null);
            Assert.IsNotNull(overlay);

            // Roll fora de 5% nao abre
            Assert.IsFalse(overlay.TryTriggerAfterChestOpen(new TreasureChestOpenResult { Ok = true }, deterministicRoll01: 0.25));
            Assert.IsFalse(overlay.IsOpen);

            // 5 vitorias completas via overlay desbloqueiam planet_secret_aether em 5/5
            for (int board = 1; board <= 5; board++)
            {
                bool triggered = overlay.TryTriggerAfterChestOpen(
                    new TreasureChestOpenResult { Ok = true },
                    deterministicRoll01: 0.01,
                    boardSeedOverride: 8800 + board);
                Assert.IsTrue(triggered, $"Tabuleiro {board} deveria abrir com roll 0.01.");
                Assert.IsTrue(overlay.IsOpen);
                Assert.IsFalse(overlay.TryTriggerAfterChestOpen(new TreasureChestOpenResult { Ok = true }, deterministicRoll01: 0.001),
                    "Re-entrancia enquanto tabuleiro esta aberto deve retornar false.");

                var active = overlay.CurrentMinigameSession;
                Assert.IsNotNull(active);
                for (int r = 0; r < CosmicMapPathMinigameSystem.Rows; r++)
                {
                    int safeCol = -1;
                    for (int c = 0; c < CosmicMapPathMinigameSystem.Cols; c++)
                    {
                        if (active.IsSafeCell(r, c)) { safeCol = c; break; }
                    }
                    Assert.GreaterOrEqual(safeCol, 0);
                    Assert.IsTrue(overlay.SimulateCellClick(r, safeCol));
                }

                Assert.AreEqual(board, session.CosmicMapMinigamePiecesCollected);
                if (board < 5)
                {
                    Assert.IsFalse(session.SecretPlanetAetherUnlocked);
                    overlay.CloseOverlay();
                }
            }

            Assert.IsTrue(session.SecretPlanetAetherUnlocked);
            Assert.IsTrue(overlay.LastUnlockCutsceneAttempted);
            Assert.IsTrue(overlay.IsUnlockNarrativeModalOpen);
            Assert.IsNotNull(session.Galaxy.GetPlanet(SecretPlanetBiomeRegistry.SecretPlanetId));

            // Com 5/5 ja coletados, novos baus nao disparam mais o minigame
            overlay.CloseUnlockNarrativeModal();
            Assert.IsFalse(overlay.TryTriggerAfterChestOpen(new TreasureChestOpenResult { Ok = true }, deterministicRoll01: 0.001));

            CosmicMapPathMinigameOverlay.ResetForTests();
            Assert.IsNull(CosmicMapPathMinigameOverlay.Instance);
        }

        [Test]
        public void SecretPlanetSanctuary_VisualGuardPass_GuardianDefeat_AndAltarUnlocksArconteEter()
        {
            var session = new GameSession(7742);
            for (int i = 0; i < 5; i++)
                session.RecordCosmicMapPieceCollected();
            Assert.IsTrue(session.SecretPlanetAetherUnlocked);
            Assert.IsFalse(session.SideQuests.IsClassUnlocked(SpecialCosmicMageClassSystem.ClassId));

            var host = new GameObject("M4cSanctuaryTestHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.BuildSpaceWorld3D();

                Assert.IsTrue(ctrl.IsSecretPlanetExteriorSpawned);
                Assert.IsNotNull(ctrl.PhysicsWorld.GetBody(SecretPlanetBiomeRegistry.SecretPlanetId));

                // Entra no Santuario jogavel do Planeta Secreto
                ctrl.OpenSecretPlanetSanctuary();
                Assert.IsTrue(ctrl.IsInsideSecretPlanetSanctuary);
                Assert.IsNotNull(ctrl.SecretSanctuaryRoot);
                Assert.IsNotNull(ctrl.SecretSanctuaryAltarObject);
                Assert.IsNotNull(ctrl.SecretSanctuaryGuardianObject);
                Assert.IsNotNull(ctrl.SecretSanctuaryAltarObject.GetComponent<IWorldInteractable>());
                Assert.IsNotNull(ctrl.SecretSanctuaryGuardianObject.GetComponent<IWorldInteractable>());
                Assert.AreEqual(0, ctrl.SecretSanctuaryVisualGuardFailureCount,
                    "InteractableVisualGuard.VerifyRuntimeScene deve retornar 0 falhas no Santuario do Eter.");

                // Antes de derrotar o Guardiao, o Altar nao sintoniza
                Assert.IsFalse(ctrl.SecretSanctuaryGuardianDefeated);
                Assert.IsFalse(ctrl.TryAttuneSanctumAltar());
                Assert.IsFalse(session.SideQuests.IsClassUnlocked(SpecialCosmicMageClassSystem.ClassId));

                // Derrota o Guardiao usando o combate real do Santuario
                int safety = 0;
                while (!ctrl.SecretSanctuaryGuardianDefeated && safety < 200)
                {
                    ctrl.PerformSanctuaryResonanceBurst();
                    ctrl.PerformSanctuaryStrike();
                    ctrl.StepAndSync(1.0f, readLiveInput: false);
                    safety++;
                }

                Assert.IsTrue(ctrl.SecretSanctuaryGuardianDefeated, "Guardiao do Eter deveria ser derrotado.");

                // Agora o Altar [F] desbloqueia a classe secreta arconte_eter!
                Assert.IsTrue(ctrl.TryAttuneSanctumAltar());
                Assert.IsTrue(session.SideQuests.IsClassUnlocked(SpecialCosmicMageClassSystem.ClassId));
                Assert.IsTrue(session.PlayerSquad[0].StudiedUnlockedJobs.Contains(JobType.VoidChronomancer));

                ctrl.ExitSecretPlanetSanctuary();
                Assert.IsFalse(ctrl.IsInsideSecretPlanetSanctuary);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SecretPlanetUnlocked_SaveReloadAndBuildWorld_SpawnsSingleCanonicalExteriorAndLitSanctuary()
        {
            var session = new GameSession(7742);
            for (int i = 0; i < 5; i++)
                session.RecordCosmicMapPieceCollected();
            Assert.IsTrue(session.SecretPlanetAetherUnlocked);
            session.Galaxy.EnsureSecretPlanetAetherUnlocked();
            Assert.AreEqual(12, session.Galaxy.Planets.Count);

            // Salva e recarrega com planet_secret_aether ja presente em Galaxy.Planets
            var saveRes = session.SaveToManualSlot(1, "Secret Planet Reload", _tempSaveDir);
            Assert.IsTrue(saveRes.Ok, saveRes.Message);

            var reloaded = new GameSession(7742);
            var loadRes = reloaded.LoadFromManualSlot(1, _tempSaveDir);
            Assert.IsTrue(loadRes.Ok, loadRes.Message);
            Assert.IsTrue(reloaded.SecretPlanetAetherUnlocked);
            Assert.AreEqual(5, reloaded.CosmicMapMinigamePiecesCollected);

            var host = new GameObject("M4cUnlockedReloadHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(reloaded, new PixelArtGenerator());
                ctrl.BuildSpaceWorld3D();

                var secretBody = ctrl.PhysicsWorld.GetBody(SecretPlanetBiomeRegistry.SecretPlanetId);
                Assert.IsNotNull(secretBody);
                Assert.AreEqual(28, ctrl.PhysicsWorld.Bodies.Count);
                Assert.AreEqual(14800f, secretBody.SemiMajorAxis, 0.01f);
                Assert.AreEqual(28, secretBody.VisualPlanetIndex);

                AssertSingleCanonicalSecretPlanetExterior(ctrl.transform);

                // Rebuild completo do espaco 3D tambem nao pode duplicar nem achatar planet_secret_aether
                ctrl.BuildSpaceWorld3D();
                AssertSingleCanonicalSecretPlanetExterior(ctrl.transform);

                // Interior do Santuario precisa iluminar de cima (_SunWorldPos.y > 4600f)
                ctrl.OpenSecretPlanetSanctuary();
                var interiorMat = ctrl.SecretSanctuaryInteriorTerrainMaterial;
                Assert.IsNotNull(interiorMat);
                if (interiorMat.HasProperty("_SunWorldPos"))
                {
                    Vector4 sunWorldPos = interiorMat.GetVector("_SunWorldPos");
                    Assert.Greater(sunWorldPos.y, 4600f, "Sanctuary interior _SunWorldPos.y precisa estar acima de Y=4600.");
                }
                ctrl.ExitSecretPlanetSanctuary();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static void AssertSingleCanonicalSecretPlanetExterior(Transform root)
        {
            int secretPivotCount = 0;
            int flattenedSurfaceCount = 0;
            int flattenedCloudCount = 0;
            var all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                string n = all[i].name;
                if (string.Equals(n, "SpacePlanet_planet_secret_aether", StringComparison.Ordinal))
                    secretPivotCount++;
                else if (string.Equals(n, "PlanetSurface_planet_secret_aether", StringComparison.Ordinal))
                    flattenedSurfaceCount++;
                else if (string.Equals(n, "PlanetCloudLayer_planet_secret_aether", StringComparison.Ordinal))
                    flattenedCloudCount++;
            }

            Assert.AreEqual(1, secretPivotCount, "Deve existir exatamente 1 SpacePlanet_planet_secret_aether.");
            Assert.AreEqual(0, flattenedSurfaceCount, "planet_secret_aether nunca pode receber PlanetSurface achatado.");
            Assert.AreEqual(0, flattenedCloudCount, "planet_secret_aether nunca pode receber PlanetCloudLayer generico.");
        }
    }
}
