using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Combat.FFXI
{
    public enum TrustAiRole
    {
        PlayerControlled = 0,
        Tank = 1,
        Healer = 2,
        Support = 3,
        DamageDealer = 4,
        MagicBurster = 5,
        MonsterEnemy = 6
    }

    public sealed class PendingArenaSpellCast
    {
        public string TargetId;
        public ElementType Element;
        public int BaseSpellDamage;
        public int MpCost;
        public float CastTimeRemaining;
        public string SpellName;
    }

    public sealed class FFXICombatant
    {
        public string UnitId;
        public string Name;
        public bool IsPlayerTeam;
        public TrustAiRole Role = TrustAiRole.PlayerControlled;
        public int Level = 99;
        public int ItemLevel = 119;
        public int MaxHp = 2200;
        public int CurrentHp = 2200;
        public int MaxMp = 600;
        public int CurrentMp = 600;
        public int Str = 110;
        public int Dex = 100;
        public int Vit = 100;
        public int Agi = 95;
        public int Int = 95;
        public int Mnd = 95;
        public int Attack = 1150;
        public int Defense = 980;
        public int MagicAttackBonus = 180;
        public int MagicDefenseBonus = 120;
        public ElementalResistanceProfile Resistances = new ElementalResistanceProfile();

        // Equipamentos 6 Tiers espelhados do CombatUnitState para ativar GearPassiveEffectsEngine na Arena 360°!
        public string EquippedArmorId = "";
        public string EquippedPetId = "";
        public string EquippedHeadpieceId = "";
        public string EquippedGlovesId = "";
        public string EquippedLegShinKneeId = "";
        public string EquippedFeetId = "";
        public string EquippedNecklaceId = "";
        public string EquippedRingId = "";
        public string EquippedRing2Id = "";
        public float EquippedAttackSpeedBonusPercent;
        /// <summary>Cristais do Destino ativos do herói de origem (sincronizado em SyncFromCombatUnit).</summary>
        public PlanetDiscover.Core.Items.DestinyCrystalModifiers DestinyModifiers;
        /// <summary>Bônus ativos da Matriz Astral de Passivas do herói de origem (sincronizado em SyncFromCombatUnit).</summary>
        public AstralPassiveTotals AstralPassives;
        public float EquippedAllElementalResistBonusPercent;
        public float EquippedDebuffResistPercent;
        public float BonusCritChanceFromUnit;
        public float PassiveMpRegenPerSecond;
        [NonSerialized] private float _passiveMpRegenCarry;
        public float AttrResistFireBonusPct;
        public float AttrResistIceBonusPct;
        public float AttrResistPoisonBonusPct;
        public float AttrResistLightningBonusPct;
        public float AttrResistCosmicBonusPct;
        public float GearRegenTimer;

        public float GetEffectiveElementalResistFraction(ElementType element)
        {
            float basePct = Resistances != null ? Resistances.GetResistance(element) : 0f;
            float attrPct = 0f;
            switch (element)
            {
                case ElementType.Fire: attrPct = AttrResistFireBonusPct; break;
                case ElementType.Ice: attrPct = AttrResistIceBonusPct; break;
                case ElementType.Lightning: attrPct = AttrResistLightningBonusPct; break;
                case ElementType.Cosmic: attrPct = AttrResistCosmicBonusPct; break;
            }
            return Math.Min(1.0f, Math.Max(0f, (basePct + attrPct) / 100f));
        }

        public float GetEffectiveStatusResistPercent(StatusEffectType status)
        {
            float basePct = Resistances != null ? Resistances.GetResistanceForStatus(status) : 0f;
            float attrPct = status == StatusEffectType.Poison ? AttrResistPoisonBonusPct : (status == StatusEffectType.Burn ? AttrResistFireBonusPct : 0f);
            return Math.Min(100f, Math.Max(0f, basePct + attrPct));
        }

        public void TickPassiveManaRegen(float dt)
        {
            if (dt <= 0f || !IsAlive || PassiveMpRegenPerSecond <= 0f) return;
            if (CurrentMp >= MaxMp) { _passiveMpRegenCarry = 0f; return; }
            _passiveMpRegenCarry += PassiveMpRegenPerSecond * dt;
            int gained = (int)Math.Floor(_passiveMpRegenCarry);
            if (gained <= 0) return;
            _passiveMpRegenCarry -= gained;
            CurrentMp = Math.Min(MaxMp, CurrentMp + gained);
        }

        public void SyncFromCombatUnit(CombatUnitState src)
        {
            if (src == null) return;
            int intD = Math.Max(0, src.Intelligence - CombatUnitState.BaseAttributeBaseline);
            int dexD = Math.Max(0, src.Dexterity - CombatUnitState.BaseAttributeBaseline);
            int staD = Math.Max(0, src.Stamina - CombatUnitState.BaseAttributeBaseline);

            Level = Math.Max(15, src.Level * 8);
            MaxHp = Math.Max(1400, src.MaxHp * 12);
            CurrentHp = ScaleVitalToNewMax(src.CurrentHp, src.MaxHp, MaxHp);
            MaxMp = Math.Max(420, src.MaxMp * 9);
            CurrentMp = ScaleVitalToNewMax(src.CurrentMp, src.MaxMp, MaxMp);
            Str = 95 + src.EffectiveAtk;
            Dex = 95 + dexD * 2;
            Vit = 90 + staD * 2;
            Int = 90 + src.EffectiveMag;
            Mnd = 90 + intD;
            Attack = 920 + src.EffectiveAtk * 10;
            Defense = 780 + src.EffectiveDef * 10;
            MagicAttackBonus = 180 + intD * 3;
            Resistances = (src.Resistances ?? new ElementalResistanceProfile()).Clone();

            EquippedArmorId = src.EquippedArmorId ?? "";
            EquippedPetId = src.EquippedPetId ?? "";
            EquippedHeadpieceId = src.EquippedHeadpieceId ?? "";
            EquippedGlovesId = src.EquippedGlovesId ?? "";
            EquippedLegShinKneeId = src.EquippedLegShinKneeId ?? "";
            EquippedFeetId = src.EquippedFeetId ?? "";
            EquippedNecklaceId = src.EquippedNecklaceId ?? "";
            EquippedRingId = src.EquippedRingId ?? "";
            EquippedRing2Id = src.EquippedRing2Id ?? "";
            EquippedAttackSpeedBonusPercent = src.EquippedAttackSpeedBonusPercent;
            DestinyModifiers = PlanetDiscover.Core.Items.DestinyCrystalGems.EvaluateActive(src);
            AstralPassives = AstralPassiveEvaluator.EvaluateTotals(src);
            EquippedAllElementalResistBonusPercent = src.EquippedAllElementalResistBonusPercent;
            EquippedDebuffResistPercent = src.EquippedDebuffResistPercent;
            BonusCritChanceFromUnit = src.BonusCritChance;
            PassiveMpRegenPerSecond = src.PassiveMpRegenInCombatPerSecond; // arena em tempo real = sempre em combate
            AttrResistFireBonusPct = src.GetResistanceAttributeBonusPercent(ElementalResistanceSlot.Fire);
            AttrResistIceBonusPct = src.GetResistanceAttributeBonusPercent(ElementalResistanceSlot.Ice);
            AttrResistPoisonBonusPct = src.GetResistanceAttributeBonusPercent(ElementalResistanceSlot.Poison);
            AttrResistLightningBonusPct = src.GetResistanceAttributeBonusPercent(ElementalResistanceSlot.Lightning);
            AttrResistCosmicBonusPct = src.GetResistanceAttributeBonusPercent(ElementalResistanceSlot.Cosmic);

            // Sincroniza dinâmica e alcance real da arma equipada (Arco, Rifle, Pistolas Duplas, Cajado, Orbe, Grimório, etc.)
            var weaponProfile = WeaponBasicAttackDynamics.ResolveForUnit(src);
            if (weaponProfile != null)
            {
                if (weaponProfile.IsRanged)
                {
                    IsRangedArchetype = true;
                    AttackRange = Math.Max(AttackRange, weaponProfile.ReachMeters);
                    PreferredCombatRange = Math.Max(PreferredCombatRange, weaponProfile.ReachMeters * 0.72f);
                }
                else
                {
                    AttackRange = Math.Max(AttackRange, weaponProfile.ReachMeters);
                }
                if (weaponProfile.UsesMagicStat && src.EffectiveMag > src.EffectiveAtk)
                {
                    Attack = Math.Max(Attack, 920 + src.EffectiveMag * 10);
                }
            }

            IsDowned = src.IsDowned;
            IsPermanentlyDead = src.IsPermanentlyDead;
            DownedRoundsRemaining = src.DownedRoundsRemaining;
            IsVoidSpecterAscended = src.IsSkillTranscended(ClonePathCatalog.VazInvocarEspectro);
            VoidSpecterTreePowerMultiplier = Math.Max(1.0f, SkillTreeSystem.GetEffectiveSkillPowerMultiplier(src, ClonePathCatalog.VazInvocarEspectro));
            if (!src.IsAlive)
            {
                ActiveCast = null;
                IsEngaged = false;
                AutoApproachEngagedTarget = false;
                ActiveTelegraph = null;
            }
        }

        public bool IsVoidSpecterAscended;
        public float VoidSpecterTreePowerMultiplier = 1.0f;

        /// <summary>Preserva a fração atual de HP/MP ao reescalar o máximo (não enche automaticamente).</summary>
        public static int ScaleVitalToNewMax(int current, int sourceMax, int destMax)
        {
            if (destMax <= 0) return 0;
            if (current <= 0) return 0;
            if (sourceMax <= 0) return destMax;
            return Math.Max(0, Math.Min(destMax, (int)Math.Round(current * (double)destMax / sourceMax)));
        }
        public int WeaponDamage = 180;
        public int WeaponDelay = 240;
        public bool IsDualWielding;
        public bool IsTwoHanded;
        public bool IsMonkOrMartialArtist; // Cibermonge / Monk: Crítico arremessa 3.5m+ (vs 1.5m padrão)!
        public string ArcanaClassId = "";
        public string VisualModelResourcePath = "";
        public bool EffectiveIsMonk => IsMonkOrMartialArtist || FFXIEnvironmentAndPhysicsSystem.IsMonkClassId(ArcanaClassId);
        public bool HasAeonicAftermath;

        // ==================== ARENA LIVRE 360° + MOVE POINTS & ALTURA (FFT EM MUNDO LIVRE) ====================
        public float PositionX;
        public float PositionZ;
        public float ElevationY;
        public float FacingYawDeg;
        public float AttackRange = 2.8f;           // Melee = ~2.8m | Ranged/Magos = 10m–14m
        public float PreferredCombatRange = 2.2f;  // Distância ideal que a IA tenta manter
        public bool IsRangedArchetype;
        public float MoveSpeedMetersPerSec = 4.2f; // Ritmo tático calmo e cadenciado
        public float MovePoints = 7.0f;            // Move Points atuais (gasta ao andar na arena!)
        public float MaxMovePoints = 7.0f;         // Reserva máxima de Move Points (estilo FFT)
        public float MoveCostPerMeter = 1.0f;
        public float MoveRegenPerSecond = 0.85f;   // Regenera quando parado / cadência tática
        public float JumpHeight = 1.4f;            // Altura máxima de degrau escalável sem rampa (Dragoon/Ninja = 3.2m+)
        public float MaxMeleeVerticalReach = 1.8f; // Alcance vertical máximo corpo-a-corpo (além disso exige subir!)
        public bool MovedThisTick;

        // ==================== FÍSICA FFXI, SENTIDOS, TP FEED, SOMBRAS & LEIS FFT ====================
        public PhysicalDamageType PhysicalWeaponType = PhysicalDamageType.Slashing;
        public MonsterFamilyKind MonsterFamily = MonsterFamilyKind.Beast;
        public MonsterSenseFlags MonsterSenses = MonsterSenseFlags.Sight | MonsterSenseFlags.Sound;
        public bool HasTailSpikeFlail;             // Dragões/Wyrms punem alvo com top-hate nas costas!
        public bool IsSneaking;
        public bool InWater;
        public float SubtleBlowPercent;            // 0..75% reduz TP alimentado ao inimigo (TP Feed)
        public int UtsusemiShadows;                // Sombras Ninja Blink Tank (absorve ataque físico com -25 CE)
        public bool SneakAttackReady;              // Próximo golpe pelas costas = Crítico + DEX garantido
        public bool TrickAttackReady;              // Próximo golpe atrás de aliado transfere 100% CE+VE para ele!

        // Leis do FFT: 25 Status Effects + Rollback Quântico + Morte em 3 Rounds (Cristal / Ossada)
        public List<ActiveStatusEffect> Statuses = new List<ActiveStatusEffect>();
        public QuantumRollbackSnapshot QuantumRollback = new QuantumRollbackSnapshot();
        public bool IsDowned;
        public int DownedRoundsRemaining;
        public bool IsPermanentlyDead;
        public string MonsterProfileId = "";
        public MonsterAiState AiState = MonsterAiState.PatrolIdle;
        public Dictionary<string, float> MonsterSkillCooldowns = new Dictionary<string, float>();
        public Dictionary<string, float> SkillCooldowns = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        public float GlobalCooldownRemaining;
        public PendingMonsterTelegraph ActiveTelegraph;

        public float GetSkillCooldown(string skillId)
        {
            float own = 0f;
            if (!string.IsNullOrEmpty(skillId))
            {
                if (SkillCooldowns != null && SkillCooldowns.TryGetValue(skillId, out float cd) && cd > 0f)
                    own = cd;
                else if (MonsterSkillCooldowns != null && MonsterSkillCooldowns.TryGetValue(skillId, out float mcd) && mcd > 0f)
                    own = mcd;
            }
            return Math.Max(own, Math.Max(0f, GlobalCooldownRemaining));
        }

        public float GetEffectiveSkillCooldown(string skillId) => GetSkillCooldown(skillId);

        public bool IsSkillOnCooldown(string skillId) => GetEffectiveSkillCooldown(skillId) > 0.05f;
        public bool IsOnGlobalCooldown => GlobalCooldownRemaining > 0.05f;

        public void TriggerGlobalCooldown(float seconds = CombatUnitState.GlobalCooldownSeconds)
        {
            if (seconds <= 0f) return;
            GlobalCooldownRemaining = Math.Max(GlobalCooldownRemaining, seconds);
        }

        public void StartSkillCooldown(string skillId, float seconds)
        {
            if (string.IsNullOrEmpty(skillId) || seconds <= 0.01f) return;
            if (SkillCooldowns == null) SkillCooldowns = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            float cdr = (DestinyModifiers != null ? Math.Max(0f, DestinyModifiers.CooldownReductionPercent) : 0f)
                      + PlanetDiscover.Core.Items.PetPassiveEffectsSystem.GetPetCooldownReduction(EquippedPetId);
            if (cdr > 0f) // Cristal do Passado + passiva do Pet
                seconds *= 1f - Math.Min(0.60f, cdr);
            SkillCooldowns[skillId] = seconds;
        }

        public void TickSkillCooldowns(float dt)
        {
            if (dt <= 0f) return;
            if (GlobalCooldownRemaining > 0f)
                GlobalCooldownRemaining = Math.Max(0f, GlobalCooldownRemaining - dt);
            if (SkillCooldowns == null || SkillCooldowns.Count == 0) return;
            var keys = new List<string>(SkillCooldowns.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                string k = keys[i];
                float rem = SkillCooldowns[k] - dt;
                if (rem <= 0f) SkillCooldowns.Remove(k);
                else SkillCooldowns[k] = rem;
            }
        }
        public string MonsterTpMoveName = "Onda Abissal";
        public PendingArenaSpellCast ActiveCast;

        public int Tp; // 0..3000
        public int TotalDamageDealt; // Dano acumulado no combate para o Medidor de DPS (HUD estilo Aion 2)
        public bool IsEngaged;
        public bool AutoApproachEngagedTarget; // Lógica de Combate: correr automaticamente até o alvo clicado e iniciar normal hit!
        public string EngagedTargetId;
        public float AutoAttackTimer;
        public float AiActionCooldown;

        // Dash/Glide visível para monstros (substitui teleporte seco/invisível que fazia criaturas sumirem!)
        public bool IsVisibleDashing;
        public float DashStartX;
        public float DashStartZ;
        public float DashEndX;
        public float DashEndZ;
        public float DashElapsed;
        public float DashDuration = 0.65f;

        public HasteProfile Haste;
        public GearSwapLoadout GearSwap = new GearSwapLoadout();
        public EnmityTable Enmity = new EnmityTable(); // Usado por monstros para rastrear aggro dos jogadores/Trusts
        public ActiveSkillchainState SkillchainState = new ActiveSkillchainState();
        public FFXIProgressionState Progression = new FFXIProgressionState();

        public string PreferredWeaponSkillId = "ws_savage_blade";
        public bool IsAlive => CurrentHp > 0 && !IsDowned && !IsPermanentlyDead;
        public bool CanBeRevived => IsDowned && !IsPermanentlyDead && DownedRoundsRemaining > 0;

        public bool HasStatus(StatusEffectType type) => Statuses != null && Statuses.Exists(s => s.Type == type && s.RemainingSeconds > 0f);
    }

    public enum CharacterMotionEventKind
    {
        AutoAttack = 0,
        WeaponSkill = 1,
        MagicCast = 2,
        Jump = 3,
        HitReceived = 4,
        Dodge = 5,
        Block = 6,
        Death = 7
    }

    public sealed class CharacterMotionActionEvent
    {
        public string UnitId;
        public string TargetUnitId;
        public CharacterMotionEventKind Kind;
        public string SkillOrActionId;
        public float SourceX;
        public float SourceZ;
    }

    public sealed class ActiveRealTimeSpecter
    {
        public int SpecterId;
        public string CasterUnitId;
        public bool IsPlayerTeam;
        public string SkillId;
        public float PositionX;
        public float PositionZ;
        public float ElevationY;
        public float FacingYawDeg;
        public float DurationSeconds;
        public float RemainingSeconds;
        public float AttackCooldownSeconds;
        public float EffectivePowerMultiplier;
        public bool IsAscended;
        public int ShotCount;
        public string CurrentTargetUnitId;
        public float TargetX;
        public float TargetZ;
        public bool HasTarget;
        public float OrbitPhaseOffsetRad;
    }

    public enum RealTimeSpecterEventKind
    {
        Spawned = 0,
        BoltFired = 1,
        Expired = 2
    }

    public sealed class RealTimeSpecterEvent
    {
        public RealTimeSpecterEventKind Kind;
        public int SpecterId;
        public string CasterUnitId;
        public string TargetUnitId;
        public float OriginX;
        public float OriginY;
        public float OriginZ;
        public float TargetX;
        public float TargetY;
        public float TargetZ;
        public float BoltPowerMultiplier;
        public int ShotNumber;
        public bool IsOvercharge;
        public bool IsAscended;
    }

    /// <summary>
    /// Motor Oficial de Combate Híbrido: Arena Fechada Livre 360° (FFXI) + Leis Táticas do FFT.
    /// - Movimentação contínua 360° dentro de arena fechada com custo real de Move Points (sem kiting infinito)
    /// - Auto-Attack cadenciado por Delay/Haste (cap 80%) + Alcance Real (Melee cola no bicho; Monstro persegue Ranged)
    /// - TP 0–3000 + TP Feed/Subtle Blow + Monster TP Move imediato abaixo de 25% HP + Spike Flail
    /// - Skillchains Lv.1–4 + Magic Burst 10s + Precast/Midcast/DT (-50%) GearSwap
    /// - Enmity CE/VE (30k+30k=60k, -60 VE/s) + Utsusemi Blink + Sneak/Trick Attack + High/Super Jump
    /// - Física Slashing/Piercing/Blunt + Posicionamento Real (Front/Flank/Back + Elevação FFT) + 8 Dias Elementais/Clima + 5 Sentidos
    /// - Leis do FFT: 25 Status Effects (Slow->Stop), Rollback Quântico e Morte em 3 Rounds (Cristal/Ossada)
    /// </summary>
    public sealed class RealTimeTacticalCombatEngine
    {
        private struct VoidSpecterOwnerMeta
        {
            public string CasterUnitId;
            public bool IsPlayerTeam;
            public string SkillId;
            public float DurationSeconds;
            public float FacingYawDeg;
            public string CurrentTargetUnitId;
            public float LastX;
            public float LastY;
            public float LastZ;
            public bool IsAscended;
        }

        public readonly List<FFXICombatant> Combatants = new List<FFXICombatant>();
        public readonly List<string> CombatLog = new List<string>();
        public readonly List<MonsterCombatActionEvent> PendingMonsterActionEvents = new List<MonsterCombatActionEvent>();
        public readonly List<CharacterMotionActionEvent> PendingCharacterMotionEvents = new List<CharacterMotionActionEvent>();
        public readonly List<CombatDamagePopupEvent> PendingDamagePopupEvents = new List<CombatDamagePopupEvent>();
        public readonly CombatFieldEntitySystem FieldEntities = new CombatFieldEntitySystem();
        public readonly List<ActiveRealTimeSpecter> ActiveVoidSpecters = new List<ActiveRealTimeSpecter>(VoidSpecterSummonRules.MaxSimultaneousSpecters);
        public readonly List<RealTimeSpecterEvent> PendingVoidSpecterEvents = new List<RealTimeSpecterEvent>();

        private readonly VoidSpecterRosterSim _voidSpecterRoster = new VoidSpecterRosterSim();
        private readonly Dictionary<int, VoidSpecterOwnerMeta> _voidSpecterMeta = new Dictionary<int, VoidSpecterOwnerMeta>();
        private readonly List<VoidSpecterTargetCandidate> _specterTargetScratch = new List<VoidSpecterTargetCandidate>(16);
        private readonly List<VoidSpecterFireCommand> _specterFireScratch = new List<VoidSpecterFireCommand>(4);
        private readonly List<int> _specterExpiredScratch = new List<int>(4);
        private float _voidSpecterElapsedSeconds;
        private readonly Random _rng;

        public int ActiveVoidSpecterCount => ActiveVoidSpecters.Count;

        public float MaxVoidSpecterRemainingSeconds
        {
            get
            {
                float max = 0f;
                for (int i = 0; i < ActiveVoidSpecters.Count; i++)
                {
                    var s = ActiveVoidSpecters[i];
                    if (s != null && s.RemainingSeconds > max)
                        max = s.RemainingSeconds;
                }
                return max;
            }
        }

        public IReadOnlyList<ActiveRealTimeSpecter> GetActiveVoidSpectersSnapshot()
        {
            var snapshot = new List<ActiveRealTimeSpecter>(ActiveVoidSpecters.Count);
            for (int i = 0; i < ActiveVoidSpecters.Count; i++)
            {
                var s = ActiveVoidSpecters[i];
                if (s == null) continue;
                snapshot.Add(new ActiveRealTimeSpecter
                {
                    SpecterId = s.SpecterId,
                    CasterUnitId = s.CasterUnitId,
                    IsPlayerTeam = s.IsPlayerTeam,
                    SkillId = s.SkillId,
                    PositionX = s.PositionX,
                    PositionZ = s.PositionZ,
                    ElevationY = s.ElevationY,
                    FacingYawDeg = s.FacingYawDeg,
                    DurationSeconds = s.DurationSeconds,
                    RemainingSeconds = s.RemainingSeconds,
                    AttackCooldownSeconds = s.AttackCooldownSeconds,
                    EffectivePowerMultiplier = s.EffectivePowerMultiplier,
                    IsAscended = s.IsAscended,
                    ShotCount = s.ShotCount,
                    CurrentTargetUnitId = s.CurrentTargetUnitId,
                    TargetX = s.TargetX,
                    TargetZ = s.TargetZ,
                    HasTarget = s.HasTarget,
                    OrbitPhaseOffsetRad = s.OrbitPhaseOffsetRad
                });
            }
            return snapshot;
        }

        public void ClearActiveVoidSpecters(bool emitExpiredEvents = false)
        {
            if (emitExpiredEvents)
            {
                for (int i = 0; i < ActiveVoidSpecters.Count; i++)
                {
                    var s = ActiveVoidSpecters[i];
                    if (s == null) continue;
                    EmitVoidSpecterEvent(new RealTimeSpecterEvent
                    {
                        Kind = RealTimeSpecterEventKind.Expired,
                        SpecterId = s.SpecterId,
                        CasterUnitId = s.CasterUnitId,
                        TargetUnitId = s.CurrentTargetUnitId,
                        OriginX = s.PositionX,
                        OriginY = s.ElevationY,
                        OriginZ = s.PositionZ,
                        TargetX = s.TargetX,
                        TargetY = s.ElevationY,
                        TargetZ = s.TargetZ,
                        ShotNumber = s.ShotCount,
                        IsAscended = s.IsAscended
                    });
                }
            }
            _voidSpecterRoster.Clear();
            _voidSpecterMeta.Clear();
            ActiveVoidSpecters.Clear();
            if (!emitExpiredEvents)
                PendingVoidSpecterEvents.Clear();
        }

        public void EndCombat()
        {
            ClearActiveVoidSpecters(emitExpiredEvents: true);
            FieldEntities.ActiveEntities.Clear();
            FieldEntities.PendingVisualEvents.Clear();
            IsTacticalPaused = false;
        }

        public void ResetCombatState()
        {
            ClearActiveVoidSpecters(emitExpiredEvents: false);
            FieldEntities.ActiveEntities.Clear();
            FieldEntities.PendingVisualEvents.Clear();
            PendingMonsterActionEvents.Clear();
            PendingCharacterMotionEvents.Clear();
            PendingDamagePopupEvents.Clear();
            _voidSpecterElapsedSeconds = 0f;
            _downedRoundTimer = 0f;
            IsTacticalPaused = false;
        }

        private void EmitVoidSpecterEvent(RealTimeSpecterEvent ev)
        {
            if (ev == null) return;
            PendingVoidSpecterEvents.Add(ev);
            if (PendingVoidSpecterEvents.Count > 64)
                PendingVoidSpecterEvents.RemoveAt(0);
        }

        private void EmitDamagePopup(
            FFXICombatant target,
            FFXICombatant attacker,
            int amount,
            ElementType element = ElementType.Physical,
            bool isCritical = false,
            bool isHeadshot = false,
            bool isHeal = false,
            bool isPoison = false,
            bool isDodge = false,
            bool isBlock = false,
            string skillId = null,
            string customLabel = null,
            RelativeArc? attackArc = null)
        {
            if (target == null) return;
            PendingDamagePopupEvents.Add(new CombatDamagePopupEvent
            {
                TargetUnitId = target.UnitId,
                AttackerUnitId = attacker?.UnitId,
                Amount = amount,
                Element = element,
                IsCritical = isCritical,
                IsHeadshot = isHeadshot,
                IsHeal = isHeal,
                IsPoison = isPoison,
                IsDodge = isDodge,
                IsBlock = isBlock,
                SkillId = skillId,
                CustomLabel = customLabel,
                WorldX = target.PositionX,
                WorldZ = target.PositionZ,
                AttackArc = attackArc,
                TargetIsPlayerTeam = target.IsPlayerTeam
            });
            if (PendingDamagePopupEvents.Count > 96)
                PendingDamagePopupEvents.RemoveAt(0);
        }

        private void EmitCharacterMotionEvent(FFXICombatant actor, FFXICombatant target, CharacterMotionEventKind kind, string skillOrActionId = null)
        {
            if (actor == null || !actor.IsPlayerTeam) return;
            PendingCharacterMotionEvents.Add(new CharacterMotionActionEvent
            {
                UnitId = actor.UnitId,
                TargetUnitId = target?.UnitId,
                Kind = kind,
                SkillOrActionId = skillOrActionId,
                SourceX = target != null ? target.PositionX : actor.PositionX,
                SourceZ = target != null ? target.PositionZ : actor.PositionZ
            });
            if (PendingCharacterMotionEvents.Count > 64)
                PendingCharacterMotionEvents.RemoveAt(0);
        }

        // Configuração da Arena Fechada Livre 360°
        public float ArenaCenterX;
        public float ArenaCenterZ;
        public float ArenaRadius = 18.0f;
        public bool IsTacticalPaused;
        public ElementalWeekday CurrentDay = ElementalWeekday.Lightsday;
        public ArenaWeatherKind CurrentWeather = ArenaWeatherKind.Clear;
        public ArenaTerrainMap TerrainMap; // Platôs elevados, rampas, fosso e água com impacto real na batalha!
        public Func<float, float, float> ElevationSampler; // fallback opcional: amostra altura do grid

        private float _downedRoundTimer;
        public const float SecondsPerDownedRound = 5.0f;

        public float SampleArenaElevation(float x, float z)
        {
            if (TerrainMap != null) return TerrainMap.SampleElevation(x, z);
            if (ElevationSampler != null) return ElevationSampler(x, z);
            return 0f;
        }

        public bool SampleArenaIsWater(float x, float z) => TerrainMap != null && TerrainMap.IsInWater(x, z);

        public TacticalPositioningAdvantage EvaluateTacticalAdvantage(string attackerId, string targetId)
        {
            var a = Get(attackerId);
            var t = Get(targetId);
            if (a == null || t == null) return default;
            return EvaluateTacticalAdvantage(a, t);
        }

        public CombatImpactRollResult LastImpactRoll { get; private set; }
        public float LastCriticalKnockbackMeters { get; private set; }

        public TacticalPositioningAdvantage EvaluateTacticalAdvantage(FFXICombatant attacker, FFXICombatant target)
        {
            var otherAllies = new List<(float x, float z)>();
            foreach (var c in Combatants)
            {
                if (c.IsAlive && c.IsPlayerTeam == attacker.IsPlayerTeam && c.UnitId != attacker.UnitId)
                    otherAllies.Add((c.PositionX, c.PositionZ));
            }
            bool pincer = FFXIEnvironmentAndPhysicsSystem.IsFlankingPincerFormed(
                attacker.PositionX, attacker.PositionZ, target.PositionX, target.PositionZ, otherAllies);
            bool inWater = target.InWater || SampleArenaIsWater(target.PositionX, target.PositionZ);

            float attElev = attacker.ElevationY + (attacker.HasStatus(StatusEffectType.Float) ? 1.0f : 0f);
            float tgtElev = target.ElevationY + (target.HasStatus(StatusEffectType.Float) ? 1.0f : 0f);

            var adv = FFXIEnvironmentAndPhysicsSystem.EvaluateTacticalAdvantage(
                attacker.PositionX, attacker.PositionZ, attElev,
                target.PositionX, target.PositionZ, tgtElev, target.FacingYawDeg,
                pincer, inWater, attacker.MaxMeleeVerticalReach);

            // Personaliza as chances exatas de Crítico, Cabeça e faixa do Arco com os atributos reais (DEX/VIT/Ranged/Sneak)!
            var (minA, maxA) = FFXIEnvironmentAndPhysicsSystem.ComputeDirectionalBounds(adv.AttackArc, attacker.Dex);
            adv.ArcMinMultiplier = minA;
            adv.ArcMaxMultiplier = maxA;
            adv.EstimatedCritChance = FFXIEnvironmentAndPhysicsSystem.ComputeCritChance(
                adv.AttackArc, adv.HeightDelta, adv.IsFlankingPincer,
                attacker.Dex, target.Vit, 0f, attacker.SneakAttackReady);
            adv.EstimatedHeadshotChance = FFXIEnvironmentAndPhysicsSystem.ComputeHeadshotChance(
                adv.AttackArc, adv.HeightDelta, attacker.IsRangedArchetype,
                attacker.Dex, 0f, attacker.SneakAttackReady);
            return adv;
        }

        public float GetEffectiveAttackRange(FFXICombatant attacker, FFXICombatant target)
        {
            if (attacker == null) return 0f;
            float baseRange = attacker.AttackRange;
            if (attacker.Role == TrustAiRole.PlayerControlled && !attacker.IsRangedArchetype && CombatLogicSettings.Active != null)
                baseRange = Math.Min(baseRange, Math.Max(1.15f, CombatLogicSettings.Active.MeleeAttackRangeLogical));
            if (target == null) return baseRange;
            var adv = EvaluateTacticalAdvantage(attacker, target);
            // Terreno alto expande o alcance real (especialmente para Arqueiros, Rifles e Magos!)
            float bonusScale = attacker.IsRangedArchetype ? 1.0f : 0.25f;
            return Math.Max(1.15f, baseRange + adv.EffectiveRangeBonusMeters * bonusScale);
        }

        public event Action<string> OnLeaderAutoRetargeted;

        public RealTimeTacticalCombatEngine(Random rng = null)
        {
            _rng = rng ?? new Random(119);
        }

        public static GearPassiveSummary EvaluateCombatantGear(FFXICombatant c)
        {
            if (c == null) return new GearPassiveSummary();
            float hpPct = c.MaxHp > 0 ? (float)c.CurrentHp / c.MaxHp : 1f;

            // Suporta tanto bônus pré-sincronizados via SyncFromCombatUnit quanto IDs atribuídos direto nos testes!
            float ringAtkSpd = c.EquippedAttackSpeedBonusPercent;
            float ringElemRes = c.EquippedAllElementalResistBonusPercent;
            float ringDebuffRes = c.EquippedDebuffResistPercent;
            if (ringAtkSpd <= 0f && ringElemRes <= 0f && ringDebuffRes <= 0f &&
                (!string.IsNullOrEmpty(c.EquippedRingId) || !string.IsNullOrEmpty(c.EquippedRing2Id)))
            {
                foreach (var rId in new[] { c.EquippedRingId, c.EquippedRing2Id })
                {
                    if (string.IsNullOrEmpty(rId)) continue;
                    var def = ItemCatalog.Get(rId);
                    if (def == null) continue;
                    ringAtkSpd += def.BonusAttackSpeedPercent;
                    ringElemRes += def.BonusElementalResistPercent;
                    ringDebuffRes += def.BonusDebuffResistPercent;
                }
            }

            var gear = GearPassiveEffectsEngine.Evaluate(
                c.EquippedArmorId,
                hpPct,
                ringAtkSpd,
                ringElemRes,
                ringDebuffRes);
            PlanetDiscover.Core.Items.DestinyCrystalGems.ApplyTo(gear, c.DestinyModifiers); // Cristais do Destino
            PlanetDiscover.Core.Items.ArmorSetEvaluator.ApplyToGearPassivesFromSlotIds(
                c.EquippedHeadpieceId, c.EquippedArmorId, c.EquippedGlovesId, c.EquippedLegShinKneeId, c.EquippedFeetId, gear);
            AstralPassiveEvaluator.ApplyTotalsToGearPassives(c.AstralPassives, gear);
            PlanetDiscover.Core.Items.PetPassiveEffectsSystem.ApplyToGearPassives(c.EquippedPetId, gear);
            return gear;
        }

        public void AddCombatant(FFXICombatant c)
        {
            if (c == null) return;
            Combatants.Add(c);

            // Passivas de início de batalha das 36 Armaduras (Shield, Protect, Shell, Reraise, Haste)
            var startGear = EvaluateCombatantGear(c);
            if (startGear.StartsWithShield) ApplyOrRefreshStatus(c, StatusEffectType.Shield, 25f);
            if (startGear.StartsWithProtect) ApplyOrRefreshStatus(c, StatusEffectType.Protect, 30f);
            if (startGear.StartsWithShell) ApplyOrRefreshStatus(c, StatusEffectType.Shell, 30f);
            if (startGear.StartsWithReraise) ApplyOrRefreshStatus(c, StatusEffectType.Reraise, 90f);
            if (startGear.StartsWithHaste) ApplyOrRefreshStatus(c, StatusEffectType.Haste, 30f);
        }

        public FFXICombatant Get(string unitId) => Combatants.Find(c => c.UnitId == unitId);

        public bool IsVictory() => Combatants.Exists(c => c.IsPlayerTeam) && Combatants.TrueForAll(c => c.IsPlayerTeam || !c.IsAlive);
        public bool IsDefeat() => Combatants.Exists(c => !c.IsPlayerTeam) && Combatants.TrueForAll(c => !c.IsPlayerTeam || !c.IsAlive);

        public static float Distance2D(FFXICombatant a, FFXICombatant b)
        {
            if (a == null || b == null) return float.MaxValue;
            float dx = a.PositionX - b.PositionX;
            float dz = a.PositionZ - b.PositionZ;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public static float ComputeYawTowards(float fromX, float fromZ, float toX, float toZ, float fallbackYaw)
        {
            float dx = toX - fromX;
            float dz = toZ - fromZ;
            if (dx * dx + dz * dz < 0.0001f) return fallbackYaw;
            return (float)(Math.Atan2(dx, dz) * (180.0 / Math.PI));
        }

        public void Engage(string attackerId, string targetId)
        {
            var a = Get(attackerId);
            var t = Get(targetId);
            if (a == null || t == null || !a.IsAlive || !t.IsAlive) return;
            a.IsEngaged = true;
            a.EngagedTargetId = targetId;
            if (a.Role == TrustAiRole.PlayerControlled)
                a.AutoApproachEngagedTarget = CombatLogicSettings.Active.ClickEnemyAutoApproachAndAttack;
            a.FacingYawDeg = ComputeYawTowards(a.PositionX, a.PositionZ, t.PositionX, t.PositionZ, a.FacingYawDeg);
            a.AutoAttackTimer = Math.Min(a.AutoAttackTimer <= 0f ? 0.12f : a.AutoAttackTimer, 0.15f);
            a.GearSwap.SwapTo(EquipsetContext.TpEngaged, null, ref a.Tp);
            Log($"{a.Name} engajou {t.Name}!");
        }

        /// <summary>
        /// Movimentação livre 360° na arena fechada gastando Move Points (lei do FFT em mundo aberto).
        /// </summary>
        public bool TryMoveCombatant(string unitId, float dirX, float dirZ, float dt, out float distanceMoved, bool isManualPlayerInput = false)
        {
            distanceMoved = 0f;
            var u = Get(unitId);
            if (u == null || !u.IsAlive || dt <= 0f) return false;
            if (isManualPlayerInput && u.Role == TrustAiRole.PlayerControlled && CombatLogicSettings.Active.WasdCancelsAutoApproach)
                u.AutoApproachEngagedTarget = false;
            if (u.HasStatus(StatusEffectType.Stop) || u.HasStatus(StatusEffectType.Immobilize) ||
                u.HasStatus(StatusEffectType.Petrify) || u.HasStatus(StatusEffectType.Sleep) || u.HasStatus(StatusEffectType.Stun))
                return false;

            float mag = (float)Math.Sqrt(dirX * dirX + dirZ * dirZ);
            if (mag < 0.001f) return false;

            float nx = dirX / mag;
            float nz = dirZ / mag;
            float desiredDist = u.MoveSpeedMetersPerSec * dt;
            float maxAffordable = u.MoveCostPerMeter > 0f ? (u.MovePoints / u.MoveCostPerMeter) : desiredDist;
            if (maxAffordable <= 0.005f) return false;

            float stepDist = Math.Min(desiredDist, maxAffordable);
            float nextX = u.PositionX + nx * stepDist;
            float nextZ = u.PositionZ + nz * stepDist;

            // Mantém dentro da Arena Fechada (círculo de raio ArenaRadius)
            float relX = nextX - ArenaCenterX;
            float relZ = nextZ - ArenaCenterZ;
            float radDist = (float)Math.Sqrt(relX * relX + relZ * relZ);
            if (radDist > ArenaRadius && radDist > 0.001f)
            {
                float clampScale = ArenaRadius / radDist;
                nextX = ArenaCenterX + relX * clampScale;
                nextZ = ArenaCenterZ + relZ * clampScale;
            }

            float actualDx = nextX - u.PositionX;
            float actualDz = nextZ - u.PositionZ;
            distanceMoved = (float)Math.Sqrt(actualDx * actualDx + actualDz * actualDz);
            if (distanceMoved <= 0.0001f) return false;

            // Lei FFT de Altura na Movimentação: bloqueia escalar paredão > JumpHeight (exceto com Float/Antigravidade!)
            float nextElev = TerrainMap != null || ElevationSampler != null ? SampleArenaElevation(nextX, nextZ) : u.ElevationY;
            float climbDelta = nextElev - u.ElevationY;
            bool isFloating = u.HasStatus(StatusEffectType.Float);
            if (!isFloating && climbDelta > u.JumpHeight + 0.05f)
            {
                distanceMoved = 0f;
                return false;
            }

            // Subir terreno inclinado consome +35% Move Points (exceto com Float/Antigravidade, que flutua sobre qualquer altura!)
            float slopeCostMult = (!isFloating && climbDelta > 0.05f) ? 1.35f : 1.0f;
            float mpCost = distanceMoved * u.MoveCostPerMeter * slopeCostMult;
            if (mpCost > u.MovePoints + 0.01f && u.MoveCostPerMeter > 0f)
            {
                float ratio = Math.Max(0f, u.MovePoints / Math.Max(0.001f, mpCost));
                nextX = u.PositionX + actualDx * ratio;
                nextZ = u.PositionZ + actualDz * ratio;
                distanceMoved *= ratio;
                mpCost = u.MovePoints;
                if (distanceMoved <= 0.0001f) return false;
                nextElev = TerrainMap != null || ElevationSampler != null ? SampleArenaElevation(nextX, nextZ) : u.ElevationY;
            }

            u.PositionX = nextX;
            u.PositionZ = nextZ;
            u.ElevationY = nextElev;
            if (TerrainMap != null) u.InWater = TerrainMap.IsInWater(u.PositionX, u.PositionZ);
            u.FacingYawDeg = ComputeYawTowards(0f, 0f, actualDx, actualDz, u.FacingYawDeg);
            u.MovePoints = Math.Max(0f, u.MovePoints - mpCost);
            u.MovedThisTick = true;

            // Andar cancela cast em andamento (regra clássica FFXI!)
            if (u.ActiveCast != null)
            {
                Log($"{u.Name} moveu-se e interrompeu a conjuração de {u.ActiveCast.SpellName}.");
                u.ActiveCast = null;
            }

            return true;
        }

        private bool MoveTowardsTarget(FFXICombatant mover, FFXICombatant target, float dt, float desiredRange)
        {
            float dist = Distance2D(mover, target);
            if (dist <= desiredRange) return false;
            float dx = target.PositionX - mover.PositionX;
            float dz = target.PositionZ - mover.PositionZ;
            float stepCap = Math.Min(dt, (dist - desiredRange + 0.05f) / Math.Max(0.5f, mover.MoveSpeedMetersPerSec));
            return TryMoveCombatant(mover.UnitId, dx, dz, stepCap, out _);
        }

        private bool MoveAwayFromTarget(FFXICombatant mover, FFXICombatant threat, float dt)
        {
            float dx = mover.PositionX - threat.PositionX;
            float dz = mover.PositionZ - threat.PositionZ;
            if (dx * dx + dz * dz < 0.01f) { dx = 1f; dz = 0f; }
            return TryMoveCombatant(mover.UnitId, dx, dz, dt, out _);
        }

        public void Tick(float dt)
        {
            if (dt <= 0f || IsTacticalPaused) return;

            // Contagem dos 3 rounds de unidades caídas (Lei FFT)
            _downedRoundTimer += dt;
            while (_downedRoundTimer >= SecondsPerDownedRound)
            {
                _downedRoundTimer -= SecondsPerDownedRound;
                AdvanceDownedCounters();
            }

            // Avança Campos Persistentes no Chão, Orbes/Vórtices e Hazards Elementais (estilo PoE 2)
            FieldEntities.Tick(dt, Combatants, (owner, enemy, tickDmg, elem, label, tickStatus) =>
            {
                if (enemy == null || !enemy.IsAlive) return;
                var src = owner ?? Combatants.Find(u => u.IsPlayerTeam && u.IsAlive);
                ApplyDamage(src, enemy, tickDmg, isPhysical: false, ignoreShadows: true, element: elem, skillId: label);
                if (tickStatus != StatusEffectType.None && enemy.IsAlive)
                    ApplyOrRefreshStatus(enemy, tickStatus, 4.5f);
            });

            TickVoidSpecters(dt);

            foreach (var c in Combatants)
            {
                if (!c.IsAlive) continue;

                c.MovedThisTick = false;
                c.Enmity.Tick(dt);
                c.SkillchainState.Tick(dt);
                c.TickSkillCooldowns(dt);
                TickStatuses(c, dt);
                TickGearPassiveRegen(c, dt);
                if (!c.IsAlive) continue;

                if (c.AiActionCooldown > 0f)
                    c.AiActionCooldown = Math.Max(0f, c.AiActionCooldown - dt);

                // Stop / Petrify / Sleep / Stun congelam todas as ações e timers!
                if (c.HasStatus(StatusEffectType.Stop) || c.HasStatus(StatusEffectType.Petrify) ||
                    c.HasStatus(StatusEffectType.Sleep) || c.HasStatus(StatusEffectType.Stun))
                    continue;

                // Resolve magia em conjuração (Precast -> Midcast!)
                if (c.ActiveCast != null)
                {
                    c.ActiveCast.CastTimeRemaining -= dt;
                    if (c.ActiveCast.CastTimeRemaining <= 0f)
                    {
                        var cast = c.ActiveCast;
                        c.ActiveCast = null;
                        c.GearSwap.SwapTo(EquipsetContext.Midcast, null, ref c.Tp);
                        CastElementalMagic(c.UnitId, cast.TargetId, cast.Element, cast.BaseSpellDamage, cast.MpCost);
                        c.GearSwap.SwapTo(c.IsEngaged ? EquipsetContext.TpEngaged : EquipsetContext.Idle, null, ref c.Tp);
                    }
                    continue;
                }

                // 0. Dash/Glide visível em andamento (substitui teleporte seco/invisível das criaturas!)
                if (c.IsVisibleDashing)
                {
                    c.DashElapsed += dt;
                    float t01 = c.DashDuration > 0.01f ? Math.Min(1f, c.DashElapsed / c.DashDuration) : 1f;
                    float smooth = t01 * t01 * (3f - 2f * t01);
                    float nextX = c.DashStartX + (c.DashEndX - c.DashStartX) * smooth;
                    float nextZ = c.DashStartZ + (c.DashEndZ - c.DashStartZ) * smooth;
                    c.FacingYawDeg = ComputeYawTowards(c.PositionX, c.PositionZ, c.DashEndX, c.DashEndZ, c.FacingYawDeg);
                    c.PositionX = nextX;
                    c.PositionZ = nextZ;
                    c.ElevationY = SampleArenaElevation(nextX, nextZ);
                    if (TerrainMap != null) c.InWater = TerrainMap.IsInWater(nextX, nextZ);
                    c.MovedThisTick = true;
                    if (t01 >= 1f)
                    {
                        c.IsVisibleDashing = false;
                        var primaryFoe = FindNearestAliveOpponent(c);
                        if (primaryFoe != null)
                            c.FacingYawDeg = ComputeYawTowards(c.PositionX, c.PositionZ, primaryFoe.PositionX, primaryFoe.PositionZ, c.FacingYawDeg);
                    }
                    continue;
                }

                // 1. IA DOS MONSTROS: Sentidos de Aggro + Topo da Enmity + Perseguição de Ranged + TP Moves + Spike Flail
                if (!c.IsPlayerTeam)
                {
                    RunMonsterAiStep(c, dt);
                }
                // 2. IA DOS TRUSTS ALIADOS: Melee cola no monstro; Ranged/Magos mantêm distância; Tank segura Enmity
                else if (c.Role != TrustAiRole.PlayerControlled)
                {
                    RunTrustAiStep(c, dt);
                }

                // 3. CICLO AUTO-APPROACH (Lógica de Combate) + NORMAL HIT AUTOMÁTICO CONTÍNUO
                if (c.IsEngaged && !string.IsNullOrEmpty(c.EngagedTargetId))
                {
                    var target = Get(c.EngagedTargetId);
                    if (target == null || !target.IsAlive)
                    {
                        if (c.Role == TrustAiRole.PlayerControlled && CombatLogicSettings.Active.AutoTargetNextEnemyOnKill)
                        {
                            var nextEnemy = FindNearestAliveOpponent(c);
                            if (nextEnemy != null)
                            {
                                c.EngagedTargetId = nextEnemy.UnitId;
                                c.IsEngaged = true;
                                c.AutoApproachEngagedTarget = CombatLogicSettings.Active.ClickEnemyAutoApproachAndAttack;
                                c.AutoAttackTimer = Math.Min(c.AutoAttackTimer <= 0f ? 0.12f : c.AutoAttackTimer, 0.15f);
                                OnLeaderAutoRetargeted?.Invoke(nextEnemy.UnitId);
                                Log($"{c.Name} avançou automaticamente para o próximo alvo: {nextEnemy.Name}!");
                                target = nextEnemy;
                            }
                        }

                        if (target == null || !target.IsAlive)
                        {
                            c.IsEngaged = false;
                            c.AutoApproachEngagedTarget = false;
                            c.GearSwap.SwapTo(EquipsetContext.Idle, null, ref c.Tp);
                            continue;
                        }
                    }

                    float dist = Distance2D(c, target);
                    float effRange = GetEffectiveAttackRange(c, target);
                    var posAdv = EvaluateTacticalAdvantage(c, target);
                    bool canStrikeVertically = c.IsRangedArchetype || posAdv.CanMeleeReachVertically;

                    // Lógica de Combate: clicar no monstro faz o herói correr até o alcance real e atacar automaticamente!
                    if (c.Role == TrustAiRole.PlayerControlled && c.AutoApproachEngagedTarget && dist > effRange * 0.94f)
                    {
                        // Garante que a perseguição ao alvo clicado nunca trave no meio do caminho por falta de MovePoints
                        if (c.MovePoints < 4.0f)
                            c.MovePoints = Math.Min(c.MaxMovePoints, Math.Max(c.MovePoints + c.MoveRegenPerSecond * dt * 2.5f, 6.0f));
                        float desiredStop = Math.Max(0.95f, effRange * 0.80f);
                        MoveTowardsTarget(c, target, dt, desiredStop);
                        dist = Distance2D(c, target);
                        posAdv = EvaluateTacticalAdvantage(c, target);
                        canStrikeVertically = c.IsRangedArchetype || posAdv.CanMeleeReachVertically;
                    }

                    if (dist <= effRange + 0.08f && canStrikeVertically)
                    {
                        c.FacingYawDeg = ComputeYawTowards(c.PositionX, c.PositionZ, target.PositionX, target.PositionZ, c.FacingYawDeg);
                        float timeRate = c.HasStatus(StatusEffectType.Slow) ? 0.50f : (c.HasStatus(StatusEffectType.Haste) ? 1.25f : 1.0f);
                        float gearAtkSpeedMult = 1.0f + EvaluateCombatantGear(c).BonusAttackSpeedPercent;
                        float globalPlayerAtkScale = c.Role == TrustAiRole.PlayerControlled
                            ? CombatEarlyGameBalanceSystem.GlobalHeroAttackSpeedMultiplier
                            : 1.0f;
                        c.AutoAttackTimer -= dt * timeRate * gearAtkSpeedMult * globalPlayerAtkScale * CombatTuning.BaseAttackSpeedMultiplier; // t679u: +50% base (heróis e monstros)
                        if (c.AutoAttackTimer <= 0f)
                        {
                            ExecuteAutoAttack(c, target);
                            var delayRes = DelayAndHasteCalculator.Compute(c.WeaponDelay, c.Haste, c.IsDualWielding);
                            c.AutoAttackTimer = Math.Max(0.28f, delayRes.FinalDelaySeconds);
                        }
                    }
                }

                // 4. Regeneração fluida de Move Points (sem travar movimentação na arena)
                if (!c.MovedThisTick && c.MovePoints < c.MaxMovePoints)
                {
                    float regenMult = c.IsEngaged ? 1.0f : 1.5f;
                    c.MovePoints = Math.Min(c.MaxMovePoints, c.MovePoints + c.MoveRegenPerSecond * regenMult * dt);
                }
            }
        }

        private FFXICombatant FindNearestAliveOpponent(FFXICombatant unit)
        {
            if (unit == null) return null;
            FFXICombatant best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < Combatants.Count; i++)
            {
                var cand = Combatants[i];
                if (cand == null || !cand.IsAlive || cand.IsPlayerTeam == unit.IsPlayerTeam) continue;
                float d = Distance2D(unit, cand);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = cand;
                }
            }
            return best;
        }

        private void EmitMonsterActionEvent(
            FFXICombatant monster,
            FFXICombatant target,
            string animationClip,
            string skillId = "",
            string vfxCueId = "",
            ElementType element = ElementType.Physical,
            bool isTelegraphStart = false)
        {
            if (monster == null || monster.IsPlayerTeam) return;
            PendingMonsterActionEvents.Add(new MonsterCombatActionEvent
            {
                MonsterUnitId = monster.UnitId,
                MonsterProfileId = monster.MonsterProfileId,
                TargetUnitId = target != null ? target.UnitId : "",
                SkillId = skillId ?? "",
                AnimationClip = animationClip ?? "Attack",
                VfxCueId = vfxCueId ?? "",
                Element = element,
                IsTelegraphStart = isTelegraphStart
            });
            if (PendingMonsterActionEvents.Count > 64)
                PendingMonsterActionEvents.RemoveAt(0);
        }

        private static float GetMonsterSkillCooldown(FFXICombatant monster, string skillId)
        {
            if (monster?.MonsterSkillCooldowns == null || string.IsNullOrEmpty(skillId)) return 0f;
            return monster.MonsterSkillCooldowns.TryGetValue(skillId, out float cd) ? cd : 0f;
        }

        private static void TickMonsterSkillCooldowns(FFXICombatant monster, float dt)
        {
            if (monster?.MonsterSkillCooldowns == null || monster.MonsterSkillCooldowns.Count == 0) return;
            var keys = new List<string>(monster.MonsterSkillCooldowns.Keys);
            foreach (var k in keys)
            {
                float next = monster.MonsterSkillCooldowns[k] - dt;
                if (next <= 0f) monster.MonsterSkillCooldowns.Remove(k);
                else monster.MonsterSkillCooldowns[k] = next;
            }
        }

        private void ApplyOrRefreshStatus(FFXICombatant unit, StatusEffectType type, float duration)
        {
            if (unit == null || type == StatusEffectType.None || duration <= 0f) return;
            if (unit.IsPlayerTeam && InvulnerabilityGuard.IsInvulnerable && EnemyCombatBarRules.IsDebuffStatus(type)) return;
            if (PotionBuffSystem.IsDebuff(type))
            {
                var targetGear = EvaluateCombatantGear(unit);
                if (GearPassiveEffectsEngine.IsStatusBlockedByGear(targetGear, type, _rng))
                {
                    Log($"RESISTÊNCIA DE EQUIPAMENTO! {unit.Name} resistiu a {type}!");
                    return;
                }
            }
            if (unit.Statuses == null) unit.Statuses = new List<ActiveStatusEffect>();
            var existing = unit.Statuses.Find(s => s.Type == type);
            if (existing != null)
                existing.RemainingSeconds = Math.Max(existing.RemainingSeconds, duration);
            else
                unit.Statuses.Add(new ActiveStatusEffect { Type = type, RemainingSeconds = duration });
        }

        private void TickGearPassiveRegen(FFXICombatant u, float dt)
        {
            if (u == null || !u.IsAlive) return;
            // Regen passiva de equipamento não se aplica ao grupo do jogador (HP/MP nunca enchem sozinhos).
            if (u.IsPlayerTeam) return;
            var gear = EvaluateCombatantGear(u);
            if (gear.FlatHpRegenPerRound <= 0 && gear.PercentHpRegenPerRound <= 0f && gear.PercentMpRegenPerRound <= 0f)
                return;

            u.GearRegenTimer += dt;
            if (u.GearRegenTimer < 3.0f) return;
            u.GearRegenTimer -= 3.0f;

            int hpGain = gear.FlatHpRegenPerRound + (int)Math.Round(u.MaxHp * gear.PercentHpRegenPerRound);
            if (hpGain > 0 && u.CurrentHp < u.MaxHp)
            {
                int actual = Math.Min(hpGain, u.MaxHp - u.CurrentHp);
                u.CurrentHp += actual;
                EmitDamagePopup(u, null, actual, ElementType.Light, isHeal: true);
            }
            int mpGain = (int)Math.Round(u.MaxMp * gear.PercentMpRegenPerRound);
            if (mpGain > 0 && u.CurrentMp < u.MaxMp)
            {
                u.CurrentMp = Math.Min(u.MaxMp, u.CurrentMp + mpGain);
            }
        }

        private void RunMonsterAiStep(FFXICombatant monster, float dt)
        {
            TickMonsterSkillCooldowns(monster, dt);

            string topHate = monster.Enmity.GetTopHateUnitId(id => { var u = Get(id); return u != null && u.IsAlive; });
            if (!string.IsNullOrEmpty(topHate))
            {
                monster.EngagedTargetId = topHate;
                monster.IsEngaged = true;
            }
            else if (!monster.IsEngaged)
            {
                // Checa os 5 Sentidos dos Monstros (Visão, Som, Magia, Sangue <75% HP, Cheiro)
                foreach (var hero in Combatants)
                {
                    if (!hero.IsPlayerTeam || !hero.IsAlive) continue;
                    var (detected, sense) = FFXIEnvironmentAndPhysicsSystem.CheckMonsterAggroDetection(
                        monster.MonsterSenses,
                        monster.PositionX, monster.PositionZ, monster.FacingYawDeg,
                        hero.PositionX, hero.PositionZ,
                        hero.MaxHp > 0 ? (float)hero.CurrentHp / hero.MaxHp : 1f,
                        hero.IsSneaking,
                        hero.ActiveCast != null,
                        hero.InWater);
                    if (detected)
                    {
                        monster.Enmity.AddEnmity(hero.UnitId, 300f, 500f);
                        monster.EngagedTargetId = hero.UnitId;
                        monster.IsEngaged = true;
                        Log($"[Aggro · {sense}] {monster.Name} detectou {hero.Name}!");
                        break;
                    }
                }
            }

            if (!monster.IsEngaged || string.IsNullOrEmpty(monster.EngagedTargetId))
            {
                monster.AiState = MonsterAiState.PatrolIdle;
                return;
            }
            var target = Get(monster.EngagedTargetId);
            if (target == null || !target.IsAlive)
            {
                monster.AiState = MonsterAiState.PatrolIdle;
                return;
            }

            // 1. Resolve Telegrafia de Habilidade Especial em andamento (pausa o monstro para o jogador reagir!)
            if (monster.ActiveTelegraph != null)
            {
                monster.AiState = MonsterAiState.TelegraphingSkill;
                monster.FacingYawDeg = ComputeYawTowards(monster.PositionX, monster.PositionZ, target.PositionX, target.PositionZ, monster.FacingYawDeg);
                monster.ActiveTelegraph.RemainingSeconds -= dt;
                if (monster.ActiveTelegraph.RemainingSeconds <= 0f)
                {
                    var finishedTele = monster.ActiveTelegraph;
                    monster.ActiveTelegraph = null;
                    var teleTarget = Get(finishedTele.TargetUnitId);
                    if (teleTarget == null || !teleTarget.IsAlive) teleTarget = target;
                    ExecuteMonsterProfileSkill(monster, finishedTele.Skill, teleTarget);
                }
                return;
            }

            var prof = MonsterBattleCatalog.Get(monster.MonsterProfileId);
            float hpFrac = monster.MaxHp > 0 ? (float)monster.CurrentHp / monster.MaxHp : 1f;
            float dist = Distance2D(monster, target);

            // 2. Arquétipo FloatingEyeCaster (Olho Abissal): Void Blink se Melee colar <3.2m + busca Platô Elevado!
            if (prof != null && prof.Archetype == MonsterArchetypeKind.FloatingEyeCaster)
            {
                var blinkSkill = prof.Skills.Find(s => s.TargetKind == MonsterSkillTargetKind.BlinkToHighGround);
                if (blinkSkill != null && GetMonsterSkillCooldown(monster, blinkSkill.SkillId) <= 0f)
                {
                    FFXICombatant closeThreat = null;
                    foreach (var hero in Combatants)
                    {
                        if (!hero.IsPlayerTeam || !hero.IsAlive) continue;
                        if (Distance2D(monster, hero) <= blinkSkill.RangeMeters)
                        {
                            closeThreat = hero;
                            break;
                        }
                    }
                    if (closeThreat != null)
                    {
                        ExecuteMonsterProfileSkill(monster, blinkSkill, closeThreat);
                        return;
                    }
                }

                if (TerrainMap != null && monster.ElevationY < 1.5f)
                {
                    ArenaTerrainZone bestPlateau = FindBestHighGroundPlateauForEscape(monster, target);
                    if (bestPlateau != null)
                    {
                        monster.AiState = MonsterAiState.SeekingHighGround;
                        TryMoveCombatant(monster.UnitId, bestPlateau.CenterX - monster.PositionX, bestPlateau.CenterZ - monster.PositionZ, dt, out _);
                    }
                }
                else if (dist < 5.0f && monster.MovePoints > 1.0f)
                {
                    monster.AiState = MonsterAiState.SeekingHighGround;
                    MoveAwayFromTarget(monster, target, dt);
                }
                else if (dist > monster.AttackRange - 0.5f)
                {
                    monster.AiState = MonsterAiState.PursuingTarget;
                    MoveTowardsTarget(monster, target, dt, Math.Max(6.0f, monster.AttackRange - 1.5f));
                }
                else
                {
                    monster.AiState = hpFrac <= 0.35f ? MonsterAiState.EnragedPhase2 : MonsterAiState.PursuingTarget;
                }
                dist = Distance2D(monster, target);
            }
            else
            {
                monster.AiState = hpFrac <= 0.35f ? MonsterAiState.EnragedPhase2 : MonsterAiState.PursuingTarget;
                // Se o alvo (ex: Mago/Arqueiro) está longe ou no terreno alto, o monstro PERSEGUE (e contorna pela rampa se paredão bloquear)!
                var monsterAdvMove = EvaluateTacticalAdvantage(monster, target);
                bool canStrikeVertMove = monster.IsRangedArchetype || monsterAdvMove.CanMeleeReachVertically;
                if (dist > monster.AttackRange - 0.15f || !canStrikeVertMove)
                {
                    bool moved = MoveTowardsTarget(monster, target, dt, Math.Max(0.8f, monster.AttackRange - 0.3f));
                    if (!moved && TerrainMap != null)
                    {
                        ArenaTerrainZone bestRamp = null;
                        float bestScore = float.MaxValue;
                        foreach (var z in TerrainMap.Zones)
                        {
                            if (z.Kind != ArenaTerrainZoneKind.AccessRamp) continue;
                            float dx = z.RampEndX - target.PositionX;
                            float dz = z.RampEndZ - target.PositionZ;
                            float score = dx * dx + dz * dz;
                            if (score < bestScore) { bestScore = score; bestRamp = z; }
                        }
                        if (bestRamp != null)
                        {
                            float rampDist = (float)Math.Sqrt((bestRamp.RampStartX - monster.PositionX) * (bestRamp.RampStartX - monster.PositionX) +
                                                              (bestRamp.RampStartZ - monster.PositionZ) * (bestRamp.RampStartZ - monster.PositionZ));
                            float goalX = rampDist > 1.5f ? bestRamp.RampStartX : bestRamp.RampEndX;
                            float goalZ = rampDist > 1.5f ? bestRamp.RampStartZ : bestRamp.RampEndZ;
                            TryMoveCombatant(monster.UnitId, goalX - monster.PositionX, goalZ - monster.PositionZ, dt, out _);
                        }
                    }
                    dist = Distance2D(monster, target);
                }
            }

            var monsterAdv = EvaluateTacticalAdvantage(monster, target);
            bool canStrikeVert = monster.IsRangedArchetype || monsterAdv.CanMeleeReachVertically;

            // 3. Regra FFXI: Dragão/Wyrm com alvo principal nas COSTAS dispara SPIKE FLAIL!
            if (canStrikeVert && monster.HasTailSpikeFlail && monster.AiActionCooldown <= 0f && dist <= Math.Max(6.5f, monster.AttackRange + 2.5f))
            {
                var arc = FFXIEnvironmentAndPhysicsSystem.ComputeFreeRoamArc(
                    target.PositionX, target.PositionZ,
                    monster.PositionX, monster.PositionZ, monster.FacingYawDeg);
                if (arc == RelativeArc.Back)
                {
                    var flailSkill = prof?.Skills.Find(s => s.IsTailBackPunisher);
                    if (flailSkill != null && GetMonsterSkillCooldown(monster, flailSkill.SkillId) <= 0f)
                        ExecuteMonsterProfileSkill(monster, flailSkill, target);
                    else
                        ExecuteMonsterSpikeFlail(monster);
                    monster.AiActionCooldown = 8f;
                    return;
                }
            }

            // 4. Seleção Inteligente das 12 Habilidades Exclusivas de Batalha (Perfil de Monstro)
            if (prof != null && monster.AiActionCooldown <= 0f)
            {
                MonsterSkillDefinition chosen = SelectBestMonsterProfileSkill(monster, prof, target, dist, hpFrac, canStrikeVert);
                if (chosen != null)
                {
                    if (chosen.TelegraphSeconds > 0.01f)
                    {
                        monster.ActiveTelegraph = new PendingMonsterTelegraph
                        {
                            Skill = chosen,
                            TargetUnitId = target.UnitId,
                            RemainingSeconds = chosen.TelegraphSeconds
                        };
                        monster.AiState = MonsterAiState.TelegraphingSkill;
                        monster.FacingYawDeg = ComputeYawTowards(monster.PositionX, monster.PositionZ, target.PositionX, target.PositionZ, monster.FacingYawDeg);
                        if (!string.IsNullOrEmpty(chosen.TelegraphWarningText))
                            Log(chosen.TelegraphWarningText);
                        EmitMonsterActionEvent(monster, target, "Skill", chosen.SkillId, chosen.VfxCueId, chosen.Element, isTelegraphStart: true);
                    }
                    else
                    {
                        ExecuteMonsterProfileSkill(monster, chosen, target);
                    }
                    return;
                }
            }

            // 5. Fallback genérico FFXI de TP dos Monstros (para monstros sem perfil customizado):
            // abaixo de 25% HP dispara TP Move IMEDIATAMENTE ao atingir 1000 TP!
            bool below25Hp = hpFrac <= 0.25f;
            int tpThreshold = below25Hp ? 1000 : 1500;
            if (canStrikeVert && monster.Tp >= tpThreshold && dist <= monster.AttackRange + 2.0f &&
                monster.AiActionCooldown <= 0f && !monster.IsSkillOnCooldown("monster_tp_move"))
            {
                ExecuteMonsterTpMove(monster, target);
                monster.StartSkillCooldown("monster_tp_move", below25Hp ? 14f : 20f);
                monster.AiActionCooldown = below25Hp ? 3.5f : 6.0f;
            }
        }

        private ArenaTerrainZone FindBestHighGroundPlateauForEscape(FFXICombatant monster, FFXICombatant threat)
        {
            if (TerrainMap == null) return null;
            ArenaTerrainZone best = null;
            float bestScore = float.MinValue;
            foreach (var z in TerrainMap.Zones)
            {
                if (z.Kind != ArenaTerrainZoneKind.HighGroundPlateau) continue;
                float dxT = z.CenterX - threat.PositionX;
                float dzT = z.CenterZ - threat.PositionZ;
                float distFromThreat = (float)Math.Sqrt(dxT * dxT + dzT * dzT);
                float score = distFromThreat + z.ElevationY * 2.5f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = z;
                }
            }
            return best;
        }

        private MonsterSkillDefinition SelectBestMonsterProfileSkill(
            FFXICombatant monster,
            MonsterBattleProfile prof,
            FFXICombatant target,
            float dist,
            float hpFrac,
            bool canStrikeVert)
        {
            MonsterSkillDefinition best = null;
            int bestPriority = int.MinValue;

            foreach (var s in prof.Skills)
            {
                if (s.IsTailBackPunisher || s.TargetKind == MonsterSkillTargetKind.BlinkToHighGround) continue;
                if (hpFrac > s.TriggerBelowHpFraction) continue;
                if (monster.Tp < s.MinTpCost) continue;
                if (GetMonsterSkillCooldown(monster, s.SkillId) > 0f) continue;

                if (s.TargetKind != MonsterSkillTargetKind.SelfBuff)
                {
                    if (dist > s.RangeMeters + 0.5f) continue;
                    if (!s.IsMagical && !monster.IsRangedArchetype && !canStrikeVert) continue;
                }

                int priority = 10;
                if (s.TriggerBelowHpFraction <= 0.35f) priority = 100;       // Ultimates de Fase Crítica!
                else if (s.TargetKind == MonsterSkillTargetKind.SelfBuff) priority = 75; // Defesa/Cura tática!
                else if (s.TelegraphSeconds > 0f) priority = 50;             // Golpe assinatura telegrafado!
                else if (s.KnockbackMeters > 0f) priority = 35;

                if (priority > bestPriority)
                {
                    bestPriority = priority;
                    best = s;
                }
            }
            return best;
        }

        /// <summary>
        /// Dispara imediatamente uma habilidade catalogada de monstro (usado pela IA e disponível para testes determinísticos).
        /// </summary>
        public bool TryExecuteMonsterSkillNow(string monsterUnitId, string skillId, string targetUnitId = null)
        {
            var monster = Get(monsterUnitId);
            if (monster == null || !monster.IsAlive) return false;
            var prof = MonsterBattleCatalog.Get(monster.MonsterProfileId);
            var skill = prof?.Skills.Find(s => string.Equals(s.SkillId, skillId, StringComparison.OrdinalIgnoreCase));
            if (skill == null) return false;
            var target = !string.IsNullOrEmpty(targetUnitId)
                ? Get(targetUnitId)
                : Combatants.Find(c => c.IsPlayerTeam && c.IsAlive);
            ExecuteMonsterProfileSkill(monster, skill, target);
            return true;
        }

        private void ExecuteMonsterProfileSkill(FFXICombatant monster, MonsterSkillDefinition skill, FFXICombatant primaryTarget)
        {
            if (monster == null || skill == null || !monster.IsAlive) return;

            monster.Tp = Math.Max(0, monster.Tp - skill.MinTpCost);
            monster.MonsterSkillCooldowns[skill.SkillId] = skill.CooldownSeconds;
            monster.AiActionCooldown = Math.Max(2.2f, Math.Min(4.5f, skill.CooldownSeconds * 0.38f));
            var delayRes = DelayAndHasteCalculator.Compute(monster.WeaponDelay, monster.Haste, monster.IsDualWielding);
            monster.AutoAttackTimer = Math.Max(1.6f, delayRes.FinalDelaySeconds);

            EmitMonsterActionEvent(monster, primaryTarget, "Skill", skill.SkillId, skill.VfxCueId, skill.Element, isTelegraphStart: false);

            // A) Self Buffs embutidos (ex: Carapaça Férrea ou Overdrive Haste)
            if (skill.InflictsSelfStatus != StatusEffectType.None)
                ApplyOrRefreshStatus(monster, skill.InflictsSelfStatus, skill.SelfStatusDuration);
            if (skill.InflictsSelfStatus2 != StatusEffectType.None)
                ApplyOrRefreshStatus(monster, skill.InflictsSelfStatus2, skill.SelfStatusDuration);

            // B) Reposicionamento Dimensional: se teleporte seco estiver desligado na Lógica de Combate,
            // usa Dash/Glide VISÍVEL e rastreável (máx 5.5m) para a criatura NUNCA sumir instantaneamente da tela!
            if (skill.TargetKind == MonsterSkillTargetKind.BlinkToHighGround)
            {
                float destX = -monster.PositionX * 0.55f;
                float destZ = -monster.PositionZ * 0.55f;
                var plateau = primaryTarget != null ? FindBestHighGroundPlateauForEscape(monster, primaryTarget) : null;
                if (plateau != null)
                {
                    destX = plateau.CenterX;
                    destZ = plateau.CenterZ;
                }
                else
                {
                    float len = (float)Math.Sqrt(destX * destX + destZ * destZ);
                    if (len < 1f) { destX = 6.0f; destZ = 2.5f; }
                    else { destX = destX / len * (ArenaRadius * 0.55f); destZ = destZ / len * (ArenaRadius * 0.55f); }
                }

                if (!CombatLogicSettings.Active.AllowMonsterInstantTeleport)
                {
                    // Limita deslocamento para permanecer visível no campo de visão da câmera e executa Dash suave!
                    float dx = destX - monster.PositionX;
                    float dz = destZ - monster.PositionZ;
                    float dLen = (float)Math.Sqrt(dx * dx + dz * dz);
                    // Se o monstro já estiver em cima do platô escolhido, desliza 4.0m para o lado/longe da ameaça!
                    if (dLen < 1.0f)
                    {
                        float ex = primaryTarget != null ? (monster.PositionX - primaryTarget.PositionX) : -monster.PositionX;
                        float ez = primaryTarget != null ? (monster.PositionZ - primaryTarget.PositionZ) : -monster.PositionZ;
                        float eLen = (float)Math.Sqrt(ex * ex + ez * ez);
                        if (eLen < 0.05f) { ex = 1f; ez = 0.5f; eLen = 1.12f; }
                        // Gira 35° para escapar tangencialmente dentro da arena
                        float nx = (ex / eLen) * 0.82f - (ez / eLen) * 0.57f;
                        float nz = (ex / eLen) * 0.57f + (ez / eLen) * 0.82f;
                        destX = monster.PositionX + nx * 4.0f;
                        destZ = monster.PositionZ + nz * 4.0f;
                        dx = destX - monster.PositionX;
                        dz = destZ - monster.PositionZ;
                        dLen = (float)Math.Sqrt(dx * dx + dz * dz);
                    }
                    const float maxVisibleDash = 5.5f;
                    if (dLen > maxVisibleDash && dLen > 0.01f)
                    {
                        destX = monster.PositionX + (dx / dLen) * maxVisibleDash;
                        destZ = monster.PositionZ + (dz / dLen) * maxVisibleDash;
                    }
                    float rDist = (float)Math.Sqrt((destX - ArenaCenterX) * (destX - ArenaCenterX) + (destZ - ArenaCenterZ) * (destZ - ArenaCenterZ));
                    if (rDist > ArenaRadius * 0.85f && rDist > 0.01f)
                    {
                        float s = (ArenaRadius * 0.85f) / rDist;
                        destX = ArenaCenterX + (destX - ArenaCenterX) * s;
                        destZ = ArenaCenterZ + (destZ - ArenaCenterZ) * s;
                    }
                    monster.IsVisibleDashing = true;
                    monster.DashStartX = monster.PositionX;
                    monster.DashStartZ = monster.PositionZ;
                    monster.DashEndX = destX;
                    monster.DashEndZ = destZ;
                    monster.DashElapsed = 0f;
                    monster.DashDuration = 0.65f;
                    Log($"[{skill.DisplayName}] {monster.Name} deslizou rapidamente pelo campo de batalha!");
                    return;
                }

                monster.PositionX = destX;
                monster.PositionZ = destZ;
                monster.ElevationY = SampleArenaElevation(destX, destZ);
                if (TerrainMap != null) monster.InWater = TerrainMap.IsInWater(destX, destZ);
                if (primaryTarget != null)
                    monster.FacingYawDeg = ComputeYawTowards(monster.PositionX, monster.PositionZ, primaryTarget.PositionX, primaryTarget.PositionZ, monster.FacingYawDeg);
                Log($"[{skill.DisplayName}] {monster.Name} piscou dimensionalmente para ({destX:0.0}, {destZ:0.0} · Alt +{monster.ElevationY:0.0}m)!");
                return;
            }

            // C) Habilidade puramente de SelfBuff + Cura (ex: Carapaça Férrea)
            if (skill.TargetKind == MonsterSkillTargetKind.SelfBuff)
            {
                int heal = skill.SelfHealPercent > 0f ? Math.Max(40, (int)Math.Round(monster.MaxHp * skill.SelfHealPercent)) : 0;
                if (heal > 0)
                {
                    monster.CurrentHp = Math.Min(monster.MaxHp, monster.CurrentHp + heal);
                    EmitDamagePopup(monster, monster, heal, ElementType.Light, isHeal: true, skillId: skill.SkillId);
                }
                Log($"[{skill.DisplayName}] {monster.Name} reforçou sua defesa ({skill.InflictsSelfStatus}/{skill.InflictsSelfStatus2}, +{heal} HP)!");
                return;
            }

            // D) Coleta alvos atingidos (SingleTarget, FrontalCone, RadialAroundSelf)
            var targets = new List<FFXICombatant>();
            if (skill.TargetKind == MonsterSkillTargetKind.SingleTarget)
            {
                if (primaryTarget != null && primaryTarget.IsAlive)
                    targets.Add(primaryTarget);
            }
            else if (skill.TargetKind == MonsterSkillTargetKind.RadialAroundSelf)
            {
                float rad = Math.Max(skill.AoeRadiusMeters, skill.RangeMeters);
                foreach (var hero in Combatants)
                {
                    if (hero.IsPlayerTeam && hero.IsAlive && Distance2D(monster, hero) <= rad + 0.25f)
                        targets.Add(hero);
                }
            }
            else if (skill.TargetKind == MonsterSkillTargetKind.FrontalCone)
            {
                if (primaryTarget != null)
                    monster.FacingYawDeg = ComputeYawTowards(monster.PositionX, monster.PositionZ, primaryTarget.PositionX, primaryTarget.PositionZ, monster.FacingYawDeg);
                float rad = Math.Max(skill.RangeMeters, skill.AoeRadiusMeters);
                float fwdRad = monster.FacingYawDeg * (float)(Math.PI / 180.0);
                float fx = (float)Math.Sin(fwdRad);
                float fz = (float)Math.Cos(fwdRad);
                foreach (var hero in Combatants)
                {
                    if (!hero.IsPlayerTeam || !hero.IsAlive) continue;
                    float d = Distance2D(monster, hero);
                    if (d > rad + 0.25f) continue;
                    if (d < 1.2f) { targets.Add(hero); continue; }
                    float nx = (hero.PositionX - monster.PositionX) / d;
                    float nz = (hero.PositionZ - monster.PositionZ) / d;
                    float dot = nx * fx + nz * fz;
                    if (dot >= 0.35f) // Cone frontal de ~140°
                        targets.Add(hero);
                }
            }

            if (skill.IsTailBackPunisher)
                Log($"SPIKE FLAIL! {monster.Name} disparou {skill.DisplayName} punindo quem atacou pelas costas!");
            else
                Log($"[{skill.DisplayName}] {monster.Name} desencadeou técnica ({ElementDisplayNames.Pt(skill.Element)}) em {targets.Count} alvo(s)!");

            bool hitAnyTarget = false;
            foreach (var hero in targets)
            {
                if (!hero.IsAlive) continue;
                if (skill.Element == ElementType.Earth && hero.HasStatus(StatusEffectType.Float))
                {
                    Log($"ANTIGRAVIDADE (FLOAT)! {hero.Name} esquivou da técnica terrestre {skill.DisplayName}!");
                    continue;
                }

                float waterBonus = (skill.Element == ElementType.Lightning && hero.InWater) ? 1.30f : 1.0f;
                var heroGear = EvaluateCombatantGear(hero);
                float baseElemResist = skill.Element != ElementType.Physical
                    ? hero.GetEffectiveElementalResistFraction(skill.Element)
                    : 0f;
                float totalElemResist = Math.Min(0.95f, Math.Max(-0.50f, baseElemResist + heroGear.AllElementalResistPercent));
                float resistMult = skill.Element != ElementType.Physical ? Math.Max(0.05f, 1f - totalElemResist) : 1.0f;
                if (baseElemResist >= 0.999f) resistMult = 0f;
                int raw = resistMult <= 0.001f
                    ? 0
                    : Math.Max(45, (int)Math.Round(monster.WeaponDamage * skill.DamageMultiplier * waterBonus * resistMult));
                bool ignoreShadows = skill.IsMagical || skill.TargetKind != MonsterSkillTargetKind.SingleTarget;
                bool isPoisonSkill = skill.InflictsStatus == StatusEffectType.Poison
                    || (!string.IsNullOrEmpty(skill.SkillId) && skill.SkillId.IndexOf("pois", StringComparison.OrdinalIgnoreCase) >= 0)
                    || (!string.IsNullOrEmpty(skill.SkillId) && skill.SkillId.IndexOf("venom", StringComparison.OrdinalIgnoreCase) >= 0);
                bool heroInvulnerable = hero.IsPlayerTeam && InvulnerabilityGuard.IsInvulnerable;
                if (raw > 0)
                {
                    ApplyDamage(monster, hero, raw, isPhysical: !skill.IsMagical, ignoreShadows: ignoreShadows,
                        element: skill.Element, isPoison: isPoisonSkill, skillId: skill.SkillId);
                    if (!heroInvulnerable)
                        hitAnyTarget = true;
                }
                else
                    EmitDamagePopup(hero, monster, 0, skill.Element, isDodge: true, skillId: skill.SkillId, customLabel: "IMUNE");

                if (hero.IsAlive)
                {
                    if (skill.RequiresTargetFacingFront)
                    {
                        if (!heroInvulnerable)
                        {
                            var heroView = FFXIEnvironmentAndPhysicsSystem.ComputeFreeRoamArc(
                                monster.PositionX, monster.PositionZ,
                                hero.PositionX, hero.PositionZ, hero.FacingYawDeg);
                            if (heroView == RelativeArc.Front)
                            {
                                ApplyOrRefreshStatus(hero, skill.InflictsStatus, skill.StatusDuration);
                                Log($"[OLHAR PETRIFICANTE] {hero.Name} encarou {monster.Name} de frente e sofreu {skill.InflictsStatus}!");
                            }
                            else
                            {
                                ApplyOrRefreshStatus(hero, StatusEffectType.Slow, skill.StatusDuration);
                                Log($"{hero.Name} virou o rosto a tempo — evitou {skill.InflictsStatus} (sofreu apenas Slow)!");
                            }
                        }
                    }
                    else if (skill.InflictsStatus != StatusEffectType.None)
                    {
                        ApplyOrRefreshStatus(hero, skill.InflictsStatus, skill.StatusDuration);
                    }

                    if (!heroInvulnerable)
                    {
                        if (skill.ManaDrain > 0)
                            hero.CurrentMp = Math.Max(0, hero.CurrentMp - skill.ManaDrain);
                        if (skill.TpDrain > 0)
                            hero.Tp = Math.Max(0, hero.Tp - skill.TpDrain);
                    }

                    if (skill.KnockbackMeters > 0.01f && hero.IsAlive)
                        ApplyPushDisplacementWithPhysics(monster, hero, skill.KnockbackMeters, isCriticalPush: false);
                }
            }

            if (hitAnyTarget && monster.IsAlive && skill.SelfHealPercent > 0f && skill.TargetKind != MonsterSkillTargetKind.SelfBuff)
            {
                int vampHeal = Math.Max(30, (int)Math.Round(monster.MaxHp * skill.SelfHealPercent));
                monster.CurrentHp = Math.Min(monster.MaxHp, monster.CurrentHp + vampHeal);
                EmitDamagePopup(monster, monster, vampHeal, ElementType.Light, isHeal: true, skillId: skill.SkillId);
            }
        }

        private void ExecuteMonsterSpikeFlail(FFXICombatant dragon)
        {
            dragon.Tp = Math.Max(0, dragon.Tp - 500);
            var delayRes = DelayAndHasteCalculator.Compute(dragon.WeaponDelay, dragon.Haste, dragon.IsDualWielding);
            dragon.AutoAttackTimer = Math.Max(1.8f, delayRes.FinalDelaySeconds);
            EmitMonsterActionEvent(dragon, null, "Skill", "ms_dragon_spike_flail", "mon_shock", ElementType.Physical);
            Log($"SPIKE FLAIL! {dragon.Name} chicoteou a cauda punindo quem atacou pelas costas!");
            foreach (var hero in Combatants)
            {
                if (!hero.IsPlayerTeam || !hero.IsAlive) continue;
                if (Distance2D(dragon, hero) <= 6.5f)
                {
                    int raw = Math.Max(80, (int)Math.Round(dragon.WeaponDamage * 2.4f));
                    ApplyDamage(dragon, hero, raw, isPhysical: true, ignoreShadows: false);
                }
            }
        }

        private void ExecuteMonsterTpMove(FFXICombatant monster, FFXICombatant primaryTarget)
        {
            float tpScale = 1.6f + ((Math.Min(3000, monster.Tp) - 1000) / 2000f) * 0.9f;
            monster.Tp = 0;
            var delayRes = DelayAndHasteCalculator.Compute(monster.WeaponDelay, monster.Haste, monster.IsDualWielding);
            monster.AutoAttackTimer = Math.Max(1.8f, delayRes.FinalDelaySeconds);
            int dmg = Math.Max(60, (int)Math.Round(monster.WeaponDamage * tpScale));
            EmitMonsterActionEvent(monster, primaryTarget, "Skill", "tp_move", "mon_shock", ElementType.Physical);
            Log($"[TP MOVE] {monster.Name} disparou {monster.MonsterTpMoveName} em {primaryTarget.Name}!");
            ApplyDamage(monster, primaryTarget, dmg, isPhysical: true, ignoreShadows: false);
        }

        private void ExecuteAutoAttack(FFXICombatant attacker, FFXICombatant target)
        {
            if (!attacker.IsPlayerTeam)
                EmitMonsterActionEvent(attacker, target, "Attack");
            else
                EmitCharacterMotionEvent(attacker, target, CharacterMotionEventKind.AutoAttack, "skill_basic_strike");
            var delayRes = DelayAndHasteCalculator.Compute(attacker.WeaponDelay, attacker.Haste, attacker.IsDualWielding);
            var adv = EvaluateTacticalAdvantage(attacker, target);
            var arc = adv.AttackArc;

            bool isSneakCrit = attacker.SneakAttackReady && arc == RelativeArc.Back;
            bool isTrick = attacker.TrickAttackReady;
            FFXICombatant trickAlly = isTrick ? FindAllyInFrontForTrickAttack(attacker, target) : null;

            // Vantagem real de Evasão/Acerto: Terreno Alto + bônus equilibrados de Esquiva/Precisão da Matriz Astral
            float astralHit = attacker?.AstralPassives != null ? attacker.AstralPassives.HitChanceBonus : 0f;
            float astralEvade = target?.AstralPassives != null ? target.AstralPassives.EvasionBonus : 0f;
            float hitChance = Math.Max(0.45f, Math.Min(1.0f, 1.0f + adv.HitChanceBonus + astralHit - adv.TargetEvasionBonus - astralEvade));
            if (!isSneakCrit && hitChance < 0.999f && _rng.NextDouble() > hitChance)
            {
                EmitDamagePopup(target, attacker, 0, ElementType.Physical, isDodge: true);
                Log($"[ESQUIVA · TERRENO ALTO] {target.Name} desviou do ataque de {attacker.Name} ({adv.SummaryTag})!");
                return;
            }

            // Rolagem randômica oficial e auditável: Frente/Lateral/Costas (%) + Crítico (% + Arremesso 1.5m/3.5m+ Monk!) + Dano na Cabeça (Headshot %)!
            var roll = FFXIEnvironmentAndPhysicsSystem.RollCombatImpact(new CombatImpactRollParams
            {
                AttackArc = arc,
                HeightDelta = adv.HeightDelta,
                IsFlankingPincer = adv.IsFlankingPincer,
                IsRangedOrPrecision = attacker.IsRangedArchetype,
                IsSneakBackGuaranteedCrit = isSneakCrit,
                IsMonkOrMartialArtist = attacker.EffectiveIsMonk,
                IsHeavyWeapon = attacker.IsTwoHanded || attacker.PhysicalWeaponType == PhysicalDamageType.Blunt,
                IsGiantBossTarget = target.HasTailSpikeFlail || target.MonsterFamily == MonsterFamilyKind.DragonOrWyrm,
                AttackerStr = attacker.Str,
                AttackerDex = attacker.Dex,
                TargetVit = target.Vit,
                TargetInWater = adv.TargetInWater
            }, _rng);
            LastImpactRoll = roll;
            LastCriticalKnockbackMeters = roll.CriticalKnockbackMeters;

            var attackerGear = EvaluateCombatantGear(attacker);
            int effAtk = attacker.Attack + (attackerGear.ConvertDefToOffense25Pct ? (int)Math.Round(attacker.Defense * 0.25f) : 0);
            int effDef = Math.Max(1, (int)Math.Round(target.Defense * Math.Max(0.15f, 1.0f - attackerGear.DefPenetrationPercent)));

            int baseDmg = FFXIDamageFormula.ComputePhysicalDamage(new PhysicalAttackParams
            {
                WeaponDamage = attacker.WeaponDamage,
                AttackerStr = attacker.Str,
                DefenderVit = target.Vit,
                AttackerAttack = effAtk,
                DefenderDefense = effDef,
                AttackerLevel = attacker.Level,
                DefenderLevel = target.Level,
                WscBonus = isSneakCrit ? attacker.Dex : 0,
                FtpMultiplier = 1f,
                IsCritical = false, // Multiplicador randômico real do Crítico (135%–175%) vem de roll.CombinedCritHeadMultiplier!
                IsTwoHanded = attacker.IsTwoHanded
            }, _rng);

            float physTypeMult = FFXIEnvironmentAndPhysicsSystem.ComputePhysicalTypeMultiplier(attacker.PhysicalWeaponType, target.MonsterFamily);
            float gearOffMult = 1.0f + attackerGear.PhysicalDamageBonusPercent;
            if (roll.IsCritical || isSneakCrit) gearOffMult += attackerGear.CritDamageBonusPercent;
            if (arc == RelativeArc.Back || arc == RelativeArc.Flank) gearOffMult += attackerGear.BackFlankDamageBonusPercent;
            if (target.MaxHp > 0 && (float)target.CurrentHp / target.MaxHp < 0.50f) gearOffMult += attackerGear.ExecuteBelow50HpBonusPercent;

            int finalDmg = Math.Max(1, (int)Math.Round(baseDmg * physTypeMult * roll.TotalMultiplier * gearOffMult));

            if (isSneakCrit)
            {
                attacker.SneakAttackReady = false;
                Log($"SNEAK ATTACK! {attacker.Name} acertou {target.Name} ({finalDmg} dano · {roll.BreakdownTag})!");
            }
            else if (roll.IsHeadshot || roll.IsCritical)
            {
                Log($"[{roll.BreakdownTag}] {attacker.Name} atingiu {target.Name} ({finalDmg} dano)!");
            }
            if (isTrick) attacker.TrickAttackReady = false;

            ApplyDamage(attacker, target, finalDmg, isPhysical: true, ignoreShadows: false, redirectEnmityToAlly: trickAlly,
                element: ElementType.Physical, isCritical: roll.IsCritical || isSneakCrit, isHeadshot: roll.IsHeadshot);
            if (roll.IsHeadshot && target.IsAlive)
                target.Tp = Math.Max(0, target.Tp - roll.HeadshotTpDrain);

            // Regra calibrada via Lógica de Combate: empurrão de crítico normal controlado (não quebra o ritmo do auto-attack!),
            // enquanto Empurrão explícito continua 3.5m+ e AutoChaseAfterKnockback acompanha automaticamente!
            float baseCritKb = roll.CriticalKnockbackMeters > 0.01f
                ? (attacker.EffectiveIsMonk
                    ? Math.Max(CombatLogicSettings.Active.CritNormalHitKnockbackMeters, Math.Min(roll.CriticalKnockbackMeters, 1.40f))
                    : Math.Min(roll.CriticalKnockbackMeters, CombatLogicSettings.Active.CritNormalHitKnockbackMeters))
                : 0f;
            float totalKnockback = baseCritKb > 0.01f
                ? baseCritKb + attackerGear.KnockbackBonusMeters
                : 0f;
            if (totalKnockback > 0.01f && target.IsAlive)
            {
                ApplyPushDisplacementWithPhysics(attacker, target, totalKnockback, isCriticalPush: true);
                if (attacker.Role == TrustAiRole.PlayerControlled && attacker.IsEngaged && CombatLogicSettings.Active.AutoChaseAfterKnockback)
                    attacker.AutoApproachEngagedTarget = true;
            }

            // Pulso Duplo (Armaduras T5/T6): chance de golpe adicional imediato!
            if (target.IsAlive && attackerGear.DoubleActionEchoChance > 0f && _rng.NextDouble() < attackerGear.DoubleActionEchoChance)
            {
                int pulseDmg = Math.Max(1, (int)Math.Round(finalDmg * 0.55f));
                ApplyDamage(attacker, target, pulseDmg, isPhysical: true, ignoreShadows: false, element: ElementType.Physical);
                Log($"PULSO DUPLO! {attacker.Name} disparou um golpe adicional ({pulseDmg} dano)!");
            }

            if (trickAlly != null)
                Log($"TRICK ATTACK! {attacker.Name} transferiu 100% da Enmity do golpe para {trickAlly.Name}!");

            attacker.Tp = Math.Min(DelayAndHasteCalculator.MaxTp, attacker.Tp + delayRes.FinalTpPerHit);
            // Regra FFXI: TP Feed reduzido por Subtle Blow (até 75%)!
            float subtleFactor = 1f - Math.Max(0f, Math.Min(75f, attacker.SubtleBlowPercent)) / 100f;
            int fedTp = Math.Max(5, (int)Math.Round(Math.Max(10, delayRes.FinalTpPerHit / 3f) * subtleFactor));
            target.Tp = Math.Min(DelayAndHasteCalculator.MaxTp, target.Tp + fedTp);
        }

        private FFXICombatant FindAllyInFrontForTrickAttack(FFXICombatant rogue, FFXICombatant enemy)
        {
            foreach (var ally in Combatants)
            {
                if (!ally.IsAlive || ally.IsPlayerTeam != rogue.IsPlayerTeam || ally.UnitId == rogue.UnitId) continue;
                if (FFXIEnvironmentAndPhysicsSystem.IsBehindAllyForTrickAttack(
                    rogue.PositionX, rogue.PositionZ, ally.PositionX, ally.PositionZ, enemy.PositionX, enemy.PositionZ))
                    return ally;
            }
            return null;
        }

        public SkillchainResolution ExecuteWeaponSkill(string attackerId, string targetId, string wsId)
        {
            var attacker = Get(attackerId);
            var target = Get(targetId);
            var ws = WeaponSkillCatalog.Get(wsId);
            if (attacker == null || target == null || ws == null || !attacker.IsAlive || !target.IsAlive)
                return default;
            if (attacker.Tp < DelayAndHasteCalculator.MinWsTp)
                return default;

            var adv = EvaluateTacticalAdvantage(attacker, target);
            float effRange = GetEffectiveAttackRange(attacker, target);
            float dist = Distance2D(attacker, target);
            if (dist > effRange + 1.2f)
            {
                Log($"{attacker.Name} está fora do alcance ({dist:0.0}m > {effRange:0.0}m) para usar {ws.Name}!");
                return default;
            }
            if (!attacker.IsRangedArchetype && ws.DamageType != WeaponSkillDamageType.Magical && !adv.CanMeleeReachVertically)
            {
                Log($"BLOQUEIO VERTICAL! {attacker.Name} (Alt {attacker.ElevationY:0.0}m) não alcança {target.Name} (Alt {target.ElevationY:0.0}m) em melee — suba pela rampa ou use ataque à distância!");
                return default;
            }

            var wsSet = attacker.GearSwap.GetSet(EquipsetContext.WeaponSkill);
            if (attacker.IsPlayerTeam)
                EmitCharacterMotionEvent(attacker, target, CharacterMotionEventKind.WeaponSkill, wsId);
            int effectiveTp = Math.Min(DelayAndHasteCalculator.MaxTp, attacker.Tp + wsSet.TpBonus);
            float ftp = ws.EvaluateFtp(effectiveTp);
            int wsc = ws.ComputeWsc(attacker.Str, attacker.Dex, attacker.Vit, attacker.Agi, attacker.Int, attacker.Mnd);

            var arc = adv.AttackArc;
            bool isSneakCrit = attacker.SneakAttackReady && arc == RelativeArc.Back;
            FFXICombatant trickAlly = attacker.TrickAttackReady ? FindAllyInFrontForTrickAttack(attacker, target) : null;
            attacker.SneakAttackReady = false;
            attacker.TrickAttackReady = false;

            // Rolagem randômica oficial de Direção (Frente/Lateral/Costas) + Crítico (c/ Arremesso 1.5m / 3.5m+ Monk!) + Cabeça (Headshot)!
            var roll = FFXIEnvironmentAndPhysicsSystem.RollCombatImpact(new CombatImpactRollParams
            {
                AttackArc = arc,
                HeightDelta = adv.HeightDelta,
                IsFlankingPincer = adv.IsFlankingPincer,
                IsRangedOrPrecision = attacker.IsRangedArchetype,
                IsSneakBackGuaranteedCrit = isSneakCrit,
                IsMonkOrMartialArtist = attacker.EffectiveIsMonk,
                IsHeavyWeapon = attacker.IsTwoHanded || attacker.PhysicalWeaponType == PhysicalDamageType.Blunt,
                IsGiantBossTarget = target.HasTailSpikeFlail || target.MonsterFamily == MonsterFamilyKind.DragonOrWyrm,
                AttackerStr = attacker.Str,
                AttackerDex = attacker.Dex,
                TargetVit = target.Vit,
                TargetInWater = adv.TargetInWater,
                IsMagicalSpell = ws.DamageType == WeaponSkillDamageType.Magical
            }, _rng);
            LastImpactRoll = roll;
            LastCriticalKnockbackMeters = roll.CriticalKnockbackMeters;

            var wsAttackerGear = EvaluateCombatantGear(attacker);
            bool wsIsMagical = ws.DamageType == WeaponSkillDamageType.Magical;
            int wsEffAtk = attacker.Attack + (wsAttackerGear.ConvertDefToOffense25Pct ? (int)Math.Round(attacker.Defense * 0.25f) : 0);
            int wsEffDef = Math.Max(1, (int)Math.Round(target.Defense * Math.Max(0.15f, 1.0f - (wsIsMagical ? wsAttackerGear.MDefPenetrationPercent : wsAttackerGear.DefPenetrationPercent))));

            int totalDmg = 0;
            for (int hit = 0; hit < Math.Max(1, ws.HitCount); hit++)
            {
                float hitFtp = (hit == 0 || ws.ReplicateFtpOnAllHits) ? ftp : 1.0f;
                int hitDmg = FFXIDamageFormula.ComputePhysicalDamage(new PhysicalAttackParams
                {
                    WeaponDamage = attacker.WeaponDamage,
                    AttackerStr = attacker.Str,
                    DefenderVit = target.Vit,
                    AttackerAttack = wsEffAtk,
                    DefenderDefense = wsEffDef,
                    AttackerLevel = attacker.Level,
                    DefenderLevel = target.Level,
                    WscBonus = hit == 0 ? (wsc + (isSneakCrit ? attacker.Dex : 0)) : 0,
                    FtpMultiplier = hitFtp,
                    WeaponSkillDamageBonusPercent = wsSet.WeaponSkillDamageBonus,
                    IsCritical = false, // Multiplicador randômico real aplicado via roll.TotalMultiplier!
                    IsTwoHanded = attacker.IsTwoHanded
                }, _rng);
                totalDmg += hitDmg;
            }

            float physMult = wsIsMagical
                ? 1f
                : FFXIEnvironmentAndPhysicsSystem.ComputePhysicalTypeMultiplier(attacker.PhysicalWeaponType, target.MonsterFamily);
            float wsGearMult = 1.0f + (wsIsMagical ? wsAttackerGear.MagicalDamageBonusPercent : wsAttackerGear.PhysicalDamageBonusPercent);
            if (roll.IsCritical || isSneakCrit) wsGearMult += wsAttackerGear.CritDamageBonusPercent;
            if (arc == RelativeArc.Back || arc == RelativeArc.Flank) wsGearMult += wsAttackerGear.BackFlankDamageBonusPercent;
            if (target.MaxHp > 0 && (float)target.CurrentHp / target.MaxHp < 0.50f) wsGearMult += wsAttackerGear.ExecuteBelow50HpBonusPercent;

            totalDmg = Math.Max(1, (int)Math.Round(totalDmg * physMult * roll.TotalMultiplier * wsGearMult));

            attacker.Tp = 0;
            ApplyDamage(attacker, target, totalDmg, isPhysical: !wsIsMagical, ignoreShadows: true, redirectEnmityToAlly: trickAlly,
                element: wsIsMagical ? ElementType.Cosmic : ElementType.Physical,
                isCritical: roll.IsCritical || isSneakCrit, isHeadshot: roll.IsHeadshot, skillId: wsId);
            if (roll.IsHeadshot && target.IsAlive)
                target.Tp = Math.Max(0, target.Tp - roll.HeadshotTpDrain);

            Log($"{attacker.Name} usou {ws.Name} em {target.Name} ({totalDmg} dano · {roll.BreakdownTag})!");

            // Regra FFT/Planet Discover: Weapon Skill Crítica física arremessa para trás (1.5m padrão | 3.5m+ Monk + bônus de armadura)!
            float wsKnockback = roll.CriticalKnockbackMeters > 0.01f
                ? roll.CriticalKnockbackMeters + wsAttackerGear.KnockbackBonusMeters
                : 0f;
            if (wsKnockback > 0.01f && target.IsAlive)
                ApplyPushDisplacementWithPhysics(attacker, target, wsKnockback, isCriticalPush: true);

            // Pulso Duplo (Armaduras T5/T6): chance de repetição de impacto em Weapon Skill!
            if (target.IsAlive && wsAttackerGear.DoubleActionEchoChance > 0f && _rng.NextDouble() < wsAttackerGear.DoubleActionEchoChance)
            {
                int pulseDmg = Math.Max(1, (int)Math.Round(totalDmg * 0.50f));
                ApplyDamage(attacker, target, pulseDmg, isPhysical: !wsIsMagical, ignoreShadows: true,
                    element: wsIsMagical ? ElementType.Cosmic : ElementType.Physical, skillId: wsId);
                Log($"PULSO DUPLO! {attacker.Name} amplificou {ws.Name} (+{pulseDmg} dano)!");
            }

            var scRes = SkillchainAndBurstEngine.ApplyWeaponSkillHit(
                target.SkillchainState, ws, totalDmg, attacker.HasAeonicAftermath);

            if (scRes.Formed)
            {
                ApplyDamage(attacker, target, scRes.BonusDamage, isPhysical: false, ignoreShadows: true,
                    element: scRes.ChosenElement, isCritical: true, skillId: wsId);
                Log($"SKILLCHAIN [{scRes.ResultingSkillchain} Lv.{scRes.Level}]! +{scRes.BonusDamage} dano ({ElementDisplayNames.Pt(scRes.ChosenElement)}) — Janela Magic Burst 10s aberta!");
            }

            attacker.GearSwap.SwapTo(EquipsetContext.TpEngaged, null, ref attacker.Tp);
            return scRes;
        }

        /// <summary>
        /// Inicia conjuração de magia usando Precast (Fast Cast até 80%) e trocando automaticamente para Midcast no disparo!
        /// </summary>
        public bool BeginCastElementalMagic(string casterId, string targetId, ElementType element, int baseSpellDmg, int mpCost, float baseCastSeconds, string spellName = null)
        {
            var caster = Get(casterId);
            var target = Get(targetId);
            if (caster == null || target == null || !caster.IsAlive || !target.IsAlive)
                return false;
            string skillTag = element == ElementType.Fire ? "arc_fire" : (element == ElementType.Ice ? "arc_bliz" : "arc_thun");
            int effectiveMpCost = GearPassiveEffectsEngine.ComputeEffectiveSkillMpCost(EvaluateCombatantGear(caster), caster.EquippedNecklaceId, skillTag, mpCost);
            if (caster.CurrentMp < effectiveMpCost)
                return false;
            if (caster.HasStatus(StatusEffectType.Silence)) return false;

            caster.GearSwap.SwapTo(EquipsetContext.Precast, null, ref caster.Tp);
            float effectiveCast = caster.GearSwap.ComputeEffectiveCastTime(baseCastSeconds);
            caster.ActiveCast = new PendingArenaSpellCast
            {
                TargetId = targetId,
                Element = element,
                BaseSpellDamage = baseSpellDmg,
                MpCost = mpCost,
                CastTimeRemaining = effectiveCast,
                SpellName = spellName ?? $"Magia {element}"
            };
            Log($"{caster.Name} iniciou Precast de {caster.ActiveCast.SpellName} ({effectiveCast:0.2}s)...");
            return true;
        }

        public int CastElementalMagic(string casterId, string targetId, ElementType element, int baseSpellDmg, int mpCost)
        {
            var caster = Get(casterId);
            var target = Get(targetId);
            if (caster == null || target == null || !caster.IsAlive || !target.IsAlive)
                return 0;
            string spellSkillId = element == ElementType.Fire ? "arc_fire" : (element == ElementType.Ice ? "arc_bliz" : "arc_thun");
            var casterGear = EvaluateCombatantGear(caster);
            var targetGear = EvaluateCombatantGear(target);
            int effectiveMpCost = GearPassiveEffectsEngine.ComputeEffectiveSkillMpCost(casterGear, caster.EquippedNecklaceId, spellSkillId, mpCost);
            if (caster.CurrentMp < effectiveMpCost)
                return 0;
            if (caster.HasStatus(StatusEffectType.Silence)) return 0;

            // Antigravidade (Float): flutua 1m acima do piso e é 100% imune a magias/ataques terrestres (Earth)!
            if (element == ElementType.Earth && target.HasStatus(StatusEffectType.Float))
            {
                Log($"ANTIGRAVIDADE (FLOAT)! {target.Name} flutuou 1m acima do piso — imune a dano de Terra!");
                return 0;
            }

            var adv = EvaluateTacticalAdvantage(caster, target);
            float spellRange = Math.Max(10.0f, caster.AttackRange) + adv.EffectiveRangeBonusMeters;
            float dist = Distance2D(caster, target);
            if (dist > spellRange + 0.5f)
            {
                Log($"{caster.Name} está fora do alcance mágico ({dist:0.0}m > {spellRange:0.0}m — suba um platô para ganhar +alcance!).");
                return 0;
            }

            caster.CurrentMp -= effectiveMpCost;
            if (caster.IsPlayerTeam)
                EmitCharacterMotionEvent(caster, target, CharacterMotionEventKind.MagicCast, spellSkillId);
            var midSet = caster.GearSwap.GetSet(EquipsetContext.Midcast);
            bool isMb = SkillchainAndBurstEngine.CanMagicBurstWithElement(target.SkillchainState, element);
            float dayWeatherBonus = FFXIEnvironmentAndPhysicsSystem.ComputeDayAndWeatherBonus(element, CurrentDay, CurrentWeather);

            int effMab = caster.MagicAttackBonus + (casterGear.ConvertDefToOffense25Pct ? (int)Math.Round(caster.Defense * 0.15f) : 0);
            int effMdb = Math.Max(0, (int)Math.Round(target.MagicDefenseBonus * Math.Max(0.15f, 1.0f - casterGear.MDefPenetrationPercent)));

            int dmg = FFXIDamageFormula.ComputeMagicalDamage(new MagicalAttackParams
            {
                BaseSpellDamage = baseSpellDmg,
                AttackerIntOrMnd = caster.Int,
                DefenderIntOrMnd = target.Int,
                IntMultiplier = 1.5f,
                MagicAttackBonus = effMab,
                MagicDefenseBonus = effMdb,
                DayWeatherBonus = dayWeatherBonus,
                ElementalAffinity = 1.0f,
                IsMagicBurst = isMb,
                SkillchainStepCount = target.SkillchainState.StepCount,
                MagicBurstBonus1 = midSet.MagicBurstBonus1,
                MagicBurstBonus2 = midSet.MagicBurstBonus2
            });

            // Vantagem real de Altura na Magia (+8%/m até +30%; -8%/m até -20%) + Sinergia Água & Raio (+30%) + Resistência Elemental (Base + Anéis/Armaduras)!
            float magicHeightMult = Math.Max(0.80f, Math.Min(1.30f, 1.0f + adv.HeightDelta * 0.08f));
            bool waterLightningSynergy = element == ElementType.Lightning && adv.TargetInWater;
            float waterSynergyMult = waterLightningSynergy ? 1.30f : 1.0f;
            float baseElemResist = element != ElementType.Physical
                ? target.GetEffectiveElementalResistFraction(element)
                : 0f;
            float totalElemResist = Math.Min(0.95f, Math.Max(-0.50f, baseElemResist + targetGear.AllElementalResistPercent));
            float elemResistMult = element != ElementType.Physical ? Math.Max(0.05f, 1f - totalElemResist) : 1.0f;
            if (baseElemResist >= 0.999f) elemResistMult = 0f;
            float magicGearMult = 1.0f + casterGear.MagicalDamageBonusPercent;
            if (element == ElementType.Fire) magicGearMult += casterGear.FireDamageBonusPercent; // Cristal da Chama Solar

            dmg = elemResistMult <= 0.001f
                ? 0
                : Math.Max(1, (int)Math.Round(dmg * magicHeightMult * waterSynergyMult * elemResistMult * magicGearMult));

            // Avalia Sinergias de Campo Persistente & Orbes (FieldEmpowerment, OrbResonance, OrbDetonation, Conductive, Toxic, Temporal)!
            bool canDetonate = element == ElementType.Lightning || element == ElementType.Fire || element == ElementType.Cosmic;
            var reaction = FieldEntities.EvaluateSkillCastReactions(
                caster, target, spellSkillId, element, dmg, canDetonate, Combatants,
                (src, hitEnemy, reactDmg, reactElem, reactLabel, reactStatus) =>
                {
                    ApplyDamage(src, hitEnemy, reactDmg, isPhysical: false, ignoreShadows: true, element: reactElem, isCritical: true, skillId: spellSkillId);
                    if (reactStatus != StatusEffectType.None && hitEnemy.IsAlive)
                        ApplyOrRefreshStatus(hitEnemy, reactStatus, 3.5f);
                });
            if (dmg > 0 && reaction.DamageMultiplier > 1.001f)
                dmg = Math.Max(1, (int)Math.Round(dmg * reaction.DamageMultiplier));

            if (dmg > 0)
            {
                ApplyDamage(caster, target, dmg, isPhysical: false, ignoreShadows: true,
                    element: element, isCritical: isMb || waterLightningSynergy || reaction.TriggeredReactions.Count > 0, skillId: spellSkillId);

                // Chain Jumps extras se amplificado por Campo de Tempestade!
                if (reaction.BonusChainTargets > 0)
                {
                    FFXICombatant prev = target;
                    var visited = new HashSet<string> { target.UnitId };
                    for (int ch = 0; ch < reaction.BonusChainTargets; ch++)
                    {
                        FFXICombatant nextEnemy = null;
                        float bestD = 9.5f;
                        foreach (var cand in Combatants)
                        {
                            if (cand == null || !cand.IsAlive || cand.IsPlayerTeam == caster.IsPlayerTeam || visited.Contains(cand.UnitId)) continue;
                            float d = Distance2D(prev, cand);
                            if (d <= bestD) { bestD = d; nextEnemy = cand; }
                        }
                        if (nextEnemy == null) break;
                        visited.Add(nextEnemy.UnitId);
                        int chainDmg = Math.Max(25, (int)Math.Round(dmg * 0.65f));
                        ApplyDamage(caster, nextEnemy, chainDmg, isPhysical: false, ignoreShadows: true, element: element, skillId: spellSkillId);
                        FieldEntities.EmitChainArcVisual(caster.UnitId, nextEnemy.UnitId, element,
                            prev.PositionX, prev.ElevationY + 1.0f, prev.PositionZ,
                            nextEnemy.PositionX, nextEnemy.ElevationY + 1.0f, nextEnemy.PositionZ, chainDmg);
                        prev = nextEnemy;
                    }
                }

                if (target.IsAlive && casterGear.DoubleActionEchoChance > 0f && _rng.NextDouble() < casterGear.DoubleActionEchoChance)
                {
                    int pulseDmg = Math.Max(1, (int)Math.Round(dmg * 0.50f));
                    ApplyDamage(caster, target, pulseDmg, isPhysical: false, ignoreShadows: true, element: element, skillId: spellSkillId);
                    Log($"PULSO DUPLO ARCANA! {caster.Name} lançou um segundo pulso de {element} (+{pulseDmg} dano grátis)!");
                }
            }
            else
                EmitDamagePopup(target, caster, 0, element, isDodge: true, customLabel: "IMUNE");
            string reactionTag = reaction.TriggeredReactions.Count > 0 ? $" · COMBO [{reaction.SummaryLog}]!" : "";
            string extraTag = waterLightningSynergy ? " · CONDUTIVIDADE ÁGUA+RAIO (+30%)!" : (adv.IsHighGround ? $" · TERRENO ALTO (+{adv.HeightDelta:0.0}m)" : "");
            Log(isMb
                ? $"MAGIC BURST! {caster.Name} lançou {element} em {target.Name} ({dmg} dano · Clima/Dia {dayWeatherBonus * 100f:+0;-0;0}%{extraTag}{reactionTag})!"
                : $"{caster.Name} lançou magia {element} em {target.Name} ({dmg} dano{extraTag}{reactionTag}).");
            return dmg;
        }

        // ==================== KIT PILOTO "TEMPESTADE CÓSMICA" (4 SKILLS SINÉRGICAS ESTILO POE 2) ====================

        /// <summary>
        /// Executa uma das 4 habilidades sinérgicas do Kit Piloto Tempestade Cósmica na Arena 360°:
        /// 1. 'storm_fractal_arc'     — Arco Fractal em Cadeia (salta 3 alvos; +2 dentro do Campo de Tempestade)
        /// 2. 'storm_vortex_orb'      — Orbe Vórtice Refrativo persistente (7s, puxa inimigos e dispara ressonância)
        /// 3. 'storm_sky_judgment'    — Juízo Celestial (Raio do Céu multi-galho; DETONA Orbes em 1.85x AoE + Stun!)
        /// 4. 'storm_sovereign_field' — Tempestade Soberana (Campo de Chão 6.4m por 8.5s com borda rúnica e +35% dano)
        /// </summary>
        public int CastStormPilotSkill(string casterId, string targetId, string stormSkillId)
        {
            var caster = Get(casterId);
            if (caster == null || !caster.IsAlive || string.IsNullOrEmpty(stormSkillId)) return 0;
            var target = !string.IsNullOrEmpty(targetId) ? Get(targetId) : null;
            if (target == null || !target.IsAlive)
                target = Combatants.Find(c => c.IsAlive && c.IsPlayerTeam != caster.IsPlayerTeam);

            string id = stormSkillId.Trim().ToLowerInvariant();
            if (caster.IsPlayerTeam)
                EmitCharacterMotionEvent(caster, target ?? caster, CharacterMotionEventKind.MagicCast, id);

            var casterGear = EvaluateCombatantGear(caster);
            switch (id)
            {
                case "storm_sovereign_field":
                {
                    int mpCost = GearPassiveEffectsEngine.ComputeEffectiveSkillMpCost(casterGear, caster.EquippedNecklaceId, id, 34);
                    if (caster.CurrentMp < mpCost) return 0;
                    caster.CurrentMp -= mpCost;
                    var field = FieldEntities.SpawnGroundField(
                        caster.UnitId, caster.IsPlayerTeam, id, "Tempestade Soberana",
                        ElementType.Lightning, caster.PositionX, caster.PositionZ, caster.ElevationY,
                        radius: 6.4f, duration: 8.5f, tickDamage: 75, tickStatus: StatusEffectType.Slow, empowersAllies: true);
                    int burstTotal = 0;
                    foreach (var enemy in Combatants)
                    {
                        if (enemy == null || !enemy.IsAlive || enemy.IsPlayerTeam == caster.IsPlayerTeam) continue;
                        if (Distance2D(caster, enemy) <= field.Radius)
                        {
                            int dmg = Math.Max(95, (int)Math.Round(caster.Int * 1.45f));
                            ApplyDamage(caster, enemy, dmg, isPhysical: false, ignoreShadows: true, element: ElementType.Lightning, skillId: id);
                            burstTotal += dmg;
                        }
                    }
                    Log($"TEMPESTADE SOBERANA! {caster.Name} expandiu Campo Elétrico de {field.Radius:0.0}m por {field.DurationSeconds:0}s (+35% dano e +2 Chains dentro da zona)!");
                    return Math.Max(1, burstTotal);
                }

                case "storm_vortex_orb":
                {
                    if (target == null) return 0;
                    int mpCost = GearPassiveEffectsEngine.ComputeEffectiveSkillMpCost(casterGear, caster.EquippedNecklaceId, id, 28);
                    if (caster.CurrentMp < mpCost) return 0;
                    caster.CurrentMp -= mpCost;
                    var orb = FieldEntities.SpawnFloatingOrb(
                        caster.UnitId, caster.IsPlayerTeam, id, "Orbe Vórtice",
                        ElementType.Lightning, target.PositionX, target.PositionZ, target.ElevationY,
                        radius: 4.4f, duration: 7.5f, tickDamage: Math.Max(70, caster.Int), pullMetersPerSec: 0.85f, charges: 6);
                    int initDmg = Math.Max(85, (int)Math.Round(caster.Int * 1.35f));
                    ApplyDamage(caster, target, initDmg, isPhysical: false, ignoreShadows: true, element: ElementType.Lightning, skillId: id);
                    ApplyOrRefreshStatus(target, StatusEffectType.Slow, 5.0f);
                    Log($"ORBE VÓRTICE! {caster.Name} materializou esfera refrativa sobre {target.Name} ({orb.RemainingCharges} cargas — detonável com Juízo Celestial)!");
                    return initDmg;
                }

                case "storm_sky_judgment":
                {
                    if (target == null) return 0;
                    int mpCost = GearPassiveEffectsEngine.ComputeEffectiveSkillMpCost(casterGear, caster.EquippedNecklaceId, id, 36);
                    if (caster.CurrentMp < mpCost) return 0;
                    caster.CurrentMp -= mpCost;
                    int baseDmg = Math.Max(165, (int)Math.Round(caster.Int * 2.45f));
                    var react = FieldEntities.EvaluateSkillCastReactions(
                        caster, target, id, ElementType.Lightning, baseDmg, canDetonateOrbs: true, Combatants,
                        (src, enemy, rDmg, rElem, rLabel, rStatus) =>
                        {
                            ApplyDamage(src, enemy, rDmg, isPhysical: false, ignoreShadows: true, element: rElem, isCritical: true, skillId: id);
                            if (rStatus != StatusEffectType.None && enemy.IsAlive)
                                ApplyOrRefreshStatus(enemy, rStatus, 3.5f);
                        });
                    int finalDmg = Math.Max(1, (int)Math.Round(baseDmg * react.DamageMultiplier));
                    ApplyDamage(caster, target, finalDmg, isPhysical: false, ignoreShadows: true, element: ElementType.Lightning, isCritical: true, skillId: id);
                    FieldEntities.EmitSkyStrikeVisual(caster.UnitId, target.UnitId, ElementType.Lightning,
                        target.PositionX, target.ElevationY, target.PositionZ, finalDmg + react.BonusReactionDamage, "Juízo Celestial");
                    string tag = react.TriggeredReactions.Count > 0 ? $" · COMBO [{react.SummaryLog}] (+{react.BonusReactionDamage} bônus)!" : "";
                    Log($"JUÍZO CELESTIAL! Pilar de raio atingiu {target.Name} ({finalDmg} dano{tag})!");
                    return finalDmg + react.BonusReactionDamage;
                }

                case "storm_fractal_arc":
                default:
                {
                    if (target == null) return 0;
                    int mpCost = GearPassiveEffectsEngine.ComputeEffectiveSkillMpCost(casterGear, caster.EquippedNecklaceId, id, 18);
                    if (caster.CurrentMp < mpCost) return 0;
                    caster.CurrentMp -= mpCost;
                    int baseDmg = Math.Max(110, (int)Math.Round(caster.Int * 1.75f));
                    var react = FieldEntities.EvaluateSkillCastReactions(
                        caster, target, id, ElementType.Lightning, baseDmg, canDetonateOrbs: false, Combatants,
                        (src, enemy, rDmg, rElem, rLabel, rStatus) =>
                        {
                            ApplyDamage(src, enemy, rDmg, isPhysical: false, ignoreShadows: true, element: rElem, isCritical: true, skillId: id);
                        });
                    int total = 0;
                    int maxTargets = 3 + react.BonusChainTargets;
                    FFXICombatant prev = caster;
                    FFXICombatant cur = target;
                    var hit = new HashSet<string>();
                    for (int step = 0; step < maxTargets && cur != null; step++)
                    {
                        hit.Add(cur.UnitId);
                        float decay = step == 0 ? 1.0f : Math.Max(0.55f, 1.0f - step * 0.14f);
                        int hitDmg = Math.Max(30, (int)Math.Round(baseDmg * react.DamageMultiplier * decay));
                        ApplyDamage(caster, cur, hitDmg, isPhysical: false, ignoreShadows: true, element: ElementType.Lightning, isCritical: react.TriggeredReactions.Count > 0, skillId: id);
                        FieldEntities.EmitChainArcVisual(caster.UnitId, cur.UnitId, ElementType.Lightning,
                            prev.PositionX, prev.ElevationY + 1.05f, prev.PositionZ,
                            cur.PositionX, cur.ElevationY + 1.0f, cur.PositionZ, hitDmg);
                        total += hitDmg;
                        prev = cur;
                        cur = null;
                        float bestD = 9.5f;
                        foreach (var cand in Combatants)
                        {
                            if (cand == null || !cand.IsAlive || cand.IsPlayerTeam == caster.IsPlayerTeam || hit.Contains(cand.UnitId)) continue;
                            float d = Distance2D(prev, cand);
                            if (d <= bestD) { bestD = d; cur = cand; }
                        }
                    }
                    Log($"ARCO FRACTAL! {caster.Name} encadeou raios em {hit.Count} alvo(s) ({total + react.BonusReactionDamage} dano total)!");
                    return total + react.BonusReactionDamage;
                }
            }
        }

        // ==================== HABILIDADES TÁTICAS FFXI + ORÁCULO QUÂNTICO NA ARENA ====================
        public void CastUtsusemiShadows(string unitId, int shadowCount = 4)
        {
            var u = Get(unitId);
            if (u == null || !u.IsAlive) return;
            u.UtsusemiShadows = Math.Max(u.UtsusemiShadows, shadowCount);
            Log($"{u.Name} conjurou Utsusemi ({u.UtsusemiShadows} sombras de evasão)!");
        }

        public void ExecuteJumpEnmityReduction(string unitId, string targetId, bool isSuperJump)
        {
            var u = Get(unitId);
            var t = Get(targetId);
            if (u == null || t == null || !u.IsAlive || !t.IsAlive) return;
            if (isSuperJump)
            {
                t.Enmity.ResetEnmity(u.UnitId);
                Log($"{u.Name} executou SUPER JUMP — Enmity zerada em {t.Name}!");
            }
            else
            {
                t.Enmity.HalveEnmity(u.UnitId);
                Log($"{u.Name} executou HIGH JUMP — Enmity reduzida pela metade em {t.Name}!");
            }
        }

        /// <summary>
        /// Lei FFT de Empurrão &amp; Queda de Penhasco/Platô:
        /// Empurra o alvo na direção do impacto; se despencar >= 1.5m (sem Float), sofre 12% MaxHP por metro caído + perde 250 TP!
        /// Se cair na Poça d'Água, fica vulnerável a +30% Raio!
        /// </summary>
        public int ExecuteKnockbackPush(string attackerId, string targetId, float pushMeters = 3.5f) =>
            ApplyKnockbackAndFallDamage(attackerId, targetId, pushMeters);

        public int ApplyKnockbackAndFallDamage(string attackerId, string targetId, float pushMeters = 3.5f)
        {
            var attacker = Get(attackerId);
            var target = Get(targetId);
            if (attacker == null || target == null || !attacker.IsAlive || !target.IsAlive) return 0;

            float dist = Distance2D(attacker, target);
            var adv = EvaluateTacticalAdvantage(attacker, target);
            if (dist > attacker.AttackRange + 1.5f)
            {
                Log($"{attacker.Name} precisa se aproximar para empurrar {target.Name} ({dist:0.0}m).");
                return 0;
            }
            if (!attacker.IsRangedArchetype && !adv.CanMeleeReachVertically)
            {
                Log($"BLOQUEIO VERTICAL! {attacker.Name} não alcança {target.Name} para empurrar.");
                return 0;
            }

            int impactDmg = Math.Max(30, (int)Math.Round(attacker.WeaponDamage * 0.70f * adv.DamageMultiplier));
            ApplyDamage(attacker, target, impactDmg, isPhysical: true, ignoreShadows: true);
            int extraPhysDmg = target.IsAlive
                ? ApplyPushDisplacementWithPhysics(attacker, target, pushMeters, isCriticalPush: false)
                : 0;
            if (extraPhysDmg == 0)
                Log($"EMPURRÃO TÁTICO! {attacker.Name} empurrou {target.Name} {pushMeters:0.0}m ({impactDmg} dano).");

            return impactDmg + extraPhysDmg;
        }

        /// <summary>
        /// Aplica o deslocamento físico real de empurrão (seja por Golpe Crítico 1.5m / 3.5m+ Monk ou por habilidade [7] Empurrão):
        /// - Impacto na Barreira Fechada da Arena (Wall Slam: +6% MaxHP, cap 450)
        /// - Queda de Platô >= 1.5m (sem Float): 12% MaxHP por metro caído + -250 TP!
        /// - Queda no Riacho Energético (WaterPool -> vulnerável +30% Raio!)
        /// </summary>
        private int ApplyPushDisplacementWithPhysics(FFXICombatant attacker, FFXICombatant target, float pushMeters, bool isCriticalPush)
        {
            if (attacker == null || target == null || !target.IsAlive || pushMeters <= 0.01f) return 0;

            var targetGear = EvaluateCombatantGear(target);
            if (targetGear.ImmuneKnockback)
            {
                Log($"IMUNE A KNOCKBACK! A armadura de {target.Name} absorveu o arremesso de {pushMeters:0.0}m!");
                return 0;
            }

            float dx = target.PositionX - attacker.PositionX;
            float dz = target.PositionZ - attacker.PositionZ;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len < 0.05f)
            {
                float rad = attacker.FacingYawDeg * (float)(Math.PI / 180.0);
                dx = (float)Math.Sin(rad);
                dz = (float)Math.Cos(rad);
                len = 1f;
            }
            dx /= len; dz /= len;

            float oldY = target.ElevationY;
            float nextX = target.PositionX + dx * pushMeters;
            float nextZ = target.PositionZ + dz * pushMeters;

            bool slammedArenaWall = false;
            float relX = nextX - ArenaCenterX;
            float relZ = nextZ - ArenaCenterZ;
            float radDist = (float)Math.Sqrt(relX * relX + relZ * relZ);
            if (radDist > ArenaRadius && radDist > 0.001f)
            {
                slammedArenaWall = (radDist - ArenaRadius) >= 0.35f;
                float clamp = ArenaRadius / radDist;
                nextX = ArenaCenterX + relX * clamp;
                nextZ = ArenaCenterZ + relZ * clamp;
            }

            target.PositionX = nextX;
            target.PositionZ = nextZ;
            float newY = TerrainMap != null || ElevationSampler != null ? SampleArenaElevation(nextX, nextZ) : oldY;
            target.ElevationY = newY;
            bool wasInWater = target.InWater;
            if (TerrainMap != null) target.InWater = TerrainMap.IsInWater(nextX, nextZ);

            int bonusDmg = 0;

            bool targetInvulnerable = target.IsPlayerTeam && InvulnerabilityGuard.IsInvulnerable;

            // 1. Queda de Platô (>= 1.5m sem Float)
            float drop = oldY - newY;
            if (drop >= 1.5f && !target.HasStatus(StatusEffectType.Float) && target.IsAlive && !targetInvulnerable)
            {
                int fallDmg = Math.Max(40, (int)Math.Round(target.MaxHp * 0.12f * drop));
                target.Tp = Math.Max(0, target.Tp - 250);
                target.CurrentHp = Math.Max(0, target.CurrentHp - fallDmg);
                EmitDamagePopup(target, attacker, fallDmg, ElementType.Earth, isCritical: true);
                bonusDmg += fallDmg;
                string src = isCriticalPush ? (attacker.EffectiveIsMonk ? "CRÍTICO DE MONK" : "GOLPE CRÍTICO") : "EMPURRÃO";
                Log($"↓ QUEDA DE PLATÔ ({src})! {attacker.Name} arremessou {target.Name} {pushMeters:0.0}m — queda de {drop:0.0}m (-{fallDmg} HP · -250 TP)!");
                if (target.CurrentHp <= 0) HandleCombatantZeroHp(target);
            }

            // 2. Impacto na Barreira Fechada da Arena (Wall Slam!)
            if (slammedArenaWall && target.IsAlive && !targetInvulnerable)
            {
                int wallDmg = Math.Max(35, Math.Min(450, (int)Math.Round(target.MaxHp * 0.06f)));
                target.CurrentHp = Math.Max(0, target.CurrentHp - wallDmg);
                EmitDamagePopup(target, attacker, wallDmg, ElementType.Physical, isCritical: true);
                bonusDmg += wallDmg;
                Log($"IMPACTO NA BARREIRA! {target.Name} foi arremessado contra a borda da arena (-{wallDmg} HP extra)!");
                if (target.CurrentHp <= 0) HandleCombatantZeroHp(target);
            }

            // 3. Queda no Riacho Energético (WaterPool)
            if (target.InWater && !wasInWater && target.IsAlive)
                Log($"{target.Name} caiu no Riacho Energético — vulnerável a +30% dano de Raio!");

            return bonusDmg;
        }

        public bool CastQuantumRollback(string casterId, string allyId, float durationSeconds = 45f)
        {
            var c = Get(casterId);
            var ally = Get(allyId);
            if (c == null || ally == null || !c.IsAlive || !ally.IsAlive || c.CurrentMp < 26) return false;
            c.CurrentMp -= 26;
            ally.QuantumRollback.IsActive = true;
            ally.QuantumRollback.RemainingSeconds = durationSeconds;
            ally.QuantumRollback.SnapshotHp = ally.CurrentHp;
            ally.QuantumRollback.SnapshotMp = ally.CurrentMp;
            ally.QuantumRollback.SnapshotPosition = new TileCoord((int)Math.Round(ally.PositionX), (int)Math.Round(ally.PositionZ));
            Log($"ROLLBACK QUÂNTICO gravado em {ally.Name} (HP {ally.CurrentHp} · MP {ally.CurrentMp} · {durationSeconds:0}s)!");
            return true;
        }

        public void ApplyTimeSlowOrStop(string casterId, string targetId)
        {
            var t = Get(targetId);
            if (t == null || !t.IsAlive) return;
            if (t.IsPlayerTeam && InvulnerabilityGuard.IsInvulnerable) return;
            var targetGear = EvaluateCombatantGear(t);
            StatusEffectType nextStatus = t.HasStatus(StatusEffectType.Slow) ? StatusEffectType.Stop : StatusEffectType.Slow;
            if (GearPassiveEffectsEngine.IsStatusBlockedByGear(targetGear, nextStatus, _rng))
            {
                Log($"RESISTÊNCIA DE EQUIPAMENTO! {t.Name} bloqueou {nextStatus}!");
                return;
            }
            if (nextStatus == StatusEffectType.Stop)
            {
                t.Statuses.RemoveAll(s => s.Type == StatusEffectType.Slow);
                t.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Stop, RemainingSeconds = 12f });
                Log($"TEMPO CONGELADO! {t.Name} escalou de Slow para STOP por múltiplos turnos!");
            }
            else
            {
                t.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Slow, RemainingSeconds = 14f });
                Log($"{t.Name} sofreu SLOW (-50% velocidade temporal)!");
            }
        }

        private void ApplyDamage(
            FFXICombatant attacker,
            FFXICombatant target,
            int dmg,
            bool isPhysical,
            bool ignoreShadows = false,
            FFXICombatant redirectEnmityToAlly = null,
            ElementType element = ElementType.Physical,
            bool isCritical = false,
            bool isHeadshot = false,
            bool isPoison = false,
            string skillId = null,
            bool allowReflect = true)
        {
            if (dmg < 0)
            {
                if (target == null || !target.IsAlive) return;
                int heal = -dmg;
                float healBonus = (attacker?.DestinyModifiers != null ? attacker.DestinyModifiers.HealingBonusPercent : 0f)
                                + (attacker?.AstralPassives != null ? attacker.AstralPassives.HealingBonusPercent : 0f)
                                + PlanetDiscover.Core.Items.PetPassiveEffectsSystem.GetPetHealingBonus(attacker?.EquippedPetId);
                if (healBonus > 0f)
                    heal = (int)Math.Round(heal * (1f + healBonus));
                ApplyHealOrUndeadDamage(attacker, target, heal, skillId: skillId);
                return;
            }

            if (target != null && target.IsPlayerTeam && InvulnerabilityGuard.IsInvulnerable) return;

            // Ninja Blink Tank (Utsusemi): absorve golpe físico com perda mínima de CE (-25) em vez de HP!
            if (isPhysical && !ignoreShadows && target.UtsusemiShadows > 0)
            {
                target.UtsusemiShadows--;
                if (attacker != null && !attacker.IsPlayerTeam && target.IsPlayerTeam)
                {
                    attacker.Enmity.ApplyShadowLossPenalty(target.UnitId);
                    EmitCharacterMotionEvent(target, attacker, CharacterMotionEventKind.Dodge);
                }
                EmitDamagePopup(target, attacker, 0, ElementType.Physical, isDodge: true, skillId: skillId);
                Log($"[UTSUSEMI] Sombra de {target.Name} absorveu o ataque de {(attacker != null ? attacker.Name : "campo")}! ({target.UtsusemiShadows} restantes)");
                return;
            }

            // GearSwap DT Set (-DT% até cap de -50%) + Protect/Shell (Leis FFT) + Passivas das 36 Armaduras + Carapaça Frontal de Monstro
            var targetGear = EvaluateCombatantGear(target);
            float dtMult = target.GearSwap.ComputeActiveDamageTakenMultiplier();
            dtMult *= targetGear.AllDamageTakenMult;
            if (isPhysical) dtMult *= targetGear.PhysicalDamageTakenMult;
            if (isPhysical && target.HasStatus(StatusEffectType.Protect)) dtMult *= 0.67f;
            if (!isPhysical && target.HasStatus(StatusEffectType.Shell)) dtMult *= 0.67f;
            RelativeArc? hitArc = null;
            if (attacker != null && attacker != target && !isPoison)
            {
                hitArc = FFXIEnvironmentAndPhysicsSystem.ComputeFreeRoamArc(
                    attacker.PositionX, attacker.PositionZ,
                    target.PositionX, target.PositionZ, target.FacingYawDeg);
            }
            if (isPhysical && !target.IsPlayerTeam && hitArc == RelativeArc.Front)
            {
                var targetProf = MonsterBattleCatalog.Get(target.MonsterProfileId);
                if (targetProf != null && targetProf.FrontDamageMitigation > 0.01f)
                    dtMult *= (1f - targetProf.FrontDamageMitigation);
            }

            float arenaWetness = Math.Max(
                PlanetDiscover.Core.World.WorldWeatherCombatContext.EffectiveWetness01,
                (CurrentWeather == ArenaWeatherKind.Rain || CurrentWeather == ArenaWeatherKind.DoubleRain) ? 0.85f : 0f);
            if (arenaWetness >= 0.20f)
            {
                dmg = PlanetDiscover.Core.World.WetEnvironmentElementalRules.ApplyToDamage(dmg, element, skillId, arenaWetness, out _);
            }

            int mitigated = Math.Max(1, (int)Math.Round(dmg * dtMult));
            target.CurrentHp = Math.Max(0, target.CurrentHp - mitigated);
            if (attacker != null && mitigated > 0 && attacker != target)
                attacker.TotalDamageDealt += mitigated;
            EmitDamagePopup(
                target,
                attacker,
                mitigated,
                isPhysical && element == ElementType.Physical ? ElementType.Physical : element,
                isCritical: isCritical,
                isHeadshot: isHeadshot,
                isPoison: isPoison,
                skillId: skillId,
                attackArc: hitArc);
            if (!target.IsPlayerTeam && mitigated > 0 && target.CurrentHp > 0)
                EmitMonsterActionEvent(target, attacker, "Hit");
            else if (target.IsPlayerTeam && mitigated > 0 && target.CurrentHp > 0)
                EmitCharacterMotionEvent(target, attacker, CharacterMotionEventKind.HitReceived);

            if (attacker != null)
            {
                string enmityOwnerId = redirectEnmityToAlly != null ? redirectEnmityToAlly.UnitId : attacker.UnitId;
                if (!target.IsPlayerTeam && attacker.IsPlayerTeam)
                {
                    target.Enmity.AddEnmity(enmityOwnerId, mitigated * 0.45f, mitigated * 1.10f);
                }
                else if (target.IsPlayerTeam && !attacker.IsPlayerTeam)
                {
                    attacker.Enmity.ApplyDamageTakenPenalty(target.UnitId, mitigated, target.MaxHp);
                }
            }
            else if (redirectEnmityToAlly != null && !target.IsPlayerTeam)
            {
                target.Enmity.AddEnmity(redirectEnmityToAlly.UnitId, mitigated * 0.45f, mitigated * 1.10f);
            }

            // Refletir Dano das Armaduras T3/T5 (Contra-Pulso Cinético / Fortaleza Viva)
            if (allowReflect && attacker != null && attacker != target && attacker.IsAlive && mitigated > 0)
            {
                float reflectPct = targetGear.ReflectAllPercent;
                if (isPhysical && Distance2D(attacker, target) <= 3.5f)
                    reflectPct += targetGear.ReflectMeleePercent;
                if (reflectPct > 0.001f)
                {
                    int reflected = Math.Max(1, (int)Math.Round(mitigated * reflectPct));
                    ApplyDamage(target, attacker, reflected, isPhysical: false, ignoreShadows: true,
                        element: element, allowReflect: false);
                    Log($"CONTRA-PULSO DE ARMADURA! {target.Name} refletiu {reflected} dano de volta para {attacker.Name}!");
                }
            }

            // Checa morte -> Rollback Quântico -> Reraise -> Caído 3 Rounds (Lei FFT!)
            if (target.CurrentHp <= 0)
                HandleCombatantZeroHp(target);
        }

        private void HandleCombatantZeroHp(FFXICombatant target)
        {
            // 1º: Rollback Quântico (Oráculo Quântico) rebobina HP/MP/Posição mantendo todo dano nos inimigos!
            if (target.QuantumRollback != null && target.QuantumRollback.IsActive)
            {
                target.QuantumRollback.IsActive = false;
                target.QuantumRollback.TriggersCount++;
                target.CurrentHp = Math.Max(1, Math.Min(target.MaxHp, target.QuantumRollback.SnapshotHp));
                target.CurrentMp = Math.Max(0, Math.Min(target.MaxMp, target.QuantumRollback.SnapshotMp));
                target.PositionX = target.QuantumRollback.SnapshotPosition.X;
                target.PositionZ = target.QuantumRollback.SnapshotPosition.Z;
                if (TerrainMap != null || ElevationSampler != null)
                {
                    target.ElevationY = SampleArenaElevation(target.PositionX, target.PositionZ);
                    if (TerrainMap != null) target.InWater = TerrainMap.IsInWater(target.PositionX, target.PositionZ);
                }
                target.Statuses.RemoveAll(s => PotionBuffSystem.IsDebuff(s.Type));
                Log($"ROLLBACK QUÂNTICO! {target.Name} voltou no tempo (HP {target.CurrentHp} · MP {target.CurrentMp}) mantendo TODO o dano nos inimigos!");
                return;
            }

            // 2º: Reraise (25% HP — alinhado com TacticalCombatEngine e MapStatusRules)
            if (target.HasStatus(StatusEffectType.Reraise))
            {
                target.Statuses.RemoveAll(s => s.Type == StatusEffectType.Reraise);
                target.CurrentHp = Math.Max(1, (int)Math.Round(target.MaxHp * 0.25f));
                Log($"BACKUP VITAL (RERAISE)! {target.Name} levantou com {target.CurrentHp} HP!");
                return;
            }

            // 3º: Lei FFT — 3 rounds caído antes de virar Cristal/Ossada
            target.IsDowned = true;
            target.DownedRoundsRemaining = 3;
            target.IsEngaged = false;
            target.ActiveTelegraph = null;
            if (!target.IsPlayerTeam)
                EmitMonsterActionEvent(target, null, "Death");
            Log($"{target.Name} caiu! Restam 3 rounds para reanimação (Lei FFT).");
            DismissVoidSpectersForUnit(target.UnitId);
        }

        private void AdvanceDownedCounters()
        {
            foreach (var c in Combatants)
            {
                if (!c.IsDowned || c.IsPermanentlyDead) continue;
                c.DownedRoundsRemaining--;
                if (c.DownedRoundsRemaining <= 0)
                {
                    c.IsDowned = false;
                    c.IsPermanentlyDead = true;
                    Log(c.IsPlayerTeam
                        ? $"CRISTALIZAÇÃO (FFT): {c.Name} tornou-se um Cristal de Éter na arena!"
                        : $"OSSADA: {c.Name} deixou restos de batalha na arena!");
                }
            }
        }

        private static int ResolveHealAmount(FFXICombatant target, int amount)
            => target != null && target.HasStatus(StatusEffectType.Undead) ? -amount : amount;

        private void ApplyHealOrUndeadDamage(FFXICombatant healer, FFXICombatant target, int amount, string skillId = null, string customLabel = null)
        {
            if (target == null || !target.IsAlive || amount <= 0) return;
            int signed = ResolveHealAmount(target, amount);
            if (signed < 0)
            {
                if (target.IsPlayerTeam && InvulnerabilityGuard.IsInvulnerable) return;
                int dmg = -signed;
                target.CurrentHp = Math.Max(1, target.CurrentHp - dmg);
                EmitDamagePopup(target, healer, dmg, ElementType.Light, isHeal: false, skillId: skillId, customLabel: customLabel ?? "UNDEAD");
                return;
            }
            target.CurrentHp = Math.Min(target.MaxHp, target.CurrentHp + signed);
            EmitDamagePopup(target, healer, signed, ElementType.Light, isHeal: true, skillId: skillId, customLabel: customLabel);
        }

        private void TickStatuses(FFXICombatant u, float dt)
        {
            u.TickPassiveManaRegen(dt);

            if (u.QuantumRollback != null && u.QuantumRollback.IsActive)
            {
                u.QuantumRollback.RemainingSeconds -= dt;
                if (u.QuantumRollback.RemainingSeconds <= 0f)
                    u.QuantumRollback.IsActive = false;
            }

            if (u.Statuses == null || u.Statuses.Count == 0) return;
            for (int i = u.Statuses.Count - 1; i >= 0; i--)
            {
                var s = u.Statuses[i];
                s.RemainingSeconds -= dt;
                s.TickTimer += dt;
                if (s.Type == StatusEffectType.Regen && s.TickTimer >= 2.0f)
                {
                    s.TickTimer -= 2.0f;
                    int heal = Math.Max(10, u.MaxHp / 15);
                    ApplyHealOrUndeadDamage(null, u, heal);
                }
                else if (s.Type == StatusEffectType.Poison && s.TickTimer >= 2.0f)
                {
                    s.TickTimer -= 2.0f;
                    if (!u.IsPlayerTeam || !InvulnerabilityGuard.IsInvulnerable)
                    {
                        int rawDot = Math.Max(10, u.MaxHp / 12);
                        float resistPct = u.GetEffectiveStatusResistPercent(StatusEffectType.Poison);
                        int dot = (int)Math.Round(rawDot * Math.Max(0f, 1f - resistPct / 100f));
                        u.CurrentHp = Math.Max(0, u.CurrentHp - dot);
                        if (dot > 0) EmitDamagePopup(u, null, dot, ElementType.Water, isPoison: true);
                        if (u.CurrentHp <= 0) HandleCombatantZeroHp(u);
                    }
                }
                else if (s.Type == StatusEffectType.Burn && s.TickTimer >= 2.0f)
                {
                    s.TickTimer -= 2.0f;
                    if (!u.IsPlayerTeam || !InvulnerabilityGuard.IsInvulnerable)
                    {
                        int rawDot = Math.Max(12, u.MaxHp / 16);
                        float resistPct = u.GetEffectiveStatusResistPercent(StatusEffectType.Burn);
                        int dot = (int)Math.Round(rawDot * Math.Max(0f, 1f - resistPct / 100f));
                        u.CurrentHp = Math.Max(0, u.CurrentHp - dot);
                        if (dot > 0) EmitDamagePopup(u, null, dot, ElementType.Fire);
                        if (u.CurrentHp <= 0) HandleCombatantZeroHp(u);
                    }
                }

                if (s.RemainingSeconds <= 0f)
                {
                    bool wasDoom = s.Type == StatusEffectType.Doom;
                    u.Statuses.RemoveAt(i);
                    if (wasDoom && u.IsAlive && (!u.IsPlayerTeam || !InvulnerabilityGuard.IsInvulnerable))
                    {
                        u.CurrentHp = 0;
                        HandleCombatantZeroHp(u);
                    }
                }
            }
        }

        private void RunTrustAiStep(FFXICombatant trust, float dt)
        {
            var enemy = Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
            if (enemy == null) return;

            if (!trust.IsEngaged)
                Engage(trust.UnitId, enemy.UnitId);

            // Posicionamento tático na Arena Livre 360°:
            // - Melee (Tank / DD) COLA no monstro!
            // - Ranged (Healer / Support / MagicBurster) mantém distância segura (~8m)!
            float dist = Distance2D(trust, enemy);
            if (trust.IsRangedArchetype || trust.Role == TrustAiRole.Healer || trust.Role == TrustAiRole.Support || trust.Role == TrustAiRole.MagicBurster)
            {
                if (dist < 5.5f && trust.MovePoints > 1.0f)
                    MoveAwayFromTarget(trust, enemy, dt);
                else if (dist > trust.AttackRange - 1.0f)
                    MoveTowardsTarget(trust, enemy, dt, trust.AttackRange - 2.0f);
            }
            else if (dist > trust.AttackRange - 0.25f)
            {
                MoveTowardsTarget(trust, enemy, dt, Math.Max(0.8f, trust.AttackRange - 0.35f));
            }

            if (trust.AiActionCooldown > 0f) return;

            switch (trust.Role)
            {
                case TrustAiRole.Tank:
                    if (enemy.Enmity.GetTopHateUnitId(id => { var u = Get(id); return u != null && u.IsAlive; }) != trust.UnitId)
                    {
                        enemy.Enmity.ApplyProvoke(trust.UnitId, 50f);
                        trust.AiActionCooldown = 6f;
                        Log($"[Trust Tank] {trust.Name} usou Provoke em {enemy.Name}!");
                    }
                    break;

                case TrustAiRole.Healer:
                    var injured = Combatants.Find(c => c.IsPlayerTeam && c.IsAlive && c.CurrentHp < c.MaxHp * 0.65f);
                    if (injured != null && trust.CurrentMp >= 30 && !trust.IsSkillOnCooldown("trust_heal"))
                    {
                        trust.CurrentMp -= 30;
                        float healGearMult = 1f + EvaluateCombatantGear(trust).HealingBonusPercent;
                        int heal = Math.Max(150, (int)Math.Round(trust.Mnd * 4 * healGearMult));
                        ApplyHealOrUndeadDamage(trust, injured, heal);
                        enemy.Enmity.AddEnmity(trust.UnitId, heal * 0.25f, heal * 0.50f);
                        trust.StartSkillCooldown("trust_heal", 12f);
                        trust.AiActionCooldown = 4f;
                        Log($"[Trust Healer] {trust.Name} curou {injured.Name} (+{heal} HP · CD 12s).");
                    }
                    break;

                case TrustAiRole.Support:
                    var leader = Combatants.Find(c => c.IsPlayerTeam && c.Role == TrustAiRole.PlayerControlled && c.IsAlive);
                    if (leader != null && !leader.HasStatus(StatusEffectType.Haste) && !trust.IsSkillOnCooldown("trust_haste"))
                    {
                        ApplyOrRefreshStatus(leader, StatusEffectType.Haste, 18f);
                        trust.StartSkillCooldown("trust_haste", 18f);
                        trust.AiActionCooldown = 10f;
                        Log($"[Trust Support] {trust.Name} lançou Haste em {leader.Name} (18s · CD 18s)!");
                    }
                    break;

                case TrustAiRole.DamageDealer:
                    if (trust.Tp >= DelayAndHasteCalculator.MinWsTp && Distance2D(trust, enemy) <= trust.AttackRange + 1.0f && !trust.IsSkillOnCooldown("trust_ws"))
                    {
                        ExecuteWeaponSkill(trust.UnitId, enemy.UnitId, trust.PreferredWeaponSkillId);
                        trust.StartSkillCooldown("trust_ws", 16f);
                        trust.AiActionCooldown = 3f;
                    }
                    break;

                case TrustAiRole.MagicBurster:
                    if (enemy.SkillchainState.IsMagicBurstOpen && trust.CurrentMp >= 40 && !trust.IsSkillOnCooldown("trust_mb"))
                    {
                        var elems = SkillchainAndBurstEngine.GetElementsForSkillchain(enemy.SkillchainState.LastFormedSkillchain);
                        if (elems.Length > 0)
                        {
                            CastElementalMagic(trust.UnitId, enemy.UnitId, elems[0], 420, 40);
                            trust.StartSkillCooldown("trust_mb", 12f);
                            trust.AiActionCooldown = 3.5f;
                        }
                    }
                    break;
            }
        }

        private static bool IsBlinkBehindSkill(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return false;
            return string.Equals(skillId, "anu_passo_dimensional", StringComparison.OrdinalIgnoreCase)
                || string.Equals(skillId, "esp_shadow_step", StringComparison.OrdinalIgnoreCase)
                || string.Equals(skillId, ClonePathCatalog.EteDobraRealidade, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Espelho puro-Core de <c>SkillDeliveryRules.ForSlot(slot).RadiusMeters</c> (Presentation não é acessível pelo Core).
        /// </summary>
        private static float ResolveSlotAoeRadiusMeters(ClassSkillBarSlotData slot)
        {
            const float tileMeters = 1.6f;
            if (slot == null) return 1.5f * tileMeters;
            string sid = (slot.SkillId ?? "").ToLowerInvariant();
            switch (sid)
            {
                case ClonePathCatalog.SolChamaAurora: return (1f + 0.5f) * tileMeters;          // 2.4m
                case ClonePathCatalog.SolPilaresFogo: return (2f + 0.5f) * tileMeters;          // 4.0m
                case ClonePathCatalog.SolSupernovaEterna: return (4f + 0.5f) * tileMeters;      // 7.2m
                case ClonePathCatalog.VazNevoaVenenosa: return (2f + 0.5f) * tileMeters;        // 4.0m
                case ClonePathCatalog.VazMaldicaoAbissal: return (2f + 0.5f) * tileMeters;      // 4.0m
                case ClonePathCatalog.VazChuvaMeteoros: return (2.5f + 0.5f) * tileMeters;      // 4.8m
                case ClonePathCatalog.VazBuracoNegro: return (3f + 0.5f) * tileMeters;          // 5.6m
                case ClonePathCatalog.VazColapsoApocalipse: return (4.2f + 0.5f) * tileMeters;  // 7.52m
                case ClonePathCatalog.EteCampoEstase: return (2f + 0.5f) * tileMeters;          // 4.0m
                case ClonePathCatalog.EteDobraRealidade: return (1.5f + 0.5f) * tileMeters;     // 3.2m
                case ClonePathCatalog.EteJuizoEternidade: return (4.2f + 0.5f) * tileMeters;    // 7.52m
            }
            if (string.Equals(sid, SpecialCosmicMageClassSystem.SkillGroundId, StringComparison.OrdinalIgnoreCase))
                return (2f + 0.5f) * tileMeters;

            string t = (slot.Description ?? "").ToLowerInvariant();
            if (t.Contains("todos os inimigos") || t.Contains("pelo mapa") || t.Contains("área global") || t.Contains("area global") || t.Contains("toda a arena"))
                return 40f;

            var job = string.IsNullOrEmpty(slot.SkillId) ? null : JobCatalog.GetSkill(slot.SkillId);
            if (job != null && job.AoeRadius > 0)
                return (job.AoeRadius + 0.5f) * tileMeters;

            bool isBigArea = t.Contains("grande") || t.Contains("gigante") || t.Contains("diamante") || t.Contains("ultimate") || t.Contains("global");
            int radiusTiles = isBigArea ? 2 : 1;
            return (radiusTiles + 0.5f) * tileMeters;
        }

        private static void CleanseAllDebuffs(FFXICombatant unit)
        {
            if (unit?.Statuses == null || unit.Statuses.Count == 0) return;
            unit.Statuses.RemoveAll(s => s != null && PotionBuffSystem.IsDebuff(s.Type));
        }

        private static void RefundOtherCooldowns(FFXICombatant caster, string excludeSkillId, float refundSeconds)
        {
            if (caster?.SkillCooldowns == null || caster.SkillCooldowns.Count == 0 || refundSeconds <= 0f) return;
            var keys = new List<string>(caster.SkillCooldowns.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                string k = keys[i];
                if (!string.IsNullOrEmpty(excludeSkillId) && string.Equals(k, excludeSkillId, StringComparison.OrdinalIgnoreCase))
                    continue;
                float rem = caster.SkillCooldowns[k] - refundSeconds;
                if (rem <= 0f) caster.SkillCooldowns.Remove(k);
                else caster.SkillCooldowns[k] = rem;
            }
        }

        /// <summary>
        /// Executa uma habilidade conectada EXCLUSIVAMENTE à classe ativa do herói na Arena Livre 360°,
        /// aplicando custos de MP/TP, alcance, dano/cura/buff/status/knockback e Cooldown real escalonado pela força!
        /// </summary>
        public bool ExecuteClassBarSkill(string casterId, string targetId, ClassSkillBarSlotData slot, out string message)
        {
            message = "";
            var caster = Get(casterId);
            if (caster == null || !caster.IsAlive)
            {
                message = "Herói indisponível no momento.";
                return false;
            }
            if (slot == null || !slot.HasSkill)
            {
                message = "Slot de habilidade vazio para a classe atual.";
                return false;
            }
            if (!slot.IsUnlocked)
            {
                message = slot.LockReasonPt;
                return false;
            }
            if (caster.IsSkillOnCooldown(slot.SkillId))
            {
                float rem = caster.GetEffectiveSkillCooldown(slot.SkillId);
                message = $"{slot.DisplayName} em recarga ({rem:0.0}s).";
                return false;
            }
            if (caster.HasStatus(StatusEffectType.Stop) || caster.HasStatus(StatusEffectType.Petrify) ||
                caster.HasStatus(StatusEffectType.Sleep) || caster.HasStatus(StatusEffectType.Stun))
            {
                message = $"{caster.Name} está incapacitado no momento.";
                return false;
            }

            // Custo de MP alinhado ao custo oficial do slot (com descontos de equipamento/pet/colar) e TP
            var casterGear = EvaluateCombatantGear(caster);
            int baseArenaMpCost = Math.Max(0, slot.MpCost);
            int arenaMpCost = GearPassiveEffectsEngine.ComputeEffectiveSkillMpCost(casterGear, caster.EquippedNecklaceId, slot.SkillId, baseArenaMpCost);
            if (caster.CurrentMp < arenaMpCost)
            {
                message = $"MP insuficiente para {slot.DisplayName} ({caster.CurrentMp}/{arenaMpCost}).";
                return false;
            }
            if (slot.TpCost > 0 && caster.Tp < slot.TpCost)
            {
                message = $"TP insuficiente para {slot.DisplayName} ({caster.Tp}/{slot.TpCost} TP).";
                return false;
            }

            string sidLower = (slot.SkillId ?? "").ToLowerInvariant();

            // 0. Invocacao 3D Real do Espectro do Vazio (nunca aplica Poison no conjurador!)
            if (VoidSpecterSummonRules.IsVoidSpecterSkill(slot.SkillId))
                return ExecuteVoidSpecterSummonSkill(caster, targetId, slot, arenaMpCost, out message);

            // 1. Cura da classe (ex.: Ressonância do Gene Divino, Bio-Alquimista, Luminar, SolBencaoAlvorada, EteReversaoQuantica)
            if (slot.IsHeal)
            {
                caster.CurrentMp -= arenaMpCost;
                if (slot.TpCost > 0) caster.Tp = Math.Max(0, caster.Tp - slot.TpCost);
                float healGearMult = 1f + casterGear.HealingBonusPercent;
                bool isSolDawn = sidLower == ClonePathCatalog.SolBencaoAlvorada;
                bool isEteRewind = sidLower == ClonePathCatalog.EteReversaoQuantica;
                float healFrac = isEteRewind ? 0.35f : (isSolDawn ? 0.32f : 0.24f);
                int baseHeal = Math.Max(180, (int)Math.Round(caster.MaxHp * (healFrac * slot.PowerMultiplier) * healGearMult));
                int healedUnits = 0;
                float healRadius = Math.Max(ResolveSlotAoeRadiusMeters(slot), slot.RangeMax * 1.8f);
                foreach (var ally in Combatants)
                {
                    if (!ally.IsPlayerTeam || !ally.IsAlive) continue;
                    if (!slot.IsAreaOfEffect && ally.UnitId != caster.UnitId) continue;
                    if (slot.IsAreaOfEffect && Distance2D(caster, ally) > healRadius) continue;

                    bool isUndead = ally.HasStatus(StatusEffectType.Undead);
                    int perTargetHeal = isEteRewind && ally.UnitId != caster.UnitId ? Math.Max(1, baseHeal / 2) : baseHeal;
                    ApplyHealOrUndeadDamage(caster, ally, perTargetHeal, skillId: slot.SkillId, customLabel: slot.DisplayName);
                    if (!isUndead)
                    {
                        if (isSolDawn || isEteRewind)
                            CleanseAllDebuffs(ally);
                        else if (ally.Statuses != null && ally.Statuses.Count > 0)
                            ally.Statuses.RemoveAll(s => s.Type == StatusEffectType.Poison || s.Type == StatusEffectType.Slow || s.Type == StatusEffectType.Blind || s.Type == StatusEffectType.Burn);

                        if (isSolDawn)
                        {
                            ApplyOrRefreshStatus(ally, StatusEffectType.Regen, 12f);
                        }
                        else if (isEteRewind)
                        {
                            if (ally.UnitId == caster.UnitId)
                                ally.CurrentMp = Math.Min(ally.MaxMp, ally.CurrentMp + Math.Max(5, (int)Math.Round(ally.MaxMp * 0.25f)));
                            ApplyOrRefreshStatus(ally, StatusEffectType.Protect, 12f);
                            ApplyOrRefreshStatus(ally, StatusEffectType.Haste, 12f);
                        }
                        else if (slot.InflictsStatus != StatusEffectType.None)
                        {
                            ApplyOrRefreshStatus(ally, slot.InflictsStatus, 10f);
                        }
                    }
                    healedUnits++;
                }

                if (slot.CooldownTotalSeconds > 0f)
                    caster.StartSkillCooldown(slot.SkillId, slot.CooldownTotalSeconds);
                caster.TriggerGlobalCooldown();

                EmitCharacterMotionEvent(caster, caster, CharacterMotionEventKind.MagicCast, slot.SkillId);
                message = $"{caster.Name} usou {slot.DisplayName} (+{baseHeal} HP em {healedUnits} aliado(s) · CD {slot.CooldownTotalSeconds:0.#}s)!";
                Log(message);
                return true;
            }

            // 2. Buff próprio / da Party (ex.: Despertar do 3º Olho, Passo Dimensional sem alvo, Utsusemi, SolMantoSolar, EtePulsoAceleracao)
            if (slot.IsSelfOrPartyBuff)
            {
                caster.CurrentMp -= arenaMpCost;
                if (slot.TpCost > 0) caster.Tp = Math.Max(0, caster.Tp - slot.TpCost);
                StatusEffectType buff = slot.InflictsStatus != StatusEffectType.None ? slot.InflictsStatus : StatusEffectType.Protect;
                float buffDuration = sidLower == ClonePathCatalog.SolMantoSolar ? 12f : 14f;
                if (slot.IsAreaOfEffect)
                {
                    foreach (var ally in Combatants)
                    {
                        if (!ally.IsPlayerTeam || !ally.IsAlive) continue;
                        ApplyOrRefreshStatus(ally, buff, buffDuration);
                    }
                }
                else
                {
                    ApplyOrRefreshStatus(caster, buff, buffDuration);
                }

                if (sidLower == ClonePathCatalog.SolMantoSolar)
                {
                    int auraTick = Math.Max(45, (int)Math.Round((caster.Attack * 0.35f + caster.Int * 3.8f) * slot.PowerMultiplier * 0.45f));
                    FieldEntities.SpawnGroundField(
                        caster.UnitId, caster.IsPlayerTeam, slot.SkillId, "Manto da Coroa Solar",
                        ElementType.Fire, caster.PositionX, caster.PositionZ, caster.ElevationY,
                        radius: 4.0f, duration: 10.0f, tickDamage: auraTick, tickStatus: StatusEffectType.Burn, empowersAllies: false);
                    foreach (var foe in Combatants)
                    {
                        if (foe == null || !foe.IsAlive || foe.IsPlayerTeam == caster.IsPlayerTeam) continue;
                        if (Distance2D(caster, foe) <= 4.0f)
                        {
                            ApplyDamage(caster, foe, Math.Max(45, (int)Math.Round((caster.Attack * 0.45f + caster.Int * 6.5f) * slot.PowerMultiplier * 0.65f)),
                                isPhysical: false, ignoreShadows: true, element: ElementType.Fire, skillId: slot.SkillId);
                            if (foe.IsAlive) ApplyOrRefreshStatus(foe, StatusEffectType.Burn, 8f);
                        }
                    }
                }
                else if (sidLower == ClonePathCatalog.EtePulsoAceleracao)
                {
                    ApplyOrRefreshStatus(caster, StatusEffectType.Haste, 14f);
                    RefundOtherCooldowns(caster, slot.SkillId, 4.0f);
                }

                if (slot.SkillId.IndexOf("utsusemi", StringComparison.OrdinalIgnoreCase) >= 0)
                    caster.UtsusemiShadows = Math.Max(caster.UtsusemiShadows, 4);
                else if (slot.SkillId.IndexOf("rollback", StringComparison.OrdinalIgnoreCase) >= 0)
                    CastQuantumRollback(caster.UnitId, caster.UnitId);

                if (slot.CooldownTotalSeconds > 0f)
                    caster.StartSkillCooldown(slot.SkillId, slot.CooldownTotalSeconds);
                caster.TriggerGlobalCooldown();

                EmitCharacterMotionEvent(caster, caster, CharacterMotionEventKind.MagicCast, slot.SkillId);
                message = $"{caster.Name} ativou {slot.DisplayName} [{buff}] (CD {slot.CooldownTotalSeconds:0.#}s)!";
                Log(message);
                return true;
            }

            // 3. Habilidade Ofensiva (básica sem CD ou skill de classe com CD escalonado!)
            var target = Get(targetId) ?? Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
            if (target == null || !target.IsAlive)
            {
                message = "Nenhum inimigo vivo selecionado.";
                return false;
            }

            caster.EngagedTargetId = target.UnitId;
            caster.IsEngaged = true;
            caster.FacingYawDeg = ComputeYawTowards(caster.PositionX, caster.PositionZ, target.PositionX, target.PositionZ, caster.FacingYawDeg);

            bool isBlinkBehind = IsBlinkBehindSkill(slot.SkillId);
            float allowedRange = Math.Max(caster.AttackRange + 1.2f, slot.RangeMax * 2.4f);
            float dist = Distance2D(caster, target);
            if (!isBlinkBehind && dist > allowedRange)
            {
                // Se for habilidade de avanço (Investida/Rush), aproxima automaticamente!
                caster.AutoApproachEngagedTarget = true;
                if (slot.SkillId.IndexOf("passo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    slot.SkillId.IndexOf("rush", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    float dx = target.PositionX - caster.PositionX;
                    float dz = target.PositionZ - caster.PositionZ;
                    float len = Math.Max(0.01f, dist);
                    float step = Math.Min(dist - 1.6f, 4.5f);
                    if (step > 0.2f)
                    {
                        caster.PositionX += (dx / len) * step;
                        caster.PositionZ += (dz / len) * step;
                        caster.ElevationY = SampleArenaElevation(caster.PositionX, caster.PositionZ);
                    }
                }
                else
                {
                    message = $"{target.Name} está fora do alcance ({dist:0.0}m > {allowedRange:0.0}m) — aproximando...";
                    return false;
                }
            }
            else if (isBlinkBehind && dist > allowedRange)
            {
                caster.AutoApproachEngagedTarget = true;
                message = $"{target.Name} está fora do alcance ({dist:0.0}m > {allowedRange:0.0}m) — aproximando...";
                return false;
            }

            float departureX = caster.PositionX;
            float departureZ = caster.PositionZ;
            if (isBlinkBehind)
            {
                double tFwdRad = target.FacingYawDeg * (Math.PI / 180.0);
                float behindX = target.PositionX - (float)Math.Sin(tFwdRad) * 1.6f;
                float behindZ = target.PositionZ - (float)Math.Cos(tFwdRad) * 1.6f;
                ClampArenaPosition(ref behindX, ref behindZ);
                caster.PositionX = behindX;
                caster.PositionZ = behindZ;
                caster.ElevationY = SampleArenaElevation(caster.PositionX, caster.PositionZ);
                if (TerrainMap != null) caster.InWater = TerrainMap.IsInWater(caster.PositionX, caster.PositionZ);
                caster.FacingYawDeg = ComputeYawTowards(caster.PositionX, caster.PositionZ, target.PositionX, target.PositionZ, caster.FacingYawDeg);
            }

            caster.CurrentMp -= arenaMpCost;
            if (slot.TpCost > 0) caster.Tp = Math.Max(0, caster.Tp - slot.TpCost);

            bool isMagical = slot.Element != ElementType.Physical;
            float baseStat = isMagical ? (caster.Attack * 0.45f + caster.Int * 6.5f) : (caster.Attack * 0.65f + caster.WeaponDamage * 2.4f);
            int totalDamage = 0;
            int hitTargets = 0;

            float resolvedRadius = ResolveSlotAoeRadiusMeters(slot);
            var victims = new List<FFXICombatant> { target };
            if (slot.IsAreaOfEffect && sidLower != ClonePathCatalog.EteDobraRealidade)
            {
                foreach (var foe in Combatants)
                {
                    if (foe.IsPlayerTeam || !foe.IsAlive || foe.UnitId == target.UnitId) continue;
                    if (Distance2D(target, foe) <= resolvedRadius)
                        victims.Add(foe);
                }
            }

            bool applyMeteorKnockback = slot.AppliesKnockback || sidLower == ClonePathCatalog.VazChuvaMeteoros;
            for (int v = 0; v < victims.Count; v++)
            {
                var foe = victims[v];
                bool foeTemporalVulnerable = foe.HasStatus(StatusEffectType.Slow) || foe.HasStatus(StatusEffectType.Stop);
                float ultTemporalMult = (sidLower == ClonePathCatalog.EteJuizoEternidade && foeTemporalVulnerable) ? 2.0f : 1.0f;
                int rawDmg = Math.Max(45, (int)Math.Round(baseStat * slot.PowerMultiplier * (v == 0 ? 1.0f : 0.80f) * ultTemporalMult));
                int hpBefore = foe.CurrentHp;
                ApplyDamage(caster, foe, rawDmg, !isMagical, ignoreShadows: slot.IsAreaOfEffect, element: slot.Element,
                    isCritical: isBlinkBehind || ultTemporalMult > 1.5f, skillId: slot.SkillId);
                int dealt = Math.Max(0, hpBefore - foe.CurrentHp);
                totalDamage += dealt;
                hitTargets++;

                // Eco Temporal de EteFraturaEspaco (+65% dano, DOBRADO em Slow/Stop!)
                if (sidLower == ClonePathCatalog.EteFraturaEspaco && foe.IsAlive)
                {
                    int echoDmg = Math.Max(25, (int)Math.Round(rawDmg * 0.65f * (foeTemporalVulnerable ? 2.0f : 1.0f)));
                    int echoBefore = foe.CurrentHp;
                    ApplyDamage(caster, foe, echoDmg, isPhysical: false, ignoreShadows: true, element: ElementType.Cosmic,
                        isCritical: foeTemporalVulnerable, skillId: slot.SkillId);
                    totalDamage += Math.Max(0, echoBefore - foe.CurrentHp);
                }

                if (foe.IsAlive)
                {
                    if (sidLower == ClonePathCatalog.EteCampoEstase)
                    {
                        if (foe.HasStatus(StatusEffectType.Slow))
                        {
                            foe.Statuses.RemoveAll(s => s.Type == StatusEffectType.Slow);
                            ApplyOrRefreshStatus(foe, StatusEffectType.Stop, 10f);
                        }
                        else
                        {
                            ApplyOrRefreshStatus(foe, StatusEffectType.Slow, 10f);
                        }
                    }
                    else if (sidLower == ClonePathCatalog.EteJuizoEternidade)
                    {
                        var stopSt = foe.Statuses?.Find(s => s.Type == StatusEffectType.Stop && s.RemainingSeconds > 0f);
                        if (stopSt != null) stopSt.RemainingSeconds += 8f;
                        else ApplyOrRefreshStatus(foe, StatusEffectType.Stop, 8f);
                    }
                    else if (sidLower == ClonePathCatalog.VazNevoaVenenosa)
                    {
                        ApplyOrRefreshStatus(foe, StatusEffectType.Poison, 12f);
                        ApplyOrRefreshStatus(foe, StatusEffectType.Pressagio, 12f);
                    }
                    else if (sidLower == ClonePathCatalog.VazMaldicaoAbissal)
                    {
                        ApplyOrRefreshStatus(foe, StatusEffectType.Pressagio, 12f);
                        ApplyOrRefreshStatus(foe, StatusEffectType.Slow, 10f);
                        ApplyOrRefreshStatus(foe, StatusEffectType.Blind, 10f);
                    }
                    else if (sidLower == ClonePathCatalog.VazColapsoApocalipse)
                    {
                        ApplyOrRefreshStatus(foe, StatusEffectType.Poison, 12f);
                        ApplyOrRefreshStatus(foe, StatusEffectType.Pressagio, 12f);
                        ApplyOrRefreshStatus(foe, StatusEffectType.Stun, 6f);
                    }
                    else if (sidLower == ClonePathCatalog.SolSupernovaEterna)
                    {
                        ApplyOrRefreshStatus(foe, StatusEffectType.Burn, 10f);
                        ApplyOrRefreshStatus(foe, StatusEffectType.Stun, 6f);
                    }
                    else if (slot.InflictsStatus != StatusEffectType.None &&
                        slot.InflictsStatus != StatusEffectType.Haste && slot.InflictsStatus != StatusEffectType.Protect && slot.InflictsStatus != StatusEffectType.Regen)
                    {
                        ApplyOrRefreshStatus(foe, slot.InflictsStatus, 7f);
                    }
                }

                if (foe.IsAlive && applyMeteorKnockback)
                {
                    float dx = foe.PositionX - caster.PositionX;
                    float dz = foe.PositionZ - caster.PositionZ;
                    float len = Math.Max(0.01f, (float)Math.Sqrt(dx * dx + dz * dz));
                    float nextX = foe.PositionX + (dx / len) * 2.2f;
                    float nextZ = foe.PositionZ + (dz / len) * 2.2f;
                    ClampArenaPosition(ref nextX, ref nextZ);
                    foe.PositionX = nextX;
                    foe.PositionZ = nextZ;
                    foe.ElevationY = SampleArenaElevation(foe.PositionX, foe.PositionZ);
                }
            }

            // Pós-imagem explosiva na origem ao conjurar EteDobraRealidade
            if (sidLower == ClonePathCatalog.EteDobraRealidade)
            {
                float afterimageRadius = resolvedRadius > 0.5f ? resolvedRadius : 3.2f;
                int afterimageRaw = Math.Max(40, (int)Math.Round(baseStat * slot.PowerMultiplier * 0.72f));
                foreach (var foe in Combatants)
                {
                    if (foe == null || !foe.IsAlive || foe.IsPlayerTeam == caster.IsPlayerTeam) continue;
                    float dx = foe.PositionX - departureX;
                    float dz = foe.PositionZ - departureZ;
                    if (dx * dx + dz * dz <= afterimageRadius * afterimageRadius)
                    {
                        int before = foe.CurrentHp;
                        ApplyDamage(caster, foe, afterimageRaw, isPhysical: false, ignoreShadows: true, element: ElementType.Cosmic, skillId: slot.SkillId);
                        totalDamage += Math.Max(0, before - foe.CurrentHp);
                    }
                }
            }

            // Efeitos secundários de área/invocação/cura dos 3 Caminhos do Clone
            float healGearMultOff = 1f + casterGear.HealingBonusPercent;
            if (sidLower == ClonePathCatalog.SolJulgamentoRadiante)
            {
                int heal = Math.Max(80, (int)Math.Round(caster.MaxHp * 0.18f * slot.PowerMultiplier * healGearMultOff));
                foreach (var ally in Combatants)
                    if (ally.IsPlayerTeam && ally.IsAlive) ApplyHealOrUndeadDamage(caster, ally, heal, skillId: slot.SkillId);
            }
            else if (sidLower == ClonePathCatalog.SolSupernovaEterna)
            {
                int heal = Math.Max(120, (int)Math.Round(caster.MaxHp * 0.28f * slot.PowerMultiplier * healGearMultOff));
                foreach (var ally in Combatants)
                {
                    if (!ally.IsPlayerTeam || !ally.IsAlive) continue;
                    ApplyHealOrUndeadDamage(caster, ally, heal, skillId: slot.SkillId);
                    if (!ally.HasStatus(StatusEffectType.Undead))
                        ApplyOrRefreshStatus(ally, StatusEffectType.Regen, 12f);
                }
            }
            else if (sidLower == ClonePathCatalog.VazNevoaVenenosa)
            {
                int mistTick = Math.Max(35, (int)Math.Round(baseStat * Math.Max(0.4f, slot.PowerMultiplier * 0.34f) * 0.35f));
                FieldEntities.SpawnGroundField(
                    caster.UnitId, caster.IsPlayerTeam, slot.SkillId, "Névoa Pestilenta",
                    ElementType.Dark, target.PositionX, target.PositionZ, target.ElevationY,
                    radius: resolvedRadius, duration: 4.5f, tickDamage: mistTick, tickStatus: StatusEffectType.Poison, empowersAllies: false);
            }
            else if (sidLower == ClonePathCatalog.VazMaldicaoAbissal && totalDamage > 0)
            {
                int siphon = Math.Max(1, (int)Math.Round(totalDamage * 0.20f));
                ApplyHealOrUndeadDamage(caster, caster, siphon, skillId: slot.SkillId, customLabel: "DRENO");
            }
            else if (sidLower == ClonePathCatalog.VazBuracoNegro)
            {
                int vortexTick = Math.Max(45, (int)Math.Round(baseStat * Math.Max(0.55f, slot.PowerMultiplier * 0.36f) * 0.35f));
                FieldEntities.SpawnFloatingOrb(
                    caster.UnitId, caster.IsPlayerTeam, slot.SkillId, "Buraco Negro",
                    ElementType.Dark, target.PositionX, target.PositionZ, target.ElevationY,
                    radius: resolvedRadius, duration: 4.2f, tickDamage: vortexTick, pullMetersPerSec: 4.8f, charges: 6);
            }
            else if (sidLower == ClonePathCatalog.VazColapsoApocalipse)
            {
                int ultTick = Math.Max(60, (int)Math.Round(baseStat * Math.Max(0.8f, slot.PowerMultiplier * 0.35f) * 0.40f));
                FieldEntities.SpawnFloatingOrb(
                    caster.UnitId, caster.IsPlayerTeam, slot.SkillId, "Eclipse Supremo",
                    ElementType.Dark, target.PositionX, target.PositionZ, target.ElevationY,
                    radius: resolvedRadius, duration: 5.0f, tickDamage: ultTick, pullMetersPerSec: 6.4f, charges: 8);
                SpawnSingleVoidSpecter(caster, target.PositionX + 1.9f, target.PositionZ, target, ClonePathCatalog.VazInvocarEspectro, 1.35f);
                SpawnSingleVoidSpecter(caster, target.PositionX - 1.9f, target.PositionZ, target, ClonePathCatalog.VazInvocarEspectro, 1.35f);
            }
            else if (sidLower == ClonePathCatalog.EteJuizoEternidade)
            {
                ApplyOrRefreshStatus(caster, StatusEffectType.Haste, 12f);
                RefundOtherCooldowns(caster, slot.SkillId, 6.0f);
            }

            // Efeitos benéficos secundários na Party (ex.: Passo Dimensional -> Haste; Espiral da Borboleta -> Haste + Regen; Protect/Regen em ofensivas)
            if (slot.InflictsStatus == StatusEffectType.Haste ||
                slot.InflictsStatus == StatusEffectType.Protect ||
                slot.InflictsStatus == StatusEffectType.Regen)
            {
                if (slot.IsAreaOfEffect)
                {
                    foreach (var ally in Combatants)
                    {
                        if (!ally.IsPlayerTeam || !ally.IsAlive) continue;
                        ApplyOrRefreshStatus(ally, slot.InflictsStatus, 10f);
                        if (slot.InflictsStatus == StatusEffectType.Haste)
                            ApplyOrRefreshStatus(ally, StatusEffectType.Regen, 10f);
                    }
                }
                else
                {
                    ApplyOrRefreshStatus(caster, slot.InflictsStatus, slot.InflictsStatus == StatusEffectType.Haste ? 6f : 10f);
                }
            }

            if (slot.IsBasicFreeSkill)
                caster.Tp = Math.Min(3000, caster.Tp + 240);
            else if (slot.TpCost <= 0)
                caster.Tp = Math.Min(3000, caster.Tp + 140);

            if (slot.CooldownTotalSeconds > 0f)
                caster.StartSkillCooldown(slot.SkillId, slot.CooldownTotalSeconds);
            caster.TriggerGlobalCooldown();

            EmitCharacterMotionEvent(
                caster, target,
                slot.IsBasicFreeSkill ? CharacterMotionEventKind.AutoAttack : (slot.TpCost > 0 ? CharacterMotionEventKind.WeaponSkill : CharacterMotionEventKind.MagicCast),
                slot.SkillId);

            string cdTag = $"CD {slot.CooldownTotalSeconds:0.#}s";
            message = $"{caster.Name} usou {slot.DisplayName} ({totalDamage} dano em {hitTargets} alvo(s) · {cdTag})!";
            Log(message);
            return true;
        }

        private float SpawnSingleVoidSpecter(
            FFXICombatant caster,
            float spawnX,
            float spawnZ,
            FFXICombatant target,
            string skillId,
            float basePower)
        {
            bool isAscended = caster.IsVoidSpecterAscended;
            float dur = VoidSpecterSummonRules.ResolveDurationSeconds(isAscended);
            float effPower = Math.Max(1.0f, basePower) * Math.Max(1.0f, caster.VoidSpecterTreePowerMultiplier);

            ClampArenaPosition(ref spawnX, ref spawnZ);
            float spawnY = SampleArenaElevation(spawnX, spawnZ);
            float facingYaw = target != null
                ? ComputeYawTowards(spawnX, spawnZ, target.PositionX, target.PositionZ, caster.FacingYawDeg)
                : caster.FacingYawDeg;

            int newId = _voidSpecterRoster.Spawn(spawnX, spawnZ, dur, effPower, isAscended, out int evictedId);
            if (evictedId > 0)
            {
                if (_voidSpecterMeta.TryGetValue(evictedId, out var evMeta))
                {
                    EmitVoidSpecterEvent(new RealTimeSpecterEvent
                    {
                        Kind = RealTimeSpecterEventKind.Expired,
                        SpecterId = evictedId,
                        CasterUnitId = evMeta.CasterUnitId,
                        TargetUnitId = evMeta.CurrentTargetUnitId,
                        OriginX = evMeta.LastX,
                        OriginY = evMeta.LastY,
                        OriginZ = evMeta.LastZ,
                        TargetX = evMeta.LastX,
                        TargetY = evMeta.LastY,
                        TargetZ = evMeta.LastZ,
                        IsAscended = evMeta.IsAscended
                    });
                    _voidSpecterMeta.Remove(evictedId);
                }
            }

            _voidSpecterMeta[newId] = new VoidSpecterOwnerMeta
            {
                CasterUnitId = caster.UnitId,
                IsPlayerTeam = caster.IsPlayerTeam,
                SkillId = skillId,
                DurationSeconds = dur,
                FacingYawDeg = facingYaw,
                CurrentTargetUnitId = target != null ? target.UnitId : "",
                LastX = spawnX,
                LastY = spawnY,
                LastZ = spawnZ,
                IsAscended = isAscended
            };
            SyncActiveVoidSpecterList();

            EmitVoidSpecterEvent(new RealTimeSpecterEvent
            {
                Kind = RealTimeSpecterEventKind.Spawned,
                SpecterId = newId,
                CasterUnitId = caster.UnitId,
                TargetUnitId = target != null ? target.UnitId : "",
                OriginX = spawnX,
                OriginY = spawnY,
                OriginZ = spawnZ,
                TargetX = target != null ? target.PositionX : spawnX,
                TargetY = target != null ? target.ElevationY : spawnY,
                TargetZ = target != null ? target.PositionZ : spawnZ,
                IsAscended = isAscended
            });
            return dur;
        }

        private bool ExecuteVoidSpecterSummonSkill(
            FFXICombatant caster,
            string targetId,
            ClassSkillBarSlotData slot,
            int arenaMpCost,
            out string message)
        {
            caster.CurrentMp -= arenaMpCost;
            if (slot.TpCost > 0) caster.Tp = Math.Max(0, caster.Tp - slot.TpCost);

            var target = !string.IsNullOrEmpty(targetId) ? Get(targetId) : null;
            if (target == null || !target.IsAlive || target.IsPlayerTeam == caster.IsPlayerTeam)
                target = FindNearestAliveOpponent(caster);

            float dirX;
            float dirZ;
            if (target != null && target.IsAlive)
            {
                float tdx = target.PositionX - caster.PositionX;
                float tdz = target.PositionZ - caster.PositionZ;
                float tlen = (float)Math.Sqrt(tdx * tdx + tdz * tdz);
                if (tlen > 0.05f)
                {
                    dirX = tdx / tlen;
                    dirZ = tdz / tlen;
                }
                else
                {
                    float rad = caster.FacingYawDeg * (float)(Math.PI / 180.0);
                    dirX = (float)Math.Sin(rad);
                    dirZ = (float)Math.Cos(rad);
                }
                caster.FacingYawDeg = ComputeYawTowards(caster.PositionX, caster.PositionZ, target.PositionX, target.PositionZ, caster.FacingYawDeg);
            }
            else
            {
                float rad = caster.FacingYawDeg * (float)(Math.PI / 180.0);
                dirX = (float)Math.Sin(rad);
                dirZ = (float)Math.Cos(rad);
            }

            float basePower = slot.PowerMultiplier > 0f ? slot.PowerMultiplier : 1.42f;
            float dur = SpawnSingleVoidSpecter(caster, caster.PositionX + dirX * 1.8f, caster.PositionZ + dirZ * 1.8f, target, slot.SkillId, basePower);

            if (slot.CooldownTotalSeconds > 0f)
                caster.StartSkillCooldown(slot.SkillId, slot.CooldownTotalSeconds);
            caster.TriggerGlobalCooldown();

            EmitCharacterMotionEvent(caster, target ?? caster, CharacterMotionEventKind.MagicCast, slot.SkillId);
            message = $"{caster.Name} invocou um Espectro do Vazio por {dur:0}s!";
            Log(message);
            return true;
        }

        private void DismissVoidSpectersForUnit(string unitId)
        {
            if (string.IsNullOrEmpty(unitId) || _voidSpecterRoster.Count == 0) return;

            bool anyRemaining = false;
            var toExpire = new List<int>(4);
            var active = _voidSpecterRoster.ActiveSpecters;
            for (int i = 0; i < active.Count; i++)
            {
                var sim = active[i];
                if (_voidSpecterMeta.TryGetValue(sim.Id, out var meta) && string.Equals(meta.CasterUnitId, unitId, StringComparison.Ordinal))
                    toExpire.Add(sim.Id);
                else
                    anyRemaining = true;
            }
            if (toExpire.Count == 0) return;

            if (!anyRemaining)
            {
                ClearActiveVoidSpecters(emitExpiredEvents: true);
                return;
            }

            for (int i = 0; i < active.Count; i++)
            {
                var sim = active[i];
                if (_voidSpecterMeta.TryGetValue(sim.Id, out var meta) && string.Equals(meta.CasterUnitId, unitId, StringComparison.Ordinal))
                    sim.RemainingSeconds = 0f;
            }
            _voidSpecterRoster.Step(0.001f, 0f, 0f, _voidSpecterElapsedSeconds, null, _specterFireScratch, _specterExpiredScratch);
            for (int i = 0; i < _specterExpiredScratch.Count; i++)
            {
                int expId = _specterExpiredScratch[i];
                if (_voidSpecterMeta.TryGetValue(expId, out var expMeta))
                {
                    EmitVoidSpecterEvent(new RealTimeSpecterEvent
                    {
                        Kind = RealTimeSpecterEventKind.Expired,
                        SpecterId = expId,
                        CasterUnitId = expMeta.CasterUnitId,
                        TargetUnitId = expMeta.CurrentTargetUnitId,
                        OriginX = expMeta.LastX,
                        OriginY = expMeta.LastY,
                        OriginZ = expMeta.LastZ,
                        TargetX = expMeta.LastX,
                        TargetY = expMeta.LastY,
                        TargetZ = expMeta.LastZ,
                        IsAscended = expMeta.IsAscended
                    });
                    _voidSpecterMeta.Remove(expId);
                }
            }
            SyncActiveVoidSpecterList();
        }

        private void TickVoidSpecters(float dt)
        {
            _voidSpecterElapsedSeconds += dt;
            if (_voidSpecterRoster.Count == 0)
            {
                if (ActiveVoidSpecters.Count > 0) ActiveVoidSpecters.Clear();
                return;
            }
            if (Combatants.Count == 0)
            {
                ClearActiveVoidSpecters(emitExpiredEvents: true);
                return;
            }

            bool hasHero = false;
            float heroX = 0f;
            float heroZ = 0f;
            bool primaryTeam = true;
            var sims = _voidSpecterRoster.ActiveSpecters;
            for (int i = 0; i < sims.Count; i++)
            {
                var sim = sims[i];
                if (!_voidSpecterMeta.TryGetValue(sim.Id, out var meta))
                {
                    sim.RemainingSeconds = 0f;
                    continue;
                }
                var caster = Get(meta.CasterUnitId);
                if (caster == null || !caster.IsAlive)
                {
                    sim.RemainingSeconds = 0f;
                    continue;
                }
                if (!hasHero)
                {
                    hasHero = true;
                    heroX = caster.PositionX;
                    heroZ = caster.PositionZ;
                    primaryTeam = caster.IsPlayerTeam;
                }
            }

            _specterTargetScratch.Clear();
            for (int i = 0; i < Combatants.Count; i++)
            {
                var c = Combatants[i];
                if (c == null || !c.IsAlive || c.IsPlayerTeam == primaryTeam) continue;
                float bodyRadius = (c.HasTailSpikeFlail || c.MaxHp >= 5000) ? 1.25f : 0.6f;
                bool isBoss = c.HasTailSpikeFlail || c.MaxHp >= 5000;
                _specterTargetScratch.Add(new VoidSpecterTargetCandidate(i, c.PositionX, c.PositionZ, bodyRadius, isBoss));
            }

            _voidSpecterRoster.Step(dt, heroX, heroZ, _voidSpecterElapsedSeconds, _specterTargetScratch, _specterFireScratch, _specterExpiredScratch);

            for (int i = 0; i < _specterExpiredScratch.Count; i++)
            {
                int expId = _specterExpiredScratch[i];
                if (_voidSpecterMeta.TryGetValue(expId, out var expMeta))
                {
                    EmitVoidSpecterEvent(new RealTimeSpecterEvent
                    {
                        Kind = RealTimeSpecterEventKind.Expired,
                        SpecterId = expId,
                        CasterUnitId = expMeta.CasterUnitId,
                        TargetUnitId = expMeta.CurrentTargetUnitId,
                        OriginX = expMeta.LastX,
                        OriginY = expMeta.LastY,
                        OriginZ = expMeta.LastZ,
                        TargetX = expMeta.LastX,
                        TargetY = expMeta.LastY,
                        TargetZ = expMeta.LastZ,
                        IsAscended = expMeta.IsAscended
                    });
                    _voidSpecterMeta.Remove(expId);
                }
            }

            for (int i = 0; i < _voidSpecterRoster.ActiveSpecters.Count; i++)
            {
                var sim = _voidSpecterRoster.ActiveSpecters[i];
                float cx = sim.PosX;
                float cz = sim.PosZ;
                ClampArenaPosition(ref cx, ref cz);
                if (Math.Abs(cx - sim.PosX) > 1e-4f || Math.Abs(cz - sim.PosZ) > 1e-4f)
                    _voidSpecterRoster.TrySetPosition(sim.Id, cx, cz);
                float cy = SampleArenaElevation(cx, cz);

                if (_voidSpecterMeta.TryGetValue(sim.Id, out var meta))
                {
                    meta.LastX = cx;
                    meta.LastY = cy;
                    meta.LastZ = cz;
                    if (sim.HasTarget)
                        meta.FacingYawDeg = ComputeYawTowards(cx, cz, sim.LastTargetX, sim.LastTargetZ, meta.FacingYawDeg);
                    else
                        meta.FacingYawDeg = ComputeYawTowards(cx, cz, heroX, heroZ, meta.FacingYawDeg);
                    _voidSpecterMeta[sim.Id] = meta;
                }
            }

            for (int i = 0; i < _specterFireScratch.Count; i++)
            {
                var cmd = _specterFireScratch[i];
                FFXICombatant enemy = (cmd.TargetId >= 0 && cmd.TargetId < Combatants.Count) ? Combatants[cmd.TargetId] : null;
                if (enemy == null || !enemy.IsAlive) continue;
                if (!_voidSpecterMeta.TryGetValue(cmd.SpecterId, out var meta)) continue;

                var caster = Get(meta.CasterUnitId) ?? Combatants.Find(u => u != null && u.IsAlive && u.IsPlayerTeam == meta.IsPlayerTeam);
                if (caster == null || !caster.IsAlive) continue;

                meta.CurrentTargetUnitId = enemy.UnitId;
                meta.FacingYawDeg = ComputeYawTowards(cmd.OriginX, cmd.OriginZ, enemy.PositionX, enemy.PositionZ, meta.FacingYawDeg);
                _voidSpecterMeta[cmd.SpecterId] = meta;

                var casterGear = EvaluateCombatantGear(caster);
                var targetGear = EvaluateCombatantGear(enemy);
                float baseStat = caster.Attack * 0.45f + caster.Int * 6.5f;
                float magicGearMult = 1.0f + casterGear.MagicalDamageBonusPercent;
                float baseElemResist = enemy.GetEffectiveElementalResistFraction(ElementType.Dark);
                float totalElemRes = Math.Min(0.95f, Math.Max(-0.50f, baseElemResist + targetGear.AllElementalResistPercent));
                float elemMult = baseElemResist >= 0.999f ? 0f : Math.Max(0.05f, 1f - totalElemRes);
                float dayWeatherMult = 1f + Math.Max(-0.25f, Math.Min(0.45f,
                    FFXIEnvironmentAndPhysicsSystem.ComputeDayAndWeatherBonus(ElementType.Dark, CurrentDay, CurrentWeather)));

                if (elemMult <= 0.001f)
                {
                    EmitDamagePopup(enemy, caster, 0, ElementType.Dark, isDodge: true, skillId: ClonePathCatalog.VazInvocarEspectro, customLabel: "IMUNE");
                }
                else
                {
                    int rawDmg = Math.Max(35, (int)Math.Round(baseStat * cmd.BoltPowerMultiplier * magicGearMult * elemMult * dayWeatherMult));
                    int hpBefore = enemy.CurrentHp;
                    ApplyDamage(
                        caster,
                        enemy,
                        rawDmg,
                        isPhysical: false,
                        ignoreShadows: true,
                        element: ElementType.Dark,
                        isCritical: cmd.IsOvercharge,
                        isPoison: false,
                        skillId: ClonePathCatalog.VazInvocarEspectro,
                        allowReflect: false);
                    int dealt = Math.Max(0, hpBefore - enemy.CurrentHp);

                    if (enemy.IsAlive)
                        ApplyOrRefreshStatus(enemy, StatusEffectType.Poison, 10f);

                    string boltTag = cmd.IsOvercharge ? "PODER DO VAZIO [SOBRECARGA]" : "Poder do Vazio";
                    Log($"[Espectro #{cmd.ShotNumber}] {boltTag} atingiu {enemy.Name} ({dealt} dano · Poison)!");
                }

                EmitVoidSpecterEvent(new RealTimeSpecterEvent
                {
                    Kind = RealTimeSpecterEventKind.BoltFired,
                    SpecterId = cmd.SpecterId,
                    CasterUnitId = caster.UnitId,
                    TargetUnitId = enemy.UnitId,
                    OriginX = cmd.OriginX,
                    OriginY = SampleArenaElevation(cmd.OriginX, cmd.OriginZ),
                    OriginZ = cmd.OriginZ,
                    TargetX = enemy.PositionX,
                    TargetY = enemy.ElevationY,
                    TargetZ = enemy.PositionZ,
                    BoltPowerMultiplier = cmd.BoltPowerMultiplier,
                    ShotNumber = cmd.ShotNumber,
                    IsOvercharge = cmd.IsOvercharge,
                    IsAscended = cmd.IsAscended
                });
            }

            SyncActiveVoidSpecterList();
        }

        private void SyncActiveVoidSpecterList()
        {
            ActiveVoidSpecters.Clear();
            var sims = _voidSpecterRoster.ActiveSpecters;
            for (int i = 0; i < sims.Count; i++)
            {
                var sim = sims[i];
                _voidSpecterMeta.TryGetValue(sim.Id, out var meta);
                ActiveVoidSpecters.Add(new ActiveRealTimeSpecter
                {
                    SpecterId = sim.Id,
                    CasterUnitId = meta.CasterUnitId ?? "",
                    IsPlayerTeam = meta.IsPlayerTeam,
                    SkillId = meta.SkillId ?? ClonePathCatalog.VazInvocarEspectro,
                    PositionX = sim.PosX,
                    PositionZ = sim.PosZ,
                    ElevationY = meta.LastY,
                    FacingYawDeg = meta.FacingYawDeg,
                    DurationSeconds = meta.DurationSeconds > 0f ? meta.DurationSeconds : VoidSpecterSummonRules.ResolveDurationSeconds(sim.IsAscended),
                    RemainingSeconds = sim.RemainingSeconds,
                    AttackCooldownSeconds = sim.AttackCooldownSeconds,
                    EffectivePowerMultiplier = sim.EffectivePowerMultiplier,
                    IsAscended = sim.IsAscended,
                    ShotCount = sim.ShotCount,
                    CurrentTargetUnitId = meta.CurrentTargetUnitId ?? "",
                    TargetX = sim.LastTargetX,
                    TargetZ = sim.LastTargetZ,
                    HasTarget = sim.HasTarget,
                    OrbitPhaseOffsetRad = sim.OrbitPhaseOffsetRad
                });
            }
        }

        private void ClampArenaPosition(ref float x, ref float z)
        {
            float maxRadius = Math.Max(0f, ArenaRadius - 1.0f);
            float relX = x - ArenaCenterX;
            float relZ = z - ArenaCenterZ;
            float radDist = (float)Math.Sqrt(relX * relX + relZ * relZ);
            if (radDist > maxRadius && radDist > 0.001f)
            {
                float clamp = maxRadius / radDist;
                x = ArenaCenterX + relX * clamp;
                z = ArenaCenterZ + relZ * clamp;
            }
        }

        private void Log(string msg)
        {
            CombatLog.Add(msg);
            if (CombatLog.Count > 60) CombatLog.RemoveAt(0);
        }
    }
}
