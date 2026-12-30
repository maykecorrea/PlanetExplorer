using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Rig reutilizável de VFX AAA de Turbina Espacial Volumétrica:
    /// - Malha aerodinâmica ogival/cônica procedural (zero cápsulas primitivas!) com shader URP <c>VFX_SpaceThrusterPlume</c>
    /// - Chama dual-core (núcleo branco-quente + envelope plasma turbulento com Fresnel suave + diamantes de Mach animados)
    /// - Transição dinâmica de cor em tempo real (Cruzeiro Ciano → Pós-Combustão/Dobra Dourado Supernova)
    /// - Halo incandescente no bocal + anéis de choque Mach dinâmicos
    /// - ParticleSystem de íons/faíscas esticadas pela velocidade (<c>ParticleSystemRenderMode.Stretch</c>)
    /// - ParticleSystem opcional de Ground Wash (anel 360º de vapor/poeira no chão do pad no pouso SpaceX)
    /// - PointLight dinâmica com flickering de motor a jato
    /// </summary>
    public class ShipThrusterVfxRig : MonoBehaviour
    {
        private static Texture2D _softGlowTexture;
        private static Texture2D _turbulenceTexture;
        private static Shader _thrusterPlumeShader;
        private static Shader _cosmicParticleShader;
        private static Mesh _sharedPlumeMesh;
        private static Mesh _sharedNozzleGlowMesh;
        private static Material _additiveParticleMat;
        private static Material _emberParticleMat;
        private static Material _smokeParticleMat;

        private Transform _plumeRoot;
        private Transform _innerCoreCone;
        private Transform _outerPlumeCone;
        private Transform _nozzleHalo;
        private Transform _machRing1;
        private Transform _machRing2;
        private MeshRenderer _innerRenderer;
        private MeshRenderer _outerRenderer;
        private MeshRenderer _nozzleHaloRenderer;
        private MeshRenderer _mach1Renderer;
        private MeshRenderer _mach2Renderer;
        private Material _innerMat;
        private Material _outerMat;
        private Material _nozzleHaloMat;
        private Material _mach1Mat;
        private Material _mach2Mat;
        private Light _thrusterLight;
        private ParticleSystem _exhaustPs;
        private ParticleSystem _emberPs;
        private ParticleSystem _groundWashPs;
        private Transform _groundWashTransform;

        private Color _identityColor = new Color(0.05f, 0.90f, 1.0f);
        private Color _overdriveColor = new Color(1.00f, 0.68f, 0.16f);
        private float _flickerSeed;
        private float _baseScale = 1.0f;

        public static Color GetRoleIdentityColor(CombatShipRole role)
        {
            switch (role)
            {
                case CombatShipRole.InfantryFighter:
                    return new Color(0.05f, 0.90f, 1.00f); // Ciano Elétrico
                case CombatShipRole.TankBomber:
                    return new Color(1.00f, 0.48f, 0.06f); // Laranja / Âmbar Ígneo
                case CombatShipRole.LongRangeArtillery:
                default:
                    return new Color(0.84f, 0.16f, 0.98f); // Magenta / Roxo Plasma
            }
        }

        public static ShipThrusterVfxRig AttachTo(
            Transform parent,
            CombatShipRole role,
            Vector3 localNozzleOffset,
            Vector3 localExhaustDirection,
            float scale = 1.0f,
            bool enableGroundWash = true)
        {
            return AttachToWithColor(parent, GetRoleIdentityColor(role), new Color(1.00f, 0.68f, 0.16f),
                localNozzleOffset, localExhaustDirection, scale, enableGroundWash);
        }

        public static ShipThrusterVfxRig AttachToWithColor(
            Transform parent,
            Color identityColor,
            Color overdriveColor,
            Vector3 localNozzleOffset,
            Vector3 localExhaustDirection,
            float scale = 1.0f,
            bool enableGroundWash = false)
        {
            var go = new GameObject("ShipThrusterVfxRig");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localNozzleOffset;
            if (localExhaustDirection.sqrMagnitude > 0.001f)
            {
                go.transform.localRotation = Quaternion.FromToRotation(Vector3.down, localExhaustDirection.normalized);
            }

            var rig = go.AddComponent<ShipThrusterVfxRig>();
            rig._overdriveColor = overdriveColor;
            rig.Initialize(identityColor, scale, enableGroundWash);
            return rig;
        }

        private void Initialize(Color identityColor, float scale, bool enableGroundWash)
        {
            _identityColor = identityColor;
            _baseScale = Mathf.Max(0.25f, scale);
            _flickerSeed = UnityEngine.Random.Range(0f, 100f);
            EnsureSharedResources();

            _plumeRoot = new GameObject("PlumeRoot").transform;
            _plumeRoot.SetParent(transform, false);

            // 1. Cone volumétrico interno branco-quente (núcleo plasma com diamantes de Mach)
            _innerCoreCone = CreateVolumetricPlumeMesh("InnerCore", _plumeRoot,
                coreHdr: new Color(3.4f, 4.0f, 4.6f, 1f),
                outerHdr: new Color(Mathf.Lerp(_identityColor.r, 1f, 0.45f) * 2.4f, Mathf.Lerp(_identityColor.g, 1f, 0.45f) * 2.4f, Mathf.Lerp(_identityColor.b, 1f, 0.45f) * 2.4f, 1f),
                boostHdr: new Color(3.4f, 2.3f, 0.9f, 1f),
                fresnel: 1.55f, machCount: 4.5f, scrollSpeed: 8.2f, alpha: 0.96f,
                out _innerRenderer, out _innerMat);

            // 2. Envelope externo turbulento de plasma com Fresnel macio
            _outerPlumeCone = CreateVolumetricPlumeMesh("OuterPlume", _plumeRoot,
                coreHdr: new Color(_identityColor.r * 2.6f, _identityColor.g * 2.6f, _identityColor.b * 2.6f, 1f),
                outerHdr: new Color(_identityColor.r * 1.9f, _identityColor.g * 1.9f, _identityColor.b * 1.9f, 1f),
                boostHdr: new Color(_overdriveColor.r * 2.6f, _overdriveColor.g * 2.2f, _overdriveColor.b * 1.5f, 1f),
                fresnel: 2.15f, machCount: 3.0f, scrollSpeed: 6.2f, alpha: 0.72f,
                out _outerRenderer, out _outerMat);

            // 3. Halo incandescente na boca do propulsor
            _nozzleHalo = CreateNozzleHalo("NozzleGlowHalo", _plumeRoot, _identityColor, out _nozzleHaloRenderer, out _nozzleHaloMat);

            // 4. Anéis de choque Mach (Mach diamonds) sob alta potência / overdrive (AAA SpaceProps)
            _machRing1 = CreateMachRing("MachRing1", _plumeRoot, _identityColor, out _mach1Renderer, out _mach1Mat);
            _machRing2 = CreateMachRing("MachRing2", _plumeRoot, Color.Lerp(_identityColor, Color.white, 0.45f), out _mach2Renderer, out _mach2Mat);

            // 5. Luz dinâmica da turbina
            var lightGo = new GameObject("ThrusterPointLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, -0.35f * _baseScale, 0f);
            _thrusterLight = lightGo.AddComponent<Light>();
            _thrusterLight.type = LightType.Point;
            _thrusterLight.color = Color.Lerp(_identityColor, Color.white, 0.25f);
            _thrusterLight.range = 8.5f * _baseScale;
            _thrusterLight.intensity = 0f;
            _thrusterLight.shadows = LightShadows.None;

            // 6. ParticleSystem de Jato de Plasma Iônico (agulhas cósmicas afiladas, zero quadrados!)
            _exhaustPs = CreateExhaustParticleSystem();
            // 6b. Enxame secundário de micro-faíscas estelares redondas que acompanham a esteira
            _emberPs = CreateIonEmberParticleSystem();

            // 7. ParticleSystem de Ground Wash (anel 360º de vapor no pad durante pouso SpaceX)
            if (enableGroundWash)
            {
                _groundWashPs = CreateGroundWashParticleSystem();
                _groundWashTransform = _groundWashPs.transform;
            }

            ApplyState(0f, 0f, transform.position, Time.time, 0f);
        }

        public void ApplyState(float throttle, float groundWashIntensity, Vector3 padGroundWorldPos, float timeNow)
        {
            ApplyState(throttle, groundWashIntensity, padGroundWorldPos, timeNow, throttle > 1.05f ? Mathf.Clamp01((throttle - 1.0f) * 2.0f) : 0f);
        }

        public void ApplyState(float throttle, float groundWashIntensity, Vector3 padGroundWorldPos, float timeNow, float boostBlend)
        {
            float t = Mathf.Clamp(throttle, 0f, 2.25f);
            float b = Mathf.Clamp01(boostBlend);
            bool active = t > 0.02f;

            float flicker = 1.0f
                + Mathf.Sin((timeNow + _flickerSeed) * (52.0f + b * 24.0f)) * (0.09f + b * 0.045f)
                + Mathf.Sin((timeNow + _flickerSeed) * (87.0f + b * 36.0f)) * (0.05f + b * 0.025f);

            Color liveColor = Color.Lerp(_identityColor, _overdriveColor, b);
            Color machColor = b > 0.35f
                ? Color.Lerp(new Color(0.28f, 0.94f, 1.00f), _overdriveColor, 0.55f)
                : liveColor;

            if (_plumeRoot != null)
            {
                _plumeRoot.gameObject.SetActive(active);
                if (active)
                {
                    float len = (0.76f + t * 1.62f + b * 1.95f) * flicker * _baseScale;
                    float rad = (0.19f + t * 0.135f + b * 0.085f) * _baseScale;

                    // Núcleo branco-ciano focado + envelope externo poderoso e vibrante em turbo
                    _innerCoreCone.localPosition = Vector3.zero;
                    _innerCoreCone.localScale = new Vector3(rad * 0.52f, len * 0.84f, rad * 0.52f);

                    _outerPlumeCone.localPosition = Vector3.zero;
                    _outerPlumeCone.localScale = new Vector3(rad * 1.38f, len * 1.28f, rad * 1.38f);

                    if (_innerMat != null && _innerMat.HasProperty("_Throttle"))
                    {
                        _innerMat.SetFloat("_Throttle", t);
                        _innerMat.SetFloat("_BoostBlend", b);
                    }
                    if (_outerMat != null && _outerMat.HasProperty("_Throttle"))
                    {
                        _outerMat.SetFloat("_Throttle", t);
                        _outerMat.SetFloat("_BoostBlend", b);
                    }

                    if (_nozzleHalo != null)
                    {
                        float haloRad = rad * (1.70f + b * 0.78f) * flicker;
                        _nozzleHalo.localPosition = new Vector3(0f, -0.06f * _baseScale, 0f);
                        _nozzleHalo.localScale = new Vector3(haloRad, haloRad * 0.45f, haloRad);
                        if (_nozzleHaloMat != null)
                        {
                            Color nc = new Color(machColor.r, machColor.g, machColor.b, 0.76f + b * 0.22f);
                            if (_nozzleHaloMat.HasProperty("_TintColor")) _nozzleHaloMat.SetColor("_TintColor", nc * (1.60f + b * 0.48f));
                            else if (_nozzleHaloMat.HasProperty("_BaseColor")) _nozzleHaloMat.SetColor("_BaseColor", nc);
                        }
                    }

                    bool showMach = t > 0.48f || b > 0.12f;
                    _machRing1.gameObject.SetActive(showMach);
                    _machRing2.gameObject.SetActive(showMach);
                    if (showMach)
                    {
                        float pulse = 0.88f + Mathf.Sin((timeNow + _flickerSeed) * (64f + b * 24f)) * (0.20f + b * 0.12f);
                        _machRing1.localPosition = new Vector3(0f, -len * 0.28f, 0f);
                        _machRing1.localScale = new Vector3(rad * (1.06f + b * 0.34f) * pulse, rad * 0.48f, rad * (1.06f + b * 0.34f) * pulse);
                        _machRing2.localPosition = new Vector3(0f, -len * 0.56f, 0f);
                        _machRing2.localScale = new Vector3(rad * (0.78f + b * 0.28f) * pulse, rad * 0.40f, rad * (0.78f + b * 0.28f) * pulse);
                        UpdateMachColor(_mach1Mat, machColor);
                        UpdateMachColor(_mach2Mat, Color.Lerp(new Color(0.32f, 0.94f, 1.00f), Color.white, 0.35f));
                    }
                }
            }

            if (_thrusterLight != null)
            {
                _thrusterLight.enabled = active;
                _thrusterLight.color = Color.Lerp(machColor, Color.white, 0.18f);
                _thrusterLight.range = (8.5f + b * 5.2f) * _baseScale;
                _thrusterLight.intensity = active ? Mathf.Clamp((t * 3.1f + b * 3.4f) * flicker, 0f, 8.4f) : 0f;
            }

            if (_exhaustPs != null)
            {
                var em = _exhaustPs.emission;
                em.rateOverTime = active ? Mathf.Lerp(26f, 145f, Mathf.Clamp01((t + b * 0.85f) / 1.85f)) : 0f;
                var main = _exhaustPs.main;
                main.startSpeed = (6.2f + t * 9.5f + b * 12.0f) * _baseScale;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    Color.Lerp(new Color(0.45f, 0.96f, 1.00f), Color.white, 0.55f),
                    Color.Lerp(liveColor, new Color(0.54f, 0.28f, 1.0f), 0.34f));
                if (active && !_exhaustPs.isPlaying) _exhaustPs.Play();
            }

            if (_emberPs != null)
            {
                var em = _emberPs.emission;
                em.rateOverTime = active ? Mathf.Lerp(10f, 64f, Mathf.Clamp01((t + b * 0.9f) / 1.85f)) : 0f;
                var main = _emberPs.main;
                main.startSpeed = (2.8f + t * 5.2f + b * 8.5f) * _baseScale;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    Color.Lerp(liveColor, Color.white, 0.65f),
                    Color.Lerp(liveColor, b > 0.25f ? new Color(0.84f, 0.34f, 1.0f) : new Color(0.25f, 0.62f, 1.0f), 0.48f));
                if (active && !_emberPs.isPlaying) _emberPs.Play();
            }

            if (_groundWashPs != null && _groundWashTransform != null)
            {
                float gw = Mathf.Clamp01(groundWashIntensity);
                _groundWashTransform.position = padGroundWorldPos + new Vector3(0f, 0.08f, 0f);
                var em = _groundWashPs.emission;
                em.rateOverTime = gw > 0.05f ? Mathf.Lerp(12f, 65f, gw) : 0f;
                var main = _groundWashPs.main;
                main.startSpeed = Mathf.Lerp(1.2f, 3.8f, gw) * _baseScale;
                if (gw > 0.05f && !_groundWashPs.isPlaying) _groundWashPs.Play();
            }
        }

        private static void UpdateMachColor(Material mat, Color col)
        {
            if (mat == null) return;
            Color c = new Color(col.r, col.g, col.b, 0.72f);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", c * 1.45f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        }

        private void OnDestroy()
        {
            DestroyRuntimeMaterial(ref _innerMat);
            DestroyRuntimeMaterial(ref _outerMat);
            DestroyRuntimeMaterial(ref _nozzleHaloMat);
            DestroyRuntimeMaterial(ref _mach1Mat);
            DestroyRuntimeMaterial(ref _mach2Mat);
            if (_groundWashTransform != null && _groundWashTransform.parent != transform)
            {
                if (Application.isPlaying) Destroy(_groundWashTransform.gameObject);
                else DestroyImmediate(_groundWashTransform.gameObject);
            }
        }

        private static void DestroyRuntimeMaterial(ref Material mat)
        {
            if (mat == null) return;
            if (Application.isPlaying) Destroy(mat);
            else DestroyImmediate(mat);
            mat = null;
        }

        private Transform CreateVolumetricPlumeMesh(
            string name, Transform parent,
            Color coreHdr, Color outerHdr, Color boostHdr,
            float fresnel, float machCount, float scrollSpeed, float alpha,
            out MeshRenderer mr, out Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _sharedPlumeMesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            if (_thrusterPlumeShader != null)
            {
                mat = new Material(_thrusterPlumeShader);
                if (_turbulenceTexture != null) mat.SetTexture("_NoiseTex", _turbulenceTexture);
                mat.SetColor("_CoreColor", coreHdr);
                mat.SetColor("_OuterColor", outerHdr);
                mat.SetColor("_BoostColor", boostHdr);
                mat.SetFloat("_FresnelPower", fresnel);
                mat.SetFloat("_MachCount", machCount);
                mat.SetFloat("_ScrollSpeed", scrollSpeed);
                mat.SetFloat("_Alpha", alpha);
                mat.SetFloat("_Throttle", 1.0f);
                mat.SetFloat("_BoostBlend", 0.0f);
            }
            else
            {
                mat = CreateTransparentEmissiveMaterial(new Color(outerHdr.r * 0.5f, outerHdr.g * 0.5f, outerHdr.b * 0.5f, alpha), 2.4f, mode: 0f);
            }
            mr.sharedMaterial = mat;
            return go.transform;
        }

        private Transform CreateNozzleHalo(string name, Transform parent, Color col, out MeshRenderer mr, out Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _sharedNozzleGlowMesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mat = CreateTransparentEmissiveMaterial(new Color(col.r, col.g, col.b, 0.85f), 2.2f, mode: 0f);
            mr.sharedMaterial = mat;
            return go.transform;
        }

        private Transform CreateMachRing(string name, Transform parent, Color col, out MeshRenderer mr, out Material mat)
        {
            var prefab = Resources.Load<GameObject>("Models/SpaceProps/space_starmap_warp_ring");
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, parent);
                go.name = name;
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                var cols = go.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cols.Length; i++)
                {
                    if (cols[i] == null) continue;
                    if (Application.isPlaying) Destroy(cols[i]);
                    else DestroyImmediate(cols[i]);
                }
            }
            else
            {
                go = new GameObject(name);
                go.transform.SetParent(parent, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _sharedNozzleGlowMesh;
                go.AddComponent<MeshRenderer>();
            }

            mat = CreateTransparentEmissiveMaterial(new Color(col.r, col.g, col.b, 0.72f), 2.4f, mode: 3f);
            mr = null;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                int count = r.sharedMaterials != null && r.sharedMaterials.Length > 0 ? r.sharedMaterials.Length : 1;
                var mats = new Material[count];
                for (int m = 0; m < count; m++) mats[m] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (mr == null && r is MeshRenderer meshR) mr = meshR;
            }
            return go.transform;
        }

        private ParticleSystem CreateExhaustParticleSystem()
        {
            var psGo = new GameObject("ExhaustParticles");
            psGo.transform.SetParent(transform, false);
            psGo.transform.localPosition = new Vector3(0f, -0.10f * _baseScale, 0f);
            // Emite para baixo (-Y local -> alinhado com direção do jato)
            psGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
            main.startSpeed = 7.4f * _baseScale;
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f * _baseScale, 0.135f * _baseScale);
            main.startColor = new ParticleSystem.MinMaxGradient(
                Color.Lerp(_identityColor, Color.white, 0.65f),
                _identityColor);
            main.maxParticles = 160;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 5.5f;
            shape.radius = 0.12f * _baseScale;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            var curve = new AnimationCurve(new Keyframe(0f, 0.90f), new Keyframe(0.22f, 1.10f), new Keyframe(1f, 0.02f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(_identityColor, 0.28f),
                    new GradientColorKey(new Color(0.24f, 0.42f, 1.00f), 0.72f),
                    new GradientColorKey(new Color(0.46f, 0.16f, 0.95f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.92f, 0f),
                    new GradientAlphaKey(0.68f, 0.38f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = grad;

            var psr = psGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = _additiveParticleMat;
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.042f;
            psr.lengthScale = 2.6f;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            return ps;
        }

        private ParticleSystem CreateIonEmberParticleSystem()
        {
            var psGo = new GameObject("CosmicIonEmbers");
            psGo.transform.SetParent(transform, false);
            psGo.transform.localPosition = new Vector3(0f, -0.18f * _baseScale, 0f);
            psGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.62f);
            main.startSpeed = 4.2f * _baseScale;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f * _baseScale, 0.14f * _baseScale);
            main.maxParticles = 96;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 13f;
            shape.radius = 0.16f * _baseScale;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.75f), new Keyframe(0.35f, 1.0f), new Keyframe(1f, 0.0f)));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(0.38f, 0.90f, 1.0f), 0.45f),
                    new GradientColorKey(new Color(0.62f, 0.28f, 1.0f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.85f, 0f),
                    new GradientAlphaKey(0.42f, 0.55f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = grad;

            var psr = psGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = _emberParticleMat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            return ps;
        }

        private ParticleSystem CreateGroundWashParticleSystem()
        {
            var psGo = new GameObject("GroundWashSmokeRing");
            psGo.transform.SetParent(transform.root, true);
            psGo.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            main.startSpeed = 2.4f * _baseScale;
            main.startSize = new ParticleSystem.MinMaxCurve(0.30f * _baseScale, 0.72f * _baseScale);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.78f, 0.84f, 0.90f, 0.55f),
                Color.Lerp(new Color(0.65f, 0.70f, 0.78f, 0.45f), _identityColor, 0.25f));
            main.maxParticles = 120;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.35f * _baseScale;
            shape.radiusThickness = 0.25f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(1f, 2.2f)));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.Lerp(Color.white, _identityColor, 0.30f), 0f),
                    new GradientColorKey(new Color(0.55f, 0.60f, 0.68f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.65f, 0f),
                    new GradientAlphaKey(0.35f, 0.55f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = grad;

            var psr = psGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = _smokeParticleMat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        private static Material CreateTransparentEmissiveMaterial(Color col, float emissionMult, float mode = 0f)
        {
            if (_cosmicParticleShader != null)
            {
                var cmat = new Material(_cosmicParticleShader);
                cmat.SetFloat("_Mode", mode);
                cmat.SetFloat("_UseTex", 0f);
                cmat.SetFloat("_SpikeStrength", mode < 0.5f ? 0.38f : 0f);
                cmat.SetFloat("_CoreBoost", Mathf.Clamp(emissionMult * 0.72f, 0.9f, 3.2f));
                cmat.SetColor("_TintColor", new Color(col.r, col.g, col.b, col.a));
                cmat.renderQueue = (int)RenderQueue.Transparent + 14;
                return cmat;
            }

            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("Standard");
            var mat = new Material(shader);
            Color hdr = new Color(col.r * emissionMult, col.g * emissionMult, col.b * emissionMult, col.a);
            if (_softGlowTexture != null)
            {
                mat.mainTexture = _softGlowTexture;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _softGlowTexture);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdr);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdr);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_BLENDMODE_ADD");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)RenderQueue.Transparent + 12;
            return mat;
        }

        private static void EnsureSharedResources()
        {
            if (_thrusterPlumeShader == null)
            {
                _thrusterPlumeShader = Resources.Load<Shader>("Shaders/VFX/VFX_SpaceThrusterPlume")
                                       ?? Shader.Find("PlanetDiscover/VFX/SpaceThrusterPlume");
            }
            if (_cosmicParticleShader == null)
            {
                _cosmicParticleShader = Resources.Load<Shader>("Shaders/VFX/VFX_SpaceCosmicParticle")
                                        ?? Shader.Find("PlanetDiscover/VFX/SpaceCosmicParticle");
            }
            if (_turbulenceTexture == null)
            {
                _turbulenceTexture = Resources.Load<Texture2D>("Textures/VFX/vfx_03b_fluid_wisps")
                                     ?? Resources.Load<Texture2D>("Textures/VFX/vfx_02_voronoi_energy");
            }
            if (_sharedPlumeMesh == null)
                _sharedPlumeMesh = BuildVolumetricPlumeMesh();
            if (_sharedNozzleGlowMesh == null)
                _sharedNozzleGlowMesh = BuildNozzleHaloMesh();

            if (_softGlowTexture == null)
            {
                const int sz = 64;
                _softGlowTexture = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                _softGlowTexture.wrapMode = TextureWrapMode.Clamp;
                for (int y = 0; y < sz; y++)
                {
                    for (int x = 0; x < sz; x++)
                    {
                        float nx = (x + 0.5f) / sz * 2f - 1f;
                        float ny = (y + 0.5f) / sz * 2f - 1f;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        float a = Mathf.Clamp01(1f - r);
                        a = a * a * (3f - 2f * a);
                        _softGlowTexture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                _softGlowTexture.Apply(false, true);
            }
            if (_turbulenceTexture == null) _turbulenceTexture = _softGlowTexture;

            if (_additiveParticleMat == null)
            {
                if (_cosmicParticleShader != null)
                {
                    _additiveParticleMat = new Material(_cosmicParticleShader) { name = "AAA_ThrusterPlasmaNeedle" };
                    _additiveParticleMat.SetFloat("_Mode", 1f);
                    _additiveParticleMat.SetFloat("_UseTex", 0f);
                    _additiveParticleMat.SetFloat("_CoreBoost", 2.0f);
                    _additiveParticleMat.SetColor("_TintColor", Color.white);
                    _additiveParticleMat.renderQueue = (int)RenderQueue.Transparent + 22;
                }
                else
                {
                    var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                             ?? Shader.Find("Particles/Standard Unlit")
                             ?? Shader.Find("Sprites/Default")
                             ?? Shader.Find("Standard");
                    _additiveParticleMat = new Material(sh);
                    _additiveParticleMat.mainTexture = _softGlowTexture;
                    if (_additiveParticleMat.HasProperty("_BaseMap")) _additiveParticleMat.SetTexture("_BaseMap", _softGlowTexture);
                    if (_additiveParticleMat.HasProperty("_BaseColor")) _additiveParticleMat.SetColor("_BaseColor", Color.white);
                    if (_additiveParticleMat.HasProperty("_Surface")) _additiveParticleMat.SetFloat("_Surface", 1f);
                    if (_additiveParticleMat.HasProperty("_Blend")) _additiveParticleMat.SetFloat("_Blend", 2f);
                    _additiveParticleMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    _additiveParticleMat.SetInt("_DstBlend", (int)BlendMode.One);
                    _additiveParticleMat.SetInt("_ZWrite", 0);
                    _additiveParticleMat.SetOverrideTag("RenderType", "Transparent");
                    _additiveParticleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _additiveParticleMat.EnableKeyword("_BLENDMODE_ADD");
                    _additiveParticleMat.DisableKeyword("_ALPHATEST_ON");
                    _additiveParticleMat.renderQueue = (int)RenderQueue.Transparent + 20;
                }
            }

            if (_emberParticleMat == null)
            {
                if (_cosmicParticleShader != null)
                {
                    _emberParticleMat = new Material(_cosmicParticleShader) { name = "AAA_ThrusterIonEmber" };
                    _emberParticleMat.SetFloat("_Mode", 0f);
                    _emberParticleMat.SetFloat("_UseTex", 0f);
                    _emberParticleMat.SetFloat("_SpikeStrength", 0.45f);
                    _emberParticleMat.SetFloat("_CoreBoost", 2.2f);
                    _emberParticleMat.SetColor("_TintColor", Color.white);
                    _emberParticleMat.renderQueue = (int)RenderQueue.Transparent + 24;
                }
                else
                {
                    _emberParticleMat = _additiveParticleMat;
                }
            }

            if (_smokeParticleMat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Particles/Standard Unlit")
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("Standard");
                _smokeParticleMat = new Material(sh);
                _smokeParticleMat.mainTexture = _softGlowTexture;
                if (_smokeParticleMat.HasProperty("_BaseMap")) _smokeParticleMat.SetTexture("_BaseMap", _softGlowTexture);
                if (_smokeParticleMat.HasProperty("_BaseColor")) _smokeParticleMat.SetColor("_BaseColor", Color.white);
                if (_smokeParticleMat.HasProperty("_Surface")) _smokeParticleMat.SetFloat("_Surface", 1f);
                if (_smokeParticleMat.HasProperty("_Blend")) _smokeParticleMat.SetFloat("_Blend", 0f); // Alpha blend
                _smokeParticleMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                _smokeParticleMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                _smokeParticleMat.SetInt("_ZWrite", 0);
                _smokeParticleMat.SetOverrideTag("RenderType", "Transparent");
                _smokeParticleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _smokeParticleMat.DisableKeyword("_BLENDMODE_ADD");
                _smokeParticleMat.DisableKeyword("_ALPHATEST_ON");
                _smokeParticleMat.renderQueue = (int)RenderQueue.Transparent + 15;
            }
        }

        /// <summary>
        /// Constrói uma malha ogival aerodinâmica (y=0 na boca do propulsor até y=-1 na ponta afilada)
        /// com UVs limpos (u = ângulo circunferencial, v = 0..1 ao longo do jato) para o shader volumétrico.
        /// </summary>
        private static Mesh BuildVolumetricPlumeMesh()
        {
            const int radialSegs = 20;
            const int axialSegs = 12;
            int ringVerts = radialSegs + 1;
            var verts = new Vector3[(axialSegs + 1) * ringVerts];
            var normals = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[axialSegs * radialSegs * 6];

            for (int iy = 0; iy <= axialSegs; iy++)
            {
                float v = iy / (float)axialSegs; // 0 = bocal, 1 = ponta da chama
                float y = -v;
                // Perfil supersônico real: expande levemente logo após o bocal e afunila até a ponta
                float radius = Mathf.Lerp(0.72f, 1.08f, Mathf.Sin(Mathf.Clamp01(v * 3.5f) * Mathf.PI * 0.5f))
                             * Mathf.Pow(1f - v, 0.78f);
                if (iy == axialSegs) radius = 0.02f;

                for (int ix = 0; ix <= radialSegs; ix++)
                {
                    float u = ix / (float)radialSegs;
                    float ang = u * Mathf.PI * 2f;
                    float cx = Mathf.Cos(ang);
                    float cz = Mathf.Sin(ang);
                    int idx = iy * ringVerts + ix;
                    verts[idx] = new Vector3(cx * radius, y, cz * radius);
                    normals[idx] = new Vector3(cx, 0.18f, cz).normalized;
                    uvs[idx] = new Vector2(u, v);
                }
            }

            int ti = 0;
            for (int iy = 0; iy < axialSegs; iy++)
            {
                for (int ix = 0; ix < radialSegs; ix++)
                {
                    int a = iy * ringVerts + ix;
                    int b = a + 1;
                    int c = (iy + 1) * ringVerts + ix;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            var mesh = new Mesh { name = "AAA_SpaceThrusterPlumeMesh" };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildNozzleHaloMesh()
        {
            const int segs = 16;
            var verts = new Vector3[segs + 1];
            var normals = new Vector3[segs + 1];
            var uvs = new Vector2[segs + 1];
            var tris = new int[segs * 3];

            verts[0] = Vector3.zero;
            normals[0] = Vector3.down;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float cx = Mathf.Cos(a);
                float cz = Mathf.Sin(a);
                verts[i + 1] = new Vector3(cx, 0f, cz);
                normals[i + 1] = Vector3.down;
                uvs[i + 1] = new Vector2(0.5f + cx * 0.5f, 0.5f + cz * 0.5f);
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = i + 1;
                tris[i * 3 + 2] = (i + 1) % segs + 1;
            }

            var mesh = new Mesh { name = "AAA_NozzleHaloMesh" };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    internal class HangarShipLiveEntry
    {
        public string ShipId;
        public string ModelId;
        public GameObject RootGo;
        public ShipThrusterVfxRig ThrusterRig;
        public Vfx.HangarIdleJetTurbineController IdleTurbines;
        public GameObject PadBeaconRing;
        public MeshRenderer PadBeaconRenderer;
    }

    /// <summary>
    /// Controlador 60 FPS do Hangar Cyberpunk na superfície de Terra Nova:
    /// - Anima continuamente a escotilha retrátil do telhado (Hangar_HatchLeft / Hangar_HatchRight) abrindo e fechando
    /// - Acende a luz do poço de lançamento e feixe volumétrico enquanto a nave sai voando de dentro do prédio
    /// - Controla até 10 naves simultâneas (crescimento 0.1 -> 0.3 -> 0.7 -> 1.0, arco de voo e pouso vertical SpaceX)
    /// - Atualiza o VFX AAA da turbina de cada nave (pluma dual-core, Mach diamonds, jato de partículas, luz e fumaça no pad)
    /// </summary>
    public class HangarLaunchAndThrusterController : MonoBehaviour
    {
        private Transform _shipsRoot;
        private GameObject _hangarGo;
        private Transform _hatchLeft;
        private Transform _hatchRight;
        private Vector3 _hatchLeftClosedLocalPos;
        private Vector3 _hatchRightClosedLocalPos;
        private Light _shaftLight;
        private GameObject _shaftBeamGo;
        private Light _furnaceLight;
        private Vector3 _hangarWorldOrigin;
        private bool _hasHangarBound;

        private readonly Dictionary<string, HangarShipLiveEntry> _liveShips = new Dictionary<string, HangarShipLiveEntry>();
        private readonly List<Material> _runtimeMaterials = new List<Material>();

        private void OnDestroy()
        {
            ClearAllLiveShips();
            for (int i = 0; i < _runtimeMaterials.Count; i++)
                SafeDestroy(_runtimeMaterials[i]);
            _runtimeMaterials.Clear();
        }

        public void EnsureRoot(Transform parent)
        {
            if (_shipsRoot != null) return;
            var go = new GameObject("HangarLiveShipsRoot");
            go.transform.SetParent(parent, false);
            _shipsRoot = go.transform;
        }

        public void SetVisible(bool visible)
        {
            if (_shipsRoot != null) _shipsRoot.gameObject.SetActive(visible);
        }

        /// <summary>
        /// Vincula o GameObject instanciado do Hangar (`hangar_building`, `_lv2` ou `_lv3`) para animar escotilha e luzes.
        /// </summary>
        public void BindHangarInstance(GameObject hangarGo, Vector3 hangarWorldOrigin)
        {
            _hangarGo = hangarGo;
            _hangarWorldOrigin = hangarWorldOrigin;
            _hasHangarBound = hangarGo != null;
            _hatchLeft = null;
            _hatchRight = null;
            _shaftLight = null;
            _shaftBeamGo = null;
            _furnaceLight = null;

            if (hangarGo == null) return;

            _hatchLeft = FindChildRecursive(hangarGo.transform, "Hangar_HatchLeft");
            _hatchRight = FindChildRecursive(hangarGo.transform, "Hangar_HatchRight");
            if (_hatchLeft != null) _hatchLeftClosedLocalPos = _hatchLeft.localPosition;
            if (_hatchRight != null) _hatchRightClosedLocalPos = _hatchRight.localPosition;

            // Luz interna do poço de lançamento sob a escotilha
            var shaftLightGo = new GameObject("HangarShaftLaunchLight");
            shaftLightGo.transform.SetParent(hangarGo.transform, false);
            shaftLightGo.transform.localPosition = new Vector3(0.48f, 1.35f, -0.18f);
            _shaftLight = shaftLightGo.AddComponent<Light>();
            _shaftLight.type = LightType.Point;
            _shaftLight.color = new Color(0.10f, 0.90f, 1.0f);
            _shaftLight.range = 7.5f;
            _shaftLight.intensity = 0f;

            // Feixe luminoso vertical saindo do poço quando a escotilha abre (AAA SpaceProps)
            _shaftBeamGo = InstantiateSpaceProp("Models/SpaceProps/space_skill_field_emitter", "HangarShaftVolumetricBeam", hangarGo.transform);
            _shaftBeamGo.transform.localPosition = new Vector3(0.48f, 2.2f, -0.18f);
            _shaftBeamGo.transform.localScale = new Vector3(0.75f, 2.60f, 0.65f);
            var beamShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            var beamMat = new Material(beamShader);
            var beamCol = new Color(0.08f, 0.92f, 1.0f, 0.22f);
            if (beamMat.HasProperty("_BaseColor")) beamMat.SetColor("_BaseColor", beamCol);
            if (beamMat.HasProperty("_Color")) beamMat.SetColor("_Color", beamCol);
            if (beamMat.HasProperty("_Surface")) beamMat.SetFloat("_Surface", 1f);
            if (beamMat.HasProperty("_Blend")) beamMat.SetFloat("_Blend", 2f);
            if (beamMat.HasProperty("_SrcBlend")) beamMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (beamMat.HasProperty("_DstBlend")) beamMat.SetInt("_DstBlend", (int)BlendMode.One);
            if (beamMat.HasProperty("_ZWrite")) beamMat.SetInt("_ZWrite", 0);
            beamMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            beamMat.SetOverrideTag("RenderType", "Transparent");
            beamMat.renderQueue = (int)RenderQueue.Transparent + 5;
            _runtimeMaterials.Add(beamMat);
            ApplyMaterialToAllRenderers(_shaftBeamGo, beamMat, castShadows: false, receiveShadows: false);
            _shaftBeamGo.SetActive(false);

            // Luz quente da fornalha/tambor de fundição (pulsa enquanto constrói naves!)
            var furnaceGo = new GameObject("HangarFurnaceGlowLight");
            furnaceGo.transform.SetParent(hangarGo.transform, false);
            furnaceGo.transform.localPosition = new Vector3(-1.45f, 1.05f, 0.05f);
            _furnaceLight = furnaceGo.AddComponent<Light>();
            _furnaceLight.type = LightType.Point;
            _furnaceLight.color = new Color(1.0f, 0.48f, 0.08f);
            _furnaceLight.range = 5.5f;
            _furnaceLight.intensity = 1.2f;
        }

        public void ClearAllLiveShips()
        {
            foreach (var kv in _liveShips)
            {
                if (kv.Value.RootGo != null) SafeDestroy(kv.Value.RootGo);
                if (kv.Value.PadBeaconRing != null) SafeDestroy(kv.Value.PadBeaconRing);
            }
            _liveShips.Clear();
        }

        /// <summary>
        /// Chamado todo frame (60 FPS) durante exploração na superfície para animar escotilha,
        /// saída de naves, crescimento 0.1->1.0, pouso vertical SpaceX e VFX das turbinas.
        /// </summary>
        public void ClearHangarBinding()
        {
            _hasHangarBound = false;
            _hangarGo = null;
        }

        public void UpdateLive(GameSession session, PlanetSurfaceRenderer surface, float dt)
        {
            if (session == null || surface == null || _shipsRoot == null) return;
            bool hasBuiltHangar = _hasHangarBound && _hangarGo != null;
            bool onHomeBase = session.CurrentMode != GameModeState.PvPArena
                              && session.ActivePlanet != null
                              && session.IsActivePlanetConquered
                              && hasBuiltHangar;
            SetVisible(onHomeBase);
            if (!onHomeBase) return;

            var grid = session.ActiveCombatOrSurfaceGrid;
            float timeNow = Time.time;

            // 1. Animação contínua da Escotilha do Telhado + Poço de Lançamento + Fornalha
            float maxHatchOpen = 0f;
            foreach (var s in session.Hangar.CombatShips)
            {
                if (!s.IsDestroyed && s.HatchOpenAmount > maxHatchOpen)
                    maxHatchOpen = s.HatchOpenAmount;
            }

            if (_hasHangarBound && _hangarGo != null)
            {
                float slide = 0.48f * maxHatchOpen;
                if (_hatchLeft != null)
                    _hatchLeft.localPosition = _hatchLeftClosedLocalPos + new Vector3(-slide, 0f, 0f);
                if (_hatchRight != null)
                    _hatchRight.localPosition = _hatchRightClosedLocalPos + new Vector3(slide, 0f, 0f);

                if (_shaftLight != null)
                {
                    _shaftLight.intensity = maxHatchOpen * (3.6f + Mathf.Sin(timeNow * 14f) * 0.45f);
                }
                if (_shaftBeamGo != null)
                {
                    _shaftBeamGo.SetActive(maxHatchOpen > 0.04f);
                    if (maxHatchOpen > 0.04f)
                    {
                        float bw = 0.78f * maxHatchOpen;
                        _shaftBeamGo.transform.localScale = new Vector3(bw, 2.60f, bw * 0.85f);
                    }
                }
                if (_furnaceLight != null)
                {
                    bool building = session.Hangar.ProductionQueue.Count > 0;
                    float baseGlow = building ? 2.6f : 1.0f;
                    float pulse = building ? Mathf.Sin(timeNow * 9.5f) * 0.85f : Mathf.Sin(timeNow * 2.4f) * 0.2f;
                    _furnaceLight.intensity = Mathf.Max(0.4f, baseGlow + pulse);
                }
            }

            // 2. Origem do Poço da Escotilha no Mundo
            Vector3 hatchWorldOrigin = _hasHangarBound && _hangarGo != null
                ? _hangarGo.transform.TransformPoint(new Vector3(0.48f, 0.35f, -0.18f))
                : PlanetSurfaceRenderer.TileToWorldPos(0, 8, surface.GetWorldSurfaceY(grid, 0, 8));

            // 3. Sincronizar e animar até 10 naves nos 10 pads (2x5)
            var activeIds = new HashSet<string>();
            int fallbackIndex = 0;

            foreach (var ship in session.Hangar.CombatShips)
            {
                if (ship.IsDestroyed) continue;
                int slot = (ship.PadSlotIndex >= 0 && ship.PadSlotIndex < HangarFleetManager.MaxShipCapacity)
                    ? ship.PadSlotIndex
                    : (fallbackIndex % HangarFleetManager.MaxShipCapacity);
                fallbackIndex++;
                if (activeIds.Count >= HangarFleetManager.MaxShipCapacity) break;

                activeIds.Add(ship.ShipId);

                if (!_liveShips.TryGetValue(ship.ShipId, out var entry) || entry.RootGo == null || entry.ModelId != ship.VisualModelId)
                {
                    if (entry != null)
                    {
                        if (entry.RootGo != null) SafeDestroy(entry.RootGo);
                        if (entry.PadBeaconRing != null) SafeDestroy(entry.PadBeaconRing);
                    }
                    entry = SpawnLiveShipEntry(ship);
                    _liveShips[ship.ShipId] = entry;
                }

                // Coordenada do Pad SpaceX (2 fileiras x 5 colunas no pátio em frente ao Hangar)
                Vector3 padWorldPos = ComputePadWorldPosition(slot, grid, surface);

                // Posição atual ao longo da saída pela escotilha -> arco aéreo -> descida vertical SpaceX
                float horizT = ship.PadTransitionProgress;
                Vector3 pos = Vector3.Lerp(
                    new Vector3(hatchWorldOrigin.x, padWorldPos.y, hatchWorldOrigin.z),
                    padWorldPos,
                    horizT);
                pos.y = padWorldPos.y + ship.LandingAltitudeY;

                // Micro-estabilização gimbal realista durante a retro-queima SpaceX
                float gimbalTiltX = 0f;
                float gimbalTiltZ = 0f;
                if (ship.LaunchStage == HangarShipLaunchStage.CruisingToPad)
                {
                    Vector3 dir = (padWorldPos - hatchWorldOrigin);
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.01f)
                    {
                        float arcTilt = Mathf.Sin(horizT * Mathf.PI) * 18f;
                        gimbalTiltX = arcTilt;
                    }
                }
                else if (ship.LaunchStage == HangarShipLaunchStage.VerticalSpaceXLanding)
                {
                    float settle = Mathf.Clamp01(ship.LandingAltitudeY / 4.25f);
                    gimbalTiltX = Mathf.Sin(timeNow * 16f + slot) * 2.4f * settle;
                    gimbalTiltZ = Mathf.Cos(timeNow * 13f + slot * 1.7f) * 2.4f * settle;
                }

                entry.RootGo.transform.position = pos;
                // Nariz apontado para cima (pouso vertical estilo foguete SpaceX) + inclinação dinâmica de voo/gimbal
                entry.RootGo.transform.rotation = Quaternion.Euler(gimbalTiltX, 0f, gimbalTiltZ);

                float roleBaseScale = ship.RequiredPadSquares >= 3 ? 0.50f : 0.38f;
                float sc = ship.CurrentVisualScale * roleBaseScale;
                entry.RootGo.transform.localScale = Vector3.one * sc;

                // Atualiza o VFX AAA da turbina (pluma, anéis Mach, jato, luz dinâmica e anel de fumaça no pad!)
                if (entry.ThrusterRig != null)
                {
                    entry.ThrusterRig.ApplyState(
                        ship.ThrusterThrottle,
                        ship.GroundWashIntensity,
                        padWorldPos,
                        timeNow);
                }

                // Enquanto estacionada no pad, mantém turbinas em marcha lenta (idle); reduz suavemente ao decolar/pousar
                if (entry.IdleTurbines != null)
                {
                    float idleFade = 1.0f - Mathf.Clamp01((ship.ThrusterThrottle - 0.12f) / 0.35f);
                    entry.IdleTurbines.SetIdleIntensityMultiplier(idleFade);
                }

                // Atualiza anel luminoso indicador do pad (space_starmap_warp_ring já é horizontal Y-up!)
                if (entry.PadBeaconRing != null)
                {
                    entry.PadBeaconRing.transform.position = padWorldPos + new Vector3(0f, 0.04f, 0f);
                    float pulse = ship.IsLaunchingFromHatch
                        ? 1.0f + Mathf.Sin(timeNow * 10f) * 0.14f
                        : 0.92f;
                    float ringSize = (ship.RequiredPadSquares >= 3 ? 0.92f : 0.68f) * pulse;
                    entry.PadBeaconRing.transform.localScale = new Vector3(ringSize, 0.35f, ringSize);
                }
            }

            // Remover naves destruídas ou removidas da frota
            var toRemove = new List<string>();
            foreach (var kv in _liveShips)
            {
                if (!activeIds.Contains(kv.Key)) toRemove.Add(kv.Key);
            }
            foreach (var id in toRemove)
            {
                if (_liveShips.TryGetValue(id, out var dead))
                {
                    if (dead.RootGo != null) SafeDestroy(dead.RootGo);
                    if (dead.PadBeaconRing != null) SafeDestroy(dead.PadBeaconRing);
                }
                _liveShips.Remove(id);
            }
        }

        private Vector3 ComputePadWorldPosition(int slot, WorldGrid3D grid, PlanetSurfaceRenderer surface)
        {
            int row = slot / 5; // 0 ou 1
            int col = slot % 5; // 0..4

            if (_hasHangarBound && _hangarGo != null)
            {
                // Coordenadas alinhadas com os 10 pads (2x5) do modelo 3D hangar_building*.fbx!
                float lx = -1.20f + col * 0.76f;
                float lz = 1.35f + row * 0.68f;
                Vector3 wp = _hangarGo.transform.TransformPoint(new Vector3(lx, 0.25f, lz));
                return wp;
            }

            int tx = -2 + col;
            int tz = 5 + row;
            float gy = surface.GetWorldSurfaceY(grid, tx, tz);
            return PlanetSurfaceRenderer.TileToWorldPos(tx, tz, gy + 0.05f);
        }

        private HangarShipLiveEntry SpawnLiveShipEntry(HangarShipInstance ship)
        {
            var root = new GameObject($"HangarLiveShip_{ship.ShipId}");
            root.transform.SetParent(_shipsRoot, false);

            var resolvedShip = PlayableShipVisualHelper.ResolveLegacyFleetVisualShip(ship.VisualModelId, ship.Role);
            float padRadius = ship.Role == CombatShipRole.TankBomber ? 1.05f : 0.86f;
            var model = PlayableShipVisualHelper.InstantiateFittedShip(
                resolvedShip,
                root.transform,
                targetRadius: padRadius,
                lockedHologram: false,
                disableShadows: false);
            Vfx.HangarIdleJetTurbineController idleTurbines = null;
            if (model != null)
            {
                model.name = "ShipModel";
                model.transform.localPosition = new Vector3(0f, 1.35f, 0f);
                // InstantiateFittedShip entrega nariz em +Z e bocais em -Z; rotacionar -90 em X posiciona em decolagem vertical (+Y nariz, -Y bocais)!
                model.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                StripCollidersRecursive(model);
                idleTurbines = Vfx.HangarIdleJetTurbineController.AttachToFittedShip(
                    model,
                    resolvedShip,
                    targetRadius: padRadius,
                    hologramDim: false,
                    includePointLight: false,
                    includeParticles: true,
                    globalIntensity: 0.90f);
            }
            else
            {
                var body = InstantiateSpaceProp("Models/SpaceProps/space_hangar_thruster_nozzle", "ShipFallbackModel", root.transform);
                body.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            }

            // Bocal vetorial AAA acima do jato de turbina
            var nozzlePrefab = Resources.Load<GameObject>("Models/SpaceProps/space_hangar_thruster_nozzle");
            if (nozzlePrefab != null)
            {
                var nozzleCollar = Instantiate(nozzlePrefab, root.transform);
                nozzleCollar.name = "ThrusterNozzleBell";
                nozzleCollar.transform.localPosition = new Vector3(0f, 0.14f, 0f);
                nozzleCollar.transform.localRotation = Quaternion.identity;
                nozzleCollar.transform.localScale = Vector3.one * (ship.Role == CombatShipRole.TankBomber ? 0.42f : 0.34f);
                StripCollidersRecursive(nozzleCollar);
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(nozzleCollar, "space_hangar_thruster_nozzle");
            }

            // Anexa o VFX AAA de turbina exatamente na base/bocal da nave apontando para baixo (-Y)
            float rigScale = ship.Role == CombatShipRole.TankBomber ? 1.25f : 1.0f;
            var rig = ShipThrusterVfxRig.AttachTo(
                root.transform,
                ship.Role,
                localNozzleOffset: new Vector3(0f, 0.12f, 0f),
                localExhaustDirection: Vector3.down,
                scale: rigScale,
                enableGroundWash: true);

            // Anel indicador luminoso no pad do pátio (space_starmap_warp_ring já é plano horizontal Y-up!)
            var ring = InstantiateSpaceProp("Models/SpaceProps/space_starmap_warp_ring", $"PadBeacon_{ship.ShipId}", _shipsRoot);
            ring.transform.rotation = Quaternion.identity;
            var idCol = ShipThrusterVfxRig.GetRoleIdentityColor(ship.Role);
            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            var rMat = new Material(sh);
            if (rMat.HasProperty("_BaseColor")) rMat.SetColor("_BaseColor", new Color(idCol.r, idCol.g, idCol.b, 0.42f));
            if (rMat.HasProperty("_Color")) rMat.SetColor("_Color", new Color(idCol.r, idCol.g, idCol.b, 0.42f));
            if (rMat.HasProperty("_Surface")) rMat.SetFloat("_Surface", 1f);
            if (rMat.HasProperty("_Blend")) rMat.SetFloat("_Blend", 2f);
            if (rMat.HasProperty("_SrcBlend")) rMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (rMat.HasProperty("_DstBlend")) rMat.SetInt("_DstBlend", (int)BlendMode.One);
            if (rMat.HasProperty("_ZWrite")) rMat.SetInt("_ZWrite", 0);
            rMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            rMat.SetOverrideTag("RenderType", "Transparent");
            rMat.renderQueue = (int)RenderQueue.Transparent + 2;
            _runtimeMaterials.Add(rMat);
            var mr = ApplyMaterialToAllRenderers(ring, rMat, castShadows: false, receiveShadows: false);

            return new HangarShipLiveEntry
            {
                ShipId = ship.ShipId,
                ModelId = ship.VisualModelId,
                RootGo = root,
                ThrusterRig = rig,
                IdleTurbines = idleTurbines,
                PadBeaconRing = ring,
                PadBeaconRenderer = mr
            };
        }

        private static GameObject InstantiateSpaceProp(string resourcePath, string objName, Transform parent)
        {
            var prefab = Resources.Load<GameObject>(resourcePath)
                ?? Resources.Load<GameObject>("Models/SpaceProps/space_starmap_node");
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, parent);
                go.name = objName;
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                StripCollidersRecursive(go);
            }
            else
            {
                go = new GameObject(objName);
                go.transform.SetParent(parent, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = SpaceFlightWorld3DController.BuildSmoothStarSphereMesh("HangarLaunchFallbackMesh", 12, 8);
                go.AddComponent<MeshRenderer>();
            }
            return go;
        }

        private static void StripCollidersRecursive(GameObject root)
        {
            if (root == null) return;
            var cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
                if (cols[i] != null) SafeDestroy(cols[i]);
        }

        private static MeshRenderer ApplyMaterialToAllRenderers(GameObject root, Material mat, bool castShadows, bool receiveShadows)
        {
            MeshRenderer first = null;
            if (root == null || mat == null) return null;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                int count = r.sharedMaterials != null && r.sharedMaterials.Length > 0 ? r.sharedMaterials.Length : 1;
                var mats = new Material[count];
                for (int m = 0; m < count; m++) mats[m] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = receiveShadows;
                if (first == null && r is MeshRenderer mr) first = mr;
            }
            return first;
        }

        private static Transform FindChildRecursive(Transform root, string exactName)
        {
            if (root == null) return null;
            if (root.name == exactName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildRecursive(root.GetChild(i), exactName);
                if (found != null) return found;
            }
            return null;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
