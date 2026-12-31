using System;
using System.Collections.Generic;
using System.Globalization;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Market;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Obsidian and gold price history sparkline chart for the Global Market panel.
    /// Uses real PNG trend icons (Textures/UI/Market/icon_market_trend_up and
    /// Textures/UI/Market/icon_market_trend_down) with zero Unicode emojis or arrows.
    /// </summary>
    public sealed partial class GlobalMarketPanel
    {
        private const float ChartMinBarHeightPercent = 8f;
        private const float ChartMaxBarHeightPercent = 100f;
        private const long ChartMinValidUnixMs = 86400000L;
        private const long ChartMaxValidUnixMs = 4102444800000L;

        partial void RenderPriceHistoryChart(VisualElement host, string itemId, MarketItemPriceStats stats)
        {
            if (host == null)
                return;

            host.Clear();

            MarketPriceHistorySummary summary = GlobalMarketPriceHistory.BuildFromRecentSales(
                itemId,
                stats != null ? stats.RecentSales : null);

            GameLanguage lang = ResolveLanguage();

            var panel = new VisualElement { name = "GlobalMarketChartPanel" };
            panel.AddToClassList("gm-chart-panel");
            panel.AddToClassList(StyledGuardClass);

            var head = new VisualElement { name = "GlobalMarketChartHead" };
            head.AddToClassList("gm-chart-head");
            head.AddToClassList(StyledGuardClass);

            string titleBase = GlobalMarketLocalization.Get(
                lang,
                "market.chart.title",
                "Historico de Precos",
                "Price History");

            if (summary == null || summary.SampleCount <= 0)
            {
                Label emptyTitle = CreateGuardedLabel(titleBase, "gm-chart-title", "GlobalMarketChartTitle");
                head.Add(emptyTitle);
                panel.Add(head);

                string emptyText = GlobalMarketLocalization.Get(
                    lang,
                    "market.chart.empty",
                    "Sem historico de precos ainda.",
                    "No price history yet.");
                Label emptyLabel = CreateGuardedLabel(emptyText, "gm-chart-empty", "GlobalMarketChartEmpty");
                panel.Add(emptyLabel);

                host.Add(panel);
                return;
            }

            string samplesWord = GlobalMarketLocalization.Get(
                lang,
                "market.chart.samples",
                "Amostras",
                "Samples");
            string titleWithCount = titleBase + " (" +
                summary.SampleCount.ToString("N0", CultureInfo.InvariantCulture) + " " + samplesWord + ")";

            Label titleLabel = CreateGuardedLabel(titleWithCount, "gm-chart-title", "GlobalMarketChartTitle");
            titleLabel.tooltip = titleWithCount;
            head.Add(titleLabel);

            head.Add(BuildChartTrendBadge(summary, lang));
            panel.Add(head);

            panel.Add(BuildChartSparklineBars(summary));
            panel.Add(BuildChartStatsRow(summary, lang));

            host.Add(panel);
        }

        private VisualElement BuildChartTrendBadge(MarketPriceHistorySummary summary, GameLanguage lang)
        {
            bool hasComparison = summary.SampleCount >= 2;
            bool isUp = hasComparison && summary.LastPriceSob > summary.FirstPriceSob;
            bool isDown = hasComparison && summary.LastPriceSob < summary.FirstPriceSob;

            string trendClass;
            string trendText;
            string trendIconPath = null;

            float delta = summary.DeltaPercent;
            bool hasValidDelta = !float.IsNaN(delta) && !float.IsInfinity(delta);

            if (isUp)
            {
                trendClass = "gm-chart-trend-up";
                trendIconPath = IconTrendUp;
                string label = GlobalMarketLocalization.Get(lang, "market.chart.trend_up", "Alta", "Rising");
                trendText = (hasValidDelta && delta >= 0.05f)
                    ? label + " +" + delta.ToString("0.#", CultureInfo.InvariantCulture) + "%"
                    : label;
            }
            else if (isDown)
            {
                trendClass = "gm-chart-trend-down";
                trendIconPath = IconTrendDown;
                string label = GlobalMarketLocalization.Get(lang, "market.chart.trend_down", "Queda", "Falling");
                trendText = (hasValidDelta && delta <= -0.05f)
                    ? label + " " + delta.ToString("0.#", CultureInfo.InvariantCulture) + "%"
                    : label;
            }
            else
            {
                trendClass = "gm-chart-trend-flat";
                trendText = GlobalMarketLocalization.Get(lang, "market.chart.trend_flat", "Estavel", "Stable");
            }

            var badge = new VisualElement { name = "GlobalMarketChartTrend" };
            badge.AddToClassList(trendClass);
            badge.AddToClassList(StyledGuardClass);

            if (hasComparison)
            {
                badge.tooltip = FormatSob(summary.FirstPriceSob) + " to " + FormatSob(summary.LastPriceSob);
            }

            if (!string.IsNullOrEmpty(trendIconPath))
            {
                var icon = new VisualElement
                {
                    name = "GlobalMarketChartTrendIcon",
                    pickingMode = PickingMode.Ignore
                };
                icon.AddToClassList("gm-chart-trend-icon");
                icon.AddToClassList(StyledGuardClass);
                SetBackgroundIcon(icon, trendIconPath);
                badge.Add(icon);
            }

            var textLabel = new Label(trendText)
            {
                name = "GlobalMarketChartTrendLabel",
                pickingMode = PickingMode.Ignore
            };
            textLabel.AddToClassList(StyledGuardClass);
            badge.Add(textLabel);

            return badge;
        }

        private static VisualElement BuildChartSparklineBars(MarketPriceHistorySummary summary)
        {
            var barsRow = new VisualElement { name = "GlobalMarketChartBars" };
            barsRow.AddToClassList("gm-chart-bars");
            barsRow.AddToClassList(StyledGuardClass);

            List<MarketPricePoint> points = summary.Points;
            if (points == null || points.Count == 0)
                return barsRow;

            int count = points.Count;
            int peakIndex = -1;
            if (summary.MaxPriceSob > summary.MinPriceSob)
            {
                int peakPrice = int.MinValue;
                for (int i = 0; i < count; i++)
                {
                    MarketPricePoint pt = points[i];
                    if (pt != null && pt.UnitPriceSob >= peakPrice)
                    {
                        peakPrice = pt.UnitPriceSob;
                        peakIndex = i;
                    }
                }
            }

            int lastIndex = count - 1;
            for (int i = 0; i < count; i++)
            {
                MarketPricePoint pt = points[i];
                if (pt == null)
                    continue;

                float norm = pt.NormalizedHeight;
                if (float.IsNaN(norm) || float.IsInfinity(norm))
                    norm = 0.5f;
                norm = Mathf.Clamp01(norm);

                float heightPct = Mathf.Clamp(
                    ChartMinBarHeightPercent + norm * (ChartMaxBarHeightPercent - ChartMinBarHeightPercent),
                    ChartMinBarHeightPercent,
                    ChartMaxBarHeightPercent);

                var wrap = new VisualElement { name = "GmChartBarWrap_" + i };
                wrap.AddToClassList("gm-chart-bar-wrap");
                wrap.AddToClassList(StyledGuardClass);
                wrap.tooltip = FormatChartPointTooltip(pt);

                var bar = new VisualElement
                {
                    name = "GmChartBar_" + i,
                    pickingMode = PickingMode.Ignore
                };
                bar.AddToClassList("gm-chart-bar");
                bar.AddToClassList(StyledGuardClass);
                bar.style.height = Length.Percent(heightPct);

                if (i == peakIndex)
                    bar.AddToClassList("gm-chart-bar-peak");
                if (i == lastIndex)
                    bar.AddToClassList("gm-chart-bar-last");

                wrap.Add(bar);
                barsRow.Add(wrap);
            }

            return barsRow;
        }

        private static VisualElement BuildChartStatsRow(MarketPriceHistorySummary summary, GameLanguage lang)
        {
            var statsRow = new VisualElement { name = "GlobalMarketChartStatsRow" };
            statsRow.AddToClassList("gm-chart-stats-row");
            statsRow.AddToClassList(StyledGuardClass);

            string minLabel = GlobalMarketLocalization.Get(lang, "market.chart.min", "Min", "Min");
            string avgLabel = GlobalMarketLocalization.Get(lang, "market.chart.avg", "Med", "Avg");
            string maxLabel = GlobalMarketLocalization.Get(lang, "market.chart.max", "Max", "Max");
            string volLabel = GlobalMarketLocalization.Get(lang, "market.chart.vol", "Vol", "Vol");

            statsRow.Add(CreateChartStatPill(minLabel, FormatSob(summary.MinPriceSob), "GlobalMarketChartStatMin"));
            statsRow.Add(CreateChartStatPill(avgLabel, FormatSob(summary.AvgPriceSob), "GlobalMarketChartStatAvg"));
            statsRow.Add(CreateChartStatPill(maxLabel, FormatSob(summary.MaxPriceSob), "GlobalMarketChartStatMax"));
            statsRow.Add(CreateChartStatPill(volLabel, summary.TotalVolume.ToString("N0", CultureInfo.InvariantCulture), "GlobalMarketChartStatVol"));

            return statsRow;
        }

        private static Label CreateChartStatPill(string label, string value, string elementName)
        {
            string text = label + " " + value;
            Label pill = CreateGuardedLabel(text, "gm-chart-stat-pill", elementName);
            pill.tooltip = text;
            return pill;
        }

        private static string FormatChartPointTooltip(MarketPricePoint pt)
        {
            string qtyText = "x" + Math.Max(0, pt.Quantity).ToString("N0", CultureInfo.InvariantCulture);
            string tip = FormatSob(pt.UnitPriceSob) + " | " + qtyText;

            if (pt.SoldAtUnixMs >= ChartMinValidUnixMs && pt.SoldAtUnixMs < ChartMaxValidUnixMs)
            {
                DateTime localTime = DateTimeOffset.FromUnixTimeMilliseconds(pt.SoldAtUnixMs).ToLocalTime().DateTime;
                tip += " | " + localTime.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture);
            }

            return tip;
        }
    }
}
