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

        // ------------------------------------------------------------ timer 20 s – 5 min
        [Test]
        public void SleepTimer_AlwaysWithin20And300Seconds()
        {
            Assert.AreEqual(20f, DreamWorldRules.RollSleepSeconds(0.0), 1e-4);
            Assert.AreEqual(300f, DreamWorldRules.RollSleepSeconds(1.0), 1e-4);
            Assert.AreEqual(20f, DreamWorldRules.RollSleepSeconds(-5.0), 1e-4);
            Assert.AreEqual(300f, DreamWorldRules.RollSleepSeconds(7.0), 1e-4);
            Assert.That(DreamWorldRules.RollSleepSeconds(double.NaN), Is.InRange(20f, 300f));
            var rng = new System.Random(42);
            for (int i = 0; i < 500; i++) Assert.That(DreamWorldRules.RollSleepSeconds(rng.NextDouble()), Is.InRange(20f, 300f));
        }

        [Test]
        public void LucidRing_ExtendsSleep_Capped_OnlyInLucid()
        {
            float total = 0f; float rem = 50f;
            for (int i = 0; i < 10; i++) rem = DreamWorldRules.ApplyLucidExtension(DreamTier.Lucido, rem, ref total);
            Assert.AreEqual(DreamWorldRules.LucidMaxTotalExtensionSeconds, total, 1e-4);
            Assert.AreEqual(50f + DreamWorldRules.LucidMaxTotalExtensionSeconds, rem, 1e-4);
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
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>()) b.Encapsulate(r.bounds);
                Assert.That(b.size.x, Is.InRange(300f, 700f)); Assert.That(b.size.z, Is.InRange(300f, 700f));
                // spawn tem chão
                Physics.SyncTransforms();
                Assert.IsTrue(Physics.Raycast(w.HeroSpawn + Vector3.up * 3f, Vector3.down, 10f), "spawn do herói sem chão");
                foreach (var a in w.RegionAnchors) Assert.IsTrue(Physics.Raycast(a.position + Vector3.up * 3f, Vector3.down, 12f), a.name + " sem chão");
            }
            finally { Object.DestroyImmediate(root); DreamMaterials.ReleaseAll(); }
        }
    }
}
