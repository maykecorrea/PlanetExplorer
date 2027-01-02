using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.AureaNexo;
using PlanetDiscover.Presentation.Characters;
using PlanetDiscover.Presentation.Dream;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation
{
    // =========================================================================
    // DTOs JSON & Ponte HTTP Online (compatível com Server/world_ground_drops.mjs)
    // =========================================================================
    [Serializable]
    public sealed class GroundDropPosDto
    {
        public float x;
        public float y;
        public float z;
    }

    [Serializable]
    public sealed class CreateGroundDropBodyDto
    {
        public string itemId;
        public int quantity;
        public int quality;
        public int rarityTier;
        public string sceneName;
        public bool isPrivateInstance;
        public GroundDropPosDto pos;
        public string idempotencyKey;
        public double ownerProtectionSeconds;
        public double maxTtlSeconds;
        public string ownerDisplayName;
        public string sourceKind;
    }

    [Serializable]
    public sealed class GroundDropServerDto
    {
        public string dropId;
        public string idempotencyKey;
        public string zoneInstanceId;
        public string sceneName;
        public bool isPrivateInstance;
        public string ownerAccountId;
        public string ownerDisplayName;
        public string itemId;
        public int quantity;
        public int quality;
        public int rarityTier;
        public string sourceKind;
        public GroundDropPosDto pos;
        public long createdAtMs;
        public double ownerProtectionSeconds;
        public long ownerProtectedUntilMs;
        public int remainingOwnerProtectionSec;
        public bool ownerProtected;
        public double maxTtlSeconds;
        public long expiresAtMs;
        public string status;
        public string claimedByAccountId;
        public long revision;

        public GroundDropRecord ToCoreRecord()
        {
            double createdSec = createdAtMs > 0 ? createdAtMs / 1000.0 : 0.0;
            double effectiveOwnerProt = ownerProtectionSeconds;
            if (!isPrivateInstance && ownerProtectedUntilMs > 0 && createdAtMs > 0)
                effectiveOwnerProt = Math.Max(0.0, (ownerProtectedUntilMs - createdAtMs) / 1000.0);

            return new GroundDropRecord
            {
                DropId = dropId ?? string.Empty,
                IdempotencyKey = idempotencyKey ?? string.Empty,
                ZoneInstanceId = zoneInstanceId ?? string.Empty,
                SceneName = sceneName ?? string.Empty,
                IsPrivateInstance = isPrivateInstance,
                OwnerAccountId = ownerAccountId ?? string.Empty,
                OwnerDisplayName = ownerDisplayName ?? string.Empty,
                ItemId = itemId ?? string.Empty,
                Quantity = Math.Max(1, quantity),
                Quality = Enum.IsDefined(typeof(ItemQuality), quality) ? (ItemQuality)quality : ItemQuality.Normal,
                RarityTier = rarityTier >= 1 ? (EquipmentRarityTier)rarityTier : EquipmentRarityTier.Normal,
                Source = string.Equals(sourceKind, "monster_loot", StringComparison.OrdinalIgnoreCase)
                    ? GroundDropSourceKind.MonsterLoot
                    : (string.Equals(sourceKind, "overflow", StringComparison.OrdinalIgnoreCase)
                        ? GroundDropSourceKind.Overflow
                        : GroundDropSourceKind.PlayerDiscard),
                Position = pos != null ? new WorldDropPosition(pos.x, pos.y, pos.z) : default,
                CreatedAtUnixSeconds = createdSec,
                OwnerProtectionSeconds = effectiveOwnerProt,
                MaxTtlSeconds = Math.Max(0.0, maxTtlSeconds),
                OwnerDepartedZone = !isPrivateInstance && ownerProtectionSeconds > 0.0 && ownerProtectedUntilMs > 0 && ownerProtectedUntilMs <= createdAtMs,
                IsClaimed = string.Equals(status, "claimed", StringComparison.OrdinalIgnoreCase),
                ClaimedByAccountId = claimedByAccountId ?? string.Empty,
                ZoneRevision = revision
            };
        }
    }

    [Serializable]
    public sealed class GroundDropCreateResponseDto
    {
        public bool ok;
        public bool idempotentReplay;
        public string code;
        public string error;
        public long revision;
        public long serverTimeMs;
        public GroundDropServerDto drop;
    }

    [Serializable]
    public sealed class GroundDropListResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public string zoneInstanceId;
        public bool isPrivateInstance;
        public long revision;
        public long serverTimeMs;
        public int activePlayersCount;
        public List<GroundDropServerDto> drops = new List<GroundDropServerDto>();
    }

    [Serializable]
    public sealed class ClaimGroundDropBodyDto
    {
        public GroundDropPosDto claimerPos;
        public float maxRangeMeters;
    }

    [Serializable]
    public sealed class GroundDropClaimResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public int retryAfterSec;
        public long revision;
        public GroundDropServerDto drop;
    }

    [Serializable]
    public sealed class LeaveZoneBodyDto
    {
        public bool isPrivateInstance;
        public bool clearOwnerDrops;
    }

    [Serializable]
    public sealed class LeaveZoneResponseDto
    {
        public bool ok;
        public string code;
        public string error;
        public bool zoneCleared;
        public int clearedCount;
        public int releasedOwnershipCount;
        public int remainingPlayers;
        public long revision;
    }

    /// <summary>
    /// Ponte HTTP assíncrona (testável via <see cref="IVpsHttpTransport"/> mockável) entre o cliente Unity
    /// e as rotas autoritativas <c>/api/world/zones/*</c> de <c>Server/world_ground_drops.mjs</c>.
    /// </summary>
    public sealed class WorldGroundDropApiBridge
    {
        public const int DefaultTimeoutSeconds = 8;

        private readonly string _baseUrl;
        private readonly IVpsHttpTransport _transport;

        public WorldGroundDropApiBridge(string baseUrl, IVpsHttpTransport transport = null)
        {
            _baseUrl = string.IsNullOrWhiteSpace(baseUrl)
                ? BackendEndpointConfig.DefaultProductionApiUrl
                : baseUrl.TrimEnd('/');
            _transport = transport ?? new UnityWebRequestVpsTransport();
        }

        public void CreateDropAsync(
            string zoneId,
            string bearerToken,
            CreateGroundDropBodyDto body,
            Action<VpsHttpResponse, GroundDropCreateResponseDto> onDone)
        {
            string path = $"/api/world/zones/{UnityWebRequest.EscapeURL(zoneId)}/drops";
            Send("POST", path, bearerToken, body != null ? JsonUtility.ToJson(body) : "{}", onDone);
        }

        public void ListZoneDropsAsync(
            string zoneId,
            string bearerToken,
            bool isPrivate,
            long sinceRevision,
            Action<VpsHttpResponse, GroundDropListResponseDto> onDone)
        {
            string path = $"/api/world/zones/{UnityWebRequest.EscapeURL(zoneId)}/drops?isPrivate={(isPrivate ? "1" : "0")}&sinceRevision={Math.Max(0L, sinceRevision)}";
            Send("GET", path, bearerToken, null, onDone);
        }

        public void ClaimDropAsync(
            string zoneId,
            string dropId,
            string bearerToken,
            ClaimGroundDropBodyDto body,
            Action<VpsHttpResponse, GroundDropClaimResponseDto> onDone)
        {
            string path = $"/api/world/zones/{UnityWebRequest.EscapeURL(zoneId)}/drops/{UnityWebRequest.EscapeURL(dropId)}/claim";
            Send("POST", path, bearerToken, body != null ? JsonUtility.ToJson(body) : "{}", onDone);
        }

        public void LeaveZoneAsync(
            string zoneId,
            string bearerToken,
            LeaveZoneBodyDto body,
            Action<VpsHttpResponse, LeaveZoneResponseDto> onDone)
        {
            string path = $"/api/world/zones/{UnityWebRequest.EscapeURL(zoneId)}/leave";
            Send("POST", path, bearerToken, body != null ? JsonUtility.ToJson(body) : "{}", onDone);
        }

        private void Send<T>(string method, string path, string token, string jsonBody, Action<VpsHttpResponse, T> onDone) where T : class
        {
            var req = new VpsHttpRequest
            {
                Method = method,
                Url = _baseUrl + path,
                BearerToken = token,
                JsonBody = jsonBody
            };
            _transport.SendAsync(req, DefaultTimeoutSeconds, resp =>
            {
                T parsed = null;
                if (resp != null && !string.IsNullOrEmpty(resp.Body))
                {
                    try { parsed = JsonUtility.FromJson<T>(resp.Body); }
                    catch { parsed = null; }
                }
                onDone?.Invoke(resp ?? new VpsHttpResponse { Status = 0, Error = "no_response" }, parsed);
            });
        }
    }

    // =========================================================================
    // COMPONENTE 3D INTERAGÍVEL DE ITEM DESCARTADO NO CHÃO (OBEDECE VISUAL-GUARD)
    // =========================================================================
    /// <summary>
    /// Item físico 3D descartado pelo jogador (ou sincronizado de outro jogador online) no chão do mapa.
    /// - Implementa <see cref="IWorldInteractable"/> e garante visual 3D renderizável URP (modelo 3D real
    ///   via <see cref="Item3DModelResolver"/> ou mock 3D procedural via <see cref="Item3DMockFactory"/>),
    ///   cumprindo integralmente <c>docs/INTERACTABLE_VISUAL_GUARD.md</c>.
    /// - Inclui arco parabólico de queda + quique no piso, anel luminoso, feixe de raridade e luz pontual
    ///   para itens Raro+, além de <see cref="SphereCollider"/> trigger para coleta por clique ou <c>[F]</c>.
    /// </summary>
    public sealed class WorldGroundDropPickup3D : MonoBehaviour, IWorldInteractable
    {
        public float VisualSearchRadiusMeters => 0.85f;

        public GroundDropRecord Record { get; private set; }
        public string DropId => Record != null ? Record.DropId : string.Empty;
        public string ItemId => Record != null ? Record.ItemId : string.Empty;
        public int Quantity => Record != null ? Record.Quantity : 0;
        public ItemQuality Quality => Record != null ? Record.Quality : ItemQuality.Normal;
        public EquipmentRarityTier RarityTier => Record != null ? Record.RarityTier : EquipmentRarityTier.Normal;
        public string DisplayName { get; private set; } = string.Empty;
        public bool UsedProceduralMock { get; private set; }

        public bool IsCollected { get; private set; }
        public bool IsCollectingFlight { get; private set; }
        public bool IsClaimInFlight { get; set; }
        public bool HasLanded { get; private set; }
        public bool CanInteract => !IsCollected && !IsCollectingFlight && !IsClaimInFlight && Record != null;

        public Transform VisualPivot { get; private set; }
        public GameObject ModelRoot { get; private set; }
        public float PromptAnchorHeight { get; private set; } = 1.05f;

        private Vector3 _tossStartPos;
        private Vector3 _landPos;
        private float _tossDuration = 0.42f;
        private float _tossArcPeak = 0.96f;
        private float _tossElapsed;

        private Transform _collectTarget;
        private Vector3 _collectStartPos;
        private float _collectElapsed;
        private const float CollectFlightDuration = 0.18f;

        private GameObject _ringGo;
        private GameObject _beamGo;
        private GameObject _outerAuraGo;
        private ParticleSystem _rarityMotes;
        private Light _glowLight;
        private Material _ownedRingMat;
        private Material _ownedBeamMat;
        private Material _ownedOuterAuraMat;
        private Material _ownedMotesMat;
        private Color _accentColor = Color.white;
        private float _phase;
        private float _groundHaloDiameter = 1.45f;
        private float _innerVeilRadius = 0.48f;
        private float _innerVeilHeight = 1.85f;
        private float _outerVeilRadius = 0.68f;
        private float _outerVeilHeight = 2.18f;
        private float _lightBaseIntensity = 1.35f;

        public bool HasRadiantGlow => _ringGo != null && _beamGo != null && _outerAuraGo != null && _rarityMotes != null && _glowLight != null;

        public Color? PromptAccentColor => ResolvePromptAccent(RarityTier, ResolveCatalogItem(ItemId));

        private static ItemDefinition ResolveCatalogItem(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return null;
            string clean = itemId.Trim();
            return ItemCatalog.Get(clean) ?? ItemCatalog.Get(clean.ToLowerInvariant());
        }

        public void Configure(
            GroundDropRecord record,
            Vector3 tossStartPos,
            Vector3 landPos,
            float arcPeakHeight,
            float travelSeconds,
            int seed,
            bool skipTossAnimation = false)
        {
            Record = record != null ? record.Clone() : new GroundDropRecord();
            ItemDefinition def = ResolveCatalogItem(Record.ItemId);
            DisplayName = def != null && !string.IsNullOrWhiteSpace(def.Name) ? def.Name : Record.ItemId;
            _accentColor = ResolveRarityColor(Record.RarityTier, def);
            _phase = (seed & 0xFF) * 0.05f;

            _tossStartPos = tossStartPos;
            _landPos = landPos;
            _tossArcPeak = Mathf.Clamp(arcPeakHeight, 0.45f, 2.20f);
            _tossDuration = Mathf.Clamp(travelSeconds, 0.22f, 0.85f);
            _tossElapsed = skipTossAnimation ? _tossDuration : 0f;
            HasLanded = skipTossAnimation || !Application.isPlaying;

            transform.position = HasLanded ? landPos : tossStartPos;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            var pivotGo = new GameObject("GroundDropVisualPivot");
            pivotGo.transform.SetParent(transform, false);
            pivotGo.transform.localPosition = Vector3.zero;
            pivotGo.transform.localRotation = Quaternion.identity;
            VisualPivot = pivotGo.transform;

            ModelRoot = Item3DModelResolver.InstantiateItemVisual(def, Record.ItemId, VisualPivot, out ResolvedItem3DModel resolved);
            UsedProceduralMock = resolved.IsProceduralMock;

            if (ModelRoot != null && !resolved.IsProceduralMock && !string.IsNullOrEmpty(resolved.AssetKey))
            {
                bool boundPbr = EquipmentPbrMaterialBinder.ApplyExternalPbrOrPreserveNative(
                    ModelRoot,
                    resolved.ResourcePath ?? resolved.AssetKey);
                if (!boundPbr)
                    AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(ModelRoot, resolved.AssetKey);
            }

            // Garantia absoluta de conformidade com docs/INTERACTABLE_VISUAL_GUARD.md:
            // todo [F] precisa de malha + material URP renderizável sem erro.
            var visualCheck = ModelRoot != null
                ? InteractableVisualGuard.CheckOwnVisual(ModelRoot, requireActive: false)
                : new InteractableVisualCheck(false, "modelo nulo", null);
            if (!visualCheck.Ok)
            {
                if (ModelRoot != null)
                {
                    if (Application.isPlaying) Destroy(ModelRoot);
                    else DestroyImmediate(ModelRoot);
                }
                ModelRoot = Item3DMockFactory.CreateItemMock(def, Record.ItemId, VisualPivot);
                UsedProceduralMock = true;
            }

            float targetExtent = ResolveWorldExtentForItem(def, resolved.MockShape);
            NormalizeVisualOnGround(ModelRoot, targetExtent, hoverClearanceY: 0.14f);
            PromptAnchorHeight = Mathf.Clamp(targetExtent + 0.58f, 0.90f, 1.48f);

            ItemDropGlowProfile glowProfile = ItemDropGlowRules.ResolveForItem(Record.RarityTier, def);
            BuildRarityVfx(_accentColor, targetExtent, glowProfile);
            EnsureTriggerCollider(Mathf.Max(0.58f, targetExtent * 0.72f), 0.38f);
        }

        public void UpdateRecord(GroundDropRecord updated)
        {
            if (updated == null) return;
            Record = updated.Clone();
        }

        public string BuildPromptText(string viewerAccountId, double nowUnixSeconds, GameLanguage lang)
        {
            if (Record == null)
                return WorldGroundDropZoneRules.FormatPickupPrompt(DisplayName, Quantity, false, 0, lang);

            bool locked = !Record.CanBePickedUpBy(viewerAccountId, nowUnixSeconds, out GroundDropClaimFailure fail, out double remProt)
                && fail == GroundDropClaimFailure.OwnerProtected;
            int remSec = locked && !double.IsInfinity(remProt) ? Math.Max(1, (int)Math.Ceiling(remProt)) : 0;
            return WorldGroundDropZoneRules.FormatPickupPrompt(DisplayName, Record.Quantity, locked, remSec, lang);
        }

        public Vector3 GetPromptAnchorWorldPosition()
        {
            return transform.position + Vector3.up * PromptAnchorHeight;
        }

        public void ForceSettleImmediate()
        {
            _tossElapsed = _tossDuration;
            HasLanded = true;
            transform.position = _landPos;
            if (VisualPivot != null) VisualPivot.localPosition = Vector3.zero;
        }

        public void BeginCollectFlight(Transform collectorTransform)
        {
            if (IsCollected || IsCollectingFlight) return;
            IsCollected = true;
            IsCollectingFlight = true;
            IsClaimInFlight = false;
            _collectTarget = collectorTransform;
            _collectStartPos = transform.position;
            _collectElapsed = 0f;

            var col = GetComponent<Collider>();
            if (col != null) col.enabled = false;
            if (_rarityMotes != null)
            {
                _rarityMotes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                _rarityMotes.gameObject.SetActive(false);
            }
            if (_beamGo != null) _beamGo.SetActive(false);
            if (_outerAuraGo != null) _outerAuraGo.SetActive(false);
            if (_ringGo != null) _ringGo.SetActive(false);
            if (_glowLight != null) _glowLight.enabled = false;

            if (!Application.isPlaying || collectorTransform == null)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
            }
        }

        private void EnsureTriggerCollider(float radius, float centerY)
        {
            var col = GetComponent<SphereCollider>();
            if (col == null) col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = radius;
            col.center = new Vector3(0f, centerY, 0f);
        }

        private void BuildRarityVfx(Color color, float targetExtent, ItemDropGlowProfile profile)
        {
            _groundHaloDiameter = ItemDropGlowRules.ComputeEffectiveGroundHaloDiameter(profile, targetExtent);
            _innerVeilRadius = ItemDropGlowRules.ComputeEffectiveInnerVeilRadius(profile, targetExtent);
            _innerVeilHeight = profile.InnerVeilHeightMeters;
            _outerVeilRadius = _innerVeilRadius * profile.OuterVeilRadiusMultiplier;
            _outerVeilHeight = _innerVeilHeight * profile.OuterVeilHeightMultiplier;
            _lightBaseIntensity = profile.LightIntensity;

            Shader auraShader = WorldLootDrop3D.ResolveSobAuraShader();

            // 1) Halo radiante radial no chao (quad XZ compartilhado sem fisica)
            _ringGo = new GameObject("GroundDropRarityRing");
            _ringGo.transform.SetParent(transform, false);
            _ringGo.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            _ringGo.transform.localRotation = Quaternion.identity;
            _ringGo.transform.localScale = new Vector3(_groundHaloDiameter, 1f, _groundHaloDiameter);
            var ringMf = _ringGo.AddComponent<MeshFilter>();
            ringMf.sharedMesh = WorldLootDrop3D.GetSharedGroundQuadMesh();
            _ownedRingMat = WorldLootDrop3D.CreateItemRarityAuraMaterial(
                auraShader,
                "PD_GroundDropRing_" + DropId,
                color,
                profile,
                0f,
                profile.GroundHaloIntensity,
                0.48f,
                1.10f,
                0f,
                1.0f,
                _phase);
            var ringMr = _ringGo.AddComponent<MeshRenderer>();
            ringMr.sharedMaterial = _ownedRingMat;
            ringMr.shadowCastingMode = ShadowCastingMode.Off;
            ringMr.receiveShadows = false;

            // 2) Veu interno ascendente na cor da raridade
            _beamGo = new GameObject("GroundDropRarityAuraVeil");
            _beamGo.transform.SetParent(transform, false);
            _beamGo.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            _beamGo.transform.localScale = new Vector3(_innerVeilRadius, _innerVeilHeight, _innerVeilRadius);
            var innerMf = _beamGo.AddComponent<MeshFilter>();
            innerMf.sharedMesh = WorldLootDrop3D.GetSharedAuraVeilMesh();
            _ownedBeamMat = WorldLootDrop3D.CreateItemRarityAuraMaterial(
                auraShader,
                "PD_GroundDropInnerVeil_" + DropId,
                color,
                profile,
                1f,
                profile.InnerVeilIntensity,
                0.50f,
                1.35f,
                2.10f,
                1.10f,
                _phase);
            var innerMr = _beamGo.AddComponent<MeshRenderer>();
            innerMr.sharedMaterial = _ownedBeamMat;
            innerMr.shadowCastingMode = ShadowCastingMode.Off;
            innerMr.receiveShadows = false;

            // 3) Veu externo contra-rotativo envolvendo o item
            _outerAuraGo = new GameObject("GroundDropRarityOuterAura");
            _outerAuraGo.transform.SetParent(transform, false);
            _outerAuraGo.transform.localPosition = new Vector3(0f, 0.008f, 0f);
            _outerAuraGo.transform.localScale = new Vector3(_outerVeilRadius, _outerVeilHeight, _outerVeilRadius);
            var outerMf = _outerAuraGo.AddComponent<MeshFilter>();
            outerMf.sharedMesh = WorldLootDrop3D.GetSharedAuraVeilMesh();
            _ownedOuterAuraMat = WorldLootDrop3D.CreateItemRarityAuraMaterial(
                auraShader,
                "PD_GroundDropOuterVeil_" + DropId,
                color,
                profile,
                1f,
                profile.OuterVeilIntensity,
                0.22f,
                0.92f,
                -1.55f,
                1.30f,
                _phase + 1.3f);
            var outerMr = _outerAuraGo.AddComponent<MeshRenderer>();
            outerMr.sharedMaterial = _ownedOuterAuraMat;
            outerMr.shadowCastingMode = ShadowCastingMode.Off;
            outerMr.receiveShadows = false;

            // 4) Particulas luminosas suaves subindo na cor da raridade
            var motesGo = new GameObject("GroundDropRaritySoftMotes");
            motesGo.transform.SetParent(transform, false);
            motesGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            _rarityMotes = motesGo.AddComponent<ParticleSystem>();

            var main = _rarityMotes.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(profile.SparkLifetimeMin, profile.SparkLifetimeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(profile.SparkRiseSpeedMin, profile.SparkRiseSpeedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(profile.SparkSizeMinMeters, profile.SparkSizeMaxMeters);
            main.gravityModifier = -0.05f;
            main.maxParticles = profile.SparkMaxParticles;

            Color softBright = Color.Lerp(color, Color.white, 0.42f);
            Color softRich = new Color(color.r, color.g, color.b, 1f);
            main.startColor = new ParticleSystem.MinMaxGradient(softBright, softRich);

            var emission = _rarityMotes.emission;
            emission.enabled = true;
            emission.rateOverTime = profile.SparkEmissionRate;

            var shape = _rarityMotes.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = Mathf.Clamp(_innerVeilRadius * 0.92f, 0.28f, 0.78f);
            shape.radiusThickness = 0.85f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var colLife = _rarityMotes.colorOverLifetime;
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
                    new GradientAlphaKey(1.00f, 0.16f),
                    new GradientAlphaKey(0.80f, 0.62f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeLife = _rarityMotes.sizeOverLifetime;
            sizeLife.enabled = true;
            var sizeCurve = new AnimationCurve(
                new Keyframe(0.00f, 0.25f),
                new Keyframe(0.22f, 1.00f),
                new Keyframe(0.74f, 0.66f),
                new Keyframe(1.00f, 0.06f));
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var noise = _rarityMotes.noise;
            noise.enabled = true;
            noise.strength = 0.14f;
            noise.frequency = 1.05f;
            noise.scrollSpeed = 0.35f;
            noise.damping = true;

            _ownedMotesMat = WorldLootDrop3D.CreateItemRarityAuraMaterial(
                auraShader,
                "PD_GroundDropMotes_" + DropId,
                color,
                profile,
                2f,
                profile.SparkShaderIntensity,
                0.55f,
                1.0f,
                0f,
                1.0f,
                _phase);
            var psr = motesGo.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.renderMode = ParticleSystemRenderMode.Billboard;
                psr.sharedMaterial = _ownedMotesMat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                psr.sortingFudge = -0.2f;
            }

            // 5) Luz pontual radiante na cor da raridade (sempre criada para todos os tiers)
            var lightGo = new GameObject("GroundDropGlowLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, profile.LightHeightMeters, 0f);
            _glowLight = lightGo.AddComponent<Light>();
            _glowLight.type = LightType.Point;
            _glowLight.color = Color.Lerp(color, Color.white, 0.18f);
            _glowLight.range = profile.LightRangeMeters;
            _glowLight.intensity = _lightBaseIntensity;
            _glowLight.shadows = LightShadows.None;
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
                transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.14f, ease);
                if (u >= 1f)
                    Destroy(gameObject);
                return;
            }

            if (!HasLanded)
            {
                _tossElapsed += dt;
                float t01 = Mathf.Clamp01(_tossElapsed / _tossDuration);
                Vector3 flat = Vector3.Lerp(_tossStartPos, _landPos, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t01 / 0.85f)));
                float extraY = WorldLootDropRules.EvaluateParabolicBounceY(t01, 0.78f, _tossArcPeak, 0.20f);
                transform.position = new Vector3(flat.x, _landPos.y + extraY, flat.z);
                if (VisualPivot != null)
                    VisualPivot.Rotate(Vector3.up, 320f * dt, Space.Self);

                if (t01 >= 1f)
                {
                    HasLanded = true;
                    transform.position = _landPos;
                }
                return;
            }

            float t = Time.time + _phase;
            if (VisualPivot != null)
            {
                VisualPivot.localPosition = new Vector3(0f, Mathf.Sin(t * 2.4f) * 0.055f, 0f);
                VisualPivot.Rotate(Vector3.up, 48f * dt, Space.Self);
            }

            if (_ringGo != null)
            {
                float pulse = 1f + Mathf.Sin(t * 2.6f) * 0.08f;
                float d = _groundHaloDiameter * pulse;
                _ringGo.transform.localRotation = Quaternion.Euler(0f, t * 22f, 0f);
                _ringGo.transform.localScale = new Vector3(d, 1f, d);
            }

            float veilPulse = 1f + Mathf.Sin(t * 2.9f) * 0.055f;
            if (_beamGo != null)
                _beamGo.transform.localScale = new Vector3(_innerVeilRadius, _innerVeilHeight * veilPulse, _innerVeilRadius);
            if (_outerAuraGo != null)
                _outerAuraGo.transform.localScale = new Vector3(_outerVeilRadius, _outerVeilHeight * veilPulse, _outerVeilRadius);

            if (_glowLight != null)
                _glowLight.intensity = _lightBaseIntensity * (0.88f + 0.12f * Mathf.Sin(t * 3.0f));
        }

        private void OnDestroy()
        {
            DestroyOwnedMaterial(ref _ownedRingMat);
            DestroyOwnedMaterial(ref _ownedBeamMat);
            DestroyOwnedMaterial(ref _ownedOuterAuraMat);
            DestroyOwnedMaterial(ref _ownedMotesMat);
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

        private static void NormalizeVisualOnGround(GameObject model, float targetExtent, float hoverClearanceY)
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

        public static Color ResolvePromptAccent(EquipmentRarityTier tier)
        {
            return tier == EquipmentRarityTier.Normal
                ? new Color(0.96f, 0.97f, 1.00f, 1f)
                : ResolveRarityColor(tier);
        }

        public static Color ResolvePromptAccent(EquipmentRarityTier tier, ItemDefinition def)
        {
            if (def != null && def.IsHistorical)
                return new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            if (def != null && BossUniqueItemRules.IsBossExclusive(def))
                return new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 1f);
            return ResolvePromptAccent(tier);
        }

        public static Color ResolveRarityColor(EquipmentRarityTier tier)
        {
            if (tier == EquipmentRarityTier.BossUnique || (int)tier >= 7)
                return new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 1f); // Carmesim-Ouro Único de Chefe
            switch (tier)
            {
                case EquipmentRarityTier.Unique:         return new Color(1.00f, 0.84f, 0.22f, 1f);
                case EquipmentRarityTier.UltraLegendary: return new Color(1.00f, 0.54f, 0.20f, 1f);
                case EquipmentRarityTier.Legendary:      return new Color(0.98f, 0.76f, 0.28f, 1f);
                case EquipmentRarityTier.Epic:           return new Color(0.76f, 0.44f, 1.00f, 1f);
                case EquipmentRarityTier.Rare:           return new Color(0.30f, 0.80f, 1.00f, 1f);
                default:                                 return new Color(0.64f, 0.88f, 1.00f, 1f);
            }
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

    // =========================================================================
    // CONTROLADOR POR CENA DE ITENS DESCARTADOS NO CHÃO (OFFLINE + ONLINE SYNC)
    // =========================================================================
    /// <summary>
    /// Controlador por cena responsável por:
    /// 1) Receber itens/pilhas descartados no Inventário (<see cref="SplitCharacterModalPanel.DiscardInventoryItem"/>)
    ///    e lançá-los fisicamente em 3D no chão perto do herói (com modelo 3D real / mock 3D + feixe de raridade);
    /// 2) Manter os itens no chão enquanto o jogador permanecer no mapa atual, permitindo coleta de volta
    ///    ao inventário via tecla <c>[F]</c> (com modal AAA <see cref="WorldInteractPromptView"/>) ou clique direto;
    /// 3) Limpar/despawnar AUTOMATICAMENTE 100% dos itens locais no chão ao sair/trocar de mapa
    ///    (<see cref="SceneManager.sceneUnloaded"/>, <see cref="SceneManager.activeSceneChanged"/> e <see cref="OnDestroy"/>);
    /// 4) Sincronizar de forma limpa com o servidor autoritativo (<c>/api/world/zones/*</c>) quando online:
    ///    idempotência, proteção de dono (45s em zonas compartilhadas), anti-dupe single-winner e saída de zona.
    /// </summary>
    public sealed class WorldGroundDroppedItemsController : MonoBehaviour
    {
        public const float SharedZonePollIntervalSeconds = 3.5f;

        private static readonly Dictionary<int, WorldGroundDroppedItemsController> BySceneHandle =
            new Dictionary<int, WorldGroundDroppedItemsController>();
        private static readonly List<WorldGroundDroppedItemsController> ActiveControllers =
            new List<WorldGroundDroppedItemsController>(4);
        private static bool _sceneHooksInstalled;

        private readonly WorldGroundDropSystem _dropSystem = new WorldGroundDropSystem();
        private readonly List<WorldGroundDropPickup3D> _pickups = new List<WorldGroundDropPickup3D>(24);
        private readonly WorldInteractPromptView _interactPrompt = new WorldInteractPromptView();

        private Transform _container;
        private GameSession _session;
        private Transform _registeredHeroTransform;
        private Func<Vector3, float, float> _registeredGroundSampler;
        private Func<double> _unixClock = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

        private WorldGroundDropApiBridge _apiBridge;
        private Func<bool> _onlineEnabledProvider;
        private Func<string> _authTokenProvider;
        private Func<string> _accountIdProvider;

        private bool _hasSceneHandle;
        private int _sceneHandle;
        private string _sceneName = string.Empty;
        private string _zoneInstanceId = string.Empty;
        private bool _isPrivateInstance = true;
        private long _lastSyncedServerRevision;
        private float _nextPollAtUnscaledTime;
        private bool _pollInFlight;
        private bool _hasNotifiedZoneExit;
        private int _discardSequence;

        private const int MaxNearbyGroundCandidates = 24;
        private const float VerticalPickupToleranceMeters = 4.5f;

        private readonly List<WorldGroundDropPickup3D> _nearbyGroundScratch =
            new List<WorldGroundDropPickup3D>(MaxNearbyGroundCandidates);
        private readonly List<float> _nearbyDistSqScratch =
            new List<float>(MaxNearbyGroundCandidates);
        private readonly List<NearbyLootPromptEntry> _secondaryEntryScratch =
            new List<NearbyLootPromptEntry>(GroundLootLateralLayoutRules.MaxSecondaryRows);
        private readonly WorldGroundDropPickup3D[] _secondaryDropSlots =
            new WorldGroundDropPickup3D[GroundLootLateralLayoutRules.MaxSecondaryRows];
        private readonly Action[] _secondaryClickActions =
            new Action[GroundLootLateralLayoutRules.MaxSecondaryRows];
        private readonly WorldGroundDropPickup3D[] _curSecondaryDrops =
            new WorldGroundDropPickup3D[GroundLootLateralLayoutRules.MaxSecondaryRows];
        private readonly int[] _curSecondaryLockStates =
            new int[GroundLootLateralLayoutRules.MaxSecondaryRows];
        private readonly WorldGroundDropPickup3D[] _lastSecondaryDrops =
            new WorldGroundDropPickup3D[GroundLootLateralLayoutRules.MaxSecondaryRows];
        private readonly string[] _lastSecondaryDropIds =
            new string[GroundLootLateralLayoutRules.MaxSecondaryRows];
        private readonly int[] _lastSecondaryQuantities =
            new int[GroundLootLateralLayoutRules.MaxSecondaryRows];
        private readonly int[] _lastSecondaryLockStates =
            new int[GroundLootLateralLayoutRules.MaxSecondaryRows];

        private WorldGroundDropPickup3D _focusedPickup;
        private bool _hasCachedPromptState;
        private int _lastPromptSignature;
        private WorldGroundDropPickup3D _lastFocusedPromptDrop;
        private string _lastFocusedDropId = string.Empty;
        private int _lastFocusedQuantity;
        private int _lastFocusedLockState = -1;
        private Color? _lastFocusedAccent;
        private int _lastNearbyGroundCount;
        private int _lastSecondaryCount;
        private GameLanguage _lastPromptLang;
        private bool _lastUsingGamepad;
        private string _lastRawKeyGlyph = string.Empty;
        private string _lastPromptKeycap = "F";
        private string _lastFormattedPromptText = string.Empty;

        public WorldGroundDropSystem DropSystem => _dropSystem;
        public IReadOnlyList<WorldGroundDropPickup3D> ActivePickups => _pickups;
        public string ZoneInstanceId => _zoneInstanceId;
        public bool IsPrivateInstance => _isPrivateInstance;
        public int ActivePickupCount => _pickups.Count;
        public WorldGroundDropPickup3D FocusedPickup => _focusedPickup;

        public bool IsOnlineSyncEnabled =>
            _onlineEnabledProvider != null
                ? _onlineEnabledProvider()
                : (VpsAccountBackend.ActiveBackend != null && VpsAccountBackend.ActiveBackend.IsOnline);

        public string CurrentAccountId
        {
            get
            {
                if (_accountIdProvider != null)
                {
                    string custom = _accountIdProvider();
                    if (!string.IsNullOrWhiteSpace(custom)) return custom.Trim();
                }
                if (VpsAccountBackend.ActiveBackend != null && !string.IsNullOrWhiteSpace(VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId))
                    return VpsAccountBackend.ActiveBackend.ActiveRemoteAccountId.Trim();
                if (_session != null && !string.IsNullOrWhiteSpace(_session.ActiveAccountId))
                    return _session.ActiveAccountId.Trim();
                return "local_player";
            }
        }

        private string CurrentBearerToken =>
            _authTokenProvider != null
                ? _authTokenProvider()
                : (VpsAccountBackend.ActiveBackend != null ? VpsAccountBackend.ActiveBackend.ActivePlayToken : null);

        private double NowUnixSeconds => _unixClock != null ? _unixClock() : (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticRegistry()
        {
            BySceneHandle.Clear();
            ActiveControllers.Clear();
            if (_sceneHooksInstalled)
            {
                SceneManager.sceneUnloaded -= OnGlobalSceneUnloaded;
                SceneManager.activeSceneChanged -= OnGlobalActiveSceneChanged;
                _sceneHooksInstalled = false;
            }
        }

        private static void EnsureGlobalSceneHooks()
        {
            if (_sceneHooksInstalled) return;
            _sceneHooksInstalled = true;
            SceneManager.sceneUnloaded += OnGlobalSceneUnloaded;
            SceneManager.activeSceneChanged += OnGlobalActiveSceneChanged;
        }

        private static void OnGlobalSceneUnloaded(Scene unloadedScene)
        {
            if (!unloadedScene.IsValid()) return;
            var ctrl = FindForScene(unloadedScene);
            if (ctrl != null)
                ctrl.ClearAllGroundDropsForMapExit();
        }

        private static void OnGlobalActiveSceneChanged(Scene previousScene, Scene nextScene)
        {
            if (!previousScene.IsValid() || previousScene.handle.LegacyHandle() == nextScene.handle.LegacyHandle()) return;
            var ctrl = FindForScene(previousScene);
            if (ctrl != null)
                ctrl.ClearAllGroundDropsForMapExit();
        }

        public static WorldGroundDroppedItemsController FindForSceneHandle(int handle)
        {
            if (handle == 0) return null;
            return BySceneHandle.TryGetValue(handle, out var ctrl) && ctrl != null ? ctrl : null;
        }

        public static WorldGroundDroppedItemsController FindForScene(Scene scene)
        {
            if (!scene.IsValid()) return null;
            int handle = scene.handle.LegacyHandle();
            var cached = FindForSceneHandle(handle);
            if (cached != null) return cached;

            for (int i = ActiveControllers.Count - 1; i >= 0; i--)
            {
                var candidate = ActiveControllers[i];
                if (candidate == null)
                {
                    ActiveControllers.RemoveAt(i);
                    continue;
                }
                if (candidate.gameObject.scene.handle.LegacyHandle() == handle)
                {
                    candidate.RegisterForSceneHandle(handle);
                    return candidate;
                }
            }
            return null;
        }

        public static WorldGroundDroppedItemsController EnsureForScene(Scene scene, GameSession session = null)
        {
            EnsureGlobalSceneHooks();
            if (!scene.IsValid())
                scene = SceneManager.GetActiveScene();

            var existing = FindForScene(scene);
            if (existing != null)
            {
                if (session != null) existing.BindSession(session);
                return existing;
            }

            var go = new GameObject("WorldGroundDroppedItemsController");
            if (scene.IsValid())
                SceneManager.MoveGameObjectToScene(go, scene);

            var ctrl = go.AddComponent<WorldGroundDroppedItemsController>();
            ctrl.EnsureContainer();
            Scene boundScene = go.scene.IsValid() ? go.scene : scene;
            if (boundScene.IsValid())
                ctrl.InitializeZoneForScene(boundScene);
            if (session != null)
                ctrl.BindSession(session);
            return ctrl;
        }

        /// <summary>
        /// Ponto de entrada chamado pelo botão "Descartar" do Inventário (<see cref="SplitCharacterModalPanel"/>).
        /// Remove-se o item da mochila antes (ou atomicamente) e este método materializa o item 3D no chão
        /// na cena ativa, com sincronização online opcional e limpeza garantida ao sair do mapa.
        /// </summary>
        public static WorldGroundDropPickup3D DropDiscardedItemForActiveScene(
            string itemId,
            int quantity,
            ItemQuality quality,
            GameSession session,
            Action<string> onToast = null)
        {
            if (string.IsNullOrWhiteSpace(itemId) || quantity <= 0)
                return null;

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
                return null;

            var ctrl = EnsureForScene(activeScene, session);
            if (ctrl == null) return null;
            return ctrl.SpawnDiscardedItemDrop(itemId, quantity, quality, onToast);
        }

        public void BindSession(GameSession session)
        {
            if (session == null) return;
            _session = session;
            RefreshZoneIdentity();
        }

        public void RegisterHeroAnchor(Transform heroTransform, Func<Vector3, float, float> groundSampler = null)
        {
            _registeredHeroTransform = heroTransform;
            if (groundSampler != null)
                _registeredGroundSampler = groundSampler;
        }

        /// <summary>Configura transporte HTTP, clock e overrides de rede (ideal para testes e integração online).</summary>
        public void ConfigureOnlineBridge(
            WorldGroundDropApiBridge apiBridge,
            Func<bool> onlineEnabledProvider,
            Func<string> authTokenProvider,
            Func<string> accountIdProvider,
            bool? isPrivateInstanceOverride = null,
            string zoneInstanceIdOverride = null,
            Func<double> unixClock = null)
        {
            _apiBridge = apiBridge;
            _onlineEnabledProvider = onlineEnabledProvider;
            _authTokenProvider = authTokenProvider;
            _accountIdProvider = accountIdProvider;
            if (unixClock != null) _unixClock = unixClock;

            if (isPrivateInstanceOverride.HasValue)
                _isPrivateInstance = isPrivateInstanceOverride.Value;
            if (!string.IsNullOrWhiteSpace(zoneInstanceIdOverride))
                _zoneInstanceId = zoneInstanceIdOverride.Trim();
            else
                RefreshZoneIdentity();
        }

        private void Awake()
        {
            EnsureGlobalSceneHooks();
            if (!ActiveControllers.Contains(this))
                ActiveControllers.Add(this);
            EnsureContainer();
            if (gameObject.scene.IsValid())
                InitializeZoneForScene(gameObject.scene);
        }

        private void OnDestroy()
        {
            ClearAllGroundDropsForMapExit();
            ActiveControllers.Remove(this);
            if (_hasSceneHandle && BySceneHandle.TryGetValue(_sceneHandle, out var cur) && cur == this)
                BySceneHandle.Remove(_sceneHandle);
            _hasSceneHandle = false;
        }

        private void InitializeZoneForScene(Scene scene)
        {
            RegisterForSceneHandle(scene.handle.LegacyHandle());
            _sceneName = string.IsNullOrWhiteSpace(scene.name) ? "ActiveScene" : scene.name;
            RefreshZoneIdentity();
        }

        private void RefreshZoneIdentity()
        {
            string sceneName = !string.IsNullOrWhiteSpace(_sceneName)
                ? _sceneName
                : (gameObject.scene.IsValid() && !string.IsNullOrWhiteSpace(gameObject.scene.name)
                    ? gameObject.scene.name
                    : "ActiveScene");
            _sceneName = sceneName;

            bool online = IsOnlineSyncEnabled;
            _isPrivateInstance = !online || !WorldGroundDropZoneRules.IsSharedPublicScene(sceneName);
            _zoneInstanceId = WorldGroundDropZoneRules.BuildZoneInstanceId(sceneName, CurrentAccountId, _isPrivateInstance);
            _dropSystem.RegisterPlayerInZone(_zoneInstanceId, CurrentAccountId, _isPrivateInstance);
        }

        private void RegisterForSceneHandle(int handle)
        {
            if (_hasSceneHandle && _sceneHandle != handle
                && BySceneHandle.TryGetValue(_sceneHandle, out var prev) && prev == this)
            {
                BySceneHandle.Remove(_sceneHandle);
            }
            _sceneHandle = handle;
            _hasSceneHandle = true;
            BySceneHandle[handle] = this;
        }

        private void EnsureContainer()
        {
            if (_container != null) return;
            var rootGo = new GameObject("WorldGroundDroppedItemsRoot");
            rootGo.transform.SetParent(transform, false);
            _container = rootGo.transform;
        }

        private WorldGroundDropApiBridge ResolveApiBridge()
        {
            if (_apiBridge != null) return _apiBridge;
            string baseUrl = VpsAccountBackend.ActiveBackend != null
                ? VpsAccountBackend.ActiveBackend.ActiveApiBaseUrl
                : BackendEndpointConfig.ResolveApiBaseUrl();
            _apiBridge = new WorldGroundDropApiBridge(baseUrl, new UnityWebRequestVpsTransport());
            return _apiBridge;
        }

        private GameSession ResolveSession()
        {
            if (_session != null) return _session;
            if (KharDunSceneRuntimeController.SharedPhase1Session != null)
            {
                _session = KharDunSceneRuntimeController.SharedPhase1Session;
                return _session;
            }
            var kd = FindFirstObjectByType<KharDunSceneRuntimeController>();
            if (kd != null && kd.Session != null) { _session = kd.Session; return _session; }
            var boot = FindFirstObjectByType<GameBootstrapController>();
            if (boot != null && boot.Session != null) { _session = boot.Session; return _session; }
            var vmSession = TryReadVaelMoraRuntimeProperty<GameSession>("Session");
            if (vmSession != null) { _session = vmSession; return _session; }
            return null;
        }

        private static System.Type _cachedVaelMoraCtrlType;
        private static bool _vaelMoraTypeResolved;

        private static T TryReadVaelMoraRuntimeProperty<T>(string propertyName) where T : class
        {
            if (!_vaelMoraTypeResolved)
            {
                _vaelMoraTypeResolved = true;
                _cachedVaelMoraCtrlType = System.Type.GetType(
                    "PlanetDiscover.Presentation.VaelMora.VaelMoraSceneRuntimeController, PlanetDiscover.VaelMora");
            }
            if (_cachedVaelMoraCtrlType == null) return null;
            var obj = FindFirstObjectByType(_cachedVaelMoraCtrlType);
            if (obj == null) return null;
            var prop = _cachedVaelMoraCtrlType.GetProperty(propertyName,
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            return prop != null ? prop.GetValue(obj) as T : null;
        }

        private Transform ResolveHeroTransform()
        {
            if (_registeredHeroTransform != null && _registeredHeroTransform.gameObject.activeInHierarchy)
                return _registeredHeroTransform;

            var kd = FindFirstObjectByType<KharDunSceneRuntimeController>();
            if (kd != null && kd.HeroTransform != null) { _registeredHeroTransform = kd.HeroTransform; return _registeredHeroTransform; }

            var vmHero = TryReadVaelMoraRuntimeProperty<Transform>("Hero");
            if (vmHero != null) { _registeredHeroTransform = vmHero; return _registeredHeroTransform; }

            var ms = FindFirstObjectByType<MotherShipInteriorRuntimeController>();
            if (ms != null && ms.HeroTransform != null) { _registeredHeroTransform = ms.HeroTransform; return _registeredHeroTransform; }

            var hangar = FindFirstObjectByType<HangarInteriorRuntimeController>();
            if (hangar != null && hangar.HeroTransform != null) { _registeredHeroTransform = hangar.HeroTransform; return _registeredHeroTransform; }

            var an = FindFirstObjectByType<AureaNexoRuntimeController>();
            if (an != null && an.HeroTransform != null) { _registeredHeroTransform = an.HeroTransform; return _registeredHeroTransform; }

            var dream = FindFirstObjectByType<DreamWorldSceneRuntimeController>();
            if (dream != null && dream.Hero != null) { _registeredHeroTransform = dream.Hero; return _registeredHeroTransform; }

            var boot = FindFirstObjectByType<GameBootstrapController>();
            if (boot != null && boot.LiveHeroTransform != null) { _registeredHeroTransform = boot.LiveHeroTransform; return _registeredHeroTransform; }

            return null;
        }

        private Vector3 ResolveHeroOriginAndForward(out Vector3 forward)
        {
            Transform hero = ResolveHeroTransform();
            if (hero != null)
            {
                Vector3 fwd = hero.forward;
                fwd.y = 0f;
                forward = fwd.sqrMagnitude > 0.001f ? fwd.normalized : Vector3.forward;
                return hero.position;
            }

            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 fwd = cam.transform.forward;
                fwd.y = 0f;
                forward = fwd.sqrMagnitude > 0.001f ? fwd.normalized : Vector3.forward;
                return cam.transform.position + forward * 2.5f;
            }

            forward = Vector3.forward;
            return Vector3.zero;
        }

        private Vector3 ResolveGroundedPoint(Vector3 origin, float offsetX, float offsetZ, Transform ignoreHero)
        {
            Vector3 candidate = new Vector3(origin.x + offsetX, origin.y, origin.z + offsetZ);
            if (_registeredGroundSampler != null)
            {
                candidate.y = _registeredGroundSampler(candidate, origin.y);
                return candidate;
            }

            candidate.y = HeroRuntimeSpawnAndLocomotion.SampleGroundY(candidate, origin.y, ignoreHero);
            return candidate;
        }

        /// <summary>
        /// Spawna o item/pilha descartado fisicamente no chão perto do herói, registra no
        /// <see cref="WorldGroundDropSystem"/> e dispara a sincronização online quando conectado.
        /// </summary>
        public WorldGroundDropPickup3D SpawnDiscardedItemDrop(
            string itemId,
            int quantity,
            ItemQuality quality = ItemQuality.Normal,
            Action<string> onToast = null,
            Vector3? explicitOrigin = null,
            Vector3? explicitForward = null)
        {
            if (string.IsNullOrWhiteSpace(itemId) || quantity <= 0)
                return null;

            EnsureContainer();
            if (string.IsNullOrWhiteSpace(_zoneInstanceId))
                RefreshZoneIdentity();
            _hasNotifiedZoneExit = false;

            Transform hero = ResolveHeroTransform();
            Vector3 fwd;
            Vector3 origin;
            if (explicitOrigin.HasValue)
            {
                origin = explicitOrigin.Value;
                fwd = explicitForward.HasValue && explicitForward.Value.sqrMagnitude > 0.001f
                    ? new Vector3(explicitForward.Value.x, 0f, explicitForward.Value.z).normalized
                    : Vector3.forward;
            }
            else
            {
                origin = ResolveHeroOriginAndForward(out fwd);
            }

            DropScatterOffset scatter = WorldGroundDropZoneRules.ComputeHeroDiscardLandingOffset(fwd.x, fwd.z, _discardSequence++);
            Vector3 landPos = ResolveGroundedPoint(origin, scatter.X, scatter.Z, hero);
            Vector3 tossStart = origin + Vector3.up * 0.95f;

            string accountId = CurrentAccountId;
            string heroDisplayName = ResolveHeroDisplayName();
            string idemKey = $"discard:{accountId}:{Guid.NewGuid():N}";
            double nowUnix = NowUnixSeconds;

            var req = new GroundDropCreateRequest
            {
                IdempotencyKey = idemKey,
                ZoneInstanceId = _zoneInstanceId,
                SceneName = _sceneName,
                IsPrivateInstance = _isPrivateInstance,
                OwnerAccountId = accountId,
                OwnerDisplayName = heroDisplayName,
                ItemId = itemId.Trim(),
                Quantity = quantity,
                Quality = quality,
                Source = GroundDropSourceKind.PlayerDiscard,
                Position = new WorldDropPosition(landPos.x, landPos.y, landPos.z),
                OwnerProtectionSecondsOverride = _isPrivateInstance ? 0.0 : WorldGroundDropZoneRules.DefaultOwnerProtectionSeconds,
                MaxTtlSecondsOverride = _isPrivateInstance
                    ? WorldGroundDropZoneRules.OfflinePrivateStayUntilExitTtlSeconds
                    : WorldGroundDropZoneRules.DefaultSharedZoneMaxTtlSeconds
            };

            GroundDropCreateResult created = _dropSystem.TryCreateDrop(req, nowUnix);
            if (!created.Ok || created.Drop == null)
            {
                onToast?.Invoke(created.Message);
                return null;
            }

            WorldGroundDropPickup3D pickup = InstantiateVisualPickup(created.Drop, tossStart, landPos, scatter.ArcPeakHeight, scatter.TravelSeconds, skipToss: false);

            // Sincronização online assíncrona com o servidor autoritativo (/api/world/zones/:zoneId/drops)
            if (IsOnlineSyncEnabled && !string.IsNullOrEmpty(CurrentBearerToken))
            {
                string localTempDropId = created.Drop.DropId;
                var body = new CreateGroundDropBodyDto
                {
                    itemId = created.Drop.ItemId,
                    quantity = created.Drop.Quantity,
                    quality = (int)created.Drop.Quality,
                    rarityTier = (int)created.Drop.RarityTier,
                    sceneName = _sceneName,
                    isPrivateInstance = _isPrivateInstance,
                    pos = new GroundDropPosDto { x = landPos.x, y = landPos.y, z = landPos.z },
                    idempotencyKey = idemKey,
                    ownerProtectionSeconds = created.Drop.OwnerProtectionSeconds,
                    maxTtlSeconds = created.Drop.MaxTtlSeconds,
                    ownerDisplayName = heroDisplayName,
                    sourceKind = "player_discard"
                };

                ResolveApiBridge().CreateDropAsync(_zoneInstanceId, CurrentBearerToken, body, (resp, dto) =>
                {
                    if (this == null || pickup == null) return;
                    if (resp != null && resp.Status >= 200 && resp.Status < 300 && dto != null && dto.ok && dto.drop != null)
                    {
                        GroundDropRecord canonical = dto.drop.ToCoreRecord();
                        if (!string.Equals(canonical.DropId, localTempDropId, StringComparison.OrdinalIgnoreCase))
                        {
                            // Reconcilia o DropId local com o UUID autoritativo do servidor
                            _dropSystem.TryClaimDrop(_zoneInstanceId, localTempDropId, accountId, NowUnixSeconds);
                            _dropSystem.TryCreateDrop(new GroundDropCreateRequest
                            {
                                DropId = canonical.DropId,
                                IdempotencyKey = canonical.IdempotencyKey,
                                ZoneInstanceId = _zoneInstanceId,
                                SceneName = canonical.SceneName,
                                IsPrivateInstance = canonical.IsPrivateInstance,
                                OwnerAccountId = canonical.OwnerAccountId,
                                OwnerDisplayName = canonical.OwnerDisplayName,
                                ItemId = canonical.ItemId,
                                Quantity = canonical.Quantity,
                                Quality = canonical.Quality,
                                RarityTierOverride = canonical.RarityTier,
                                Source = canonical.Source,
                                Position = canonical.Position,
                                OwnerProtectionSecondsOverride = canonical.OwnerProtectionSeconds,
                                MaxTtlSecondsOverride = canonical.MaxTtlSeconds
                            }, canonical.CreatedAtUnixSeconds > 0.0 ? canonical.CreatedAtUnixSeconds : NowUnixSeconds);
                        }
                        pickup.UpdateRecord(canonical);
                        if (dto.revision > _lastSyncedServerRevision)
                            _lastSyncedServerRevision = dto.revision;
                    }
                });
            }

            return pickup;
        }

        private WorldGroundDropPickup3D InstantiateVisualPickup(
            GroundDropRecord record,
            Vector3 tossStart,
            Vector3 landPos,
            float arcPeak,
            float travelSec,
            bool skipToss)
        {
            EnsureContainer();
            PruneNullPickups();

            var go = new GameObject($"GroundDrop_{record.ItemId}_{record.DropId.Substring(0, Math.Min(8, record.DropId.Length))}");
            go.transform.SetParent(_container, false);
            var pickup = go.AddComponent<WorldGroundDropPickup3D>();
            int seed = unchecked((record.DropId?.GetHashCode() ?? 17) ^ (_discardSequence * 7919));
            pickup.Configure(record, tossStart, landPos, arcPeak, travelSec, seed, skipTossAnimation: skipToss);
            _pickups.Add(pickup);

            // Trava obrigatória: docs/INTERACTABLE_VISUAL_GUARD.md
            InteractableVisualGuard.VerifyRuntime(pickup.gameObject, "WorldGroundDropPickup3D");
            return pickup;
        }

        public WorldGroundDropPickup3D FindNearestPickup(Vector3 heroPos, float maxRadiusMeters = WorldGroundDropZoneRules.DefaultInteractRangeMeters)
        {
            PruneNullPickups();
            WorldGroundDropPickup3D best = null;
            float bestDistSq = maxRadiusMeters * maxRadiusMeters;

            for (int i = 0; i < _pickups.Count; i++)
            {
                var p = _pickups[i];
                if (p == null || !p.CanInteract || !p.gameObject.activeInHierarchy) continue;
                Vector3 pos = p.transform.position;
                if (Mathf.Abs(pos.y - heroPos.y) > 4.5f) continue;
                float dx = pos.x - heroPos.x;
                float dz = pos.z - heroPos.z;
                float dSq = dx * dx + dz * dz;
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    best = p;
                }
            }
            return best;
        }

        public bool TryPickupNearest(
            Vector3 heroPos,
            Transform collectorTransform,
            GameSession session,
            Action<string> onToast = null,
            float maxRadiusMeters = WorldGroundDropZoneRules.DefaultInteractRangeMeters)
        {
            var nearest = FindNearestPickup(heroPos, maxRadiusMeters);
            if (nearest == null) return false;
            return TryPickupDrop(nearest, session, collectorTransform, onToast);
        }

        /// <summary>
        /// Tenta coletar um drop 3D específico do chão de volta para o inventário.
        /// No modo offline, executa claim atômico local em <see cref="WorldGroundDropSystem.TryPickupToInventory"/>.
        /// No modo online, envia claim autoritativo ao servidor (anti-dupe single-winner) e só credita
        /// na mochila quando o servidor confirma 200 OK.
        /// </summary>
        public bool TryPickupDrop(
            WorldGroundDropPickup3D pickup,
            GameSession session,
            Transform collectorTransform,
            Action<string> onToast = null)
        {
            if (pickup == null || !pickup.CanInteract || pickup.Record == null)
                return false;

            session = session ?? ResolveSession();
            if (session == null || session.Inventory == null)
                return false;

            string accountId = CurrentAccountId;
            double nowUnix = NowUnixSeconds;
            Vector3 heroPos = collectorTransform != null ? collectorTransform.position : pickup.transform.position;
            var heroDropPos = new WorldDropPosition(heroPos.x, heroPos.y, heroPos.z);

            // Modo Online com Bearer válido -> Claim autoritativo no servidor (anti-dupe!)
            if (IsOnlineSyncEnabled && !string.IsNullOrEmpty(CurrentBearerToken))
            {
                // Pré-validação local de capacidade/peso (sem mutar inventário) para evitar claim desperdiçado com bolsa cheia
                if (!CanInventoryAcceptItemPreview(session.Inventory, pickup.ItemId, pickup.Quantity, out InventoryRejectReason previewReject))
                {
                    EmitInventoryRejectToast(session, pickup.DisplayName, previewReject, onToast);
                    return false;
                }

                pickup.IsClaimInFlight = true;
                var claimBody = new ClaimGroundDropBodyDto
                {
                    claimerPos = new GroundDropPosDto { x = heroPos.x, y = heroPos.y, z = heroPos.z },
                    maxRangeMeters = WorldGroundDropZoneRules.MaxAuthoritativeClaimRangeMeters
                };

                ResolveApiBridge().ClaimDropAsync(_zoneInstanceId, pickup.DropId, CurrentBearerToken, claimBody, (resp, dto) =>
                {
                    if (this == null || pickup == null) return;

                    if (resp != null && resp.Status == 200 && dto != null && dto.ok && dto.drop != null)
                    {
                        GroundDropRecord claimed = dto.drop.ToCoreRecord();
                        if (session.Inventory.TryAddItemWithReason(claimed.ItemId, claimed.Quantity, out InventoryRejectReason lateReject, claimed.Quality))
                        {
                            _dropSystem.TryClaimDrop(_zoneInstanceId, pickup.DropId, accountId, NowUnixSeconds);
                            CompleteLocalPickupPresentation(pickup, session, collectorTransform);
                        }
                        else
                        {
                            // Claim atômico já foi confirmado pelo servidor: nunca perca o item; envie para OverflowMailbox.
                            if (session.TryAddItemOrOverflow(claimed.ItemId, claimed.Quantity, out _, out int overflowed, claimed.Quality))
                            {
                                _dropSystem.TryClaimDrop(_zoneInstanceId, pickup.DropId, accountId, NowUnixSeconds);
                                CompleteLocalPickupPresentation(pickup, session, collectorTransform);
                                if (overflowed > 0)
                                {
                                    onToast?.Invoke(PlanetDiscover.Core.Localization.SpaceLootLocalizationCatalog.FormatOverflowWarning(
                                        session.ActiveLanguage,
                                        overflowed));
                                }
                            }
                            else
                            {
                                pickup.IsClaimInFlight = false;
                                EmitInventoryRejectToast(session, pickup.DisplayName, lateReject, onToast);
                            }
                        }
                        return;
                    }

                    // Rede offline inesperada: fallback local APENAS em instância privada (nunca em zona pública compartilhada -> anti-dupe!)
                    if (resp != null && resp.ShouldFallbackOffline && _isPrivateInstance)
                    {
                        pickup.IsClaimInFlight = false;
                        ExecuteOfflineAtomicPickup(pickup, session, collectorTransform, accountId, NowUnixSeconds, heroDropPos, onToast);
                        return;
                    }

                    string code = dto?.code ?? string.Empty;
                    if (resp != null && (resp.Status == 409 || resp.Status == 410 || code == "already_claimed" || code == "expired" || code == "zone_cleared"))
                    {
                        RemovePickupImmediate(pickup);
                        string goneMsg = !string.IsNullOrWhiteSpace(dto?.error)
                            ? dto.error
                            : LocalizationCatalog.T("Este item não está mais disponível no chão.", "This item is no longer on the ground.", session.ActiveLanguage);
                        onToast?.Invoke(goneMsg);
                        return;
                    }

                    pickup.IsClaimInFlight = false;
                    string errMsg = !string.IsNullOrWhiteSpace(dto?.error)
                        ? dto.error
                        : LocalizationCatalog.T("Não foi possível coletar o item agora.", "Could not pick up the item right now.", session.ActiveLanguage);
                    onToast?.Invoke(errMsg);
                });
                return true;
            }

            // Modo Offline / Local Privado -> Claim atômico direto no WorldGroundDropSystem
            return ExecuteOfflineAtomicPickup(pickup, session, collectorTransform, accountId, nowUnix, heroDropPos, onToast);
        }

        private bool ExecuteOfflineAtomicPickup(
            WorldGroundDropPickup3D pickup,
            GameSession session,
            Transform collectorTransform,
            string accountId,
            double nowUnix,
            WorldDropPosition heroDropPos,
            Action<string> onToast)
        {
            GroundDropClaimResult res = _dropSystem.TryPickupToInventory(
                session.Inventory,
                _zoneInstanceId,
                pickup.DropId,
                accountId,
                nowUnix,
                heroDropPos,
                WorldGroundDropZoneRules.DefaultClickPickupRangeMeters);

            if (!res.Ok)
            {
                if (res.Failure == GroundDropClaimFailure.InventoryRejected)
                    EmitInventoryRejectToast(session, pickup.DisplayName, res.InventoryRejectReason, onToast);
                else if (res.Failure == GroundDropClaimFailure.AlreadyClaimed || res.Failure == GroundDropClaimFailure.Expired || res.Failure == GroundDropClaimFailure.NotFound)
                {
                    RemovePickupImmediate(pickup);
                    onToast?.Invoke(res.Message);
                }
                else
                {
                    onToast?.Invoke(res.Message);
                }
                return false;
            }

            CompleteLocalPickupPresentation(pickup, session, collectorTransform);
            return true;
        }

        private void CompleteLocalPickupPresentation(
            WorldGroundDropPickup3D pickup,
            GameSession session,
            Transform collectorTransform)
        {
            session.NotifyStateChanged();

            if (Application.isPlaying)
            {
                Vector3 popupPos = (collectorTransform != null ? collectorTransform.position : pickup.transform.position) + Vector3.up * 2.15f;
                string qtyLabel = pickup.Quantity > 1 ? $"×{pickup.Quantity} " : string.Empty;
                FloatingDamageNumberSystem.SpawnDiscreetNotice(popupPos, $"+{qtyLabel}{pickup.DisplayName}");
            }

            _pickups.Remove(pickup);
            if (_focusedPickup == pickup)
                _focusedPickup = null;
            pickup.BeginCollectFlight(collectorTransform);
        }

        /// <summary>
        /// Permite clicar diretamente sobre um item 3D descartado no chão para pegá-lo de volta.
        /// </summary>
        public bool TryHandleMouseClick(
            Camera cam,
            Vector2 screenPos,
            Vector3 heroPos,
            Transform collectorTransform,
            GameSession session,
            Action<string> onToast = null,
            float maxPickupRadiusMeters = WorldGroundDropZoneRules.DefaultClickPickupRangeMeters)
        {
            if (cam == null || _pickups.Count == 0) return false;
            Ray ray = cam.ScreenPointToRay(screenPos);
            var hits = Physics.RaycastAll(ray, 150f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            if (hits == null || hits.Length == 0) return false;

            WorldGroundDropPickup3D bestHit = null;
            float bestRayDist = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                var pickup = col.GetComponentInParent<WorldGroundDropPickup3D>();
                if (pickup == null || !pickup.CanInteract) continue;
                if (hits[i].distance < bestRayDist)
                {
                    bestRayDist = hits[i].distance;
                    bestHit = pickup;
                }
            }

            if (bestHit == null) return false;
            float flatDist = Vector2.Distance(
                new Vector2(heroPos.x, heroPos.z),
                new Vector2(bestHit.transform.position.x, bestHit.transform.position.z));
            if (flatDist > maxPickupRadiusMeters)
                return false;

            return TryPickupDrop(bestHit, session, collectorTransform, onToast);
        }

        /// <summary>
        /// Limpa/despawna IMEDIATAMENTE 100% dos itens descartados no chão ao sair ou trocar de mapa,
        /// aplicando as regras de instância privada vs zona online compartilhada e notificando o servidor.
        /// </summary>
        public int ClearAllGroundDropsForMapExit()
        {
            int destroyedVisuals = 0;
            for (int i = 0; i < _pickups.Count; i++)
            {
                var p = _pickups[i];
                if (p == null) continue;
                destroyedVisuals++;
                if (Application.isPlaying) Destroy(p.gameObject);
                else DestroyImmediate(p.gameObject);
            }
            _pickups.Clear();
            _focusedPickup = null;
            ResetLateralPromptCache();
            _interactPrompt.Dispose();

            int clearedCore = 0;
            if (!string.IsNullOrWhiteSpace(_zoneInstanceId))
            {
                _dropSystem.HandlePlayerLeaveZone(_zoneInstanceId, CurrentAccountId, NowUnixSeconds);
                clearedCore = _dropSystem.ClearZoneDrops(_zoneInstanceId);

                if (!_hasNotifiedZoneExit && IsOnlineSyncEnabled && !string.IsNullOrEmpty(CurrentBearerToken))
                {
                    _hasNotifiedZoneExit = true;
                    ResolveApiBridge().LeaveZoneAsync(
                        _zoneInstanceId,
                        CurrentBearerToken,
                        new LeaveZoneBodyDto { isPrivateInstance = _isPrivateInstance, clearOwnerDrops = false },
                        onDone: null);
                }
            }

            return Math.Max(destroyedVisuals, clearedCore);
        }

        /// <summary>
        /// Sincroniza os drops ativos da zona compartilhada online a partir do servidor (spawna drops de outros
        /// jogadores e remove os que já foram coletados/expirados).
        /// </summary>
        public void SyncZoneDropsFromServerAsync()
        {
            if (_pollInFlight || !IsOnlineSyncEnabled || string.IsNullOrEmpty(CurrentBearerToken) || string.IsNullOrWhiteSpace(_zoneInstanceId))
                return;

            _pollInFlight = true;
            ResolveApiBridge().ListZoneDropsAsync(_zoneInstanceId, CurrentBearerToken, _isPrivateInstance, _lastSyncedServerRevision, (resp, dto) =>
            {
                _pollInFlight = false;
                if (this == null || resp == null || resp.Status != 200 || dto == null || !dto.ok)
                    return;

                var authoritative = new List<GroundDropRecord>(dto.drops != null ? dto.drops.Count : 0);
                if (dto.drops != null)
                {
                    for (int i = 0; i < dto.drops.Count; i++)
                    {
                        if (dto.drops[i] == null) continue;
                        authoritative.Add(dto.drops[i].ToCoreRecord());
                    }
                }
                ReconcileVisualsWithAuthoritativeList(authoritative, dto.revision);
            });
        }

        /// <summary>
        /// Reconcilia os GameObjects 3D locais com uma lista autoritativa do servidor (usado tanto pelo polling
        /// online quanto por testes automatizados).
        /// </summary>
        public void ReconcileVisualsWithAuthoritativeList(IList<GroundDropRecord> authoritativeDrops, long serverRevision)
        {
            _dropSystem.ApplyServerSnapshot(_zoneInstanceId, _isPrivateInstance, serverRevision, authoritativeDrops);
            if (serverRevision > _lastSyncedServerRevision)
                _lastSyncedServerRevision = serverRevision;

            PruneNullPickups();
            var keepIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (authoritativeDrops != null)
            {
                for (int i = 0; i < authoritativeDrops.Count; i++)
                {
                    var rec = authoritativeDrops[i];
                    if (rec == null || rec.IsClaimed || string.IsNullOrWhiteSpace(rec.DropId)) continue;
                    keepIds.Add(rec.DropId);

                    WorldGroundDropPickup3D existing = FindPickupById(rec.DropId);
                    if (existing != null)
                    {
                        existing.UpdateRecord(rec);
                    }
                    else
                    {
                        var pos = new Vector3(rec.Position.X, rec.Position.Y, rec.Position.Z);
                        InstantiateVisualPickup(rec, pos, pos, 0.5f, 0.25f, skipToss: true);
                    }
                }
            }

            for (int i = _pickups.Count - 1; i >= 0; i--)
            {
                var p = _pickups[i];
                if (p == null) { _pickups.RemoveAt(i); continue; }
                if (!p.IsClaimInFlight && !p.IsCollectingFlight && !keepIds.Contains(p.DropId))
                    RemovePickupImmediate(p);
            }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            // 1) Polling periódico somente em zona online compartilhada
            if (!_isPrivateInstance && IsOnlineSyncEnabled && Time.unscaledTime >= _nextPollAtUnscaledTime)
            {
                _nextPollAtUnscaledTime = Time.unscaledTime + SharedZonePollIntervalSeconds;
                SyncZoneDropsFromServerAsync();
            }

            // 2) Purga local de itens expirados por TTL
            if (_pickups.Count > 0)
            {
                double nowUnix = NowUnixSeconds;
                int expiredCount = _dropSystem.PurgeExpiredDrops(nowUnix, _zoneInstanceId);
                if (expiredCount > 0)
                {
                    for (int i = _pickups.Count - 1; i >= 0; i--)
                    {
                        var p = _pickups[i];
                        if (p == null) { _pickups.RemoveAt(i); continue; }
                        if (p.Record != null && p.Record.IsExpired(nowUnix))
                            RemovePickupImmediate(p);
                    }
                }
            }

            if (_pickups.Count == 0)
            {
                if (_focusedPickup != null) _focusedPickup = null;
                ResetLateralPromptCache();
                if (_interactPrompt.HasCustomModalBuilt)
                    _interactPrompt.Tick(Camera.main, Vector3.zero, string.Empty, false, Time.unscaledDeltaTime);
                return;
            }

            Transform hero = ResolveHeroTransform();
            Vector3 heroPos = hero != null ? hero.position : Vector3.zero;
            Camera cam = Camera.main;
            GameSession session = ResolveSession();

            // 3) Clique esquerdo direto no item 3D no chão
            if (UIInputBlocker.WorldLeftPressedThisFrame()
                && UIInputBlocker.TryGetPointer(out Vector2 screenPos, out _, out _))
            {
                TryHandleMouseClick(cam, screenPos, heroPos, hero, session, ShowFallbackToast);
            }

            // 4) Prompt lateral AAA [F] no trilho direito para itens descartados próximos
            _focusedPickup = FindNearestPickup(heroPos, WorldGroundDropZoneRules.DefaultInteractRangeMeters);
            bool canShowPrompt = _focusedPickup != null && !UIInputBlocker.AreConfirmKeysBlocked;

            if (canShowPrompt)
            {
                UpdateLateralLootPrompt(cam, heroPos, session);

                if (DesktopInputRouter.WasInteractOrConfirmPressed())
                {
                    TryPickupDrop(_focusedPickup, session, hero, ShowFallbackToast);
                }
            }
            else
            {
                ResetLateralPromptCache();
                if (_interactPrompt.HasCustomModalBuilt)
                    _interactPrompt.Tick(cam, Vector3.zero, string.Empty, false, Time.unscaledDeltaTime);
            }
        }

        private void UpdateLateralLootPrompt(Camera cam, Vector3 heroPos, GameSession session)
        {
            _interactPrompt.Ensure(transform, null, OnInteractPromptClicked);
            _interactPrompt.SetDockMode(WorldPromptDockMode.RightRailBelowQuest);

            GameLanguage lang = session != null ? session.ActiveLanguage : GameSettingsManager.CurrentLanguage;
            string accountId = CurrentAccountId;
            double nowUnix = NowUnixSeconds;

            bool usingGamepad = DesktopInputRouter.IsUsingGamepad;
            string rawKeyGlyph = usingGamepad
                ? DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.ConfirmOrInteract)
                : GameInputBindings.KeycapOf(GameInputAction.Interact);
            if (!string.Equals(rawKeyGlyph, _lastRawKeyGlyph, StringComparison.Ordinal))
            {
                _lastRawKeyGlyph = rawKeyGlyph;
                _lastPromptKeycap = StripOuterBrackets(rawKeyGlyph);
            }
            string keycap = _lastPromptKeycap;

            FillNearbyGroundPickups(
                heroPos,
                WorldGroundDropZoneRules.DefaultInteractRangeMeters,
                _nearbyGroundScratch,
                _nearbyDistSqScratch,
                MaxNearbyGroundCandidates);

            bool focusedInNearby = false;
            int secondaryCount = 0;
            int maxSecondary = GroundLootLateralLayoutRules.MaxSecondaryRows;
            for (int i = 0; i < _nearbyGroundScratch.Count; i++)
            {
                WorldGroundDropPickup3D candidate = _nearbyGroundScratch[i];
                if (candidate == null) continue;
                if (candidate == _focusedPickup)
                {
                    focusedInNearby = true;
                    continue;
                }
                if (secondaryCount < maxSecondary)
                {
                    _curSecondaryDrops[secondaryCount] = candidate;
                    _curSecondaryLockStates[secondaryCount] = ComputePickupLockState(candidate, accountId, nowUnix);
                    secondaryCount++;
                }
            }

            int totalNearby = focusedInNearby ? _nearbyGroundScratch.Count : _nearbyGroundScratch.Count + 1;
            int focusedQty = _focusedPickup.Record != null ? _focusedPickup.Record.Quantity : _focusedPickup.Quantity;
            string focusedDropId = _focusedPickup.DropId;
            int focusedLockState = ComputePickupLockState(_focusedPickup, accountId, nowUnix);
            Color? focusedAccent = _focusedPickup.PromptAccentColor;

            int signature = ComputePromptSignature(
                lang,
                usingGamepad,
                keycap,
                totalNearby,
                _focusedPickup,
                focusedDropId,
                focusedQty,
                focusedLockState,
                focusedAccent,
                secondaryCount);

            _interactPrompt.SetAccentOverride(focusedAccent);

            if (!MatchesCachedPromptState(
                    signature,
                    lang,
                    usingGamepad,
                    keycap,
                    totalNearby,
                    _focusedPickup,
                    focusedDropId,
                    focusedQty,
                    focusedLockState,
                    focusedAccent,
                    secondaryCount))
            {
                EnsureSecondaryClickActions();

                string focusedTranslated = GroundLootLocalizationCatalog.TranslateItemNameReadOnly(_focusedPickup.DisplayName, lang);
                string primaryVerb;
                if (focusedLockState == 0)
                    primaryVerb = GroundLootLocalizationCatalog.FormatPrivate(FormatDropNameWithQty(focusedTranslated, focusedQty), lang);
                else if (focusedLockState > 0)
                    primaryVerb = GroundLootLocalizationCatalog.FormatProtected(focusedLockState, FormatDropNameWithQty(focusedTranslated, focusedQty), lang);
                else
                    primaryVerb = GroundLootLocalizationCatalog.FormatPickupAction(focusedTranslated, focusedQty, lang);

                _lastFormattedPromptText = usingGamepad
                    ? (rawKeyGlyph + " " + primaryVerb).Trim()
                    : GameInputBindings.FormatInteractPrompt(primaryVerb);

                _secondaryEntryScratch.Clear();
                for (int i = 0; i < _secondaryDropSlots.Length; i++)
                {
                    _secondaryDropSlots[i] = null;
                    _lastSecondaryDrops[i] = null;
                    _lastSecondaryDropIds[i] = null;
                    _lastSecondaryQuantities[i] = 0;
                    _lastSecondaryLockStates[i] = -1;
                }

                Color fallbackAccent = new Color(0.76f, 0.86f, 0.96f, 1f);
                for (int i = 0; i < secondaryCount; i++)
                {
                    WorldGroundDropPickup3D secDrop = _curSecondaryDrops[i];
                    int secQty = secDrop.Record != null ? secDrop.Record.Quantity : secDrop.Quantity;
                    int secLock = _curSecondaryLockStates[i];
                    string secTranslated = GroundLootLocalizationCatalog.TranslateItemNameReadOnly(secDrop.DisplayName, lang);
                    string secNameWithQty = FormatDropNameWithQty(secTranslated, secQty);
                    string secLabel;
                    if (secLock == 0)
                        secLabel = GroundLootLocalizationCatalog.FormatPrivate(secNameWithQty, lang);
                    else if (secLock > 0)
                        secLabel = GroundLootLocalizationCatalog.FormatProtected(secLock, secNameWithQty, lang);
                    else
                        secLabel = secNameWithQty;

                    _secondaryDropSlots[i] = secDrop;
                    _lastSecondaryDrops[i] = secDrop;
                    _lastSecondaryDropIds[i] = secDrop.DropId;
                    _lastSecondaryQuantities[i] = secQty;
                    _lastSecondaryLockStates[i] = secLock;

                    Color rowAccent = secDrop.PromptAccentColor ?? fallbackAccent;
                    _secondaryEntryScratch.Add(new NearbyLootPromptEntry(secLabel, rowAccent, _secondaryClickActions[i]));
                }

                bool showListChrome = totalNearby > 1;
                string headerText = showListChrome ? GroundLootLocalizationCatalog.SectionHeader(lang) : null;
                string countBadgeText = showListChrome ? GroundLootLocalizationCatalog.FormatNearbyCount(totalNearby, lang) : null;
                int hiddenCount = Math.Max(0, totalNearby - 1 - secondaryCount);
                string overflowText = hiddenCount > 0 ? GroundLootLocalizationCatalog.FormatOverflowMore(hiddenCount, lang) : null;
                string hintText = GroundLootLocalizationCatalog.FormatKeyOrClickHint(keycap, lang);
                bool useUnicodeFallbackFont = GroundLootLocalizationCatalog.RequiresUnicodeFallbackFont(lang);

                _interactPrompt.SetLateralLootContext(
                    headerText,
                    countBadgeText,
                    vacuumBonusText: null,
                    hintText,
                    _secondaryEntryScratch,
                    overflowText,
                    useUnicodeFallbackFont);

                _hasCachedPromptState = true;
                _lastPromptSignature = signature;
                _lastPromptLang = lang;
                _lastUsingGamepad = usingGamepad;
                _lastNearbyGroundCount = totalNearby;
                _lastFocusedPromptDrop = _focusedPickup;
                _lastFocusedDropId = focusedDropId;
                _lastFocusedQuantity = focusedQty;
                _lastFocusedLockState = focusedLockState;
                _lastFocusedAccent = focusedAccent;
                _lastSecondaryCount = secondaryCount;
            }

            for (int i = 0; i < secondaryCount; i++)
                _curSecondaryDrops[i] = null;

            _interactPrompt.Tick(cam, Vector3.zero, _lastFormattedPromptText, true, Time.unscaledDeltaTime, textAlreadyLocalized: true);
        }

        private void FillNearbyGroundPickups(
            Vector3 heroPos,
            float maxRadiusMeters,
            List<WorldGroundDropPickup3D> results,
            List<float> distSqScratch,
            int maxResults)
        {
            results.Clear();
            distSqScratch.Clear();
            if (maxResults <= 0 || maxRadiusMeters <= 0f || float.IsNaN(maxRadiusMeters) || float.IsInfinity(maxRadiusMeters))
                return;

            float maxDistSq = maxRadiusMeters * maxRadiusMeters;
            for (int i = 0; i < _pickups.Count; i++)
            {
                WorldGroundDropPickup3D p = _pickups[i];
                if (p == null || !p.CanInteract || !p.gameObject.activeInHierarchy) continue;

                Vector3 pos = p.transform.position;
                if (Mathf.Abs(pos.y - heroPos.y) > VerticalPickupToleranceMeters) continue;

                float dx = pos.x - heroPos.x;
                float dz = pos.z - heroPos.z;
                float dSq = dx * dx + dz * dz;
                if (dSq > maxDistSq) continue;

                int count = results.Count;
                if (count >= maxResults && dSq >= distSqScratch[count - 1]) continue;

                int insertIdx = count;
                while (insertIdx > 0 && dSq < distSqScratch[insertIdx - 1])
                    insertIdx--;

                if (count < maxResults)
                {
                    results.Add(p);
                    distSqScratch.Add(dSq);
                    count++;
                }

                for (int j = count - 1; j > insertIdx; j--)
                {
                    results[j] = results[j - 1];
                    distSqScratch[j] = distSqScratch[j - 1];
                }

                results[insertIdx] = p;
                distSqScratch[insertIdx] = dSq;
            }
        }

        private void EnsureSecondaryClickActions()
        {
            if (_secondaryClickActions[0] != null) return;
            for (int i = 0; i < _secondaryClickActions.Length; i++)
            {
                int slot = i;
                _secondaryClickActions[i] = () => OnSecondaryDropClicked(slot);
            }
        }

        private void OnSecondaryDropClicked(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _secondaryDropSlots.Length) return;
            WorldGroundDropPickup3D drop = _secondaryDropSlots[slotIndex];
            if (drop == null || !drop.CanInteract) return;
            TryPickupDrop(drop, ResolveSession(), ResolveHeroTransform(), ShowFallbackToast);
        }

        private void ResetLateralPromptCache()
        {
            _nearbyGroundScratch.Clear();
            _nearbyDistSqScratch.Clear();
            _secondaryEntryScratch.Clear();
            for (int i = 0; i < _secondaryDropSlots.Length; i++)
            {
                _secondaryDropSlots[i] = null;
                _curSecondaryDrops[i] = null;
                _curSecondaryLockStates[i] = -1;
                _lastSecondaryDrops[i] = null;
                _lastSecondaryDropIds[i] = null;
                _lastSecondaryQuantities[i] = 0;
                _lastSecondaryLockStates[i] = -1;
            }
            _hasCachedPromptState = false;
            _lastPromptSignature = 0;
            _lastFocusedPromptDrop = null;
            _lastFocusedDropId = string.Empty;
            _lastFocusedQuantity = 0;
            _lastFocusedLockState = -1;
            _lastFocusedAccent = null;
            _lastNearbyGroundCount = 0;
            _lastSecondaryCount = 0;
            _lastFormattedPromptText = string.Empty;
        }

        private bool MatchesCachedPromptState(
            int signature,
            GameLanguage lang,
            bool usingGamepad,
            string keycap,
            int totalNearby,
            WorldGroundDropPickup3D focusedDrop,
            string focusedDropId,
            int focusedQty,
            int focusedLockState,
            Color? focusedAccent,
            int secondaryCount)
        {
            if (!_hasCachedPromptState
                || _lastPromptSignature != signature
                || _lastPromptLang != lang
                || _lastUsingGamepad != usingGamepad
                || _lastNearbyGroundCount != totalNearby
                || _lastFocusedPromptDrop != focusedDrop
                || _lastFocusedQuantity != focusedQty
                || _lastFocusedLockState != focusedLockState
                || _lastSecondaryCount != secondaryCount
                || !NullableColorEquals(_lastFocusedAccent, focusedAccent)
                || !string.Equals(_lastPromptKeycap, keycap, StringComparison.Ordinal)
                || !string.Equals(_lastFocusedDropId, focusedDropId, StringComparison.Ordinal))
            {
                return false;
            }

            for (int i = 0; i < secondaryCount; i++)
            {
                WorldGroundDropPickup3D secDrop = _curSecondaryDrops[i];
                int secQty = secDrop.Record != null ? secDrop.Record.Quantity : secDrop.Quantity;
                if (_lastSecondaryDrops[i] != secDrop
                    || _lastSecondaryQuantities[i] != secQty
                    || _lastSecondaryLockStates[i] != _curSecondaryLockStates[i]
                    || !string.Equals(_lastSecondaryDropIds[i], secDrop.DropId, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        private static int ComputePickupLockState(WorldGroundDropPickup3D pickup, string viewerAccountId, double nowUnixSeconds)
        {
            if (pickup == null || pickup.Record == null)
                return -1;

            bool locked = !pickup.Record.CanBePickedUpBy(viewerAccountId, nowUnixSeconds, out GroundDropClaimFailure fail, out double remProt)
                && fail == GroundDropClaimFailure.OwnerProtected;
            if (!locked)
                return -1;

            return !double.IsInfinity(remProt) ? Math.Max(1, (int)Math.Ceiling(remProt)) : 0;
        }

        private static string FormatDropNameWithQty(string translatedName, int quantity)
        {
            if (quantity > 1)
                return $"{translatedName} ×{quantity}";
            return translatedName;
        }

        private int ComputePromptSignature(
            GameLanguage lang,
            bool usingGamepad,
            string keycap,
            int totalNearby,
            WorldGroundDropPickup3D focusedDrop,
            string focusedDropId,
            int focusedQty,
            int focusedLockState,
            Color? focusedAccent,
            int secondaryCount)
        {
            unchecked
            {
                int h = (int)2166136261;
                h = (h * 16777619) ^ (int)lang;
                h = (h * 16777619) ^ (usingGamepad ? 1 : 0);
                h = (h * 16777619) ^ (keycap != null ? keycap.GetHashCode() : 0);
                h = (h * 16777619) ^ totalNearby;
                h = (h * 16777619) ^ (focusedDrop != null ? focusedDrop.LegacyInstanceId() : 0);
                h = (h * 16777619) ^ (focusedDropId != null ? focusedDropId.GetHashCode() : 0);
                h = (h * 16777619) ^ focusedQty;
                h = (h * 16777619) ^ focusedLockState;
                h = (h * 16777619) ^ (focusedAccent.HasValue ? focusedAccent.Value.GetHashCode() : 0);
                h = (h * 16777619) ^ secondaryCount;
                for (int i = 0; i < secondaryCount; i++)
                {
                    WorldGroundDropPickup3D secDrop = _curSecondaryDrops[i];
                    int secQty = secDrop.Record != null ? secDrop.Record.Quantity : secDrop.Quantity;
                    h = (h * 16777619) ^ (secDrop != null ? secDrop.LegacyInstanceId() : 0);
                    h = (h * 16777619) ^ (secDrop.DropId != null ? secDrop.DropId.GetHashCode() : 0);
                    h = (h * 16777619) ^ secQty;
                    h = (h * 16777619) ^ _curSecondaryLockStates[i];
                }
                return h;
            }
        }

        private static bool NullableColorEquals(Color? a, Color? b)
        {
            if (a.HasValue != b.HasValue) return false;
            return !a.HasValue || (Vector4)a.Value == (Vector4)b.Value;
        }

        private static string StripOuterBrackets(string glyph)
        {
            if (string.IsNullOrWhiteSpace(glyph)) return "F";
            string trimmed = glyph.Trim();
            if (trimmed.Length >= 2 && trimmed[0] == '[' && trimmed[trimmed.Length - 1] == ']')
                trimmed = trimmed.Substring(1, trimmed.Length - 2).Trim();
            return string.IsNullOrEmpty(trimmed) ? "F" : trimmed;
        }

        private void OnInteractPromptClicked()
        {
            if (_focusedPickup == null) return;
            TryPickupDrop(_focusedPickup, ResolveSession(), ResolveHeroTransform(), ShowFallbackToast);
        }

        private void ShowFallbackToast(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            var feedback = FindFirstObjectByType<CombatFloatingFeedbackController>();
            if (feedback != null)
            {
                feedback.ShowToast(message, CombatFeedbackStyle.NormalDamage, 2.2f);
                return;
            }
            Transform hero = ResolveHeroTransform();
            if (Application.isPlaying && hero != null)
                FloatingDamageNumberSystem.SpawnDiscreetNotice(hero.position + Vector3.up * 2.2f, message);
        }

        private static bool CanInventoryAcceptItemPreview(InventorySystem inv, string itemId, int quantity, out InventoryRejectReason reason)
        {
            reason = InventoryRejectReason.None;
            if (inv == null || quantity <= 0 || string.IsNullOrWhiteSpace(itemId)) { reason = InventoryRejectReason.InvalidItem; return false; }
            string clean = itemId.Trim();
            var def = ItemCatalog.Get(clean) ?? ItemCatalog.Get(clean.ToLowerInvariant());
            if (def == null) { reason = InventoryRejectReason.InvalidItem; return false; }

            if (HistoricalItemRules.IsHistorical(def) || HistoricalItemRules.IsPet(def) || InventorySystem.IsFarmItem(def))
                return true;

            float addedWeight = Math.Max(0f, def.Weight) * quantity;
            if (inv.CurrentWeight + addedWeight > inv.MaxWeight + 0.0001f)
            {
                reason = InventoryRejectReason.WeightExceeded;
                return false;
            }

            // Verifica se cabe em stack existente ou em célula livre
            string canonicalId = !string.IsNullOrEmpty(def.Id) ? def.Id : clean;
            int remaining = quantity;
            int maxStack = Math.Max(1, def.MaxStack);
            if (inv.Stacks != null)
            {
                for (int i = 0; i < inv.Stacks.Count && remaining > 0; i++)
                {
                    var s = inv.Stacks[i];
                    if (s != null && string.Equals(s.ItemId?.Trim(), canonicalId, StringComparison.OrdinalIgnoreCase) && s.Quantity < maxStack)
                        remaining -= Math.Min(remaining, maxStack - s.Quantity);
                }
            }
            if (remaining > 0 && !inv.TryFindOpenCell(Math.Max(1, def.GridWidth), Math.Max(1, def.GridHeight), out _, out _))
            {
                reason = InventoryRejectReason.GridFull;
                return false;
            }
            return true;
        }

        private static void EmitInventoryRejectToast(GameSession session, string displayName, InventoryRejectReason reason, Action<string> onToast)
        {
            GameLanguage lang = session != null ? session.ActiveLanguage : GameSettingsManager.CurrentLanguage;
            string msg = reason == InventoryRejectReason.WeightExceeded
                ? LocalizationCatalog.T($"Peso máximo excedido! {displayName} permaneceu no chão.", $"Max weight exceeded! {displayName} remained on the ground.", lang)
                : LocalizationCatalog.T($"Inventário cheio! {displayName} permaneceu no chão.", $"Inventory full! {displayName} remained on the ground.", lang);
            onToast?.Invoke(msg);
        }

        private string ResolveHeroDisplayName()
        {
            var s = ResolveSession();
            if (s?.Journey != null && !string.IsNullOrWhiteSpace(s.Journey.HeroName))
                return s.Journey.HeroName.Trim();
            if (s?.PlayerSquad != null && s.PlayerSquad.Count > 0 && !string.IsNullOrWhiteSpace(s.PlayerSquad[0]?.Name))
                return s.PlayerSquad[0].Name.Trim();
            return "Portador";
        }

        private WorldGroundDropPickup3D FindPickupById(string dropId)
        {
            for (int i = 0; i < _pickups.Count; i++)
            {
                var p = _pickups[i];
                if (p != null && string.Equals(p.DropId, dropId, StringComparison.OrdinalIgnoreCase))
                    return p;
            }
            return null;
        }

        private void RemovePickupImmediate(WorldGroundDropPickup3D pickup)
        {
            if (pickup == null) return;
            _pickups.Remove(pickup);
            if (_focusedPickup == pickup)
                _focusedPickup = null;
            if (Application.isPlaying) Destroy(pickup.gameObject);
            else DestroyImmediate(pickup.gameObject);
        }

        private void PruneNullPickups()
        {
            for (int i = _pickups.Count - 1; i >= 0; i--)
                if (_pickups[i] == null) _pickups.RemoveAt(i);
        }
    }
}
