using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador de Rastro & Eco de Movimento de Armas 3D (Blade Motion Smear / Afterimage Ribbon)
    /// e Onda Flamejante Volumétrica em Crescente (Samurai & qualquer arma/skill flamejante do jogo):
    /// - Modo padrão (<see cref="BeginSwing"/>): faixa curva de eco de aço acompanhando a trajetória exata da lâmina.
    /// - Modo Chama Volumétrica (<see cref="BeginVolumetricFlameSwing(VolumetricFlamePalette, float)"/>):
    ///   malha dinâmica HDR de 3 camadas sobrepostas (cortina saturada de fogo expandida + estrias luminosas
    ///   de plasma + fio crescente branco-incandescente na borda externa) fiel à referência AAA!
    /// </summary>
    public sealed class WeaponSwingTrailController : MonoBehaviour
    {
        private struct TrailSample
        {
            public Vector3 BaseWorld;
            public Vector3 TipWorld;
            public float SpawnTime;
        }

        private readonly List<TrailSample> _samples = new List<TrailSample>(48);
        private Transform _trackedTransform;
        private Vector3 _localBaseOffset = new Vector3(0f, 0.14f, 0f);
        private Vector3 _localTipOffset = new Vector3(0f, 1.05f, 0f);

        private GameObject _meshObject;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _ribbonMesh;
        private Material _ribbonMaterial;
        private Material _volumetricFlameMaterial;

        private bool _isEmitting;
        private float _emitRemainingSeconds;
        private float _sampleLifetime = 0.21f;
        private float _clock;
        private float _intensity = 1.0f;
        private Color _activeTint = new Color(0.94f, 0.97f, 1.00f, 0.78f);

        // Estado do modo reutilizável de Chama Volumétrica (3 camadas HDR + alcance estendido)
        private bool _volumetricFlameMode;
        private Color _flameCoreColor = new Color(1.00f, 0.94f, 0.96f, 1.00f);
        private Color _flameInnerColor = new Color(1.00f, 0.26f, 0.47f, 0.96f);
        private Color _flameOuterColor = new Color(0.91f, 0.03f, 0.16f, 0.92f);
        private float _flameReachMultiplier = 1.88f;
        private float _flameTurbulence = 1.0f;

        private static Texture2D _sharedSmearEchoTexture;
        private static Shader _sharedTrailShader;

        // Buffers reutilizáveis para zero GC por frame
        private readonly List<Vector3> _verts = new List<Vector3>(384);
        private readonly List<Vector2> _uvs = new List<Vector2>(384);
        private readonly List<Color> _colors = new List<Color>(384);
        private readonly List<int> _tris = new List<int>(1152);

        public bool IsEmitting => _isEmitting;
        public int ActiveSampleCount => _samples.Count;
        public int GeneratedVertexCount => _ribbonMesh != null ? _ribbonMesh.vertexCount : 0;
        public int GeneratedTriangleCount => _ribbonMesh != null ? _ribbonMesh.triangles.Length / 3 : 0;
        public Color ActiveTint => _activeTint;
        public Vector3 LocalBaseOffset => _localBaseOffset;
        public Vector3 LocalTipOffset => _localTipOffset;
        public bool IsVolumetricFlameMode => _volumetricFlameMode;
        public Color ActiveFlameOuterColor => _flameOuterColor;
        public Color ActiveFlameInnerColor => _flameInnerColor;
        public Color ActiveFlameCoreColor => _flameCoreColor;
        public float FlameReachMultiplier => _flameReachMultiplier;

        public void ConfigureForWeapon(Transform weaponTransform, string weaponResourcePath = null)
        {
            _trackedTransform = weaponTransform != null ? weaponTransform : transform;
            ComputeBladeSegmentOffsets(_trackedTransform, weaponResourcePath, out _localBaseOffset, out _localTipOffset);
            EnsureMeshObjects();
        }

        public void ConfigureForLimb(Transform limbTransform, float reachMeters = 0.42f)
        {
            _trackedTransform = limbTransform != null ? limbTransform : transform;
            _localBaseOffset = Vector3.zero;
            _localTipOffset = new Vector3(0f, reachMeters, 0f);
            EnsureMeshObjects();
        }

        /// <summary>
        /// Inicia a emissão do rastro com eco de movimento da espada/arma durante a janela do golpe.
        /// </summary>
        public void BeginSwing(float durationSeconds = 0.38f, Color? tint = null, float intensity = 1.0f, float trailPersistence = 0.21f)
        {
            EnsureMeshObjects();
            _volumetricFlameMode = false;
            if (_meshRenderer != null && _ribbonMaterial != null)
                _meshRenderer.sharedMaterial = _ribbonMaterial;

            _isEmitting = true;
            _emitRemainingSeconds = Mathf.Clamp(durationSeconds, 0.14f, 1.35f);
            _sampleLifetime = Mathf.Clamp(trailPersistence, 0.12f, 0.42f);
            _intensity = Mathf.Clamp(intensity, 0.45f, 1.5f);
            _activeTint = tint ?? new Color(0.94f, 0.97f, 1.00f, 0.78f);

            // Limpa amostra antiga parada para o novo corte nascer limpo da posição atual da lâmina
            _samples.Clear();
            RecordCurrentSample();
            if (_meshObject != null) _meshObject.SetActive(true);
        }

        /// <summary>
        /// Inicia a emissão da Onda Flamejante Volumétrica em Crescente (3 camadas HDR sobrepostas:
        /// cortina saturada expandida + estrias luminosas radiais + fio cortante branco-incandescente).
        /// Reutilizável para golpes/magias do Samurai e qualquer outra arma, chefe ou habilidade flamejante!
        /// </summary>
        public void BeginVolumetricFlameSwing(VolumetricFlamePalette palette, float durationSeconds = 0.42f)
        {
            BeginVolumetricFlameSwing(
                durationSeconds,
                VolumetricFlameVfxLibrary.ToCoreColor(palette, 1.0f),
                VolumetricFlameVfxLibrary.ToInnerColor(palette, 0.96f),
                VolumetricFlameVfxLibrary.ToOuterColor(palette, 0.94f),
                palette.Intensity,
                palette.SwingRibbonPersistence,
                palette.FlameReachMultiplier,
                palette.FlameTurbulence);
        }

        /// <summary>Sobrecarga direta por cores e parâmetros para customização fina da onda flamejante.</summary>
        public void BeginVolumetricFlameSwing(
            float durationSeconds,
            Color coreEdgeColor,
            Color innerFlameColor,
            Color outerFlameColor,
            float intensity = 1.38f,
            float trailPersistence = 0.33f,
            float flameReachMultiplier = 1.90f,
            float flameTurbulence = 1.0f)
        {
            EnsureMeshObjects();
            if (_volumetricFlameMaterial == null)
            {
                _volumetricFlameMaterial = VolumetricFlameVfxLibrary.CreateAdditiveFlameMaterial(
                    VolumetricFlameVfxLibrary.GetSweepingFlameRibbonTexture(),
                    "Mat_WeaponSwingVolumetricFlame");
            }
            _volumetricFlameMode = true;
            _flameCoreColor = coreEdgeColor;
            _flameInnerColor = innerFlameColor;
            _flameOuterColor = outerFlameColor;
            _flameReachMultiplier = Mathf.Clamp(flameReachMultiplier, 1.15f, 3.00f);
            _flameTurbulence = Mathf.Clamp(flameTurbulence, 0.25f, 2.00f);
            _activeTint = outerFlameColor;

            if (_meshRenderer != null && _volumetricFlameMaterial != null)
                _meshRenderer.sharedMaterial = _volumetricFlameMaterial;

            _isEmitting = true;
            _emitRemainingSeconds = Mathf.Clamp(durationSeconds, 0.16f, 1.65f);
            _sampleLifetime = Mathf.Clamp(trailPersistence, 0.16f, 0.65f);
            _intensity = Mathf.Clamp(intensity, 0.75f, 2.20f);

            _samples.Clear();
            RecordCurrentSample();
            if (_meshObject != null) _meshObject.SetActive(true);
        }

        public void StopSwingImmediate()
        {
            _isEmitting = false;
            _emitRemainingSeconds = 0f;
            _samples.Clear();
            RebuildRibbonMesh();
        }

        /// <summary>
        /// Cor de rastro recomendada por tipo de dano — golpe físico normal usa branco-aço translúcido com eco sutil!
        /// </summary>
        public static Color ResolveSwingTint(DamagePopupKind kind)
        {
            switch (kind)
            {
                case DamagePopupKind.Ice:       return new Color(0.45f, 0.85f, 1.00f, 0.82f);
                case DamagePopupKind.Lightning: return new Color(0.95f, 0.74f, 0.18f, 0.84f);
                case DamagePopupKind.Poison:    return new Color(0.35f, 0.94f, 0.42f, 0.80f);
                case DamagePopupKind.Fire:      return new Color(1.00f, 0.56f, 0.22f, 0.84f);
                case DamagePopupKind.Dark:      return new Color(0.76f, 0.42f, 1.00f, 0.82f);
                case DamagePopupKind.Light:     return new Color(1.00f, 0.96f, 0.72f, 0.84f);
                case DamagePopupKind.Cosmic:    return new Color(0.38f, 0.94f, 1.00f, 0.82f);
                default:                        return new Color(0.94f, 0.97f, 1.00f, 0.76f); // Eco de aço físico realista!
            }
        }

        private static void ComputeBladeSegmentOffsets(
            Transform weaponRoot,
            string resourcePath,
            out Vector3 baseOffset,
            out Vector3 tipOffset)
        {
            baseOffset = new Vector3(0f, 0.14f, 0f);
            tipOffset = new Vector3(0f, 1.05f, 0f);

            if (weaponRoot == null) return;

            // Mede os vértices reais das malhas da arma no espaço local do root da arma (+Y = eixo canônico da lâmina!)
            var filters = weaponRoot.GetComponentsInChildren<MeshFilter>(true);
            bool foundAny = false;
            float minY = float.MaxValue;
            float maxY = float.MinValue;
            float minX = float.MaxValue;
            float maxX = float.MinValue;
            float minZ = float.MaxValue;
            float maxZ = float.MinValue;

            Matrix4x4 rootInv = weaponRoot.worldToLocalMatrix;
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds;
                Matrix4x4 toRoot = rootInv * mf.transform.localToWorldMatrix;

                Vector3 c = b.center;
                Vector3 e = b.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 p = toRoot.MultiplyPoint3x4(new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z));
                    if (p.y < minY) minY = p.y;
                    if (p.y > maxY) maxY = p.y;
                    if (p.x < minX) minX = p.x;
                    if (p.x > maxX) maxX = p.x;
                    if (p.z < minZ) minZ = p.z;
                    if (p.z > maxZ) maxZ = p.z;
                    foundAny = true;
                }
            }

            if (foundAny)
            {
                float spanX = maxX - minX;
                float spanY = maxY - minY;
                float spanZ = maxZ - minZ;

                // Usa o maior eixo real da arma (em 99% dos nossos 23 FBX calibrados é +Y)
                if (spanY >= spanX && spanY >= spanZ && spanY > 0.08f)
                {
                    float startY = Mathf.Lerp(minY, maxY, 0.22f);
                    float endY = maxY + Mathf.Min(0.14f, spanY * 0.08f);
                    baseOffset = new Vector3((minX + maxX) * 0.5f, startY, (minZ + maxZ) * 0.5f);
                    tipOffset = new Vector3((minX + maxX) * 0.5f, endY, (minZ + maxZ) * 0.5f);
                }
                else if (spanZ >= spanX && spanZ > 0.08f)
                {
                    float startZ = Mathf.Lerp(minZ, maxZ, 0.22f);
                    baseOffset = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, startZ);
                    tipOffset = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, maxZ + 0.08f);
                }
                else if (spanX > 0.08f)
                {
                    float startX = Mathf.Lerp(minX, maxX, 0.22f);
                    baseOffset = new Vector3(startX, (minY + maxY) * 0.5f, (minZ + maxZ) * 0.5f);
                    tipOffset = new Vector3(maxX + 0.08f, (minY + maxY) * 0.5f, (minZ + maxZ) * 0.5f);
                }
            }

            // Ajuste fino para manoplas/luvas (rastro mais largo e curto saindo dos nós dos dedos)
            if (!string.IsNullOrEmpty(resourcePath) && resourcePath.IndexOf("luva", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                baseOffset = new Vector3(0f, 0.02f, -0.06f);
                tipOffset = new Vector3(0f, 0.36f, 0.06f);
            }
        }

        private void EnsureMeshObjects()
        {
            if (_meshObject != null && _ribbonMesh != null && _ribbonMaterial != null) return;

            _meshObject = new GameObject($"{gameObject.name}_SwingEchoRibbon");
            _meshObject.hideFlags = HideFlags.DontSave;
            // Fica em world-space sem parente para os vértices históricos não girarem junto com a mão!
            _meshFilter = _meshObject.AddComponent<MeshFilter>();
            _meshRenderer = _meshObject.AddComponent<MeshRenderer>();

            _ribbonMesh = new Mesh { name = "WeaponSwingEchoRibbonMesh" };
            _ribbonMesh.MarkDynamic();
            _meshFilter.sharedMesh = _ribbonMesh;

            _ribbonMaterial = CreateTrailMaterial();
            _meshRenderer.sharedMaterial = _ribbonMaterial;
            _meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _meshRenderer.receiveShadows = false;
            _meshRenderer.sortingOrder = 180;
        }

        /// <summary>Shader e textura procedural compartilhados já prontos (t563u).</summary>
        public static bool SharedReady => _sharedTrailShader != null && _sharedSmearEchoTexture != null;

        /// <summary>Cria os recursos estáticos do rastro (shader + textura) fora do frame do spawn — mesmo resultado.</summary>
        public static void PrewarmShared()
        {
            if (_sharedTrailShader == null)
            {
                _sharedTrailShader = Shader.Find("Sprites/Default")
                    ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Unlit/Transparent");
            }
            if (_sharedSmearEchoTexture == null)
                _sharedSmearEchoTexture = BuildSmearEchoTexture();
        }

        private static Material CreateTrailMaterial()
        {
            if (_sharedTrailShader == null)
            {
                _sharedTrailShader = Shader.Find("Sprites/Default")
                    ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Unlit/Transparent");
            }
            if (_sharedSmearEchoTexture == null)
                _sharedSmearEchoTexture = BuildSmearEchoTexture();

            var mat = new Material(_sharedTrailShader);
            mat.name = "Mat_WeaponSwingEchoSmear";
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", _sharedSmearEchoTexture);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _sharedSmearEchoTexture);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)CullMode.Off);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3150;
            return mat;
        }

        /// <summary>
        /// Gera textura 256×128 de rastro de lâmina com efeito de "eco" (faixas translúcidas de pós-imagem
        /// + linhas de velocidade + fio cortante brilhante na ponta, igual à referência visual!).
        /// UV.x = 0 (borda atual da lâmina) → 1 (cauda do eco sumindo).
        /// UV.y = 0 (empunhadura) → 1 (ponta da espada).
        /// </summary>
        private static Texture2D BuildSmearEchoTexture()
        {
            const int w = 256;
            const int h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.name = "Tex_WeaponSwingEchoSmear";

            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1); // 0 = base, 1 = ponta da lâmina
                // Mais forte na lâmina média/ponta, suavizando na empunhadura e na extremidade extrema
                float bladeProfile = Mathf.SmoothStep(0.0f, 0.28f, v) * Mathf.SmoothStep(1.0f, 0.90f, v);
                float tipEdgeGlow = Mathf.Exp(-Mathf.Pow((v - 0.84f) / 0.10f, 2f)) * 0.72f;

                // Linhas finas de velocidade/corte ao longo do arco (como estrias sutis de movimento rápido)
                float speedStriations = 0.78f + 0.22f * Mathf.Sin(v * Mathf.PI * 14f);

                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1); // 0 = lâmina agora, 1 = cauda antiga

                    // 1) Corpo contínuo do rastro (smear) que desvanece suavemente até a cauda
                    float mainFade = Mathf.Pow(1f - u, 1.55f);

                    // 2) Borda frontal cortante logo atrás da lâmina real
                    float leadingEdge = Mathf.Exp(-Mathf.Pow((u - 0.045f) / 0.045f, 2f)) * 0.95f;

                    // 3) Bandas discretas de "ECO / PÓS-IMAGEM" da espada (3 ecos suaves decrescentes!)
                    float echo1 = Mathf.Exp(-Mathf.Pow((u - 0.22f) / 0.040f, 2f)) * 0.42f;
                    float echo2 = Mathf.Exp(-Mathf.Pow((u - 0.46f) / 0.048f, 2f)) * 0.26f;
                    float echo3 = Mathf.Exp(-Mathf.Pow((u - 0.72f) / 0.055f, 2f)) * 0.14f;
                    float echoBands = echo1 + echo2 + echo3;

                    float alpha = (mainFade * 0.52f * speedStriations + leadingEdge * 0.58f + echoBands) * bladeProfile;
                    alpha += tipEdgeGlow * mainFade * 0.52f;
                    alpha = Mathf.Clamp01(alpha);

                    float lum = Mathf.Clamp01(0.84f + leadingEdge * 0.22f + tipEdgeGlow * 0.20f);
                    byte cByte = (byte)Mathf.RoundToInt(lum * 255f);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * w + x] = new Color32(cByte, cByte, cByte, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private void RecordCurrentSample()
        {
            Transform tr = _trackedTransform != null ? _trackedTransform : transform;
            Vector3 baseW = tr.TransformPoint(_localBaseOffset);
            Vector3 tipW = tr.TransformPoint(_localTipOffset);

            if (_samples.Count > 0)
            {
                var prev = _samples[_samples.Count - 1];
                // Evita vértices degenerados quando a arma não se moveu, mas mantém suavidade em movimentos rápidos
                float tipDistSq = (tipW - prev.TipWorld).sqrMagnitude;
                if (tipDistSq < 0.00018f && (_clock - prev.SpawnTime) < 0.016f)
                    return;

                // Interpolação catmull/sub-amostragem automática em giros muito velozes (arcos super suaves!)
                if (tipDistSq > 0.065f)
                {
                    Vector3 midBase = Vector3.Lerp(prev.BaseWorld, baseW, 0.5f);
                    Vector3 midTip = Vector3.Lerp(prev.TipWorld, tipW, 0.5f);
                    // Empurra levemente para fora para preservar a curvatura do arco do golpe
                    Vector3 prevDir = (prev.TipWorld - prev.BaseWorld);
                    Vector3 currDir = (tipW - baseW);
                    float bladeLen = Mathf.Max(0.25f, (prevDir.magnitude + currDir.magnitude) * 0.5f);
                    Vector3 avgDir = (prevDir + currDir);
                    if (avgDir.sqrMagnitude > 0.0001f)
                        midTip = midBase + avgDir.normalized * bladeLen;

                    _samples.Add(new TrailSample
                    {
                        BaseWorld = midBase,
                        TipWorld = midTip,
                        SpawnTime = (_clock + prev.SpawnTime) * 0.5f
                    });
                }
            }

            _samples.Add(new TrailSample
            {
                BaseWorld = baseW,
                TipWorld = tipW,
                SpawnTime = _clock
            });

            while (_samples.Count > 44)
                _samples.RemoveAt(0);
        }

        public void StepSimulation(float dt)
        {
            if (dt <= 0f) return;
            _clock += dt;

            if (_isEmitting)
            {
                _emitRemainingSeconds -= dt;
                RecordCurrentSample();
                if (_emitRemainingSeconds <= 0f)
                {
                    _isEmitting = false;
                    _emitRemainingSeconds = 0f;
                }
            }

            // Expira amostras antigas além do tempo de eco
            while (_samples.Count > 0 && (_clock - _samples[0].SpawnTime) > _sampleLifetime)
                _samples.RemoveAt(0);

            if (_samples.Count >= 2)
            {
                RebuildRibbonMesh();
            }
            else if (_ribbonMesh != null && _ribbonMesh.vertexCount > 0)
            {
                _ribbonMesh.Clear();
            }
        }

        private void RebuildRibbonMesh()
        {
            if (_ribbonMesh == null) return;
            int n = _samples.Count;
            if (n < 2)
            {
                _ribbonMesh.Clear();
                return;
            }

            _verts.Clear();
            _uvs.Clear();
            _colors.Clear();
            _tris.Clear();

            if (_volumetricFlameMode)
            {
                AppendVolumetricFlameRibbonLayers(n);
            }
            else
            {
                // Modo padrão: faixa de eco da lâmina (2 faces dupla-face visíveis de qualquer ângulo!)
                for (int i = 0; i < n; i++)
                {
                    int idx = n - 1 - i; // 0 = borda atual da lâmina, n-1 = cauda
                    var s = _samples[idx];
                    float age01 = Mathf.Clamp01((_clock - s.SpawnTime) / Mathf.Max(0.05f, _sampleLifetime));
                    float u = i / (float)(n - 1);

                    float alpha = Mathf.Clamp01((1f - age01) * _activeTint.a * _intensity);
                    Color baseCol = new Color(_activeTint.r, _activeTint.g, _activeTint.b, alpha * 0.55f);
                    Color tipCol = new Color(_activeTint.r, _activeTint.g, _activeTint.b, alpha);

                    _verts.Add(s.BaseWorld);
                    _verts.Add(s.TipWorld);
                    _uvs.Add(new Vector2(u, 0f));
                    _uvs.Add(new Vector2(u, 1f));
                    _colors.Add(baseCol);
                    _colors.Add(tipCol);
                }

                AppendRibbonTriangles(startVertex: 0, sampleCount: n);
            }

            _ribbonMesh.Clear();
            _ribbonMesh.SetVertices(_verts);
            _ribbonMesh.SetUVs(0, _uvs);
            _ribbonMesh.SetColors(_colors);
            _ribbonMesh.SetTriangles(_tris, 0);
            _ribbonMesh.RecalculateBounds();
        }

        /// <summary>
        /// Constrói a malha volumétrica de 3 camadas sobrepostas da Onda Flamejante em Crescente (1 única draw call!):
        /// 1) Banda 0 — Cortina externa larga de fogo saturado (alcançando até <see cref="_flameReachMultiplier"/> × lâmina);
        /// 2) Banda 1 — Estrias radiais/diagonais luminosas de plasma varrendo da borda externa para dentro;
        /// 3) Banda 2 — Fio crescente branco-incandescente finíssimo na borda externa do corte!
        /// </summary>
        private void AppendVolumetricFlameRibbonLayers(int n)
        {
            // Camada 1: Cortina volumétrica profunda de chamas (cor Outer saturada -> sem lavar para branco!)
            AppendFlameStrip(n, tipScale: 1.04f, baseColor: _flameOuterColor, tipColor: _flameOuterColor,
                baseAlphaScale: 0.88f, tipAlphaScale: 0.98f, swellScale: 0.12f,
                bandVMin: VolumetricFlameVfxLibrary.AtlasCurtainVMin, bandVMax: VolumetricFlameVfxLibrary.AtlasCurtainVMax);
            // Camada 2: Estrias radiais/diagonais luminosas de plasma (cor Inner -> Core)
            AppendFlameStrip(n, tipScale: 1.01f, baseColor: _flameInnerColor, tipColor: Color.Lerp(_flameInnerColor, _flameCoreColor, 0.35f),
                baseAlphaScale: 0.82f, tipAlphaScale: 1.00f, swellScale: 0.08f,
                bandVMin: VolumetricFlameVfxLibrary.AtlasVeinsVMin, bandVMax: VolumetricFlameVfxLibrary.AtlasVeinsVMax);
            // Camada 3: Fio crescente branco-incandescente na borda externa (cor Core pura)
            AppendFlameStrip(n, tipScale: 1.00f, baseColor: _flameCoreColor, tipColor: _flameCoreColor,
                baseAlphaScale: 0.92f, tipAlphaScale: 1.00f, swellScale: 0.03f,
                bandVMin: VolumetricFlameVfxLibrary.AtlasRazorVMin, bandVMax: VolumetricFlameVfxLibrary.AtlasRazorVMax);
        }

        private void AppendFlameStrip(
            int n,
            float tipScale,
            Color baseColor,
            Color tipColor,
            float baseAlphaScale,
            float tipAlphaScale,
            float swellScale,
            float bandVMin,
            float bandVMax)
        {
            int startVertex = _verts.Count;
            for (int i = 0; i < n; i++)
            {
                int idx = n - 1 - i;
                var s = _samples[idx];
                float age01 = Mathf.Clamp01((_clock - s.SpawnTime) / Mathf.Max(0.05f, _sampleLifetime));
                float u = i / (float)(n - 1);

                Vector3 bladeVec = s.TipWorld - s.BaseWorld;
                float bladeLen = bladeVec.magnitude;
                Vector3 bladeDir = bladeLen > 0.0001f ? (bladeVec / bladeLen) : Vector3.up;

                // Onda orgânica que infla no meio do arco e se afina em ponta na cauda (silhueta da referência!)
                float arcBell = Mathf.Sin(Mathf.Clamp01(u * 0.92f + 0.04f) * Mathf.PI);
                float flameRipple = 1f + swellScale * _flameTurbulence * Mathf.Sin(u * 15f - _clock * 24f) * (0.35f + 0.65f * u);
                float effectiveReach = Mathf.Max(0.35f, bladeLen * _flameReachMultiplier * tipScale * (0.88f + 0.20f * arcBell) * flameRipple);

                Vector3 extTip = s.BaseWorld + bladeDir * effectiveReach;

                float lifeFade = Mathf.Pow(1f - age01, 0.85f);
                float alphaBase = Mathf.Clamp01(lifeFade * baseColor.a * baseAlphaScale * Mathf.Min(1.25f, _intensity));
                float alphaTip = Mathf.Clamp01(lifeFade * tipColor.a * tipAlphaScale * Mathf.Min(1.35f, _intensity));

                _verts.Add(s.BaseWorld);
                _verts.Add(extTip);
                _uvs.Add(new Vector2(u, bandVMin));
                _uvs.Add(new Vector2(u, bandVMax));
                _colors.Add(new Color(baseColor.r, baseColor.g, baseColor.b, alphaBase));
                _colors.Add(new Color(tipColor.r, tipColor.g, tipColor.b, alphaTip));
            }

            AppendRibbonTriangles(startVertex, n);
        }

        private void AppendRibbonTriangles(int startVertex, int sampleCount)
        {
            for (int i = 0; i < sampleCount - 1; i++)
            {
                int v0 = startVertex + i * 2;
                int v1 = v0 + 1;
                int v2 = v0 + 2;
                int v3 = v0 + 3;

                // Frente
                _tris.Add(v0); _tris.Add(v1); _tris.Add(v2);
                _tris.Add(v2); _tris.Add(v1); _tris.Add(v3);
                // Verso (visível dos dois lados da câmera isométrica/360°!)
                _tris.Add(v0); _tris.Add(v2); _tris.Add(v1);
                _tris.Add(v2); _tris.Add(v3); _tris.Add(v1);
            }
        }

        private void LateUpdate()
        {
            if (!_isEmitting && _samples.Count == 0) return;
            StepSimulation(Time.deltaTime);
        }

        private void OnDisable()
        {
            if (_meshObject != null) _meshObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_ribbonMesh != null)
            {
                if (Application.isPlaying) Destroy(_ribbonMesh);
                else DestroyImmediate(_ribbonMesh);
            }
            if (_ribbonMaterial != null)
            {
                if (Application.isPlaying) Destroy(_ribbonMaterial);
                else DestroyImmediate(_ribbonMaterial);
            }
            if (_volumetricFlameMaterial != null)
            {
                if (Application.isPlaying) Destroy(_volumetricFlameMaterial);
                else DestroyImmediate(_volumetricFlameMaterial);
            }
            if (_meshObject != null)
            {
                if (Application.isPlaying) Destroy(_meshObject);
                else DestroyImmediate(_meshObject);
            }
        }
    }
}
