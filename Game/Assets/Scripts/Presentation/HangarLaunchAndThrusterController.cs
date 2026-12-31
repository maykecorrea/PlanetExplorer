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
    /// Rig reutilizavel de VFX AAA de Turbina Espacial Volumetrica:
    /// - Malha De Laval 24x16 convergente-divergente procedural (zero capsulas primitivas) com shader URP VFX_SpaceThrusterPlume
    /// - Texturas seamless 512x512 NextGen (noise_pack_a, noise_pack_b flow, radial_gradients) com ACES soft-cap
    /// - Iris metalica escura recuada (VFX_HangarJetTurbineIdle LayerMode=0, alpha blend q=3014) para profundidade real no bocal
    /// - Halo sutil contido dentro do labio do bocal (zero starburst 4 pontas, alpha <= 0.72)
    /// - Aneis de choque Mach em discos quad limpos (VFX_SpaceCosmicParticle Mode=3) com rampa suave e pulso harmonico
    /// - ParticleSystems de ions e micro-faiscas sincronizados com a paleta da nave + Ground Wash opcional + PointLight calibrada
    /// </summary>
    public class ShipThrusterVfxRig : MonoBehaviour
    {
        private static Texture2D _softGlowTexture;
        private static Texture2D _turbulenceTexture;
        private static Texture2D _flowPackTexture;
        private static Texture2D _radialGradientTexture;
        private static bool _hasRealNoisePack;
        private static Shader _thrusterPlumeShader;
        private static Shader _cosmicParticleShader;
        private static Shader _turbineIrisShader;
        private static Mesh _sharedPlumeMesh;
        private static Mesh _sharedNozzleGlowMesh;
        private static Mesh _sharedIrisDiscMesh;
        private static Mesh _sharedMachDiscMesh;
        private static Material _additiveParticleMat;
        private static Material _emberParticleMat;
        private static Material _smokeParticleMat;

        private Transform _plumeRoot;
        private Transform _turbineIris;
        private Transform _innerCoreCone;
        private Transform _outerPlumeCone;
        private Transform _nozzleHalo;
        private Transform _machRing1;
        private Transform _machRing2;
        private MeshRenderer _irisRenderer;
        private MeshRenderer _innerRenderer;
        private MeshRenderer _outerRenderer;
        private MeshRenderer _nozzleHaloRenderer;
        private MeshRenderer _mach1Renderer;
        private MeshRenderer _mach2Renderer;
        private Material _turbineIrisMat;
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

        private Color _identityColor = new Color(0.05f, 0.90f, 1.00f);
        private Color _overdriveColor = new Color(1.00f, 0.68f, 0.16f);
        private Color _coreHdr = new Color(0.95f, 2.00f, 2.25f, 1f);
        private Color _outerHdr = new Color(0.10f, 1.32f, 1.60f, 1f);
        private Color _wakeHdr = new Color(0.04f, 0.42f, 1.15f, 1f);
        private Color _machHdr = new Color(0.75f, 1.85f, 2.15f, 1f);
        private float _flickerSeed;
        private float _baseScale = 1.0f;

        public static Color GetRoleIdentityColor(CombatShipRole role)
        {
            switch (role)
            {
                case CombatShipRole.InfantryFighter:
                    return new Color(0.05f, 0.90f, 1.00f); // Ciano Eletrico
                case CombatShipRole.TankBomber:
                    return new Color(1.00f, 0.48f, 0.06f); // Laranja / Ambar Igneo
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
            ComputePaletteFromIdentity(identityColor, out var coreHdr, out var outerHdr, out var wakeHdr, out var machHdr);
            return AttachToWithPalette(
                parent, identityColor, coreHdr, outerHdr, wakeHdr, machHdr, overdriveColor,
                localNozzleOffset, localExhaustDirection, scale, enableGroundWash);
        }

        public static ShipThrusterVfxRig AttachToWithPalette(
            Transform parent,
            Color identityColor,
            Color coreHdr,
            Color outerHdr,
            Color wakeHdr,
            Color machHdr,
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
            rig._coreHdr = ClampHdrPeak(coreHdr, 2.55f);
            rig._outerHdr = ClampHdrPeak(outerHdr, 1.75f);
            rig._wakeHdr = ClampHdrPeak(wakeHdr, 1.35f);
            rig._machHdr = ClampHdrPeak(machHdr, 2.25f);
            rig.Initialize(identityColor, scale, enableGroundWash);
            return rig;
        }

        public void SetExhaustColors(
            Color coreHdr,
            Color outerHdr,
            Color wakeHdr,
            Color machHdr,
            Color overdriveColor,
            Color? identityColor = null)
        {
            if (identityColor.HasValue)
            {
                _identityColor = identityColor.Value;
            }
            _coreHdr = ClampHdrPeak(coreHdr, 2.55f);
            _outerHdr = ClampHdrPeak(outerHdr, 1.75f);
            _wakeHdr = ClampHdrPeak(wakeHdr, 1.35f);
            _machHdr = ClampHdrPeak(machHdr, 2.25f);
            _overdriveColor = overdriveColor;
            PushPaletteToMaterials();
        }

        private void Initialize(Color identityColor, float scale, bool enableGroundWash)
        {
            _identityColor = identityColor;
            _baseScale = Mathf.Max(0.25f, scale);
            _flickerSeed = UnityEngine.Random.Range(0f, 100f);
            EnsureSharedResources();

            _plumeRoot = new GameObject("PlumeRoot").transform;
            _plumeRoot.SetParent(transform, false);

            // 0. Iris metalica escura recuada dentro do bocal (alpha blend q=3014, orientada para -Y)
            _turbineIris = CreateTurbineIris("TurbineIrisDisc", _plumeRoot, out _irisRenderer, out _turbineIrisMat);

            // 1. Halo interno suave recuado dentro do labio (zero starburst, alpha <= 0.72, q=3016)
            _nozzleHalo = CreateNozzleHalo("NozzleGlowHalo", _plumeRoot, _identityColor, out _nozzleHaloRenderer, out _nozzleHaloMat);

            // 2. Cone volumetrico interno focado (nucleo plasma com diamantes de Mach, q=3018)
            _innerCoreCone = CreateVolumetricPlumeMesh("InnerCore", _plumeRoot,
                coreHdr: _coreHdr,
                outerHdr: ClampHdrPeak(Color.Lerp(_outerHdr, _coreHdr, 0.38f), 1.75f),
                boostHdr: ClampHdrPeak(Color.Lerp(_overdriveColor, Color.white, 0.25f) * 1.90f, 2.25f),
                fresnel: 1.65f, machCount: 4.0f, scrollSpeed: 7.8f, alpha: 0.86f,
                renderQueue: (int)RenderQueue.Transparent + 18,
                depthFadeDist: 0.38f, heatHaze: 0.006f,
                out _innerRenderer, out _innerMat);

            // 3. Envelope externo turbulento de plasma com Fresnel suave (q=3019)
            _outerPlumeCone = CreateVolumetricPlumeMesh("OuterPlume", _plumeRoot,
                coreHdr: ClampHdrPeak(Color.Lerp(_outerHdr, _coreHdr, 0.25f), 2.10f),
                outerHdr: _outerHdr,
                boostHdr: ClampHdrPeak(_overdriveColor * 1.65f, 1.75f),
                fresnel: 2.25f, machCount: 3.5f, scrollSpeed: 5.8f, alpha: 0.58f,
                renderQueue: (int)RenderQueue.Transparent + 19,
                depthFadeDist: 0.45f, heatHaze: 0.009f,
                out _outerRenderer, out _outerMat);

            // 4. Aneis de choque Mach em discos quad limpos (Mode=3, q=3021)
            _machRing1 = CreateMachRing("MachRing1", _plumeRoot, _machHdr, out _mach1Renderer, out _mach1Mat);
            _machRing2 = CreateMachRing("MachRing2", _plumeRoot, Color.Lerp(_machHdr, Color.white, 0.25f), out _mach2Renderer, out _mach2Mat);

            // 5. Luz dinamica calibrada da turbina (0.8..3.2, sem estourar cena com multiplas naves/bocais)
            var lightGo = new GameObject("ThrusterPointLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, -0.35f * _baseScale, 0f);
            _thrusterLight = lightGo.AddComponent<Light>();
            _thrusterLight.type = LightType.Point;
            _thrusterLight.color = Color.Lerp(_identityColor, Color.white, 0.20f);
            _thrusterLight.range = 6.5f * _baseScale;
            _thrusterLight.intensity = 0f;
            _thrusterLight.shadows = LightShadows.None;

            // 6. ParticleSystem de jato de plasma ionico (agulhas afiadas, sincronizado com paleta)
            _exhaustPs = CreateExhaustParticleSystem();
            // 6b. Enxame secundario de micro-faiscas redondas da esteira
            _emberPs = CreateIonEmberParticleSystem();

            // 7. ParticleSystem de Ground Wash (anel 360 de vapor no pad durante pouso vertical)
            if (enableGroundWash)
            {
                _groundWashPs = CreateGroundWashParticleSystem();
                _groundWashTransform = _groundWashPs.transform;
            }

            PushPaletteToMaterials();
            ApplyState(0f, 0f, transform.position, Time.time, 0f);
        }

        private void PushPaletteToMaterials()
        {
            Color idNorm = NormalizeColor(_identityColor);
            Color odNorm = NormalizeColor(_overdriveColor);

            Color boostCore = ClampHdrPeak(Color.Lerp(odNorm, Color.white, 0.40f) * 2.15f, 2.45f);
            Color boostOuter = ClampHdrPeak(odNorm * 1.65f, 1.75f);
            Color boostWake = ClampHdrPeak(odNorm * 1.05f, 1.45f);
            Color fuelCol = ClampHdrPeak(_wakeHdr, 1.35f);

            if (_innerMat != null)
            {
                ApplyPlumePalette(_innerMat,
                    _coreHdr,
                    ClampHdrPeak(Color.Lerp(_outerHdr, _coreHdr, 0.38f), 1.75f),
                    ClampHdrPeak(Color.Lerp(odNorm, Color.white, 0.25f) * 1.90f, 2.25f),
                    boostCore,
                    boostWake,
                    fuelCol,
                    _machHdr);
            }

            if (_outerMat != null)
            {
                ApplyPlumePalette(_outerMat,
                    ClampHdrPeak(Color.Lerp(_outerHdr, _coreHdr, 0.25f), 2.10f),
                    _outerHdr,
                    boostOuter,
                    ClampHdrPeak(Color.Lerp(odNorm, Color.white, 0.22f) * 1.95f, 2.15f),
                    ClampHdrPeak(odNorm * 0.90f, 1.30f),
                    fuelCol,
                    ClampHdrPeak(_machHdr, 2.00f));
            }

            if (_turbineIrisMat != null)
            {
                if (_turbineIrisMat.HasProperty("_CoreColor")) _turbineIrisMat.SetColor("_CoreColor", ClampHdrPeak(_coreHdr * 0.65f, 1.55f));
                if (_turbineIrisMat.HasProperty("_OuterColor")) _turbineIrisMat.SetColor("_OuterColor", ClampHdrPeak(_outerHdr * 0.65f, 1.25f));
                if (_turbineIrisMat.HasProperty("_WakeColor")) _turbineIrisMat.SetColor("_WakeColor", ClampHdrPeak(_wakeHdr * 0.55f, 0.90f));
                if (_turbineIrisMat.HasProperty("_MachColor")) _turbineIrisMat.SetColor("_MachColor", ClampHdrPeak(_machHdr * 0.68f, 1.40f));
            }

            if (_exhaustPs != null)
            {
                var colOverLife = _exhaustPs.colorOverLifetime;
                var grad = new Gradient();
                grad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(Color.Lerp(idNorm, Color.white, 0.65f), 0f),
                        new GradientColorKey(idNorm, 0.30f),
                        new GradientColorKey(ClampHdrPeak(_wakeHdr, 1.0f), 0.78f),
                        new GradientColorKey(ClampHdrPeak(_wakeHdr * 0.65f, 0.75f), 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.85f, 0f),
                        new GradientAlphaKey(0.62f, 0.38f),
                        new GradientAlphaKey(0f, 1f)
                    });
                colOverLife.color = grad;
            }

            if (_emberPs != null)
            {
                var colOverLife = _emberPs.colorOverLifetime;
                var grad = new Gradient();
                grad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(Color.Lerp(idNorm, Color.white, 0.55f), 0f),
                        new GradientColorKey(idNorm, 0.45f),
                        new GradientColorKey(ClampHdrPeak(_wakeHdr, 1.0f), 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.76f, 0f),
                        new GradientAlphaKey(0.38f, 0.55f),
                        new GradientAlphaKey(0f, 1f)
                    });
                colOverLife.color = grad;
            }

            if (_thrusterLight != null)
            {
                _thrusterLight.color = Color.Lerp(idNorm, Color.white, 0.18f);
            }
        }

        private static void ApplyPlumePalette(
            Material mat,
            Color coreHdr,
            Color outerHdr,
            Color boostHdr,
            Color boostCoreHdr,
            Color boostWakeHdr,
            Color fuelHdr,
            Color machHdr)
        {
            if (mat.HasProperty("_CoreColor")) mat.SetColor("_CoreColor", coreHdr);
            if (mat.HasProperty("_OuterColor")) mat.SetColor("_OuterColor", outerHdr);
            if (mat.HasProperty("_BoostColor")) mat.SetColor("_BoostColor", boostHdr);
            if (mat.HasProperty("_BoostCoreColor")) mat.SetColor("_BoostCoreColor", boostCoreHdr);
            if (mat.HasProperty("_BoostWakeColor")) mat.SetColor("_BoostWakeColor", boostWakeHdr);
            if (mat.HasProperty("_FuelColor")) mat.SetColor("_FuelColor", fuelHdr);
            if (mat.HasProperty("_MachColor")) mat.SetColor("_MachColor", machHdr);
        }

        public void ApplyState(float throttle, float groundWashIntensity, Vector3 padGroundWorldPos, float timeNow)
        {
            ApplyState(throttle, groundWashIntensity, padGroundWorldPos, timeNow, throttle > 1.05f ? Mathf.Clamp01((throttle - 1.0f) * 2.0f) : 0f);
        }

        public void ApplyState(float throttle, float groundWashIntensity, Vector3 padGroundWorldPos, float timeNow, float boostBlend)
        {
            float t = Mathf.Clamp(throttle, 0f, 1.65f);
            float b = Mathf.Clamp01(boostBlend);
            bool active = t > 0.02f;

            float flicker = 1.0f
                + Mathf.Sin((timeNow + _flickerSeed) * (22.0f + b * 12.0f)) * (0.045f + b * 0.025f)
                + Mathf.Sin((timeNow + _flickerSeed) * (41.0f + b * 18.0f)) * (0.025f + b * 0.015f);

            Color idNorm = NormalizeColor(_identityColor);
            Color odNorm = NormalizeColor(_overdriveColor);
            Color liveColor = Color.Lerp(idNorm, odNorm, b);
            Color machBase = ClampHdrPeak(_machHdr, 1.45f);
            Color machBoost = ClampHdrPeak(Color.Lerp(odNorm, Color.white, 0.28f) * 1.35f, 1.45f);
            Color machLive = Color.Lerp(machBase, machBoost, b);

            if (_plumeRoot != null)
            {
                _plumeRoot.gameObject.SetActive(active);
                if (active)
                {
                    float len = (0.72f + t * 1.48f + b * 1.55f) * (0.94f + 0.06f * flicker) * _baseScale;
                    float rad = (0.17f + Mathf.Min(t, 1.35f) * 0.095f + b * 0.045f) * _baseScale;

                    // Iris metalica escura recuada no fundo do bocal (+Y local = dentro do sino)
                    if (_turbineIris != null)
                    {
                        float irisRad = rad * 0.90f;
                        _turbineIris.localPosition = new Vector3(0f, 0.05f * _baseScale, 0f);
                        _turbineIris.localScale = new Vector3(irisRad, irisRad, 1f);
                        if (_turbineIrisMat != null && _turbineIrisMat.HasProperty("_IdleIntensity"))
                        {
                            _turbineIrisMat.SetFloat("_IdleIntensity", Mathf.Clamp(0.28f + t * 0.45f + b * 0.28f, 0.25f, 1.15f));
                        }
                    }

                    // Pluma De Laval: base 0.78*scale contida dentro do labio do bocal
                    _innerCoreCone.localPosition = Vector3.zero;
                    _innerCoreCone.localScale = new Vector3(rad * 0.56f, len * 0.86f, rad * 0.56f);

                    _outerPlumeCone.localPosition = Vector3.zero;
                    _outerPlumeCone.localScale = new Vector3(rad * 1.06f, len * 1.24f, rad * 1.06f);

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

                    // Halo discreto e recuado dentro da garganta do bocal (alpha <= 0.72, sem multiplicar > 1.0)
                    if (_nozzleHalo != null)
                    {
                        float haloMul = Mathf.Clamp(0.78f + b * 0.14f + (flicker - 1f) * 0.25f, 0.78f, 0.94f);
                        float haloRad = rad * haloMul;
                        _nozzleHalo.localPosition = new Vector3(0f, 0.02f * _baseScale, 0f);
                        _nozzleHalo.localScale = new Vector3(haloRad, 1f, haloRad);
                        if (_nozzleHaloMat != null)
                        {
                            float haloAlpha = Mathf.Clamp(0.38f + t * 0.16f + b * 0.12f, 0f, 0.72f);
                            Color nc = new Color(
                                Mathf.Clamp(machLive.r, 0f, 1.35f),
                                Mathf.Clamp(machLive.g, 0f, 1.35f),
                                Mathf.Clamp(machLive.b, 0f, 1.35f),
                                haloAlpha);
                            if (_nozzleHaloMat.HasProperty("_TintColor")) _nozzleHaloMat.SetColor("_TintColor", nc);
                            else if (_nozzleHaloMat.HasProperty("_BaseColor")) _nozzleHaloMat.SetColor("_BaseColor", nc);
                        }
                    }

                    // Rampa suave dos aneis de choque Mach (sem pop brusco em t > 0.48)
                    float machFade = Mathf.Max(Mathf.Clamp01((t - 0.12f) / 0.55f), Mathf.Clamp01(b * 1.4f));
                    bool showMach = machFade > 0.01f;
                    _machRing1.gameObject.SetActive(showMach);
                    _machRing2.gameObject.SetActive(showMach);
                    if (showMach)
                    {
                        float pulse1 = 0.94f + Mathf.Sin((timeNow + _flickerSeed) * (12.0f + b * 4.5f)) * (0.06f + b * 0.03f);
                        float pulse2 = 0.94f + Mathf.Sin((timeNow + _flickerSeed) * (15.0f + b * 3.0f) + 1.8f) * (0.05f + b * 0.03f);
                        _machRing1.localPosition = new Vector3(0f, -len * 0.24f, 0f);
                        _machRing1.localScale = new Vector3(rad * (0.90f + b * 0.18f) * pulse1, 1f, rad * (0.90f + b * 0.18f) * pulse1);
                        _machRing2.localPosition = new Vector3(0f, -len * 0.48f, 0f);
                        _machRing2.localScale = new Vector3(rad * (0.64f + b * 0.16f) * pulse2, 1f, rad * (0.64f + b * 0.16f) * pulse2);
                        UpdateMachColor(_mach1Mat, machLive, 0.58f * machFade);
                        UpdateMachColor(_mach2Mat, Color.Lerp(machLive, Color.white, 0.26f), 0.46f * machFade);
                    }
                }
            }

            if (_thrusterLight != null)
            {
                _thrusterLight.enabled = active;
                _thrusterLight.color = Color.Lerp(liveColor, Color.white, 0.16f);
                _thrusterLight.range = (6.5f + b * 3.0f) * _baseScale;
                float lightRamp = Mathf.Clamp01(t / 0.25f);
                float baseInt = Mathf.Lerp(0.8f, 3.2f, Mathf.Clamp01((t + b * 0.75f) / 2.4f));
                _thrusterLight.intensity = active ? Mathf.Clamp(baseInt * lightRamp * flicker, 0f, 3.2f) : 0f;
            }

            if (_exhaustPs != null)
            {
                var em = _exhaustPs.emission;
                em.rateOverTime = active ? Mathf.Lerp(22f, 115f, Mathf.Clamp01((t + b * 0.75f) / 1.85f)) : 0f;
                var main = _exhaustPs.main;
                main.startSpeed = (5.8f + t * 8.6f + b * 10.5f) * _baseScale;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    Color.Lerp(liveColor, Color.white, 0.52f),
                    Color.Lerp(liveColor, ClampHdrPeak(_wakeHdr, 1.0f), 0.40f));
                if (active && !_exhaustPs.isPlaying) _exhaustPs.Play();
            }

            if (_emberPs != null)
            {
                var em = _emberPs.emission;
                em.rateOverTime = active ? Mathf.Lerp(8f, 48f, Mathf.Clamp01((t + b * 0.8f) / 1.85f)) : 0f;
                var main = _emberPs.main;
                main.startSpeed = (2.6f + t * 4.8f + b * 7.2f) * _baseScale;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    Color.Lerp(liveColor, Color.white, 0.58f),
                    Color.Lerp(liveColor, ClampHdrPeak(_wakeHdr, 1.0f), 0.50f));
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

        private static void UpdateMachColor(Material mat, Color col, float alpha)
        {
            if (mat == null) return;
            float clampedAlpha = Mathf.Clamp(alpha, 0f, 0.62f);
            Color c = new Color(
                Mathf.Clamp(col.r, 0f, 1.45f),
                Mathf.Clamp(col.g, 0f, 1.45f),
                Mathf.Clamp(col.b, 0f, 1.45f),
                clampedAlpha);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", c);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        }

        private void OnDestroy()
        {
            DestroyRuntimeMaterial(ref _turbineIrisMat);
            DestroyRuntimeMaterial(ref _innerMat);
            DestroyRuntimeMaterial(ref _outerMat);
            DestroyRuntimeMaterial(ref _nozzleHaloMat);
            DestroyRuntimeMaterial(ref _mach1Mat);
            DestroyRuntimeMaterial(ref _mach2Mat);
            // Nunca destruir texturas estaticas vindas de Resources.Load!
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

        private static Color NormalizeColor(Color c)
        {
            float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (peak <= 0.001f) return new Color(0.20f, 0.85f, 1.00f, 1f);
            if (peak > 1.0f) return new Color(c.r / peak, c.g / peak, c.b / peak, 1f);
            return new Color(Mathf.Max(0f, c.r), Mathf.Max(0f, c.g), Mathf.Max(0f, c.b), 1f);
        }

        private static Color ClampHdrPeak(Color c, float maxChannel)
        {
            float r = Mathf.Max(0f, c.r);
            float g = Mathf.Max(0f, c.g);
            float b = Mathf.Max(0f, c.b);
            float peak = Mathf.Max(r, Mathf.Max(g, b));
            if (peak > maxChannel && peak > 0.0001f)
            {
                float k = maxChannel / peak;
                r *= k;
                g *= k;
                b *= k;
            }
            return new Color(r, g, b, 1f);
        }

        private static void ComputePaletteFromIdentity(
            Color identityColor,
            out Color coreHdr,
            out Color outerHdr,
            out Color wakeHdr,
            out Color machHdr)
        {
            Color id = NormalizeColor(identityColor);
            coreHdr = ClampHdrPeak(Color.Lerp(id, Color.white, 0.38f) * 2.15f, 2.35f);
            outerHdr = ClampHdrPeak(id * 1.55f, 1.65f);
            Color deepBase = new Color(id.r * id.r, id.g * id.g, id.b * id.b, 1f);
            wakeHdr = ClampHdrPeak(Color.Lerp(id * 0.62f, deepBase, 0.45f) * 1.35f, 1.25f);
            machHdr = ClampHdrPeak(Color.Lerp(id, Color.white, 0.45f) * 1.95f, 2.25f);
        }

        private Transform CreateTurbineIris(string name, Transform parent, out MeshRenderer mr, out Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.05f * _baseScale, 0f);
            // Disco XY com normal -Z; rotacionar (-90,0,0) aponta -Z para -Y (exaustao) e +Z para +Y (cavidade interna)
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _sharedIrisDiscMesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            if (_turbineIrisShader != null)
            {
                mat = new Material(_turbineIrisShader) { name = "AAA_RigTurbineIris" };
                if (_turbulenceTexture != null && mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", _turbulenceTexture);
                if (_flowPackTexture != null && mat.HasProperty("_FlowTex")) mat.SetTexture("_FlowTex", _flowPackTexture);
                if (mat.HasProperty("_HasNoiseTex")) mat.SetFloat("_HasNoiseTex", _hasRealNoisePack ? 1f : 0f);
                if (mat.HasProperty("_LayerMode")) mat.SetFloat("_LayerMode", 0f);
                if (mat.HasProperty("_FlameStyle")) mat.SetFloat("_FlameStyle", 2f);
                if (mat.HasProperty("_CoreColor")) mat.SetColor("_CoreColor", ClampHdrPeak(_coreHdr * 0.65f, 1.55f));
                if (mat.HasProperty("_OuterColor")) mat.SetColor("_OuterColor", ClampHdrPeak(_outerHdr * 0.65f, 1.25f));
                if (mat.HasProperty("_WakeColor")) mat.SetColor("_WakeColor", ClampHdrPeak(_wakeHdr * 0.55f, 0.90f));
                if (mat.HasProperty("_MachColor")) mat.SetColor("_MachColor", ClampHdrPeak(_machHdr * 0.68f, 1.40f));
                if (mat.HasProperty("_IdleIntensity")) mat.SetFloat("_IdleIntensity", 0.72f);
                if (mat.HasProperty("_SpinSpeed")) mat.SetFloat("_SpinSpeed", 4.6f);
                if (mat.HasProperty("_BladeCount")) mat.SetFloat("_BladeCount", 14f);
                if (mat.HasProperty("_MachCount")) mat.SetFloat("_MachCount", 2.0f);
                if (mat.HasProperty("_FresnelPower")) mat.SetFloat("_FresnelPower", 1.45f);
                if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", 0.94f);
                if (mat.HasProperty("_RecessDepth")) mat.SetFloat("_RecessDepth", 0.48f);
                if (mat.HasProperty("_Seed")) mat.SetFloat("_Seed", _flickerSeed);
                if (mat.HasProperty("_ToneMapRollOff")) mat.SetFloat("_ToneMapRollOff", 0.45f);
                if (mat.HasProperty("_RefractEnabled")) mat.SetFloat("_RefractEnabled", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.renderQueue = (int)RenderQueue.Transparent + 14;
            }
            else
            {
                var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
                mat = new Material(sh) { name = "AAA_RigTurbineIrisFallback" };
                Color dark = new Color(0.05f, 0.07f, 0.10f, 0.92f);
                if (_softGlowTexture != null)
                {
                    mat.mainTexture = _softGlowTexture;
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _softGlowTexture);
                }
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", dark);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", dark);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.DisableKeyword("_BLENDMODE_ADD");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent + 14;
            }
            mr.sharedMaterial = mat;
            return go.transform;
        }

        private Transform CreateVolumetricPlumeMesh(
            string name, Transform parent,
            Color coreHdr, Color outerHdr, Color boostHdr,
            float fresnel, float machCount, float scrollSpeed, float alpha,
            int renderQueue, float depthFadeDist, float heatHaze,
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
                mat = new Material(_thrusterPlumeShader) { name = $"AAA_Plume_{name}" };
                if (_turbulenceTexture != null && mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", _turbulenceTexture);
                if (_flowPackTexture != null && mat.HasProperty("_FlowTex")) mat.SetTexture("_FlowTex", _flowPackTexture);
                if (mat.HasProperty("_HasNoiseTex")) mat.SetFloat("_HasNoiseTex", _hasRealNoisePack ? 1f : 0f);
                if (mat.HasProperty("_SoftCap")) mat.SetFloat("_SoftCap", 0.62f);
                if (mat.HasProperty("_CoreClampRadius")) mat.SetFloat("_CoreClampRadius", 2.4f);
                if (mat.HasProperty("_FuelOverride")) mat.SetFloat("_FuelOverride", 0.35f);
                if (mat.HasProperty("_DepthFadeDistance")) mat.SetFloat("_DepthFadeDistance", depthFadeDist);
                if (mat.HasProperty("_HeatHazeStrength")) mat.SetFloat("_HeatHazeStrength", heatHaze);
                mat.SetColor("_CoreColor", coreHdr);
                mat.SetColor("_OuterColor", outerHdr);
                mat.SetColor("_BoostColor", boostHdr);
                if (mat.HasProperty("_MachColor")) mat.SetColor("_MachColor", _machHdr);
                if (mat.HasProperty("_FuelColor")) mat.SetColor("_FuelColor", _wakeHdr);
                mat.SetFloat("_FresnelPower", fresnel);
                mat.SetFloat("_MachCount", machCount);
                mat.SetFloat("_ScrollSpeed", scrollSpeed);
                mat.SetFloat("_Alpha", alpha);
                mat.SetFloat("_Throttle", 1.0f);
                mat.SetFloat("_BoostBlend", 0.0f);
                mat.renderQueue = renderQueue;
            }
            else
            {
                mat = CreateTransparentEmissiveMaterial(new Color(outerHdr.r * 0.5f, outerHdr.g * 0.5f, outerHdr.b * 0.5f, Mathf.Clamp(alpha, 0f, 0.72f)), 1.05f, mode: 0f, renderQueue: renderQueue);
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
            Color norm = NormalizeColor(col);
            mat = CreateTransparentEmissiveMaterial(new Color(norm.r, norm.g, norm.b, 0.56f), 1.05f, mode: 0f, renderQueue: (int)RenderQueue.Transparent + 16);
            if (_radialGradientTexture != null && mat.HasProperty("_MainTex"))
                mat.SetTexture("_MainTex", _radialGradientTexture);
            mr.sharedMaterial = mat;
            return go.transform;
        }

        private Transform CreateMachRing(string name, Transform parent, Color col, out MeshRenderer mr, out Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _sharedMachDiscMesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            Color clamped = ClampHdrPeak(col, 1.45f);
            mat = CreateTransparentEmissiveMaterial(new Color(clamped.r, clamped.g, clamped.b, 0.55f), 1.25f, mode: 3f, renderQueue: (int)RenderQueue.Transparent + 21);
            if (_radialGradientTexture != null && mat.HasProperty("_MainTex"))
                mat.SetTexture("_MainTex", _radialGradientTexture);
            if (mat.HasProperty("_SoftClipStrength")) mat.SetFloat("_SoftClipStrength", 0.55f);
            if (mat.HasProperty("_DepthFadeDistance")) mat.SetFloat("_DepthFadeDistance", 0.25f);
            mr.sharedMaterial = mat;
            return go.transform;
        }

        private ParticleSystem CreateExhaustParticleSystem()
        {
            var psGo = new GameObject("ExhaustParticles");
            psGo.transform.SetParent(transform, false);
            psGo.transform.localPosition = new Vector3(0f, -0.06f * _baseScale, 0f);
            // Emite para baixo (-Y local -> alinhado com direcao do jato)
            psGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            main.startSpeed = 6.8f * _baseScale;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f * _baseScale, 0.12f * _baseScale);
            main.startColor = new ParticleSystem.MinMaxGradient(
                Color.Lerp(NormalizeColor(_identityColor), Color.white, 0.52f),
                NormalizeColor(_identityColor));
            main.maxParticles = 128;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 4.8f;
            shape.radius = 0.10f * _baseScale;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            var curve = new AnimationCurve(new Keyframe(0f, 0.85f), new Keyframe(0.22f, 1.05f), new Keyframe(1f, 0.02f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            Color idNorm = NormalizeColor(_identityColor);
            Color wakeNorm = ClampHdrPeak(_wakeHdr, 1.0f);
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.Lerp(idNorm, Color.white, 0.65f), 0f),
                    new GradientColorKey(idNorm, 0.30f),
                    new GradientColorKey(wakeNorm, 0.78f),
                    new GradientColorKey(wakeNorm * 0.65f, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.85f, 0f),
                    new GradientAlphaKey(0.62f, 0.38f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = grad;

            var psr = psGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = _additiveParticleMat;
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.040f;
            psr.lengthScale = 2.4f;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            return ps;
        }

        private ParticleSystem CreateIonEmberParticleSystem()
        {
            var psGo = new GameObject("CosmicIonEmbers");
            psGo.transform.SetParent(transform, false);
            psGo.transform.localPosition = new Vector3(0f, -0.14f * _baseScale, 0f);
            psGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.56f);
            main.startSpeed = 3.8f * _baseScale;
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f * _baseScale, 0.11f * _baseScale);
            main.maxParticles = 72;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 11f;
            shape.radius = 0.14f * _baseScale;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.72f), new Keyframe(0.35f, 1.0f), new Keyframe(1f, 0.0f)));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            Color idNorm = NormalizeColor(_identityColor);
            Color wakeNorm = ClampHdrPeak(_wakeHdr, 1.0f);
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.Lerp(idNorm, Color.white, 0.55f), 0f),
                    new GradientColorKey(idNorm, 0.45f),
                    new GradientColorKey(wakeNorm, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.76f, 0f),
                    new GradientAlphaKey(0.38f, 0.55f),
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
                new Color(0.78f, 0.84f, 0.90f, 0.48f),
                Color.Lerp(new Color(0.65f, 0.70f, 0.78f, 0.38f), NormalizeColor(_identityColor), 0.22f));
            main.maxParticles = 100;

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
                    new GradientColorKey(Color.Lerp(Color.white, NormalizeColor(_identityColor), 0.25f), 0f),
                    new GradientColorKey(new Color(0.55f, 0.60f, 0.68f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.58f, 0f),
                    new GradientAlphaKey(0.30f, 0.55f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = grad;

            var psr = psGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = _smokeParticleMat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        private static Material CreateTransparentEmissiveMaterial(Color col, float coreBoost, float mode = 0f, int renderQueue = (int)RenderQueue.Transparent + 16)
        {
            if (_cosmicParticleShader != null)
            {
                var cmat = new Material(_cosmicParticleShader);
                cmat.SetFloat("_Mode", mode);
                cmat.SetFloat("_UseTex", 0f);
                cmat.SetFloat("_SpikeStrength", 0.0f);
                cmat.SetFloat("_CoreBoost", Mathf.Clamp(coreBoost, 0.8f, 1.55f));
                if (cmat.HasProperty("_SoftClipStrength")) cmat.SetFloat("_SoftClipStrength", 0.55f);
                if (cmat.HasProperty("_DepthFadeDistance")) cmat.SetFloat("_DepthFadeDistance", 0.25f);
                cmat.SetColor("_TintColor", new Color(col.r, col.g, col.b, Mathf.Clamp(col.a, 0f, 0.72f)));
                cmat.renderQueue = renderQueue;
                return cmat;
            }

            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("Standard");
            var mat = new Material(shader);
            float scale = Mathf.Clamp(coreBoost, 0.8f, 1.45f);
            Color hdr = new Color(col.r * scale, col.g * scale, col.b * scale, Mathf.Clamp(col.a, 0f, 0.72f));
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
            mat.renderQueue = renderQueue;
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
            if (_turbineIrisShader == null)
            {
                _turbineIrisShader = Resources.Load<Shader>("Shaders/VFX/VFX_HangarJetTurbineIdle")
                                     ?? Shader.Find("PlanetDiscover/VFX/HangarJetTurbineIdle");
            }
            if (_turbulenceTexture == null)
            {
                _turbulenceTexture = Resources.Load<Texture2D>("Textures/VFX/NextGen/tex_vfx_noise_pack_a");
                _hasRealNoisePack = _turbulenceTexture != null;
            }
            if (_flowPackTexture == null)
            {
                _flowPackTexture = Resources.Load<Texture2D>("Textures/VFX/NextGen/tex_vfx_noise_pack_b");
            }
            if (_radialGradientTexture == null)
            {
                _radialGradientTexture = Resources.Load<Texture2D>("Textures/VFX/NextGen/tex_vfx_radial_gradients");
            }
            if (_sharedPlumeMesh == null)
                _sharedPlumeMesh = BuildVolumetricPlumeMesh();
            if (_sharedNozzleGlowMesh == null)
                _sharedNozzleGlowMesh = BuildNozzleHaloMesh();
            if (_sharedIrisDiscMesh == null)
                _sharedIrisDiscMesh = BuildTurbineIrisDiscMesh();
            if (_sharedMachDiscMesh == null)
                _sharedMachDiscMesh = BuildMachDiscMesh();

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
            if (_turbulenceTexture == null)
            {
                _turbulenceTexture = _softGlowTexture;
                _hasRealNoisePack = false;
            }

            if (_additiveParticleMat == null)
            {
                if (_cosmicParticleShader != null)
                {
                    _additiveParticleMat = new Material(_cosmicParticleShader) { name = "AAA_ThrusterPlasmaNeedle" };
                    _additiveParticleMat.SetFloat("_Mode", 1f);
                    _additiveParticleMat.SetFloat("_UseTex", 0f);
                    _additiveParticleMat.SetFloat("_SpikeStrength", 0f);
                    _additiveParticleMat.SetFloat("_CoreBoost", 1.45f);
                    if (_additiveParticleMat.HasProperty("_SoftClipStrength")) _additiveParticleMat.SetFloat("_SoftClipStrength", 0.55f);
                    if (_additiveParticleMat.HasProperty("_DepthFadeDistance")) _additiveParticleMat.SetFloat("_DepthFadeDistance", 0.25f);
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
                    _additiveParticleMat.renderQueue = (int)RenderQueue.Transparent + 22;
                }
            }

            if (_emberParticleMat == null)
            {
                if (_cosmicParticleShader != null)
                {
                    _emberParticleMat = new Material(_cosmicParticleShader) { name = "AAA_ThrusterIonEmber" };
                    _emberParticleMat.SetFloat("_Mode", 0f);
                    _emberParticleMat.SetFloat("_UseTex", 0f);
                    _emberParticleMat.SetFloat("_SpikeStrength", 0.12f);
                    _emberParticleMat.SetFloat("_CoreBoost", 1.55f);
                    if (_emberParticleMat.HasProperty("_SoftClipStrength")) _emberParticleMat.SetFloat("_SoftClipStrength", 0.55f);
                    if (_emberParticleMat.HasProperty("_DepthFadeDistance")) _emberParticleMat.SetFloat("_DepthFadeDistance", 0.25f);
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

        private static float EvaluateDeLavalRadius(float v)
        {
            const float throatV = 0.14f;
            if (v <= throatV)
            {
                float u0 = Mathf.Clamp01(v / throatV);
                float s0 = u0 * u0 * (3f - 2f * u0);
                return Mathf.Lerp(0.78f, 0.98f, s0);
            }
            float u1 = Mathf.Clamp01((v - throatV) / (1f - throatV));
            float taper = 1f - Mathf.Pow(1f - u1 * u1, 1.4f);
            return Mathf.Lerp(0.98f, 0.02f, taper);
        }

        /// <summary>
        /// Constroi malha De Laval 24x16 convergente-divergente (y=0 na garganta ate y=-1 na ponta afilada):
        /// base recuada em 0.78, expansao Mach suave ate 0.98 em v=0.14, afinamento limpo ate 0.02 na ponta.
        /// </summary>
        private static Mesh BuildVolumetricPlumeMesh()
        {
            const int radialSegs = 24;
            const int axialSegs = 16;
            int ringVerts = radialSegs + 1;
            var verts = new Vector3[(axialSegs + 1) * ringVerts];
            var normals = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[axialSegs * radialSegs * 6];

            for (int iy = 0; iy <= axialSegs; iy++)
            {
                float v = iy / (float)axialSegs;
                float y = -v;
                float radius = iy == axialSegs ? 0.02f : EvaluateDeLavalRadius(v);
                float eps = 0.01f;
                float drdv = (EvaluateDeLavalRadius(Mathf.Min(1f, v + eps)) - EvaluateDeLavalRadius(Mathf.Max(0f, v - eps))) / (2f * eps);

                for (int ix = 0; ix <= radialSegs; ix++)
                {
                    float u = ix / (float)radialSegs;
                    float ang = u * Mathf.PI * 2f;
                    float cx = Mathf.Cos(ang);
                    float cz = Mathf.Sin(ang);
                    int idx = iy * ringVerts + ix;
                    verts[idx] = new Vector3(cx * radius, y, cz * radius);
                    normals[idx] = new Vector3(cx, drdv, cz).normalized;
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
            const int segs = 24;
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

        private static Mesh BuildTurbineIrisDiscMesh()
        {
            const int segs = 32;
            var verts = new Vector3[segs + 1];
            var normals = new Vector3[segs + 1];
            var uvs = new Vector2[segs + 1];
            var tris = new int[segs * 3];

            verts[0] = Vector3.zero;
            normals[0] = Vector3.back;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float cx = Mathf.Cos(a);
                float cy = Mathf.Sin(a);
                verts[i + 1] = new Vector3(cx, cy, 0f);
                normals[i + 1] = Vector3.back;
                uvs[i + 1] = new Vector2(0.5f + cx * 0.5f, 0.5f + cy * 0.5f);
                int next = (i + 1) % segs;
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = next + 1;
                tris[i * 3 + 2] = i + 1;
            }

            var mesh = new Mesh { name = "AAA_RigTurbineIrisDiscMesh" };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildMachDiscMesh()
        {
            var mesh = new Mesh { name = "AAA_MachShockDiscQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-1f, 0f, -1f),
                new Vector3( 1f, 0f, -1f),
                new Vector3( 1f, 0f,  1f),
                new Vector3(-1f, 0f,  1f)
            };
            mesh.normals = new[]
            {
                Vector3.down, Vector3.down, Vector3.down, Vector3.down
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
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
        public Material PadBeaconMaterial;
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
                DestroyLiveEntry(kv.Value);
            }
            _liveShips.Clear();
        }

        private static void DestroyLiveEntry(HangarShipLiveEntry entry)
        {
            if (entry == null) return;
            if (entry.RootGo != null) SafeDestroy(entry.RootGo);
            if (entry.PadBeaconRing != null) SafeDestroy(entry.PadBeaconRing);
            if (entry.PadBeaconMaterial != null) SafeDestroy(entry.PadBeaconMaterial);
            entry.RootGo = null;
            entry.PadBeaconRing = null;
            entry.PadBeaconMaterial = null;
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
                    if (entry != null) DestroyLiveEntry(entry);
                    entry = SpawnLiveShipEntry(ship);
                    _liveShips[ship.ShipId] = entry;
                }

                // Coordenada do Pad SpaceX (2 fileiras x 5 colunas no patio em frente ao Hangar)
                Vector3 padWorldPos = ComputePadWorldPosition(slot, grid, surface);

                // Posicao atual ao longo da saida pela escotilha -> arco aereo -> descida vertical SpaceX
                float horizT = ship.PadTransitionProgress;
                Vector3 pos = Vector3.Lerp(
                    new Vector3(hatchWorldOrigin.x, padWorldPos.y, hatchWorldOrigin.z),
                    padWorldPos,
                    horizT);
                pos.y = padWorldPos.y + ship.LandingAltitudeY;

                // Micro-estabilizacao gimbal realista durante a retro-queima SpaceX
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
                // Nariz apontado para cima (pouso vertical estilo foguete SpaceX) + inclinacao dinamica de voo/gimbal
                entry.RootGo.transform.rotation = Quaternion.Euler(gimbalTiltX, 0f, gimbalTiltZ);

                float roleBaseScale = ship.RequiredPadSquares >= 3 ? 0.50f : 0.38f;
                float sc = ship.CurrentVisualScale * roleBaseScale;
                entry.RootGo.transform.localScale = Vector3.one * sc;

                // Suprime ThrusterRig em idle (idle usa HangarIdleJetTurbineController nos bocais reais medidos!).
                // Acima de ThrusterThrottle > 0.22f, escala suavemente o jato de lancamento vertical + ground wash.
                float launchBlend = Mathf.Clamp01((ship.ThrusterThrottle - 0.22f) / 0.45f);
                if (entry.ThrusterRig != null)
                {
                    bool rigActive = launchBlend > 0.01f || ship.GroundWashIntensity > 0.05f;
                    if (rigActive)
                    {
                        if (!entry.ThrusterRig.gameObject.activeSelf)
                            entry.ThrusterRig.gameObject.SetActive(true);
                        entry.ThrusterRig.transform.localScale = Vector3.one * Mathf.Lerp(0.15f, 1.0f, launchBlend);
                        entry.ThrusterRig.ApplyState(
                            ship.ThrusterThrottle * launchBlend,
                            ship.GroundWashIntensity,
                            padWorldPos,
                            timeNow);
                    }
                    else if (entry.ThrusterRig.gameObject.activeSelf)
                    {
                        entry.ThrusterRig.ApplyState(0f, 0f, padWorldPos, timeNow);
                        entry.ThrusterRig.gameObject.SetActive(false);
                    }
                }

                // Enquanto estacionada no pad, mantem turbinas em marcha lenta (idle); reduz suavemente ao decolar/pousar
                if (entry.IdleTurbines != null)
                {
                    float idleFade = 1.0f - Mathf.Clamp01((ship.ThrusterThrottle - 0.18f) / 0.30f);
                    entry.IdleTurbines.SetIdleIntensityMultiplier(idleFade);
                }

                // Atualiza anel luminoso indicador do pad (space_starmap_warp_ring ja e horizontal Y-up)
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

            // Remover naves destruidas ou removidas da frota
            var toRemove = new List<string>();
            foreach (var kv in _liveShips)
            {
                if (!activeIds.Contains(kv.Key)) toRemove.Add(kv.Key);
            }
            foreach (var id in toRemove)
            {
                if (_liveShips.TryGetValue(id, out var dead))
                {
                    DestroyLiveEntry(dead);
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
                // Coordenadas alinhadas com os 10 pads (2x5) do modelo 3D hangar_building*.fbx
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
                // InstantiateFittedShip entrega nariz em +Z e bocais em -Z; rotacionar -90 em X posiciona em decolagem vertical (+Y nariz, -Y bocais)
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

            // Bocal vetorial AAA acima do jato de lancamento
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

            // Posicionado com seguranca abaixo do colar do bocal do pad; permanece inativo em idle (sem overlap com IdleTurbines)
            float rigScale = ship.Role == CombatShipRole.TankBomber ? 1.25f : 1.0f;
            var rig = ShipThrusterVfxRig.AttachTo(
                root.transform,
                ship.Role,
                localNozzleOffset: new Vector3(0f, -0.02f, 0f),
                localExhaustDirection: Vector3.down,
                scale: rigScale,
                enableGroundWash: true);
            rig.transform.localScale = Vector3.one * 0.15f;
            rig.gameObject.SetActive(false);

            // Anel indicador luminoso no pad do patio (space_starmap_warp_ring ja e plano horizontal Y-up)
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
            var mr = ApplyMaterialToAllRenderers(ring, rMat, castShadows: false, receiveShadows: false);

            return new HangarShipLiveEntry
            {
                ShipId = ship.ShipId,
                ModelId = ship.VisualModelId,
                RootGo = root,
                ThrusterRig = rig,
                IdleTurbines = idleTurbines,
                PadBeaconRing = ring,
                PadBeaconRenderer = mr,
                PadBeaconMaterial = rMat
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
