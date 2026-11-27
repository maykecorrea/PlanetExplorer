using System;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Sistema Exclusivo de Escalonamento Dinâmico das Armas Únicas (Tier 6 — Heróis Lendários),
    /// Despertar Progressivo de Slots de Gema (0 -> 5), Recrutamento da Party na Média (MainHeroLevel ± 1)
    /// e Bloqueio de Nível Mínimo por Planeta para controlar a progressão média do jogo.
    ///
    /// REGRA RÍGIDA:
    /// - O escalonamento de status e abertura de gemas por nível aplica-se EXCLUSIVAMENTE a Armas Únicas (Tier 6).
    /// - NÃO altera a lógica de crescimento de atributos base dos personagens nem os equipamentos de Tiers 1..5.
    /// </summary>
    public static class UniqueWeaponScalingSystem
    {
        public const int MaxCharacterLevel = 100;
        public const float Level1StatScale = 0.18f;
        public const float Level100StatScale = 1.00f;
        public const float Level1CritHitScale = 0.40f;

        /// <summary>
        /// Retorna true exclusivamente para Armas Únicas (Tier 6) que escalam conforme o nível do portador.
        /// </summary>
        public static bool IsDynamicUniqueWeapon(ItemDefinition def)
        {
            return def != null
                && def.Category == ItemCategory.Equipment
                && def.EquipSlot == EquipmentSlot.Weapon
                && def.RarityTier == EquipmentRarityTier.Unique;
        }

        /// <summary>
        /// Multiplicador de status da Arma Única relativo ao nível atual do portador (1..100).
        /// Lv.1 = 18% do teto (forte/lendária para o início, sem quebrar o balanceamento) -> Lv.100 = 100% do teto.
        /// </summary>
        public static float ComputeWeaponStatMultiplier(int holderLevel)
        {
            int lv = Math.Max(1, Math.Min(MaxCharacterLevel, holderLevel));
            float t = (lv - 1) / (float)(MaxCharacterLevel - 1);
            return Level1StatScale + (Level100StatScale - Level1StatScale) * t;
        }

        /// <summary>
        /// Multiplicador suave de Crit%/Hit% para Armas Únicas (40% no Lv.1 até 100% no Lv.100).
        /// </summary>
        public static float ComputeWeaponCritHitMultiplier(int holderLevel)
        {
            int lv = Math.Max(1, Math.Min(MaxCharacterLevel, holderLevel));
            float t = (lv - 1) / (float)(MaxCharacterLevel - 1);
            return Level1CritHitScale + (1.0f - Level1CritHitScale) * t;
        }

        /// <summary>
        /// Escala um bônus inteiro (ATK, MAG, DEF, STR, etc.) SOMENTE se o item for Arma Única Tier 6.
        /// </summary>
        public static int ScaleIntBonus(ItemDefinition def, int rawBonus, int holderLevel)
        {
            if (rawBonus == 0 || !IsDynamicUniqueWeapon(def)) return rawBonus;
            float mult = ComputeWeaponStatMultiplier(holderLevel);
            int scaled = (int)Math.Round(rawBonus * mult);
            return rawBonus > 0 ? Math.Max(1, scaled) : scaled;
        }

        /// <summary>
        /// Escala um bônus percentual (Crit%, Hit%) SOMENTE se o item for Arma Única Tier 6.
        /// </summary>
        public static float ScaleFloatBonus(ItemDefinition def, float rawBonus, int holderLevel)
        {
            if (Math.Abs(rawBonus) < 0.00001f || !IsDynamicUniqueWeapon(def)) return rawBonus;
            return rawBonus * ComputeWeaponCritHitMultiplier(holderLevel);
        }

        /// <summary>
        /// Despertar progressivo de Slots de Gema EXCLUSIVO de Armas Únicas (Tier 6):
        /// Início do game (Lv. 1–14) = 0 Gemas!
        /// Lv. 15–29 = 1 Gema | Lv. 30–49 = 2 Gemas | Lv. 50–69 = 3 Gemas | Lv. 70–84 = 4 Gemas | Lv. 85–100 = 5 Gemas.
        /// Para equipamentos de Tiers 1..5, devolve def.GemSlots fixo sem alteração.
        /// </summary>
        public static int GetUnlockedGemSlots(ItemDefinition def, int holderLevel)
        {
            if (def == null) return 0;
            if (!IsDynamicUniqueWeapon(def)) return def.GemSlots;
            return GetUniqueWeaponGemSlotsForLevel(holderLevel);
        }

        public static int GetUniqueWeaponGemSlotsForLevel(int holderLevel)
        {
            int lv = Math.Max(1, Math.Min(MaxCharacterLevel, holderLevel));
            if (lv >= 85) return 5;
            if (lv >= 70) return 4;
            if (lv >= 50) return 3;
            if (lv >= 30) return 2;
            if (lv >= 15) return 1;
            return 0;
        }

        /// <summary>
        /// Calcula o nível de um personagem (Herói Lendário ou aliado) ao entrar na Party:
        /// SEMPRE na média do Personagem Principal (MainHeroLevel - 1, MainHeroLevel ou MainHeroLevel + 1).
        /// </summary>
        public static int ResolveRecruitedAllyLevel(int mainHeroLevel, string recruitId = null, Random rng = null)
        {
            int heroLv = Math.Max(1, Math.Min(MaxCharacterLevel, mainHeroLevel));
            int delta;
            if (rng != null)
            {
                delta = rng.Next(-1, 2); // -1, 0 ou +1
            }
            else if (!string.IsNullOrEmpty(recruitId))
            {
                // Determinístico variando entre -1, 0 e +1 conforme o personagem recrutado
                int hash = 17;
                for (int i = 0; i < recruitId.Length; i++)
                    hash = unchecked(hash * 31 + recruitId[i]);
                delta = (Math.Abs(hash) % 3) - 1; // -1, 0 ou +1
            }
            else
            {
                delta = 0;
            }
            return Math.Max(1, Math.Min(MaxCharacterLevel, heroLv + delta));
        }

        /// <summary>
        /// Nível mínimo oficial exigido para desbloquear/entrar em cada planeta (controle de progressão média).
        /// </summary>
        public static int GetPlanetRequiredMinLevel(string planetId)
        {
            if (string.IsNullOrEmpty(planetId)) return 1;
            switch (planetId.Trim().ToLowerInvariant())
            {
                case "planet_terra_verde":
                case "planet_01_terra_nova":
                    return 1;
                case "planet_oceania":
                    return 12;
                case "planet_cristal":
                case "planet_02_aetherion":
                    return 25;
                case "planet_vulcan":
                case "planet_03_pyros_iv":
                    return 42;
                case "planet_duna":
                    return 58;
                case "planet_ferrum_ix":
                    return 68;
                case "planet_no_zero":
                    return 74;
                case "planet_miragem_vidro":
                    return 80;
                case "planet_selva_vyr":
                    return 85;
                case "planet_eclipse":
                case "planet_cidadela_final":
                    return 90;
                default:
                    return 1;
            }
        }

        public static bool CanEnterPlanetByLevel(string planetId, int mainHeroLevel, out int requiredLevel, out string reason)
        {
            requiredLevel = GetPlanetRequiredMinLevel(planetId);
            int heroLv = Math.Max(1, mainHeroLevel);
            if (heroLv < requiredLevel)
            {
                reason = $"BLOQUEADO POR NÍVEL: Este planeta exige Nível {requiredLevel} no Personagem Principal (atual: Lv. {heroLv}).";
                return false;
            }
            reason = $"Acesso liberado (Lv. {heroLv} >= mínimo Lv. {requiredLevel}).";
            return true;
        }
    }
}
