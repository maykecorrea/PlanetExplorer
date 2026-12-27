using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Modo ATAQUE AUTOMÁTICO (botão da espada cósmica, t812u) no combate de Khar-Dûn / Cidade do Koor.
    /// Inteligente: só engaja hostis reais, alcançáveis por caminho A* válido e dentro do raio curto (9 m),
    /// priorizando quem já está em combate, ignorando entidades passivas/inalcançáveis (ex.: Coletor Dourado
    /// esperando ou do outro lado de abismo/parede) e soltando imediatamente alvos auto-adquiridos ao andar manualmente.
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
                if (_autoAttackWasOn) { _autoAttackWasOn = false; _autoHuntChainActive = false; _explicitClickedTarget = false; _target = null; _queuedSlot = -1; _scene?.ClearClickMove(); }
                return;
            }
            _autoAttackWasOn = true;

            bool manual = DesktopInputRouter.GetMoveVector().sqrMagnitude > 0.01f && !_clickedEnemyThisFrame;
            bool paused = AutoAttackToggleRules.UpdatePause(manual, dt, ref _autoAttackIdleSeconds);
            if (manual)
            {
                _autoHuntChainActive = false;
                _scene?.ClearClickMove();
                if (AutoAttackToggleRules.ShouldDropTargetOnManualMove(true, _explicitClickedTarget))
                {
                    _target = null;
                    _queuedSlot = -1;
                }
                _explicitClickedTarget = false;
                return;
            }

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
            if (curOk && !IsReachableForAutoAttack(_target, curDist))
            {
                // Alvo auto-adquirido ficou inalcançável (abismo/parede/passivo/cooldown): solta já!
                curOk = false;
                _target = null;
                _queuedSlot = -1;
                _autoHuntChainActive = false;
                _scene.ClearClickMove();
            }

            _autoAttackScratch.Clear();
            Vector2 hp = Flat2(HeroPos);
            float preFilterRadius = AutoAttackToggleRules.AggroRadiusMeters + 1.5f;
            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (e == null) continue;
                bool ok = IsTargetable(e) && !(e.IsBoss && !_bossEngaged);
                bool passiveNeutral = e.IsJackpotGoblin && e.JackpotActor != null && e.JackpotActor.Phase != JackpotGoblinPhase.Fleeing;
                if (!ok || passiveNeutral)
                {
                    _autoAttackScratch.Add(new AutoAttackCandidate(i, 0f, 0f, 0f, ok, reachable: false, engaged: false, passiveNeutral: passiveNeutral));
                    continue;
                }
                Vector3 p = EnemyPos(e);
                float bodyR = TargetBodyRadius(e);
                float surfDist = AutoCombatRules.SurfaceDistance(hp, Flat2(p), bodyR);
                bool reachable = surfDist <= preFilterRadius && IsReachableForAutoAttack(e, surfDist);
                bool engaged = e.IsBoss ? _bossEngaged : (e.State == EnemyState.Chase || e.State == EnemyState.Attack);
                _autoAttackScratch.Add(new AutoAttackCandidate(i, p.x, p.z, bodyR, ok, reachable, engaged, passiveNeutral: false));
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
            // Wait: nada alcançável no raio. Se o alvo atual saiu da coleira ou ficou inválido, solta e limpa caminho.
            if (_target != null && (!curOk || curDist > AutoAttackToggleRules.LeashMeters))
            {
                _target = null;
                _explicitClickedTarget = false;
                _queuedSlot = -1;
                _autoHuntChainActive = false;
                _scene.ClearClickMove();
            }
        }
    }
}
