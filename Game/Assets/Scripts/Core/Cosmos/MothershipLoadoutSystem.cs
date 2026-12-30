using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Os 4 slots exclusivos de equipamento da Nave-Mãe:
    /// 1. Armas (Laser / Míssil) -> Ataque
    /// 2. Campo de Força (Escudo) -> Defesa &amp; Escudo
    /// 3. Motor de Dobra -> Velocidade de Deslocamento &amp; Dobra
    /// 4. IA Regenerativa -> Regeneração Passiva de Vida (Casco) &amp; Força/Energia para Atacar
    /// </summary>
    public enum MothershipSlotType
    {
        Weapon = 0,
        ForceField = 1,
        WarpDrive = 2,
        RegenAi = 3
    }

    public enum MothershipSkillId
    {
        LaserTwin = 0,          // [1] Canhão Laser Duplo (rápido · consome Energia)
        MissileSalvo = 1,       // [2] Salva de Mísseis Guiados (alto dano · consome Energia)
        ForceFieldOvercharge = 2, // [3] Sobrecarga Campo de Força (Escudo + -50% dano · consome Energia)
        WarpSurge = 3,          // [4] Impulso Motor de Dobra (velocidade + recarga boost · consome Energia)
        RegenAiPulse = 4,       // [5] Pulso IA Regenerativa (cura Casco + regenera Energia + 2.2x regen passiva)
        QuantumWarp = 5,        // [6] Dobra Estelar [TAB] (salto direcional ou retorno ao Planeta Base)
        CosmicMine = 6          // [7] Mina Cósmica Flutuante (proximidade ou detonação remota [H])
    }

    [Serializable]
    public sealed class MothershipLoadoutState
    {
        public string WeaponItemId = "";
        public string ForceFieldItemId = "";
        public string WarpDriveItemId = "";
        public string RegenAiItemId = "";
        public ItemQuality WeaponQuality = ItemQuality.Normal;
        public ItemQuality ForceFieldQuality = ItemQuality.Normal;
        public ItemQuality WarpDriveQuality = ItemQuality.Normal;
        public ItemQuality RegenAiQuality = ItemQuality.Normal;
        public bool StarterModulesGranted;

        public string GetEquippedId(MothershipSlotType slot)
        {
            switch (slot)
            {
                case MothershipSlotType.Weapon:     return WeaponItemId ?? "";
                case MothershipSlotType.ForceField: return ForceFieldItemId ?? "";
                case MothershipSlotType.WarpDrive:  return WarpDriveItemId ?? "";
                case MothershipSlotType.RegenAi:    return RegenAiItemId ?? "";
                default: return "";
            }
        }

        public void SetEquippedId(MothershipSlotType slot, string itemId)
        {
            string val = itemId ?? "";
            switch (slot)
            {
                case MothershipSlotType.Weapon:     WeaponItemId = val; break;
                case MothershipSlotType.ForceField: ForceFieldItemId = val; break;
                case MothershipSlotType.WarpDrive:  WarpDriveItemId = val; break;
                case MothershipSlotType.RegenAi:    RegenAiItemId = val; break;
            }
            if (string.IsNullOrEmpty(val))
                SetEquippedQuality(slot, ItemQuality.Normal);
        }

        public ItemQuality GetEquippedQuality(MothershipSlotType slot)
        {
            switch (slot)
            {
                case MothershipSlotType.Weapon:     return WeaponQuality;
                case MothershipSlotType.ForceField: return ForceFieldQuality;
                case MothershipSlotType.WarpDrive:  return WarpDriveQuality;
                case MothershipSlotType.RegenAi:    return RegenAiQuality;
                default: return ItemQuality.Normal;
            }
        }

        public void SetEquippedQuality(MothershipSlotType slot, ItemQuality quality)
        {
            switch (slot)
            {
                case MothershipSlotType.Weapon:     WeaponQuality = quality; break;
                case MothershipSlotType.ForceField: ForceFieldQuality = quality; break;
                case MothershipSlotType.WarpDrive:  WarpDriveQuality = quality; break;
                case MothershipSlotType.RegenAi:    RegenAiQuality = quality; break;
            }
        }

        public bool HasAnyEquipped()
        {
            return !string.IsNullOrEmpty(WeaponItemId)
                || !string.IsNullOrEmpty(ForceFieldItemId)
                || !string.IsNullOrEmpty(WarpDriveItemId)
                || !string.IsNullOrEmpty(RegenAiItemId);
        }
    }

    public struct MothershipComputedStats
    {
        public float BaseAttack;
        public float BonusAttack;
        public float Attack => BaseAttack + BonusAttack;

        public float BaseDefense;
        public float BonusDefense;
        public float Defense => BaseDefense + BonusDefense;

        public float MaxHullHp;
        public float BonusHullHp;

        public float MaxShieldHp;
        public float BonusShieldHp;

        public float MaxAttackEnergy;
        public float BonusAttackEnergy;

        public float CruiseSpeed;
        public float BoostSpeed;
        public float WarpSpeed;
        public float MaxWarpFuel;
        public float BonusWarpFuel;
        public float BonusSpeedMetersPerSec;

        public float HullRegenPerSec;
        public float BonusHullRegenPerSec;

        public float ShieldRegenPerSec;

        public float EnergyRegenPerSec;
        public float BonusEnergyRegenPerSec;

        public float CritChance;

        public int CombatPower => (int)Math.Round(
            Attack * 5.2f +
            Defense * 4.5f +
            MaxHullHp * 0.35f +
            MaxShieldHp * 0.45f +
            CruiseSpeed * 1.1f +
            HullRegenPerSec * 7.5f +
            EnergyRegenPerSec * 5.0f);
    }

    public sealed class MothershipSkillDefinition
    {
        public MothershipSkillId Id;
        public string HotkeyLabel;
        public string NamePt;
        public string NameEn;
        public string ShortTagPt;
        public string ShortTagEn;
        public string DescriptionPt;
        public string DescriptionEn;
        public string IconResourcePath;
        public float EnergyCost;
        public float CooldownSeconds;
    }

    /// <summary>
    /// Estado de combate em tempo real da Nave-Mãe no Espaço 3D (C# puro · testável em EditMode):
    /// Casco (Vida), Campo de Força (Escudo), Força/Energia de Ataque, cooldowns das 7 skills
    /// e regeneração passiva contínua controlada pela IA Regenerativa.
    /// </summary>
    public sealed class MothershipCombatState
    {
        public const float ForceFieldOverchargeDuration = 5.0f;
        public const float WarpSurgeDuration = 3.5f;
        public const float RegenPulseDuration = 6.0f;

        public float CurrentHullHp = 260f;
        public float CurrentShieldHp = 140f;
        public float CurrentAttackEnergy = 100f;

        /// <summary>Duração (s, tempo real) da ruptura do casco: HP fica em 0 enquanto a nave se desfaz e a IA a reconstrói.</summary>
        public const float HullBreachRebuildSeconds = 1.6f;
        /// <summary>Proteção (s) após a reconstrução: evita nova ruptura em cadeia por projéteis já em voo.</summary>
        public const float PostRebuildGraceSeconds = 2.5f;
        public const float RebuildHullRatio = 0.45f;
        public const float RebuildShieldRatio = 0.65f;

        public float HullBreachTimer;
        public float PostRebuildGraceTimer;
        /// <summary>Temporizador (s) que suprime a regeneração passiva do casco após colisão frontal entre naves.</summary>
        public float HullRegenSuppressTimer;
        /// <summary>Casco realmente zerado e a nave em ruptura/reconstrução (HP exibido = 0).</summary>
        public bool IsHullBreached => HullBreachTimer > 0f;
        /// <summary>Durante ruptura e logo após a reconstrução nenhum dano é aplicado (nem nova explosão).</summary>
        public bool IsDamageImmune => HullBreachTimer > 0f || PostRebuildGraceTimer > 0f;

        public float ForceFieldOverchargeTimer;
        public float RegenPulseTimer;
        public float WarpSurgeTimer;

        /// <summary>Banco de carga percentual (0%..100%) e Sobrecarga Térmica das 3 armas ([1] Laser, [2] Mísseis, [7] Mina).</summary>
        public readonly SpaceWeaponChargeBank WeaponCharges = new SpaceWeaponChargeBank();

        /// <summary>Estado de travamento de mira dos Mísseis Guiados ([2]).</summary>
        public readonly SpaceMissileLockState MissileLock = new SpaceMissileLockState();

        /// <summary>Estado de alertas RWR de travamento/míssil recebido.</summary>
        public readonly SpaceIncomingLockWarningState IncomingMissileWarning = new SpaceIncomingLockWarningState();

        private readonly Dictionary<MothershipSkillId, float> _cooldowns =
            new Dictionary<MothershipSkillId, float>();

        // Rastreamento em tempo real das 8 fases (índice 0..7) de cada habilidade para sincronizar VFX 3D + pips dos slots
        private readonly Dictionary<MothershipSkillId, int> _activePhaseIndex =
            new Dictionary<MothershipSkillId, int>();
        private readonly Dictionary<MothershipSkillId, float> _phaseElapsed =
            new Dictionary<MothershipSkillId, float>();

        public MothershipSkillId LastFeaturedSkill { get; private set; } = MothershipSkillId.LaserTwin;

        public int GetCurrentPhaseIndex(MothershipSkillId id)
        {
            return _activePhaseIndex.TryGetValue(id, out int idx) ? idx : -1;
        }

        /// <summary>Avança explicitamente a fase (0..7) de uma habilidade (ex.: Impacto, Detonação, Chegada de Dobra).</summary>
        public void SetSkillPhase(MothershipSkillId id, int phaseIndex, float bannerDuration = 2.6f)
        {
            int clamped = Math.Max(0, Math.Min(7, phaseIndex));
            _activePhaseIndex[id] = clamped;
            if (!_phaseElapsed.ContainsKey(id)) _phaseElapsed[id] = 0f;
            LastFeaturedSkill = id;
        }

        private MothershipComputedStats _lastStats;

        public void SyncCaps(MothershipComputedStats stats, bool refillAll = false)
        {
            _lastStats = stats;
            if (refillAll)
            {
                CurrentHullHp = stats.MaxHullHp;
                CurrentShieldHp = stats.MaxShieldHp;
                CurrentAttackEnergy = stats.MaxAttackEnergy;
                HullBreachTimer = 0f;
                PostRebuildGraceTimer = 0f;
                HullRegenSuppressTimer = 0f;
                WeaponCharges.RefillAll();
                MissileLock.Reset();
                IncomingMissileWarning.Reset();
                return;
            }
            CurrentHullHp = Math.Max(IsHullBreached ? 0f : 1f, Math.Min(CurrentHullHp, stats.MaxHullHp));
            CurrentShieldHp = Math.Max(0f, Math.Min(CurrentShieldHp, stats.MaxShieldHp));
            CurrentAttackEnergy = Math.Max(0f, Math.Min(CurrentAttackEnergy, stats.MaxAttackEnergy));
        }

        public float GetCooldownRemaining(MothershipSkillId id)
        {
            if (SpaceWeaponChargeBank.IsChargeManagedWeapon(id))
            {
                var ch = WeaponCharges.GetChannel(id);
                if (ch != null)
                {
                    if (ch.IsOverloaded)
                    {
                        float rechargeMult = SpaceWeaponChargeBank.ComputeRechargeMultiplier(_lastStats, IsRegenPulseActive);
                        float effectiveRate = Math.Max(0.1f, ch.OverloadRechargePerSec * rechargeMult);
                        return Math.Max(0f, (100f - ch.ChargePercent) / effectiveRate);
                    }
                    return Math.Max(0f, ch.FireCadenceRemaining);
                }
            }
            return _cooldowns.TryGetValue(id, out float rem) ? Math.Max(0f, rem) : 0f;
        }

        public float GetCooldownProgress01(MothershipSkillId id)
        {
            if (SpaceWeaponChargeBank.IsChargeManagedWeapon(id))
            {
                var ch = WeaponCharges.GetChannel(id);
                if (ch != null)
                {
                    if (ch.IsOverloaded)
                        return Math.Max(0f, Math.Min(1f, 1f - ch.Charge01));
                    if (ch.FireCadenceSeconds > 0.001f)
                        return Math.Max(0f, Math.Min(1f, ch.FireCadenceRemaining / ch.FireCadenceSeconds));
                    return 0f;
                }
            }
            var def = MothershipLoadoutSystem.GetSkill(id);
            if (def == null || def.CooldownSeconds <= 0.001f) return 0f;
            float rem = GetCooldownRemaining(id);
            return Math.Max(0f, Math.Min(1f, rem / def.CooldownSeconds));
        }

        public float GetActiveBuffProgress01(MothershipSkillId id)
        {
            switch (id)
            {
                case MothershipSkillId.ForceFieldOvercharge:
                    return Math.Max(0f, Math.Min(1f, ForceFieldOverchargeTimer / ForceFieldOverchargeDuration));
                case MothershipSkillId.WarpSurge:
                    return Math.Max(0f, Math.Min(1f, WarpSurgeTimer / WarpSurgeDuration));
                case MothershipSkillId.RegenAiPulse:
                    return Math.Max(0f, Math.Min(1f, RegenPulseTimer / RegenPulseDuration));
                default:
                    return 0f;
            }
        }

        public bool IsForceFieldOvercharged => ForceFieldOverchargeTimer > 0.01f;
        public bool IsRegenPulseActive => RegenPulseTimer > 0.01f;
        public bool IsWarpSurgeActive => WarpSurgeTimer > 0.01f;

        public void Tick(float dt, MothershipComputedStats stats)
        {
            _lastStats = stats;
            if (dt <= 0f) return;

            var keys = new List<MothershipSkillId>(_cooldowns.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                var k = keys[i];
                float next = _cooldowns[k] - dt;
                if (next <= 0f)
                {
                    _cooldowns.Remove(k);
                    _activePhaseIndex[k] = 7;
                    _phaseElapsed[k] = 99f;
                }
                else
                {
                    _cooldowns[k] = next;
                }
            }

            if (ForceFieldOverchargeTimer > 0f) ForceFieldOverchargeTimer = Math.Max(0f, ForceFieldOverchargeTimer - dt);
            if (RegenPulseTimer > 0f) RegenPulseTimer = Math.Max(0f, RegenPulseTimer - dt);
            if (WarpSurgeTimer > 0f) WarpSurgeTimer = Math.Max(0f, WarpSurgeTimer - dt);
            if (HullRegenSuppressTimer > 0f) HullRegenSuppressTimer = Math.Max(0f, HullRegenSuppressTimer - dt);

            AdvanceSkillPhaseTimelines(dt);

            // IA Regenerativa: regeneração passiva contínua de Vida (Casco), Escudo, Energia e recarga % das armas!
            float regenMult = IsRegenPulseActive ? 2.20f : 1.0f;
            WeaponCharges.Tick(dt, stats, IsRegenPulseActive, IsHullBreached);
            if (IsHullBreached)
            {
                MissileLock.Reset();
                IncomingMissileWarning.Reset();
                return; // nave em ruptura: sem regeneração até a reconstrução
            }
            IncomingMissileWarning.Tick(dt);
            if (HullRegenSuppressTimer <= 0f && CurrentHullHp < stats.MaxHullHp)
                CurrentHullHp = Math.Min(stats.MaxHullHp, CurrentHullHp + stats.HullRegenPerSec * regenMult * dt);
            if (CurrentShieldHp < stats.MaxShieldHp)
                CurrentShieldHp = Math.Min(stats.MaxShieldHp, CurrentShieldHp + stats.ShieldRegenPerSec * regenMult * dt);
            if (CurrentAttackEnergy < stats.MaxAttackEnergy)
                CurrentAttackEnergy = Math.Min(stats.MaxAttackEnergy, CurrentAttackEnergy + stats.EnergyRegenPerSec * regenMult * dt);
        }

        private void AdvanceSkillPhaseTimelines(float dt)
        {
            var phaseKeys = new List<MothershipSkillId>(_phaseElapsed.Keys);
            for (int i = 0; i < phaseKeys.Count; i++)
            {
                var id = phaseKeys[i];
                float t = _phaseElapsed[id] + dt;
                _phaseElapsed[id] = t;
                int cur = _activePhaseIndex.TryGetValue(id, out int ci) ? ci : 0;
                int target = ComputeTimelinePhase(id, t, cur);
                if (target > cur)
                    _activePhaseIndex[id] = target;

                // Limpa fase após conclusão (Fase 8 mantida brevemente para flash "Pronto!")
                if (cur == 7 && t > 100.65f)
                {
                    _activePhaseIndex.Remove(id);
                    _phaseElapsed.Remove(id);
                }
            }
        }

        private int ComputeTimelinePhase(MothershipSkillId id, float t, int currentPhase)
        {
            switch (id)
            {
                case MothershipSkillId.LaserTwin:
                    if (t >= 0.34f) return 7;
                    if (t >= 0.22f) return 6;
                    if (t >= 0.14f && currentPhase < 4) return 3;
                    if (t >= 0.06f && currentPhase < 3) return 2;
                    if (t >= 0.02f && currentPhase < 2) return 1;
                    return currentPhase;

                case MothershipSkillId.MissileSalvo:
                    if (t >= 3.15f) return 7;
                    if (t >= 1.25f && currentPhase < 6) return 4;
                    if (t >= 0.35f && currentPhase < 4) return 3;
                    if (t >= 0.14f && currentPhase < 3) return 2;
                    if (t >= 0.04f && currentPhase < 2) return 1;
                    return currentPhase;

                case MothershipSkillId.ForceFieldOvercharge:
                    if (ForceFieldOverchargeTimer <= 0.01f && t > 0.5f) return 7;
                    if (ForceFieldOverchargeTimer <= 0.85f && ForceFieldOverchargeTimer > 0.01f) return 6;
                    if (t >= 1.20f) return Math.Max(currentPhase, 5);
                    if (t >= 0.45f) return Math.Max(currentPhase, 3);
                    if (t >= 0.16f) return Math.Max(currentPhase, 2);
                    if (t >= 0.05f) return Math.Max(currentPhase, 1);
                    return currentPhase;

                case MothershipSkillId.WarpSurge:
                    if (WarpSurgeTimer <= 0.01f && t > 0.5f) return 7;
                    if (WarpSurgeTimer <= 0.70f && WarpSurgeTimer > 0.01f) return 6;
                    if (t >= 0.60f) return Math.Max(currentPhase, 5);
                    if (t >= 0.28f) return Math.Max(currentPhase, 4);
                    if (t >= 0.16f) return Math.Max(currentPhase, 3);
                    if (t >= 0.08f) return Math.Max(currentPhase, 2);
                    if (t >= 0.03f) return Math.Max(currentPhase, 1);
                    return currentPhase;

                case MothershipSkillId.RegenAiPulse:
                    if (RegenPulseTimer <= 0.01f && t > 0.5f) return 7;
                    if (RegenPulseTimer <= 0.90f && RegenPulseTimer > 0.01f) return 6;
                    if (t >= 1.40f) return Math.Max(currentPhase, 5);
                    if (t >= 0.55f) return Math.Max(currentPhase, 4);
                    if (t >= 0.24f) return Math.Max(currentPhase, 3);
                    if (t >= 0.12f) return Math.Max(currentPhase, 2);
                    if (t >= 0.05f) return Math.Max(currentPhase, 1);
                    return currentPhase;

                case MothershipSkillId.QuantumWarp:
                    if (t >= 0.90f && currentPhase < 6) return 5;
                    if (t >= 0.40f && currentPhase < 5) return 4;
                    if (t >= 0.26f && currentPhase < 4) return 3;
                    if (t >= 0.15f && currentPhase < 3) return 2;
                    if (t >= 0.06f && currentPhase < 2) return 1;
                    return currentPhase;

                case MothershipSkillId.CosmicMine:
                    if (t >= 2.90f && currentPhase < 3) return 7;
                    if (t >= 0.55f && currentPhase < 3) return 2;
                    if (t >= 0.20f && currentPhase < 2) return 1;
                    return currentPhase;

                default:
                    return currentPhase;
            }
        }

        public bool TryBeginContinuousLaser(out string failReason)
        {
            if (!WeaponCharges.CanFire(MothershipSkillId.LaserTwin, out failReason, out bool cadenceOnly))
                return false;

            WeaponCharges.SetLaserFiringState(true);
            _activePhaseIndex[MothershipSkillId.LaserTwin] = 0;
            _phaseElapsed[MothershipSkillId.LaserTwin] = 0f;
            LastFeaturedSkill = MothershipSkillId.LaserTwin;
            failReason = "";
            return true;
        }

        public bool TickContinuousLaser(float dt, MothershipComputedStats stats, out bool triggeredOverload, out string overloadMessage)
        {
            _lastStats = stats;
            bool ok = WeaponCharges.ConsumeContinuousLaser(dt, stats, out triggeredOverload, out overloadMessage);
            LastFeaturedSkill = MothershipSkillId.LaserTwin;
            return ok;
        }

        public bool CanUseSkill(MothershipSkillId id, out string failReason)
        {
            var def = MothershipLoadoutSystem.GetSkill(id);
            if (def == null)
            {
                failReason = LocalizationCatalog.T("Skill da nave desconhecida.", "Unknown ship skill.");
                return false;
            }

            if (SpaceWeaponChargeBank.IsChargeManagedWeapon(id))
            {
                return WeaponCharges.CanFire(id, out failReason, out _);
            }

            float cd = GetCooldownRemaining(id);
            if (cd > 0.01f)
            {
                failReason = LocalizationCatalog.T(
                    $"{def.NamePt} em recarga ({cd:0.0}s).",
                    $"{def.NameEn} on cooldown ({cd:0.0}s).");
                return false;
            }

            if (def.EnergyCost > 0f && CurrentAttackEnergy + 0.01f < def.EnergyCost)
            {
                failReason = LocalizationCatalog.T(
                    $"Energia insuficiente para {def.NamePt} ({CurrentAttackEnergy:0}/{def.EnergyCost:0} EN · aguarde IA Regenerativa).",
                    $"Not enough Energy for {def.NameEn} ({CurrentAttackEnergy:0}/{def.EnergyCost:0} EN · Regenerative AI recharging).");
                return false;
            }

            failReason = "";
            return true;
        }

        public bool TryConsumeSkill(MothershipSkillId id, MothershipComputedStats stats, out string message)
        {
            _lastStats = stats;
            if (SpaceWeaponChargeBank.IsChargeManagedWeapon(id))
            {
                if (!WeaponCharges.TryConsumeShot(id, out bool triggeredOverload, out message))
                    return false;

                _activePhaseIndex[id] = 0;
                _phaseElapsed[id] = 0f;
                LastFeaturedSkill = id;
                return true;
            }

            if (!CanUseSkill(id, out message))
                return false;

            var def = MothershipLoadoutSystem.GetSkill(id);
            if (def.EnergyCost > 0f)
                CurrentAttackEnergy = Math.Max(0f, CurrentAttackEnergy - def.EnergyCost);
            if (def.CooldownSeconds > 0f)
                _cooldowns[id] = def.CooldownSeconds;

            _activePhaseIndex[id] = 0;
            _phaseElapsed[id] = 0f;
            LastFeaturedSkill = id;

            switch (id)
            {
                case MothershipSkillId.ForceFieldOvercharge:
                    ForceFieldOverchargeTimer = 5.0f;
                    float shieldGain = stats.MaxShieldHp * 0.45f + stats.Defense * 1.5f;
                    CurrentShieldHp = Math.Min(stats.MaxShieldHp, CurrentShieldHp + shieldGain);
                    message = LocalizationCatalog.T(
                        $"Campo de Força sobrecarregado! (+{shieldGain:0} Escudo · -50% dano por 5s)",
                        $"Force Field overcharged! (+{shieldGain:0} Shield · -50% damage for 5s)");
                    break;

                case MothershipSkillId.WarpSurge:
                    WarpSurgeTimer = 3.5f;
                    message = LocalizationCatalog.T(
                        $"Impulso de Dobra ativado! ({stats.BoostSpeed:0} m/s · Propulsores no máximo)",
                        $"Warp Surge engaged! ({stats.BoostSpeed:0} m/s · Thrusters at max)");
                    break;

                case MothershipSkillId.RegenAiPulse:
                    RegenPulseTimer = 6.0f;
                    float hullGain = stats.MaxHullHp * 0.22f + stats.HullRegenPerSec * 4.0f;
                    float energyGain = 22f + stats.EnergyRegenPerSec * 1.2f;
                    CurrentHullHp = Math.Min(stats.MaxHullHp, CurrentHullHp + hullGain);
                    CurrentAttackEnergy = Math.Min(stats.MaxAttackEnergy, CurrentAttackEnergy + energyGain);
                    message = LocalizationCatalog.T(
                        $"Pulso IA Regenerativa! (+{hullGain:0} Casco · +{energyGain:0} Energia · 2,2× Regen e Resfriamento de Armas 1,65×)",
                        $"Regenerative AI Pulse! (+{hullGain:0} Hull · +{energyGain:0} Energy · 2.2× Regen & 1.65× Weapon Cooling)");
                    break;

                default:
                    message = LocalizationCatalog.T(def.NamePt, def.NameEn);
                    break;
            }
            return true;
        }

        /// <summary>
        /// Aplica dano recebido mitigado pela Defesa (Campo de Força).
        /// Escudo absorve primeiro; excedente atinge o Casco. Retorna true se o casco chegou a emergência.
        /// </summary>
        public bool ApplyIncomingDamage(float rawDamage, MothershipComputedStats stats, out float finalDamage)
        {
            if (IsDamageImmune)
            {
                finalDamage = 0f;
                return false;
            }
            float defFactor = 100f / (100f + Math.Max(0f, stats.Defense) * 2.4f);
            float overchargeFactor = IsForceFieldOvercharged ? 0.50f : 1.0f;
            finalDamage = Math.Max(1f, rawDamage * defFactor * overchargeFactor);

            float rem = finalDamage;
            if (CurrentShieldHp > 0f)
            {
                float absorbed = Math.Min(CurrentShieldHp, rem);
                CurrentShieldHp -= absorbed;
                rem -= absorbed;
            }
            if (rem > 0f)
            {
                CurrentHullHp = Math.Max(0f, CurrentHullHp - rem);
            }

            return BeginHullBreachIfZero();
        }

        /// <summary>
        /// Só rompe a nave quando o Casco REALMENTE chegou a 0. O HP fica em 0 durante a ruptura
        /// (a explosão sempre coincide com a barra zerada) e a IA Regenerativa reconstrói depois,
        /// em <see cref="TickHullBreach"/>. Retorna true uma única vez por ruptura.
        /// </summary>
        private bool BeginHullBreachIfZero()
        {
            if (CurrentHullHp > 0.1f) return false;
            CurrentHullHp = 0f;
            CurrentShieldHp = 0f;
            HullBreachTimer = HullBreachRebuildSeconds;
            return true;
        }

        /// <summary>
        /// Destruição instantânea catastrófica (ex.: rematerialização dentro de um planeta ao sair da Dobra Espacial).
        /// Ignora escudos e janelas de graça pós-reconstrução. Retorna true se iniciou a ruptura fatal.
        /// </summary>
        public bool ForceInstantFatalHullBreach()
        {
            HullRegenSuppressTimer = 0f;
            if (IsHullBreached) return false;
            CurrentShieldHp = 0f;
            CurrentHullHp = 0f;
            PostRebuildGraceTimer = 0f;
            HullBreachTimer = HullBreachRebuildSeconds;
            return true;
        }

        /// <summary>
        /// Avança a ruptura/reconstrução em TEMPO REAL (não escalado pelo slow-mo da kill cam).
        /// Retorna true no frame em que a IA Regenerativa reconstrói a nave.
        /// </summary>
        public bool TickHullBreach(float realDt, MothershipComputedStats stats)
        {
            if (realDt <= 0f) return false;
            if (HullBreachTimer > 0f)
            {
                HullBreachTimer -= realDt;
                if (HullBreachTimer > 0f) return false;
                HullBreachTimer = 0f;
                CurrentHullHp = Math.Max(CurrentHullHp, stats.MaxHullHp * RebuildHullRatio);
                CurrentShieldHp = Math.Max(CurrentShieldHp, stats.MaxShieldHp * RebuildShieldRatio);
                PostRebuildGraceTimer = PostRebuildGraceSeconds;
                HullRegenSuppressTimer = 0f;
                return true;
            }
            if (PostRebuildGraceTimer > 0f)
                PostRebuildGraceTimer = Math.Max(0f, PostRebuildGraceTimer - realDt);
            return false;
        }

        public const float CometImpactPercentOfMax = 0.25f;

        /// <summary>
        /// Aplica dano exato de colisão com Cometa Cósmico (ignora mitigação de armadura):
        /// - Se o Escudo (Campo de Força) estiver ativo: causa exatamente 25% do Escudo Máximo Total
        ///   (se o escudo quebrar durante o impacto, apenas a fração não absorvida atinge o Casco).
        /// - Se estiver sem Escudo: causa exatamente 25% da Vida Máxima Total do Casco (MaxHullHp).
        /// </summary>
        public bool ApplyCometPercentDamage(
            MothershipComputedStats stats,
            out float damageDealt,
            out bool hitShield,
            out bool shieldBroken)
        {
            if (IsDamageImmune)
            {
                damageDealt = 0f;
                hitShield = false;
                shieldBroken = false;
                return false;
            }
            hitShield = CurrentShieldHp > 0.01f && stats.MaxShieldHp > 0.01f;
            shieldBroken = false;

            if (hitShield)
            {
                float targetShieldDmg = Math.Max(1f, stats.MaxShieldHp * CometImpactPercentOfMax);
                if (CurrentShieldHp >= targetShieldDmg)
                {
                    CurrentShieldHp -= targetShieldDmg;
                    damageDealt = targetShieldDmg;
                    return false;
                }

                float absorbed = CurrentShieldHp;
                CurrentShieldHp = 0f;
                shieldBroken = true;
                float unabsorbedRatio = Math.Max(0f, Math.Min(1f, 1f - absorbed / targetShieldDmg));
                float spillHullDmg = stats.MaxHullHp * CometImpactPercentOfMax * unabsorbedRatio;
                CurrentHullHp = Math.Max(0f, CurrentHullHp - spillHullDmg);
                damageDealt = absorbed + spillHullDmg;
            }
            else
            {
                float targetHullDmg = Math.Max(1f, stats.MaxHullHp * CometImpactPercentOfMax);
                CurrentHullHp = Math.Max(0f, CurrentHullHp - targetHullDmg);
                damageDealt = targetHullDmg;
            }

            return BeginHullBreachIfZero();
        }

        /// <summary>
        /// Aplica dano estrutural direto de colisão frontal entre naves (ignora Escudo e Defesa)
        /// e suprime temporariamente a regeneração passiva do Casco para que dois impactos frontais
        /// de 50% sempre levem à ruptura fatal.
        /// </summary>
        public void ApplyHeadOnShipCollisionDamage(
            MothershipComputedStats stats,
            float hullRatio,
            float regenSuppressSeconds,
            out float appliedHullDamage,
            out bool breached)
        {
            if (IsDamageImmune || stats.MaxHullHp <= 0f)
            {
                appliedHullDamage = 0f;
                breached = false;
                return;
            }

            float ratio = Math.Max(0f, Math.Min(1f, hullRatio));
            float dmg = Math.Max(0f, stats.MaxHullHp * ratio);
            float before = CurrentHullHp;
            CurrentHullHp = Math.Max(0f, CurrentHullHp - dmg);
            HullRegenSuppressTimer = Math.Max(HullRegenSuppressTimer, Math.Max(0f, regenSuppressSeconds));
            if (CurrentHullHp <= Math.Max(0.5f, stats.MaxHullHp * 0.01f))
                CurrentHullHp = 0f;

            appliedHullDamage = Math.Max(0f, before - CurrentHullHp);
            BeginHullBreachIfZero();
            breached = IsHullBreached;
        }
    }

    /// <summary>
    /// Motor puro (Core · zero UnityEngine) de Equipamentos Exclusivos, Atributos e Skills da Nave-Mãe.
    /// </summary>
    public static class MothershipLoadoutSystem
    {
        public const float BaseAttack = 28f;
        public const float BaseDefense = 14f;
        public const float BaseMaxHullHp = 260f;
        public const float BaseMaxShieldHp = 140f;
        public const float BaseMaxAttackEnergy = 100f;
        public const float BaseCruiseSpeed = 240f;
        public const float BaseBoostSpeed = 420f;
        public const float BaseWarpSpeed = 1850f;
        public const float BaseMaxWarpFuel = 100f;
        public const float BaseHullRegenPerSec = 2.5f;
        public const float BaseShieldRegenPerSec = 5.0f;
        public const float BaseEnergyRegenPerSec = 11.0f;
        public const float BaseCritChance = 0.06f;

        public const int PhasesPerSkill = 8;
        public const string CrosshairResourcePath = "Textures/UI/SpaceCombat/hud_space_crosshair";
        public const string LockReticleResourcePath = "Textures/UI/SpaceCombat/hud_space_lock_reticle";

        public static string GetSlotDefaultIconPath(MothershipSlotType slot)
        {
            switch (slot)
            {
                case MothershipSlotType.Weapon:     return "Textures/UI/SpaceCombat/gear_ship_weapon_plasma";
                case MothershipSlotType.ForceField: return "Textures/UI/SpaceCombat/gear_ship_shield_aegis";
                case MothershipSlotType.WarpDrive:  return "Textures/UI/SpaceCombat/gear_ship_warp_drive";
                case MothershipSlotType.RegenAi:    return "Textures/UI/SpaceCombat/gear_ship_regen_ai";
                default:                            return "Textures/UI/SpaceCombat/gear_ship_weapon_plasma";
            }
        }

        private static readonly Dictionary<MothershipSkillId, string[]> SkillPhaseNamesPt =
            new Dictionary<MothershipSkillId, string[]>
            {
                [MothershipSkillId.LaserTwin] = new[]
                {
                    "1. Ignição dos Capacitores",
                    "2. Clarão Dual na Proa",
                    "3. Feixe Plasma Dual-Core",
                    "4. Fluxo de Íons em Voo",
                    "5. Convergência & Impacto",
                    "6. Arco Voltaico & Estilhaços",
                    "7. Dissipação Térmica",
                    "8. Capacitor Recarregado"
                },
                [MothershipSkillId.MissileSalvo] = new[]
                {
                    "1. Travamento Tático ×3",
                    "2. Ejeção das Baias",
                    "3. Ignição dos Propulsores",
                    "4. Curvatura Teleguiada",
                    "5. Aceleração Terminal",
                    "6. Detonação Termobárica",
                    "7. Onda de Choque Orbital",
                    "8. Recarga das Baias"
                },
                [MothershipSkillId.ForceFieldOvercharge] = new[]
                {
                    "1. Pulso do Núcleo Defletor",
                    "2. Onda de Expansão 360°",
                    "3. Malha Hexagonal Aegis",
                    "4. Estabilização [-50% Dano]",
                    "5. Deflexão & Ripple Reativo",
                    "6. Ressonância Prismática",
                    "7. Alerta de Despressurização",
                    "8. Recolhimento & Recarga"
                },
                [MothershipSkillId.WarpSurge] = new[]
                {
                    "1. Injeção nos 3 Motores",
                    "2. Anel Sônico Primário",
                    "3. Pós-Combustão Supernova",
                    "4. Anel Secundário & FOV",
                    "5. Túnel de Estrelas",
                    "6. Fluxo de Plasma Lateral",
                    "7. Desaceleração Controlada",
                    "8. Estabilização RCS"
                },
                [MothershipSkillId.RegenAiPulse] = new[]
                {
                    "1. Despertar do Núcleo IA",
                    "2. Varredura Bio-Quântica",
                    "3. Enxame de Nanorrobôs",
                    "4. Sutura de Casco & Energia",
                    "5. Anéis Orbitais [2,2× Regen]",
                    "6. Injeção Contínua nos Canhões",
                    "7. Retração dos Nanorrobôs",
                    "8. Retorno ao Modo Passivo"
                },
                [MothershipSkillId.QuantumWarp] = new[]
                {
                    "1. Alinhamento Vetorial",
                    "2. Abertura da Fenda Quântica",
                    "3. Overdrive das 3 Turbinas",
                    "4. Salto & Distorção Dupla",
                    "5. Túnel Hiperespacial",
                    "6. Telemetria de Aproximação",
                    "7. Colapso do Portal & Freio",
                    "8. Inserção Orbital Estável"
                },
                [MothershipSkillId.CosmicMine] = new[]
                {
                    "1. Ejeção Orbital da Mina",
                    "2. Estabilização Giroscópica",
                    "3. Radar de Proximidade Armado",
                    "4. Ignição Carmesim [Vermelho]",
                    "5. Transmutação Plasma [Verde]",
                    "6. Vórtice Cósmico [Roxo]",
                    "7. Colapso Singular [Roxo Escuro → Preto]",
                    "8. Dissipação & Baia Pronta"
                }
            };

        private static readonly Dictionary<MothershipSkillId, string[]> SkillPhaseNamesEn =
            new Dictionary<MothershipSkillId, string[]>
            {
                [MothershipSkillId.LaserTwin] = new[]
                {
                    "1. Capacitor Ignition",
                    "2. Dual Bow Muzzle Flash",
                    "3. Dual-Core Plasma Beam",
                    "4. Ion Flight Stream",
                    "5. Target Impact Convergence",
                    "6. Arc Flash & Shrapnel",
                    "7. Barrel Thermal Vent",
                    "8. Capacitor Ready"
                },
                [MothershipSkillId.MissileSalvo] = new[]
                {
                    "1. Triple Target Lock",
                    "2. Bay Ejection Sequence",
                    "3. Booster Ignition",
                    "4. Homing Spiral Curve",
                    "5. Terminal Acceleration",
                    "6. Thermobaric Detonation",
                    "7. Orbital Shockwave",
                    "8. Bay Reload Complete"
                },
                [MothershipSkillId.ForceFieldOvercharge] = new[]
                {
                    "1. Deflector Core Pulse",
                    "2. 360° Expansion Wave",
                    "3. Hexagonal Aegis Mesh",
                    "4. Stabilization [-50% Dmg]",
                    "5. Reactive Impact Ripple",
                    "6. Prismatic Resonance",
                    "7. Depressurization Alert",
                    "8. Retract & Recharge"
                },
                [MothershipSkillId.WarpSurge] = new[]
                {
                    "1. Tri-Nozzle Plasma Injection",
                    "2. Primary Sonic Ring",
                    "3. Supernova Afterburner",
                    "4. Secondary Ring & FOV",
                    "5. Star-Streak Tunnel",
                    "6. Wingtip Plasma Flow",
                    "7. Controlled Deceleration",
                    "8. RCS Stabilization"
                },
                [MothershipSkillId.RegenAiPulse] = new[]
                {
                    "1. Quantum AI Awakening",
                    "2. Bio-Quantum Hull Sweep",
                    "3. Nanite Repair Swarm",
                    "4. Hull & Energy Surge",
                    "5. Orbital Rings [2.2× Regen]",
                    "6. Continuous Weapon Feed",
                    "7. Nanite Core Recall",
                    "8. Passive Matrix Restored"
                },
                [MothershipSkillId.QuantumWarp] = new[]
                {
                    "1. Vector Alignment",
                    "2. Quantum Rift Opening",
                    "3. Tri-Thruster Overdrive",
                    "4. Jump & Dual Shockwave",
                    "5. Hyperspace Tunnel",
                    "6. Approach Telemetry",
                    "7. Rift Collapse & Brake",
                    "8. Stable Orbital Entry"
                },
                [MothershipSkillId.CosmicMine] = new[]
                {
                    "1. Orbital Mine Ejection",
                    "2. Gyroscopic Stabilization",
                    "3. Proximity Radar Armed",
                    "4. Crimson Ignition [Red]",
                    "5. Plasma Transmutation [Green]",
                    "6. Cosmic Vortex [Purple]",
                    "7. Singularity Collapse [Dark Purple → Black]",
                    "8. Dissipation & Bay Ready"
                }
            };

        public static IReadOnlyList<string> GetSkillPhaseNames(MothershipSkillId id, bool english)
        {
            var map = english ? SkillPhaseNamesEn : SkillPhaseNamesPt;
            return map.TryGetValue(id, out var arr) ? arr : Array.Empty<string>();
        }

        private static readonly MothershipSkillDefinition[] AllSkills =
        {
            new MothershipSkillDefinition
            {
                Id = MothershipSkillId.LaserTwin,
                HotkeyLabel = "1",
                NamePt = "Canhão Laser",
                NameEn = "Twin Laser",
                ShortTagPt = "LASER",
                ShortTagEn = "LASER",
                DescriptionPt = "Feixe laser contínuo direto: segure [Clique Esq / 1 / G] para disparar sem parar (10s de carga base · 100%). Recarga normal 12,5%/s; forçar até 0% causa SOBRECARGA (recarga lenta 5,5%/s).",
                DescriptionEn = "Direct continuous laser beam: hold [LMB / 1 / G] to fire nonstop (10s base charge · 100%). Recharges 12.5%/s normally; forcing to 0% triggers OVERLOAD (slow 5.5%/s cooldown).",
                IconResourcePath = "Textures/UI/SpaceCombat/skill_space_laser_twin_oct",
                EnergyCost = 0f,
                CooldownSeconds = 0.14f
            },
            new MothershipSkillDefinition
            {
                Id = MothershipSkillId.MissileSalvo,
                HotkeyLabel = "2",
                NamePt = "Mísseis Guiados",
                NameEn = "Homing Missiles",
                ShortTagPt = "MÍSSEIS",
                ShortTagEn = "MISSILES",
                DescriptionPt = "5 mísseis teleguiados seguidos (20% de carga cada · recarga 10%/s). Forçar o 5º até 0% aciona SOBRECARGA (recarga lenta 5%/s).",
                DescriptionEn = "5 consecutive thermobaric homing missiles (20% charge each · 10%/s recharge). Pushing the 5th to 0% triggers OVERLOAD (slow 5%/s cooldown).",
                IconResourcePath = "Textures/UI/SpaceCombat/skill_space_missile_salvo_oct",
                EnergyCost = 0f,
                CooldownSeconds = 0.22f
            },
            new MothershipSkillDefinition
            {
                Id = MothershipSkillId.ForceFieldOvercharge,
                HotkeyLabel = "3",
                NamePt = "Campo Força",
                NameEn = "Force Field",
                ShortTagPt = "ESCUDO",
                ShortTagEn = "SHIELD",
                DescriptionPt = "Domo hexagonal prismático em 8 fases: +45% Escudo e -50% dano recebido por 5s.",
                DescriptionEn = "8-phase hexagonal prismatic dome: +45% Shield and -50% damage taken for 5s.",
                IconResourcePath = "Textures/UI/SpaceCombat/skill_space_force_field_oct",
                EnergyCost = 24f,
                CooldownSeconds = 9.0f
            },
            new MothershipSkillDefinition
            {
                Id = MothershipSkillId.WarpSurge,
                HotkeyLabel = "4",
                NamePt = "Impulso Dobra",
                NameEn = "Warp Surge",
                ShortTagPt = "TURBO",
                ShortTagEn = "SURGE",
                DescriptionPt = "Pós-combustão supernova nas 3 turbinas em 8 fases com anéis sônicos e túnel estelar.",
                DescriptionEn = "8-phase tri-thruster supernova afterburner with sonic shock rings and star tunnel.",
                IconResourcePath = "Textures/UI/SpaceCombat/skill_space_warp_surge_oct",
                EnergyCost = 18f,
                CooldownSeconds = 6.0f
            },
            new MothershipSkillDefinition
            {
                Id = MothershipSkillId.RegenAiPulse,
                HotkeyLabel = "5",
                NamePt = "IA Regen",
                NameEn = "Regen AI",
                ShortTagPt = "REGEN IA",
                ShortTagEn = "AI REGEN",
                DescriptionPt = "Enxame nanita bio-quântico em 8 fases: cura Casco + recarrega Energia (2,2×) e acelera resfriamento/recarga das armas em 1,65× por 6s.",
                DescriptionEn = "8-phase bio-quantum nanite swarm: repairs Hull + surges Energy (2.2×) and accelerates weapon cooling/recharge by 1.65× for 6s.",
                IconResourcePath = "Textures/UI/SpaceCombat/skill_space_regen_ai_oct",
                EnergyCost = 0f,
                CooldownSeconds = 14.0f
            },
            new MothershipSkillDefinition
            {
                Id = MothershipSkillId.QuantumWarp,
                HotkeyLabel = "TAB",
                NamePt = "Dobra de Buraco de Minhoca",
                NameEn = "Wormhole Warp",
                ShortTagPt = "DOBRA",
                ShortTagEn = "WARP",
                DescriptionPt = "Acelera em velocidade crescente ao infinito (sem teto!) enquanto houver Combustível de Dobra. WASD + TAB abre dobra direcional livre; TAB parado retorna ao Planeta Base.",
                DescriptionEn = "Accelerates toward infinite speed (no speed cap!) while Warp Fuel lasts. Hold WASD + TAB for free directional wormhole; idle TAB returns to Base Planet.",
                IconResourcePath = "Textures/UI/SpaceCombat/skill_space_quantum_warp_oct",
                EnergyCost = 0f,
                CooldownSeconds = 0.5f
            },
            new MothershipSkillDefinition
            {
                Id = MothershipSkillId.CosmicMine,
                HotkeyLabel = "7",
                NamePt = "Mina Cósmica",
                NameEn = "Cosmic Mine",
                ShortTagPt = "MINA",
                ShortTagEn = "MINE",
                DescriptionPt = "Solta até 7 minas espaciais seguidas (14,3% cada · recarga 8%/s) com detonação por proximidade ou remota [H]. Forçar a 7ª até 0% aciona SOBRECARGA (recarga lenta 4%/s).",
                DescriptionEn = "Drops up to 7 consecutive space mines (14.3% each · 8%/s recharge) with proximity or remote [H] detonation. Pushing the 7th to 0% triggers OVERLOAD (slow 4%/s cooldown).",
                IconResourcePath = "Textures/UI/SpaceCombat/skill_space_cosmic_mine_oct",
                EnergyCost = 0f,
                CooldownSeconds = 0.26f
            }
        };

        private static readonly string[] OfficialModuleCatalogOrder =
        {
            "ship_wpn_twin_laser",
            "ship_wpn_heavy_torpedo",
            "ship_wpn_rail_missiles",
            "ship_wpn_nova_plasma_cannon",
            "ship_arm_titanium_plate",
            "ship_arm_deflector_hull",
            "ship_shield_aegis_prism",
            "ship_mod_ion_thruster",
            "ship_mod_marshal_radar",
            "ship_warp_tachyon_core",
            "ship_ai_nanite_v1",
            "ship_ai_aether_core_v2",
            "ship_ai_sovereign_singularity"
        };

        public static IReadOnlyList<MothershipSkillDefinition> GetAllSkills() => AllSkills;

        public static MothershipSkillDefinition GetSkill(MothershipSkillId id)
        {
            for (int i = 0; i < AllSkills.Length; i++)
                if (AllSkills[i].Id == id) return AllSkills[i];
            return null;
        }

        public static bool TryMapSlot(EquipmentSlot slot, out MothershipSlotType shipSlot)
        {
            switch (slot)
            {
                case EquipmentSlot.ShipWeapon:  shipSlot = MothershipSlotType.Weapon;     return true;
                case EquipmentSlot.ShipArmor:   shipSlot = MothershipSlotType.ForceField; return true;
                case EquipmentSlot.ShipModule:  shipSlot = MothershipSlotType.WarpDrive;  return true;
                case EquipmentSlot.ShipRegenAi: shipSlot = MothershipSlotType.RegenAi;    return true;
                default:
                    shipSlot = MothershipSlotType.Weapon;
                    return false;
            }
        }

        /// <summary>
        /// Garante que apenas equipamentos exclusivos de nave (ItemCategory.ShipPart + um dos 4 slots da Nave-Mãe)
        /// sejam aceitos — nunca espadas, armaduras humanas, poções ou alimentos.
        /// </summary>
        public static bool IsExclusiveShipEquipment(ItemDefinition def)
        {
            return def != null
                && def.Category == ItemCategory.ShipPart
                && TryMapSlot(def.EquipSlot, out _);
        }

        public static string GetSlotName(MothershipSlotType slot, bool english = false)
        {
            switch (slot)
            {
                case MothershipSlotType.Weapon:     return english ? "WEAPONS (LASER / MISSILE)" : "ARMAS (LASER / MÍSSIL)";
                case MothershipSlotType.ForceField: return english ? "FORCE FIELD (SHIELD)"      : "CAMPO DE FORÇA (ESCUDO)";
                case MothershipSlotType.WarpDrive:  return english ? "WARP DRIVE (SPEED)"        : "MOTOR DE DOBRA (VELOCIDADE)";
                case MothershipSlotType.RegenAi:    return english ? "REGENERATIVE AI"           : "IA REGENERATIVA";
                default: return "";
            }
        }

        public static string GetSlotRoleHint(MothershipSlotType slot, bool english = false)
        {
            switch (slot)
            {
                case MothershipSlotType.Weapon:     return english ? "Increases Attack & Crit" : "Aumenta Ataque & Crítico";
                case MothershipSlotType.ForceField: return english ? "Increases Defense & Shield" : "Aumenta Defesa & Escudo";
                case MothershipSlotType.WarpDrive:  return english ? "Increases Speed, Infinite Warp Accel & Warp Fuel" : "Aumenta Velocidade, Aceleração Infinita & Combustível de Dobra";
                case MothershipSlotType.RegenAi:    return english ? "Passive Hull HP/s & Attack Energy/s" : "Regeneração Passiva Vida/s & Energia/s";
                default: return "";
            }
        }

        public static MothershipComputedStats ComputeStats(MothershipLoadoutState loadout)
        {
            float bonusAtk = 0f;
            float bonusDef = 0f;
            float bonusHp = 0f;
            float bonusShield = 0f;
            float bonusEnergy = 0f;
            float bonusSpeedStat = 0f;
            float bonusWarpSpeed = 0f;
            float bonusHullRegen = 0f;
            float bonusEnergyRegen = 0f;
            float bonusCrit = 0f;

            if (loadout != null)
            {
                for (int s = 0; s < 4; s++)
                {
                    string id = loadout.GetEquippedId((MothershipSlotType)s);
                    if (string.IsNullOrEmpty(id)) continue;
                    var def = ItemCatalog.Get(id);
                    if (!IsExclusiveShipEquipment(def)) continue;

                    bonusAtk += def.BonusAtk;
                    bonusDef += def.BonusDef;
                    bonusHp += def.BonusMaxHp;
                    bonusShield += def.ShipShieldBonus;
                    bonusEnergy += def.ShipMaxEnergyBonus;
                    bonusSpeedStat += def.BonusSpeed;
                    bonusWarpSpeed += def.ShipWarpSpeedBonus;
                    bonusHullRegen += def.ShipHullRegenPerSec;
                    bonusEnergyRegen += def.ShipEnergyRegenPerSec;
                    bonusCrit += def.BonusCritChance;
                }
            }

            float totalDef = BaseDefense + bonusDef;
            float totalSpeedDelta = bonusWarpSpeed + bonusSpeedStat * 3.5f;
            float totalShieldBonus = bonusShield + bonusDef * 4.0f;
            float bonusWarpFuel = bonusWarpSpeed * 0.65f + bonusSpeedStat * 2.5f;

            return new MothershipComputedStats
            {
                BaseAttack = BaseAttack,
                BonusAttack = bonusAtk,
                BaseDefense = BaseDefense,
                BonusDefense = bonusDef,
                MaxHullHp = BaseMaxHullHp + bonusHp,
                BonusHullHp = bonusHp,
                MaxShieldHp = BaseMaxShieldHp + totalShieldBonus,
                BonusShieldHp = totalShieldBonus,
                MaxAttackEnergy = BaseMaxAttackEnergy + bonusEnergy,
                BonusAttackEnergy = bonusEnergy,
                CruiseSpeed = BaseCruiseSpeed + totalSpeedDelta,
                BoostSpeed = BaseBoostSpeed + totalSpeedDelta * 1.45f,
                WarpSpeed = BaseWarpSpeed + totalSpeedDelta * 3.2f,
                MaxWarpFuel = BaseMaxWarpFuel + bonusWarpFuel,
                BonusWarpFuel = bonusWarpFuel,
                BonusSpeedMetersPerSec = totalSpeedDelta,
                HullRegenPerSec = BaseHullRegenPerSec + bonusHullRegen,
                BonusHullRegenPerSec = bonusHullRegen,
                ShieldRegenPerSec = BaseShieldRegenPerSec + totalDef * 0.25f + bonusHullRegen * 0.5f,
                EnergyRegenPerSec = BaseEnergyRegenPerSec + bonusEnergyRegen,
                BonusEnergyRegenPerSec = bonusEnergyRegen,
                CritChance = Math.Min(0.75f, BaseCritChance + bonusCrit)
            };
        }

        /// <summary>
        /// Garante um kit inicial de módulos T1 exclusivos da Nave-Mãe na primeira abertura do menu da nave
        /// caso o jogador ainda não possua nenhum módulo de nave equipado ou na bolsa.
        /// </summary>
        public static void EnsureStarterModulesIfEmpty(MothershipLoadoutState loadout, InventorySystem inv)
        {
            if (loadout == null || inv == null)
                return;

            // Nunca re-concede o laser inicial após o kit já ter sido entregue uma vez (fecha loop infinito de fundição).
            if (loadout.StarterModulesGranted)
                return;

            bool hasAnyShipGear = loadout.HasAnyEquipped() || GetExclusiveShipItemsInInventory(inv, null).Count > 0;
            loadout.StarterModulesGranted = true;
            if (hasAnyShipGear)
                return;

            inv.AddItem("ship_wpn_twin_laser", 1);
            inv.AddItem("ship_arm_titanium_plate", 1);
            inv.AddItem("ship_mod_ion_thruster", 1);
            inv.AddItem("ship_ai_nanite_v1", 1);
        }

        public static List<ItemStack> GetExclusiveShipItemsInInventory(InventorySystem inv, MothershipSlotType? filterSlot)
        {
            var result = new List<ItemStack>();
            if (inv?.Stacks == null) return result;

            for (int i = 0; i < inv.Stacks.Count; i++)
            {
                var st = inv.Stacks[i];
                if (st == null || st.Quantity <= 0) continue;
                var def = ItemCatalog.Get(st.ItemId);
                if (!IsExclusiveShipEquipment(def)) continue;
                if (filterSlot.HasValue && TryMapSlot(def.EquipSlot, out var slot) && slot != filterSlot.Value)
                    continue;
                result.Add(st);
            }
            return result;
        }

        public static List<ItemDefinition> GetOfficialShipModuleCatalog(MothershipSlotType? filterSlot = null)
        {
            var list = new List<ItemDefinition>(OfficialModuleCatalogOrder.Length);
            for (int i = 0; i < OfficialModuleCatalogOrder.Length; i++)
            {
                var def = ItemCatalog.Get(OfficialModuleCatalogOrder[i]);
                if (!IsExclusiveShipEquipment(def)) continue;
                if (filterSlot.HasValue && TryMapSlot(def.EquipSlot, out var s) && s != filterSlot.Value)
                    continue;
                list.Add(def);
            }
            return list;
        }

        public static bool Equip(MothershipLoadoutState loadout, string itemId, InventorySystem inv, out string reason)
        {
            if (loadout == null || inv == null)
            {
                reason = LocalizationCatalog.T("Sistema de equipamentos da Nave-Mãe indisponível.", "Mothership equipment system unavailable.");
                return false;
            }

            var def = ItemCatalog.Get(itemId);
            if (!IsExclusiveShipEquipment(def) || !TryMapSlot(def.EquipSlot, out var targetSlot))
            {
                reason = LocalizationCatalog.T(
                    "Apenas equipamentos exclusivos da Nave-Mãe podem ser instalados aqui.",
                    "Only exclusive Mothership equipment can be installed here.");
                return false;
            }

            ItemQuality removedQuality = ItemQuality.Normal;
            bool foundStack = false;
            if (inv.Stacks != null)
            {
                for (int i = 0; i < inv.Stacks.Count; i++)
                {
                    var st = inv.Stacks[i];
                    if (st != null && st.Quantity > 0 && st.ItemId == itemId)
                    {
                        removedQuality = st.Quality;
                        foundStack = true;
                        break;
                    }
                }
            }

            if (!foundStack || !inv.RemoveItem(itemId, 1, removedQuality))
            {
                reason = LocalizationCatalog.T(
                    $"Você não possui {def.Name} no estoque da nave.",
                    $"You do not own {def.Name} in ship storage.");
                return false;
            }

            string prev = loadout.GetEquippedId(targetSlot);
            ItemQuality prevQuality = loadout.GetEquippedQuality(targetSlot);
            if (!string.IsNullOrEmpty(prev))
            {
                if (!inv.AddItem(prev, 1, prevQuality))
                {
                    inv.AddItem(itemId, 1, removedQuality);
                    reason = LocalizationCatalog.T(
                        "Inventário cheio — libere espaço ou peso antes de substituir o módulo.",
                        "Inventory full — free up space or weight before swapping the module.");
                    return false;
                }
            }

            loadout.SetEquippedId(targetSlot, itemId);
            loadout.SetEquippedQuality(targetSlot, removedQuality);

            reason = LocalizationCatalog.T(
                $"{def.Name} instalado em {GetSlotName(targetSlot, false)}!",
                $"{def.Name} installed in {GetSlotName(targetSlot, true)}!");
            return true;
        }

        public static bool Unequip(MothershipLoadoutState loadout, MothershipSlotType slot, InventorySystem inv, out string reason)
        {
            if (loadout == null || inv == null)
            {
                reason = LocalizationCatalog.T("Sistema indisponível.", "System unavailable.");
                return false;
            }

            string prev = loadout.GetEquippedId(slot);
            if (string.IsNullOrEmpty(prev))
            {
                reason = LocalizationCatalog.T("Este slot da Nave-Mãe já está vazio.", "This Mothership slot is already empty.");
                return false;
            }

            ItemQuality prevQuality = loadout.GetEquippedQuality(slot);
            if (!inv.AddItem(prev, 1, prevQuality))
            {
                reason = LocalizationCatalog.T("Inventário cheio — libere espaço antes de remover o módulo.", "Inventory full — free up space before unequipping.");
                return false;
            }

            loadout.SetEquippedId(slot, "");
            loadout.SetEquippedQuality(slot, ItemQuality.Normal);
            var def = ItemCatalog.Get(prev);
            reason = LocalizationCatalog.T(
                $"{def?.Name ?? prev} removido de {GetSlotName(slot, false)}.",
                $"{def?.Name ?? prev} removed from {GetSlotName(slot, true)}.");
            return true;
        }

        public static bool BuyShipModule(string itemId, InventorySystem inv, out string reason)
        {
            if (inv == null)
            {
                reason = LocalizationCatalog.T("Inventário indisponível.", "Inventory unavailable.");
                return false;
            }

            var def = ItemCatalog.Get(itemId);
            if (!IsExclusiveShipEquipment(def))
            {
                reason = LocalizationCatalog.T("Módulo de nave inválido.", "Invalid ship module.");
                return false;
            }

            int price = Math.Max(100, def.BasePrice);
            if (inv.Gold < price)
            {
                reason = LocalizationCatalog.T(
                    $"SOB insuficientes ({price:N0} necessários).",
                    $"Not enough SOB ({price:N0} required).");
                return false;
            }

            if (!inv.AddItem(def.Id, 1))
            {
                reason = LocalizationCatalog.T("Bolsa cheia — libere espaço para receber o módulo.", "Bag full — free up space first.");
                return false;
            }

            inv.Gold -= price;
            reason = LocalizationCatalog.T(
                $"Adquirido {def.Name} (-{price:N0} SOB). Clique em EQUIPAR para instalar na Nave-Mãe!",
                $"Acquired {def.Name} (-{price:N0} SOB). Click EQUIP to install on the Mothership!");
            return true;
        }

        public static string FormatPartBonusSummary(ItemDefinition def, bool english = false)
        {
            if (def == null) return "";
            var parts = new List<string>(6);
            if (def.BonusAtk > 0) parts.Add(english ? $"+{def.BonusAtk} ATK" : $"+{def.BonusAtk} ATQ");
            if (def.BonusDef > 0) parts.Add($"+{def.BonusDef} DEF");
            if (def.BonusMaxHp > 0) parts.Add(english ? $"+{def.BonusMaxHp} Hull" : $"+{def.BonusMaxHp} Casco");
            if (def.ShipShieldBonus > 0f) parts.Add(english ? $"+{def.ShipShieldBonus:0} Shield" : $"+{def.ShipShieldBonus:0} Escudo");
            if (def.ShipWarpSpeedBonus > 0f) parts.Add(english ? $"+{def.ShipWarpSpeedBonus:0} m/s Warp" : $"+{def.ShipWarpSpeedBonus:0} m/s Dobra");
            else if (def.BonusSpeed > 0) parts.Add(english ? $"+{def.BonusSpeed} SPD" : $"+{def.BonusSpeed} VEL");
            if (def.ShipHullRegenPerSec > 0f) parts.Add($"+{def.ShipHullRegenPerSec:0.#} HP/s");
            if (def.ShipEnergyRegenPerSec > 0f) parts.Add($"+{def.ShipEnergyRegenPerSec:0.#} EN/s");
            if (def.ShipMaxEnergyBonus > 0f) parts.Add($"+{def.ShipMaxEnergyBonus:0} EN Máx");
            if (def.BonusCritChance > 0f) parts.Add($"+{(int)Math.Round(def.BonusCritChance * 100f)}% Crít");
            return string.Join(" · ", parts);
        }
    }
}
