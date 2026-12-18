using System;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Tests.EditMode
{
    [TestFixture]
    public sealed class CosmicMapPathMinigameTests
    {
        [Test]
        public void ChestTrigger_BoundaryValuesAndMaxPiecesCap_AreStrictlyEnforced()
        {
            Assert.AreEqual(0.05, CosmicMapPathMinigameSystem.ChestTriggerChance, 1e-6);
            Assert.AreEqual(8, CosmicMapPathMinigameSystem.Rows);
            Assert.AreEqual(4, CosmicMapPathMinigameSystem.Cols);
            Assert.AreEqual(2, CosmicMapPathMinigameSystem.SafeCellsPerRow);
            Assert.AreEqual(2, CosmicMapPathMinigameSystem.TrapCellsPerRow);
            Assert.AreEqual(5, CosmicMapPathMinigameSystem.DefaultMaxAttempts);
            Assert.AreEqual(5, CosmicMapPathMinigameSystem.PiecesRequired);
            Assert.AreEqual(SecretPlanetBiomeRegistry.SecretPlanetId, CosmicMapPathMinigameSystem.SecretPlanetId);

            // Fronteiras exatas para < 5 pedacos
            Assert.IsTrue(CosmicMapPathMinigameSystem.ShouldTriggerOnChestOpen(0, 0.0));
            Assert.IsTrue(CosmicMapPathMinigameSystem.ShouldTriggerOnChestOpen(0, 0.01));
            Assert.IsTrue(CosmicMapPathMinigameSystem.ShouldTriggerOnChestOpen(4, 0.049999));
            Assert.IsFalse(CosmicMapPathMinigameSystem.ShouldTriggerOnChestOpen(0, 0.05));
            Assert.IsFalse(CosmicMapPathMinigameSystem.ShouldTriggerOnChestOpen(0, 0.5));
            Assert.IsFalse(CosmicMapPathMinigameSystem.ShouldTriggerOnChestOpen(0, 0.999));
            Assert.IsFalse(CosmicMapPathMinigameSystem.ShouldTriggerOnChestOpen(0, -0.01));
            Assert.IsFalse(CosmicMapPathMinigameSystem.ShouldTriggerOnChestOpen(0, double.NaN));
            Assert.IsFalse(CosmicMapPathMinigameSystem.ShouldTriggerOnChestOpen(0, double.PositiveInfinity));
            Assert.IsFalse(CosmicMapPathMinigameSystem.ShouldTriggerOnChestOpen(0, double.NegativeInfinity));

            // Com 5/5 pedacos (ou mais), nunca mais dispara (0/200)
            for (int i = 0; i < 200; i++)
            {
                double roll = i / 200.0;
                Assert.IsFalse(CosmicMapPathMinigameSystem.ShouldTriggerOnChestOpen(5, roll),
                    $"Nao deve disparar em 5/5 com roll={roll}.");
                Assert.IsFalse(CosmicMapPathMinigameSystem.ShouldTriggerOnChestOpen(6, roll),
                    $"Nao deve disparar em 6/5 com roll={roll}.");
            }
        }

        [Test]
        public void ChestTrigger_2000TrialsWithSeed2026_StaysWithin5PercentBand()
        {
            var rng = new Random(2026);
            int hits = 0;
            const int trials = 2000;
            for (int i = 0; i < trials; i++)
            {
                if (CosmicMapPathMinigameSystem.ShouldTriggerOnChestOpen(0, rng.NextDouble()))
                    hits++;
            }

            Assert.GreaterOrEqual(hits, 64, $"Taxa abaixo de 3.2%: hits={hits}/{trials}");
            Assert.LessOrEqual(hits, 136, $"Taxa acima de 6.8%: hits={hits}/{trials}");
        }

        [Test]
        public void BoardGeneration_128DeterministicSeeds_Always2Safe2TrapPerRow_AndBfsSolvable()
        {
            for (int seed = 1001; seed < 1129; seed++)
            {
                var session = CosmicMapPathMinigameSystem.StartSession(seed);
                Assert.IsNotNull(session);
                Assert.AreEqual(seed, session.Seed);
                Assert.AreEqual(0, session.CurrentRow);
                Assert.AreEqual(CosmicMapPathMinigameSystem.DefaultMaxAttempts, session.RemainingAttempts);
                Assert.IsFalse(session.IsWon);
                Assert.IsFalse(session.IsCompleted);
                Assert.IsFalse(session.IsFailed);
                Assert.IsFalse(session.IsDefeated);
                Assert.IsFalse(session.IsFinished);
                Assert.IsTrue(CosmicMapPathMinigameSystem.HasSolvablePath(session),
                    $"Seed {seed} precisa ter caminho BFS solucionavel da base ao topo.");

                for (int r = 0; r < CosmicMapPathMinigameSystem.Rows; r++)
                {
                    int safeCount = 0;
                    int trapCount = 0;
                    for (int c = 0; c < CosmicMapPathMinigameSystem.Cols; c++)
                    {
                        bool isSafe = session.IsSafeCell(r, c);
                        bool isTrap = session.IsTrapCell(r, c);
                        Assert.AreNotEqual(isSafe, isTrap, $"Celula ({r},{c}) seed {seed} deve ser exclusivamente segura ou armadilha.");
                        if (isSafe) safeCount++;
                        if (isTrap) trapCount++;
                    }
                    Assert.AreEqual(2, safeCount, $"Fileira {r} seed {seed} deve ter exatamente 2 casas seguras.");
                    Assert.AreEqual(2, trapCount, $"Fileira {r} seed {seed} deve ter exatamente 2 armadilhas.");
                }
            }
        }

        [Test]
        public void Gameplay_SafePathBottomToTop_WinsAndRejectsPostWinClicks()
        {
            var session = CosmicMapPathMinigameSystem.StartSession(7742);
            for (int r = 0; r < CosmicMapPathMinigameSystem.Rows; r++)
            {
                int safeCol = FindFirstSafeCol(session, r);
                Assert.GreaterOrEqual(safeCol, 0);
                bool accepted = session.SelectCell(r, safeCol);
                Assert.IsTrue(accepted);
                Assert.AreEqual(r + 1, session.CurrentRow);
            }

            Assert.IsTrue(session.IsWon);
            Assert.IsTrue(session.IsCompleted);
            Assert.IsFalse(session.IsFailed);
            Assert.IsTrue(session.IsFinished);
            Assert.IsTrue(session.PieceAwarded);
            Assert.AreEqual(1, session.PiecesCollected);
            Assert.AreEqual(CosmicMapStepOutcome.BoardWon, session.LastStepOutcome);

            // Cliques apos vitoria nao mutam estado, preservam LastStepOutcome == BoardWon e nao concedem pecas extras
            Assert.IsFalse(session.SelectCell(7, 0));
            Assert.IsFalse(session.SelectCell(0, 0));
            Assert.AreEqual(1, session.PiecesCollected);
            Assert.AreEqual(CosmicMapPathMinigameSystem.DefaultMaxAttempts, session.RemainingAttempts);
            Assert.AreEqual(CosmicMapStepOutcome.BoardWon, session.LastStepOutcome);
        }

        [Test]
        public void Gameplay_TrapClicksRevealAllRowTraps_DepleteAttemptsToDefeat_AndRejectPostDefeatClicks()
        {
            var session = CosmicMapPathMinigameSystem.StartSession(4242);
            int trapCol = FindFirstTrapCol(session, 0);
            int safeCol = FindFirstSafeCol(session, 0);
            Assert.GreaterOrEqual(trapCol, 0);
            Assert.GreaterOrEqual(safeCol, 0);

            int maxAttempts = session.MaxAttempts;
            for (int a = 1; a <= maxAttempts; a++)
            {
                bool accepted = session.SelectCell(0, trapCol);
                Assert.IsTrue(accepted);
                Assert.AreEqual(maxAttempts - a, session.RemainingAttempts);
                Assert.AreEqual(0, session.CurrentRow);
                Assert.IsTrue(session.RevealedRowTraps);
                Assert.IsTrue(session.IsRowRevealed(0));

                // Todas as armadilhas da fileira 0 precisam ficar reveladas
                for (int c = 0; c < CosmicMapPathMinigameSystem.Cols; c++)
                {
                    var cell = session.GetCell(0, c);
                    Assert.IsNotNull(cell);
                    if (cell.IsTrap)
                        Assert.IsTrue(cell.IsRevealed, $"Armadilha (0,{c}) deveria estar revelada.");
                }
            }

            Assert.AreEqual(0, session.RemainingAttempts);
            Assert.IsTrue(session.IsFailed);
            Assert.IsTrue(session.IsDefeated);
            Assert.IsTrue(session.IsFinished);
            Assert.IsFalse(session.IsWon);
            Assert.IsFalse(session.IsCompleted, "IsCompleted deve ser false em derrota.");
            Assert.IsFalse(session.PieceAwarded);
            Assert.AreEqual(0, session.PiecesCollected);
            Assert.AreEqual(CosmicMapStepOutcome.BoardDefeated, session.LastStepOutcome);

            // Clique apos derrota rejeitado com zero mutacao e preserva LastStepOutcome == BoardDefeated
            Assert.IsFalse(session.SelectCell(0, safeCol));
            Assert.AreEqual(0, session.RemainingAttempts);
            Assert.AreEqual(0, session.PiecesCollected);
            Assert.IsFalse(session.IsWon);
            Assert.AreEqual(CosmicMapStepOutcome.BoardDefeated, session.LastStepOutcome);
        }

        [Test]
        public void Gameplay_InvalidOutOfOrderAndOutOfBoundsClicks_ReturnFalseWithZeroMutation()
        {
            var session = CosmicMapPathMinigameSystem.StartSession(9001);
            int[,] invalidCoords =
            {
                { 3, 0 },
                { -1, 0 },
                { 0, 4 },
                { 8, 0 },
                { 0, -1 },
                { 7, 3 }
            };

            for (int i = 0; i < invalidCoords.GetLength(0); i++)
            {
                int r = invalidCoords[i, 0];
                int c = invalidCoords[i, 1];
                Assert.DoesNotThrow(() =>
                {
                    bool res = session.SelectCell(r, c);
                    Assert.IsFalse(res, $"Coordenada invalida ({r},{c}) nao pode ser aceita.");
                });
                Assert.AreEqual(CosmicMapPathMinigameSystem.DefaultMaxAttempts, session.RemainingAttempts);
                Assert.AreEqual(0, session.CurrentRow);
                Assert.IsFalse(session.IsCompleted);
                Assert.IsFalse(session.IsFailed);
                Assert.AreEqual(CosmicMapStepOutcome.Invalid, session.LastStepOutcome);
            }
        }

        [Test]
        public void Progression_FiveConsecutiveBoards_UnlocksSecretPlanetAetherAt5Of5Only()
        {
            Assert.IsFalse(CosmicMapPathMinigameSystem.IsSecretPlanetUnlocked(0));
            Assert.IsFalse(CosmicMapPathMinigameSystem.IsSecretPlanetUnlocked(4));
            Assert.IsTrue(CosmicMapPathMinigameSystem.IsSecretPlanetUnlocked(5));

            var session = CosmicMapPathMinigameSystem.StartSession(3000);
            for (int board = 1; board <= 5; board++)
            {
                if (board > 1)
                    session.StartNextBoard(3000 + board * 17);

                for (int r = 0; r < CosmicMapPathMinigameSystem.Rows; r++)
                {
                    int safeCol = FindFirstSafeCol(session, r);
                    Assert.IsTrue(session.SelectCell(r, safeCol));
                }

                Assert.AreEqual(board, session.PiecesCollected);
                if (board < 5)
                {
                    Assert.IsFalse(session.SecretPlanetAetherUnlocked);
                    Assert.AreEqual(string.Empty, session.UnlockedPlanetId);
                }
                else
                {
                    Assert.IsTrue(session.SecretPlanetAetherUnlocked);
                    Assert.AreEqual(SecretPlanetBiomeRegistry.SecretPlanetId, session.UnlockedPlanetId);
                }
            }

            // Tabuleiro 6/6 quando ja em 5/5: vitoria valida mas PieceAwarded == false e PiecesCollected mantem 5
            session.StartNextBoard(3999);
            for (int r = 0; r < CosmicMapPathMinigameSystem.Rows; r++)
            {
                int safeCol = FindFirstSafeCol(session, r);
                Assert.IsTrue(session.SelectCell(r, safeCol));
            }
            Assert.IsTrue(session.IsWon);
            Assert.AreEqual(5, session.PiecesCollected);
            Assert.IsFalse(session.PieceAwarded, "Tabuleiro extra apos 5/5 deve manter PieceAwarded == false.");
            Assert.AreEqual(CosmicMapStepOutcome.BoardWon, session.LastStepOutcome);
        }

        [Test]
        public void MultiSlotIsolation_TwoIndependentBoards_HaveZeroStaticStateBleed()
        {
            var slot1 = CosmicMapPathMinigameSystem.StartSession(5101);
            var slot2 = CosmicMapPathMinigameSystem.StartSession(5202);

            int s1Trap = FindFirstTrapCol(slot1, 0);
            int s1Safe = FindFirstSafeCol(slot1, 0);
            Assert.IsTrue(slot1.SelectCell(0, s1Trap));
            Assert.IsTrue(slot1.SelectCell(0, s1Safe));
            Assert.AreEqual(4, slot1.RemainingAttempts);
            Assert.AreEqual(1, slot1.CurrentRow);

            // Slot 2 precisa permanecer 100% intocado
            Assert.AreEqual(5, slot2.RemainingAttempts);
            Assert.AreEqual(0, slot2.CurrentRow);
            Assert.AreEqual(0, slot2.PiecesCollected);
            Assert.IsFalse(slot2.RevealedRowTraps);
            Assert.IsFalse(slot2.IsWon);
            Assert.IsFalse(slot2.IsFailed);
        }

        [Test]
        public void CoreCosmosContracts_PreservePinnedCounts_AndValidateGatesSecretOrbitAndSpaceCurve()
        {
            // 1. StarGalaxySystem preserva 11 planetas por padrao e valida portoes Phase 3-6
            var galaxy = new StarGalaxySystem(7742);
            Assert.AreEqual(11, galaxy.Planets.Count, "Fresh StarGalaxySystem deve preservar 11 planetas.");

            Assert.IsFalse(galaxy.CanLandOnPlanet("planet_ferrum", 1, 0, 10, out string ferrumPt, out string ferrumEn));
            Assert.IsNotEmpty(ferrumPt);
            Assert.IsNotEmpty(ferrumEn);
            Assert.IsTrue(galaxy.CanLandOnPlanet("planet_ferrum", 1, 0, 22, out _, out _));

            Assert.IsFalse(galaxy.CanLandOnPlanet("planet_cristal", 1, 0, 20, out _, out _));
            Assert.IsTrue(galaxy.CanLandOnPlanet("planet_cristal", 1, 0, 25, out _, out _));

            Assert.IsFalse(galaxy.CanLandOnPlanet("planet_duna", 1, 0, 54, out _, out _), "Miragem exige Warp Tier 2.");
            Assert.IsTrue(galaxy.CanLandOnPlanet("planet_duna", 2, 0, 54, out _, out _));

            Assert.IsFalse(galaxy.CanLandOnPlanet("planet_vyr", 2, 0, 65, out _, out _), "Selva Vyr exige Shield Tier 1.");
            Assert.IsTrue(galaxy.CanLandOnPlanet("planet_vyr", 2, 1, 65, out _, out _));

            // 2. Opt-in EnsureSecretPlanetAetherUnlocked e idempotente
            var secretNode = galaxy.EnsureSecretPlanetAetherUnlocked();
            Assert.IsNotNull(secretNode);
            Assert.AreEqual(SecretPlanetBiomeRegistry.SecretPlanetId, secretNode.PlanetId);
            Assert.AreEqual(12, galaxy.Planets.Count);
            galaxy.EnsureSecretPlanetAetherUnlocked();
            Assert.AreEqual(12, galaxy.Planets.Count);

            // 3. SpaceFlightPhysicsWorld preserva 27 Bodies e 2 OrbitalHubs bloqueados; 28 quando desbloqueado
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            Assert.AreEqual(27, world.Bodies.Count);
            Assert.AreEqual(2, world.OrbitalHubs.Count);
            Assert.IsFalse(world.IsSecretAetherPlanetUnlocked);
            Assert.IsNull(world.GetBody(SecretPlanetBiomeRegistry.SecretPlanetId));

            var secretBody = world.EnsureSecretPlanetAetherRegistered(true);
            Assert.IsNotNull(secretBody);
            Assert.IsTrue(world.IsSecretAetherPlanetUnlocked);
            Assert.AreEqual(28, world.Bodies.Count);
            Assert.AreEqual(2, world.OrbitalHubs.Count);
            Assert.Less(Math.Abs(secretBody.Position.X), 20000f);
            Assert.Less(Math.Abs(secretBody.Position.Z), 20000f);

            // Garante folga fisica real de todos os outros corpos celestes
            for (int i = 0; i < world.Bodies.Count; i++)
            {
                var other = world.Bodies[i];
                if (other == null || other.BodyId == secretBody.BodyId) continue;
                float dist = CosmicVec3.Distance(secretBody.Position, other.Position);
                Assert.Greater(dist, secretBody.DockingOrbitRadius + other.DockingOrbitRadius + 300f,
                    $"Orbita do planeta secreto muito proxima de {other.BodyId} (dist={dist}).");
            }

            // 4. StarMapAtlasRules reconhece planet_secret_aether sem quebrar os 4 SecretPlanetIds legados
            Assert.AreEqual(4, StarMapAtlasRules.SecretPlanetIds.Length);
            Assert.IsTrue(StarMapAtlasRules.IsSecretPlanet(SecretPlanetBiomeRegistry.SecretPlanetId));
            var descPt = StarMapAtlasRules.Describe(SecretPlanetBiomeRegistry.SecretPlanetId, "", english: false);
            var descEn = StarMapAtlasRules.Describe(SecretPlanetBiomeRegistry.SecretPlanetId, "", english: true);
            Assert.AreEqual(StarMapSection.Secret, descPt.Section);
            Assert.AreEqual("SECRETO", descPt.ChapterLabel);
            Assert.AreEqual("SECRET", descEn.ChapterLabel);

            // 5. Escala de recompensas espaciais via ProgressionBalanceCurve e estritamente crescente
            int lv1 = TerraNovaOrbitalEntryRules.ResolveSpaceEnemyLevel("planet_terra_verde", galaxy, 5, isBoss: false, isRoamer: false);
            int lvFerrum = TerraNovaOrbitalEntryRules.ResolveSpaceEnemyLevel("planet_ferrum", galaxy, 22, isBoss: false, isRoamer: false);
            int lvVyrBoss = TerraNovaOrbitalEntryRules.ResolveSpaceEnemyLevel("planet_vyr", galaxy, 65, isBoss: true, isRoamer: false);

            var r1 = TerraNovaOrbitalEntryRules.ComputeSpaceKillRewards(lv1, MonsterCombatRank.Soldier);
            var r2 = TerraNovaOrbitalEntryRules.ComputeSpaceKillRewards(lvFerrum, MonsterCombatRank.General);
            var r3 = TerraNovaOrbitalEntryRules.ComputeSpaceKillRewards(lvVyrBoss, MonsterCombatRank.UniqueBoss);
            Assert.Greater(r2.XpReward, r1.XpReward);
            Assert.Greater(r3.XpReward, r2.XpReward);
            Assert.Greater(r3.SovereignsReward, r2.SovereignsReward);
            Assert.Greater(r3.CrystalDustReward, r1.CrystalDustReward);
        }

        [Test]
        public void UnlockedGalaxy_SpaceFlightPhysicsWorld_PreservesCanonicalSecretPlanetOrbitAndClearance()
        {
            var unlockedGalaxy = new StarGalaxySystem(7742);
            var unlockedNode = unlockedGalaxy.EnsureSecretPlanetAetherUnlocked();
            Assert.IsNotNull(unlockedNode);
            Assert.AreEqual(12, unlockedGalaxy.Planets.Count);

            // Construcao de SpaceFlightPhysicsWorld com galaxia ja desbloqueada DEVE preservar 27 corpos antes do registro oficial
            var world = new SpaceFlightPhysicsWorld(unlockedGalaxy, 7742);
            Assert.AreEqual(27, world.Bodies.Count, "BuildSolarSystem deve ignorar planet_secret_aether no loop de campanha.");
            Assert.AreEqual(2, world.OrbitalHubs.Count);
            Assert.IsFalse(world.IsSecretAetherPlanetUnlocked);
            Assert.IsNull(world.GetBody(SecretPlanetBiomeRegistry.SecretPlanetId));

            // Registro canonico coloca planet_secret_aether em a=14800m, VisualPlanetIndex=28, angulo=3.3161 com >1500m de folga
            var secretBody = world.EnsureSecretPlanetAetherRegistered(true);
            Assert.IsNotNull(secretBody);
            Assert.IsTrue(world.IsSecretAetherPlanetUnlocked);
            Assert.AreEqual(28, world.Bodies.Count);
            Assert.AreEqual(14800f, secretBody.SemiMajorAxis, 0.01f);
            Assert.AreEqual(28, secretBody.VisualPlanetIndex);
            Assert.AreEqual(3.3161f, secretBody.OrbitalAngleRad, 0.001f);
            Assert.Less(secretBody.Position.Magnitude, 20000f);

            for (int i = 0; i < world.Bodies.Count; i++)
            {
                var other = world.Bodies[i];
                if (other == null || other.BodyId == secretBody.BodyId) continue;
                float dist = CosmicVec3.Distance(secretBody.Position, other.Position);
                Assert.Greater(dist - (secretBody.DockingOrbitRadius + other.DockingOrbitRadius), 1500f,
                    $"Folga orbital insuficiente entre planet_secret_aether e {other.BodyId} (dist={dist}).");
            }

            for (int i = 0; i < world.OrbitalHubs.Count; i++)
            {
                var hub = world.OrbitalHubs[i];
                if (hub == null) continue;
                float dist = CosmicVec3.Distance(secretBody.Position, hub.Position);
                Assert.Greater(dist - (secretBody.DockingOrbitRadius + hub.DockingOrbitRadius), 1500f,
                    $"Folga orbital insuficiente entre planet_secret_aether e hub {hub.BodyId} (dist={dist}).");
            }

            for (int i = 0; i < world.BlackHoles.Count; i++)
            {
                var bh = world.BlackHoles[i];
                if (bh == null) continue;
                float dist = CosmicVec3.Distance(secretBody.Position, bh.Position);
                Assert.Greater(dist - (secretBody.DockingOrbitRadius + bh.GravityWellRadius), 1500f,
                    $"Folga insuficiente entre planet_secret_aether e buraco negro {bh.BodyId} (dist={dist}).");
            }
        }

        [Test]
        public void StarGalaxySystem_SetSecretPlanetAetherUnlocked_AddsRemovesIdempotently_AndResetsShipPlanet()
        {
            var galaxy = new StarGalaxySystem(7742);
            Assert.AreEqual(11, galaxy.Planets.Count);
            Assert.IsNull(galaxy.GetPlanet(SecretPlanetBiomeRegistry.SecretPlanetId));

            // Desbloqueio e idempotente (11 -> 12)
            Assert.IsTrue(galaxy.SetSecretPlanetAetherUnlocked(true));
            Assert.AreEqual(12, galaxy.Planets.Count);
            Assert.IsNotNull(galaxy.GetPlanet(SecretPlanetBiomeRegistry.SecretPlanetId));
            Assert.IsFalse(galaxy.SetSecretPlanetAetherUnlocked(true));
            Assert.AreEqual(12, galaxy.Planets.Count);

            // Simula nave posicionada no Planeta Secreto antes de revogar/resetar
            galaxy.Ship.CurrentPlanetId = SecretPlanetBiomeRegistry.SecretPlanetId;
            Assert.AreEqual(SecretPlanetBiomeRegistry.SecretPlanetId, galaxy.Ship.CurrentPlanetId);

            // Bloqueio remove todas as ocorrencias (12 -> 11) e reposiciona nave em planet_terra_verde
            Assert.IsTrue(galaxy.SetSecretPlanetAetherUnlocked(false));
            Assert.AreEqual(11, galaxy.Planets.Count);
            Assert.IsNull(galaxy.GetPlanet(SecretPlanetBiomeRegistry.SecretPlanetId));
            Assert.AreEqual("planet_terra_verde", galaxy.Ship.CurrentPlanetId);
            Assert.IsNotNull(galaxy.GetCurrentPlanet());
            Assert.AreEqual("planet_terra_verde", galaxy.GetCurrentPlanet().PlanetId);

            // Chamada repetida em estado ja bloqueado e idempotente e preserva os 11 planetas
            Assert.IsFalse(galaxy.SetSecretPlanetAetherUnlocked(false));
            Assert.AreEqual(11, galaxy.Planets.Count);
        }

        private static int FindFirstSafeCol(CosmicMapPathMinigameSession session, int row)
        {
            for (int c = 0; c < CosmicMapPathMinigameSystem.Cols; c++)
                if (session.IsSafeCell(row, c)) return c;
            return -1;
        }

        private static int FindFirstTrapCol(CosmicMapPathMinigameSession session, int row)
        {
            for (int c = 0; c < CosmicMapPathMinigameSystem.Cols; c++)
                if (session.IsTrapCell(row, c)) return c;
            return -1;
        }
    }
}
