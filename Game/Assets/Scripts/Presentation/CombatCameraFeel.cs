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
        private static float _hitStopCooldown;
        private static float _timeScaleBefore = 1f;
        private static bool _ownsTimeScale;

        // Dilatação Temporal suave (Magias de Tempo & Esquiva Perfeita) sem conflitar com Hit-Stop
        private static float _temporalDilateRemaining;
        private static float _temporalDilateDuration;
        private static float _temporalDilateScale = 1f;

        // Respiração dinâmica de FOV (Antecipação / Impacto / Esquiva Perfeita)
        private static float _fovPunchTarget;
        private static float _fovPunchCurrent;
        private static float _fovPunchRemaining;
        private static float _appliedFovDelta;

        private static float _shakeAmp, _shakeRemaining, _shakeDuration;
        private static Camera _shakenCam;
        private static Vector3 _appliedOffset;
        private static bool _hooked;
        private static Runner _runner;

        public static bool HitStopActive => _ownsTimeScale && _hitStopRemaining > 0.001f;
        public static bool TemporalDilationActive => _temporalDilateRemaining > 0.001f;
        public static float CurrentTemporalScale => TemporalDilationActive ? _temporalDilateScale : 1f;
        public static float CurrentFovPunchDelta => _fovPunchCurrent;
        public static bool IsShaking => _shakeRemaining > 0.001f;

        private static bool CanRun => Application.isPlaying || AllowEditModeForTests;

        public static void TriggerHitStop(float seconds)
        {
            if (!CanRun) return;
            // Anti-empilhamento: evita 3-4 hit-stops sobrepostos no mesmo golpe travando a fluidez
            if (_hitStopCooldown > 0.001f && _hitStopRemaining <= 0.001f) return;
            float clamped = Mathf.Clamp(seconds, 0.015f, 0.068f);
            EnsureTimeScaleOwnership();
            if (!_ownsTimeScale) return;
            _hitStopRemaining = Mathf.Max(_hitStopRemaining, clamped);
            _hitStopCooldown = PlanetDiscover.Core.Combat.CombatFluidityRules.MinHitStopGapSeconds;
            ApplyEffectiveTimeScale();
            EnsureRunner();
        }

        /// <summary>
        /// Dilatação temporal suave para Magias de Tempo (Estase, Rollback, Singularidade) e Esquiva Perfeita.
        /// Sempre restaura Time.timeScale de forma garantida mesmo ao trocar de cena.
        /// </summary>
        public static void TriggerTemporalDilation(float targetScale, float unscaledDurationSeconds)
        {
            if (!CanRun) return;
            float clampedScale = Mathf.Clamp(targetScale, 0.16f, 0.95f);
            float clampedDur = Mathf.Clamp(unscaledDurationSeconds, 0.08f, 0.55f);
            EnsureTimeScaleOwnership();
            if (!_ownsTimeScale) return;
            _temporalDilateScale = Mathf.Min(_temporalDilateRemaining > 0.001f ? _temporalDilateScale : 1f, clampedScale);
            _temporalDilateDuration = Mathf.Max(_temporalDilateDuration, clampedDur);
            _temporalDilateRemaining = Mathf.Max(_temporalDilateRemaining, clampedDur);
            ApplyEffectiveTimeScale();
            EnsureRunner();
        }

        /// <summary>
        /// Regra pura (testável): o "mini zoom" de FOV do combate é movimento de câmera e segue a opção
        /// "Balanço da Tela ao Bater (Screen Shake)". Desligada = nenhum punch de FOV.
        /// </summary>
        public static bool AllowsCombatFovPunch(bool screenShakeEnabled) => screenShakeEnabled;

        public static void TriggerFovPunch(float deltaDegrees, float durationSeconds = 0.24f)
        {
            if (!CanRun) return;
            if (!AllowsCombatFovPunch(GameSettingsManager.ScreenShakeEnabled)) return;
            _fovPunchTarget = Mathf.Clamp(deltaDegrees, -4.5f, 5.5f);
            _fovPunchRemaining = Mathf.Max(_fovPunchRemaining, Mathf.Clamp(durationSeconds, 0.06f, 0.75f));
            EnsureRunner();
            EnsureCameraHooks();
        }

        private static void EnsureTimeScaleOwnership()
        {
            if (_ownsTimeScale) return;
            if (Time.timeScale <= 0.05f) return; // pausado: não "despausa" no fim
            _timeScaleBefore = Time.timeScale;
            _ownsTimeScale = true;
        }

        private static void ApplyEffectiveTimeScale()
        {
            if (!_ownsTimeScale) return;
            if (_hitStopRemaining > 0.001f)
            {
                Time.timeScale = 0.05f;
            }
            else if (_temporalDilateRemaining > 0.001f)
            {
                float t = _temporalDilateDuration > 0.001f ? 1f - (_temporalDilateRemaining / _temporalDilateDuration) : 1f;
                // Curva suave: segura no vale e retorna organicamente para 1.0 nos últimos 35%
                float easeOut = t > 0.65f ? Mathf.SmoothStep(0f, 1f, (t - 0.65f) / 0.35f) : 0f;
                Time.timeScale = Mathf.Lerp(_temporalDilateScale, _timeScaleBefore, easeOut);
            }
            else
            {
                _ownsTimeScale = false;
                Time.timeScale = _timeScaleBefore;
            }
        }

        public static void CancelHitStop()
        {
            _hitStopRemaining = 0f;
            _temporalDilateRemaining = 0f;
            _temporalDilateDuration = 0f;
            _temporalDilateScale = 1f;
            if (_ownsTimeScale) { _ownsTimeScale = false; Time.timeScale = _timeScaleBefore; }
        }

        public static void CancelShake()
        {
            _shakeAmp = _shakeRemaining = _shakeDuration = 0f;
            _fovPunchTarget = _fovPunchCurrent = _fovPunchRemaining = 0f;
        }

        public static void TriggerShake(float amplitude, float duration)
        {
            if (!CanRun || !GameSettingsManager.ScreenShakeEnabled) return;
            float clampedAmp = Mathf.Clamp(amplitude, 0.04f, 0.95f);
            float clampedDur = Mathf.Max(0.05f, duration);
            if (_shakeRemaining <= 0.001f)
            {
                _shakeAmp = clampedAmp;
                _shakeDuration = clampedDur;
                _shakeRemaining = clampedDur;
            }
            else
            {
                float curDecay = Mathf.Clamp01(_shakeRemaining / Mathf.Max(0.001f, _shakeDuration));
                float curMag = _shakeAmp * curDecay * curDecay;
                if (clampedAmp > curMag || (clampedAmp >= curMag && clampedDur > _shakeRemaining))
                {
                    _shakeAmp = clampedAmp;
                    _shakeDuration = clampedDur;
                    _shakeRemaining = clampedDur;
                }
                else
                {
                    _shakeDuration = Mathf.Max(_shakeDuration, _shakeRemaining);
                }
            }
            EnsureRunner();
            EnsureCameraHooks();
        }

        private static void EnsureCameraHooks()
        {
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
            if (_hitStopCooldown > 0f)
                _hitStopCooldown = Mathf.Max(0f, _hitStopCooldown - unscaledDt);

            bool timeChanged = false;
            if (_hitStopRemaining > 0f)
            {
                _hitStopRemaining = Mathf.Max(0f, _hitStopRemaining - unscaledDt);
                timeChanged = true;
            }
            if (_temporalDilateRemaining > 0f)
            {
                _temporalDilateRemaining = Mathf.Max(0f, _temporalDilateRemaining - unscaledDt);
                if (_temporalDilateRemaining <= 0f) { _temporalDilateDuration = 0f; _temporalDilateScale = 1f; }
                timeChanged = true;
            }
            if (timeChanged && _ownsTimeScale)
                ApplyEffectiveTimeScale();

            if (_shakeRemaining > 0f)
            {
                _shakeRemaining = Mathf.Max(0f, _shakeRemaining - unscaledDt);
                if (_shakeRemaining <= 0f)
                {
                    _shakeAmp = 0f;
                    _shakeDuration = 0f;
                }
            }

            if (!AllowsCombatFovPunch(GameSettingsManager.ScreenShakeEnabled))
            {
                // Opção desligada (inclusive se foi desligada no meio de um punch): FOV volta ao normal na hora.
                _fovPunchTarget = _fovPunchCurrent = _fovPunchRemaining = 0f;
            }
            else if (_fovPunchRemaining > 0f)
            {
                _fovPunchRemaining = Mathf.Max(0f, _fovPunchRemaining - unscaledDt);
                _fovPunchCurrent = Mathf.Lerp(_fovPunchCurrent, _fovPunchTarget, Mathf.Clamp01(unscaledDt * 18f));
                if (_fovPunchRemaining <= 0f) _fovPunchTarget = 0f;
            }
            else if (Mathf.Abs(_fovPunchCurrent) > 0.01f)
            {
                _fovPunchCurrent = Mathf.Lerp(_fovPunchCurrent, 0f, Mathf.Clamp01(unscaledDt * 10f));
                if (Mathf.Abs(_fovPunchCurrent) <= 0.01f) _fovPunchCurrent = 0f;
            }
        }

        public static Vector3 CurrentShakeOffset(float time)
        {
            if (_shakeRemaining <= 0f || !GameSettingsManager.ScreenShakeEnabled) return Vector3.zero;
            float decay = Mathf.Clamp01(_shakeRemaining / Mathf.Max(0.001f, _shakeDuration));
            float mag = _shakeAmp * decay * decay;
            float seed = time * 58f;
            return new Vector3(
                (Mathf.PerlinNoise(seed, 1.7f) - 0.5f) * 2f * mag,
                (Mathf.PerlinNoise(3.1f, seed) - 0.5f) * 2f * mag * 0.7f,
                (Mathf.PerlinNoise(seed, 7.3f) - 0.5f) * 2f * mag);
        }

        private static void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
        {
            bool hasShake = _shakeRemaining > 0f;
            bool hasFov = Mathf.Abs(_fovPunchCurrent) > 0.02f && AllowsCombatFovPunch(GameSettingsManager.ScreenShakeEnabled);
            if ((!hasShake && !hasFov) || cam == null || cam != Camera.main) return;
            _shakenCam = cam;
            if (hasShake)
            {
                _appliedOffset = CurrentShakeOffset(Time.unscaledTime);
                cam.transform.position += _appliedOffset;
            }
            if (hasFov && !cam.orthographic)
            {
                _appliedFovDelta = _fovPunchCurrent;
                cam.fieldOfView = Mathf.Clamp(cam.fieldOfView + _appliedFovDelta, 24f, 88f);
            }
        }

        private static void OnEndCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (_shakenCam == null || cam != _shakenCam) return;
            if (_appliedOffset.sqrMagnitude > 0f)
            {
                cam.transform.position -= _appliedOffset;
                _appliedOffset = Vector3.zero;
            }
            if (Mathf.Abs(_appliedFovDelta) > 0.0001f)
            {
                cam.fieldOfView -= _appliedFovDelta;
                _appliedFovDelta = 0f;
            }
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
            _hitStopCooldown = 0f;
            _shakeAmp = _shakeRemaining = _shakeDuration = 0f;
            _fovPunchTarget = _fovPunchCurrent = _fovPunchRemaining = _appliedFovDelta = 0f;
        }

        private sealed class Runner : MonoBehaviour
        {
            private void Update() => Tick(Time.unscaledDeltaTime);
            private void OnDestroy() { if (_runner == this) { _runner = null; CancelHitStop(); } }
        }
    }
}
