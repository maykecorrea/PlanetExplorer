using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Monsters
{
    public sealed class MonsterSkillSpec
    {
        public string SkillId;
        public string DisplayName;
        public float DamageMultiplier;    // multiplicador sobre o ATK do monstro
        public float RangeMeters;         // alcance para disparar
        public float AoeRadiusMeters;     // 0 = alvo único, >0 = área circular/cone
        public float CooldownSeconds;
        public float TelegraphSeconds;    // telegrafia visível no chão antes do impacto
        public string StatusEffect;       // ex: "Slow", "Burn", "Poison", "Knockback", "Stun", "None"
        public string VfxSpriteKey;       // prefixo em Resources/VFX/MonsterSkills/<key>_a1..a8
        public string IconResourcePath;   // Resources/Textures/UI/Skills/Monsters/icon_<key>
        public string SheetResourcePath;  // Resources/VFX/MonsterSkills/<key>_sheet4x2
        public string AnimClipName;       // "skill" ou "skill2"
        public float ColorR, ColorG, ColorB;
    }

    public sealed class MonsterCombatProfile
    {
        public string AssetId;
        public string SpeciesId;
        public string DisplayName;
        public string ModelResourcePath;
        public string TexturePrefix;
        public string AnatomyArchetype;
        public string AssignedBiome;
        public bool IsPhase1;
        public bool IsGeneral;
        public int RecommendedLevel;
        public float TargetHeightMeters;
        public float MoveSpeed;
        public float NormalHitDamageMultiplier;
        public float NormalHitRangeMeters;
        public float NormalHitCooldownSeconds;
        public MonsterSkillSpec PrimarySkill;
        public MonsterSkillSpec SecondarySkill; // não-nulo apenas para Generais (2 skills + hit normal)
    }

    /// <summary>
    /// Catálogo canônico de combate, skills, animações e sprites VFX dos 17 monstros rigados
    /// (11 da 1ª fase em Khar-Dûn Cenário A + 6 da 2ª fase preparados para Vael-Mora/Fase 2).
    /// Coletor Dourado (Jackpot Goblin, 4.zip) propositalmente NÃO entra aqui: ele nunca ataca.
    /// </summary>
    public static class MonsterSkillCatalog
    {
        public const string GeneralDragonAssetId = "monster_dragao_tres_cabecas";
        public const string GeneralDragonSocketName = "Socket_General_Pedreira_Dragao3Cabecas";

        public static readonly IReadOnlyList<MonsterCombatProfile> AllProfiles = new List<MonsterCombatProfile>
        {
            // ==================== FASE 1 — KHAR-DÛN CENÁRIO A (11 MONSTROS) ====================
            new MonsterCombatProfile
            {
                AssetId = "monster_sapo_automato", SpeciesId = "khardun_sapo_automato",
                DisplayName = "Sapo Autômato do Oásis", ModelResourcePath = "Models/KharDun/monster_sapo_automato",
                TexturePrefix = "Textures/KharDun/monster_sapo_automato", AnatomyArchetype = "frog",
                AssignedBiome = "Oásis da Miragem", IsPhase1 = true, IsGeneral = false,
                RecommendedLevel = 2, TargetHeightMeters = 1.35f, MoveSpeed = 4.6f,
                NormalHitDamageMultiplier = 1.0f, NormalHitRangeMeters = 2.6f, NormalHitCooldownSeconds = 1.65f,
                PrimarySkill = MakeSkill("ms_sapo_onda_safira", "Onda de Safira", 1.55f, 4.8f, 3.2f, 6.5f, 0.75f, "Slow", "skill", 0.16f, 0.75f, 1.0f)
            },
            new MonsterCombatProfile
            {
                AssetId = "monster_garca_mecanica", SpeciesId = "khardun_garca_mecanica",
                DisplayName = "Ave Relojoeira do Oásis", ModelResourcePath = "Models/KharDun/monster_garca_mecanica",
                TexturePrefix = "Textures/KharDun/monster_garca_mecanica", AnatomyArchetype = "bird",
                AssignedBiome = "Oásis da Miragem", IsPhase1 = true, IsGeneral = false,
                RecommendedLevel = 3, TargetHeightMeters = 2.05f, MoveSpeed = 5.4f,
                NormalHitDamageMultiplier = 1.0f, NormalHitRangeMeters = 3.0f, NormalHitCooldownSeconds = 1.45f,
                PrimarySkill = MakeSkill("ms_garca_rasante_relojoeiro", "Rasante Relojoeiro", 1.65f, 6.5f, 2.6f, 7.0f, 0.70f, "Bleed", "skill", 0.96f, 0.76f, 0.31f)
            },
            new MonsterCombatProfile
            {
                AssetId = GeneralDragonAssetId, SpeciesId = "khardun_general_dragao_tres_cabecas",
                DisplayName = "General Hidra-Dragão de 3 Cabeças", ModelResourcePath = "Models/KharDun/monster_dragao_tres_cabecas",
                TexturePrefix = "Textures/KharDun/monster_dragao_tres_cabecas", AnatomyArchetype = "hydra3",
                AssignedBiome = "Pedreira do General", IsPhase1 = true, IsGeneral = true,
                RecommendedLevel = 7, TargetHeightMeters = 3.40f, MoveSpeed = 4.4f,
                NormalHitDamageMultiplier = 1.25f, NormalHitRangeMeters = 4.2f, NormalHitCooldownSeconds = 1.85f,
                PrimarySkill = MakeSkill("ms_hidra_sopro_triplo", "Sopro Triplo da Forja", 2.15f, 8.5f, 4.2f, 7.5f, 1.05f, "Burn", "skill", 1.0f, 0.58f, 0.14f),
                SecondarySkill = MakeSkill("ms_hidra_cataclismo_engrenagem", "Cataclismo das Engrenagens", 2.65f, 6.5f, 5.6f, 12.0f, 1.35f, "Knockback", "skill2", 0.95f, 0.68f, 0.18f)
            },
            new MonsterCombatProfile
            {
                AssetId = "monster_planta_carnivora", SpeciesId = "khardun_planta_carnivora",
                DisplayName = "Planta Carnívora da Fenda", ModelResourcePath = "Models/KharDun/monster_planta_carnivora",
                TexturePrefix = "Textures/KharDun/monster_planta_carnivora", AnatomyArchetype = "plant",
                AssignedBiome = "Jardim Hostil", IsPhase1 = true, IsGeneral = false,
                RecommendedLevel = 1, TargetHeightMeters = 1.85f, MoveSpeed = 3.8f,
                NormalHitDamageMultiplier = 1.0f, NormalHitRangeMeters = 2.6f, NormalHitCooldownSeconds = 1.75f,
                PrimarySkill = MakeSkill("ms_planta_esporo_acido", "Mordida de Esporo Ácido", 1.45f, 4.2f, 2.8f, 6.0f, 0.75f, "Poison", "skill", 0.76f, 0.18f, 0.60f)
            },
            new MonsterCombatProfile
            {
                AssetId = "monster_golem_cogumelo", SpeciesId = "khardun_golem_cogumelo",
                DisplayName = "Golem-Cogumelo Rúnico", ModelResourcePath = "Models/KharDun/monster_golem_cogumelo",
                TexturePrefix = "Textures/KharDun/monster_golem_cogumelo", AnatomyArchetype = "golem",
                AssignedBiome = "Clareira de Esporos", IsPhase1 = true, IsGeneral = false,
                RecommendedLevel = 2, TargetHeightMeters = 2.25f, MoveSpeed = 3.6f,
                NormalHitDamageMultiplier = 1.15f, NormalHitRangeMeters = 2.9f, NormalHitCooldownSeconds = 2.0f,
                PrimarySkill = MakeSkill("ms_golem_micelio_runico", "Pulso de Micélio Rúnico", 1.70f, 4.5f, 3.8f, 8.0f, 0.95f, "Slow", "skill", 0.24f, 0.88f, 0.96f)
            },
            new MonsterCombatProfile
            {
                AssetId = "monster_vespa_mecanica", SpeciesId = "khardun_vespa_mecanica",
                DisplayName = "Vespa Mecânica Cristalina", ModelResourcePath = "Models/KharDun/monster_vespa_mecanica",
                TexturePrefix = "Textures/KharDun/monster_vespa_mecanica", AnatomyArchetype = "wasp",
                AssignedBiome = "Pináculos de Cristal", IsPhase1 = true, IsGeneral = false,
                RecommendedLevel = 3, TargetHeightMeters = 1.55f, MoveSpeed = 5.6f,
                NormalHitDamageMultiplier = 0.95f, NormalHitRangeMeters = 2.8f, NormalHitCooldownSeconds = 1.35f,
                PrimarySkill = MakeSkill("ms_vespa_enxame_cristal", "Rajada de Ferroada Cristalina", 1.50f, 7.0f, 2.2f, 6.0f, 0.65f, "Shock", "skill", 0.35f, 0.86f, 1.0f)
            },
            new MonsterCombatProfile
            {
                AssetId = "monster_dragaozinho_cristal", SpeciesId = "khardun_dragaozinho_cristal",
                DisplayName = "Dragãozinho de Cristal Jade", ModelResourcePath = "Models/KharDun/monster_dragaozinho_cristal",
                TexturePrefix = "Textures/KharDun/monster_dragaozinho_cristal", AnatomyArchetype = "wyvern",
                AssignedBiome = "Pináculos de Cristal", IsPhase1 = true, IsGeneral = false,
                RecommendedLevel = 4, TargetHeightMeters = 1.85f, MoveSpeed = 5.3f,
                NormalHitDamageMultiplier = 1.05f, NormalHitRangeMeters = 3.1f, NormalHitCooldownSeconds = 1.55f,
                PrimarySkill = MakeSkill("ms_dragaozinho_cristal_jade", "Sopro de Cristal Jade", 1.75f, 6.5f, 3.4f, 7.5f, 0.85f, "Chill", "skill", 0.24f, 0.92f, 0.65f)
            },
            new MonsterCombatProfile
            {
                AssetId = "monster_olho_cosmico", SpeciesId = "khardun_olho_cosmico",
                DisplayName = "Olho Cósmico da Fenda", ModelResourcePath = "Models/KharDun/monster_olho_cosmico",
                TexturePrefix = "Textures/KharDun/monster_olho_cosmico", AnatomyArchetype = "eye",
                AssignedBiome = "Praça do Obelisco Cósmico", IsPhase1 = true, IsGeneral = false,
                RecommendedLevel = 4, TargetHeightMeters = 1.90f, MoveSpeed = 4.5f,
                NormalHitDamageMultiplier = 1.0f, NormalHitRangeMeters = 5.5f, NormalHitCooldownSeconds = 1.70f,
                PrimarySkill = MakeSkill("ms_olho_fenda_solar", "Olhar da Fenda Solar", 1.85f, 8.0f, 3.6f, 8.0f, 0.95f, "Burn", "skill", 1.0f, 0.45f, 0.10f)
            },
            new MonsterCombatProfile
            {
                AssetId = "monster_cavaleiro_espectral", SpeciesId = "khardun_cavaleiro_espectral",
                DisplayName = "Cavaleiro Espectral do Obelisco", ModelResourcePath = "Models/KharDun/monster_cavaleiro_espectral",
                TexturePrefix = "Textures/KharDun/monster_cavaleiro_espectral", AnatomyArchetype = "biped",
                AssignedBiome = "Praça do Obelisco Cósmico", IsPhase1 = true, IsGeneral = false,
                RecommendedLevel = 5, TargetHeightMeters = 2.10f, MoveSpeed = 5.1f,
                NormalHitDamageMultiplier = 1.10f, NormalHitRangeMeters = 2.9f, NormalHitCooldownSeconds = 1.50f,
                PrimarySkill = MakeSkill("ms_cavaleiro_corte_vazio", "Corte do Vazio Espectral", 1.80f, 4.5f, 3.0f, 7.0f, 0.75f, "ArmorBreak", "skill", 0.65f, 0.43f, 1.0f)
            },
            new MonsterCombatProfile
            {
                AssetId = "monster_juggernaut_blindado", SpeciesId = "khardun_juggernaut_blindado",
                DisplayName = "Juggernaut Blindado do Bastião", ModelResourcePath = "Models/KharDun/monster_juggernaut_blindado",
                TexturePrefix = "Textures/KharDun/monster_juggernaut_blindado", AnatomyArchetype = "biped",
                AssignedBiome = "Bastião Quebrado", IsPhase1 = true, IsGeneral = false,
                RecommendedLevel = 6, TargetHeightMeters = 2.65f, MoveSpeed = 4.0f,
                NormalHitDamageMultiplier = 1.20f, NormalHitRangeMeters = 3.2f, NormalHitCooldownSeconds = 2.05f,
                PrimarySkill = MakeSkill("ms_juggernaut_martelo_catedral", "Impacto da Catedral", 2.00f, 4.6f, 4.0f, 8.5f, 1.05f, "Stun", "skill", 0.92f, 0.72f, 0.25f)
            },
            new MonsterCombatProfile
            {
                AssetId = "monster_escorpiao_cristal", SpeciesId = "khardun_crystal_scorpion",
                DisplayName = "Escorpião de Cristal das Dunas", ModelResourcePath = "Models/KharDun/monster_escorpiao_cristal",
                TexturePrefix = "Textures/KharDun/monster_escorpiao_cristal", AnatomyArchetype = "scorpion",
                AssignedBiome = "Dunas & Jardim Hostil", IsPhase1 = true, IsGeneral = false,
                RecommendedLevel = 2, TargetHeightMeters = 1.40f, MoveSpeed = 4.65f,
                NormalHitDamageMultiplier = 1.05f, NormalHitRangeMeters = 2.7f, NormalHitCooldownSeconds = 1.55f,
                PrimarySkill = MakeSkill("ms_escorpiao_cauda_prisma", "Ferroada Prismática", 1.65f, 4.4f, 2.6f, 6.5f, 0.75f, "Poison", "skill", 0.33f, 0.94f, 0.98f)
            },

            // ==================== FASE 2 — PREPARADOS (NÃO COLOCADOS NA 1ª FASE) ====================
            new MonsterCombatProfile
            {
                AssetId = "monster_f2_general_carapaca", SpeciesId = "fase2_general_carapaca",
                DisplayName = "General Carapaça de Safira", ModelResourcePath = "Models/Fase2/monster_f2_general_carapaca",
                TexturePrefix = "Textures/Fase2/monster_f2_general_carapaca", AnatomyArchetype = "gorilla",
                AssignedBiome = "Fase 2 — Fronteira & Caverna (Lv. 20–25)", IsPhase1 = false, IsGeneral = true,
                RecommendedLevel = 22, TargetHeightMeters = 3.10f, MoveSpeed = 4.5f,
                NormalHitDamageMultiplier = 1.25f, NormalHitRangeMeters = 3.8f, NormalHitCooldownSeconds = 1.85f,
                PrimarySkill = MakeSkill("ms_f2_carapaca_terremoto", "Terremoto de Safira", 2.10f, 5.5f, 4.6f, 8.0f, 1.05f, "Knockback", "skill", 0.22f, 0.55f, 1.0f),
                SecondarySkill = MakeSkill("ms_f2_carapaca_muralha", "Couraça Cristalina", 1.50f, 4.0f, 4.2f, 12.0f, 0.90f, "Shield", "skill2", 0.20f, 0.72f, 1.0f)
            },
            new MonsterCombatProfile
            {
                AssetId = "monster_f2_colosso_dourado", SpeciesId = "fase2_colosso_dourado",
                DisplayName = "Colosso de Âmbar", ModelResourcePath = "Models/Fase2/monster_f2_colosso_dourado",
                TexturePrefix = "Textures/Fase2/monster_f2_colosso_dourado", AnatomyArchetype = "gorilla",
                AssignedBiome = "Fase 2 — Parte Inicial (Lv. 17–20)", IsPhase1 = false, IsGeneral = false,
                RecommendedLevel = 18, TargetHeightMeters = 2.50f, MoveSpeed = 4.3f,
                NormalHitDamageMultiplier = 1.15f, NormalHitRangeMeters = 3.2f, NormalHitCooldownSeconds = 1.85f,
                PrimarySkill = MakeSkill("ms_f2_colosso_erupcao_ouro", "Erupção de Âmbar", 1.80f, 5.0f, 3.6f, 7.5f, 0.90f, "ArmorBreak", "skill", 0.96f, 0.67f, 0.14f)
            },
            new MonsterCombatProfile
            {
                AssetId = "monster_f2_guerreiro_arvore", SpeciesId = "fase2_guerreiro_arvore",
                DisplayName = "Guerreiro Árvore Cristalina", ModelResourcePath = "Models/Fase2/monster_f2_guerreiro_arvore",
                TexturePrefix = "Textures/Fase2/monster_f2_guerreiro_arvore", AnatomyArchetype = "gorilla",
                AssignedBiome = "Fase 2 — Floresta (Lv. 20)", IsPhase1 = false, IsGeneral = false,
                RecommendedLevel = 20, TargetHeightMeters = 2.45f, MoveSpeed = 4.2f,
                NormalHitDamageMultiplier = 1.10f, NormalHitRangeMeters = 3.1f, NormalHitCooldownSeconds = 1.80f,
                PrimarySkill = MakeSkill("ms_f2_arvore_raizes", "Avanço das Raízes", 1.75f, 5.5f, 3.4f, 7.5f, 0.85f, "Root", "skill", 0.25f, 0.76f, 0.96f)
            },
            new MonsterCombatProfile
            {
                AssetId = "monster_f2_mago_arvore", SpeciesId = "fase2_mago_arvore",
                DisplayName = "Mago Árvore Arcano", ModelResourcePath = "Models/Fase2/monster_f2_mago_arvore",
                TexturePrefix = "Textures/Fase2/monster_f2_mago_arvore", AnatomyArchetype = "biped",
                AssignedBiome = "Fase 2 — Floresta (Lv. 20)", IsPhase1 = false, IsGeneral = false,
                RecommendedLevel = 20, TargetHeightMeters = 2.25f, MoveSpeed = 4.4f,
                NormalHitDamageMultiplier = 1.0f, NormalHitRangeMeters = 6.5f, NormalHitCooldownSeconds = 1.70f,
                PrimarySkill = MakeSkill("ms_f2_mago_orbita_arcana", "Órbita da Floresta", 1.85f, 8.5f, 3.8f, 8.0f, 0.95f, "Slow", "skill", 0.35f, 0.88f, 1.0f)
            },
            new MonsterCombatProfile
            {
                AssetId = "monster_f2_robo_sentinela", SpeciesId = "fase2_robo_sentinela",
                DisplayName = "Robô Sentinela Rubi", ModelResourcePath = "Models/Fase2/monster_f2_robo_sentinela",
                TexturePrefix = "Textures/Fase2/monster_f2_robo_sentinela", AnatomyArchetype = "hover_bot",
                AssignedBiome = "Fase 2 — Parte Inicial (Lv. 17–20)", IsPhase1 = false, IsGeneral = false,
                RecommendedLevel = 19, TargetHeightMeters = 2.00f, MoveSpeed = 5.0f,
                NormalHitDamageMultiplier = 1.0f, NormalHitRangeMeters = 6.0f, NormalHitCooldownSeconds = 1.55f,
                PrimarySkill = MakeSkill("ms_f2_robo_varredura_laser", "Varredura Rubi", 1.80f, 8.5f, 3.0f, 7.0f, 0.80f, "Burn", "skill", 1.0f, 0.16f, 0.41f)
            },
            new MonsterCombatProfile
            {
                AssetId = "monster_f2_soldado_serpente", SpeciesId = "fase2_soldado_serpente",
                DisplayName = "Soldado Serpente Real", ModelResourcePath = "Models/Fase2/monster_f2_soldado_serpente",
                TexturePrefix = "Textures/Fase2/monster_f2_soldado_serpente", AnatomyArchetype = "naga",
                AssignedBiome = "Fase 2 — Setor das Cobras (Lv. 22)", IsPhase1 = false, IsGeneral = false,
                RecommendedLevel = 22, TargetHeightMeters = 2.30f, MoveSpeed = 5.2f,
                NormalHitDamageMultiplier = 1.10f, NormalHitRangeMeters = 3.4f, NormalHitCooldownSeconds = 1.50f,
                PrimarySkill = MakeSkill("ms_f2_serpente_lanca_veneno", "Lança da Naja Real", 1.90f, 6.0f, 2.8f, 7.0f, 0.75f, "Poison", "skill", 0.18f, 0.84f, 0.75f)
            }
        };

        private static readonly Dictionary<string, MonsterCombatProfile> _byKey = BuildIndex();

        private static Dictionary<string, MonsterCombatProfile> BuildIndex()
        {
            var d = new Dictionary<string, MonsterCombatProfile>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in AllProfiles)
            {
                if (!string.IsNullOrEmpty(p.AssetId)) d[p.AssetId] = p;
                if (!string.IsNullOrEmpty(p.SpeciesId)) d[p.SpeciesId] = p;
            }
            return d;
        }

        public static bool TryGetProfile(string assetOrSpeciesId, out MonsterCombatProfile profile)
        {
            profile = null;
            if (string.IsNullOrEmpty(assetOrSpeciesId)) return false;
            if (_byKey.TryGetValue(assetOrSpeciesId, out profile)) return true;
            foreach (var p in AllProfiles)
            {
                if (assetOrSpeciesId.IndexOf(p.AssetId, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    assetOrSpeciesId.IndexOf(p.SpeciesId, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    profile = p;
                    return true;
                }
            }
            return false;
        }

        public static bool IsPhase1CustomMonster(string nameOrAsset)
            => TryGetProfile(nameOrAsset, out var p) && p.IsPhase1;

        public static int TotalSkillCount()
        {
            int count = 0;
            foreach (var p in AllProfiles)
            {
                if (p.PrimarySkill != null) count++;
                if (p.SecondarySkill != null) count++;
            }
            return count;
        }

        private static MonsterSkillSpec MakeSkill(
            string key, string displayName, float dmgMul, float rangeM, float aoeM,
            float cdSec, float teleSec, string status, string clip, float r, float g, float b)
        {
            return new MonsterSkillSpec
            {
                SkillId = key,
                DisplayName = displayName,
                DamageMultiplier = dmgMul,
                RangeMeters = rangeM,
                AoeRadiusMeters = aoeM,
                CooldownSeconds = cdSec,
                TelegraphSeconds = teleSec,
                StatusEffect = status,
                VfxSpriteKey = key,
                IconResourcePath = "Textures/UI/Skills/Monsters/icon_" + key,
                SheetResourcePath = "VFX/MonsterSkills/" + key + "_sheet4x2",
                AnimClipName = clip,
                ColorR = r, ColorG = g, ColorB = b
            };
        }
    }
}
