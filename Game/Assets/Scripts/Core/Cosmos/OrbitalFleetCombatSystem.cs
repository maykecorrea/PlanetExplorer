using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Cosmos
{
    public enum CombatShipRole
    {
        InfantryFighter = 0,   // Infantaria (Estilo Caça): vence Tanque (Bombardeiro)
        TankBomber = 1,        // Tanque (Estilo Bombardeiro): vence Longo Alcance (Arqueiro)
        LongRangeArtillery = 2 // Longo Alcance (Estilo Arqueiro): vence Infantaria (Caça)
    }

    public enum OrbitalBattlePhase
    {
        None = 0,
        MarshalBriefing = 1, // Marechal configura as naves antes da batalha começar
        Simulating3D = 2,    // Batalha autônoma rolando em tempo real 3D (ou pode pular pro resultado)
        Finished = 3         // Resultado final (Vitória ou Derrota)
    }

    public enum OrbitalVfxKind
    {
        LaserBolt = 0,   // Infantaria / Caça
        HeavyBomb = 1,   // Tanque / Bombardeiro
        RailMissile = 2  // Longo Alcance / Artilharia
    }

    public enum HangarShipLaunchStage
    {
        IgnitingInsideFactory = 0,
        AscendingThroughHatch = 1,
        CruisingToPad = 2,
        VerticalSpaceXLanding = 3,
        DockedOnPad = 4
    }

    [Serializable]
    public class HangarShipInstance
    {
        public string ShipId;
        public string Name;
        public CombatShipRole Role;
        public int UpgradeTier = 1; // 1 = Base, 2 = Veterana (Visual Upgrade), 3 = Elite (Visual Upgrade Max)
        public bool AssignedToMarshalFleet = true;

        // Equipamentos da Nave (Slots próprios)
        public string EquippedWeaponId;
        public string EquippedArmorId;
        public string EquippedModuleId;

        public int BattlesWon;
        public bool IsDestroyed;

        /// <summary>
        /// HP persistente entre batalhas (-1 = casco cheio/novo; >0 = HP exato que sobreviveu na última batalha).
        /// REGRA PERMADEATH: morreu (IsDestroyed == true) perdeu para sempre — sem reviver no Hangar!
        /// </summary>
        public int SurvivingHp = -1;

        public int EffectiveCurrentHp =>
            IsDestroyed ? 0 : (SurvivingHp < 0 ? MaxHp : Math.Min(MaxHp, Math.Max(1, SurvivingHp)));

        /// <summary>
        /// Veterania de Esquadra (Nv. 0 a 3): naves sobreviventes ganham +5% a +15% de eficiência em combate!
        /// </summary>
        public int VeterancyRank => BattlesWon >= 6 ? 3 : BattlesWon >= 3 ? 2 : BattlesWon >= 1 ? 1 : 0;
        public float VeterancyEfficiencyMultiplier => 1.0f + VeterancyRank * 0.05f;

        public const float FullLaunchSequenceDuration = 5.2f;
        public const float LaunchCutoffCompleteTime = 5.8f;

        // Pátio de Pouso do Hangar (crescimento 0.1 -> 0.3 -> 0.7 -> 1.0, saída pela escotilha e pouso vertical SpaceX)
        public int PadSlotIndex = -1;
        public float PadGrowthTimer = LaunchCutoffCompleteTime; // 0..5.2s lançamento/pouso, 5.2..5.8s corte de turbina
        public bool IsVerticalSpaceXLanding = true;

        public int RequiredPadSquares =>
            Role == CombatShipRole.InfantryFighter ? 1 : 3; // Caça=1 quadrado, Pesada=3 quadrados, Longa=3 quadrados

        public HangarShipLaunchStage LaunchStage
        {
            get
            {
                if (PadGrowthTimer < 0.55f) return HangarShipLaunchStage.IgnitingInsideFactory;
                if (PadGrowthTimer < 2.15f) return HangarShipLaunchStage.AscendingThroughHatch;
                if (PadGrowthTimer < 3.45f) return HangarShipLaunchStage.CruisingToPad;
                if (PadGrowthTimer < FullLaunchSequenceDuration) return HangarShipLaunchStage.VerticalSpaceXLanding;
                return HangarShipLaunchStage.DockedOnPad;
            }
        }

        public float CurrentVisualScale
        {
            get
            {
                if (PadGrowthTimer <= 0f) return 0.1f;
                if (PadGrowthTimer < 1f) return 0.1f + (0.3f - 0.1f) * PadGrowthTimer;
                if (PadGrowthTimer < 2f) return 0.3f + (0.7f - 0.3f) * (PadGrowthTimer - 1f);
                if (PadGrowthTimer < 3f) return 0.7f + (1.0f - 0.7f) * (PadGrowthTimer - 2f);
                return 1.0f;
            }
        }

        public bool IsLaunchingFromHatch => PadGrowthTimer < FullLaunchSequenceDuration;

        /// <summary>
        /// 0 = escotilha fechada, 1 = escotilha totalmente aberta enquanto a nave sai voando do teto.
        /// </summary>
        public float HatchOpenAmount
        {
            get
            {
                if (PadGrowthTimer >= 3.15f) return 0f;
                if (PadGrowthTimer < 0.50f) return Smooth01(PadGrowthTimer / 0.50f);
                if (PadGrowthTimer <= 2.30f) return 1f;
                return Smooth01(1f - (PadGrowthTimer - 2.30f) / 0.85f);
            }
        }

        /// <summary>
        /// 0 = dentro/acima da escotilha do prédio, 1 = alinhada exatamente sobre o pad do pátio.
        /// </summary>
        public float PadTransitionProgress
        {
            get
            {
                if (PadGrowthTimer <= 2.00f) return 0f;
                if (PadGrowthTimer >= 3.45f) return 1f;
                return Smooth01((PadGrowthTimer - 2.00f) / 1.45f);
            }
        }

        public float LandingAltitudeY
        {
            get
            {
                if (PadGrowthTimer >= FullLaunchSequenceDuration) return 0f;
                if (PadGrowthTimer < 0.55f)
                {
                    // Dentro do poço de montagem sob a escotilha abrindo
                    float u = Smooth01(PadGrowthTimer / 0.55f);
                    return 0.25f + u * 0.55f;
                }
                if (PadGrowthTimer < 2.15f)
                {
                    // Sobe atravessando a escotilha aberta até altitude segura de voo
                    float up = Smooth01((PadGrowthTimer - 0.55f) / 1.60f);
                    return 0.80f + up * 3.90f; // 0.8 -> 4.7
                }
                if (PadGrowthTimer < 3.45f)
                {
                    // Arco suave de transferência sobre o pátio até alinhar acima do pad
                    float u = (PadGrowthTimer - 2.15f) / 1.30f;
                    float arc = (float)Math.Sin(u * Math.PI) * 0.65f;
                    return 4.70f - u * 0.45f + arc;
                }
                // Descida vertical SpaceX com desaceleração suave no toque
                float d = Math.Max(0f, Math.Min(1f, (PadGrowthTimer - 3.45f) / (FullLaunchSequenceDuration - 3.45f)));
                float eased = 1f - (1f - d) * (1f - d); // desaceleração suave ao tocar o solo
                return (1f - eased) * 4.25f;
            }
        }

        /// <summary>
        /// Potência normalizada da turbina (0 = desligada, 1 = potência nominal, 1.35 = pico retro-frenagem SpaceX).
        /// </summary>
        public float ThrusterThrottle
        {
            get
            {
                if (PadGrowthTimer >= LaunchCutoffCompleteTime) return 0f;
                if (PadGrowthTimer < 0.55f) return 0.45f + Smooth01(PadGrowthTimer / 0.55f) * 0.50f;
                if (PadGrowthTimer < 2.15f) return 1.18f;
                if (PadGrowthTimer < 3.45f) return 0.78f;
                if (PadGrowthTimer < FullLaunchSequenceDuration)
                {
                    float u = (PadGrowthTimer - 3.45f) / (FullLaunchSequenceDuration - 3.45f);
                    // Pico de retro-propulsão SpaceX perto da frenagem final
                    return 1.00f + (float)Math.Sin(u * Math.PI) * 0.35f;
                }
                // Cutoff suave pós-pouso
                float cool = (PadGrowthTimer - FullLaunchSequenceDuration) / (LaunchCutoffCompleteTime - FullLaunchSequenceDuration);
                return Math.Max(0f, 1f - Smooth01(cool));
            }
        }

        /// <summary>
        /// Intensidade do anel de poeira/fumaça no chão do pad (ground effect) durante o pouso vertical SpaceX.
        /// </summary>
        public float GroundWashIntensity
        {
            get
            {
                if (ThrusterThrottle <= 0.05f || PadTransitionProgress < 0.75f) return 0f;
                float alt = LandingAltitudeY;
                if (alt >= 3.2f) return 0f;
                float proximity = 1f - (alt / 3.2f);
                return Math.Max(0f, Math.Min(1f, proximity * ThrusterThrottle));
            }
        }

        private static float Smooth01(float x)
        {
            if (x <= 0f) return 0f;
            if (x >= 1f) return 1f;
            return x * x * (3f - 2f * x);
        }

        public string VisualModelId
        {
            get
            {
                bool upgraded = UpgradeTier >= 2;
                switch (Role)
                {
                    case CombatShipRole.InfantryFighter:
                        return upgraded ? "ship_interceptor_upg" : "ship_interceptor_t1";
                    case CombatShipRole.TankBomber:
                        return upgraded ? "ship_bomber_upg" : "ship_bomber_t1";
                    case CombatShipRole.LongRangeArtillery:
                    default:
                        return upgraded ? "ship_artillery_upg" : "ship_artillery_t1";
                }
            }
        }

        public int MaxHp
        {
            get
            {
                int baseHp = Role == CombatShipRole.TankBomber ? 260 :
                             Role == CombatShipRole.InfantryFighter ? 145 : 120;
                int tierBonus = (UpgradeTier - 1) * (Role == CombatShipRole.TankBomber ? 95 : 55);
                int armBonus = ItemCatalog.Get(EquippedArmorId)?.BonusMaxHp ?? 0;
                return baseHp + tierBonus + armBonus;
            }
        }

        public int AttackPower
        {
            get
            {
                int baseAtk = Role == CombatShipRole.TankBomber ? 30 :
                              Role == CombatShipRole.LongRangeArtillery ? 34 : 26;
                int tierBonus = (UpgradeTier - 1) * 12;
                int wpnBonus = ItemCatalog.Get(EquippedWeaponId)?.BonusAtk ?? 0;
                int modBonus = ItemCatalog.Get(EquippedModuleId)?.BonusAtk ?? 0;
                return baseAtk + tierBonus + wpnBonus + modBonus;
            }
        }

        public int DefensePower
        {
            get
            {
                int baseDef = Role == CombatShipRole.TankBomber ? 18 :
                              Role == CombatShipRole.InfantryFighter ? 10 : 7;
                int tierBonus = (UpgradeTier - 1) * 6;
                int armBonus = ItemCatalog.Get(EquippedArmorId)?.BonusDef ?? 0;
                return baseDef + tierBonus + armBonus;
            }
        }

        public int Speed
        {
            get
            {
                int baseSpd = Role == CombatShipRole.InfantryFighter ? 18 :
                              Role == CombatShipRole.LongRangeArtillery ? 12 : 9;
                int tierBonus = (UpgradeTier - 1) * 2;
                int wpnSpd = ItemCatalog.Get(EquippedWeaponId)?.BonusSpeed ?? 0;
                int modSpd = ItemCatalog.Get(EquippedModuleId)?.BonusSpeed ?? 0;
                return baseSpd + tierBonus + wpnSpd + modSpd;
            }
        }

        public float CritChance
        {
            get
            {
                float baseCrit = Role == CombatShipRole.LongRangeArtillery ? 0.18f :
                                 Role == CombatShipRole.InfantryFighter ? 0.14f : 0.10f;
                float wpnCrit = ItemCatalog.Get(EquippedWeaponId)?.BonusCritChance ?? 0f;
                float modCrit = ItemCatalog.Get(EquippedModuleId)?.BonusCritChance ?? 0f;
                return Math.Min(0.65f, baseCrit + wpnCrit + modCrit);
            }
        }

        public float HitAccuracy
        {
            get
            {
                float baseAcc = Role == CombatShipRole.LongRangeArtillery ? 0.94f : 0.88f;
                float wpnAcc = ItemCatalog.Get(EquippedWeaponId)?.BonusHitChance ?? 0f;
                float modAcc = ItemCatalog.Get(EquippedModuleId)?.BonusHitChance ?? 0f;
                return Math.Min(1.0f, baseAcc + wpnAcc + modAcc);
            }
        }
    }

    [Serializable]
    public class HangarShipOrder
    {
        public string OrderId;
        public CombatShipRole Role;
        public string ShipName;
        public float TotalSeconds;
        public float RemainingSeconds;
    }

    public class OrbitalCombatShipActor
    {
        public string ActorId;
        public string SourceShipId;
        public string Name;
        public bool IsPlayerFleet;
        public bool IsFlagship;
        public bool IsOrbitalBoss;
        public bool IsQuantumSiphon;
        public OrbitalBossPartsState BossParts;
        public CombatShipRole Role;
        public int UpgradeTier;
        public int VeterancyRank;
        public string VisualModelId;
        public int MaxHp;
        public int CurrentHp;
        public int MaxShield;
        public int CurrentShield;
        public int AttackPower;
        public int DefensePower;
        public int Speed;
        public float CritChance;
        public float HitAccuracy;
        public float AttackCooldown;

        // Buffs / Debuffs táticos de combate cósmico
        public float PemDebuffTimer;       // >0: lento + recebe +35% dano do [1] Canhão Solar de ANU!
        public float ShieldDomeTimer;      // >0: protegido pelo [2] Domo de Escudo Quântico (absorve dano e Erupção Solar)
        public float OverdriveTimer;       // >0: sob [4] Sobrecarga dos Motores (+vel/+cadência)
        public float SpecialChargeProgress;// 0..1: brilho crescente no canhão 3D (legível mesmo no Apagão Iônico!)
        public string ActiveSpecialSkillId;
        public string LastCastSkillId;
        public int SpecialSkillCycleIndex;
        public int SpecialSkillsCastCount;
        public string CurrentTargetActorId;

        // Coordenadas 3D para simulação visual da batalha orbital
        public float BaseLineX;
        public float PosX;
        public float PosY;
        public float PosZ;
        public bool IsAlive => CurrentHp > 0;
        public float HpRatio => MaxHp <= 0 ? 0f : Math.Max(0f, Math.Min(1f, (float)CurrentHp / MaxHp));
        public float ShieldRatio => MaxShield <= 0 ? 0f : Math.Max(0f, Math.Min(1f, (float)CurrentShield / MaxShield));
    }

    public class OrbitalShotEvent
    {
        public string AttackerActorId;
        public string TargetActorId;
        public OrbitalVfxKind VfxKind;
        public int Damage;
        public bool Hit;
        public bool IsCritical;
        public bool HasTriangleAdvantage;
        public bool TargetDestroyed;
        public bool IsSolarCannonBeam;
        public bool IsEmpWave;
        public bool IsReflectedMirrorShot;
        public bool IsSpecialSkill;
        public string SkillId;
        public EnemyShipVfxPattern SkillVfxPattern;
    }

    public class OrbitalBattleSimulation
    {
        public const float TacticalSlowMoScale = 0.25f;
        public const float MaxQuantumEnergy = 100f;
        public const float ManualRetreatChargeDuration = 3.0f;
        public const float FlagshipEmergencyJumpHpRatio = 0.20f;

        public string TargetPlanetId;
        public string TargetPlanetName;
        public OrbitalBattlePhase Phase = OrbitalBattlePhase.None;
        public bool PlayerVictory;
        public bool RetreatedManually;
        public bool TriggeredEmergencyJump;
        public int FuelSpent;
        public List<OrbitalCombatShipActor> Actors = new List<OrbitalCombatShipActor>();
        public List<OrbitalShotEvent> RecentShotEvents = new List<OrbitalShotEvent>();
        public List<string> BattleLogs = new List<string>();
        public float ElapsedSeconds;
        public int TotalEnemyShips;
        public int EnemiesDestroyed;
        public int PlayerShipsLost;
        public int BonusQuantumCoresEarned;
        public int TriangleKillsCount;

        // Melhoria 1: Câmera Lenta Tática (Espaço = 0.25x — Visão do Marechal)
        public bool TacticalSlowMoActive { get; private set; }
        public float EffectiveTimeScale => TacticalSlowMoActive ? TacticalSlowMoScale : 1.0f;

        // Melhoria 2 & 3: Formações Pré-Batalha, Posturas (Q/W/E), Energia Quântica e 4 Habilidades ([1..4])
        public OrbitalFleetFormation PlayerFormation { get; private set; } = OrbitalFleetFormation.Spearhead;
        public OrbitalFleetFormation EnemyFormation { get; private set; } = OrbitalFleetFormation.Phalanx;
        public OrbitalFleetPosture CurrentPosture { get; private set; } = OrbitalFleetPosture.Advance;
        public float PostureSwitchCooldown { get; private set; }
        public float QuantumEnergy { get; private set; } = 30f;
        public string ManualFocusTargetActorId { get; private set; } = "";
        public ValeriusMarshalPassive ValeriusPassive { get; } = new ValeriusMarshalPassive();

        // Cooldowns das 4 habilidades ativas da Nave-Mãe
        public float Skill1SolarCannonCd { get; private set; }
        public float Skill2ShieldDomeCd { get; private set; }
        public float Skill3EmpPulseCd { get; private set; }
        public float Skill4OverdriveCd { get; private set; }

        // Retirada Tática Manual (3.0s de carga sem dano estrutural)
        public bool IsChargingManualRetreat { get; private set; }
        public float ManualRetreatTimer { get; private set; }
        public float ManualRetreatProgress01 =>
            !IsChargingManualRetreat ? 0f : Math.Max(0f, Math.Min(1f, ManualRetreatTimer / ManualRetreatChargeDuration));

        // Diretor de Órbita & Eventos Dinâmicos (4 Universais + 2 Planetários)
        public OrbitalEventDirector EventDirector { get; } = new OrbitalEventDirector();
        public bool IsPhaseMirrorCloudActive =>
            EventDirector.CurrentEvent.Stage == OrbitalEventStage.Active &&
            EventDirector.CurrentEvent.Kind == OrbitalDynamicEventKind.PhaseMirrorCloud;
        public bool IsGravityWellBreakingScreen =>
            EventDirector.CurrentEvent.Stage == OrbitalEventStage.Active &&
            EventDirector.CurrentEvent.Kind == OrbitalDynamicEventKind.ErraticGravityWell;
        public bool IsTelemetryBlackoutActive =>
            EventDirector.CurrentEvent.Stage == OrbitalEventStage.Active &&
            EventDirector.CurrentEvent.Kind == OrbitalDynamicEventKind.IonicTelemetryBlackout;
        public bool IsCrystalMistActive =>
            EventDirector.CurrentEvent.Stage == OrbitalEventStage.Active &&
            EventDirector.CurrentEvent.Kind == OrbitalDynamicEventKind.AetherionCrystalMist;

        private readonly Random _rng;
        private int _initialPlayerVanguardCount;
        private int _initialEnemyVanguardCount;
        private PlanetNode _cachedTargetPlanet;
        private IList<HangarShipInstance> _cachedMarshalShips;
        private int _cachedFlagshipStructuralDamagePct;
        private float _currentEnemyDurabilityMult = SpaceEnemyScalingRules.BaseEnemyShipDurabilityMultiplier;

        public OrbitalBattleSimulation(Random rng = null)
        {
            _rng = rng ?? new Random(9012);
        }

        public void ToggleTacticalSlowMo() => TacticalSlowMoActive = !TacticalSlowMoActive;
        public void SetTacticalSlowMo(bool active) => TacticalSlowMoActive = active;

        public OrbitalCombatShipActor PlayerFlagship => Actors.Find(a => a.IsPlayerFleet && a.IsFlagship);
        public OrbitalCombatShipActor EnemyBoss => Actors.Find(a => !a.IsPlayerFleet && a.IsOrbitalBoss && a.IsAlive);
        public OrbitalCombatShipActor ActiveQuantumSiphon => Actors.Find(a => !a.IsPlayerFleet && a.IsQuantumSiphon && a.IsAlive);

        public void SetPlayerFormation(OrbitalFleetFormation formation)
        {
            PlayerFormation = formation;
            if (Phase == OrbitalBattlePhase.MarshalBriefing && _cachedTargetPlanet != null && _cachedMarshalShips != null)
            {
                PrepareBriefing(_cachedTargetPlanet, _cachedMarshalShips, FuelSpent, ValeriusPassive.CommanderRank, _cachedFlagshipStructuralDamagePct);
            }
        }

        public bool TrySetPosture(OrbitalFleetPosture posture, out string reason)
        {
            if (Phase != OrbitalBattlePhase.Simulating3D)
            {
                reason = "Troca de postura disponível durante o combate ativo.";
                return false;
            }
            if (CurrentPosture == posture)
            {
                reason = $"Postura {GetPostureDisplayName(posture)} já está ativa.";
                return false;
            }
            if (PostureSwitchCooldown > 0.05f)
            {
                reason = $"Recarga de postura: aguarde {PostureSwitchCooldown:0.0}s.";
                return false;
            }
            CurrentPosture = posture;
            PostureSwitchCooldown = ValeriusPassive.PostureSwitchCooldownSeconds;
            reason = $"POSTURA ALTERADA: {GetPostureDisplayName(posture)}!";
            BattleLogs.Add($"[MARECHAL] {reason}");
            return true;
        }

        public static string GetPostureDisplayName(OrbitalFleetPosture p)
        {
            switch (p)
            {
                case OrbitalFleetPosture.Advance:
                    return LocalizationCatalog.T("[Q] Avançar (+20% ATK · Nave-Mãe exposta)", "[Q] Advance (+20% ATK · Mothership exposed)");
                case OrbitalFleetPosture.ProtectFlagship:
                    return LocalizationCatalog.T("[W] Proteger Nave-Mãe (+25% Escudo · Artilharia -28% alc.)", "[W] Protect Mothership (+25% Shield · Artillery -28% rng)");
                case OrbitalFleetPosture.Intercept:
                    return LocalizationCatalog.T("[E] Interceptar (+15% Crítico · Ignora Foco manual)", "[E] Intercept (+15% Crit · Ignores manual focus)");
                default: return p.ToString();
            }
        }

        public static string GetFormationDisplayName(OrbitalFleetFormation f)
        {
            switch (f)
            {
                case OrbitalFleetFormation.Spearhead:
                    return LocalizationCatalog.T("LANÇA (+15% ATK)", "SPEAR (+15% ATK)");
                case OrbitalFleetFormation.Phalanx:
                    return LocalizationCatalog.T("MURALHA (+20% DEF/Escudo)", "WALL (+20% DEF/Shield)");
                case OrbitalFleetFormation.Flank:
                    return LocalizationCatalog.T("FLANCO (+12% Crít · Quebra Retaguarda)", "FLANK (+12% Crit · Breaks Rearguard)");
                default: return f.ToString();
            }
        }

        public bool SetFocusTarget(string actorId)
        {
            if (string.IsNullOrWhiteSpace(actorId))
            {
                ManualFocusTargetActorId = "";
                return true;
            }
            var target = Actors.Find(a => !a.IsPlayerFleet && a.IsAlive && string.Equals(a.ActorId, actorId, StringComparison.OrdinalIgnoreCase));
            if (target == null) return false;
            ManualFocusTargetActorId = target.ActorId;
            BattleLogs.Add($"[FOCO DE ALVO] Frota mirando em {target.Name}!");
            return true;
        }

        public bool SetBossPartTarget(OrbitalBossPartKind part)
        {
            var boss = EnemyBoss;
            if (boss?.BossParts == null || !boss.BossParts.HasBossParts) return false;
            boss.BossParts.TargetedPart = part;
            ManualFocusTargetActorId = boss.ActorId;
            BattleLogs.Add($"[BOSS ORBITAL] Foco ajustado para parte: {part}!");
            return true;
        }

        public bool StartManualRetreat(out string reason)
        {
            if (Phase != OrbitalBattlePhase.Simulating3D)
            {
                reason = "Retirada só pode ser iniciada durante o combate.";
                return false;
            }
            if (IsChargingManualRetreat)
            {
                IsChargingManualRetreat = false;
                ManualRetreatTimer = 0f;
                reason = "Retirada Tática cancelada — mantendo combate!";
                BattleLogs.Add($"[MARECHAL] {reason}");
                return true;
            }
            IsChargingManualRetreat = true;
            ManualRetreatTimer = 0f;
            reason = "Carregando Retirada Tática (3,0s — sem dano estrutural na Nave-Mãe)...";
            BattleLogs.Add($"[MARECHAL] {reason}");
            return true;
        }

        public static float GetSkillQuantumCost(OrbitalFlagshipSkillId skill)
        {
            switch (skill)
            {
                case OrbitalFlagshipSkillId.SolarCannonAnu: return 30f;
                case OrbitalFlagshipSkillId.QuantumShieldDome: return 25f;
                case OrbitalFlagshipSkillId.EmpGravityPulse: return 28f;
                case OrbitalFlagshipSkillId.EngineOverdrive: return 22f;
                default: return 25f;
            }
        }

        public float GetSkillCooldownRemaining(OrbitalFlagshipSkillId skill)
        {
            switch (skill)
            {
                case OrbitalFlagshipSkillId.SolarCannonAnu: return Skill1SolarCannonCd;
                case OrbitalFlagshipSkillId.QuantumShieldDome: return Skill2ShieldDomeCd;
                case OrbitalFlagshipSkillId.EmpGravityPulse: return Skill3EmpPulseCd;
                case OrbitalFlagshipSkillId.EngineOverdrive: return Skill4OverdriveCd;
                default: return 0f;
            }
        }

        public bool TryActivateSkill(OrbitalFlagshipSkillId skill, out string reason)
        {
            if (Phase != OrbitalBattlePhase.Simulating3D)
            {
                reason = "Habilidades da Nave-Mãe só funcionam durante o combate!";
                return false;
            }
            var flagship = PlayerFlagship;
            if (flagship == null || !flagship.IsAlive)
            {
                reason = "Nave-Mãe indisponível!";
                return false;
            }

            float cd = GetSkillCooldownRemaining(skill);
            if (cd > 0.05f)
            {
                reason = $"Habilidade em recarga ({cd:0.0}s).";
                return false;
            }

            float cost = GetSkillQuantumCost(skill);
            if (QuantumEnergy < cost)
            {
                reason = $"Energia Quântica insuficiente ({QuantumEnergy:0}/{cost:0}).";
                return false;
            }

            // Pré-valida alvo e habilidade ANTES de descontar Energia Quântica,
            // disparar Sifão Quântico ou iniciar cooldowns.
            OrbitalCombatShipActor solarTarget = null;
            switch (skill)
            {
                case OrbitalFlagshipSkillId.SolarCannonAnu:
                    solarTarget = ResolveManualOrPriorityEnemy();
                    if (solarTarget == null)
                    {
                        reason = "Nenhum alvo inimigo vivo para o Canhão Solar!";
                        return false;
                    }
                    break;

                case OrbitalFlagshipSkillId.QuantumShieldDome:
                case OrbitalFlagshipSkillId.EngineOverdrive:
                    break;

                case OrbitalFlagshipSkillId.EmpGravityPulse:
                    if (!IsPhaseMirrorCloudActive && !Actors.Exists(a => !a.IsPlayerFleet && a.IsAlive))
                    {
                        reason = "Nenhum alvo inimigo vivo para o Pulso PEM!";
                        return false;
                    }
                    break;

                default:
                    reason = "Habilidade desconhecida.";
                    return false;
            }

            QuantumEnergy = Math.Max(0f, QuantumEnergy - cost);

            // EVENTO DINÂMICO: SIFÃO QUÂNTICO (PARASITA ORBITAL)
            // Se estiver vivo quando o jogador ativar qualquer habilidade [1..4], absorve metade da Energia Quântica e converte em escudo inimigo!
            var siphon = ActiveQuantumSiphon;
            if (siphon != null)
            {
                float stolen = QuantumEnergy * 0.50f;
                QuantumEnergy = Math.Max(0f, QuantumEnergy - stolen);
                int shieldGrant = Math.Max(25, (int)Math.Round((cost * 0.5f + stolen) * 2.2f));
                foreach (var e in Actors)
                {
                    if (!e.IsPlayerFleet && e.IsAlive && !e.IsQuantumSiphon)
                        e.CurrentShield = Math.Min(Math.Max(e.MaxShield, shieldGrant), e.CurrentShield + shieldGrant);
                }
                BattleLogs.Add($"[SIFÃO QUÂNTICO!] O parasita drenou {stolen:0} de Energia Quântica e converteu em +{shieldGrant} de Escudo para a frota inimiga! Destrua o Sifão primeiro!");
            }

            switch (skill)
            {
                case OrbitalFlagshipSkillId.SolarCannonAnu:
                    Skill1SolarCannonCd = 7.0f;
                    return ExecuteSolarCannonSkill(flagship, solarTarget, out reason);

                case OrbitalFlagshipSkillId.QuantumShieldDome:
                    Skill2ShieldDomeCd = 11.0f;
                    return ExecuteQuantumShieldDomeSkill(flagship, out reason);

                case OrbitalFlagshipSkillId.EmpGravityPulse:
                    Skill3EmpPulseCd = 10.0f;
                    return ExecuteEmpGravityPulseSkill(flagship, out reason);

                case OrbitalFlagshipSkillId.EngineOverdrive:
                    Skill4OverdriveCd = 12.0f;
                    return ExecuteEngineOverdriveSkill(out reason);

                default:
                    reason = "Habilidade desconhecida.";
                    return false;
            }
        }

        private bool ExecuteSolarCannonSkill(OrbitalCombatShipActor flagship, OrbitalCombatShipActor target, out string reason)
        {
            if (target == null || !target.IsAlive)
                target = ResolveManualOrPriorityEnemy();
            if (target == null)
            {
                reason = "Nenhum alvo inimigo vivo para o Canhão Solar!";
                return false;
            }

            float baseDmg = 135f + ValeriusPassive.CommanderRank * 22f;
            bool comboPem = target.PemDebuffTimer > 0f || target.CurrentShield <= 0;
            if (comboPem) baseDmg *= 1.35f; // +35% COMBO vs PEM ou escudo rompido!
            if (IsCrystalMistActive) baseDmg *= 1.35f; // +35% Névoa Cristalina de Aetherion!

            int finalDmg = Math.Max(40, (int)Math.Round(baseDmg));

            // EVENTO DINÂMICO: NUVEM DE ESPELHO DE FASE -> Reflete 120% do Canhão Solar contra sua Nave-Mãe!
            if (IsPhaseMirrorCloudActive && !target.IsQuantumSiphon)
            {
                bool flagshipInvulnerable = flagship.IsPlayerFleet && InvulnerabilityGuard.IsInvulnerable;
                int reflected = flagshipInvulnerable ? 0 : (int)Math.Round(finalDmg * 1.20f);
                if (!flagshipInvulnerable && (CurrentPosture == OrbitalFleetPosture.ProtectFlagship || flagship.ShieldDomeTimer > 0f))
                    reflected = (int)Math.Round(reflected * 0.55f);
                if (!flagshipInvulnerable)
                    ApplyDamageToActor(flagship, reflected, isEnergyDamage: true, bypassShield: false, out _);
                RecentShotEvents.Add(new OrbitalShotEvent
                {
                    AttackerActorId = target.ActorId,
                    TargetActorId = flagship.ActorId,
                    VfxKind = OrbitalVfxKind.RailMissile,
                    Damage = reflected,
                    Hit = !flagshipInvulnerable,
                    IsSolarCannonBeam = true,
                    IsReflectedMirrorShot = true
                });
                reason = flagshipInvulnerable
                    ? "ESPELHO DE FASE! O Canhão Solar refletiu, mas sua Nave-Mãe está invulnerável (0 de dano)!"
                    : $"ESPELHO DE FASE! O Canhão Solar de ANU refletiu {reflected} de dano (120%) contra sua Nave-Mãe! Quebre a nuvem com [3] PEM primeiro!";
                BattleLogs.Add($"[ALERTA] {reason}");
                CheckEndCondition();
                return true;
            }

            ApplyDamageToActor(target, finalDmg, isEnergyDamage: true, bypassShield: false, out bool destroyed);
            RecentShotEvents.Add(new OrbitalShotEvent
            {
                AttackerActorId = flagship.ActorId,
                TargetActorId = target.ActorId,
                VfxKind = OrbitalVfxKind.RailMissile,
                Damage = finalDmg,
                Hit = true,
                IsCritical = comboPem,
                IsSolarCannonBeam = true,
                TargetDestroyed = destroyed
            });

            if (destroyed) OnEnemyActorDestroyed(target, triangleAdvantage: false);
            reason = comboPem
                ? $"[1] CANHÃO SOLAR DE ANU (COMBO +35%!) atingiu {target.Name} por {finalDmg} de dano!"
                : $"[1] CANHÃO SOLAR DE ANU atingiu {target.Name} por {finalDmg} de dano!";
            BattleLogs.Add($"[NAVE-MÃE] {reason}");
            CheckEndCondition();
            return true;
        }

        private bool ExecuteQuantumShieldDomeSkill(OrbitalCombatShipActor flagship, out string reason)
        {
            flagship.ShieldDomeTimer = 4.8f;
            flagship.CurrentShield = Math.Min(flagship.MaxShield, flagship.CurrentShield + (int)(flagship.MaxShield * 0.45f));

            // Protege também as 2 esquadras aliadas mais feridas (ideal para salvar Veteranas!)
            var woundedAllies = Actors.FindAll(a => a.IsPlayerFleet && a.IsAlive && !a.IsFlagship);
            woundedAllies.Sort((a, b) => a.HpRatio.CompareTo(b.HpRatio));
            int protectedCount = 0;
            for (int i = 0; i < Math.Min(2, woundedAllies.Count); i++)
            {
                woundedAllies[i].ShieldDomeTimer = 4.8f;
                woundedAllies[i].CurrentShield = Math.Min(Math.Max(60, woundedAllies[i].MaxShield), woundedAllies[i].CurrentShield + 55);
                protectedCount++;
            }

            reason = $"[2] DOMO DE ESCUDO QUÂNTICO ativo por 4,8s na Nave-Mãe + {protectedCount} esquadra(s) mais ferida(s)!";
            BattleLogs.Add($"[NAVE-MÃE] {reason}");
            return true;
        }

        private bool ExecuteEmpGravityPulseSkill(OrbitalCombatShipActor flagship, out string reason)
        {
            int affected = 0;
            bool interruptedSpecial = false;
            bool shatteredMirror = false;

            if (IsPhaseMirrorCloudActive)
            {
                EventDirector.EndCurrentEvent(resolvedEarly: true, _rng);
                shatteredMirror = true;
            }

            foreach (var e in Actors)
            {
                if (e.IsPlayerFleet || !e.IsAlive) continue;
                e.PemDebuffTimer = 5.5f;
                e.CurrentShield = Math.Max(0, e.CurrentShield - Math.Max(45, (int)(e.MaxShield * 0.55f)));
                if (e.SpecialChargeProgress > 0.15f)
                {
                    e.SpecialChargeProgress = 0f;
                    e.ActiveSpecialSkillId = null;
                    interruptedSpecial = true;
                }
                affected++;
                RecentShotEvents.Add(new OrbitalShotEvent
                {
                    AttackerActorId = flagship.ActorId,
                    TargetActorId = e.ActorId,
                    VfxKind = OrbitalVfxKind.LaserBolt,
                    Damage = 20,
                    Hit = true,
                    IsEmpWave = true
                });
            }

            string extra = (shatteredMirror ? " Nuvem de Espelho de Fase ESTILHAÇADA!" : "") +
                           (interruptedSpecial ? " Especial inimigo INTERROMPIDO!" : "");
            reason = $"[3] PULSO PEM atingiu {affected} alvo(s) (escudos drenados · +35% dano p/ Canhão Solar)!{extra}";
            BattleLogs.Add($"[NAVE-MÃE] {reason}");
            return true;
        }

        private bool ExecuteEngineOverdriveSkill(out string reason)
        {
            bool escapedGravityWell = false;
            if (IsGravityWellBreakingScreen)
            {
                EventDirector.EndCurrentEvent(resolvedEarly: true, _rng);
                escapedGravityWell = true;
            }

            foreach (var a in Actors)
            {
                if (!a.IsPlayerFleet || !a.IsAlive) continue;
                a.OverdriveTimer = 6.0f;
                if (escapedGravityWell && a.Role == CombatShipRole.LongRangeArtillery && !a.IsFlagship)
                    a.PosX = a.BaseLineX; // arranca a Artilharia de volta para a Retaguarda segura!
            }

            reason = escapedGravityWell
                ? "[4] SOBRECARGA DOS MOTORES arrancou sua Artilharia do Poço Gravitacional e turbinou a frota (+35% Vel / +28% Cadência)!"
                : "[4] SOBRECARGA DOS MOTORES ativa por 6,0s (+35% Velocidade e +28% Cadência da frota)!";
            BattleLogs.Add($"[NAVE-MÃE] {reason}");
            return true;
        }

        /// <summary>
        /// Regra Física de Cobertura das 3 Linhas:
        /// Enquanto a Vanguarda (Caças) tiver >30% de efetivo vivo (e sem Poço Gravitacional quebrando a linha),
        /// inimigos NÃO podem focar a Retaguarda (Artilharia) — exceto se usarem a formação FLANCO!
        /// </summary>
        public bool IsRearguardProtected(bool forPlayerFleet, OrbitalFleetFormation attackerFormation)
        {
            if (attackerFormation == OrbitalFleetFormation.Flank)
                return false; // Formação Flanco quebra a cobertura física da Vanguarda!

            if (forPlayerFleet && IsGravityWellBreakingScreen)
                return false; // Poço Gravitacional puxou a Artilharia pra frente!

            int initialVanguard = forPlayerFleet ? _initialPlayerVanguardCount : _initialEnemyVanguardCount;
            if (initialVanguard <= 0) return false;

            int aliveVanguard = 0;
            foreach (var a in Actors)
            {
                if (a.IsAlive && a.IsPlayerFleet == forPlayerFleet && !a.IsFlagship && !a.IsQuantumSiphon && a.Role == CombatShipRole.InfantryFighter)
                    aliveVanguard++;
            }

            return ((float)aliveVanguard / initialVanguard) > 0.30f;
        }

        private OrbitalCombatShipActor ResolveManualOrPriorityEnemy()
        {
            if (!string.IsNullOrEmpty(ManualFocusTargetActorId))
            {
                var manual = Actors.Find(a => !a.IsPlayerFleet && a.IsAlive && string.Equals(a.ActorId, ManualFocusTargetActorId, StringComparison.OrdinalIgnoreCase));
                if (manual != null) return manual;
            }
            return Actors.Find(a => !a.IsPlayerFleet && a.IsAlive && a.IsOrbitalBoss)
                ?? Actors.Find(a => !a.IsPlayerFleet && a.IsAlive && !a.IsQuantumSiphon)
                ?? Actors.Find(a => !a.IsPlayerFleet && a.IsAlive);
        }

        /// <summary>
        /// Regra do Triângulo Tático de Naves:
        /// Infantaria (Caça) > Tanque (Bombardeiro) > Longo Alcance (Arqueiro) > Infantaria (Caça).
        /// </summary>
        public static float GetRoleTriangleMultiplier(CombatShipRole attacker, CombatShipRole defender)
        {
            if (attacker == CombatShipRole.InfantryFighter && defender == CombatShipRole.TankBomber)
                return 1.65f;
            if (attacker == CombatShipRole.TankBomber && defender == CombatShipRole.LongRangeArtillery)
                return 1.65f;
            if (attacker == CombatShipRole.LongRangeArtillery && defender == CombatShipRole.InfantryFighter)
                return 1.65f;

            // Desvantagem oposta
            if (defender == CombatShipRole.InfantryFighter && attacker == CombatShipRole.TankBomber)
                return 0.65f;
            if (defender == CombatShipRole.TankBomber && attacker == CombatShipRole.LongRangeArtillery)
                return 0.65f;
            if (defender == CombatShipRole.LongRangeArtillery && attacker == CombatShipRole.InfantryFighter)
                return 0.65f;

            return 1.0f;
        }

        public static string GetRoleDisplayName(CombatShipRole role)
        {
            switch (role)
            {
                case CombatShipRole.InfantryFighter: return LocalizationCatalog.T("Caça (Infantaria)", "Fighter (Interceptor)");
                case CombatShipRole.TankBomber: return LocalizationCatalog.T("Bombardeiro (Tanque)", "Bomber (Tank)");
                case CombatShipRole.LongRangeArtillery: return LocalizationCatalog.T("Artilharia (Longo Alcance)", "Artillery (Long Range)");
                default: return role.ToString();
            }
        }

        public void PrepareBriefing(
            PlanetNode targetPlanet,
            IList<HangarShipInstance> marshalShips,
            int fuelSpent,
            int valeriusCommanderRank = 1,
            int flagshipStructuralDamagePct = 0)
        {
            _cachedTargetPlanet = targetPlanet;
            _cachedMarshalShips = marshalShips;
            _cachedFlagshipStructuralDamagePct = Math.Max(0, Math.Min(80, flagshipStructuralDamagePct));

            TargetPlanetId = targetPlanet.PlanetId;
            TargetPlanetName = targetPlanet.Name;
            FuelSpent = fuelSpent;
            Phase = OrbitalBattlePhase.MarshalBriefing;
            PlayerVictory = false;
            RetreatedManually = false;
            TriggeredEmergencyJump = false;
            TacticalSlowMoActive = false;
            ElapsedSeconds = 0f;
            EnemiesDestroyed = 0;
            PlayerShipsLost = 0;
            BonusQuantumCoresEarned = 0;
            TriangleKillsCount = 0;
            IsChargingManualRetreat = false;
            ManualRetreatTimer = 0f;
            ManualFocusTargetActorId = "";
            CurrentPosture = OrbitalFleetPosture.Advance;
            PostureSwitchCooldown = 0f;
            Skill1SolarCannonCd = 0f;
            Skill2ShieldDomeCd = 0f;
            Skill3EmpPulseCd = 0f;
            Skill4OverdriveCd = 0f;

            ValeriusPassive.CommanderRank = Math.Max(1, Math.Min(5, valeriusCommanderRank));
            QuantumEnergy = Math.Min(MaxQuantumEnergy, 25f + ValeriusPassive.StartingQuantumEnergyBonus);

            Actors.Clear();
            RecentShotEvents.Clear();
            BattleLogs.Clear();

            // Formação inimiga determinada pela facção / perigo do planeta (visível no Radar da Ponte!)
            EnemyFormation = targetPlanet.DangerLevel >= 3 ? OrbitalFleetFormation.Flank
                           : targetPlanet.DangerLevel == 2 ? OrbitalFleetFormation.Phalanx
                           : OrbitalFleetFormation.Spearhead;

            float pAtkMult = PlayerFormation == OrbitalFleetFormation.Spearhead ? 1.15f : 1.0f;
            float pDefMult = PlayerFormation == OrbitalFleetFormation.Phalanx ? 1.20f : 1.0f;
            float pShieldMult = PlayerFormation == OrbitalFleetFormation.Phalanx ? 1.20f : 1.0f;
            float pCritAdd = PlayerFormation == OrbitalFleetFormation.Flank ? 0.12f : 0.0f;
            float pSpdMult = PlayerFormation == OrbitalFleetFormation.Flank ? 1.18f : 1.0f;

            // 1. Nau-Capitânia (Nave-Mãe Gota d'Água) na retaguarda da sua formação (-14.0 X)
            int flagshipMaxHp = 520 + ValeriusPassive.CommanderRank * 55;
            int flagshipStartHp = Math.Max((int)(flagshipMaxHp * 0.35f),
                (int)Math.Round(flagshipMaxHp * (1f - _cachedFlagshipStructuralDamagePct / 100f)));
            int flagshipMaxShield = (int)Math.Round((220 + ValeriusPassive.CommanderRank * 25) * pShieldMult);
            Actors.Add(new OrbitalCombatShipActor
            {
                ActorId = "p_flagship_mothership",
                SourceShipId = null,
                Name = "Nave-Mãe (Capitânia de ANU)",
                IsPlayerFleet = true,
                IsFlagship = true,
                Role = CombatShipRole.TankBomber,
                UpgradeTier = 3,
                VisualModelId = "mothership_droplet_flight",
                MaxHp = flagshipMaxHp,
                CurrentHp = flagshipStartHp,
                MaxShield = flagshipMaxShield,
                CurrentShield = flagshipMaxShield,
                AttackPower = (int)Math.Round(36 * pAtkMult),
                DefensePower = (int)Math.Round(24 * pDefMult),
                Speed = 8,
                CritChance = 0.12f + pCritAdd,
                HitAccuracy = 0.94f,
                AttackCooldown = 1.4f,
                BaseLineX = -14.0f,
                PosX = -14.0f,
                PosY = 0.4f,
                PosZ = 0f
            });

            // 2. Posiciona esquadrão configurado pelo Marechal à esquerda (-X), preservando HP SOBREVIVENTE & Veterania!
            int playerSquadCount = 0;
            foreach (var ship in marshalShips)
            {
                if (ship == null || ship.IsDestroyed || !ship.AssignedToMarshalFleet) continue;
                playerSquadCount++;
            }

            int pIdx = 0;
            _initialPlayerVanguardCount = 0;
            foreach (var ship in marshalShips)
            {
                if (ship == null || ship.IsDestroyed || !ship.AssignedToMarshalFleet) continue;
                float vetMult = ship.VeterancyEfficiencyMultiplier;
                if (ship.Role == CombatShipRole.InfantryFighter) _initialPlayerVanguardCount++;

                float laneZ = (pIdx - (playerSquadCount - 1) * 0.5f) * 3.2f;
                float xBase = ship.Role == CombatShipRole.InfantryFighter ? -5.5f :
                              ship.Role == CombatShipRole.TankBomber ? -8.0f : -11.0f;
                int shipMaxHp = ship.MaxHp;
                int startHp = ship.EffectiveCurrentHp; // HP exato que sobreviveu!
                int shipShield = (int)Math.Round((ship.Role == CombatShipRole.TankBomber ? 95 : 55) * pShieldMult * vetMult);

                Actors.Add(new OrbitalCombatShipActor
                {
                    ActorId = $"p_{ship.ShipId}",
                    SourceShipId = ship.ShipId,
                    Name = ship.VeterancyRank > 0 ? $"{ship.Name} ★{ship.VeterancyRank}" : ship.Name,
                    IsPlayerFleet = true,
                    Role = ship.Role,
                    UpgradeTier = ship.UpgradeTier,
                    VeterancyRank = ship.VeterancyRank,
                    VisualModelId = ship.VisualModelId,
                    MaxHp = shipMaxHp,
                    CurrentHp = startHp,
                    MaxShield = shipShield,
                    CurrentShield = shipShield,
                    AttackPower = (int)Math.Round(ship.AttackPower * pAtkMult * vetMult),
                    DefensePower = (int)Math.Round(ship.DefensePower * pDefMult * vetMult),
                    Speed = (int)Math.Round(ship.Speed * pSpdMult * vetMult),
                    CritChance = Math.Min(0.75f, ship.CritChance + pCritAdd),
                    HitAccuracy = ship.HitAccuracy,
                    AttackCooldown = 0.6f + pIdx * 0.25f,
                    BaseLineX = xBase,
                    PosX = xBase,
                    PosY = (pIdx % 2 == 0 ? 0.6f : -0.5f),
                    PosZ = laneZ
                });
                pIdx++;
            }

            // 3. Gera frota defensora do planeta colonizado à direita (+X) conforme raridade/perigo
            int enemyCount = targetPlanet.Rarity == PlanetRarity.Legendary ? 5 :
                             targetPlanet.Rarity == PlanetRarity.Rare ? 3 : 2;
            int enemyTier = targetPlanet.Rarity == PlanetRarity.Legendary ? 3 :
                            targetPlanet.Rarity == PlanetRarity.Rare ? 2 : 1;
            bool spawnBoss = targetPlanet.Rarity == PlanetRarity.Rare ||
                             targetPlanet.Rarity == PlanetRarity.Legendary ||
                             targetPlanet.DangerLevel >= 2;

            TotalEnemyShips = enemyCount + (spawnBoss ? 1 : 0);
            _initialEnemyVanguardCount = 0;

            float eAtkMult = EnemyFormation == OrbitalFleetFormation.Spearhead ? 1.12f : 1.0f;
            float eDefMult = EnemyFormation == OrbitalFleetFormation.Phalanx ? 1.18f : 1.0f;
            float enemyHpMult = SpaceEnemyScalingRules.EvaluateOrbitalEnemyDurabilityMultiplier(enemyTier, targetPlanet.DangerLevel);
            _currentEnemyDurabilityMult = enemyHpMult;

            CombatShipRole[] enemyRoles = { CombatShipRole.InfantryFighter, CombatShipRole.TankBomber, CombatShipRole.LongRangeArtillery };
            for (int i = 0; i < enemyCount; i++)
            {
                var role = enemyRoles[(i + targetPlanet.DangerLevel) % enemyRoles.Length];
                if (role == CombatShipRole.InfantryFighter) _initialEnemyVanguardCount++;

                var template = new HangarShipInstance
                {
                    ShipId = $"enemy_tpl_{i}",
                    Name = $"{targetPlanet.ControllingFaction} {GetRoleDisplayName(role)} #{i + 1}",
                    Role = role,
                    UpgradeTier = enemyTier
                };
                float laneZ = (i - (enemyCount - 1) * 0.5f) * 3.0f;
                float xBase = role == CombatShipRole.InfantryFighter ? 5.5f :
                              role == CombatShipRole.TankBomber ? 8.0f : 11.0f;
                int eHp = Math.Max(1, (int)Math.Round(template.MaxHp * enemyHpMult));
                int eShield = Math.Max(0, (int)Math.Round((role == CombatShipRole.TankBomber ? 70 * enemyTier : 40 * enemyTier) * enemyHpMult));
                Actors.Add(new OrbitalCombatShipActor
                {
                    ActorId = $"e_{i + 1}",
                    SourceShipId = null,
                    Name = template.Name,
                    IsPlayerFleet = false,
                    Role = role,
                    UpgradeTier = enemyTier,
                    VisualModelId = role == CombatShipRole.InfantryFighter ? "Enemies/enemy_void_interceptor"
                                  : role == CombatShipRole.TankBomber ? "Enemies/enemy_archon_cruiser"
                                  : template.VisualModelId,
                    MaxHp = eHp,
                    CurrentHp = eHp,
                    MaxShield = eShield,
                    CurrentShield = eShield,
                    AttackPower = (int)Math.Round(template.AttackPower * eAtkMult),
                    DefensePower = (int)Math.Round(template.DefensePower * eDefMult),
                    Speed = template.Speed,
                    CritChance = template.CritChance,
                    HitAccuracy = template.HitAccuracy,
                    AttackCooldown = 0.9f + i * 0.25f,
                    BaseLineX = xBase,
                    PosX = xBase,
                    PosY = (i % 2 == 0 ? -0.4f : 0.7f),
                    PosZ = laneZ
                });
            }

            // Boss Orbital com 3 Partes Destrutíveis (Gerador de Escudo, Torretas, Núcleo)
            if (spawnBoss)
            {
                int bossHp = Math.Max(1, (int)Math.Round((340 + enemyTier * 160) * enemyHpMult));
                int bossShield = Math.Max(0, (int)Math.Round((150 + enemyTier * 65) * enemyHpMult));
                var bossParts = new OrbitalBossPartsState();
                bossParts.InitializeForTier(bossHp);
                Actors.Add(new OrbitalCombatShipActor
                {
                    ActorId = "e_orbital_boss",
                    SourceShipId = null,
                    Name = $"Nau-Capitânia {targetPlanet.ControllingFaction} (BOSS ORBITAL)",
                    IsPlayerFleet = false,
                    IsOrbitalBoss = true,
                    BossParts = bossParts,
                    Role = CombatShipRole.TankBomber,
                    UpgradeTier = enemyTier,
                    VisualModelId = "Enemies/enemy_leviathan_dreadnought",
                    MaxHp = bossHp,
                    CurrentHp = bossHp,
                    MaxShield = bossShield,
                    CurrentShield = bossShield,
                    AttackPower = 34 + enemyTier * 10,
                    DefensePower = 18 + enemyTier * 5,
                    Speed = 8,
                    CritChance = 0.14f,
                    HitAccuracy = 0.92f,
                    AttackCooldown = 1.6f,
                    BaseLineX = 13.5f,
                    PosX = 13.5f,
                    PosY = 0.8f,
                    PosZ = 0f
                });
            }

            EventDirector.ConfigureForBattle(targetPlanet, spawnBoss, _rng);
            BattleLogs.Add($"MARECHAL VALERIUS KORR: Radar de {targetPlanet.Name} pronto ({pIdx} esquadras + Nave-Mãe vs {TotalEnemyShips} hostis em formação {GetFormationDisplayName(EnemyFormation)}). {ValeriusPassive.SummaryText}");
        }

        public bool StartSimulation()
        {
            if (Phase != OrbitalBattlePhase.MarshalBriefing) return false;
            bool hasPlayer = Actors.Exists(a => a.IsPlayerFleet && !a.IsFlagship && a.IsAlive);
            if (!hasPlayer)
            {
                Phase = OrbitalBattlePhase.Finished;
                PlayerVictory = false;
                BattleLogs.Add("Nenhuma nave configurada pelo Marechal! Derrota orbital imediata.");
                return true;
            }
            Phase = OrbitalBattlePhase.Simulating3D;
            BattleLogs.Add("Combate Cósmico Tático iniciado! [ESPAÇO] Câmera Lenta 0.25x · [Q/W/E] Posturas · [1–4] Habilidades da Nave-Mãe!");
            return true;
        }

        public void Tick(float deltaSeconds)
        {
            if (Phase != OrbitalBattlePhase.Simulating3D || !(deltaSeconds > 0f)) return;

            // Melhoria 1: Câmera Lenta Tática (0.25x) mantém a cena viva, nunca congelada!
            float scaledDt = deltaSeconds * EffectiveTimeScale;
            ElapsedSeconds += scaledDt;
            RecentShotEvents.Clear();

            // Cooldowns & Energia Quântica passiva baixa (principal ganho vem do mérito no Triângulo!)
            if (PostureSwitchCooldown > 0f) PostureSwitchCooldown = Math.Max(0f, PostureSwitchCooldown - scaledDt);
            if (Skill1SolarCannonCd > 0f) Skill1SolarCannonCd = Math.Max(0f, Skill1SolarCannonCd - scaledDt);
            if (Skill2ShieldDomeCd > 0f) Skill2ShieldDomeCd = Math.Max(0f, Skill2ShieldDomeCd - scaledDt);
            if (Skill3EmpPulseCd > 0f) Skill3EmpPulseCd = Math.Max(0f, Skill3EmpPulseCd - scaledDt);
            if (Skill4OverdriveCd > 0f) Skill4OverdriveCd = Math.Max(0f, Skill4OverdriveCd - scaledDt);
            QuantumEnergy = Math.Min(MaxQuantumEnergy, QuantumEnergy + 2.2f * scaledDt);

            // Retirada Tática Manual (3.0s de carga sem penalidade estrutural)
            if (IsChargingManualRetreat)
            {
                ManualRetreatTimer += scaledDt;
                if (ManualRetreatTimer >= ManualRetreatChargeDuration)
                {
                    RetreatedManually = true;
                    PlayerVictory = false;
                    Phase = OrbitalBattlePhase.Finished;
                    BattleLogs.Add("RETIRADA TÁTICA CONCLUÍDA! Nave-Mãe e esquadras sobreviventes saltaram em segurança sem dano estrutural.");
                    return;
                }
            }

            // Diretor de Órbita (Eventos dinâmicos com telegrafia obrigatória de 3,5s)
            StepOrbitEventDirector(scaledDt);
            if (Phase == OrbitalBattlePhase.Finished) return;

            // Atualiza buffs/debuffs, carga especial e combate de cada nave
            foreach (var actor in Actors)
            {
                if (!actor.IsAlive) continue;

                if (actor.PemDebuffTimer > 0f) actor.PemDebuffTimer = Math.Max(0f, actor.PemDebuffTimer - scaledDt);
                if (actor.ShieldDomeTimer > 0f) actor.ShieldDomeTimer = Math.Max(0f, actor.ShieldDomeTimer - scaledDt);
                if (actor.OverdriveTimer > 0f) actor.OverdriveTimer = Math.Max(0f, actor.OverdriveTimer - scaledDt);

                // Sifão Quântico orbita passivamente (pune skills [1..4] e carrega suas skills próprias do catálogo!)
                if (actor.IsQuantumSiphon)
                {
                    actor.PosY = 1.6f + (float)Math.Sin(ElapsedSeconds * 2.4f) * 0.5f;
                    actor.PosZ = EventDirector.CurrentEvent.WorldZ + (float)Math.Cos(ElapsedSeconds * 1.6f) * 2.2f;
                    StepEnemySpecialCharge(actor, scaledDt, preferredTarget: null);
                    if (Phase == OrbitalBattlePhase.Finished) return;
                    continue;
                }

                // Boss Orbital regenera escudo enquanto Gerador de Escudo estiver vivo
                if (actor.IsOrbitalBoss && actor.BossParts != null &&
                    actor.BossParts.IsShieldGenAlive && actor.PemDebuffTimer <= 0f)
                {
                    actor.CurrentShield = Math.Min(actor.MaxShield, actor.CurrentShield + (int)Math.Ceiling(6f * scaledDt));
                }

                // Poço Gravitacional Errático puxa fisicamente a Artilharia aliada para o meio da briga!
                if (IsGravityWellBreakingScreen && actor.IsPlayerFleet && !actor.IsFlagship && actor.Role == CombatShipRole.LongRangeArtillery)
                {
                    float pullTargetX = -2.2f;
                    actor.PosX += (pullTargetX - actor.PosX) * Math.Min(1f, scaledDt * 1.6f);
                }

                var target = PickTargetFor(actor);
                actor.CurrentTargetActorId = target != null ? target.ActorId : "";
                if (!actor.IsPlayerFleet)
                {
                    StepEnemySpecialCharge(actor, scaledDt, target);
                    if (Phase == OrbitalBattlePhase.Finished) return;
                }
                if (target == null) continue;

                float speedMult = (actor.OverdriveTimer > 0f ? 1.35f : 1.0f) * (actor.PemDebuffTimer > 0f ? 0.65f : 1.0f);
                if (!actor.IsFlagship && !actor.IsOrbitalBoss)
                {
                    float preferredDist = actor.Role == CombatShipRole.InfantryFighter ? 3.5f :
                                          actor.Role == CombatShipRole.TankBomber ? 5.2f : 9.0f;
                    if (actor.IsPlayerFleet && CurrentPosture == OrbitalFleetPosture.Advance)
                        preferredDist *= 0.80f;
                    else if (actor.IsPlayerFleet && CurrentPosture == OrbitalFleetPosture.ProtectFlagship && actor.Role == CombatShipRole.LongRangeArtillery)
                        preferredDist *= 0.72f; // Trade-off de [W]: Artilharia perde alcance efetivo!

                    float dx = target.PosX - actor.PosX;
                    float dz = target.PosZ - actor.PosZ;
                    float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                    if (dist > preferredDist && dist > 0.01f)
                    {
                        float moveStep = (actor.Speed * 0.16f * speedMult) * scaledDt;
                        actor.PosX += (dx / dist) * moveStep;
                        actor.PosZ += (dz / dist) * moveStep;
                    }
                    else
                    {
                        float strafe = actor.IsPlayerFleet ? 0.55f : -0.55f;
                        actor.PosY = (float)Math.Sin(ElapsedSeconds * 2.1f + actor.PosZ) * 0.65f;
                        actor.PosZ += strafe * speedMult * (float)Math.Cos(ElapsedSeconds * 1.3f) * scaledDt;
                    }

                    actor.PosX = Math.Max(-15.5f, Math.Min(15.5f, actor.PosX));
                    actor.PosZ = Math.Max(-14.5f, Math.Min(14.5f, actor.PosZ));
                }

                float fireRateMult = (actor.OverdriveTimer > 0f ? 1.28f : 1.0f) * (actor.PemDebuffTimer > 0f ? 0.65f : 1.0f);
                if (actor.IsPlayerFleet && CurrentPosture == OrbitalFleetPosture.ProtectFlagship && actor.Role == CombatShipRole.LongRangeArtillery)
                    fireRateMult *= 0.82f;

                actor.AttackCooldown -= scaledDt * fireRateMult;
                if (actor.AttackCooldown <= 0f)
                {
                    float fireInterval = Math.Max(0.55f, 2.6f - actor.Speed * 0.08f);
                    actor.AttackCooldown = fireInterval;
                    ExecuteAutonomousShot(actor, target);
                    if (Phase == OrbitalBattlePhase.Finished) return;
                }
            }

            ApplyOrbitalSeparationAndBounds(scaledDt);
            CheckEndCondition();
        }

        private void ApplyOrbitalSeparationAndBounds(float scaledDt)
        {
            const float maxX = 15.5f;
            const float maxZ = 14.5f;
            const float minSeparation = 2.0f;
            float sepFactor = Math.Min(0.5f, scaledDt * 4.0f);

            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i];
                if (!a.IsAlive || a.IsFlagship || a.IsOrbitalBoss || a.IsQuantumSiphon) continue;
                a.PosX = Math.Max(-maxX, Math.Min(maxX, a.PosX));
                a.PosZ = Math.Max(-maxZ, Math.Min(maxZ, a.PosZ));
            }

            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i];
                if (!a.IsAlive) continue;
                bool aMovable = !a.IsFlagship && !a.IsOrbitalBoss && !a.IsQuantumSiphon;

                for (int j = i + 1; j < Actors.Count; j++)
                {
                    var b = Actors[j];
                    if (!b.IsAlive) continue;
                    bool bMovable = !b.IsFlagship && !b.IsOrbitalBoss && !b.IsQuantumSiphon;
                    if (!aMovable && !bMovable) continue;

                    float sx = a.PosX - b.PosX;
                    float sz = a.PosZ - b.PosZ;
                    float sDistSq = sx * sx + sz * sz;
                    if (sDistSq >= minSeparation * minSeparation) continue;

                    float sDist = (float)Math.Sqrt(sDistSq);
                    float push = (minSeparation - sDist) * sepFactor;
                    float nx, nz;
                    if (sDist > 0.001f)
                    {
                        nx = sx / sDist;
                        nz = sz / sDist;
                    }
                    else
                    {
                        nx = 0f;
                        nz = (a.PosZ >= 0f) ? -1f : 1f;
                    }

                    if (aMovable && bMovable)
                    {
                        a.PosX += nx * push;
                        a.PosZ += nz * push;
                        b.PosX -= nx * push;
                        b.PosZ -= nz * push;
                    }
                    else if (aMovable)
                    {
                        a.PosX += nx * push * 2f;
                        a.PosZ += nz * push * 2f;
                    }
                    else
                    {
                        b.PosX -= nx * push * 2f;
                        b.PosZ -= nz * push * 2f;
                    }
                }
            }

            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i];
                if (!a.IsAlive || a.IsFlagship || a.IsOrbitalBoss || a.IsQuantumSiphon) continue;
                a.PosX = Math.Max(-maxX, Math.Min(maxX, a.PosX));
                a.PosZ = Math.Max(-maxZ, Math.Min(maxZ, a.PosZ));
            }
        }

        private void StepOrbitEventDirector(float dt)
        {
            if (EventDirector.CooldownUntilNextCheck > 0f)
                EventDirector.CooldownUntilNextCheck = Math.Max(0f, EventDirector.CooldownUntilNextCheck - dt);

            var ev = EventDirector.CurrentEvent;
            if (ev.Stage == OrbitalEventStage.Idle)
            {
                ComputeDirectorStateMetrics(out float qePct, out float enemyFrontPct, out bool hasArtillery, out float bossHpPct);
                if (EventDirector.TryPickParametricEvent(qePct, enemyFrontPct, hasArtillery, bossHpPct, _rng, out var chosen))
                {
                    EventDirector.BeginTelegraph(chosen, _rng);
                    BattleLogs.Add($"[TELEGRAFIA {EventDirector.CurrentEvent.TelegraphDuration:0.0}s] {EventDirector.CurrentEvent.ValeriusAlertText}");
                }
                return;
            }

            ev.StageTimer += dt;

            if (ev.Stage == OrbitalEventStage.Telegraphing)
            {
                if (ev.StageTimer >= ev.TelegraphDuration)
                {
                    ev.Stage = OrbitalEventStage.Active;
                    ev.StageTimer = 0f;
                    OnOrbitEventActivated(ev);
                }
                return;
            }

            // Stage == Active
            if (ev.Kind == OrbitalDynamicEventKind.QuantumSiphon)
            {
                var siphon = ActiveQuantumSiphon;
                if (siphon == null)
                {
                    BattleLogs.Add("[SIFÃO QUÂNTICO] Parasita destruído pela sua frota! Energia Quântica segura.");
                    EventDirector.EndCurrentEvent(resolvedEarly: true, _rng);
                    return;
                }
            }

            if (ev.StageTimer >= ev.ActiveDuration)
            {
                if (ev.Kind == OrbitalDynamicEventKind.QuantumSiphon)
                {
                    var siphon = ActiveQuantumSiphon;
                    if (siphon != null) siphon.CurrentHp = 0; // recua da órbita
                }
                BattleLogs.Add($"[ÓRBITA] Evento '{OrbitalEventDirector.GetDisplayTitle(ev.Kind)}' dissipou-se.");
                EventDirector.EndCurrentEvent(resolvedEarly: false, _rng);
            }
        }

        private void OnOrbitEventActivated(ActiveOrbitalEventState ev)
        {
            BattleLogs.Add($"[EVENTO ATIVO!] {OrbitalEventDirector.GetDisplayTitle(ev.Kind)}!");

            if (ev.Kind == OrbitalDynamicEventKind.QuantumSiphon)
            {
                string sid = $"e_siphon_{EventDirector.EventsTriggeredCount}";
                ev.SpawnedActorId = sid;
                int siphonHp = Math.Max(1, (int)Math.Round(115f * _currentEnemyDurabilityMult));
                int siphonShield = Math.Max(1, (int)Math.Round(30f * _currentEnemyDurabilityMult));
                Actors.Add(new OrbitalCombatShipActor
                {
                    ActorId = sid,
                    Name = "Sifão Quântico (Parasita Orbital)",
                    IsPlayerFleet = false,
                    IsQuantumSiphon = true,
                    Role = CombatShipRole.TankBomber, // Vulnerável aos seus Caças!
                    UpgradeTier = 1,
                    VisualModelId = "Enemies/enemy_void_interceptor",
                    MaxHp = siphonHp,
                    CurrentHp = siphonHp,
                    MaxShield = siphonShield,
                    CurrentShield = siphonShield,
                    AttackPower = 0,
                    DefensePower = 6,
                    Speed = 12,
                    BaseLineX = ev.WorldX,
                    PosX = ev.WorldX,
                    PosY = 1.6f,
                    PosZ = ev.WorldZ
                });
            }
            else if (ev.Kind == OrbitalDynamicEventKind.PyrosSolarEruption)
            {
                // Onda solar drena escudos de ambos os lados — quem está sob [2] Domo de Escudo atravessa INTACTO!
                foreach (var a in Actors)
                {
                    if (Phase == OrbitalBattlePhase.Finished) return;
                    if (!a.IsAlive) continue;
                    if (a.ShieldDomeTimer > 0f) continue; // Protegido pelo [2] Domo de Escudo!
                    if (a.IsPlayerFleet && InvulnerabilityGuard.IsInvulnerable) continue;
                    a.CurrentShield = 0;
                    ApplyDamageToActor(a, 18, isEnergyDamage: true, bypassShield: true, out bool destroyed);
                    if (destroyed)
                    {
                        if (a.IsPlayerFleet && !a.IsFlagship)
                        {
                            PlayerShipsLost++;
                            BattleLogs.Add($"[PERDA PERMANENTE] {a.Name} foi DESTRUÍDA pela Onda Solar de Pyros IV!");
                        }
                        else if (!a.IsPlayerFleet)
                        {
                            OnEnemyActorDestroyed(a, triangleAdvantage: false);
                        }
                    }
                    RecentShotEvents.Add(new OrbitalShotEvent
                    {
                        AttackerActorId = "env_pyros_solar_eruption",
                        TargetActorId = a.ActorId,
                        VfxKind = OrbitalVfxKind.HeavyBomb,
                        Damage = 18,
                        Hit = true,
                        IsEmpWave = true,
                        TargetDestroyed = destroyed
                    });
                    if (Phase == OrbitalBattlePhase.Finished) return;
                }
                BattleLogs.Add("[PYROS IV] Onda Solar zerou todos os escudos desprotegidos! Puna o inimigo agora com [1] Canhão Solar!");
            }
        }

        private void ComputeDirectorStateMetrics(out float qePct, out float enemyFrontPct, out bool hasArtillery, out float bossHpPct)
        {
            qePct = QuantumEnergy / MaxQuantumEnergy;
            int frontMax = 0, frontCur = 0;
            hasArtillery = false;
            bossHpPct = 1f;

            foreach (var a in Actors)
            {
                if (a.IsPlayerFleet && a.IsAlive && !a.IsFlagship && a.Role == CombatShipRole.LongRangeArtillery)
                    hasArtillery = true;
                if (!a.IsPlayerFleet && !a.IsQuantumSiphon)
                {
                    if (a.Role == CombatShipRole.InfantryFighter || a.Role == CombatShipRole.TankBomber)
                    {
                        frontMax += a.MaxHp;
                        frontCur += Math.Max(0, a.CurrentHp);
                    }
                    if (a.IsOrbitalBoss)
                        bossHpPct = a.HpRatio;
                }
            }
            enemyFrontPct = frontMax <= 0 ? 1f : (float)frontCur / frontMax;
        }

        private static string ResolveEnemySkillArchetypeId(OrbitalCombatShipActor actor)
        {
            if (actor == null || actor.IsPlayerFleet) return null;
            if (actor.IsOrbitalBoss) return "orbital_boss";
            if (actor.IsQuantumSiphon) return "quantum_siphon";

            switch (actor.Role)
            {
                case CombatShipRole.InfantryFighter: return "enemy_void_interceptor";
                case CombatShipRole.TankBomber: return "enemy_archon_cruiser";
                case CombatShipRole.LongRangeArtillery: return "enemy_space_sniper";
                default: return "enemy_void_interceptor";
            }
        }

        private static OrbitalVfxKind MapSkillPatternToVfxKind(EnemyShipVfxPattern pattern)
        {
            switch (pattern)
            {
                case EnemyShipVfxPattern.LineBeam:
                case EnemyShipVfxPattern.ClockRay360:
                    return OrbitalVfxKind.RailMissile;
                case EnemyShipVfxPattern.ConeWedge:
                    return OrbitalVfxKind.LaserBolt;
                case EnemyShipVfxPattern.SafePocketRing:
                case EnemyShipVfxPattern.MissileSalvo:
                case EnemyShipVfxPattern.ShieldPulse:
                case EnemyShipVfxPattern.EmpNova:
                default:
                    return OrbitalVfxKind.HeavyBomb;
            }
        }

        private EnemyShipSkillDef EnsureActiveEnemySkill(OrbitalCombatShipActor actor)
        {
            if (actor == null || actor.IsPlayerFleet) return null;

            if (!string.IsNullOrEmpty(actor.ActiveSpecialSkillId) &&
                EnemyShipSkillCatalog.TryGetById(actor.ActiveSpecialSkillId, out var existing))
            {
                return existing;
            }

            string archetypeId = ResolveEnemySkillArchetypeId(actor);
            if (string.IsNullOrEmpty(archetypeId)) return null;

            var selected = EnemyShipSkillCatalog.SelectNextSkill(
                archetypeId,
                actor.SpecialSkillCycleIndex,
                currentDistanceMeters: 0f,
                isBoss: actor.IsOrbitalBoss);
            actor.ActiveSpecialSkillId = selected != null ? selected.SkillId : null;
            return selected;
        }

        private void StepEnemySpecialCharge(OrbitalCombatShipActor actor, float scaledDt, OrbitalCombatShipActor preferredTarget)
        {
            if (actor == null || actor.IsPlayerFleet || !actor.IsAlive || scaledDt <= 0f) return;

            var skill = EnsureActiveEnemySkill(actor);
            if (skill == null) return;

            float minInterval = actor.IsOrbitalBoss ? 5.0f : 6.5f;
            float baseInterval = Math.Max(minInterval, skill.CooldownSec);
            float baseRate = 1.0f / baseInterval;
            float chargeRate = actor.PemDebuffTimer > 0f ? baseRate * 0.36f : baseRate;

            actor.SpecialChargeProgress = Math.Min(1f, actor.SpecialChargeProgress + chargeRate * scaledDt);
            if (actor.SpecialChargeProgress < 1f) return;

            if (skill.VfxPattern != EnemyShipVfxPattern.ShieldPulse &&
                !Actors.Exists(a => a.IsPlayerFleet && a.IsAlive))
            {
                return;
            }

            actor.SpecialChargeProgress = 0f;
            actor.ActiveSpecialSkillId = null;
            actor.LastCastSkillId = skill.SkillId;
            actor.SpecialSkillCycleIndex++;
            actor.SpecialSkillsCastCount++;

            if (actor.IsOrbitalBoss)
                FireBossSpecialSalvo(actor, skill);
            else
                FireRegularEnemySkill(actor, skill, preferredTarget);
        }

        private List<OrbitalCombatShipActor> GetNearestAlivePlayerShips(OrbitalCombatShipActor caster, int maxCount)
        {
            var alive = new List<OrbitalCombatShipActor>();
            foreach (var a in Actors)
            {
                if (a.IsPlayerFleet && a.IsAlive) alive.Add(a);
            }
            alive.Sort((a, b) =>
            {
                float dax = a.PosX - caster.PosX;
                float daz = a.PosZ - caster.PosZ;
                float dbx = b.PosX - caster.PosX;
                float dbz = b.PosZ - caster.PosZ;
                return (dax * dax + daz * daz).CompareTo(dbx * dbx + dbz * dbz);
            });
            if (maxCount > 0 && alive.Count > maxCount)
                alive.RemoveRange(maxCount, alive.Count - maxCount);
            return alive;
        }

        private void ApplyEnemySkillStrike(
            OrbitalCombatShipActor caster,
            OrbitalCombatShipActor ally,
            EnemyShipSkillDef skill,
            int rawDamage,
            OrbitalVfxKind vfxKind,
            float shieldDrainMult,
            bool isBossSpecial)
        {
            if (ally == null || !ally.IsAlive) return;

            bool allyInvulnerable = ally.IsPlayerFleet && InvulnerabilityGuard.IsInvulnerable;
            int applied = allyInvulnerable ? 0 : Math.Max(1, rawDamage);
            if (!allyInvulnerable && ally.IsFlagship && CurrentPosture == OrbitalFleetPosture.ProtectFlagship)
                applied = Math.Max(1, (int)Math.Round(applied * (isBossSpecial ? 0.65f : 0.75f)));

            if (!allyInvulnerable && skill.ShieldDrainFraction > 0f && ally.CurrentShield > 0 && ally.ShieldDomeTimer <= 0f)
            {
                int drainBase = ally.MaxShield > 0 ? ally.MaxShield : ally.CurrentShield;
                int drain = Math.Max(0, (int)Math.Round(drainBase * skill.ShieldDrainFraction * shieldDrainMult));
                ally.CurrentShield = Math.Max(0, ally.CurrentShield - drain);
            }

            bool destroyed = false;
            if (!allyInvulnerable)
            {
                bool bypassShield = skill.VfxPattern == EnemyShipVfxPattern.EmpNova && ally.ShieldDomeTimer <= 0f && skill.ShieldDrainFraction >= 0.30f;
                ApplyDamageToActor(ally, applied, isEnergyDamage: true, bypassShield: bypassShield, out destroyed);
            }

            if (destroyed && ally.IsPlayerFleet && !ally.IsFlagship)
            {
                PlayerShipsLost++;
                BattleLogs.Add($"[PERDA PERMANENTE] {ally.Name} foi DESTRUÍDA por {caster.Name} ({skill.DisplayNamePt})!");
            }

            RecentShotEvents.Add(new OrbitalShotEvent
            {
                AttackerActorId = caster.ActorId,
                TargetActorId = ally.ActorId,
                VfxKind = vfxKind,
                Damage = applied,
                Hit = !allyInvulnerable,
                TargetDestroyed = destroyed,
                IsEmpWave = skill.VfxPattern == EnemyShipVfxPattern.EmpNova,
                IsSpecialSkill = true,
                SkillId = skill.SkillId,
                SkillVfxPattern = skill.VfxPattern
            });
        }

        private void FireBossSpecialSalvo(OrbitalCombatShipActor boss, EnemyShipSkillDef skill = null)
        {
            if (skill == null)
                skill = EnsureActiveEnemySkill(boss);

            bool turretsAlive = boss.BossParts == null || boss.BossParts.AreTurretsAlive;
            float turretMult = turretsAlive ? 1.0f : 0.60f;
            float baseDmg = turretsAlive ? 64f : 38f;
            float skillScale = skill == null ? 1.0f : Math.Max(0.65f, Math.Min(1.30f, skill.DamageMultiplier / 2.25f));
            int perTargetDmg = Math.Max(12, (int)Math.Round(baseDmg * skillScale));
            var vfx = skill != null ? MapSkillPatternToVfxKind(skill.VfxPattern) : OrbitalVfxKind.HeavyBomb;

            if (skill != null && skill.VfxPattern == EnemyShipVfxPattern.ShieldPulse)
            {
                int shieldBoost = boss.BossParts != null && boss.BossParts.IsShieldGenAlive
                    ? Math.Max(40, (int)Math.Round(boss.MaxShield * 0.30f))
                    : Math.Max(20, (int)Math.Round(boss.MaxShield * 0.15f));
                boss.CurrentShield = Math.Min(boss.MaxShield, boss.CurrentShield + shieldBoost);
                RecentShotEvents.Add(new OrbitalShotEvent
                {
                    AttackerActorId = boss.ActorId,
                    TargetActorId = boss.ActorId,
                    VfxKind = vfx,
                    Damage = 0,
                    Hit = true,
                    IsEmpWave = true,
                    IsSpecialSkill = true,
                    SkillId = skill.SkillId,
                    SkillVfxPattern = skill.VfxPattern
                });
            }
            else if (skill != null && skill.VfxPattern == EnemyShipVfxPattern.LineBeam)
            {
                var focus = PickTargetFor(boss);
                if (focus != null)
                {
                    ApplyEnemySkillStrike(boss, focus, skill, (int)Math.Round(perTargetDmg * 1.35f), vfx, turretMult, isBossSpecial: true);
                }
            }
            else if (skill != null && skill.VfxPattern == EnemyShipVfxPattern.ConeWedge)
            {
                foreach (var ally in GetNearestAlivePlayerShips(boss, 3))
                {
                    if (Phase == OrbitalBattlePhase.Finished) break;
                    ApplyEnemySkillStrike(boss, ally, skill, perTargetDmg, vfx, turretMult, isBossSpecial: true);
                }
            }
            else
            {
                bool isSafePocket = skill != null && skill.VfxPattern == EnemyShipVfxPattern.SafePocketRing;
                bool isClockRay = skill != null && skill.VfxPattern == EnemyShipVfxPattern.ClockRay360;
                float pocketX = 0f, pocketZ = 0f, innerSafeRadius = 0f, outerBlastRadius = 0f;
                if (isSafePocket)
                    ResolveSafePocketGeometry(boss, skill, out pocketX, out pocketZ, out innerSafeRadius, out outerBlastRadius);

                var targets = new List<OrbitalCombatShipActor>();
                foreach (var ally in Actors)
                {
                    if (ally.IsPlayerFleet && ally.IsAlive) targets.Add(ally);
                }
                int dodgedCount = 0;
                foreach (var ally in targets)
                {
                    if (Phase == OrbitalBattlePhase.Finished) break;
                    if (isSafePocket && !IsHitBySafePocketRing(ally, pocketX, pocketZ, innerSafeRadius, outerBlastRadius))
                    {
                        dodgedCount++;
                        RecordDodgedEnemySkillEvent(boss, ally, skill, vfx);
                        continue;
                    }
                    if (isClockRay && !IsHitByClockRay360(boss, ally, skill))
                    {
                        dodgedCount++;
                        RecordDodgedEnemySkillEvent(boss, ally, skill, vfx);
                        continue;
                    }
                    if (skill != null)
                    {
                        ApplyEnemySkillStrike(boss, ally, skill, perTargetDmg, vfx, turretMult, isBossSpecial: true);
                    }
                    else
                    {
                        bool allyInvulnerable = ally.IsPlayerFleet && InvulnerabilityGuard.IsInvulnerable;
                        int applied = allyInvulnerable ? 0 : perTargetDmg;
                        if (!allyInvulnerable && ally.IsFlagship && CurrentPosture == OrbitalFleetPosture.ProtectFlagship)
                            applied = (int)(applied * 0.65f);
                        bool destroyed = false;
                        if (!allyInvulnerable)
                            ApplyDamageToActor(ally, applied, isEnergyDamage: true, bypassShield: false, out destroyed);
                        if (destroyed && ally.IsPlayerFleet && !ally.IsFlagship)
                        {
                            PlayerShipsLost++;
                            BattleLogs.Add($"[PERDA PERMANENTE] {ally.Name} foi DESTRUÍDA por {boss.Name}!");
                        }
                        RecentShotEvents.Add(new OrbitalShotEvent
                        {
                            AttackerActorId = boss.ActorId,
                            TargetActorId = ally.ActorId,
                            VfxKind = OrbitalVfxKind.HeavyBomb,
                            Damage = applied,
                            Hit = !allyInvulnerable,
                            TargetDestroyed = destroyed
                        });
                    }
                }
                if (dodgedCount > 0)
                    BattleLogs.Add($"[ESQUIVA ORBITAL] {dodgedCount} nave(s) desviou/desviaram da zona perigosa ({skill.DisplayNamePt})!");
            }

            string skillName = skill != null ? skill.DisplayNamePt : "Salva Especial Orbital";
            BattleLogs.Add($"[BOSS ORBITAL] {boss.Name} disparou {skillName}! (Interrompa a carga com [3] Pulso PEM!)");
        }

        private void FireRegularEnemySkill(OrbitalCombatShipActor caster, EnemyShipSkillDef skill, OrbitalCombatShipActor preferredTarget)
        {
            if (caster == null || skill == null) return;

            var vfx = MapSkillPatternToVfxKind(skill.VfxPattern);
            float basePower = caster.IsQuantumSiphon ? 20f : Math.Max(14f, caster.AttackPower * 0.90f);
            float scaledPower = basePower * Math.Max(0.4f, Math.Min(2.0f, skill.DamageMultiplier));

            if (skill.VfxPattern == EnemyShipVfxPattern.ShieldPulse)
            {
                int boosted = 0;
                float pct = caster.IsQuantumSiphon ? 0.30f : 0.25f;
                foreach (var ally in Actors)
                {
                    if (ally.IsPlayerFleet || !ally.IsAlive || ally.IsQuantumSiphon || ally.MaxShield <= 0) continue;
                    int maxSh = ally.MaxShield;
                    int gain = Math.Max(25, (int)Math.Round(maxSh * pct));
                    ally.CurrentShield = Math.Min(maxSh, ally.CurrentShield + gain);
                    boosted++;
                    if (boosted >= 3) break;
                }
                if (caster.IsQuantumSiphon)
                    QuantumEnergy = Math.Max(0f, QuantumEnergy - Math.Min(QuantumEnergy, 5f));

                RecentShotEvents.Add(new OrbitalShotEvent
                {
                    AttackerActorId = caster.ActorId,
                    TargetActorId = caster.ActorId,
                    VfxKind = vfx,
                    Damage = 0,
                    Hit = true,
                    IsEmpWave = true,
                    IsSpecialSkill = true,
                    SkillId = skill.SkillId,
                    SkillVfxPattern = skill.VfxPattern
                });

                if (preferredTarget != null && preferredTarget.IsAlive && !caster.IsQuantumSiphon)
                {
                    int pulseDmg = Math.Max(6, (int)Math.Round(scaledPower * 0.85f - preferredTarget.DefensePower * 0.35f));
                    ApplyEnemySkillStrike(caster, preferredTarget, skill, pulseDmg, vfx, 0.50f, isBossSpecial: false);
                }

                BattleLogs.Add($"[HOSTIL] {caster.Name} ativou {skill.DisplayNamePt} (+Escudo para {boosted} aliado(s))!");
                return;
            }

            if (skill.VfxPattern == EnemyShipVfxPattern.EmpNova)
            {
                var targets = GetNearestAlivePlayerShips(caster, caster.IsQuantumSiphon ? 0 : 3);
                foreach (var ally in targets)
                {
                    if (Phase == OrbitalBattlePhase.Finished) break;
                    int dmg = Math.Max(8, (int)Math.Round(scaledPower - ally.DefensePower * 0.30f));
                    ApplyEnemySkillStrike(caster, ally, skill, dmg, vfx, 1.0f, isBossSpecial: false);
                }
                if (caster.IsQuantumSiphon)
                {
                    float drained = Math.Min(QuantumEnergy, 8f);
                    QuantumEnergy = Math.Max(0f, QuantumEnergy - drained);
                }
                BattleLogs.Add($"[HOSTIL] {caster.Name} disparou {skill.DisplayNamePt}!");
                return;
            }

            if (skill.VfxPattern == EnemyShipVfxPattern.LineBeam)
            {
                var target = (preferredTarget != null && preferredTarget.IsAlive)
                    ? preferredTarget
                    : PickTargetFor(caster);
                if (target != null)
                {
                    int dmg = Math.Max(10, (int)Math.Round(Math.Min(65f, scaledPower) - target.DefensePower * 0.45f));
                    ApplyEnemySkillStrike(caster, target, skill, dmg, vfx, 1.0f, isBossSpecial: false);
                }
                BattleLogs.Add($"[HOSTIL] {caster.Name} disparou {skill.DisplayNamePt}!");
                return;
            }

            if (skill.VfxPattern == EnemyShipVfxPattern.ConeWedge)
            {
                var targets = GetNearestAlivePlayerShips(caster, 2);
                foreach (var ally in targets)
                {
                    if (Phase == OrbitalBattlePhase.Finished) break;
                    int dmg = Math.Max(8, (int)Math.Round(scaledPower * 0.75f - ally.DefensePower * 0.40f));
                    ApplyEnemySkillStrike(caster, ally, skill, dmg, vfx, 1.0f, isBossSpecial: false);
                }
                BattleLogs.Add($"[HOSTIL] {caster.Name} disparou {skill.DisplayNamePt}!");
                return;
            }

            if (skill.VfxPattern == EnemyShipVfxPattern.MissileSalvo)
            {
                int salvoTargets = caster.UpgradeTier >= 3 ? 3 : 2;
                var targets = GetNearestAlivePlayerShips(caster, salvoTargets);
                foreach (var ally in targets)
                {
                    if (Phase == OrbitalBattlePhase.Finished) break;
                    int dmg = Math.Max(8, (int)Math.Round(scaledPower * 0.60f - ally.DefensePower * 0.35f));
                    ApplyEnemySkillStrike(caster, ally, skill, dmg, vfx, 1.0f, isBossSpecial: false);
                }
                BattleLogs.Add($"[HOSTIL] {caster.Name} disparou {skill.DisplayNamePt}!");
                return;
            }

            // SafePocketRing / ClockRay360 com checagem geométrica real de zona segura
            bool regSafePocket = skill.VfxPattern == EnemyShipVfxPattern.SafePocketRing;
            bool regClockRay = skill.VfxPattern == EnemyShipVfxPattern.ClockRay360;
            float regPocketX = 0f, regPocketZ = 0f, regInnerSafe = 0f, regOuterBlast = 0f;
            if (regSafePocket)
                ResolveSafePocketGeometry(caster, skill, out regPocketX, out regPocketZ, out regInnerSafe, out regOuterBlast);

            int regDodged = 0;
            foreach (var ally in GetNearestAlivePlayerShips(caster, 0))
            {
                if (Phase == OrbitalBattlePhase.Finished) break;
                if (regSafePocket && !IsHitBySafePocketRing(ally, regPocketX, regPocketZ, regInnerSafe, regOuterBlast))
                {
                    regDodged++;
                    RecordDodgedEnemySkillEvent(caster, ally, skill, vfx);
                    continue;
                }
                if (regClockRay && !IsHitByClockRay360(caster, ally, skill))
                {
                    regDodged++;
                    RecordDodgedEnemySkillEvent(caster, ally, skill, vfx);
                    continue;
                }
                int dmg = Math.Max(8, (int)Math.Round(scaledPower * 0.65f - ally.DefensePower * 0.35f));
                ApplyEnemySkillStrike(caster, ally, skill, dmg, vfx, 1.0f, isBossSpecial: false);
            }
            if (regDodged > 0)
                BattleLogs.Add($"[ESQUIVA ORBITAL] {regDodged} nave(s) desviou/desviaram da zona perigosa ({skill.DisplayNamePt})!");
            BattleLogs.Add($"[HOSTIL] {caster.Name} disparou {skill.DisplayNamePt}!");
        }

        private void ResolveSafePocketGeometry(
            OrbitalCombatShipActor caster,
            EnemyShipSkillDef skill,
            out float centerX,
            out float centerZ,
            out float innerSafeRadius,
            out float outerBlastRadius)
        {
            outerBlastRadius = (skill != null && skill.RadiusMeters > 0f)
                ? Math.Max(10f, Math.Min(30f, skill.RadiusMeters * 0.11f))
                : 20f;
            innerSafeRadius = Math.Max(2.8f, outerBlastRadius * 0.22f);

            var anchor = PickTargetFor(caster);
            if (anchor != null)
            {
                centerX = anchor.PosX;
                centerZ = anchor.PosZ;
            }
            else
            {
                centerX = -7.5f;
                centerZ = 0f;
            }
        }

        private static bool IsHitBySafePocketRing(
            OrbitalCombatShipActor ally,
            float centerX,
            float centerZ,
            float innerSafeRadius,
            float outerBlastRadius)
        {
            if (ally == null) return false;
            float dx = ally.PosX - centerX;
            float dz = ally.PosZ - centerZ;
            float distSq = dx * dx + dz * dz;
            return distSq > innerSafeRadius * innerSafeRadius && distSq <= outerBlastRadius * outerBlastRadius;
        }

        private bool IsHitByClockRay360(
            OrbitalCombatShipActor caster,
            OrbitalCombatShipActor ally,
            EnemyShipSkillDef skill)
        {
            if (caster == null || ally == null) return false;
            float dx = ally.PosX - caster.PosX;
            float dz = ally.PosZ - caster.PosZ;
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);
            float maxRange = (skill != null && skill.RadiusMeters > 0f)
                ? Math.Max(14f, Math.Min(34f, skill.RadiusMeters * 0.12f))
                : 28f;
            if (dist > maxRange) return false;
            if (dist <= 1.2f) return true;

            int rayCount = caster.IsOrbitalBoss ? 6 : 4;
            double halfWidthRad = caster.IsOrbitalBoss ? 0.24 : 0.28;
            double baseAngle = caster.SpecialSkillCycleIndex * 0.7853981633974483 + ElapsedSeconds * 0.65;
            double shipAngle = Math.Atan2(dx, dz); // Mesma convenção angular de VFX_EnemyTelegraphSDF
            double step = (Math.PI * 2.0) / rayCount;
            double twoPi = Math.PI * 2.0;

            for (int r = 0; r < rayCount; r++)
            {
                double rayAngle = baseAngle + r * step;
                double diff = Math.IEEERemainder(shipAngle - rayAngle, twoPi);
                if (Math.Abs(diff) <= halfWidthRad)
                    return true;
            }
            return false;
        }

        private void RecordDodgedEnemySkillEvent(
            OrbitalCombatShipActor caster,
            OrbitalCombatShipActor ally,
            EnemyShipSkillDef skill,
            OrbitalVfxKind vfxKind)
        {
            RecentShotEvents.Add(new OrbitalShotEvent
            {
                AttackerActorId = caster.ActorId,
                TargetActorId = ally.ActorId,
                VfxKind = vfxKind,
                Damage = 0,
                Hit = false,
                TargetDestroyed = false,
                IsSpecialSkill = true,
                SkillId = skill != null ? skill.SkillId : null,
                SkillVfxPattern = skill != null ? skill.VfxPattern : EnemyShipVfxPattern.SafePocketRing
            });
        }

        /// <summary>
        /// Método mantido apenas para retrocompatibilidade de testes unitários automatizados (NÃO exposto como botão na UI!).
        /// </summary>
        public void ResolveInstant()
        {
            if (Phase == OrbitalBattlePhase.MarshalBriefing)
                StartSimulation();

            int safety = 0;
            while (Phase == OrbitalBattlePhase.Simulating3D && safety < 2000)
            {
                Tick(0.25f);
                safety++;
            }
        }

        private OrbitalCombatShipActor PickTargetFor(OrbitalCombatShipActor attacker)
        {
            // Se frota aliada NÃO está em [E] Interceptar e há Foco Manual válido, obedece o Foco do Marechal!
            if (attacker.IsPlayerFleet && CurrentPosture != OrbitalFleetPosture.Intercept && !string.IsNullOrEmpty(ManualFocusTargetActorId))
            {
                var manual = Actors.Find(a => !a.IsPlayerFleet && a.IsAlive &&
                    string.Equals(a.ActorId, ManualFocusTargetActorId, StringComparison.OrdinalIgnoreCase));
                if (manual != null)
                {
                    bool blockedByScreen = !manual.IsQuantumSiphon && !manual.IsOrbitalBoss &&
                                           manual.Role == CombatShipRole.LongRangeArtillery &&
                                           IsRearguardProtected(forPlayerFleet: false, PlayerFormation);
                    if (!blockedByScreen) return manual;
                }
            }

            bool targetIsPlayerFleet = !attacker.IsPlayerFleet;
            var attackerFormation = attacker.IsPlayerFleet ? PlayerFormation : EnemyFormation;
            bool rearguardProtected = IsRearguardProtected(targetIsPlayerFleet, attackerFormation);

            OrbitalCombatShipActor best = null;
            float bestScore = float.NegativeInfinity;

            foreach (var cand in Actors)
            {
                if (!cand.IsAlive || cand.IsPlayerFleet == attacker.IsPlayerFleet) continue;

                // Regra Física de Cobertura das 3 Linhas: Artilharia protegida pela Vanguarda!
                if (!cand.IsFlagship && !cand.IsOrbitalBoss && !cand.IsQuantumSiphon &&
                    cand.Role == CombatShipRole.LongRangeArtillery && rearguardProtected)
                {
                    continue;
                }

                // Trade-off de [Q] Avançar: Bombardeiros inimigos flanqueiam direto sua Nave-Mãe exposta!
                float flagshipBonus = 0f;
                if (cand.IsFlagship && !attacker.IsPlayerFleet)
                {
                    if (CurrentPosture == OrbitalFleetPosture.Advance && attacker.Role == CombatShipRole.TankBomber)
                        flagshipBonus = 45f;
                    else
                        flagshipBonus = -35f; // normalmente inimigos focam esquadras antes da capitânia
                }

                float tri = GetRoleTriangleMultiplier(attacker.Role, cand.Role);
                float triWeight = (attacker.IsPlayerFleet && CurrentPosture == OrbitalFleetPosture.Intercept) ? 95f : 50f;
                float dx = cand.PosX - attacker.PosX;
                float dz = cand.PosZ - attacker.PosZ;
                float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                float score = tri * triWeight - dist * 2f + (1f - cand.HpRatio) * 20f + flagshipBonus;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = cand;
                }
            }

            // Fallback se só restarem alvos de retaguarda/capitânia
            if (best == null)
                best = Actors.Find(a => a.IsAlive && a.IsPlayerFleet != attacker.IsPlayerFleet);
            return best;
        }

        private void ExecuteAutonomousShot(OrbitalCombatShipActor attacker, OrbitalCombatShipActor target)
        {
            var vfx = attacker.Role == CombatShipRole.InfantryFighter ? OrbitalVfxKind.LaserBolt :
                      attacker.Role == CombatShipRole.TankBomber ? OrbitalVfxKind.HeavyBomb : OrbitalVfxKind.RailMissile;

            // Trade-off de [W] Proteger Nave-Mãe: Caças interceptam 35% dos mísseis/bombas inimigos!
            if (!attacker.IsPlayerFleet && CurrentPosture == OrbitalFleetPosture.ProtectFlagship &&
                (vfx == OrbitalVfxKind.HeavyBomb || vfx == OrbitalVfxKind.RailMissile))
            {
                bool hasFighters = Actors.Exists(a => a.IsPlayerFleet && a.IsAlive && !a.IsFlagship && a.Role == CombatShipRole.InfantryFighter);
                if (hasFighters && _rng.NextDouble() <= 0.35)
                {
                    RecentShotEvents.Add(new OrbitalShotEvent
                    {
                        AttackerActorId = attacker.ActorId,
                        TargetActorId = target.ActorId,
                        VfxKind = vfx,
                        Hit = false
                    });
                    return;
                }
            }

            bool hit = _rng.NextDouble() <= attacker.HitAccuracy;
            if (!hit)
            {
                RecentShotEvents.Add(new OrbitalShotEvent
                {
                    AttackerActorId = attacker.ActorId,
                    TargetActorId = target.ActorId,
                    VfxKind = vfx,
                    Hit = false
                });
                return;
            }

            float triMult = GetRoleTriangleMultiplier(attacker.Role, target.Role);
            float critChance = attacker.CritChance + (attacker.IsPlayerFleet && CurrentPosture == OrbitalFleetPosture.Intercept ? 0.15f : 0f);
            bool isCrit = _rng.NextDouble() <= critChance;
            float critMult = isCrit ? 1.50f : 1.0f;

            float postureAtkMult = (attacker.IsPlayerFleet && CurrentPosture == OrbitalFleetPosture.Advance) ? 1.20f : 1.0f;
            float mistMult = (IsCrystalMistActive && attacker.Role == CombatShipRole.LongRangeArtillery) ? 1.35f : 1.0f;
            float bossTurretMult = (attacker.IsOrbitalBoss && attacker.BossParts != null && !attacker.BossParts.AreTurretsAlive && target.Role == CombatShipRole.InfantryFighter)
                ? 0.60f // Quebrar Torretas do Boss reduz em 40% o dano na sua Vanguarda!
                : 1.0f;

            float raw = Math.Max(8f, attacker.AttackPower * postureAtkMult * 1.35f - target.DefensePower * 0.55f);
            float dmgFloat = raw * triMult * critMult * mistMult * bossTurretMult;

            // Trade-off de [Q] Avançar: Nave-Mãe exposta toma +30% de dano de Bombardeiros!
            if (target.IsFlagship && !attacker.IsPlayerFleet && CurrentPosture == OrbitalFleetPosture.Advance)
                dmgFloat *= 1.30f;
            else if (target.IsFlagship && CurrentPosture == OrbitalFleetPosture.ProtectFlagship)
                dmgFloat *= 0.75f; // +25% mitigação local em [W]!

            int finalDmg = Math.Max(5, (int)Math.Round(dmgFloat));

            // Nuvem de Espelho de Fase reflete 120% de disparos pesados aliados (Bombardeiro / Artilharia) contra a Nave-Mãe!
            if (attacker.IsPlayerFleet && IsPhaseMirrorCloudActive && !target.IsQuantumSiphon &&
                (vfx == OrbitalVfxKind.HeavyBomb || vfx == OrbitalVfxKind.RailMissile))
            {
                var flagship = PlayerFlagship;
                if (flagship != null && flagship.IsAlive)
                {
                    bool flagshipInvulnerable = flagship.IsPlayerFleet && InvulnerabilityGuard.IsInvulnerable;
                    int reflected = flagshipInvulnerable ? 0 : (int)Math.Round(finalDmg * 1.20f);
                    if (!flagshipInvulnerable)
                        ApplyDamageToActor(flagship, reflected, isEnergyDamage: true, bypassShield: false, out _);
                    RecentShotEvents.Add(new OrbitalShotEvent
                    {
                        AttackerActorId = target.ActorId,
                        TargetActorId = flagship.ActorId,
                        VfxKind = vfx,
                        Damage = reflected,
                        Hit = !flagshipInvulnerable,
                        IsReflectedMirrorShot = true
                    });
                    return;
                }
            }

            bool targetInvulnerable = target.IsPlayerFleet && InvulnerabilityGuard.IsInvulnerable;
            int shotDamage = targetInvulnerable ? 0 : finalDmg;
            bool destroyed = false;
            if (!targetInvulnerable)
                ApplyDamageToActor(target, shotDamage, isEnergyDamage: vfx == OrbitalVfxKind.RailMissile, bypassShield: false, out destroyed);

            if (destroyed)
            {
                if (target.IsPlayerFleet && !target.IsFlagship)
                {
                    PlayerShipsLost++;
                    BattleLogs.Add($"[PERDA PERMANENTE] {target.Name} foi DESTRUÍDA por {attacker.Name}!");
                }
                else if (!target.IsPlayerFleet)
                {
                    OnEnemyActorDestroyed(target, triMult > 1.1f);
                }
            }

            RecentShotEvents.Add(new OrbitalShotEvent
            {
                AttackerActorId = attacker.ActorId,
                TargetActorId = target.ActorId,
                VfxKind = vfx,
                Damage = shotDamage,
                Hit = !targetInvulnerable,
                IsCritical = !targetInvulnerable && isCrit,
                HasTriangleAdvantage = triMult > 1.1f,
                TargetDestroyed = destroyed
            });
        }

        private void OnEnemyActorDestroyed(OrbitalCombatShipActor target, bool triangleAdvantage)
        {
            if (target.IsQuantumSiphon)
            {
                QuantumEnergy = Math.Min(MaxQuantumEnergy, QuantumEnergy + 15f);
                BattleLogs.Add("[ÓRBITA] Sifão Quântico destruído! +15 de Energia Quântica recuperada!");
                return;
            }

            EnemiesDestroyed++;
            if (triangleAdvantage)
            {
                TriangleKillsCount++;
                QuantumEnergy = Math.Min(MaxQuantumEnergy, QuantumEnergy + 10f);
                BattleLogs.Add($"[MÉRITO TÁTICO] Abate com vantagem no Triângulo em {target.Name}! +10 Energia Quântica!");
            }
            else
            {
                BattleLogs.Add($"[ÓRBITA] {target.Name} foi destruída!");
            }
        }

        private void ApplyDamageToActor(OrbitalCombatShipActor target, int damage, bool isEnergyDamage, bool bypassShield, out bool destroyed)
        {
            destroyed = false;
            if (target == null || !target.IsAlive || damage <= 0) return;
            if (target.IsPlayerFleet && InvulnerabilityGuard.IsInvulnerable) return;

            int dmg = damage;
            if (target.ShieldDomeTimer > 0f)
                dmg = Math.Max(1, (int)Math.Round(dmg * 0.35f)); // Domo de Escudo absorve 65% de todo dano!

            // Boss Orbital: dano roteado para Partes Destrutíveis (Escudo / Torretas / Núcleo)
            if (target.IsOrbitalBoss && target.BossParts != null && target.BossParts.HasBossParts)
            {
                var bp = target.BossParts;
                if (bp.TargetedPart == OrbitalBossPartKind.ShieldGenerator && bp.IsShieldGenAlive)
                {
                    bp.ShieldGenHp = Math.Max(0, bp.ShieldGenHp - dmg);
                    if (!bp.IsShieldGenAlive)
                    {
                        target.CurrentShield = 0;
                        bp.TargetedPart = OrbitalBossPartKind.Core;
                        BattleLogs.Add($"[BOSS ORBITAL] Gerador de Escudo de {target.Name} DESTRUÍDO! Casco exposto (+35% vulnerabilidade)!");
                    }
                }
                else if (bp.TargetedPart == OrbitalBossPartKind.Turrets && bp.AreTurretsAlive)
                {
                    bp.TurretsHp = Math.Max(0, bp.TurretsHp - dmg);
                    if (!bp.AreTurretsAlive)
                    {
                        bp.TargetedPart = bp.IsShieldGenAlive ? OrbitalBossPartKind.ShieldGenerator : OrbitalBossPartKind.Core;
                        BattleLogs.Add($"[BOSS ORBITAL] Torretas de {target.Name} DESTRUÍDAS! Dano na sua Vanguarda reduzido em 40%!");
                    }
                }
                else if (bp.TargetedPart == OrbitalBossPartKind.Core && bp.IsCoreExposed)
                {
                    dmg = (int)Math.Round(dmg * 1.35f);
                    bp.CoreBonusHits++;
                    if (bp.CoreBonusHits % 3 == 0) BonusQuantumCoresEarned++;
                }

                if (bp.IsShieldGenAlive)
                    dmg = (int)Math.Round(dmg * 0.80f);
                else if (bp.TargetedPart != OrbitalBossPartKind.Core)
                    dmg = (int)Math.Round(dmg * 1.35f);
            }

            // Absorção de Escudo antes do Casco
            if (!bypassShield && target.CurrentShield > 0)
            {
                int absorbed = Math.Min(target.CurrentShield, dmg);
                target.CurrentShield -= absorbed;
                dmg -= absorbed;
            }

            if (dmg > 0)
            {
                target.CurrentHp = Math.Max(0, target.CurrentHp - dmg);
                // Nave-Mãe nunca morre permanentemente: aos <= 20% HP dispara Salto de Emergência Automático!
                if (target.IsFlagship && target.HpRatio <= FlagshipEmergencyJumpHpRatio)
                {
                    target.CurrentHp = Math.Max(1, (int)(target.MaxHp * FlagshipEmergencyJumpHpRatio));
                    TriggeredEmergencyJump = true;
                    PlayerVictory = false;
                    Phase = OrbitalBattlePhase.Finished;
                    BattleLogs.Add("SALTO DE EMERGÊNCIA AUTOMÁTICO (20% HP)! Nave-Mãe salva, mas sofreu dano estrutural que exige Metais + SOB para reparo!");
                    return;
                }
            }

            destroyed = !target.IsAlive;
        }

        private void CheckEndCondition()
        {
            if (Phase == OrbitalBattlePhase.Finished) return;

            bool anyPlayerAlive = Actors.Exists(a => a.IsPlayerFleet && a.IsAlive);
            bool anyEnemyAlive = Actors.Exists(a => !a.IsPlayerFleet && !a.IsQuantumSiphon && a.IsAlive);

            if (!anyEnemyAlive)
            {
                Phase = OrbitalBattlePhase.Finished;
                PlayerVictory = true;
                BattleLogs.Add($"VITÓRIA CÓSMICA em {TargetPlanetName}! Órbita limpa ({EnemiesDestroyed}/{TotalEnemyShips} inimigas abatidas). Desembarque de conquista liberado!");
            }
            else if (!anyPlayerAlive)
            {
                Phase = OrbitalBattlePhase.Finished;
                PlayerVictory = false;
                BattleLogs.Add($"DERROTA ORBITAL em {TargetPlanetName}! Todas as esquadras e a Nave-Mãe foram perdidas.");
            }
        }
    }

    /// <summary>
    /// Hangar Espacial: local único onde o jogador cria as 3 naves de combate
    /// (Caça Infantaria, Bombardeiro Tanque, Artilharia Longo Alcance), faz Upgrades (Tier 1 -> 2 -> 3)
    /// e equipa Equipamentos de Nave antes de enviar como Marechal.
    /// </summary>
    [Serializable]
    public class HangarFleetManager
    {
        public int HangarLevel = 1;
        public int FlagshipStructuralDamagePercent; // Dano estrutural na Nave-Mãe após Salto de Emergência (20% HP)
        public MothershipLoadoutState MothershipLoadout = new MothershipLoadoutState();
        public List<string> UnlockedShipBlueprintIds = new List<string>();
        public int ShipForgeTotalCrafted;
        public string SelectedPilotShipId = PlayableShipCatalog.DefaultShipId;
        public bool HasExplicitPilotShipSelection;
        public List<string> UnlockedPilotShipIds = new List<string>();
        public List<CraftedBattleFleetShip> BattleFleet = new List<CraftedBattleFleetShip>();
        public bool BattleFleetStarterSeeded;
        public List<HangarShipInstance> CombatShips = new List<HangarShipInstance>();
        public List<HangarShipOrder> ProductionQueue = new List<HangarShipOrder>();

        public (int metals, int sovereigns) GetFlagshipRepairCost()
        {
            if (FlagshipStructuralDamagePercent <= 0) return (0, 0);
            return (Math.Max(6, FlagshipStructuralDamagePercent / 3), FlagshipStructuralDamagePercent * 12);
        }

        /// <summary>
        /// Repara dano estrutural da Nave-Mãe (causado por Salto de Emergência aos 20% HP).
        /// REGRA: Reparo de naves e da frota é exclusivo do prédio Hangar no Planeta Base (Terra Nova).
        /// REGRA PERMADEATH: NUNCA revive naves destruídas da frota — nave destruída é perdida para sempre!
        /// </summary>
        public bool RepairFlagshipHull(ResourceMineSystem resources, InventorySystem inv, out string reason)
            => RepairFlagshipHull(BarracksAndFleetSystem.MainBasePlanetId, resources, inv, out reason);

        public bool RepairFlagshipHull(string currentPlanetId, ResourceMineSystem resources, InventorySystem inv, out string reason, PlanetConquestManager conquest = null)
        {
            if (!BarracksAndFleetSystem.CanConstructBuildingsOnPlanet(currentPlanetId, conquest))
            {
                reason = "Reparo de naves e da Nave-Mãe só pode ser feito no Hangar da Base Principal ou de uma colônia conquistada!";
                return false;
            }
            if (FlagshipStructuralDamagePercent <= 0)
            {
                reason = "Casco da Nave-Mãe já está 100% íntegro.";
                return false;
            }
            var (metals, sovereigns) = GetFlagshipRepairCost();
            if (inv == null || resources == null || inv.Gold < sovereigns || resources.Metals < metals)
            {
                reason = $"Reparo estrutural da Nave-Mãe no Hangar requer {metals} Metais e {sovereigns:N0} SOB.";
                return false;
            }
            inv.Gold -= sovereigns;
            resources.ConsumeResource(PlanetResourceType.Metals, metals, inv);
            FlagshipStructuralDamagePercent = 0;
            reason = "Hangar da Base: Casco estrutural da Nave-Mãe 100% reparado!";
            return true;
        }

        public static (int metals, int sovereigns) GetCombatShipRepairCost(HangarShipInstance ship)
        {
            if (ship == null || ship.IsDestroyed) return (0, 0);
            int missingHp = Math.Max(0, ship.MaxHp - ship.EffectiveCurrentHp);
            if (missingHp <= 0) return (0, 0);
            int metals = Math.Max(2, (int)Math.Ceiling(missingHp / 25.0));
            int sovereigns = Math.Max(40, missingHp * 2);
            return (metals, sovereigns);
        }

        public int DamagedCombatShipCount
        {
            get
            {
                int c = 0;
                foreach (var s in CombatShips)
                {
                    if (s != null && !s.IsDestroyed && s.EffectiveCurrentHp < s.MaxHp) c++;
                }
                return c;
            }
        }

        public bool NeedsAnyRepair => FlagshipStructuralDamagePercent > 0 || DamagedCombatShipCount > 0;

        public (int metals, int sovereigns, int shipsToRepair, bool includesFlagship) GetFullFleetRepairSummary()
        {
            int totalMetals = 0;
            int totalSovereigns = 0;
            int shipsToRepair = 0;
            bool includesFlagship = FlagshipStructuralDamagePercent > 0;

            if (includesFlagship)
            {
                var (fm, fs) = GetFlagshipRepairCost();
                totalMetals += fm;
                totalSovereigns += fs;
            }

            foreach (var s in CombatShips)
            {
                if (s == null || s.IsDestroyed) continue;
                var (sm, ss) = GetCombatShipRepairCost(s);
                if (sm > 0 || ss > 0)
                {
                    totalMetals += sm;
                    totalSovereigns += ss;
                    shipsToRepair++;
                }
            }

            return (totalMetals, totalSovereigns, shipsToRepair, includesFlagship);
        }

        /// <summary>
        /// Repara uma nave sobrevivente danificada da frota no Hangar do Planeta Base.
        /// Nunca revive naves destruídas (Permadeath).
        /// </summary>
        public bool RepairCombatShip(string shipId, string currentPlanetId, ResourceMineSystem resources, InventorySystem inv, out string reason, PlanetConquestManager conquest = null)
        {
            if (!BarracksAndFleetSystem.CanConstructBuildingsOnPlanet(currentPlanetId, conquest))
            {
                reason = "Reparo de frota só pode ser feito no Hangar da Base Principal ou de uma colônia conquistada!";
                return false;
            }

            var ship = CombatShips.Find(s => s.ShipId == shipId && !s.IsDestroyed);
            if (ship == null)
            {
                reason = "Nave não encontrada ou destruída permanentemente.";
                return false;
            }

            var (metals, sovereigns) = GetCombatShipRepairCost(ship);
            if (metals <= 0 && sovereigns <= 0)
            {
                reason = $"{ship.Name} já está com o casco 100% íntegro.";
                return false;
            }

            if (inv == null || resources == null || inv.Gold < sovereigns || resources.Metals < metals)
            {
                reason = $"Reparo de {ship.Name} requer {metals} Metais e {sovereigns:N0} SOB.";
                return false;
            }

            inv.Gold -= sovereigns;
            resources.ConsumeResource(PlanetResourceType.Metals, metals, inv);
            ship.SurvivingHp = -1; // Casco 100% restaurado
            reason = $"Hangar da Base: {ship.Name} reparada para 100% HP ({ship.MaxHp}/{ship.MaxHp})!";
            return true;
        }

        /// <summary>
        /// Repara de uma vez a Nave-Mãe e todas as naves sobreviventes danificadas no Hangar do Planeta Base.
        /// </summary>
        public bool RepairEntireFleet(string currentPlanetId, ResourceMineSystem resources, InventorySystem inv, out string reason, PlanetConquestManager conquest = null)
        {
            if (!BarracksAndFleetSystem.CanConstructBuildingsOnPlanet(currentPlanetId, conquest))
            {
                reason = "Reparo da frota só pode ser feito no Hangar da Base Principal ou de uma colônia conquistada!";
                return false;
            }

            var (totalMetals, totalSovereigns, shipsToRepair, includesFlagship) = GetFullFleetRepairSummary();
            if (shipsToRepair == 0 && !includesFlagship)
            {
                reason = "Toda a frota e a Nave-Mãe já estão 100% íntegras.";
                return false;
            }

            if (inv == null || resources == null || inv.Gold < totalSovereigns || resources.Metals < totalMetals)
            {
                reason = $"Reparo total da frota requer {totalMetals} Metais e {totalSovereigns:N0} SOB.";
                return false;
            }

            inv.Gold -= totalSovereigns;
            resources.ConsumeResource(PlanetResourceType.Metals, totalMetals, inv);
            FlagshipStructuralDamagePercent = 0;
            foreach (var s in CombatShips)
            {
                if (s != null && !s.IsDestroyed && s.EffectiveCurrentHp < s.MaxHp)
                    s.SurvivingHp = -1;
            }

            reason = includesFlagship && shipsToRepair > 0
                ? $"Hangar da Base: Nave-Mãe e {shipsToRepair} nave(s) da frota reparadas para 100%!"
                : includesFlagship
                    ? "Hangar da Base: Casco estrutural da Nave-Mãe 100% reparado!"
                    : $"Hangar da Base: {shipsToRepair} nave(s) da frota reparadas para 100%!";
            return true;
        }

        public HangarFleetManager()
        {
            // Esquadrão inicial do Marechal: 1 Caça (1 quad.), 1 Bombardeiro (3 quad.), 1 Artilharia (3 quad.) = 7 quadrados
            CombatShips.Add(new HangarShipInstance
            {
                ShipId = "cship_starter_1",
                Name = "Caça Falcão I",
                Role = CombatShipRole.InfantryFighter,
                UpgradeTier = 1,
                AssignedToMarshalFleet = true,
                PadSlotIndex = 0,
                PadGrowthTimer = HangarShipInstance.LaunchCutoffCompleteTime
            });
            CombatShips.Add(new HangarShipInstance
            {
                ShipId = "cship_starter_2",
                Name = "Bombardeiro Bastião I",
                Role = CombatShipRole.TankBomber,
                UpgradeTier = 1,
                AssignedToMarshalFleet = true,
                PadSlotIndex = 1,
                PadGrowthTimer = HangarShipInstance.LaunchCutoffCompleteTime
            });
            CombatShips.Add(new HangarShipInstance
            {
                ShipId = "cship_starter_3",
                Name = "Artilharia Sagitário I",
                Role = CombatShipRole.LongRangeArtillery,
                UpgradeTier = 1,
                AssignedToMarshalFleet = true,
                PadSlotIndex = 2,
                PadGrowthTimer = HangarShipInstance.LaunchCutoffCompleteTime
            });
        }

        public int AssignFreePadSlotIndex()
        {
            var used = new HashSet<int>();
            foreach (var s in CombatShips)
            {
                if (!s.IsDestroyed && s.PadSlotIndex >= 0)
                    used.Add(s.PadSlotIndex);
            }
            for (int i = 0; i < MaxShipCapacity; i++)
            {
                if (!used.Contains(i)) return i;
            }
            return CombatShips.Count % MaxShipCapacity;
        }

        public const int MaxShipCapacity = 10;
        public int MaxPadSquares => HangarLevel == 1 ? 10 : HangarLevel == 2 ? 20 : 30;

        public int ActiveShipCount
        {
            get
            {
                int c = 0;
                foreach (var s in CombatShips) if (!s.IsDestroyed) c++;
                return c;
            }
        }

        public int UsedPadSquares
        {
            get
            {
                int sum = 0;
                foreach (var s in CombatShips)
                {
                    if (!s.IsDestroyed) sum += s.RequiredPadSquares;
                }
                foreach (var q in ProductionQueue)
                {
                    sum += q.Role == CombatShipRole.InfantryFighter ? 1 : 3;
                }
                return sum;
            }
        }

        public bool UpgradeHangarFloor(string currentPlanetId, ResourceMineSystem resources, InventorySystem inv, out string reason, PlanetConquestManager conquest = null)
        {
            if (!BarracksAndFleetSystem.CanConstructBuildingsOnPlanet(currentPlanetId, conquest))
            {
                reason = "O Hangar só pode ser evoluído na Base Principal ou em uma colônia conquistada!";
                return false;
            }
            if (HangarLevel >= 3)
            {
                reason = "O Hangar já atingiu o 3º Andar (Nível Máximo)!";
                return false;
            }
            int gold = 450 * HangarLevel;
            int met = 18 * HangarLevel;
            int org = 0;
            int min = 14 * HangarLevel;
            if (inv.Gold < gold || resources.Metals < met || (org > 0 && resources.OrganicMatter < org) || resources.Minerals < min)
            {
                reason = $"Para subir ao {HangarLevel + 1}º Andar do Hangar requer: {gold:N0} SOB, {met} Metais, {min} Minerais.";
                return false;
            }
            inv.Gold -= gold;
            resources.ConsumeResource(PlanetResourceType.Metals, met, inv);
            if (org > 0) resources.ConsumeResource(PlanetResourceType.OrganicMatter, org, inv);
            resources.ConsumeResource(PlanetResourceType.Minerals, min, inv);
            HangarLevel++;
            reason = $"HANGAR EVOLUÍDO PARA O {HangarLevel}º ANDAR! Novo layout radical e capacidade ampliada para {MaxPadSquares} quadrados no pátio!";
            return true;
        }

        public static (int metals, int organic, int minerals, int gold, float buildSeconds, string label) GetCombatShipBuildCost(CombatShipRole role)
        {
            switch (role)
            {
                case CombatShipRole.InfantryFighter:
                    return (16, 0, 8, 280, 75f, "Caça (Infantaria) — Vence Tanque");
                case CombatShipRole.TankBomber:
                    return (26, 0, 12, 400, 100f, "Bombardeiro (Tanque) — Vence Longo Alcance");
                case CombatShipRole.LongRangeArtillery:
                default:
                    return (18, 0, 16, 360, 90f, "Artilharia (Longo Alcance) — Vence Infantaria");
            }
        }

        public static (int metals, int organic, int minerals, int gold) GetShipUpgradeCost(int currentTier)
        {
            int mult = currentTier;
            return (14 * mult, 0, 10 * mult, 320 * mult);
        }

        public bool QueueBuildCombatShip(
            CombatShipRole role,
            string currentPlanetId,
            ResourceMineSystem resources,
            InventorySystem inv,
            out string reason,
            PlanetConquestManager conquest = null)
        {
            if (!BarracksAndFleetSystem.CanConstructBuildingsOnPlanet(currentPlanetId, conquest))
            {
                reason = "O Hangar de Construção e Upgrade de Naves funciona apenas na Base Principal ou em uma colônia conquistada!";
                return false;
            }

            if (ActiveShipCount + ProductionQueue.Count >= MaxShipCapacity)
            {
                reason = $"Hangar lotado! Capacidade máxima de {MaxShipCapacity} naves atingida ({ActiveShipCount}/{MaxShipCapacity}).";
                return false;
            }

            int neededSquares = role == CombatShipRole.InfantryFighter ? 1 : 3;
            if (UsedPadSquares + neededSquares > MaxPadSquares)
            {
                reason = $"Pátio do Hangar ({HangarLevel}º Andar) lotado! Requer {neededSquares} quadrado(s) livre(s) ({UsedPadSquares}/{MaxPadSquares} em uso). Suba de andar!";
                return false;
            }

            var (metals, organic, minerals, gold, seconds, label) = GetCombatShipBuildCost(role);
            if (inv.Gold < gold)
            {
                reason = $"SOB insuficientes ({gold:N0} SOB necessários para {label}).";
                return false;
            }
            if (resources.Metals < metals || (organic > 0 && resources.OrganicMatter < organic) || resources.Minerals < minerals)
            {
                reason = $"Recursos insuficientes no Hangar: {metals} Metais, {minerals} Minerais.";
                return false;
            }

            inv.Gold -= gold;
            resources.ConsumeResource(PlanetResourceType.Metals, metals, inv);
            if (organic > 0) resources.ConsumeResource(PlanetResourceType.OrganicMatter, organic, inv);
            resources.ConsumeResource(PlanetResourceType.Minerals, minerals, inv);

            float speedFactor = Math.Max(0.5f, 1.0f - (HangarLevel - 1) * 0.10f);
            int idx = CombatShips.Count + ProductionQueue.Count + 1;
            string prefix = role == CombatShipRole.InfantryFighter ? "Caça" :
                            role == CombatShipRole.TankBomber ? "Bombardeiro" : "Artilharia";
            var order = new HangarShipOrder
            {
                OrderId = $"hord_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                Role = role,
                ShipName = $"{prefix} #{idx}",
                TotalSeconds = seconds * speedFactor,
                RemainingSeconds = seconds * speedFactor
            };
            ProductionQueue.Add(order);
            reason = $"Hangar: {order.ShipName} em construção ({order.RemainingSeconds:0}s em tempo real)!";
            return true;
        }

        public List<HangarShipInstance> TickProduction(float deltaSeconds, out List<string> logs)
        {
            logs = new List<string>();
            var finished = new List<HangarShipInstance>();
            if (deltaSeconds <= 0f) return finished;

            // Avança animação de saída pela escotilha, crescimento (0.1 -> 0.3 -> 0.7 -> 1.0), pouso vertical SpaceX e corte da turbina
            foreach (var ship in CombatShips)
            {
                if (!ship.IsDestroyed && ship.PadGrowthTimer < HangarShipInstance.LaunchCutoffCompleteTime)
                {
                    ship.PadGrowthTimer = Math.Min(HangarShipInstance.LaunchCutoffCompleteTime, ship.PadGrowthTimer + deltaSeconds);
                }
            }

            if (ProductionQueue.Count == 0) return finished;

            var ord = ProductionQueue[0];
            ord.RemainingSeconds -= deltaSeconds;
            if (ord.RemainingSeconds <= 0f)
            {
                ProductionQueue.RemoveAt(0);
                int slotIdx = AssignFreePadSlotIndex();
                var ship = new HangarShipInstance
                {
                    ShipId = $"cship_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                    Name = ord.ShipName,
                    Role = ord.Role,
                    UpgradeTier = 1,
                    AssignedToMarshalFleet = true,
                    PadSlotIndex = slotIdx,
                    PadGrowthTimer = 0f, // Nasce dentro da fábrica (0.1x), sai voando pela escotilha do telhado, cresce até 1.0x e pousa SpaceX!
                    IsVerticalSpaceXLanding = true
                };
                CombatShips.Add(ship);
                finished.Add(ship);
                logs.Add($"HANGAR: {ship.Name} ({OrbitalBattleSimulation.GetRoleDisplayName(ship.Role)}) abriu a escotilha do teto, decolou com turbinas ligadas (0.1x -> 1.0x) e pousou no Pad #{slotIdx + 1}!");
            }
            return finished;
        }

        public bool UpgradeShip(
            string shipId,
            string currentPlanetId,
            ResourceMineSystem resources,
            InventorySystem inv,
            out string reason,
            PlanetConquestManager conquest = null)
        {
            if (!BarracksAndFleetSystem.CanConstructBuildingsOnPlanet(currentPlanetId, conquest))
            {
                reason = "Upgrades de Nave só podem ser feitos no Hangar da Base Principal ou de uma colônia conquistada!";
                return false;
            }

            var ship = CombatShips.Find(s => s.ShipId == shipId && !s.IsDestroyed);
            if (ship == null)
            {
                reason = "Nave não encontrada no Hangar.";
                return false;
            }
            if (ship.UpgradeTier >= 3)
            {
                reason = $"{ship.Name} já está no Tier máximo (Tier 3)!";
                return false;
            }

            int requiredHangarLevel = ship.UpgradeTier + 1;
            if (HangarLevel < requiredHangarLevel)
            {
                reason = $"Requer Hangar no {requiredHangarLevel}º Andar (atual: {HangarLevel}º Andar) para evoluir {ship.Name} para Tier {requiredHangarLevel}.";
                return false;
            }

            var (metals, organic, minerals, gold) = GetShipUpgradeCost(ship.UpgradeTier);
            if (inv.Gold < gold)
            {
                reason = $"SOB insuficientes ({gold:N0} SOB necessários para upgrade).";
                return false;
            }
            if (resources.Metals < metals || (organic > 0 && resources.OrganicMatter < organic) || resources.Minerals < minerals)
            {
                reason = $"Faltam recursos para upgrade no Hangar: {metals} Metais, {minerals} Minerais.";
                return false;
            }

            inv.Gold -= gold;
            resources.ConsumeResource(PlanetResourceType.Metals, metals, inv);
            if (organic > 0) resources.ConsumeResource(PlanetResourceType.OrganicMatter, organic, inv);
            resources.ConsumeResource(PlanetResourceType.Minerals, minerals, inv);

            ship.UpgradeTier++;
            reason = $"HANGAR UPGRADE: {ship.Name} evoluiu para Tier {ship.UpgradeTier} (Novo modelo 3D: {ship.VisualModelId} | HP {ship.MaxHp} | ATK {ship.AttackPower})!";
            return true;
        }

        public bool EquipShipPart(string shipId, string itemId, InventorySystem inv, out string reason)
        {
            if (inv == null)
            {
                reason = "Inventário indisponível.";
                return false;
            }

            var ship = CombatShips.Find(s => s.ShipId == shipId && !s.IsDestroyed);
            if (ship == null)
            {
                reason = "Nave não encontrada no Hangar.";
                return false;
            }

            var def = ItemCatalog.Get(itemId);
            if (def == null || (def.EquipSlot != EquipmentSlot.ShipWeapon &&
                                def.EquipSlot != EquipmentSlot.ShipArmor &&
                                def.EquipSlot != EquipmentSlot.ShipModule))
            {
                reason = "Este item não é um equipamento de nave.";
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
                reason = $"Você não possui {def.Name} no inventário.";
                return false;
            }

            string prev = def.EquipSlot == EquipmentSlot.ShipWeapon ? ship.EquippedWeaponId
                        : def.EquipSlot == EquipmentSlot.ShipArmor ? ship.EquippedArmorId
                        : ship.EquippedModuleId;

            if (!string.IsNullOrEmpty(prev))
            {
                if (!inv.AddItem(prev, 1))
                {
                    inv.AddItem(itemId, 1, removedQuality);
                    reason = "Inventário cheio — libere espaço ou peso antes de substituir o equipamento da nave.";
                    return false;
                }
            }

            if (def.EquipSlot == EquipmentSlot.ShipWeapon)
                ship.EquippedWeaponId = itemId;
            else if (def.EquipSlot == EquipmentSlot.ShipArmor)
                ship.EquippedArmorId = itemId;
            else
                ship.EquippedModuleId = itemId;

            reason = $"{def.Name} equipado em {ship.Name}!";
            return true;
        }

        public bool ToggleMarshalAssignment(string shipId, out string reason)
        {
            var ship = CombatShips.Find(s => s.ShipId == shipId && !s.IsDestroyed);
            if (ship == null)
            {
                reason = "Nave não encontrada.";
                return false;
            }
            ship.AssignedToMarshalFleet = !ship.AssignedToMarshalFleet;
            reason = ship.AssignedToMarshalFleet
                ? $"{ship.Name} adicionada à Frota de Combate do Marechal."
                : $"{ship.Name} recolhida ao Hangar (Reserva).";
            return true;
        }
    }
}
