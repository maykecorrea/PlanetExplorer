using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class SpaceFlightPropsIconsAndPersistenceTests
    {
        private string _tempSaveDir;

        [SetUp]
        public void SetUp()
        {
            _tempSaveDir = Path.Combine(Path.GetTempPath(), "pd_m4a_save_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempSaveDir);
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                if (!string.IsNullOrEmpty(_tempSaveDir) && Directory.Exists(_tempSaveDir))
                    Directory.Delete(_tempSaveDir, recursive: true);
            }
            catch
            {
                // Ignora cleanup de diretorio temporario em ambiente de teste
            }
        }

        [Test]
        public void SavePersistence_Contract6Fields_RoundTripJsonAndDiskSlotsCleanly()
        {
            var repo = new LocalJsonSaveRepository(_tempSaveDir);
            var session = new GameSession();

            Assert.IsTrue(session.MarkExplorationPlanetColonized("explore_pyros_iv"));
            Assert.IsFalse(session.MarkExplorationPlanetColonized("EXPLORE_PYROS_IV"));
            Assert.IsTrue(session.MarkExplorationPlanetColonized("explore_aetherion_delta"));

            Assert.IsTrue(session.MarkAureaNexoContractCompleted("contract_aurea_01"));
            Assert.IsFalse(session.MarkAureaNexoContractCompleted("CONTRACT_AUREA_01"));
            Assert.IsTrue(session.MarkAureaNexoContractCompleted("contract_aurea_04"));

            bool unlockedAt4 = false;
            for (int i = 0; i < 4; i++)
                session.RecordCosmicMapPieceCollected(out unlockedAt4);
            Assert.AreEqual(4, session.CosmicMapMinigamePiecesCollected);
            Assert.IsFalse(unlockedAt4);
            Assert.IsFalse(session.SecretPlanetAetherUnlocked);

            int piecesAt5 = session.RecordCosmicMapPieceCollected(out bool unlockedAt5);
            Assert.AreEqual(5, piecesAt5);
            Assert.IsTrue(unlockedAt5);
            Assert.IsTrue(session.SecretPlanetAetherUnlocked);

            // Clamp maximo em 5
            int piecesAt6 = session.RecordCosmicMapPieceCollected(out bool unlockedAt6);
            Assert.AreEqual(5, piecesAt6);
            Assert.IsFalse(unlockedAt6);

            Assert.IsTrue(session.MarkPhaseEnigmaSolved("ferrum_ix_enigma_01"));
            session.SetPhaseEnigmaSolved("no_zero_enigma_02", false);
            Assert.IsTrue(session.MarkPhaseEnigmaSolved("selva_vyr_enigma_01"));

            // Round-trip JSON direto
            string json = repo.SerializeToJson(session);
            StringAssert.Contains("\"Version\": 8", json);
            StringAssert.Contains("explore_pyros_iv", json);
            StringAssert.Contains("contract_aurea_01", json);
            StringAssert.Contains("\"CosmicMapMinigamePiecesCollected\": 5", json);
            StringAssert.Contains("\"SecretPlanetAetherUnlocked\": true", json);
            StringAssert.Contains("ferrum_ix_enigma_01", json);

            var fromJson = new GameSession();
            repo.DeserializeFromJson(fromJson, json);
            AssertContract6StateMatches(fromJson);

            // Round-trip em disco (Manual Slot 1)
            var saveRes = session.SaveToManualSlot(1, "Khar-Dun", _tempSaveDir);
            Assert.IsTrue(saveRes.Ok, saveRes.Message);

            var fromDisk = new GameSession();
            var loadRes = fromDisk.LoadFromManualSlot(1, _tempSaveDir);
            Assert.IsTrue(loadRes.Ok, loadRes.Message);
            AssertContract6StateMatches(fromDisk);
        }

        [Test]
        public void SavePersistence_CrossSaveSlotIsolation_AndNewGameLogoutReset_HaveZeroLeakage()
        {
            var slot1Session = new GameSession();
            slot1Session.MarkExplorationPlanetColonized("explore_frost_prime");
            slot1Session.MarkAureaNexoContractCompleted("contract_aurea_slot1");
            for (int i = 0; i < 5; i++) slot1Session.RecordCosmicMapPieceCollected();
            slot1Session.MarkPhaseEnigmaSolved("miragem_enigma_01");
            Assert.IsTrue(slot1Session.SaveToManualSlot(1, "Slot1", _tempSaveDir).Ok);

            var slot2Clean = new GameSession();
            Assert.IsTrue(slot2Clean.SaveToManualSlot(2, "Slot2Clean", _tempSaveDir).Ok);

            // Carrega Slot 1 e depois Slot 2 na MESMA instancia de GameSession: 0 vazamento!
            var shared = new GameSession();
            Assert.IsTrue(shared.LoadFromManualSlot(1, _tempSaveDir).Ok);
            Assert.IsTrue(shared.IsExplorationPlanetColonized("explore_frost_prime"));
            Assert.IsTrue(shared.IsAureaNexoContractCompleted("contract_aurea_slot1"));
            Assert.AreEqual(5, shared.CosmicMapMinigamePiecesCollected);
            Assert.IsTrue(shared.SecretPlanetAetherUnlocked);
            Assert.IsTrue(shared.IsPhaseEnigmaSolved("miragem_enigma_01"));

            Assert.IsTrue(shared.LoadFromManualSlot(2, _tempSaveDir).Ok);
            Assert.AreEqual(0, shared.ColonizedExplorationPlanetIds.Count);
            Assert.AreEqual(0, shared.CompletedAureaNexoContractIds.Count);
            Assert.AreEqual(0, shared.CosmicMapMinigamePiecesCollected);
            Assert.IsFalse(shared.SecretPlanetAetherUnlocked);
            Assert.AreEqual(0, shared.PhaseEnigmaSolvedFlags.Count);

            // Reset via ResetCampaignIdentityForNewGame
            Assert.IsTrue(shared.LoadFromManualSlot(1, _tempSaveDir).Ok);
            shared.ResetCampaignIdentityForNewGame();
            AssertAllContract6Empty(shared);

            // Reset via ConfigureNewGameHero
            Assert.IsTrue(shared.LoadFromManualSlot(1, _tempSaveDir).Ok);
            Assert.IsTrue(shared.ConfigureNewGameHero("Aurelio", isFemale: false).Ok);
            AssertAllContract6Empty(shared);

            // Reset via ConfigureNewGameAvatar
            Assert.IsTrue(shared.LoadFromManualSlot(1, _tempSaveDir).Ok);
            var avatar = new AvatarCustomizationData
            {
                IsConfigured = true,
                DisplayName = "Lyra",
                GenderArchetype = AvatarGenderArchetype.Female,
                BodyPresetId = AvatarCustomizationData.DefaultBodyPresetFemale
            };
            Assert.IsTrue(shared.ConfigureNewGameAvatar(avatar).Ok);
            AssertAllContract6Empty(shared);

            // ClearCompletedAureaNexoContracts isolado
            shared.MarkAureaNexoContractCompleted("contract_temp_99");
            Assert.IsTrue(shared.IsAureaNexoContractCompleted("contract_temp_99"));
            shared.ClearCompletedAureaNexoContracts();
            Assert.IsFalse(shared.IsAureaNexoContractCompleted("contract_temp_99"));
        }

        [Test]
        public void SavePersistence_LegacyV6JsonWithoutContract6Fields_DeserializesCleanlyWithEmptyDefaults()
        {
            var repo = new LocalJsonSaveRepository(_tempSaveDir);
            var legacySource = new GameSession();
            string v7Json = repo.SerializeToJson(legacySource);

            // Simula save antigo v6 removendo completamente os 5 novos campos do JSON
            string v6Json = System.Text.RegularExpressions.Regex.Replace(v7Json, "\"Version\"\\s*:\\s*\\d+", "\"Version\": 6");
            v6Json = StripJsonField(v6Json, "ColonizedExplorationPlanetIds");
            v6Json = StripJsonField(v6Json, "CompletedAureaNexoContractIds");
            v6Json = StripJsonField(v6Json, "CosmicMapMinigamePiecesCollected");
            v6Json = StripJsonField(v6Json, "SecretPlanetAetherUnlocked");
            v6Json = StripJsonField(v6Json, "PhaseEnigmaSolvedFlags");

            // Carrega save v6 em uma GameSession SUJA para garantir que defaults limpam estado anterior
            var dirtySession = new GameSession();
            dirtySession.MarkExplorationPlanetColonized("stale_planet");
            dirtySession.MarkAureaNexoContractCompleted("stale_contract");
            for (int i = 0; i < 5; i++) dirtySession.RecordCosmicMapPieceCollected();
            dirtySession.MarkPhaseEnigmaSolved("stale_enigma");

            Assert.DoesNotThrow(() => repo.DeserializeFromJson(dirtySession, v6Json));
            AssertAllContract6Empty(dirtySession);
        }

        [Test]
        public void ShipUniqueSkills_All53UniqueIcons_LoadAsSquareTexturesAtLeast256Px()
        {
            var ships = PlayableShipCatalog.GetAll();
            var loadedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < ships.Count; i++)
            {
                var skills = ShipUniqueSkillCatalog.GetSkillsForShip(ships[i].ShipId);
                for (int s = 0; s < skills.Count; s++)
                {
                    string path = skills[s].IconResourcePath;
                    Assert.IsTrue(loadedPaths.Add(path), $"Caminho de icone duplicado: {path}");
                    var tex = Resources.Load<Texture2D>(path);
                    Assert.IsNotNull(tex, $"Icone nao encontrado em Resources: {path} (skill {skills[s].SkillId})");
                    Assert.GreaterOrEqual(tex.width, 256, $"Icone muito pequeno (<256px): {path} ({tex.width}x{tex.height})");
                    Assert.AreEqual(tex.width, tex.height, $"Icone nao e quadrado: {path} ({tex.width}x{tex.height})");
                }
            }

            Assert.AreEqual(53, loadedPaths.Count);
        }

        [Test]
        public void SpacePropsAndUpgradedEnemyShips_All26Models_LoadWithRenderableMeshesUnder24m()
        {
            var paths = new[]
            {
                "Models/Ships/Enemies/enemy_void_interceptor",
                "Models/Ships/Enemies/enemy_archon_cruiser",
                "Models/Ships/Enemies/enemy_leviathan_dreadnought",
                "Models/SpaceProps/space_phase_mirror_wall",
                "Models/SpaceProps/space_gravity_well_core",
                "Models/SpaceProps/space_crystal_mist_emitter",
                "Models/SpaceProps/space_solar_eruption_core",
                "Models/SpaceProps/space_orbital_turret",
                "Models/SpaceProps/space_orbital_bomb",
                "Models/SpaceProps/space_quantum_siphon",
                "Models/SpaceProps/space_target_planet_beacon",
                "Models/SpaceProps/space_starmap_node",
                "Models/SpaceProps/space_starmap_warp_ring",
                "Models/SpaceProps/space_starmap_route_pylon",
                "Models/SpaceProps/space_skill_aegis_dome",
                "Models/SpaceProps/space_skill_mine_pod",
                "Models/SpaceProps/space_skill_torpedo",
                "Models/SpaceProps/space_skill_field_emitter",
                "Models/SpaceProps/space_hangar_thruster_nozzle",
                "Models/SpaceProps/space_hangar_holo_plinth",
                "Models/SpaceProps/space_mothership_checkpoint_pedestal",
                "Models/SpaceProps/space_sanctum_platform",
                "Models/SpaceProps/space_sanctum_altar",
                "Models/SpaceProps/space_sanctum_crystal_pillar",
                "Models/SpaceProps/space_sanctum_guardian",
                "Models/SpaceProps/space_colony_beacon"
            };

            Assert.AreEqual(26, paths.Length);
            for (int i = 0; i < paths.Length; i++)
            {
                string path = paths[i];
                var prefab = Resources.Load<GameObject>(path);
                Assert.IsNotNull(prefab, $"FBX nao encontrado em Resources: {path}");

                var inst = UnityEngine.Object.Instantiate(prefab);
                try
                {
                    var renderers = inst.GetComponentsInChildren<Renderer>(true);
                    Assert.Greater(renderers.Length, 0, $"Modelo sem Renderer: {path}");
                    var combined = renderers[0].bounds;
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        Assert.IsNotNull(renderers[r]);
                        var mf = renderers[r].GetComponent<MeshFilter>();
                        Assert.IsNotNull(mf, $"Renderer sem MeshFilter em {path}");
                        Assert.IsNotNull(mf.sharedMesh, $"Mesh nulo em {path}");
                        Assert.Greater(mf.sharedMesh.vertexCount, 0, $"Mesh vazio em {path}");
                        Assert.IsNotNull(renderers[r].sharedMaterials);
                        Assert.Greater(renderers[r].sharedMaterials.Length, 0, $"Sem materiais em {path}");
                        combined.Encapsulate(renderers[r].bounds);
                    }

                    float maxExtent = Mathf.Max(combined.size.x, Mathf.Max(combined.size.y, combined.size.z));
                    Assert.Less(maxExtent, 24.0f, $"Modelo {path} excedeu o limite VisualGuard de 24m ({combined.size}).");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }
        }

        [Test]
        public void OwnedPresentationControllers_HaveZeroPrimitives_AndUpdatedMotherShipPrompts()
        {
            string scriptsRoot = Path.Combine(Application.dataPath, "Scripts", "Presentation");
            var ownedFiles = new[]
            {
                "OrbitalCombatRenderer.cs",
                "StarMapRenderer.cs",
                "SpaceFlightWorld3DController.ShipUniqueSkills.cs",
                "HangarInteriorRuntimeController.cs",
                "HangarLaunchAndThrusterController.cs",
                "MotherShipInteriorRuntimeController.cs"
            };

            for (int i = 0; i < ownedFiles.Length; i++)
            {
                string fullPath = Path.Combine(scriptsRoot, ownedFiles[i]);
                Assert.IsTrue(File.Exists(fullPath), $"Arquivo esperado nao encontrado: {fullPath}");
                string src = File.ReadAllText(fullPath);
                Assert.IsFalse(src.Contains("CreatePrimitive"), $"{ownedFiles[i]} ainda contem CreatePrimitive!");
                Assert.IsFalse(src.Contains("PrimitiveType"), $"{ownedFiles[i]} ainda contem PrimitiveType!");
            }

            string shipSrc = File.ReadAllText(Path.Combine(scriptsRoot, "MotherShipInteriorRuntimeController.cs"));
            StringAssert.Contains("Forja +0→+17", shipSrc);
            StringAssert.Contains("Forge +0→+17", shipSrc);
            StringAssert.Contains("Escolher Convés: 1 · 2 · 3 · 4 (Hangar 360°)", shipSrc);
            StringAssert.Contains("Choose Deck: 1 · 2 · 3 · 4 (360° Hangar)", shipSrc);
            Assert.IsFalse(shipSrc.Contains("+0→+11"), "Prompt obsoleto +0->+11 ainda presente em MotherShipInteriorRuntimeController.cs.");
            Assert.IsFalse(shipSrc.Contains("(Escolher Convés: 1 · 2 · 3)"), "Prompt obsoleto de 3 conveses ainda presente em MotherShipInteriorRuntimeController.cs.");
        }

        [Test]
        public void Hangar360HoloPlinths_AndMotherShipCheckpoint_PassInteractableVisualGuard()
        {
            var session = new GameSession();
            var camGo = new GameObject("Test_Hangar360_Cam_M4a");
            var cam = camGo.AddComponent<Camera>();
            var hangarGo = new GameObject("Test_Hangar360_M4a");
            HangarInteriorRuntimeController ctrl = null;
            try
            {
                ctrl = hangarGo.AddComponent<HangarInteriorRuntimeController>();
                ctrl.HangarCamera = cam;
                ctrl.InitializeHangarRuntime(session, createHud: false);
                var stations = UnityEngine.Object.FindObjectsByType<HangarInteractableStation>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                Assert.GreaterOrEqual(stations.Length, 5, "Hangar deve criar ao menos 5 estacoes com plinto 3D.");
                var problems = InteractableVisualGuard.AuditScene(hangarGo.scene);
                Assert.AreEqual(0, problems.Count, "InteractableVisualGuard reportou problemas no Hangar 360: " + string.Join("; ", problems));
            }
            finally
            {
                var heroGo = ctrl != null && ctrl.HeroTransform != null ? ctrl.HeroTransform.gameObject : null;
                if (heroGo != null) UnityEngine.Object.DestroyImmediate(heroGo);
                if (hangarGo != null) UnityEngine.Object.DestroyImmediate(hangarGo);
                if (camGo != null) UnityEngine.Object.DestroyImmediate(camGo);
                foreach (string rootName in new[]
                {
                    "hangar_360_interior_Room3D",
                    "Hangar360_LightsAndVfx",
                    "Hangar360_InteractableStations",
                    "Hangar360_HeroActor"
                })
                {
                    var root = GameObject.Find(rootName);
                    if (root != null) UnityEngine.Object.DestroyImmediate(root);
                }
            }

            var shipGo = new GameObject("Test_MotherShip_Checkpoint_M4a");
            try
            {
                var shipCtrl = shipGo.AddComponent<MotherShipInteriorRuntimeController>();
                shipCtrl.EnsureShipCheckpointVisualReady();
                var socket = GameObject.Find("Socket_L2_ShipCheckpoint");
                var model = GameObject.Find(PlanetDiscover.Presentation.ShipAlive.MotherShipAliveFx.CheckpointModelName);
                Assert.IsNotNull(socket, "Socket_L2_ShipCheckpoint deve existir.");
                Assert.IsNotNull(model, "Modelo 3D do checkpoint da Nave-Mae deve existir.");
                Assert.IsTrue(PlanetDiscover.Presentation.ShipAlive.MotherShipAliveFx.TryComputeWorldBounds(model, out Bounds rb));
                Assert.GreaterOrEqual(rb.size.y, 1.70f, $"Altura do checkpoint muito baixa: {rb.size.y}");
                Assert.Less(Mathf.Max(rb.size.x, Mathf.Max(rb.size.y, rb.size.z)), 24.0f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(shipGo);
                var socket = GameObject.Find("Socket_L2_ShipCheckpoint");
                if (socket != null) UnityEngine.Object.DestroyImmediate(socket);
            }
        }

        [Test]
        public void SecretPlanetGalaxySync_NewGameReset_LegacyV6Restore_AndV7Reload_HaveZeroLeakage()
        {
            var repo = new LocalJsonSaveRepository(_tempSaveDir);
            var session = new GameSession();

            Assert.AreEqual(11, session.Galaxy.Planets.Count);
            Assert.IsNull(session.Galaxy.GetPlanet(SecretPlanetBiomeRegistry.SecretPlanetId));

            // 5/5 pedacos sincronizam automaticamente Galaxy.Planets (11 -> 12)
            for (int i = 0; i < 5; i++)
                session.RecordCosmicMapPieceCollected();
            Assert.IsTrue(session.SecretPlanetAetherUnlocked);
            Assert.AreEqual(12, session.Galaxy.Planets.Count);
            Assert.IsNotNull(session.Galaxy.GetPlanet(SecretPlanetBiomeRegistry.SecretPlanetId));

            // Salva v7 (JSON + Slot 1 em disco) e deriva JSON legado v6 sem campos do Contrato #6
            string v7UnlockedJson = repo.SerializeToJson(session);
            Assert.IsTrue(session.SaveToManualSlot(1, "SecretUnlockedSlot1", _tempSaveDir).Ok);

            var cleanSource = new GameSession();
            string v6LegacyJson = System.Text.RegularExpressions.Regex.Replace(repo.SerializeToJson(cleanSource), "\"Version\"\\s*:\\s*\\d+", "\"Version\": 6");
            v6LegacyJson = StripJsonField(v6LegacyJson, "ColonizedExplorationPlanetIds");
            v6LegacyJson = StripJsonField(v6LegacyJson, "CompletedAureaNexoContractIds");
            v6LegacyJson = StripJsonField(v6LegacyJson, "CosmicMapMinigamePiecesCollected");
            v6LegacyJson = StripJsonField(v6LegacyJson, "SecretPlanetAetherUnlocked");
            v6LegacyJson = StripJsonField(v6LegacyJson, "PhaseEnigmaSolvedFlags");

            // 1. ResetCampaignIdentityForNewGame remove planet_secret_aether e reposiciona nave
            session.Galaxy.Ship.CurrentPlanetId = SecretPlanetBiomeRegistry.SecretPlanetId;
            session.ResetCampaignIdentityForNewGame();
            Assert.IsFalse(session.SecretPlanetAetherUnlocked);
            Assert.AreEqual(11, session.Galaxy.Planets.Count);
            Assert.IsNull(session.Galaxy.GetPlanet(SecretPlanetBiomeRegistry.SecretPlanetId));
            Assert.AreEqual("planet_terra_verde", session.Galaxy.Ship.CurrentPlanetId);

            // 2. ConfigureNewGameHero remove planet_secret_aether de sessao previamente desbloqueada
            for (int i = 0; i < 5; i++) session.RecordCosmicMapPieceCollected();
            Assert.AreEqual(12, session.Galaxy.Planets.Count);
            session.Galaxy.Ship.CurrentPlanetId = SecretPlanetBiomeRegistry.SecretPlanetId;
            Assert.IsTrue(session.ConfigureNewGameHero("Aurelio", isFemale: false).Ok);
            Assert.IsFalse(session.SecretPlanetAetherUnlocked);
            Assert.AreEqual(11, session.Galaxy.Planets.Count);
            Assert.IsNull(session.Galaxy.GetPlanet(SecretPlanetBiomeRegistry.SecretPlanetId));
            Assert.AreEqual("planet_terra_verde", session.Galaxy.Ship.CurrentPlanetId);

            // 3. ConfigureNewGameAvatar remove planet_secret_aether de sessao previamente desbloqueada
            for (int i = 0; i < 5; i++) session.RecordCosmicMapPieceCollected();
            Assert.AreEqual(12, session.Galaxy.Planets.Count);
            var avatar = new AvatarCustomizationData
            {
                IsConfigured = true,
                DisplayName = "Lyra",
                GenderArchetype = AvatarGenderArchetype.Female,
                BodyPresetId = AvatarCustomizationData.DefaultBodyPresetFemale
            };
            Assert.IsTrue(session.ConfigureNewGameAvatar(avatar).Ok);
            Assert.AreEqual(11, session.Galaxy.Planets.Count);
            Assert.IsNull(session.Galaxy.GetPlanet(SecretPlanetBiomeRegistry.SecretPlanetId));

            // 4. RestoreCosmicMapMinigameProgress(0, false) remove planet_secret_aether
            for (int i = 0; i < 5; i++) session.RecordCosmicMapPieceCollected();
            Assert.AreEqual(12, session.Galaxy.Planets.Count);
            session.RestoreCosmicMapMinigameProgress(0, false);
            Assert.IsFalse(session.SecretPlanetAetherUnlocked);
            Assert.AreEqual(11, session.Galaxy.Planets.Count);
            Assert.IsNull(session.Galaxy.GetPlanet(SecretPlanetBiomeRegistry.SecretPlanetId));

            // 5. Carga de save legado v6 sobre sessao suja remove planet_secret_aether de Galaxy.Planets
            for (int i = 0; i < 5; i++) session.RecordCosmicMapPieceCollected();
            Assert.AreEqual(12, session.Galaxy.Planets.Count);
            repo.DeserializeFromJson(session, v6LegacyJson);
            Assert.IsFalse(session.SecretPlanetAetherUnlocked);
            Assert.AreEqual(11, session.Galaxy.Planets.Count);
            Assert.IsNull(session.Galaxy.GetPlanet(SecretPlanetBiomeRegistry.SecretPlanetId));

            // 6. Recarga de v7 desbloqueado (JSON e disco Slot 1) restaura planet_secret_aether (Count == 12)
            repo.DeserializeFromJson(session, v7UnlockedJson);
            Assert.IsTrue(session.SecretPlanetAetherUnlocked);
            Assert.AreEqual(5, session.CosmicMapMinigamePiecesCollected);
            Assert.AreEqual(12, session.Galaxy.Planets.Count);
            Assert.IsNotNull(session.Galaxy.GetPlanet(SecretPlanetBiomeRegistry.SecretPlanetId));

            var reloadedFromDisk = new GameSession();
            Assert.IsTrue(reloadedFromDisk.LoadFromManualSlot(1, _tempSaveDir).Ok);
            Assert.IsTrue(reloadedFromDisk.SecretPlanetAetherUnlocked);
            Assert.AreEqual(12, reloadedFromDisk.Galaxy.Planets.Count);
            Assert.IsNotNull(reloadedFromDisk.Galaxy.GetPlanet(SecretPlanetBiomeRegistry.SecretPlanetId));

            // 7. RestoreCosmicMapMinigameProgress(5, true) re-insere planet_secret_aether mesmo se ausente em Galaxy
            reloadedFromDisk.Galaxy.SetSecretPlanetAetherUnlocked(false);
            Assert.AreEqual(11, reloadedFromDisk.Galaxy.Planets.Count);
            reloadedFromDisk.RestoreCosmicMapMinigameProgress(5, true);
            Assert.IsTrue(reloadedFromDisk.SecretPlanetAetherUnlocked);
            Assert.AreEqual(12, reloadedFromDisk.Galaxy.Planets.Count);
            Assert.IsNotNull(reloadedFromDisk.Galaxy.GetPlanet(SecretPlanetBiomeRegistry.SecretPlanetId));
        }

        [Test]
        public void StarMapRenderer_SkipsSecretPlanetInOfficialLoop_AndSpawnsSingleCanonicalPlanet()
        {
            string starMapPath = Path.Combine(Application.dataPath, "Scripts", "Presentation", "StarMapRenderer.cs");
            Assert.IsTrue(File.Exists(starMapPath), $"Arquivo esperado nao encontrado: {starMapPath}");
            string src = File.ReadAllText(starMapPath);

            // Garante que o loop de galaxy.Planets em BuildOrRefresh ignora SecretPlanetBiomeRegistry.SecretPlanetId
            int buildIdx = src.IndexOf("public void BuildOrRefresh(", StringComparison.Ordinal);
            Assert.Greater(buildIdx, 0, "BuildOrRefresh nao encontrado em StarMapRenderer.cs.");
            int loopIdx = src.IndexOf("galaxy.Planets[i]", buildIdx, StringComparison.Ordinal);
            Assert.Greater(loopIdx, buildIdx, "Loop de galaxy.Planets nao encontrado em BuildOrRefresh.");
            int spawnOrbitIdx = src.IndexOf("SpawnOrbitingPlanet(", loopIdx, StringComparison.Ordinal);
            Assert.Greater(spawnOrbitIdx, loopIdx, "SpawnOrbitingPlanet nao encontrado apos leitura de galaxy.Planets[i].");
            string guardSlice = src.Substring(loopIdx, spawnOrbitIdx - loopIdx);
            StringAssert.Contains("SecretPlanetBiomeRegistry.SecretPlanetId", guardSlice);
            StringAssert.Contains("continue;", guardSlice);

            // Verificacao runtime em EditMode: com galaxia desbloqueada (12 planetas), existe APENAS 1 PlanetMarkerTag
            // para planet_secret_aether (o canonico SecretPlanet_Aether_OrbitPivot, sem impostor planet_1.fbx!)
            var hostGo = new GameObject("Test_StarMap_SecretPlanetSingle_M4");
            try
            {
                var session = new GameSession(7742);
                for (int i = 0; i < 5; i++) session.RecordCosmicMapPieceCollected();
                Assert.AreEqual(12, session.Galaxy.Planets.Count);

                var starMap = hostGo.AddComponent<StarMapRenderer>();
                starMap.Initialize(new PixelArtGenerator());
                starMap.SetVisible(true);
                starMap.BuildOrRefresh(session.Galaxy, "planet_terra_verde");

                var p1Root = hostGo.transform.Find("StarMapRoot/Phase1_LocalSolarSystem");
                Assert.IsNotNull(p1Root);
                var markers = p1Root.GetComponentsInChildren<PlanetMarkerTag>(true);
                int secretMarkerCount = 0;
                GameObject secretMarkerGo = null;
                for (int i = 0; i < markers.Length; i++)
                {
                    if (string.Equals(markers[i].PlanetId, SecretPlanetBiomeRegistry.SecretPlanetId, StringComparison.OrdinalIgnoreCase))
                    {
                        secretMarkerCount++;
                        secretMarkerGo = markers[i].gameObject;
                    }
                }

                Assert.AreEqual(1, secretMarkerCount, "StarMapRenderer nao pode gerar impostor duplicado de planet_secret_aether.");
                Assert.IsNotNull(secretMarkerGo);
                Assert.AreEqual("SecretPlanet_Aether_OrbitPivot", secretMarkerGo.name);
                Assert.IsTrue(secretMarkerGo.activeSelf, "Planeta secreto deve iniciar visivel quando desbloqueado na galaxia.");

                // SetSecretPlanetUnlocked(false) oculta completamente o unico objeto do planeta secreto
                starMap.SetSecretPlanetUnlocked(false);
                Assert.IsFalse(secretMarkerGo.activeSelf);

                // Refresh com galaxia bloqueada (ex.: troca de conta / Novo Jogo) mantem planeta secreto oculto
                session.ResetCampaignIdentityForNewGame();
                Assert.AreEqual(11, session.Galaxy.Planets.Count);
                starMap.BuildOrRefresh(session.Galaxy, "planet_terra_verde");
                var p1RootLocked = hostGo.transform.Find("StarMapRoot/Phase1_LocalSolarSystem");
                Assert.IsNotNull(p1RootLocked);
                var secretPivotLocked = p1RootLocked.Find("SecretPlanet_Aether_OrbitPivot");
                Assert.IsNotNull(secretPivotLocked);
                Assert.IsFalse(secretPivotLocked.gameObject.activeSelf, "Galaxia bloqueada nao pode herdar visibilidade do planeta secreto.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        private static void AssertContract6StateMatches(GameSession s)
        {
            Assert.IsTrue(s.IsExplorationPlanetColonized("explore_pyros_iv"));
            Assert.IsTrue(s.IsExplorationPlanetColonized("explore_aetherion_delta"));
            Assert.AreEqual(2, s.ColonizedExplorationPlanetIds.Count);

            Assert.IsTrue(s.IsAureaNexoContractCompleted("contract_aurea_01"));
            Assert.IsTrue(s.IsAureaNexoContractCompleted("contract_aurea_04"));
            Assert.AreEqual(2, s.CompletedAureaNexoContractIds.Count);

            Assert.AreEqual(5, s.CosmicMapMinigamePiecesCollected);
            Assert.IsTrue(s.SecretPlanetAetherUnlocked);

            Assert.IsTrue(s.IsPhaseEnigmaSolved("ferrum_ix_enigma_01"));
            Assert.IsTrue(s.IsPhaseEnigmaSolved("selva_vyr_enigma_01"));
            Assert.IsFalse(s.IsPhaseEnigmaSolved("no_zero_enigma_02"));
            Assert.IsTrue(s.PhaseEnigmaSolvedFlags.ContainsKey("no_zero_enigma_02"));
            Assert.IsFalse(s.PhaseEnigmaSolvedFlags["no_zero_enigma_02"]);
        }

        private static void AssertAllContract6Empty(GameSession s)
        {
            Assert.AreEqual(0, s.ColonizedExplorationPlanetIds.Count);
            Assert.AreEqual(0, s.CompletedAureaNexoContractIds.Count);
            Assert.AreEqual(0, s.CosmicMapMinigamePiecesCollected);
            Assert.IsFalse(s.SecretPlanetAetherUnlocked);
            Assert.AreEqual(0, s.PhaseEnigmaSolvedFlags.Count);
        }

        private static string StripJsonField(string json, string fieldName)
        {
            if (string.IsNullOrEmpty(json)) return json;
            string pattern = ",?\\s*\"" + Regex.Escape(fieldName) + "\"\\s*:\\s*(\\[[\\s\\S]*?\\]|\"[^\"]*\"|true|false|-?\\d+(?:\\.\\d+)?)";
            string stripped = Regex.Replace(json, pattern, string.Empty);
            stripped = Regex.Replace(stripped, "\\{\\s*,", "{");
            stripped = Regex.Replace(stripped, ",\\s*\\}", "}");
            return stripped;
        }
    }
}
