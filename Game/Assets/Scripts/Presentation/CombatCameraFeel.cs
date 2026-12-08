using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Hit-stop e micro-tremor para cenas SEM <see cref="HD2DCameraRig"/> (Khar-Dûn): antes disso as chamadas
    /// estáticas do rig viravam no-op lá. O tremor é somado à câmera só durante a renderização
    /// (beginCameraRendering → endCameraRendering), então não briga com quem posiciona a câmera.
    /// O hit-stop usa o mesmo contrato do rig: guarda o timeScale anterior e devolve no fim (tempo não escalado).
    /// </summary>
    public static class CombatCameraFeel
    {
        public static bool AllowEditModeForTests;

        private static float _hitStopRemaining;
        private static float _timeScaleBefore = 1f;
        private static bool _ownsTimeScale;

        private static float _shakeAmp, _shakeRemaining, _shakeDuration;
        private static Camera _shakenCam;
        private static Vector3 _appliedOffset;
        private static bool _hooked;
        private static Runner _runner;

        public static bool HitStopActive => _ownsTimeScale;
        public static bool IsShaking => _shakeRemaining > 0.001f;

        private static bool CanRun => Application.isPlaying || AllowEditModeForTests;

        public static void TriggerHitStop(float seconds)
        {
            if (!CanRun) return;
            float clamped = Mathf.Clamp(seconds, 0.015f, 0.075f);
            if (!_ownsTimeScale)
            {
                if (Time.timeScale <= 0.05f) return; // pausado: não "despausa" no fim
                _timeScaleBefore = Time.timeScale;
                _ownsTimeScale = true;
                Time.timeScale = 0.04f;
            }
            _hitStopRemaining = Mathf.Max(_hitStopRemaining, clamped);
            EnsureRunner();
        }

        public static void CancelHitStop()
        {
            _hitStopRemaining = 0f;
            if (_ownsTimeScale) { _ownsTimeScale = false; Time.timeScale = _timeScaleBefore; }
        }

        public static void CancelShake()
        {
            _shakeAmp = _shakeRemaining = _shakeDuration = 0f;
        }

        public static void TriggerShake(float amplitude, float duration)
        {
            if (!CanRun || !GameSettingsManager.ScreenShakeEnabled) return;
            _shakeAmp = Mathf.Max(_shakeAmp, Mathf.Clamp(amplitude, 0.04f, 0.95f));
            _shakeDuration = Mathf.Max(0.05f, duration);
            _shakeRemaining = Mathf.Max(_shakeRemaining, _shakeDuration);
            EnsureRunner();
            if (!_hooked && Application.isPlaying)
            {
                RenderPipelineManager.beginCameraRendering += OnBeginCamera;
                RenderPipelineManager.endCameraRendering += OnEndCamera;
                _hooked = true;
            }
        }

        /// <summary>Avança com tempo NÃO escalado (o Runner chama; os testes chamam direto).</summary>
        public static void Tick(float unscaledDt)
        {
            if (_hitStopRemaining > 0f)
            {
                _hitStopRemaining -= unscaledDt;
                if (_hitStopRemaining <= 0f) CancelHitStop();
            }
            if (_shakeRemaining > 0f)
            {
                _shakeRemaining = Mathf.Max(0f, _shakeRemaining - unscaledDt);
                if (_shakeRemaining <= 0f) _shakeAmp = 0f;
            }
        }

        public static Vector3 CurrentShakeOffset(float time)
        {
            if (_shakeRemaining <= 0f || !GameSettingsManager.ScreenShakeEnabled) return Vector3.zero;
            float decay = _shakeDuration > 0.001f ? _shakeRemaining / _shakeDuration : 0f;
            float mag = _shakeAmp * decay * decay;
            float seed = time * 58f;
            return new Vector3(
                (Mathf.PerlinNoise(seed, 1.7f) - 0.5f) * 2f * mag,
                (Mathf.PerlinNoise(3.1f, seed) - 0.5f) * 2f * mag * 0.7f,
                (Mathf.PerlinNoise(seed, 7.3f) - 0.5f) * 2f * mag);
        }

        private static void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (_shakeRemaining <= 0f || cam == null || cam != Camera.main) return;
            _appliedOffset = CurrentShakeOffset(Time.unscaledTime);
            _shakenCam = cam;
            cam.transform.position += _appliedOffset;
        }

        private static void OnEndCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (_shakenCam == null || cam != _shakenCam) return;
            cam.transform.position -= _appliedOffset;
            _appliedOffset = Vector3.zero;
            _shakenCam = null;
        }

        private static void EnsureRunner()
        {
            if (!Application.isPlaying || _runner != null) return;
            var go = new GameObject("_PlanetDiscover_CombatCameraFeel");
            Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
        }

        /// <summary>Zera tudo (testes / troca de cena).</summary>
        public static void ResetAll()
        {
            CancelHitStop();
            _shakeAmp = _shakeRemaining = _shakeDuration = 0f;
        }

        private sealed class Runner : MonoBehaviour
        {
            private void Update() => Tick(Time.unscaledDeltaTime);
            private void OnDestroy() { if (_runner == this) { _runner = null; CancelHitStop(); } }
        }
    }
}
