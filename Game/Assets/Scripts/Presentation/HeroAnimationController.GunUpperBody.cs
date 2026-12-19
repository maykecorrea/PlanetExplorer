using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Andar/correr com arma de fogo mantendo a mira: o "Rifle_Walk" do Mayke abaixa os braços (arma pendurada junto ao
    /// quadril, pistola atravessando o corpo). Em vez de trocar o clip, uma camada com máscara de tronco/braços/cabeça
    /// toca o idle de mira da arma por cima da locomoção: pernas andam com o clip de caminhada, braços ficam na pose de mira.
    ///
    /// Grafo: saída ← _gunLayer(2) ← [0] _root (crossfade + blend direcional)   [1] idle de mira (máscara parte superior).
    /// </summary>
    public partial class HeroAnimationController
    {
        /// <summary>Liga/desliga a camada de mira na parte superior ao andar com arma de fogo.</summary>
        public static bool GunUpperBodyAimLayerEnabled = true;
        private const float GunUpperBodyFadeSeconds = 0.18f;

        private AnimationLayerMixerPlayable _gunLayer;
        private AnimationClipPlayable _gunUpperClip;
        private AnimationClip _gunUpperClipSrc;
        private AvatarMask _gunUpperMask;
        private float _gunUpperWeight;

        /// <summary>Peso atual da camada de mira (diagnóstico).</summary>
        public float GunUpperBodyAimWeight => _gunUpperWeight;

        private Playable BuildGunUpperBodyLayer(Playable baseRoot)
        {
            _gunLayer = AnimationLayerMixerPlayable.Create(_graph, 2);
            _gunLayer.ConnectInput(0, baseRoot, 0);
            _gunLayer.SetInputWeight(0, 1f);
            _gunLayer.SetInputWeight(1, 0f);
            _gunUpperWeight = 0f;
            _gunUpperClip = default;
            _gunUpperClipSrc = null;
            return _gunLayer;
        }

        private void EnsureGunUpperClip(AnimationClip clip)
        {
            if (_gunUpperClip.IsValid() && _gunUpperClipSrc == clip) return;
            if (_gunLayer.GetInput(1).IsValid())
            {
                var old = _gunLayer.GetInput(1);
                _gunLayer.DisconnectInput(1);
                if (old.IsValid()) old.Destroy();
            }
            _gunUpperClip = AnimationClipPlayable.Create(_graph, clip);
            _gunUpperClip.SetApplyFootIK(false);
            _gunLayer.ConnectInput(1, _gunUpperClip, 0);
            _gunUpperClipSrc = clip;
            if (_gunUpperMask == null)
            {
                _gunUpperMask = new AvatarMask();
                for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                    _gunUpperMask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
                _gunUpperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
                _gunUpperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
                _gunUpperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
                _gunUpperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
                _gunUpperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
                _gunUpperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
            }
            _gunLayer.SetLayerMaskFromAvatarMask(1, _gunUpperMask);
        }

        private bool WantsGunUpperBodyAim()
        {
            if (!GunUpperBodyAimLayerEnabled || IsDead || _isMonsterHumanoidLocomotion) return false;
            if (!GunAnimationRules.UsesUpperBodyAimLayer(_gunFamily)) return false;
            if (!(_combatReadyIdle || IsInCombatStance)) return false;
            if (_actionOverrideTimer > 0f || _timedActive) return false;
            return IsCyclicGaitState(CurrentState) || _dirRootWeight > 0.01f;
        }

        private void UpdateGunUpperBodyAimLayer(float dt)
        {
            if (!_graphInitialized || !_gunLayer.IsValid()) return;
            bool want = WantsGunUpperBodyAim();
            if (want)
            {
                var clip = ResolveCombatReadyClip();
                if (clip == null) want = false;
                else EnsureGunUpperClip(clip);
            }
            float target = want ? 1f : 0f;
            if (!GunAnimationRules.UsesUpperBodyAimLayer(_gunFamily))
            {
                if (_gunUpperWeight > 0f)
                {
                    _gunUpperWeight = 0f;
                    _gunLayer.SetInputWeight(1, 0f);
                }
                return;
            }
            if (!Mathf.Approximately(_gunUpperWeight, target))
            {
                _gunUpperWeight = Mathf.MoveTowards(_gunUpperWeight, target, Mathf.Max(dt, 0f) / GunUpperBodyFadeSeconds);
                _gunLayer.SetInputWeight(1, _gunUpperWeight);
            }
            if (_gunUpperClip.IsValid() && _gunUpperWeight > 0f && _gunUpperClipSrc != null && _gunUpperClipSrc.length > 0f)
            {
                // idle de mira em loop, tempo próprio (não segue a fase do passo)
                double t = _gunUpperClip.GetTime();
                if (t > _gunUpperClipSrc.length) _gunUpperClip.SetTime(t % _gunUpperClipSrc.length);
            }
        }
    }
}
