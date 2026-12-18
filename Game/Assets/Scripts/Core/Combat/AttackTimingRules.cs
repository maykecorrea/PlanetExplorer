using System;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>Ritmo do golpe básico por família de arma (adagas rápidas, armas pesadas com mais antecipação).</summary>
    public enum AttackTempoClass { Light = 0, Standard = 1, Heavy = 2, Ranged = 3, Caster = 4 }

    /// <summary>Tempo resolvido de UM golpe básico: antecipação → impacto → recuperação, preenchendo o ciclo inteiro.</summary>
    public struct AttackSwingTiming
    {
        public bool Valid;
        /// <summary>Início a início entre dois golpes (= 1 / ataques por segundo). Não muda o DPS.</summary>
        public float CycleSeconds;
        /// <summary>Ataques/s ÷ base, limitado a [0,6 ; 2,2]: quanto a ANIMAÇÃO inteira acelera.</summary>
        public float SpeedFactor;
        /// <summary>Velocidade de reprodução do clip (impacto cai exatamente no quadro medido do clip).</summary>
        public float Playback;
        /// <summary>Do início do golpe até o impacto (o dano sai aqui).</summary>
        public float ImpactSeconds;
        /// <summary>A partir daqui andar/skill cancela a recuperação.</summary>
        public float CancelSeconds;
        /// <summary>Fim da ação = o ciclo inteiro: o golpe emenda no próximo (sem ficar parado entre golpes).</summary>
        public float DurationSeconds;
        /// <summary>Velocidade do clip DEPOIS do impacto: estica/encolhe a recuperação até o fim do ciclo (≥0,55x).</summary>
        public float PostImpactPlayback;
        /// <summary>Fim efetivo do movimento no clip (normalizado): corta caudas paradas de FBX longos.</summary>
        public float EffectiveEndNormalized;
        public float ImpactNormalized => CycleSeconds > 0.0001f ? ImpactSeconds / CycleSeconds : 0f;
    }

    /// <summary>
    /// Regras puras do tempo do ataque básico (herói, aliados e monstros usam as mesmas):
    /// 1) o ciclo é o intervalo da Velocidade de Ataque (AttackSpeedRules) — DPS e ficha de atributos inalterados;
    /// 2) a animação preenche o ciclo inteiro: antecipação legível, dano no quadro do impacto, recuperação que
    ///    desemboca no próximo golpe (antes: impacto em ~0,23 s e o herói parado ~0,8 s até o próximo);
    /// 3) a Velocidade de Ataque acelera a animação E o impacto juntos, limitado a 0,6x–2,2x (nunca "teleporta");
    /// 4) com Velocidade de Ataque alta (≥1,4x) o básico vira combo de 2 golpes, e ≥1,8x de 3 (corte, contra-corte,
    ///    estocada); abaixo disso é um golpe cheio repetido. O bônus médio do finalizador é preservado em todos os casos.
    /// </summary>
    public static class AttackTimingRules
    {
        public const float MinSpeedFactor = 0.6f;
        public const float MaxSpeedFactor = 2.2f;
        public const float TwoHitComboFactor = 1.4f;
        public const float ThreeHitComboFactor = 1.8f;
        /// <summary>Pausa (além do ciclo) que recomeça o combo no golpe 1.</summary>
        public const float ComboResetSeconds = 0.60f;
        public const float MinWindupSeconds = 0.14f;
        public const float MaxWindupSeconds = 0.62f;
        public const float MinClipPlayback = 0.7f;
        /// <summary>Teto real do PlaySpecificClip (2,5x): acima disso o impacto sairia fora do quadro.</summary>
        public const float MaxClipPlayback = 2.5f;
        public const float MinPostImpactPlayback = 0.55f;
        /// <summary>Movimento mínimo depois do início da recuperação antes de considerar a cauda "parada".</summary>
        public const float MinFollowThroughSeconds = 0.25f;
        /// <summary>Depois do impacto, este tempo de "seguir o golpe" e a recuperação já pode ser cancelada.</summary>
        public const float CancelAfterImpactSeconds = 0.08f;
        public const float FinisherDamageMultiplier = CombatFluidityRules.ComboFinisherDamageMultiplier; // 1,28
        public const float HeroHitStopSeconds = 0.045f, HeroFinisherHitStopSeconds = 0.055f, HeroCritHitStopSeconds = 0.060f;

        public static AttackTempoClass TempoFor(WeaponKind kind)
        {
            switch (kind)
            {
                case WeaponKind.HiddenBlade:
                case WeaponKind.Rapier:
                case WeaponKind.WarFans:
                case WeaponKind.Chakram:
                case WeaponKind.Whip:
                    return AttackTempoClass.Light;
                case WeaponKind.Axe:
                case WeaponKind.Scythe:
                case WeaponKind.AnchorBlade:
                case WeaponKind.Trident:
                    return AttackTempoClass.Heavy;
                case WeaponKind.Bow:
                case WeaponKind.Rifle:
                case WeaponKind.DualPistols:
                    return AttackTempoClass.Ranged;
                case WeaponKind.Staff:
                case WeaponKind.Spellbook:
                case WeaponKind.AntimatterOrb:
                    return AttackTempoClass.Caster;
                default:
                    return AttackTempoClass.Standard;
            }
        }

        /// <summary>Fração do ciclo-base em que o impacto acontece (pesadas carregam mais o golpe).</summary>
        public static float ImpactFraction(AttackTempoClass tempo, bool finisher)
        {
            float f;
            switch (tempo)
            {
                case AttackTempoClass.Light: f = 0.26f; break;
                case AttackTempoClass.Heavy: f = 0.38f; break;
                case AttackTempoClass.Ranged: f = 0.28f; break;
                case AttackTempoClass.Caster: f = 0.33f; break;
                default: f = 0.32f; break;
            }
            return finisher ? f + 0.04f : f;
        }

        public static float SpeedFactor(float attacksPerSecond, float baseAttacksPerSecond)
        {
            if (baseAttacksPerSecond <= 0.0001f || attacksPerSecond <= 0.0001f) return 1f;
            return Clamp(attacksPerSecond / baseAttacksPerSecond, MinSpeedFactor, MaxSpeedFactor);
        }

        /// <summary>Fator sem limite (para decidir o combo).</summary>
        public static float RawSpeedFactor(float cycleSeconds, float baseCycleSeconds)
        {
            if (cycleSeconds <= 0.0001f) return MaxSpeedFactor;
            return baseCycleSeconds / cycleSeconds;
        }

        public static int ComboLength(float rawSpeedFactor)
        {
            if (rawSpeedFactor >= ThreeHitComboFactor) return 3;
            if (rawSpeedFactor >= TwoHitComboFactor) return 2;
            return 1;
        }

        /// <summary>Próximo passo do combo (0..len-1). Pausa maior que ciclo + 0,6 s recomeça no golpe 1.</summary>
        public static int NextComboStep(int previousStep, float secondsSinceLastBasic, float cycleSeconds, int comboLength)
        {
            if (comboLength <= 1) return 0;
            if (previousStep < 0 || secondsSinceLastBasic > cycleSeconds + ComboResetSeconds) return 0;
            return (previousStep + 1) % comboLength;
        }

        public static bool IsFinisher(int step, int comboLength) => comboLength >= 2 && step == comboLength - 1;

        /// <summary>Quantidade mínima de animações distintas de golpe básico por tipo de arma.</summary>
        public const int MinVisualComboVariants = 3;

        /// <summary>
        /// Passo VISUAL do golpe básico (qual das ≥3 animações da arma tocar), desacoplado do combo de dano:
        /// mesmo com <see cref="ComboLength"/> = 1 (golpe cheio repetido) o herói alterna corte → contra-corte → estocada,
        /// sem alterar DPS nem o bônus do finalizador (<see cref="ComboPowerMultiplier"/> continua usando o passo de dano).
        /// Ciclo 0 → 1 → … → (variantes − 1) → 0. Entradas inválidas voltam ao golpe 1.
        /// </summary>
        public static int NextVisualComboStep(int currentStep, int visualVariantCount = MinVisualComboVariants)
        {
            int n = visualVariantCount < 1 ? 1 : visualVariantCount;
            if (n == 1 || currentStep < 0) return 0;
            return (currentStep + 1) % n;
        }

        /// <summary>Como <see cref="NextVisualComboStep(int,int)"/>, mas uma pausa maior que ciclo + 0,6 s recomeça no golpe 1.</summary>
        public static int NextVisualComboStep(int previousStep, float secondsSinceLastBasic, float cycleSeconds, int visualVariantCount = MinVisualComboVariants)
        {
            if (previousStep < 0 || secondsSinceLastBasic > cycleSeconds + ComboResetSeconds) return 0;
            return NextVisualComboStep(previousStep, visualVariantCount);
        }

        /// <summary>
        /// Multiplicador TOTAL de dano do passo, com a mesma média do combo antigo de 3 (1 + 1 + 1,28)/3 = 1,0933:
        /// combo de 3 → finalizador 1,28; combo de 2 → finalizador 1,1867; golpe único → 1,0933 em todo golpe.
        /// </summary>
        public static float ComboPowerMultiplier(int step, int comboLength)
        {
            float avg = (2f + FinisherDamageMultiplier) / 3f;
            if (comboLength >= 3) return step == comboLength - 1 ? FinisherDamageMultiplier : 1f;
            if (comboLength == 2) return step == 1 ? 2f * avg - 1f : 1f;
            return avg;
        }

        /// <summary>Tempo até o impacto: fração do ciclo-base acelerada pelo fator limitado (anima no máx. 2,2x / mín. 0,6x).</summary>
        public static float ImpactSecondsFor(float cycleSeconds, float baseCycleSeconds, AttackTempoClass tempo, bool finisher)
        {
            if (cycleSeconds <= 0.0001f) return MinWindupSeconds;
            float factor = Clamp(RawSpeedFactor(cycleSeconds, baseCycleSeconds), MinSpeedFactor, MaxSpeedFactor);
            float animCycle = baseCycleSeconds / factor;
            float impact = Clamp(ImpactFraction(tempo, finisher) * animCycle, MinWindupSeconds, MaxWindupSeconds);
            return Math.Max(0.05f, Math.Min(impact, cycleSeconds * 0.8f));
        }

        /// <summary>
        /// Encaixa um clip medido (início normalizado, quadro de impacto e de recuperação) no ciclo:
        /// o impacto cai exatamente no quadro do clip, a ação dura o ciclo inteiro (ou até o fim do clip)
        /// e a recuperação pode ser cancelada logo depois do impacto.
        /// </summary>
        public static AttackSwingTiming FitClip(float clipLengthSeconds, float startNormalized, float impactT, float recoveryT,
            float cycleSeconds, float desiredImpactSeconds, float speedFactor = 1f)
        {
            var t = new AttackSwingTiming { CycleSeconds = cycleSeconds, SpeedFactor = speedFactor };
            if (clipLengthSeconds <= 0.01f || cycleSeconds <= 0.01f) return t;
            if (impactT <= 0.01f) { impactT = 0.40f; recoveryT = 0.60f; }
            recoveryT = Math.Max(recoveryT, impactT);
            startNormalized = Clamp(startNormalized, 0f, Math.Max(0f, impactT - 0.02f));
            // Fase 1 (antecipação → impacto): velocidade que põe o impacto no quadro medido do clip.
            float toImpactClip = Math.Max(0.02f, (impactT - startNormalized) * clipLengthSeconds);
            float pb = Clamp(toImpactClip / Math.Max(0.05f, desiredImpactSeconds), MinClipPlayback, MaxClipPlayback);
            float impact = toImpactClip / pb;
            // Fase 2 (impacto → fim do ciclo): o resto do movimento útil do clip estica/encolhe até o próximo golpe.
            float effEnd = EffectiveEndNormalized(clipLengthSeconds, impactT, recoveryT);
            float remainingClip = Math.Max(0.02f, (effEnd - impactT) * clipLengthSeconds);
            float remainingCycle = Math.Max(0.05f, cycleSeconds - impact);
            float post = Clamp(remainingClip / remainingCycle, MinPostImpactPlayback, MaxClipPlayback);
            float duration = Math.Max(impact + 0.05f, cycleSeconds);
            float recSec = impact + (recoveryT - impactT) * clipLengthSeconds / post;
            float cancel = Math.Min(Math.Min(recSec, impact + CancelAfterImpactSeconds), duration);
            t.Playback = pb;
            t.PostImpactPlayback = post;
            t.EffectiveEndNormalized = effEnd;
            t.ImpactSeconds = impact;
            t.CancelSeconds = Math.Max(impact, cancel);
            t.DurationSeconds = duration;
            t.Valid = true;
            return t;
        }

        /// <summary>
        /// Fim útil do movimento: início da recuperação + o maior entre 0,25 s e (recuperação − impacto) de clip.
        /// Clips longos com cauda parada (ex. 8,3 s) terminam bem antes do fim do arquivo.
        /// </summary>
        public static float EffectiveEndNormalized(float clipLengthSeconds, float impactT, float recoveryT)
        {
            if (clipLengthSeconds <= 0.01f) return 1f;
            recoveryT = Math.Max(recoveryT, impactT);
            float followSec = Math.Max(MinFollowThroughSeconds, (recoveryT - impactT) * clipLengthSeconds);
            float end = recoveryT + followSec / clipLengthSeconds;
            return Clamp(end, Math.Min(1f, impactT + 0.02f), 1f);
        }

        public static float HeroHitStopFor(bool crit, bool finisherOrSkill) =>
            crit ? HeroCritHitStopSeconds : (finisherOrSkill ? HeroFinisherHitStopSeconds : HeroHitStopSeconds);

        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
    }
}
