using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class EnemyOverheadBarLayoutTests
    {
        [Test]
        public void ResolveLayout_SeparatesOverlappingStackedBars_WithoutLeavingSafeRect()
        {
            var safe = EnemyOverheadBarStyleAndLayout.ComputeSafeViewportRect(1920f, 1080f);
            var items = new List<EnemyOverheadLayoutItem>
            {
                new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(960f, 600f),
                    HalfWidth = 96f, ExtentUp = 27f, ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(true, EnemyBarRank.Normal, true, 4f),
                    ShowNameplate = true
                },
                new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(960f, 600f),
                    HalfWidth = 96f, ExtentUp = 27f, ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, EnemyBarRank.Normal, true, 6f),
                    ShowNameplate = true
                },
                new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(960f, 600f),
                    HalfWidth = 96f, ExtentUp = 27f, ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, EnemyBarRank.Normal, true, 8f),
                    ShowNameplate = true
                }
            };

            EnemyOverheadBarStyleAndLayout.ResolveLayout(items, safe, false, default);

            for (int i = 0; i < items.Count; i++)
            {
                Assert.IsTrue(items[i].Visible);
                Assert.GreaterOrEqual(items[i].ResolvedScreenPos.y - items[i].ExtentDown, safe.yMin - 0.5f);
                Assert.LessOrEqual(items[i].ResolvedScreenPos.y + items[i].ExtentUp, safe.yMax + 0.5f);
            }

            // Os 3 centros não devem colidir verticalmente
            for (int i = 0; i < items.Count; i++)
            {
                var ri = new Rect(items[i].ResolvedScreenPos.x - items[i].HalfWidth, items[i].ResolvedScreenPos.y - items[i].ExtentDown,
                    items[i].HalfWidth * 2f, items[i].ExtentUp + items[i].ExtentDown);
                for (int j = i + 1; j < items.Count; j++)
                {
                    var rj = new Rect(items[j].ResolvedScreenPos.x - items[j].HalfWidth, items[j].ResolvedScreenPos.y - items[j].ExtentDown,
                        items[j].HalfWidth * 2f, items[j].ExtentUp + items[j].ExtentDown);
                    Assert.IsFalse(ri.Overlaps(rj), $"Barras {i} e {j} ainda se sobrepoem: {ri} vs {rj}");
                }
            }
        }

        [Test]
        public void ResolveLayout_AvoidsSelectedTargetObstacle_AndDecluttersExcessNameplates()
        {
            var safe = EnemyOverheadBarStyleAndLayout.ComputeSafeViewportRect(1920f, 1080f);
            var targetObs = new Rect(840f, 540f, 240f, 64f);
            var items = new List<EnemyOverheadLayoutItem>();
            for (int i = 0; i < 8; i++)
            {
                items.Add(new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(960f, 570f),
                    HalfWidth = 90f, ExtentUp = 27f, ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, EnemyBarRank.Normal, true, 5f + i),
                    ShowNameplate = true
                });
            }

            EnemyOverheadBarStyleAndLayout.ResolveLayout(items, safe, true, targetObs);

            int namesShown = 0;
            for (int i = 0; i < items.Count; i++)
                if (items[i].Visible && items[i].ShowNameplate) namesShown++;

            Assert.LessOrEqual(namesShown, EnemyOverheadBarStyleAndLayout.MaxFullNameplatesOnScreen);
            Assert.IsTrue(items[0].Visible);
            var r0 = new Rect(items[0].ResolvedScreenPos.x - items[0].HalfWidth, items[0].ResolvedScreenPos.y - items[0].ExtentDown,
                items[0].HalfWidth * 2f, items[0].ExtentUp + items[0].ExtentDown);
            Assert.IsFalse(r0.Overlaps(targetObs), $"Barra principal colidiu com a placa do alvo selecionado: {r0} vs {targetObs}");
        }

        [Test]
        public void ResolveLayout_SkipsAndHidesNonFiniteAnchors_WithoutClampingIntoSafeRect()
        {
            var safe = EnemyOverheadBarStyleAndLayout.ComputeSafeViewportRect(1920f, 1080f);
            var items = new List<EnemyOverheadLayoutItem>
            {
                new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(960f, 600f),
                    HalfWidth = 90f, ExtentUp = 27f, ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, EnemyBarRank.Normal, true, 5f),
                    ShowNameplate = true
                },
                new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(float.NaN, 600f),
                    HalfWidth = 90f, ExtentUp = 27f, ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(true, EnemyBarRank.Boss, true, 2f),
                    ShowNameplate = true
                },
                new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(960f, float.NaN),
                    HalfWidth = 90f, ExtentUp = 27f, ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, EnemyBarRank.Boss, true, 3f),
                    ShowNameplate = true
                },
                new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(float.PositiveInfinity, 600f),
                    HalfWidth = 90f, ExtentUp = 27f, ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, EnemyBarRank.EliteOrGeneral, true, 4f),
                    ShowNameplate = true
                },
                new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(float.NegativeInfinity, 600f),
                    HalfWidth = 90f, ExtentUp = 27f, ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, EnemyBarRank.Normal, true, 1f),
                    ShowNameplate = true
                },
                new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(960f, float.PositiveInfinity),
                    HalfWidth = 90f, ExtentUp = 27f, ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, EnemyBarRank.Normal, true, 1f),
                    ShowNameplate = true
                },
                new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(960f, float.NegativeInfinity),
                    HalfWidth = 90f, ExtentUp = 27f, ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, EnemyBarRank.Normal, true, 1f),
                    ShowNameplate = true
                },
                new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(float.NaN, float.PositiveInfinity),
                    HalfWidth = 90f, ExtentUp = 27f, ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(true, EnemyBarRank.Boss, true, 1f),
                    ShowNameplate = true
                },
                new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(960f, 600f),
                    HalfWidth = 90f, ExtentUp = 27f, ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, EnemyBarRank.Normal, true, 9f),
                    ShowNameplate = true
                }
            };

            EnemyOverheadBarStyleAndLayout.ResolveLayout(items, safe, false, default);

            for (int i = 1; i <= 7; i++)
            {
                Assert.IsFalse(items[i].Visible, $"Âncora não-finita [{i}] ({items[i].AnchorScreenPos}) deveria ser ocultada.");
                Assert.AreEqual(Vector2.zero, items[i].ResolvedScreenPos,
                    $"Âncora não-finita [{i}] não pode ser presa dentro de safeRect.");
            }

            Assert.IsTrue(items[0].Visible);
            Assert.IsTrue(items[8].Visible);
            Assert.AreEqual(new Vector2(960f, 600f), items[0].ResolvedScreenPos,
                "Itens não-finitos não podem ocupar espaço nem deslocar a barra válida principal.");

            var r0 = new Rect(items[0].ResolvedScreenPos.x - items[0].HalfWidth, items[0].ResolvedScreenPos.y - items[0].ExtentDown,
                items[0].HalfWidth * 2f, items[0].ExtentUp + items[0].ExtentDown);
            var r8 = new Rect(items[8].ResolvedScreenPos.x - items[8].HalfWidth, items[8].ResolvedScreenPos.y - items[8].ExtentDown,
                items[8].HalfWidth * 2f, items[8].ExtentUp + items[8].ExtentDown);
            Assert.IsFalse(r0.Overlaps(r8), $"Barras válidas 0 e 8 se sobrepuseram: {r0} vs {r8}");
        }

        [Test]
        public void ResolveLayout_NonFiniteAnchorsDoNotConsumeBarOrNameplateBudget()
        {
            var safe = EnemyOverheadBarStyleAndLayout.ComputeSafeViewportRect(1920f, 1080f);
            var items = new List<EnemyOverheadLayoutItem>();

            for (int i = 0; i < EnemyOverheadBarStyleAndLayout.MaxBarsOnScreen + 2; i++)
            {
                items.Add(new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(float.NaN, float.PositiveInfinity),
                    HalfWidth = 90f, ExtentUp = 27f, ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(true, EnemyBarRank.Boss, true, 1f),
                    ShowNameplate = true
                });
            }

            items.Add(new EnemyOverheadLayoutItem
            {
                AnchorScreenPos = new Vector2(960f, 620f),
                HalfWidth = 90f, ExtentUp = 27f, ExtentDown = 7f,
                Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, EnemyBarRank.Normal, true, 10f),
                ShowNameplate = true
            });

            EnemyOverheadBarStyleAndLayout.ResolveLayout(items, safe, false, default);

            int lastIdx = items.Count - 1;
            for (int i = 0; i < lastIdx; i++)
            {
                Assert.IsFalse(items[i].Visible);
                Assert.AreEqual(Vector2.zero, items[i].ResolvedScreenPos);
            }

            Assert.IsTrue(items[lastIdx].Visible, "Âncoras não-finitas não podem esgotar o teto MaxBarsOnScreen.");
            Assert.IsTrue(items[lastIdx].ShowNameplate, "Âncoras não-finitas não podem esgotar o teto MaxFullNameplatesOnScreen.");
            Assert.AreEqual(new Vector2(960f, 620f), items[lastIdx].ResolvedScreenPos);
        }

        [Test]
        public void ResolveLayout_OffscreenAnchorsFilteredByIsScreenAnchorVisible_NeverEnterLayoutOrClampToEdge()
        {
            const float vw = 1920f;
            const float vh = 1080f;
            var safe = EnemyOverheadBarStyleAndLayout.ComputeSafeViewportRect(vw, vh);

            var rawProjections = new[]
            {
                new Vector3(-420f, 540f, 18f),          // fora à esquerda (antes era preso em safe.xMin + hw)
                new Vector3(2400f, 540f, 18f),          // fora à direita
                new Vector3(960f, 1300f, 18f),          // acima da tela
                new Vector3(960f, -250f, 18f),          // abaixo da tela
                new Vector3(960f, 540f, -12f),          // atrás da câmera
                new Vector3(960f, 540f, 0.05f),         // dentro do plano próximo
                new Vector3(960f, 540f, 82f),           // além do alcance de profundidade (75m)
                new Vector3(float.NaN, 540f, 15f),      // projeção não-finita
                new Vector3(1020f, 610f, 14f)           // único alvo válido visível
            };

            var items = new List<EnemyOverheadLayoutItem>();
            for (int i = 0; i < rawProjections.Length; i++)
            {
                var sp = rawProjections[i];
                if (!EnemyCombatBarRules.IsScreenAnchorVisible(sp.x, sp.y, sp.z, vw, vh, marginPx: 0f))
                    continue;

                items.Add(new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(sp.x, sp.y),
                    HalfWidth = 96f, ExtentUp = 27f, ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, EnemyBarRank.Normal, true, 14f),
                    ShowNameplate = true
                });
            }

            Assert.AreEqual(1, items.Count, "Apenas a projeção válida dentro do viewport deve entrar em ResolveLayout.");

            EnemyOverheadBarStyleAndLayout.ResolveLayout(items, safe, false, default);

            Assert.IsTrue(items[0].Visible);
            Assert.AreEqual(new Vector2(1020f, 610f), items[0].ResolvedScreenPos,
                "Barra válida não pode ser deslocada por inimigos fora da tela.");
            Assert.Greater(items[0].ResolvedScreenPos.x - items[0].HalfWidth, safe.xMin,
                "Nenhum inimigo fora da tela pode ter sido puxado para a borda esquerda.");

            // Quando todas as projeções estão fora da tela, a lista filtrada fica vazia e ResolveLayout é seguro
            var allOffscreen = new List<EnemyOverheadLayoutItem>();
            for (int i = 0; i < rawProjections.Length - 1; i++)
            {
                var sp = rawProjections[i];
                if (!EnemyCombatBarRules.IsScreenAnchorVisible(sp.x, sp.y, sp.z, vw, vh, marginPx: 0f))
                    continue;
                allOffscreen.Add(new EnemyOverheadLayoutItem { AnchorScreenPos = new Vector2(sp.x, sp.y) });
            }

            Assert.AreEqual(0, allOffscreen.Count);
            Assert.DoesNotThrow(() => EnemyOverheadBarStyleAndLayout.ResolveLayout(allOffscreen, safe, false, default));
            Assert.AreEqual(0, allOffscreen.Count);
        }
    }
}
