using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Items
{
    public enum PotionBuffCategory
    {
        None = 0,
        OffensivePhysical = 1,
        OffensiveMagical = 2,
        DefensiveGuard = 3,
        AgilityHaste = 4,
        PrecisionCritical = 5,
        VitalityRegen = 6,
        StatusImmunity = 7,
        ProgressionAndLoot = 8,
        CosmicElixir = 9,
        ManaRegen = 10
    }

    public sealed class PotionBuffDefinition
    {
        public string ItemId;
        public string DisplayName;
        public string Description;
        public PotionBuffCategory Category;
        public int Tier = 1; // 1 = Comum, 2 = Avançado, 3 = Supremo

        // Efeitos instantâneos opcionais
        public int InstantHealHp;
        public int InstantRestoreMp;
        public float InstantCtBoost;
        public bool CleanseAllDebuffs;
        public bool CanReviveDowned;

        // Buffs de atributos fixos e percentuais
        public int BonusAtkFlat;
        public float BonusAtkPercent;     // ex: 0.15f = +15% ATK
        public int BonusMagFlat;
        public float BonusMagPercent;     // ex: 0.20f = +20% MAG
        public int BonusDefFlat;
        public float DamageReductionPct;  // ex: 0.15f = -15% dano recebido
        public int BonusSpeedFlat;
        public float BonusHastePct;       // ex: 0.18f = +18% Haste / CT
        public int BonusMoveRange;
        public int BonusMaxHp;
        public int BonusMaxMp;
        public float BonusCritChance;     // ex: 0.15f = +15% crit
        public float BonusCritDamage;     // ex: 0.25f = +25% dano crítico
        public float BonusHitChance;      // ex: 0.10f = +10% acerto

        // Efeitos contínuos / especiais
        public float RegenHpPerSecond;
        public float RegenHpPercentPerSecond; // ex: 0.035f = +3.5% da Vida Máxima por segundo (escala por Tier T1..T6!)
        public bool GrantsDebuffImmunity;
        public float XpMultiplierBonus;          // ex: 0.50f = +50% XP
        public float JpMultiplierBonus;          // ex: 0.50f = +50% JP
        public float GoldMultiplierBonus;        // ex: 0.35f = +35% Ouro
        public float CrystalDustMultiplierBonus; // ex: 0.40f = +40% Pó de Estrela

        // Status Effects 3D aplicados ao beber (Protect, Shell, Haste, Regen, Reraise, Reflect, Faith...)
        public List<StatusEffectType> InflictedBuffStatuses = new List<StatusEffectType>();

        // Duração (expira quando tempo OU combates chegam a zero)
        public float DurationSeconds = 180f;
        public int DurationCombats = 3;

        // Feedback visual 3D associado ao beber a poção
        public string VfxSkillId = "alq_soro";
    }

    [Serializable]
    public class ActivePotionBuff
    {
        public string PotionId;
        public string Name;
        public PotionBuffCategory Category;
        public int Tier = 1;

        public float RemainingSeconds;
        public float TotalSeconds;
        public int RemainingCombats;

        public int BonusAtkFlat;
        public float BonusAtkPercent;
        public int BonusMagFlat;
        public float BonusMagPercent;
        public int BonusDefFlat;
        public float DamageReductionPct;
        public int BonusSpeedFlat;
        public float BonusHastePct;
        public int BonusMoveRange;
        public int BonusMaxHp;
        public int BonusMaxMp;
        public float BonusCritChance;
        public float BonusCritDamage;
        public float BonusHitChance;

        public float RegenHpPerSecond;
        public float RegenHpPercentPerSecond;
        public float RegenCarryBuffer;
        public float RegenMpPercentPerSecond;
        public float RegenMpCarryBuffer;
        public bool UsesSplitRegenTimers;
        public float HpRegenRemainingSeconds;
        public float MpRegenRemainingSeconds;
        public bool GrantsDebuffImmunity;
        public float XpMultiplierBonus;
        public float JpMultiplierBonus;
        public float GoldMultiplierBonus;
        public float CrystalDustMultiplierBonus;

        public string BuildCompactSummary()
        {
            var parts = new List<string>(4);
            if (BonusAtkFlat > 0 || BonusAtkPercent > 0f)
                parts.Add($"+{BonusAtkFlat} ATQ{(BonusAtkPercent > 0f ? $"/{BonusAtkPercent * 100f:0}%" : "")}");
            if (BonusMagFlat > 0 || BonusMagPercent > 0f)
                parts.Add($"+{BonusMagFlat} MAG{(BonusMagPercent > 0f ? $"/{BonusMagPercent * 100f:0}%" : "")}");
            if (BonusDefFlat > 0 || DamageReductionPct > 0f)
                parts.Add($"+{BonusDefFlat} DEF{(DamageReductionPct > 0f ? $"/-{DamageReductionPct * 100f:0}% Dano" : "")}");
            if (BonusSpeedFlat > 0 || BonusHastePct > 0f)
                parts.Add($"+{BonusSpeedFlat} VEL{(BonusHastePct > 0f ? $"/+{BonusHastePct * 100f:0}% Acel." : "")}");
            if (BonusCritChance > 0f)
                parts.Add($"+{BonusCritChance * 100f:0}% Crítico");
            if (RegenHpPercentPerSecond > 0f)
                parts.Add($"+{RegenHpPercentPerSecond * 100f:0.#}% HP/s");
            else if (RegenHpPerSecond > 0f)
                parts.Add($"+{RegenHpPerSecond:0.#} HP/s");
            if (RegenMpPercentPerSecond > 0f)
                parts.Add($"+{RegenMpPercentPerSecond * 100f:0.##}% MP/s");
            if (GrantsDebuffImmunity)
                parts.Add("Imune a Efeitos Negativos");
            if (XpMultiplierBonus > 0f)
                parts.Add($"+{XpMultiplierBonus * 100f:0}% XP/JP");
            if (CrystalDustMultiplierBonus > 0f)
                parts.Add($"+{CrystalDustMultiplierBonus * 100f:0}% Pó de Estrela");
            if (GoldMultiplierBonus > 0f)
                parts.Add($"+{GoldMultiplierBonus * 100f:0}% SOB");
            if (parts.Count == 0)
            {
                if (BonusMaxHp > 0) parts.Add($"+{BonusMaxHp} HP Máx");
                if (BonusMaxMp > 0) parts.Add($"+{BonusMaxMp} MP Máx");
            }
            return string.Join(" · ", parts);
        }
    }

    /// <summary>
    /// Catálogo e motor completo do Sistema de Buff de Poções &amp; Elixires Cósmicos:
    /// - 15 Poções de Buff (9 categorias distintas que empilham entre si sem conflito!)
    /// - Regra inteligente de renovação/upgrade dentro da mesma categoria
    /// - Integração em tempo real (Regen HP/s + contagem regressiva), por combate, limpeza de debuffs,
    ///   imunidade a debuffs, Reraise/Revive e multiplicadores de XP/JP/Ouro/Pó de Estrela.
    /// </summary>
    public static class PotionBuffSystem
    {
        private static readonly Dictionary<string, PotionBuffDefinition> _catalog =
            new Dictionary<string, PotionBuffDefinition>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<PotionBuffDefinition> _orderedList = new List<PotionBuffDefinition>();

        private static readonly StatusEffectType[] AllCleanseableDebuffs =
        {
            StatusEffectType.Burn,
            StatusEffectType.Poison,
            StatusEffectType.Slow,
            StatusEffectType.Stun,
            StatusEffectType.Blind,
            StatusEffectType.Silence,
            StatusEffectType.Sleep,
            StatusEffectType.Immobilize,
            StatusEffectType.Disable,
            StatusEffectType.Stop,
            StatusEffectType.Petrify,
            StatusEffectType.Confuse,
            StatusEffectType.Berserk,
            StatusEffectType.Charm,
            StatusEffectType.Doom,
            StatusEffectType.Toad,
            StatusEffectType.Undead,
            StatusEffectType.Atheist
        };

        static PotionBuffSystem()
        {
            RegisterAllPotions();
        }

        public static IReadOnlyList<PotionBuffDefinition> AllPotions => _orderedList;

        public static PotionBuffDefinition Get(string itemId) =>
            !string.IsNullOrEmpty(itemId) && _catalog.TryGetValue(itemId, out var def) ? def : null;

        public static bool IsBuffPotion(string itemId) => Get(itemId) != null;

        private static void Add(PotionBuffDefinition def)
        {
            _catalog[def.ItemId] = def;
            _orderedList.Add(def);
        }

        private static void RegisterAllPotions()
        {
            // 1. Ofensivas Físicas
            Add(new PotionBuffDefinition
            {
                ItemId = "pot_fury_t1",
                DisplayName = "Poção de Fúria Cinética",
                Description = "+8 ATQ e +12% ATQ físico por 3 min (3 combates).",
                Category = PotionBuffCategory.OffensivePhysical,
                Tier = 1,
                BonusAtkFlat = 8,
                BonusAtkPercent = 0.12f,
                DurationSeconds = 180f,
                DurationCombats = 3,
                VfxSkillId = "suc_focus"
            });
            Add(new PotionBuffDefinition
            {
                ItemId = "pot_fury_t2",
                DisplayName = "Elixir de Fúria Solar",
                Description = "+18 ATQ, +22% ATQ físico e +5% Crítico por 5 min (5 combates).",
                Category = PotionBuffCategory.OffensivePhysical,
                Tier = 2,
                BonusAtkFlat = 18,
                BonusAtkPercent = 0.22f,
                BonusCritChance = 0.05f,
                DurationSeconds = 300f,
                DurationCombats = 5,
                VfxSkillId = "leg_pal_nova"
            });

            // 2. Ofensivas Mágicas
            Add(new PotionBuffDefinition
            {
                ItemId = "pot_arcane_t1",
                DisplayName = "Tônico de Foco Arcano",
                Description = "+8 MAG, +12% MAG e +15 MP Máx por 3 min (3 combates).",
                Category = PotionBuffCategory.OffensiveMagical,
                Tier = 1,
                BonusMagFlat = 8,
                BonusMagPercent = 0.12f,
                BonusMaxMp = 15,
                DurationSeconds = 180f,
                DurationCombats = 3,
                VfxSkillId = "alq_eter"
            });
            Add(new PotionBuffDefinition
            {
                ItemId = "pot_arcane_t2",
                DisplayName = "Elixir de Supernova Mental",
                Description = "+18 MAG, +24% MAG, +30 MP Máx e status Super-Sintonia por 5 min (5 combates).",
                Category = PotionBuffCategory.OffensiveMagical,
                Tier = 2,
                BonusMagFlat = 18,
                BonusMagPercent = 0.24f,
                BonusMaxMp = 30,
                InflictedBuffStatuses = new List<StatusEffectType> { StatusEffectType.Faith },
                DurationSeconds = 300f,
                DurationCombats = 5,
                VfxSkillId = "psi_faith"
            });

            // 3. Defensivas / Barreiras
            Add(new PotionBuffDefinition
            {
                ItemId = "pot_iron_t1",
                DisplayName = "Soro Pele de Titânio",
                Description = "+8 DEF, -12% Dano Recebido e status Campo Físico por 3 min (3 combates).",
                Category = PotionBuffCategory.DefensiveGuard,
                Tier = 1,
                BonusDefFlat = 8,
                DamageReductionPct = 0.12f,
                InflictedBuffStatuses = new List<StatusEffectType> { StatusEffectType.Protect },
                DurationSeconds = 180f,
                DurationCombats = 3,
                VfxSkillId = "lum_prot"
            });
            Add(new PotionBuffDefinition
            {
                ItemId = "pot_aegis_t2",
                DisplayName = "Elixir Aegis Duplo",
                Description = "+16 DEF, -20% Dano Recebido + Campo Físico e Campo Arcano por 5 min (5 combates).",
                Category = PotionBuffCategory.DefensiveGuard,
                Tier = 2,
                BonusDefFlat = 16,
                DamageReductionPct = 0.20f,
                InflictedBuffStatuses = new List<StatusEffectType> { StatusEffectType.Protect, StatusEffectType.Shell },
                DurationSeconds = 300f,
                DurationCombats = 5,
                VfxSkillId = "inv_sup"
            });
            Add(new PotionBuffDefinition
            {
                ItemId = "pot_reflect_veil",
                DisplayName = "Frasco Espelho de Fase",
                Description = "+10 DEF, +10 MAG e status Espelho de Fase (rebate magia inimiga) por 3 min (3 combates).",
                Category = PotionBuffCategory.DefensiveGuard,
                Tier = 2,
                BonusDefFlat = 10,
                BonusMagFlat = 10,
                DamageReductionPct = 0.10f,
                InflictedBuffStatuses = new List<StatusEffectType> { StatusEffectType.Reflect },
                DurationSeconds = 180f,
                DurationCombats = 3,
                VfxSkillId = "ron_sup"
            });

            // 4. Agilidade & Aceleração
            Add(new PotionBuffDefinition
            {
                ItemId = "pot_haste_t1",
                DisplayName = "Poção de Reflexos Quânticos",
                Description = "+4 Velocidade, +18% de Aceleração, +1 Movimento e status Aceleração por 3 min (3 combates).",
                Category = PotionBuffCategory.AgilityHaste,
                Tier = 1,
                InstantCtBoost = 25f,
                BonusSpeedFlat = 4,
                BonusHastePct = 0.18f,
                BonusMoveRange = 1,
                InflictedBuffStatuses = new List<StatusEffectType> { StatusEffectType.Haste },
                DurationSeconds = 180f,
                DurationCombats = 3,
                VfxSkillId = "cro_haste"
            });

            // 5. Crítico & Precisão
            Add(new PotionBuffDefinition
            {
                ItemId = "pot_crit_t1",
                DisplayName = "Elixir Olho de Águia",
                Description = "+15% Crítico, +25% Dano Crítico e +10% Precisão por 4 min (4 combates).",
                Category = PotionBuffCategory.PrecisionCritical,
                Tier = 1,
                BonusCritChance = 0.15f,
                BonusCritDamage = 0.25f,
                BonusHitChance = 0.10f,
                DurationSeconds = 240f,
                DurationCombats = 4,
                VfxSkillId = "ati_carga"
            });

            // 6. Vitalidade & Regeneração Contínua
            Add(new PotionBuffDefinition
            {
                ItemId = "pot_vital_regen",
                DisplayName = "Soro Bio-Regenerativo",
                Description = "+45 HP Máx, cura 40 HP instantâneo, +6 HP/seg e status Nanoregeneração por 4 min (4 combates).",
                Category = PotionBuffCategory.VitalityRegen,
                Tier = 1,
                InstantHealHp = 40,
                BonusMaxHp = 45,
                RegenHpPerSecond = 6f,
                InflictedBuffStatuses = new List<StatusEffectType> { StatusEffectType.Regen },
                DurationSeconds = 240f,
                DurationCombats = 4,
                VfxSkillId = "lum_regen"
            });

            // 7. Purificação & Imunidade a Debuffs
            Add(new PotionBuffDefinition
            {
                ItemId = "pot_panacea",
                DisplayName = "Panacéia Estelar",
                Description = "Purifica TODOS os efeitos negativos imediatamente e concede Imunidade a Efeitos Negativos por 2 min (2 combates).",
                Category = PotionBuffCategory.StatusImmunity,
                Tier = 2,
                InstantHealHp = 35,
                CleanseAllDebuffs = true,
                GrantsDebuffImmunity = true,
                DurationSeconds = 120f,
                DurationCombats = 2,
                VfxSkillId = "alq_purif"
            });

            // 8. Soro Fênix (Revive ou Reraise Preventivo)
            Add(new PotionBuffDefinition
            {
                ItemId = "pot_phoenix_serum",
                DisplayName = "Soro Fênix de ANU",
                Description = "Revive aliado caído (50% HP) ou aplica Backup Vital + 30 HP Máx se estiver vivo.",
                Category = PotionBuffCategory.VitalityRegen,
                Tier = 2,
                InstantHealHp = 60,
                CanReviveDowned = true,
                BonusMaxHp = 30,
                InflictedBuffStatuses = new List<StatusEffectType> { StatusEffectType.Reraise },
                DurationSeconds = 300f,
                DurationCombats = 3,
                VfxSkillId = "lum_reraise"
            });

            // 9. Progressão & Loot (XP / JP / Pó de Estrela / Soberanos)
            Add(new PotionBuffDefinition
            {
                ItemId = "pot_xp_boost",
                DisplayName = "Tônico Neural de Sabedoria",
                Description = "+50% XP e +50% JP ganhos em combates e missões por 10 min (6 combates).",
                Category = PotionBuffCategory.ProgressionAndLoot,
                Tier = 2,
                XpMultiplierBonus = 0.50f,
                JpMultiplierBonus = 0.50f,
                DurationSeconds = 600f,
                DurationCombats = 6,
                VfxSkillId = "ora_accelerate_pulse"
            });
            Add(new PotionBuffDefinition
            {
                ItemId = "pot_crystal_luck",
                DisplayName = "Elixir Ressonância de Cristal",
                Description = "+40% Pó de Estrela e +35% SOB obtidos em batalhas e diárias por 10 min (6 combates).",
                Category = PotionBuffCategory.ProgressionAndLoot,
                Tier = 2,
                CrystalDustMultiplierBonus = 0.40f,
                GoldMultiplierBonus = 0.35f,
                DurationSeconds = 600f,
                DurationCombats = 6,
                VfxSkillId = "sin_song"
            });

            // 10. Elixir Supremo Cósmico (categoria própria — empilha com todos os outros!)
            Add(new PotionBuffDefinition
            {
                ItemId = "pot_supreme_anu",
                DisplayName = "Elixir Supremo da Borboleta de ANU",
                Description = "+15 ATQ/MAG, +12 DEF, +4 VEL, +80 HP Máx, +12% Crítico, +25% XP/JP/Cristal + Aceleração & Nanoregeneração por 6 min!",
                Category = PotionBuffCategory.CosmicElixir,
                Tier = 3,
                InstantHealHp = 100,
                BonusAtkFlat = 15,
                BonusAtkPercent = 0.15f,
                BonusMagFlat = 15,
                BonusMagPercent = 0.15f,
                BonusDefFlat = 12,
                DamageReductionPct = 0.12f,
                BonusSpeedFlat = 4,
                BonusHastePct = 0.15f,
                BonusMaxHp = 80,
                BonusCritChance = 0.12f,
                BonusCritDamage = 0.20f,
                RegenHpPerSecond = 8f,
                XpMultiplierBonus = 0.25f,
                JpMultiplierBonus = 0.25f,
                CrystalDustMultiplierBonus = 0.25f,
                InflictedBuffStatuses = new List<StatusEffectType> { StatusEffectType.Haste, StatusEffectType.Regen },
                DurationSeconds = 360f,
                DurationCombats = 5,
                VfxSkillId = "lum_holy"
            });
        }

        /// <summary>Disparado quando qualquer poção de buff é bebida com sucesso (para VFX de chuva líquida, aura e áudio).</summary>
        public static event Action<CombatUnitState, string, string> PotionDrunk;

        /// <summary>
        /// Resolve a categoria canônica de efeito ativo de qualquer poção (buffs, vida contínua T1..T6 e mana contínua).
        /// Retorna <see cref="PotionBuffCategory.None"/> para poções instantâneas sem duração contínua (ex.: CT ou Esquecimento).
        /// </summary>
        public static PotionBuffCategory ResolvePotionCategory(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return PotionBuffCategory.None;
            var buffDef = Get(itemId);
            if (buffDef != null) return buffDef.Category;
            if (CombatEarlyGameBalanceSystem.GetHealingPotionSpec(itemId) != null)
                return PotionBuffCategory.VitalityRegen;
            if (CombatEarlyGameBalanceSystem.GetManaPotionSpec(itemId) != null)
                return PotionBuffCategory.ManaRegen;
            return PotionBuffCategory.None;
        }

        /// <summary>
        /// Verifica se o herói já está sob efeito ativo de uma poção do mesmo tipo/categoria (Buff, Vida ou Mana).
        /// </summary>
        public static bool TryGetActiveSameTypeBuff(CombatUnitState target, string itemId, out ActivePotionBuff activeBuff)
        {
            activeBuff = null;
            if (target == null || !target.IsAlive || target.CanBeRevived || target.ActivePotionBuffs == null)
                return false;

            var category = ResolvePotionCategory(itemId);
            if (category == PotionBuffCategory.None)
                return false;

            for (int i = 0; i < target.ActivePotionBuffs.Count; i++)
            {
                var buff = target.ActivePotionBuffs[i];
                if (buff != null && buff.Category == category && buff.RemainingSeconds > 0f)
                {
                    activeBuff = buff;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Consome e aplica uma poção de buff a uma unidade (da Mochila Médica ou do Inventário).
        /// Respeita empilhamento entre categorias diferentes e renovação/upgrade dentro da mesma categoria!
        /// </summary>
        public static bool DrinkBuffPotion(
            CombatUnitState target,
            string potionItemId,
            MedicalBackpackState backpack,
            InventorySystem fallbackInv,
            out string reason)
        {
            if (target == null)
            {
                reason = "Unidade alvo inválida.";
                return false;
            }

            var def = Get(potionItemId);
            if (def == null)
            {
                reason = "Este item não é uma Poção de Buff registrada.";
                return false;
            }

            if (target.IsPermanentlyDead)
            {
                reason = $"{target.DisplayNameWithStars} não pode receber poções neste estado.";
                return false;
            }

            if (!target.IsAlive && !(def.CanReviveDowned && target.CanBeRevived))
            {
                reason = $"{target.DisplayNameWithStars} está caído! Use o Soro Fênix de ANU ou uma Poção de Cura para revivê-lo.";
                return false;
            }

            // Regra estrita: se o alvo vivo já estiver sob efeito de QUALQUER poção do mesmo tipo/categoria, bloqueia sem consumir!
            if (target.IsAlive && target.ActivePotionBuffs != null)
            {
                var existingSameCat = target.ActivePotionBuffs.Find(b => b != null && b.Category == def.Category && b.RemainingSeconds > 0f);
                if (existingSameCat != null)
                {
                    int secs = Math.Max(1, (int)Math.Ceiling(existingSameCat.RemainingSeconds));
                    reason = LocalizationCatalog.T(
                        $"{target.DisplayNameWithStars} já está sob efeito de uma poção do mesmo tipo ({existingSameCat.Name} · {secs}s restantes).",
                        $"{target.DisplayNameWithStars} is already under a potion of the same type ({existingSameCat.Name} · {secs}s left).");
                    return false;
                }
            }

            bool fromBackpack = backpack != null && backpack.TryConsumeOne(potionItemId);
            if (!fromBackpack)
            {
                if (fallbackInv == null || !fallbackInv.RemoveItem(potionItemId, 1))
                {
                    reason = $"Você não possui {def.DisplayName} disponível.";
                    return false;
                }
            }

            if (target.ActivePotionBuffs == null)
                target.ActivePotionBuffs = new List<ActivePotionBuff>();

            // Revive se necessário
            bool revived = false;
            if (def.CanReviveDowned && target.CanBeRevived)
            {
                target.IsDowned = false;
                target.DownedRoundsRemaining = 0;
                target.CurrentHp = Math.Max(1, target.MaxHp / 2);
                revived = true;
            }

            // Purifica todos os debuffs se for Panacéia
            int cleansedCount = 0;
            if (def.CleanseAllDebuffs && target.Statuses != null)
            {
                for (int i = target.Statuses.Count - 1; i >= 0; i--)
                {
                    if (IsDebuff(target.Statuses[i].Type))
                    {
                        target.Statuses.RemoveAt(i);
                        cleansedCount++;
                    }
                }
            }

            // Substitui buff anterior da MESMA categoria (mantendo buffs das outras 8 categorias empilhados!)
            target.ActivePotionBuffs.RemoveAll(b => b.Category == def.Category);
            var active = new ActivePotionBuff
            {
                PotionId = def.ItemId,
                Name = def.DisplayName,
                Category = def.Category,
                Tier = def.Tier,
                RemainingSeconds = def.DurationSeconds,
                TotalSeconds = def.DurationSeconds,
                RemainingCombats = def.DurationCombats,
                BonusAtkFlat = def.BonusAtkFlat,
                BonusAtkPercent = def.BonusAtkPercent,
                BonusMagFlat = def.BonusMagFlat,
                BonusMagPercent = def.BonusMagPercent,
                BonusDefFlat = def.BonusDefFlat,
                DamageReductionPct = def.DamageReductionPct,
                BonusSpeedFlat = def.BonusSpeedFlat,
                BonusHastePct = def.BonusHastePct,
                BonusMoveRange = def.BonusMoveRange,
                BonusMaxHp = def.BonusMaxHp,
                BonusMaxMp = def.BonusMaxMp,
                BonusCritChance = def.BonusCritChance,
                BonusCritDamage = def.BonusCritDamage,
                BonusHitChance = def.BonusHitChance,
                RegenHpPerSecond = def.RegenHpPerSecond,
                RegenHpPercentPerSecond = def.RegenHpPercentPerSecond,
                GrantsDebuffImmunity = def.GrantsDebuffImmunity,
                XpMultiplierBonus = def.XpMultiplierBonus,
                JpMultiplierBonus = def.JpMultiplierBonus,
                GoldMultiplierBonus = def.GoldMultiplierBonus,
                CrystalDustMultiplierBonus = def.CrystalDustMultiplierBonus
            };
            target.ActivePotionBuffs.Add(active);

            // Aplica Status Effects 3D correspondentes (Protect, Shell, Haste, Regen, Reflect, Faith, Reraise)
            if (def.InflictedBuffStatuses != null && def.InflictedBuffStatuses.Count > 0)
            {
                if (target.Statuses == null) target.Statuses = new List<ActiveStatusEffect>();
                foreach (var st in def.InflictedBuffStatuses)
                {
                    var cur = target.Statuses.Find(s => s.Type == st);
                    if (cur != null)
                        cur.RemainingSeconds = Math.Max(cur.RemainingSeconds, def.DurationSeconds);
                    else
                        target.Statuses.Add(new ActiveStatusEffect { Type = st, RemainingSeconds = def.DurationSeconds });
                }
            }

            // Efeitos instantâneos (HP / CT / MP se permitido)
            if (def.InstantHealHp > 0 && !revived)
                target.CurrentHp = Math.Min(target.MaxHp, target.CurrentHp + def.InstantHealHp);
            if (def.InstantRestoreMp > 0)
                target.CurrentMp = Math.Min(target.MaxMp, target.CurrentMp + def.InstantRestoreMp);
            if (def.InstantCtBoost > 0f)
                target.ChargeTime = Math.Min(100f, target.ChargeTime + def.InstantCtBoost);

            string extra = revived ? " [REVIVIDO!]" : (cleansedCount > 0 ? $" [{cleansedCount} debuff(s) purificados!]" : "");
            reason = $"{target.DisplayNameWithStars} bebeu {def.DisplayName}! ({active.BuildCompactSummary()}){extra}";
            PotionDrunk?.Invoke(target, def.ItemId, def.DisplayName);
            return true;
        }

        /// <summary>
        /// Atualiza a duração em tempo real e a regeneração contínua (HP/s) dos buffs de poção de todo o esquadrão.
        /// </summary>
        public static void TickPotionBuffs(IEnumerable<CombatUnitState> units, float deltaSeconds, List<string> expiredLogs = null)
        {
            if (units == null || deltaSeconds <= 0f) return;

            foreach (var u in units)
            {
                if (u == null || u.ActivePotionBuffs == null || u.ActivePotionBuffs.Count == 0) continue;

                for (int i = u.ActivePotionBuffs.Count - 1; i >= 0; i--)
                {
                    var b = u.ActivePotionBuffs[i];
                    float beforeRem = Math.Max(0f, b.RemainingSeconds);
                    float effDt = Math.Min(deltaSeconds, beforeRem);
                    b.RemainingSeconds -= deltaSeconds;

                    float hpDt = b.UsesSplitRegenTimers
                        ? Math.Min(deltaSeconds, Math.Max(0f, b.HpRegenRemainingSeconds))
                        : effDt;
                    if (b.UsesSplitRegenTimers)
                        b.HpRegenRemainingSeconds = Math.Max(0f, b.HpRegenRemainingSeconds - deltaSeconds);

                    float hpPerSec = b.RegenHpPerSecond + (b.RegenHpPercentPerSecond > 0f ? u.MaxHp * b.RegenHpPercentPerSecond : 0f);
                    if (hpPerSec > 0f && hpDt > 0f && u.IsAlive && u.CurrentHp < u.MaxHp)
                    {
                        b.RegenCarryBuffer += hpPerSec * hpDt;
                        int healInt = (int)Math.Floor(b.RegenCarryBuffer + 1e-4f);
                        if (healInt > 0)
                        {
                            b.RegenCarryBuffer = Math.Max(0f, b.RegenCarryBuffer - healInt);
                            u.CurrentHp = Math.Min(u.MaxHp, u.CurrentHp + healInt);
                        }
                    }

                    float mpDt = b.UsesSplitRegenTimers
                        ? Math.Min(deltaSeconds, Math.Max(0f, b.MpRegenRemainingSeconds))
                        : effDt;
                    if (b.UsesSplitRegenTimers)
                        b.MpRegenRemainingSeconds = Math.Max(0f, b.MpRegenRemainingSeconds - deltaSeconds);

                    float mpPerSec = b.RegenMpPercentPerSecond > 0f ? u.MaxMp * b.RegenMpPercentPerSecond : 0f;
                    if (mpPerSec > 0f && mpDt > 0f && u.IsAlive && u.CurrentMp < u.MaxMp)
                    {
                        b.RegenMpCarryBuffer += mpPerSec * mpDt;
                        int mpInt = (int)Math.Floor(b.RegenMpCarryBuffer + 1e-4f);
                        if (mpInt > 0)
                        {
                            b.RegenMpCarryBuffer = Math.Max(0f, b.RegenMpCarryBuffer - mpInt);
                            u.CurrentMp = Math.Min(u.MaxMp, u.CurrentMp + mpInt);
                        }
                    }

                    if (b.RemainingSeconds <= 0f)
                    {
                        expiredLogs?.Add($"Efeito da poção {b.Name} expirou em {u.DisplayNameWithStars}.");
                        u.ActivePotionBuffs.RemoveAt(i);
                    }
                }

                u.CurrentHp = Math.Min(u.CurrentHp, u.MaxHp);
                u.CurrentMp = Math.Min(u.CurrentMp, u.MaxMp);
            }
        }

        /// <summary>Decrementa a contagem de combates dos buffs de poção ao fim de cada batalha.</summary>
        public static void AdvanceCombatPotionBuffs(IEnumerable<CombatUnitState> units)
        {
            if (units == null) return;
            foreach (var u in units)
            {
                if (u?.ActivePotionBuffs == null) continue;
                for (int i = u.ActivePotionBuffs.Count - 1; i >= 0; i--)
                {
                    u.ActivePotionBuffs[i].RemainingCombats--;
                    if (u.ActivePotionBuffs[i].RemainingCombats <= 0)
                        u.ActivePotionBuffs.RemoveAt(i);
                }
                u.CurrentHp = Math.Min(u.CurrentHp, u.MaxHp);
                u.CurrentMp = Math.Min(u.CurrentMp, u.MaxMp);
            }
        }

        public static bool IsDebuff(StatusEffectType type)
        {
            for (int i = 0; i < AllCleanseableDebuffs.Length; i++)
            {
                if (AllCleanseableDebuffs[i] == type) return true;
            }
            return false;
        }
    }
}
