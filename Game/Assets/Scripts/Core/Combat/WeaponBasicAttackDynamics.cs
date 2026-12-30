using System;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Dinâmica visual e balística do ataque básico (Normal Hit) por família de arma.
    /// Cada arma de longo alcance possui comportamento próprio:
    /// - Arco: flecha 3D física em arco parabólico;
    /// - Rifle / Pistolas Duplas: disparo de luz de plasma retilíneo em alta velocidade;
    /// - Cajados / Grimórios / Orbes: bola de plasma energética arcano-cósmica distinta da arma e do tiro balístico;
    /// - Chakram / Leques: disco/lâmina giratória em curva;
    /// - Tridente / Lança Orbital (longo alcance): lança de energia arremessada;
    /// - Chicote: estalo de plasma estendido.
    /// </summary>
    public enum WeaponBasicProjectileKind
    {
        None = 0,
        Arrow = 1,
        PlasmaBolt = 2,
        ArcanePlasmaOrb = 3,
        SpinningDisc = 4,
        EnergySpear = 5,
        PlasmaLash = 6
    }

    /// <summary>
    /// Perfil completo (puro, sem dependência de UnityEngine) que define alcance real em metros,
    /// velocidade, trajetória, elemento de impacto, atributo ofensivo, rajada e paleta visual do ataque básico.
    /// </summary>
    public sealed class WeaponBasicAttackProfile
    {
        public WeaponKind WeaponKind { get; set; }
        /// <summary>Arma corpo a corpo de 2 mãos (Montante / Escudo-Torre): escolhe o conjunto de 3 golpes visuais correspondente.</summary>
        public bool IsTwoHanded { get; set; }
        public WeaponBasicProjectileKind ProjectileKind { get; set; }
        public bool IsRanged => ProjectileKind != WeaponBasicProjectileKind.None;

        /// <summary>Alcance de superfície em metros no mundo 3D (Khar-Dûn, Vael-Mora, Mundo dos Sonhos e Arena 360°).</summary>
        public float ReachMeters { get; set; } = 2.4f;

        /// <summary>Velocidade do projétil em metros por segundo (0 para corpo-a-corpo).</summary>
        public float ProjectileSpeed { get; set; }

        /// <summary>Altura do arco parabólico proporcional à distância (ex.: flecha de arco).</summary>
        public float ArcHeightFactor { get; set; }

        /// <summary>Amplitude lateral/vertical da oscilação helicoidal mágica (ex.: bola de plasma de cajado).</summary>
        public float HelixAmplitude { get; set; }

        /// <summary>Frequência angular da oscilação helicoidal durante o voo.</summary>
        public float HelixFrequency { get; set; }

        /// <summary>Curvatura lateral (ex.: bumerangue de chakram/leque).</summary>
        public float CurveLateralAmplitude { get; set; }

        /// <summary>Quantidade de disparos por ataque básico (ex.: 2 para Pistolas Duplas).</summary>
        public int BurstCount { get; set; } = 1;

        /// <summary>Intervalo em segundos entre os disparos de uma rajada (ex.: 0.13s para Pistolas Duplas).</summary>
        public float BurstIntervalSeconds { get; set; }

        /// <summary>Tempo mínimo/máximo de voo do projétil (evita impacto instantâneo invisível ou voo lento demais).</summary>
        public float MinFlightSeconds { get; set; } = 0.09f;
        public float MaxFlightSeconds { get; set; } = 1.20f;

        /// <summary>Elemento usado no cálculo de dano e popup flutuante.</summary>
        public ElementType ImpactElement { get; set; } = ElementType.Physical;

        /// <summary>True para Cajados, Grimórios e Orbes: garante escalonamento com MAG (ou o maior entre MAG/ATK).</summary>
        public bool UsesMagicStat { get; set; }

        /// <summary>Dica de animação principal (clip verificado em Resources/Animations/Hero/).</summary>
        public string PreferredClipHint { get; set; } = "";

        /// <summary>Escala base visual do projétil 3D.</summary>
        public float VisualScale { get; set; } = 1.0f;

        /// <summary>True para Rifles de 2 mãos: dispara feixe contínuo de plasma vermelho-carmesim envolto em raios elétricos vermelho-dourados.</summary>
        public bool UsesCrimsonLightningBeam { get; set; }

        // Paleta RGB pura (0..1) para manter PlanetDiscover.Core livre de UnityEngine
        public float CoreR { get; set; } = 1.0f;
        public float CoreG { get; set; } = 0.96f;
        public float CoreB { get; set; } = 0.88f;

        public float PrimaryR { get; set; } = 0.95f;
        public float PrimaryG { get; set; } = 0.82f;
        public float PrimaryB { get; set; } = 0.45f;

        public float SecondaryR { get; set; } = 0.35f;
        public float SecondaryG { get; set; } = 0.88f;
        public float SecondaryB { get; set; } = 1.0f;
    }

    /// <summary>
    /// Regras puras (C# sem UnityEngine) do feixe de raios vermelho-carmesim dos Rifles de 2 mãos no ataque básico:
    /// - Feixe central incandescente branco-ouro envolto em aura de plasma vermelho-carmesim + feixe gêmeo convergente;
    /// - 5 arcos de raios elétricos serpenteantes (3 carmesim-escarlate + 2 âmbar-dourado incandescente) que nascem
    ///   exatamente na boca do cano (<c>t = 0</c>) e convergem no impacto (<c>t = 1</c>).
    /// </summary>
    public static class CrimsonRifleBeamRules
    {
        public const float BeamHoldAfterImpactSeconds = 0.24f;
        public const int LightningArcCountNormal = 5;
        public const int LightningArcCountLowSpec = 3;
        public const int SegmentsPerArc = 16;
        public const float JitterIntervalSeconds = 0.032f;

        public const float CoreBeamStartWidth = 0.115f;
        public const float CoreBeamEndWidth = 0.068f;
        public const float AuraBeamStartWidth = 0.34f;
        public const float AuraBeamEndWidth = 0.20f;
        public const float TwinBeamStartWidth = 0.062f;
        public const float TwinBeamEndWidth = 0.034f;

        public static int ResolveArcCount(bool lowSpec)
            => lowSpec ? LightningArcCountLowSpec : LightningArcCountNormal;

        /// <summary>
        /// Calcula o deslocamento lateral e vertical (em metros) de um ponto ao longo de um raio elétrico
        /// vermelho/dourado para <paramref name="tNormalized"/> em [0, 1].
        /// Sempre retorna (0, 0) nas extremidades (boca do rifle e alvo) para conexão perfeita.
        /// </summary>
        public static void EvaluateLightningArcOffset(
            int arcIndex,
            float tNormalized,
            float distanceMeters,
            float timePhase,
            out float rightOffset,
            out float upOffset)
        {
            float t = tNormalized < 0f ? 0f : (tNormalized > 1f ? 1f : tNormalized);
            if (t <= 0.0001f || t >= 0.9999f)
            {
                rightOffset = 0f;
                upOffset = 0f;
                return;
            }

            // Envelope suave que prende o raio exatamente na boca do cano e no ponto de impacto
            float env = (float)Math.Pow(Math.Sin(t * Math.PI), 0.78);
            float distScale = distanceMeters / 8.0f;
            if (distScale < 0.55f) distScale = 0.55f;
            else if (distScale > 1.38f) distScale = 1.38f;

            // Arcos externos (carmesim) abrem mais largo; arcos dourados serpenteiam mais próximos do feixe quente
            bool isGoldFilament = arcIndex >= 3;
            float baseRadius = isGoldFilament
                ? (0.20f + (arcIndex - 3) * 0.08f)
                : (0.26f + arcIndex * 0.11f);
            float amp = baseRadius * distScale * env;

            // Mistura onda helicoidal + estalos elétricos angulares determinísticos (zero alocação)
            float angleSeed = arcIndex * 1.91f + timePhase * (isGoldFilament ? 9.5f : 7.8f);
            float spiralAngle = t * (5.2f + arcIndex * 1.65f) + angleSeed;
            float jagA = (float)Math.Sin(t * (27.0f + arcIndex * 7.3f) + timePhase * 21.0f + arcIndex * 2.4f);
            float jagB = (float)Math.Cos(t * (43.0f + arcIndex * 5.9f) - timePhase * 17.5f + arcIndex * 4.1f);
            float jaggedPulse = 0.58f + 0.42f * (jagA * 0.65f + jagB * 0.35f);

            rightOffset = (float)Math.Cos(spiralAngle) * amp * jaggedPulse + jagA * amp * 0.32f;
            upOffset = (float)Math.Sin(spiralAngle) * amp * jaggedPulse * 0.82f + jagB * amp * 0.28f;
        }

        /// <summary>
        /// Offset do feixe gêmeo secundário paralelo que sai próximo à boca do rifle e converge no alvo.
        /// </summary>
        public static void EvaluateTwinBeamOffset(
            float tNormalized,
            float sideSign,
            out float rightOffset,
            out float upOffset)
        {
            float t = tNormalized < 0f ? 0f : (tNormalized > 1f ? 1f : tNormalized);
            float converge = (float)Math.Pow(1f - t, 0.85);
            float sign = sideSign >= 0f ? 1f : -1f;
            rightOffset = 0.12f * converge * sign;
            upOffset = -0.09f * converge + 0.04f * (float)Math.Sin(t * Math.PI);
        }
    }

    /// <summary>
    /// Catálogo e resolvedor oficial da dinâmica de ataque básico para todas as armas do jogo.
    /// Fonte única de verdade consumida por Khar-Dûn, Vael-Mora (Mobs & Bosses), Mundo dos Sonhos e Arena 360°.
    /// </summary>
    public static class WeaponBasicAttackDynamics
    {
        public const float DefaultMeleeReachMeters = 2.4f;
        public const float TileMeters = 1.6f;

        /// <summary>
        /// Resolve o perfil de ataque básico da unidade considerando:
        /// 1) Arma equipada em <see cref="CombatUnitState.EquippedWeaponId"/> (via <see cref="ItemCatalog"/>);
        /// 2) Fallback pelo caminho 3D da arma ativa na mão ou classe arcana quando o slot estiver vazio.
        /// </summary>
        public static WeaponBasicAttackProfile ResolveForUnit(CombatUnitState unit, string fallbackWeaponResourcePath = null)
        {
            if (unit != null && !string.IsNullOrEmpty(unit.EquippedWeaponId))
            {
                var def = ItemCatalog.Get(unit.EquippedWeaponId);
                if (def != null)
                {
                    var profile = ResolveForItem(def);
                    if (profile.WeaponKind == WeaponKind.DualPistols)
                    {
                        bool dualPistols = unit.IsUsingDualPistols;
                        profile.BurstCount = dualPistols ? 2 : 1;
                        profile.BurstIntervalSeconds = dualPistols ? 0.095f : 0f;
                        profile.ProjectileSpeed = dualPistols ? 48.0f : 42.0f;
                        profile.PreferredClipHint = dualPistols ? "DualPistol_Fire" : "Pistol_Fire";
                    }
                    return profile;
                }
            }

            string fallbackProbe = $"{fallbackWeaponResourcePath} {unit?.UnitId} {unit?.ArcanaClassId}".ToLowerInvariant();
            if (IsMeleeTridentProbe(fallbackProbe))
            {
                return BuildMeleeProfile(WeaponKind.Trident, rangeBonus: 1, twoHanded: true);
            }

            WeaponKind fallbackKind = ResolveWeaponKindFromModelPathOrClass(
                fallbackWeaponResourcePath,
                unit != null ? unit.ArcanaClassId : null);

            if (fallbackKind != WeaponKind.None)
            {
                var fallbackCategory = InferDefaultCategoryForClass(fallbackKind, fallbackProbe);
                int fallbackBonus = InferDefaultBonusRangeForClass(fallbackKind, fallbackProbe);
                bool fallbackTwoHanded = fallbackCategory == WeaponCombatCategory.TwoHandRanged || fallbackCategory == WeaponCombatCategory.TwoHandMelee;
                return ResolveForWeaponKind(fallbackKind, fallbackCategory, fallbackBonus, fallbackTwoHanded);
            }

            return BuildMeleeProfile(WeaponKind.Sword, 0, twoHanded: false);
        }

        /// <summary>Resolve o perfil exato a partir de uma <see cref="ItemDefinition"/> do catálogo.</summary>
        public static WeaponBasicAttackProfile ResolveForItem(ItemDefinition def)
        {
            if (def == null)
                return BuildMeleeProfile(WeaponKind.Sword, 0, twoHanded: false);

            WeaponKind kind = BlacksmithEnchantAndDismantleSystem.ResolveWeaponKind(def);
            if (kind == WeaponKind.None)
                kind = ResolveWeaponKindFromModelPathOrClass(def.ResourceModelPath, null);

            var category = def.WeaponCategory;
            if (category == WeaponCombatCategory.None)
                category = InferDefaultCategory(kind);

            int bonusRange = Math.Max(0, def.BonusRange);
            bool twoHanded = def.IsTwoHanded || category == WeaponCombatCategory.TwoHandMelee || category == WeaponCombatCategory.TwoHandRanged;

            return ResolveForWeaponKind(kind, category, bonusRange, twoHanded);
        }

        /// <summary>Resolve o perfil de ataque básico diretamente pelo <see cref="WeaponKind"/>.</summary>
        public static WeaponBasicAttackProfile ResolveForWeaponKind(
            WeaponKind kind,
            WeaponCombatCategory category = WeaponCombatCategory.None,
            int bonusRange = 0,
            bool twoHanded = false)
        {
            int rangeBonus = Math.Max(0, bonusRange);

            switch (kind)
            {
                // ==================== ARCO: A FLECHA VOA ====================
                case WeaponKind.Bow:
                    return new WeaponBasicAttackProfile
                    {
                        WeaponKind = WeaponKind.Bow,
                        IsTwoHanded = true,
                        ProjectileKind = WeaponBasicProjectileKind.Arrow,
                        ReachMeters = Clamp(13.5f + rangeBonus * 0.75f, 13.5f, 19.0f),
                        ProjectileSpeed = 30.0f,
                        ArcHeightFactor = 0.068f,
                        HelixAmplitude = 0f,
                        HelixFrequency = 0f,
                        CurveLateralAmplitude = 0f,
                        BurstCount = 1,
                        BurstIntervalSeconds = 0f,
                        MinFlightSeconds = 0.11f,
                        MaxFlightSeconds = 1.05f,
                        ImpactElement = ElementType.Physical,
                        UsesMagicStat = false,
                        PreferredClipHint = "Shooting Arrow",
                        VisualScale = 1.08f,
                        CoreR = 1.0f, CoreG = 0.96f, CoreB = 0.80f,
                        PrimaryR = 0.98f, PrimaryG = 0.78f, PrimaryB = 0.28f,
                        SecondaryR = 0.45f, SecondaryG = 0.92f, SecondaryB = 1.0f
                    };

                // ==================== RIFLE / CANHÃO DE 2 MÃOS: FEIXE VERMELHO-CARMESIM COM RAIOS ELÉTRICOS ====================
                case WeaponKind.Rifle:
                {
                    bool isTwoHandedRifle = twoHanded
                        || category == WeaponCombatCategory.TwoHandRanged
                        || category == WeaponCombatCategory.None;
                    return new WeaponBasicAttackProfile
                    {
                        WeaponKind = WeaponKind.Rifle,
                        IsTwoHanded = isTwoHandedRifle,
                        UsesCrimsonLightningBeam = isTwoHandedRifle,
                        ProjectileKind = WeaponBasicProjectileKind.PlasmaBolt,
                        ReachMeters = Clamp(14.0f + rangeBonus * 0.75f, 14.0f, 20.0f),
                        ProjectileSpeed = 45.0f,
                        ArcHeightFactor = 0f,
                        HelixAmplitude = 0f,
                        HelixFrequency = 0f,
                        CurveLateralAmplitude = 0f,
                        BurstCount = 1,
                        BurstIntervalSeconds = 0f,
                        MinFlightSeconds = 0.08f,
                        MaxFlightSeconds = 0.75f,
                        ImpactElement = ElementType.Lightning,
                        UsesMagicStat = false,
                        PreferredClipHint = "Rifle_Fire",
                        VisualScale = isTwoHandedRifle ? 1.18f : 1.12f,
                        // Rifles de 2 mãos: núcleo branco-dourado incandescente + feixe/raios vermelho-carmesim + filamentos âmbar-laranja
                        CoreR = isTwoHandedRifle ? 1.00f : 0.96f,
                        CoreG = isTwoHandedRifle ? 0.94f : 1.00f,
                        CoreB = isTwoHandedRifle ? 0.76f : 1.00f,
                        PrimaryR = isTwoHandedRifle ? 1.00f : 0.14f,
                        PrimaryG = isTwoHandedRifle ? 0.14f : 0.90f,
                        PrimaryB = isTwoHandedRifle ? 0.08f : 1.00f,
                        SecondaryR = isTwoHandedRifle ? 1.00f : 0.06f,
                        SecondaryG = isTwoHandedRifle ? 0.56f : 0.48f,
                        SecondaryB = isTwoHandedRifle ? 0.12f : 1.00f
                    };
                }

                // ==================== PISTOLAS DUPLAS: RAJADA DUPLA DE LUZ DE PLASMA ====================
                case WeaponKind.DualPistols:
                    return new WeaponBasicAttackProfile
                    {
                        WeaponKind = WeaponKind.DualPistols,
                        ProjectileKind = WeaponBasicProjectileKind.PlasmaBolt,
                        ReachMeters = Clamp(11.0f + rangeBonus * 0.70f, 11.0f, 15.0f),
                        ProjectileSpeed = 42.0f,
                        ArcHeightFactor = 0f,
                        HelixAmplitude = 0f,
                        HelixFrequency = 0f,
                        CurveLateralAmplitude = 0f,
                        BurstCount = 2,
                        BurstIntervalSeconds = 0.13f,
                        MinFlightSeconds = 0.08f,
                        MaxFlightSeconds = 0.65f,
                        ImpactElement = ElementType.Lightning,
                        UsesMagicStat = false,
                        PreferredClipHint = "DualPistol_Fire",
                        VisualScale = 0.92f,
                        CoreR = 0.98f, CoreG = 1.0f, CoreB = 1.0f,
                        PrimaryR = 0.22f, PrimaryG = 0.95f, PrimaryB = 1.0f,
                        SecondaryR = 0.12f, SecondaryG = 0.58f, SecondaryB = 1.0f
                    };

                // ==================== CAJADOS / GRIMÓRIOS / ORBES: BOLA DE PLASMA ENERGÉTICA DISTINTA ====================
                case WeaponKind.Staff:
                case WeaponKind.Spellbook:
                case WeaponKind.AntimatterOrb:
                {
                    bool isOrb = kind == WeaponKind.AntimatterOrb;
                    bool isBook = kind == WeaponKind.Spellbook;
                    return new WeaponBasicAttackProfile
                    {
                        WeaponKind = kind,
                        ProjectileKind = WeaponBasicProjectileKind.ArcanePlasmaOrb,
                        ReachMeters = Clamp((isBook ? 11.5f : 12.5f) + rangeBonus * 0.75f, 11.5f, 17.5f),
                        ProjectileSpeed = isOrb ? 22.0f : 20.0f,
                        ArcHeightFactor = 0.032f,
                        HelixAmplitude = isOrb ? 0.28f : 0.22f,
                        HelixFrequency = 10.5f,
                        CurveLateralAmplitude = 0f,
                        BurstCount = 1,
                        BurstIntervalSeconds = 0f,
                        MinFlightSeconds = 0.14f,
                        MaxFlightSeconds = 1.25f,
                        ImpactElement = ElementType.Cosmic,
                        UsesMagicStat = true,
                        PreferredClipHint = "magic cast 1",
                        VisualScale = isOrb ? 1.15f : 1.08f,
                        // Violeta-magenta arcano + ouro astral: 100% diferente do disparo ciano reto do rifle e da silhueta do cajado!
                        CoreR = 1.0f, CoreG = 0.92f, CoreB = 1.0f,
                        PrimaryR = isBook ? 0.56f : 0.74f, PrimaryG = 0.20f, PrimaryB = 1.0f,
                        SecondaryR = 1.0f, SecondaryG = 0.68f, SecondaryB = 0.18f
                    };
                }

                // ==================== CHAKRAM & LEQUES: DISCO / ONDA GIRATÓRIA ====================
                case WeaponKind.Chakram:
                case WeaponKind.WarFans:
                    return new WeaponBasicAttackProfile
                    {
                        WeaponKind = kind,
                        ProjectileKind = WeaponBasicProjectileKind.SpinningDisc,
                        ReachMeters = Clamp((kind == WeaponKind.Chakram ? 10.0f : 8.8f) + rangeBonus * 0.65f, 8.8f, 13.5f),
                        ProjectileSpeed = 26.0f,
                        ArcHeightFactor = 0.015f,
                        HelixAmplitude = 0f,
                        HelixFrequency = 0f,
                        CurveLateralAmplitude = 0.45f,
                        BurstCount = 1,
                        BurstIntervalSeconds = 0f,
                        MinFlightSeconds = 0.12f,
                        MaxFlightSeconds = 0.95f,
                        ImpactElement = ElementType.Wind,
                        UsesMagicStat = false,
                        PreferredClipHint = "Capoeira_Pack_meia lua de compasso",
                        VisualScale = 1.02f,
                        CoreR = 0.96f, CoreG = 1.0f, CoreB = 0.92f,
                        PrimaryR = 0.24f, PrimaryG = 0.96f, PrimaryB = 0.66f,
                        SecondaryR = 1.0f, SecondaryG = 0.84f, SecondaryB = 0.26f
                    };

                // ==================== TRIDENTE / LANÇA ORBITAL ====================
                case WeaponKind.Trident:
                    if (category == WeaponCombatCategory.TwoHandRanged || category == WeaponCombatCategory.OneHandRanged || rangeBonus >= 2)
                    {
                        return new WeaponBasicAttackProfile
                        {
                            WeaponKind = WeaponKind.Trident,
                            ProjectileKind = WeaponBasicProjectileKind.EnergySpear,
                            ReachMeters = Clamp(10.5f + rangeBonus * 0.65f, 10.5f, 15.0f),
                            ProjectileSpeed = 34.0f,
                            ArcHeightFactor = 0.025f,
                            HelixAmplitude = 0f,
                            HelixFrequency = 0f,
                            CurveLateralAmplitude = 0f,
                            BurstCount = 1,
                            BurstIntervalSeconds = 0f,
                            MinFlightSeconds = 0.10f,
                            MaxFlightSeconds = 0.85f,
                            ImpactElement = ElementType.Lightning,
                            UsesMagicStat = false,
                            PreferredClipHint = "Pro_Melee_Axe_Pack_standing melee attack backhand",
                            VisualScale = 1.05f,
                            CoreR = 0.96f, CoreG = 0.98f, CoreB = 1.0f,
                            PrimaryR = 0.20f, PrimaryG = 0.74f, PrimaryB = 1.0f,
                            SecondaryR = 1.0f, SecondaryG = 0.82f, SecondaryB = 0.28f
                        };
                    }
                    return BuildMeleeProfile(WeaponKind.Trident, rangeBonus, twoHanded: true);

                // ==================== CHICOTE: ESTALO DE PLASMA ====================
                case WeaponKind.Whip:
                    return new WeaponBasicAttackProfile
                    {
                        WeaponKind = WeaponKind.Whip,
                        ProjectileKind = WeaponBasicProjectileKind.PlasmaLash,
                        ReachMeters = Clamp(6.8f + rangeBonus * 0.55f, 6.8f, 9.5f),
                        ProjectileSpeed = 38.0f,
                        ArcHeightFactor = 0f,
                        HelixAmplitude = 0.14f,
                        HelixFrequency = 18.0f,
                        CurveLateralAmplitude = 0f,
                        BurstCount = 1,
                        BurstIntervalSeconds = 0f,
                        MinFlightSeconds = 0.08f,
                        MaxFlightSeconds = 0.55f,
                        ImpactElement = ElementType.Lightning,
                        UsesMagicStat = false,
                        PreferredClipHint = "Capoeira_Pack_meia lua de compasso",
                        VisualScale = 0.95f,
                        CoreR = 1.0f, CoreG = 0.90f, CoreB = 1.0f,
                        PrimaryR = 0.96f, PrimaryG = 0.24f, PrimaryB = 0.78f,
                        SecondaryR = 0.34f, SecondaryG = 0.90f, SecondaryB = 1.0f
                    };

                // ==================== CORPO-A-CORPO ====================
                default:
                    bool isTwoHandMelee = twoHanded
                        || category == WeaponCombatCategory.TwoHandMelee
                        || kind == WeaponKind.Scythe
                        || kind == WeaponKind.AnchorBlade
                        || kind == WeaponKind.Axe;
                    return BuildMeleeProfile(kind == WeaponKind.None ? WeaponKind.Sword : kind, rangeBonus, isTwoHandMelee);
            }
        }

        /// <summary>
        /// Substitui o antigo <c>SlotRangeMeters</c> fixo em 2.4m:
        /// - Para ataque básico (slot nulo ou <see cref="ClassSkillBarSlotData.IsBasicFreeSkill"/>), usa o alcance real da arma equipada!
        /// - Para skills explícitas de alcance maior, mantém o alcance em tiles da skill (ou o da arma se for maior para básico).
        /// </summary>
        public static float ResolveBasicOrSlotRangeMeters(
            ClassSkillBarSlotData slot,
            CombatUnitState unit,
            string fallbackWeaponResourcePath = null)
        {
            var profile = ResolveForUnit(unit, fallbackWeaponResourcePath);
            if (slot == null || slot.IsBasicFreeSkill)
            {
                float slotMeters = (slot != null && slot.RangeMax > 2) ? slot.RangeMax * TileMeters : 0f;
                return Math.Max(profile.ReachMeters, slotMeters);
            }

            if (slot.RangeMax <= 2)
                return profile.IsRanged ? Math.Max(DefaultMeleeReachMeters, Math.Min(profile.ReachMeters, 6.0f)) : Math.Max(DefaultMeleeReachMeters, profile.ReachMeters);

            return slot.RangeMax * TileMeters;
        }

        /// <summary>
        /// Calcula o atributo ofensivo efetivo do golpe básico/skill, garantindo que Cajados/Grimórios/Orbes
        /// escalem com MAG (ou ATK se superior) e nunca causem dano irrisório.
        /// </summary>
        public static int ResolveOffenseStat(CombatUnitState hero, ElementType element, bool usesMagicStat = false)
        {
            if (hero == null) return 10;
            if (usesMagicStat || element != ElementType.Physical)
                return Math.Max(hero.EffectiveAtk, hero.EffectiveMag);
            return hero.EffectiveAtk;
        }

        /// <summary>
        /// Duração determinística do voo do projétil baseada na distância 3D e velocidade da arma.
        /// </summary>
        public static float ComputeFlightDuration(float distanceMeters, WeaponBasicAttackProfile profile)
        {
            if (profile == null || !profile.IsRanged || profile.ProjectileSpeed <= 0.1f)
                return 0f;
            float raw = Math.Max(0.25f, distanceMeters) / profile.ProjectileSpeed;
            return Clamp(raw, profile.MinFlightSeconds, profile.MaxFlightSeconds);
        }

        /// <summary>
        /// Avalia a posição 3D pura (x, y, z) ao longo da trajetória do projétil em <paramref name="tNormalized"/> (0..1):
        /// - Flecha: arco parabólico suave;
        /// - Tiro de Plasma: linha reta veloz;
        /// - Bola de Plasma de Cajado: arco sutil + onda helicoidal orgânica que se fecha exatamente no alvo;
        /// - Chakram/Leque: curva lateral estilosa.
        /// </summary>
        public static void EvaluateTrajectoryPoint(
            float originX, float originY, float originZ,
            float targetX, float targetY, float targetZ,
            float tNormalized,
            WeaponBasicAttackProfile profile,
            float lateralSign,
            out float outX, out float outY, out float outZ)
        {
            float t = Clamp(tNormalized, 0f, 1f);
            float dx = targetX - originX;
            float dy = targetY - originY;
            float dz = targetZ - originZ;

            float x = originX + dx * t;
            float y = originY + dy * t;
            float z = originZ + dz * t;

            if (profile == null || !profile.IsRanged)
            {
                outX = x; outY = y; outZ = z;
                return;
            }

            float distXZ = (float)Math.Sqrt(dx * dx + dz * dz);
            float dist3D = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            float envelope = (float)Math.Sin(t * Math.PI); // 0 no início, 1 no meio, 0 no impacto!

            // 1. Arco parabólico (Flecha de Arco, Orbe Arcano, Lança)
            if (profile.ArcHeightFactor > 0.0001f && dist3D > 0.25f)
            {
                float arcHeight = Clamp(dist3D * profile.ArcHeightFactor, 0.10f, 2.25f);
                y += 4f * t * (1f - t) * arcHeight;
            }

            // Vetor perpendicular horizontal (direita no plano XZ)
            float rightX = 1f, rightZ = 0f;
            if (distXZ > 0.001f)
            {
                float inv = 1f / distXZ;
                rightX = -dz * inv;
                rightZ = dx * inv;
            }
            float sign = lateralSign >= 0f ? 1f : -1f;

            // 2. Oscilação helicoidal arcana (Bola de Plasma do Cajado / Chicote)
            if (profile.HelixAmplitude > 0.0001f)
            {
                float phase = t * profile.HelixFrequency;
                float sideWave = (float)Math.Sin(phase) * profile.HelixAmplitude * envelope * sign;
                float upWave = (float)Math.Cos(phase) * (profile.HelixAmplitude * 0.55f) * envelope;
                x += rightX * sideWave;
                z += rightZ * sideWave;
                y += upWave;
            }

            // 3. Curva lateral (Chakram / Leques)
            if (profile.CurveLateralAmplitude > 0.0001f)
            {
                float lateral = profile.CurveLateralAmplitude * envelope * sign;
                x += rightX * lateral;
                z += rightZ * lateral;
            }

            outX = x;
            outY = y;
            outZ = z;
        }

        /// <summary>
        /// Infere o <see cref="WeaponKind"/> a partir do caminho do modelo 3D ou ID da classe arcana
        /// quando a unidade não possui item equipado explícito no slot Weapon.
        /// </summary>
        public static WeaponKind ResolveWeaponKindFromModelPathOrClass(string modelPath, string arcanaClassId)
        {
            if (!string.IsNullOrWhiteSpace(modelPath))
            {
                string p = modelPath.ToLowerInvariant();
                if (p.Contains("arco") || p.Contains("bow")) return WeaponKind.Bow;
                if (p.Contains("pistol")) return WeaponKind.DualPistols;
                if (p.Contains("rifle") || p.Contains("engenheiro") || p.Contains("canhao")) return WeaponKind.Rifle;
                if (p.Contains("cajado") || p.Contains("staff") || p.Contains("gemeos")) return WeaponKind.Staff;
                if (p.Contains("orbe") || p.Contains("orb") || p.Contains("astrolabio")) return WeaponKind.AntimatterOrb;
                if (p.Contains("livro") || p.Contains("grimo") || p.Contains("spellbook")) return WeaponKind.Spellbook;
                if (p.Contains("meialua") || p.Contains("chakram")) return WeaponKind.Chakram;
                if (p.Contains("leques") || p.Contains("hibrida")) return WeaponKind.WarFans;
                if (p.Contains("chicot") || p.Contains("whip")) return WeaponKind.Whip;
                if (p.Contains("lanca") || p.Contains("corsario") || p.Contains("trident") || p.Contains("paladina_solar")) return WeaponKind.Trident;
                if (p.Contains("foice") || p.Contains("scythe")) return WeaponKind.Scythe;
                if (p.Contains("machado") || p.Contains("axe")) return WeaponKind.Axe;
                if (p.Contains("quebradora") || p.Contains("ancor")) return WeaponKind.AnchorBlade;
                if (p.Contains("inquisidor") || p.Contains("rapier")) return WeaponKind.Rapier;
            }

            if (!string.IsNullOrWhiteSpace(arcanaClassId))
            {
                string c = arcanaClassId.Trim().ToLowerInvariant();
                switch (c)
                {
                    case "engenheiro_balistico":
                    case "dante_ferros":
                    case "party_dante":
                    case "emissario":
                    case "atirador_sideral":
                    case "sniper_estelar":
                    case "bio_alquimista": // Rifle de Pulso / Injetor Etéreo (OneHandRanged, sem feixe carmesim 2M)
                        return WeaponKind.Rifle;

                    case "cacador_estelar":
                    case "arqueiro_cosmico":
                    case "patrulheiro_solar":
                    case "atirador_fotons":
                        return WeaponKind.Bow;

                    case "luminar":
                    case "psionico":
                    case "gemeos_anomalia":
                    case "gemea_celeste":
                    case "gemeo_abissal":
                    case "selene_vaelor":
                    case "noxian_vaelor":
                    case "arcanista_estelar":
                    case "arcanista_plasma":
                    case "cronomante_estelar":
                    case "invocador_cosmico":
                    case "sintetizador":
                    case "mago_cosmico":
                    case "aurelia_vance":
                        return WeaponKind.Staff;

                    case "oraculo_quantico":
                        return WeaponKind.Spellbook;

                    case "arconte_eter":
                        return WeaponKind.AntimatterOrb;

                    case "hibrida_draconica":
                    case "nyra_astria":
                    case "party_nyra":
                        return WeaponKind.WarFans;

                    case "paladina_solar":
                    case "angelica_solis":
                    case "party_angelica":
                    case "aurelia":
                    case "aurelia_solis":
                    case "party_aurelia":
                    case "party_aurelia_solis":
                    case "lancador_orbital":
                    case "corsario_estelar":
                    case "darian_locke":
                    case "party_darian":
                        return WeaponKind.Trident;
                }
            }

            return WeaponKind.None;
        }

        private static bool IsMeleeTridentProbe(string lowerProbe)
        {
            if (string.IsNullOrEmpty(lowerProbe)) return false;
            return lowerProbe.Contains("paladina_solar")
                || lowerProbe.Contains("aurelia_solis")
                || lowerProbe.Contains("party_aurelia")
                || lowerProbe.Contains("angelica_solis")
                || lowerProbe.Contains("party_angelica")
                || lowerProbe.Contains("lancador_orbital")
                || lowerProbe.Contains("lanca_lendaria");
        }

        private static WeaponCombatCategory InferDefaultCategoryForClass(WeaponKind kind, string lowerProbe)
        {
            if (kind == WeaponKind.Rifle && !string.IsNullOrEmpty(lowerProbe) && lowerProbe.Contains("bio_alquimista"))
                return WeaponCombatCategory.OneHandRanged;
            if (kind == WeaponKind.Trident && !string.IsNullOrEmpty(lowerProbe)
                && (lowerProbe.Contains("corsario_estelar") || lowerProbe.Contains("darian_locke") || lowerProbe.Contains("party_darian") || lowerProbe.Contains("wpn_leg_corsario")))
                return WeaponCombatCategory.TwoHandRanged;
            return InferDefaultCategory(kind);
        }

        private static int InferDefaultBonusRangeForClass(WeaponKind kind, string lowerProbe)
        {
            if (kind == WeaponKind.Trident && !string.IsNullOrEmpty(lowerProbe)
                && (lowerProbe.Contains("corsario_estelar") || lowerProbe.Contains("darian_locke") || lowerProbe.Contains("party_darian") || lowerProbe.Contains("wpn_leg_corsario")))
                return 2;
            return InferDefaultBonusRange(kind);
        }

        private static WeaponBasicAttackProfile BuildMeleeProfile(WeaponKind kind, int rangeBonus, bool twoHanded)
        {
            float baseReach = DefaultMeleeReachMeters + (twoHanded ? 0.45f : 0f) + rangeBonus * 0.35f;
            return new WeaponBasicAttackProfile
            {
                WeaponKind = kind,
                IsTwoHanded = twoHanded,
                ProjectileKind = WeaponBasicProjectileKind.None,
                ReachMeters = Clamp(baseReach, DefaultMeleeReachMeters, 3.6f),
                ProjectileSpeed = 0f,
                ArcHeightFactor = 0f,
                BurstCount = 1,
                BurstIntervalSeconds = 0f,
                ImpactElement = ElementType.Physical,
                UsesMagicStat = false,
                VisualScale = 1.0f
            };
        }

        private static WeaponCombatCategory InferDefaultCategory(WeaponKind kind)
        {
            switch (kind)
            {
                case WeaponKind.Bow:
                case WeaponKind.Rifle:
                case WeaponKind.Staff:
                    return WeaponCombatCategory.TwoHandRanged;
                case WeaponKind.DualPistols:
                case WeaponKind.Spellbook:
                case WeaponKind.AntimatterOrb:
                case WeaponKind.Chakram:
                case WeaponKind.Whip:
                    return WeaponCombatCategory.OneHandRanged;
                case WeaponKind.Trident:
                case WeaponKind.Axe:
                case WeaponKind.Scythe:
                case WeaponKind.AnchorBlade:
                    return WeaponCombatCategory.TwoHandMelee;
                default:
                    return WeaponCombatCategory.OneHandMelee;
            }
        }

        private static int InferDefaultBonusRange(WeaponKind kind)
        {
            switch (kind)
            {
                case WeaponKind.Rifle: return 4;
                case WeaponKind.Bow: return 3;
                case WeaponKind.Staff: return 3;
                case WeaponKind.AntimatterOrb: return 3;
                case WeaponKind.DualPistols: return 2;
                case WeaponKind.Spellbook: return 2;
                case WeaponKind.Chakram: return 2;
                case WeaponKind.Trident: return 1;
                case WeaponKind.Whip: return 1;
                default: return 0;
            }
        }

        private static float Clamp(float v, float min, float max)
            => v < min ? min : (v > max ? max : v);
    }
}
