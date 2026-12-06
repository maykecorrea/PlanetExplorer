using System;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador 3D Runtime do BOSS ÚNICO da 1ª Fase ("Colosso Caranguejo Cósmico das Espadas"):
    /// - Reproduz todas as 10 animações embutidas no FBX (`boss_colosso_caranguejo_cosmico.fbx`):
    ///   Idle, Walk, Run, Attack1, Attack2 (STUN!), Attack3, Charge, HitReact, Death e Special (`Swim Run`).
    /// - Executa o VFX 3D do Especial ("Bolão de Luz & Retorno Devastador"):
    ///   cria uma esfera gigante brilhante de energia cósmica + anel de alerta no chão (raio 7,5m),
    ///   faz o Boss recuar/sumir durante o delay exato de 2,0s e retornar com explosão colossal!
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
        private CrabBossMoveKind _lastPlayedMove = (CrabBossMoveKind)(-1);

        // VFX 3D do Especial "Bolão de Luz e Energia" (2.0s delay!)
        private GameObject _energyOrbRoot;
        private GameObject _energyOrbSphere;
        private GameObject _energyBlastRing;
        private Light _energyOrbLight;
        private float _impactFlashTimer;
        private Light _impactFlashLight;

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
            _bossRenderers = GetComponentsInChildren<Renderer>(true);
            ApplyCosmicCrabMaterialIfUntextured();
            BuildEnergyOrbVfx();
            SyncWorldPositionImmediate();
            PlayAnimationForMove(Brain.CurrentMove, force: true);
        }

        public void TickVisuals(float dt, Vector3 targetWorldPos)
        {
            if (Brain == null) return;

            // 1) Atualiza animação real do FBX conforme estado do Brain
            PlayAnimationForMove(Brain.CurrentMove, force: false);

            // 2) Visibilidade e posição do Boss (some lá pra trás durante o Especial do Bolão de Luz!)
            float groundY = Brain.SampleElevation(Brain.PosX, Brain.PosZ);
            Vector3 desiredPos = new Vector3(Brain.PosX, groundY + FootOffsetY, Brain.PosZ);

            if (Brain.IsVanishedInSpecial)
            {
                // Recua rápido para o fundo e fica invisível enquanto o Bolão de Luz pulsa por 2,0s
                transform.position = Vector3.Lerp(transform.position, desiredPos + Vector3.up * 4.5f, Mathf.Clamp01(dt * 8f));
                bool stillRetreating = Brain.ActiveLightOrb.RemainingDelaySeconds > (CrabBossCombatBrain.SpecialOrbDelaySeconds - 0.25f);
                SetBossRenderersVisible(stillRetreating);
            }
            else
            {
                SetBossRenderersVisible(true);
                transform.position = Vector3.Lerp(transform.position, desiredPos, Mathf.Clamp01(dt * 14f));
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

            // 3) Atualiza o Bolão de Luz e Energia + anel de impacto no chão (Raio 7.5m, Delay 2.0s)
            UpdateEnergyOrbVfx(dt);
        }

        public void TriggerReturnImpactFlash(Vector3 impactCenter)
        {
            if (_impactFlashLight == null)
            {
                var go = new GameObject("BossSpecialImpactFlash");
                _impactFlashLight = go.AddComponent<Light>();
                _impactFlashLight.type = LightType.Point;
                _impactFlashLight.color = new Color(0.95f, 0.52f, 1.0f);
                _impactFlashLight.range = 34f;
            }
            _impactFlashLight.transform.position = impactCenter + Vector3.up * 2.4f;
            _impactFlashLight.intensity = 45f;
            _impactFlashLight.enabled = true;
            _impactFlashTimer = 0.55f;
        }

        private void SyncWorldPositionImmediate()
        {
            float groundY = Brain.SampleElevation(Brain.PosX, Brain.PosZ);
            transform.position = new Vector3(Brain.PosX, groundY + FootOffsetY, Brain.PosZ);
        }

        private Vector3 _lastLocoPos;
        private bool _hasLastLocoPos;
        private float _nativeWalkSpeed = -1f, _nativeRunSpeed = -1f;

        /// <summary>
        /// Walk/Run do boss com passada casada à velocidade real (antes 1,0x fixo) e tocados ao contrário quando ele
        /// recua encarando o herói. Passada nativa estimada (≈0,8 × altura por ciclo) — o FBX não tem medida.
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
                float h = 3f;
                if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(transform, out Bounds b)) h = Mathf.Max(0.5f, b.size.y);
                if (!MonsterStrideTable.TryGetNativeSpeed(st.clip, transform, h, out native))
                    native = (move == CrabBossMoveKind.Run ? 1.2f : 0.8f) * h / Mathf.Max(0.1f, st.clip.length);
            }
            float pb = PlanetDiscover.Core.Monsters.LocomotionGaitRules.StrideMatchedPlayback(speed, native);
            bool backing = speed > 0.15f && Vector3.Dot(d, transform.forward) < -0.3f * d.magnitude;
            st.speed = backing ? -pb : pb;
        }

        private void PlayAnimationForMove(CrabBossMoveKind move, bool force)
        {
            if (!force && move == _lastPlayedMove) return;
            _lastPlayedMove = move;
            if (_legacyAnim == null) return;

            string clipName = CrabBossCombatBrain.GetAnimationClipName(move);
            if (_legacyAnim.GetClip(clipName) == null)
            {
                // Fallback por substring caso o Unity renomeie o take no importador
                foreach (AnimationState st in _legacyAnim)
                {
                    if (st != null && st.name != null &&
                        (st.name.IndexOf(clipName, StringComparison.OrdinalIgnoreCase) >= 0 ||
                         clipName.IndexOf(st.name, StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        clipName = st.name;
                        break;
                    }
                }
            }

            if (_legacyAnim.GetClip(clipName) != null)
            {
                bool loop = move == CrabBossMoveKind.Idle || move == CrabBossMoveKind.Walk || move == CrabBossMoveKind.Run;
                _legacyAnim[clipName].wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;
                _legacyAnim.CrossFade(clipName, 0.14f);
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
        /// Carapaça PBR (URP Lit) SEMPRE — antes só trocava se o renderer estivesse sem textura, e o material do dresser
        /// já trazia o piso de rocha (ground_pbr_03_crystal_vein_bedrock): o Boss ficava escuro, com cara de pedra do cenário.
        /// </summary>
        private void ApplyCosmicCrabMaterialIfUntextured()
        {
            if (_bossRenderers == null || _bossRenderers.Length == 0) return;
            KharDunCrabMaterials.ApplyBossMaterial(gameObject);
        }

        private void BuildEnergyOrbVfx()
        {
            _energyOrbRoot = new GameObject("BossSpecial_BolaoDeLuz_VFX");
            _energyOrbRoot.SetActive(false);

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            // Esfera gigante brilhante de luz & energia cósmica (Bolão de Luz!)
            _energyOrbSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _energyOrbSphere.name = "CosmicLightEnergyOrb";
            _energyOrbSphere.transform.SetParent(_energyOrbRoot.transform, false);
            _energyOrbSphere.transform.localPosition = Vector3.up * 2.2f;
            _energyOrbSphere.transform.localScale = Vector3.one * 3.2f;
            Destroy(_energyOrbSphere.GetComponent<Collider>());
            var orbMat = new Material(sh);
            if (orbMat.HasProperty("_BaseColor")) orbMat.SetColor("_BaseColor", new Color(0.86f, 0.56f, 1.0f));
            if (orbMat.HasProperty("_EmissionColor"))
            {
                orbMat.EnableKeyword("_EMISSION");
                orbMat.SetColor("_EmissionColor", new Color(0.95f, 0.48f, 1.0f) * 3.4f);
            }
            _energyOrbSphere.GetComponent<Renderer>().sharedMaterial = orbMat;

            // Disco de alerta de dano em área no chão (diâmetro = 2 * 7.5m = 15m!)
            _energyBlastRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _energyBlastRing.name = "BlastAreaWarningDisc";
            _energyBlastRing.transform.SetParent(_energyOrbRoot.transform, false);
            _energyBlastRing.transform.localPosition = Vector3.up * 0.08f;
            float diam = CrabBossCombatBrain.SpecialOrbRadiusMeters * 2.0f;
            _energyBlastRing.transform.localScale = new Vector3(diam, 0.04f, diam);
            Destroy(_energyBlastRing.GetComponent<Collider>());
            var ringMat = new Material(sh);
            if (ringMat.HasProperty("_BaseColor")) ringMat.SetColor("_BaseColor", new Color(1.0f, 0.16f, 0.28f));
            if (ringMat.HasProperty("_EmissionColor"))
            {
                ringMat.EnableKeyword("_EMISSION");
                ringMat.SetColor("_EmissionColor", new Color(1.0f, 0.22f, 0.18f) * 2.2f);
            }
            _energyBlastRing.GetComponent<Renderer>().sharedMaterial = ringMat;

            var lightGo = new GameObject("OrbPointLight");
            lightGo.transform.SetParent(_energyOrbRoot.transform, false);
            lightGo.transform.localPosition = Vector3.up * 3.2f;
            _energyOrbLight = lightGo.AddComponent<Light>();
            _energyOrbLight.type = LightType.Point;
            _energyOrbLight.color = new Color(0.92f, 0.52f, 1.0f);
            _energyOrbLight.range = 28f;
            _energyOrbLight.intensity = 22f;
        }

        private void UpdateEnergyOrbVfx(float dt)
        {
            if (_impactFlashTimer > 0f && _impactFlashLight != null)
            {
                _impactFlashTimer -= dt;
                _impactFlashLight.intensity = Mathf.Max(0f, (_impactFlashTimer / 0.55f) * 45f);
                if (_impactFlashTimer <= 0f) _impactFlashLight.enabled = false;
            }

            if (_energyOrbRoot == null) return;
            var orb = Brain.ActiveLightOrb;
            if (!orb.IsActive)
            {
                if (_energyOrbRoot.activeSelf) _energyOrbRoot.SetActive(false);
                return;
            }

            if (!_energyOrbRoot.activeSelf) _energyOrbRoot.SetActive(true);
            float gy = Brain.SampleElevation(orb.CenterX, orb.CenterZ);
            _energyOrbRoot.transform.position = new Vector3(orb.CenterX, gy, orb.CenterZ);

            // Pulsa freneticamente à medida que os 2,0s chegam perto do impacto!
            float prog = orb.ProgressNormalized;
            float pulse = 1.0f + Mathf.Sin(Time.time * (10f + prog * 18f)) * 0.16f;
            _energyOrbSphere.transform.localScale = Vector3.one * (2.6f + prog * 2.4f) * pulse;
            _energyOrbLight.intensity = 16f + prog * 24f;
        }

        private void OnDestroy()
        {
            if (_energyOrbRoot != null) Destroy(_energyOrbRoot);
            if (_impactFlashLight != null) Destroy(_impactFlashLight.gameObject);
        }
    }
}
