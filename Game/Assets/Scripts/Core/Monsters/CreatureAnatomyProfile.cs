using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>
    /// Classe corporal canonica usada para diferenciar massa, velocidade, cadencia de ataque
    /// e durabilidade entre criaturas esguias, equilibradas, brutas e colossais.
    /// C# puro (zero UnityEngine), compativel com C# 9.0 e testes EditMode Core.
    /// </summary>
    public enum CreatureBodyClass
    {
        SlenderAgile = 0,
        Balanced = 1,
        BruteHeavy = 2,
        ColossalTitan = 3
    }

    /// <summary>
    /// Modo de locomocao anatomica de uma criatura em campo e no rig esqueleto.
    /// </summary>
    public enum CreatureLocomotionMode
    {
        Grounded = 0,
        Hovering = 1,
        AerialWinged = 2,
        SerpentineSlither = 3,
        TentacleGlide = 4,
        MultiLegCrawl = 5
    }

    /// <summary>
    /// Estilo primario de combate derivado da anatomia (garras, asas/bico, tentaculos,
    /// multiplos bracos, multiplas cabecas ou ataque a distancia com recuo/kite para sem garras).
    /// </summary>
    public enum CreatureAttackStyle
    {
        MeleeClaws = 0,
        RangedKite = 1,
        WingBeatAndBeak = 2,
        TentacleLash = 3,
        HeavySlam = 4,
        MultiArmFlurry = 5,
        MultiHeadBarrage = 6
    }

    /// <summary>
    /// Perfil anatomico imutavel de uma criatura ou arquetipo de rig.
    /// Define cadeias dedicadas de ossos (1 cadeia por tentaculo, asas, bracos, cabecas, pernas),
    /// multiplicadores de atributos por massa corporal, alcances de engajamento/kite e chaves de acao.
    /// </summary>
    public sealed class CreatureAnatomyProfile
    {
        public string CanonicalId { get; }
        public CreatureBodyClass BodyClass { get; }
        public CreatureLocomotionMode Locomotion { get; }
        public CreatureAttackStyle AttackStyle { get; }
        public int TentacleChainCount { get; }
        public int WingCount { get; }
        public int ArmCount { get; }
        public int HeadCount { get; }
        public int LegCount { get; }
        public bool HasClaws { get; }
        public float MoveSpeedMultiplier { get; }
        public float AttackIntervalMultiplier { get; }
        public float HpMultiplier { get; }
        public float DamageMultiplier { get; }
        public float PreferredEngageRangeMeters { get; }
        public float KiteBackoffRangeMeters { get; }
        public int RecommendedBoneCount { get; }
        public IReadOnlyList<string> RecommendedActionKeys { get; }

        public CreatureAnatomyProfile(
            string canonicalId,
            CreatureBodyClass bodyClass,
            CreatureLocomotionMode locomotion,
            CreatureAttackStyle attackStyle,
            int tentacleChainCount,
            int wingCount,
            int armCount,
            int headCount,
            int legCount,
            bool hasClaws,
            float moveSpeedMultiplier,
            float attackIntervalMultiplier,
            float hpMultiplier,
            float damageMultiplier,
            float preferredEngageRangeMeters,
            float kiteBackoffRangeMeters,
            int recommendedBoneCount,
            IEnumerable<string> recommendedActionKeys)
        {
            if (string.IsNullOrWhiteSpace(canonicalId))
                throw new ArgumentException("CanonicalId cannot be null or empty.", nameof(canonicalId));

            CanonicalId = canonicalId.Trim();
            BodyClass = bodyClass;
            Locomotion = locomotion;
            AttackStyle = attackStyle;
            TentacleChainCount = Math.Max(0, tentacleChainCount);
            WingCount = Math.Max(0, wingCount);
            ArmCount = Math.Max(0, armCount);
            HeadCount = Math.Max(1, headCount);
            LegCount = Math.Max(0, legCount);
            HasClaws = hasClaws;
            MoveSpeedMultiplier = SanitizePositive(moveSpeedMultiplier, 1.0f);
            AttackIntervalMultiplier = SanitizePositive(attackIntervalMultiplier, 1.0f);
            HpMultiplier = SanitizePositive(hpMultiplier, 1.0f);
            DamageMultiplier = SanitizePositive(damageMultiplier, 1.0f);
            PreferredEngageRangeMeters = Math.Max(0.5f, SanitizeNonNegative(preferredEngageRangeMeters, 3.0f));
            KiteBackoffRangeMeters = SanitizeNonNegative(kiteBackoffRangeMeters, 0.0f);

            int minDerivedBones = CreatureAnatomyCatalog.DeriveRecommendedBones(
                bodyClass,
                locomotion,
                TentacleChainCount,
                WingCount,
                ArmCount,
                HeadCount,
                LegCount,
                hasTail: false,
                extraAccessoryBones: 0);
            RecommendedBoneCount = Math.Max(minDerivedBones, recommendedBoneCount);

            var actions = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (recommendedActionKeys != null)
            {
                foreach (string raw in recommendedActionKeys)
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    string key = raw.Trim().ToLowerInvariant();
                    if (seen.Add(key))
                        actions.Add(key);
                }
            }
            RecommendedActionKeys = new ReadOnlyCollection<string>(actions);
        }

        private static float SanitizePositive(float value, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
                return fallback;
            return value;
        }

        private static float SanitizeNonNegative(float value, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
                return fallback;
            return value;
        }
    }

    /// <summary>
    /// Catalogo puro de perfis anatomicos para monstros e bosses.
    /// Usa <see cref="BossEncounterCatalog.Canonicalize"/> para aliases oficiais e resolve
    /// arquetipos dos catalogos Drive via string-key (zero dependencia circular).
    /// </summary>
    public static class CreatureAnatomyCatalog
    {
        public const int MinBonesPerTentacleChain = 5;

        public const float SlenderMoveSpeedMin = 1.22f;
        public const float SlenderMoveSpeedMax = 1.35f;
        public const float SlenderAttackIntervalMin = 0.78f;
        public const float SlenderAttackIntervalMax = 0.86f;
        public const float SlenderHpMin = 0.80f;
        public const float SlenderHpMax = 0.90f;
        public const float SlenderDamageMin = 0.85f;
        public const float SlenderDamageMax = 0.95f;

        public const float BruteMoveSpeedMin = 0.72f;
        public const float BruteMoveSpeedMax = 0.82f;
        public const float BruteAttackIntervalMin = 1.25f;
        public const float BruteAttackIntervalMax = 1.45f;
        public const float BruteHpMin = 1.25f;
        public const float BruteHpMax = 1.40f;
        public const float BruteDamageMin = 1.25f;
        public const float BruteDamageMax = 1.40f;

        private static readonly Dictionary<string, CreatureAnatomyProfile> ExplicitById =
            new Dictionary<string, CreatureAnatomyProfile>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, CreatureAnatomyProfile> ByArchetypeKey =
            new Dictionary<string, CreatureAnatomyProfile>(StringComparer.OrdinalIgnoreCase);

        private static readonly CreatureAnatomyProfile DefaultBalancedProfile;

        static CreatureAnatomyCatalog()
        {
            DefaultBalancedProfile = new CreatureAnatomyProfile(
                canonicalId: "balanced_default",
                bodyClass: CreatureBodyClass.Balanced,
                locomotion: CreatureLocomotionMode.Grounded,
                attackStyle: CreatureAttackStyle.MeleeClaws,
                tentacleChainCount: 0,
                wingCount: 0,
                armCount: 2,
                headCount: 1,
                legCount: 2,
                hasClaws: true,
                moveSpeedMultiplier: 1.00f,
                attackIntervalMultiplier: 1.00f,
                hpMultiplier: 1.00f,
                damageMultiplier: 1.00f,
                preferredEngageRangeMeters: 3.2f,
                kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.Balanced, CreatureLocomotionMode.Grounded, 0, 0, 2, 1, 2, false, 0),
                recommendedActionKeys: new[] { "claw_swipe", "lunge", "guard" });

            RegisterIconicCreatures();
            RegisterArchetypeFallbacks();
        }

        public static IReadOnlyCollection<CreatureAnatomyProfile> ExplicitProfiles
        {
            get
            {
                var unique = new List<CreatureAnatomyProfile>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var kv in ExplicitById)
                {
                    if (seen.Add(kv.Value.CanonicalId))
                        unique.Add(kv.Value);
                }
                return new ReadOnlyCollection<CreatureAnatomyProfile>(unique);
            }
        }

        /// <summary>
        /// Resolve o perfil anatomico de uma criatura por ID canonico, alias legado
        /// (via <see cref="BossEncounterCatalog.Canonicalize"/>), chave de arquetipo ou heuristica de ID.
        /// Nunca retorna nulo.
        /// </summary>
        public static CreatureAnatomyProfile GetProfile(string creatureIdOrAlias)
        {
            if (string.IsNullOrWhiteSpace(creatureIdOrAlias))
                return DefaultBalancedProfile;

            string trimmed = creatureIdOrAlias.Trim();
            string canonical = BossEncounterCatalog.Canonicalize(trimmed);

            if (!string.IsNullOrWhiteSpace(canonical) && ExplicitById.TryGetValue(canonical, out var exact))
                return exact;

            if (ExplicitById.TryGetValue(trimmed, out var directAlias))
                return directAlias;

            if (!string.IsNullOrWhiteSpace(canonical) && ByArchetypeKey.TryGetValue(canonical, out var archCanon))
                return CloneWithId(archCanon, canonical);

            if (ByArchetypeKey.TryGetValue(trimmed, out var archDirect))
                return CloneWithId(archDirect, canonical);

            CreatureAnatomyProfile inferred = InferByKeyword(canonical);
            if (inferred != null)
                return CloneWithId(inferred, canonical);

            return CloneWithId(DefaultBalancedProfile, canonical);
        }

        /// <summary>
        /// Resolve primeiro por ID explicito da criatura e, se ausente, usa a chave textual
        /// do arquetipo (ex.: <c>DriveBossRigArchetype</c>, <c>DriveMonsterRigArchetype</c>,
        /// <c>DriveBossFaltandoRigArchetype</c> ou <c>AnatomyArchetype</c>).
        /// </summary>
        public static CreatureAnatomyProfile GetProfileForArchetype(string archetypeKey, string creatureIdOrAlias = null)
        {
            if (!string.IsNullOrWhiteSpace(creatureIdOrAlias))
            {
                string trimmed = creatureIdOrAlias.Trim();
                string canonical = BossEncounterCatalog.Canonicalize(trimmed);

                if (!string.IsNullOrWhiteSpace(canonical) && ExplicitById.TryGetValue(canonical, out var exact))
                    return exact;
                if (ExplicitById.TryGetValue(trimmed, out var aliasHit))
                    return aliasHit;

                if (!string.IsNullOrWhiteSpace(archetypeKey) && ByArchetypeKey.TryGetValue(archetypeKey.Trim(), out var byKey))
                    return CloneWithId(byKey, canonical);

                return GetProfile(canonical);
            }

            if (!string.IsNullOrWhiteSpace(archetypeKey) && ByArchetypeKey.TryGetValue(archetypeKey.Trim(), out var archOnly))
                return archOnly;

            return DefaultBalancedProfile;
        }

        public static bool TryGetExplicitProfile(string creatureIdOrAlias, out CreatureAnatomyProfile profile)
        {
            profile = null;
            if (string.IsNullOrWhiteSpace(creatureIdOrAlias))
                return false;

            string trimmed = creatureIdOrAlias.Trim();
            string canonical = BossEncounterCatalog.Canonicalize(trimmed);
            if (!string.IsNullOrWhiteSpace(canonical) && ExplicitById.TryGetValue(canonical, out profile))
                return true;
            return ExplicitById.TryGetValue(trimmed, out profile);
        }

        /// <summary>
        /// Calcula o orcamento minimo recomendado de ossos a partir da anatomia real.
        /// Garante que criaturas com tentaculos tenham ao menos <c>TentacleChainCount * 5</c>
        /// ossos exclusivos de tentaculo, e aves tenham cadeias dedicadas de asas, bico e garras.
        /// </summary>
        public static int DeriveRecommendedBones(
            CreatureBodyClass bodyClass,
            CreatureLocomotionMode locomotion,
            int tentacleChainCount,
            int wingCount,
            int armCount,
            int headCount,
            int legCount,
            bool hasTail = false,
            int extraAccessoryBones = 0)
        {
            int tentacles = Math.Max(0, tentacleChainCount);
            int wings = Math.Max(0, wingCount);
            int arms = Math.Max(0, armCount);
            int heads = Math.Max(1, headCount);
            int legs = Math.Max(0, legCount);
            int extras = Math.Max(0, extraAccessoryBones);

            int coreBones = (bodyClass == CreatureBodyClass.BruteHeavy || bodyClass == CreatureBodyClass.ColossalTitan)
                ? 8
                : 6;

            int tentacleBones = tentacles * MinBonesPerTentacleChain;

            int wingBones = 0;
            if (wings > 0)
            {
                wingBones = locomotion == CreatureLocomotionMode.AerialWinged
                    ? wings * 8
                    : Math.Max(wings * 3, wings >= 4 ? 10 : 6);
            }

            int armBones = arms * 5;
            int legBones = legs * (locomotion == CreatureLocomotionMode.AerialWinged ? 5 : 4);

            int headBones = Math.Max(0, heads - 1) * 4;
            if (locomotion == CreatureLocomotionMode.AerialWinged)
                headBones += 2; // bico superior/inferior articulado

            int tailBones = hasTail
                ? 5
                : (locomotion == CreatureLocomotionMode.SerpentineSlither ? 12 : 0);

            return coreBones + tentacleBones + wingBones + armBones + legBones + headBones + tailBones + extras;
        }

        public static int DeriveRecommendedBones(
            CreatureAnatomyProfile profile,
            bool hasTail = false,
            int extraAccessoryBones = 0)
        {
            if (profile == null)
                return DefaultBalancedProfile.RecommendedBoneCount;

            int derived = DeriveRecommendedBones(
                profile.BodyClass,
                profile.Locomotion,
                profile.TentacleChainCount,
                profile.WingCount,
                profile.ArmCount,
                profile.HeadCount,
                profile.LegCount,
                hasTail,
                extraAccessoryBones);
            return Math.Max(profile.RecommendedBoneCount, derived);
        }

        /// <summary>
        /// Aplica os multiplicadores anatomicos de HP, ATK, velocidade e intervalo de ataque.
        /// Protegido contra <c>null</c>, <c>NaN</c>, infinito e valores nao positivos.
        /// </summary>
        public static void ApplyAnatomyStatFactors(
            ref float maxHp,
            ref float atk,
            ref float moveSpeed,
            ref float attackInterval,
            CreatureAnatomyProfile profile)
        {
            if (profile == null)
                return;

            maxHp = ScaleStat(maxHp, profile.HpMultiplier, 0f);
            atk = ScaleStat(atk, profile.DamageMultiplier, 0f);
            moveSpeed = ScaleStat(moveSpeed, profile.MoveSpeedMultiplier, 0f);
            attackInterval = ScaleStat(attackInterval, profile.AttackIntervalMultiplier, 0.1f);
        }

        private static float ScaleStat(float value, float multiplier, float minimum)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
                return minimum;
            if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier <= 0f)
                return Math.Max(minimum, value);
            float scaled = value * multiplier;
            if (float.IsNaN(scaled) || float.IsInfinity(scaled))
                return Math.Max(minimum, value);
            return Math.Max(minimum, scaled);
        }

        private static void RegisterIconicCreatures()
        {
            // #032 bf_39: Kraken-Cerebro dos Olhos Aureos (6 core + 9 olhos + 60 rosa + 40 ciano + 16 patas = 131 ossos, 18 cadeias!)
            RegisterExplicit(new CreatureAnatomyProfile(
                canonicalId: "bf_39",
                bodyClass: CreatureBodyClass.ColossalTitan,
                locomotion: CreatureLocomotionMode.TentacleGlide,
                attackStyle: CreatureAttackStyle.TentacleLash,
                tentacleChainCount: 18,
                wingCount: 0,
                armCount: 0,
                headCount: 1,
                legCount: 4,
                hasClaws: true,
                moveSpeedMultiplier: 0.78f,
                attackIntervalMultiplier: 1.26f,
                hpMultiplier: 1.38f,
                damageMultiplier: 1.35f,
                preferredEngageRangeMeters: 9.0f,
                kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: 131,
                recommendedActionKeys: new[]
                {
                    "tentacle_sweep",
                    "tentacle_lash",
                    "eye_barrage",
                    "synaptic_pulse",
                    "ultimate_cast"
                }));

            // #021 bf_20: Aguia Soberana de ANU (aviario alado: asas, bico curvo e garras preenseis)
            RegisterExplicit(new CreatureAnatomyProfile(
                canonicalId: "bf_20",
                bodyClass: CreatureBodyClass.SlenderAgile,
                locomotion: CreatureLocomotionMode.AerialWinged,
                attackStyle: CreatureAttackStyle.WingBeatAndBeak,
                tentacleChainCount: 0,
                wingCount: 2,
                armCount: 0,
                headCount: 1,
                legCount: 2,
                hasClaws: true,
                moveSpeedMultiplier: 1.28f,
                attackIntervalMultiplier: 0.82f,
                hpMultiplier: 0.86f,
                damageMultiplier: 0.92f,
                preferredEngageRangeMeters: 8.5f,
                kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.SlenderAgile, CreatureLocomotionMode.AerialWinged, 0, 2, 0, 1, 2,
                    hasTail: true, extraAccessoryBones: 13), // crista + primarias + cauda em leque (~52)
                recommendedActionKeys: new[]
                {
                    "wing_beat",
                    "beak_lunge",
                    "talon_dive",
                    "feather_volley",
                    "wing_guard"
                }));

            // #025 bf_27: Alquimista da Praga de Quatro Bracos (62 ossos: 8 core + 20 4-bracos + 12 frascos + 12 saiote + 10 pernas)
            RegisterExplicit(new CreatureAnatomyProfile(
                canonicalId: "bf_27",
                bodyClass: CreatureBodyClass.BruteHeavy,
                locomotion: CreatureLocomotionMode.Grounded,
                attackStyle: CreatureAttackStyle.MultiArmFlurry,
                tentacleChainCount: 0,
                wingCount: 0,
                armCount: 4,
                headCount: 1,
                legCount: 2,
                hasClaws: true,
                moveSpeedMultiplier: 0.78f,
                attackIntervalMultiplier: 1.28f,
                hpMultiplier: 1.32f,
                damageMultiplier: 1.28f,
                preferredEngageRangeMeters: 4.5f,
                kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: 62,
                recommendedActionKeys: new[]
                {
                    "multi_arm_flurry",
                    "flask_toss",
                    "plague_sweep",
                    "heavy_slam",
                    "spore_ward"
                }));

            // #031 bf_38: Imperatriz Mariposa (50 ossos: 4 asas + 6 pernas de inseto + 2 antenas + abdome)
            RegisterExplicit(new CreatureAnatomyProfile(
                canonicalId: "bf_38",
                bodyClass: CreatureBodyClass.SlenderAgile,
                locomotion: CreatureLocomotionMode.Hovering,
                attackStyle: CreatureAttackStyle.RangedKite,
                tentacleChainCount: 0,
                wingCount: 4,
                armCount: 0,
                headCount: 1,
                legCount: 6,
                hasClaws: false,
                moveSpeedMultiplier: 1.26f,
                attackIntervalMultiplier: 0.84f,
                hpMultiplier: 0.88f,
                damageMultiplier: 0.90f,
                preferredEngageRangeMeters: 14.0f,
                kiteBackoffRangeMeters: 8.5f,
                recommendedBoneCount: 50,
                recommendedActionKeys: new[]
                {
                    "wing_beat",
                    "scale_gale",
                    "pollen_volley",
                    "hover",
                    "ultimate_cast"
                }));

            // #029 bf_32: Rei-Sapo da Coroa Musgosa (35 ossos: 8 core + 3 saco vocal + 4 coroa/dorso + 10 bracos + 10 pernas)
            RegisterExplicit(new CreatureAnatomyProfile(
                canonicalId: "bf_32",
                bodyClass: CreatureBodyClass.BruteHeavy,
                locomotion: CreatureLocomotionMode.Grounded,
                attackStyle: CreatureAttackStyle.HeavySlam,
                tentacleChainCount: 0,
                wingCount: 0,
                armCount: 2,
                headCount: 1,
                legCount: 2,
                hasClaws: true,
                moveSpeedMultiplier: 0.76f,
                attackIntervalMultiplier: 1.38f,
                hpMultiplier: 1.34f,
                damageMultiplier: 1.30f,
                preferredEngageRangeMeters: 3.8f,
                kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: 35,
                recommendedActionKeys: new[]
                {
                    "vocal_sac_roar",
                    "heavy_slam",
                    "tongue_lash",
                    "leap_crush",
                    "mire_spray"
                }));

            // Fase 1 Khar-Dun: General Hidra-Dragao de 3 Cabecas
            RegisterExplicit(new CreatureAnatomyProfile(
                canonicalId: BossEncounterCatalog.IdDragao3Cabecas,
                bodyClass: CreatureBodyClass.ColossalTitan,
                locomotion: CreatureLocomotionMode.Grounded,
                attackStyle: CreatureAttackStyle.MultiHeadBarrage,
                tentacleChainCount: 0,
                wingCount: 2,
                armCount: 2,
                headCount: 3,
                legCount: 2,
                hasClaws: true,
                moveSpeedMultiplier: 0.80f,
                attackIntervalMultiplier: 1.25f,
                hpMultiplier: 1.36f,
                damageMultiplier: 1.32f,
                preferredEngageRangeMeters: 7.5f,
                kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.ColossalTitan, CreatureLocomotionMode.Grounded, 0, 2, 2, 3, 2,
                    hasTail: true, extraAccessoryBones: 11),
                recommendedActionKeys: new[]
                {
                    "breath_sweep",
                    "multi_head_barrage",
                    "heavy_slam",
                    "tail_sweep",
                    "roar"
                }),
                "monster_dragao_tres_cabecas",
                "dragao_tres_cabecas");

            // Fase 2 Vael-Mora: Serpente Cosmica de 3 Cabecas (cauda serpentina longa, sem garras)
            RegisterExplicit(new CreatureAnatomyProfile(
                canonicalId: BossEncounterCatalog.IdVaelMoraSerpent,
                bodyClass: CreatureBodyClass.ColossalTitan,
                locomotion: CreatureLocomotionMode.SerpentineSlither,
                attackStyle: CreatureAttackStyle.MultiHeadBarrage,
                tentacleChainCount: 0,
                wingCount: 0,
                armCount: 0,
                headCount: 3,
                legCount: 0,
                hasClaws: false,
                moveSpeedMultiplier: 0.78f,
                attackIntervalMultiplier: 1.28f,
                hpMultiplier: 1.36f,
                damageMultiplier: 1.34f,
                preferredEngageRangeMeters: 10.5f,
                kiteBackoffRangeMeters: 5.5f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.ColossalTitan, CreatureLocomotionMode.SerpentineSlither, 0, 0, 0, 3, 0,
                    hasTail: false, extraAccessoryBones: 14),
                recommendedActionKeys: new[]
                {
                    "breath_sweep",
                    "multi_head_barrage",
                    "tail_sweep",
                    "acid_spit",
                    "predictive_lunge"
                }),
                "vm_boss_serpent",
                "boss_serpente_tres_cabecas",
                "boss_serpente_cosmica",
                "vaelmora_serpente_tres_cabecas");

            // Fase 2: General Carapaca de Safira (4 bracos)
            RegisterExplicit(new CreatureAnatomyProfile(
                canonicalId: "monster_f2_general_carapaca",
                bodyClass: CreatureBodyClass.BruteHeavy,
                locomotion: CreatureLocomotionMode.Grounded,
                attackStyle: CreatureAttackStyle.MultiArmFlurry,
                tentacleChainCount: 0,
                wingCount: 0,
                armCount: 4,
                headCount: 1,
                legCount: 2,
                hasClaws: true,
                moveSpeedMultiplier: 0.79f,
                attackIntervalMultiplier: 1.28f,
                hpMultiplier: 1.32f,
                damageMultiplier: 1.30f,
                preferredEngageRangeMeters: 3.8f,
                kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.BruteHeavy, CreatureLocomotionMode.Grounded, 0, 0, 4, 1, 2,
                    hasTail: true, extraAccessoryBones: 5),
                recommendedActionKeys: new[]
                {
                    "multi_arm_flurry",
                    "heavy_slam",
                    "shell_guard",
                    "quake_smash"
                }),
                "fase2_general_carapaca");

            // Fase 2: Colosso de Ambar (bruto pesado com cauda)
            RegisterExplicit(new CreatureAnatomyProfile(
                canonicalId: "monster_f2_colosso_dourado",
                bodyClass: CreatureBodyClass.BruteHeavy,
                locomotion: CreatureLocomotionMode.Grounded,
                attackStyle: CreatureAttackStyle.HeavySlam,
                tentacleChainCount: 0,
                wingCount: 0,
                armCount: 2,
                headCount: 1,
                legCount: 2,
                hasClaws: true,
                moveSpeedMultiplier: 0.74f,
                attackIntervalMultiplier: 1.40f,
                hpMultiplier: 1.38f,
                damageMultiplier: 1.35f,
                preferredEngageRangeMeters: 3.5f,
                kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.BruteHeavy, CreatureLocomotionMode.Grounded, 0, 0, 2, 1, 2,
                    hasTail: true, extraAccessoryBones: 3),
                recommendedActionKeys: new[]
                {
                    "heavy_slam",
                    "tail_sweep",
                    "amber_erupt",
                    "stagger"
                }),
                "fase2_colosso_dourado");

            // Fase 2: Soldado Serpente Real (esguio, rastejante com cauda serpentina)
            RegisterExplicit(new CreatureAnatomyProfile(
                canonicalId: "monster_f2_soldado_serpente",
                bodyClass: CreatureBodyClass.SlenderAgile,
                locomotion: CreatureLocomotionMode.SerpentineSlither,
                attackStyle: CreatureAttackStyle.MeleeClaws,
                tentacleChainCount: 0,
                wingCount: 0,
                armCount: 2,
                headCount: 1,
                legCount: 0,
                hasClaws: true,
                moveSpeedMultiplier: 1.28f,
                attackIntervalMultiplier: 0.82f,
                hpMultiplier: 0.86f,
                damageMultiplier: 0.92f,
                preferredEngageRangeMeters: 3.2f,
                kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.SlenderAgile, CreatureLocomotionMode.SerpentineSlither, 0, 0, 2, 1, 0,
                    hasTail: false, extraAccessoryBones: 2),
                recommendedActionKeys: new[]
                {
                    "slither",
                    "tail_sweep",
                    "venom_thrust",
                    "lunge"
                }),
                "fase2_soldado_serpente");
        }

        private static void RegisterArchetypeFallbacks()
        {
            // Biped / Balanced
            RegisterArchetype(DefaultBalancedProfile, "Biped", "Balanced");

            // BipedTail
            RegisterArchetype(new CreatureAnatomyProfile(
                canonicalId: "archetype_biped_tail",
                bodyClass: CreatureBodyClass.Balanced,
                locomotion: CreatureLocomotionMode.Grounded,
                attackStyle: CreatureAttackStyle.MeleeClaws,
                tentacleChainCount: 0, wingCount: 0, armCount: 2, headCount: 1, legCount: 2, hasClaws: true,
                moveSpeedMultiplier: 1.02f, attackIntervalMultiplier: 0.98f, hpMultiplier: 1.02f, damageMultiplier: 1.02f,
                preferredEngageRangeMeters: 3.5f, kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.Balanced, CreatureLocomotionMode.Grounded, 0, 0, 2, 1, 2, hasTail: true),
                recommendedActionKeys: new[] { "claw_swipe", "tail_sweep", "lunge" }),
                "BipedTail");

            // 4-Arm variants (DriveBossRigArchetype + DriveBossFaltandoRigArchetype + Bible)
            RegisterArchetype(new CreatureAnatomyProfile(
                canonicalId: "archetype_biped_four_arm",
                bodyClass: CreatureBodyClass.BruteHeavy,
                locomotion: CreatureLocomotionMode.Grounded,
                attackStyle: CreatureAttackStyle.MultiArmFlurry,
                tentacleChainCount: 0, wingCount: 0, armCount: 4, headCount: 1, legCount: 2, hasClaws: true,
                moveSpeedMultiplier: 0.80f, attackIntervalMultiplier: 1.26f, hpMultiplier: 1.30f, damageMultiplier: 1.30f,
                preferredEngageRangeMeters: 4.0f, kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.BruteHeavy, CreatureLocomotionMode.Grounded, 0, 0, 4, 1, 2, hasTail: true),
                recommendedActionKeys: new[] { "multi_arm_flurry", "heavy_slam", "breath_sweep" }),
                "BipedFourArm", "BipedFourArmTail", "BipedFourArmRobed", "BipedFourArmApothecary");

            // Quadruped / Brute variants
            RegisterArchetype(new CreatureAnatomyProfile(
                canonicalId: "archetype_quadruped",
                bodyClass: CreatureBodyClass.Balanced,
                locomotion: CreatureLocomotionMode.Grounded,
                attackStyle: CreatureAttackStyle.MeleeClaws,
                tentacleChainCount: 0, wingCount: 0, armCount: 0, headCount: 1, legCount: 4, hasClaws: true,
                moveSpeedMultiplier: 1.06f, attackIntervalMultiplier: 0.96f, hpMultiplier: 1.02f, damageMultiplier: 1.02f,
                preferredEngageRangeMeters: 3.4f, kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.Balanced, CreatureLocomotionMode.Grounded, 0, 0, 0, 1, 4, hasTail: true),
                recommendedActionKeys: new[] { "lunge", "bite", "tail_sweep" }),
                "Quadruped");

            RegisterArchetype(new CreatureAnatomyProfile(
                canonicalId: "archetype_brute_heavy",
                bodyClass: CreatureBodyClass.BruteHeavy,
                locomotion: CreatureLocomotionMode.Grounded,
                attackStyle: CreatureAttackStyle.HeavySlam,
                tentacleChainCount: 0, wingCount: 0, armCount: 2, headCount: 1, legCount: 2, hasClaws: true,
                moveSpeedMultiplier: 0.76f, attackIntervalMultiplier: 1.35f, hpMultiplier: 1.34f, damageMultiplier: 1.32f,
                preferredEngageRangeMeters: 3.8f, kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.BruteHeavy, CreatureLocomotionMode.Grounded, 0, 0, 2, 1, 2, hasTail: true),
                recommendedActionKeys: new[] { "heavy_slam", "roar", "stagger" }),
                "BruteHeavy", "BloatedBipedTail", "gorilla", "golem", "juggernaut");

            RegisterArchetype(new CreatureAnatomyProfile(
                canonicalId: "archetype_quadruped_fungal_brute",
                bodyClass: CreatureBodyClass.BruteHeavy,
                locomotion: CreatureLocomotionMode.Grounded,
                attackStyle: CreatureAttackStyle.HeavySlam,
                tentacleChainCount: 0, wingCount: 0, armCount: 0, headCount: 1, legCount: 4, hasClaws: true,
                moveSpeedMultiplier: 0.75f, attackIntervalMultiplier: 1.38f, hpMultiplier: 1.36f, damageMultiplier: 1.30f,
                preferredEngageRangeMeters: 4.0f, kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.BruteHeavy, CreatureLocomotionMode.Grounded, 0, 0, 0, 1, 4, hasTail: true, extraAccessoryBones: 6),
                recommendedActionKeys: new[] { "heavy_slam", "spore_burst", "charge" }),
                "QuadrupedFungalBrute");

            RegisterArchetype(new CreatureAnatomyProfile(
                canonicalId: "archetype_toad_king",
                bodyClass: CreatureBodyClass.BruteHeavy,
                locomotion: CreatureLocomotionMode.Grounded,
                attackStyle: CreatureAttackStyle.HeavySlam,
                tentacleChainCount: 0, wingCount: 0, armCount: 2, headCount: 1, legCount: 2, hasClaws: true,
                moveSpeedMultiplier: 0.76f, attackIntervalMultiplier: 1.36f, hpMultiplier: 1.32f, damageMultiplier: 1.28f,
                preferredEngageRangeMeters: 3.8f, kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.BruteHeavy, CreatureLocomotionMode.Grounded, 0, 0, 2, 1, 2, hasTail: false, extraAccessoryBones: 7),
                recommendedActionKeys: new[] { "vocal_sac_roar", "heavy_slam", "leap_crush" }),
                "BipedToadKing", "frog");

            // Slender agile archetype
            RegisterArchetype(new CreatureAnatomyProfile(
                canonicalId: "archetype_slender_agile",
                bodyClass: CreatureBodyClass.SlenderAgile,
                locomotion: CreatureLocomotionMode.Grounded,
                attackStyle: CreatureAttackStyle.MeleeClaws,
                tentacleChainCount: 0, wingCount: 0, armCount: 2, headCount: 1, legCount: 2, hasClaws: true,
                moveSpeedMultiplier: 1.30f, attackIntervalMultiplier: 0.80f, hpMultiplier: 0.84f, damageMultiplier: 0.90f,
                preferredEngageRangeMeters: 2.8f, kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.SlenderAgile, CreatureLocomotionMode.Grounded, 0, 0, 2, 1, 2, hasTail: false),
                recommendedActionKeys: new[] { "claw_flurry", "dash_strike", "evade" }),
                "SlenderAgile");

            // Colossal titan archetype
            RegisterArchetype(new CreatureAnatomyProfile(
                canonicalId: "archetype_colossal_titan",
                bodyClass: CreatureBodyClass.ColossalTitan,
                locomotion: CreatureLocomotionMode.Grounded,
                attackStyle: CreatureAttackStyle.HeavySlam,
                tentacleChainCount: 0, wingCount: 0, armCount: 2, headCount: 1, legCount: 2, hasClaws: true,
                moveSpeedMultiplier: 0.74f, attackIntervalMultiplier: 1.38f, hpMultiplier: 1.40f, damageMultiplier: 1.38f,
                preferredEngageRangeMeters: 6.0f, kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.ColossalTitan, CreatureLocomotionMode.Grounded, 0, 0, 2, 1, 2, hasTail: true, extraAccessoryBones: 8),
                recommendedActionKeys: new[] { "heavy_slam", "roar", "shockwave_stomp" }),
                "ColossalTitan");

            // Avian winged
            RegisterArchetype(new CreatureAnatomyProfile(
                canonicalId: "archetype_avian_winged",
                bodyClass: CreatureBodyClass.SlenderAgile,
                locomotion: CreatureLocomotionMode.AerialWinged,
                attackStyle: CreatureAttackStyle.WingBeatAndBeak,
                tentacleChainCount: 0, wingCount: 2, armCount: 0, headCount: 1, legCount: 2, hasClaws: true,
                moveSpeedMultiplier: 1.28f, attackIntervalMultiplier: 0.82f, hpMultiplier: 0.85f, damageMultiplier: 0.90f,
                preferredEngageRangeMeters: 7.5f, kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.SlenderAgile, CreatureLocomotionMode.AerialWinged, 0, 2, 0, 1, 2, hasTail: true),
                recommendedActionKeys: new[] { "wing_beat", "beak_lunge", "talon_dive" }),
                "AvianWinged", "Winged", "bird", "wyvern");

            // Insectoid winged queen (4 wings, 6 insect legs, ranged kite)
            RegisterArchetype(new CreatureAnatomyProfile(
                canonicalId: "archetype_insectoid_winged_queen",
                bodyClass: CreatureBodyClass.SlenderAgile,
                locomotion: CreatureLocomotionMode.Hovering,
                attackStyle: CreatureAttackStyle.RangedKite,
                tentacleChainCount: 0, wingCount: 4, armCount: 0, headCount: 1, legCount: 6, hasClaws: false,
                moveSpeedMultiplier: 1.25f, attackIntervalMultiplier: 0.84f, hpMultiplier: 0.88f, damageMultiplier: 0.89f,
                preferredEngageRangeMeters: 13.0f, kiteBackoffRangeMeters: 8.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.SlenderAgile, CreatureLocomotionMode.Hovering, 0, 4, 0, 1, 6, hasTail: false, extraAccessoryBones: 8),
                recommendedActionKeys: new[] { "wing_beat", "hover", "pollen_volley", "scale_gale" }),
                "InsectoidWingedQueen", "wasp");

            // Tentacle-brain / octopus (1 dedicated bone chain per tentacle, >= 5 bones each)
            RegisterArchetype(new CreatureAnatomyProfile(
                canonicalId: "archetype_tentacle_brain",
                bodyClass: CreatureBodyClass.ColossalTitan,
                locomotion: CreatureLocomotionMode.TentacleGlide,
                attackStyle: CreatureAttackStyle.TentacleLash,
                tentacleChainCount: 8, wingCount: 0, armCount: 0, headCount: 1, legCount: 4, hasClaws: true,
                moveSpeedMultiplier: 0.79f, attackIntervalMultiplier: 1.26f, hpMultiplier: 1.35f, damageMultiplier: 1.32f,
                preferredEngageRangeMeters: 8.5f, kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.ColossalTitan, CreatureLocomotionMode.TentacleGlide, 8, 0, 0, 1, 4, hasTail: false),
                recommendedActionKeys: new[] { "tentacle_sweep", "tentacle_lash", "synaptic_pulse" }),
                "TentacleBrain", "HeroBrainKrakenMultiTentacle");

            // Crustacean / multi-leg crawl
            RegisterArchetype(new CreatureAnatomyProfile(
                canonicalId: "archetype_crustacean",
                bodyClass: CreatureBodyClass.BruteHeavy,
                locomotion: CreatureLocomotionMode.MultiLegCrawl,
                attackStyle: CreatureAttackStyle.HeavySlam,
                tentacleChainCount: 0, wingCount: 0, armCount: 2, headCount: 1, legCount: 6, hasClaws: true,
                moveSpeedMultiplier: 0.78f, attackIntervalMultiplier: 1.30f, hpMultiplier: 1.32f, damageMultiplier: 1.28f,
                preferredEngageRangeMeters: 3.6f, kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.BruteHeavy, CreatureLocomotionMode.MultiLegCrawl, 0, 0, 2, 1, 6, hasTail: true),
                recommendedActionKeys: new[] { "crawl", "claw_clamp", "heavy_slam" }),
                "Crustacean", "scorpion");

            // Serpentine / slither
            RegisterArchetype(new CreatureAnatomyProfile(
                canonicalId: "archetype_serpentine",
                bodyClass: CreatureBodyClass.SlenderAgile,
                locomotion: CreatureLocomotionMode.SerpentineSlither,
                attackStyle: CreatureAttackStyle.MeleeClaws,
                tentacleChainCount: 0, wingCount: 0, armCount: 0, headCount: 1, legCount: 0, hasClaws: false,
                moveSpeedMultiplier: 1.26f, attackIntervalMultiplier: 0.84f, hpMultiplier: 0.86f, damageMultiplier: 0.92f,
                preferredEngageRangeMeters: 6.5f, kiteBackoffRangeMeters: 3.5f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.SlenderAgile, CreatureLocomotionMode.SerpentineSlither, 0, 0, 0, 1, 0, hasTail: false),
                recommendedActionKeys: new[] { "slither", "tail_sweep", "breath_sweep" }),
                "Serpentine", "Serpent", "naga");

            // Multi-headed barrage
            RegisterArchetype(new CreatureAnatomyProfile(
                canonicalId: "archetype_multi_headed",
                bodyClass: CreatureBodyClass.ColossalTitan,
                locomotion: CreatureLocomotionMode.Grounded,
                attackStyle: CreatureAttackStyle.MultiHeadBarrage,
                tentacleChainCount: 0, wingCount: 0, armCount: 2, headCount: 3, legCount: 2, hasClaws: true,
                moveSpeedMultiplier: 0.78f, attackIntervalMultiplier: 1.28f, hpMultiplier: 1.36f, damageMultiplier: 1.34f,
                preferredEngageRangeMeters: 8.0f, kiteBackoffRangeMeters: 0.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.ColossalTitan, CreatureLocomotionMode.Grounded, 0, 0, 2, 3, 2, hasTail: true),
                recommendedActionKeys: new[] { "multi_head_barrage", "breath_sweep", "tail_sweep" }),
                "MultiHeaded", "hydra3");

            // Clawless hovering / ranged kite (JellyHover, eye, hover_bot, Blob, plant)
            RegisterArchetype(new CreatureAnatomyProfile(
                canonicalId: "archetype_ranged_kite",
                bodyClass: CreatureBodyClass.SlenderAgile,
                locomotion: CreatureLocomotionMode.Hovering,
                attackStyle: CreatureAttackStyle.RangedKite,
                tentacleChainCount: 4, wingCount: 0, armCount: 0, headCount: 1, legCount: 0, hasClaws: false,
                moveSpeedMultiplier: 1.24f, attackIntervalMultiplier: 0.85f, hpMultiplier: 0.82f, damageMultiplier: 0.88f,
                preferredEngageRangeMeters: 13.5f, kiteBackoffRangeMeters: 8.0f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.SlenderAgile, CreatureLocomotionMode.Hovering, 4, 0, 0, 1, 0, hasTail: false),
                recommendedActionKeys: new[] { "hover", "tentacle_sweep", "ranged_bolt" }),
                "JellyHover");

            RegisterArchetype(new CreatureAnatomyProfile(
                canonicalId: "archetype_clawless_hover_bot",
                bodyClass: CreatureBodyClass.Balanced,
                locomotion: CreatureLocomotionMode.Hovering,
                attackStyle: CreatureAttackStyle.RangedKite,
                tentacleChainCount: 0, wingCount: 0, armCount: 0, headCount: 1, legCount: 0, hasClaws: false,
                moveSpeedMultiplier: 1.08f, attackIntervalMultiplier: 0.96f, hpMultiplier: 0.95f, damageMultiplier: 1.00f,
                preferredEngageRangeMeters: 12.5f, kiteBackoffRangeMeters: 7.5f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.Balanced, CreatureLocomotionMode.Hovering, 0, 0, 0, 1, 0, hasTail: false, extraAccessoryBones: 4),
                recommendedActionKeys: new[] { "hover", "beam_sweep", "ranged_bolt" }),
                "eye", "hover_bot");

            RegisterArchetype(new CreatureAnatomyProfile(
                canonicalId: "archetype_clawless_blob",
                bodyClass: CreatureBodyClass.BruteHeavy,
                locomotion: CreatureLocomotionMode.Grounded,
                attackStyle: CreatureAttackStyle.RangedKite,
                tentacleChainCount: 0, wingCount: 0, armCount: 0, headCount: 1, legCount: 0, hasClaws: false,
                moveSpeedMultiplier: 0.78f, attackIntervalMultiplier: 1.32f, hpMultiplier: 1.30f, damageMultiplier: 1.25f,
                preferredEngageRangeMeters: 10.0f, kiteBackoffRangeMeters: 5.5f,
                recommendedBoneCount: DeriveRecommendedBones(
                    CreatureBodyClass.BruteHeavy, CreatureLocomotionMode.Grounded, 0, 0, 0, 1, 0, hasTail: false, extraAccessoryBones: 4),
                recommendedActionKeys: new[] { "acid_glob", "pulse_nova", "sludge_shift" }),
                "Blob", "plant");
        }

        private static readonly char[] KeywordSeparators = { '_', '-', ' ' };

        private static CreatureAnatomyProfile InferByKeyword(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return null;

            string lower = id.ToLowerInvariant();
            var tokens = new HashSet<string>(
                lower.Split(KeywordSeparators, StringSplitOptions.RemoveEmptyEntries),
                StringComparer.Ordinal);

            if (HasToken(tokens, "polvo", "polvos") || ContainsAny(lower, "kraken", "octopus", "tentacl", "tentacul"))
                return ByArchetypeKey["TentacleBrain"];
            if (ContainsAny(lower, "hydra", "hidra", "tricef", "tres_cabec", "three_head", "bicef"))
                return ByArchetypeKey["MultiHeaded"];
            if (ContainsAny(lower, "four_arm", "fourarm", "quatro_brac", "4arm"))
                return ByArchetypeKey["BipedFourArm"];
            if (HasToken(tokens, "moth", "moths", "wasp", "wasps", "vespa", "vespas", "inseto", "insetos") ||
                ContainsAny(lower, "mariposa", "insect"))
                return ByArchetypeKey["InsectoidWingedQueen"];
            if (HasToken(tokens, "eagle", "eagles", "aguia", "aguias", "bird", "birds", "garca", "garcas", "avian", "hawk", "hawks", "corvo", "corvos", "serafim", "wing", "wings", "winged", "asa", "asas", "ave", "aves"))
                return ByArchetypeKey["AvianWinged"];
            if (HasToken(tokens, "naga", "wyrm", "snake", "cobra") ||
                ContainsAny(lower, "serpent", "serpente", "slither", "leviata"))
                return ByArchetypeKey["Serpentine"];
            if (HasToken(tokens, "crab", "crabs") ||
                ContainsAny(lower, "caranguej", "crustacean", "scorpion", "escorpiao", "aracn"))
                return ByArchetypeKey["Crustacean"];
            if (HasToken(tokens, "toad", "toads", "sapo", "sapos", "frog", "frogs"))
                return ByArchetypeKey["BipedToadKing"];
            if (HasToken(tokens, "eye", "eyes", "olho", "olhos", "orb", "orbe", "orbs", "orbes", "glob", "globs", "wisp", "wisps") ||
                ContainsAny(lower, "jelly", "drone", "hover", "slime", "plant"))
                return ByArchetypeKey["JellyHover"];
            if (HasToken(tokens, "titan", "titans", "tita", "titas") ||
                ContainsAny(lower, "coloss", "colosso"))
                return ByArchetypeKey["ColossalTitan"];
            if (ContainsAny(lower, "brute", "bruto", "juggernaut", "golem", "gorilla"))
                return ByArchetypeKey["BruteHeavy"];
            if (HasToken(tokens, "agile", "agil", "shade") ||
                ContainsAny(lower, "slender", "esgui", "stalker", "assassin"))
                return ByArchetypeKey["SlenderAgile"];

            return null;
        }

        private static bool HasToken(HashSet<string> tokens, params string[] candidates)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                if (tokens.Contains(candidates[i]))
                    return true;
            }
            return false;
        }

        private static bool ContainsAny(string text, params string[] tokens)
        {
            for (int i = 0; i < tokens.Length; i++)
            {
                if (text.IndexOf(tokens[i], StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }

        private static void RegisterExplicit(CreatureAnatomyProfile profile, params string[] aliases)
        {
            ExplicitById[profile.CanonicalId] = profile;
            if (aliases == null) return;
            for (int i = 0; i < aliases.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(aliases[i]))
                    ExplicitById[aliases[i].Trim()] = profile;
            }
        }

        private static void RegisterArchetype(CreatureAnatomyProfile profile, params string[] keys)
        {
            if (keys == null) return;
            for (int i = 0; i < keys.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(keys[i]))
                    ByArchetypeKey[keys[i].Trim()] = profile;
            }
        }

        private static CreatureAnatomyProfile CloneWithId(CreatureAnatomyProfile source, string canonicalId)
        {
            string id = string.IsNullOrWhiteSpace(canonicalId) ? source.CanonicalId : canonicalId.Trim();
            if (string.Equals(source.CanonicalId, id, StringComparison.Ordinal))
                return source;

            return new CreatureAnatomyProfile(
                canonicalId: id,
                bodyClass: source.BodyClass,
                locomotion: source.Locomotion,
                attackStyle: source.AttackStyle,
                tentacleChainCount: source.TentacleChainCount,
                wingCount: source.WingCount,
                armCount: source.ArmCount,
                headCount: source.HeadCount,
                legCount: source.LegCount,
                hasClaws: source.HasClaws,
                moveSpeedMultiplier: source.MoveSpeedMultiplier,
                attackIntervalMultiplier: source.AttackIntervalMultiplier,
                hpMultiplier: source.HpMultiplier,
                damageMultiplier: source.DamageMultiplier,
                preferredEngageRangeMeters: source.PreferredEngageRangeMeters,
                kiteBackoffRangeMeters: source.KiteBackoffRangeMeters,
                recommendedBoneCount: source.RecommendedBoneCount,
                recommendedActionKeys: source.RecommendedActionKeys);
        }
    }
}
