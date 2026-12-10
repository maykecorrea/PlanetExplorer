using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Dá vida completa em tempo real ao NPC "O Anão" (Mercador &amp; Ferreiro) tanto na Nave-Mãe (Deck 2)
    /// quanto na Cidade do Koor (Khar-Dûn Cenário C):
    /// - Elimina 100% o congelamento em estátua (auto-revive em OnEnable, remove isStatic, mantém clip em loop real
    ///   alternando organicamente entre Negociando e Observando o balcão).
    /// - Camada viva em LateUpdate: respiração contínua do tronco, olhar suave acompanhando o Herói (Head + Neck + Spine2),
    ///   aceno/saudação sutil ao se aproximar e gesticulação viva durante diálogos/negócios.
    /// - Ambiente vivo da Oficina: brasas &amp; faíscas subindo da Bigorna + luz quente oscilante de forja +
    ///   brilho mágico suave no Balcão + reação de martelada com explosão de faíscas e SFX (`sfx_blacksmithforgehit`)
    ///   ao forjar, desmontar, fundir/engastar gemas ou reparar a Nave-Mãe!
    /// </summary>
    public sealed class DwarfBlacksmithLivingController : MonoBehaviour
    {
        public float LookAtRangeMeters = 6.8f;
        public float GreetRangeMeters = 4.4f;
        public float MaxHeadYawDegrees = 48f;
        public float MaxTorsoYawDegrees = 18f;

        private Transform _heroTarget;
        private Transform _anvilTransform;
        private Transform _counterTransform;
        private Action<string> _onGreetingToast;

        private HeroAnimationController _animCtrl;
        private Transform _spineBone;
        private Transform _chestBone;
        private Transform _neckBone;
        private Transform _headBone;
        private Transform _leftArmBone;
        private Transform _rightArmBone;
        private bool _bonesResolved;
        private bool _hasValidHumanoidAnim;

        private float _animTime;
        private float _cycleTimer;
        private bool _inLookingVariant;
        private float _currentLookYawDeg;
        private float _currentLookPitchDeg;
        private float _nodTimer;
        private float _workReactionTimer;
        private float _greetCooldown;
        private bool _heroWasNear;
        private int _greetingIndex;

        private ParticleSystem _anvilAmbientSparks;
        private ParticleSystem _anvilHeatGlow;
        private ParticleSystem _anvilBurstSparks;
        private Light _anvilForgeLight;
        private Light _counterMagicLight;
        private float _baseForgeLightIntensity = 4.2f;
        private float _forgeFlashBoost;
        private AudioSource _sfxSource;
        private AudioClip _forgeHitClip;

        private static Texture2D _emberOrbTex;
        private static Texture2D _softGlowTex;
        private static Texture2D _sparkStreakTex;
        private static Material _emberMat;
        private static Material _softGlowMat;
        private static Material _sparkStreakMat;

        private static readonly string[] ShipGreetings =
        {
            "O Anão: \"Ei, viajante! Bigorna quente e 0% de juros aqui na Sala de Máquinas — chega mais!\"",
            "O Anão: \"Trouxe aço ou gemas novas? Vamos fazer essa lâmina brilhar até +11!\"",
            "O Anão: \"Poções ilimitadas, compra, venda, desmontagem e reparo da Nave — só falar comigo!\""
        };

        private static readonly string[] CavernGreetings =
        {
            "O Anão: \"Psst! Sobreviveu à caverna? Tenho poções de vida e mana no balcão!\"",
            "O Anão: \"Subterrâneo é caro, mas compro tudo que não couber na sua mochila!\""
        };

        private bool _isInMotherShip = true;

        public bool IsAliveAndAnimating => isActiveAndEnabled && (_hasValidHumanoidAnim || _bonesResolved);
        public bool HasAnvilForgeVfx => _anvilAmbientSparks != null;
        public ParticleSystem AnvilAmbientSparks => _anvilAmbientSparks;
        public ParticleSystem AnvilHeatGlow => _anvilHeatGlow;
        public ParticleSystem AnvilBurstSparks => _anvilBurstSparks;

        public void Configure(
            Transform heroTarget,
            Transform anvilTransform = null,
            Transform counterTransform = null,
            bool isInMotherShip = true,
            Action<string> onGreetingToast = null)
        {
            _heroTarget = heroTarget;
            _anvilTransform = anvilTransform;
            _counterTransform = counterTransform;
            _isInMotherShip = isInMotherShip;
            _onGreetingToast = onGreetingToast;

            ClearStaticFlagsRecursively(gameObject);
            ResolveBones();
            EnsureHumanoidAnimationAlive(forceRestart: true);
            EnsureWorkshopLivingVfx();
            EnsureForgeAudio();
        }

        public void SetHeroTarget(Transform heroTarget)
        {
            _heroTarget = heroTarget;
        }

        private void OnEnable()
        {
            ClearStaticFlagsRecursively(gameObject);
            ResolveBones();
            EnsureHumanoidAnimationAlive(forceRestart: true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _animTime += dt;
            if (_greetCooldown > 0f) _greetCooldown = Mathf.Max(0f, _greetCooldown - dt);
            if (_nodTimer > 0f) _nodTimer = Mathf.Max(0f, _nodTimer - dt);
            if (_workReactionTimer > 0f) _workReactionTimer = Mathf.Max(0f, _workReactionTimer - dt);
            if (_forgeFlashBoost > 0f) _forgeFlashBoost = Mathf.MoveTowards(_forgeFlashBoost, 0f, dt * 14f);

            // Re-sincroniza alternância natural entre Negociando e Observando para o Anão nunca ficar repetitivo/travado
            if (_hasValidHumanoidAnim && _animCtrl != null && _workReactionTimer <= 0f)
            {
                _cycleTimer += dt;
                float switchAfter = _inLookingVariant ? 7.5f : 11.5f;
                if (_cycleTimer >= switchAfter)
                {
                    _cycleTimer = 0f;
                    _inLookingVariant = !_inLookingVariant;
                    if (_inLookingVariant)
                    {
                        if (!_animCtrl.PlayCombatIdleClip("Pro_Melee_Axe_Pack_unarmed idle looking ver. 1", 0.35f))
                            _animCtrl.TriggerAmbientIdleState(HeroMotionState.Negotiating, 0.15f);
                    }
                    else
                    {
                        _animCtrl.TriggerAmbientIdleState(HeroMotionState.Negotiating, 0.1f);
                    }
                }
            }

            // Detecção de proximidade do Herói -> Saudação viva + aceno de cabeça!
            if (_heroTarget != null)
            {
                Vector3 toHero = _heroTarget.position - transform.position;
                toHero.y = 0f;
                float dist = toHero.magnitude;

                bool isNear = dist <= GreetRangeMeters;
                if (isNear && !_heroWasNear)
                {
                    _nodTimer = 1.15f;
                    if (_greetCooldown <= 0f && _onGreetingToast != null)
                    {
                        string[] pool = _isInMotherShip ? ShipGreetings : CavernGreetings;
                        string line = pool[_greetingIndex % pool.Length];
                        _greetingIndex++;
                        _greetCooldown = 28f;
                        _onGreetingToast.Invoke(line);
                    }
                }
                _heroWasNear = isNear;

                // Calcula ângulo suave de olhar para o rosto do Herói
                float desiredYaw = 0f;
                float desiredPitch = 0f;
                if (dist <= LookAtRangeMeters && dist > 0.25f)
                {
                    Vector3 localDir = transform.InverseTransformDirection(toHero.normalized);
                    float rawYaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                    if (Mathf.Abs(rawYaw) <= 105f)
                    {
                        desiredYaw = Mathf.Clamp(rawYaw, -MaxHeadYawDegrees, MaxHeadYawDegrees);
                        desiredPitch = Mathf.Clamp(((_heroTarget.position.y + 1.55f) - (transform.position.y + 1.15f)) * 10f, -14f, 18f);
                    }
                }

                float blend = Mathf.Clamp01(dt * 4.8f);
                _currentLookYawDeg = Mathf.Lerp(_currentLookYawDeg, desiredYaw, blend);
                _currentLookPitchDeg = Mathf.Lerp(_currentLookPitchDeg, desiredPitch, blend);
            }

            // Oscilação orgânica das luzes da forja e do balcão
            if (_anvilForgeLight != null)
            {
                float flicker = 1f + Mathf.Sin(_animTime * 7.3f) * 0.12f + Mathf.Sin(_animTime * 13.7f) * 0.06f;
                _anvilForgeLight.intensity = _baseForgeLightIntensity * flicker + _forgeFlashBoost;
            }
            if (_counterMagicLight != null)
            {
                _counterMagicLight.intensity = 2.1f + Mathf.Sin(_animTime * 2.8f) * 0.35f;
            }
        }

        private void LateUpdate()
        {
            if (!_bonesResolved) ResolveBones();

            // 1. Respiração orgânica e balanço sutil do tronco (mesmo em cima do Animator Mixamo)
            float breath = Mathf.Sin(_animTime * 2.2f);
            float sway = Mathf.Sin(_animTime * 0.85f);
            float nodPitch = _nodTimer > 0f ? Mathf.Sin((1f - _nodTimer / 1.15f) * Mathf.PI * 2f) * 8.5f : 0f;
            float workBounce = _workReactionTimer > 0f ? Mathf.Sin(_workReactionTimer * 18f) * 7.5f : 0f;

            if (_chestBone != null)
            {
                float torsoYaw = Mathf.Clamp(_currentLookYawDeg * 0.36f, -MaxTorsoYawDegrees, MaxTorsoYawDegrees);
                Quaternion chestDelta = Quaternion.Euler(breath * 2.2f + workBounce * 0.5f, torsoYaw + sway * 1.8f, sway * 1.1f);
                _chestBone.localRotation = _chestBone.localRotation * chestDelta;
            }
            else if (_spineBone != null)
            {
                float torsoYaw = Mathf.Clamp(_currentLookYawDeg * 0.30f, -MaxTorsoYawDegrees, MaxTorsoYawDegrees);
                _spineBone.localRotation = _spineBone.localRotation * Quaternion.Euler(breath * 2.0f, torsoYaw + sway * 1.5f, 0f);
            }

            // 2. Olhar vivo para o Herói + aceno de cabeça
            if (_neckBone != null)
            {
                _neckBone.localRotation = _neckBone.localRotation * Quaternion.Euler(
                    (_currentLookPitchDeg + nodPitch) * 0.35f,
                    _currentLookYawDeg * 0.32f,
                    0f);
            }
            if (_headBone != null)
            {
                float microScan = Mathf.Sin(_animTime * 1.35f) * 2.4f;
                _headBone.localRotation = _headBone.localRotation * Quaternion.Euler(
                    (_currentLookPitchDeg + nodPitch) * 0.55f - breath * 1.1f,
                    _currentLookYawDeg * 0.48f + microScan,
                    Mathf.Sin(_animTime * 0.9f) * 1.5f);
            }

            // 3. Fallback procedural de braços caso o Animator não esteja rodando um clipe válido
            if (!_hasValidHumanoidAnim)
            {
                float armGesture = Mathf.Sin(_animTime * 1.85f) * 6.5f + workBounce * 1.8f;
                if (_rightArmBone != null)
                    _rightArmBone.localRotation = _rightArmBone.localRotation * Quaternion.Euler(-12f + armGesture, 0f, -8f);
                if (_leftArmBone != null)
                    _leftArmBone.localRotation = _leftArmBone.localRotation * Quaternion.Euler(-8f - armGesture * 0.6f, 0f, 8f);
            }
        }

        /// <summary>
        /// Dispara reação viva de forja: som real de martelada na bigorna (`sfx_blacksmithforgehit`),
        /// explosão de faíscas douradas/laranjas, flash quente na bigorna e gesto entusiasmado do Anão!
        /// </summary>
        public void TriggerForgeWorkBurst(bool isMajorSuccess = true)
        {
            _workReactionTimer = isMajorSuccess ? 1.45f : 0.95f;
            _nodTimer = 0.85f;
            _forgeFlashBoost = isMajorSuccess ? 9.5f : 5.0f;

            if (_anvilBurstSparks != null)
                _anvilBurstSparks.Emit(isMajorSuccess ? 34 : 18);

            EnsureForgeAudio();
            if (_sfxSource != null && _forgeHitClip != null)
            {
                _sfxSource.pitch = isMajorSuccess ? UnityEngine.Random.Range(0.96f, 1.06f) : UnityEngine.Random.Range(0.84f, 0.92f);
                _sfxSource.PlayOneShot(_forgeHitClip, isMajorSuccess ? 0.85f : 0.60f);
            }

            if (_hasValidHumanoidAnim && _animCtrl != null)
            {
                _animCtrl.TriggerActionAnimation(HeroMotionState.Blessing, isMajorSuccess ? 1.25f : 0.85f);
                _cycleTimer = 0f;
            }
        }

        /// <summary>
        /// Dispara gesto amigável de aperto/negócio fechado quando o jogador compra ou vende na Loja do Anão.
        /// </summary>
        public void TriggerTradeCheer()
        {
            _nodTimer = 1.05f;
            _workReactionTimer = 0.75f;
            if (_hasValidHumanoidAnim && _animCtrl != null)
            {
                _animCtrl.TriggerAmbientIdleState(HeroMotionState.Negotiating, 0.05f);
                _cycleTimer = 0f;
                _inLookingVariant = false;
            }
        }

        private void EnsureHumanoidAnimationAlive(bool forceRestart)
        {
            HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(gameObject);
            var animator = GetComponentInChildren<Animator>(true);
            if (animator != null && animator.avatar != null && animator.avatar.isHuman)
            {
                animator.enabled = true;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                _animCtrl = GetComponent<HeroAnimationController>() ?? gameObject.AddComponent<HeroAnimationController>();
                _animCtrl.StanceYawCorrectionNpcOptIn = true;
                if (forceRestart || !_hasValidHumanoidAnim)
                {
                    _animCtrl.LoadAllClipsFromResources();
                    _animCtrl.SetCombatStance(false, playTransitionAnim: false);
                    _animCtrl.TriggerAmbientIdleState(HeroMotionState.Negotiating, 0.35f);
                }
                _hasValidHumanoidAnim = true;
            }
            else
            {
                _hasValidHumanoidAnim = false;
            }
        }

        private void ResolveBones()
        {
            _spineBone = null;
            _chestBone = null;
            _neckBone = null;
            _headBone = null;
            _leftArmBone = null;
            _rightArmBone = null;

            foreach (var tr in GetComponentsInChildren<Transform>(true))
            {
                if (tr == null) continue;
                string n = tr.name;
                if (n.EndsWith("Head", StringComparison.OrdinalIgnoreCase) && !n.Contains("Top")) _headBone = tr;
                else if (n.EndsWith("Neck", StringComparison.OrdinalIgnoreCase)) _neckBone = tr;
                else if (n.EndsWith("Spine2", StringComparison.OrdinalIgnoreCase)) _chestBone = tr;
                else if (n.EndsWith("Spine1", StringComparison.OrdinalIgnoreCase) && _chestBone == null) _chestBone = tr;
                else if (n.EndsWith("Spine", StringComparison.OrdinalIgnoreCase)) _spineBone = tr;
                else if (n.EndsWith("LeftArm", StringComparison.OrdinalIgnoreCase)) _leftArmBone = tr;
                else if (n.EndsWith("RightArm", StringComparison.OrdinalIgnoreCase)) _rightArmBone = tr;
            }
            _bonesResolved = true;
        }

        private void EnsureWorkshopLivingVfx()
        {
            if (_anvilTransform != null && _anvilAmbientSparks == null)
            {
                var existing = _anvilTransform.Find("DwarfAnvil_LivingForgeVfx");
                if (existing != null)
                {
                    if (Application.isPlaying) Destroy(existing.gameObject);
                    else DestroyImmediate(existing.gameObject);
                }

                var vfxRoot = new GameObject("DwarfAnvil_LivingForgeVfx");
                vfxRoot.transform.SetParent(_anvilTransform, false);

                // Posiciona exatamente sobre a face superior da bigorna em metros reais do mundo (independe da escala do FBX)
                Vector3 anvilTopWorld = ResolveAnvilStrikingSurfaceWorldPos(_anvilTransform);
                vfxRoot.transform.position = anvilTopWorld;
                vfxRoot.transform.rotation = Quaternion.identity;
                Vector3 parentScale = _anvilTransform.lossyScale;
                vfxRoot.transform.localScale = new Vector3(
                    Mathf.Abs(parentScale.x) > 0.001f ? 1f / parentScale.x : 1f,
                    Mathf.Abs(parentScale.y) > 0.001f ? 1f / parentScale.y : 1f,
                    Mathf.Abs(parentScale.z) > 0.001f ? 1f / parentScale.z : 1f);

                _anvilAmbientSparks = CreateForgeEmberParticles(vfxRoot.transform, "PS_ForgeEmbersAmbient");
                _anvilHeatGlow = CreateForgeHeatGlowParticles(vfxRoot.transform, "PS_ForgeHeatHazeGlow");
                _anvilBurstSparks = CreateForgeHammerBurstParticles(vfxRoot.transform, "PS_ForgeHammerBurst");

                var lightGo = new GameObject("AnvilForgeWarmLight");
                lightGo.transform.SetParent(vfxRoot.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.36f, 0f);
                _anvilForgeLight = lightGo.AddComponent<Light>();
                _anvilForgeLight.type = LightType.Point;
                _anvilForgeLight.color = new Color(1.00f, 0.58f, 0.18f);
                _anvilForgeLight.intensity = _baseForgeLightIntensity;
                _anvilForgeLight.range = 5.5f;
                _anvilForgeLight.shadows = LightShadows.None;
            }

            if (_counterTransform != null && _counterMagicLight == null)
            {
                var cLightGo = new GameObject("DwarfCounter_PotionGlowLight");
                cLightGo.transform.SetParent(_counterTransform, false);
                cLightGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
                _counterMagicLight = cLightGo.AddComponent<Light>();
                _counterMagicLight.type = LightType.Point;
                _counterMagicLight.color = new Color(0.32f, 0.88f, 1.00f);
                _counterMagicLight.intensity = 2.1f;
                _counterMagicLight.range = 3.8f;
                _counterMagicLight.shadows = LightShadows.None;
            }
        }

        private static Vector3 ResolveAnvilStrikingSurfaceWorldPos(Transform anvil)
        {
            var renderers = anvil.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds bounds = default;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is ParticleSystemRenderer) continue;
                if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
                else bounds.Encapsulate(r.bounds);
            }
            if (hasBounds && bounds.size.y > 0.05f)
            {
                // ~76% da altura total fica exatamente na junção da face quente da bigorna com o martelo
                return new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * 0.76f, bounds.center.z);
            }
            return anvil.position + Vector3.up * 0.72f;
        }

        private static ParticleSystem CreateForgeEmberParticles(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.05f, 2.10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.22f, 0.56f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.044f);
            main.gravityModifier = -0.07f;
            main.maxParticles = 36;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.96f, 0.72f, 1f),
                new Color(1.00f, 0.62f, 0.18f, 1f));

            var emission = ps.emission;
            emission.rateOverTime = 11.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.rotation = new Vector3(-90f, 0f, 0f); // Aponta para +Y (cima) com dispersão natural
            shape.angle = 24f;
            shape.radius = 0.24f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.36f;
            noise.frequency = 1.45f;
            noise.scrollSpeed = 0.45f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.00f, 0.35f),
                new Keyframe(0.16f, 1.00f),
                new Keyframe(0.72f, 0.58f),
                new Keyframe(1.00f, 0.00f)));

            // RGB também faz fade de/para preto (necessário para Blend One One sumir suavemente sem corte!)
            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.black, 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.95f, 0.66f), 0.14f),
                    new GradientColorKey(new Color(1.00f, 0.52f, 0.12f), 0.54f),
                    new GradientColorKey(new Color(0.68f, 0.16f, 0.03f), 0.84f),
                    new GradientColorKey(Color.black, 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(1.00f, 0.14f),
                    new GradientAlphaKey(0.85f, 0.60f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            colOverLife.color = grad;

            ConfigureAdditiveRenderer(go, GetForgeEmberMaterial(), ParticleSystemRenderMode.Billboard);
            return ps;
        }

        private static ParticleSystem CreateForgeHeatGlowParticles(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.42f);
            main.gravityModifier = -0.02f;
            main.maxParticles = 10;
            main.startColor = new Color(1.00f, 0.52f, 0.14f, 0.35f);

            var emission = ps.emission;
            emission.rateOverTime = 2.6f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            shape.angle = 16f;
            shape.radius = 0.18f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.12f;
            noise.frequency = 0.8f;
            noise.scrollSpeed = 0.25f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.0f, 0.55f),
                new Keyframe(0.45f, 1.00f),
                new Keyframe(1.0f, 1.25f)));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.black, 0.00f),
                    new GradientColorKey(new Color(0.32f, 0.12f, 0.02f), 0.35f),
                    new GradientColorKey(new Color(0.20f, 0.06f, 0.01f), 0.72f),
                    new GradientColorKey(Color.black, 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.36f, 0.35f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            colOverLife.color = grad;

            ConfigureAdditiveRenderer(go, GetForgeSoftGlowMaterial(), ParticleSystemRenderMode.Billboard);
            return ps;
        }

        private static ParticleSystem CreateForgeHammerBurstParticles(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 4.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.020f, 0.052f);
            main.gravityModifier = 1.10f;
            main.maxParticles = 64;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.98f, 0.84f, 1f),
                new Color(1.00f, 0.64f, 0.18f, 1f));

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            shape.radius = 0.16f;

            var limitVel = ps.limitVelocityOverLifetime;
            limitVel.enabled = true;
            limitVel.dampen = 0.08f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.00f, 1.00f),
                new Keyframe(0.65f, 0.55f),
                new Keyframe(1.00f, 0.00f)));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.98f, 0.86f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.68f, 0.18f), 0.35f),
                    new GradientColorKey(new Color(0.85f, 0.22f, 0.04f), 0.78f),
                    new GradientColorKey(Color.black, 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(1.00f, 0.00f),
                    new GradientAlphaKey(0.95f, 0.35f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            colOverLife.color = grad;

            var rend = ConfigureAdditiveRenderer(go, GetForgeSparkStreakMaterial(), ParticleSystemRenderMode.Stretch);
            if (rend != null)
            {
                rend.velocityScale = 0.12f;
                rend.lengthScale = 1.65f;
            }

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }

        private static ParticleSystemRenderer ConfigureAdditiveRenderer(GameObject go, Material mat, ParticleSystemRenderMode mode)
        {
            var rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend == null) return null;
            rend.renderMode = mode;
            if (mode == ParticleSystemRenderMode.Billboard)
                rend.alignment = ParticleSystemRenderSpace.View;
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return rend;
        }

        private static Material GetForgeEmberMaterial()
        {
            if (_emberMat != null) return _emberMat;
            _emberMat = BuildForgeAdditiveMaterial(GetForgeEmberOrbTexture(), "Mat_DwarfForgeEmberOrb");
            return _emberMat;
        }

        private static Material GetForgeSoftGlowMaterial()
        {
            if (_softGlowMat != null) return _softGlowMat;
            _softGlowMat = BuildForgeAdditiveMaterial(GetForgeSoftGlowTexture(), "Mat_DwarfForgeHeatGlow");
            return _softGlowMat;
        }

        private static Material GetForgeSparkStreakMaterial()
        {
            if (_sparkStreakMat != null) return _sparkStreakMat;
            _sparkStreakMat = BuildForgeAdditiveMaterial(GetForgeSparkStreakTexture(), "Mat_DwarfForgeSparkStreak");
            return _sparkStreakMat;
        }

        private static Material BuildForgeAdditiveMaterial(Texture2D tex, string matName)
        {
            // Usa o mesmo pipeline build-safe de SkillWorldVfx (Resources/VFX/SkillVfxAdditive -> URP Particles/Unlit)
            var mat = SkillWorldVfx.MaterialFor(tex, additive: true);
            if (mat != null) return mat;

            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Particles/Standard Unlit")
                         ?? Shader.Find("Sprites/Default");
            if (shader == null) return null;

            var fallback = new Material(shader) { name = matName };
            if (tex != null)
            {
                fallback.mainTexture = tex;
                if (fallback.HasProperty("_BaseMap")) fallback.SetTexture("_BaseMap", tex);
                if (fallback.HasProperty("_MainTex")) fallback.SetTexture("_MainTex", tex);
            }
            if (fallback.HasProperty("_BaseColor")) fallback.SetColor("_BaseColor", Color.white);
            if (fallback.HasProperty("_Color")) fallback.SetColor("_Color", Color.white);
            if (fallback.HasProperty("_Surface")) fallback.SetFloat("_Surface", 1f);
            if (fallback.HasProperty("_Blend")) fallback.SetFloat("_Blend", 2f);
            if (fallback.HasProperty("_SrcBlend")) fallback.SetInt("_SrcBlend", (int)BlendMode.One);
            if (fallback.HasProperty("_DstBlend")) fallback.SetInt("_DstBlend", (int)BlendMode.One);
            if (fallback.HasProperty("_ZWrite")) fallback.SetInt("_ZWrite", 0);
            fallback.SetOverrideTag("RenderType", "Transparent");
            fallback.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            fallback.EnableKeyword("_BLENDMODE_ADD");
            fallback.EnableKeyword("_BLENDMODE_ADDITIVE");
            fallback.DisableKeyword("_ALPHATEST_ON");
            fallback.renderQueue = 3000;
            return fallback;
        }

        /// <summary>
        /// Textura radial incandescente (núcleo brilhante + halo suave) com falloff tanto no RGB quanto no Alfa,
        /// garantindo zero bordas quadradas em Blend One One (URP Additive) e em fallbacks alpha-blended.
        /// </summary>
        private static Texture2D GetForgeEmberOrbTexture()
        {
            if (_emberOrbTex != null) return _emberOrbTex;
            const int n = 64;
            _emberOrbTex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = "Tex_DwarfForgeEmberOrb",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            {
                float dy = (y + 0.5f) / n * 2f - 1f;
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float t = Mathf.Clamp01(1f - r);
                    float core = t * t * t * t * 0.90f;
                    float halo = t * t * 0.35f;
                    float v = Mathf.Clamp01(core + halo);
                    if (r >= 0.96f) v = 0f;
                    px[y * n + x] = new Color(v, v, v, v);
                }
            }
            _emberOrbTex.SetPixels(px);
            _emberOrbTex.Apply(false, false);
            return _emberOrbTex;
        }

        /// <summary>Textura de névoa térmica ultra-suave para o halo quente sobre a bigorna.</summary>
        private static Texture2D GetForgeSoftGlowTexture()
        {
            if (_softGlowTex != null) return _softGlowTex;
            const int n = 64;
            _softGlowTex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = "Tex_DwarfForgeSoftGlow",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            {
                float dy = (y + 0.5f) / n * 2f - 1f;
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float t = Mathf.Clamp01(1f - r);
                    float v = t * t * t;
                    if (r >= 0.96f) v = 0f;
                    px[y * n + x] = new Color(v, v, v, v);
                }
            }
            _softGlowTex.SetPixels(px);
            _softGlowTex.Apply(false, false);
            return _softGlowTex;
        }

        /// <summary>Textura alongada de faísca metálica para Stretched Billboard nas marteladas da forja.</summary>
        private static Texture2D GetForgeSparkStreakTexture()
        {
            if (_sparkStreakTex != null) return _sparkStreakTex;
            const int w = 64;
            const int h = 32;
            _sparkStreakTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Tex_DwarfForgeSparkStreak",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float dy = (y + 0.5f) / h * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2f - 1f;
                    // Elipse fina brilhante com ponta suave e cauda que some antes da borda do quad
                    float rx = dx;
                    float ry = dy * 1.45f;
                    float d = Mathf.Sqrt(rx * rx + ry * ry);
                    float t = Mathf.Clamp01(1f - d);
                    float v = Mathf.Clamp01(t * t * t * 0.85f + t * t * 0.25f);
                    if (Mathf.Abs(dx) >= 0.95f || Mathf.Abs(dy) >= 0.92f) v = 0f;
                    px[y * w + x] = new Color(v, v, v, v);
                }
            }
            _sparkStreakTex.SetPixels(px);
            _sparkStreakTex.Apply(false, false);
            return _sparkStreakTex;
        }

        private void EnsureForgeAudio()
        {
            if (_sfxSource == null)
            {
                _sfxSource = GetComponent<AudioSource>() ?? gameObject.AddComponent<AudioSource>();
                _sfxSource.playOnAwake = false;
                _sfxSource.spatialBlend = 0.25f;
                _sfxSource.volume = 0.85f;
            }
            if (_forgeHitClip == null)
                _forgeHitClip = Resources.Load<AudioClip>("Audio/SFX/sfx_blacksmithforgehit");
        }

        private static void ClearStaticFlagsRecursively(GameObject root)
        {
            if (root == null) return;
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                if (tr != null && tr.gameObject.isStatic)
                    tr.gameObject.isStatic = false;
            }
        }
    }
}
