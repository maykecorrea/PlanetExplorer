using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Dados resolvidos de um slot (0..7) da Barra de Habilidades da Classe Ativa no HUD.
    /// Garante a regra absoluta: SOMENTE habilidades conectadas à classe do personagem aparecem na barra,
    /// com Cooldown (CD) escalonado pela força (somente a habilidade básica tem CD = 0s).
    /// </summary>
    public sealed class ClassSkillBarSlotData
    {
        public int SlotIndex;
        public bool HasSkill;
        public string SkillId = "";
        public string ShortLabel = "";
        /// <summary>Rótulo curto em inglês (a HUD escolhe pelo idioma; o PT é o <see cref="ShortLabel"/>).</summary>
        public string ShortLabelEn = "";
        public string DisplayName = "";
        public string Description = "";
        public string OwnerClassId = "";
        public string OwnerClassName = "";
        public string IconKey = "";
        public int RequiredLevel = 1;
        public bool IsUnlocked;
        /// <summary>True quando o herói já tem o nível exigido, mas ainda não desbloqueou (Rank 0) na Árvore de Habilidades.</summary>
        public bool RequiresSkillTreeUnlock;
        public bool IsBasicFreeSkill;
        public int MpCost;
        public int TpCost;
        public float CooldownTotalSeconds;
        public float CooldownRemainingSeconds;
        /// <summary>Denominador da varredura radial do HUD (1,0s quando apenas o GCD está ativo; senão CooldownTotalSeconds).</summary>
        public float ActiveCooldownDisplayTotalSeconds;
        public bool IsGlobalCooldownOnly;
        public float PowerMultiplier = 1.0f;
        public int RangeMax = 1;
        public bool IsHeal;
        public bool IsSelfOrPartyBuff;
        public bool IsAreaOfEffect;
        public bool AppliesKnockback;
        public ElementType Element = ElementType.Physical;
        public StatusEffectType InflictsStatus = StatusEffectType.None;
        /// <summary>Físico / Mágico / Misto (Cura/Suporte quando não causa dano) — mesma classificação da árvore.</summary>
        public SkillDamageType DamageType = SkillDamageType.Physical;
        /// <summary>
        /// True se a habilidade só resolve na arena tática (grid). Na exploração do mapa o uso deve
        /// avisar com <c>hotbar.tactical_only</c> em vez de falhar em silêncio.
        /// </summary>
        public bool IsTacticalOnly;
        public float BaseCastSeconds;
        public float CastTimeSeconds;
        public CastMovementMode CastMovementMode = CastMovementMode.Full;
        public string CastAnimationSchool = "";
        public bool CancelOnMove;

        public bool HasCastTime => CastTimeSeconds > 0.01f;
        public bool IsOnCooldown => CooldownRemainingSeconds > 0.05f;
        public string LockReasonPt => RequiresSkillTreeUnlock
            ? $"{DisplayName} não foi desbloqueada — evolua na aba Magias."
            : $"{DisplayName} libera no Nv.{RequiredLevel} (aba Magias).";
        public float CooldownFraction
        {
            get
            {
                float denom = ActiveCooldownDisplayTotalSeconds > 0.01f ? ActiveCooldownDisplayTotalSeconds : CooldownTotalSeconds;
                return (denom > 0.01f && CooldownRemainingSeconds > 0f)
                    ? Math.Max(0f, Math.Min(1f, CooldownRemainingSeconds / denom))
                    : 0f;
            }
        }
    }

    /// <summary>
    /// Núcleo oficial da Classe Base do Protagonista (`herdeiro_anu` — Príncipe/Princesa de ANU),
    /// da Política Global de Cooldown Escalonado por Força e do Resolvedor Estrito da Barra de 8 Skills.
    /// </summary>
    public static class ClassSkillBarAndCooldownSystem
    {
        public const string ProtagonistClassId = "herdeiro_anu";
        public const string ProtagonistClassDisplayName = "Herdeiro de ANU";
        public const string ProtagonistClassDisplayNameFemale = "Herdeira de ANU";

        public static string ProtagonistClassDisplayNameFor(bool isFemale) =>
            isFemale ? ProtagonistClassDisplayNameFemale : ProtagonistClassDisplayName;

        public static string BearerHonorific(bool isFemale) =>
            isFemale ? "Portadora de ANU" : "Portador de ANU";

        /// <summary>
        /// Skills that only resolve on the tactical arena grid. Class-bar skills with a world
        /// delivery path return false. A slot may also set <see cref="ClassSkillBarSlotData.IsTacticalOnly"/>.
        /// </summary>
        public static bool IsTacticalOnlySkill(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId)) return false;
            return false;
        }

        public static bool IsTacticalOnly(ClassSkillBarSlotData slot)
        {
            if (slot == null || !slot.HasSkill) return false;
            return slot.IsTacticalOnly || IsTacticalOnlySkill(slot.SkillId);
        }

        /// <summary>Reason to block a world/exploration cast, or null if the slot may proceed.</summary>
        public static string WorldUseBlockReason(ClassSkillBarSlotData slot, PlanetDiscover.Core.GameLanguage language)
        {
            if (!IsTacticalOnly(slot)) return null;
            return PlanetDiscover.Core.LocalizationCatalog.Get("hotbar.tactical_only", language);
        }

        public static bool IsProtagonistClassName(string className)
        {
            if (string.IsNullOrWhiteSpace(className)) return false;
            return className.Equals(ProtagonistClassDisplayName, StringComparison.OrdinalIgnoreCase)
                || className.Equals(ProtagonistClassDisplayNameFemale, StringComparison.OrdinalIgnoreCase)
                || className.Equals(ProtagonistClassId, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Título de classe na HUD/ficha: Herdeiro/Herdeira de ANU conforme o gênero do herói.</summary>
        public static string DisplayClassTitle(string className, bool isFemale)
        {
            if (string.IsNullOrWhiteSpace(className) || IsProtagonistClassName(className))
                return ProtagonistClassDisplayNameFor(isFemale);
            return className;
        }

        public static string ClassBadgeText(string className, bool isFemale) =>
            "✦ " + DisplayClassTitle(className, isFemale).ToUpperInvariant();
        public const int MaxBarSlots = 8;

        /// <summary>Regra universal: TODA habilidade ativa (mesmo as básicas iniciais) custa no mínimo 5 MP.</summary>
        public const int MinBasicMpCost = 5;

        /// <summary>Regra universal: TODA habilidade ativa (mesmo as básicas iniciais) tem no mínimo 1s de recarga.</summary>
        public const float MinBasicCooldownSeconds = 1f;

        private static readonly HashSet<string> BasicStarterSkillIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "anu_corte_soberano",
            "skill_basic_strike",
            "suc_rush"
        };

        /// <summary>
        /// Mapeamento garantido das 8 skills do Herdeiro de ANU para ícones 256×256 já existentes em Resources/Textures/UI/Skills/.
        /// </summary>
        public static readonly Dictionary<string, string> ProtagonistSkillIconAliases =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["anu_corte_soberano"]      = "skill_basic_strike",
                ["anu_lamina_astral"]       = "leg_orl_solar_cleave",
                ["anu_passo_dimensional"]   = "esp_shadow_step",
                ["anu_terceiro_olho"]       = "lum_shell",
                ["anu_quebra_casulo"]       = "van_titan_slam",
                ["anu_ressonancia_cristal"] = "lum_restore",
                ["anu_julgamento_anu"]      = "leg_orl_trinity_blade",
                ["anu_espiral_borboleta"]   = "ora_temporal_collapse",
                ["eter_campo_gravidade"]    = "ter_tectonic",
                ["eter_corrente_astral"]    = "skill_volt_chain",
                ["eter_cadeia_entropia"]    = "arc_18_espectro_fase",
                ["eter_meteoro_dual"]       = "skill_meteor_drop",
                // Novas habilidades M3b1 (56): coreografia 3D & arte de amuleto T6 sincronizadas sem afetar ícones únicos de skill!
                ["anu_convergencia_prismatica"] = "lum_holy",
                ["anu_singularidade_soberana"]  = "ora_temporal_collapse",
                ["suc_magnet_barricade"]        = "suc_salve",
                ["suc_scrap_nova_burst"]        = "suc_stone",
                ["alq_cryo_catalyst"]           = "alq_purif",
                ["alq_mutagen_geyser"]          = "alq_desfib",
                ["van_aegis_fortress"]          = "van_rend_st",
                ["van_seismic_cataclysm"]       = "van_rend_eq",
                ["ati_ricochet_salvo"]          = "ati_carga",
                ["ati_orbital_rail_prism"]      = "ati_carga",
                ["saq_mirage_feint"]            = "saq_steal",
                ["saq_vault_breaker"]           = "saq_charm",
                ["psi_resonance_shatter"]       = "psi_debuffs",
                ["psi_astral_singularity"]      = "psi_petrify",
                ["cro_time_barrier"]            = "cro_grav_util",
                ["cro_gravity_inversion"]       = "cro_grav",
                ["ter_magma_vent"]              = "ter_biomas",
                ["ter_zero_g_crystal_bloom"]    = "ter_biomas",
                ["lan_sonic_dive"]              = "lan_jump",
                ["lan_hypervelocity_lance"]     = "lan_jump",
                ["emi_harmonic_decree"]         = "emi_freq",
                ["emi_sovereign_aegis"]         = "emi_rec",
                ["ron_cryo_iaido"]              = "ron_atk",
                ["ron_phantom_zanshin"]         = "ron_sup",
                ["esp_phase_decoy_slash"]       = "esp_throw",
                ["esp_wormhole_ambush"]         = "esp_throw",
                ["sin_sonic_crescendo"]         = "sin_song",
                ["sin_celestial_choir"]         = "sin_song",
                ["tec_prism_pirouette"]         = "tec_dance",
                ["tec_tidal_veil"]              = "tec_dance",
                ["hol_hardlight_bulwark"]       = "hol_mimic",
                ["hol_prism_refraction"]        = "hol_mimic",
                ["cav_abyssal_crescent"]        = "cav_rupt",
                ["cav_singularity_fold"]        = "cav_colap",
                ["nuc_celestial_ascension"]     = "lum_holy",
                ["lum_sol_retrogrado"]          = "lum_restore",
                ["nuc_antimatter_orbit"]        = "cro_meteor",
                ["ora_chrono_rewind_strike"]    = "ora_echo_cast",
                ["arc_antimatter_collapse"]     = "arc_flare",
                ["leg_pal_solar_bastion"]       = "leg_pal_split",
                ["leg_pal_seraph_ascension"]    = "leg_pal_nova",
                ["leg_orl_phantom_iaido"]       = "leg_orl_all",
                ["leg_orl_rift_dominion"]       = "leg_orl_all",
                ["leg_mus_sonic_snare"]         = "leg_mus_leg",
                ["leg_mus_rail_prism"]          = "leg_mus_arm",
                ["leg_beo_hex_nullifier"]       = "leg_beo_dispel",
                ["leg_beo_void_verdict"]        = "leg_beo_shock",
                ["leg_rei_tidal_surge"]         = "leg_rei_breath",
                ["leg_rei_magma_ascent"]        = "leg_rei_holy",
                ["leg_mel_cryo_fracture"]       = "leg_mel_crush",
                ["leg_mel_gravity_crush"]       = "leg_mel_crush",
                ["leg_cld_sonic_climhazzard"]   = "leg_cld_braver",
                ["leg_cld_portal_finisher"]     = "leg_cld_ult",
                ["leg_gem_prism_harmony"]       = "leg_gem_storm",
                ["leg_gem_antimatter_twin"]     = "leg_gem_storm",
                ["leg_bal_tidal_grapeshot"]     = "leg_bal_barrage",
                ["leg_bal_sky_broadside"]       = "leg_bal_snipe"
            };

        /// <summary>
        /// Retorna true se a habilidade for a habilidade básica inicial da classe (desbloqueada por padrão no slot 1,
        /// com custo mínimo de 5 MP e recarga mínima de 1s).
        /// </summary>
        public static bool IsBasicFreeSkill(string skillId, int slotIndex = -1, int mpCost = 0)
        {
            if (!string.IsNullOrEmpty(skillId) && BasicStarterSkillIds.Contains(skillId))
                return true;
            // Auditoria de cooldowns: SOMENTE ataques básicos oficiais usam a cadência básica (CD 1s, 5 MP).
            // Habilidades especiais (ex.: Sopros Dracônicos, Lâmina Sanguínea, Impacto Giratório,
            // Fratura Tectônica, Espelhamento Quântico) mantêm seu cooldown completo escalonado (>= 5s).
            if (string.IsNullOrEmpty(skillId) && slotIndex == 0 && mpCost <= MinBasicMpCost)
                return true;
            return false;
        }

        /// <summary>
        /// Calcula o Cooldown oficial (em segundos) escalonado pela força/nível/custo da habilidade.
        /// Quanto mais forte a habilidade, maior o Cooldown:
        /// - Básica inicial: 1s (e mínimo 5 MP)
        /// - Tier I (Lv.1-5 / leve): 5s - 8s
        /// - Tier II (Lv.6-15 / tática): 10s - 16s
        /// - Tier III (Lv.16-30 / forte/AoE/cura): 20s - 28s
        /// - Tier IV (Lv.35-65 / assinatura/WS): 35s - 48s
        /// - Tier V (Lv.70+ / Ultimate): 60s - 85s
        /// </summary>
        public static float ComputeScaledCooldownSeconds(
            string skillId,
            int requiredLevel,
            int mpCost,
            float powerMultiplier = 1.0f,
            bool isUltimateOrAoe = false,
            int slotIndex = -1)
        {
            if (IsBasicFreeSkill(skillId, slotIndex, mpCost))
                return MinBasicCooldownSeconds;

            // Cooldowns calibrados manualmente das 8 skills do Herdeiro de ANU
            if (!string.IsNullOrEmpty(skillId))
            {
                switch (skillId.ToLowerInvariant())
                {
                    case "anu_corte_soberano":      return MinBasicCooldownSeconds;
                    case "anu_lamina_astral":       return 5f;
                    case "anu_passo_dimensional":   return 10f;
                    case "anu_terceiro_olho":       return 16f;
                    case "anu_quebra_casulo":       return 20f;
                    case "anu_ressonancia_cristal": return 25f;
                    case "anu_julgamento_anu":          return 40f;
                    case "anu_espiral_borboleta":       return 75f;
                    case "anu_convergencia_prismatica": return 85f;
                    case "anu_singularidade_soberana":  return 110f;
                    case "skill_first_aid":             return 8f;
                    case "skill_revive_spark":      return 35f;
                    // Classe Especial Secreta — Arconte do Éter (Espiritual + Cósmico + Científico)
                    case "eter_campo_gravidade":    return 14f;
                    case "eter_corrente_astral":    return 16f;
                    case "eter_cadeia_entropia":    return 24f;
                    case "eter_meteoro_dual":       return 300f; // 5 minutos exatos (Suprema Mata-Monstro & Boss!)
                }
            }

            // Fórmula contínua escalonada por força (nível requerido + custo MP + multiplicador + AoE/Ultimate)
            float cd = 5f;
            if (requiredLevel >= 80 || mpCost >= 34 || powerMultiplier >= 2.15f)
                cd = 70f + Math.Min(20f, Math.Max(0, mpCost - 32) * 2f);
            else if (requiredLevel >= 45 || mpCost >= 24 || powerMultiplier >= 1.75f)
                cd = 36f + Math.Min(16f, (requiredLevel - 30) * 0.45f);
            else if (requiredLevel >= 20 || mpCost >= 16 || powerMultiplier >= 1.45f)
                cd = 20f + Math.Min(10f, (mpCost - 12) * 0.9f);
            else if (requiredLevel >= 5 || mpCost >= 10 || powerMultiplier >= 1.20f)
                cd = 10f + Math.Min(8f, (mpCost - 6) * 0.85f);
            else
                cd = 5f + Math.Min(4f, mpCost * 0.45f);

            if (isUltimateOrAoe && cd < 24f)
                cd += 5f;

            return (float)Math.Round(Math.Max(5f, Math.Min(90f, cd)));
        }

        /// <summary>
        /// Cria a definição canônica da Classe Base Exclusiva do Protagonista (`herdeiro_anu` — Herdeiro de ANU)
        /// com suas 8 habilidades conectadas à Espada do Destino, 3º Olho, Anel Dimensional e Borboleta Cósmica.
        /// </summary>
        public static ArcanaClassDefinition BuildProtagonistClassDefinition()
        {
            return new ArcanaClassDefinition
            {
                Id = ProtagonistClassId,
                Name = ProtagonistClassDisplayName,
                BaseJobName = "Anu Sovereign",
                ArcanaNumber = -1,
                ArcanaTitle = "Portador da Espada do Destino",
                MappedCoreJob = JobType.Colonist,
                CosmicOrigin = "Herdeiro(a) direto da linhagem real de ANU — empunha a Espada do Destino, o 3º Olho Cristalino e o Anel Dimensional.",
                AllowedEquipment = new[] { "Espada do Destino", "Espada Energética", "Espada 2M", "Escudo Defletor", "Capuz", "Armadura", "Acessório" },
                VisualStyle3D = "Esgrima real cósmica ciano-dourada com Dreads Zero-G e rastro prismático da Borboleta de ANU.",
                CommandSetName = "Artes de ANU",
                BaseMove = 5,
                BaseJump = 2,
                ReactionSkills = new[] { "Instinto do 3º Olho" },
                SupportSkills = new[] { "Afinidade com a Espada do Destino", "Ressonância de Fragmentos" },
                MovementSkills = new[] { "Passo Estelar" },
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    new ArcanaSkillEntry
                    {
                        Id = "anu_corte_soberano", Name = "Corte Soberano",
                        Mechanics = "Golpe básico da Esgrima Real de ANU (CD 1s, 5 MP). Gera bônus de TP e abre combos/Skillchains.",
                        Vfx3D = "Arco cortante ciano-dourado limpo da Espada do Destino.",
                        MpCost = MinBasicMpCost, RangeMax = 2, Element = ElementType.Physical, InflictsStatus = StatusEffectType.None,
                        RequiredLevel = 1, CooldownSeconds = MinBasicCooldownSeconds
                    },
                    new ArcanaSkillEntry
                    {
                        Id = "anu_lamina_astral", Name = "Lâmina do Destino",
                        Mechanics = "Projeta uma onda cortante ciano-dourada da Espada do Destino até 4m de distância. (CD 5s)",
                        Vfx3D = "Meia-lua luminosa de energia cósmica rasgando o ar até o alvo.",
                        MpCost = 8, RangeMax = 4, Element = ElementType.Cosmic, InflictsStatus = StatusEffectType.None,
                        RequiredLevel = 1, CooldownSeconds = 5f
                    },
                    new ArcanaSkillEntry
                    {
                        Id = "anu_passo_dimensional", Name = "Passo Dimensional",
                        Mechanics = "Avanço relâmpago com o Anel Dimensional: ataca rápido e concede Aceleração (Haste). (CD 10s)",
                        Vfx3D = "Fenda estelar breve com rastro prismático ao redor das botas.",
                        MpCost = 10, RangeMax = 3, Element = ElementType.Cosmic, InflictsStatus = StatusEffectType.Haste,
                        RequiredLevel = 3, CooldownSeconds = 10f
                    },
                    new ArcanaSkillEntry
                    {
                        Id = "anu_terceiro_olho", Name = "Despertar do 3º Olho",
                        Mechanics = "Ativa a visão cristalina de ANU: aplica Campo Físico (Protect) e amplia precisão e crítico. (CD 16s)",
                        Vfx3D = "O 3º Olho irradia anel ciano-dourado revelando pontos vitais.",
                        MpCost = 12, RangeMax = 1, Element = ElementType.Light, InflictsStatus = StatusEffectType.Protect,
                        RequiredLevel = 6, CooldownSeconds = 16f
                    },
                    new ArcanaSkillEntry
                    {
                        Id = "anu_quebra_casulo", Name = "Quebra do Casulo",
                        Mechanics = "Corte ascendente explosivo em leque frontal causando dano alto, empurrão (Knockback) e Slow. (CD 20s)",
                        Vfx3D = "Onda dourada quebrando em lascas de luz que arremessa inimigos.",
                        MpCost = 16, RangeMax = 3, Element = ElementType.Light, InflictsStatus = StatusEffectType.Slow,
                        RequiredLevel = 10, CooldownSeconds = 20f
                    },
                    new ArcanaSkillEntry
                    {
                        Id = "anu_ressonancia_cristal", Name = "Ressonância do Gene Divino",
                        Mechanics = "Pulso curativo ciano-esmeralda que restaura HP do protagonista e aliados próximos, limpando debuff. (CD 25s)",
                        Vfx3D = "Anel de pó estelar esmeralda-ciano envolvendo a equipe.",
                        MpCost = 18, RangeMax = 4, Element = ElementType.Light, InflictsStatus = StatusEffectType.Regen,
                        RequiredLevel = 16, CooldownSeconds = 25f
                    },
                    new ArcanaSkillEntry
                    {
                        Id = "anu_julgamento_anu", Name = "Julgamento de ANU",
                        Mechanics = "Técnica assinatura de ANU: 3 cortes estelares velozes amplificados pelos Fragmentos do Destino. (CD 40s)",
                        Vfx3D = "Três arcos celestes cruzados culminando em explosão solar-ciano.",
                        MpCost = 26, RangeMax = 3, Element = ElementType.Cosmic, InflictsStatus = StatusEffectType.Stun,
                        RequiredLevel = 24, CooldownSeconds = 40f
                    },
                    new ArcanaSkillEntry
                    {
                        Id = "anu_espiral_borboleta", Name = "Espiral da Borboleta Cósmica",
                        Mechanics = "Ultimate de ANU: abre asas prismáticas em área devastando inimigos e concedendo Aceleração + Regeneração ao grupo. (CD 75s)",
                        Vfx3D = "Asas colossais de poeira estelar em espiral iluminando toda a arena.",
                        MpCost = 38, RangeMax = 5, Element = ElementType.Cosmic, InflictsStatus = StatusEffectType.Haste,
                        RequiredLevel = 35, CooldownSeconds = 75f
                    },
                    new ArcanaSkillEntry
                    {
                        Id = "anu_convergencia_prismatica", Name = "Convergência Prismática de ANU",
                        Mechanics = "Canaliza os Fragmentos do Destino disparando feixe prismático em linha reta que refrata em múltiplos impactos cósmicos e reduz defesas inimigas. (CD 85s)",
                        Vfx3D = "Prisma estelar ciano-dourado refratando múltiplos feixes cortantes em linha.",
                        MpCost = 30, RangeMax = 6, Element = ElementType.Cosmic, InflictsStatus = StatusEffectType.Pressagio,
                        RequiredLevel = 55, CooldownSeconds = 85f
                    },
                    new ArcanaSkillEntry
                    {
                        Id = "anu_singularidade_soberana", Name = "Singularidade Soberana de ANU",
                        Mechanics = "Ascensão Suprema de ANU: abre asas celestes em área colapsando gravidade e luz sobre os inimigos com dano colossal, atordoamento e restauração vital do grupo. (CD 110s)",
                        Vfx3D = "Asas soberanas e anel astrolábico colapsando luz e gravidade por toda a arena.",
                        MpCost = 44, RangeMax = 6, Element = ElementType.Cosmic, InflictsStatus = StatusEffectType.Stun,
                        RequiredLevel = 80, CooldownSeconds = 110f
                    }
                }
            };
        }

        /// <summary>
        /// Resolve o ID da classe ativa de um herói (se for o protagonista sem classe Arcana escolhida, usa `herdeiro_anu`).
        /// </summary>
        public static string ResolveEffectiveClassId(CombatUnitState unit, string overrideArcanaClassId = null)
        {
            if (!string.IsNullOrWhiteSpace(overrideArcanaClassId))
                return overrideArcanaClassId.Trim();

            if (unit != null && !string.IsNullOrWhiteSpace(unit.ArcanaClassId))
                return unit.ArcanaClassId.Trim();

            if (unit != null && string.Equals(unit.UnitId, "hero_captain", StringComparison.OrdinalIgnoreCase))
                return ProtagonistClassId;

            if (unit != null)
            {
                switch (unit.ActiveJob)
                {
                    case JobType.Vanguard: return "vanguarda";
                    case JobType.BioMage: return "bio_alquimista";
                    case JobType.StarRanger: return "atirador_fotons";
                    case JobType.Engineer: return "engenheiro_balistico";
                    case JobType.StarPaladin: return "luminar";
                    case JobType.VoidChronomancer: return "oraculo_quantico";
                }
            }

            return ProtagonistClassId;
        }

        /// <summary>
        /// Todas as skills ativas disponíveis para o personagem na barra (o "pool" que o jogador pode ligar aos 8 slots):
        /// skills da classe ativa + quaisquer habilidades ativas desbloqueadas (curas, ofício, espécie, graduação — nunca passivas
        /// e nunca skills exclusivas de outra classe Arcana/Lendária).
        /// </summary>
        public static List<ArcanaSkillEntry> ResolveSkillPool(CombatUnitState unit, string overrideClassId,
            out string classId, out string className)
        {
            return ResolveSkillPool(unit, overrideClassId, out classId, out className, out _);
        }

        public static List<ArcanaSkillEntry> ResolveSkillPool(CombatUnitState unit, string overrideClassId,
            out string classId, out string className, out int primaryClassSkillCount)
        {
            AetherChroniclesCatalog.EnsureInitialized();
            classId = ResolveEffectiveClassId(unit, overrideClassId);
            className = "";
            primaryClassSkillCount = 0;

            // 1. Arquétipo Lendário (quando controlar um Herói Lendário)
            var leg = AetherChroniclesCatalog.GetLegendary(classId);
            if (leg != null && leg.UniqueSkills != null)
            {
                var entries = new List<ArcanaSkillEntry>();
                if (leg.UniqueSkills.Count == 0 || !IsBasicFreeSkill(leg.UniqueSkills[0].Id))
                {
                    entries.Add(new ArcanaSkillEntry
                    {
                        Id = "skill_basic_strike",
                        Name = "Golpe Tático",
                        Mechanics = $"Ataque básico de {leg.Name} (CD 1s, 5 MP). Gera TP e mantém pressão constante.",
                        MpCost = MinBasicMpCost,
                        RangeMax = 2,
                        Element = ElementType.Physical,
                        RequiredLevel = 1,
                        CooldownSeconds = MinBasicCooldownSeconds
                    });
                }
                entries.AddRange(leg.UniqueSkills);
                primaryClassSkillCount = entries.Count;
                if (unit != null && string.IsNullOrWhiteSpace(overrideClassId))
                    AppendUnlockedExtraActiveSkills(unit, entries, leg.Id);
                classId = leg.Id;
                className = leg.Name;
                return entries;
            }

            // 2. Classe do Protagonista (`herdeiro_anu`), Classe Especial Secreta (`arconte_eter`) ou uma das 22 Classes Arcanas
            var arc = AetherChroniclesCatalog.GetClass(classId) ?? AetherChroniclesCatalog.ProtagonistClass;
            if (arc != null && arc.ActiveSkills != null)
            {
                var entries = new List<ArcanaSkillEntry>();
                // Se a 1ª habilidade da classe NÃO for golpe básico oficial, coloca Golpe Básico (CD 1s, 5 MP)
                // para que TODA skill especial preserve seu Cooldown real e o jogador sempre tenha um ataque básico rápido!
                if (!string.Equals(arc.Id, ProtagonistClassId, StringComparison.OrdinalIgnoreCase) &&
                    (arc.ActiveSkills.Count == 0 || !IsBasicFreeSkill(arc.ActiveSkills[0].Id)))
                {
                    entries.Add(new ArcanaSkillEntry
                    {
                        Id = "skill_basic_strike",
                        Name = "Golpe Básico",
                        Mechanics = $"Ataque básico de {arc.Name} (CD 1s, 5 MP). Gera TP e abre combos.",
                        MpCost = MinBasicMpCost,
                        RangeMax = arc.MappedCoreJob == JobType.StarRanger || arc.MappedCoreJob == JobType.BioMage || arc.MappedCoreJob == JobType.VoidChronomancer ? 5 : 2,
                        Element = ElementType.Physical,
                        RequiredLevel = 1,
                        CooldownSeconds = MinBasicCooldownSeconds
                    });
                }
                entries.AddRange(arc.ActiveSkills);
                primaryClassSkillCount = entries.Count;
                if (unit != null && string.IsNullOrWhiteSpace(overrideClassId))
                    AppendUnlockedExtraActiveSkills(unit, entries, arc.Id);
                classId = arc.Id;
                className = arc.Name;
                return entries;
            }

            return null;
        }

        /// <summary>
        /// Inclui no pool selecionável da barra TODAS as habilidades ativas desbloqueadas do personagem
        /// (curas como Bio-Cura / Pulso de Reanimação, habilidades de Ofício/Domínio, Espécie e Graduação)
        /// presentes em <see cref="CombatUnitState.SkillRanks"/> ou <see cref="CombatUnitState.UnlockedSkillIds"/>.
        /// Nunca inclui Passivas nem vaza skills exclusivas de outra Classe Arcana/Lendária.
        /// </summary>
        private static void AppendUnlockedExtraActiveSkills(
            CombatUnitState unit,
            List<ArcanaSkillEntry> entries,
            string activeClassId)
        {
            if (unit == null || entries == null) return;

            bool hasBasic = false;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && IsBasicFreeSkill(entries[i].Id, i, entries[i].MpCost))
                {
                    hasBasic = true;
                    break;
                }
            }

            var candidateIds = new List<string>();
            if (unit.SkillRanks != null)
            {
                for (int i = 0; i < unit.SkillRanks.Count; i++)
                {
                    var sr = unit.SkillRanks[i];
                    if (sr != null && sr.Rank > 0 && !string.IsNullOrEmpty(sr.SkillId))
                        candidateIds.Add(sr.SkillId);
                }
            }
            if (unit.UnlockedSkillIds != null)
            {
                for (int i = 0; i < unit.UnlockedSkillIds.Count; i++)
                {
                    string id = unit.UnlockedSkillIds[i];
                    if (!string.IsNullOrEmpty(id))
                        candidateIds.Add(id);
                }
            }

            for (int i = 0; i < candidateIds.Count; i++)
            {
                string skillId = candidateIds[i];
                if (string.IsNullOrEmpty(skillId)) continue;
                if (hasBasic && IsBasicFreeSkill(skillId)) continue;

                bool alreadyInPool = false;
                for (int e = 0; e < entries.Count; e++)
                {
                    if (entries[e] != null && string.Equals(entries[e].Id, skillId, StringComparison.OrdinalIgnoreCase))
                    {
                        alreadyInPool = true;
                        break;
                    }
                }
                if (alreadyInPool) continue;

                if (GenesisRootsSkill.IsSkillId(skillId))
                {
                    if (GenesisRootsSkill.IsUnlocked(unit))
                        entries.Add(GenesisRootsSkill.ToArcanaEntry());
                    continue;
                }

                var node = SkillTreeSystem.GetNode(skillId);
                var jobSkill = JobCatalog.GetSkill(skillId);
                if (node == null && jobSkill == null) continue;

                // Nunca incluir Passivas na barra de habilidades
                if ((node != null && node.Kind != SkillKind.Active) ||
                    (jobSkill != null && jobSkill.Kind != SkillKind.Active) ||
                    skillId.StartsWith("passive_", StringComparison.OrdinalIgnoreCase))
                    continue;

                // Permite skills da própria Tier Base do personagem (Herdeiro / Único / Clone),
                // mas nunca mistura skills exclusivas de outra Classe Arcana ou outro Herói Único
                bool isOwnBaseTierSkill = node != null && SkillTreeSystem.IsBaseTierNodeForUnit(unit, node);
                if (!isOwnBaseTierSkill && node != null && !string.IsNullOrEmpty(node.ArcanaClassId) &&
                    !string.Equals(node.ArcanaClassId, activeClassId, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!isOwnBaseTierSkill && node != null && !string.IsNullOrEmpty(node.LegendaryId) &&
                    !string.Equals(node.LegendaryId, activeClassId, StringComparison.OrdinalIgnoreCase))
                    continue;

                int reqLevel = node != null ? Math.Max(1, node.RequiredLevel) : 1;
                int mpCost = Math.Max(MinBasicMpCost, jobSkill != null ? jobSkill.MpCost : (node != null ? node.MpCost : MinBasicMpCost));
                float powerMult = jobSkill != null ? jobSkill.PowerMultiplier : (node != null ? node.BasePowerMultiplier : 1f);
                float cd = Math.Max(MinBasicCooldownSeconds,
                    jobSkill != null && jobSkill.CooldownSeconds >= MinBasicCooldownSeconds
                        ? jobSkill.CooldownSeconds
                        : ComputeScaledCooldownSeconds(skillId, reqLevel, mpCost, powerMult, false));

                entries.Add(new ArcanaSkillEntry
                {
                    Id = node != null ? node.SkillId : jobSkill.Id,
                    Name = jobSkill != null && !string.IsNullOrEmpty(jobSkill.Name) ? jobSkill.Name : node.TitlePt,
                    Mechanics = jobSkill != null && !string.IsNullOrEmpty(jobSkill.Description) ? jobSkill.Description : node.DescriptionPt,
                    MpCost = mpCost,
                    RangeMax = Math.Max(1, jobSkill != null ? jobSkill.RangeMax : node.RangeMax),
                    Element = jobSkill != null ? jobSkill.Element : node.Element,
                    InflictsStatus = jobSkill != null ? jobSkill.InflictsStatus : node.InflictsStatus,
                    RequiredLevel = reqLevel,
                    CooldownSeconds = cd
                });
            }
        }

        /// <summary>
        /// Resolve os 8 slots da barra de skills da classe ativa do personagem.
        /// - Com <paramref name="unit"/>: vale o vínculo livre skill→slot do personagem (<see cref="SkillHotbarBindings"/>):
        ///   skill aprendida entra no próximo slot livre, o jogador reordena; slot sem skill vem vazio.
        /// - Sem unit (ou classe de arena diferente da do personagem): ordem do catálogo, só leitura.
        /// Nunca mistura skills de outras classes nem duplica golpe básico em slots vazios!
        /// </summary>
        public static List<ClassSkillBarSlotData> ResolveSkillBarSlots(
            CombatUnitState unit,
            string overrideClassId = null,
            Func<string, float> cooldownRemainingProvider = null,
            int? levelOverride = null)
        {
            int unitLevel = Math.Max(1, levelOverride ?? (unit != null ? unit.Level : 1));
            var slots = new List<ClassSkillBarSlotData>(MaxBarSlots);

            var pool = ResolveSkillPool(unit, overrideClassId, out string classId, out string className, out int primaryCount);
            if (pool == null)
            {
                // Fallback seguro (nunca deveria ocorrer)
                for (int i = 0; i < MaxBarSlots; i++)
                    slots.Add(new ClassSkillBarSlotData { SlotIndex = i, HasSkill = false });
                return slots;
            }

            var map = new int[MaxBarSlots];
            for (int i = 0; i < MaxBarSlots; i++) map[i] = -1;
            bool useBindings = unit != null &&
                (string.IsNullOrWhiteSpace(overrideClassId) ||
                 string.Equals(overrideClassId.Trim(), ResolveEffectiveClassId(unit, null), StringComparison.OrdinalIgnoreCase));
            if (useBindings)
            {
                SkillHotbarBindings.Sync(unit, pool, primaryCount);
                for (int i = 0; i < MaxBarSlots; i++)
                    map[i] = SkillHotbarBindings.IndexOfSkill(pool, SkillHotbarBindings.GetBoundId(unit, i));
            }
            else
            {
                for (int i = 0; i < MaxBarSlots && i < primaryCount; i++) map[i] = i;
            }

            FillSlotsFromEntries(slots, pool, map, classId, className, unit, unitLevel, cooldownRemainingProvider);
            return slots;
        }

        /// <summary>
        /// Todas as skills desbloqueadas do personagem (para o modal de troca): cada uma com custo, recarga
        /// e o slot em que está agora (<c>SlotIndex</c>, -1 = fora da barra).
        /// </summary>
        public static List<ClassSkillBarSlotData> ResolveUnlockedSkills(
            CombatUnitState unit,
            Func<string, float> cooldownRemainingProvider = null,
            int? levelOverride = null)
        {
            var result = new List<ClassSkillBarSlotData>();
            if (unit == null) return result;
            var pool = ResolveSkillPool(unit, null, out string classId, out string className, out int primaryCount);
            if (pool == null) return result;
            SkillHotbarBindings.Sync(unit, pool, primaryCount);

            var map = new int[pool.Count];
            for (int i = 0; i < pool.Count; i++) map[i] = i;
            var all = new List<ClassSkillBarSlotData>(pool.Count);
            FillSlotsFromEntries(all, pool, map, classId, className, unit,
                Math.Max(1, levelOverride ?? unit.Level), cooldownRemainingProvider, pool.Count);
            for (int i = 0; i < all.Count; i++)
            {
                var d = all[i];
                if (d == null || !d.HasSkill || !d.IsUnlocked) continue;
                d.SlotIndex = SkillHotbarBindings.FindSlot(unit, d.SkillId);
                result.Add(d);
            }
            return result;
        }

        private static void FillSlotsFromEntries(
            List<ClassSkillBarSlotData> slots,
            List<ArcanaSkillEntry> entries,
            int[] entryIndexForSlot,
            string classId,
            string className,
            CombatUnitState unit,
            int unitLevel,
            Func<string, float> cooldownRemainingProvider,
            int slotCount = MaxBarSlots)
        {
            for (int i = 0; i < slotCount; i++)
            {
                int entryIdx = i < entryIndexForSlot.Length ? entryIndexForSlot[i] : -1;
                if (entryIdx < 0 || entryIdx >= entries.Count || entries[entryIdx] == null)
                {
                    slots.Add(new ClassSkillBarSlotData
                    {
                        SlotIndex = i,
                        HasSkill = false,
                        OwnerClassId = classId,
                        OwnerClassName = className
                    });
                    continue;
                }

                var sk = entries[entryIdx];
                bool isBasic = IsBasicFreeSkill(sk.Id, entryIdx, sk.MpCost);
                bool isSingleTargetUlt = SpecialCosmicMageClassSystem.IsDualMeteorSkill(sk.Id);
                bool isGenesisRoots = GenesisRootsSkill.IsSkillId(sk.Id);
                bool isAoeOrUlt = isGenesisRoots || (!isSingleTargetUlt && (sk.RequiredLevel >= 45 || sk.MpCost >= 24 ||
                    (sk.Mechanics != null && (sk.Mechanics.IndexOf("área", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                              sk.Mechanics.IndexOf("Ultimate", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                              sk.Mechanics.IndexOf("cruz", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                              sk.Mechanics.IndexOf("cone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                              sk.Mechanics.IndexOf("leque", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                              sk.Mechanics.IndexOf("cadeia", StringComparison.OrdinalIgnoreCase) >= 0))));
                float power = ComputeSkillPowerMultiplier(sk, isBasic);
                float totalCd = isBasic
                    ? MinBasicCooldownSeconds
                    : Math.Max(MinBasicCooldownSeconds,
                        sk.CooldownSeconds >= MinBasicCooldownSeconds
                            ? sk.CooldownSeconds
                            : ComputeScaledCooldownSeconds(sk.Id, sk.RequiredLevel, sk.MpCost, power, isAoeOrUlt, entryIdx));
                if (!isBasic && !isGenesisRoots && unit != null)
                    totalCd = SkillTreeSystem.GetEffectiveCooldown(unit, sk.Id, totalCd);

                int tpCost = ComputeTpCost(sk);
                int reqLevel = Math.Max(1, sk.RequiredLevel);
                bool levelMet = unitLevel >= reqLevel;
                bool learnedInTree = IsSkillUnlocked(unit, sk, entryIdx);
                // Regra absoluta: somente a habilidade básica inicial vem desbloqueada por padrão;
                // qualquer outra habilidade da barra exige desbloqueio real (Rank >= 1) na Árvore de Habilidades.
                bool unlocked = unit != null ? learnedInTree : (isBasic || levelMet);
                bool requiresTreeUnlock = !unlocked && levelMet;

                float ownRemCd = 0f;
                if (cooldownRemainingProvider != null)
                    ownRemCd = Math.Max(0f, cooldownRemainingProvider(sk.Id));
                else if (unit != null)
                    ownRemCd = Math.Max(0f, unit.GetSkillCooldown(sk.Id));

                float gcdRem = unit != null ? Math.Max(0f, unit.GlobalCooldownRemaining) : 0f;
                float remCd = Math.Max(ownRemCd, gcdRem);
                bool isGcdOnly = gcdRem > 0.01f && gcdRem >= ownRemCd - 0.01f;
                float displayTotalCd = isGcdOnly ? CombatUnitState.GlobalCooldownSeconds : totalCd;

                string descLower = (sk.Mechanics ?? "").ToLowerInvariant();
                ClassifyHealOrBuff(sk.Id, sk.Mechanics, sk.InflictsStatus, out bool isHeal, out bool isBuff);
                bool knockback = descLower.Contains("empurr") || descLower.Contains("knockback") || descLower.Contains("arremess");
                int baseMpCost = Math.Max(MinBasicMpCost, sk.MpCost);
                int resolvedMpCost = baseMpCost;
                if (!isBasic && !isGenesisRoots && unit != null)
                    resolvedMpCost = SkillTreeSystem.GetEffectiveMpCost(unit, sk.Id, baseMpCost);
                bool isAoeKeyword = HasAoeKeyword(descLower);
                string deliveryKind = SkillCastRules.InferDeliveryKind(sk.Id, sk.Mechanics, Math.Max(1, sk.RangeMax), isHeal, isBuff, isAoeKeyword);
                // Passa o MP base (pré-desconto de Ascensão) para que a redução de -15% MP não derrube o tier de cast time.
                var castSpec = SkillCastRules.ResolveSpec(sk.Id, reqLevel, baseMpCost, deliveryKind);
                float baseCastSec = isGenesisRoots ? 0f : castSpec.BaseCastSeconds;
                float effectiveCastSec = isGenesisRoots
                    ? 0f
                    : (unit != null
                        ? SkillCastRules.ComputeEffectiveCastSeconds(unit, castSpec.BaseCastSeconds)
                        : castSpec.BaseCastSeconds);

                slots.Add(new ClassSkillBarSlotData
                {
                    SlotIndex = i,
                    HasSkill = true,
                    SkillId = sk.Id,
                    ShortLabel = ShortLabelFor(sk.Id, sk.Name, false),
                    ShortLabelEn = ShortLabelFor(sk.Id, sk.Name, true),
                    DisplayName = sk.Name,
                    Description = sk.Mechanics ?? "",
                    OwnerClassId = classId,
                    OwnerClassName = className,
                    IconKey = ResolveIconKey(sk.Id),
                    RequiredLevel = reqLevel,
                    IsUnlocked = unlocked,
                    RequiresSkillTreeUnlock = requiresTreeUnlock,
                    IsBasicFreeSkill = isBasic,
                    MpCost = resolvedMpCost,
                    TpCost = tpCost,
                    CooldownTotalSeconds = totalCd,
                    CooldownRemainingSeconds = remCd,
                    ActiveCooldownDisplayTotalSeconds = displayTotalCd,
                    IsGlobalCooldownOnly = isGcdOnly,
                    PowerMultiplier = power,
                    RangeMax = Math.Max(1, sk.RangeMax),
                    IsHeal = isHeal,
                    IsSelfOrPartyBuff = isBuff,
                    IsAreaOfEffect = isAoeOrUlt,
                    AppliesKnockback = knockback,
                    Element = sk.Element,
                    InflictsStatus = sk.InflictsStatus,
                    DamageType = isBasic ? SkillDamageType.Physical : ResolveDamageType(sk.Id, isHeal, isBuff, sk.Element),
                    BaseCastSeconds = baseCastSec,
                    CastTimeSeconds = effectiveCastSec,
                    CastMovementMode = castSpec.MovementMode,
                    CastAnimationSchool = castSpec.CastAnimationSchool,
                    CancelOnMove = castSpec.CancelOnMove
                });
            }
        }

        private static readonly System.Text.RegularExpressions.Regex NonDamagePhraseStripRegex =
            new System.Text.RegularExpressions.Regex(
                @"(-?\d+%\s*(de\s*)?dano\s*(recebido|sofrido)|-\d+%\s*(de\s*)?dano\b|todo\s+dano\s*(recebido|sofrido)|dano\s*(recebido|sofrido)|-?\d+%\s*dano\s*f[ií]sico|-?\d+%\s*dano\s*m[aá]gico|dano\s*f[ií]sico\s*\)|dano\s*m[aá]gico\s*\)|reduz[a-z]*\s*\d+%\s*(do\s*)?dano)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant | System.Text.RegularExpressions.RegexOptions.Compiled);

        private static readonly System.Text.RegularExpressions.Regex PureHealKeywordRegex =
            new System.Text.RegularExpressions.Regex(
                @"\b(restaura\s+hp|cura|curar|curando|curativ\w*|revive\w*|reanim\w*)\b",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant | System.Text.RegularExpressions.RegexOptions.Compiled);

        private static readonly System.Text.RegularExpressions.Regex OffensiveHybridKeywordRegex =
            new System.Text.RegularExpressions.Regex(
                @"\b(dano|inimigo\w*|ferindo|empala\w*|impale\w*|cega\w*|blind|ataca\w*|corte\w*|golpe\w*|devast\w*)\b",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant | System.Text.RegularExpressions.RegexOptions.Compiled);

        private static readonly HashSet<string> PureSupportOverrideIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ora_rollback",
            "emi_attune",
            "anu_terceiro_olho",
            "van_aegis_fortress"
        };

        /// <summary>
        /// Regra unificada de desbloqueio de skill para barra e hotbar bindings:
        /// básica inicial, Raízes da Gênese, Rank &gt; 0 na Árvore ou ID presente em <see cref="CombatUnitState.UnlockedSkillIds"/>.
        /// </summary>
        public static bool IsSkillUnlocked(CombatUnitState unit, ArcanaSkillEntry sk, int poolIndex)
        {
            if (sk == null || string.IsNullOrEmpty(sk.Id)) return false;
            if (IsBasicFreeSkill(sk.Id, poolIndex, sk.MpCost)) return true;
            if (GenesisRootsSkill.IsSkillId(sk.Id)) return GenesisRootsSkill.IsUnlocked(unit);
            if (unit == null) return false;
            if (unit.GetSkillRank(sk.Id) > 0) return true;
            if (unit.UnlockedSkillIds != null)
            {
                for (int i = 0; i < unit.UnlockedSkillIds.Count; i++)
                {
                    if (string.Equals(unit.UnlockedSkillIds[i], sk.Id, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }

        private static bool HasOffensiveHybridSignal(string skillId, string descLower, out SkillDamageType dmgType)
        {
            dmgType = SkillDamageTypeRules.Classify(skillId, ElementType.Light, false, false, false, null, "", descLower);
            if (!string.IsNullOrEmpty(skillId) && PureSupportOverrideIds.Contains(skillId))
                return false;
            if (dmgType.DealsDamage())
                return true;
            string cleaned = string.IsNullOrEmpty(descLower) ? "" : NonDamagePhraseStripRegex.Replace(descLower, " ");
            return OffensiveHybridKeywordRegex.IsMatch(cleaned);
        }

        private static void EvaluatePureHealOrSupport(string skillId, string mechanics, StatusEffectType inflicts, out bool isHeal, out bool isBuff)
        {
            if (ClonePathCatalog.TryGetSkill(skillId, out var csk))
            {
                isHeal = csk.IsPureSupport && csk.IsSupportHeal;
                isBuff = csk.IsPureSupport && !csk.IsSupportHeal;
                return;
            }

            string descLower = (mechanics ?? "").ToLowerInvariant();
            if (HasOffensiveHybridSignal(skillId, descLower, out var dmgType))
            {
                isHeal = false;
                isBuff = false;
                return;
            }

            isHeal = dmgType != SkillDamageType.Support &&
                     (PureHealKeywordRegex.IsMatch(descLower) || IsHpRestoreText(descLower));
            if (isHeal)
            {
                isBuff = false;
                return;
            }

            isBuff = (!string.IsNullOrEmpty(skillId) && PureSupportOverrideIds.Contains(skillId)) ||
                     descLower.Contains("concede") || descLower.Contains("ativa ") || descLower.Contains("eleva o poder") ||
                     descLower.Contains("foto temporal") || descLower.Contains("rollback") ||
                     IsAllySupportText(descLower, inflicts);
        }

        /// <summary>
        /// True apenas para curas/revives puros (exclui híbridos ofensivos com dano/inimigo/empalar/cegueira
        /// e skills cuja classificação em <see cref="SkillDamageTypeRules"/> causa dano ou é apenas Suporte).
        /// </summary>
        public static bool IsPureHeal(string skillId, string mechanics, StatusEffectType inflicts)
        {
            EvaluatePureHealOrSupport(skillId, mechanics, inflicts, out bool isHeal, out _);
            return isHeal;
        }

        /// <summary>
        /// True apenas para buffs/suportes puros não-curativos (exclui curas puras, híbridos ofensivos com
        /// dano/inimigo/empalar/cegueira e skills cuja classificação em <see cref="SkillDamageTypeRules"/> causa dano).
        /// </summary>
        public static bool IsPureSupport(string skillId, string mechanics, StatusEffectType inflicts)
        {
            EvaluatePureHealOrSupport(skillId, mechanics, inflicts, out _, out bool isBuff);
            return isBuff;
        }

        /// <summary>"restaura 100% HP/MP", "restaurando HP" etc. (cura imediata). "recuperando HP a cada turno" é Regen (buff), não cura.</summary>
        /// <summary>Cura / suporte de aliado a partir do texto do registro (mesma regra da barra; público para os testes).</summary>
        public static void ClassifyHealOrBuff(string skillId, string mechanics, StatusEffectType inflicts, out bool isHeal, out bool isBuff)
        {
            EvaluatePureHealOrSupport(skillId, mechanics, inflicts, out isHeal, out isBuff);
        }

        public static bool IsHpRestoreText(string descLower)
        {
            if (string.IsNullOrEmpty(descLower)) return false;
            if (descLower.Contains("a cada turno")) return false;
            bool restore = descLower.Contains("restaur") || descLower.Contains("recuper");
            return restore && (descLower.Contains(" hp") || descLower.StartsWith("hp"));
        }

        /// <summary>
        /// Suporte sem dano: aplica um status positivo do registro (Haste/Regen/Protect/Shell/Reraise/Reflect/Float/Invisible/Faith),
        /// mira aliados ("aliado") ou limpa debuffs ("remove ... debuff"). Texto com dano/ataque continua ofensivo.
        /// </summary>
        public static bool IsAllySupportText(string descLower, StatusEffectType inflicts)
        {
            if (string.IsNullOrEmpty(descLower)) return false;
            // "Aplica <status positivo>" é buff mesmo citando a redução de dano ("Protect -33% dano físico")
            if (IsPositiveStatus(inflicts) && descLower.StartsWith("aplica")) return true;
            if (descLower.Contains("dano") || descLower.Contains("inimigo") || descLower.Contains("ataca") || descLower.Contains("atira") ||
                descLower.Contains("corte") || descLower.Contains("golpe") || descLower.Contains("dispar") || descLower.Contains("explos"))
                return false;
            return IsPositiveStatus(inflicts) || descLower.Contains("aliado") ||
                   (descLower.Contains("remove") && descLower.Contains("debuff"));
        }

        public static bool IsPositiveStatus(StatusEffectType t)
        {
            switch (t)
            {
                case StatusEffectType.Haste: case StatusEffectType.Regen: case StatusEffectType.Protect: case StatusEffectType.Shell:
                case StatusEffectType.Reraise: case StatusEffectType.Reflect: case StatusEffectType.Float: case StatusEffectType.Invisible:
                case StatusEffectType.Faith:
                    return true;
                default:
                    return false;
            }
        }

        public static string ResolveIconKey(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return "skill_basic_strike";
            // Todas as skills (incluindo as 8 do Herdeiro de ANU `anu_*`, as 4 do Arconte do Éter `eter_*`
            // e as 21 da Raiz do Clone `sol_*`/`vaz_*`/`ete_*`) possuem ícone próprio 256×256 exclusivo — zero repetição!
            return skillId;
        }

        /// <summary>Tipo de dano da skill: o da árvore quando existir; fora da árvore segue o elemento.</summary>
        public static SkillDamageType ResolveDamageType(string skillId, bool isHeal, bool isBuff, ElementType element)
        {
            var node = SkillTreeSystem.GetNode(skillId);
            if (node != null) return node.DamageType;
            if (isHeal) return SkillDamageType.Heal;
            if (isBuff) return SkillDamageType.Support;
            return element == ElementType.Physical ? SkillDamageType.Physical : SkillDamageType.Magical;
        }

        /// <summary>
        /// Poder de combate (antes do multiplicador de nível da árvore) que a barra entrega ao combate no mundo:
        /// mesma regra de ComputeSkillPowerMultiplier com o nível exigido e o MP da skill.
        /// </summary>
        public static float ResolveCombatPowerMultiplier(string skillId)
        {
            if (string.IsNullOrEmpty(skillId) || IsBasicFreeSkill(skillId)) return 1.0f;
            if (GenesisRootsSkill.IsSkillId(skillId)) return GenesisRootsSkill.PowerMultiplier;
            if (ClonePathCatalog.TryGetSkill(skillId, out var csk)) return csk.PowerMultiplier;
            if (SpecialCosmicMageClassSystem.IsDualMeteorSkill(skillId)) return 5.20f;

            if (AetherChroniclesCatalog.TryFindSkillEntry(skillId, out var catalogEntry) && catalogEntry != null)
            {
                return ComputeSkillPowerMultiplier(catalogEntry, IsBasicFreeSkill(catalogEntry.Id, -1, catalogEntry.MpCost));
            }

            var node = SkillTreeSystem.GetNode(skillId);
            var job = JobCatalog.GetSkill(skillId);
            var entry = new ArcanaSkillEntry
            {
                Id = skillId,
                Name = node != null ? node.TitlePt : (job != null ? job.Name : skillId),
                Mechanics = node != null ? node.DescriptionPt : (job != null ? job.Description : ""),
                RequiredLevel = node != null ? Math.Max(1, node.RequiredLevel) : 1,
                MpCost = Math.Max(MinBasicMpCost, job != null ? job.MpCost : (node != null ? node.MpCost : MinBasicMpCost)),
                RangeMax = node != null ? Math.Max(1, node.RangeMax) : (job != null ? Math.Max(1, job.RangeMax) : 1),
                Element = node != null ? node.Element : (job != null ? job.Element : ElementType.Physical),
                InflictsStatus = node != null ? node.InflictsStatus : (job != null ? job.InflictsStatus : StatusEffectType.None)
            };
            return ComputeSkillPowerMultiplier(entry, false);
        }

        internal static bool HasAoeKeyword(string descLower)
        {
            if (string.IsNullOrEmpty(descLower)) return false;
            return descLower.Contains("área") || descLower.Contains("cruz") ||
                   descLower.Contains("diamante") || descLower.Contains("cone") ||
                   descLower.Contains("leque") || descLower.Contains("em linha") ||
                   descLower.Contains("ao redor") || descLower.Contains("adjacentes") ||
                   descLower.Contains("360") || descLower.Contains("todos os inimigos") ||
                   descLower.Contains("toda a arena");
        }

        private static float ComputeSkillPowerMultiplier(ArcanaSkillEntry sk, bool isBasic)
        {
            if (isBasic || sk == null) return 1.0f;
            if (GenesisRootsSkill.IsSkillId(sk.Id)) return GenesisRootsSkill.PowerMultiplier;
            if (ClonePathCatalog.TryGetSkill(sk.Id, out var csk)) return csk.PowerMultiplier;
            if (SpecialCosmicMageClassSystem.IsDualMeteorSkill(sk.Id)) return 5.20f;

            int reqLv = Math.Max(1, sk.RequiredLevel);
            int mp = Math.Max(MinBasicMpCost, sk.MpCost);

            // Curva contínua monotônica por nível e custo de MP (substitui os 5 baldes fixos)
            float lvNorm = Math.Max(0f, Math.Min(1f, (reqLv - 1f) / 84f));
            float mpNorm = Math.Max(0f, Math.Min(1f, (mp - 5f) / 38f));
            float tierScore = Math.Max(lvNorm, mpNorm * 0.90f);
            float basePower = 1.15f + tierScore * 1.25f;

            ClassifyHealOrBuff(sk.Id, sk.Mechanics, sk.InflictsStatus, out bool isHeal, out bool isBuff);
            string descLower = (sk.Mechanics ?? "").ToLowerInvariant();
            bool isOffensiveText = descLower.Contains("dano") || descLower.Contains("inimigo") ||
                                   descLower.Contains("ataca") || descLower.Contains("corte") ||
                                   descLower.Contains("explos") || descLower.Contains("devast");
            bool isPureSupport = (isHeal || isBuff) && !isOffensiveText;

            bool isAoeKeyword = HasAoeKeyword(descLower);
            string deliveryKind = SkillCastRules.InferDeliveryKind(sk.Id, sk.Mechanics, Math.Max(1, sk.RangeMax), isHeal, isBuff, isAoeKeyword);
            bool isAoe = isAoeKeyword ||
                         deliveryKind == "AreaAtTarget" || deliveryKind == "AreaAroundSelf" ||
                         deliveryKind == "GroundTarget" || deliveryKind == "Cone" || deliveryKind == "LineBeam";

            bool isHardCc = SkillCastRules.IsHardCcStatus(sk.InflictsStatus) || sk.InflictsStatus == StatusEffectType.Doom;
            bool isSoftDebuff = !isHardCc && sk.InflictsStatus != StatusEffectType.None && !IsPositiveStatus(sk.InflictsStatus);

            // Diferenciação genuína por papel tático (ST Burst > Soft Debuff > Heal/Support > AoE / Hard-CC)
            float roleMult;
            if (isPureSupport)
                roleMult = 0.95f;
            else if (isAoe)
                roleMult = isHardCc ? 0.88f : 0.92f;
            else if (isHardCc)
                roleMult = 0.92f;
            else if (isSoftDebuff)
                roleMult = 0.96f;
            else
                roleMult = 1.12f;

            // Payoff real de Casting Time: magias canalizadas batem genuinamente mais forte que instantâneas
            var castSpec = SkillCastRules.ResolveSpec(sk.Id, reqLv, mp, deliveryKind);
            float castBonusMult = castSpec.BaseCastSeconds > 0.01f
                ? 1.0f + Math.Min(0.45f, castSpec.BaseCastSeconds * 0.20f)
                : 1.0f;

            float finalPower = basePower * roleMult * castBonusMult;
            float clamped = Math.Max(1.05f, Math.Min(4.20f, finalPower));
            return (float)Math.Round(clamped, 2);
        }

        private static int ComputeTpCost(ArcanaSkillEntry sk)
        {
            // Recurso TP morto resolvido: todas as skills da barra consomem exclusivamente MP + Cooldown.
            return 0;
        }

        private static readonly Dictionary<string, string[]> ShortLabelTable =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                // { PT, EN } — nomes curtos de verdade (a HUD nunca corta no meio da palavra)
                ["anu_corte_soberano"]          = new[] { "CORTE", "SLASH" },
                ["skill_basic_strike"]          = new[] { "GOLPE", "STRIKE" },
                ["anu_lamina_astral"]           = new[] { "LÂMINA", "BLADE" },
                ["anu_passo_dimensional"]       = new[] { "PASSO", "STEP" },
                ["anu_terceiro_olho"]           = new[] { "3º OLHO", "3RD EYE" },
                ["anu_quebra_casulo"]           = new[] { "CASULO", "COCOON" },
                ["anu_ressonancia_cristal"]     = new[] { "CRISTAL", "CRYSTAL" },
                ["anu_julgamento_anu"]          = new[] { "JULGAMENTO", "JUDGMENT" },
                ["anu_espiral_borboleta"]       = new[] { "BORBOLETA", "BUTTERFLY" },
                ["anu_convergencia_prismatica"] = new[] { "PRISMA", "PRISM" },
                ["anu_singularidade_soberana"]  = new[] { "SOBERANA", "SOVEREIGN" },
                [GenesisRootsSkill.SkillId]     = new[] { "RAÍZES", "ROOTS" },
                // 8 Magias Canônicas que Quebram as Leis da Física
                ["cro_gravity_inversion"]       = new[] { "INVERSÃO", "ZERO-G" },
                ["cav_singularity_fold"]        = new[] { "DOBRA", "SINGULAR" },
                ["hol_prism_refraction"]        = new[] { "REFRAÇÃO", "REFRACT" },
                ["ora_chrono_rewind_strike"]    = new[] { "REBOBINAR", "REWIND" },
                ["esp_wormhole_ambush"]         = new[] { "PORTAL", "WORMHOLE" },
                ["ati_orbital_rail_prism"]      = new[] { "RAILGUN", "ORBITAL" },
                ["arc_antimatter_collapse"]     = new[] { "COLAPSO", "COLLAPSE" },
                ["ter_zero_g_crystal_bloom"]    = new[] { "FLORESCER", "ZERO-G" },
                ["eter_campo_gravidade"]        = new[] { "GRAVIDADE", "GRAVITY" },
                ["eter_corrente_astral"]    = new[] { "CORRENTE", "CHAIN" },
                ["eter_cadeia_entropia"]    = new[] { "ENTROPIA", "ENTROPY" },
                ["eter_meteoro_dual"]       = new[] { "METEORO", "METEOR" },
                ["skill_first_aid"]         = new[] { "BIO-CURA", "BIO-HEAL" },
                ["skill_revive_spark"]      = new[] { "REVIVER", "REVIVE" },
                ["skill_shield_bash"]       = new[] { "ESCUDO", "BASH" },
                ["skill_aegis_guard"]       = new[] { "AEGIS", "AEGIS" },
                ["skill_flare_burst"]       = new[] { "SOLAR", "SOLAR" },
                ["skill_volt_chain"]        = new[] { "RAIO", "VOLT" },
                ["skill_sniper_shot"]       = new[] { "ORBITAL", "SNIPE" },
                ["skill_haste_pulse"]       = new[] { "HASTE", "HASTE" },
                ["skill_holy_nova"]         = new[] { "NOVA", "NOVA" },
                ["skill_meteor_drop"]       = new[] { "METEORO", "METEOR" },
                // Raiz do Clone — Caminho do Sol (7)
                [ClonePathCatalog.SolChamaAurora]        = new[] { "AURORA", "DAWN" },
                [ClonePathCatalog.SolRaioHelio]          = new[] { "HÉLIO", "HELIOS" },
                [ClonePathCatalog.SolBencaoAlvorada]     = new[] { "ALVORADA", "BLESSING" },
                [ClonePathCatalog.SolPilaresFogo]        = new[] { "PILARES", "PILLARS" },
                [ClonePathCatalog.SolMantoSolar]         = new[] { "COROA", "CROWN" },
                [ClonePathCatalog.SolJulgamentoRadiante] = new[] { "RADIANTE", "RADIANT" },
                [ClonePathCatalog.SolSupernovaEterna]    = new[] { "SUPERNOVA", "SUPERNOVA" },
                // Raiz do Clone — Caminho do Vazio (7)
                [ClonePathCatalog.VazToqueEntropia]      = new[] { "ENTROPIA", "ENTROPY" },
                [ClonePathCatalog.VazNevoaVenenosa]      = new[] { "NÉVOA", "MIASMA" },
                [ClonePathCatalog.VazInvocarEspectro]    = new[] { "ESPECTRO", "SPECTER" },
                [ClonePathCatalog.VazMaldicaoAbissal]    = new[] { "MALDIÇÃO", "CURSE" },
                [ClonePathCatalog.VazChuvaMeteoros]      = new[] { "METEOROS", "METEORS" },
                [ClonePathCatalog.VazBuracoNegro]        = new[] { "BURACO", "BLACKHOLE" },
                [ClonePathCatalog.VazColapsoApocalipse]  = new[] { "ECLIPSE", "ECLIPSE" },
                // Raiz do Clone — Caminho do Eterno (7)
                [ClonePathCatalog.EteLaminaCronos]       = new[] { "CRONOS", "CHRONOS" },
                [ClonePathCatalog.EtePulsoAceleracao]    = new[] { "ACELERAR", "ACCEL" },
                [ClonePathCatalog.EteCampoEstase]        = new[] { "ESTASE", "STASIS" },
                [ClonePathCatalog.EteDobraRealidade]     = new[] { "DOBRA", "FOLD" },
                [ClonePathCatalog.EteFraturaEspaco]      = new[] { "FRATURA", "FRACTURE" },
                [ClonePathCatalog.EteReversaoQuantica]   = new[] { "REVERSÃO", "REWIND" },
                [ClonePathCatalog.EteJuizoEternidade]    = new[] { "ETERNIDADE", "ETERNITY" },
            };

        public const int ShortLabelMaxChars = 10;

        /// <summary>Rótulo curto da skill para o slot: tabela própria (PT/EN) ou a 1ª palavra relevante do nome.</summary>
        public static string ShortLabelFor(string skillId, string fullName, bool english)
        {
            if (!string.IsNullOrEmpty(skillId) && ShortLabelTable.TryGetValue(skillId, out var pair))
                return english ? pair[1] : pair[0];
            return MakeShortLabel(fullName);
        }

        /// <summary>Sem cortar palavra: pula artigos/preposições iniciais e usa a 1ª palavra (limite 10 letras; se passar, a HUD encolhe a fonte).</summary>
        public static string MakeShortLabel(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName)) return "SKILL";
            var words = fullName.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string pick = words[0];
            for (int i = 0; i < words.Length; i++)
            {
                string w = words[i];
                bool filler = w.Length <= 3 && !char.IsDigit(w[0]);
                if (!filler) { pick = w; break; }
            }
            return pick.ToUpperInvariant();
        }
    }
}
