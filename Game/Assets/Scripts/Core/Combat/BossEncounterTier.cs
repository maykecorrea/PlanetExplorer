using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Tier canônico de encontro de boss (1x inicial vs 2x revanche / Forma 2).
    /// C# puro (sem dependências de engine), compatível com C# 9.0 e testes EditMode.
    /// </summary>
    public enum BossEncounterTier
    {
        Encounter1x = 0,
        Rematch2x = 1
    }

    /// <summary>
    /// Estatísticas e multiplicadores de um boss para um <see cref="BossEncounterTier"/> específico.
    /// Nota: <see cref="Atk"/>/<see cref="Mag"/> já refletem o escalonamento da revanche;
    /// consumidores que aplicam dano baseado em fração do HP do jogador ou fórmula externa
    /// devem usar <see cref="DamageMultiplier"/> sem aplicar os dois em dobro.
    /// </summary>
    public sealed class BossTierStats
    {
        public BossEncounterTier Tier { get; }
        public int Level { get; }
        public int MaxHp { get; }
        public int MaxMp { get; }
        public int Atk { get; }
        public int Mag { get; }
        public int Def { get; }
        public int Ward { get; }
        public float DamageMultiplier { get; }
        public float VisualScaleMultiplier { get; }
        public float RecoverySpeedMultiplier { get; }
        public float ExtraAddsMultiplier { get; }
        public float RespawnSeconds { get; }

        public BossTierStats(
            BossEncounterTier tier,
            int level,
            int maxHp,
            int maxMp = 0,
            int atk = 0,
            int mag = 0,
            int def = 0,
            int ward = 0,
            float damageMultiplier = 1.0f,
            float visualScaleMultiplier = 1.0f,
            float recoverySpeedMultiplier = 1.0f,
            float extraAddsMultiplier = 1.0f,
            float respawnSeconds = 900f)
        {
            Tier = tier;
            Level = Math.Max(1, level);
            MaxHp = Math.Max(1, maxHp);
            MaxMp = Math.Max(0, maxMp);
            Atk = Math.Max(0, atk);
            Mag = Math.Max(0, mag);
            Def = Math.Max(0, def);
            Ward = Math.Max(0, ward);
            DamageMultiplier = Math.Max(0f, damageMultiplier);
            VisualScaleMultiplier = Math.Max(0f, visualScaleMultiplier);
            RecoverySpeedMultiplier = Math.Max(0f, recoverySpeedMultiplier);
            ExtraAddsMultiplier = Math.Max(0f, extraAddsMultiplier);
            RespawnSeconds = Math.Max(0f, respawnSeconds);
        }
    }

    /// <summary>
    /// Perfil unificado de encontro de boss contendo identificador canônico, aliases legados,
    /// caminhos reais em Resources e stats de 1x e 2x.
    /// </summary>
    public sealed class BossEncounterProfile
    {
        public string CanonicalId { get; }
        public IReadOnlyList<string> AliasIds { get; }
        public string DisplayNamePt { get; }
        public string DisplayNameEn { get; }
        public string ModelResourcePath { get; }
        public string PortraitResourcePath { get; }
        public bool IsWorldBoss { get; }
        public BossTierStats Encounter1x { get; }
        public BossTierStats Rematch2x { get; }

        public BossEncounterProfile(
            string canonicalId,
            IEnumerable<string> aliasIds,
            string displayNamePt,
            string displayNameEn,
            string modelResourcePath,
            string portraitResourcePath,
            bool isWorldBoss,
            BossTierStats encounter1x,
            BossTierStats rematch2x)
        {
            if (string.IsNullOrWhiteSpace(canonicalId))
                throw new ArgumentException("CanonicalId cannot be null or empty.", nameof(canonicalId));
            CanonicalId = canonicalId.Trim();
            DisplayNamePt = displayNamePt ?? string.Empty;
            DisplayNameEn = displayNameEn ?? string.Empty;
            ModelResourcePath = modelResourcePath ?? string.Empty;
            PortraitResourcePath = portraitResourcePath ?? string.Empty;
            IsWorldBoss = isWorldBoss;
            Encounter1x = encounter1x ?? throw new ArgumentNullException(nameof(encounter1x));
            Rematch2x = rematch2x ?? throw new ArgumentNullException(nameof(rematch2x));

            var aliases = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { CanonicalId };
            if (aliasIds != null)
            {
                foreach (var raw in aliasIds)
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    string trimmed = raw.Trim();
                    if (seen.Add(trimmed))
                        aliases.Add(trimmed);
                }
            }
            AliasIds = new ReadOnlyCollection<string>(aliases);
        }

        public BossTierStats ForTier(BossEncounterTier tier)
            => tier == BossEncounterTier.Rematch2x ? Rematch2x : Encounter1x;
    }

    /// <summary>
    /// Fonte única de verdade para encontros 1x vs 2x dos bosses de Khar-Dûn (Fase 1) e Vael-Mora (Fase 2).
    /// Resolve aliases legados (case-insensitive) para um único <see cref="BossEncounterProfile.CanonicalId"/>.
    /// </summary>
    public static class BossEncounterCatalog
    {
        public const string IdDragao3Cabecas = "khardun_general_dragao_tres_cabecas";
        public const string IdKharDunCrabBoss = "khardun_crust_devourer";
        public const string IdVaelMoraTree = "vaelmora_boss_tree";
        public const string IdVaelMoraGlob = "vaelmora_boss_glob";
        public const string IdVaelMoraSerpent = "vaelmora_boss_serpent";
        public const string IdVaelMoraVael = "vaelmora_boss_vael";

        private static readonly IReadOnlyList<BossEncounterProfile> Profiles;
        private static readonly Dictionary<string, BossEncounterProfile> Lookup;

        static BossEncounterCatalog()
        {
            var list = new List<BossEncounterProfile>
            {
                // Fase 1 — Khar-Dûn (Cenário A): General Hidra-Dragão de 3 Cabeças (Lv. 7)
                new BossEncounterProfile(
                    canonicalId: IdDragao3Cabecas,
                    aliasIds: new[]
                    {
                        "monster_dragao_tres_cabecas",
                        "dragao_tres_cabecas"
                    },
                    displayNamePt: "General Hidra-Dragão de 3 Cabeças",
                    displayNameEn: "General Three-Headed Hydra Dragon",
                    modelResourcePath: "Models/KharDun/monster_dragao_tres_cabecas",
                    portraitResourcePath: "Textures/UI/StrategicMiniBosses/Portraits/portrait_khardun_general_dragao_tres_cabecas",
                    isWorldBoss: false,
                    encounter1x: new BossTierStats(
                        BossEncounterTier.Encounter1x,
                        level: MapDepthLevelRules.CenarioAGeneralDragonLevel,
                        maxHp: 4950,
                        maxMp: 120,
                        atk: 68,
                        mag: 58,
                        def: 32,
                        ward: 720,
                        damageMultiplier: 1.0f,
                        visualScaleMultiplier: 3.65f,
                        recoverySpeedMultiplier: 1.0f,
                        extraAddsMultiplier: 1.0f,
                        respawnSeconds: 900f),
                    rematch2x: new BossTierStats(
                        BossEncounterTier.Rematch2x,
                        level: MapDepthLevelRules.CenarioAGeneralDragonLevel,
                        maxHp: 9900,
                        maxMp: 180,
                        atk: 92,
                        mag: 78,
                        def: 42,
                        ward: 1440,
                        damageMultiplier: 1.35f,
                        visualScaleMultiplier: 4.15f,
                        recoverySpeedMultiplier: 1.0f,
                        extraAddsMultiplier: 1.0f,
                        respawnSeconds: 900f)),

                // Fase 1 — Khar-Dûn (Cenário C): Colosso Caranguejo Cósmico das Espadas (Lv. 15)
                // Base ATK/MAG/DEF/MP da curva ProgressionBalanceCurve Lv. 15 UniqueBoss.
                new BossEncounterProfile(
                    canonicalId: IdKharDunCrabBoss,
                    aliasIds: new[]
                    {
                        "boss_colosso",
                        "boss_colosso_caranguejo_cosmico"
                    },
                    displayNamePt: "Colosso Caranguejo Cósmico das Espadas",
                    displayNameEn: "Cosmic Sword Crab Colossus",
                    modelResourcePath: "Models/KharDun/boss_colosso_caranguejo_cosmico",
                    portraitResourcePath: "Textures/UI/Portraits/portrait_boss_colosso_caranguejo",
                    isWorldBoss: true,
                    encounter1x: new BossTierStats(
                        BossEncounterTier.Encounter1x,
                        level: MapDepthLevelRules.CenarioCBossLevel,
                        maxHp: 10214,
                        maxMp: 70,
                        atk: 115,
                        mag: 107,
                        def: 44,
                        ward: 1800,
                        damageMultiplier: 1.0f,
                        visualScaleMultiplier: 1.0f,
                        recoverySpeedMultiplier: 1.0f,
                        extraAddsMultiplier: 1.0f,
                        respawnSeconds: 900f),
                    rematch2x: new BossTierStats(
                        BossEncounterTier.Rematch2x,
                        level: MapDepthLevelRules.CenarioCBossLevel,
                        maxHp: 20428,
                        maxMp: 140,
                        atk: 155,
                        mag: 144,
                        def: 58,
                        ward: 3600,
                        damageMultiplier: 1.35f,
                        visualScaleMultiplier: 1.0f,
                        recoverySpeedMultiplier: 1.0f,
                        extraAddsMultiplier: 1.0f,
                        respawnSeconds: 900f)),

                // Fase 2 — Vael-Mora: Árvore Ancestral (Lv. 20)
                // Sempre usa o FBX rigged boss_arvore_ancestral.fbx (nunca o static boss_gigante_arvore.fbx).
                new BossEncounterProfile(
                    canonicalId: IdVaelMoraTree,
                    aliasIds: new[]
                    {
                        "vm_boss_tree",
                        "boss_gigante_arvore",
                        "boss_arvore_ancestral",
                        "vaelmora_gigante_arvore"
                    },
                    displayNamePt: "Árvore Ancestral",
                    displayNameEn: "Ancestral Tree",
                    modelResourcePath: "Models/VaelMora/Bosses/boss_arvore_ancestral",
                    portraitResourcePath: "Textures/UI/Portraits/portrait_boss_gigante_arvore",
                    isWorldBoss: true,
                    encounter1x: new BossTierStats(
                        BossEncounterTier.Encounter1x,
                        level: MapDepthLevelRules.Phase2ForestLevel,
                        maxHp: 39000,
                        maxMp: 90,
                        atk: 165,
                        mag: 154,
                        def: 63,
                        ward: 0,
                        damageMultiplier: 1.0f,
                        visualScaleMultiplier: 1.0f,
                        recoverySpeedMultiplier: 1.0f,
                        extraAddsMultiplier: 1.0f,
                        respawnSeconds: 900f),
                    rematch2x: new BossTierStats(
                        BossEncounterTier.Rematch2x,
                        level: MapDepthLevelRules.Phase2ForestLevel,
                        maxHp: 78000,
                        maxMp: 135,
                        atk: 239,
                        mag: 223,
                        def: 82,
                        ward: 0,
                        damageMultiplier: 1.45f,
                        visualScaleMultiplier: 1.35f,
                        recoverySpeedMultiplier: 1.54f,
                        extraAddsMultiplier: 2.0f,
                        respawnSeconds: 900f)),

                // Fase 2 — Vael-Mora: Glob — O Grande Comedor (Lv. 25)
                // IMPORTANTE: "12x" = escala visual apenas (VisualScaleMultiplier = 12.0f); HP = 2x (135000 = 2 * 67500), dano = 1.8x!
                new BossEncounterProfile(
                    canonicalId: IdVaelMoraGlob,
                    aliasIds: new[]
                    {
                        "vm_boss_glob",
                        "boss_slime_cosmico",
                        "boss_rei_glob",
                        "vaelmora_slime_cosmico"
                    },
                    displayNamePt: "Glob — O Grande Comedor",
                    displayNameEn: "Glob — The Great Devourer",
                    modelResourcePath: "Models/VaelMora/Bosses/boss_rei_glob",
                    portraitResourcePath: "Textures/UI/Portraits/portrait_boss_glob_king",
                    isWorldBoss: true,
                    encounter1x: new BossTierStats(
                        BossEncounterTier.Encounter1x,
                        level: MapDepthLevelRules.Phase2GlobCavernLevel,
                        maxHp: 67500,
                        maxMp: 110,
                        atk: 217,
                        mag: 202,
                        def: 83,
                        ward: 0,
                        damageMultiplier: 1.0f,
                        visualScaleMultiplier: 1.0f,
                        recoverySpeedMultiplier: 1.0f,
                        extraAddsMultiplier: 1.0f,
                        respawnSeconds: 900f),
                    rematch2x: new BossTierStats(
                        BossEncounterTier.Rematch2x,
                        level: MapDepthLevelRules.Phase2GlobCavernLevel,
                        maxHp: 135000,
                        maxMp: 165,
                        atk: 391,
                        mag: 364,
                        def: 108,
                        ward: 0,
                        damageMultiplier: 1.8f,
                        visualScaleMultiplier: 12.0f,
                        recoverySpeedMultiplier: 1.45f,
                        extraAddsMultiplier: 1.0f,
                        respawnSeconds: 900f)),

                // Fase 2 — Vael-Mora: Serpente Cósmica (Lv. 22)
                // Revanche normalizada para 2x HP (162000), eliminando o salto de 10x (810000).
                new BossEncounterProfile(
                    canonicalId: IdVaelMoraSerpent,
                    aliasIds: new[]
                    {
                        "vm_boss_serpent",
                        "boss_serpente_tres_cabecas",
                        "boss_serpente_cosmica",
                        "vaelmora_serpente_tres_cabecas"
                    },
                    displayNamePt: "Serpente Cósmica",
                    displayNameEn: "Cosmic Serpent",
                    modelResourcePath: "Models/VaelMora/Bosses/boss_serpente_cosmica",
                    portraitResourcePath: "Textures/UI/Portraits/portrait_boss_serpente_cosmica",
                    isWorldBoss: true,
                    encounter1x: new BossTierStats(
                        BossEncounterTier.Encounter1x,
                        level: MapDepthLevelRules.Phase2SerpentLevel,
                        maxHp: 81000,
                        maxMp: 98,
                        atk: 185,
                        mag: 172,
                        def: 71,
                        ward: 0,
                        damageMultiplier: 1.0f,
                        visualScaleMultiplier: 1.0f,
                        recoverySpeedMultiplier: 1.0f,
                        extraAddsMultiplier: 1.0f,
                        respawnSeconds: 900f),
                    rematch2x: new BossTierStats(
                        BossEncounterTier.Rematch2x,
                        level: MapDepthLevelRules.Phase2SerpentLevel,
                        maxHp: 162000,
                        maxMp: 147,
                        atk: 296,
                        mag: 275,
                        def: 92,
                        ward: 0,
                        damageMultiplier: 1.6f,
                        visualScaleMultiplier: 1.5f,
                        recoverySpeedMultiplier: 2.0f,
                        extraAddsMultiplier: 1.0f,
                        respawnSeconds: 900f)),

                // Fase 2 — Vael-Mora: Vael — O Mestre do Tempo / Guardião do Cristal (Lv. 26)
                // 1x = CrystalGuardian (39000 HP, 900 Ward); 2x = Vael completo (105000 HP, 1800 Ward).
                new BossEncounterProfile(
                    canonicalId: IdVaelMoraVael,
                    aliasIds: new[]
                    {
                        "vm_boss_vael",
                        "boss_guardiao_cristal",
                        "crystal_guardian"
                    },
                    displayNamePt: "Vael — O Mestre do Tempo",
                    displayNameEn: "Vael — Master of Time",
                    modelResourcePath: "Models/VaelMora/boss_guardiao_cristal",
                    portraitResourcePath: "Textures/UI/Portraits/portrait_boss_guardiao_cristal",
                    isWorldBoss: true,
                    encounter1x: new BossTierStats(
                        BossEncounterTier.Encounter1x,
                        level: MapDepthLevelRules.Phase2VaelLevel,
                        maxHp: 39000,
                        maxMp: 114,
                        atk: 228,
                        mag: 213,
                        def: 87,
                        ward: 900,
                        damageMultiplier: 1.0f,
                        visualScaleMultiplier: 1.0f,
                        recoverySpeedMultiplier: 1.0f,
                        extraAddsMultiplier: 1.0f,
                        respawnSeconds: 900f),
                    rematch2x: new BossTierStats(
                        BossEncounterTier.Rematch2x,
                        level: MapDepthLevelRules.Phase2VaelLevel,
                        maxHp: 105000,
                        maxMp: 171,
                        atk: 308,
                        mag: 288,
                        def: 113,
                        ward: 1800,
                        damageMultiplier: 1.35f,
                        visualScaleMultiplier: 1.15f,
                        recoverySpeedMultiplier: 1.0f,
                        extraAddsMultiplier: 1.0f,
                        respawnSeconds: 900f))
            };

            Profiles = new ReadOnlyCollection<BossEncounterProfile>(list);
            Lookup = new Dictionary<string, BossEncounterProfile>(StringComparer.OrdinalIgnoreCase);

            foreach (var profile in list)
            {
                Lookup[profile.CanonicalId] = profile;
                for (int i = 0; i < profile.AliasIds.Count; i++)
                {
                    string alias = profile.AliasIds[i];
                    if (!Lookup.ContainsKey(alias))
                        Lookup[alias] = profile;
                }
            }
        }

        public static IReadOnlyList<BossEncounterProfile> All => Profiles;

        public static bool TryGet(string idOrAlias, out BossEncounterProfile profile)
        {
            if (string.IsNullOrWhiteSpace(idOrAlias))
            {
                profile = null;
                return false;
            }
            return Lookup.TryGetValue(idOrAlias.Trim(), out profile);
        }

        public static BossEncounterProfile GetRequired(string idOrAlias)
        {
            if (TryGet(idOrAlias, out var profile))
                return profile;
            throw new KeyNotFoundException($"Boss encounter profile not found for id/alias '{idOrAlias}'.");
        }

        public static BossTierStats GetStats(string idOrAlias, BossEncounterTier tier = BossEncounterTier.Encounter1x)
            => GetRequired(idOrAlias).ForTier(tier);

        public static string Canonicalize(string idOrAlias)
            => TryGet(idOrAlias, out var profile) ? profile.CanonicalId : idOrAlias;
    }
}
