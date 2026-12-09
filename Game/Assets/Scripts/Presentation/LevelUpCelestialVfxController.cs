using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Snapshot puramente matemático da linha do tempo de 5 estágios do VFX Celestial de Level Up:
    ///   Estágio 1 (Activation)     : Vórtice cósmico no céu + selo rúnico acendendo no chão
    ///   Estágio 2 (Manifestation)  : Estrela celeste de 8 pontas desperta no alto + filetes descendo
    ///   Estágio 3 (Descent & Beam) : Raio de luz dourado despenca do céu (45 m) com espirais ciano/violeta
    ///   Estágio 4 (Impact & Fusion): Estrela se funde ao herói + explosão estelar e onda de choque
    ///   Estágio 5 (Dissipation)    : Anéis cósmicos e poeira estelar sobem e se dissolvem suavemente
    /// </summary>
    public struct LevelUpVfxFrameState
    {
        public float Stage1Alpha;
        public float Stage2Alpha;
        public float Stage3Alpha;
        public float Stage4Alpha;
        public float Stage5Alpha;

        /// <summary>0 = raio lá no alto do céu; 1 = raio tocou os pés do personagem.</summary>
        public float SkyBeamDrop01;
        public float SkyBeamAlpha;
        public float SkyBeamWidthScale;

        public float GroundSealAlpha;
        public float GroundSealScale;
        public float GroundSealRotationDeg;

        /// <summary>Altura normalizada da Estrela de 8 pontas (1 = vórtice superior, 0 = peito do herói).</summary>
        public float StarHeight01;
        public float StarAlpha;
        public float StarScale;
        public float StarRotationDeg;

        public float ImpactBurstAlpha;
        public float ImpactBurstScale;
        public float ShockwaveAlpha;
        public float ShockwaveScale;

        public float LightIntensity;
        public bool IsImpactMoment;
        public bool IsComplete;

        public float GetStageAlpha(int index)
        {
            switch (index)
            {
                case 0: return Stage1Alpha;
                case 1: return Stage2Alpha;
                case 2: return Stage3Alpha;
                case 3: return Stage4Alpha;
                case 4: return Stage5Alpha;
                default: return 0f;
            }
        }
    }

    public static class LevelUpVfxTimeline
    {
        public const int StageCount = 5;
        public const float TotalDurationSeconds = 2.45f;
        public const float ImpactTimeSeconds = 1.24f;
        public const float SkyBeamOriginHeightMeters = 45f;

        public static LevelUpVfxFrameState Evaluate(float elapsed)
        {
            float t = Mathf.Max(0f, elapsed);
            var s = new LevelUpVfxFrameState
            {
                IsComplete = t >= TotalDurationSeconds,
                IsImpactMoment = t >= ImpactTimeSeconds
            };

            // 5 estágios em ordem exata (1 → 2 → 3 → 4 → 5) com crossfades suaves
            s.Stage1Alpha = Envelope(t, 0.00f, 0.14f, 0.34f, 0.56f);
            s.Stage2Alpha = Envelope(t, 0.26f, 0.44f, 0.78f, 0.98f);
            s.Stage3Alpha = Envelope(t, 0.70f, 0.88f, 1.28f, 1.48f);
            s.Stage4Alpha = Envelope(t, 1.20f, 1.32f, 1.56f, 1.88f);
            s.Stage5Alpha = Envelope(t, 1.62f, 1.84f, 2.04f, TotalDurationSeconds);

            // Raio de luz vindo lá do alto do céu (desce com aceleração cúbica de 45 m até o chão)
            float dropRaw = Mathf.Clamp01((t - 0.52f) / 0.30f);
            s.SkyBeamDrop01 = dropRaw * dropRaw * (3f - 2f * dropRaw);
            float beamFadeIn = Mathf.Clamp01((t - 0.52f) / 0.16f);
            float beamFadeOut = 1f - Mathf.Clamp01((t - 1.38f) / 0.56f);
            float impactBoost = 1f + 0.45f * Envelope(t, 1.20f, 1.26f, 1.34f, 1.52f);
            s.SkyBeamAlpha = beamFadeIn * beamFadeOut * Mathf.Min(1.35f, impactBoost);
            s.SkyBeamWidthScale = Mathf.Lerp(0.65f, 1.18f, s.SkyBeamDrop01)
                * Mathf.Lerp(1.0f, 0.35f, Mathf.Clamp01((t - 1.42f) / 0.50f));

            // Selo mágico celeste girando no chão em torno dos pés do herói
            float sealIn = EaseOutQuad(Mathf.Clamp01(t / 0.28f));
            float sealOut = 1f - Mathf.Clamp01((t - 1.88f) / 0.55f);
            float sealImpactPulse = 0.18f * Envelope(t, 1.22f, 1.30f, 1.42f, 1.72f);
            s.GroundSealAlpha = sealIn * sealOut;
            s.GroundSealScale = Mathf.Lerp(0.28f, 1.0f, sealIn) + sealImpactPulse;
            s.GroundSealRotationDeg = t * 54f;

            // Estrela de 8 pontas: surge no vórtice superior e mergulha pelo raio até o peito do personagem
            float starAppear = EaseOutQuad(Mathf.Clamp01((t - 0.24f) / 0.22f));
            float starAbsorb = 1f - Mathf.Clamp01((t - 1.22f) / 0.14f);
            float starPlunge = Mathf.Clamp01((t - 0.62f) / 0.64f);
            float starPlungeEase = starPlunge * starPlunge * starPlunge; // acelera ao mergulhar!
            s.StarHeight01 = 1f - starPlungeEase;
            s.StarAlpha = starAppear * starAbsorb;
            s.StarScale = Mathf.Lerp(0.22f, 1.05f, starAppear) * Mathf.Lerp(1.0f, 1.35f, starPlungeEase);
            s.StarRotationDeg = t * (90f + 220f * starPlunge);

            // Explosão estelar de impacto no peito + onda de choque no chão (Estágio 4)
            float impT = Mathf.Clamp01((t - ImpactTimeSeconds) / 0.62f);
            if (t >= ImpactTimeSeconds && impT < 1f)
            {
                float impIn = Mathf.Clamp01((t - ImpactTimeSeconds) / 0.08f);
                float impOut = 1f - EaseInQuad(Mathf.Clamp01((t - (ImpactTimeSeconds + 0.12f)) / 0.50f));
                s.ImpactBurstAlpha = impIn * impOut;
                s.ImpactBurstScale = Mathf.Lerp(0.35f, 4.6f, EaseOutCubic(impT));
            }

            float waveT = Mathf.Clamp01((t - ImpactTimeSeconds) / 0.68f);
            if (t >= ImpactTimeSeconds && waveT < 1f)
            {
                s.ShockwaveAlpha = (1f - waveT) * Mathf.Clamp01(waveT / 0.10f);
                s.ShockwaveScale = Mathf.Lerp(1.2f, 6.8f, EaseOutCubic(waveT));
            }

            // Luz dinâmica dourado-ciano iluminando o herói e o terreno ao redor
            float baseGlow = Envelope(t, 0.05f, 0.40f, 1.65f, 2.35f) * 3.5f;
            float strikeFlash = Envelope(t, 0.72f, 0.84f, 1.18f, 1.45f) * 4.5f;
            float impactFlash = Envelope(t, 1.22f, 1.28f, 1.38f, 1.75f) * 7.5f;
            s.LightIntensity = baseGlow + strikeFlash + impactFlash;

            return s;
        }

        private static float Envelope(float t, float inStart, float inEnd, float outStart, float outEnd)
        {
            if (t <= inStart || t >= outEnd) return 0f;
            float aIn = inEnd > inStart ? Mathf.Clamp01((t - inStart) / (inEnd - inStart)) : 1f;
            float aOut = outEnd > outStart ? 1f - Mathf.Clamp01((t - outStart) / (outEnd - outStart)) : 1f;
            return SmoothStep01(aIn) * SmoothStep01(aOut);
        }

        private static float SmoothStep01(float x) => x * x * (3f - 2f * x);
        private static float EaseOutQuad(float x) => 1f - (1f - x) * (1f - x);
        private static float EaseInQuad(float x) => x * x;
        private static float EaseOutCubic(float x) { float inv = 1f - x; return 1f - inv * inv * inv; }
    }

    /// <summary>
    /// Sistema universal de VFX 3D de Level Up (5 Estágios Celestes + Raio de Luz descendo do Céu):
    /// - Reproduz as 5 artes em sequência em torno do personagem (1 → 2 → 3 → 4 → 5).
    /// - Raio de luz volumétrico desce de 45 m de altura no céu até os pés do personagem.
    /// - Selo mágico rúnico girando no chão + Estrela de 8 pontas mergulhando + Explosão estelar de impacto + Partículas.
    /// - Escuta automaticamente <see cref="ExperienceSystem.OnUnitLeveledUp"/> em todas as fases (Khar-Dûn, Vael-Mora, Nave-Mãe, Superfície).
    /// </summary>
    public sealed class LevelUpCelestialVfxController : MonoBehaviour
    {
        public const string TextureFolder = "Textures/VFX/LevelUp/";
        public static readonly string[] StageTexturePaths =
        {
            TextureFolder + "lvlup_stage_1",
            TextureFolder + "lvlup_stage_2",
            TextureFolder + "lvlup_stage_3",
            TextureFolder + "lvlup_stage_4",
            TextureFolder + "lvlup_stage_5"
        };
        public const string GroundSealTexturePath = TextureFolder + "lvlup_ground_seal";
        public const string CelestialStarTexturePath = TextureFolder + "lvlup_celestial_star";
        public const string ImpactBurstTexturePath = TextureFolder + "lvlup_impact_burst";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        private static readonly Color GoldCoreColor = new Color(1.00f, 0.92f, 0.62f, 1f);
        private static readonly Color CyanOuterColor = new Color(0.36f, 0.88f, 1.00f, 1f);
        private static readonly Color VioletAccentColor = new Color(0.68f, 0.38f, 1.00f, 1f);

        // Registro universal de cenas para resolver o Transform 3D de qualquer unidade que subir de nível
        public delegate bool UnitTransformResolver(CombatUnitState unit, out Transform target, out float footOffsetY);
        private static readonly List<UnitTransformResolver> Resolvers = new List<UnitTransformResolver>(4);
        private static readonly Dictionary<string, float> LastTriggerTimeByUnit = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private static bool _globalHookAttached;
        private static Mesh _quadMesh;
        private static Mesh _openCylinderMesh;
        private static Texture2D _skyBeamTex;

        private Transform _followTarget;
        private Vector3 _anchorWorldPos;
        private float _footOffsetY;
        private float _elapsed;
        private bool _impactTriggered;
        private int _newLevel;

        private Transform _columnPivot;
        private readonly MeshRenderer[] _stageRenderers = new MeshRenderer[LevelUpVfxTimeline.StageCount];
        private readonly Material[] _stageMaterials = new Material[LevelUpVfxTimeline.StageCount];
        private readonly bool[] _stageUsesAdditive = { false, false, false, true, true };

        private Transform _skyBeamCore;
        private Transform _skyBeamOuter;
        private Material _skyBeamCoreMat;
        private Material _skyBeamOuterMat;

        private Transform _groundSeal;
        private Material _groundSealMat;

        private Transform _celestialStar;
        private Material _celestialStarMat;

        private Transform _impactBurst;
        private Material _impactBurstMat;

        private Transform _groundShockwave;
        private Material _groundShockwaveMat;

        private Light _dynamicLight;
        private ParticleSystem _stardustParticles;
        private readonly List<Material> _ownedMaterials = new List<Material>(16);

        public float ElapsedSeconds => _elapsed;
        public bool IsFinished => _elapsed >= LevelUpVfxTimeline.TotalDurationSeconds;
        public int NewLevel => _newLevel;

        /// <summary>
        /// Registra o resolvedor de Transform da cena ativa (Khar-Dûn, Vael-Mora, Nave-Mãe, Superfície)
        /// e liga o gancho global em <see cref="ExperienceSystem.OnUnitLeveledUp"/>.
        /// </summary>
        public static void RegisterTargetResolver(UnitTransformResolver resolver)
        {
            if (resolver == null) return;
            EnsureGlobalHook();
            if (!Resolvers.Contains(resolver))
                Resolvers.Add(resolver);
        }

        public static void UnregisterTargetResolver(UnitTransformResolver resolver)
        {
            if (resolver == null) return;
            Resolvers.Remove(resolver);
        }

        public static void EnsureGlobalHook()
        {
            if (_globalHookAttached) return;
            ExperienceSystem.OnUnitLeveledUp += HandleGlobalUnitLeveledUp;
            _globalHookAttached = true;
        }

        private static void HandleGlobalUnitLeveledUp(CombatUnitState unit, int levelsGained)
        {
            if (unit == null || !unit.IsPlayerTeam || levelsGained <= 0) return;
            if (!Application.isPlaying && !SkillWorldVfx.AllowEditModeForTests) return;

            string key = string.IsNullOrEmpty(unit.UnitId) ? unit.Name ?? "hero" : unit.UnitId;
            float now = Time.unscaledTime;
            if (LastTriggerTimeByUnit.TryGetValue(key, out float prev) && (now - prev) < 0.25f)
                return;
            LastTriggerTimeByUnit[key] = now;

            Transform target = null;
            float footOffset = 0f;
            for (int i = Resolvers.Count - 1; i >= 0; i--)
            {
                var r = Resolvers[i];
                if (r == null) { Resolvers.RemoveAt(i); continue; }
                try
                {
                    if (r(unit, out target, out footOffset) && target != null)
                        break;
                }
                catch { /* cena antiga sendo descarregada */ }
            }

            if (target == null) return;

            PlayAt(target, unit.Level, footOffset, playAudioAndPopup: true);
        }

        public static LevelUpCelestialVfxController PlayAt(
            Transform target,
            int newLevel = 0,
            float footOffsetY = 0f,
            bool playAudioAndPopup = true)
        {
            if (target == null) return null;
            var go = new GameObject($"LevelUpCelestialVfx_Lv{newLevel}");
            var ctrl = go.AddComponent<LevelUpCelestialVfxController>();
            ctrl.Initialize(target, target.position, footOffsetY, newLevel, playAudioAndPopup);
            return ctrl;
        }

        public static LevelUpCelestialVfxController PlayAtWorldPosition(
            Vector3 groundPosition,
            int newLevel = 0,
            bool playAudioAndPopup = true)
        {
            var go = new GameObject($"LevelUpCelestialVfx_Lv{newLevel}");
            var ctrl = go.AddComponent<LevelUpCelestialVfxController>();
            ctrl.Initialize(null, groundPosition, 0f, newLevel, playAudioAndPopup);
            return ctrl;
        }

        private void Initialize(Transform followTarget, Vector3 startPos, float footOffsetY, int newLevel, bool playAudioAndPopup)
        {
            _followTarget = followTarget;
            _footOffsetY = footOffsetY;
            _newLevel = newLevel;
            _anchorWorldPos = ComputeGroundPosition(startPos);
            transform.position = _anchorWorldPos;

            BuildVisualHierarchy();
            ApplyFrameState(LevelUpVfxTimeline.Evaluate(0f));

            if (playAudioAndPopup && Application.isPlaying)
            {
                GameAudioManager.Instance?.PlaySfx(GameSfxKind.LevelUp, 0.92f);
                if (newLevel > 0)
                {
                    string label = LocalizationCatalog.T(
                        $"★ NÍVEL {newLevel}!",
                        $"★ LEVEL {newLevel}!",
                        LocalizationCatalog.ActiveLanguage);
                    FloatingDamageNumberSystem.Spawn(
                        _anchorWorldPos + Vector3.up * 2.35f,
                        newLevel,
                        DamagePopupKind.Status,
                        isCritical: true,
                        isHeal: false,
                        customText: label);
                }
            }
        }

        private Vector3 ComputeGroundPosition(Vector3 pos)
        {
            return new Vector3(pos.x, pos.y - _footOffsetY, pos.z);
        }

        private void BuildVisualHierarchy()
        {
            var quad = GetQuadMesh();
            var cyl = GetOpenCylinderMesh();

            // 1. Coluna vertical de 5 estágios (proporção 9:16 idêntica às 5 imagens) em torno do herói
            var colGo = new GameObject("StageSequenceColumn");
            colGo.transform.SetParent(transform, false);
            colGo.transform.localPosition = Vector3.zero;
            _columnPivot = colGo.transform;

            const float colWidth = 5.9f;
            const float colHeight = 10.5f; // 576x1024 exact 9:16
            for (int i = 0; i < LevelUpVfxTimeline.StageCount; i++)
            {
                var tex = Resources.Load<Texture2D>(StageTexturePaths[i]);
                bool additive = _stageUsesAdditive[i];
                var mat = CreateVfxMaterial(tex, additive, 3110 + i, $"LvlUpStage_{i + 1}");
                var planeGo = CreateMeshChild(colGo.transform, $"Stage_{i + 1}", quad, mat);
                // Base alinhada aos pés do herói (y = -0.35m p/ anel da base abraçar o chão)
                planeGo.transform.localPosition = new Vector3(0f, colHeight * 0.5f - 0.35f, (i - 2) * 0.015f);
                planeGo.transform.localScale = new Vector3(colWidth, colHeight, 1f);
                _stageRenderers[i] = planeGo.GetComponent<MeshRenderer>();
                _stageMaterials[i] = mat;
            }

            // 2. Raio de luz volumétrico vindo do alto do céu (45 m de altura!) com fluxo luminoso descendo
            var beamTex = GetSkyBeamTexture();
            _skyBeamCoreMat = CreateVfxMaterial(beamTex, additive: true, renderQueue: 3104, name: "LvlUpSkyBeamCore");
            var coreGo = CreateMeshChild(transform, "SkyLightBeam_Core", cyl, _skyBeamCoreMat);
            _skyBeamCore = coreGo.transform;

            _skyBeamOuterMat = CreateVfxMaterial(beamTex, additive: true, renderQueue: 3102, name: "LvlUpSkyBeamOuter");
            var outerGo = CreateMeshChild(transform, "SkyLightBeam_Outer", cyl, _skyBeamOuterMat);
            _skyBeamOuter = outerGo.transform;

            // 3. Selo mágico celeste giratório no chão (image_2.png)
            var sealTex = Resources.Load<Texture2D>(GroundSealTexturePath);
            _groundSealMat = CreateVfxMaterial(sealTex, additive: true, renderQueue: 3100, name: "LvlUpGroundSeal");
            var sealGo = CreateMeshChild(transform, "GroundCelestialSeal", quad, _groundSealMat);
            sealGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            sealGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _groundSeal = sealGo.transform;

            // 4. Estrela celeste de 8 pontas descendo do vórtice até o peito do personagem (image_3.png)
            var starTex = Resources.Load<Texture2D>(CelestialStarTexturePath);
            _celestialStarMat = CreateVfxMaterial(starTex, additive: true, renderQueue: 3120, name: "LvlUpCelestialStar");
            var starGo = CreateMeshChild(transform, "DescendingCelestialStar", quad, _celestialStarMat);
            _celestialStar = starGo.transform;

            // 5. Explosão estelar de impacto no peito + onda de choque no chão (image.png)
            var burstTex = Resources.Load<Texture2D>(ImpactBurstTexturePath);
            _impactBurstMat = CreateVfxMaterial(burstTex, additive: true, renderQueue: 3125, name: "LvlUpImpactBurst");
            var burstGo = CreateMeshChild(transform, "ImpactStarburst", quad, _impactBurstMat);
            burstGo.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            _impactBurst = burstGo.transform;

            _groundShockwaveMat = CreateVfxMaterial(burstTex ?? sealTex, additive: true, renderQueue: 3101, name: "LvlUpGroundShockwave");
            var waveGo = CreateMeshChild(transform, "ImpactGroundShockwave", quad, _groundShockwaveMat);
            waveGo.transform.localPosition = new Vector3(0f, 0.09f, 0f);
            waveGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _groundShockwave = waveGo.transform;

            // 6. Luz pontual dinâmica iluminando o herói e o chão
            var lightGo = new GameObject("CelestialPointLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            _dynamicLight = lightGo.AddComponent<Light>();
            _dynamicLight.type = LightType.Point;
            _dynamicLight.color = new Color(1.0f, 0.90f, 0.65f, 1f);
            _dynamicLight.range = 10.5f;
            _dynamicLight.intensity = 0f;
            _dynamicLight.shadows = LightShadows.None;

            // 7. Partículas ascendentes de poeira estelar ao redor do personagem
            BuildStardustParticles();
        }

        private void BuildStardustParticles()
        {
            var psGo = new GameObject("CelestialStardustParticles");
            psGo.transform.SetParent(transform, false);
            psGo.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            _stardustParticles = psGo.AddComponent<ParticleSystem>();
            var main = _stardustParticles.main;
            main.duration = 2.0f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            main.maxParticles = 90;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(GoldCoreColor, CyanOuterColor);

            var emission = _stardustParticles.emission;
            emission.rateOverTime = 42f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.05f, 18),
                new ParticleSystem.Burst(LevelUpVfxTimeline.ImpactTimeSeconds, 36)
            });

            var shape = _stardustParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.65f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = _stardustParticles.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(2.2f);
            vel.y = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);

            var colLife = _stardustParticles.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(GoldCoreColor, 0f), new GradientColorKey(CyanOuterColor, 0.55f), new GradientColorKey(VioletAccentColor, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            colLife.color = grad;

            var pr = psGo.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                var pMat = CreateVfxMaterial(null, additive: true, renderQueue: 3130, name: "LvlUpStardustMat");
                SetMaterialTint(pMat, Color.white);
                pr.sharedMaterial = pMat;
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }
            _stardustParticles.Play();
        }

        private void LateUpdate()
        {
            if (_followTarget != null)
            {
                _anchorWorldPos = ComputeGroundPosition(_followTarget.position);
                transform.position = _anchorWorldPos;
            }

            Step(Time.deltaTime);
        }

        /// <summary>Avança a simulação em <paramref name="dt"/> segundos (também utilizável em testes EditMode).</summary>
        public void Step(float dt)
        {
            _elapsed += Mathf.Max(0f, dt);
            var state = LevelUpVfxTimeline.Evaluate(_elapsed);

            if (state.IsImpactMoment && !_impactTriggered)
            {
                _impactTriggered = true;
                if (Application.isPlaying)
                    CombatCameraFeel.TriggerShake(0.14f, 0.22f);
            }

            ApplyFrameState(state);

            if (state.IsComplete && Application.isPlaying)
                Destroy(gameObject);
        }

        private void ApplyFrameState(LevelUpVfxFrameState state)
        {
            Camera cam = Camera.main;

            // Orienta coluna de 5 estágios no eixo Y em direção à câmera (sempre de frente em 360°)
            if (_columnPivot != null && cam != null)
            {
                Vector3 toCam = cam.transform.position - _anchorWorldPos;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.001f)
                    _columnPivot.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
            }

            // 1. Atualiza opacidade dos 5 estágios em sequência
            for (int i = 0; i < LevelUpVfxTimeline.StageCount; i++)
            {
                float a = state.GetStageAlpha(i);
                var ren = _stageRenderers[i];
                if (ren != null) ren.enabled = a > 0.004f;
                var mat = _stageMaterials[i];
                if (mat == null || a <= 0.004f) continue;

                if (_stageUsesAdditive[i])
                {
                    float boost = (i == 3) ? 1.35f : 1.15f;
                    SetMaterialTint(mat, new Color(a * boost, a * boost, a * boost, a));
                }
                else
                {
                    // Estágios 1..3 preservam o vórtice galáctico escuro com brilho sutil
                    SetMaterialTint(mat, new Color(1.12f, 1.10f, 1.12f, a * 0.96f));
                }
            }

            // 2. Raio de luz volumétrico vindo do alto do céu (45 m → chão)
            bool showBeam = state.SkyBeamAlpha > 0.004f && state.SkyBeamDrop01 > 0.001f;
            float beamH = LevelUpVfxTimeline.SkyBeamOriginHeightMeters * state.SkyBeamDrop01;
            float beamTop = LevelUpVfxTimeline.SkyBeamOriginHeightMeters;
            float beamMidY = beamTop - beamH * 0.5f;

            if (_skyBeamCore != null)
            {
                _skyBeamCore.gameObject.SetActive(showBeam);
                if (showBeam)
                {
                    _skyBeamCore.localPosition = new Vector3(0f, beamMidY, 0f);
                    _skyBeamCore.localRotation = Quaternion.Euler(0f, _elapsed * 85f, 0f);
                    float rCore = 0.58f * state.SkyBeamWidthScale;
                    _skyBeamCore.localScale = new Vector3(rCore, beamH, rCore);
                    float cA = state.SkyBeamAlpha * 0.92f;
                    SetMaterialTint(_skyBeamCoreMat, new Color(GoldCoreColor.r * cA, GoldCoreColor.g * cA, GoldCoreColor.b * cA, cA));
                    if (_skyBeamCoreMat != null) _skyBeamCoreMat.mainTextureOffset = new Vector2(0f, _elapsed * 2.2f);
                }
            }
            if (_skyBeamOuter != null)
            {
                _skyBeamOuter.gameObject.SetActive(showBeam);
                if (showBeam)
                {
                    _skyBeamOuter.localPosition = new Vector3(0f, beamMidY, 0f);
                    _skyBeamOuter.localRotation = Quaternion.Euler(0f, -_elapsed * 55f, 0f);
                    float rOuter = 1.32f * state.SkyBeamWidthScale;
                    _skyBeamOuter.localScale = new Vector3(rOuter, beamH, rOuter);
                    float oA = state.SkyBeamAlpha * 0.48f;
                    SetMaterialTint(_skyBeamOuterMat, new Color(CyanOuterColor.r * oA, CyanOuterColor.g * oA, CyanOuterColor.b * oA, oA));
                    if (_skyBeamOuterMat != null) _skyBeamOuterMat.mainTextureOffset = new Vector2(0f, _elapsed * 1.4f);
                }
            }

            // 3. Selo mágico celeste girando no chão em torno dos pés
            if (_groundSeal != null)
            {
                bool showSeal = state.GroundSealAlpha > 0.004f;
                _groundSeal.gameObject.SetActive(showSeal);
                if (showSeal)
                {
                    float s = 4.6f * state.GroundSealScale;
                    _groundSeal.localScale = new Vector3(s, s, 1f);
                    _groundSeal.localRotation = Quaternion.Euler(90f, state.GroundSealRotationDeg, 0f);
                    float gA = state.GroundSealAlpha * 1.15f;
                    SetMaterialTint(_groundSealMat, new Color(gA, gA, gA, state.GroundSealAlpha));
                }
            }

            // 4. Estrela de 8 pontas descendo do céu até o peito do personagem
            if (_celestialStar != null)
            {
                bool showStar = state.StarAlpha > 0.004f;
                _celestialStar.gameObject.SetActive(showStar);
                if (showStar)
                {
                    float starY = Mathf.Lerp(1.25f, 11.2f, state.StarHeight01);
                    _celestialStar.localPosition = new Vector3(0f, starY, 0f);
                    float sc = 2.6f * state.StarScale;
                    _celestialStar.localScale = new Vector3(sc, sc, 1f);
                    if (cam != null)
                        _celestialStar.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, state.StarRotationDeg);
                    else
                        _celestialStar.localRotation = Quaternion.Euler(0f, 0f, state.StarRotationDeg);
                    float sA = state.StarAlpha * 1.25f;
                    SetMaterialTint(_celestialStarMat, new Color(sA, sA, sA, state.StarAlpha));
                }
            }

            // 5. Explosão estelar de impacto + onda de choque no chão
            if (_impactBurst != null)
            {
                bool showBurst = state.ImpactBurstAlpha > 0.004f;
                _impactBurst.gameObject.SetActive(showBurst);
                if (showBurst)
                {
                    _impactBurst.localScale = new Vector3(state.ImpactBurstScale, state.ImpactBurstScale, 1f);
                    if (cam != null)
                        _impactBurst.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, _elapsed * 32f);
                    float bA = state.ImpactBurstAlpha * 1.45f;
                    SetMaterialTint(_impactBurstMat, new Color(bA, bA, bA, state.ImpactBurstAlpha));
                }
            }

            if (_groundShockwave != null)
            {
                bool showWave = state.ShockwaveAlpha > 0.004f;
                _groundShockwave.gameObject.SetActive(showWave);
                if (showWave)
                {
                    _groundShockwave.localScale = new Vector3(state.ShockwaveScale, state.ShockwaveScale, 1f);
                    float wA = state.ShockwaveAlpha * 0.95f;
                    SetMaterialTint(_groundShockwaveMat, new Color(CyanOuterColor.r * wA, CyanOuterColor.g * wA, CyanOuterColor.b * wA, state.ShockwaveAlpha));
                }
            }

            // 6. Luz dinâmica
            if (_dynamicLight != null)
                _dynamicLight.intensity = state.LightIntensity;
        }

        private Material CreateVfxMaterial(Texture2D tex, bool additive, int renderQueue, string name)
        {
            Shader sh = additive
                ? SkillWorldVfx.AdditiveParticleShader()
                : (Shader.Find("Universal Render Pipeline/Particles/Unlit")
                   ?? Shader.Find("Universal Render Pipeline/Unlit")
                   ?? Shader.Find("Sprites/Default"));
            if (sh == null) sh = Shader.Find("Sprites/Default");

            var mat = new Material(sh) { name = name };
            if (tex != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, tex);
                if (mat.HasProperty(MainTexId)) mat.SetTexture(MainTexId, tex);
            }
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);

            if (additive)
            {
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.EnableKeyword("_BLENDMODE_ADD");
                mat.EnableKeyword("_BLENDMODE_ADDITIVE");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            }
            else
            {
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.DisableKeyword("_BLENDMODE_ADD");
                mat.DisableKeyword("_BLENDMODE_ADDITIVE");
            }

            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = renderQueue;
            SetMaterialTint(mat, Color.clear);
            _ownedMaterials.Add(mat);
            return mat;
        }

        private static void SetMaterialTint(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, color);
        }

        private static GameObject CreateMeshChild(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go;
        }

        private static Mesh GetQuadMesh()
        {
            if (_quadMesh != null) return _quadMesh;
            _quadMesh = new Mesh { name = "LevelUpVfxQuad" };
            _quadMesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            _quadMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            _quadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _quadMesh.RecalculateNormals();
            _quadMesh.RecalculateBounds();
            return _quadMesh;
        }

        /// <summary>Cilindro oco (sem tampas) de raio 1 e altura 1 com alpha suave nas pontas superior/inferior.</summary>
        private static Mesh GetOpenCylinderMesh()
        {
            if (_openCylinderMesh != null) return _openCylinderMesh;
            const int segs = 24;
            const int rings = 4; // 0 (base), 1 (quase base), 2 (quase topo), 3 (topo) p/ fade vertical suave
            float[] ringY = { -0.5f, -0.44f, 0.35f, 0.5f };
            float[] ringA = { 0.0f, 1.0f, 0.85f, 0.0f };

            var verts = new Vector3[(segs + 1) * rings];
            var uvs = new Vector2[(segs + 1) * rings];
            var cols = new Color[(segs + 1) * rings];
            var tris = new int[segs * (rings - 1) * 6];

            for (int r = 0; r < rings; r++)
            {
                float v = (ringY[r] + 0.5f);
                for (int s = 0; s <= segs; s++)
                {
                    float u = (float)s / segs;
                    float ang = u * Mathf.PI * 2f;
                    int idx = r * (segs + 1) + s;
                    verts[idx] = new Vector3(Mathf.Cos(ang), ringY[r], Mathf.Sin(ang));
                    uvs[idx] = new Vector2(u, v);
                    cols[idx] = new Color(ringA[r], ringA[r], ringA[r], ringA[r]);
                }
            }

            int t = 0;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int i0 = r * (segs + 1) + s;
                    int i1 = i0 + 1;
                    int i2 = i0 + (segs + 1);
                    int i3 = i2 + 1;
                    tris[t++] = i0; tris[t++] = i2; tris[t++] = i1;
                    tris[t++] = i1; tris[t++] = i2; tris[t++] = i3;
                }
            }

            _openCylinderMesh = new Mesh { name = "LevelUpSkyBeamCylinder" };
            _openCylinderMesh.vertices = verts;
            _openCylinderMesh.uv = uvs;
            _openCylinderMesh.colors = cols;
            _openCylinderMesh.triangles = tris;
            _openCylinderMesh.RecalculateNormals();
            _openCylinderMesh.RecalculateBounds();
            return _openCylinderMesh;
        }

        private static Texture2D GetSkyBeamTexture()
        {
            if (_skyBeamTex != null) return _skyBeamTex;
            const int w = 64, h = 64;
            _skyBeamTex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                name = "LevelUpSkyBeamStreaks",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / h;
                float waveV = 0.72f + 0.28f * Mathf.Sin(v * Mathf.PI * 4f);
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w;
                    // Feixes verticais suaves repetíveis em 360° ao redor do cilindro
                    float streak1 = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 6f);
                    float streak2 = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 14f + v * Mathf.PI * 2f);
                    float val = Mathf.Clamp01((0.46f + 0.34f * streak1 + 0.22f * streak2) * waveV);
                    px[y * w + x] = new Color(val, val, val, val);
                }
            }
            _skyBeamTex.SetPixels(px);
            _skyBeamTex.Apply(false, true);
            return _skyBeamTex;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                {
                    if (Application.isPlaying) Destroy(_ownedMaterials[i]);
                    else DestroyImmediate(_ownedMaterials[i]);
                }
            }
            _ownedMaterials.Clear();
        }
    }
}
