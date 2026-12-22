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

        /// <summary>True quando o nome de clip pertence a uma guarda/mira de combate ou rifle que jamais pode ficar presa em exploração.</summary>
        internal static bool IsCombatOrGunStanceClipName(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return false;
            if (string.Equals(clipName, HeroCombatReadyRules.GuardClipName, System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(clipName, GunAnimationRules.RifleCombatIdleClip, System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(clipName, "Rifle_Idle_Espingarda", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(clipName, GunAnimationRules.PistolCombatIdleClip, System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(clipName, GunAnimationRules.DualPistolCombatIdleClip, System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(clipName, GunAnimationRules.BowCombatIdleClip, System.StringComparison.OrdinalIgnoreCase)
                || clipName.StartsWith("ClassAnim_Stance_", System.StringComparison.OrdinalIgnoreCase)
                || clipName.StartsWith("Sword_and_Shield_Pack_sword and shield idle", System.StringComparison.OrdinalIgnoreCase)
                || clipName.StartsWith("Capoeira_Pack_ginga", System.StringComparison.OrdinalIgnoreCase))
                return true;
            return false;
        }

        /// <summary>Garante que o slot IdleOrStop contenha um clip relaxado de exploração válido (nunca uma pose de rifle/guarda).</summary>
        private AnimationClip EnsureRelaxedIdleSlotHealthy()
        {
            if (_isMonsterHumanoidLocomotion)
                return _loadedClips.TryGetValue(HeroMotionState.IdleOrStop, out var monsterClip) ? monsterClip : null;

            if (HasEquippedWeapon)
            {
                string weaponRelaxedName = ResolveRelaxedIdleClipName();
                var weaponRelaxed = LoadClipByResourceName(weaponRelaxedName);
                if (weaponRelaxed != null)
                {
                    _loadedClips[HeroMotionState.IdleOrStop] = weaponRelaxed;
                    return weaponRelaxed;
                }
            }

            if (_gunRelaxedIdleApplied && _loadedClips.TryGetValue(HeroMotionState.IdleOrStop, out var gunRelaxed)
                && gunRelaxed != null && !IsCombatOrGunStanceClipName(GetResourceNameOfClip(gunRelaxed)))
                return gunRelaxed;

            if (_arcanaPersonalityActive && _activeArcanaGenderSet != null)
            {
                var arcanaClip = LoadClipByResourceName(ResolveArcanaExplorationIdleClipName());
                if (arcanaClip != null)
                {
                    _loadedClips[HeroMotionState.IdleOrStop] = arcanaClip;
                    return arcanaClip;
                }
            }

            if (_loadedClips.TryGetValue(HeroMotionState.IdleOrStop, out var cur)
                && cur != null && !IsCombatOrGunStanceClipName(GetResourceNameOfClip(cur)))
                return cur;

            var healed = LoadClipByResourceName(ResolveRelaxedIdleClipName());
            if (healed != null)
            {
                _loadedClips[HeroMotionState.IdleOrStop] = healed;
                return healed;
            }
            return cur;
        }

        /// <summary>Liga/desliga a guarda no parado. Idempotente; seguro chamar todo quadro.</summary>
        public void SetCombatReadyIdle(bool on)
        {
            if (_combatReadyIdle == on)
            {
                RefreshGunCombatLocomotion();
                if (!on && !IsInCombatStance && !_isMonsterHumanoidLocomotion)
                    EnsureRelaxedIdleSlotHealthy();
                return;
            }
            _combatReadyIdle = on;
            RefreshGunCombatLocomotion();

            // Ao sair de combate, cura o slot IdleOrStop SEMPRE — mesmo se o herói estiver correndo ou terminando uma skill!
            AnimationClip healedRelaxed = null;
            if (!on && !IsInCombatStance && !_isMonsterHumanoidLocomotion)
                healedRelaxed = EnsureRelaxedIdleSlotHealthy();

            if (IsDead || !_graphInitialized || CurrentState != HeroMotionState.IdleOrStop) return;
            if (_actionOverrideTimer > 0f || IsTimedActionActive) return;
            AnimationClip clip = null;
            float speed = 1.0f;
            string customRelaxedIdle;
            if (UseCustomAvatarRelaxedIdle(out customRelaxedIdle) && LoadClipByResourceName(customRelaxedIdle) != null)
            {
                clip = LoadClipByResourceName(customRelaxedIdle); // avatar customizado parado: idle relaxado mesmo em combate
            }
            else if (on || IsInCombatStance)
            {
                clip = ResolveCombatReadyClip();
                if (!HasEquippedWeapon && _arcanaPersonalityActive && _activeArcanaGenderSet != null)
                    speed = _activeArcanaGenderSet.CombatStanceSpeed;
            }
            else if (_gunRelaxedIdleApplied && healedRelaxed != null)
            {
                clip = healedRelaxed;
            }
            else if (_arcanaPersonalityActive && _activeArcanaGenderSet != null)
            {
                clip = LoadClipByResourceName(ResolveArcanaExplorationIdleClipName()) ?? healedRelaxed;
                speed = _activeArcanaGenderSet.ExplorationIdleSpeed;
            }
            else
            {
                clip = healedRelaxed ?? (_loadedClips.TryGetValue(HeroMotionState.IdleOrStop, out var c) ? c : null);
            }
            if (clip == null) return;
            _activeDynamicClipName = GetResourceNameOfClip(clip);
            PlaySpecificClip(clip, speed, instant: false, loop: true,
                blendSeconds: (on || IsInCombatStance) ? HeroCombatReadyRules.BlendInSeconds : HeroCombatReadyRules.BlendOutSeconds);
        }

        /// <summary>
        /// Resolve o nome do clip de guarda de combate conectado estritamente à arma equipada (nunca sequestrado
        /// por posturas desarmadas/psiônicas da Classe Arcana). Retorna null quando desarmado.
        /// </summary>
        public string ResolveWeaponBoundCombatStanceClipName()
        {
            string gunIdle = GunAnimationRules.CombatIdleClip(_gunFamily);
            if (!string.IsNullOrEmpty(gunIdle))
                return gunIdle;

            if (!HasEquippedWeapon)
                return null;

            // Cajado/Orbe: sempre postura vertical segura de cajado (nunca mãos nas têmporas nem cajado horizontal)
            if (ActiveWeaponStyle == WeaponMotionStyle.ArcaneStaffOrOrb)
            {
                return ResolveEffectiveIsFemale()
                    ? ArcanaClassAnimationProfileCatalog.StanceStaffArcaneF
                    : ArcanaClassAnimationProfileCatalog.StanceStaffArcaneM;
            }

            string preset = ActiveWeaponPreset != null ? ActiveWeaponPreset.CombatIdleClip : null;
            return HeroCombatReadyRules.ResolveClipName(ActiveWeaponStyle, preset);
        }

        /// <summary>
        /// Clip de guarda de combate:
        /// - Com arma equipada: SEMPRE conectado à arma em punho (espada, cajado, machado, arco, pistolas, etc.);
        /// - Desarmado: usa a guarda de combate da Classe Arcana ativa (ex.: postura marcial/psiônica),
        ///   nunca caindo em idle de rifle/metralhadora quando não há rifle equipado!
        /// </summary>
        private AnimationClip ResolveCombatReadyClip()
        {
            if (HasEquippedWeapon)
            {
                string weaponStance = ResolveWeaponBoundCombatStanceClipName();
                var wc = LoadClipByResourceName(weaponStance);
                if (wc != null) return wc;
                return LoadClipByResourceName(HeroCombatReadyRules.GuardClipName);
            }

            // Desarmado: guarda épica única da Classe Arcana (Job Class × Sexo), evitando pose de metralhadora/rifle sem arma
            var arcanaStance = ResolveArcanaCombatStanceClip();
            if (arcanaStance != null)
            {
                string arcName = GetResourceNameOfClip(arcanaStance);
                if (_gunFamily == GunFamily.Rifle
                    || (!string.Equals(arcName, GunAnimationRules.RifleCombatIdleClip, System.StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(arcName, ArcanaClassAnimationProfileCatalog.StanceTacticalAimM, System.StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(arcName, ArcanaClassAnimationProfileCatalog.StanceTacticalAimF, System.StringComparison.OrdinalIgnoreCase)))
                {
                    return arcanaStance;
                }
            }

            string preset = ActiveWeaponPreset != null ? ActiveWeaponPreset.CombatIdleClip : null;
            var clip = LoadClipByResourceName(HeroCombatReadyRules.ResolveClipName(ActiveWeaponStyle, preset));
            return clip ?? LoadClipByResourceName(HeroCombatReadyRules.GuardClipName);
        }
    }
}
