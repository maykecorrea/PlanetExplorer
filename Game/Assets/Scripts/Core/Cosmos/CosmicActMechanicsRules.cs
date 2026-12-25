using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>Arquétipo mecânico exclusivo de cada um dos 10 Atos Cósmicos (I–X).</summary>
    public enum CosmicActMechanicKind
    {
        MothershipDefense = 0,
        ShieldRelayPylons = 1,
        OrbitalSiegeBatteries = 2,
        GravityWellsAndChronoPulses = 3,
        PlanetaryArkEscort = 4,
        WorldEaterThreePhases = 5,
        RiftPortalsAndGravityMines = 6,
        DualPolarityWings = 7,
        CivilianFreightersAndEmpStorm = 8,
        TenHeroesCitadelStasis = 9
    }

    /// <summary>Polaridade de escudo ressonante usada no Ato VIII (Solar / Sombra).</summary>
    public enum PolarityShieldMode
    {
        None = 0,
        Solar = 1,
        Shadow = 2
    }

    /// <summary>
    /// Especificação determinística pura (zero UnityEngine) das mecânicas exclusivas de um Ato Cósmico.
    /// Alinhada 1:1 com os IDs e contratos de <see cref="CosmicStoryCampaignCatalog"/> (Atos I–X).
    /// </summary>
    public sealed class CosmicActMechanicSpec
    {
        public string ActId;
        public int ActNumber;
        public CosmicActMechanicKind Kind;

        public string BadgeLabelPt;
        public string BadgeLabelEn;
        public string SummaryPt;
        public string SummaryEn;
        public string SubObjectiveLabelPt;
        public string SubObjectiveLabelEn;

        public int SubObjectiveCount;
        public bool ProtectObjective;
        public int RequiredPlayerKills;
        public float ProtectedObjectiveMaxHp;
        public float ProtectedObjectiveMaxShield;
        public int ProtectedRefugeesCount;

        public float DamageReductionWhileSubObjectivesAlive;
        public float PolarityResonantDamageReduction;

        public float PeriodicHazardIntervalSeconds;
        public float PeriodicHazardWarningSeconds;
        public float PeriodicHazardDurationSeconds;
        public float HazardDrainPerSecond;

        public float[] BossPhaseThresholds;
        public bool SupportsBossRegenShield;
        public bool SupportsSwarmSummon;
        public bool SupportsFocusFireCounter;
        public bool HasGravityMines;
        public int AlliedHeroSquadronCount;

        public string BossTitlePt;
        public string BossTitleEn;
        public string HazardAlertPt;
        public string HazardAlertEn;
        public string CounterActionHintPt;
        public string CounterActionHintEn;
    }

    /// <summary>Eventos discretos emitidos por <see cref="CosmicActMechanicsRules.AdvanceTimers"/>.</summary>
    public struct CosmicActMechanicTickResult
    {
        public bool HazardWarningStarted;
        public bool HazardTriggered;
        public bool HazardEnded;
        public bool PolaritySwapped;
        public bool OverloadTriggered;
        public bool SwarmReinforcementRequested;
        public bool FocusFireCounterWindowOpened;
        public float DrainToApplyThisTick;
        public string HudAlertMessage;
    }

    /// <summary>Máquina de estado pura e serializável executada pelo runtime 3D de cada Ato Cósmico.</summary>
    [Serializable]
    public sealed class CosmicActMechanicRuntimeState
    {
        public string ActId = "";
        public CosmicActMechanicKind Kind;

        public int SubObjectivesTotal;
        public int SubObjectivesDestroyed;
        public int SubObjectivesAlive => Math.Max(0, SubObjectivesTotal - SubObjectivesDestroyed);

        public int ProtectedFreightersTotal;
        public int ProtectedFreightersLost;
        public int ProtectedFreightersAlive => Math.Max(0, ProtectedFreightersTotal - ProtectedFreightersLost);
        public int RefugeesTotal;
        public int RefugeesSaved;

        public float ProtectedObjectiveHp;
        public float ProtectedObjectiveMaxHp;
        public float ProtectedObjectiveShield;
        public float ProtectedObjectiveMaxShield;

        public int PlayerKills;
        public int RequiredPlayerKills;

        public float ElapsedSeconds;
        public float HazardTimerSeconds;
        public bool IsHazardWarningActive;
        public bool IsHazardActive;
        public float HazardActiveRemainingSeconds;

        public PolarityShieldMode ActivePolarity = PolarityShieldMode.None;
        public int PolaritySwapCount;

        public int BossPhase = 1;
        public float BossHpRatio = 1f;
        public float BossRegenShieldRatio;

        public int OverloadsTriggered;
        public int GravityMinesTriggered;
        public int SwarmWavesRequested;
        public int StasisWavesCountered;

        public bool IsFocusFireCounterWindowOpen;
        public float FocusFireWindowRemainingSeconds;

        public bool IsVictoryConditionMet;
        public bool IsDefeatConditionMet;
    }

    /// <summary>
    /// Catálogo e máquina de estado determinística (zero UnityEngine) das mecânicas exclusivas dos 10 Atos Cósmicos.
    /// </summary>
    public static class CosmicActMechanicsRules
    {
        public const float Act2RelayDamageReduction = 0.75f;
        public const float Act7RiftVeilDamageReduction = 0.35f;
        public const float Act8PolaritySwapIntervalSeconds = 18f;
        public const float Act8ResonantDamageReduction = 0.60f;
        public const float Act10StasisShieldReduction = 0.45f;
        public const int Act9TotalFreighters = 3;
        public const int Act9TotalRefugees = 180;

        private static readonly List<CosmicActMechanicSpec> AllSpecs = BuildSpecs();
        private static readonly Dictionary<string, CosmicActMechanicSpec> ByActId = BuildIndex(AllSpecs);

        public static IReadOnlyList<CosmicActMechanicSpec> GetAllSpecs() => AllSpecs;

        public static bool TryGetSpec(string actId, out CosmicActMechanicSpec spec)
        {
            if (!string.IsNullOrWhiteSpace(actId) && ByActId.TryGetValue(actId.Trim(), out spec))
                return true;
            spec = null;
            return false;
        }

        public static CosmicActMechanicSpec GetSpec(string actId)
        {
            if (TryGetSpec(actId, out var spec))
                return spec;
            return AllSpecs[0];
        }

        public static string GetBadgeLabel(string actId, bool pt = true)
        {
            var spec = GetSpec(actId);
            return pt ? spec.BadgeLabelPt : spec.BadgeLabelEn;
        }

        public static string GetMechanicSummary(string actId, bool pt = true)
        {
            var spec = GetSpec(actId);
            return pt ? spec.SummaryPt : spec.SummaryEn;
        }

        public static string GetSubObjectiveProgressLabel(CosmicActMechanicRuntimeState state, bool pt = true)
        {
            if (state == null) return "";
            var spec = GetSpec(state.ActId);
            string label = pt ? spec.SubObjectiveLabelPt : spec.SubObjectiveLabelEn;
            if (state.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm)
            {
                return pt
                    ? $"{label}: {state.ProtectedFreightersAlive}/{state.ProtectedFreightersTotal} · Refugiados: {state.RefugeesSaved}/{state.RefugeesTotal}"
                    : $"{label}: {state.ProtectedFreightersAlive}/{state.ProtectedFreightersTotal} · Refugees: {state.RefugeesSaved}/{state.RefugeesTotal}";
            }
            if (state.Kind == CosmicActMechanicKind.DualPolarityWings)
            {
                string pol = state.ActivePolarity == PolarityShieldMode.Shadow
                    ? (pt ? "SOMBRA" : "SHADOW")
                    : (pt ? "SOLAR" : "SOLAR");
                float remaining = Math.Max(0f, spec.PeriodicHazardIntervalSeconds - state.HazardTimerSeconds);
                return pt
                    ? $"{label}: {pol} ({remaining:0.0}s)"
                    : $"{label}: {pol} ({remaining:0.0}s)";
            }
            if (state.Kind == CosmicActMechanicKind.MothershipDefense || state.Kind == CosmicActMechanicKind.PlanetaryArkEscort)
            {
                return pt
                    ? $"{label}: {Math.Max(0f, state.ProtectedObjectiveHp):0}/{state.ProtectedObjectiveMaxHp:0} HP"
                    : $"{label}: {Math.Max(0f, state.ProtectedObjectiveHp):0}/{state.ProtectedObjectiveMaxHp:0} HP";
            }
            if (state.Kind == CosmicActMechanicKind.WorldEaterThreePhases)
            {
                return pt
                    ? $"{label}: Fase {state.BossPhase}/3 ({state.BossHpRatio * 100f:0}%)"
                    : $"{label}: Phase {state.BossPhase}/3 ({state.BossHpRatio * 100f:0}%)";
            }
            if (state.Kind == CosmicActMechanicKind.TenHeroesCitadelStasis)
            {
                return pt
                    ? $"{label}: {state.SubObjectivesTotal} esquadrões · Fase {state.BossPhase}/3"
                    : $"{label}: {state.SubObjectivesTotal} squadrons · Phase {state.BossPhase}/3";
            }
            if (state.SubObjectivesTotal > 0)
            {
                return $"{label}: {state.SubObjectivesDestroyed}/{state.SubObjectivesTotal}";
            }
            return label;
        }

        public static CosmicActMechanicRuntimeState CreateRuntimeState(string actId)
        {
            var spec = GetSpec(actId);
            var actDef = CosmicStoryCampaignCatalog.GetAct(spec.ActId);

            // Garante HP/Escudo > 0 para blindar contra derrota instantânea no frame 1.
            float maxHp = spec.ProtectedObjectiveMaxHp;
            float maxShield = spec.ProtectedObjectiveMaxShield;
            if (spec.ProtectObjective)
            {
                if (maxHp <= 0f) maxHp = actDef != null && actDef.MothershipMaxHp > 0f ? actDef.MothershipMaxHp : 5000f;
                if (maxShield <= 0f) maxShield = actDef != null && actDef.MothershipMaxShield > 0f ? actDef.MothershipMaxShield : 2000f;
            }

            int reqKills = spec.RequiredPlayerKills;
            if (reqKills <= 0 && actDef != null && actDef.RequiredPlayerKills > 0)
                reqKills = actDef.RequiredPlayerKills;

            var state = new CosmicActMechanicRuntimeState
            {
                ActId = spec.ActId,
                Kind = spec.Kind,
                SubObjectivesTotal = spec.SubObjectiveCount,
                SubObjectivesDestroyed = 0,
                ProtectedFreightersTotal = spec.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm ? Act9TotalFreighters : 0,
                ProtectedFreightersLost = 0,
                RefugeesTotal = spec.ProtectedRefugeesCount,
                RefugeesSaved = spec.ProtectedRefugeesCount,
                ProtectedObjectiveMaxHp = maxHp,
                ProtectedObjectiveHp = maxHp,
                ProtectedObjectiveMaxShield = maxShield,
                ProtectedObjectiveShield = maxShield,
                PlayerKills = 0,
                RequiredPlayerKills = reqKills,
                ActivePolarity = spec.Kind == CosmicActMechanicKind.DualPolarityWings ? PolarityShieldMode.Solar : PolarityShieldMode.None,
                BossPhase = 1,
                BossHpRatio = 1f,
                BossRegenShieldRatio = 0f,
                IsVictoryConditionMet = false,
                IsDefeatConditionMet = false
            };

            return state;
        }

        /// <summary>Verificação rápida anti-derrota frame-1 para atos de proteção (ex.: Ato I e Ato IX).</summary>
        public static bool CheckFrameOneSafe(string actId)
        {
            var spec = GetSpec(actId);
            var fresh = CreateRuntimeState(actId);
            if (spec.ProtectObjective)
            {
                if (fresh.ProtectedObjectiveMaxHp <= 0f || fresh.ProtectedObjectiveHp <= 0f) return false;
                if (fresh.ProtectedObjectiveMaxShield <= 0f || fresh.ProtectedObjectiveShield <= 0f) return false;
            }
            if (spec.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm)
            {
                if (fresh.ProtectedFreightersAlive != Act9TotalFreighters) return false;
                if (fresh.RefugeesSaved != Act9TotalRefugees) return false;
            }
            return !fresh.IsDefeatConditionMet;
        }

        public static CosmicActMechanicTickResult AdvanceTimers(
            CosmicActMechanicRuntimeState state,
            float dtSeconds,
            bool isPlayerBoosting = false,
            bool isFocusFireActive = false,
            bool pt = true)
        {
            var result = new CosmicActMechanicTickResult();
            if (state == null || dtSeconds <= 0f || float.IsNaN(dtSeconds) || float.IsInfinity(dtSeconds))
                return result;
            if (state.IsVictoryConditionMet || state.IsDefeatConditionMet)
                return result;

            var spec = GetSpec(state.ActId);
            state.ElapsedSeconds += dtSeconds;

            if (state.IsFocusFireCounterWindowOpen)
            {
                state.FocusFireWindowRemainingSeconds = Math.Max(0f, state.FocusFireWindowRemainingSeconds - dtSeconds);
                if (isFocusFireActive)
                {
                    RegisterFocusFireCounter(state);
                    result.HudAlertMessage = pt
                        ? "Onda de Estase contra-atacada com [F1] Focus Fire!"
                        : "Stasis Wave countered with [F1] Focus Fire!";
                }
                else if (state.FocusFireWindowRemainingSeconds <= 0f)
                {
                    state.IsFocusFireCounterWindowOpen = false;
                }
            }

            if (spec.SupportsBossRegenShield && state.BossPhase >= 2 && state.BossHpRatio > 0f && state.BossRegenShieldRatio < 1f)
            {
                float regenRate = state.BossPhase >= 3 ? 0.045f : 0.025f;
                state.BossRegenShieldRatio = Math.Min(1f, state.BossRegenShieldRatio + regenRate * dtSeconds);
            }

            if (spec.PeriodicHazardIntervalSeconds <= 0f)
                return result;

            if (state.IsHazardActive)
            {
                state.HazardActiveRemainingSeconds -= dtSeconds;
                if (state.Kind == CosmicActMechanicKind.GravityWellsAndChronoPulses)
                {
                    if (!isPlayerBoosting && spec.HazardDrainPerSecond > 0f)
                        result.DrainToApplyThisTick = spec.HazardDrainPerSecond * dtSeconds;
                }
                else if (state.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm)
                {
                    if (spec.HazardDrainPerSecond > 0f)
                        result.DrainToApplyThisTick = spec.HazardDrainPerSecond * dtSeconds;
                }

                if (state.HazardActiveRemainingSeconds <= 0f)
                {
                    state.IsHazardActive = false;
                    state.HazardActiveRemainingSeconds = 0f;
                    state.HazardTimerSeconds = 0f;
                    result.HazardEnded = true;
                }
                return result;
            }

            state.HazardTimerSeconds += dtSeconds;

            float warningThreshold = Math.Max(0f, spec.PeriodicHazardIntervalSeconds - spec.PeriodicHazardWarningSeconds);
            if (!state.IsHazardWarningActive && spec.PeriodicHazardWarningSeconds > 0f && state.HazardTimerSeconds >= warningThreshold)
            {
                state.IsHazardWarningActive = true;
                result.HazardWarningStarted = true;
                result.HudAlertMessage = pt ? spec.HazardAlertPt : spec.HazardAlertEn;
            }

            if (state.HazardTimerSeconds >= spec.PeriodicHazardIntervalSeconds)
            {
                state.IsHazardWarningActive = false;
                result.HazardTriggered = true;

                if (state.Kind == CosmicActMechanicKind.DualPolarityWings)
                {
                    state.ActivePolarity = state.ActivePolarity == PolarityShieldMode.Solar
                        ? PolarityShieldMode.Shadow
                        : PolarityShieldMode.Solar;
                    state.PolaritySwapCount++;
                    state.HazardTimerSeconds = 0f;
                    result.PolaritySwapped = true;
                    result.HudAlertMessage = state.ActivePolarity == PolarityShieldMode.Solar
                        ? (pt ? "Ressonância alternada para ALA SOLAR!" : "Resonance swapped to SOLAR WING!")
                        : (pt ? "Ressonância alternada para ALA SOMBRA!" : "Resonance swapped to SHADOW WING!");
                }
                else if (state.Kind == CosmicActMechanicKind.OrbitalSiegeBatteries)
                {
                    if (state.SubObjectivesAlive > 0)
                    {
                        state.OverloadsTriggered++;
                        result.OverloadTriggered = true;
                        state.IsHazardActive = true;
                        state.HazardActiveRemainingSeconds = Math.Max(0.5f, spec.PeriodicHazardDurationSeconds);
                        result.HudAlertMessage = pt ? spec.HazardAlertPt : spec.HazardAlertEn;
                    }
                    else
                    {
                        state.HazardTimerSeconds = 0f;
                    }
                }
                else if (state.Kind == CosmicActMechanicKind.TenHeroesCitadelStasis)
                {
                    state.IsHazardActive = true;
                    state.HazardActiveRemainingSeconds = Math.Max(1.0f, spec.PeriodicHazardDurationSeconds);
                    state.IsFocusFireCounterWindowOpen = true;
                    state.FocusFireWindowRemainingSeconds = state.HazardActiveRemainingSeconds;
                    result.FocusFireCounterWindowOpened = true;
                    result.HudAlertMessage = pt ? spec.CounterActionHintPt : spec.CounterActionHintEn;
                }
                else
                {
                    state.IsHazardActive = true;
                    state.HazardActiveRemainingSeconds = Math.Max(0.5f, spec.PeriodicHazardDurationSeconds);
                    result.HudAlertMessage = pt ? spec.HazardAlertPt : spec.HazardAlertEn;
                }
            }

            return result;
        }

        public static bool RegisterSubObjectiveDestroyed(CosmicActMechanicRuntimeState state, int count = 1)
        {
            if (state == null || count <= 0) return false;
            int before = state.SubObjectivesDestroyed;
            state.SubObjectivesDestroyed = Math.Min(state.SubObjectivesTotal, state.SubObjectivesDestroyed + count);
            if (state.SubObjectivesDestroyed == before) return false;

            if (state.Kind == CosmicActMechanicKind.OrbitalSiegeBatteries && state.SubObjectivesAlive == 0)
            {
                state.IsHazardWarningActive = false;
                state.IsHazardActive = false;
                state.HazardActiveRemainingSeconds = 0f;
            }
            return true;
        }

        public static bool RegisterPlayerKill(CosmicActMechanicRuntimeState state, int count = 1)
        {
            if (state == null || count <= 0) return false;
            state.PlayerKills += count;
            EvaluateProtectVictory(state);
            return true;
        }

        public static bool ApplyProtectedObjectiveDamage(CosmicActMechanicRuntimeState state, float rawDamage)
        {
            if (state == null || rawDamage <= 0f || float.IsNaN(rawDamage) || float.IsInfinity(rawDamage))
                return false;
            if (state.IsVictoryConditionMet || state.IsDefeatConditionMet)
                return false;

            float remaining = rawDamage;
            if (state.ProtectedObjectiveShield > 0f)
            {
                float absorbed = Math.Min(state.ProtectedObjectiveShield, remaining);
                state.ProtectedObjectiveShield -= absorbed;
                remaining -= absorbed;
            }

            if (remaining > 0f)
            {
                state.ProtectedObjectiveHp = Math.Max(0f, state.ProtectedObjectiveHp - remaining);
            }

            if (state.ProtectedObjectiveMaxHp > 0f && state.ProtectedObjectiveHp <= 0f)
            {
                state.IsDefeatConditionMet = true;
            }
            return true;
        }

        /// <summary>
        /// Regenera o escudo do objetivo protegido diretamente em <see cref="CosmicActMechanicRuntimeState.ProtectedObjectiveShield"/>
        /// como fonte única da verdade (evita sobrescrita entre HUD/frame e regen).
        /// </summary>
        public static float RegenerateProtectedObjectiveShield(CosmicActMechanicRuntimeState state, float deltaShield)
        {
            if (state == null || deltaShield <= 0f || float.IsNaN(deltaShield) || float.IsInfinity(deltaShield))
                return 0f;
            if (state.IsVictoryConditionMet || state.IsDefeatConditionMet)
                return 0f;
            if (state.ProtectedObjectiveHp <= 0f || state.ProtectedObjectiveMaxShield <= 0f)
                return 0f;

            float before = state.ProtectedObjectiveShield;
            float next = Math.Min(state.ProtectedObjectiveMaxShield, before + deltaShield);
            state.ProtectedObjectiveShield = next;
            return Math.Max(0f, next - before);
        }

        public static bool RegisterFreighterLost(CosmicActMechanicRuntimeState state, int count = 1)
        {
            if (state == null || count <= 0 || state.Kind != CosmicActMechanicKind.CivilianFreightersAndEmpStorm)
                return false;

            int before = state.ProtectedFreightersLost;
            state.ProtectedFreightersLost = Math.Min(state.ProtectedFreightersTotal, state.ProtectedFreightersLost + count);
            if (state.ProtectedFreightersLost == before) return false;

            int perFreighter = state.ProtectedFreightersTotal > 0 ? state.RefugeesTotal / state.ProtectedFreightersTotal : 0;
            state.RefugeesSaved = Math.Max(0, state.ProtectedFreightersAlive * perFreighter);
            if (state.ProtectedFreightersAlive == 0)
            {
                state.ProtectedObjectiveHp = 0f;
                state.IsDefeatConditionMet = true;
            }
            return true;
        }

        public static int ApplyBossHpRatio(CosmicActMechanicRuntimeState state, float hpRatio01)
        {
            if (state == null) return 1;
            float clamped = Math.Max(0f, Math.Min(1f, float.IsNaN(hpRatio01) || float.IsInfinity(hpRatio01) ? 1f : hpRatio01));
            state.BossHpRatio = clamped;

            var spec = GetSpec(state.ActId);
            int targetPhase = 1;
            if (spec.BossPhaseThresholds != null && spec.BossPhaseThresholds.Length > 0)
            {
                for (int i = 0; i < spec.BossPhaseThresholds.Length; i++)
                {
                    if (clamped <= spec.BossPhaseThresholds[i])
                        targetPhase = i + 1;
                }
            }

            if (targetPhase > state.BossPhase)
            {
                state.BossPhase = targetPhase;
                if (spec.SupportsBossRegenShield)
                    state.BossRegenShieldRatio = 1f;
                if (spec.SupportsSwarmSummon)
                    state.SwarmWavesRequested++;
                if (spec.SupportsFocusFireCounter)
                {
                    state.IsHazardActive = true;
                    state.IsFocusFireCounterWindowOpen = true;
                    state.FocusFireWindowRemainingSeconds = Math.Max(3.0f, spec.PeriodicHazardDurationSeconds);
                }
            }

            if (clamped <= 0f && !state.IsDefeatConditionMet)
            {
                if (spec.Kind == CosmicActMechanicKind.WorldEaterThreePhases
                    || spec.Kind == CosmicActMechanicKind.TenHeroesCitadelStasis)
                {
                    state.IsVictoryConditionMet = true;
                }
            }

            return state.BossPhase;
        }

        public static bool RegisterFocusFireCounter(CosmicActMechanicRuntimeState state)
        {
            if (state == null || !state.IsFocusFireCounterWindowOpen) return false;
            state.StasisWavesCountered++;
            state.IsFocusFireCounterWindowOpen = false;
            state.FocusFireWindowRemainingSeconds = 0f;
            state.IsHazardActive = false;
            state.HazardActiveRemainingSeconds = 0f;
            state.HazardTimerSeconds = 0f;
            return true;
        }

        public static bool RegisterGravityMineTriggered(CosmicActMechanicRuntimeState state)
        {
            if (state == null || state.Kind != CosmicActMechanicKind.RiftPortalsAndGravityMines) return false;
            state.GravityMinesTriggered++;
            return true;
        }

        /// <summary>
        /// Fator de redução de dano (0..0.95) sobre o alvo principal/chefe do ato.
        /// No Ato II, retorna 0.75 (75%) enquanto restarem Pilones Relé de Escudo ativos.
        /// </summary>
        public static float GetDamageReductionFactor(
            CosmicActMechanicRuntimeState state,
            PolarityShieldMode incomingAttackPolarity = PolarityShieldMode.None)
        {
            if (state == null) return 0f;
            var spec = GetSpec(state.ActId);

            switch (state.Kind)
            {
                case CosmicActMechanicKind.ShieldRelayPylons:
                    return state.SubObjectivesAlive > 0 ? spec.DamageReductionWhileSubObjectivesAlive : 0f;

                case CosmicActMechanicKind.RiftPortalsAndGravityMines:
                    return state.SubObjectivesAlive > 0 ? spec.DamageReductionWhileSubObjectivesAlive : 0f;

                case CosmicActMechanicKind.DualPolarityWings:
                    if (incomingAttackPolarity != PolarityShieldMode.None && incomingAttackPolarity == state.ActivePolarity)
                        return spec.PolarityResonantDamageReduction;
                    return 0f;

                case CosmicActMechanicKind.WorldEaterThreePhases:
                    return state.BossRegenShieldRatio > 0.05f ? 0.40f : 0f;

                case CosmicActMechanicKind.TenHeroesCitadelStasis:
                    return state.IsHazardActive ? spec.DamageReductionWhileSubObjectivesAlive : 0f;

                default:
                    return 0f;
            }
        }

        public static float GetIncomingDamageMultiplier(
            CosmicActMechanicRuntimeState state,
            PolarityShieldMode incomingAttackPolarity = PolarityShieldMode.None)
        {
            float red = GetDamageReductionFactor(state, incomingAttackPolarity);
            if (red < 0f) red = 0f;
            if (red > 0.95f) red = 0.95f;
            return 1f - red;
        }

        public static float GetProtectedObjectiveIntegrity01(CosmicActMechanicRuntimeState state)
        {
            if (state == null || state.ProtectedObjectiveMaxHp <= 0f) return 1f;
            float hpPart = Math.Max(0f, Math.Min(1f, state.ProtectedObjectiveHp / state.ProtectedObjectiveMaxHp));
            if (state.ProtectedObjectiveMaxShield <= 0f) return hpPart;
            float shPart = Math.Max(0f, Math.Min(1f, state.ProtectedObjectiveShield / state.ProtectedObjectiveMaxShield));
            return Math.Max(0f, Math.Min(1f, hpPart * 0.72f + shPart * 0.28f));
        }

        private static void EvaluateProtectVictory(CosmicActMechanicRuntimeState state)
        {
            if (state == null || state.IsDefeatConditionMet) return;
            if ((state.Kind == CosmicActMechanicKind.MothershipDefense
                 || state.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm)
                && state.RequiredPlayerKills > 0
                && state.PlayerKills >= state.RequiredPlayerKills)
            {
                state.IsVictoryConditionMet = true;
            }
        }

        private static List<CosmicActMechanicSpec> BuildSpecs()
        {
            return new List<CosmicActMechanicSpec>
            {
                // ==================== ATO I ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act1Id,
                    ActNumber = 1,
                    Kind = CosmicActMechanicKind.MothershipDefense,
                    BadgeLabelPt = "DEFESA DA NAVE-MÃE",
                    BadgeLabelEn = "MOTHERSHIP DEFENSE",
                    SummaryPt = "Proteja os escudos e o casco da Nave-Mãe Planetária e abata 10 naves hostis.",
                    SummaryEn = "Protect the Planetary MotherShip shields and hull and destroy 10 hostile ships.",
                    SubObjectiveLabelPt = "Casco da Nave-Mãe",
                    SubObjectiveLabelEn = "MotherShip Hull",
                    SubObjectiveCount = 0,
                    ProtectObjective = true,
                    RequiredPlayerKills = 10,
                    ProtectedObjectiveMaxHp = 5000f,
                    ProtectedObjectiveMaxShield = 2000f,
                    HazardAlertPt = "Nave-Mãe sob ataque direto!",
                    HazardAlertEn = "MotherShip under direct fire!",
                    CounterActionHintPt = "Abata 10 naves inimigas para vencer e atracar.",
                    CounterActionHintEn = "Destroy 10 hostile ships to win and dock."
                },

                // ==================== ATO II ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act2Id,
                    ActNumber = 2,
                    Kind = CosmicActMechanicKind.ShieldRelayPylons,
                    BadgeLabelPt = "3 PILONES RELÉ",
                    BadgeLabelEn = "3 RELAY PYLONS",
                    SummaryPt = "3 Pilones Relé de Escudo reduzem o dano no Cruzador Catedral em 75% até serem destruídos.",
                    SummaryEn = "3 Shield Relay Pylons cut damage to the Cathedral Cruiser by 75% until destroyed.",
                    SubObjectiveLabelPt = "Pilones Relé",
                    SubObjectiveLabelEn = "Relay Pylons",
                    SubObjectiveCount = 3,
                    DamageReductionWhileSubObjectivesAlive = Act2RelayDamageReduction,
                    BossTitlePt = "DREADNOUGHT INQUISIDOR · MALAKOR",
                    BossTitleEn = "INQUISITOR DREADNOUGHT · MALAKOR",
                    HazardAlertPt = "Escudo Relé ativo (-75% dano no Cruzador Catedral).",
                    HazardAlertEn = "Relay Shield active (-75% damage to Cathedral Cruiser).",
                    CounterActionHintPt = "Destrua os 3 Pilones Relé antes de focar [F1] na Capitânia.",
                    CounterActionHintEn = "Destroy all 3 Relay Pylons before focusing [F1] on the Flagship."
                },

                // ==================== ATO III ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act3Id,
                    ActNumber = 3,
                    Kind = CosmicActMechanicKind.OrbitalSiegeBatteries,
                    BadgeLabelPt = "3 BATERIAS DE CERCO",
                    BadgeLabelEn = "3 SIEGE BATTERIES",
                    SummaryPt = "3 Baterias de Cerco Orbitais com temporizador de sobrecarga escoltam a Nave-Chefe de Artilharia.",
                    SummaryEn = "3 Orbital Siege Batteries with an overload timer escort the Artillery Flagship.",
                    SubObjectiveLabelPt = "Baterias de Cerco",
                    SubObjectiveLabelEn = "Siege Batteries",
                    SubObjectiveCount = 3,
                    PeriodicHazardIntervalSeconds = 24f,
                    PeriodicHazardWarningSeconds = 4.5f,
                    PeriodicHazardDurationSeconds = 4.0f,
                    BossTitlePt = "GÊMEOS DE CERCO · VEX & KHORN",
                    BossTitleEn = "SIEGE TWINS · VEX & KHORN",
                    HazardAlertPt = "Sobrecarga iminente nas Baterias de Cerco Orbitais!",
                    HazardAlertEn = "Overload imminent on the Orbital Siege Batteries!",
                    CounterActionHintPt = "Derrube as 3 baterias antes da sobrecarga para silenciar o bombardeio.",
                    CounterActionHintEn = "Destroy all 3 batteries before overload to silence the barrage."
                },

                // ==================== ATO IV ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act4Id,
                    ActNumber = 4,
                    Kind = CosmicActMechanicKind.GravityWellsAndChronoPulses,
                    BadgeLabelPt = "POÇO GRAV. & PULSO CRONO",
                    BadgeLabelEn = "GRAVITY WELL & CHRONO",
                    SummaryPt = "Poços Gravitacionais e Pulsos Crono periódicos drenam energia se não usar Turbo durante o pulso.",
                    SummaryEn = "Periodic Gravity Wells and Chrono Pulses drain energy unless Turbo is active.",
                    SubObjectiveLabelPt = "Pulsos Crono",
                    SubObjectiveLabelEn = "Chrono Pulses",
                    SubObjectiveCount = 0,
                    PeriodicHazardIntervalSeconds = 16f,
                    PeriodicHazardWarningSeconds = 3.5f,
                    PeriodicHazardDurationSeconds = 4.0f,
                    HazardDrainPerSecond = 22f,
                    BossTitlePt = "LEVIATÃ DA SINGULARIDADE · VORAX",
                    BossTitleEn = "SINGULARITY LEVIATHAN · VORAX",
                    HazardAlertPt = "ALERTA CRONO: Acione o Turbo para escapar da drenagem gravitacional!",
                    HazardAlertEn = "CHRONO ALERT: Engage Turbo to escape gravitational drain!",
                    CounterActionHintPt = "Mantenha Turbo ativo durante o Pulso Crono e [F2] na Cúpula.",
                    CounterActionHintEn = "Hold Turbo during the Chrono Pulse and [F2] for Escort Dome."
                },

                // ==================== ATO V ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act5Id,
                    ActNumber = 5,
                    Kind = CosmicActMechanicKind.PlanetaryArkEscort,
                    BadgeLabelPt = "ESCOLTA DA ARCA",
                    BadgeLabelEn = "ARK ESCORT",
                    SummaryPt = "Escolta da Arca Planetária Aliada com casco e escudo próprios contra 3 ondas Arconte.",
                    SummaryEn = "Escort the allied Planetary Ark with its own hull and shield against 3 Archon waves.",
                    SubObjectiveLabelPt = "Casco da Arca",
                    SubObjectiveLabelEn = "Ark Hull",
                    SubObjectiveCount = 0,
                    ProtectObjective = true,
                    ProtectedObjectiveMaxHp = 9000f,
                    ProtectedObjectiveMaxShield = 3500f,
                    HazardAlertPt = "Arca Planetária sob cerco concentrado!",
                    HazardAlertEn = "Planetary Ark under concentrated siege!",
                    CounterActionHintPt = "Intercepte Dreadnoughts e Leviatãs antes que alcancem a Arca.",
                    CounterActionHintEn = "Intercept Dreadnoughts and Leviathans before they reach the Ark."
                },

                // ==================== ATO VI ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act6Id,
                    ActNumber = 6,
                    Kind = CosmicActMechanicKind.WorldEaterThreePhases,
                    BadgeLabelPt = "CHEFE 3 FASES",
                    BadgeLabelEn = "3-PHASE BOSS",
                    SummaryPt = "Devorador de Mundos em 3 fases (100% / 65% / 30% HP) com escudo regenerativo e enxame.",
                    SummaryEn = "World-Eater in 3 phases (100% / 65% / 30% HP) with regenerating shield and swarm.",
                    SubObjectiveLabelPt = "Devorador de Mundos",
                    SubObjectiveLabelEn = "World-Eater",
                    SubObjectiveCount = 0,
                    BossPhaseThresholds = new[] { 1.0f, 0.65f, 0.30f },
                    SupportsBossRegenShield = true,
                    SupportsSwarmSummon = true,
                    BossTitlePt = "FORTALEZA PLANETÁRIA · DEVORADOR DE MUNDOS",
                    BossTitleEn = "PLANETARY FORTRESS · WORLD-EATER",
                    HazardAlertPt = "Escudo regenerativo e enxame Arconte mobilizados!",
                    HazardAlertEn = "Regenerating shield and Archon swarm deployed!",
                    CounterActionHintPt = "Quebre o escudo regenerativo rápido antes que a fase se recupere.",
                    CounterActionHintEn = "Break the regenerating shield quickly before the phase recovers."
                },

                // ==================== ATO VII ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act7Id,
                    ActNumber = 7,
                    Kind = CosmicActMechanicKind.RiftPortalsAndGravityMines,
                    BadgeLabelPt = "3 PORTAIS & MINAS",
                    BadgeLabelEn = "3 PORTALS & MINES",
                    SummaryPt = "3 Portais de Fenda Dimensional e Minas Gravitacionais protegem o cinturão de Kieran.",
                    SummaryEn = "3 Dimensional Rift Portals and Gravity Mines guard Kieran's debris belt.",
                    SubObjectiveLabelPt = "Portais de Fenda",
                    SubObjectiveLabelEn = "Rift Portals",
                    SubObjectiveCount = 3,
                    DamageReductionWhileSubObjectivesAlive = Act7RiftVeilDamageReduction,
                    HasGravityMines = true,
                    BossTitlePt = "CRUZADOR SOMBRIO · FENDA",
                    BossTitleEn = "DARK CRUISER · RIFT",
                    HazardAlertPt = "Minas Gravitacionais armadas no cinturão de destroços!",
                    HazardAlertEn = "Gravity Mines armed inside the debris belt!",
                    CounterActionHintPt = "Feche os 3 Portais de Fenda para expor o Cruzador Sombrio.",
                    CounterActionHintEn = "Close all 3 Rift Portals to expose the Dark Cruiser."
                },

                // ==================== ATO VIII ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act8Id,
                    ActNumber = 8,
                    Kind = CosmicActMechanicKind.DualPolarityWings,
                    BadgeLabelPt = "POLARIDADE SOLAR/SOMBRA",
                    BadgeLabelEn = "SOLAR/SHADOW POLARITY",
                    SummaryPt = "Alas Solar e Sombra alternam escudo ressonante a cada 18s.",
                    SummaryEn = "Solar and Shadow wings swap resonant shield polarity every 18s.",
                    SubObjectiveLabelPt = "Polaridade Ativa",
                    SubObjectiveLabelEn = "Active Polarity",
                    SubObjectiveCount = 2,
                    PolarityResonantDamageReduction = Act8ResonantDamageReduction,
                    PeriodicHazardIntervalSeconds = Act8PolaritySwapIntervalSeconds,
                    PeriodicHazardWarningSeconds = 3.0f,
                    PeriodicHazardDurationSeconds = 0.5f,
                    BossTitlePt = "LEVIATÃ DO ECLIPSE",
                    BossTitleEn = "ECLIPSE LEVIATHAN",
                    HazardAlertPt = "Inversão de polaridade ressonante iminente!",
                    HazardAlertEn = "Resonant polarity inversion imminent!",
                    CounterActionHintPt = "Ataque com a polaridade oposta para ignorar o escudo ressonante.",
                    CounterActionHintEn = "Strike with the opposite polarity to bypass the resonant shield."
                },

                // ==================== ATO IX ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act9Id,
                    ActNumber = 9,
                    Kind = CosmicActMechanicKind.CivilianFreightersAndEmpStorm,
                    BadgeLabelPt = "3 CARGUEIROS & EMP",
                    BadgeLabelEn = "3 FREIGHTERS & EMP",
                    SummaryPt = "Proteja 3 Cargueiros Civis (180 Refugiados) sob Rajadas EMP Iônicas e abata 12 naves hostis.",
                    SummaryEn = "Protect 3 Civilian Freighters (180 Refugees) under Ionic EMP bursts and destroy 12 hostiles.",
                    SubObjectiveLabelPt = "Cargueiros Civis",
                    SubObjectiveLabelEn = "Civilian Freighters",
                    SubObjectiveCount = Act9TotalFreighters,
                    ProtectObjective = true,
                    RequiredPlayerKills = 12,
                    ProtectedObjectiveMaxHp = 7500f,
                    ProtectedObjectiveMaxShield = 3000f,
                    ProtectedRefugeesCount = Act9TotalRefugees,
                    PeriodicHazardIntervalSeconds = 15f,
                    PeriodicHazardWarningSeconds = 3.0f,
                    PeriodicHazardDurationSeconds = 3.5f,
                    HazardDrainPerSecond = 18f,
                    BossTitlePt = "ENCOURAÇADO IMPERIAL",
                    BossTitleEn = "IMPERIAL DREADNOUGHT",
                    HazardAlertPt = "Rajada EMP Iônica chegando na rota dos 3 cargueiros!",
                    HazardAlertEn = "Ionic EMP burst incoming across the 3-freighter lane!",
                    CounterActionHintPt = "Abata 12 naves inimigas mantendo ao menos 1 cargueiro intacto.",
                    CounterActionHintEn = "Destroy 12 hostile ships while keeping at least 1 freighter alive."
                },

                // ==================== ATO X ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act10Id,
                    ActNumber = 10,
                    Kind = CosmicActMechanicKind.TenHeroesCitadelStasis,
                    BadgeLabelPt = "10 HERÓIS & ESTASE",
                    BadgeLabelEn = "10 HEROES & STASIS",
                    SummaryPt = "Esquadrões dos 10 Heróis contra a Cidadela de Estase de Malakor (3 fases + Ondas de Estase contra-atacadas com [F1]).",
                    SummaryEn = "10 Heroes' squadrons vs Malakor's Stasis Citadel (3 phases + Stasis Waves countered with [F1] Focus Fire).",
                    SubObjectiveLabelPt = "Esquadrões Aliados",
                    SubObjectiveLabelEn = "Allied Squadrons",
                    SubObjectiveCount = 10,
                    AlliedHeroSquadronCount = 10,
                    DamageReductionWhileSubObjectivesAlive = Act10StasisShieldReduction,
                    BossPhaseThresholds = new[] { 1.0f, 0.65f, 0.30f },
                    SupportsFocusFireCounter = true,
                    PeriodicHazardIntervalSeconds = 20f,
                    PeriodicHazardWarningSeconds = 3.5f,
                    PeriodicHazardDurationSeconds = 5.0f,
                    BossTitlePt = "CIDADELA DE ESTASE · MALAKOR",
                    BossTitleEn = "STASIS CITADEL · MALAKOR",
                    HazardAlertPt = "Onda de Estase detectada na Cidadela de Malakor!",
                    HazardAlertEn = "Stasis Wave detected at Malakor's Citadel!",
                    CounterActionHintPt = "Use [F1] Focus Fire agora para romper a Onda de Estase!",
                    CounterActionHintEn = "Trigger [F1] Focus Fire now to shatter the Stasis Wave!"
                }
            };
        }

        private static Dictionary<string, CosmicActMechanicSpec> BuildIndex(List<CosmicActMechanicSpec> specs)
        {
            var dict = new Dictionary<string, CosmicActMechanicSpec>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < specs.Count; i++)
                dict[specs[i].ActId] = specs[i];
            return dict;
        }
    }
}
