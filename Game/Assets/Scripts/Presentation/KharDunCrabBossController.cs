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
    ///   telegraph rúnico projetado no chão (raio = raio de dano 7,5m) + núcleo de plasma (ColossoPowerVfx),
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

        // VFX AAA do Especial "Bolão de Luz e Energia" (2.0s delay): telegraph rúnico, núcleo de plasma, impacto em pool
        private ColossoPowerVfx _powerVfx;
        private Vector3 _lastTargetPos;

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
            _bossRenderers = GetComponentsInChildren<Renderer>(true);
            ApplyCosmicCrabMaterialIfUntextured();
            _bossRenderers = GetComponentsInChildren<Renderer>(true);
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
            }

            // 3) Bolão de Luz: telegraph (raio = raio de dano), carga, hold de antecipação e impacto (Raio 7.5m, Delay 2.0s)
            _lastTargetPos = targetWorldPos;
            if (_powerVfx != null) _powerVfx.Tick(Brain.ActiveLightOrb, dt, targetWorldPos);
        }

        /// <summary>Gancho do combate no dano massivo do retorno; o VFX já estoura no Tick (não duplica).</summary>
        public void TriggerReturnImpactFlash(Vector3 impactCenter)
        {
            if (_powerVfx != null) _powerVfx.NotifyGameplayImpact(impactCenter, Brain.ActiveLightOrb.RadiusMeters, _lastTargetPos);
        }

        private void SyncWorldPositionImmediate()
        {
            float groundY = Brain.SampleElevation(Brain.PosX, Brain.PosZ);
            transform.position = new Vector3(Brain.PosX, groundY + FootOffsetY, Brain.PosZ);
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

        /// <summary>Monta o VFX AAA do Especial (ColossoPowerVfx). Nome mantido para não conflitar com fix/boss-arena-no-checkpoint.</summary>
        private void BuildEnergyOrbVfx()
        {
            if (_powerVfx == null) _powerVfx = ColossoPowerVfx.Create((x, z) => Brain != null ? Brain.SampleElevation(x, z) : 0f);
        }

        private void OnDestroy()
        {
            if (_powerVfx != null) Destroy(_powerVfx.gameObject);
        }
    }
}
