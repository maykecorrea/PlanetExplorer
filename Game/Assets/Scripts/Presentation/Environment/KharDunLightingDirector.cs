using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// LUZ AAA · pós por zona da Fase 1 (Khar-Dûn): Bloom (limiar/intensidade/scatter/tint) e Tonemapping ACES.
    /// Complementa o <see cref="KharDunZoneAtmosphere"/> (que cuida de sol/ambiente/neblina/exposição/vinheta) e roda
    /// DEPOIS dele e do HD2DEnvironmentController.HarmonizeActiveSceneVolumes (que só ajusta o bloom no setup da cena).
    /// - Respeita o controle de Bloom das Configurações (<see cref="GameSettingsManager.BloomIntensityScale"/>).
    /// - Modo leve: não faz nada (o PerformanceProfile desliga os Volumes).
    /// - No editor (capturas) mexe no perfil salvo da cena sem criar componentes novos.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)]
    public sealed class KharDunLightingDirector : MonoBehaviour
    {
        [Tooltip("Eixo do caminho no mundo (o mesmo do KharDunZoneAtmosphere).")]
        public Vector3 AxisDirection = Vector3.right;
        [Tooltip("Chaves de pós ordenadas por AxisValue (crescente).")]
        public KharDunLightingProfile.PostKey[] Keys = Array.Empty<KharDunLightingProfile.PostKey>();
        [Tooltip("Tempo (s) para o pós alcançar a zona nova.")]
        public float SmoothSeconds = 1.6f;

        private KharDunLightingProfile.PostKey _current;
        private bool _hasCurrent;
        private KharDunSceneRuntimeController _runtime;
        private readonly List<Volume> _volumes = new List<Volume>(4);
        private float _nextVolumeRefresh;
        private float _nextForcedApply;
        private KharDunLightingProfile.PostKey _lastApplied;
        private float _lastBloomScale = -1f;
        private bool _lastHqBloom = true;
        private int _lastBloomMaxIter = -1;

        public KharDunLightingProfile.PostKey Current => _current;

        public KharDunLightingProfile.PostKey Evaluate(Vector3 worldPos)
        {
            Vector3 axis = AxisDirection.sqrMagnitude > 1e-6f ? AxisDirection.normalized : Vector3.right;
            return KharDunLightingProfile.EvaluatePost(Keys, Vector3.Dot(worldPos, axis));
        }

        /// <summary>Aplica na hora o pós do ponto (capturas do editor e entrada na cena).</summary>
        public void ApplyAt(Vector3 worldPos)
        {
            if (Keys == null || Keys.Length == 0) return;
            _current = Evaluate(worldPos);
            _hasCurrent = true;
            Apply(_current, true);
        }

        private void Start()
        {
            if (PerformanceProfile.IsLowSpec) return;
            ApplyAt(ResolveFocus());
        }

        private void LateUpdate()
        {
            if (Keys == null || Keys.Length == 0) return;
            if (PerformanceProfile.IsLowSpec) return;
            var target = Evaluate(ResolveFocus());
            if (!_hasCurrent)
            {
                _current = target;
                _hasCurrent = true;
            }
            else
            {
                float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / Mathf.Max(0.05f, SmoothSeconds));
                _current = KharDunLightingProfile.PostKey.Lerp(_current, target, k);
            }

            // Só escreve no perfil quando muda (ou 1x/s, para vencer quem resetar o bloom: Harmonize/Configurações).
            float scale = GameSettingsManager.BloomIntensityScale;
            var qp = GameSettingsManager.ActiveQualityProfile;
            bool changed = Mathf.Abs(_current.BloomThreshold - _lastApplied.BloomThreshold) > 0.002f
                           || Mathf.Abs(_current.BloomIntensity - _lastApplied.BloomIntensity) > 0.002f
                           || Mathf.Abs(_current.BloomScatter - _lastApplied.BloomScatter) > 0.002f
                           || Mathf.Abs(scale - _lastBloomScale) > 0.001f
                           || qp.HighQualityBloom != _lastHqBloom
                           || qp.BloomMaxIterations != _lastBloomMaxIter;
            if (changed || Time.unscaledTime >= _nextForcedApply)
                Apply(_current, false);
        }

        private Vector3 ResolveFocus()
        {
            if (Application.isPlaying)
            {
                if (_runtime == null) _runtime = FindFirstObjectByType<KharDunSceneRuntimeController>();
                if (_runtime != null)
                {
                    if (_runtime.HeroTransform != null) return _runtime.HeroTransform.position;
                    return _runtime.CameraFocusPoint;
                }
            }
            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 o = cam.transform.position;
                Vector3 f = cam.transform.forward;
                if (f.y < -0.05f) return o + f * (-o.y / f.y);
                return o;
            }
            return transform.position;
        }

        private void Apply(KharDunLightingProfile.PostKey k, bool forceVolumeRefresh)
        {
            _lastApplied = k;
            k = EnchantedLookRules.Tame(k); // perfil ENCANTADO: bloom só no emissivo HDR
            _nextForcedApply = Time.unscaledTime + 1f;
            float scale = GameSettingsManager.BloomIntensityScale;
            var qp = GameSettingsManager.ActiveQualityProfile;
            _lastBloomScale = scale;
            _lastHqBloom = qp.HighQualityBloom;
            _lastBloomMaxIter = qp.BloomMaxIterations;

            if (forceVolumeRefresh || !Application.isPlaying || Time.unscaledTime >= _nextVolumeRefresh)
            {
                _nextVolumeRefresh = Time.unscaledTime + 8f;
                _volumes.Clear();
                _volumes.AddRange(FindObjectsByType<Volume>(FindObjectsSortMode.None));
            }

            for (int i = 0; i < _volumes.Count; i++)
            {
                var vol = _volumes[i];
                if (vol == null || !vol.isGlobal) continue;
                VolumeProfile profile = Application.isPlaying ? vol.profile : vol.sharedProfile;
                if (profile == null) continue;

                if (profile.TryGet(out Bloom bloom))
                {
                    bloom.active = scale > 0.01f;
                    bloom.threshold.Override(k.BloomThreshold);
                    bloom.intensity.Override(k.BloomIntensity * scale);
                    bloom.scatter.Override(Mathf.Clamp01(k.BloomScatter));
                    bloom.tint.Override(k.BloomTint);
                    bloom.highQualityFiltering.Override(qp.HighQualityBloom);
                    bloom.maxIterations.Override(qp.BloomMaxIterations);
                }

                if (profile.TryGet(out Tonemapping tm))
                {
                    tm.active = true;
                    if (tm.mode.value != TonemappingMode.ACES || !tm.mode.overrideState) tm.mode.Override(TonemappingMode.ACES);
                }
            }
        }
    }
}
