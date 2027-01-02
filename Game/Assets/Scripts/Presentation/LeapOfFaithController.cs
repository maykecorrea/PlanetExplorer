using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Navigation;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Poleiro físico renderizável na borda oeste do platô de Valerius Korr (passa na trava InteractableVisualGuard!).
    /// Possui viga chanfrada de madeira envelhecida, cintas de bronze/ouro Anu, lanternas rúnicas laterais,
    /// selo luminoso de águia no convés e estandarte ondulando ao vento do vale.
    /// </summary>
    public sealed class LeapOfFaithPerchInteractable : MonoBehaviour, IWorldInteractable
    {
        public const string PerchObjectName = "LeapPerch_ValeriusEdge";
        public const string LandingObjectName = "LeapLanding_ValeriusValley";

        public float VisualSearchRadiusMeters => 2.8f;

        public LeapOfFaithTrajectoryConfig Config;
        public Transform PennantTransform;
        public MeshRenderer RuneDecalRenderer;
        public Light LeftLanternLight;
        public Light RightLanternLight;

        private float _animClock;
        private MaterialPropertyBlock _mpb;
        private bool _missionHighlightActive;

        public bool IsMissionHighlightActive => _missionHighlightActive;

        public void SetMissionHighlight(bool active) => _missionHighlightActive = active;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
        }

        public void TickAmbient(float unscaledDt)
        {
            if (unscaledDt <= 0f) return;
            _animClock += unscaledDt;

            // Estandarte balançando no vento ascendente do cânion
            if (PennantTransform != null)
            {
                float flutter = Mathf.Sin(_animClock * 4.2f) * 11f + Mathf.Sin(_animClock * 7.7f + 0.8f) * 4.5f;
                float sway = Mathf.Cos(_animClock * 2.1f) * 6.0f;
                PennantTransform.localRotation = Quaternion.Euler(sway, 0f, flutter);
            }

            // Pulso sutil no selo de águia Anu no topo da prancha (deixa o veio da madeira visível!)
            if (RuneDecalRenderer != null)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                float freq = _missionHighlightActive ? 4.8f : 2.4f;
                float pulseBase = _missionHighlightActive ? 0.80f : 0.62f;
                float pulseAmp = _missionHighlightActive ? 0.20f : 0.24f;
                float alphaBoost = _missionHighlightActive ? 1.0f : 0.68f;
                float p = pulseBase + pulseAmp * Mathf.Sin(_animClock * freq);
                var c = _missionHighlightActive
                    ? new Color(1.0f, 0.90f, 0.52f, Mathf.Clamp01(alphaBoost * p))
                    : new Color(1.0f, 0.86f, 0.48f, alphaBoost * p);
                _mpb.SetColor("_BaseColor", c);
                _mpb.SetColor("_Color", c);
                RuneDecalRenderer.SetPropertyBlock(_mpb);
            }

            // Respiração suave nas lanternas da borda
            float lanternScale = _missionHighlightActive ? 1.7f : 1.0f;
            float lanternFreq = _missionHighlightActive ? 4.8f : 3.1f;
            float lMul = (1.45f + 0.35f * Mathf.Sin(_animClock * lanternFreq + 0.4f)) * lanternScale;
            if (LeftLanternLight != null) LeftLanternLight.intensity = lMul;
            if (RightLanternLight != null) RightLanternLight.intensity = lMul * 0.96f;
        }
    }

    /// <summary>
    /// Controlador cinematográfico AAA do Salto da Fé (estilo Assassin's Creed) no Pico de Valerius Korr:
    /// - Constrói o poleiro 3D na borda oeste e o colchão orgânico de palha/areia no vale abaixo (sem bloqueio de colisão).
    /// - Executa a coreografia completa: impulso → voo de águia (câmera lenta suave + FOV rush + fitas de vento + penas douradas)
    ///   → mortal grupado → rolamento na areia (impacto, poeira radial, shake sutil e áudio real) → postura heroica.
    /// - Devolve suavemente a câmera livre inteligente e traz parceiro/pet para junto do herói com total segurança.
    /// </summary>
    public sealed class LeapOfFaithController : MonoBehaviour
    {
        public const string ClipMale = "LeapOfFaith_Dive_M";
        public const string ClipFemale = "LeapOfFaith_Dive_F";

        public bool IsLeaping { get; private set; }
        public LeapOfFaithPerchInteractable Perch { get; private set; }

        private LeapOfFaithTrajectoryConfig _activeCfg;
        private Transform _heroActor;
        private HeroAnimationController _heroAnim;
        private Camera _cam;
        private float _heroFootOffsetY;
        private float _elapsed;
        private float _baseFov = 55f;
        private bool _fovCaptured;
        private bool _appliedTimeScale;
        private bool _firedLaunchVfx;
        private bool _firedMidWindSfx;
        private bool _firedLandingImpact;
        private bool _firedRollPuff;
        private bool _oldAllowAutoHolster = true;
        private CharacterWeaponAttachmentController _weaponCtrl;
        private Action<Vector3, float> _onComplete;

        private readonly List<GameObject> _tempVfxObjects = new List<GameObject>();
        private TrailRenderer _leftWingTrail;
        private TrailRenderer _rightWingTrail;
        private ParticleSystem _diveFeathersPs;
        private AudioSource _audioSource;

        private static Texture2D _cachedWoodTex;
        private static Texture2D _cachedStrawTex;
        private static Texture2D _cachedFeatherTex;
        private static Texture2D _cachedEagleRuneTex;
        private static Texture2D _cachedLandingRingTex;
        private static Texture2D _cachedShockwaveTex;
        private static Material _cachedWindTrailMat;
        private static Material _cachedFeatherMat;
        private static Material _cachedWindMoteMat;
        private static Material _cachedSandCloudMat;

        private void Awake()
        {
            _audioSource = gameObject.GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
                _audioSource.spatialBlend = 0f;
            }
        }

        private void Update()
        {
            if (Perch != null)
                Perch.TickAmbient(Time.unscaledDeltaTime);
        }

        private void OnDisable() => AbortAndCleanup();
        private void OnDestroy() => AbortAndCleanup();

        public void EnsureBuiltOnHill(Transform hillRoot, Func<Vector3, float> sampleValleyGroundY)
        {
            if (hillRoot == null) return;

            var existingPerch = hillRoot.Find(LeapOfFaithPerchInteractable.PerchObjectName);
            if (existingPerch != null)
            {
                Perch = existingPerch.GetComponent<LeapOfFaithPerchInteractable>();
                if (Perch != null) return;
            }

            float landY = LeapOfFaithRules.DefaultLandingY;
            if (sampleValleyGroundY != null)
            {
                float sy = sampleValleyGroundY(new Vector3(LeapOfFaithRules.DefaultLandingX, LeapOfFaithRules.DefaultLandingY, LeapOfFaithRules.DefaultLandingZ));
                if (!float.IsNaN(sy) && !float.IsInfinity(sy) && sy > -20f && sy < 20f)
                    landY = sy;
            }
            var cfg = LeapOfFaithRules.CreateDefaultValeriusWestEdge(landY);

            Perch = BuildPerchVisual(hillRoot, cfg);
            BuildLandingPadVisual(hillRoot, cfg);
        }

        public bool CanInteractFrom(Vector3 heroPos)
        {
            if (IsLeaping || Perch == null || !Perch.gameObject.activeInHierarchy) return false;
            Vector3 p = Perch.transform.position;
            return LeapOfFaithRules.CanShowPrompt(
                heroPos.x, heroPos.y, heroPos.z,
                p.x, p.y, p.z,
                Perch.Config.PromptRadiusMeters,
                Perch.Config.MinHeroPlateauYOffset);
        }

        public bool BeginLeap(
            Transform heroActor,
            HeroAnimationController heroAnim,
            float heroFootOffsetY,
            bool isFemale,
            Camera cam,
            Func<Vector3, float> sampleValleyGroundY,
            Action<Vector3, float> onComplete)
        {
            if (IsLeaping || heroActor == null || Perch == null) return false;
            if (heroAnim != null && heroAnim.IsDead) return false;

            // Recalcula o Y exato do chão abaixo no instante do salto
            float landY = Perch.Config.EndY;
            if (sampleValleyGroundY != null)
            {
                float sy = sampleValleyGroundY(new Vector3(Perch.Config.EndX, landY, Perch.Config.EndZ));
                if (!float.IsNaN(sy) && !float.IsInfinity(sy) && sy > -20f && sy < 20f)
                    landY = sy;
            }
            _activeCfg = new LeapOfFaithTrajectoryConfig(
                Perch.Config.StartX,
                Perch.Config.StartY,
                Perch.Config.StartZ,
                Perch.Config.EndX,
                landY,
                Perch.Config.EndZ,
                Perch.Config.ApexHeightAboveStart,
                Perch.Config.TotalDurationSeconds,
                Perch.Config.AirborneEndNormalized,
                Perch.Config.RollSlideMeters,
                Perch.Config.PromptRadiusMeters,
                Perch.Config.MinHeroPlateauYOffset);

            _heroActor = heroActor;
            _heroAnim = heroAnim;
            _heroFootOffsetY = heroFootOffsetY;
            _cam = cam;
            _onComplete = onComplete;

            _elapsed = 0f;
            _firedLaunchVfx = false;
            _firedMidWindSfx = false;
            _firedLandingImpact = false;
            _firedRollPuff = false;

            if (_cam != null)
            {
                _baseFov = _cam.fieldOfView;
                _fovCaptured = true;
            }

            // Mantém armas embainhadas (costas/cintura) para silhueta limpa de Assassin's Creed
            _weaponCtrl = heroActor.GetComponentInChildren<CharacterWeaponAttachmentController>(true);
            if (_weaponCtrl != null)
            {
                _oldAllowAutoHolster = _weaponCtrl.AllowAutoHolster;
                _weaponCtrl.SetWeaponsHolstered(true);
            }

            // Orienta o herói perfeitamente para o oeste (-X) na base da prancha
            float launchYaw = LeapOfFaithRules.ResolveLaunchYawDegrees(_activeCfg.StartX, _activeCfg.StartZ, _activeCfg.EndX, _activeCfg.EndZ);
            _heroActor.position = new Vector3(_activeCfg.StartX, _activeCfg.StartY + _heroFootOffsetY, _activeCfg.StartZ);
            _heroActor.rotation = Quaternion.Euler(0f, launchYaw, 0f);

            if (_heroAnim != null)
            {
                _heroAnim.ForceHolsterWeaponsDuringOverride = true;
                string preferred = isFemale ? ClipFemale : ClipMale;
                string fallback = isFemale ? ClipMale : ClipFemale;
                if (!_heroAnim.PlayCinematicOneShot(preferred, _activeCfg.TotalDurationSeconds + 0.15f, blendSeconds: 0.09f))
                {
                    if (!_heroAnim.PlayCinematicOneShot(fallback, _activeCfg.TotalDurationSeconds + 0.15f, blendSeconds: 0.09f))
                        _heroAnim.TriggerJump(isRunning: true);
                }
            }

            AttachDiveWingTrails();
            PlaySfx("Audio/SFX/hero/sfx_hero_dodge_01", 0.65f, 0.96f);
            PlaySfx("Audio/SFX/skills/sfx_skills_cast_cosmic_01", 0.34f, 1.15f);

            IsLeaping = true;
            return true;
        }

        public void TickLeap(float unscaledDt)
        {
            if (!IsLeaping) return;
            if (_heroActor == null)
            {
                AbortAndCleanup();
                return;
            }

            float dt = Mathf.Clamp(unscaledDt, 0f, 0.05f);
            _elapsed += dt;
            float u = Mathf.Clamp01(_elapsed / _activeCfg.TotalDurationSeconds);

            // Câmera lenta cinematográfica suave no ápice do voo de águia (sem brigar com hit-stop global)
            if (!HD2DCameraRig.IsGlobalHitStopActive)
            {
                float ts = LeapOfFaithRules.EvaluateTimeScale(u);
                Time.timeScale = ts;
                _appliedTimeScale = true;
            }

            // Atualiza posição exata do herói no arco balístico + rolamento final
            LeapOfFaithRules.EvaluatePosition(_activeCfg, u, out float hx, out float hy, out float hz);
            float launchYaw = LeapOfFaithRules.ResolveLaunchYawDegrees(_activeCfg.StartX, _activeCfg.StartZ, _activeCfg.EndX, _activeCfg.EndZ);
            _heroActor.position = new Vector3(hx, hy + _heroFootOffsetY, hz);
            _heroActor.rotation = Quaternion.Euler(0f, launchYaw, 0f);

            // Eventos sincronizados com os beats icônicos
            if (!_firedLaunchVfx && u >= 0.09f)
            {
                _firedLaunchVfx = true;
                SpawnLaunchFeatherBurst(new Vector3(_activeCfg.StartX, _activeCfg.StartY + 0.12f, _activeCfg.StartZ));
                StartDiveFeatherTrail();
            }

            if (!_firedMidWindSfx && u >= 0.22f)
            {
                _firedMidWindSfx = true;
                PlaySfx("Audio/SFX/skills/sfx_skills_area_cosmic_01", 0.26f, 0.88f);
            }

            if (_leftWingTrail != null && u >= 0.56f) _leftWingTrail.emitting = false;
            if (_rightWingTrail != null && u >= 0.56f) _rightWingTrail.emitting = false;

            if (_diveFeathersPs != null)
            {
                _diveFeathersPs.transform.position = new Vector3(hx, hy + 0.95f, hz);
                if (u >= 0.68f) _diveFeathersPs.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }

            if (!_firedLandingImpact && u >= _activeCfg.AirborneEndNormalized)
            {
                _firedLandingImpact = true;
                SpawnLandingImpactVfx(new Vector3(hx, _activeCfg.EndY + 0.06f, hz));
                PlaySfx("Audio/SFX/skills/sfx_skills_area_earth_01", 0.65f, 0.88f);
                PlaySfx("Audio/SFX/hero/sfx_hero_dodge_02", 0.55f, 0.96f);
            }

            if (!_firedRollPuff && u >= 0.80f)
            {
                _firedRollPuff = true;
                SpawnRollDustPuff(new Vector3(_activeCfg.EndX, _activeCfg.EndY + 0.10f, _activeCfg.EndZ));
            }

            // Câmera cinematográfica pelo flanco aberto sul + FOV rush + tremor sutil no pouso
            if (_cam != null)
            {
                LeapOfFaithRules.EvaluateCameraPose(_activeCfg, u, hx, hy, hz,
                    out float cx, out float cy, out float cz,
                    out float lx, out float ly, out float lz);

                float shake = LeapOfFaithRules.EvaluateCameraShake(u, _activeCfg.AirborneEndNormalized);
                Vector3 shakeOffset = shake > 0.0005f
                    ? new Vector3(
                        Mathf.Sin(_elapsed * 58f) * shake,
                        Mathf.Cos(_elapsed * 71f) * shake * 0.7f,
                        Mathf.Sin(_elapsed * 43f + 1.1f) * shake * 0.5f)
                    : Vector3.zero;

                _cam.transform.position = new Vector3(cx, cy, cz) + shakeOffset;
                _cam.transform.LookAt(new Vector3(lx, ly, lz));
                _cam.fieldOfView = _baseFov + LeapOfFaithRules.EvaluateFovDelta(u);
            }

            if (u >= 1.0f)
                FinishLeap();
        }

        private void FinishLeap()
        {
            Vector3 endPos = new Vector3(_activeCfg.EndX, _activeCfg.EndY, _activeCfg.EndZ);
            float endYaw = LeapOfFaithRules.ResolveLaunchYawDegrees(_activeCfg.StartX, _activeCfg.StartZ, _activeCfg.EndX, _activeCfg.EndZ);
            var callback = _onComplete;
            _onComplete = null;

            CleanupState(restoreHeroToEnd: true, endPos: endPos, endYaw: endYaw);
            callback?.Invoke(endPos, endYaw);
        }

        public void AbortAndCleanup()
        {
            if (!IsLeaping && !_appliedTimeScale && !_fovCaptured && _tempVfxObjects.Count == 0)
                return;
            _onComplete = null;
            CleanupState(restoreHeroToEnd: false, endPos: Vector3.zero, endYaw: 0f);
        }

        private void CleanupState(bool restoreHeroToEnd, Vector3 endPos, float endYaw)
        {
            IsLeaping = false;

            if (_appliedTimeScale && !HD2DCameraRig.IsGlobalHitStopActive)
                Time.timeScale = 1.0f;
            _appliedTimeScale = false;

            if (_cam != null && _fovCaptured)
                _cam.fieldOfView = _baseFov;
            _fovCaptured = false;

            if (_heroActor != null && restoreHeroToEnd)
            {
                _heroActor.position = new Vector3(endPos.x, endPos.y + _heroFootOffsetY, endPos.z);
                _heroActor.rotation = Quaternion.Euler(0f, endYaw, 0f);
            }

            if (_heroAnim != null)
                _heroAnim.ClearCinematicOneShot(0.18f);

            if (_weaponCtrl != null)
                _weaponCtrl.AllowAutoHolster = _oldAllowAutoHolster;

            if (_leftWingTrail != null) { Destroy(_leftWingTrail.gameObject); _leftWingTrail = null; }
            if (_rightWingTrail != null) { Destroy(_rightWingTrail.gameObject); _rightWingTrail = null; }
            if (_diveFeathersPs != null) { Destroy(_diveFeathersPs.gameObject, 1.4f); _diveFeathersPs = null; }

            for (int i = _tempVfxObjects.Count - 1; i >= 0; i--)
            {
                var go = _tempVfxObjects[i];
                if (go != null) Destroy(go);
            }
            _tempVfxObjects.Clear();
        }

        // =========================================================================
        // AUDIO
        // =========================================================================
        private void PlaySfx(string resourcePath, float volume, float pitch)
        {
            if (_audioSource == null) return;
            var clip = Resources.Load<AudioClip>(resourcePath);
            if (clip == null) return;
            _audioSource.pitch = pitch;
            _audioSource.PlayOneShot(clip, volume);
        }

        // =========================================================================
        // RUNTIME LEAP VFX (fitas de vento, penas douradas, onda de choque e poeira)
        // =========================================================================
        private void AttachDiveWingTrails()
        {
            if (_heroActor == null) return;
            Transform lh = FindBoneBySuffix(_heroActor, "LeftHand");
            Transform rh = FindBoneBySuffix(_heroActor, "RightHand");
            Material mat = GetWindTrailMaterial();
            if (lh != null) _leftWingTrail = CreateWingTrail(lh, mat);
            if (rh != null) _rightWingTrail = CreateWingTrail(rh, mat);
        }

        private static TrailRenderer CreateWingTrail(Transform hand, Material mat)
        {
            var go = new GameObject("VFX_LeapWingTrail");
            go.transform.SetParent(hand, false);
            go.transform.localPosition = Vector3.zero;
            var tr = go.AddComponent<TrailRenderer>();
            tr.sharedMaterial = mat;
            tr.time = 0.36f;
            tr.minVertexDistance = 0.08f;
            tr.startWidth = 0.14f;
            tr.endWidth = 0.01f;
            tr.numCornerVertices = 2;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.95f, 0.98f, 1.0f), 0f), new GradientColorKey(new Color(0.98f, 0.80f, 0.36f), 0.5f), new GradientColorKey(new Color(0.32f, 0.85f, 1.0f), 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.45f, 0.45f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = g;
            return tr;
        }

        private void StartDiveFeatherTrail()
        {
            var go = new GameObject("VFX_LeapDiveFeathers");
            go.transform.position = new Vector3(_activeCfg.StartX, _activeCfg.StartY + 0.6f, _activeCfg.StartZ);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.96f, 0.82f, 0.95f), new Color(1.0f, 0.78f, 0.34f, 0.85f));
            main.gravityModifier = 0.06f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            var em = ps.emission;
            em.rateOverTime = 26f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.55f;
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-2.4f, 2.4f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.75f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.alignment = ParticleSystemRenderSpace.View;
            psr.sharedMaterial = GetFeatherMaterial();
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            ps.Play();
            _diveFeathersPs = ps;
        }

        private void SpawnLaunchFeatherBurst(Vector3 pos)
        {
            SpawnFeatherBurstOneShot(pos, count: 16, speedMin: 1.4f, speedMax: 3.4f, lifetime: 1.7f);
            SpawnDustRingOneShot(pos + Vector3.down * 0.04f, new Color(1.0f, 0.84f, 0.42f, 0.72f), startScale: 0.7f, endScale: 2.8f, duration: 0.55f);
        }

        private void SpawnLandingImpactVfx(Vector3 pos)
        {
            SpawnDustRingOneShot(pos, new Color(0.98f, 0.86f, 0.52f, 0.85f), startScale: 0.9f, endScale: 5.2f, duration: 0.65f);
            SpawnFeatherBurstOneShot(pos + Vector3.up * 0.25f, count: 24, speedMin: 2.2f, speedMax: 5.2f, lifetime: 2.1f);
            SpawnSandCloudBurst(pos, count: 28, speedMin: 1.6f, speedMax: 4.5f, startSize: 0.55f);
        }

        private void SpawnRollDustPuff(Vector3 pos)
        {
            SpawnSandCloudBurst(pos, count: 12, speedMin: 0.7f, speedMax: 2.1f, startSize: 0.42f);
        }

        private void SpawnFeatherBurstOneShot(Vector3 pos, int count, float speedMin, float speedMax, float lifetime)
        {
            var go = new GameObject("VFX_LeapFeatherBurst");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.duration = lifetime;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.55f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.28f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.96f, 0.84f, 0.95f), new Color(1.0f, 0.76f, 0.28f, 0.90f));
            main.gravityModifier = 0.08f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Hemisphere;
            sh.radius = 0.45f;
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-3.0f, 3.0f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.65f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.alignment = ParticleSystemRenderSpace.View;
            psr.sharedMaterial = GetFeatherMaterial();
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            ps.Play();
            Destroy(go, lifetime + 0.5f);
        }

        private void SpawnSandCloudBurst(Vector3 pos, int count, float speedMin, float speedMax, float startSize)
        {
            var go = new GameObject("VFX_LeapSandCloud");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.duration = 1.25f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.25f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(startSize * 0.7f, startSize * 1.4f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.86f, 0.72f, 0.48f, 0.52f), new Color(0.72f, 0.58f, 0.36f, 0.40f));
            main.gravityModifier = 0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = 0.55f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 2.2f)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0.65f, 0f), new GradientAlphaKey(0.35f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.alignment = ParticleSystemRenderSpace.View;
            psr.sharedMaterial = GetSandCloudMaterial();
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            ps.Play();
            Destroy(go, 1.8f);
        }

        private void SpawnDustRingOneShot(Vector3 pos, Color color, float startScale, float endScale, float duration)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "VFX_LeapShockRing";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = Vector3.one * startScale;
            var mr = go.GetComponent<MeshRenderer>();
            var mat = CreateParticleMaterial("LeapShockRing_Mat", GetShockwaveTexture(), additive: true, doubleSided: true, queueOffset: 20);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var anim = go.AddComponent<ExpandingRingFx>();
            anim.Init(mat, color, startScale, endScale, duration);
        }

        private sealed class ExpandingRingFx : MonoBehaviour
        {
            private Material _mat;
            private Color _baseCol;
            private float _s0, _s1, _dur, _t;

            public void Init(Material mat, Color col, float s0, float s1, float dur)
            {
                _mat = mat; _baseCol = col; _s0 = s0; _s1 = s1; _dur = Mathf.Max(0.1f, dur);
            }

            private void Update()
            {
                _t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(_t / _dur);
                float ease = 1f - (1f - u) * (1f - u);
                transform.localScale = Vector3.one * Mathf.Lerp(_s0, _s1, ease);
                if (_mat != null)
                {
                    Color c = _baseCol;
                    c.a = _baseCol.a * (1f - u) * (1f - u);
                    if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", c);
                    if (_mat.HasProperty("_Color")) _mat.SetColor("_Color", c);
                }
                if (u >= 1f) Destroy(gameObject);
            }
        }

        private static Transform FindBoneBySuffix(Transform root, string suffix)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    return t;
            }
            return null;
        }

        // =========================================================================
        // 3D LANDMARKS: POLEIRO DE SALTO + COLCHÃO ORGÂNICO NO VALE
        // =========================================================================
        private static LeapOfFaithPerchInteractable BuildPerchVisual(Transform hillRoot, LeapOfFaithTrajectoryConfig cfg)
        {
            var root = new GameObject(LeapOfFaithPerchInteractable.PerchObjectName);
            root.transform.SetParent(hillRoot, false);
            root.transform.position = new Vector3(LeapOfFaithRules.DefaultPerchX, LeapOfFaithRules.DefaultPerchY, LeapOfFaithRules.DefaultPerchZ);
            // Local +Z aponta para Oeste (-X) = direção do salto!
            root.transform.rotation = Quaternion.Euler(0f, LeapOfFaithRules.DefaultLaunchYawDegrees, 0f);

            Material woodMat = CreateLitMaterial("LeapPerch_Wood", GetWoodTexture(), new Color(0.54f, 0.36f, 0.22f), metallic: 0.0f, smoothness: 0.24f);
            Material stoneMat = CreateLitMaterial("LeapPerch_Stone", Resources.Load<Texture2D>("Textures/KharDun/ZoneA/zoneA_soil_albedo"), new Color(0.46f, 0.38f, 0.32f), metallic: 0.0f, smoothness: 0.14f);
            Material bronzeMat = CreateLitMaterial("LeapPerch_Bronze", null, new Color(0.76f, 0.56f, 0.24f), metallic: 0.88f, smoothness: 0.56f);
            Material clothMat = CreateLitMaterial("LeapPerch_Cloth", null, new Color(0.78f, 0.18f, 0.16f), metallic: 0.05f, smoothness: 0.28f);
            Material glowCyanMat = CreateEmissiveMaterial("LeapPerch_CrystalGlow", new Color(0.32f, 0.90f, 1.0f), new Color(1.0f, 0.78f, 0.30f));

            // 1. Dois blocos-âncora de pedra chumbados na borda do penhasco (atrás do salto: local z <= 0)
            MakeBox(root.transform, "AnchorStone_L", new Vector3(-0.52f, -0.18f, -0.52f), new Vector3(0.42f, 0.52f, 0.78f), stoneMat);
            MakeBox(root.transform, "AnchorStone_R", new Vector3( 0.52f, -0.18f, -0.52f), new Vector3(0.42f, 0.52f, 0.78f), stoneMat);

            // 2. Prancha chanfrada de madeira projetando-se 1,20 m sobre o abismo (topo exato em local y = +0,04 m = 6,34 m!)
            MakeBox(root.transform, "Plank_Main", new Vector3(0f, -0.025f, 0.22f), new Vector3(0.86f, 0.13f, 2.15f), woodMat);
            MakeBox(root.transform, "Plank_Rail_L", new Vector3(-0.40f, 0.035f, 0.20f), new Vector3(0.08f, 0.07f, 2.08f), bronzeMat);
            MakeBox(root.transform, "Plank_Rail_R", new Vector3( 0.40f, 0.035f, 0.20f), new Vector3(0.08f, 0.07f, 2.08f), bronzeMat);
            // Cintas de bronze parafusadas
            MakeBox(root.transform, "BronzeStrap_Base", new Vector3(0f, -0.015f, -0.45f), new Vector3(0.92f, 0.15f, 0.14f), bronzeMat);
            MakeBox(root.transform, "BronzeStrap_Lip",  new Vector3(0f, -0.015f,  0.30f), new Vector3(0.92f, 0.15f, 0.14f), bronzeMat);
            MakeBox(root.transform, "BronzeCap_Tip",    new Vector3(0f, -0.025f,  1.26f), new Vector3(0.90f, 0.14f, 0.12f), bronzeMat);

            // 3. Mãos-francesas diagonais sustentando a prancha no barranco
            var braceL = MakeBox(root.transform, "SupportBrace_L", new Vector3(-0.28f, -0.46f, 0.35f), new Vector3(0.14f, 0.14f, 1.35f), woodMat);
            braceL.transform.localRotation = Quaternion.Euler(-42f, 0f, 0f);
            var braceR = MakeBox(root.transform, "SupportBrace_R", new Vector3( 0.28f, -0.46f, 0.35f), new Vector3(0.14f, 0.14f, 1.35f), woodMat);
            braceR.transform.localRotation = Quaternion.Euler(-42f, 0f, 0f);

            // 4. Balizas laterais de bronze + cristais âmbar-ciano suaves (moldura épica do salto!)
            Light lightL = BuildLanternPost(root.transform, "LanternPost_L", new Vector3(-0.62f, 0f, -0.18f), bronzeMat, glowCyanMat);
            Light lightR = BuildLanternPost(root.transform, "LanternPost_R", new Vector3( 0.62f, 0f, -0.18f), bronzeMat, glowCyanMat);

            // 5. Estandarte dourado-carmesim pendurado sob a ponta da prancha, ondulando no vento
            var pennantPivot = new GameObject("PennantPivot").transform;
            pennantPivot.SetParent(root.transform, false);
            pennantPivot.localPosition = new Vector3(0f, -0.085f, 1.24f);
            var pennantMesh = BuildPennantMesh();
            var pennantGo = new GameObject("LeapPerch_Pennant");
            pennantGo.transform.SetParent(pennantPivot, false);
            pennantGo.AddComponent<MeshFilter>().sharedMesh = pennantMesh;
            var pennantMr = pennantGo.AddComponent<MeshRenderer>();
            pennantMr.sharedMaterial = clothMat;
            pennantMr.shadowCastingMode = ShadowCastingMode.On;

            // 6. Selo rúnico de águia Anu rente ao convés (apontando para o salto)
            var runeGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            runeGo.name = "LeapPerch_EagleRune";
            Destroy(runeGo.GetComponent<Collider>());
            runeGo.transform.SetParent(root.transform, false);
            runeGo.transform.localPosition = new Vector3(0f, 0.048f, 0.56f);
            runeGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            runeGo.transform.localScale = new Vector3(0.84f, 1.15f, 1f);
            var runeMr = runeGo.GetComponent<MeshRenderer>();
            var runeMat = CreateParticleMaterial("LeapPerch_RuneMat", GetEagleRuneTexture(), additive: true, doubleSided: true, queueOffset: 18);
            var runeCol = new Color(1.0f, 0.86f, 0.48f, 0.62f);
            if (runeMat.HasProperty("_BaseColor")) runeMat.SetColor("_BaseColor", runeCol);
            if (runeMat.HasProperty("_Color")) runeMat.SetColor("_Color", runeCol);
            runeMr.sharedMaterial = runeMat;
            runeMr.shadowCastingMode = ShadowCastingMode.Off;
            runeMr.receiveShadows = false;

            // 7. Penas douradas delicadas + motes de vento/luz suaves subindo pela beira do abismo
            BuildAmbientFeathers(root.transform, new Vector3(0f, 0.28f, 0.92f), rate: 1.6f, radius: 0.68f);
            BuildAmbientWindMotes(root.transform, new Vector3(0f, 0.22f, 0.62f), rate: 4.5f, radius: 0.82f);

            var comp = root.AddComponent<LeapOfFaithPerchInteractable>();
            comp.Config = cfg;
            comp.PennantTransform = pennantPivot;
            comp.RuneDecalRenderer = runeMr;
            comp.LeftLanternLight = lightL;
            comp.RightLanternLight = lightR;
            return comp;
        }

        private static void BuildLandingPadVisual(Transform hillRoot, LeapOfFaithTrajectoryConfig cfg)
        {
            var padRoot = new GameObject(LeapOfFaithPerchInteractable.LandingObjectName);
            padRoot.transform.SetParent(hillRoot, false);
            padRoot.transform.position = new Vector3(cfg.EndX, cfg.EndY, cfg.EndZ);

            Material strawMat = CreateLitMaterial("LeapLanding_Straw", GetStrawTexture(), new Color(0.82f, 0.66f, 0.36f), metallic: 0.0f, smoothness: 0.08f);
            Material rockMat = CreateLitMaterial("LeapLanding_BorderStone", Resources.Load<Texture2D>("Textures/KharDun/ZoneA/zoneA_soil_albedo"), new Color(0.45f, 0.38f, 0.31f), metallic: 0.0f, smoothness: 0.14f);

            // Colchão orgânico achatado de palha/areia (fofo, baixo, sem colisor para não bloquear caminhada!)
            var mound = new GameObject("HayCushionMound");
            mound.transform.SetParent(padRoot.transform, false);
            mound.AddComponent<MeshFilter>().sharedMesh = BuildOrganicCushionMesh(radiusX: 2.15f, radiusZ: 1.85f, height: 0.28f);
            var moundMr = mound.AddComponent<MeshRenderer>();
            moundMr.sharedMaterial = strawMat;
            moundMr.receiveShadows = true;
            moundMr.shadowCastingMode = ShadowCastingMode.On;

            // Pedras baixas de borda marcando a clareira de pouso com naturalidade
            int stones = 8;
            for (int i = 0; i < stones; i++)
            {
                float ang = (i / (float)stones) * Mathf.PI * 2f + 0.25f;
                Vector3 sp = new Vector3(Mathf.Cos(ang) * 2.15f, 0.04f, Mathf.Sin(ang) * 1.88f);
                var st = MakeBox(padRoot.transform, $"PadStone_{i}", sp, new Vector3(0.42f + (i % 2) * 0.12f, 0.18f, 0.34f), rockMat);
                st.transform.localRotation = Quaternion.Euler(4f, ang * Mathf.Rad2Deg + 20f, 3f);
            }

            // Anel rúnico suave no chão (visível facilmente olhando de cima do penhasco!)
            var ringGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ringGo.name = "LeapLanding_TargetRing";
            Destroy(ringGo.GetComponent<Collider>());
            ringGo.transform.SetParent(padRoot.transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.035f, 0f);
            ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ringGo.transform.localScale = Vector3.one * 5.2f;
            var ringMr = ringGo.GetComponent<MeshRenderer>();
            var ringMat = CreateParticleMaterial("LeapLanding_RingMat", GetLandingRingTexture(), additive: true, doubleSided: true, queueOffset: 16);
            var ringCol = new Color(0.96f, 0.80f, 0.38f, 0.34f);
            if (ringMat.HasProperty("_BaseColor")) ringMat.SetColor("_BaseColor", ringCol);
            if (ringMat.HasProperty("_Color")) ringMat.SetColor("_Color", ringCol);
            ringMr.sharedMaterial = ringMat;
            ringMr.shadowCastingMode = ShadowCastingMode.Off;
            ringMr.receiveShadows = false;

            BuildAmbientFeathers(padRoot.transform, new Vector3(0f, 0.30f, 0f), rate: 1.1f, radius: 1.25f);
            BuildAmbientWindMotes(padRoot.transform, new Vector3(0f, 0.25f, 0f), rate: 2.2f, radius: 1.35f);
        }

        private static Light BuildLanternPost(Transform parent, string name, Vector3 localPos, Material bronzeMat, Material glowMat)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            MakeBox(g.transform, "Post", new Vector3(0f, 0.42f, 0f), new Vector3(0.09f, 0.84f, 0.09f), bronzeMat);
            MakeBox(g.transform, "Cap", new Vector3(0f, 0.90f, 0f), new Vector3(0.20f, 0.08f, 0.20f), bronzeMat);
            var crystal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crystal.name = "Crystal";
            Destroy(crystal.GetComponent<Collider>());
            crystal.transform.SetParent(g.transform, false);
            crystal.transform.localPosition = new Vector3(0f, 0.82f, 0f);
            crystal.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            crystal.transform.localScale = new Vector3(0.11f, 0.14f, 0.11f);
            crystal.GetComponent<MeshRenderer>().sharedMaterial = glowMat;

            var lGo = new GameObject("Light");
            lGo.transform.SetParent(g.transform, false);
            lGo.transform.localPosition = new Vector3(0f, 0.86f, 0f);
            var l = lGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.80f, 0.40f);
            l.intensity = 1.55f;
            l.range = 4.6f;
            l.shadows = LightShadows.None;
            return l;
        }

        private static void BuildAmbientFeathers(Transform parent, Vector3 localPos, float rate, float radius)
        {
            var go = new GameObject("VFX_AmbientFeathers");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.8f, 4.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.065f, 0.115f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.82f, 0.82f), new Color(1f, 0.82f, 0.44f, 0.68f));
            main.gravityModifier = -0.022f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 18;
            var em = ps.emission;
            em.rateOverTime = rate;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = radius;
            sh.rotation = new Vector3(90f, 0f, 0f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.18f;
            noise.frequency = 0.42f;
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f), new Keyframe(0.25f, 1.0f), new Keyframe(1f, 0.72f)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.88f, 0.18f), new GradientAlphaKey(0.62f, 0.72f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.alignment = ParticleSystemRenderSpace.View;
            psr.sharedMaterial = GetFeatherMaterial();
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            if (Application.isPlaying) ps.Play();
        }

        private static void BuildAmbientWindMotes(Transform parent, Vector3 localPos, float rate, float radius)
        {
            var go = new GameObject("VFX_AmbientWindMotes");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.9f, 3.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.028f, 0.058f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.94f, 0.74f, 0.72f), new Color(1f, 0.78f, 0.36f, 0.48f));
            main.gravityModifier = -0.042f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 24;
            var em = ps.emission;
            em.rateOverTime = rate;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = radius;
            sh.rotation = new Vector3(90f, 0f, 0f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.14f;
            noise.frequency = 0.55f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.22f), new GradientAlphaKey(0.45f, 0.72f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.alignment = ParticleSystemRenderSpace.View;
            psr.sharedMaterial = GetWindMoteMaterial();
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            if (Application.isPlaying) ps.Play();
        }

        private static GameObject MakeBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        private static Mesh BuildPennantMesh()
        {
            var v = new[]
            {
                new Vector3(-0.34f,  0.00f, 0f), new Vector3( 0.34f,  0.00f, 0f),
                new Vector3(-0.30f, -0.58f, 0.04f), new Vector3( 0.30f, -0.58f, 0.04f),
                new Vector3(-0.18f, -1.06f, 0.09f), new Vector3( 0.18f, -1.06f, 0.09f),
                new Vector3( 0.00f, -1.42f, 0.12f)
            };
            var uv = new[]
            {
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.05f, 0.6f), new Vector2(0.95f, 0.6f),
                new Vector2(0.2f, 0.25f), new Vector2(0.8f, 0.25f),
                new Vector2(0.5f, 0f)
            };
            var tris = new[]
            {
                0, 2, 1, 1, 2, 3,
                2, 4, 3, 3, 4, 5,
                4, 6, 5,
                0, 1, 2, 1, 3, 2,
                2, 3, 4, 3, 5, 4,
                4, 5, 6
            };
            var m = new Mesh { name = "LeapPerch_PennantMesh" };
            m.vertices = v; m.uv = uv; m.triangles = tris;
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildOrganicCushionMesh(float radiusX, float radiusZ, float height)
        {
            const int rings = 6, segs = 20;
            var verts = new List<Vector3> { new Vector3(0f, height, 0f) };
            var uvs = new List<Vector2> { new Vector2(0.5f, 0.5f) };
            var tris = new List<int>();
            for (int r = 1; r <= rings; r++)
            {
                float fr = r / (float)rings;
                for (int s = 0; s < segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    float wob = 1f + 0.08f * Mathf.Sin(a * 3f + 0.4f) + 0.05f * Mathf.Cos(a * 5f - 0.9f);
                    float x = Mathf.Cos(a) * radiusX * fr * wob;
                    float z = Mathf.Sin(a) * radiusZ * fr * wob;
                    float y = height * Mathf.Cos(fr * Mathf.PI * 0.5f) * (r == rings ? 0f : 1f);
                    if (r < rings) y += 0.025f * Mathf.Sin(a * 7f + r * 1.4f);
                    verts.Add(new Vector3(x, Mathf.Max(0f, y), z));
                    uvs.Add(new Vector2(0.5f + x / (radiusX * 2f), 0.5f + z / (radiusZ * 2f)));
                }
            }
            for (int s = 0; s < segs; s++)
            {
                int next = (s + 1) % segs;
                tris.Add(0); tris.Add(1 + next); tris.Add(1 + s);
            }
            for (int r = 1; r < rings; r++)
            {
                int b0 = 1 + (r - 1) * segs;
                int b1 = 1 + r * segs;
                for (int s = 0; s < segs; s++)
                {
                    int n = (s + 1) % segs;
                    tris.Add(b0 + s); tris.Add(b0 + n); tris.Add(b1 + s);
                    tris.Add(b0 + n); tris.Add(b1 + n); tris.Add(b1 + s);
                }
            }
            var m = new Mesh { name = "LeapLanding_CushionMesh" };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // =========================================================================
        // MATERIAIS & TEXTURAS PROCEDURAIS (100% livres de shader rosa/erro!)
        // =========================================================================
        private static Material CreateLitMaterial(string name, Texture2D tex, Color baseCol, float metallic, float smoothness)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = name };
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        private static Material CreateEmissiveMaterial(string name, Color baseCol, Color emissiveCol)
        {
            var m = CreateLitMaterial(name, null, baseCol, 0.1f, 0.85f);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emissiveCol * 2.2f);
            }
            return m;
        }

        private static Shader ResolveParticleShader()
        {
            var tmpl = Resources.Load<Material>("VFX/SkillVfxAdditive");
            if (tmpl != null && tmpl.shader != null && tmpl.shader.isSupported)
                return tmpl.shader;
            return Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");
        }

        private static void ConfigureTransparentMaterial(Material mat, bool additive, bool doubleSided, int queueOffset)
        {
            if (mat == null) return;
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_BlendOp")) mat.SetFloat("_BlendOp", (float)BlendOp.Add);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)(doubleSided ? CullMode.Off : CullMode.Back));
            if (mat.HasProperty("_ColorMode")) mat.SetFloat("_ColorMode", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_BLENDMODE_MULTIPLY");
            mat.DisableKeyword("_COLOROVERLAY_ON");
            mat.DisableKeyword("_COLORCOLOR_ON");
            if (additive) mat.EnableKeyword("_BLENDMODE_ADD");
            else mat.DisableKeyword("_BLENDMODE_ADD");
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.SetShaderPassEnabled("ShadowCaster", false);
            mat.renderQueue = (int)RenderQueue.Transparent + queueOffset;
        }

        private static Material CreateParticleMaterial(string name, Texture2D tex, bool additive, bool doubleSided, int queueOffset)
        {
            var sh = ResolveParticleShader();
            var m = new Material(sh) { name = name };
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            ConfigureTransparentMaterial(m, additive, doubleSided, queueOffset);
            return m;
        }

        private static Material GetFeatherMaterial()
        {
            if (_cachedFeatherMat != null) return _cachedFeatherMat;
            return _cachedFeatherMat = CreateParticleMaterial("LeapParticle_FeatherAlpha", GetFeatherTexture(), additive: false, doubleSided: true, queueOffset: 12);
        }

        private static Material GetWindMoteMaterial()
        {
            if (_cachedWindMoteMat != null) return _cachedWindMoteMat;
            return _cachedWindMoteMat = CreateParticleMaterial("LeapParticle_WindMoteAdd", AetherMagicArtEffect3DController.GetSoftGlowTexture(), additive: true, doubleSided: true, queueOffset: 22);
        }

        private static Material GetSandCloudMaterial()
        {
            if (_cachedSandCloudMat != null) return _cachedSandCloudMat;
            return _cachedSandCloudMat = CreateParticleMaterial("LeapParticle_SandCloudAlpha", AetherMagicArtEffect3DController.GetSoftGlowTexture(), additive: false, doubleSided: true, queueOffset: 10);
        }

        private static Material GetWindTrailMaterial()
        {
            if (_cachedWindTrailMat != null) return _cachedWindTrailMat;
            var tex = Resources.Load<Texture2D>("Textures/VFX/vfx_01b_pierce_streak") ?? AetherMagicArtEffect3DController.GetSoftGlowTexture();
            return _cachedWindTrailMat = CreateParticleMaterial("Leap_WingTrailMat", tex, additive: true, doubleSided: true, queueOffset: 24);
        }

        private static Texture2D GetWoodTexture()
        {
            if (_cachedWoodTex != null) return _cachedWoodTex;
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "LeapWoodTex", wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = x / (float)S, v = y / (float)S;
                float grain = Mathf.PerlinNoise(u * 14f, v * 2.5f) * 0.55f + Mathf.Sin(u * 55f + Mathf.PerlinNoise(u * 4f, v * 4f) * 5f) * 0.22f;
                float shade = Mathf.Clamp01(0.45f + grain * 0.45f);
                px[y * S + x] = new Color32((byte)(shade * 178), (byte)(shade * 124), (byte)(shade * 82), 255);
            }
            tex.SetPixels32(px); tex.Apply(true, true);
            return _cachedWoodTex = tex;
        }

        private static Texture2D GetStrawTexture()
        {
            if (_cachedStrawTex != null) return _cachedStrawTex;
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "LeapStrawTex", wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = x / (float)S, v = y / (float)S;
                float h1 = Mathf.PerlinNoise(u * 26f, v * 5f);
                float h2 = Mathf.PerlinNoise(u * 6f + 12f, v * 24f + 7f);
                float b = Mathf.Clamp01(0.48f + (h1 * 0.35f + h2 * 0.25f) * 0.55f);
                px[y * S + x] = new Color32((byte)(b * 238), (byte)(b * 194), (byte)(b * 108), 255);
            }
            tex.SetPixels32(px); tex.Apply(true, true);
            return _cachedStrawTex = tex;
        }

        private static float SmoothRange(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static Texture2D GetFeatherTexture()
        {
            if (_cachedFeatherTex != null) return _cachedFeatherTex;
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "LeapFeatherTex", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S * 2f - 1f;
                float v = (y + 0.5f) / S * 2f - 1f;
                // Pena esguia e curva com margem 100% transparente (zero borda quadrada)
                float spineX = 0.14f * v * v - 0.04f;
                float absV = Mathf.Abs(v);
                float tipFade = 1f - SmoothRange(0.62f, 0.88f, absV);
                float widthProfile = Mathf.Lerp(0.015f, 0.24f, Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v - 0.06f) / 0.82f), 0.72f));
                float d = Mathf.Abs(u - spineX);
                float barb = 0.86f + 0.14f * Mathf.Sin((v - d * 1.45f) * 46f);
                float vaneMask = Mathf.Clamp01(1f - Mathf.Pow(d / Mathf.Max(0.018f, widthProfile), 2.2f)) * tipFade * barb;
                // Haste central fina (ráquis) indo da ponta até a base
                float quill = Mathf.Exp(-Mathf.Pow(d * 34f, 2f)) * (1f - SmoothRange(0.76f, 0.90f, absV));
                float a = Mathf.Clamp01(Mathf.Max(vaneMask, quill * 0.92f));
                float warm = Mathf.Clamp01((v + 0.85f) * 0.58f);
                float r = Mathf.Lerp(0.96f, 1.00f, warm) * (0.86f + 0.14f * quill);
                float g = Mathf.Lerp(0.74f, 0.95f, warm) * (0.84f + 0.16f * quill);
                float b = Mathf.Lerp(0.36f, 0.78f, warm) * (0.80f + 0.20f * quill);
                byte rb = (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255);
                byte gb = (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255);
                byte bb = (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255);
                byte ab = (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255);
                px[y * S + x] = new Color32(rb, gb, bb, ab);
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            return _cachedFeatherTex = tex;
        }

        private static Texture2D GetEagleRuneTexture()
        {
            if (_cachedEagleRuneTex != null) return _cachedEagleRuneTex;
            const int S = 256;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "LeapEagleRuneTex", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S * 2f - 1f;
                float v = (y + 0.5f) / S * 2f - 1f; // +1 = ponta do salto
                float ax = Mathf.Abs(u);
                float r = Mathf.Sqrt(u * u + v * v);
                // Três chevrons afunilados elegantes apontando para a borda (sem moldura retangular)
                float c1 = Mathf.Exp(-Mathf.Pow((v - (0.58f - ax * 0.92f)) * 16f, 2f)) * (1f - SmoothRange(0.46f, 0.70f, ax));
                float c2 = Mathf.Exp(-Mathf.Pow((v - (0.16f - ax * 0.92f)) * 17f, 2f)) * (1f - SmoothRange(0.38f, 0.62f, ax));
                float c3 = Mathf.Exp(-Mathf.Pow((v - (-0.26f - ax * 0.92f)) * 18f, 2f)) * (1f - SmoothRange(0.28f, 0.50f, ax));
                // Halo radial muito suave sob o chevron principal
                float coreGlow = Mathf.Exp(-r * r * 5.2f) * 0.16f * (1f - SmoothRange(0.65f, 0.95f, r));
                float edgeKill = 1f - SmoothRange(0.76f, 0.96f, Mathf.Max(ax, Mathf.Abs(v)));
                float a = Mathf.Clamp01((c1 + c2 * 0.78f + c3 * 0.55f + coreGlow) * edgeKill);
                // RGB pré-multiplicado pelo alpha: cantos estritamente (0,0,0,0), impossível virar placa amarela!
                px[y * S + x] = new Color32(
                    (byte)Mathf.RoundToInt(255f * a),
                    (byte)Mathf.RoundToInt(220f * a),
                    (byte)Mathf.RoundToInt(132f * a),
                    (byte)Mathf.RoundToInt(255f * a));
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            return _cachedEagleRuneTex = tex;
        }

        private static Texture2D GetLandingRingTexture()
        {
            if (_cachedLandingRingTex != null) return _cachedLandingRingTex;
            const int S = 256;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "LeapLandingRingTex", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S * 2f - 1f;
                float v = (y + 0.5f) / S * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float ang = Mathf.Atan2(v, u);
                float outer = Mathf.Exp(-Mathf.Pow((r - 0.84f) * 20f, 2f)) * (0.72f + 0.28f * Mathf.Cos(ang * 12f));
                float inner = Mathf.Exp(-Mathf.Pow((r - 0.62f) * 22f, 2f)) * 0.58f;
                float edgeKill = 1f - SmoothRange(0.90f, 0.99f, r);
                float a = Mathf.Clamp01((outer + inner) * edgeKill);
                // RGB pré-multiplicado: zero caixa mesmo em Blend One One
                px[y * S + x] = new Color32(
                    (byte)Mathf.RoundToInt(255f * a),
                    (byte)Mathf.RoundToInt(214f * a),
                    (byte)Mathf.RoundToInt(118f * a),
                    (byte)Mathf.RoundToInt(255f * a));
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            return _cachedLandingRingTex = tex;
        }

        private static Texture2D GetShockwaveTexture()
        {
            if (_cachedShockwaveTex != null) return _cachedShockwaveTex;
            const int S = 256;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "LeapShockwaveTex", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S * 2f - 1f;
                float v = (y + 0.5f) / S * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float ring = Mathf.Exp(-Mathf.Pow((r - 0.78f) * 14f, 2f));
                float inner = Mathf.Exp(-Mathf.Pow((r - 0.46f) * 10f, 2f)) * 0.35f;
                float edgeKill = 1f - SmoothRange(0.88f, 0.98f, r);
                float a = Mathf.Clamp01((ring + inner) * edgeKill);
                px[y * S + x] = new Color32(
                    (byte)Mathf.RoundToInt(255f * a),
                    (byte)Mathf.RoundToInt(238f * a),
                    (byte)Mathf.RoundToInt(192f * a),
                    (byte)Mathf.RoundToInt(255f * a));
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            return _cachedShockwaveTex = tex;
        }
    }
}
