using System;
using System.Collections.Generic;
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
        /// <summary>Timestamp (Time.unscaledTime) em que o clímax de abertura foi concluído, ou -1 se ainda não ocorreu.</summary>
        public float OpenedTimestamp { get; private set; } = -1f;

        [Header("Referências Visuais")]
        public Transform VisualRoot;
        public Transform ProceduralLidPivot;
        public Light GlowLight;
        public ParticleSystem BurstParticles;
        public Transform ClosedModelRoot;
        public Transform OpenModelRoot;
        /// <summary>Névoa dourada + fagulhas + luz quente do baú aberto (criada sob demanda).</summary>
        public ChestGoldMistVfx GoldMist;

        private Quaternion _restLocalRotation = Quaternion.identity;
        private Vector3 _restLocalScale = Vector3.one;
        private float _animElapsed;
        private float _animDuration = DefaultShakeDurationSeconds;
        private Action _onFlashClimax;
        private Renderer[] _cachedRenderers;
        private MaterialPropertyBlock _mpb;
        private float _idlePhase;
        private Color _glowBaseColor = Color.white;
        private bool _isSkyDropping;
        private float _skyDropElapsed;
        private float _skyDropDuration = 0.78f;
        private float _skyDropStartOffsetY = 4.2f;
        private Vector3 _restVisualLocalPos = Vector3.zero;
        private GameObject _superBeaconBeam;

        /// <summary>Prompt de interação some no baú já aberto (e durante a animação de abertura).</summary>
        public bool CanShowInteractPrompt => !IsOpened && !IsOpeningAnimationPlaying;

        /// <summary>
        /// Dispara queda física do céu com quique elástico + feixe dourado de destaque quando um Super Baú
        /// é dropado por um Chefe (100%) ou General (1%), deixando impossível não ver o baú caindo na arena!
        /// </summary>
        public void TriggerSkyDropArrival(float dropHeightMeters = 4.2f, float durationSeconds = 0.78f)
        {
            if (VisualRoot == null) return;
            if (!_isSkyDropping)
                _restVisualLocalPos = VisualRoot.localPosition;
            _skyDropStartOffsetY = Mathf.Max(0.8f, dropHeightMeters);
            _skyDropDuration = Mathf.Max(0.30f, durationSeconds);
            _skyDropElapsed = 0f;
            _isSkyDropping = true;
            VisualRoot.localRotation = _restLocalRotation;
            VisualRoot.localScale = _restLocalScale;
            VisualRoot.localPosition = _restVisualLocalPos + Vector3.up * _skyDropStartOffsetY;
            EnsureSuperDropBeacon(visible: true);
        }

        private void EnsureSuperDropBeacon(bool visible)
        {
            if (ChestKind != TreasureChestKind.Super) return;
            if (!visible)
            {
                if (_superBeaconBeam != null) _superBeaconBeam.SetActive(false);
                return;
            }
            if (_superBeaconBeam == null)
            {
                _superBeaconBeam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                _superBeaconBeam.name = "SuperChestGoldenBeacon";
                _superBeaconBeam.transform.SetParent(transform, false);
                _superBeaconBeam.transform.localPosition = new Vector3(0f, 3.8f, 0f);
                _superBeaconBeam.transform.localScale = new Vector3(0.55f, 3.8f, 0.55f);
                var col = _superBeaconBeam.GetComponent<Collider>();
                if (col != null) Destroy(col);
                var mr = _superBeaconBeam.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                    var mat = new Material(sh) { name = "PD_SuperChestGoldenBeacon" };
                    if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                    if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                    if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = 3020;
                    Color beamCol = new Color(1.0f, 0.84f, 0.28f, 0.22f);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", beamCol);
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", beamCol);
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }
            _superBeaconBeam.SetActive(true);
        }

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
            _restVisualLocalPos = VisualRoot.localPosition;
            if (GlowLight != null) _glowBaseColor = GlowLight.color;
            RefreshCachedRenderers();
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
            if (!opened) OpenedTimestamp = -1f;
            if (IsOpeningAnimationPlaying) return;

            if (GlowLight != null)
            {
                GlowLight.enabled = !opened;
                if (!opened)
                {
                    GlowLight.intensity = ChestKind == TreasureChestKind.Super ? 5.6f : 3.2f;
                    GlowLight.color = _glowBaseColor;
                }
            }
            if (ProceduralLidPivot != null)
            {
                ProceduralLidPivot.localRotation = opened ? Quaternion.Euler(-78f, 0f, 0f) : Quaternion.identity;
            }
            ApplyOpenedModelSwap(opened, playImpactFx: false);
            if (opened)
            {
                EnsureSuperDropBeacon(visible: false);
                ApplyEmissionBoost(0.25f, warmGold: true);
                EnsureGoldMist()?.SetOpened(true);   // baú já aberto no load: só o loop suave, sem burst
            }
            else if (GoldMist != null)
            {
                GoldMist.SetOpened(false);
            }
        }

        /// <summary>
        /// Restaura o baú para o estado fechado e interagível caso TryOpenTreasureChest falhe no backend,
        /// impedindo que o baú fique preso como aberto e impossível de resgatar.
        /// </summary>
        public void RevertFailedOpen()
        {
            IsOpeningAnimationPlaying = false;
            IsOpened = false;
            OpenedTimestamp = -1f;
            _animElapsed = 0f;
            _onFlashClimax = null;
            _isSkyDropping = false;

            if (VisualRoot != null)
            {
                VisualRoot.localPosition = _restVisualLocalPos;
                VisualRoot.localRotation = _restLocalRotation;
                VisualRoot.localScale = _restLocalScale;
            }
            if (ProceduralLidPivot != null)
                ProceduralLidPivot.localRotation = Quaternion.identity;
            if (BurstParticles != null)
                BurstParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (GlowLight != null)
            {
                GlowLight.enabled = true;
                GlowLight.intensity = ChestKind == TreasureChestKind.Super ? 5.6f : 3.2f;
                GlowLight.range = ChestKind == TreasureChestKind.Super ? 8.5f : 6.5f;
                GlowLight.color = _glowBaseColor;
            }

            if (OpenModelRoot != null)
                OpenModelRoot.GetComponent<ChestLidHinge>()?.SetOpenInstant(false);
            ApplyOpenedModelSwap(false, playImpactFx: false);
            if (GoldMist != null)
                GoldMist.SetOpened(false);
            if (_superBeaconBeam != null && ChestKind == TreasureChestKind.Super)
                EnsureSuperDropBeacon(visible: true);
            ApplyEmissionBoost(ChestKind == TreasureChestKind.Super ? 2.1f : 0.25f, warmGold: true);
        }

        /// <summary>Cria a névoa dourada na boca do baú (medida pela malha fechada; tamanho igual ao aberto).</summary>
        public ChestGoldMistVfx EnsureGoldMist()
        {
            if (GoldMist != null) return GoldMist;
            Transform measure = ClosedModelRoot != null ? ClosedModelRoot
                : (OpenModelRoot != null ? OpenModelRoot : (VisualRoot != null ? VisualRoot : transform));
            TreasureChestModelFit.TryGetMouth(measure, transform, out var mouth, out var mouthSize);
            GoldMist = ChestGoldMistVfx.Ensure(transform, mouth, mouthSize);
            return GoldMist;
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

            if (useOpenMesh && ClosedModelRoot != null)
                TreasureChestModelFit.MatchPose(OpenModelRoot, ClosedModelRoot);

            if (ClosedModelRoot != null)
                ClosedModelRoot.gameObject.SetActive(!useOpenMesh);
            if (OpenModelRoot != null)
                OpenModelRoot.gameObject.SetActive(useOpenMesh);

            RefreshCachedRenderers();

            // Sem "pop" de escala: fechado e aberto têm o mesmo tamanho/pose (TreasureChestModelFit),
            // a troca fica escondida no pico do brilho + sopro de névoa dourada.
            if (VisualRoot != null)
                VisualRoot.localScale = _restLocalScale;

            // Baú articulado: a tampa do próprio baú abre (0→105° em 0,6 s, ease-out); no load já fica aberta.
            var hinge = useOpenMesh && OpenModelRoot != null ? OpenModelRoot.GetComponent<ChestLidHinge>() : null;
            if (hinge != null)
            {
                if (playImpactFx) hinge.PlayOpen();
                else hinge.SetOpenInstant(true);
            }
            if (opened && playImpactFx)
                EnsureGoldMist()?.PlayOpenBurst();
        }

        private void RefreshCachedRenderers()
        {
            var root = VisualRoot != null ? VisualRoot : transform;
            var all = root.GetComponentsInChildren<Renderer>(false);
            var filtered = new List<Renderer>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                var r = all[i];
                if (r == null) continue;
                if (r is ParticleSystemRenderer) continue;
                if (string.Equals(r.gameObject.name, "SuperChestGoldenBeacon", StringComparison.Ordinal)) continue;
                filtered.Add(r);
            }
            _cachedRenderers = filtered.ToArray();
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
                if (_isSkyDropping)
                {
                    _isSkyDropping = false;
                    VisualRoot.localPosition = _restVisualLocalPos;
                }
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

            if (_isSkyDropping)
            {
                _skyDropElapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(_skyDropElapsed / _skyDropDuration);
                // Queda acelerada (0..0.68) + quique elástico no impacto (0.68..1.0)
                float hNorm;
                if (u < 0.68f)
                {
                    float f = u / 0.68f;
                    hNorm = 1f - f * f;
                }
                else
                {
                    float b = (u - 0.68f) / 0.32f;
                    hNorm = Mathf.Sin(b * Mathf.PI) * 0.16f * (1f - 0.45f * b);
                }
                VisualRoot.localPosition = _restVisualLocalPos + Vector3.up * (_skyDropStartOffsetY * hNorm);
                if (u >= 1f)
                {
                    _isSkyDropping = false;
                    VisualRoot.localPosition = _restVisualLocalPos;
                    if (BurstParticles != null) BurstParticles.Play();
                    GameAudioManager.Instance?.PlaySfx(GameSfxKind.LevelUp, 0.72f);
                }
            }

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
                    GlowLight.color = Color.Lerp(_glowBaseColor, ChestGoldMistVfx.LightColor, u * u);
                }

                ApplyEmissionBoost(Mathf.Lerp(1.2f, ChestKind == TreasureChestKind.Super ? 5.5f : 3.8f, u * u));

                // 3) No clímax do brilho, abre a Tela do Loot do Baú!
                if (u >= 1.0f)
                {
                    VisualRoot.localRotation = _restLocalRotation;
                    VisualRoot.localScale = _restLocalScale;
                    IsOpeningAnimationPlaying = false;
                    IsOpened = true;
                    OpenedTimestamp = Time.unscaledTime;

                    if (ProceduralLidPivot != null)
                        ProceduralLidPivot.localRotation = Quaternion.Euler(-78f, 0f, 0f);
                    if (GlowLight != null)
                        GlowLight.enabled = false;
                    EnsureSuperDropBeacon(visible: false);
                    ApplyOpenedModelSwap(true, playImpactFx: true);
                    ApplyEmissionBoost(0.35f, warmGold: true);

                    var cb = _onFlashClimax;
                    _onFlashClimax = null;
                    cb?.Invoke();
                }
                return;
            }

            // Brilho idle pulsante enquanto o baú está fechado/aguardando clique
            if (!IsOpened)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (ChestKind == TreasureChestKind.Super ? 4.2f : 2.6f) + _idlePhase);
                if (ChestKind == TreasureChestKind.Super)
                {
                    if (GlowLight != null) GlowLight.intensity = Mathf.Lerp(4.6f, 7.6f, pulse);
                    ApplyEmissionBoost(Mathf.Lerp(2.1f, 3.0f, pulse)); // perfil ENCANTADO: pulso do baú sempre acima do limiar do Bloom
                }
                else
                {
                    if (GlowLight != null) GlowLight.intensity = Mathf.Lerp(2.4f, 4.0f, pulse);
                    ApplyEmissionBoost(Mathf.Lerp(0.25f, 0.65f, pulse), warmGold: true);
                }
            }
        }

        private void ApplyEmissionBoost(float multiplier, bool warmGold = false)
        {
            if (_cachedRenderers == null || _mpb == null) return;
            Color baseEm = ChestKind == TreasureChestKind.Super
                ? new Color(1.00f, 0.80f, 0.24f)
                : (warmGold ? new Color(1.00f, 0.70f, 0.28f) : new Color(0.28f, 0.86f, 1.00f));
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

        private void OnDestroy()
        {
            _onFlashClimax = null;
        }
    }
}
