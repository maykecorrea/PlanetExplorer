using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Gerador Ultra-Leve Híbrido de Raios &amp; Arcos Fractais (Estilo Path of Exile 2):
    /// - MODO 1 (Sky Strike Billboard): usa 1 Quad de apenas 2 triângulos com Flipbook 4x2 (se o atlas
    ///   'Textures/VFX/vfx_fractal_lightning_atlas' existir) OU 1 tronco + 2-3 sub-galhos leves em LineRenderer,
    ///   trocando de forma 3-4x durante o golpe (peso praticamente ZERO na GPU!).
    /// - MODO 2 (Chain Arcs): conecta Muzzle da Arma -> Alvo -> Orbes -> Inimigos com Midpoint Displacement leve (10-14 verts).
    /// - MODO 3 (Perimeter Crawlers &amp; Radial Speed Streaks): raios rastejando pela borda do Campo de Chão + traços radiais de impacto.
    /// </summary>
    public sealed class ProceduralFractalLightningRenderer : MonoBehaviour
    {
        private sealed class ActiveBolt
        {
            public LineRenderer Lr;
            public Vector3 StartPos;
            public Vector3 EndPos;
            public float Elapsed;
            public float Duration;
            public float ReseedInterval;
            public float ReseedTimer;
            public float JitterAmp;
            public float BaseWidth;
            public int Segments;
            public Color Color;
            public Color CoreColor;
            public bool IsRadialStreak;
            public Vector3 StreakDir;
            public float StreakMaxRadius;
        }

        private sealed class ActiveFlipbookQuad
        {
            public GameObject Go;
            public MeshRenderer Mr;
            public MaterialPropertyBlock Mpb;
            public float Elapsed;
            public float Duration;
            public Vector3 BaseScale;
        }

        private static ProceduralFractalLightningRenderer _instance;
        private readonly Stack<LineRenderer> _linePool = new Stack<LineRenderer>(48);
        private readonly List<ActiveBolt> _activeBolts = new List<ActiveBolt>(48);
        private readonly Stack<ActiveFlipbookQuad> _quadPool = new Stack<ActiveFlipbookQuad>(16);
        private readonly List<ActiveFlipbookQuad> _activeQuads = new List<ActiveFlipbookQuad>(16);
        private readonly Vector3[] _pointScratch = new Vector3[32];

        private static Texture2D _flipbookAtlasTex;
        private static bool _flipbookLookupDone;
        private static Mesh _cachedQuadMesh;

        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropNoiseTex = Shader.PropertyToID("_NoiseTex");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropEmission = Shader.PropertyToID("_EmissionPower");
        private static readonly int PropUseFlipbook = Shader.PropertyToID("_UseFlipbook");
        private static readonly int PropCols = Shader.PropertyToID("_FlipbookCols");
        private static readonly int PropRows = Shader.PropertyToID("_FlipbookRows");
        private static readonly int PropFps = Shader.PropertyToID("_FlipbookFps");
        private static readonly int PropSeed = Shader.PropertyToID("_FlipbookSeed");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");

        public static int ActiveBoltCount => _instance != null ? _instance._activeBolts.Count : 0;
        public static int ActiveFlipbookCount => _instance != null ? _instance._activeQuads.Count : 0;
        public static bool HasCustomFlipbookAtlas
        {
            get
            {
                EnsureFlipbookLookup();
                return _flipbookAtlasTex != null;
            }
        }

        public static ProceduralFractalLightningRenderer EnsureInstance()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("_PlanetDiscover_FractalLightningPool");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            _instance = go.AddComponent<ProceduralFractalLightningRenderer>();
            return _instance;
        }

        private static void EnsureFlipbookLookup()
        {
            if (_flipbookLookupDone) return;
            _flipbookLookupDone = true;
            _flipbookAtlasTex = Resources.Load<Texture2D>("Textures/VFX/vfx_fractal_lightning_atlas");
        }

        /// <summary>
        /// Golpe Celestial vertical (Sky-to-Ground Strike — Prints 4 e 5):
        /// Se existir o atlas leve 'vfx_fractal_lightning_atlas' (4x2), renderiza 1 Quad de 2 triângulos trocando 3-4 frames!
        /// Complementa sempre com 1 tronco + 2-3 sub-galhos leves + clarão de luz pontual no impacto!
        /// </summary>
        public static void SpawnSkyStrike(Vector3 impactWorldPos, Color primaryColor, float skyHeight = 16.5f, int subBranches = 3, float duration = 0.34f)
        {
            var inst = EnsureInstance();
            EnsureFlipbookLookup();

            Vector3 skyTop = impactWorldPos + new Vector3(UnityEngine.Random.Range(-1.4f, 1.4f), skyHeight, UnityEngine.Random.Range(-1.4f, 1.4f));
            Color hotCore = new Color(4.4f, 4.7f, 5.4f, 1f);

            // 1. Se houver textura Flipbook 4x2 ("muleta leve"), spawna Quad Billboard 2 triângulos!
            if (_flipbookAtlasTex != null)
            {
                inst.SpawnFlipbookBillboard(
                    impactWorldPos + Vector3.up * (skyHeight * 0.48f),
                    new Vector3(4.2f, skyHeight, 1f),
                    _flipbookAtlasTex,
                    primaryColor,
                    hotCore,
                    4f, 2f, 18f,
                    duration);
            }

            // 2. Tronco principal ultra-leve (14 vértices) + 2-3 sub-galhos (7 vértices cada)
            inst.SpawnSingleBolt(skyTop, impactWorldPos, primaryColor, hotCore, segments: 14, width: 0.36f, jitter: 1.05f, duration: duration, reseedInterval: 0.065f);

            int clampedBranches = Mathf.Clamp(subBranches, 0, 4);
            for (int b = 0; b < clampedBranches; b++)
            {
                float tStart = UnityEngine.Random.Range(0.22f, 0.72f);
                Vector3 branchOrigin = Vector3.Lerp(skyTop, impactWorldPos, tStart)
                    + new Vector3(UnityEngine.Random.Range(-0.6f, 0.6f), 0f, UnityEngine.Random.Range(-0.6f, 0.6f));
                Vector3 branchEnd = impactWorldPos
                    + new Vector3(UnityEngine.Random.Range(-3.2f, 3.2f), UnityEngine.Random.Range(0.15f, 2.8f), UnityEngine.Random.Range(-3.2f, 3.2f));
                inst.SpawnSingleBolt(branchOrigin, branchEnd, primaryColor, hotCore, segments: 7, width: 0.14f, jitter: 0.52f, duration: duration * 0.85f, reseedInterval: 0.065f);
            }

            // 3. Luz dinâmica real sem sombra iluminando pedras, chão e inimigos no impacto!
            VfxDynamicLightPool.SpawnFlashLight(impactWorldPos, primaryColor, peakIntensity: 15f, range: 10.5f, duration: duration * 0.95f);
        }

        /// <summary>
        /// Arco em Cadeia entre Arma/Muzzle -> Inimigo -> Orbe -> Próximo Inimigo (Prints 1, 2, 7, 8).
        /// </summary>
        public static void SpawnChainArc(Vector3 fromWorldPos, Vector3 toWorldPos, Color primaryColor, int subBranches = 2, float width = 0.22f, float duration = 0.26f)
        {
            var inst = EnsureInstance();
            Color hotCore = new Color(4.0f, 4.4f, 5.2f, 1f);
            float dist = Vector3.Distance(fromWorldPos, toWorldPos);
            float jitter = Mathf.Clamp(dist * 0.11f, 0.18f, 0.95f);

            inst.SpawnSingleBolt(fromWorldPos, toWorldPos, primaryColor, hotCore, segments: 11, width: width, jitter: jitter, duration: duration, reseedInterval: 0.055f);

            int clamped = Mathf.Clamp(subBranches, 0, 3);
            for (int b = 0; b < clamped; b++)
            {
                Vector3 mid = Vector3.Lerp(fromWorldPos, toWorldPos, UnityEngine.Random.Range(0.28f, 0.72f));
                Vector3 off = UnityEngine.Random.onUnitSphere * Mathf.Clamp(dist * 0.28f, 0.45f, 1.8f);
                off.y = Mathf.Clamp(off.y, -0.35f, 1.1f);
                inst.SpawnSingleBolt(mid, mid + off, primaryColor, hotCore, segments: 6, width: width * 0.48f, jitter: jitter * 0.6f, duration: duration * 0.8f, reseedInterval: 0.055f);
            }

            VfxDynamicLightPool.SpawnFlashLight((fromWorldPos + toWorldPos) * 0.5f, primaryColor, peakIntensity: 8.5f, range: 6.5f, duration: duration);
        }

        /// <summary>
        /// Raios rastejantes na borda e interior do Campo de Chão (Prints 6–10).
        /// </summary>
        public static void SpawnPerimeterCrawlers(Vector3 centerWorldPos, float radius, Color primaryColor, int boltCount = 5, float duration = 0.30f)
        {
            var inst = EnsureInstance();
            Color hotCore = new Color(3.8f, 4.2f, 5.2f, 1f);
            int count = Mathf.Clamp(boltCount, 1, 8);
            float y = centerWorldPos.y + 0.14f;

            for (int i = 0; i < count; i++)
            {
                float a0 = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                bool crossInterior = (i % 2 == 0);
                float a1 = crossInterior ? a0 + UnityEngine.Random.Range(0.9f, 2.2f) : a0 + UnityEngine.Random.Range(0.35f, 0.75f);
                float r0 = crossInterior ? UnityEngine.Random.Range(radius * 0.15f, radius * 0.88f) : radius * 0.96f;
                float r1 = crossInterior ? UnityEngine.Random.Range(radius * 0.45f, radius * 0.96f) : radius * 0.96f;

                Vector3 p0 = new Vector3(centerWorldPos.x + Mathf.Cos(a0) * r0, y, centerWorldPos.z + Mathf.Sin(a0) * r0);
                Vector3 p1 = new Vector3(centerWorldPos.x + Mathf.Cos(a1) * r1, y + UnityEngine.Random.Range(0f, 0.25f), centerWorldPos.z + Mathf.Sin(a1) * r1);
                inst.SpawnSingleBolt(p0, p1, primaryColor, hotCore, segments: 8, width: 0.12f, jitter: 0.34f, duration: duration, reseedInterval: 0.07f);
            }
        }

        /// <summary>
        /// Traços radiais de velocidade explodindo do centro para a borda durante a expansão de um campo (Prints 6–7).
        /// </summary>
        public static void SpawnRadialImpactStreaks(Vector3 centerWorldPos, float maxRadius, Color primaryColor, int streakCount = 12, float duration = 0.34f)
        {
            var inst = EnsureInstance();
            Color hotCore = new Color(2.4f, 2.5f, 2.8f, 1f);
            int count = Mathf.Clamp(streakCount, 4, 16);
            float clampedRadius = Mathf.Clamp(maxRadius, 0.9f, 3.8f);
            Vector3 origin = centerWorldPos + Vector3.up * 0.22f;

            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.18f, 0.18f);
                float lift = UnityEngine.Random.Range(-0.12f, 0.32f);
                Vector3 dir = new Vector3(Mathf.Cos(angle), lift, Mathf.Sin(angle)).normalized;
                float streakWidth = UnityEngine.Random.Range(0.032f, 0.052f);
                var lr = inst.AcquireLine(primaryColor, hotCore, streakWidth, emissionOverride: 2.05f);
                lr.positionCount = 2;
                lr.SetPosition(0, origin + dir * 0.22f);
                lr.SetPosition(1, origin + dir * 0.78f);
                inst._activeBolts.Add(new ActiveBolt
                {
                    Lr = lr,
                    StartPos = origin,
                    EndPos = origin + dir * clampedRadius,
                    Elapsed = 0f,
                    Duration = duration,
                    BaseWidth = streakWidth,
                    Segments = 2,
                    Color = primaryColor,
                    CoreColor = hotCore,
                    IsRadialStreak = true,
                    StreakDir = dir,
                    StreakMaxRadius = clampedRadius
                });
            }
        }

        private void SpawnSingleBolt(Vector3 start, Vector3 end, Color col, Color coreCol, int segments, float width, float jitter, float duration, float reseedInterval)
        {
            var lr = AcquireLine(col, coreCol, width);
            int segs = Mathf.Clamp(segments, 4, 24);
            var bolt = new ActiveBolt
            {
                Lr = lr,
                StartPos = start,
                EndPos = end,
                Elapsed = 0f,
                Duration = Mathf.Max(0.08f, duration),
                ReseedInterval = Mathf.Max(0.03f, reseedInterval),
                ReseedTimer = 0f,
                JitterAmp = jitter,
                BaseWidth = width,
                Segments = segs,
                Color = col,
                CoreColor = coreCol
            };
            FillFractalPositions(bolt);
            _activeBolts.Add(bolt);
        }

        private LineRenderer AcquireLine(Color col, Color coreCol, float width, float emissionOverride = 3.4f)
        {
            LineRenderer lr = null;
            while (_linePool.Count > 0 && lr == null)
                lr = _linePool.Pop();

            if (lr == null)
            {
                var go = new GameObject("PooledFractalBolt");
                go.transform.SetParent(transform, false);
                lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.alignment = LineAlignment.View;
                lr.textureMode = LineTextureMode.Stretch;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.sharedMaterial = VfxObjectPoolAndLibrary.GetTemplateMaterial(VfxShaderKind.FractalLightningArc);
            }

            lr.gameObject.SetActive(true);
            lr.startWidth = width;
            lr.endWidth = width * 0.28f;
            lr.startColor = col;
            lr.endColor = col;

            var mpb = new MaterialPropertyBlock();
            mpb.SetColor(PropColor, col);
            mpb.SetColor(PropCoreColor, coreCol);
            mpb.SetFloat(PropUseFlipbook, 0f);
            mpb.SetFloat(PropEmission, emissionOverride);
            mpb.SetFloat(PropAlpha, 1f);
            var noise = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.LightningArc);
            if (noise != null) mpb.SetTexture(PropNoiseTex, noise);
            lr.SetPropertyBlock(mpb);
            return lr;
        }

        private void SpawnFlipbookBillboard(Vector3 worldPos, Vector3 scale, Texture2D atlas, Color col, Color coreCol, float cols, float rows, float fps, float duration)
        {
            ActiveFlipbookQuad q = null;
            while (_quadPool.Count > 0 && q == null)
            {
                var cand = _quadPool.Pop();
                if (cand != null && cand.Go != null) q = cand;
            }

            if (q == null)
            {
                if (_cachedQuadMesh == null)
                {
                    var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    _cachedQuadMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                    if (Application.isPlaying) Destroy(tmp);
                    else DestroyImmediate(tmp);
                }
                var go = new GameObject("PooledLightningFlipbook");
                go.transform.SetParent(transform, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _cachedQuadMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = VfxObjectPoolAndLibrary.GetTemplateMaterial(VfxShaderKind.FractalLightningArc);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                q = new ActiveFlipbookQuad { Go = go, Mr = mr, Mpb = new MaterialPropertyBlock() };
            }

            q.Go.transform.position = worldPos;
            q.Go.transform.localScale = scale;
            q.BaseScale = scale;
            q.Elapsed = 0f;
            q.Duration = Mathf.Max(0.10f, duration);
            q.Mpb.Clear();
            q.Mpb.SetTexture(PropMainTex, atlas);
            q.Mpb.SetColor(PropColor, col);
            q.Mpb.SetColor(PropCoreColor, coreCol);
            q.Mpb.SetFloat(PropUseFlipbook, 1f);
            q.Mpb.SetFloat(PropCols, cols);
            q.Mpb.SetFloat(PropRows, rows);
            q.Mpb.SetFloat(PropFps, fps);
            q.Mpb.SetFloat(PropSeed, UnityEngine.Random.Range(0f, cols * rows));
            q.Mpb.SetFloat(PropEmission, 3.8f);
            q.Mpb.SetFloat(PropAlpha, 1f);
            q.Mr.SetPropertyBlock(q.Mpb);
            q.Go.SetActive(true);
            _activeQuads.Add(q);
        }

        private void FillFractalPositions(ActiveBolt b)
        {
            int count = b.Segments + 1;
            b.Lr.positionCount = count;

            Vector3 dir = b.EndPos - b.StartPos;
            Vector3 up = Mathf.Abs(Vector3.Dot(dir.normalized, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
            Vector3 right = Vector3.Cross(dir.normalized, up).normalized;
            Vector3 ortho = Vector3.Cross(right, dir.normalized).normalized;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)b.Segments;
                Vector3 p = Vector3.Lerp(b.StartPos, b.EndPos, t);
                if (i > 0 && i < count - 1)
                {
                    float taper = Mathf.Sin(t * Mathf.PI); // 0 nas pontas, 1 no meio
                    float r1 = UnityEngine.Random.Range(-1f, 1f) * b.JitterAmp * taper;
                    float r2 = UnityEngine.Random.Range(-1f, 1f) * b.JitterAmp * taper;
                    p += right * r1 + ortho * r2;
                }
                _pointScratch[i] = p;
            }

            for (int i = 0; i < count; i++)
                b.Lr.SetPosition(i, _pointScratch[i]);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            for (int i = _activeBolts.Count - 1; i >= 0; i--)
            {
                var b = _activeBolts[i];
                b.Elapsed += dt;
                float t = Mathf.Clamp01(b.Elapsed / b.Duration);
                if (t >= 1f || b.Lr == null)
                {
                    if (b.Lr != null)
                    {
                        b.Lr.gameObject.SetActive(false);
                        _linePool.Push(b.Lr);
                    }
                    _activeBolts.RemoveAt(i);
                    continue;
                }

                float fade = 1f - t * t;
                if (b.IsRadialStreak)
                {
                    float headR = Mathf.Lerp(0.28f, b.StreakMaxRadius, Mathf.Sqrt(t));
                    float tailR = Mathf.Max(0.10f, headR - Mathf.Lerp(0.95f, 0.28f, t));
                    b.Lr.SetPosition(0, b.StartPos + b.StreakDir * tailR);
                    b.Lr.SetPosition(1, b.StartPos + b.StreakDir * headR);
                    b.Lr.startWidth = b.BaseWidth * fade;
                    b.Lr.endWidth = b.BaseWidth * 0.16f * fade;
                }
                else
                {
                    b.ReseedTimer += dt;
                    if (b.ReseedTimer >= b.ReseedInterval)
                    {
                        b.ReseedTimer = 0f;
                        FillFractalPositions(b);
                    }
                    b.Lr.startWidth = b.BaseWidth * fade;
                    b.Lr.endWidth = b.BaseWidth * 0.45f * fade;
                }
                Color c = b.Color;
                c.a = fade;
                b.Lr.startColor = c;
                b.Lr.endColor = c;
            }

            // Billboard vertical (eixo Y) para os Quads Flipbook de Sky Strike
            Camera cam = Camera.main;
            for (int i = _activeQuads.Count - 1; i >= 0; i--)
            {
                var q = _activeQuads[i];
                q.Elapsed += dt;
                float t = Mathf.Clamp01(q.Elapsed / q.Duration);
                if (t >= 1f || q.Go == null)
                {
                    if (q.Go != null)
                    {
                        q.Go.SetActive(false);
                        _quadPool.Push(q);
                    }
                    _activeQuads.RemoveAt(i);
                    continue;
                }

                if (cam != null)
                {
                    Vector3 toCam = cam.transform.position - q.Go.transform.position;
                    toCam.y = 0f;
                    if (toCam.sqrMagnitude > 0.001f)
                        q.Go.transform.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
                }

                q.Mpb.SetFloat(PropAlpha, 1f - t * t);
                q.Mr.SetPropertyBlock(q.Mpb);
            }
        }
    }
}
