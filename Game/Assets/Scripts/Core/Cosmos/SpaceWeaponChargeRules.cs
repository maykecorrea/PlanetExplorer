using System;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Estado em tempo real (0%..100%) de uma arma ofensiva da Nave-Mãe ([1] Laser, [2] Mísseis, [7] Mina Cósmica).
    /// - Parar de atirar antes de 0% recarrega em velocidade normal (% / s) sem penalidade.
    /// - Forçar até 0% aciona SOBRECARGA: alerta visual/textual + trava térmica + recarga mais lenta até estabilizar em 100%.
    /// </summary>
    public sealed class SpaceWeaponChargeChannel
    {
        public readonly MothershipSkillId SkillId;
        public readonly float CostPerShotPercent;
        public readonly float BaseContinuousDrainPerSec;
        public readonly float NormalRechargePerSec;
        public readonly float OverloadRechargePerSec;
        public readonly float FireCadenceSeconds;
        public readonly float PostFireRechargeDelaySeconds;
        public readonly int MaxConsecutiveShots;
        public readonly bool IsContinuousStream;

        public float ChargePercent = 100f;
        public bool IsOverloaded;
        public float FireCadenceRemaining;
        public float RechargeDelayRemaining;
        public bool IsActivelyFiring;

        public float Charge01 => Math.Max(0f, Math.Min(1f, ChargePercent / 100f));

        public int ReadyShots
        {
            get
            {
                if (IsOverloaded) return 0;
                if (IsContinuousStream) return ChargePercent > 0.15f ? 1 : 0;
                if (CostPerShotPercent <= 0.001f) return 0;
                return Math.Max(0, Math.Min(MaxConsecutiveShots, (int)Math.Floor((ChargePercent + 0.08f) / CostPerShotPercent)));
            }
        }

        public SpaceWeaponChargeChannel(
            MothershipSkillId skillId,
            float costPerShotPercent,
            float baseContinuousDrainPerSec,
            float normalRechargePerSec,
            float overloadRechargePerSec,
            float fireCadenceSeconds,
            float postFireRechargeDelaySeconds,
            int maxConsecutiveShots,
            bool isContinuousStream)
        {
            SkillId = skillId;
            CostPerShotPercent = costPerShotPercent;
            BaseContinuousDrainPerSec = baseContinuousDrainPerSec;
            NormalRechargePerSec = normalRechargePerSec;
            OverloadRechargePerSec = overloadRechargePerSec;
            FireCadenceSeconds = fireCadenceSeconds;
            PostFireRechargeDelaySeconds = postFireRechargeDelaySeconds;
            MaxConsecutiveShots = maxConsecutiveShots;
            IsContinuousStream = isContinuousStream;
        }

        public void RefillFull()
        {
            ChargePercent = 100f;
            IsOverloaded = false;
            FireCadenceRemaining = 0f;
            RechargeDelayRemaining = 0f;
            IsActivelyFiring = false;
        }
    }

    /// <summary>
    /// Banco de carga percentual (0% → 100%) e Sobrecarga Térmica das 3 armas ofensivas da Nave-Mãe:
    /// - [1] LASER: disparo direto contínuo — 100% = 10,0 s sem parar (sem itens), recarga normal 12,5%/s, Sobrecarga em 0% = 5,5%/s.
    /// - [2] MÍSSEIS: 5 mísseis seguidos (20% cada), recarga normal 10,0%/s, Sobrecarga em 0% = 5,0%/s.
    /// - [7] MINA CÓSMICA: 7 minas seguidas (~14,29% cada), recarga normal 8,0%/s, Sobrecarga em 0% = 4,0%/s.
    /// </summary>
    public sealed class SpaceWeaponChargeBank
    {
        public const float LaserBaseDurationSeconds = 10.0f;
        public const float LaserBaseDrainPerSec = 100f / LaserBaseDurationSeconds; // 10.0%/s exact
        public const float LaserTapBurstCostPercent = 3.5f;
        public const float LaserNormalRechargePerSec = 12.5f;
        public const float LaserOverloadRechargePerSec = 5.5f;

        public const int MissileMaxConsecutiveShots = 5;
        public const float MissileCostPerShotPercent = 100f / MissileMaxConsecutiveShots; // 20.0% exact
        public const float MissileNormalRechargePerSec = 10.0f; // 10%/s exact
        public const float MissileOverloadRechargePerSec = 5.0f;
        public const float MissileFireCadenceSeconds = 0.22f;

        public const int MineMaxConsecutiveShots = 7;
        public const float MineCostPerShotPercent = 100f / MineMaxConsecutiveShots; // 14.2857% exact
        public const float MineNormalRechargePerSec = 8.0f;
        public const float MineOverloadRechargePerSec = 4.0f;
        public const float MineFireCadenceSeconds = 0.26f;

        public const float OverloadZeroEpsilon = 0.15f;
        public const float OverloadAlertDurationSeconds = 4.2f;
        public const float RegenAiRechargeMultiplier = 1.65f;

        public readonly SpaceWeaponChargeChannel Laser = new SpaceWeaponChargeChannel(
            MothershipSkillId.LaserTwin,
            costPerShotPercent: LaserTapBurstCostPercent,
            baseContinuousDrainPerSec: LaserBaseDrainPerSec,
            normalRechargePerSec: LaserNormalRechargePerSec,
            overloadRechargePerSec: LaserOverloadRechargePerSec,
            fireCadenceSeconds: 0.14f,
            postFireRechargeDelaySeconds: 0.30f,
            maxConsecutiveShots: 0,
            isContinuousStream: true);

        public readonly SpaceWeaponChargeChannel Missiles = new SpaceWeaponChargeChannel(
            MothershipSkillId.MissileSalvo,
            costPerShotPercent: MissileCostPerShotPercent,
            baseContinuousDrainPerSec: 0f,
            normalRechargePerSec: MissileNormalRechargePerSec,
            overloadRechargePerSec: MissileOverloadRechargePerSec,
            fireCadenceSeconds: MissileFireCadenceSeconds,
            postFireRechargeDelaySeconds: 0.45f,
            maxConsecutiveShots: MissileMaxConsecutiveShots,
            isContinuousStream: false);

        public readonly SpaceWeaponChargeChannel Mines = new SpaceWeaponChargeChannel(
            MothershipSkillId.CosmicMine,
            costPerShotPercent: MineCostPerShotPercent,
            baseContinuousDrainPerSec: 0f,
            normalRechargePerSec: MineNormalRechargePerSec,
            overloadRechargePerSec: MineOverloadRechargePerSec,
            fireCadenceSeconds: MineFireCadenceSeconds,
            postFireRechargeDelaySeconds: 0.50f,
            maxConsecutiveShots: MineMaxConsecutiveShots,
            isContinuousStream: false);

        public MothershipSkillId LastOverloadedWeapon { get; private set; } = MothershipSkillId.LaserTwin;
        public float OverloadAlertTimer { get; private set; }
        public string LastOverloadMessage { get; private set; } = "";

        public bool AnyOverloaded => Laser.IsOverloaded || Missiles.IsOverloaded || Mines.IsOverloaded;

        public static bool IsChargeManagedWeapon(MothershipSkillId id)
        {
            return id == MothershipSkillId.LaserTwin
                || id == MothershipSkillId.MissileSalvo
                || id == MothershipSkillId.CosmicMine;
        }

        public SpaceWeaponChargeChannel GetChannel(MothershipSkillId id)
        {
            switch (id)
            {
                case MothershipSkillId.LaserTwin:    return Laser;
                case MothershipSkillId.MissileSalvo: return Missiles;
                case MothershipSkillId.CosmicMine:   return Mines;
                default:                             return null;
            }
        }

        public void RefillAll()
        {
            Laser.RefillFull();
            Missiles.RefillFull();
            Mines.RefillFull();
            OverloadAlertTimer = 0f;
            LastOverloadMessage = "";
        }

        /// <summary>
        /// Taxa de drenagem do Laser Contínuo (% / s): sem equipamentos = exatamente 10,0%/s (10,0 segundos seguidos).
        /// Módulos de Arma e Energia equipados aumentam suavemente a autonomia (até ~16s no endgame).
        /// </summary>
        public static float ComputeLaserDrainPerSec(MothershipComputedStats stats)
        {
            float bonusFactor = Math.Max(0f, stats.BonusAttackEnergy) * 0.65f + Math.Max(0f, stats.BonusAttack) * 0.45f;
            float scale = 100f / (100f + bonusFactor);
            if (scale < 0.625f) scale = 0.625f;
            return LaserBaseDrainPerSec * scale;
        }

        /// <summary>
        /// Multiplicador de recarga das armas: sem equipamentos e sem Pulso IA = exatamente 1,0×
        /// (mantendo Mísseis em 10,0%/s exatos!). Pulso IA [5] acelera resfriamento/recarga em 1,65×.
        /// </summary>
        public static float ComputeRechargeMultiplier(MothershipComputedStats stats, bool regenAiPulseActive)
        {
            float gearBonus = Math.Min(0.25f, Math.Max(0f, stats.BonusEnergyRegenPerSec) * 0.015f);
            float pulseMult = regenAiPulseActive ? RegenAiRechargeMultiplier : 1.0f;
            return (1.0f + gearBonus) * pulseMult;
        }

        /// <summary>
        /// Versão somente leitura de <see cref="CanFire"/> para verificações por frame sem alterar
        /// LastOverloadedWeapon, OverloadAlertTimer, LastOverloadMessage ou qualquer canal.
        /// </summary>
        public bool CanFirePeek(MothershipSkillId skillId, out string failReason, out bool blockedByCadenceOnly)
        {
            blockedByCadenceOnly = false;
            var ch = GetChannel(skillId);
            if (ch == null)
            {
                failReason = "";
                return true;
            }

            if (ch.IsOverloaded)
            {
                failReason = FormatOverloadLockedMessage(ch);
                return false;
            }

            if (ch.FireCadenceRemaining > 0.001f)
            {
                blockedByCadenceOnly = true;
                failReason = "";
                return false;
            }

            if (ch.IsContinuousStream)
            {
                if (ch.ChargePercent <= OverloadZeroEpsilon)
                {
                    failReason = FormatOverloadLockedMessage(ch);
                    return false;
                }
                failReason = "";
                return true;
            }

            if (ch.ChargePercent + 0.08f < ch.CostPerShotPercent)
            {
                string namePt = WeaponNamePt(skillId);
                string nameEn = WeaponNameEn(skillId);
                failReason = LocalizationCatalog.T(
                    $"{namePt} carregando: {ch.ChargePercent:0}% (mínimo {ch.CostPerShotPercent:0}% por disparo).",
                    $"{nameEn} recharging: {ch.ChargePercent:0}% ({ch.CostPerShotPercent:0}% needed per shot).");
                return false;
            }

            failReason = "";
            return true;
        }

        public bool CanFire(MothershipSkillId id, out string failReason, out bool blockedByCadenceOnly)
        {
            if (CanFirePeek(id, out failReason, out blockedByCadenceOnly))
                return true;

            var ch = GetChannel(id);
            if (ch != null && ch.IsOverloaded)
            {
                LastOverloadedWeapon = id;
                OverloadAlertTimer = Math.Max(OverloadAlertTimer, 2.2f);
                LastOverloadMessage = failReason;
            }
            return false;
        }

        /// <summary>
        /// Consome 1 disparo discreto ([2] Míssil = 20%, [7] Mina = 14,29%, ou toque curto no [1] Laser = 3,5%).
        /// Se o disparo levar a carga até 0%, dispara automaticamente SOBRECARGA com recarga lenta!
        /// </summary>
        public bool TryConsumeShot(MothershipSkillId id, out bool triggeredOverload, out string message)
        {
            triggeredOverload = false;
            if (!CanFire(id, out message, out _))
                return false;

            var ch = GetChannel(id);
            if (ch == null)
            {
                message = "";
                return true;
            }

            ch.ChargePercent = Math.Max(0f, ch.ChargePercent - ch.CostPerShotPercent);
            ch.FireCadenceRemaining = ch.FireCadenceSeconds;
            ch.RechargeDelayRemaining = ch.PostFireRechargeDelaySeconds;

            if (ch.ChargePercent <= OverloadZeroEpsilon)
            {
                triggeredOverload = true;
                TriggerOverloadInternal(ch, out message);
                return true;
            }

            message = FormatShotStatusMessage(ch);
            return true;
        }

        /// <summary>
        /// Consome carga continuamente enquanto o jogador segura o gatilho do Laser ([1] / Clique Esq / [G]).
        /// Retorna false quando a carga zera e aciona SOBRECARGA!
        /// </summary>
        public bool ConsumeContinuousLaser(float dt, MothershipComputedStats stats, out bool triggeredOverload, out string overloadMessage)
        {
            triggeredOverload = false;
            overloadMessage = "";

            if (Laser.IsOverloaded)
            {
                overloadMessage = FormatOverloadLockedMessage(Laser);
                return false;
            }

            if (dt <= 0f)
            {
                Laser.IsActivelyFiring = true;
                return Laser.ChargePercent > OverloadZeroEpsilon;
            }

            Laser.IsActivelyFiring = true;
            Laser.RechargeDelayRemaining = Laser.PostFireRechargeDelaySeconds;

            float drain = ComputeLaserDrainPerSec(stats) * dt;
            Laser.ChargePercent = Math.Max(0f, Laser.ChargePercent - drain);

            if (Laser.ChargePercent <= 0.05f)
            {
                triggeredOverload = true;
                TriggerOverloadInternal(Laser, out overloadMessage);
                return false;
            }

            return true;
        }

        public void SetLaserFiringState(bool active)
        {
            Laser.IsActivelyFiring = active && !Laser.IsOverloaded;
        }

        public void Tick(float dt, MothershipComputedStats stats, bool regenAiPulseActive, bool isHullBreached)
        {
            if (dt <= 0f) return;

            if (OverloadAlertTimer > 0f)
                OverloadAlertTimer = Math.Max(0f, OverloadAlertTimer - dt);

            float mult = ComputeRechargeMultiplier(stats, regenAiPulseActive);
            TickChannel(Laser, dt, mult, isHullBreached);
            TickChannel(Missiles, dt, mult, isHullBreached);
            TickChannel(Mines, dt, mult, isHullBreached);
        }

        private static void TickChannel(SpaceWeaponChargeChannel ch, float dt, float rechargeMult, bool isHullBreached)
        {
            if (ch.FireCadenceRemaining > 0f)
                ch.FireCadenceRemaining = Math.Max(0f, ch.FireCadenceRemaining - dt);

            if (ch.IsActivelyFiring)
            {
                ch.IsActivelyFiring = false;
                return;
            }

            if (isHullBreached) return;

            if (ch.IsOverloaded)
            {
                // Sobrecarga: recarrega mais devagar até resfriar 100%
                ch.ChargePercent = Math.Min(100f, ch.ChargePercent + ch.OverloadRechargePerSec * rechargeMult * dt);
                if (ch.ChargePercent >= 99.95f)
                {
                    ch.ChargePercent = 100f;
                    ch.IsOverloaded = false;
                }
                return;
            }

            if (ch.RechargeDelayRemaining > 0f)
            {
                if (dt <= ch.RechargeDelayRemaining)
                {
                    ch.RechargeDelayRemaining -= dt;
                    return;
                }
                dt -= ch.RechargeDelayRemaining;
                ch.RechargeDelayRemaining = 0f;
            }

            if (ch.ChargePercent < 100f)
            {
                ch.ChargePercent = Math.Min(100f, ch.ChargePercent + ch.NormalRechargePerSec * rechargeMult * dt);
            }
        }

        public bool TryGetMostUrgentOverload(out SpaceWeaponChargeChannel overloaded)
        {
            if (LastOverloadedWeapon == MothershipSkillId.LaserTwin && Laser.IsOverloaded) { overloaded = Laser; return true; }
            if (LastOverloadedWeapon == MothershipSkillId.MissileSalvo && Missiles.IsOverloaded) { overloaded = Missiles; return true; }
            if (LastOverloadedWeapon == MothershipSkillId.CosmicMine && Mines.IsOverloaded) { overloaded = Mines; return true; }
            if (Laser.IsOverloaded) { overloaded = Laser; return true; }
            if (Missiles.IsOverloaded) { overloaded = Missiles; return true; }
            if (Mines.IsOverloaded) { overloaded = Mines; return true; }
            overloaded = null;
            return false;
        }

        private void TriggerOverloadInternal(SpaceWeaponChargeChannel ch, out string message)
        {
            ch.ChargePercent = 0f;
            ch.IsOverloaded = true;
            ch.IsActivelyFiring = false;
            ch.RechargeDelayRemaining = 0f;
            LastOverloadedWeapon = ch.SkillId;
            OverloadAlertTimer = OverloadAlertDurationSeconds;
            message = LocalizationCatalog.T(
                $"SOBRECARGA NA ARMA: {WeaponNamePt(ch.SkillId).ToUpperInvariant()}! Resfriamento forçado — recarga lenta até 100%.",
                $"WEAPON OVERLOAD: {WeaponNameEn(ch.SkillId).ToUpperInvariant()}! Forced thermal cooldown — slow recharge until 100%.");
            LastOverloadMessage = message;
        }

        public static string FormatOverloadLockedMessage(SpaceWeaponChargeChannel ch)
        {
            return LocalizationCatalog.T(
                $"SOBRECARGA NA ARMA: {WeaponNamePt(ch.SkillId).ToUpperInvariant()} ({ch.ChargePercent:0}%) — aguarde resfriamento!",
                $"WEAPON OVERLOAD: {WeaponNameEn(ch.SkillId).ToUpperInvariant()} ({ch.ChargePercent:0}%) — cooling down!");
        }

        private static string FormatShotStatusMessage(SpaceWeaponChargeChannel ch)
        {
            switch (ch.SkillId)
            {
                case MothershipSkillId.MissileSalvo:
                    return LocalizationCatalog.T(
                        $"Míssil Guiado disparado! ({ch.ChargePercent:0}% · {ch.ReadyShots}/{ch.MaxConsecutiveShots} prontos)",
                        $"Homing Missile launched! ({ch.ChargePercent:0}% · {ch.ReadyShots}/{ch.MaxConsecutiveShots} ready)");
                case MothershipSkillId.CosmicMine:
                    return LocalizationCatalog.T(
                        $"Mina Cósmica armada! ({ch.ChargePercent:0}% · {ch.ReadyShots}/{ch.MaxConsecutiveShots} restantes · [H] Detonar)",
                        $"Cosmic Mine armed! ({ch.ChargePercent:0}% · {ch.ReadyShots}/{ch.MaxConsecutiveShots} left · [H] Detonate)");
                default:
                    return LocalizationCatalog.T(
                        $"Canhão Laser ({ch.ChargePercent:0}%)",
                        $"Twin Laser ({ch.ChargePercent:0}%)");
            }
        }

        public static string WeaponNamePt(MothershipSkillId id)
        {
            switch (id)
            {
                case MothershipSkillId.LaserTwin:    return "Canhão Laser";
                case MothershipSkillId.MissileSalvo: return "Mísseis Guiados";
                case MothershipSkillId.CosmicMine:   return "Mina Cósmica";
                default:                             return id.ToString();
            }
        }

        public static string WeaponNameEn(MothershipSkillId id)
        {
            switch (id)
            {
                case MothershipSkillId.LaserTwin:    return "Twin Laser";
                case MothershipSkillId.MissileSalvo: return "Homing Missiles";
                case MothershipSkillId.CosmicMine:   return "Cosmic Mine";
                default:                             return id.ToString();
            }
        }
    }
}
