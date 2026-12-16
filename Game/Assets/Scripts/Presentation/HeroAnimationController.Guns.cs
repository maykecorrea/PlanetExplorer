using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>Armas de fogo: guarda de mira, locomoção com rifle em combate e disparo (ver <see cref="GunAnimationRules"/>).</summary>
    public partial class HeroAnimationController
    {
        private GunFamily _gunFamily;
        private readonly Dictionary<HeroMotionState, AnimationClip> _gunSavedLocomotion = new Dictionary<HeroMotionState, AnimationClip>();
        private bool _gunLocomotionApplied;

        /// <summary>Família de arma de fogo equipada na mão direita (None = outra arma).</summary>
        public GunFamily EquippedGunFamily => _gunFamily;

        /// <summary>Informado pelo CharacterWeaponAttachmentController ao trocar a arma.</summary>
        public void SetEquippedWeaponModelPath(string modelPath)
        {
            var fam = GunAnimationRules.FamilyForModelPath(modelPath);
            if (fam == _gunFamily) return;
            _gunFamily = fam;
            RefreshGunCombatLocomotion();
        }

        /// <summary>Rifle em combate: anda/corre com o rifle em punho (clips do Mayke). Fora do combate volta a locomoção normal.</summary>
        private void RefreshGunCombatLocomotion()
        {
            bool want = _gunFamily == GunFamily.Rifle && !_isMonsterHumanoidLocomotion && (_combatReadyIdle || IsInCombatStance);
            if (want && _gunLocomotionApplied)
            {
                // preset/postura pode ter reescrito andar/correr: garante os clips do rifle por cima
                foreach (var st in GunAnimationRules.RifleLocomotionStates)
                    OverrideStateClip(st, GunAnimationRules.RifleCombatLocomotionClip(st));
                return;
            }
            if (want == _gunLocomotionApplied) return;
            if (want)
            {
                _gunSavedLocomotion.Clear();
                foreach (var st in GunAnimationRules.RifleLocomotionStates)
                {
                    if (_loadedClips.TryGetValue(st, out var cur)) _gunSavedLocomotion[st] = cur;
                    OverrideStateClip(st, GunAnimationRules.RifleCombatLocomotionClip(st));
                }
                _gunLocomotionApplied = true;
            }
            else
            {
                foreach (var kv in _gunSavedLocomotion)
                    if (kv.Value != null) _loadedClips[kv.Key] = kv.Value;
                _gunSavedLocomotion.Clear();
                _gunLocomotionApplied = false;
                EnsureFastGaitClip();
            }
            if (_graphInitialized && !IsDead && _actionOverrideTimer <= 0f && IsCyclicGaitState(CurrentState))
                PlayClipForCurrentState(instant: false, previousState: CurrentState);
        }
    }
}
