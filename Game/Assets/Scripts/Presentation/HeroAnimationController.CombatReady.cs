using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Guarda de combate no parado (pedido do Mayke): em campo o herói fica relaxado e deve entrar em postura de luta
    /// enquanto combate e voltar ao idle normal depois. É independente de <see cref="IsInCombatStance"/> (que a locomoção
    /// de exploração zera todo quadro): só troca o clip do estado IdleOrStop, com blend; corrida, ataque, esquiva,
    /// reação e morte seguem os caminhos de sempre e, ao voltar ao parado, <see cref="PlayClipForCurrentState"/> escolhe o clip certo.
    /// </summary>
    public partial class HeroAnimationController
    {
        private bool _combatReadyIdle;

        /// <summary>True enquanto a guarda de combate está pedida (o clip só aparece no estado parado).</summary>
        public bool CombatReadyIdleActive => _combatReadyIdle;

        /// <summary>Liga/desliga a guarda no parado. Idempotente; seguro chamar todo quadro.</summary>
        public void SetCombatReadyIdle(bool on)
        {
            if (_combatReadyIdle == on) { RefreshGunCombatLocomotion(); return; }
            _combatReadyIdle = on;
            RefreshGunCombatLocomotion();
            if (IsDead || !_graphInitialized || CurrentState != HeroMotionState.IdleOrStop) return;
            if (_actionOverrideTimer > 0f || IsTimedActionActive) return;
            var clip = on ? ResolveCombatReadyClip() : null;
            if (on && clip == null) return;
            if (!on && !_loadedClips.TryGetValue(HeroMotionState.IdleOrStop, out clip)) return;
            if (clip == null) return;
            PlaySpecificClip(clip, 1.0f, instant: false, loop: true,
                blendSeconds: on ? HeroCombatReadyRules.BlendInSeconds : HeroCombatReadyRules.BlendOutSeconds);
        }

        /// <summary>Clip de guarda do estilo de arma ativo (null se nenhum estiver disponível em Resources).</summary>
        private AnimationClip ResolveCombatReadyClip()
        {
            // Armas de fogo: guarda de mira própria (pistola: slot único GunAnimationRules.PistolCombatIdleClip)
            string gunIdle = GunAnimationRules.CombatIdleClip(_gunFamily);
            if (gunIdle != null)
            {
                var gc = LoadClipByResourceName(gunIdle);
                if (gc != null) return gc;
            }
            string preset = ActiveWeaponPreset != null ? ActiveWeaponPreset.CombatIdleClip : null;
            var clip = LoadClipByResourceName(HeroCombatReadyRules.ResolveClipName(ActiveWeaponStyle, preset));
            return clip ?? LoadClipByResourceName(HeroCombatReadyRules.GuardClipName);
        }
    }
}
