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
        private ParticleSystem _anvilBurstSparks;
        private Light _anvilForgeLight;
        private Light _counterMagicLight;
        private float _baseForgeLightIntensity = 4.2f;
        private float _forgeFlashBoost;
        private AudioSource _sfxSource;
        private AudioClip _forgeHitClip;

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
                var vfxRoot = new GameObject("DwarfAnvil_LivingForgeVfx");
                vfxRoot.transform.SetParent(_anvilTransform, false);
                vfxRoot.transform.localPosition = new Vector3(0f, 0.88f, 0f);

                _anvilAmbientSparks = CreateForgeSparkParticles(vfxRoot.transform, "PS_ForgeEmbersAmbient", isBurst: false);
                _anvilBurstSparks = CreateForgeSparkParticles(vfxRoot.transform, "PS_ForgeHammerBurst", isBurst: true);

                var lightGo = new GameObject("AnvilForgeWarmLight");
                lightGo.transform.SetParent(vfxRoot.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.42f, 0f);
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

        private static ParticleSystem CreateForgeSparkParticles(Transform parent, string name, bool isBurst)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = !isBurst;
            main.playOnAwake = !isBurst;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = isBurst ? new ParticleSystem.MinMaxCurve(0.45f, 0.95f) : new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            main.startSpeed = isBurst ? new ParticleSystem.MinMaxCurve(1.8f, 4.2f) : new ParticleSystem.MinMaxCurve(0.18f, 0.55f);
            main.startSize = isBurst ? new ParticleSystem.MinMaxCurve(0.03f, 0.075f) : new ParticleSystem.MinMaxCurve(0.022f, 0.052f);
            main.gravityModifier = isBurst ? 0.65f : -0.14f;
            main.maxParticles = isBurst ? 60 : 28;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.86f, 0.34f, 1f),
                new Color(1.00f, 0.40f, 0.08f, 1f));

            var emission = ps.emission;
            emission.rateOverTime = isBurst ? 0f : 7.5f;

            var shape = ps.shape;
            shape.shapeType = isBurst ? ParticleSystemShapeType.Hemisphere : ParticleSystemShapeType.Circle;
            shape.radius = isBurst ? 0.22f : 0.36f;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.92f, 0.48f), 0f),
                    new GradientColorKey(new Color(1.00f, 0.48f, 0.10f), 0.55f),
                    new GradientColorKey(new Color(0.85f, 0.16f, 0.04f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.95f, 0.15f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                             ?? Shader.Find("Particles/Standard Unlit")
                             ?? Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    var mat = new Material(shader) { name = "Mat_DwarfForgeSparks" };
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1.00f, 0.72f, 0.24f, 1f));
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(1.00f, 0.72f, 0.24f, 1f));
                    if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                    if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
                    rend.sharedMaterial = mat;
                }
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }

            if (isBurst) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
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
