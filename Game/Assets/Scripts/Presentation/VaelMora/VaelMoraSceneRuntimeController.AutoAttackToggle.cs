using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Modo ATAQUE AUTOMÁTICO (botão da espada cósmica, t812u) em Vael-Mora (superfície e arena).
    /// Ligado: sem alvo, trava o mob/boss hostil mais próximo dentro do raio de agressão e deixa o
    /// TickSurfaceAutoEngage existente aproximar e golpear; encadeia o próximo ao abater.
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        private float _vmAutoAttackIdleSeconds = 99f;
        private object _vmAutoAttackLeaderRef;
        private bool _vmAutoAttackWasOn;
        private readonly List<AutoAttackCandidate> _vmAutoAttackScratch = new List<AutoAttackCandidate>(32);
        private readonly List<SurfaceMob> _vmAutoAttackMobs = new List<SurfaceMob>(32);

        private void TickVaelAutoAttackToggle(float dt, Vector3 feet, bool movingWithKeys, bool keysBlocked)
        {
            object leader = Session != null && Session.PlayerSquad != null && Session.PlayerSquad.Count > 0 ? Session.PlayerSquad[0] : null;
            if (_vmAutoAttackLeaderRef != leader)
            {
                if (_vmAutoAttackLeaderRef != null && AutoAttackToggleState.Enabled)
                {
                    _lockedTarget = null;
                    ClearLockedBossTarget();
                    _autoHuntChainActive = false;
                }
                _vmAutoAttackLeaderRef = leader;
            }
            if (!AutoAttackToggleState.Enabled)
            {
                if (_vmAutoAttackWasOn)
                {
                    _vmAutoAttackWasOn = false;
                    _autoHuntChainActive = false;
                    _lockedTarget = null;
                    ClearLockedBossTarget();
                    _queuedSkillSlot = -1;
                }
                return;
            }
            _vmAutoAttackWasOn = true;
            if (Mode != VmMode.Surface && Mode != VmMode.Arena) return;

            bool manual = movingWithKeys && !_clickedEnemyThisFrame;
            bool paused = AutoAttackToggleRules.UpdatePause(manual, dt, ref _vmAutoAttackIdleSeconds);
            if (manual)
            {
                _autoHuntChainActive = false;
                _clickMoveGoal = null;
                if (AutoAttackToggleRules.ShouldDropTargetOnManualMove(true, _explicitClickedTarget))
                {
                    _lockedTarget = null;
                    ClearLockedBossTarget();
                    _queuedSkillSlot = -1;
                }
                _explicitClickedTarget = false;
                return;
            }

            bool dead = _heroUnit != null && _heroUnit.CurrentHp <= 0;
            bool canAct = AutoAttackToggleRules.CanAct(true, dead || _hero == null, false, paused, keysBlocked);
            if (!canAct) return;

            Vector2 f = new Vector2(feet.x, feet.z);
            bool curOk = false;
            float curDist = 0f;
            if (_lockedTarget != null && _lockedTarget.Alive && _lockedTarget.T != null && _lockedTarget.T.gameObject.activeInHierarchy)
            {
                bool curReachable = _explicitClickedTarget
                    || (Mathf.Abs(_lockedTarget.T.position.y - feet.y) <= AutoAttackToggleRules.MaxVerticalDeltaMeters
                        && CombatLineOfSightAndDetour.HasCombatLineOfSight(feet, _lockedTarget.T.position, _hero, _lockedTarget.T));
                curOk = curReachable;
                curDist = AutoCombatRules.SurfaceDistance(f, new Vector2(_lockedTarget.T.position.x, _lockedTarget.T.position.z), Mathf.Max(0.5f, _lockedTarget.Body));
            }
            else if (_lockedBossKind != VmBossTargetKind.None && IsBossTargetValid(_lockedBossKind, _lockedBossIndex)
                && TryGetBossTargetInfo(_lockedBossKind, _lockedBossIndex, feet, out Vector3 bp, out _, out float br, out _, out _))
            {
                curOk = true;
                curDist = AutoCombatRules.SurfaceDistance(f, new Vector2(bp.x, bp.z), br);
            }

            // Alvo clicado explicitamente pelo jogador (1x ou 2x): NUNCA soltar por causa da coleira do Auto-Ataque!
            if (_explicitClickedTarget && curOk)
            {
                _autoHuntChainActive = true;
                return;
            }
            if (!curOk) _explicitClickedTarget = false;

            if (curOk && curDist <= AutoAttackToggleRules.LeashMeters)
            {
                _autoHuntChainActive = true;
                return;
            }

            // Candidatos: mobs de superfície (índice >= 0) e boss/soldados (codificados como índice negativo).
            _vmAutoAttackScratch.Clear();
            _vmAutoAttackMobs.Clear();
            float preDist = AutoAttackToggleRules.AggroRadiusMeters + 1.5f;
            for (int i = 0; i < SurfaceMobs.Count; i++)
            {
                var m = SurfaceMobs[i];
                bool ok = m != null && m.Alive && m.T != null && m.T.gameObject.activeInHierarchy;
                bool reachable = false;
                if (ok)
                {
                    float sd = AutoCombatRules.SurfaceDistance(f, new Vector2(m.T.position.x, m.T.position.z), Mathf.Max(0.5f, m.Body));
                    if (sd <= preDist && Mathf.Abs(m.T.position.y - feet.y) <= AutoAttackToggleRules.MaxVerticalDeltaMeters)
                        reachable = CombatLineOfSightAndDetour.HasCombatLineOfSight(feet, m.T.position, _hero, m.T);
                }
                _vmAutoAttackMobs.Add(m);
                _vmAutoAttackScratch.Add(new AutoAttackCandidate(_vmAutoAttackMobs.Count - 1,
                    ok ? m.T.position.x : 0f, ok ? m.T.position.z : 0f, ok ? Mathf.Max(0.5f, m.Body) : 0f, ok,
                    reachable: reachable, engaged: false, passiveNeutral: false));
            }

            int pick = AutoAttackToggleRules.PickNearest(f.x, f.y, _vmAutoAttackScratch, AutoAttackToggleRules.AggroRadiusMeters);

            bool foundBoss = FindAutoBossTarget(feet, AutoAttackToggleRules.AggroRadiusMeters, out var bk, out int bi, out _);
            float bossDist = float.MaxValue;
            if (foundBoss && TryGetBossTargetInfo(bk, bi, feet, out Vector3 bpos, out _, out float brad, out _, out _))
                bossDist = AutoCombatRules.SurfaceDistance(f, new Vector2(bpos.x, bpos.z), brad);
            else foundBoss = false;
            if (foundBoss && bossDist > AutoAttackToggleRules.AggroRadiusMeters) foundBoss = false;

            float mobDist = pick >= 0
                ? AutoCombatRules.SurfaceDistance(f, new Vector2(_vmAutoAttackMobs[pick].T.position.x, _vmAutoAttackMobs[pick].T.position.z), Mathf.Max(0.5f, _vmAutoAttackMobs[pick].Body))
                : float.MaxValue;

            if (foundBoss && bossDist <= mobDist)
            {
                _lockedTarget = null;
                _lockedBossKind = bk;
                _lockedBossIndex = bi;
                _queuedSkillSlot = -1;
                _autoHuntChainActive = true;
                _explicitClickedTarget = false;
                _clickMoveGoal = null;
                return;
            }
            if (pick >= 0)
            {
                _lockedTarget = _vmAutoAttackMobs[pick];
                ClearLockedBossTarget();
                _queuedSkillSlot = -1;
                _autoHuntChainActive = true;
                _explicitClickedTarget = false;
                _clickMoveGoal = null;
                return;
            }
            if (!curOk || curDist > AutoAttackToggleRules.LeashMeters)
            {
                if (_lockedTarget != null || _lockedBossKind != VmBossTargetKind.None)
                {
                    _lockedTarget = null;
                    ClearLockedBossTarget();
                    _explicitClickedTarget = false;
                    _queuedSkillSlot = -1;
                }
            }
        }
    }
}
