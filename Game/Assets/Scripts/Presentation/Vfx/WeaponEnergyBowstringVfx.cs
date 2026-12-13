using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// VFX procedural AAA de Corda de Energia Cósmica para Arcos 3D sem corda física na malha
    /// (ex.: <c>w2r_t1_arco_composto</c> e <c>w2r_t5_arco_nebula_eterna</c>).
    /// - Detecta automaticamente os pontos exatos das pontas superior e inferior das hastes do arco
    ///   (em espaço local da malha importada no Unity, imune a qualquer variação de escala/eixo).
    /// - Renderiza corda dupla aditiva (núcleo incandescente + aura de plasma) + 3 nós luminosos
    ///   (ponta superior, ponta inferior e ponto de encaixe da flecha).
    /// - Reage dinamicamente ao disparo (<see cref="TriggerDrawAndRelease"/>) puxando a corda para trás
    ///   e vibrando em onda harmônica amortecida com zero alocação de GC por frame.
    /// </summary>
    public sealed class WeaponEnergyBowstringVfx : MonoBehaviour
    {
        private const int SegmentCount = 13;

        private Transform _bowRoot;
        private Vector3 _upperTipLocal = new Vector3(0.22f, 0.66f, 0f);
        private Vector3 _lowerTipLocal = new Vector3(0.22f, -0.66f, 0f);
        private Vector3 _pullDirectionLocal = new Vector3(1f, 0f, 0f);

        private LineRenderer _coreLine;
        private LineRenderer _auraLine;
        private Transform _upperAnchorNode;
        private Transform _lowerAnchorNode;
        private Transform _nockGlowNode;
        private Material _coreMaterial;
        private Material _auraMaterial;
        private Material _nodeMaterial;

        private readonly Vector3[] _pointsBuffer = new Vector3[SegmentCount];
        private Color _coreColor = new Color(0.95f, 1.00f, 0.98f, 1f);
        private Color _auraColor = new Color(0.18f, 0.96f, 0.82f, 0.85f);

        private float _clock;
        private float _drawAmount;       // 0..1 puxada durante disparo
        private float _pluckAmplitude;   // vibração residual após soltar a flecha
        private float _drawPulseTimer;

        private static Texture2D _sharedGlowTex;
        private static Mesh _sharedSphereMesh;

        public bool IsConfigured => _coreLine != null && _auraLine != null;
        public Vector3 UpperTipLocal => _upperTipLocal;
        public Vector3 LowerTipLocal => _lowerTipLocal;

        public static bool IsBowWeaponPath(string resourcePath)
        {
            if (string.IsNullOrWhiteSpace(resourcePath)) return false;
            string low = resourcePath.ToLowerInvariant();
            return low.Contains("arco") || low.Contains("bow");
        }

        public void ConfigureForBow(Transform bowRoot, string weaponResourcePath)
        {
            _bowRoot = bowRoot != null ? bowRoot : transform;
            ResolvePalette(weaponResourcePath, out _coreColor, out _auraColor);
            DetectBowLimbTips(_bowRoot, out _upperTipLocal, out _lowerTipLocal, out _pullDirectionLocal);
            BuildVisualHierarchy();
            UpdateStringGeometry(0f, 0f);
        }

        /// <summary>
        /// Puxa e solta a corda de energia ao disparar uma flecha, gerando recuo + vibração harmônica luminosa.
        /// </summary>
        public void TriggerDrawAndRelease(float intensity = 1.0f)
        {
            _drawPulseTimer = 0.24f;
            _pluckAmplitude = Mathf.Clamp(0.065f * intensity, 0.03f, 0.11f);
        }

        private static void ResolvePalette(string resourcePath, out Color core, out Color aura)
        {
            string low = (resourcePath ?? string.Empty).ToLowerInvariant();
            if (low.Contains("nebula") || low.Contains("eterna") || low.Contains("t5"))
            {
                // Arco da Nebulosa Eterna: núcleo branco-lilás + aura nebulosa violeta-rosê
                core = new Color(1.00f, 0.94f, 1.00f, 1.00f);
                aura = new Color(0.76f, 0.34f, 1.00f, 0.92f);
                return;
            }

            // Arco Composto Estelar (Jade & Ouro): núcleo branco-menta + aura turquesa-esmeralda
            core = new Color(0.92f, 1.00f, 0.96f, 1.00f);
            aura = new Color(0.16f, 0.96f, 0.78f, 0.90f);
        }

        private static void DetectBowLimbTips(
            Transform bowRoot,
            out Vector3 upperTip,
            out Vector3 lowerTip,
            out Vector3 pullDir)
        {
            upperTip = new Vector3(0.22f, 0.66f, 0f);
            lowerTip = new Vector3(0.22f, -0.66f, 0f);
            pullDir = Vector3.right;

            if (bowRoot == null) return;

            var filters = bowRoot.GetComponentsInChildren<MeshFilter>(true);
            Matrix4x4 invRoot = bowRoot.worldToLocalMatrix;

            float minY = float.MaxValue, maxY = float.MinValue;
            float minX = float.MaxValue, maxX = float.MinValue;
            bool hasReadable = false;

            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                var m = mf.sharedMesh;
                Matrix4x4 toRoot = invRoot * mf.transform.localToWorldMatrix;

                var b = m.bounds;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 p = toRoot.MultiplyPoint3x4(new Vector3(b.center.x + sx * b.extents.x, b.center.y + sy * b.extents.y, b.center.z + sz * b.extents.z));
                    if (p.y < minY) minY = p.y;
                    if (p.y > maxY) maxY = p.y;
                    if (p.x < minX) minX = p.x;
                    if (p.x > maxX) maxX = p.x;
                }

                if (m.isReadable && m.vertexCount > 0)
                    hasReadable = true;
            }

            float spanY = maxY - minY;
            if (spanY < 0.2f) return;

            // O centro do punho está em (0, 0, 0). O lado da corda é o lado de X onde as pontas se curvam
            // para mais longe do punho (maior distância |x| das extremidades!).
            float stringSideSign = Mathf.Abs(maxX) >= Mathf.Abs(minX) ? 1f : -1f;

            if (hasReadable)
            {
                float topCut = maxY - spanY * 0.06f;
                float botCut = minY + spanY * 0.06f;
                bool foundTop = false, foundBot = false;
                float bestTopScore = float.NegativeInfinity;
                float bestBotScore = float.NegativeInfinity;
                Vector3 bestTop = upperTip;
                Vector3 bestBot = lowerTip;

                for (int i = 0; i < filters.Length; i++)
                {
                    var mf = filters[i];
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    var verts = mf.sharedMesh.vertices;
                    Matrix4x4 toRoot = invRoot * mf.transform.localToWorldMatrix;
                    for (int v = 0; v < verts.Length; v++)
                    {
                        Vector3 p = toRoot.MultiplyPoint3x4(verts[v]);
                        if (p.y >= topCut)
                        {
                            float score = p.x * stringSideSign + (p.y - topCut) * 0.35f;
                            if (score > bestTopScore)
                            {
                                bestTopScore = score;
                                bestTop = p;
                                foundTop = true;
                            }
                        }
                        else if (p.y <= botCut)
                        {
                            float score = p.x * stringSideSign + (botCut - p.y) * 0.35f;
                            if (score > bestBotScore)
                            {
                                bestBotScore = score;
                                bestBot = p;
                                foundBot = true;
                            }
                        }
                    }
                }

                if (foundTop && foundBot)
                {
                    // Leve recuo de 2.5% para encaixar a corda exatamente dentro da ranhura da ponta das hastes
                    Vector3 center = (bestTop + bestBot) * 0.5f;
                    upperTip = Vector3.Lerp(bestTop, center, 0.025f);
                    lowerTip = Vector3.Lerp(bestBot, center, 0.025f);
                    pullDir = new Vector3(stringSideSign, 0f, 0f);
                    return;
                }
            }

            // Fallback preciso via bounds
            float tipX = stringSideSign > 0f ? (maxX * 0.82f) : (minX * 0.82f);
            upperTip = new Vector3(tipX, maxY - spanY * 0.045f, 0f);
            lowerTip = new Vector3(tipX, minY + spanY * 0.045f, 0f);
            pullDir = new Vector3(stringSideSign, 0f, 0f);
        }

        private void BuildVisualHierarchy()
        {
            CleanupVisuals();

            var root = new GameObject("CosmicEnergyBowstringVfx");
            root.transform.SetParent(_bowRoot, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("Universal Render Pipeline/Unlit");

            Texture2D glowTex = GetSharedGlowTexture();

            _coreMaterial = CreateAdditiveMaterial(shader, glowTex, _coreColor, intensity: 2.6f);
            _auraMaterial = CreateAdditiveMaterial(shader, glowTex, _auraColor, intensity: 1.8f);
            _nodeMaterial = CreateAdditiveMaterial(shader, glowTex, Color.Lerp(_auraColor, Color.white, 0.45f), intensity: 2.2f);

            _coreLine = CreateLine(root.transform, "Bowstring_Core", _coreMaterial, 0.0095f, _coreColor, _coreColor);
            _auraLine = CreateLine(root.transform, "Bowstring_Aura", _auraMaterial, 0.032f,
                new Color(_auraColor.r, _auraColor.g, _auraColor.b, 0.62f),
                new Color(_auraColor.r, _auraColor.g, _auraColor.b, 0.62f));

            _upperAnchorNode = CreateEnergyNode(root.transform, "TipNode_Upper", _upperTipLocal, 0.032f);
            _lowerAnchorNode = CreateEnergyNode(root.transform, "TipNode_Lower", _lowerTipLocal, 0.032f);
            _nockGlowNode = CreateEnergyNode(root.transform, "NockEnergyNode", (_upperTipLocal + _lowerTipLocal) * 0.5f, 0.042f);
        }

        private LineRenderer CreateLine(Transform parent, string objName, Material mat, float width, Color startCol, Color endCol)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = SegmentCount;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.numCapVertices = 3;
            lr.numCornerVertices = 2;
            lr.alignment = LineAlignment.View;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sharedMaterial = mat;
            lr.startColor = startCol;
            lr.endColor = endCol;
            return lr;
        }

        private Transform CreateEnergyNode(Transform parent, string objName, Vector3 localPos, float scale)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * scale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetSharedSphereMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _nodeMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        private void Update()
        {
            if (_coreLine == null || _auraLine == null) return;
            float dt = Time.deltaTime;
            _clock += dt;

            // Pulso de puxada (draw) + soltura com vibração harmônica amortecida
            if (_drawPulseTimer > 0f)
            {
                _drawPulseTimer = Mathf.Max(0f, _drawPulseTimer - dt);
                float p = _drawPulseTimer / 0.24f;
                // Primeira metade puxa para trás; segunda metade solta bruscamente
                _drawAmount = p > 0.45f ? Mathf.InverseLerp(1f, 0.45f, p) : Mathf.InverseLerp(0f, 0.45f, p) * 0.25f;
            }
            else
            {
                _drawAmount = Mathf.MoveTowards(_drawAmount, 0f, dt * 6f);
            }

            if (_pluckAmplitude > 0.0005f)
                _pluckAmplitude = Mathf.Lerp(_pluckAmplitude, 0f, dt * 6.5f);
            else
                _pluckAmplitude = 0f;

            float idleShimmer = 0.0045f * Mathf.Sin(_clock * 14f);
            float pluckWave = _pluckAmplitude * Mathf.Sin(_clock * 54f);
            float pullMeters = _drawAmount * 0.22f;

            UpdateStringGeometry(pullMeters, idleShimmer + pluckWave);

            // Respiração sutil dos nós de energia e largura da aura
            float breath = 0.88f + 0.16f * Mathf.Sin(_clock * 4.5f) + _drawAmount * 0.45f;
            _auraLine.widthMultiplier = 0.032f * breath;
            _coreLine.widthMultiplier = 0.0095f * (0.94f + 0.12f * Mathf.Sin(_clock * 9f) + _drawAmount * 0.35f);

            if (_nockGlowNode != null)
            {
                float nockScale = 0.036f * (0.85f + 0.25f * Mathf.Sin(_clock * 6f) + _drawAmount * 0.95f);
                _nockGlowNode.localScale = Vector3.one * nockScale;
            }
        }

        private void UpdateStringGeometry(float pullMeters, float vibrationMeters)
        {
            for (int i = 0; i < SegmentCount; i++)
            {
                float t = i / (float)(SegmentCount - 1);
                Vector3 p = Vector3.Lerp(_lowerTipLocal, _upperTipLocal, t);

                // Envelope triangular para puxada da flecha (pico exato no meio t=0.5) + senoidal para vibração
                float tent = 1f - Mathf.Abs(t * 2f - 1f);
                float env = Mathf.Sin(t * Mathf.PI);
                float flutter = Mathf.Sin(t * Mathf.PI * 3f + _clock * 18f) * 0.0025f * env;

                p += _pullDirectionLocal * (pullMeters * tent + vibrationMeters * env + flutter);
                _pointsBuffer[i] = p;
            }

            _coreLine.SetPositions(_pointsBuffer);
            _auraLine.SetPositions(_pointsBuffer);

            if (_nockGlowNode != null)
                _nockGlowNode.localPosition = _pointsBuffer[SegmentCount / 2];
        }

        private static Material CreateAdditiveMaterial(Shader shader, Texture2D tex, Color color, float intensity)
        {
            var mat = new Material(shader);
            mat.name = "CosmicBowstringEnergy_Mat";
            Color hdr = new Color(color.r * intensity, color.g * intensity, color.b * intensity, color.a);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdr);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdr);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.renderQueue = (int)RenderQueue.Transparent + 10;
            return mat;
        }

        private static Texture2D GetSharedGlowTexture()
        {
            if (_sharedGlowTex != null) return _sharedGlowTex;
            const int sz = 32;
            _sharedGlowTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float ny = (y / (float)(sz - 1)) * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Abs(ny));
                a = a * a;
                _sharedGlowTex.SetPixel(x, y, new Color(a, a, a, a));
            }
            _sharedGlowTex.Apply(false, false);
            return _sharedGlowTex;
        }

        private static Mesh GetSharedSphereMesh()
        {
            if (_sharedSphereMesh != null) return _sharedSphereMesh;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _sharedSphereMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            SafeDestroy(tmp);
            return _sharedSphereMesh;
        }

        private void CleanupVisuals()
        {
            if (_bowRoot != null)
            {
                var existing = _bowRoot.Find("CosmicEnergyBowstringVfx");
                if (existing != null) SafeDestroy(existing.gameObject);
            }
            if (_coreMaterial != null) { SafeDestroy(_coreMaterial); _coreMaterial = null; }
            if (_auraMaterial != null) { SafeDestroy(_auraMaterial); _auraMaterial = null; }
            if (_nodeMaterial != null) { SafeDestroy(_nodeMaterial); _nodeMaterial = null; }
            _coreLine = null;
            _auraLine = null;
        }

        private void OnDestroy()
        {
            CleanupVisuals();
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }

    /// <summary>
    /// Animação leve de levitação e rotação arcana para relíquias flutuantes de 1 mão
    /// (Orbe Flutuante Safira e Grimório da Singularidade) acopladas acima da palma do personagem.
    /// </summary>
    public sealed class WeaponRelicHoverAnimator : MonoBehaviour
    {
        private Vector3 _baseLocalPosition;
        private float _bobAmplitude = 0.025f;
        private float _spinDegPerSec = 30f;
        private bool _spinAroundY = true;
        private float _clock;
        private bool _configured;

        public void Configure(Vector3 baseLocalPos, float bobAmplitude, float spinDegPerSec, bool spinAroundY)
        {
            _baseLocalPosition = baseLocalPos;
            _bobAmplitude = Mathf.Max(0f, bobAmplitude);
            _spinDegPerSec = spinDegPerSec;
            _spinAroundY = spinAroundY;
            _configured = true;
        }

        private void Update()
        {
            if (!_configured) return;
            float dt = Time.deltaTime;
            _clock += dt;

            float bob = Mathf.Sin(_clock * 2.8f) * _bobAmplitude;
            transform.localPosition = _baseLocalPosition + new Vector3(0f, bob, 0f);

            if (_spinAroundY)
                transform.Rotate(0f, _spinDegPerSec * dt, 0f, Space.Self);
            else
                transform.Rotate(0f, Mathf.Sin(_clock * 1.4f) * _spinDegPerSec * dt, 0f, Space.Self);
        }
    }
}
