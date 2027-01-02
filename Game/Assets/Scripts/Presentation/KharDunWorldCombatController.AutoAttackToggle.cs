using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Modo ATAQUE AUTOMÁTICO (botão da espada cósmica, t812u) no combate de Khar-Dûn / Cidade do Koor.
    /// Inteligente: só engaja hostis reais (e Coletor Dourado esperando/fugindo como alvo prioritário), alcançáveis por caminho A* válido
    /// e dentro do raio curto (6,5 m; coleira 10 m), priorizando quem já está em combate, ignorando entidades em retorno/emergência/desnível
    /// ou do outro lado de abismo/parede e soltando imediatamente alvos auto-adquiridos ao andar manualmente.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private float _autoAttackIdleSeconds = 99f;
        private CombatUnitState _autoAttackLeaderRef;
        private bool _autoAttackWasOn;
        private bool _explicitClickedTarget;
        private readonly List<AutoAttackCandidate> _autoAttackScratch = new List<AutoAttackCandidate>(32);
        private int _autoRotationCursor;
        private int _lastAutoRotationVersion;
        private WorldEnemy _autoRotationTargetRef;

        private void TickAutoAttackToggle(float dt)
        {
            // Troca de líder: solta o engajamento atual; o toggle continua como estava.
            if (_autoAttackLeaderRef != Hero)
            {
                if (_autoAttackLeaderRef != null && AutoAttackToggleState.Enabled) { _target = null; _autoHuntChainActive = false; _explicitClickedTarget = false; }
                _autoAttackLeaderRef = Hero;
                _autoRotationCursor = 0;
                _autoRotationTargetRef = null;
            }
            if (!AutoAttackToggleState.Enabled)
            {
                if (_autoAttackWasOn)
                {
                    _autoAttackWasOn = false;
                    _autoHuntChainActive = false;
                    if (!_explicitClickedTarget && _target != null)
                    {
                        _target = null;
                        _queuedSlot = -1;
                        _scene?.ClearClickMove();
                    }
                }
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

            Vector3 hp3 = HeroPos;
            Vector2 hp = Flat2(hp3);
            bool curOk = _target != null && IsTargetable(_target);
            if (_explicitClickedTarget && curOk)
            {
                // Mantém clique explícito sem forçar aggro/LOS (permite clicar em monstro visível a ~8 m),
                // mas solta se entrou em cooldown de inalcançável ou ficou em desnível vertical excessivo.
                if (!IsAutoTargetOnUnreachableCooldown(_target) && AutoAttackToggleRules.HasVerticalDeltaOk(hp3.y, EnemyPos(_target).y))
                {
                    _autoHuntChainActive = true;
                    return;
                }
                curOk = false;
                _explicitClickedTarget = false;
                _target = null;
                _queuedSlot = -1;
                _autoHuntChainActive = false;
                _scene.ClearClickMove();
            }
            if (!curOk) _explicitClickedTarget = false;

            float curDist = curOk ? AutoCombatRules.SurfaceDistance(hp, Flat2(EnemyPos(_target)), TargetBodyRadius(_target)) : 0f;
            bool curReachable = curOk && IsReachableForAutoAttack(_target, curDist);
            if (curOk && !curReachable)
            {
                // Alvo auto-adquirido ficou inalcançável (abismo/parede/desnível/fase inválida/cooldown): solta já!
                curOk = false;
                _target = null;
                _queuedSlot = -1;
                _autoHuntChainActive = false;
                _scene.ClearClickMove();
            }

            _autoAttackScratch.Clear();
            if (!AutoAttackToggleRules.KeepCurrentTarget(curOk, curReachable, curDist))
            {
                float preFilterRadius = AutoAttackToggleRules.AggroRadiusMeters + 0.5f;
                for (int i = -1; i < _enemies.Count; i++)
                {
                    var e = i < 0 ? _boss : _enemies[i];
                    if (e == null || e.State == EnemyState.Return) continue;
                    bool ok = IsTargetable(e) && !(e.IsBoss && !_bossEngaged);
                    if (!ok || !IsJackpotAutoAttackEligible(e)) continue;
                    Vector3 p = EnemyPos(e);
                    if (!AutoAttackToggleRules.HasVerticalDeltaOk(hp3.y, p.y)) continue;
                    float bodyR = TargetBodyRadius(e);
                    float surfDist = AutoCombatRules.SurfaceDistance(hp, Flat2(p), bodyR);
                    if (surfDist > preFilterRadius) continue;
                    bool reachable = IsReachableForAutoAttack(e, surfDist);
                    bool engaged = e.IsBoss ? _bossEngaged : (e.State == EnemyState.Chase || e.State == EnemyState.Attack);
                    _autoAttackScratch.Add(new AutoAttackCandidate(i, p.x, p.z, bodyR, ok, reachable, engaged, passiveNeutral: false, isPriorityTarget: e.IsJackpotGoblin));
                }
            }

            int pick;
            var d = AutoAttackToggleRules.Decide(true, curOk, curReachable, curDist, hp.x, hp.y, _autoAttackScratch, out pick);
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
            // Wait: nada alcançável no raio. Se o alvo atual saiu da coleira, ficou inválido ou inalcançável, solta e limpa caminho.
            if (_target != null && (!curOk || !curReachable || curDist > AutoAttackToggleRules.LeashMeters))
            {
                _target = null;
                _explicitClickedTarget = false;
                _queuedSlot = -1;
                _autoHuntChainActive = false;
                _scene.ClearClickMove();
            }
        }

        private bool CanAutoRotationCastSlot(ClassSkillBarSlotData s, float targetSurfaceDist)
        {
            if (s == null || !s.HasSkill || !s.IsUnlocked || Hero == null || ClassSkillBarAndCooldownSystem.IsTacticalOnly(s))
                return false;
            if (Hero.GetEffectiveSkillCooldown(s.SkillId) > 0.01f)
                return false;
            if (HeroSkillBlockedByStatus(s))
                return false;
            if (Hero.CurrentMp < EffectiveSkillMpCost(s))
                return false;
            if (IsSupportSlot(s) || IsSelfOrGroundPhysicsSpell(s.SkillId))
                return true;
            return targetSurfaceDist <= SlotRangeMeters(s) + 0.5f;
        }

        private bool TryTriggerAutoAttackRotationSkill(float targetSurfaceDist)
        {
            if (!AutoAttackToggleState.Enabled || Hero == null || Session == null || _target == null
                || !IsTargetable(_target) || IsHeroCastingActive || _queuedSlot >= 0)
                return false;

            if (_autoRotationTargetRef != _target)
            {
                _autoRotationTargetRef = _target;
                _autoRotationCursor = 0;
            }
            if (_lastAutoRotationVersion != AutoAttackSkillRotationState.Version)
            {
                _lastAutoRotationVersion = AutoAttackSkillRotationState.Version;
                _autoRotationCursor = 0;
            }

            var config = AutoAttackSkillRotationState.GetFor(Session, Hero);
            if (config == null || config.Count == 0)
                return false;

            var slots = Session.GetActiveHeroSkillBarSlots(Hero);
            int slotIdx = AutoAttackSkillRotationSelector.PickNextReadySkillSlotIndex(
                config,
                slots,
                s => CanAutoRotationCastSlot(s, targetSurfaceDist),
                ref _autoRotationCursor);
            if (slotIdx < 0)
                return false;

            TryUseSlot(slotIdx);
            return true;
        }
    }
}
