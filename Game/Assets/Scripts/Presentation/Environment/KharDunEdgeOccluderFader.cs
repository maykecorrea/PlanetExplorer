using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Paredões/penhascos da borda da Fase 1 que ficam entre a câmera tática e o herói viram "só sombra"
    /// (somem da tela mas continuam projetando sombra), estilo Diablo. Sem shader transparente: só troca
    /// o ShadowCastingMode do renderer. A câmera gira em 90° (Q/E), então o lado que tampa muda; por isso
    /// o teste é feito com o raio câmera -> herói a cada <see cref="IntervalSeconds"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KharDunEdgeOccluderFader : MonoBehaviour
    {
        public Renderer[] EdgeRenderers = new Renderer[0];
        public float IntervalSeconds = 0.1f;
        [Tooltip("Folga (m) somada às caixas dos renderers no teste do raio.")]
        public float BoundsPadding = 0.6f;
        [Tooltip("Altura do ponto mirado acima do pé do herói.")]
        public float HeroAimHeight = 1.2f;

        private ShadowCastingMode[] _originalModes;
        private bool[] _hidden;
        private float _nextTime;
        private KharDunSceneRuntimeController _runtime;

        private void Awake()
        {
            int n = EdgeRenderers != null ? EdgeRenderers.Length : 0;
            _originalModes = new ShadowCastingMode[n];
            _hidden = new bool[n];
            for (int i = 0; i < n; i++)
                _originalModes[i] = EdgeRenderers[i] != null ? EdgeRenderers[i].shadowCastingMode : ShadowCastingMode.On;
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime < _nextTime) return;
            _nextTime = Time.unscaledTime + IntervalSeconds;

            var cam = Camera.main;
            if (cam == null || EdgeRenderers == null) return;
            if (_runtime == null) _runtime = FindFirstObjectByType<KharDunSceneRuntimeController>();
            Vector3 target = _runtime != null
                ? (_runtime.HeroTransform != null ? _runtime.HeroTransform.position : _runtime.CameraFocusPoint)
                : cam.transform.position + cam.transform.forward * 20f;
            target += Vector3.up * HeroAimHeight;

            Vector3 origin = cam.transform.position;
            Vector3 dir = target - origin;
            float dist = dir.magnitude;
            if (dist < 0.01f) return;
            var ray = new Ray(origin, dir / dist);

            for (int i = 0; i < EdgeRenderers.Length; i++)
            {
                var r = EdgeRenderers[i];
                if (r == null) continue;
                Bounds b = r.bounds;
                b.Expand(BoundsPadding);
                bool blocks = b.IntersectRay(ray, out float hit) && hit < dist - 0.5f;
                if (blocks == _hidden[i]) continue;
                _hidden[i] = blocks;
                ShadowCastingMode original = _originalModes[i];
                r.shadowCastingMode = blocks
                    ? (original == ShadowCastingMode.Off ? ShadowCastingMode.Off : ShadowCastingMode.ShadowsOnly)
                    : original;
                if (blocks && original == ShadowCastingMode.Off) r.enabled = false;
                else if (!blocks && !r.enabled) r.enabled = true;
            }
        }

        private void OnDisable()
        {
            if (EdgeRenderers == null || _hidden == null) return;
            for (int i = 0; i < EdgeRenderers.Length && i < _hidden.Length; i++)
            {
                if (!_hidden[i] || EdgeRenderers[i] == null) continue;
                EdgeRenderers[i].shadowCastingMode = _originalModes[i];
                EdgeRenderers[i].enabled = true;
                _hidden[i] = false;
            }
        }
    }
}
