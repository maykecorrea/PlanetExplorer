using System;
using System.Collections.Generic;
using PlanetDiscover.Core;

namespace PlanetDiscover.Core.Navigation
{
    /// <summary>
    /// Classificação relativa de ameaça de um grupo de inimigos comparada ao nível atual do herói.
    /// </summary>
    public enum MapEnemyThreatTier
    {
        Neutral = 0,
        Comfortable = 1,
        Balanced = 2,
        Challenging = 3,
        Deadly = 4
    }

    /// <summary>
    /// Amostra pura de posição (XZ) e nível de um inimigo para sumarização no mapa.
    /// </summary>
    public readonly struct MapEnemyLevelSample
    {
        public readonly float WorldX;
        public readonly float WorldZ;
        public readonly int Level;

        public MapEnemyLevelSample(float worldX, float worldZ, int level)
        {
            WorldX = worldX;
            WorldZ = worldZ;
            Level = level;
        }
    }

    /// <summary>
    /// Resumo agregado de níveis de inimigos em um escopo global ou regional.
    /// </summary>
    public readonly struct MapEnemyLevelSummary
    {
        public readonly int Count;
        public readonly int MinLevel;
        public readonly int MaxLevel;
        public readonly int AverageLevel;
        public readonly float ExactAverage;

        public bool HasData => Count > 0 && AverageLevel > 0;

        public MapEnemyLevelSummary(int count, int minLevel, int maxLevel, int averageLevel, float exactAverage)
        {
            Count = count;
            MinLevel = minLevel;
            MaxLevel = maxLevel;
            AverageLevel = averageLevel;
            ExactAverage = exactAverage;
        }
    }

    /// <summary>
    /// Regras puras (em C# puro) para sumarizar níveis de inimigos no mapa,
    /// classificar a faixa de ameaça frente ao herói e formatar rótulos localizados sem glifos-ícone.
    /// </summary>
    public static class MapEnemyLevelRules
    {
        public const float DefaultRegionalRadiusMeters = 44f;

        public static MapEnemyLevelSummary SummarizeLevels(IReadOnlyList<MapEnemyLevelSample> samples)
        {
            if (samples == null || samples.Count == 0)
            {
                return default;
            }

            int count = 0;
            int minLevel = int.MaxValue;
            int maxLevel = int.MinValue;
            long sum = 0;

            for (int i = 0; i < samples.Count; i++)
            {
                int level = samples[i].Level;
                if (level <= 0)
                {
                    continue;
                }

                count++;
                sum += level;
                if (level < minLevel)
                {
                    minLevel = level;
                }

                if (level > maxLevel)
                {
                    maxLevel = level;
                }
            }

            if (count == 0)
            {
                return default;
            }

            float exactAverage = sum / (float)count;
            int averageLevel = (int)Math.Round(exactAverage, MidpointRounding.AwayFromZero);
            return new MapEnemyLevelSummary(count, minLevel, maxLevel, averageLevel, exactAverage);
        }

        public static MapEnemyLevelSummary SummarizeRegionalLevels(
            IReadOnlyList<MapEnemyLevelSample> samples,
            float centerWorldX,
            float centerWorldZ,
            float radiusMeters = DefaultRegionalRadiusMeters)
        {
            if (samples == null || samples.Count == 0 || !IsFinite(centerWorldX) || !IsFinite(centerWorldZ))
            {
                return default;
            }

            float r = !IsFinite(radiusMeters) ? DefaultRegionalRadiusMeters : Math.Max(1f, radiusMeters);
            float rSq = r * r;

            int count = 0;
            int minLevel = int.MaxValue;
            int maxLevel = int.MinValue;
            long sum = 0;

            for (int i = 0; i < samples.Count; i++)
            {
                MapEnemyLevelSample sample = samples[i];
                if (sample.Level <= 0 || !IsFinite(sample.WorldX) || !IsFinite(sample.WorldZ))
                {
                    continue;
                }

                float dx = sample.WorldX - centerWorldX;
                float dz = sample.WorldZ - centerWorldZ;
                if ((dx * dx + dz * dz) > rSq)
                {
                    continue;
                }

                count++;
                sum += sample.Level;
                if (sample.Level < minLevel)
                {
                    minLevel = sample.Level;
                }

                if (sample.Level > maxLevel)
                {
                    maxLevel = sample.Level;
                }
            }

            if (count == 0)
            {
                return default;
            }

            float exactAverage = sum / (float)count;
            int averageLevel = (int)Math.Round(exactAverage, MidpointRounding.AwayFromZero);
            return new MapEnemyLevelSummary(count, minLevel, maxLevel, averageLevel, exactAverage);
        }

