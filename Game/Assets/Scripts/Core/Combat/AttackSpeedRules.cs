using System;
using System.Globalization;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Fórmula ÚNICA da velocidade de ataque básico do herói, em ATAQUES POR SEGUNDO (/s).
    /// É a mesma que o combate usa (intervalo do golpe básico) e que a tela de atributos, a ficha do herói e os
    /// tooltips mostram — mesmo nome ("Velocidade de Ataque") e mesma unidade (/s) em todo lugar.
    ///
    ///   ataques/s = ((CombatTuning.BaseAttackSpeedMultiplier * CombatTuning.PlayerAttackSpeedMultiplier) / 2,20 s)  base (1,125 / 2,2 = 0,51/s)
    ///             × (1 + Destreza × 3% por ponto acima de 10, teto +100%)     destreza
    ///             × tipo da arma equipada (leve +10%, normal 0%, pesada -10%) arma
    ///             × (1 + bônus % de equipamentos/gemas/anéis/conjuntos)       itens
    ///   limitado a [0,40 ; 2,50]/s.
    /// Haste/Slow/poções continuam multiplicando por cima, em tempo real, dentro do combate.
    /// </summary>
    public static class AttackSpeedRules
    {
        public const float BaseIntervalSeconds = 2.20f;
        public const float DexBonusPerPoint = 0.03f;
        public const float DexBonusCap = 1.00f;
        public const float MinAttacksPerSecond = 0.40f;
        public const float MaxAttacksPerSecond = 2.50f;
        public const float DualPistolsSpeedMultiplier = 1.28f;
        public const float DualWieldMeleeSpeedMultiplier = 1.10f;

        /// <summary>Ataques/s do herói nível 1 base (Destreza 10, sem arma): (1,5 * 0,75) / 2,2 (~0,51/s).</summary>
        public static float BaseAttacksPerSecond => (CombatTuning.BaseAttackSpeedMultiplier * CombatTuning.PlayerAttackSpeedMultiplier) / BaseIntervalSeconds;

        public static float DexBonus(int dexDelta)
        {
            return Math.Min(DexBonusCap, Math.Max(0, dexDelta) * DexBonusPerPoint);
        }

        /// <summary>Multiplicador pelo tipo da arma (1,00 = normal; Pistolas = mais ágeis).</summary>
        public static float WeaponKindMultiplier(WeaponKind kind)
        {
            switch (kind)
            {
                case WeaponKind.DualPistols:
                    return 1.22f;
                case WeaponKind.HiddenBlade:
                case WeaponKind.Rapier:
                case WeaponKind.WarFans:
                case WeaponKind.Chakram:
                    return 1.10f;
                case WeaponKind.Axe:
                case WeaponKind.Scythe:
                case WeaponKind.Rifle:
                    return 0.90f;
                default:
                    return 1.00f;
            }
        }

        public static float DualWieldSpeedMultiplier(CombatUnitState u)
        {
            if (u == null || !u.IsDualWieldingTwoWeapons) return 1.00f;
            return u.IsUsingDualPistols ? DualPistolsSpeedMultiplier : DualWieldMeleeSpeedMultiplier;
        }

        public static float AttacksPerSecond(CombatUnitState u)
        {
            if (u == null) return BaseAttacksPerSecond;
            float aps = BaseAttacksPerSecond
                        * (1f + DexBonus(u.DexDelta))
                        * WeaponKindMultiplier(u.EquippedWeaponKind)
                        * DualWieldSpeedMultiplier(u)
                        * (1f + Math.Max(0f, u.EquippedAttackSpeedBonusPercent));
            return Math.Min(MaxAttacksPerSecond, Math.Max(MinAttacksPerSecond, aps));
        }

        /// <summary>Intervalo (s) entre golpes básicos do herói.</summary>
        public static float IntervalSeconds(CombatUnitState u) => 1f / AttacksPerSecond(u);

        /// <summary>Quanto um bônus percentual de item (ex.: 0,04 = +4%) soma em ataques/s sobre a base.</summary>
        public static float PercentBonusAsAttacksPerSecond(float percent) => BaseAttacksPerSecond * percent;

        public const string NamePt = "Velocidade de Ataque";
        public const string NameEn = "Attack Speed";
        public const string ShortPt = "Vel. de Ataque";
        public const string ShortEn = "Atk Speed";

        public static string Format(float aps, GameLanguage lang)
        {
            return aps.ToString("0.00", Culture(lang)) + "/s";
        }

        public static string FormatSigned(float delta, GameLanguage lang)
        {
            return (delta < 0f ? "-" : "+") + Math.Abs(delta).ToString("0.00", Culture(lang)) + "/s";
        }

        private static CultureInfo Culture(GameLanguage lang) =>
            LocalizationCatalog.IsPortuguese(lang) ? new CultureInfo("pt-BR") : CultureInfo.InvariantCulture;
    }
}
