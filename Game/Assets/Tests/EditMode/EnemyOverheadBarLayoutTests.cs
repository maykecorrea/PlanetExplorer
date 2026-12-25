using System.Collections.Generic;
using NUnit.Framework;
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
    }
}
