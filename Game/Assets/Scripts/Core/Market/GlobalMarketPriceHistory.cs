using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Market
{
    /// <summary>
    /// Normalized price history point for chart rendering (JsonUtility-safe).
    /// </summary>
    [Serializable]
    public sealed class MarketPricePoint
    {
        public int UnitPriceSob;
        public int Quantity;
        public long SoldAtUnixMs;
        public float NormalizedHeight;
    }

    /// <summary>
    /// Aggregated price history summary ordered chronologically (ASC) for an item.
    /// </summary>
    [Serializable]
    public sealed class MarketPriceHistorySummary
    {
        public string ItemId = "";
        public int SampleCount;
        public long TotalVolume;
        public int MinPriceSob;
        public int MaxPriceSob;
        public int AvgPriceSob;
        public int FirstPriceSob;
        public int LastPriceSob;
        public float DeltaPercent;
        public bool IsUpTrend;
        public List<MarketPricePoint> Points = new List<MarketPricePoint>();
    }

    /// <summary>
    /// Pure helper for turning recent descending sales records into a chart-ready ascending series.
    /// </summary>
    public static class GlobalMarketPriceHistory
    {
        public const int MaxPoints = 25;

        /// <summary>
        /// Builds a normalized chronological (ASC) price history from recent sales ordered DESC (newest first).
        /// Takes at most <see cref="MaxPoints"/> valid records, handles 0/1/equal-price samples cleanly
        /// (NormalizedHeight = 0.5f when min == max), and never emits NaN or Infinity.
        /// </summary>
        public static MarketPriceHistorySummary BuildFromRecentSales(
            string itemId,
            IList<MarketSaleRecord> recentSalesDesc)
        {
            var summary = new MarketPriceHistorySummary
            {
                ItemId = itemId ?? string.Empty
            };

            if (recentSalesDesc == null || recentSalesDesc.Count == 0)
                return summary;

            int capacity = Math.Min(MaxPoints, recentSalesDesc.Count);
            var points = new List<MarketPricePoint>(capacity);

            for (int i = 0; i < recentSalesDesc.Count && points.Count < MaxPoints; i++)
            {
                MarketSaleRecord sale = recentSalesDesc[i];
                if (sale == null || sale.UnitPriceSob <= 0)
                    continue;

                points.Add(new MarketPricePoint
                {
                    UnitPriceSob = sale.UnitPriceSob,
                    Quantity = Math.Max(0, sale.Quantity),
                    SoldAtUnixMs = sale.SoldAtMs,
                    NormalizedHeight = 0.5f
                });
            }

            if (points.Count == 0)
                return summary;

            // Input is DESC (newest first); reverse so chart points run ASC (oldest first).
            points.Reverse();

            int minPrice = int.MaxValue;
            int maxPrice = int.MinValue;
            double sumPrice = 0d;
            long totalVolume = 0L;

            for (int i = 0; i < points.Count; i++)
            {
                MarketPricePoint pt = points[i];
                if (pt.UnitPriceSob < minPrice) minPrice = pt.UnitPriceSob;
                if (pt.UnitPriceSob > maxPrice) maxPrice = pt.UnitPriceSob;
                sumPrice += pt.UnitPriceSob;

                if (pt.Quantity > 0)
                {
                    if (totalVolume > long.MaxValue - pt.Quantity)
                        totalVolume = long.MaxValue;
                    else
                        totalVolume += pt.Quantity;
                }
            }

            long range = (long)maxPrice - (long)minPrice;
            for (int i = 0; i < points.Count; i++)
            {
                MarketPricePoint pt = points[i];
                if (range <= 0L)
                {
                    pt.NormalizedHeight = 0.5f;
                }
                else
                {
                    double raw = ((long)pt.UnitPriceSob - (long)minPrice) / (double)range;
                    if (double.IsNaN(raw) || double.IsInfinity(raw))
                        pt.NormalizedHeight = 0.5f;
                    else if (raw < 0d)
                        pt.NormalizedHeight = 0f;
                    else if (raw > 1d)
                        pt.NormalizedHeight = 1f;
                    else
                        pt.NormalizedHeight = (float)raw;
                }
            }

            double avgRaw = Math.Round(sumPrice / points.Count, MidpointRounding.AwayFromZero);
            int avgPrice;
            if (double.IsNaN(avgRaw) || double.IsInfinity(avgRaw) || avgRaw < 1d)
                avgPrice = minPrice;
            else if (avgRaw > int.MaxValue)
                avgPrice = int.MaxValue;
            else
                avgPrice = (int)avgRaw;

            int firstPrice = points[0].UnitPriceSob;
            int lastPrice = points[points.Count - 1].UnitPriceSob;
            float deltaPercent = 0f;

            if (points.Count >= 2 && firstPrice > 0)
            {
                double pct = (((double)lastPrice - (double)firstPrice) / (double)firstPrice) * 100d;
                if (!double.IsNaN(pct) && !double.IsInfinity(pct))
                {
                    float rounded = (float)Math.Round(pct, 2, MidpointRounding.AwayFromZero);
                    if (!float.IsNaN(rounded) && !float.IsInfinity(rounded))
                        deltaPercent = rounded;
                }
            }

            summary.SampleCount = points.Count;
            summary.TotalVolume = totalVolume;
            summary.MinPriceSob = minPrice;
            summary.MaxPriceSob = maxPrice;
            summary.AvgPriceSob = avgPrice;
            summary.FirstPriceSob = firstPrice;
            summary.LastPriceSob = lastPrice;
            summary.DeltaPercent = deltaPercent;
            summary.IsUpTrend = lastPrice > firstPrice;
            summary.Points = points;
            return summary;
        }
    }
}
