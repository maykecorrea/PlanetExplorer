using System;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Perfil numérico puro de brilho para drops 3D de itens no solo (halo, véus interno/externo,
    /// faíscas ascendentes, luz local e impulsos HDR de cor), escalonado por raridade.
    /// </summary>
    public readonly struct ItemDropGlowProfile
    {
        public readonly float GroundHaloDiameterMeters;
        public readonly float GroundHaloIntensity;

        public readonly float InnerVeilRadiusMeters;
        public readonly float InnerVeilHeightMeters;
        public readonly float InnerVeilIntensity;

        public readonly float OuterVeilRadiusMultiplier;
        public readonly float OuterVeilHeightMultiplier;
        public readonly float OuterVeilIntensity;

        public readonly float SparkSizeMinMeters;
        public readonly float SparkSizeMaxMeters;
        public readonly float SparkRiseSpeedMin;
        public readonly float SparkRiseSpeedMax;
        public readonly float SparkLifetimeMin;
        public readonly float SparkLifetimeMax;
        public readonly float SparkEmissionRate;
        public readonly int SparkMaxParticles;
        public readonly float SparkShaderIntensity;

        public readonly float LightIntensity;
        public readonly float LightRangeMeters;
        public readonly float LightHeightMeters;

        public readonly float CoreColorBoost;
        public readonly float MainColorBoost;
        public readonly float RimColorBoost;

        public ItemDropGlowProfile(
            float groundHaloDiameterMeters,
            float groundHaloIntensity,
            float innerVeilRadiusMeters,
            float innerVeilHeightMeters,
            float innerVeilIntensity,
            float outerVeilRadiusMultiplier,
            float outerVeilHeightMultiplier,
            float outerVeilIntensity,
            float sparkSizeMinMeters,
            float sparkSizeMaxMeters,
            float sparkRiseSpeedMin,
            float sparkRiseSpeedMax,
            float sparkLifetimeMin,
            float sparkLifetimeMax,
            float sparkEmissionRate,
            int sparkMaxParticles,
            float sparkShaderIntensity,
            float lightIntensity,
            float lightRangeMeters,
            float lightHeightMeters,
            float coreColorBoost,
            float mainColorBoost,
            float rimColorBoost)
        {
            GroundHaloDiameterMeters = groundHaloDiameterMeters;
            GroundHaloIntensity = groundHaloIntensity;
            InnerVeilRadiusMeters = innerVeilRadiusMeters;
            InnerVeilHeightMeters = innerVeilHeightMeters;
            InnerVeilIntensity = innerVeilIntensity;
            OuterVeilRadiusMultiplier = outerVeilRadiusMultiplier;
            OuterVeilHeightMultiplier = outerVeilHeightMultiplier;
            OuterVeilIntensity = outerVeilIntensity;
            SparkSizeMinMeters = sparkSizeMinMeters;
            SparkSizeMaxMeters = sparkSizeMaxMeters;
            SparkRiseSpeedMin = sparkRiseSpeedMin;
            SparkRiseSpeedMax = sparkRiseSpeedMax;
            SparkLifetimeMin = sparkLifetimeMin;
            SparkLifetimeMax = sparkLifetimeMax;
            SparkEmissionRate = sparkEmissionRate;
            SparkMaxParticles = sparkMaxParticles;
            SparkShaderIntensity = sparkShaderIntensity;
            LightIntensity = lightIntensity;
            LightRangeMeters = lightRangeMeters;
            LightHeightMeters = lightHeightMeters;
            CoreColorBoost = coreColorBoost;
            MainColorBoost = mainColorBoost;
            RimColorBoost = rimColorBoost;
        }
    }

    /// <summary>
    /// Regras puras para resolução do <see cref="ItemDropGlowProfile"/> por raridade e flags
    /// de item Histórico / Exclusivo de Chefe.
    /// </summary>
    public static class ItemDropGlowRules
    {
        public const float GroundHaloExtentMultiplier = 2.65f;
        public const float InnerVeilExtentMultiplier = 0.85f;

        private static readonly ItemDropGlowProfile NormalProfile = new ItemDropGlowProfile(
            1.45f, 0.95f,
            0.48f, 1.85f, 0.78f,
            1.42f, 1.18f, 0.48f,
            0.14f, 0.26f, 0.68f, 1.20f, 1.45f, 2.15f, 13f, 28, 1.15f,
            1.35f, 3.20f, 0.55f,
            1.38f, 1.22f, 1.28f);

        private static readonly ItemDropGlowProfile RareProfile = new ItemDropGlowProfile(
            1.68f, 1.18f,
            0.56f, 2.35f, 1.02f,
            1.42f, 1.18f, 0.66f,
            0.16f, 0.30f, 0.80f, 1.42f, 1.55f, 2.30f, 17f, 36, 1.38f,
            1.75f, 3.90f, 0.62f,
            1.46f, 1.30f, 1.36f);

        private static readonly ItemDropGlowProfile EpicProfile = new ItemDropGlowProfile(
            1.92f, 1.40f,
            0.64f, 2.85f, 1.26f,
            1.42f, 1.18f, 0.84f,
            0.18f, 0.34f, 0.92f, 1.65f, 1.65f, 2.45f, 21f, 44, 1.62f,
            2.15f, 4.55f, 0.70f,
            1.55f, 1.38f, 1.45f);

        private static readonly ItemDropGlowProfile LegendaryProfile = new ItemDropGlowProfile(
            2.16f, 1.65f,
            0.74f, 3.35f, 1.52f,
            1.42f, 1.18f, 1.04f,
            0.21f, 0.38f, 1.05f, 1.88f, 1.75f, 2.60f, 25f, 52, 1.88f,
            2.60f, 5.20f, 0.78f,
            1.65f, 1.48f, 1.54f);

        private static readonly ItemDropGlowProfile UltraLegendaryProfile = new ItemDropGlowProfile(
            2.35f, 1.85f,
            0.82f, 3.75f, 1.74f,
            1.42f, 1.18f, 1.22f,
            0.23f, 0.41f, 1.15f, 2.05f, 1.80f, 2.70f, 28f, 58, 2.08f,
            2.95f, 5.75f, 0.85f,
            1.74f, 1.55f, 1.62f);

        private static readonly ItemDropGlowProfile UniqueProfile = new ItemDropGlowProfile(
            2.55f, 2.05f,
            0.90f, 4.15f, 1.96f,
            1.42f, 1.18f, 1.40f,
            0.25f, 0.44f, 1.25f, 2.22f, 1.85f, 2.80f, 32f, 64, 2.28f,
            3.30f, 6.30f, 0.92f,
            1.80f, 1.60f, 1.68f);

        private static readonly ItemDropGlowProfile BossUniqueProfile = new ItemDropGlowProfile(
            2.75f, 2.25f,
            0.98f, 4.50f, 2.15f,
            1.42f, 1.18f, 1.55f,
            0.27f, 0.48f, 1.35f, 2.40f, 1.95f, 2.95f, 36f, 72, 2.45f,
            3.65f, 6.80f, 1.00f,
            1.85f, 1.65f, 1.72f);

        public static ItemDropGlowProfile Resolve(
            EquipmentRarityTier tier,
            bool isHistorical = false,
            bool isBossExclusive = false)
        {
            if (isHistorical || isBossExclusive || tier == EquipmentRarityTier.BossUnique || (int)tier >= 7)
            {
                return BossUniqueProfile;
            }

            switch (tier)
            {
                case EquipmentRarityTier.Rare:
                    return RareProfile;
                case EquipmentRarityTier.Epic:
                    return EpicProfile;
                case EquipmentRarityTier.Legendary:
                    return LegendaryProfile;
                case EquipmentRarityTier.UltraLegendary:
                    return UltraLegendaryProfile;
                case EquipmentRarityTier.Unique:
                    return UniqueProfile;
                case EquipmentRarityTier.Normal:
                default:
                    return NormalProfile;
            }
        }

        public static float ComputeEffectiveGroundHaloDiameter(ItemDropGlowProfile profile, float itemExtentMeters)
        {
            return Math.Max(profile.GroundHaloDiameterMeters, itemExtentMeters * GroundHaloExtentMultiplier);
        }

        public static float ComputeEffectiveInnerVeilRadius(ItemDropGlowProfile profile, float itemExtentMeters)
        {
            return Math.Max(profile.InnerVeilRadiusMeters, itemExtentMeters * InnerVeilExtentMultiplier);
        }

        public static ItemDropGlowProfile ResolveForItem(EquipmentRarityTier tier, ItemDefinition def)
        {
            bool isHistorical = def != null && def.IsHistorical;
            bool isBossExclusive = def != null && BossUniqueItemRules.IsBossExclusive(def);
            return Resolve(tier, isHistorical, isBossExclusive);
        }
    }
}