        public static MapEnemyThreatTier ClassifyThreatTier(int averageEnemyLevel, int heroLevel)
        {
            if (averageEnemyLevel <= 0 || heroLevel <= 0)
            {
                return MapEnemyThreatTier.Neutral;
            }

            int delta = averageEnemyLevel - heroLevel;
            if (delta <= -3)
            {
                return MapEnemyThreatTier.Comfortable;
            }

            if (delta <= 1)
            {
                return MapEnemyThreatTier.Balanced;
            }

            if (delta <= 4)
            {
                return MapEnemyThreatTier.Challenging;
            }

            return MapEnemyThreatTier.Deadly;
        }

        public static string GetAccentHex(MapEnemyThreatTier tier)
        {
            switch (tier)
            {
                case MapEnemyThreatTier.Comfortable:
                    return "#9CE3C2";
                case MapEnemyThreatTier.Challenging:
                    return "#F6B964";
                case MapEnemyThreatTier.Deadly:
                    return "#F2857E";
                case MapEnemyThreatTier.Balanced:
                case MapEnemyThreatTier.Neutral:
                default:
                    return "#F8E1A6";
            }
        }

        public static string FormatMapBadgePlainText(MapEnemyLevelSummary summary, GameLanguage lang)
        {
            if (!summary.HasData)
            {
                return string.Empty;
            }

            string prefix = GetBadgePrefix(lang);
            if (summary.MinLevel == summary.MaxLevel)
            {
                return $"{prefix} {summary.AverageLevel}";
            }

            return $"{prefix} {summary.AverageLevel} ({summary.MinLevel}-{summary.MaxLevel})";
        }

        public static string FormatMapBadgeRichText(
            MapEnemyLevelSummary summary,
            MapEnemyThreatTier tier,
            GameLanguage lang)
        {
            if (!summary.HasData)
            {
                return string.Empty;
            }

            string prefix = GetBadgePrefix(lang);
            string accentHex = GetAccentHex(tier);
            string text = $"<color=#BFA97A>{prefix}</color>  <color={accentHex}><b>{summary.AverageLevel}</b></color>";
            if (summary.MinLevel < summary.MaxLevel)
            {
                text += $"  <color=#95A3B2>({summary.MinLevel}-{summary.MaxLevel})</color>";
            }

            return text;
        }

        public static string FormatSubZoneLevelLineRichText(MapEnemyLevelSummary summary, GameLanguage lang)
        {
            if (!summary.HasData)
            {
                return string.Empty;
            }

            string shortPrefix = GetSubZoneShortPrefix(lang);
            if (summary.MinLevel == summary.MaxLevel)
            {
                return $"<size=9><color=#D8BE82B8>{shortPrefix} {summary.AverageLevel}</color></size>";
            }

            return $"<size=9><color=#D8BE82B8>{shortPrefix} ~{summary.AverageLevel} ({summary.MinLevel}-{summary.MaxLevel})</color></size>";
        }

        private static string GetBadgePrefix(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return "NV. MÉDIO";
                case GameLanguage.FR:
                    return "NIV. MOY.";
                case GameLanguage.AL:
                    return "ST. MITTEL";
                case GameLanguage.CH:
                    return "平均等级";
                case GameLanguage.AR:
                    return "متوسط المستوى";
                case GameLanguage.EN:
                default:
                    return "AVG LV.";
            }
        }

        private static string GetSubZoneShortPrefix(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return "NV.";
                case GameLanguage.FR:
                    return "NIV.";
                case GameLanguage.AL:
                    return "ST.";
                case GameLanguage.EN:
                case GameLanguage.CH:
                case GameLanguage.AR:
                default:
                    return "LV.";
            }
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
