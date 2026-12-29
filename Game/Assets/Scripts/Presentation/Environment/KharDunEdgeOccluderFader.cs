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
        /// <summary>Layer das colisões das bordas ("Ignore Raycast": fora do DefaultRaycastLayers do jogo).</summary>
        public const int OccluderLayer = 2;

        public Renderer[] EdgeRenderers = new Renderer[0];
        public float IntervalSeconds = 0.1f;
        [Tooltip("Raio do SphereCast câmera -> herói (m). Só some o paredão que realmente cobre o herói.")]
        public float CastRadius = 0.38f;
        [Tooltip("Folga (m) somada às caixas no modo antigo (cena sem colisões de borda).")]
        public float BoundsPadding = 0.6f;
        [Tooltip("Altura do ponto mirado acima do pé do herói.")]
        public float HeroAimHeight = 1.2f;

        private ShadowCastingMode[] _originalModes;
        private bool[] _hidden;
        private bool[] _hitBuffer;
        private float _nextTime;
        private KharDunSceneRuntimeController _runtime;
        private Dictionary<Collider, int> _colliderToIndex;
        private static readonly RaycastHit[] CastHits = new RaycastHit[32];

        private void Awake()
        {
            RebuildCache();
        }

        /// <summary>Reconstrói os buffers internos e o mapa collider -&gt; índice após alterar <see cref="EdgeRenderers"/> em runtime.</summary>
        public void RebuildCache()
        {
            int n = EdgeRenderers != null ? EdgeRenderers.Length : 0;
            _originalModes = new ShadowCastingMode[n];
            _hidden = new bool[n];
            _hitBuffer = new bool[n];
            _colliderToIndex = new Dictionary<Collider, int>(n);
            for (int i = 0; i < n; i++)
            {
                var r = EdgeRenderers[i];
                _originalModes[i] = r != null ? r.shadowCastingMode : ShadowCastingMode.On;
                if (r == null) continue;
                var c = r.GetComponent<Collider>();
                if (c != null) _colliderToIndex[c] = i;
            }
        }

        /// <summary>
        /// Marca em <paramref name="hit"/> (tamanho = EdgeRenderers) as bordas entre <paramref name="origin"/> e
        /// <paramref name="target"/>. Com colisões: SphereCast na malha real. Sem colisões (cena antiga): caixa.
        /// Usado também pelas capturas do editor.
        /// </summary>
        public void CollectOccluders(Vector3 origin, Vector3 target, bool[] hit)
        {
            if (EdgeRenderers == null || hit == null) return;
            if (_colliderToIndex == null) Awake();
            System.Array.Clear(hit, 0, hit.Length);
            Vector3 d = target - origin;
            float dist = d.magnitude;
            if (dist < 0.01f) return;
            Vector3 dir = d / dist;
            float len = Mathf.Max(0f, dist - 1.15f);

            if (_colliderToIndex.Count > 0)
            {
                int count = Physics.SphereCastNonAlloc(origin, CastRadius, dir, CastHits, len, 1 << OccluderLayer, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < count; k++)
                {
                    var c = CastHits[k].collider;
                    if (c != null && _colliderToIndex.TryGetValue(c, out int idx) && idx < hit.Length) hit[idx] = true;
                }
                // Câmera dentro de um paredão: o cast não vê a colisão onde começou.
                var inside = Physics.OverlapSphere(origin, CastRadius, 1 << OccluderLayer, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < inside.Length; k++)
                    if (_colliderToIndex.TryGetValue(inside[k], out int idx) && idx < hit.Length) hit[idx] = true;
                return;
            }

            var ray = new Ray(origin, dir);
            for (int i = 0; i < EdgeRenderers.Length && i < hit.Length; i++)
            {
                var r = EdgeRenderers[i];
                if (r == null) continue;
                Bounds b = r.bounds;
                b.Expand(BoundsPadding);
                hit[i] = b.IntersectRay(ray, out float h) && h < len;
            }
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

            CollectOccluders(cam.transform.position, target, _hitBuffer);
            for (int i = 0; i < EdgeRenderers.Length; i++)
            {
                var r = EdgeRenderers[i];
                if (r == null) continue;
                bool blocks = _hitBuffer[i];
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
