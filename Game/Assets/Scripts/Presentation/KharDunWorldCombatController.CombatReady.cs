using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Postura de combate do herói e do parceiro em campo (t653u): guarda enquanto há alvo travado, golpe recente, dano
    /// recebido ou inimigo agressivo por perto; volta ao idle normal ~4 s depois (blend em <see cref="HeroAnimationController"/>).
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private float _combatReadyLinger;
        private int _combatReadyLastHp = -1;

        /// <summary>
        /// Ponto de integração: sinal de combate externo (ex.: IsInCombat da branch feat/auto-combat-radius).
        /// Integrado: IsInCombat (feat/auto-combat-radius) — o que já era detectado fica em UpdateHeroCombatReady.
        /// </summary>
        private bool ExternalCombatSignal() => IsInCombat;

        private void UpdateHeroCombatReady(float dt)
        {
            var ha = _scene != null ? _scene.HeroAnimator : null;
            var pa = _scene != null ? _scene.PartnerAnimator : null;
            if (ha == null && pa == null) return;

            bool signal = false;
            bool anyHostileNearby = false;
            bool tookDamage = false;
            if (_heroDeathTimer <= 0f && Hero != null)
            {
                int hp = Hero.CurrentHp;
                if (_combatReadyLastHp >= 0 && hp < _combatReadyLastHp) tookDamage = true; // levou dano
                _combatReadyLastHp = hp;

                Vector3 hpos = HeroPos;
                float r2 = HeroCombatReadyRules.AggroSenseMeters * HeroCombatReadyRules.AggroSenseMeters;
                for (int i = 0; i < _enemies.Count; i++)
                {
                    var e = _enemies[i];
                    if (!IsAlive(e) || e.T == null) continue;
                    if (e.State != EnemyState.Chase && e.State != EnemyState.Attack) continue;
                    Vector3 d = e.T.position - hpos; d.y = 0f;
                    if (d.sqrMagnitude <= r2) { anyHostileNearby = true; break; }
                }

                signal = tookDamage || HasLiveTarget || anyHostileNearby || ExternalCombatSignal();
                if (!signal && _sinceLastBasic <= 1.5f && (HasLiveTarget || anyHostileNearby))
                    signal = true;

                // Mantém a trava de combate da montaria ativa enquanto há dano, engajamento ou inimigo agressivo por perto.
                if (tookDamage || IsInCombat || anyHostileNearby)
                    Session?.NotifyHeroEnteredCombat();

                // Vitória limpa (sem alvo vivo, sem inimigo agressivo por perto e fora de engajamento):
                // reduz a cauda residual para sair rapidamente da postura de combate ao invés de ficar 5.5s em guarda pós-batalha.
                if (!signal && _combatReadyLinger > 0.55f)
                    _combatReadyLinger = 0.55f;
            }
            else
            {
                _combatReadyLastHp = -1;
                _combatReadyLinger = 0f;
            }

            bool on = HeroCombatReadyRules.Step(signal, ref _combatReadyLinger, dt);
            if (ha != null) ha.SetCombatReadyIdle(on);
            if (pa != null) pa.SetCombatReadyIdle(on);

            // Aura vermelha nas bordas: em combate com inventário/ficha/diário/loja em tela cheia aberto.
            UI.CombatEdgeAuraOverlay.Drive(
                HeroCombatReadyRules.IsInCombat(_combatReadyLinger),
                _scene != null && _scene.IsFullScreenPanelOpen,
                _heroDeathTimer > 0f);
        }
    }
}
