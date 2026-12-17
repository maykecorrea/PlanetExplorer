using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Characters
{
    /// <summary>
    /// Arquétipo de chama ocular celestial suportado pelo <see cref="CharacterCelestialEyeFlameVfx"/>.
    /// </summary>
    public enum CelestialEyeFlameArchetype
    {
        None = 0,
        KaelSolarGold = 1,
        ValeriusKorrAzure = 2
    }

    /// <summary>
    /// Luz ocular viva com efeito de fogo etéreo ultra-realista, sutil e limpo nos olhos de:
    /// - <b>Kael</b> (<c>Hero_Male_Base</c>): chama solar dourada sutil nos dois olhos + brilho sereno na gema do 3º olho;
    /// - <b>Valerius Korr</b> (<c>Legendary_02_ValeriusKorr</c>): chama espectral azul-celeste limpa nas fendas oculares do elmo.
    ///
    /// Arquitetura AAA:
    /// 1. Ancoragem exata via <c>SkinnedMeshRenderer.sharedMesh.bindposes</c> (0 leitura de <c>mesh.vertices</c>,
    ///    100% compatível com <c>isReadable: 0</c>, imune a escalas Mixamo <c>0,01</c>/<c>0,0094</c> e rotação de pose).
    /// 2. Shader procedural URP HLSL (<c>PlanetDiscover/VFX/CelestialEyeFlame</c>) com FBM 3 oitavas + brilho gaussiano de córnea,
    ///    dirigido por <c>_CustomTime</c> (<c>Time.unscaledTime</c>) via <c>MaterialPropertyBlock</c> (Zero-GC) para continuar
    ///    respirando a 60 FPS mesmo em telas pausadas (Formação de Grupo, Ficha 3D, Retrato 3D).
    /// 3. Micro-centelhas sutis (<c>ParticleSystem</c>, 5-6 faíscas/s de 2-3 mm) + micro PointLight suave na ponte nasal.
    /// 4. Sincronia automática de <c>layer</c>/<c>cullingMask</c> para câmeras isoladas de UI 3D e exclusão garantida dos bounds
    ///    de aterramento (<c>CelestialEyeFlameVfxRoot</c>).
    /// </summary>
    [DefaultExecutionOrder(1050)]
    public sealed class CharacterCelestialEyeFlameVfx : MonoBehaviour
    {
        public const string RootObjectName = "CelestialEyeFlameVfxRoot";
        public const string FlameShaderName = "PlanetDiscover/VFX/CelestialEyeFlame";
        public const string FlameShaderResourcePath = "Shaders/VFX/VFX_CelestialEyeFlame";

        // Coordenadas anatômicas exatas medidas por amostragem baricêntrica UV->3D no Blender em metros relativos
        // ao osso Head no referencial canônico do personagem: (Right=+X_dir, Up=+Y_cima, Forward=+Z_frente).
        private const float KaelRefHipsToHeadMeters = 0.58158f;
        private static readonly Vector3 KaelLeftEyeMeters = new Vector3(-0.0221f, 0.0934f, 0.1120f);
        private static readonly Vector3 KaelRightEyeMeters = new Vector3(0.0532f, 0.0905f, 0.1117f);
        private static readonly Vector3 KaelThirdEyeMeters = new Vector3(0.0131f, 0.1407f, 0.1274f);

        private const float KorrRefHipsToHeadMeters = 0.55693f;
        private static readonly Vector3 KorrLeftEyeMeters = new Vector3(-0.0252f, 0.2553f, 0.2125f);
        private static readonly Vector3 KorrRightEyeMeters = new Vector3(0.0645f, 0.2550f, 0.2135f);

        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropFlameColor = Shader.PropertyToID("_FlameColor");
        private static readonly int PropTipColor = Shader.PropertyToID("_TipColor");
        private static readonly int PropIntensity = Shader.PropertyToID("_Intensity");
        private static readonly int PropMode = Shader.PropertyToID("_Mode");
        private static readonly int PropSpeed = Shader.PropertyToID("_Speed");
        private static readonly int PropTurbulence = Shader.PropertyToID("_Turbulence");
        private static readonly int PropDriftDir = Shader.PropertyToID("_DriftDir");
        private static readonly int PropPhaseOffset = Shader.PropertyToID("_PhaseOffset");
        private static readonly int PropCustomTime = Shader.PropertyToID("_CustomTime");

        private static Mesh _sharedUnitQuadCentered;
        private static Mesh _sharedUnitQuadBottomPivot;
        private static Texture2D _sharedSparkTex;
        private static Shader _cachedFlameShader;
        private static Shader _cachedParticleShader;

        private struct FlameQuadSlot
        {
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Mpb;
            public float PhaseOffset;
            public bool IsCorneaGlow;
        }

        private CelestialEyeFlameArchetype _archetype = CelestialEyeFlameArchetype.None;
        private Transform _headBone;
        private GameObject _vfxRoot;
        private Light _browLight;
        private float _baseLightIntensity;
        private ParticleSystem _emberPs;
        private int _lastSyncedLayer = -1;
        private bool _built;

        private readonly List<FlameQuadSlot> _slots = new List<FlameQuadSlot>(8);
        private readonly List<Material> _ownedMaterials = new List<Material>(4);

        public CelestialEyeFlameArchetype Archetype => _archetype;
        public bool IsBuilt => _built && _vfxRoot != null;
        public int ActiveFlameRendererCount => _slots.Count;

        /// <summary>
        /// Identifica se o personagem instanciado é Kael (<see cref="CelestialEyeFlameArchetype.KaelSolarGold"/>)
        /// ou Valerius Korr (<see cref="CelestialEyeFlameArchetype.ValeriusKorrAzure"/>).
        /// Ignora avatares customizáveis (<c>Avatar_*</c>), Aelira (<c>Hero_Female_Base</c>), classes e outros NPCs.
        /// </summary>
        public static CelestialEyeFlameArchetype ResolveArchetype(GameObject root, string modelHint = "")
        {
            if (root == null) return CelestialEyeFlameArchetype.None;

            string matProbe = string.Empty;
            var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null && smr.sharedMaterial != null)
                matProbe = smr.sharedMaterial.name ?? string.Empty;

            return ResolveArchetypeFromNames(root.name, modelHint, matProbe);
        }

        /// <summary>
        /// Versão pura baseada em nomes/caminhos para detecção determinística e testes unitários.
        /// </summary>
        public static CelestialEyeFlameArchetype ResolveArchetypeFromNames(
            string rootName,
            string modelHint,
            string materialName = "")
        {
            string probe = $"{modelHint}|{rootName}|{materialName}".ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(probe))
                return CelestialEyeFlameArchetype.None;

            // Exclui explicitamente avatares customizados, Aelira, classes e o Anão ferreiro de Koor
            if (probe.Contains("avatar_m0") || probe.Contains("avatar_f0") || probe.Contains("avatarbody_")
                || probe.Contains("hero_female") || probe.Contains("aelira") || probe.Contains("princess")
                || probe.Contains("npc_koor") || probe.Contains("dwarf") || probe.Contains("anao")
                || probe.Contains("class_"))
            {
                return CelestialEyeFlameArchetype.None;
            }

            if (probe.Contains("valeriuskorr") || probe.Contains("valerius_korr") || probe.Contains("legendary_02"))
                return CelestialEyeFlameArchetype.ValeriusKorrAzure;

            if (probe.Contains("hero_male_base") || probe.Contains("hero_male_v2")
                || probe.Contains("hero_prince_anu") || probe.Contains("ally_kael")
                || probe.Contains("kael"))
            {
                return CelestialEyeFlameArchetype.KaelSolarGold;
            }

            return CelestialEyeFlameArchetype.None;
        }

        /// <summary>
        /// Anexa e inicializa automaticamente a luz/fogo ocular se <paramref name="root"/> for Kael ou Valerius Korr.
        /// Seguro para chamar múltiplas vezes (idempotente).
        /// </summary>
        public static CharacterCelestialEyeFlameVfx AttachIfEligible(GameObject root, string modelHint = "")
        {
            if (root == null) return null;
            var archetype = ResolveArchetype(root, modelHint);
            if (archetype == CelestialEyeFlameArchetype.None)
                return null;

            var comp = root.GetComponent<CharacterCelestialEyeFlameVfx>();
            if (comp == null)
                comp = root.AddComponent<CharacterCelestialEyeFlameVfx>();

            comp.Initialize(archetype);
            return comp;
        }

        public void Initialize(CelestialEyeFlameArchetype archetype)
        {
            if (archetype == CelestialEyeFlameArchetype.None)
                return;

            if (_built && _archetype == archetype && _vfxRoot != null)
            {
                SyncLayersIfNeeded(force: true);
                return;
            }

            CleanupBuiltObjects();
            _archetype = archetype;
            BuildOnHeadBone();
            SyncLayersIfNeeded(force: true);
        }

        private void OnEnable()
        {
            if (!_built && _archetype != CelestialEyeFlameArchetype.None)
                BuildOnHeadBone();
            SyncLayersIfNeeded(force: true);
        }

        private void LateUpdate()
        {
            if (!_built || _vfxRoot == null)
                return;

            SyncLayersIfNeeded(force: false);

            float t = Time.unscaledTime;
            for (int i = 0; i < _slots.Count; i++)
            {
                var slot = _slots[i];
                if (slot.Renderer == null) continue;
                slot.Mpb.SetFloat(PropCustomTime, t);
                slot.Renderer.SetPropertyBlock(slot.Mpb);
            }

            if (_browLight != null)
            {
                float organicPulse = 1f
                    + 0.055f * Mathf.Sin(t * 6.4f + 0.4f)
                    + 0.035f * Mathf.Sin(t * 12.1f + 1.9f);
                _browLight.intensity = _baseLightIntensity * organicPulse;
            }
        }

        private void OnDestroy()
        {
            CleanupBuiltObjects();
        }

        private void CleanupBuiltObjects()
        {
            _slots.Clear();
            if (_vfxRoot != null)
            {
                if (Application.isPlaying) Destroy(_vfxRoot);
                else DestroyImmediate(_vfxRoot);
                _vfxRoot = null;
            }
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                {
                    if (Application.isPlaying) Destroy(_ownedMaterials[i]);
                    else DestroyImmediate(_ownedMaterials[i]);
                }
            }
            _ownedMaterials.Clear();
            _browLight = null;
            _emberPs = null;
            _built = false;
        }

        private void BuildOnHeadBone()
        {
            var animator = GetComponentInChildren<Animator>(true);
            _headBone = ResolveBone(animator, HumanBodyBones.Head, "Head");
            if (_headBone == null)
                return;

            // Remove qualquer raiz anterior órfã no mesmo osso
            Transform existing = _headBone.Find(RootObjectName);
            if (existing != null)
            {
                if (Application.isPlaying) Destroy(existing.gameObject);
                else DestroyImmediate(existing.gameObject);
            }

            ComputeHeadLocalBasis(
                out Vector3 rightLocal,
                out Vector3 upLocal,
                out Vector3 fwdLocal,
                out float unitsPerMeter);

            // Monta o contêiner no espaço anatômico exato do rosto (localRotation alinhada a Right/Up/Forward do crânio)
            _vfxRoot = new GameObject(RootObjectName);
            _vfxRoot.transform.SetParent(_headBone, false);
            _vfxRoot.transform.localPosition = Vector3.zero;
            Quaternion faceBasisRot = Quaternion.LookRotation(fwdLocal.normalized, upLocal.normalized);
            _vfxRoot.transform.localRotation = faceBasisRot;
            // Mantém filhos diretamente em metros reais (compensa automaticamente escala 0,01 / 0,0094 do osso Mixamo!)
            _vfxRoot.transform.localScale = Vector3.one * unitsPerMeter;

            // Resolve paletas & dimensões ultra-sutis e limpas
            Color coreCol, flameCol, tipCol, lightCol, emberStartCol, emberEndCol;
            Vector3 leftEye, rightEye;
            bool includeThirdEye;
            float corneaW, corneaH, wispW, wispH, corneaIntensity, wispIntensity, sweepAngleDeg;

            if (_archetype == CelestialEyeFlameArchetype.KaelSolarGold)
            {
                // Kael: ouro solar celestial ultra-limpo — núcleo champanhe-ouro, corpo ouro líquido, pontas âmbar etéreo
                coreCol = new Color(1.00f, 0.96f, 0.78f, 1f);
                flameCol = new Color(1.00f, 0.74f, 0.18f, 1f);
                tipCol = new Color(0.88f, 0.42f, 0.05f, 1f);
                lightCol = new Color(1.00f, 0.78f, 0.28f, 1f);
                emberStartCol = new Color(1.00f, 0.88f, 0.48f, 0.64f);
                emberEndCol = new Color(0.95f, 0.46f, 0.06f, 0f);

                leftEye = KaelLeftEyeMeters;
                rightEye = KaelRightEyeMeters;
                includeThirdEye = true;

                corneaW = 0.036f;
                corneaH = 0.017f;
                wispW = 0.028f;
                wispH = 0.036f;
                corneaIntensity = 0.44f;
                wispIntensity = 0.49f;
                sweepAngleDeg = 46f;
                _baseLightIntensity = 0.32f;
            }
            else
            {
                // Valerius Korr: fogo espectral azul-celeste limpo — núcleo gelo-celeste, corpo ciano elétrico, pontas safira
                coreCol = new Color(0.88f, 0.98f, 1.00f, 1f);
                flameCol = new Color(0.20f, 0.78f, 1.00f, 1f);
                tipCol = new Color(0.06f, 0.34f, 0.94f, 1f);
                lightCol = new Color(0.28f, 0.78f, 1.00f, 1f);
                emberStartCol = new Color(0.68f, 0.95f, 1.00f, 0.68f);
                emberEndCol = new Color(0.08f, 0.38f, 0.96f, 0f);

                leftEye = KorrLeftEyeMeters;
                rightEye = KorrRightEyeMeters;
                includeThirdEye = false;

                corneaW = 0.044f;
                corneaH = 0.019f;
                wispW = 0.034f;
                wispH = 0.041f;
                corneaIntensity = 0.52f;
                wispIntensity = 0.55f;
                sweepAngleDeg = 50f;
                _baseLightIntensity = 0.38f;
            }

            Material flameMat = CreateEyeFlameMaterial(coreCol, flameCol, tipCol);

            // Olho Esquerdo (canto externo em -X -> flui suave para cima-esquerda rumo à têmpora)
            BuildSingleEyeCluster(
                "LeftEye",
                leftEye,
                outwardSign: -1f,
                corneaW, corneaH,
                wispW, wispH,
                corneaIntensity, wispIntensity,
                sweepAngleDeg,
                phaseSeed: 0.37f,
                flameMat);

            // Olho Direito (canto externo em +X -> flui suave para cima-direita rumo à têmpora)
            BuildSingleEyeCluster(
                "RightEye",
                rightEye,
                outwardSign: +1f,
                corneaW, corneaH,
                wispW, wispH,
                corneaIntensity, wispIntensity,
                sweepAngleDeg,
                phaseSeed: 2.83f,
                flameMat);

            // Aura serena e centralizada na gema dourada do 3º olho do Kael (limpa, sem chama vertical excessiva)
            if (includeThirdEye)
            {
                CreateFlameQuad(
                    "ThirdEyeAura",
                    _vfxRoot.transform,
                    KaelThirdEyeMeters + new Vector3(0f, 0f, 0.003f),
                    Quaternion.Euler(0f, 180f, 0f),
                    new Vector3(0.020f, 0.030f, 1f),
                    flameMat,
                    isCorneaGlow: true,
                    intensity: 0.34f,
                    driftDir: 0f,
                    phaseOffset: 5.11f,
                    useBottomPivot: false);
            }

            // Micro-centelhas etéreas ultra-finas subindo suavemente dos cantos dos olhos
            Vector3 eyeMid = (leftEye + rightEye) * 0.5f;
            float halfEyeSpan = Mathf.Max(0.026f, Mathf.Abs(rightEye.x - leftEye.x) * 0.5f);
            BuildSubtleEyeEmbers(eyeMid + new Vector3(0f, 0.006f, 0.006f), halfEyeSpan, emberStartCol, emberEndCol);

            // Micro PointLight suave na frente da ponte nasal (banha levemente sobrancelhas, têmporas e borda do elmo)
            BuildBrowMicroLight(eyeMid + new Vector3(0f, 0.008f, 0.058f), lightCol);

            _built = true;
        }

        private void BuildSingleEyeCluster(
            string prefix,
            Vector3 eyePosMeters,
            float outwardSign,
            float corneaW,
            float corneaH,
            float wispW,
            float wispH,
            float corneaIntensity,
            float wispIntensity,
            float sweepAngleDeg,
            float phaseSeed,
            Material sharedMat)
        {
            var anchor = new GameObject(prefix + "_Anchor");
            anchor.transform.SetParent(_vfxRoot.transform, false);
            anchor.transform.localPosition = eyePosMeters;
            anchor.transform.localRotation = Quaternion.identity;
            anchor.transform.localScale = Vector3.one;

            // 1) Brilho suave de fogo vivo em toda a fenda ocular (funciona com ou sem HDR Bloom)
            CreateFlameQuad(
                prefix + "_CorneaGlow",
                anchor.transform,
                new Vector3(0f, 0f, 0.0035f),
                Quaternion.Euler(0f, 180f + outwardSign * 10f, outwardSign * 5f),
                new Vector3(corneaW, corneaH, 1f),
                sharedMat,
                isCorneaGlow: true,
                intensity: corneaIntensity,
                driftDir: 0f,
                phaseOffset: phaseSeed,
                useBottomPivot: false);

            // 2) Rastro principal de fogo etéreo varrendo elegantemente para o canto externo/têmpora
            //    Com Y=180°, rotação Z = +outwardSign * sweepAngleDeg inclina o topo (+Y local) PARA FORA (templos)!
            CreateFlameQuad(
                prefix + "_FlameWispA",
                anchor.transform,
                new Vector3(outwardSign * (corneaW * 0.24f), -0.0015f, 0.0045f),
                Quaternion.Euler(-6f, 180f + outwardSign * 16f, outwardSign * sweepAngleDeg),
                new Vector3(wispW, wispH, 1f),
                sharedMat,
                isCorneaGlow: false,
                intensity: wispIntensity,
                driftDir: -outwardSign * 0.22f,
                phaseOffset: phaseSeed + 0.65f,
                useBottomPivot: true);

            // 3) Segunda lâmina cruzada em profundidade (~32° de giro em Y) para leitura volumétrica limpa em 3/4 e perfil
            CreateFlameQuad(
                prefix + "_FlameWispB",
                anchor.transform,
                new Vector3(outwardSign * (corneaW * 0.16f), 0.0005f, 0.0038f),
                Quaternion.Euler(-4f, 180f - outwardSign * 22f, outwardSign * (sweepAngleDeg * 0.72f)),
                new Vector3(wispW * 0.84f, wispH * 0.76f, 1f),
                sharedMat,
                isCorneaGlow: false,
                intensity: wispIntensity * 0.56f,
                driftDir: outwardSign * 0.16f,
                phaseOffset: phaseSeed + 1.92f,
                useBottomPivot: true);
        }

        private void CreateFlameQuad(
            string goName,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Material mat,
            bool isCorneaGlow,
            float intensity,
            float driftDir,
            float phaseOffset,
            bool useBottomPivot)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = useBottomPivot ? GetUnitQuadBottomPivot() : GetUnitQuadCentered();

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

            var mpb = new MaterialPropertyBlock();
            mpb.SetFloat(PropMode, isCorneaGlow ? 1f : 0f);
            mpb.SetFloat(PropIntensity, intensity);
            mpb.SetFloat(PropDriftDir, driftDir);
            mpb.SetFloat(PropPhaseOffset, phaseOffset);
            mpb.SetFloat(PropCustomTime, Time.unscaledTime);
            mr.SetPropertyBlock(mpb);

            _slots.Add(new FlameQuadSlot
            {
                Renderer = mr,
                Mpb = mpb,
                PhaseOffset = phaseOffset,
                IsCorneaGlow = isCorneaGlow
            });
        }

        private void BuildSubtleEyeEmbers(Vector3 localPos, float halfEyeSpan, Color startCol, Color endCol)
        {
            var go = new GameObject("EyeMicroEmbers");
            go.transform.SetParent(_vfxRoot.transform, false);
            go.transform.localPosition = localPos;
            // Aponta o eixo Z da emissão para cima (+Y do rosto) para centelhas subirem suavemente
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            go.transform.localScale = Vector3.one;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.duration = 2.0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.78f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.026f, 0.056f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.0014f, 0.0028f);
            main.startColor = startCol;
            main.maxParticles = 12;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.useUnscaledTime = true;
            main.playOnAwake = true;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 5.0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(halfEyeSpan * 2.15f, 0.008f, 0.006f);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(startCol, 0f),
                    new GradientColorKey(Color.Lerp(startCol, endCol, 0.55f), 0.55f),
                    new GradientColorKey(endCol, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.85f, 0.18f),
                    new GradientAlphaKey(0.45f, 0.65f),
                    new GradientAlphaKey(0f, 1f)
                });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            var curve = new AnimationCurve(
                new Keyframe(0f, 0.45f),
                new Keyframe(0.22f, 1.0f),
                new Keyframe(1f, 0.08f));
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.018f;
            noise.frequency = 2.6f;
            noise.scrollSpeed = 0.85f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.renderMode = ParticleSystemRenderMode.Billboard;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
                pr.sharedMaterial = CreateEmberParticleMaterial(startCol);
            }

            ps.Play();
            _emberPs = ps;
        }

        private void BuildBrowMicroLight(Vector3 localPos, Color lightCol)
        {
            var go = new GameObject("EyeBrowMicroLight");
            go.transform.SetParent(_vfxRoot.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;

            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = lightCol;
            l.range = 0.42f;
            l.intensity = _baseLightIntensity;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.Auto;
            _browLight = l;
        }

        private void ComputeHeadLocalBasis(
            out Vector3 rightLocal,
            out Vector3 upLocal,
            out Vector3 fwdLocal,
            out float unitsPerMeter)
        {
            float refHipsToHead = _archetype == CelestialEyeFlameArchetype.KaelSolarGold
                ? KaelRefHipsToHeadMeters
                : KorrRefHipsToHeadMeters;

            var smr = GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null && smr.sharedMesh != null && smr.bones != null && smr.bones.Length > 0)
            {
                var bindposes = smr.sharedMesh.bindposes;
                var bones = smr.bones;
                if (bindposes != null && bindposes.Length == bones.Length)
                {
                    int headIdx = FindBoneIndex(bones, _headBone, "Head");
                    int hipsIdx = FindBoneIndex(bones, null, "Hips");
                    int lArmIdx = FindBoneIndex(bones, null, "LeftArm");
                    int rArmIdx = FindBoneIndex(bones, null, "RightArm");

                    if (headIdx >= 0 && hipsIdx >= 0 && lArmIdx >= 0 && rArmIdx >= 0)
                    {
                        Matrix4x4 headBind = bindposes[headIdx].inverse;
                        Matrix4x4 hipsBind = bindposes[hipsIdx].inverse;
                        Matrix4x4 lArmBind = bindposes[lArmIdx].inverse;
                        Matrix4x4 rArmBind = bindposes[rArmIdx].inverse;

                        Vector3 headPosB = headBind.MultiplyPoint3x4(Vector3.zero);
                        Vector3 hipsPosB = hipsBind.MultiplyPoint3x4(Vector3.zero);
                        Vector3 lArmPosB = lArmBind.MultiplyPoint3x4(Vector3.zero);
                        Vector3 rArmPosB = rArmBind.MultiplyPoint3x4(Vector3.zero);

                        float hipsToHeadBind = Vector3.Distance(hipsPosB, headPosB);
                        if (hipsToHeadBind > 1e-4f)
                        {
                            Vector3 upB = (headPosB - hipsPosB).normalized;
                            Vector3 rightB = (rArmPosB - lArmPosB).normalized;
                            // Unity left-handed: Cross(Right, Up) = Forward (+Z fora do rosto)
                            Vector3 fwdB = Vector3.Cross(rightB, upB).normalized;
                            // Ortogonaliza rightB para garantir base 100% ortonormal
                            rightB = Vector3.Cross(upB, fwdB).normalized;

                            Matrix4x4 toHeadLocal = bindposes[headIdx]; // world(bind) -> Head local!
                            rightLocal = toHeadLocal.MultiplyVector(rightB).normalized;
                            upLocal = toHeadLocal.MultiplyVector(upB).normalized;
                            fwdLocal = toHeadLocal.MultiplyVector(fwdB).normalized;

                            // Converte distância em metros do modelo para unidades no espaço local do osso Head
                            float headLocalPerBindUnit = toHeadLocal.MultiplyVector(upB).magnitude;
                            unitsPerMeter = (hipsToHeadBind / refHipsToHead) * headLocalPerBindUnit;
                            if (unitsPerMeter > 1e-4f && !float.IsNaN(unitsPerMeter))
                                return;
                        }
                    }
                }
            }

            // Fallback seguro caso o modelo não possua bindposes completos (ex.: mock em testes unitários)
            rightLocal = Vector3.right;
            upLocal = Vector3.up;
            fwdLocal = Vector3.forward;
            float lossy = _headBone != null ? Mathf.Max(0.001f, _headBone.lossyScale.y) : 1f;
            unitsPerMeter = 1f / lossy;
        }

        private void SyncLayersIfNeeded(bool force)
        {
            if (_vfxRoot == null) return;
            int targetLayer = gameObject.layer;
            if (!force && targetLayer == _lastSyncedLayer) return;

            _lastSyncedLayer = targetLayer;
            SetLayerRecursive(_vfxRoot.transform, targetLayer);

            if (_browLight != null)
            {
                // Em câmeras isoladas (camada > 0, ex.: Formação/Ficha/Retrato), restringe a luz à camada do palco!
                _browLight.cullingMask = targetLayer == 0 ? ~0 : (1 << targetLayer);
            }
        }

        private static void SetLayerRecursive(Transform t, int layer)
        {
            if (t == null) return;
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++)
                SetLayerRecursive(t.GetChild(i), layer);
        }

        private Transform ResolveBone(Animator animator, HumanBodyBones humanBone, string shortName)
        {
            if (animator != null && animator.isHuman)
            {
                var t = animator.GetBoneTransform(humanBone);
                if (t != null) return t;
            }
            var all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                string n = all[i].name;
                if (string.Equals(n, shortName, StringComparison.OrdinalIgnoreCase)
                    || n.EndsWith(":" + shortName, StringComparison.OrdinalIgnoreCase)
                    || n.EndsWith("_" + shortName, StringComparison.OrdinalIgnoreCase))
                {
                    return all[i];
                }
            }
            return null;
        }

        private static int FindBoneIndex(Transform[] bones, Transform exact, string shortName)
        {
            if (exact != null)
            {
                for (int i = 0; i < bones.Length; i++)
                    if (bones[i] == exact) return i;
            }
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                string n = bones[i].name;
                if (string.Equals(n, shortName, StringComparison.OrdinalIgnoreCase)
                    || n.EndsWith(":" + shortName, StringComparison.OrdinalIgnoreCase)
                    || n.EndsWith("_" + shortName, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return -1;
        }

        private Material CreateEyeFlameMaterial(Color coreCol, Color flameCol, Color tipCol)
        {
            Shader sh = ResolveFlameShader();
            var mat = new Material(sh) { name = $"PD_EyeFlame_{_archetype}" };
            if (mat.HasProperty(PropCoreColor)) mat.SetColor(PropCoreColor, coreCol);
            if (mat.HasProperty(PropFlameColor)) mat.SetColor(PropFlameColor, flameCol);
            if (mat.HasProperty(PropTipColor)) mat.SetColor(PropTipColor, tipCol);
            if (mat.HasProperty(PropSpeed)) mat.SetFloat(PropSpeed, _archetype == CelestialEyeFlameArchetype.KaelSolarGold ? 2.40f : 2.75f);
            if (mat.HasProperty(PropTurbulence)) mat.SetFloat(PropTurbulence, 0.52f);
            _ownedMaterials.Add(mat);
            return mat;
        }

        private Material CreateEmberParticleMaterial(Color tint)
        {
            Shader sh = ResolveParticleShader();
            var mat = new Material(sh) { name = $"PD_EyeEmber_{_archetype}" };
            Texture2D tex = GetSharedSoftSparkTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = (int)RenderQueue.Transparent + 26;
            _ownedMaterials.Add(mat);
            return mat;
        }

        private static Shader ResolveFlameShader()
        {
            if (_cachedFlameShader == null)
            {
                _cachedFlameShader = Shader.Find(FlameShaderName)
                    ?? Resources.Load<Shader>(FlameShaderResourcePath)
                    ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default");
            }
            return _cachedFlameShader;
        }

        private static Shader ResolveParticleShader()
        {
            if (_cachedParticleShader == null)
            {
                _cachedParticleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Particles/Standard Unlit")
                    ?? Shader.Find("Sprites/Default");
            }
            return _cachedParticleShader;
        }

        private static Mesh GetUnitQuadCentered()
        {
            if (_sharedUnitQuadCentered != null) return _sharedUnitQuadCentered;
            var m = new Mesh { name = "PD_EyeQuadCentered" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            _sharedUnitQuadCentered = m;
            return m;
        }

        private static Mesh GetUnitQuadBottomPivot()
        {
            if (_sharedUnitQuadBottomPivot != null) return _sharedUnitQuadBottomPivot;
            var m = new Mesh { name = "PD_EyeQuadBottomPivot" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, 0.0f, 0f),
                new Vector3( 0.5f, 0.0f, 0f),
                new Vector3( 0.5f, 1.0f, 0f),
                new Vector3(-0.5f, 1.0f, 0f)
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            _sharedUnitQuadBottomPivot = m;
            return m;
        }

        private static Texture2D GetSharedSoftSparkTexture()
        {
            if (_sharedSparkTex != null) return _sharedSparkTex;
            const int sz = 32;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, mipChain: false)
            {
                name = "PD_SoftEyeSpark32",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float ny = (y + 0.5f) / sz * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x + 0.5f) / sz * 2f - 1f;
                    float r2 = nx * nx + ny * ny;
                    float a = Mathf.Clamp01(Mathf.Exp(-r2 * 5.6f) * Mathf.SmoothStep(1f, 0.35f, r2));
                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            _sharedSparkTex = tex;
            return tex;
        }
    }
}
