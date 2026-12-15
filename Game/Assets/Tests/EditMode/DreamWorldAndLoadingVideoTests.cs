using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Core.Loading;
using PlanetDiscover.Presentation.Dream;
using PlanetDiscover.Presentation.Loading;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>feat/dream-world: Mundo dos Sonhos (Rest do acampamento) + loading em vídeo para todas as telas + pré-carregamento.</summary>
    public sealed class DreamWorldAndLoadingVideoTests
    {
        [SetUp] public void SetUp() { DreamWorldState.ResetForTests(); }
        [TearDown] public void TearDown() { DreamWorldState.ResetForTests(); }

        // ------------------------------------------------------------ tiers / clipe por cristais
        [TestCase(0, DreamTier.Errante)] [TestCase(1, DreamTier.Errante)] [TestCase(2, DreamTier.Errante)]
        [TestCase(3, DreamTier.Lucido)] [TestCase(5, DreamTier.Lucido)] [TestCase(6, DreamTier.Lucido)]
        [TestCase(7, DreamTier.Pesadelo)] [TestCase(99, DreamTier.Pesadelo)] [TestCase(-3, DreamTier.Errante)]
        public void TierForCrystals_FollowsProgression(int crystals, DreamTier expected)
        {
            Assert.AreEqual(expected, DreamWorldRules.TierForCrystals(crystals));
        }

        [Test]
        public void DreamClip_ChosenByCrystals()
        {
            Assert.AreEqual("dream_errante.mp4", DreamWorldRules.VideoFileForTier(DreamWorldRules.TierForCrystals(2)));
            Assert.AreEqual("dream_lucido.mp4", DreamWorldRules.VideoFileForTier(DreamWorldRules.TierForCrystals(4)));
            Assert.AreEqual("dream_pesadelo.mp4", DreamWorldRules.VideoFileForTier(DreamWorldRules.TierForCrystals(7)));
            Assert.AreEqual("dream_wake.mp4", DreamWorldRules.WakeVideoFile);
            // o loading do sonho só procura o próprio clipe (sem cair no genérico)
            CollectionAssert.AreEqual(new[] { "dream_lucido.mp4" }, LoadingVideoRules.CandidateFiles("dream_lucido", "", DreamWorldRules.SceneName));
        }

        [Test]
        public void Fissures_OnlyAtSixCrystals_CombatOnlyInNightmare()
        {
            for (int c = 0; c <= 7; c++) Assert.AreEqual(c == 6, DreamWorldRules.ShowsNightmareFissures(c), "c=" + c);
            Assert.IsFalse(DreamWorldRules.CombatEnabled(DreamTier.Errante));
            Assert.IsFalse(DreamWorldRules.CombatEnabled(DreamTier.Lucido));
            Assert.IsTrue(DreamWorldRules.CombatEnabled(DreamTier.Pesadelo));
            Assert.IsTrue(DreamWorldRules.RingRevealsBridges(DreamTier.Lucido));
            Assert.IsFalse(DreamWorldRules.RingRevealsBridges(DreamTier.Errante));
        }

        [Test]
        public void CountCollectedCrystals_ParsesFragmentNames_Unique()
        {
            var names = new List<string> { "Fragmento 1/7 — Cristal da Matéria", "Fragmento 3/7 — Cristal Cinético", "Fragmento 1/7 — Cristal da Matéria", "lixo", null };
            Assert.AreEqual(2, DreamWorldRules.CountCollectedCrystals(names));
            Assert.AreEqual(0, DreamWorldRules.CountCollectedCrystals(null));
        }

        // ------------------------------------------------------------ timer 10 s – 1 min
        [Test]
        public void SleepTimer_AlwaysWithin10And60Seconds()
        {
            Assert.AreEqual(10f, DreamWorldRules.RollSleepSeconds(0.0), 1e-4);
            Assert.AreEqual(60f, DreamWorldRules.RollSleepSeconds(1.0), 1e-4);
            Assert.AreEqual(10f, DreamWorldRules.RollSleepSeconds(-5.0), 1e-4);
            Assert.AreEqual(60f, DreamWorldRules.RollSleepSeconds(7.0), 1e-4);
            Assert.That(DreamWorldRules.RollSleepSeconds(double.NaN), Is.InRange(10f, 60f));
            var rng = new System.Random(42);
            for (int i = 0; i < 500; i++) Assert.That(DreamWorldRules.RollSleepSeconds(rng.NextDouble()), Is.InRange(10f, 60f));
        }

        [Test]
        public void DreamEntry_OnlyFifteenPercentChance()
        {
            Assert.AreEqual(0.15, DreamWorldRules.DreamEntryChance, 1e-9);
            Assert.IsTrue(DreamWorldRules.RollDreamEntry(0.0));
            Assert.IsTrue(DreamWorldRules.RollDreamEntry(0.1499));
            Assert.IsFalse(DreamWorldRules.RollDreamEntry(0.15));
            Assert.IsFalse(DreamWorldRules.RollDreamEntry(0.9));
            Assert.IsFalse(DreamWorldRules.RollDreamEntry(double.NaN));
            Assert.IsFalse(DreamWorldRules.RollDreamEntry(-0.1));
            var rng = new System.Random(7); int hits = 0; const int n = 200000;
            for (int i = 0; i < n; i++) if (DreamWorldRules.RollDreamEntry(rng.NextDouble())) hits++;
            Assert.That(hits / (double)n, Is.InRange(0.145, 0.155));
        }

        [Test]
        public void LucidRing_ExtendsSleep_Capped_OnlyInLucid()
        {
            float total = 0f; float rem = 50f;
            for (int i = 0; i < 10; i++) rem = DreamWorldRules.ApplyLucidExtension(DreamTier.Lucido, rem, ref total);
            Assert.AreEqual(10f, total, 1e-4);
            Assert.AreEqual(DreamWorldRules.MaxSleepSeconds, rem, 1e-4, "extensao lucida nao passa de 1 min");
            float t2 = 0f;
            Assert.AreEqual(50f, DreamWorldRules.ApplyLucidExtension(DreamTier.Errante, 50f, ref t2));
            Assert.AreEqual(0f, t2);
        }

        [Test]
        public void WakeWarning_OnlyInLast8Seconds_AndWakesAtZero()
        {
            Assert.AreEqual(0f, DreamWorldRules.WakeWarningAlpha(8.5f, 1f));
            Assert.Greater(DreamWorldRules.WakeWarningAlpha(1f, 0.26f), 0.3f);
            for (float t = 0; t < 3; t += 0.1f) Assert.That(DreamWorldRules.WakeWarningAlpha(2f, t), Is.InRange(0f, 1f));
            Assert.IsFalse(DreamWorldRules.ShouldWake(0.01f));
            Assert.IsTrue(DreamWorldRules.ShouldWake(0f));
        }

        // ------------------------------------------------------------ retorno exato / save
        [Test]
        public void ReturnTicket_KeepsExactScenePositionRotation()
        {
            var t = DreamWorldRules.MakeTicket("Scene_KharDun_CenarioA", "chapter01_khardun_crater", "Socket_Camp_A", 12.345f, -3.5f, 98.76f, 211.5f);
            Assert.IsTrue(t.IsValid);
            DreamWorldState.Begin(t, 4);
            Assert.IsTrue(DreamWorldState.IsDreaming);
            Assert.AreEqual(DreamTier.Lucido, DreamWorldState.Tier);
            var back = DreamWorldState.Ticket;
            Assert.AreEqual("Scene_KharDun_CenarioA", back.SceneName);
            Assert.AreEqual(12.345f, back.X); Assert.AreEqual(-3.5f, back.Y); Assert.AreEqual(98.76f, back.Z); Assert.AreEqual(211.5f, back.YawDegrees);
            DreamWorldState.End();
            Assert.IsFalse(DreamWorldState.IsDreaming);
            Assert.AreEqual(12.345f, DreamWorldState.Ticket.X, "End mantém o ticket para o retorno");
        }

        [Test]
        public void Ticket_FromDreamScene_IsInvalid_SoNoDreamInsideDream()
        {
            var t = DreamWorldRules.MakeTicket(DreamWorldRules.SceneName, "x", "", 0, 0, 0, 0);
            Assert.IsFalse(t.IsValid);
            DreamWorldState.Begin(t, 2);
            Assert.IsFalse(DreamWorldState.IsDreaming);
        }

        [Test]
        public void LoadingASave_ForcesAwake_AndSaveBlockedWhileDreaming()
        {
            int fired = 0;
            DreamWorldState.ForcedAwake += () => fired++;
            DreamWorldState.Begin(DreamWorldRules.MakeTicket("Scene_KharDun_CenarioB", "m", "s", 1, 2, 3, 4), 7);
            Assert.IsTrue(DreamWorldState.IsDreaming);
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pd_dream_save_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new PlanetDiscover.Backend.LocalJsonSaveRepository(dir);
                Assert.IsFalse(repo.Save(new PlanetDiscover.Backend.GameSession(), "dream_test_slot"), "sem save dentro do sonho");
                Assert.IsFalse(System.IO.Directory.Exists(dir) && System.IO.Directory.GetFiles(dir).Length > 0, "nada escrito em disco");
                repo.Load(new PlanetDiscover.Backend.GameSession(), "dream_test_slot"); // carregar um save acorda
            }
            finally { if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true); }
            Assert.IsFalse(DreamWorldState.IsDreaming);
            Assert.AreEqual(1, fired);
            DreamWorldState.ForceAwake();
            Assert.AreEqual(1, fired, "idempotente");
        }

        [Test]
        public void NightmareDeath_WakesWithoutPenalty()
        {
            Assert.IsTrue(DreamWorldRules.DeathWakesWithoutPenalty(DreamTier.Pesadelo));
        }

        [Test]
        public void ChestRewards_ModestInDream_RareInAbyss()
        {
            var e = DreamWorldRules.RollChestReward(DreamTier.Errante, false, 1, 1);
            var a = DreamWorldRules.RollChestReward(DreamTier.Pesadelo, true, 0, 0);
            Assert.LessOrEqual(e.Gold, 40); Assert.IsFalse(e.IsRare);
            Assert.GreaterOrEqual(a.Gold, 150); Assert.IsTrue(a.IsRare);
            Assert.AreEqual(2, a.ItemCount);
            Assert.IsFalse(DreamWorldRules.RollChestReward(DreamTier.Lucido, true, 0, 0).IsRare, "raro só no abismo do Pesadelo");
        }

        // ------------------------------------------------------------ vídeo / fallback
        [Test]
        public void CandidateFiles_FallbackOrder()
        {
            var c = LoadingVideoRules.CandidateFiles("chapter01_khardun_cavern", "Textures/UI/Loading/loading_khardun_cavern", "Scene_KharDun_CenarioB");
            CollectionAssert.AreEqual(new[]
            {
                "loading_chapter01_khardun_cavern.mp4", "loading_khardun_cavern.mp4", "loading_scene_khardun_cenariob.mp4", "loading_default.mp4"
            }, c);
            Assert.AreEqual("loading_khardun_cavern.mp4", LoadingVideoRules.PrimaryFileFor("chapter01_khardun_cavern", "Textures/UI/Loading/loading_khardun_cavern"));
            Assert.AreEqual("dream_pesadelo.mp4", LoadingVideoRules.PrimaryFileFor("dream_pesadelo", null));
        }

        [Test]
        public void ResolveVideo_NoFile_ReturnsNull_ForProceduralFallback()
        {
            Assert.IsNull(LoadingVideoRules.ResolveRelativePath("planet_x", "Textures/UI/Loading/loading_x", "Scene_X", _ => false));
            Assert.IsNull(LoadingVideoRules.ResolveRelativePath("planet_x", null, null, null));
            Assert.AreEqual("Videos/Loading/loading_default.mp4",
                LoadingVideoRules.ResolveRelativePath("planet_x", null, null, rel => rel.EndsWith("loading_default.mp4")));
            Assert.IsNull(LoadingVideoRules.ResolveRelativePath("dream_wake", null, null, rel => rel.EndsWith("loading_default.mp4")),
                "sonho sem arquivo → nebulosa onírica, nunca o genérico");

            var old = LoadingVideoBackdrop.RelativeExists;
            try
            {
                LoadingVideoBackdrop.RelativeExists = _ => false;
                Assert.IsNull(LoadingVideoBackdrop.ResolveVideo("dream_errante", null, "Scene_DreamWorld"));
                Assert.AreEqual(1, LoadingVideoBackdrop.NebulaModeForMap("dream_errante"));
                Assert.AreEqual(3, LoadingVideoBackdrop.NebulaModeForMap("dream_pesadelo"));
                Assert.AreEqual(0, LoadingVideoBackdrop.NebulaModeForMap("chapter01_khardun_crater"));
            }
            finally { LoadingVideoBackdrop.RelativeExists = old; }
        }

        [Test]
        public void ReadyToActivate_NeedsLoadAndMinimumTime_NeverWaitsForVideo()
        {
            Assert.IsFalse(LoadingVideoRules.ReadyToActivate(0.9f, 1f, 3f));
            Assert.IsFalse(LoadingVideoRules.ReadyToActivate(0.5f, 10f, 3f));
            Assert.IsTrue(LoadingVideoRules.ReadyToActivate(0.9f, 3f, 3f));
            float last = 0f;
            for (float t = 0; t < 5f; t += 0.25f)
            {
                float v = LoadingVideoRules.VisualProgress(Mathf.Min(0.9f, t / 2f), t, 3f);
                Assert.GreaterOrEqual(v, last - 1e-5f); Assert.Less(v, 1f); last = v;
            }
        }

        // ------------------------------------------------------------ pré-carregamento
        private static PreloadCandidate C(string scene, float d, bool allow = true, float r = 32f, bool avail = true, string map = null) =>
            new PreloadCandidate { Id = scene + map, SceneName = scene, MapId = map ?? scene, Distance = d, StartRadius = r, Available = avail, Approaching = true, AllowSceneLoad = allow };

        [Test]
        public void Preload_PickBest_NearestAvailableInsideRadius()
        {
            var list = new List<PreloadCandidate> { C("A", 30f), C("B", 10f, avail: false), C("C", 20f), C("D", 50f) };
            Assert.AreEqual(2, ScenePreloadRules.PickBest(list));
            Assert.AreEqual(-1, ScenePreloadRules.PickBest(new List<PreloadCandidate> { C("A", 41f) }));
            Assert.AreEqual(25f, ScenePreloadRules.ClampRadius(5f)); Assert.AreEqual(40f, ScenePreloadRules.ClampRadius(80f));
        }

        [Test]
        public void Preload_VideoOnlyCandidates_DoNotShadowSceneLoads()
        {
            var list = new List<PreloadCandidate> { C("Scene_DreamWorld", 2f, allow: false, r: 14f), C("SceneB", 20f) };
            Assert.AreEqual(0, ScenePreloadRules.PickBest(list));
            Assert.AreEqual(1, ScenePreloadRules.PickBest(list, 1f, true));
        }

        [Test]
        public void Preload_ShouldStart_RespectsDwellBudgetMemoryAndTransition()
        {
            var c = C("SceneB", 20f);
            Assert.IsTrue(ScenePreloadRules.ShouldStartSceneLoad(c, 0.75f, false, true, true, false));
            Assert.IsFalse(ScenePreloadRules.ShouldStartSceneLoad(c, 0.25f, false, true, true, false), "dwell mínimo");
            Assert.IsFalse(ScenePreloadRules.ShouldStartSceneLoad(c, 5f, true, true, true, false), "só 1 cena estacionada");
            Assert.IsFalse(ScenePreloadRules.ShouldStartSceneLoad(c, 5f, false, false, true, false), "frame ruim/combate");
            Assert.IsFalse(ScenePreloadRules.ShouldStartSceneLoad(c, 5f, false, true, false, false), "orçamento de memória");
            Assert.IsFalse(ScenePreloadRules.ShouldStartSceneLoad(c, 5f, false, true, true, true), "transição rodando");
            var passing = c; passing.Approaching = false;
            Assert.IsFalse(ScenePreloadRules.ShouldStartSceneLoad(passing, 0.75f, false, true, true, false), "passando de raspão precisa de mais dwell");
            Assert.IsTrue(ScenePreloadRules.ShouldStartSceneLoad(passing, 1.25f, false, true, true, false));
            var videoOnly = C("Scene_DreamWorld", 2f, allow: false);
            Assert.IsFalse(ScenePreloadRules.ShouldStartSceneLoad(videoOnly, 9f, false, true, true, false));
        }

        [Test]
        public void Preload_FrameBudget_PausesOnHitchOrCombat()
        {
            Assert.IsTrue(ScenePreloadRules.FrameBudgetAllows(16f, 22f, 16.67f, false));
            Assert.IsFalse(ScenePreloadRules.FrameBudgetAllows(16f, 22f, 16.67f, true), "combate pesado");
            Assert.IsFalse(ScenePreloadRules.FrameBudgetAllows(21f, 25f, 16.67f, false), "média acima do alvo");
            Assert.IsFalse(ScenePreloadRules.FrameBudgetAllows(16f, 80f, 16.67f, false), "hitch recente");
            Assert.IsTrue(ScenePreloadRules.WithinMemoryBudget(-1, 100), "sem medição → não bloqueia");
            Assert.IsFalse(ScenePreloadRules.WithinMemoryBudget(50, 100));
        }

        [Test]
        public void Preload_Cancel_StaleWhenHeroWalksAway_AndResolveRequest()
        {
            var near = new List<PreloadCandidate> { C("SceneB", 45f) };   // 45 ≤ 32×1.6
            var far = new List<PreloadCandidate> { C("SceneB", 60f) };
            Assert.IsFalse(ScenePreloadRules.IsStale("SceneB", near));
            Assert.IsTrue(ScenePreloadRules.IsStale("SceneB", far));
            Assert.IsTrue(ScenePreloadRules.IsStale("SceneB", new List<PreloadCandidate>()));
            Assert.IsFalse(ScenePreloadRules.IsStale(null, far));
            Assert.AreEqual(PreloadRequestResolution.LoadFresh, ScenePreloadRules.ResolveRequest(null, "SceneB"));
            Assert.AreEqual(PreloadRequestResolution.UseParked, ScenePreloadRules.ResolveRequest("SceneB", "SceneB"));
            Assert.AreEqual(PreloadRequestResolution.DiscardParkedThenLoad, ScenePreloadRules.ResolveRequest("SceneB", "SceneC"));
        }

        [Test]
        public void Preload_VideosToPrepare_OnlyNextProbable_MaxTwo()
        {
            var list = new List<PreloadCandidate>
            {
                C("A", 50f, map: "ma"), C("B", 5f, map: "mb"), C("C", 30f, map: "mc"), C("D", 200f, map: "md"), C("E", 6f, map: "mb"),
            };
            CollectionAssert.AreEqual(new[] { "mb", "mc" }, ScenePreloadRules.MapIdsToPrepare(list));
        }

        [Test]
        public void FrameTimeWindow_AverageWorstPercentile()
        {
            var w = new FrameTimeWindow(8);
            for (int i = 0; i < 20; i++) w.Push(10f);
            w.Push(40f);
            Assert.AreEqual(8, w.Count);
            Assert.AreEqual(40f, w.WorstMs);
            Assert.AreEqual((7 * 10f + 40f) / 8f, w.AverageMs, 1e-4);
            Assert.AreEqual(40f, w.Percentile(1f), 1e-4);
            w.Clear(); Assert.AreEqual(0, w.Count);
        }

        // ------------------------------------------------------------ teletransportes surreais
        [Test]
        public void SurrealTeleporter_CrossingRules()
        {
            var he = new Vector3(1.5f, 2f, 0.5f);
            // porta solta: frente→trás e trás→frente levam a lugares diferentes
            Assert.IsTrue(SurrealTeleporter.IsValidCrossing(SurrealTeleporter.CrossingRule.FrontToBack, new Vector3(0, 1, 0.3f), new Vector3(0, 1, -0.1f), he));
            Assert.IsFalse(SurrealTeleporter.IsValidCrossing(SurrealTeleporter.CrossingRule.FrontToBack, new Vector3(0, 1, -0.3f), new Vector3(0, 1, 0.1f), he));
            Assert.IsTrue(SurrealTeleporter.IsValidCrossing(SurrealTeleporter.CrossingRule.BackToFront, new Vector3(0, 1, -0.3f), new Vector3(0, 1, 0.1f), he));
            Assert.IsFalse(SurrealTeleporter.IsValidCrossing(SurrealTeleporter.CrossingRule.FrontToBack, new Vector3(3f, 1, 0.3f), new Vector3(3f, 1, -0.1f), he), "contornar pela lateral não teleporta");
            // parede falsa: qualquer entrada
            Assert.IsTrue(SurrealTeleporter.IsValidCrossing(SurrealTeleporter.CrossingRule.AnyEntry, new Vector3(0, 1, 1.2f), new Vector3(0, 1, 0.2f), he));
            Assert.IsFalse(SurrealTeleporter.IsValidCrossing(SurrealTeleporter.CrossingRule.AnyEntry, new Vector3(0, 1, 0.2f), new Vector3(0, 1, 0.1f), he), "já estava dentro");
        }

        [Test]
        public void SurrealTeleporter_Component_WalkAndTalkModes()
        {
            var go = new GameObject("tp"); var dest = new GameObject("dest");
            try
            {
                var tp = go.AddComponent<SurrealTeleporter>();
                tp.Mode = SurrealTeleporter.TriggerMode.OnWalkThrough; tp.Crossing = SurrealTeleporter.CrossingRule.AnyEntry;
                tp.HalfExtents = new Vector3(1.5f, 2f, 0.5f);
                Assert.IsFalse(tp.EvaluateWalk(new Vector3(0, 1, 2), new Vector3(0, 1, 0)), "sem destino não dispara");
                tp.Destination = dest.transform;
                Assert.IsTrue(tp.EvaluateWalk(new Vector3(0, 1, 2), new Vector3(0, 1, 0)));
                tp.StartCooldown();
                Assert.IsFalse(tp.EvaluateWalk(new Vector3(0, 1, 2), new Vector3(0, 1, 0)), "cooldown evita ping-pong");
                tp.Mode = SurrealTeleporter.TriggerMode.OnInteractTalk; tp.InteractRadius = 2.6f;
                Assert.IsTrue(tp.InInteractRange(new Vector3(1f, 0, 1f)));
                Assert.IsFalse(tp.InInteractRange(new Vector3(5f, 0, 0)));
                tp.Enabled = false;
                Assert.IsFalse(tp.InInteractRange(new Vector3(1f, 0, 1f)));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(dest); }
        }

        // ------------------------------------------------------------ mundo procedural
        [Test]
        public void DreamWorld_Builds_WithWiredTeleportersAndRegions()
        {
            var root = new GameObject("DreamTestRoot");
            try
            {
                var w = DreamWorldBuilder.Build(root.transform, DreamTier.Lucido, 4);
                DreamWorldBuilder.WireDestinations(w);
                Assert.GreaterOrEqual(w.RegionAnchors.Count, 6);
                Assert.Greater(w.Teleporters.Count, 4);
                foreach (var tp in w.Teleporters) Assert.IsNotNull(tp.Destination, tp.name + " sem destino");
                Assert.IsTrue(w.Teleporters.Exists(t => t.name == "VaseTp" && t.Mode == SurrealTeleporter.TriggerMode.OnInteractTalk));
                var front = w.Teleporters.Find(t => t.name == "DoorFrontTp"); var back = w.Teleporters.Find(t => t.name == "DoorBackTp");
                Assert.IsNotNull(front); Assert.IsNotNull(back);
                Assert.IsFalse(ReferenceEquals(front.Destination, back.Destination), "porta solta: duas faces, duas regiões");
                Assert.AreEqual("Anchor_Library", front.Destination.name); Assert.AreEqual("Anchor_Cocoon", back.Destination.name);
                Assert.AreEqual(2, w.HiddenBridges.Count);
                Assert.GreaterOrEqual(w.Interactables.FindAll(i => i.T.name.StartsWith("DreamChest_")).Count, 4);
                Assert.Greater(w.FissureObjects.Count, 0);
                Assert.Greater(w.EchoSpawns.Count, 0);
                // ~500×500 m
                var b = new Bounds(Vector3.zero, Vector3.zero);
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
                    if (!r.name.StartsWith("FogLayer_") && r.name != "Shaft") b.Encapsulate(r.bounds); // névoa/god rays são planos de atmosfera
                Assert.That(b.size.x, Is.InRange(300f, 700f)); Assert.That(b.size.z, Is.InRange(300f, 700f));
                // spawn tem chão
                Physics.SyncTransforms();
                Assert.IsTrue(Physics.Raycast(w.HeroSpawn + Vector3.up * 3f, Vector3.down, 10f), "spawn do herói sem chão");
                foreach (var a in w.RegionAnchors) Assert.IsTrue(Physics.Raycast(a.position + Vector3.up * 3f, Vector3.down, 12f), a.name + " sem chão");
            }
            finally { Object.DestroyImmediate(root); DreamMaterials.ReleaseAll(); }
        }

        // ------------------------------------------------------------ passe de arte 2
        [Test]
        public void DreamKit_LoadsBlenderPieces_WithLodsAndYUp()
        {
            DreamBudget.RunSync(DreamKit.Load());
            Assert.IsTrue(DreamKit.Ready, "DreamKit.fbx não carregou");
            foreach (var piece in new[] { "DoorFrame", "DoorLeaf", "WallPanel", "StairStep", "HourglassFrame", "Cocoon", "IslandA", "IslandB", "IslandC",
                                          "IslandA_Roots", "BookCover", "BookPages", "ChestBody", "ChestLid", "Key", "Beam", "AbyssPillar" })
            {
                var m0 = DreamKit.Get(piece + "_LOD0"); var m1 = DreamKit.Get(piece + "_LOD1");
                Assert.IsNotNull(m0, piece + " LOD0"); Assert.IsNotNull(m1, piece + " LOD1");
                Assert.Less(m1.triangles.Length, m0.triangles.Length, piece + ": LOD1 deve ser mais leve");
                Assert.IsTrue(m0.isReadable, piece + " precisa ser legível (MeshCollider/static batching)");
                Assert.AreEqual(m0.vertexCount, m0.colors.Length, piece + ": cor de vértice (cavidade/aresta) ausente");
            }
            var probe = DreamKit.Get("AxisProbe_LOD0").bounds;
            Assert.That(probe.max.y, Is.EqualTo(3.05f).Within(0.1f), "Blender Z deve virar Unity Y: " + DreamKit.DescribeAxes());
            var door = DreamKit.Get("DoorFrame_LOD0").bounds;
            Assert.That(door.size.y, Is.InRange(4.5f, 5.5f)); Assert.That(door.size.x, Is.InRange(2.4f, 2.9f));
            var isle = DreamKit.Get("IslandA_LOD0").bounds;
            Assert.That(isle.max.y, Is.InRange(-0.05f, 0.06f), "topo da ilha em y=0"); Assert.That(isle.min.y, Is.LessThan(-0.9f));
        }

        [Test]
        public void DreamWorld_UsesKit_NoRawPrimitivesForHeroPieces()
        {
            var root = new GameObject("DreamKitRoot");
            try
            {
                var w = DreamWorldBuilder.Build(root.transform, DreamTier.Errante, 1);
                Assert.IsTrue(DreamKit.Ready);
                var names = new HashSet<string>();
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null) names.Add(mf.sharedMesh.name);
                foreach (var n in new[] { "Cube", "Cylinder" })
                    foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                        if (mf.sharedMesh != null && mf.sharedMesh.name == n && mf.GetComponent<MeshRenderer>() != null && mf.GetComponent<MeshRenderer>().enabled)
                            Assert.Fail($"primitivo cru visível: {mf.name} ({n}) em {mf.transform.parent?.name}");
                Assert.IsTrue(root.GetComponentsInChildren<LODGroup>(true).Length > 50, "peças do kit com LODGroup");
                Assert.Greater(w.FogLayers.Count, 2); Assert.Greater(w.GodRays.Count, 6); Assert.IsNotNull(w.Dust);
            }
            finally { Object.DestroyImmediate(root); DreamMaterials.ReleaseAll(); }
        }

        [Test]
        public void DreamWorld_BudgetedBuild_SpreadsAcrossFrames()
        {
            // pré-carrega kit/shaders (no Play isso é LoadAsync); aqui medimos só a montagem fatiada
            DreamBudget.RunSync(DreamKit.Load()); DreamBudget.RunSync(DreamMaterials.LoadShaders());
            var root = new GameObject("DreamBudgetRoot");
            try
            {
                DreamWorld built = null;
                var run = DreamBudget.Run(DreamWorldBuilder.BuildRoutine(root.transform, DreamTier.Pesadelo, 7, w => built = w), 4.0);
                int frames = 0;
                while (run.MoveNext()) { frames++; Assert.Less(frames, 5000); }
                Assert.IsNotNull(built);
                Assert.Greater(DreamBudget.Last.Frames, 5, "montagem deve se espalhar por vários frames");
                Assert.IsTrue(DreamBudget.Synchronous, "fim do Run devolve o modo síncrono");
                Assert.Greater(built.Teleporters.Count, 4);
                TestContext.WriteLine("budget: " + DreamBudget.Last);
            }
            finally { Object.DestroyImmediate(root); DreamMaterials.ReleaseAll(); }
        }

        [Test]
        public void DreamPalette_ValueRangeAndComplementaryAccents()
        {
            float L(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            var e = DreamPalette.Errante(); var l = DreamPalette.Lucido(); var n = DreamPalette.Pesadelo();
            foreach (var p in new[] { e, l, n })
            {
                Assert.Less(L(p.SkyTop), 0.03f, p.Name + ": topo do céu precisa ser quase preto");
                Assert.Less(L(p.Stone), L(p.StoneTop), p.Name + ": meio-tom < topo iluminado");
                Assert.Less(L(p.AmbGround), 0.05f, p.Name + ": chão do ambiente escuro");
            }
            Assert.Greater(e.Stone.b, e.Stone.r); Assert.Greater(e.Edge.r, e.Edge.b);                       // violeta/azul + ouro
            Assert.Greater(l.Stone.g, l.Stone.r); Assert.Greater(l.Stone.b, l.Stone.r);
            Assert.Less(Mathf.Max(l.Edge.r, l.Edge.g, l.Edge.b) - Mathf.Min(l.Edge.r, l.Edge.g, l.Edge.b), 0.6f); // prata (neutro)
            Assert.Greater(n.Stone.r, n.Stone.g); Assert.Less(L(n.Stone), 0.09f);                          // carmesim escuro/preto (meio-tom levantado no passe 2)
            Assert.Greater(n.StoneVein.g, n.StoneVein.r, "Pesadelo: acento verde-doentio");
            Assert.Less(n.SkyHorizon.r, 0.25f, "Pesadelo: horizonte não lava a tela de vermelho");
            Assert.Less(n.Fog.r, 0.08f);
        }

        [Test]
        public void DreamAssetSlots_FallBackToPlaceholders_AndResolveTierFirst()
        {
            DreamAssetSlots.Reset();
            DreamBudget.RunSync(DreamAssetSlots.Preload(DreamTier.Pesadelo));
            var ph = new Material(Shader.Find("Hidden/InternalErrorShader"));
            try
            {
                // sem arte do Mayke no repo: tudo cai no placeholder
                Assert.AreSame(ph, DreamAssetSlots.Mat("Isle", ph));
                Assert.IsNull(DreamAssetSlots.Model("IslandA"));
                Assert.IsNull(DreamAssetSlots.Prop("OrbitStone_3"));
                Assert.IsNull(DreamAssetSlots.Sky());
                var c = new List<string>(DreamAssetSlots.Candidates("Models", "Cocoon", DreamTier.Lucido));
                Assert.AreEqual("DreamAssets/Models/Lucido/Cocoon", c[0], "variante da fase vence");
                Assert.AreEqual("DreamAssets/Models/Cocoon", c[1]);
                // todo slot de modelo tem placeholder no kit
                DreamBudget.RunSync(DreamKit.Load());
                foreach (var slot in DreamAssetSlots.ModelSlots) Assert.IsTrue(DreamKit.Has(slot), "placeholder ausente: " + slot);
                // o mundo continua montando com o registro vazio
                var root = new GameObject("SlotsTestRoot");
                try { Assert.IsNotNull(DreamWorldBuilder.Build(root.transform, DreamTier.Errante, 0)); }
                finally { Object.DestroyImmediate(root); DreamMaterials.ReleaseAll(); }
            }
            finally { Object.DestroyImmediate(ph); DreamAssetSlots.Reset(); }
        }

        [Test]
        public void LoadingSceneReadyGate_HoldsUntilReleased()
        {
            var owner = new object();
            Assert.IsFalse(LoadingSceneReadyGate.IsHeld);
            LoadingSceneReadyGate.Hold(owner);
            Assert.IsTrue(LoadingSceneReadyGate.IsHeld);
            LoadingSceneReadyGate.Release(owner, "ok");
            Assert.IsFalse(LoadingSceneReadyGate.IsHeld);
            Assert.AreEqual("ok", LoadingSceneReadyGate.LastReport);
        }

        [Test]
        public void DreamHud_NextGenBarAndStylizedDigits_BuildAndUpdateCleanly()
        {
            Assert.IsNotNull(Resources.Load<UnityEngine.UIElements.StyleSheet>(DreamHud.StyleSheetResourcePath),
                "Stylesheet DreamHud.uss deve existir em Resources/UI/.");

            var host = new GameObject("DreamHudTestHost");
            try
            {
                var hud = DreamHud.Create(host.transform);
                Assert.IsNotNull(hud);

                Assert.DoesNotThrow(() =>
                {
                    hud.SetTier("Sonho Lúcido", new Color(0.28f, 0.90f, 1f));
                    hud.SetWakeLabel("ACORDAR");
                    hud.SetSleep(0.66f, 179f);
                    Assert.AreEqual("02:59", hud.LastFormattedTimer);
                    hud.SetSleep(0.08f, 12f);
                    Assert.AreEqual("00:12", hud.LastFormattedTimer);
                    hud.SetHpVisible(true);
                    hud.SetHp(0.75f);
                    hud.SetRegion("Mar de Espelhos");
                    hud.SetPrompt("[F] Tocar Ampulheta");
                    hud.ShowLine("O tempo dorme aqui.", 3f);
                    hud.Toast("+40 Soberanos", 2f);
                    hud.SetWarning(0.5f);
                    hud.Flash(Color.white, 0.4f);
                });
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void DreamWorld_Spawns50xChests_AndRespawnsFreshOnEveryVisit()
        {
            var root1 = new GameObject("DreamChest50x_Visit1");
            var root2 = new GameObject("DreamChest50x_Visit2");
            try
            {
                var w1 = DreamWorldBuilder.Build(root1.transform, DreamTier.Errante, 1);
                var chests1 = w1.Interactables.FindAll(i => i != null && i.T != null && i.T.name.StartsWith("DreamChest_"));
                Assert.GreaterOrEqual(chests1.Count, 300, "Mundo dos Sonhos deve ter ~50x mais baús (>= 300).");
                foreach (var c in chests1)
                {
                    Assert.IsFalse(c.Consumed, "Todos os baús devem nascer fechados.");
                    Assert.IsNotNull(c.T.GetComponentInChildren<MeshRenderer>(), c.T.name + " precisa de visual 3D renderizável.");
                }

                // Abre vários baús na 1ª visita
                for (int i = 0; i < 20; i++)
                {
                    chests1[i].OnUse?.Invoke();
                    chests1[i].Consumed = true;
                }

                // Ao dormir e entrar de novo (nova construção da cena), TODOS os baús voltam fechados e disponíveis
                var w2 = DreamWorldBuilder.Build(root2.transform, DreamTier.Errante, 1);
                var chests2 = w2.Interactables.FindAll(i => i != null && i.T != null && i.T.name.StartsWith("DreamChest_"));
                Assert.GreaterOrEqual(chests2.Count, 300, "Na nova visita do sono todos os ~350 baús devem voltar.");
                Assert.IsTrue(chests2.TrueForAll(c => !c.Consumed), "Nenhum baú pode permanecer aberto ao voltar dormindo.");
            }
            finally
            {
                Object.DestroyImmediate(root1);
                Object.DestroyImmediate(root2);
                DreamMaterials.ReleaseAll();
            }
        }
    }
}
