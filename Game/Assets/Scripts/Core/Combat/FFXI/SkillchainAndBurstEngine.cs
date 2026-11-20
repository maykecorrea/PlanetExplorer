using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat.FFXI
{
    public sealed class ActiveSkillchainState
    {
        public SkillchainProperty OpenProperty = SkillchainProperty.None;
        public SkillchainProperty LastFormedSkillchain = SkillchainProperty.None;
        public int StepCount; // 1 = aberto, 2+ = Skillchain fechada
        public float SkillchainWindowRemaining; // 3s..10s
        public float MagicBurstWindowRemaining; // 10s após fechar SC
        public bool IsMagicBurstOpen => LastFormedSkillchain != SkillchainProperty.None && MagicBurstWindowRemaining > 0f;

        public void Tick(float dt)
        {
            if (SkillchainWindowRemaining > 0f)
            {
                SkillchainWindowRemaining = Math.Max(0f, SkillchainWindowRemaining - dt);
                if (SkillchainWindowRemaining <= 0f)
                {
                    OpenProperty = SkillchainProperty.None;
                    StepCount = 0;
                }
            }
            if (MagicBurstWindowRemaining > 0f)
            {
                MagicBurstWindowRemaining = Math.Max(0f, MagicBurstWindowRemaining - dt);
                if (MagicBurstWindowRemaining <= 0f)
                {
                    LastFormedSkillchain = SkillchainProperty.None;
                }
            }
        }
    }

    public struct SkillchainResolution
    {
        public bool Formed;
        public SkillchainProperty ResultingSkillchain;
        public int Level; // 1..4
        public int StepCount;
        public ElementType ChosenElement;
        public int BonusDamage; // Negativo se absorvido pelo alvo!
    }

    /// <summary>
    /// Motor completo de Skillchains (Lv. 1, 2, 3 Light/Darkness, Lv. 4 Radiance/Umbra)
    /// e janela de Magic Burst (10s) fiel ao FFXI.
    /// </summary>
    public static class SkillchainAndBurstEngine
    {
        public const float DefaultSkillchainWindowSeconds = 8.0f;
        public const float MagicBurstWindowSeconds = 10.0f;

        private static readonly Dictionary<(SkillchainProperty, SkillchainProperty), SkillchainProperty> _transitions =
            new Dictionary<(SkillchainProperty, SkillchainProperty), SkillchainProperty>
            {
                // Nível 1 -> Nível 1 & Nível 2
                { (SkillchainProperty.Liquefaction, SkillchainProperty.Scission), SkillchainProperty.Scission },
                { (SkillchainProperty.Liquefaction, SkillchainProperty.Impaction), SkillchainProperty.Fusion },
                { (SkillchainProperty.Induration, SkillchainProperty.Reverberation), SkillchainProperty.Fragmentation },
                { (SkillchainProperty.Induration, SkillchainProperty.Compression), SkillchainProperty.Compression },
                { (SkillchainProperty.Induration, SkillchainProperty.Impaction), SkillchainProperty.Impaction },
                { (SkillchainProperty.Detonation, SkillchainProperty.Compression), SkillchainProperty.Gravitation },
                { (SkillchainProperty.Detonation, SkillchainProperty.Scission), SkillchainProperty.Scission },
                { (SkillchainProperty.Scission, SkillchainProperty.Liquefaction), SkillchainProperty.Liquefaction },
                { (SkillchainProperty.Scission, SkillchainProperty.Detonation), SkillchainProperty.Detonation },
                { (SkillchainProperty.Scission, SkillchainProperty.Reverberation), SkillchainProperty.Reverberation },
                { (SkillchainProperty.Impaction, SkillchainProperty.Liquefaction), SkillchainProperty.Liquefaction },
                { (SkillchainProperty.Impaction, SkillchainProperty.Detonation), SkillchainProperty.Detonation },
                { (SkillchainProperty.Reverberation, SkillchainProperty.Induration), SkillchainProperty.Induration },
                { (SkillchainProperty.Reverberation, SkillchainProperty.Impaction), SkillchainProperty.Impaction },
                { (SkillchainProperty.Transfixion, SkillchainProperty.Compression), SkillchainProperty.Compression },
                { (SkillchainProperty.Transfixion, SkillchainProperty.Scission), SkillchainProperty.Distortion },
                { (SkillchainProperty.Transfixion, SkillchainProperty.Reverberation), SkillchainProperty.Reverberation },
                { (SkillchainProperty.Compression, SkillchainProperty.Transfixion), SkillchainProperty.Transfixion },
                { (SkillchainProperty.Compression, SkillchainProperty.Detonation), SkillchainProperty.Detonation },

                // Nível 2 -> Nível 2 & Nível 3 (Light / Darkness)
                { (SkillchainProperty.Fusion, SkillchainProperty.Fragmentation), SkillchainProperty.Light },
                { (SkillchainProperty.Fragmentation, SkillchainProperty.Fusion), SkillchainProperty.Light },
                { (SkillchainProperty.Fusion, SkillchainProperty.Gravitation), SkillchainProperty.Gravitation },
                { (SkillchainProperty.Fragmentation, SkillchainProperty.Distortion), SkillchainProperty.Distortion },
                { (SkillchainProperty.Distortion, SkillchainProperty.Gravitation), SkillchainProperty.Darkness },
                { (SkillchainProperty.Gravitation, SkillchainProperty.Distortion), SkillchainProperty.Darkness },
                { (SkillchainProperty.Distortion, SkillchainProperty.Fusion), SkillchainProperty.Fusion },
                { (SkillchainProperty.Gravitation, SkillchainProperty.Fragmentation), SkillchainProperty.Fragmentation },

                // Nível 3 -> Nível 3 (double Light/Darkness)
                { (SkillchainProperty.Light, SkillchainProperty.Light), SkillchainProperty.Light },
                { (SkillchainProperty.Darkness, SkillchainProperty.Darkness), SkillchainProperty.Darkness }
            };

        public static int GetSkillchainLevel(SkillchainProperty prop)
        {
            if (prop == SkillchainProperty.Radiance || prop == SkillchainProperty.Umbra) return 4;
            if (prop == SkillchainProperty.Light || prop == SkillchainProperty.Darkness) return 3;
            if (prop >= SkillchainProperty.Fusion && prop <= SkillchainProperty.Gravitation) return 2;
            if (prop >= SkillchainProperty.Liquefaction && prop <= SkillchainProperty.Compression) return 1;
            return 0;
        }

        public static ElementType[] GetElementsForSkillchain(SkillchainProperty prop)
        {
            switch (prop)
            {
                case SkillchainProperty.Liquefaction: return new[] { ElementType.Fire };
                case SkillchainProperty.Induration: return new[] { ElementType.Ice };
                case SkillchainProperty.Detonation: return new[] { ElementType.Wind };
                case SkillchainProperty.Scission: return new[] { ElementType.Earth };
                case SkillchainProperty.Impaction: return new[] { ElementType.Lightning };
                case SkillchainProperty.Reverberation: return new[] { ElementType.Water };
                case SkillchainProperty.Transfixion: return new[] { ElementType.Light };
                case SkillchainProperty.Compression: return new[] { ElementType.Dark };
                case SkillchainProperty.Fusion: return new[] { ElementType.Fire, ElementType.Light };
                case SkillchainProperty.Distortion: return new[] { ElementType.Ice, ElementType.Water };
                case SkillchainProperty.Fragmentation: return new[] { ElementType.Wind, ElementType.Lightning };
                case SkillchainProperty.Gravitation: return new[] { ElementType.Earth, ElementType.Dark };
                case SkillchainProperty.Light:
                case SkillchainProperty.Radiance:
                    return new[] { ElementType.Fire, ElementType.Wind, ElementType.Lightning, ElementType.Light };
                case SkillchainProperty.Darkness:
                case SkillchainProperty.Umbra:
                    return new[] { ElementType.Ice, ElementType.Water, ElementType.Earth, ElementType.Dark };
                default:
                    return Array.Empty<ElementType>();
            }
        }

        public static bool CanMagicBurstWithElement(ActiveSkillchainState state, ElementType element)
        {
            if (state == null || !state.IsMagicBurstOpen) return false;
            var elems = GetElementsForSkillchain(state.LastFormedSkillchain);
            for (int i = 0; i < elems.Length; i++)
                if (elems[i] == element) return true;
            return false;
        }

        /// <summary>
        /// Processa uma Weapon Skill atingindo um alvo: abre ou fecha uma Skillchain e atualiza a janela de Magic Burst.
        /// </summary>
        public static SkillchainResolution ApplyWeaponSkillHit(
            ActiveSkillchainState state,
            WeaponSkillDefinition ws,
            int closingWsDamage,
            bool hasAeonicAftermath,
            Func<ElementType, float> getTargetElementalAffinity = null)
        {
            if (state == null || ws == null || ws.PrimaryProperty == SkillchainProperty.None)
                return default;

            // Nova WS encerra prematuramente janela de Magic Burst anterior
            state.MagicBurstWindowRemaining = 0f;
            state.LastFormedSkillchain = SkillchainProperty.None;

            if (state.OpenProperty != SkillchainProperty.None && state.SkillchainWindowRemaining > 0f)
            {
                foreach (var closerProp in ws.EnumerateProperties())
                {
                    if (_transitions.TryGetValue((state.OpenProperty, closerProp), out var formed))
                    {
                        // Nível 4 (Radiance / Umbra) se Aeonic Aftermath estiver ativo combinando Nível 3
                        if (hasAeonicAftermath && state.OpenProperty == SkillchainProperty.Light && closerProp == SkillchainProperty.Light)
                            formed = SkillchainProperty.Radiance;
                        else if (hasAeonicAftermath && state.OpenProperty == SkillchainProperty.Darkness && closerProp == SkillchainProperty.Darkness)
                            formed = SkillchainProperty.Umbra;

                        state.StepCount = Math.Max(2, state.StepCount + 1);
                        state.OpenProperty = formed;
                        state.LastFormedSkillchain = formed;
                        state.SkillchainWindowRemaining = DefaultSkillchainWindowSeconds;
                        state.MagicBurstWindowRemaining = MagicBurstWindowSeconds;

                        int lv = GetSkillchainLevel(formed);
                        var chosenElem = ChooseBestElement(formed, getTargetElementalAffinity, out float affinity);
                        float scMult = ComputeSkillchainMultiplier(lv, state.StepCount);
                        int bonusDmg = (int)Math.Floor(closingWsDamage * scMult * affinity);

                        return new SkillchainResolution
                        {
                            Formed = true,
                            ResultingSkillchain = formed,
                            Level = lv,
                            StepCount = state.StepCount,
                            ChosenElement = chosenElem,
                            BonusDamage = bonusDmg
                        };
                    }
                }
            }

            // Nenhuma combinação fechada -> abre nova janela com a propriedade primária da WS
            state.OpenProperty = ws.PrimaryProperty;
            state.StepCount = 1;
            state.SkillchainWindowRemaining = DefaultSkillchainWindowSeconds;
            return default;
        }

        private static ElementType ChooseBestElement(SkillchainProperty prop, Func<ElementType, float> affinityFn, out float bestAffinity)
        {
            var elems = GetElementsForSkillchain(prop);
            if (elems.Length == 0)
            {
                bestAffinity = 1f;
                return ElementType.Physical;
            }
            ElementType best = elems[0];
            bestAffinity = affinityFn != null ? affinityFn(best) : 1f;
            for (int i = 1; i < elems.Length; i++)
            {
                float a = affinityFn != null ? affinityFn(elems[i]) : 1f;
                if (a > bestAffinity)
                {
                    bestAffinity = a;
                    best = elems[i];
                }
            }
            return best;
        }

        private static float ComputeSkillchainMultiplier(int level, int stepCount)
        {
            float baseMult = level == 4 ? 1.50f : (level == 3 ? 1.00f : (level == 2 ? 0.60f : 0.50f));
            int extraSteps = Math.Max(0, stepCount - 2);
            return baseMult + extraSteps * 0.15f;
        }
    }
}
