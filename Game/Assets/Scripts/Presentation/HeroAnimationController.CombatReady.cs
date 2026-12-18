using PlanetDiscover.Core.Characters;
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
            AnimationClip clip = null;
            float speed = 1.0f;
            if (on)
            {
                clip = ResolveCombatReadyClip();
                if (_arcanaPersonalityActive && _activeArcanaGenderSet != null)
                    speed = _activeArcanaGenderSet.CombatStanceSpeed;
            }
            else if (_arcanaPersonalityActive && _activeArcanaGenderSet != null)
            {
                clip = LoadClipByResourceName(ResolveArcanaExplorationIdleClipName());
                speed = _activeArcanaGenderSet.ExplorationIdleSpeed;
            }
            else
            {
                _loadedClips.TryGetValue(HeroMotionState.IdleOrStop, out clip);
            }
            if (clip == null) return;
            _activeDynamicClipName = GetResourceNameOfClip(clip);
            PlaySpecificClip(clip, speed, instant: false, loop: true,
                blendSeconds: on ? HeroCombatReadyRules.BlendInSeconds : HeroCombatReadyRules.BlendOutSeconds);
        }

        /// <summary>Clip de guarda da Classe Arcana ativa ou do estilo de arma (null se nenhum estiver disponível em Resources).</summary>
        private AnimationClip ResolveCombatReadyClip()
        {
            // 1. Armas de fogo: guarda de mira própria (pistola: slot único GunAnimationRules.PistolCombatIdleClip)
            string gunIdle = GunAnimationRules.CombatIdleClip(_gunFamily);
            if (gunIdle != null)
            {
                var gc = LoadClipByResourceName(gunIdle);
                if (gc != null) return gc;
            }

            // 2. Personalidade da Classe Arcana (Job Class × Sexo): guarda épica única da classe!
            var arcanaStance = ResolveArcanaCombatStanceClip();
            if (arcanaStance != null) return arcanaStance;

            // 3. Trava anti-cajado-atravessado (22.png): ArcaneStaffOrOrb NUNCA cai em IdleSOLDADOPARADO horizontal!
            if (ActiveWeaponStyle == WeaponMotionStyle.ArcaneStaffOrOrb)
            {
                var uprightStaff = LoadClipByResourceName(
                    ArcanaClassAnimationProfileCatalog.ResolveSafeUprightStaffCombatStance(ActiveArcanaClassId, ResolveEffectiveIsFemale()));
                if (uprightStaff != null) return uprightStaff;
            }

            string preset = ActiveWeaponPreset != null ? ActiveWeaponPreset.CombatIdleClip : null;
            var clip = LoadClipByResourceName(HeroCombatReadyRules.ResolveClipName(ActiveWeaponStyle, preset));
            return clip ?? LoadClipByResourceName(HeroCombatReadyRules.GuardClipName);
        }
    }
}
