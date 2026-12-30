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

        private const float MinForwardHitDistance = 0.001f;
        private const float MaxCastRadiusMeters = 0.42f;
        private const float ReverseCastRadiusMeters = 0.25f;
        private const float FallbackLookupIntervalSeconds = 1.0f;

        public Renderer[] EdgeRenderers = new Renderer[0];
        public float IntervalSeconds = 0.1f;
        [Tooltip("Raio do SphereCast câmera -> herói (m). Só some o paredão que realmente cobre o herói.")]
        public float CastRadius = 0.36f;
        [Tooltip("Folga (m) somada às caixas no modo antigo (cena sem colisões de borda).")]
        public float BoundsPadding = 0.6f;
        [Tooltip("Altura do ponto mirado acima do pé do herói.")]
        public float HeroAimHeight = 1.2f;
        [Tooltip("Histerese (s) para restaurar a parede após sair da linha câmera -> herói, evitando flicker.")]
        public float ReleaseDelaySeconds = 0.24f;

        private Renderer[] _sourceArrayRef;
        private Renderer[] _cachedRenderers;
        private ShadowCastingMode[] _originalModes;
        private bool[] _originalEnabled;
        private bool[] _tracked;
        private bool[] _hidden;
        private bool[] _hitBuffer;
        private float[] _lastSeenTimes;
        private float _nextTime;
        private float _nextRuntimeLookupTime;
        private float _nextCameraLookupTime;
        private KharDunSceneRuntimeController _runtime;
        private Camera _cachedCamera;
        private Dictionary<Collider, int> _colliderToIndex;
        private HashSet<Renderer> _managedRenderers;

        private static readonly List<KharDunEdgeOccluderFader> ActiveFaders = new List<KharDunEdgeOccluderFader>(4);
        private static readonly RaycastHit[] CastHits = new RaycastHit[128];
        private static readonly Collider[] OverlapHits = new Collider[64];
        private static readonly IComparer<RaycastHit> DistanceComparer = Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));

        private void Awake()
        {
            RebuildCache();
        }

        private void OnEnable()
        {
            if (_colliderToIndex == null || _sourceArrayRef != EdgeRenderers) RebuildCache();
            if (!ActiveFaders.Contains(this)) ActiveFaders.Add(this);
        }

        /// <summary>Indica se este fader gerencia ativamente o renderer informado.</summary>
        public bool ManagesRenderer(Renderer r)
        {
            if (r == null || !r.gameObject.activeInHierarchy || _managedRenderers == null) return false;
            return _managedRenderers.Contains(r);
        }

        /// <summary>Indica se algum <see cref="KharDunEdgeOccluderFader"/> ativo gerencia o renderer informado.</summary>
        public static bool IsRendererManagedByActiveFader(Renderer r)
        {
            if (r == null || !r.gameObject.activeInHierarchy) return false;
            for (int i = ActiveFaders.Count - 1; i >= 0; i--)
            {
                var fader = ActiveFaders[i];
                if (fader == null)
                {
                    ActiveFaders.RemoveAt(i);
                    continue;
                }
                if (!fader.isActiveAndEnabled) continue;
                if (fader.ManagesRenderer(r)) return true;
            }
            return false;
        }

        /// <summary>Reconstrói os buffers internos e o mapa collider -&gt; índice após alterar <see cref="EdgeRenderers"/> em runtime.</summary>
        public void RebuildCache()
        {
            RestoreAllHidden();

            _sourceArrayRef = EdgeRenderers;
            int n = EdgeRenderers != null ? EdgeRenderers.Length : 0;
            _cachedRenderers = new Renderer[n];
            _originalModes = new ShadowCastingMode[n];
            _originalEnabled = new bool[n];
            _tracked = new bool[n];
            _hidden = new bool[n];
            _hitBuffer = new bool[n];
            _lastSeenTimes = new float[n];
            _colliderToIndex = new Dictionary<Collider, int>(n);
            _managedRenderers = new HashSet<Renderer>();

            for (int i = 0; i < n; i++)
            {
                var r = EdgeRenderers[i];
                _cachedRenderers[i] = r;
                _originalModes[i] = ShadowCastingMode.On;
                _originalEnabled[i] = true;
                _lastSeenTimes[i] = float.NegativeInfinity;

                if (r == null || !r.gameObject.activeInHierarchy || !r.enabled) continue;
                if (!_managedRenderers.Add(r)) continue;

                ShadowCastingMode mode = r.shadowCastingMode;
                bool alreadyShadowsOnly = mode == ShadowCastingMode.ShadowsOnly;
                // Nunca grava ShadowsOnly como modo original para evitar parede invisível permanente em corrida com outro fader.
                _originalModes[i] = alreadyShadowsOnly ? ShadowCastingMode.On : mode;
                _originalEnabled[i] = r.enabled;
                _tracked[i] = true;
                if (alreadyShadowsOnly)
                {
                    // Mantém marcado como oculto mas sem timestamp artificial: se estiver desobstruído, restaura imediatamente.
                    _hidden[i] = true;
                    _lastSeenTimes[i] = float.NegativeInfinity;
                }

                var c = r.GetComponent<Collider>();
                if (c != null && c.enabled && !c.isTrigger) _colliderToIndex[c] = i;
            }
        }

        /// <summary>
        /// Marca em <paramref name="hit"/> (tamanho = EdgeRenderers) as bordas entre <paramref name="origin"/> e
        /// <paramref name="target"/>. Com colisões: SphereCast câmera -&gt; herói e SphereCast reverso + OverlapSphere
        /// no ponto recuado para o caso de câmera dentro de paredão ou quinas rasas. Sem colisões (cena antiga): caixa.
        /// </summary>
        public void CollectOccluders(Vector3 origin, Vector3 target, bool[] hit)
        {
            if (EdgeRenderers == null || hit == null) return;
            if (_sourceArrayRef != EdgeRenderers || _colliderToIndex == null || _tracked == null) RebuildCache();
            System.Array.Clear(hit, 0, hit.Length);

            Vector3 d = target - origin;
            float dist = d.magnitude;
            if (dist < 0.01f) return;

            Vector3 dir = d / dist;
            float len = Mathf.Max(0f, dist - 1.25f);
            if (len <= 0.001f) return;

            if (_colliderToIndex.Count > 0)
            {
                int mask = 1 << OccluderLayer;
                float radius = Mathf.Clamp(CastRadius, 0.05f, MaxCastRadiusMeters);
                int count = Physics.SphereCastNonAlloc(origin, radius, dir, CastHits, len, mask, QueryTriggerInteraction.Ignore);
                RaycastHit[] forwardHits = CastHits;
                if (count >= CastHits.Length)
                {
                    forwardHits = Physics.SphereCastAll(origin, radius, dir, len, mask, QueryTriggerInteraction.Ignore);
                    count = forwardHits.Length;
                }
                if (count > 1)
                    System.Array.Sort(forwardHits, 0, count, DistanceComparer);

                for (int k = 0; k < count; k++)
                {
                    var h = forwardHits[k];
                    if (h.distance <= MinForwardHitDistance || h.distance >= len) continue;
                    MarkColliderHit(h.collider, hit);
                }

                // Câmera dentro de um paredão ou quina rasa: o cast saindo da câmera ignora a face traseira.
                // O SphereCast reverso + OverlapSphere no ponto recuado do herói capturam a face frontal e quinas rasas.
                Vector3 heroGuardPoint = origin + dir * len;
                float revRadius = Mathf.Min(radius, ReverseCastRadiusMeters);
                int revCount = Physics.SphereCastNonAlloc(heroGuardPoint, revRadius, -dir, CastHits, len, mask, QueryTriggerInteraction.Ignore);
                RaycastHit[] revHits = CastHits;
                if (revCount >= CastHits.Length)
                {
                    revHits = Physics.SphereCastAll(heroGuardPoint, revRadius, -dir, len, mask, QueryTriggerInteraction.Ignore);
                    revCount = revHits.Length;
                }
                if (revCount > 1)
                    System.Array.Sort(revHits, 0, revCount, DistanceComparer);

                for (int k = 0; k < revCount; k++)
                {
                    var h = revHits[k];
                    if (h.distance < 0f || h.distance >= len) continue;
                    MarkColliderHit(h.collider, hit);
                }

                int overlapCount = Physics.OverlapSphereNonAlloc(heroGuardPoint, revRadius, OverlapHits, mask, QueryTriggerInteraction.Ignore);
                Collider[] overlaps = OverlapHits;
                if (overlapCount >= OverlapHits.Length)
                {
                    overlaps = Physics.OverlapSphere(heroGuardPoint, revRadius, mask, QueryTriggerInteraction.Ignore);
                    overlapCount = overlaps.Length;
                }
                for (int k = 0; k < overlapCount; k++)
                    MarkColliderHit(overlaps[k], hit);

                return;
            }

            var ray = new Ray(origin, dir);
            var revRay = new Ray(origin + dir * len, -dir);
            int max = Mathf.Min(EdgeRenderers.Length, Mathf.Min(hit.Length, _tracked.Length));
            for (int i = 0; i < max; i++)
            {
                if (!_tracked[i]) continue;
                var r = EdgeRenderers[i];
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                Bounds b = r.bounds;
                b.Expand(BoundsPadding);
                bool forwardHit = b.IntersectRay(ray, out float fh) && fh > MinForwardHitDistance && fh < len;
                bool reverseHit = !forwardHit && b.IntersectRay(revRay, out float rh) && rh >= 0f && rh < len;
                hit[i] = forwardHit || reverseHit;
            }
        }

        private void MarkColliderHit(Collider c, bool[] hit)
        {
            if (c == null) return;
            if (_colliderToIndex.TryGetValue(c, out int idx) && idx >= 0 && idx < hit.Length && idx < _tracked.Length && _tracked[idx])
                hit[idx] = true;
        }

        private Camera ResolveActiveCamera(float now)
        {
            if (_runtime != null && _runtime.TacticalCamera != null && _runtime.TacticalCamera.isActiveAndEnabled)
            {
                _cachedCamera = _runtime.TacticalCamera;
                return _cachedCamera;
            }

            Camera main = Camera.main;
            if (main != null && main.isActiveAndEnabled)
            {
                _cachedCamera = main;
                return main;
            }

            if (_cachedCamera != null && _cachedCamera.isActiveAndEnabled)
                return _cachedCamera;

            if (now >= _nextCameraLookupTime)
            {
                _nextCameraLookupTime = now + FallbackLookupIntervalSeconds;
                Camera found = FindFirstObjectByType<Camera>();
                if (found != null && found.isActiveAndEnabled)
                {
                    _cachedCamera = found;
                    return found;
                }
            }

            return null;
        }

        private void LateUpdate()
        {
            float now = Time.unscaledTime;
            if (now < _nextTime) return;
            _nextTime = now + Mathf.Max(0.01f, IntervalSeconds);

            if (_sourceArrayRef != EdgeRenderers || _colliderToIndex == null || _tracked == null || _cachedRenderers == null)
                RebuildCache();

            if (_runtime == null && now >= _nextRuntimeLookupTime)
            {
                _nextRuntimeLookupTime = now + FallbackLookupIntervalSeconds;
                _runtime = FindFirstObjectByType<KharDunSceneRuntimeController>();
            }

            Camera cam = ResolveActiveCamera(now);
            if (cam == null || EdgeRenderers == null)
            {
                RestoreAllHidden();
                return;
            }

            Vector3 target = _runtime != null
                ? (_runtime.HeroTransform != null ? _runtime.HeroTransform.position : _runtime.CameraFocusPoint)
                : cam.transform.position + cam.transform.forward * 20f;
            target += Vector3.up * HeroAimHeight;

            CollectOccluders(cam.transform.position, target, _hitBuffer);

            float releaseDelay = Mathf.Max(0f, ReleaseDelaySeconds);
            int count = Mathf.Min(_cachedRenderers.Length, _tracked.Length);
            for (int i = 0; i < count; i++)
            {
                if (!_tracked[i]) continue;
                var r = _cachedRenderers[i];
                if (r == null)
                {
                    _hidden[i] = false;
                    _lastSeenTimes[i] = float.NegativeInfinity;
                    continue;
                }

                if (!r.gameObject.activeInHierarchy)
                {
                    if (_hidden[i]) RestoreRendererAt(i);
                    continue;
                }

                bool blocks = i < _hitBuffer.Length && _hitBuffer[i];
                if (blocks)
                {
                    _lastSeenTimes[i] = now;
                    if (_hidden[i]) continue;
                    _hidden[i] = true;
                    ShadowCastingMode original = _originalModes[i];
                    if (original == ShadowCastingMode.Off)
                        r.enabled = false;
                    else
                        r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
                else if (_hidden[i])
                {
                    float age = now - _lastSeenTimes[i];
                    if (age < 0f || age >= releaseDelay)
                        RestoreRendererAt(i);
                }
            }
        }

        private void RestoreRendererAt(int i)
        {
            if (_cachedRenderers == null || _hidden == null || i < 0 || i >= _cachedRenderers.Length || i >= _hidden.Length)
                return;
            if (!_hidden[i]) return;

            var r = _cachedRenderers[i];
            if (r != null)
            {
                ShadowCastingMode original = _originalModes[i];
                r.shadowCastingMode = original;
                if (original == ShadowCastingMode.Off && r.gameObject.activeInHierarchy && _originalEnabled != null && i < _originalEnabled.Length)
                    r.enabled = _originalEnabled[i];
            }

            _hidden[i] = false;
            if (_lastSeenTimes != null && i < _lastSeenTimes.Length)
                _lastSeenTimes[i] = float.NegativeInfinity;
        }

        private void RestoreAllHidden()
        {
            if (_cachedRenderers == null || _hidden == null) return;
            int count = Mathf.Min(_cachedRenderers.Length, _hidden.Length);
            for (int i = 0; i < count; i++)
            {
                if (_hidden[i]) RestoreRendererAt(i);
            }
        }

        private void OnDisable()
        {
            ActiveFaders.Remove(this);
            RestoreAllHidden();
        }

        private void OnDestroy()
        {
            ActiveFaders.Remove(this);
            RestoreAllHidden();
        }
    }
}
