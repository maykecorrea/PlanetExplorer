using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Modo ATAQUE AUTOMÁTICO (botão da espada cósmica, t812u) no combate de Khar-Dûn / Cidade do Koor.
    /// Ligado: sem alvo, escolhe o hostil mais próximo dentro do raio de agressão e alimenta o alvo (_target) do
    /// TickHeroEngage existente (aproximar + golpe básico). Alvo além da coleira é solto e troca pelo próximo.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private float _autoAttackIdleSeconds = 99f;
        private CombatUnitState _autoAttackLeaderRef;
        private bool _autoAttackWasOn;
        private bool _explicitClickedTarget;
        private readonly List<AutoAttackCandidate> _autoAttackScratch = new List<AutoAttackCandidate>(32);

        private void TickAutoAttackToggle(float dt)
        {
            // Troca de líder: solta o engajamento atual; o toggle continua como estava.
            if (_autoAttackLeaderRef != Hero)
            {
                if (_autoAttackLeaderRef != null && AutoAttackToggleState.Enabled) { _target = null; _autoHuntChainActive = false; _explicitClickedTarget = false; }
                _autoAttackLeaderRef = Hero;
            }
            if (!AutoAttackToggleState.Enabled)
            {
                if (_autoAttackWasOn) { _autoAttackWasOn = false; _autoHuntChainActive = false; _explicitClickedTarget = false; _target = null; _queuedSlot = -1; }
                return;
            }
            _autoAttackWasOn = true;

            bool manual = DesktopInputRouter.GetMoveVector().sqrMagnitude > 0.01f && !_clickedEnemyThisFrame;
            bool paused = AutoAttackToggleRules.UpdatePause(manual, dt, ref _autoAttackIdleSeconds);
            if (manual) { _autoHuntChainActive = false; _explicitClickedTarget = false; return; }

            bool blocked = _scene == null || _scene.HeroInputLockSeconds > 0f || _scene.IsAnyNonPartyModalOpen
                || PlanetDiscover.Presentation.Input.UIInputBlocker.AreGameplayKeysBlocked;
            bool canAct = AutoAttackToggleRules.CanAct(true, _heroDeathTimer > 0f || Hero == null, IsHeroInSafeArea, paused, blocked);
            if (!canAct) return;

            bool curOk = _target != null && IsTargetable(_target);
            if (_explicitClickedTarget && curOk)
            {
                _autoHuntChainActive = true;
                return;
            }
            if (!curOk) _explicitClickedTarget = false;
            float curDist = curOk ? AutoCombatRules.SurfaceDistance(Flat2(HeroPos), Flat2(EnemyPos(_target)), TargetBodyRadius(_target)) : 0f;

            _autoAttackScratch.Clear();
            Vector2 hp = Flat2(HeroPos);
            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (e == null) continue;
                bool ok = IsTargetable(e);
                Vector3 p = ok ? EnemyPos(e) : Vector3.zero;
                _autoAttackScratch.Add(new AutoAttackCandidate(i, p.x, p.z, ok ? TargetBodyRadius(e) : 0f, ok));
            }

            int pick;
            var d = AutoAttackToggleRules.Decide(true, curOk, curDist, hp.x, hp.y, _autoAttackScratch, out pick);
            if (d == AutoAttackDecision.KeepTarget)
            {
                _autoHuntChainActive = true;
                return;
            }
            if (d == AutoAttackDecision.Acquire)
            {
                var e = pick < 0 ? _boss : _enemies[pick];
                if (e == null) return;
                if (_target != e)
                {
                    _target = e;
                    _queuedSlot = -1;
                    _autoRetargetSeconds = 0f;
                }
                _explicitClickedTarget = false;
                _autoHuntChainActive = true;
                return;
            }
            // Wait: nada no raio. Se o alvo atual saiu da coleira, solta.
            if (_target != null && (!curOk || curDist > AutoAttackToggleRules.LeashMeters))
            {
                _target = null;
                _explicitClickedTarget = false;
                _queuedSlot = -1;
            }
        }
    }
}
