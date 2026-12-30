using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// M2 — Combo visual de 3 golpes por arma + animações de conjuração (canalização em loop / liberação).
    ///
    /// Ataque básico: o passo de DANO do combo pode ser sempre 0 (armas com ComboLength 1), o que fazia o mesmo clip
    /// repetir para sempre. Aqui existe um rastreador VISUAL por instância que cicla 0→1→2 a cada golpe e volta a 0
    /// após uma pausa (AttackTimingRules.NextVisualComboStep). A arma equipada tem prioridade sobre a Arcana
    /// para o golpe básico (WeaponMotionStyleCatalog.ResolveWeaponComboClip / GunAnimationRules.ResolveFireComboClip),
    /// respeitando o gênero do personagem (isFemale).
    ///
    /// Conjuração (chamado pela ponte HeroCastAnimBridge do KharDunWorldCombatController.Skills):
    ///   CastAnim_&lt;Escola&gt;_Channel_&lt;M|F&gt; em loop durante a barra de cast,
    ///   CastAnim_&lt;Escola&gt;_Release_&lt;M|F&gt; uma vez ao concluir; cancelar volta para idle/postura.
    /// </summary>
    public partial class HeroAnimationController
    {
        /// <summary>Pausa total (ciclo + folga) a partir da qual o combo visual volta ao 1º golpe.</summary>
        public const float BasicVisualComboCycleSeconds = 2.8f;
        /// <summary>Blend rápido entre golpes consecutivos da mesma cadeia de 4 ataques.</summary>
        public const float IntraComboBlendSeconds = 0.08f;
        /// <summary>Teto de segurança da canalização: a barra de cast sempre termina com Release ou Cancel antes disso.</summary>
        public const float CastChannelSafetySeconds = 30f;

        private int _basicVisualComboStep = -1;
        private float _basicVisualComboLastTime = -999f;
        private bool _castAnimActive;
        private bool _castAnimChannelLooping;

        /// <summary>Passo visual atual (0..3) do ataque básico; -1 antes do primeiro golpe.</summary>
        public int BasicVisualComboStep => _basicVisualComboStep;

        /// <summary>Há uma animação de conjuração (canalização ou liberação) dirigindo o corpo agora.</summary>
        public bool IsCastAnimationActive => _castAnimActive && _actionOverrideTimer > 0f;

        /// <summary>Avança o combo visual (0→1→2→3→0…) e o reinicia após uma pausa longa. Chame UMA vez por golpe básico.</summary>
        public int AdvanceBasicVisualComboStep(int variants = AttackTimingRules.MinVisualComboVariants)
        {
            float now = _useUnscaledTime ? Time.unscaledTime : Time.time;
            float since = now - _basicVisualComboLastTime;
            float activeInterval = ResolveDynamicComboIntervalSeconds();
            float window = CombatFluidityRules.ComputeSafeComboWindowSeconds(activeInterval, BasicVisualComboCycleSeconds);
            _basicVisualComboStep = AttackTimingRules.NextVisualComboStep(_basicVisualComboStep, since, window - AttackTimingRules.ComboResetSeconds, Mathf.Max(1, variants));
            _basicVisualComboLastTime = now;
            return _basicVisualComboStep;
        }

        /// <summary>Sincroniza o passo visual com o passo autoritativo de dano (0..3).</summary>
        public void SyncBasicVisualComboStep(int step, int variants = AttackTimingRules.MinVisualComboVariants)
        {
            int n = Mathf.Max(1, variants);
            _basicVisualComboStep = ((step % n) + n) % n;
            _basicVisualComboLastTime = _useUnscaledTime ? Time.unscaledTime : Time.time;
        }

        /// <summary>Reinicia o combo visual (troca de arma, morte, troca de líder).</summary>
        public void ResetBasicVisualCombo()
        {
            _basicVisualComboStep = -1;
            _basicVisualComboLastTime = -999f;
            _lastComboActionDurationSeconds = 0f;
        }

        /// <summary>
        /// Clip do golpe básico da arma para o passo visual, por gênero. Ignora candidatos ausentes/inutilizáveis e tenta
        /// os demais passos do mesmo conjunto; null quando nenhum clip da arma está disponível (o chamador usa o fallback).
        /// </summary>
        public string ResolveWeaponComboClipForBasic(WeaponKind kind, bool twoHanded, int visualStep, string weaponPathOrId = null)
        {
            bool isFemale = ResolveEffectiveIsFemale();
            string resolvedPath = weaponPathOrId;
            if (string.IsNullOrEmpty(resolvedPath))
            {
                var wc = _cachedWeaponController
                    ?? GetComponent<CharacterWeaponAttachmentController>()
                    ?? GetComponentInChildren<CharacterWeaponAttachmentController>()
                    ?? GetComponentInParent<CharacterWeaponAttachmentController>();
                if (wc != null)
                {
                    _cachedWeaponController = wc;
                    resolvedPath = wc.ActiveRightModelPath;
                }
            }
            var category = WeaponMotionStyleCatalog.CategoryFor(kind, twoHanded, _gunFamily, resolvedPath);
            var clips = WeaponMotionStyleCatalog.GetWeaponComboClips(category, isFemale);
            return PickFirstLoadableFrom(clips, visualStep);
        }

        /// <summary>Disparo básico de arma à distância (rifle/pistola/pistolas duplas/arco) para o passo visual, por gênero.</summary>
        public string ResolveRangedFireClipForBasic(GunFamily family, int visualStep)
        {
            var clips = GunAnimationRules.GetFireComboClips(family, ResolveEffectiveIsFemale());
            return PickFirstLoadableFrom(clips, visualStep);
        }

        private static string PickFirstLoadableFrom(IReadOnlyList<string> clips, int visualStep)
        {
            if (clips == null || clips.Count == 0) return null;
            int n = clips.Count;
            int start = ((visualStep % n) + n) % n;
            for (int k = 0; k < n; k++)
            {
                string c = clips[(start + k) % n];
                if (string.IsNullOrEmpty(c)) continue;
                if (!KharDunWorldCombatController.IsUsableStrikeClip(c)) continue;
                if (LoadClipByResourceName(c) != null) return c;
            }
            return null;
        }

        // ===================== Conjuração (cast time) =====================

        /// <summary>Nome do clip de canalização/liberação da escola: CastAnim_&lt;Escola&gt;_Channel_M, ..._Release_F etc.</summary>
        public static string CastAnimClipName(string castSchool, bool release, bool isFemale)
        {
            if (string.IsNullOrWhiteSpace(castSchool)) return null;
            return "CastAnim_" + castSchool.Trim() + (release ? "_Release_" : "_Channel_") + (isFemale ? "F" : "M");
        }

        /// <summary>Toca a canalização em loop até <see cref="PlayCastRelease"/> ou <see cref="CancelCastAnimation"/>.</summary>
        public void PlayCastChannelLoop(string skillId, string castSchool, bool isFemale)
        {
            if (IsDead) return;
            CancelAttackFootwork();
            if (!EnsureGraphReadyForCast()) return;

            var clip = LoadClipByResourceName(CastAnimClipName(castSchool, false, isFemale))
                       ?? LoadClipByResourceName(CastAnimClipName(castSchool, false, !isFemale));
            if (clip == null)
            {
                // Sem clip dedicado: segura o MagicCast1 do perfil pelo tempo de segurança (Release/Cancel encerram).
                TriggerActionAnimation(HeroMotionState.MagicCast1, CastChannelSafetySeconds);
                _castAnimActive = true;
                _castAnimChannelLooping = true;
                return;
            }

            if (_timedActive) { _timedActive = false; _postImpactBlendActive = false; RaiseActionEvent(ActionEventKind.End, _timedTag); }
            CurrentState = HeroMotionState.MagicCast1;
            SetActionOverrideTimer(CastChannelSafetySeconds);
            IdleElapsedSeconds = 0f;
            _activeDynamicClipName = GetResourceNameOfClip(clip);
            PlaySpecificClip(clip, 1.0f, instant: false, loop: true, blendSeconds: 0.18f);
            _castAnimActive = true;
            _castAnimChannelLooping = true;
        }

        /// <summary>Toca a liberação UMA vez (sem loop) e depois volta sozinho para a postura/idle.</summary>
        public void PlayCastRelease(string skillId, string castSchool, bool isFemale)
        {
            if (IsDead) return;
            CancelAttackFootwork();
            if (!EnsureGraphReadyForCast()) return;

            AnimationClip clip = LoadClipByResourceName(CastAnimClipName(castSchool, true, isFemale))
                                 ?? LoadClipByResourceName(CastAnimClipName(castSchool, true, !isFemale));
            if (clip == null && !string.IsNullOrWhiteSpace(castSchool))
                clip = LoadClipByResourceName("ClassAnim_Spell_" + castSchool.Trim());
            if (clip == null && !string.IsNullOrEmpty(skillId))
            {
                string spell = ResolveArcanaSpellClipForSkill(skillId, out _);
                if (!string.IsNullOrEmpty(spell)) clip = LoadClipByResourceName(spell);
            }
            if (clip == null)
            {
                _castAnimChannelLooping = false;
                TriggerActionAnimation(HeroMotionState.MagicCast1, 0.85f);
                SetActionOverrideTimer(0.85f, CastReleaseMoveCancelFraction);
                _castAnimActive = true;
                return;
            }

            if (_timedActive) { _timedActive = false; _postImpactBlendActive = false; RaiseActionEvent(ActionEventKind.End, _timedTag); }
            float len = clip.length > 0.1f ? clip.length : 1.0f;
            CurrentState = HeroMotionState.MagicCast1;
            SetActionOverrideTimer(Mathf.Clamp(len * 0.96f, 0.45f, 2.4f), CastReleaseMoveCancelFraction);
            IdleElapsedSeconds = 0f;
            _activeDynamicClipName = GetResourceNameOfClip(clip);
            PlaySpecificClip(clip, 1.0f, instant: false, loop: false, blendSeconds: 0.08f);
            _castAnimActive = true;
            _castAnimChannelLooping = false;
        }

        /// <summary>Interrompe a conjuração (dano, movimento, troca de líder) e volta suavemente para idle/postura.</summary>
        public void CancelCastAnimation()
        {
            if (!_castAnimActive) return;
            bool wasLooping = _castAnimChannelLooping;
            _castAnimActive = false;
            _castAnimChannelLooping = false;
            if (IsDead || !wasLooping) return;
            SetActionOverrideTimer(0f);
            _activeDynamicClipName = null;
            var prev = CurrentState;
            CurrentState = HeroMotionState.IdleOrStop;
            if (_graphInitialized) PlayClipForCurrentState(instant: false, previousState: prev);
        }

        private bool EnsureGraphReadyForCast()
        {
            if (_loadedClips.Count == 0) LoadAllClipsFromResources();
            if (!_graphInitialized) InitializePlayableGraph();
            if (_playbackFrozen) SetPlaybackFrozen(false);
            return _graphInitialized;
        }
    }
}
