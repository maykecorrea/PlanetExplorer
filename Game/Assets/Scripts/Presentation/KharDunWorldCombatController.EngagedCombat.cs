using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Combate engajado de raio curto (t667u/t668u). Ao usar uma habilidade (hotbar) ou clicar/Espaço para bater, o herói entra
    /// em combate e, enquanto houver inimigo hostil vivo no raio (<see cref="EngagedCombatRules.RadiusMeters"/>, 3 m), escolhe o
    /// mais próximo e deixa o sistema existente (TickHeroEngage: aproximar, virar, golpe básico com recarga/attack speed) fazer o
    /// resto. Não duplica alvo/ataque: só alimenta _target. Todos os monstros do controlador são hostis (NPC/pet/aliado/coletável
    /// vivem em outros sistemas e nunca entram em _enemies/_boss).
    /// Sai: sem inimigos no raio (após ExitLingerSeconds), WASD, menu/diálogo/cutscene (hook na cena), morte, área segura.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private bool _engagedCombat;
        private float _engagedEmptySeconds;
        private WorldEnemy _engagedLastPick;
        private readonly Dictionary<WorldEnemy, float> _engagedBlacklist = new Dictionary<WorldEnemy, float>(8);
        private readonly List<WorldEnemy> _engagedBlacklistPruneScratch = new List<WorldEnemy>(8);

        /// <summary>Herói em combate engajado. Para o sistema de animação (postura de combate) ler.</summary>
        public bool IsInCombat => _engagedCombat;
        /// <summary>Disparado ao entrar (true) e ao sair (false) do combate engajado.</summary>
        public event Action<bool> InCombatChanged;
        /// <summary>Hook opcional: devolve true quando o herói está em área segura (acampamento/nave); sai do modo.</summary>
        public Func<bool> EngagedCombatSafeAreaCheck;

        public void EnterEngagedCombat()
        {
            if (_scene == null || Hero == null || _heroDeathTimer > 0f) return;
            _engagedEmptySeconds = 0f;
            if (_engagedCombat) return;
            if (EngagedCombatSafeAreaCheck != null && EngagedCombatSafeAreaCheck()) return;
            _engagedCombat = true;
            InCombatChanged?.Invoke(true);
        }

        public void ExitEngagedCombat()
        {
            _engagedLastPick = null;
            if (!_engagedCombat) return;
            _engagedCombat = false;
            _engagedEmptySeconds = 0f;
            InCombatChanged?.Invoke(false);
        }

        private bool IsEngagedBlacklisted(WorldEnemy e)
        {
            if (e == null) return true;
            if (!_engagedBlacklist.TryGetValue(e, out float until)) return false;
            if (Time.time >= until)
            {
                _engagedBlacklist.Remove(e);
                return false;
            }
            return true;
        }

        private void PruneExpiredEngagedBlacklist()
        {
            if (_engagedBlacklist.Count == 0) return;
            float now = Time.time;
            _engagedBlacklistPruneScratch.Clear();
            foreach (var kv in _engagedBlacklist)
            {
                if (now >= kv.Value || !IsAlive(kv.Key))
                    _engagedBlacklistPruneScratch.Add(kv.Key);
            }
            for (int i = 0; i < _engagedBlacklistPruneScratch.Count; i++)
                _engagedBlacklist.Remove(_engagedBlacklistPruneScratch[i]);
        }

        private void TickEngagedCombat(float dt)
        {
            if (!_engagedCombat) return;
            PruneExpiredEngagedBlacklist();

            bool manualMove = DesktopInputRouter.GetMoveVector().sqrMagnitude > 0.01f && !_clickedEnemyThisFrame;
            bool safe = EngagedCombatSafeAreaCheck != null && EngagedCombatSafeAreaCheck();
            if (EngagedCombatRules.ShouldExitImmediately(_heroDeathTimer > 0f, _scene.IsAnyNonPartyModalOpen, safe, manualMove))
            {
                ExitEngagedCombat();
                return;
            }

            // Skill na fila ou alvo golpeável (clicado/travado/escolhido): o TickHeroEngage existente cuida de aproximar e golpear.
            if (_queuedSlot >= 0 || (_target != null && IsTargetable(_target))) { _engagedEmptySeconds = 0f; return; }

            // Alvo escolhido por nós que sumiu vivo e golpeável (caminho impossível): fica na lista negra temporária para evitar oscilação A <-> B.
            if (_engagedLastPick != null && IsTargetable(_engagedLastPick))
                _engagedBlacklist[_engagedLastPick] = Time.time + EngagedCombatRules.UnreachableBlacklistSeconds;
            _engagedLastPick = null;

            var next = FindEngagedTarget();
            if (next != null)
            {
                _target = next;
                _engagedLastPick = next;
                _queuedSlot = -1;
                _autoRetargetSeconds = 0f;
                _engagedEmptySeconds = 0f;
                return;
            }
            _engagedEmptySeconds += dt;
            if (EngagedCombatRules.ShouldExitAfterLinger(_engagedEmptySeconds)) ExitEngagedCombat();
        }

        /// <summary>Inimigo hostil vivo e golpeável mais próximo (superfície) dentro do raio de engajamento.</summary>
        private WorldEnemy FindEngagedTarget()
        {
            WorldEnemy best = null;
            float bestDist = float.MaxValue;
            float radius = EngagedCombatRules.RadiusMeters;
            Vector3 heroPos = HeroPos;
            Vector2 hp = Flat2(heroPos);
            Transform heroTf = _scene != null ? _scene.HeroTransform : null;
            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (e == null || !IsTargetable(e) || IsEngagedBlacklisted(e)) continue;
                if (e.IsBoss && !_bossEngaged) continue;
                if (e.State == EnemyState.Return) continue; // voltando ao ponto de origem (leash)
                if (!IsJackpotAutoAttackEligible(e)) continue;
                if (IsAutoTargetOnUnreachableCooldown(e)) continue;
                Vector3 ep = EnemyPos(e);
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, ep.y)) continue;
                float d = AutoCombatRules.SurfaceDistance(hp, Flat2(ep), TargetBodyRadius(e));
                if (!EngagedCombatRules.IsWithinRadius(d, radius) || d >= bestDist) continue;
                if (!HasClearAttackLineOfSightForTarget(heroPos, e, heroTf)) continue;
                bestDist = d; best = e;
            }
            return best;
        }
    }
}
