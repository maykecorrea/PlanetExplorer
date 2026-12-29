using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador 3D Runtime do BOSS ÚNICO da 1ª Fase ("Colosso Caranguejo Cósmico das Espadas"):
    /// - Reproduz todas as 10 animações embutidas no FBX original (`boss_colosso_caranguejo_cosmico.fbx`):
    ///   Idle, Walk, Run, Attack1, Attack2 (STUN!), Attack3, Charge, HitReact, Death e Special (`Swim Run`).
    /// - Gravidade real e aterramento contínuo por raycast no piso 3D real + ossos dos pés (LateUpdate),
    ///   garantindo que o Boss NUNCA ande no céu, NUNCA pise no vazio e NUNCA morra flutuando.
    /// - Iluminação e brilho cósmico natural nível AAA (luz de contorno ametista + brilho frontal estelar
    ///   nas pinças/olhos + pulsação orgânica no mapa emissivo + poeira estelar sutil).
    /// - Executa o VFX 3D do Especial ("Bolão de Luz &amp; Retorno Devastador" — ColossoPowerVfx).
    /// </summary>
    public sealed class KharDunCrabBossController : MonoBehaviour
    {
        public CrabBossCombatBrain Brain { get; private set; }
        public float FootOffsetY { get; set; }

        /// <summary>Resultado real da investida (true = acertou o herói), levantado onde o combate decide o dano (SFX).</summary>
        public event Action<bool> OnChargeImpact;
        public void RaiseChargeImpact(bool hit) => OnChargeImpact?.Invoke(hit);

        private Animation _legacyAnim;
        private Renderer[] _bossRenderers;
        private SkinnedMeshRenderer _bossSkinned;
        private CrabBossMoveKind _lastPlayedMove = (CrabBossMoveKind)(-1);

        // Ossos reais das patas para aterramento pós-animação (nunca confia no localBounds poluído do SMR!)
        private readonly List<Transform> _footBones = new List<Transform>();
        private Transform _spineBone;
        private Transform _headBone;

        // Gravidade real e amortecimento vertical
        private const float BossGravityAccel = 28f;
        private const float FootprintProbeRadius = 1.25f;
        private const float SoleBoneThicknessMeters = 0.14f;
        private float _currentWorldY;
        private float _verticalVelocity;
        private float _smoothedPoseSoleCorr;
        private bool _hasGroundedOnce;

        // Iluminação e brilho natural AAA (sem cristais verdes colados na malha!)
        private Transform _glowRigRoot;
        private Light _carapaceRimLight;
        private Light _faceStarlight;
        private ParticleSystem _cosmicMotes;
        private MaterialPropertyBlock _emissiveMpb;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private float _glowClock;
        private float _deadFade01;

        // VFX AAA do Especial "Bolão de Luz e Energia" (2.0s delay): telegraph rúnico, núcleo de plasma, impacto em pool
        private ColossoPowerVfx _powerVfx;
        private Vector3 _lastTargetPos;
        private bool _wasVanishedInSpecial;

        /// <summary>VFX do Especial (para harness/testes).</summary>
        public ColossoPowerVfx PowerVfx => _powerVfx;

        public void Initialize(CrabBossCombatBrain brain)
        {
            Brain = brain ?? new CrabBossCombatBrain();
            _legacyAnim = GetComponentInChildren<Animation>(true);
            if (_legacyAnim != null)
            {
                // Visual assado na cena vinha como prop: garante que o Animation legado roda mesmo fora da câmera/LOD.
                _legacyAnim.enabled = true;
                _legacyAnim.cullingType = AnimationCullingType.AlwaysAnimate;
            }

            _bossSkinned = GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (_bossSkinned != null) _bossSkinned.updateWhenOffscreen = true;

            CacheSkeletonAnchors();
            _bossRenderers = CollectBodyRenderers();
            ApplyCosmicCrabMaterialIfUntextured();
            _bossRenderers = CollectBodyRenderers();

            BuildNaturalCosmicGlowRig();
            BuildEnergyOrbVfx();

            // Zera qualquer FootOffsetY herdado de bounds poluídos; o modelo original tem sola em local Y=0.
            FootOffsetY = 0f;
            _verticalVelocity = 0f;
            _smoothedPoseSoleCorr = 0f;
            _hasGroundedOnce = false;
            _deadFade01 = 0f;
            _wasVanishedInSpecial = false;

            PlayAnimationForMove(Brain.CurrentMove, force: true);
            GroundImmediately();
        }

        /// <summary>Posiciona imediatamente o Boss colado ao piso real 3D sob suas patas.</summary>
        public void GroundImmediately()
        {
            if (Brain == null) return;
            if (_legacyAnim != null) _legacyAnim.Sample();
            Physics.SyncTransforms();

            float floorY = SampleRealFloorY(Brain.PosX, Brain.PosZ);
            _currentWorldY = floorY + FootOffsetY;
            _verticalVelocity = 0f;
            _hasGroundedOnce = true;
            transform.position = new Vector3(Brain.PosX, _currentWorldY, Brain.PosZ);

            // Ajuste instantâneo pela sola dos ossos das patas na pose atual
            float soleCorr = ComputeBoneSoleCorrection(floorY);
            _smoothedPoseSoleCorr = soleCorr;
            _currentWorldY = floorY + FootOffsetY + soleCorr;
            transform.position = new Vector3(Brain.PosX, _currentWorldY, Brain.PosZ);
        }

        public void TickVisuals(float dt, Vector3 targetWorldPos)
        {
            if (Brain == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);

            // 1) Atualiza animação real do FBX conforme estado do Brain
            PlayAnimationForMove(Brain.CurrentMove, force: false);

            // 2) Altura real do piso 3D sob o Boss (raycast real + fallback no grid)
            float floorY = SampleRealFloorY(Brain.PosX, Brain.PosZ);
            float targetY = floorY + FootOffsetY + _smoothedPoseSoleCorr;

            if (!_hasGroundedOnce)
            {
                _currentWorldY = targetY;
                _verticalVelocity = 0f;
                _hasGroundedOnce = true;
            }

            if (Brain.IsVanishedInSpecial)
            {
                _wasVanishedInSpecial = true;
                // Recua rapidamente rente ao chão (nunca flutuando no céu!) antes de desaparecer durante o Bolão de Luz
                bool stillRetreating = Brain.ActiveLightOrb.RemainingDelaySeconds > (CrabBossCombatBrain.SpecialOrbDelaySeconds - 0.25f);
                SetBossRenderersVisible(stillRetreating);
                Vector3 retreatPos = new Vector3(Brain.PosX, floorY + FootOffsetY, Brain.PosZ);
                transform.position = Vector3.Lerp(transform.position, retreatPos, Mathf.Clamp01(dt * 10f));
                _currentWorldY = transform.position.y;
                _verticalVelocity = 0f;
            }
            else
            {
                bool justReturnedFromVanish = _wasVanishedInSpecial;
                _wasVanishedInSpecial = false;
                SetBossRenderersVisible(true);

                // Ao reaparecer do Bolão de Luz, cola imediatamente o corpo no centro exato do Brain (sem deslize/desync de hitbox).
                float horizBlend = justReturnedFromVanish ? 1f : Mathf.Clamp01(dt * 14f);
                float nextX = Mathf.Lerp(transform.position.x, Brain.PosX, horizBlend);
                float nextZ = Mathf.Lerp(transform.position.z, Brain.PosZ, horizBlend);
                if (justReturnedFromVanish)
                {
                    _currentWorldY = floorY + FootOffsetY + _smoothedPoseSoleCorr;
                    _verticalVelocity = 0f;
                }

                // Reamostra o piso na posição horizontal real do Boss
                float liveFloorY = SampleRealFloorY(nextX, nextZ);
                float liveTargetY = liveFloorY + FootOffsetY + _smoothedPoseSoleCorr;

                // Gravidade real: se estiver acima do piso, cai com aceleração gravitacional;
                // em degraus rasos sobe suavemente sem teleporte nem flutuação.
                if (_currentWorldY > liveTargetY + 0.02f)
                {
                    _verticalVelocity -= BossGravityAccel * dt;
                    _currentWorldY += _verticalVelocity * dt;
                    if (_currentWorldY <= liveTargetY)
                    {
                        _currentWorldY = liveTargetY;
                        _verticalVelocity = 0f;
                    }
                }
                else
                {
                    _verticalVelocity = 0f;
                    _currentWorldY = Mathf.Lerp(_currentWorldY, liveTargetY, Mathf.Clamp01(dt * 18f));
                }

                // Na morte, garante que o corpo assenta firmemente na rocha do piso (nunca morre flutuando!)
                if (Brain.IsDead && _currentWorldY > liveTargetY)
                {
                    _verticalVelocity -= BossGravityAccel * 1.4f * dt;
                    _currentWorldY = Mathf.Max(liveTargetY, _currentWorldY + _verticalVelocity * dt);
                }

                transform.position = new Vector3(nextX, _currentWorldY, nextZ);

                Vector3 lookDir = targetWorldPos - transform.position;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.04f && !Brain.IsDead)
                {
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation,
                        Quaternion.LookRotation(lookDir.normalized, Vector3.up),
                        Mathf.Clamp01(dt * 8f));
                }
                MatchLocomotionPlayback(dt);
            }

            // 3) Iluminação e brilho cósmico natural AAA
            TickNaturalCosmicGlow(dt);

            // 4) Bolão de Luz: telegraph (raio = raio de dano), carga, hold de antecipação e impacto (Raio 7.5m, Delay 2.0s)
            _lastTargetPos = targetWorldPos;
            if (_powerVfx != null) _powerVfx.Tick(Brain.ActiveLightOrb, dt, targetWorldPos);
        }

        private void LateUpdate()
        {
            // Pós-animação: mede a altura real das patas na pose animada deste frame e mantém a sola colada ao piso!
            if (Brain == null || Brain.IsVanishedInSpecial) return;
            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.1f);
            float floorY = SampleRealFloorY(transform.position.x, transform.position.z);
            float desiredCorr = ComputeBoneSoleCorrection(floorY);

            float rate = Brain.IsDead ? 16f : 12f;
            _smoothedPoseSoleCorr = Mathf.Lerp(_smoothedPoseSoleCorr, desiredCorr, dt > 0f ? Mathf.Clamp01(dt * rate) : 1f);

            float targetY = floorY + FootOffsetY + _smoothedPoseSoleCorr;
            if (_currentWorldY <= targetY + 0.08f || Brain.IsDead)
            {
                _currentWorldY = Mathf.Lerp(_currentWorldY, targetY, dt > 0f ? Mathf.Clamp01(dt * 16f) : 1f);
                if (Brain.IsDead && _currentWorldY > targetY) _currentWorldY = targetY;
                Vector3 p = transform.position;
                transform.position = new Vector3(p.x, _currentWorldY, p.z);
            }
        }

        /// <summary>
        /// Amostra a altura real do piso 3D via raycast (ignorando o próprio Boss) no centro e em 4 pontos
        /// da pegada das patas — impedindo que o Boss ande no céu ou fique com patas suspensas no vazio.
        /// </summary>
        public float SampleRealFloorY(float x, float z)
        {
            float gridY = Brain != null ? Brain.SampleElevation(x, z) : transform.position.y;
            float centerY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(
                new Vector3(x, gridY, z), gridY, transform, null, 1.4f);

            // Verifica 4 pontos ao redor da pegada das patas; se o centro estiver numa quina mais alta,
            // escolhe o piso suportado mais firme para não flutuar sobre o degrau.
            float minSupported = centerY;
            int validProbes = 0;
            float sumY = centerY;
            for (int i = 0; i < 4; i++)
            {
                float ox = (i == 0 ? FootprintProbeRadius : (i == 1 ? -FootprintProbeRadius : 0f));
                float oz = (i == 2 ? FootprintProbeRadius : (i == 3 ? -FootprintProbeRadius : 0f));
                float py = HeroRuntimeSpawnAndLocomotion.SampleGroundY(
                    new Vector3(x + ox, centerY, z + oz), centerY, transform, null, 1.2f);
                // Ignora quedas abissais (> 1.3m, ex.: borda de fenda de magma) para não puxar o Boss para dentro da lava
                if (Mathf.Abs(py - centerY) <= 1.25f)
                {
                    validProbes++;
                    sumY += py;
                    if (py < minSupported) minSupported = py;
                }
            }

            if (validProbes == 0) return centerY;
            // Combina o menor apoio estável com a média para assentar todas as 4 patas no relevo sem afundar
            return Mathf.Lerp(minSupported, sumY / (validProbes + 1), 0.35f);
        }

        /// <summary>
        /// Mede quanto os ossos das patas estão acima/abaixo do piso na pose animada atual e devolve a
        /// correção vertical segura (nunca depende do SkinnedMeshRenderer.bounds de clips distantes!).
        /// </summary>
        private float ComputeBoneSoleCorrection(float floorY)
        {
            if (_footBones.Count == 0) return 0f;
            float lowestBoneY = float.MaxValue;
            for (int i = 0; i < _footBones.Count; i++)
            {
                var b = _footBones[i];
                if (b == null) continue;
                if (b.position.y < lowestBoneY) lowestBoneY = b.position.y;
            }
            if (lowestBoneY > 1e6f) return 0f;

            float scaleK = Mathf.Clamp(transform.lossyScale.y / 2.72f, 0.5f, 1.6f);
            float soleOffset = SoleBoneThicknessMeters * scaleK;
            float currentSoleY = lowestBoneY - soleOffset;
            float currentBaseY = transform.position.y - _smoothedPoseSoleCorr;
            float soleAboveRoot = currentSoleY - currentBaseY;

            // Se a pose levanta os pés acima de 0 (ex.: Run/Walk), corrige para baixo; na morte, deixa assentar rente à pedra.
            float desired = -soleAboveRoot;
            return Mathf.Clamp(desired, -1.65f * scaleK, 0.35f * scaleK);
        }

        private void CacheSkeletonAnchors()
        {
            _footBones.Clear();
            _spineBone = null;
            _headBone = null;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                switch (t.name)
                {
                    case "LeftHindToeBase":
                    case "RightHindToeBase":
                    case "LeftFrontToeBase":
                    case "RightFrontToeBase":
                    case "LeftHindFoot":
                    case "RightHindFoot":
                        _footBones.Add(t);
                        break;
                    case "Spine2":
                        _spineBone = t;
                        break;
                    case "Head":
                        _headBone = t;
                        break;
                }
            }
            if (_spineBone == null) _spineBone = transform;
        }

        private Renderer[] CollectBodyRenderers()
        {
            var list = new List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r is ParticleSystemRenderer || r is LineRenderer) continue;
                if (r.gameObject.name.StartsWith("BossNatural_") || r.gameObject.name.StartsWith("BossSpecial")) continue;
                list.Add(r);
            }
            return list.ToArray();
        }

        // ==================== Iluminação & Brilho Cósmico Natural AAA ====================

        private void BuildNaturalCosmicGlowRig()
        {
            if (_glowRigRoot != null) return;

            Transform parent = _spineBone != null ? _spineBone : transform;
            var rootGo = new GameObject("BossNatural_CosmicGlowRig");
            _glowRigRoot = rootGo.transform;
            _glowRigRoot.SetParent(parent, false);
            float invScale = 1f / Mathf.Max(0.01f, parent.lossyScale.x);
            _glowRigRoot.localPosition = Vector3.zero;
            _glowRigRoot.localScale = Vector3.one * invScale;

            // 1) Luz de contorno ametista-violeta suave sobre a carapaça e espadas (esculpe o relevo PBR!)
            var rimGo = new GameObject("BossNatural_CarapaceRimLight");
            rimGo.transform.SetParent(_glowRigRoot, false);
            rimGo.transform.localPosition = new Vector3(0f, 1.85f, -0.35f);
            _carapaceRimLight = rimGo.AddComponent<Light>();
            _carapaceRimLight.type = LightType.Point;
            _carapaceRimLight.color = new Color(0.64f, 0.38f, 1.0f, 1f);
            _carapaceRimLight.range = 10.5f;
            _carapaceRimLight.intensity = 4.2f;
            _carapaceRimLight.shadows = LightShadows.None;

            // 2) Brilho estelar magenta-violeta natural na face e nas pinças cósmicas
            var faceGo = new GameObject("BossNatural_FaceStarlight");
            faceGo.transform.SetParent(_headBone != null ? _headBone : _glowRigRoot, false);
            faceGo.transform.localPosition = _headBone != null
                ? new Vector3(0f, 0.15f, 0.35f)
                : new Vector3(0f, 0.9f, 1.6f);
            _faceStarlight = faceGo.AddComponent<Light>();
            _faceStarlight.type = LightType.Point;
            _faceStarlight.color = new Color(0.92f, 0.36f, 0.80f, 1f);
            _faceStarlight.range = 6.8f;
            _faceStarlight.intensity = 3.0f;
            _faceStarlight.shadows = LightShadows.None;

            // 3) Poeira estelar cósmica sutil subindo naturalmente da carapaça (nível AAA, sem poluição visual)
            var motesGo = new GameObject("BossNatural_CosmicMotes");
            motesGo.transform.SetParent(_glowRigRoot, false);
            motesGo.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            _cosmicMotes = motesGo.AddComponent<ParticleSystem>();
            var main = _cosmicMotes.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.76f, 0.44f, 1.0f, 0.82f),
                new Color(1.0f, 0.56f, 0.88f, 0.72f));
            var em = _cosmicMotes.emission;
            em.rateOverTime = 11f;
            var shape = _cosmicMotes.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1.35f;
            var colLife = _cosmicMotes.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.82f, 0.52f, 1f), 0f), new GradientColorKey(new Color(1f, 0.48f, 0.84f), 0.55f), new GradientColorKey(new Color(0.45f, 0.22f, 0.8f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.22f), new GradientAlphaKey(0f, 1f) });
            colLife.color = grad;

            var pr = motesGo.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.sharedMaterial = VfxObjectPoolAndLibrary.GetMicroParticleMaterial(0)
                    ?? SkillWorldVfx.MaterialFor(AetherMagicArtEffect3DController.GetSoftGlowTexture(), additive: true);
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }

            _emissiveMpb = new MaterialPropertyBlock();
        }

        private void TickNaturalCosmicGlow(float dt)
        {
            if (Brain == null) return;
            _glowClock += dt;
            _deadFade01 = Mathf.MoveTowards(_deadFade01, Brain.IsDead ? 1f : 0f, dt * 0.9f);
            float aliveK = 1f - _deadFade01;

            var genVis = GetComponent<KharDunGenesisCrystalVisuals>();
            float tele = genVis != null ? genVis.NaturalTelegraph01 : 0f;
            float phase = genVis != null ? genVis.NaturalPhase01 : 0f;
            float core = genVis != null ? genVis.NaturalCore01 : 0f;

            bool attacking = Brain.CurrentMove == CrabBossMoveKind.Attack1_ClawSmash
                          || Brain.CurrentMove == CrabBossMoveKind.Attack2_PincerStun
                          || Brain.CurrentMove == CrabBossMoveKind.Attack3_SwordCleave
                          || Brain.CurrentMove == CrabBossMoveKind.Charge
                          || Brain.CurrentMove == CrabBossMoveKind.SeismicRootSlam
                          || Brain.CurrentMove == CrabBossMoveKind.PhaseShift;

            float breathe = 0.92f + 0.14f * Mathf.Sin(_glowClock * 2.15f);
            float combatBoost = (attacking ? 0.28f : 0f) + 0.35f * tele + 0.22f * phase + 0.30f * core;
            float emMult = Mathf.Lerp(0.14f, breathe + combatBoost, aliveK);

            if (_emissiveMpb != null && _bossRenderers != null)
            {
                Color baseEm = KharDunCrabMaterials.BossEmissionColor;
                Color targetEm = new Color(baseEm.r * emMult, baseEm.g * emMult, baseEm.b * emMult, 1f);
                for (int i = 0; i < _bossRenderers.Length; i++)
                {
                    var r = _bossRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(_emissiveMpb);
                    _emissiveMpb.SetColor(EmissionColorId, targetEm);
                    r.SetPropertyBlock(_emissiveMpb);
                }
            }

            bool visible = !Brain.IsVanishedInSpecial;
            if (_carapaceRimLight != null)
            {
                _carapaceRimLight.enabled = visible && aliveK > 0.02f;
                _carapaceRimLight.intensity = (4.2f + 2.2f * combatBoost) * breathe * aliveK;
            }
            if (_faceStarlight != null)
            {
                _faceStarlight.enabled = visible && aliveK > 0.02f;
                _faceStarlight.intensity = (3.0f + 2.0f * combatBoost) * breathe * aliveK;
            }
            if (_cosmicMotes != null)
            {
                var em = _cosmicMotes.emission;
                em.rateOverTime = visible ? (10f + 12f * combatBoost) * aliveK : 0f;
            }
        }

        /// <summary>Gancho do combate no dano massivo do retorno; o VFX já estoura no Tick (não duplica).</summary>
        public void TriggerReturnImpactFlash(Vector3 impactCenter)
        {
            if (_powerVfx != null) _powerVfx.NotifyGameplayImpact(impactCenter, Brain.ActiveLightOrb.RadiusMeters, _lastTargetPos);
        }

        private Vector3 _lastLocoPos;
        private bool _hasLastLocoPos;
        private float _nativeWalkSpeed = -1f, _nativeRunSpeed = -1f;

        /// <summary>
        /// Walk/Run do boss com passada casada à velocidade real e tocados ao contrário quando recua encarando o herói.
        /// </summary>
        private void MatchLocomotionPlayback(float dt)
        {
            Vector3 p = transform.position;
            if (!_hasLastLocoPos || dt <= 0f) { _lastLocoPos = p; _hasLastLocoPos = true; return; }
            Vector3 d = p - _lastLocoPos; d.y = 0f;
            _lastLocoPos = p;
            if (_legacyAnim == null || Brain == null) return;
            var move = Brain.CurrentMove;
            if (move != CrabBossMoveKind.Walk && move != CrabBossMoveKind.Run) return;
            AnimationState st = null;
            foreach (AnimationState s in _legacyAnim) { if (s != null && _legacyAnim.IsPlaying(s.name) && s.weight > 0.5f) { st = s; break; } }
            if (st == null || st.clip == null) return;
            float speed = d.magnitude / dt;
            ref float native = ref (move == CrabBossMoveKind.Run ? ref _nativeRunSpeed : ref _nativeWalkSpeed);
            if (native <= 0f)
            {
                float h = 4.0f;
                if (!MonsterStrideTable.TryGetNativeSpeed(st.clip, transform, h, out native))
                    native = (move == CrabBossMoveKind.Run ? 1.2f : 0.8f) * h / Mathf.Max(0.1f, st.clip.length);
            }
            float pb = PlanetDiscover.Core.Monsters.LocomotionGaitRules.StrideMatchedPlayback(speed, native);
            bool backing = speed > 0.15f && Vector3.Dot(d, transform.forward) < -0.3f * d.magnitude;
            st.speed = backing ? -pb : pb;
        }

        private string ResolveBossClipName(string requestedName)
        {
            if (_legacyAnim == null || string.IsNullOrEmpty(requestedName)) return null;
            if (_legacyAnim.GetClip(requestedName) != null) return requestedName;

            string pipeExactMatch = null;
            string containsMatch = null;
            string reverseContainsMatch = null;

            foreach (AnimationState st in _legacyAnim)
            {
                if (st == null || st.clip == null || string.IsNullOrEmpty(st.name)) continue;
                string name = st.name;
                if (name.StartsWith("__preview__", StringComparison.Ordinal)) continue;

                // 1) Correspondência exata (case-insensitive)
                if (string.Equals(name, requestedName, StringComparison.OrdinalIgnoreCase))
                    return name;

                // 2) Correspondência exata após '|' (ex.: "Armature|attack")
                if (pipeExactMatch == null)
                {
                    int bar = name.LastIndexOf('|');
                    if (bar >= 0)
                    {
                        string suffix = name.Substring(bar + 1).Trim();
                        if (string.Equals(suffix, requestedName, StringComparison.OrdinalIgnoreCase))
                            pipeExactMatch = name;
                    }
                }

                // 3) Fallback por substring: prefere o nome do clipe conter o nome pedido antes do inverso
                if (containsMatch == null && name.IndexOf(requestedName, StringComparison.OrdinalIgnoreCase) >= 0)
                    containsMatch = name;
                else if (reverseContainsMatch == null && name.Length >= 3 && requestedName.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
                    reverseContainsMatch = name;
            }

            return pipeExactMatch ?? containsMatch ?? reverseContainsMatch;
        }

        private void PlayAnimationForMove(CrabBossMoveKind move, bool force)
        {
            if (!force && move == _lastPlayedMove) return;
            _lastPlayedMove = move;
            if (_legacyAnim == null) return;

            string requestedName = CrabBossCombatBrain.GetAnimationClipName(move);
            string clipName = ResolveBossClipName(requestedName);
            if (clipName != null)
            {
                AnimationState st = _legacyAnim[clipName];
                if (st != null)
                {
                    bool loop = move == CrabBossMoveKind.Idle || move == CrabBossMoveKind.Walk || move == CrabBossMoveKind.Run;
                    bool isLocomotion = move == CrabBossMoveKind.Walk || move == CrabBossMoveKind.Run;
                    st.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;
                    if (!isLocomotion) st.speed = 1f;
                    if (!loop) st.time = 0f;
                    _legacyAnim.CrossFade(clipName, 0.14f);
                }
            }
        }

        private void SetBossRenderersVisible(bool visible)
        {
            if (_bossRenderers == null) return;
            for (int i = 0; i < _bossRenderers.Length; i++)
            {
                if (_bossRenderers[i] != null)
                    _bossRenderers[i].enabled = visible;
            }
        }

        /// <summary>
        /// Carapaça PBR (URP Lit) SEMPRE — aplica textura dedicada 2K obsidiana + emissão cósmica ametista natural.
        /// </summary>
        private void ApplyCosmicCrabMaterialIfUntextured()
        {
            if (_bossRenderers == null || _bossRenderers.Length == 0) return;
            KharDunCrabMaterials.ApplyBossMaterial(gameObject);
        }

        /// <summary>Monta o VFX AAA do Especial (ColossoPowerVfx).</summary>
        private void BuildEnergyOrbVfx()
        {
            if (_powerVfx == null) _powerVfx = ColossoPowerVfx.Create((x, z) => SampleRealFloorY(x, z));
        }

        private void OnDestroy()
        {
            if (_powerVfx != null) Destroy(_powerVfx.gameObject);
            if (_glowRigRoot != null) Destroy(_glowRigRoot.gameObject);
        }
    }
}
