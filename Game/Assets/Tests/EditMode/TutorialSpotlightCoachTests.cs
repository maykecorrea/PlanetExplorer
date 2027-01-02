using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class TutorialSpotlightCoachTests
    {
        [SetUp]
        public void SetUp()
        {
            UserTutorialPersistence.ClearAccountForTests();
        }

        [TearDown]
        public void TearDown()
        {
            UserTutorialPersistence.ClearAccountForTests();
        }

        [Test]
        public void ComputeBestCardPosition_NeverOverlapsTarget_AcrossAllShopQuadrants()
        {
            const float vw = 1920f;
            const float vh = 1080f;
            const float cardW = 376f;
            const float cardH = 220f;

            Rect[] targets =
            {
                new Rect(60f, 380f, 220f, 96f),       // Medalhão VENDER à esquerda
                new Rect(420f, 220f, 680f, 145f),     // 1º card de item no centro
                new Rect(1020f, 920f, 230f, 44f),     // Botão VENDER SUCATA no rodapé
                new Rect(1480f, 300f, 320f, 180f)     // Bloco Saldo & Afinidade à direita
            };

            for (int i = 0; i < targets.Length; i++)
            {
                Rect hole = targets[i];
                Rect card = TutorialSpotlightCoach.ComputeBestCardPosition(hole, cardW, cardH, vw, vh);
                Assert.IsFalse(card.Overlaps(hole), $"Cartão sobrepôs o alvo destacado no quadrante #{i}: card={card} hole={hole}");
                Assert.GreaterOrEqual(card.xMin, 17.5f, "Cartão dentro da margem esquerda.");
                Assert.GreaterOrEqual(card.yMin, 17.5f, "Cartão dentro da margem superior.");
                Assert.LessOrEqual(card.xMax, vw - 17.5f, "Cartão dentro da margem direita.");
                Assert.LessOrEqual(card.yMax, vh - 17.5f, "Cartão dentro da margem inferior.");
            }
        }

        [Test]
        public void SpotlightCoach_RespectsBlockOutsideFlag_AndClearFocus()
        {
            var interactive = new TutorialSpotlightCoach(blockOutside: true, dimAlpha: 0.72f);
            Assert.IsTrue(interactive.BlockOutside);
            Assert.AreEqual(PickingMode.Ignore, interactive.pickingMode, "O container raiz nunca bloqueia o furo do spotlight.");
            Assert.AreEqual(PickingMode.Position, interactive.Q("SpotlightScrimTop").pickingMode);
            Assert.AreEqual(PickingMode.Ignore, interactive.PointerElement.pickingMode, "A setinha nunca rouba clique.");

            interactive.FocusRect(new Rect(100f, 200f, 240f, 90f));
            Assert.IsTrue(interactive.HasActiveSpotlight);
            interactive.ClearFocus();
            Assert.IsFalse(interactive.HasActiveSpotlight);

            var nonBlocking = new TutorialSpotlightCoach(blockOutside: false, dimAlpha: 0.42f);
            Assert.IsFalse(nonBlocking.BlockOutside);
            Assert.AreEqual(PickingMode.Ignore, nonBlocking.Q("SpotlightScrimTop").pickingMode, "No gameplay 3D as cortinas não bloqueiam o mundo.");
        }

        [Test]
        public void GameplayTutorialOverlay_ActivatesNonBlockingSpotlightPerStep_AndClearsOnSummary()
        {
            var holder = new GameObject("SpotlightGameplayTutorialHolder");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var overlay = holder.AddComponent<GameplayTutorialOverlay>();
                overlay.Initialize(uiMgr, new GameSession(41));

                Assert.IsTrue(overlay.TryAutoStart(new PlayerJourneyProgressState(), true, false, false));
                Assert.IsNotNull(overlay.SpotlightCoach);
                Assert.IsFalse(overlay.SpotlightCoach.BlockOutside, "Tutorial de gameplay mantém o mundo 3D jogável.");
                Assert.IsFalse(overlay.SpotlightCoach.HasActiveSpotlight, "Passo Move mantém o mundo 3D livre sem caixa falsa.");

                Assert.IsTrue(overlay.Notify(GameplayTutorialAction.NextButton));
                Assert.AreEqual(GameplayTutorialStep.Camera, overlay.Flow.CurrentStep);
                Assert.IsTrue(overlay.SpotlightCoach.HasActiveSpotlight, "Passo Camera deve ativar foco + setinha no botão CAM LIVRE.");

                overlay.RequestSkip();
                Assert.IsFalse(overlay.SpotlightCoach.HasActiveSpotlight, "Confirmação de pulo limpa o spotlight.");
                overlay.CancelSkip();
                Assert.IsTrue(overlay.SpotlightCoach.HasActiveSpotlight, "Cancelar pulo restaura o spotlight.");

                overlay.OpenSummaryOnly();
                Assert.IsFalse(overlay.SpotlightCoach.HasActiveSpotlight, "Resumo de atalhos não mantém spotlight ativo.");
            }
            finally
            {
                Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
            }
        }

        [Test]
        public void TutorialModalSizes_LeaveRoomForNineSliceFramePadding_WithoutOverlap()
        {
            // frame_tutorial_modal_aaa.png consome paddingTop=76 + paddingBottom=32 = 108px (full) e 60+26 = 86px (compact)
            Assert.GreaterOrEqual(GameplayTutorialLayout.StepCardHeight - 108f, 440f,
                "StepCardHeight precisa sobrar >= 440px internos para header, título, corpo, keycaps, footer e botões.");
            Assert.GreaterOrEqual(GameplayTutorialLayout.ConfirmHeight - 86f, 210f,
                "ConfirmHeight precisa sobrar >= 210px internos para título, corpo e 2 botões.");
        }

        [Test]
        public void ComputePointerPlacement_HidesWhenTrappedOverCard_AndNeverOverlapsGameplaySteps()
        {
            // Caso extremo: cartão ocupa quase toda a viewport ao redor do alvo -> IsValid deve ser false (esconde ponteiro!)
            Rect giantCard = new Rect(40f, 40f, 1200f, 640f);
            Rect trappedHole = new Rect(500f, 260f, 280f, 160f);
            var trapped = TutorialSpotlightCoach.ComputePointerPlacement(trappedHole, giantCard, 1280f, 720f);
            Assert.IsFalse(trapped.IsValid, "Quando não há borda livre fora do cartão, o ponteiro precisa se ocultar.");

            // Todos os 11 passos do tutorial em 1280×720 e 1920×1080: se o ponteiro for válido, JAMAIS sobrepõe o cartão
            foreach (var res in new[] { (1280f, 720f), (1920f, 1080f) })
            {
                foreach (GameplayTutorialStep step in System.Enum.GetValues(typeof(GameplayTutorialStep)))
                {
                    if (step == GameplayTutorialStep.Summary) continue;
                    bool hasSpot = GameplayTutorialOverlay.TryResolveStepSpotlight(step, res.Item1, res.Item2, 0f, out Rect target, out _);
                    if (!hasSpot) continue;
                    var card = GameplayTutorialLayout.ComputeCardAvoidingSpotlight(res.Item1, res.Item2, 0f, false, target, true);
                    Rect cardTopDown = GameplayTutorialLayout.ToTopDownRect(card, res.Item2);
                    var placement = TutorialSpotlightCoach.ComputePointerPlacement(
                        TutorialSpotlightCoach.ExpandRect(target, 8f), cardTopDown, res.Item1, res.Item2);
                    if (placement.IsValid)
                    {
                        Assert.IsFalse(
                            placement.Bounds.Overlaps(cardTopDown),
                            $"Ponteiro sobrepôs o cartão no passo {step} em {res.Item1}×{res.Item2}: ptr={placement.Bounds} card={cardTopDown}");
                    }
                }
            }
        }
    }
}
