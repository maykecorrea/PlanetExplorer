using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    public enum WorldLootKind
    {
        Item = 0,
        SobCoins = 1
    }

    /// <summary>
    /// Drop físico 3D no chão (item 3D real/mock OU pilha dinâmica de moedas SOB 3D).
    /// - Implementa <see cref="IWorldInteractable"/> com malha e materiais URP válidos (100% compatível com <see cref="InteractableVisualGuard"/>).
    /// - Sai do monstro em parábola com quique elástico no chão (moedas SOB caem em ondas progressivas de baixo para cima formando a pilha/morro!), feixe de raridade/ouro e anel luminoso.
    /// - Usa <see cref="SphereCollider"/> com <c>isTrigger = true</c> para permitir clique direto sem bloquear o movimento do herói.
    /// </summary>
    public sealed class WorldLootDrop3D : MonoBehaviour, IWorldInteractable
    {
        public float VisualSearchRadiusMeters => 0.85f;

        public WorldLootKind Kind { get; private set; }
        public string DropUid { get; private set; }
        public int SobAmount { get; private set; }
        public SobCoinPilePlan PilePlan { get; private set; }
        public bool UsedRealSobCoinAsset { get; private set; }

        public string ItemId { get; private set; }
        public int Quantity { get; private set; } = 1;
        public EquipmentRarityTier RarityTier { get; private set; } = EquipmentRarityTier.Normal;
        public string DisplayName { get; private set; } = string.Empty;
        public bool UsedProceduralMock { get; private set; }

        public bool IsCollected { get; private set; }
        public bool IsCollectingFlight { get; private set; }
        public bool HasLanded { get; private set; }
        public float AgeSinceLanded { get; private set; }
        public float TotalAge { get; private set; }
        public float MaxLifetimeSeconds { get; set; } = WorldLootDropRules.DefaultDropLifetimeSeconds;

        public bool CanCollect => !IsCollected && !IsCollectingFlight;
        public bool CanAutoMagnetCollect =>
            CanCollect
            && Kind == WorldLootKind.SobCoins
            && HasLanded
            && AgeSinceLanded >= WorldLootDropRules.SobAutoMagnetSettleDelaySeconds;

        public const string SobAuraShaderResourcePath = "Shaders/VFX/VFX_SobCoinRadiantAura";
        public const string SobAuraShaderName = "PlanetDiscover/VFX/SobCoinRadiantAura";
        public const float SobAuraGroundIntensityMin = 0.18f;
        public const float SobAuraGroundIntensityMax = 0.34f;
        public const float SobAuraInnerIntensityMin = 0.14f;
        public const float SobAuraInnerIntensityMax = 0.28f;
        public const float SobAuraOuterIntensityMin = 0.08f;
        public const float SobAuraOuterIntensityMax = 0.18f;
        public const float SobAuraSparkIntensityMin = 0.28f;
        public const float SobAuraSparkIntensityMax = 0.48f;
        public const float SobAuraInnerHeightMin = 0.34f;
        public const float SobAuraInnerHeightMax = 0.78f;
        public const float SobAuraLightIntensityMin = 0.16f;
        public const float SobAuraLightIntensityMax = 0.48f;
        public const float SobAuraLightRangeMin = 0.95f;
        public const float SobAuraLightRangeMax = 2.00f;

        public Transform VisualPivot { get; private set; }
        public GameObject ModelRoot { get; private set; }
        public float PromptAnchorHeight { get; private set; } = 1.05f;
        public bool HasSobRadiantAura => Kind == WorldLootKind.SobCoins && _ringGo != null && _beamGo != null && _outerAuraGo != null && _auraSparkles != null;
        public bool HasItemRadiantGlow => Kind == WorldLootKind.Item && _ringGo != null && _beamGo != null && _outerAuraGo != null && _auraSparkles != null && _glowLight != null;

        private Vector3 _tossStartPos;
        private Vector3 _landPos;
        private float _tossDuration = 0.48f;
        private float _tossArcPeak = 1.30f;
        private float _tossElapsed;

        private List<Transform> _sobWaveTransforms;
        private List<Mesh> _ownedRuntimeMeshes;
        private const float SobWaveStaggerSeconds = 0.048f;

        private Transform _collectTarget;
        private Vector3 _collectStartPos;
        private float _collectElapsed;
        private const float CollectFlightDuration = 0.18f;

        private GameObject _beamGo;
        private GameObject _ringGo;
        private GameObject _outerAuraGo;
        private ParticleSystem _auraSparkles;
        private Light _glowLight;
        private float _phase;
        private float _sobGroundHaloDiameter = 0.65f;
        private float _sobAuraFade = 1f;
        private float _sobLightBaseIntensity = 0.9f;
        private float _itemGroundHaloDiameter;
        private float _itemInnerVeilRadius;
        private float _itemInnerVeilHeight;
        private float _itemOuterVeilRadius;
        private float _itemOuterVeilHeight;
        private float _itemLightBaseIntensity;
        private Color _accentColor = Color.white;
        private Material _ownedBeamMat;
        private Material _ownedRingMat;
        private Material _ownedOuterAuraMat;
        private Material _ownedSparkMat;

        private static Shader _cachedSobAuraShader;
        private static Mesh _sharedGroundQuadMesh;
        private static Mesh _sharedAuraVeilMesh;
        private static readonly int PropLayerKind = Shader.PropertyToID("_LayerKind");
        private static readonly int PropIntensity = Shader.PropertyToID("_Intensity");
        private static readonly int PropFade = Shader.PropertyToID("_Fade");
        private static readonly int PropWhiteBias = Shader.PropertyToID("_WhiteBias");
        private static readonly int PropFlowSpeed = Shader.PropertyToID("_FlowSpeed");
        private static readonly int PropTwist = Shader.PropertyToID("_Twist");
        private static readonly int PropEdgeSoftPower = Shader.PropertyToID("_EdgeSoftPower");
        private static readonly int PropPhase = Shader.PropertyToID("_Phase");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropGoldColor = Shader.PropertyToID("_GoldColor");
        private static readonly int PropRimColor = Shader.PropertyToID("_RimColor");

        private static int _uidCounter;

        public void ConfigureAsSobPile(
            int sobAmount,
            Vector3 tossStartPos,
            Vector3 landPos,
            float arcPeakHeight,
            float travelSeconds,
            int seed)
        {
            Kind = WorldLootKind.SobCoins;
            DropUid = $"sob_{++_uidCounter}";
            SobAmount = Mathf.Max(1, sobAmount);
            DisplayName = $"{SobAmount:N0} SOB";
            RarityTier = SobAmount >= 1500
                ? EquipmentRarityTier.Legendary
                : (SobAmount >= 750 ? EquipmentRarityTier.Epic : (SobAmount >= 250 ? EquipmentRarityTier.Rare : EquipmentRarityTier.Normal));

            PilePlan = WorldLootDropRules.BuildSobCoinPilePlan(SobAmount, seed);
            _accentColor = new Color(1.00f, 0.84f, 0.28f, 1f);
            _phase = (seed & 0xFF) * 0.04f;

            SetupCommonTransforms(tossStartPos, landPos, arcPeakHeight, travelSeconds);

            ModelRoot = Item3DMockFactory.BuildSobCoinPileVisual(
                PilePlan,
                VisualPivot,
                out bool usedReal,
                out _sobWaveTransforms,
                out _ownedRuntimeMeshes);
            UsedRealSobCoinAsset = usedReal;
            UsedProceduralMock = !usedReal;

            // Em PlayMode, mantém o container raiz ancorado no ponto de pouso para que cada onda caia do monstro e empilhe no chão
            if (Application.isPlaying && _sobWaveTransforms != null && _sobWaveTransforms.Count > 1)
            {
                transform.position = _landPos;
                Vector3 localStart = _tossStartPos - _landPos;
                for (int w = 0; w < _sobWaveTransforms.Count; w++)
                {
                    if (_sobWaveTransforms[w] != null)
                        _sobWaveTransforms[w].localPosition = localStart;
                }
            }

            float footprint = PilePlan != null ? PilePlan.FootprintRadiusMeters : 0.18f;
            float pileHeight = PilePlan != null ? PilePlan.PileHeightMeters : 0.06f;
            PromptAnchorHeight = Mathf.Clamp(pileHeight + 0.72f, 0.85f, 1.55f);

            BuildSobWhiteGoldAuraVfx(footprint, pileHeight, PilePlan?.BeamIntensity ?? 0.5f);
            EnsureTriggerCollider(Mathf.Max(0.52f, footprint + 0.26f), Mathf.Max(0.24f, pileHeight * 0.65f));
        }

        public void ConfigureAsItem(
            string itemId,
            int quantity,
            EquipmentRarityTier rarityOverride,
            Vector3 tossStartPos,
            Vector3 landPos,
            float arcPeakHeight,
            float travelSeconds,
            int seed)
        {
            Kind = WorldLootKind.Item;
            DropUid = $"item_{++_uidCounter}";
            ItemId = itemId ?? string.Empty;
            Quantity = Mathf.Max(1, quantity);

            ItemDefinition def = ItemCatalog.Get(ItemId);
            DisplayName = def != null && !string.IsNullOrWhiteSpace(def.Name) ? def.Name : ItemId;
            RarityTier = rarityOverride != 0
                ? rarityOverride
                : (def != null ? def.RarityTier : EquipmentRarityTier.Normal);
            _accentColor = ResolveRarityColor(RarityTier, def);
            _phase = (seed & 0xFF) * 0.05f;

            SetupCommonTransforms(tossStartPos, landPos, arcPeakHeight, travelSeconds);

            ModelRoot = Item3DModelResolver.InstantiateItemVisual(def, ItemId, VisualPivot, out ResolvedItem3DModel resolved);
            UsedProceduralMock = resolved.IsProceduralMock;

            if (!resolved.IsProceduralMock && !string.IsNullOrEmpty(resolved.AssetKey))
            {
                bool boundPbr = PlanetDiscover.Presentation.Characters.EquipmentPbrMaterialBinder
                    .ApplyExternalPbrOrPreserveNative(ModelRoot, resolved.ResourcePath ?? resolved.AssetKey);
                if (!boundPbr)
                    AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(ModelRoot, resolved.AssetKey);
            }

            float targetExtent = ResolveWorldExtentForItem(def, resolved.MockShape);
            NormalizeItemVisualOnGround(ModelRoot, targetExtent, hoverClearanceY: 0.14f);

            PromptAnchorHeight = Mathf.Clamp(targetExtent + 0.58f, 0.90f, 1.45f);

            ItemDropGlowProfile glowProfile = ItemDropGlowRules.ResolveForItem(RarityTier, def);
            BuildItemRadiantGlowVfx(_accentColor, targetExtent, glowProfile);
            EnsureTriggerCollider(Mathf.Max(0.58f, targetExtent * 0.72f), 0.38f);
        }

        /// <summary>
        /// Cor da raridade para o prompt [F] de pegar item (borda, glow, anel do [F], nome).
        /// Moedas SOB não têm tier: null mantém o dourado padrão do prompt. Comum = branco.
        /// </summary>
        public Color? PromptAccentColor => Kind == WorldLootKind.SobCoins ? (Color?)null : ResolvePromptAccent(RarityTier);

        public static Color ResolvePromptAccent(EquipmentRarityTier tier)
        {
            return tier == EquipmentRarityTier.Normal ? new Color(0.96f, 0.97f, 1.00f, 1f) : ResolveRarityColor(tier);
        }

        public string BuildPromptText(GameLanguage lang)
        {
            return WorldLootDropRules.FormatPickupPrompt(
                Kind == WorldLootKind.SobCoins,
                SobAmount,
                DisplayName,
                Quantity,
                lang);
        }

        public Vector3 GetPromptAnchorWorldPosition()
        {
            return transform.position + Vector3.up * PromptAnchorHeight;
        }

        /// <summary>Marca o drop como coletado e inicia voo magnético rápido até o herói.</summary>
        public void BeginCollectFlight(Transform collectorTransform)
        {
            if (IsCollected || IsCollectingFlight) return;
            IsCollected = true;
            IsCollectingFlight = true;
            _collectTarget = collectorTransform;
            _collectStartPos = transform.position;
            _collectElapsed = 0f;

            var col = GetComponent<Collider>();
            if (col != null) col.enabled = false;
            if (_beamGo != null) _beamGo.SetActive(false);
            if (_ringGo != null) _ringGo.SetActive(false);
            if (_outerAuraGo != null) _outerAuraGo.SetActive(false);
            if (_glowLight != null) _glowLight.enabled = false;
            if (_auraSparkles != null)
            {
                _auraSparkles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                _auraSparkles.gameObject.SetActive(false);
            }

            if (!Application.isPlaying || collectorTransform == null)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
            }
        }

        /// <summary>Avança instantaneamente até o estado pousado (útil em testes EditMode ou snapshots).</summary>
        public void ForceSettleImmediate()
        {
            _tossElapsed = _tossDuration;
            HasLanded = true;
            transform.position = _landPos;
            if (VisualPivot != null) VisualPivot.localPosition = Vector3.zero;
            if (_sobWaveTransforms != null)
            {
                for (int w = 0; w < _sobWaveTransforms.Count; w++)
                {
                    if (_sobWaveTransforms[w] == null) continue;
                    _sobWaveTransforms[w].localPosition = Vector3.zero;
                    _sobWaveTransforms[w].localRotation = Quaternion.identity;
                }
            }
            if (Kind == WorldLootKind.SobCoins)
                ApplySobAuraFade(1f);
        }

        private void SetupCommonTransforms(Vector3 tossStartPos, Vector3 landPos, float arcPeakHeight, float travelSeconds)
        {
            _tossStartPos = tossStartPos;
            _landPos = landPos;
            _tossArcPeak = Mathf.Clamp(arcPeakHeight, 0.45f, 2.40f);
            _tossDuration = Mathf.Clamp(travelSeconds, 0.25f, 0.90f);
            _tossElapsed = 0f;
            HasLanded = !Application.isPlaying;
            AgeSinceLanded = 0f;
            TotalAge = 0f;

            transform.position = Application.isPlaying ? tossStartPos : landPos;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            var pivotGo = new GameObject("LootVisualPivot");
            pivotGo.transform.SetParent(transform, false);
            pivotGo.transform.localPosition = Vector3.zero;
            pivotGo.transform.localRotation = Quaternion.identity;
            VisualPivot = pivotGo.transform;
        }

        private void EnsureTriggerCollider(float radius, float centerY)
        {
            var col = GetComponent<SphereCollider>();
            if (col == null) col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = radius;
            col.center = new Vector3(0f, centerY, 0f);
        }

        internal static Shader ResolveSobAuraShader()
        {
            if (_cachedSobAuraShader != null) return _cachedSobAuraShader;
            _cachedSobAuraShader = Resources.Load<Shader>(SobAuraShaderResourcePath)
                ?? Shader.Find(SobAuraShaderName)
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            return _cachedSobAuraShader;
        }

        internal static Mesh GetSharedGroundQuadMesh()
        {
            if (_sharedGroundQuadMesh != null) return _sharedGroundQuadMesh;
            var m = new Mesh { name = "PD_SobAuraGroundQuad", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3(-0.5f, 0f,  0.5f)
            };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            _sharedGroundQuadMesh = m;
            return _sharedGroundQuadMesh;
        }

        /// <summary>
        /// Malha procedural sem emenda (cilindro aberto organicamente afunilado sem tampas) para véus de aura ascendente.
        /// Alocada uma única vez e compartilhada por todas as pilhas de moedas SOB (zero GC / zero vazamento).
        /// </summary>
        internal static Mesh GetSharedAuraVeilMesh()
        {
            if (_sharedAuraVeilMesh != null) return _sharedAuraVeilMesh;

            const int segs = 28;
            const int rings = 8;
            int vertCount = (segs + 1) * (rings + 1);
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[segs * rings * 6];

            int vi = 0;
            for (int r = 0; r <= rings; r++)
            {
                float v = (float)r / rings;
                // Perfil orgânico de chama/aura: nasce abraçando as moedas, expande suavemente e afina ao subir
                float swell = Mathf.Sin(Mathf.Clamp01(v * 1.15f) * Mathf.PI) * 0.14f;
                float radius = Mathf.Lerp(0.46f, 0.24f, v * v) + swell;

                for (int s = 0; s <= segs; s++)
                {
                    float u = (float)s / segs;
                    float ang = u * Mathf.PI * 2f;
                    float ca = Mathf.Cos(ang);
                    float sa = Mathf.Sin(ang);
                    verts[vi] = new Vector3(ca * radius, v, sa * radius);
                    norms[vi] = new Vector3(ca, 0.14f, sa).normalized;
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }

            int ti = 0;
            int stride = segs + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int a = r * stride + s;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    tris[ti++] = a;
                    tris[ti++] = c;
                    tris[ti++] = b;
                    tris[ti++] = b;
                    tris[ti++] = c;
                    tris[ti++] = d;
                }
            }

            var m = new Mesh { name = "PD_SobAuraVeilMesh", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            _sharedAuraVeilMesh = m;
            return _sharedAuraVeilMesh;
        }

        private Material CreateSobAuraMaterial(
            Shader shader,
            string matName,
            float layerKind,
            float intensity,
            float whiteBias,
            float flowSpeed,
            float twist,
            float edgeSoftPower)
        {
            if (shader != null && string.Equals(shader.name, SobAuraShaderName, StringComparison.Ordinal))
            {
                var mat = new Material(shader) { name = matName, hideFlags = HideFlags.HideAndDontSave };
                mat.SetColor(PropCoreColor, new Color(0.95f, 0.88f, 0.68f, 1f));
                mat.SetColor(PropGoldColor, new Color(0.92f, 0.64f, 0.16f, 1f));
                mat.SetColor(PropRimColor, new Color(0.84f, 0.70f, 0.36f, 1f));
                mat.SetFloat(PropLayerKind, layerKind);
                mat.SetFloat(PropIntensity, intensity);
                mat.SetFloat(PropFade, _sobAuraFade);
                mat.SetFloat(PropWhiteBias, whiteBias);
                mat.SetFloat(PropFlowSpeed, flowSpeed);
                mat.SetFloat(PropTwist, twist);
                mat.SetFloat(PropEdgeSoftPower, edgeSoftPower);
                mat.SetFloat(PropPhase, _phase);
                return mat;
            }

            Color fallbackCol = Color.Lerp(new Color(1.00f, 0.80f, 0.24f, 0.34f), new Color(1.00f, 0.98f, 0.90f, 0.38f), whiteBias);
            return CreateTransparentAdditiveMaterial(shader, matName, fallbackCol);
        }

        private void ApplySobAuraFade(float fade)
        {
            _sobAuraFade = Mathf.Clamp01(fade);
            if (_ownedRingMat != null && _ownedRingMat.HasProperty(PropFade)) _ownedRingMat.SetFloat(PropFade, _sobAuraFade);
            if (_ownedBeamMat != null && _ownedBeamMat.HasProperty(PropFade)) _ownedBeamMat.SetFloat(PropFade, _sobAuraFade);
            if (_ownedOuterAuraMat != null && _ownedOuterAuraMat.HasProperty(PropFade)) _ownedOuterAuraMat.SetFloat(PropFade, _sobAuraFade);
            if (_ownedSparkMat != null && _ownedSparkMat.HasProperty(PropFade)) _ownedSparkMat.SetFloat(PropFade, _sobAuraFade);
        }

        /// <summary>
        /// Constrói a aura suave em ouro quente emanando diretamente das moedas SOB no chão,
        /// calibrada para manter o brilho legível mesmo com várias pilhas próximas sem estourar a exposição:
        /// 1) Halo sedoso discreto no solo;
        /// 2) Véu interno champanhe-dourado baixo em espiral suave;
        /// 3) Véu externo dourado contra-rotativo envolvendo a pilha;
        /// 4) Partículas estelares delicadas subindo das moedas;
        /// 5) Luz pontual quente champanhe suave realçando o relevo metálico.
        /// </summary>
        private void BuildSobWhiteGoldAuraVfx(float footprint, float pileHeight, float beamIntensity)
        {
            Shader auraShader = ResolveSobAuraShader();
            float tierNorm = Mathf.Clamp01((beamIntensity - 0.28f) / 1.04f);
            _sobAuraFade = Application.isPlaying ? 0.35f : 1.0f;

            // 1) Halo sedoso no solo (quad XZ procedural com núcleo champanhe + ondas douradas suaves sem recorte duro)
            _sobGroundHaloDiameter = Mathf.Max(0.36f, (footprint + 0.10f) * 1.75f);
            _ringGo = new GameObject("SobAuraGroundHalo");
            _ringGo.transform.SetParent(transform, false);
            _ringGo.transform.localPosition = new Vector3(0f, 0.014f, 0f);
            _ringGo.transform.localScale = new Vector3(_sobGroundHaloDiameter, 1f, _sobGroundHaloDiameter);
            var ringMf = _ringGo.AddComponent<MeshFilter>();
            ringMf.sharedMesh = GetSharedGroundQuadMesh();
            _ownedRingMat = CreateSobAuraMaterial(
                auraShader,
                "PD_SobAuraGround_" + DropUid,
                layerKind: 0f,
                intensity: Mathf.Lerp(SobAuraGroundIntensityMin, SobAuraGroundIntensityMax, tierNorm),
                whiteBias: 0.35f,
                flowSpeed: 0.95f,
                twist: 0f,
                edgeSoftPower: 1.0f);
            var ringMr = _ringGo.AddComponent<MeshRenderer>();
            ringMr.sharedMaterial = _ownedRingMat;
            ringMr.shadowCastingMode = ShadowCastingMode.Off;
            ringMr.receiveShadows = false;

            // 2) Véu interno champanhe-dourado baixo subindo diretamente do núcleo das moedas
            float innerRadius = Mathf.Max(0.16f, footprint * 1.08f + 0.04f);
            float innerHeight = Mathf.Lerp(SobAuraInnerHeightMin, SobAuraInnerHeightMax, tierNorm) + pileHeight * 0.35f;
            _beamGo = new GameObject("SobAuraInnerWhiteVeil");
            _beamGo.transform.SetParent(transform, false);
            _beamGo.transform.localPosition = new Vector3(0f, 0.005f, 0f);
            _beamGo.transform.localScale = new Vector3(innerRadius, innerHeight, innerRadius);
            var innerMf = _beamGo.AddComponent<MeshFilter>();
            innerMf.sharedMesh = GetSharedAuraVeilMesh();
            _ownedBeamMat = CreateSobAuraMaterial(
                auraShader,
                "PD_SobAuraInner_" + DropUid,
                layerKind: 1f,
                intensity: Mathf.Lerp(SobAuraInnerIntensityMin, SobAuraInnerIntensityMax, tierNorm),
                whiteBias: 0.42f,
                flowSpeed: 1.15f,
                twist: 1.85f,
                edgeSoftPower: 1.25f);
            var innerMr = _beamGo.AddComponent<MeshRenderer>();
            innerMr.sharedMaterial = _ownedBeamMat;
            innerMr.shadowCastingMode = ShadowCastingMode.Off;
            innerMr.receiveShadows = false;

            // 3) Véu externo dourado-quente fluindo em espiral inversa ao redor do núcleo interno
            float outerRadius = innerRadius * 1.28f;
            float outerHeight = innerHeight * 1.10f;
            _outerAuraGo = new GameObject("SobAuraOuterGoldVeil");
            _outerAuraGo.transform.SetParent(transform, false);
            _outerAuraGo.transform.localPosition = new Vector3(0f, 0.004f, 0f);
            _outerAuraGo.transform.localScale = new Vector3(outerRadius, outerHeight, outerRadius);
            var outerMf = _outerAuraGo.AddComponent<MeshFilter>();
            outerMf.sharedMesh = GetSharedAuraVeilMesh();
            _ownedOuterAuraMat = CreateSobAuraMaterial(
                auraShader,
                "PD_SobAuraOuter_" + DropUid,
                layerKind: 1f,
                intensity: Mathf.Lerp(SobAuraOuterIntensityMin, SobAuraOuterIntensityMax, tierNorm),
                whiteBias: 0.15f,
                flowSpeed: 0.78f,
                twist: -1.35f,
                edgeSoftPower: 1.45f);
            var outerMr = _outerAuraGo.AddComponent<MeshRenderer>();
            outerMr.sharedMaterial = _ownedOuterAuraMat;
            outerMr.shadowCastingMode = ShadowCastingMode.Off;
            outerMr.receiveShadows = false;

            // 4) Partículas estelares delicadas flutuando para cima a partir das moedas
            var sparkGo = new GameObject("SobAuraSparkleMotes");
            sparkGo.transform.SetParent(transform, false);
            sparkGo.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            _auraSparkles = sparkGo.AddComponent<ParticleSystem>();
            var main = _auraSparkles.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.030f, 0.070f);
            main.gravityModifier = -0.08f;
            main.maxParticles = Mathf.RoundToInt(Mathf.Lerp(6f, 18f, tierNorm));
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.99f, 0.94f, 1f),
                new Color(1.00f, 0.80f, 0.24f, 1f));

            var emission = _auraSparkles.emission;
            emission.enabled = true;
            emission.rateOverTime = Mathf.Lerp(2.2f, 7.5f, tierNorm);

            var shape = _auraSparkles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = Mathf.Max(0.09f, footprint * 0.95f);
            shape.radiusThickness = 1f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var colorOverLife = _auraSparkles.colorOverLifetime;
            colorOverLife.enabled = true;
            var colGrad = new Gradient();
            colGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.99f, 0.94f), 0.0f),
                    new GradientColorKey(new Color(1.00f, 0.90f, 0.56f), 0.55f),
                    new GradientColorKey(new Color(1.00f, 0.78f, 0.24f), 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.62f, 0.18f),
                    new GradientAlphaKey(0.45f, 0.68f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            colorOverLife.color = new ParticleSystem.MinMaxGradient(colGrad);

            var sizeOverLife = _auraSparkles.sizeOverLifetime;
            sizeOverLife.enabled = true;
            var sizeCurve = new AnimationCurve(
                new Keyframe(0.0f, 0.25f),
                new Keyframe(0.22f, 1.0f),
                new Keyframe(0.75f, 0.72f),
                new Keyframe(1.0f, 0.08f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var noise = _auraSparkles.noise;
            noise.enabled = true;
            noise.strength = 0.14f;
            noise.frequency = 1.45f;
            noise.scrollSpeed = 0.45f;
            noise.damping = true;

            _ownedSparkMat = CreateSobAuraMaterial(
                auraShader,
                "PD_SobAuraSparks_" + DropUid,
                layerKind: 2f,
                intensity: Mathf.Lerp(SobAuraSparkIntensityMin, SobAuraSparkIntensityMax, tierNorm),
                whiteBias: 0.50f,
                flowSpeed: 1.0f,
                twist: 0f,
                edgeSoftPower: 1.0f);
            var psr = sparkGo.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.renderMode = ParticleSystemRenderMode.Billboard;
                psr.sharedMaterial = _ownedSparkMat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                psr.sortingFudge = -0.2f;
            }

            // 5) Luz pontual champanhe-ouro suave (ativa mesmo em pilhas pequenas para realçar o brilho real das moedas)
            var lightGo = new GameObject("LootGlowLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, Mathf.Max(0.28f, pileHeight + 0.24f), 0f);
            _glowLight = lightGo.AddComponent<Light>();
            _glowLight.type = LightType.Point;
            _glowLight.color = new Color(1.00f, 0.91f, 0.64f);
            _glowLight.range = Mathf.Lerp(SobAuraLightRangeMin, SobAuraLightRangeMax, tierNorm);
            _sobLightBaseIntensity = Mathf.Lerp(SobAuraLightIntensityMin, SobAuraLightIntensityMax, tierNorm);
            _glowLight.intensity = _sobLightBaseIntensity * _sobAuraFade;
            _glowLight.shadows = LightShadows.None;
        }

        internal static Material CreateItemRarityAuraMaterial(
            Shader shader,
            string matName,
            Color rarityColor,
            ItemDropGlowProfile profile,
            float layerKind,
            float intensity,
            float whiteBias,
            float flowSpeed,
            float twist,
            float edgeSoftPower,
            float phase,
            float fade = 1f)
        {
            if (shader != null && string.Equals(shader.name, SobAuraShaderName, StringComparison.Ordinal))
            {
                var mat = new Material(shader) { name = matName, hideFlags = HideFlags.HideAndDontSave };
                Color core = Color.Lerp(rarityColor, Color.white, 0.58f) * profile.CoreColorBoost;
                core.a = 1f;
                Color mainCol = new Color(
                    rarityColor.r * profile.MainColorBoost,
                    rarityColor.g * profile.MainColorBoost,
                    rarityColor.b * profile.MainColorBoost,
                    1f);
                Color rim = Color.Lerp(rarityColor, Color.white, 0.28f) * profile.RimColorBoost;
                rim.a = 1f;
                mat.SetColor(PropCoreColor, core);
                mat.SetColor(PropGoldColor, mainCol);
                mat.SetColor(PropRimColor, rim);
                mat.SetFloat(PropLayerKind, layerKind);
                mat.SetFloat(PropIntensity, intensity);
                mat.SetFloat(PropFade, fade);
                mat.SetFloat(PropWhiteBias, whiteBias);
                mat.SetFloat(PropFlowSpeed, flowSpeed);
                mat.SetFloat(PropTwist, twist);
                mat.SetFloat(PropEdgeSoftPower, edgeSoftPower);
                mat.SetFloat(PropPhase, phase);
                return mat;
            }

            return CreateSoftParticleMaterial(
                shader,
                matName,
                new Color(rarityColor.r, rarityColor.g, rarityColor.b, Mathf.Clamp(intensity * 0.55f, 0.45f, 0.95f)));
        }

        private void BuildItemRadiantGlowVfx(Color color, float targetExtent, ItemDropGlowProfile profile)
        {
            _itemGroundHaloDiameter = ItemDropGlowRules.ComputeEffectiveGroundHaloDiameter(profile, targetExtent);
            _itemInnerVeilRadius = ItemDropGlowRules.ComputeEffectiveInnerVeilRadius(profile, targetExtent);
            _itemInnerVeilHeight = profile.InnerVeilHeightMeters;
            _itemOuterVeilRadius = _itemInnerVeilRadius * profile.OuterVeilRadiusMultiplier;
            _itemOuterVeilHeight = _itemInnerVeilHeight * profile.OuterVeilHeightMultiplier;
            _itemLightBaseIntensity = profile.LightIntensity;

            Shader auraShader = ResolveSobAuraShader();

            // 1) Halo radiante no solo (quad XZ procedural na cor da raridade)
            _ringGo = new GameObject("LootGroundRing");
            _ringGo.transform.SetParent(transform, false);
            _ringGo.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            _ringGo.transform.localScale = new Vector3(_itemGroundHaloDiameter, 1f, _itemGroundHaloDiameter);
            var ringMf = _ringGo.AddComponent<MeshFilter>();
            ringMf.sharedMesh = GetSharedGroundQuadMesh();
            _ownedRingMat = CreateItemRarityAuraMaterial(
                auraShader,
                "PD_LootGroundHalo_" + DropUid,
                color,
                profile,
                layerKind: 0f,
                intensity: profile.GroundHaloIntensity,
                whiteBias: 0.48f,
                flowSpeed: 1.10f,
                twist: 0f,
                edgeSoftPower: 1.0f,
                phase: _phase);
            var ringMr = _ringGo.AddComponent<MeshRenderer>();
            if (ringMr != null)
            {
                ringMr.sharedMaterial = _ownedRingMat;
                ringMr.shadowCastingMode = ShadowCastingMode.Off;
                ringMr.receiveShadows = false;
            }

            // 2) Véu interno ascendente na cor da raridade com espiral suave
            _beamGo = new GameObject("LootRarityAuraVeil");
            _beamGo.transform.SetParent(transform, false);
            _beamGo.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            _beamGo.transform.localScale = new Vector3(_itemInnerVeilRadius, _itemInnerVeilHeight, _itemInnerVeilRadius);
            var innerMf = _beamGo.AddComponent<MeshFilter>();
            innerMf.sharedMesh = GetSharedAuraVeilMesh();
            _ownedBeamMat = CreateItemRarityAuraMaterial(
                auraShader,
                "PD_LootInnerVeil_" + DropUid,
                color,
                profile,
                layerKind: 1f,
                intensity: profile.InnerVeilIntensity,
                whiteBias: 0.50f,
                flowSpeed: 1.35f,
                twist: 2.10f,
                edgeSoftPower: 1.10f,
                phase: _phase);
            var innerMr = _beamGo.AddComponent<MeshRenderer>();
            if (innerMr != null)
            {
                innerMr.sharedMaterial = _ownedBeamMat;
                innerMr.shadowCastingMode = ShadowCastingMode.Off;
                innerMr.receiveShadows = false;
            }

            // 3) Véu externo contra-rotativo envolvendo o item
            _outerAuraGo = new GameObject("LootRarityOuterAura");
            _outerAuraGo.transform.SetParent(transform, false);
            _outerAuraGo.transform.localPosition = new Vector3(0f, 0.008f, 0f);
            _outerAuraGo.transform.localScale = new Vector3(_itemOuterVeilRadius, _itemOuterVeilHeight, _itemOuterVeilRadius);
            var outerMf = _outerAuraGo.AddComponent<MeshFilter>();
            outerMf.sharedMesh = GetSharedAuraVeilMesh();
            _ownedOuterAuraMat = CreateItemRarityAuraMaterial(
                auraShader,
                "PD_LootOuterVeil_" + DropUid,
                color,
                profile,
                layerKind: 1f,
                intensity: profile.OuterVeilIntensity,
                whiteBias: 0.22f,
                flowSpeed: 0.92f,
                twist: -1.55f,
                edgeSoftPower: 1.30f,
                phase: _phase + 1.3f);
            var outerMr = _outerAuraGo.AddComponent<MeshRenderer>();
            if (outerMr != null)
            {
                outerMr.sharedMaterial = _ownedOuterAuraMat;
                outerMr.shadowCastingMode = ShadowCastingMode.Off;
                outerMr.receiveShadows = false;
            }

            // 4) Partículas suaves estelares subindo na cor da raridade
            var motesGo = new GameObject("LootRaritySoftMotes");
            motesGo.transform.SetParent(transform, false);
            motesGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            _auraSparkles = motesGo.AddComponent<ParticleSystem>();

            var main = _auraSparkles.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(profile.SparkLifetimeMin, profile.SparkLifetimeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(profile.SparkRiseSpeedMin, profile.SparkRiseSpeedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(profile.SparkSizeMinMeters, profile.SparkSizeMaxMeters);
            main.gravityModifier = -0.05f;
            main.maxParticles = profile.SparkMaxParticles;

            Color softBright = Color.Lerp(color, Color.white, 0.45f);
            Color softRich = new Color(color.r, color.g, color.b, 1f);
            main.startColor = new ParticleSystem.MinMaxGradient(softBright, softRich);

            var emission = _auraSparkles.emission;
            emission.enabled = true;
            emission.rateOverTime = profile.SparkEmissionRate;

            var shape = _auraSparkles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = Mathf.Clamp(_itemInnerVeilRadius * 0.92f, 0.28f, 0.78f);
            shape.radiusThickness = 0.9f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var colLife = _auraSparkles.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(softBright, 0.00f),
                    new GradientColorKey(softRich, 0.42f),
                    new GradientColorKey(color, 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(1.00f, 0.18f),
                    new GradientAlphaKey(0.80f, 0.65f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeLife = _auraSparkles.sizeOverLifetime;
            sizeLife.enabled = true;
            var sizeCurve = new AnimationCurve(
                new Keyframe(0.00f, 0.25f),
                new Keyframe(0.22f, 1.00f),
                new Keyframe(0.75f, 0.72f),
                new Keyframe(1.00f, 0.08f));
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var noise = _auraSparkles.noise;
            noise.enabled = true;
            noise.strength = 0.15f;
            noise.frequency = 1.25f;
            noise.scrollSpeed = 0.42f;
            noise.damping = true;

            _ownedSparkMat = CreateItemRarityAuraMaterial(
                auraShader,
                "PD_LootRaritySparks_" + DropUid,
                color,
                profile,
                layerKind: 2f,
                intensity: profile.SparkShaderIntensity,
                whiteBias: 0.55f,
                flowSpeed: 1.0f,
                twist: 0f,
                edgeSoftPower: 1.0f,
                phase: _phase);

            var psr = motesGo.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.renderMode = ParticleSystemRenderMode.Billboard;
                psr.sharedMaterial = _ownedSparkMat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                psr.sortingFudge = -0.2f;
            }

            // 5) Luz pontual suave na cor da raridade (sempre criada para todos os itens)
            var lightGo = new GameObject("LootGlowLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, profile.LightHeightMeters, 0f);
            _glowLight = lightGo.AddComponent<Light>();
            _glowLight.type = LightType.Point;
            _glowLight.color = Color.Lerp(color, Color.white, 0.18f);
            _glowLight.range = profile.LightRangeMeters;
            _glowLight.intensity = _itemLightBaseIntensity;
            _glowLight.shadows = LightShadows.None;
        }

        private static Texture2D _sharedSoftOrbTex;
        internal static Texture2D GetSharedSoftRadialOrbTexture()
        {
            if (_sharedSoftOrbTex != null) return _sharedSoftOrbTex;
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, mipChain: false)
            {
                name = "PD_LootSoftRadialOrb",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var px = new Color32[sz * sz];
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    // Queda gaussiana ultra-suave (0 na borda r>=1, núcleo macio sem ponto duro)
                    float falloff = Mathf.Clamp01(1f - r);
                    float soft = falloff * falloff * (3f - 2f * falloff);
                    float core = Mathf.Exp(-r * r * 4.2f);
                    float a = Mathf.Clamp01(soft * 0.65f + core * 0.35f) * (r >= 1f ? 0f : 1f);
                    byte ab = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * sz + x] = new Color32(255, 255, 255, ab);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _sharedSoftOrbTex = tex;
            return _sharedSoftOrbTex;
        }

        internal static Material CreateSoftParticleMaterial(Shader shader, string name, Color tint)
        {
            var mat = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            var tex = GetSharedSoftRadialOrbTexture();
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive on URP Particles
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_ALPHAPREMULTIPLY_OFF");
            mat.renderQueue = 3020;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            return mat;
        }

        private static Material CreateTransparentAdditiveMaterial(Shader shader, string name, Color color)
        {
            var mat = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3015;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            return mat;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            if (IsCollectingFlight)
            {
                _collectElapsed += dt;
                float u = Mathf.Clamp01(_collectElapsed / CollectFlightDuration);
                float ease = u * u * (3f - 2f * u);
                Vector3 dst = _collectTarget != null
                    ? _collectTarget.position + Vector3.up * 1.05f
                    : _collectStartPos + Vector3.up * 1.25f;
                transform.position = Vector3.Lerp(_collectStartPos, dst, ease) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.45f);
                float sc = Mathf.Lerp(1f, 0.14f, ease);
                transform.localScale = Vector3.one * sc;
                if (u >= 1f)
                    Destroy(gameObject);
                return;
            }

            TotalAge += dt;

            // Fase 1: Parábola de queda + empilhamento progressivo de moedas SOB (camada por camada)
            if (!HasLanded)
            {
                _tossElapsed += dt;

                if (Kind == WorldLootKind.SobCoins && _sobWaveTransforms != null && _sobWaveTransforms.Count > 1)
                {
                    transform.position = _landPos;
                    Vector3 localStart = _tossStartPos - _landPos;
                    int waveCount = _sobWaveTransforms.Count;
                    bool allLanded = true;
                    int landedNow = 0;

                    for (int w = 0; w < waveCount; w++)
                    {
                        var wt = _sobWaveTransforms[w];
                        if (wt == null) continue;
                        float waveDelay = w * SobWaveStaggerSeconds;
                        float localT = Mathf.Clamp01((_tossElapsed - waveDelay) / _tossDuration);
                        if (localT < 1f) allLanded = false;
                        if (localT >= 0.78f) landedNow++;

                        float flatU = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, localT / 0.84f));
                        Vector3 pos = Vector3.Lerp(localStart, Vector3.zero, flatU);
                        float arcBoost = _tossArcPeak + w * 0.12f;
                        pos.y = WorldLootDropRules.EvaluateParabolicBounceY(localT, 0.65f, arcBoost, 0.14f);
                        wt.localPosition = pos;

                        // Gira levemente no ar e assenta plano ao tocar a pilha abaixo
                        float airSpin = (1f - Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, localT / 0.78f)));
                        wt.localRotation = Quaternion.Euler(airSpin * (26f + w * 8f), airSpin * (160f * (w % 2 == 0 ? 1f : -1f)), 0f);
                    }

                    // A aura branca e dourada floresce progressivamente conforme as camadas de moedas assentam no chão
                    float targetFade = Mathf.Lerp(0.28f, 1.0f, (float)landedNow / Mathf.Max(1, waveCount));
                    ApplySobAuraFade(Mathf.MoveTowards(_sobAuraFade, targetFade, dt * 2.4f));

                    if (allLanded)
                    {
                        ForceSettleImmediate();
                    }
                    return;
                }

                float t01 = Mathf.Clamp01(_tossElapsed / _tossDuration);
                Vector3 flat = Vector3.Lerp(_tossStartPos, _landPos, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t01 / 0.85f)));
                float extraY = WorldLootDropRules.EvaluateParabolicBounceY(t01, 0.72f, _tossArcPeak, 0.22f);
                transform.position = new Vector3(flat.x, _landPos.y + extraY, flat.z);

                if (VisualPivot != null && Kind == WorldLootKind.Item)
                    VisualPivot.Rotate(Vector3.up, 340f * dt, Space.Self);
                else if (Kind == WorldLootKind.SobCoins)
                    ApplySobAuraFade(Mathf.Lerp(0.32f, 1.0f, t01));

                if (t01 >= 1f)
                {
                    HasLanded = true;
                    transform.position = _landPos;
                    if (Kind == WorldLootKind.SobCoins)
                        ApplySobAuraFade(1f);
                }
                return;
            }

            // Fase 2: Pousado no chão aguardando coleta
            AgeSinceLanded += dt;
            float t = Time.time + _phase;

            if (VisualPivot != null)
            {
                if (Kind == WorldLootKind.Item)
                {
                    // Itens flutuam suavemente e giram para mostrar o modelo 3D em todos os ângulos
                    VisualPivot.localPosition = new Vector3(0f, Mathf.Sin(t * 2.4f) * 0.055f, 0f);
                    VisualPivot.Rotate(Vector3.up, 48f * dt, Space.Self);
                }
                else
                {
                    // Pilha de SOB fica firme e pesada no chão (sem flutuar), emanando aura branca e dourada
                    VisualPivot.localPosition = Vector3.zero;
                    if (_sobAuraFade < 0.999f)
                        ApplySobAuraFade(Mathf.MoveTowards(_sobAuraFade, 1f, dt * 3.0f));
                }
            }

            if (_ringGo != null)
            {
                if (Kind == WorldLootKind.SobCoins)
                {
                    float breathe = 1f + Mathf.Sin(t * 2.6f) * 0.055f;
                    float d = _sobGroundHaloDiameter * breathe;
                    _ringGo.transform.localScale = new Vector3(d, 1f, d);
                }
                else
                {
                    float pulse = 1f + Mathf.Sin(t * 2.6f) * 0.08f;
                    _ringGo.transform.localRotation = Quaternion.Euler(0f, t * 22f, 0f);
                    float targetDiameter = _itemGroundHaloDiameter * pulse;
                    _ringGo.transform.localScale = new Vector3(targetDiameter, 1f, targetDiameter);
                }
            }

            if (Kind == WorldLootKind.Item && (_beamGo != null || _outerAuraGo != null))
            {
                float veilPulse = 1f + Mathf.Sin(t * 2.9f) * 0.055f;
                if (_beamGo != null)
                    _beamGo.transform.localScale = new Vector3(_itemInnerVeilRadius, _itemInnerVeilHeight * veilPulse, _itemInnerVeilRadius);
                if (_outerAuraGo != null)
                    _outerAuraGo.transform.localScale = new Vector3(_itemOuterVeilRadius, _itemOuterVeilHeight * veilPulse, _itemOuterVeilRadius);
            }

            if (_glowLight != null)
            {
                float baseInt = Kind == WorldLootKind.SobCoins ? _sobLightBaseIntensity * _sobAuraFade : _itemLightBaseIntensity;
                _glowLight.intensity = baseInt * (0.88f + 0.14f * Mathf.Sin(t * 3.0f));
            }
        }

        private void OnDestroy()
        {
            if (_ownedRuntimeMeshes != null)
            {
                for (int i = 0; i < _ownedRuntimeMeshes.Count; i++)
                {
                    var m = _ownedRuntimeMeshes[i];
                    if (m == null) continue;
                    if (Application.isPlaying) Destroy(m);
                    else DestroyImmediate(m);
                }
                _ownedRuntimeMeshes.Clear();
                _ownedRuntimeMeshes = null;
            }
            DestroyOwnedMaterial(ref _ownedBeamMat);
            DestroyOwnedMaterial(ref _ownedRingMat);
            DestroyOwnedMaterial(ref _ownedOuterAuraMat);
            DestroyOwnedMaterial(ref _ownedSparkMat);
        }

        private static void DestroyOwnedMaterial(ref Material mat)
        {
            if (mat == null) return;
            if (Application.isPlaying) Destroy(mat);
            else DestroyImmediate(mat);
            mat = null;
        }

        private static float ResolveWorldExtentForItem(ItemDefinition def, Item3DMockShape shape)
        {
            if (def != null && def.EquipSlot == EquipmentSlot.Weapon)
                return def.IsTwoHanded ? 0.92f : 0.74f;
            if (def != null && def.EquipSlot == EquipmentSlot.Shield)
                return 0.72f;
            if (def != null && def.Id != null && def.Id.StartsWith("bp_ship_", StringComparison.OrdinalIgnoreCase))
                return 0.58f;
            switch (shape)
            {
                case Item3DMockShape.ArmorChest:
                case Item3DMockShape.ArmorLegs:
                case Item3DMockShape.ShipModule:
                    return 0.68f;
                case Item3DMockShape.ArmorHelmet:
                case Item3DMockShape.ArmorGloves:
                case Item3DMockShape.ArmorBoots:
                case Item3DMockShape.Backpack:
                case Item3DMockShape.PetCompanion:
                    return 0.56f;
                case Item3DMockShape.JewelryRing:
                case Item3DMockShape.JewelryNecklace:
                case Item3DMockShape.PotionFlask:
                case Item3DMockShape.GemCrystal:
                    return 0.44f;
                default:
                    return 0.50f;
            }
        }

        private static void NormalizeItemVisualOnGround(GameObject model, float targetExtent, float hoverClearanceY)
        {
            if (model == null) return;
            if (!Item3DMockFactory.TryComputeRendererBounds(model, out Bounds b)) return;
            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (maxDim < 0.0001f) maxDim = 1f;
            float scale = targetExtent / maxDim;
            model.transform.localScale = model.transform.localScale * scale;

            if (Item3DMockFactory.TryComputeRendererBounds(model, out Bounds scaled))
            {
                Vector3 parentPos = model.transform.parent != null ? model.transform.parent.position : Vector3.zero;
                float dx = scaled.center.x - parentPos.x;
                float dz = scaled.center.z - parentPos.z;
                float dy = scaled.min.y - (parentPos.y + hoverClearanceY);
                model.transform.position -= new Vector3(dx, dy, dz);
            }
        }

        public static Color ResolveRarityColor(EquipmentRarityTier tier)
        {
            if (tier == EquipmentRarityTier.BossUnique || (int)tier >= 7)
                return new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 1f);
            return tier switch
            {
                EquipmentRarityTier.Unique => new Color(1.00f, 0.84f, 0.22f, 1f),
                EquipmentRarityTier.UltraLegendary => new Color(1.00f, 0.54f, 0.20f, 1f),
                EquipmentRarityTier.Legendary => new Color(0.98f, 0.76f, 0.28f, 1f),
                EquipmentRarityTier.Epic => new Color(0.76f, 0.44f, 1.00f, 1f),
                EquipmentRarityTier.Rare => new Color(0.30f, 0.80f, 1.00f, 1f),
                _ => new Color(0.64f, 0.88f, 1.00f, 1f)
            };
        }

        public static Color ResolveRarityColor(EquipmentRarityTier tier, ItemDefinition def)
        {
            if (def != null && def.IsHistorical)
                return new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            if (def != null && BossUniqueItemRules.IsBossExclusive(def))
                return new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 1f);
            return ResolveRarityColor(tier);
        }
    }
}
