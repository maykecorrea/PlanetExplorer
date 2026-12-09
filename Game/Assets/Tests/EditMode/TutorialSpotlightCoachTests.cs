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
                Assert.IsTrue(overlay.SpotlightCoach.HasActiveSpotlight, "Passo Move deve ativar foco + setinha.");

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
    }
}
