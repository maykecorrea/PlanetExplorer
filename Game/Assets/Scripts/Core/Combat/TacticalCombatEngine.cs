using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Evento unificado de número de dano/cura/esquiva flutuante para todos os modos de combate
    /// (Arena Livre 360°, Combate Tático FFT, PvP e Capítulo I — Khar-Dûn).
    /// </summary>
    public sealed class CombatDamagePopupEvent
    {
        public string TargetUnitId;
        public string AttackerUnitId;
        public int Amount;
        public ElementType Element = ElementType.Physical;
        public bool IsCritical;
        public bool IsHeadshot;
        public bool IsHeal;
        public bool IsPoison;
        public bool IsDodge;
        public bool IsBlock;
        public string SkillId;
        public string CustomLabel;
        public float WorldX;
        public float WorldZ;
        /// <summary>Arco posicional do golpe (Frente / Flanco / Costas), nulo para cura/DoT/avisos.</summary>
        public RelativeArc? AttackArc;
        /// <summary>True quando o alvo do evento pertence ao time do jogador (herói/aliados).</summary>
        public bool TargetIsPlayerTeam;
    }

    public class CombatHitReport
    {
        public string AttackerId;
        public string TargetId;
        public string SkillName;
        public string SkillId;
        public ElementType Element;
        public bool IsHeal;
        public bool Hit;
        public bool IsCritical;
        public bool IsHeadshot;
        public RelativeArc Arc;
        public int HeightDelta;
        public float ArcMultiplierRolled;
        public float CritMultiplierRolled;
        public float HeadshotMultiplierRolled;
        public float KnockbackMeters;
        public int KnockbackTiles;
        public string ImpactBreakdown;
        public int FinalAmount;
        public bool TargetDefeated;
        public StatusEffectType AppliedStatus;
        public int XpEarned;
        public int JpEarned;
    }

    public class CombatTurnNotification
    {
        public string UnitId;
        public bool IsPlayerUnit;
    }

    public enum BattlefieldDropKind
    {
        HumanCrystal = 0,  // Humano morre permanentemente -> vira Cristal
        MonsterRemains = 1 // Criatura/Monstro morre permanentemente -> vira Ossada respectiva à espécie
    }

    public enum BattlefieldDropOutcome
    {
        EquipmentOrLoot = 0, // 1º: Equipa/dropa itens (Equipamento p/ humano, Poções/Loots p/ monstro)
        RestoreHpMp = 1,     // 2º: Enche Vida (HP) e Mana (MP) de quem passar por cima
        LearnSkill = 2       // 3º: Aprende habilidade da Universidade (humano) ou habilidade única rara da espécie (monstro)
    }

    [Serializable]
    public class BattlefieldDropObject
    {
        public string DropId;
        public BattlefieldDropKind Kind;
        public BattlefieldDropOutcome Outcome;
        public TileCoord Position;
        public string OriginUnitName;
        public string MonsterSpeciesId;
        public string RemainsLabel;
        public string BonusItemId;
        public int BonusGold = 45;
        public List<string> LearnableSkillIds = new List<string>();
        public bool Collected;
    }

    public sealed class TacticalVoidSpecter
    {
        public int SpecterId;
        public string CasterUnitId;
        public bool IsPlayerTeam;
        public string SkillId;
        public TileCoord Position;
        public int TurnsRemaining;
        public int ShotCount;
        public float EffectivePowerMultiplier;
        public bool IsAscended;
        public TileCoord LastTargetPosition;
        public string LastTargetUnitId;
        internal bool FiredOnCtThisRound;
    }

    /// <summary>
    /// Motor de Combate Tático em Tempo Real (Active Time Tactics estilo Final Fantasy Tactics):
    /// - Barra CT preenche em tempo real com suporte a Pausa Tática
    /// - Pathfinding 3D respeitando altura máxima de pulo (Jump)
    /// - Bônus de elevação, direcionalidade (Frente/Flanco/Costas), AoE, Status e EXP/JP
    /// - Morte em 3 Rounds (unidades e bichos caídos têm 3 rounds para reviver; senão viram Bola Biológica ou Baú!)
    /// </summary>
    public class TacticalCombatEngine
    {
        public const int TacticalSpecterAttackRange = 5;

        public WorldGrid3D Grid { get; }
        public List<CombatUnitState> Units { get; } = new List<CombatUnitState>();
        public List<BattlefieldDropObject> FieldDrops { get; } = new List<BattlefieldDropObject>();
        public List<string> CombatEventsLog { get; } = new List<string>();
        public List<CombatDamagePopupEvent> PendingDamagePopupEvents { get; } = new List<CombatDamagePopupEvent>();
        public List<TacticalVoidSpecter> ActiveVoidSpecters { get; } = new List<TacticalVoidSpecter>();
        public int ActiveVoidSpecterCount => ActiveVoidSpecters.Count;
        public bool IsActive { get; private set; }

        public IReadOnlyList<TacticalVoidSpecter> GetActiveVoidSpectersSnapshot()
        {
            var snapshot = new List<TacticalVoidSpecter>(ActiveVoidSpecters.Count);
            for (int i = 0; i < ActiveVoidSpecters.Count; i++)
            {
                var s = ActiveVoidSpecters[i];
                if (s == null) continue;
                snapshot.Add(new TacticalVoidSpecter
                {
                    SpecterId = s.SpecterId,
                    CasterUnitId = s.CasterUnitId,
                    IsPlayerTeam = s.IsPlayerTeam,
                    SkillId = s.SkillId,
                    Position = s.Position,
                    TurnsRemaining = s.TurnsRemaining,
                    ShotCount = s.ShotCount,
                    EffectivePowerMultiplier = s.EffectivePowerMultiplier,
                    IsAscended = s.IsAscended,
                    LastTargetPosition = s.LastTargetPosition,
                    LastTargetUnitId = s.LastTargetUnitId
                });
            }
            return snapshot;
        }

        private void EmitDamagePopup(
            CombatUnitState target,
            CombatUnitState attacker,
            int amount,
            ElementType element,
            bool isCritical = false,
            bool isHeadshot = false,
            bool isHeal = false,
            bool isPoison = false,
            bool isDodge = false,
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
                SkillId = skillId,
                CustomLabel = customLabel,
                WorldX = target.Position.X,
                WorldZ = target.Position.Z,
                AttackArc = attackArc,
                TargetIsPlayerTeam = target.IsPlayerTeam
            });
            if (PendingDamagePopupEvents.Count > 64)
                PendingDamagePopupEvents.RemoveAt(0);
        }
        public bool IsTacticalPaused { get; set; }
        public float EventElementalMultiplier { get; set; } = 1.0f;

        private readonly Random _rng;
        private float _roundTimer;
        private int _nextTacticalSpecterId = 1;
        public const float SecondsPerDownedRound = 4.0f; // A cada round tático de CT, decrementa o contador de 3 rounds dos caídos

        public TacticalCombatEngine(WorldGrid3D grid, Random rng = null)
        {
            Grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _rng = rng ?? new Random(1337);
        }

        public void StartEncounter(IEnumerable<CombatUnitState> participants, float eventElementalMultiplier = 1.0f)
        {
            Units.Clear();
            FieldDrops.Clear();
            CombatEventsLog.Clear();
            ActiveVoidSpecters.Clear();
            _nextTacticalSpecterId = 1;
            _roundTimer = 0f;
            Units.AddRange(participants);
            foreach (var u in Units)
            {
                if (!u.UnlockedSkillIds.Contains("skill_basic_strike"))
                    u.UnlockedSkillIds.Add("skill_basic_strike");
                if (!u.UnlockedSkillIds.Contains("skill_revive_spark"))
                    u.UnlockedSkillIds.Add("skill_revive_spark");
                u.ChargeTime = u.IsPlayerTeam ? 65f : 35f;

                if (u.EquippedPassiveId == "passive_auto_shield")
                    ApplyStatus(u, StatusEffectType.Shield, 20f);

                // Passivas iniciais das 36 Armaduras (Tier 1..6)
                var startGear = GearPassiveEffectsEngine.Evaluate(u);
                if (startGear.StartsWithShield) ApplyStatus(u, StatusEffectType.Shield, 25f);
                if (startGear.StartsWithProtect) ApplyStatus(u, StatusEffectType.Protect, 30f);
                if (startGear.StartsWithShell) ApplyStatus(u, StatusEffectType.Shell, 30f);
                if (startGear.StartsWithReraise) ApplyStatus(u, StatusEffectType.Reraise, 90f);
                if (startGear.StartsWithHaste) ApplyStatus(u, StatusEffectType.Haste, 30f);
            }
            EventElementalMultiplier = eventElementalMultiplier;
            IsActive = true;
            IsTacticalPaused = false;
        }

        public void EndEncounter()
        {
            ActiveVoidSpecters.Clear();
            IsActive = false;
            IsTacticalPaused = false;
        }

        public bool IsVictory() => IsActive && Units.TrueForAll(u => u.IsPlayerTeam || !u.IsAlive);
        public bool IsDefeat() => IsActive && Units.TrueForAll(u => !u.IsPlayerTeam || !u.IsAlive);

        public CombatUnitState GetUnitAt(TileCoord coord)
        {
            foreach (var u in Units)
            {
                if (u.IsAlive && u.Position == coord) return u;
            }
            return null;
        }

        public CombatUnitState GetDownedUnitAt(TileCoord coord)
        {
            foreach (var u in Units)
            {
                if (u.CanBeRevived && u.Position == coord) return u;
            }
            return null;
        }

        private static MonsterCombatRank ResolveUnitCombatRank(CombatUnitState unit)
        {
            if (unit == null) return MonsterCombatRank.Soldier;
            var entry = MonsterBestiaryCodex.GetMonster(unit.MonsterSpeciesId);
            if (entry != null) return entry.Rank;
            return MonsterCombatRank.Soldier;
        }

        public BattlefieldDropObject GetUncollectedDropAt(TileCoord coord)
        {
            return FieldDrops.Find(d => !d.Collected && d.Position == coord);
        }

        /// <summary>
        /// Avança barras CT, status effects e a contagem de 3 rounds para unidades/monstros caídos.
        /// Retorna unidades cuja barra CT atingiu 100 e estão prontas para agir.
        /// </summary>
        public List<CombatUnitState> Tick(float deltaSeconds)
        {
            var readyUnits = new List<CombatUnitState>();
            if (!IsActive || IsTacticalPaused || deltaSeconds <= 0f)
                return readyUnits;

            int roundsElapsed = 0;
            _roundTimer += deltaSeconds;
            while (_roundTimer >= SecondsPerDownedRound)
            {
                _roundTimer -= SecondsPerDownedRound;
                AdvanceDownedRoundCounter();
                roundsElapsed++;
            }

            DismissVoidSpectersWithDeadCasters();

            foreach (var unit in Units)
            {
                if (!unit.IsAlive) continue;

                TickStatuses(unit, deltaSeconds);
                if (!unit.IsAlive) continue;

                if (unit.HasStatus(StatusEffectType.Stun)
                    || unit.HasStatus(StatusEffectType.Stop)
                    || unit.HasStatus(StatusEffectType.Petrify)
                    || unit.HasStatus(StatusEffectType.Sleep))
                    continue;

                float prevCt = unit.ChargeTime;
                float speedMult = AetherStatusRules.GetChargeTimeMultiplier(unit);
                if (unit.EquippedPassiveId == "passive_ct_quick") speedMult *= 1.25f;

                if (unit.ChargeTime < 100f)
                {
                    float potionSpeedMult = 1.0f + unit.PotionHasteBonus;
                    float gearAtkSpeedMult = 1.0f + GearPassiveEffectsEngine.Evaluate(unit).BonusAttackSpeedPercent;
                    unit.ChargeTime = Math.Min(100f, unit.ChargeTime + unit.EffectiveSpeed * 3.8f * speedMult * potionSpeedMult * gearAtkSpeedMult * deltaSeconds);
                }

                if (prevCt < 100f && unit.ChargeTime >= 100f && AetherStatusRules.CanUnitAct(unit))
                    TickVoidSpectersForCasterTurn(unit, markCtFired: true);

                if (unit.ChargeTime >= 100f && AetherStatusRules.CanUnitAct(unit))
                    readyUnits.Add(unit);
            }

            for (int r = 0; r < roundsElapsed; r++)
                TickVoidSpectersRoundFallback();

            return readyUnits;
        }

        public List<CombatHitReport> StartTurn(CombatUnitState unit)
        {
            if (!IsActive || unit == null || !unit.IsAlive)
                return new List<CombatHitReport>();
            DismissVoidSpectersWithDeadCasters();
            return TickVoidSpectersForCasterTurn(unit, markCtFired: true);
        }

        public List<CombatHitReport> AdvanceTurn(bool isPlayerTeam = true)
        {
            if (!IsActive)
                return new List<CombatHitReport>();
            DismissVoidSpectersWithDeadCasters();
            return TickTacticalSpectersInternal(s => s.IsPlayerTeam == isPlayerTeam, markCtFired: true);
        }

        /// <summary>
        /// Avança 1 round para todas as unidades ou monstros caídos (3 rounds para reviver; se zerar, morte permanente:
        /// Humano vira Cristal; Criatura/Monstro vira Ossada respectiva à espécie com 3 possibilidades de drop).
        /// </summary>
        public void AdvanceDownedRoundCounter()
        {
            foreach (var u in Units)
            {
                if (!u.IsDowned || u.IsPermanentlyDead) continue;

                u.DownedRoundsRemaining--;
                if (u.DownedRoundsRemaining <= 0)
                {
                    u.IsDowned = false;
                    u.IsPermanentlyDead = true;

                    bool isHuman = u.IsPlayerTeam && u.OriginKind == TroopOriginKind.BiologicalClone;
                    BattlefieldDropObject drop;

                    if (isHuman)
                    {
                        var uniSkills = new List<string>();
                        if (u.GraduatedSpecialSkillIds != null)
                            uniSkills.AddRange(u.GraduatedSpecialSkillIds);
                        foreach (var sid in u.UnlockedSkillIds)
                        {
                            if (sid != "skill_basic_strike" && sid != "skill_revive_spark" && !uniSkills.Contains(sid))
                                uniSkills.Add(sid);
                        }

                        // 3 possibilidades para Cristal Humano: 1º Equipamento, 2º Encher Vida/Mana, 3º Aprender habilidade da Universidade
                        BattlefieldDropOutcome outcome;
                        int roll = _rng.Next(3);
                        if (roll == 2 && uniSkills.Count > 0) outcome = BattlefieldDropOutcome.LearnSkill;
                        else if (roll == 1) outcome = BattlefieldDropOutcome.RestoreHpMp;
                        else outcome = BattlefieldDropOutcome.EquipmentOrLoot;

                        string equipId = !string.IsNullOrEmpty(u.EquippedWeaponId) ? u.EquippedWeaponId :
                                         !string.IsNullOrEmpty(u.EquippedArmorId) ? u.EquippedArmorId : "eq_exoarmor";

                        drop = new BattlefieldDropObject
                        {
                            DropId = $"crystal_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                            Kind = BattlefieldDropKind.HumanCrystal,
                            Outcome = outcome,
                            Position = u.Position,
                            OriginUnitName = u.DisplayNameWithStars,
                            RemainsLabel = $"Cristal de {u.DisplayNameWithStars}",
                            BonusItemId = equipId,
                            BonusGold = 50 + u.Level * 15,
                            LearnableSkillIds = uniSkills
                        };
                        CombatEventsLog.Add($"MORTE PERMANENTE: {u.DisplayNameWithStars} virou um CRISTAL em {u.Position} ({outcome})!");
                    }
                    else
                    {
                        MonsterSpeciesDefinition spDef = null;
                        if (!string.IsNullOrEmpty(u.MonsterSpeciesId))
                            MonsterCatalog.Species.TryGetValue(u.MonsterSpeciesId, out spDef);

                        string remainsLabel = spDef != null ? spDef.RemainsName : $"Ossada de {u.DisplayNameWithStars}";
                        var speciesSkills = new List<string>();
                        if (spDef != null && !string.IsNullOrEmpty(spDef.UniqueSpeciesSkillId))
                            speciesSkills.Add(spDef.UniqueSpeciesSkillId);

                        // 3 possibilidades para Ossada de Criatura/Monstro:
                        // 3º (Habilidade única da espécie) é MUITO RARO cair (~10%); senão alterna entre 1º (Poções/Loot) e 2º (Vida/Mana)
                        BattlefieldDropOutcome outcome;
                        double roll = _rng.NextDouble();
                        if (roll < 0.10 && speciesSkills.Count > 0)
                            outcome = BattlefieldDropOutcome.LearnSkill;
                        else if (roll < 0.55)
                            outcome = BattlefieldDropOutcome.EquipmentOrLoot;
                        else
                            outcome = BattlefieldDropOutcome.RestoreHpMp;

                        double itemRoll = _rng.NextDouble();
                        string monsterItem = itemRoll < 0.04 ? "pot_mana_rare" : (itemRoll < 0.58 ? "pot_heal" : "pot_ct");
                        if (spDef != null && spDef.LootTable != null && spDef.LootTable.Count > 0 && _rng.NextDouble() < 0.5)
                            monsterItem = spDef.LootTable[0].ItemId;

                        drop = new BattlefieldDropObject
                        {
                            DropId = $"remains_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                            Kind = BattlefieldDropKind.MonsterRemains,
                            Outcome = outcome,
                            Position = u.Position,
                            OriginUnitName = u.DisplayNameWithStars,
                            MonsterSpeciesId = u.MonsterSpeciesId,
                            RemainsLabel = remainsLabel,
                            BonusItemId = monsterItem,
                            BonusGold = 35 + u.Level * 12,
                            LearnableSkillIds = speciesSkills
                        };
                        CombatEventsLog.Add($"MORTE PERMANENTE: {u.DisplayNameWithStars} virou {remainsLabel} em {u.Position} ({outcome})!");
                    }

                    FieldDrops.Add(drop);
                }
                else
                {
                    CombatEventsLog.Add($"[CAÍDO] {u.DisplayNameWithStars}: restam {u.DownedRoundsRemaining} round(s) para ser revivido!");
                }
            }
        }

        private bool TryTriggerQuantumRollbackOnDeath(CombatUnitState unit)
        {
            if (unit == null || unit.QuantumRollback == null || !unit.QuantumRollback.IsActive)
                return false;

            var snap = unit.QuantumRollback;
            snap.IsActive = false;
            snap.RemainingSeconds = 0f;
            snap.TriggersCount++;

            unit.IsDowned = false;
            unit.DownedRoundsRemaining = 0;
            unit.CurrentHp = Math.Max(1, Math.Min(unit.MaxHp, snap.SnapshotHp));
            unit.CurrentMp = Math.Max(0, Math.Min(unit.MaxMp, snap.SnapshotMp));
            unit.ChargeTime = Math.Max(25f, Math.Min(100f, snap.SnapshotChargeTime));

            // Restaura posição temporal se o tile estiver livre e caminhável
            var snapCell = Grid.PeekTile(snap.SnapshotPosition.X, snap.SnapshotPosition.Z);
            var occupant = GetUnitAt(snap.SnapshotPosition);
            if (snapCell.IsWalkable() && (occupant == null || occupant.UnitId == unit.UnitId))
                unit.Position = snap.SnapshotPosition;

            // Restaura exatamente os cooldowns de skills de quando recebeu o buff!
            unit.SkillCooldowns.Clear();
            if (snap.SnapshotCooldowns != null)
            {
                foreach (var cd in snap.SnapshotCooldowns)
                    unit.SkillCooldowns.Add(new SkillCooldownEntry { SkillId = cd.SkillId, RemainingSeconds = cd.RemainingSeconds });
            }

            // Limpa debuffs sofridos depois da foto temporal e restaura buffs positivos gravados
            unit.Statuses.RemoveAll(s => PotionBuffSystem.IsDebuff(s.Type));
            if (snap.SnapshotPositiveBuffs != null)
            {
                foreach (var b in snap.SnapshotPositiveBuffs)
                    ApplyStatus(unit, b.Type, b.RemainingSeconds);
            }

            CombatEventsLog.Add(
                $"ROLLBACK QUÂNTICO! {unit.DisplayNameWithStars} voltou no tempo (HP {unit.CurrentHp} · MP {unit.CurrentMp} · Pos {unit.Position} · Skills restauradas) — TODO o dano causado aos inimigos permaneceu intacto!");
            return true;
        }

        private void MarkUnitDowned(CombatUnitState unit)
        {
            // 1º: Rollback Quântico tem prioridade máxima — rebobina o aliado para a foto temporal mantendo todo dano causado!
            if (TryTriggerQuantumRollbackOnDeath(unit))
                return;

            // 2º: Backup Vital (Reraise): ao cair a 0 HP, revive automaticamente com 25% HP e consome o status!
            if (unit.HasStatus(StatusEffectType.Reraise))
            {
                unit.Statuses.RemoveAll(s => s.Type == StatusEffectType.Reraise);
                unit.CurrentHp = Math.Max(1, (int)Math.Round(unit.MaxHp * 0.25f));
                unit.ChargeTime = 25f;
                return;
            }

            unit.CurrentHp = 0;
            if (!unit.IsPermanentlyDead && !unit.IsDowned)
            {
                unit.IsDowned = true;
                unit.DownedRoundsRemaining = 3; // 3 rounds para reviver!
                unit.ChargeTime = 0f;
                unit.Statuses.Clear();
            }
            DismissVoidSpectersForUnit(unit.UnitId);
        }

        private void TickStatuses(CombatUnitState unit, float dt)
        {
            // Tick dos cooldowns de habilidades
            if (unit.SkillCooldowns != null && unit.SkillCooldowns.Count > 0)
            {
                for (int c = unit.SkillCooldowns.Count - 1; c >= 0; c--)
                {
                    unit.SkillCooldowns[c].RemainingSeconds -= dt;
                    if (unit.SkillCooldowns[c].RemainingSeconds <= 0f)
                        unit.SkillCooldowns.RemoveAt(c);
                }
            }

            // Tick da janela do buff Rollback Quântico
            if (unit.QuantumRollback != null && unit.QuantumRollback.IsActive)
            {
                unit.QuantumRollback.RemainingSeconds -= dt;
                if (unit.QuantumRollback.RemainingSeconds <= 0f)
                {
                    unit.QuantumRollback.IsActive = false;
                    unit.QuantumRollback.RemainingSeconds = 0f;
                    CombatEventsLog.Add($"Janela de Rollback Quântico expirou em {unit.DisplayNameWithStars}.");
                }
            }

            for (int i = unit.Statuses.Count - 1; i >= 0; i--)
            {
                var s = unit.Statuses[i];
                s.RemainingSeconds -= dt;
                s.TickTimer += dt;

                if ((s.Type == StatusEffectType.Poison || s.Type == StatusEffectType.Burn) && s.TickTimer >= 2.0f)
                {
                    s.TickTimer -= 2.0f;
                    float pct = s.Type == StatusEffectType.Poison ? 0.125f : 0.08f;
                    int rawDot = Math.Max(3, (int)Math.Round(unit.MaxHp * pct));
                    float resistPct = unit.GetEffectiveResistanceForStatus(s.Type);
                    int dotDmg = (int)Math.Round(rawDot * Math.Max(0f, 1f - resistPct / 100f));
                    unit.CurrentHp = Math.Max(0, unit.CurrentHp - dotDmg);
                    if (dotDmg > 0)
                    {
                        EmitDamagePopup(
                            unit,
                            null,
                            dotDmg,
                            s.Type == StatusEffectType.Burn ? ElementType.Fire : ElementType.Water,
                            isPoison: s.Type == StatusEffectType.Poison);
                    }
                    if (unit.CurrentHp <= 0)
                    {
                        MarkUnitDowned(unit);
                        return;
                    }
                }
                else if (s.Type == StatusEffectType.Regen && s.TickTimer >= 2.0f)
                {
                    s.TickTimer -= 2.0f;
                    int heal = Math.Max(2, (int)Math.Round(unit.MaxHp * 0.10f));
                    if (unit.HasStatus(StatusEffectType.Undead))
                    {
                        unit.CurrentHp = Math.Max(0, unit.CurrentHp - heal);
                        EmitDamagePopup(unit, null, heal, ElementType.Light);
                        if (unit.CurrentHp <= 0)
                        {
                            MarkUnitDowned(unit);
                            return;
                        }
                    }
                    else
                    {
                        unit.CurrentHp = Math.Min(unit.MaxHp, unit.CurrentHp + heal);
                        EmitDamagePopup(unit, null, heal, ElementType.Light, isHeal: true);
                    }
                }

                if (s.RemainingSeconds <= 0f)
                {
                    bool wasDoom = s.Type == StatusEffectType.Doom;
                    unit.Statuses.RemoveAt(i);
                    if (wasDoom && unit.IsAlive)
                    {
                        MarkUnitDowned(unit);
                        return;
                    }
                }
            }
        }

        /// <summary>
        /// BFS no grid 3D calculando todos os quadrados alcançáveis pelo MoveRange e JumpHeight da unidade.
        /// </summary>
        public List<TileCoord> GetReachableTiles(CombatUnitState unit)
        {
            var reachable = new List<TileCoord>();
            if (unit == null || !unit.IsAlive) return reachable;
            if (!AetherStatusRules.CanUnitMove(unit))
            {
                reachable.Add(unit.Position);
                return reachable;
            }

            var visited = new Dictionary<TileCoord, int> { [unit.Position] = 0 };
            var queue = new Queue<TileCoord>();
            queue.Enqueue(unit.Position);

            bool isFloating = unit.HasStatus(StatusEffectType.Float);
            int[] dxs = { 1, -1, 0, 0 };
            int[] dzs = { 0, 0, 1, -1 };

            while (queue.Count > 0)
            {
                var curr = queue.Dequeue();
                int dist = visited[curr];
                reachable.Add(curr);
                if (dist >= unit.MoveRange) continue;

                int currH = Grid.PeekTile(curr.X, curr.Z).Height;

                for (int i = 0; i < 4; i++)
                {
                    var next = new TileCoord(curr.X + dxs[i], curr.Z + dzs[i]);
                    if (visited.ContainsKey(next)) continue;

                    var nextCell = Grid.PeekTile(next.X, next.Z);
                    if (!nextCell.IsWalkable()) continue;
                    // Antigravidade (Float): escala QUALQUER altura/paredão ignorando JumpHeight!
                    if (!isFloating && Math.Abs(nextCell.Height - currH) > unit.JumpHeight) continue;

                    var occupant = GetUnitAt(next);
                    if (occupant != null && occupant.IsPlayerTeam != unit.IsPlayerTeam)
                        continue; // não atravessa inimigos

                    visited[next] = dist + 1;
                    queue.Enqueue(next);
                }
            }

            // Remove posições ocupadas por aliados (só podem ser atravessadas, não parar em cima)
            reachable.RemoveAll(pos => pos != unit.Position && GetUnitAt(pos) != null);
            return reachable;
        }

        public bool MoveUnit(CombatUnitState unit, TileCoord destination, out string reason)
        {
            if (unit == null || !unit.IsAlive)
            {
                reason = "Unidade indisponível.";
                return false;
            }
            if (destination == unit.Position)
            {
                reason = "Já está nesta posição.";
                return true;
            }
            var reachable = GetReachableTiles(unit);
            if (!reachable.Contains(destination))
            {
                reason = "Destino fora do alcance ou elevação incompatível.";
                return false;
            }

            unit.Facing = WorldMath.DirectionFromDelta(destination.X - unit.Position.X, destination.Z - unit.Position.Z, unit.Facing);
            unit.Position = destination;
            reason = $"{unit.DisplayNameWithStars} moveu-se para {destination}.";
            return true;
        }

        public BattlefieldDropObject TryPickupDropAtPosition(CombatUnitState unit)
        {
            if (unit == null || !unit.IsAlive) return null;
            var drop = GetUncollectedDropAt(unit.Position);
            if (drop != null)
            {
                drop.Collected = true;
                if (drop.Outcome == BattlefieldDropOutcome.RestoreHpMp)
                {
                    unit.CurrentHp = unit.MaxHp;
                    unit.CurrentMp = unit.MaxMp;
                    CombatEventsLog.Add($"{unit.DisplayNameWithStars} absorveu {drop.RemainsLabel} e recuperou 100% da Vida e Mana!");
                }
                else if (drop.Outcome == BattlefieldDropOutcome.LearnSkill && drop.LearnableSkillIds != null && drop.LearnableSkillIds.Count > 0)
                {
                    string skillId = drop.LearnableSkillIds[_rng.Next(drop.LearnableSkillIds.Count)];
                    if (!unit.UnlockedSkillIds.Contains(skillId))
                        unit.UnlockedSkillIds.Add(skillId);
                    if (!unit.GraduatedSpecialSkillIds.Contains(skillId))
                        unit.GraduatedSpecialSkillIds.Add(skillId);
                    var sk = JobCatalog.GetSkill(skillId);
                    CombatEventsLog.Add($"{unit.DisplayNameWithStars} absorveu {drop.RemainsLabel} e APRENDEU {sk?.Name ?? skillId} instantaneamente!");
                }
                else
                {
                    CombatEventsLog.Add($"{unit.DisplayNameWithStars} coletou itens de {drop.RemainsLabel}!");
                }
            }
            return drop;
        }

        public List<TileCoord> GetAffectedTiles(TileCoord center, SkillDefinition skill)
        {
            var tiles = new List<TileCoord>();
            if (skill.Shape == TargetShape.Single || skill.AoeRadius <= 0)
            {
                tiles.Add(center);
                return tiles;
            }

            if (skill.Shape == TargetShape.Cross)
            {
                tiles.Add(center);
                for (int r = 1; r <= skill.AoeRadius; r++)
                {
                    tiles.Add(new TileCoord(center.X + r, center.Z));
                    tiles.Add(new TileCoord(center.X - r, center.Z));
                    tiles.Add(new TileCoord(center.X, center.Z + r));
                    tiles.Add(new TileCoord(center.X, center.Z - r));
                }
                return tiles;
            }

            for (int dz = -skill.AoeRadius; dz <= skill.AoeRadius; dz++)
            {
                for (int dx = -skill.AoeRadius; dx <= skill.AoeRadius; dx++)
                {
                    if (Math.Abs(dx) + Math.Abs(dz) <= skill.AoeRadius)
                        tiles.Add(new TileCoord(center.X + dx, center.Z + dz));
                }
            }
            return tiles;
        }

        public int GetEffectiveSkillMaxRange(CombatUnitState caster, SkillDefinition skill)
        {
            int casterH = Grid.PeekTile(caster.Position.X, caster.Position.Z).Height;
            int weaponRangeBonus = 0;
            if (skill.Id == "skill_basic_strike")
                weaponRangeBonus = caster.EquippedWeaponBonusRange;
            else if (skill.IsMagical && (caster.EquippedWeaponKind == WeaponKind.Staff ||
                                         caster.EquippedWeaponKind == WeaponKind.Spellbook ||
                                         caster.EquippedWeaponKind == WeaponKind.AntimatterOrb))
                weaponRangeBonus = 1;

            int baseMax = skill.RangeMax + weaponRangeBonus;
            int elevationBonus = (baseMax >= 3 && casterH >= 2) ? 1 : 0;
            return baseMax + elevationBonus;
        }

        public List<CombatHitReport> ExecuteSkill(
            CombatUnitState attacker,
            string skillId,
            TileCoord targetCenter,
            out string reason)
        {
            var reports = new List<CombatHitReport>();
            var skill = MonsterTacticalAI.ResolveSkill(skillId);
            if (attacker == null || !attacker.IsAlive || skill == null || skill.Kind != SkillKind.Active)
            {
                reason = "Unidade ou habilidade inválida.";
                return reports;
            }
            if (attacker.IsPlayerTeam)
            {
                bool isGradSpecial = attacker.GraduatedSpecialSkillIds != null && attacker.GraduatedSpecialSkillIds.Contains(skill.Id);
                bool isOracleClassTimeSkill =
                    string.Equals(attacker.ArcanaClassId, "oraculo_quantico", StringComparison.OrdinalIgnoreCase) &&
                    skill.QuantumTimeEffect != QuantumTimeEffectKind.None;
                string effClass = ClassSkillBarAndCooldownSystem.ResolveEffectiveClassId(attacker);
                bool isHeirLineage = string.Equals(effClass, ClassSkillBarAndCooldownSystem.ProtagonistClassId, StringComparison.OrdinalIgnoreCase)
                    || ClassSkillBarAndCooldownSystem.IsProtagonistClassName(attacker.BaseLineageId)
                    || attacker.IsCanonicalAlly;
                bool isProtagonistClassSkill =
                    isHeirLineage &&
                    skill.Id.StartsWith("anu_", StringComparison.OrdinalIgnoreCase) &&
                    attacker.GetSkillRank(skill.Id) > 0;
                bool isClonePathSkill =
                    ClonePathCatalog.IsClonePathSkill(skill.Id) &&
                    attacker.GetSkillRank(skill.Id) > 0;
                bool allowed = skill.Id == "skill_basic_strike" ||
                               skill.Id == "anu_corte_soberano" ||
                               skill.Id == "skill_revive_spark" ||
                               isGradSpecial ||
                               isOracleClassTimeSkill ||
                               isProtagonistClassSkill ||
                               isClonePathSkill ||
                               (attacker.UnlockedSkillIds.Contains(skill.Id) &&
                                (skill.OwnerJob == attacker.ActiveJob || skill.OwnerJob == attacker.SecondaryJob));
                if (!allowed)
                {
                    reason = $"{skill.Name} não está aprendida ou equipada nos Jobs atuais.";
                    return reports;
                }
            }
            if (attacker.IsSkillOnCooldown(skill.Id))
            {
                reason = $"{skill.Name} ainda está em recarga ({attacker.GetSkillCooldown(skill.Id):0.0}s).";
                return reports;
            }
            if (attacker.ChargeTime < 100f)
            {
                reason = $"Aguarde o CT encher ({(int)attacker.ChargeTime}%).";
                return reports;
            }
            int effectiveMpCost = GearPassiveEffectsEngine.ComputeEffectiveSkillMpCost(attacker, skill.Id, skill.MpCost);
            if (attacker.CurrentMp < effectiveMpCost)
            {
                reason = $"MP insuficiente ({attacker.CurrentMp}/{effectiveMpCost}).";
                return reports;
            }

            bool isVoidSpecter = VoidSpecterSummonRules.IsVoidSpecterSkill(skill.Id);
            int minRange = isVoidSpecter ? 0 : skill.RangeMin;
            int dist = attacker.Position.ManhattanDistance(targetCenter);
            int maxRange = GetEffectiveSkillMaxRange(attacker, skill);
            if (dist < minRange || dist > maxRange)
            {
                reason = $"Alvo fora do alcance ({minRange}–{maxRange}).";
                return reports;
            }

            attacker.CurrentMp -= effectiveMpCost;
            attacker.ChargeTime = 0f;

            // Regeneração por turno de armadura: só para inimigos. O grupo do jogador nunca regenera HP/MP sozinho.
            if (!attacker.IsPlayerTeam)
            {
                var casterGearAtCast = GearPassiveEffectsEngine.Evaluate(attacker);
                int regenHp = casterGearAtCast.FlatHpRegenPerRound + (int)Math.Round(attacker.MaxHp * casterGearAtCast.PercentHpRegenPerRound);
                if (regenHp > 0 && attacker.CurrentHp < attacker.MaxHp)
                    attacker.CurrentHp = Math.Min(attacker.MaxHp, attacker.CurrentHp + regenHp);
                int regenMp = (int)Math.Round(attacker.MaxMp * casterGearAtCast.PercentMpRegenPerRound);
                if (regenMp > 0 && attacker.CurrentMp < attacker.MaxMp)
                    attacker.CurrentMp = Math.Min(attacker.MaxMp, attacker.CurrentMp + regenMp);
            }
            if (skill.CooldownSeconds > 0f)
            {
                // Cristal do Passado: reduz a recarga (GearPassiveSummary.CooldownReductionPercent)
                float cdr = attacker.IsPlayerTeam ? GearPassiveEffectsEngine.Evaluate(attacker).CooldownReductionPercent : 0f;
                attacker.SetSkillCooldown(skill.Id, skill.CooldownSeconds * (1f - Math.Max(0f, Math.Min(0.60f, cdr))));
            }
            if (targetCenter != attacker.Position)
            {
                attacker.Facing = WorldMath.DirectionFromDelta(targetCenter.X - attacker.Position.X, targetCenter.Z - attacker.Position.Z, attacker.Facing);
            }

            if (isVoidSpecter)
            {
                return ExecuteTacticalVoidSpecterSummon(attacker, skill, targetCenter, out reason);
            }

            int attackerH = Grid.PeekTile(attacker.Position.X, attacker.Position.Z).Height;
            var affected = GetAffectedTiles(targetCenter, skill);

            bool isFriendlySupport = IsFriendlySupportSkill(skill);
            foreach (var pos in affected)
            {
                var target = GetUnitAt(pos);
                if (target == null && skill.IsHeal)
                    target = GetDownedUnitAt(pos); // Permite reviver aliado ou monstro caído dentro dos 3 rounds!
                if (target == null) continue;
                if (isFriendlySupport ? target.IsPlayerTeam != attacker.IsPlayerTeam : target.IsPlayerTeam == attacker.IsPlayerTeam)
                    continue;

                var report = ResolveTargetHit(attacker, target, skill, attackerH);
                if (report != null)
                    reports.Add(report);
            }

            // Alinhamento com a descrição de [★★ T2] Ruptura Tática (JobAndProgressionSystem / SkillPlayerTooltipText): concede Escudo ao conjurador.
            if (string.Equals(skill.Id, "skill_grad_tier2", StringComparison.OrdinalIgnoreCase) && attacker.IsAlive)
            {
                ApplyStatus(attacker, StatusEffectType.Shield, skill.StatusDuration > 0f ? skill.StatusDuration : 6f);
            }

            reason = reports.Count > 0
                ? $"{attacker.DisplayNameWithStars} usou {skill.Name}!"
                : $"{attacker.DisplayNameWithStars} usou {skill.Name}, mas não atingiu ninguém.";
            return reports;
        }

        private static bool IsFriendlySupportSkill(SkillDefinition skill)
        {
            if (skill == null) return false;
            return skill.IsHeal
                || skill.QuantumTimeEffect == QuantumTimeEffectKind.ApplyQuantumRollback
                || skill.QuantumTimeEffect == QuantumTimeEffectKind.AccelerateClockReset;
        }

        private List<CombatHitReport> ExecuteTacticalVoidSpecterSummon(
            CombatUnitState attacker,
            SkillDefinition skill,
            TileCoord targetCenter,
            out string reason)
        {
            var reports = new List<CombatHitReport>();
            while (ActiveVoidSpecters.Count >= VoidSpecterSummonRules.MaxSimultaneousSpecters)
                ActiveVoidSpecters.RemoveAt(0);

            bool isAscended = attacker.IsSkillTranscended(skill.Id);
            float effectivePower = VoidSpecterSummonRules.ComputeEffectivePowerMultiplier(attacker, skill.PowerMultiplier, skill.Id);

            var specter = new TacticalVoidSpecter
            {
                SpecterId = _nextTacticalSpecterId++,
                CasterUnitId = attacker.UnitId,
                IsPlayerTeam = attacker.IsPlayerTeam,
                SkillId = skill.Id,
                Position = targetCenter,
                TurnsRemaining = VoidSpecterSummonRules.TacticalTurnDuration,
                ShotCount = 0,
                EffectivePowerMultiplier = effectivePower,
                IsAscended = isAscended,
                LastTargetPosition = targetCenter,
                LastTargetUnitId = "",
                FiredOnCtThisRound = false
            };
            ActiveVoidSpecters.Add(specter);
            CombatEventsLog.Add($"{attacker.DisplayNameWithStars} invocou um Espectro do Vazio em {targetCenter} por {specter.TurnsRemaining} turnos!");

            var nearestEnemy = FindNearestEnemyForTacticalSpecter(specter, TacticalSpecterAttackRange);
            if (nearestEnemy != null)
            {
                specter.ShotCount++;
                var boltReport = ResolveTacticalSpecterBoltHit(specter, attacker, nearestEnemy, skill);
                reports.Add(boltReport);
            }
            else
            {
                GrantCombatJpOnly(attacker, 14);
                EmitDamagePopup(attacker, attacker, 0, ElementType.Dark, skillId: skill.Id, customLabel: "ESPECTRO");
                reports.Add(new CombatHitReport
                {
                    AttackerId = attacker.UnitId,
                    TargetId = attacker.UnitId,
                    SkillName = skill.Name,
                    SkillId = skill.Id,
                    Element = ElementType.Dark,
                    Hit = true,
                    Arc = RelativeArc.Front,
                    HeightDelta = 0,
                    FinalAmount = 0,
                    JpEarned = 14
                });
            }

            reason = $"{attacker.DisplayNameWithStars} invocou Espectro do Vazio em {targetCenter}!";
            return reports;
        }

        private void DismissVoidSpectersForUnit(string unitId)
        {
            if (string.IsNullOrEmpty(unitId) || ActiveVoidSpecters.Count == 0) return;
            ActiveVoidSpecters.RemoveAll(s => s == null || string.Equals(s.CasterUnitId, unitId, StringComparison.Ordinal));
        }

        private void DismissVoidSpectersWithDeadCasters()
        {
            if (ActiveVoidSpecters.Count == 0) return;
            for (int i = ActiveVoidSpecters.Count - 1; i >= 0; i--)
            {
                var s = ActiveVoidSpecters[i];
                if (s == null)
                {
                    ActiveVoidSpecters.RemoveAt(i);
                    continue;
                }
                var caster = Units.Find(u => u != null && string.Equals(u.UnitId, s.CasterUnitId, StringComparison.Ordinal));
                if (caster == null || !caster.IsAlive)
                    ActiveVoidSpecters.RemoveAt(i);
            }
        }

        private List<CombatHitReport> TickVoidSpectersForCasterTurn(CombatUnitState caster, bool markCtFired)
        {
            if (caster == null || ActiveVoidSpecters.Count == 0)
                return new List<CombatHitReport>();
            return TickTacticalSpectersInternal(
                s => string.Equals(s.CasterUnitId, caster.UnitId, StringComparison.Ordinal),
                markCtFired);
        }

        private void TickVoidSpectersRoundFallback()
        {
            if (ActiveVoidSpecters.Count == 0) return;
            var due = new List<TacticalVoidSpecter>(ActiveVoidSpecters.Count);
            for (int i = 0; i < ActiveVoidSpecters.Count; i++)
            {
                var s = ActiveVoidSpecters[i];
                if (s == null) continue;
                if (s.FiredOnCtThisRound)
                    s.FiredOnCtThisRound = false;
                else
                    due.Add(s);
            }
            if (due.Count == 0) return;
            TickTacticalSpectersInternal(s => due.Contains(s), markCtFired: false);
        }

        private List<CombatHitReport> TickTacticalSpectersInternal(Func<TacticalVoidSpecter, bool> predicate, bool markCtFired)
        {
            var reports = new List<CombatHitReport>();
            if (ActiveVoidSpecters.Count == 0 || predicate == null) return reports;

            var snapshot = new List<TacticalVoidSpecter>(ActiveVoidSpecters);
            for (int i = 0; i < snapshot.Count; i++)
            {
                var s = snapshot[i];
                if (s == null || !predicate(s)) continue;

                var caster = Units.Find(u => u != null && string.Equals(u.UnitId, s.CasterUnitId, StringComparison.Ordinal));
                if (caster == null || !caster.IsAlive)
                {
                    ActiveVoidSpecters.Remove(s);
                    continue;
                }

                s.TurnsRemaining--;
                s.FiredOnCtThisRound = markCtFired;

                var enemy = FindNearestEnemyForTacticalSpecter(s, TacticalSpecterAttackRange);
                if (enemy != null)
                {
                    s.ShotCount++;
                    var skill = JobCatalog.GetSkill(s.SkillId) ?? JobCatalog.GetSkill(ClonePathCatalog.VazInvocarEspectro);
                    var hitRep = ResolveTacticalSpecterBoltHit(s, caster, enemy, skill);
                    reports.Add(hitRep);
                }

                if (s.TurnsRemaining <= 0)
                {
                    CombatEventsLog.Add($"[Espectro] Espectro do Vazio de {caster.DisplayNameWithStars} dissipou-se.");
                    ActiveVoidSpecters.Remove(s);
                }
            }

            return reports;
        }

        private CombatUnitState FindNearestEnemyForTacticalSpecter(TacticalVoidSpecter specter, int maxTiles)
        {
            if (specter == null) return null;
            CombatUnitState best = null;
            int bestDist = int.MaxValue;
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u == null || !u.IsAlive || u.IsPlayerTeam == specter.IsPlayerTeam) continue;
                int d = specter.Position.ManhattanDistance(u.Position);
                if (d <= maxTiles && d < bestDist)
                {
                    bestDist = d;
                    best = u;
                }
            }
            return best;
        }

        private CombatHitReport ResolveTacticalSpecterBoltHit(
            TacticalVoidSpecter specter,
            CombatUnitState attacker,
            CombatUnitState target,
            SkillDefinition skill)
        {
            string skillId = skill != null ? skill.Id : ClonePathCatalog.VazInvocarEspectro;
            string skillName = skill != null ? skill.Name : "Invocar Espectro do Vazio";
            float statusDuration = skill != null && skill.StatusDuration > 0f ? skill.StatusDuration : 10f;

            int specterH = Grid.PeekTile(specter.Position.X, specter.Position.Z).Height;
            int targetH = Grid.PeekTile(target.Position.X, target.Position.Z).Height;
            int heightDelta = specterH - targetH;
            var arc = WorldMath.ComputeAttackArc(specter.Position, target.Position, target.Facing);
            int effectiveHeightDelta = heightDelta
                + (attacker.HasStatus(StatusEffectType.Float) ? 1 : 0)
                - (target.HasStatus(StatusEffectType.Float) ? 1 : 0);

            var attackerGear = GearPassiveEffectsEngine.Evaluate(attacker);
            var targetGear = GearPassiveEffectsEngine.Evaluate(target);

            float boltPowerMult = VoidSpecterSummonRules.ComputeBoltPowerMultiplier(specter.EffectivePowerMultiplier, specter.ShotCount, specter.IsAscended);
            bool isOvercharge = VoidSpecterSummonRules.IsOverchargeShot(specter.ShotCount);
            float skillNecklaceMult = attacker.GetEquippedSkillPowerMultiplier(skillId);
            float defConversionBonus = attackerGear.ConvertDefToOffense25Pct ? attacker.EffectiveDef * 0.25f : 0f;
            float rawStat = (attacker.EffectiveMag + defConversionBonus) * 1.45f;
            float penMult = Math.Max(0.25f, 1.0f - attackerGear.MDefPenetrationPercent);
            float pressagioDefMult = target.HasStatus(StatusEffectType.Pressagio)
                ? SpecialCosmicMageClassSystem.PressagioMagicDefMultiplier
                : 1.0f;
            float defenseMitigation = target.EffectiveDef * 0.45f * penMult * pressagioDefMult;
            float gearOffenseMult = 1.0f + attackerGear.MagicalDamageBonusPercent;
            if (attackerGear.ExecuteBelow50HpBonusPercent > 0f && target.MaxHp > 0 && ((float)target.CurrentHp / target.MaxHp) < 0.50f)
                gearOffenseMult += attackerGear.ExecuteBelow50HpBonusPercent;

            float levelGapMult = CombatEarlyGameBalanceSystem.ComputeLevelGapDamageMultiplier(attacker.Level, target.Level);
            float baseDmg = Math.Max(6f, rawStat - defenseMitigation) * boltPowerMult * skillNecklaceMult * gearOffenseMult * levelGapMult;

            bool targetInWater = Grid.PeekTile(target.Position.X, target.Position.Z).Ground == GroundType.Water;
            var impactRoll = FFXIEnvironmentAndPhysicsSystem.RollCombatImpact(new CombatImpactRollParams
            {
                AttackArc = arc,
                HeightDelta = effectiveHeightDelta,
                IsFlankingPincer = false,
                IsRangedOrPrecision = true,
                IsSneakBackGuaranteedCrit = false,
                IsMonkOrMartialArtist = false,
                AttackerStr = Math.Max(50, attacker.EffectiveAtk * 4 + attacker.Level * 2),
                AttackerDex = Math.Max(50, attacker.EffectiveSpeed * 6 + attacker.Level * 2),
                TargetVit = Math.Max(40, target.EffectiveDef * 3 + target.Level * 2),
                BonusCritChance = attacker.BonusCritChance + (isOvercharge ? 0.35f : 0f),
                BonusCritDamage = attacker.PotionCritDamageBonus + attackerGear.CritDamageBonusPercent,
                BonusArcMultiplier = arc != RelativeArc.Front ? attackerGear.BackFlankDamageBonusPercent : 0f,
                TargetInWater = targetInWater,
                IsLightningAttack = false,
                IsMagicalSpell = true
            }, _rng);

            float elementMult = EventElementalMultiplier;
            if (!string.IsNullOrEmpty(target.MonsterSpeciesId))
                elementMult *= MonsterCatalog.GetElementalMultiplierForSpecies(target.MonsterSpeciesId, ElementType.Dark);
            float baseElemRes = target.GetEffectiveResistanceForElement(ElementType.Dark) / 100f;
            float totalElemRes = Math.Min(0.90f, baseElemRes + targetGear.AllElementalResistPercent);
            elementMult *= Math.Max(0f, 1f - totalElemRes);

            if (elementMult <= 0.001f)
            {
                EmitDamagePopup(target, attacker, 0, ElementType.Dark, isDodge: true, skillId: skillId, customLabel: "IMUNE");
                return new CombatHitReport
                {
                    AttackerId = attacker.UnitId,
                    TargetId = target.UnitId,
                    SkillName = skillName,
                    SkillId = skillId,
                    Element = ElementType.Dark,
                    Hit = false,
                    Arc = arc,
                    HeightDelta = effectiveHeightDelta
                };
            }

            float shieldMult = target.HasStatus(StatusEffectType.Shield) ? 0.70f : 1.0f;
            float potionDefMult = 1.0f - target.PotionDamageReduction;
            float armorMitigationMult = targetGear.AllDamageTakenMult;
            bool isCrit = impactRoll.IsCritical || isOvercharge;
            bool isHeadshot = impactRoll.IsHeadshot;

            int finalDmg = Math.Max(4, (int)Math.Round(baseDmg * impactRoll.TotalMultiplier * elementMult * shieldMult * potionDefMult * armorMitigationMult));
            if (attackerGear.DoubleActionEchoChance > 0f && _rng.NextDouble() < attackerGear.DoubleActionEchoChance)
            {
                int bonusEcho = Math.Max(2, (int)Math.Round(finalDmg * 0.65f));
                finalDmg += bonusEcho;
            }

            target.CurrentHp = Math.Max(0, target.CurrentHp - finalDmg);
            StatusEffectType appliedStatusNow = StatusEffectType.None;
            if (target.CurrentHp > 0)
            {
                ApplyStatus(target, StatusEffectType.Poison, statusDuration);
                if (target.HasStatus(StatusEffectType.Poison))
                    appliedStatusNow = StatusEffectType.Poison;
            }

            bool killed = target.CurrentHp <= 0;
            if (killed && TryTriggerQuantumRollbackOnDeath(target))
            {
                killed = false;
            }
            else if (killed && target.HasStatus(StatusEffectType.Reraise))
            {
                target.Statuses.RemoveAll(s => s.Type == StatusEffectType.Reraise);
                target.CurrentHp = Math.Max(1, (int)Math.Round(target.MaxHp * 0.25f));
                killed = false;
                CombatEventsLog.Add($"BACKUP VITAL (RERAISE)! {target.DisplayNameWithStars} retornou com {target.CurrentHp} HP!");
            }
            else if (killed)
            {
                MarkUnitDowned(target);
                CombatEventsLog.Add($"{target.DisplayNameWithStars} caiu em combate! Tem 3 rounds para ser revivido antes de virar Bola Biológica / Baú!");
            }

            int xpGain = 0;
            int jpGain = 0;
            if (attacker.IsPlayerTeam)
            {
                bool killGrants = !killed || LevelGapRewardPolicy.GrantsKillRewards(
                    LevelGapRewardPolicy.ResolvePlayerLevel(Units),
                    target.Level,
                    LevelGapRewardPolicy.IsBossExempt(false, ResolveUnitCombatRank(target)));
                int rawXp = (killed && killGrants) ? (int)Math.Round((65 + target.Level * 15) * attacker.PotionXpMultiplier) : 0;
                int rawJp = (int)Math.Round(((killed && killGrants) ? 36 : (killed ? 0 : 16)) * attacker.PotionJpMultiplier);
                if (killed && killGrants)
                {
                    var expRes = ExperienceSystem.AwardExperience(attacker, rawXp, rawJp, Units);
                    xpGain = expRes.xpAwarded;
                    jpGain = expRes.jpAwarded;
                }
                else if (!killed)
                {
                    GrantCombatJpOnly(attacker, rawJp);
                    jpGain = rawJp;
                }
            }

            specter.LastTargetPosition = target.Position;
            specter.LastTargetUnitId = target.UnitId;
            EmitDamagePopup(
                target,
                attacker,
                finalDmg,
                ElementType.Dark,
                isCritical: isCrit,
                isHeadshot: isHeadshot,
                isPoison: false,
                skillId: skillId,
                attackArc: arc);

            string overTag = isOvercharge ? " [SOBRECARGA]" : "";
            CombatEventsLog.Add($"[Espectro #{specter.ShotCount}]{overTag} disparou Poder do Vazio em {target.DisplayNameWithStars} ({finalDmg} dano Dark · Poison)!");

            return new CombatHitReport
            {
                AttackerId = attacker.UnitId,
                TargetId = target.UnitId,
                SkillName = skillName,
                SkillId = skillId,
                Element = ElementType.Dark,
                Hit = true,
                IsCritical = isCrit,
                IsHeadshot = isHeadshot,
                Arc = arc,
                HeightDelta = heightDelta,
                ArcMultiplierRolled = impactRoll.ArcRolledMultiplier,
                CritMultiplierRolled = impactRoll.CritRolledMultiplier,
                HeadshotMultiplierRolled = impactRoll.HeadshotRolledMultiplier,
                ImpactBreakdown = impactRoll.BreakdownTag,
                FinalAmount = finalDmg,
                TargetDefeated = killed,
                AppliedStatus = target.IsAlive ? appliedStatusNow : StatusEffectType.None,
                XpEarned = xpGain,
                JpEarned = jpGain
            };
        }

        private CombatHitReport ResolveTargetHit(CombatUnitState attacker, CombatUnitState target, SkillDefinition skill, int attackerH)
        {
            if (attacker == null || target == null || skill == null) return null;
            bool isFriendlySupport = IsFriendlySupportSkill(skill);
            if (isFriendlySupport ? target.IsPlayerTeam != attacker.IsPlayerTeam : target.IsPlayerTeam == attacker.IsPlayerTeam)
                return null;

            int targetH = Grid.PeekTile(target.Position.X, target.Position.Z).Height;
            int heightDelta = attackerH - targetH;
            var arc = WorldMath.ComputeAttackArc(attacker.Position, target.Position, target.Facing);

            if (skill.QuantumTimeEffect == QuantumTimeEffectKind.ApplyQuantumRollback)
            {
                if (target.QuantumRollback == null) target.QuantumRollback = new QuantumRollbackSnapshot();
                var snap = target.QuantumRollback;
                snap.IsActive = true;
                snap.RemainingSeconds = skill.StatusDuration > 0f ? skill.StatusDuration : 45f;
                snap.SnapshotHp = target.CurrentHp;
                snap.SnapshotMp = target.CurrentMp;
                snap.SnapshotPosition = target.Position;
                snap.SnapshotChargeTime = target.ChargeTime;
                snap.SnapshotCooldowns.Clear();
                if (target.SkillCooldowns != null)
                {
                    foreach (var cd in target.SkillCooldowns)
                        snap.SnapshotCooldowns.Add(new SkillCooldownEntry { SkillId = cd.SkillId, RemainingSeconds = cd.RemainingSeconds });
                }
                snap.SnapshotPositiveBuffs.Clear();
                if (target.Statuses != null)
                {
                    foreach (var st in target.Statuses)
                    {
                        if (!PotionBuffSystem.IsDebuff(st.Type))
                            snap.SnapshotPositiveBuffs.Add(new ActiveStatusEffect { Type = st.Type, RemainingSeconds = st.RemainingSeconds });
                    }
                }

                CombatEventsLog.Add(
                    $"ROLLBACK QUÂNTICO GRAVADO em {target.DisplayNameWithStars}! (HP {snap.SnapshotHp} · MP {snap.SnapshotMp} · Pos {snap.SnapshotPosition} · {snap.RemainingSeconds:0}s)");
                GrantCombatJpOnly(attacker, 22);
                return new CombatHitReport
                {
                    AttackerId = attacker.UnitId,
                    TargetId = target.UnitId,
                    SkillName = skill.Name,
                    Hit = true,
                    Arc = arc,
                    HeightDelta = heightDelta,
                    FinalAmount = 0,
                    JpEarned = 22
                };
            }

            if (skill.QuantumTimeEffect == QuantumTimeEffectKind.AccelerateClockReset)
            {
                target.ChargeTime = Math.Min(100f, target.ChargeTime + 65f);
                ApplyStatus(target, StatusEffectType.Haste, skill.StatusDuration > 0f ? skill.StatusDuration : 18f);
                target.SkillCooldowns?.Clear();
                CombatEventsLog.Add(
                    $"SALTO DE RELÓGIO em {target.DisplayNameWithStars}! +65% CT, Haste ativo e todos os cooldowns zerados!");
                GrantCombatJpOnly(attacker, 18);
                return new CombatHitReport
                {
                    AttackerId = attacker.UnitId,
                    TargetId = target.UnitId,
                    SkillName = skill.Name,
                    Hit = true,
                    Arc = arc,
                    HeightDelta = heightDelta,
                    FinalAmount = 65,
                    AppliedStatus = StatusEffectType.Haste,
                    JpEarned = 18
                };
            }

            if (skill.IsHeal)
            {
                bool revivedNow = false;
                if (target.CanBeRevived)
                {
                    target.IsDowned = false;
                    target.DownedRoundsRemaining = 0;
                    revivedNow = true;
                }

                float healRankMult = SkillTreeSystem.GetEffectiveSkillPowerMultiplier(attacker, skill.Id);
                float healNecklaceMult = attacker.GetEquippedSkillPowerMultiplier(skill.Id);
                float healGearMult = 1f + GearPassiveEffectsEngine.Evaluate(attacker).HealingBonusPercent; // Cristal da Vida
                int healAmt = Math.Max(10, (int)Math.Round((attacker.EffectiveMag * 1.4f + 15) * skill.PowerMultiplier * healRankMult * healNecklaceMult * healGearMult));
                if (revivedNow)
                    target.CurrentHp = Math.Max(target.MaxHp / 2, healAmt);
                else
                    target.CurrentHp = Math.Min(target.MaxHp, target.CurrentHp + healAmt);

                if (skill.InflictsStatus != StatusEffectType.None)
                    ApplyStatus(target, skill.InflictsStatus, skill.StatusDuration);

                if (revivedNow)
                    CombatEventsLog.Add($"REVIVIDO! {attacker.DisplayNameWithStars} reanimou {target.DisplayNameWithStars} a tempo!");

                // Apenas matar bicho sobe nível (XP=0 em cura), mas concede JP de classe
                GrantCombatJpOnly(attacker, 14);
                EmitDamagePopup(target, attacker, healAmt, skill.Element, isHeal: true, skillId: skill.Id);

                return new CombatHitReport
                {
                    AttackerId = attacker.UnitId,
                    TargetId = target.UnitId,
                    SkillName = skill.Name,
                    SkillId = skill.Id,
                    Element = skill.Element,
                    IsHeal = true,
                    Hit = true,
                    Arc = arc,
                    HeightDelta = heightDelta,
                    FinalAmount = healAmt,
                    AppliedStatus = skill.InflictsStatus,
                    XpEarned = 0,
                    JpEarned = 14
                };
            }

            // Antigravidade (Float): imune a ataques terrestres (Earth) e flutua +1m acima do piso!
            if (skill.Element == ElementType.Earth && target.HasStatus(StatusEffectType.Float))
            {
                CombatEventsLog.Add($"ANTIGRAVIDADE (FLOAT)! {target.DisplayNameWithStars} flutuou 1m acima do piso e anulou {skill.Name}!");
                EmitDamagePopup(target, attacker, 0, skill.Element, isDodge: true, skillId: skill.Id, customLabel: "IMUNE");
                return new CombatHitReport
                {
                    AttackerId = attacker.UnitId,
                    TargetId = target.UnitId,
                    SkillName = skill.Name,
                    SkillId = skill.Id,
                    Element = skill.Element,
                    Hit = false,
                    Arc = arc,
                    HeightDelta = heightDelta
                };
            }

            int effectiveHeightDelta = heightDelta
                + (attacker.HasStatus(StatusEffectType.Float) ? 1 : 0)
                - (target.HasStatus(StatusEffectType.Float) ? 1 : 0);

            // Acerto considera arco direcional (costas praticamente garantido), equipamentos e comidas de buff
            float arcAccuracyBonus = arc == RelativeArc.Back ? 0.25f : arc == RelativeArc.Flank ? 0.10f : 0f;
            float hitChance = Math.Clamp(skill.BaseHitChance + arcAccuracyBonus + attacker.BonusHitChance, 0.50f, 1.0f);
            bool hit = _rng.NextDouble() <= hitChance;

            if (!hit)
            {
                EmitDamagePopup(target, attacker, 0, skill.Element, isDodge: true, skillId: skill.Id);
                return new CombatHitReport
                {
                    AttackerId = attacker.UnitId,
                    TargetId = target.UnitId,
                    SkillName = skill.Name,
                    SkillId = skill.Id,
                    Element = skill.Element,
                    Hit = false,
                    Arc = arc,
                    HeightDelta = effectiveHeightDelta
                };
            }

            var attackerGear = GearPassiveEffectsEngine.Evaluate(attacker);
            var targetGear = GearPassiveEffectsEngine.Evaluate(target);

            float rankMult = SkillTreeSystem.GetEffectiveSkillPowerMultiplier(attacker, skill.Id);
            float skillNecklaceMult = attacker.GetEquippedSkillPowerMultiplier(skill.Id);
            float defConversionBonus = attackerGear.ConvertDefToOffense25Pct ? attacker.EffectiveDef * 0.25f : 0f;
            float rawStat = skill.IsMagical
                ? (attacker.EffectiveMag + defConversionBonus) * 1.45f
                : (attacker.EffectiveAtk + defConversionBonus) * 1.45f;
            float penMult = skill.IsMagical
                ? Math.Max(0.25f, 1.0f - attackerGear.MDefPenetrationPercent)
                : Math.Max(0.25f, 1.0f - attackerGear.DefPenetrationPercent);
            float pressagioDefMult = target.HasStatus(StatusEffectType.Pressagio)
                ? (skill.IsMagical
                    ? SpecialCosmicMageClassSystem.PressagioMagicDefMultiplier
                    : SpecialCosmicMageClassSystem.PressagioPhysicalDefMultiplier)
                : 1.0f;
            float defenseMitigation = (skill.IsMagical ? target.EffectiveDef * 0.45f : target.EffectiveDef * 0.65f) * penMult * pressagioDefMult;
            float gearOffenseMult = 1.0f + (skill.IsMagical ? attackerGear.MagicalDamageBonusPercent : attackerGear.PhysicalDamageBonusPercent);
            if (skill.Element == ElementType.Fire) gearOffenseMult += attackerGear.FireDamageBonusPercent; // Cristal da Chama Solar
            if (attackerGear.ExecuteBelow50HpBonusPercent > 0f && target.MaxHp > 0 && ((float)target.CurrentHp / target.MaxHp) < 0.50f)
                gearOffenseMult += attackerGear.ExecuteBelow50HpBonusPercent;

            float levelGapMult = CombatEarlyGameBalanceSystem.ComputeLevelGapDamageMultiplier(attacker.Level, target.Level);
            bool useSmallEarlyScale = attacker.Level <= 5 && target.Level <= 5 && attacker.EffectiveAtk <= 30 && skill.Id == "skill_basic_strike";
            float earlyScale = useSmallEarlyScale ? CombatEarlyGameBalanceSystem.ComputeEarlyGameNumberScale(attacker.Level) : 1.0f;
            float minBase = useSmallEarlyScale ? 1.0f : 6f;
            float baseDmg = Math.Max(minBase, rawStat - defenseMitigation) * skill.PowerMultiplier * rankMult * skillNecklaceMult * gearOffenseMult * levelGapMult * earlyScale;

            // Regra & Base de Cálculo Randômica Unificada:
            // Frente (90–108%) / Lateral (112–136%) / Costas (130–165%) + Altura + Crítico (135–175%) + Dano na Cabeça (140–185%)!
            bool hasHiddenWeapon = !string.IsNullOrEmpty(attacker.EquippedHiddenWeaponId);
            bool targetInWater = Grid.PeekTile(target.Position.X, target.Position.Z).Ground == GroundType.Water;
            bool attackerIsMonk = FFXIEnvironmentAndPhysicsSystem.IsMonkClassId(attacker.ArcanaClassId);
            var impactRoll = FFXIEnvironmentAndPhysicsSystem.RollCombatImpact(new CombatImpactRollParams
            {
                AttackArc = arc,
                HeightDelta = effectiveHeightDelta,
                IsFlankingPincer = false,
                IsRangedOrPrecision = skill.RangeMax >= 3,
                IsSneakBackGuaranteedCrit = false,
                IsMonkOrMartialArtist = attackerIsMonk,
                AttackerStr = Math.Max(50, attacker.EffectiveAtk * 4 + attacker.Level * 2),
                AttackerDex = Math.Max(50, attacker.EffectiveSpeed * 6 + attacker.Level * 2),
                TargetVit = Math.Max(40, target.EffectiveDef * 3 + target.Level * 2),
                BonusCritChance = attacker.BonusCritChance + (hasHiddenWeapon && arc != RelativeArc.Front ? 0.08f : 0f),
                BonusCritDamage = attacker.PotionCritDamageBonus + attackerGear.CritDamageBonusPercent,
                BonusArcMultiplier = ((hasHiddenWeapon && arc != RelativeArc.Front) ? 0.15f : 0f) + (arc != RelativeArc.Front ? attackerGear.BackFlankDamageBonusPercent : 0f),
                TargetInWater = targetInWater,
                IsLightningAttack = skill.Element == ElementType.Lightning,
                IsMagicalSpell = skill.IsMagical
            }, _rng);

            // Bônus elemental de eclipse + vantagem/desvantagem da espécie + resistências elementais + Anéis de Proteção T1..T6
            float elementMult = skill.Element != ElementType.Physical ? EventElementalMultiplier : 1.0f;
            if (!string.IsNullOrEmpty(target.MonsterSpeciesId))
                elementMult *= MonsterCatalog.GetElementalMultiplierForSpecies(target.MonsterSpeciesId, skill.Element);
            if (skill.Element != ElementType.Physical)
            {
                float baseElemRes = target.GetEffectiveResistanceForElement(skill.Element) / 100f;
                float totalElemRes = Math.Min(0.90f, baseElemRes + targetGear.AllElementalResistPercent);
                elementMult *= Math.Max(0f, 1f - totalElemRes);
            }

            float shieldMult = target.HasStatus(StatusEffectType.Shield) ? 0.70f : 1.0f;
            float potionDefMult = 1.0f - target.PotionDamageReduction;
            float armorMitigationMult = targetGear.AllDamageTakenMult * (skill.IsMagical ? 1.0f : targetGear.PhysicalDamageTakenMult);
            bool isCrit = impactRoll.IsCritical;
            bool isHeadshot = impactRoll.IsHeadshot;

            int finalDmg = elementMult <= 0.001f
                ? 0
                : Math.Max(4, (int)Math.Round(baseDmg * impactRoll.TotalMultiplier * elementMult * shieldMult * potionDefMult * armorMitigationMult));

            // Pulso de Dupla Ação / Duplo Cast das armaduras T5/T6 (Espiral Temporal / Oráculo Supremo)
            if (finalDmg > 0 && attackerGear.DoubleActionEchoChance > 0f && _rng.NextDouble() < attackerGear.DoubleActionEchoChance)
            {
                int bonusEcho = Math.Max(2, (int)Math.Round(finalDmg * 0.65f));
                finalDmg += bonusEcho;
                CombatEventsLog.Add($"✦ PULSO DA ARMADURA! {attacker.DisplayNameWithStars} disparou um segundo golpe (+{bonusEcho} dano)!");
            }

            // Reflexo de dano das Armaduras Pesadas (Basalto T3 10% / Monólito T5 20%)
            int meleeDist = attacker.Position.ManhattanDistance(target.Position);
            float reflectPct = targetGear.ReflectAllPercent + (!skill.IsMagical && meleeDist <= 1 ? targetGear.ReflectMeleePercent : 0f);
            if (reflectPct > 0.001f && finalDmg > 0 && attacker != target)
            {
                int reflected = Math.Max(1, (int)Math.Round(finalDmg * reflectPct));
                attacker.CurrentHp = Math.Max(1, attacker.CurrentHp - reflected);
                EmitDamagePopup(attacker, target, reflected, skill.Element);
                CombatEventsLog.Add($"REFLEXO DE ARMADURA! {target.DisplayNameWithStars} refletiu {reflected} de dano em {attacker.DisplayNameWithStars}!");
            }
            if (isHeadshot)
                CombatEventsLog.Add($"DANO NA CABEÇA! {attacker.DisplayNameWithStars} acertou {target.DisplayNameWithStars} ({finalDmg} dano · {impactRoll.BreakdownTag})!");

            // Modificadores exclusivos das Magias de Tempo do Oráculo Quântico
            if (skill.QuantumTimeEffect == QuantumTimeEffectKind.TemporalEchoDoubleHit)
            {
                int echoDmg = Math.Max(2, (int)Math.Round(finalDmg * 0.50f));
                finalDmg += echoDmg;
                CombatEventsLog.Add($"PULSO DO FUTURO PRÓXIMO! O golpe temporal repetiu +{echoDmg} de dano em {target.DisplayNameWithStars}!");
            }
            else if (skill.QuantumTimeEffect == QuantumTimeEffectKind.TemporalCollapseUlt &&
                     (target.HasStatus(StatusEffectType.Slow) || target.HasStatus(StatusEffectType.Stop)))
            {
                finalDmg *= 2;
                var stopSt = target.Statuses.Find(s => s.Type == StatusEffectType.Stop);
                if (stopSt != null) stopSt.RemainingSeconds += 8f;
                CombatEventsLog.Add($"COLAPSO DA AMPULHETA! Dano DOBRADO ({finalDmg}) em alvo desacelerado/parado!");
            }

            target.CurrentHp = Math.Max(0, target.CurrentHp - finalDmg);

            // Regra FFT: Golpe Crítico físico empurra o alvo para trás (respeita Imunidade a Knockback das armaduras T4/T6!)
            int pushedTiles = 0;
            if (isCrit && !skill.IsMagical && !targetGear.ImmuneKnockback && (impactRoll.CriticalKnockbackMeters + attackerGear.KnockbackBonusMeters) > 0.01f && target.CurrentHp > 0)
            {
                int pushBonusDmg = ApplyGridCriticalKnockback(attacker, target, impactRoll.CriticalKnockbackMeters + attackerGear.KnockbackBonusMeters, attackerIsMonk, out pushedTiles);
                finalDmg += pushBonusDmg;
            }

            StatusEffectType appliedStatusNow = StatusEffectType.None;
            if (target.CurrentHp > 0)
            {
                if (skill.QuantumTimeEffect == QuantumTimeEffectKind.SlowEscalatingToStop ||
                    skill.QuantumTimeEffect == QuantumTimeEffectKind.TimeDilationArea)
                {
                    if (skill.QuantumTimeEffect == QuantumTimeEffectKind.TimeDilationArea)
                        target.ChargeTime = Math.Max(0f, target.ChargeTime - 40f);

                    if (target.HasStatus(StatusEffectType.Slow))
                    {
                        target.Statuses.RemoveAll(s => s.Type == StatusEffectType.Slow);
                        ApplyStatus(target, StatusEffectType.Stop, 16f);
                        appliedStatusNow = StatusEffectType.Stop;
                        CombatEventsLog.Add($"TEMPO CONGELADO! Slow escalou para STOP (múltiplos turnos) em {target.DisplayNameWithStars}!");
                    }
                    else
                    {
                        ApplyStatus(target, StatusEffectType.Slow, skill.StatusDuration > 0f ? skill.StatusDuration : 14f);
                        appliedStatusNow = StatusEffectType.Slow;
                    }
                }
                else if (skill.QuantumTimeEffect == QuantumTimeEffectKind.StasisPrisonMultiTurn)
                {
                    ApplyStatus(target, StatusEffectType.Stop, skill.StatusDuration > 0f ? skill.StatusDuration : 20f);
                    appliedStatusNow = StatusEffectType.Stop;
                    CombatEventsLog.Add($"PRISÃO DE ESTASE! {target.DisplayNameWithStars} ficou congelado fora do relógio por 3 turnos!");
                }
                else if (skill.InflictsStatus != StatusEffectType.None)
                {
                    ApplyStatus(target, skill.InflictsStatus, skill.StatusDuration);
                    appliedStatusNow = skill.InflictsStatus;
                }
            }

            bool killed = target.CurrentHp <= 0;
            if (killed && TryTriggerQuantumRollbackOnDeath(target))
            {
                killed = false;
            }
            else if (killed && target.HasStatus(StatusEffectType.Reraise))
            {
                // Backup Vital (Soro Fênix / Reraise) impede queda imediatamente com 25% HP (alinhado com MarkUnitDowned e MapStatusRules)!
                target.Statuses.RemoveAll(s => s.Type == StatusEffectType.Reraise);
                target.CurrentHp = Math.Max(1, (int)Math.Round(target.MaxHp * 0.25f));
                killed = false;
                CombatEventsLog.Add($"BACKUP VITAL (RERAISE)! {target.DisplayNameWithStars} retornou com {target.CurrentHp} HP!");
            }
            else if (killed)
            {
                MarkUnitDowned(target);
                CombatEventsLog.Add($"{target.DisplayNameWithStars} caiu em combate! Tem 3 rounds para ser revivido antes de virar Bola Biológica / Baú!");
            }

            int xpGain = 0, jpGain = 0;
            if (attacker.IsPlayerTeam)
            {
                // Regra #5: A única forma de subir de nível (EXP) é matando/derrubando bicho!
                // t419u/t420u: gap de nível zera XP/JP do kill em comuns/elites; bosses seguem normais.
                bool killGrants = !killed || LevelGapRewardPolicy.GrantsKillRewards(
                    LevelGapRewardPolicy.ResolvePlayerLevel(Units),
                    target.Level,
                    LevelGapRewardPolicy.IsBossExempt(false, ResolveUnitCombatRank(target)));
                int rawXp = (killed && killGrants) ? (int)Math.Round((65 + target.Level * 15) * attacker.PotionXpMultiplier) : 0;
                int rawJp = (int)Math.Round(((killed && killGrants) ? 36 : (killed ? 0 : 16)) * attacker.PotionJpMultiplier);
                if (killed && killGrants)
                {
                    var expRes = ExperienceSystem.AwardExperience(attacker, rawXp, rawJp, Units);
                    xpGain = expRes.xpAwarded;
                    jpGain = expRes.jpAwarded;
                }
                else if (!killed)
                {
                    GrantCombatJpOnly(attacker, rawJp);
                    jpGain = rawJp;
                }
            }

            bool isPoisonHit = skill.InflictsStatus == StatusEffectType.Poison
                || (!string.IsNullOrEmpty(skill.Id) && skill.Id.IndexOf("pois", StringComparison.OrdinalIgnoreCase) >= 0);
            EmitDamagePopup(
                target,
                attacker,
                finalDmg,
                skill.Element,
                isCritical: isCrit,
                isHeadshot: isHeadshot,
                isPoison: isPoisonHit,
                skillId: skill.Id,
                attackArc: arc);

            return new CombatHitReport
            {
                AttackerId = attacker.UnitId,
                TargetId = target.UnitId,
                SkillName = skill.Name,
                SkillId = skill.Id,
                Element = skill.Element,
                Hit = true,
                IsCritical = isCrit,
                IsHeadshot = isHeadshot,
                Arc = arc,
                HeightDelta = heightDelta,
                ArcMultiplierRolled = impactRoll.ArcRolledMultiplier,
                CritMultiplierRolled = impactRoll.CritRolledMultiplier,
                HeadshotMultiplierRolled = impactRoll.HeadshotRolledMultiplier,
                KnockbackMeters = impactRoll.CriticalKnockbackMeters,
                KnockbackTiles = pushedTiles,
                ImpactBreakdown = impactRoll.BreakdownTag,
                FinalAmount = finalDmg,
                TargetDefeated = killed,
                AppliedStatus = target.IsAlive ? appliedStatusNow : StatusEffectType.None,
                XpEarned = xpGain,
                JpEarned = jpGain
            };
        }

        private int ApplyGridCriticalKnockback(CombatUnitState attacker, CombatUnitState target, float knockbackMeters, bool isMonk, out int tilesMoved)
        {
            tilesMoved = 0;
            int desiredTiles = Math.Max(1, (int)Math.Round(knockbackMeters / 1.5f));
            int dx = target.Position.X - attacker.Position.X;
            int dz = target.Position.Z - attacker.Position.Z;
            int stepX = Math.Abs(dx) >= Math.Abs(dz) ? Math.Sign(dx) : 0;
            int stepZ = Math.Abs(dz) > Math.Abs(dx) ? Math.Sign(dz) : 0;
            if (stepX == 0 && stepZ == 0) stepZ = 1;

            int extraDmg = 0;
            for (int step = 0; step < desiredTiles && target.CurrentHp > 0; step++)
            {
                var currCell = Grid.PeekTile(target.Position.X, target.Position.Z);
                var nextPos = new TileCoord(target.Position.X + stepX, target.Position.Z + stepZ);
                var nextCell = Grid.PeekTile(nextPos.X, nextPos.Z);
                var blocker = GetUnitAt(nextPos);

                bool blockedByWall = !nextCell.IsWalkable() || (nextCell.Height - currCell.Height >= 2);
                if (blockedByWall || blocker != null)
                {
                    int colDmg = Math.Max(10, Math.Min(220, (int)Math.Round(target.MaxHp * 0.10f)));
                    target.CurrentHp = Math.Max(0, target.CurrentHp - colDmg);
                    extraDmg += colDmg;
                    if (blocker != null && blocker.IsAlive)
                    {
                        int blkDmg = Math.Max(6, colDmg / 2);
                        blocker.CurrentHp = Math.Max(0, blocker.CurrentHp - blkDmg);
                        CombatEventsLog.Add($"COLISÃO DE ARREMESSO! {target.DisplayNameWithStars} colidiu contra {blocker.DisplayNameWithStars} (-{colDmg} / -{blkDmg} HP)!");
                        if (blocker.CurrentHp <= 0) MarkUnitDowned(blocker);
                    }
                    else
                    {
                        CombatEventsLog.Add($"IMPACTO NA PAREDE! {target.DisplayNameWithStars} bateu no obstáculo pelo arremesso crítico (-{colDmg} HP)!");
                    }
                    break;
                }

                target.Position = nextPos;
                tilesMoved++;

                int drop = currCell.Height - nextCell.Height;
                if (drop >= 2 && !target.HasStatus(StatusEffectType.Float))
                {
                    int fallDmg = Math.Max(12, (int)Math.Round(target.MaxHp * 0.10f * drop));
                    target.CurrentHp = Math.Max(0, target.CurrentHp - fallDmg);
                    extraDmg += fallDmg;
                    CombatEventsLog.Add($"↓ QUEDA POR CRÍTICO! {target.DisplayNameWithStars} caiu {drop} degraus (-{fallDmg} HP)!");
                }
            }

            if (tilesMoved > 0)
            {
                string tag = isMonk ? "CRÍTICO DE MONK" : "CRÍTICO";
                CombatEventsLog.Add($"{tag}: {attacker.DisplayNameWithStars} arremessou {target.DisplayNameWithStars} {tilesMoved} tile(s) ({knockbackMeters:0.1}m) para trás!");
            }
            return extraDmg;
        }

        private void GrantCombatJpOnly(CombatUnitState attacker, int jpAmount)
        {
            if (attacker == null || !attacker.IsPlayerTeam || jpAmount <= 0) return;
            ExperienceSystem.GrantJobPoints(attacker, attacker.ActiveJob, jpAmount);
            int spillover = Math.Max(1, jpAmount / 4);
            foreach (var ally in Units)
            {
                if (ally != null && ally.IsAlive && ally.IsPlayerTeam && ally.UnitId != attacker.UnitId)
                    ExperienceSystem.GrantJobPoints(ally, attacker.ActiveJob, spillover);
            }
        }

        private void ApplyStatus(CombatUnitState target, StatusEffectType type, float duration)
        {
            if (target.HasDebuffImmunity && PotionBuffSystem.IsDebuff(type))
                return;
            if (GearPassiveEffectsEngine.IsStatusBlockedByGear(target, type, _rng))
            {
                CombatEventsLog.Add($"RESISTÊNCIA DE EQUIPAMENTO! {target.DisplayNameWithStars} resistiu a {type}!");
                return;
            }

            var existing = target.Statuses.Find(s => s.Type == type);
            if (existing != null)
            {
                existing.RemainingSeconds = Math.Max(existing.RemainingSeconds, duration);
                return;
            }
            target.Statuses.Add(new ActiveStatusEffect { Type = type, RemainingSeconds = duration });
        }
    }
}
