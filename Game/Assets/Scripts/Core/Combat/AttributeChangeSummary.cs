using System;
using System.Collections.Generic;
using System.Globalization;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>Status de combate que os atributos primários alteram.</summary>
    public enum AttributeStatKind
    {
        MaxHp = 0,
        MaxMp = 1,
        PhysDamage = 2,
        MagicDamage = 3,
        Defense = 4,
        Speed = 5,
        CritChance = 6,
        HitChance = 7,
        DropBonus = 8,
        ManaRegen = 9,
        MaxWeight = 10,
        Resistance = 11,
        /// <summary>Velocidade de Ataque em ataques/s (<see cref="AttackSpeedRules"/>).</summary>
        AttackSpeed = 12
    }

    /// <summary>Valores de combate relevantes aos atributos, lidos do herói (exatos: incluem multiplicadores de classe/passivas).</summary>
    public struct AttributeStatSnapshot
    {
        public int MaxHp, MaxMp, Atk, Mag, Def, Speed;
        public float CritPct, HitPct, DropPct, ManaRegen, WeightBonus, AttackSpeed;

        public static AttributeStatSnapshot Capture(CombatUnitState u) => new AttributeStatSnapshot
        {
            MaxHp = u.MaxHp,
            MaxMp = u.MaxMp,
            Atk = u.EffectiveAtk,
            Mag = u.EffectiveMag,
            Def = u.EffectiveDef,
            Speed = u.EffectiveSpeed,
            CritPct = u.BonusCritChance * 100f,
            HitPct = u.BonusHitChance * 100f,
            DropPct = u.DropBonusChancePercent,
            ManaRegen = u.PassiveMpRegenPerSecond,
            WeightBonus = u.MaxCarryWeightBonus,
            AttackSpeed = AttackSpeedRules.AttacksPerSecond(u)
        };

        public float Get(AttributeStatKind kind)
        {
            switch (kind)
            {
                case AttributeStatKind.MaxHp: return MaxHp;
                case AttributeStatKind.MaxMp: return MaxMp;
                case AttributeStatKind.PhysDamage: return Atk;
                case AttributeStatKind.MagicDamage: return Mag;
                case AttributeStatKind.Defense: return Def;
                case AttributeStatKind.Speed: return Speed;
                case AttributeStatKind.CritChance: return CritPct;
                case AttributeStatKind.HitChance: return HitPct;
                case AttributeStatKind.DropBonus: return DropPct;
                case AttributeStatKind.ManaRegen: return ManaRegen;
                case AttributeStatKind.MaxWeight: return WeightBonus;
                case AttributeStatKind.AttackSpeed: return AttackSpeed;
                default: return 0f;
            }
        }
    }

    /// <summary>Uma linha do resumo: "Dano Mágico 40 → 42 (+2)".</summary>
    public sealed class AttributeEffectLine
    {
        public AttributeStatKind Kind;
        /// <summary>Só para <see cref="AttributeStatKind.Resistance"/>: o elemento da linha.</summary>
        public ElementalResistanceSlot Slot;
        /// <summary>Valor com o atributo no valor SALVO.</summary>
        public float Before;
        /// <summary>Valor com o atributo no valor ATUAL (salvo + rascunho).</summary>
        public float After;
        /// <summary>Bônus TOTAL que este atributo dá (valor atual − atributo no 10 base): fica visível mesmo depois de salvar.</summary>
        public float InvestedBonus;
        /// <summary>Ganho por ponto (para o texto "+2 por ponto").</summary>
        public float PerPoint;
        /// <summary>Efeito em degraus (ex.: Destreza: +1 Velocidade a cada 2 pontos).</summary>
        public int StepEvery = 1;

        public float Delta => After - Before;
        public bool Changed => Math.Abs(Delta) > 0.0001f;
    }

    /// <summary>
    /// Resumo COMPLETO da mudança de um atributo: todas as linhas de efeito (não só as que mudam),
    /// agregadas em todos os pontos de rascunho, mais o bônus total já investido (persistente após SALVAR).
    /// Os números vêm do próprio herói (valores temporários e restaurados), então respeitam multiplicadores de classe.
    /// </summary>
    public sealed class AttributeChangeSummary
    {
        public CoreAttributeType Attribute;
        public int BaselineValue;
        public int CommittedValue;
        public int CurrentValue;
        public readonly List<AttributeEffectLine> Lines = new List<AttributeEffectLine>();

        public int DraftPoints => Math.Max(0, CurrentValue - CommittedValue);
        public int InvestedPoints => Math.Max(0, CurrentValue - BaselineValue);
        public int SavedPoints => Math.Max(0, CommittedValue - BaselineValue);
        public bool HasDraft => DraftPoints > 0;

        private struct AttrValues
        {
            public int Str, Int, Dex, Sta, Dharma, Res, Wis;

            public static AttrValues Read(CombatUnitState u) => new AttrValues
            {
                Str = u.Strength, Int = u.Intelligence, Dex = u.Dexterity, Sta = u.Stamina,
                Dharma = u.Dharma, Res = u.Resistance, Wis = u.Wisdom
            };

            public void Write(CombatUnitState u)
            {
                u.Strength = Str; u.Intelligence = Int; u.Dexterity = Dex; u.Stamina = Sta;
                u.Dharma = Dharma; u.Resistance = Res; u.Wisdom = Wis;
            }

            public static AttrValues Baseline()
            {
                int b = CombatUnitState.BaseAttributeBaseline;
                return new AttrValues { Str = b, Int = b, Dex = b, Sta = b, Dharma = b, Res = b, Wis = b };
            }

            public AttrValues With(CoreAttributeType attr, int value)
            {
                var c = this;
                switch (attr)
                {
                    case CoreAttributeType.Strength: c.Str = value; break;
                    case CoreAttributeType.Intelligence: c.Int = value; break;
                    case CoreAttributeType.Dexterity: c.Dex = value; break;
                    case CoreAttributeType.Stamina: c.Sta = value; break;
                    case CoreAttributeType.Dharma: c.Dharma = value; break;
                    case CoreAttributeType.Resistance: c.Res = value; break;
                    case CoreAttributeType.Wisdom: c.Wis = value; break;
                }
                return c;
            }
        }

        private static AttributeStatSnapshot CaptureWith(CombatUnitState u, AttrValues vals)
        {
            var saved = AttrValues.Read(u);
            try
            {
                vals.Write(u);
                return AttributeStatSnapshot.Capture(u);
            }
            finally
            {
                saved.Write(u);
            }
        }

        /// <summary>Quais status o atributo mexe (e quanto por ponto).</summary>
        public static (AttributeStatKind kind, float perPoint, int stepEvery)[] EffectsOf(CoreAttributeType attr)
        {
            switch (attr)
            {
                case CoreAttributeType.Strength:
                    return new[] { (AttributeStatKind.PhysDamage, 2f, 1), (AttributeStatKind.MaxWeight, 2.5f, 1) };
                case CoreAttributeType.Intelligence:
                    return new[] { (AttributeStatKind.MagicDamage, 2f, 1), (AttributeStatKind.MaxMp, 4f, 1) };
                case CoreAttributeType.Dexterity:
                    return new[] { (AttributeStatKind.AttackSpeed, AttackSpeedRules.BaseAttacksPerSecond * AttackSpeedRules.DexBonusPerPoint, 1), (AttributeStatKind.CritChance, 1f, 2), (AttributeStatKind.HitChance, 1f, 2) };
                case CoreAttributeType.Stamina:
                    return new[] { (AttributeStatKind.MaxHp, 8f, 1), (AttributeStatKind.Defense, 1f, 1), (AttributeStatKind.MaxWeight, 1.5f, 1) };
                case CoreAttributeType.Dharma:
                    return new[] { (AttributeStatKind.DropBonus, 0.1f, 1), (AttributeStatKind.CritChance, 0.5f, 1) };
                case CoreAttributeType.Wisdom:
                    return new[] { (AttributeStatKind.ManaRegen, 0.2f, 1) };
                default:
                    return new (AttributeStatKind, float, int)[0];
            }
        }

        public static AttributeChangeSummary Build(CombatUnitState unit, CoreAttributeType attr)
        {
            var s = new AttributeChangeSummary { Attribute = attr };
            if (unit == null) return s;

            s.BaselineValue = CombatUnitState.BaseAttributeBaseline;
            s.CurrentValue = unit.GetAttribute(attr);
            s.CommittedValue = unit.GetCommittedAttribute(attr);

            if (attr == CoreAttributeType.Resistance)
            {
                foreach (ElementalResistanceSlot slot in Enum.GetValues(typeof(ElementalResistanceSlot)))
                {
                    int after = unit.GetResistanceHalfSteps(slot);
                    int before = CommittedHalfSteps(unit, slot);
                    if (after <= 0 && before <= 0) continue;
                    s.Lines.Add(new AttributeEffectLine
                    {
                        Kind = AttributeStatKind.Resistance,
                        Slot = slot,
                        Before = before * 0.5f,
                        After = after * 0.5f,
                        InvestedBonus = after * 0.5f,
                        PerPoint = 0.5f
                    });
                }
                return s;
            }

            var current = AttrValues.Read(unit);
            var snapNow = AttributeStatSnapshot.Capture(unit);
            var snapCommitted = CaptureWith(unit, current.With(attr, s.CommittedValue));
            var snapBaseline = CaptureWith(unit, current.With(attr, s.BaselineValue));

            foreach (var fx in EffectsOf(attr))
            {
                s.Lines.Add(new AttributeEffectLine
                {
                    Kind = fx.kind,
                    Before = snapCommitted.Get(fx.kind),
                    After = snapNow.Get(fx.kind),
                    InvestedBonus = snapNow.Get(fx.kind) - snapBaseline.Get(fx.kind),
                    PerPoint = fx.perPoint,
                    StepEvery = fx.stepEvery
                });
            }
            return s;
        }

        /// <summary>Todos os atributos com pontos em rascunho (ordem da ficha) → rodapé "Rascunho: INT +1 · DEX +2".</summary>
        public static List<KeyValuePair<CoreAttributeType, int>> DraftPointsByAttribute(CombatUnitState unit)
        {
            var list = new List<KeyValuePair<CoreAttributeType, int>>();
            if (unit == null) return list;
            foreach (CoreAttributeType a in Enum.GetValues(typeof(CoreAttributeType)))
            {
                int d = unit.GetPendingDraftPoints(a);
                if (d > 0) list.Add(new KeyValuePair<CoreAttributeType, int>(a, d));
            }
            return list;
        }

        /// <summary>Bônus PERMANENTE vindo de TODOS os atributos (valor atual − tudo no 10 base), por status — o "(+N)" ao lado de cada status.</summary>
        public static AttributeStatSnapshot AttributeBonusTotals(CombatUnitState unit)
        {
            if (unit == null) return default;
            var now = AttributeStatSnapshot.Capture(unit);
            var baseSnap = CaptureWith(unit, AttrValues.Baseline());
            return new AttributeStatSnapshot
            {
                MaxHp = now.MaxHp - baseSnap.MaxHp,
                MaxMp = now.MaxMp - baseSnap.MaxMp,
                Atk = now.Atk - baseSnap.Atk,
                Mag = now.Mag - baseSnap.Mag,
                Def = now.Def - baseSnap.Def,
                Speed = now.Speed - baseSnap.Speed,
                CritPct = now.CritPct - baseSnap.CritPct,
                HitPct = now.HitPct - baseSnap.HitPct,
                DropPct = now.DropPct - baseSnap.DropPct,
                ManaRegen = now.ManaRegen - baseSnap.ManaRegen,
                WeightBonus = now.WeightBonus - baseSnap.WeightBonus,
                AttackSpeed = now.AttackSpeed - baseSnap.AttackSpeed
            };
        }

        /// <summary>O que o PRÓXIMO ponto em <paramref name="attr"/> mudaria, por status (exato).</summary>
        public static AttributeStatSnapshot NextPointDelta(CombatUnitState unit, CoreAttributeType attr)
        {
            if (unit == null) return default;
            var now = AttributeStatSnapshot.Capture(unit);
            var cur = AttrValues.Read(unit);
            var next = CaptureWith(unit, cur.With(attr, unit.GetAttribute(attr) + 1));
            return new AttributeStatSnapshot
            {
                MaxHp = next.MaxHp - now.MaxHp,
                MaxMp = next.MaxMp - now.MaxMp,
                Atk = next.Atk - now.Atk,
                Mag = next.Mag - now.Mag,
                Def = next.Def - now.Def,
                Speed = next.Speed - now.Speed,
                CritPct = next.CritPct - now.CritPct,
                HitPct = next.HitPct - now.HitPct,
                DropPct = next.DropPct - now.DropPct,
                ManaRegen = next.ManaRegen - now.ManaRegen,
                WeightBonus = next.WeightBonus - now.WeightBonus,
                AttackSpeed = next.AttackSpeed - now.AttackSpeed
            };
        }

        private static int CommittedHalfSteps(CombatUnitState u, ElementalResistanceSlot slot)
        {
            switch (slot)
            {
                case ElementalResistanceSlot.Fire: return Math.Max(0, u.CommittedResistanceFireHalfSteps);
                case ElementalResistanceSlot.Ice: return Math.Max(0, u.CommittedResistanceIceHalfSteps);
                case ElementalResistanceSlot.Poison: return Math.Max(0, u.CommittedResistancePoisonHalfSteps);
                case ElementalResistanceSlot.Lightning: return Math.Max(0, u.CommittedResistanceLightningHalfSteps);
                case ElementalResistanceSlot.Cosmic: return Math.Max(0, u.CommittedResistanceCosmicHalfSteps);
                default: return 0;
            }
        }

        // ---------------------------------------------------------------- textos (PT/EN) ----------------

        private static CultureInfo Culture(GameLanguage lang) =>
            LocalizationCatalog.IsPortuguese(lang) ? new CultureInfo("pt-BR") : CultureInfo.InvariantCulture;

        public static string KindLabel(AttributeStatKind kind, GameLanguage lang)
        {
            switch (kind)
            {
                case AttributeStatKind.MaxHp: return LocalizationCatalog.T("HP Máximo", "Max HP", lang);
                case AttributeStatKind.MaxMp: return LocalizationCatalog.T("MP Máximo", "Max MP", lang);
                case AttributeStatKind.PhysDamage: return LocalizationCatalog.T("Dano Físico", "Physical Damage", lang);
                case AttributeStatKind.MagicDamage: return LocalizationCatalog.T("Dano Mágico", "Magic Damage", lang);
                case AttributeStatKind.Defense: return LocalizationCatalog.T("Defesa Física", "Physical Defense", lang);
                case AttributeStatKind.Speed: return LocalizationCatalog.T("Velocidade", "Speed", lang);
                case AttributeStatKind.CritChance: return LocalizationCatalog.T("Chance de Crítico", "Crit Chance", lang);
                case AttributeStatKind.HitChance: return LocalizationCatalog.T("Chance de Acerto", "Hit Chance", lang);
                case AttributeStatKind.DropBonus: return LocalizationCatalog.T("Bônus de Drop", "Drop Bonus", lang);
                case AttributeStatKind.ManaRegen: return LocalizationCatalog.T("Regen. de Mana", "Mana Regen", lang);
                case AttributeStatKind.MaxWeight: return LocalizationCatalog.T("Peso Máximo", "Max Weight", lang);
                case AttributeStatKind.AttackSpeed: return LocalizationCatalog.T(AttackSpeedRules.NamePt, AttackSpeedRules.NameEn, lang);
                default: return LocalizationCatalog.T("Resistência", "Resistance", lang);
            }
        }

        public static string SlotLabel(ElementalResistanceSlot slot, GameLanguage lang)
        {
            switch (slot)
            {
                case ElementalResistanceSlot.Fire: return LocalizationCatalog.T("Fogo", "Fire", lang);
                case ElementalResistanceSlot.Ice: return LocalizationCatalog.T("Gelo", "Ice", lang);
                case ElementalResistanceSlot.Poison: return LocalizationCatalog.T("Veneno", "Poison", lang);
                case ElementalResistanceSlot.Lightning: return LocalizationCatalog.T("Raio", "Lightning", lang);
                default: return LocalizationCatalog.T("Cósmico", "Cosmic", lang);
            }
        }

        /// <summary>Valor absoluto do status: "139", "7,5%", "+1,2/s", "182 kg".</summary>
        public static string FormatValue(AttributeStatKind kind, float v, GameLanguage lang)
        {
            var c = Culture(lang);
            switch (kind)
            {
                case AttributeStatKind.CritChance:
                case AttributeStatKind.HitChance:
                case AttributeStatKind.Resistance:
                    return v.ToString("0.0", c) + "%";
                case AttributeStatKind.DropBonus:
                    return "+" + v.ToString("0.0", c) + "%";
                case AttributeStatKind.ManaRegen:
                    return "+" + v.ToString("0.0", c) + "/s";
                case AttributeStatKind.AttackSpeed:
                    return v.ToString("0.00", c) + "/s";
                case AttributeStatKind.MaxWeight:
                    return "+" + v.ToString("0.#", c) + " kg";
                default:
                    return Math.Round(v).ToString("0", c);
            }
        }

        /// <summary>Delta com sinal: "+4", "+0,5%", "+0,2/s", "+2,5 kg".</summary>
        public static string FormatDelta(AttributeStatKind kind, float d, GameLanguage lang)
        {
            var c = Culture(lang);
            string sign = d < 0f ? "-" : "+";
            float a = Math.Abs(d);
            switch (kind)
            {
                case AttributeStatKind.CritChance:
                case AttributeStatKind.HitChance:
                case AttributeStatKind.DropBonus:
                case AttributeStatKind.Resistance:
                    return sign + a.ToString("0.0", c) + "%";
                case AttributeStatKind.ManaRegen:
                    return sign + a.ToString("0.0", c) + "/s";
                case AttributeStatKind.AttackSpeed:
                    return sign + a.ToString("0.00", c) + "/s";
                case AttributeStatKind.MaxWeight:
                    return sign + a.ToString("0.#", c) + " kg";
                default:
                    return sign + Math.Round(a).ToString("0", c);
            }
        }

        /// <summary>"+2 por ponto" / "+1 a cada 2 pontos".</summary>
        public static string FormatPerPoint(AttributeEffectLine line, GameLanguage lang)
        {
            string d = FormatDelta(line.Kind, line.PerPoint, lang);
            if (line.StepEvery <= 1)
                return LocalizationCatalog.T($"{d} por ponto", $"{d} per point", lang);
            return LocalizationCatalog.T($"{d} a cada {line.StepEvery} pontos", $"{d} every {line.StepEvery} points", lang);
        }

        public static string AttributeLabel(CoreAttributeType attr, GameLanguage lang)
        {
            switch (attr)
            {
                case CoreAttributeType.Strength: return LocalizationCatalog.T("Força", "Strength", lang);
                case CoreAttributeType.Intelligence: return LocalizationCatalog.T("Inteligência", "Intelligence", lang);
                case CoreAttributeType.Dexterity: return LocalizationCatalog.T("Destreza", "Dexterity", lang);
                case CoreAttributeType.Stamina: return LocalizationCatalog.T("Vitalidade", "Vitality", lang);
                case CoreAttributeType.Dharma: return LocalizationCatalog.T("Darma", "Dharma", lang);
                case CoreAttributeType.Resistance: return LocalizationCatalog.T("Resistência", "Resistance", lang);
                default: return LocalizationCatalog.T("Sabedoria", "Wisdom", lang);
            }
        }

        public static string AttributeShort(CoreAttributeType attr, GameLanguage lang)
        {
            switch (attr)
            {
                case CoreAttributeType.Strength: return LocalizationCatalog.T("FOR", "STR", lang);
                case CoreAttributeType.Intelligence: return LocalizationCatalog.T("INT", "INT", lang);
                case CoreAttributeType.Dexterity: return LocalizationCatalog.T("DES", "DEX", lang);
                case CoreAttributeType.Stamina: return LocalizationCatalog.T("VIT", "VIT", lang);
                case CoreAttributeType.Dharma: return LocalizationCatalog.T("DAR", "DHA", lang);
                case CoreAttributeType.Resistance: return LocalizationCatalog.T("RES", "RES", lang);
                default: return LocalizationCatalog.T("SAB", "WIS", lang);
            }
        }
    }
}
