using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Snapshot imutável de telemetria da coreografia multi-estágio de habilidades.
    /// </summary>
    public struct ActiveSkillStageSnapshot
    {
        public bool IsActive;
        public SkillMasterUxProfile Profile;
        public int CurrentStageIndex;     // 0..StageCount-1
        public float TotalProgress01;     // 0..1
        public float StageProgress01;     // 0..1 dentro do estágio atual
        public float ElapsedSeconds;
        public float TotalDurationSeconds;
        public Color PrimaryColor;
        public Color SecondaryColor;
        public Color TertiaryColor;
        public int CastSequenceId;
        public bool IsAscendedLegendary;
        public string LegendaryModeTitle;
        public string RealityEffectTag;
        public string AccentColorHex;
    }

    /// <summary>
    /// Diretor Cinematográfico Zero-GC de Coreografia em 5 a 7 Estágios combinando:
    /// 1. SOLO (Decal Dinâmico VFX_SkillGroundDynamicLayer + 19 artes exclusivas + Detritos 3D Levitando/Caindo por Gravidade)
    /// 2. AMBIENTE (URP ColorAdjustments, Bloom, Fog e Luz Direcional com restauração 100% garantida)
    /// 3. CLIMA (Modulação bidirecional de DynamicCloudAndRainController + Micro-Clima 3D: chuva congelada/invertida, raios, nevasca, brasas, esporos, poeira)
    /// 4. DISTORÇÃO TEMPORAL & GRAVIDADE (Shader URP VFX_TemporalGravityDistortion com refração real + lenteamento gravitacional + dilatação temporal segura).
    /// </summary>
    public sealed class SkillMultiStageChoreographyDirector : MonoBehaviour
    {
        private sealed class ActiveSequence
        {
            public SkillMasterUxProfile Profile;
            public Vector3 CasterPos;
            public Vector3 TargetPos;
            public float GroundY;
            public float Elapsed;
            public float Duration;
            public int LastStageIndex = -1;
            public Color Primary;
            public Color Secondary;
            public Color Tertiary;
            public int SequenceId;
            public bool IsAscendedLegendary;
            public SkillLegendaryModeProfile LegendaryProfile;

            // Visuais 3D vinculados (reciclados ao concluir)
            public GameObject GroundQuad;
            public MeshRenderer GroundMr;
            public MaterialPropertyBlock GroundMpb;

            public GameObject StageArtQuad;
            public MeshRenderer StageArtMr;
            public MaterialPropertyBlock StageArtMpb;

            public GameObject DistortionDome;
            public MeshRenderer DistortionMr;
            public MaterialPropertyBlock DistortionMpb;

            public ParticleSystem MicroWeatherPs;
            public readonly List<DebrisPiece> Debris = new List<DebrisPiece>(SkillAscensionConstants.SafeTotalDebrisCap);
            public bool DebrisSlammed;
        }

        private sealed class DebrisPiece
        {
            public Transform T;
            public Vector3 BasePos;
            public float Angle;
            public float Radius;
            public float Phase;
            public float LiftMul;
            public Vector3 SpinAxis;
            public float SlamVelocity;
        }

        private struct VolumeSnapshot
        {
            public ColorAdjustments Adj;
            public bool AdjActive;
            public bool HadSat, HadCon, HadExp, HadFilter;
            public float Sat, Con, Exp;
            public Color Filter;

            public Bloom Bloom;
            public bool BloomActive;
            public bool HadBloomInt;
            public float BloomInt;
        }

        private readonly struct CastDedupeKey : IEquatable<CastDedupeKey>
        {
            public readonly int CasterCellX;
            public readonly int CasterCellY;
            public readonly int CasterCellZ;
            public readonly string SkillId;

            public CastDedupeKey(Vector3 casterPos, string skillId)
            {
                CasterCellX = Mathf.RoundToInt(casterPos.x * 2f);
                CasterCellY = Mathf.RoundToInt(casterPos.y * 2f);
                CasterCellZ = Mathf.RoundToInt(casterPos.z * 2f);
                SkillId = skillId != null ? skillId.ToLowerInvariant() : string.Empty;
            }

            public bool Equals(CastDedupeKey other) =>
                CasterCellX == other.CasterCellX
                && CasterCellY == other.CasterCellY
                && CasterCellZ == other.CasterCellZ
                && string.Equals(SkillId, other.SkillId, StringComparison.Ordinal);

            public override bool Equals(object obj) => obj is CastDedupeKey other && Equals(other);

            public override int GetHashCode() => HashCode.Combine(CasterCellX, CasterCellY, CasterCellZ, SkillId);
        }

        private static SkillMultiStageChoreographyDirector _instance;
        private static int _sequenceCounter;
        private static readonly Dictionary<CastDedupeKey, float> _lastTriggeredByCasterSkill =
            new Dictionary<CastDedupeKey, float>(32);
        public static bool AllowEditModeForTests;

        private readonly List<ActiveSequence> _active = new List<ActiveSequence>(6);
        private readonly Dictionary<string, Texture2D> _artCache = new Dictionary<string, Texture2D>(24);
        private readonly List<VolumeSnapshot> _volSnapshots = new List<VolumeSnapshot>(4);
        private bool _envCaptured;
        private Color _origFogColor;
        private Light _capturedSun;
        private Color _origSunColor;
        private float _origSunIntensity;

        // Shared meshes & materials (zero leaks, zero per-cast allocations!)
        private Mesh _quadMesh;
        private Mesh _debrisRockMesh;
        private Material _groundMat;
        private Material _stageArtMat;
        private Material _temporalDistortMat;
        private Material _debrisMat;
        private Material _microWeatherMat;
        private bool _warnedMissingGroundShader;
        private bool _warnedMissingDistortShader;

        private readonly Stack<GameObject> _groundQuadPool = new Stack<GameObject>(8);
        private readonly Stack<GameObject> _stageQuadPool = new Stack<GameObject>(8);
        private readonly Stack<GameObject> _distortQuadPool = new Stack<GameObject>(8);
        private readonly Stack<Transform> _debrisPool = new Stack<Transform>(36);
        private readonly Stack<ParticleSystem> _weatherPsPool = new Stack<ParticleSystem>(6);
        private readonly Stack<MaterialPropertyBlock> _mpbPool = new Stack<MaterialPropertyBlock>(12);

        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropClockTex = Shader.PropertyToID("_ClockTex");
        private static readonly int PropPrimaryColor = Shader.PropertyToID("_PrimaryColor");
        private static readonly int PropSecondaryColor = Shader.PropertyToID("_SecondaryColor");
        private static readonly int PropRimColor = Shader.PropertyToID("_RimColor");
        private static readonly int PropStageProgress = Shader.PropertyToID("_StageProgress");
        private static readonly int PropRevealRadius = Shader.PropertyToID("_RevealRadius");
        private static readonly int PropDissolveAmount = Shader.PropertyToID("_DissolveAmount");
        private static readonly int PropSpinSpeed = Shader.PropertyToID("_SpinSpeed");
        private static readonly int PropPulseIntensity = Shader.PropertyToID("_PulseIntensity");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropDistortionStrength = Shader.PropertyToID("_DistortionStrength");
        private static readonly int PropChromaticSplit = Shader.PropertyToID("_ChromaticSplit");
        private static readonly int PropGravitySign = Shader.PropertyToID("_GravitySign");
        private static readonly int PropTimeDirection = Shader.PropertyToID("_TimeDirection");
        private static readonly int PropClockOverlayAlpha = Shader.PropertyToID("_ClockOverlayAlpha");
        private static readonly int PropDesaturateInside = Shader.PropertyToID("_DesaturateInside");

        public static int ActiveSequenceCount => _instance != null ? _instance._active.Count : 0;
        public static int TotalTriggeredCount { get; private set; }
        public static ActiveSkillStageSnapshot FeaturedSnapshot { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            if (_instance != null)
            {
                SceneManager.sceneUnloaded -= _instance.HandleSceneUnloaded;
                _instance.ClearAllSequences();
            }
            _instance = null;
            _sequenceCounter = 0;
            _lastTriggeredByCasterSkill.Clear();
            TotalTriggeredCount = 0;
            FeaturedSnapshot = default;
            AllowEditModeForTests = false;
            EnvironmentColorTintEnabled = false;
            _microWeatherFadeGrad = null;
            _microWeatherSizeCurve = null;
        }

        private void OnEnable()
        {
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
        }

        private void HandleSceneUnloaded(Scene unloadedScene)
        {
            ClearAllSequences();
            FeaturedSnapshot = default;
            _lastTriggeredByCasterSkill.Clear();
        }

        public static SkillMultiStageChoreographyDirector EnsureInstance()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("_PlanetDiscover_SkillMultiStageDirector");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            _instance = go.AddComponent<SkillMultiStageChoreographyDirector>();
            return _instance;
        }

        /// <summary>
        /// Dispara a coreografia completa em 5..7 estágios (Solo + Ambiente + Clima + Tempo/Gravidade + UI-UX)
        /// para qualquer habilidade do jogo!
        /// </summary>
        public static void TriggerSkillChoreography(string skillId, Vector3 casterPos, Vector3 targetPos, float? explicitGroundY = null)
        {
            TriggerSkillChoreography(skillId, casterPos, targetPos, explicitGroundY, false);
        }

        /// <summary>
        /// Dispara a coreografia completa, expandindo automaticamente para o MODO LENDÁRIO (+2 estágios,
        /// fratura de realidade, raios fractais celestes e detritos extra) quando <paramref name="isAscended"/> é true.
        /// </summary>
        public static void TriggerSkillChoreography(string skillId, Vector3 casterPos, Vector3 targetPos, float? explicitGroundY, bool isAscended)
        {
            if (!Application.isPlaying && !AllowEditModeForTests) return;
            if (string.IsNullOrWhiteSpace(skillId)) return;

            string trimmed = skillId.Trim();
            if (TemporalSkillsChoreographyController.IsTemporalChoreographySkill(trimmed))
            {
                TotalTriggeredCount++;
                TemporalSkillsChoreographyController.Trigger(trimmed, casterPos, targetPos, explicitGroundY, null);
                if (!isAscended)
                {
                    var baseProf = SkillCinematicsAndUxCatalog.GetProfile(trimmed);
                    if (baseProf != null) PublishSnapshotForProfile(baseProf, 0f, 0f, false, null);
                    return;
                }
            }
            else if (VanguardSkillsChoreographyController.IsVanguardChoreographySkill(trimmed))
            {
                TotalTriggeredCount++;
                VanguardSkillsChoreographyController.Trigger(trimmed, casterPos, targetPos, explicitGroundY, null);
                if (!isAscended)
                {
                    var baseProf = SkillCinematicsAndUxCatalog.GetProfile(trimmed);
                    if (baseProf != null) PublishSnapshotForProfile(baseProf, 0f, 0f, false, null);
                    return;
                }
            }
            else if (VoidPathSkillsChoreographyController.IsVoidPathChoreographySkill(trimmed))
            {
                TotalTriggeredCount++;
                VoidPathSkillsChoreographyController.Trigger(trimmed, casterPos, targetPos, explicitGroundY, null);
                if (!isAscended)
                {
                    var baseProf = SkillCinematicsAndUxCatalog.GetProfile(trimmed);
                    if (baseProf != null) PublishSnapshotForProfile(baseProf, 0f, 0f, false, null);
                    return;
                }
            }

            var dedupeKey = new CastDedupeKey(casterPos, trimmed);
            float nowUnscaled = Application.isPlaying ? Time.unscaledTime : 0f;
            if (Application.isPlaying &&
                _lastTriggeredByCasterSkill.TryGetValue(dedupeKey, out float lastTriggerTime) &&
                nowUnscaled - lastTriggerTime < 0.14f)
                return;

            var profile = SkillCinematicsAndUxCatalog.GetProfile(trimmed);
            if (profile == null) return;

            SkillLegendaryModeProfile legProfile = null;
            if (isAscended)
            {
                legProfile = SkillLegendaryAscensionCatalog.GetProfile(trimmed);
                var extended = SkillLegendaryAscensionCatalog.BuildExtendedProfile(profile);
                if (extended != null) profile = extended;
            }

            if (_lastTriggeredByCasterSkill.Count > 64)
                _lastTriggeredByCasterSkill.Clear();
            _lastTriggeredByCasterSkill[dedupeKey] = nowUnscaled;

            var inst = EnsureInstance();
            inst.StartSequence(profile, casterPos, targetPos, explicitGroundY, isAscended, legProfile);
        }

        public static void PublishExternalSnapshot(ActiveSkillStageSnapshot snapshot)
        {
            FeaturedSnapshot = snapshot;
        }

        private static void PublishSnapshotForProfile(
            SkillMasterUxProfile profile, float elapsed, float duration,
            bool isAscended, SkillLegendaryModeProfile legProfile)
        {
            if (profile == null) return;
            float dur = duration > 0.1f ? duration : Mathf.Max(1.45f, profile.TotalDurationSeconds);
            float u = Mathf.Clamp01(elapsed / dur);
            int sIdx = profile.ResolveStageIndex(u);
            var st = profile.Stages != null && profile.Stages.Length > 0 ? profile.Stages[sIdx] : null;
            float stU = 0f;
            if (st != null)
            {
                float stLen = Mathf.Max(0.01f, st.NormalizedEndT - st.NormalizedStartT);
                stU = Mathf.Clamp01((u - st.NormalizedStartT) / stLen);
            }
            FeaturedSnapshot = new ActiveSkillStageSnapshot
            {
                IsActive = true,
                Profile = profile,
                CurrentStageIndex = sIdx,
                TotalProgress01 = u,
                StageProgress01 = stU,
                ElapsedSeconds = elapsed,
                TotalDurationSeconds = dur,
                PrimaryColor = ParseHex(profile.PrimaryHex, new Color(0.32f, 0.92f, 1f)),
                SecondaryColor = ParseHex(profile.SecondaryHex, new Color(1f, 0.84f, 0.36f)),
                TertiaryColor = ParseHex(profile.TertiaryHex, Color.white),
                CastSequenceId = ++_sequenceCounter,
                IsAscendedLegendary = isAscended,
                LegendaryModeTitle = legProfile != null ? legProfile.LegendaryTitlePt : "",
                RealityEffectTag = legProfile != null ? legProfile.RealityEffectTagPt : (profile.TemporalGravity != null ? profile.TemporalGravity.StatusLabelPt : ""),
                AccentColorHex = legProfile != null ? legProfile.AccentHex : profile.PrimaryHex
            };
        }

        /// <summary>Pulso curto de distorção temporal & lente gravitacional na Esquiva Perfeita.</summary>
        public static void TriggerPerfectDodgeTemporalPulse(Vector3 heroPos)
        {
            if (!Application.isPlaying && !AllowEditModeForTests) return;
            CombatCameraFeel.TriggerTemporalDilation(0.28f, 0.24f);
            CombatCameraFeel.TriggerFovPunch(3.2f, 0.26f);
            VisceralCombatImpactController.SpawnRealityDistortionCastStart(
                heroPos, new Color(0.28f, 0.96f, 1.0f, 1f), maxRadius: 5.4f, duration: 0.44f, distortionStrength: 0.088f);
        }

        public static void ResetAll()
        {
            if (_instance != null) _instance.ClearAllSequences();
            FeaturedSnapshot = default;
        }

        private void StartSequence(
            SkillMasterUxProfile profile, Vector3 casterPos, Vector3 targetPos,
            float? explicitGroundY, bool isAscended = false, SkillLegendaryModeProfile legProfile = null)
        {
            EnsureSharedAssets();
            TotalTriggeredCount++;
            _sequenceCounter++;

            // Garante teto leve de no máximo 3 sequências pesadas simultâneas
            while (_active.Count >= 3)
                FinishSequenceAt(0);

            float groundY = explicitGroundY.HasValue ? explicitGroundY.Value : Mathf.Min(casterPos.y, targetPos.y);
            if (VfxGroundAlign.TrySampleGround(targetPos + Vector3.up * 1.4f, out Vector3 hitPt, out _))
                groundY = hitPt.y;

            Color c1 = ParseHex(profile.PrimaryHex, new Color(0.32f, 0.92f, 1f));
            Color c2 = ParseHex(profile.SecondaryHex, new Color(1f, 0.84f, 0.36f));
            Color c3 = ParseHex(profile.TertiaryHex, Color.white);

            var seq = new ActiveSequence
            {
                Profile = profile,
                CasterPos = casterPos,
                TargetPos = new Vector3(targetPos.x, groundY, targetPos.z),
                GroundY = groundY,
                Elapsed = 0f,
                Duration = Mathf.Max(1.45f, profile.TotalDurationSeconds),
                Primary = c1,
                Secondary = c2,
                Tertiary = c3,
                SequenceId = _sequenceCounter,
                IsAscendedLegendary = isAscended,
                LegendaryProfile = legProfile
            };

            SpawnGroundLayer(seq);
            if (!string.Equals(profile.SkillId, ClonePathCatalog.SolMantoSolar, StringComparison.OrdinalIgnoreCase) || isAscended)
                SpawnStageArtLayer(seq);
            SpawnMicroWeatherLayer(seq);
            if (profile.TemporalGravity != null && profile.TemporalGravity.HasTemporalOrGravityEffect)
                SpawnTemporalDistortionLens(seq);
            if (profile.Ground != null && profile.Ground.LevitatingDebrisCount > 0)
                SpawnLevitatingDebris(seq);

            if (isAscended)
            {
                // Explosão inicial dourada/prismática de entrada do Modo Lendário
                VisceralCombatImpactController.SpawnRealityDistortionCastStart(
                    seq.TargetPos + Vector3.up * 0.4f, c1, maxRadius: 7.2f, duration: 0.56f, distortionStrength: 0.11f);
            }

            if (EnvironmentColorTintEnabled)
                CaptureEnvironmentIfNeeded();
            _active.Add(seq);
            StepSequenceStage(seq, 0f, 0f);
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            StepSimulation(Time.unscaledDeltaTime);
        }

        /// <summary>Avança toda a simulação com tempo não-escalado (assim o VFX/UI continua vivo durante Hit-Stop e Dilatação Temporal!).</summary>
        public void StepSimulation(float unscaledDt)
        {
            if (unscaledDt <= 0f) return;
            float dt = Mathf.Clamp(unscaledDt, 0.001f, 0.1f);

            if (_active.Count == 0)
            {
                if (FeaturedSnapshot.IsActive)
                    FeaturedSnapshot = default;
                RestoreEnvironmentIfCaptured();
                return;
            }

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var seq = _active[i];
                seq.Elapsed += dt;
                float u = Mathf.Clamp01(seq.Elapsed / seq.Duration);
                StepSequenceStage(seq, u, dt);

                if (seq.Elapsed >= seq.Duration)
                    FinishSequenceAt(i);
            }

            if (_active.Count > 0)
            {
                var top = _active[_active.Count - 1];
                float u = Mathf.Clamp01(top.Elapsed / top.Duration);
                int sIdx = top.Profile.ResolveStageIndex(u);
                var st = top.Profile.Stages[sIdx];
                float stLen = Mathf.Max(0.01f, st.NormalizedEndT - st.NormalizedStartT);
                float stU = Mathf.Clamp01((u - st.NormalizedStartT) / stLen);

                FeaturedSnapshot = new ActiveSkillStageSnapshot
                {
                    IsActive = true,
                    Profile = top.Profile,
                    CurrentStageIndex = sIdx,
                    TotalProgress01 = u,
                    StageProgress01 = stU,
                    ElapsedSeconds = top.Elapsed,
                    TotalDurationSeconds = top.Duration,
                    PrimaryColor = top.Primary,
                    SecondaryColor = top.Secondary,
                    TertiaryColor = top.Tertiary,
                    CastSequenceId = top.SequenceId,
                    IsAscendedLegendary = top.IsAscendedLegendary,
                    LegendaryModeTitle = top.LegendaryProfile != null ? top.LegendaryProfile.LegendaryTitlePt : "",
                    RealityEffectTag = top.LegendaryProfile != null
                        ? top.LegendaryProfile.RealityEffectTagPt
                        : (top.Profile.TemporalGravity != null ? top.Profile.TemporalGravity.StatusLabelPt : ""),
                    AccentColorHex = top.LegendaryProfile != null ? top.LegendaryProfile.AccentHex : top.Profile.PrimaryHex
                };

                ApplyEnvironmentAndWeatherFor(top, u);
            }
            else
            {
                FeaturedSnapshot = default;
                RestoreEnvironmentIfCaptured();
            }
        }

        private void StepSequenceStage(ActiveSequence seq, float u, float dt)
        {
            var prof = seq.Profile;
            int sIdx = prof.ResolveStageIndex(u);
            var st = prof.Stages[sIdx];
            float stLen = Mathf.Max(0.01f, st.NormalizedEndT - st.NormalizedStartT);
            float stU = Mathf.Clamp01((u - st.NormalizedStartT) / stLen);

            // Dispara eventos únicos ao entrar em cada um dos 5..7 estágios!
            if (sIdx != seq.LastStageIndex)
            {
                seq.LastStageIndex = sIdx;
                OnEnterStage(seq, st, sIdx);
            }

            // 1. Atualiza Camada de SOLO (VFX_SkillGroundDynamicLayer)
            if (seq.GroundQuad != null && seq.GroundMr != null)
            {
                float radius = prof.Ground != null ? prof.Ground.RadiusMeters : 3.4f;
                float scale = radius * 1.62f * Mathf.Lerp(0.76f, Mathf.Clamp(st.GroundScaleMul, 0.85f, 1.32f), Mathf.SmoothStep(0f, 1f, stU));
                seq.GroundQuad.transform.localScale = new Vector3(scale, scale, 1f);

                float reveal = u < 0.28f ? Mathf.SmoothStep(0.05f, 1.18f, u / 0.28f) : 1.18f;
                float dissolve = u > 0.72f ? Mathf.SmoothStep(0f, 1f, (u - 0.72f) / 0.28f) : 0f;
                float alpha = u < 0.10f ? (u / 0.10f) : (u > 0.78f ? 1f - (u - 0.78f) / 0.22f : 1f);

                seq.GroundMpb.SetFloat(PropStageProgress, u);
                seq.GroundMpb.SetFloat(PropRevealRadius, reveal);
                seq.GroundMpb.SetFloat(PropDissolveAmount, dissolve);
                seq.GroundMpb.SetFloat(PropPulseIntensity, 0.86f + Mathf.Clamp(st.LightIntensityMul, 0.5f, 1.8f) * 0.26f);
                seq.GroundMpb.SetFloat(PropAlpha, Mathf.Clamp01(alpha) * 0.76f);
                seq.GroundMr.SetPropertyBlock(seq.GroundMpb);
            }

            // 2. Atualiza Camada Aérea da Arte do Estágio Atual (alinhada à direção do golpe para cortes/investidas ou halo sutil sobre o selo)
            if (seq.StageArtQuad != null && seq.StageArtMr != null)
            {
                float pulseIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(stU / 0.22f));
                float pulseOut = stU > 0.68f ? 1f - Mathf.SmoothStep(0f, 1f, (stU - 0.68f) / 0.32f) : 1f;
                float baseR = prof.Ground != null ? prof.Ground.RadiusMeters : 3.2f;
                bool isDirectionalSlash = !string.IsNullOrEmpty(st.StageArtKey)
                    && (st.StageArtKey.IndexOf("slash", StringComparison.OrdinalIgnoreCase) >= 0
                        || st.StageArtKey.IndexOf("draconic", StringComparison.OrdinalIgnoreCase) >= 0);

                if (isDirectionalSlash)
                {
                    Vector3 castDir = seq.TargetPos - seq.CasterPos;
                    castDir.y = 0f;
                    if (castDir.sqrMagnitude < 0.001f) castDir = Vector3.forward;
                    else castDir.Normalize();
                    float yaw = Mathf.Atan2(castDir.x, castDir.z) * Mathf.Rad2Deg;
                    float curScale = baseR * 0.92f * Mathf.Lerp(0.75f, 1.18f, stU);
                    seq.StageArtQuad.transform.localScale = new Vector3(curScale, curScale, 1f);
                    seq.StageArtQuad.transform.position = seq.TargetPos + castDir * Mathf.Lerp(-0.35f, 0.35f, stU) + Vector3.up * 0.78f;
                    // Inclinação dinâmica de arco de corte alinhada ao eixo do ataque (nunca gira como disco branco no chão!)
                    seq.StageArtQuad.transform.rotation = Quaternion.Euler(74f, yaw - 90f, 12f * (stU - 0.5f));
                    seq.StageArtMpb.SetFloat(PropSpinSpeed, 0f);
                }
                else
                {
                    float curScale = baseR * 1.18f * Mathf.Clamp(st.GroundScaleMul, 0.85f, 1.25f) * Mathf.Lerp(0.74f, 1.08f, stU);
                    seq.StageArtQuad.transform.localScale = new Vector3(curScale, curScale, 1f);
                    seq.StageArtQuad.transform.position = new Vector3(seq.TargetPos.x, seq.GroundY + 0.14f + u * 0.24f, seq.TargetPos.z);
                    seq.StageArtQuad.transform.rotation = Quaternion.Euler(90f, -seq.Elapsed * 28f, 0f);
                    seq.StageArtMpb.SetFloat(PropSpinSpeed, -0.45f);
                }

                seq.StageArtMpb.SetFloat(PropStageProgress, stU);
                seq.StageArtMpb.SetFloat(PropRevealRadius, 1.16f);
                seq.StageArtMpb.SetFloat(PropDissolveAmount, stU > 0.62f ? (stU - 0.62f) / 0.38f : 0f);
                seq.StageArtMpb.SetFloat(PropPulseIntensity, 0.82f + Mathf.Clamp(st.LightIntensityMul, 0.5f, 1.8f) * 0.24f);
                seq.StageArtMpb.SetFloat(PropAlpha, pulseIn * pulseOut * (isDirectionalSlash ? 0.72f : 0.58f));
                seq.StageArtMr.SetPropertyBlock(seq.StageArtMpb);
            }

            // 3. Atualiza Lente 3D de Distorção Temporal & Gravitacional
            if (seq.DistortionDome != null && seq.DistortionMr != null && prof.TemporalGravity != null)
            {
                var tg = prof.TemporalGravity;
                float env = u < 0.16f ? (u / 0.16f) : (u > 0.78f ? 1f - (u - 0.78f) / 0.22f : 1f);
                float domeScale = Mathf.Lerp(1.2f, (prof.Ground != null ? prof.Ground.RadiusMeters : 4.5f) * 1.2f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.35f)));
                seq.DistortionDome.transform.localScale = Vector3.one * domeScale;
                seq.DistortionDome.transform.position = seq.TargetPos + Vector3.up * 1.35f;

                var cam = Camera.main;
                if (cam != null)
                    seq.DistortionDome.transform.rotation = Quaternion.LookRotation(cam.transform.forward, cam.transform.up);

                float gravSign = tg.GravityMultiplier < -0.1f ? -1f : (tg.GravityMultiplier > 1.35f ? 1f : 0f);
                float timeDir = tg.LocalTimeScale < -0.1f ? -1.4f : (tg.LocalTimeScale < 0.22f ? 0.15f : tg.LocalTimeScale);

                seq.DistortionMpb.SetFloat(PropStageProgress, u);
                seq.DistortionMpb.SetFloat(PropDistortionStrength, tg.RefractionStrength * env * 0.5f);
                seq.DistortionMpb.SetFloat(PropChromaticSplit, tg.ChromaticSplit * env * 0.5f);
                seq.DistortionMpb.SetFloat(PropGravitySign, gravSign);
                seq.DistortionMpb.SetFloat(PropTimeDirection, timeDir);
                seq.DistortionMpb.SetFloat(PropClockOverlayAlpha, tg.ClockworkOverlayAlpha * env);
                seq.DistortionMpb.SetFloat(PropDesaturateInside, tg.DesaturationInside * env * 0.5f);
                seq.DistortionMpb.SetFloat(PropAlpha, env * 0.5f);
                seq.DistortionMr.SetPropertyBlock(seq.DistortionMpb);
            }

            // 4. Física Real dos Detritos 3D Levitando & Despencando por Gravidade Manipulada!
            UpdateLevitatingDebris(seq, u, sIdx, dt);
        }

        private void OnEnterStage(ActiveSequence seq, SkillStageCue st, int sIdx)
        {
            var prof = seq.Profile;

            // Troca a textura de arte da camada aérea para a arte específica DESTE estágio (5..7 estágios únicos!)
            if (seq.StageArtMpb != null && !string.IsNullOrEmpty(st.StageArtKey))
            {
                var tex = LoadStageArt(st.StageArtKey);
                if (tex != null) seq.StageArtMpb.SetTexture(PropMainTex, tex);
            }

            // Câmera Cinematográfica por Estágio (FOV anticipation / climax kick + micro-shake)
            if (Mathf.Abs(st.CameraFovDelta) > 0.15f)
                CombatCameraFeel.TriggerFovPunch(st.CameraFovDelta, Mathf.Max(0.18f, (st.NormalizedEndT - st.NormalizedStartT) * seq.Duration));
            if (st.CameraShake > 0.05f)
                CombatCameraFeel.TriggerShake(st.CameraShake, 0.22f);

            // Luz Dinâmica por Estágio (sem sombra, 60fps safe)
            Color stageCol = sIdx % 2 == 0 ? seq.Primary : seq.Secondary;
            VfxDynamicLightPool.SpawnFlashLight(
                seq.TargetPos + Vector3.up * 1.3f,
                stageCol,
                peakIntensity: 3.8f * st.LightIntensityMul,
                range: Mathf.Clamp((prof.Ground != null ? prof.Ground.RadiusMeters : 4f) * 2.1f, 5f, 15f),
                duration: Mathf.Max(0.24f, (st.NormalizedEndT - st.NormalizedStartT) * seq.Duration));

            // Clímax ou Mudança Climática: aciona raios celestes em tempestades e dilatação temporal em magias de tempo!
            if (st.Role == SkillStageRole.AtmosphereShift || st.Role == SkillStageRole.ClimaxRupture)
            {
                bool weatherThunder = prof.Weather != null && prof.Weather.Mode == SkillWeatherMode.IonizedThunderStorm;
                if (weatherThunder || (seq.IsAscendedLegendary && st.Role == SkillStageRole.ClimaxRupture))
                {
                    int bolts = seq.IsAscendedLegendary && seq.LegendaryProfile != null
                        ? Mathf.Clamp(seq.LegendaryProfile.SkyLightningBolts, 1, 4)
                        : 1;
                    for (int b = 0; b < bolts; b++)
                    {
                        Color boltCol = b % 2 == 0 ? seq.Primary : seq.Secondary;
                        ProceduralFractalLightningRenderer.SpawnSkyStrike(
                            seq.TargetPos + new Vector3(UnityEngine.Random.Range(-2.2f, 2.2f), 0f, UnityEngine.Random.Range(-2.2f, 2.2f)),
                            boltCol, skyHeight: seq.IsAscendedLegendary ? 19f : 16f, subBranches: seq.IsAscendedLegendary ? 4 : 3, duration: seq.IsAscendedLegendary ? 0.44f : 0.34f);
                    }
                }

                if (st.Role == SkillStageRole.ClimaxRupture && prof.TemporalGravity != null && prof.TemporalGravity.CameraTimeDilationSeconds > 0.05f)
                {
                    CombatCameraFeel.TriggerTemporalDilation(
                        prof.TemporalGravity.CameraTimeDilationScale,
                        prof.TemporalGravity.CameraTimeDilationSeconds);
                }
            }
        }

        private void UpdateLevitatingDebris(ActiveSequence seq, float u, int stageIdx, float dt)
        {
            if (seq.Debris.Count == 0 || seq.Profile.Ground == null) return;
            var g = seq.Profile.Ground;
            var tg = seq.Profile.TemporalGravity;
            bool isGravityLift = tg != null && tg.GravityMultiplier < 0f;
            bool isSingularity = tg != null && tg.Mode == TemporalDistortionMode.SingularityCollapse;
            bool isFrozen = tg != null && tg.Mode == TemporalDistortionMode.ChronoFreezeStasis && u > 0.32f && u < 0.74f;
            bool shouldSlam = g.DebrisSlamStageIndex > 0 && (stageIdx + 1) >= g.DebrisSlamStageIndex;

            if (shouldSlam && !seq.DebrisSlammed)
            {
                seq.DebrisSlammed = true;
                CombatCameraFeel.TriggerShake(0.26f, 0.20f);
            }

            for (int i = 0; i < seq.Debris.Count; i++)
            {
                var d = seq.Debris[i];
                if (d.T == null) continue;

                float targetY;
                if (shouldSlam)
                {
                    d.SlamVelocity += 28f * dt;
                    Vector3 cur = d.T.position;
                    float ny = Mathf.Max(seq.GroundY + 0.08f, cur.y - d.SlamVelocity * dt);
                    d.T.position = new Vector3(cur.x, ny, cur.z);
                    float fadeScale = u > 0.78f ? Mathf.Lerp(1f, 0f, (u - 0.78f) / 0.22f) : 1f;
                    d.T.localScale = Vector3.one * (0.16f + (i % 4) * 0.055f) * fadeScale;
                    continue;
                }

                float liftCurve = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.42f));
                float fadeOut = u > 0.78f ? 1f - Mathf.SmoothStep(0f, 1f, (u - 0.78f) / 0.22f) : 1f;
                float hoverWave = isFrozen ? 0f : Mathf.Sin(seq.Elapsed * 3.4f + d.Phase) * 0.22f;
                targetY = seq.GroundY + 0.14f + g.DebrisLiftHeightMeters * d.LiftMul * liftCurve * (isGravityLift ? 1.15f : 0.9f) + hoverWave;

                float orbitSpeed = isFrozen ? 0.04f : (isSingularity ? 2.4f : (isGravityLift ? -1.1f : 0.85f));
                d.Angle += orbitSpeed * dt;
                float rad = isSingularity ? Mathf.Lerp(d.Radius, d.Radius * 0.38f, Mathf.Clamp01(u * 1.25f)) : d.Radius;
                Vector3 pos = new Vector3(
                    seq.TargetPos.x + Mathf.Cos(d.Angle) * rad,
                    targetY,
                    seq.TargetPos.z + Mathf.Sin(d.Angle) * rad);
                d.T.position = pos;
                if (!isFrozen)
                    d.T.Rotate(d.SpinAxis, (95f + (i % 5) * 35f) * dt, Space.Self);
                d.T.localScale = Vector3.one * (0.16f + (i % 4) * 0.055f) * fadeOut;
            }
        }

        // ==================== AMBIENTE & CLIMA (RESTAURÁVEIS) ====================

        /// <summary>
        /// Controla se habilidades aplicam tingimento global de cor no ambiente (neblina, cor do sol,
        /// ColorAdjustments/Bloom do URP Volume e tingimento das nuvens). Desativado por padrão para
        /// manter a paleta natural e limpa do cenário sem poluição visual durante combate.
        /// </summary>
        public static bool EnvironmentColorTintEnabled = false;

        private void CaptureEnvironmentIfNeeded()
        {
            if (!EnvironmentColorTintEnabled || _envCaptured) return;
            _envCaptured = true;
            _origFogColor = RenderSettings.fogColor;
            _capturedSun = RenderSettings.sun;
            if (_capturedSun != null)
            {
                _origSunColor = _capturedSun.color;
                _origSunIntensity = _capturedSun.intensity;
            }

            _volSnapshots.Clear();
            var volumes = FindObjectsByType<Volume>(FindObjectsSortMode.None);
            for (int i = 0; i < volumes.Length; i++)
            {
                var v = volumes[i];
                if (v == null) continue;
                var p = v.profile != null ? v.profile : v.sharedProfile;
                if (p == null) continue;
                var snap = new VolumeSnapshot();
                bool any = false;
                if (p.TryGet(out ColorAdjustments adj) && adj != null)
                {
                    snap.Adj = adj;
                    snap.AdjActive = adj.active;
                    snap.HadSat = adj.saturation.overrideState; snap.Sat = adj.saturation.value;
                    snap.HadCon = adj.contrast.overrideState;   snap.Con = adj.contrast.value;
                    snap.HadExp = adj.postExposure.overrideState; snap.Exp = adj.postExposure.value;
                    snap.HadFilter = adj.colorFilter.overrideState; snap.Filter = adj.colorFilter.value;
                    any = true;
                }
                if (p.TryGet(out Bloom bloom) && bloom != null)
                {
                    snap.Bloom = bloom;
                    snap.BloomActive = bloom.active;
                    snap.HadBloomInt = bloom.intensity.overrideState;
                    snap.BloomInt = bloom.intensity.value;
                    any = true;
                }
                if (any) _volSnapshots.Add(snap);
            }
        }

        /// <summary>
        /// Alias compatível para <see cref="EnvironmentColorTintEnabled"/> (desligado por padrão):
        /// evita tingimento global forçado da cena inteira (fog/sol/colorFilter/bloom) ao lançar habilidades.
        /// </summary>
        public static bool EnableGlobalEnvironmentColorShift
        {
            get => EnvironmentColorTintEnabled;
            set => EnvironmentColorTintEnabled = value;
        }

        private void ApplyEnvironmentAndWeatherFor(ActiveSequence seq, float u)
        {
            float w = u < 0.14f ? (u / 0.14f) : (u > 0.76f ? 1f - (u - 0.76f) / 0.24f : 1f);
            w = Mathf.Clamp01(w);

            var env = seq.Profile.Environment;
            if (EnvironmentColorTintEnabled && env != null && _envCaptured)
            {
                Color lightTint = ParseHex(env.LightTintHex, seq.Primary);
                Color fogTint = ParseHex(env.FogTintHex, RenderSettings.fogColor);
                RenderSettings.fogColor = Color.Lerp(_origFogColor, fogTint, w * 0.52f);

                if (_capturedSun != null)
                {
                    _capturedSun.color = Color.Lerp(_origSunColor, lightTint, w * 0.45f);
                    float expScale = 1f + env.ExposureDelta * 0.45f * w;
                    _capturedSun.intensity = Mathf.Max(0.18f, _origSunIntensity * expScale);
                }

                for (int i = 0; i < _volSnapshots.Count; i++)
                {
                    var s = _volSnapshots[i];
                    if (s.Adj != null)
                    {
                        s.Adj.active = true;
                        s.Adj.saturation.Override(s.Sat + env.SaturationDelta * w);
                        s.Adj.contrast.Override(s.Con + env.ContrastDelta * w);
                        s.Adj.postExposure.Override(s.Exp + env.ExposureDelta * w);
                        s.Adj.colorFilter.Override(Color.Lerp(s.HadFilter ? s.Filter : Color.white, Color.Lerp(Color.white, lightTint, 0.35f), w));
                    }
                    if (s.Bloom != null)
                    {
                        s.Bloom.active = true;
                        s.Bloom.intensity.Override(s.BloomInt + env.BloomBoost * w);
                    }
                }
            }

            var weather = seq.Profile.Weather;
            var cloudCtrl = DynamicCloudAndRainController.ActiveInstance;
            if (weather != null && cloudCtrl != null)
            {
                bool reverseUp = weather.Mode == SkillWeatherMode.ChronoRainReverseUpward
                    || (seq.Profile.TemporalGravity != null && seq.Profile.TemporalGravity.GravityMultiplier <= -0.75f);
                cloudCtrl.ApplySkillWeatherModulation(
                    w,
                    weather.RainIntensityDelta,
                    EnvironmentColorTintEnabled ? weather.CloudDarkness01 : 0f,
                    weather.WeatherTimeScale,
                    EnvironmentColorTintEnabled ? seq.Primary : Color.white,
                    reverseUp);
            }
        }

        private void RestoreEnvironmentIfCaptured()
        {
            if (!_envCaptured) return;
            _envCaptured = false;

            RenderSettings.fogColor = _origFogColor;
            if (_capturedSun != null)
            {
                _capturedSun.color = _origSunColor;
                _capturedSun.intensity = _origSunIntensity;
                _capturedSun = null;
            }

            for (int i = 0; i < _volSnapshots.Count; i++)
            {
                var s = _volSnapshots[i];
                if (s.Adj != null)
                {
                    s.Adj.active = s.AdjActive;
                    if (s.HadSat) s.Adj.saturation.Override(s.Sat); else s.Adj.saturation.overrideState = false;
                    if (s.HadCon) s.Adj.contrast.Override(s.Con); else s.Adj.contrast.overrideState = false;
                    if (s.HadExp) s.Adj.postExposure.Override(s.Exp); else s.Adj.postExposure.overrideState = false;
                    if (s.HadFilter) s.Adj.colorFilter.Override(s.Filter); else s.Adj.colorFilter.overrideState = false;
                }
                if (s.Bloom != null)
                {
                    s.Bloom.active = s.BloomActive;
                    if (s.HadBloomInt) s.Bloom.intensity.Override(s.BloomInt); else s.Bloom.intensity.overrideState = false;
                }
            }
            _volSnapshots.Clear();

            var cloudCtrl = DynamicCloudAndRainController.ActiveInstance;
            if (cloudCtrl != null) cloudCtrl.ClearSkillWeatherModulation();
        }

        // ==================== SPAWNERS & POOLING ====================

        private void SpawnGroundLayer(ActiveSequence seq)
        {
            if (_groundMat == null) return;
            var go = AcquireQuad(_groundQuadPool, "SkillStage_GroundDecal", _groundMat);
            go.transform.position = new Vector3(seq.TargetPos.x, seq.GroundY + 0.055f, seq.TargetPos.z);
            go.transform.rotation = Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);
            var mr = go.GetComponent<MeshRenderer>();
            var mpb = AcquireMpb();
            string artKey = seq.Profile.Ground != null ? seq.Profile.Ground.GroundArtKey : "stage_kinetic_slash_crescent";
            var tex = LoadStageArt(artKey);
            if (tex != null) mpb.SetTexture(PropMainTex, tex);
            mpb.SetColor(PropPrimaryColor, seq.Primary);
            mpb.SetColor(PropSecondaryColor, seq.Secondary);
            mpb.SetFloat(PropSpinSpeed, seq.Profile.Ground != null ? seq.Profile.Ground.SpinSpeedRad : 0.45f);
            mpb.SetFloat(PropStageProgress, 0f);
            mpb.SetFloat(PropRevealRadius, 0.1f);
            mpb.SetFloat(PropDissolveAmount, 0f);
            mpb.SetFloat(PropAlpha, 1f);
            mr.SetPropertyBlock(mpb);
            go.SetActive(true);

            seq.GroundQuad = go;
            seq.GroundMr = mr;
            seq.GroundMpb = mpb;
        }

        private void SpawnStageArtLayer(ActiveSequence seq)
        {
            if (_stageArtMat == null) return;
            var go = AcquireQuad(_stageQuadPool, "SkillStage_ArtChoreography", _stageArtMat);
            go.transform.position = seq.TargetPos + Vector3.up * 0.4f;
            var mr = go.GetComponent<MeshRenderer>();
            var mpb = AcquireMpb();
            var tex = LoadStageArt(seq.Profile.Stages[0].StageArtKey);
            if (tex != null) mpb.SetTexture(PropMainTex, tex);
            mpb.SetColor(PropPrimaryColor, seq.Primary);
            mpb.SetColor(PropSecondaryColor, seq.Secondary);
            mpb.SetFloat(PropSpinSpeed, -0.55f);
            mpb.SetFloat(PropAlpha, 0.85f);
            mr.SetPropertyBlock(mpb);
            go.SetActive(true);

            seq.StageArtQuad = go;
            seq.StageArtMr = mr;
            seq.StageArtMpb = mpb;
        }

        private void SpawnTemporalDistortionLens(ActiveSequence seq)
        {
            if (_temporalDistortMat == null) return;
            var go = AcquireQuad(_distortQuadPool, "SkillStage_TemporalGravityLens", _temporalDistortMat);
            go.transform.position = seq.TargetPos + Vector3.up * 1.35f;
            var mr = go.GetComponent<MeshRenderer>();
            var mpb = AcquireMpb();
            bool isGravity = seq.Profile.TemporalGravity.Mode == TemporalDistortionMode.SingularityCollapse
                          || seq.Profile.TemporalGravity.Mode == TemporalDistortionMode.GravityLiftZeroG;
            var tex = LoadStageArt(isGravity ? "stage_gravity_lensing_vortex" : "stage_chrono_astrolabe_ring");
            if (tex != null) mpb.SetTexture(PropClockTex, tex);
            mpb.SetColor(PropRimColor, seq.Primary * 0.775f);
            mpb.SetColor(PropSecondaryColor, seq.Secondary * 0.675f);
            mr.SetPropertyBlock(mpb);
            go.SetActive(true);

            seq.DistortionDome = go;
            seq.DistortionMr = mr;
            seq.DistortionMpb = mpb;
        }

        private static Gradient _microWeatherFadeGrad;
        private static AnimationCurve _microWeatherSizeCurve;

        /// <summary>Mapeia cada modo climático para sua silhueta procedural AAA em VFX_SkillMicroParticle (0..4).</summary>
        public static int ResolveMicroWeatherShapeMode(SkillWeatherMode mode)
        {
            switch (mode)
            {
                case SkillWeatherMode.SeismicDustSquall:
                case SkillWeatherMode.IonizedThunderStorm:
                    return 1; // Agulhas / faíscas cinéticas e arcos elétricos nítidos
                case SkillWeatherMode.GlacialFrostFlurry:
                case SkillWeatherMode.CelestialCrepuscularRays:
                case SkillWeatherMode.PrismaticAuroraWave:
                case SkillWeatherMode.ChronoRainFreeze:
                    return 2; // Estrelas/cristais de 4 pontas cintilantes
                case SkillWeatherMode.TidalRainDownpour:
                case SkillWeatherMode.BarometricWindVortex:
                case SkillWeatherMode.ChronoRainReverseUpward:
                case SkillWeatherMode.GravityPressureSquall:
                    return 3; // Filetes aerodinâmicos de chuva/vento/gravidade/tempo invertido
                case SkillWeatherMode.BioSporeAcidMist:
                case SkillWeatherMode.AbyssalSkyEclipse:
                    return 4; // Névoa / esporos orgânicos volumétricos suaves
                default:
                    return 0; // Brasas / orbes luminosos suaves (HeatMirageEmbers, SubtleAmbientShift)
            }
        }

        public static Material ResolveMicroWeatherMaterial(SkillWeatherMode mode)
        {
            return VfxObjectPoolAndLibrary.GetMicroParticleMaterial(ResolveMicroWeatherShapeMode(mode));
        }

        private static void EnsureMicroWeatherCurves()
        {
            if (_microWeatherFadeGrad == null)
            {
                _microWeatherFadeGrad = new Gradient();
                _microWeatherFadeGrad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[]
                    {
                        new GradientAlphaKey(0f, 0f),
                        new GradientAlphaKey(0.88f, 0.16f),
                        new GradientAlphaKey(0.68f, 0.68f),
                        new GradientAlphaKey(0f, 1f)
                    });
            }
            if (_microWeatherSizeCurve == null)
            {
                _microWeatherSizeCurve = new AnimationCurve(
                    new Keyframe(0f, 0.35f),
                    new Keyframe(0.22f, 1.0f),
                    new Keyframe(0.75f, 0.85f),
                    new Keyframe(1f, 0.12f));
            }
        }

        private void SpawnMicroWeatherLayer(ActiveSequence seq)
        {
            if (seq.Profile.Weather == null) return;
            EnsureMicroWeatherCurves();

            ParticleSystem ps = null;
            while (_weatherPsPool.Count > 0 && ps == null)
                ps = _weatherPsPool.Pop();

            if (ps == null)
            {
                var go = new GameObject("SkillStage_MicroClimate");
                go.transform.SetParent(transform, false);
                ps = go.AddComponent<ParticleSystem>();
            }

            var w = seq.Profile.Weather;
            int shapeMode = ResolveMicroWeatherShapeMode(w.Mode);
            var mat = VfxObjectPoolAndLibrary.GetMicroParticleMaterial(shapeMode) ?? _microWeatherMat;

            ps.gameObject.SetActive(true);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            Vector3 castDir = seq.TargetPos - seq.CasterPos;
            castDir.y = 0f;
            if (castDir.sqrMagnitude < 0.001f) castDir = Vector3.forward;
            else castDir.Normalize();

            float grav = 0.0f;
            float speedMin = 0.8f, speedMax = 2.0f;
            float sizeMin = 0.05f, sizeMax = 0.14f;
            float lifeMin = 0.55f, lifeMax = 1.15f;
            float rate = 26f;
            float spawnYOffset = 1.6f;
            float noiseStrength = 0.35f;
            bool stretch = false;
            float lengthScale = 1.85f;
            float velocityScale = 0.045f;
            Quaternion emitterRot = Quaternion.Euler(-90f, 0f, 0f);
            ParticleSystemShapeType shapeType = ParticleSystemShapeType.Sphere;

            switch (w.Mode)
            {
                case SkillWeatherMode.SeismicDustSquall:
                    // Rajada direcional rasa de faíscas cinéticas e poeira luminosa ao longo do eixo do golpe/investida
                    grav = 0.35f; speedMin = 2.8f; speedMax = 5.4f;
                    sizeMin = 0.045f; sizeMax = 0.105f; lifeMin = 0.32f; lifeMax = 0.65f;
                    rate = 30f; spawnYOffset = 0.55f; noiseStrength = 0.45f;
                    stretch = true; lengthScale = 1.75f; velocityScale = 0.045f;
                    emitterRot = Quaternion.LookRotation((castDir + Vector3.up * 0.22f).normalized, Vector3.up);
                    shapeType = ParticleSystemShapeType.Cone;
                    break;
                case SkillWeatherMode.HeatMirageEmbers:
                    grav = -0.55f; speedMin = 1.1f; speedMax = 2.5f;
                    sizeMin = 0.05f; sizeMax = 0.13f; lifeMin = 0.70f; lifeMax = 1.35f;
                    rate = 32f; spawnYOffset = 0.45f; noiseStrength = 0.65f;
                    shapeType = ParticleSystemShapeType.Circle;
                    break;
                case SkillWeatherMode.IonizedThunderStorm:
                    grav = 0.05f; speedMin = 3.2f; speedMax = 6.2f;
                    sizeMin = 0.045f; sizeMax = 0.11f; lifeMin = 0.24f; lifeMax = 0.48f;
                    rate = 34f; spawnYOffset = 1.8f; noiseStrength = 1.25f;
                    stretch = true; lengthScale = 2.1f; velocityScale = 0.05f;
                    break;
                case SkillWeatherMode.GlacialFrostFlurry:
                    grav = 0.14f; speedMin = 0.5f; speedMax = 1.4f;
                    sizeMin = 0.06f; sizeMax = 0.15f; lifeMin = 0.85f; lifeMax = 1.55f;
                    rate = 30f; spawnYOffset = 2.8f; noiseStrength = 0.55f;
                    emitterRot = Quaternion.Euler(90f, 0f, 0f);
                    shapeType = ParticleSystemShapeType.Circle;
                    break;
                case SkillWeatherMode.TidalRainDownpour:
                    grav = 1.65f; speedMin = 3.6f; speedMax = 5.8f;
                    sizeMin = 0.04f; sizeMax = 0.085f; lifeMin = 0.45f; lifeMax = 0.75f;
                    rate = 42f; spawnYOffset = 4.4f; noiseStrength = 0.12f;
                    stretch = true; lengthScale = 2.4f; velocityScale = 0.06f;
                    emitterRot = Quaternion.Euler(98f, 12f, 0f);
                    shapeType = ParticleSystemShapeType.Circle;
                    break;
                case SkillWeatherMode.BioSporeAcidMist:
                case SkillWeatherMode.AbyssalSkyEclipse:
                    grav = -0.18f; speedMin = 0.4f; speedMax = 1.15f;
                    sizeMin = 0.18f; sizeMax = 0.42f; lifeMin = 0.90f; lifeMax = 1.65f;
                    rate = 18f; spawnYOffset = 0.45f; noiseStrength = 0.48f;
                    shapeType = ParticleSystemShapeType.Circle;
                    break;
                case SkillWeatherMode.BarometricWindVortex:
                    grav = -0.12f; speedMin = 2.6f; speedMax = 4.8f;
                    sizeMin = 0.045f; sizeMax = 0.10f; lifeMin = 0.40f; lifeMax = 0.78f;
                    rate = 32f; spawnYOffset = 1.0f; noiseStrength = 0.85f;
                    stretch = true; lengthScale = 2.0f; velocityScale = 0.05f;
                    emitterRot = Quaternion.LookRotation(castDir, Vector3.up);
                    break;
                case SkillWeatherMode.ChronoRainReverseUpward:
                    grav = -1.35f; speedMin = 2.2f; speedMax = 4.2f;
                    sizeMin = 0.045f; sizeMax = 0.095f; lifeMin = 0.65f; lifeMax = 1.15f;
                    rate = 36f; spawnYOffset = 0.35f; noiseStrength = 0.14f;
                    stretch = true; lengthScale = 2.3f; velocityScale = 0.055f;
                    shapeType = ParticleSystemShapeType.Circle;
                    break;
                case SkillWeatherMode.ChronoRainFreeze:
                    grav = 0.0f; speedMin = 0.02f; speedMax = 0.08f;
                    sizeMin = 0.06f; sizeMax = 0.15f; lifeMin = 1.10f; lifeMax = 1.75f;
                    rate = 28f; spawnYOffset = 1.85f; noiseStrength = 0.0f;
                    break;
                case SkillWeatherMode.GravityPressureSquall:
                    grav = 2.10f; speedMin = 3.2f; speedMax = 5.4f;
                    sizeMin = 0.045f; sizeMax = 0.095f; lifeMin = 0.40f; lifeMax = 0.70f;
                    rate = 36f; spawnYOffset = 4.2f; noiseStrength = 0.15f;
                    stretch = true; lengthScale = 2.4f; velocityScale = 0.06f;
                    emitterRot = Quaternion.Euler(90f, 0f, 0f);
                    shapeType = ParticleSystemShapeType.Circle;
                    break;
                case SkillWeatherMode.CelestialCrepuscularRays:
                case SkillWeatherMode.PrismaticAuroraWave:
                    grav = -0.22f; speedMin = 0.55f; speedMax = 1.35f;
                    sizeMin = 0.06f; sizeMax = 0.16f; lifeMin = 0.85f; lifeMax = 1.45f;
                    rate = 28f; spawnYOffset = 1.25f; noiseStrength = 0.42f;
                    shapeType = ParticleSystemShapeType.Circle;
                    break;
                default: // SubtleAmbientShift
                    grav = -0.14f; speedMin = 0.45f; speedMax = 1.15f;
                    sizeMin = 0.05f; sizeMax = 0.12f; lifeMin = 0.70f; lifeMax = 1.25f;
                    rate = 22f; spawnYOffset = 1.1f; noiseStrength = 0.32f;
                    break;
            }

            ps.transform.SetPositionAndRotation(
                new Vector3(seq.TargetPos.x, seq.GroundY + spawnYOffset, seq.TargetPos.z),
                emitterRot);

            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true; // Continua vivo durante hit-stop e dilatação!
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.gravityModifier = grav;
            Color cA = new Color(seq.Primary.r, seq.Primary.g, seq.Primary.b, 0.88f);
            Color cB = new Color(seq.Secondary.r, seq.Secondary.g, seq.Secondary.b, 0.78f);
            main.startColor = new ParticleSystem.MinMaxGradient(cA, cB);
            main.maxParticles = 56;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = shapeType;
            shape.angle = shapeType == ParticleSystemShapeType.Cone ? 28f : 0f;
            shape.radius = Mathf.Clamp((seq.Profile.Ground != null ? seq.Profile.Ground.RadiusMeters : 3.6f) * 0.75f, 1.4f, 5.2f);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            colLife.color = new ParticleSystem.MinMaxGradient(_microWeatherFadeGrad);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, _microWeatherSizeCurve);

            var noise = ps.noise;
            noise.enabled = noiseStrength > 0.01f;
            if (noise.enabled)
            {
                noise.strength = new ParticleSystem.MinMaxCurve(noiseStrength);
                noise.frequency = 0.85f;
                noise.scrollSpeed = new ParticleSystem.MinMaxCurve(0.45f);
                noise.quality = ParticleSystemNoiseQuality.Low;
            }

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = VfxQuality.Rate(rate);

            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
                if (stretch)
                {
                    r.lengthScale = lengthScale;
                    r.velocityScale = velocityScale;
                }
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            ps.Play();
            seq.MicroWeatherPs = ps;
        }

        private void SpawnLevitatingDebris(ActiveSequence seq)
        {
            var g = seq.Profile.Ground;
            int count = Mathf.Clamp(g.LevitatingDebrisCount, 0, SkillAscensionConstants.SafeTotalDebrisCap);
            float baseRad = Mathf.Clamp(g.RadiusMeters * 0.72f, 1.4f, 5.4f);

            for (int i = 0; i < count; i++)
            {
                Transform dt = null;
                while (_debrisPool.Count > 0 && dt == null) dt = _debrisPool.Pop();
                if (dt == null)
                {
                    var go = new GameObject("SkillStage_GravityDebris");
                    go.transform.SetParent(transform, false);
                    var mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = _debrisRockMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = _debrisMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    dt = go.transform;
                }
                float ang = (i / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.22f, 0.22f);
                float rad = baseRad * UnityEngine.Random.Range(0.45f, 1.15f);
                dt.position = new Vector3(seq.TargetPos.x + Mathf.Cos(ang) * rad, seq.GroundY + 0.1f, seq.TargetPos.z + Mathf.Sin(ang) * rad);
                dt.gameObject.SetActive(true);
                seq.Debris.Add(new DebrisPiece
                {
                    T = dt,
                    BasePos = dt.position,
                    Angle = ang,
                    Radius = rad,
                    Phase = i * 1.17f,
                    LiftMul = UnityEngine.Random.Range(0.65f, 1.35f),
                    SpinAxis = new Vector3(UnityEngine.Random.Range(-1f, 1f), 1f, UnityEngine.Random.Range(-1f, 1f)).normalized
                });
            }
        }

        private MaterialPropertyBlock AcquireMpb()
        {
            while (_mpbPool.Count > 0)
            {
                var cached = _mpbPool.Pop();
                if (cached != null)
                {
                    cached.Clear();
                    return cached;
                }
            }
            return new MaterialPropertyBlock();
        }

        private void ReleaseMpb(ref MaterialPropertyBlock mpb)
        {
            if (mpb == null) return;
            mpb.Clear();
            _mpbPool.Push(mpb);
            mpb = null;
        }

        private void FinishSequenceAt(int index)
        {
            var seq = _active[index];
            _active.RemoveAt(index);

            if (seq.GroundQuad != null)
            {
                if (seq.GroundMr != null) seq.GroundMr.SetPropertyBlock(null);
                seq.GroundQuad.SetActive(false);
                _groundQuadPool.Push(seq.GroundQuad);
                seq.GroundQuad = null;
                seq.GroundMr = null;
            }
            if (seq.StageArtQuad != null)
            {
                if (seq.StageArtMr != null) seq.StageArtMr.SetPropertyBlock(null);
                seq.StageArtQuad.SetActive(false);
                _stageQuadPool.Push(seq.StageArtQuad);
                seq.StageArtQuad = null;
                seq.StageArtMr = null;
            }
            if (seq.DistortionDome != null)
            {
                if (seq.DistortionMr != null) seq.DistortionMr.SetPropertyBlock(null);
                seq.DistortionDome.SetActive(false);
                _distortQuadPool.Push(seq.DistortionDome);
                seq.DistortionDome = null;
                seq.DistortionMr = null;
            }
            ReleaseMpb(ref seq.GroundMpb);
            ReleaseMpb(ref seq.StageArtMpb);
            ReleaseMpb(ref seq.DistortionMpb);
            if (seq.MicroWeatherPs != null)
            {
                seq.MicroWeatherPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                seq.MicroWeatherPs.gameObject.SetActive(false);
                _weatherPsPool.Push(seq.MicroWeatherPs);
                seq.MicroWeatherPs = null;
            }
            for (int i = 0; i < seq.Debris.Count; i++)
            {
                if (seq.Debris[i].T != null)
                {
                    seq.Debris[i].T.gameObject.SetActive(false);
                    _debrisPool.Push(seq.Debris[i].T);
                }
            }
            seq.Debris.Clear();
        }

        private void ClearAllSequences()
        {
            while (_active.Count > 0) FinishSequenceAt(_active.Count - 1);
            RestoreEnvironmentIfCaptured();
        }

        private GameObject AcquireQuad(Stack<GameObject> pool, string name, Material mat)
        {
            while (pool.Count > 0)
            {
                var cached = pool.Pop();
                if (cached != null) return cached;
            }
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _quadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private Texture2D LoadStageArt(string artKey)
        {
            if (string.IsNullOrEmpty(artKey)) return null;
            if (_artCache.TryGetValue(artKey, out var t)) return t;
            t = Resources.Load<Texture2D>(SkillCinematicsAndUxCatalog.StageArtResourceFolder + artKey);
            _artCache[artKey] = t;
            return t;
        }

        private void EnsureSharedAssets()
        {
            if (_quadMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
                _quadMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                SafeDestroy(tmp);
            }
            if (_debrisRockMesh == null)
                _debrisRockMesh = BuildFacetedCrystalDebrisMesh();

            if (_groundMat == null)
            {
                Shader sh = Resources.Load<Shader>("Shaders/VFX/VFX_SkillGroundDynamicLayer");
                if (sh == null || !sh.isSupported)
                    sh = Shader.Find("PlanetDiscover/VFX/SkillGroundDynamicLayer");
                if (sh != null && sh.isSupported)
                {
                    _groundMat = new Material(sh) { name = "MAT_SkillStage_GroundDynamic" };
                }
                else if (!_warnedMissingGroundShader)
                {
                    _warnedMissingGroundShader = true;
                    Debug.LogWarning("[SkillMultiStageChoreographyDirector] Shader VFX_SkillGroundDynamicLayer ausente/não suportado; layers de solo e arte serão omitidas em vez de renderizar quads sem máscara.");
                }
            }
            if (_stageArtMat == null && _groundMat != null)
                _stageArtMat = new Material(_groundMat) { name = "MAT_SkillStage_AirArt" };

            if (_temporalDistortMat == null)
            {
                Shader sh = Resources.Load<Shader>("Shaders/VFX/VFX_TemporalGravityDistortion");
                if (sh == null || !sh.isSupported)
                    sh = Shader.Find("PlanetDiscover/VFX/TemporalGravityDistortion");
                if (sh == null || !sh.isSupported)
                    sh = Resources.Load<Shader>("Shaders/VFX/VFX_RealityDistortionWave");
                if (sh == null || !sh.isSupported)
                    sh = Shader.Find("PlanetDiscover/VFX/RealityDistortionWave");
                if (sh != null && sh.isSupported)
                {
                    _temporalDistortMat = new Material(sh) { name = "MAT_SkillStage_TemporalGravity" };
                }
                else if (!_warnedMissingDistortShader)
                {
                    _warnedMissingDistortShader = true;
                    Debug.LogWarning("[SkillMultiStageChoreographyDirector] Shaders VFX_TemporalGravityDistortion/VFX_RealityDistortionWave ausentes/não suportados; lente de distorção será omitida.");
                }
            }
            if (_debrisMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Standard");
                _debrisMat = new Material(sh) { name = "MAT_SkillStage_GravityDebris" };
                if (_debrisMat.HasProperty("_BaseColor")) _debrisMat.SetColor("_BaseColor", new Color(0.22f, 0.25f, 0.34f, 1f));
                if (_debrisMat.HasProperty("_EmissionColor"))
                {
                    _debrisMat.EnableKeyword("_EMISSION");
                    _debrisMat.SetColor("_EmissionColor", new Color(0.18f, 0.55f, 0.85f, 1f));
                }
            }
            if (_microWeatherMat == null)
                _microWeatherMat = VfxObjectPoolAndLibrary.GetMicroParticleMaterial(0)
                                   ?? SkillWorldVfx.MaterialFor(AetherMagicArtEffect3DController.GetSoftGlowTexture(), additive: true);
        }

        private static Mesh BuildFacetedCrystalDebrisMesh()
        {
            var m = new Mesh { name = "SkillStage_FacetedDebris" };
            m.vertices = new[]
            {
                new Vector3(0f, 0.65f, 0f),
                new Vector3(0.42f, 0.08f, 0.22f),
                new Vector3(-0.18f, 0.12f, 0.45f),
                new Vector3(-0.46f, -0.05f, -0.18f),
                new Vector3(0.24f, -0.10f, -0.44f),
                new Vector3(0f, -0.60f, 0f)
            };
            m.triangles = new[]
            {
                0,1,2, 0,2,3, 0,3,4, 0,4,1,
                5,2,1, 5,3,2, 5,4,3, 5,1,4
            };
            m.RecalculateNormals();
            return m;
        }

        private static Color ParseHex(string hex, Color fallback)
        {
            return !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;
        }

        private void OnDestroy()
        {
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            ClearAllSequences();
            _mpbPool.Clear();
            if (_instance == this) _instance = null;
            SafeDestroy(_groundMat);
            SafeDestroy(_stageArtMat);
            SafeDestroy(_temporalDistortMat);
            SafeDestroy(_debrisMat);
            SafeDestroy(_debrisRockMesh);
        }

        private static void SafeDestroy(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}
