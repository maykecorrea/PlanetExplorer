using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Audio;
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

        public Transform VisualPivot { get; private set; }
        public GameObject ModelRoot { get; private set; }
        public float PromptAnchorHeight { get; private set; } = 1.05f;
        public bool HasSobRadiantAura => Kind == WorldLootKind.SobCoins && _ringGo != null && _beamGo != null && _outerAuraGo != null && _auraSparkles != null;

        private Vector3 _tossStartPos;
        private Vector3 _landPos;
        private float _tossDuration = 0.48f;
        private float _tossArcPeak = 1.30f;
        private float _tossElapsed;
        private bool _landingSfxPlayed;

        private List<Transform> _sobWaveTransforms;
        private List<Mesh> _ownedRuntimeMeshes;
        private int _sobWaveClinksPlayed;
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
            _sobWaveClinksPlayed = 0;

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
            _accentColor = ResolveRarityColor(RarityTier);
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

            float beamIntensity = RarityTier switch
            {
                EquipmentRarityTier.Unique => 1.25f,
                EquipmentRarityTier.UltraLegendary => 1.15f,
                EquipmentRarityTier.Legendary => 1.00f,
                EquipmentRarityTier.Epic => 0.80f,
                EquipmentRarityTier.Rare => 0.62f,
                _ => 0.38f
            };
            float beamHeight = RarityTier switch
            {
                EquipmentRarityTier.Unique => 2.85f,
                EquipmentRarityTier.UltraLegendary => 2.55f,
                EquipmentRarityTier.Legendary => 2.30f,
                EquipmentRarityTier.Epic => 1.90f,
                EquipmentRarityTier.Rare => 1.55f,
                _ => 1.15f
            };
            BuildAccentVfx(_accentColor, Mathf.Max(0.32f, targetExtent * 0.65f), 0.12f, beamHeight, beamIntensity);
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
            _landingSfxPlayed = true;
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
            _landingSfxPlayed = !Application.isPlaying;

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

        private static Shader ResolveSobAuraShader()
        {
            if (_cachedSobAuraShader != null) return _cachedSobAuraShader;
            _cachedSobAuraShader = Resources.Load<Shader>(SobAuraShaderResourcePath)
                ?? Shader.Find(SobAuraShaderName)
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            return _cachedSobAuraShader;
        }

        private static Mesh GetSharedGroundQuadMesh()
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
        private static Mesh GetSharedAuraVeilMesh()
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
                mat.SetColor(PropCoreColor, new Color(1.38f, 1.35f, 1.24f, 1f));
                mat.SetColor(PropGoldColor, new Color(1.32f, 0.94f, 0.24f, 1f));
                mat.SetColor(PropRimColor, new Color(1.28f, 1.14f, 0.72f, 1f));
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
        /// Constrói a aura radiante AAA branca e dourada emanando diretamente das moedas SOB no chão:
        /// 1) Halo sedoso no solo (núcleo branco-pérola + ondas douradas expansivas sem borda dura);
        /// 2) Véu interno branco-dourado subindo em espiral suave;
        /// 3) Véu externo dourado-real contra-rotativo envolvendo a pilha;
        /// 4) Partículas estelares brancas e douradas subindo das moedas;
        /// 5) Luz pontual quente champanhe iluminando o relevo metálico das moedas.
        /// </summary>
        private void BuildSobWhiteGoldAuraVfx(float footprint, float pileHeight, float beamIntensity)
        {
            Shader auraShader = ResolveSobAuraShader();
            float tierNorm = Mathf.Clamp01((beamIntensity - 0.28f) / 1.04f);
            _sobAuraFade = Application.isPlaying ? 0.35f : 1.0f;

            // 1) Halo sedoso no solo (quad XZ procedural com núcleo branco + ondas douradas sem recorte circular duro)
            _sobGroundHaloDiameter = Mathf.Max(0.62f, (footprint + 0.16f) * 2.85f);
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
                intensity: Mathf.Lerp(0.88f, 1.32f, tierNorm),
                whiteBias: 0.68f,
                flowSpeed: 0.95f,
                twist: 0f,
                edgeSoftPower: 1.0f);
            var ringMr = _ringGo.AddComponent<MeshRenderer>();
            ringMr.sharedMaterial = _ownedRingMat;
            ringMr.shadowCastingMode = ShadowCastingMode.Off;
            ringMr.receiveShadows = false;

            // 2) Véu interno branco-luminoso subindo diretamente do núcleo das moedas
            float innerRadius = Mathf.Max(0.26f, footprint * 1.48f + 0.08f);
            float innerHeight = Mathf.Lerp(0.92f, 2.25f, tierNorm) + pileHeight * 0.6f;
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
                intensity: Mathf.Lerp(0.92f, 1.35f, tierNorm),
                whiteBias: 0.80f,
                flowSpeed: 1.15f,
                twist: 1.85f,
                edgeSoftPower: 1.25f);
            var innerMr = _beamGo.AddComponent<MeshRenderer>();
            innerMr.sharedMaterial = _ownedBeamMat;
            innerMr.shadowCastingMode = ShadowCastingMode.Off;
            innerMr.receiveShadows = false;

            // 3) Véu externo dourado-real fluindo em espiral inversa ao redor do núcleo branco
            float outerRadius = innerRadius * 1.46f;
            float outerHeight = innerHeight * 1.18f;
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
                intensity: Mathf.Lerp(0.72f, 1.14f, tierNorm),
                whiteBias: 0.24f,
                flowSpeed: 0.78f,
                twist: -1.35f,
                edgeSoftPower: 1.45f);
            var outerMr = _outerAuraGo.AddComponent<MeshRenderer>();
            outerMr.sharedMaterial = _ownedOuterAuraMat;
            outerMr.shadowCastingMode = ShadowCastingMode.Off;
            outerMr.receiveShadows = false;

            // 4) Partículas estelares brancas e douradas flutuando para cima a partir das moedas
            var sparkGo = new GameObject("SobAuraSparkleMotes");
            sparkGo.transform.SetParent(transform, false);
            sparkGo.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            _auraSparkles = sparkGo.AddComponent<ParticleSystem>();
            var main = _auraSparkles.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.32f, 0.78f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.135f);
            main.gravityModifier = -0.08f;
            main.maxParticles = Mathf.RoundToInt(Mathf.Lerp(18f, 48f, tierNorm));
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.99f, 0.94f, 1f),
                new Color(1.00f, 0.80f, 0.24f, 1f));

            var emission = _auraSparkles.emission;
            emission.enabled = true;
            emission.rateOverTime = Mathf.Lerp(7f, 22f, tierNorm);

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
                    new GradientAlphaKey(1.0f, 0.18f),
                    new GradientAlphaKey(0.82f, 0.68f),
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
                intensity: Mathf.Lerp(1.05f, 1.45f, tierNorm),
                whiteBias: 0.75f,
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
            _glowLight.range = Mathf.Lerp(1.65f, 3.85f, tierNorm);
            _sobLightBaseIntensity = Mathf.Lerp(0.68f, 1.95f, tierNorm);
            _glowLight.intensity = _sobLightBaseIntensity * _sobAuraFade;
            _glowLight.shadows = LightShadows.None;
        }

        private void BuildAccentVfx(Color color, float ringRadius, float beamRadius, float beamHeight, float intensity)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Standard");

            // 1) Anel luminoso raso no chão (deixa o item/pilha impossível de perder em terrenos escuros)
            _ringGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _ringGo.name = "LootGroundRing";
            _ringGo.transform.SetParent(transform, false);
            _ringGo.transform.localPosition = new Vector3(0f, 0.015f, 0f);
            _ringGo.transform.localScale = new Vector3(ringRadius * 2f, 0.008f, ringRadius * 2f);
            Item3DMockFactory.StripPhysicsComponents(_ringGo);

            _ownedRingMat = CreateTransparentAdditiveMaterial(unlit, "PD_LootRing_" + DropUid,
                new Color(color.r, color.g, color.b, Mathf.Clamp(0.24f * intensity, 0.14f, 0.42f)));
            var ringMr = _ringGo.GetComponent<MeshRenderer>();
            if (ringMr != null)
            {
                ringMr.sharedMaterial = _ownedRingMat;
                ringMr.shadowCastingMode = ShadowCastingMode.Off;
                ringMr.receiveShadows = false;
            }

            // 2) Feixe vertical suave de raridade / tesouro
            _beamGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _beamGo.name = "LootRarityBeam";
            _beamGo.transform.SetParent(transform, false);
            _beamGo.transform.localPosition = new Vector3(0f, beamHeight * 0.5f, 0f);
            _beamGo.transform.localScale = new Vector3(beamRadius, beamHeight * 0.5f, beamRadius);
            Item3DMockFactory.StripPhysicsComponents(_beamGo);

            float beamAlpha = Mathf.Clamp(0.18f * intensity, 0.08f, 0.34f);
            Color beamCol = new Color(color.r, color.g, color.b, beamAlpha);
            // Perfil ENCANTADO: feixe Raro+ com núcleo HDR para florescer acima do limiar 1,10 (Normal/Mágico ficam discretos)
            if (intensity >= 0.60f) beamCol = EnchantedLookRules.MagicAdditive(beamCol, beamAlpha);
            _ownedBeamMat = CreateTransparentAdditiveMaterial(unlit, "PD_LootBeam_" + DropUid, beamCol);
            var beamMr = _beamGo.GetComponent<MeshRenderer>();
            if (beamMr != null)
            {
                beamMr.sharedMaterial = _ownedBeamMat;
                beamMr.shadowCastingMode = ShadowCastingMode.Off;
                beamMr.receiveShadows = false;
            }

            // 3) Luz pontual discreta para itens Raro+
            if (intensity >= 0.60f)
            {
                var lightGo = new GameObject("LootGlowLight");
                lightGo.transform.SetParent(transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                _glowLight = lightGo.AddComponent<Light>();
                _glowLight.type = LightType.Point;
                _glowLight.color = color;
                _glowLight.range = Mathf.Lerp(2.2f, 4.2f, Mathf.Clamp01(intensity - 0.3f));
                _glowLight.intensity = Mathf.Lerp(0.8f, 2.2f, Mathf.Clamp01(intensity));
                _glowLight.shadows = LightShadows.None;
            }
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

                    // Até 3 clinks metálicos cadenciados conforme a pilha sobe no chão
                    if (landedNow > _sobWaveClinksPlayed)
                    {
                        int step = Mathf.Max(1, waveCount / 3);
                        if (_sobWaveClinksPlayed == 0 || landedNow == waveCount || (landedNow % step == 0))
                            GameAudioManager.PlaySfxGlobal(GameSfxKind.UiSovereignsCoin, Mathf.Lerp(0.50f, 0.76f, (float)landedNow / waveCount));
                        _sobWaveClinksPlayed = landedNow;
                    }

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

                if (!_landingSfxPlayed && t01 >= 0.78f)
                {
                    _landingSfxPlayed = true;
                    if (Kind == WorldLootKind.SobCoins)
                        GameAudioManager.PlaySfxGlobal(GameSfxKind.UiSovereignsCoin, 0.58f);
                }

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
                    float pulse = 1f + Mathf.Sin(t * 3.1f) * 0.08f;
                    Vector3 baseS = _ringGo.transform.localScale;
                    _ringGo.transform.localRotation = Quaternion.Euler(0f, t * 28f, 0f);
                    float targetDiameter = 0.42f * 2f * pulse;
                    _ringGo.transform.localScale = new Vector3(targetDiameter, baseS.y, targetDiameter);
                }
            }

            if (_glowLight != null)
            {
                float baseInt = Kind == WorldLootKind.SobCoins ? _sobLightBaseIntensity * _sobAuraFade : 1.25f;
                _glowLight.intensity = baseInt * (0.88f + 0.14f * Mathf.Sin(t * 3.4f));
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
            return tier switch
            {
                EquipmentRarityTier.Unique => new Color(1.00f, 0.84f, 0.22f, 1f),
                EquipmentRarityTier.UltraLegendary => new Color(1.00f, 0.54f, 0.20f, 1f),
                EquipmentRarityTier.Legendary => new Color(0.98f, 0.76f, 0.28f, 1f),
                EquipmentRarityTier.Epic => new Color(0.76f, 0.44f, 1.00f, 1f),
                EquipmentRarityTier.Rare => new Color(0.30f, 0.80f, 1.00f, 1f),
                _ => new Color(0.76f, 0.86f, 0.96f, 1f)
            };
        }
    }
}
