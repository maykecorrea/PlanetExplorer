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

        public Transform VisualPivot { get; private set; }
        public GameObject ModelRoot { get; private set; }
        public float PromptAnchorHeight { get; private set; } = 1.05f;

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
        private Light _glowLight;
        private float _phase;
        private Color _accentColor = Color.white;
        private Material _ownedBeamMat;
        private Material _ownedRingMat;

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
            _accentColor = new Color(1.00f, 0.82f, 0.24f, 1f);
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

            float beamHeight = Mathf.Lerp(1.05f, 2.85f, Mathf.Clamp01((PilePlan?.BeamIntensity ?? 0.5f) / 1.32f));
            float beamWidth = Mathf.Clamp(footprint * 0.58f, 0.07f, 0.32f);
            BuildAccentVfx(_accentColor, Mathf.Max(0.14f, footprint + 0.09f), beamWidth, beamHeight, PilePlan?.BeamIntensity ?? 0.6f);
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

            _ownedBeamMat = CreateTransparentAdditiveMaterial(unlit, "PD_LootBeam_" + DropUid,
                new Color(color.r, color.g, color.b, Mathf.Clamp(0.18f * intensity, 0.08f, 0.34f)));
            var beamMr = _beamGo.GetComponent<MeshRenderer>();
            if (beamMr != null)
            {
                beamMr.sharedMaterial = _ownedBeamMat;
                beamMr.shadowCastingMode = ShadowCastingMode.Off;
                beamMr.receiveShadows = false;
            }

            // 3) Luz pontual discreta para pilhas grandes de SOB ou itens Raro+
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
                    // Pilha de SOB fica firme e pesada no chão (sem flutuar), com brilho pulsante
                    VisualPivot.localPosition = Vector3.zero;
                }
            }

            if (_ringGo != null)
            {
                float pulse = 1f + Mathf.Sin(t * 3.1f) * 0.08f;
                Vector3 baseS = _ringGo.transform.localScale;
                _ringGo.transform.localRotation = Quaternion.Euler(0f, t * 28f, 0f);
                // Mantém escala estável sem acumular drift
                float targetDiameter = (Kind == WorldLootKind.SobCoins
                    ? Mathf.Max(0.14f, (PilePlan != null ? PilePlan.FootprintRadiusMeters : 0.18f) + 0.09f)
                    : 0.42f) * 2f * pulse;
                _ringGo.transform.localScale = new Vector3(targetDiameter, baseS.y, targetDiameter);
            }

            if (_glowLight != null)
            {
                float baseInt = Kind == WorldLootKind.SobCoins
                    ? Mathf.Lerp(0.8f, 2.2f, Mathf.Clamp01(PilePlan?.BeamIntensity ?? 0.6f))
                    : 1.25f;
                _glowLight.intensity = baseInt * (0.85f + 0.20f * Mathf.Sin(t * 3.8f));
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
            if (_ownedBeamMat != null)
            {
                if (Application.isPlaying) Destroy(_ownedBeamMat);
                else DestroyImmediate(_ownedBeamMat);
                _ownedBeamMat = null;
            }
            if (_ownedRingMat != null)
            {
                if (Application.isPlaying) Destroy(_ownedRingMat);
                else DestroyImmediate(_ownedRingMat);
                _ownedRingMat = null;
            }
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
