using System;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Componente 3D clicável de Baú do Tesouro (Comum fechadinho ou Super Baú do Tesouro 3x):
    /// - Idle: brilho pulsante convidativo (dourado-ciano no Comum; aura solar/divina intensa no Super Baú).
    /// - Ao clicar (ou apertar E): balança vigorosamente para um lado e para o outro, aumenta o brilho HDR
    ///   e dispara partículas douradas/ciano; no clímax do brilho invoca o callback que abre a Tela de Loot do Baú!
    /// </summary>
    public sealed class TreasureChestInteractable3D : MonoBehaviour, IWorldInteractable
    {
        /// <summary>Trava de visual 3D: o baú (modelo no socket ou vizinho em cima dele) tem que existir.</summary>
        public float VisualSearchRadiusMeters => InteractableVisualGuard.DefaultSearchRadiusMeters;

        public const float DefaultShakeDurationSeconds = 0.72f;

        public string ChestId;
        public TreasureChestKind ChestKind = TreasureChestKind.Common;
        public string DisplayName = "Baú do Tesouro";
        public bool IsOpened;
        public bool IsOpeningAnimationPlaying { get; private set; }

        [Header("Referências Visuais")]
        public Transform VisualRoot;
        public Transform ProceduralLidPivot;
        public Light GlowLight;
        public ParticleSystem BurstParticles;
        public Transform ClosedModelRoot;
        public Transform OpenModelRoot;

        private Quaternion _restLocalRotation = Quaternion.identity;
        private Vector3 _restLocalScale = Vector3.one;
        private float _animElapsed;
        private float _animDuration = DefaultShakeDurationSeconds;
        private Action _onFlashClimax;
        private Renderer[] _cachedRenderers;
        private MaterialPropertyBlock _mpb;
        private float _idlePhase;
        private float _popElapsed = -1f;
        private const float OpenPopDurationSeconds = 0.18f;
        private const float OpenPopScalePunch = 0.12f;

        /// <summary>Prompt de interação some no baú já aberto (e durante a animação de abertura).</summary>
        public bool CanShowInteractPrompt => !IsOpened && !IsOpeningAnimationPlaying;

        private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");

        public void Configure(
            string chestId,
            TreasureChestKind kind,
            string displayName,
            Transform visualRoot,
            Transform proceduralLidPivot,
            Light glowLight,
            ParticleSystem burstParticles)
        {
            ChestId = chestId;
            ChestKind = kind;
            DisplayName = string.IsNullOrWhiteSpace(displayName)
                ? (kind == TreasureChestKind.Super ? "Super Baú do Tesouro" : "Baú do Tesouro")
                : displayName;
            VisualRoot = visualRoot != null ? visualRoot : transform;
            ProceduralLidPivot = proceduralLidPivot;
            GlowLight = glowLight;
            BurstParticles = burstParticles;

            _restLocalRotation = VisualRoot.localRotation;
            _restLocalScale = VisualRoot.localScale;
            _cachedRenderers = VisualRoot.GetComponentsInChildren<Renderer>(true);
            _mpb = new MaterialPropertyBlock();
            _idlePhase = Mathf.Abs((chestId ?? "").GetHashCode() % 100) * 0.06f;
        }

        public void BindModelRoots(Transform closedModelRoot, Transform openModelRoot)
        {
            ClosedModelRoot = closedModelRoot;
            OpenModelRoot = openModelRoot;
            if (OpenModelRoot != null)
                OpenModelRoot.gameObject.SetActive(IsOpened && TreasureChestCatalog.HasDedicatedOpenWorldModel(ChestKind));
            if (ClosedModelRoot != null && TreasureChestCatalog.HasDedicatedOpenWorldModel(ChestKind) && OpenModelRoot != null)
                ClosedModelRoot.gameObject.SetActive(!IsOpened);
            RefreshCachedRenderers();
        }

        public void SetOpenedVisual(bool opened)
        {
            IsOpened = opened;
            if (IsOpeningAnimationPlaying) return;

            if (GlowLight != null)
            {
                GlowLight.enabled = !opened;
                if (!opened)
                    GlowLight.intensity = ChestKind == TreasureChestKind.Super ? 5.6f : 3.2f;
            }
            if (ProceduralLidPivot != null)
            {
                ProceduralLidPivot.localRotation = opened ? Quaternion.Euler(-78f, 0f, 0f) : Quaternion.identity;
            }
            ApplyOpenedModelSwap(opened, playImpactFx: false);
            if (opened)
            {
                ApplyEmissionBoost(0.25f);
            }
        }

        /// <summary>
        /// Troca o modelo fechado pelo aberto (só o baú comum tem malha aberta dedicada).
        /// O Super Baú mantém o mesh atual + tampa procedimental, sem modelo inventado.
        /// </summary>
        public void ApplyOpenedModelSwap(bool opened, bool playImpactFx)
        {
            bool useOpenMesh = opened
                && TreasureChestCatalog.HasDedicatedOpenWorldModel(ChestKind)
                && OpenModelRoot != null;

            if (ClosedModelRoot != null)
                ClosedModelRoot.gameObject.SetActive(!useOpenMesh);
            if (OpenModelRoot != null)
                OpenModelRoot.gameObject.SetActive(useOpenMesh);

            RefreshCachedRenderers();

            if (useOpenMesh && playImpactFx)
            {
                if (BurstParticles != null)
                    BurstParticles.Play();
                _popElapsed = 0f;
            }
            else
            {
                _popElapsed = -1f;
                if (VisualRoot != null)
                    VisualRoot.localScale = _restLocalScale;
            }
        }

        private void RefreshCachedRenderers()
        {
            var root = VisualRoot != null ? VisualRoot : transform;
            _cachedRenderers = root.GetComponentsInChildren<Renderer>(false);
            if (_mpb == null)
                _mpb = new MaterialPropertyBlock();
        }

        /// <summary>
        /// Dispara a sequência cinematográfica de clique no Baú:
        /// balança para esquerda e direita + aumenta o brilho + explosão de partículas -> chama onFlashClimax!
        /// </summary>
        public bool TriggerShakeAndGlowOpen(Action onFlashClimax, float durationSeconds = DefaultShakeDurationSeconds)
        {
            if (IsOpened || IsOpeningAnimationPlaying) return false;

            IsOpeningAnimationPlaying = true;
            _animElapsed = 0f;
            _animDuration = Mathf.Max(0.25f, durationSeconds);
            _onFlashClimax = onFlashClimax;

            if (VisualRoot != null)
            {
                _restLocalRotation = VisualRoot.localRotation;
                _restLocalScale = VisualRoot.localScale;
            }
            if (GlowLight != null)
                GlowLight.enabled = true;

            if (BurstParticles != null)
                BurstParticles.Play();

            GameAudioManager.Instance?.PlaySfx(
                ChestKind == TreasureChestKind.Super ? GameSfxKind.LevelUp : GameSfxKind.UiSovereignsCoin,
                0.85f);
            SfxBus.RaiseChestOpened(transform.position, ChestKind == TreasureChestKind.Super); // world/chest_open · chest_super_open

            return true;
        }

        /// <summary>
        /// Curva pura e determinística do balanço lateral (esquerda ↔ direita) em graus.
        /// Possui oscilações claras para ambos os lados (+ e -) antes de estabilizar no clímax do brilho.
        /// </summary>
        public static float EvaluateRockAngleDegrees(float normalizedTime01)
        {
            float t = Mathf.Clamp01(normalizedTime01);
            // 3 ciclos rápidos de balanço esquerda/direita com envelope crescente no meio e amortecimento suave no pico
            float envelope = Mathf.Sin(t * Mathf.PI) * (1.0f - 0.18f * t);
            return Mathf.Sin(t * Mathf.PI * 6.0f) * 18.5f * envelope;
        }

        /// <summary>
        /// Curva pura e determinística da intensidade do brilho durante o balanço até o flash de abertura.
        /// </summary>
        public static float EvaluateGlowIntensity(float normalizedTime01, TreasureChestKind kind)
        {
            float t = Mathf.Clamp01(normalizedTime01);
            float baseIntensity = kind == TreasureChestKind.Super ? 5.6f : 3.2f;
            float peakIntensity = kind == TreasureChestKind.Super ? 26.0f : 16.5f;
            return Mathf.Lerp(baseIntensity, peakIntensity, t * t);
        }

        private void Update()
        {
            if (VisualRoot == null) return;

            if (IsOpeningAnimationPlaying)
            {
                _animElapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(_animElapsed / _animDuration);

                // 1) Balanço pra um lado e pro outro (Z principal + leve torção Y + pulsação elástica)
                float rockZ = EvaluateRockAngleDegrees(u);
                float rockY = Mathf.Sin(u * Mathf.PI * 3.0f) * 6.5f * Mathf.Sin(u * Mathf.PI);
                VisualRoot.localRotation = _restLocalRotation * Quaternion.Euler(0f, rockY, rockZ);

                float squash = 1.0f + Mathf.Sin(u * Mathf.PI) * (ChestKind == TreasureChestKind.Super ? 0.16f : 0.11f);
                float stretchXZ = 1.0f / Mathf.Sqrt(squash);
                VisualRoot.localScale = new Vector3(
                    _restLocalScale.x * stretchXZ,
                    _restLocalScale.y * squash,
                    _restLocalScale.z * stretchXZ);

                // 2) Explosão progressiva de brilho (Point Light + HDR Emission)
                if (GlowLight != null)
                {
                    GlowLight.enabled = true;
                    GlowLight.intensity = EvaluateGlowIntensity(u, ChestKind);
                    GlowLight.range = Mathf.Lerp(ChestKind == TreasureChestKind.Super ? 8.5f : 6.5f, 15.0f, u);
                }

                ApplyEmissionBoost(Mathf.Lerp(1.2f, ChestKind == TreasureChestKind.Super ? 5.5f : 3.8f, u * u));

                // 3) No clímax do brilho, abre a Tela do Loot do Baú!
                if (u >= 1.0f)
                {
                    VisualRoot.localRotation = _restLocalRotation;
                    VisualRoot.localScale = _restLocalScale;
                    IsOpeningAnimationPlaying = false;
                    IsOpened = true;

                    if (ProceduralLidPivot != null)
                        ProceduralLidPivot.localRotation = Quaternion.Euler(-78f, 0f, 0f);
                    if (GlowLight != null)
                        GlowLight.enabled = false;
                    ApplyOpenedModelSwap(true, playImpactFx: true);
                    ApplyEmissionBoost(0.35f);

                    var cb = _onFlashClimax;
                    _onFlashClimax = null;
                    cb?.Invoke();
                }
                return;
            }

            if (_popElapsed >= 0f && VisualRoot != null)
            {
                _popElapsed += Time.unscaledDeltaTime;
                float pu = Mathf.Clamp01(_popElapsed / OpenPopDurationSeconds);
                float punch = Mathf.Sin(pu * Mathf.PI) * OpenPopScalePunch;
                VisualRoot.localScale = _restLocalScale * (1f + punch);
                if (pu >= 1f)
                {
                    VisualRoot.localScale = _restLocalScale;
                    _popElapsed = -1f;
                }
            }

            // Brilho idle pulsante enquanto o baú está fechado/aguardando clique
            if (!IsOpened && GlowLight != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (ChestKind == TreasureChestKind.Super ? 4.2f : 2.6f) + _idlePhase);
                if (ChestKind == TreasureChestKind.Super)
                {
                    GlowLight.intensity = Mathf.Lerp(4.6f, 7.6f, pulse);
                    ApplyEmissionBoost(Mathf.Lerp(1.2f, 2.1f, pulse));
                }
                else
                {
                    GlowLight.intensity = Mathf.Lerp(2.4f, 4.0f, pulse);
                }
            }
        }

        private void ApplyEmissionBoost(float multiplier)
        {
            if (_cachedRenderers == null || _mpb == null) return;
            Color baseEm = ChestKind == TreasureChestKind.Super
                ? new Color(1.00f, 0.80f, 0.24f)
                : new Color(0.28f, 0.86f, 1.00f);
            Color hdr = baseEm * multiplier;

            for (int i = 0; i < _cachedRenderers.Length; i++)
            {
                var r = _cachedRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionColorPropId, hdr);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
