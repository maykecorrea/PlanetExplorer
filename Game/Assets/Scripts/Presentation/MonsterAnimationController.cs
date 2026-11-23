using System;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador de Animação 3D para Monstros (Idle, Walk, Attack, Skill, Hit, Death):
    /// - Reproduz automaticamente os 6 clipes Legacy exportados do Blender 3.3.21 com CrossFade suave.
    /// - Mantém um fallback procedural sutil de respiração/flutuação caso algum monstro ainda não tenha clipe.
    /// </summary>
    public sealed class MonsterAnimationController : MonoBehaviour
    {
        private Animation _anim;
        private string _currentState = "Idle";
        private float _oneShotLockTimer;
        private bool _isDead;
        private float _clock;

        public string CurrentClipState => _currentState;
        public bool HasLegacyAnimation => _anim != null && _anim.GetClipCount() > 0;
        public int LoadedClipCount => _anim != null ? _anim.GetClipCount() : 0;

        public void Initialize()
        {
            if (_anim == null)
                _anim = GetComponent<Animation>() ?? GetComponentInChildren<Animation>();

            if (_anim != null)
            {
                _anim.playAutomatically = false;
                ConfigureWrapMode("Idle", WrapMode.Loop);
                ConfigureWrapMode("Walk", WrapMode.Loop);
                ConfigureWrapMode("Attack", WrapMode.Once);
                ConfigureWrapMode("Skill", WrapMode.Once);
                ConfigureWrapMode("Hit", WrapMode.Once);
                ConfigureWrapMode("Death", WrapMode.ClampForever);
                PlayLoop("Idle");
            }
        }

        private void ConfigureWrapMode(string clipName, WrapMode mode)
        {
            if (_anim == null) return;
            var state = _anim[clipName];
            if (state != null) state.wrapMode = mode;
        }

        public void SetMoving(bool isMoving)
        {
            if (_isDead || _oneShotLockTimer > 0f) return;
            string desired = isMoving ? "Walk" : "Idle";
            if (_currentState != desired)
                PlayLoop(desired);
        }

        public void TriggerAction(string clipName, float lockDuration = 0.72f)
        {
            if (_isDead && !string.Equals(clipName, "Death", StringComparison.OrdinalIgnoreCase))
                return;

            if (string.Equals(clipName, "Death", StringComparison.OrdinalIgnoreCase))
            {
                _isDead = true;
                _oneShotLockTimer = 999f;
                PlayClipInternal("Death", 0.14f);
                return;
            }

            _oneShotLockTimer = Mathf.Max(0.25f, lockDuration);
            PlayClipInternal(clipName, 0.10f);
        }

        private void PlayLoop(string clipName)
        {
            _currentState = clipName;
            if (_anim == null) return;
            if (_anim[clipName] != null)
                _anim.CrossFade(clipName, 0.16f);
            else if (_anim["Idle"] != null)
                _anim.CrossFade("Idle", 0.16f);
        }

        private void PlayClipInternal(string clipName, float fadeSec)
        {
            _currentState = clipName;
            if (_anim == null) return;
            if (_anim[clipName] != null)
            {
                _anim.CrossFade(clipName, fadeSec);
                _anim.Rewind(clipName);
                _anim.Play(clipName);
            }
            else if (_anim["Attack"] != null)
            {
                _anim.CrossFade("Attack", fadeSec);
            }
        }

        private void Update()
        {
            _clock += Time.deltaTime;
            if (_isDead) return;

            if (_oneShotLockTimer > 0f)
            {
                _oneShotLockTimer -= Time.deltaTime;
                if (_oneShotLockTimer <= 0f)
                {
                    _oneShotLockTimer = 0f;
                    PlayLoop("Idle");
                }
            }
        }
    }
}
