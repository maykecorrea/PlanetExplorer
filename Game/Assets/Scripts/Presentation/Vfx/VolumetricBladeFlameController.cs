using System;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Controlador Reutilizável AAA de Ignição de Chama na Lâmina/Arma 3D:
    /// - Faz a espada (ou qualquer arma 3D / bastão / lança / lâmina de chefe) PEGAR FOGO VIVO antes de
    ///   soltar magias (pré-cast / carga) e durante os golpes, na cor exata da <see cref="VolumetricFlamePalette"/>.
    /// - 4 camadas sincronizadas URP-safe (zero partículas quadradas, zero interferência no WeaponBladeAuraController):
    ///   1) 3 planos cruzados (0°/60°/120°) de bainha de fogo volumétrico com scroll UV contínuo + onda de ignição
    ///      que corre da empunhadura até a ponta da lâmina nos primeiros 0.15s;
    ///   2) Plumas vivas de línguas de fogo subindo ao longo do aço incandescente;
    ///   3) Fagulhas/brasas incandescentes destacando-se do fio da arma;
    ///   4) Clarão de ignição na guarda (tsuba) + PointLight dinâmico tingindo o personagem na cor da chama!
    /// </summary>
    public sealed class VolumetricBladeFlameController : MonoBehaviour
    {
        private Transform _weaponRoot;
        private GameObject _flameRoot;

        // 3 planos cruzados de fogo volumétrico ao longo da lâmina (3D de qualquer ângulo!)
        private readonly Transform[] _sheathPlanes = new Transform[3];
        private Material _outerSheathMat;
        private Material _coreSheathMat;
        private Mesh _bladeQuadMesh;

        // Clarão de ignição na guarda (tsuba)
        private Transform _guardFlareTf;
        private Material _guardFlareMat;

        // Partículas orgânicas (línguas de fogo + fagulhas)
        private ParticleSystem _flameTonguesPs;
        private Material _flameTonguesMat;
        private ParticleSystem _embersPs;
        private Material _embersMat;

        // Luz dinâmica colorida
        private Light _flameLight;

        // Métricas reais da arma medidas no espaço local (+Y canônico)
        private Vector3 _bladeBaseLocal = new Vector3(0f, 0.16f, 0f);
        private Vector3 _bladeTipLocal = new Vector3(0f, 1.10f, 0f);
        private float _bladeLength = 0.94f;
        private float _bladeWidth = 0.18f;

        // Estado da simulação
        private VolumetricFlamePalette _activePalette = VolumetricFlamePresets.CrimsonRuby;
        private bool _isIgnited;
        private bool _isPreCastCharge;
        private float _activeDuration;
        private float _elapsed;
        private float _fadeOutDuration = 0.22f;
        private float _fadeOutRemaining;
        private bool _isExtinguishing;
        private float _scrollPhase;
        private float _intensity01;
        private float _ignitionSweep01;

        private static AnimationCurve _flameSizeCurve;
        private static AnimationCurve _emberSizeCurve;

        public bool IsConfigured => _flameRoot != null;
        public bool IsIgnited => _isIgnited && !_isExtinguishing;
        public bool IsVisuallyActive => _flameRoot != null && _flameRoot.activeSelf && _intensity01 > 0.01f;
        public bool IsPreCastCharging => _isIgnited && _isPreCastCharge && !_isExtinguishing;
        public string ActivePaletteId => _activePalette.Id;
        public VolumetricFlamePalette ActivePalette => _activePalette;
        public Color ActiveOuterColor => VolumetricFlameVfxLibrary.ToOuterColor(_activePalette);
        public Color ActiveInnerColor => VolumetricFlameVfxLibrary.ToInnerColor(_activePalette);
        public Color ActiveCoreColor => VolumetricFlameVfxLibrary.ToCoreColor(_activePalette);
        public float Intensity01 => _intensity01;
        public float IgnitionSweep01 => _ignitionSweep01;
        public float BladeLength => _bladeLength;

        public void ConfigureForWeapon(Transform weaponTransform, string weaponResourcePath = null)
        {
            _weaponRoot = weaponTransform != null ? weaponTransform : transform;
            MeasureBladeBounds(_weaponRoot, weaponResourcePath, out _bladeBaseLocal, out _bladeTipLocal, out _bladeWidth);
            _bladeLength = Mathf.Max(0.28f, Vector3.Distance(_bladeBaseLocal, _bladeTipLocal));
            EnsureFlameHierarchy();
            if (_flameRoot != null) _flameRoot.SetActive(false);
        }

        /// <summary>
        /// Acende a lâmina com fogo vivo na paleta especificada (cor exclusiva de cada magia/skill).
        /// Quando <paramref name="isPreCastCharge"/> é true, o fogo começa intenso na guarda e varre até a ponta,
        /// crescendo continuamente enquanto o jogador carrega a magia!
        /// </summary>
        public void Ignite(VolumetricFlamePalette palette, float durationSeconds = 0.85f, bool isPreCastCharge = false)
        {
            if (!IsConfigured)
                ConfigureForWeapon(transform, null);

            bool paletteChanged = !string.Equals(_activePalette.Id, palette.Id, StringComparison.OrdinalIgnoreCase);
            _activePalette = palette;
            _isIgnited = true;
            _isExtinguishing = false;
            _isPreCastCharge = isPreCastCharge;
            _activeDuration = Mathf.Clamp(durationSeconds, 0.20f, 8.0f);
            _fadeOutRemaining = 0f;

            // Reinicia a onda de ignição (da empunhadura -> ponta) ao acender de frio ou trocar a cor da magia!
            if (_intensity01 < 0.25f || paletteChanged || isPreCastCharge)
            {
                _elapsed = 0f;
                _ignitionSweep01 = 0.12f;
            }
            else
            {
                _elapsed = Mathf.Min(_elapsed, 0.16f);
                _ignitionSweep01 = 1f;
            }

            _intensity01 = Mathf.Max(_intensity01, 0.35f);
            ApplyPaletteColors();

            if (_flameRoot != null) _flameRoot.SetActive(true);
            SetParticleEmission(active: true, intensityScale: isPreCastCharge ? 1.15f : 1.35f);
            UpdateVisuals(dt: 0.016f);
        }

        /// <summary>Apaga o fogo suavemente (ex.: quando um cast é cancelado/interrompido).</summary>
        public void ExtinguishSmooth(float fadeSeconds = 0.22f)
        {
            if (!_isIgnited && !_isExtinguishing) return;
            _isExtinguishing = true;
            _isPreCastCharge = false;
            _fadeOutDuration = Mathf.Clamp(fadeSeconds, 0.06f, 0.80f);
            _fadeOutRemaining = _fadeOutDuration;
            SetParticleEmission(active: false, intensityScale: 0f);
        }

        public void StopImmediate()
        {
            _isIgnited = false;
            _isExtinguishing = false;
            _isPreCastCharge = false;
            _intensity01 = 0f;
            _ignitionSweep01 = 0f;
            SetParticleEmission(active: false, intensityScale: 0f);
            if (_flameRoot != null) _flameRoot.SetActive(false);
        }

        /// <summary>Avança a simulação do fogo da espada (chamado no LateUpdate e diretamente em testes EditMode).</summary>
        public void StepSimulation(float dt)
        {
            if (dt <= 0f) return;
            if (!_isIgnited && !_isExtinguishing) return;

            _scrollPhase += dt * (2.6f + _activePalette.FlameTurbulence * 1.1f);

            if (_isExtinguishing)
            {
                _fadeOutRemaining -= dt;
                float remain01 = Mathf.Clamp01(_fadeOutRemaining / Mathf.Max(0.04f, _fadeOutDuration));
                _intensity01 = remain01;
                if (_fadeOutRemaining <= 0f)
                {
                    StopImmediate();
                    return;
                }
            }
            else
            {
                _elapsed += dt;
                // Onda dramática de ignição subindo da empunhadura (tsuba) até a ponta em 0.15s!
                _ignitionSweep01 = Mathf.Clamp01(_elapsed / 0.15f);

                float fadeIn = Mathf.Clamp01(_elapsed / 0.09f);
                float tailStart = Mathf.Max(0.12f, _activeDuration - 0.24f);
                float tailFade = _elapsed > tailStart
                    ? Mathf.Clamp01(1f - (_elapsed - tailStart) / 0.24f)
                    : 1f;

                // Durante pré-cast, o fogo pulsa e cresce progressivamente anunciando a magia iminente!
                float chargeBuild = _isPreCastCharge
                    ? Mathf.Lerp(0.82f, 1.24f, Mathf.Clamp01(_elapsed / Mathf.Max(0.25f, _activeDuration * 0.72f)))
                    : 1.0f;

                _intensity01 = Mathf.Clamp01(fadeIn * tailFade * chargeBuild);

                if (_elapsed >= _activeDuration)
                {
                    ExtinguishSmooth(0.18f);
                    return;
                }
            }

            UpdateVisuals(dt);
        }

        private void UpdateVisuals(float dt)
        {
            if (_flameRoot == null) return;

            float flicker = 0.88f + 0.12f * Mathf.Sin(_scrollPhase * 5.7f) + 0.07f * Mathf.Cos(_scrollPhase * 11.3f);
            float visAlpha = Mathf.Clamp01(_intensity01 * flicker);
            float sweepLen = Mathf.Lerp(0.18f, 1.08f, 1f - Mathf.Pow(1f - _ignitionSweep01, 2.2f));
            float widthPulse = (0.94f + 0.14f * Mathf.Sin(_scrollPhase * 4.2f)) * Mathf.Lerp(0.75f, 1.18f, _intensity01);

            for (int i = 0; i < _sheathPlanes.Length; i++)
            {
                var plane = _sheathPlanes[i];
                if (plane == null) continue;
                float layerScale = i == 2 ? 0.68f : 1.05f;
                plane.localScale = new Vector3(
                    _bladeWidth * 2.55f * layerScale * widthPulse,
                    _bladeLength * sweepLen,
                    1f);
            }

            if (_outerSheathMat != null)
            {
                Color c = Color.Lerp(ActiveOuterColor, ActiveInnerColor, 0.30f);
                c.a = Mathf.Clamp01(visAlpha * 0.92f);
                ApplyColorAndScroll(_outerSheathMat, c, -_scrollPhase * 0.68f);
            }
            if (_coreSheathMat != null)
            {
                Color c = Color.Lerp(ActiveInnerColor, ActiveCoreColor, 0.62f);
                c.a = Mathf.Clamp01(visAlpha * 0.96f);
                ApplyColorAndScroll(_coreSheathMat, c, -_scrollPhase * 1.05f);
            }

            if (_guardFlareTf != null && _guardFlareMat != null)
            {
                float burst = _elapsed < 0.24f
                    ? Mathf.Sin(Mathf.Clamp01(_elapsed / 0.24f) * Mathf.PI)
                    : (_isPreCastCharge ? (0.45f + 0.20f * Mathf.Sin(_scrollPhase * 3.8f)) : 0.22f);
                float flareScale = Mathf.Max(0.18f, _bladeWidth * 2.2f) * (0.65f + 0.95f * burst) * _intensity01;
                _guardFlareTf.localScale = new Vector3(flareScale, flareScale, flareScale);
                _guardFlareTf.Rotate(0f, 0f, 180f * dt, Space.Self);

                Color fc = Color.Lerp(ActiveInnerColor, ActiveCoreColor, 0.50f);
                fc.a = Mathf.Clamp01(burst * _intensity01);
                if (_guardFlareMat.HasProperty("_BaseColor")) _guardFlareMat.SetColor("_BaseColor", fc);
                if (_guardFlareMat.HasProperty("_Color")) _guardFlareMat.SetColor("_Color", fc);
            }

            if (_flameLight != null)
            {
                _flameLight.intensity = Mathf.Clamp(2.2f * _activePalette.Intensity * visAlpha, 0f, 4.5f);
                _flameLight.range = Mathf.Clamp(2.4f + _bladeLength * 1.8f, 2.8f, 6.0f);
            }
        }

        private static void ApplyColorAndScroll(Material mat, Color color, float vOffset)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            var offset = new Vector2(0f, vOffset % 1f);
            if (mat.HasProperty("_BaseMap")) mat.SetTextureOffset("_BaseMap", offset);
            if (mat.HasProperty("_MainTex")) mat.SetTextureOffset("_MainTex", offset);
        }

        private void ApplyPaletteColors()
        {
            Color outer = ActiveOuterColor;
            Color inner = ActiveInnerColor;
            Color core = ActiveCoreColor;

            if (_flameLight != null)
                _flameLight.color = Color.Lerp(outer, inner, 0.42f);

            if (_flameTonguesPs != null)
            {
                var main = _flameTonguesPs.main;
                main.startColor = new ParticleSystem.MinMaxGradient(inner, outer);
                var colLife = _flameTonguesPs.colorOverLifetime;
                var grad = new Gradient();
                grad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(core, 0f),
                        new GradientColorKey(inner, 0.32f),
                        new GradientColorKey(outer, 0.78f),
                        new GradientColorKey(outer * 0.65f, 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(0f, 0f),
                        new GradientAlphaKey(0.95f, 0.14f),
                        new GradientAlphaKey(0.76f, 0.65f),
                        new GradientAlphaKey(0f, 1f)
                    });
                colLife.color = new ParticleSystem.MinMaxGradient(grad);
            }

            if (_embersPs != null)
            {
                var main = _embersPs.main;
                main.startColor = new ParticleSystem.MinMaxGradient(core, inner);
            }
        }

        private void SetParticleEmission(bool active, float intensityScale)
        {
            if (_flameTonguesPs != null)
            {
                var em = _flameTonguesPs.emission;
                em.enabled = active;
                em.rateOverTime = active ? (38f * _activePalette.Intensity * intensityScale) : 0f;
                if (active && !_flameTonguesPs.isPlaying) _flameTonguesPs.Play();
                else if (!active && _flameTonguesPs.isPlaying) _flameTonguesPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (_embersPs != null)
            {
                var em = _embersPs.emission;
                em.enabled = active;
                em.rateOverTime = active ? (24f * _activePalette.Intensity * intensityScale) : 0f;
                if (active && !_embersPs.isPlaying) _embersPs.Play();
                else if (!active && _embersPs.isPlaying) _embersPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void EnsureFlameHierarchy()
        {
            if (_flameRoot != null) return;

            Transform parent = _weaponRoot != null ? _weaponRoot : transform;
            _flameRoot = new GameObject("VolumetricBladeFireRoot");
            _flameRoot.hideFlags = HideFlags.DontSave;
            _flameRoot.transform.SetParent(parent, false);
            _flameRoot.transform.localPosition = _bladeBaseLocal;

            Vector3 bladeDir = _bladeTipLocal - _bladeBaseLocal;
            if (bladeDir.sqrMagnitude > 0.0001f)
                _flameRoot.transform.localRotation = Quaternion.FromToRotation(Vector3.up, bladeDir.normalized);
            else
                _flameRoot.transform.localRotation = Quaternion.identity;
            _flameRoot.transform.localScale = Vector3.one;

            _bladeQuadMesh = BuildPivotedBladeQuadMesh();
            _outerSheathMat = VolumetricFlameVfxLibrary.CreateAdditiveFlameMaterial(
                VolumetricFlameVfxLibrary.GetBladeFireSheathTexture(), "Mat_BladeFlameSheathOuter");
            _coreSheathMat = VolumetricFlameVfxLibrary.CreateAdditiveFlameMaterial(
                VolumetricFlameVfxLibrary.GetBladeFireSheathTexture(), "Mat_BladeFlameSheathCore");

            // 3 planos cruzados (0° / 60° / 120°) em volta da lâmina para volume 3D perfeito em qualquer ângulo!
            float[] yAngles = { 0f, 60f, 120f };
            for (int i = 0; i < 3; i++)
            {
                var pGo = new GameObject($"FlameSheathPlane_{i}");
                pGo.transform.SetParent(_flameRoot.transform, false);
                pGo.transform.localPosition = Vector3.zero;
                pGo.transform.localRotation = Quaternion.Euler(0f, yAngles[i], 0f);
                pGo.transform.localScale = new Vector3(_bladeWidth * 2.4f, _bladeLength, 1f);

                var mf = pGo.AddComponent<MeshFilter>();
                mf.sharedMesh = _bladeQuadMesh;
                var mr = pGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = i == 2 ? _coreSheathMat : _outerSheathMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.sortingOrder = 188 + i;
                _sheathPlanes[i] = pGo.transform;
            }

            // Clarão de ignição na guarda (tsuba)
            var flareGo = new GameObject("FlameGuardIgnitionFlare");
            flareGo.transform.SetParent(_flameRoot.transform, false);
            flareGo.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            flareGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var flareMf = flareGo.AddComponent<MeshFilter>();
            flareMf.sharedMesh = BuildCenteredQuadMesh();
            var flareMr = flareGo.AddComponent<MeshRenderer>();
            _guardFlareMat = VolumetricFlameVfxLibrary.CreateAdditiveFlameMaterial(
                VolumetricFlameVfxLibrary.GetIgnitionFlareTexture(), "Mat_BladeGuardIgnitionFlare");
            flareMr.sharedMaterial = _guardFlareMat;
            flareMr.shadowCastingMode = ShadowCastingMode.Off;
            flareMr.receiveShadows = false;
            flareMr.sortingOrder = 192;
            _guardFlareTf = flareGo.transform;

            BuildFlameTongueParticles(_flameRoot.transform);
            BuildEmberParticles(_flameRoot.transform);

            // PointLight colorido na metade da lâmina (Shadows.None = custo mínimo)
            var lightGo = new GameObject("BladeFlameLight");
            lightGo.transform.SetParent(_flameRoot.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, _bladeLength * 0.55f, 0f);
            _flameLight = lightGo.AddComponent<Light>();
            _flameLight.type = LightType.Point;
            _flameLight.shadows = LightShadows.None;
            _flameLight.intensity = 0f;
            _flameLight.range = 3.6f;
        }

        private void BuildFlameTongueParticles(Transform root)
        {
            var go = new GameObject("BladeFlameTongues");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, _bladeLength * 0.48f, 0f);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            _flameTonguesPs = go.AddComponent<ParticleSystem>();
            var main = _flameTonguesPs.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.72f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.24f);
            main.maxParticles = 96;

            var em = _flameTonguesPs.emission;
            em.enabled = false;
            em.rateOverTime = 0f;

            var shape = _flameTonguesPs.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(
                Mathf.Max(0.06f, _bladeWidth * 0.75f),
                Mathf.Max(0.25f, _bladeLength * 0.90f),
                Mathf.Max(0.06f, _bladeWidth * 0.75f));

            var vel = _flameTonguesPs.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
            vel.y = new ParticleSystem.MinMaxCurve(0.65f, 1.45f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);

            var noise = _flameTonguesPs.noise;
            noise.enabled = true;
            noise.strength = 0.26f;
            noise.frequency = 3.2f;
            noise.scrollSpeed = 1.4f;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var colLife = _flameTonguesPs.colorOverLifetime;
            colLife.enabled = true;

            if (_flameSizeCurve == null)
            {
                _flameSizeCurve = new AnimationCurve(
                    new Keyframe(0f, 0.35f),
                    new Keyframe(0.24f, 1.0f),
                    new Keyframe(0.74f, 0.58f),
                    new Keyframe(1f, 0.0f));
            }
            var sizeLife = _flameTonguesPs.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, _flameSizeCurve);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = 1.85f;
            psr.velocityScale = 0.16f;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            _flameTonguesMat = VolumetricFlameVfxLibrary.CreateAdditiveFlameMaterial(
                VolumetricFlameVfxLibrary.GetFlameTongueParticleTexture(), "Mat_BladeFlameTongues");
            psr.sharedMaterial = _flameTonguesMat;
        }

        private void BuildEmberParticles(Transform root)
        {
            var go = new GameObject("BladeFlameEmbers");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, _bladeLength * 0.52f, 0f);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            _embersPs = go.AddComponent<ParticleSystem>();
            var main = _embersPs.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.62f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.072f);
            main.maxParticles = 72;

            var em = _embersPs.emission;
            em.enabled = false;
            em.rateOverTime = 0f;

            var shape = _embersPs.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(
                Mathf.Max(0.08f, _bladeWidth * 1.10f),
                Mathf.Max(0.25f, _bladeLength * 0.95f),
                Mathf.Max(0.08f, _bladeWidth * 1.10f));

            var noise = _embersPs.noise;
            noise.enabled = true;
            noise.strength = 0.42f;
            noise.frequency = 4.0f;
            noise.scrollSpeed = 1.8f;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var colLife = _embersPs.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.85f, 0.62f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            if (_emberSizeCurve == null)
            {
                _emberSizeCurve = new AnimationCurve(
                    new Keyframe(0f, 0.45f),
                    new Keyframe(0.20f, 1.0f),
                    new Keyframe(1f, 0.0f));
            }
            var sizeLife = _embersPs.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, _emberSizeCurve);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            _embersMat = VolumetricFlameVfxLibrary.CreateAdditiveFlameMaterial(
                VolumetricFlameVfxLibrary.GetEmberSparkTexture(), "Mat_BladeFlameEmbers");
            psr.sharedMaterial = _embersMat;
        }

        private static void MeasureBladeBounds(
            Transform weaponRoot,
            string resourcePath,
            out Vector3 baseLocal,
            out Vector3 tipLocal,
            out float bladeWidth)
        {
            baseLocal = new Vector3(0f, 0.16f, 0f);
            tipLocal = new Vector3(0f, 1.08f, 0f);
            bladeWidth = 0.14f;
            if (weaponRoot == null) return;

            var filters = weaponRoot.GetComponentsInChildren<MeshFilter>(true);
            bool found = false;
            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;

            Matrix4x4 rootInv = weaponRoot.worldToLocalMatrix;
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                if (mf.gameObject.name.IndexOf("Flame", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (mf.gameObject.name.IndexOf("Enchant", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                var b = mf.sharedMesh.bounds;
                Matrix4x4 toRoot = rootInv * mf.transform.localToWorldMatrix;
                Vector3 c = b.center;
                Vector3 e = b.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 p = toRoot.MultiplyPoint3x4(new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z));
                    if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
                    if (p.y < minY) minY = p.y; if (p.y > maxY) maxY = p.y;
                    if (p.z < minZ) minZ = p.z; if (p.z > maxZ) maxZ = p.z;
                    found = true;
                }
            }

            if (found)
            {
                float spanX = maxX - minX;
                float spanY = maxY - minY;
                float spanZ = maxZ - minZ;
                float midX = (minX + maxX) * 0.5f;
                float midY = (minY + maxY) * 0.5f;
                float midZ = (minZ + maxZ) * 0.5f;

                if (spanY >= spanX && spanY >= spanZ && spanY > 0.08f)
                {
                    baseLocal = new Vector3(midX, Mathf.Lerp(minY, maxY, 0.18f), midZ);
                    tipLocal = new Vector3(midX, maxY + Mathf.Min(0.14f, spanY * 0.10f), midZ);
                    bladeWidth = Mathf.Clamp(Mathf.Max(spanX, spanZ) * 0.75f, 0.08f, 0.28f);
                }
                else if (spanZ >= spanX && spanZ > 0.08f)
                {
                    baseLocal = new Vector3(midX, midY, Mathf.Lerp(minZ, maxZ, 0.18f));
                    tipLocal = new Vector3(midX, midY, maxZ + 0.10f);
                    bladeWidth = Mathf.Clamp(Mathf.Max(spanX, spanY) * 0.75f, 0.08f, 0.28f);
                }
                else if (spanX > 0.08f)
                {
                    baseLocal = new Vector3(Mathf.Lerp(minX, maxX, 0.18f), midY, midZ);
                    tipLocal = new Vector3(maxX + 0.10f, midY, midZ);
                    bladeWidth = Mathf.Clamp(Mathf.Max(spanY, spanZ) * 0.75f, 0.08f, 0.28f);
                }
            }
        }

        private static Mesh BuildPivotedBladeQuadMesh()
        {
            // Quad com pivot na base (y = 0) estendendo até a ponta (y = 1) — ideal para onda de ignição da empunhadura -> ponta!
            var mesh = new Mesh { name = "Mesh_BladeFlameQuadPivoted" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, 0f),
                new Vector3( 0.5f, 0f, 0f),
                new Vector3(-0.38f, 1f, 0f),
                new Vector3( 0.38f, 1f, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            mesh.colors = new[]
            {
                new Color(1f, 1f, 1f, 0.55f),
                new Color(1f, 1f, 1f, 0.55f),
                new Color(1f, 1f, 1f, 1.00f),
                new Color(1f, 1f, 1f, 1.00f)
            };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1, 0, 1, 2, 2, 1, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildCenteredQuadMesh()
        {
            var mesh = new Mesh { name = "Mesh_BladeGuardFlareQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1, 0, 1, 2, 2, 1, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private void LateUpdate()
        {
            if (!_isIgnited && !_isExtinguishing) return;
            StepSimulation(Time.deltaTime);
        }

        private void OnDestroy()
        {
            SafeDestroy(_bladeQuadMesh);
            SafeDestroy(_outerSheathMat);
            SafeDestroy(_coreSheathMat);
            SafeDestroy(_guardFlareMat);
            SafeDestroy(_flameTonguesMat);
            SafeDestroy(_embersMat);
            if (_flameRoot != null) SafeDestroy(_flameRoot);
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
