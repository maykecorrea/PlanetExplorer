using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat.FFXI
{
    /// <summary>
    /// Skillchain no combate em tempo real do mapa (DS-15 E). Cada skill de classe ganha propriedades pelo ELEMENTO dela
    /// (tabela fixa, vale para todas as classes e para skills futuras sem tabela por skill): Fogo→Liquefaction,
    /// Gelo→Induration, Vento→Detonation, Terra→Scission, Raio→Impaction, Água→Reverberation, Luz→Transfixion,
    /// Trevas→Compression, Físico→Scission+Detonation, Cósmico→Gravitation+Fragmentation (nível 2: fecha Light/Darkness).
    /// O golpe básico só abre (propriedade primária). Janela de ação curta e fechamento imediato (sem o atraso de 3 s do
    /// FFXI): 4 s para fechar e 5 s de Magic Burst (+30% no elemento da cadeia).
    /// </summary>
    public static class ClassSkillChainRules
    {
        public const float ActionChainWindowSeconds = 4.0f;
        public const float ActionBurstWindowSeconds = 5.0f;
        public const float MagicBurstMultiplier = 1.30f;

        private static readonly Dictionary<(ElementType, bool), WeaponSkillDefinition> Cache = new Dictionary<(ElementType, bool), WeaponSkillDefinition>();

        public static void PropertiesFor(ElementType element, out SkillchainProperty primary, out SkillchainProperty secondary)
        {
            secondary = SkillchainProperty.None;
            switch (element)
            {
                case ElementType.Fire: primary = SkillchainProperty.Liquefaction; break;
                case ElementType.Ice: primary = SkillchainProperty.Induration; break;
                case ElementType.Wind: primary = SkillchainProperty.Detonation; break;
                case ElementType.Earth: primary = SkillchainProperty.Scission; break;
                case ElementType.Lightning: primary = SkillchainProperty.Impaction; break;
                case ElementType.Water: primary = SkillchainProperty.Reverberation; break;
                case ElementType.Light: primary = SkillchainProperty.Transfixion; break;
                case ElementType.Dark: primary = SkillchainProperty.Compression; break;
                case ElementType.Cosmic: primary = SkillchainProperty.Gravitation; secondary = SkillchainProperty.Fragmentation; break;
                default: primary = SkillchainProperty.Scission; secondary = SkillchainProperty.Detonation; break; // físico
            }
        }

        /// <summary>Definição de WS equivalente à skill (cacheada por elemento e por "básica").</summary>
        public static WeaponSkillDefinition ForSkill(ElementType element, bool isBasic)
        {
            if (Cache.TryGetValue((element, isBasic), out var ws)) return ws;
            PropertiesFor(element, out var p, out var s);
            ws = new WeaponSkillDefinition
            {
                Id = "class_skill_" + element + (isBasic ? "_basic" : ""),
                Name = element.ToString(),
                ElementalTag = element,
                DamageType = element == ElementType.Physical ? WeaponSkillDamageType.Physical : WeaponSkillDamageType.Magical,
                PrimaryProperty = p,
                SecondaryProperty = isBasic ? SkillchainProperty.None : s,
            };
            Cache[(element, isBasic)] = ws;
            return ws;
        }

        public struct HitResult
        {
            public bool MagicBurst;
            public SkillchainResolution Chain;
            /// <summary>Dano total do golpe já com Magic Burst + bônus da cadeia.</summary>
            public int TotalDamage;
        }

        /// <summary>
        /// Um cast atingindo um alvo: Magic Burst (se a janela da cadeia anterior aceita o elemento), depois abre/fecha a cadeia
        /// com as janelas de ação. Heals/buffs não chamam isto.
        /// </summary>
        public static HitResult ApplyHit(ActiveSkillchainState state, ElementType element, bool isBasic, int damage)
        {
            var r = new HitResult { TotalDamage = Math.Max(0, damage) };
            if (state == null) return r;
            if (!isBasic && SkillchainAndBurstEngine.CanMagicBurstWithElement(state, element))
            {
                r.MagicBurst = true;
                r.TotalDamage = (int)Math.Round(r.TotalDamage * MagicBurstMultiplier);
            }
            r.Chain = SkillchainAndBurstEngine.ApplyWeaponSkillHit(state, ForSkill(element, isBasic), r.TotalDamage, false);
            if (state.SkillchainWindowRemaining > ActionChainWindowSeconds) state.SkillchainWindowRemaining = ActionChainWindowSeconds;
            if (state.MagicBurstWindowRemaining > ActionBurstWindowSeconds) state.MagicBurstWindowRemaining = ActionBurstWindowSeconds;
            if (r.Chain.Formed) r.TotalDamage += Math.Max(0, r.Chain.BonusDamage);
            return r;
        }

        public static string PropertyNamePt(SkillchainProperty p)
        {
            switch (p)
            {
                case SkillchainProperty.Liquefaction: return "Liquefação";
                case SkillchainProperty.Induration: return "Induração";
                case SkillchainProperty.Detonation: return "Detonação";
                case SkillchainProperty.Scission: return "Cisão";
                case SkillchainProperty.Impaction: return "Impacto";
                case SkillchainProperty.Reverberation: return "Reverberação";
                case SkillchainProperty.Transfixion: return "Transfixão";
                case SkillchainProperty.Compression: return "Compressão";
                case SkillchainProperty.Fusion: return "Fusão";
                case SkillchainProperty.Distortion: return "Distorção";
                case SkillchainProperty.Fragmentation: return "Fragmentação";
                case SkillchainProperty.Gravitation: return "Gravitação";
                case SkillchainProperty.Light: return "Luz";
                case SkillchainProperty.Darkness: return "Trevas";
                case SkillchainProperty.Radiance: return "Radiância";
                case SkillchainProperty.Umbra: return "Umbra";
                default: return p.ToString();
            }
        }
    }
}
