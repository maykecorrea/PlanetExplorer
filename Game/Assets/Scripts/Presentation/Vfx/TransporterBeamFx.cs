using System;
using System.Collections.Generic;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Teletransporte AAA estilo Star Trek (substitui o antigo cilindro reto translúcido + domo):
    /// 1) milhares de partículas de energia minúsculas nascendo na SUPERFÍCIE da silhueta (vértices da malha, ou perfil
    ///    humanoide quando a malha não é legível), com deriva helicoidal suave e ruído — nenhuma forma reta;
    /// 2) dissolução real do corpo: os materiais do personagem são dissolvidos por um campo de ruído em espiral com borda
    ///    emissiva HDR (PD_ModularBodyPBR suporta nativamente via MaterialPropertyBlock; os demais recebem um material
    ///    substituto temporário e são restaurados ao final);
    /// 3) luz pontual pulsando com tremulação, brilho de chão radial de queda suave, cores HDR ciano-branco com acentos
    ///    dourados (amigo do bloom);
    /// 4) sequência reversa para a chegada (<see cref="TransporterBeamMode.Materialize"/>).
    /// Desmaterializar deixa o alvo oculto até um Materialize no mesmo alvo ou até <c>autoRestoreAfter</c> segundos.
    /// Sem alocação por frame (EmitParams reutilizado, arrays pré-alocados, ParticleSystem com teto).
    /// </summary>
    public sealed class TransporterBeamFx : MonoBehaviour
    {
        public const string RootName = "FX_TransporterBeam";
        public const string MoteShaderName = "PlanetDiscover/VFX/TransporterMote";
        public const string GroundShaderName = "PlanetDiscover/VFX/TransporterGroundGlow";
        public const string FallbackDissolveShaderName = "PlanetDiscover/VFX/TransporterDissolveLit";
        public const int MaxSurfacePoints = 1536;
        public const int MoteCap = 2400;
        public const int HazeCap = 90;
        public const float DefaultAutoRestoreSeconds = 6f;

        public static readonly Color EnergyCyan = new Color(0.45f, 0.95f, 1.0f, 1f);
        public static readonly Color EnergyWhite = new Color(0.92f, 0.98f, 1.0f, 1f);
        public static readonly Color EnergyGold = new Color(1.0f, 0.80f, 0.42f, 1f);

        private static readonly int BeamParamsId = Shader.PropertyToID("_PDBeamParams");
        private static readonly int BeamColorId = Shader.PropertyToID("_PDBeamColor");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly Color32 MoteCyan = new Color32(115, 242, 255, 255);
        private static readonly Color32 MoteWhite = new Color32(236, 250, 255, 255);
        private static readonly Color32 MoteGold = new Color32(255, 206, 112, 255);
        private static readonly Color32 HazeCyan = new Color32(90, 220, 255, 60);

        private static readonly Dictionary<int, TransporterBeamFx> Active = new Dictionary<int, TransporterBeamFx>();
        private static readonly List<Renderer> TmpRenderers = new List<Renderer>(32);
        private static readonly List<Light> TmpLights = new List<Light>(8);
        private static readonly List<Vector3> TmpVerts = new List<Vector3>(4096);
        private static Mesh _bakeMesh;
        private static float _pendingArrivalAt = -1f;

        private sealed class RendererSlot
        {
            public Renderer R;
            public Material[] Original;
            public Material[] Swapped;
            public bool HadBlock;
            public bool WasEnabled;
            public bool HideOnly;
        }

        private struct AuxRendererSlot
        {
            public Renderer R;
            public bool WasEnabled;
        }

        private struct AuxLightSlot
        {
            public Light L;
            public bool WasEnabled;
        }

        private readonly List<RendererSlot> _slots = new List<RendererSlot>(16);
        private readonly List<AuxRendererSlot> _auxRenderers = new List<AuxRendererSlot>(8);
        private readonly List<AuxLightSlot> _auxLights = new List<AuxLightSlot>(4);
        private readonly Dictionary<Material, Material> _fallbackCache = new Dictionary<Material, Material>();
        private Transform _target;
        private int _targetId;
        private TransporterBeamMode _mode;
        private float _duration;
        private float _elapsed;
        private float _delay;
        private float _autoRestoreAfter;
        private float _holdTimer;
        private bool _holding;
        private bool _completed;
        private bool _materialsRestored = true;
        private bool _visibilityRestored = true;
        private bool _playSound;
        private bool _waitForLoading;
        private float _loadingWait;
        private Action _onComplete;

        private Vector3[] _points = Array.Empty<Vector3>();
        private int _pointCount;
        private float _minY;   // relativo a target.position.y
        private float _maxY;
        private float _radius = 0.45f;

        private ParticleSystem _motes;
        private ParticleSystem _haze;
        private Light _light;
        private Transform _ground;
        private Material _moteMat;
        private Material _hazeMat;
        private Material _groundMat;
        private MaterialPropertyBlock _mpb;
        private ParticleSystem.EmitParams _emit;
        private float _moteCarry;
        private float _hazeCarry;
        private float _clock;

        public Transform Target => _target;
        public TransporterBeamMode Mode => _mode;
        public bool IsHoldingHidden => _holding;
        public bool IsCompleted => _completed;
        public int SurfacePointCount => _pointCount;
        public int AffectedRendererCount => _slots.Count;

        // ===================== API =====================

        public static TransporterBeamFx Play(Transform target, TransporterBeamMode mode, float duration = TransporterBeamTimeline.DefaultDuration,
            Action onComplete = null, float startDelay = 0f, bool playSound = true, float autoRestoreAfter = DefaultAutoRestoreSeconds,
            bool waitForLoadingOverlay = false)
        {
            if (target == null)
            {
                onComplete?.Invoke();
                return null;
            }
            int id = Unity67IdCompat.LegacyInstanceId(target);
            if (Active.TryGetValue(id, out var prev) && prev != null) prev.StopAndRestore();
            Active.Remove(id);

            var go = new GameObject(RootName);
            if (target.gameObject.scene.IsValid() && go.scene != target.gameObject.scene)
                SceneManager.MoveGameObjectToScene(go, target.gameObject.scene);
            var fx = go.AddComponent<TransporterBeamFx>();
            fx.Init(target, mode, duration, onComplete, startDelay, playSound, autoRestoreAfter, waitForLoadingOverlay);
            Active[id] = fx;
            return fx;
        }

        /// <summary>Alvos múltiplos (herói, parceiro, pets) com pequeno atraso orgânico entre eles. Só o primeiro toca som.</summary>
        public static void PlayGroup(IReadOnlyList<Transform> targets, TransporterBeamMode mode, float duration, Action onLeadComplete,
            float stagger = 0.16f, bool waitForLoadingOverlay = false)
        {
            bool leadDone = false;
            if (targets != null)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    var t = targets[i];
                    if (t == null) continue;
                    bool lead = !leadDone;
                    leadDone = true;
                    Play(t, mode, duration, lead ? onLeadComplete : null, lead ? 0f : stagger * i, playSound: lead,
                        waitForLoadingOverlay: waitForLoadingOverlay);
                }
            }
            if (!leadDone) onLeadComplete?.Invoke();
        }

        public static bool IsPlayingOn(Transform target) =>
            target != null && Active.TryGetValue(Unity67IdCompat.LegacyInstanceId(target), out var fx) && fx != null && !fx._completed;

        /// <summary>Marca que a próxima cena deve materializar o herói ao chegar (ex.: feixe para a Nave-Mãe).</summary>
        public static void RequestArrivalOnNextScene() => _pendingArrivalAt = Time.realtimeSinceStartup;

        public static bool HasPendingArrival => _pendingArrivalAt >= 0f;

        public static bool ConsumePendingArrival(float maxAgeSeconds = 120f)
        {
            if (_pendingArrivalAt < 0f) return false;
            bool fresh = Time.realtimeSinceStartup - _pendingArrivalAt <= maxAgeSeconds;
            _pendingArrivalAt = -1f;
            return fresh;
        }

        /// <summary>Encerra imediatamente e devolve os materiais/visibilidade originais.</summary>
        public void StopAndRestore()
        {
            RestoreMaterials();
            RestoreVisibility();
            if (_target != null && Active.TryGetValue(_targetId, out var cur) && cur == this) Active.Remove(_targetId);
            _completed = true;
            _holding = false;
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        // ===================== Setup =====================

        private void Init(Transform target, TransporterBeamMode mode, float duration, Action onComplete, float startDelay, bool playSound,
            float autoRestoreAfter, bool waitForLoading)
        {
            _target = target;
            _targetId = Unity67IdCompat.LegacyInstanceId(target);
            _mode = mode;
            _duration = TransporterBeamTimeline.ClampDuration(duration);
            _onComplete = onComplete;
            _delay = Mathf.Max(0f, startDelay);
            _playSound = playSound;
            _autoRestoreAfter = autoRestoreAfter;
            _waitForLoading = waitForLoading;
            _mpb = new MaterialPropertyBlock();
            _emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };

            CollectRenderers();
            ComputeBounds();
            SampleSurfacePoints();
            BuildVisuals();

            // Aplica o 1º frame já agora: na chegada o corpo nunca "pisca" inteiro antes de começar.
            ApplyFrame(TransporterBeamTimeline.Evaluate(_mode, 0f), 0f, emit: false);
            FollowTarget();
            if (_delay <= 0f && !_waitForLoading) StartSound();
        }

        private void CollectRenderers()
        {
            TmpRenderers.Clear();
            _auxRenderers.Clear();
            _auxLights.Clear();
            _target.GetComponentsInChildren(false, TmpRenderers);
            Shader fallback = null;
            bool fallbackLooked = false;
            for (int i = 0; i < TmpRenderers.Count; i++)
            {
                var r = TmpRenderers[i];
                if (r == null || !r.enabled) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || r is BillboardRenderer || r is SpriteRenderer)
                {
                    _auxRenderers.Add(new AuxRendererSlot { R = r, WasEnabled = r.enabled });
                    continue;
                }
                if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;

                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                var slot = new RendererSlot { R = r, Original = mats, WasEnabled = r.enabled, HadBlock = r.HasPropertyBlock() };
                Material[] swapped = null;
                bool transparent = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    var src = mats[m];
                    if (src == null || src.HasProperty(BeamParamsId)) continue;
                    if (src.renderQueue >= 3000) { transparent = true; continue; }
                    if (!fallbackLooked) { fallback = Shader.Find(FallbackDissolveShaderName); fallbackLooked = true; }
                    if (fallback == null) { transparent = true; continue; }
                    if (swapped == null) swapped = (Material[])mats.Clone();
                    swapped[m] = GetFallback(src, fallback);
                }
                if (swapped != null)
                {
                    // Materiais transparentes do mesmo renderer: substituto também (evita meio corpo sumir/ficar).
                    for (int m = 0; m < swapped.Length; m++)
                        if (swapped[m] != null && swapped[m].renderQueue >= 3000 && !swapped[m].HasProperty(BeamParamsId))
                            swapped[m] = GetFallback(swapped[m], fallback);
                    slot.Swapped = swapped;
                }
                else if (transparent)
                {
                    slot.HideOnly = true;
                }
                _slots.Add(slot);
            }
            TmpRenderers.Clear();

            TmpLights.Clear();
            _target.GetComponentsInChildren(false, TmpLights);
            for (int i = 0; i < TmpLights.Count; i++)
            {
                var l = TmpLights[i];
                if (l != null && l.enabled)
                    _auxLights.Add(new AuxLightSlot { L = l, WasEnabled = l.enabled });
            }
            TmpLights.Clear();

            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (s.Swapped != null) s.R.sharedMaterials = s.Swapped;
            }
            _materialsRestored = false;
            _visibilityRestored = false;
        }

        private Material GetFallback(Material src, Shader fallback)
        {
            if (_fallbackCache.TryGetValue(src, out var cached) && cached != null) return cached;
            var m = new Material(fallback) { name = src.name + "_Transporter", hideFlags = HideFlags.DontSave };
            Texture tex = null;
            Vector2 scale = Vector2.one, offset = Vector2.zero;
            if (src.HasProperty("_BaseMap")) { tex = src.GetTexture("_BaseMap"); scale = src.GetTextureScale("_BaseMap"); offset = src.GetTextureOffset("_BaseMap"); }
            if (tex == null && src.HasProperty("_MainTex")) { tex = src.GetTexture("_MainTex"); scale = src.GetTextureScale("_MainTex"); offset = src.GetTextureOffset("_MainTex"); }
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", scale);
                m.SetTextureOffset("_BaseMap", offset);
            }
            Color c = Color.white;
            if (src.HasProperty("_BaseColor")) c = src.GetColor("_BaseColor");
            else if (src.HasProperty("_Color")) c = src.GetColor("_Color");
            m.SetColor("_BaseColor", c);
            if (src.HasProperty("_EmissionColor") && src.IsKeywordEnabled("_EMISSION"))
                m.SetColor("_EmissionColor", src.GetColor("_EmissionColor"));
            bool alphaTest = (src.HasProperty("_AlphaClip") && src.GetFloat("_AlphaClip") > 0.5f)
                             || (src.renderQueue >= 2450 && src.renderQueue < 3000)
                             || src.renderQueue >= 3000;
            m.SetFloat("_AlphaClipOn", alphaTest ? 1f : 0f);
            m.SetFloat("_Cutoff", src.HasProperty("_Cutoff") ? src.GetFloat("_Cutoff") : 0.5f);
            m.SetFloat("_Cull", src.HasProperty("_Cull") ? src.GetFloat("_Cull") : 2f);
            _fallbackCache[src] = m;
            return m;
        }

        private void ComputeBounds()
        {
            Vector3 origin = _target.position;
            bool has = false;
            Bounds b = new Bounds(origin, Vector3.zero);
            for (int i = 0; i < _slots.Count; i++)
            {
                var r = _slots[i].R;
                if (r == null) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            if (!has || b.size.y < 0.2f) b = new Bounds(origin + Vector3.up * 0.9f, new Vector3(0.8f, 1.8f, 0.8f));
            _minY = b.min.y - origin.y;
            _maxY = b.max.y - origin.y;
            _radius = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z), 0.2f, 1.6f);
        }

        private void SampleSurfacePoints()
        {
            _points = new Vector3[MaxSurfacePoints];
            _pointCount = 0;
            int meshSources = 0;
            for (int i = 0; i < _slots.Count; i++)
                if (HasReadableMesh(_slots[i].R)) meshSources++;

            if (meshSources > 0)
            {
                int share = Mathf.Max(48, MaxSurfacePoints / meshSources);
                for (int i = 0; i < _slots.Count && _pointCount < MaxSurfacePoints; i++)
                {
                    var r = _slots[i].R;
                    if (!HasReadableMesh(r)) continue;
                    TmpVerts.Clear();
                    Matrix4x4 toWorld;
                    try
                    {
                        if (r is SkinnedMeshRenderer smr)
                        {
                            if (_bakeMesh == null) _bakeMesh = new Mesh { name = "PD_TransporterBake", hideFlags = HideFlags.DontSave };
                            smr.BakeMesh(_bakeMesh, true);
                            _bakeMesh.GetVertices(TmpVerts);
                            toWorld = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                        }
                        else
                        {
                            var mf = r.GetComponent<MeshFilter>();
                            mf.sharedMesh.GetVertices(TmpVerts);
                            toWorld = r.transform.localToWorldMatrix;
                        }
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    int n = TmpVerts.Count;
                    if (n == 0) continue;
                    int take = Mathf.Min(share, n, MaxSurfacePoints - _pointCount);
                    for (int k = 0; k < take; k++)
                    {
                        Vector3 w = toWorld.MultiplyPoint3x4(TmpVerts[UnityEngine.Random.Range(0, n)]);
                        _points[_pointCount++] = _target.InverseTransformPoint(w);
                    }
                }
                TmpVerts.Clear();
            }

            if (_pointCount < 64)
            {
                // Perfil humanoide (pés → cabeça) em elipse com ruído — abraça a silhueta, nunca um tubo.
                Vector3 origin = _target.position;
                int fill = MaxSurfacePoints / 2;
                for (int k = 0; k < fill && _pointCount < MaxSurfacePoints; k++)
                {
                    float h = UnityEngine.Random.value;
                    float r = TransporterBeamTimeline.SilhouetteRadius01(h) * _radius * UnityEngine.Random.Range(0.72f, 1.06f);
                    float a = UnityEngine.Random.value * Mathf.PI * 2f;
                    var w = origin + new Vector3(Mathf.Cos(a) * r, Mathf.Lerp(_minY, _maxY, h), Mathf.Sin(a) * r * 0.8f);
                    _points[_pointCount++] = _target.InverseTransformPoint(w);
                }
            }
        }

        private static bool HasReadableMesh(Renderer r)
        {
            if (r == null) return false;
            if (r is SkinnedMeshRenderer smr) return smr.sharedMesh != null && smr.sharedMesh.isReadable;
            var mf = r.GetComponent<MeshFilter>();
            return mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable;
        }

        private void BuildVisuals()
        {
            var moteShader = Shader.Find(MoteShaderName) ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (moteShader != null)
            {
                _moteMat = new Material(moteShader) { name = "PD_TransporterMote", hideFlags = HideFlags.DontSave };
                SetIfHas(_moteMat, "_Intensity", 4.2f);
                SetIfHas(_moteMat, "_Softness", 2.4f);
                SetIfHas(_moteMat, "_CoreWhite", 0.65f);
                _hazeMat = new Material(moteShader) { name = "PD_TransporterHaze", hideFlags = HideFlags.DontSave };
                SetIfHas(_hazeMat, "_Intensity", 1.6f);
                SetIfHas(_hazeMat, "_Softness", 1.2f);
                SetIfHas(_hazeMat, "_CoreWhite", 0.0f);
            }

            bool arrive = _mode == TransporterBeamMode.Materialize;
            _motes = CreateSystem("EnergyMotes", MoteCap, _moteMat, haze: false, arrive);
            _haze = CreateSystem("EnergyHaze", HazeCap, _hazeMat, haze: true, arrive);

            var lightGo = new GameObject("TransporterLight");
            lightGo.transform.SetParent(transform, false);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = Color.Lerp(EnergyCyan, EnergyWhite, 0.35f);
            _light.range = 3.4f + _radius * 2.2f;
            _light.intensity = 0f;
            _light.shadows = LightShadows.None;
            _light.renderMode = LightRenderMode.Auto;

            var groundShader = Shader.Find(GroundShaderName);
            if (groundShader != null)
            {
                var g = new GameObject("TransporterGroundGlow");
                g.transform.SetParent(transform, false);
                var mf = g.AddComponent<MeshFilter>();
                mf.sharedMesh = SharedQuad();
                var mr = g.AddComponent<MeshRenderer>();
                _groundMat = new Material(groundShader) { name = "PD_TransporterGround", hideFlags = HideFlags.DontSave };
                _groundMat.SetColor(ColorId, EnergyCyan * 1.4f);
                _groundMat.SetFloat(IntensityId, 0f);
                mr.sharedMaterial = _groundMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                float size = _radius * 4.4f;
                g.transform.localScale = new Vector3(size, size, 1f);
                _ground = g.transform;
            }
        }

        private static Mesh _quad;
        private static Mesh SharedQuad()
        {
            if (_quad != null) return _quad;
            _quad = new Mesh { name = "PD_TransporterQuad", hideFlags = HideFlags.DontSave };
            _quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            _quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            _quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            _quad.RecalculateNormals();
            _quad.RecalculateBounds();
            return _quad;
        }

        private static void SetIfHas(Material m, string prop, float v)
        {
            if (m != null && m.HasProperty(prop)) m.SetFloat(prop, v);
        }

        private ParticleSystem CreateSystem(string name, int cap, Material mat, bool haze, bool arrive)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = cap;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;
            main.startLifetime = haze ? new ParticleSystem.MinMaxCurve(0.9f, 1.6f) : new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
            float hazeK = Mathf.Max(0.7f, _radius * 1.6f);
            main.startSize = haze ? new ParticleSystem.MinMaxCurve(0.20f * hazeK, 0.46f * hazeK)
                                  : new ParticleSystem.MinMaxCurve(0.012f, 0.048f);
            main.startColor = Color.white;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;

            // Deriva helicoidal suave: órbita em Y ao redor do centro do personagem + leve subida (ou descida/convergência na chegada).
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = arrive
                ? new ParticleSystem.MinMaxCurve(-0.28f, 0.04f)
                : (haze ? new ParticleSystem.MinMaxCurve(0.12f, 0.32f) : new ParticleSystem.MinMaxCurve(0.06f, 0.55f));
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = haze ? new ParticleSystem.MinMaxCurve(0.5f, 1.0f) : new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            vel.radial = arrive ? new ParticleSystem.MinMaxCurve(-0.22f, -0.04f) : new ParticleSystem.MinMaxCurve(-0.03f, 0.10f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = haze ? 0.22f : 0.38f;
            noise.frequency = 1.15f;
            noise.scrollSpeed = 0.7f;
            noise.damping = true;
            noise.octaveCount = 1;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, haze ? 0.3f : 0.12f), new GradientAlphaKey(0.85f, 0.65f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            var curve = haze
                ? new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.4f, 1f), new Keyframe(1f, 0.7f))
                : new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.18f, 1f), new Keyframe(0.42f, 0.55f), new Keyframe(0.66f, 1f), new Keyframe(1f, 0f));
            sol.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            if (mat != null) psr.sharedMaterial = mat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.maxParticleSize = 0.6f;
            ps.Play(false);
            return ps;
        }

        // ===================== Loop =====================

        private void StartSound()
        {
            if (!_playSound) return;
            _playSound = false;
            GameAudioManager.PlaySfxGlobal(GameSfxKind.TransporterBeam, 0.85f);
        }

        private void Update()
        {
            if (_target == null)
            {
                // Alvo destruído (ex.: troca de cena): só deixa as partículas morrerem.
                if (!_completed) { _completed = true; _onComplete?.Invoke(); _onComplete = null; }
                if (_motes == null || _motes.particleCount == 0) Destroy(gameObject);
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            _clock += dt;
            FollowTarget();

            if (_holding)
            {
                ApplyLights(0f, 0f);
                _holdTimer += dt;
                if (_autoRestoreAfter > 0f && _holdTimer >= _autoRestoreAfter)
                {
                    // A cena não trocou: o herói volta materializando (nunca fica invisível).
                    var t = _target;
                    StopAndRestoreVisibilityOnly();
                    Play(t, TransporterBeamMode.Materialize, 1.4f, playSound: false);
                }
                return;
            }

            if (_completed)
            {
                ApplyLights(0f, 0f);
                if ((_motes == null || _motes.particleCount == 0) && (_haze == null || _haze.particleCount == 0)) Destroy(gameObject);
                return;
            }

            if (_waitForLoading)
            {
                _loadingWait += dt;
                if (_loadingWait < 15f && (MapTransitionLoadingController.IsAnyTransitioning || MapTransitionLoadingController.OverlayVisible))
                {
                    ApplyFrame(TransporterBeamTimeline.Evaluate(_mode, 0f), dt, emit: false);
                    return;
                }
                _waitForLoading = false;
                if (_delay <= 0f) StartSound();
            }

            if (_delay > 0f)
            {
                _delay -= dt;
                ApplyFrame(TransporterBeamTimeline.Evaluate(_mode, 0f), dt, emit: false);
                if (_delay <= 0f) StartSound();
                return;
            }

            _elapsed += dt;
            float p = TransporterBeamTimeline.Progress(_elapsed, _duration);
            ApplyFrame(TransporterBeamTimeline.Evaluate(_mode, p), dt, emit: true);
            if (p >= 1f) Complete();
        }

        private void FollowTarget()
        {
            if (_target == null) return;
            Vector3 o = _target.position;
            transform.position = o + Vector3.up * ((_minY + _maxY) * 0.5f);
            if (_light != null) _light.transform.position = o + Vector3.up * Mathf.Lerp(_minY, _maxY, 0.55f);
            if (_ground != null) _ground.position = new Vector3(o.x, o.y + _minY + 0.03f, o.z);
        }

        private void ApplyFrame(TransporterBeamFrame f, float dt, bool emit)
        {
            float worldMin = _target.position.y + _minY - 0.02f;
            float worldMax = _target.position.y + _maxY + 0.02f;
            var param = new Vector4(f.Dissolve, 0.085f, worldMin, worldMax);
            float flicker = 0.85f + 0.15f * Mathf.PerlinNoise(_clock * 9f, 0.37f);
            var edge = new Color(EnergyCyan.r * 3.2f * flicker, EnergyCyan.g * 3.2f * flicker, EnergyCyan.b * 3.4f * flicker, f.Shimmer);

            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (s.R == null) continue;
                if (s.HideOnly)
                {
                    bool show = f.Dissolve < 0.55f;
                    if (s.R.enabled != show) s.R.enabled = show;
                    continue;
                }
                s.R.GetPropertyBlock(_mpb);
                _mpb.SetVector(BeamParamsId, param);
                _mpb.SetColor(BeamColorId, edge);
                s.R.SetPropertyBlock(_mpb);
            }

            bool showAux = f.Dissolve < 0.55f;
            for (int i = 0; i < _auxRenderers.Count; i++)
            {
                var ar = _auxRenderers[i];
                if (ar.R != null && ar.R.enabled != showAux) ar.R.enabled = showAux;
            }
            for (int i = 0; i < _auxLights.Count; i++)
            {
                var al = _auxLights[i];
                if (al.L != null && al.L.enabled != showAux) al.L.enabled = showAux;
            }

            ApplyLights(f.Light01, f.Ground01);

            if (!emit || _pointCount == 0) return;
            float scale = Mathf.Clamp(_radius / 0.45f, 0.6f, 2.2f);
            int motes = TransporterBeamTimeline.MotesToEmit(1500f * scale * f.Emission01, dt, ref _moteCarry);
            int haze = TransporterBeamTimeline.MotesToEmit(48f * f.Emission01, dt, ref _hazeCarry, 8);
            EmitFrom(_motes, motes, f.SweepFront01, false);
            EmitFrom(_haze, haze, f.SweepFront01, true);
        }

        private void ApplyLights(float light01, float ground01)
        {
            if (_light != null)
            {
                float pulse = 0.78f + 0.22f * Mathf.Sin(_clock * 17f) + 0.18f * (Mathf.PerlinNoise(_clock * 23f, 1.7f) - 0.5f);
                _light.intensity = 4.2f * light01 * pulse;
                _light.enabled = light01 > 0.001f;
            }
            if (_groundMat != null) _groundMat.SetFloat(IntensityId, 2.4f * ground01 * (0.9f + 0.1f * Mathf.Sin(_clock * 6f)));
        }

        private void EmitFrom(ParticleSystem ps, int count, float front01, bool haze)
        {
            if (ps == null || count <= 0) return;
            float span = Mathf.Max(0.05f, _maxY - _minY);
            for (int i = 0; i < count; i++)
            {
                // Metade das partículas nasce perto da frente de dissolução (onde o corpo "vira energia").
                int idx = UnityEngine.Random.Range(0, _pointCount);
                if (!haze && (i & 1) == 0)
                {
                    float best = 9f;
                    for (int tries = 0; tries < 3; tries++)
                    {
                        int c = UnityEngine.Random.Range(0, _pointCount);
                        float d = Mathf.Abs((_points[c].y - _minY) / span - front01);
                        if (d < best) { best = d; idx = c; }
                    }
                }
                Vector3 pos = _target.TransformPoint(_points[idx]);
                pos += UnityEngine.Random.insideUnitSphere * (haze ? 0.08f : 0.025f);
                _emit.position = pos;
                if (haze)
                {
                    _emit.startColor = HazeCyan;
                }
                else
                {
                    float roll = UnityEngine.Random.value;
                    _emit.startColor = roll < 0.08f ? MoteGold : (roll < 0.32f ? MoteWhite : MoteCyan);
                }
                ps.Emit(_emit, 1);
            }
        }

        private void Complete()
        {
            _completed = true;
            ApplyLights(0f, 0f);
            if (_mode == TransporterBeamMode.Dematerialize)
            {
                RestoreMaterials();
                HideAll();
                _holding = true;
                _holdTimer = 0f;
            }
            else
            {
                RestoreMaterials();
                RestoreVisibility();
                if (Active.TryGetValue(_targetId, out var cur) && cur == this) Active.Remove(_targetId);
            }
            var cb = _onComplete;
            _onComplete = null;
            cb?.Invoke();
        }

        private void HideAll()
        {
            for (int i = 0; i < _slots.Count; i++)
                if (_slots[i].R != null) _slots[i].R.enabled = false;
            for (int i = 0; i < _auxRenderers.Count; i++)
                if (_auxRenderers[i].R != null) _auxRenderers[i].R.enabled = false;
            for (int i = 0; i < _auxLights.Count; i++)
                if (_auxLights[i].L != null) _auxLights[i].L.enabled = false;
        }

        private void StopAndRestoreVisibilityOnly()
        {
            RestoreVisibility();
            if (Active.TryGetValue(_targetId, out var cur) && cur == this) Active.Remove(_targetId);
            _holding = false;
            Destroy(gameObject);
        }

        private void RestoreMaterials()
        {
            if (_materialsRestored) return;
            _materialsRestored = true;
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (s.R == null) continue;
                if (s.Swapped != null && SameMaterials(s.R.sharedMaterials, s.Swapped)) s.R.sharedMaterials = s.Original;
                if (s.HideOnly) continue;
                if (!s.HadBlock)
                {
                    s.R.SetPropertyBlock(null);
                }
                else
                {
                    s.R.GetPropertyBlock(_mpb);
                    _mpb.SetVector(BeamParamsId, new Vector4(0f, 0.085f, 0f, 2f));
                    _mpb.SetColor(BeamColorId, new Color(0f, 0f, 0f, 0f));
                    s.R.SetPropertyBlock(_mpb);
                }
            }
            foreach (var kv in _fallbackCache)
                if (kv.Value != null) SafeDestroy(kv.Value);
            _fallbackCache.Clear();
        }

        private void RestoreVisibility()
        {
            if (_visibilityRestored) return;
            _visibilityRestored = true;
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (s.R != null) s.R.enabled = s.WasEnabled;
            }
            for (int i = 0; i < _auxRenderers.Count; i++)
            {
                var ar = _auxRenderers[i];
                if (ar.R != null) ar.R.enabled = ar.WasEnabled;
            }
            for (int i = 0; i < _auxLights.Count; i++)
            {
                var al = _auxLights[i];
                if (al.L != null) al.L.enabled = al.WasEnabled;
            }
        }

        private static bool SameMaterials(Material[] a, Material[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private static void SafeDestroy(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        private void OnDestroy()
        {
            // Segurança: nunca deixa o personagem com material substituto, MPB ou invisível se o FX for destruído antes.
            if (_target != null)
            {
                RestoreMaterials();
                RestoreVisibility();
            }
            if (Active.TryGetValue(_targetId, out var cur) && cur == this) Active.Remove(_targetId);
            SafeDestroy(_moteMat);
            SafeDestroy(_hazeMat);
            SafeDestroy(_groundMat);
        }
    }
}
