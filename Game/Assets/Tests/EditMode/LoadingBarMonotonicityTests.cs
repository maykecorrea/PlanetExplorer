using System;
using NUnit.Framework;
using PlanetDiscover.Core.Loading;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes de regressão da barra de progresso de loading (Print 10):
    /// garante monotonicidade estrita (0% -> 100%, nunca volta para trás) em todas as fases:
    /// multi-stage loads (preload + troca aditiva + LoadingSceneReadyGate com Progress=0),
    /// reinício limpo entre trocas de cena, hitches de frame na ativação e async progress rápido/lento.
    /// </summary>
    public sealed class LoadingBarMonotonicityTests
    {
        [Test]
        public void AsyncStageBands_AreContiguousStrictlyAscendingAndCoverZeroToOne()
        {
            var stages = (AsyncSceneLoadingStage[])Enum.GetValues(typeof(AsyncSceneLoadingStage));
            Assert.GreaterOrEqual(stages.Length, 7);

            float prevEnd = 0f;
            for (int i = 0; i < stages.Length; i++)
            {
                var band = LoadingProgressTracker.GetAsyncStageBand(stages[i]);
                Assert.AreEqual(prevEnd, band.Start, 1e-6f, $"Faixa {stages[i]} deve começar exatamente onde a anterior terminou.");
                Assert.Greater(band.End, band.Start, $"Faixa {stages[i]} precisa ter largura positiva.");
                prevEnd = band.End;
            }
            Assert.AreEqual(1f, prevEnd, 1e-6f, "Última faixa deve encerrar em 100% (1.0f).");
        }

        [Test]
        public void InSceneStageBands_AreContiguousStrictlyAscendingAndCoverZeroToOne()
        {
            var stages = (InSceneMapLoadingStage[])Enum.GetValues(typeof(InSceneMapLoadingStage));
            Assert.GreaterOrEqual(stages.Length, 4);

            float prevEnd = 0f;
            for (int i = 0; i < stages.Length; i++)
            {
                var band = LoadingProgressTracker.GetInSceneStageBand(stages[i]);
                Assert.AreEqual(prevEnd, band.Start, 1e-6f, $"Faixa interna {stages[i]} deve ser contígua.");
                Assert.Greater(band.End, band.Start, $"Faixa interna {stages[i]} precisa ter largura positiva.");
                prevEnd = band.End;
            }
            Assert.AreEqual(1f, prevEnd, 1e-6f, "Última faixa interna deve encerrar em 100% (1.0f).");
        }

        [Test]
        public void AsyncTransition_MultiStageWithReadyGateAtZero_NeverDecreases()
        {
            var tracker = new LoadingProgressTracker();
            tracker.Reset();
            float prev = 0f;

            void AssertMonotonic(float current, string context)
            {
                Assert.GreaterOrEqual(current, prev, $"Regressão de barra em {context}: {prev:0.0000} -> {current:0.0000}");
                Assert.LessOrEqual(current, 1f + 1e-6f, $"Progresso passou de 100% em {context}");
                prev = current;
            }

            // 1. Prepare (show frames)
            AssertMonotonic(tracker.ReportAndSnap(LoadingProgressTracker.GetAsyncStageBand(AsyncSceneLoadingStage.Prepare).Map(0.45f)), "Prepare.1");
            AssertMonotonic(tracker.ReportAndSnap(LoadingProgressTracker.GetAsyncStageBand(AsyncSceneLoadingStage.Prepare).Map(1.0f)), "Prepare.2");

            // 2. SceneLoad (3.0s com op.progress 0 -> 0.9)
            for (int f = 1; f <= 180; f++)
            {
                float t = f / 60f;
                float opProg = Math.Min(0.9f, (t / 2.2f) * 0.9f);
                float frac = LoadingProgressTracker.EvaluateAsyncLoadFraction(opProg, t, 3.0f, warmupDone: f >= 140);
                tracker.ReportAsyncStage(AsyncSceneLoadingStage.SceneLoad, frac);
                AssertMonotonic(tracker.AdvanceDisplay(1f / 60f), $"SceneLoad.f{f}");
            }
            tracker.ReportAsyncStage(AsyncSceneLoadingStage.SceneLoad, 1f);
            AssertMonotonic(tracker.AdvanceDisplay(1f / 60f), "SceneLoad.done");

            // 3. DeactivateOld + ActivateScene + UnloadOld
            for (int f = 1; f <= 12; f++)
            {
                tracker.ReportAsyncStage(AsyncSceneLoadingStage.DeactivateOld, LoadingProgressTracker.EvaluateAsymptoticStageFraction(f * 0.02f, 0.35f));
                AssertMonotonic(tracker.AdvanceDisplay(0.02f), $"DeactivateOld.f{f}");
            }
            tracker.ReportAsyncStage(AsyncSceneLoadingStage.DeactivateOld, 1f);
            AssertMonotonic(tracker.AdvanceDisplay(0.02f), "DeactivateOld.done");

            for (int f = 1; f <= 10; f++)
            {
                tracker.ReportAsyncStage(AsyncSceneLoadingStage.ActivateScene, LoadingProgressTracker.EvaluateAsymptoticStageFraction(f * 0.03f, 0.45f));
                AssertMonotonic(tracker.AdvanceDisplay(0.03f), $"ActivateScene.f{f}");
            }
            tracker.ReportAsyncStage(AsyncSceneLoadingStage.ActivateScene, 1f);
            AssertMonotonic(tracker.AdvanceDisplay(0.02f), "ActivateScene.done");

            for (int f = 1; f <= 8; f++)
            {
                tracker.ReportAsyncStage(AsyncSceneLoadingStage.UnloadOld, LoadingProgressTracker.EvaluateAsymptoticStageFraction(f * 0.02f, 0.35f));
                AssertMonotonic(tracker.AdvanceDisplay(0.02f), $"UnloadOld.f{f}");
            }
            tracker.ReportAsyncStage(AsyncSceneLoadingStage.UnloadOld, 1f);
            AssertMonotonic(tracker.AdvanceDisplay(0.05f), "UnloadOld.done");

            // 4. WorldReadyGate: simula bug clássico onde Khar-Dûn/Sonho segura o portão com Progress=0
            // e até reinicia Progress=0 no meio da montagem (2º holder).
            float beforeGate = tracker.DisplayedProgress;
            for (int f = 1; f <= 180; f++)
            {
                float gateElapsed = f / 60f;
                float reportedGate = (f > 60 && f < 90) ? 0.5f : 0f; // simula reset de Progress para 0
                float gateFrac = LoadingProgressTracker.EvaluateGateStageFraction(reportedGate, gateElapsed, 1.8f);
                tracker.ReportAsyncStage(AsyncSceneLoadingStage.WorldReadyGate, gateFrac);
                AssertMonotonic(tracker.AdvanceDisplay(1f / 60f, 1.4f), $"WorldReadyGate.f{f}");
            }
            Assert.Greater(tracker.DisplayedProgress, beforeGate, "Barra deve continuar avançando suavemente no portão mesmo com Progress=0.");
            Assert.Less(tracker.DisplayedProgress, 1f, "Barra não deve atingir 100% antes da etapa Finalize.");

            // 5. Finalize -> glide suave até 100%
            tracker.ReportAsyncStage(AsyncSceneLoadingStage.WorldReadyGate, 1f);
            float finishSpeed = LoadingProgressTracker.ComputeFinishGlideSpeed(1f - tracker.DisplayedProgress);
            tracker.ReportAsyncStage(AsyncSceneLoadingStage.Finalize, 1f);
            int guard = 0;
            while (tracker.DisplayedProgress < 0.999f && guard++ < 60)
            {
                AssertMonotonic(tracker.AdvanceDisplay(1f / 60f, finishSpeed), $"Finalize.f{guard}");
            }
            AssertMonotonic(tracker.Complete(), "Complete");
            Assert.AreEqual(1f, tracker.DisplayedProgress, 1e-6f);
            Assert.IsTrue(tracker.IsCompleted);
        }

        [Test]
        public void AsyncTransition_ActivateSceneWithHitchThenFastFrames_NeverDropsBackwards()
        {
            // Regressão direta do Bug #2: antes, "shown" não era atualizado no loop de activate,
            // fazendo 1 frame com hitch (dt grande) saltar alto e o frame seguinte (dt pequeno) despencar.
            var tracker = new LoadingProgressTracker();
            tracker.Reset();
            tracker.ReportAndSnap(0.72f);

            tracker.ReportAsyncStage(AsyncSceneLoadingStage.ActivateScene, 0.95f);
            float afterHitchFrame = tracker.AdvanceDisplay(0.45f, 1.6f); // frame pesado de ativação
            float afterFastFrame1 = tracker.AdvanceDisplay(0.008f, 1.6f); // frame rápido logo em seguida
            float afterFastFrame2 = tracker.AdvanceDisplay(0.016f, 1.6f);

            Assert.GreaterOrEqual(afterFastFrame1, afterHitchFrame, "Frame rápido após hitch de ativação não pode diminuir a barra.");
            Assert.GreaterOrEqual(afterFastFrame2, afterFastFrame1);
        }

        [Test]
        public void InSceneTransition_PreloaderReaches100PercentPronto_ThenRebuildRuns_NeverDecreasesOrShowsPrematureReady()
        {
            // Regressão direta do Bug #3: PartyAssetPreloader chamava onProgress(1.0f, "Pronto!")
            // e logo depois MapTransitionLoadingController chamava UpdateProgress(0.96f, "Construindo cenário...").
            var tracker = new LoadingProgressTracker();
            tracker.Reset();
            float prev = 0f;

            void Check(float v, string ctx)
            {
                Assert.GreaterOrEqual(v, prev, $"Regressão em {ctx}: {prev:0.0000} -> {v:0.0000}");
                prev = v;
            }

            Check(tracker.ReportAndSnap(LoadingProgressTracker.GetInSceneStageBand(InSceneMapLoadingStage.Prepare).Map(0.65f)), "Prepare");

            // Simula sequência real de callbacks de PartyAssetPreloader.PreloadPartyAndMapAsync
            (float pct, string msg)[] preloaderEvents =
            {
                (0.08f, "Liberando memória de personagens e mapas fora de uso..."),
                (0.30f, "Pré-carregando Party (1/4)..."),
                (0.55f, "Pré-carregando Party (2/4)..."),
                (0.78f, "Pré-carregando Party (3/4)..."),
                (0.90f, "Pré-carregando Party (4/4)..."),
                (0.95f, "Aquecendo shaders & efeitos da Party ativa..."),
                (1.00f, "Pronto!")
            };

            foreach (var ev in preloaderEvents)
            {
                string sanitized = LoadingProgressTracker.SanitizePreloaderStageMessage(ev.pct, ev.msg, "Finalizando setor...");
                Assert.AreNotEqual("Pronto!", sanitized, "Preloader nunca deve exibir 'Pronto!' antes de reconstruir a cena.");
                Assert.AreNotEqual("Ready!", sanitized, "Preloader nunca deve exibir 'Ready!' antes de reconstruir a cena.");

                tracker.ReportInSceneStage(InSceneMapLoadingStage.AssetPreload, ev.pct);
                Check(tracker.AdvanceDisplay(0.05f, 2.2f), $"Preload({ev.pct:0.00})");
            }

            Assert.LessOrEqual(tracker.DisplayedProgress, 0.84f + 1e-5f, "Preloader deve permanecer dentro da faixa AssetPreload [0.08..0.84].");

            // Agora roda SceneRebuild (equivalente ao antigo UpdateProgress(0.96f) pós-preloader)
            tracker.ReportInSceneStage(InSceneMapLoadingStage.SceneRebuild, 0.35f);
            Check(tracker.AdvanceDisplay(0.05f, 2.2f), "SceneRebuild.start");
            tracker.ReportInSceneStage(InSceneMapLoadingStage.SceneRebuild, 1.0f);
            Check(tracker.AdvanceDisplay(0.05f, 2.2f), "SceneRebuild.done");

            // Finalize até 100%
            tracker.ReportInSceneStage(InSceneMapLoadingStage.Finalize, 1.0f);
            float speed = LoadingProgressTracker.ComputeFinishGlideSpeed(1f - tracker.DisplayedProgress);
            for (int i = 0; i < 30 && tracker.DisplayedProgress < 0.999f; i++)
                Check(tracker.AdvanceDisplay(1f / 60f, speed), $"Finalize.{i}");

            Check(tracker.Complete(), "Complete");
            Assert.AreEqual(1f, tracker.DisplayedProgress, 1e-6f);
        }

        [Test]
        public void AsyncTransition_FastPreParkedScene_AdvancesSmoothlyAndMonotonically()
        {
            // Cena parqueada (op.progress já inicia em 0.90f desde t = 0) com tempo mínimo de 3.0s
            var tracker = new LoadingProgressTracker();
            tracker.Reset();
            float prev = tracker.ReportAndSnap(0.10f);

            for (int f = 1; f <= 210; f++)
            {
                float t = f / 60f;
                bool warmupDone = f >= 195; // warmup termina 0.25s depois dos 3.0s mínimos
                float warmWait = t > 3.0f ? (t - 3.0f) : 0f;
                float frac = LoadingProgressTracker.EvaluateAsyncLoadFraction(0.9f, t, 3.0f, warmupDone, warmWait, 3.0f);
                tracker.ReportAsyncStage(AsyncSceneLoadingStage.SceneLoad, frac);
                float cur = tracker.AdvanceDisplay(1f / 60f, 1.6f);
                Assert.GreaterOrEqual(cur, prev, $"Queda com cena parqueada no frame {f}");
                prev = cur;
            }

            Assert.Greater(tracker.DisplayedProgress, 0.65f, "Cena parqueada deve preencher suavemente até o topo da faixa SceneLoad.");
            Assert.LessOrEqual(tracker.DisplayedProgress, 0.72f + 1e-5f);
        }

        [Test]
        public void AsyncTransition_SlowLoadingScene_WithProgressGlitches_RemainsStrictlyMonotonic()
        {
            // Carregamento lento (9s > 3s de vídeo) + flutuações/quedas espúrias em op.progress
            var tracker = new LoadingProgressTracker();
            tracker.Reset();
            float prev = tracker.ReportAndSnap(0.14f);

            for (int f = 1; f <= 540; f++)
            {
                float t = f / 60f;
                float opProg = (t / 9.0f) * 0.9f;
                if (f == 180 || f == 320) opProg *= 0.45f; // simula queda espúria de progresso
                float frac = LoadingProgressTracker.EvaluateAsyncLoadFraction(opProg, t, 3.0f, warmupDone: true);
                tracker.ReportAsyncStage(AsyncSceneLoadingStage.SceneLoad, frac);
                float cur = tracker.AdvanceDisplay(1f / 60f, 1.6f);
                Assert.GreaterOrEqual(cur, prev, $"Queda em load lento no frame {f}");
                prev = cur;
            }

            Assert.AreEqual(0.72f, tracker.TargetProgress, 1e-4f);
            Assert.Greater(tracker.DisplayedProgress, 0.68f);
        }

        [Test]
        public void AsyncTransition_DiscardParkedThenFreshLoadReset_NeverDecreases()
        {
            // Descarta cena parqueada errada em Prepare [0.10..0.14] e inicia novo LoadSceneAsync com op.progress = 0
            var tracker = new LoadingProgressTracker();
            tracker.Reset();
            float prev = tracker.ReportAndSnap(0.10f);

            for (int f = 1; f <= 40; f++)
            {
                float discardFrac = 0.72f + 0.26f * LoadingProgressTracker.EvaluateAsymptoticStageFraction(f * 0.05f, 0.6f, 0.95f);
                tracker.ReportAsyncStage(AsyncSceneLoadingStage.Prepare, discardFrac);
                float cur = tracker.AdvanceDisplay(0.05f, 1.6f);
                Assert.GreaterOrEqual(cur, prev, $"Queda durante DiscardParked frame {f}");
                prev = cur;
            }
            tracker.ReportAsyncStage(AsyncSceneLoadingStage.Prepare, 1.0f);
            prev = tracker.AdvanceDisplay(0.05f, 1.8f);

            // Novo LoadSceneAsync começa em op.progress = 0.0f após 2s de descarte
            for (int f = 0; f <= 60; f++)
            {
                float opProg = (f / 60f) * 0.9f;
                float frac = LoadingProgressTracker.EvaluateAsyncLoadFraction(opProg, 2.0f + f / 60f, 3.0f, warmupDone: true);
                tracker.ReportAsyncStage(AsyncSceneLoadingStage.SceneLoad, frac);
                float cur = tracker.AdvanceDisplay(1f / 60f, 1.6f);
                Assert.GreaterOrEqual(cur, prev, $"Queda ao trocar de DiscardParked para novo LoadSceneAsync (frame {f})");
                prev = cur;
            }
        }

        [Test]
        public void ConsecutiveTransitions_ResetCleanlyBetweenScenes_AndStayMonotonicWithinEach()
        {
            var tracker = new LoadingProgressTracker();

            for (int transition = 1; transition <= 3; transition++)
            {
                tracker.Reset();
                Assert.AreEqual(0f, tracker.TargetProgress, 1e-6f, $"Transição #{transition} deve começar em 0%.");
                Assert.AreEqual(0f, tracker.DisplayedProgress, 1e-6f, $"Transição #{transition} não pode herdar 100% da anterior.");
                Assert.IsFalse(tracker.IsCompleted);

                float prev = 0f;
                foreach (AsyncSceneLoadingStage stage in Enum.GetValues(typeof(AsyncSceneLoadingStage)))
                {
                    tracker.ReportAsyncStage(stage, 0.5f);
                    float mid = tracker.AdvanceDisplay(0.25f, 2.0f);
                    Assert.GreaterOrEqual(mid, prev, $"T#{transition}.{stage}.mid");
                    prev = mid;

                    tracker.ReportAsyncStage(stage, 1.0f);
                    float end = tracker.AdvanceDisplay(0.25f, 2.0f);
                    Assert.GreaterOrEqual(end, prev, $"T#{transition}.{stage}.end");
                    prev = end;
                }
                float done = tracker.Complete();
                Assert.GreaterOrEqual(done, prev);
                Assert.AreEqual(1f, done, 1e-6f);
                Assert.IsTrue(tracker.IsCompleted);
            }
        }

        [Test]
        public void Tracker_IgnoresInvalidInputs_NaN_Negative_AndBackwardReports()
        {
            var tracker = new LoadingProgressTracker();
            tracker.Reset();
            tracker.ReportAndSnap(0.60f);

            Assert.AreEqual(0.60f, tracker.ReportTarget(0.20f), 1e-6f);
            Assert.AreEqual(0.60f, tracker.ReportTarget(-5f), 1e-6f);
            Assert.AreEqual(0.60f, tracker.ReportTarget(float.NaN), 1e-6f);
            Assert.AreEqual(0.60f, tracker.ReportTarget(float.NegativeInfinity), 1e-6f);
            Assert.AreEqual(0.60f, tracker.ReportAsyncStage(AsyncSceneLoadingStage.Prepare, 0.1f), 1e-6f);
            Assert.AreEqual(0.60f, tracker.ReportInSceneStage(InSceneMapLoadingStage.Prepare, 0.1f), 1e-6f);
            Assert.AreEqual(0.60f, tracker.AdvanceDisplay(float.NaN), 1e-6f);
            Assert.AreEqual(0.60f, tracker.AdvanceDisplay(-1f), 1e-6f);
            Assert.AreEqual(0.60f, tracker.DisplayedProgress, 1e-6f);

            // +Infinity satura em 1.0f com segurança
            Assert.AreEqual(1.0f, tracker.ReportTarget(float.PositiveInfinity), 1e-6f);
            Assert.AreEqual(1.0f, tracker.AdvanceDisplay(1.0f, 2.0f), 1e-6f);
        }

        [Test]
        public void LoadingVideoRules_SanitizesNaNAndRemainsMonotonic()
        {
            Assert.IsFalse(LoadingVideoRules.ReadyToActivate(float.NaN, 5f, 3f));
            Assert.IsFalse(LoadingVideoRules.ReadyToActivate(0.9f, float.NaN, 3f));
            Assert.IsFalse(LoadingVideoRules.ReadyToActivate(0.9f, 5f, float.NaN));

            float vNan = LoadingVideoRules.VisualProgress(float.NaN, 1f, 3f);
            Assert.IsFalse(float.IsNaN(vNan));
            Assert.That(vNan, Is.InRange(0.02f, 0.97f));

            float prev = 0f;
            for (float t = 0f; t <= 4f; t += 0.1f)
            {
                float v = LoadingVideoRules.VisualProgress(Math.Min(0.9f, t * 0.3f), t, 3f);
                Assert.GreaterOrEqual(v, prev - 1e-6f);
                Assert.Less(v, 1f);
                prev = v;
            }
        }

        [Test]
        public void MapTransitionLoadingController_ApplyMonotonicProgress_NeverDecreasesAndResetsCleanly()
        {
            var go = new GameObject("LoadingMonotonicControllerTest");
            try
            {
                var ctrl = go.AddComponent<MapTransitionLoadingController>();
                ctrl.ResetProgressForNewTransition();
                Assert.AreEqual(0f, ctrl.CurrentProgress01, 1e-6f);

                float[] incoming = { 0.06f, 0.14f, 0.55f, 0.99f, 0.90f, 0.42f, float.NaN, -0.5f, 0.96f, 0.80f, 1.00f, 0.75f };
                float prev = 0f;
                foreach (float raw in incoming)
                {
                    float applied = ctrl.ApplyMonotonicProgress(raw, raw >= 1f ? "Pronto!" : "Finalizando setor...");
                    Assert.IsFalse(float.IsNaN(applied), "CurrentProgress01 nunca pode virar NaN.");
                    Assert.GreaterOrEqual(applied, prev, $"Controller diminuiu de {prev:0.0000} para {applied:0.0000} (input={raw}).");
                    Assert.AreEqual(applied, ctrl.CurrentProgress01, 1e-6f);
                    prev = applied;
                }
                Assert.AreEqual(1f, ctrl.CurrentProgress01, 1e-6f);

                // Próxima transição zera explicitamente antes de abrir o overlay
                ctrl.ResetProgressForNewTransition();
                Assert.AreEqual(0f, ctrl.CurrentProgress01, 1e-6f);
                Assert.AreEqual(0.08f, ctrl.ApplyMonotonicProgress(0.08f, "Carregando mapa..."), 1e-6f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
