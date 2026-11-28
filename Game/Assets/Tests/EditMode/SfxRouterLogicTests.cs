using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Audio;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Rodada final do SFX: clique x abrir painel, investida do Boss, tempo do telegraph, dica de painel, mapeamentos novos.</summary>
    public class SfxRouterLogicTests
    {
        // ---------------- clique que abre painel (item 3)

        [Test]
        public void ClickGate_ClickThenOpenSameFrame_ClickIsSuppressed()
        {
            var g = new SfxClickGate();
            g.NoteClick(false);
            g.NoteOpen(10f);
            Assert.IsFalse(g.TryFlush(10f, out _));
            Assert.IsFalse(g.HasPending);
        }

        [Test]
        public void ClickGate_OpenThenClickSameFrame_ClickIsSuppressed()
        {
            var g = new SfxClickGate();
            g.NoteOpen(10f);
            g.NoteClick(false);
            Assert.IsFalse(g.TryFlush(10f, out _));
        }

        [Test]
        public void ClickGate_ClickWithoutPanel_Plays_AndKeepsTabFlag()
        {
            var g = new SfxClickGate();
            g.NoteClick(true);
            Assert.IsTrue(g.TryFlush(5f, out bool tab));
            Assert.IsTrue(tab);
            Assert.IsFalse(g.TryFlush(5f, out _), "já tocou: nada pendente");
        }

        [Test]
        public void ClickGate_DispatchOneFrameAfterOpen_StillSuppressed()
        {
            var g = new SfxClickGate();
            g.NoteOpen(10f);
            g.NoteClick(false);
            Assert.IsFalse(g.TryFlush(10f + 0.016f, out _));
        }

        [Test]
        public void ClickGate_OpenLongBefore_DoesNotSuppress()
        {
            var g = new SfxClickGate();
            g.NoteOpen(10f);
            g.NoteClick(false);
            Assert.IsTrue(g.TryFlush(10f + SfxClickGate.SuppressSeconds + 0.05f, out _));
        }

        [Test]
        public void ClickGate_SeveralClicksInOneFrame_PlayOnce()
        {
            var g = new SfxClickGate();
            g.NoteClick(false);
            g.NoteClick(false);
            Assert.IsTrue(g.TryFlush(1f, out _));
            Assert.IsFalse(g.TryFlush(1f, out _));
        }

        [Test]
        public void ClickGate_NothingPending_ReturnsFalse()
        {
            var g = new SfxClickGate();
            Assert.IsFalse(g.TryFlush(1f, out _));
        }

        // ---------------- investida do Boss (item 2)

        private static SfxChargeTracker.Result Run(SfxChargeTracker t, float timer, int hp, float now) =>
            t.Tick(true, timer, hp, now);

        [Test]
        public void Charge_HeroLosesHpInStrikeWindow_IsHit()
        {
            var t = new SfxChargeTracker();
            Assert.AreEqual(SfxChargeTracker.Result.None, Run(t, 1.0f, 100, 0.00f));
            Assert.AreEqual(SfxChargeTracker.Result.None, Run(t, 0.5f, 100, 0.50f));
            Assert.AreEqual(SfxChargeTracker.Result.None, Run(t, 0.39f, 100, 0.61f)); // abre a janela
            Assert.AreEqual(SfxChargeTracker.Result.None, Run(t, 0.34f, 80, 0.66f));  // golpe: HP cai
            Assert.AreEqual(SfxChargeTracker.Result.Hit, Run(t, 0.29f, 80, 0.72f));   // ≥ 0,1 s depois da janela
        }

        [Test]
        public void Charge_NoHpLoss_IsMiss()
        {
            var t = new SfxChargeTracker();
            Run(t, 1.0f, 100, 0f);
            Run(t, 0.39f, 100, 0.61f);
            Assert.AreEqual(SfxChargeTracker.Result.Miss, Run(t, 0.28f, 100, 0.72f));
        }

        [Test]
        public void Charge_HpLossBeforeWindow_DoesNotCountAsHit()
        {
            var t = new SfxChargeTracker();
            Run(t, 1.0f, 100, 0f);
            Run(t, 0.8f, 70, 0.2f); // outro monstro bateu antes do golpe do Boss
            Run(t, 0.39f, 70, 0.61f);
            Assert.AreEqual(SfxChargeTracker.Result.Miss, Run(t, 0.28f, 70, 0.72f));
        }

        [Test]
        public void Charge_HpDropsInSameFrameAsWindowOpens_IsHit()
        {
            var t = new SfxChargeTracker();
            Run(t, 1.0f, 100, 0f);
            Run(t, 0.45f, 100, 0.55f);
            Run(t, 0.38f, 60, 0.62f); // a queda chega junto com a abertura da janela
            Assert.AreEqual(SfxChargeTracker.Result.Hit, Run(t, 0.27f, 60, 0.73f));
        }

        [Test]
        public void Charge_ResolvesOnlyOncePerCharge_AndResetsForTheNext()
        {
            var t = new SfxChargeTracker();
            Run(t, 1.0f, 100, 0f);
            Run(t, 0.39f, 100, 0.61f);
            Assert.AreEqual(SfxChargeTracker.Result.Miss, Run(t, 0.28f, 100, 0.72f));
            Assert.AreEqual(SfxChargeTracker.Result.None, Run(t, 0.1f, 100, 0.9f));
            Assert.AreEqual(SfxChargeTracker.Result.None, t.Tick(false, 0f, 100, 1.0f));
            Run(t, 1.0f, 100, 5f);
            Run(t, 0.39f, 100, 5.61f);
            Run(t, 0.34f, 50, 5.66f);
            Assert.AreEqual(SfxChargeTracker.Result.Hit, Run(t, 0.29f, 50, 5.72f));
        }

        [Test]
        public void Charge_InterruptedBeforeWindow_NeverResolves()
        {
            var t = new SfxChargeTracker();
            Run(t, 1.0f, 100, 0f);
            Assert.AreEqual(SfxChargeTracker.Result.None, t.Tick(false, 0f, 100, 0.3f)); // Boss morreu / outro movimento
        }

        [Test]
        public void BossMoveRef_HitReact_IsTheOnlyCrabHitTrigger()
        {
            Assert.AreEqual("boss/crab_hit", SfxSkillResolver.BossMoveRef(CrabBossMoveKind.HitReact));
            Assert.IsNull(SfxSkillResolver.BossMoveRef(CrabBossMoveKind.Idle));
        }

        // ---------------- telegraph (item 5)

        [Test]
        public void Telegraph_ImpactWithinOneSecond_PlaysOnCast()
        {
            Assert.AreEqual(0f, SfxTelegraphRules.DelayFromCast(0.34f), 1e-5f);
            Assert.AreEqual(0f, SfxTelegraphRules.DelayFromCast(1.0f), 1e-5f);
            Assert.AreEqual(0f, SfxTelegraphRules.DelayFromCast(0f), 1e-5f, "tempo desconhecido: no cast");
            Assert.AreEqual(0f, SfxTelegraphRules.DelayFromCast(-1f), 1e-5f);
        }

        [Test]
        public void Telegraph_LateImpact_PlaysOneSecondBefore()
        {
            Assert.AreEqual(0.5f, SfxTelegraphRules.DelayFromCast(1.5f), 1e-5f);
            Assert.AreEqual(2.0f, SfxTelegraphRules.DelayFromCast(3.0f), 1e-5f);
        }

        // ---------------- dica de painel / inventário (item 6)

        [Test]
        public void PanelHint_SameFrameOpen_ReplacesEmptyName()
        {
            Assert.AreEqual("inventory", SfxBus.ResolvePanelName("", true, SfxBus.InventoryPanelHint, 7, 7));
        }

        [Test]
        public void PanelHint_OtherFrame_Close_OrNoHint_KeepsOriginalName()
        {
            Assert.AreEqual("x", SfxBus.ResolvePanelName("x", true, "inventory", 7, 8), "dica velha");
            Assert.AreEqual("x", SfxBus.ResolvePanelName("x", false, "inventory", 7, 7), "fechar não usa a dica");
            Assert.AreEqual("x", SfxBus.ResolvePanelName("x", true, null, 7, 7));
            Assert.AreEqual(string.Empty, SfxBus.ResolvePanelName(null, true, null, -1, 0));
        }

        [Test]
        public void PanelHint_RaisePanel_DeliversInventoryNameOnce()
        {
            string got = null; int calls = 0;
            void H(string n, bool o) { got = n; calls++; }
            SfxBus.PanelChanged += H;
            try
            {
                SfxBus.HintNextPanel(SfxBus.InventoryPanelHint);
                SfxBus.RaisePanel("", true);
                Assert.AreEqual("inventory", got);
                SfxBus.RaisePanel("", true); // dica consumida
                Assert.AreEqual("", got);
                Assert.AreEqual(2, calls);
            }
            finally { SfxBus.PanelChanged -= H; }
        }

        // ---------------- arquivos usados pelo router

        [TestCase("status/immune")]
        [TestCase("ui/inventory_open")]
        [TestCase("boss/crab_hit")]
        [TestCase("boss/crab_charge_impact")]
        [TestCase("skills/ground_incoming")]
        [TestCase("skills/telegraph_loop")]
        [TestCase("hero/footstep_metal")]
        [TestCase("world/campfire_loop")]
        [TestCase("world/checkpoint_hum_loop")]
        public void ClipsUsedByTheFinalRound_Exist(string reference)
        {
            Assert.IsTrue(SfxRef.TrySplit(reference, out var f, out var n) && SfxLibrary.Exists(f, n), reference);
        }

        // ---------------- sockets do mundo (camp/checkpoint)

        [TestCase("Socket_Camp_Hearth", "campfire_loop")]
        [TestCase("Socket_Camp_Shelter", "campfire_loop")]
        [TestCase("Socket_Checkpoint_B", "checkpoint_hum_loop")]
        [TestCase("Socket_Checkpoint_BossEntry", "checkpoint_hum_loop")]
        public void WorldSocket_KnownPrefixes_MapToLoop(string name, string loop)
        {
            Assert.AreEqual(loop, SfxWorldSocketRules.LoopName(name));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("Camp_Hearth")]
        [TestCase("Socket_Camp")] // sem o "_" depois de Camp
        [TestCase("Socket_Chest_01")]
        [TestCase("Socket_Encounter_A")]
        public void WorldSocket_OtherNames_HaveNoLoop(string name)
        {
            Assert.IsNull(SfxWorldSocketRules.LoopName(name));
        }

        // ---------------- janela de retry do Find da cena (InitializeRuntime)

        [Test]
        public void BindRetry_TriesImmediatelyAfterSceneEvent()
        {
            var r = new SfxSceneBindRetry();
            Assert.IsFalse(r.ShouldTry(0f));
            r.NoteSceneEvent(5f);
            Assert.IsTrue(r.IsPending);
            Assert.IsTrue(r.ShouldTry(5f));
        }

        [Test]
        public void BindRetry_Miss_DoesNotClearPending_RetriesOncePerSecond()
        {
            var r = new SfxSceneBindRetry();
            r.NoteSceneEvent(0f);
            Assert.IsTrue(r.ShouldTry(0f));
            r.NoteMiss(0f);
            Assert.IsTrue(r.IsPending, "Find vazio não baixa a pendência");
            Assert.IsFalse(r.ShouldTry(0.99f), "não tenta de novo no mesmo segundo");
            Assert.IsTrue(r.ShouldTry(1f));
            r.NoteMiss(1f);
            Assert.IsFalse(r.ShouldTry(1.5f));
            Assert.IsTrue(r.ShouldTry(2f));
        }

        [Test]
        public void BindRetry_Bound_StopsUntilNextEvent()
        {
            var r = new SfxSceneBindRetry();
            r.NoteSceneEvent(0f);
            Assert.IsTrue(r.ShouldTry(0f));
            r.NoteBound();
            Assert.IsFalse(r.IsPending);
            Assert.IsFalse(r.ShouldTry(1f));
            Assert.IsFalse(r.ShouldTry(11f));
        }

        [Test]
        public void BindRetry_GivesUpAfterTenSeconds_LastTryAtTheWindowEdge()
        {
            var r = new SfxSceneBindRetry();
            r.NoteSceneEvent(0f);
            r.NoteMiss(0f);
            Assert.IsTrue(r.ShouldTry(SfxSceneBindRetry.WindowSeconds), "ainda tenta no marco de 10 s");
            r.NoteMiss(SfxSceneBindRetry.WindowSeconds);
            Assert.IsFalse(r.IsPending);
            Assert.IsFalse(r.ShouldTry(SfxSceneBindRetry.WindowSeconds + 0.01f));
            Assert.IsFalse(r.ShouldTry(20f));
        }

        [Test]
        public void BindRetry_ExpiresIfNobodyTriesPastTheWindow()
        {
            var r = new SfxSceneBindRetry();
            r.NoteSceneEvent(0f);
            Assert.IsFalse(r.ShouldTry(SfxSceneBindRetry.WindowSeconds + 0.01f));
            Assert.IsFalse(r.IsPending);
        }

        [Test]
        public void BindRetry_NewSceneEvent_ResetsTheWindow()
        {
            var r = new SfxSceneBindRetry();
            r.NoteSceneEvent(0f);
            r.NoteMiss(0f);
            r.NoteMiss(SfxSceneBindRetry.WindowSeconds); // desistiu
            Assert.IsFalse(r.IsPending);
            r.NoteSceneEvent(20f); // evento novo reabre
            Assert.IsTrue(r.ShouldTry(20f));
            r.NoteMiss(20f);
            Assert.IsTrue(r.IsPending);
            Assert.IsTrue(r.ShouldTry(21f));
            Assert.IsTrue(r.ShouldTry(20f + SfxSceneBindRetry.WindowSeconds));
            r.NoteMiss(20f + SfxSceneBindRetry.WindowSeconds);
            Assert.IsFalse(r.IsPending);
        }

        [Test]
        public void BindRetry_EventMidWindow_RestartsFromNow()
        {
            var r = new SfxSceneBindRetry();
            r.NoteSceneEvent(0f);
            r.NoteMiss(0f);
            r.NoteSceneEvent(3f); // reabre no meio
            Assert.IsTrue(r.ShouldTry(3f), "Find imediato de novo");
            r.NoteMiss(3f);
            Assert.IsFalse(r.ShouldTry(3.5f));
            Assert.IsTrue(r.ShouldTry(4f));
            // a janela nova vai até 13 s, não até 10
            Assert.IsTrue(r.ShouldTry(3f + SfxSceneBindRetry.WindowSeconds));
        }
    }
}
