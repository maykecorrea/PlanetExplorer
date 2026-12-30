using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.VaelMora
{
    public enum CrystalGuardianAttack { ChuvaDeCristais = 0, FeixePrismatico = 1, OndaDeChoque = 2 }
    public enum CrystalGuardianEventKind { Telegraph = 0, AttackLands = 1, ShieldBroken = 2, ShieldReformed = 3, AcidWaveDissolvesShield = 4, RootHealPulse = 5, StageTwo = 6, Defeated = 7 }

    public struct CrystalGuardianEvent
    {
        public CrystalGuardianEventKind Kind;
        public CrystalGuardianAttack Attack;
        public float Value; // cura (fração do HP máx.) ou dano "por mil" do ataque
    }

    /// <summary>
    /// Luta do Guardião do Cristal (greybox jogável) — escudo + vida, três ataques telegrafados que giram em ordem fixa,
    /// fase 2 a 50% (cadência maior). Consequências do §5 entram por <see cref="CrystalGuardianFightModifiers"/>:
    ///  • Gigante em paz → raízes vivas (cobertura, posta pela apresentação) + pulso de cura periódico;
    ///  • Serpente em paz → recarga do Anel (Desacelerar o Guardião) × RingTemporalCooldownMultiplier;
    ///  • Slime em paz → onda ácida periódica dissolve o escudo.
    /// Sem paz com o Slime, o escudo cai com golpes pesados (postura) ou dano acumulado.
    /// </summary>
    public sealed class CrystalGuardianFight
    {
        // +200% (3x) base HP aligned with ProgressionBalanceCurve.MonsterHpScaleMultiplier (was 13000; shield unchanged).
        public const int BaseMaxHp = 39000, ShieldMaxValue = 900, HeavyHitsToBreakShield = 3;
        public const float VulnerableSeconds = 8f, LightShieldFactor = 0.25f, HeavyShieldFactor = 0.7f;
        public const float AttackIntervalStage1 = 4.6f, AttackIntervalStage2 = 3.2f, TelegraphSeconds = 1.3f;
        public const float HealPulseInterval = 10f, HealPulseFraction = 0.06f;
        public const float RingSlowBaseCooldown = 12f, RingSlowSeconds = 3.5f, RingSlowTimeFactor = 0.4f;
        public static readonly float[] AttackPerThousand = { 300f, 380f, 260f }; // por mil do HP máx. do herói

        public readonly CrystalGuardianFightModifiers Mods;
        public int MaxHp { get; private set; }
        public int Hp { get; private set; }
        public float Shield { get; private set; }
        public int HeavyHits { get; private set; }
        public bool Started { get; private set; }
        public bool Defeated => Hp <= 0;
        public bool ShieldUp => Shield > 0f;
        public int Stage => Hp <= MaxHp / 2 ? 2 : 1;
        public float VulnerableRemaining { get; private set; }
        public bool AmuletEquipped;
        public CrystalGuardianAttack? Pending { get; private set; }
        public float TelegraphRemaining { get; private set; }
        public float RingCooldownRemaining { get; private set; }
        public float SlowRemaining { get; private set; }
        private float _attackT, _healT, _acidT;
        private int _nextAttack;
        private bool _stage2Announced;

        public CrystalGuardianFight(CrystalGuardianFightModifiers mods, int maxHp = BaseMaxHp)
        {
            Mods = mods ?? new CrystalGuardianFightModifiers();
            MaxHp = Math.Max(1, maxHp); Hp = MaxHp; Shield = ShieldMaxValue;
        }

        public float RingCooldownSeconds => AbyssAmuletRules.RingCooldownSeconds(RingSlowBaseCooldown, AmuletEquipped, Mods.RingTemporalCooldownMultiplier);

        public void Begin()
        {
            if (Started) return;
            Started = true; _attackT = 2.5f; _healT = HealPulseInterval; _acidT = Mods.AcidWaveIntervalSeconds > 0f ? Mods.AcidWaveIntervalSeconds : 0f;
        }

        /// <summary>Golpe do herói (dano já calculado pela fórmula real). Retorna o dano que entrou na VIDA.</summary>
        public int ApplyHit(int damage, bool heavy)
        {
            if (!Started) Begin();
            if (Defeated || damage <= 0) return 0;
            if (ShieldUp)
            {
                if (heavy) HeavyHits++;
                Shield -= damage * (heavy ? HeavyShieldFactor : LightShieldFactor);
                if (Shield <= 0f || HeavyHits >= HeavyHitsToBreakShield) BreakShield();
                return 0;
            }
            int dealt = Math.Min(Hp, damage);
            Hp -= dealt;
            return dealt;
        }

        private void BreakShield() { Shield = 0f; HeavyHits = 0; VulnerableRemaining = VulnerableSeconds; }

        /// <summary>Anel Dimensional na arena: desacelera o Guardião (telegrafias e cadência a 40%).</summary>
        public bool TryRingSlow()
        {
            if (!Started || Defeated || RingCooldownRemaining > 0f) return false;
            SlowRemaining = RingSlowSeconds; RingCooldownRemaining = RingCooldownSeconds;
            return true;
        }

        public void Tick(float dt, List<CrystalGuardianEvent> outEvents)
        {
            outEvents.Clear();
            if (!Started || Defeated || dt <= 0f) return;
            RingCooldownRemaining = Math.Max(0f, RingCooldownRemaining - dt);
            float gdt = SlowRemaining > 0f ? dt * RingSlowTimeFactor : dt; // tempo do Guardião
            SlowRemaining = Math.Max(0f, SlowRemaining - dt);

            if (Stage == 2 && !_stage2Announced) { _stage2Announced = true; outEvents.Add(new CrystalGuardianEvent { Kind = CrystalGuardianEventKind.StageTwo }); }

            if (!ShieldUp)
            {
                VulnerableRemaining -= gdt;
                if (VulnerableRemaining <= 0f) { Shield = ShieldMaxValue; HeavyHits = 0; outEvents.Add(new CrystalGuardianEvent { Kind = CrystalGuardianEventKind.ShieldReformed }); }
            }
            if (Mods.PeriodicAcidWaveDissolvesShield && Mods.AcidWaveIntervalSeconds > 0f)
            {
                _acidT -= dt;
                if (_acidT <= 0f)
                {
                    _acidT = Mods.AcidWaveIntervalSeconds;
                    if (ShieldUp) BreakShield();
                    outEvents.Add(new CrystalGuardianEvent { Kind = CrystalGuardianEventKind.AcidWaveDissolvesShield });
                }
            }
            if (Mods.LivingRootCoverAndHealPulses)
            {
                _healT -= dt;
                if (_healT <= 0f) { _healT = HealPulseInterval; outEvents.Add(new CrystalGuardianEvent { Kind = CrystalGuardianEventKind.RootHealPulse, Value = HealPulseFraction }); }
            }
            if (Pending.HasValue)
            {
                TelegraphRemaining -= gdt;
                if (TelegraphRemaining <= 0f)
                {
                    var a = Pending.Value; Pending = null;
                    outEvents.Add(new CrystalGuardianEvent { Kind = CrystalGuardianEventKind.AttackLands, Attack = a, Value = AttackPerThousand[(int)a] });
                }
                return;
            }
            _attackT -= gdt;
            if (_attackT <= 0f)
            {
                _attackT = Stage == 2 ? AttackIntervalStage2 : AttackIntervalStage1;
                var a = (CrystalGuardianAttack)(_nextAttack % 3); _nextAttack++;
                Pending = a; TelegraphRemaining = TelegraphSeconds * (Stage == 2 ? 0.85f : 1f);
                outEvents.Add(new CrystalGuardianEvent { Kind = CrystalGuardianEventKind.Telegraph, Attack = a, Value = AttackPerThousand[(int)a] });
            }
        }

        public void ForceDefeatedEvent(List<CrystalGuardianEvent> outEvents) => outEvents.Add(new CrystalGuardianEvent { Kind = CrystalGuardianEventKind.Defeated });
    }
}
