using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Combat.FFXI
{
    public enum EquipsetContext
    {
        Idle = 0,
        TpEngaged = 1,
        WeaponSkill = 2,
        Precast = 3,
        Midcast = 4
    }

    public sealed class EquipsetProfile
    {
        public EquipsetContext Context;
        public string Name;
        public Dictionary<EquipmentSlot, string> SlotItemIds = new Dictionary<EquipmentSlot, string>();
        public float FastCastPercent;       // Usado no Precast (cap 80%)
        public float DamageTakenReduction;  // -DT% (Idle)
        public float WeaponSkillDamageBonus;// WSD +% (WS)
        public int TpBonus;                 // +TP virtual para fTP (WS)
        public float MagicBurstBonus1;      // Cap 40% (Midcast)
        public float MagicBurstBonus2;      // Acima do cap (Midcast)
    }

    /// <summary>
    /// Sistema de Gear Swapping (Equipsets dinâmicos no meio do combate) estilo FFXI:
    /// - Armaduras e acessórios trocam instantaneamente em Idle / TP / WS / Precast (cap 80% Fast Cast) / Midcast.
    /// - Trocar arma principal ou secundária zera o TP para 0!
    /// </summary>
    public sealed class GearSwapLoadout
    {
        public const float CapFastCastPercent = 80f;

        private readonly Dictionary<EquipsetContext, EquipsetProfile> _sets = new Dictionary<EquipsetContext, EquipsetProfile>();
        public EquipsetContext ActiveContext { get; private set; } = EquipsetContext.Idle;

        public GearSwapLoadout()
        {
            foreach (EquipsetContext ctx in Enum.GetValues(typeof(EquipsetContext)))
                _sets[ctx] = new EquipsetProfile { Context = ctx, Name = ctx.ToString() };
        }

        public EquipsetProfile GetSet(EquipsetContext ctx) => _sets[ctx];

        /// <summary>
        /// Aplica um Equipset durante o combate. Retorna true se houve troca de arma principal/secundária (o que zera o TP).
        /// </summary>
        public bool SwapTo(EquipsetContext ctx, CombatUnitState unit, ref int currentTp)
        {
            ActiveContext = ctx;
            if (unit == null) return false;

            var set = _sets[ctx];
            bool weaponChanged = false;

            foreach (var kv in set.SlotItemIds)
            {
                if (string.IsNullOrEmpty(kv.Value)) continue;
                switch (kv.Key)
                {
                    case EquipmentSlot.Weapon:
                        if (unit.EquippedWeaponId != kv.Value)
                        {
                            unit.EquippedWeaponId = kv.Value;
                            weaponChanged = true;
                        }
                        break;
                    case EquipmentSlot.Shield:
                        if (unit.EquippedShieldOrOffhandId != kv.Value)
                        {
                            unit.EquippedShieldOrOffhandId = kv.Value;
                            weaponChanged = true;
                        }
                        break;
                    case EquipmentSlot.Armor: unit.EquippedArmorId = kv.Value; break;
                    case EquipmentSlot.Headpiece: unit.EquippedHeadpieceId = kv.Value; break;
                    case EquipmentSlot.Necklace: unit.EquippedNecklaceId = kv.Value; break;
                    case EquipmentSlot.Ring: unit.EquippedRingId = kv.Value; break;
                }
            }

            if (weaponChanged)
                currentTp = 0;

            return weaponChanged;
        }

        public float ComputeEffectiveCastTime(float baseCastSeconds)
        {
            var precast = _sets[EquipsetContext.Precast];
            float fc = Math.Max(0f, Math.Min(CapFastCastPercent, precast.FastCastPercent)) / 100f;
            return Math.Max(0.15f, baseCastSeconds * (1f - fc));
        }
    }
}
