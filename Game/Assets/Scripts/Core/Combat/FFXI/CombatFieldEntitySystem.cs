using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat.FFXI
{
    public enum CombatFieldEntityKind
    {
        GroundField = 0,          // Zona circular persistente no chão (ex.: Tempestade Soberana / Campo de Mana)
        FloatingOrb = 1,          // Orbe/Vórtice refrativo flutuante (ex.: Orbe das Tempestades / Singularidade)
        ElementalHazard = 2       // Poça tóxica, solo vulcânico ou relógio temporal no piso
    }

    public enum SkillComboReactionKind
    {
        None = 0,
        FieldEmpowerment = 1,     // Skill conjurada DENTRO de um GroundField aliado -> +35% dano + Chain extra!
        OrbResonance = 2,         // Skill conjurada perto de um FloatingOrb -> Orbe dispara arco automático!
        OrbDetonation = 3,        // Detonador (Raio Celestial / Finisher) atinge Orbe -> Explosão 1.85x AoE + Stun!
        ConductiveOverload = 4,   // Raio em alvo sobre Água/Gelo -> Sobrecarga Condutiva +30% + raios rastejantes!
        ToxicIgnition = 5,        // Fogo sobre Poça Tóxica -> Ignição Tóxica AoE + Burn!
        TemporalShatter = 6       // Impacto em alvo sob Stop/Estase -> Colapso Temporal +25% dano!
    }

    public sealed class CombatFieldEntity
    {
        public string EntityId;
        public string SourceSkillId;
        public string DisplayName;
        public string OwnerUnitId;
        public bool IsPlayerTeam;
        public CombatFieldEntityKind Kind;
        public ElementType Element;
        public float CenterX;
        public float CenterZ;
        public float ElevationY;
        public float Radius = 5.5f;
        public float DurationSeconds = 8.0f;
        public float RemainingSeconds = 8.0f;
        public float TickIntervalSeconds = 1.25f;
        public float TickAccumulator;
        public int TickDamage = 65;
        public bool EmpowersAlliesInside = true;
        public float EmpowerDamageMultiplier = 1.35f;
        public int EmpowerBonusChains = 2;
        public bool TriggersOnNearbyCast;
        public bool Detonatable;
        public int RemainingCharges = 5;
        public float PullStrengthMetersPerSec;
        public StatusEffectType InflictsStatusOnTick = StatusEffectType.None;
        public float ReactionPulseTimer;
        public bool IsExpired => RemainingSeconds <= 0f || (Kind == CombatFieldEntityKind.FloatingOrb && RemainingCharges <= 0);
    }

    public enum CombatFieldVisualEventKind
    {
        FieldSpawned = 0,
        FieldPulsed = 1,
        FieldExpired = 2,
        ChainArcJump = 3,
        SkyStrikeImpact = 4,
        ComboReactionTriggered = 5
    }

    public sealed class CombatFieldVisualEvent
    {
        public CombatFieldVisualEventKind Kind;
        public string EntityId;
        public string SourceSkillId;
        public string AttackerUnitId;
        public string TargetUnitId;
        public ElementType Element;
        public SkillComboReactionKind Reaction;
        public float FromX;
        public float FromY;
        public float FromZ;
        public float ToX;
        public float ToY;
        public float ToZ;
        public float Radius;
        public int DamageAmount;
        public string Label;
    }

    public sealed class SkillReactionOutcome
    {
        public float DamageMultiplier = 1.0f;
        public int BonusChainTargets;
        public List<SkillComboReactionKind> TriggeredReactions = new List<SkillComboReactionKind>();
        public int BonusReactionDamage;
        public List<string> AffectedTargetIds = new List<string>();
        public string SummaryLog = "";
    }

    /// <summary>
    /// Motor de Entidades Persistentes de Campo &amp; Sinergias Entre Habilidades (Nível Path of Exile 2):
    /// - Gerencia Campos de Chão (GroundField), Orbes/Vórtices (FloatingOrb) e Terrenos Elementais (ElementalHazard)
    ///   com ciclo de vida real no Tick(dt) da Arena Livre 360°.
    /// - Resolve reações em cadeia entre habilidades (FieldEmpowerment, OrbResonance, OrbDetonation,
    ///   ConductiveOverload, ToxicIgnition, TemporalShatter) e emite eventos visuais para a camada 3D.
    /// </summary>
    public sealed class CombatFieldEntitySystem
    {
        public readonly List<CombatFieldEntity> ActiveEntities = new List<CombatFieldEntity>();
        public readonly List<CombatFieldVisualEvent> PendingVisualEvents = new List<CombatFieldVisualEvent>();

        private int _nextEntitySeq = 1;
        public const int MaxActiveFields = 12;

        public CombatFieldEntity SpawnGroundField(
            string ownerUnitId,
            bool isPlayerTeam,
            string sourceSkillId,
            string displayName,
            ElementType element,
            float centerX,
            float centerZ,
            float elevationY,
            float radius = 6.2f,
            float duration = 8.0f,
            int tickDamage = 75,
            StatusEffectType tickStatus = StatusEffectType.None,
            bool empowersAllies = true)
        {
            EnforceCap();
            var entity = new CombatFieldEntity
            {
                EntityId = $"field_{_nextEntitySeq++}",
                SourceSkillId = sourceSkillId ?? "storm_sovereign_field",
                DisplayName = displayName ?? "Tempestade Soberana",
                OwnerUnitId = ownerUnitId,
                IsPlayerTeam = isPlayerTeam,
                Kind = CombatFieldEntityKind.GroundField,
                Element = element,
                CenterX = centerX,
                CenterZ = centerZ,
                ElevationY = elevationY,
                Radius = Math.Max(2.0f, radius),
                DurationSeconds = Math.Max(1.5f, duration),
                RemainingSeconds = Math.Max(1.5f, duration),
                TickIntervalSeconds = 1.25f,
                TickDamage = Math.Max(0, tickDamage),
                EmpowersAlliesInside = empowersAllies,
                EmpowerDamageMultiplier = 1.35f,
                EmpowerBonusChains = 2,
                InflictsStatusOnTick = tickStatus
            };
            ActiveEntities.Add(entity);
            EmitEvent(CombatFieldVisualEventKind.FieldSpawned, entity, ownerUnitId, null, centerX, elevationY, centerZ, centerX, elevationY, centerZ, radius, 0, displayName);
            return entity;
        }

        public CombatFieldEntity SpawnFloatingOrb(
            string ownerUnitId,
            bool isPlayerTeam,
            string sourceSkillId,
            string displayName,
            ElementType element,
            float centerX,
            float centerZ,
            float elevationY,
            float radius = 4.2f,
            float duration = 7.0f,
            int tickDamage = 95,
            float pullMetersPerSec = 0.75f,
            int charges = 6)
        {
            EnforceCap();
            var entity = new CombatFieldEntity
            {
                EntityId = $"orb_{_nextEntitySeq++}",
                SourceSkillId = sourceSkillId ?? "storm_vortex_orb",
                DisplayName = displayName ?? "Orbe Vórtice",
                OwnerUnitId = ownerUnitId,
                IsPlayerTeam = isPlayerTeam,
                Kind = CombatFieldEntityKind.FloatingOrb,
                Element = element,
                CenterX = centerX,
                CenterZ = centerZ,
                ElevationY = elevationY,
                Radius = Math.Max(1.8f, radius),
                DurationSeconds = Math.Max(1.5f, duration),
                RemainingSeconds = Math.Max(1.5f, duration),
                TickIntervalSeconds = 1.1f,
                TickDamage = Math.Max(0, tickDamage),
                TriggersOnNearbyCast = true,
                Detonatable = true,
                RemainingCharges = Math.Max(1, charges),
                PullStrengthMetersPerSec = Math.Max(0f, pullMetersPerSec),
                InflictsStatusOnTick = element == ElementType.Lightning ? StatusEffectType.Slow : StatusEffectType.None
            };
            ActiveEntities.Add(entity);
            EmitEvent(CombatFieldVisualEventKind.FieldSpawned, entity, ownerUnitId, null, centerX, elevationY + 1.1f, centerZ, centerX, elevationY + 1.1f, centerZ, radius, 0, displayName);
            return entity;
        }

        public CombatFieldEntity SpawnElementalHazard(
            string ownerUnitId,
            bool isPlayerTeam,
            string sourceSkillId,
            string displayName,
            ElementType element,
            float centerX,
            float centerZ,
            float elevationY,
            float radius = 4.5f,
            float duration = 7.5f,
            int tickDamage = 60,
            StatusEffectType tickStatus = StatusEffectType.Poison)
        {
            EnforceCap();
            var entity = new CombatFieldEntity
            {
                EntityId = $"hazard_{_nextEntitySeq++}",
                SourceSkillId = sourceSkillId ?? "bio_hazard_pool",
                DisplayName = displayName ?? "Zona Elemental",
                OwnerUnitId = ownerUnitId,
                IsPlayerTeam = isPlayerTeam,
                Kind = CombatFieldEntityKind.ElementalHazard,
                Element = element,
                CenterX = centerX,
                CenterZ = centerZ,
                ElevationY = elevationY,
                Radius = Math.Max(1.8f, radius),
                DurationSeconds = Math.Max(1.5f, duration),
                RemainingSeconds = Math.Max(1.5f, duration),
                TickIntervalSeconds = 1.35f,
                TickDamage = Math.Max(0, tickDamage),
                Detonatable = true,
                InflictsStatusOnTick = tickStatus
            };
            ActiveEntities.Add(entity);
            EmitEvent(CombatFieldVisualEventKind.FieldSpawned, entity, ownerUnitId, null, centerX, elevationY, centerZ, centerX, elevationY, centerZ, radius, 0, displayName);
            return entity;
        }

        /// <summary>
        /// Verifica se um combatente está dentro de algum GroundField aliado amplificador (para destacar COMBO! no HUD).
        /// </summary>
        public bool IsUnitEmpoweredByField(FFXICombatant unit, out CombatFieldEntity empoweringField)
        {
            empoweringField = null;
            if (unit == null) return false;
            for (int i = 0; i < ActiveEntities.Count; i++)
            {
                var e = ActiveEntities[i];
                if (e.IsExpired || e.Kind != CombatFieldEntityKind.GroundField || !e.EmpowersAlliesInside) continue;
                if (e.IsPlayerTeam != unit.IsPlayerTeam) continue;
                if (Distance2D(unit.PositionX, unit.PositionZ, e.CenterX, e.CenterZ) <= e.Radius + 0.35f)
                {
                    empoweringField = e;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Verifica se existe algum Orbe/Vórtice detonável na arena para o time do conjurador (destaca COMBO! na hotbar).
        /// </summary>
        public bool HasDetonatableOrbForTeam(bool isPlayerTeam, out CombatFieldEntity orb)
        {
            orb = null;
            for (int i = 0; i < ActiveEntities.Count; i++)
            {
                var e = ActiveEntities[i];
                if (!e.IsExpired && e.Kind == CombatFieldEntityKind.FloatingOrb && e.Detonatable && e.IsPlayerTeam == isPlayerTeam)
                {
                    orb = e;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Avalia e executa todas as sinergias entre a skill recém-conjurada e as entidades vivas no campo!
        /// </summary>
        public SkillReactionOutcome EvaluateSkillCastReactions(
            FFXICombatant caster,
            FFXICombatant primaryTarget,
            string skillId,
            ElementType element,
            int baseSkillDamage,
            bool canDetonateOrbs,
            List<FFXICombatant> allCombatants,
            Action<FFXICombatant, FFXICombatant, int, ElementType, string, StatusEffectType> applyReactionHit)
        {
            var outcome = new SkillReactionOutcome();
            if (caster == null) return outcome;

            // 1. FIELD EMPOWERMENT: conjurador dentro de um GroundField aliado (ex.: Tempestade Soberana)
            if (IsUnitEmpoweredByField(caster, out var field))
            {
                outcome.DamageMultiplier *= field.EmpowerDamageMultiplier;
                outcome.BonusChainTargets += field.EmpowerBonusChains;
                outcome.TriggeredReactions.Add(SkillComboReactionKind.FieldEmpowerment);
                field.ReactionPulseTimer = 1.0f;
                EmitEvent(CombatFieldVisualEventKind.ComboReactionTriggered, field, caster.UnitId, primaryTarget?.UnitId,
                    field.CenterX, field.ElevationY, field.CenterZ,
                    primaryTarget != null ? primaryTarget.PositionX : caster.PositionX,
                    primaryTarget != null ? primaryTarget.ElevationY : caster.ElevationY,
                    primaryTarget != null ? primaryTarget.PositionZ : caster.PositionZ,
                    field.Radius, 0, "⚡ CAMPO AMPLIFICADO (+35% · +2 CHAINS)!", SkillComboReactionKind.FieldEmpowerment);
            }

            // 2. ORB DETONATION (se a skill for detonadora, ex.: Raio Celestial / Finisher) ou ORB RESONANCE
            for (int i = ActiveEntities.Count - 1; i >= 0; i--)
            {
                var e = ActiveEntities[i];
                if (e.IsExpired || e.IsPlayerTeam != caster.IsPlayerTeam) continue;

                if (e.Kind == CombatFieldEntityKind.FloatingOrb && e.Detonatable)
                {
                    bool nearTarget = primaryTarget != null && Distance2D(primaryTarget.PositionX, primaryTarget.PositionZ, e.CenterX, e.CenterZ) <= e.Radius + 2.4f;
                    bool nearCaster = Distance2D(caster.PositionX, caster.PositionZ, e.CenterX, e.CenterZ) <= e.Radius + 8.5f;

                    if (canDetonateOrbs && nearTarget)
                    {
                        int detonateDmg = Math.Max(80, (int)Math.Round(baseSkillDamage * 1.85f));
                        outcome.TriggeredReactions.Add(SkillComboReactionKind.OrbDetonation);
                        outcome.BonusReactionDamage += detonateDmg;

                        if (allCombatants != null)
                        {
                            for (int c = 0; c < allCombatants.Count; c++)
                            {
                                var enemy = allCombatants[c];
                                if (enemy == null || !enemy.IsAlive || enemy.IsPlayerTeam == caster.IsPlayerTeam) continue;
                                if (Distance2D(enemy.PositionX, enemy.PositionZ, e.CenterX, e.CenterZ) <= e.Radius + 2.5f)
                                {
                                    applyReactionHit?.Invoke(caster, enemy, detonateDmg, element, "DETONAÇÃO DE ORBE!", StatusEffectType.Stun);
                                    outcome.AffectedTargetIds.Add(enemy.UnitId);
                                }
                            }
                        }

                        EmitEvent(CombatFieldVisualEventKind.ComboReactionTriggered, e, caster.UnitId, primaryTarget?.UnitId,
                            e.CenterX, e.ElevationY + 1.1f, e.CenterZ,
                            primaryTarget.PositionX, primaryTarget.ElevationY + 0.9f, primaryTarget.PositionZ,
                            e.Radius + 2.5f, detonateDmg, "💥 DETONAÇÃO DE ORBE (1.85× AoE + STUN)!", SkillComboReactionKind.OrbDetonation);

                        // Consome o orbe detonado
                        e.RemainingCharges = 0;
                        e.RemainingSeconds = 0f;
                        EmitEvent(CombatFieldVisualEventKind.FieldExpired, e, caster.UnitId, null, e.CenterX, e.ElevationY, e.CenterZ, e.CenterX, e.ElevationY, e.CenterZ, e.Radius, 0, e.DisplayName);
                        ActiveEntities.RemoveAt(i);
                        continue;
                    }
                    else if (e.TriggersOnNearbyCast && nearCaster && !string.Equals(skillId, e.SourceSkillId, StringComparison.OrdinalIgnoreCase))
                    {
                        // ORB RESONANCE: orbe dispara arco automático no inimigo mais próximo!
                        var closest = FindClosestEnemy(e.CenterX, e.CenterZ, e.Radius + 5.0f, caster.IsPlayerTeam, allCombatants);
                        if (closest != null)
                        {
                            int pulseDmg = Math.Max(45, (int)Math.Round(e.TickDamage * 1.25f));
                            e.RemainingCharges--;
                            e.ReactionPulseTimer = 0.85f;
                            outcome.TriggeredReactions.Add(SkillComboReactionKind.OrbResonance);
                            outcome.BonusReactionDamage += pulseDmg;
                            outcome.AffectedTargetIds.Add(closest.UnitId);
                            applyReactionHit?.Invoke(caster, closest, pulseDmg, e.Element, "RESSONÂNCIA DE ORBE", StatusEffectType.None);
                            EmitEvent(CombatFieldVisualEventKind.ChainArcJump, e, caster.UnitId, closest.UnitId,
                                e.CenterX, e.ElevationY + 1.2f, e.CenterZ,
                                closest.PositionX, closest.ElevationY + 0.95f, closest.PositionZ,
                                1.2f, pulseDmg, "⚡ RESSONÂNCIA DE ORBE!", SkillComboReactionKind.OrbResonance);
                        }
                    }
                }
                else if (e.Kind == CombatFieldEntityKind.ElementalHazard && e.Detonatable && element == ElementType.Fire && e.InflictsStatusOnTick == StatusEffectType.Poison)
                {
                    if (primaryTarget != null && Distance2D(primaryTarget.PositionX, primaryTarget.PositionZ, e.CenterX, e.CenterZ) <= e.Radius + 2.0f)
                    {
                        int ignDmg = Math.Max(70, (int)Math.Round(baseSkillDamage * 1.45f));
                        outcome.TriggeredReactions.Add(SkillComboReactionKind.ToxicIgnition);
                        outcome.BonusReactionDamage += ignDmg;
                        if (allCombatants != null)
                        {
                            for (int c = 0; c < allCombatants.Count; c++)
                            {
                                var enemy = allCombatants[c];
                                if (enemy == null || !enemy.IsAlive || enemy.IsPlayerTeam == caster.IsPlayerTeam) continue;
                                if (Distance2D(enemy.PositionX, enemy.PositionZ, e.CenterX, e.CenterZ) <= e.Radius + 1.5f)
                                {
                                    applyReactionHit?.Invoke(caster, enemy, ignDmg, ElementType.Fire, "IGNIÇÃO TÓXICA!", StatusEffectType.Burn);
                                    outcome.AffectedTargetIds.Add(enemy.UnitId);
                                }
                            }
                        }
                        EmitEvent(CombatFieldVisualEventKind.ComboReactionTriggered, e, caster.UnitId, primaryTarget.UnitId,
                            e.CenterX, e.ElevationY, e.CenterZ, primaryTarget.PositionX, primaryTarget.ElevationY, primaryTarget.PositionZ,
                            e.Radius + 1.5f, ignDmg, "🔥 IGNIÇÃO TÓXICA!", SkillComboReactionKind.ToxicIgnition);
                        e.RemainingSeconds = 0f;
                        ActiveEntities.RemoveAt(i);
                    }
                }
            }

            // 3. CONDUTIVIDADE (Raio em alvo na água ou congelado) & COLAPSO TEMPORAL (alvo em Stop)
            if (primaryTarget != null && primaryTarget.IsAlive)
            {
                if (element == ElementType.Lightning && (primaryTarget.InWater || primaryTarget.HasStatus(StatusEffectType.Slow)))
                {
                    outcome.DamageMultiplier *= 1.30f;
                    outcome.TriggeredReactions.Add(SkillComboReactionKind.ConductiveOverload);
                }
                if (primaryTarget.HasStatus(StatusEffectType.Stop))
                {
                    outcome.DamageMultiplier *= 1.25f;
                    outcome.TriggeredReactions.Add(SkillComboReactionKind.TemporalShatter);
                }
            }

            if (outcome.TriggeredReactions.Count > 0)
                outcome.SummaryLog = string.Join(" + ", outcome.TriggeredReactions);

            return outcome;
        }

        public void EmitSkyStrikeVisual(string attackerId, string targetId, ElementType element, float x, float y, float z, int dmg, string label = "Juízo Celestial")
        {
            PendingVisualEvents.Add(new CombatFieldVisualEvent
            {
                Kind = CombatFieldVisualEventKind.SkyStrikeImpact,
                AttackerUnitId = attackerId,
                TargetUnitId = targetId,
                Element = element,
                FromX = x,
                FromY = y + 16f,
                FromZ = z,
                ToX = x,
                ToY = y,
                ToZ = z,
                DamageAmount = dmg,
                Label = label
            });
            TrimEvents();
        }

        public void EmitChainArcVisual(string attackerId, string targetId, ElementType element, float fromX, float fromY, float fromZ, float toX, float toY, float toZ, int dmg)
        {
            PendingVisualEvents.Add(new CombatFieldVisualEvent
            {
                Kind = CombatFieldVisualEventKind.ChainArcJump,
                AttackerUnitId = attackerId,
                TargetUnitId = targetId,
                Element = element,
                FromX = fromX,
                FromY = fromY,
                FromZ = fromZ,
                ToX = toX,
                ToY = toY,
                ToZ = toZ,
                DamageAmount = dmg
            });
            TrimEvents();
        }

        /// <summary>
        /// Avança duração, atração de vórtice e ticks periódicos de todas as entidades vivas no campo.
        /// </summary>
        public void Tick(
            float dt,
            List<FFXICombatant> combatants,
            Action<FFXICombatant, FFXICombatant, int, ElementType, string, StatusEffectType> applyTickHit)
        {
            if (dt <= 0f || ActiveEntities.Count == 0) return;

            for (int i = ActiveEntities.Count - 1; i >= 0; i--)
            {
                var e = ActiveEntities[i];
                e.RemainingSeconds -= dt;
                if (e.ReactionPulseTimer > 0f) e.ReactionPulseTimer = Math.Max(0f, e.ReactionPulseTimer - dt * 1.8f);

                if (e.IsExpired)
                {
                    EmitEvent(CombatFieldVisualEventKind.FieldExpired, e, e.OwnerUnitId, null, e.CenterX, e.ElevationY, e.CenterZ, e.CenterX, e.ElevationY, e.CenterZ, e.Radius, 0, e.DisplayName);
                    ActiveEntities.RemoveAt(i);
                    continue;
                }

                // Atração suave de Vórtice em inimigos próximos
                if (e.PullStrengthMetersPerSec > 0.01f && combatants != null)
                {
                    for (int c = 0; c < combatants.Count; c++)
                    {
                        var enemy = combatants[c];
                        if (enemy == null || !enemy.IsAlive || enemy.IsPlayerTeam == e.IsPlayerTeam) continue;
                        float dx = e.CenterX - enemy.PositionX;
                        float dz = e.CenterZ - enemy.PositionZ;
                        float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                        if (dist > 0.85f && dist <= e.Radius + 1.5f)
                        {
                            float step = Math.Min(dist - 0.8f, e.PullStrengthMetersPerSec * dt);
                            enemy.PositionX += (dx / dist) * step;
                            enemy.PositionZ += (dz / dist) * step;
                        }
                    }
                }

                e.TickAccumulator += dt;
                if (e.TickAccumulator >= e.TickIntervalSeconds)
                {
                    e.TickAccumulator -= e.TickIntervalSeconds;
                    FFXICombatant owner = combatants?.Find(u => u.UnitId == e.OwnerUnitId);
                    bool hitAny = false;
                    if (combatants != null && e.TickDamage > 0)
                    {
                        for (int c = 0; c < combatants.Count; c++)
                        {
                            var target = combatants[c];
                            if (target == null || !target.IsAlive || target.IsPlayerTeam == e.IsPlayerTeam) continue;
                            if (Distance2D(target.PositionX, target.PositionZ, e.CenterX, e.CenterZ) <= e.Radius)
                            {
                                applyTickHit?.Invoke(owner, target, e.TickDamage, e.Element, e.DisplayName, e.InflictsStatusOnTick);
                                hitAny = true;
                            }
                        }
                    }
                    if (hitAny || e.Kind == CombatFieldEntityKind.GroundField)
                    {
                        EmitEvent(CombatFieldVisualEventKind.FieldPulsed, e, e.OwnerUnitId, null, e.CenterX, e.ElevationY, e.CenterZ, e.CenterX, e.ElevationY, e.CenterZ, e.Radius, e.TickDamage, e.DisplayName);
                    }
                }
            }
        }

        public void ClearAll()
        {
            ActiveEntities.Clear();
            PendingVisualEvents.Clear();
        }

        private void EnforceCap()
        {
            while (ActiveEntities.Count >= MaxActiveFields)
            {
                var oldest = ActiveEntities[0];
                EmitEvent(CombatFieldVisualEventKind.FieldExpired, oldest, oldest.OwnerUnitId, null, oldest.CenterX, oldest.ElevationY, oldest.CenterZ, oldest.CenterX, oldest.ElevationY, oldest.CenterZ, oldest.Radius, 0, oldest.DisplayName);
                ActiveEntities.RemoveAt(0);
            }
        }

        private void EmitEvent(
            CombatFieldVisualEventKind kind,
            CombatFieldEntity entity,
            string attackerId,
            string targetId,
            float fx, float fy, float fz,
            float tx, float ty, float tz,
            float radius,
            int dmg,
            string label,
            SkillComboReactionKind reaction = SkillComboReactionKind.None)
        {
            PendingVisualEvents.Add(new CombatFieldVisualEvent
            {
                Kind = kind,
                EntityId = entity?.EntityId,
                SourceSkillId = entity?.SourceSkillId,
                AttackerUnitId = attackerId,
                TargetUnitId = targetId,
                Element = entity != null ? entity.Element : ElementType.Lightning,
                Reaction = reaction,
                FromX = fx,
                FromY = fy,
                FromZ = fz,
                ToX = tx,
                ToY = ty,
                ToZ = tz,
                Radius = radius,
                DamageAmount = dmg,
                Label = label
            });
            TrimEvents();
        }

        private void TrimEvents()
        {
            if (PendingVisualEvents.Count > 96)
                PendingVisualEvents.RemoveAt(0);
        }

        private static FFXICombatant FindClosestEnemy(float x, float z, float maxDist, bool casterIsPlayerTeam, List<FFXICombatant> combatants)
        {
            if (combatants == null) return null;
            FFXICombatant best = null;
            float bestDist = maxDist;
            for (int i = 0; i < combatants.Count; i++)
            {
                var c = combatants[i];
                if (c == null || !c.IsAlive || c.IsPlayerTeam == casterIsPlayerTeam) continue;
                float d = Distance2D(x, z, c.PositionX, c.PositionZ);
                if (d <= bestDist)
                {
                    bestDist = d;
                    best = c;
                }
            }
            return best;
        }

        private static float Distance2D(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
