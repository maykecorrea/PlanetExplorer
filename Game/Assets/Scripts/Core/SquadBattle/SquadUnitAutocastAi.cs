using System;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Cerebro puro C# de autocast tatico (4 prioridades), score de alvo por funcao e kiting leve (WC3 + SC2).
    /// Deterministico e sem dependencia de UnityEngine para testes EditMode.
    /// </summary>
    public static class SquadUnitAutocastAi
    {
        private const float PriorityInvalid = -10000f;
        private const float TauntScoreOverride = 100000f;

        /// <summary>
        /// Escolhe a melhor habilidade pronta para autocast seguindo a arvore de 4 prioridades:
        /// P1 Sobrevivencia -> P2 Controle/Counter -> P3 Interrupcao/Debuff -> P4 Dano/Buffs.
        /// Para Heal, retorna <paramref name="point"/> = posicao do aliado ferido.
        /// Para BlinkStrike defensivo (HP &lt; 28%), retorna <paramref name="target"/> = null e <paramref name="point"/> = ponto de fuga.
        /// </summary>
        public static bool TryPickAutocast(SquadBattleSim sim, SquadEntity caster, out int slot, out SquadEntity target, out Vec2 point)
        {
            slot = -1;
            target = null;
            point = Vec2.Zero;

            if (sim == null || caster == null || !caster.Alive || caster.Unit == null) return false;
            if (caster.SilenceTimer > 0f || caster.StunTimer > 0f) return false;

            var abs = caster.Unit.UnitAbilities;
            if (abs == null || abs.Length == 0) return false;

            int count = Math.Min(abs.Length, caster.AbilityCooldowns.Length);

            // P1: Sobrevivencia (Heal, Shield, Blink fuga, Stimpack)
            if (TryPickBestInTier(sim, caster, abs, count, 1, out slot, out target, out point)) return true;
            // P2: Controle Tatico / Counter (Reveal, Ensnare, Dispel, ManaBurn)
            if (TryPickBestInTier(sim, caster, abs, count, 2, out slot, out target, out point)) return true;
            // P3: Interrupcao e Debuff (Silence, Stun, ArmorShred, Slow, Taunt)
            if (TryPickBestInTier(sim, caster, abs, count, 3, out slot, out target, out point)) return true;
            // P4: Dano e Buffs (AreaDamage, Rally, Damage, PoisonDoT, BlinkStrike ofensivo, Summon, SiegeToggle, SuicideDetonate)
            if (TryPickBestInTier(sim, caster, abs, count, 4, out slot, out target, out point)) return true;

            return false;
        }

        private static bool TryPickBestInTier(
            SquadBattleSim sim,
            SquadEntity caster,
            SquadAbilityDef[] abs,
            int count,
            int tier,
            out int bestSlot,
            out SquadEntity bestTarget,
            out Vec2 bestPoint)
        {
            bestSlot = -1;
            bestTarget = null;
            bestPoint = Vec2.Zero;
            int bestPriority = int.MinValue;
            float bestUtility = float.MinValue;

            for (int i = 0; i < count; i++)
            {
                var ab = abs[i];
                if (!IsSlotUsable(caster, i, ab)) continue;

                SquadEntity candTarget = null;
                Vec2 candPoint = Vec2.Zero;
                float utility = float.MinValue;
                bool ok = false;

                switch (tier)
                {
                    case 1:
                        ok = EvaluateP1(sim, caster, ab, out candTarget, out candPoint, out utility);
                        break;
                    case 2:
                        ok = EvaluateP2(sim, caster, ab, out candTarget, out candPoint, out utility);
                        break;
                    case 3:
                        ok = EvaluateP3(sim, caster, ab, out candTarget, out candPoint, out utility);
                        break;
                    case 4:
                        ok = EvaluateP4(sim, caster, ab, out candTarget, out candPoint, out utility);
                        break;
                }

                if (!ok) continue;
                if (ab.AutocastPriority > bestPriority || (ab.AutocastPriority == bestPriority && utility > bestUtility))
                {
                    bestPriority = ab.AutocastPriority;
                    bestUtility = utility;
                    bestSlot = i;
                    bestTarget = candTarget;
                    bestPoint = candPoint;
                }
            }

            return bestSlot >= 0;
        }

        private static bool IsSlotUsable(SquadEntity caster, int slot, SquadAbilityDef ab)
        {
            if (ab == null || !ab.AutocastEnabled) return false;
            if (slot < caster.AbilityAutocast.Length && !caster.AbilityAutocast[slot]) return false;
            if (caster.AbilityCooldowns[slot] > 0f) return false;
            if (caster.IsHero && caster.Level < ab.RequiredHeroLevel) return false;
            if (caster.Mana < ab.ManaCost) return false;
            if (caster.Hp01 >= 0.35f && ab.AutocastManaReserve > 0f && caster.Mana - ab.ManaCost < ab.AutocastManaReserve)
                return false;
            return true;
        }

        // ── P1: Sobrevivencia ──────────────────────────────────────────

        private static bool EvaluateP1(SquadBattleSim sim, SquadEntity caster, SquadAbilityDef ab,
            out SquadEntity target, out Vec2 point, out float utility)
        {
            target = null;
            point = Vec2.Zero;
            utility = 0f;

            switch (ab.Kind)
            {
                case SquadAbilityKind.Heal:
                {
                    float range = Math.Max(4f, Math.Max(ab.Range, ab.Radius + 2f));
                    float threshold = ab.AutocastHpThreshold > 0f ? Math.Min(0.95f, ab.AutocastHpThreshold) : 0.65f;
                    // Default do campo e 0.68f; respeita override explicito e mantem corte de urgencia para nao curar cheio.
                    SquadEntity hurt = null;
                    float worst = threshold;
                    foreach (var ally in sim.Entities)
                    {
                        if (!ally.Alive || !ally.IsUnitLike || ally.Faction != caster.Faction) continue;
                        if (ab.TargetTags != SquadUnitTags.None && (ally.Tags & ab.TargetTags) == 0) continue;
                        if (Vec2.Distance(caster.Pos, ally.Pos) > range) continue;
                        if (ally.Hp01 < worst)
                        {
                            worst = ally.Hp01;
                            hurt = ally;
                        }
                    }
                    if (hurt == null) return false;
                    target = hurt;
                    point = hurt.Pos;
                    utility = 120f + (1f - worst) * 100f;
                    return true;
                }

                case SquadAbilityKind.Shield:
                {
                    float range = Math.Max(4f, Math.Max(ab.Range, ab.Radius + 2f));
                    float threshold = ab.AutocastHpThreshold > 0f && Math.Abs(ab.AutocastHpThreshold - 0.68f) > 0.001f
                        ? Math.Min(0.95f, ab.AutocastHpThreshold)
                        : 0.70f;
                    SquadEntity best = null;
                    float worst = threshold;
                    foreach (var ally in sim.Entities)
                    {
                        if (!ally.Alive || !ally.IsUnitLike || ally.Faction != caster.Faction) continue;
                        if (ally.ShieldHp > 1f) continue;
                        if (ab.TargetTags != SquadUnitTags.None && (ally.Tags & ab.TargetTags) == 0) continue;
                        if (Vec2.Distance(caster.Pos, ally.Pos) > range) continue;
                        if (ally.Hp01 < worst)
                        {
                            worst = ally.Hp01;
                            best = ally;
                        }
                    }
                    if (best == null) return false;
                    target = best;
                    point = best.Pos;
                    utility = 100f + (1f - worst) * 80f;
                    return true;
                }

                case SquadAbilityKind.BlinkStrike:
                {
                    if (caster.Hp01 >= 0.28f || caster.EnsnareTimer > 0f) return false;
                    SquadEntity threat = FindNearestVisibleEnemy(sim, caster, 6.0f);
                    if (threat == null) return false;
                    Vec2 away = caster.Pos - threat.Pos;
                    Vec2 dir = away.SqrLength > 1e-5f
                        ? away.Normalized
                        : new Vec2(caster.Faction == SquadFaction.Void ? 1f : -1f, 0f);
                    float dist = Math.Max(4f, Math.Min(10f, ab.Range > 0f ? ab.Range : 7f));
                    point = ClampToGrid(sim, caster.Pos + dir * dist);
                    target = null;
                    utility = 140f + (0.28f - caster.Hp01) * 150f;
                    return true;
                }

                case SquadAbilityKind.Stimpack:
                {
                    if (caster.Hp01 <= 0.55f || caster.StimpackTimer > 0f) return false;
                    float combatRange = Math.Max(sim.AttackRangeOf(caster) + 2f, 8f);
                    SquadEntity foe = FindNearestVisibleEnemy(sim, caster, combatRange);
                    if (foe == null) return false;
                    target = caster;
                    point = caster.Pos;
                    utility = 90f + caster.Hp01 * 20f;
                    return true;
                }

                default:
                    return false;
            }
        }

        // ── P2: Controle Tatico / Counter ──────────────────────────────

        private static bool EvaluateP2(SquadBattleSim sim, SquadEntity caster, SquadAbilityDef ab,
            out SquadEntity target, out Vec2 point, out float utility)
        {
            target = null;
            point = Vec2.Zero;
            utility = 0f;
            float castRange = ab.Range > 0f ? ab.Range : Math.Max(5f, sim.AttackRangeOf(caster));

            switch (ab.Kind)
            {
                case SquadAbilityKind.Reveal:
                {
                    float scanRange = Math.Max(10f, castRange + 4f);
                    SquadEntity best = null;
                    float bestDist = scanRange;
                    foreach (var e in sim.Entities)
                    {
                        if (!e.Alive || !e.IsUnitLike || !SquadBattleSim.AreEnemies(caster.Faction, e.Faction)) continue;
                        bool isCloaker = e.Unit != null && (e.Unit.StartsCloaked || (e.Unit.Tags & SquadUnitTags.Cloaked) != 0 || (e.Tags & SquadUnitTags.Cloaked) != 0);
                        if (!isCloaker) continue;
                        if (e.RevealedTimer > 0f || sim.IsDetectedBy(caster.Faction, e)) continue;
                        if (sim.FogEnabled && sim.Grid != null && !sim.IsTileVisible(caster.Faction, sim.Grid.TileX(e.Pos.X), sim.Grid.TileZ(e.Pos.Z)))
                            continue;
                        // Nao trapaceia neblina nem camuflagem: so reage a ameaca furtiva visivel (quebra de cloak ou dano recente)
                        bool visibleThreat = sim.IsVisibleTo(caster.Faction, e)
                            || e.CloakDelayTimer > 0f
                            || e.LastDamagedAt >= sim.Time - 2.5f;
                        if (!visibleThreat) continue;
                        float d = sim.DistanceEdge(caster, e);
                        if (d <= bestDist)
                        {
                            bestDist = d;
                            best = e;
                        }
                    }
                    if (best == null) return false;
                    target = best;
                    point = best.Pos;
                    utility = 130f + Math.Max(0f, 15f - bestDist);
                    return true;
                }

                case SquadAbilityKind.GravityPull:
                {
                    SquadEntity best = null;
                    float bestScore = PriorityInvalid;
                    foreach (var e in sim.Entities)
                    {
                        if (!IsEnemySpellCandidate(sim, caster, ab, e, castRange, checkMagicImmune: true)) continue;
                        if (e.EffectiveAltitudeLayer != SquadAltitudeLayer.Cosmic || e.GravityPulledTimer > 0.1f) continue;
                        float sc = ScoreTargetForRole(caster, e);
                        if ((e.Tags & SquadUnitTags.Massive) != 0) sc += 50f;
                        if (sc > bestScore) { bestScore = sc; best = e; }
                    }
                    if (best == null) return false;
                    target = best;
                    point = best.Pos;
                    utility = 128f + Math.Max(0f, bestScore * 0.12f);
                    return true;
                }

                case SquadAbilityKind.Ensnare:
                {
                    SquadEntity best = null;
                    float bestScore = PriorityInvalid;
                    foreach (var e in sim.Entities)
                    {
                        if (!IsEnemySpellCandidate(sim, caster, ab, e, castRange, checkMagicImmune: true)) continue;
                        if (!CanHitDomain(caster, e)) continue;
                        // Cosmic e imune a Ensnare ate receber GravityPull (EffectiveAltitudeLayer vira Air).
                        if (e.EffectiveAltitudeLayer != SquadAltitudeLayer.Air || e.EnsnareTimer > 0.2f) continue;
                        float sc = ScoreTargetForRole(caster, e);
                        if (sc > bestScore) { bestScore = sc; best = e; }
                    }
                    if (best == null) return false;
                    target = best;
                    point = best.Pos;
                    utility = 120f + bestScore * 0.1f;
                    return true;
                }

                case SquadAbilityKind.Dispel:
                {
                    SquadEntity best = null;
                    float bestVal = 0f;
                    foreach (var e in sim.Entities)
                    {
                        if (!e.Alive || !e.IsUnitLike) continue;
                        float d = sim.DistanceEdge(caster, e);
                        if (d > castRange + 0.5f) continue;

                        if (SquadBattleSim.AreEnemies(caster.Faction, e.Faction))
                        {
                            if (!sim.IsVisibleTo(caster.Faction, e)) continue;
                            float val = 0f;
                            if (e.IsSummoned || (e.Tags & SquadUnitTags.Summoned) != 0) val += 100f;
                            if (e.ShieldHp > 1f) val += 65f;
                            if (e.RallyBuffTimer > 0.5f) val += 45f;
                            if (e.StimpackTimer > 0.5f) val += 45f;
                            if (val > bestVal) { bestVal = val; best = e; }
                        }
                        else if (e.Faction == caster.Faction)
                        {
                            float val = 0f;
                            if (e.StunTimer > 0.3f) val += 75f;
                            if (e.SilenceTimer > 0.3f) val += 60f;
                            if (e.EnsnareTimer > 0.3f) val += 55f;
                            if (e.TauntTimer > 0.3f) val += 50f;
                            if (e.GravityPulledTimer > 0.3f) val += 45f;
                            if (e.PoisonTimer > 0.5f) val += 40f;
                            if (e.ArmorShredTimer > 0.5f) val += 35f;
                            if (e.SlowTimer > 0.5f) val += 30f;
                            if (val > bestVal) { bestVal = val; best = e; }
                        }
                    }
                    if (best == null || bestVal <= 0f) return false;
                    target = best;
                    point = best.Pos;
                    utility = 100f + bestVal;
                    return true;
                }

                case SquadAbilityKind.ManaBurn:
                {
                    SquadEntity best = null;
                    float bestVal = 0f;
                    foreach (var e in sim.Entities)
                    {
                        if (!IsEnemySpellCandidate(sim, caster, ab, e, castRange, checkMagicImmune: true)) continue;
                        if (e.MaxMana <= 0f || e.Mana <= 40f) continue;
                        float val = e.Mana;
                        if ((e.Tags & SquadUnitTags.Psionic) != 0) val += 60f;
                        if (e.IsHero) val += 50f;
                        if (e.Unit != null && (e.Unit.Role == SquadUnitRole.Caster || e.Unit.HealPower > 0)) val += 40f;
                        if (val > bestVal) { bestVal = val; best = e; }
                    }
                    if (best == null) return false;
                    target = best;
                    point = best.Pos;
                    utility = 95f + Math.Min(100f, bestVal * 0.4f);
                    return true;
                }

                default:
                    return false;
            }
        }

        // ── P3: Interrupcao e Debuff ───────────────────────────────────

        private static bool EvaluateP3(SquadBattleSim sim, SquadEntity caster, SquadAbilityDef ab,
            out SquadEntity target, out Vec2 point, out float utility)
        {
            target = null;
            point = Vec2.Zero;
            utility = 0f;
            float castRange = ab.Range > 0f ? ab.Range : Math.Max(4.5f, sim.AttackRangeOf(caster));

            switch (ab.Kind)
            {
                case SquadAbilityKind.Silence:
                {
                    SquadEntity best = null;
                    float bestVal = 0f;
                    foreach (var e in sim.Entities)
                    {
                        if (!IsEnemySpellCandidate(sim, caster, ab, e, castRange, checkMagicImmune: true)) continue;
                        if (e.SilenceTimer > 0.5f) continue;
                        bool isCasterLike = e.IsHero
                            || (e.Unit != null && (e.Unit.Role == SquadUnitRole.Caster
                                || e.Unit.HealPower > 0
                                || (e.Unit.UnitAbilities != null && e.Unit.UnitAbilities.Length > 0)));
                        if (!isCasterLike) continue;
                        float val = 50f;
                        if (e.IsHero) val += 45f;
                        if (e.Unit != null && e.Unit.HealPower > 0) val += 35f;
                        if (e.Unit != null && e.Unit.Role == SquadUnitRole.Caster) val += 25f;
                        if (val > bestVal) { bestVal = val; best = e; }
                    }
                    if (best == null) return false;
                    target = best;
                    point = best.Pos;
                    utility = 80f + bestVal * 0.5f;
                    return true;
                }

                case SquadAbilityKind.Stun:
                {
                    SquadEntity best = null;
                    float bestVal = float.MinValue;
                    foreach (var e in sim.Entities)
                    {
                        if (!IsEnemySpellCandidate(sim, caster, ab, e, castRange, checkMagicImmune: true)) continue;
                        if (e.StunTimer > 0.5f) continue;
                        float val = ScoreTargetForRole(caster, e) * 0.25f;
                        if (e.IsHero) val += 60f;
                        if (e.Unit != null && e.Unit.HealPower > 0) val += 50f;
                        if (e.Unit != null && (e.Unit.Role == SquadUnitRole.Caster || e.Unit.Role == SquadUnitRole.Siege)) val += 35f;
                        if (val > bestVal) { bestVal = val; best = e; }
                    }
                    if (best == null) return false;
                    target = best;
                    point = best.Pos;
                    utility = 75f + Math.Max(0f, bestVal * 0.4f);
                    return true;
                }

                case SquadAbilityKind.ArmorShred:
                {
                    SquadEntity best = null;
                    float bestVal = 0f;
                    foreach (var e in sim.Entities)
                    {
                        if (!IsEnemySpellCandidate(sim, caster, ab, e, castRange, checkMagicImmune: true, allowBuildings: true)) continue;
                        if (e.ArmorShredTimer > 0.5f) continue;
                        SquadArmorType arm = e.IsBuilding ? SquadArmorType.Fortified : (e.Unit != null ? e.Unit.ArmorType : SquadArmorType.Medium);
                        bool tough = arm == SquadArmorType.Heavy
                            || arm == SquadArmorType.Fortified
                            || (e.Tags & (SquadUnitTags.ArmoredTag | SquadUnitTags.Massive)) != 0
                            || e.EffectiveArmor >= 3f;
                        if (!tough) continue;
                        float val = 40f + Math.Max(0f, e.EffectiveArmor) * 8f + (e.MaxHp * 0.02f);
                        if (val > bestVal) { bestVal = val; best = e; }
                    }
                    if (best == null) return false;
                    target = best;
                    point = best.Pos;
                    utility = 70f + Math.Min(60f, bestVal * 0.5f);
                    return true;
                }

                case SquadAbilityKind.Slow:
                {
                    SquadEntity best = null;
                    float bestScore = float.MinValue;
                    foreach (var e in sim.Entities)
                    {
                        if (!IsEnemySpellCandidate(sim, caster, ab, e, castRange, checkMagicImmune: true)) continue;
                        if (e.SlowTimer > 0.5f || e.Unit == null) continue;
                        if (!CanHitDomain(caster, e)) continue;
                        float d = sim.DistanceEdge(caster, e);
                        float sc = Math.Max(0f, castRange - d) * 3f;
                        if (!e.Unit.IsRanged) sc += 18f;
                        if (d < 6.0f && !e.Unit.IsRanged) sc += (6.0f - d) * 4f;
                        if (e.IsHero) sc += 20f;
                        sc += Math.Max(0f, ScoreTargetForRole(caster, e) * 0.1f);
                        if (sc > bestScore)
                        {
                            bestScore = sc;
                            best = e;
                        }
                    }
                    if (best == null) return false;
                    target = best;
                    point = best.Pos;
                    utility = 65f + Math.Min(35f, Math.Max(0f, bestScore * 0.5f));
                    return true;
                }

                case SquadAbilityKind.Taunt:
                {
                    if (caster.Hp01 <= 0.25f) return false;
                    int nonHeroicEnemies = 0;
                    int notTargetingMe = 0;
                    foreach (var e in sim.Entities)
                    {
                        if (!e.Alive || !e.IsUnitLike || !SquadBattleSim.AreEnemies(caster.Faction, e.Faction)) continue;
                        if (!sim.IsVisibleTo(caster.Faction, e)) continue;
                        if ((e.Tags & SquadUnitTags.Heroic) != 0 || e.IsHero) continue;
                        if (sim.DistanceEdge(caster, e) > 6.5f) continue;
                        nonHeroicEnemies++;
                        if (e.TargetId != caster.Id) notTargetingMe++;
                    }
                    if (nonHeroicEnemies <= 0 || (notTargetingMe == 0 && nonHeroicEnemies < 2)) return false;
                    target = caster;
                    point = caster.Pos;
                    utility = 72f + notTargetingMe * 12f;
                    return true;
                }

                default:
                    return false;
            }
        }

        // ── P4: Dano e Buffs ───────────────────────────────────────────

        private static bool EvaluateP4(SquadBattleSim sim, SquadEntity caster, SquadAbilityDef ab,
            out SquadEntity target, out Vec2 point, out float utility)
        {
            target = null;
            point = Vec2.Zero;
            utility = 0f;
            float castRange = ab.Range > 0f ? ab.Range : Math.Max(4.5f, sim.AttackRangeOf(caster));

            switch (ab.Kind)
            {
                case SquadAbilityKind.AreaDamage:
                {
                    int minEnemies = Math.Max(1, ab.AutocastMinEnemies);
                    float blastRad = Math.Max(2f, ab.Radius);
                    Vec2 bestCenter = Vec2.Zero;
                    SquadEntity bestAnchor = null;
                    int bestCount = 0;

                    foreach (var anchor in sim.Entities)
                    {
                        if (!IsEnemySpellCandidate(sim, caster, ab, anchor, castRange, checkMagicImmune: false, allowBuildings: true))
                            continue;
                        if (!CanHitDomain(caster, anchor)) continue;
                        int hits = 0;
                        foreach (var other in sim.Entities)
                        {
                            if (!other.Alive || other.IsResource || other.IsMagicImmune || !SquadBattleSim.AreEnemies(caster.Faction, other.Faction))
                                continue;
                            if (!sim.IsVisibleTo(caster.Faction, other) || !CanHitDomain(caster, other)) continue;
                            if (ab.TargetTags != SquadUnitTags.None && (other.Tags & ab.TargetTags) == 0) continue;
                            if (Vec2.Distance(other.Pos, anchor.Pos) <= blastRad + other.Radius) hits++;
                        }
                        if (hits > bestCount)
                        {
                            bestCount = hits;
                            bestAnchor = anchor;
                            bestCenter = anchor.Pos;
                        }
                    }

                    if (bestAnchor == null || bestCount < minEnemies) return false;
                    target = bestAnchor;
                    point = bestCenter;
                    utility = 60f + bestCount * 15f;
                    return true;
                }

                case SquadAbilityKind.Rally:
                {
                    float rallyRad = Math.Max(4f, ab.Radius + 2f);
                    int alliesInCombat = 0;
                    foreach (var ally in sim.Entities)
                    {
                        if (!ally.Alive || !ally.IsUnitLike || ally.Faction != caster.Faction) continue;
                        if (Vec2.Distance(caster.Pos, ally.Pos) > rallyRad) continue;
                        bool inCombat = ally.TargetId != 0
                            || ally.LastDamagedAt >= sim.Time - 4f
                            || FindNearestVisibleEnemy(sim, ally, 10f) != null;
                        if (inCombat) alliesInCombat++;
                    }
                    if (alliesInCombat < 3) return false;
                    target = null;
                    point = caster.Pos;
                    utility = 55f + alliesInCombat * 8f;
                    return true;
                }

                case SquadAbilityKind.Damage:
                case SquadAbilityKind.PoisonDoT:
                {
                    SquadEntity best = null;
                    float bestScore = PriorityInvalid;
                    foreach (var e in sim.Entities)
                    {
                        if (!IsEnemySpellCandidate(sim, caster, ab, e, castRange, checkMagicImmune: true, allowBuildings: ab.Kind == SquadAbilityKind.Damage))
                            continue;
                        if (ab.Kind == SquadAbilityKind.PoisonDoT && e.PoisonTimer > 0.5f) continue;
                        float sc = ScoreTargetForRole(caster, e);
                        if (ab.Kind == SquadAbilityKind.PoisonDoT && (e.Tags & SquadUnitTags.Biological) != 0) sc += 20f;
                        if (sc > bestScore) { bestScore = sc; best = e; }
                    }
                    if (best == null) return false;
                    target = best;
                    point = best.Pos;
                    utility = 50f + Math.Max(0f, bestScore * 0.1f);
                    return true;
                }

                case SquadAbilityKind.BlinkStrike:
                {
                    if (caster.EnsnareTimer > 0f || caster.Hp01 < 0.35f) return false;
                    float blinkRange = ab.Range > 0f ? ab.Range : 8f;
                    SquadEntity best = null;
                    float bestScore = PriorityInvalid;
                    foreach (var e in sim.Entities)
                    {
                        if (!IsEnemySpellCandidate(sim, caster, ab, e, blinkRange, checkMagicImmune: true)) continue;
                        float sc = ScoreTargetForRole(caster, e);
                        if (e.Unit != null && (e.Unit.HealPower > 0 || e.Unit.Role == SquadUnitRole.Caster || e.Unit.Role == SquadUnitRole.Siege))
                            sc += 35f;
                        if (sc > bestScore) { bestScore = sc; best = e; }
                    }
                    if (best == null) return false;
                    target = best;
                    point = best.Pos;
                    utility = 58f + Math.Max(0f, bestScore * 0.1f);
                    return true;
                }

                case SquadAbilityKind.Summon:
                {
                    float engageRange = Math.Max(sim.AttackRangeOf(caster) + 4f, 12f);
                    SquadEntity foe = FindNearestVisibleEnemy(sim, caster, engageRange);
                    if (foe == null) return false;
                    target = null;
                    point = caster.Pos;
                    utility = 54f;
                    return true;
                }

                case SquadAbilityKind.SiegeToggle:
                {
                    float baseRange = caster.Unit.AttackRange;
                    const float deploySafeRadius = 5.5f;
                    const float undeployThreatRadius = 2.8f;
                    const float emergencyThreatRadius = 2.0f;
                    if (!caster.SiegeModeActive)
                    {
                        if (caster.Order.Type == SquadOrderType.Move) return false;
                        SquadEntity deployDanger = FindNearestVisibleEnemy(sim, caster, deploySafeRadius, requireAttackerDomain: true);
                        SquadEntity siegeTarget = FindNearestVisibleEnemy(sim, caster, baseRange + 2.0f, requireDomain: true);
                        if (siegeTarget != null && deployDanger == null)
                        {
                            target = null;
                            point = caster.Pos;
                            utility = 45f;
                            return true;
                        }
                    }
                    else
                    {
                        SquadEntity emergencyThreat = FindNearestVisibleEnemy(sim, caster, emergencyThreatRadius, requireAttackerDomain: true);
                        if (emergencyThreat == null && !sim.IsSiegeDeployed(caster)) return false;
                        SquadEntity closeThreat = FindNearestVisibleEnemy(sim, caster, undeployThreatRadius, requireAttackerDomain: true);
                        bool noTargetInBand = FindNearestVisibleEnemy(sim, caster, baseRange + 6.0f, requireDomain: true) == null;
                        if (closeThreat != null || noTargetInBand)
                        {
                            target = null;
                            point = caster.Pos;
                            utility = 48f;
                            return true;
                        }
                    }
                    return false;
                }

                case SquadAbilityKind.SuicideDetonate:
                {
                    float triggerDist = ab.Range > 0f ? Math.Min(2.0f, ab.Range) : 1.6f;
                    float blastRad = Math.Max(2f, ab.Radius);
                    int minEnemies = Math.Max(1, ab.AutocastMinEnemies);
                    SquadEntity close = FindNearestVisibleEnemy(sim, caster, triggerDist, requireDomain: true);
                    if (close == null) return false;
                    int hits = 0;
                    foreach (var other in sim.Entities)
                    {
                        if (!other.Alive || other.IsResource || !SquadBattleSim.AreEnemies(caster.Faction, other.Faction)) continue;
                        if (!sim.IsVisibleTo(caster.Faction, other) || !CanHitDomain(caster, other)) continue;
                        if (ab.TargetTags != SquadUnitTags.None && (other.Tags & ab.TargetTags) == 0) continue;
                        if (Vec2.Distance(caster.Pos, other.Pos) <= blastRad + other.Radius) hits++;
                    }
                    if (hits < minEnemies) return false;
                    target = close;
                    point = caster.Pos;
                    utility = 85f + hits * 10f;
                    return true;
                }

                default:
                    return false;
            }
        }

        // ── Score de Alvo por Funcao ───────────────────────────────────

        /// <summary>
        /// Pontua um candidato inimigo para o atacante (maior score = melhor alvo).
        /// Respeita CanTargetAir/CanTargetGround (com Ensnare), Taunt, matriz WC3, bonus SC2 e papel tatico.
        /// </summary>
        public static float ScoreTargetForRole(SquadEntity attacker, SquadEntity candidate)
        {
            if (attacker == null || candidate == null || !candidate.Alive || candidate.IsResource)
                return PriorityInvalid;

            if (!CanHitDomain(attacker, candidate))
                return PriorityInvalid;

            SquadAltitudeLayer candidateLayer = candidate.EffectiveAltitudeLayer;
            bool targetAir = candidateLayer == SquadAltitudeLayer.Air;
            bool targetCosmic = candidateLayer == SquadAltitudeLayer.Cosmic;

            if (attacker.TauntTimer > 0f && attacker.TauntTargetId == candidate.Id && !attacker.IsHero && (attacker.Tags & SquadUnitTags.Heroic) == 0)
                return TauntScoreOverride;

            float score = 100f;
            float dist = Math.Max(0f, Vec2.Distance(attacker.Pos, candidate.Pos) - attacker.Radius - candidate.Radius);
            score -= dist * 3f;

            if (candidate.TargetId == attacker.Id) score += 18f;
            score += (1f - candidate.Hp01) * 14f;

            bool isAssassin = attacker.Unit != null && (
                attacker.Unit.StartsCloaked
                || (attacker.Tags & SquadUnitTags.Cloaked) != 0
                || HasAbilityKind(attacker.Unit, SquadAbilityKind.BlinkStrike)
                || HasAbilityKind(attacker.Unit, SquadAbilityKind.ManaBurn)
                || (attacker.Unit.Role == SquadUnitRole.Elite && !attacker.Unit.IsRanged));

            bool isSiege = attacker.Unit != null && (
                attacker.Unit.Role == SquadUnitRole.Siege
                || attacker.Unit.AttackType == SquadAttackType.Siege);

            SquadAltitudeLayer attackerLayers = attacker.EffectiveTargetLayers;
            bool isAntiOrbital = (attackerLayers & SquadAltitudeLayer.Cosmic) != 0
                && (attacker.Unit == null || attacker.Unit.ResolveAltitudeLayer() != SquadAltitudeLayer.Cosmic || HasAbilityKind(attacker.Unit, SquadAbilityKind.GravityPull));
            bool isDedicatedAntiAir = (attackerLayers & SquadAltitudeLayer.Ground) == 0
                && (attackerLayers & (SquadAltitudeLayer.Air | SquadAltitudeLayer.Cosmic)) != 0;

            bool isAntiAir = attacker.Unit != null && (
                attacker.Unit.AttackType == SquadAttackType.Pierce
                || !attacker.Unit.CanTargetGround
                || isDedicatedAntiAir
                || HasAbilityKind(attacker.Unit, SquadAbilityKind.Ensnare));

            if (candidate.IsBuilding)
            {
                if (isSiege)
                {
                    score += 35f;
                    if (candidate.Building != null && candidate.Building.AttackDamage > 0) score += 15f;
                }
                else
                {
                    bool armed = candidate.Building != null && candidate.Building.AttackDamage > 0;
                    bool isMain = candidate.Building != null && candidate.Building.IsMain;
                    score -= armed ? 20f : (isMain ? 35f : 50f);
                }
            }
            else if (candidate.IsWorker)
            {
                score += isAssassin ? 30f : -10f;
            }

            if (isAssassin && candidate.Unit != null)
            {
                if (candidate.Unit.HealPower > 0) score += 55f;
                else if (candidate.Unit.Role == SquadUnitRole.Caster) score += 45f;
                else if (candidate.Unit.Role == SquadUnitRole.Siege) score += 40f;
            }

            if (isAntiAir && targetAir) score += 45f;
            if (isAntiOrbital && targetCosmic)
            {
                score += isDedicatedAntiAir ? 55f : 40f;
                if ((candidate.Tags & SquadUnitTags.Massive) != 0) score += 25f;
            }
            if (isSiege && (targetAir || targetCosmic)) score -= 60f;
            if (isSiege && !candidate.IsBuilding && candidate.Unit != null && candidate.Unit.ArmorType == SquadArmorType.Fortified)
                score += 40f;

            SquadAttackType atkType = attacker.Building != null
                ? attacker.Building.AttackType
                : (attacker.Unit != null ? attacker.Unit.AttackType : SquadAttackType.Normal);
            SquadArmorType armType = candidate.IsBuilding
                ? SquadArmorType.Fortified
                : (candidate.Unit != null ? candidate.Unit.ArmorType : SquadArmorType.Medium);

            if (atkType == SquadAttackType.Magic && candidate.IsMagicImmune)
                score -= 500f;

            float mult = SquadCombatRules.TypeMultiplier(atkType, armType);
            score += (mult - 1f) * 30f;

            if (attacker.Unit != null)
            {
                if (attacker.Unit.BonusDamageAmount > 0 && attacker.Unit.BonusVsTags != SquadUnitTags.None
                    && (candidate.Tags & attacker.Unit.BonusVsTags) != 0)
                {
                    score += 25f + Math.Min(25f, attacker.Unit.BonusDamageAmount * 0.8f);
                }
                if (attacker.Unit.PreferredTargetTags != SquadUnitTags.None
                    && (candidate.Tags & attacker.Unit.PreferredTargetTags) != 0)
                {
                    score += 30f;
                }
            }

            return score;
        }

        // ── Kiting Leve ────────────────────────────────────────────────

        /// <summary>
        /// Indica se uma unidade ranged fragil (Light/Unarmored) deve recuar enquanto o ataque esta em recarga
        /// quando uma ameaca corpo a corpo se aproxima a menos de 2,8m.
        /// </summary>
        public static bool ShouldKite(SquadEntity u, SquadEntity nearestThreat, out Vec2 retreatDir)
        {
            retreatDir = Vec2.Zero;
            if (u == null || nearestThreat == null || !u.Alive || !nearestThreat.Alive || u.Unit == null)
                return false;
            if (!u.Unit.IsRanged || u.IsWorker || u.IsBuilding || u.SiegeModeActive || u.EnsnareTimer > 0f || u.StunTimer > 0f)
                return false;
            if (u.AttackTimer <= 0.15f)
                return false;

            bool fragile = u.Unit.ArmorType == SquadArmorType.Light
                || u.Unit.ArmorType == SquadArmorType.Unarmored
                || (u.Tags & SquadUnitTags.LightTag) != 0;
            if (!fragile) return false;

            if (nearestThreat.Unit == null || nearestThreat.Unit.IsRanged) return false;
            if (!CanHitDomain(nearestThreat, u)) return false;
            float distEdge = Math.Max(0f, Vec2.Distance(u.Pos, nearestThreat.Pos) - u.Radius - nearestThreat.Radius);
            if (distEdge >= 2.8f) return false;

            Vec2 away = u.Pos - nearestThreat.Pos;
            if (away.SqrLength < 1e-5f)
                away = new Vec2(u.Faction == SquadFaction.Void ? 1f : -1f, 0f);
            retreatDir = away.Normalized;
            return true;
        }

        // ── Helpers Internos ───────────────────────────────────────────

        private static bool IsEnemySpellCandidate(
            SquadBattleSim sim,
            SquadEntity caster,
            SquadAbilityDef ab,
            SquadEntity candidate,
            float maxRange,
            bool checkMagicImmune,
            bool allowBuildings = false)
        {
            if (candidate == null || !candidate.Alive || candidate.IsResource) return false;
            if (!allowBuildings && !candidate.IsUnitLike) return false;
            if (!SquadBattleSim.AreEnemies(caster.Faction, candidate.Faction)) return false;
            if (!sim.IsVisibleTo(caster.Faction, candidate)) return false;
            if (checkMagicImmune && candidate.IsMagicImmune) return false;
            if (ab.TargetTags != SquadUnitTags.None && (candidate.Tags & ab.TargetTags) == 0) return false;
            return sim.DistanceEdge(caster, candidate) <= maxRange + 0.5f;
        }

        public static bool CanHitDomain(SquadEntity attacker, SquadEntity candidate)
        {
            if (attacker == null || candidate == null) return false;
            return (attacker.EffectiveTargetLayers & candidate.EffectiveAltitudeLayer) != 0;
        }

        private static SquadEntity FindNearestVisibleEnemy(
            SquadBattleSim sim,
            SquadEntity caster,
            float maxEdgeDist,
            bool requireDomain = false,
            bool requireAttackerDomain = false)
        {
            SquadEntity best = null;
            float bestDist = maxEdgeDist;
            foreach (var e in sim.Entities)
            {
                if (!e.Alive || e.IsResource || !SquadBattleSim.AreEnemies(caster.Faction, e.Faction)) continue;
                if (!sim.IsVisibleTo(caster.Faction, e)) continue;
                if (requireDomain && !CanHitDomain(caster, e)) continue;
                if (requireAttackerDomain && ((e.IsBuilding && (e.Building == null || e.Building.AttackDamage <= 0)) || !CanHitDomain(e, caster))) continue;
                float d = sim.DistanceEdge(caster, e);
                if (d <= bestDist)
                {
                    bestDist = d;
                    best = e;
                }
            }
            return best;
        }

        private static bool HasAbilityKind(SquadUnitDef def, SquadAbilityKind kind)
        {
            if (def == null || def.UnitAbilities == null) return false;
            for (int i = 0; i < def.UnitAbilities.Length; i++)
            {
                var a = def.UnitAbilities[i];
                if (a != null && a.Kind == kind) return true;
            }
            return false;
        }

        private static Vec2 ClampToGrid(SquadBattleSim sim, Vec2 pos)
        {
            if (sim.Grid == null) return pos;
            float pad = SquadGrid.TileSize * 1.5f;
            return new Vec2(
                Math.Max(pad, Math.Min(sim.Grid.WorldWidth - pad, pos.X)),
                Math.Max(pad, Math.Min(sim.Grid.WorldHeight - pad, pos.Z)));
        }
    }
}
