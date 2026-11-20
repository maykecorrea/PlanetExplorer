using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Combat
{
    public class CombatHitReport
    {
        public string AttackerId;
        public string TargetId;
        public string SkillName;
        public bool Hit;
        public bool IsCritical;
        public RelativeArc Arc;
        public int HeightDelta;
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

    /// <summary>
    /// Motor de Combate Tático em Tempo Real (Active Time Tactics estilo Final Fantasy Tactics):
    /// - Barra CT preenche em tempo real com suporte a Pausa Tática
    /// - Pathfinding 3D respeitando altura máxima de pulo (Jump)
    /// - Bônus de elevação, direcionalidade (Frente/Flanco/Costas), AoE, Status e EXP/JP
    /// - Morte em 3 Rounds (unidades e bichos caídos têm 3 rounds para reviver; senão viram Bola Biológica ou Baú!)
    /// </summary>
    public class TacticalCombatEngine
    {
        public WorldGrid3D Grid { get; }
        public List<CombatUnitState> Units { get; } = new List<CombatUnitState>();
        public List<BattlefieldDropObject> FieldDrops { get; } = new List<BattlefieldDropObject>();
        public List<string> CombatEventsLog { get; } = new List<string>();
        public bool IsActive { get; private set; }
        public bool IsTacticalPaused { get; set; }
        public float EventElementalMultiplier { get; set; } = 1.0f;

        private readonly Random _rng;
        private float _roundTimer;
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
            }
            EventElementalMultiplier = eventElementalMultiplier;
            IsActive = true;
            IsTacticalPaused = false;
        }

        public void EndEncounter()
        {
            if (IsActive)
                ConsumableAndFoodRules.AdvanceCombatBuffs(Units);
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

            _roundTimer += deltaSeconds;
            while (_roundTimer >= SecondsPerDownedRound)
            {
                _roundTimer -= SecondsPerDownedRound;
                AdvanceDownedRoundCounter();
            }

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

                float speedMult = AetherStatusRules.GetChargeTimeMultiplier(unit);
                if (unit.EquippedPassiveId == "passive_ct_quick") speedMult *= 1.25f;

                if (unit.ChargeTime < 100f)
                {
                    unit.ChargeTime = Math.Min(100f, unit.ChargeTime + unit.EffectiveSpeed * 3.8f * speedMult * deltaSeconds);
                }

                if (unit.ChargeTime >= 100f && AetherStatusRules.CanUnitAct(unit))
                    readyUnits.Add(unit);
            }

            return readyUnits;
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

        private static void MarkUnitDowned(CombatUnitState unit)
        {
            // Backup Vital (Reraise): ao cair a 0 HP, revive automaticamente com 25% HP e consome o status!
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
        }

        private static void TickStatuses(CombatUnitState unit, float dt)
        {
            for (int i = unit.Statuses.Count - 1; i >= 0; i--)
            {
                var s = unit.Statuses[i];
                s.RemainingSeconds -= dt;
                s.TickTimer += dt;

                if ((s.Type == StatusEffectType.Poison || s.Type == StatusEffectType.Burn) && s.TickTimer >= 2.0f)
                {
                    s.TickTimer -= 2.0f;
                    float pct = s.Type == StatusEffectType.Poison ? 0.125f : 0.08f;
                    int dotDmg = Math.Max(3, (int)Math.Round(unit.MaxHp * pct));
                    unit.CurrentHp = Math.Max(0, unit.CurrentHp - dotDmg);
                    if (unit.CurrentHp <= 0)
                        MarkUnitDowned(unit);
                }
                else if (s.Type == StatusEffectType.Regen && s.TickTimer >= 2.0f)
                {
                    s.TickTimer -= 2.0f;
                    int heal = Math.Max(2, (int)Math.Round(unit.MaxHp * 0.10f));
                    if (unit.HasStatus(StatusEffectType.Undead))
                    {
                        unit.CurrentHp = Math.Max(0, unit.CurrentHp - heal);
                        if (unit.CurrentHp <= 0) MarkUnitDowned(unit);
                    }
                    else
                    {
                        unit.CurrentHp = Math.Min(unit.MaxHp, unit.CurrentHp + heal);
                    }
                }

                if (s.RemainingSeconds <= 0f)
                {
                    bool wasDoom = s.Type == StatusEffectType.Doom;
                    unit.Statuses.RemoveAt(i);
                    if (wasDoom && unit.IsAlive)
                    {
                        MarkUnitDowned(unit);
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
                    if (Math.Abs(nextCell.Height - currH) > unit.JumpHeight) continue;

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
            var skill = JobCatalog.GetSkill(skillId);
            if (attacker == null || !attacker.IsAlive || skill == null || skill.Kind != SkillKind.Active)
            {
                reason = "Unidade ou habilidade inválida.";
                return reports;
            }
            if (attacker.IsPlayerTeam)
            {
                bool isGradSpecial = attacker.GraduatedSpecialSkillIds != null && attacker.GraduatedSpecialSkillIds.Contains(skill.Id);
                bool allowed = skill.Id == "skill_basic_strike" ||
                               skill.Id == "skill_revive_spark" ||
                               isGradSpecial ||
                               (attacker.UnlockedSkillIds.Contains(skill.Id) &&
                                (skill.OwnerJob == attacker.ActiveJob || skill.OwnerJob == attacker.SecondaryJob));
                if (!allowed)
                {
                    reason = $"{skill.Name} não está aprendida ou equipada nos Jobs atuais.";
                    return reports;
                }
            }
            if (attacker.ChargeTime < 100f)
            {
                reason = $"Aguarde o CT encher ({(int)attacker.ChargeTime}%).";
                return reports;
            }
            if (attacker.CurrentMp < skill.MpCost)
            {
                reason = "MP insuficiente.";
                return reports;
            }

            int dist = attacker.Position.ManhattanDistance(targetCenter);
            int maxRange = GetEffectiveSkillMaxRange(attacker, skill);
            if (dist < skill.RangeMin || dist > maxRange)
            {
                reason = $"Alvo fora do alcance ({skill.RangeMin}–{maxRange}).";
                return reports;
            }

            attacker.CurrentMp -= skill.MpCost;
            attacker.ChargeTime = 0f;
            if (targetCenter != attacker.Position)
            {
                attacker.Facing = WorldMath.DirectionFromDelta(targetCenter.X - attacker.Position.X, targetCenter.Z - attacker.Position.Z, attacker.Facing);
            }

            int attackerH = Grid.PeekTile(attacker.Position.X, attacker.Position.Z).Height;
            var affected = GetAffectedTiles(targetCenter, skill);

            foreach (var pos in affected)
            {
                var target = GetUnitAt(pos);
                if (target == null && skill.IsHeal)
                    target = GetDownedUnitAt(pos); // Permite reviver aliado ou monstro caído dentro dos 3 rounds!
                if (target == null) continue;

                var report = ResolveTargetHit(attacker, target, skill, attackerH);
                reports.Add(report);
            }

            reason = reports.Count > 0
                ? $"{attacker.DisplayNameWithStars} usou {skill.Name}!"
                : $"{attacker.DisplayNameWithStars} usou {skill.Name}, mas não atingiu ninguém.";
            return reports;
        }

        private CombatHitReport ResolveTargetHit(CombatUnitState attacker, CombatUnitState target, SkillDefinition skill, int attackerH)
        {
            int targetH = Grid.PeekTile(target.Position.X, target.Position.Z).Height;
            int heightDelta = attackerH - targetH;
            var arc = WorldMath.ComputeAttackArc(attacker.Position, target.Position, target.Facing);

            if (skill.IsHeal)
            {
                bool revivedNow = false;
                if (target.CanBeRevived)
                {
                    target.IsDowned = false;
                    target.DownedRoundsRemaining = 0;
                    revivedNow = true;
                }

                int healAmt = Math.Max(10, (int)Math.Round((attacker.EffectiveMag * 1.4f + 15) * skill.PowerMultiplier));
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

                return new CombatHitReport
                {
                    AttackerId = attacker.UnitId,
                    TargetId = target.UnitId,
                    SkillName = skill.Name,
                    Hit = true,
                    Arc = arc,
                    HeightDelta = heightDelta,
                    FinalAmount = healAmt,
                    AppliedStatus = skill.InflictsStatus,
                    XpEarned = 0,
                    JpEarned = 14
                };
            }

            // Acerto considera arco direcional (costas praticamente garantido), equipamentos e comidas de buff
            float arcAccuracyBonus = arc == RelativeArc.Back ? 0.25f : arc == RelativeArc.Flank ? 0.10f : 0f;
            float hitChance = Math.Clamp(skill.BaseHitChance + arcAccuracyBonus + attacker.BonusHitChance, 0.50f, 1.0f);
            bool hit = _rng.NextDouble() <= hitChance;

            if (!hit)
            {
                return new CombatHitReport
                {
                    AttackerId = attacker.UnitId,
                    TargetId = target.UnitId,
                    SkillName = skill.Name,
                    Hit = false,
                    Arc = arc,
                    HeightDelta = heightDelta
                };
            }

            float rawStat = skill.IsMagical ? attacker.EffectiveMag * 1.45f : attacker.EffectiveAtk * 1.45f;
            float defenseMitigation = skill.IsMagical ? target.EffectiveDef * 0.45f : target.EffectiveDef * 0.65f;
            float baseDmg = Math.Max(6f, rawStat - defenseMitigation) * skill.PowerMultiplier;

            // Modificador de Elevação e Arco FFT (+ bônus furtivo se equipar Arma Oculta!)
            float heightMult = Math.Clamp(1.0f + heightDelta * 0.08f, 0.75f, 1.30f);
            float arcMult = arc == RelativeArc.Back ? 1.50f : arc == RelativeArc.Flank ? 1.25f : 1.0f;
            bool hasHiddenWeapon = !string.IsNullOrEmpty(attacker.EquippedHiddenWeaponId);
            if (hasHiddenWeapon && arc != RelativeArc.Front)
                arcMult += 0.15f;

            // Bônus elemental de eclipse + água vs raio + vantagem/desvantagem da espécie no habitat
            float elementMult = skill.Element != ElementType.Physical ? EventElementalMultiplier : 1.0f;
            if (skill.Element == ElementType.Lightning && Grid.PeekTile(target.Position.X, target.Position.Z).Ground == GroundType.Water)
                elementMult *= 1.30f;
            if (!string.IsNullOrEmpty(target.MonsterSpeciesId))
                elementMult *= MonsterCatalog.GetElementalMultiplierForSpecies(target.MonsterSpeciesId, skill.Element);

            float shieldMult = target.HasStatus(StatusEffectType.Shield) ? 0.70f : 1.0f;
            double critChance = Math.Clamp((arc == RelativeArc.Back ? 0.30 : 0.10) + attacker.BonusCritChance + (hasHiddenWeapon && arc != RelativeArc.Front ? 0.08 : 0.0), 0.05, 0.90);
            bool isCrit = _rng.NextDouble() < critChance;
            float critMult = isCrit ? 1.35f : 1.0f;

            int finalDmg = Math.Max(4, (int)Math.Round(baseDmg * heightMult * arcMult * elementMult * shieldMult * critMult));
            target.CurrentHp = Math.Max(0, target.CurrentHp - finalDmg);

            if (target.CurrentHp > 0 && skill.InflictsStatus != StatusEffectType.None)
                ApplyStatus(target, skill.InflictsStatus, skill.StatusDuration);

            bool killed = target.CurrentHp <= 0;
            if (killed)
            {
                MarkUnitDowned(target);
                CombatEventsLog.Add($"{target.DisplayNameWithStars} caiu em combate! Tem 3 rounds para ser revivido antes de virar Bola Biológica / Baú!");
            }

            int xpGain = 0, jpGain = 0;
            if (attacker.IsPlayerTeam)
            {
                // Regra #5: A única forma de subir de nível (EXP) é matando/derrubando bicho!
                int rawXp = killed ? 65 + target.Level * 15 : 0;
                int rawJp = killed ? 36 : 16;
                if (killed)
                {
                    var expRes = ExperienceSystem.AwardExperience(attacker, rawXp, rawJp, Units);
                    xpGain = expRes.xpAwarded;
                    jpGain = expRes.jpAwarded;
                }
                else
                {
                    GrantCombatJpOnly(attacker, rawJp);
                    jpGain = rawJp;
                }
            }

            return new CombatHitReport
            {
                AttackerId = attacker.UnitId,
                TargetId = target.UnitId,
                SkillName = skill.Name,
                Hit = true,
                IsCritical = isCrit,
                Arc = arc,
                HeightDelta = heightDelta,
                FinalAmount = finalDmg,
                TargetDefeated = killed,
                AppliedStatus = target.IsAlive ? skill.InflictsStatus : StatusEffectType.None,
                XpEarned = xpGain,
                JpEarned = jpGain
            };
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

        private static void ApplyStatus(CombatUnitState target, StatusEffectType type, float duration)
        {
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
