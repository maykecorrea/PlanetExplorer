using System;
using System.Collections.Generic;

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
        private const int MaxAoeCandidates = 16;

        [ThreadStatic] private static SquadEntity[] s_aoeAnchors;
        [ThreadStatic] private static float[] s_aoeAnchorDists;
        [ThreadStatic] private static int[] s_aoeAnchorIds;
        [ThreadStatic] private static List<SquadEntity> s_aoeNearby;
        [ThreadStatic] private static Dictionary<long, int> s_aoeBucketHead;
        [ThreadStatic] private static List<int> s_aoeBucketNext;

        /// <summary>
        /// Escolhe a melhor habilidade pronta para autocast respeitando <see cref="SquadAbilityDef.AutocastPriority"/>
        /// entre todas as 4 faixas taticas (desempate: P1 Sobrevivencia -&gt; P2 Controle/Counter -&gt; P3 Interrupcao/Debuff -&gt; P4 Dano/Buffs, depois maior utilidade).
        /// Para Heal, retorna <paramref name="point"/> = posicao do aliado ferido.
        /// Para BlinkStrike defensivo (HP &lt; 28%), retorna <paramref name="target"/> = null e <paramref name="point"/> = ponto de fuga caminhavel.
        /// </summary>
        public static bool TryPickAutocast(SquadBattleSim sim, SquadEntity caster, out int slot, out SquadEntity target, out Vec2 point)
        {
            slot = -1;
            target = null;
            point = Vec2.Zero;

            if (sim == null || caster == null || !caster.Alive || caster.Unit == null) return false;
            if (caster.SilenceTimer > 0f || caster.StunTimer > 0f) return false;

            var abs = caster.Unit.UnitAbilities;
            if (abs == null || abs.Length == 0 || caster.AbilityCooldowns == null) return false;

            int count = Math.Min(abs.Length, caster.AbilityCooldowns.Length);
            int bestPriority = int.MinValue;
            int bestTier = int.MaxValue;
            float bestUtility = float.MinValue;

            for (int i = 0; i < count; i++)
            {
                var ab = abs[i];
                if (!IsSlotUsable(caster, i, ab)) continue;

                SquadEntity candTarget = null;
                Vec2 candPoint = Vec2.Zero;
                float utility = float.MinValue;
                int matchedTier = 0;

                for (int tier = 1; tier <= 4; tier++)
                {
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

                    if (ok)
                    {
                        matchedTier = tier;
                        break;
                    }
                }

                if (matchedTier == 0) continue;
                if (IsBetterAutocast(ab.AutocastPriority, matchedTier, utility, bestPriority, bestTier, bestUtility))
                {
                    bestPriority = ab.AutocastPriority;
                    bestTier = matchedTier;
                    bestUtility = utility;
                    slot = i;
                    target = candTarget;
                    point = candPoint;
                }
            }

            return slot >= 0;
        }

        private static bool IsBetterAutocast(
            int priority, int tier, float utility,
            int bestPriority, int bestTier, float bestUtility)
        {
            if (priority != bestPriority) return priority > bestPriority;
            if (tier != bestTier) return tier < bestTier;
            return utility > bestUtility;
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
                    // Respeita override explicito e mantem corte de urgencia para nao curar cheio.
                    SquadEntity hurt = null;
                    float worst = threshold;
                    foreach (var ally in sim.Entities)
                    {
                        if (!ally.Alive || !ally.IsUnitLike || ally.Faction != caster.Faction) continue;
                        if (ab.TargetTags != SquadUnitTags.None && (ally.Tags & ab.TargetTags) == 0) continue;
                        if (sim.DistanceEdge(caster, ally) > range) continue;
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
                    float threshold = ab.AutocastHpThreshold > 0f ? Math.Min(0.95f, ab.AutocastHpThreshold) : 0.70f;
                    SquadEntity best = null;
                    float worst = threshold;
                    foreach (var ally in sim.Entities)
                    {
                        if (!ally.Alive || !ally.IsUnitLike || ally.Faction != caster.Faction) continue;
                        if (ally.ShieldHp > 1f) continue;
                        if (ab.TargetTags != SquadUnitTags.None && (ally.Tags & ab.TargetTags) == 0) continue;
                        if (sim.DistanceEdge(caster, ally) > range) continue;
                        if (ally.Hp01 >= worst) continue;
                        if (!IsEntityInActiveCombat(sim, ally, 10f)) continue;
                        worst = ally.Hp01;
                        best = ally;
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
                    float dist = ab.Range > 0f ? Math.Max(1.5f, Math.Min(10f, ab.Range)) : 7f;
                    if (!TryPickEscapeBlinkPoint(sim, caster, threat, dir, dist, out point))
                        return false;
                    target = null;
                    utility = 140f + (0.28f - caster.Hp01) * 150f;
                    return true;
                }

                default:
                    return false;
            }
        }

        // ── P2: Controle Tatico / Counter (e Stimpack abaixo dos counters criticos) ──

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
                        if (IsPassiveNeutralCreep(caster, e)) continue;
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
                        // GravityPull puxa alvos Cosmic para Air; por isso nao exige CanHitDomain previo.
                        if (!IsEnemySpellCandidate(sim, caster, ab, e, castRange, checkMagicImmune: true, allowBuildings: false, checkDomain: false)) continue;
                        if (e.EffectiveAltitudeLayer != SquadAltitudeLayer.Cosmic || e.GravityPulledTimer > 0.1f) continue;
                        float sc = CanHitDomain(caster, e)
                            ? ScoreTargetForRole(sim, caster, e)
                            : (100f - sim.DistanceEdge(caster, e) * 3f + (1f - e.Hp01) * 28f);
                        if (sc <= PriorityInvalid) continue;
                        if ((e.Tags & SquadUnitTags.Massive) != 0) sc += 50f;
                        if (e.IsHero) sc += 30f;
                        if (e.Unit != null && (e.Unit.Role == SquadUnitRole.Siege || e.Unit.Role == SquadUnitRole.Caster || e.Unit.HealPower > 0))
                            sc += 25f;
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
                        // Cosmic e imune a Ensnare ate receber GravityPull (EffectiveAltitudeLayer vira Air).
                        if (e.EffectiveAltitudeLayer != SquadAltitudeLayer.Air || e.EnsnareTimer > 0.2f) continue;
                        float sc = ScoreTargetForRole(sim, caster, e);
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
                    // No SquadBattleSim, Dispel purifica todos os aliados e remove buffs de inimigos em area;
                    // Summoned nos catalogos atuais representa bonus de dano em inimigos invocados, nao exclusao de aliados.
                    bool enforceTagFilter = ab.TargetTags != SquadUnitTags.None && ab.TargetTags != SquadUnitTags.Summoned;
                    foreach (var e in sim.Entities)
                    {
                        if (!e.Alive || !e.IsUnitLike) continue;
                        if (enforceTagFilter && (e.Tags & ab.TargetTags) == 0) continue;
                        float d = sim.DistanceEdge(caster, e);
                        if (d > castRange + 0.5f) continue;

                        if (SquadBattleSim.AreEnemies(caster.Faction, e.Faction))
                        {
                            if (!sim.IsVisibleTo(caster.Faction, e)) continue;
                            if (!CanHitDomain(caster, e) || e.IsMagicImmune) continue;
                            if (IsPassiveNeutralCreep(caster, e)) continue;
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
                            if (e.AttackSlowTimer > 0.5f) val += 25f;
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

                case SquadAbilityKind.Stimpack:
                {
                    if (caster.Hp01 <= 0.55f || caster.StimpackTimer > 0f) return false;
                    if (caster.Order.Type == SquadOrderType.Move) return false;
                    float combatRange = Math.Max(sim.AttackRangeOf(caster) + 2f, 8f);
                    if (!HasActiveCombatTarget(sim, caster, combatRange)) return false;
                    target = caster;
                    point = caster.Pos;
                    // Abaixo de Reveal (130+), GravityPull (128+), Ensnare (120+), Dispel (100+) e ManaBurn (95+).
                    utility = 65f + caster.Hp01 * 15f;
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
                        float val = ScoreTargetForRole(sim, caster, e) * 0.25f;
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
                        float effArmor = sim.EffectiveArmor(e);
                        bool tough = arm == SquadArmorType.Heavy
                            || arm == SquadArmorType.Fortified
                            || (e.Tags & (SquadUnitTags.ArmoredTag | SquadUnitTags.Massive)) != 0
                            || effArmor >= 3f;
                        if (!tough) continue;
                        float val = 40f + Math.Max(0f, effArmor) * 8f + (e.MaxHp * 0.02f);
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
                        float d = sim.DistanceEdge(caster, e);
                        float sc = Math.Max(0f, castRange - d) * 3f;
                        bool targetIsMelee = !e.Unit.IsRanged || e.Unit.AttackRange <= 3.5f;
                        if (targetIsMelee) sc += 18f;
                        if (d < 6.0f && targetIsMelee) sc += (6.0f - d) * 4f;
                        if (e.IsHero) sc += 20f;
                        sc += Math.Max(0f, ScoreTargetForRole(sim, caster, e) * 0.1f);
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
                    float tauntRad = Math.Max(6.5f, ab.Radius);
                    int nonHeroicEnemies = 0;
                    int notTargetingMe = 0;
                    foreach (var e in sim.Entities)
                    {
                        if (!e.Alive || !e.IsUnitLike || !SquadBattleSim.AreEnemies(caster.Faction, e.Faction)) continue;
                        if (!sim.IsVisibleTo(caster.Faction, e)) continue;
                        if (!CanHitDomain(caster, e) || e.IsMagicImmune) continue;
                        if (IsPassiveNeutralCreep(caster, e)) continue;
                        if (ab.TargetTags != SquadUnitTags.None && (e.Tags & ab.TargetTags) == 0) continue;
                        if ((e.Tags & SquadUnitTags.Heroic) != 0 || e.IsHero) continue;
                        if (sim.DistanceEdge(caster, e) > tauntRad) continue;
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
                    if (!TryPickBestAreaDamage(sim, caster, ab, castRange, out SquadEntity bestAnchor, out Vec2 bestCenter, out int bestCount))
                        return false;
                    target = bestAnchor;
                    point = bestCenter;
                    utility = 60f + bestCount * 15f;
                    return true;
                }

                case SquadAbilityKind.Rally:
                {
                    float rallyRad = Math.Max(4f, ab.Radius);
                    int alliesInCombat = 0;
                    foreach (var ally in sim.Entities)
                    {
                        if (!ally.Alive || !ally.IsUnitLike || ally.Faction != caster.Faction) continue;
                        if (sim.DistanceEdge(caster, ally) > rallyRad) continue;
                        if (IsEntityInActiveCombat(sim, ally, 10f)) alliesInCombat++;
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
                        float sc = ScoreTargetForRole(sim, caster, e);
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
                        float sc = ScoreTargetForRole(sim, caster, e);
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
                    bool mobileOrder = caster.Order.Type == SquadOrderType.Move
                        || caster.Order.Type == SquadOrderType.Patrol
                        || caster.Order.Type == SquadOrderType.LanePush;
                    if (!caster.SiegeModeActive)
                    {
                        if (mobileOrder) return false;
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
                        if (closeThreat != null || noTargetInBand || mobileOrder)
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
                    if (caster.Order.Type == SquadOrderType.Hold || caster.Order.Type == SquadOrderType.Move)
                        return false;
                    float triggerDist = ab.Range > 0f ? Math.Min(1.6f, ab.Range) : 1.6f;
                    float blastRad = Math.Max(2f, ab.Radius);
                    int minEnemies = Math.Max(1, ab.AutocastMinEnemies);
                    SquadAttackType atkType = caster.Unit != null ? caster.Unit.AttackType : SquadAttackType.Spell;
                    bool blockedByMagicImmune = atkType == SquadAttackType.Magic || atkType == SquadAttackType.Spell;

                    SquadEntity close = null;
                    float closeDist = triggerDist;
                    int hits = 0;
                    foreach (var other in sim.Entities)
                    {
                        if (other == caster || !other.Alive || other.IsResource || !SquadBattleSim.AreEnemies(caster.Faction, other.Faction)) continue;
                        if (!sim.IsVisibleTo(caster.Faction, other) || !CanHitDomain(caster, other)) continue;
                        if (blockedByMagicImmune && other.IsMagicImmune) continue;
                        if (IsPassiveNeutralCreep(caster, other)) continue;
                        if (ab.TargetTags != SquadUnitTags.None && (other.Tags & ab.TargetTags) == 0) continue;

                        float edge = sim.DistanceEdge(caster, other);
                        if (edge <= closeDist)
                        {
                            closeDist = edge;
                            close = other;
                        }
                        if (Vec2.Distance(caster.Pos, other.Pos) <= blastRad + other.Radius) hits++;
                    }
                    if (close == null || hits < minEnemies) return false;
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
        /// Respeita CanTargetAir/CanTargetGround (com Ensnare), Taunt, imunidade magica, matriz WC3, bonus SC2 e papel tatico.
        /// </summary>
        public static float ScoreTargetForRole(SquadEntity attacker, SquadEntity candidate)
            => ScoreTargetForRole(null, attacker, candidate);

        /// <summary>
        /// Pontua um candidato inimigo usando dados completos da simulacao (<see cref="SquadBattleSim.EffectiveArmor"/> e <see cref="SquadBattleSim.DistanceEdge"/>).
        /// </summary>
        public static float ScoreTargetForRole(SquadBattleSim sim, SquadEntity attacker, SquadEntity candidate)
        {
            if (attacker == null || candidate == null || !candidate.Alive || candidate.IsResource)
                return PriorityInvalid;

            if (!CanHitDomain(attacker, candidate))
                return PriorityInvalid;

            SquadAttackType atkType = attacker.Building != null
                ? attacker.Building.AttackType
                : (attacker.Unit != null ? attacker.Unit.AttackType : SquadAttackType.Normal);
            SquadArmorType armType = candidate.IsBuilding
                ? SquadArmorType.Fortified
                : (candidate.Unit != null ? candidate.Unit.ArmorType : SquadArmorType.Medium);

            if ((atkType == SquadAttackType.Magic || atkType == SquadAttackType.Spell) && candidate.IsMagicImmune)
                return PriorityInvalid;

            float spellResist = 1f;
            if (atkType == SquadAttackType.Spell && candidate.Unit != null)
            {
                spellResist = Math.Max(0f, candidate.Unit.SpellResistanceFactor);
                if (spellResist <= 0f)
                    return PriorityInvalid;
            }

            if (attacker.TauntTimer > 0f && attacker.TauntTargetId == candidate.Id && !attacker.IsHero && (attacker.Tags & SquadUnitTags.Heroic) == 0)
                return TauntScoreOverride;

            SquadAltitudeLayer candidateLayer = candidate.EffectiveAltitudeLayer;
            bool targetAir = candidateLayer == SquadAltitudeLayer.Air;
            bool targetCosmic = candidateLayer == SquadAltitudeLayer.Cosmic;

            float score = 100f;
            float dist = sim != null
                ? sim.DistanceEdge(attacker, candidate)
                : Math.Max(0f, Vec2.Distance(attacker.Pos, candidate.Pos) - attacker.Radius - candidate.Radius);
            score -= dist * 3f;

            if (candidate.TargetId == attacker.Id) score += 18f;

            // Focus-fire mais forte levando em conta ShieldHp ativo.
            float effectiveHp01 = candidate.MaxHp > 0f
                ? Math.Min(1.5f, Math.Max(0f, candidate.Hp + Math.Max(0f, candidate.ShieldHp)) / candidate.MaxHp)
                : candidate.Hp01;
            score += (1f - Math.Min(1f, effectiveHp01)) * 28f;
            if (candidate.ShieldHp > 1f)
            {
                float shieldRatio = candidate.MaxHp > 0f ? Math.Min(1f, candidate.ShieldHp / candidate.MaxHp) : 0.25f;
                score -= shieldRatio * 18f;
            }

            bool isAssassin = attacker.Unit != null && (
                attacker.Unit.StartsCloaked
                || (attacker.Tags & SquadUnitTags.Cloaked) != 0
                || HasAbilityKind(attacker.Unit, SquadAbilityKind.BlinkStrike)
                || HasAbilityKind(attacker.Unit, SquadAbilityKind.ManaBurn));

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

            float mult = SquadCombatRules.TypeMultiplier(atkType, armType);
            if (atkType == SquadAttackType.Spell)
                mult *= spellResist;
            score += (mult - 1f) * 30f;

            float effArmor = sim != null ? sim.EffectiveArmor(candidate) : candidate.EffectiveArmor;
            score += (SquadCombatRules.ArmorDamageFactor(effArmor) - 1f) * 28f;
            if (candidate.ArmorShredTimer > 0f && candidate.ArmorShredAmount > 0f)
                score += Math.Min(18f, candidate.ArmorShredAmount * 2.5f);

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
        /// Indica se uma unidade ranged (Light/Unarmored/Medium) deve recuar enquanto o ataque esta em recarga
        /// quando uma ameaca corpo a corpo se aproxima a menos de 2,8m.
        /// </summary>
        public static bool ShouldKite(SquadEntity u, SquadEntity nearestThreat, out Vec2 retreatDir)
            => ShouldKite(null, u, nearestThreat, out retreatDir);

        /// <summary>
        /// Sobrecarga com simulacao que calcula deslizamento tangencial em paredes/limites do mapa ao recuar.
        /// </summary>
        public static bool ShouldKite(SquadBattleSim sim, SquadEntity u, SquadEntity nearestThreat, out Vec2 retreatDir)
        {
            retreatDir = Vec2.Zero;
            if (u == null || nearestThreat == null || !u.Alive || !nearestThreat.Alive || u.Unit == null)
                return false;
            if (!u.Unit.IsRanged || u.Unit.AttackRange <= 3.5f || u.IsWorker || u.IsBuilding || u.SiegeModeActive || u.EnsnareTimer > 0f || u.StunTimer > 0f)
                return false;
            if (u.AttackTimer <= 0.15f)
                return false;

            bool kiteable = u.Unit.ArmorType == SquadArmorType.Light
                || u.Unit.ArmorType == SquadArmorType.Unarmored
                || u.Unit.ArmorType == SquadArmorType.Medium
                || (u.Tags & SquadUnitTags.LightTag) != 0;
            if (!kiteable) return false;

            if (nearestThreat.Unit == null || nearestThreat.Unit.AttackRange > 3.5f) return false;
            if (!CanHitDomain(nearestThreat, u)) return false;
            float distEdge = sim != null
                ? sim.DistanceEdge(u, nearestThreat)
                : Math.Max(0f, Vec2.Distance(u.Pos, nearestThreat.Pos) - u.Radius - nearestThreat.Radius);
            if (distEdge >= 2.8f) return false;

            Vec2 away = u.Pos - nearestThreat.Pos;
            if (away.SqrLength < 1e-5f)
                away = new Vec2(u.Faction == SquadFaction.Void ? 1f : -1f, 0f);
            return TryResolveKiteDirection(sim, u, nearestThreat, away.Normalized, out retreatDir);
        }

        // ── Helpers Internos ───────────────────────────────────────────

        private static bool TryPickBestAreaDamage(
            SquadBattleSim sim,
            SquadEntity caster,
            SquadAbilityDef ab,
            float castRange,
            out SquadEntity bestAnchor,
            out Vec2 bestCenter,
            out int bestCount)
        {
            bestAnchor = null;
            bestCenter = Vec2.Zero;
            bestCount = 0;

            int minEnemies = Math.Max(1, ab.AutocastMinEnemies);
            float blastRad = Math.Max(2f, ab.Radius);
            float maxAnchorEdge = castRange + 0.5f;
            float maxNearbyEdge = maxAnchorEdge + blastRad;

            if (s_aoeAnchors == null)
            {
                s_aoeAnchors = new SquadEntity[MaxAoeCandidates];
                s_aoeAnchorDists = new float[MaxAoeCandidates];
                s_aoeAnchorIds = new int[MaxAoeCandidates];
                s_aoeNearby = new List<SquadEntity>(32);
                s_aoeBucketHead = new Dictionary<long, int>(32);
                s_aoeBucketNext = new List<int>(32);
            }

            int anchorCount = 0;
            float maxOtherRadius = 0f;
            s_aoeNearby.Clear();

            var entities = sim.Entities;
            for (int i = 0; i < entities.Count; i++)
            {
                SquadEntity e = entities[i];
                if (e == null || !e.Alive || e.IsResource || e.IsMagicImmune) continue;
                if (!SquadBattleSim.AreEnemies(caster.Faction, e.Faction)) continue;
                if (!sim.IsVisibleTo(caster.Faction, e) || !CanHitDomain(caster, e)) continue;
                if (IsPassiveNeutralCreep(caster, e)) continue;
                if (ab.TargetTags != SquadUnitTags.None && (e.Tags & ab.TargetTags) == 0) continue;
                if (!IsFinite(e.Pos.X) || !IsFinite(e.Pos.Z)) continue;

                float edge = sim.DistanceEdge(caster, e);
                if (edge > maxNearbyEdge + e.Radius) continue;

                s_aoeNearby.Add(e);
                if (e.Radius > maxOtherRadius) maxOtherRadius = e.Radius;

                if (edge <= maxAnchorEdge)
                {
                    InsertAnchorCandidate(e, edge, ref anchorCount);
                }
            }

            if (anchorCount == 0 || s_aoeNearby.Count < minEnemies)
            {
                ClearAoeScratch(anchorCount);
                return false;
            }

            float cellSize = Math.Max(2f, blastRad + maxOtherRadius);
            s_aoeBucketHead.Clear();
            s_aoeBucketNext.Clear();

            for (int i = 0; i < s_aoeNearby.Count; i++)
            {
                SquadEntity other = s_aoeNearby[i];
                int cx = (int)Math.Floor(other.Pos.X / cellSize);
                int cz = (int)Math.Floor(other.Pos.Z / cellSize);
                long key = PackCellKey(cx, cz);
                int prevHead = s_aoeBucketHead.TryGetValue(key, out int h) ? h : 0;
                s_aoeBucketNext.Add(prevHead);
                s_aoeBucketHead[key] = i + 1;
            }

            for (int a = 0; a < anchorCount; a++)
            {
                SquadEntity anchor = s_aoeAnchors[a];
                int ax = (int)Math.Floor(anchor.Pos.X / cellSize);
                int az = (int)Math.Floor(anchor.Pos.Z / cellSize);
                int hits = 0;

                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (!s_aoeBucketHead.TryGetValue(PackCellKey(ax + dx, az + dz), out int node))
                            continue;
                        while (node > 0)
                        {
                            int idx = node - 1;
                            SquadEntity other = s_aoeNearby[idx];
                            if (Vec2.Distance(other.Pos, anchor.Pos) <= blastRad + other.Radius)
                                hits++;
                            node = s_aoeBucketNext[idx];
                        }
                    }
                }

                // s_aoeAnchors esta ordenado por distancia crescente: '>' desempata pelo mais proximo.
                if (hits > bestCount)
                {
                    bestCount = hits;
                    bestAnchor = anchor;
                    bestCenter = anchor.Pos;
                }
            }

            ClearAoeScratch(anchorCount);
            return bestAnchor != null && bestCount >= minEnemies;
        }

        private static void InsertAnchorCandidate(SquadEntity e, float dist, ref int count)
        {
            int pos;
            if (count < MaxAoeCandidates)
            {
                pos = count;
                count++;
            }
            else
            {
                int last = MaxAoeCandidates - 1;
                if (dist > s_aoeAnchorDists[last] || (dist == s_aoeAnchorDists[last] && e.Id >= s_aoeAnchorIds[last]))
                    return;
                pos = last;
            }

            while (pos > 0 && (dist < s_aoeAnchorDists[pos - 1] || (dist == s_aoeAnchorDists[pos - 1] && e.Id < s_aoeAnchorIds[pos - 1])))
            {
                s_aoeAnchors[pos] = s_aoeAnchors[pos - 1];
                s_aoeAnchorDists[pos] = s_aoeAnchorDists[pos - 1];
                s_aoeAnchorIds[pos] = s_aoeAnchorIds[pos - 1];
                pos--;
            }

            s_aoeAnchors[pos] = e;
            s_aoeAnchorDists[pos] = dist;
            s_aoeAnchorIds[pos] = e.Id;
        }

        private static void ClearAoeScratch(int anchorCount)
        {
            for (int i = 0; i < anchorCount; i++) s_aoeAnchors[i] = null;
            s_aoeNearby.Clear();
            s_aoeBucketHead.Clear();
            s_aoeBucketNext.Clear();
        }

        private static long PackCellKey(int cx, int cz) => ((long)cx << 32) | (uint)cz;

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool TryPickEscapeBlinkPoint(
            SquadBattleSim sim,
            SquadEntity caster,
            SquadEntity threat,
            Vec2 dir,
            float dist,
            out Vec2 point)
        {
            Vec2 rawDest = ClampToGrid(sim, caster.Pos + dir * dist);
            if (caster.IsEffectivelyFlying || sim.Grid == null)
            {
                point = rawDest;
                return true;
            }

            if (sim.Grid.IsWalkableWorld(rawDest))
            {
                point = rawDest;
                return true;
            }

            float curDistSq = Vec2.SqrDistance(caster.Pos, threat.Pos);
            Vec2 left = new Vec2(-dir.Z, dir.X);
            Vec2 right = new Vec2(dir.Z, -dir.X);
            Vec2[] alts =
            {
                (dir + left).Normalized,
                (dir + right).Normalized,
                left,
                right
            };

            float bestDistSq = curDistSq + 0.25f;
            bool found = false;
            Vec2 bestPoint = rawDest;
            for (int i = 0; i < alts.Length; i++)
            {
                Vec2 cand = ClampToGrid(sim, caster.Pos + alts[i] * dist);
                if (!sim.Grid.IsWalkableWorld(cand)) continue;
                float dSq = Vec2.SqrDistance(cand, threat.Pos);
                if (dSq > bestDistSq)
                {
                    bestDistSq = dSq;
                    bestPoint = cand;
                    found = true;
                }
            }

            if (found)
            {
                point = bestPoint;
                return true;
            }

            if (sim.Grid.TryNearestWalkable(rawDest, out Vec2 walkPos, 12)
                && Vec2.SqrDistance(walkPos, threat.Pos) > curDistSq + 0.25f)
            {
                point = walkPos;
                return true;
            }

            point = Vec2.Zero;
            return false;
        }

        private static bool TryResolveKiteDirection(
            SquadBattleSim sim,
            SquadEntity u,
            SquadEntity threat,
            Vec2 direct,
            out Vec2 chosenDir)
        {
            chosenDir = direct;
            if (sim == null || sim.Grid == null) return true;

            const float probeDist = 2.5f;
            bool flying = u.IsEffectivelyFlying;

            if (IsKitePointValid(sim, u.Pos, direct, probeDist, flying))
            {
                chosenDir = direct;
                return true;
            }

            Vec2 left = new Vec2(-direct.Z, direct.X);
            Vec2 right = new Vec2(direct.Z, -direct.X);
            Vec2 diagLeft = (direct + left).Normalized;
            Vec2 diagRight = (direct + right).Normalized;
            Vec2 mapCenter = new Vec2(sim.Grid.WorldWidth * 0.5f, sim.Grid.WorldHeight * 0.5f);
            Vec2[] candidates = { diagLeft, diagRight, left, right };
            float[] distances = { probeDist, 1.5f };

            float curDistSq = Vec2.SqrDistance(u.Pos, threat.Pos);
            for (int di = 0; di < distances.Length; di++)
            {
                float dist = distances[di];
                float bestScore = float.MinValue;
                bool found = false;
                Vec2 bestDir = direct;

                for (int ci = 0; ci < candidates.Length; ci++)
                {
                    Vec2 cDir = candidates[ci];
                    if (!IsKitePointValid(sim, u.Pos, cDir, dist, flying)) continue;
                    Vec2 dest = u.Pos + cDir * dist;
                    float newDistSq = Vec2.SqrDistance(dest, threat.Pos);
                    if (newDistSq <= curDistSq + 0.05f) continue;
                    // Prefere diagonais traseiras sobre tangentes puras; desempata em direcao ao centro do mapa.
                    float diagBonus = ci < 2 ? 2.0f : 0f;
                    float centerBonus = -Vec2.Distance(dest, mapCenter) * 0.05f;
                    float sc = (float)Math.Sqrt(newDistSq) + diagBonus + centerBonus;
                    if (sc > bestScore)
                    {
                        bestScore = sc;
                        bestDir = cDir;
                        found = true;
                    }
                }

                if (found)
                {
                    chosenDir = bestDir;
                    return true;
                }
            }

            return false;
        }

        private static bool IsKitePointValid(SquadBattleSim sim, Vec2 origin, Vec2 dir, float dist, bool flying)
        {
            float pad = SquadGrid.TileSize * 0.75f;
            Vec2 dest = origin + dir * dist;
            if (!IsFinite(dest.X) || !IsFinite(dest.Z)) return false;
            if (dest.X < pad || dest.Z < pad || dest.X > sim.Grid.WorldWidth - pad || dest.Z > sim.Grid.WorldHeight - pad)
                return false;
            if (flying) return true;
            Vec2 mid = origin + dir * (dist * 0.5f);
            return sim.Grid.IsWalkableWorld(mid) && sim.Grid.IsWalkableWorld(dest);
        }

        private static bool HasActiveCombatTarget(SquadBattleSim sim, SquadEntity caster, float maxEdgeDist)
        {
            int activeId = caster.TargetId != 0
                ? caster.TargetId
                : (caster.Order.Type == SquadOrderType.Attack ? caster.Order.TargetId : 0);
            if (activeId == 0) return false;
            SquadEntity tgt = sim.GetAlive(activeId);
            if (tgt == null || tgt.IsResource) return false;
            if (!SquadBattleSim.AreEnemies(caster.Faction, tgt.Faction)) return false;
            if (!sim.IsVisibleTo(caster.Faction, tgt) || !CanHitDomain(caster, tgt)) return false;
            if (IsPassiveNeutralCreep(caster, tgt)) return false;
            return sim.DistanceEdge(caster, tgt) <= maxEdgeDist;
        }

        private static bool IsEntityInActiveCombat(SquadBattleSim sim, SquadEntity entity, float scanRange)
        {
            if (entity.LastDamagedAt >= sim.Time - 4f) return true;
            if (entity.TargetId != 0)
            {
                SquadEntity tgt = sim.GetAlive(entity.TargetId);
                if (tgt != null && !tgt.IsResource && SquadBattleSim.AreEnemies(entity.Faction, tgt.Faction)
                    && sim.IsVisibleTo(entity.Faction, tgt) && !IsPassiveNeutralCreep(entity, tgt)
                    && sim.DistanceEdge(entity, tgt) <= Math.Max(scanRange, sim.AttackRangeOf(entity) + 2f))
                    return true;
            }
            return FindNearestVisibleEnemy(sim, entity, scanRange) != null;
        }

        private static bool IsPassiveNeutralCreep(SquadEntity caster, SquadEntity candidate)
        {
            if (candidate == null || !candidate.IsCreep || caster == null || caster.IsCreep)
                return false;
            if (candidate.TargetId != 0 || candidate.LastAttackerId == caster.Id || caster.LastAttackerId == candidate.Id)
                return false;
            if (caster.Order.Type == SquadOrderType.Attack && caster.Order.TargetId == candidate.Id)
                return false;
            if (caster.TargetId == candidate.Id)
                return false;
            return true;
        }

        private static bool IsEnemySpellCandidate(
            SquadBattleSim sim,
            SquadEntity caster,
            SquadAbilityDef ab,
            SquadEntity candidate,
            float maxRange,
            bool checkMagicImmune,
            bool allowBuildings = false,
            bool checkDomain = true)
        {
            if (candidate == null || !candidate.Alive || candidate.IsResource) return false;
            if (!allowBuildings && !candidate.IsUnitLike) return false;
            if (!SquadBattleSim.AreEnemies(caster.Faction, candidate.Faction)) return false;
            if (!sim.IsVisibleTo(caster.Faction, candidate)) return false;
            if (checkDomain && !CanHitDomain(caster, candidate)) return false;
            if (checkMagicImmune && candidate.IsMagicImmune) return false;
            if (IsPassiveNeutralCreep(caster, candidate)) return false;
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
                if (IsPassiveNeutralCreep(caster, e)) continue;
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
