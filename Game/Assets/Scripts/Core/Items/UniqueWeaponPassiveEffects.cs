namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Passivas de combate das armas unicas e lendarias (wpn_leg_* e boss_lamina_carapaca_colosso).
    /// Fonte unica reutilizada por GearPassiveEffectsEngine e pelos hooks de combate.
    ///
    /// Fase 1 (ApplyToGearPassives): reutiliza campos ja existentes em GearPassiveSummary.
    /// Fase 2 (helpers de consulta): expoe modificadores dedicados para alcance, Skillchain Lv.3/4,
    /// Magic Burst, dano de Luz e multiplicador de Headshot sem inchar GearPassiveEffectsEngine.
    /// </summary>
    public static class UniqueWeaponPassiveEffects
    {
        public const string QuebradoraId = "wpn_leg_quebradora";
        public const string MercenarioId = "wpn_leg_mercenario";
        public const string CorsarioId = "wpn_leg_corsario";
        public const string ColossoBladeId = BossUniqueItemRules.LaminaCarapacaColossoId;
        public const string PaladinaSolarId = "wpn_leg_paladina_solar";
        public const string GraoArquitetoId = "wpn_leg_grao_arquiteto";
        public const string GemeosId = "wpn_leg_gemeos";
        public const string EngenheiroId = "wpn_leg_engenheiro";

        public const float QuebradoraDefPenetrationPercent = 0.40f;
        public const float QuebradoraKnockbackBonusMeters = 1.5f;
        public const float MercenarioCritDamageBonusPercent = 0.50f;
        public const float CorsarioBonusDropRatePercent = 0.25f;
        public const float ColossoBladeDefPenetrationPercent = 0.15f;

        public const int PaladinaSolarSkillBonusRange = 1;
        public const float PaladinaSolarLightDamageBonusPercent = 0.40f;
        public const float GraoArquitetoSkillchainLv34Bonus = 0.45f;
        public const float GemeosMagicBurstExtraPercent = 1.0f;
        public const float EngenheiroHeadshotDamageBonusPercent = 1.0f;

        private static string NormalizeWeaponId(string equippedWeaponId)
        {
            return string.IsNullOrWhiteSpace(equippedWeaponId)
                ? ""
                : equippedWeaponId.Trim().ToLowerInvariant();
        }

        /// <summary>
        /// Aplica os modificadores imediatos da arma equipada no resumo de passivas (null-safe).
        /// </summary>
        public static void ApplyToGearPassives(string equippedWeaponId, GearPassiveSummary s)
        {
            if (s == null || string.IsNullOrWhiteSpace(equippedWeaponId)) return;

            switch (NormalizeWeaponId(equippedWeaponId))
            {
                case QuebradoraId:
                    s.DefPenetrationPercent += QuebradoraDefPenetrationPercent;
                    s.KnockbackBonusMeters += QuebradoraKnockbackBonusMeters;
                    break;
                case MercenarioId:
                    s.CritDamageBonusPercent += MercenarioCritDamageBonusPercent;
                    break;
                case CorsarioId:
                    s.BonusDropRatePercent += CorsarioBonusDropRatePercent;
                    break;
                case ColossoBladeId:
                    s.DefPenetrationPercent += ColossoBladeDefPenetrationPercent;
                    break;
            }
        }

        /// <summary>Bonus de alcance de skills (em tiles) concedido pela arma equipada.</summary>
        public static int GetSkillBonusRange(string equippedWeaponId)
        {
            return NormalizeWeaponId(equippedWeaponId) == PaladinaSolarId
                ? PaladinaSolarSkillBonusRange
                : 0;
        }

        /// <summary>Bonus aditivo para Skillchains Lv.3 e Lv.4 concedido pela arma equipada.</summary>
        public static float GetSkillchainLv34Bonus(string equippedWeaponId)
        {
            return NormalizeWeaponId(equippedWeaponId) == GraoArquitetoId
                ? GraoArquitetoSkillchainLv34Bonus
                : 0f;
        }

        /// <summary>Bonus extra de Magic Burst (1.0f = dobra o bonus) concedido pela arma equipada.</summary>
        public static float GetMagicBurstExtraPercent(string equippedWeaponId)
        {
            return NormalizeWeaponId(equippedWeaponId) == GemeosId
                ? GemeosMagicBurstExtraPercent
                : 0f;
        }

        /// <summary>Bonus percentual de dano de Luz concedido pela arma equipada.</summary>
        public static float GetLightDamageBonusPercent(string equippedWeaponId)
        {
            return NormalizeWeaponId(equippedWeaponId) == PaladinaSolarId
                ? PaladinaSolarLightDamageBonusPercent
                : 0f;
        }

        /// <summary>Bonus percentual de dano de Headshot (1.0f = 2x) concedido pela arma equipada.</summary>
        public static float GetHeadshotDamageBonusPercent(string equippedWeaponId)
        {
            return NormalizeWeaponId(equippedWeaponId) == EngenheiroId
                ? EngenheiroHeadshotDamageBonusPercent
                : 0f;
        }

        /// <summary>Indica se a arma possui passiva numerica ou helper de combate registrado aqui.</summary>
        public static bool HasUniqueCombatPassive(string equippedWeaponId)
        {
            switch (NormalizeWeaponId(equippedWeaponId))
            {
                case QuebradoraId:
                case MercenarioId:
                case CorsarioId:
                case ColossoBladeId:
                case PaladinaSolarId:
                case GraoArquitetoId:
                case GemeosId:
                case EngenheiroId:
                    return true;
                default:
                    return false;
            }
        }
    }
}
