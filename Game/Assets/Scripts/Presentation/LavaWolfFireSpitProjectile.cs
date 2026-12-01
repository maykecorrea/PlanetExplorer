using System;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Projétil 3D de Bola de Fogo / Cuspe de Magma disparado à distância pelo Lobo Vulcânico (Besta da Crosta):
    /// núcleo incandescente + cauda flamejante + PointLight quente + explosão de impacto sem colliders físicos.
    /// </summary>
    public sealed class LavaWolfFireSpitProjectile : MonoBehaviour
    {
        private static Mesh _sphereMesh;
        private static Material _coreMat;
        private static Material _outerMat;

        private Vector3 _start;
        private Vector3 _targetPos;
        private Func<Vector3> _liveTargetPos;
        private float _speed;
        private float _travelTime;
        private float _elapsed;
        private float _arcHeight;
        private bool _isBarrage;
        private bool _impacted;
        private float _burstTimer;
        private Action _onImpact;
        private Transform _core;
        private Transform _outer;
        private Light _light;

        public static void Spawn(
            Vector3 startWorld,
            Vector3 initialTargetWorld,
            Func<Vector3> liveTargetPosGetter,
            float speed,
            Action onImpact,
            bool isMagmaBarrage = false)
        {
            EnsureSharedAssets();
            var go = new GameObject(isMagmaBarrage ? "WolfMagmaBarrageBolt" : "WolfFireSpitBolt");
            go.transform.position = startWorld;
            var proj = go.AddComponent<LavaWolfFireSpitProjectile>();
            proj.Initialize(startWorld, initialTargetWorld, liveTargetPosGetter, speed, onImpact, isMagmaBarrage);
        }

        private void Initialize(
            Vector3 startWorld,
            Vector3 initialTargetWorld,
            Func<Vector3> liveTargetPosGetter,
            float speed,
            Action onImpact,
            bool isMagmaBarrage)
        {
            _start = startWorld;
            _targetPos = initialTargetWorld;
            _liveTargetPos = liveTargetPosGetter;
            _speed = Mathf.Max(6f, speed);
            _onImpact = onImpact;
            _isBarrage = isMagmaBarrage;
            float dist = Vector3.Distance(_start, _targetPos);
            _travelTime = Mathf.Clamp(dist / _speed, 0.14f, 1.4f);
            _arcHeight = Mathf.Clamp(dist * 0.08f, 0.15f, 0.9f);

            float scale = isMagmaBarrage ? 0.42f : 0.30f;

            var coreGo = new GameObject("FireCore");
            coreGo.transform.SetParent(transform, false);
            coreGo.transform.localScale = Vector3.one * scale;
            coreGo.AddComponent<MeshFilter>().sharedMesh = _sphereMesh;
            var cmr = coreGo.AddComponent<MeshRenderer>();
            cmr.sharedMaterial = _coreMat;
            cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cmr.receiveShadows = false;
            _core = coreGo.transform;

            var outerGo = new GameObject("FireHalo");
            outerGo.transform.SetParent(transform, false);
            outerGo.transform.localScale = new Vector3(scale * 1.65f, scale * 1.45f, scale * 2.4f);
            outerGo.AddComponent<MeshFilter>().sharedMesh = _sphereMesh;
            var omr = outerGo.AddComponent<MeshRenderer>();
            omr.sharedMaterial = _outerMat;
            omr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            omr.receiveShadows = false;
            _outer = outerGo.transform;

            var lightGo = new GameObject("FireLight");
            lightGo.transform.SetParent(transform, false);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.45f, 0.10f);
            _light.range = isMagmaBarrage ? 6.5f : 4.8f;
            _light.intensity = isMagmaBarrage ? 6.2f : 4.2f;
            _light.shadows = LightShadows.None;
        }

        private void Update()
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            if (!_impacted)
            {
                if (_liveTargetPos != null)
                {
                    // Acompanha suavemente o alvo durante a 1ª metade do voo (ranged justo: ainda dá para esquivar se correr bem!)
                    float trackRatio = Mathf.Clamp01(1f - (_elapsed / Mathf.Max(0.01f, _travelTime)) * 1.15f);
                    if (trackRatio > 0.15f)
                        _targetPos = Vector3.Lerp(_targetPos, _liveTargetPos(), dt * 7f * trackRatio);
                }

                _elapsed += dt;
                float t = Mathf.Clamp01(_elapsed / _travelTime);
                Vector3 pos = Vector3.Lerp(_start, _targetPos, t);
                pos.y += Mathf.Sin(t * Mathf.PI) * _arcHeight;

                Vector3 prev = transform.position;
                transform.position = pos;
                Vector3 dir = pos - prev;
                if (dir.sqrMagnitude > 0.0001f)
                    transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

                float flicker = 0.88f + 0.24f * Mathf.Sin(Time.time * 42f);
                if (_core != null) _core.localScale = Vector3.one * ((_isBarrage ? 0.42f : 0.30f) * flicker);

                if (t >= 1f)
                {
                    _impacted = true;
                    _burstTimer = 0.24f;
                    var cb = _onImpact;
                    _onImpact = null;
                    cb?.Invoke();
                }
            }
            else
            {
                _burstTimer -= dt;
                float u = 1f - Mathf.Clamp01(_burstTimer / 0.24f);
                float burstScale = Mathf.Lerp(_isBarrage ? 0.55f : 0.40f, _isBarrage ? 1.85f : 1.35f, u);
                if (_outer != null) _outer.localScale = Vector3.one * burstScale;
                if (_core != null) _core.localScale = Vector3.one * Mathf.Lerp(0.35f, 0f, u);
                if (_light != null) _light.intensity = Mathf.Lerp(_isBarrage ? 8f : 5.5f, 0f, u);
                if (_burstTimer <= 0f)
                    Destroy(gameObject);
            }
        }

        private static void EnsureSharedAssets()
        {
            if (_sphereMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _sphereMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(tmp);
            }
            if (_coreMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
                _coreMat = new Material(sh) { name = "PD_WolfFireCoreMat" };
                Color c = new Color(1f, 0.88f, 0.34f, 1f);
                if (_coreMat.HasProperty("_BaseColor")) _coreMat.SetColor("_BaseColor", c);
                if (_coreMat.HasProperty("_Color")) _coreMat.SetColor("_Color", c);
            }
            if (_outerMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
                _outerMat = new Material(sh) { name = "PD_WolfFireHaloMat" };
                Color c = new Color(1f, 0.30f, 0.04f, 0.85f);
                if (_outerMat.HasProperty("_BaseColor")) _outerMat.SetColor("_BaseColor", c);
                if (_outerMat.HasProperty("_Color")) _outerMat.SetColor("_Color", c);
            }
        }
    }
}
