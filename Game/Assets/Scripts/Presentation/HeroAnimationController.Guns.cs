using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;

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
        public void SetEquippedWeaponModelPath(string modelPath) => SetEquippedWeaponModelPath(modelPath, null, null, false);

        /// <summary>Como <see cref="SetEquippedWeaponModelPath(string)"/>, também considerando id/nome do item e segunda arma na mão esquerda (Pistolas Duplas).</summary>
        public void SetEquippedWeaponModelPath(string modelPath, string itemId, string itemName, bool hasOffhandWeapon = false)
        {
            var fam = GunAnimationRules.FamilyForModelPath(modelPath, itemId, itemName, hasOffhandWeapon);
            if (fam == _gunFamily) return;
            _gunFamily = fam;
            if (!GunAnimationRules.UsesUpperBodyAimLayer(_gunFamily))
            {
                _gunUpperWeight = 0f;
                if (_graphInitialized && _gunLayer.IsValid())
                    _gunLayer.SetInputWeight(1, 0f);
            }
            RefreshGunCombatLocomotion();
        }

        /// <summary>Clip de idle relaxado salvo antes de aplicar o idle de exploração da arma de fogo.</summary>
        private AnimationClip _gunSavedRelaxedIdle;
        private bool _gunRelaxedIdleApplied;

        /// <summary>
        /// Exploração (fora de combate) com arma de fogo: parado usa o idle relaxado do Mayke (arma abaixada);
        /// andar/correr continuam a locomoção normal. Em combate o idle vira a guarda de mira (CombatReady).
        /// </summary>
        private void RefreshGunRelaxedIdle()
        {
            bool combat = _combatReadyIdle || IsInCombatStance;
            string name = GunAnimationRules.RelaxedIdleClip(_gunFamily);
            bool want = name != null && !combat && !_isMonsterHumanoidLocomotion;
            var clip = want ? LoadClipByResourceName(name) : null;
            if (want && clip == null) want = false;
            if (want)
            {
                _loadedClips.TryGetValue(HeroMotionState.IdleOrStop, out var cur);
                // SetCombatReadyIdle chama isto TODO quadro: sem esta saída o idle era recriado (tempo 0 + crossfade) a cada
                // quadro -> personagem congelado/travando parado com arma de fogo fora de combate (regressão v107).
                if (!GunAnimationRules.RelaxedIdleNeedsReplay(_gunRelaxedIdleApplied, ReferenceEquals(cur, clip)))
                    return;
                if (!_gunRelaxedIdleApplied && cur != null && cur != clip
                    && !IsCombatOrGunStanceClipName(GetResourceNameOfClip(cur)))
                    _gunSavedRelaxedIdle = cur;
                _loadedClips[HeroMotionState.IdleOrStop] = clip;
                _gunRelaxedIdleApplied = true;
            }
            else if (_gunRelaxedIdleApplied)
            {
                if (_gunSavedRelaxedIdle != null && !IsCombatOrGunStanceClipName(GetResourceNameOfClip(_gunSavedRelaxedIdle)))
                    _loadedClips[HeroMotionState.IdleOrStop] = _gunSavedRelaxedIdle;
                else
                {
                    var fallbackRelaxed = LoadClipByResourceName(ResolveRelaxedIdleClipName());
                    if (fallbackRelaxed != null) _loadedClips[HeroMotionState.IdleOrStop] = fallbackRelaxed;
                }
                _gunSavedRelaxedIdle = null;
                _gunRelaxedIdleApplied = false;
            }
            else return;
            if (!combat && _graphInitialized && !IsDead && _actionOverrideTimer <= 0f && !IsTimedActionActive
                && CurrentState == HeroMotionState.IdleOrStop)
                PlayClipForCurrentState(instant: false, previousState: CurrentState);
        }

        /// <summary>Rifle em combate: anda/corre com o rifle em punho (clips do Mayke). Fora do combate volta a locomoção normal.</summary>
        private void RefreshGunCombatLocomotion()
        {
            RefreshGunRelaxedIdle();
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
